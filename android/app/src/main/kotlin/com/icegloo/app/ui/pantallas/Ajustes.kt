package com.icegloo.app.ui.pantallas

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter
import com.icegloo.app.AccionesCuenta
import com.icegloo.app.Apariencia
import com.icegloo.app.BuildConfig
import com.icegloo.app.Cuenta
import com.icegloo.app.datos.AltaDosPasos
import com.icegloo.app.datos.momento
import com.icegloo.app.logica.*
import com.icegloo.app.ui.*
import kotlinx.coroutines.launch

@Composable
fun Ajustes(cuenta: Cuenta?, apariencia: Apariencia, acciones: AccionesCuenta) {
    val c = LocalColores.current
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), Arrangement.spacedBy(16.dp)) {
        Titular("Cuenta y seguridad", "Tus datos, tu acceso y el aspecto de la app.")
        if (cuenta == null) Text("Cargando tu cuenta…", color = c.suave, style = Letra.cuerpo)
        else {
            Perfil(cuenta, acciones)
            if (!cuenta.admin) { Correo(cuenta, acciones); Clave(cuenta, acciones) }
            Accesos(cuenta, acciones)
            Espacio(cuenta)
        }
        Bloque("Apariencia", Iconos.Luna) { Selector(listOf("Oscuro", "Claro", "Sistema"), listOf(Apariencia.OSCURO, Apariencia.CLARO, Apariencia.SISTEMA).indexOf(apariencia)) { acciones.ponerApariencia(listOf(Apariencia.OSCURO, Apariencia.CLARO, Apariencia.SISTEMA)[it]) } }
        Bloque("Datos de las páginas", Iconos.Web) {
            val borrar = rememberTarea()
            Text("Partidas y ajustes que guardan en este móvil las páginas y juegos que abres.", color = c.suave, style = Letra.menor)
            AvisoLinea(borrar.aviso)
            Boton("Borrar esos datos", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Borrar, ocupado = borrar.ocupada) { borrar.lanzar { acciones.borrarPaginas() } }
        }
        var pregunta by remember { mutableStateOf<Pregunta?>(null) }; var saliendo by remember { mutableStateOf(false) }; val ambito = rememberCoroutineScope()
        Boton("Cerrar sesión", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Salir, ocupado = saliendo) {
            saliendo = true
            ambito.launch { try { if (acciones.quedaSinSubir()) pregunta = Pregunta("¿Salir sin subir los cambios?", "Hay cambios que solo están en este móvil. Si sales ahora, se pierden.", "Salir", si = acciones::salir) else acciones.salir() } finally { saliendo = false } }
        }
        Preguntar(pregunta) { pregunta = null }
        Text("IceGloo ${BuildConfig.VERSION_NAME}", Modifier.align(Alignment.CenterHorizontally).padding(bottom = 8.dp), c.suave, style = Letra.menor)
    }
}

@Composable
private fun Bloque(titulo: String, icono: ImageVector, contenido: @Composable ColumnScope.() -> Unit) = Tarjeta(Modifier.fillMaxWidth()) {
    Seccion(titulo, icono, Modifier.padding(bottom = 14.dp))
    Column(Modifier.fillMaxWidth(), Arrangement.spacedBy(14.dp), content = contenido)
}

@Composable
private fun Perfil(cuenta: Cuenta, acciones: AccionesCuenta) {
    val c = LocalColores.current
    val p = cuenta.perfil
    var nombre by rememberSaveable(p.nombre) { mutableStateOf(p.nombre) }
    var usuario by rememberSaveable(p.username) { mutableStateOf(p.username) }
    var bio by rememberSaveable(p.bio) { mutableStateOf(p.bio) }
    val foto = rememberTarea(); val guardar = rememberTarea()
    val elegir = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { if (it != null) foto.lanzar { acciones.cambiarFoto(it) } }
    Bloque("Perfil", Iconos.Persona) {
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(16.dp), Alignment.CenterVertically) {
            Avatar(cuenta.nombre, cuenta.foto, 84.dp)
            Column(Modifier.weight(1f), Arrangement.spacedBy(8.dp)) {
                Boton("Cambiar foto", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Subir, ocupado = foto.ocupada) { elegir.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)) }
                if (cuenta.foto != null) Boton("Quitar foto", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Borrar, activo = !foto.ocupada) { foto.lanzar { acciones.cambiarFoto(null) } }
            }
        }
        AvisoLinea(foto.aviso)
        Campo(nombre, { nombre = it.take(60) }, "Nombre completo", pista = "Cómo quieres que te vean")
        Campo(usuario, { usuario = it.lowercase().trim().take(20) }, "Nombre de usuario")
        Campo(bio, { bio = it.take(200) }, "Biografía corta", pista = "A qué te dedicas, qué creas…", lineas = 2)
        Text("Lo ven las personas de tus grupos.", color = c.suave, style = Letra.menor)
        AvisoLinea(guardar.aviso)
        Boton("Guardar cambios", Modifier.fillMaxWidth(), activo = nombre != p.nombre || usuario != p.username || bio != p.bio, ocupado = guardar.ocupada) { guardar.lanzar { acciones.guardarPerfil(usuario, nombre, bio) } }
    }
}

@Composable
private fun Correo(cuenta: Cuenta, acciones: AccionesCuenta) {
    val c = LocalColores.current
    var nuevo by rememberSaveable { mutableStateOf("") }
    var clave by remember { mutableStateOf("") }
    val tarea = rememberTarea()
    Bloque("Correo electrónico", Iconos.Correo) {
        Column { Text("Correo actual", color = c.suave, style = Letra.menor); Text(cuenta.correo, color = c.texto, style = Letra.fuerte) }
        if (cuenta.correoPendiente != null) AvisoLinea(Aviso("Falta confirmar el cambio a ${cuenta.correoPendiente}."))
        Campo(nuevo, { nuevo = it }, "Correo nuevo", pista = "nuevo@correo.com", teclado = KeyboardType.Email, accion = if (cuenta.tieneClave) ImeAction.Next else ImeAction.Done)
        if (cuenta.tieneClave) Campo(clave, { clave = it }, "Tu contraseña", clave = true, accion = ImeAction.Done)
        AvisoLinea(tarea.aviso ?: Aviso("Te enviaremos un enlace al correo nuevo y otro al actual."))
        Boton("Cambiar correo", Modifier.fillMaxWidth(), Tono.BORDE, activo = nuevo.isNotBlank() && (!cuenta.tieneClave || clave.isNotEmpty()), ocupado = tarea.ocupada) { tarea.lanzar({ nuevo = ""; clave = "" }) { acciones.cambiarCorreo(nuevo, clave) } }
    }
}

@Composable
private fun Clave(cuenta: Cuenta, acciones: AccionesCuenta) {
    var actual by remember { mutableStateOf("") }
    var nueva by remember { mutableStateOf("") }
    var repetida by remember { mutableStateOf("") }
    val tarea = rememberTarea()
    Bloque(if (cuenta.tieneClave) "Contraseña" else "Crear una contraseña", Iconos.Candado) {
        if (cuenta.tieneClave) Campo(actual, { actual = it }, "Contraseña actual", clave = true)
        Campo(nueva, { nueva = it }, "Contraseña nueva", pista = "12 caracteres o más", clave = true)
        Fuerza(nueva)
        Campo(repetida, { repetida = it }, "Repite la contraseña nueva", clave = true, accion = ImeAction.Done)
        AvisoLinea(tarea.aviso)
        Boton("Actualizar contraseña", Modifier.fillMaxWidth(), activo = nueva.isNotEmpty() && repetida.isNotEmpty() && (!cuenta.tieneClave || actual.isNotEmpty()), ocupado = tarea.ocupada) { tarea.lanzar({ actual = ""; nueva = ""; repetida = "" }) { acciones.cambiarClave(actual, nueva, repetida) } }
    }
}

@Composable
private fun Accesos(cuenta: Cuenta, acciones: AccionesCuenta) {
    val c = LocalColores.current
    val cerrar = rememberTarea()
    Bloque("Autenticación y accesos", Iconos.Escudo) {
        Column(Modifier.fillMaxWidth().clip(RedondoMenor).background(c.relleno.copy(alpha = .10f)).padding(14.dp)) {
            Text("Entras con", color = c.suave, style = Letra.menor)
            Text(listOfNotNull("Google".takeIf { cuenta.google }, "correo y contraseña".takeIf { cuenta.tieneClave }).joinToString(" y ").replaceFirstChar(Char::uppercase), color = c.texto, style = Letra.fuerte)
        }
        DosPasos(cuenta.dosPasos, acciones)
        Raya()
        Text("Sesiones activas", color = c.texto, style = Letra.fuerte)
        when (val sesiones = cuenta.sesiones) {
            null -> Text("Buscando tus sesiones…", color = c.suave, style = Letra.menor)
            else -> {
                sesiones.forEach { s ->
                    val d = dispositivo(s.device)
                    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
                        Icon(if (d.movil) Iconos.Movil else Iconos.Portatil, null, Modifier.size(20.dp), c.suave)
                        Column(Modifier.weight(1f)) { Text(d.nombre, color = c.texto, style = Letra.menor); Text(hace(momento(s.vista)), color = c.suave, style = Letra.etiqueta) }
                        if (s.actual) Chapa("Este móvil", c.verde)
                    }
                }
                AvisoLinea(cerrar.aviso)
                if (sesiones.size > 1) Boton("Cerrar las demás sesiones", Modifier.fillMaxWidth(), Tono.PELIGRO, ocupado = cerrar.ocupada) { cerrar.lanzar { acciones.cerrarOtras() } }
            }
        }
    }
}

@Composable
private fun ColumnScope.DosPasos(activo: Boolean?, acciones: AccionesCuenta) {
    val c = LocalColores.current
    var alta by remember { mutableStateOf<AltaDosPasos?>(null) }
    var quitando by remember { mutableStateOf(false) }
    var codigo by remember { mutableStateOf("") }
    val tarea = rememberTarea()
    val abrir = LocalUriHandler.current
    Interruptor(activo == true, "Verificación en dos pasos", when (activo) { null -> "Comprobando…"; true -> "Activa con una app de autenticación"; false -> "Pide un código además de tu acceso" }, habilitado = activo != null && !tarea.ocupada) { quiere ->
        codigo = ""; tarea.aviso = null
        if (!quiere) quitando = !quitando
        else if (alta != null) alta = null
        else tarea.lanzar { acciones.empezarDosPasos().fold({ alta = it; Aviso("Escanea el código o copia la clave en tu app de autenticación.") }, { Aviso(it.message.orEmpty(), true) }) }
    }
    if (activo == true) Text("Se pide al entrar en la app y en la página donde das permiso a una IA.", color = c.suave, style = Letra.menor)
    AvisoLinea(tarea.aviso)
    val enAlta = alta
    if (enAlta != null && activo != true) {
        Qr(enAlta.enlace, Modifier.align(Alignment.CenterHorizontally).size(180.dp))
        SelectionContainer(Modifier.fillMaxWidth()) { Text(enAlta.secreto.chunked(4).joinToString(" "), color = c.texto, style = Letra.menor.copy(fontFamily = FontFamily.Monospace)) }
        Boton("Abrir en mi app de códigos", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Movil) { runCatching { abrir.openUri(enAlta.enlace) }.onFailure { tarea.aviso = Aviso("No encontramos una app de códigos en este móvil. Copia la clave a mano.", true) } }
    }
    if (enAlta != null && activo != true || quitando && activo == true) {
        Campo(codigo, { v -> codigo = v.filter(Char::isDigit).take(6) }, "Código de 6 cifras", pista = "000000", teclado = KeyboardType.NumberPassword, accion = ImeAction.Done)
        Boton(if (activo == true) "Quitar la verificación" else "Activar", Modifier.fillMaxWidth(), if (activo == true) Tono.PELIGRO else Tono.PRINCIPAL, activo = codigo.length == 6, ocupado = tarea.ocupada) {
            tarea.lanzar({ alta = null; quitando = false; codigo = "" }) { if (activo == true) acciones.quitarDosPasos(codigo) else acciones.activarDosPasos(checkNotNull(enAlta), codigo) }
        }
    }
}

@Composable
private fun Qr(texto: String, modifier: Modifier) {
    val m = remember(texto) { QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, 0, 0) }
    Canvas(modifier.clip(RedondoMenor).background(Color.White).padding(8.dp).semantics { contentDescription = "Código QR para tu app de autenticación" }) {
        val lado = size.width / m.width
        for (y in 0 until m.height) for (x in 0 until m.width) if (m.get(x, y)) drawRect(Color.Black, Offset(x * lado, y * lado), Size(lado + .5f, lado + .5f))
    }
}

@Composable
private fun Espacio(cuenta: Cuenta) {
    val c = LocalColores.current
    val usado = cuenta.espacio
    Bloque("Espacio usado", Iconos.Disco) {
        Text(if (usado == null) "Calculando…" else "${tamano(usado)} de ${tamano(ESPACIO_GRATIS)}", color = c.texto, style = Letra.fuerte)
        Barra((usado ?: 0).toFloat() / ESPACIO_GRATIS)
        Text("Tus proyectos, publicaciones y foto. El límite es el del plan Creador y todavía no bloquea nada.", color = c.suave, style = Letra.menor)
    }
}
