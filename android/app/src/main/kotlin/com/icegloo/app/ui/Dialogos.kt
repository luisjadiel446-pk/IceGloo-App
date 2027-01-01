package com.icegloo.app.ui

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.icegloo.app.secciones.Seccion
import kotlinx.coroutines.delay

/** Lista estándar de una sección: título, avisos, carga y contenido. */
@Composable
fun Pagina(s: Seccion, titulo: String, detalle: String?, recargar: Boolean = true, contenido: LazyListScope.() -> Unit) {
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item(key = "titulo") { Row(verticalAlignment = Alignment.CenterVertically) { Titular(titulo, detalle, Modifier.weight(1f)); if (recargar) BotonIcono(Iconos.Recargar, "Actualizar") { s.cargar() } } }
        if (s.aviso != null) item(key = "aviso") { AvisoLinea(s.aviso) }
        if (s.lista) contenido()
        else if (s.cargando) item { Text("Cargando…", color = LocalColores.current.suave, style = Letra.cuerpo) }
    }
}

/** Repite algo solo mientras la pantalla está a la vista. */
@Composable
fun CadaTanto(ms: Long, clave: Any? = null, alPrincipio: Boolean = true, hacer: suspend () -> Unit) {
    val vida = LocalLifecycleOwner.current.lifecycle
    val ahora by rememberUpdatedState(hacer)
    LaunchedEffect(vida, clave) { vida.repeatOnLifecycle(Lifecycle.State.STARTED) { if (alPrincipio) ahora(); while (true) { delay(ms); ahora() } } }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun Hoja(alCerrar: () -> Unit, contenido: @Composable ColumnScope.() -> Unit) = ModalBottomSheet(alCerrar, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true), containerColor = LocalColores.current.panel) {
    Column(Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).imePadding().padding(horizontal = 16.dp).padding(bottom = 28.dp), Arrangement.spacedBy(14.dp), content = contenido)
}

@Composable
private fun Ventana(alCerrar: () -> Unit, contenido: @Composable ColumnScope.() -> Unit) = Dialog(alCerrar) {
    val c = LocalColores.current
    Column(Modifier.fillMaxWidth().clip(Redondo).background(c.panel).border(1.dp, c.linea, Redondo).verticalScroll(rememberScrollState()).padding(20.dp), Arrangement.spacedBy(14.dp), content = contenido)
}

data class Pregunta(val titulo: String, val detalle: String, val boton: String, val peligro: Boolean = true, val no: () -> Unit = {}, val si: () -> Unit)
@Composable
fun Preguntar(p: Pregunta?, alCerrar: () -> Unit) {
    if (p == null) return
    val c = LocalColores.current
    val dejarlo = { alCerrar(); p.no() }
    Ventana(dejarlo) {
        Text(p.titulo, color = c.texto, style = Letra.seccion); Text(p.detalle, color = c.suave, style = Letra.cuerpo)
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp)) {
            Boton("Cancelar", Modifier.weight(1f), Tono.BORDE, alPulsar = dejarlo)
            Boton(p.boton, Modifier.weight(1f), if (p.peligro) Tono.PELIGRO else Tono.PRINCIPAL) { alCerrar(); p.si() }
        }
    }
}

/** Pide un texto. [aceptar] devuelve por qué no vale, o null si ya está. */
data class Peticion(val titulo: String, val etiqueta: String, val boton: String, val inicial: String = "", val detalle: String? = null, val pista: String = "", val lineas: Int = 1, val aceptar: (String) -> String?)
@Composable
fun Pedir(p: Peticion?, alCerrar: () -> Unit) {
    if (p == null) return
    val c = LocalColores.current
    var texto by rememberSaveable(p.titulo) { mutableStateOf(p.inicial) }
    var fallo by remember { mutableStateOf<String?>(null) }
    val listo = { if (texto.isBlank()) fallo = "Escribe algo." else { fallo = p.aceptar(texto.trim()); if (fallo == null) alCerrar() } }
    Ventana(alCerrar) {
        Text(p.titulo, color = c.texto, style = Letra.seccion)
        if (p.detalle != null) Text(p.detalle, color = c.suave, style = Letra.menor)
        Campo(texto, { texto = it }, p.etiqueta, pista = p.pista, accion = ImeAction.Done, alTerminar = listo, lineas = p.lineas)
        AvisoLinea(fallo?.let { Aviso(it, true) })
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp)) { Boton("Cancelar", Modifier.weight(1f), Tono.BORDE, alPulsar = alCerrar); Boton(p.boton, Modifier.weight(1f), alPulsar = listo) }
    }
}

data class Opcion(val texto: String, val icono: ImageVector? = null, val peligro: Boolean = false, val alPulsar: () -> Unit)
@Composable
fun MenuPuntos(descripcion: String, opciones: List<Opcion>, icono: ImageVector = Iconos.Puntos) {
    val c = LocalColores.current
    var abierto by remember { mutableStateOf(false) }
    if (opciones.isNotEmpty()) Box {
        BotonIcono(icono, descripcion) { abierto = true }
        DropdownMenu(abierto, { abierto = false }, containerColor = c.panelAlto) {
            opciones.forEach { o -> val color = if (o.peligro) c.peligro else c.texto
                DropdownMenuItem({ Text(o.texto, color = color, style = Letra.cuerpo) }, { abierto = false; o.alPulsar() }, leadingIcon = o.icono?.let { { Icon(it, null, Modifier.size(18.dp), color) } }) }
        }
    }
}

/** Un campo que se elige de una lista. */
@Composable
fun <T> Elegir(etiqueta: String, opciones: List<Pair<T, String>>, elegida: T?, modifier: Modifier = Modifier, vacio: String = "Elige…", alElegir: (T) -> Unit) {
    val c = LocalColores.current
    var abierto by remember { mutableStateOf(false) }
    Column(modifier, Arrangement.spacedBy(6.dp)) {
        Text(etiqueta, color = c.texto, style = Letra.menor)
        Box {
            Row(Modifier.fillMaxWidth().clip(RedondoMenor).background(c.campo).border(1.dp, c.linea, RedondoMenor).clickable(opciones.isNotEmpty(), role = Role.DropdownList) { abierto = true }.heightIn(min = 50.dp).padding(horizontal = 14.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
                val texto = opciones.firstOrNull { it.first == elegida }?.second
                Text(texto ?: vacio, Modifier.weight(1f), if (texto == null) c.suave else c.texto, style = Letra.cuerpo, maxLines = 1, overflow = TextOverflow.Ellipsis)
                Icon(Iconos.Abajo, null, Modifier.size(18.dp), c.suave)
            }
            DropdownMenu(abierto, { abierto = false }, Modifier.heightIn(max = 420.dp), containerColor = c.panelAlto) { opciones.forEach { (valor, texto) -> DropdownMenuItem({ Text(texto, color = if (valor == elegida) c.acento else c.texto, style = Letra.cuerpo) }, { abierto = false; alElegir(valor) }) } }
        }
    }
}

/** Fila de filtros que se desplaza. */
@Composable
fun Filtros(opciones: List<String>, elegida: Int, modifier: Modifier = Modifier, alElegir: (Int) -> Unit) {
    val c = LocalColores.current
    Row(modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), Arrangement.spacedBy(8.dp)) {
        opciones.forEachIndexed { i, texto -> val si = i == elegida
            Box(Modifier.clip(CircleShape).background(if (si) c.relleno.copy(alpha = .16f) else c.panel).border(1.dp, if (si) c.acento.copy(alpha = .7f) else c.linea, CircleShape).selectable(si, role = Role.Tab) { alElegir(i) }.heightIn(min = 40.dp).padding(horizontal = 16.dp), Alignment.Center) { Text(texto, color = if (si) c.acento else c.suave, style = Letra.menor, maxLines = 1) }
        }
    }
}

@Composable
fun Vacio(icono: ImageVector, titulo: String, detalle: String, accion: (@Composable () -> Unit)? = null) = Tarjeta(Modifier.fillMaxWidth(), relleno = 22.dp) {
    val c = LocalColores.current
    Icon(icono, null, Modifier.size(28.dp), c.acento)
    Text(titulo, Modifier.padding(top = 10.dp, bottom = 2.dp), c.texto, style = Letra.fuerte); Text(detalle, color = c.suave, style = Letra.menor)
    if (accion != null) { Spacer(Modifier.height(14.dp)); accion() }
}

/** Un comando o texto con su botón para copiarlo. */
@Composable
fun Codigo(texto: String, modifier: Modifier = Modifier, copiar: Boolean = true) {
    val c = LocalColores.current; val contexto = LocalContext.current
    Row(modifier.fillMaxWidth().clip(RedondoMenor).background(c.campo).border(1.dp, c.linea, RedondoMenor).padding(start = 12.dp), verticalAlignment = Alignment.CenterVertically) {
        SelectionContainer(Modifier.weight(1f).padding(vertical = 12.dp)) { Text(texto, color = c.texto, style = Letra.menor.copy(fontFamily = FontFamily.Monospace)) }
        if (copiar) BotonIcono(Iconos.Copiar, "Copiar") { contexto.copiar(texto) } else Spacer(Modifier.width(12.dp))
    }
}

/** Una burbuja de chat. Las propias van a la derecha. */
@Composable
fun Burbuja(autor: String?, hora: String, texto: String, mia: Boolean, foto: String? = null, color: androidx.compose.ui.graphics.Color = LocalColores.current.acento) {
    val c = LocalColores.current
    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp, if (mia) Alignment.End else Alignment.Start)) {
        if (!mia) Avatar(autor.orEmpty(), foto, 34.dp)
        Column(Modifier.widthIn(max = 300.dp).weight(1f, fill = false).clip(Redondo).background(if (mia) c.relleno.copy(alpha = .16f) else c.panel).border(1.dp, if (mia) c.acento.copy(alpha = .4f) else c.linea, Redondo).padding(horizontal = 13.dp, vertical = 10.dp), Arrangement.spacedBy(3.dp)) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) { if (!mia) Text(autor.orEmpty(), Modifier.weight(1f, fill = false), color, style = Letra.etiqueta, maxLines = 1, overflow = TextOverflow.Ellipsis); Text(hora, color = c.suave, style = Letra.etiqueta) }
            SelectionContainer { Text(texto, color = c.texto, style = Letra.cuerpo) }
        }
    }
}

/** Caja para escribir en un chat. */
@Composable
fun Escribir(pista: String, ocupado: Boolean, texto: String, alCambiar: (String) -> Unit, delante: (@Composable () -> Unit)? = null, enviar: () -> Unit) {
    val c = LocalColores.current
    Row(Modifier.fillMaxWidth().background(c.fondo.copy(alpha = .8f)).padding(horizontal = 12.dp, vertical = 8.dp), Arrangement.spacedBy(6.dp), Alignment.CenterVertically) {
        delante?.invoke()
        Box(Modifier.weight(1f).clip(Redondo).background(c.campo).border(1.dp, c.linea, Redondo).padding(14.dp, 13.dp)) {
            if (texto.isEmpty()) Text(pista, color = c.suave, style = Letra.cuerpo, maxLines = 1, overflow = TextOverflow.Ellipsis)
            androidx.compose.foundation.text.BasicTextField(texto, alCambiar, Modifier.fillMaxWidth().semantics { contentDescription = pista }, textStyle = Letra.cuerpo.copy(color = c.texto), maxLines = 5, cursorBrush = androidx.compose.ui.graphics.SolidColor(c.acento),
                keyboardOptions = androidx.compose.foundation.text.KeyboardOptions(capitalization = androidx.compose.ui.text.input.KeyboardCapitalization.Sentences))
        }
        val puede = texto.isNotBlank() && !ocupado
        Box(Modifier.size(48.dp).clip(RedondoMenor).background(if (puede) c.relleno else c.panelAlto).clickable(puede, role = Role.Button, onClick = enviar), Alignment.Center) { Icon(Iconos.Enviar, "Enviar", Modifier.size(20.dp), if (puede) c.sobreRelleno else c.suave) }
    }
}

fun Context.copiar(texto: String) = getSystemService(ClipboardManager::class.java).setPrimaryClip(ClipData.newPlainText("IceGloo", texto))
fun Context.compartir(texto: String) = startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, texto), null))
