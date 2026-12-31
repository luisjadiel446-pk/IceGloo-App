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
data class Extension(val nombre: String, val seccion: String?, val permisos: List<String>, val aspecto: Aspecto?)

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
    val seccion = o["seccion"].texto()
    if (seccion != null && seccion !in archivos) throw Explicado("«seccion» apunta a «$seccion», que no existe.")
    val aspecto = leerAspecto(o["tema"])
    if (seccion == null && aspecto == null) throw Explicado("Añade «seccion», «tema» o los dos: así la extensión no hace nada.")
    return Extension(nombre, seccion, permisos.distinct(), aspecto)
}
