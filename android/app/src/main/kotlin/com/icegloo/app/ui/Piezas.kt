package com.icegloo.app.ui

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.Spring
import androidx.compose.animation.core.animateDpAsState
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import coil3.compose.AsyncImage
import com.icegloo.app.R
import com.icegloo.app.logica.numero

val Redondo = RoundedCornerShape(14.dp)
val RedondoMenor = RoundedCornerShape(10.dp)

/** Fondo con rejilla fina y un halo cian arriba. Se dibuja una vez y se reutiliza. */
fun Modifier.fondoIceGloo(c: Colores, halo: Offset = Offset(.85f, 0f)) = background(c.fondo).drawWithCache {
    val paso = 32.dp.toPx()
    val rejilla = Path().apply {
        var x = paso; while (x < size.width) { moveTo(x, 0f); lineTo(x, size.height); x += paso }
        var y = paso; while (y < size.height) { moveTo(0f, y); lineTo(size.width, y); y += paso }
    }
    val luz = Brush.radialGradient(listOf(c.relleno.copy(alpha = .16f * c.brillo), Color.Transparent), Offset(size.width * halo.x, size.height * halo.y), size.maxDimension * .5f)
    val linea = Stroke(1f)
    onDrawBehind { drawPath(rejilla, c.rejilla, style = linea); drawRect(luz) }
}

/** Resplandor suave alrededor de una pieza redondeada. */
fun Modifier.resplandor(color: Color, fuerza: Float, radio: Dp = 14.dp, salida: Dp = 14.dp) = if (fuerza <= 0f) this else drawBehind {
    val capas = 6
    for (i in capas downTo 1) {
        val s = salida.toPx() * i / capas
        drawRoundRect(color.copy(alpha = fuerza * .07f), Offset(-s, -s), Size(size.width + s * 2, size.height + s * 2), CornerRadius(radio.toPx() + s))
    }
}

/** Tarjeta. Con [luz] lleva borde luminoso; si se puede pulsar, se ilumina al tocarla. */
@Composable
fun Tarjeta(modifier: Modifier = Modifier, luz: Boolean = false, relleno: Dp = 16.dp, alPulsar: (() -> Unit)? = null, contenido: @Composable ColumnScope.() -> Unit) {
    val c = LocalColores.current
    val toque = remember { MutableInteractionSource() }
    val pulsada by toque.collectIsPressedAsState()
    val brillo by animateFloatAsState(if (pulsada) 1f else if (luz) .7f else 0f, label = "brillo")
    val escala by animateFloatAsState(if (pulsada && LocalMovimiento.current) .985f else 1f, spring(stiffness = Spring.StiffnessMedium), label = "escala")
    Column(
        modifier
            .graphicsLayer { scaleX = escala; scaleY = escala }
            .resplandor(c.relleno, brillo * c.brillo)
            .clip(Redondo)
            .drawWithCache {
                val radio = CornerRadius(14.dp.toPx())
                val foco = Brush.radialGradient(listOf(c.relleno.copy(alpha = .22f), Color.Transparent), Offset(size.width * .15f, 0f), size.width.coerceAtLeast(1f))
                val borde = Brush.linearGradient(listOf(c.acento, c.acento.copy(alpha = .25f), c.acento.copy(alpha = .8f)), Offset.Zero, Offset(size.width, size.height))
                val trazo = Stroke(1.2.dp.toPx())
                onDrawBehind {
                    drawRect(c.panel)
                    drawRoundRect(c.linea, cornerRadius = radio, style = Stroke(2.dp.toPx()))
                    if (brillo > 0f) { drawRect(foco, alpha = brillo); drawRoundRect(borde, cornerRadius = radio, style = trazo, alpha = brillo) }
                }
            }
            .then(if (alPulsar != null) Modifier.clickable(toque, null, role = Role.Button, onClick = alPulsar) else Modifier)
            .padding(relleno),
        content = contenido,
    )
}

enum class Tono { PRINCIPAL, BORDE, PELIGRO }

@Composable
fun Boton(texto: String, modifier: Modifier = Modifier, tono: Tono = Tono.PRINCIPAL, icono: ImageVector? = null, imagen: Int? = null, activo: Boolean = true, ocupado: Boolean = false, alPulsar: () -> Unit) {
    val c = LocalColores.current
    val toque = remember { MutableInteractionSource() }
    val pulsado by toque.collectIsPressedAsState()
    val escala by animateFloatAsState(if (pulsado && LocalMovimiento.current) .97f else 1f, label = "escala")
    val frente = when (tono) { Tono.PRINCIPAL -> c.sobreRelleno; Tono.BORDE -> c.texto; Tono.PELIGRO -> c.peligro }
    val fondo = when (tono) { Tono.PRINCIPAL -> c.relleno; Tono.BORDE -> c.panelAlto; Tono.PELIGRO -> c.peligro.copy(alpha = .10f) }
    Row(
        modifier
            .graphicsLayer { scaleX = escala; scaleY = escala; alpha = if (activo || ocupado) 1f else .5f }
            .resplandor(c.relleno, if (tono == Tono.PRINCIPAL && activo) .8f * c.brillo else 0f, 10.dp, 10.dp)
            .clip(RedondoMenor).background(fondo)
            .then(if (tono == Tono.PRINCIPAL) Modifier else Modifier.border(1.dp, if (tono == Tono.PELIGRO) c.peligro.copy(alpha = .5f) else c.linea, RedondoMenor))
            .clickable(toque, null, activo && !ocupado, role = Role.Button, onClick = alPulsar)
            .heightIn(min = 48.dp).padding(horizontal = 16.dp, vertical = 10.dp),
        Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally), Alignment.CenterVertically,
    ) {
        if (ocupado) CircularProgressIndicator(Modifier.size(18.dp), frente, 2.dp)
        else if (icono != null) Icon(icono, null, Modifier.size(18.dp), frente)
        else if (imagen != null) Image(painterResource(imagen), null, Modifier.size(18.dp))
        Text(if (ocupado) "Un momento…" else texto, color = frente, style = Letra.fuerte, textAlign = TextAlign.Center)
    }
}

@Composable
fun BotonIcono(icono: ImageVector, descripcion: String, modifier: Modifier = Modifier, aviso: Boolean = false, alPulsar: () -> Unit) {
    val c = LocalColores.current
    Box(modifier.size(48.dp).clip(CircleShape).clickable(role = Role.Button, onClick = alPulsar), Alignment.Center) {
        Icon(icono, descripcion, Modifier.size(22.dp), c.texto)
        if (aviso) Box(Modifier.align(Alignment.TopEnd).padding(top = 12.dp, end = 12.dp).size(8.dp).clip(CircleShape).background(c.relleno))
    }
}

@Composable
fun Enlace(texto: String, modifier: Modifier = Modifier, alPulsar: () -> Unit) {
    Box(modifier.clip(RedondoMenor).clickable(role = Role.Button, onClick = alPulsar).heightIn(min = 44.dp).padding(horizontal = 6.dp), Alignment.Center) {
        Text(texto, color = LocalColores.current.acento, style = Letra.menor.copy(fontWeight = androidx.compose.ui.text.font.FontWeight.SemiBold))
    }
}

@Composable
fun Campo(
    valor: String, alCambiar: (String) -> Unit, etiqueta: String, modifier: Modifier = Modifier, pista: String = "", clave: Boolean = false,
    teclado: KeyboardType = KeyboardType.Text, accion: ImeAction = ImeAction.Next, alTerminar: (() -> Unit)? = null, lineas: Int = 1, estilo: TextStyle = Letra.cuerpo,
) {
    val c = LocalColores.current
    val toque = remember { MutableInteractionSource() }
    val dentro by toque.collectIsFocusedAsState()
    var visible by rememberSaveable { mutableStateOf(false) }
    val borde by animateColorAsState(if (dentro) c.acento else c.linea, label = "borde")
    Column(modifier, Arrangement.spacedBy(6.dp)) {
        Text(etiqueta, color = c.texto, style = Letra.menor, modifier = Modifier.clearAndSetSemantics { })
        BasicTextField(
            valor, alCambiar,
            Modifier.fillMaxWidth().semantics { contentDescription = etiqueta },
            textStyle = estilo.copy(color = c.texto), singleLine = lineas == 1, minLines = lineas, maxLines = if (lineas == 1) 1 else lineas + 3,
            keyboardOptions = KeyboardOptions(keyboardType = if (clave) KeyboardType.Password else teclado, imeAction = if (lineas > 1) ImeAction.Default else accion, autoCorrectEnabled = lineas > 1),
            keyboardActions = KeyboardActions(onDone = { alTerminar?.invoke() }, onGo = { alTerminar?.invoke() }),
            visualTransformation = if (clave && !visible) PasswordVisualTransformation() else VisualTransformation.None,
            interactionSource = toque, cursorBrush = SolidColor(c.acento),
        ) { campo ->
            Row(
                Modifier.resplandor(c.relleno, if (dentro) .5f * c.brillo else 0f, 10.dp, 6.dp).clip(RedondoMenor).background(c.campo).border(1.dp, borde, RedondoMenor)
                    .heightIn(min = 50.dp).padding(start = 14.dp, end = if (clave) 2.dp else 14.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Box(Modifier.weight(1f).padding(vertical = 13.dp)) {
                    if (valor.isEmpty()) Text(pista, color = c.suave, style = estilo)
                    campo()
                }
                if (clave) BotonIcono(if (visible) Iconos.OjoNo else Iconos.Ojo, if (visible) "Ocultar contraseña" else "Mostrar contraseña") { visible = !visible }
            }
        }
    }
}

/** Etiqueta pequeña con borde: «Team», «En línea»… */
@Composable
fun Chapa(texto: String, color: Color = LocalColores.current.acento, modifier: Modifier = Modifier) {
    Text(texto, modifier.clip(CircleShape).background(color.copy(alpha = .12f)).border(1.dp, color.copy(alpha = .45f), CircleShape).padding(horizontal = 9.dp, vertical = 3.dp), color, style = Letra.etiqueta, maxLines = 1)
}

data class Aviso(val texto: String, val error: Boolean = false)

@Composable
fun AvisoLinea(aviso: Aviso?, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    AnimatedVisibility(aviso != null, modifier) {
        val ultimo = remember { mutableStateOf(aviso) }.apply { if (aviso != null) value = aviso }.value ?: return@AnimatedVisibility
        val color = if (ultimo.error) c.peligro else c.acento
        Row(
            Modifier.fillMaxWidth().clip(RedondoMenor).background(color.copy(alpha = .10f)).border(1.dp, color.copy(alpha = .35f), RedondoMenor).padding(12.dp).semantics { liveRegion = LiveRegionMode.Polite },
            Arrangement.spacedBy(10.dp),
        ) {
            Icon(if (ultimo.error) Iconos.Alerta else Iconos.Info, null, Modifier.padding(top = 1.dp).size(17.dp), color)
            Text(ultimo.texto, color = c.texto, style = Letra.menor)
        }
    }
}

/** Número que cuenta hasta su valor al aparecer. */
@Composable
fun CifraAnimada(valor: Long, modifier: Modifier = Modifier) {
    val mueve = LocalMovimiento.current
    var visto by rememberSaveable { mutableLongStateOf(if (mueve) 0L else valor) }
    val avance = remember(valor) { Animatable(if (visto == valor || !mueve) 1f else 0f) }
    val desde = remember(valor) { visto }
    LaunchedEffect(valor) { avance.animateTo(1f, tween(700, easing = FastOutSlowInEasing)); visto = valor }
    val ahora = desde + ((valor - desde) * avance.value).toLong()
    Text(numero(ahora), modifier.semantics { contentDescription = numero(valor) }, LocalColores.current.texto, style = Letra.cifra)
}

/** Línea de actividad, que se dibuja de izquierda a derecha. */
@Composable
fun Grafica(valores: List<Int>, descripcion: String, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    val mueve = LocalMovimiento.current
    val avance = remember(valores) { Animatable(if (mueve) 0f else 1f) }
    LaunchedEffect(valores) { avance.animateTo(1f, tween(900, easing = FastOutSlowInEasing)) }
    Canvas(modifier.semantics { contentDescription = descripcion }) {
        if (valores.size < 2) return@Canvas
        val alto = valores.max().coerceAtLeast(1)
        val margen = 3.dp.toPx()
        fun punto(i: Int) = Offset(size.width * i / (valores.size - 1), size.height - margen - (size.height - margen * 2) * valores[i] / alto)
        val linea = Path().apply {
            moveTo(punto(0).x, punto(0).y)
            for (i in 1 until valores.size) { val a = punto(i - 1); val b = punto(i); val m = (a.x + b.x) / 2; cubicTo(m, a.y, m, b.y, b.x, b.y) }
        }
        val area = Path().apply { addPath(linea); lineTo(size.width, size.height); lineTo(0f, size.height); close() }
        clipRect(right = size.width * avance.value) {
            drawPath(area, Brush.verticalGradient(listOf(c.relleno.copy(alpha = .28f), Color.Transparent)))
            drawPath(linea, c.acento, style = Stroke(2.dp.toPx(), cap = StrokeCap.Round))
        }
    }
}

private fun androidx.compose.ui.graphics.drawscope.DrawScope.clipRect(right: Float, dibujo: androidx.compose.ui.graphics.drawscope.DrawScope.() -> Unit) {
    drawContext.canvas.save(); drawContext.canvas.clipRect(0f, 0f, right, size.height); dibujo(); drawContext.canvas.restore()
}

@Composable
fun Barra(parte: Float, modifier: Modifier = Modifier, color: Color = LocalColores.current.relleno) {
    val c = LocalColores.current
    val ancho by animateFloatAsState(parte.coerceIn(0f, 1f), tween(700), label = "barra")
    Box(modifier.fillMaxWidth().height(6.dp).clip(CircleShape).background(c.linea).drawBehind { drawRoundRect(color, size = Size(size.width * ancho, size.height), cornerRadius = CornerRadius(size.height)) })
}

@Composable
fun Interruptor(activo: Boolean, titulo: String, detalle: String, modifier: Modifier = Modifier, habilitado: Boolean = true, alCambiar: (Boolean) -> Unit) {
    val c = LocalColores.current
    val pista by animateColorAsState(if (activo) c.relleno else c.linea, label = "pista")
    val sitio by animateDpAsState(if (activo) 22.dp else 3.dp, label = "sitio")
    Row(modifier.fillMaxWidth().toggleable(activo, enabled = habilitado, role = Role.Switch, onValueChange = alCambiar).padding(vertical = 8.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) { Text(titulo, color = c.texto, style = Letra.fuerte); Text(detalle, color = c.suave, style = Letra.menor) }
        Box(Modifier.size(46.dp, 27.dp).clip(CircleShape).background(pista)) { Box(Modifier.offset(x = sitio, y = 3.dp).size(21.dp).clip(CircleShape).background(Color.White)) }
    }
}

/** Dos o tres opciones; la elegida se desliza. */
@Composable
fun Selector(opciones: List<String>, elegida: Int, modifier: Modifier = Modifier, alElegir: (Int) -> Unit) {
    val c = LocalColores.current
    BoxWithConstraints(modifier.fillMaxWidth().clip(RedondoMenor).background(c.campo).border(1.dp, c.linea, RedondoMenor).padding(4.dp)) {
        val ancho = maxWidth / opciones.size
        val sitio by animateDpAsState(ancho * elegida, spring(stiffness = Spring.StiffnessMediumLow), label = "sitio")
        Box(Modifier.matchParentSize()) { Box(Modifier.offset(x = sitio).width(ancho).fillMaxHeight().clip(RoundedCornerShape(7.dp)).background(c.relleno.copy(alpha = .16f)).border(1.dp, c.acento.copy(alpha = .6f), RoundedCornerShape(7.dp))) }
        Row {
            opciones.forEachIndexed { i, texto ->
                Box(Modifier.width(ancho).heightIn(min = 42.dp).selectable(i == elegida, role = Role.Tab) { alElegir(i) }.padding(6.dp), Alignment.Center) {
                    Text(texto, color = if (i == elegida) c.acento else c.suave, style = Letra.menor, textAlign = TextAlign.Center)
                }
            }
        }
    }
}

@Composable
fun Avatar(nombre: String, foto: String?, tamano: Dp = 36.dp, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    Box(modifier.size(tamano).clip(CircleShape).background(c.relleno.copy(alpha = .18f)).border(1.5.dp, c.acento.copy(alpha = .7f), CircleShape), Alignment.Center) {
        Text(nombre.take(1).uppercase().ifEmpty { "?" }, color = c.acento, style = if (tamano > 60.dp) Letra.cifra else Letra.fuerte)
        if (foto != null) AsyncImage(foto, null, Modifier.matchParentSize().clip(CircleShape), contentScale = ContentScale.Crop)
    }
}

@Composable
fun Marca(tamano: Dp = 34.dp) = Image(painterResource(R.drawable.marca), null, Modifier.size(tamano))

@Composable
fun Titular(titulo: String, detalle: String? = null, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    Column(modifier, Arrangement.spacedBy(4.dp)) {
        Text(titulo, Modifier.semantics { heading() }, c.texto, style = Letra.titulo)
        if (detalle != null) Text(detalle, color = c.suave, style = Letra.cuerpo)
    }
}

@Composable
fun Seccion(texto: String, icono: ImageVector? = null, modifier: Modifier = Modifier) {
    val c = LocalColores.current
    Row(modifier, Arrangement.spacedBy(9.dp), Alignment.CenterVertically) {
        if (icono != null) Icon(icono, null, Modifier.size(19.dp), c.suave)
        Text(texto, Modifier.semantics { heading() }, c.texto, style = Letra.seccion)
    }
}

@Composable
fun Raya() = Box(Modifier.fillMaxWidth().height(1.dp).background(LocalColores.current.linea))

data class Pestana(val nombre: String, val icono: ImageVector)

/** Barra inferior con un foco de luz que sigue a la sección abierta. */
@Composable
fun BarraFoco(pestanas: List<Pestana>, elegida: Int, alElegir: (Int) -> Unit) {
    val c = LocalColores.current
    val sitio by animateFloatAsState(elegida.toFloat(), spring(dampingRatio = .8f, stiffness = Spring.StiffnessMediumLow), label = "foco")
    Column(Modifier.background(c.panel)) {
        Raya()
        Row(
            Modifier.fillMaxWidth().drawBehind {
                val ancho = size.width / pestanas.size
                val centro = ancho * (sitio + .5f)
                val haz = Path().apply { moveTo(centro - ancho * .22f, 0f); lineTo(centro + ancho * .22f, 0f); lineTo(centro + ancho * .5f, size.height); lineTo(centro - ancho * .5f, size.height); close() }
                drawPath(haz, Brush.verticalGradient(listOf(c.relleno.copy(alpha = .26f), Color.Transparent)))
                drawRoundRect(c.acento, Offset(centro - ancho * .22f, -1.dp.toPx()), Size(ancho * .44f, 2.5.dp.toPx()), CornerRadius(4f))
            }.navigationBarsPadding(),
        ) {
            pestanas.forEachIndexed { i, p ->
                val color by animateColorAsState(if (i == elegida) c.acento else c.suave, label = "color")
                Column(
                    Modifier.weight(1f).selectable(i == elegida, remember { MutableInteractionSource() }, null, role = Role.Tab) { alElegir(i) }.heightIn(min = 60.dp).padding(vertical = 9.dp),
                    Arrangement.spacedBy(4.dp, Alignment.CenterVertically), Alignment.CenterHorizontally,
                ) {
                    Icon(p.icono, null, Modifier.size(22.dp), color)
                    Text(p.nombre, color = color, style = Letra.etiqueta, maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
            }
        }
    }
}
