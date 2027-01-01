import Foundation
import Observation

/// Los colores van como 0xRRGGBB.
struct Paleta: Equatable, Sendable { var colores: [String: UInt32]; var brillo: Double; subscript(_ n: String) -> UInt32 { colores[n] ?? 0 } }
struct Aspecto: Equatable, Sendable { var oscuro: Paleta?; var claro: Paleta? }
/// Las pesadas son las que traen una sección completa. «permisos» incluye los sitios de internet, como «internet:api.ejemplo.com».
struct Extension: Equatable, Sendable {
    var nombre: String; var seccion: String?; var permisos: [String]; var aspecto: Aspecto?; var panel: String?; var herramienta: String?
    /// La página que se abre al probarla.
    var pagina: String? { seccion ?? panel ?? herramienta }
}

/// Reglas de las extensiones, las mismas que en Android y Windows: qué dice extension.json y qué aspecto se puede poner.
enum Extensible {
    static let ficha = "extension.json"
    static let permisos = [(clave: "perfil", detalle: "Tu nombre, tu foto y tu biografía"), (clave: "proyectos", detalle: "Tus proyectos y sus archivos"), (clave: "grupos", detalle: "Tus grupos y quién está en ellos")]
    static let colores = ["fondo", "panel", "panelAlto", "campo", "linea", "texto", "suave", "acento", "relleno", "sobreRelleno"]

    private static let internet = "internet:"
    static func esInternet(_ p: String) -> Bool { p.hasPrefix(internet) }
    static func sitios(_ p: [String]) -> [String] { p.filter(esInternet).map { String($0.dropFirst(internet.count)) } }
    static func sitioPermitido(_ sitio: String, _ permitidos: [String]) -> Bool { permitidos.contains { $0 == "*" || $0 == sitio || $0.hasPrefix("*.") && sitio.hasSuffix($0.dropFirst()) } }
    static func detalle(_ p: String) -> String { p == internet + "*" ? "Conectarse a cualquier sitio de internet" : esInternet(p) ? "Conectarse a " + p.dropFirst(internet.count) : permisos.first { $0.clave == p }?.detalle ?? p }
    private static func textos(_ o: [String: Json], _ clave: String) throws -> [String] {
        switch o[clave] { case nil, .nulo?: return []; case .lista(let l)?: return l.map { $0.texto ?? "" }; default: throw Explicado("«\(clave)» tiene que ser una lista.") }
    }
    private static func luz(_ c: UInt32) -> Double { func canal(_ m: UInt32) -> Double { let v = Double(c >> m & 0xFF) / 255; return v <= 0.04045 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4) }; return 0.2126 * canal(16) + 0.7152 * canal(8) + 0.0722 * canal(0) }
    static func contraste(_ a: UInt32, _ b: UInt32) -> Double { let x = luz(a), y = luz(b); return (max(x, y) + 0.05) / (min(x, y) + 0.05) }

    /// Un aspecto que no se lee dejaría a la persona sin poder quitarlo.
    private static func leerPaleta(_ modo: String, _ n: Json?) throws -> Paleta? {
        guard let n, n != .nulo else { return nil }; guard let o = n.objeto else { throw Explicado("«\(modo)» tiene que ser un grupo de colores.") }
        var c: [String: UInt32] = [:]
        for nombre in colores {
            guard let t = o[nombre]?.texto else { throw Explicado("A «\(modo)» le falta el color «\(nombre)».") }
            guard casa(#"\A#[0-9A-Fa-f]{6}\z"#, t) != nil else { throw Explicado("El color «\(nombre)» de «\(modo)» tiene que ser como #38BDF8.") }
            c[nombre] = UInt32(t.dropFirst(), radix: 16)!
        }
        let reglas: [(String, [String], Double)] = [("texto", ["fondo", "panel", "panelAlto", "campo"], 4.5), ("suave", ["fondo", "panel"], 3), ("acento", ["fondo", "panel"], 3), ("sobreRelleno", ["relleno"], 3)]
        for (letra, fondos, minimo) in reglas { for f in fondos where contraste(c[letra]!, c[f]!) < minimo { throw Explicado("En «\(modo)», «\(letra)» casi no se lee sobre «\(f)». Usa colores más distintos.") } }
        return Paleta(colores: c, brillo: min(1, max(0, o["brillo"]?.numero ?? 0.6)))
    }
    static func leerAspecto(_ tema: Json?) throws -> Aspecto? {
        guard let tema, tema != .nulo else { return nil }; guard tema.objeto != nil else { throw Explicado("«tema» no es válido.") }
        let a = Aspecto(oscuro: try leerPaleta("oscuro", tema["oscuro"]), claro: try leerPaleta("claro", tema["claro"]))
        if a.oscuro == nil && a.claro == nil { throw Explicado("«tema» necesita «oscuro», «claro» o los dos.") }
        return a
    }
    /// Lo guardado que ya no se entiende se ignora.
    static func aspectoOnada(_ t: Json?) -> Aspecto? { try? leerAspecto(t) }

    /// Lee extension.json y explica lo que está mal. El servidor vuelve a comprobarlo al publicar.
    static func leer(_ archivos: [String: String]) throws -> Extension {
        guard let json = archivos[ficha] else { throw Explicado("Falta el archivo \(ficha).") }
        guard let o = Json.leer(json)?.objeto else { throw Explicado("\(ficha) tiene un error de escritura. Revisa comas y comillas.") }
        let nombre = o["nombre"]?.texto?.limpia ?? ""
        if nombre.isEmpty || nombre.count > 40 { throw Explicado("«nombre» necesita entre 1 y 40 letras.") }
        if (o["descripcion"]?.texto ?? "").count > 300 { throw Explicado("«descripcion» admite 300 letras como máximo.") }
        if (o["version"]?.texto ?? "").count > 20 { throw Explicado("«version» admite 20 letras como máximo.") }
        let pide = try textos(o, "permisos")
        if let raro = pide.first(where: { p in !permisos.contains { $0.clave == p } }) { throw Explicado("El permiso «\(raro)» no existe. Valen: \(permisos.map(\.clave).joined(separator: ", ")).") }
        let webs = try textos(o, "internet").map { $0.lowercased() }
        if let malo = webs.first(where: { $0 != "*" && casa(#"\A(\*\.)?([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z][a-z0-9-]*[a-z0-9]\z"#, $0) == nil }) { throw Explicado("«\(malo)» no es un sitio válido. Escribe solo el nombre, como api.ejemplo.com.") }
        func pagina(_ clave: String) throws -> String? { guard let p = o[clave]?.texto else { return nil }; if archivos[p] == nil { throw Explicado("«\(clave)» apunta a «\(p)», que no existe.") }; return p }
        let seccion = try pagina("seccion"), panel = try pagina("panel"), herramienta = try pagina("herramienta"), tipo = o["tipo"]?.texto
        if o["tipo"] != nil && tipo != "ligera" && tipo != "pesada" { throw Explicado("«tipo» tiene que ser «ligera» o «pesada».") }
        if tipo == "ligera" && seccion != nil { throw Explicado("Una extensión ligera no lleva «seccion». Usa «panel» o «herramienta», o cambia «tipo» a «pesada».") }
        if tipo == "pesada" && seccion == nil { throw Explicado("Una extensión pesada necesita «seccion»: la página que se abre.") }
        if let alto = o["alto"], alto != .nulo { guard let n = alto.numero, n == n.rounded(), (80...480).contains(n) else { throw Explicado("«alto» tiene que ser un número entre 80 y 480.") } }
        if let icono = o["icono"], icono != .nulo {
            guard let dibujo = archivos[icono.texto ?? ""] else { throw Explicado("«icono» apunta a un archivo que no existe.") }
            if dibujo.utf8.count > 40_000 || casa(#"\Adata:image/(png|jpeg|webp);base64,.+\z"#, dibujo) == nil { throw Explicado("«icono» tiene que ser una imagen PNG, JPG o WebP de 30 KB como máximo.") }
        }
        let aspecto = try leerAspecto(o["tema"])
        if seccion == nil && aspecto == nil && panel == nil && herramienta == nil { throw Explicado("Añade «tema», «panel», «herramienta» o «seccion»: así la extensión no hace nada.") }
        var todos: [String] = []; for p in pide + webs.map({ internet + $0 }) where !todos.contains(p) { todos.append(p) }
        if todos.count > 30 { throw Explicado("Son demasiados permisos y sitios. El máximo es 30.") }
        return Extension(nombre: nombre, seccion: seccion, permisos: todos, aspecto: aspecto, panel: panel, herramienta: herramienta)
    }

    // ---- Plantillas ----
    static let plantillas: [(carpeta: String, nombre: String, detalle: String, archivos: [String])] = [
        ("aspecto", "Ligera: aspecto", "Cambia los colores de toda la app", [ficha]),
        ("panel", "Ligera: panel en Inicio", "Un recuadro con el tiempo, conectado a un servicio de internet", [ficha, "index.html", "styles.css", "app.js"]),
        ("herramienta", "Ligera: herramienta de Studio", "Revisa el proyecto abierto y avisa de lo que falta", [ficha, "index.html", "app.js"]),
        ("seccion", "Pesada: app completa", "Diseño propio, registro con la cuenta, datos e icono para el escritorio", [ficha, "index.html", "styles.css", "app.js", "icono.png"]),
    ]
    /// Las mismas carpetas que lleva la app de Android. Las pruebas la cambian.
    nonisolated(unsafe) static var donde = Bundle.main.resourceURL!.appendingPathComponent("extensiones")
    static func plantilla(_ carpeta: String) -> [String: String] {
        let suyos = plantillas.first { $0.carpeta == carpeta }?.archivos ?? []
        return Dictionary(uniqueKeysWithValues: suyos.map { ($0, ((try? String(contentsOf: donde.appendingPathComponent(carpeta).appendingPathComponent($0), encoding: .utf8)) ?? "").replacingOccurrences(of: "\r\n", with: "\n")) })
    }
}

struct Consulta: Equatable { var titulo: String; var detalle: String; var boton: String }
typealias EnStudio = () -> (id: String, que: Contenido)?

/// Lo único que una extensión puede pedir a la app. No hay forma de cambiar nada de la cuenta. Lo que aún no tiene permitido se pregunta en ese momento.
@MainActor class Puente {
    private static let maximoPedido = 100_000
    private let nombre: String, pide: [String]
    private var concedidos: Set<String>, negadas: [String: Int] = [:]
    private let turno = Cerrojo()
    /// Los sitios de internet a los que puede conectarse.
    let sitios: [String]
    /// Los pone quien enseña la extensión.
    var preguntar: (Consulta) async -> Bool = { _ in false }
    var cerrar: () -> Void = {}
    init(_ nombre: String, _ pide: [String], _ concedidos: [String]) { self.nombre = nombre; self.pide = pide; self.concedidos = Set(concedidos); sitios = Extensible.sitios(concedidos) }
    func conceder(_ permisos: [String]) async throws {}
    func dar(_ que: String, _ datos: [String: Json]) async throws -> Json { throw Self.raro(que) }

    /// Tras dos «no» deja de preguntar hasta que se vuelva a abrir: así nadie insiste hasta cansar.
    private func consultar(_ clave: String, _ c: Consulta) async -> Bool {
        if negadas[clave, default: 0] >= 2 { return false }
        let si = await preguntar(c); if !si { negadas[clave, default: 0] += 1 }; return si
    }
    final func registrarse() async throws { if !(await consultar("entrar", Consulta(titulo: "¿Registrarte en «\(nombre)»?", detalle: "Recibe tu nombre, tu usuario, tu foto y un identificador que solo vale para ella. No recibe tu correo ni tu contraseña.", boton: "Registrarme"))) { throw Explicado("No te has registrado.") } }
    static func enJson(_ p: (id: String, que: Contenido)?) throws -> Json { guard let p else { throw Explicado("No hay ningún proyecto abierto en Studio.") }; return ["id": .texto(p.id), "nombre": .texto(p.que.nombre), "archivos": .objeto(p.que.archivos.mapValues(Json.texto))] }
    static func raro(_ que: String) -> Explicado { Explicado("IceGloo no conoce «\(que)».") }
    final func pedir(_ que: String, _ datos: [String: Json]) async throws -> Json {
        if que == "cerrar" { cerrar(); return .nulo }
        let hace = que == "archivos" || que == "proyecto" ? "proyectos" : que, protegido = Extensible.permisos.contains { $0.clave == hace }
        if !protegido && que != "entrar" { return try await dar(que, datos) }
        // De una en una: nunca hay dos preguntas a la vez.
        let respuesta: Json? = try await turno.con {
            if !protegido { return try await dar(que, datos) }
            if !concedidos.contains(hace) {
                if !pide.contains(hace) { throw Explicado("Esta extensión no tiene permiso para ver «\(hace)».") }
                if !(await consultar(hace, Consulta(titulo: "¿Dejar que «\(nombre)» lo vea?", detalle: "\(Extensible.detalle(hace)). Solo puede leerlo. Puedes quitarle el permiso en Extensiones.", boton: "Permitir"))) { throw Explicado("No se ha dado permiso para ver «\(hace)».") }
                try await conceder(pide.filter { $0 == hace || concedidos.contains($0) }); concedidos.insert(hace)
            }
            return nil
        }
        if let respuesta { return respuesta }
        return try await dar(que, datos)
    }
    /// Contesta a una petición. nil si no se entiende.
    final func responder(_ texto: String) async -> String? {
        guard texto.utf16.count <= Self.maximoPedido * 3, let p = Json.leer(texto), p.objeto != nil else { return nil }
        var bien = true, valor: Json
        do {
            let datos = p["data"]?.texto ?? ""; if datos.utf16.count > Self.maximoPedido { throw Explicado("Eso es demasiado grande para guardarlo.") }
            valor = try await pedir(p["what"]?.texto ?? "", Json.leer(datos)?.objeto ?? [:])
        } catch { bien = false; valor = .texto(Seccion.explicar(error)) }
        return (["turn": p["turn"] ?? .nulo, "n": p["n"] ?? .nulo, "ok": .bool(bien), "value": valor] as Json).escrito
    }
}

/// «proyecto» da el abierto en Studio, para las herramientas.
@MainActor final class PuenteReal: Puente {
    private let f: Fuente, id: String, proyecto: EnStudio?
    init(_ f: Fuente, _ e: Agregado, _ concedidos: [String], _ proyecto: EnStudio? = nil) { self.f = f; id = e.id; self.proyecto = proyecto; super.init(e.name, e.permissions, concedidos) }
    override func conceder(_ permisos: [String]) async throws { try await f.agregarExtension(id, permisos) }
    private func persona(_ p: Perfil) -> [String: Json] { ["usuario": .texto(p.username), "nombre": .texto(p.nombre), "bio": .texto(p.bio), "foto": Json(f.foto(p.avatar))] }
    private func yo() async throws -> [String: Json] { guard let p = try await f.personas([f.yo])[f.yo] else { throw Explicado("No se encontró tu perfil.") }; return persona(p) }
    override func dar(_ que: String, _ datos: [String: Json]) async throws -> Json {
        let clave = datos["clave"]?.texto ?? "", comun = datos["comun"]?.bool ?? false
        switch que {
        case "perfil": return .objeto(try await yo())
        case "proyectos": let yo = f.yo; return .lista(try await f.proyectos().map { ["id": .texto($0.id), "nombre": .texto($0.name), "equipo": .bool($0.isTeam), "mio": .bool($0.ownerId == yo), "cambiado": .texto($0.updatedAt)] })
        case "archivos":
            guard let cual = UUID(uuidString: datos["id"]?.texto ?? ""), let suyo = try await f.proyecto(cual.uuidString.lowercased()) else { throw Explicado("Ese proyecto no existe.") }
            return .objeto(suyo.files.mapValues(Json.texto))
        case "grupos":
            let miembros = try await f.miembros().filter { $0.status == "active" }, gente = try await f.personas(miembros.map(\.userId)), yo = f.yo, mios = Set(miembros.filter { $0.userId == yo }.map(\.groupId))
            return .lista(try await f.grupos().filter { mios.contains($0.id) }.map { g in
                let suyos: [Json] = miembros.compactMap { m in guard m.groupId == g.id, let p = gente[m.userId] else { return nil }; var o = persona(p); o["rol"] = .texto(m.role); return .objeto(o) }
                return ["id": .texto(g.id), "nombre": .texto(g.name), "descripcion": .texto(g.description), "mio": .bool(g.ownerId == yo), "miembros": .lista(suyos)]
            })
        case "proyecto": return try Self.enJson(proyecto?())
        case "entrar":
            var r = try await f.entrarExtension(id, aceptar: false); if r == nil { try await registrarse(); r = try await f.entrarExtension(id, aceptar: true) }
            guard let r else { throw Explicado("No te has registrado.") }
            var o = try await yo(); o["bio"] = nil; o["id"] = .texto(r.id); o["codigo"] = .texto(r.codigo); return .objeto(o)
        case "leer": return try await f.leerDatos(id, comun: false, clave: clave, exacta: true).first?.value ?? .nulo
        case "lista":
            return .lista(try await f.leerDatos(id, comun: comun, clave: clave, exacta: false).map { d in var o: [String: Json] = ["clave": .texto(d.key), "valor": d.value ?? .nulo, "mio": .bool(d.mine), "fecha": .texto(d.updatedAt)]; if comun { o["autor"] = Json(d.author) }; return .objeto(o) })
        case "guardar": try await f.escribirDato(id, comun: comun, clave: clave, valor: datos["valor"] == .nulo ? nil : datos["valor"]); return .nulo
        case "borrar": try await f.escribirDato(id, comun: comun, clave: clave, valor: nil); return .nulo
        default: throw Self.raro(que)
        }
    }
}

/// Para probar desde Studio: datos inventados que se olvidan al cerrar. Nada de la cuenta sale de aquí.
@MainActor final class PuentePrueba: Puente {
    private let proyecto: EnStudio?
    private var registrado = false, guardado: [(comun: Bool, clave: String, valor: Json)] = []
    init(_ pide: [String], _ concedidos: [String]? = nil, nombre: String = "Extensión", proyecto: EnStudio? = nil) { self.proyecto = proyecto; super.init(nombre, pide, concedidos ?? pide) }
    /// Una pesada se prueba como la verá la gente: pregunta antes de ver nada.
    convenience init(_ e: Extension, _ proyecto: @escaping EnStudio) { self.init(e.permisos, e.seccion == nil ? nil : e.permisos.filter(Extensible.esInternet), nombre: e.nombre, proyecto: proyecto) }
    override func dar(_ que: String, _ datos: [String: Json]) async throws -> Json {
        let clave = datos["clave"]?.texto ?? "", comun = datos["comun"]?.bool ?? false, ejemplo: [String: Json] = ["usuario": "ejemplo", "nombre": "Persona de ejemplo", "foto": .nulo]
        func quitar() { guardado.removeAll { $0.comun == comun && $0.clave == clave } }
        switch que {
        case "perfil": return .objeto(ejemplo.merging(["bio": "Así se ve un perfil"]) { a, _ in a })
        case "proyectos": return [["id": "ejemplo", "nombre": "Proyecto de ejemplo", "equipo": false, "mio": true, "cambiado": "2026-12-31T12:00:00Z"]]
        case "archivos": return ["index.html": "<h1>Hola</h1>"]
        case "grupos": return [["id": "ejemplo", "nombre": "Grupo de ejemplo", "descripcion": "", "mio": true, "miembros": [.objeto(ejemplo.merging(["bio": "", "rol": "owner"]) { a, _ in a })]]]
        case "proyecto": return try Self.enJson(proyecto?())
        case "entrar": if !registrado { try await registrarse() }; registrado = true; return .objeto(ejemplo.merging(["id": "ejemplo", "codigo": "ejemplo"]) { a, _ in a })
        case "leer": return guardado.first { !$0.comun && $0.clave == clave }?.valor ?? .nulo
        case "lista": return .lista(guardado.filter { $0.comun == comun && $0.clave.hasPrefix(clave) }.map { d in var o: [String: Json] = ["clave": .texto(d.clave), "valor": d.valor, "mio": true, "fecha": "2026-12-31T12:00:00Z"]; if comun { o["autor"] = "ejemplo" }; return .objeto(o) })
        case "guardar": quitar(); if let v = datos["valor"], v != .nulo { guardado.insert((comun, clave, v), at: 0) }; return .nulo
        case "borrar": quitar(); return .nulo
        default: throw Self.raro(que)
        }
    }
}

/// Las extensiones que hay, las que tiene esta persona y el aspecto puesto en este equipo.
@MainActor @Observable final class Extensiones: Seccion {
    @ObservationIgnored private let recuerdo: Recuerdo
    private(set) var todas: [Agregado] = []
    /// Lo que se dejó ver a cada extensión agregada.
    private(set) var puestas: [String: [String]] = [:]
    /// Lo que esta persona ha mandado a revisar. Solo para quien desarrolla.
    private(set) var envios: [Envio] = []
    /// La extensión cuyo aspecto se usa. Se recuerda para ponerlo al abrir la app, también sin conexión.
    private(set) var usado: String?
    private var suyo: Aspecto?
    var probando: Aspecto?
    init(_ f: Fuente, _ vida: Vida, _ recuerdo: Recuerdo) {
        self.recuerdo = recuerdo; super.init(f, vida)
        suyo = Extensible.aspectoOnada(recuerdo.leer("aspecto").flatMap(Json.leer)); usado = suyo == nil ? nil : recuerdo.leer("aspecto-de")
    }
    var aspecto: Aspecto? { probando ?? suyo }
    var agregadas: [Agregado] { todas.filter { $0.published && puestas[$0.id] != nil } }
    /// Las pesadas, para la barra lateral: se abren aparte.
    var conSeccion: [Agregado] { agregadas.filter { $0.section != nil && faltan($0).isEmpty } }
    var conPanel: [Agregado] { agregadas.filter { $0.panel != nil && faltan($0).isEmpty } }
    var conHerramienta: [Agregado] { agregadas.filter { $0.tool != nil && faltan($0).isEmpty } }

    override func leer() async throws -> () -> Void {
        async let a = f.extensiones(); async let b = f.misExtensiones(); let (hay, mias) = try await (a, b)
        return {
            pon(self, \.todas, hay); pon(self, \.puestas, Dictionary(mias.map { ($0.extensionId, $0.granted) }) { a, _ in a })
            // Si la quitaron o la actualizaron, el aspecto de aquí se pone al día.
            if let u = self.usado { self.ponerAspecto(self.agregadas.first { $0.id == u }) }
        }
    }
    // Si falla, se queda la lista que hubiera.
    func cargarEnvios() async { if let e = try? await f.envios() { pon(self, \.envios, e.filter { $0.ownerId == yo }) } }
    /// Lo que hay que aceptar para usarla y todavía no se ha aceptado. Una pesada pregunta lo de la cuenta cuando lo necesita; los sitios de internet, antes.
    func faltan(_ e: Agregado) -> [String] { let ya = puestas[e.id] ?? []; return e.permissions.filter { (!e.pesada || Extensible.esInternet($0)) && !ya.contains($0) } }

    private func ponerAspecto(_ e: Agregado?) {
        let a = Extensible.aspectoOnada(e?.theme), id = a == nil ? nil : e!.id
        recuerdo.poner("aspecto", a == nil ? nil : e!.theme!.escrito); recuerdo.poner("aspecto-de", id); pon(self, \.usado, id); pon(self, \.suyo, a)
    }
    func usarAspecto(_ e: Agregado, _ si: Bool) { probando = nil; ponerAspecto(si ? e : nil); if si && usado == nil { fallo("Ese aspecto no se puede usar en esta versión de IceGloo.") } }
    @discardableResult func agregar(_ e: Agregado) -> Tarea_ {
        hacer("«\(e.name)» agregada.") { let nueva = self.puestas[e.id] == nil, ya = self.puestas[e.id] ?? [], faltan = self.faltan(e); try await self.f.agregarExtension(e.id, e.permissions.filter { faltan.contains($0) || ya.contains($0) }); try await self.releer(); if nueva && e.aspecto != nil { self.usarAspecto(e, true) } }
    }
    @discardableResult func quitar(_ e: Agregado) -> Tarea_ { hacer("«\(e.name)» quitada.") { try await self.f.quitarExtension(e.id); try await self.releer() } }
    @discardableResult func retirar(_ e: Agregado) -> Tarea_ { hacer("«\(e.name)» retirada para todos.") { try await self.f.retirarExtension(e.id); try await self.releer() } }
    /// Da o quita a una pesada el permiso de ver algo de la cuenta.
    @discardableResult func permitir(_ e: Agregado, _ permiso: String, _ si: Bool) -> Tarea_ { hacer { let ya = self.puestas[e.id] ?? []; try await self.f.agregarExtension(e.id, e.permissions.filter { $0 == permiso ? si : ya.contains($0) }); try await self.releer() } }
    /// Prepara una de sus páginas. «proyecto» da el abierto en Studio.
    func pagina(_ e: Agregado, _ cual: String, _ proyecto: EnStudio? = nil) async throws -> EnVisor { EnVisor(id: "ext-" + e.id, archivos: try await f.archivosExtension(e.id), principal: cual, titulo: e.name, puente: PuenteReal(f, e, puestas[e.id] ?? [], proyecto)) }
    @discardableResult func crear(_ plantilla: String, _ luego: @escaping (String) -> Void) -> Tarea_ {
        hacer { let a = Extensible.plantilla(plantilla), e = try Extensible.leer(a); luego(try await self.f.crear(Contenido(nombre: e.nombre, principal: e.pagina ?? Extensible.ficha, archivos: a), equipo: false, id: nil).id) }
    }
}
