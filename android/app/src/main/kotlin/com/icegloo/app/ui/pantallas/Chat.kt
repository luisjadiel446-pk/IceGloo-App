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

private val ESTADOS = listOf("pendiente" to "Pendiente", "en_proceso" to "En proceso", "terminada" to "Terminada")

@Composable
fun ChatIA(e: EquipoIA, t: Termux, irAConectores: () -> Unit, parte: Int = 0) {
    val c = LocalColores.current; val contexto = LocalContext.current
    var cual by rememberSaveable { mutableIntStateOf(parte) }
    var texto by rememberSaveable { mutableStateOf("") }
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    var peticion by remember { mutableStateOf<Peticion?>(null) }
    CadaTanto(4000, e) { if (!e.ocupado) e.cargar(callada = e.lista).join(); if (!t.ocupado) t.cargar(callada = t.lista).join() }
    Column(Modifier.fillMaxSize()) {
        Column(Modifier.padding(horizontal = 16.dp, vertical = 8.dp), Arrangement.spacedBy(8.dp)) {
            Row(verticalAlignment = Alignment.Bottom) { Elegir("Proyecto en el que trabajan tus IA", e.proyectos.map { it.id to it.name }, e.proyecto, Modifier.weight(1f)) { e.elegir(it) }; if (e.mensajes.isNotEmpty() && cual == 0) MenuPuntos("Opciones del chat", listOf(Opcion("Vaciar chat", Iconos.Borrar, true) { pregunta = Pregunta("¿Vaciar el chat?", "Se borran todos los mensajes de este proyecto, también para tus IA.", "Vaciar") { e.vaciar() } })) }
            Selector(listOf("Chat", "Tareas", "Memoria", "Equipo"), cual) { cual = it; e.aviso = null }
            AvisoLinea(e.aviso)
        }
        if (e.lista && e.proyecto == null && cual != 3) { Column(Modifier.padding(16.dp)) { Vacio(Iconos.Robot, "Elige un proyecto", "Tus IA solo ven el proyecto que elijas arriba.") }; return@Column }
        when (cual) {
            0 -> {
                Conversacion(e.mensajes.takeIf { e.lista }, "Aún no hay mensajes", if (e.agentes.isEmpty()) "Conecta una IA en Conectores para que te responda." else "Escribe @ y su nombre para llamar a una IA.", Modifier.weight(1f)) { m -> val mia = m.cliente == null && m.autor == "Tú"; Burbuja(m.autor, hora(m.fecha), m.content, mia, color = c.morado) }
                t.pendientes.firstOrNull { it.proyecto == e.proyecto }?.let { Column(Modifier.padding(horizontal = 16.dp, vertical = 6.dp), Arrangement.spacedBy(8.dp)) { AvisoLinea(t.aviso); PidePermiso(t, it) } }
                Escribir("Mensaje a tu equipo", e.ocupado || e.proyecto == null, texto, { texto = it.take(4000) }, { MenuPuntos("Mencionar", (listOf("todos") + e.agentes.map { it.alias }).map { n -> Opcion("@$n") { texto = (texto.trimEnd() + " @$n ").trimStart() } }, Iconos.Arroba) }) { e.escribir(texto) { texto = "" } }
            }
            1 -> LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                item { Boton("Nueva tarea", Modifier.fillMaxWidth(), icono = Iconos.Nuevo) { peticion = Peticion("Nueva tarea", "Qué hay que hacer", "Añadir", lineas = 2) { e.nuevaTarea(it) {}; null } } }
                if (e.lista && e.tareas.isEmpty()) item { Vacio(Iconos.Tareas, "No hay tareas", "Tú o la IA coordinadora podéis repartir el trabajo aquí.") }
                items(e.tareas, key = { it.id }) { t -> Tarjeta(Modifier.fillMaxWidth(), relleno = 14.dp) {
                    Row(verticalAlignment = Alignment.CenterVertically) { Text(t.title, Modifier.weight(1f), if (t.status == "terminada") c.suave else c.texto, style = Letra.fuerte); BotonIcono(Iconos.Borrar, "Borrar tarea") { pregunta = Pregunta("¿Borrar la tarea?", t.title, "Borrar") { e.borrar(t) } } }
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Elegir("Estado", ESTADOS, t.status, Modifier.weight(1f)) { e.cambiar(t.copy(status = it)) }; Elegir("Responsable", listOf<Pair<String?, String>>(null to "Sin asignar") + e.agentes.map { it.id to it.alias }, t.assignee, Modifier.weight(1f)) { e.cambiar(t.copy(assignee = it)) } }
                } }
            }
            2 -> LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(16.dp)) { item { MemoriaIA(e) } }
            else -> LazyColumn(Modifier.weight(1f), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                if (e.lista && e.agentes.isEmpty()) item { Vacio(Iconos.Robot, "Todavía no hay ninguna IA", "Conecta Claude, Gemini, ChatGPT u otra.") { Boton("Ir a Conectores", icono = Iconos.Conectores, alPulsar = irAConectores) } }
                items(e.agentes, Agente::id) { a -> Tarjeta(Modifier.fillMaxWidth()) { Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) { Avatar(a.alias, null, 38.dp); Column(Modifier.weight(1f)) { Text(a.alias, color = c.texto, style = Letra.fuerte); Text(a.modelo ?: "Conectada con tu cuenta", color = c.suave, style = Letra.menor) }; if (a.coordina) Chapa("Coordinadora"); BotonIcono(Iconos.Editar, "Cambiar nombre de ${a.alias}") { peticion = Peticion("Nombre de la IA", "Nombre", "Guardar", a.alias) { if (it.length > 40) "Usa 40 letras como máximo." else { e.guardarAgente(a.copy(alias = it)); null } } } }
                    Text(a.rol.ifBlank { "Sin rol todavía. Lo reparte la coordinadora." }, color = c.suave, style = Letra.menor)
                    if (a.fallo != null) AvisoLinea(Aviso(a.fallo, true))
                    if (e.proyecto != null) Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        if (!a.coordina) Boton("Hacer coordinadora", Modifier.weight(1f), Tono.BORDE) { e.guardarAgente(a.copy(coordina = true)) }
                        if (a.proveedor == null) Boton("Copiar instrucción", Modifier.weight(1f), Tono.BORDE, Iconos.Copiar) { contexto.copiar("Usa IceGloo. Eres «${a.alias}» en mi equipo. Revisa team_status y el chat, haz tu parte y marca tus tareas. Después llama a wait_for_messages en bucle y responde a lo nuevo hasta que te diga \"para\"."); e.aviso = Aviso("Copiada. Pégala en ${a.alias}.") }
                    }
                } } }
            }
        }
    }
    Preguntar(pregunta) { pregunta = null }
    Pedir(peticion) { peticion = null }
}

@Composable
private fun MemoriaIA(e: EquipoIA) {
    // Mientras se edita, lo que llegue del servidor no pisa lo escrito.
    var mia by remember(e.proyecto) { mutableStateOf<Memoria?>(null) }
    val m = mia ?: e.memoria
    Column(verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Text("Lo que tus IA leen al empezar para no perder el hilo.", color = LocalColores.current.suave, style = Letra.menor)
        Campo(m.summary, { mia = m.copy(summary = it.take(4000)) }, "Resumen", lineas = 4); Campo(m.done, { mia = m.copy(done = it.take(4000)) }, "Terminado", lineas = 4); Campo(m.pending, { mia = m.copy(pending = it.take(4000)) }, "Pendiente", lineas = 4)
        Boton("Guardar memoria", Modifier.fillMaxWidth(), activo = mia != null, ocupado = e.ocupado) { e.guardarMemoria(m) }
    }
}

/** Proyectos Team: varias personas editan los mismos archivos. */
@Composable
fun ColaborarPantalla(k: Colaborar, abrirProyecto: (String) -> Unit, irAStudio: () -> Unit) {
    val c = LocalColores.current
    var peticion by remember { mutableStateOf<Peticion?>(null) }; var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    LaunchedEffect(k) { k.cargar(callada = k.lista) }
    Pagina(k, "Colaborar", "Proyectos Team: todos editan los mismos archivos.") {
        if (k.equipos.isEmpty()) item { Vacio(Iconos.Colaborar, "Aún no tienes proyectos Team", "Crea uno desde la lista de proyectos de Studio e invita por correo.") { Boton("Ir a Studio", icono = Iconos.Studio, alPulsar = irAStudio) } }
        items(k.equipos, Proyecto::id) { p -> val mio = p.dueno == k.yo; val gente = k.invitados[p.id].orEmpty()
            Tarjeta(Modifier.fillMaxWidth()) { Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) { Text(p.name, Modifier.weight(1f), c.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); Chapa(if (mio) "Mío" else "Invitado") }
                if (gente.isEmpty()) Text("Sin invitados todavía.", color = c.suave, style = Letra.menor)
                gente.forEach { correo -> Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) { Avatar(correo, null, 30.dp); Text(correo, Modifier.weight(1f), c.texto, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis); if (mio) BotonIcono(Iconos.Cerrar, "Quitar a $correo") { pregunta = Pregunta("¿Quitar a $correo?", "Dejará de ver y editar «${p.name}».", "Quitar") { k.quitar(p, correo) } } } }
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton("Abrir", Modifier.weight(1f)) { abrirProyecto(p.id) }
                    if (mio) Boton("Invitar", Modifier.weight(1f), Tono.BORDE, Iconos.Correo) { peticion = Peticion("Invitar a «${p.name}»", "Correo", "Invitar", detalle = "Podrá ver y editar todos los archivos.", pista = "persona@correo.com") { if (!correoValido(it)) "Escribe un correo válido." else { k.invitar(p, it) {}; null } } }
                    else Boton("Salir", Modifier.weight(1f), Tono.PELIGRO) { pregunta = Pregunta("¿Salir de «${p.name}»?", "Para volver tendrán que invitarte otra vez.", "Salir") { k.salir(p) } } }
            } }
        }
    }
    Pedir(peticion) { peticion = null }; Preguntar(pregunta) { pregunta = null }
}
