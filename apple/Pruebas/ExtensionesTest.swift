import Foundation
import Testing
@testable import Nucleo

@MainActor @Suite struct ExtensionesTest {
    let f: FuenteFalsa, r = RecuerdoFalso()
    init() { _ = plantillasListas; f = FuenteFalsa() }
    private func nueva() -> Extensiones { Extensiones(f, Vida(), r) }
    private func x(_ i: Int) -> Agregado { FuenteFalsa.extendidas[i] }
    private func lee(_ json: String) throws -> Extension { try Extensible.leer([Extensible.ficha: json, "a.html": ""]) }
    private let todo = Extensible.permisos.map(\.clave)

    @Test func lasPlantillasSonValidas() throws { #expect(try Extensible.leer(Extensible.plantilla("aspecto")).aspecto?.claro != nil); for p in Extensible.plantillas.dropFirst() { #expect(try Extensible.leer(Extensible.plantilla(p.carpeta)).pagina == "index.html") } }
    @Test(arguments: [
        ("error de escritura", #"{"nombre""#), ("error de escritura", "[]"), ("«nombre»", "{}"), ("así la extensión", #"{"nombre":"A"}"#), ("que no existe", #"{"nombre":"A","seccion":"b.html"}"#),
        ("El permiso «correo»", #"{"nombre":"A","seccion":"a.html","permisos":["correo"]}"#), ("le falta el color", #"{"nombre":"A","tema":{"oscuro":{}}}"#), ("tiene que ser una lista", #"{"nombre":"A","seccion":"a.html","permisos":"perfil"}"#),
        ("necesita «seccion»", #"{"nombre":"A","tipo":"pesada","panel":"a.html"}"#), ("no lleva «seccion»", #"{"nombre":"A","tipo":"ligera","seccion":"a.html"}"#), ("«ligera» o «pesada»", #"{"nombre":"A","tipo":"media","panel":"a.html"}"#),
        ("no es un sitio", #"{"nombre":"A","panel":"a.html","internet":["https://a.com/x"]}"#), ("«alto»", #"{"nombre":"A","panel":"a.html","alto":9000}"#), ("«icono»", #"{"nombre":"A","panel":"a.html","icono":"a.html"}"#),
    ]) func explicaLoQueEstaMal(_ dice: String, _ json: String) { do { _ = try lee(json); Issue.record("Tenía que fallar") } catch { #expect(Seccion.explicar(error).contains(dice)) } }
    @Test func unAspectoIlegibleNoSeAcepta() { do { _ = try lee(Extensible.plantilla("aspecto")[Extensible.ficha]!.replacingOccurrences(of: "#F4F1FF", with: "#15132A")); Issue.record("Tenía que fallar") } catch { #expect(Seccion.explicar(error).contains("casi no se lee")) } }
    @Test func sinPermisoNoSeVeNadaYNuncaSaleElCorreo() async throws {
        let nada = PuenteReal(f, x(1), []); for que in ["perfil", "proyectos", "archivos", "grupos", "sesion", "store"] { await falla { _ = try await nada.pedir(que, [:]) } }
        let p = PuenteReal(f, x(1), todo); var salida = ""; for que in ["perfil", "proyectos", "grupos"] { salida += try await p.pedir(que, [:]).escrito }
        #expect(salida.contains("ana_01")); #expect(salida.contains("Estudio Norte")); #expect(!salida.contains("@")); #expect(!salida.contains("Clase de dise")) // a ese grupo solo está invitada
        #expect(!(try await PuentePrueba(todo).pedir("perfil", [:])).escrito.contains("ana"))
    }
    @Test func cadaParteGuardaEnSuSitio() async throws {
        for p in [PuenteReal(f, x(1), []), PuentePrueba([])] as [Puente] {
            _ = try await p.pedir("guardar", j(#"{"clave":"a","valor":{"n":1}}"#)); _ = try await p.pedir("guardar", j(#"{"clave":"a","valor":2,"comun":true}"#))
            #expect(try await p.pedir("leer", j(#"{"clave":"a"}"#)).escrito == #"{"n":1}"#); #expect(try await p.pedir("lista", j(#"{"comun":true}"#)).lista?.count == 1)
            _ = try await p.pedir("borrar", j(#"{"clave":"a"}"#)); #expect(try await p.pedir("leer", j(#"{"clave":"a"}"#)) == .nulo); #expect(try await p.pedir("lista", j(#"{"comun":true}"#)).lista?.count == 1)
        }
    }
    @Test func lasRespuestasLlevanSuNumeroYLosFallosSeExplican() async throws {
        let p = PuentePrueba([]), t = try #require(await p.responder(#"{"turn":3,"n":9,"what":"perfil","data":"{}"}"#)), o = try #require(Json.leer(t)); #expect(o["turn"] == 3 && o["n"] == 9 && o["ok"] == false); #expect(o["value"]?.texto?.contains("permiso") == true)
        #expect(await p.responder("basura") == nil); #expect(await p.responder(#"{"n":1,"what":"nada","data":"{"}"#)?.contains(#""ok":false"#) == true)
    }
    @Test func agregarUnAspectoLoPoneYSeRecuerdaAlVolver() async {
        f.puestas = []; let e = nueva(); await e.cargar().value; #expect(e.aspecto == nil); await e.agregar(x(1)).value; #expect(e.usado == "x2"); #expect(nueva().aspecto == e.aspecto && e.aspecto != nil)
        await e.quitar(x(1)).value; #expect(e.aspecto == nil && nueva().aspecto == nil); #expect(f.hechos == ["agregar x2", "quitar x2"])
    }
    @Test func lasLigerasSeAceptanEnterasYLasPesadasSoloInternet() async {
        f.puestas = []; let e = nueva(); await e.cargar().value; let pesada = x(2), ligera = x(4); #expect(e.faltan(pesada) == ["internet:api.ejemplo.com"]); #expect(e.faltan(ligera) == ["proyectos"])
        await e.agregar(pesada).value; await e.agregar(ligera).value; #expect(f.hechos == ["agregar x3 internet:api.ejemplo.com", "agregar x5 proyectos"]); #expect(e.conSeccion.map(\.id) == ["x3"]); #expect(e.conHerramienta.map(\.id) == ["x5"])
        await e.permitir(pesada, "grupos", true).value; #expect(f.hechos.last == "agregar x3 grupos,internet:api.ejemplo.com"); await e.permitir(pesada, "grupos", false).value; #expect(f.puestas.last?.granted == ["internet:api.ejemplo.com"])
    }
    @Test func unaPesadaPreguntaAlUsarloYNoInsiste() async throws {
        var digo = false, veces = 0; let p = PuenteReal(f, x(2), ["internet:api.ejemplo.com"]); p.preguntar = { _ in veces += 1; return digo }; #expect(p.sitios == ["api.ejemplo.com"])
        await falla { _ = try await p.pedir("proyectos", [:]) }; #expect(veces == 0) // no lo pide en su ficha: ni se pregunta
        for _ in 0..<3 { await falla { _ = try await p.pedir("grupos", [:]) } }; #expect(veces == 2)
        digo = true; _ = try await p.pedir("perfil", [:]); _ = try await p.pedir("perfil", [:]); #expect(veces == 3); #expect(f.hechos.last == "agregar x3 internet:api.ejemplo.com,perfil")
    }
    @Test func dosPreguntasNuncaSalenALaVez() async { var juntas = 0, maximo = 0; let p = PuenteReal(f, x(2), []); p.preguntar = { _ in juntas += 1; maximo = max(maximo, juntas); await seguir(); juntas -= 1; return true }; async let a = p.pedir("perfil", [:]); async let b = p.pedir("grupos", [:]); async let c = p.pedir("entrar", [:]); _ = try? await (a, b, c); #expect(maximo == 1) }
    @Test func registrarsePreguntaUnaVezYNoDaElCorreo() async throws {
        let p = PuenteReal(f, x(2), []); await falla { _ = try await p.pedir("entrar", [:]) }; #expect(f.registrado == nil); var veces = 0; p.preguntar = { _ in veces += 1; return true }
        let yo = try await p.pedir("entrar", [:]); _ = try await p.pedir("entrar", [:]); #expect(veces == 1); #expect(yo["id"] == "r-x3"); #expect(!yo.escrito.contains("@") && !yo.escrito.contains("\"yo\""))
    }
    @Test func unaHerramientaRecibeElProyectoAbierto() async throws { await falla { _ = try await PuenteReal(f, x(4), ["proyectos"]).pedir("proyecto", [:]) }; #expect(try await PuenteReal(f, x(4), ["proyectos"]) { ("p1", Estudio.plantilla) }.pedir("proyecto", [:]).escrito.contains("index.html")) }
    @Test func soloEntraALosSitiosAceptados() { let s = ["api.a.com", "*.b.com"]; #expect(Extensible.sitioPermitido("api.a.com", s) && Extensible.sitioPermitido("x.b.com", s) && Extensible.sitioPermitido("z.net", ["*"])); for no in ["a.com", "api.a.com.malo.net", "malob.com", "b.com"] { #expect(!Extensible.sitioPermitido(no, s)) } }
    @Test func loDeUnDesarrolladorEsperaRevision() async {
        let e = nueva(); await e.cargarEnvios(); #expect(e.envios.map(\.name) == ["Marea"]); let a = Admin(f, Vida()); await a.ver(.extensiones).value; #expect(a.envios.map(\.name) == ["Radio Norte"]); #expect(a.autores["leo"]?.username == "leo_dev")
        await a.revisar(a.envios[0], false, "Falta el icono").value; await a.desarrollador(" @ana_01 ", true).value; #expect(f.hechos == ["revisar v1 false Falta el icono", "dev ana_01 true"])
    }
    @Test func crearAbreUnProyectoConLaPlantilla() async { var id: String?; await nueva().crear("seccion") { id = $0 }.value; #expect(id == "nuevo"); #expect(f.hechos == ["crear Notas"]) }
    @Test func elServidorExplicaPorQueNo() { #expect(Seccion.explicar(ErrorServidor(texto: "ICE: Solo administración puede hacer eso.", codigo: 400)) == "Solo administración puede hacer eso.") }
}
