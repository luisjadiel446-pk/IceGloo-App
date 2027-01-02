using System.Collections.Immutable;

namespace IceGloo;

// Los nombres de los datos son los de la base de datos: OwnerId ↔ owner_id.
public record Perfil(string UserId, string Username, string? Avatar = null, string DisplayName = "", string Bio = "") { public string Nombre => string.IsNullOrWhiteSpace(DisplayName) ? Username : DisplayName; }
public record Proyecto(string Id, string Name, string OwnerId, bool IsTeam, string CreatedAt, string UpdatedAt);
public record ProyectoLleno(string Id, string OwnerId, string Name, ImmutableDictionary<string, string>? Files, string? MainFile, bool IsTeam, string UpdatedAt)
{
    public Contenido Contenido => new(Name, MainFile, Files ?? ImmutableDictionary<string, string>.Empty);
}
public record SesionActiva(string Id, string Device, string SeenAt, bool IsCurrent);
public record Comando(long Id, string AuthorName, string Command, string CreatedAt);
public record Version(long Id, string ProjectId, string Path, string? SavedBy, bool ByAi, string CreatedAt);
public record Invitado(string ProjectId, string Email);
public record Archivo(string Name, string Path);
public record Publicacion(string Id, string OwnerId, string Title, string Description, string Category, string[]? Images = null, Archivo[]? Files = null, long Downloads = 0, double Rating = 0, long Votes = 0,
    string? MainFile = null, string Version = "", string Orientation = "any", bool Fullscreen = false, string Review = "aprobado", string ReviewNote = "", string? ProjectId = null);
/// <summary>Lo que se rellena al publicar.</summary>
public record Ficha(string Titulo, string Descripcion, string Categoria, string Version, string Orientacion = "any", bool Completa = false);
public record Uso(string ItemId, string Day, long Uses);
public record Compilacion(string Id, string Title, string Status, string CreatedAt, string Platform = "apk");
public record Descarga(string Url, string Name);
public record Grupo(string Id, string Name, string Description, string OwnerId);
public record Miembro(string GroupId, string UserId, string Role, string Status);
public record MensajeGrupo(long Id, string UserId, string Content, string CreatedAt);
public record MensajeIA(long Id, string? AuthorClient, string AuthorName, string Content, string CreatedAt);
public record Tarea(long Id, string Title, string? Assignee, string Status);
public record Memoria(string Summary = "", string Done = "", string Pending = "");
/// <summary>Una IA del equipo. El proveedor solo está en las que funcionan con tu clave de API.</summary>
public record Agente(string Id, string Alias, string Rol = "", bool Coordina = false, string? Proveedor = null, string? Modelo = null, string? Fallo = null);
public record AppConectada(string Id, string? ClientName, bool CanWrite, bool CanPublish, string CreatedAt, string? LastUsedAt);
public record Herramienta(string Name, string Description = "");
public record PruebaMcp(string ServerName = "", string ServerVersion = "", Herramienta[]? Tools = null);
public record ConexionMcp(string Id, string Name, string Url, Herramienta[]? Tools, string TestedAt);
/// <summary>Session: la da «icegloo servir». Sin ella es la terminal que pregunta por cada comando.</summary>
public record SesionTerminal(string ProjectId, bool Isolated, string SeenAt, string? Session = null, string Info = "");
public record PermisoTerminal(string ClientId, string Name, string Session);
public record ComandoTerminal(long Id, string ProjectId, string AuthorName, string Command, string Status, string? Decision, string? Output, int? ExitCode, string CreatedAt, string Folder = "");
public record Totales(long Users, long Suspended, long Items, long Hidden, long Pending);
public record ArticuloAdmin(string Id, string Title, string Description, string Category, string Version, Archivo[]? Files, bool Hidden, string Review, string? Owner, string CreatedAt);
public record CuentaAdmin(string Id, string Email, string? Username, bool Suspended, string? LastSignInAt);
public record Apunte(int Slot, string Action, string? Target, string CreatedAt);

public record Resumen(Proyecto[] Proyectos, int Nuevos, int[] Actividad, int Publicaciones, string[] Ias, bool Terminal, Comando[] Comandos, int Invitaciones, Creditos? Creditos = null);
/// <summary>Lo que queda este mes y lo que cuesta cada cosa. Lo decide el servidor.</summary>
public record Creditos(bool Pro, int Limit, double Left, string Renews, Dictionary<string, double> Prices, UsoCreditos[] Use);
public record UsoCreditos(string Kind, int Uses, double Credits);
public record AltaDosPasos(string Factor, string Secreto, string Enlace);
public record Aviso(string Texto, bool Error = false);
/// <summary>Una página lista para abrirse en el visor.</summary>
public record EnVisor(string Id, IReadOnlyDictionary<string, string> Archivos, string Principal, bool Completa = false, string Orientacion = "any", string Titulo = "", Puente? Puente = null);
/// <summary>Una extensión. El tema llega como el texto que escribió su autor.</summary>
public record Agregado(string Id, string Name, string Description, string Version, string[] Permissions, string? Section, string? Theme, bool Published = true,
    string? Panel = null, int PanelHeight = 180, string? Tool = null, string? Icon = null, string OwnerId = "", int Revision = 1)
{
    /// <summary>Una sección completa es lo que distingue a las pesadas.</summary>
    public bool Pesada => Section != null;
}
/// <summary>Lo que un desarrollador ha mandado a revisar.</summary>
public record Envio(string Id, string Name, string Description, string Version, string[] Permissions, string Kind, string Status, string Note, string OwnerId, string UpdatedAt) { public bool Pesada => Kind == "pesada"; }
public record Desarrollador(string Username, string CreatedAt);
/// <summary>El registro en una extensión: su identificador solo vale en ella y el código, una vez.</summary>
public record Registro(string Id, string Codigo);
public record Puesta(string ExtensionId, string[] Granted);
public record DatoExtension(string Key, System.Text.Json.Nodes.JsonNode? Value, string? Author, bool Mine, string UpdatedAt);

/// <summary>Un fallo con un texto que ya se puede enseñar.</summary>
public class Explicado(string texto) : Exception(texto);
public class SinRed() : Explicado("Esto necesita conexión a internet.");
/// <summary>El servidor respondió con un error.</summary>
public class ErrorServidor(string texto, int codigo) : Exception(texto) { public int Codigo => codigo; }

/// <summary>Preferencias pequeñas de este equipo.</summary>
public interface IRecuerdo { string? Leer(string nombre); void Poner(string nombre, string? valor); }

/// <summary>Lo que las secciones piden al servidor. En las pruebas se cambia por datos fijos.</summary>
public interface IFuente
{
    string Yo { get; }
    string Correo { get; }

    Task<Proyecto[]> Proyectos();
    Task<ProyectoLleno?> Proyecto(string id);
    Task<string?> Cambiado(string id);
    /// <summary>null si no se tiene permiso para escribir.</summary>
    Task<ProyectoLleno?> Guardar(string id, IReadOnlyDictionary<string, string> poner, IReadOnlyList<string> quitar, string? nombre, string? principal);
    Task<ProyectoLleno> Crear(Contenido contenido, bool equipo, string? id = null);
    /// <summary>Tiene cambios que aún no han llegado al servidor.</summary>
    bool SoloAqui(string id) => false;
    Task BorrarProyecto(string id);
    Task<Version[]> Versiones(string? proyecto, int cuantas);
    Task<ProyectoLleno?> Restaurar(long version);
    Task<Invitado[]> Invitados();
    Task Invitar(string proyecto, string correo);
    Task QuitarInvitado(string proyecto, string correo);
    Task<Dictionary<string, Perfil>> Personas(IEnumerable<string> ids);
    string? Foto(string? ruta);

    Task<Publicacion[]> Store();
    Task<Publicacion?> PublicacionDe(string proyecto);
    Task Publicar(Ficha ficha, byte[]? icono, Publicacion? anterior, string? proyecto, string principal, IReadOnlyList<(string Nombre, byte[] Datos)> archivos);
    Task Retirar(Publicacion p);
    Task Puntuar(string id, int estrellas);
    Task AnotarUso(string id);
    Task<Uso[]> Usos();
    string EnlaceArchivo(string ruta);
    Task<Dictionary<string, string>> Leer(Publicacion p);
    Task<Compilacion[]> Compilaciones();
    Task Compilar(string proyecto, string titulo, byte[]? icono, string plataforma);
    Task<Descarga> Descarga(string id);
    Task<byte[]> Bajar(string enlace);

    Task<Grupo[]> Grupos();
    Task<Miembro[]> Miembros();
    Task<Grupo> CrearGrupo(string nombre, string descripcion);
    Task BorrarGrupo(string id);
    Task AceptarGrupo(string id);
    Task QuitarMiembro(string grupo, string persona);
    /// <summary>false si nadie se llama así.</summary>
    Task<bool> InvitarAlGrupo(string grupo, string usuario, string rol);
    Task PonerRol(string grupo, string persona, string rol);
    Task<string[]> ProyectosDeGrupo(string grupo);
    Task Compartir(string grupo, string proyecto);
    Task DejarDeCompartir(string grupo, string proyecto);
    Task<MensajeGrupo[]> MensajesGrupo(string grupo);
    Task EscribirGrupo(string grupo, string texto);

    Task<string?> ProyectoIA();
    Task PonerProyectoIA(string id);
    Task<MensajeIA[]> MensajesIA(string proyecto);
    Task EscribirIA(string proyecto, string texto);
    Task VaciarChat(string proyecto);
    Task<Tarea[]> Tareas(string proyecto);
    Task NuevaTarea(string proyecto, string titulo);
    Task CambiarTarea(Tarea t);
    Task BorrarTarea(long id);
    Task<Memoria> Memoria(string proyecto);
    Task GuardarMemoria(string proyecto, Memoria m);
    Task<Agente[]> Agentes(string? proyecto);
    Task GuardarAgente(string proyecto, Agente a);
    Task<string[]> Modelos(string proveedor, string clave);
    Task AgregarIA(string nombre, string proveedor, string clave, string modelo, bool escribe);
    Task QuitarIA(string id);
    Task<AppConectada[]> Apps();
    Task Revocar(string id);
    Task<ConexionMcp[]> Conexiones();
    Task<PruebaMcp> ProbarConexion(string url);
    Task GuardarConexion(string nombre, string url);
    Task BorrarConexion(string id);

    Task<Agregado[]> Extensiones();
    Task<Puesta[]> MisExtensiones();
    Task AgregarExtension(string id, string[] permisos);
    Task QuitarExtension(string id);
    Task<Dictionary<string, string>> ArchivosExtension(string id);
    Task<DatoExtension[]> LeerDatos(string id, bool comun, string clave, bool exacta);
    /// <summary>Con null se borra.</summary>
    Task EscribirDato(string id, bool comun, string clave, System.Text.Json.Nodes.JsonNode? valor);
    /// <summary>true si ya está en la Store; false si queda esperando revisión.</summary>
    Task<bool> PublicarExtension(string proyecto);
    Task<Registro?> EntrarExtension(string id, bool aceptar);
    Task<Envio[]> Envios();
    Task<Dictionary<string, string>> ArchivosEnvio(string id);
    Task RevisarEnvio(string id, bool bien, string nota);
    Task<Desarrollador[]> Desarrolladores();
    Task PonerDesarrollador(string usuario, bool si);
    Task<Desarrollador[]> Pros();
    Task PonerPro(string usuario, bool si);
    Task RetirarExtension(string id);

    Task<SesionTerminal[]> Terminales();
    Task<ComandoTerminal[]> Comandos();
    Task<bool> Decidir(long id, bool si);
    Task<PermisoTerminal[]> PermisosTerminal();
    Task<bool> PermitirTodo(long id);
    Task<bool> QuitarPermiso(string ia);
    Task<bool> Automaticos();
    Task PonerAutomaticos(bool si);

    Task<Totales> Totales();
    Task<ArticuloAdmin[]> Articulos(bool soloPendientes, string busca);
    Task Revisar(ArticuloAdmin a, bool bien, string motivo);
    Task Ocultar(string id, bool si);
    Task BorrarArticulo(string id);
    Task<CuentaAdmin[]> Cuentas(string busca);
    Task EnviarRecuperacion(string id);
    Task CambiarCorreoDe(string id, string correo);
    Task Suspender(string id, bool si);
    Task RestablecerPerfil(string id);
    Task<Apunte[]> Registro(bool entero);
}
