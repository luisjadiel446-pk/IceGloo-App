package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.clickable
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.layout
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.runtime.getValue
import androidx.compose.runtime.setValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.platform.LocalUriHandler
import com.icegloo.app.datos.DESCARGA
import com.icegloo.app.Cuenta
import com.icegloo.app.datos.Proyecto
import com.icegloo.app.datos.Resumen
import com.icegloo.app.datos.momento
import com.icegloo.app.logica.hace
import com.icegloo.app.ui.*

@Composable
fun Inicio(cuenta: Cuenta?, resumen: Resumen?, cargando: Boolean, fallo: String?, recargar: () -> Unit, abrirProyecto: (String) -> Unit, ir: (Ruta) -> Unit, version: String? = null, dejarVersion: () -> Unit = {}, paneles: LazyListScope.() -> Unit = {}) {
    val c = LocalColores.current
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Titular("Hola" + (cuenta?.let { ", " + it.nombre.substringBefore(' ') } ?: ""), resumen?.let { contar(it.ias.size, "IA conectada", "IA conectadas") + " · " + contar(it.proyectos.size, "proyecto", "proyectos") } ?: if (fallo == null) "Cargando tu espacio…" else null, Modifier.weight(1f))
                BotonIcono(Iconos.Recargar, "Actualizar", alPulsar = recargar)
            }
        }
        if (version != null) item { AvisoVersion(version, dejarVersion) }
        if (fallo != null) item {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) { AvisoLinea(Aviso(fallo, true)); Boton("Reintentar", tono = Tono.BORDE, icono = Iconos.Recargar, ocupado = cargando, alPulsar = recargar) }
        }
        if (resumen != null) {
            item {
                Row(Modifier.hastaElBorde(16.dp).horizontalScroll(rememberScrollState()).padding(horizontal = 16.dp, vertical = 4.dp).height(IntrinsicSize.Min), Arrangement.spacedBy(12.dp)) {
                    Dato("Proyectos", { ir(Ruta.STUDIO) }) {
                        Row(verticalAlignment = Alignment.CenterVertically) { CifraAnimada(resumen.proyectos.size.toLong(), Modifier.weight(1f)); if (resumen.nuevos > 0) Text("+${resumen.nuevos}", Modifier.semantics { contentDescription = "${resumen.nuevos} esta semana" }, color = c.verde, style = Letra.etiqueta) }
                        Grafica(resumen.actividad, "${resumen.actividad.sum()} cambios de archivos en 14 días", Modifier.fillMaxWidth().height(38.dp).padding(top = 6.dp))
                    }
                    Dato("IA conectadas", { ir(Ruta.CONECTORES) }) { CifraAnimada(resumen.ias.size.toLong()); Text(resumen.ias.take(2).joinToString(", ").ifEmpty { "Ninguna todavía" }, color = c.suave, style = Letra.menor, maxLines = 2, overflow = TextOverflow.Ellipsis) }
                    Dato("Termux", { ir(Ruta.TERMUX) }) {
                        Icon(Iconos.Termux, null, Modifier.padding(vertical = 5.dp).size(24.dp), if (resumen.terminal) c.verde else c.suave)
                        Text(if (resumen.terminal) "Conectado" else "Sin terminal abierta", color = if (resumen.terminal) c.verde else c.suave, style = Letra.menor)
                    }
                    Dato("Publicaciones", { ir(Ruta.BIBLIOTECA) }) { CifraAnimada(resumen.publicaciones.toLong()); Text("En la Store", color = c.suave, style = Letra.menor) }
                }
            }
            paneles()
            item { Seccion("Proyectos recientes", modifier = Modifier.padding(top = 8.dp)) }
            if (resumen.proyectos.isEmpty()) item { Tarjeta(Modifier.fillMaxWidth()) { Text("Todavía no tienes proyectos.", color = c.texto, style = Letra.fuerte); Text("Los que crees en Studio aparecerán aquí.", color = c.suave, style = Letra.menor) } }
            items(resumen.proyectos.take(5), Proyecto::id) { p ->
                Tarjeta(Modifier.fillMaxWidth(), alPulsar = { abrirProyecto(p.id) }) {
                    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
                        Text(p.name, Modifier.weight(1f), c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis)
                        when { p.equipo -> Chapa("Team"); p.dueno == cuenta?.perfil?.id -> Chapa("Mío", c.suave); else -> Chapa("De un grupo", c.verde) }
                    }
                    Text(hace(momento(p.cambiado)), Modifier.padding(top = 4.dp), c.suave, style = Letra.menor)
                }
            }
            item { Seccion("Accesos rápidos", modifier = Modifier.padding(top = 8.dp)) }
            item {
                Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp)) {
                    Atajo("Studio", Iconos.Studio, Modifier.weight(1f)) { ir(Ruta.STUDIO) }
                    Atajo("Terminal", Iconos.Termux, Modifier.weight(1f)) { ir(Ruta.TERMUX) }
                    Atajo("Conectores", Iconos.Conectores, Modifier.weight(1f)) { ir(Ruta.CONECTORES) }
                    Atajo("Planes", Iconos.Planes, Modifier.weight(1f)) { ir(Ruta.PLANES) }
                }
            }
        }
    }
}

/** Deja que una fila con desplazamiento llegue a los bordes de la pantalla. */
private fun Modifier.hastaElBorde(margen: Dp) = layout { pieza, limite ->
    val extra = margen.roundToPx() * 2
    val puesta = pieza.measure(limite.copy(minWidth = limite.maxWidth + extra, maxWidth = limite.maxWidth + extra))
    layout(limite.maxWidth, puesta.height) { puesta.place(-extra / 2, 0) }
}

private fun contar(n: Int, uno: String, varios: String) = "$n ${if (n == 1) uno else varios}"

@Composable
private fun Dato(titulo: String, alPulsar: () -> Unit, contenido: @Composable ColumnScope.() -> Unit) {
    val c = LocalColores.current
    Tarjeta(Modifier.width(176.dp).fillMaxHeight(), relleno = 14.dp, alPulsar = alPulsar) {
        Row(verticalAlignment = Alignment.CenterVertically) { Text(titulo, Modifier.weight(1f), c.suave, style = Letra.menor); Icon(Iconos.Flecha, null, Modifier.size(16.dp), c.suave) }
        Spacer(Modifier.height(4.dp))
        contenido()
    }
}

@Composable
private fun Atajo(texto: String, icono: ImageVector, modifier: Modifier, alPulsar: () -> Unit) {
    val c = LocalColores.current
    Column(modifier.clip(Redondo).clickable(role = Role.Button, onClick = alPulsar).padding(vertical = 8.dp), Arrangement.spacedBy(7.dp), Alignment.CenterHorizontally) {
        Box(Modifier.size(50.dp).clip(Redondo).background(c.panelAlto).border(1.dp, c.linea, Redondo), Alignment.Center) { Icon(icono, null, Modifier.size(22.dp), c.acento) }
        Text(texto, color = c.texto, style = Letra.etiqueta, textAlign = TextAlign.Center, maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

/** Hay una versión nueva. Sin [dejar] no se puede quitar: es como sale en la campana. */
@Composable
fun AvisoVersion(version: String, dejar: (() -> Unit)? = null) {
    val c = LocalColores.current; val abrir = LocalUriHandler.current
    var bajando by rememberSaveable { mutableStateOf(false) }
    Tarjeta(Modifier.fillMaxWidth(), luz = true) {
        Text("Nueva versión: IceGloo $version", color = c.texto, style = Letra.fuerte)
        Text(if (bajando) "Cuando termine la descarga, abre IceGloo.apk e instálala encima." else "Se instala encima de esta. Tu cuenta y tus proyectos se quedan.", Modifier.padding(top = 4.dp, bottom = 12.dp), c.suave, style = Letra.menor)
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Boton("Descargar", Modifier.weight(1f), icono = Iconos.Descargar) { bajando = runCatching { abrir.openUri(DESCARGA) }.isSuccess }
            if (dejar != null) Boton("Ahora no", Modifier.weight(1f), Tono.BORDE, alPulsar = dejar)
        }
    }
}

/** Avisos de verdad: comandos que esperan permiso e invitaciones a grupos. */
@Composable
fun Avisos(resumen: Resumen?, version: String?, ir: (Ruta) -> Unit) {
    val c = LocalColores.current
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp).padding(bottom = 28.dp), Arrangement.spacedBy(12.dp)) {
        Seccion("Avisos", Iconos.Aviso)
        if (version != null) AvisoVersion(version)
        else if (resumen == null || resumen.comandos.isEmpty() && resumen.invitaciones == 0) Text("No tienes nada pendiente.", color = c.suave, style = Letra.cuerpo)
        resumen?.comandos?.forEach { Tarjeta(Modifier.fillMaxWidth(), luz = true, alPulsar = { ir(Ruta.TERMUX) }) { Text("${it.autor} pide permiso para ejecutar:", color = c.texto, style = Letra.fuerte); Text("$ ${it.command}", Modifier.padding(top = 4.dp), c.suave, style = Letra.menor.copy(fontFamily = FontFamily.Monospace), maxLines = 3, overflow = TextOverflow.Ellipsis) } }
        if (resumen != null && resumen.invitaciones > 0) Tarjeta(Modifier.fillMaxWidth(), alPulsar = { ir(Ruta.GRUPOS) }) { Text(contar(resumen.invitaciones, "invitación a un grupo", "invitaciones a grupos"), color = c.texto, style = Letra.fuerte) }
    }
}
