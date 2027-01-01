import Foundation

/// Pasa todo a otra fuente. Quien hereda cambia solo lo que le importa.
@MainActor class FuenteCon: Fuente {
    let nube: Fuente
    init(_ nube: Fuente) { self.nube = nube }
    var yo: String { nube.yo }
    var correo: String { nube.correo }
    func soloAqui(_ id: String) -> Bool { nube.soloAqui(id) }
    func proyectos() async throws -> [Proyecto] { try await nube.proyectos() }
    func proyecto(_ id: String) async throws -> ProyectoLleno? { try await nube.proyecto(id) }
    func cambiado(_ id: String) async throws -> String? { try await nube.cambiado(id) }
    func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? { try await nube.guardar(id, poner: poner, quitar: quitar, nombre: nombre, principal: principal) }
    func crear(_ contenido: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno { try await nube.crear(contenido, equipo: equipo, id: id) }
    func borrarProyecto(_ id: String) async throws { try await nube.borrarProyecto(id) }
    func versiones(_ proyecto: String?, cuantas: Int) async throws -> [Version] { try await nube.versiones(proyecto, cuantas: cuantas) }
    func restaurar(_ version: Int) async throws -> ProyectoLleno? { try await nube.restaurar(version) }
    func invitados() async throws -> [Invitado] { try await nube.invitados() }
    func invitar(_ proyecto: String, _ correo: String) async throws { try await nube.invitar(proyecto, correo) }
    func quitarInvitado(_ proyecto: String, _ correo: String) async throws { try await nube.quitarInvitado(proyecto, correo) }
    func personas(_ ids: [String]) async throws -> [String: Perfil] { try await nube.personas(ids) }
    func foto(_ ruta: String?) -> String? { nube.foto(ruta) }
    func extensiones() async throws -> [Agregado] { try await nube.extensiones() }
    func misExtensiones() async throws -> [Puesta] { try await nube.misExtensiones() }
    func agregarExtension(_ id: String, _ permisos: [String]) async throws { try await nube.agregarExtension(id, permisos) }
    func quitarExtension(_ id: String) async throws { try await nube.quitarExtension(id) }
    func archivosExtension(_ id: String) async throws -> [String: String] { try await nube.archivosExtension(id) }
    func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension] { try await nube.leerDatos(id, comun: comun, clave: clave, exacta: exacta) }
    func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws { try await nube.escribirDato(id, comun: comun, clave: clave, valor: valor) }
    func publicarExtension(_ proyecto: String) async throws -> Bool { try await nube.publicarExtension(proyecto) }
    func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro? { try await nube.entrarExtension(id, aceptar: aceptar) }
    func envios() async throws -> [Envio] { try await nube.envios() }
    func archivosEnvio(_ id: String) async throws -> [String: String] { try await nube.archivosEnvio(id) }
    func revisarEnvio(_ id: String, _ bien: Bool, _ nota: String) async throws { try await nube.revisarEnvio(id, bien, nota) }
    func desarrolladores() async throws -> [Desarrollador] { try await nube.desarrolladores() }
    func ponerDesarrollador(_ usuario: String, _ si: Bool) async throws { try await nube.ponerDesarrollador(usuario, si) }
    func retirarExtension(_ id: String) async throws { try await nube.retirarExtension(id) }
    func store() async throws -> [Publicacion] { try await nube.store() }
    func publicacionDe(_ proyecto: String) async throws -> Publicacion? { try await nube.publicacionDe(proyecto) }
    func publicar(_ ficha: Ficha, icono: Data?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: [String: Data]) async throws { try await nube.publicar(ficha, icono: icono, anterior: anterior, proyecto: proyecto, principal: principal, archivos: archivos) }
    func retirar(_ p: Publicacion) async throws { try await nube.retirar(p) }
    func puntuar(_ id: String, _ estrellas: Int) async throws { try await nube.puntuar(id, estrellas) }
    func anotarUso(_ id: String) async throws { try await nube.anotarUso(id) }
    func usos() async throws -> [Uso] { try await nube.usos() }
    func enlaceArchivo(_ ruta: String) -> String { nube.enlaceArchivo(ruta) }
    func leer(_ p: Publicacion) async throws -> [String: String] { try await nube.leer(p) }
    func bajar(_ enlace: String) async throws -> Data { try await nube.bajar(enlace) }
    func compilaciones() async throws -> [Compilacion] { try await nube.compilaciones() }
    func compilar(_ proyecto: String, _ titulo: String, _ icono: Data?, _ plataforma: String) async throws { try await nube.compilar(proyecto, titulo, icono, plataforma) }
    func descarga(_ id: String) async throws -> Descarga { try await nube.descarga(id) }
    func grupos() async throws -> [Grupo] { try await nube.grupos() }
    func miembros() async throws -> [Miembro] { try await nube.miembros() }
    func crearGrupo(_ nombre: String, _ descripcion: String) async throws -> Grupo { try await nube.crearGrupo(nombre, descripcion) }
    func borrarGrupo(_ id: String) async throws { try await nube.borrarGrupo(id) }
    func aceptarGrupo(_ id: String) async throws { try await nube.aceptarGrupo(id) }
    func quitarMiembro(_ grupo: String, _ persona: String) async throws { try await nube.quitarMiembro(grupo, persona) }
    func invitarAlGrupo(_ grupo: String, _ usuario: String, _ rol: String) async throws -> Bool { try await nube.invitarAlGrupo(grupo, usuario, rol) }
    func ponerRol(_ grupo: String, _ persona: String, _ rol: String) async throws { try await nube.ponerRol(grupo, persona, rol) }
    func proyectosDeGrupo(_ grupo: String) async throws -> [String] { try await nube.proyectosDeGrupo(grupo) }
    func compartir(_ grupo: String, _ proyecto: String) async throws { try await nube.compartir(grupo, proyecto) }
    func dejarDeCompartir(_ grupo: String, _ proyecto: String) async throws { try await nube.dejarDeCompartir(grupo, proyecto) }
    func mensajesGrupo(_ grupo: String) async throws -> [MensajeGrupo] { try await nube.mensajesGrupo(grupo) }
    func escribirGrupo(_ grupo: String, _ texto: String) async throws { try await nube.escribirGrupo(grupo, texto) }
    func proyectoIA() async throws -> String? { try await nube.proyectoIA() }
    func ponerProyectoIA(_ id: String) async throws { try await nube.ponerProyectoIA(id) }
    func mensajesIA(_ proyecto: String) async throws -> [MensajeIA] { try await nube.mensajesIA(proyecto) }
    func escribirIA(_ proyecto: String, _ texto: String) async throws { try await nube.escribirIA(proyecto, texto) }
    func vaciarChat(_ proyecto: String) async throws { try await nube.vaciarChat(proyecto) }
    func tareas(_ proyecto: String) async throws -> [Tarea] { try await nube.tareas(proyecto) }
    func nuevaTarea(_ proyecto: String, _ titulo: String) async throws { try await nube.nuevaTarea(proyecto, titulo) }
    func cambiarTarea(_ t: Tarea) async throws { try await nube.cambiarTarea(t) }
    func borrarTarea(_ id: Int) async throws { try await nube.borrarTarea(id) }
    func memoria(_ proyecto: String) async throws -> Memoria { try await nube.memoria(proyecto) }
    func guardarMemoria(_ proyecto: String, _ m: Memoria) async throws { try await nube.guardarMemoria(proyecto, m) }
    func agentes(_ proyecto: String?) async throws -> [Agente] { try await nube.agentes(proyecto) }
    func guardarAgente(_ proyecto: String, _ a: Agente) async throws { try await nube.guardarAgente(proyecto, a) }
    func modelos(_ proveedor: String, _ clave: String) async throws -> [String] { try await nube.modelos(proveedor, clave) }
    func agregarIA(_ nombre: String, _ proveedor: String, _ clave: String, _ modelo: String, _ escribe: Bool) async throws { try await nube.agregarIA(nombre, proveedor, clave, modelo, escribe) }
    func quitarIA(_ id: String) async throws { try await nube.quitarIA(id) }
    func apps() async throws -> [AppConectada] { try await nube.apps() }
    func revocar(_ id: String) async throws { try await nube.revocar(id) }
    func conexiones() async throws -> [ConexionMcp] { try await nube.conexiones() }
    func probarConexion(_ url: String) async throws -> PruebaMcp { try await nube.probarConexion(url) }
    func guardarConexion(_ nombre: String, _ url: String) async throws { try await nube.guardarConexion(nombre, url) }
    func borrarConexion(_ id: String) async throws { try await nube.borrarConexion(id) }
    func terminales() async throws -> [SesionTerminal] { try await nube.terminales() }
    func comandos() async throws -> [ComandoTerminal] { try await nube.comandos() }
    func decidir(_ id: Int, _ si: Bool) async throws -> Bool { try await nube.decidir(id, si) }
    func permisosTerminal() async throws -> [PermisoTerminal] { try await nube.permisosTerminal() }
    func permitirTodo(_ id: Int) async throws -> Bool { try await nube.permitirTodo(id) }
    func quitarPermiso(_ ia: String) async throws -> Bool { try await nube.quitarPermiso(ia) }
    func automaticos() async throws -> Bool { try await nube.automaticos() }
    func ponerAutomaticos(_ si: Bool) async throws { try await nube.ponerAutomaticos(si) }
    func totales() async throws -> Totales { try await nube.totales() }
    func articulos(soloPendientes: Bool, busca: String) async throws -> [ArticuloAdmin] { try await nube.articulos(soloPendientes: soloPendientes, busca: busca) }
    func revisar(_ a: ArticuloAdmin, _ bien: Bool, _ motivo: String) async throws { try await nube.revisar(a, bien, motivo) }
    func ocultar(_ id: String, _ si: Bool) async throws { try await nube.ocultar(id, si) }
    func borrarArticulo(_ id: String) async throws { try await nube.borrarArticulo(id) }
    func cuentas(_ busca: String) async throws -> [CuentaAdmin] { try await nube.cuentas(busca) }
    func enviarRecuperacion(_ id: String) async throws { try await nube.enviarRecuperacion(id) }
    func cambiarCorreoDe(_ id: String, _ correo: String) async throws { try await nube.cambiarCorreoDe(id, correo) }
    func suspender(_ id: String, _ si: Bool) async throws { try await nube.suspender(id, si) }
    func restablecerPerfil(_ id: String) async throws { try await nube.restablecerPerfil(id) }
    func registro(entero: Bool) async throws -> [Apunte] { try await nube.registro(entero: entero) }
}
