package com.icegloo.app.logica

import com.icegloo.app.datos.Explicado
import kotlinx.serialization.json.*

/* Reglas de las extensiones: qué dice extension.json y qué aspecto se puede poner. Probadas en ExtensionesTest. */

const val FICHA_EXTENSION = "extension.json"
val PERMISOS = linkedMapOf("perfil" to "Tu nombre, tu foto y tu biografía", "proyectos" to "Tus proyectos y sus archivos", "grupos" to "Tus grupos y quién está en ellos")
val COLORES_ASPECTO = listOf("fondo", "panel", "panelAlto", "campo", "linea", "texto", "suave", "acento", "relleno", "sobreRelleno")

/** Los colores van como 0xAARRGGBB. */
data class Paleta(val colores: Map<String, Long>, val brillo: Float)
data class Aspecto(val oscuro: Paleta?, val claro: Paleta?)
/** Las pesadas son las que traen una sección completa. [permisos] incluye los sitios de internet, como «internet:api.ejemplo.com». */
data class Extension(val nombre: String, val seccion: String?, val permisos: List<String>, val aspecto: Aspecto?, val panel: String? = null, val herramienta: String? = null) {
    /** La página que se abre al probarla. */
    val pagina get() = seccion ?: panel ?: herramienta
}

private const val INTERNET = "internet:"
private val SITIO_WEB = Regex("""(\*\.)?([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z][a-z0-9-]*[a-z0-9]""")
fun esInternet(permiso: String) = permiso.startsWith(INTERNET)
fun sitios(permisos: Collection<String>) = permisos.filter(::esInternet).map { it.removePrefix(INTERNET) }
fun sitioPermitido(sitio: String?, permitidos: Collection<String>) = sitio != null && permitidos.any { it == "*" || it == sitio || it.startsWith("*.") && sitio.endsWith(it.drop(1)) }
fun detallePermiso(p: String) = when { p == "$INTERNET*" -> "Conectarse a cualquier sitio de internet"; esInternet(p) -> "Conectarse a " + p.removePrefix(INTERNET); else -> PERMISOS[p] ?: p }

private fun JsonElement?.texto() = (this as? JsonPrimitive)?.takeIf { it.isString }?.content

private fun luz(color: Long): Double {
    fun canal(mueve: Int): Double { val v = (color shr mueve and 0xFF) / 255.0; return if (v <= .04045) v / 12.92 else Math.pow((v + .055) / 1.055, 2.4) }
    return .2126 * canal(16) + .7152 * canal(8) + .0722 * canal(0)
}
fun contraste(a: Long, b: Long): Double { val (mas, menos) = listOf(luz(a), luz(b)).sortedDescending(); return (mas + .05) / (menos + .05) }

/** Un aspecto que no se lee dejaría a la persona sin poder quitarlo. */
private fun leerPaleta(modo: String, json: JsonElement?): Paleta? {
    if (json == null || json is JsonNull) return null
    val o = json as? JsonObject ?: throw Explicado("«$modo» tiene que ser un grupo de colores.")
    val c = COLORES_ASPECTO.associateWith { n ->
        val t = o[n].texto() ?: throw Explicado("A «$modo» le falta el color «$n».")
        if (!Regex("#[0-9A-Fa-f]{6}").matches(t)) throw Explicado("El color «$n» de «$modo» tiene que ser como #38BDF8.")
        0xFF000000 or t.drop(1).toLong(16)
    }
    for ((letra, fondos, minimo) in listOf(Triple("texto", listOf("fondo", "panel", "panelAlto", "campo"), 4.5), Triple("suave", listOf("fondo", "panel"), 3.0), Triple("acento", listOf("fondo", "panel"), 3.0), Triple("sobreRelleno", listOf("relleno"), 3.0)))
        for (f in fondos) if (contraste(c.getValue(letra), c.getValue(f)) < minimo) throw Explicado("En «$modo», «$letra» casi no se lee sobre «$f». Usa colores más distintos.")
    return Paleta(c, ((o["brillo"] as? JsonPrimitive)?.floatOrNull ?: .6f).coerceIn(0f, 1f))
}
fun leerAspecto(tema: JsonElement?): Aspecto? {
    if (tema == null || tema is JsonNull) return null
    val o = tema as? JsonObject ?: throw Explicado("«tema» no es válido.")
    val a = Aspecto(leerPaleta("oscuro", o["oscuro"]), leerPaleta("claro", o["claro"]))
    if (a.oscuro == null && a.claro == null) throw Explicado("«tema» necesita «oscuro», «claro» o los dos.")
    return a
}

/** Lee extension.json y explica lo que está mal. El servidor vuelve a comprobarlo al publicar. */
fun leerExtension(archivos: Map<String, String>): Extension {
    val o = try { Json.parseToJsonElement(archivos[FICHA_EXTENSION] ?: throw Explicado("Falta el archivo $FICHA_EXTENSION.")) as? JsonObject } catch (e: IllegalArgumentException) { null }
        ?: throw Explicado("$FICHA_EXTENSION tiene un error de escritura. Revisa comas y comillas.")
    val nombre = o["nombre"].texto()?.trim().orEmpty()
    if (nombre.length !in 1..40) throw Explicado("«nombre» necesita entre 1 y 40 letras.")
    if (o["descripcion"].texto().orEmpty().length > 300) throw Explicado("«descripcion» admite 300 letras como máximo.")
    if (o["version"].texto().orEmpty().length > 20) throw Explicado("«version» admite 20 letras como máximo.")
    val permisos = when (val p = o["permisos"]) { null -> emptyList(); is JsonArray -> p.map { it.texto().orEmpty() }; else -> throw Explicado("«permisos» tiene que ser una lista.") }
    permisos.firstOrNull { it !in PERMISOS }?.let { throw Explicado("El permiso «$it» no existe. Valen: ${PERMISOS.keys.joinToString(", ")}.") }
    val internet = when (val p = o["internet"]) { null -> emptyList(); is JsonArray -> p.map { it.texto().orEmpty().lowercase() }; else -> throw Explicado("«internet» tiene que ser una lista.") }
    internet.firstOrNull { it != "*" && !SITIO_WEB.matches(it) }?.let { throw Explicado("«$it» no es un sitio válido. Escribe solo el nombre, como api.ejemplo.com.") }
    fun pagina(clave: String) = o[clave].texto()?.also { if (it !in archivos) throw Explicado("«$clave» apunta a «$it», que no existe.") }
    val seccion = pagina("seccion"); val panel = pagina("panel"); val herramienta = pagina("herramienta")
    when (o["tipo"].texto()) {
        "ligera" -> if (seccion != null) throw Explicado("Una extensión ligera no lleva «seccion». Usa «panel» o «herramienta», o cambia «tipo» a «pesada».")
        "pesada" -> if (seccion == null) throw Explicado("Una extensión pesada necesita «seccion»: la página que se abre.")
        null -> if ("tipo" in o) throw Explicado("«tipo» tiene que ser «ligera» o «pesada».")
        else -> throw Explicado("«tipo» tiene que ser «ligera» o «pesada».")
    }
    val alto = o["alto"]
    if (alto != null && (alto as? JsonPrimitive)?.takeIf { !it.isString }?.intOrNull !in 80..480) throw Explicado("«alto» tiene que ser un número entre 80 y 480.")
    o["icono"]?.let { i ->
        val dibujo = archivos[i.texto().orEmpty()] ?: throw Explicado("«icono» apunta a un archivo que no existe.")
        if (!Regex("data:image/(png|jpeg|webp);base64,.+").matches(dibujo) || dibujo.length > 40_000) throw Explicado("«icono» tiene que ser una imagen PNG, JPG o WebP de 30 KB como máximo.")
    }
    val aspecto = leerAspecto(o["tema"])
    if (seccion == null && aspecto == null && panel == null && herramienta == null) throw Explicado("Añade «tema», «panel», «herramienta» o «seccion»: así la extensión no hace nada.")
    val todos = (permisos + internet.map { INTERNET + it }).distinct()
    if (todos.size > 30) throw Explicado("Son demasiados permisos y sitios. El máximo es 30.")
    return Extension(nombre, seccion, todos, aspecto, panel, herramienta)
}
