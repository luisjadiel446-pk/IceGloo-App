package com.icegloo.app.ui

import android.provider.Settings
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.text.selection.LocalTextSelectionColors
import androidx.compose.foundation.text.selection.TextSelectionColors
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.ExperimentalTextApi
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontVariation
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import com.icegloo.app.R
import com.icegloo.app.logica.Aspecto
import com.icegloo.app.logica.Paleta

/** Colores de la app. Para cambiar el aspecto, empieza por aquí. */
@Immutable
data class Colores(
    val fondo: Color, val panel: Color, val panelAlto: Color, val campo: Color, val linea: Color,
    val texto: Color, val suave: Color, val acento: Color, val relleno: Color, val sobreRelleno: Color,
    val rejilla: Color, val morado: Color, val verde: Color, val ambar: Color, val peligro: Color, val brillo: Float, val oscuro: Boolean,
)

val Oscuro = Colores(
    fondo = Color(0xFF08090B), panel = Color(0xFF121419), panelAlto = Color(0xFF1A1D24), campo = Color(0xFF0D0F13), linea = Color(0xFF262A33),
    texto = Color(0xFFF3F6FC), suave = Color(0xFF9AA3B2), acento = Color(0xFF45C2FB), relleno = Color(0xFF38BDF8), sobreRelleno = Color(0xFF04121C),
    rejilla = Color(0x0AFFFFFF), morado = Color(0xFFC49BFF), verde = Color(0xFF4ADE80), ambar = Color(0xFFF5B842), peligro = Color(0xFFFF7B8A), brillo = 1f, oscuro = true,
)
val Claro = Colores(
    fondo = Color(0xFFF3F6FA), panel = Color.White, panelAlto = Color(0xFFEEF2F7), campo = Color(0xFFF8FAFC), linea = Color(0xFFD5DDE7),
    texto = Color(0xFF101828), suave = Color(0xFF55606F), acento = Color(0xFF0369A1), relleno = Color(0xFF0284C7), sobreRelleno = Color.White,
    rejilla = Color(0x0A0F172A), morado = Color(0xFF6D3BBF), verde = Color(0xFF147A3D), ambar = Color(0xFF92600A), peligro = Color(0xFFC2334D), brillo = .45f, oscuro = false,
)

val LocalColores = staticCompositionLocalOf { Oscuro }
/** false si el sistema tiene quitadas las animaciones. */
val LocalMovimiento = staticCompositionLocalOf { true }

@OptIn(ExperimentalTextApi::class)
private fun inter(peso: FontWeight) = Font(R.font.inter, peso, variationSettings = FontVariation.Settings(FontVariation.weight(peso.weight)))
val Inter = FontFamily(inter(FontWeight.Normal), inter(FontWeight.Medium), inter(FontWeight.SemiBold), inter(FontWeight.Bold))

object Letra {
    private fun estilo(tamano: Int, alto: Int, peso: FontWeight, espacio: Double = 0.0) =
        TextStyle(fontFamily = Inter, fontSize = tamano.sp, lineHeight = alto.sp, fontWeight = peso, letterSpacing = espacio.sp)
    val portada = estilo(38, 44, FontWeight.Bold, -1.0)
    val titulo = estilo(25, 31, FontWeight.Bold, -.4)
    val cifra = estilo(28, 34, FontWeight.Bold, -.5)
    val seccion = estilo(17, 23, FontWeight.SemiBold, -.1)
    val fuerte = estilo(15, 21, FontWeight.SemiBold)
    val cuerpo = estilo(15, 22, FontWeight.Normal)
    val menor = estilo(13, 18, FontWeight.Normal)
    val etiqueta = estilo(12, 16, FontWeight.Medium)
}

/** Los colores de una extensión. Los de avisos y errores no cambian. */
fun Colores.con(p: Paleta?): Colores {
    fun n(clave: String) = Color(p!!.colores.getValue(clave))
    return if (p == null) this else copy(fondo = n("fondo"), panel = n("panel"), panelAlto = n("panelAlto"), campo = n("campo"), linea = n("linea"), texto = n("texto"), suave = n("suave"), acento = n("acento"), relleno = n("relleno"), sobreRelleno = n("sobreRelleno"), brillo = p.brillo)
}
/** Lo que recibe una extensión para parecerse a la app. */
fun Colores.paraWeb() = mapOf("fondo" to fondo, "panel" to panel, "panelAlto" to panelAlto, "campo" to campo, "linea" to linea, "texto" to texto, "suave" to suave, "acento" to acento, "relleno" to relleno, "sobreRelleno" to sobreRelleno).mapValues { (_, c) -> "#%06X".format(c.toArgb() and 0xFFFFFF) }

@Composable
fun TemaIceGloo(oscuro: Boolean = isSystemInDarkTheme(), aspecto: Aspecto? = null, contenido: @Composable () -> Unit) {
    val c = remember(oscuro, aspecto) { if (oscuro) Oscuro.con(aspecto?.oscuro) else Claro.con(aspecto?.claro) }
    val contexto = LocalContext.current
    val movimiento = remember { Settings.Global.getFloat(contexto.contentResolver, Settings.Global.ANIMATOR_DURATION_SCALE, 1f) > 0f }
    val base = if (oscuro) darkColorScheme() else lightColorScheme()
    MaterialTheme(
        colorScheme = base.copy(
            primary = c.relleno, onPrimary = c.sobreRelleno, background = c.fondo, onBackground = c.texto, surface = c.panel, onSurface = c.texto,
            surfaceContainerLow = c.panel, surfaceContainerHigh = c.panelAlto, onSurfaceVariant = c.suave, outline = c.linea, error = c.peligro,
        ),
        typography = Typography(bodyLarge = Letra.cuerpo, bodyMedium = Letra.cuerpo, labelLarge = Letra.fuerte),
    ) {
        CompositionLocalProvider(
            LocalColores provides c,
            LocalMovimiento provides movimiento,
            LocalTextSelectionColors provides TextSelectionColors(c.acento, c.acento.copy(alpha = .3f)),
            content = contenido,
        )
    }
}
