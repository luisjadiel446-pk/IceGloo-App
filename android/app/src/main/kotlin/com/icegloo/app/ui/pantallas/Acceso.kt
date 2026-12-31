package com.icegloo.app.ui.pantallas

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import com.icegloo.app.BuildConfig
import com.icegloo.app.R
import com.icegloo.app.logica.fuerzaClave
import com.icegloo.app.logica.nombreFuerza
import com.icegloo.app.ui.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

/** Una acción en marcha con su aviso. */
class Tarea(private val ambito: CoroutineScope) {
    var ocupada by mutableStateOf(false); private set
    var aviso by mutableStateOf<Aviso?>(null)
    fun lanzar(alIrBien: () -> Unit = {}, hacer: suspend () -> Aviso) {
        if (ocupada) return
        ocupada = true; aviso = null
        ambito.launch { try { aviso = hacer(); if (aviso?.error == false) alIrBien() } finally { ocupada = false } }
    }
}
@Composable fun rememberTarea(): Tarea { val ambito = rememberCoroutineScope(); return remember { Tarea(ambito) } }

class AccionesAcceso(
    val entrar: suspend (String, String, Boolean) -> Aviso, val google: suspend (Boolean) -> Aviso,
    val registrar: suspend (String, String, String) -> Aviso, val recuperar: suspend (String) -> Aviso,
)
enum class Modo { PORTADA, ENTRAR, REGISTRO, RECUPERAR }

@Composable
fun Acceso(acciones: AccionesAcceso, avisoExterno: Aviso?, recordarInicial: Boolean, inicio: Modo = Modo.PORTADA) {
    val c = LocalColores.current
    var modo by rememberSaveable { mutableStateOf(inicio) }
    LaunchedEffect(avisoExterno) { if (avisoExterno != null && modo == Modo.PORTADA) modo = Modo.ENTRAR }
    BackHandler(modo != Modo.PORTADA) { modo = if (modo == Modo.RECUPERAR) Modo.ENTRAR else Modo.PORTADA }
    Box(Modifier.fillMaxSize().fondoIceGloo(c, Offset(.5f, .12f)).safeDrawingPadding().imePadding(), Alignment.TopCenter) {
        AnimatedContent(modo, transitionSpec = { fadeIn() togetherWith fadeOut() }, label = "acceso") { actual ->
            Column(Modifier.widthIn(max = 480.dp).fillMaxSize().verticalScroll(rememberScrollState()).padding(20.dp), Arrangement.Center, Alignment.CenterHorizontally) {
                if (actual == Modo.PORTADA) Portada({ modo = Modo.REGISTRO }, { modo = Modo.ENTRAR })
                else Formulario(actual, { modo = it }, acciones, avisoExterno, recordarInicial)
            }
        }
    }
}

@Composable
private fun Portada(alEmpezar: () -> Unit, alEntrar: () -> Unit) {
    val c = LocalColores.current
    Marca(92.dp)
    Spacer(Modifier.height(18.dp))
    Chapa("IceGloo ${BuildConfig.VERSION_NAME}")
    Spacer(Modifier.height(22.dp))
    Text(buildAnnotatedString {
        append("De la idea\nal proyecto.\n")
        withStyle(SpanStyle(brush = Brush.linearGradient(listOf(c.relleno, if (c.oscuro) androidx.compose.ui.graphics.Color(0xFF7DE7FF) else c.acento)))) { append("Todo en tu IceGloo.") }
    }, color = c.texto, style = Letra.portada, textAlign = TextAlign.Center)
    Spacer(Modifier.height(16.dp))
    Text("Crea páginas y juegos, trabaja con tu equipo y tus IA, y publícalos en la Store.", Modifier.widthIn(max = 340.dp), c.suave, style = Letra.cuerpo, textAlign = TextAlign.Center)
    Spacer(Modifier.height(34.dp))
    Boton("Comenzar gratis", Modifier.fillMaxWidth(), alPulsar = alEmpezar)
    Spacer(Modifier.height(14.dp))
    Boton("Ya tengo cuenta", Modifier.fillMaxWidth(), Tono.BORDE, alPulsar = alEntrar)
}

@Composable
private fun Formulario(modo: Modo, ir: (Modo) -> Unit, acciones: AccionesAcceso, avisoExterno: Aviso?, recordarInicial: Boolean) {
    val c = LocalColores.current
    var correo by rememberSaveable { mutableStateOf("") }
    var usuario by rememberSaveable { mutableStateOf("") }
    var clave by remember { mutableStateOf("") }
    var recordar by rememberSaveable { mutableStateOf(recordarInicial) }
    val tarea = rememberTarea()
    val google = rememberTarea()
    // Lo último que pasa es lo que se enseña.
    LaunchedEffect(avisoExterno) { if (avisoExterno != null) { tarea.aviso = null; google.aviso = null } }
    val enviar = {
        google.aviso = null
        tarea.lanzar {
            when (modo) {
                Modo.REGISTRO -> acciones.registrar(correo, usuario, clave)
                Modo.RECUPERAR -> acciones.recuperar(correo)
                else -> acciones.entrar(correo, clave, recordar)
            }
        }
    }
    Tarjeta(Modifier.fillMaxWidth(), relleno = 22.dp) {
        Column(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Alignment.CenterHorizontally) {
            Marca(58.dp)
            Titular(when (modo) { Modo.REGISTRO -> "Crea tu cuenta"; Modo.RECUPERAR -> "Recupera tu acceso"; else -> "Bienvenido a IceGloo" })
            Text(when (modo) { Modo.REGISTRO -> "Empieza gratis con tu correo"; Modo.RECUPERAR -> "Te enviaremos un enlace para cambiar la contraseña"; else -> "Inicia sesión para entrar en tu espacio" }, color = c.suave, style = Letra.menor, textAlign = TextAlign.Center)
        }
        Spacer(Modifier.height(20.dp))
        if (modo != Modo.RECUPERAR) {
            Boton("Continuar con Google", Modifier.fillMaxWidth(), Tono.BORDE, imagen = R.drawable.google, ocupado = google.ocupada) { tarea.aviso = null; google.lanzar { acciones.google(recordar) } }
            Row(Modifier.padding(vertical = 16.dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
                Box(Modifier.weight(1f)) { Raya() }; Text("o con tu correo", color = c.suave, style = Letra.menor); Box(Modifier.weight(1f)) { Raya() }
            }
        }
        Column(Modifier, Arrangement.spacedBy(14.dp)) {
            Campo(correo, { correo = it }, "Correo electrónico", pista = "nombre@correo.com", teclado = KeyboardType.Email, accion = if (modo == Modo.RECUPERAR) ImeAction.Done else ImeAction.Next, alTerminar = enviar)
            if (modo == Modo.REGISTRO) Campo(usuario, { usuario = it.lowercase().trim() }, "Nombre de usuario", pista = "ana_01")
            if (modo != Modo.RECUPERAR) Campo(clave, { clave = it }, "Contraseña", pista = if (modo == Modo.REGISTRO) "12 caracteres o más" else "", clave = true, accion = ImeAction.Done, alTerminar = enviar)
            if (modo == Modo.REGISTRO) Fuerza(clave)
        }
        if (modo == Modo.ENTRAR) FlowRow(Modifier.fillMaxWidth().padding(top = 6.dp, bottom = 10.dp), Arrangement.SpaceBetween, Arrangement.Center) {
            Row(Modifier.toggleable(recordar, role = Role.Checkbox) { recordar = it }.heightIn(min = 44.dp).padding(end = 8.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
                Checkbox(recordar, null, colors = CheckboxDefaults.colors(checkedColor = c.relleno, uncheckedColor = c.suave, checkmarkColor = c.sobreRelleno))
                Text("Mantener sesión", color = c.texto, style = Letra.menor)
            }
            Enlace("¿La olvidaste?") { ir(Modo.RECUPERAR) }
        } else Spacer(Modifier.height(16.dp))
        AvisoLinea(tarea.aviso ?: google.aviso ?: avisoExterno, Modifier.padding(bottom = 14.dp))
        Boton(when (modo) { Modo.REGISTRO -> "Crear cuenta"; Modo.RECUPERAR -> "Enviar enlace"; else -> "Entrar a mi espacio" }, Modifier.fillMaxWidth(), ocupado = tarea.ocupada, alPulsar = enviar)
        Row(Modifier.fillMaxWidth().padding(top = 10.dp), Arrangement.Center, Alignment.CenterVertically) {
            if (modo == Modo.ENTRAR) { Text("¿No tienes cuenta?", color = c.suave, style = Letra.menor); Enlace("Regístrate") { ir(Modo.REGISTRO) } }
            else Enlace(if (modo == Modo.REGISTRO) "Ya tengo cuenta" else "Volver a entrar") { ir(Modo.ENTRAR) }
        }
    }
}

@Composable
fun Fuerza(clave: String) {
    val c = LocalColores.current
    val nivel = fuerzaClave(clave)
    val color = when { nivel <= 1 -> c.peligro; nivel == 2 -> c.ambar; else -> c.verde }
    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(6.dp), Alignment.CenterVertically) {
        repeat(5) { i -> Barra(if (i < nivel) 1f else 0f, Modifier.weight(1f), color) }
        Text(nombreFuerza(nivel), Modifier.widthIn(min = 66.dp), color, style = Letra.etiqueta, textAlign = TextAlign.End)
    }
}

@Composable
fun PideCodigo(comprobar: suspend (String) -> Aviso, salir: () -> Unit) {
    val c = LocalColores.current
    var codigo by remember { mutableStateOf("") }
    val tarea = rememberTarea()
    val enviar = { if (codigo.length == 6) tarea.lanzar { comprobar(codigo) } }
    Centrada {
        Tarjeta(Modifier.fillMaxWidth(), luz = true, relleno = 22.dp) {
            Icon(Iconos.Escudo, null, Modifier.size(34.dp), c.acento)
            Spacer(Modifier.height(12.dp))
            Titular("Verificación en dos pasos", "Escribe el código de 6 cifras de tu app de autenticación.")
            Spacer(Modifier.height(18.dp))
            Campo(codigo, { v -> codigo = v.filter(Char::isDigit).take(6) }, "Código", pista = "000000", teclado = KeyboardType.NumberPassword, accion = ImeAction.Done, alTerminar = enviar, estilo = Letra.cifra)
            Spacer(Modifier.height(16.dp))
            AvisoLinea(tarea.aviso, Modifier.padding(bottom = 14.dp))
            Boton("Continuar", Modifier.fillMaxWidth(), activo = codigo.length == 6, ocupado = tarea.ocupada, alPulsar = enviar)
            Enlace("Entrar con otra cuenta", Modifier.align(Alignment.CenterHorizontally).padding(top = 8.dp), salir)
        }
    }
}

@Composable
fun SinRed(reintentar: () -> Unit, salir: () -> Unit) {
    val c = LocalColores.current
    Centrada {
        Icon(Iconos.SinRed, null, Modifier.size(40.dp), c.suave)
        Spacer(Modifier.height(14.dp))
        Text("Sin conexión", color = c.texto, style = Letra.titulo)
        Text("Tu sesión sigue guardada. Revisa internet y vuelve a intentarlo.", Modifier.padding(top = 6.dp, bottom = 22.dp), c.suave, style = Letra.cuerpo, textAlign = TextAlign.Center)
        Boton("Reintentar", Modifier.fillMaxWidth(), icono = Iconos.Recargar, alPulsar = reintentar)
        Enlace("Cerrar sesión", Modifier.padding(top = 8.dp), salir)
    }
}

@Composable
fun Cargando() = Centrada { Marca(72.dp); Spacer(Modifier.height(22.dp)); CircularProgressIndicator(Modifier.size(26.dp), LocalColores.current.acento, 2.5.dp) }

@Composable
private fun Centrada(contenido: @Composable ColumnScope.() -> Unit) = Box(Modifier.fillMaxSize().fondoIceGloo(LocalColores.current, Offset(.5f, .2f)).safeDrawingPadding().imePadding(), Alignment.Center) {
    Column(Modifier.widthIn(max = 480.dp).fillMaxWidth().verticalScroll(rememberScrollState()).padding(20.dp), horizontalAlignment = Alignment.CenterHorizontally, content = contenido)
}
