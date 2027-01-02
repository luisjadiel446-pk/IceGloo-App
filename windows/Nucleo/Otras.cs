namespace IceGloo;

public class Tienda(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    Publicacion[] todas = [];
    public Publicacion[] Todas { get => todas; private set => Pon(ref todas, value); }
    protected override async Task<Action> Leer() { var t = await F.Store(); return () => Todas = t; }
    public string? Imagen(Publicacion p) => p.Images?.FirstOrDefault() is { } i ? F.EnlaceArchivo(i) : null;
    async void Anotar(Publicacion p) { try { await F.AnotarUso(p.Id); } catch (Exception) { /* Contar un uso no debe estorbar. */ } }
    public Task Abrir(Publicacion p, Action<EnVisor> ver) { Anotar(p); return Hacer(async () => ver(new(p.Id, await F.Leer(p), p.MainFile ?? p.Files![0].Name, p.Fullscreen, p.Orientation, p.Title))); }
    public string EnlaceDescarga(Publicacion p) { Anotar(p); return Enlace(F, p.Files![0]); }
    internal static string Enlace(IFuente f, Archivo a) => f.EnlaceArchivo(a.Path) + "?download=" + Uri.EscapeDataString(a.Name);
    public Task Puntuar(Publicacion p, int n) => Hacer(async () => { await F.Puntuar(p.Id, n); await Releer(); }, "Gracias por tu valoración.");
    public Task Retirar(Publicacion p) => Hacer(async () => { await F.Retirar(p); await Releer(); }, "Publicación retirada.");
    public Task SubirApp(string nombre, byte[] datos, Ficha ficha, byte[]? icono, Action luego) => Hacer(async () => { await F.Publicar(ficha, icono, null, null, nombre, [(nombre, datos)]); await Releer(); }, "Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego);
}

public class Biblioteca(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    public Publicacion[] Mias { get; private set; } = [];
    /// <summary>Usos de los últimos 30 días; el último es hoy.</summary>
    public (DateOnly Dia, long Usos)[] PorDia { get; private set; } = [];
    public Version[] Versiones { get; private set; } = [];
    public Dictionary<string, string> Proyectos { get; private set; } = [];
    public Dictionary<string, Perfil> Personas { get; private set; } = [];
    protected override async Task<Action> Leer()
    {
        var store = F.Store(); var usos = F.Usos(); var nombres = F.Proyectos(); var log = F.Versiones(null, 100);
        await Task.WhenAll(store, usos, nombres, log);
        var gente = await F.Personas(log.Result.Select(v => v.SavedBy).OfType<string>());
        var sumas = usos.Result.GroupBy(u => u.Day).ToDictionary(g => g.Key, g => g.Sum(u => u.Uses));
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow); // la base cuenta los días en hora universal
        return () =>
        {
            PorDia = [.. Enumerable.Range(0, 30).Select(i => hoy.AddDays(i - 29)).Select(d => (d, sumas.GetValueOrDefault(d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))))];
            Mias = [.. store.Result.Where(p => p.OwnerId == Yo)]; Proyectos = nombres.Result.ToDictionary(p => p.Id, p => p.Name); Versiones = log.Result; Personas = gente; Avisar();
        };
    }
    public string? Imagen(Publicacion p) => p.Images?.FirstOrDefault() is { } i ? F.EnlaceArchivo(i) : null;
}

public class Grupos(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    Grupo[] grupos = []; Miembro[] miembros = []; Proyecto[] proyectos = []; Grupo? abierto; string[]? compartidos; MensajeGrupo[]? mensajes; Dictionary<string, Perfil> personas = [];
    public Grupo[] Todos { get => grupos; private set => Pon(ref grupos, value); }
    public Proyecto[] Proyectos { get => proyectos; private set => Pon(ref proyectos, value); }
    public Grupo? Abierto { get => abierto; private set => Pon(ref abierto, value); }
    public string[]? Compartidos { get => compartidos; private set => Pon(ref compartidos, value); }
    public MensajeGrupo[]? Mensajes { get => mensajes; private set => Pon(ref mensajes, value); }
    public string? Foto(string id) => F.Foto(personas.GetValueOrDefault(id)?.Avatar);
    public string Nombre(string id) => personas.GetValueOrDefault(id)?.Nombre ?? "Antiguo miembro";
    public string Usuario(string id) => personas.GetValueOrDefault(id)?.Username ?? "usuario";
    public Miembro[] De(Grupo g) => [.. miembros.Where(m => m.GroupId == g.Id)];
    Miembro? Mio(Grupo g) => miembros.FirstOrDefault(m => m.GroupId == g.Id && m.UserId == Yo);
    public string? MiRol(Grupo g) => Mio(g)?.Role;
    public bool Invitado(Grupo g) => Mio(g)?.Status == "invited";

    protected override async Task<Action> Leer()
    {
        var lista = F.Grupos(); var suyos = F.Proyectos(); var gente = F.Miembros();
        await Task.WhenAll(lista, suyos, gente);
        var caras = await F.Personas(gente.Result.Select(m => m.UserId));
        var id = Abierto?.Id;
        var dentro = id == null ? null : await F.ProyectosDeGrupo(id);
        var textos = id == null ? null : await LeerMensajes(id, caras);
        return () =>
        {
            Pon(ref personas, caras); Pon(ref miembros, gente.Result); Todos = lista.Result; Proyectos = suyos.Result;
            if (Abierto?.Id != id) return; // se ha abierto o cerrado un grupo mientras llegaba
            Abierto = Todos.FirstOrDefault(g => g.Id == id && !Invitado(g));
            if (Abierto != null) { Compartidos = dentro; Mensajes = textos; }
        };
    }
    async Task<MensajeGrupo[]> LeerMensajes(string grupo, Dictionary<string, Perfil> caras)
    {
        var m = await F.MensajesGrupo(grupo);
        // Quien ya no está en el grupo también tiene nombre en sus mensajes.
        var nuevos = m.Select(x => x.UserId).Distinct().Where(x => !caras.ContainsKey(x)).ToArray();
        if (nuevos.Length > 0) foreach (var (id, p) in await F.Personas(nuevos)) caras[id] = p;
        return m;
    }
    public async Task MirarChat()
    {
        if (Abierto is not { } g) return;
        try { var caras = new Dictionary<string, Perfil>(personas); var m = await LeerMensajes(g.Id, caras); if (Abierto?.Id == g.Id) { Pon(ref personas, caras); Mensajes = m; } } catch (Exception) { /* Se volverá a mirar en unos segundos. */ }
    }
    public void Entrar(Grupo g) { Compartidos = null; Mensajes = null; Abierto = g; _ = Cargar(); }
    public void Salir() { Mensajes = null; Aviso = null; Abierto = null; }
    public Task Crear(string nombre, string descripcion, Action luego) => Hacer(async () => { var g = await F.CrearGrupo(nombre.Trim(), descripcion.Trim()); await Releer(); Entrar(g); }, luego: luego);
    public Task Responder(Grupo g, bool si) => Hacer(async () => { await (si ? F.AceptarGrupo(g.Id) : F.QuitarMiembro(g.Id, Yo)); await Releer(); }, si ? "Ya estás en el grupo." : null);
    public Task Invitar(string usuario, string rol, Action luego)
    {
        var limpio = usuario.Trim().TrimStart('@').ToLowerInvariant();
        if (!Logica.UsuarioValido(limpio)) { Fallo("Escribe su nombre de usuario, no su correo."); return Task.CompletedTask; }
        return Hacer(async () => { if (!await F.InvitarAlGrupo(Abierto!.Id, limpio, rol)) throw new Explicado("No existe nadie con ese nombre de usuario."); await Releer(); }, "Invitación enviada. La verá en su sección Grupos.", luego);
    }
    public Task Quitar(Miembro m) => Hacer(async () => { await F.QuitarMiembro(m.GroupId, m.UserId); await Releer(); }, "Ya no está en el grupo.");
    public Task PonerRol(Miembro m, string rol) => Hacer(async () => { await F.PonerRol(m.GroupId, m.UserId, rol); await Releer(); }, "Rol cambiado.");
    public Task Compartir(string proyecto) => Hacer(async () => { await F.Compartir(Abierto!.Id, proyecto); await Releer(); }, "Proyecto añadido.");
    public Task DejarDeCompartir(string proyecto) => Hacer(async () => { await F.DejarDeCompartir(Abierto!.Id, proyecto); await Releer(); }, "Proyecto quitado del grupo.");
    public Task Abandonar() => Hacer(async () => { var g = Abierto!; await (g.OwnerId == Yo ? F.BorrarGrupo(g.Id) : F.QuitarMiembro(g.Id, Yo)); Abierto = null; await Releer(); });
    public Task Escribir(string texto, Action luego)
    {
        if (Abierto is not { } g || string.IsNullOrWhiteSpace(texto)) return Task.CompletedTask;
        return Hacer(async () => { await F.EscribirGrupo(g.Id, texto.Trim()); await MirarChat(); }, luego: luego);
    }
}

/// <summary>El chat con tus IA. Todo es del proyecto elegido.</summary>
public class EquipoIA(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    string? proyecto; Proyecto[] proyectos = []; MensajeIA[] mensajes = []; Tarea[] tareas = []; Agente[] agentes = []; Memoria memoria = new();
    public string? Proyecto { get => proyecto; private set => Pon(ref proyecto, value); }
    public Proyecto[] Proyectos { get => proyectos; private set => Pon(ref proyectos, value); }
    public MensajeIA[] Mensajes { get => mensajes; private set => Pon(ref mensajes, value); }
    public Tarea[] Tareas { get => tareas; private set => Pon(ref tareas, value); }
    public Agente[] Agentes { get => agentes; private set => Pon(ref agentes, value); }
    public Memoria Memoria { get => memoria; private set => Pon(ref memoria, value); }
    protected override async Task<Action> Leer()
    {
        var mios = F.Proyectos(); var id = await F.ProyectoIA();
        var a = F.Agentes(id); var t = id == null ? Task.FromResult<Tarea[]>([]) : F.Tareas(id); var m = id == null ? Task.FromResult(new Memoria()) : F.Memoria(id); var c = id == null ? Task.FromResult<MensajeIA[]>([]) : F.MensajesIA(id);
        await Task.WhenAll(mios, a, t, m, c);
        return () => { Proyecto = id; Mensajes = c.Result; Tareas = t.Result; Memoria = m.Result; Agentes = a.Result; Proyectos = [.. mios.Result.Where(p => p.OwnerId == Yo)]; };
    }
    Task Con(Func<string, Task> hacer, string? hecho = null, Action? luego = null) => Proyecto is { } p ? Hacer(() => hacer(p), hecho, luego) : Task.CompletedTask;
    public Task Elegir(string id) => Hacer(async () => { await F.PonerProyectoIA(id); await Releer(); });
    public Task Escribir(string texto, Action luego) => string.IsNullOrWhiteSpace(texto) ? Task.CompletedTask : Con(async p => { await F.EscribirIA(p, texto.Trim()); Mensajes = await F.MensajesIA(p); }, luego: luego);
    public Task Vaciar() => Con(async p => { await F.VaciarChat(p); Mensajes = []; }, "Chat vaciado.");
    public Task NuevaTarea(string titulo) => string.IsNullOrWhiteSpace(titulo) ? Task.CompletedTask : Con(async p => { var t = titulo.Trim(); await F.NuevaTarea(p, t.Length > 200 ? t[..200] : t); Tareas = await F.Tareas(p); });
    public Task Cambiar(Tarea t) => Con(async p => { await F.CambiarTarea(t); Tareas = await F.Tareas(p); });
    public Task Borrar(Tarea t) => Con(async p => { await F.BorrarTarea(t.Id); Tareas = await F.Tareas(p); });
    public Task GuardarMemoria(Memoria m, Action luego) => Con(async p => { await F.GuardarMemoria(p, m); Memoria = m; }, "Memoria guardada.", luego);
    public Task GuardarAgente(Agente a) { if (Proyecto == null) Fallo("Elige primero un proyecto."); return Con(async p => { await F.GuardarAgente(p, a); Agentes = await F.Agentes(p); }, "Guardado."); }
}

public class Colaborar(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    public Proyecto[] Equipos { get; private set; } = [];
    public ILookup<string, string> Invitados { get; private set; } = Array.Empty<Invitado>().ToLookup(i => i.ProjectId, i => i.Email);
    protected override async Task<Action> Leer()
    {
        var p = F.Proyectos(); var i = F.Invitados(); await Task.WhenAll(p, i);
        return () => { Invitados = i.Result.ToLookup(x => x.ProjectId, x => x.Email); Equipos = [.. p.Result.Where(x => x.IsTeam)]; Avisar(); };
    }
    public Task Invitar(Proyecto p, string correo) => Hacer(async () => { await F.Invitar(p.Id, correo.Trim().ToLowerInvariant()); await Releer(); }, "Invitación guardada. Verá el proyecto al entrar con ese correo.");
    public Task Quitar(Proyecto p, string correo) => Hacer(async () => { await F.QuitarInvitado(p.Id, correo); await Releer(); }, "Ya no tiene acceso.");
    public Task Salir(Proyecto p) => Hacer(async () => { await F.QuitarInvitado(p.Id, F.Correo); await Releer(); }, "Has salido del equipo.");
}

public class Conectores(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    string[] modelos = []; (string Url, PruebaMcp Datos)? prueba;
    public AppConectada[] Apps { get; private set; } = [];
    public Agente[] Ias { get; private set; } = [];
    /// <summary>null si ese servidor, que es aparte, no responde.</summary>
    public ConexionMcp[]? Conexiones { get; private set; } = [];
    public string[] Modelos { get => modelos; set => Pon(ref modelos, value); }
    public (string Url, PruebaMcp Datos)? Prueba { get => prueba; set => Pon(ref prueba, value); }
    protected override async Task<Action> Leer()
    {
        async Task<ConexionMcp[]?> Aparte() { try { return await F.Conexiones(); } catch (Exception) { return null; } }
        var a = F.Apps(); var i = F.Agentes(null); var c = Aparte(); await Task.WhenAll(a, i, c);
        return () => { Apps = a.Result; Ias = [.. i.Result.Where(x => x.Proveedor != null)]; Conexiones = c.Result; Avisar(); };
    }
    public Task Revocar(AppConectada a) => Hacer(async () => { await F.Revocar(a.Id); await Releer(); }, "Acceso quitado.");
    public Task BuscarModelos(string proveedor, string clave) => Hacer(async () => { Modelos = []; Modelos = await F.Modelos(proveedor, clave.Trim()); if (Modelos.Length == 0) throw new Explicado("Esa clave no tiene modelos."); });
    public Task Agregar(string nombre, string proveedor, string clave, string modelo, bool escribe, Action luego)
    {
        if (string.IsNullOrWhiteSpace(nombre)) { Fallo("Escribe un nombre para la IA."); return Task.CompletedTask; }
        return Hacer(async () => { await F.AgregarIA(nombre.Trim(), proveedor, clave.Trim(), modelo, escribe); await Releer(); }, "IA agregada.", () => { Modelos = []; luego(); });
    }
    public Task Quitar(Agente a) => Hacer(async () => { await F.QuitarIA(a.Id); await Releer(); }, "IA quitada y clave borrada.");
    public Task Probar(string url) => Hacer(async () => { Prueba = null; Prueba = (url.Trim(), await F.ProbarConexion(url.Trim())); });
    public Task Guardar(string nombre, Action luego)
    {
        if (Prueba is not { } p) return Task.CompletedTask;
        if (string.IsNullOrWhiteSpace(nombre)) { Fallo("Escribe un nombre para la conexión."); return Task.CompletedTask; }
        return Hacer(async () => { await F.GuardarConexion(nombre.Trim(), p.Url); Prueba = null; await Releer(); }, "Conexión guardada.", luego);
    }
    public Task Borrar(ConexionMcp c) => Hacer(async () => { await F.BorrarConexion(c.Id); await Releer(); }, "Conexión eliminada.");
}

public record TerminalAbierta(string Proyecto, string Nombre, bool Aislada, bool Servidor, string Equipo);
public class Termux(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    TerminalAbierta[] abiertas = []; PermisoTerminal[] permisos = []; ComandoTerminal[] pendientes = [], hechos = []; Dictionary<string, string> nombres = []; bool automaticos;
    public TerminalAbierta[] Abiertas { get => abiertas; private set => Pon(ref abiertas, value); }
    /// <summary>Las IA que pueden trabajar sin preguntar mientras siga abierto ese servidor.</summary>
    public PermisoTerminal[] Permisos { get => permisos; private set => Pon(ref permisos, value); }
    public bool PuedeTodo(ComandoTerminal c) => Abiertas.Any(a => a.Servidor && a.Proyecto == c.ProjectId);
    public ComandoTerminal[] Pendientes { get => pendientes; private set => Pon(ref pendientes, value); }
    public ComandoTerminal[] Hechos { get => hechos; private set => Pon(ref hechos, value); }
    public Dictionary<string, string> Nombres { get => nombres; private set => Pon(ref nombres, value); }
    public bool Automaticos { get => automaticos; private set => Pon(ref automaticos, value); }
    protected override async Task<Action> Leer()
    {
        var s = F.Terminales(); var a = F.Automaticos(); var p = F.Proyectos(); var c = F.Comandos(); var q = F.PermisosTerminal(); await Task.WhenAll(s, a, p, c, q);
        var ahora = DateTimeOffset.UtcNow;
        return () =>
        {
            Nombres = p.Result.ToDictionary(x => x.Id, x => x.Name);
            var vivas = s.Result.Where(x => Logica.Momento(x.SeenAt) > ahora.AddSeconds(-30)).ToArray();
            Abiertas = [.. vivas.Select(x => new TerminalAbierta(x.ProjectId, Nombres.GetValueOrDefault(x.ProjectId, "proyecto"), x.Isolated, x.Session != null, x.Info))];
            Permisos = [.. q.Result.Where(x => vivas.Any(v => v.Session == x.Session))];
            bool Espera(ComandoTerminal x) => x.Status == "pendiente" && Logica.Momento(x.CreatedAt) > ahora.AddMinutes(-10);
            Pendientes = [.. c.Result.Where(Espera).Reverse()]; Hechos = [.. c.Result.Where(x => !Espera(x)).Reverse()]; Automaticos = a.Result;
        };
    }
    public Task Decidir(ComandoTerminal c, bool si) => Hacer(async () => { var bien = await F.Decidir(c.Id, si); await Releer(); if (!bien) throw new Explicado("Ese comando ya no espera respuesta."); });
    public Task PermitirTodo(ComandoTerminal c) => Hacer(async () => { var bien = await F.PermitirTodo(c.Id); await Releer(); if (!bien) throw new Explicado("Ya no se puede: la terminal se cerró o ese comando caducó."); });
    public Task QuitarPermiso(PermisoTerminal x) => Hacer(async () => { await F.QuitarPermiso(x.ClientId); await Releer(); }, $"{x.Name} tendrá que volver a pedirte permiso.");
    public Task PonerAutomaticos(bool si) => Hacer(async () => { await F.PonerAutomaticos(si); Automaticos = si; });
}

public enum PestanaAdmin { Revision, Extensiones, Store, Cuentas, Registro }
public class Admin(IFuente f, CancellationToken vida) : Seccion(f, vida)
{
    PestanaAdmin pestana;
    public Totales? Totales { get; private set; }
    public PestanaAdmin Pestana { get => pestana; private set => Pon(ref pestana, value); }
    public ArticuloAdmin[] Articulos { get; private set; } = [];
    public CuentaAdmin[] Cuentas { get; private set; } = [];
    public Apunte[] Registro { get; private set; } = [];
    public Envio[] Envios { get; private set; } = [];
    public Desarrollador[] Desarrolladores { get; private set; } = [];
    /// <summary>Nombres de usuario con el plan Pro.</summary>
    public HashSet<string> Pros { get; private set; } = [];
    public IReadOnlyDictionary<string, Perfil> Autores { get; private set; } = new Dictionary<string, Perfil>();
    public string Busca { get; set; } = "";
    protected override async Task<Action> Leer()
    {
        async Task<Totales?> Contar() { try { return await F.Totales(); } catch (Exception) { return null; } }
        var t = Contar(); var cual = Pestana; Action poner;
        switch (cual)
        {
            case PestanaAdmin.Extensiones:
                var d = F.Desarrolladores(); var e = (await F.Envios()).Where(x => x.Status == "pendiente").ToArray(); var gente = await F.Personas(e.Select(x => x.OwnerId).Distinct()); var devs = await d;
                poner = () => { Envios = e; Autores = gente; Desarrolladores = devs; }; break;
            case PestanaAdmin.Cuentas: var pros = F.Pros(); var c = await F.Cuentas(Busca); var ps = await pros; poner = () => { Cuentas = c; Pros = [.. ps.Select(x => x.Username)]; }; break;
            case PestanaAdmin.Registro: var r = await F.Registro(false); poner = () => Registro = r; break;
            default: var a = await F.Articulos(cual == PestanaAdmin.Revision, Busca); poner = () => Articulos = a; break;
        }
        var totales = await t;
        return () => { if (Pestana == cual) poner(); Totales = totales ?? Totales; Avisar(); };
    }
    public void Ver(PestanaAdmin p) { Articulos = []; Busca = ""; Pestana = p; _ = Cargar(); }
    public string? Enlace(ArticuloAdmin a) => a.Files?.FirstOrDefault() is { } x ? Tienda.Enlace(F, x) : null;
    Task YLeer(Func<Task> hacer, string hecho) => Hacer(async () => { await hacer(); await Releer(); }, hecho);
    public Task Revisar(ArticuloAdmin a, bool bien, string motivo = "") => YLeer(() => F.Revisar(a, bien, motivo), bien ? "Aprobado: ya se ve en la Store." : "Rechazado. Su autor verá el motivo.");
    public Task Ocultar(ArticuloAdmin a) => YLeer(() => F.Ocultar(a.Id, !a.Hidden), a.Hidden ? "Restaurada." : "Retirada de la Store.");
    public Task Borrar(ArticuloAdmin a) => YLeer(() => F.BorrarArticulo(a.Id), "Borrada.");
    public Task Recuperar(CuentaAdmin c) => Hacer(() => F.EnviarRecuperacion(c.Id), "Correo enviado.");
    public Task PonerCorreo(CuentaAdmin c, string nuevo) => YLeer(() => F.CambiarCorreoDe(c.Id, nuevo.Trim()), "Correo cambiado y recuperación enviada.");
    public Task Suspender(CuentaAdmin c) => YLeer(() => F.Suspender(c.Id, !c.Suspended), c.Suspended ? "Cuenta reactivada." : "Cuenta suspendida.");
    public Task Restablecer(CuentaAdmin c) => YLeer(() => F.RestablecerPerfil(c.Id), "Perfil restablecido.");
    /// <summary>Se prueba con datos inventados: lo que aún no se ha revisado no ve nada de la cuenta.</summary>
    public Task Probar(Envio e, Action<EnVisor> ver) => Hacer(async () =>
    {
        var a = await F.ArchivosEnvio(e.Id); var x = Extensible.Leer(a); var cual = x.Pagina ?? throw new Explicado("Solo cambia los colores: míralos en su código.");
        ver(new("envio-" + e.Id, a, cual, Titulo: e.Name, Puente: new PuentePrueba(x, () => ("ejemplo", Estudio.Plantilla))));
    });
    public Task Codigo(Envio e, Action<Dictionary<string, string>> luego) => Hacer(async () => luego(await F.ArchivosEnvio(e.Id)));
    public Task Revisar(Envio e, bool bien, string motivo = "") => YLeer(() => F.RevisarEnvio(e.Id, bien, motivo), bien ? "Aprobada: ya se ve en la Store." : "Rechazada. Su autor verá el motivo.");
    public Task Desarrollador(string usuario, bool si) { var u = usuario.Trim().TrimStart('@'); return YLeer(() => F.PonerDesarrollador(u, si), si ? $"@{u} ya puede crear extensiones." : $"@{u} ya no puede publicar extensiones."); }
    public Task Pro(string usuario, bool si) => YLeer(() => F.PonerPro(usuario, si), si ? $"@{usuario} ya tiene el plan Pro." : $"@{usuario} vuelve al plan Gratis.");
    public Task Exportar(Func<Apunte[], Task> luego) => Hacer(async () => await luego(await F.Registro(true)));
}
