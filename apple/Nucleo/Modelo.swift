import Foundation
import Observation

enum Fase { case cargando, fuera, codigo, dentro, sinRed }
enum Apariencia: String, CaseIterable { case oscuro = "Oscuro", claro = "Claro", sistema = "Sistema" }
struct Cuenta: Codable, Equatable {
    var perfil: Perfil; var foto: String?; var correo: String; var correoPendiente: String?; var tieneClave = true; var google = false; var admin = false; var dev = false; var dosPasos: Bool?; var sesiones: [SesionActiva]?; var espacio: Int?
    var nombre: String { perfil.nombre }
    /// Quién puede crear extensiones.
    var crea: Bool { admin || dev }
}

/// La cuenta y en qué punto está la app. Las acciones devuelven el aviso que se enseña.
@MainActor @Observable final class Modelo {
    private static let malUsuario = "El nombre de usuario lleva de 3 a 20 letras minúsculas, números, punto o guion bajo."
    @ObservationIgnored private let nube: Nube
    @ObservationIgnored private let ajustes: Recuerdo
    @ObservationIgnored private let reloj: Reloj
    @ObservationIgnored private let disco: (String) -> Disco
    @ObservationIgnored private var local: FuenteLocal?
    @ObservationIgnored private var persona: String?
    @ObservationIgnored private var turno = 0
    @ObservationIgnored private var vida: Vida?
    @ObservationIgnored private var vigila: Task<Void, Never>?
    private var sb: Conexion { nube.conexion }

    private(set) var fase = Fase.cargando
    private(set) var cuenta: Cuenta?
    private(set) var resumen: Resumen?
    private(set) var cargando = false
    /// Fallo al cargar Inicio o la cuenta.
    private(set) var fallo: String?
    private(set) var avisoAcceso: Aviso?
    /// Las secciones de esta sesión. Al salir se tiran y no queda nada de la cuenta.
    private(set) var secciones: Secciones?
    private(set) var sinRed = false
    private(set) var reconectando = false
    var apariencia = Apariencia.oscuro { didSet { if apariencia != oldValue { ajustes.poner("tema", apariencia.rawValue) } } }
    var recordar: Bool { sb.recordar }
    private func ponerRecordar(_ si: Bool) { sb.recordar = si; ajustes.poner("recordar", si ? "si" : "no") }

    init(_ nube: Nube, _ ajustes: Recuerdo, reloj: Reloj = RelojReal(), disco: @escaping (String) -> Disco = { _ in DiscoEnMemoria() }) {
        self.nube = nube; self.ajustes = ajustes; self.reloj = reloj; self.disco = disco
        vista = ajustes.leer("version-vista"); apariencia = ajustes.leer("tema").flatMap(Apariencia.init) ?? .oscuro
        sb.recordar = ajustes.leer("recordar") != "no"
        sb.alCambiar = { [weak self] in self?.mirar() }
    }
    func empezar() async { await sb.empezar() }

    private func mirar() {
        switch sb.estado {
        case .cargando: fase = .cargando
        case .fuera: ajustes.poner("dentro", nil); vaciar(); fase = .fuera
        case .sinRed: if fase != .dentro { if let id = nube.usuario?.id, id == ajustes.leer("dentro") { entrar(id) } else { fase = .sinRed } }
        case .dentro:
            guard let id = nube.usuario?.id else { return }; if id != persona { vaciar(); persona = id }
            // Hasta que no se ponga el código, tampoco se entra sin conexión.
            if sb.faltaCodigo { ajustes.poner("dentro", nil); fase = .codigo } else { entrar(id) }
        }
    }
    /// Una extensión abierta desde su icono solo necesita la sesión. Lo demás espera a que se vea la app.
    @ObservationIgnored var soloExtension = false
    /// Con la sesión al día. O caducada y sin conexión para renovarla, si esta persona ya había entrado del todo en este equipo.
    private func entrar(_ id: String) {
        if id != persona { vaciar(); persona = id }
        if secciones == nil {
            let v = Vida(), suya = FuenteLocal(nube.fuente, disco(id), id), s = Secciones(suya, v, DePersona(ajustes, id), reloj); vida = v; local = suya; secciones = s
            suya.alCambiar = { [weak self, weak suya] in if let self, let suya, self.local === suya { self.sinRed = suya.sinRed } }
            suya.alRescatar = { [weak s] n in s?.taller.fallo("Ya no puedes escribir en «\(n)». Lo que hiciste sin conexión está en «\(n) (copia)».") }
            vigila = Task { [weak self] in await self?.vigilar(suya, v) }
        }
        ajustes.poner("dentro", id); avisoAcceso = nil
        let primera = fase != .dentro || cuenta == nil; if fase != .dentro { fase = .dentro }
        if primera { if !soloExtension { Task { await cargar() } }; secciones!.extensiones.cargar(callada: true) }
    }
    private func vigilar(_ l: FuenteLocal, _ v: Vida) async {
        if l.porSubir { await reconectar() }
        while v.viva { do { try await reloj.esperar(10) } catch { return }; if v.viva && l.sinRed { await reconectar() } }
    }
    /// Si ha vuelto la conexión, sube lo que esperaba y pone todo al día.
    func reconectar() async {
        guard !reconectando, let l = local, let s = secciones else { return }
        reconectando = true; defer { reconectando = false }
        let antes = l.sinRed; guard await l.reconectar(), antes, secciones === s else { return }
        Task { await cargar() }; s.extensiones.cargar(callada: true); if s.tienda.lista { s.tienda.cargar(callada: true) }; await s.taller.volver()
    }
    /// Hay cambios que se perderían al salir.
    func quedaSinSubir() async -> Bool {
        guard let l = local, let s = secciones else { return false }
        let intento = Task { await s.taller.guardar(); if l.porSubir { _ = await l.reconectar() } }
        await withCheckedContinuation { (c: CheckedContinuation<Void, Never>) in
            var sigue = true; func acabar() { if sigue { sigue = false; c.resume() } }
            Task { await intento.value; acabar() }; Task { try? await Task.sleep(nanoseconds: 5_000_000_000); acabar() }
        }
        return l.porSubir || [.pendiente, .guardando, .fallo].contains(s.taller.estado)
    }
    private final class DePersona: Recuerdo {
        private let todo: Recuerdo, persona: String
        init(_ t: Recuerdo, _ p: String) { todo = t; persona = p }
        func leer(_ nombre: String) -> String? { todo.leer("\(persona):\(nombre)") }
        func poner(_ nombre: String, _ valor: String?) { todo.poner("\(persona):\(nombre)", valor) }
    }
    private func vaciar() { turno += 1; vida?.cortar(); vigila?.cancel(); vida = nil; local = nil; sinRed = false; secciones = nil; persona = nil; cuenta = nil; resumen = nil; fallo = nil; cargando = false }

    func cargar() async {
        turno += 1; let mio = turno; cargando = true; fallo = nil
        do {
            guard let l = local else { return }
            // Lo de la última vez, si no hay conexión. Lo que caduca en minutos no se enseña.
            var c = try await l.conCopia("cuenta") { () -> Cuenta in try await self.leerCuenta(); guard var c = self.cuenta else { throw CancellationError() }; c.sesiones = nil; c.espacio = nil; return c }
            if mio == turno { c.sesiones = cuenta?.sesiones; c.espacio = cuenta?.espacio; cuenta = c }
            var r = try await l.conCopia("resumen", nube.resumen)
            if l.sinRed { r.proyectos = (try? await l.proyectos()) ?? []; r.comandos = []; r.invitaciones = 0; r.terminal = false }
            if mio == turno { resumen = r }
        } catch { if mio == turno { fallo = Self.explicar(error) } }
        if mio == turno { cargando = false }
    }
    /// Actualiza Inicio y los avisos sin enseñar que se está cargando.
    func refrescar() async {
        if fase != .dentro || cargando || cuenta == nil || sinRed { return }
        let mio = turno; if let r = try? await nube.resumen(), mio == turno { if resumen != r { resumen = r }; if fallo != nil { fallo = nil } }
    }
    private func leerCuenta() async throws {
        let id = persona, antes = cuenta, perfil = try await nube.perfil()
        var admin = antes?.admin; if admin == nil { admin = try await nube.esAdmin() }
        let dev = try await nube.esDev(); guard let u = nube.usuario, persona == id else { return }
        func con(_ p: String) -> Bool { u.identities.contains { $0.provider == p } }
        cuenta = Cuenta(perfil: perfil, foto: nube.fuente.foto(perfil.avatar), correo: u.email ?? "", correoPendiente: (u.newEmail ?? "").isEmpty ? nil : u.newEmail, tieneClave: con("email"), google: con("google"), admin: admin ?? false, dev: dev, dosPasos: cuenta?.dosPasos, sesiones: cuenta?.sesiones, espacio: cuenta?.espacio)
    }
    /// Lo que solo hace falta en Ajustes. Lo que falle se queda como «Comprobando…».
    func cargarSeguridad() async {
        let id = persona
        @Sendable @MainActor func uno<T: Sendable>(_ leer: @escaping @Sendable @MainActor () async throws -> T, _ poner: @escaping @Sendable (inout Cuenta, T) -> Void) async { if let v = try? await leer(), persona == id, var c = cuenta { poner(&c, v); cuenta = c } }
        async let a: Void = uno({ try await self.nube.factorActivo() }) { $0.dosPasos = $1 != nil }; async let b: Void = uno({ try await self.nube.sesiones() }) { $0.sesiones = $1 }; async let c: Void = uno({ try await self.nube.espacio() }) { $0.espacio = $1 }
        _ = await (a, b, c)
    }

    private static func explicar(_ e: Error, _ accion: Accion = .otra) -> String { if let e = e as? ErrorServidor { return Logica.mensajeError(e.texto, e.codigo, accion) }; return Seccion.explicar(e) }
    private func intenta(_ accion: Accion = .otra, _ hacer: () async throws -> Aviso) async -> Aviso { do { return try await hacer() } catch { return Self.mal(Self.explicar(error, accion)) } }
    private static func mal(_ t: String) -> Aviso { Aviso(t, error: true) }

    // ---- Acceso ----
    func entrar(_ texto: String, _ clave: String, recordar: Bool) async -> Aviso {
        avisoAcceso = nil
        guard let correo = Logica.correoDeAcceso(texto) else { return Self.mal("Escribe un correo válido.") }
        if clave.isEmpty { return Self.mal("Escribe tu contraseña.") }
        ponerRecordar(recordar)
        return await intenta(.entrar) { try await sb.entrar(correo, clave); return Aviso("Acceso confirmado.") }
    }
    func entrarConGoogle(recordar: Bool, _ abrir: (String) async -> Bool) async -> Aviso { avisoAcceso = nil; ponerRecordar(recordar); return await abrir(sb.empezarGoogle()) ? Aviso("Termina de entrar en el navegador. Volverás aquí solo.") : Self.mal("No se pudo abrir el navegador.") }

    /// La versión publicada, si es más nueva que esta.
    private(set) var versionNueva: String?
    private var vista: String?
    /// En Inicio deja de salir al pulsar «Ahora no»; en la campana sigue.
    var avisaVersion: Bool { versionNueva != nil && versionNueva != vista }
    func dejarVersion() { vista = versionNueva; ajustes.poner("version-vista", vista) }
    func mirarVersion(_ actual: String, _ tubo: Tubo = TuboReal(segundos: 15)) async { if let v = await Actualizacion.leer(tubo) { versionNueva = Actualizacion.esNueva(v, actual) ? v : nil } }

    /// Ficha de la Store que pidió un enlace y aún no se ha enseñado. Espera a que se entre en la cuenta.
    var ficha: String?
    func recibir(_ enlace: String) async { if let id = Logica.fichaDeEnlace(enlace) { ficha = id } else { await volverDeGoogle(enlace) } }
    /// Vuelta del navegador.
    func volverDeGoogle(_ enlace: String?) async {
        if fase == .dentro { return }
        guard let codigo = Logica.codigoDeEnlace(enlace) else { avisoAcceso = Self.mal(enlace?.contains("error=server_error") == true ? "El acceso con Google no funciona ahora. Entra con tu correo; si nunca pusiste contraseña, créala con «¿La olvidaste?»." : "No se completó el acceso con Google."); return }
        avisoAcceso = Aviso("Comprobando tu acceso…")
        do { try await sb.terminarGoogle(codigo) } catch { avisoAcceso = Self.mal(error is Desconectado ? Self.explicar(error) : "Ese acceso ya no es válido. Vuelve a intentarlo.") }
    }
    func registrar(_ correo: String, _ usuario: String, _ clave: String) async -> Aviso {
        avisoAcceso = nil; let correo = correo.limpia
        if !Logica.correoValido(correo) { return Self.mal("Escribe un correo válido.") }
        if !Logica.usuarioValido(usuario) { return Self.mal(Self.malUsuario) }
        if clave.count < Logica.claveMinima { return Self.mal("La contraseña necesita \(Logica.claveMinima) caracteres o más.") }
        return await intenta(.registro) {
            if !(try await nube.nombreLibre(usuario)) { return Self.mal("Ese nombre de usuario ya está en uso.") }
            try await sb.registrar(correo, clave, usuario); return Aviso("Si el correo puede registrarse, te llegará un enlace de verificación. Ábrelo y vuelve para entrar.")
        }
    }
    func recuperar(_ correo: String) async -> Aviso {
        avisoAcceso = nil; if !Logica.correoValido(correo.limpia) { return Self.mal("Escribe un correo válido.") }
        return await intenta { try await sb.recuperar(correo.limpia); return Aviso("Si el correo tiene cuenta, te llegará un enlace para cambiar la contraseña.") }
    }
    func comprobarCodigo(_ codigo: String) async -> Aviso { await intenta { try await nube.comprobarCodigo(codigo); return Aviso("Código correcto.") } }
    func reintentar() async { fase = .cargando; await sb.reintentar() }
    /// Sin conexión también hay que poder salir: se borra la sesión de este equipo.
    func salir() async { vida?.cortar(); turno += 1; await local?.olvidar(); do { try await sb.salir() } catch { sb.olvidar() } }

    // ---- Ajustes ----
    func guardarPerfil(_ usuario: String, _ nombre: String, _ bio: String) async -> Aviso {
        if !Logica.usuarioValido(usuario) { return Self.mal(Self.malUsuario) }
        return await intenta {
            do { try await nube.guardarPerfil(usuario, nombre.limpia, bio.limpia) }
            catch let e as ErrorServidor where e.dice("23505") || e.dice("duplicate") { return Self.mal("Ese nombre de usuario ya está en uso.") }
            catch let e as ErrorServidor where e.dice("reservado") { return Self.mal("Ese nombre de usuario está reservado.") }
            try await leerCuenta(); return Aviso("Perfil guardado.")
        }
    }
    /// jpeg: ya recortada, o nil para quitarla.
    func cambiarFoto(_ jpeg: Data?) async -> Aviso { await intenta { try await nube.cambiarFoto(cuenta?.perfil.avatar, jpeg); try await leerCuenta(); return Aviso(jpeg == nil ? "Foto quitada." : "Foto guardada.") } }
    private func claveMala(_ clave: String) async throws -> Aviso? {
        guard cuenta?.tieneClave == true else { return nil }
        do { try await sb.comprobarClave(nube.usuario?.email ?? "", clave); return nil }
        catch let e as ErrorServidor { return Self.mal(e.codigo == 429 || e.codigo >= 500 ? Self.explicar(e) : "La contraseña actual no es correcta.") }
    }
    func cambiarCorreo(_ nuevo: String, _ clave: String) async -> Aviso {
        let correo = nuevo.limpia.lowercased(); if !Logica.correoValido(correo) || correo == cuenta?.correo { return Self.mal("Escribe un correo nuevo válido.") }
        return await intenta { if let malo = try await claveMala(clave) { return malo }; try await sb.cambiarUsuario(["email": .texto(correo)]); try await leerCuenta(); return Aviso("Revisa tu correo actual y el nuevo para confirmar el cambio.") }
    }
    func cambiarClave(_ actual: String, _ nueva: String, _ repetida: String) async -> Aviso {
        if nueva.count < Logica.claveMinima { return Self.mal("La contraseña nueva necesita \(Logica.claveMinima) caracteres o más.") }
        if nueva != repetida { return Self.mal("Las dos contraseñas nuevas no coinciden.") }
        return await intenta { if let malo = try await claveMala(actual) { return malo }; try await sb.cambiarUsuario(["password": .texto(nueva)]); return Aviso("Contraseña actualizada.") }
    }
    func empezarDosPasos() async -> (AltaDosPasos?, Aviso) { do { return (try await sb.empezarDosPasos(), Aviso("Escanea el código o copia la clave en tu app de autenticación.")) } catch { return (nil, Self.mal(Self.explicar(error))) } }
    func activarDosPasos(_ alta: AltaDosPasos, _ codigo: String) async -> Aviso { await intenta { try await nube.comprobarCodigo(codigo, factor: alta.factor); cuenta?.dosPasos = true; return Aviso("Verificación en dos pasos activada.") } }
    func quitarDosPasos(_ codigo: String) async -> Aviso { await intenta { try await nube.comprobarCodigo(codigo); try await nube.quitarDosPasos(); cuenta?.dosPasos = false; return Aviso("Verificación en dos pasos quitada.") } }
    func cerrarOtras() async -> Aviso { await intenta { try await sb.salirDeOtras(); let s = try await nube.sesiones(); cuenta?.sesiones = s; return Aviso("Se han cerrado las demás sesiones. Pueden tardar hasta una hora en dejar de funcionar.") } }
}
