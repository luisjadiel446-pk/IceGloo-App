import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
import Testing
@testable import Nucleo

private struct VersionFalsa: Tubo {
    var cuerpo = #"{"tag_name":"v3.0.0-beta.2","assets":[{"name":"IceGloo.dmg"},{"name":"IceGloo.ipa"}]}"#, estado = 200
    func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) { (Data(cuerpo.utf8), HTTPURLResponse(url: p.url!, statusCode: estado, httpVersion: nil, headerFields: nil)!) }
}
@MainActor @Suite struct ModeloTest {
    let s = ServidorFalso(), caja = RecuerdoFalso(), ajustes = RecuerdoFalso(), reloj = RelojFalso()
    private func conexion() -> Conexion { Conexion(guardado: caja, agente: "x", tubo: s) { [reloj] in MainActor.assumeIsolated { reloj.ahora() } } }
    private func nuevo(_ disco: @escaping (String) -> Disco = { _ in DiscoEnMemoria() }) async -> Modelo { let c = conexion(), m = Modelo(Nube(c, FuenteNube(c)), ajustes, reloj: reloj, disco: disco); await m.empezar(); return m }
    private func dentro() async -> Modelo { let m = await nuevo(); #expect(!(await m.entrar("ana@correo.com", "clave", recordar: true)).error); await hasta { m.resumen != nil && !m.cargando }; return m }

    @Test func entraCargaLaCuentaYGuardaLaSesion() async {
        s.admin = true; let m = await dentro(); #expect(m.fase == .dentro); #expect(m.cuenta?.nombre == "Ana Ruiz"); #expect(m.cuenta!.admin && m.cuenta!.google && m.cuenta!.tieneClave)
        #expect(m.resumen!.ias == ["Claude", "gemini-3-flash"]); #expect(m.resumen!.terminal && m.resumen!.invitaciones == 1 && m.resumen!.actividad.last == 2); #expect(caja.leer("sesion")!.contains("access_token")); #expect(await nuevo().fase == .dentro) // al volver a abrir la app
    }
    @Test func sinMantenerLaSesionNoSeEscribeEnElDisco() async { let m = await nuevo(); _ = await m.entrar("ana@correo.com", "clave", recordar: false); #expect(m.fase == .dentro); #expect(caja.leer("sesion") == nil); #expect(await nuevo().fase == .fuera) }
    @Test func unaClaveMalaSeExplica() async { s.reglas["grant_type=password"] = { (400, #"{"code":400,"error_code":"invalid_credentials","msg":"Invalid login credentials"}"#) }; let m = await nuevo(); #expect(await m.entrar("ana@correo.com", "x", recordar: true).texto.contains("Revisa el correo")); #expect(m.fase == .fuera) }
    @Test func laSesionCaducadaSeRenuevaUnaSolaVezAunqueHayaVariasPeticiones() async { let m = await dentro(); s.limpiar(); reloj.adelanta(7200); await m.cargar(); #expect(s.pedidos.filter { $0.contains("grant_type=refresh_token") }.count == 1); #expect(m.fallo == nil); #expect(caja.leer("sesion")!.contains("r2")) }
    @Test func siElServidorYaNoAdmiteLaSesionSeVuelveALaEntrada() async { let m = await dentro(); s.reglas["grant_type=refresh_token"] = { (400, #"{"error_code":"refresh_token_not_found"}"#) }; reloj.adelanta(7200); await m.cargar(); #expect(m.fase == .fuera && m.secciones == nil && m.cuenta == nil); #expect(caja.leer("sesion") == nil) }
    @Test func un401RenuevaYRepite() async { let m = await dentro(); var veces = 0; s.reglas["GET /rest/v1/ice_profiles"] = { veces += 1; return veces == 1 ? (401, #"{"message":"JWT expired"}"#) : (200, #"[{"user_id":"yo","username":"otra"}]"#) }; await m.cargar(); #expect(m.cuenta?.nombre == "otra"); #expect(m.fase == .dentro) }
    @Test func sinRedYSinHaberEntradoAquiNoSePierdeLaSesion() async { _ = await dentro(); ajustes.poner("dentro", nil); reloj.adelanta(7200); s.sinRed = true; let m = await nuevo(); #expect(m.fase == .sinRed); #expect(caja.leer("sesion") != nil); s.sinRed = false; await m.reintentar(); #expect(m.fase == .dentro) }
    @Test func sinRedSeEntraConLoGuardadoYAlVolverSePoneAlDia() async {
        let disco = DiscoEnMemoria(); var m = await nuevo { #expect($0 == "yo"); return disco }; _ = await m.entrar("ana@correo.com", "clave", recordar: true); await hasta { m.resumen != nil && !m.cargando }; reloj.adelanta(7200); s.sinRed = true
        m = await nuevo { _ in disco }; #expect(m.fase == .dentro); await hasta { m.resumen != nil && !m.cargando }; #expect(m.sinRed); #expect(m.cuenta?.nombre == "Ana Ruiz"); #expect(m.resumen!.comandos.isEmpty && !m.resumen!.terminal); #expect(!(await m.quedaSinSubir()))
        await m.reconectar(); #expect(m.sinRed); s.sinRed = false; await reloj.pasa(10); await hasta { !m.sinRed && m.resumen!.terminal }; #expect(m.fase == .dentro); await m.salir(); #expect(ajustes.leer("dentro") == nil && disco.leer("cuenta") == nil)
    }
    @Test func conDosPasosNoSeEntraHastaPonerElCodigo() async {
        s.dosPasos = true; let m = await nuevo(); ajustes.poner("dentro", "yo"); _ = await m.entrar("ana@correo.com", "clave", recordar: true); #expect(m.fase == .codigo && m.secciones == nil); #expect(ajustes.leer("dentro") == nil)
        s.reglas["/verify"] = { (422, #"{"error_code":"mfa_verification_failed","msg":"Invalid TOTP code entered"}"#) }; #expect(await m.comprobarCodigo("000000").texto.contains("código")); #expect(m.fase == .codigo); s.reglas = [:]; _ = await m.comprobarCodigo("123456"); #expect(m.fase == .dentro)
    }
    @Test func googleVuelveConUnCodigoQueSoloValeAqui() async {
        let m = await nuevo(); var url = ""; _ = await m.entrarConGoogle(recordar: true) { url = $0; return true }; #expect(url.hasPrefix(Servidor.url + "/auth/v1/authorize?provider=google")); #expect(url.contains("code_challenge_method=s256")); #expect(!url.contains(caja.leer("google")!))
        await m.volverDeGoogle("icegloo://login?error=access_denied"); #expect(m.avisoAcceso?.error == true && m.fase == .fuera)
        await m.volverDeGoogle("icegloo://login?error=server_error"); #expect(m.avisoAcceso?.texto.contains("Entra con tu correo") == true)
        await m.volverDeGoogle("icegloo://login?code=abcdefgh1234"); #expect(m.fase == .dentro); #expect(s.cuerpos.contains { $0.contains("code_verifier") && $0.contains("abcdefgh1234") }); #expect(caja.leer("google") == nil)
    }
    @Test func unEnlaceDeLaStoreEsperaYNoTocaElAcceso() async { let m = await nuevo(); await m.recibir("icegloo://app?id=0b4580a5-cb35-4287-ba5a-4c85a69e3a13"); #expect(m.ficha == "0b4580a5-cb35-4287-ba5a-4c85a69e3a13" && m.avisoAcceso == nil); await m.recibir("icegloo://login?code=abcdefgh1234"); #expect(m.avisoAcceso?.error == true && m.fase == .fuera) }
    @Test func avisaDeUnaVersionNuevaHastaQueSeDescarta() async {
        let m = await nuevo(); await m.mirarVersion("3.0.0 beta 2", VersionFalsa()); #expect(m.versionNueva == nil && !m.avisaVersion); await m.mirarVersion("3.0.0 beta 1", VersionFalsa()); #expect(m.versionNueva == "3.0.0 beta 2" && m.avisaVersion)
        m.dejarVersion(); #expect(!m.avisaVersion && m.versionNueva != nil) // en la campana sigue
        for malo in [VersionFalsa(cuerpo: "{}"), VersionFalsa(cuerpo: "no"), VersionFalsa(estado: 403), VersionFalsa(cuerpo: #"{"tag_name":"v9.0.0","assets":[]}"#), VersionFalsa(cuerpo: #"{"tag_name":5,"assets":[{"name":"IceGloo.dmg"},{"name":"IceGloo.ipa"}]}"#)] { await m.mirarVersion("3.0.0 beta 1", malo); #expect(m.versionNueva == "3.0.0 beta 2") }
        await m.mirarVersion("3.0.0 beta 1", VersionFalsa(cuerpo: #"{"tag_name":"v3.0.0-beta.3","assets":[{"name":"IceGloo.dmg"},{"name":"IceGloo.ipa"}]}"#)); #expect(m.avisaVersion)
    }
    @Test func salirBorraTodoAunqueNoHayaRed() async { let m = await dentro(); s.sinRed = true; await m.salir(); #expect(m.fase == .fuera && m.cuenta == nil && m.secciones == nil); #expect(caja.leer("sesion") == nil) }
    @Test func cambiarLaClaveCompruebaAntesLaActual() async {
        let m = await dentro(); #expect(await m.cambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-2").texto.contains("no coinciden")); s.reglas["grant_type=password"] = { (400, "{}") }
        #expect(await m.cambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-1").texto == "La contraseña actual no es correcta."); #expect(!s.pedidos.contains { $0.hasPrefix("PUT") }); s.reglas = [:]; #expect(!(await m.cambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-1")).error); #expect(m.fase == .dentro)
    }
    @Test func unNombreRepetidoSeExplica() async { let m = await dentro(); s.reglas["PATCH /rest/v1/ice_profiles"] = { (409, #"{"code":"23505","message":"duplicate key value"}"#) }; #expect(await m.guardarPerfil("ana_02", "Ana", "").texto == "Ese nombre de usuario ya está en uso.") }
    @Test func seguridadDeLaCuenta() async { let m = await dentro(); await m.cargarSeguridad(); #expect(m.cuenta?.dosPasos == false && m.cuenta?.sesiones?.count == 2 && m.cuenta?.espacio == 1395864371) }
    @Test func siFallaAlPublicarNoQuedanArchivosSueltos() async {
        _ = await dentro(); let c = conexion(); await c.empezar(); s.limpiar(); s.reglas["POST /rest/v1/store_items"] = { (400, "{}") }
        await falla { try await FuenteNube(c).publicar(Ficha(titulo: "T", descripcion: "", categoria: "web", version: ""), icono: Data([1]), anterior: nil, proyecto: "p1", principal: "index.html", archivos: ["a.css": Data([1]), "index.html": Data([2])]) }
        #expect(s.pedidos.filter { $0.hasPrefix("POST /storage/") }.count == 3); #expect(s.pedidos.last == "DELETE /storage/v1/object/store"); #expect(s.cuerpos.last!.contains("/icon\""))
    }
    @Test func laClavePublicaSoloVaASuServidor() { #expect(Servidor.url.hasPrefix("https://") && Servidor.mcp.hasPrefix("https://") && Servidor.clave.hasPrefix("sb_publishable_")) }
}
