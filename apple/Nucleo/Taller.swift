import Foundation
import Observation

enum Estado {
    case guardado, local, pendiente, guardando, fallo, sinPermiso, sinAcceso
    var nombre: String {
        switch self {
        case .guardado: "Guardado"
        case .local: "Guardado en este equipo"
        case .pendiente: "Sin guardar…"
        case .guardando: "Guardando…"
        case .fallo: "Sin guardar. Se reintentará"
        case .sinPermiso: "Solo puedes leer este proyecto"
        case .sinAcceso: "Ya no tienes acceso"
        }
    }
}

/// Studio: el proyecto abierto. Guarda solo y no pisa lo que cambien otras personas en otros archivos.
@MainActor @Observable final class Taller: Seccion {
    private static let vacio = Contenido(nombre: "", principal: nil, archivos: [:])
    @ObservationIgnored private let recuerdo: Recuerdo
    @ObservationIgnored private let reloj: Reloj
    @ObservationIgnored private var guardada = Taller.vacio
    @ObservationIgnored private var sucio = false
    @ObservationIgnored private var espera: Task<Void, Never>?
    @ObservationIgnored private let cerrojo = Cerrojo()

    private(set) var proyectos: [Proyecto] = []
    private(set) var abierto: ProyectoLleno?
    private(set) var contenido = Taller.vacio
    private(set) var archivo: String?
    private(set) var pestanas: [String] = []
    private(set) var cerradas: Set<String> = []
    private(set) var estado = Estado.guardado
    /// Sube cuando el texto abierto cambia por fuera del editor.
    private(set) var revision = 0
    private(set) var versiones: [Version]?
    private(set) var compilaciones: [Compilacion]?

    init(_ f: Fuente, _ vida: Vida, _ recuerdo: Recuerdo, _ reloj: Reloj = RelojReal()) { self.recuerdo = recuerdo; self.reloj = reloj; super.init(f, vida) }
    var mio: Bool { abierto?.ownerId == yo }
    var texto: String { archivo.flatMap { contenido.archivos[$0] } ?? "" }

    override func leer() async throws -> () -> Void {
        let l = try await f.proyectos(); guard vida.viva else { return {} }
        pon(self, \.proyectos, l)
        if let p = abierto, !l.contains(where: { $0.id == p.id }) { if sucio { estado = .sinAcceso } else { cerrar() } }
        if abierto == nil, let p = l.first(where: { $0.id == recuerdo.leer("proyecto") }) ?? l.first { try await entrar(p.id) }
        return {}
    }
    private func cerrar() { espera?.cancel(); sucio = false; guardada = Self.vacio; archivo = nil; pestanas = []; versiones = nil; contenido = Self.vacio; abierto = nil }
    private func entrar(_ id: String) async throws {
        guard let p = try await f.proyecto(id) else { throw Explicado("Ya no tienes acceso a ese proyecto.") }
        guard vida.viva else { return }
        espera?.cancel(); sucio = false; archivo = nil; pestanas = []; cerradas = []; versiones = nil
        guardada = p.contenido; contenido = guardada; abierto = p; estado = guardadoEn(id); recuerdo.poner("proyecto", id)
        if let a = recuerdo.leer("archivo:" + id).flatMap({ guardada.archivos[$0] != nil ? $0 : nil }) ?? Estudio.archivoPrincipal(guardada) { ver(a) }
    }
    /// Cambia de proyecto. Si lo último no se pudo guardar, se queda donde está para no perderlo.
    @discardableResult func abrir(_ id: String, luego: @escaping () -> Void = {}) -> Task<Void, Never> {
        if abierto?.id == id { luego(); return Self.nada }
        return hacer(luego: luego) { try await self.exigirGuardado(); try await self.entrar(id) }
    }
    private func exigirGuardado() async throws { if !(await guardar()) { throw Explicado("Los últimos cambios no se han guardado todavía. Revisa la conexión y vuelve a probar.") } }
    private func guardadoEn(_ id: String) -> Estado { f.soloAqui(id) ? .local : .guardado }
    /// Para lo que el servidor hace con el proyecto: tiene que haberle llegado todo.
    private func exigirSubido() async throws -> ProyectoLleno { try await exigirGuardado(); guard let p = abierto else { throw Explicado("No hay ningún proyecto abierto en Studio.") }; if f.soloAqui(p.id) { throw SinRed() }; return p }
    /// Ha vuelto la conexión y se ha subido lo pendiente.
    func volver() async { await cargar(callada: true).value; await mirar(); if let p = abierto, estado == .local { estado = guardadoEn(p.id) } }
    @discardableResult func descartar() -> Task<Void, Never> { guard let p = abierto else { return Self.nada }; return hacer("Cambios descartados.") { try await self.entrar(p.id) } }

    func ver(_ n: String) {
        guard contenido.archivos[n] != nil else { return }
        archivo = n; if !pestanas.contains(n) { pestanas.append(n) }
        if let p = abierto { recuerdo.poner("archivo:" + p.id, n) }
        revision += 1
    }
    func quitarPestana(_ n: String) { if pestanas.count < 2 { return }; pestanas.removeAll { $0 == n }; if n == archivo { ver(pestanas.last!) } }
    func plegar(_ carpeta: String) { cerradas.formSymmetricDifference([carpeta]) }

    private func cambiar(_ nuevo: Contenido) { sucio = true; contenido = nuevo; pon(self, \.estado, .pendiente); programar(0.8) }
    func escribir(_ t: String) { if let a = archivo, contenido.archivos[a] != t { var c = contenido; c.archivos[a] = t; cambiar(c) } }
    func renombrar(_ n: String) { if !n.vacia { var c = contenido; c.nombre = n.limpia.corta(80); cambiar(c) } }
    func hacerPrincipal(_ n: String) { var c = contenido; c.principal = n; cambiar(c) }
    private func nombreMalo(_ n: String) -> String? { !Estudio.nombreArchivoValido(n) ? "Usa letras sin acentos, números, puntos y guiones. Para una carpeta: carpeta/archivo.html" : contenido.archivos[n] != nil ? "Ya hay un archivo con ese nombre." : nil }
    /// Devuelve por qué no se puede, o nil si se creó.
    @discardableResult func crearArchivo(_ n: String, _ texto: String = "", reemplazar: Bool = false) -> String? {
        if let malo = nombreMalo(n), !(reemplazar && contenido.archivos[n] != nil) { return malo }
        var c = contenido; c.archivos[n] = texto; cambiar(c); ver(n); return nil
    }
    func renombrarArchivo(_ viejo: String, _ nuevo: String) -> String? {
        if viejo == nuevo { return nil }; if let malo = nombreMalo(nuevo) { return malo }
        guard let t = contenido.archivos[viejo] else { return "Ese archivo ya no existe." }
        var c = contenido; if Estudio.archivoPrincipal(c) == viejo { c.principal = nuevo }; c.archivos[viejo] = nil; c.archivos[nuevo] = t; cambiar(c)
        pestanas = pestanas.map { $0 == viejo ? nuevo : $0 }; if archivo == viejo { ver(nuevo) }
        return nil
    }
    func borrarArchivo(_ n: String) {
        if contenido.archivos.count < 2 { fallo("El proyecto necesita al menos un archivo."); return }
        var c = contenido; c.archivos[n] = nil; cambiar(c); ordenarPestanas()
    }
    private func ordenarPestanas() {
        let quedan = pestanas.filter { contenido.archivos[$0] != nil }; pon(self, \.pestanas, quedan)
        if archivo.map({ contenido.archivos[$0] == nil }) ?? true { archivo = nil; if let p = Estudio.archivoPrincipal(contenido) { ver(p) } }
    }

    // La espera se puede cancelar; un guardado que ya ha empezado, no.
    private func programar(_ s: Double) {
        espera?.cancel()
        espera = Task { do { try await reloj.esperar(s) } catch { return }; if !Task.isCancelled && vida.viva { Task { await self.guardar() } } }
    }
    @discardableResult func guardar() async -> Bool {
        await cerrojo.con {
            guard let p = abierto, sucio else { return true }
            espera?.cancel(); sucio = false; estado = .guardando
            let enviado = contenido, antes = guardada
            do {
                guard let r = try await f.guardar(p.id, poner: enviado.archivos.filter { antes.archivos[$0.key] != $0.value }, quitar: antes.archivos.keys.filter { enviado.archivos[$0] == nil }, nombre: enviado.nombre == antes.nombre ? nil : enviado.nombre, principal: enviado.principal == antes.principal ? nil : enviado.principal) else { sucio = true; estado = .sinPermiso; return false }
                if abierto?.id != p.id { return true }
                guardada = enviado; recibir(r); if !sucio { estado = guardadoEn(p.id) }
                return true
            } catch { sucio = true; estado = .fallo; programar(10); return false }
        }
    }
    private func recibir(_ r: ProyectoLleno) {
        let antes = texto, unido = Estudio.unir(contenido, guardada, r.contenido)
        guardada = r.contenido; pon(self, \.contenido, unido); abierto = r
        ordenarPestanas(); if texto != antes { revision += 1 }
        pon(self, \.proyectos, proyectos.map { p in var p = p; if p.id == r.id { p.name = contenido.nombre; p.updatedAt = r.updatedAt }; return p })
    }
    /// Trae lo que hayan cambiado otras personas o tus IA.
    func mirar() async {
        guard let p = abierto else { return }
        // Si falla, se volverá a mirar en unos segundos.
        do {
            let fecha = try await f.cambiado(p.id); guard abierto?.id == p.id else { return }
            guard let fecha else { estado = .sinAcceso; return }
            if fecha == p.updatedAt { return }
            try await cerrojo.con { if let r = try await f.proyecto(p.id), abierto?.id == p.id, r.updatedAt != abierto?.updatedAt { recibir(r) } }
        } catch {}
    }

    // ---- Proyectos ----
    @discardableResult func crear(_ nombre: String, equipo: Bool = false, copia: Bool = false, luego: @escaping () -> Void = {}) -> Task<Void, Never> {
        hacer("Proyecto creado.", luego: luego) {
            try await self.exigirGuardado()
            var c = copia ? self.contenido : Estudio.plantilla; c.nombre = nombre.limpia.corta(80)
            let p = try await self.f.crear(c, equipo: equipo, id: nil); self.proyectos = try await self.f.proyectos(); try await self.entrar(p.id)
        }
    }
    @discardableResult func borrar() -> Task<Void, Never> { hacer("Proyecto eliminado.") { guard let p = self.abierto else { return }; try await self.f.borrarProyecto(p.id); self.cerrar(); try await self.releer() } }

    // ---- Historial ----
    @discardableResult func verHistorial() -> Task<Void, Never> { hacer { self.versiones = nil; let p = try await self.exigirSubido(); self.versiones = try await self.f.versiones(p.id, cuantas: 60) } }
    @discardableResult func restaurar(_ v: Version) -> Task<Void, Never> {
        hacer("Versión restaurada. La anterior queda en el historial.") { _ = try await self.exigirSubido(); guard let r = try await self.f.restaurar(v.id) else { throw Explicado("No tienes permiso para restaurar.") }; self.recibir(r); self.ver(v.path); self.versiones = nil }
    }

    // ---- Publicar y crear apps ----
    func publicacion() async throws -> Publicacion? { guard let p = abierto else { return nil }; return try await f.publicacionDe(p.id) }
    @discardableResult func publicar(_ ficha: Ficha, _ icono: Data?, _ anterior: Publicacion?, luego: @escaping () -> Void) -> Task<Void, Never> {
        hacer("Publicado en la Store.", luego: luego) { let p = try await self.exigirSubido(); try await self.f.publicar(ficha, icono: icono, anterior: anterior, proyecto: p.id, principal: Estudio.archivoPrincipal(self.contenido) ?? "", archivos: self.contenido.archivos.mapValues { Data($0.utf8) }) }
    }
    func verCompilaciones(callada: Bool = false) async { do { let c = try await f.compilaciones(); pon(self, \.compilaciones, c) } catch { if !callada { fallo(Self.explicar(error)) } } }
    /// El proyecto es una extensión: lleva extension.json.
    var esExtension: Bool { contenido.archivos[Extensible.ficha] != nil }
    @discardableResult func publicarExtension(luego: @escaping () -> Void) -> Task<Void, Never> {
        var ya = false
        return hacer(luego: { self.aviso = Aviso(ya ? "Extensión publicada. Ya está en la Store." : "Enviada. Administración la revisará antes de que salga en la Store."); luego() }) { _ = try Extensible.leer(self.contenido.archivos); let p = try await self.exigirSubido(); ya = try await self.f.publicarExtension(p.id) }
    }
    @discardableResult func compilar(_ titulo: String, _ icono: Data?, _ plataforma: String) -> Task<Void, Never> { hacer("En marcha. Tarda unos minutos; puedes cerrar esta ventana.") { let p = try await self.exigirSubido(); try await self.f.compilar(p.id, titulo.limpia, icono, plataforma); self.compilaciones = try await self.f.compilaciones() } }
    @discardableResult func bajarApp(_ c: Compilacion, _ abrir: @escaping (String) -> Void) -> Task<Void, Never> { hacer { abrir(try await self.f.descarga(c.id).url) } }
    @discardableResult func publicarApp(_ c: Compilacion, _ ficha: Ficha, luego: @escaping () -> Void) -> Task<Void, Never> {
        hacer("Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego: luego) { let d = try await self.f.descarga(c.id); try await self.f.publicar(ficha, icono: nil, anterior: nil, proyecto: nil, principal: d.name, archivos: [d.name: try await self.f.bajar(d.url)]) }
    }
}
