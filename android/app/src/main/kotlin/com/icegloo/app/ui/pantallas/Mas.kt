package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.BuildConfig
import com.icegloo.app.Cuenta
import com.icegloo.app.datos.Proyecto
import com.icegloo.app.ui.*

/** Todas las secciones. [lista] dice si ya está hecha en la app. */
enum class Ruta(val nombre: String, val icono: ImageVector, val detalle: String, val lista: Boolean = false) {
    INICIO("Inicio", Iconos.Inicio, "Resumen de tu espacio", true),
    STUDIO("Studio", Iconos.Studio, "Edita tus proyectos"),
    TERMUX("Termux", Iconos.Termux, "Terminal y permisos de las IA"),
    GRUPOS("Grupos", Iconos.Grupos, "Espacios compartidos y chat"),
    MAS("Más", Iconos.Mas, "Todas las secciones", true),
    STORE("Store", Iconos.Store, "Páginas, juegos y APK"),
    CHAT("Chat IA", Iconos.Chat, "Habla con tu equipo de IA"),
    CONECTORES("Conectores", Iconos.Conectores, "Conecta Claude, Gemini y más"),
    COLABORAR("Colaborar", Iconos.Colaborar, "Proyectos Team"),
    BIBLIOTECA("Biblioteca", Iconos.Biblioteca, "Tus proyectos y publicaciones"),
    NOVEDADES("Novedades", Iconos.Novedades, "Qué ha cambiado"),
    PLANES("Planes", Iconos.Planes, "Creador, Equipo y Dev", true),
    AJUSTES("Ajustes", Iconos.Ajustes, "Cuenta, seguridad y aspecto", true),
    ADMIN("Administración", Iconos.Admin, "Moderación y registro"),
}
val PRINCIPALES = listOf(Ruta.INICIO, Ruta.STUDIO, Ruta.TERMUX, Ruta.GRUPOS, Ruta.MAS)

@Composable
fun Mas(cuenta: Cuenta?, ir: (Ruta) -> Unit) {
    val c = LocalColores.current
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), Arrangement.spacedBy(12.dp)) {
        if (cuenta != null) Tarjeta(Modifier.fillMaxWidth(), luz = true, alPulsar = { ir(Ruta.AJUSTES) }) {
            Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
                Avatar(cuenta.nombre, cuenta.foto, 48.dp)
                Column(Modifier.weight(1f)) { Text(cuenta.nombre, color = c.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("@" + cuenta.perfil.username, color = c.suave, style = Letra.menor) }
                if (cuenta.admin) Chapa("Administrador")
                Icon(Iconos.Chevron, null, Modifier.size(20.dp), c.suave)
            }
        }
        Ruta.entries.filter { it !in PRINCIPALES && (it != Ruta.ADMIN || cuenta?.admin == true) }.chunked(2).forEach { par ->
            Row(Modifier.height(IntrinsicSize.Min), Arrangement.spacedBy(12.dp)) {
                par.forEach { r ->
                    Tarjeta(Modifier.weight(1f).fillMaxHeight(), alPulsar = { ir(r) }) {
                        Icon(r.icono, null, Modifier.size(24.dp), c.acento)
                        Text(r.nombre, Modifier.padding(top = 10.dp), c.texto, style = Letra.fuerte)
                        Text(r.detalle, color = c.suave, style = Letra.menor)
                    }
                }
                if (par.size == 1) Spacer(Modifier.weight(1f))
            }
        }
    }
}

/** Secciones que aún no se han pasado a la app: se dice claro y se ofrece la web. */
@Composable
fun EnCamino(ruta: Ruta) {
    val c = LocalColores.current
    val abrir = LocalUriHandler.current
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp), Arrangement.Center, Alignment.CenterHorizontally) {
        Tarjeta(Modifier.fillMaxWidth(), luz = true, relleno = 24.dp) {
            Column(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterHorizontally) {
                Icon(ruta.icono, null, Modifier.size(38.dp), c.acento)
                Text(ruta.nombre, color = c.texto, style = Letra.titulo)
                Text("Esta sección todavía no está en la app nativa. Mientras tanto puedes usarla en la web con tu misma cuenta.", color = c.suave, style = Letra.cuerpo, textAlign = TextAlign.Center)
                Boton("Abrir la web", Modifier.fillMaxWidth().padding(top = 8.dp), icono = Iconos.Web) { runCatching { abrir.openUri(BuildConfig.WEB) } }
            }
        }
    }
}

/** Buscador emergente: secciones y proyectos. */
@Composable
fun Buscador(proyectos: List<Proyecto>, admin: Boolean, ir: (Ruta) -> Unit) {
    val c = LocalColores.current
    var texto by remember { mutableStateOf("") }
    val secciones = Ruta.entries.filter { it != Ruta.MAS && (it != Ruta.ADMIN || admin) && (it.nombre.contains(texto.trim(), true) || it.detalle.contains(texto.trim(), true)) }
    val encontrados = if (texto.isBlank()) emptyList() else proyectos.filter { it.name.contains(texto.trim(), true) }.take(20)
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
        Campo(texto, { texto = it }, "Buscar", pista = "Secciones y proyectos", accion = ImeAction.Search)
        LazyColumn(Modifier.fillMaxWidth().heightIn(min = 320.dp), contentPadding = PaddingValues(vertical = 12.dp)) {
            items(encontrados, Proyecto::id) { Hallazgo(it.name, "Proyecto", Iconos.Studio) { ir(Ruta.STUDIO) } }
            items(secciones, Ruta::name) { Hallazgo(it.nombre, it.detalle, it.icono) { ir(it) } }
            if (encontrados.isEmpty() && secciones.isEmpty()) item { Text("Nada coincide con «$texto».", color = c.suave, style = Letra.cuerpo) }
        }
    }
}

@Composable
private fun Hallazgo(titulo: String, detalle: String, icono: ImageVector, alPulsar: () -> Unit) {
    val c = LocalColores.current
    Row(Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = alPulsar).heightIn(min = 56.dp).padding(horizontal = 4.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
        Icon(icono, null, Modifier.size(20.dp), c.acento)
        Column { Text(titulo, color = c.texto, style = Letra.fuerte); Text(detalle, color = c.suave, style = Letra.menor) }
    }
}
