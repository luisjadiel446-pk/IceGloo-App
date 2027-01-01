import SwiftUI

let redondo = RoundedRectangle(cornerRadius: 14, style: .continuous), redondoMenor = RoundedRectangle(cornerRadius: 10, style: .continuous)

/// Fondo con rejilla fina y un halo arriba.
struct Fondo: View {
    var halo = UnitPoint(x: 0.85, y: 0)
    @Environment(\.colores) private var c
    var body: some View {
        Canvas { g, t in
            var r = Path(); for x in stride(from: 32.0, to: t.width, by: 32) { r.move(to: CGPoint(x: x, y: 0)); r.addLine(to: CGPoint(x: x, y: t.height)) }
            for y in stride(from: 32.0, to: t.height, by: 32) { r.move(to: CGPoint(x: 0, y: y)); r.addLine(to: CGPoint(x: t.width, y: y)) }
            g.stroke(r, with: .color(c.rejilla), lineWidth: 0.5)
            g.fill(Path(CGRect(origin: .zero, size: t)), with: .radialGradient(Gradient(colors: [c.relleno.opacity(0.16 * c.brillo), .clear]), center: CGPoint(x: t.width * halo.x, y: t.height * halo.y), startRadius: 0, endRadius: max(t.width, t.height) * 0.5))
        }.background(c.fondo).ignoresSafeArea().accessibilityHidden(true)
    }
}

/// Aspecto de tarjeta. Con «luz» lleva el borde luminoso.
private struct ConTarjeta: ViewModifier {
    var brillo: Double; var relleno: CGFloat
    @Environment(\.colores) private var c
    func body(content: Content) -> some View {
        content.padding(relleno).frame(maxWidth: .infinity, alignment: .leading)
            .background { c.panel; if brillo > 0 { GeometryReader { g in RadialGradient(colors: [c.relleno.opacity(0.22 * brillo), .clear], center: UnitPoint(x: 0.15, y: 0), startRadius: 0, endRadius: max(1, g.size.width)) } } }
            .clipShape(redondo).overlay { redondo.strokeBorder(c.linea, lineWidth: 1); if brillo > 0 { redondo.strokeBorder(LinearGradient(colors: [c.acento, c.acento.opacity(0.25), c.acento.opacity(0.8)], startPoint: .topLeading, endPoint: .bottomTrailing), lineWidth: 1.2).opacity(brillo) } }
            .shadow(color: c.relleno.opacity(0.28 * brillo * c.brillo), radius: 12)
    }
}
private struct AlPulsarTarjeta: ButtonStyle {
    var luz: Bool; var relleno: CGFloat
    @Environment(\.accessibilityReduceMotion) private var quieto
    @State private var encima = false
    func makeBody(configuration x: Configuration) -> some View {
        x.label.modifier(ConTarjeta(brillo: x.isPressed ? 1 : encima ? 0.85 : luz ? 0.7 : 0, relleno: relleno)).contentShape(redondo).scaleEffect(x.isPressed && !quieto ? 0.985 : 1)
            .animation(.easeOut(duration: 0.16), value: x.isPressed).animation(.easeOut(duration: 0.16), value: encima).onHover { encima = $0 }
    }
}
struct Tarjeta<V: View>: View {
    var luz = false; var relleno: CGFloat = 16; var espacio: CGFloat = 0; var alPulsar: (() -> Void)?; @ViewBuilder let dentro: () -> V
    var body: some View {
        let d = VStack(alignment: .leading, spacing: espacio) { dentro() }
        if let alPulsar { Button(action: alPulsar) { d }.buttonStyle(AlPulsarTarjeta(luz: luz, relleno: relleno)) } else { d.modifier(ConTarjeta(brillo: luz ? 0.7 : 0, relleno: relleno)) }
    }
}

enum Tono { case principal, borde, peligro }
struct EstiloBoton: ButtonStyle {
    var tono = Tono.principal
    @Environment(\.colores) private var c
    @Environment(\.isEnabled) private var activo
    @Environment(\.accessibilityReduceMotion) private var quieto
    @State private var encima = false
    func makeBody(configuration x: Configuration) -> some View {
        let fondo = tono == .principal ? c.relleno : tono == .borde ? c.panelAlto : c.peligro.opacity(0.10)
        x.label.padding(.horizontal, 16).padding(.vertical, 10).frame(minHeight: 46).background(fondo).overlay { if encima && activo { c.texto.opacity(0.06) } }.clipShape(redondoMenor)
            .overlay { if tono != .principal { redondoMenor.strokeBorder(tono == .peligro ? c.peligro.opacity(0.5) : c.linea) } }
            .shadow(color: tono == .principal && activo ? c.relleno.opacity(0.35 * c.brillo) : .clear, radius: 8).contentShape(redondoMenor)
            .scaleEffect(x.isPressed && !quieto ? 0.97 : 1).animation(.easeOut(duration: 0.12), value: x.isPressed).onHover { encima = $0 }
    }
}
struct Boton: View {
    let texto: String; var tono = Tono.principal; var icono: Dibujo?; var activo = true; var ocupado = false; var lleno = false; let alPulsar: () -> Void
    @Environment(\.colores) private var c
    init(_ t: String, _ tono: Tono = .principal, icono: Dibujo? = nil, activo: Bool = true, ocupado: Bool = false, lleno: Bool = false, alPulsar: @escaping () -> Void) { texto = t; self.tono = tono; self.icono = icono; self.activo = activo; self.ocupado = ocupado; self.lleno = lleno; self.alPulsar = alPulsar }
    var body: some View {
        let frente = tono == .principal ? c.sobreRelleno : tono == .borde ? c.texto : c.peligro
        Button(action: alPulsar) {
            HStack(spacing: 8) {
                if ocupado { ProgressView().controlSize(.small).tint(frente) } else if let icono { Icono(icono, 18, frente) }
                Text(verbatim: ocupado ? "Un momento…" : texto).letra(.fuerte).foregroundStyle(frente).multilineTextAlignment(.center)
            }.frame(maxWidth: lleno ? .infinity : nil)
        }.buttonStyle(EstiloBoton(tono: tono)).disabled(!activo || ocupado).opacity(activo || ocupado ? 1 : 0.5)
    }
}
struct BotonIcono: View {
    let icono: Dibujo; let descripcion: String; var aviso = false; var lado: CGFloat = 44; let alPulsar: () -> Void
    @Environment(\.colores) private var c
    init(_ i: Dibujo, _ d: String, aviso: Bool = false, lado: CGFloat = 44, alPulsar: @escaping () -> Void) { icono = i; descripcion = d; self.aviso = aviso; self.lado = lado; self.alPulsar = alPulsar }
    var body: some View {
        Button(action: alPulsar) { CaraIcono(icono: icono, lado: lado, aviso: aviso) }.buttonStyle(Encima(forma: AnyShape(Circle()))).accessibilityLabel(descripcion).help(descripcion)
    }
}
struct CaraIcono: View {
    let icono: Dibujo; var lado: CGFloat = 44; var aviso = false
    @Environment(\.colores) private var c
    var body: some View { Icono(icono, 21).frame(width: lado, height: lado).overlay(alignment: .topTrailing) { if aviso { Circle().fill(c.relleno).frame(width: 8, height: 8).padding(11) } } }
}
/// Se aclara al pasar el ratón o al pulsar.
struct Encima: ButtonStyle {
    var forma = AnyShape(redondoMenor)
    @Environment(\.colores) private var c
    @State private var encima = false
    func makeBody(configuration x: Configuration) -> some View { x.label.background(c.texto.opacity(x.isPressed ? 0.10 : encima ? 0.05 : 0)).clipShape(forma).contentShape(forma).onHover { encima = $0 } }
}
struct Enlace: View {
    let texto: String; let alPulsar: () -> Void
    @Environment(\.colores) private var c
    init(_ t: String, alPulsar: @escaping () -> Void) { texto = t; self.alPulsar = alPulsar }
    var body: some View { Button(action: alPulsar) { T(texto, .menor.con("SemiBold"), c.acento).padding(.horizontal, 6).frame(minHeight: 40) }.buttonStyle(Encima()) }
}

enum Teclado { case normal, correo, usuario, codigo, enlace, clave, claveNueva }
extension View {
    @ViewBuilder func teclado(_ t: Teclado) -> some View {
        #if os(iOS)
        switch t {
        case .normal: self
        case .correo: keyboardType(.emailAddress).textInputAutocapitalization(.never).autocorrectionDisabled().textContentType(.username)
        case .usuario: textInputAutocapitalization(.never).autocorrectionDisabled()
        case .codigo: keyboardType(.numberPad).textContentType(.oneTimeCode)
        case .enlace: keyboardType(.URL).textInputAutocapitalization(.never).autocorrectionDisabled()
        case .clave: textInputAutocapitalization(.never).autocorrectionDisabled().textContentType(.password)
        case .claveNueva: textInputAutocapitalization(.never).autocorrectionDisabled().textContentType(.newPassword)
        }
        #else
        switch t {
        case .normal: self
        case .correo: autocorrectionDisabled().textContentType(.username)
        case .clave: autocorrectionDisabled().textContentType(.password)
        default: autocorrectionDisabled()
        }
        #endif
    }
}
struct Campo: View {
    let etiqueta: String; @Binding var valor: String; var pista = ""; var clave = false; var teclado = Teclado.normal; var lineas = 1; var alTerminar: (() -> Void)?
    @Environment(\.colores) private var c
    @FocusState private var dentro: Bool
    @State private var visible = false
    init(_ e: String, _ v: Binding<String>, pista: String = "", clave: Bool = false, teclado: Teclado = .normal, lineas: Int = 1, alTerminar: (() -> Void)? = nil) { etiqueta = e; _valor = v; self.pista = pista; self.clave = clave; self.teclado = teclado; self.lineas = lineas; self.alTerminar = alTerminar }
    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            T(etiqueta, .menor).accessibilityHidden(true)
            HStack(spacing: 0) {
                let p = Text(verbatim: pista).foregroundStyle(c.suave)
                Group { if clave && !visible { SecureField("", text: $valor, prompt: p) } else if lineas > 1 { TextField("", text: $valor, prompt: p, axis: .vertical).lineLimit(lineas...(lineas + 3)) } else { TextField("", text: $valor, prompt: p) } }
                    .textFieldStyle(.plain).letra(.cuerpo).foregroundStyle(c.texto).focused($dentro).teclado(clave && teclado == .normal ? .clave : teclado).onSubmit { alTerminar?() }.accessibilityLabel(etiqueta).padding(.vertical, 12)
                if clave { BotonIcono(visible ? .ojoNo : .ojo, visible ? "Ocultar contraseña" : "Mostrar contraseña") { visible.toggle() } }
            }.padding(.leading, 14).padding(.trailing, clave ? 2 : 14).frame(minHeight: 48).background(c.campo).clipShape(redondoMenor).overlay { redondoMenor.strokeBorder(dentro ? c.acento : c.linea) }
                .shadow(color: dentro ? c.relleno.opacity(0.3 * c.brillo) : .clear, radius: 5).contentShape(redondoMenor).onTapGesture { dentro = true }.animation(.easeOut(duration: 0.15), value: dentro)
        }
    }
}

/// Etiqueta pequeña con borde: «Team», «En línea»…
struct Chapa: View {
    let texto: String; var color: Color?
    @Environment(\.colores) private var c
    init(_ t: String, _ color: Color? = nil) { texto = t; self.color = color }
    var body: some View { let k = color ?? c.acento; T(texto, .etiqueta, k, lineas: 1).padding(.horizontal, 9).padding(.vertical, 3).background(k.opacity(0.12), in: Capsule()).overlay { Capsule().strokeBorder(k.opacity(0.45)) } }
}
struct AvisoLinea: View {
    let aviso: Aviso?
    @Environment(\.colores) private var c
    init(_ a: Aviso?) { aviso = a }
    var body: some View {
        if let aviso {
            let k = aviso.error ? c.peligro : c.acento
            HStack(alignment: .top, spacing: 10) { Icono(aviso.error ? .alerta : .info, 17, k).padding(.top, 1); T(aviso.texto, .menor).frame(maxWidth: .infinity, alignment: .leading).textSelection(.enabled) }
                .padding(12).background(k.opacity(0.10), in: redondoMenor).overlay { redondoMenor.strokeBorder(k.opacity(0.35)) }.transition(.opacity)
                .onAppear { AccessibilityNotification.Announcement(aviso.texto).post() }
        }
    }
}

/// Número que cuenta hasta su valor al aparecer.
struct CifraAnimada: View {
    let valor: Int
    @Environment(\.accessibilityReduceMotion) private var quieto
    @State private var visto = 0
    var body: some View { Cuenta(v: Double(visto)).accessibilityLabel(Logica.numero(valor)).onAppear { poner() }.onChange(of: valor) { poner() } }
    private func poner() { if quieto { visto = valor } else { withAnimation(.easeOut(duration: 0.7)) { visto = valor } } }
    private struct Cuenta: View, Animatable { var v: Double; var animatableData: Double { get { v } set { v = newValue } }; var body: some View { T(Logica.numero(Int(v.rounded())), .cifra, lineas: 1).monospacedDigit() } }
}
/// Línea de actividad, que se dibuja de izquierda a derecha.
struct Grafica: View {
    let valores: [Int]; let descripcion: String
    @Environment(\.colores) private var c
    @Environment(\.accessibilityReduceMotion) private var quieto
    @State private var avance = 0.0
    private struct Forma: Shape {
        var v: [Int]; var area: Bool
        func path(in r: CGRect) -> Path {
            if v.count < 2 { return Path() }; let alto = CGFloat(max(1, v.max()!))
            func p(_ i: Int) -> CGPoint { CGPoint(x: r.width * CGFloat(i) / CGFloat(v.count - 1), y: r.height - 3 - (r.height - 6) * CGFloat(v[i]) / alto) }
            var l = Path(); l.move(to: p(0)); for i in 1..<v.count { let a = p(i - 1), b = p(i), m = (a.x + b.x) / 2; l.addCurve(to: b, control1: CGPoint(x: m, y: a.y), control2: CGPoint(x: m, y: b.y)) }
            if area { l.addLine(to: CGPoint(x: r.width, y: r.height)); l.addLine(to: CGPoint(x: 0, y: r.height)); l.closeSubpath() }
            return l
        }
    }
    var body: some View {
        ZStack { Forma(v: valores, area: true).fill(LinearGradient(colors: [c.relleno.opacity(0.28), .clear], startPoint: .top, endPoint: .bottom)); Forma(v: valores, area: false).stroke(c.acento, style: StrokeStyle(lineWidth: 2, lineCap: .round)) }
            .mask(alignment: .leading) { GeometryReader { g in Rectangle().frame(width: g.size.width * avance) } }
            .accessibilityElement().accessibilityLabel(descripcion).onAppear { if quieto { avance = 1 } else { withAnimation(.easeOut(duration: 0.9)) { avance = 1 } } }
    }
}
struct Barra: View {
    let parte: Double; var color: Color?
    @Environment(\.colores) private var c
    var body: some View { GeometryReader { g in Capsule().fill(c.linea).overlay(alignment: .leading) { Capsule().fill(color ?? c.relleno).frame(width: g.size.width * min(1, max(0, parte))) } }.frame(height: 6).clipShape(Capsule()).accessibilityHidden(true) }
}
struct Interruptor: View {
    let titulo: String; var detalle = ""; var habilitado = true; let activo: Bool; let alCambiar: (Bool) -> Void
    @Environment(\.colores) private var c
    var body: some View {
        Toggle(isOn: Binding(get: { activo }, set: alCambiar)) { VStack(alignment: .leading, spacing: 1) { T(titulo, .fuerte); if !detalle.isEmpty { T(detalle, .menor, c.suave) } }.frame(maxWidth: .infinity, alignment: .leading) }.toggleStyle(.switch).tint(c.relleno).disabled(!habilitado).padding(.vertical, 8)
    }
}
/// Dos o tres opciones; la elegida se desliza.
struct Selector: View {
    let opciones: [String]; let elegida: Int; let alElegir: (Int) -> Void
    @Environment(\.colores) private var c
    @Namespace private var sitio
    init(_ o: [String], _ e: Int, alElegir: @escaping (Int) -> Void) { opciones = o; elegida = e; self.alElegir = alElegir }
    var body: some View {
        HStack(spacing: 0) {
            ForEach(Array(opciones.enumerated()), id: \.offset) { i, t in
                Button { alElegir(i) } label: {
                    T(t, .menor, i == elegida ? c.acento : c.suave).multilineTextAlignment(.center).frame(maxWidth: .infinity, minHeight: 38).padding(.horizontal, 4)
                        .background { if i == elegida { let r = RoundedRectangle(cornerRadius: 7); r.fill(c.relleno.opacity(0.16)).overlay { r.strokeBorder(c.acento.opacity(0.6)) }.matchedGeometryEffect(id: "e", in: sitio) } }.contentShape(Rectangle())
                }.buttonStyle(.plain).accessibilityAddTraits(i == elegida ? .isSelected : [])
            }
        }.padding(4).background(c.campo, in: redondoMenor).overlay { redondoMenor.strokeBorder(c.linea) }.animation(.spring(duration: 0.3), value: elegida)
    }
}
struct Avatar: View {
    let nombre: String; var foto: String?; var lado: CGFloat = 36
    @Environment(\.colores) private var c
    init(_ n: String, _ f: String? = nil, _ l: CGFloat = 36) { nombre = n; foto = f; lado = l }
    var body: some View {
        ZStack { Circle().fill(c.relleno.opacity(0.18)); T(nombre.first.map { String($0).uppercased() } ?? "?", lado > 60 ? .cifra : .fuerte, c.acento); if let u = foto.flatMap(URL.init) { Foto(u) } }
            .frame(width: lado, height: lado).clipShape(Circle()).overlay { Circle().strokeBorder(c.acento.opacity(0.7), lineWidth: 1.5) }.accessibilityHidden(true)
    }
}
/// Una imagen de internet, o nada si no llega.
struct Foto: View { let u: URL; init(_ u: URL) { self.u = u }; var body: some View { AsyncImage(url: u, transaction: Transaction(animation: .easeOut(duration: 0.2))) { if let i = $0.image { i.resizable().scaledToFill() } } } }
struct Titular: View {
    let titulo: String; var detalle: String?
    @Environment(\.colores) private var c
    init(_ t: String, _ d: String? = nil) { titulo = t; detalle = d }
    var body: some View { VStack(alignment: .leading, spacing: 4) { T(titulo, .titulo).accessibilityAddTraits(.isHeader); if let detalle { T(detalle, .cuerpo, c.suave) } } }
}
struct TituloSeccion: View {
    let texto: String; var icono: Dibujo?
    @Environment(\.colores) private var c
    init(_ t: String, _ i: Dibujo? = nil) { texto = t; icono = i }
    var body: some View { HStack(spacing: 9) { if let icono { Icono(icono, 19, c.suave) }; T(texto, .seccion).accessibilityAddTraits(.isHeader) } }
}
struct Raya: View { @Environment(\.colores) private var c; var body: some View { c.linea.frame(height: 1).accessibilityHidden(true) } }
/// Una fila con icono, dos líneas y algo al final.
struct Fila<V: View>: View {
    var icono: Dibujo?; let titulo: String; var detalle: String?; var color: Color?; @ViewBuilder var final: () -> V
    @Environment(\.colores) private var c
    var body: some View { HStack(spacing: 12) { if let icono { Icono(icono, 20, color ?? c.acento) }; VStack(alignment: .leading, spacing: 1) { T(titulo, .fuerte); if let detalle { T(detalle, .menor, c.suave) } }.frame(maxWidth: .infinity, alignment: .leading); final() } }
}
extension Fila where V == EmptyView { init(icono: Dibujo? = nil, titulo: String, detalle: String? = nil, color: Color? = nil) { self.init(icono: icono, titulo: titulo, detalle: detalle, color: color) { EmptyView() } } }
/// Pone las piezas en fila y salta de línea cuando no caben.
struct Flujo: Layout {
    var espacio: CGFloat = 8
    private func sitios(_ ancho: CGFloat, _ s: Subviews) -> ([CGPoint], CGSize) {
        var p = CGPoint.zero, alto: CGFloat = 0, salen: [CGPoint] = [], maximo: CGFloat = 0
        for v in s { let t = v.sizeThatFits(ProposedViewSize(width: ancho, height: nil)); if p.x > 0 && p.x + t.width > ancho + 0.5 { p = CGPoint(x: 0, y: p.y + alto + espacio); alto = 0 }; salen.append(p); p.x += t.width + espacio; alto = max(alto, t.height); maximo = max(maximo, p.x - espacio) }
        return (salen, CGSize(width: maximo, height: p.y + alto))
    }
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize { sitios(proposal.width ?? .infinity, subviews).1 }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) { for (v, p) in zip(subviews, sitios(b.width, subviews).0) { v.place(at: CGPoint(x: b.minX + p.x, y: b.minY + p.y), proposal: ProposedViewSize(width: min(b.width, v.sizeThatFits(ProposedViewSize(width: b.width, height: nil)).width), height: nil)) } }
}
