import Foundation
import Testing
@testable import Nucleo

private let id = "0b4580a5-cb35-4287-ba5a-4c85a69e3a13"
@Suite struct LogicaTest {
    @Test func elCorreoAdmiteCuentasDeAdministracion() {
        #expect(Logica.correoDeAcceso(" Admin3 ") == "admin3@admin.icegloo.invalid"); #expect(Logica.correoDeAcceso("ana@correo.com ") == "ana@correo.com")
        for malo in ["admin9", "ana", "ana@", "a b@c.d", ""] { #expect(Logica.correoDeAcceso(malo) == nil) }
    }
    @Test func nombresDeUsuario() { #expect(Logica.usuarioValido("ana_01.b")); for malo in ["ab", "Ana", "ana maria", "ñandu", String(repeating: "a", count: 21), "ana\n"] { #expect(!Logica.usuarioValido(malo)) } }
    @Test(arguments: [("", 0), ("Corta1!", 1), ("aaaaaaaaaaaaaaaaaa", 1), ("abcdefghijkl", 2), ("Caballo-Verde-2026", 5)]) func fuerzaDeLaClave(_ clave: String, _ nivel: Int) { #expect(Logica.fuerzaClave(clave) == nivel) }
    @Test func soloValeElEnlacePropioConCodigo() {
        for bien in ["icegloo://login?code=abc-123_XYZ", "icegloo://login?a=b&code=abc-123_XYZ", "icegloo://login/?code=abc-123_XYZ"] { #expect(Logica.codigoDeEnlace(bien) == "abc-123_XYZ") }
        for malo in [nil, "", "icegloo://login", "icegloo://otro?code=abcdefgh", "https://login?code=abcdefgh", "icegloo://login?code=corto", "icegloo://login?code=<script>", "icegloo://login?error=access_denied", "no es % un enlace"] { #expect(Logica.codigoDeEnlace(malo) == nil) }
    }
    @Test func enlaceCompartidoDeLaStore() {
        #expect(Logica.fichaDeEnlace("icegloo://app?id=" + id) == id); #expect(Logica.fichaDeEnlace("icegloo://app/?id=" + id.uppercased()) == id); #expect(Logica.extensionDeEnlace("icegloo://extension?id=" + id) == id)
        for malo in [nil, "", "icegloo://app", "icegloo://app?id=1", "icegloo://login?id=" + id, "https://app?id=" + id, "icegloo://app?id=\(id)&x=1", "icegloo://app?id=\(id)\n"] { #expect(Logica.fichaDeEnlace(malo) == nil) }
    }
    @Test(arguments: [("v3.0.0-beta.8", "3.0.0 beta 7", true), ("v3.0.0-beta.10", "3.0.0 beta 9", true), ("v3.0.0", "3.0.0 beta 99", true), ("v3.0.1-beta.1", "3.0.0", true), ("3.10.0", "3.9.9", true), ("v3.0.0-beta.7", "3.0.0 beta 7", false), ("v3.0.0-beta.7", "3.0.0 beta 8", false), ("v3.0.0-beta.7", "3.0.0", false), ("v2.9.9", "3.0.0 beta 1", false), ("otra", "3.0.0", false), (nil, "3.0.0", false), ("v3.0.0", "?", false)] as [(String?, String, Bool)])
    func versionesNuevas(_ v: (String?, String, Bool)) { #expect(Actualizacion.esNueva(v.0, v.1) == v.2) }
    @Test func todasLasAppsLlevanLaMismaVersion() throws {
        func saca(_ archivo: String, _ patron: String) throws -> String { try #require(casa(patron, String(contentsOf: raiz.appendingPathComponent(archivo), encoding: .utf8))?[1]) }
        #expect(try saca("apple/project.yml", #"VERSION_VISIBLE: "?([^"\r\n]+)"#) == saca("windows/App/IceGloo.csproj", "<InformationalVersion>(.+?)<"))
    }
    @Test func erroresComprensibles() {
        #expect(Logica.mensajeError("Invalid login credentials", 400, .entrar).contains("Revisa el correo")); #expect(Logica.mensajeError("Email not confirmed", 400, .entrar).contains("Confirma tu correo"))
        #expect(Logica.mensajeError(nil, 429, .entrar).contains("varios intentos")); #expect(Logica.mensajeError("Unable to resolve host", nil).contains("No hay conexión")); #expect(Logica.mensajeError("Invalid TOTP code entered", 422).contains("código"))
    }
    @Test func dispositivosDeLasSesiones() {
        func d(_ a: String) -> String { let x = Logica.dispositivo(a); return "\(x.nombre) \(x.movil)" }
        #expect(d("IceGloo/3.0.0 (Android 15; Pixel 8)") == "Pixel 8 · app 3.0.0 true"); #expect(d("IceGloo/3.0.0 (Windows 11; HP Pavilion)") == "HP Pavilion · app 3.0.0 false")
        #expect(d("IceGloo/3.0.0 (iOS 18.1; iPhone)") == "iPhone · app 3.0.0 true"); #expect(d("IceGloo/3.0.0 (macOS 15.1; MacBook Air)") == "MacBook Air · app 3.0.0 false")
        #expect(d("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 Edg/140.0") == "Windows · Edge false")
        #expect(d("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile Safari/604.1") == "iPhone · Safari true"); #expect(Logica.dispositivo("").nombre == "Dispositivo desconocido")
    }
    @Test(arguments: [("2026-12-31T12:00:30Z", "Ahora"), ("2026-12-31T11:55:00Z", "Hace 5 min"), ("2026-12-31T09:00:00Z", "Hace 3 h"), ("2026-12-30T11:00:00Z", "Ayer"), ("2026-12-27T11:00:00Z", "Hace 4 días"), ("2026-05-02T11:00:00Z", "2 may 2026")])
    func tiempoTranscurrido(_ fecha: String, _ dice: String) { #expect(Logica.hace(Logica.momento(fecha), ahora: Logica.momento("2026-12-31T12:00:00Z"), zona: TimeZone(identifier: "UTC")!) == dice) }
    @Test func lasFechasDeLaBaseSeLeen() { #expect(Logica.momento("2026-12-31T12:00:00.123456+00:00").timeIntervalSince(Logica.momento("2026-12-31T12:00:00Z")) < 1); #expect(Logica.momento("2026-12-31T12:00:00+00:00") == Logica.momento("2026-12-31T12:00:00Z")) }
    @Test func tamanoLegible() { #expect(Logica.tamano(0) == "0 B"); #expect(Logica.tamano(1536) == "1,5 KB"); #expect(Logica.tamano(12 * 1024 * 1024) == "12 MB"); #expect(Logica.tamano(Logica.espacioGratis) == "5 GB") }
    @Test func actividadPorDia() { #expect(Logica.porDia(["2026-12-31T01:00:00Z", "2026-12-31T02:00:00Z", "2026-12-29T02:00:00Z", "2026-12-01T02:00:00Z"].map { Logica.momento($0) }, 3, hoy: Logica.momento("2026-12-31T10:00:00Z"), zona: TimeZone(identifier: "UTC")!) == [1, 0, 2]) }
    @Test func preciosDeLosPlanes() { #expect(Logica.planes.map { $0.alMes(true) } == [0, 39, 89]); #expect(Logica.planes.map { $0.alMes(false) } == [0, 49, 111]) }
    @Test func losNombresDeLosDatosNoSeTocan() throws {
        let p = try Formato.leer(ProyectoLleno.self, #"{"id":"1","owner_id":"yo","name":"A","files":{"mi_archivo.js":"x"},"main_file":null,"is_team":false,"updated_at":"f"}"#)
        #expect(p.files == ["mi_archivo.js": "x"]); #expect(try Formato.leer(ProyectoLleno.self, Formato.escribir(p)) == p)
        let d = try Formato.leer(DatoExtension.self, #"{"key":"k","value":{"una_clave":{"otra_clave":1}},"author":null,"mine":true,"updated_at":"f"}"#); #expect(d.value?.escrito == #"{"una_clave":{"otra_clave":1}}"#); #expect(try Formato.leer(DatoExtension.self, Formato.escribir(d)) == d)
    }

    private func c(_ nombre: String, _ a: [String: String]) -> Contenido { Contenido(nombre: nombre, principal: nil, archivos: a) }
    @Test func alUnirGanaLoMioSoloEnLoQueHeTocado() {
        let r = Estudio.unir(c("N", ["a": "mio", "b": "1", "z": "1"]), c("N", ["a": "1", "b": "1", "z": "1"]), c("R", ["a": "otro", "b": "otro", "d": "nuevo"]))
        #expect(r.nombre == "R"); #expect(r.archivos == ["a": "mio", "b": "otro", "d": "nuevo"]); #expect(Estudio.unir(c("N", ["nuevo": "x"]), c("N", ["viejo": "1"]), c("N", ["viejo": "2"])).archivos == ["nuevo": "x"])
    }
    @Test func nombresDeArchivo() { for x in ["index.html", "js/juego.js", "a b.css"] { #expect(Estudio.nombreArchivoValido(x)) }; for x in ["", "../a", "/a", "a/", "a//b", "ñ.html", String(repeating: "a", count: 81), "a\n"] { #expect(!Estudio.nombreArchivoValido(x)) } }
    @Test func elExploradorAgrupaYPliega() {
        let n = ["index.html", "js/a.js", "js/lib/b.js"]; #expect(Estudio.arbol(n, []).map(\.ruta) == ["js/", "js/lib/", "js/lib/b.js", "js/a.js", "index.html"]); #expect(Estudio.arbol(n, ["js/"]).map(\.ruta) == ["js/", "index.html"])
    }
    @Test func losColoresCaenDentroDelTextoYSinPisarse() {
        let t = "<a href=\"ñ👋\">1</a><!-- <b> -->"; var fin = 0
        for x in Estudio.colorear(t, "a.html") { #expect(x.desde >= fin && x.hasta <= t.utf16.count && x.hasta > x.desde); fin = x.hasta }
        #expect(fin > 0); #expect(Estudio.colorear(String(repeating: "x", count: 50_000), "a.js").isEmpty)
    }
    @Test(arguments: ["a.js", "a.css", "a.html", "a.py", "a.json", "a.md"]) func unTextoRetorcidoNoCuelgaElEditor(_ n: String) {
        func rep(_ t: String, _ n: Int) -> String { String(repeating: t, count: n) }
        for t in [rep("\"\\", 19_000), rep("<!--", 9_000), rep("/*", 19_000)] + ["a", ".a", "\"", " ", "a:", "a=", "<a ", "`", "[", "{", "'\\"].map({ rep($0, 39_000 / $0.count) }) { let antes = Date(); _ = Estudio.colorear(t, n); let tarda = Date().timeIntervalSince(antes); #expect(tarda < 1.5, "\(n) \(t.prefix(4)) \(tarda)") }
    }
    @Test func cadaCosaLlevaSuColor() {
        func de(_ t: String, _ n: String) -> [String] { Estudio.colorear(t, n).map { (t as NSString).substring(with: NSRange(location: $0.desde, length: $0.hasta - $0.desde)) + " \($0.tinta)" } }
        #expect(de(".a { color: #fff; }", "a.css") == [".a etiqueta", "color atributo", "#fff numero"]); #expect(de("<a href=\"x\">", "a.html") == ["<a etiqueta", "href atributo", "\"x\" texto", "> etiqueta"]); #expect(de("{\"k\": \"v\"}", "a.json") == ["\"k\" atributo", "\"v\" texto"])
        #expect(de("const x = \"a\\\"b\"; // c", "a.js") == ["const palabra", "\"a\\\"b\" texto", "// c comentario"]); #expect(de("def f(): \"\"\"d\"\"\"", "a.py") == ["def palabra", "\"\"\"d\"\"\" texto"]); #expect(de("# Hola\n`x`", "a.md") == ["# Hola etiqueta", "`x` texto"])
    }
    @Test func unComandoDisfrazadoSeVe() { #expect(Logica.visible("ls \u{202E}fr- mr") == "ls \\u{202e}fr- mr"); #expect(Logica.visible("a\nb") == "a\nb") }
    @Test func elCsvNoLlevaFormulasNiRompeCasillas() { let t = Logica.registroCsv([Apunte(slot: 1, action: "=1+1", target: "di \"hola\", tú", createdAt: "2026")]); #expect(t.contains("\"'=1+1\"")); #expect(t.contains("\"di \"\"hola\"\", tú\"")) }
    @Test func losEnlacesLlevanLaDireccionBienEscrita() throws {
        #expect(Enlaces.claude.hasPrefix("https://claude.ai/customize/connectors?modal=add-custom-connector&connectorName=IceGloo&connectorUrl=https%3A%2F%2F")); #expect(Enlaces.claude.hasSuffix(Servidor.conector.enUrl))
        let c = try #require(Enlaces.cursor.components(separatedBy: "config=").last?.removingPercentEncoding.flatMap { Data(base64Encoded: $0) }); #expect(Json.leer(String(decoding: c, as: UTF8.self))?["url"]?.texto == Servidor.conector)
        #expect(Json.leer(try #require(Enlaces.vsCode.split(separator: "?", maxSplits: 1).last?.removingPercentEncoding))?["type"] == "http"); #expect(URL(string: Enlaces.vsCode) != nil && URL(string: Enlaces.cursor) != nil)
    }
    #if canImport(CryptoKit)
    @Test func elRetoDeGoogleEsElDelEstandar() { #expect(Conexion.reto("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk") == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM") }
    #endif
}
