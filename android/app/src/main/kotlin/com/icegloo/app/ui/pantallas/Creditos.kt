package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.AccionesCuenta
import com.icegloo.app.Cuenta
import com.icegloo.app.datos.Creditos
import com.icegloo.app.datos.Resumen
import com.icegloo.app.logica.*
import com.icegloo.app.ui.*
import kotlinx.coroutines.launch

private val Creditos.plan get() = if (pro) "Pro" else "Gratis"
@Composable private fun ChapaPlan(c: Creditos) = Chapa("Usuario ${c.plan}", if (c.pro) LocalColores.current.acento else LocalColores.current.suave)
/** Morado como en el diseño; ámbar cuando queda poco y rojo cuando no queda nada. */
@Composable private fun BarraCreditos(c: Creditos) { val k = LocalColores.current; val parte = if (c.limit <= 0) 0f else (c.left / c.limit).toFloat(); Barra(parte, color = if (parte <= 0f) k.peligro else if (parte < .1f) k.ambar else k.morado) }

@Composable
fun TarjetaCreditos(c: Creditos, abrir: () -> Unit) {
    val k = LocalColores.current
    Tarjeta(Modifier.fillMaxWidth(), alPulsar = abrir) {
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) { Text("Créditos", Modifier.weight(1f), k.texto, style = Letra.fuerte); ChapaPlan(c) }
        Row(Modifier.fillMaxWidth().padding(top = 8.dp, bottom = 8.dp)) { Text("Te quedan", Modifier.weight(1f), k.suave, style = Letra.menor); Text("${creditosTexto(c.left)} de ${numero(c.limit.toLong())}", color = k.texto, style = Letra.menor) }
        BarraCreditos(c)
        Text("Se renuevan el ${renueva(c)}", Modifier.padding(top = 8.dp), k.suave, style = Letra.etiqueta)
    }
}

/** Cuánto queda y para qué alcanza. */
@Composable
fun MisCreditos(c: Creditos) {
    val k = LocalColores.current
    Tarjeta(Modifier.fillMaxWidth(), luz = true) {
        Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) { Seccion("Tus créditos", Iconos.Planes, Modifier.weight(1f)); ChapaPlan(c) }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.Bottom) { Text(creditosTexto(c.left), color = k.texto, style = Letra.cifra); Text("de ${numero(c.limit.toLong())}", Modifier.padding(bottom = 4.dp), k.suave, style = Letra.cuerpo) }
            BarraCreditos(c)
            Text((if (c.left <= 0) "No te quedan. Vuelven a estar completos el " else "Vuelven a estar completos el ") + renueva(c) + ". Lo que no uses no se acumula.", color = k.suave, style = Letra.menor)
            Text("Te alcanza para", Modifier.padding(top = 4.dp), k.texto, style = Letra.fuerte)
            servicios(c).forEachIndexed { i, s ->
                if (i > 0) Raya()
                Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
                    Icon(when (s.clave) { "apk" -> Iconos.Movil; "windows" -> Iconos.Portatil; "ia" -> Iconos.Robot; else -> Iconos.Store }, null, Modifier.size(20.dp), k.acento)
                    Column(Modifier.weight(1f)) { Text(s.nombre, color = k.texto, style = Letra.fuerte); Text(s.precio, color = k.suave, style = Letra.menor); if (s.usos > 0) Text("${numero(s.usos.toLong())} este mes", color = k.suave, style = Letra.etiqueta) }
                    Column(horizontalAlignment = Alignment.End) { Text(numero(s.quedan), color = if (s.quedan == 0L) k.peligro else k.texto, style = Letra.seccion); Text(s.que, color = k.suave, style = Letra.etiqueta) }
                }
            }
            Text("Cada número es si lo gastas todo en eso. Si un APK o un programa falla, se devuelven. Studio, proyectos, grupos, extensiones y las IA por API no gastan créditos.", color = k.suave, style = Letra.menor)
        }
    }
}

/** Lo que sale al pulsar la foto. */
@Composable
fun MenuCuenta(cuenta: Cuenta?, resumen: Resumen?, acciones: AccionesCuenta, ir: (Ruta) -> Unit) {
    val k = LocalColores.current; var perfil by remember { mutableStateOf(false) }; val c = resumen?.creditos
    if (cuenta == null) { Text("Cargando tu cuenta…", color = k.suave, style = Letra.cuerpo); return }
    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
        Avatar(cuenta.nombre, cuenta.foto, 52.dp)
        Column(Modifier.weight(1f)) { Text(cuenta.nombre, color = k.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); Text(if (perfil) "@" + cuenta.perfil.username else cuenta.correo, color = k.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis) }
        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(5.dp)) { if (c != null) ChapaPlan(c); Chapa(if (cuenta.admin) "Administrador" else if (cuenta.dev) "Dev" else "Miembro", k.suave) }
    }
    if (perfil) {
        Text(cuenta.perfil.bio.ifBlank { "Aún no has escrito nada sobre ti." }, color = if (cuenta.perfil.bio.isBlank()) k.suave else k.texto, style = Letra.cuerpo)
        Text("Así te ve la gente de tus grupos. Tu correo no lo ve nadie.", color = k.suave, style = Letra.menor)
        Boton("Editar perfil", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Editar) { ir(Ruta.AJUSTES) }
        return
    }
    Raya()
    if (c != null) { Dato("Plan", c.plan); Dato("Créditos", "${creditosTexto(c.left)} de ${numero(c.limit.toLong())}"); BarraCreditos(c); Dato("Se renuevan", renueva(c)) }
    if (resumen != null) { Dato("Proyectos", numero(resumen.proyectos.size.toLong())); Dato("IA conectadas", numero(resumen.ias.size.toLong())) }
    Raya()
    Column { Ir("Ver perfil", Iconos.Persona) { perfil = true }; Ir("Configuración de cuenta", Iconos.Ajustes) { ir(Ruta.AJUSTES) }; Ir("Créditos y planes", Iconos.Planes) { ir(Ruta.PLANES) } }
    CerrarSesion(acciones)
}
@Composable private fun Dato(que: String, valor: String) = Row(Modifier.fillMaxWidth()) { Text(que, Modifier.weight(1f), LocalColores.current.suave, style = Letra.menor); Text(valor, color = LocalColores.current.texto, style = Letra.menor) }
@Composable private fun Ir(texto: String, icono: ImageVector, abrir: () -> Unit) = Row(Modifier.fillMaxWidth().clip(RedondoMenor).clickable(role = Role.Button, onClick = abrir).heightIn(min = 48.dp).padding(horizontal = 4.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) { Icon(icono, null, Modifier.size(20.dp), LocalColores.current.suave); Text(texto, color = LocalColores.current.texto, style = Letra.cuerpo) }

@Composable
fun CerrarSesion(acciones: AccionesCuenta) {
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }; var saliendo by remember { mutableStateOf(false) }; val ambito = rememberCoroutineScope()
    Boton("Cerrar sesión", Modifier.fillMaxWidth(), Tono.PELIGRO, Iconos.Salir, ocupado = saliendo) {
        saliendo = true
        ambito.launch { try { if (acciones.quedaSinSubir()) pregunta = Pregunta("¿Salir sin subir los cambios?", "Hay cambios que solo están en este móvil. Si sales ahora, se pierden.", "Salir", si = acciones::salir) else acciones.salir() } finally { saliendo = false } }
    }
    Preguntar(pregunta) { pregunta = null }
}
