import Foundation
import Testing
@testable import Nucleo

/// Un reloj que se mueve a mano: las esperas de la app se prueban al instante y siempre igual.
@MainActor final class RelojFalso: Reloj {
    private var hoy = Date(), cola: [Int: (cuando: Date, sigue: CheckedContinuation<Void, Error>)] = [:], n = 0
    func ahora() -> Date { hoy }
    func esperar(_ s: Double) async throws {
        n += 1; let id = n, cuando = hoy.addingTimeInterval(s)
        try await withTaskCancellationHandler { try await withCheckedThrowingContinuation { (c: CheckedContinuation<Void, Error>) in if Task.isCancelled { c.resume(throwing: CancellationError()) } else { cola[id] = (cuando, c) } } }
            onCancel: { Task { @MainActor in cola.removeValue(forKey: id)?.sigue.resume(throwing: CancellationError()) } }
    }
    func adelanta(_ s: Double) { hoy += s; for (id, e) in cola.sorted(by: { $0.value.cuando < $1.value.cuando }) where e.cuando <= hoy { cola[id] = nil; e.sigue.resume() } }
    func pasa(_ s: Double) async { await seguir(); adelanta(s); await seguir() }
}
/// Deja terminar lo que esté en marcha.
@MainActor func seguir() async { for _ in 0..<6 { for _ in 0..<20 { await Task.yield() }; try? await Task.sleep(nanoseconds: 1_000_000) } }
@MainActor func hasta(_ listo: () -> Bool) async { for _ in 0..<3000 where !listo() { await Task.yield(); try? await Task.sleep(nanoseconds: 1_000_000) }; #expect(listo()) }
/// Algo que no termina hasta que se abre.
@MainActor final class Puerta { private var abierta = false, cola: [CheckedContinuation<Void, Never>] = []; func pasar() async { if !abierta { await withCheckedContinuation { cola.append($0) } } }; func abrir() { abierta = true; for c in cola { c.resume() }; cola = [] } }

let raiz = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
/// Las plantillas salen de la app de Android: son las mismas.
let plantillasListas: Void = { Extensible.donde = raiz.appendingPathComponent("android/app/src/main/resources/extensiones") }()
@MainActor func falla(_ hacer: () async throws -> Void, _ l: SourceLocation = #_sourceLocation) async { do { try await hacer(); Issue.record("Tenía que fallar", sourceLocation: l) } catch {} }
func j(_ t: String) -> [String: Json] { Json.leer(t)!.objeto! }
