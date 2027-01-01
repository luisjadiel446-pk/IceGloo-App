package com.icegloo.app.secciones

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.json.*

data class Consulta(val titulo: String, val detalle: String, val boton: String)

/** Lo único que una extensión puede pedir a la app. No hay forma de cambiar nada de la cuenta. Lo que aún no tiene permitido se pregunta en ese momento. */
abstract class Puente(protected val nombre: String, private val pide: Collection<String>, concedidos: Collection<String>) {
    private val concedidos = concedidos.toMutableSet()
    private val negadas = mutableMapOf<String, Int>()
    private val turno = Mutex()
    /** Los sitios de internet a los que puede conectarse. */
    val sitios = sitios(concedidos)
    /** Los pone quien enseña la extensión. */
    var preguntar: suspend (Consulta) -> Boolean = { false }
    var cerrar: () -> Unit = {}

    protected abstract suspend fun dar(que: String, datos: JsonObject): JsonElement
    protected abstract suspend fun conceder(permisos: List<String>)

    /** Tras dos «no» deja de preguntar hasta que se vuelva a abrir: así nadie insiste hasta cansar. */
    protected suspend fun consultar(clave: String, c: Consulta): Boolean {
        if ((negadas[clave] ?: 0) >= 2) return false
        return preguntar(c).also { if (!it) negadas[clave] = (negadas[clave] ?: 0) + 1 }
    }
    suspend fun pedir(que: String, datos: JsonObject): JsonElement {
        if (que == "cerrar") { cerrar(); return JsonNull }
        val hace = if (que == "archivos" || que == "proyecto") "proyectos" else que
        if (hace in PERMISOS) turno.withLock { if (hace !in concedidos) {
            if (hace !in pide) throw Explicado("Esta extensión no tiene permiso para ver «$hace».")
            if (!consultar(hace, Consulta("¿Dejar que «$nombre» lo vea?", "${PERMISOS[hace]}. Solo puede leerlo. Puedes quitarle el permiso en Extensiones.", "Permitir"))) throw Explicado("No se ha dado permiso para ver «$hace».")
            conceder(pide.filter { it in concedidos || it == hace }); concedidos += hace
        } }
        return if (que == "entrar") turno.withLock { dar(que, datos) } else dar(que, datos)
    }
    protected suspend fun registrarse() { if (!consultar("entrar", Consulta("¿Registrarte en «$nombre»?", "Recibe tu nombre, tu usuario, tu foto y un identificador que solo vale para ella. No recibe tu correo ni tu contraseña.", "Registrarme"))) throw Explicado("No te has registrado.") }
}

private fun JsonObject.texto(clave: String) = (this[clave] as? JsonPrimitive)?.contentOrNull.orEmpty()
private fun JsonObject.si(clave: String) = (this[clave] as? JsonPrimitive)?.booleanOrNull == true
private fun enJson(id: String, c: Contenido) = buildJsonObject { put("id", id); put("nombre", c.nombre); putJsonObject("archivos") { c.archivos.forEach { (k, v) -> put(k, v) } } }
private val SIN_PROYECTO get() = Explicado("No hay ningún proyecto abierto en Studio.")

/** [proyecto] es el abierto en Studio, para las herramientas. */
class PuenteReal(private val f: Fuente, private val e: Agregado, concedidos: Collection<String>, private val proyecto: Pair<String, Contenido>? = null) : Puente(e.name, e.permissions, concedidos) {
    private val id = e.id
    override suspend fun conceder(permisos: List<String>) = f.agregarExtension(id, permisos)
    override suspend fun dar(que: String, datos: JsonObject): JsonElement {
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
            "proyecto" -> proyecto?.let { (cual, c) -> enJson(cual, c) } ?: throw SIN_PROYECTO
            "entrar" -> {
                val r = f.entrarExtension(id, false) ?: run { registrarse(); f.entrarExtension(id, true)!! }
                val p = f.personas(listOf(f.yo)).getValue(f.yo)
                buildJsonObject { put("id", r.id); put("codigo", r.codigo); put("usuario", p.username); put("nombre", p.nombre.ifBlank { p.username }); put("foto", f.foto(p.avatar)) }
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
class PuentePrueba(pide: Collection<String>, concedidos: Collection<String> = pide, nombre: String = "Extensión", private val proyecto: Pair<String, Contenido>? = null) : Puente(nombre, pide, concedidos) {
    /** Una pesada se prueba como la verá la gente: pregunta antes de ver nada. */
    constructor(e: Extension, proyecto: Pair<String, Contenido>) : this(e.permisos, if (e.seccion == null) e.permisos else e.permisos.filter(::esInternet), e.nombre, proyecto)
    private val guardado = LinkedHashMap<Pair<Boolean, String>, JsonElement>()
    private var registrado = false
    override suspend fun conceder(permisos: List<String>) {}
    override suspend fun dar(que: String, datos: JsonObject): JsonElement {
        val clave = datos.texto("clave"); val comun = datos.si("comun")
        return when (que) {
            "perfil" -> Json.parseToJsonElement("""{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"Así se ve un perfil","foto":null}""")
            "proyectos" -> Json.parseToJsonElement("""[{"id":"ejemplo","nombre":"Proyecto de ejemplo","equipo":false,"mio":true,"cambiado":"2026-12-31T12:00:00Z"}]""")
            "archivos" -> Json.parseToJsonElement("""{"index.html":"<h1>Hola</h1>"}""")
            "grupos" -> Json.parseToJsonElement("""[{"id":"ejemplo","nombre":"Grupo de ejemplo","descripcion":"","mio":true,"miembros":[{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"","foto":null,"rol":"owner"}]}]""")
            "proyecto" -> proyecto?.let { (cual, c) -> enJson(cual, c) } ?: throw SIN_PROYECTO
            "entrar" -> { if (!registrado) { registrarse(); registrado = true }; Json.parseToJsonElement("""{"id":"ejemplo","codigo":"ejemplo","usuario":"ejemplo","nombre":"Persona de ejemplo","foto":null}""") }
            "leer" -> guardado[false to clave] ?: JsonNull
            "lista" -> buildJsonArray { guardado.entries.reversed().filter { it.key.first == comun && it.key.second.startsWith(clave) }.forEach { (k, v) -> addJsonObject { put("clave", k.second); put("valor", v); if (comun) put("autor", "ejemplo"); put("mio", true); put("fecha", "2026-12-31T12:00:00Z") } } }
            "guardar", "borrar" -> { val v = datos["valor"] ?: JsonNull; if (que == "borrar" || v is JsonNull) guardado.remove(comun to clave) else guardado[comun to clave] = v; JsonNull }
            else -> throw Explicado("IceGloo no conoce «$que».")
        }
    }
}

enum class Plantilla(val carpeta: String, val nombre: String, val detalle: String, val archivos: List<String>) {
    ASPECTO("aspecto", "Ligera: aspecto", "Cambia los colores de toda la app", listOf(FICHA_EXTENSION)),
    PANEL("panel", "Ligera: panel en Inicio", "Un recuadro con el tiempo, conectado a un servicio de internet", listOf(FICHA_EXTENSION, "index.html", "styles.css", "app.js")),
    HERRAMIENTA("herramienta", "Ligera: herramienta de Studio", "Revisa el proyecto abierto y avisa de lo que falta", listOf(FICHA_EXTENSION, "index.html", "app.js")),
    SECCION("seccion", "Pesada: app completa", "Diseño propio, registro con la cuenta, datos e icono para la pantalla de inicio", listOf(FICHA_EXTENSION, "index.html", "styles.css", "app.js", "icono.png"));
    fun leer() = archivos.associateWith { n -> checkNotNull(Plantilla::class.java.getResourceAsStream("/extensiones/$carpeta/$n")).use { it.readBytes().decodeToString() } }
}

/** Las extensiones que hay, las que tiene esta persona y el aspecto puesto en este móvil. */
class Extensiones(f: Fuente, ambito: CoroutineScope, private val recuerdo: Recuerdo) : Seccion(f, ambito) {
    var todas by mutableStateOf<List<Agregado>>(emptyList()); private set
    /** Lo que se dejó ver a cada extensión agregada. */
    var puestas by mutableStateOf<Map<String, List<String>>>(emptyMap()); private set
    /** Lo que esta persona ha mandado a revisar. Solo para quien desarrolla. */
    var envios by mutableStateOf<List<Envio>>(emptyList()); private set
    val yo get() = f.yo
    /** El aspecto elegido: su extensión y sus colores. Se recuerda para ponerlo al abrir la app, también sin conexión. */
    var usado by mutableStateOf<Pair<String, Aspecto>?>(null); private set
    var probando by mutableStateOf<Aspecto?>(null)
    val aspecto get() = probando ?: usado?.second
    val agregadas get() = todas.filter { it.published && it.id in puestas }
    /** Las pesadas, para los menús: se abren aparte. */
    val conSeccion get() = agregadas.filter { it.section != null && faltan(it).isEmpty() }
    val conPanel get() = agregadas.filter { it.panel != null && faltan(it).isEmpty() }
    val conHerramienta get() = agregadas.filter { it.tool != null && faltan(it).isEmpty() }

    init { usado = recuerdo.leer("aspecto")?.let { runCatching { val o = Json.parseToJsonElement(it).jsonObject; o.getValue("id").jsonPrimitive.content to leerAspecto(o["tema"])!! }.getOrNull() } }

    override suspend fun leer() {
        val (hay, mias) = f.extensiones() to f.misExtensiones()
        todas = hay; puestas = mias.associate { it.extension to it.granted }
        // Si la quitaron o la actualizaron, el aspecto de aquí se pone al día.
        usado?.let { (id, _) -> ponerAspecto(agregadas.firstOrNull { it.id == id }) }
    }
    fun cargarEnvios() { ambito.launch { runCatching { envios = f.envios().filter { it.dueno == yo } }.onFailure { if (it is CancellationException) throw it } } }
    /** Lo que hay que aceptar para usarla y todavía no se ha aceptado. Una pesada pregunta lo de la cuenta cuando lo necesita; los sitios de internet, antes. */
    fun faltan(e: Agregado) = e.permissions.filter { !e.pesada || esInternet(it) } - puestas[e.id].orEmpty().toSet()

    private fun ponerAspecto(e: Agregado?) {
        val a = e?.theme?.let { runCatching { leerAspecto(it) }.getOrNull() }
        usado = if (e != null && a != null) e.id to a else null
        recuerdo.poner("aspecto", if (usado == null) null else buildJsonObject { put("id", e!!.id); put("tema", e.theme!!) }.toString())
    }
    fun usarAspecto(e: Agregado, si: Boolean) { probando = null; ponerAspecto(e.takeIf { si }); if (si && usado == null) fallo("Ese aspecto no se puede usar en esta versión de IceGloo.") }
    fun agregar(e: Agregado) = hacer("«${e.name}» agregada.") { val nueva = e.id !in puestas; f.agregarExtension(e.id, e.permissions.filter { it in faltan(e) || it in puestas[e.id].orEmpty() }); leer(); if (nueva && e.theme != null) usarAspecto(e, true) }
    fun quitar(e: Agregado) = hacer("«${e.name}» quitada.") { f.quitarExtension(e.id); leer() }
    fun retirar(e: Agregado) = hacer("«${e.name}» retirada para todos.") { f.retirarExtension(e.id); leer() }
    /** Da o quita a una pesada el permiso de ver algo de la cuenta. */
    fun permitir(e: Agregado, permiso: String, si: Boolean) = hacer { val tiene = puestas[e.id].orEmpty(); f.agregarExtension(e.id, e.permissions.filter { if (it == permiso) si else it in tiene }); leer() }
    /** Prepara una de sus páginas. [proyecto] es el abierto en Studio. */
    suspend fun pagina(e: Agregado, cual: String, proyecto: Pair<String, Contenido>? = null) =
        EnVisor("ext-${e.id}", f.archivosExtension(e.id), cual, e.completa, puente = PuenteReal(f, e, puestas[e.id].orEmpty(), proyecto))
    fun crear(p: Plantilla, luego: (String) -> Unit) = hacer { val a = p.leer(); luego(f.crear(Contenido(leerExtension(a).nombre, leerExtension(a).pagina ?: FICHA_EXTENSION, a), false).id) }
}
