package com.icegloo.app

import android.net.Uri
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.unit.Density
import com.github.takahirom.roborazzi.captureRoboImage
import com.icegloo.app.datos.*
import com.icegloo.app.ui.*
import com.icegloo.app.ui.pantallas.*
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.time.Instant

/** Dibuja cada pantalla con datos de prueba. Las imágenes quedan en build/pantallas. */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [35], qualifiers = "w360dp-h780dp-xhdpi", application = android.app.Application::class)
class PantallasTest {
    @get:Rule val regla = createComposeRule()
    private val bien: suspend () -> Aviso = { Aviso("Hecho") }
    private val acceso = AccionesAcceso({ _, _, _ -> bien() }, { bien() }, { _, _, _ -> bien() }, { bien() })
    private val ahora = Instant.now()
    private val cuenta = Cuenta(Perfil("yo", "ana_01", null, "Ana Ruiz", "Creo juegos pequeños"), null, "ana@correo.com", google = true, dosPasos = false, espacio = 734003200,
        sesiones = listOf(Sesion("1", "IceGloo/3.0.0 (Android 15; Pixel 8)", ahora.toString(), true), Sesion("2", "Mozilla/5.0 (Windows NT 10.0) Chrome/140 Safari/537 Edg/140", ahora.minusSeconds(7200).toString(), false)))
    private val resumen = Resumen(listOf("Laberinto de hielo" to "yo", "Página de la panadería con un nombre muy largo" to "yo", "Marcador" to "otra").mapIndexed { i, (n, d) -> Proyecto("$i", n, d, i == 0, ahora.toString(), ahora.minusSeconds(4000L * i).toString()) },
        1, listOf(0, 2, 1, 4, 3, 6, 2, 0, 5, 8, 6, 9, 7, 12), 4, listOf("Claude", "Gemini"), true, listOf(Comando(1, "Claude", "ls -la", ahora.toString())), 1)
    private val nada = object : AccionesCuenta {
        override suspend fun guardarPerfil(usuario: String, nombre: String, bio: String) = bien()
        override suspend fun cambiarFoto(imagen: Uri?) = bien()
        override suspend fun cambiarCorreo(nuevo: String, clave: String) = bien()
        override suspend fun cambiarClave(actual: String, nueva: String, repetida: String) = bien()
        override suspend fun empezarDosPasos() = Result.success(AltaDosPasos("f", "JBSWY3DPEHPK3PXP", "otpauth://totp/IceGloo:ana?secret=JBSWY3DPEHPK3PXP&issuer=IceGloo"))
        override suspend fun activarDosPasos(alta: AltaDosPasos, codigo: String) = bien()
        override suspend fun quitarDosPasos(codigo: String) = bien()
        override suspend fun cerrarOtras() = bien()
        override fun ponerApariencia(valor: Apariencia) {}
        override fun salir() {}
    }

    private fun foto(nombre: String, oscuro: Boolean = true, letra: Float = 1f, contenido: @Composable () -> Unit) {
        regla.setContent {
            val d = LocalDensity.current
            CompositionLocalProvider(LocalDensity provides Density(d.density, letra)) { TemaIceGloo(oscuro, contenido) }
        }
        regla.mainClock.advanceTimeBy(2000)
        regla.onRoot().captureRoboImage("build/pantallas/$nombre.png")
    }
    @Composable private fun marco(ruta: Ruta) = Armazon(ruta, cuenta, true, {}, {}, {}, {}) {
        when (it) { Ruta.INICIO -> Inicio(cuenta, resumen, false, null, {}, {}); Ruta.PLANES -> Planes(); Ruta.MAS -> Mas(cuenta.copy(admin = true), {}); Ruta.AJUSTES -> Ajustes(cuenta, Apariencia.OSCURO, nada); else -> EnCamino(it) }
    }

    @Test fun portada() = foto("1-portada") { Acceso(acceso, null, true) }
    @Test fun entrar() = foto("2-entrar") { Acceso(acceso, null, true, Modo.ENTRAR) }
    @Test fun codigo() = foto("3-codigo") { PideCodigo({ bien() }, {}) }
    @Test fun inicio() = foto("4-inicio") { marco(Ruta.INICIO) }
    @Test fun inicioClaro() = foto("4-inicio-claro", oscuro = false) { marco(Ruta.INICIO) }
    @Test fun inicioLetraGrande() = foto("4-inicio-grande", letra = 1.5f) { marco(Ruta.INICIO) }
    @Test fun mas() = foto("5-mas") { marco(Ruta.MAS) }
    @Test @Config(qualifiers = "w360dp-h1750dp-xhdpi") fun planes() = foto("6-planes") { marco(Ruta.PLANES) }
    @Test @Config(qualifiers = "w360dp-h2650dp-xhdpi") fun ajustes() = foto("7-ajustes") { marco(Ruta.AJUSTES) }
    @Test fun studio() = foto("8-en-camino") { marco(Ruta.STUDIO) }

    @Test fun `el pago mensual cambia los precios`() {
        foto("6-planes-mensual") { marco(Ruta.PLANES) }
        regla.onNodeWithText("Mensual").performClick()
        regla.waitForIdle()
        regla.onNodeWithContentDescription("49").assertExists()
        assertEquals(3, regla.onAllNodesWithText("Próximamente").fetchSemanticsNodes().size)
    }
    @Test fun `el aviso al volver de Google sustituye al del intento anterior`() {
        var externo by mutableStateOf<Aviso?>(null)
        regla.setContent { TemaIceGloo(true) { Acceso(AccionesAcceso({ _, _, _ -> Aviso("Fallo de antes", true) }, { bien() }, { _, _, _ -> bien() }, { bien() }), externo, true, Modo.ENTRAR) } }
        regla.onNodeWithText("Entrar a mi espacio").performClick()
        regla.onNodeWithText("Fallo de antes").assertExists()
        externo = Aviso("No se completó", true)
        regla.waitForIdle()
        regla.onNodeWithText("No se completó").assertExists()
    }
    @Test fun `una cuenta de Google sin clave no la pide y una de administracion no cambia el acceso`() {
        foto("7-ajustes-google") { Ajustes(cuenta.copy(tieneClave = false), Apariencia.OSCURO, nada) }
        regla.onNodeWithContentDescription("Contraseña actual").assertDoesNotExist()
        regla.onNodeWithText("Crear una contraseña").assertExists()
    }
    @Test fun `administracion no cambia correo ni clave`() {
        foto("7-ajustes-admin") { Ajustes(cuenta.copy(admin = true), Apariencia.OSCURO, nada) }
        regla.onNodeWithContentDescription("Correo nuevo").assertDoesNotExist()
        regla.onNodeWithContentDescription("Contraseña nueva").assertDoesNotExist()
    }
}
