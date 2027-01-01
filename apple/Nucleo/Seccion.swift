import Foundation
import Observation

/// Mientras dure la sesión. Al salir deja de estar viva y lo que llegue tarde se tira.
@MainActor final class Vida { private(set) var viva = true; func cortar() { viva = false } }
/// El tiempo, que las pruebas mueven a mano.
@MainActor protocol Reloj { func ahora() -> Date; func esperar(_ segundos: Double) async throws }
struct RelojReal: Reloj { nonisolated init() {}; func ahora() -> Date { Date() }; func esperar(_ s: Double) async throws { try await Task.sleep(nanoseconds: UInt64(s * 1e9)) } }

/// Guarda el valor solo si es distinto: así una actualización sin novedades no redibuja nada.
@MainActor func pon<O: AnyObject, T: Equatable>(_ o: O, _ campo: ReferenceWritableKeyPath<O, T>, _ valor: T) { if o[keyPath: campo] != valor { o[keyPath: campo] = valor } }

/// Lo común a todas las secciones: cargar, hacer algo y avisar.
@MainActor @Observable class Seccion {
    @ObservationIgnored let f: Fuente
    @ObservationIgnored let vida: Vida
    var yo: String { f.yo }
    var aviso: Aviso?
    private(set) var cargando = false
    private(set) var ocupado = false
    /// true cuando ya se ha cargado alguna vez.
    private(set) var lista = false
    @ObservationIgnored private var turno = 0
    @ObservationIgnored private var carga: Task<Void, Never>?
    init(_ f: Fuente, _ vida: Vida) { self.f = f; self.vida = vida }

    nonisolated static func explicar(_ e: Error) -> String {
        if let e = e as? Explicado { return e.texto }
        if e is SinRed { return "Esto necesita conexión a internet." }
        guard let s = e as? ErrorServidor else { return Logica.mensajeError(nil, nil) }
        if let ice = casa("ICE: ([^\r\n]+)", s.texto)?[1] { return ice.limpia }
        if let m = casa(#"Máximo [\w ]+"#, s.texto)?[0] { return m.limpia + "." }
        if s.dice("23505") || s.dice("duplicate") { return "Eso ya existe." }
        if s.dice("42501") || s.dice("row-level security") { return "No tienes permiso para hacer eso." }
        if s.dice("23514") || s.dice("check constraint") { return "Algo es demasiado largo o no es válido." }
        return Logica.mensajeError(s.texto, s.codigo)
    }

    /// Lee del servidor y devuelve cómo aplicarlo. Si entretanto se pidió otra carga, no se aplica.
    func leer() async throws -> () -> Void { {} }
    func releer() async throws { let aplicar = try await leer(); if vida.viva { aplicar() } }

    /// Con «callada», un fallo no tapa lo que ya se ve: sirve para las actualizaciones periódicas.
    @discardableResult func cargar(callada: Bool = false) -> Task<Void, Never> {
        if callada, let carga { return carga }
        turno += 1; let mio = turno
        if !callada { if !cargando { cargando = true }; if aviso != nil { aviso = nil } }
        let t = Task {
            do {
                let aplicar = try await leer(); guard mio == turno, vida.viva else { return }
                aplicar(); if !lista { lista = true }
                if aviso?.error == true && callada && !ocupado { aviso = nil }
            } catch { if mio == turno && vida.viva && (!callada || !lista) { aviso = Aviso(Self.explicar(error), error: true) } }
            if mio == turno { carga = nil; if cargando { cargando = false } }
        }
        carga = t; return t
    }

    /// Hace algo una sola vez aunque se pulse dos. «hecho» es el aviso si sale bien.
    @discardableResult func hacer(_ hecho: String? = nil, luego: @escaping () -> Void = {}, _ accion: @escaping () async throws -> Void) -> Task<Void, Never> {
        if ocupado { return Task {} }
        ocupado = true; aviso = nil
        return Task {
            do { try await accion(); if vida.viva { aviso = hecho.map { Aviso($0) }; luego() } }
            catch { if vida.viva { aviso = Aviso(Self.explicar(error), error: true) } }
            ocupado = false
        }
    }
    func fallo(_ texto: String) { aviso = Aviso(texto, error: true) }
    static let nada = Task<Void, Never> {}
}

/// Una por sesión: al salir se tiran todas y no queda nada de la cuenta anterior.
@MainActor final class Secciones {
    let taller: Taller, tienda: Tienda, biblioteca: Biblioteca, grupos: Grupos, equipo: EquipoIA, colaborar: Colaborar, conectores: Conectores, termux: Termux, admin: Admin, extensiones: Extensiones
    init(_ f: Fuente, _ v: Vida, _ recuerdo: Recuerdo, _ reloj: Reloj = RelojReal()) {
        taller = Taller(f, v, recuerdo, reloj); tienda = Tienda(f, v); biblioteca = Biblioteca(f, v); grupos = Grupos(f, v); equipo = EquipoIA(f, v); colaborar = Colaborar(f, v); conectores = Conectores(f, v); termux = Termux(f, v); admin = Admin(f, v); extensiones = Extensiones(f, v, recuerdo)
    }
}
