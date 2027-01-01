import SwiftUI

private let simbolos = ["⇥", "<", ">", "/", "{", "}", "(", ")", "[", "]", "=", "\"", "'", ";", ":", ".", "#", "$", "&", "|", "!", "`"]
private let tamanoCodigo: CGFloat = 13, altoCodigo: CGFloat = 20

#if os(iOS)
private typealias ColorN = UIColor
private typealias FuenteN = UIFont
#else
private typealias ColorN = NSColor
private typealias FuenteN = NSFont
#endif

/// Editor de código con números de línea y colores. El texto manda desde fuera cuando cambia la revisión.
struct Editor: View {
    let nombre: String; let texto: String; let revision: Int; let soloLeer: Bool; let alCambiar: (String) -> Void
    @Environment(\.colores) private var c
    @State private var mando = MandoEditor()
    var body: some View {
        VStack(spacing: 0) {
            CajaCodigo(nombre: nombre, texto: texto, revision: revision, soloLeer: soloLeer, colores: c, mando: mando, alCambiar: alCambiar).background(c.campo).id(nombre)
            #if os(iOS)
            if !soloLeer { ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 0) { ForEach(simbolos, id: \.self) { s in Button { mando.insertar(s == "⇥" ? "  " : s) } label: { Text(verbatim: s).font(.system(size: 15, design: .monospaced)).foregroundStyle(c.texto).frame(width: 42, height: 42).contentShape(Rectangle()) }.buttonStyle(.plain).accessibilityLabel(s == "⇥" ? "Sangrar" : "Escribir \(s)") } } }.background(c.panel) }
            #endif
        }
    }
}
@MainActor final class MandoEditor { fileprivate weak var control: ControlEditor?; func insertar(_ t: String) { control?.insertar(t) } }

@MainActor private func atributos(_ c: Colores) -> [NSAttributedString.Key: Any] {
    let p = NSMutableParagraphStyle(); p.minimumLineHeight = altoCodigo; p.maximumLineHeight = altoCodigo; p.defaultTabInterval = 16; p.lineBreakMode = .byClipping
    return [.font: FuenteN.monospacedSystemFont(ofSize: tamanoCodigo, weight: .regular), .foregroundColor: ColorN(c.texto), .paragraphStyle: p, .baselineOffset: 2]
}
@MainActor private func pintar(_ a: NSTextStorage, _ nombre: String, _ c: Colores) {
    let todo = NSRange(location: 0, length: a.length)
    a.beginEditing(); a.setAttributes(atributos(c), range: todo)
    for t in Estudio.colorear(a.string, nombre) where t.hasta <= a.length {
        let k: Color = switch t.tinta { case .comentario: c.suave; case .texto: c.verde; case .palabra: c.morado; case .numero, .atributo: c.ambar; case .etiqueta: c.acento }
        a.addAttribute(.foregroundColor, value: ColorN(k), range: NSRange(location: t.desde, length: t.hasta - t.desde))
    }
    a.endEditing()
}
@MainActor private func contarLineas(_ t: String) -> Int { t.utf16.reduce(1) { $0 + ($1 == 10 ? 1 : 0) } }

@MainActor private protocol ControlEditor: AnyObject { func insertar(_ t: String) }

#if os(iOS)
private struct CajaCodigo: UIViewRepresentable {
    let nombre: String; let texto: String; let revision: Int; let soloLeer: Bool; let colores: Colores; let mando: MandoEditor; let alCambiar: (String) -> Void
    func makeCoordinator() -> Control { Control() }
    func makeUIView(context: Context) -> Control.Caja { let v = context.coordinator.caja; mando.control = context.coordinator; return v }
    func updateUIView(_ v: Control.Caja, context: Context) { context.coordinator.poner(self) }

    @MainActor final class Control: NSObject, UITextViewDelegate, ControlEditor {
        /// El código no salta de línea: se desplaza a lo ancho, y los números se quedan a la izquierda.
        final class Caja: UIView {
            let rollo = UIScrollView(), codigo = UITextView(usingTextLayoutManager: false), numeros = UILabel(), banda = UIView(); var ancho: CGFloat = 0
            override init(frame: CGRect) {
                super.init(frame: frame); addSubview(rollo); rollo.addSubview(codigo); addSubview(banda); banda.addSubview(numeros); banda.clipsToBounds = true; banda.isUserInteractionEnabled = false; numeros.numberOfLines = 0; numeros.textAlignment = .right; numeros.isAccessibilityElement = false
                codigo.isScrollEnabled = false; codigo.backgroundColor = .clear; codigo.textContainer.lineFragmentPadding = 0; codigo.textContainer.widthTracksTextView = false; codigo.textContainer.lineBreakMode = .byClipping; codigo.textContainer.size = CGSize(width: 100_000, height: CGFloat.greatestFiniteMagnitude); codigo.textContainerInset = UIEdgeInsets(top: 10, left: 10, bottom: 60, right: 24)
                codigo.autocorrectionType = .no; codigo.autocapitalizationType = .none; codigo.smartQuotesType = .no; codigo.smartDashesType = .no; codigo.smartInsertDeleteType = .no; codigo.spellCheckingType = .no; codigo.keyboardType = .asciiCapable
                rollo.keyboardDismissMode = .interactive; rollo.alwaysBounceVertical = true
            }
            required init?(coder: NSCoder) { nil }
            override func layoutSubviews() {
                super.layoutSubviews(); banda.frame = CGRect(x: 0, y: 0, width: ancho, height: bounds.height); rollo.frame = CGRect(x: ancho, y: 0, width: max(0, bounds.width - ancho), height: bounds.height); medir()
            }
            func medir() {
                codigo.layoutManager.ensureLayout(for: codigo.textContainer); let u = codigo.layoutManager.usedRect(for: codigo.textContainer), i = codigo.textContainerInset
                let t = CGSize(width: max(rollo.bounds.width, ceil(u.width) + i.left + i.right), height: max(rollo.bounds.height, ceil(u.height) + i.top + i.bottom)); if codigo.frame.size != t { codigo.frame = CGRect(origin: .zero, size: t) }; rollo.contentSize = t; seguir()
            }
            func seguir() { numeros.frame = CGRect(x: 6, y: 10 - rollo.contentOffset.y, width: max(0, ancho - 14), height: numeros.intrinsicContentSize.height) }
        }
        let caja = Caja(); private var de: CajaCodigo?, revision = -1, lineas = 0, pintando: Task<Void, Never>?, llega = false
        override init() { super.init(); caja.codigo.delegate = self; caja.rollo.delegate = self }
        func poner(_ n: CajaCodigo) {
            let cambia = de == nil || de!.colores != n.colores, otro = revision != n.revision && caja.codigo.text != n.texto; de = n; revision = n.revision; let v = caja.codigo; v.isEditable = !n.soloLeer; v.accessibilityLabel = "Código de \(n.nombre)"
            if otro || cambia {
                let s = v.selectedRange; if v.text != n.texto { v.text = n.texto }; pintar(v.textStorage, n.nombre, n.colores); v.typingAttributes = atributos(n.colores); v.tintColor = UIColor(n.colores.acento)
                v.selectedRange = NSRange(location: min(s.location, v.textStorage.length), length: 0); lineas = 0; caja.banda.backgroundColor = UIColor(n.colores.panel); numerar()
            }
        }
        private func numerar() {
            guard let c = de?.colores else { return }; let n = contarLineas(caja.codigo.text); if n != lineas { lineas = n; var a = atributos(c); a[.foregroundColor] = UIColor(c.suave).withAlphaComponent(0.7); let p = (a[.paragraphStyle] as! NSMutableParagraphStyle); p.alignment = .right; caja.numeros.attributedText = NSAttributedString(string: (1...n).map(String.init).joined(separator: "\n"), attributes: a); caja.ancho = max(40, CGFloat(String(n).count) * 8 + 20); caja.setNeedsLayout() } else { caja.medir() }
        }
        func textViewDidChange(_ v: UITextView) {
            guard let de else { return }; de.alCambiar(v.text); numerar(); pintando?.cancel()
            // Se pinta al dejar de escribir; con texto a medio componer no, para no cortar los acentos.
            pintando = Task { try? await Task.sleep(nanoseconds: 120_000_000); if Task.isCancelled || v.markedTextRange != nil { return }; let s = v.selectedRange; pintar(v.textStorage, de.nombre, de.colores); v.selectedRange = s; v.typingAttributes = atributos(de.colores) }
        }
        func textViewDidChangeSelection(_ v: UITextView) { if v.isFirstResponder, let p = v.selectedTextRange { let r = v.caretRect(for: p.end); if r.origin.x.isFinite && r.origin.y.isFinite { caja.rollo.scrollRectToVisible(r.insetBy(dx: -20, dy: -20), animated: false) } } }
        func scrollViewDidScroll(_ s: UIScrollView) { if s === caja.rollo { caja.seguir() } }
        func insertar(_ t: String) { if caja.codigo.isEditable { caja.codigo.insertText(t) } }
    }
}
#else
private struct CajaCodigo: NSViewRepresentable {
    let nombre: String; let texto: String; let revision: Int; let soloLeer: Bool; let colores: Colores; let mando: MandoEditor; let alCambiar: (String) -> Void
    func makeCoordinator() -> Control { Control() }
    func makeNSView(context: Context) -> NSView { mando.control = context.coordinator; return context.coordinator.caja }
    func updateNSView(_ v: NSView, context: Context) { context.coordinator.poner(self) }

    final class Codigo: NSTextView {
        override func insertTab(_ s: Any?) { insertText("  ", replacementRange: selectedRange()) }
        /// La línea nueva empieza con la misma sangría.
        override func insertNewline(_ s: Any?) { let t = string as NSString, l = t.lineRange(for: NSRange(location: selectedRange().location, length: 0)), antes = t.substring(with: NSRange(location: l.location, length: selectedRange().location - l.location)); insertText("\n" + antes.prefix { $0 == " " || $0 == "\t" }, replacementRange: selectedRange()) }
    }
    /// Los números a la izquierda y el código al lado. El margen propio de NSScrollView se pinta encima del texto.
    final class Caja: NSView {
        let regla: Regla, rollo: NSScrollView
        init(_ r: Regla, _ s: NSScrollView) { regla = r; rollo = s; super.init(frame: .zero); addSubview(s); addSubview(r) }
        required init?(coder: NSCoder) { nil }
        override func layout() { super.layout(); regla.frame = NSRect(x: 0, y: 0, width: Regla.ancho, height: bounds.height); rollo.frame = NSRect(x: Regla.ancho, y: 0, width: max(0, bounds.width - Regla.ancho), height: bounds.height) }
    }
    final class Regla: NSView {
        static let ancho: CGFloat = 44
        weak var codigo: NSTextView?
        var colores = Colores.noche
        override var isFlipped: Bool { true }
        override func draw(_ r: NSRect) {
            NSColor(colores.panel).setFill(); bounds.fill(); guard let t = codigo, let l = t.layoutManager, let caja = t.textContainer else { return }
            let s = t.string as NSString, a: [NSAttributedString.Key: Any] = [.font: NSFont.monospacedDigitSystemFont(ofSize: 11, weight: .regular), .foregroundColor: NSColor(colores.suave).withAlphaComponent(0.7)], visible = t.visibleRect
            let g = l.glyphRange(forBoundingRect: visible, in: caja), primero = l.characterIndexForGlyph(at: g.location)
            var n = 1; s.enumerateSubstrings(in: NSRange(location: 0, length: min(primero, s.length)), options: [.byLines, .substringNotRequired]) { _, _, _, _ in n += 1 }
            func poner(_ n: Int, _ y: CGFloat) { let x = "\(n)" as NSString, m = x.size(withAttributes: a); x.draw(at: NSPoint(x: Self.ancho - m.width - 10, y: y + t.textContainerOrigin.y - visible.minY + (altoCodigo - m.height) / 2), withAttributes: a) }
            var i = s.lineRange(for: NSRange(location: min(primero, s.length), length: 0)).location; let fin = NSMaxRange(l.characterRange(forGlyphRange: g, actualGlyphRange: nil))
            while i < s.length && i <= fin { let x = s.lineRange(for: NSRange(location: i, length: 0)); poner(n, l.lineFragmentRect(forGlyphAt: l.glyphIndexForCharacter(at: i), effectiveRange: nil).minY); n += 1; i = NSMaxRange(x) }
            if i >= s.length && (s.length == 0 || s.character(at: s.length - 1) == 10) { poner(n, l.extraLineFragmentRect.minY) }
        }
    }
    @MainActor final class Control: NSObject, NSTextViewDelegate, ControlEditor {
        let rollo = NSScrollView(), codigo: Codigo, regla = Regla(frame: .zero), caja: Caja; private var de: CajaCodigo?, revision = -1, pintando: Task<Void, Never>?
        override init() {
            let a = NSTextStorage(), l = NSLayoutManager(), t = NSTextContainer(size: NSSize(width: 1e7, height: 1e7)); a.addLayoutManager(l); l.addTextContainer(t); t.widthTracksTextView = false; t.lineFragmentPadding = 0
            codigo = Codigo(frame: .zero, textContainer: t); caja = Caja(regla, rollo); super.init()
            codigo.minSize = .zero; codigo.maxSize = NSSize(width: 1e7, height: 1e7); codigo.isVerticallyResizable = true; codigo.isHorizontallyResizable = true; codigo.autoresizingMask = [.width, .height]; codigo.textContainerInset = NSSize(width: 10, height: 10); codigo.drawsBackground = false; codigo.isRichText = false; codigo.allowsUndo = true; codigo.usesFindBar = true
            codigo.isAutomaticQuoteSubstitutionEnabled = false; codigo.isAutomaticDashSubstitutionEnabled = false; codigo.isAutomaticTextReplacementEnabled = false; codigo.isAutomaticSpellingCorrectionEnabled = false; codigo.isContinuousSpellCheckingEnabled = false; codigo.isGrammarCheckingEnabled = false; codigo.isAutomaticLinkDetectionEnabled = false
            rollo.documentView = codigo; rollo.hasVerticalScroller = true; rollo.hasHorizontalScroller = true; rollo.autohidesScrollers = true; rollo.drawsBackground = false; regla.codigo = codigo; regla.clipsToBounds = true; codigo.delegate = self
            rollo.contentView.postsBoundsChangedNotifications = true; NotificationCenter.default.addObserver(self, selector: #selector(seguir), name: NSView.boundsDidChangeNotification, object: rollo.contentView)
        }
        @objc private func seguir() { regla.needsDisplay = true }
        func poner(_ n: CajaCodigo) {
            let cambia = de == nil || de!.colores != n.colores, otro = revision != n.revision && codigo.string != n.texto; de = n; revision = n.revision; codigo.isEditable = !n.soloLeer; codigo.setAccessibilityLabel("Código de \(n.nombre)")
            if otro || cambia {
                let s = codigo.selectedRange(); if codigo.string != n.texto { codigo.string = n.texto; codigo.undoManager?.removeAllActions(withTarget: codigo.textStorage!) }; pintar(codigo.textStorage!, n.nombre, n.colores); codigo.typingAttributes = atributos(n.colores); codigo.insertionPointColor = NSColor(n.colores.acento); codigo.selectedTextAttributes = [.backgroundColor: NSColor(n.colores.relleno).withAlphaComponent(0.3)]
                codigo.setSelectedRange(NSRange(location: min(s.location, (codigo.string as NSString).length), length: 0)); regla.colores = n.colores; regla.needsDisplay = true
            }
        }
        func textDidChange(_ n: Notification) {
            guard let de else { return }; de.alCambiar(codigo.string); regla.needsDisplay = true; pintando?.cancel()
            pintando = Task { try? await Task.sleep(nanoseconds: 120_000_000); if Task.isCancelled || codigo.hasMarkedText() { return }; pintar(codigo.textStorage!, de.nombre, de.colores); codigo.typingAttributes = atributos(de.colores) }
        }
        func insertar(_ t: String) { if codigo.isEditable { codigo.insertText(t, replacementRange: codigo.selectedRange()) } }
    }
}
#endif
