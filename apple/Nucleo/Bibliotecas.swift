import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Bibliotecas y letras que las páginas cargan de internet. Con conexión las pide la propia página y aquí se guarda una copia; sin conexión se sirven desde la copia.
@MainActor final class Bibliotecas {
    private struct Ficha: Codable { var url: String; var tipo: String; var hasta: Date }
    static let esquema = "icegloo-visor"
    static let sitios: Set<String> = ["cdn.jsdelivr.net", "fastly.jsdelivr.net", "unpkg.com", "cdnjs.cloudflare.com", "esm.sh", "cdn.skypack.dev", "cdn.tailwindcss.com", "code.jquery.com", "ajax.googleapis.com", "fonts.googleapis.com", "fonts.gstatic.com", "stackpath.bootstrapcdn.com", "maxcdn.bootstrapcdn.com", "use.fontawesome.com"]
    private let carpeta: URL, tubo: Tubo, maximo: Int, agente: String
    /// agente: el del visor. Google Fonts da un formato u otro según quién lo pida.
    init(_ carpeta: URL, tubo: Tubo = TuboReal(segundos: 30), agente: String = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15", maximo: Int = 200 * 1024 * 1024) { self.carpeta = carpeta; self.tubo = tubo; self.agente = agente; self.maximo = maximo }

    static func esBiblioteca(_ url: String) -> Bool { guard let u = URL(string: url), u.scheme == "https", let h = u.host else { return false }; return sitios.contains(h) && u.port == nil && u.user == nil }
    private static let direccion = try! NSRegularExpression(pattern: #"https://(?:"# + sitios.sorted().map(NSRegularExpression.escapedPattern).joined(separator: "|") + #")/[^\s"'`<>()\\]+"#)
    private static let relativa = try! NSRegularExpression(pattern: #"(?:url\(\s*["']?|(?:from|import)\s*\(?\s*["'])([^"')\s]+)"#)
    private static func trozos(_ r: NSRegularExpression, _ t: String, _ grupo: Int) -> [String] { r.matches(in: t, range: NSRange(location: 0, length: t.utf16.count)).compactMap { Range($0.range(at: grupo), in: t).map { String(t[$0]) } } }
    /// Las direcciones de bibliotecas que salen en un texto.
    static func enlaces(_ texto: String) -> Set<String> { Set(trozos(direccion, texto, 0).map { $0.replacingOccurrences(of: "&amp;", with: "&") }.filter(esBiblioteca)) }
    /// Cambia esas direcciones por las de la copia, que sirve la propia app.
    static func desviar(_ texto: String) -> String { sitios.reduce(texto) { $0.contains("https://\($1)/") ? $0.replacingOccurrences(of: "https://\($1)/", with: "\(esquema)://\($1)/") : $0 } }

    private func ruta(_ url: String) -> URL {
        // FNV-1a de 128 bits, en dos mitades: solo da nombre al archivo y dentro se comprueba la dirección.
        func mitad(_ semilla: UInt64) -> String { let h = url.utf8.reduce(semilla) { ($0 ^ UInt64($1)) &* 0x100000001b3 }; return String(h, radix: 16) }
        return carpeta.appendingPathComponent(mitad(0xcbf29ce484222325) + "-" + mitad(0x84222325cbf29ce4))
    }
    private func ficha(_ url: String) -> Ficha? { (try? Data(contentsOf: ruta(url).appendingPathExtension("json"))).flatMap { try? JSONDecoder().decode(Ficha.self, from: $0) }.flatMap { $0.url == url ? $0 : nil } }
    /// La copia, con sus propias direcciones también desviadas.
    func leer(_ url: String) -> (tipo: String, datos: Data)? {
        guard let f = ficha(url), let d = try? Data(contentsOf: ruta(url)) else { return nil }
        try? FileManager.default.setAttributes([.modificationDate: Date()], ofItemAtPath: ruta(url).path)
        if Self.esTexto(f.tipo), let t = String(data: d, encoding: .utf8) { return (f.tipo, Data(Self.desviar(t).utf8)) }
        return (f.tipo, d)
    }
    private static func esTexto(_ tipo: String) -> Bool { tipo.contains("css") || tipo.contains("javascript") }

    /// Deja copia de lo que usan esos archivos y de lo que eso carga a su vez.
    func guardar(_ archivos: [String: String], permitido: (String) -> Bool = { _ in true }) async {
        var faltan = archivos.values.filter { !$0.hasPrefix("data:") }.reduce(into: Set<String>()) { $0.formUnion(Self.enlaces($1)) }, vistos = Set<String>()
        for _ in 0..<4 {
            var luego = Set<String>()
            for url in faltan.subtracting(vistos).filter({ permitido(URL(string: $0)?.host ?? "") }).sorted() where vistos.count < 150 {
                vistos.insert(url); guard let (tipo, datos) = await traer(url), Self.esTexto(tipo), let t = String(data: datos, encoding: .utf8) else { continue }
                luego.formUnion(Self.enlaces(t))
                for r in Self.trozos(Self.relativa, t, 1) where r.hasPrefix("/") || r.hasPrefix(".") || tipo.contains("css") && !r.contains(":") { if let u = URL(string: r, relativeTo: URL(string: url))?.absoluteString, Self.esBiblioteca(u) { luego.insert(u) } }
            }
            faltan = luego
        }
    }
    private func traer(_ url: String) async -> (String, Data)? {
        if let f = ficha(url), f.hasta > Date(), let d = try? Data(contentsOf: ruta(url)) { return (f.tipo, d) }
        var p = URLRequest(url: URL(string: url)!); p.setValue(agente, forHTTPHeaderField: "User-Agent")
        guard let (d, r) = try? await tubo.enviar(p), r.statusCode == 200 else { return nil }
        let tipo = r.value(forHTTPHeaderField: "Content-Type") ?? "application/octet-stream", control = (r.value(forHTTPHeaderField: "Cache-Control") ?? "").lowercased()
        if control.contains("no-store") { return (tipo, d) }
        do {
            try FileManager.default.createDirectory(at: carpeta, withIntermediateDirectories: true); try d.write(to: ruta(url), options: .atomic)
            let dura = casa(#"max-age=(\d+)"#, control)?[1].flatMap(Double.init) ?? 0
            try JSONEncoder().encode(Ficha(url: url, tipo: tipo, hasta: Date().addingTimeInterval(dura))).write(to: ruta(url).appendingPathExtension("json"), options: .atomic)
            recortar()
        } catch { /* Sin copia solo se pierde el uso sin conexión. */ }
        return (tipo, d)
    }
    /// Lo que hace más que no se usa deja sitio.
    private func recortar() {
        let claves: Set<URLResourceKey> = [.contentModificationDateKey, .fileSizeKey]
        guard let todos = try? FileManager.default.contentsOfDirectory(at: carpeta, includingPropertiesForKeys: Array(claves)) else { return }
        var suma = 0
        for (u, v) in todos.filter({ $0.pathExtension != "json" }).compactMap({ u in (try? u.resourceValues(forKeys: claves)).map { (u, $0) } }).sorted(by: { ($0.1.contentModificationDate ?? .distantPast) > ($1.1.contentModificationDate ?? .distantPast) }) {
            suma += v.fileSize ?? 0; if suma > maximo { try? FileManager.default.removeItem(at: u); try? FileManager.default.removeItem(at: u.appendingPathExtension("json")) }
        }
    }
    func vaciar() { try? FileManager.default.removeItem(at: carpeta) }
}
