package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.*
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.*
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.icegloo.app.logica.Tinta
import com.icegloo.app.logica.colorear
import com.icegloo.app.ui.*

private val CODIGO = TextStyle(fontFamily = FontFamily.Monospace, fontSize = 13.sp, lineHeight = 20.sp)
private val SIMBOLOS = listOf("⇥", "<", ">", "/", "{", "}", "(", ")", "[", "]", "=", "\"", "'", ";", ":", ".", "#", "$", "&", "|", "!", "`")

/** Editor de código con números de línea y colores. El texto manda desde fuera cuando cambia [revision]. */
@Composable
fun Editor(nombre: String, texto: String, revision: Int, soloLeer: Boolean, alCambiar: (String) -> Unit, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    var valor by remember(nombre) { mutableStateOf(TextFieldValue(texto)) }
    LaunchedEffect(nombre, revision) { if (valor.text != texto) valor = valor.copy(text = texto, selection = TextRange(valor.selection.start.coerceAtMost(texto.length)), composition = null) }
    val poner = { nuevo: TextFieldValue -> val otro = nuevo.text != valor.text; valor = nuevo; if (otro) alCambiar(nuevo.text) }
    val pintor = remember(nombre, c) {
        VisualTransformation { t ->
            val tintas = colorear(t.text, nombre).map { AnnotatedString.Range(SpanStyle(when (it.tinta) { Tinta.COMENTARIO -> c.suave; Tinta.TEXTO -> c.verde; Tinta.PALABRA -> c.morado; Tinta.NUMERO -> c.ambar; Tinta.ETIQUETA -> c.acento; Tinta.ATRIBUTO -> c.ambar }), it.desde, it.hasta) }
            TransformedText(AnnotatedString(t.text, tintas), OffsetMapping.Identity)
        }
    }
    val lineas = remember(valor.text) { valor.text.count { it == '\n' } + 1 }
    Column(modifier) {
        BoxWithConstraints(Modifier.weight(1f).fillMaxWidth().background(c.campo)) {
            val alto = maxHeight; val ancho = maxWidth
            Row(Modifier.verticalScroll(rememberScrollState())) {
                Text(remember(lineas) { (1..lineas).joinToString("\n") }, Modifier.widthIn(min = 40.dp).heightIn(min = alto).background(c.panel).padding(start = 8.dp, end = 8.dp, top = 10.dp, bottom = 40.dp).clearAndSetSemantics { }, c.suave.copy(alpha = .7f), style = CODIGO, textAlign = TextAlign.End)
                BasicTextField(
                    valor, poner, Modifier.horizontalScroll(rememberScrollState()).widthIn(min = ancho - 40.dp).heightIn(min = alto).padding(start = 10.dp, end = 24.dp, top = 10.dp, bottom = 40.dp).semantics { contentDescription = "Código de $nombre" },
                    readOnly = soloLeer, textStyle = CODIGO.copy(color = c.texto), visualTransformation = pintor, cursorBrush = SolidColor(c.acento),
                    keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = KeyboardType.Ascii),
                )
            }
        }
        if (!soloLeer) Row(Modifier.fillMaxWidth().background(c.panel).horizontalScroll(rememberScrollState())) {
            SIMBOLOS.forEach { s ->
                val pone = if (s == "⇥") "  " else s
                Box(Modifier.clickable(role = Role.Button) { val r = valor.selection; poner(TextFieldValue(valor.text.replaceRange(r.min, r.max, pone), TextRange(r.min + pone.length))) }
                    .semantics { contentDescription = if (s == "⇥") "Sangrar" else "Escribir $s" }.size(42.dp), Alignment.Center) { Text(s, color = c.texto, style = CODIGO.copy(fontSize = 15.sp)) }
            }
        }
    }
}
