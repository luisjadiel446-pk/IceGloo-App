import Foundation

/// Lo que se queda en este equipo para usarlo sin conexión.
protocol Disco: AnyObject { func leer(_ nombre: String) -> String?; func poner(_ nombre: String, _ valor: String?) throws; func vaciar() }
final class DiscoEnMemoria: Disco {
    private var datos: [String: String] = [:]
    func leer(_ nombre: String) -> String? { datos[nombre] }
    func poner(_ nombre: String, _ valor: String?) { datos[nombre] = valor }
    func vaciar() { datos = [:] }
}
/// Un archivo por dato, en una carpeta privada de la app.
final class DiscoEnCarpeta: Disco {
    private let carpeta: URL
    init(_ carpeta: URL) { self.carpeta = carpeta }
    private func ruta(_ n: String) -> URL { carpeta.appendingPathComponent(n.enUrl) }
    func leer(_ nombre: String) -> String? { try? String(contentsOf: ruta(nombre), encoding: .utf8) }
    func poner(_ nombre: String, _ valor: String?) throws {
        guard let valor else { try? FileManager.default.removeItem(at: ruta(nombre)); return }
        do { try FileManager.default.createDirectory(at: carpeta, withIntermediateDirectories: true); try Data(valor.utf8).write(to: ruta(nombre), options: .atomic) }
        catch { throw Explicado("No se pudo guardar en este equipo. Comprueba que quede espacio.") }
    }
    func vaciar() { try? FileManager.default.removeItem(at: carpeta) }
}

/// Deja pasar de uno en uno, por orden de llegada.
@MainActor final class Cerrojo {
    private var cogido = false, cola: [CheckedContinuation<Void, Never>] = []
    func con<T>(_ hacer: () async throws -> T) async rethrows -> T {
        if cogido { await withCheckedContinuation { cola.append($0) } } else { cogido = true }
        defer { if cola.isEmpty { cogido = false } else { cola.removeFirst().resume() } }
        return try await hacer()
    }
}

/// Pone una copia en el equipo delante del servidor: lo que se abre se queda aquí, y lo que se cambia sin conexión se sube al volver.
@MainActor final class FuenteLocal: FuenteCon {
    /// base es lo último del servidor, o nil si se creó sin conexión; mio, lo que aún no se ha subido.
    private struct Copia: Codable { var base: ProyectoLleno?; var mio: ProyectoLleno? }
    /// Los datos propios de una extensión. Solo se contesta sin conexión a lo que se sabe seguro: un «no hay nada» falso haría que la extensión empezara de cero y borrara lo guardado.
    private struct Datos: Codable {
        var valores: [String: DatoExtension] = [:], vacias: Set<String> = [], listas: Set<String> = [], cola: [String: Json] = [:]
        func cubre(_ principio: String) -> Bool { listas.contains { principio.hasPrefix($0) } }
        func sabe(_ clave: String) -> Bool { valores[clave] != nil || vacias.contains(clave) || cubre(clave) }
    }
    private static let maximoLista = 500
    private let disco: Disco, persona: String
    private var pendientes: Set<String>, colas: Set<String>
    private let cerrojo = Cerrojo(), cerrojoDatos = Cerrojo() // los datos de una extensión no esperan a que se guarde un proyecto

    init(_ nube: Fuente, _ disco: Disco, _ yo: String) {
        self.disco = disco; persona = yo
        pendientes = disco.leer("pendientes").flatMap { try? Formato.leer(Set<String>.self, $0) } ?? []
        colas = disco.leer("colas").flatMap { try? Formato.leer(Set<String>.self, $0) } ?? []
        super.init(nube)
    }
    override var yo: String { persona }
    private(set) var sinRed = false { didSet { if sinRed != oldValue { alCambiar() } } }
    var alCambiar: () -> Void = {}
    /// Con el nombre del proyecto en el que ya no se puede escribir: lo hecho sin conexión se ha guardado en una copia.
    var alRescatar: (String) -> Void = { _ in }
    /// Quedan cambios que solo están en este equipo.
    var porSubir: Bool { !pendientes.isEmpty || !colas.isEmpty }
    override func soloAqui(_ id: String) -> Bool { pendientes.contains(id) }

    private typealias Paso<T> = (() async throws -> T) async throws -> T
    func red<T>(_ accion: () async throws -> T) async throws -> T { if sinRed { throw SinRed() }; return try await probar(accion) }
    private func probar<T>(_ accion: () async throws -> T) async throws -> T { do { return try await accion() } catch is Desconectado { sinRed = true; throw SinRed() } }

    // ---- Lo guardado ----
    private func leido<T: Decodable>(_ nombre: String, _ t: T.Type = T.self) -> T? { disco.leer(nombre).flatMap { try? Formato.leer(T.self, $0) } }
    private func poner<T: Encodable>(_ nombre: String, _ valor: T) throws { try disco.poner(nombre, Formato.escribir(valor)) }
    /// Del servidor, dejando copia; sin conexión, la copia. Lo que ya está en el servidor no falla por no poder dejar copia aquí, por ejemplo sin espacio.
    func conCopia<T: Codable>(_ nombre: String, falta: String? = nil, _ accion: () async throws -> T) async throws -> T {
        do { let valor = try await red(accion); try? poner(nombre, valor); return valor }
        catch is SinRed { if let v = leido(nombre, T.self) { return v }; if let falta { throw Explicado(falta) }; throw SinRed() }
    }
    private func tengo(_ id: String) -> Copia? { leido("proyecto:" + id) }
    private func ponerCopia(_ id: String, _ c: Copia?) throws {
        if let c, c.mio != nil {
            // La lista va primero: si se corta aquí, sobra un nombre, pero nunca se olvida un cambio.
            try marcar(id, true); try poner("proyecto:" + id, c)
        } else if (try? disco.poner("proyecto:" + id, c.map { Formato.escribir($0) })) != nil { try? marcar(id, false) }
    }
    private func marcar(_ id: String, _ si: Bool) throws { var n = pendientes; if si { n.insert(id) } else { n.remove(id) }; if n != pendientes { try poner("pendientes", n); pendientes = n } }
    private func marcarCola(_ id: String, _ si: Bool) throws { var n = colas; if si { n.insert(id) } else { n.remove(id) }; if n != colas { try poner("colas", n); colas = n } }

    // ---- Volver a tener conexión ----
    /// Prueba si hay conexión y sube lo pendiente.
    func reconectar() async -> Bool {
        await cerrojo.con {
            do {
                _ = try await probar(nube.misExtensiones)
                for id in pendientes {
                    guard let c = tengo(id), c.mio != nil else { try? marcar(id, false); continue }
                    do { _ = try await subir(id, c, probar) } catch let e as SinRed { throw e } catch { /* Sigue aquí y se volverá a intentar. */ }
                }
                try await cerrojoDatos.con { for id in colas { try await subirDatos(id, probar) } }
            } catch { return false }
            sinRed = false; return true
        }
    }
    func olvidar() async { await cerrojo.con { await cerrojoDatos.con { disco.vaciar(); pendientes = []; colas = [] } } }

    // ---- Studio ----
    override func proyectos() async throws -> [Proyecto] {
        try await cerrojo.con {
            var lista: [Proyecto]
            do { lista = try await red(nube.proyectos); try? poner("proyectos", lista) }
            catch is SinRed {
                // Solo los que se pueden abrir.
                let antes = leido("proyectos", [Proyecto].self); if antes == nil && pendientes.isEmpty { throw SinRed() }
                lista = (antes ?? []).filter { tengo($0.id) != nil }
            }
            let mios = pendientes.compactMap(tengo).filter { $0.mio != nil }
            let nuevos = mios.filter { c in c.base == nil && !lista.contains { $0.id == c.mio!.id } }.map { c in let p = c.mio!; return Proyecto(id: p.id, name: p.name, ownerId: p.ownerId, isTeam: p.isTeam, createdAt: p.updatedAt, updatedAt: p.updatedAt) }
            return nuevos + lista.map { p in var p = p; if let c = mios.first(where: { $0.mio!.id == p.id }) { p.name = c.mio!.name }; return p }
        }
    }
    override func proyecto(_ id: String) async throws -> ProyectoLleno? {
        try await cerrojo.con {
            do {
                if let c = tengo(id), let mio = c.mio { do { _ = try await subir(id, c, red) } catch let e as SinRed { throw e } catch { return mio } }
                let r = try await red { try await nube.proyecto(id) }; try ponerCopia(id, r.map { Copia(base: $0) }); return r
            } catch is SinRed { if let c = tengo(id) { return c.mio ?? c.base }; throw Explicado("Este proyecto no se había abierto en este equipo. Necesita conexión la primera vez.") }
        }
    }
    override func cambiado(_ id: String) async throws -> String? { soloAqui(id) ? tengo(id)?.mio?.updatedAt : try await red { try await nube.cambiado(id) } }
    override func guardar(_ id: String, poner p: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? {
        try await cerrojo.con {
            guard let c = tengo(id), let antes = c.mio ?? c.base else { return try await red { try await nube.guardar(id, poner: p, quitar: quitar, nombre: nombre, principal: principal) } }
            var nuevo = antes; for q in quitar { nuevo.files[q] = nil }; nuevo.files.merge(p) { _, b in b }; nuevo.name = nombre ?? antes.name; nuevo.mainFile = principal ?? antes.mainFile
            do {
                if c.mio == nil { let r = try await red { try await nube.guardar(id, poner: p, quitar: quitar, nombre: nombre, principal: principal) }; if let r { try ponerCopia(id, Copia(base: r)) }; return r }
                let junto = Copia(base: c.base, mio: nuevo); try ponerCopia(id, junto); return try await subir(id, junto, red)
            } catch is SinRed { if c.mio == nil { try ponerCopia(id, Copia(base: c.base, mio: nuevo)) }; return nuevo }
        }
    }
    override func crear(_ contenido: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno {
        try await cerrojo.con {
            let suyo = id ?? FuenteNube.nuevo()
            do { let r = try await red { try await nube.crear(contenido, equipo: equipo, id: suyo) }; try ponerCopia(r.id, Copia(base: r)); return r }
            catch is SinRed { let p = ProyectoLleno(id: suyo, ownerId: persona, name: contenido.nombre, files: contenido.archivos, mainFile: contenido.principal, isTeam: equipo, updatedAt: Logica.fecha()); try ponerCopia(suyo, Copia(mio: p)); return p }
        }
    }
    override func borrarProyecto(_ id: String) async throws {
        try await cerrojo.con {
            do { try await red { try await nube.borrarProyecto(id) } } catch let e as SinRed { guard let c = tengo(id), c.base == nil else { throw e } /* Nunca llegó a subirse. */ }
            try ponerCopia(id, nil)
        }
    }
    override func restaurar(_ version: Int) async throws -> ProyectoLleno? { try await cerrojo.con { let r = try await red { try await nube.restaurar(version) }; if let r { try ponerCopia(r.id, Copia(base: r)) }; return r } }

    /// Sube lo hecho sin conexión. Solo van los archivos cambiados, así que no pisa lo que otra persona haya tocado en los demás.
    private func subir(_ id: String, _ c: Copia, _ red: Paso<ProyectoLleno?>) async throws -> ProyectoLleno? {
        let mio = c.mio!; var b = c.base
        if b == nil {
            do { b = try await red { try await nube.crear(mio.contenido, equipo: mio.isTeam, id: id) } }
            // Ya se había creado y la respuesta no llegó.
            catch let e as ErrorServidor where e.dice("23505") || e.dice("duplicate") { b = try await red { try await nube.proyecto(id) }; if b == nil { throw e } }
            try ponerCopia(id, Copia(base: b, mio: mio))
        }
        let antes = b!.contenido, ahora = mio.contenido
        let poner = ahora.archivos.filter { antes.archivos[$0.key] != $0.value }, quitar = antes.archivos.keys.filter { ahora.archivos[$0] == nil }
        let nombre = ahora.nombre == antes.nombre ? nil : ahora.nombre, principal = ahora.principal == antes.principal ? nil : ahora.principal
        let r = poner.isEmpty && quitar.isEmpty && nombre == nil && principal == nil ? b : try await red { try await nube.guardar(id, poner: poner, quitar: quitar, nombre: nombre, principal: principal) }
        if let r { try ponerCopia(id, Copia(base: r)); return r }
        // Mientras no había conexión se borró o se perdió el permiso: lo escrito no se pierde.
        var copia = ahora; copia.nombre = mio.name.corta(70) + " (copia)"
        _ = try await red { try await nube.crear(copia, equipo: false, id: FuenteNube.nuevo()) }
        try ponerCopia(id, nil); alRescatar(mio.name); return nil
    }

    // ---- Extensiones y páginas ----
    override func extensiones() async throws -> [Agregado] { try await conCopia("extensiones", nube.extensiones) }
    override func misExtensiones() async throws -> [Puesta] { try await conCopia("puestas", nube.misExtensiones) }
    override func agregarExtension(_ id: String, _ permisos: [String]) async throws {
        try await red { try await nube.agregarExtension(id, permisos) }
        // Se descarga ya, para que funcione sin conexión aunque no se haya abierto. Si no puede, se bajará al abrirla.
        if disco.leer("extension:" + id) == nil { _ = try? await archivosExtension(id) }
    }
    override func quitarExtension(_ id: String) async throws { try await red { try await nube.quitarExtension(id) }; try disco.poner("extension:" + id, nil) }
    override func archivosExtension(_ id: String) async throws -> [String: String] { try await conCopia("extension:" + id, falta: "Esta extensión no se había abierto en este equipo. Necesita conexión la primera vez.") { try await nube.archivosExtension(id) } }
    /// Sin conexión se sabe quién es, pero no hay código: solo lo da el servidor.
    override func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro? {
        do { let r = try await red { try await nube.entrarExtension(id, aceptar: aceptar) }; if let r { try? disco.poner("registro:" + id, r.id) }; return r }
        catch let e as SinRed { guard let suyo = disco.leer("registro:" + id) else { throw e }; return Registro(id: suyo, codigo: "") }
    }
    override func personas(_ ids: [String]) async throws -> [String: Perfil] { Set(ids) == [persona] ? try await conCopia("yo") { try await nube.personas(ids) } : try await red { try await nube.personas(ids) } }
    override func store() async throws -> [Publicacion] { try await conCopia("store", nube.store) }
    override func leer(_ p: Publicacion) async throws -> [String: String] { try await conCopia("pagina:" + p.id, falta: "Esta página no se había abierto en este equipo. Necesita conexión la primera vez.") { try await nube.leer(p) } }

    private func datosDe(_ id: String) -> Datos { leido("datos:" + id) ?? Datos() }
    private func subirDatos(_ id: String, _ red: Paso<Void>) async throws {
        for (clave, valor) in datosDe(id).cola {
            // Si el servidor lo rechaza, insistir no serviría de nada.
            do { try await red { try await nube.escribirDato(id, comun: false, clave: clave, valor: valor == .nulo ? nil : valor) } } catch let e as SinRed { throw e } catch {}
            var d = datosDe(id); d.cola[clave] = nil; try poner("datos:" + id, d)
        }
        try marcarCola(id, false)
    }
    override func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension] {
        if comun { return try await red { try await nube.leerDatos(id, comun: true, clave: clave, exacta: exacta) } }
        return try await cerrojoDatos.con {
            do {
                if colas.contains(id) { try await subirDatos(id, red) }
                let lista = try await red { try await nube.leerDatos(id, comun: false, clave: clave, exacta: exacta) }; var d = datosDe(id)
                if exacta { d.valores[clave] = nil; if lista.isEmpty { d.vacias.insert(clave) } else { d.vacias.remove(clave) } }
                else { d.valores = d.valores.filter { !$0.key.hasPrefix(clave) }; d.vacias.subtract(lista.map(\.key)); if lista.count < Self.maximoLista { d.listas.insert(clave) } else { d.listas.remove(clave) } }
                for x in lista { d.valores[x.key] = x }
                try? poner("datos:" + id, d); return lista
            } catch let e as SinRed {
                let d = datosDe(id); if exacta ? !d.sabe(clave) : !d.cubre(clave) { throw e }
                return d.valores.values.filter { exacta ? $0.key == clave : $0.key.hasPrefix(clave) }.sorted { Logica.momento($0.updatedAt) > Logica.momento($1.updatedAt) }
            }
        }
    }
    override func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws {
        if comun { return try await red { try await nube.escribirDato(id, comun: true, clave: clave, valor: valor) } }
        try await cerrojoDatos.con {
            var subido = true; do { try await red { try await nube.escribirDato(id, comun: false, clave: clave, valor: valor) } } catch is SinRed { try marcarCola(id, true); subido = false }
            var d = datosDe(id)
            if let valor { d.valores[clave] = DatoExtension(key: clave, value: valor, author: nil, mine: true, updatedAt: Logica.fecha()); d.vacias.remove(clave) } else { d.valores[clave] = nil; d.vacias.insert(clave) }
            d.cola[clave] = subido ? nil : valor ?? .nulo
            if subido { try? poner("datos:" + id, d) } else { try poner("datos:" + id, d) }
        }
    }
}
