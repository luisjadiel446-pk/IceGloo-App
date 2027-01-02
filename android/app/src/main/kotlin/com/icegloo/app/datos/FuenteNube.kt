package com.icegloo.app.datos

import com.icegloo.app.BuildConfig
import com.icegloo.app.logica.Contenido
import io.github.jan.supabase.SupabaseClient
import io.github.jan.supabase.auth.auth
import io.github.jan.supabase.postgrest.from
import io.github.jan.supabase.postgrest.postgrest
import io.github.jan.supabase.postgrest.query.Columns
import io.github.jan.supabase.postgrest.query.Order
import io.github.jan.supabase.storage.storage
import io.ktor.client.HttpClient
import io.ktor.client.engine.okhttp.OkHttp
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.timeout
import io.ktor.client.request.bearerAuth
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.post
import io.ktor.client.request.put
import io.ktor.client.request.setBody
import io.ktor.client.statement.HttpResponse
import io.ktor.client.statement.bodyAsBytes
import io.ktor.client.statement.bodyAsText
import io.ktor.http.ContentType
import io.ktor.http.content.ByteArrayContent
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.*
import java.time.Instant
import java.util.Base64
import java.util.UUID

@Serializable private data class Fila(val id: String)
@Serializable private data class Cambio(@SerialName("updated_at") val cambiado: String)
@Serializable private data class Enlazado(@SerialName("project_id") val proyecto: String)
@Serializable private data class Ficho(@SerialName("client_id") val cliente: String? = null, @SerialName("client_name") val nombre: String? = null)
@Serializable private data class AgenteApi(@SerialName("client_id") val cliente: String, val provider: String, val model: String, @SerialName("last_error") val fallo: String? = null)
@Serializable private data class Puesto(@SerialName("client_id") val cliente: String, val alias: String, val role: String = "", val coordinator: Boolean = false, @SerialName("project_id") val proyecto: String? = null)
@Serializable private data class Sitio(val path: String, val url: String, val headers: Map<String, String>)
@Serializable private data class Archivos(val files: Map<String, String>)
@Serializable private data class Auto(val auto: Boolean)

private const val MCP = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/mcp"
private const val CAMPOS = "id, owner_id, name, files, main_file, is_team, updated_at"
private val JSON = Json { ignoreUnknownKeys = true; coerceInputValues = true }

/** La misma base de datos que usa Windows. Los permisos los aplica el servidor. */
class FuenteNube(private val sb: SupabaseClient) : Fuente {
    override val yo get() = checkNotNull(sb.auth.currentUserOrNull()) { "Sin sesión" }.id
    override val correo get() = sb.auth.currentUserOrNull()?.email.orEmpty().lowercase()
    private val http by lazy { HttpClient(OkHttp) { install(HttpTimeout) { connectTimeoutMillis = 20_000; requestTimeoutMillis = 120_000; socketTimeoutMillis = 60_000 } } }

    /** Llama a una función del servidor con la sesión actual. */
    private suspend fun pedir(url: String, cuerpo: JsonObjectBuilder.() -> Unit): JsonElement {
        val respuesta = http.post(url) { bearerAuth(sb.auth.currentAccessTokenOrNull().orEmpty()); contentType(ContentType.Application.Json); setBody(buildJsonObject(cuerpo).toString()) }
        val json = runCatching { JSON.parseToJsonElement(respuesta.bodyAsText()) }.getOrNull()
        if (!respuesta.status.isSuccess() || json == null) throw Explicado(((json as? JsonObject)?.get("error") as? JsonPrimitive)?.contentOrNull ?: "El servidor no respondió. Inténtalo de nuevo.")
        return json
    }
    private suspend fun funcion(nombre: String, cuerpo: JsonObjectBuilder.() -> Unit) = pedir("${BuildConfig.SUPABASE_URL}/functions/v1/$nombre", cuerpo)
    private suspend fun admin(cuerpo: JsonObjectBuilder.() -> Unit) = funcion("admin", cuerpo).jsonObject.getValue("result")
    private suspend fun apk(cuerpo: JsonObjectBuilder.() -> Unit) = funcion("apk-build", cuerpo).jsonObject.getValue("result")
    private inline fun <reified T> JsonElement.como(): T = JSON.decodeFromJsonElement(this)

    // ---- Extensiones ----
    override suspend fun extensiones() = sb.from("ice_extensions").select(Columns.raw("id, name, description, version, permissions, section, theme, published, kind, panel, panel_height, tool, icon, fullscreen, owner_id")) { order("updated_at", Order.DESCENDING); limit(200) }.decodeList<Agregado>()
    override suspend fun misExtensiones() = sb.from("ice_extension_users").select(Columns.raw("extension_id, granted")).decodeList<Puesta>()
    override suspend fun agregarExtension(id: String, permisos: List<String>) { sb.postgrest.rpc("add_extension", buildJsonObject { put("p_id", id); putJsonArray("p_granted") { permisos.forEach { add(it) } } }) }
    override suspend fun quitarExtension(id: String) { sb.from("ice_extension_users").delete { filter { eq("extension_id", id); eq("user_id", yo) } } }
    override suspend fun archivosExtension(id: String) = sb.from("ice_extensions").select(Columns.raw("files")) { filter { eq("id", id) } }.decodeSingleOrNull<Archivos>()?.files ?: throw Explicado("Esa extensión ya no está disponible.")
    override suspend fun leerDatos(id: String, comun: Boolean, clave: String, exacta: Boolean) = sb.postgrest.rpc("extension_read", buildJsonObject { put("p_id", id); put("p_shared", comun); put("p_key", clave); put("p_exact", exacta) }).decodeList<DatoExtension>()
    override suspend fun escribirDato(id: String, comun: Boolean, clave: String, valor: JsonElement) { sb.postgrest.rpc("extension_write", buildJsonObject { put("p_id", id); put("p_shared", comun); put("p_key", clave); put("p_value", valor) }) }
    override suspend fun publicarExtension(proyecto: String) = sb.postgrest.rpc("publish_extension", buildJsonObject { put("p_project", proyecto) }).data.trim() != "null"
    override suspend fun entrarExtension(id: String, aceptar: Boolean) = sb.postgrest.rpc("extension_login", buildJsonObject { put("p_id", id); put("p_accept", aceptar) }).data.let { Json.decodeFromString<Registro?>(it) }
    override suspend fun envios() = sb.from("ice_extension_reviews").select(Columns.raw("id, name, description, version, permissions, kind, section, panel, tool, status, note, owner_id, updated_at")) { order("updated_at", Order.ASCENDING); limit(200) }.decodeList<Envio>()
    override suspend fun archivosEnvio(id: String) = sb.from("ice_extension_reviews").select(Columns.raw("files")) { filter { eq("id", id) } }.decodeSingleOrNull<Archivos>()?.files ?: throw Explicado("Ese envío ha cambiado. Actualiza la lista.")
    override suspend fun revisarEnvio(id: String, bien: Boolean, nota: String) { sb.postgrest.rpc("review_extension", buildJsonObject { put("p_id", id); put("p_ok", bien); put("p_note", nota) }) }
    override suspend fun desarrolladores() = sb.postgrest.rpc("list_devs").decodeList<Desarrollador>()
    override suspend fun pros() = sb.postgrest.rpc("list_pros").decodeList<Desarrollador>()
    override suspend fun ponerPro(usuario: String, si: Boolean) { sb.postgrest.rpc("set_pro", buildJsonObject { put("p_username", usuario); put("p_on", si) }) }
    override suspend fun ponerDesarrollador(usuario: String, si: Boolean) { sb.postgrest.rpc("set_dev", buildJsonObject { put("p_username", usuario); put("p_on", si) }) }
    override suspend fun retirarExtension(id: String) { sb.postgrest.rpc("withdraw_extension", buildJsonObject { put("p_id", id) }) }

    // ---- Studio ----
    override suspend fun proyectos() = sb.from("ice_code_projects").select(Columns.raw("id, name, owner_id, is_team, created_at, updated_at")) { order("updated_at", Order.DESCENDING) }.decodeList<Proyecto>()
    override suspend fun proyecto(id: String) = sb.from("ice_code_projects").select(Columns.raw(CAMPOS)) { filter { eq("id", id) } }.decodeSingleOrNull<ProyectoLleno>()
    override suspend fun cambiado(id: String) = sb.from("ice_code_projects").select(Columns.raw("updated_at")) { filter { eq("id", id) } }.decodeSingleOrNull<Cambio>()?.cambiado
    override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?) =
        sb.postgrest.rpc("save_ice_project", buildJsonObject {
            put("p_id", id); putJsonObject("p_set") { poner.forEach { (k, v) -> put(k, v) } }; putJsonArray("p_delete") { quitar.forEach { add(it) } }
            put("p_name", nombre); put("p_main", principal)
        }).decodeList<ProyectoLleno>().firstOrNull()
    override suspend fun crear(contenido: Contenido, equipo: Boolean, id: String?) = sb.from("ice_code_projects").insert(buildJsonObject {
        if (id != null) put("id", id)
        put("owner_id", yo); put("name", contenido.nombre); putJsonObject("files") { contenido.archivos.forEach { (k, v) -> put(k, v) } }; put("main_file", contenido.principal); put("is_team", equipo)
    }) { select(Columns.raw(CAMPOS)) }.decodeSingle<ProyectoLleno>()
    override suspend fun borrarProyecto(id: String) { sb.from("ice_code_projects").delete { filter { eq("id", id) } } }
    override suspend fun versiones(proyecto: String?, cuantas: Long) = sb.from("ice_file_versions").select(Columns.raw("id, project_id, path, saved_by, by_ai, created_at")) {
        if (proyecto != null) filter { eq("project_id", proyecto) }; order("id", Order.DESCENDING); limit(cuantas)
    }.decodeList<Version>()
    override suspend fun restaurar(version: Long) = sb.postgrest.rpc("restore_file_version", buildJsonObject { put("p_id", version) }).decodeList<ProyectoLleno>().firstOrNull()
    override suspend fun invitados() = sb.from("ice_code_members").select(Columns.raw("project_id, email")) { order("email", Order.ASCENDING) }.decodeList<Invitado>()
    override suspend fun invitar(proyecto: String, correo: String) { sb.from("ice_code_members").insert(buildJsonObject { put("project_id", proyecto); put("email", correo) }) }
    override suspend fun quitarInvitado(proyecto: String, correo: String) { sb.from("ice_code_members").delete { filter { eq("project_id", proyecto); eq("email", correo) } } }
    override suspend fun personas(ids: Collection<String>) = if (ids.isEmpty()) emptyMap() else sb.from("ice_profiles").select { filter { isIn("user_id", ids.distinct()) } }.decodeList<Perfil>().associateBy { it.id }
    override fun foto(ruta: String?) = ruta?.let { sb.storage.from("avatars").publicUrl(it) }

    // ---- Store ----
    override suspend fun store() = sb.from("store_list").select { order("created_at", Order.DESCENDING); limit(200) }.decodeList<Publicacion>()
    override suspend fun publicacionDe(proyecto: String) = sb.from("store_items").select { filter { eq("project_id", proyecto) } }.decodeSingleOrNull<Publicacion>()
    override suspend fun publicar(ficha: Ficha, icono: ByteArray?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: List<Pair<String, ByteArray>>) {
        val cubo = sb.storage.from("store")
        val carpeta = "$yo/${UUID.randomUUID()}"
        val subidos = mutableListOf<String>()
        val windows = proyecto == null && principal.endsWith(".exe", true)
        try {
            // La ruta usa un número para admitir cualquier nombre; el nombre real queda en la base.
            val lista = archivos.sortedByDescending { it.first == principal }.mapIndexed { i, (nombre, bytes) ->
                if (proyecto == null) return@mapIndexed Archivo(nombre, subirApp(if (windows) "exe" else "apk", bytes))
                val ruta = "$carpeta/$i"
                cubo.upload(ruta, bytes) { contentType = ContentType.parse("text/plain;charset=utf-8") }
                subidos += ruta
                Archivo(nombre, ruta)
            }
            var imagenes = anterior?.images.orEmpty()
            if (icono != null) { val ruta = "$carpeta/icon"; cubo.upload(ruta, icono) { contentType = ContentType.Image.PNG }; subidos += ruta; imagenes = listOf(ruta) }
            val fila = buildJsonObject {
                put("title", ficha.titulo); put("description", ficha.descripcion); put("category", when { proyecto != null -> ficha.categoria; windows -> "windows"; else -> "apk" }); put("version", ficha.version)
                put("orientation", if (proyecto == null) "any" else ficha.orientacion); put("fullscreen", proyecto != null && ficha.completa)
                put("images", JsonArray(imagenes.map(::JsonPrimitive))); put("files", JSON.encodeToJsonElement(lista))
                put("main_file", if (proyecto == null) null else principal); put("project_id", proyecto)
            }
            val hecho = if (anterior == null) sb.from("store_items").insert(fila) { select(Columns.raw("id")) }.decodeList<Fila>()
            else sb.from("store_items").update(fila) { select(Columns.raw("id")); filter { eq("id", anterior.id) } }.decodeList<Fila>()
            check(hecho.size == 1) { "No se publicó" }
        } catch (e: Throwable) {
            if (subidos.isNotEmpty()) kotlinx.coroutines.withContext(kotlinx.coroutines.NonCancellable) { runCatching { cubo.delete(subidos) } }
            throw e
        }
        if (anterior != null) limpiar(anterior.files.map { it.path } + if (icono != null) anterior.images else emptyList())
    }
    /** Los APK y EXE van a R2, con un enlace que solo admite este archivo. Los que sobran los borra el servidor. */
    private suspend fun subirApp(clase: String, datos: ByteArray): String {
        val sitio = funcion("store-files") { put("kind", clase); put("size", datos.size) }.jsonObject.getValue("result").como<Sitio>()
        // Es otro servidor: aquí no se manda nunca la sesión.
        val r = http.put(sitio.url) { timeout { requestTimeoutMillis = 900_000 }; sitio.headers.forEach { (n, v) -> if (!n.equals("Content-Type", true)) header(n, v) }; setBody(ByteArrayContent(datos, sitio.headers["Content-Type"]?.let(ContentType::parse))) }
        if (!r.status.isSuccess()) throw Explicado("No se pudo subir el archivo. Inténtalo de nuevo.")
        return sitio.path
    }
    // Lo publicado ya está bien aunque queden restos de lo anterior.
    private suspend fun limpiar(rutas: List<String>) { if (rutas.isNotEmpty()) try { sb.storage.from("store").delete(rutas) } catch (e: CancellationException) { throw e } catch (_: Exception) {} }
    override suspend fun retirar(p: Publicacion) { sb.from("store_items").delete { filter { eq("id", p.id) } }; limpiar(p.files.map { it.path } + p.images) }
    override suspend fun puntuar(id: String, estrellas: Int) { sb.from("store_ratings").upsert(buildJsonObject { put("item_id", id); put("user_id", yo); put("stars", estrellas) }) }
    override suspend fun anotarUso(id: String) { sb.postgrest.rpc("store_download", buildJsonObject { put("p_id", id) }) }
    override suspend fun usos() = sb.postgrest.rpc("store_daily").decodeList<Uso>()
    override fun enlaceArchivo(ruta: String) = if (ruta.endsWith(".apk") || ruta.endsWith(".exe")) "${BuildConfig.SUPABASE_URL}/functions/v1/store-files/$ruta" else sb.storage.from("store").publicUrl(ruta)
    override suspend fun leer(p: Publicacion): Map<String, String> = coroutineScope { p.files.map { a -> async { a.name to bajar(enlaceArchivo(a.path)).decodeToString() } }.awaitAll().toMap() }
    override suspend fun bajar(enlace: String): ByteArray {
        val r: HttpResponse = http.get(enlace)
        if (!r.status.isSuccess()) throw Explicado("No se pudo descargar el archivo.")
        return r.bodyAsBytes()
    }
    override suspend fun compilaciones() = apk { put("action", "list") }.como<List<Compilacion>>()
    override suspend fun compilar(proyecto: String, titulo: String, icono: ByteArray?, plataforma: String) {
        apk { put("action", "build"); put("platform", plataforma); put("project_id", proyecto); put("title", titulo); if (icono != null) put("icon", Base64.getEncoder().encodeToString(icono)) }
    }
    override suspend fun descarga(id: String) = apk { put("action", "download"); put("id", id) }.como<Descarga>()

    // ---- Grupos ----
    override suspend fun grupos() = sb.from("ice_groups").select(Columns.raw("id, name, description, owner_id")) { order("created_at", Order.ASCENDING) }.decodeList<Grupo>()
    override suspend fun miembros() = sb.from("ice_group_members").select(Columns.raw("group_id, user_id, role, status")) { order("created_at", Order.ASCENDING) }.decodeList<Miembro>()
    override suspend fun crearGrupo(nombre: String, descripcion: String) = sb.from("ice_groups").insert(buildJsonObject { put("name", nombre); put("description", descripcion) }) { select(Columns.raw("id, name, description, owner_id")) }.decodeSingle<Grupo>()
    override suspend fun borrarGrupo(id: String) { sb.from("ice_groups").delete { filter { eq("id", id) } } }
    override suspend fun aceptarGrupo(id: String) { sb.from("ice_group_members").update({ set("status", "active") }) { filter { eq("group_id", id); eq("user_id", yo) } } }
    override suspend fun quitarMiembro(grupo: String, persona: String) { sb.from("ice_group_members").delete { filter { eq("group_id", grupo); eq("user_id", persona) } } }
    override suspend fun invitarAlGrupo(grupo: String, usuario: String, rol: String): Boolean {
        val id = sb.postgrest.rpc("find_user", buildJsonObject { put("p_username", usuario) }).decodeAsOrNull<String>() ?: return false
        sb.from("ice_group_members").insert(buildJsonObject { put("group_id", grupo); put("user_id", id); put("role", rol) })
        return true
    }
    override suspend fun ponerRol(grupo: String, persona: String, rol: String) {
        if (!sb.postgrest.rpc("set_group_role", buildJsonObject { put("p_group", grupo); put("p_user", persona); put("p_role", rol) }).decodeAs<Boolean>()) throw Explicado("Solo quien creó el grupo puede cambiar los roles.")
    }
    override suspend fun proyectosDeGrupo(grupo: String) = sb.from("ice_group_projects").select(Columns.raw("project_id")) { filter { eq("group_id", grupo) } }.decodeList<Enlazado>().map { it.proyecto }
    override suspend fun compartir(grupo: String, proyecto: String) { sb.from("ice_group_projects").insert(buildJsonObject { put("group_id", grupo); put("project_id", proyecto) }) }
    override suspend fun dejarDeCompartir(grupo: String, proyecto: String) { sb.from("ice_group_projects").delete { filter { eq("group_id", grupo); eq("project_id", proyecto) } } }
    override suspend fun mensajesGrupo(grupo: String) = sb.from("ice_group_messages").select(Columns.raw("id, user_id, content, created_at")) { filter { eq("group_id", grupo) }; order("id", Order.DESCENDING); limit(100) }.decodeList<MensajeGrupo>().reversed()
    override suspend fun escribirGrupo(grupo: String, texto: String) { sb.from("ice_group_messages").insert(buildJsonObject { put("group_id", grupo); put("content", texto) }) }

    // ---- Equipo de IA ----
    override suspend fun proyectoIA() = sb.from("team_focus").select(Columns.raw("project_id")).decodeSingleOrNull<Enlazado>()?.proyecto
    override suspend fun ponerProyectoIA(id: String) {
        val cambiado = sb.from("team_focus").update({ set("project_id", id) }) { select(Columns.raw("project_id")); filter { eq("user_id", yo) } }.decodeList<Enlazado>()
        if (cambiado.isEmpty()) sb.from("team_focus").insert(buildJsonObject { put("project_id", id) })
    }
    override suspend fun mensajesIA(proyecto: String) = sb.from("team_messages").select(Columns.raw("id, author_client, author_name, content, created_at")) { filter { eq("project_id", proyecto) }; order("id", Order.DESCENDING); limit(100) }.decodeList<MensajeIA>().reversed()
    override suspend fun escribirIA(proyecto: String, texto: String) {
        sb.from("team_messages").insert(buildJsonObject { put("content", texto); put("project_id", proyecto) })
        // Despierta a las IA por API. El mensaje ya está guardado aunque esto falle.
        try { funcion("team-ai") { put("action", "wake") } } catch (e: CancellationException) { throw e } catch (_: Exception) {}
    }
    override suspend fun vaciarChat(proyecto: String) { sb.from("team_messages").delete { filter { eq("project_id", proyecto) } } }
    override suspend fun tareas(proyecto: String) = sb.from("team_tasks").select(Columns.raw("id, title, assignee, status")) { filter { eq("project_id", proyecto) }; order("id", Order.ASCENDING); limit(100) }.decodeList<Tarea>()
    override suspend fun nuevaTarea(proyecto: String, titulo: String) { sb.from("team_tasks").insert(buildJsonObject { put("title", titulo); put("project_id", proyecto) }) }
    override suspend fun cambiarTarea(t: Tarea) { sb.from("team_tasks").update({ set("status", t.status); set("assignee", t.assignee); set("updated_at", Instant.now().toString()) }) { filter { eq("id", t.id) } } }
    override suspend fun borrarTarea(id: Long) { sb.from("team_tasks").delete { filter { eq("id", id) } } }
    override suspend fun memoria(proyecto: String) = sb.from("team_memory").select(Columns.raw("summary, done, pending")) { filter { eq("project_id", proyecto) } }.decodeSingleOrNull<Memoria>() ?: Memoria()
    override suspend fun guardarMemoria(proyecto: String, m: Memoria) {
        val hecho = sb.from("team_memory").update({ set("summary", m.summary); set("done", m.done); set("pending", m.pending); set("updated_at", Instant.now().toString()) }) { select(Columns.raw("project_id")); filter { eq("project_id", proyecto) } }.decodeList<Enlazado>()
        if (hecho.isEmpty()) sb.from("team_memory").insert(buildJsonObject { put("project_id", proyecto); put("summary", m.summary); put("done", m.done); put("pending", m.pending) })
    }
    override suspend fun agentes(proyecto: String?): List<Agente> = coroutineScope {
        val fichas = async { sb.from("mcp_tokens").select(Columns.raw("client_id, client_name")) { filter { gt("expires_at", Instant.now().toString()) } }.decodeList<Ficho>() }
        val apis = async { sb.from("team_agents").select(Columns.raw("client_id, provider, model, last_error")).decodeList<AgenteApi>() }
        val puestos = sb.from("team_members").select(Columns.raw("client_id, alias, role, coordinator, project_id")).decodeList<Puesto>().groupBy { it.cliente }
        val api = apis.await().associateBy { it.cliente }
        val nombres = LinkedHashMap<String, String>()
        fichas.await().forEach { if (it.cliente != null) nombres[it.cliente] = it.nombre ?: "IA" }
        api.keys.forEach { nombres.putIfAbsent(it, "IA") }
        nombres.map { (id, nombre) ->
            // En un proyecto nuevo, la IA conserva el nombre que tenía en otro.
            val suyos = puestos[id].orEmpty()
            val aqui = suyos.firstOrNull { proyecto != null && it.proyecto == proyecto }
            Agente(id, (aqui ?: suyos.firstOrNull())?.alias ?: nombre.take(40), aqui?.role.orEmpty(), aqui?.coordinator == true, api[id]?.provider, api[id]?.model, api[id]?.fallo)
        }
    }
    override suspend fun guardarAgente(proyecto: String, a: Agente) {
        // Solo puede haber una coordinadora por proyecto: primero se quita la anterior.
        if (a.coordina) sb.from("team_members").update({ set("coordinator", false) }) { filter { eq("project_id", proyecto); eq("coordinator", true); neq("client_id", a.id) } }
        val hecho = sb.from("team_members").update({ set("alias", a.alias); set("coordinator", a.coordina) }) { select(Columns.raw("project_id")); filter { eq("project_id", proyecto); eq("client_id", a.id) } }.decodeList<Enlazado>()
        if (hecho.isEmpty()) sb.from("team_members").insert(buildJsonObject { put("client_id", a.id); put("project_id", proyecto); put("alias", a.alias); put("coordinator", a.coordina) })
    }
    override suspend fun modelos(proveedor: String, clave: String) = funcion("team-ai") { put("action", "models"); put("provider", proveedor); put("key", clave) }.jsonObject.getValue("models").como<List<String>>()
    override suspend fun agregarIA(nombre: String, proveedor: String, clave: String, modelo: String, escribe: Boolean) {
        funcion("team-ai") { put("action", "add"); put("name", nombre); put("provider", proveedor); put("key", clave); put("model", modelo); put("can_write", escribe) }
    }
    override suspend fun quitarIA(id: String) { funcion("team-ai") { put("action", "delete"); put("client_id", id) } }
    override suspend fun apps() = sb.from("mcp_tokens").select(Columns.raw("id, client_name, can_write, can_publish, created_at, last_used_at")) { filter { gt("expires_at", Instant.now().toString()) }; order("created_at", Order.DESCENDING) }.decodeList<AppConectada>()
    override suspend fun revocar(id: String) { sb.from("mcp_tokens").delete { filter { eq("id", id) } } }
    override suspend fun conexiones() = pedir(MCP) { put("action", "list") }.como<List<ConexionMcp>>()
    override suspend fun probarConexion(url: String) = pedir(MCP) { put("action", "test"); put("url", url) }.como<PruebaMcp>()
    override suspend fun guardarConexion(nombre: String, url: String) { pedir(MCP) { put("action", "save"); put("name", nombre); put("url", url) } }
    override suspend fun borrarConexion(id: String) { pedir(MCP) { put("action", "delete"); put("id", id) } }

    // ---- Termux ----
    override suspend fun terminales() = sb.from("terminal_sessions").select(Columns.raw("project_id, isolated, seen_at, session, info")).decodeList<SesionTerminal>()
    override suspend fun comandos() = sb.from("terminal_commands").select(Columns.raw("id, project_id, author_name, command, status, decision, output, exit_code, created_at, folder")) { order("id", Order.DESCENDING); limit(20) }.decodeList<ComandoTerminal>()
    override suspend fun permisosTerminal() = sb.from("terminal_grants").select(Columns.raw("client_id, name, session")) { order("created_at", Order.ASCENDING) }.decodeList<PermisoTerminal>()
    override suspend fun permitirTodo(id: Long) = sb.postgrest.rpc("terminal_allow", buildJsonObject { put("p_id", id) }).decodeAs<Boolean>()
    override suspend fun quitarPermiso(ia: String) = sb.postgrest.rpc("terminal_revoke", buildJsonObject { put("p_client", ia) }).decodeAs<Boolean>()
    override suspend fun decidir(id: Long, si: Boolean) = sb.postgrest.rpc("terminal_decide", buildJsonObject { put("p_id", id); put("p_ok", si) }).decodeAs<Boolean>()
    override suspend fun automaticos() = sb.from("terminal_settings").select(Columns.raw("auto")).decodeSingleOrNull<Auto>()?.auto == true
    override suspend fun ponerAutomaticos(si: Boolean) {
        val hecho = sb.from("terminal_settings").update({ set("auto", si) }) { select(Columns.raw("auto")); filter { eq("user_id", yo) } }.decodeList<Auto>()
        if (hecho.isEmpty()) sb.from("terminal_settings").insert(buildJsonObject { put("auto", si) })
    }

    // ---- Administración: el servidor comprueba otra vez quién pide cada cosa ----
    override suspend fun totales() = admin { put("action", "stats") }.como<Totales>()
    override suspend fun articulos(soloPendientes: Boolean, busca: String) = admin { put("action", if (soloPendientes) "reviews" else "store"); put("query", busca) }.como<List<ArticuloAdmin>>()
    override suspend fun revisar(a: ArticuloAdmin, bien: Boolean, motivo: String) { admin { put("action", "review"); put("id", a.id); put("ok", bien); put("note", motivo); put("path", a.files.firstOrNull()?.path) } }
    override suspend fun ocultar(id: String, si: Boolean) { admin { put("action", "hide"); put("id", id); put("hidden", si) } }
    override suspend fun borrarArticulo(id: String) { admin { put("action", "delete_item"); put("id", id) } }
    override suspend fun cuentas(busca: String) = admin { put("action", "users"); put("query", busca) }.como<List<CuentaAdmin>>()
    override suspend fun enviarRecuperacion(id: String) { admin { put("action", "recover"); put("user_id", id) } }
    override suspend fun cambiarCorreoDe(id: String, correo: String) { admin { put("action", "change_email"); put("user_id", id); put("email", correo) } }
    override suspend fun suspender(id: String, si: Boolean) { admin { put("action", "suspend"); put("user_id", id); put("suspended", si) } }
    override suspend fun restablecerPerfil(id: String) { admin { put("action", "reset_profile"); put("user_id", id) } }
    override suspend fun registro(entero: Boolean) = admin { put("action", if (entero) "export" else "log") }.como<List<Apunte>>()
}
