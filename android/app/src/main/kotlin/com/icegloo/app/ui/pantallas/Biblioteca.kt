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

private val DIA = DateTimeFormatter.ofPattern("d MMM", ES)

private data class PiezaWeb(val nombre: String, val html: String, val css: String)
private val PIEZAS = listOf(
    PiezaWeb("Botón con brillo", """<button class="brillo">Comenzar</button>""", """.brillo { padding: 12px 22px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: 700 16px system-ui; box-shadow: 0 0 22px #38bdf866; cursor: pointer; transition: transform .2s; }
.brillo:active { transform: translateY(-2px); }"""),
    PiezaWeb("Tarjeta con luz", """<div class="luz"><p>Mi tarjeta</p></div>""", """.luz { position: relative; overflow: hidden; padding: 2px; border-radius: 14px; background: #252a33; font: 16px system-ui; }
.luz::before { content: ""; position: absolute; inset: -100%; background: conic-gradient(#38bdf8, transparent 25% 75%, #38bdf8); animation: luz 6s linear infinite; }
.luz p { position: relative; margin: 0; padding: 18px 26px; border-radius: 12px; background: #14171c; color: #f3f6fc; }
@keyframes luz { to { transform: rotate(1turn); } }"""),
    PiezaWeb("Título que aparece", """<h1 class="aparece">Hola, mundo</h1>""", """.aparece { margin: 0; color: #38bdf8; font: 800 24px system-ui; animation: aparece 3s infinite alternate; }
@keyframes aparece { from { opacity: 0; filter: blur(10px); } 60%, to { opacity: 1; filter: none; } }"""),
    PiezaWeb("Cargando", """<div class="cargando"></div>""", """.cargando { width: 34px; height: 34px; border: 4px solid #252a33; border-top-color: #38bdf8; border-radius: 50%; animation: gira 1s linear infinite; }
@keyframes gira { to { transform: rotate(1turn); } }"""),
)

@Composable
fun BibliotecaPantalla(b: Biblioteca, ver: (EnVisor) -> Unit, abrirProyecto: (String) -> Unit, irAStore: () -> Unit, parte: Int = 0) {
    val c = LocalColores.current; val contexto = LocalContext.current
    var cual by rememberSaveable { mutableIntStateOf(parte) }
    LaunchedEffect(b) { b.cargar(callada = b.lista) }
    Pagina(b, "Biblioteca", "Cómo van tus publicaciones, tus cambios y piezas para copiar.") {
        item { Filtros(listOf("Analíticas", "Historial", "Piezas"), cual) { cual = it } }
        when (cual) {
            0 -> {
                val votos = b.mias.sumOf { it.votes }
                item { Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) { Cuenta("Usos en total", numero(b.mias.sumOf { it.downloads }), Modifier.weight(1f)); Cuenta("Últimos 30 días", numero(b.porDia.sumOf { it.second }), Modifier.weight(1f)) } }
                item { Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) { Cuenta("Publicaciones", numero(b.mias.size.toLong()), Modifier.weight(1f)); Cuenta("Nota media", if (votos == 0L) "—" else "★ " + String.format(ES, "%.1f", b.mias.sumOf { it.rating * it.votes } / votos), Modifier.weight(1f)) } }
                item { UsosPorDia(b.porDia) }
                item { Seccion("Tus publicaciones", modifier = Modifier.padding(top = 6.dp)) }
                if (b.mias.isEmpty()) item { Vacio(Iconos.Store, "Todavía no has publicado nada", "Abre un proyecto en Studio y elige «Publicar en la Store».") }
                items(b.mias.sortedByDescending { it.downloads }, Publicacion::id) { p -> Tarjeta(Modifier.fillMaxWidth(), alPulsar = irAStore) {
                    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) { IconoApp(p, b.imagen(p), 44.dp); Column(Modifier.weight(1f)) { Text(p.title, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("${tipo(p.category)} · ${notaMedia(p)}", color = c.suave, style = Letra.menor) }; ChapaRevision(p); Text(numero(p.downloads), color = c.texto, style = Letra.seccion) }
                    if (p.review == "rechazado") Text(p.nota, Modifier.padding(top = 8.dp), c.peligro, style = Letra.menor)
                } }
            }
            1 -> {
                if (b.versiones.isEmpty()) item { Vacio(Iconos.Historial, "Sin cambios guardados todavía", "Aquí saldrán los archivos que cambies tú, tu equipo o tus IA.") }
                items(b.versiones, Version::id) { v -> Row(Modifier.fillMaxWidth().clip(RedondoMenor).clickable(v.proyecto in b.proyectos, role = Role.Button) { abrirProyecto(v.proyecto) }.padding(vertical = 6.dp), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
                    Icon(if (v.ia) Iconos.Robot else Iconos.Editar, null, Modifier.size(20.dp), if (v.ia) c.morado else c.acento)
                    Column(Modifier.weight(1f)) { Text(v.path, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("${b.proyectos[v.proyecto] ?: "Proyecto"} · ${if (v.ia) "Una IA" else if (v.autor == b.yo) "Tú" else b.personas[v.autor]?.username ?: "Alguien"} · ${hace(momento(v.fecha))}", color = c.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis) }
                } }
            }
            else -> items(PIEZAS, PiezaWeb::nombre) { p ->
                val codigo = "<style>\n${p.css}\n</style>\n${p.html}\n"
                Tarjeta(Modifier.fillMaxWidth()) { Text(p.nombre, color = c.texto, style = Letra.fuerte); Codigo(p.html, Modifier.padding(vertical = 10.dp), copiar = false)
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton("Ver", Modifier.weight(1f), Tono.BORDE, Iconos.Jugar) { ver(EnVisor("pieza", mapOf("index.html" to "<!doctype html><meta name=viewport content=\"width=device-width\"><body style=\"margin:0;min-height:100vh;display:grid;place-items:center;background:#08090b\">$codigo"), "index.html")) }; Boton("Copiar", Modifier.weight(1f), icono = Iconos.Copiar) { contexto.copiar(codigo) } } }
            }
        }
    }
}

@Composable
private fun Cuenta(titulo: String, valor: String, modifier: Modifier) = Tarjeta(modifier, relleno = 14.dp) { Text(titulo, color = LocalColores.current.suave, style = Letra.menor); Text(valor, color = LocalColores.current.texto, style = Letra.cifra, maxLines = 1) }

/** Una barra por día. Al tocar una se lee su valor. */
@Composable
private fun UsosPorDia(dias: List<Pair<LocalDate, Long>>) {
    val c = LocalColores.current
    var elegido by remember(dias) { mutableStateOf<Int?>(null) }
    val alto = dias.maxOfOrNull { it.second }?.coerceAtLeast(1) ?: return
    fun dice(i: Int) = "${DIA.format(dias[i].first)}: ${numero(dias[i].second)} ${if (dias[i].second == 1L) "uso" else "usos"}"
    Tarjeta(Modifier.fillMaxWidth()) {
        Text("Usos por día", color = c.texto, style = Letra.fuerte)
        Text(elegido?.let(::dice) ?: if (dias.all { it.second == 0L }) "Sin usos en los últimos 30 días" else "Toca un día para ver sus usos", color = c.suave, style = Letra.menor)
        Row(Modifier.fillMaxWidth().height(120.dp).padding(top = 12.dp), Arrangement.spacedBy(2.dp), Alignment.Bottom) {
            dias.forEachIndexed { i, (_, n) -> Box(Modifier.weight(1f).fillMaxHeight().clickable(role = Role.Button) { elegido = i }.semantics { contentDescription = dice(i) }, Alignment.BottomCenter) { Box(Modifier.fillMaxWidth().fillMaxHeight((n.toFloat() / alto).coerceAtLeast(.02f)).clip(androidx.compose.foundation.shape.RoundedCornerShape(topStart = 4.dp, topEnd = 4.dp)).background(if (n == 0L) c.linea else if (elegido == null || elegido == i) c.relleno else c.relleno.copy(alpha = .4f))) } }
        }
        Row(Modifier.padding(top = 6.dp)) { Text(DIA.format(dias.first().first), Modifier.weight(1f), c.suave, style = Letra.etiqueta); Text("Hoy", color = c.suave, style = Letra.etiqueta) }
    }
}
