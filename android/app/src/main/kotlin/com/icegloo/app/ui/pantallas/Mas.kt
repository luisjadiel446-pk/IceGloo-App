package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.background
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
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.Cuenta
import com.icegloo.app.datos.Agregado
import com.icegloo.app.datos.Creditos
import com.icegloo.app.datos.Proyecto
import com.icegloo.app.ui.*

/** Todas las secciones. */
enum class Ruta(val nombre: String, val icono: ImageVector, val detalle: String) {
    INICIO("Inicio", Iconos.Inicio, "Resumen de tu espacio"),
    STUDIO("Studio", Iconos.Studio, "Edita tus proyectos"),
    TERMUX("Termux", Iconos.Termux, "Terminal y permisos de las IA"),
    GRUPOS("Grupos", Iconos.Grupos, "Espacios compartidos y chat"),
    MAS("Más", Iconos.Mas, "Todas las secciones"),
    STORE("Store", Iconos.Store, "Páginas, juegos y programas"),
    EXTENSIONES("Extensiones", Iconos.Pieza, "Agregados para tu IceGloo"),
    CHAT("Chat IA", Iconos.Chat, "Habla con tu equipo de IA"),
    CONECTORES("Conectores", Iconos.Conectores, "Conecta Claude, Gemini y más"),
    COLABORAR("Colaborar", Iconos.Colaborar, "Proyectos Team"),
    BIBLIOTECA("Biblioteca", Iconos.Biblioteca, "Analíticas, historial y piezas"),
    NOVEDADES("Novedades", Iconos.Novedades, "Qué ha cambiado"),
    PLANES("Planes", Iconos.Planes, "Tus créditos y los planes"),
    AJUSTES("Ajustes", Iconos.Ajustes, "Cuenta, seguridad y aspecto"),
    ADMIN("Administración", Iconos.Admin, "Moderación y registro"),
}
val PRINCIPALES = listOf(Ruta.INICIO, Ruta.STUDIO, Ruta.TERMUX, Ruta.GRUPOS, Ruta.MAS)

/** Lo que vive entero en el servidor. */
val CON_RED = setOf(Ruta.TERMUX, Ruta.GRUPOS, Ruta.CHAT, Ruta.CONECTORES, Ruta.COLABORAR, Ruta.BIBLIOTECA, Ruta.ADMIN)

@Composable
fun SinConexion(reconectando: Boolean, reconectar: () -> Unit) {
    val c = LocalColores.current
    Row(Modifier.fillMaxWidth().background(c.ambar.copy(alpha = .12f)).padding(start = 16.dp, end = 4.dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
        Icon(Iconos.SinRed, null, Modifier.size(18.dp), c.ambar)
        Text("Sin conexión. Sigue en Studio y en lo que ya habías abierto.", Modifier.weight(1f).padding(vertical = 8.dp), c.texto, style = Letra.etiqueta)
        Enlace(if (reconectando) "Probando…" else "Reintentar") { reconectar() }
    }
}
@Composable
fun NecesitaRed(ruta: Ruta) = Column(Modifier.fillMaxSize().padding(16.dp)) { Vacio(Iconos.SinRed, "${ruta.nombre} necesita conexión", "Volverá sola cuando tengas internet. Mientras, puedes seguir en Studio, en tus extensiones y en las páginas que ya habías abierto.") }

@Composable
fun Mas(cuenta: Cuenta?, creditos: Creditos?, extensiones: List<Agregado>, abrir: (Agregado) -> Unit, ir: (Ruta) -> Unit) {
    val c = LocalColores.current
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), Arrangement.spacedBy(12.dp)) {
        if (cuenta != null) Tarjeta(Modifier.fillMaxWidth(), luz = true, alPulsar = { ir(Ruta.AJUSTES) }) {
            Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
                Avatar(cuenta.nombre, cuenta.foto, 48.dp)
                Column(Modifier.weight(1f)) { Text(cuenta.nombre, color = c.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("@" + cuenta.perfil.username, color = c.suave, style = Letra.menor) }
                if (cuenta.crea) Chapa(if (cuenta.admin) "Administrador" else "Dev")
                Icon(Iconos.Chevron, null, Modifier.size(20.dp), c.suave)
            }
        }
        if (creditos != null) TarjetaCreditos(creditos) { ir(Ruta.PLANES) }
        val sitios = Ruta.entries.filter { it !in PRINCIPALES && (it != Ruta.ADMIN || cuenta?.admin == true) }.map { r -> Hueco(r.nombre, r.detalle, r.icono) { ir(r) } }
        // Las secciones de las extensiones van junto a la suya.
        val donde = sitios.indexOfFirst { it.nombre == Ruta.EXTENSIONES.nombre } + 1
        (sitios.take(donde) + extensiones.map { e -> Hueco(e.name, "Extensión pesada", Iconos.Pieza) { abrir(e) } } + sitios.drop(donde)).chunked(2).forEach { par ->
            Row(Modifier.height(IntrinsicSize.Min), Arrangement.spacedBy(12.dp)) {
                par.forEach { r ->
                    Tarjeta(Modifier.weight(1f).fillMaxHeight(), alPulsar = r.abrir) {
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

private class Hueco(val nombre: String, val detalle: String, val icono: ImageVector, val abrir: () -> Unit)

/** Buscador emergente: secciones y proyectos. */
@Composable
fun Buscador(proyectos: List<Proyecto>, admin: Boolean, extensiones: List<Agregado>, abrir: (Agregado) -> Unit, abrirProyecto: (String) -> Unit, ir: (Ruta) -> Unit) {
    val c = LocalColores.current
    var texto by remember { mutableStateOf("") }
    val secciones = Ruta.entries.filter { it != Ruta.MAS && (it != Ruta.ADMIN || admin) && (it.nombre.contains(texto.trim(), true) || it.detalle.contains(texto.trim(), true)) }
    val encontrados = if (texto.isBlank()) emptyList() else proyectos.filter { it.name.contains(texto.trim(), true) }.take(20)
    val agregadas = extensiones.filter { it.name.contains(texto.trim(), true) }
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp)) {
        Campo(texto, { texto = it }, "Buscar", pista = "Secciones y proyectos", accion = ImeAction.Search)
        LazyColumn(Modifier.fillMaxWidth().heightIn(min = 320.dp), contentPadding = PaddingValues(vertical = 12.dp)) {
            items(encontrados, Proyecto::id) { Hallazgo(it.name, "Proyecto", Iconos.Studio) { abrirProyecto(it.id) } }
            items(agregadas, Agregado::id) { Hallazgo(it.name, "Extensión", Iconos.Pieza) { abrir(it) } }
            items(secciones, Ruta::name) { Hallazgo(it.nombre, it.detalle, it.icono) { ir(it) } }
            if (encontrados.isEmpty() && agregadas.isEmpty() && secciones.isEmpty()) item { Text("Nada coincide con «$texto».", color = c.suave, style = Letra.cuerpo) }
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
