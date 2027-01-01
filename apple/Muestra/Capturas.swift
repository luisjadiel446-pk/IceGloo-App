#if MUESTRA
import Foundation

/// La app con datos inventados. Cada opción se pide al abrirla: -dentro, -claro, -sinred, -version.
@MainActor enum Capturas {
    static let servidor = ServidorFalso(), falsa = FuenteFalsa(), caja = RecuerdoFalso()
    private static func pide(_ n: String) -> Bool { ProcessInfo.processInfo.arguments.contains("-" + n) }
    static let mando: Mando = {
        servidor.admin = true; servidor.dosPasos = pide("dospasos")
        let m = Modelo(Nube(Conexion(guardado: caja, agente: Equipo.agente, tubo: servidor), falsa), caja); if pide("claro") { m.apariencia = .claro }
        if pide("dentro") {
            Task {
                while m.fase == .cargando { try? await Task.sleep(nanoseconds: 50_000_000) }
                _ = await m.entrar("ana@correo.com", "x", recordar: true)
                if pide("version") { await m.mirarVersion("3.0.0 beta 1", VersionFalsa()) }
                if pide("sinred") { await m.cargar(); await m.secciones?.taller.cargar().value; try? await Task.sleep(nanoseconds: 1_500_000_000); servidor.sinRed = true; falsa.sinRed = true; await m.cargar() }
            }
        }
        return Mando(m)
    }()
}
/// Dice que hay una versión nueva, sin preguntar a GitHub.
private final class VersionFalsa: Tubo, @unchecked Sendable {
    func enviar(_ p: URLRequest) async throws -> (Data, HTTPURLResponse) { (Data(#"{"tag_name":"v3.0.0-beta.10","assets":[{"name":"\#(Actualizacion.archivo)"}]}"#.utf8), HTTPURLResponse(url: p.url!, statusCode: 200, httpVersion: nil, headerFields: nil)!) }
}
#endif
