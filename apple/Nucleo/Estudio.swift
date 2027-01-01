import Foundation

/// Un proyecto con sus archivos, tal como se edita.
struct Contenido: Equatable, Sendable { var nombre: String; var principal: String?; var archivos: [String: String] }
/// Una línea del explorador. La ruta acaba en «/» si es una carpeta.
struct Rama: Equatable, Identifiable { var ruta: String; var nombre: String; var nivel: Int; var carpeta: Bool; var id: String { ruta } }
enum Tinta { case comentario, texto, palabra, numero, etiqueta, atributo }
/// Posiciones en UTF-16, que es como cuentan los editores de texto de Apple.
struct Tramo: Equatable { var desde: Int; var hasta: Int; var tinta: Tinta }

/// Reglas del Studio: nombres, árbol, colores del código y unión de cambios.
enum Estudio {
    static func nombreArchivoValido(_ n: String) -> Bool {
        casa(#"\A[A-Za-z0-9_. /-]{1,80}\z"#, n) != nil && n.split(separator: "/", omittingEmptySubsequences: false).allSatisfy { !String($0).vacia && $0 != "." && $0 != ".." } && !["__proto__", "constructor", "prototype"].contains(n)
    }
    static func terminacion(_ n: String) -> String { n.lastIndex(of: ".").map { n[n.index(after: $0)...].lowercased() } ?? "" }
    static func esTexto(_ n: String) -> Bool { ["html", "htm", "css", "js", "mjs", "ts", "json", "md", "txt", "py", "svg", "xml", "csv"].contains(terminacion(n)) }
    static func archivoPrincipal(_ c: Contenido) -> String? { if let p = c.principal, c.archivos[p] != nil { return p }; return c.archivos["index.html"] != nil ? "index.html" : c.archivos.keys.min() }

    /// Une lo que llega del servidor sin tocar lo que aquí aún no se ha guardado. La base es lo último que se sabía guardado.
    static func unir(_ mio: Contenido, _ base: Contenido, _ remoto: Contenido) -> Contenido {
        var archivos = mio.archivos
        for n in Set(base.archivos.keys).union(remoto.archivos.keys) where mio.archivos[n] == base.archivos[n] { archivos[n] = remoto.archivos[n] }
        return Contenido(nombre: mio.nombre == base.nombre ? remoto.nombre : mio.nombre, principal: mio.principal == base.principal ? remoto.principal : mio.principal, archivos: archivos)
    }

    static func arbol(_ nombres: some Sequence<String>, _ cerradas: Set<String>, dentro: String = "", nivel: Int = 0) -> [Rama] {
        var carpetas: [String: [String]] = [:], sueltos: [String] = [], salida: [Rama] = []
        for n in nombres { let resto = n.dropFirst(dentro.count); if let i = resto.firstIndex(of: "/") { carpetas[String(resto[..<i]), default: []].append(n) } else { sueltos.append(n) } }
        for (carpeta, suyos) in carpetas.sorted(by: { $0.key < $1.key }) {
            let ruta = dentro + carpeta + "/"; salida.append(Rama(ruta: ruta, nombre: carpeta, nivel: nivel, carpeta: true))
            if !cerradas.contains(ruta) { salida += arbol(suyos, cerradas, dentro: ruta, nivel: nivel + 1) }
        }
        return salida + sueltos.sorted().map { Rama(ruta: $0, nombre: String($0.dropFirst(dentro.count)), nivel: nivel, carpeta: false) }
    }

    private static let palabras = "async|await|break|case|catch|class|const|continue|default|delete|do|else|export|extends|false|finally|for|from|function|if|import|in|instanceof|let|new|null|of|return|static|super|switch|this|throw|true|try|typeof|undefined|var|void|while|yield|interface|type|enum|implements|as"
    private static let palabrasPy = "and|as|assert|async|await|break|class|continue|def|del|elif|else|except|False|finally|for|from|global|if|import|in|is|lambda|None|nonlocal|not|or|pass|raise|return|True|try|while|with|yield"
    private static let comillas = #""(?>(?:\\.|[^"\\\n])*)"?|'(?>(?:\\.|[^'\\\n])*)'?"#
    private static let cifra = #"\b[0-9][\w.]*"#
    private struct Regla: @unchecked Sendable { var busca: NSRegularExpression; var tintas: [Tinta]; init(_ p: String, _ t: [Tinta]) { busca = try! NSRegularExpression(pattern: p); tintas = t } }
    // Cada regla tiene un grupo por color, en este orden. Las repeticiones atómicas y los topes evitan que un texto raro cuelgue el editor.
    private static let js = Regla(#"(//[^\n]*|/\*[\s\S]*?(?:\*/|\z))|("# + comillas + #"|`(?>(?:\\.|[^`\\])*)`?)|\b("# + palabras + #")\b|("# + cifra + ")", [.comentario, .texto, .palabra, .numero])
    private static let html = Regla(#"(<!--[\s\S]*?(?:-->|\z))|("[^"<>]*"|'[^'<>]*')(?=[^<>]{0,500}>)|(</?[A-Za-z][\w-]*|/?>|<!\w+)|((?<![\w:-])(?>[\w:-]+)(?=\s{0,20}=\s{0,20}["']))"#, [.comentario, .texto, .etiqueta, .atributo])
    private static let css = Regla(#"(/\*[\s\S]*?(?:\*/|\z))|("# + comillas + #")|(@[\w-]+|[.#][A-Za-z](?>[\w-]*)(?=[^;\{\}]{0,300}\{))|((?<![\w-])(?>[\w-]+)(?=\s{0,20}:[^\{\}]{0,300}[;\}]))|(#[0-9a-fA-F]{3,8}\b|\b[0-9][\w.%]*)"#, [.comentario, .texto, .etiqueta, .atributo, .numero])
    private static let json = Regla(#"("(?>(?:\\.|[^"\\\n])*)"(?=\s{0,20}:))|("# + comillas + #")|\b(true|false|null)\b|(-?"# + cifra + ")", [.atributo, .texto, .palabra, .numero])
    private static let py = Regla(#"(#[^\n]*)|("{3}[\s\S]*?(?:"{3}|\z)|"# + comillas + #")|\b("# + palabrasPy + #")\b|("# + cifra + ")", [.comentario, .texto, .palabra, .numero])
    private static let md = Regla(#"(?m)(^#{1,6} [^\n]*)|(`[^`\n]*`)|(\[[^\]\n]*\]\([^)\n]*\))"#, [.etiqueta, .texto, .atributo])

    /// A partir de aquí colorear haría lenta la escritura.
    static let maximoColoreado = 40_000
    static func colorear(_ texto: String, _ nombre: String) -> [Tramo] {
        let regla: Regla
        switch terminacion(nombre) {
        case "js", "mjs", "ts": regla = js
        case "html", "htm", "svg", "xml": regla = html
        case "css": regla = css
        case "json": regla = json
        case "py": regla = py
        case "md": regla = md
        default: return []
        }
        let largo = texto.utf16.count; if largo > maximoColoreado { return [] }
        var salida: [Tramo] = []; let hasta = Date().addingTimeInterval(0.4)
        regla.busca.enumerateMatches(in: texto, options: .reportProgress, range: NSRange(location: 0, length: largo)) { m, _, para in
            if Date() > hasta { para.pointee = true; return }
            guard let m else { return }
            for (i, t) in regla.tintas.enumerated() { let g = m.range(at: i + 1); if g.location != NSNotFound, g.length > 0 { salida.append(Tramo(desde: g.location, hasta: g.location + g.length, tinta: t)); break } }
        }
        return salida
    }

    static let plantilla = Contenido(nombre: "Mi sitio", principal: "index.html", archivos: [
        "index.html": """
        <!doctype html>
        <html lang="es">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Mi sitio</title>
          <link rel="stylesheet" href="styles.css">
        </head>
        <body>
          <main>
            <h1>Mi sitio</h1>
            <button id="boton" type="button">Contar</button>
            <p id="texto"></p>
          </main>
          <script src="app.js"></script>
        </body>
        </html>

        """,
        "styles.css": """
        body { font-family: system-ui, sans-serif; background: #10121a; color: #fff; display: grid; place-items: center; min-height: 100vh; margin: 0; text-align: center; }
        button { padding: 12px 20px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: inherit; }

        """,
        "app.js": """
        const boton = document.querySelector("#boton");
        const texto = document.querySelector("#texto");
        let cuenta = Number(localStorage.getItem("cuenta") || 0);
        const mostrar = () => (texto.textContent = "Has contado " + cuenta);

        boton.addEventListener("click", () => {
          cuenta += 1;
          localStorage.setItem("cuenta", cuenta);
          mostrar();
        });
        mostrar();

        """,
    ])
}
