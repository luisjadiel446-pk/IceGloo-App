import Foundation

struct Perfil: Codable, Equatable, Sendable { var userId: String; var username: String; var avatar: String? = nil; @Quiza var displayName = ""; @Quiza var bio = ""; var nombre: String { displayName.vacia ? username : displayName } }
struct Proyecto: Codable, Equatable, Identifiable, Sendable { var id: String; var name: String; var ownerId: String; var isTeam: Bool; var createdAt: String; var updatedAt: String }
struct ProyectoLleno: Codable, Equatable, Sendable {
    var id: String; var ownerId: String; var name: String; @Quiza var files: [String: String]; var mainFile: String?; var isTeam: Bool; var updatedAt: String
    var contenido: Contenido { Contenido(nombre: name, principal: mainFile, archivos: files) }
}
struct SesionActiva: Codable, Equatable, Identifiable, Sendable { var id: String; @Quiza var device: String; var seenAt: String; var isCurrent: Bool }
struct Comando: Codable, Equatable, Identifiable, Sendable { var id: Int; var authorName: String; var command: String; var createdAt: String }
struct Version: Codable, Equatable, Identifiable, Sendable { var id: Int; var projectId: String; var path: String; var savedBy: String?; @Quiza var byAi: Bool; var createdAt: String }
struct Invitado: Codable, Equatable, Sendable { var projectId: String; var email: String }
struct Archivo: Codable, Equatable, Sendable { var name: String; var path: String }
struct Publicacion: Codable, Equatable, Identifiable, Sendable {
    var id: String; var ownerId: String; var title: String; @Quiza var description = ""; var category: String; @Quiza var images: [String] = []; @Quiza var files: [Archivo] = []; @Quiza var downloads = 0; @Quiza var rating = 0.0; @Quiza var votes = 0
    var mainFile: String? = nil; @Quiza var version = ""; var orientation: String? = nil; @Quiza var fullscreen = false; var review: String? = nil; @Quiza var reviewNote = ""; var projectId: String? = nil
    var estado: String { review ?? "aprobado" }
}
/// Lo que se rellena al publicar.
struct Ficha: Equatable, Sendable { var titulo: String; var descripcion: String; var categoria: String; var version: String; var orientacion = "any"; var completa = false }
struct Uso: Codable, Equatable, Sendable { var itemId: String; var day: String; var uses: Int }
struct Compilacion: Codable, Equatable, Identifiable, Sendable { var id: String; var title: String; var status: String; var createdAt: String; var platform: String? = nil }
struct Descarga: Codable, Equatable, Sendable { var url: String; var name: String }
struct Grupo: Codable, Equatable, Identifiable, Sendable { var id: String; var name: String; @Quiza var description: String; var ownerId: String }
struct Miembro: Codable, Equatable, Sendable { var groupId: String; var userId: String; var role: String; var status: String }
struct MensajeGrupo: Codable, Equatable, Identifiable, Sendable { var id: Int; var userId: String; var content: String; var createdAt: String }
struct MensajeIA: Codable, Equatable, Identifiable, Sendable { var id: Int; var authorClient: String?; @Quiza var authorName: String; var content: String; var createdAt: String }
struct Tarea: Codable, Equatable, Identifiable, Sendable { var id: Int; var title: String; var assignee: String?; var status: String }
struct Memoria: Codable, Equatable, Sendable { @Quiza var summary = ""; @Quiza var done = ""; @Quiza var pending = "" }
/// Una IA del equipo. El proveedor solo está en las que funcionan con tu clave de API.
struct Agente: Equatable, Identifiable, Sendable { var id: String; var alias: String; var rol = ""; var coordina = false; var proveedor: String? = nil; var modelo: String? = nil; var fallo: String? = nil }
struct AppConectada: Codable, Equatable, Identifiable, Sendable { var id: String; var clientName: String?; @Quiza var canWrite: Bool; @Quiza var canPublish: Bool; var createdAt: String; var lastUsedAt: String? }
struct Herramienta: Codable, Equatable, Sendable { var name: String; @Quiza var description = "" }
struct PruebaMcp: Codable, Equatable, Sendable { @Quiza var serverName = ""; @Quiza var serverVersion = ""; @Quiza var tools: [Herramienta] = [] }
struct ConexionMcp: Codable, Equatable, Identifiable, Sendable { var id: String; var name: String; var url: String; @Quiza var tools: [Herramienta]; var testedAt: String }
/// session: la da «icegloo servir». Sin ella es la terminal que pregunta por cada comando.
struct SesionTerminal: Codable, Equatable, Sendable { var projectId: String; @Quiza var isolated: Bool; var seenAt: String; var session: String? = nil; @Quiza var info = "" }
struct PermisoTerminal: Codable, Equatable, Sendable { var clientId: String; var name: String; var session: String }
struct ComandoTerminal: Codable, Equatable, Identifiable, Sendable { var id: Int; var projectId: String; @Quiza var authorName: String; var command: String; var status: String; var decision: String?; var output: String?; var exitCode: Int?; var createdAt: String; @Quiza var folder = "" }
struct Totales: Codable, Equatable, Sendable { @Quiza var users: Int; @Quiza var suspended: Int; @Quiza var items: Int; @Quiza var hidden: Int; @Quiza var pending: Int }
struct ArticuloAdmin: Codable, Equatable, Identifiable, Sendable { var id: String; var title: String; @Quiza var description: String; var category: String; @Quiza var version: String; @Quiza var files: [Archivo]; @Quiza var hidden: Bool; @Quiza var review: String; var owner: String?; var createdAt: String }
struct CuentaAdmin: Codable, Equatable, Identifiable, Sendable { var id: String; @Quiza var email: String; var username: String?; @Quiza var suspended: Bool; var lastSignInAt: String? }
struct Apunte: Codable, Equatable, Sendable { var slot: Int; var action: String; var target: String?; var createdAt: String }

struct Resumen: Codable, Equatable, Sendable { var proyectos: [Proyecto]; var nuevos: Int; var actividad: [Int]; var publicaciones: Int; var ias: [String]; var terminal: Bool; var comandos: [Comando]; var invitaciones: Int }
struct AltaDosPasos: Equatable, Sendable { var factor: String; var secreto: String; var enlace: String }
struct Aviso: Equatable, Sendable { var texto: String; var error = false; init(_ texto: String, error: Bool = false) { self.texto = texto; self.error = error } }
/// Una página lista para abrirse en el visor.
struct EnVisor: Identifiable { var id: String; var archivos: [String: String]; var principal: String; var completa = false; var orientacion = "any"; var titulo = ""; var puente: Puente? = nil }

/// Una extensión. El tema llega como lo escribió su autor.
struct Agregado: Codable, Equatable, Identifiable, Sendable {
    var id: String; var name: String; @Quiza var description: String; @Quiza var version: String; @Quiza var permissions: [String]; var section: String?; var theme: Json?; @Quiza var published = true
    var panel: String? = nil; var panelHeight: Int? = nil; var tool: String? = nil; var icon: String? = nil; @Quiza var ownerId = ""; var revision: Int? = nil
    /// Una sección completa es lo que distingue a las pesadas.
    var pesada: Bool { section != nil }
    var aspecto: Json? { theme == .nulo ? nil : theme }
}
/// Lo que un desarrollador ha mandado a revisar.
struct Envio: Codable, Equatable, Identifiable, Sendable { var id: String; var name: String; @Quiza var description: String; @Quiza var version: String; @Quiza var permissions: [String]; var kind: String; var status: String; @Quiza var note: String; var ownerId: String; var updatedAt: String; var pesada: Bool { kind == "pesada" } }
struct Desarrollador: Codable, Equatable, Sendable { var username: String; var createdAt: String }
/// El registro en una extensión: su identificador solo vale en ella y el código, una vez.
struct Registro: Codable, Equatable, Sendable { var id: String; var codigo: String }
struct Puesta: Codable, Equatable, Sendable { var extensionId: String; @Quiza var granted: [String] }
struct DatoExtension: Codable, Equatable, Sendable { var key: String; var value: Json?; var author: String?; var mine: Bool; var updatedAt: String }

/// Un fallo con un texto que ya se puede enseñar.
struct Explicado: Error, Equatable { var texto: String; init(_ t: String) { texto = t } }
/// Algo que necesita conexión y no la hay.
struct SinRed: Error {}
/// La petición no llegó a tener respuesta.
struct Desconectado: Error { var texto = "" }
/// El servidor respondió con un error.
struct ErrorServidor: Error { var texto: String; var codigo: Int; func dice(_ t: String) -> Bool { texto.contains(t) } }

/// Preferencias pequeñas de este equipo.
@MainActor protocol Recuerdo: AnyObject { func leer(_ nombre: String) -> String?; func poner(_ nombre: String, _ valor: String?) }

extension String {
    var vacia: Bool { allSatisfy(\.isWhitespace) }
    var limpia: String { trimmingCharacters(in: .whitespacesAndNewlines) }
    func corta(_ n: Int) -> String { String(prefix(n)) }
    /// Para meter un valor en una dirección.
    var enUrl: String { addingPercentEncoding(withAllowedCharacters: CharacterSet(charactersIn: "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~")) ?? "" }
}
