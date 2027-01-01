import Foundation
#if canImport(Nucleo)
@testable import Nucleo
#endif

/// Datos inventados para las pruebas y las capturas. No entran en la app que se instala.
@MainActor class FuenteFalsa: Fuente {
    static func hace(_ s: Double) -> String { Logica.fecha(Date().addingTimeInterval(-s)) }
    static let publicaciones = [
        Publicacion(id: "a", ownerId: "yo", title: "Laberinto de hielo", description: "Escapa antes de que se derrita el suelo. Tres niveles y marcador.", category: "juego", files: [Archivo(name: "index.html", path: "yo/a/index.html")], downloads: 1240, rating: 4.6, votes: 38, version: "1.2"),
        Publicacion(id: "b", ownerId: "otra", title: "Panadería Sol", description: "Carta, horario y pedidos por mensaje.", category: "web", files: [Archivo(name: "index.html", path: "otra/b/index.html")], downloads: 87, rating: 4, votes: 2),
        Publicacion(id: "e", ownerId: "bea", title: "Notas rápidas", description: "Un bloc de notas para el escritorio.", category: "windows", files: [Archivo(name: "notas.exe", path: "bea/e/0.exe")], downloads: 310, rating: 4.2, votes: 11, version: "1.0"),
        Publicacion(id: "c", ownerId: "yo", title: "Marcador de pádel", description: "Lleva la cuenta desde el móvil.", category: "apk", files: [Archivo(name: "marcador.apk", path: "yo/c/marcador.apk")], version: "0.9", review: "pendiente"),
        Publicacion(id: "d", ownerId: "yo", title: "Linterna", category: "apk", files: [Archivo(name: "linterna.apk", path: "yo/d/linterna.apk")], review: "rechazado", reviewNote: "Pide permisos que no necesita."),
    ]
    var hechos: [String] = []
    var servidorTiene: ProyectoLleno = {
        var a = Estudio.plantilla.archivos; a["js/juego.js"] = "// Niveles\nconst nivel = 3;\nfunction empezar() {\n  return \"listo\";\n}\n"; a["img/logo.svg"] = "<svg/>"
        return ProyectoLleno(id: "p1", ownerId: "yo", name: "Laberinto de hielo", files: a, mainFile: "index.html", isTeam: false, updatedAt: FuenteFalsa.hace(60))
    }()
    private func hace(_ s: Double) -> String { Self.hace(s) }
    private func hecho(_ q: String) { hechos.append(q) }

    var yo: String { "yo" }
    var correo: String { "ana@correo.com" }
    func soloAqui(_ id: String) -> Bool { false }
    func foto(_ ruta: String?) -> String? { nil }
    func enlaceArchivo(_ ruta: String) -> String { "https://ejemplo.invalid/" + ruta }
    func proyectos() async throws -> [Proyecto] {
        [Proyecto(id: "p1", name: servidorTiene.name, ownerId: "yo", isTeam: false, createdAt: hace(9000), updatedAt: servidorTiene.updatedAt), Proyecto(id: "p2", name: "Web de la panadería", ownerId: "yo", isTeam: true, createdAt: hace(90000), updatedAt: hace(4000)), Proyecto(id: "p3", name: "Marcador", ownerId: "bea", isTeam: true, createdAt: hace(90000), updatedAt: hace(80000))]
    }
    func proyecto(_ id: String) async throws -> ProyectoLleno? { var p = servidorTiene; p.id = id; return p }
    func cambiado(_ id: String) async throws -> String? { servidorTiene.updatedAt }
    func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? {
        hecho("guardar [\(poner.keys.sorted().joined(separator: ", "))] [\(quitar.joined(separator: ", "))]")
        servidorTiene.files.merge(poner) { _, b in b }; for q in quitar { servidorTiene.files[q] = nil }
        servidorTiene.name = nombre ?? servidorTiene.name; servidorTiene.mainFile = principal ?? servidorTiene.mainFile; servidorTiene.updatedAt = Logica.fecha(Logica.momento(servidorTiene.updatedAt).addingTimeInterval(1))
        return try await FuenteFalsa.proyecto(self)(id)
    }
    func crear(_ c: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno { servidorTiene = ProyectoLleno(id: "nuevo", ownerId: "yo", name: c.nombre, files: c.archivos, mainFile: c.principal, isTeam: equipo, updatedAt: hace(0)); hecho("crear " + c.nombre); return servidorTiene }
    func borrarProyecto(_ id: String) async throws { hecho("borrar " + id) }
    func versiones(_ proyecto: String?, cuantas: Int) async throws -> [Version] { [Version(id: 3, projectId: "p1", path: "js/juego.js", savedBy: "yo", byAi: true, createdAt: hace(300)), Version(id: 2, projectId: "p1", path: "index.html", savedBy: "yo", byAi: false, createdAt: hace(4000)), Version(id: 1, projectId: "p3", path: "styles.css", savedBy: "bea", byAi: false, createdAt: hace(90000))] }
    func restaurar(_ version: Int) async throws -> ProyectoLleno? { servidorTiene }
    func invitados() async throws -> [Invitado] { [Invitado(projectId: "p2", email: "bea@correo.com"), Invitado(projectId: "p3", email: "ana@correo.com")] }
    func invitar(_ proyecto: String, _ correo: String) async throws { hecho("invitar \(proyecto) \(correo)") }
    func quitarInvitado(_ proyecto: String, _ correo: String) async throws { hecho("quitar \(proyecto) \(correo)") }
    func personas(_ ids: [String]) async throws -> [String: Perfil] { Dictionary(uniqueKeysWithValues: [Perfil(userId: "yo", username: "ana_01", displayName: "Ana Ruiz"), Perfil(userId: "bea", username: "bea", displayName: "Bea Sol"), Perfil(userId: "leo", username: "leo_dev")].filter { ids.contains($0.userId) }.map { ($0.userId, $0) }) }

    func store() async throws -> [Publicacion] { Self.publicaciones }
    func publicacionDe(_ proyecto: String) async throws -> Publicacion? { nil }
    func publicar(_ ficha: Ficha, icono: Data?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: [String: Data]) async throws { hecho("publicar \(ficha.titulo) \(principal) \(archivos.count)") }
    func retirar(_ p: Publicacion) async throws { hecho("retirar " + p.id) }
    func puntuar(_ id: String, _ estrellas: Int) async throws { hecho("puntuar \(id) \(estrellas)") }
    func anotarUso(_ id: String) async throws { hecho("uso " + id) }
    func usos() async throws -> [Uso] { (0..<30).map { Uso(itemId: "a", day: String(hace(Double($0) * 86400).prefix(10)), uses: ($0 * 7 + 3) % 19) } }
    func leer(_ p: Publicacion) async throws -> [String: String] { Estudio.plantilla.archivos }
    func compilaciones() async throws -> [Compilacion] { [Compilacion(id: "k2", title: "Laberinto", status: "listo", createdAt: hace(4000), platform: "windows"), Compilacion(id: "k1", title: "Laberinto", status: "error", createdAt: hace(9000))] }
    func compilar(_ proyecto: String, _ titulo: String, _ icono: Data?, _ plataforma: String) async throws { hecho("compilar \(proyecto) \(titulo) \(plataforma)") }
    func descarga(_ id: String) async throws -> Descarga { Descarga(url: "https://ejemplo.invalid/laberinto.exe", name: "laberinto.exe") }
    func bajar(_ enlace: String) async throws -> Data { Data([1, 2, 3]) }

    func grupos() async throws -> [Grupo] { [Grupo(id: "g1", name: "Estudio Norte", description: "Juegos pequeños los fines de semana", ownerId: "yo"), Grupo(id: "g2", name: "Clase de diseño", description: "Trabajos del trimestre", ownerId: "bea")] }
    func miembros() async throws -> [Miembro] { [Miembro(groupId: "g1", userId: "yo", role: "owner", status: "active"), Miembro(groupId: "g1", userId: "bea", role: "admin", status: "active"), Miembro(groupId: "g1", userId: "leo", role: "viewer", status: "invited"), Miembro(groupId: "g2", userId: "bea", role: "owner", status: "active"), Miembro(groupId: "g2", userId: "yo", role: "member", status: "invited")] }
    func crearGrupo(_ nombre: String, _ descripcion: String) async throws -> Grupo { hecho("grupo " + nombre); return Grupo(id: "g1", name: nombre, description: descripcion, ownerId: "yo") }
    func borrarGrupo(_ id: String) async throws { hecho("borrar grupo " + id) }
    func aceptarGrupo(_ id: String) async throws { hecho("aceptar " + id) }
    func quitarMiembro(_ grupo: String, _ persona: String) async throws { hecho("quitar \(grupo) \(persona)") }
    func invitarAlGrupo(_ grupo: String, _ usuario: String, _ rol: String) async throws -> Bool { hecho("invitar \(grupo) \(usuario) \(rol)"); return usuario != "nadie" }
    func ponerRol(_ grupo: String, _ persona: String, _ rol: String) async throws { hecho("rol \(persona) \(rol)") }
    func proyectosDeGrupo(_ grupo: String) async throws -> [String] { ["p1"] }
    func compartir(_ grupo: String, _ proyecto: String) async throws { hecho("compartir " + proyecto) }
    func dejarDeCompartir(_ grupo: String, _ proyecto: String) async throws { hecho("dejar " + proyecto) }
    private lazy var charla = [MensajeGrupo(id: 1, userId: "bea", content: "He subido el segundo nivel. ¿Lo pruebas?", createdAt: hace(500)), MensajeGrupo(id: 2, userId: "yo", content: "Voy. El salto va mucho mejor ahora.", createdAt: hace(300)), MensajeGrupo(id: 3, userId: "bea", content: "¡Genial! Me falta el sonido.", createdAt: hace(60))]
    func mensajesGrupo(_ grupo: String) async throws -> [MensajeGrupo] { charla }
    func escribirGrupo(_ grupo: String, _ texto: String) async throws { hecho("escribir " + texto) }

    func proyectoIA() async throws -> String? { "p1" }
    func ponerProyectoIA(_ id: String) async throws { hecho("elegir " + id) }
    private lazy var charlaIA = [MensajeIA(id: 1, authorClient: nil, authorName: "Tú", content: "@Claude revisa el menú del juego en móviles.", createdAt: hace(900)), MensajeIA(id: 2, authorClient: "c1", authorName: "Claude", content: "Hecho: el menú ya cabe a 320 px. @Gemini, ¿pruebas el salto?", createdAt: hace(700)), MensajeIA(id: 3, authorClient: "c2", authorName: "Gemini", content: "El salto funciona. Queda ajustar el sonido.", createdAt: hace(100))]
    func mensajesIA(_ proyecto: String) async throws -> [MensajeIA] { charlaIA }
    func escribirIA(_ proyecto: String, _ texto: String) async throws { hecho("ia " + texto) }
    func vaciarChat(_ proyecto: String) async throws { hecho("vaciar " + proyecto) }
    func tareas(_ proyecto: String) async throws -> [Tarea] { [Tarea(id: 1, title: "Ajustar el sonido del salto", assignee: "c2", status: "en_proceso"), Tarea(id: 2, title: "Menú en pantallas pequeñas", assignee: "c1", status: "terminada")] }
    func nuevaTarea(_ proyecto: String, _ titulo: String) async throws { hecho("tarea " + titulo) }
    func cambiarTarea(_ t: Tarea) async throws { hecho("tarea \(t.id) \(t.status) \(t.assignee ?? "")") }
    func borrarTarea(_ id: Int) async throws { hecho("borrar tarea \(id)") }
    func memoria(_ proyecto: String) async throws -> Memoria { Memoria(summary: "Juego de laberintos", done: "Menú", pending: "Sonido") }
    func guardarMemoria(_ proyecto: String, _ m: Memoria) async throws { hecho("memoria " + m.summary) }
    func agentes(_ proyecto: String?) async throws -> [Agente] { [Agente(id: "c1", alias: "Claude", rol: "Revisa y coordina", coordina: true), Agente(id: "c2", alias: "Gemini", proveedor: "gemini", modelo: "gemini-3-flash", fallo: "La clave ya no sirve.")] }
    func guardarAgente(_ proyecto: String, _ a: Agente) async throws { hecho("agente " + a.alias) }
    func modelos(_ proveedor: String, _ clave: String) async throws -> [String] { ["gemini-3-flash", "gemini-3-pro"] }
    func agregarIA(_ nombre: String, _ proveedor: String, _ clave: String, _ modelo: String, _ escribe: Bool) async throws { hecho("ia \(nombre) \(modelo)") }
    func quitarIA(_ id: String) async throws { hecho("quitar ia " + id) }
    func apps() async throws -> [AppConectada] { [AppConectada(id: "c1", clientName: "Claude", canWrite: true, canPublish: false, createdAt: hace(90000), lastUsedAt: hace(200))] }
    func revocar(_ id: String) async throws { hecho("revocar " + id) }
    func conexiones() async throws -> [ConexionMcp] { [ConexionMcp(id: "m1", name: "Documentación", url: "https://docs.ejemplo.com/mcp", tools: ["a", "b", "c", "d"].map { Herramienta(name: $0) }, testedAt: hace(7000))] }
    func probarConexion(_ url: String) async throws -> PruebaMcp { PruebaMcp(serverName: "Docs", serverVersion: "1.0", tools: [Herramienta(name: "buscar")]) }
    func guardarConexion(_ nombre: String, _ url: String) async throws { hecho("conexion " + nombre) }
    func borrarConexion(_ id: String) async throws { hecho("borrar conexion " + id) }

    static let extendidas = [
        Agregado(id: "x1", name: "Notas", description: "Notas para ti y un tablón para todos los que la usan.", version: "1.0", permissions: ["perfil"], section: "index.html"),
        Agregado(id: "x2", name: "Aurora", description: "Verdes y violetas para toda la app.", version: "1.0", permissions: [], theme: Json.leer(Extensible.plantilla("aspecto")[Extensible.ficha]!)!["tema"]),
        Agregado(id: "x3", name: "Panel de grupos", description: "Tareas y calendario para cada grupo.", version: "2.1", permissions: ["grupos", "internet:api.ejemplo.com", "perfil"], section: "index.html", icon: Extensible.plantilla("seccion")["icono.png"]),
        Agregado(id: "x4", name: "El tiempo", description: "La temperatura de tu ciudad, en Inicio.", version: "1.0", permissions: ["internet:api.open-meteo.com", "internet:geocoding-api.open-meteo.com"], panel: "index.html", panelHeight: 150),
        Agregado(id: "x5", name: "Revisor", description: "Avisa de lo que conviene arreglar en un proyecto.", version: "1.0", permissions: ["proyectos"], tool: "index.html"),
    ]
    struct Clave: Hashable { var comun: Bool; var clave: String }
    var puestas = [Puesta(extensionId: "x1", granted: ["perfil"]), Puesta(extensionId: "x2", granted: []), Puesta(extensionId: "x3", granted: ["grupos", "internet:api.ejemplo.com"])]
    var guardado: [Clave: Json] = [:], sinRed = false, revisa = false, registrado: Registro?
    func extensiones() async throws -> [Agregado] { Self.extendidas }
    func misExtensiones() async throws -> [Puesta] { if sinRed { throw Desconectado() }; return puestas }
    func agregarExtension(_ id: String, _ permisos: [String]) async throws { puestas.removeAll { $0.extensionId == id }; puestas.append(Puesta(extensionId: id, granted: permisos)); hecho("agregar \(id) \(permisos.joined(separator: ","))".limpia) }
    func quitarExtension(_ id: String) async throws { puestas.removeAll { $0.extensionId == id }; hecho("quitar " + id) }
    func archivosExtension(_ id: String) async throws -> [String: String] { Extensible.plantilla(["x4": "panel", "x5": "herramienta"][id] ?? "seccion") }
    func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension] { guardado.filter { $0.key.comun == comun && (exacta ? $0.key.clave == clave : $0.key.clave.hasPrefix(clave)) }.map { DatoExtension(key: $0.key.clave, value: $0.value, author: "ana_01", mine: true, updatedAt: hace(1)) } }
    func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws { guardado[Clave(comun: comun, clave: clave)] = valor }
    func publicarExtension(_ proyecto: String) async throws -> Bool { hecho("publicar extensión " + proyecto); return !revisa }
    func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro? { if aceptar && registrado == nil { registrado = Registro(id: "r-" + id, codigo: "c1") }; return registrado }
    func envios() async throws -> [Envio] { [Envio(id: "v1", name: "Radio Norte", description: "Emisoras del norte en directo.", version: "0.3", permissions: ["internet:api.radio.com", "perfil"], kind: "pesada", status: "pendiente", note: "", ownerId: "leo", updatedAt: hace(3000)), Envio(id: "v2", name: "Marea", description: "Azules suaves.", version: "1.0", permissions: [], kind: "ligera", status: "rechazado", note: "El texto se lee mal en claro.", ownerId: "yo", updatedAt: hace(9000))] }
    func archivosEnvio(_ id: String) async throws -> [String: String] { Extensible.plantilla("seccion") }
    func revisarEnvio(_ id: String, _ bien: Bool, _ nota: String) async throws { hecho("revisar \(id) \(bien) \(nota)".limpia) }
    func desarrolladores() async throws -> [Desarrollador] { [Desarrollador(username: "leo_dev", createdAt: hace(400000))] }
    func ponerDesarrollador(_ usuario: String, _ si: Bool) async throws { hecho("dev \(usuario) \(si)") }
    func retirarExtension(_ id: String) async throws { hecho("retirar extensión " + id) }

    func terminales() async throws -> [SesionTerminal] { [SesionTerminal(projectId: "p1", isolated: false, seenAt: hace(0), session: "s1", info: "macOS · zsh · MacBook de Ana · ~/proyectos")] }
    func permisosTerminal() async throws -> [PermisoTerminal] { [PermisoTerminal(clientId: "c2", name: "Gemini", session: "s1")] }
    func permitirTodo(_ id: Int) async throws -> Bool { hecho("permitir \(id)"); return true }
    func quitarPermiso(_ ia: String) async throws -> Bool { hecho("quitar permiso " + ia); return true }
    private lazy var ordenes = [ComandoTerminal(id: 1, projectId: "p1", authorName: "Claude", command: "npm test", status: "pendiente", createdAt: hace(5)), ComandoTerminal(id: 0, projectId: "p1", authorName: "Claude", command: "ls -la", status: "terminado", decision: "aprobado", output: "index.html\nstyles.css\n", exitCode: 0, createdAt: hace(400))]
    func comandos() async throws -> [ComandoTerminal] { ordenes }
    func decidir(_ id: Int, _ si: Bool) async throws -> Bool { hecho("decidir \(id) \(si)"); return true }
    func automaticos() async throws -> Bool { false }
    func ponerAutomaticos(_ si: Bool) async throws { hecho("automaticos \(si)") }

    func totales() async throws -> Totales { Totales(users: 128, suspended: 2, items: 41, hidden: 1, pending: 1) }
    func articulos(soloPendientes: Bool, busca: String) async throws -> [ArticuloAdmin] { [ArticuloAdmin(id: "c", title: "Marcador de pádel", description: "Lleva la cuenta desde el móvil.", category: "apk", version: "0.9", files: Self.publicaciones[3].files, hidden: false, review: "pendiente", owner: "ana_01", createdAt: hace(4000))] }
    func revisar(_ a: ArticuloAdmin, _ bien: Bool, _ motivo: String) async throws { hecho("revisar \(a.id) \(bien) \(motivo)") }
    func ocultar(_ id: String, _ si: Bool) async throws { hecho("ocultar \(id) \(si)") }
    func borrarArticulo(_ id: String) async throws { hecho("borrar articulo " + id) }
    func cuentas(_ busca: String) async throws -> [CuentaAdmin] { [CuentaAdmin(id: "yo", email: "ana@correo.com", username: "ana_01", suspended: false, lastSignInAt: hace(400)), CuentaAdmin(id: "leo", email: "leo@correo.com", username: "leo_dev", suspended: true)] }
    func enviarRecuperacion(_ id: String) async throws { hecho("recuperar " + id) }
    func cambiarCorreoDe(_ id: String, _ correo: String) async throws { hecho("correo \(id) \(correo)") }
    func suspender(_ id: String, _ si: Bool) async throws { hecho("suspender \(id) \(si)") }
    func restablecerPerfil(_ id: String) async throws { hecho("restablecer " + id) }
    func registro(entero: Bool) async throws -> [Apunte] { [Apunte(slot: 1, action: "Aprobar publicación", target: "Laberinto", createdAt: hace(100)), Apunte(slot: 2, action: "Suspender cuenta", target: "leo@correo.com", createdAt: hace(90000))] }
}
@MainActor final class RecuerdoFalso: Recuerdo {
    var datos: [String: String] = [:]
    nonisolated init() {}
    func leer(_ nombre: String) -> String? { datos[nombre] }
    func poner(_ nombre: String, _ valor: String?) { datos[nombre] = valor }
}
