package com.icegloo.app

import com.icegloo.app.datos.*
import com.icegloo.app.secciones.*
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.*
import org.junit.Assert.*
import org.junit.Test

@OptIn(ExperimentalCoroutinesApi::class)
class SeccionesTest {
    private val f = FuenteFalsa()
    private fun TestScope.taller(fuente: Fuente = f, r: RecuerdoFalso = RecuerdoFalso()) = Taller(fuente, backgroundScope, r).also { it.cargar(); runCurrent() }

    @Test fun `crea un programa de Windows y no lo confunde con un APK`() = runTest {
        val t = taller(); t.compilar(" Laberinto ", null, "windows"); runCurrent()
        assertEquals(listOf("compilar p1 Laberinto windows"), f.hechos)
        assertEquals(listOf("windows", "apk"), t.compilaciones!!.map { it.platform })
        assertEquals(listOf(true, true, false, false), listOf("apk", "windows", "web", "juego").map(::esDescarga))
    }

    @Test fun `abre el principal y guarda solo al dejar de escribir`() = runTest {
        val t = taller()
        assertEquals("index.html", t.archivo); assertEquals(Estado.GUARDADO, t.estado)
        t.escribir("a"); advanceTimeBy(500); t.escribir("ab"); advanceTimeBy(500); runCurrent()
        assertTrue(f.hechos.isEmpty()); assertEquals(Estado.PENDIENTE, t.estado)
        advanceTimeBy(400); runCurrent()
        assertEquals(listOf("guardar [index.html] []"), f.hechos); assertEquals("ab", f.servidor.files["index.html"]); assertEquals(Estado.GUARDADO, t.estado)
    }
    @Test fun `si falla la red avisa y reintenta sin perder nada`() = runTest {
        var falla = true
        val g = object : FuenteFalsa() { override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? { if (falla) error("sin red"); return super.guardar(id, poner, quitar, nombre, principal) } }
        val t = taller(g); t.escribir("mio"); advanceTimeBy(900); runCurrent()
        assertEquals(Estado.FALLO, t.estado); assertEquals("mio", t.texto)
        t.abrir("p2"); runCurrent(); assertEquals("no cambia de proyecto con cambios sin guardar", "p1", t.abierto?.id); assertTrue(t.aviso!!.error)
        falla = false; advanceTimeBy(10_100); runCurrent()
        assertEquals("mio", g.servidor.files["index.html"]); assertEquals(Estado.GUARDADO, t.estado)
    }
    @Test fun `escribir mientras se guarda no se pierde ni corta el guardado`() = runTest {
        val puerta = CompletableDeferred<Unit>()
        val g = object : FuenteFalsa() { override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? { puerta.await(); return super.guardar(id, poner, quitar, nombre, principal) } }
        val t = taller(g); t.escribir("uno"); advanceTimeBy(900); runCurrent(); assertEquals(Estado.GUARDANDO, t.estado)
        t.escribir("dos"); puerta.complete(Unit); runCurrent()
        assertEquals("dos", t.texto); assertEquals("uno", g.servidor.files["index.html"]); assertEquals(Estado.PENDIENTE, t.estado)
        advanceTimeBy(900); runCurrent(); assertEquals("dos", g.servidor.files["index.html"]); assertEquals(2, g.hechos.size)
    }
    @Test fun `sin permiso no reintenta`() = runTest {
        var veces = 0
        val g = object : FuenteFalsa() { override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? { veces++; return null } }
        val t = taller(g); t.escribir("x"); advanceTimeBy(60_000); runCurrent()
        assertEquals(1, veces); assertEquals(Estado.SIN_PERMISO, t.estado)
    }
    @Test fun `lo que cambia otra persona llega sin pisar lo mio`() = runTest {
        val t = taller(); t.escribir("mio")
        f.servidor = f.servidor.copy(files = f.servidor.files + ("styles.css" to "suyo") + ("index.html" to "suyo"), cambiado = "2030-01-01T00:00:00Z")
        t.mirar(); assertEquals("suyo", t.contenido.archivos["styles.css"]); assertEquals("mio", t.texto)
        advanceTimeBy(900); runCurrent(); assertEquals("mio", f.servidor.files["index.html"]); assertEquals("suyo", f.servidor.files["styles.css"])
    }
    @Test fun `renombrar y borrar archivos`() = runTest {
        val t = taller()
        assertNotNull(t.crearArchivo("index.html")); assertNotNull(t.crearArchivo("../x")); assertNull(t.crearArchivo("a.html"))
        assertNull(t.renombrarArchivo("index.html", "inicio.html")); assertEquals("inicio.html", t.contenido.principal)
        t.borrarArchivo("a.html"); assertFalse("a.html" in t.pestanas)
        advanceTimeBy(900); runCurrent(); assertFalse("index.html" in f.servidor.files); assertTrue("inicio.html" in f.servidor.files)
    }
    @Test fun `pulsar dos veces hace una sola cosa`() = runTest {
        val t = taller(); t.crear("Uno"); t.crear("Uno"); runCurrent(); assertEquals(listOf("crear Uno"), f.hechos)
    }
    @Test fun `una actualizacion callada que falla no borra lo que se ve`() = runTest {
        var falla = false
        val g = object : FuenteFalsa() { override suspend fun grupos(): List<Grupo> { if (falla) error("sin red"); return super.grupos() } }
        val s = Grupos(g, backgroundScope); s.cargar(); runCurrent(); falla = true; s.cargar(callada = true); runCurrent()
        assertEquals(2, s.grupos.size); assertNull(s.aviso); s.cargar(); runCurrent(); assertTrue(s.aviso!!.error)
    }
    @Test fun `el servidor de conexiones caido no tapa lo demas`() = runTest {
        val g = object : FuenteFalsa() { override suspend fun conexiones(): List<ConexionMcp> = error("caído") }
        val s = Conectores(g, backgroundScope); s.cargar(); runCurrent(); assertNull(s.conexiones); assertEquals(1, s.apps.size); assertNull(s.aviso)
    }
    @Test fun `la biblioteca suma solo lo mio y cubre treinta dias`() = runTest {
        val s = Biblioteca(f, backgroundScope); s.cargar(); runCurrent(); assertEquals(30, s.porDia.size); assertEquals(3L, s.porDia.last().second); assertTrue(s.mias.all { it.dueno == "yo" })
    }
    @Test fun `un comando pendiente viejo no se puede aprobar`() = runTest {
        val g = object : FuenteFalsa() { override suspend fun comandos() = listOf(ComandoTerminal(1, "p1", "IA", "ls", "pendiente", creado = java.time.Instant.now().minusSeconds(700).toString())) }
        val s = Termux(g, backgroundScope); s.cargar(); runCurrent(); assertTrue(s.pendientes.isEmpty()); assertEquals(1, s.hechos.size)
    }
}
