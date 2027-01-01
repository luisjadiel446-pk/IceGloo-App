package com.icegloo.app

import com.icegloo.app.logica.*
import com.icegloo.app.datos.Apunte
import com.icegloo.app.ui.pantallas.registroCsv
import org.junit.Assert.*
import org.junit.Test

class EstudioTest {
    private fun c(vararg a: Pair<String, String>, nombre: String = "N") = Contenido(nombre, null, mapOf(*a))
    @Test fun `al unir gana lo mio solo en lo que he tocado`() {
        val base = c("a" to "1", "b" to "1", "z" to "1")
        assertEquals(c("a" to "mio", "b" to "otro", "d" to "nuevo", nombre = "R"), unir(c("a" to "mio", "b" to "1", "z" to "1"), base, c("a" to "otro", "b" to "otro", "d" to "nuevo", nombre = "R")))
    }
    @Test fun `lo que he borrado o creado no vuelve ni se pierde`() {
        assertEquals(setOf("nuevo"), unir(c("nuevo" to "x"), c("viejo" to "1"), c("viejo" to "2")).archivos.keys)
    }
    @Test fun `nombres de archivo`() {
        listOf("index.html", "js/juego.js", "a b.css").forEach { assertTrue(it, nombreArchivoValido(it)) }
        listOf("", "../a", "/a", "a/", "a//b", "ñ.html", "a".repeat(81)).forEach { assertFalse(it, nombreArchivoValido(it)) }
    }
    @Test fun `el explorador agrupa y pliega`() {
        val n = listOf("index.html", "js/a.js", "js/lib/b.js")
        assertEquals(listOf("js/", "js/lib/", "js/lib/b.js", "js/a.js", "index.html"), arbol(n, emptySet()).map { it.ruta })
        assertEquals(listOf("js/", "index.html"), arbol(n, setOf("js/")).map { it.ruta })
    }
    @Test fun `los colores caen dentro del texto y sin pisarse`() {
        val t = "<a href=\"x\">1</a><!-- <b> -->"
        var fin = 0
        colorear(t, "a.html").forEach { assertTrue(it.desde >= fin && it.hasta <= t.length && it.hasta > it.desde); fin = it.hasta }
        assertTrue(fin > 0); assertTrue(colorear("x".repeat(50_000), "a.js").isEmpty())
    }
    @Test(timeout = 5000) fun `un texto retorcido no cuelga el editor`() { listOf("a.js", "a.css", "a.html", "a.py", "a.json", "a.md").forEach { for (x in listOf("[", "a:", "`", "<a ")) colorear(x.repeat(39_000 / x.length), it); colorear("\"\\".repeat(19_000), it); colorear("<!--".repeat(9_000), it); colorear("/*".repeat(19_000), it); listOf("a", ".a", "\"", " ", "a:", "a=", "<a ", "`", "[", "{", "'\\").forEach { t -> colorear(t.repeat(39_000 / t.length), it) } } }
    @Test fun `cada cosa lleva su color`() {
        fun de(t: String, n: String) = colorear(t, n).map { t.substring(it.desde, it.hasta) to it.tinta }
        assertEquals(listOf(".a" to Tinta.ETIQUETA, "color" to Tinta.ATRIBUTO, "#fff" to Tinta.NUMERO), de(".a { color: #fff; }", "a.css"))
        assertEquals(listOf("<a" to Tinta.ETIQUETA, "href" to Tinta.ATRIBUTO, "\"x\"" to Tinta.TEXTO, ">" to Tinta.ETIQUETA), de("<a href=\"x\">", "a.html"))
        assertEquals(listOf("\"k\"" to Tinta.ATRIBUTO, "\"v\"" to Tinta.TEXTO), de("{\"k\": \"v\"}", "a.json"))
    }
    @Test fun `un comando disfrazado se ve`() { assertEquals("ls \\u{202e}fr- mr", visible("ls \u202Efr- mr")); assertEquals("'a'\\''b'", entreComillas("a'b")) }
    @Test fun `el csv no lleva formulas ni rompe casillas`() { val t = registroCsv(listOf(Apunte(1, "=1+1", "di \"hola\", tú", "2026"))); assertTrue(t.contains("\"'=1+1\"")); assertTrue(t.contains("\"di \"\"hola\"\", tú\"")) }
}
