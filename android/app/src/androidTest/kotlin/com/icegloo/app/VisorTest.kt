package com.icegloo.app

import android.webkit.WebView
import androidx.test.platform.app.InstrumentationRegistry
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.PuentePrueba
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
