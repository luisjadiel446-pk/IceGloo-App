package com.icegloo.app.ui.pantallas

import android.annotation.SuppressLint
import android.app.Activity
import android.content.Intent
import android.content.pm.ActivityInfo
import android.net.Uri
import android.os.Handler
import android.os.Looper
import android.view.ViewGroup
import android.webkit.*
import androidx.activity.compose.BackHandler
import androidx.activity.compose.LocalActivity
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import com.icegloo.app.IceApp
import com.icegloo.app.datos.Bibliotecas
import com.icegloo.app.datos.Explicado
import com.icegloo.app.BuildConfig
import com.icegloo.app.logica.sitioPermitido
import com.icegloo.app.secciones.Consulta
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.Puente
import com.icegloo.app.secciones.explicar
import com.icegloo.app.ui.*
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.launch
import kotlinx.serialization.json.*
import java.io.ByteArrayInputStream

private const val SITIO = "visor.icegloo.invalid" // no existe en internet: lo sirve la propia app
private const val BIBLIOTECAS = "cdn.jsdelivr.net" // las que usa el propio visor
private val FOTOS = BuildConfig.SUPABASE_URL + "/storage/v1/object/public/avatars/"
private val TIPOS = mapOf("html" to "text/html", "js" to "text/javascript")

/** Ejecuta la página dentro de un marco aislado. La WebView no tiene acceso a la sesión, a los archivos ni al código de la app. */
@SuppressLint("SetJavaScriptEnabled")
fun crearVisor(contexto: android.content.Context, pagina: EnVisor, colores: Colores = Oscuro, ambito: CoroutineScope = MainScope(), alCaer: () -> Unit) = WebView(contexto).apply {
    layoutParams = ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
    settings.apply { javaScriptEnabled = true; domStorageEnabled = true; allowFileAccess = false; allowContentAccess = false; mediaPlaybackRequiresUserGesture = false; setGeolocationEnabled(false); javaScriptCanOpenWindowsAutomatically = false }
    webChromeClient = WebChromeClient()
    webViewClient = object : WebViewClient() {
        private var abierta = false
        /** Se guarda para que el canal siga vivo mientras la página esté abierta. */
        private var canal: WebMessagePort? = null
        override fun shouldInterceptRequest(vista: WebView, peticion: WebResourceRequest): WebResourceResponse? {
            if (peticion.url.host != SITIO) {
                // Lo que no está en la lista que aceptó la persona no llega a salir del móvil.
                val u = peticion.url; val sitios = pagina.puente?.sitios ?: listOf("*")
                val puede = "*" in sitios || u.scheme != "https" && u.scheme != "http" || sitioPermitido(u.host?.lowercase(), sitios + BIBLIOTECAS) && u.scheme == "https" || u.toString().startsWith(FOTOS)
                if (puede) return if (Bibliotecas.esBiblioteca(peticion.method, u.scheme, u.host)) biblioteca(contexto, peticion) else null
                return WebResourceResponse("text/plain", "utf-8", 403, "No permitido", emptyMap(), ByteArrayInputStream(ByteArray(0)))
            }
            val nombre = peticion.url.lastPathSegment.orEmpty()
            val datos = runCatching { contexto.assets.open("visor/$nombre") }.getOrNull() ?: return WebResourceResponse("text/plain", "utf-8", 404, "No existe", emptyMap(), ByteArrayInputStream(ByteArray(0)))
            return WebResourceResponse(TIPOS[nombre.substringAfterLast('.')] ?: "text/plain", "utf-8", datos)
        }
        override fun shouldOverrideUrlLoading(vista: WebView, peticion: WebResourceRequest): Boolean {
            val web = peticion.url.scheme == "https" || peticion.url.scheme == "http"
            if (!peticion.isForMainFrame) return !web
            // Un enlace hacia fuera se abre en el navegador, y solo si se ha tocado.
            if (web && peticion.hasGesture() && peticion.url.host != SITIO) runCatching { contexto.startActivity(Intent(Intent.ACTION_VIEW, peticion.url).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
            return true
        }
        override fun onPageFinished(vista: WebView, url: String) {
            if (abierta || Uri.parse(url).host != SITIO) return
            abierta = true
            val puente = pagina.puente
            fun abrir() = vista.evaluateJavascript("abrir(" + buildJsonObject {
                put("id", pagina.id); put("entry", pagina.principal); putJsonObject("files") { pagina.archivos.forEach { (k, v) -> put(k, v) } }
                if (puente != null) putJsonObject("extension") { put("oscuro", colores.oscuro); putJsonArray("internet") { puente.sitios.forEach { add(it) } }; put("fotos", FOTOS); putJsonObject("colores") { colores.paraWeb().forEach { (k, v) -> put(k, v) } } }
            } + ")", null)
            if (puente == null) { abrir(); return }
            // El canal se entrega antes de abrir la extensión: así ninguna página puede hacerse pasar por la app.
            val (mio, suyo) = vista.createWebMessageChannel()
            canal = mio
            mio.setWebMessageCallback(object : WebMessagePort.WebMessageCallback() {
                override fun onMessage(puerto: WebMessagePort, mensaje: WebMessage) {
                    val texto = mensaje.data ?: return
                    if (texto == "listo") abrir() else ambito.launch { responder(puente, texto)?.let { puerto.postMessage(WebMessage(it)) } }
                }
            }, Handler(Looper.getMainLooper()))
            vista.postWebMessage(WebMessage("puente", arrayOf(suyo)), Uri.parse("https://$SITIO"))
        }
        override fun onRenderProcessGone(vista: WebView, detalle: RenderProcessGoneDetail): Boolean { alCaer(); return true }
    }
    loadUrl("https://$SITIO/visor.html")
}

private fun biblioteca(contexto: android.content.Context, p: WebResourceRequest): WebResourceResponse? {
    val r = (contexto.applicationContext as? IceApp)?.bibliotecas?.pedir(p.url.toString(), p.requestHeaders.orEmpty()) ?: return null
    val tipo = r.body.contentType()
    return WebResourceResponse(tipo?.let { "${it.type}/${it.subtype}" } ?: "application/octet-stream", tipo?.charset()?.name(), r.code, r.message.ifBlank { "OK" }, r.headers.toMultimap().filterKeys { it !in setOf("content-encoding", "content-length", "transfer-encoding") }.mapValues { it.value.joinToString(", ") }, r.body.byteStream())
}

private const val MAXIMO_PEDIDO = 100_000
/** Contesta a una petición de una extensión. null si no se entiende. */
internal suspend fun responder(puente: Puente, texto: String): String? {
    if (texto.length > MAXIMO_PEDIDO * 3) return null
    val pide = runCatching { Json.parseToJsonElement(texto).jsonObject }.getOrNull() ?: return null
    val (bien, valor) = try {
        val datos = pide.getValue("data").jsonPrimitive.content
        if (datos.length > MAXIMO_PEDIDO) throw Explicado("Eso es demasiado grande para guardarlo.")
        true to puente.pedir(pide.getValue("what").jsonPrimitive.content, Json.parseToJsonElement(datos).jsonObject)
    } catch (e: CancellationException) { throw e } catch (e: Exception) { false to JsonPrimitive(explicar(e)) }
    return buildJsonObject { put("turn", pide["turn"] ?: JsonNull); put("n", pide["n"] ?: JsonNull); put("ok", bien); put("value", valor) }.toString()
}

/** Para avisar a la página de que se ha pulsado «atrás». */
class MandoVisor { internal var web: WebView? = null; fun volver() { web?.evaluateJavascript("volver()", null) } }

@Composable
fun MarcoWeb(pagina: EnVisor, modifier: Modifier = Modifier, mando: MandoVisor? = null) {
    var caida by remember(pagina) { mutableStateOf(false) }
    // Lo que una extensión pide se pregunta encima de ella, esté donde esté.
    var consulta by remember(pagina) { mutableStateOf<Pair<Consulta, CompletableDeferred<Boolean>>?>(null) }
    DisposableEffect(pagina) {
        pagina.puente?.preguntar = { c -> val r = CompletableDeferred<Boolean>(); consulta = c to r; try { r.await() } finally { consulta = null } }
        onDispose { pagina.puente?.preguntar = { false }; consulta?.second?.complete(false) }
    }
    consulta?.let { (c, r) -> Preguntar(Pregunta(c.titulo, c.detalle, c.boton, false, { r.complete(false) }) { r.complete(true) }) { consulta = null } }
    if (caida) Box(modifier, Alignment.Center) { Text("La página usó demasiada memoria y se cerró.", color = LocalColores.current.suave, style = Letra.cuerpo) }
    else key(pagina) { val c = LocalColores.current; val ambito = rememberCoroutineScope(); AndroidView({ crearVisor(it, pagina, c, ambito) { mando?.web = null; caida = true }.also { w -> mando?.web = w } }, modifier, onRelease = { mando?.web = null; it.stopLoading(); it.destroy() }) }
}

/** Página a pantalla completa. */
@Composable
fun Visor(pagina: EnVisor, cerrar: () -> Unit) {
    BackHandler(onBack = cerrar)
    SideEffect { pagina.puente?.cerrar = cerrar }
    val inmersiva = Inmersion(pagina)
    Box(Modifier.fillMaxSize().background(Color.Black)) {
        MarcoWeb(pagina, Modifier.fillMaxSize().then(if (inmersiva) Modifier else Modifier.safeDrawingPadding()))
        Box(Modifier.align(Alignment.TopEnd).safeDrawingPadding().padding(8.dp).clip(CircleShape).background(Color.Black.copy(alpha = .55f))) { CompositionLocalProvider(LocalColores provides Oscuro) { BotonIcono(Iconos.Cerrar, "Cerrar la página", alPulsar = cerrar) } }
    }
}
/** Esconde las barras del móvil si la página lo pide. Devuelve si lo pide. */
@Composable
internal fun Inmersion(pagina: EnVisor): Boolean {
    val actividad = LocalActivity.current
    val inmersiva = pagina.completa || pagina.orientacion != "any"
    DisposableEffect(pagina) {
        if (actividad != null && inmersiva) ponerInmersion(actividad, true, pagina.orientacion)
        onDispose { if (actividad != null && inmersiva) ponerInmersion(actividad, false, "any") }
    }
    return inmersiva
}
private fun ponerInmersion(a: Activity, si: Boolean, orientacion: String) {
    a.requestedOrientation = when (orientacion) { "portrait" -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_PORTRAIT; "landscape" -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE; else -> ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED }
    WindowCompat.getInsetsController(a.window, a.window.decorView).apply {
        systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        if (si) hide(WindowInsetsCompat.Type.systemBars()) else show(WindowInsetsCompat.Type.systemBars())
    }
}
