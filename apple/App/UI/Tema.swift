import CoreText
import SwiftUI

extension Color { init(hex: UInt32, _ opaco: Double = 1) { self.init(.sRGB, red: Double(hex >> 16 & 0xFF) / 255, green: Double(hex >> 8 & 0xFF) / 255, blue: Double(hex & 0xFF) / 255, opacity: opaco) } }

/// Colores de la app, los mismos que en Android y Windows. Para cambiar el aspecto, empieza por aquí.
struct Colores: Equatable {
    var base: [String: UInt32]; var rejilla: Color; var morado: Color; var verde: Color; var ambar: Color; var peligro: Color; var brillo: Double; var oscuro: Bool
    private func n(_ k: String) -> Color { Color(hex: base[k] ?? 0) }
    var fondo: Color { n("fondo") }; var panel: Color { n("panel") }; var panelAlto: Color { n("panelAlto") }; var campo: Color { n("campo") }; var linea: Color { n("linea") }
    var texto: Color { n("texto") }; var suave: Color { n("suave") }; var acento: Color { n("acento") }; var relleno: Color { n("relleno") }; var sobreRelleno: Color { n("sobreRelleno") }
    /// Los colores de una extensión. Los de avisos y errores no cambian.
    func con(_ p: Paleta?) -> Colores { guard let p else { return self }; var c = self; c.base = p.colores; c.brillo = p.brillo; return c }
    /// Lo que recibe una extensión para parecerse a la app.
    var paraWeb: [String: Json] { base.mapValues { .texto(String(format: "#%06X", $0)) } }

    static let noche = Colores(base: ["fondo": 0x08090B, "panel": 0x121419, "panelAlto": 0x1A1D24, "campo": 0x0D0F13, "linea": 0x262A33, "texto": 0xF3F6FC, "suave": 0x9AA3B2, "acento": 0x45C2FB, "relleno": 0x38BDF8, "sobreRelleno": 0x04121C],
        rejilla: Color(hex: 0xFFFFFF, 0.04), morado: Color(hex: 0xC49BFF), verde: Color(hex: 0x4ADE80), ambar: Color(hex: 0xF5B842), peligro: Color(hex: 0xFF7B8A), brillo: 1, oscuro: true)
    static let dia = Colores(base: ["fondo": 0xF3F6FA, "panel": 0xFFFFFF, "panelAlto": 0xEEF2F7, "campo": 0xF8FAFC, "linea": 0xD5DDE7, "texto": 0x101828, "suave": 0x55606F, "acento": 0x0369A1, "relleno": 0x0284C7, "sobreRelleno": 0xFFFFFF],
        rejilla: Color(hex: 0x0F172A, 0.04), morado: Color(hex: 0x6D3BBF), verde: Color(hex: 0x147A3D), ambar: Color(hex: 0x92600A), peligro: Color(hex: 0xC2334D), brillo: 0.45, oscuro: false)
}
private struct ClaveColores: EnvironmentKey { static let defaultValue = Colores.noche }
private struct ClaveAncho: EnvironmentKey { static let defaultValue = false }
extension EnvironmentValues {
    var colores: Colores { get { self[ClaveColores.self] } set { self[ClaveColores.self] = newValue } }
    /// Hay sitio para la barra lateral: Mac y iPad.
    var ancho: Bool { get { self[ClaveAncho.self] } set { self[ClaveAncho.self] = newValue } }
}

struct Letra: Equatable {
    var peso: String; var tamano: CGFloat; var alto: CGFloat; var espacio: CGFloat = 0; var relativo: Font.TextStyle = .body; var maquina = false
    static let portada = Letra(peso: "Bold", tamano: 38, alto: 44, espacio: -1, relativo: .largeTitle), titulo = Letra(peso: "Bold", tamano: 25, alto: 31, espacio: -0.4, relativo: .title), cifra = Letra(peso: "Bold", tamano: 28, alto: 34, espacio: -0.5, relativo: .title)
    static let seccion = Letra(peso: "SemiBold", tamano: 17, alto: 23, espacio: -0.1, relativo: .headline), fuerte = Letra(peso: "SemiBold", tamano: 15, alto: 21), cuerpo = Letra(peso: "Regular", tamano: 15, alto: 22), menor = Letra(peso: "Regular", tamano: 13, alto: 18, relativo: .footnote), etiqueta = Letra(peso: "Medium", tamano: 12, alto: 16, relativo: .caption)
    var codigo: Letra { var l = self; l.maquina = true; return l }
    func con(_ p: String) -> Letra { var l = self; l.peso = p; return l }
    var fuente: Font { maquina ? .system(relativo, design: .monospaced).weight(.regular) : .custom("IceGlooInter\(peso)-Regular", size: tamano, relativeTo: relativo) }

    /// Se llama una vez al abrir la app.
    static func cargar() { for u in Bundle.main.urls(forResourcesWithExtension: "ttf", subdirectory: nil) ?? [] { CTFontManagerRegisterFontsForURL(u as CFURL, .process, nil) } }
}
extension View {
    func letra(_ l: Letra) -> some View { font(l.maquina ? .system(size: l.tamano, design: .monospaced) : l.fuente).tracking(l.espacio).lineSpacing(max(0, l.alto - l.tamano * 1.21)) }
}
/// Un texto con su letra y su color.
struct T: View {
    let texto: String; var l: Letra; var color: Color?; var lineas: Int?
    @Environment(\.colores) private var c
    init(_ t: String, _ l: Letra = .cuerpo, _ color: Color? = nil, lineas: Int? = nil) { texto = t; self.l = l; self.color = color; self.lineas = lineas }
    var body: some View { Text(verbatim: texto).letra(l).foregroundStyle(color ?? c.texto).lineLimit(lineas).fixedSize(horizontal: false, vertical: true) }
}

struct ConTema<V: View>: View {
    let apariencia: Apariencia; let aspecto: Aspecto?; @ViewBuilder let dentro: () -> V
    @Environment(\.colorScheme) private var sistema
    private var oscuro: Bool { apariencia == .sistema ? sistema == .dark : apariencia == .oscuro }
    var body: some View {
        let c = oscuro ? Colores.noche.con(aspecto?.oscuro) : Colores.dia.con(aspecto?.claro)
        dentro().environment(\.colores, c).tint(c.acento).foregroundStyle(c.texto).preferredColorScheme(apariencia == .sistema ? nil : oscuro ? .dark : .light)
    }
}
