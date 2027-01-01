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

const val DIRECCION_MCP = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/icegloo"
private const val ENTRAR = "Inicia sesión en IceGloo cuando te lo pida y elige los permisos."
private data class Guia(val nombre: String, val donde: String, val pasos: List<Pair<String, String?>>, val nota: String? = null, val abrir: String? = null, /** La IA recibe el nombre y la dirección ya puestos. */ val puesto: Boolean = false)
/** Abre en Claude la ventana de conector nuevo, con IceGloo ya escrito. Es el enlace que documenta Claude. */
private val CLAUDE = "https://claude.ai/customize/connectors?modal=add-custom-connector&connectorName=IceGloo&connectorUrl=" + java.net.URLEncoder.encode(DIRECCION_MCP, "UTF-8")
private const val PEGA = "Pega la dirección. Ya está copiada:"
private val GUIAS = listOf(
    Guia("Claude", "App y web", listOf("Toca «Conectar». Claude se abre con IceGloo ya escrito: confirma con «Add»." to null, ENTRAR to null, "En un chat, activa IceGloo desde el botón +." to null), "Si la ventana sale vacía, pega la dirección: ya está copiada. El plan gratis de Claude solo admite un conector propio.", CLAUDE, true),
    Guia("ChatGPT", "Web", listOf("En «Plugins», toca + y elige «Add custom MCP server»." to null, PEGA to DIRECCION_MCP, ENTRAR to null), "Según OpenAI, es para cuentas Business, Enterprise y Edu, y solo en la web.", "https://chatgpt.com/plugins"),
    Guia("Gemini", "Web", listOf("Abre Ajustes → «Connected Apps» y busca «Custom apps»." to null, PEGA to DIRECCION_MCP, ENTRAR to null), "Solo con cuenta personal, desde la web y, por ahora, con Gemini en inglés.", "https://gemini.google.com/apps"),
    Guia("Grok", "Web", listOf("Toca «New Connector» y elige «Custom»." to null, PEGA to DIRECCION_MCP, ENTRAR to null), "Suele pedir un plan de pago.", "https://grok.com/connectors"),
    Guia("Mistral", "Le Chat, web", listOf("Toca «Add Connector» y abre «Custom MCP Connector»." to null, PEGA to DIRECCION_MCP, "De nombre pon icegloo, sin espacios." to null, ENTRAR to null), null, "https://chat.mistral.ai/connections"),
    Guia("Perplexity", "Web", listOf("Elige «Add custom» → «Add MCP connector» y marca «Remote»." to null, PEGA to DIRECCION_MCP, ENTRAR to null), "Necesita un plan de pago.", "https://www.perplexity.ai/account/connectors"),
    Guia("Claude Code", "Terminal", listOf("Añade IceGloo:" to "claude mcp add --transport http --scope user icegloo $DIRECCION_MCP", "Abre Claude Code, escribe este comando y entra en icegloo:" to "/mcp", ENTRAR to null)),
    Guia("Gemini CLI", "Terminal", listOf("Añade IceGloo:" to "gemini mcp add --transport http --scope user icegloo $DIRECCION_MCP", "Abre Gemini CLI y escribe:" to "/mcp auth icegloo", ENTRAR to null)),
    Guia("Codex CLI", "Terminal", listOf("Añade IceGloo:" to "codex mcp add icegloo --url $DIRECCION_MCP", "Inicia sesión:" to "codex mcp login icegloo", ENTRAR to null)),
    Guia("Otra app", "Cursor y más", listOf("Busca «MCP» en los ajustes de tu app y añade un servidor remoto (Streamable HTTP, con OAuth)." to null, "Si pide la dirección:" to DIRECCION_MCP, "Si pide un archivo de configuración:" to "{\n  \"mcpServers\": {\n    \"icegloo\": { \"url\": \"$DIRECCION_MCP\" }\n  }\n}", ENTRAR to null)),
)
private val PROVEEDORES = listOf("gemini" to "Gemini", "openai" to "OpenAI", "anthropic" to "Anthropic", "openrouter" to "OpenRouter", "groq" to "Groq")
private val CLAVES = mapOf("gemini" to "https://aistudio.google.com/apikey", "openai" to "https://platform.openai.com/api-keys", "anthropic" to "https://console.anthropic.com/settings/keys", "openrouter" to "https://openrouter.ai/keys", "groq" to "https://console.groq.com/keys")

@Composable
fun ConectoresPantalla(k: Conectores) {
    val c = LocalColores.current; val abrir = LocalUriHandler.current
    var guia by remember { mutableStateOf<Guia?>(null) }; var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    var agregando by remember { mutableStateOf<String?>(null) }; var conectando by remember { mutableStateOf<Pair<String, String>?>(null) }
    val contexto = LocalContext.current
    val conectar = { g: Guia -> if (g.abrir != null) { contexto.copiar(DIRECCION_MCP); runCatching { abrir.openUri(g.abrir) }.onFailure { k.fallo("No se ha podido abrir el navegador.") } } }
    LaunchedEffect(k) { k.cargar(callada = k.lista) }
    Pagina(k, "Conectores", "Conecta tus IA y otros servicios.") {
        item { Seccion("Usa IceGloo desde tu IA", Iconos.Conectores) }
        item { Text("Toca tu IA y se abre donde se añade el conector.", color = c.suave, style = Letra.menor) }
        items(GUIAS.chunked(2)) { par -> Row(Modifier.height(IntrinsicSize.Min), Arrangement.spacedBy(12.dp)) { par.forEach { g -> Tarjeta(Modifier.weight(1f).fillMaxHeight(), relleno = 14.dp, alPulsar = { guia = g; conectar(g) }) { Text(g.nombre, color = c.texto, style = Letra.fuerte); Text(g.donde, color = c.suave, style = Letra.menor) } } } }
        item { Seccion("Apps con acceso a tu cuenta", Iconos.Llave, Modifier.padding(top = 8.dp)) }
        if (k.apps.isEmpty()) item { Text("Ninguna app tiene acceso.", color = c.suave, style = Letra.cuerpo) }
        items(k.apps, AppConectada::id) { a -> val nombre = a.nombre ?: "IA"; Tarjeta(Modifier.fillMaxWidth(), relleno = 14.dp) { Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) { Avatar(nombre, null, 38.dp); Column(Modifier.weight(1f)) { Text(nombre, color = c.texto, style = Letra.fuerte); Text("Puede " + listOfNotNull("leer", "escribir".takeIf { a.escribe }, "publicar".takeIf { a.publica }).joinToString(", ") + " · " + (a.usado?.let { "usada " + hace(momento(it)).lowercase() } ?: "sin usar"), color = c.suave, style = Letra.menor) }; Enlace("Quitar") { pregunta = Pregunta("¿Quitar el acceso a $nombre?", "Tendrás que volver a conectarla para usarla con IceGloo.", "Quitar") { k.revocar(a) } } } } }
        item { Seccion("IA con tu clave de API", Iconos.Robot, Modifier.padding(top = 8.dp)) }
        item { Text("Responden en el Chat IA. La clave se guarda cifrada en el servidor y el proveedor te cobra según su tarifa.", color = c.suave, style = Letra.menor) }
        items(k.ias, Agente::id) { a -> Tarjeta(Modifier.fillMaxWidth(), relleno = 14.dp) { Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) { Avatar(a.alias, null, 38.dp); Column(Modifier.weight(1f)) { Text(a.alias, color = c.texto, style = Letra.fuerte); Text(a.fallo ?: "${a.proveedor} · ${a.modelo}", color = if (a.fallo != null) c.peligro else c.suave, style = Letra.menor) }; Enlace("Quitar") { pregunta = Pregunta("¿Quitar «${a.alias}»?", "También se borra su clave.", "Quitar") { k.quitar(a) } } } } }
        item { Boton("Añadir una IA", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Nuevo) { k.modelos = emptyList(); k.aviso = null; agregando = "gemini" } }
        item { Seccion("Servidores MCP", Iconos.Web, Modifier.padding(top = 8.dp)) }
        if (k.conexiones == null) item { AvisoLinea(Aviso("El servidor de conexiones no responde ahora. Lo demás funciona.", true)) }
        else if (k.conexiones!!.isEmpty()) item { Text("No hay conexiones guardadas.", color = c.suave, style = Letra.cuerpo) }
        items(k.conexiones.orEmpty(), ConexionMcp::id) { x -> Tarjeta(Modifier.fillMaxWidth(), relleno = 14.dp) { Text(x.name, color = c.texto, style = Letra.fuerte); Text(x.url, color = c.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("${x.tools.size} herramientas · probada ${hace(momento(x.probada)).lowercase()}", color = c.suave, style = Letra.menor); Row { Enlace("Probar otra vez") { k.prueba = null; k.aviso = null; conectando = x.name to x.url }; Enlace("Eliminar") { pregunta = Pregunta("¿Eliminar «${x.name}»?", "Solo se borra de IceGloo.", "Eliminar") { k.borrar(x) } } } } }
        if (k.conexiones != null) item { Boton("Conectar un servidor", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Nuevo) { k.prueba = null; k.aviso = null; conectando = "" to "" } }
    }
    guia?.let { g -> Hoja({ guia = null }) {
        Seccion("Conectar ${g.nombre}")
        g.pasos.forEachIndexed { i, (texto, codigo) -> Column(verticalArrangement = Arrangement.spacedBy(8.dp)) { Text("${i + 1}. $texto", color = c.texto, style = Letra.cuerpo); if (codigo != null) Codigo(codigo) } }
        if (g.nota != null) Text(g.nota, color = c.suave, style = Letra.menor)
        if (g.abrir != null) Boton(if (g.puesto) "Conectar" else "Abrir ${g.nombre}", Modifier.fillMaxWidth(), icono = Iconos.Web) { conectar(g) }
    } }
    if (agregando != null) Hoja({ agregando = null }) { AgregarIA(k) { agregando = null } }
    conectando?.let { (nombre0, url0) -> Hoja({ conectando = null }) {
        var nombre by rememberSaveable { mutableStateOf(nombre0) }; var url by rememberSaveable { mutableStateOf(url0) }
        val bien = k.prueba?.takeIf { it.first == url.trim() }?.second
        Seccion("Conectar un servidor MCP", Iconos.Web); Text("Se prueba antes de guardar. Solo se leen sus herramientas.", color = c.suave, style = Letra.menor)
        Campo(nombre, { nombre = it.take(60) }, "Nombre"); Campo(url, { url = it }, "Dirección", pista = "https://…/mcp", teclado = KeyboardType.Uri, accion = ImeAction.Done)
        AvisoLinea(k.aviso?.takeIf { it.error })
        if (bien != null) { AvisoLinea(Aviso("${bien.nombre} ${bien.version} responde con ${bien.tools.size} herramientas.")); bien.tools.take(8).forEach { Text("• ${it.name}", color = c.suave, style = Letra.menor) } }
        Boton(if (bien == null) "Probar" else "Guardar", Modifier.fillMaxWidth(), activo = url.startsWith("https://"), ocupado = k.ocupado) { if (bien == null) k.probar(url) else k.guardar(nombre) { conectando = null } }
    } }
    Preguntar(pregunta) { pregunta = null }
}

@Composable
private fun AgregarIA(k: Conectores, cerrar: () -> Unit) {
    val c = LocalColores.current; val abrir = LocalUriHandler.current
    var proveedor by rememberSaveable { mutableStateOf("gemini") }; var nombre by rememberSaveable { mutableStateOf("") }
    // La clave no se guarda en el móvil, ni siquiera al girar la pantalla.
    var clave by remember { mutableStateOf("") }; var modelo by rememberSaveable { mutableStateOf<String?>(null) }; var escribe by rememberSaveable { mutableStateOf(false) }
    val olvidar = { k.modelos = emptyList(); modelo = null }
    Seccion("Añadir una IA", Iconos.Robot)
    Elegir("Proveedor", PROVEEDORES, proveedor) { proveedor = it; olvidar() }
    Campo(clave, { clave = it; olvidar() }, "Clave de API", clave = true, accion = ImeAction.Done)
    Enlace("Conseguir una clave") { runCatching { abrir.openUri(CLAVES.getValue(proveedor)) } }
    AvisoLinea(k.aviso?.takeIf { it.error })
    if (k.modelos.isEmpty()) Boton("Comprobar clave", Modifier.fillMaxWidth(), activo = clave.trim().length >= 10, ocupado = k.ocupado) { k.buscarModelos(proveedor, clave) }
    else {
        Elegir("Modelo", k.modelos.map { it to it }, modelo) { modelo = it }; Campo(nombre, { nombre = it.take(40) }, "Nombre en el chat", pista = "Gemini", accion = ImeAction.Done)
        Interruptor(escribe, "Puede cambiar archivos", "Del proyecto elegido en el Chat IA. Cada cambio queda en el historial.") { escribe = it }
        Boton("Añadir", Modifier.fillMaxWidth(), activo = modelo != null, ocupado = k.ocupado) { k.agregar(nombre, proveedor, clave, modelo!!, escribe, cerrar) }
    }
    Text("Se envía a tu servidor de IceGloo, que la guarda cifrada.", color = c.suave, style = Letra.menor)
}
