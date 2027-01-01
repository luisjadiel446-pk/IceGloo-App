import Foundation

/// Todo lo que las secciones piden fuera. La real es FuenteNube; las pruebas usan una inventada.
@MainActor protocol Fuente: AnyObject {
    var yo: String { get }
    var correo: String { get }
    /// El proyecto tiene cambios que solo están en este equipo.
    func soloAqui(_ id: String) -> Bool
    func proyectos() async throws -> [Proyecto]
    func proyecto(_ id: String) async throws -> ProyectoLleno?
    func cambiado(_ id: String) async throws -> String?
    func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno?
    func crear(_ contenido: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno
    func borrarProyecto(_ id: String) async throws
    func versiones(_ proyecto: String?, cuantas: Int) async throws -> [Version]
    func restaurar(_ version: Int) async throws -> ProyectoLleno?
    func invitados() async throws -> [Invitado]
    func invitar(_ proyecto: String, _ correo: String) async throws
    func quitarInvitado(_ proyecto: String, _ correo: String) async throws
    func personas(_ ids: [String]) async throws -> [String: Perfil]
    func foto(_ ruta: String?) -> String?
    func extensiones() async throws -> [Agregado]
    func misExtensiones() async throws -> [Puesta]
    func agregarExtension(_ id: String, _ permisos: [String]) async throws
    func quitarExtension(_ id: String) async throws
    func archivosExtension(_ id: String) async throws -> [String: String]
    func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension]
    func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws
    func publicarExtension(_ proyecto: String) async throws -> Bool
    func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro?
    func envios() async throws -> [Envio]
    func archivosEnvio(_ id: String) async throws -> [String: String]
    func revisarEnvio(_ id: String, _ bien: Bool, _ nota: String) async throws
    func desarrolladores() async throws -> [Desarrollador]
    func ponerDesarrollador(_ usuario: String, _ si: Bool) async throws
    func retirarExtension(_ id: String) async throws
    func store() async throws -> [Publicacion]
    func publicacionDe(_ proyecto: String) async throws -> Publicacion?
    func publicar(_ ficha: Ficha, icono: Data?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: [String: Data]) async throws
    func retirar(_ p: Publicacion) async throws
    func puntuar(_ id: String, _ estrellas: Int) async throws
    func anotarUso(_ id: String) async throws
    func usos() async throws -> [Uso]
    func enlaceArchivo(_ ruta: String) -> String
    func leer(_ p: Publicacion) async throws -> [String: String]
    func bajar(_ enlace: String) async throws -> Data
    func compilaciones() async throws -> [Compilacion]
    func compilar(_ proyecto: String, _ titulo: String, _ icono: Data?, _ plataforma: String) async throws
    func descarga(_ id: String) async throws -> Descarga
    func grupos() async throws -> [Grupo]
    func miembros() async throws -> [Miembro]
    func crearGrupo(_ nombre: String, _ descripcion: String) async throws -> Grupo
    func borrarGrupo(_ id: String) async throws
    func aceptarGrupo(_ id: String) async throws
    func quitarMiembro(_ grupo: String, _ persona: String) async throws
    /// false si no existe nadie con ese nombre.
    func invitarAlGrupo(_ grupo: String, _ usuario: String, _ rol: String) async throws -> Bool
    func ponerRol(_ grupo: String, _ persona: String, _ rol: String) async throws
    func proyectosDeGrupo(_ grupo: String) async throws -> [String]
    func compartir(_ grupo: String, _ proyecto: String) async throws
    func dejarDeCompartir(_ grupo: String, _ proyecto: String) async throws
    func mensajesGrupo(_ grupo: String) async throws -> [MensajeGrupo]
    func escribirGrupo(_ grupo: String, _ texto: String) async throws
    func proyectoIA() async throws -> String?
    func ponerProyectoIA(_ id: String) async throws
    func mensajesIA(_ proyecto: String) async throws -> [MensajeIA]
    func escribirIA(_ proyecto: String, _ texto: String) async throws
    func vaciarChat(_ proyecto: String) async throws
    func tareas(_ proyecto: String) async throws -> [Tarea]
    func nuevaTarea(_ proyecto: String, _ titulo: String) async throws
    func cambiarTarea(_ t: Tarea) async throws
    func borrarTarea(_ id: Int) async throws
    func memoria(_ proyecto: String) async throws -> Memoria
    func guardarMemoria(_ proyecto: String, _ m: Memoria) async throws
    func agentes(_ proyecto: String?) async throws -> [Agente]
    func guardarAgente(_ proyecto: String, _ a: Agente) async throws
    func modelos(_ proveedor: String, _ clave: String) async throws -> [String]
    func agregarIA(_ nombre: String, _ proveedor: String, _ clave: String, _ modelo: String, _ escribe: Bool) async throws
    func quitarIA(_ id: String) async throws
    func apps() async throws -> [AppConectada]
    func revocar(_ id: String) async throws
    func conexiones() async throws -> [ConexionMcp]
    func probarConexion(_ url: String) async throws -> PruebaMcp
    func guardarConexion(_ nombre: String, _ url: String) async throws
    func borrarConexion(_ id: String) async throws
    func terminales() async throws -> [SesionTerminal]
    func comandos() async throws -> [ComandoTerminal]
    func decidir(_ id: Int, _ si: Bool) async throws -> Bool
    func permisosTerminal() async throws -> [PermisoTerminal]
    func permitirTodo(_ id: Int) async throws -> Bool
    func quitarPermiso(_ ia: String) async throws -> Bool
    func automaticos() async throws -> Bool
    func ponerAutomaticos(_ si: Bool) async throws
    func totales() async throws -> Totales
    func articulos(soloPendientes: Bool, busca: String) async throws -> [ArticuloAdmin]
    func revisar(_ a: ArticuloAdmin, _ bien: Bool, _ motivo: String) async throws
    func ocultar(_ id: String, _ si: Bool) async throws
    func borrarArticulo(_ id: String) async throws
    func cuentas(_ busca: String) async throws -> [CuentaAdmin]
    func enviarRecuperacion(_ id: String) async throws
    func cambiarCorreoDe(_ id: String, _ correo: String) async throws
    func suspender(_ id: String, _ si: Bool) async throws
    func restablecerPerfil(_ id: String) async throws
    func registro(entero: Bool) async throws -> [Apunte]
}
