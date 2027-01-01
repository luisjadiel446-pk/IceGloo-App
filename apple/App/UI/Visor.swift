import SwiftUI
import WebKit

/// Sirve las páginas del visor y, sin conexión, las copias de las bibliotecas. No sale de la app.
@MainActor private final class Sirve: NSObject, WKURLSchemeHandler {
    private static let tipos = ["html": "text/html; charset=utf-8", "js": "text/javascript; charset=utf-8"]
    func webView(_ w: WKWebView, start t: WKURLSchemeTask) {
        guard let u = t.request.url else { return }
        var sale: (tipo: String, datos: Data)?
        if u.host == Marco.sitio { let n = u.lastPathComponent; if let tipo = Self.tipos[(n as NSString).pathExtension], let f = Bundle.main.url(forResource: n, withExtension: nil, subdirectory: "visor"), let d = try? Data(contentsOf: f) { sale = (tipo, d) } }
        else { sale = Equipo.bibliotecas.leer("https" + u.absoluteString.dropFirst(Bibliotecas.esquema.count)) }
        let r = HTTPURLResponse(url: u, statusCode: sale == nil ? 404 : 200, httpVersion: "HTTP/1.1", headerFields: ["Content-Type": sale?.tipo ?? "text/plain", "Access-Control-Allow-Origin": "*", "Cache-Control": "no-store"])!
        t.didReceive(r); t.didReceive(sale?.datos ?? Data()); t.didFinish()
    }
    func webView(_ w: WKWebView, stop t: WKURLSchemeTask) {}
}

/// Para avisar a la página de que se quiere volver.
@MainActor final class MandoVisor { weak var web: WKWebView?; func volver() { web?.evaluateJavaScript("volver()") } }

/// Ejecuta una página dentro de un marco aislado. No tiene acceso a la sesión, a los archivos ni al código de la app.
struct Marco: View {
    nonisolated static let sitio = "visor"
    static let fotos = Servidor.url + "/storage/v1/object/public/avatars/"
    let pagina: EnVisor; var mando: MandoVisor?
    @Environment(\.colores) private var c
    @Environment(\.sinRed) private var sinRed
    @State private var caida: String?
    @State private var pregunta: Pregunta?
    @State private var espera: CheckedContinuation<Bool, Never>?
    var body: some View {
        Group { if let caida { T(caida, .cuerpo, c.suave).padding(24).frame(maxWidth: .infinity, maxHeight: .infinity) } else { VistaWeb(pagina: pagina, colores: c, sinRed: sinRed, mando: mando) { caida = $0 }.id(ObjectIdentifier(Caja.de(pagina))) } }
            .preguntar($pregunta)
            .onAppear { pagina.puente?.preguntar = { q in
                contestar(false)
                return await withCheckedContinuation { k in espera = k; pregunta = Pregunta(q.titulo, q.detalle, q.boton, peligro: false, no: { contestar(false) }) { contestar(true) } }
            } }
            .onDisappear { pagina.puente?.preguntar = { _ in false }; contestar(false) }
    }
    private func contestar(_ si: Bool) { let k = espera; espera = nil; k?.resume(returning: si) }

    /// Lo que deja pasar la página. Lo que no está en la lista que aceptó la persona no llega a salir.
    static func reglas(_ sitios: [String]) -> String? {
        if sitios.contains("*") { return nil }
        func regla(_ accion: String, _ filtro: String) -> Json { ["trigger": ["url-filter": .texto(filtro)], "action": ["type": .texto(accion)]] }
        let bien = (sitios + ["cdn.jsdelivr.net"]).flatMap { s -> [String] in
            let comodin = s.hasPrefix("*."), n = (comodin ? String(s.dropFirst(2)) : s).replacingOccurrences(of: ".", with: #"\."#)
            return ["https", "wss"].map { "^\($0)://" + (comodin ? #"[^/:@?#]+\."# : "") + n + "(:[0-9]+)?/" }
        }
        return Json.lista([regla("block", ".*")] + (["^\(Bibliotecas.esquema):", "^data:", "^blob:", "^about:", "^" + fotos.replacingOccurrences(of: ".", with: #"\."#)] + bien).map { regla("ignore-previous-rules", $0) }).escrito
    }
}
private struct ClaveSinRed: EnvironmentKey { static let defaultValue = false }
extension EnvironmentValues { var sinRed: Bool { get { self[ClaveSinRed.self] } set { self[ClaveSinRed.self] = newValue } } }
/// Identidad de cada página abierta: la del puente si es una extensión, o una fija.
@MainActor private final class Caja { static let fija = Caja(); static func de(_ p: EnVisor) -> AnyObject { p.puente ?? fija } }

@MainActor final class ControlWeb: NSObject, WKNavigationDelegate, WKUIDelegate, WKScriptMessageHandler {
    let pagina: EnVisor, colores: Colores, sinRed: Bool, alCaer: (String) -> Void
    private var abierta = false
    /// Sin conexión, la norma de la página (CSP) también deja cargar las copias. El visor escribe «https://» delante de cada sitio, así que el esquema va después de uno que no existe.
    private static let copias = "copias.invalid \(Bibliotecas.esquema):"
    private(set) var web: WKWebView!
    init(_ p: EnVisor, _ c: Colores, _ sinRed: Bool, _ alCaer: @escaping (String) -> Void) { pagina = p; colores = c; self.sinRed = sinRed; self.alCaer = alCaer }

    func crear() -> WKWebView {
        let f = WKWebViewConfiguration(); f.setURLSchemeHandler(Sirve(), forURLScheme: Bibliotecas.esquema); f.mediaTypesRequiringUserActionForPlayback = []; f.preferences.javaScriptCanOpenWindowsAutomatically = false; f.preferences.isElementFullscreenEnabled = true
        #if os(iOS)
        f.allowsInlineMediaPlayback = true
        #endif
        if pagina.puente != nil {
            f.userContentController.add(Flojo(self), name: "puente")
            f.userContentController.addUserScript(WKUserScript(source: "window.chrome={webview:{postMessage:t=>webkit.messageHandlers.puente.postMessage(t)}}", injectionTime: .atDocumentStart, forMainFrameOnly: true))
        }
        let w = WKWebView(frame: .zero, configuration: f); web = w; w.navigationDelegate = self; w.uiDelegate = self; w.allowsLinkPreview = false
        #if os(iOS)
        w.isOpaque = false; w.backgroundColor = .clear; w.scrollView.backgroundColor = .clear; w.scrollView.isScrollEnabled = false; w.scrollView.contentInsetAdjustmentBehavior = .never
        #else
        w.setValue(false, forKey: "drawsBackground")
        #endif
        Task { await empezar(w) }
        return w
    }
    private func empezar(_ w: WKWebView) async {
        let sitios = pagina.puente?.sitios ?? ["*"]
        if let r = Marco.reglas(sitios) {
            // Si las reglas no se pueden poner, la extensión no se abre.
            guard let lista = try? await WKContentRuleListStore.default()?.compileContentRuleList(forIdentifier: "ext-" + sitios.sorted().joined(separator: ","), encodedContentRuleList: r) else { alCaer("No se ha podido abrir con seguridad. Vuelve a intentarlo."); return }
            w.configuration.userContentController.add(lista)
        }
        w.load(URLRequest(url: URL(string: "\(Bibliotecas.esquema)://\(Marco.sitio)/visor.html")!))
    }
    func webView(_ w: WKWebView, didFinish n: WKNavigation!) {
        if abierta { return }; abierta = true
        let sitios = pagina.puente?.sitios ?? ["*"]
        let archivos = sinRed ? pagina.archivos.mapValues { $0.hasPrefix("data:") ? $0 : Bibliotecas.desviar($0) } : pagina.archivos
        if !sinRed { let p = pagina; Task { await Equipo.bibliotecas.guardar(p.archivos) { Extensible.sitioPermitido($0, sitios + ["cdn.jsdelivr.net"]) } } }
        var d: [String: Json] = ["id": .texto(pagina.id), "entry": .texto(pagina.principal), "files": .objeto(archivos.mapValues(Json.texto))]
        if pagina.puente != nil { d["extension"] = ["oscuro": .bool(colores.oscuro), "internet": .lista((sitios + (sinRed ? [Self.copias] : [])).map(Json.texto)), "fotos": .texto(Marco.fotos), "colores": .objeto(colores.paraWeb)] }
        w.evaluateJavaScript("abrir(\(Json.objeto(d).escrito))")
    }
    /// Solo escucha al visor de la app: la página que va dentro no puede hacerse pasar por él.
    func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) {
        guard m.frameInfo.isMainFrame, m.frameInfo.request.url?.host == Marco.sitio, let t = m.body as? String, let puente = pagina.puente else { return }
        Task { [weak self] in if let r = await puente.responder(t) { _ = try? await self?.web.evaluateJavaScript("responder(\(r))") } }
    }
    func webView(_ w: WKWebView, decidePolicyFor a: WKNavigationAction) async -> WKNavigationActionPolicy {
        guard let u = a.request.url, let e = u.scheme?.lowercased() else { return .cancel }
        let web = e == "https" || e == "http"
        guard let marco = a.targetFrame else { if web { Equipo.abrir(u.absoluteString) }; return .cancel }
        if !marco.isMainFrame { return web || [Bibliotecas.esquema, "about", "blob", "data"].contains(e) ? .allow : .cancel }
        if e == Bibliotecas.esquema && u.host == Marco.sitio { return .allow }
        // Un enlace hacia fuera se abre en el navegador, y solo si se ha tocado.
        if web && a.navigationType == .linkActivated { Equipo.abrir(u.absoluteString) }
        return .cancel
    }
    func webViewWebContentProcessDidTerminate(_ w: WKWebView) { alCaer("La página usó demasiada memoria y se cerró.") }
    func webView(_ w: WKWebView, runJavaScriptAlertPanelWithMessage t: String, initiatedByFrame f: WKFrameInfo) async { _ = await Dialogo.pedir(w, t, cancelar: false) }
    func webView(_ w: WKWebView, runJavaScriptConfirmPanelWithMessage t: String, initiatedByFrame f: WKFrameInfo) async -> Bool { await Dialogo.pedir(w, t) != nil }
    func webView(_ w: WKWebView, runJavaScriptTextInputPanelWithPrompt t: String, defaultText d: String?, initiatedByFrame f: WKFrameInfo) async -> String? { await Dialogo.pedir(w, t, campo: d ?? "") }
}
/// Evita que la página se quede en memoria después de cerrarla.
private final class Flojo: NSObject, WKScriptMessageHandler { weak var a: ControlWeb?; init(_ a: ControlWeb) { self.a = a }; func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) { a?.userContentController(c, didReceive: m) } }

/// Los avisos que lanza la propia página: alert, confirm y prompt.
@MainActor private enum Dialogo {
    static func pedir(_ w: WKWebView, _ texto: String, cancelar: Bool = true, campo: String? = nil) async -> String? {
        #if os(iOS)
        var quien = w.window?.rootViewController; while let mas = quien?.presentedViewController { quien = mas }
        guard let quien, !quien.isBeingDismissed else { return nil }
        return await withCheckedContinuation { k in
            let a = UIAlertController(title: nil, message: String(texto.prefix(500)), preferredStyle: .alert); if let campo { a.addTextField { $0.text = campo } }
            if cancelar { a.addAction(UIAlertAction(title: "Cancelar", style: .cancel) { _ in k.resume(returning: nil) }) }
            a.addAction(UIAlertAction(title: "Aceptar", style: .default) { [weak a] _ in k.resume(returning: a?.textFields?.first?.text ?? "") }); quien.present(a, animated: true)
        }
        #else
        guard let v = w.window else { return nil }
        let a = NSAlert(); a.messageText = String(texto.prefix(500)); a.addButton(withTitle: "Aceptar"); if cancelar { a.addButton(withTitle: "Cancelar") }
        let t = campo.map { c in let t = NSTextField(frame: NSRect(x: 0, y: 0, width: 260, height: 24)); t.stringValue = c; return t }; a.accessoryView = t
        return await a.beginSheetModal(for: v) == .alertFirstButtonReturn ? t?.stringValue ?? "" : nil
        #endif
    }
}

#if os(iOS)
private typealias Representa = UIViewRepresentable
#else
private typealias Representa = NSViewRepresentable
#endif
private struct VistaWeb: Representa {
    let pagina: EnVisor; let colores: Colores; let sinRed: Bool; let mando: MandoVisor?; let alCaer: (String) -> Void
    func makeCoordinator() -> ControlWeb { ControlWeb(pagina, colores, sinRed, alCaer) }
    private func crear(_ c: Context) -> WKWebView { let w = c.coordinator.crear(); mando?.web = w; return w }
    private static func cerrar(_ w: WKWebView) { w.stopLoading(); w.configuration.userContentController.removeAllScriptMessageHandlers(); w.loadHTMLString("", baseURL: nil) }
    #if os(iOS)
    func makeUIView(context: Context) -> WKWebView { crear(context) }
    func updateUIView(_ w: WKWebView, context: Context) {}
    static func dismantleUIView(_ w: WKWebView, coordinator: ControlWeb) { cerrar(w) }
    #else
    func makeNSView(context: Context) -> WKWebView { crear(context) }
    func updateNSView(_ w: WKWebView, context: Context) {}
    static func dismantleNSView(_ w: WKWebView, coordinator: ControlWeb) { cerrar(w) }
    #endif
}

/// Una página a pantalla completa (iPhone) o llenando su ventana (Mac).
struct Visor: View {
    let pagina: EnVisor; let cerrar: () -> Void
    @Environment(\.colores) private var c
    var body: some View {
        #if os(iOS)
        let completa = pagina.completa || pagina.orientacion != "any"
        ZStack(alignment: .topTrailing) {
            (completa ? Color.black : c.panel).ignoresSafeArea()
            VStack(spacing: 0) {
                // Con su franja, el botón no tapa nada de la página.
                if !completa { HStack { T(pagina.titulo, .fuerte, lineas: 1).padding(.leading, 16); Spacer(); BotonIcono(.cerrar, "Cerrar la página", alPulsar: cerrar) }.frame(height: 44); Raya() }
                Marco(pagina: pagina).ignoresSafeArea(edges: completa ? .all : .bottom)
            }
            if completa { Button(action: cerrar) { Icono(.cerrar, 20, .white).frame(width: 40, height: 40).background(.black.opacity(0.55), in: Circle()) }.buttonStyle(.plain).accessibilityLabel("Cerrar la página").padding(8) }
        }.statusBarHidden(completa).persistentSystemOverlays(completa ? .hidden : .automatic)
            .onAppear { pagina.puente?.cerrar = cerrar; Giro.poner(pagina.orientacion) }.onDisappear { Giro.poner("any") }
        #else
        Marco(pagina: pagina).onAppear { pagina.puente?.cerrar = cerrar }
        #endif
    }
}
#if os(iOS)
/// La orientación que pide una página o un juego.
@MainActor enum Giro {
    static var permitido: UIInterfaceOrientationMask = .all
    static func poner(_ o: String) {
        let quiere: UIInterfaceOrientationMask = o == "portrait" ? .portrait : o == "landscape" ? .landscape : .all
        if quiere == permitido { return }; permitido = quiere
        for case let e as UIWindowScene in UIApplication.shared.connectedScenes { e.requestGeometryUpdate(.iOS(interfaceOrientations: quiere)); e.keyWindow?.rootViewController?.setNeedsUpdateOfSupportedInterfaceOrientations() }
    }
}
/// Las páginas y las extensiones pesadas van encima de todo, a pantalla completa.
@MainActor enum Ventanas {
    private static var abiertas: [String: UIViewController] = [:]
    static func abrir<V: View>(_ id: String, _ titulo: String, _ dentro: (@escaping () -> Void) -> V) {
        cerrar(id); let c = UIHostingController(rootView: dentro { cerrar(id) }); c.modalPresentationStyle = .fullScreen; abiertas[id] = c
        Task {
            // Si se está cerrando una hoja, se espera a que termine.
            for _ in 0..<40 {
                guard abiertas[id] === c else { return }
                var quien = UIApplication.shared.connectedScenes.compactMap { ($0 as? UIWindowScene)?.keyWindow?.rootViewController }.first
                while let mas = quien?.presentedViewController, !mas.isBeingDismissed { quien = mas }
                if let quien, quien.presentedViewController == nil, quien.transitionCoordinator == nil { quien.present(c, animated: true); return }
                try? await Task.sleep(nanoseconds: 50_000_000)
            }
            abiertas[id] = nil
        }
    }
    static func cerrar(_ id: String) { if let c = abiertas.removeValue(forKey: id) { c.presentingViewController?.dismiss(animated: true) } }
    static func cerrarTodas() { for id in Array(abiertas.keys) { cerrar(id) } }
    static func abierta(_ id: String) -> UIViewController? { abiertas[id] }
}
#else
/// Cada página y cada extensión pesada va en su propia ventana, como si fuera otra app.
@MainActor final class Ventanas: NSObject, NSWindowDelegate {
    private static var abiertas: [String: Ventanas] = [:]
    private let id: String; let ventana: NSWindow
    private init(_ id: String, _ titulo: String) {
        self.id = id; ventana = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1040, height: 720), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false); super.init()
        ventana.title = titulo; ventana.isReleasedWhenClosed = false; ventana.delegate = self; ventana.collectionBehavior = [.fullScreenPrimary]
    }
    static func abrir<V: View>(_ id: String, _ titulo: String, _ dentro: (@escaping () -> Void) -> V) {
        cerrar(id); let v = Ventanas(id, titulo); abiertas[id] = v
        v.ventana.contentView = NSHostingView(rootView: dentro { cerrar(id) }.frame(minWidth: 320, maxWidth: .infinity, minHeight: 320, maxHeight: .infinity)); v.ventana.setContentSize(NSSize(width: 1040, height: 720)); v.ventana.center(); v.ventana.makeKeyAndOrderFront(nil); NSApp.activate()
    }
    static func cerrar(_ id: String) { abiertas[id]?.ventana.close() }
    static func cerrarTodas() { for v in Array(abiertas.values) { v.ventana.close() } }
    static func abierta(_ id: String) -> NSWindow? { abiertas[id]?.ventana }
    func windowWillClose(_ n: Notification) { ventana.contentView = nil; if Self.abiertas[id] === self { Self.abiertas[id] = nil } }
}
#endif
extension Equipo {
    /// Las partidas y ajustes que guardan las páginas, y las copias para abrirlas sin conexión.
    static func borrarPaginas() async { await WKWebsiteDataStore.default().removeData(ofTypes: WKWebsiteDataStore.allWebsiteDataTypes(), modifiedSince: .distantPast); bibliotecas.vaciar() }
}
