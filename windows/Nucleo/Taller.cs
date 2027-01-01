using System.Collections.Immutable;
using System.Text;

namespace IceGloo;

public enum Estado { Guardado, Local, Pendiente, Guardando, Fallo, SinPermiso, SinAcceso }

/// <summary>Studio: el proyecto abierto. Guarda solo y no pisa lo que cambien otras personas en otros archivos.</summary>
public class Taller(IFuente f, CancellationToken vida, IRecuerdo recuerdo, TimeProvider? reloj = null) : Seccion(f, vida)
{
    static readonly Contenido Nada = new("", null, ImmutableDictionary<string, string>.Empty);
    Proyecto[] proyectos = []; ProyectoLleno? abierto; Contenido contenido = Nada; string? archivo; string[] pestanas = []; ImmutableHashSet<string> cerradas = []; Estado estado; int revision; Version[]? versiones; Compilacion[]? compilaciones;
    Contenido guardada = Nada; bool sucio; CancellationTokenSource? espera; readonly SemaphoreSlim cerrojo = new(1, 1);

    public Proyecto[] Proyectos { get => proyectos; private set => Pon(ref proyectos, value); }
    public ProyectoLleno? Abierto { get => abierto; private set { abierto = value; Avisar(); } }
    public Contenido Contenido { get => contenido; private set { contenido = value; Avisar(); } }
    public string? Archivo { get => archivo; private set => Pon(ref archivo, value); }
    public string[] Pestanas { get => pestanas; private set => Pon(ref pestanas, value); }
    public ImmutableHashSet<string> Cerradas { get => cerradas; private set => Pon(ref cerradas, value); }
    public Estado Estado { get => estado; private set => Pon(ref estado, value); }
    /// <summary>Sube cuando el texto abierto cambia por fuera del editor.</summary>
    public int Revision { get => revision; private set => Pon(ref revision, value); }
    public Version[]? Versiones { get => versiones; private set => Pon(ref versiones, value); }
    public Compilacion[]? Compilaciones { get => compilaciones; private set => Pon(ref compilaciones, value); }

    public static string Nombre(Estado e) => e switch { Estado.Guardado => "Guardado", Estado.Local => "Guardado en este equipo", Estado.Pendiente => "Sin guardar…", Estado.Guardando => "Guardando…", Estado.Fallo => "Sin guardar. Se reintentará", Estado.SinPermiso => "Solo puedes leer este proyecto", _ => "Ya no tienes acceso" };
    public bool Mio => Abierto?.OwnerId == Yo;
    public string Texto => Archivo == null ? "" : Contenido.Archivos.GetValueOrDefault(Archivo, "");

    protected override async Task<Action> Leer()
    {
        var lista = await F.Proyectos();
        Proyectos = lista;
        if (Abierto != null && lista.All(p => p.Id != Abierto.Id)) { if (sucio) Estado = Estado.SinAcceso; else Cerrar(); }
        if (Abierto == null && (lista.FirstOrDefault(p => p.Id == recuerdo.Leer("proyecto")) ?? lista.FirstOrDefault()) is { } primero) await Entrar(primero.Id);
        return () => { };
    }
    void Cerrar() { espera?.Cancel(); sucio = false; guardada = Nada; Archivo = null; Pestanas = []; Versiones = null; Contenido = Nada; Abierto = null; }
    async Task Entrar(string id)
    {
        var p = await F.Proyecto(id) ?? throw new Explicado("Ya no tienes acceso a ese proyecto.");
        if (Vida.IsCancellationRequested) return;
        espera?.Cancel(); sucio = false;
        Archivo = null; Pestanas = []; Cerradas = []; Versiones = null;
        guardada = p.Contenido; Contenido = guardada; Abierto = p; Estado = GuardadoEn(id);
        recuerdo.Poner("proyecto", id);
        var primero = recuerdo.Leer("archivo:" + id) is { } a && guardada.Archivos.ContainsKey(a) ? a : Estudio.ArchivoPrincipal(guardada);
        if (primero != null) Ver(primero);
    }
    /// <summary>Cambia de proyecto. Si lo último no se pudo guardar, se queda donde está para no perderlo.</summary>
    public Task Abrir(string id, Action? luego = null)
    {
        if (Abierto?.Id == id) { luego?.Invoke(); return Task.CompletedTask; }
        return Hacer(async () => { await ExigirGuardado(); await Entrar(id); }, luego: luego);
    }
    async Task ExigirGuardado() { if (!await Guardar()) throw new Explicado("Los últimos cambios no se han guardado todavía. Revisa la conexión y vuelve a probar."); }
    Estado GuardadoEn(string id) => F.SoloAqui(id) ? Estado.Local : Estado.Guardado;
    /// <summary>Para lo que el servidor hace con el proyecto: tiene que haberle llegado todo.</summary>
    async Task ExigirSubido() { await ExigirGuardado(); if (Abierto is { } p && F.SoloAqui(p.Id)) throw new SinRed(); }
    /// <summary>Ha vuelto la conexión y se ha subido lo pendiente.</summary>
    public async Task Volver() { await Cargar(true); await Mirar(); if (Abierto is { } p && Estado == Estado.Local) Estado = GuardadoEn(p.Id); }
    public Task Descartar() => Abierto is { } p ? Hacer(() => Entrar(p.Id), "Cambios descartados.") : Task.CompletedTask;

    public void Ver(string nombre)
    {
        if (!Contenido.Archivos.ContainsKey(nombre)) return;
        Archivo = nombre; if (!Pestanas.Contains(nombre)) Pestanas = [.. Pestanas, nombre];
        if (Abierto != null) recuerdo.Poner("archivo:" + Abierto.Id, nombre);
        Revision++;
    }
    public void QuitarPestana(string nombre) { if (Pestanas.Length < 2) return; Pestanas = [.. Pestanas.Where(p => p != nombre)]; if (nombre == Archivo) Ver(Pestanas[^1]); }
    public void Plegar(string carpeta) => Cerradas = Cerradas.Contains(carpeta) ? Cerradas.Remove(carpeta) : Cerradas.Add(carpeta);

    void Cambiar(Contenido nuevo) { sucio = true; Contenido = nuevo; Estado = Estado.Pendiente; Programar(800); }
    public void Escribir(string texto) { if (Archivo is { } a && Contenido.Archivos.GetValueOrDefault(a) != texto) Cambiar(Contenido with { Archivos = Contenido.Archivos.SetItem(a, texto) }); }
    public void Renombrar(string nombre) { if (!string.IsNullOrWhiteSpace(nombre)) Cambiar(Contenido with { Nombre = Corto(nombre.Trim(), 80) }); }
    public void HacerPrincipal(string nombre) => Cambiar(Contenido with { Principal = nombre });
    static string Corto(string t, int n) => t.Length > n ? t[..n] : t;
    string? NombreMalo(string nombre) => !Estudio.NombreArchivoValido(nombre) ? "Usa letras sin acentos, números, puntos y guiones. Para una carpeta: carpeta/archivo.html" : Contenido.Archivos.ContainsKey(nombre) ? "Ya hay un archivo con ese nombre." : null;
    /// <summary>Devuelve por qué no se puede, o null si se creó.</summary>
    public string? CrearArchivo(string nombre, string texto = "", bool reemplazar = false)
    {
        if (NombreMalo(nombre) is { } malo && !(reemplazar && Contenido.Archivos.ContainsKey(nombre))) return malo;
        Cambiar(Contenido with { Archivos = Contenido.Archivos.SetItem(nombre, texto) }); Ver(nombre); return null;
    }
    public string? RenombrarArchivo(string viejo, string nuevo)
    {
        if (viejo == nuevo) return null;
        if (NombreMalo(nuevo) is { } malo) return malo;
        if (!Contenido.Archivos.TryGetValue(viejo, out var texto)) return "Ese archivo ya no existe.";
        Cambiar(Contenido with { Principal = Estudio.ArchivoPrincipal(Contenido) == viejo ? nuevo : Contenido.Principal, Archivos = Contenido.Archivos.Remove(viejo).SetItem(nuevo, texto) });
        Pestanas = [.. Pestanas.Select(p => p == viejo ? nuevo : p)]; if (Archivo == viejo) Ver(nuevo);
        return null;
    }
    public void BorrarArchivo(string nombre)
    {
        if (Contenido.Archivos.Count < 2) { Fallo("El proyecto necesita al menos un archivo."); return; }
        Cambiar(Contenido with { Archivos = Contenido.Archivos.Remove(nombre) }); OrdenarPestanas();
    }
    void OrdenarPestanas()
    {
        Pestanas = [.. Pestanas.Where(Contenido.Archivos.ContainsKey)];
        if (Archivo == null || !Contenido.Archivos.ContainsKey(Archivo)) { Archivo = null; if (Estudio.ArchivoPrincipal(Contenido) is { } p) Ver(p); }
    }

    // La espera se puede cancelar; un guardado que ya ha empezado, no.
    async void Programar(int ms)
    {
        espera?.Cancel(); var esta = espera = CancellationTokenSource.CreateLinkedTokenSource(Vida);
        try { await Task.Delay(TimeSpan.FromMilliseconds(ms), reloj ?? TimeProvider.System, esta.Token); } catch (OperationCanceledException) { return; }
        if (!esta.IsCancellationRequested) await Guardar();
    }
    public async Task<bool> Guardar()
    {
        await cerrojo.WaitAsync();
        try
        {
            if (Abierto is not { } p || !sucio) return true;
            espera?.Cancel(); sucio = false; Estado = Estado.Guardando;
            var enviado = Contenido; var antes = guardada;
            try
            {
                var r = await F.Guardar(p.Id, enviado.Archivos.Where(a => antes.Archivos.GetValueOrDefault(a.Key) != a.Value).ToDictionary(), [.. antes.Archivos.Keys.Except(enviado.Archivos.Keys)],
                    enviado.Nombre == antes.Nombre ? null : enviado.Nombre, enviado.Principal == antes.Principal ? null : enviado.Principal);
                if (r == null) { sucio = true; Estado = Estado.SinPermiso; return false; }
                if (Abierto?.Id != p.Id) return true;
                guardada = enviado; Recibir(r);
                if (!sucio) Estado = GuardadoEn(p.Id);
                return true;
            }
            catch (Exception) { sucio = true; Estado = Estado.Fallo; Programar(10_000); return false; }
        }
        finally { cerrojo.Release(); }
    }
    void Recibir(ProyectoLleno r)
    {
        var antes = Texto;
        var unido = Estudio.Unir(Contenido, guardada, r.Contenido); guardada = r.Contenido; Contenido = unido; Abierto = r;
        OrdenarPestanas(); if (Texto != antes) Revision++;
        Proyectos = [.. Proyectos.Select(p => p.Id == r.Id ? p with { Name = Contenido.Nombre, UpdatedAt = r.UpdatedAt } : p)];
    }
    /// <summary>Trae lo que hayan cambiado otras personas o tus IA.</summary>
    public async Task Mirar()
    {
        if (Abierto is not { } p) return;
        try
        {
            var fecha = await F.Cambiado(p.Id);
            if (Abierto?.Id != p.Id) return;
            if (fecha == null) { Estado = Estado.SinAcceso; return; }
            if (fecha == p.UpdatedAt) return;
            await cerrojo.WaitAsync();
            try { if (await F.Proyecto(p.Id) is { } r && Abierto?.Id == p.Id && r.UpdatedAt != Abierto.UpdatedAt) Recibir(r); }
            finally { cerrojo.Release(); }
        }
        catch (Exception) { /* Se volverá a mirar en unos segundos. */ }
    }

    // ---- Proyectos ----
    public Task Crear(string nombre, bool equipo = false, bool copia = false, Action? luego = null) => Hacer(async () =>
    {
        await ExigirGuardado();
        var p = await F.Crear((copia ? Contenido : Estudio.Plantilla) with { Nombre = Corto(nombre.Trim(), 80) }, equipo);
        Proyectos = await F.Proyectos(); await Entrar(p.Id);
    }, "Proyecto creado.", luego);
    public Task Borrar() => Hacer(async () => { if (Abierto is not { } p) return; await F.BorrarProyecto(p.Id); Cerrar(); await Releer(); }, "Proyecto eliminado.");

    // ---- Historial ----
    public Task VerHistorial() => Hacer(async () => { Versiones = null; await ExigirSubido(); Versiones = await F.Versiones(Abierto!.Id, 60); });
    public Task Restaurar(Version v) => Hacer(async () =>
    {
        await ExigirSubido();
        Recibir(await F.Restaurar(v.Id) ?? throw new Explicado("No tienes permiso para restaurar.")); Ver(v.Path); Versiones = null;
    }, "Versión restaurada. La anterior queda en el historial.");

    // ---- Publicar y crear apps ----
    public async Task<Publicacion?> Publicacion() => Abierto == null ? null : await F.PublicacionDe(Abierto.Id);
    public Task Publicar(Ficha ficha, byte[]? icono, Publicacion? anterior, Action luego) => Hacer(async () =>
    {
        await ExigirSubido();
        await F.Publicar(ficha, icono, anterior, Abierto!.Id, Estudio.ArchivoPrincipal(Contenido)!, [.. Contenido.Archivos.Select(a => (a.Key, Encoding.UTF8.GetBytes(a.Value)))]);
    }, "Publicado en la Store.", luego);
    public async Task VerCompilaciones(bool callada = false) { try { Compilaciones = await F.Compilaciones(); } catch (Exception e) { if (!callada) Fallo(Explicar(e)); } }
    /// <summary>El proyecto es una extensión: lleva extension.json.</summary>
    public bool EsExtension => Contenido.Archivos.ContainsKey(Extensible.Ficha);
    public Task PublicarExtension(Action luego)
    {
        var ya = false;
        return Hacer(async () => { Extensible.Leer(Contenido.Archivos); await ExigirSubido(); ya = await F.PublicarExtension(Abierto!.Id); }, null, () => { Aviso = new(ya ? "Extensión publicada. Ya está en la Store." : "Enviada. Administración la revisará antes de que salga en la Store."); luego(); });
    }
    public Task Compilar(string titulo, byte[]? icono, string plataforma) => Hacer(async () => { await ExigirSubido(); await F.Compilar(Abierto!.Id, titulo.Trim(), icono, plataforma); Compilaciones = await F.Compilaciones(); }, "En marcha. Tarda unos minutos; puedes cerrar esta ventana.");
    public Task BajarApp(Compilacion c, Action<string> abrir) => Hacer(async () => abrir((await F.Descarga(c.Id)).Url));
    public Task PublicarApp(Compilacion c, Ficha ficha, Action luego) => Hacer(async () =>
    {
        var d = await F.Descarga(c.Id); await F.Publicar(ficha, null, null, null, d.Name, [(d.Name, await F.Bajar(d.Url))]);
    }, "Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego);
}
