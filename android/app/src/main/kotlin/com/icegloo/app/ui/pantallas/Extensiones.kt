package com.icegloo.app.ui.pantallas

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.Agregado
import com.icegloo.app.logica.PERMISOS
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.Plantilla
import com.icegloo.app.ui.*

/** Las que tiene esta persona. Una abierta ocupa la pantalla entera de la sección. */
@Composable
fun ExtensionesPantalla(x: Extensiones, admin: Boolean, abrirProyecto: (String) -> Unit, irStore: () -> Unit) {
    val abierta = x.abierta
    if (abierta != null) {
        BackHandler { x.salir() }
        Column(Modifier.fillMaxSize()) {
            Row(Modifier.fillMaxWidth().padding(start = 4.dp, end = 16.dp), verticalAlignment = Alignment.CenterVertically) {
                BotonIcono(Iconos.Cerrar, "Cerrar ${abierta.first.name}") { x.salir() }
                Text(abierta.first.name, Modifier.weight(1f), LocalColores.current.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis)
            }
            Raya()
            MarcoWeb(abierta.second, Modifier.weight(1f).fillMaxWidth())
        }
        return
    }
    var ficha by rememberSaveable { mutableStateOf<String?>(null) }
    var creando by remember { mutableStateOf(false) }
    LaunchedEffect(x) { x.cargar(callada = x.lista) }
    Pagina(x, "Extensiones", "Agregados que cambian o amplían tu IceGloo.") {
        if (x.probando != null) item { Tarjeta(Modifier.fillMaxWidth(), luz = true) { Text("Estás probando un aspecto", color = LocalColores.current.texto, style = Letra.fuerte); Boton("Dejar de probar", Modifier.padding(top = 10.dp), Tono.BORDE) { x.probando = null } } }
        if (x.agregadas.isEmpty()) item { Vacio(Iconos.Pieza, "Todavía no has agregado ninguna", "Búscalas en la Store, en «Extensiones».") { Boton("Ver la Store", icono = Iconos.Store, alPulsar = irStore) } }
        items(x.agregadas, Agregado::id) { e -> FilaExtension(x, e) { ficha = e.id } }
        if (admin) {
            item { Seccion("Administración", Iconos.Admin, Modifier.padding(top = 12.dp)) }
            item { Text("Crea la extensión, pruébala en Studio y publícala desde su menú.", color = LocalColores.current.suave, style = Letra.menor) }
            item { Boton("Crear extensión", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Nuevo, ocupado = x.ocupado) { creando = true } }
            items(x.todas.filter { it !in x.agregadas }, Agregado::id) { e -> FilaExtension(x, e) { ficha = e.id } }
        }
    }
    x.todas.firstOrNull { it.id == ficha }?.let { e -> HojaExtension(x, e, admin, { ficha = null }) { x.entrar(e) } }
    if (creando) Hoja({ creando = false }) {
        Seccion("Crear extensión", Iconos.Pieza)
        Text("Elige por dónde empezar. Se crea un proyecto en Studio con un ejemplo que ya funciona.", color = LocalColores.current.suave, style = Letra.cuerpo)
        AvisoLinea(x.aviso)
        Plantilla.entries.forEach { p -> Tarjeta(Modifier.fillMaxWidth(), alPulsar = { x.crear(p) { creando = false; abrirProyecto(it) } }) { Text(p.nombre, color = LocalColores.current.texto, style = Letra.fuerte); Text(p.detalle, color = LocalColores.current.suave, style = Letra.menor) } }
    }
}

/** El icono de un aspecto son sus propios colores. */
@Composable
fun IconoExtension(e: Agregado, tamano: Dp) {
    val c = LocalColores.current
    val suyos = remember(e.theme, c.oscuro) { runCatching { com.icegloo.app.logica.leerAspecto(e.theme) }.getOrNull()?.let { if (c.oscuro) it.oscuro ?: it.claro else it.claro ?: it.oscuro } }
    val p = if (suyos != null) c.con(suyos) else c
    Box(Modifier.size(tamano).clip(Redondo).background(if (suyos != null) Brush.linearGradient(listOf(p.panelAlto, p.relleno)) else Brush.linearGradient(listOf(c.morado.copy(alpha = .35f), c.relleno.copy(alpha = .3f)))), Alignment.Center) { Icon(Iconos.Pieza, null, Modifier.size(tamano * .45f), if (suyos != null) p.texto else c.texto) }
}

@Composable
fun FilaExtension(x: Extensiones, e: Agregado, alPulsar: () -> Unit) {
    val c = LocalColores.current
    Tarjeta(Modifier.fillMaxWidth(), alPulsar = alPulsar) {
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically) {
            IconoExtension(e, 56.dp)
            Column(Modifier.weight(1f), Arrangement.spacedBy(3.dp)) {
                Text(e.name, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis)
                if (e.description.isNotBlank()) Text(e.description, color = c.suave, style = Letra.menor, maxLines = 2, overflow = TextOverflow.Ellipsis)
                Text(tipoExtension(e), color = c.suave, style = Letra.etiqueta, maxLines = 1)
            }
            when { !e.published -> Chapa("Retirada", c.peligro); e.id !in x.puestas -> {}; x.faltan(e).isNotEmpty() -> Chapa("Permiso nuevo", c.ambar); x.usado?.first == e.id -> Chapa("En uso", c.verde); else -> Chapa("Agregada") }
        }
    }
}
private fun tipoExtension(e: Agregado) = "Extensión · " + when { e.section != null && e.theme != null -> "Sección y aspecto"; e.section != null -> "Sección"; else -> "Aspecto" }

/** La ficha: qué puede ver y qué se puede hacer con ella. */
@Composable
fun HojaExtension(x: Extensiones, e: Agregado, admin: Boolean, cerrar: () -> Unit, abrir: () -> Unit) {
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    Hoja(cerrar) { DetalleExtension(x, e, admin, { pregunta = it }) { cerrar(); abrir() } }
    Preguntar(pregunta) { pregunta = null }
}

@Composable
fun ColumnScope.DetalleExtension(x: Extensiones, e: Agregado, admin: Boolean, preguntar: (Pregunta) -> Unit, abrir: () -> Unit) {
    val c = LocalColores.current
    val puesta = e.id in x.puestas; val faltan = x.faltan(e); val lista = puesta && faltan.isEmpty()
    Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
        IconoExtension(e, 76.dp)
        Column(Modifier.weight(1f), Arrangement.spacedBy(4.dp)) { Text(e.name, color = c.texto, style = Letra.titulo); Text(tipoExtension(e) + if (e.version.isBlank()) "" else " · versión ${e.version}", color = c.suave, style = Letra.menor) }
    }
    if (e.description.isNotBlank()) Text(e.description, color = c.texto, style = Letra.cuerpo)
    AvisoLinea(x.aviso)
    if (e.section != null) Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(if (puesta && faltan.isNotEmpty()) "Ahora pide ver algo más" else "Podrá ver, sin cambiar nada", color = c.texto, style = Letra.fuerte)
        if (e.permissions.isEmpty()) Linea(Iconos.Escudo, "Nada de tu cuenta.")
        e.permissions.forEach { p -> Linea(Iconos.Ojo, PERMISOS[p] ?: p, if (puesta && p in faltan) c.ambar else c.acento) }
        Linea(Iconos.Web, "Puede conectarse a internet: lo que ve podría salir de IceGloo.", c.ambar)
        Linea(Iconos.Grupos, "Lo que publiques en su parte común lo ven sus demás usuarios, con tu nombre de usuario.", c.suave)
    }
    if (e.published) {
        if (!lista) Boton(if (puesta) "Permitir y continuar" else "Agregar", Modifier.fillMaxWidth(), icono = Iconos.Nuevo, ocupado = x.ocupado) { x.agregar(e) }
        else if (e.section != null) Boton("Abrir", Modifier.fillMaxWidth(), icono = Iconos.Jugar, ocupado = x.ocupado, alPulsar = abrir)
        if (puesta && e.theme != null) Interruptor(x.usado?.first == e.id, "Usar su aspecto", "Solo en este móvil") { x.usarAspecto(e, it) }
    }
    if (puesta) Boton("Quitar", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Borrar) { preguntar(Pregunta("¿Quitar «${e.name}»?", if (e.section != null) "Se borra lo que hayas guardado en ella. Podrás volver a agregarla." else "Podrás volver a agregarla.", "Quitar") { x.quitar(e) }) }
    if (admin && e.published) Boton("Retirar para todos", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Retirar) { preguntar(Pregunta("¿Retirar «${e.name}»?", "Deja de verse en la Store y de funcionar para todos. Vuelve al publicarla otra vez desde Studio.", "Retirar") { x.retirar(e) }) }
}
@Composable
private fun Linea(icono: androidx.compose.ui.graphics.vector.ImageVector, texto: String, color: androidx.compose.ui.graphics.Color = LocalColores.current.acento) = Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Icon(icono, null, Modifier.padding(top = 1.dp).size(18.dp), color); Text(texto, color = LocalColores.current.suave, style = Letra.menor) }
