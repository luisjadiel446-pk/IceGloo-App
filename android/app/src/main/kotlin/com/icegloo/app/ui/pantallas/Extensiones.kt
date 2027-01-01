package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.Image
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
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.Agregado
import com.icegloo.app.datos.Envio
import com.icegloo.app.logica.detallePermiso
import com.icegloo.app.logica.esInternet
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.Plantilla
import com.icegloo.app.ui.*

/** Las que tiene esta persona, por clases, y las suyas si desarrolla. */
@Composable
fun ExtensionesPantalla(x: Extensiones, admin: Boolean, crea: Boolean, abrirProyecto: (String) -> Unit, abrir: (Agregado) -> Unit, irStore: () -> Unit) {
    var ficha by rememberSaveable { mutableStateOf<String?>(null) }
    var creando by remember { mutableStateOf(false) }
    LaunchedEffect(x) { x.cargar(callada = x.lista); if (crea) x.cargarEnvios() }
    Pagina(x, "Extensiones", "Agregados que cambian o amplían tu IceGloo.") {
        if (x.probando != null) item { Tarjeta(Modifier.fillMaxWidth(), luz = true) { Text("Estás probando un aspecto", color = LocalColores.current.texto, style = Letra.fuerte); Boton("Dejar de probar", Modifier.padding(top = 10.dp), Tono.BORDE) { x.probando = null } } }
        if (x.agregadas.isEmpty()) item { Vacio(Iconos.Pieza, "Todavía no has agregado ninguna", "Búscalas en la Store, en «Extensiones».") { Boton("Ver la Store", icono = Iconos.Store, alPulsar = irStore) } }
        for (pesada in listOf(false, true)) {
            val suyas = x.agregadas.filter { it.pesada == pesada }
            if (suyas.isNotEmpty()) item { Column(Modifier.padding(top = 4.dp)) { Seccion(if (pesada) "Pesadas" else "Ligeras"); Text(if (pesada) "Apps completas: se abren aparte y pueden tener su propio icono." else "Cambian o amplían IceGloo.", color = LocalColores.current.suave, style = Letra.menor) } }
            items(suyas, Agregado::id) { e -> FilaExtension(x, e) { ficha = e.id } }
        }
        if (crea) {
            item { Seccion("Desarrollo", Iconos.Studio, Modifier.padding(top = 12.dp)) }
            item { Text(if (admin) "Crea la extensión, pruébala en Studio y publícala desde su menú." else "Crea la extensión, pruébala en Studio y mándala a revisar desde su menú.", color = LocalColores.current.suave, style = Letra.menor) }
            item { Boton("Crear extensión", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Nuevo, ocupado = x.ocupado) { creando = true } }
            items(x.envios, { "envio-" + it.id }) { e -> FilaEnvio(e) }
            items(x.todas.filter { it !in x.agregadas && (admin || it.dueno == x.yo) }, Agregado::id) { e -> FilaExtension(x, e) { ficha = e.id } }
        }
    }
    x.todas.firstOrNull { it.id == ficha }?.let { e -> HojaExtension(x, e, admin, { ficha = null }) { abrir(e) } }
    if (creando) Hoja({ creando = false }) {
        Seccion("Crear extensión", Iconos.Pieza)
        Text("Elige por dónde empezar. Se crea un proyecto en Studio con un ejemplo que ya funciona.", color = LocalColores.current.suave, style = Letra.cuerpo)
        AvisoLinea(x.aviso)
        Plantilla.entries.forEach { p -> Tarjeta(Modifier.fillMaxWidth(), alPulsar = { x.crear(p) { creando = false; abrirProyecto(it) } }) { Text(p.nombre, color = LocalColores.current.texto, style = Letra.fuerte); Text(p.detalle, color = LocalColores.current.suave, style = Letra.menor) } }
    }
}

/** Lo que se ha mandado a revisar. */
@Composable
private fun FilaEnvio(e: Envio) = Tarjeta(Modifier.fillMaxWidth()) {
    val c = LocalColores.current
    Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) { Text(e.name, Modifier.weight(1f), c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); if (e.status == "rechazado") Chapa("Rechazada", c.peligro) else Chapa("En revisión", c.ambar) }
    Text(if (e.status != "rechazado") "Saldrá en la Store cuando administración la apruebe." else if (e.nota.isBlank()) "Cámbiala en Studio y vuelve a mandarla." else "Motivo: ${e.nota}", color = c.suave, style = Letra.menor)
}

/** El icono que trae la extensión. El de un aspecto son sus propios colores. */
@Composable
fun IconoExtension(e: Agregado, tamano: Dp) {
    val c = LocalColores.current
    val dibujo = remember(e.icon) { Accesos.imagen(e)?.asImageBitmap() }
    if (dibujo != null) { Image(dibujo, null, Modifier.size(tamano).clip(Redondo), contentScale = ContentScale.Crop); return }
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
                Text(tipoExtension(e), color = c.suave, style = Letra.etiqueta, maxLines = 2)
            }
            when { !e.published -> Chapa("Retirada", c.peligro); e.id !in x.puestas -> {}; x.faltan(e).isNotEmpty() -> Chapa("Permiso nuevo", c.ambar); x.usado?.first == e.id -> Chapa("En uso", c.verde); else -> Chapa("Agregada") }
        }
    }
}
private fun tipoExtension(e: Agregado) = if (e.pesada) "Extensión pesada" else "Extensión ligera: " + listOfNotNull("aspecto".takeIf { e.theme != null }, "panel en Inicio".takeIf { e.panel != null }, "herramienta de Studio".takeIf { e.tool != null }).joinToString(", ")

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
    val contexto = LocalContext.current
    val puesta = e.id in x.puestas; val faltan = x.faltan(e); val lista = puesta && faltan.isEmpty()
    Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
        IconoExtension(e, 76.dp)
        Column(Modifier.weight(1f), Arrangement.spacedBy(4.dp)) { Text(e.name, color = c.texto, style = Letra.titulo); Text(tipoExtension(e) + if (e.version.isBlank()) "" else " · versión ${e.version}", color = c.suave, style = Letra.menor) }
    }
    if (e.description.isNotBlank()) Text(e.description, color = c.texto, style = Letra.cuerpo)
    AvisoLinea(x.aviso)
    val (internet, cuenta) = e.permissions.partition(::esInternet)
    if (e.section != null || e.panel != null || e.tool != null) Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(when { puesta && faltan.isNotEmpty() -> "Ahora pide algo más"; e.pesada -> "Te pedirá permiso para ver"; else -> "Podrá ver, sin cambiar nada" }, color = c.texto, style = Letra.fuerte)
        if (cuenta.isEmpty()) Linea(Iconos.Escudo, "Nada de tu cuenta.")
        // Una pesada pregunta al usarla; aquí se puede cambiar de idea.
        if (e.pesada && lista) cuenta.forEach { p -> Interruptor(p in x.puestas[e.id].orEmpty(), p.replaceFirstChar(Char::uppercase), detallePermiso(p), habilitado = !x.ocupado) { x.permitir(e, p, it) } }
        else cuenta.forEach { p -> Linea(Iconos.Ojo, detallePermiso(p), if (puesta && p in faltan) c.ambar else c.acento) }
        internet.forEach { p -> Linea(Iconos.Web, detallePermiso(p), if (puesta && p in faltan) c.ambar else c.acento) }
        if (internet.isEmpty()) Linea(Iconos.SinRed, "No se conecta a internet.", c.suave)
        else if (cuenta.isNotEmpty()) Linea(Iconos.Alerta, "Lo que le dejes ver podría salir de IceGloo hacia esos sitios.", c.ambar)
        if (e.pesada) Linea(Iconos.Persona, "Puede ofrecerte registrarte con tu cuenta. Nunca recibe tu correo ni tu contraseña.", c.suave)
        Linea(Iconos.Grupos, "Lo que publiques en su parte común lo ven sus demás usuarios, con tu nombre de usuario.", c.suave)
    }
    if (e.published) {
        if (!lista) Boton(if (puesta) "Permitir y continuar" else "Agregar", Modifier.fillMaxWidth(), icono = Iconos.Nuevo, ocupado = x.ocupado) { x.agregar(e) }
        else if (e.section != null) Boton("Abrir", Modifier.fillMaxWidth(), icono = Iconos.Jugar, ocupado = x.ocupado, alPulsar = abrir)
        if (lista && e.section != null) Boton("Descargar como app", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Descargar) { Accesos.crear(contexto, e)?.let(x::fallo) }
        if (lista && e.panel != null) Linea(Iconos.Inicio, "Su panel está en Inicio.", c.suave)
        if (lista && e.tool != null) Linea(Iconos.Studio, "Ábrela desde el menú de un proyecto de Studio.", c.suave)
        if (puesta && e.theme != null) Interruptor(x.usado?.first == e.id, "Usar su aspecto", "Solo en este móvil") { x.usarAspecto(e, it) }
    }
    if (puesta) Boton("Quitar", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Borrar) { preguntar(Pregunta("¿Quitar «${e.name}»?", if (e.section != null || e.panel != null || e.tool != null) "Se borra lo que hayas guardado en ella. Podrás volver a agregarla." else "Podrás volver a agregarla.", "Quitar") { x.quitar(e) }) }
    if ((admin || e.dueno == x.yo) && e.published) Boton("Retirar para todos", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Retirar) { preguntar(Pregunta("¿Retirar «${e.name}»?", "Deja de verse en la Store y de funcionar para todos. Vuelve al publicarla otra vez desde Studio.", "Retirar") { x.retirar(e) }) }
}
@Composable
private fun Linea(icono: androidx.compose.ui.graphics.vector.ImageVector, texto: String, color: androidx.compose.ui.graphics.Color = LocalColores.current.acento) = Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Icon(icono, null, Modifier.padding(top = 1.dp).size(18.dp), color); Text(texto, color = LocalColores.current.suave, style = Letra.menor) }
