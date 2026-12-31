package com.icegloo.app.ui.pantallas

import android.annotation.SuppressLint
import android.app.Activity
import android.content.Intent
import android.content.pm.ActivityInfo
import android.net.Uri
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
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.ui.*
import kotlinx.serialization.json.*
import java.io.ByteArrayInputStream

private const val SITIO = "visor.icegloo.invalid" // no existe en internet: lo sirve la propia app
private val TIPOS = mapOf("html" to "text/html", "js" to "text/javascript")

/** Ejecuta la página dentro de un marco aislado. La WebView no tiene acceso a la sesión, a los archivos ni al código de la app. */
@SuppressLint("SetJavaScriptEnabled")
fun crearVisor(contexto: android.content.Context, pagina: EnVisor, alCaer: () -> Unit) = WebView(contexto).apply {
    layoutParams = ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
    settings.apply { javaScriptEnabled = true; domStorageEnabled = true; allowFileAccess = false; allowContentAccess = false; mediaPlaybackRequiresUserGesture = false; setGeolocationEnabled(false); javaScriptCanOpenWindowsAutomatically = false }
    webChromeClient = WebChromeClient()
    webViewClient = object : WebViewClient() {
        private var abierta = false
        override fun shouldInterceptRequest(vista: WebView, peticion: WebResourceRequest): WebResourceResponse? {
            if (peticion.url.host != SITIO) return null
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
            vista.evaluateJavascript("abrir(" + buildJsonObject { put("id", pagina.id); put("entry", pagina.principal); putJsonObject("files") { pagina.archivos.forEach { (k, v) -> put(k, v) } } } + ")", null)
        }
        override fun onRenderProcessGone(vista: WebView, detalle: RenderProcessGoneDetail): Boolean { alCaer(); return true }
    }
    loadUrl("https://$SITIO/visor.html")
}

@Composable
fun MarcoWeb(pagina: EnVisor, modifier: Modifier = Modifier) {
    var caida by remember(pagina) { mutableStateOf(false) }
    if (caida) Box(modifier, Alignment.Center) { Text("La página usó demasiada memoria y se cerró.", color = LocalColores.current.suave, style = Letra.cuerpo) }
    else key(pagina) { AndroidView({ crearVisor(it, pagina) { caida = true } }, modifier, onRelease = { it.stopLoading(); it.destroy() }) }
}

/** Página a pantalla completa. */
@Composable
fun Visor(pagina: EnVisor, cerrar: () -> Unit) {
    BackHandler(onBack = cerrar)
    val actividad = LocalActivity.current
    val inmersiva = pagina.completa || pagina.orientacion != "any"
    DisposableEffect(pagina) {
        if (actividad != null && inmersiva) ponerInmersion(actividad, true, pagina.orientacion)
        onDispose { if (actividad != null && inmersiva) ponerInmersion(actividad, false, "any") }
    }
    Box(Modifier.fillMaxSize().background(Color.Black)) {
        MarcoWeb(pagina, Modifier.fillMaxSize().then(if (inmersiva) Modifier else Modifier.safeDrawingPadding()))
        Box(Modifier.align(Alignment.TopEnd).safeDrawingPadding().padding(8.dp).clip(CircleShape).background(Color.Black.copy(alpha = .55f))) { CompositionLocalProvider(LocalColores provides Oscuro) { BotonIcono(Iconos.Cerrar, "Cerrar la página", alPulsar = cerrar) } }
    }
}
private fun ponerInmersion(a: Activity, si: Boolean, orientacion: String) {
    a.requestedOrientation = when (orientacion) { "portrait" -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_PORTRAIT; "landscape" -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE; else -> ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED }
    WindowCompat.getInsetsController(a.window, a.window.decorView).apply {
        systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        if (si) hide(WindowInsetsCompat.Type.systemBars()) else show(WindowInsetsCompat.Type.systemBars())
    }
}
