import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif
#if canImport(CryptoKit)
import CryptoKit
#endif

/// Dirección y clave pública del servidor, las mismas que usan Android y Windows. Los permisos los aplica la base de datos.
enum Servidor {
    static let url = "https://uwqmmnlxapcxejtnnhzs.supabase.co"
    static let clave = "sb_publishable_4kSjmVRyLvesfJo_gkLVtQ_Dy0dbG72"
    /// Página que devuelve de Google, abre los enlaces de los correos y enseña las fichas compartidas.
    static let web = "https://luisjadiel446-pk.github.io/icegGoo/"
    static let mcp = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/mcp"
    /// La dirección que se pega en Claude, ChatGPT y las demás para usar IceGloo desde ellas.
    static let conector = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/icegloo"
}

struct Identidad: Codable, Equatable, Sendable { var provider: String }
struct Factor: Codable, Equatable, Sendable { var id: String; var status: String; var activo: Bool { status == "verified" } }
struct Usuario: Codable, Equatable, Sendable { var id: String; var email: String?; var newEmail: String?; @Quiza var identities: [Identidad]; @Quiza var factors: [Factor] }
struct Sesion: Codable, Equatable, Sendable {
    var accessToken: String; var refreshToken: String; var expiresIn: Int; @Quiza var caduca = 0; var user: Usuario
    /// Hasta dónde se ha demostrado la identidad: aal2 si ya se puso el código de dos pasos.
    var nivel: String? {
        let partes = accessToken.split(separator: "."); guard partes.count > 1 else { return nil }
        var t = partes[1].replacingOccurrences(of: "-", with: "+").replacingOccurrences(of: "_", with: "/"); while t.count % 4 != 0 { t += "=" }
        return Data(base64Encoded: t).flatMap { Json.leer(String(decoding: $0, as: UTF8.self)) }?["aal"]?.texto
    }
}
enum EstadoSesion { case cargando, fuera, dentro, sinRed }

/// Por donde salen las peticiones. En las pruebas se cambia por un servidor falso.
protocol Tubo: Sendable { func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) }
struct TuboReal: Tubo {
    private let sesion: URLSession
    init(segundos: Double = 20) { let c = URLSessionConfiguration.ephemeral; c.timeoutIntervalForRequest = segundos; c.timeoutIntervalForResource = 120; c.urlCache = nil; c.httpCookieStorage = nil; sesion = URLSession(configuration: c) }
    func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) {
        do { let (d, r) = try await sesion.data(for: p); guard let h = r as? HTTPURLResponse else { throw Desconectado() }; return (d, h) }
        catch let e as URLError { if e.code == .cancelled { throw CancellationError() }; throw Desconectado(texto: e.localizedDescription) }
    }
}

/// Habla con Supabase por HTTP y cuida la sesión: la guarda, la renueva y la olvida.
@MainActor final class Conexion {
    private let guardado: Recuerdo, agente: String, tubo: Tubo, ahora: () -> Date
    private var renovando: Task<Void, Error>?
    private(set) var sesion: Sesion?
    private(set) var estado = EstadoSesion.cargando
    var alCambiar: () -> Void = {}
    /// Sin marcar, la sesión dura hasta cerrar la app.
    var recordar = true

    /// guardado tiene que ser privado: contiene la sesión.
    init(guardado: Recuerdo, agente: String, tubo: Tubo = TuboReal(), ahora: @escaping () -> Date = Date.init) { self.guardado = guardado; self.agente = agente; self.tubo = tubo; self.ahora = ahora }

    // ---- Peticiones ----
    private func enviar(_ metodo: String, _ url: String, _ cuerpo: Data?, _ tipo: String, _ token: String?, _ cabeceras: [String: String]) async throws -> Data {
        guard let u = URL(string: url) else { throw Explicado("Esa dirección no es válida.") }
        var p = URLRequest(url: u); p.httpMethod = metodo; p.httpBody = cuerpo; p.setValue(agente, forHTTPHeaderField: "User-Agent")
        if cuerpo != nil { p.setValue(tipo, forHTTPHeaderField: "Content-Type") }
        // El servidor de conectores es otro proyecto: esta clave no es suya.
        if url.hasPrefix(Servidor.url + "/") { p.setValue(Servidor.clave, forHTTPHeaderField: "apikey") }
        p.setValue("Bearer " + (token ?? Servidor.clave), forHTTPHeaderField: "Authorization")
        for (k, v) in cabeceras { p.setValue(v, forHTTPHeaderField: k) }
        let (datos, r) = try await tubo.enviar(p)
        if (200..<300).contains(r.statusCode) { return datos }
        throw ErrorServidor(texto: Self.motivo(datos), codigo: r.statusCode)
    }
    private static func motivo(_ d: Data) -> String {
        guard case .objeto(let o)? = Json.leer(String(decoding: d, as: UTF8.self)) else { return "El servidor respondió con un error." }
        return ["error_code", "code", "error", "error_description", "msg", "message"].compactMap { k in o[k].flatMap { $0.texto ?? ($0 == .nulo ? nil : $0.escrito) } }.joined(separator: " ")
    }
    /// Petición con la sesión actual. Si el servidor dice que ha caducado, la renueva y repite una vez.
    @discardableResult func pedir(_ metodo: String, _ ruta: String, datos: Data?, tipo: String = "application/json", _ cabeceras: [String: String] = [:]) async throws -> Data {
        let url = ruta.hasPrefix("https://") ? ruta : Servidor.url + ruta
        let token = try await self.token()
        do { return try await enviar(metodo, url, datos, tipo, token, cabeceras) }
        catch let e as ErrorServidor where e.codigo == 401 && sesion != nil {
            if sesion?.accessToken == token { try await renovar(token) }
            return try await enviar(metodo, url, datos, tipo, try await self.token(), cabeceras)
        }
    }
    @discardableResult func pedir(_ metodo: String, _ ruta: String, _ cuerpo: Json? = nil, _ cabeceras: [String: String] = [:]) async throws -> Data { try await pedir(metodo, ruta, datos: cuerpo.map { Data($0.escrito.utf8) }, cabeceras) }
    func bajar(_ enlace: String) async throws -> Data {
        guard let u = URL(string: enlace), u.scheme == "https" else { throw Explicado("No se pudo descargar el archivo.") }
        let (d, r) = try await tubo.enviar(URLRequest(url: u)); guard r.statusCode == 200 else { throw Explicado("No se pudo descargar el archivo.") }; return d
    }

    // ---- Tablas y archivos ----
    private static let callado = ["Prefer": "return=minimal"], completo = ["Prefer": "return=representation"]
    func filas<T: Decodable>(_ tabla: String, _ consulta: String, _ t: T.Type = T.self) async throws -> [T] { try Formato.leer([T].self, await pedir("GET", "/rest/v1/\(tabla)?\(consulta)")) }
    func insertar(_ tabla: String, _ fila: Json) async throws { try await pedir("POST", "/rest/v1/\(tabla)", fila, Self.callado) }
    func insertar<T: Decodable>(_ tabla: String, _ fila: Json, _ campos: String, _ t: T.Type = T.self) async throws -> T { guard let r = try Formato.leer([T].self, await pedir("POST", "/rest/v1/\(tabla)?select=\(campos)", fila, Self.completo)).first else { throw ErrorServidor(texto: "", codigo: 500) }; return r }
    func unir(_ tabla: String, _ fila: Json) async throws { try await pedir("POST", "/rest/v1/\(tabla)", fila, ["Prefer": "resolution=merge-duplicates,return=minimal"]) }
    func cambiar(_ tabla: String, _ filtro: String, _ fila: Json) async throws { try await pedir("PATCH", "/rest/v1/\(tabla)?\(filtro)", fila, Self.callado) }
    /// Cuántas filas ha cambiado.
    func contarCambio(_ tabla: String, _ filtro: String, _ fila: Json, _ campo: String) async throws -> Int { try Formato.leer([Json].self, await pedir("PATCH", "/rest/v1/\(tabla)?\(filtro)&select=\(campo)", fila, Self.completo)).count }
    func borrar(_ tabla: String, _ filtro: String) async throws { try await pedir("DELETE", "/rest/v1/\(tabla)?\(filtro)", nil, Self.callado) }
    func rpc(_ nombre: String, _ datos: Json) async throws { try await pedir("POST", "/rest/v1/rpc/\(nombre)", datos) }
    func rpc<T: Decodable>(_ nombre: String, _ datos: Json, _ t: T.Type) async throws -> T { try Formato.leer(T.self, await pedir("POST", "/rest/v1/rpc/\(nombre)", datos)) }
    func subir(_ cubo: String, _ ruta: String, _ datos: Data, _ tipo: String) async throws { try await pedir("POST", "/storage/v1/object/\(cubo)/\(ruta)", datos: datos, tipo: tipo, ["Cache-Control": "max-age=3600", "x-upsert": "false"]) }
    func borrarArchivos(_ cubo: String, _ rutas: [String]) async throws { try await pedir("DELETE", "/storage/v1/object/\(cubo)", ["prefixes": .lista(rutas.map(Json.texto))]) }
    static func enlacePublico(_ cubo: String, _ ruta: String) -> String { "\(Servidor.url)/storage/v1/object/public/\(cubo)/" + ruta.split(separator: "/", omittingEmptySubsequences: false).map { String($0).enUrl }.joined(separator: "/") }

    // ---- Sesión ----
    private func apuntar() { guardado.poner("sesion", recordar ? sesion.map { Formato.escribir($0) } : nil) }
    private func poner(_ s: Sesion?, _ e: EstadoSesion) { sesion = s; estado = e; apuntar(); alCambiar() }
    private func nueva(_ d: Data) throws -> Sesion { var s = try Formato.leer(Sesion.self, d); s.caduca = Int(ahora().timeIntervalSince1970) + s.expiresIn; return s }
    private func entrada(_ ruta: String, _ cuerpo: Json) async throws -> Data { try await enviar("POST", Servidor.url + "/auth/v1/" + ruta, Data(cuerpo.escrito.utf8), "application/json", nil, [:]) }

    /// Recupera la sesión guardada al abrir la app.
    func empezar() async {
        guard let s = guardado.leer("sesion").flatMap({ try? Formato.leer(Sesion.self, $0) }) else { poner(nil, .fuera); return }
        sesion = s
        if s.caduca - 60 > Int(ahora().timeIntervalSince1970) { estado = .dentro; alCambiar() } else { await reintentar() }
    }
    func reintentar() async {
        guard let s = sesion else { poner(nil, .fuera); return }
        do { try await renovar(s.accessToken) } catch { if sesion != nil { estado = .sinRed; alCambiar() } }
    }
    private func token() async throws -> String? {
        guard let s = sesion else { return nil }
        if s.caduca - 60 < Int(ahora().timeIntervalSince1970) { try await renovar(s.accessToken) }
        return sesion?.accessToken
    }
    /// Renueva una sola vez aunque lo pidan varias peticiones a la vez: el permiso de renovación solo sirve una vez.
    private func renovar(_ viejo: String?) async throws {
        if let r = renovando { return try await r.value }
        guard let s = sesion, s.accessToken == viejo else { return }
        let r = Task {
            defer { renovando = nil }
            let d: Data
            do { d = try await entrada("token?grant_type=refresh_token", ["refresh_token": .texto(s.refreshToken)]) }
            catch let e as ErrorServidor where (400..<500).contains(e.codigo) && e.codigo != 429 { if sesion?.accessToken == viejo { poner(nil, .fuera) }; throw e }
            // Si mientras tanto se ha cerrado la sesión, no se vuelve a abrir.
            if sesion?.accessToken == viejo { poner(try nueva(d), .dentro) }
        }
        renovando = r; try await r.value
    }
    func renovar() async throws { try await renovar(sesion?.accessToken) }

    func entrar(_ correo: String, _ clave: String) async throws { poner(try nueva(await entrada("token?grant_type=password", ["email": .texto(correo), "password": .texto(clave)])), .dentro) }
    /// Comprueba una clave sin tocar la sesión abierta.
    func comprobarClave(_ correo: String, _ clave: String) async throws {
        let otra = try nueva(await entrada("token?grant_type=password", ["email": .texto(correo), "password": .texto(clave)]))
        _ = try? await enviar("POST", Servidor.url + "/auth/v1/logout?scope=local", nil, "", otra.accessToken, [:])
    }
    private nonisolated static func base64Url(_ d: Data) -> String { d.base64EncodedString().replacingOccurrences(of: "=", with: "").replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_") }
    nonisolated static func reto(_ secreto: String) -> String {
        #if canImport(CryptoKit)
        return base64Url(Data(SHA256.hash(data: Data(secreto.utf8))))
        #else
        return "solo-en-apple" // Linux solo ejecuta pruebas.
        #endif
    }
    /// Página donde se elige la cuenta de Google. Solo esta app puede usar el código que devuelve.
    func empezarGoogle() -> String {
        var g = SystemRandomNumberGenerator(); let secreto = Self.base64Url(Data((0..<48).map { _ in UInt8.random(in: 0...255, using: &g) }))
        guardado.poner("google", secreto)
        return "\(Servidor.url)/auth/v1/authorize?provider=google&redirect_to=\(Servidor.web.enUrl)&code_challenge=\(Self.reto(secreto))&code_challenge_method=s256&prompt=select_account"
    }
    func terminarGoogle(_ codigo: String) async throws {
        guard let secreto = guardado.leer("google") else { throw Explicado("Ese acceso no se pidió desde aquí.") }
        guardado.poner("google", nil)
        poner(try nueva(await entrada("token?grant_type=pkce", ["auth_code": .texto(codigo), "code_verifier": .texto(secreto)])), .dentro)
    }
    // Los correos se abren en cualquier dispositivo: su enlace vuelve a esa página y no depende de esta app.
    private static let vuelta = "?redirect_to=" + Servidor.web.enUrl
    func registrar(_ correo: String, _ clave: String, _ usuario: String) async throws { _ = try await entrada("signup" + Self.vuelta, ["email": .texto(correo), "password": .texto(clave), "data": ["username": .texto(usuario)]]) }
    func recuperar(_ correo: String) async throws { _ = try await entrada("recover" + Self.vuelta, ["email": .texto(correo)]) }
    func salir() async throws {
        if sesion == nil { return }
        // Un 401 o un 404 significan que esa sesión ya no existía.
        do { try await pedir("POST", "/auth/v1/logout?scope=local") } catch is ErrorServidor {}
        olvidar()
    }
    func olvidar() { poner(nil, .fuera) }
    func salirDeOtras() async throws { try await pedir("POST", "/auth/v1/logout?scope=others") }
    @discardableResult func leerUsuario() async throws -> Usuario { ponerUsuario(try Formato.leer(Usuario.self, await pedir("GET", "/auth/v1/user"))) }
    func cambiarUsuario(_ cambio: Json) async throws { _ = ponerUsuario(try Formato.leer(Usuario.self, await pedir("PUT", "/auth/v1/user" + Self.vuelta, cambio))) }
    private func ponerUsuario(_ u: Usuario) -> Usuario { if sesion?.user.id == u.id { sesion?.user = u; apuntar() }; return u }

    // ---- Dos pasos ----
    var faltaCodigo: Bool { guard let s = sesion else { return false }; return s.user.factors.contains(where: \.activo) && s.nivel != "aal2" }
    private struct Alta: Decodable { struct Totp: Decodable { var secret: String; var uri: String }; var id: String; var totp: Totp }
    private struct SoloId: Decodable { var id: String }
    func empezarDosPasos() async throws -> AltaDosPasos {
        // Un intento a medias impediría crear otro con el mismo nombre.
        for f in try await leerUsuario().factors where !f.activo { try await quitarFactor(f.id) }
        let a = try Formato.leer(Alta.self, await pedir("POST", "/auth/v1/factors", ["factor_type": "totp", "friendly_name": "IceGloo", "issuer": "IceGloo"]))
        return AltaDosPasos(factor: a.id, secreto: a.totp.secret, enlace: a.totp.uri)
    }
    func comprobarCodigo(_ factor: String, _ codigo: String) async throws {
        let reto = try Formato.leer(SoloId.self, await pedir("POST", "/auth/v1/factors/\(factor)/challenge", [:]))
        poner(try nueva(await pedir("POST", "/auth/v1/factors/\(factor)/verify", ["challenge_id": .texto(reto.id), "code": .texto(codigo)])), .dentro)
    }
    func quitarFactor(_ factor: String) async throws { try await pedir("DELETE", "/auth/v1/factors/\(factor)") }
}
