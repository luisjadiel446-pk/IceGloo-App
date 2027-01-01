import SwiftUI

/// Lee los trazos de un SVG: M L H V C S A Z, en mayúsculas y minúsculas.
enum Trazo {
    nonisolated(unsafe) private static var hechos: [String: Path] = [:]
    private static let llave = NSLock()
    static func camino(_ t: String) -> Path { llave.withLock { if let p = hechos[t] { return p }; let p = leer(t); hechos[t] = p; return p } }

    private static func leer(_ texto: String) -> Path {
        var p = Path(), a = CGPoint.zero, inicio = CGPoint.zero, control: CGPoint?
        let u = Array(texto.utf8); var i = 0, orden: UInt8 = 0
        func hueco() { while i < u.count, u[i] == 32 || u[i] == 44 || u[i] == 10 { i += 1 } }
        func numero() -> CGFloat {
            hueco(); let d = i; var punto = false; if i < u.count, u[i] == 45 || u[i] == 43 { i += 1 }
            while i < u.count { let c = u[i]; if c >= 48 && c <= 57 { i += 1 } else if c == 46 && !punto { punto = true; i += 1 } else if c == 101 { i += 1; if i < u.count, u[i] == 45 { i += 1 } } else { break } }
            if d == i { i += 1; return 0 }
            return CGFloat(Double(String(decoding: u[d..<i], as: UTF8.self)) ?? 0)
        }
        func marca() -> Bool { hueco(); defer { i += 1 }; return i < u.count && u[i] == 49 }
        while true {
            hueco(); if i >= u.count { break }
            if (u[i] >= 65 && u[i] <= 90) || (u[i] >= 97 && u[i] <= 122) { orden = u[i]; i += 1 }
            let rel = orden >= 97, o = rel ? a : .zero; var suave: CGPoint?
            func punto() -> CGPoint { let x = numero(), y = numero(); return CGPoint(x: o.x + x, y: o.y + y) }
            switch orden & 0xDF {
            case 77: a = punto(); inicio = a; p.move(to: a); orden = rel ? 108 : 76
            case 76: a = punto(); p.addLine(to: a)
            case 72: a.x = o.x + numero(); p.addLine(to: a)
            case 86: a.y = o.y + numero(); p.addLine(to: a)
            case 67: let c1 = punto(), c2 = punto(); a = punto(); p.addCurve(to: a, control1: c1, control2: c2); suave = c2
            case 83: let c1 = control.map { CGPoint(x: 2 * a.x - $0.x, y: 2 * a.y - $0.y) } ?? a, c2 = punto(); a = punto(); p.addCurve(to: a, control1: c1, control2: c2); suave = c2
            case 65: let rx = numero(), ry = numero(), giro = numero(), grande = marca(), barre = marca(), b = punto(); arco(&p, a, b, rx, ry, giro * .pi / 180, grande, barre); a = b
            case 90: p.closeSubpath(); a = inicio
            default: return p
            }
            control = suave
        }
        return p
    }
    /// Un arco de SVG, partido en curvas de un cuarto de vuelta como mucho.
    private static func arco(_ p: inout Path, _ a: CGPoint, _ b: CGPoint, _ rx0: CGFloat, _ ry0: CGFloat, _ giro: CGFloat, _ grande: Bool, _ barre: Bool) {
        var rx = abs(rx0), ry = abs(ry0); if a == b { return }; if rx == 0 || ry == 0 { p.addLine(to: b); return }
        let s = sin(giro), c = cos(giro), dx = (a.x - b.x) / 2, dy = (a.y - b.y) / 2, x = c * dx + s * dy, y = -s * dx + c * dy
        let l = x * x / (rx * rx) + y * y / (ry * ry); if l > 1 { rx *= sqrt(l); ry *= sqrt(l) }
        let den = rx * rx * y * y + ry * ry * x * x, f = (grande == barre ? -1 : 1) * sqrt(max(0, (rx * rx * ry * ry - den) / den))
        let cx1 = f * rx * y / ry, cy1 = -f * ry * x / rx, cx = c * cx1 - s * cy1 + (a.x + b.x) / 2, cy = s * cx1 + c * cy1 + (a.y + b.y) / 2
        let desde = atan2((y - cy1) / ry, (x - cx1) / rx); var vuelta = atan2((-y - cy1) / ry, (-x - cx1) / rx) - desde
        if barre && vuelta < 0 { vuelta += 2 * .pi } else if !barre && vuelta > 0 { vuelta -= 2 * .pi }
        let n = max(1, Int(ceil(abs(vuelta) / (.pi / 2) - 0.001))), paso = vuelta / CGFloat(n), k = 4 / 3 * tan(paso / 4)
        func en(_ u: CGFloat, _ v: CGFloat) -> CGPoint { CGPoint(x: cx + c * rx * u - s * ry * v, y: cy + s * rx * u + c * ry * v) }
        for j in 0..<n {
            let t = desde + paso * CGFloat(j), z = t + paso
            p.addCurve(to: j == n - 1 ? b : en(cos(z), sin(z)), control1: en(cos(t) - k * sin(t), sin(t) + k * cos(t)), control2: en(cos(z) + k * sin(z), sin(z) - k * cos(z)))
        }
    }
}
struct Icono: View {
    let dibujo: Dibujo; var lado: CGFloat = 20; var color: Color?
    @Environment(\.colores) private var c
    init(_ d: Dibujo, _ lado: CGFloat = 20, _ color: Color? = nil) { dibujo = d; self.lado = lado; self.color = color }
    var body: some View {
        Trazo.camino(dibujo.trazos).applying(CGAffineTransform(scaleX: lado / 24, y: lado / 24)).stroke(color ?? c.texto, style: StrokeStyle(lineWidth: 1.75 * lado / 24, lineCap: .round, lineJoin: .round)).frame(width: lado, height: lado).accessibilityHidden(true)
    }
}
struct DibujoLleno: View {
    let partes: [(UInt32, String)]; let caja: CGFloat; let lado: CGFloat
    var body: some View { Canvas { g, t in g.scaleBy(x: t.width / caja, y: t.height / caja); for (color, t) in partes { g.fill(Trazo.camino(t), with: .color(Color(hex: color))) } }.frame(width: lado, height: lado).accessibilityHidden(true) }
}
/// El iceberg morado y azul.
struct Marca: View {
    var lado: CGFloat = 34
    static let partes: [(UInt32, String)] = [
        (0x0284C7, "M23,50 L36,30 L44,35 L58,10 L78,29 L95,45 L66,55Z"), (0x67E8F9, "M23,50 L36,30 L44,35 L41,52Z"), (0x22D3EE, "M41,52 L44,35 L58,10 L59,38 L66,55Z"), (0x0EA5E9, "M58,10 L78,29 L59,38Z"), (0x0284C7, "M59,38 L78,29 L95,45 L66,55Z"),
        (0x4C1D95, "M16,59 L66,65 L103,52.5 L86,81 L52,112 L32,86Z"), (0xA855F7, "M16,59 L66,65 L59,91 L32,86Z"), (0x7E22CE, "M66,65 L103,52.5 L86,81 L59,91Z"), (0x6B21A8, "M32,86 L59,91 L52,112Z"), (0x4C1D95, "M59,91 L86,81 L52,112Z"),
    ]
    var body: some View { DibujoLleno(partes: Self.partes, caja: 120, lado: lado) }
}
