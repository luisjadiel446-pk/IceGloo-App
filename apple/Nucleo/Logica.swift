import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

enum Accion { case entrar, registro, otra }
struct Dispositivo: Equatable { var nombre: String; var movil: Bool }
/// anual: precio al mes pagando por año, con el 20 % de descuento ya puesto.
struct Plan { var nombre: String; var para: String; var anual: Int; var incluye: [String]; var destacado = false; func alMes(_ pagoAnual: Bool) -> Int { pagoAnual ? anual : Int((Double(anual) / 0.8).rounded()) } }

/// Los grupos que casan, o nil si no casa. Un grupo sin usar es nil.
func casa(_ patron: String, _ texto: String, _ opciones: NSRegularExpression.Options = []) -> [String?]? {
    guard let r = try? NSRegularExpression(pattern: patron, options: opciones), let m = r.firstMatch(in: texto, range: NSRange(location: 0, length: texto.utf16.count)) else { return nil }
    return (0..<m.numberOfRanges).map { Range(m.range(at: $0), in: texto).map { String(texto[$0]) } }
}

/// Reglas sin pantalla ni conexión, iguales a las de Android y Windows. Cada una tiene su prueba.
enum Logica {
    static let es = Locale(identifier: "es_ES")
    static let claveMinima = 12
    static let espacioGratis = 5 * 1024 * 1024 * 1024

    /// Las cuentas de administración entran con su identificador: admin1 … admin8.
    static func correoDeAcceso(_ texto: String) -> String? {
        let t = texto.limpia
        if casa(#"\A[Aa][Dd][Mm][Ii][Nn][1-8]\z"#, t) != nil { return t.lowercased() + "@admin.icegloo.invalid" }
        return correoValido(t) ? t : nil
    }
    static func correoValido(_ t: String) -> Bool { casa(#"\A[^@\s]+@[^@\s]+\.[^@\s]+\z"#, t) != nil }
    static func usuarioValido(_ t: String) -> Bool { casa(#"\A[a-z0-9_.]{3,20}\z"#, t) != nil }

    /// De 0 (vacía o corta) a 5 (muy fuerte).
    static func fuerzaClave(_ c: String) -> Int {
        if c.count < claveMinima { return c.count >= 6 ? 1 : 0 }
        let tipos = [c.contains(where: \.isLowercase), c.contains(where: \.isUppercase), c.contains(where: \.isNumber), c.contains { !$0.isLetter && !$0.isNumber }].filter { $0 }.count
        let variedad = Set(c).count < 6 ? 0 : tipos
        return min(max(1 + variedad + (c.count >= 16 && variedad > 0 ? 1 : 0), 1), 5)
    }
    static func nombreFuerza(_ n: Int) -> String { ["", "Débil", "Justa", "Buena", "Fuerte", "Muy fuerte"][n] }

    /// El código de icegloo://login?code=…, o nil si el enlace no es ese o viene mal.
    static func codigoDeEnlace(_ enlace: String?) -> String? {
        guard let g = casa(#"\Aicegloo://login/?\?(.*)\z"#, enlace ?? ""), let c = g[1]?.split(separator: "&").first(where: { $0.hasPrefix("code=") })?.dropFirst(5) else { return nil }
        return casa(#"\A[A-Za-z0-9_-]{8,256}\z"#, String(c)) == nil ? nil : String(c)
    }
    private static func idDeEnlace(_ sitio: String, _ enlace: String?) -> String? { casa(#"\Aicegloo://"# + sitio + #"/?\?id=([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})\z"#, enlace ?? "", .caseInsensitive)?[1]?.lowercased() }
    /// La publicación de icegloo://app?id=…, que es lo que abre un enlace compartido de la Store.
    static func fichaDeEnlace(_ enlace: String?) -> String? { idDeEnlace("app", enlace) }
    /// La extensión de icegloo://extension?id=…, que es lo que abre su icono.
    static func extensionDeEnlace(_ enlace: String?) -> String? { idDeEnlace("extension", enlace) }

    /// Traduce los errores de Supabase a algo que se entienda. Sin código es que no hubo respuesta.
    static func mensajeError(_ texto: String?, _ codigo: Int?, _ accion: Accion = .otra) -> String {
        let m = (texto ?? "").lowercased(); func tiene(_ t: String...) -> Bool { t.contains { m.contains($0) } }
        if codigo == 429 || tiene("rate limit", "too many requests") { return "Has hecho varios intentos. Espera un momento y vuelve a probar." }
        if tiene("email not confirmed", "email_not_confirmed") { return "Confirma tu correo desde el enlace que te enviamos y vuelve a entrar." }
        if tiene("weak", "password should be") { return "Esa contraseña es fácil de adivinar. Usa otra de \(claveMinima) caracteres o más." }
        if tiene("same_password", "different from the old") { return "La contraseña nueva tiene que ser distinta de la anterior." }
        if tiene("invalid totp", "mfa_verification_failed") { return "Ese código no es correcto o ha caducado." }
        if accion == .entrar && (codigo == 400 || tiene("invalid")) { return "No se pudo iniciar sesión. Revisa el correo y la contraseña." }
        if codigo == nil { return "No hay conexión con IceGloo. Revisa internet e inténtalo otra vez." }
        return "No se pudo completar. Inténtalo de nuevo en unos minutos."
    }

    /// Convierte el «user agent» de una sesión en algo reconocible.
    static func dispositivo(_ agente: String) -> Dispositivo {
        if let a = casa(#"^IceGloo/(\S+) \((\w+)[^;)]*; ([^)]+)\)"#, agente) { return Dispositivo(nombre: "\(a[3]!) · app \(a[1]!)", movil: a[2] == "Android" || a[2] == "iOS") }
        func primero(_ p: [(String, String)]) -> String? { p.first { agente.contains($0.0) }?.1 }
        guard let s = primero([("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"), ("Mac OS", "Mac"), ("CrOS", "Chromebook"), ("Linux", "Linux")]) else { return Dispositivo(nombre: "Dispositivo desconocido", movil: false) }
        let n = primero([("Edg/", "Edge"), ("EdgA/", "Edge"), ("OPR/", "Opera"), ("SamsungBrowser", "Samsung Internet"), ("Firefox/", "Firefox"), ("FxiOS", "Firefox"), ("Chrome/", "Chrome"), ("CriOS", "Chrome"), ("Safari/", "Safari")])
        return Dispositivo(nombre: n.map { "\(s) · \($0)" } ?? s, movil: ["iPhone", "iPad", "Android"].contains(s))
    }

    static func momento(_ t: String?) -> Date {
        guard let g = casa(#"\A(\d{4}-\d\d-\d\d)[T ](\d\d:\d\d:\d\d)(\.\d+)?(Z|[+-]\d\d:?\d\d|[+-]\d\d)?\z"#, t ?? "") else { return Date(timeIntervalSince1970: 0) }
        var zona = g[4] ?? "Z"; if zona.count == 3 { zona += ":00" } else if zona.count == 5 { zona.insert(":", at: zona.index(zona.startIndex, offsetBy: 3)) }
        guard let d = ISO8601DateFormatter().date(from: "\(g[1]!)T\(g[2]!)\(zona)") else { return Date(timeIntervalSince1970: 0) }
        return d.addingTimeInterval(Double("0" + (g[3] ?? ".0")) ?? 0)
    }
    /// Como lo entiende la base de datos.
    static func fecha(_ d: Date = Date()) -> String { let f = ISO8601DateFormatter(); f.formatOptions = [.withInternetDateTime, .withFractionalSeconds]; return f.string(from: d) }
    private static func formato(_ d: Date, _ como: String, _ zona: TimeZone) -> String { let f = DateFormatter(); f.locale = es; f.timeZone = zona; f.dateFormat = como; return f.string(from: d) }
    static func dia(_ d: Date, _ zona: TimeZone = .current) -> String { formato(d, "d MMM", zona) }

    static func hace(_ m: Date, ahora: Date = Date(), zona: TimeZone = .current) -> String {
        let min = Int(ahora.timeIntervalSince(m) / 60)
        if min < 1 { return "Ahora" }
        if min < 60 { return "Hace \(min) min" }
        if min < 24 * 60 { return "Hace \(min / 60) h" }
        if min < 48 * 60 { return "Ayer" }
        if min < 7 * 24 * 60 { return "Hace \(min / 1440) días" }
        return formato(m, "d MMM yyyy", zona)
    }
    static func hace(_ fecha: String) -> String { hace(momento(fecha)) }
    /// La hora si es de hoy; si no, el día y la hora.
    static func hora(_ fecha: String) -> String { let m = momento(fecha); return formato(m, Calendar.current.isDateInToday(m) ? "HH:mm" : "d MMM, HH:mm", .current) }

    static func numero(_ n: Int) -> String { let f = NumberFormatter(); f.locale = es; f.numberStyle = .decimal; return f.string(from: NSNumber(value: n)) ?? "\(n)" }
    static func contar(_ n: Int, _ uno: String, _ varios: String) -> String { "\(n) \(n == 1 ? uno : varios)" }
    static func decimal(_ v: Double, _ cifras: Int, fijas: Bool = true) -> String { let f = NumberFormatter(); f.locale = es; f.numberStyle = .decimal; f.maximumFractionDigits = cifras; f.minimumFractionDigits = fijas ? cifras : 0; return f.string(from: NSNumber(value: v)) ?? "\(v)" }
    static func tamano(_ bytes: Int) -> String {
        if bytes < 1024 { return "\(bytes) B" }
        var v = Double(bytes) / 1024, u = 0; while v >= 1024 && u < 2 { v /= 1024; u += 1 }
        return decimal(v, v < 10 ? 1 : 0, fijas: false) + " " + ["KB", "MB", "GB"][u]
    }

    /// Cuántos momentos caen en cada uno de los últimos días; el último es hoy.
    static func porDia(_ momentos: [Date], _ dias: Int, hoy: Date = Date(), zona: TimeZone = .current) -> [Int] {
        var c = Calendar(identifier: .gregorian); c.timeZone = zona; let fin = c.startOfDay(for: hoy); var r = Array(repeating: 0, count: dias)
        for m in momentos { let hace = c.dateComponents([.day], from: c.startOfDay(for: m), to: fin).day ?? -1; if (0..<dias).contains(hace) { r[dias - 1 - hace] += 1 } }
        return r
    }

    /// Los caracteres invisibles pueden disfrazar un comando: se muestran.
    static func visible(_ t: String) -> String {
        t.unicodeScalars.map { c -> String in
            if c != "\n", [.control, .format, .lineSeparator, .paragraphSeparator].contains(c.properties.generalCategory) { return "\\u{" + String(c.value, radix: 16) + "}" }
            return String(c)
        }.joined()
    }
    /// Una casilla de CSV. Lo que empieza como una fórmula se neutraliza: una hoja de cálculo la ejecutaría.
    static func casilla(_ t: String?) -> String { let t = t ?? ""; return "\"" + ((t.unicodeScalars.first.map { "=+-@\t\r".unicodeScalars.contains($0) } ?? false) ? "'" + t : t).replacingOccurrences(of: "\"", with: "\"\"") + "\"" }
    static func registroCsv(_ filas: [Apunte]) -> String { "\u{FEFF}fecha,administrador,accion,detalle\r\n" + filas.map { [$0.createdAt, "admin\($0.slot)", $0.action, $0.target].map(casilla).joined(separator: ",") + "\r\n" }.joined() }

    static func esDescarga(_ c: String) -> Bool { c == "apk" || c == "windows" }
    static func tipo(_ c: String) -> String { ["juego": "Juego", "apk": "APK", "windows": "Windows"][c] ?? "Página" }
    static func notaMedia(_ p: Publicacion) -> String { p.votes == 0 ? "Sin votos" : "★ \(decimal(p.rating, 1)) (\(numero(p.votes)))" }

    static let planes = [
        Plan(nombre: "Creador", para: "Solo", anual: 0, incluye: ["1 espacio personal", "Studio y Store", "IA básica (Gemini)", "5 GB de almacenamiento", "Soporte de la comunidad"]),
        Plan(nombre: "Equipo", para: "Agencia", anual: 39, incluye: ["Hasta 10 miembros", "Studio colaborativo", "Chat IA con MCP avanzado", "50 GB en la nube", "Soporte prioritario 24/7"], destacado: true),
        Plan(nombre: "Dev", para: "IA Power User", anual: 89, incluye: ["Miembros ilimitados", "Servidores MCP dedicados", "API y SDK de IceGloo", "200 GB + CDN", "Soporte dedicado"]),
    ]
}

/// Mira en GitHub si hay una versión publicada más nueva que esta. No envía nada de la cuenta.
enum Actualizacion {
    #if os(macOS)
    static let archivo = "IceGloo.dmg"
    #else
    static let archivo = "IceGloo.ipa"
    #endif
    static let pagina = Servidor.web + "descargar.html"
    private struct Lanzamiento: Decodable { struct Pieza: Decodable { var name: String }; var tagName: String; var assets: [Pieza] }
    /// La última versión publicada, como «3.0.0 beta 8». nil si no se pudo saber o si no trae esta app.
    static func leer(_ tubo: Tubo = TuboReal(segundos: 15)) async -> String? {
        var p = URLRequest(url: URL(string: "https://api.github.com/repos/luisjadiel446-pk/IceGloo-App/releases/latest")!); p.setValue("IceGloo", forHTTPHeaderField: "User-Agent")
        guard let (d, r) = try? await tubo.enviar(p), r.statusCode == 200, let l = try? Formato.leer(Lanzamiento.self, d), l.assets.contains(where: { $0.name == archivo }), let v = partes(l.tagName) else { return nil }
        return v[0..<3].map(String.init).joined(separator: ".") + (v[3] == .max ? "" : " beta \(v[3])")
    }
    /// «v3.0.0-beta.8» y «3.0.0 beta 8» son la misma. Una versión sin «beta» es posterior a todas sus betas.
    private static func partes(_ v: String?) -> [Int]? { casa(#"\Av?([0-9]{1,4})\.([0-9]{1,4})\.([0-9]{1,4})(?:[ -]beta[ .]([0-9]{1,4}))?\z"#, v ?? "").map { g in g[1...].map { $0.flatMap(Int.init) ?? .max } } }
    static func esNueva(_ publicada: String?, _ actual: String) -> Bool { guard let p = partes(publicada), let q = partes(actual) else { return false }; return q.lexicographicallyPrecedes(p) }
}

/// Enlaces que abren una IA con el conector de IceGloo ya escrito.
enum Enlaces {
    static let claude = "https://claude.ai/customize/connectors?modal=add-custom-connector&connectorName=IceGloo&connectorUrl=" + Servidor.conector.enUrl
    static let cursor = "cursor://anysphere.cursor-deeplink/mcp/install?name=icegloo&config=" + Data((["url": .texto(Servidor.conector)] as Json).escrito.utf8).base64EncodedString().enUrl
    static let vsCode = "vscode:mcp/install?" + (["name": "icegloo", "type": "http", "url": .texto(Servidor.conector)] as Json).escrito.enUrl
}
