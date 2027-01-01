package com.icegloo.app.ui.pantallas

import android.app.ActivityManager
import android.app.Application
import android.content.Context
import android.content.Intent
import android.content.pm.ShortcutInfo
import android.content.pm.ShortcutManager
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.drawable.Icon
import android.net.Uri
import android.os.Bundle
import android.os.SystemClock
import android.util.Base64
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.Fase
import com.icegloo.app.MainActivity
import com.icegloo.app.Modelo
import com.icegloo.app.datos.Agregado
import com.icegloo.app.logica.Aspecto
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.explicar
import com.icegloo.app.ui.*
import kotlinx.coroutines.CancellationException

class ModeloExtension(app: Application) : Modelo(app) { override val entera get() = false }

/** Una extensión pesada, sola y sin nada de IceGloo alrededor. Cada una tiene su propia tarea, como si fuera otra app. */
class ExtensionActivity : ComponentActivity() {
    private val modelo by viewModels<ModeloExtension>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val id = intent.data?.schemeSpecificPart ?: return finish()
        setContent {
            TemaIceGloo(modelo.apariencia != com.icegloo.app.Apariencia.CLARO, null as Aspecto?) {
                val x = modelo.secciones?.extensiones
                when {
                    modelo.fase == Fase.CARGANDO -> Cargando()
                    modelo.fase != Fase.DENTRO || x == null -> Mensaje(if (modelo.fase == Fase.SIN_RED) "No hay conexión" else "Entra en IceGloo para usarla", "Esta extensión usa tu cuenta de IceGloo.", ::irAIceGloo)
                    else -> ExtensionSola(x, id, ::vestir, ::irAIceGloo) { finishAndRemoveTask() }
                }
            }
        }
    }
    /** Su nombre y su icono en la lista de apps recientes. */
    @Suppress("DEPRECATION")
    private fun vestir(e: Agregado) { title = e.name; setTaskDescription(ActivityManager.TaskDescription(e.name, Accesos.dibujo(e))) }
    private fun irAIceGloo() { startActivity(Intent(this, MainActivity::class.java)); finishAndRemoveTask() }

    companion object {
        private fun orden(c: Context, id: String) = Intent(Intent.ACTION_VIEW, Uri.fromParts("extension", id, null), c, ExtensionActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_DOCUMENT or Intent.FLAG_ACTIVITY_NEW_TASK)
        fun abrir(c: Context, e: Agregado) = c.startActivity(orden(c, e.id))
        fun paraAcceso(c: Context, id: String) = orden(c, id)
    }
}

@Composable
private fun Mensaje(titulo: String, detalle: String, irAIceGloo: () -> Unit) {
    val c = LocalColores.current
    Column(Modifier.fillMaxSize().fondoIceGloo(c).safeDrawingPadding().padding(32.dp), Arrangement.spacedBy(12.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) {
        Text(titulo, color = c.texto, style = Letra.titulo, textAlign = TextAlign.Center); Text(detalle, color = c.suave, style = Letra.cuerpo, textAlign = TextAlign.Center)
        Boton("Abrir IceGloo", Modifier.padding(top = 8.dp), alPulsar = irAIceGloo)
    }
}

@Composable
fun ExtensionSola(x: Extensiones, id: String, vestir: (Agregado) -> Unit, irAIceGloo: () -> Unit, cerrar: () -> Unit) {
    var pagina by remember(x) { mutableStateOf<EnVisor?>(null) }
    var fallo by remember(x) { mutableStateOf<Pair<String, String>?>(null) }
    LaunchedEffect(x) {
        x.cargar().join()
        val e = x.agregadas.firstOrNull { it.id == id && it.section != null }
        if (e == null) { fallo = x.aviso?.let { "No se ha podido abrir" to it.texto } ?: ("Ya no tienes esta extensión" to "La quitaste o la han retirado. Búscala en la Store."); return@LaunchedEffect }
        vestir(e)
        if (x.faltan(e).isNotEmpty()) { fallo = "«${e.name}» pide permisos nuevos" to "Ábrela desde Extensiones para verlos y aceptarlos."; return@LaunchedEffect }
        try { pagina = x.pagina(e, e.section!!).also { it.puente!!.cerrar = cerrar } }
        catch (falla: CancellationException) { throw falla } catch (falla: Exception) { fallo = "No se ha podido abrir" to explicar(falla) }
    }
    val p = pagina; val f = fallo
    if (p != null) {
        // «Atrás» lo decide primero la extensión. Si no responde, el segundo toque cierra.
        val mando = remember(p) { MandoVisor() }; var ultimo by remember(p) { mutableLongStateOf(0L) }
        BackHandler { val ahora = SystemClock.uptimeMillis(); if (mando.web == null || ahora - ultimo < 1500) cerrar() else { ultimo = ahora; mando.volver() } }
        Inmersion(p)
        MarcoWeb(p, Modifier.fillMaxSize().background(LocalColores.current.fondo).then(if (p.completa) Modifier else Modifier.safeDrawingPadding()), mando)
    } else if (f != null) Mensaje(f.first, f.second, irAIceGloo) else Cargando()
}

/** Los paneles que las extensiones ligeras ponen en Inicio. */
fun LazyListScope.paneles(x: Extensiones) = items(x.conPanel, { "panel-" + it.id }) { e ->
    val c = LocalColores.current
    var pagina by remember(e) { mutableStateOf<EnVisor?>(null) }; var fallo by remember(e) { mutableStateOf<String?>(null) }
    LaunchedEffect(e) { try { pagina = x.pagina(e, e.panel!!) } catch (falla: CancellationException) { throw falla } catch (falla: Exception) { fallo = explicar(falla) } }
    Tarjeta(Modifier.fillMaxWidth(), relleno = 0.dp) {
        Row(Modifier.padding(start = 14.dp, top = 10.dp, end = 14.dp, bottom = 8.dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) { IconoExtension(e, 24.dp); Text(e.name, Modifier.weight(1f), c.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis) }
        Box(Modifier.fillMaxWidth().height(e.alto.dp), Alignment.Center) {
            pagina?.let { MarcoWeb(it, Modifier.fillMaxSize()) } ?: Text(fallo ?: "Abriendo…", color = c.suave, style = Letra.menor)
        }
    }
}

/** Los iconos de extensiones en la pantalla de inicio del móvil. */
object Accesos {
    private const val LADO = 432
    private fun icono(e: Agregado): Bitmap? = e.icon?.let { runCatching { Base64.decode(it.substringAfter(','), Base64.DEFAULT).let { b -> BitmapFactory.decodeByteArray(b, 0, b.size) } }.getOrNull() }
    fun imagen(e: Agregado) = icono(e)
    /** Solo se ven los 288 puntos del centro: el resto lo recorta cada móvil con su forma. */
    fun dibujo(e: Agregado): Bitmap {
        val b = Bitmap.createBitmap(LADO, LADO, Bitmap.Config.ARGB_8888); val l = Canvas(b); val suyo = icono(e); val m = LADO / 6f
        if (suyo != null) { l.drawColor(suyo.getPixel(suyo.width / 2, 1).let { if (it ushr 24 == 255) it else 0xFFFFFFFF.toInt() }); l.drawBitmap(suyo, null, RectF(m, m, LADO - m, LADO - m), Paint(Paint.FILTER_BITMAP_FLAG)) }
        else {
            l.drawPaint(Paint().apply { shader = LinearGradient(0f, 0f, LADO.toFloat(), LADO.toFloat(), 0xFF8B5CF6.toInt(), 0xFF0284C7.toInt(), Shader.TileMode.CLAMP) })
            val t = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0xFFFFFFFF.toInt(); textSize = LADO * .36f; textAlign = Paint.Align.CENTER; isFakeBoldText = true }
            val letra = e.name.trim(); l.drawText(letra.substring(0, letra.offsetByCodePoints(0, 1)).uppercase(), LADO / 2f, LADO / 2f - (t.ascent() + t.descent()) / 2, t)
        }
        return b
    }
    private fun ficha(c: Context, e: Agregado) = ShortcutInfo.Builder(c, e.id).setShortLabel(e.name).setIcon(Icon.createWithAdaptiveBitmap(dibujo(e))).setIntent(ExtensionActivity.paraAcceso(c, e.id)).build()
    private fun gestor(c: Context) = c.getSystemService(ShortcutManager::class.java)

    /** Devuelve por qué no se ha podido, o null si el móvil ya está preguntando dónde ponerlo. */
    fun crear(c: Context, e: Agregado): String? {
        val g = gestor(c)
        return try { when {
            g == null || !g.isRequestPinShortcutSupported -> "La pantalla de inicio de este móvil no admite iconos nuevos desde una app."
            g.pinnedShortcuts.any { it.id == e.id && it.isEnabled } -> "Ya tienes su icono en la pantalla de inicio."
            else -> { g.enableShortcuts(listOf(e.id)); if (g.requestPinShortcut(ficha(c, e), null)) null else "No se ha podido crear el icono." }
        } } catch (_: IllegalStateException) { "No se ha podido crear el icono." }
    }
    /** El icono sigue a su extensión: cambia de nombre y de dibujo con ella, y se apaga si se quita. */
    fun alDia(c: Context, x: Extensiones) {
        val g = gestor(c) ?: return
        runCatching {
            val puestos = g.pinnedShortcuts.map { it.id }.toSet(); if (puestos.isEmpty()) return
            val vivas = x.agregadas.filter { it.section != null && it.id in puestos }; val sobran = puestos - vivas.map { it.id }.toSet()
            if (sobran.isNotEmpty()) g.disableShortcuts(sobran.toList(), "Ya no tienes esta extensión en IceGloo.")
            if (vivas.isNotEmpty()) { g.enableShortcuts(vivas.map { it.id }); g.updateShortcuts(vivas.map { ficha(c, it) }) }
        }
    }
}
