package com.icegloo.app.datos

import android.content.Context
import android.os.Build
import com.icegloo.app.BuildConfig
import com.icegloo.app.logica.porDia
import io.github.jan.supabase.auth.*
import io.github.jan.supabase.auth.mfa.FactorType
import io.github.jan.supabase.auth.mfa.AuthenticatorAssuranceLevel
import io.github.jan.supabase.auth.providers.Google
import io.github.jan.supabase.auth.providers.builtin.Email
import io.github.jan.supabase.auth.user.UserSession
import io.github.jan.supabase.createSupabaseClient
import io.github.jan.supabase.postgrest.Postgrest
import io.github.jan.supabase.postgrest.from
import io.github.jan.supabase.postgrest.postgrest
import io.github.jan.supabase.postgrest.query.Columns
import io.github.jan.supabase.postgrest.query.Order
import io.github.jan.supabase.storage.Storage
import io.github.jan.supabase.storage.storage
import io.ktor.client.plugins.UserAgent
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.time.Instant
import java.time.OffsetDateTime
import java.util.UUID

@Serializable data class Perfil(
    @SerialName("user_id") val id: String, val username: String, val avatar: String? = null,
    @SerialName("display_name") val nombre: String = "", val bio: String = "",
)
@Serializable data class Proyecto(
    val id: String, val name: String, @SerialName("owner_id") val dueno: String, @SerialName("is_team") val equipo: Boolean = false,
    @SerialName("created_at") val creado: String, @SerialName("updated_at") val cambiado: String,
)
@Serializable data class Sesion(val id: String, val device: String, @SerialName("seen_at") val vista: String, @SerialName("is_current") val actual: Boolean)
@Serializable private data class Fecha(@SerialName("created_at") val fecha: String)
@Serializable private data class SoloId(val id: String)
@Serializable private data class Cliente(@SerialName("client_name") val nombre: String? = null)
@Serializable private data class ModeloIA(val model: String)
@Serializable private data class Terminal(@SerialName("seen_at") val vista: String)
@Serializable data class Comando(val id: Long, @SerialName("author_name") val autor: String, val command: String, @SerialName("created_at") val creado: String)
@Serializable private data class Invitacion(@SerialName("group_id") val grupo: String)

@Serializable data class Resumen(
    val proyectos: List<Proyecto>, val nuevos: Int, val actividad: List<Int>, val publicaciones: Int,
    val ias: List<String>, val terminal: Boolean, val comandos: List<Comando>, val invitaciones: Int, val creditos: Creditos? = null,
)
/** Lo que queda este mes y lo que cuesta cada cosa. Lo decide el servidor. */
@Serializable data class Creditos(val pro: Boolean, val limit: Int, val left: Double, val renews: String, val prices: Map<String, Double>, val use: List<UsoCreditos>)
@Serializable data class UsoCreditos(val kind: String, val uses: Int, val credits: Double)
data class AltaDosPasos(val factor: String, val secreto: String, val enlace: String)

fun momento(texto: String): Instant = runCatching { OffsetDateTime.parse(texto).toInstant() }.getOrDefault(Instant.EPOCH)

/** Todo lo que la app pide a Supabase. Los permisos los aplica la base de datos: cada persona solo alcanza lo suyo. */
class Nube(contexto: Context) {
    private val ajustes = contexto.getSharedPreferences("icegloo", Context.MODE_PRIVATE)

    /** «Mantener sesión iniciada»: sin marcar, la sesión dura hasta cerrar la app. */
    var recordar: Boolean
        get() = ajustes.getBoolean("recordar", true)
        set(valor) = ajustes.edit().putBoolean("recordar", valor).apply()

    private inner class Guardado(private val disco: SessionManager = SesionCifrada(ajustes, SettingsSessionManager())) : SessionManager {
        var memoria: UserSession? = null; private set
        override suspend fun saveSession(session: UserSession) { memoria = session; if (recordar) disco.saveSession(session) else disco.deleteSession() }
        override suspend fun loadSession(): UserSession = memoria ?: disco.loadSession().also { memoria = it }
        override suspend fun deleteSession() { memoria = null; disco.deleteSession() }
    }

    @OptIn(io.github.jan.supabase.annotations.SupabaseInternal::class)
    private fun cliente(principal: Boolean) = createSupabaseClient(BuildConfig.SUPABASE_URL, BuildConfig.SUPABASE_KEY) {
        // Con este nombre se reconoce el móvil en «Sesiones activas».
        httpConfig { install(UserAgent) { agent = "IceGloo/${BuildConfig.VERSION_NAME.substringBefore(' ')} (Android ${Build.VERSION.RELEASE}; ${Build.MODEL.filter { it.code in 32..126 && it !in "();" }})" } }
        install(Auth) {
            flowType = if (principal) FlowType.PKCE else FlowType.IMPLICIT
            if (principal) sessionManager = guardado else { autoLoadFromStorage = false; autoSaveToStorage = false; alwaysAutoRefresh = false; enableLifecycleCallbacks = false }
        }
        if (principal) { install(Postgrest); install(Storage) }
    }

    private val guardado = Guardado()
    private val sb = cliente(true)
    val fuente: Fuente = FuenteNube(sb)
    // Los correos se abren en cualquier dispositivo, así que su enlace no puede depender de esta app. También comprueba la clave actual sin tocar la sesión.
    private val aparte by lazy { cliente(false) }

    val estado get() = sb.auth.sessionStatus
    val usuario get() = sb.auth.currentUserOrNull()
    /** De quién es la sesión guardada, aunque haya caducado y no se pueda renovar sin conexión. */
    val duenoGuardado get() = guardado.memoria?.user?.id
    val conSesion get() = sb.auth.currentSessionOrNull() != null
    private val yo get() = checkNotNull(usuario) { "Sin sesión" }.id

    // ---- Acceso ----
    suspend fun entrar(correo: String, clave: String) = sb.auth.signInWith(Email) { email = correo; password = clave }
    suspend fun entrarConGoogle() = sb.auth.signInWith(Google, redirectUrl = BuildConfig.WEB) { queryParams["prompt"] = "select_account" }
    suspend fun terminarGoogle(codigo: String) { sb.auth.exchangeCodeForSession(codigo) }
    suspend fun nombreLibre(nombre: String) = sb.postgrest.rpc("username_available", buildJsonObject { put("p_username", nombre) }).decodeAs<Boolean>()
    suspend fun registrar(correo: String, clave: String, nombre: String) {
        aparte.auth.signUpWith(Email, redirectUrl = BuildConfig.WEB) { email = correo; password = clave; data = buildJsonObject { put("username", nombre) } }
    }
    suspend fun recuperar(correo: String) = aparte.auth.resetPasswordForEmail(correo, redirectUrl = BuildConfig.WEB)
    suspend fun salir() = sb.auth.signOut(SignOutScope.LOCAL)
    suspend fun olvidarSesion() = sb.auth.clearSession()
    suspend fun reintentar() { if (conSesion) sb.auth.refreshCurrentSession() else sb.auth.loadFromStorage() }

    // ---- Dos pasos ----
    fun faltaCodigo() = sb.auth.mfa.getAuthenticatorAssuranceLevel().let { it.next == AuthenticatorAssuranceLevel.AAL2 && it.current != AuthenticatorAssuranceLevel.AAL2 }
    private suspend fun factores() = sb.auth.mfa.retrieveFactorsForCurrentUser()
    suspend fun factorActivo() = factores().firstOrNull { it.isVerified }?.id
    suspend fun comprobarCodigo(codigo: String, factor: String? = null) {
        sb.auth.mfa.createChallengeAndVerify(factor ?: checkNotNull(factorActivo()), codigo, saveSession = true)
    }
    suspend fun empezarDosPasos(): AltaDosPasos {
        // Un intento a medias impediría crear otro con el mismo nombre.
        factores().filter { !it.isVerified }.forEach { sb.auth.mfa.unenroll(it.id) }
        val alta = sb.auth.mfa.enroll(FactorType.TOTP, "IceGloo") { issuer = "IceGloo" }
        return AltaDosPasos(alta.id, alta.data.secret, alta.data.uri)
    }
    suspend fun quitarDosPasos() { factorActivo()?.let { sb.auth.mfa.unenroll(it) }; sb.auth.refreshCurrentSession() }

    // ---- Cuenta ----
    suspend fun perfil() = sb.from("ice_profiles").select { filter { eq("user_id", yo) } }.decodeSingle<Perfil>()
    suspend fun esAdmin() = sb.from("ice_admins").select(Columns.list("slot")) { filter { eq("user_id", yo) } }.data != "[]"
    suspend fun esDev() = sb.from("ice_devs").select(Columns.list("user_id")) { filter { eq("user_id", yo) } }.data != "[]"
    fun foto(ruta: String?) = ruta?.let { sb.storage.from("avatars").publicUrl(it) }
    suspend fun guardarPerfil(usuario: String, nombre: String, bio: String) {
        sb.from("ice_profiles").update({ set("username", usuario); set("display_name", nombre); set("bio", bio) }) { filter { eq("user_id", yo) } }
    }
    suspend fun cambiarFoto(anterior: String?, jpeg: ByteArray?) {
        val cubo = sb.storage.from("avatars")
        val ruta = jpeg?.let { "$yo/${UUID.randomUUID()}.jpg" }
        if (ruta != null) cubo.upload(ruta, jpeg) { contentType = io.ktor.http.ContentType.Image.JPEG }
        sb.from("ice_profiles").update({ set("avatar", ruta) }) { filter { eq("user_id", yo) } }
        if (anterior != null) runCatching { cubo.delete(anterior) }
    }
    val tieneClave get() = usuario?.identities.orEmpty().any { it.provider == "email" }
    val tieneGoogle get() = usuario?.identities.orEmpty().any { it.provider == "google" }
    suspend fun claveCorrecta(clave: String) {
        aparte.auth.signInWith(Email) { email = checkNotNull(usuario?.email); password = clave }
        runCatching { aparte.auth.signOut(SignOutScope.LOCAL) }
    }
    suspend fun cambiarClave(nueva: String) { sb.auth.updateUser { password = nueva } }
    suspend fun cambiarCorreo(nuevo: String) { sb.auth.updateUser(redirectUrl = BuildConfig.WEB) { email = nuevo } }
    suspend fun sesiones() = sb.postgrest.rpc("my_sessions").decodeList<Sesion>()
    suspend fun cerrarOtras() = sb.auth.signOut(SignOutScope.OTHERS)
    suspend fun espacio() = sb.postgrest.rpc("my_storage").decodeAs<Long>()

    // ---- Inicio ----
    suspend fun resumen(): Resumen = coroutineScope {
        val id = yo
        val ahora = Instant.now()
        val proyectos = async { sb.from("ice_code_projects").select(Columns.list("id", "name", "owner_id", "is_team", "created_at", "updated_at")) { order("updated_at", Order.DESCENDING) }.decodeList<Proyecto>() }
        val cambios = async { sb.from("ice_file_versions").select(Columns.list("created_at")) { filter { gte("created_at", ahora.minusSeconds(14 * 86400).toString()) }; limit(1000) }.decodeList<Fecha>() }
        val publicaciones = async { sb.from("store_items").select(Columns.list("id")) { filter { eq("owner_id", id) } }.decodeList<SoloId>().size }
        val conectadas = async { sb.from("mcp_tokens").select(Columns.list("client_name")) { filter { gt("expires_at", ahora.toString()) } }.decodeList<Cliente>() }
        val agentes = async { sb.from("team_agents").select(Columns.list("model")).decodeList<ModeloIA>() }
        val terminales = async { sb.from("terminal_sessions").select(Columns.list("seen_at")).decodeList<Terminal>() }
        val comandos = async {
            sb.from("terminal_commands").select(Columns.list("id", "author_name", "command", "created_at")) {
                filter { eq("status", "pendiente"); exact("decision", null); gte("created_at", ahora.minusSeconds(600).toString()) }
            }.decodeList<Comando>()
        }
        val invitaciones = async { sb.from("ice_group_members").select(Columns.list("group_id")) { filter { eq("user_id", id); eq("status", "invited") } }.decodeList<Invitacion>().size }
        val creditos = async { creditos() }
        val lista = proyectos.await()
        Resumen(
            lista, lista.count { momento(it.creado) > ahora.minusSeconds(7 * 86400) }, porDia(cambios.await().map { momento(it.fecha) }, 14), publicaciones.await(),
            (conectadas.await().map { it.nombre ?: "IA" } + agentes.await().map { it.model }).distinct(),
            terminales.await().any { momento(it.vista) > ahora.minusSeconds(30) }, comandos.await(), invitaciones.await(), creditos.await(),
        )
    }
    /** Si no se pueden leer, Inicio sale igual. */
    suspend fun creditos(): Creditos? = try { sb.postgrest.rpc("my_credits").decodeAs<Creditos>() } catch (_: io.github.jan.supabase.exceptions.RestException) { null } catch (_: kotlinx.serialization.SerializationException) { null }
}
