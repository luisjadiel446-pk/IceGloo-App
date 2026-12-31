package com.icegloo.app.secciones

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.serialization.json.*

/** Lo único que una extensión puede pedir a la app. No hay forma de cambiar nada de la cuenta. */
interface Puente { suspend fun pedir(que: String, datos: JsonObject): JsonElement }

private fun JsonObject.texto(clave: String) = (this[clave] as? JsonPrimitive)?.contentOrNull.orEmpty()
private fun JsonObject.si(clave: String) = (this[clave] as? JsonPrimitive)?.booleanOrNull == true
private fun exigir(que: String, permisos: Collection<String>) {
    val hace = if (que == "archivos") "proyectos" else que
    if (hace in PERMISOS && hace !in permisos) throw Explicado("Esta extensión no tiene permiso para ver «$hace».")
}

class PuenteReal(private val f: Fuente, private val id: String, private val permisos: Collection<String>) : Puente {
    override suspend fun pedir(que: String, datos: JsonObject): JsonElement {
        exigir(que, permisos)
        val clave = datos.texto("clave"); val comun = datos.si("comun")
        return when (que) {
            "perfil" -> persona(f.personas(listOf(f.yo)).getValue(f.yo))
            "proyectos" -> buildJsonArray { f.proyectos().forEach { p -> addJsonObject { put("id", p.id); put("nombre", p.name); put("equipo", p.equipo); put("mio", p.dueno == f.yo); put("cambiado", p.cambiado) } } }
            "archivos" -> { val p = f.proyecto(datos.texto("id")) ?: throw Explicado("Ese proyecto no existe."); buildJsonObject { p.files.forEach { (k, v) -> put(k, v) } } }
            "grupos" -> {
                val miembros = f.miembros().filter { it.status == "active" }; val gente = f.personas(miembros.map { it.persona }); val mios = miembros.filter { it.persona == f.yo }.map { it.grupo }
                buildJsonArray { f.grupos().filter { it.id in mios }.forEach { g -> addJsonObject {
                    put("id", g.id); put("nombre", g.name); put("descripcion", g.description); put("mio", g.dueno == f.yo)
                    putJsonArray("miembros") { miembros.filter { it.grupo == g.id }.forEach { m -> gente[m.persona]?.let { add(JsonObject(persona(it) + ("rol" to JsonPrimitive(m.role)))) } } }
                } } }
            }
            "leer" -> f.leerDatos(id, false, clave, true).firstOrNull()?.value ?: JsonNull
            "lista" -> buildJsonArray { f.leerDatos(id, comun, clave, false).forEach { d -> addJsonObject { put("clave", d.key); put("valor", d.value); if (comun) put("autor", d.author); put("mio", d.mine); put("fecha", d.fecha) } } }
            "guardar" -> { f.escribirDato(id, comun, clave, datos["valor"] ?: JsonNull); JsonNull }
            "borrar" -> { f.escribirDato(id, comun, clave, JsonNull); JsonNull }
            else -> throw Explicado("IceGloo no conoce «$que».")
        }
    }
    private fun persona(p: Perfil) = buildJsonObject { put("usuario", p.username); put("nombre", p.nombre.ifBlank { p.username }); put("bio", p.bio); put("foto", f.foto(p.avatar)) }
}

/** Para probar desde Studio: datos inventados que se olvidan al cerrar. Nada de la cuenta sale de aquí. */
class PuentePrueba(private val permisos: Collection<String>) : Puente {
    private val guardado = LinkedHashMap<Pair<Boolean, String>, JsonElement>()
    override suspend fun pedir(que: String, datos: JsonObject): JsonElement {
        exigir(que, permisos)
        val clave = datos.texto("clave"); val comun = datos.si("comun")
        return when (que) {
            "perfil" -> Json.parseToJsonElement("""{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"Así se ve un perfil","foto":null}""")
            "proyectos" -> Json.parseToJsonElement("""[{"id":"ejemplo","nombre":"Proyecto de ejemplo","equipo":false,"mio":true,"cambiado":"2026-12-31T12:00:00Z"}]""")
            "archivos" -> Json.parseToJsonElement("""{"index.html":"<h1>Hola</h1>"}""")
            "grupos" -> Json.parseToJsonElement("""[{"id":"ejemplo","nombre":"Grupo de ejemplo","descripcion":"","mio":true,"miembros":[{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"","foto":null,"rol":"owner"}]}]""")
            "leer" -> guardado[false to clave] ?: JsonNull
            "lista" -> buildJsonArray { guardado.entries.reversed().filter { it.key.first == comun && it.key.second.startsWith(clave) }.forEach { (k, v) -> addJsonObject { put("clave", k.second); put("valor", v); if (comun) put("autor", "ejemplo"); put("mio", true); put("fecha", "2026-12-31T12:00:00Z") } } }
            "guardar", "borrar" -> { val v = datos["valor"] ?: JsonNull; if (que == "borrar" || v is JsonNull) guardado.remove(comun to clave) else guardado[comun to clave] = v; JsonNull }
            else -> throw Explicado("IceGloo no conoce «$que».")
        }
    }
}

enum class Plantilla(val carpeta: String, val nombre: String, val detalle: String, val archivos: List<String>) {
    ASPECTO("aspecto", "Aspecto", "Cambia los colores de toda la app", listOf(FICHA_EXTENSION)),
    SECCION("seccion", "Sección con datos", "Una pantalla propia, con notas privadas y un tablón común", listOf(FICHA_EXTENSION, "index.html", "styles.css", "app.js"));
    fun leer() = archivos.associateWith { n -> checkNotNull(Plantilla::class.java.getResourceAsStream("/extensiones/$carpeta/$n")).use { it.readBytes().decodeToString() } }
}

/** Las extensiones que hay, las que tiene esta persona y el aspecto puesto en este móvil. */
class Extensiones(f: Fuente, ambito: CoroutineScope, private val recuerdo: Recuerdo) : Seccion(f, ambito) {
    var todas by mutableStateOf<List<Agregado>>(emptyList()); private set
    /** Lo que se dejó ver a cada extensión agregada. */
    var puestas by mutableStateOf<Map<String, List<String>>>(emptyMap()); private set
    /** La sección abierta. */
    var abierta by mutableStateOf<Pair<Agregado, EnVisor>?>(null); private set
    /** El aspecto elegido: su extensión y sus colores. Se recuerda para ponerlo al abrir la app, también sin conexión. */
    var usado by mutableStateOf<Pair<String, Aspecto>?>(null); private set
    var probando by mutableStateOf<Aspecto?>(null)
    val aspecto get() = probando ?: usado?.second
    val agregadas get() = todas.filter { it.published && it.id in puestas }
    /** Las que añaden una pantalla, para los menús. */
    val conSeccion get() = agregadas.filter { it.section != null }

    init { usado = recuerdo.leer("aspecto")?.let { runCatching { val o = Json.parseToJsonElement(it).jsonObject; o.getValue("id").jsonPrimitive.content to leerAspecto(o["tema"])!! }.getOrNull() } }

    override suspend fun leer() {
        val (hay, mias) = f.extensiones() to f.misExtensiones()
        todas = hay; puestas = mias.associate { it.extension to it.granted }
        // Si la quitaron o la actualizaron, el aspecto de aquí se pone al día.
        usado?.let { (id, _) -> ponerAspecto(agregadas.firstOrNull { it.id == id }) }
        if (abierta?.first?.let { a -> conSeccion.none { it.id == a.id } } == true) abierta = null
    }
    /** Lo que una extensión pide ahora y todavía no se le ha dejado. */
    fun faltan(e: Agregado) = e.permissions - puestas[e.id].orEmpty().toSet()

    private fun ponerAspecto(e: Agregado?) {
        val a = e?.theme?.let { runCatching { leerAspecto(it) }.getOrNull() }
        usado = if (e != null && a != null) e.id to a else null
        recuerdo.poner("aspecto", if (usado == null) null else buildJsonObject { put("id", e!!.id); put("tema", e.theme!!) }.toString())
    }
    fun usarAspecto(e: Agregado, si: Boolean) { probando = null; ponerAspecto(e.takeIf { si }); if (si && usado == null) fallo("Ese aspecto no se puede usar en esta versión de IceGloo.") }
    fun agregar(e: Agregado) = hacer("«${e.name}» agregada.") { val nueva = e.id !in puestas; f.agregarExtension(e.id, e.permissions); leer(); if (nueva && e.theme != null) usarAspecto(e, true) }
    fun quitar(e: Agregado) = hacer("«${e.name}» quitada.") { f.quitarExtension(e.id); leer() }
    fun retirar(e: Agregado) = hacer("«${e.name}» retirada para todos.") { f.retirarExtension(e.id); leer() }
    fun entrar(e: Agregado) {
        if (faltan(e).isNotEmpty()) { fallo("«${e.name}» pide permisos nuevos. Ábrela en Extensiones para verlos."); return }
        hacer { abierta = e to EnVisor("ext-${e.id}", f.archivosExtension(e.id), e.section!!, puente = PuenteReal(f, e.id, puestas.getValue(e.id))) }
    }
    fun salir() { abierta = null }
    fun crear(p: Plantilla, luego: (String) -> Unit) = hacer { val a = p.leer(); luego(f.crear(Contenido(leerExtension(a).nombre, if (p == Plantilla.SECCION) "index.html" else FICHA_EXTENSION, a), false).id) }
}
