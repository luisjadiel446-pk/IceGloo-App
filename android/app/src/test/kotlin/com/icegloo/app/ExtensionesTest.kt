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

    @Test fun `las plantillas son validas`() { assertNotNull(leerExtension(Plantilla.ASPECTO.leer()).aspecto); assertEquals("index.html", leerExtension(Plantilla.SECCION.leer()).seccion) }
    @Test fun `explica lo que esta mal en la ficha`() {
        falla("error de escritura", "{\"nombre\""); falla("«nombre»", "{}"); falla("así la extensión", "{\"nombre\":\"A\"}"); falla("que no existe", "{\"nombre\":\"A\",\"seccion\":\"b.html\"}")
        falla("El permiso «correo»", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":[\"correo\"]}"); falla("le falta el color", "{\"nombre\":\"A\",\"tema\":{\"oscuro\":{}}}"); falla("tiene que ser una lista", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":\"perfil\"}")
    }
    @Test fun `un aspecto ilegible no se acepta`() { falla("casi no se lee", Plantilla.ASPECTO.leer().getValue("extension.json").replace("#F4F1FF", "#15132A")) }
    @Test fun `sin permiso no se ve nada y nunca sale el correo`() {
        val nada = PuenteReal(f, "x1", emptyList()); for (que in listOf("perfil", "proyectos", "archivos", "grupos", "sesion", "store")) niega(nada, que)
        val todo = PuenteReal(f, "x1", PERMISOS.keys); val salida = listOf("perfil", "proyectos", "grupos").joinToString { pide(todo, it).toString() }
        assertTrue("ana_01" in salida); assertFalse("@" in salida); assertFalse("Clase de diseño" in salida) // a ese grupo solo está invitada
        assertFalse(pide(PuentePrueba(PERMISOS.keys), "perfil").toString().contains("ana"))
    }
    @Test fun `cada extension guarda en su sitio`() {
        val p = PuenteReal(f, "x1", emptyList()); pide(p, "guardar", """{"clave":"a","valor":{"n":1}}"""); pide(p, "guardar", """{"clave":"a","valor":2,"comun":true}""")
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
    @Test fun `si pide permisos nuevos no se abre hasta aceptarlos`() {
        f.puestas = listOf(Puesta("x3", listOf("perfil"))); val x = nueva(); x.cargar(); x.entrar(EXTENSIONES[2]); assertNull(x.abierta); assertEquals(listOf("grupos"), x.faltan(EXTENSIONES[2]))
        x.agregar(EXTENSIONES[2]); x.entrar(EXTENSIONES[2]); assertEquals("ext-x3", x.abierta?.second?.id)
    }
    @Test fun `el servidor explica por que no`() { assertEquals("Solo administración puede hacer eso.", explicar(Exception("ICE: Solo administración puede hacer eso.\nURL: https://x"))) }
}
