package com.icegloo.app

import android.webkit.WebView
import androidx.test.platform.app.InstrumentationRegistry
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.Plantilla
import com.icegloo.app.secciones.PuentePrueba
import com.icegloo.app.ui.pantallas.Accesos
import com.icegloo.app.ui.pantallas.ExtensionActivity
import com.icegloo.app.ui.pantallas.crearVisor
import org.junit.Assert.assertEquals
import org.junit.Test
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit

/** El visor de verdad, en la WebView de verdad: la página corre, guarda sus datos y no sale de su marco. */
class VisorTest {
    private val pruebas = InstrumentationRegistry.getInstrumentation()
    private fun preguntar(v: WebView, js: String): String { val listo = CountDownLatch(1); var r = ""; pruebas.runOnMainSync { v.evaluateJavascript(js) { r = it; listo.countDown() } }; listo.await(5, TimeUnit.SECONDS); return r }
    private fun abrir(html: String): WebView { lateinit var v: WebView; pruebas.runOnMainSync { v = crearVisor(pruebas.targetContext, EnVisor("prueba", mapOf("index.html" to html, "js/a.js" to "window.cargado = 'si'"), "index.html")) {}; v.layout(0, 0, 400, 800) }; return v }
    private fun guardado(v: WebView, espera: String) { var r = ""; repeat(60) { r = preguntar(v, "localStorage.getItem('pagina:prueba')"); if (espera in r) return; Thread.sleep(500) }; assertEquals("lo guardado por la página", espera, r) }

    @Test fun laExtensionSoloRecibeLoQueLaAppLeDa() {
        lateinit var v: WebView
        pruebas.runOnMainSync {
            v = crearVisor(pruebas.targetContext, EnVisor("prueba", mapOf("index.html" to """<body><script>(async function () {
                var yo = await IceGloo.perfil(); await IceGloo.datos.guardar('a', { n: 7 }); var a = await IceGloo.datos.leer('a');
                var no = 'MAL'; try { await IceGloo.proyectos(); } catch (e) { no = 'negado'; }
                localStorage.setItem('resultado', [yo.usuario, a.n, no, IceGloo.tema.colores.fondo, getComputedStyle(document.documentElement).getPropertyValue('--ice-fondo').trim()].join('-'));
            })();</script></body>"""), "index.html", puente = PuentePrueba(listOf("perfil")))) {}; v.layout(0, 0, 400, 800)
        }
        guardado(v, "ejemplo-7-negado-#08090B-#08090B")
        pruebas.runOnMainSync { v.destroy() }
    }
    @Test fun laExtensionSoloSaleALosSitiosAceptados() {
        lateinit var v: WebView
        pruebas.runOnMainSync {
            v = crearVisor(pruebas.targetContext, EnVisor("prueba", mapOf("index.html" to """<body><script>(async function () {
                async function va(u) { try { await fetch(u, { mode: 'no-cors' }); return 'pasa'; } catch (e) { return 'no'; } }
                localStorage.setItem('resultado', [await va('https://example.com/'), await va('https://cdn.jsdelivr.net/npm/marked@12.0.2/package.json')].join('-'));
                location.href = 'https://example.com/';
            })();</script></body>"""), "index.html", puente = PuentePrueba(listOf("internet:api.ejemplo.com")))) {}; v.layout(0, 0, 400, 800)
        }
        guardado(v, "no-pasa"); Thread.sleep(1500)
        assertEquals("\"visor.icegloo.invalid\"", preguntar(v, "location.host"))
        pruebas.runOnMainSync { v.destroy() }
    }
    /** Lo que una página carga de internet sigue estando al quitar la conexión. */
    @Test fun loYaAbiertoFuncionaSinConexion() {
        fun orden(t: String) { android.os.ParcelFileDescriptor.AutoCloseInputStream(pruebas.uiAutomation.executeShellCommand(t)).use { it.readBytes() } }
        fun sale() = runCatching { (java.net.URL("https://cdn.jsdelivr.net/npm/jquery@3.7.1/package.json").openConnection() as java.net.HttpURLConnection).run { connectTimeout = 3000; readTimeout = 3000; useCaches = false; try { responseCode } finally { disconnect() } } }.isSuccess
        fun hasta(que: String, listo: () -> Boolean) { for (i in 1..40) { if (listo()) return; Thread.sleep(1000) }; org.junit.Assert.fail(que) }
        fun prueba(marca: String) { val v = abrir("<body><script src='https://cdn.jsdelivr.net/npm/jquery@3.7.1/dist/jquery.min.js'></script><script>localStorage.setItem('resultado', '$marca-' + typeof window.jQuery)</script></body>"); guardado(v, "$marca-function"); pruebas.runOnMainSync { v.clearCache(true); v.destroy() } }
        prueba("con")
        (pruebas.targetContext.applicationContext as IceApp).bibliotecas.pedir("https://cdn.jsdelivr.net/npm/jquery@3.7.1/dist/jquery.min.js", emptyMap())!!.use { org.junit.Assert.assertNull("sale de la copia, no de la red", it.networkResponse) }
        // El emulador de Android 8 no deja cortar la conexión.
        if (android.os.Build.VERSION.SDK_INT < 30) return prueba("copia")
        try { orden("svc wifi disable"); orden("svc data disable"); hasta("sigue habiendo conexión") { !sale() }; prueba("sin") } finally { orden("svc wifi enable"); orden("svc data enable"); hasta("no vuelve la conexión") { sale() } }
    }
    /** Sin sesión, una extensión abierta desde su icono lleva a entrar en IceGloo. */
    @Test fun desdeSuIconoPideEntrar() {
        val a = pruebas.startActivitySync(ExtensionActivity.paraAcceso(pruebas.targetContext, "00000000-0000-0000-0000-000000000000"))
        // Compose no responde a las búsquedas por texto de Android: hay que recorrer lo que se ve.
        fun textos(n: android.view.accessibility.AccessibilityNodeInfo?): List<String> = if (n == null) emptyList() else listOfNotNull(n.text?.toString(), n.contentDescription?.toString()) + (0 until n.childCount).flatMap { textos(n.getChild(it)) }
        var vistos = emptyList<String>(); for (i in 1..40) { vistos = textos(pruebas.uiAutomation.rootInActiveWindow); if ("Abrir IceGloo" in vistos) break; Thread.sleep(500) }
        org.junit.Assert.assertTrue("no se ve la pantalla de entrar, sino $vistos", "Abrir IceGloo" in vistos && "Entra en IceGloo para usarla" in vistos); a.finish()
        val dibujo = Accesos.dibujo(com.icegloo.app.datos.Agregado("x", "Notas", icon = Plantilla.SECCION.leer().getValue("icono.png"), section = "a"))
        assertEquals(432, dibujo.width); assertEquals(0xFFB3261E.toInt(), dibujo.getPixel(10, 10))
    }
    @Test fun unaPaginaNormalNoTienePuente() {
        val v = abrir("<body><script>localStorage.setItem('resultado', 'puente-' + typeof window.IceGloo)</script></body>")
        guardado(v, "puente-undefined"); pruebas.runOnMainSync { v.destroy() }
    }

    @Test fun ejecutaGuardaYAisla() {
        val v = abrir("""<body><script src="js/a.js"></script><script>
            let fuera = 'aislada'; try { fuera = parent.document.title; } catch (e) {}
            localStorage.setItem('resultado', window.cargado + '-' + fuera + '-' + (Number(localStorage.getItem('veces')) || 0));
        </script></body>""")
        guardado(v, "si-aislada-0")
        // La página no puede llevarse la app a otra dirección.
        preguntar(v, "location.href = 'https://example.com/'"); Thread.sleep(1500)
        assertEquals("\"visor.icegloo.invalid\"", preguntar(v, "location.host"))
        pruebas.runOnMainSync { v.destroy() }
    }
}
