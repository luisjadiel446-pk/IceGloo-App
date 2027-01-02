package com.icegloo.app.datos

import com.icegloo.app.logica.Contenido
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject

@Serializable data class ProyectoLleno(
    val id: String, @SerialName("owner_id") val dueno: String, val name: String, val files: Map<String, String> = emptyMap(),
    @SerialName("main_file") val principal: String? = null, @SerialName("is_team") val equipo: Boolean = false, @SerialName("updated_at") val cambiado: String,
) { val contenido get() = Contenido(name, principal, files) }
@Serializable data class Version(
    val id: Long, @SerialName("project_id") val proyecto: String, val path: String, @SerialName("saved_by") val autor: String? = null,
    @SerialName("by_ai") val ia: Boolean = false, @SerialName("created_at") val fecha: String,
)
@Serializable data class Invitado(@SerialName("project_id") val proyecto: String, val email: String)

@Serializable data class Archivo(val name: String, val path: String)
@Serializable data class Publicacion(
    val id: String, @SerialName("owner_id") val dueno: String, val title: String, val description: String = "", val category: String,
    val images: List<String> = emptyList(), val files: List<Archivo> = emptyList(), val downloads: Long = 0, val rating: Double = 0.0, val votes: Long = 0,
    @SerialName("main_file") val principal: String? = null, val version: String = "", val orientation: String = "any", val fullscreen: Boolean = false,
    val review: String = "aprobado", @SerialName("review_note") val nota: String = "", @SerialName("project_id") val proyecto: String? = null,
)
/** Lo que se rellena al publicar. */
data class Ficha(val titulo: String, val descripcion: String, val categoria: String, val version: String, val orientacion: String = "any", val completa: Boolean = false)
@Serializable data class Uso(@SerialName("item_id") val publicacion: String, val day: String, val uses: Long)
@Serializable data class Compilacion(val id: String, val title: String, val status: String, @SerialName("created_at") val creado: String, val platform: String = "apk")

/** Lo que se descarga en vez de abrirse en el visor, y pasa por revisión. */
fun esDescarga(categoria: String) = categoria == "apk" || categoria == "windows"
@Serializable data class Descarga(val url: String, val name: String)

@Serializable data class Grupo(val id: String, val name: String, val description: String = "", @SerialName("owner_id") val dueno: String)
@Serializable data class Miembro(@SerialName("group_id") val grupo: String, @SerialName("user_id") val persona: String, val role: String = "member", val status: String = "active")
@Serializable data class MensajeGrupo(val id: Long, @SerialName("user_id") val autor: String, val content: String, @SerialName("created_at") val fecha: String)

@Serializable data class MensajeIA(val id: Long, @SerialName("author_client") val cliente: String? = null, @SerialName("author_name") val autor: String, val content: String, @SerialName("created_at") val fecha: String)
@Serializable data class Tarea(val id: Long, val title: String, val assignee: String? = null, val status: String)
@Serializable data class Memoria(val summary: String = "", val done: String = "", val pending: String = "")
/** Una IA del equipo. [proveedor] solo en las que funcionan con tu clave de API. */
data class Agente(val id: String, val alias: String, val rol: String = "", val coordina: Boolean = false, val proveedor: String? = null, val modelo: String? = null, val fallo: String? = null)
@Serializable data class AppConectada(
    val id: String, @SerialName("client_name") val nombre: String? = null, @SerialName("can_write") val escribe: Boolean = false, @SerialName("can_publish") val publica: Boolean = false,
    @SerialName("created_at") val creado: String, @SerialName("last_used_at") val usado: String? = null,
)
@Serializable data class Herramienta(val name: String, val description: String = "")
@Serializable data class PruebaMcp(@SerialName("server_name") val nombre: String = "", @SerialName("server_version") val version: String = "", val tools: List<Herramienta> = emptyList())
@Serializable data class ConexionMcp(val id: String, val name: String, val url: String, val tools: List<Herramienta> = emptyList(), @SerialName("tested_at") val probada: String)

@Serializable data class SesionTerminal(@SerialName("project_id") val proyecto: String, val isolated: Boolean, @SerialName("seen_at") val vista: String, /** La da «icegloo servir». Sin ella es la terminal que pregunta por cada comando. */ val session: String? = null, val info: String = "")
@Serializable data class PermisoTerminal(@SerialName("client_id") val ia: String, val name: String, val session: String)
@Serializable data class ComandoTerminal(
    val id: Long, @SerialName("project_id") val proyecto: String, @SerialName("author_name") val autor: String, val command: String, val status: String,
    val decision: String? = null, val output: String? = null, @SerialName("exit_code") val codigo: Int? = null, @SerialName("created_at") val creado: String, val folder: String = "",
)

@Serializable data class Totales(val users: Long = 0, val suspended: Long = 0, val items: Long = 0, val hidden: Long = 0, val pending: Long = 0)
@Serializable data class ArticuloAdmin(
    val id: String, val title: String, val description: String = "", val category: String, val version: String = "", val files: List<Archivo> = emptyList(),
    val hidden: Boolean = false, val review: String = "aprobado", val owner: String = "", @SerialName("created_at") val creado: String,
)
@Serializable data class CuentaAdmin(val id: String, val email: String, val username: String, val suspended: Boolean, @SerialName("last_sign_in_at") val vista: String? = null)
@Serializable data class Apunte(val slot: Int, val action: String, val target: String, @SerialName("created_at") val fecha: String)

@Serializable data class Agregado(
    val id: String, val name: String, val description: String = "", val version: String = "", val permissions: List<String> = emptyList(),
    val section: String? = null, val theme: JsonObject? = null, val published: Boolean = true,
    val kind: String = if (section != null) "pesada" else "ligera", val panel: String? = null, @SerialName("panel_height") val alto: Int = 180, val tool: String? = null,
    val icon: String? = null, @SerialName("fullscreen") val completa: Boolean = false, @SerialName("owner_id") val dueno: String = "",
) { val pesada get() = kind == "pesada" }
/** Lo que un desarrollador ha mandado a revisar. */
@Serializable data class Envio(
    val id: String, val name: String, val description: String = "", val version: String = "", val permissions: List<String> = emptyList(), val kind: String = "ligera",
    val section: String? = null, val panel: String? = null, val tool: String? = null, val status: String = "pendiente", @SerialName("note") val nota: String = "",
    @SerialName("owner_id") val dueno: String = "", @SerialName("updated_at") val fecha: String = "",
)
@Serializable data class Desarrollador(val username: String, @SerialName("created_at") val desde: String)
/** El registro en una extensión: su identificador solo vale en ella y el código, una vez. */
@Serializable data class Registro(val id: String, val codigo: String)
@Serializable data class Puesta(@SerialName("extension_id") val extension: String, val granted: List<String>)
@Serializable data class DatoExtension(val key: String, val value: JsonElement, val author: String? = null, val mine: Boolean, @SerialName("updated_at") val fecha: String)

/** Un fallo con un texto que ya se puede enseñar. */
open class Explicado(texto: String) : Exception(texto)

/** Lo que las secciones piden al servidor. En las pruebas se cambia por datos fijos. */
interface Fuente {
    val yo: String
    val correo: String

    suspend fun proyectos(): List<Proyecto>
    suspend fun proyecto(id: String): ProyectoLleno?
    suspend fun cambiado(id: String): String?
    /** null si no se tiene permiso para escribir. */
    suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno?
    suspend fun crear(contenido: Contenido, equipo: Boolean, id: String? = null): ProyectoLleno
    /** Tiene cambios que aún no han llegado al servidor. */
    fun soloAqui(id: String): Boolean = false
    suspend fun borrarProyecto(id: String)
    suspend fun versiones(proyecto: String?, cuantas: Long): List<Version>
    suspend fun restaurar(version: Long): ProyectoLleno?
    suspend fun invitados(): List<Invitado>
    suspend fun invitar(proyecto: String, correo: String)
    suspend fun quitarInvitado(proyecto: String, correo: String)
    suspend fun personas(ids: Collection<String>): Map<String, Perfil>
    fun foto(ruta: String?): String?

    suspend fun store(): List<Publicacion>
    suspend fun publicacionDe(proyecto: String): Publicacion?
    suspend fun publicar(ficha: Ficha, icono: ByteArray?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: List<Pair<String, ByteArray>>)
    suspend fun retirar(p: Publicacion)
    suspend fun puntuar(id: String, estrellas: Int)
    suspend fun anotarUso(id: String)
    suspend fun usos(): List<Uso>
    fun enlaceArchivo(ruta: String): String
    suspend fun leer(p: Publicacion): Map<String, String>
    suspend fun compilaciones(): List<Compilacion>
    suspend fun compilar(proyecto: String, titulo: String, icono: ByteArray?, plataforma: String)
    suspend fun descarga(id: String): Descarga
    suspend fun bajar(enlace: String): ByteArray

    suspend fun grupos(): List<Grupo>
    suspend fun miembros(): List<Miembro>
    suspend fun crearGrupo(nombre: String, descripcion: String): Grupo
    suspend fun borrarGrupo(id: String)
    suspend fun aceptarGrupo(id: String)
    suspend fun quitarMiembro(grupo: String, persona: String)
    /** false si nadie se llama así. */
    suspend fun invitarAlGrupo(grupo: String, usuario: String, rol: String): Boolean
    suspend fun ponerRol(grupo: String, persona: String, rol: String)
    suspend fun proyectosDeGrupo(grupo: String): List<String>
    suspend fun compartir(grupo: String, proyecto: String)
    suspend fun dejarDeCompartir(grupo: String, proyecto: String)
    suspend fun mensajesGrupo(grupo: String): List<MensajeGrupo>
    suspend fun escribirGrupo(grupo: String, texto: String)

    suspend fun proyectoIA(): String?
    suspend fun ponerProyectoIA(id: String)
    suspend fun mensajesIA(proyecto: String): List<MensajeIA>
    suspend fun escribirIA(proyecto: String, texto: String)
    suspend fun vaciarChat(proyecto: String)
    suspend fun tareas(proyecto: String): List<Tarea>
    suspend fun nuevaTarea(proyecto: String, titulo: String)
    suspend fun cambiarTarea(t: Tarea)
    suspend fun borrarTarea(id: Long)
    suspend fun memoria(proyecto: String): Memoria
    suspend fun guardarMemoria(proyecto: String, m: Memoria)
    suspend fun agentes(proyecto: String?): List<Agente>
    suspend fun guardarAgente(proyecto: String, a: Agente)
    suspend fun modelos(proveedor: String, clave: String): List<String>
    suspend fun agregarIA(nombre: String, proveedor: String, clave: String, modelo: String, escribe: Boolean)
    suspend fun quitarIA(id: String)
    suspend fun apps(): List<AppConectada>
    suspend fun revocar(id: String)
    suspend fun conexiones(): List<ConexionMcp>
    suspend fun probarConexion(url: String): PruebaMcp
    suspend fun guardarConexion(nombre: String, url: String)
    suspend fun borrarConexion(id: String)

    suspend fun extensiones(): List<Agregado>
    suspend fun misExtensiones(): List<Puesta>
    suspend fun agregarExtension(id: String, permisos: List<String>)
    suspend fun quitarExtension(id: String)
    suspend fun archivosExtension(id: String): Map<String, String>
    suspend fun leerDatos(id: String, comun: Boolean, clave: String, exacta: Boolean): List<DatoExtension>
    /** Con JsonNull se borra. */
    suspend fun escribirDato(id: String, comun: Boolean, clave: String, valor: JsonElement)
    /** true si ya está en la Store; false si queda esperando revisión. */
    suspend fun publicarExtension(proyecto: String): Boolean
    suspend fun entrarExtension(id: String, aceptar: Boolean): Registro?
    suspend fun envios(): List<Envio>
    suspend fun archivosEnvio(id: String): Map<String, String>
    suspend fun revisarEnvio(id: String, bien: Boolean, nota: String)
    suspend fun desarrolladores(): List<Desarrollador>
    suspend fun ponerDesarrollador(usuario: String, si: Boolean)
    suspend fun pros(): List<Desarrollador>
    suspend fun ponerPro(usuario: String, si: Boolean)
    suspend fun retirarExtension(id: String)

    suspend fun terminales(): List<SesionTerminal>
    suspend fun comandos(): List<ComandoTerminal>
    suspend fun permisosTerminal(): List<PermisoTerminal>
    suspend fun permitirTodo(id: Long): Boolean
    suspend fun quitarPermiso(ia: String): Boolean
    suspend fun decidir(id: Long, si: Boolean): Boolean
    suspend fun automaticos(): Boolean
    suspend fun ponerAutomaticos(si: Boolean)

    suspend fun totales(): Totales
    suspend fun articulos(soloPendientes: Boolean, busca: String): List<ArticuloAdmin>
    suspend fun revisar(a: ArticuloAdmin, bien: Boolean, motivo: String)
    suspend fun ocultar(id: String, si: Boolean)
    suspend fun borrarArticulo(id: String)
    suspend fun cuentas(busca: String): List<CuentaAdmin>
    suspend fun enviarRecuperacion(id: String)
    suspend fun cambiarCorreoDe(id: String, correo: String)
    suspend fun suspender(id: String, si: Boolean)
    suspend fun restablecerPerfil(id: String)
    suspend fun registro(entero: Boolean): List<Apunte>
}
