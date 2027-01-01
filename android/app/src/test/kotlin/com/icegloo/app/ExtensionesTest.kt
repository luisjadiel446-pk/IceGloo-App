package com.icegloo.app

import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import com.icegloo.app.secciones.*
import com.icegloo.app.ui.pantallas.responder
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.*
import org.junit.Assert.*
import org.junit.Test

class ExtensionesTest {
    private val f = FuenteFalsa(); private val r = RecuerdoFalso()
    private fun nueva() = Extensiones(f, CoroutineScope(Dispatchers.Unconfined), r)
    private fun lee(json: String) = leerExtension(mapOf("extension.json" to json, "a.html" to ""))
    private fun falla(dice: String, json: String) { val e = runCatching { lee(json) }.exceptionOrNull(); assertTrue("$dice ≠ ${e?.message}", e is Explicado && dice in e.message!!) }
    private fun pide(p: Puente, que: String, datos: String = "{}") = runBlocking { p.pedir(que, Json.parseToJsonElement(datos).jsonObject) }
    private fun niega(p: Puente, que: String) = assertTrue(que, runCatching { pide(p, que) }.exceptionOrNull() is Explicado)

    @Test fun `las plantillas son validas`() { assertNotNull(leerExtension(Plantilla.ASPECTO.leer()).aspecto); Plantilla.entries.drop(1).forEach { assertEquals("index.html", leerExtension(it.leer()).pagina) } }
    @Test fun `explica lo que esta mal en la ficha`() {
        falla("error de escritura", "{\"nombre\""); falla("«nombre»", "{}"); falla("así la extensión", "{\"nombre\":\"A\"}"); falla("que no existe", "{\"nombre\":\"A\",\"seccion\":\"b.html\"}")
        falla("El permiso «correo»", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":[\"correo\"]}"); falla("le falta el color", "{\"nombre\":\"A\",\"tema\":{\"oscuro\":{}}}"); falla("«seccion»", "{\"nombre\":\"A\",\"tipo\":\"pesada\",\"panel\":\"a.html\"}"); falla("no lleva «seccion»", "{\"nombre\":\"A\",\"tipo\":\"ligera\",\"seccion\":\"a.html\"}"); falla("«ligera» o «pesada»", "{\"nombre\":\"A\",\"tipo\":\"media\",\"panel\":\"a.html\"}")
        falla("no es un sitio", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"internet\":[\"https://a.com/x\"]}"); falla("«alto»", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"alto\":9000}"); falla("«icono»", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"icono\":\"a.html\"}")
        falla("tiene que ser una lista", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":\"perfil\"}")
    }
    @Test fun `un aspecto ilegible no se acepta`() { falla("casi no se lee", Plantilla.ASPECTO.leer().getValue("extension.json").replace("#F4F1FF", "#15132A")) }
    @Test fun `sin permiso no se ve nada y nunca sale el correo`() {
        val nada = PuenteReal(f, Agregado("x1", "X", section = "a"), emptyList()); for (que in listOf("perfil", "proyectos", "archivos", "grupos", "sesion", "store")) niega(nada, que)
        val todo = PuenteReal(f, Agregado("x1", "X", permissions = PERMISOS.keys.toList(), section = "a"), PERMISOS.keys); val salida = listOf("perfil", "proyectos", "grupos").joinToString { pide(todo, it).toString() }
        assertTrue("ana_01" in salida); assertFalse("@" in salida); assertFalse("Clase de diseño" in salida) // a ese grupo solo está invitada
        assertFalse(pide(PuentePrueba(PERMISOS.keys), "perfil").toString().contains("ana"))
    }
    @Test fun `cada extension guarda en su sitio`() {
        val p = PuenteReal(f, Agregado("x1", "X", section = "a"), emptyList()); pide(p, "guardar", """{"clave":"a","valor":{"n":1}}"""); pide(p, "guardar", """{"clave":"a","valor":2,"comun":true}""")
        assertEquals("""{"n":1}""", pide(p, "leer", """{"clave":"a"}""").toString()); assertEquals(1, pide(p, "lista", """{"comun":true}""").jsonArray.size)
        pide(p, "borrar", """{"clave":"a"}"""); assertEquals(JsonNull, pide(p, "leer", """{"clave":"a"}"""))
    }
    @Test fun `las respuestas llevan su numero y los fallos se explican`() = runBlocking {
        val p = PuentePrueba(emptyList()); val o = Json.parseToJsonElement(responder(p, """{"turn":3,"n":9,"what":"perfil","data":"{}"}""")!!).jsonObject
        assertEquals("[3,9,false]", listOf(o["turn"], o["n"], o["ok"]).joinToString(",", "[", "]")); assertTrue("permiso" in o["value"].toString()); assertNull(responder(p, "basura"))
    }
    @Test fun `agregar un aspecto lo pone y se recuerda al volver`() {
        f.puestas = emptyList(); val x = nueva(); x.cargar(); assertNull(x.aspecto); x.agregar(EXTENSIONES[1]); assertEquals("x2", x.usado?.first); assertNotNull(nueva().aspecto)
        x.quitar(EXTENSIONES[1]); assertNull(x.aspecto); assertNull(nueva().aspecto); assertEquals(listOf("agregar x2 []", "quitar x2"), f.hechos)
    }
    @Test fun `las ligeras se aceptan enteras y las pesadas solo internet`() {
        f.puestas = emptyList(); val x = nueva(); x.cargar(); assertEquals(listOf("internet:api.ejemplo.com"), x.faltan(EXTENSIONES[2])); assertEquals(listOf("proyectos"), x.faltan(EXTENSIONES[4]))
        x.agregar(EXTENSIONES[2]); x.agregar(EXTENSIONES[4]); assertEquals(listOf("agregar x3 [internet:api.ejemplo.com]", "agregar x5 [proyectos]"), f.hechos); assertEquals(listOf("x3"), x.conSeccion.map { it.id })
        x.permitir(EXTENSIONES[2], "grupos", true); assertEquals("agregar x3 [grupos, internet:api.ejemplo.com]", f.hechos.last()); x.permitir(EXTENSIONES[2], "grupos", false); assertEquals(listOf("internet:api.ejemplo.com"), f.puestas.last().granted)
    }
    @Test fun `una pesada pregunta al usarlo y no insiste`() {
        val p = PuenteReal(f, EXTENSIONES[2], listOf("internet:api.ejemplo.com")); val dichas = mutableListOf<String>(); var digo = false; p.preguntar = { dichas += it.titulo; digo }
        niega(p, "proyectos"); assertEquals(0, dichas.size) // no lo pide en su ficha: ni se pregunta
        niega(p, "grupos"); niega(p, "grupos"); niega(p, "grupos"); assertEquals(2, dichas.size)
        digo = true; pide(p, "perfil"); pide(p, "perfil"); assertEquals(3, dichas.size); assertEquals("agregar x3 [internet:api.ejemplo.com, perfil]", f.hechos.last())
    }
    @Test fun `registrarse pregunta una vez y no da el correo`() {
        val p = PuenteReal(f, EXTENSIONES[2], emptyList()); niega(p, "entrar"); assertNull(f.registro); var veces = 0; p.preguntar = { veces++; true }
        val yo = pide(p, "entrar").jsonObject; pide(p, "entrar"); assertEquals(1, veces); assertEquals("r-x3", yo["id"]!!.jsonPrimitive.content); assertFalse("@" in yo.toString()); assertFalse("\"yo\"" in yo.toString())
    }
    @Test fun `una herramienta recibe el proyecto abierto`() {
        niega(PuenteReal(f, EXTENSIONES[4], listOf("proyectos")), "proyecto"); assertTrue("index.html" in pide(PuenteReal(f, EXTENSIONES[4], listOf("proyectos"), "p1" to PLANTILLA), "proyecto").toString())
    }
    @Test fun `solo entra a los sitios aceptados`() {
        val s = listOf("api.a.com", "*.b.com"); assertTrue(sitioPermitido("api.a.com", s) && sitioPermitido("x.b.com", s)); for (no in listOf("a.com", "api.a.com.malo.net", "malob.com", "b.com", null)) assertFalse(no, sitioPermitido(no, s)); assertTrue(sitioPermitido("z.net", listOf("*")))
    }
    @Test fun `el servidor explica por que no`() { assertEquals("Solo administración puede hacer eso.", explicar(Exception("ICE: Solo administración puede hacer eso.\nURL: https://x"))) }
}
