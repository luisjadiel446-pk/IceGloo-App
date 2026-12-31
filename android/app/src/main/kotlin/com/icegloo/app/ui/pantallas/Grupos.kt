package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import com.icegloo.app.secciones.*
import com.icegloo.app.ui.*
import com.icegloo.app.ui.Seccion
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter

private val ROLES = listOf("admin" to "Administrador", "member" to "Editor", "viewer" to "Lector")
private fun nombreRol(rol: String) = if (rol == "owner") "Creador" else ROLES.firstOrNull { it.first == rol }?.second ?: rol
val HORA: DateTimeFormatter = DateTimeFormatter.ofPattern("HH:mm", ES)
private val FECHA_HORA = DateTimeFormatter.ofPattern("d MMM, HH:mm", ES)
fun hora(fecha: String): String { val m = momento(fecha).atZone(ZoneId.systemDefault()); return (if (m.toLocalDate() == LocalDate.now()) HORA else FECHA_HORA).format(m) }

@Composable
fun GruposPantalla(g: Grupos, abrirProyecto: (String) -> Unit, parte: Int = 0) {
    LaunchedEffect(g) { g.cargar(callada = g.lista) }
    if (g.abierto != null) GrupoAbierto(g, abrirProyecto, parte) else ListaGrupos(g)
}

@Composable
private fun ListaGrupos(g: Grupos) {
    val c = LocalColores.current
    var creando by rememberSaveable { mutableStateOf(false) }
    Pagina(g, "Grupos", "Espacios compartidos con chat y proyectos.") {
        item { Boton("Crear grupo", Modifier.fillMaxWidth(), icono = Iconos.Nuevo) { creando = true } }
        if (g.grupos.isEmpty()) item { Vacio(Iconos.Grupos, "Todavía no estás en ningún grupo", "Crea uno o pide que te inviten con tu nombre de usuario.") }
        items(g.grupos.sortedByDescending(g::invitado), Grupo::id) { x ->
            val gente = g.de(x).filter { it.status == "active" }
            if (g.invitado(x)) Tarjeta(Modifier.fillMaxWidth(), luz = true) {
                Chapa("Te han invitado"); Text(x.name, Modifier.padding(top = 8.dp), c.texto, style = Letra.seccion); if (x.description.isNotBlank()) Text(x.description, color = c.suave, style = Letra.menor)
                Row(Modifier.padding(top = 12.dp), Arrangement.spacedBy(10.dp)) { Boton("Aceptar", Modifier.weight(1f), ocupado = g.ocupado) { g.responder(x, true) }; Boton("Rechazar", Modifier.weight(1f), Tono.PELIGRO, activo = !g.ocupado) { g.responder(x, false) } }
            } else Tarjeta(Modifier.fillMaxWidth(), alPulsar = { g.entrar(x) }) {
                Row(verticalAlignment = Alignment.CenterVertically) { Column(Modifier.weight(1f)) { Text(x.name, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text(x.description.ifBlank { nombreRol(g.miRol(x).orEmpty()) }, color = c.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis) }; Caras(g, gente.map { it.persona }) }
            }
        }
    }
    if (creando) Hoja({ creando = false }) {
        var nombre by rememberSaveable { mutableStateOf("") }; var detalle by rememberSaveable { mutableStateOf("") }
        Seccion("Crear grupo", Iconos.Grupos); Campo(nombre, { nombre = it.take(60) }, "Nombre del grupo"); Campo(detalle, { detalle = it.take(500) }, "Descripción (opcional)", accion = ImeAction.Done)
        AvisoLinea(g.aviso?.takeIf { it.error }); Boton("Crear", Modifier.fillMaxWidth(), activo = nombre.isNotBlank(), ocupado = g.ocupado) { g.crear(nombre, detalle) { creando = false } }
    }
}

/** Avatares montados unos sobre otros. */
@Composable
private fun Caras(g: Grupos, ids: List<String>) = Row(horizontalArrangement = Arrangement.spacedBy((-9).dp), verticalAlignment = Alignment.CenterVertically) {
    val c = LocalColores.current
    ids.take(4).forEach { Box(Modifier.clip(androidx.compose.foundation.shape.CircleShape).background(c.panel).padding(1.5.dp)) { Avatar(g.nombre(it), g.foto(it), 30.dp) } }
    if (ids.size > 4) Text("+${ids.size - 4}", Modifier.padding(start = 14.dp), c.suave, style = Letra.etiqueta)
}

@Composable
private fun GrupoAbierto(g: Grupos, abrirProyecto: (String) -> Unit, parte: Int) {
    val c = LocalColores.current; val x = g.abierto ?: return
    var cual by rememberSaveable(x.id) { mutableIntStateOf(parte) }
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    var texto by rememberSaveable(x.id) { mutableStateOf("") }
    val rol = g.miRol(x); val gente = g.de(x); val manda = rol == "owner" || rol == "admin"
    androidx.activity.compose.BackHandler { g.salir() }
    CadaTanto(4000, x.id, alPrincipio = false) { if (cual == 0) g.mirarChat() }
    Column(Modifier.fillMaxSize()) {
        Row(Modifier.fillMaxWidth().padding(start = 4.dp, end = 16.dp, top = 6.dp), verticalAlignment = Alignment.CenterVertically) {
            BotonIcono(Iconos.Atras, "Ver todos los grupos") { g.salir() }
            Column(Modifier.weight(1f)) { Text(x.name, color = c.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); Text(nombreRol(rol.orEmpty()), color = c.suave, style = Letra.etiqueta) }
            Caras(g, gente.filter { it.status == "active" }.map { it.persona })
        }
        Selector(listOf("Chat", "Proyectos", "Miembros"), cual, Modifier.padding(horizontal = 16.dp, vertical = 8.dp)) { cual = it; g.aviso = null }
        AvisoLinea(g.aviso, Modifier.padding(horizontal = 16.dp, vertical = 4.dp))
        when (cual) {
            0 -> {
                Conversacion(g.mensajes, "Aún no hay mensajes", "Escribe el primero.", Modifier.weight(1f)) { m -> Burbuja(g.nombre(m.autor), hora(m.fecha), m.content, m.autor == g.yo, g.foto(m.autor)) }
                Escribir("Mensaje al grupo", g.ocupado, texto, { texto = it.take(2000) }) { g.escribir(texto) { texto = "" } }
            }
            1 -> LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                val dentro = g.proyectos.filter { it.id in g.compartidos.orEmpty() }
                val libres = g.proyectos.filter { it.dueno == g.yo && it.id !in g.compartidos.orEmpty() }
                if (g.compartidos != null && libres.isNotEmpty()) item { Elegir("Añadir un proyecto tuyo", libres.map { it.id to it.name }, null) { id -> pregunta = Pregunta("¿Añadir el proyecto?", "Todos podrán verlo. Quien sea editor o administrador también podrá cambiarlo.", "Añadir", false) { g.compartir(id) } } }
                if (g.compartidos != null && dentro.isEmpty()) item { Vacio(Iconos.Carpeta, "Aún no hay proyectos", "Los que añadáis se abren en Studio.") }
                items(dentro, Proyecto::id) { p -> Tarjeta(Modifier.fillMaxWidth(), alPulsar = { abrirProyecto(p.id) }) { Row(verticalAlignment = Alignment.CenterVertically) { Column(Modifier.weight(1f)) { Text(p.name, color = c.texto, style = Letra.fuerte); Text(hace(momento(p.cambiado)) + if (rol == "viewer" && p.dueno != g.yo) " · solo lectura" else "", color = c.suave, style = Letra.menor) }; if (p.dueno == g.yo || rol == "owner") BotonIcono(Iconos.Cerrar, "Quitar ${p.name} del grupo") { pregunta = Pregunta("¿Quitar «${p.name}» del grupo?", "El proyecto no se borra: solo deja de compartirse.", "Quitar") { g.dejarDeCompartir(p.id) } } } } }
            }
            else -> LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                if (manda) item { Invitar(g) }
                items(gente, Miembro::persona) { m -> Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                    Avatar(g.nombre(m.persona), g.foto(m.persona), 40.dp)
                    Column(Modifier.weight(1f)) { Text(g.nombre(m.persona) + if (m.persona == g.yo) " (tú)" else "", color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("@" + (g.personas[m.persona]?.username ?: "usuario") + if (m.status == "invited") " · invitado" else "", color = c.suave, style = Letra.menor) }
                    Chapa(nombreRol(m.role), if (m.role == "owner") c.acento else c.suave)
                    if (m.role != "owner" && m.persona != g.yo) MenuPuntos("Opciones de ${g.nombre(m.persona)}", (if (rol == "owner") ROLES.filter { it.first != m.role }.map { (r, n) -> Opcion("Hacer ${n.lowercase()}", Iconos.Llave) { g.ponerRol(m, r) } } else emptyList()) + if (rol == "owner" || rol == "admin" && m.role != "admin") listOf(Opcion("Quitar del grupo", Iconos.Borrar, true) { pregunta = Pregunta("¿Quitar a ${g.nombre(m.persona)}?", "Dejará de ver el chat y los proyectos. Los suyos salen del grupo.", "Quitar") { g.quitar(m) } }) else emptyList())
                } }
                item { Boton(if (rol == "owner") "Eliminar grupo" else "Salir del grupo", Modifier.fillMaxWidth().padding(top = 10.dp), Tono.PELIGRO, Iconos.Salir) { pregunta = if (rol == "owner") Pregunta("¿Eliminar «${x.name}»?", "Se borra el chat. Los proyectos siguen siendo de quien los creó.", "Eliminar") { g.abandonar() } else Pregunta("¿Salir de «${x.name}»?", "Tus proyectos dejarán de compartirse con el grupo.", "Salir") { g.abandonar() } } }
            }
        }
    }
    Preguntar(pregunta) { pregunta = null }
}

@Composable
private fun Invitar(g: Grupos) {
    var usuario by rememberSaveable { mutableStateOf("") }; var rol by rememberSaveable { mutableStateOf("member") }
    Tarjeta(Modifier.fillMaxWidth()) { Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Campo(usuario, { usuario = it }, "Invitar por nombre de usuario", pista = "ana_01", accion = ImeAction.Done)
        Selector(listOf("Editor", "Solo lectura"), if (rol == "member") 0 else 1) { rol = if (it == 0) "member" else "viewer" }
        Boton("Invitar", Modifier.fillMaxWidth(), icono = Iconos.Nuevo, activo = usuario.isNotBlank(), ocupado = g.ocupado) { g.invitar(usuario, rol) { usuario = "" } }
    } }
}

/** Mensajes, del más antiguo al más nuevo, pegados abajo mientras no se suba a leer. */
@Composable
fun <T> Conversacion(mensajes: List<T>?, vacio: String, detalle: String, modifier: Modifier, uno: @Composable (T) -> Unit) {
    val sitio = rememberLazyListState()
    // Al revés: así el último queda abajo y al llegar otro no salta la lectura.
    LazyColumn(modifier.fillMaxWidth(), sitio, PaddingValues(16.dp), reverseLayout = true, verticalArrangement = Arrangement.spacedBy(12.dp, if (mensajes.isNullOrEmpty()) Alignment.CenterVertically else Alignment.Bottom)) {
        if (mensajes == null) item { Text("Cargando…", color = LocalColores.current.suave, style = Letra.cuerpo) } else if (mensajes.isEmpty()) item { Vacio(Iconos.Chat, vacio, detalle) }
        else items(mensajes.asReversed()) { uno(it) }
    }
    LaunchedEffect(mensajes?.lastOrNull()) { if (sitio.firstVisibleItemIndex <= 1) sitio.scrollToItem(0) }
}
