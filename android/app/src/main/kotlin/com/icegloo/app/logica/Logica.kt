package com.icegloo.app.logica

import com.icegloo.app.datos.Creditos
import java.net.URI
import java.text.NumberFormat
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

/* Reglas sin pantalla ni conexión. Cada una tiene su prueba en LogicaTest. */

val ES: Locale = Locale.forLanguageTag("es")

/** Las cuentas de administración entran con su identificador: admin1 … admin8. */
fun correoDeAcceso(texto: String): String? {
    val limpio = texto.trim()
    return when {
        Regex("(?i)admin[1-8]").matches(limpio) -> limpio.lowercase() + "@admin.icegloo.invalid"
        correoValido(limpio) -> limpio
        else -> null
    }
}

fun correoValido(texto: String) = Regex("""[^@\s]+@[^@\s]+\.[^@\s]+""").matches(texto)
fun usuarioValido(texto: String) = Regex("[a-z0-9_.]{3,20}").matches(texto)

const val CLAVE_MINIMA = 12

/** De 0 (vacía o corta) a 5 (muy fuerte). */
fun fuerzaClave(clave: String): Int {
    if (clave.length < CLAVE_MINIMA) return if (clave.length >= 6) 1 else 0
    val tipos = listOf(clave.any(Char::isLowerCase), clave.any(Char::isUpperCase), clave.any(Char::isDigit), clave.any { !it.isLetterOrDigit() }).count { it }
    val variedad = if (clave.toSet().size < 6) 0 else tipos
    return (1 + variedad + if (clave.length >= 16 && variedad > 0) 1 else 0).coerceIn(1, 5)
}

fun nombreFuerza(nivel: Int) = listOf("", "Débil", "Justa", "Buena", "Fuerte", "Muy fuerte")[nivel]

/** El código de icegloo://login?code=…, o null si el enlace no es ese o viene mal. */
fun codigoDeEnlace(enlace: String?): String? = runCatching {
    val uri = URI(enlace ?: return null)
    if (uri.scheme != "icegloo" || uri.host != "login") return null
    uri.rawQuery.orEmpty().split("&").firstOrNull { it.startsWith("code=") }?.removePrefix("code=")?.takeIf { Regex("""[\w-]{8,256}""").matches(it) }
}.getOrNull()

/** La publicación de icegloo://app?id=…, que es lo que abre un enlace compartido de la Store. */
fun fichaDeEnlace(enlace: String?): String? = enlace?.let { Regex("""icegloo://app/?\?id=([0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12})""").matchEntire(it)?.groupValues?.get(1)?.lowercase() }

/** «v3.0.0-beta.8» y «3.0.0 beta 8» son la misma. Una versión sin «beta» es posterior a todas sus betas. */
private fun partesVersion(version: String?): List<Int>? = Regex("""v?([0-9]{1,4})\.([0-9]{1,4})\.([0-9]{1,4})(?:[ -]beta[ .]([0-9]{1,4}))?""").matchEntire(version.orEmpty())
    ?.groupValues?.drop(1)?.map { if (it.isEmpty()) Int.MAX_VALUE else it.toInt() }
fun nombreVersion(etiqueta: String?): String? = partesVersion(etiqueta)?.let { it.take(3).joinToString(".") + if (it[3] == Int.MAX_VALUE) "" else " beta ${it[3]}" }
fun esVersionNueva(publicada: String?, actual: String): Boolean {
    val p = partesVersion(publicada) ?: return false; val q = partesVersion(actual) ?: return false
    return p.zip(q).firstOrNull { (a, b) -> a != b }?.let { (a, b) -> a > b } ?: false
}

enum class Accion { ENTRAR, REGISTRO, OTRA }

/** Traduce los errores de Supabase a algo que se entienda. */
fun mensajeError(texto: String?, codigo: Int?, accion: Accion = Accion.OTRA): String {
    val m = texto.orEmpty().lowercase()
    return when {
        codigo == 429 || "rate limit" in m || "too many requests" in m -> "Has hecho varios intentos. Espera un momento y vuelve a probar."
        "email not confirmed" in m || "email_not_confirmed" in m -> "Confirma tu correo desde el enlace que te enviamos y vuelve a entrar."
        "weak" in m || "password should be" in m -> "Esa contraseña es fácil de adivinar. Usa otra de $CLAVE_MINIMA caracteres o más."
        "same_password" in m || "different from the old" in m -> "La contraseña nueva tiene que ser distinta de la anterior."
        "invalid totp" in m || "mfa_verification_failed" in m -> "Ese código no es correcto o ha caducado."
        accion == Accion.ENTRAR && (codigo == 400 || "invalid" in m) -> "No se pudo iniciar sesión. Revisa el correo y la contraseña."
        codigo == null -> "No hay conexión con IceGloo. Revisa internet e inténtalo otra vez."
        else -> "No se pudo completar. Inténtalo de nuevo en unos minutos."
    }
}

data class Dispositivo(val nombre: String, val movil: Boolean)

/** Convierte el «user agent» de una sesión en algo reconocible. */
fun dispositivo(agente: String): Dispositivo {
    Regex("""^IceGloo/(\S+) \((\w+)[^;)]*; ([^)]+)\)""").find(agente)?.let {
        val (version, sistema, modelo) = it.destructured
        return Dispositivo("$modelo · app $version", sistema == "Android")
    }
    val sistema = when {
        "iPhone" in agente -> "iPhone"
        "iPad" in agente -> "iPad"
        "Android" in agente -> "Android"
        "Windows" in agente -> "Windows"
        "Mac OS" in agente -> "Mac"
        "CrOS" in agente -> "Chromebook"
        "Linux" in agente -> "Linux"
        else -> return Dispositivo("Dispositivo desconocido", false)
    }
    val navegador = when {
        "Edg/" in agente || "EdgA/" in agente -> "Edge"
        "OPR/" in agente -> "Opera"
        "SamsungBrowser" in agente -> "Samsung Internet"
        "Firefox/" in agente || "FxiOS" in agente -> "Firefox"
        "Chrome/" in agente || "CriOS" in agente -> "Chrome"
        "Safari/" in agente -> "Safari"
        else -> null
    }
    return Dispositivo(listOfNotNull(sistema, navegador).joinToString(" · "), sistema in setOf("iPhone", "iPad", "Android"))
}

fun hace(momento: Instant, ahora: Instant = Instant.now(), zona: ZoneId = ZoneId.systemDefault()): String {
    val minutos = Duration.between(momento, ahora).toMinutes()
    return when {
        minutos < 1 -> "Ahora"
        minutos < 60 -> "Hace $minutos min"
        minutos < 24 * 60 -> "Hace ${minutos / 60} h"
        minutos < 48 * 60 -> "Ayer"
        minutos < 7 * 24 * 60 -> "Hace ${minutos / 1440} días"
        else -> DateTimeFormatter.ofPattern("d MMM yyyy", ES).format(momento.atZone(zona))
    }
}

fun numero(valor: Long): String = NumberFormat.getIntegerInstance(ES).format(valor)

const val ESPACIO_GRATIS = 5L * 1024 * 1024 * 1024

fun tamano(bytes: Long): String {
    if (bytes < 1024) return "$bytes B"
    var valor = bytes / 1024.0
    var unidad = 0
    while (valor >= 1024 && unidad < 2) { valor /= 1024; unidad++ }
    val texto = if (valor < 10) String.format(ES, "%.1f", valor).removeSuffix(",0") else String.format(ES, "%.0f", valor)
    return "$texto ${listOf("KB", "MB", "GB")[unidad]}"
}

/** Cuántos momentos caen en cada uno de los últimos [dias] días; el último es hoy. */
fun porDia(momentos: List<Instant>, dias: Int, hoy: LocalDate = LocalDate.now(), zona: ZoneId = ZoneId.systemDefault()): List<Int> {
    val cuenta = momentos.groupingBy { it.atZone(zona).toLocalDate() }.eachCount()
    return (dias - 1 downTo 0).map { cuenta[hoy.minusDays(it.toLong())] ?: 0 }
}

data class Plan(val nombre: String, val para: String, val anual: Int, val incluye: List<String>, val destacado: Boolean = false) {
    /** Precio al mes. El anual ya lleva el 20 % de descuento. */
    fun alMes(pagoAnual: Boolean) = if (pagoAnual) anual else Math.round(anual / 0.8).toInt()
}

// ---- Créditos ----
fun creditosTexto(n: Double): String = java.text.DecimalFormat("#,##0.#", java.text.DecimalFormatSymbols(ES)).format(n)
/** «1 de febrero». */
fun renueva(c: Creditos): String = runCatching { java.time.LocalDate.parse(c.renews.take(10)).format(java.time.format.DateTimeFormatter.ofPattern("d 'de' MMMM", ES)) }.getOrDefault("mes que viene")
class Servicio(val clave: String, val nombre: String, val precio: String, val quedan: Long, val que: String, val usos: Int)
/** Qué gasta créditos: lo que cuesta, para cuántas veces alcanza y cuántas se ha usado este mes. */
fun servicios(c: Creditos): List<Servicio> {
    fun p(k: String) = c.prices[k] ?: 0.0
    fun q(precio: Double) = if (precio <= 0) 0L else kotlin.math.floor(c.left / precio + 1e-6).toLong()
    fun u(k: String) = c.use.firstOrNull { it.kind == k }?.uses ?: 0
    return listOf(
        Servicio("apk", "Crear un APK", "${creditosTexto(p("apk"))} créditos", q(p("apk")), "APK", u("apk")),
        Servicio("windows", "Crear un programa de Windows", "${creditosTexto(p("windows"))} créditos", q(p("windows")), "programas", u("windows")),
        Servicio("ia", "IA conectadas y terminal", if (p("ia") > 0 && p("ia") < 1) "1 crédito cada ${creditosTexto(1 / p("ia"))} acciones" else "${creditosTexto(p("ia"))} créditos por acción", q(p("ia")), "acciones", u("ia")),
        Servicio("store", "Publicar en la Store", "${creditosTexto(p("store"))} créditos y ${creditosTexto(p("store_mb"))} más por cada MB", q(p("store") + p("store_mb")), "páginas de 1 MB", u("store")),
    )
}

val PLANES = listOf(
    Plan("Creador", "Solo", 0, listOf("1 espacio personal", "Studio y Store", "IA básica (Gemini)", "5 GB de almacenamiento", "Soporte de la comunidad")),
    Plan("Equipo", "Agencia", 39, listOf("Hasta 10 miembros", "Studio colaborativo", "Chat IA con MCP avanzado", "50 GB en la nube", "Soporte prioritario 24/7"), destacado = true),
    Plan("Dev", "IA Power User", 89, listOf("Miembros ilimitados", "Servidores MCP dedicados", "API y SDK de IceGloo", "200 GB + CDN", "Soporte dedicado")),
)
