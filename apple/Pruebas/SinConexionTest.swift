import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
import Testing
@testable import Nucleo

/// Un servidor con varios proyectos que se puede apagar.
@MainActor private final class Apagable: FuenteCon {
    var apagado = false, sinEscribir = false, pierdeRespuesta = false, hechos: [String] = [], n = 1
    var todos = ["p1": Apagable.nuevo("p1", "Laberinto", ["index.html": "uno", "b.js": "b"]), "p2": Apagable.nuevo("p2", "Otro", ["index.html": "dos"])]
    static func nuevo(_ id: String, _ nombre: String, _ a: [String: String]) -> ProyectoLleno { ProyectoLleno(id: id, ownerId: "yo", name: nombre, files: a, mainFile: "index.html", isTeam: false, updatedAt: "2027-01-01T00:00:00Z") }
    private func va() throws { if apagado { throw Desconectado() } }
    override func proyectos() async throws -> [Proyecto] { try va(); return todos.values.map { Proyecto(id: $0.id, name: $0.name, ownerId: $0.ownerId, isTeam: $0.isTeam, createdAt: $0.updatedAt, updatedAt: $0.updatedAt) }.sorted { $0.id < $1.id } }
    override func proyecto(_ id: String) async throws -> ProyectoLleno? { try va(); return todos[id] }
    override func cambiado(_ id: String) async throws -> String? { try va(); return todos[id]?.updatedAt }
    override func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? {
        try va(); hechos.append("guardar \(id) \(poner.keys.sorted().joined(separator: ",")) \(quitar.joined(separator: ","))"); guard !sinEscribir, var p = todos[id] else { return nil }
        p.files.merge(poner) { _, b in b }; for q in quitar { p.files[q] = nil }; p.name = nombre ?? p.name; p.updatedAt = "2027-01-01T00:00:0\(n)Z"; n += 1; todos[id] = p; return p
    }
    override func crear(_ c: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno {
        try va(); if todos[id!] != nil { throw ErrorServidor(texto: "23505 duplicate key", codigo: 409) }
        let p = ProyectoLleno(id: id!, ownerId: "yo", name: c.nombre, files: c.archivos, mainFile: c.principal, isTeam: equipo, updatedAt: "2027-01-01T00:01:00Z"); todos[id!] = p; if pierdeRespuesta { pierdeRespuesta = false; throw Desconectado() }; return p
    }
    override func borrarProyecto(_ id: String) async throws { try va(); todos[id] = nil }
    override func extensiones() async throws -> [Agregado] { try va(); return try await super.extensiones() }
    override func misExtensiones() async throws -> [Puesta] { try va(); return try await super.misExtensiones() }
    override func agregarExtension(_ id: String, _ permisos: [String]) async throws { try va(); try await super.agregarExtension(id, permisos) }
    override func archivosExtension(_ id: String) async throws -> [String: String] { try va(); return ["index.html": id] }
    override func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension] { try va(); return try await super.leerDatos(id, comun: comun, clave: clave, exacta: exacta) }
    override func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws { try va(); try await super.escribirDato(id, comun: comun, clave: clave, valor: valor) }
    override func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro? { try va(); return try await super.entrarExtension(id, aceptar: aceptar) }
    override func store() async throws -> [Publicacion] { try va(); return try await super.store() }
    override func leer(_ p: Publicacion) async throws -> [String: String] { try va(); return ["index.html": p.title] }
}
private final class Cdn: Tubo, @unchecked Sendable {
    var apagado = false, pedidos = 0
    func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) {
        if apagado { throw Desconectado() }; pedidos += 1; let u = p.url!, letras = u.host == "fonts.googleapis.com"
        let cuerpo = letras ? "@font-face{src:url(https://fonts.gstatic.com/s/a.woff2)}" : u.path == "/mod.js" ? "import \"./otro.js\";" : "let a"
        return (Data(cuerpo.utf8), HTTPURLResponse(url: u, statusCode: u.path == "/mal" ? 404 : 200, httpVersion: nil, headerFields: ["Content-Type": letras ? "text/css" : u.host == "fonts.gstatic.com" ? "font/woff2" : "text/javascript", "Cache-Control": "max-age=60"])!)
    }
}

@MainActor @Suite final class SinConexionTest {
    private let falsa: FuenteFalsa, s: Apagable, d = DiscoEnMemoria(); private var f: FuenteLocal
    init() { _ = plantillasListas; falsa = FuenteFalsa(); s = Apagable(falsa); f = FuenteLocal(s, d, "yo") }
    private func reabrir() { f = FuenteLocal(s, d, "yo") }
    private func guarda(_ id: String, _ t: String) async throws -> ProyectoLleno? { try await f.guardar(id, poner: ["index.html": t], quitar: [], nombre: nil, principal: nil) }

    @Test func unProyectoAbiertoSeEditaSinConexionYSeSubeAlVolver() async throws {
        _ = try await f.proyectos(); _ = try await f.proyecto("p1"); s.apagado = true; #expect(try await guarda("p1", "uno2")?.files["index.html"] == "uno2"); #expect(f.sinRed && f.soloAqui("p1"))
        #expect(try await f.proyectos().map(\.id) == ["p1"]); await falla { _ = try await f.proyecto("p2") }; reabrir(); #expect(try await f.proyecto("p1")?.files["index.html"] == "uno2"); #expect(!(await f.reconectar())); #expect(f.porSubir)
        s.todos["p1"]!.files["b.js"] = "suyo"; s.todos["p1"]!.updatedAt = "otro"; s.hechos = []; s.apagado = false // otra persona cambia otro archivo
        #expect(await f.reconectar()); #expect(!f.sinRed && !f.porSubir); #expect(s.hechos == ["guardar p1 index.html "]); #expect(s.todos["p1"]!.files == ["index.html": "uno2", "b.js": "suyo"]); #expect(try await f.proyecto("p1")?.files["b.js"] == "suyo")
    }
    @Test func unProyectoCreadoSinConexionLlegaUnaSolaVez() async throws {
        _ = try await f.proyectos(); s.apagado = true; let p = try await f.crear(Contenido(nombre: "Nuevo", principal: "index.html", archivos: ["index.html": "a"]), equipo: false, id: nil); _ = try await guarda(p.id, "b")
        #expect(try await f.proyectos().map(\.id).contains(p.id)); #expect(try await f.cambiado(p.id) == p.updatedAt); s.apagado = false; s.pierdeRespuesta = true; #expect(!(await f.reconectar())); #expect(await f.reconectar()); #expect(s.todos.count == 3 && s.todos[p.id]?.files["index.html"] == "b" && !f.porSubir)
        s.apagado = true; let q = try await f.crear(Contenido(nombre: "Fuera", principal: nil, archivos: ["a.txt": ""]), equipo: false, id: nil); try await f.borrarProyecto(q.id); #expect(!f.porSubir)
    }
    @Test func siYaNoSePuedeEscribirSeGuardaUnaCopia() async throws {
        for permiso in [true, false] {
            _ = try await f.proyecto("p1"); s.apagado = true; _ = try await guarda("p1", "mio"); s.apagado = false; if permiso { s.sinEscribir = true } else { s.todos["p1"] = nil }
            var aviso: String?; f.alRescatar = { aviso = $0 }; #expect(await f.reconectar()); #expect(aviso == "Laberinto"); let copia = try #require(s.todos.values.first { $0.name == "Laberinto (copia)" }); #expect(copia.files["index.html"] == "mio" && !f.porSubir); s.todos[copia.id] = nil; s.sinEscribir = false
        }
    }
    @Test func extensionesYPaginasYaAbiertas() async throws {
        let todas = try await f.extensiones(); _ = try await f.misExtensiones(); _ = try await f.archivosExtension("x1"); try await f.agregarExtension("x4", []); let p = try await f.store()[0]; _ = try await f.leer(p); let r = try await f.entrarExtension("x1", aceptar: true); s.apagado = true
        #expect(try await f.extensiones() == todas); #expect(try await f.archivosExtension("x1")["index.html"] == "x1"); #expect(try await f.archivosExtension("x4")["index.html"] == "x4"); #expect(try await f.leer(p)["index.html"] == p.title)
        await falla { _ = try await f.leer(try await f.store()[1]) }; await falla { _ = try await f.archivosExtension("x3") }; #expect(try await f.entrarExtension("x1", aceptar: false) == Registro(id: r!.id, codigo: "")); await falla { _ = try await f.entrarExtension("x3", aceptar: false) }; await falla { try await f.agregarExtension("x5", []) }
    }
    @Test func losDatosDeUnaExtensionNoSePierdenNiSeInventan() async throws {
        func lee(_ c: String, _ exacta: Bool) async throws -> [String] { try await f.leerDatos("x1", comun: false, clave: c, exacta: exacta).map(\.key) }; func pone(_ c: String, _ v: Json?) async throws { try await f.escribirDato("x1", comun: false, clave: c, valor: v) }
        try await pone("nota/1", "hola"); try await pone("otra", "x"); d.vaciar(); reabrir(); _ = try await lee("nota/", false); s.apagado = true; #expect(try await lee("nota/", false) == ["nota/1"]); #expect(try await lee("nota/2", true).isEmpty)
        await falla { _ = try await lee("otra", true) }; await falla { _ = try await lee("", false) } // no se sabe: no se dice que no hay
        try await pone("nota/2", "dos"); try await pone("nota/1", nil); await falla { try await f.escribirDato("x1", comun: true, clave: "k", valor: 1) }
        reabrir(); #expect(try await lee("nota/", false) == ["nota/2"]); #expect(f.porSubir); s.apagado = false; #expect(await f.reconectar()); #expect(!f.porSubir); #expect(falsa.guardado.keys.map(\.clave).sorted() == ["nota/2", "otra"])
    }
    @Test func studioDiceDondeEstaGuardado() async {
        let reloj = RelojFalso(), t = Taller(f, Vida(), RecuerdoFalso(), reloj); await t.cargar().value; #expect(t.abierto?.id == "p1"); s.apagado = true; t.escribir("sin red"); await reloj.pasa(1); #expect(t.estado == .local); await t.publicarExtension {}.value; #expect(t.aviso?.error == true)
        s.apagado = false; #expect(await f.reconectar()); await t.volver(); #expect(t.estado == .guardado && t.texto == "sin red"); #expect(s.todos["p1"]!.files["index.html"] == "sin red")
    }
    @Test func lasBibliotecasYaUsadasSirvenSinConexion() async {
        let b = Bibliotecas(FileManager.default.temporaryDirectory.appendingPathComponent("icegloo-" + UUID().uuidString), tubo: Cdn()), web = Cdn(), c = Bibliotecas(FileManager.default.temporaryDirectory.appendingPathComponent("icegloo-" + UUID().uuidString), tubo: web); defer { b.vaciar(); c.vaciar() }
        func dice(_ u: String) -> String? { c.leer(u).map { String(decoding: $0.datos, as: UTF8.self) } }
        let pagina = ["index.html": "<script src='https://unpkg.com/mod.js'></script><link href=\"https://fonts.googleapis.com/css2?family=Inter&amp;display=swap\"><script src='https://unpkg.com/mal'></script><script src='https://api.ejemplo.com/x.js'></script>"]
        await c.guardar(pagina); #expect(dice("https://unpkg.com/mod.js") == "import \"./otro.js\";"); #expect(dice("https://unpkg.com/otro.js") == "let a"); #expect(dice("https://fonts.gstatic.com/s/a.woff2") == "let a"); #expect(dice("https://unpkg.com/mal") == nil && dice("https://api.ejemplo.com/x.js") == nil)
        #expect(dice("https://fonts.googleapis.com/css2?family=Inter&display=swap") == "@font-face{src:url(icegloo-visor://fonts.gstatic.com/s/a.woff2)}"); #expect(Bibliotecas.desviar("a https://unpkg.com/x https://otra.com/") == "a icegloo-visor://unpkg.com/x https://otra.com/")
        let antes = web.pedidos; web.apagado = true; await c.guardar(pagina); #expect(web.pedidos == antes && dice("https://unpkg.com/mod.js") != nil); await b.guardar(pagina) { $0 != "unpkg.com" }; #expect(b.leer("https://unpkg.com/mod.js") == nil && b.leer("https://fonts.gstatic.com/s/a.woff2") != nil)
        #expect(Bibliotecas.esBiblioteca("https://cdn.jsdelivr.net/x")); for no in ["https://api.ejemplo.com/", "http://unpkg.com/", "https://unpkg.com:8443/", "https://unpkg.com@malo.net/"] { #expect(!Bibliotecas.esBiblioteca(no)) }
    }
}
