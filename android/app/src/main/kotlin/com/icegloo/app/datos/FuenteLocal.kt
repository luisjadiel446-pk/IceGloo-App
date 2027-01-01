package com.icegloo.app.datos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.logica.Contenido
import io.github.jan.supabase.exceptions.HttpRequestException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import java.io.File
import java.io.IOException
import java.security.MessageDigest
import java.time.Instant
import java.util.UUID

/** Lo que se queda en este móvil para usarlo sin conexión. */
interface Disco {
    suspend fun leer(nombre: String): String?
    suspend fun poner(nombre: String, valor: String?)
    suspend fun vaciar()
}
/** Un archivo por dato, en la carpeta privada de la app. */
class DiscoReal(private val carpeta: File) : Disco {
    private fun archivo(nombre: String) = File(carpeta, MessageDigest.getInstance("SHA-256").digest(nombre.encodeToByteArray()).joinToString("") { "%02x".format(it) })
    override suspend fun leer(nombre: String) = withContext(Dispatchers.IO) { archivo(nombre).takeIf { it.exists() }?.readText() }
    override suspend fun poner(nombre: String, valor: String?): Unit = withContext(Dispatchers.IO) {
        val a = archivo(nombre)
        if (valor == null) { a.delete(); return@withContext }
        // Primero aparte y luego se cambia: si se apaga el móvil no queda a medias.
        val nuevo = File(carpeta, a.name + ".nuevo")
        if (!try { carpeta.mkdirs(); nuevo.writeText(valor); nuevo.renameTo(a) } catch (_: IOException) { false }) throw Explicado("No se ha podido guardar en este móvil. Comprueba que quede espacio.")
    }
    override suspend fun vaciar(): Unit = withContext(Dispatchers.IO) { carpeta.deleteRecursively() }
}

class SinRed : Explicado("Esto necesita conexión a internet.")
fun esDeRed(e: Throwable) = e is SinRed || generateSequence(e) { it.cause }.take(5).any { it is IOException || it is HttpRequestException }

/** Un proyecto en este móvil. [base] es lo último del servidor, o null si se creó sin conexión; [mio], lo que aún no se ha subido. */
@Serializable private data class Copia(val base: ProyectoLleno?, val mio: ProyectoLleno? = null)
/** Los datos propios de una extensión. Solo se contesta sin conexión a lo que se sabe seguro: un «no hay nada» falso haría que la extensión empezara de cero y borrara lo guardado. */
@Serializable private data class Datos(val valores: Map<String, DatoExtension> = emptyMap(), val vacias: Set<String> = emptySet(), val listas: Set<String> = emptySet(), val cola: Map<String, JsonElement> = emptyMap()) {
    fun sabe(clave: String) = clave in valores || clave in vacias || cubre(clave)
    fun cubre(principio: String) = listas.any(principio::startsWith)
}

private val JSON = Json { ignoreUnknownKeys = true }
private const val MAXIMO_LISTA = 500

/** Pone una copia en el móvil delante del servidor: lo que se abre se queda aquí, y lo que se cambia sin conexión se sube al volver. */
class FuenteLocal(private val nube: Fuente, private val disco: Disco, override val yo: String, private val conSesion: () -> Boolean = { true }) : Fuente by nube {
    var sinRed by mutableStateOf(false); private set
    /** Se llama con el nombre del proyecto si ya no se puede escribir en él y lo hecho sin conexión se ha guardado en una copia. */
    var alRescatar: (String) -> Unit = {}
    private val cerrojo = Mutex()
    /** Aparte, para que los datos de una extensión no esperen a que se guarde un proyecto. */
    private val cerrojoDatos = Mutex()
    private val inicio = Mutex()
    private var pendientes: Set<String>? = null
    private var colas: Set<String> = emptySet()

    /** Quedan cambios que solo están en este móvil. */
    val porSubir get() = !pendientes.isNullOrEmpty() || colas.isNotEmpty()
    override fun soloAqui(id: String) = id in pendientes.orEmpty()

    suspend fun <T> red(accion: suspend () -> T): T { if (sinRed) throw SinRed(); return probar(accion) }
    private suspend fun <T> probar(accion: suspend () -> T): T {
        // Sin sesión el servidor contestaría con listas vacías, y parecería que se ha borrado todo.
        if (!conSesion()) { sinRed = true; throw SinRed() }
        try { return accion() } catch (e: Exception) { if (!esDeRed(e)) throw e; sinRed = true; throw SinRed() }
    }

    // ---- Lo guardado ----
    private suspend inline fun <reified T> leer(nombre: String): T? = disco.leer(nombre)?.let { runCatching { JSON.decodeFromString<T>(it) }.getOrNull() }
    private suspend inline fun <reified T> poner(nombre: String, valor: T) = disco.poner(nombre, JSON.encodeToString(valor))
    /** Del servidor, dejando copia; sin conexión, la copia. */
    private suspend inline fun <reified T> conCopia(nombre: String, falta: String? = null, noinline accion: suspend () -> T): T {
        val valor = try { red(accion) } catch (e: SinRed) { return leer<T>(nombre) ?: throw if (falta == null) e else Explicado(falta) }
        quiza { poner(nombre, valor) }; return valor
    }
    suspend fun <T> recordar(nombre: String, serie: kotlinx.serialization.KSerializer<T>, accion: suspend () -> T): T {
        val valor = try { red(accion) } catch (e: SinRed) { return disco.leer(nombre)?.let { runCatching { JSON.decodeFromString(serie, it) }.getOrNull() } ?: throw e }
        quiza { disco.poner(nombre, JSON.encodeToString(serie, valor)) }; return valor
    }
    /** Lo que ya está en el servidor no falla por no poder dejar copia aquí, por ejemplo sin espacio. */
    private suspend inline fun quiza(guardar: () -> Unit) { try { guardar() } catch (_: Explicado) {} }
    private suspend fun copia(id: String): Copia? = leer("proyecto:$id")
    private suspend fun ponerCopia(id: String, c: Copia?) {
        // La lista va primero: si se corta aquí, sobra un nombre, pero nunca se olvida un cambio.
        if (c?.mio != null) marcar(id, true)
        if (c?.mio != null) disco.poner("proyecto:$id", JSON.encodeToString(c)) else quiza { disco.poner("proyecto:$id", c?.let { JSON.encodeToString(it) }); marcar(id, false) }
    }
    private suspend fun marcados(): Set<String> = pendientes ?: inicio.withLock { pendientes ?: run { colas = leer<Set<String>>("colas").orEmpty(); leer<Set<String>>("pendientes").orEmpty().also { pendientes = it } } }
    private suspend fun marcar(id: String, si: Boolean) { val antes = marcados(); val nuevo = if (si) antes + id else antes - id; if (nuevo != antes) { poner("pendientes", nuevo); pendientes = nuevo } }
    private suspend fun marcarCola(id: String, si: Boolean) { marcados(); val nuevo = if (si) colas + id else colas - id; if (nuevo != colas) { poner("colas", nuevo); colas = nuevo } }

    // ---- Volver a tener conexión ----
    /** Prueba si hay conexión y sube lo pendiente. */
    suspend fun reconectar(): Boolean = cerrojo.withLock {
        marcados()
        try {
            probar { nube.misExtensiones() }
            for (id in marcados()) { val c = copia(id); if (c?.mio == null) marcar(id, false) else try { subir(id, c, ::probar) } catch (e: Exception) { if (e is kotlinx.coroutines.CancellationException || e is SinRed) throw e } }
            cerrojoDatos.withLock { for (id in colas) subirDatos(id, ::probar) }
        } catch (_: SinRed) { return false }
        sinRed = false; true
    }
    suspend fun olvidar() = cerrojo.withLock { cerrojoDatos.withLock { disco.vaciar(); pendientes = emptySet(); colas = emptySet() } }

    // ---- Studio ----
    override suspend fun proyectos(): List<Proyecto> = cerrojo.withLock {
        val lista = try { red { nube.proyectos() }.also { quiza { poner("proyectos", it) } } } catch (e: SinRed) {
            // Solo los que se pueden abrir.
            leer<List<Proyecto>>("proyectos").orEmpty().filter { copia(it.id) != null }.ifEmpty { if (marcados().isEmpty() && disco.leer("proyectos") == null) throw e; emptyList() }
        }
        val mios = marcados().mapNotNull { copia(it)?.mio }.associateBy { it.id }
        mios.values.filter { m -> lista.none { it.id == m.id } && copia(m.id)?.base == null }.map { Proyecto(it.id, it.name, it.dueno, it.equipo, it.cambiado, it.cambiado) } + lista.map { p -> mios[p.id]?.let { p.copy(name = it.name) } ?: p }
    }
    override suspend fun proyecto(id: String): ProyectoLleno? = cerrojo.withLock {
        val c = copia(id)
        try {
            if (c?.mio != null) try { subir(id, c, ::red) } catch (e: kotlinx.coroutines.CancellationException) { throw e } catch (e: SinRed) { throw e } catch (_: Exception) { return c.mio }
            red { nube.proyecto(id) }.also { ponerCopia(id, it?.let(::Copia)) }
        } catch (_: SinRed) { copia(id)?.let { it.mio ?: it.base } ?: throw Explicado("Este proyecto no se había abierto en este móvil. Necesita conexión la primera vez.") }
    }
    override suspend fun cambiado(id: String): String? { marcados(); return if (soloAqui(id)) copia(id)?.mio?.cambiado else red { nube.cambiado(id) } }
    override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? = cerrojo.withLock {
        val c = copia(id) ?: return red { nube.guardar(id, poner, quitar, nombre, principal) }
        val antes = c.mio ?: c.base!!
        val nuevo = antes.copy(files = antes.files - quitar.toSet() + poner, name = nombre ?: antes.name, principal = principal ?: antes.principal)
        try {
            if (c.mio == null) return red { nube.guardar(id, poner, quitar, nombre, principal) }?.also { ponerCopia(id, Copia(it)) }
            val junto = Copia(c.base, nuevo); ponerCopia(id, junto); subir(id, junto, ::red)
        } catch (_: SinRed) { if (c.mio == null) ponerCopia(id, Copia(c.base, nuevo)); nuevo }
    }
    override suspend fun crear(contenido: Contenido, equipo: Boolean, id: String?): ProyectoLleno = cerrojo.withLock {
        val suyo = id ?: UUID.randomUUID().toString()
        try { red { nube.crear(contenido, equipo, suyo) }.also { ponerCopia(it.id, Copia(it)) } }
        catch (_: SinRed) { ProyectoLleno(suyo, yo, contenido.nombre, contenido.archivos, contenido.principal, equipo, Instant.now().toString()).also { ponerCopia(suyo, Copia(null, it)) } }
    }
    override suspend fun borrarProyecto(id: String) = cerrojo.withLock {
        val nuncaSubido = copia(id).let { it != null && it.base == null }
        try { red { nube.borrarProyecto(id) } } catch (e: SinRed) { if (!nuncaSubido) throw e }
        ponerCopia(id, null)
    }
    override suspend fun restaurar(version: Long): ProyectoLleno? = cerrojo.withLock { red { nube.restaurar(version) }?.also { ponerCopia(it.id, Copia(it)) } }

    /** Sube lo hecho sin conexión. Solo van los archivos cambiados, así que no pisa lo que otra persona haya tocado en los demás. */
    private suspend fun subir(id: String, c: Copia, red: suspend (suspend () -> ProyectoLleno?) -> ProyectoLleno?): ProyectoLleno? {
        val mio = c.mio!!; var base = c.base
        if (base == null) {
            base = try { red { nube.crear(mio.contenido, mio.equipo, id) }!! }
            // Ya se había creado y la respuesta no llegó.
            catch (e: Exception) { if ("23505" !in e.message.orEmpty() && "duplicate" !in e.message.orEmpty()) throw e; red { nube.proyecto(id) } ?: throw e }
            ponerCopia(id, Copia(base, mio))
        }
        val poner = mio.files.filter { (k, v) -> base.files[k] != v }; val quitar = (base.files.keys - mio.files.keys).toList()
        val nombre = mio.name.takeIf { it != base.name }; val principal = mio.principal.takeIf { it != base.principal }
        val r = if (poner.isEmpty() && quitar.isEmpty() && nombre == null && principal == null) base else red { nube.guardar(id, poner, quitar, nombre, principal) }
        if (r != null) { ponerCopia(id, Copia(r)); return r }
        // Mientras no había conexión se borró o se perdió el permiso: lo escrito no se pierde.
        red { nube.crear(mio.contenido.copy(nombre = mio.name.take(70) + " (copia)"), false, UUID.randomUUID().toString()) }
        ponerCopia(id, null); alRescatar(mio.name); return null
    }

    // ---- Extensiones y páginas ----
    override suspend fun extensiones() = conCopia("extensiones") { nube.extensiones() }
    override suspend fun misExtensiones() = conCopia("puestas") { nube.misExtensiones() }
    override suspend fun agregarExtension(id: String, permisos: List<String>) {
        red { nube.agregarExtension(id, permisos) }
        // Se descarga ya, para que funcione sin conexión aunque no se haya abierto.
        if (disco.leer("extension:$id") == null) try { archivosExtension(id) } catch (e: kotlinx.coroutines.CancellationException) { throw e } catch (_: Exception) {}
    }
    override suspend fun quitarExtension(id: String) { red { nube.quitarExtension(id) }; disco.poner("extension:$id", null) }
    override suspend fun archivosExtension(id: String) = conCopia("extension:$id", "Esta extensión no se había abierto en este móvil. Necesita conexión la primera vez.") { nube.archivosExtension(id) }
    /** Sin conexión se sabe quién es, pero no hay código: solo lo da el servidor. */
    override suspend fun entrarExtension(id: String, aceptar: Boolean): Registro? =
        try { red { nube.entrarExtension(id, aceptar) }?.also { disco.poner("registro:$id", it.id) } } catch (e: SinRed) { Registro(disco.leer("registro:$id") ?: throw e, "") }
    override suspend fun personas(ids: Collection<String>) = if (ids.toSet() == setOf(yo)) conCopia("yo") { nube.personas(ids) } else red { nube.personas(ids) }
    override suspend fun store() = conCopia("store") { nube.store() }
    override suspend fun leer(p: Publicacion) = conCopia("pagina:${p.id}", "Esta página no se había abierto en este móvil. Necesita conexión la primera vez.") { nube.leer(p) }

    private suspend fun datos(id: String): Datos = leer("datos:$id") ?: Datos()
    private suspend fun subirDatos(id: String, red: suspend (suspend () -> Unit) -> Unit) {
        for ((clave, valor) in datos(id).cola) {
            // Si el servidor lo rechaza, insistir no serviría de nada.
            try { red { nube.escribirDato(id, false, clave, valor) } } catch (e: kotlinx.coroutines.CancellationException) { throw e } catch (e: SinRed) { throw e } catch (_: Exception) {}
            datos(id).let { poner("datos:$id", it.copy(cola = it.cola - clave)) }
        }
        marcarCola(id, false)
    }
    override suspend fun leerDatos(id: String, comun: Boolean, clave: String, exacta: Boolean): List<DatoExtension> {
        if (comun) return red { nube.leerDatos(id, true, clave, exacta) }
        return cerrojoDatos.withLock {
            marcados()
            try {
                if (id in colas) subirDatos(id, ::red)
                val lista = red { nube.leerDatos(id, false, clave, exacta) }; val d = datos(id); val nuevos = lista.associateBy { it.key }
                poner("datos:$id", if (exacta) d.copy(valores = d.valores - clave + nuevos, vacias = if (lista.isEmpty()) d.vacias + clave else d.vacias - clave)
                    else d.copy(valores = d.valores.filterKeys { !it.startsWith(clave) } + nuevos, vacias = d.vacias - nuevos.keys, listas = if (lista.size < MAXIMO_LISTA) d.listas + clave else d.listas - clave))
                lista
            } catch (e: SinRed) {
                val d = datos(id); if (if (exacta) !d.sabe(clave) else !d.cubre(clave)) throw e
                d.valores.values.filter { if (exacta) it.key == clave else it.key.startsWith(clave) }.sortedByDescending { momento(it.fecha) }
            }
        }
    }
    override suspend fun escribirDato(id: String, comun: Boolean, clave: String, valor: JsonElement) {
        if (comun) { red { nube.escribirDato(id, true, clave, valor) }; return }
        cerrojoDatos.withLock {
            marcados()
            val subido = try { red { nube.escribirDato(id, false, clave, valor) }; true } catch (_: SinRed) { marcarCola(id, true); false }
            val d = datos(id); val borra = valor is JsonNull
            poner("datos:$id", d.copy(valores = if (borra) d.valores - clave else d.valores + (clave to DatoExtension(clave, valor, null, true, Instant.now().toString())), vacias = if (borra) d.vacias + clave else d.vacias - clave, cola = if (subido) d.cola - clave else d.cola + (clave to valor)))
        }
    }
}
