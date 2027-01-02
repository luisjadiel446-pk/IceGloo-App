package com.icegloo.app

import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.Crossfade
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.Agregado
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.ui.*
import com.icegloo.app.ui.pantallas.*

class MainActivity : ComponentActivity() {
    private val modelo by viewModels<Modelo>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (savedInstanceState == null) recibir(intent)
        AvisoDeVersion.programar(this)
        setContent {
            val oscuro = when (modelo.apariencia) { Apariencia.OSCURO -> true; Apariencia.CLARO -> false; Apariencia.SISTEMA -> isSystemInDarkTheme() }
            LaunchedEffect(oscuro) {
                val barras = if (oscuro) SystemBarStyle.dark(Color.Transparent.toArgb()) else SystemBarStyle.light(Color.Transparent.toArgb(), Color.Black.copy(alpha = .3f).toArgb())
                enableEdgeToEdge(barras, barras)
            }
            TemaIceGloo(oscuro, modelo.secciones?.extensiones?.aspecto?.takeIf { modelo.fase == Fase.DENTRO }) {
                Crossfade(modelo.fase, label = "fase") { fase ->
                    when (fase) {
                        Fase.CARGANDO -> Cargando()
                        Fase.FUERA -> Acceso(remember { AccionesAcceso(modelo::entrar, modelo::entrarConGoogle, modelo::registrar, modelo::recuperar) }, modelo.avisoAcceso, modelo.recordar)
                        Fase.CODIGO -> PideCodigo(modelo::comprobarCodigo, modelo::salir)
                        Fase.SIN_RED -> SinRed(modelo::reintentar, modelo::salir)
                        Fase.DENTRO -> Dentro(modelo)
                    }
                }
            }
        }
    }

    override fun onStop() { super.onStop(); modelo.guardarStudio() }

    override fun onNewIntent(intent: Intent) { super.onNewIntent(intent); recibir(intent) }

    private fun recibir(intent: Intent?) {
        // Al reabrir desde «recientes», Android repite el último enlace, que ya se usó.
        if (intent?.data?.scheme == "icegloo" && intent.flags and Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY == 0) modelo.recibir(intent.dataString)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun Dentro(modelo: Modelo) {
    val c = LocalColores.current
    var camino by rememberSaveable { mutableStateOf(listOf(Ruta.INICIO)) }
    var buscando by remember { mutableStateOf(false) }
    var avisos by remember { mutableStateOf(false) }
    var menu by remember { mutableStateOf(false) }
    var pagina by remember { mutableStateOf<EnVisor?>(null) }
    val ruta = camino.last()
    val ir = { destino: Ruta ->
        buscando = false; avisos = false
        // Las pestañas de abajo no se acumulan: «atrás» vuelve a Inicio.
        camino = when { destino == ruta -> camino; destino == Ruta.INICIO -> listOf(destino); destino in PRINCIPALES -> listOf(Ruta.INICIO, destino); else -> (camino - destino) + destino }
    }
    val permiso = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) {}
    // Se pide una sola vez, ya dentro de la cuenta. Si se dice que no, el aviso sale solo dentro de la app.
    LaunchedEffect(Unit) { if (!AvisoDeVersion.puede(modelo.getApplication()) && modelo.pedirAvisos()) permiso.launch(android.Manifest.permission.POST_NOTIFICATIONS) }
    val abrirProyecto = { id: String -> ir(Ruta.STUDIO); modelo.secciones?.taller?.abrir(id); Unit }
    val admin = modelo.cuenta?.admin == true
    val crea = modelo.cuenta?.crea == true
    val contexto = LocalContext.current
    val abrirExtension = { e: Agregado -> buscando = false; ExtensionActivity.abrir(contexto, e) }
    modelo.secciones?.extensiones?.let { x -> LaunchedEffect(x.todas, x.puestas) { if (x.lista) Accesos.alDia(contexto, x) } }
    BackHandler(camino.size > 1) { camino = camino.dropLast(1) }
    LaunchedEffect(modelo.ficha) { if (modelo.ficha != null) { pagina = null; ir(Ruta.STORE) } }
    LaunchedEffect(ruta) { if (ruta == Ruta.AJUSTES) modelo.cargarSeguridad(); if (ruta == Ruta.PLANES || ruta == Ruta.MAS) modelo.ponerCreditos() }
    Armazon(ruta, modelo.cuenta, modelo.versionNueva != null || modelo.resumen?.let { it.comandos.isNotEmpty() || it.invitaciones > 0 } == true, { camino = camino.dropLast(1) }, { buscando = true }, { avisos = true }, ir, modelo.sinRed, modelo.reconectando, modelo::probarRed, { modelo.ponerCreditos(); menu = true }) {
        val s = modelo.secciones
        when (it) {
            Ruta.INICIO -> Inicio(modelo.cuenta, modelo.resumen, modelo.cargando, modelo.fallo, modelo::cargar, abrirProyecto, ir, modelo.versionNueva.takeIf { modelo.avisaVersion }, modelo::dejarVersion) { modelo.secciones?.extensiones?.let { x -> paneles(x) } }
            Ruta.MAS -> Mas(modelo.cuenta, modelo.resumen?.creditos, modelo.secciones?.extensiones?.conSeccion.orEmpty(), abrirExtension, ir)
            Ruta.PLANES -> Planes(modelo.resumen?.creditos)
            Ruta.AJUSTES -> Ajustes(modelo.cuenta, modelo.apariencia, modelo)
            Ruta.NOVEDADES -> NovedadesPantalla()
            else -> if (s != null) when (it) {
                Ruta.STUDIO -> Studio(s.taller, s.extensiones, admin, crea, { pagina = it }) { ir(Ruta.COLABORAR) }
                Ruta.STORE -> Store(s.tienda, s.extensiones, admin, { pagina = it }, modelo.ficha, { modelo.ficha = null }, abrirExtension)
                Ruta.EXTENSIONES -> ExtensionesPantalla(s.extensiones, admin, crea, abrirProyecto, abrirExtension) { ir(Ruta.STORE) }
                Ruta.BIBLIOTECA -> BibliotecaPantalla(s.biblioteca, { pagina = it }, abrirProyecto, { ir(Ruta.STORE) })
                Ruta.GRUPOS -> GruposPantalla(s.grupos, abrirProyecto)
                Ruta.CHAT -> ChatIA(s.equipo, s.termux, { ir(Ruta.CONECTORES) })
                Ruta.COLABORAR -> ColaborarPantalla(s.colaborar, abrirProyecto) { ir(Ruta.STUDIO) }
                Ruta.CONECTORES -> ConectoresPantalla(s.conectores)
                Ruta.TERMUX -> TermuxPantalla(s.termux)
                Ruta.ADMIN -> AdminPantalla(s.admin) { pagina = it }
                else -> {}
            }
        }
    }
    if (buscando) ModalBottomSheet({ buscando = false }, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true), containerColor = c.panel) { Buscador(modelo.resumen?.proyectos.orEmpty(), admin, modelo.secciones?.extensiones?.conSeccion.orEmpty(), abrirExtension, abrirProyecto, ir) }
    if (menu) Hoja({ menu = false }) { MenuCuenta(modelo.cuenta, modelo.resumen, modelo) { menu = false; ir(it) } }
    if (avisos) ModalBottomSheet({ avisos = false }, containerColor = c.panel) { Avisos(modelo.resumen, modelo.versionNueva, ir) }
    pagina?.let { Visor(it) { pagina = null } }
}

/** Cabecera, contenido y barra inferior. */
@Composable
fun Armazon(ruta: Ruta, cuenta: Cuenta?, hayAvisos: Boolean, volver: () -> Unit, buscar: () -> Unit, avisos: () -> Unit, ir: (Ruta) -> Unit, sinRed: Boolean = false, reconectando: Boolean = false, reconectar: () -> Unit = {}, cara: () -> Unit = { ir(Ruta.AJUSTES) }, contenido: @Composable (Ruta) -> Unit) {
    val c = LocalColores.current
    val principal = ruta in PRINCIPALES
    Column(Modifier.fillMaxSize().fondoIceGloo(c)) {
        Column(Modifier.background(c.fondo.copy(alpha = .7f)).statusBarsPadding()) {
            Row(Modifier.fillMaxWidth().height(60.dp).padding(start = if (principal) 16.dp else 4.dp, end = 12.dp), verticalAlignment = Alignment.CenterVertically) {
                if (principal) { Marca(); Spacer(Modifier.width(10.dp)) } else BotonIcono(Iconos.Atras, "Volver", alPulsar = volver)
                Column(Modifier.weight(1f)) {
                    Text(if (principal) "IceGloo" else ruta.nombre, color = c.texto, style = Letra.seccion, maxLines = 1)
                    if (principal) Text("v" + BuildConfig.VERSION_NAME, color = c.suave, style = Letra.etiqueta, maxLines = 1)
                }
                BotonIcono(Iconos.Buscar, "Buscar", alPulsar = buscar)
                BotonIcono(Iconos.Aviso, if (hayAvisos) "Avisos, hay pendientes" else "Avisos", aviso = hayAvisos, alPulsar = avisos)
                Box(Modifier.size(48.dp).clip(CircleShape).clickable(role = Role.Button, onClick = cara).semantics { contentDescription = "Tu cuenta" }, Alignment.Center) { Avatar(cuenta?.nombre.orEmpty(), cuenta?.foto, 34.dp) }
            }
            Raya()
            AnimatedVisibility(sinRed) { SinConexion(reconectando, reconectar) }
        }
        AnimatedContent(ruta, Modifier.weight(1f).fillMaxWidth(), { (fadeIn() + slideInVertically { it / 24 }) togetherWith fadeOut() }, label = "pantalla") { actual ->
            Box(Modifier.fillMaxSize().imePadding(), Alignment.TopCenter) { Box(Modifier.widthIn(max = 720.dp)) { if (sinRed && actual in CON_RED) NecesitaRed(actual) else contenido(actual) } }
        }
        BarraFoco(PRINCIPALES.map { Pestana(it.nombre, it.icono) }, PRINCIPALES.indexOf(ruta).let { if (it < 0) PRINCIPALES.lastIndex else it }) { ir(PRINCIPALES[it]) }
    }
}
