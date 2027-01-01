import Foundation
import Observation
import Testing
@testable import Nucleo

@MainActor private final class Cambiante: FuenteFalsa {
    var antes: (() async throws -> Void)?, sinPermiso = false, sinGrupos = false, sinConexiones = false, comandoViejo = false, veces = 0
    override func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? { veces += 1; try await antes?(); return sinPermiso ? nil : try await super.guardar(id, poner: poner, quitar: quitar, nombre: nombre, principal: principal) }
    override func grupos() async throws -> [Grupo] { if sinGrupos { throw Desconectado() }; return try await super.grupos() }
    override func conexiones() async throws -> [ConexionMcp] { if sinConexiones { throw Desconectado() }; return try await super.conexiones() }
    override func comandos() async throws -> [ComandoTerminal] { comandoViejo ? [ComandoTerminal(id: 1, projectId: "p1", authorName: "IA", command: "ls", status: "pendiente", createdAt: Self.hace(700))] : try await super.comandos() }
}

@MainActor @Suite struct SeccionesTest {
    let f: FuenteFalsa, vida = Vida(), reloj = RelojFalso()
    init() { _ = plantillasListas; f = FuenteFalsa() }
    private func abrir(_ g: FuenteFalsa? = nil) async -> Taller { let t = Taller(g ?? f, vida, RecuerdoFalso(), reloj); await t.cargar().value; return t }

    @Test func creaUnProgramaDeWindows() async { let t = await abrir(); await t.compilar(" Laberinto ", nil, "windows").value; #expect(f.hechos == ["compilar p1 Laberinto windows"]); #expect(t.compilaciones?.map { $0.platform ?? "apk" } == ["windows", "apk"]) }
    @Test func abreElPrincipalYGuardaSoloAlDejarDeEscribir() async {
        let t = await abrir(); #expect(t.archivo == "index.html" && t.estado == .guardado)
        t.escribir("a"); await reloj.pasa(0.5); t.escribir("ab"); await reloj.pasa(0.5); #expect(f.hechos.isEmpty); #expect(t.estado == .pendiente)
        await reloj.pasa(0.4); #expect(f.hechos == ["guardar [index.html] []"]); #expect(f.servidorTiene.files["index.html"] == "ab"); #expect(t.estado == .guardado)
    }
    @Test func siFallaLaRedAvisaYReintentaSinPerderNada() async {
        let g = Cambiante(); g.antes = { throw Desconectado() }; let t = await abrir(g); t.escribir("mio"); await reloj.pasa(0.9); #expect(t.estado == .fallo && t.texto == "mio")
        await t.abrir("p2").value; #expect(t.abierto?.id == "p1"); #expect(t.aviso?.error == true)
        g.antes = nil; await reloj.pasa(10.1); #expect(g.servidorTiene.files["index.html"] == "mio"); #expect(t.estado == .guardado)
    }
    @Test func escribirMientrasSeGuardaNoSePierdeNiCortaElGuardado() async {
        let puerta = Puerta(), g = Cambiante(); g.antes = { await puerta.pasar() }; let t = await abrir(g)
        t.escribir("uno"); await reloj.pasa(0.9); #expect(t.estado == .guardando); t.escribir("dos"); puerta.abrir(); await seguir()
        #expect(t.texto == "dos" && t.estado == .pendiente); #expect(g.servidorTiene.files["index.html"] == "uno")
        await reloj.pasa(0.9); #expect(g.servidorTiene.files["index.html"] == "dos"); #expect(g.hechos.count == 2)
    }
    @Test func sinPermisoNoReintenta() async { let g = Cambiante(); g.sinPermiso = true; let t = await abrir(g); t.escribir("x"); await reloj.pasa(60); await reloj.pasa(60); #expect(g.veces == 1); #expect(t.estado == .sinPermiso) }
    @Test func loQueCambiaOtraPersonaLlegaSinPisarLoMio() async {
        let t = await abrir(); t.escribir("mio"); f.servidorTiene.files["styles.css"] = "suyo"; f.servidorTiene.files["index.html"] = "suyo"; f.servidorTiene.updatedAt = "2030-01-01T00:00:00Z"
        await t.mirar(); #expect(t.contenido.archivos["styles.css"] == "suyo"); #expect(t.texto == "mio"); await reloj.pasa(0.9); #expect(f.servidorTiene.files["index.html"] == "mio"); #expect(f.servidorTiene.files["styles.css"] == "suyo")
    }
    @Test func renombrarYBorrarArchivos() async {
        let t = await abrir(); #expect(t.crearArchivo("index.html") != nil); #expect(t.crearArchivo("../x") != nil); #expect(t.crearArchivo("a.html") == nil)
        #expect(t.renombrarArchivo("index.html", "inicio.html") == nil); #expect(t.contenido.principal == "inicio.html"); t.borrarArchivo("a.html"); #expect(!t.pestanas.contains("a.html"))
        await reloj.pasa(0.9); #expect(f.servidorTiene.files["index.html"] == nil && f.servidorTiene.files["inicio.html"] != nil)
    }
    @Test func pulsarDosVecesHaceUnaSolaCosa() async { let g = Cambiante(), puerta = Puerta(), t = await abrir(g); g.antes = { await puerta.pasar() }; t.escribir("x"); t.crear("Uno"); t.crear("Uno"); await seguir(); puerta.abrir(); await hasta { !t.ocupado }; #expect(g.hechos.filter { $0 == "crear Uno" }.count == 1) }
    @Test func unaActualizacionCalladaQueFallaNoBorraLoQueSeVe() async { let g = Cambiante(), s = Grupos(g, vida); await s.cargar().value; g.sinGrupos = true; await s.cargar(callada: true).value; #expect(s.todos.count == 2 && s.aviso == nil); await s.cargar().value; #expect(s.aviso?.error == true && !s.cargando) }
    @Test func unaActualizacionSinNovedadesNoRedibuja() async {
        let s = Grupos(f, vida); await s.entrar(Grupo(id: "g1", name: "Estudio Norte", description: "Juegos pequeños los fines de semana", ownerId: "yo")).value; var veces = 0
        withObservationTracking { _ = (s.todos, s.abierto, s.mensajes, s.compartidos, s.aviso, s.cargando, s.lista, s.nombre("bea")) } onChange: { MainActor.assumeIsolated { veces += 1 } }
        await s.cargar(callada: true).value; await s.mirarChat(); #expect(veces == 0)
    }
    @Test func alCerrarLaSesionNoLlegaNadaTarde() async { let s = Tienda(f, vida); vida.cortar(); await s.cargar().value; #expect(s.todas.isEmpty && !s.lista) }
    @Test func elServidorDeConexionesCaidoNoTapaLoDemas() async { let g = Cambiante(); g.sinConexiones = true; let s = Conectores(g, vida); await s.cargar().value; #expect(s.conexiones == nil && s.apps.count == 1 && s.aviso == nil) }
    @Test func laBibliotecaSumaSoloLoMioYCubreTreintaDias() async { let s = Biblioteca(f, vida); await s.cargar().value; #expect(s.usos.count == 30 && s.usos.last == 3); #expect(s.mias.allSatisfy { $0.ownerId == "yo" }) }
    @Test func unComandoPendienteViejoNoSePuedeAprobar() async { let g = Cambiante(); g.comandoViejo = true; let s = Termux(g, vida); await s.cargar().value; #expect(s.pendientes.isEmpty && s.hechos.count == 1) }
    @Test func permitirTodoYQuitarlo() async { let s = Termux(f, vida); await s.cargar().value; #expect(s.puedeTodo(s.pendientes[0])); #expect(s.permisos.map(\.name) == ["Gemini"]); await s.permitirTodo(s.pendientes[0]).value; await s.quitarPermiso(s.permisos[0]).value; #expect(f.hechos == ["permitir 1", "quitar permiso c2"]) }
    @Test func losPermisosDelServidorSeExplican() { #expect(Seccion.explicar(ErrorServidor(texto: "42501 new row violates row-level security", codigo: 403)) == "No tienes permiso para hacer eso."); #expect(Seccion.explicar(ErrorServidor(texto: "P0001 Máximo 20 proyectos", codigo: 400)) == "Máximo 20 proyectos.") }
}
