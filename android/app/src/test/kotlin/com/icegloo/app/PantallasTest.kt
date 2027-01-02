package com.icegloo.app

import android.net.Uri
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.unit.Density
import com.github.takahirom.roborazzi.captureRoboImage
import com.icegloo.app.datos.*
import com.icegloo.app.logica.leerAspecto
import com.icegloo.app.secciones.*
import com.icegloo.app.ui.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import androidx.compose.ui.unit.dp
import com.icegloo.app.ui.pantallas.*
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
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
        1, listOf(0, 2, 1, 4, 3, 6, 2, 0, 5, 8, 6, 9, 7, 12), 4, listOf("Claude", "Gemini"), true, listOf(Comando(1, "Claude", "ls -la", ahora.toString())), 1, CREDITOS)
    private val s by lazy { Secciones(FuenteFalsa(), CoroutineScope(SupervisorJob() + Dispatchers.Unconfined), RecuerdoFalso()) }
    private val nada = object : AccionesCuenta {
        override suspend fun quedaSinSubir() = false
        override suspend fun guardarPerfil(usuario: String, nombre: String, bio: String) = bien()
        override suspend fun cambiarFoto(imagen: Uri?) = bien()
        override suspend fun cambiarCorreo(nuevo: String, clave: String) = bien()
        override suspend fun cambiarClave(actual: String, nueva: String, repetida: String) = bien()
        override suspend fun empezarDosPasos() = Result.success(AltaDosPasos("f", "JBSWY3DPEHPK3PXP", "otpauth://totp/IceGloo:ana?secret=JBSWY3DPEHPK3PXP&issuer=IceGloo"))
        override suspend fun activarDosPasos(alta: AltaDosPasos, codigo: String) = bien()
        override suspend fun quitarDosPasos(codigo: String) = bien()
        override suspend fun cerrarOtras() = bien()
        override suspend fun borrarPaginas() = bien()
        override fun ponerApariencia(valor: Apariencia) {}
        override fun salir() {}
    }

    private fun foto(nombre: String, oscuro: Boolean = true, letra: Float = 1f, contenido: @Composable () -> Unit) {
        regla.setContent {
            val d = LocalDensity.current
            CompositionLocalProvider(LocalDensity provides Density(d.density, letra)) { TemaIceGloo(oscuro, contenido = contenido) }
        }
        regla.mainClock.advanceTimeBy(2000)
        regla.onRoot().captureRoboImage("build/pantallas/$nombre.png")
    }
    @Composable private fun marco(ruta: Ruta, parte: Int = 0) = Armazon(ruta, cuenta, true, {}, {}, {}, {}) {
        when (it) { Ruta.INICIO -> Inicio(cuenta, resumen, false, null, {}, {}, {}); Ruta.PLANES -> Planes(resumen.creditos); Ruta.MAS -> Mas(cuenta.copy(admin = true), resumen.creditos, EXTENSIONES.take(1), {}, {}); Ruta.AJUSTES -> Ajustes(cuenta, Apariencia.OSCURO, nada); 
            Ruta.STUDIO -> Studio(s.taller, s.extensiones, true, true, {}, {}); Ruta.STORE -> Store(s.tienda, s.extensiones, false, {}) {}; Ruta.EXTENSIONES -> ExtensionesPantalla(s.extensiones, false, true, {}, {}) {}; Ruta.BIBLIOTECA -> BibliotecaPantalla(s.biblioteca, {}, {}, {}, parte); Ruta.GRUPOS -> GruposPantalla(s.grupos, {}, parte)
            Ruta.CHAT -> ChatIA(s.equipo, s.termux, {}, parte); Ruta.COLABORAR -> ColaborarPantalla(s.colaborar, {}) {}; Ruta.CONECTORES -> ConectoresPantalla(s.conectores); Ruta.TERMUX -> TermuxPantalla(s.termux); Ruta.NOVEDADES -> NovedadesPantalla(); Ruta.ADMIN -> AdminPantalla(s.admin, {}) }
    }

    @Test fun portada() = foto("1-portada") { Acceso(acceso, null, true) }
    @Test fun entrar() = foto("2-entrar") { Acceso(acceso, null, true, Modo.ENTRAR) }
    @Test fun codigo() = foto("3-codigo") { PideCodigo({ bien() }, {}) }
    @Test fun inicio() = foto("4-inicio") { marco(Ruta.INICIO) }
    @Test fun versionNueva() = foto("4-inicio-version") { Armazon(Ruta.INICIO, cuenta, true, {}, {}, {}, {}) { Inicio(cuenta, resumen, false, null, {}, {}, {}, "3.0.0 beta 9") } }
    @Test fun sinConexion() = foto("4-sin-conexion") { Armazon(Ruta.INICIO, cuenta, false, {}, {}, {}, {}, true) { Inicio(cuenta, resumen, false, null, {}, {}, {}) } }
    @Test fun sinConexionGrupos() = foto("4-sin-conexion-grupos") { Armazon(Ruta.GRUPOS, cuenta, false, {}, {}, {}, {}, true) { error("No se abre sin conexión") } }
    @Test fun avisoDeVersion() {
        val app = androidx.test.core.app.ApplicationProvider.getApplicationContext<android.app.Application>(); val sombra = org.robolectric.Shadows.shadowOf(app.getSystemService(android.app.NotificationManager::class.java))
        AvisoDeVersion.avisar(app, "3.0.0 beta 9", "3.0.0 beta 8"); org.junit.Assert.assertEquals("sin permiso no avisa", 0, sombra.size())
        org.robolectric.Shadows.shadowOf(app).grantPermissions(android.Manifest.permission.POST_NOTIFICATIONS)
        AvisoDeVersion.avisar(app, "3.0.0 beta 8", "3.0.0 beta 8"); org.junit.Assert.assertEquals(0, sombra.size())
        AvisoDeVersion.avisar(app, "3.0.0 beta 9", "3.0.0 beta 8"); org.junit.Assert.assertEquals(1, sombra.size()); AvisoDeVersion.yaVista(app, "3.0.0 beta 9"); org.junit.Assert.assertEquals(0, sombra.size())
        AvisoDeVersion.avisar(app, "3.0.0 beta 9", "3.0.0 beta 8"); org.junit.Assert.assertEquals("una sola vez", 0, sombra.size())
        AvisoDeVersion.programar(app); org.junit.Assert.assertEquals(1, app.getSystemService(android.app.job.JobScheduler::class.java).allPendingJobs.size)
    }
    @Test fun inicioClaro() = foto("4-inicio-claro", oscuro = false) { marco(Ruta.INICIO) }
    @Test fun inicioLetraGrande() = foto("4-inicio-grande", letra = 1.5f) { marco(Ruta.INICIO) }
    @Test fun menuCuenta() = foto("5-cuenta") { androidx.compose.foundation.layout.Column(androidx.compose.ui.Modifier.fondoIceGloo(LocalColores.current).padding(16.dp), androidx.compose.foundation.layout.Arrangement.spacedBy(14.dp)) { MenuCuenta(cuenta, resumen, nada) {} } }
    @Test fun sinCreditos() = foto("6-sin-creditos") { androidx.compose.foundation.layout.Column(androidx.compose.ui.Modifier.padding(16.dp)) { MisCreditos(CREDITOS.copy(pro = false, limit = 1000, left = 0.0)) } }
    @Test fun mas() = foto("5-mas") { marco(Ruta.MAS) }
    @Test @Config(qualifiers = "w360dp-h1750dp-xhdpi") fun planes() = foto("6-planes") { marco(Ruta.PLANES) }
    @Test @Config(qualifiers = "w360dp-h2650dp-xhdpi") fun ajustes() = foto("7-ajustes") { marco(Ruta.AJUSTES) }
    @Test fun studio() = foto("20-studio") { marco(Ruta.STUDIO) }
    @Test fun studioClaro() = foto("20-studio-claro", oscuro = false) { marco(Ruta.STUDIO) }
    @Test fun archivos() = foto("21-archivos") { s.taller.cargar(); TemaIceGloo(true) { Tarjeta { ListaArchivos(s.taller, {}, {}, {}) } } }
    @Test fun store() = foto("22-store") { marco(Ruta.STORE) }
    @Test fun `un enlace compartido abre su ficha y avisa si se retiró`() {
        var pedida by mutableStateOf<String?>(PUBLICACIONES[0].id)
        regla.setContent { TemaIceGloo(true) { Store(s.tienda, s.extensiones, false, {}, pedida, { pedida = null }) {} } }
        regla.waitForIdle(); assertNull(pedida); regla.onNodeWithText("Compartir", substring = true).assertExists()
        pedida = "00000000-0000-0000-0000-000000000000"
        regla.waitForIdle(); assertNull(pedida); assertEquals("Esa publicación ya no está en la Store.", s.tienda.aviso?.texto)
    }
    @Test fun storeClaro() = foto("22-store-claro", oscuro = false) { marco(Ruta.STORE) }
    @Test fun storeGrande() = foto("22-store-grande", letra = 1.5f) { marco(Ruta.STORE) }
    @Test fun detalle() = foto("23-detalle") { Tarjeta { androidx.compose.foundation.layout.Column(verticalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(14.dp)) { DetalleStore(PUBLICACIONES[0], null, true, false, null, {}, {}, {}, {}) } } }
    @Test fun crearApp() = foto("25-crear-app") { LaunchedEffect(Unit) { s.taller.verCompilaciones() }; Tarjeta { androidx.compose.foundation.layout.Column(verticalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(14.dp)) { CrearApp(s.taller) {} } } }
    @Test fun formulario() = foto("24-publicar") { Tarjeta { androidx.compose.foundation.layout.Column(verticalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(14.dp)) { FormularioStore(null, "Laberinto", false, false, null) { _, _ -> } } } }
    @Test @Config(qualifiers = "w360dp-h1000dp-xhdpi") fun analiticas() = foto("25-analiticas") { marco(Ruta.BIBLIOTECA) }
    @Test fun historial() = foto("26-historial") { marco(Ruta.BIBLIOTECA, 1) }
    @Test fun piezas() = foto("27-piezas") { marco(Ruta.BIBLIOTECA, 2) }
    @Test fun grupos() = foto("28-grupos") { marco(Ruta.GRUPOS) }
    @Test fun chatGrupo() { s.grupos.cargar(); s.grupos.entrar(GRUPOS[0]); foto("29-grupo-chat") { marco(Ruta.GRUPOS) } }
    @Test fun miembrosGrupo() { s.grupos.cargar(); s.grupos.entrar(GRUPOS[0]); foto("30-grupo-miembros") { marco(Ruta.GRUPOS, 2) } }
    @Test fun chat() = foto("31-chat") { marco(Ruta.CHAT) }
    @Test fun tareas() = foto("32-tareas") { marco(Ruta.CHAT, 1) }
    @Test fun equipo() = foto("33-equipo") { marco(Ruta.CHAT, 3) }
    @Test fun colaborar() = foto("34-colaborar") { marco(Ruta.COLABORAR) }
    @Test @Config(qualifiers = "w360dp-h1700dp-xhdpi") fun conectores() = foto("35-conectores") { marco(Ruta.CONECTORES) }
    @Test @Config(qualifiers = "w360dp-h1200dp-xhdpi") fun termux() = foto("36-termux") { marco(Ruta.TERMUX) }
    @Test @Config(qualifiers = "w360dp-h900dp-xhdpi") fun extensiones() = foto("39-extensiones") { marco(Ruta.EXTENSIONES) }
    @Test fun fichaExtension() { s.extensiones.cargar(); foto("40-ficha-extension") { Tarjeta { androidx.compose.foundation.layout.Column(verticalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(14.dp)) { DetalleExtension(s.extensiones, EXTENSIONES[2], false, {}) {} } } } }
    @Test @Config(qualifiers = "w360dp-h1000dp-xhdpi") fun revisarExtensiones() { s.admin.ver(com.icegloo.app.secciones.PestanaAdmin.EXTENSIONES); foto("42-revisar-extensiones") { marco(Ruta.ADMIN) } }
    @Test fun permiso() = foto("43-permiso") { Armazon(Ruta.INICIO, cuenta, false, {}, {}, {}, {}) {}; Preguntar(Pregunta("¿Registrarte en «Notas»?", "Recibe tu nombre, tu usuario, tu foto y un identificador que solo vale para ella. No recibe tu correo ni tu contraseña.", "Registrarme", false) {}) {} }
    @Test fun aspecto() { s.extensiones.cargar(); val a = leerAspecto(EXTENSIONES[1].theme); regla.setContent { TemaIceGloo(true, a) { marco(Ruta.INICIO) } }; regla.mainClock.advanceTimeBy(2000); regla.onRoot().captureRoboImage("build/pantallas/41-aspecto.png") }
    @Test fun aspectoClaro() { val a = leerAspecto(EXTENSIONES[1].theme); regla.setContent { TemaIceGloo(false, a) { marco(Ruta.INICIO) } }; regla.mainClock.advanceTimeBy(2000); regla.onRoot().captureRoboImage("build/pantallas/41-aspecto-claro.png") }
    @Test fun novedades() = foto("37-novedades") { marco(Ruta.NOVEDADES) }
    @Test @Config(qualifiers = "w360dp-h1000dp-xhdpi") fun admin() = foto("38-admin") { marco(Ruta.ADMIN) }

    @Test fun `escribir en el editor cambia el archivo abierto`() {
        foto("20-studio-editado") { marco(Ruta.STUDIO) }
        regla.onNodeWithContentDescription("Código de index.html").performTextReplacement("<p>hola</p>")
        assertEquals("<p>hola</p>", s.taller.contenido.archivos["index.html"])
        regla.onNodeWithContentDescription("Escribir <").performClick()
        assertEquals(12, s.taller.texto.length)
    }
    @Test fun `rechazar un comando no lo aprueba`() {
        val f = FuenteFalsa(); val t = Termux(f, CoroutineScope(Dispatchers.Unconfined))
        regla.setContent { TemaIceGloo(true) { TermuxPantalla(t) } }
        regla.onNodeWithText("Rechazar").performClick()
        regla.waitForIdle()
        assertEquals(listOf("decidir 1 false"), f.hechos)
    }

    @Test fun `permitir todo desde Chat IA`() {
        val f = FuenteFalsa(); val vida = CoroutineScope(Dispatchers.Unconfined); val t = Termux(f, vida)
        regla.setContent { TemaIceGloo(true) { ChatIA(EquipoIA(f, vida), t, {}) } }
        regla.onNodeWithText("Permitir todo").performClick(); regla.waitForIdle()
        t.quitarPermiso(t.permisos.single())
        assertEquals(listOf("permitir 1", "quitar permiso c2"), f.hechos)
    }
    @Test fun icono() {
        regla.setContent { Row { listOf(Color.White, Color(0xFF0B0D10)).forEach { fondo -> Box(Modifier.size(108.dp).clip(CircleShape).background(fondo)) { Image(painterResource(R.drawable.ic_launcher_foreground), null, Modifier.fillMaxSize().scale(1.5f)) } } } }
        regla.onRoot().captureRoboImage("build/pantallas/icono.png")
    }

    @Test fun `el pago mensual cambia los precios`() {
        foto("6-planes-mensual") { marco(Ruta.PLANES) }
        regla.onNodeWithText("Mensual").performScrollTo().performClick()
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

private val CREDITOS = com.icegloo.app.datos.Creditos(true, 3000, 2611.5, "2027-02-01", mapOf("apk" to 60.0, "windows" to 40.0, "ia" to .1, "store" to 5.0, "store_mb" to 2.0), listOf(com.icegloo.app.datos.UsoCreditos("apk", 3, 180.0), com.icegloo.app.datos.UsoCreditos("store", 2, 112.0), com.icegloo.app.datos.UsoCreditos("ia", 965, 96.5)))
