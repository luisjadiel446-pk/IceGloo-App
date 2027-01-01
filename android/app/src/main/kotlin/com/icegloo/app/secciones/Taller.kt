package com.icegloo.app.secciones

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import com.icegloo.app.ui.Aviso
import kotlinx.coroutines.*
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

enum class Estado(val texto: String) { GUARDADO("Guardado"), LOCAL("Guardado en este móvil"), PENDIENTE("Sin guardar…"), GUARDANDO("Guardando…"), FALLO("Sin guardar. Se reintentará"), SIN_PERMISO("Solo puedes leer este proyecto"), SIN_ACCESO("Ya no tienes acceso") }

/** Studio: el proyecto abierto. Guarda solo y no pisa lo que cambien otras personas en otros archivos. */
class Taller(f: Fuente, ambito: CoroutineScope, private val recuerdo: Recuerdo) : Seccion(f, ambito) {
    var proyectos by mutableStateOf<List<Proyecto>>(emptyList()); private set
    var abierto by mutableStateOf<ProyectoLleno?>(null); private set
    var contenido by mutableStateOf(Contenido("", null, emptyMap())); private set
    var archivo by mutableStateOf<String?>(null); private set
    var pestanas by mutableStateOf<List<String>>(emptyList()); private set
    var cerradas by mutableStateOf<Set<String>>(emptySet()); private set
    var estado by mutableStateOf(Estado.GUARDADO); private set
    /** Sube cuando el texto abierto cambia por fuera del editor. */
    var revision by mutableIntStateOf(0); private set
    var versiones by mutableStateOf<List<Version>?>(null); private set
    var compilaciones by mutableStateOf<List<Compilacion>?>(null); private set

    private var base = contenido
    private var sucio = false
    private var espera: Job? = null
    private val cerrojo = Mutex()

    val mio get() = abierto?.dueno == f.yo
    val yo get() = f.yo
    val texto get() = archivo?.let { contenido.archivos[it] }.orEmpty()

    override suspend fun leer() {
        proyectos = f.proyectos()
        if (abierto != null && proyectos.none { it.id == abierto?.id }) { if (sucio) estado = Estado.SIN_ACCESO else cerrar() }
        if (abierto == null) (proyectos.firstOrNull { it.id == recuerdo.leer("proyecto") } ?: proyectos.firstOrNull())?.let { entrar(it.id) }
    }

    private fun cerrar() { espera?.cancel(); sucio = false; abierto = null; contenido = Contenido("", null, emptyMap()); base = contenido; archivo = null; pestanas = emptyList(); versiones = null }

    private suspend fun entrar(id: String) {
        val p = f.proyecto(id) ?: throw Explicado("Ya no tienes acceso a ese proyecto.")
        espera?.cancel(); sucio = false
        abierto = p; base = p.contenido; contenido = base; cerradas = emptySet(); versiones = null; estado = guardadoEn(id)
        recuerdo.poner("proyecto", id)
        pestanas = emptyList(); archivo = null
        (recuerdo.leer("archivo:$id")?.takeIf { it in base.archivos } ?: archivoPrincipal(base))?.let(::ver)
    }

    /** Cambia de proyecto. Si lo último no se pudo guardar, se queda donde está para no perderlo. */
    fun abrir(id: String, luego: () -> Unit = {}) {
        if (abierto?.id == id) { luego(); return }
        hacer(luego = luego) { exigirGuardado(); entrar(id) }
    }
    private suspend fun exigirGuardado() { if (!guardar()) throw Explicado("Los últimos cambios no se han guardado todavía. Revisa la conexión y vuelve a probar.") }
    private fun guardadoEn(id: String) = if (f.soloAqui(id)) Estado.LOCAL else Estado.GUARDADO
    /** Para lo que el servidor hace con el proyecto: tiene que haberle llegado todo. */
    private suspend fun exigirSubido() { exigirGuardado(); if (abierto?.let { f.soloAqui(it.id) } == true) throw SinRed() }
    /** Ha vuelto la conexión y se ha subido lo pendiente. */
    suspend fun volver() { cargar(callada = true).join(); mirar(); abierto?.let { if (estado == Estado.LOCAL) estado = guardadoEn(it.id) } }
    fun descartar() { val p = abierto ?: return; hacer("Cambios descartados.") { entrar(p.id) } }

    fun ver(nombre: String) {
        if (nombre !in contenido.archivos) return
        archivo = nombre; if (nombre !in pestanas) pestanas = pestanas + nombre
        abierto?.let { recuerdo.poner("archivo:${it.id}", nombre) }; revision++
    }
    fun quitarPestana(nombre: String) { if (pestanas.size < 2) return; pestanas = pestanas - nombre; if (nombre == archivo) ver(pestanas.last()) }
    fun plegar(carpeta: String) { cerradas = if (carpeta in cerradas) cerradas - carpeta else cerradas + carpeta }

    private fun cambiar(nuevo: Contenido) { contenido = nuevo; sucio = true; estado = Estado.PENDIENTE; programar(800) }
    fun escribir(texto: String) { val a = archivo ?: return; if (contenido.archivos[a] != texto) cambiar(contenido.copy(archivos = contenido.archivos + (a to texto))) }
    fun renombrar(nombre: String) { if (nombre.isNotBlank()) cambiar(contenido.copy(nombre = nombre.trim().take(80))) }
    fun hacerPrincipal(nombre: String) = cambiar(contenido.copy(principal = nombre))
    private fun nombreMalo(nombre: String) = when { !nombreArchivoValido(nombre) -> "Usa letras sin acentos, números, puntos y guiones. Para una carpeta: carpeta/archivo.html"; nombre in contenido.archivos -> "Ya hay un archivo con ese nombre."; else -> null }
    /** Devuelve por qué no se puede, o null si se creó. */
    fun crearArchivo(nombre: String, texto: String = "", reemplazar: Boolean = false): String? {
        nombreMalo(nombre)?.let { if (!reemplazar || nombre !in contenido.archivos) return it }
        cambiar(contenido.copy(archivos = contenido.archivos + (nombre to texto))); ver(nombre); return null
    }
    fun renombrarArchivo(viejo: String, nuevo: String): String? {
        if (viejo == nuevo) return null
        nombreMalo(nuevo)?.let { return it }
        val texto = contenido.archivos[viejo] ?: return "Ese archivo ya no existe."
        cambiar(contenido.copy(principal = if (archivoPrincipal(contenido) == viejo) nuevo else contenido.principal, archivos = contenido.archivos - viejo + (nuevo to texto)))
        pestanas = pestanas.map { if (it == viejo) nuevo else it }; if (archivo == viejo) ver(nuevo); return null
    }
    fun borrarArchivo(nombre: String) {
        if (contenido.archivos.size < 2) { fallo("El proyecto necesita al menos un archivo."); return }
        cambiar(contenido.copy(archivos = contenido.archivos - nombre)); ordenarPestanas()
    }
    private fun ordenarPestanas() { pestanas = pestanas.filter { it in contenido.archivos }; if (archivo !in contenido.archivos) { archivo = null; archivoPrincipal(contenido)?.let(::ver) } }

    // El guardado va aparte de la espera: cancelar la espera no debe cortar un guardado a medias.
    private fun programar(ms: Long) { espera?.cancel(); espera = ambito.launch { delay(ms); ambito.launch { guardar() } } }

    suspend fun guardar(): Boolean = cerrojo.withLock {
        val p = abierto ?: return true
        if (!sucio) return true
        espera?.cancel(); sucio = false; estado = Estado.GUARDANDO
        val enviado = contenido; val antes = base
        try {
            val r = f.guardar(p.id, enviado.archivos.filter { (k, v) -> antes.archivos[k] != v }, (antes.archivos.keys - enviado.archivos.keys).toList(),
                enviado.nombre.takeIf { it != antes.nombre }, enviado.principal.takeIf { it != antes.principal })
            if (r == null) { sucio = true; estado = Estado.SIN_PERMISO; return false }
            if (abierto?.id != p.id) return true
            base = enviado; recibir(r)
            if (!sucio) estado = guardadoEn(p.id)
            true
        } catch (e: CancellationException) { sucio = true; throw e }
        catch (_: Exception) { sucio = true; estado = Estado.FALLO; programar(10_000); false }
    }
    private fun recibir(r: ProyectoLleno) {
        val antes = texto
        contenido = unir(contenido, base, r.contenido); base = r.contenido; abierto = r
        ordenarPestanas(); if (texto != antes) revision++
        proyectos = proyectos.map { if (it.id == r.id) it.copy(name = contenido.nombre, cambiado = r.cambiado) else it }
    }
    /** Trae lo que hayan cambiado otras personas o tus IA. */
    suspend fun mirar() {
        val p = abierto ?: return
        try {
            val fecha = f.cambiado(p.id)
            if (abierto?.id != p.id) return
            if (fecha == null) { estado = Estado.SIN_ACCESO; return }
            if (fecha == p.cambiado) return
            cerrojo.withLock { val r = f.proyecto(p.id) ?: return; if (abierto?.id == p.id && r.cambiado != abierto?.cambiado) recibir(r) }
        } catch (e: CancellationException) { throw e } catch (_: Exception) {}
    }

    // ---- Proyectos ----
    fun crear(nombre: String, equipo: Boolean = false, copia: Boolean = false, luego: () -> Unit = {}) = hacer("Proyecto creado.", luego) {
        exigirGuardado()
        val p = f.crear((if (copia) contenido else PLANTILLA).copy(nombre = nombre.trim().take(80)), equipo)
        proyectos = f.proyectos(); entrar(p.id)
    }
    fun borrar() = hacer("Proyecto eliminado.") { val p = abierto ?: return@hacer; f.borrarProyecto(p.id); cerrar(); leer() }

    // ---- Historial ----
    fun verHistorial() = hacer { versiones = null; exigirSubido(); versiones = f.versiones(abierto!!.id, 60) }
    fun restaurar(v: Version) = hacer("Versión restaurada. La anterior queda en el historial.") {
        exigirSubido()
        recibir(f.restaurar(v.id) ?: throw Explicado("No tienes permiso para restaurar.")); ver(v.path); versiones = null
    }

    // ---- Publicar y APK ----
    suspend fun publicacion() = abierto?.let { f.publicacionDe(it.id) }
    fun publicar(ficha: Ficha, icono: ByteArray?, anterior: Publicacion?, luego: () -> Unit) = hacer("Publicado en la Store.", luego) {
        exigirSubido()
        val p = abierto!!
        f.publicar(ficha, icono, anterior, p.id, archivoPrincipal(contenido)!!, contenido.archivos.map { it.key to it.value.encodeToByteArray() })
    }
    /** El proyecto es una extensión: lleva extension.json. */
    val esExtension get() = FICHA_EXTENSION in contenido.archivos
    fun publicarExtension(luego: () -> Unit) {
        var ya = false
        hacer(luego = { aviso = Aviso(if (ya) "Extensión publicada. Ya está en la Store." else "Enviada. Administración la revisará antes de que salga en la Store."); luego() }) { leerExtension(contenido.archivos); exigirSubido(); ya = f.publicarExtension(abierto!!.id) }
    }
    fun verCompilaciones(callada: Boolean = false) { ambito.launch { try { compilaciones = f.compilaciones() } catch (e: CancellationException) { throw e } catch (e: Exception) { if (!callada) fallo(explicar(e)) } } }
    fun compilar(titulo: String, icono: ByteArray?, plataforma: String) = hacer("En marcha. Tarda unos minutos; puedes cerrar esta ventana.") { exigirSubido(); f.compilar(abierto!!.id, titulo.trim(), icono, plataforma); compilaciones = f.compilaciones() }
    fun bajarApk(c: Compilacion, abrir: (String) -> Unit) = hacer { abrir(f.descarga(c.id).url) }
    fun publicarApk(c: Compilacion, ficha: Ficha, luego: () -> Unit) = hacer("Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego) {
        val d = f.descarga(c.id); f.publicar(ficha, null, null, null, d.name, listOf(d.name to f.bajar(d.url)))
    }
}
