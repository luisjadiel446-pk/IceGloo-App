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

@Composable
fun AdminPantalla(a: Admin) {
    val c = LocalColores.current; val abrir = LocalUriHandler.current; val contexto = LocalContext.current
    var busca by rememberSaveable { mutableStateOf("") }; var pregunta by remember { mutableStateOf<Pregunta?>(null) }; var peticion by remember { mutableStateOf<Peticion?>(null) }
    var porGuardar by remember { mutableStateOf<List<Apunte>?>(null) }
    val guardar = androidx.activity.compose.rememberLauncherForActivityResult(androidx.activity.result.contract.ActivityResultContracts.CreateDocument("text/csv")) { uri ->
        val filas = porGuardar; porGuardar = null
        if (uri != null && filas != null) a.hacer("Registro guardado.") { kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.IO) { contexto.contentResolver.openOutputStream(uri)!!.use { it.write(registroCsv(filas).encodeToByteArray()) } } }
    }
    LaunchedEffect(a) { a.cargar(callada = a.lista) }
    Pagina(a, "Administración", "Moderación de la Store, cuentas y registro.") {
        a.totales?.let { t -> item { Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp)) { listOf("Cuentas" to t.users, "Suspend." to t.suspended, "Public." to t.items, "Revisar" to t.pending).forEach { (n, v) -> Column(Modifier.weight(1f).clip(RedondoMenor).background(c.panel).border(1.dp, if (n == "Revisar" && v > 0) c.ambar.copy(alpha = .7f) else c.linea, RedondoMenor).padding(10.dp)) { Text(numero(v), color = c.texto, style = Letra.titulo, maxLines = 1); Text(n, color = c.suave, style = Letra.etiqueta, maxLines = 1) } } } } }
        item { Filtros(PestanaAdmin.entries.map { it.nombre }, a.pestana.ordinal) { busca = ""; a.ver(PestanaAdmin.entries[it]) } }
        if (a.pestana == PestanaAdmin.STORE || a.pestana == PestanaAdmin.CUENTAS) item { Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.Bottom) { val ya = { a.busca = busca.trim(); a.cargar(); Unit }; Campo(busca, { busca = it }, "Buscar", Modifier.weight(1f), if (a.pestana == PestanaAdmin.CUENTAS) "Correo o usuario" else "Título o autor", accion = ImeAction.Done, alTerminar = ya); Boton("Buscar", tono = Tono.BORDE, alPulsar = ya) } }
        when (a.pestana) {
            PestanaAdmin.REVISION, PestanaAdmin.STORE -> {
                if (a.articulos.isEmpty() && !a.cargando) item { Vacio(Iconos.Escudo, if (a.pestana == PestanaAdmin.REVISION) "Nada por revisar" else "Sin resultados", if (a.pestana == PestanaAdmin.REVISION) "Los APK y programas nuevos aparecerán aquí." else "Prueba con otra búsqueda.") }
                items(a.articulos, ArticuloAdmin::id) { x -> Tarjeta(Modifier.fillMaxWidth()) { Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) { Text(x.title, Modifier.weight(1f), c.texto, style = Letra.seccion, maxLines = 1, overflow = TextOverflow.Ellipsis); when { x.hidden -> Chapa("Retirada", c.peligro); x.review == "pendiente" -> Chapa("Por revisar", c.ambar); x.review == "rechazado" -> Chapa("Rechazada", c.peligro) } }
                    Text("${tipo(x.category)}${if (x.version.isBlank()) "" else " ${x.version}"} · @${x.owner.ifBlank { "?" }} · ${hace(momento(x.creado)).lowercase()}", color = c.suave, style = Letra.menor)
                    if (x.description.isNotBlank()) Text(x.description, color = c.texto, style = Letra.menor, maxLines = 4, overflow = TextOverflow.Ellipsis)
                    if (x.review == "pendiente") {
                        Text("IceGloo no analiza virus. Descárgalo y pruébalo antes de aprobar.", color = c.ambar, style = Letra.menor)
                        a.enlace(x)?.let { e -> Boton("Descargar para probar", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Descargar) { runCatching { abrir.openUri(e) } } }
                        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton("Aprobar", Modifier.weight(1f), icono = Iconos.Bien, activo = !a.ocupado) { pregunta = Pregunta("¿Aprobar «${x.title}»?", "Cualquiera podrá descargarla desde la Store.", "Aprobar", false) { a.revisar(x, true) } }; Boton("Rechazar", Modifier.weight(1f), Tono.PELIGRO, Iconos.Cerrar, activo = !a.ocupado) { peticion = Peticion("Rechazar «${x.title}»", "Motivo", "Rechazar", detalle = "Lo verá su autor.", lineas = 2) { if (it.length > 300) "Usa 300 letras como máximo." else { a.revisar(x, false, it); null } } } }
                    } else Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton(if (x.hidden) "Restaurar" else "Retirar", Modifier.weight(1f), Tono.BORDE, Iconos.Retirar) { pregunta = Pregunta(if (x.hidden) "¿Restaurar «${x.title}»?" else "¿Retirar «${x.title}»?", if (x.hidden) "Volverá a verse en la Store." else "Solo la verá su autor.", if (x.hidden) "Restaurar" else "Retirar", !x.hidden) { a.ocultar(x) } }; Boton("Borrar", Modifier.weight(1f), Tono.PELIGRO, Iconos.Borrar) { pregunta = Pregunta("¿Borrar «${x.title}»?", "Se borran también sus archivos. No se puede deshacer.", "Borrar") { a.borrar(x) } } }
                } } }
            }
            PestanaAdmin.CUENTAS -> items(a.cuentas, CuentaAdmin::id) { x -> Tarjeta(Modifier.fillMaxWidth(), relleno = 14.dp) { Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                Avatar(x.username, null, 38.dp); Column(Modifier.weight(1f)) { Text(x.username.ifBlank { "Sin nombre" }, color = c.texto, style = Letra.fuerte); Text(x.email, color = c.suave, style = Letra.menor, maxLines = 1, overflow = TextOverflow.Ellipsis) }
                if (x.suspended) Chapa("Suspendida", c.peligro)
                MenuPuntos("Opciones de ${x.username}", listOf(
                    Opcion("Enviar recuperación", Iconos.Correo) { pregunta = Pregunta("¿Enviar recuperación?", "${x.email} recibirá un correo para cambiar su contraseña.", "Enviar", false) { a.recuperar(x) } },
                    Opcion("Cambiar correo", Iconos.Editar) { peticion = Peticion("Cambiar correo", "Correo nuevo", "Cambiar", detalle = "Comprueba antes que es la misma persona: quien controle el correo nuevo tendrá la cuenta de ${x.email}.") { if (!correoValido(it)) "Escribe un correo válido." else { a.correo(x, it); null } } },
                    Opcion("Restablecer perfil", Iconos.Persona) { pregunta = Pregunta("¿Quitar su nombre y su foto?", x.email, "Restablecer") { a.restablecer(x) } },
                    Opcion(if (x.suspended) "Reactivar" else "Suspender", Iconos.Candado, !x.suspended) { pregunta = Pregunta(if (x.suspended) "¿Reactivar la cuenta?" else "¿Suspender la cuenta?", if (x.suspended) x.email else "${x.email} no podrá entrar y sus IA pierden el acceso.", if (x.suspended) "Reactivar" else "Suspender", !x.suspended) { a.suspender(x) } }))
            } } }
            PestanaAdmin.REGISTRO -> {
                item { Boton("Exportar a CSV", Modifier.fillMaxWidth(), Tono.BORDE, Iconos.Descargar, ocupado = a.ocupado) { a.exportar { porGuardar = it; guardar.launch("icegloo-registro-${LocalDate.now()}.csv") } } }
                items(a.registro) { x -> Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) { Box(Modifier.padding(top = 6.dp).size(8.dp).clip(androidx.compose.foundation.shape.CircleShape).background(c.acento)); Column { Text("admin${x.slot} · ${x.action}", color = c.texto, style = Letra.fuerte); if (x.target.isNotBlank()) Text(x.target, color = c.suave, style = Letra.menor); Text(hora(x.fecha), color = c.suave, style = Letra.etiqueta) } } }
            }
        }
    }
    Preguntar(pregunta) { pregunta = null }; Pedir(peticion) { peticion = null }
}

fun registroCsv(filas: List<Apunte>) = "\uFEFFfecha,administrador,accion,detalle\r\n" + filas.joinToString("") { listOf(it.fecha, "admin${it.slot}", it.action, it.target).joinToString(",", transform = ::casilla) + "\r\n" }
