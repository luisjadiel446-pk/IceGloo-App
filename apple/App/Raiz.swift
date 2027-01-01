import SwiftUI

@main struct AppIceGloo: App {
    #if os(iOS)
    @UIApplicationDelegateAdaptor(Delegado.self) private var delegado
    #else
    @NSApplicationDelegateAdaptor(Delegado.self) private var delegado
    #endif
    @State private var mando: Mando
    init() {
        Letra.cargar()
        #if os(macOS)
        // Barras de desplazamiento que no quitan sitio: si lo quitan, el contenido cambia de tamaño al aparecer y vuelve a desaparecer.
        UserDefaults.standard.set("WhenScrolling", forKey: "AppleShowScrollBars")
        #endif
        #if MUESTRA
        _mando = State(initialValue: Capturas.mando)
        #else
        let c = Conexion(guardado: Llavero(), agente: Equipo.agente), datos = Equipo.carpeta.appendingPathComponent("sin conexion", isDirectory: true)
        _mando = State(initialValue: Mando(Modelo(Nube(c, FuenteNube(c)), Ajuste(), disco: { DiscoEnCarpeta(datos.appendingPathComponent($0, isDirectory: true)) })))
        #endif
    }
    var body: some Scene {
        #if os(iOS)
        WindowGroup { Raiz(mando: mando) }
        #else
        Window("IceGloo", id: "principal") { Raiz(mando: mando).frame(minWidth: 720, minHeight: 520) }.windowStyle(.hiddenTitleBar).defaultSize(width: 1180, height: 780)
            .commands {
                CommandGroup(replacing: .newItem) {}
                CommandGroup(after: .toolbar) { Button("Buscar…") { mando.buscar() }.keyboardShortcut("k").disabled(mando.modelo.fase != .dentro); Button("Actualizar") { Task { await mando.modelo.refrescar() } }.keyboardShortcut("r").disabled(mando.modelo.fase != .dentro) }
                CommandGroup(replacing: .appSettings) { Button("Ajustes…") { mando.ir(.ajustes) }.keyboardShortcut(",").disabled(mando.modelo.fase != .dentro) }
                CommandGroup(replacing: .help) { Button("Página de IceGloo") { Equipo.abrir(Actualizacion.pagina) } }
            }
        #endif
    }
}

#if os(iOS)
final class Delegado: NSObject, UIApplicationDelegate { func application(_ a: UIApplication, supportedInterfaceOrientationsFor w: UIWindow?) -> UIInterfaceOrientationMask { Giro.permitido } }
#else
final class Delegado: NSObject, NSApplicationDelegate {
    /// Guarda lo que quede a medias en Studio antes de cerrar.
    static var alCerrar: (() async -> Void)?
    func applicationShouldTerminate(_ a: NSApplication) -> NSApplication.TerminateReply {
        guard let hacer = Self.alCerrar else { return .terminateNow }; Self.alCerrar = nil
        var ya = false; func fin() { if !ya { ya = true; a.reply(toApplicationShouldTerminate: true) } }
        Task { await hacer(); fin() }; Task { try? await Task.sleep(nanoseconds: 4_000_000_000); fin() }
        return .terminateLater
    }
}
#endif

/// Todas las secciones.
enum Ruta: String, CaseIterable, Identifiable {
    case inicio, studio, termux, grupos, mas, store, extensiones, chat, conectores, colaborar, biblioteca, novedades, planes, ajustes, admin
    var id: String { rawValue }
    var ficha: (nombre: String, icono: Dibujo, detalle: String) {
        switch self {
        case .inicio: ("Inicio", .inicio, "Resumen de tu espacio")
        case .studio: ("Studio", .studio, "Edita tus proyectos")
        case .termux: ("Termux", .termux, "Terminal y permisos de las IA")
        case .grupos: ("Grupos", .grupos, "Espacios compartidos y chat")
        case .mas: ("Más", .mas, "Todas las secciones")
        case .store: ("Store", .store, "Páginas, juegos y programas")
        case .extensiones: ("Extensiones", .pieza, "Agregados para tu IceGloo")
        case .chat: ("Chat IA", .chat, "Habla con tu equipo de IA")
        case .conectores: ("Conectores", .conectores, "Conecta Claude, Gemini y más")
        case .colaborar: ("Colaborar", .colaborar, "Proyectos Team")
        case .biblioteca: ("Biblioteca", .biblioteca, "Analíticas, historial y piezas")
        case .novedades: ("Novedades", .novedades, "Qué ha cambiado")
        case .planes: ("Planes", .planes, "Creador, Equipo y Dev")
        case .ajustes: ("Ajustes", .ajustes, "Cuenta, seguridad y aspecto")
        case .admin: ("Administración", .admin, "Moderación y registro")
        }
    }
    var nombre: String { ficha.nombre }; var icono: Dibujo { ficha.icono }
    static let principales: [Ruta] = [.inicio, .studio, .termux, .grupos, .mas]
    /// Lo que vive entero en el servidor.
    static let conRed: Set<Ruta> = [.termux, .grupos, .chat, .conectores, .colaborar, .biblioteca, .admin]
}

/// Dónde está la persona dentro de la app y qué tiene abierto.
@MainActor @Observable final class Mando {
    let modelo: Modelo
    private(set) var camino: [Ruta] = [.inicio]
    var buscando = false
    var avisos = false
    /// Una extensión pedida desde su icono, hasta que se pueda abrir.
    private var pendiente: String?
    init(_ m: Modelo) { modelo = m }
    var ruta: Ruta { camino.last ?? .inicio }
    func ir(_ r: Ruta) {
        buscando = false; avisos = false
        if r == ruta || r == .admin && modelo.cuenta?.admin != true { return }
        // Las pestañas de abajo no se acumulan: «volver» lleva a Inicio.
        camino = r == .inicio ? [r] : Ruta.principales.contains(r) ? [.inicio, r] : camino.filter { $0 != r } + [r]
    }
    func volver() { if camino.count > 1 { camino.removeLast() } }
    func alPrincipio() { camino = [.inicio]; buscando = false; avisos = false; Ventanas.cerrarTodas() }
    func buscar() { avisos = false; buscando = true }
    func abrirProyecto(_ id: String) { ir(.studio); modelo.secciones?.taller.abrir(id) }
    func ver(_ p: EnVisor) { let m = modelo; Ventanas.abrir("pagina", p.titulo.isEmpty ? "IceGloo" : p.titulo) { cerrar in ConTema(apariencia: m.apariencia, aspecto: m.secciones?.extensiones.aspecto) { Visor(pagina: p, cerrar: cerrar).environment(\.sinRed, m.sinRed) } } }
    func abrir(_ e: Agregado) { abrirExtension(e.id, e.name) }
    private func abrirExtension(_ id: String, _ nombre: String) {
        guard let x = modelo.secciones?.extensiones else { return }; buscando = false; let m = modelo
        Ventanas.abrir("ext-" + id, nombre) { cerrar in ConTema(apariencia: m.apariencia, aspecto: nil) { ExtensionSola(x: x, id: id, cerrar: cerrar).environment(\.sinRed, m.sinRed) } }
    }
    func recibir(_ u: URL) { let t = u.absoluteString; if let id = Logica.extensionDeEnlace(t) { pendiente = id; abrirPendiente() } else { Task { await modelo.recibir(t) } } }
    func abrirPendiente() { if modelo.fase == .dentro, let id = pendiente { pendiente = nil; abrirExtension(id, modelo.secciones?.extensiones.todas.first { $0.id == id }?.name ?? "Extensión") } }
}

struct Raiz: View {
    let mando: Mando
    @Environment(\.scenePhase) private var escena
    var body: some View {
        let m = mando.modelo
        ConTema(apariencia: m.apariencia, aspecto: m.fase == .dentro ? m.secciones?.extensiones.aspecto : nil) {
            ZStack {
                switch m.fase {
                case .cargando: Cargando()
                case .fuera: Acceso(m: m)
                case .codigo: PideCodigo(m: m)
                case .sinRed: SinRedPantalla(m: m)
                case .dentro: Dentro(mando: mando)
                }
            }.transition(.opacity).animation(.easeOut(duration: 0.2), value: m.fase).environment(\.sinRed, m.sinRed)
        }.environment(mando).onOpenURL { mando.recibir($0) }
            .task { await m.empezar(); await m.mirarVersion(Equipo.version) }
            .onChange(of: m.fase) { if m.fase == .dentro { mando.abrirPendiente() } else if m.fase == .fuera { mando.alPrincipio() } }
            .onChange(of: m.ficha) { if m.ficha != nil && m.fase == .dentro { mando.ir(.store) } }
            .onChange(of: escena) { if escena == .background, let t = m.secciones?.taller { guardar(t) } }
            #if os(macOS)
            .onAppear { Delegado.alCerrar = { await m.secciones?.taller.guardar() } }
            #endif
    }
    private func guardar(_ t: Taller) {
        #if os(iOS)
        // iOS da unos segundos para terminar de subirlo.
        let id = UIApplication.shared.beginBackgroundTask(); Task { await t.guardar(); UIApplication.shared.endBackgroundTask(id) }
        #else
        Task { await t.guardar() }
        #endif
    }
}

/// Cabecera, contenido y navegación: barra de abajo en el iPhone, lateral en el Mac y el iPad.
struct Dentro: View {
    @Bindable var mando: Mando
    @Environment(\.colores) private var c
    var body: some View {
        let m = mando.modelo
        GeometryReader { g in
            let ancho = g.size.width >= 700
            HStack(spacing: 0) {
                if ancho { Lateral(mando: mando, estrecho: g.size.width < 980) }
                VStack(spacing: 0) {
                    cabecera(ancho)
                    Raya()
                    if m.sinRed { tira }
                    ZStack { contenido.id(mando.ruta).transition(.opacity) }.frame(maxWidth: .infinity, maxHeight: .infinity).animation(.easeOut(duration: 0.16), value: mando.ruta)
                    if !ancho { BarraFoco(ruta: mando.ruta) { mando.ir($0) } }
                }.background { Fondo() }
            }.environment(\.ancho, ancho)
        }
        #if os(macOS)
        .ignoresSafeArea(edges: .top)
        #endif
        .hoja($mando.buscando) { Buscador() }.hoja($mando.avisos, ancho: 460) { Avisos() }
        .cadaTanto(30, alPrincipio: false) { await m.refrescar() }
        .task(id: mando.ruta) { if mando.ruta == .ajustes { await m.cargarSeguridad() } }
        .task { if m.ficha != nil { mando.ir(.store) } }
        .animation(.easeOut(duration: 0.2), value: m.sinRed)
    }
    private func cabecera(_ ancho: Bool) -> some View {
        let m = mando.modelo, principal = Ruta.principales.contains(mando.ruta), hay = m.versionNueva != nil || (m.resumen.map { !$0.comandos.isEmpty || $0.invitaciones > 0 } ?? false)
        return HStack(spacing: 2) {
            if ancho { T(mando.ruta.nombre, .seccion, lineas: 1).padding(.leading, 20) }
            else if principal { Marca().padding(.trailing, 10).padding(.leading, 12); VStack(alignment: .leading, spacing: 0) { T("IceGloo", .seccion, lineas: 1); T("v" + Equipo.version, .etiqueta, c.suave, lineas: 1) } }
            else { BotonIcono(.atras, "Volver") { mando.volver() }; T(mando.ruta.nombre, .seccion, lineas: 1) }
            Spacer(minLength: 8)
            if ancho {
                Button { mando.buscar() } label: { HStack(spacing: 9) { Icono(.buscar, 16, c.suave); T("Buscar", .menor, c.suave).frame(maxWidth: .infinity, alignment: .leading); T("⌘K", .etiqueta, c.suave) }.padding(.horizontal, 12).frame(width: 220, height: 36).background(c.campo, in: redondoMenor).overlay { redondoMenor.strokeBorder(c.linea) }.contentShape(redondoMenor) }.buttonStyle(.plain).accessibilityLabel("Buscar secciones y proyectos").padding(.trailing, 6)
            } else { BotonIcono(.buscar, "Buscar") { mando.buscar() } }
            BotonIcono(.aviso, hay ? "Avisos, hay pendientes" : "Avisos", aviso: hay) { mando.avisos = true }
            Button { mando.ir(.ajustes) } label: { Avatar(m.cuenta?.nombre ?? "", m.cuenta?.foto, 34).padding(5) }.buttonStyle(Encima(forma: AnyShape(Circle()))).accessibilityLabel("Tu cuenta")
        }.padding(.horizontal, 6).frame(height: 58)
    }
    private var tira: some View {
        HStack(spacing: 10) { Icono(.sinRed, 18, c.ambar); T("Sin conexión. Sigue en Studio y en lo que ya habías abierto.", .etiqueta).frame(maxWidth: .infinity, alignment: .leading); Enlace(mando.modelo.reconectando ? "Probando…" : "Reintentar") { Task { await mando.modelo.reconectar() } } }.padding(.leading, 16).padding(.trailing, 8).background(c.ambar.opacity(0.12))
    }
    @ViewBuilder private var contenido: some View {
        let m = mando.modelo
        if m.sinRed && Ruta.conRed.contains(mando.ruta) { VStack { Vacio(.sinRed, "\(mando.ruta.nombre) necesita conexión", "Volverá sola cuando tengas internet. Mientras, puedes seguir en Studio, en tus extensiones y en las páginas que ya habías abierto."); Spacer() }.padding(16).enAncho() }
        else if let s = m.secciones {
            switch mando.ruta {
            case .inicio: Inicio(m: m)
            case .mas: Mas(m: m)
            case .planes: Planes()
            case .novedades: Novedades()
            case .ajustes: Ajustes(m: m)
            case .studio: Studio(t: s.taller, todas: s.extensiones, admin: m.cuenta?.admin == true, crea: m.cuenta?.crea == true)
            case .store: Store(t: s.tienda, x: s.extensiones, m: m)
            case .extensiones: PantallaExtensiones(x: s.extensiones, admin: m.cuenta?.admin == true, crea: m.cuenta?.crea == true)
            case .biblioteca: PantallaBiblioteca(b: s.biblioteca)
            case .grupos: PantallaGrupos(g: s.grupos)
            case .chat: ChatIA(e: s.equipo, t: s.termux)
            case .colaborar: PantallaColaborar(k: s.colaborar)
            case .conectores: PantallaConectores(k: s.conectores)
            case .termux: PantallaTermux(t: s.termux)
            case .admin: PantallaAdmin(a: s.admin)
            }
        }
    }
}

/// La barra de abajo, con un haz de luz sobre la elegida.
struct BarraFoco: View {
    let ruta: Ruta; let ir: (Ruta) -> Void
    @Environment(\.colores) private var c
    @Namespace private var haz
    var body: some View {
        let puesta = Ruta.principales.contains(ruta) ? ruta : .mas
        HStack(spacing: 0) {
            ForEach(Ruta.principales) { r in let si = r == puesta
                Button { ir(r) } label: {
                    VStack(spacing: 3) { Icono(r.icono, 22, si ? c.acento : c.suave); T(r.nombre, .etiqueta, si ? c.acento : c.suave, lineas: 1) }.frame(maxWidth: .infinity, minHeight: 58)
                        .background { if si { ZStack(alignment: .top) { RadialGradient(colors: [c.relleno.opacity(0.28 * c.brillo), .clear], center: .top, startRadius: 0, endRadius: 46); Capsule().fill(c.acento).frame(width: 34, height: 3).shadow(color: c.relleno.opacity(c.brillo), radius: 6) }.matchedGeometryEffect(id: "haz", in: haz) } }.contentShape(Rectangle())
                }.buttonStyle(.plain).accessibilityAddTraits(si ? .isSelected : [])
            }
        }.padding(.horizontal, 6).background(c.panel.ignoresSafeArea(edges: .bottom)).overlay(alignment: .top) { Raya() }.animation(.spring(duration: 0.35), value: puesta)
    }
}

/// La barra lateral del Mac y el iPad. Las secciones de las extensiones van junto a «Extensiones».
struct Lateral: View {
    let mando: Mando; let estrecho: Bool
    @Environment(\.colores) private var c
    @Namespace private var luz
    var body: some View {
        let m = mando.modelo
        VStack(spacing: 0) {
            HStack(spacing: 11) { Marca(lado: 34); if !estrecho { VStack(alignment: .leading, spacing: 0) { T("IceGloo", .seccion); T("v" + Equipo.version, .etiqueta, c.suave, lineas: 1) }; Spacer() } }.padding(.horizontal, estrecho ? 0 : 18).frame(height: 58)
                #if os(macOS)
                .padding(.top, 28)
                #endif
            ScrollView {
                VStack(spacing: 4) {
                    ForEach(Ruta.allCases.filter { $0 != .mas && ($0 != .admin || m.cuenta?.admin == true) }) { r in
                        fila(r.nombre, r.icono, r == mando.ruta || mando.ruta == .mas && r == .inicio, r == .termux ? m.resumen?.comandos.count ?? 0 : r == .grupos ? m.resumen?.invitaciones ?? 0 : 0) { mando.ir(r) }
                        if r == .extensiones { ForEach(m.secciones?.extensiones.conSeccion ?? []) { e in fila(e.name, .pieza, false, 0) { mando.abrir(e) } } }
                    }
                }.padding(.horizontal, 10).padding(.top, 6).padding(.bottom, 16)
            }
        }.frame(width: estrecho ? 78 : 236).background(c.oscuro ? c.panel.opacity(0.75) : c.panel).background(c.fondo).overlay(alignment: .trailing) { c.linea.frame(width: 1) }.animation(.spring(duration: 0.3), value: mando.ruta)
    }
    private func fila(_ nombre: String, _ icono: Dibujo, _ si: Bool, _ cuenta: Int, _ abrir: @escaping () -> Void) -> some View {
        Button(action: abrir) {
            HStack(spacing: 12) { Icono(icono, 19, si ? c.acento : c.suave); if !estrecho { T(nombre, si ? .fuerte : .cuerpo, si ? c.texto : c.suave, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if cuenta > 0 { T("\(cuenta)", .etiqueta, c.sobreRelleno).padding(.horizontal, 7).background(c.relleno, in: Capsule()) } } }.padding(.horizontal, 12).frame(maxWidth: .infinity, minHeight: 38)
                .background { if si { redondoMenor.fill(c.relleno.opacity(0.13)).overlay { redondoMenor.strokeBorder(c.acento.opacity(0.45)) }.matchedGeometryEffect(id: "luz", in: luz) } }
        }.buttonStyle(Encima()).accessibilityLabel(nombre + (cuenta > 0 ? ", \(cuenta) pendientes" : "")).accessibilityAddTraits(si ? .isSelected : []).help(nombre)
    }
}
