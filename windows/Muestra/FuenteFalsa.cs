using System.Globalization;

namespace IceGloo;

/// <summary>Datos inventados para las pruebas y las capturas. No entran en la app que se instala.</summary>
public class FuenteFalsa : IFuente
{
    static readonly DateTimeOffset Ahora = DateTimeOffset.UtcNow;
    static string Hace(double segundos) => Ahora.AddSeconds(-segundos).ToString("O", CultureInfo.InvariantCulture);
    public static readonly Publicacion[] Publicaciones =
    [
        new("a", "yo", "Laberinto de hielo", "Escapa antes de que se derrita el suelo. Tres niveles y marcador.", "juego", Files: [new("index.html", "yo/a/index.html")], Downloads: 1240, Rating: 4.6, Votes: 38, Version: "1.2"),
        new("b", "otra", "Panadería Sol", "Carta, horario y pedidos por mensaje.", "web", Files: [new("index.html", "otra/b/index.html")], Downloads: 87, Rating: 4, Votes: 2),
        new("e", "bea", "Notas rápidas", "Un bloc de notas para el escritorio.", "windows", Files: [new("notas.exe", "bea/e/0.exe")], Downloads: 310, Rating: 4.2, Votes: 11, Version: "1.0"),
        new("c", "yo", "Marcador de pádel", "Lleva la cuenta desde el móvil.", "apk", Files: [new("marcador.apk", "yo/c/marcador.apk")], Version: "0.9", Review: "pendiente"),
        new("d", "yo", "Linterna", "", "apk", Files: [new("linterna.apk", "yo/d/linterna.apk")], Review: "rechazado", ReviewNote: "Pide permisos que no necesita."),
    ];
    public List<string> Hechos { get; } = [];
    public ProyectoLleno ServidorTiene = new("p1", "yo", "Laberinto de hielo", Estudio.Plantilla.Archivos.SetItem("js/juego.js", "// Niveles\nconst nivel = 3;\nfunction empezar() {\n  return \"listo\";\n}\n").SetItem("img/logo.svg", "<svg/>"), "index.html", false, Hace(60));
    static Task<T> Da<T>(T valor) => Task.FromResult(valor);
    Task Hecho(string que) { Hechos.Add(que); return Task.CompletedTask; }

    public string Yo => "yo";
    public string Correo => "ana@correo.com";
    public string? Foto(string? ruta) => null;
    public string EnlaceArchivo(string ruta) => "https://ejemplo.invalid/" + ruta;
    public virtual Task<Proyecto[]> Proyectos() => Da<Proyecto[]>([new("p1", ServidorTiene.Name, "yo", false, Hace(9000), ServidorTiene.UpdatedAt), new("p2", "Web de la panadería", "yo", true, Hace(90000), Hace(4000)), new("p3", "Marcador", "bea", true, Hace(90000), Hace(80000))]);
    public virtual Task<ProyectoLleno?> Proyecto(string id) => Da<ProyectoLleno?>(ServidorTiene with { Id = id });
    public virtual Task<string?> Cambiado(string id) => Da<string?>(ServidorTiene.UpdatedAt);
    public virtual Task<ProyectoLleno?> Guardar(string id, IReadOnlyDictionary<string, string> poner, IReadOnlyList<string> quitar, string? nombre, string? principal)
    {
        Hechos.Add($"guardar [{string.Join(", ", poner.Keys.Order())}] [{string.Join(", ", quitar)}]");
        ServidorTiene = ServidorTiene with { Files = ServidorTiene.Files!.SetItems(poner).RemoveRange(quitar), Name = nombre ?? ServidorTiene.Name, MainFile = principal ?? ServidorTiene.MainFile, UpdatedAt = Logica.Momento(ServidorTiene.UpdatedAt).AddSeconds(1).ToString("O", CultureInfo.InvariantCulture) };
        return Da<ProyectoLleno?>(ServidorTiene with { Id = id });
    }
    public virtual Task<ProyectoLleno> Crear(Contenido c, bool equipo, string? id = null) { ServidorTiene = new("nuevo", "yo", c.Nombre, c.Archivos, c.Principal, equipo, Hace(0)); Hechos.Add("crear " + c.Nombre); return Da(ServidorTiene); }
    public Task BorrarProyecto(string id) => Hecho("borrar " + id);
    public Task<Version[]> Versiones(string? proyecto, int cuantas) => Da<Version[]>([new(3, "p1", "js/juego.js", "yo", true, Hace(300)), new(2, "p1", "index.html", "yo", false, Hace(4000)), new(1, "p3", "styles.css", "bea", false, Hace(90000))]);
    public Task<ProyectoLleno?> Restaurar(long version) => Da<ProyectoLleno?>(ServidorTiene);
    public Task<Invitado[]> Invitados() => Da<Invitado[]>([new("p2", "bea@correo.com"), new("p3", "ana@correo.com")]);
    public Task Invitar(string proyecto, string correo) => Hecho($"invitar {proyecto} {correo}");
    public Task QuitarInvitado(string proyecto, string correo) => Hecho($"quitar {proyecto} {correo}");
    public Task<Dictionary<string, Perfil>> Personas(IEnumerable<string> ids) => Da(new Perfil[] { new("yo", "ana_01", null, "Ana Ruiz"), new("bea", "bea", null, "Bea Sol"), new("leo", "leo_dev") }.Where(p => ids.Contains(p.UserId)).ToDictionary(p => p.UserId));

    public Task<Publicacion[]> Store() => Da(Publicaciones);
    public Task<Publicacion?> PublicacionDe(string proyecto) => Da<Publicacion?>(null);
    public Task Publicar(Ficha ficha, byte[]? icono, Publicacion? anterior, string? proyecto, string principal, IReadOnlyList<(string Nombre, byte[] Datos)> archivos) => Hecho($"publicar {ficha.Titulo} {principal} {archivos.Count}");
    public Task Retirar(Publicacion p) => Hecho("retirar " + p.Id);
    public Task Puntuar(string id, int estrellas) => Hecho($"puntuar {id} {estrellas}");
    public Task AnotarUso(string id) => Hecho("uso " + id);
    public Task<Uso[]> Usos() => Da(Enumerable.Range(0, 30).Select(i => new Uso("a", DateTime.UtcNow.AddDays(-i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), (i * 7 + 3) % 19)).ToArray());
    public Task<Dictionary<string, string>> Leer(Publicacion p) => Da(Estudio.Plantilla.Archivos.ToDictionary());
    public Task<Compilacion[]> Compilaciones() => Da<Compilacion[]>([new("k2", "Laberinto", "listo", Hace(4000), "windows"), new("k1", "Laberinto", "error", Hace(9000))]);
    public Task Compilar(string proyecto, string titulo, byte[]? icono, string plataforma) => Hecho($"compilar {proyecto} {titulo} {plataforma}");
    public Task<Descarga> Descarga(string id) => Da(new Descarga("https://ejemplo.invalid/laberinto.exe", "laberinto.exe"));
    public Task<byte[]> Bajar(string enlace) => Da<byte[]>([1, 2, 3]);

    public virtual Task<Grupo[]> Grupos() => Da<Grupo[]>([new("g1", "Estudio Norte", "Juegos pequeños los fines de semana", "yo"), new("g2", "Clase de diseño", "Trabajos del trimestre", "bea")]);
    public Task<Miembro[]> Miembros() => Da<Miembro[]>([new("g1", "yo", "owner", "active"), new("g1", "bea", "admin", "active"), new("g1", "leo", "viewer", "invited"), new("g2", "bea", "owner", "active"), new("g2", "yo", "member", "invited")]);
    public Task<Grupo> CrearGrupo(string nombre, string descripcion) { Hechos.Add("grupo " + nombre); return Da(new Grupo("g1", nombre, descripcion, "yo")); }
    public Task BorrarGrupo(string id) => Hecho("borrar grupo " + id);
    public Task AceptarGrupo(string id) => Hecho("aceptar " + id);
    public Task QuitarMiembro(string grupo, string persona) => Hecho($"quitar {grupo} {persona}");
    public Task<bool> InvitarAlGrupo(string grupo, string usuario, string rol) { Hechos.Add($"invitar {grupo} {usuario} {rol}"); return Da(usuario != "nadie"); }
    public Task PonerRol(string grupo, string persona, string rol) => Hecho($"rol {persona} {rol}");
    public Task<string[]> ProyectosDeGrupo(string grupo) => Da<string[]>(["p1"]);
    public Task Compartir(string grupo, string proyecto) => Hecho("compartir " + proyecto);
    public Task DejarDeCompartir(string grupo, string proyecto) => Hecho("dejar " + proyecto);
    public Task<MensajeGrupo[]> MensajesGrupo(string grupo) => Da<MensajeGrupo[]>([new(1, "bea", "He subido el segundo nivel. ¿Lo pruebas?", Hace(500)), new(2, "yo", "Voy. El salto va mucho mejor ahora.", Hace(300)), new(3, "bea", "¡Genial! Me falta el sonido.", Hace(60))]);
    public Task EscribirGrupo(string grupo, string texto) => Hecho("escribir " + texto);

    public Task<string?> ProyectoIA() => Da<string?>("p1");
    public Task PonerProyectoIA(string id) => Hecho("elegir " + id);
    public Task<MensajeIA[]> MensajesIA(string proyecto) => Da<MensajeIA[]>([new(1, null, "Tú", "@Claude revisa el menú del juego en móviles.", Hace(900)), new(2, "c1", "Claude", "Hecho: el menú ya cabe a 320 px. @Gemini, ¿pruebas el salto?", Hace(700)), new(3, "c2", "Gemini", "El salto funciona. Queda ajustar el sonido.", Hace(100))]);
    public Task EscribirIA(string proyecto, string texto) => Hecho("ia " + texto);
    public Task VaciarChat(string proyecto) => Hecho("vaciar " + proyecto);
    public Task<Tarea[]> Tareas(string proyecto) => Da<Tarea[]>([new(1, "Ajustar el sonido del salto", "c2", "en_proceso"), new(2, "Menú en pantallas pequeñas", "c1", "terminada")]);
    public Task NuevaTarea(string proyecto, string titulo) => Hecho("tarea " + titulo);
    public Task CambiarTarea(Tarea t) => Hecho($"tarea {t.Id} {t.Status} {t.Assignee}");
    public Task BorrarTarea(long id) => Hecho("borrar tarea " + id);
    public Task<Memoria> Memoria(string proyecto) => Da(new Memoria("Juego de laberintos", "Menú", "Sonido"));
    public Task GuardarMemoria(string proyecto, Memoria m) => Hecho("memoria " + m.Summary);
    public Task<Agente[]> Agentes(string? proyecto) => Da<Agente[]>([new("c1", "Claude", "Revisa y coordina", true), new("c2", "Gemini", "", false, "gemini", "gemini-3-flash", "La clave ya no sirve.")]);
    public Task GuardarAgente(string proyecto, Agente a) => Hecho("agente " + a.Alias);
    public Task<string[]> Modelos(string proveedor, string clave) => Da<string[]>(["gemini-3-flash", "gemini-3-pro"]);
    public Task AgregarIA(string nombre, string proveedor, string clave, string modelo, bool escribe) => Hecho($"ia {nombre} {modelo}");
    public Task QuitarIA(string id) => Hecho("quitar ia " + id);
    public Task<AppConectada[]> Apps() => Da<AppConectada[]>([new("c1", "Claude", true, false, Hace(90000), Hace(200))]);
    public Task Revocar(string id) => Hecho("revocar " + id);
    public virtual Task<ConexionMcp[]> Conexiones() => Da<ConexionMcp[]>([new("m1", "Documentación", "https://docs.ejemplo.com/mcp", [new("a"), new("b"), new("c"), new("d")], Hace(7000))]);
    public Task<PruebaMcp> ProbarConexion(string url) => Da(new PruebaMcp("Docs", "1.0", [new("buscar")]));
    public Task GuardarConexion(string nombre, string url) => Hecho("conexion " + nombre);
    public Task BorrarConexion(string id) => Hecho("borrar conexion " + id);

    public static readonly Agregado[] Extendidas =
    [
        new("x1", "Notas", "Notas para ti y un tablón para todos los que la usan.", "1.0", ["perfil"], "index.html", null),
        new("x2", "Aurora", "Verdes y violetas para toda la app.", "1.0", [], null, System.Text.Json.Nodes.JsonNode.Parse(Extensible.Plantilla("aspecto")[Extensible.Ficha])!["tema"]!.ToJsonString()),
        new("x3", "Panel de grupos", "Tareas y calendario para cada grupo.", "2.1", ["grupos", "internet:api.ejemplo.com", "perfil"], "index.html", null, Icon: Extensible.Plantilla("seccion")["icono.png"]),
        new("x4", "El tiempo", "La temperatura de tu ciudad, en Inicio.", "1.0", ["internet:api.open-meteo.com", "internet:geocoding-api.open-meteo.com"], null, null, Panel: "index.html", PanelHeight: 150),
        new("x5", "Revisor", "Avisa de lo que conviene arreglar en un proyecto.", "1.0", ["proyectos"], null, null, Tool: "index.html"),
    ];
    public List<Puesta> Puestas { get; } = [new("x1", ["perfil"]), new("x2", []), new("x3", ["grupos", "internet:api.ejemplo.com"])]; public Dictionary<(bool Comun, string Clave), System.Text.Json.Nodes.JsonNode> Guardado { get; } = [];
    public Task<Agregado[]> Extensiones() => Da(Extendidas);
    public bool SinRed { get; set; }
    public Task<Puesta[]> MisExtensiones() => SinRed ? throw new HttpRequestException("sin red") : Da(Puestas.ToArray());
    public Task AgregarExtension(string id, string[] permisos) { Puestas.RemoveAll(p => p.ExtensionId == id); Puestas.Add(new(id, permisos)); return Hecho($"agregar {id} {string.Join(",", permisos)}".Trim()); }
    public Task QuitarExtension(string id) { Puestas.RemoveAll(p => p.ExtensionId == id); return Hecho("quitar " + id); }
    public Task<Dictionary<string, string>> ArchivosExtension(string id) => Da(Extensible.Plantilla(id switch { "x4" => "panel", "x5" => "herramienta", _ => "seccion" }));
    public Task<DatoExtension[]> LeerDatos(string id, bool comun, string clave, bool exacta) => Da(Guardado.Where(d => d.Key.Comun == comun && (exacta ? d.Key.Clave == clave : d.Key.Clave.StartsWith(clave))).Select(d => new DatoExtension(d.Key.Clave, d.Value, "ana_01", true, Hace(1))).ToArray());
    public Task EscribirDato(string id, bool comun, string clave, System.Text.Json.Nodes.JsonNode? valor) { if (valor == null) Guardado.Remove((comun, clave)); else Guardado[(comun, clave)] = valor; return Task.CompletedTask; }
    public async Task<bool> PublicarExtension(string proyecto) { await Hecho("publicar extensión " + proyecto); return !Revisa; }
    public bool Revisa { get; set; } public Registro? Registrado { get; set; }
    public Task<Registro?> EntrarExtension(string id, bool aceptar) { if (aceptar) Registrado ??= new("r-" + id, "c1"); return Da(Registrado); }
    public Task<Envio[]> Envios() => Da<Envio[]>([new("v1", "Radio Norte", "Emisoras del norte en directo.", "0.3", ["internet:api.radio.com", "perfil"], "pesada", "pendiente", "", "leo", Hace(3000)), new("v2", "Marea", "Azules suaves.", "1.0", [], "ligera", "rechazado", "El texto se lee mal en claro.", "yo", Hace(9000))]);
    public Task<Dictionary<string, string>> ArchivosEnvio(string id) => Da(Extensible.Plantilla("seccion"));
    public Task RevisarEnvio(string id, bool bien, string nota) => Hecho($"revisar {id} {bien} {nota}".Trim());
    public Task<Desarrollador[]> Desarrolladores() => Da<Desarrollador[]>([new("leo_dev", Hace(400000))]);
    public Task PonerDesarrollador(string usuario, bool si) => Hecho($"dev {usuario} {si}");
    public Task<Desarrollador[]> Pros() => Da<Desarrollador[]>([new("ana_01", Hace(5000))]);
    public Task PonerPro(string usuario, bool si) => Hecho($"pro {usuario} {si}");
    public Task RetirarExtension(string id) => Hecho("retirar extensión " + id);

    public Task<SesionTerminal[]> Terminales() => Da<SesionTerminal[]>([new("p1", false, DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture), "s1", "Windows · PowerShell · PC-DE-ANA · C:\\Users\\ana")]);
    public Task<PermisoTerminal[]> PermisosTerminal() => Da<PermisoTerminal[]>([new("c2", "Gemini", "s1")]);
    public Task<bool> PermitirTodo(long id) { Hechos.Add($"permitir {id}"); return Da(true); }
    public Task<bool> QuitarPermiso(string ia) { Hechos.Add("quitar permiso " + ia); return Da(true); }
    public virtual Task<ComandoTerminal[]> Comandos() => Da<ComandoTerminal[]>([new(1, "p1", "Claude", "npm test", "pendiente", null, null, null, Hace(5)), new(0, "p1", "Claude", "ls -la", "terminado", "aprobado", "index.html\nstyles.css\n", 0, Hace(400))]);
    public Task<bool> Decidir(long id, bool si) { Hechos.Add($"decidir {id} {si}"); return Da(true); }
    public Task<bool> Automaticos() => Da(false);
    public Task PonerAutomaticos(bool si) => Hecho("automaticos " + si);

    public Task<Totales> Totales() => Da(new Totales(128, 2, 41, 1, 1));
    public Task<ArticuloAdmin[]> Articulos(bool soloPendientes, string busca) => Da<ArticuloAdmin[]>([new("c", "Marcador de pádel", "Lleva la cuenta desde el móvil.", "apk", "0.9", Publicaciones[3].Files, false, "pendiente", "ana_01", Hace(4000))]);
    public Task Revisar(ArticuloAdmin a, bool bien, string motivo) => Hecho($"revisar {a.Id} {bien} {motivo}");
    public Task Ocultar(string id, bool si) => Hecho($"ocultar {id} {si}");
    public Task BorrarArticulo(string id) => Hecho("borrar articulo " + id);
    public Task<CuentaAdmin[]> Cuentas(string busca) => Da<CuentaAdmin[]>([new("yo", "ana@correo.com", "ana_01", false, Hace(400)), new("leo", "leo@correo.com", "leo_dev", true, null)]);
    public Task EnviarRecuperacion(string id) => Hecho("recuperar " + id);
    public Task CambiarCorreoDe(string id, string correo) => Hecho($"correo {id} {correo}");
    public Task Suspender(string id, bool si) => Hecho($"suspender {id} {si}");
    public Task RestablecerPerfil(string id) => Hecho("restablecer " + id);
    public Task<Apunte[]> Registro(bool entero) => Da<Apunte[]>([new(1, "Aprobar publicación", "Laberinto", Hace(100)), new(2, "Suspender cuenta", "leo@correo.com", Hace(90000))]);
}
public class RecuerdoFalso : IRecuerdo
{
    public Dictionary<string, string?> Datos { get; } = [];
    public string? Leer(string nombre) => Datos.GetValueOrDefault(nombre);
    public void Poner(string nombre, string? valor) => Datos[nombre] = valor;
}
