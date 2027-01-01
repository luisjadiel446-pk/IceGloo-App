import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
#if canImport(Nucleo)
@testable import Nucleo
#endif

/// Contesta como Supabase, sin red. Para las pruebas y las capturas.
final class ServidorFalso: Tubo, @unchecked Sendable {
    private let llave = NSLock()
    private(set) var pedidos: [String] = [], cuerpos: [String] = [], entradas = 0
    /// Respuestas que mandan sobre las normales: método y trozo de la dirección.
    var reglas: [String: () -> (Int, String)] = [:]
    var sinRed = false, dosPasos = false, admin = false
    func limpiar() { llave.withLock { pedidos = []; cuerpos = [] } }

    private func hace(_ s: Double) -> String { Logica.fecha(Date().addingTimeInterval(-s)) }
    private var usuario: String { #"{"id":"yo","email":"ana@correo.com","identities":[{"provider":"email"},{"provider":"google"}],"factors":["# + (dosPasos ? #"{"id":"f1","status":"verified","factor_type":"totp"}"# : "") + "]}" }
    func sesion(_ nivel: String = "aal1") -> String {
        let d = Data(#"{"aal":"\#(nivel)"}"#.utf8).base64EncodedString().replacingOccurrences(of: "=", with: ""); entradas += 1
        return #"{"access_token":"x.\#(d).\#(entradas)","refresh_token":"r\#(entradas)","expires_in":3600,"user":\#(usuario)}"#
    }
    private func contestar(_ metodo: String, _ ruta: String) -> (Int, String) {
        func hay(_ t: String) -> Bool { ruta.contains(t) }
        if hay("/token?") { return (200, sesion()) }
        if ruta.hasSuffix("/verify") { return (200, sesion("aal2")) }
        if ruta.hasSuffix("/challenge") { return (200, #"{"id":"reto"}"#) }
        if ruta.hasSuffix("/factors") { return (200, #"{"id":"f1","totp":{"secret":"JBSWY3DPEHPK3PXP","uri":"otpauth://totp/IceGloo:ana@correo.com?secret=JBSWY3DPEHPK3PXP&issuer=IceGloo"}}"#) }
        if hay("/auth/v1/user") { return (200, usuario) }
        if hay("/rpc/my_sessions") { return (200, #"[{"id":"s1","device":"IceGloo/3.0.0 (macOS 15; MacBook Air)","seen_at":"\#(hace(20))","is_current":true},{"id":"s2","device":"IceGloo/3.0.0 (iOS 18; iPhone)","seen_at":"\#(hace(9000))","is_current":false}]"#) }
        if hay("/rpc/my_storage") { return (200, "1395864371") }
        if hay("/rpc/username_available") { return (200, "true") }
        if metodo != "GET" { return (204, "") }
        if hay("/ice_profiles") { return (200, #"[{"user_id":"yo","username":"ana_01","avatar":null,"display_name":"Ana Ruiz","bio":"Hago juegos pequeños."}]"#) }
        if hay("/ice_admins") { return (200, admin ? #"[{"slot":1}]"# : "[]") }
        if hay("/ice_file_versions") { return (200, "[" + [0, 0, 1, 2, 2, 2, 4, 5, 5, 7, 8, 8, 8, 8, 10, 12, 12].map { #"{"created_at":"\#(hace($0 * 86400))"}"# }.joined(separator: ",") + "]") }
        if hay("/store_items") { return (200, #"[{"id":"a"},{"id":"c"},{"id":"d"}]"#) }
        if hay("/mcp_tokens") { return (200, #"[{"client_name":"Claude"}]"#) }
        if hay("/team_agents") { return (200, #"[{"model":"gemini-3-flash"}]"#) }
        if hay("/terminal_sessions") { return (200, #"[{"seen_at":"\#(hace(2))"}]"#) }
        if hay("/terminal_commands") { return (200, #"[{"id":1,"author_name":"Claude","command":"npm test","created_at":"\#(hace(5))"}]"#) }
        if hay("/ice_group_members") { return (200, #"[{"group_id":"g2"}]"#) }
        return (200, "[]")
    }
    func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) {
        try llave.withLock {
            let u = p.url!, entero = u.absoluteString, ruta = String(entero[entero.range(of: u.host!)!.upperBound...]), metodo = p.httpMethod ?? "GET", linea = metodo + " " + ruta
            pedidos.append(linea); cuerpos.append(String(decoding: p.httpBody ?? Data(), as: UTF8.self))
            if sinRed { throw Desconectado(texto: "Unable to resolve host") }
            let (codigo, texto) = reglas.first { linea.contains($0.key) }?.value() ?? contestar(metodo, ruta)
            return (Data(texto.utf8), HTTPURLResponse(url: u, statusCode: codigo, httpVersion: nil, headerFields: nil)!)
        }
    }
}
