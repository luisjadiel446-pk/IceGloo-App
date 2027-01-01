package com.icegloo.app

import com.icegloo.app.datos.*
import com.icegloo.app.logica.Contenido
import com.icegloo.app.secciones.Estado
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.Taller
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonPrimitive
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.io.IOException
import java.nio.file.Files

/** Un servidor con varios proyectos que se puede apagar. */
private class Servidor : FuenteFalsa() {
    var apagado = false
    var escribe = true
    val proyectos = linkedMapOf("p1" to ProyectoLleno("p1", "yo", "Laberinto", mapOf("index.html" to "uno", "b.js" to "b"), "index.html", false, "2027-01-01T00:00:00Z"), "p2" to ProyectoLleno("p2", "yo", "Otro", mapOf("index.html" to "dos"), "index.html", false, "2027-01-01T00:00:00Z"))
    private var reloj = 1
    var pierdeRespuesta = false
    private fun va() { if (apagado) throw IOException("Unable to resolve host") }
    override suspend fun proyectos(): List<Proyecto> { va(); return proyectos.values.map { Proyecto(it.id, it.name, it.dueno, it.equipo, it.cambiado, it.cambiado) } }
    override suspend fun proyecto(id: String): ProyectoLleno? { va(); return proyectos[id] }
    override suspend fun cambiado(id: String): String? { va(); return proyectos[id]?.cambiado }
    override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? {
        va(); hechos += "guardar $id ${poner.keys.sorted()} $quitar"; val p = proyectos[id] ?: return null; if (!escribe) return null
        return p.copy(files = p.files + poner - quitar.toSet(), name = nombre ?: p.name, cambiado = "2027-01-01T00:00:0${reloj++}Z").also { proyectos[id] = it }
    }
    override suspend fun crear(contenido: Contenido, equipo: Boolean, id: String?): ProyectoLleno {
        va(); if (id in proyectos) throw Exception("23505 duplicate key")
        val p = ProyectoLleno(id ?: "x", "yo", contenido.nombre, contenido.archivos, contenido.principal, equipo, "2027-01-01T00:01:00Z"); proyectos[p.id] = p
        if (pierdeRespuesta) { pierdeRespuesta = false; throw IOException("reset") }
        return p
    }
    override suspend fun borrarProyecto(id: String) { va(); proyectos.remove(id) }
    override suspend fun extensiones(): List<Agregado> { va(); return super.extensiones() }
    override suspend fun misExtensiones(): List<Puesta> { va(); return super.misExtensiones() }
    override suspend fun archivosExtension(id: String): Map<String, String> { va(); return mapOf("index.html" to id) }
    override suspend fun leerDatos(id: String, comun: Boolean, clave: String, exacta: Boolean): List<DatoExtension> { va(); return super.leerDatos(id, comun, clave, exacta) }
    override suspend fun escribirDato(id: String, comun: Boolean, clave: String, valor: kotlinx.serialization.json.JsonElement) { va(); super.escribirDato(id, comun, clave, valor) }
    override suspend fun entrarExtension(id: String, aceptar: Boolean): Registro? { va(); return super.entrarExtension(id, aceptar) }
    override suspend fun store(): List<Publicacion> { va(); return super.store() }
    override suspend fun leer(p: Publicacion): Map<String, String> { va(); return mapOf("index.html" to p.title) }
}
private class DiscoFalso : Disco {
    val datos = HashMap<String, String>()
    override suspend fun leer(nombre: String) = datos[nombre]
    override suspend fun poner(nombre: String, valor: String?) { if (valor == null) datos.remove(nombre) else datos[nombre] = valor }
    override suspend fun vaciar() = datos.clear()
}

@OptIn(ExperimentalCoroutinesApi::class)
class SinConexionTest {
    private val s = Servidor(); private val d = DiscoFalso(); private var f = FuenteLocal(s, d, "yo")
    private fun reabrir() { f = FuenteLocal(s, d, "yo") }
    private suspend fun falla(hacer: suspend () -> Unit) = try { hacer(); null } catch (e: Explicado) { e.message }

    @Test fun `un proyecto abierto se edita sin conexion y se sube al volver`() = runBlocking {
        f.proyectos(); f.proyecto("p1"); s.apagado = true
        assertEquals("uno2", f.guardar("p1", mapOf("index.html" to "uno2"), emptyList(), null, null)!!.files["index.html"]); assertTrue(f.sinRed); assertTrue(f.soloAqui("p1"))
        assertEquals("solo salen los que se pueden abrir", listOf("p1"), f.proyectos().map { it.id }); assertNotNull(falla { f.proyecto("p2") })
        reabrir(); assertEquals("sigue tras cerrar la app", "uno2", f.proyecto("p1")!!.files["index.html"]); assertFalse(f.reconectar()); assertTrue(f.porSubir)
        // Mientras, otra persona cambia otro archivo.
        s.proyectos["p1"] = s.proyectos["p1"]!!.copy(files = mapOf("index.html" to "uno", "b.js" to "suyo"), cambiado = "otro"); s.hechos.clear(); s.apagado = false
        assertTrue(f.reconectar()); assertFalse(f.sinRed); assertFalse(f.porSubir)
        assertEquals(listOf("guardar p1 [index.html] []"), s.hechos); assertEquals(mapOf("index.html" to "uno2", "b.js" to "suyo"), s.proyectos["p1"]!!.files); assertEquals("suyo", f.proyecto("p1")!!.files["b.js"])
    }
    @Test fun `un proyecto creado sin conexion llega una sola vez`() = runBlocking {
        f.proyectos(); s.apagado = true
        val p = f.crear(Contenido("Nuevo", "index.html", mapOf("index.html" to "a")), false, null); f.guardar(p.id, mapOf("index.html" to "b"), emptyList(), null, null)
        assertTrue(p.id in f.proyectos().map { it.id }); assertEquals(p.cambiado, f.cambiado(p.id))
        s.apagado = false; s.pierdeRespuesta = true; assertFalse(f.reconectar()); assertTrue(f.reconectar())
        assertEquals(3, s.proyectos.size); assertEquals("b", s.proyectos[p.id]!!.files["index.html"]); assertFalse(f.porSubir)
        s.apagado = true; val q = f.crear(Contenido("Fuera", null, mapOf("a.txt" to "")), false, null); f.borrarProyecto(q.id); assertFalse(f.porSubir)
    }
    @Test fun `si ya no se puede escribir se guarda una copia`() = runBlocking {
        for (caso in listOf("permiso", "borrado")) {
            f.proyecto("p1"); s.apagado = true; f.guardar("p1", mapOf("index.html" to "mio"), emptyList(), null, null); s.apagado = false
            if (caso == "permiso") s.escribe = false else s.proyectos.remove("p1")
            var aviso: String? = null; f.alRescatar = { aviso = it }; assertTrue(f.reconectar()); assertEquals("Laberinto", aviso)
            val copia = s.proyectos.values.single { it.name == "Laberinto (copia)" }; assertEquals("mio", copia.files["index.html"]); assertFalse(f.porSubir); s.proyectos.remove(copia.id); s.escribe = true
        }
    }
    @Test fun `sin sesion no se toma una lista vacia por buena`() = runBlocking {
        var sesion = true; val g = FuenteLocal(s, d, "yo") { sesion }; g.proyectos(); g.proyecto("p1"); sesion = false
        assertEquals(listOf("p1"), g.proyectos().map { it.id }); assertFalse(g.reconectar()); sesion = true; assertTrue(g.reconectar()); assertEquals(2, g.proyectos().size)
    }
    @Test fun `extensiones y paginas ya abiertas`() = runBlocking {
        f.extensiones(); f.misExtensiones(); f.archivosExtension("x1"); f.agregarExtension("x4", emptyList()); val p = f.store().first(); f.leer(p); f.entrarExtension("x1", true); s.apagado = true
        assertEquals(EXTENSIONES.size, f.extensiones().size); assertEquals("x1", f.archivosExtension("x1")["index.html"]); assertEquals("se descarga al agregarla", "x4", f.archivosExtension("x4")["index.html"])
        assertEquals(p.title, f.leer(p)["index.html"]); assertNotNull(falla { f.leer(f.store()[1]) }); assertNotNull(falla { f.archivosExtension("x3") })
        assertEquals("", f.entrarExtension("x1", false)!!.codigo); assertNotNull(falla { f.entrarExtension("x3", false) }); assertNotNull(falla { f.agregarExtension("x5", emptyList()) })
    }
    @Test fun `los datos de una extension no se pierden ni se inventan`() = runBlocking {
        s.datos[false to "nota/1"] = JsonPrimitive("hola"); s.datos[false to "otra"] = JsonPrimitive("x")
        f.leerDatos("x1", false, "nota/", false); s.apagado = true
        assertEquals(listOf("nota/1"), f.leerDatos("x1", false, "nota/", false).map { it.key }); assertTrue(f.leerDatos("x1", false, "nota/2", true).isEmpty())
        assertNotNull("no se sabe, no se dice que no hay", falla { f.leerDatos("x1", false, "otra", true) }); assertNotNull(falla { f.leerDatos("x1", false, "", false) })
        f.escribirDato("x1", false, "nota/2", JsonPrimitive("dos")); f.escribirDato("x1", false, "nota/1", JsonNull); assertNotNull(falla { f.escribirDato("x1", true, "k", JsonPrimitive(1)) })
        reabrir(); assertEquals(listOf("nota/2"), f.leerDatos("x1", false, "nota/", false).map { it.key }); assertTrue(f.porSubir)
        s.apagado = false; assertTrue(f.reconectar()); assertEquals(setOf(false to "nota/2", false to "otra"), s.datos.keys); assertFalse(f.porSubir)
    }
    @Test fun `studio dice donde esta guardado`() = runTest {
        val t = Taller(f, backgroundScope, RecuerdoFalso()); t.cargar(); runCurrent(); assertEquals("p1", t.abierto!!.id); s.apagado = true
        t.escribir("sin red"); advanceTimeBy(1000); runCurrent(); assertEquals(Estado.LOCAL, t.estado)
        t.publicarExtension {}; runCurrent(); assertTrue(t.aviso!!.error)
        t.crear("Otro más"); runCurrent(); assertEquals("Otro más", t.contenido.nombre); assertEquals(Estado.LOCAL, t.estado); t.abrir("p1"); runCurrent(); assertEquals("sin red", t.texto); assertEquals(Estado.LOCAL, t.estado)
        s.apagado = false; assertTrue(f.reconectar()); t.volver(); runCurrent(); assertEquals(Estado.GUARDADO, t.estado); assertEquals("sin red", s.proyectos["p1"]!!.files["index.html"]); assertEquals("sin red", t.texto)
        val x = Extensiones(f, backgroundScope, RecuerdoFalso()); x.cargar(); runCurrent(); s.apagado = true; val y = Extensiones(f, backgroundScope, RecuerdoFalso()); y.cargar(); runCurrent(); assertEquals(x.agregadas, y.agregadas)
    }
    @Test fun `disco real y bibliotecas`() {
        val carpeta = Files.createTempDirectory("icegloo").toFile()
        runBlocking { val r = DiscoReal(File(carpeta, "a")); assertNull(r.leer("x/ñ")); r.poner("x/ñ", "é"); r.poner("x/ñ", "é2"); assertEquals("é2", r.leer("x/ñ")); r.poner("x/ñ", null); assertNull(r.leer("x/ñ")); r.poner("z", "1"); r.vaciar(); assertNull(r.leer("z")) }
        val web = com.sun.net.httpserver.HttpServer.create(java.net.InetSocketAddress("127.0.0.1", 0), 0)
        web.createContext("/lib.js") { x -> x.responseHeaders.add("Cache-Control", "max-age=0"); x.responseHeaders.add("ETag", "\"1\""); x.responseHeaders.add("Access-Control-Allow-Origin", "*"); val b = "let a".toByteArray(); x.sendResponseHeaders(200, b.size.toLong()); x.responseBody.use { it.write(b) } }
        web.createContext("/ultima") { x -> x.responseHeaders.add("Location", "/lib.js"); x.responseHeaders.add("Cache-Control", "max-age=60"); x.sendResponseHeaders(302, -1); x.close() }
        web.start(); val dir = "http://127.0.0.1:${web.address.port}"; val b = Bibliotecas(File(carpeta, "b"))
        fun pide(ruta: String) = b.pedir(dir + ruta, mapOf("Origin" to "null", "Accept-Encoding" to "br"))?.use { it.header("Access-Control-Allow-Origin") + it.body.string() }
        assertEquals("*let a", pide("/lib.js")); assertNull(pide("/ultima")); web.stop(0)
        assertEquals("*let a", pide("/lib.js")); assertEquals("*let a", pide("/ultima")); assertNull(pide("/nunca")); b.vaciar(); assertNull(pide("/lib.js")); carpeta.deleteRecursively()
        assertTrue(Bibliotecas.esBiblioteca("GET", "https", "cdn.jsdelivr.net")); assertFalse(Bibliotecas.esBiblioteca("POST", "https", "cdn.jsdelivr.net")); assertFalse(Bibliotecas.esBiblioteca("GET", "https", "api.ejemplo.com"))
    }
}
