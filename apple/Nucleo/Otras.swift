import Foundation
import Observation

typealias Tarea_ = Task<Void, Never>

@MainActor @Observable final class Tienda: Seccion {
    private(set) var todas: [Publicacion] = []
    override func leer() async throws -> () -> Void { let t = try await f.store(); return { pon(self, \.todas, t) } }
    func imagen(_ p: Publicacion) -> String? { p.images.first.map(f.enlaceArchivo) }
    // Contar un uso no debe estorbar.
    private func anotar(_ p: Publicacion) { Task { try? await f.anotarUso(p.id) } }
    @discardableResult func abrir(_ p: Publicacion, _ ver: @escaping (EnVisor) -> Void) -> Tarea_ { anotar(p); return hacer { ver(EnVisor(id: p.id, archivos: try await self.f.leer(p), principal: p.mainFile ?? p.files.first?.name ?? "index.html", completa: p.fullscreen, orientacion: p.orientation ?? "any", titulo: p.title)) } }
    func enlaceDescarga(_ p: Publicacion) -> String? { anotar(p); return p.files.first.map { Self.enlace(f, $0) } }
    static func enlace(_ f: Fuente, _ a: Archivo) -> String { f.enlaceArchivo(a.path) + "?download=" + a.name.enUrl }
    @discardableResult func puntuar(_ p: Publicacion, _ n: Int) -> Tarea_ { hacer("Gracias por tu valoración.") { try await self.f.puntuar(p.id, n); try await self.releer() } }
    @discardableResult func retirar(_ p: Publicacion) -> Tarea_ { hacer("Publicación retirada.") { try await self.f.retirar(p); try await self.releer() } }
    @discardableResult func subirApp(_ nombre: String, _ datos: Data, _ ficha: Ficha, _ icono: Data?, luego: @escaping () -> Void) -> Tarea_ { hacer("Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego: luego) { try await self.f.publicar(ficha, icono: icono, anterior: nil, proyecto: nil, principal: nombre, archivos: [nombre: datos]); try await self.releer() } }
}

@MainActor @Observable final class Biblioteca: Seccion {
    private(set) var mias: [Publicacion] = []
    /// Usos de los últimos 30 días; el último es hoy.
    private(set) var usos: [Int] = []
    private(set) var versiones: [Version] = []
    private(set) var proyectos: [String: String] = [:]
    private(set) var personas: [String: Perfil] = [:]
    /// El día de cada uso. La base cuenta los días en hora universal.
    static func dia(_ i: Int) -> Date { Date().addingTimeInterval(Double(i - 29) * 86400) }
    override func leer() async throws -> () -> Void {
        async let a = f.store(); async let b = f.usos(); async let c = f.proyectos(); async let d = f.versiones(nil, cuantas: 100)
        let (store, suyos, nombres, log) = try await (a, b, c, d); let gente = try await f.personas(log.compactMap(\.savedBy))
        let sumas = Dictionary(suyos.map { ($0.day, $0.uses) }, uniquingKeysWith: +), yo = yo
        return {
            pon(self, \.usos, (0..<30).map { sumas[String(Logica.fecha(Self.dia($0)).prefix(10))] ?? 0 })
            pon(self, \.mias, store.filter { $0.ownerId == yo }); pon(self, \.proyectos, Dictionary(nombres.map { ($0.id, $0.name) }) { a, _ in a }); pon(self, \.versiones, log); pon(self, \.personas, gente)
        }
    }
    func imagen(_ p: Publicacion) -> String? { p.images.first.map(f.enlaceArchivo) }
}

@MainActor @Observable final class Grupos: Seccion {
    private(set) var todos: [Grupo] = []
    private(set) var proyectos: [Proyecto] = []
    private(set) var abierto: Grupo?
    private(set) var compartidos: [String]?
    private(set) var mensajes: [MensajeGrupo]?
    private var miembros: [Miembro] = []
    private var personas: [String: Perfil] = [:]
    func foto(_ id: String) -> String? { f.foto(personas[id]?.avatar) }
    func nombre(_ id: String) -> String { personas[id]?.nombre ?? "Antiguo miembro" }
    func usuario(_ id: String) -> String { personas[id]?.username ?? "usuario" }
    func de(_ g: Grupo) -> [Miembro] { miembros.filter { $0.groupId == g.id } }
    private func mio(_ g: Grupo) -> Miembro? { miembros.first { $0.groupId == g.id && $0.userId == yo } }
    func miRol(_ g: Grupo) -> String? { mio(g)?.role }
    func invitado(_ g: Grupo) -> Bool { mio(g)?.status == "invited" }

    override func leer() async throws -> () -> Void {
        async let a = f.grupos(); async let b = f.proyectos(); async let c = f.miembros()
        let (lista, suyos, gente) = try await (a, b, c); var caras = try await f.personas(gente.map(\.userId))
        let id = abierto?.id; var dentro: [String]?, textos: [MensajeGrupo]?
        if let id { dentro = try await f.proyectosDeGrupo(id); textos = try await leerMensajes(id, &caras) }
        return { [caras, dentro, textos] in
            pon(self, \.personas, caras); pon(self, \.miembros, gente); pon(self, \.todos, lista); pon(self, \.proyectos, suyos)
            guard self.abierto?.id == id else { return } // se ha abierto o cerrado un grupo mientras llegaba
            pon(self, \.abierto, lista.first { $0.id == id && !self.invitado($0) })
            if self.abierto != nil { pon(self, \.compartidos, dentro); pon(self, \.mensajes, textos) }
        }
    }
    private func leerMensajes(_ grupo: String, _ caras: inout [String: Perfil]) async throws -> [MensajeGrupo] {
        let m = try await f.mensajesGrupo(grupo), nuevos = Set(m.map(\.userId)).subtracting(caras.keys)
        // Quien ya no está en el grupo también tiene nombre en sus mensajes.
        if !nuevos.isEmpty { caras.merge(try await f.personas(Array(nuevos))) { a, _ in a } }
        return m
    }
    func mirarChat() async {
        guard let g = abierto else { return }; var caras = personas
        // Si falla, se volverá a mirar en unos segundos.
        if let m = try? await leerMensajes(g.id, &caras), abierto?.id == g.id { pon(self, \.personas, caras); pon(self, \.mensajes, m) }
    }
    @discardableResult func entrar(_ g: Grupo) -> Tarea_ { compartidos = nil; mensajes = nil; abierto = g; return cargar() }
    func salir() { mensajes = nil; aviso = nil; abierto = nil }
    @discardableResult func crear(_ nombre: String, _ descripcion: String, luego: @escaping () -> Void) -> Tarea_ { hacer(luego: luego) { let g = try await self.f.crearGrupo(nombre.limpia, descripcion.limpia); try await self.releer(); self.entrar(g) } }
    @discardableResult func responder(_ g: Grupo, _ si: Bool) -> Tarea_ { hacer(si ? "Ya estás en el grupo." : nil) { if si { try await self.f.aceptarGrupo(g.id) } else { try await self.f.quitarMiembro(g.id, self.yo) }; try await self.releer() } }
    @discardableResult func invitar(_ usuario: String, _ rol: String, luego: @escaping () -> Void) -> Tarea_ {
        let limpio = String(usuario.limpia.drop { $0 == "@" }).lowercased()
        guard Logica.usuarioValido(limpio) else { fallo("Escribe su nombre de usuario, no su correo."); return Self.nada }
        return con("Invitación enviada. La verá en su sección Grupos.", luego: luego) { if !(try await self.f.invitarAlGrupo($0, limpio, rol)) { throw Explicado("No existe nadie con ese nombre de usuario.") } }
    }
    private func con(_ hecho: String?, luego: @escaping () -> Void = {}, _ accion: @escaping (String) async throws -> Void) -> Tarea_ { guard let g = abierto else { return Self.nada }; return hacer(hecho, luego: luego) { try await accion(g.id); try await self.releer() } }
    @discardableResult func quitar(_ m: Miembro) -> Tarea_ { con("Ya no está en el grupo.") { _ in try await self.f.quitarMiembro(m.groupId, m.userId) } }
    @discardableResult func ponerRol(_ m: Miembro, _ rol: String) -> Tarea_ { con("Rol cambiado.") { _ in try await self.f.ponerRol(m.groupId, m.userId, rol) } }
    @discardableResult func compartir(_ proyecto: String) -> Tarea_ { con("Proyecto añadido.") { try await self.f.compartir($0, proyecto) } }
    @discardableResult func dejarDeCompartir(_ proyecto: String) -> Tarea_ { con("Proyecto quitado del grupo.") { try await self.f.dejarDeCompartir($0, proyecto) } }
    @discardableResult func abandonar() -> Tarea_ { guard let g = abierto else { return Self.nada }; return hacer { if g.ownerId == self.yo { try await self.f.borrarGrupo(g.id) } else { try await self.f.quitarMiembro(g.id, self.yo) }; self.abierto = nil; try await self.releer() } }
    @discardableResult func escribir(_ texto: String, luego: @escaping () -> Void) -> Tarea_ { guard let g = abierto, !texto.vacia else { return Self.nada }; return hacer(luego: luego) { try await self.f.escribirGrupo(g.id, texto.limpia); await self.mirarChat() } }
}

/// El chat con tus IA. Todo es del proyecto elegido.
@MainActor @Observable final class EquipoIA: Seccion {
    private(set) var proyecto: String?
    private(set) var proyectos: [Proyecto] = []
    private(set) var mensajes: [MensajeIA] = []
    private(set) var tareas: [Tarea] = []
    private(set) var agentes: [Agente] = []
    private(set) var memoria = Memoria()
    override func leer() async throws -> () -> Void {
        async let mios = f.proyectos(); let id = try await f.proyectoIA(); async let a = f.agentes(id)
        var t: [Tarea] = [], m = Memoria(), c: [MensajeIA] = []
        if let id { async let x = f.tareas(id); async let y = f.memoria(id); async let z = f.mensajesIA(id); (t, m, c) = try await (x, y, z) }
        let (p, ias) = try await (mios, a), yo = yo
        return { [t, m, c] in pon(self, \.proyecto, id); pon(self, \.mensajes, c); pon(self, \.tareas, t); pon(self, \.memoria, m); pon(self, \.agentes, ias); pon(self, \.proyectos, p.filter { $0.ownerId == yo }) }
    }
    private func con(_ hecho: String? = nil, luego: @escaping () -> Void = {}, _ accion: @escaping (String) async throws -> Void) -> Tarea_ { guard let p = proyecto else { return Self.nada }; return hacer(hecho, luego: luego) { try await accion(p) } }
    @discardableResult func elegir(_ id: String) -> Tarea_ { hacer { try await self.f.ponerProyectoIA(id); try await self.releer() } }
    @discardableResult func escribir(_ texto: String, luego: @escaping () -> Void) -> Tarea_ { texto.vacia ? Self.nada : con(luego: luego) { try await self.f.escribirIA($0, texto.limpia); self.mensajes = try await self.f.mensajesIA($0) } }
    @discardableResult func vaciar() -> Tarea_ { con("Chat vaciado.") { try await self.f.vaciarChat($0); self.mensajes = [] } }
    @discardableResult func nuevaTarea(_ titulo: String) -> Tarea_ { titulo.vacia ? Self.nada : con { try await self.f.nuevaTarea($0, titulo.limpia.corta(200)); self.tareas = try await self.f.tareas($0) } }
    @discardableResult func cambiar(_ t: Tarea) -> Tarea_ { con { try await self.f.cambiarTarea(t); self.tareas = try await self.f.tareas($0) } }
    @discardableResult func borrar(_ t: Tarea) -> Tarea_ { con { try await self.f.borrarTarea(t.id); self.tareas = try await self.f.tareas($0) } }
    @discardableResult func guardarMemoria(_ m: Memoria, luego: @escaping () -> Void) -> Tarea_ { con("Memoria guardada.", luego: luego) { try await self.f.guardarMemoria($0, m); self.memoria = m } }
    @discardableResult func guardarAgente(_ a: Agente) -> Tarea_ { if proyecto == nil { fallo("Elige primero un proyecto.") }; return con("Guardado.") { try await self.f.guardarAgente($0, a); self.agentes = try await self.f.agentes($0) } }
}

@MainActor @Observable final class Colaborar: Seccion {
    private(set) var equipos: [Proyecto] = []
    private(set) var invitados: [String: [String]] = [:]
    override func leer() async throws -> () -> Void {
        async let a = f.proyectos(); async let b = f.invitados(); let (p, i) = try await (a, b)
        return { pon(self, \.invitados, Dictionary(grouping: i, by: \.projectId).mapValues { $0.map(\.email) }); pon(self, \.equipos, p.filter(\.isTeam)) }
    }
    @discardableResult func invitar(_ p: Proyecto, _ correo: String) -> Tarea_ { hacer("Invitación guardada. Verá el proyecto al entrar con ese correo.") { try await self.f.invitar(p.id, correo.limpia.lowercased()); try await self.releer() } }
    @discardableResult func quitar(_ p: Proyecto, _ correo: String) -> Tarea_ { hacer("Ya no tiene acceso.") { try await self.f.quitarInvitado(p.id, correo); try await self.releer() } }
    @discardableResult func salir(_ p: Proyecto) -> Tarea_ { hacer("Has salido del equipo.") { try await self.f.quitarInvitado(p.id, self.f.correo); try await self.releer() } }
}

@MainActor @Observable final class Conectores: Seccion {
    struct Prueba: Equatable { var url: String; var datos: PruebaMcp }
    private(set) var apps: [AppConectada] = []
    private(set) var ias: [Agente] = []
    /// nil si ese servidor, que es aparte, no responde.
    private(set) var conexiones: [ConexionMcp]? = []
    var modelos: [String] = []
    var prueba: Prueba?
    override func leer() async throws -> () -> Void {
        async let a = f.apps(); async let i = f.agentes(nil); async let c = try? f.conexiones()
        let (x, y, z) = try await (a, i, c)
        return { pon(self, \.apps, x); pon(self, \.ias, y.filter { $0.proveedor != nil }); pon(self, \.conexiones, z) }
    }
    @discardableResult func revocar(_ a: AppConectada) -> Tarea_ { hacer("Acceso quitado.") { try await self.f.revocar(a.id); try await self.releer() } }
    @discardableResult func buscarModelos(_ proveedor: String, _ clave: String) -> Tarea_ { hacer { self.modelos = []; self.modelos = try await self.f.modelos(proveedor, clave.limpia); if self.modelos.isEmpty { throw Explicado("Esa clave no tiene modelos.") } } }
    @discardableResult func agregar(_ nombre: String, _ proveedor: String, _ clave: String, _ modelo: String, _ escribe: Bool, luego: @escaping () -> Void) -> Tarea_ {
        if nombre.vacia { fallo("Escribe un nombre para la IA."); return Self.nada }
        return hacer("IA agregada.", luego: { self.modelos = []; luego() }) { try await self.f.agregarIA(nombre.limpia, proveedor, clave.limpia, modelo, escribe); try await self.releer() }
    }
    @discardableResult func quitar(_ a: Agente) -> Tarea_ { hacer("IA quitada y clave borrada.") { try await self.f.quitarIA(a.id); try await self.releer() } }
    @discardableResult func probar(_ url: String) -> Tarea_ { hacer { self.prueba = nil; self.prueba = Prueba(url: url.limpia, datos: try await self.f.probarConexion(url.limpia)) } }
    @discardableResult func guardar(_ nombre: String, luego: @escaping () -> Void) -> Tarea_ {
        guard let p = prueba else { return Self.nada }; if nombre.vacia { fallo("Escribe un nombre para la conexión."); return Self.nada }
        return hacer("Conexión guardada.", luego: luego) { try await self.f.guardarConexion(nombre.limpia, p.url); self.prueba = nil; try await self.releer() }
    }
    @discardableResult func borrar(_ c: ConexionMcp) -> Tarea_ { hacer("Conexión eliminada.") { try await self.f.borrarConexion(c.id); try await self.releer() } }
}

@MainActor @Observable final class Termux: Seccion {
    struct Abierta: Equatable { var proyecto: String; var nombre: String; var aislada: Bool; var servidor: Bool; var equipo: String }
    private(set) var abiertas: [Abierta] = []
    /// Las IA que pueden trabajar sin preguntar mientras siga abierto ese servidor.
    private(set) var permisos: [PermisoTerminal] = []
    private(set) var pendientes: [ComandoTerminal] = []
    private(set) var hechos: [ComandoTerminal] = []
    private(set) var nombres: [String: String] = [:]
    private(set) var automaticos = false
    func puedeTodo(_ c: ComandoTerminal) -> Bool { abiertas.contains { $0.servidor && $0.proyecto == c.projectId } }
    override func leer() async throws -> () -> Void {
        async let a = f.terminales(); async let b = f.automaticos(); async let c = f.proyectos(); async let d = f.comandos(); async let e = f.permisosTerminal()
        let (s, auto, p, com, q) = try await (a, b, c, d, e), ahora = Date()
        return {
            let nombres = Dictionary(p.map { ($0.id, $0.name) }) { a, _ in a }, vivas = s.filter { Logica.momento($0.seenAt) > ahora.addingTimeInterval(-30) }
            func espera(_ x: ComandoTerminal) -> Bool { x.status == "pendiente" && Logica.momento(x.createdAt) > ahora.addingTimeInterval(-600) }
            pon(self, \.nombres, nombres)
            pon(self, \.abiertas, vivas.map { Abierta(proyecto: $0.projectId, nombre: nombres[$0.projectId] ?? "proyecto", aislada: $0.isolated, servidor: $0.session != nil, equipo: $0.info) })
            pon(self, \.permisos, q.filter { x in vivas.contains { $0.session == x.session } })
            pon(self, \.pendientes, com.filter(espera).reversed()); pon(self, \.hechos, com.filter { !espera($0) }.reversed()); pon(self, \.automaticos, auto)
        }
    }
    @discardableResult func decidir(_ c: ComandoTerminal, _ si: Bool) -> Tarea_ { hacer { let bien = try await self.f.decidir(c.id, si); try await self.releer(); if !bien { throw Explicado("Ese comando ya no espera respuesta.") } } }
    @discardableResult func permitirTodo(_ c: ComandoTerminal) -> Tarea_ { hacer { let bien = try await self.f.permitirTodo(c.id); try await self.releer(); if !bien { throw Explicado("Ya no se puede: la terminal se cerró o ese comando caducó.") } } }
    @discardableResult func quitarPermiso(_ x: PermisoTerminal) -> Tarea_ { hacer("\(x.name) tendrá que volver a pedirte permiso.") { _ = try await self.f.quitarPermiso(x.clientId); try await self.releer() } }
    @discardableResult func ponerAutomaticos(_ si: Bool) -> Tarea_ { hacer { try await self.f.ponerAutomaticos(si); self.automaticos = si } }
}

enum PestanaAdmin: String, CaseIterable { case revision = "Revisión", extensiones = "Extensiones", store = "Store", cuentas = "Cuentas", registro = "Registro" }
@MainActor @Observable final class Admin: Seccion {
    private(set) var totales: Totales?
    private(set) var pestana = PestanaAdmin.revision
    private(set) var articulos: [ArticuloAdmin] = []
    private(set) var cuentas: [CuentaAdmin] = []
    private(set) var registro: [Apunte] = []
    private(set) var envios: [Envio] = []
    private(set) var desarrolladores: [Desarrollador] = []
    private(set) var autores: [String: Perfil] = [:]
    @ObservationIgnored var busca = ""
    override func leer() async throws -> () -> Void {
        async let t = try? f.totales(); let cual = pestana, poner: () -> Void
        switch cual {
        case .extensiones:
            async let d = f.desarrolladores(); let e = try await f.envios().filter { $0.status == "pendiente" }, gente = try await f.personas(e.map(\.ownerId)), devs = try await d
            poner = { pon(self, \.envios, e); pon(self, \.autores, gente); pon(self, \.desarrolladores, devs) }
        case .cuentas: let c = try await f.cuentas(busca); poner = { pon(self, \.cuentas, c) }
        case .registro: let r = try await f.registro(entero: false); poner = { pon(self, \.registro, r) }
        default: let a = try await f.articulos(soloPendientes: cual == .revision, busca: busca); poner = { pon(self, \.articulos, a) }
        }
        let totales = await t
        return { if self.pestana == cual { poner() }; if let totales { pon(self, \.totales, totales) } }
    }
    @discardableResult func ver(_ p: PestanaAdmin) -> Tarea_ { articulos = []; busca = ""; pestana = p; return cargar() }
    func enlace(_ a: ArticuloAdmin) -> String? { a.files.first.map { Tienda.enlace(f, $0) } }
    private func yLeer(_ hecho: String, _ accion: @escaping () async throws -> Void) -> Tarea_ { hacer(hecho) { try await accion(); try await self.releer() } }
    @discardableResult func revisar(_ a: ArticuloAdmin, _ bien: Bool, _ motivo: String = "") -> Tarea_ { yLeer(bien ? "Aprobado: ya se ve en la Store." : "Rechazado. Su autor verá el motivo.") { try await self.f.revisar(a, bien, motivo) } }
    @discardableResult func ocultar(_ a: ArticuloAdmin) -> Tarea_ { yLeer(a.hidden ? "Restaurada." : "Retirada de la Store.") { try await self.f.ocultar(a.id, !a.hidden) } }
    @discardableResult func borrar(_ a: ArticuloAdmin) -> Tarea_ { yLeer("Borrada.") { try await self.f.borrarArticulo(a.id) } }
    @discardableResult func recuperar(_ c: CuentaAdmin) -> Tarea_ { hacer("Correo enviado.") { try await self.f.enviarRecuperacion(c.id) } }
    @discardableResult func ponerCorreo(_ c: CuentaAdmin, _ nuevo: String) -> Tarea_ { yLeer("Correo cambiado y recuperación enviada.") { try await self.f.cambiarCorreoDe(c.id, nuevo.limpia) } }
    @discardableResult func suspender(_ c: CuentaAdmin) -> Tarea_ { yLeer(c.suspended ? "Cuenta reactivada." : "Cuenta suspendida.") { try await self.f.suspender(c.id, !c.suspended) } }
    @discardableResult func restablecer(_ c: CuentaAdmin) -> Tarea_ { yLeer("Perfil restablecido.") { try await self.f.restablecerPerfil(c.id) } }
    /// Se prueba con datos inventados: lo que aún no se ha revisado no ve nada de la cuenta.
    @discardableResult func probar(_ e: Envio, _ ver: @escaping (EnVisor) -> Void) -> Tarea_ {
        hacer {
            let a = try await self.f.archivosEnvio(e.id), x = try Extensible.leer(a); guard let cual = x.pagina else { throw Explicado("Solo cambia los colores: míralos en su código.") }
            ver(EnVisor(id: "envio-" + e.id, archivos: a, principal: cual, titulo: e.name, puente: PuentePrueba(x) { ("ejemplo", Estudio.plantilla) }))
        }
    }
    @discardableResult func codigo(_ e: Envio, _ luego: @escaping ([String: String]) -> Void) -> Tarea_ { hacer { luego(try await self.f.archivosEnvio(e.id)) } }
    @discardableResult func revisar(_ e: Envio, _ bien: Bool, _ motivo: String = "") -> Tarea_ { yLeer(bien ? "Aprobada: ya se ve en la Store." : "Rechazada. Su autor verá el motivo.") { try await self.f.revisarEnvio(e.id, bien, motivo) } }
    @discardableResult func desarrollador(_ usuario: String, _ si: Bool) -> Tarea_ { let u = String(usuario.limpia.drop { $0 == "@" }); return yLeer(si ? "@\(u) ya puede crear extensiones." : "@\(u) ya no puede publicar extensiones.") { try await self.f.ponerDesarrollador(u, si) } }
    @discardableResult func exportar(_ luego: @escaping ([Apunte]) -> Void) -> Tarea_ { hacer { luego(try await self.f.registro(entero: true)) } }
}
