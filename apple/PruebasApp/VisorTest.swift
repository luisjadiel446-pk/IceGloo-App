import SwiftUI
import WebKit
import XCTest
@testable import IceGloo

/// Lo que solo se puede probar con WebKit y el sistema de Apple delante.
@MainActor final class VisorTest: XCTestCase {
    private let falsa = FuenteFalsa()
    override func tearDown() async throws { Ventanas.cerrarTodas(); try await Task.sleep(nanoseconds: 700_000_000) }

    #if os(iOS)
    private func buscar(_ v: UIView) -> WKWebView? { (v as? WKWebView) ?? v.subviews.lazy.compactMap { self.buscar($0) }.first }
    private func web(_ id: String) -> WKWebView? { Ventanas.abierta(id).flatMap { buscar($0.view) } }
    #else
    private func buscar(_ v: NSView) -> WKWebView? { (v as? WKWebView) ?? v.subviews.lazy.compactMap { self.buscar($0) }.first }
    private func web(_ id: String) -> WKWebView? { Ventanas.abierta(id)?.contentView.flatMap { buscar($0) } }
    #endif
    private func hasta(_ segundos: Double = 25, _ listo: () async -> Bool) async { let fin = Date().addingTimeInterval(segundos); while Date() < fin { if await listo() { return }; try? await Task.sleep(nanoseconds: 150_000_000) } }
    private func js(_ w: WKWebView?, _ t: String) async -> String { guard let w else { return "sin visor" }; do { return "\(try await w.evaluateJavaScript(t) ?? "nada")" } catch { return "error: \(error.localizedDescription)" } }
    private func abrir(_ html: String, _ puente: Puente? = nil, sinRed: Bool = false) { let p = EnVisor(id: "prueba", archivos: ["index.html": html], principal: "index.html", titulo: "Prueba", puente: puente); Ventanas.abrir("prueba", "Prueba") { cerrar in Visor(pagina: p, cerrar: cerrar).environment(\.sinRed, sinRed) } }
    private func real(_ permisos: [String]) -> PuenteReal { PuenteReal(falsa, FuenteFalsa.extendidas[0], permisos) }
    private func fin() async -> String { await hasta(60) { self.falsa.guardado[.init(comun: false, clave: "fin")] != nil }; return falsa.guardado[.init(comun: false, clave: "fin")]?.texto ?? "nada" }

    func testLaPaginaCorreAislada() async {
        abrir("<title>Hola</title><body><h1>Hola</h1>"); await hasta { await self.js(self.web("prueba"), "document.querySelectorAll('iframe').length") == "1" }
        let r = await js(web("prueba"), "[document.querySelectorAll('iframe').length,document.getElementById('error').textContent,document.querySelector('iframe')?.getAttribute('sandbox')].join('|')")
        XCTAssertTrue(r.hasPrefix("1||allow-scripts"), r); XCTAssertFalse(r.contains("same-origin"), r)
        let hablar = await js(web("prueba"), "typeof (window.chrome && chrome.webview)"); XCTAssertEqual(hablar, "undefined", "una página normal no habla con la app")
    }
    func testLaExtensionSoloRecibeLoPermitido() async {
        abrir("<script>(async()=>{const va=async f=>{try{await f();return 'si'}catch(e){return 'no'}};const yo=await IceGloo.perfil();await IceGloo.datos.guardar('a',{n:7});const a=await IceGloo.datos.leer('a');const no=await va(()=>IceGloo.proyectos());const red=await va(()=>fetch('https://api.github.com/zen',{mode:'no-cors'}));try{webkit.messageHandlers.puente.postMessage(JSON.stringify({turn:1,n:99,what:'guardar',data:JSON.stringify({clave:'colado',valor:'x',comun:false})}))}catch(e){}await IceGloo.datos.guardar('fin',[yo.usuario,a.n,no,red].join('|'))})()</script>", real(["perfil"]))
        let r = await fin(); XCTAssertEqual(r, "ana_01|7|no|no", "perfil, su dato, sin proyectos y sin internet")
        XCTAssertNil(falsa.guardado[.init(comun: false, clave: "colado")], "la app solo escucha a su visor, no al marco de la extensión")
    }
    func testUnSitioAceptadoSiConecta() async {
        abrir("<script>const va=u=>fetch(u,{mode:'no-cors'}).then(()=>'si',()=>'no');Promise.all([va('https://api.github.com/zen'),va('https://raw.githubusercontent.com/')]).then(r=>IceGloo.datos.guardar('fin',r.join('|')))</script>", real(["internet:api.github.com"]))
        let r = await fin(); XCTAssertEqual(r, "si|no")
    }
    func testLaImagenTampocoSale() async {
        abrir("<script>const i=new Image();i.onload=()=>IceGloo.datos.guardar('fin','si');i.onerror=()=>IceGloo.datos.guardar('fin','no');i.src='https://github.githubassets.com/favicons/favicon.png'</script>", real([])); let r = await fin(); XCTAssertEqual(r, "no")
    }
    func testRegistrarseNecesitaPermiso() async {
        let p = real(["perfil"]); abrir("<script>IceGloo.entrar().then(r=>IceGloo.datos.guardar('fin','dentro '+r.id),()=>IceGloo.datos.guardar('fin','no'))</script>", p); 
        // La ventana pone la pregunta de verdad al aparecer: se contesta «no» justo después.
        while web("prueba")?.window == nil { try? await Task.sleep(nanoseconds: 10_000_000) }; await Task.yield()
        p.preguntar = { _ in false }; let r = await fin(); XCTAssertEqual(r, "no"); XCTAssertNil(falsa.registrado)
    }
    func testBibliotecasConYSinConexion() async {
        Equipo.bibliotecas.vaciar(); let html = "<script src='https://cdn.jsdelivr.net/npm/marked@12.0.2/marked.min.js'></script><script>IceGloo.datos.guardar('fin',typeof window.marked)</script>"
        abrir(html, real([])); let con = await fin(); XCTAssertEqual(con, "object", "la página carga su biblioteca")
        let copia = Bibliotecas.desviar("https://cdn.jsdelivr.net/npm/marked@12.0.2/marked.min.js"); await hasta { Equipo.bibliotecas.leer("https" + copia.dropFirst(Bibliotecas.esquema.count)) != nil }
        Ventanas.cerrarTodas(); try? await Task.sleep(nanoseconds: 900_000_000); falsa.guardado = [:]; abrir(html, real([]), sinRed: true); let sin = await fin(); XCTAssertEqual(sin, "object", "sin conexión usa su copia")
    }
    func testBorrarDatosDeLasPaginas() async { await Equipo.borrarPaginas(); let n = await WKWebsiteDataStore.default().dataRecords(ofTypes: WKWebsiteDataStore.allWebsiteDataTypes()).count; XCTAssertEqual(n, 0) }

    func testElPaquete() {
        XCTAssertEqual(Extensible.plantilla("seccion").keys.contains(Extensible.ficha), true); XCTAssertTrue(Equipo.version.hasPrefix("3.0.0"))
        for n in ["Regular", "Medium", "SemiBold", "Bold"] { XCTAssertEqual(CTFontCopyPostScriptName(CTFontCreateWithName("IceGlooInter\(n)-Regular" as CFString, 14, nil)) as String, "IceGlooInter\(n)-Regular") }
    }
    func testElLlaveroGuarda() {
        let a = Llavero(); a.poner("prueba", "secreto ñ"); XCTAssertEqual(Llavero().leer("prueba"), "secreto ñ"); a.poner("prueba", "otro"); XCTAssertEqual(Llavero().leer("prueba"), "otro"); a.poner("prueba", nil); XCTAssertNil(Llavero().leer("prueba"))
    }
    func testAbrirSoloWeb() async { XCTAssertFalse(Equipo.abrir("file:///etc/passwd")); XCTAssertFalse(Equipo.abrir("javascript:alert(1)")); let r = await Equipo.abrirApp("tel:123"); XCTAssertFalse(r) }
    #if os(macOS)
    func testElIconoEnAplicaciones() throws {
        let sitio = FileManager.default.temporaryDirectory.appendingPathComponent("iconos-\(UUID().uuidString)"), suyo = "0b7f3c1e-5a54-4c0e-9a51-2f1f6f0c0a01"; var e = FuenteFalsa.extendidas[0]; e.id = suyo; e.name = "Ñandú: notas"; defer { try? FileManager.default.removeItem(at: sitio) }
        XCTAssertNil(AccesoDirecto.crear(e, en: sitio)); let app = sitio.appendingPathComponent("Ñandú  notas.app"), b = try XCTUnwrap(Bundle(url: app)); XCTAssertEqual(b.bundleIdentifier, "com.icegloo.extension." + suyo)
        let guion = try String(contentsOf: app.appendingPathComponent("Contents/MacOS/abrir"), encoding: .utf8); XCTAssertTrue(guion.contains("open 'icegloo://extension?id=\(suyo)'"), guion); XCTAssertNotNil(NSImage(contentsOf: app.appendingPathComponent("Contents/Resources/icono.icns")))
        XCTAssertNil(AccesoDirecto.crear(e, en: sitio), "se puede repetir"); var otra = e; otra.id = "0b7f3c1e-5a54-4c0e-9a51-2f1f6f0c0a02"; XCTAssertNotNil(AccesoDirecto.crear(otra, en: sitio), "no pisa la app de otra"); var mala = e; mala.id = "x'; rm -rf /"; XCTAssertNotNil(AccesoDirecto.crear(mala, en: sitio))
    }
    #endif
    func testElEditorPinta() async {
        var texto = ""; Ventanas.abrir("editor", "Editor") { _ in Editor(nombre: "a.js", texto: "const a = 1; // hola\n", revision: 0, soloLeer: false) { texto = $0 } }; try? await Task.sleep(nanoseconds: 1_200_000_000)
        #if os(iOS)
        func busca(_ v: UIView) -> UITextView? { (v as? UITextView) ?? v.subviews.lazy.compactMap { busca($0) }.first }
        guard let t = Ventanas.abierta("editor").flatMap({ busca($0.view) }) else { return XCTFail("sin editor") }; let dentro: NSAttributedString = t.textStorage; t.insertText("x")
        #else
        func busca(_ v: NSView) -> NSTextView? { (v as? NSTextView) ?? v.subviews.lazy.compactMap { busca($0) }.first }
        guard let t = Ventanas.abierta("editor")?.contentView.flatMap({ busca($0) }) else { return XCTFail("sin editor") }; let dentro: NSAttributedString = t.textStorage!; t.insertText("x", replacementRange: NSRange(location: 0, length: 0))
        #endif
        await hasta(3) { texto.contains("x") }; XCTAssertTrue(texto.contains("x"), "lo escrito llega"); var colores = Set<String>(); dentro.enumerateAttribute(.foregroundColor, in: NSRange(location: 0, length: dentro.length)) { v, _, _ in if let v { colores.insert("\(v)") } }; XCTAssertGreaterThan(colores.count, 2, "pinta el código")
    }
}
