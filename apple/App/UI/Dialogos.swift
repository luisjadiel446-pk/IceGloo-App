import SwiftUI

/// Lista estándar de una sección: título, avisos, carga y contenido.
struct Pagina<V: View>: View {
    let s: Seccion?; let titulo: String; var detalle: String?; var recargar = true; @ViewBuilder let dentro: () -> V
    @Environment(\.colores) private var c
    init(_ s: Seccion?, _ t: String, _ d: String? = nil, recargar: Bool = true, @ViewBuilder dentro: @escaping () -> V) { self.s = s; titulo = t; detalle = d; self.recargar = recargar; self.dentro = dentro }
    var body: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 12) {
                HStack(alignment: .top) { Titular(titulo, detalle).frame(maxWidth: .infinity, alignment: .leading); if recargar, let s { BotonIcono(.recargar, "Actualizar") { s.cargar() } } }
                AvisoLinea(s?.aviso)
                if s?.lista ?? true { dentro() } else if s?.cargando == true { HStack(spacing: 10) { ProgressView().controlSize(.small); T("Cargando…", .cuerpo, c.suave) } }
            }.padding(16).enAncho().animation(.easeOut(duration: 0.18), value: s?.aviso)
        }.scrollDismissesKeyboard(.interactively)
    }
}
extension View {
    /// Centrado y sin estirarse de más en pantallas grandes.
    func enAncho(_ maximo: CGFloat = 860) -> some View { frame(maxWidth: maximo).frame(maxWidth: .infinity) }
    /// Repite algo solo mientras la pantalla está a la vista.
    func cadaTanto(_ s: Double, _ clave: some Equatable = 0, alPrincipio: Bool = true, _ hacer: @escaping @MainActor () async -> Void) -> some View { modifier(CadaTanto(s: s, clave: clave, alPrincipio: alPrincipio, hacer: hacer)) }
    func hoja<V: View>(_ abierta: Binding<Bool>, ancho: CGFloat = 520, @ViewBuilder _ dentro: @escaping () -> V) -> some View { sheet(isPresented: abierta) { Hoja(ancho: ancho, dentro: dentro) } }
    func hoja<T: Identifiable, V: View>(_ que: Binding<T?>, ancho: CGFloat = 520, @ViewBuilder _ dentro: @escaping (T) -> V) -> some View { sheet(item: que) { x in Hoja(ancho: ancho) { dentro(x) } } }
    func preguntar(_ p: Binding<Pregunta?>) -> some View {
        alert(p.wrappedValue?.titulo ?? "", isPresented: Binding(get: { p.wrappedValue != nil }, set: { if !$0 { p.wrappedValue = nil } }), presenting: p.wrappedValue) { x in
            Button("Cancelar", role: .cancel) { x.no() }; Button(x.boton, role: x.peligro ? .destructive : nil) { x.si() }
        } message: { Text(verbatim: $0.detalle) }
    }
    func pedir(_ p: Binding<Peticion?>) -> some View { hoja(p, ancho: 420) { Pedir(p: $0) } }
}
private struct CadaTanto<K: Equatable>: ViewModifier {
    let s: Double; let clave: K; let alPrincipio: Bool; let hacer: @MainActor () async -> Void
    @Environment(\.scenePhase) private var fase
    private struct Id: Equatable { var a: Bool; var b: K }
    func body(content: Content) -> some View {
        content.task(id: Id(a: fase != .background, b: clave)) { if fase == .background { return }; if alPrincipio { await hacer() }; while !Task.isCancelled { do { try await Task.sleep(for: .seconds(s)) } catch { return }; await hacer() } }
    }
}
struct Hoja<V: View>: View {
    var ancho: CGFloat = 520; @ViewBuilder let dentro: () -> V
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    var body: some View {
        ScrollView { VStack(alignment: .leading, spacing: 14) { dentro() }.padding(.horizontal, 20).padding(.top, 26).padding(.bottom, 26).frame(maxWidth: .infinity, alignment: .leading) }.scrollDismissesKeyboard(.interactively).background(c.panel)
            .overlay(alignment: .topTrailing) { BotonIcono(.cerrar, "Cerrar", lado: 38) { cerrar() }.keyboardShortcut(.cancelAction).padding(8) }
            #if os(macOS)
            .frame(width: ancho).frame(minHeight: 200, maxHeight: 640).fixedSize(horizontal: false, vertical: true)
            #else
            .presentationDetents([.large]).presentationDragIndicator(.visible)
            #endif
            .foregroundStyle(c.texto)
    }
}
struct Pregunta {
    var titulo: String; var detalle: String; var boton: String; var peligro: Bool; var no: () -> Void; var si: () -> Void
    init(_ titulo: String, _ detalle: String, _ boton: String, peligro: Bool = true, no: @escaping () -> Void = {}, si: @escaping () -> Void) { self.titulo = titulo; self.detalle = detalle; self.boton = boton; self.peligro = peligro; self.no = no; self.si = si }
}
/// Pide un texto. «aceptar» devuelve por qué no vale, o nil si ya está.
struct Peticion: Identifiable {
    var titulo: String; var etiqueta: String; var boton: String; var inicial: String; var detalle: String?; var pista: String; var lineas: Int; var teclado: Teclado; var aceptar: (String) -> String?
    var id: String { titulo }
    init(_ titulo: String, _ etiqueta: String, _ boton: String, inicial: String = "", detalle: String? = nil, pista: String = "", lineas: Int = 1, teclado: Teclado = .normal, aceptar: @escaping (String) -> String?) { self.titulo = titulo; self.etiqueta = etiqueta; self.boton = boton; self.inicial = inicial; self.detalle = detalle; self.pista = pista; self.lineas = lineas; self.teclado = teclado; self.aceptar = aceptar }
}
private struct Pedir: View {
    let p: Peticion
    @State private var texto = ""; @State private var fallo: String?
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    private func listo() { if texto.vacia { fallo = "Escribe algo." } else { fallo = p.aceptar(texto.limpia); if fallo == nil { cerrar() } } }
    var body: some View {
        T(p.titulo, .seccion).padding(.trailing, 36); if let d = p.detalle { T(d, .menor, c.suave) }
        Campo(p.etiqueta, $texto, pista: p.pista, teclado: p.teclado, lineas: p.lineas, alTerminar: listo); AvisoLinea(fallo.map { Aviso($0, error: true) })
        HStack(spacing: 10) { Boton("Cancelar", .borde, lleno: true) { cerrar() }; Boton(p.boton, lleno: true, alPulsar: listo) }.onAppear { texto = p.inicial }
    }
}
struct Opcion: Identifiable { let id = UUID(); var texto: String; var icono: Dibujo?; var peligro = false; var alPulsar: () -> Void; init(_ t: String, _ i: Dibujo? = nil, peligro: Bool = false, _ a: @escaping () -> Void) { texto = t; icono = i; self.peligro = peligro; alPulsar = a } }
struct MenuPuntos: View {
    let descripcion: String; let opciones: [Opcion]; var icono = Dibujo.puntos
    init(_ d: String, _ o: [Opcion], icono: Dibujo = .puntos) { descripcion = d; opciones = o; self.icono = icono }
    var body: some View { if !opciones.isEmpty { Menu { ForEach(opciones) { o in Button(o.texto, role: o.peligro ? .destructive : nil, action: o.alPulsar) } } label: { CaraIcono(icono: icono).contentShape(Circle()).accessibilityElement().accessibilityLabel(descripcion) }.menuStyle(.button).buttonStyle(Encima(forma: AnyShape(Circle()))).menuIndicator(.hidden).fixedSize().accessibilityLabel(descripcion).help(descripcion) } }
}
/// Un campo que se elige de una lista.
struct Elegir<V: Hashable>: View {
    let etiqueta: String; let opciones: [(V, String)]; let elegida: V?; var vacio = "Elige…"; let alElegir: (V) -> Void
    @Environment(\.colores) private var c
    init(_ e: String, _ o: [(V, String)], _ v: V?, vacio: String = "Elige…", alElegir: @escaping (V) -> Void) { etiqueta = e; opciones = o; elegida = v; self.vacio = vacio; self.alElegir = alElegir }
    var body: some View {
        let texto = opciones.first { $0.0 == elegida }?.1
        VStack(alignment: .leading, spacing: 6) {
            if !etiqueta.isEmpty { T(etiqueta, .menor) }
            Menu { ForEach(opciones, id: \.0) { o in Button { alElegir(o.0) } label: { if o.0 == elegida { Label(o.1, systemImage: "checkmark") } else { Text(verbatim: o.1) } } } } label: {
                HStack(spacing: 8) { T(texto ?? vacio, .cuerpo, texto == nil ? c.suave : c.texto, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); Icono(.abajo, 18, c.suave) }.padding(.horizontal, 14).frame(minHeight: 48).background(c.campo, in: redondoMenor).overlay { redondoMenor.strokeBorder(c.linea) }.contentShape(redondoMenor)
            }.menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden).disabled(opciones.isEmpty).accessibilityLabel(etiqueta).accessibilityValue(texto ?? vacio)
        }
    }
}
struct Filtros: View {
    let opciones: [String]; let elegida: Int; let alElegir: (Int) -> Void
    @Environment(\.colores) private var c
    init(_ o: [String], _ e: Int, alElegir: @escaping (Int) -> Void) { opciones = o; elegida = e; self.alElegir = alElegir }
    var body: some View {
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 8) { ForEach(Array(opciones.enumerated()), id: \.offset) { i, t in let si = i == elegida
                Button { alElegir(i) } label: { T(t, .menor, si ? c.acento : c.suave, lineas: 1).padding(.horizontal, 16).frame(minHeight: 38).background(si ? c.relleno.opacity(0.16) : c.panel, in: Capsule()).overlay { Capsule().strokeBorder(si ? c.acento.opacity(0.7) : c.linea) }.contentShape(Capsule()) }.buttonStyle(.plain).accessibilityAddTraits(si ? .isSelected : []) } }.padding(.vertical, 1).padding(.horizontal, 16)
        }.padding(.horizontal, -16)
    }
}
struct Vacio<V: View>: View {
    let icono: Dibujo; let titulo: String; let detalle: String; @ViewBuilder var accion: () -> V
    @Environment(\.colores) private var c
    init(_ i: Dibujo, _ t: String, _ d: String, @ViewBuilder accion: @escaping () -> V) { icono = i; titulo = t; detalle = d; self.accion = accion }
    var body: some View { Tarjeta(relleno: 22) { Icono(icono, 28, c.acento); T(titulo, .fuerte).padding(.top, 10).padding(.bottom, 2); T(detalle, .menor, c.suave); accion().padding(.top, 14) } }
}
extension Vacio where V == EmptyView { init(_ i: Dibujo, _ t: String, _ d: String) { self.init(i, t, d) { EmptyView() } } }
/// Un comando o texto con su botón para copiarlo.
struct Codigo: View {
    let texto: String; var copiar = true
    @Environment(\.colores) private var c
    init(_ t: String, copiar: Bool = true) { texto = t; self.copiar = copiar }
    var body: some View { HStack(spacing: 4) { T(texto, .menor.codigo).textSelection(.enabled).frame(maxWidth: .infinity, alignment: .leading).padding(.vertical, 11); if copiar { BotonIcono(.copiar, "Copiar") { Equipo.copiar(texto) } } }.padding(.leading, 12).padding(.trailing, copiar ? 2 : 12).background(c.campo, in: redondoMenor).overlay { redondoMenor.strokeBorder(c.linea) } }
}
/// Una burbuja de chat. Las propias van a la derecha.
struct Burbuja: View {
    let autor: String; let hora: String; let texto: String; let mia: Bool; var foto: String?; var color: Color?
    @Environment(\.colores) private var c
    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            if mia { Spacer(minLength: 40) } else { Avatar(autor, foto, 34) }
            VStack(alignment: .leading, spacing: 3) { HStack(spacing: 8) { if !mia { T(autor, .etiqueta, color ?? c.acento, lineas: 1) }; T(hora, .etiqueta, c.suave, lineas: 1) }; T(texto).textSelection(.enabled) }
                .padding(.horizontal, 13).padding(.vertical, 10).background(mia ? c.relleno.opacity(0.16) : c.panel, in: redondo).overlay { redondo.strokeBorder(mia ? c.acento.opacity(0.4) : c.linea) }.frame(maxWidth: 520, alignment: mia ? .trailing : .leading)
            if !mia { Spacer(minLength: 24) }
        }.accessibilityElement(children: .combine)
    }
}
/// Caja para escribir en un chat.
struct Escribir<V: View>: View {
    let pista: String; let ocupado: Bool; @Binding var texto: String; let enviar: () -> Void; @ViewBuilder var delante: () -> V
    @Environment(\.colores) private var c
    init(_ p: String, _ t: Binding<String>, ocupado: Bool, enviar: @escaping () -> Void, @ViewBuilder delante: @escaping () -> V) { pista = p; _texto = t; self.ocupado = ocupado; self.enviar = enviar; self.delante = delante }
    var body: some View {
        let puede = !texto.vacia && !ocupado
        HStack(spacing: 6) {
            delante()
            TextField("", text: $texto, prompt: Text(verbatim: pista).foregroundStyle(c.suave), axis: .vertical).lineLimit(1...5).textFieldStyle(.plain).letra(.cuerpo).foregroundStyle(c.texto).onSubmit { if puede { enviar() } }.accessibilityLabel(pista).padding(.horizontal, 14).padding(.vertical, 12).background(c.campo, in: redondo).overlay { redondo.strokeBorder(c.linea) }
            Button(action: enviar) { Icono(.enviar, 20, puede ? c.sobreRelleno : c.suave).frame(width: 46, height: 46).background(puede ? c.relleno : c.panelAlto, in: redondoMenor) }.buttonStyle(.plain).disabled(!puede).accessibilityLabel("Enviar")
        }.padding(.horizontal, 12).padding(.vertical, 8).enAncho().background(c.fondo.opacity(0.8))
    }
}
