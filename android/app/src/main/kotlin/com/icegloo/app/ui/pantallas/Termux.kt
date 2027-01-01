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

private val PASOS = listOf(
    "Instala Node (si ya lo tienes, sáltalo):" to "pkg install nodejs-lts",
    "Instala IceGloo:" to "curl -fsSL https://raw.githubusercontent.com/luisjadiel446-pk/icegGoo/main/cli/instalar.sh | sh",
    "Inicia sesión:" to "icegloo login",
)
private val ATAJOS = listOf("icegloo list" to "Ver tus proyectos", "icegloo pull" to "Traer cambios", "icegloo status" to "Ver qué cambiaste", "icegloo push" to "Subir cambios", "icegloo chat" to "Leer el chat", "icegloo login --publicar" to "Permiso para publicar", "icegloo logout" to "Cerrar sesión")

@Composable
fun TermuxPantalla(t: Termux) {
    val c = LocalColores.current; val contexto = LocalContext.current
    var guia by rememberSaveable { mutableStateOf(false) }; var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    CadaTanto(4000, t) { if (!t.ocupado) t.cargar(callada = t.lista).join() }
    Pagina(t, "Termux", "Aprueba lo que tus IA quieren ejecutar en tu terminal.", recargar = false) {
        item { Tarjeta(Modifier.fillMaxWidth(), luz = t.abiertas.isNotEmpty()) { Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
            Icon(Iconos.Termux, null, Modifier.size(26.dp), if (t.abiertas.isEmpty()) c.suave else c.verde)
            Column(Modifier.weight(1f)) { Text(if (t.abiertas.isEmpty()) "Sin terminal abierta" else "Terminal conectada", color = c.texto, style = Letra.fuerte); Text(if (t.abiertas.isEmpty()) "Ábrela en Termux con «icegloo terminal --web»." else t.abiertas.joinToString { (n, aislada) -> n + if (aislada) " (aislada)" else "" }, color = c.suave, style = Letra.menor) }
            Enlace("Cómo conectar") { guia = true }
        } } }
        items(t.pendientes, ComandoTerminal::id) { x -> Tarjeta(Modifier.fillMaxWidth(), luz = true) { Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Chapa("Pide permiso", c.ambar)
            Text("${x.autor} quiere ejecutar en «${t.nombres[x.proyecto] ?: "proyecto"}»:", color = c.texto, style = Letra.cuerpo)
            Codigo(visible(x.command), copiar = false)
            if (x.decision != null) Text(if (x.decision == "aprobado") "Aprobado. Esperando a la terminal…" else "Rechazado. Esperando a la terminal…", color = c.suave, style = Letra.menor)
            else { Text("Léelo antes: puede hacer lo mismo que tú en esa terminal.", color = c.suave, style = Letra.menor)
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton("Aprobar", Modifier.weight(1f), icono = Iconos.Bien, activo = !t.ocupado) { t.decidir(x, true) }; Boton("Rechazar", Modifier.weight(1f), Tono.PELIGRO, Iconos.Cerrar, activo = !t.ocupado) { t.decidir(x, false) } } }
        } } }
        item { Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), Arrangement.spacedBy(8.dp)) { ATAJOS.forEach { (orden, que) -> Column(Modifier.clip(RedondoMenor).background(c.panel).border(1.dp, c.linea, RedondoMenor).clickable(role = Role.Button) { contexto.copiar(orden); t.aviso = Aviso("Copiado: $orden") }.padding(horizontal = 12.dp, vertical = 9.dp)) { Text(orden, color = c.texto, style = Letra.menor.copy(fontFamily = FontFamily.Monospace)); Text("$que · copiar", color = c.suave, style = Letra.etiqueta) } } } }
        item { Column(Modifier.fillMaxWidth().clip(Redondo).background(c.campo).border(1.dp, c.linea, Redondo).padding(14.dp), Arrangement.spacedBy(12.dp)) {
            if (t.hechos.isEmpty()) Text("Aquí saldrán los comandos que pidan tus IA.", color = c.suave, style = Letra.menor.copy(fontFamily = FontFamily.Monospace))
            t.hechos.forEach { x -> Column {
                Text("$ " + visible(x.command), color = c.acento, style = Letra.menor.copy(fontFamily = FontFamily.Monospace))
                // Salidas muy largas: se enseña el final, que es donde suele estar el resultado.
                x.output?.trimEnd()?.takeIf { it.isNotEmpty() }?.let { Text((if (it.length > 3000) "…" else "") + visible(it.takeLast(3000).replace("\t", "    ")), color = c.texto, style = Letra.menor.copy(fontFamily = FontFamily.Monospace)) }
                val (dice, color) = when (x.status) { "terminado" -> if (x.codigo == 0) "Terminado" to c.verde else "Terminó con el código ${x.codigo}" to c.peligro; "ejecutando" -> "Ejecutando…" to c.ambar; "rechazado" -> "Rechazado" to c.peligro; else -> "Caducó sin respuesta" to c.suave }
                Text("$dice · ${hora(x.creado)}", color = color, style = Letra.etiqueta)
            } }
        } }
        item { Tarjeta(Modifier.fillMaxWidth()) { Interruptor(t.automaticos, "Consultas sin preguntar", "Aprueba solo: pwd, ls, ls -l, ls -la, date, uptime, uname -a y df -h. Todo lo demás te lo sigue pidiendo.", habilitado = !t.ocupado) { si -> if (si) pregunta = Pregunta("¿Aprobar consultas sin preguntar?", "Tus IA podrán ver qué archivos hay en la carpeta del proyecto y datos básicos del sistema sin pedirte permiso. No pueden cambiar nada con esos comandos.", "Activar", false) { t.ponerAutomaticos(true) } else t.ponerAutomaticos(false) } } }
    }
    if (guia) Hoja({ guia = false }) {
        Seccion("Conecta tu terminal", Iconos.Termux); Text("Hazlo en Termux, en este móvil o en otro.", color = c.suave, style = Letra.menor)
        val proyecto = t.nombres.values.firstOrNull()
        val carpeta = proyecto?.replace(Regex("[^\\p{L}\\p{N} _.-]"), "")?.trimStart('.')?.trim()
        (PASOS + listOf("Descarga un proyecto:" to "icegloo clone " + (proyecto?.let(::entreComillas) ?: "NOMBRE"), "Entra en su carpeta:" to "cd " + (carpeta?.let(::entreComillas) ?: "CARPETA"), "Déjala abierta y aprueba desde aquí:" to "icegloo terminal --web", "Opcional, para que las IA solo vean el proyecto:" to "pkg install proot-distro && proot-distro install debian && icegloo terminal --web --aislar"))
            .forEachIndexed { i, (texto, orden) -> Column(verticalArrangement = Arrangement.spacedBy(6.dp)) { Text("${i + 1}. $texto", color = c.texto, style = Letra.cuerpo); Codigo(orden) } }
    }
    Preguntar(pregunta) { pregunta = null }
}

private data class Novedad(val version: String, val fecha: String, val cambios: List<String>)
private val NOVEDADES = listOf(
    Novedad("3.0 beta", "31 dic 2026", listOf("Extensiones ligeras: cambian los colores, ponen paneles en Inicio o suman herramientas a Studio.", "Extensiones pesadas: apps completas con su propio diseño. Puedes ponerles un icono y abrirlas fuera de IceGloo.", "Tú decides qué ve cada extensión, a qué sitios se conecta y si te registras en ella.", "App de Android nueva, escrita en Kotlin: ya no es la web por dentro.", "Diseño v2.5 en todas las secciones, con tema claro.", "Roles en los grupos: administrador, editor y lector.", "Crea programas de Windows desde Studio (cupo compartido: 1 de Windows o 2 APK cada 3 días).", "Los APK y programas se revisan antes de salir en la Store.", "Verificación en dos pasos y sesiones activas.", "Consultas de terminal sin preguntar (apagado por defecto).")),
    Novedad("2.0", "31 dic 2026", listOf("Diseño nuevo en toda la aplicación.", "Apps para Windows y Android.", "Pantallas de Inicio, Colaborar, Analíticas e Historial.", "Vista previa en vivo en Studio.", "Aprueba los comandos de tus IA desde la app (icegloo terminal --web).", "Si falla la conexión, Studio reintenta guardar.")),
    Novedad("1.3", "31 dic 2026", listOf("Crea un programa de Windows (.exe) de tu proyecto desde Studio.", "Cupo compartido cada 3 días: 1 de Windows o 2 APK de Android.")),
    Novedad("1.2", "30 dic 2026", listOf("Crea un APK de tu proyecto desde Studio (2 cada 3 días).")),
    Novedad("1.1", "30 dic 2026", listOf("La terminal ya no aísla por defecto (se activa con --aislar).", "Las IA pueden dejar servidores encendidos y apagarlos, con tu permiso.", "Sin límite de 2 minutos.")),
    Novedad("1.0", "30 dic 2026", listOf("Cuentas de administración protegidas.")),
    Novedad("0.9", "30 dic 2026", listOf("Secciones nuevas: Biblioteca, Grupos, Novedades y Cuenta.", "Nombre de usuario y foto de perfil.", "Cambio de correo y de clave.")),
    Novedad("0.8", "30 dic 2026", listOf("Conectores rediseñado, con atajos para conectar cada IA y la terminal.")),
    Novedad("0.7", "30 dic 2026", listOf("Las IA pueden pedir comandos en tu terminal; tú apruebas cada uno.")),
    Novedad("0.6", "29 dic 2026", listOf("El equipo de IA trabaja por proyecto.", "Studio nuevo con explorador, pestañas y chat.")),
    Novedad("0.5", "29 dic 2026", listOf("Guía para las IA.", "Borrar, renombrar y publicar APK desde los conectores y la terminal.")),
    Novedad("0.4", "28 dic 2026", listOf("Equipo de IA con memoria, tareas, historial y chat en tiempo real.", "IA por API.")),
    Novedad("0.3", "28 dic 2026", listOf("Chat y conector MCP propio con inicio de sesión.")),
    Novedad("0.2", "27 dic 2026", listOf("Visor completo, apartados en la Store y proyectos Team.")),
    Novedad("0.1", "27 dic 2026", listOf("Studio, Store y publicación de páginas.")),
)
@Composable
fun NovedadesPantalla() {
    val c = LocalColores.current
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item { Titular("Novedades", "Lo que ha ido cambiando en IceGloo.") }
        items(NOVEDADES) { n -> val ultima = n == NOVEDADES.first()
            Tarjeta(Modifier.fillMaxWidth(), luz = ultima) { Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) { Text("Versión ${n.version}", Modifier.weight(1f), c.texto, style = Letra.seccion); if (ultima) Chapa("Última") else Text(n.fecha, color = c.suave, style = Letra.etiqueta) }
                n.cambios.forEach { Row(horizontalArrangement = Arrangement.spacedBy(9.dp)) { Icon(Iconos.Bien, null, Modifier.padding(top = 3.dp).size(15.dp), c.acento); Text(it, color = c.texto, style = Letra.cuerpo) } }
            } }
        }
    }
}
