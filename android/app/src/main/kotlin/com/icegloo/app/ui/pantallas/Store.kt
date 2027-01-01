package com.icegloo.app.ui.pantallas

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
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
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import coil3.compose.AsyncImage
import com.icegloo.app.BuildConfig
import com.icegloo.app.datos.esDescarga
import com.icegloo.app.datos.Agregado
import com.icegloo.app.datos.Publicacion
import com.icegloo.app.logica.ES
import com.icegloo.app.logica.numero
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.Tienda
import com.icegloo.app.ui.*
import kotlinx.coroutines.launch

private val APARTADOS = listOf(null to "Todos", "web" to "Páginas", "juego" to "Juegos", "apk" to "APK", "windows" to "Windows", "extensiones" to "Extensiones", "mias" to "Mías")
fun tipo(categoria: String) = when (categoria) { "juego" -> "Juego"; "apk" -> "APK"; "windows" -> "Windows"; else -> "Página" }
private fun iconoTipo(categoria: String) = when (categoria) { "juego" -> Iconos.Juego; "apk" -> Iconos.Paquete; "windows" -> Iconos.Portatil; else -> Iconos.Web }
fun notaMedia(p: Publicacion) = if (p.votes == 0L) "Sin votos" else "★ " + String.format(ES, "%.1f", p.rating) + " (${numero(p.votes)})"

@Composable
fun Store(t: Tienda, x: Extensiones, admin: Boolean, ver: (EnVisor) -> Unit, pedida: String? = null, ensenada: () -> Unit = {}, abrirExtension: (Agregado) -> Unit) {
    val c = LocalColores.current
    val abrir = LocalUriHandler.current; val contexto = LocalContext.current; val ambito = rememberCoroutineScope()
    var apartado by rememberSaveable { mutableIntStateOf(0) }
    var clase by rememberSaveable { mutableIntStateOf(0) }
    var busca by rememberSaveable { mutableStateOf("") }
    var abierta by remember { mutableStateOf<String?>(null) }
    var extension by rememberSaveable { mutableStateOf<String?>(null) }
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    var apk by remember { mutableStateOf<Pair<String, ByteArray>?>(null) }
    LaunchedEffect(t) { t.cargar(callada = t.lista); x.cargar(callada = x.lista) }
    // Llega de un enlace compartido.
    LaunchedEffect(pedida) {
        if (pedida == null) return@LaunchedEffect
        if (t.todas.none { it.id == pedida }) t.cargar(callada = true).join()
        if (t.todas.any { it.id == pedida }) abierta = pedida else if (t.lista) t.fallo("Esa publicación ya no está en la Store.")
        ensenada()
    }
    val elegirApk = rememberLauncherForActivityResult(ActivityResultContracts.GetContent()) { uri -> if (uri != null) ambito.launch {
        val leido = leerArchivo(contexto, uri, 50 * 1024 * 1024)
        if (leido == null || !leido.first.endsWith(".apk", true)) t.fallo("Elige un archivo .apk de 50 MB como máximo.") else { t.aviso = null; apk = leido }
    } }
    val filtro = APARTADOS[apartado].first
    val vistas = t.todas.filter { (when (filtro) { null -> true; "mias" -> it.dueno == t.yo; else -> it.category == filtro }) && "${it.title} ${it.description}".contains(busca.trim(), true) }
    val extensiones = if (filtro != null && filtro != "extensiones") emptyList() else x.todas.filter { it.published && (filtro == null || clase == 0 || it.pesada == (clase == 2)) && "${it.name} ${it.description}".contains(busca.trim(), true) }
    val usar = { p: Publicacion -> if (esDescarga(p.category)) runCatching { abrir.openUri(t.enlaceApk(p)) } else t.abrir(p, ver) }
    Pagina(t, "Store", "Páginas, juegos y apps de la comunidad.") {
        item { Campo(busca, { busca = it }, "Buscar en la Store", pista = "Nombre o descripción", accion = ImeAction.Search) }
        item { Filtros(APARTADOS.map { it.second }, apartado) { apartado = it } }
        if (filtro == "apk" || filtro == "mias") item { Boton("Publicar un APK", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Subir) { elegirApk.launch("*/*") } }
        if (filtro == "extensiones") item { Selector(listOf("Todas", "Ligeras", "Pesadas"), clase) { clase = it } }
        if (filtro == "extensiones" && x.aviso?.error == true) item { AvisoLinea(x.aviso) }
        items(extensiones, { "e-" + it.id }) { e -> FilaExtension(x, e) { extension = e.id } }
        if (vistas.isEmpty() && extensiones.isEmpty()) item { Vacio(Iconos.Store, if (busca.isBlank()) "Aún no hay nada aquí" else "Nada coincide con «$busca»", if (busca.isBlank()) { if (filtro == "extensiones") "Las crean los desarrolladores de IceGloo. Vuelve pronto." else "Publica tu proyecto desde Studio." } else "Prueba con otra palabra.") }
        items(vistas, Publicacion::id) { p ->
            Tarjeta(Modifier.fillMaxWidth(), alPulsar = { abierta = p.id }) {
                Row(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically) {
                    IconoApp(p, t.imagen(p), 56.dp)
                    Column(Modifier.weight(1f), Arrangement.spacedBy(3.dp)) {
                        Text(p.title, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis)
                        if (p.description.isNotBlank()) Text(p.description, color = c.suave, style = Letra.menor, maxLines = 2, overflow = TextOverflow.Ellipsis)
                        Text("${tipo(p.category)} · ${notaMedia(p)} · ${numero(p.downloads)} usos", color = c.suave, style = Letra.etiqueta, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    }
                    if (p.review != "aprobado") ChapaRevision(p) else Box(Modifier.size(44.dp).clip(RedondoMenor).background(c.relleno.copy(alpha = .16f)).clickable(role = Role.Button) { usar(p) }.semantics { contentDescription = (if (esDescarga(p.category)) "Descargar " else "Abrir ") + p.title }, Alignment.Center) { Icon(if (p.category == "apk") Iconos.Descargar else Iconos.Jugar, null, Modifier.size(19.dp), c.acento) }
                }
            }
        }
    }
    x.todas.firstOrNull { it.id == extension }?.let { e -> HojaExtension(x, e, admin, { extension = null }) { abrirExtension(e) } }
    t.todas.firstOrNull { it.id == abierta }?.let { p -> Hoja({ abierta = null }) {
        DetalleStore(p, t.imagen(p), p.dueno == t.yo, t.ocupado, t.aviso, { usar(p) }, { runCatching { contexto.compartir("${p.title}\n${BuildConfig.WEB}#app=${p.id}") } }, { t.puntuar(p, it) }) { pregunta = Pregunta("¿Quitar «${p.title}» de la Store?", "Dejará de verse y se borran sus archivos publicados. Tu proyecto de Studio no se toca.", "Quitar") { abierta = null; t.retirar(p) } }
    } }
    apk?.let { (nombre, bytes) -> Hoja({ apk = null }) { Seccion("Publicar APK", Iconos.Paquete); FormularioStore(null, nombre.dropLast(4).take(60), true, t.ocupado, t.aviso) { ficha, icono -> t.subirApk(nombre, bytes, ficha, icono) { apk = null } } } }
    Preguntar(pregunta) { pregunta = null }
}

@Composable
fun ChapaRevision(p: Publicacion) { val c = LocalColores.current; if (p.review == "pendiente") Chapa("En revisión", c.ambar) else if (p.review == "rechazado") Chapa("Rechazado", c.peligro) }

@Composable
fun IconoApp(p: Publicacion, imagen: String?, tamano: Dp) {
    val c = LocalColores.current
    Box(Modifier.size(tamano).clip(Redondo).background(Brush.linearGradient(listOf(c.relleno.copy(alpha = .35f), c.morado.copy(alpha = .3f)))), Alignment.Center) {
        Icon(iconoTipo(p.category), null, Modifier.size(tamano * .45f), c.texto)
        if (imagen != null) AsyncImage(imagen, null, Modifier.matchParentSize(), contentScale = ContentScale.Crop)
    }
}

@Composable
fun ColumnScope.DetalleStore(p: Publicacion, imagen: String?, mia: Boolean, ocupado: Boolean, aviso: Aviso?, usar: () -> Unit, compartir: () -> Unit, puntuar: (Int) -> Unit, quitar: () -> Unit) {
    val c = LocalColores.current
    var estrellas by remember(p.id) { mutableIntStateOf(0) }
    Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
        IconoApp(p, imagen, 76.dp)
        Column(Modifier.weight(1f), Arrangement.spacedBy(4.dp)) { Text(p.title, color = c.texto, style = Letra.titulo); Text(listOfNotNull(tipo(p.category), p.version.takeIf { it.isNotBlank() }?.let { "versión $it" }).joinToString(" · "), color = c.suave, style = Letra.menor) }
    }
    Text("${notaMedia(p)} · ${numero(p.downloads)} usos", color = c.suave, style = Letra.menor)
    if (p.review != "aprobado") AvisoLinea(if (p.review == "pendiente") Aviso("Administración lo está revisando. De momento solo lo ves tú.") else Aviso("No se aprobó: ${p.nota}", true))
    if (p.description.isNotBlank()) Text(p.description, color = c.texto, style = Letra.cuerpo)
    AvisoLinea(aviso)
    if (esDescarga(p.category)) Text("Se descarga en el navegador${if (p.category == "windows") " y funciona en un PC con Windows, no en el móvil" else ""}. Es una app hecha por otra persona: instálala solo si te fías de su autor.", color = c.suave, style = Letra.menor)
    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton(if (esDescarga(p.category)) "Descargar" else "Abrir", Modifier.weight(1f), icono = if (esDescarga(p.category)) Iconos.Descargar else Iconos.Jugar, ocupado = ocupado, alPulsar = usar); if (!esDescarga(p.category)) Boton("Compartir", Modifier.weight(1f), Tono.BORDE, Iconos.Compartir, alPulsar = compartir) }
    if (p.review == "aprobado") Row(verticalAlignment = Alignment.CenterVertically) {
        Text("Tu nota", Modifier.weight(1f), c.texto, style = Letra.fuerte)
        for (n in 1..5) Box(Modifier.size(44.dp).clickable(!ocupado, role = Role.Button) { estrellas = n; puntuar(n) }.semantics { contentDescription = "$n de 5" }, Alignment.Center) { Text(if (n <= estrellas) "★" else "☆", color = if (n <= estrellas) c.ambar else c.suave, style = Letra.titulo) }
    }
    if (mia) Boton("Quitar de la Store", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Borrar, alPulsar = quitar)
}
