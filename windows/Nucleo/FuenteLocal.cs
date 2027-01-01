using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace IceGloo;

/// <summary>Lo que se queda en este equipo para usarlo sin conexión.</summary>
public interface IDisco { string? Leer(string nombre); void Poner(string nombre, string? valor); void Vaciar(); }
public class DiscoEnMemoria : IDisco
{
    readonly Dictionary<string, string> datos = [];
    public string? Leer(string nombre) => datos.GetValueOrDefault(nombre);
    public void Poner(string nombre, string? valor) { if (valor == null) datos.Remove(nombre); else datos[nombre] = valor; }
    public void Vaciar() => datos.Clear();
}

/// <summary>Pone una copia en el equipo delante del servidor: lo que se abre se queda aquí, y lo que se cambia sin conexión se sube al volver.</summary>
public class FuenteLocal : FuenteCon
{
    /// <summary>Base es lo último del servidor, o null si se creó sin conexión; Mio, lo que aún no se ha subido.</summary>
    record Copia(ProyectoLleno? Base, ProyectoLleno? Mio = null);
    /// <summary>Los datos propios de una extensión. Solo se contesta sin conexión a lo que se sabe seguro: un «no hay nada» falso haría que la extensión empezara de cero y borrara lo guardado.</summary>
    record Datos(ImmutableDictionary<string, DatoExtension> Valores, ImmutableHashSet<string> Vacias, ImmutableHashSet<string> Listas, ImmutableDictionary<string, JsonNode?> Cola)
    {
        public bool Cubre(string principio) => Listas.Any(l => principio.StartsWith(l, StringComparison.Ordinal));
        public bool Sabe(string clave) => Valores.ContainsKey(clave) || Vacias.Contains(clave) || Cubre(clave);
    }
    const int MaximoLista = 500;
    readonly IDisco disco; readonly string yo; ImmutableHashSet<string> pendientes, colas; bool sinRed;
    readonly SemaphoreSlim cerrojo = new(1, 1), cerrojoDatos = new(1, 1); // los datos de una extensión no esperan a que se guarde un proyecto

    public FuenteLocal(IFuente nube, IDisco disco, string yo) : base(nube) { this.disco = disco; this.yo = yo; pendientes = Leido<ImmutableHashSet<string>>("pendientes") ?? []; colas = Leido<ImmutableHashSet<string>>("colas") ?? []; }

    public override string Yo => yo;
    public bool SinRed { get => sinRed; private set { if (sinRed == value) return; sinRed = value; Cambio?.Invoke(); } }
    public event Action? Cambio;
    /// <summary>Con el nombre del proyecto en el que ya no se puede escribir: lo hecho sin conexión se ha guardado en una copia.</summary>
    public Action<string> AlRescatar { get; set; } = _ => { };
    /// <summary>Quedan cambios que solo están en este equipo.</summary>
    public bool PorSubir => pendientes.Count > 0 || colas.Count > 0;
    public override bool SoloAqui(string id) => pendientes.Contains(id);

    public Task<T> Red<T>(Func<Task<T>> accion) => SinRed ? throw new SinRed() : Probar(accion);
    async Task<T> Probar<T>(Func<Task<T>> accion) { try { return await accion(); } catch (HttpRequestException e) when (e.StatusCode == null) { SinRed = true; throw new SinRed(); } }
    Task Red(Func<Task> accion) => Red(async () => { await accion(); return true; });

    // ---- Lo guardado ----
    T? Leido<T>(string nombre) where T : class { try { return disco.Leer(nombre) is { } t ? Conexion.Leer<T>(t) : null; } catch (JsonException) { return null; } }
    void Poner<T>(string nombre, T valor) => disco.Poner(nombre, JsonSerializer.Serialize(valor, Conexion.Formato));
    /// <summary>Del servidor, dejando copia; sin conexión, la copia.</summary>
    public async Task<T> ConCopia<T>(string nombre, Func<Task<T>> accion, string? falta = null) where T : class
    {
        T valor;
        try { valor = await Red(accion); } catch (SinRed) { return Leido<T>(nombre) ?? throw (falta == null ? new SinRed() : new Explicado(falta)); }
        Quiza(() => Poner(nombre, valor)); return valor;
    }
    /// <summary>Lo que ya está en el servidor no falla por no poder dejar copia aquí, por ejemplo sin espacio.</summary>
    static void Quiza(Action guardar) { try { guardar(); } catch (Explicado) { } }
    Copia? Tengo(string id) => Leido<Copia>("proyecto:" + id);
    void PonerCopia(string id, Copia? c)
    {
        // La lista va primero: si se corta aquí, sobra un nombre, pero nunca se olvida un cambio.
        if (c?.Mio != null) Marcar(id, true);
        void Escribir() { if (c == null) disco.Poner("proyecto:" + id, null); else Poner("proyecto:" + id, c); }
        if (c?.Mio != null) Escribir(); else Quiza(() => { Escribir(); Marcar(id, false); });
    }
    void Marcar(string id, bool si) { var n = si ? pendientes.Add(id) : pendientes.Remove(id); if (n != pendientes) { Poner("pendientes", n); pendientes = n; } }
    void MarcarCola(string id, bool si) { var n = si ? colas.Add(id) : colas.Remove(id); if (n != colas) { Poner("colas", n); colas = n; } }
    static async Task<T> Con<T>(SemaphoreSlim s, Func<Task<T>> hacer) { await s.WaitAsync(); try { return await hacer(); } finally { s.Release(); } }

    // ---- Volver a tener conexión ----
    /// <summary>Prueba si hay conexión y sube lo pendiente.</summary>
    public Task<bool> Reconectar() => Con(cerrojo, async () =>
    {
        try
        {
            await Probar(Nube.MisExtensiones);
            foreach (var id in pendientes) { if (Tengo(id) is not { Mio: not null } c) Marcar(id, false); else try { await Subir(id, c, Probar); } catch (Exception e) when (e is not IceGloo.SinRed) { /* Sigue aquí y se volverá a intentar. */ } }
            await Con(cerrojoDatos, async () => { foreach (var id in colas) await SubirDatos(id, Probar); return true; });
        }
        catch (SinRed) { return false; }
        SinRed = false; return true;
    });
    public Task Olvidar() => Con<bool>(cerrojo, () => Con<bool>(cerrojoDatos, () => { disco.Vaciar(); pendientes = []; colas = []; return Task.FromResult(true); }));

    // ---- Studio ----
    public override Task<Proyecto[]> Proyectos() => Con<Proyecto[]>(cerrojo, async () =>
    {
        Proyecto[] lista;
        try { lista = await Red(Nube.Proyectos); Quiza(() => Poner("proyectos", lista)); }
        catch (SinRed)
        {
            // Solo los que se pueden abrir.
            var antes = Leido<Proyecto[]>("proyectos"); if (antes == null && pendientes.Count == 0) throw;
            lista = [.. (antes ?? []).Where(p => Tengo(p.Id) != null)];
        }
        var mios = pendientes.Select(Tengo).Where(c => c?.Mio != null).ToDictionary(c => c!.Mio!.Id, c => c!);
        return [.. mios.Values.Where(c => c.Base == null && lista.All(p => p.Id != c.Mio!.Id)).Select(c => c.Mio!).Select(p => new Proyecto(p.Id, p.Name, p.OwnerId, p.IsTeam, p.UpdatedAt, p.UpdatedAt)),
            .. lista.Select(p => mios.TryGetValue(p.Id, out var c) ? p with { Name = c.Mio!.Name } : p)];
    });
    public override Task<ProyectoLleno?> Proyecto(string id) => Con<ProyectoLleno?>(cerrojo, async () =>
    {
        try
        {
            if (Tengo(id) is { Mio: not null } c) try { await Subir(id, c, Red); } catch (Exception e) when (e is not IceGloo.SinRed) { return c.Mio; }
            var r = await Red(() => Nube.Proyecto(id)); PonerCopia(id, r == null ? null : new(r)); return r;
        }
        catch (SinRed) { return Tengo(id) is { } c ? c.Mio ?? c.Base : throw new Explicado("Este proyecto no se había abierto en este equipo. Necesita conexión la primera vez."); }
    });
    public override Task<string?> Cambiado(string id) => SoloAqui(id) ? Task.FromResult(Tengo(id)?.Mio?.UpdatedAt) : Red(() => Nube.Cambiado(id));
    public override Task<ProyectoLleno?> Guardar(string id, IReadOnlyDictionary<string, string> poner, IReadOnlyList<string> quitar, string? nombre, string? principal) => Con<ProyectoLleno?>(cerrojo, async () =>
    {
        if (Tengo(id) is not { } c) return await Red(() => Nube.Guardar(id, poner, quitar, nombre, principal));
        var antes = c.Mio ?? c.Base!; var nuevo = antes with { Files = (antes.Files ?? ImmutableDictionary<string, string>.Empty).RemoveRange(quitar).SetItems(poner), Name = nombre ?? antes.Name, MainFile = principal ?? antes.MainFile };
        try
        {
            if (c.Mio == null) { var r = await Red(() => Nube.Guardar(id, poner, quitar, nombre, principal)); if (r != null) PonerCopia(id, new(r)); return r; }
            var junto = new Copia(c.Base, nuevo); PonerCopia(id, junto); return await Subir(id, junto, Red);
        }
        catch (SinRed) { if (c.Mio == null) PonerCopia(id, new(c.Base, nuevo)); return nuevo; }
    });
    public override Task<ProyectoLleno> Crear(Contenido contenido, bool equipo, string? id = null) => Con(cerrojo, async () =>
    {
        var suyo = id ?? Guid.NewGuid().ToString();
        try { var r = await Red(() => Nube.Crear(contenido, equipo, suyo)); PonerCopia(r.Id, new(r)); return r; }
        catch (SinRed) { var p = new ProyectoLleno(suyo, yo, contenido.Nombre, contenido.Archivos, contenido.Principal, equipo, DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture)); PonerCopia(suyo, new(null, p)); return p; }
    });
    public override Task BorrarProyecto(string id) => Con(cerrojo, async () =>
    {
        try { await Red(() => Nube.BorrarProyecto(id)); } catch (SinRed) when (Tengo(id) is { Base: null }) { /* Nunca llegó a subirse. */ }
        PonerCopia(id, null); return true;
    });
    public override Task<ProyectoLleno?> Restaurar(long version) => Con(cerrojo, async () => { var r = await Red(() => Nube.Restaurar(version)); if (r != null) PonerCopia(r.Id, new(r)); return r; });

    /// <summary>Sube lo hecho sin conexión. Solo van los archivos cambiados, así que no pisa lo que otra persona haya tocado en los demás.</summary>
    async Task<ProyectoLleno?> Subir(string id, Copia c, Func<Func<Task<ProyectoLleno?>>, Task<ProyectoLleno?>> red)
    {
        var mio = c.Mio!; var b = c.Base;
        if (b == null)
        {
            try { b = await red(async () => await Nube.Crear(mio.Contenido, mio.IsTeam, id)); }
            // Ya se había creado y la respuesta no llegó.
            catch (ErrorServidor e) when (e.Message.Contains("23505") || e.Message.Contains("duplicate")) { b = await red(() => Nube.Proyecto(id)); if (b == null) throw; }
            PonerCopia(id, new(b, mio));
        }
        var (antes, ahora) = (b!.Contenido, mio.Contenido);
        var poner = ahora.Archivos.Where(a => antes.Archivos.GetValueOrDefault(a.Key) != a.Value).ToDictionary(); string[] quitar = [.. antes.Archivos.Keys.Except(ahora.Archivos.Keys)];
        var nombre = ahora.Nombre == antes.Nombre ? null : ahora.Nombre; var principal = ahora.Principal == antes.Principal ? null : ahora.Principal;
        var r = poner.Count == 0 && quitar.Length == 0 && nombre == null && principal == null ? b : await red(() => Nube.Guardar(id, poner, quitar, nombre, principal));
        if (r != null) { PonerCopia(id, new(r)); return r; }
        // Mientras no había conexión se borró o se perdió el permiso: lo escrito no se pierde.
        await red(async () => await Nube.Crear(ahora with { Nombre = (mio.Name.Length > 70 ? mio.Name[..70] : mio.Name) + " (copia)" }, false, Guid.NewGuid().ToString()));
        PonerCopia(id, null); AlRescatar(mio.Name); return null;
    }

    // ---- Extensiones y páginas ----
    public override Task<Agregado[]> Extensiones() => ConCopia("extensiones", Nube.Extensiones);
    public override Task<Puesta[]> MisExtensiones() => ConCopia("puestas", Nube.MisExtensiones);
    public override async Task AgregarExtension(string id, string[] permisos)
    {
        await Red(() => Nube.AgregarExtension(id, permisos));
        // Se descarga ya, para que funcione sin conexión aunque no se haya abierto.
        if (disco.Leer("extension:" + id) == null) try { await ArchivosExtension(id); } catch (Exception) { /* Se bajará al abrirla. */ }
    }
    public override async Task QuitarExtension(string id) { await Red(() => Nube.QuitarExtension(id)); disco.Poner("extension:" + id, null); }
    public override Task<Dictionary<string, string>> ArchivosExtension(string id) => ConCopia("extension:" + id, () => Nube.ArchivosExtension(id), "Esta extensión no se había abierto en este equipo. Necesita conexión la primera vez.");
    /// <summary>Sin conexión se sabe quién es, pero no hay código: solo lo da el servidor.</summary>
    public override async Task<Registro?> EntrarExtension(string id, bool aceptar)
    {
        try { var r = await Red(() => Nube.EntrarExtension(id, aceptar)); if (r != null) disco.Poner("registro:" + id, r.Id); return r; } catch (SinRed) { return new(disco.Leer("registro:" + id) ?? throw new SinRed(), ""); }
    }
    public override Task<Dictionary<string, Perfil>> Personas(IEnumerable<string> ids) { string[] l = [.. ids.Distinct()]; return l is [var uno] && uno == yo ? ConCopia("yo", () => Nube.Personas(l)) : Red(() => Nube.Personas(l)); }
    public override Task<Publicacion[]> Store() => ConCopia("store", Nube.Store);
    public override Task<Dictionary<string, string>> Leer(Publicacion p) => ConCopia("pagina:" + p.Id, () => Nube.Leer(p), "Esta página no se había abierto en este equipo. Necesita conexión la primera vez.");

    Datos DatosDe(string id) => Leido<Datos>("datos:" + id) ?? new(ImmutableDictionary<string, DatoExtension>.Empty, [], [], ImmutableDictionary<string, JsonNode?>.Empty);
    async Task SubirDatos(string id, Func<Func<Task<bool>>, Task<bool>> red)
    {
        foreach (var (clave, valor) in DatosDe(id).Cola)
        {
            // Si el servidor lo rechaza, insistir no serviría de nada.
            try { await red(async () => { await Nube.EscribirDato(id, false, clave, valor); return true; }); } catch (Exception e) when (e is not IceGloo.SinRed) { }
            var d = DatosDe(id); Poner("datos:" + id, d with { Cola = d.Cola.Remove(clave) });
        }
        MarcarCola(id, false);
    }
    public override Task<DatoExtension[]> LeerDatos(string id, bool comun, string clave, bool exacta) => comun ? Red(() => Nube.LeerDatos(id, true, clave, exacta)) : Con<DatoExtension[]>(cerrojoDatos, async () =>
    {
        try
        {
            if (colas.Contains(id)) await SubirDatos(id, Red);
            var lista = await Red(() => Nube.LeerDatos(id, false, clave, exacta)); var d = DatosDe(id); var nuevos = lista.Select(x => KeyValuePair.Create(x.Key, x));
            Poner("datos:" + id, exacta ? d with { Valores = d.Valores.Remove(clave).SetItems(nuevos), Vacias = lista.Length == 0 ? d.Vacias.Add(clave) : d.Vacias.Remove(clave) }
                : d with { Valores = d.Valores.RemoveRange(d.Valores.Keys.Where(k => k.StartsWith(clave, StringComparison.Ordinal))).SetItems(nuevos), Vacias = d.Vacias.Except(lista.Select(x => x.Key)), Listas = lista.Length < MaximoLista ? d.Listas.Add(clave) : d.Listas.Remove(clave) });
            return lista;
        }
        catch (SinRed)
        {
            var d = DatosDe(id); if (exacta ? !d.Sabe(clave) : !d.Cubre(clave)) throw;
            return [.. d.Valores.Values.Where(x => exacta ? x.Key == clave : x.Key.StartsWith(clave, StringComparison.Ordinal)).OrderByDescending(x => Logica.Momento(x.UpdatedAt))];
        }
    });
    public override Task EscribirDato(string id, bool comun, string clave, JsonNode? valor) => comun ? Red(() => Nube.EscribirDato(id, true, clave, valor)) : Con(cerrojoDatos, async () =>
    {
        var subido = true; try { await Red(() => Nube.EscribirDato(id, false, clave, valor)); } catch (SinRed) { MarcarCola(id, true); subido = false; }
        var d = DatosDe(id); var dato = new DatoExtension(clave, valor?.DeepClone(), null, true, DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        Poner("datos:" + id, d with { Valores = valor == null ? d.Valores.Remove(clave) : d.Valores.SetItem(clave, dato), Vacias = valor == null ? d.Vacias.Add(clave) : d.Vacias.Remove(clave), Cola = subido ? d.Cola.Remove(clave) : d.Cola.SetItem(clave, valor?.DeepClone()) });
        return true;
    });
}
