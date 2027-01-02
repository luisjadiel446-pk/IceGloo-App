package com.icegloo.app.ui.pantallas

import android.graphics.Bitmap
import android.net.Uri
import android.provider.OpenableColumns
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import com.icegloo.app.recortarFoto
import com.icegloo.app.secciones.EnVisor
import com.icegloo.app.secciones.Estado
import com.icegloo.app.secciones.Extensiones
import com.icegloo.app.secciones.PuentePrueba
import com.icegloo.app.secciones.explicar
import com.icegloo.app.secciones.Taller
import com.icegloo.app.ui.*
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

private enum class HojaStudio { ARCHIVOS, PROYECTOS, HISTORIAL, PUBLICAR, APK }

@Composable
fun Studio(t: Taller, todas: Extensiones, admin: Boolean, crea: Boolean, ver: (EnVisor) -> Unit, colaborar: () -> Unit) {
    val c = LocalColores.current
    val contexto = LocalContext.current; val ambito = rememberCoroutineScope()
    var hoja by rememberSaveable { mutableStateOf<HojaStudio?>(null) }
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    var peticion by remember { mutableStateOf<Peticion?>(null) }
    LaunchedEffect(t) { t.cargar(callada = t.lista) }
    CadaTanto(5000, t, alPrincipio = false) { t.mirar() }
    val importar = rememberLauncherForActivityResult(ActivityResultContracts.GetMultipleContents()) { lista -> ambito.launch { lista.forEach { uri -> traer(contexto, uri, t) { pregunta = it } } } }
    val nuevoProyecto = { equipo: Boolean, copia: Boolean -> peticion = Peticion(if (copia) "Duplicar proyecto" else if (equipo) "Proyecto Team" else "Proyecto nuevo", "Nombre", "Crear", when { copia -> "Copia de ${t.contenido.nombre}".take(80); equipo -> "Proyecto en equipo"; else -> "Mi sitio nuevo" }, if (equipo) "Podrás invitar a otras personas por su correo." else null) { hoja = null; t.crear(it, equipo, copia); null } }

    // Una extensión se prueba con datos inventados; con un aspecto se pinta la app de verdad.
    val extensiones = todas.takeIf { crea && t.esExtension && t.mio }
    val probar = { id: String ->
        val e = if (extensiones == null) null else runCatching { leerExtension(t.contenido.archivos) }.onFailure { t.fallo(explicar(it)) }.getOrNull()
        when { extensiones == null -> archivoPrincipal(t.contenido)?.let { ver(EnVisor("proyecto-$id", t.contenido.archivos, it)) }
            e == null -> {}
            e.pagina != null -> ver(EnVisor("proyecto-$id", t.contenido.archivos, e.pagina!!, puente = PuentePrueba(e, id to t.contenido)))
            else -> extensiones.probando = if (extensiones.probando == null) e.aspecto else null }
        Unit
    }
    val p = t.abierto
    if (p == null) {
        Pagina(t, "Studio", "Crea páginas y juegos desde el móvil.") { item { Vacio(Iconos.Studio, "Todavía no tienes proyectos", "Empieza con una página de ejemplo lista para editar.") { Boton("Crear proyecto", icono = Iconos.Nuevo, ocupado = t.ocupado) { nuevoProyecto(false, false) } } } }
    } else Column(Modifier.fillMaxSize()) {
        Row(Modifier.fillMaxWidth().background(c.panel).padding(start = 6.dp), verticalAlignment = Alignment.CenterVertically) {
            BotonIcono(Iconos.Carpeta, "Archivos") { hoja = HojaStudio.ARCHIVOS }
            Column(Modifier.weight(1f).clip(RedondoMenor).clickable(role = Role.Button, onClickLabel = "Cambiar de proyecto") { hoja = HojaStudio.PROYECTOS }.padding(horizontal = 6.dp, vertical = 7.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) { Text(t.contenido.nombre, Modifier.weight(1f, fill = false), c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Icon(Iconos.Abajo, null, Modifier.padding(start = 4.dp).size(16.dp), c.suave) }
                Text(t.estado.texto, color = when (t.estado) { Estado.GUARDADO -> c.verde; Estado.LOCAL -> c.ambar; Estado.PENDIENTE, Estado.GUARDANDO -> c.suave; else -> c.peligro }, style = Letra.etiqueta, maxLines = 1)
            }
            Row(Modifier.clip(RedondoMenor).background(c.relleno).clickable(role = Role.Button) { probar(p.id) }.heightIn(min = 40.dp).padding(horizontal = 14.dp), Arrangement.spacedBy(6.dp), Alignment.CenterVertically) { Icon(Iconos.Jugar, null, Modifier.size(16.dp), c.sobreRelleno); Text("Probar", color = c.sobreRelleno, style = Letra.fuerte) }
            MenuPuntos("Opciones del proyecto", listOfNotNull(
                extensiones?.let { x -> Opcion(if (admin) "Publicar extensión" else "Mandar a revisar", Iconos.Pieza) { pregunta = Pregunta(if (admin) "¿Publicar la extensión?" else "¿Mandarla a revisar?", if (admin) "La verán todos en la Store, y quien ya la tenga recibirá esta versión." else "Administración verá su código y decidirá si sale en la Store. Mientras, la versión publicada sigue igual.", if (admin) "Publicar" else "Mandar", false) { t.publicarExtension { x.cargar(callada = true) } } } },
                extensiones?.let { x -> if (x.probando != null) Opcion("Dejar de probar el aspecto", Iconos.Ojo) { x.probando = null } else Opcion("Probar el aspecto", Iconos.Ojo) { runCatching { leerExtension(t.contenido.archivos).aspecto ?: throw Explicado("Esta extensión no tiene «tema».") }.onSuccess { x.probando = it }.onFailure { t.fallo(explicar(it)) } } },
                *todas.conHerramienta.map { e -> Opcion(e.name, Iconos.Pieza) { todas.hacer { ver(todas.pagina(e, e.tool!!, p.id to t.contenido)) } } }.toTypedArray(),
                Opcion("Publicar en la Store", Iconos.Store) { hoja = HojaStudio.PUBLICAR }.takeIf { t.mio },
                Opcion("Crear app (APK o Windows)", Iconos.Paquete) { t.verCompilaciones(); hoja = HojaStudio.APK }.takeIf { t.mio },
                Opcion("Historial", Iconos.Historial) { t.verHistorial(); hoja = HojaStudio.HISTORIAL },
                Opcion("Cambiar nombre", Iconos.Editar) { peticion = Peticion("Cambiar nombre", "Nombre del proyecto", "Guardar", t.contenido.nombre) { t.renombrar(it); null } },
                Opcion("Duplicar", Iconos.Copiar) { nuevoProyecto(false, true) },
                if (p.equipo) Opcion("Equipo", Iconos.Colaborar, alPulsar = colaborar) else null,
                Opcion("Descartar lo no guardado", Iconos.Recargar, true) { pregunta = Pregunta("¿Descartar cambios?", "Se perderá lo que no se ha podido guardar.", "Descartar") { t.descartar() } }.takeIf { t.estado == Estado.FALLO || t.estado == Estado.SIN_PERMISO },
                Opcion("Eliminar proyecto", Iconos.Borrar, true) { pregunta = Pregunta("¿Eliminar «${p.name}»?", "Se borran todos sus archivos y su historial. No se puede deshacer.", "Eliminar") { t.borrar() } }.takeIf { t.mio },
            ))
        }
        Raya()
        Row(Modifier.fillMaxWidth().background(c.panel).horizontalScroll(rememberScrollState())) {
            t.pestanas.forEach { n -> val si = n == t.archivo
                Row(Modifier.background(if (si) c.campo else Color.Transparent).clickable(role = Role.Tab) { t.ver(n) }.heightIn(min = 42.dp).padding(start = 12.dp, end = if (t.pestanas.size > 1) 0.dp else 12.dp), Arrangement.spacedBy(7.dp), Alignment.CenterVertically) {
                    Punto(n); Text(n.substringAfterLast('/'), color = if (si) c.texto else c.suave, style = Letra.menor, maxLines = 1)
                    if (t.pestanas.size > 1) Box(Modifier.size(38.dp).clickable(role = Role.Button) { t.quitarPestana(n) }.semantics { contentDescription = "Cerrar $n" }, Alignment.Center) { Icon(Iconos.Cerrar, null, Modifier.size(13.dp), c.suave) }
                }
            }
        }
        AvisoLinea(t.aviso, Modifier.padding(8.dp))
        val n = t.archivo
        if (n != null) { if (t.texto.startsWith("data:")) Box(Modifier.weight(1f).fillMaxWidth().background(c.campo).padding(32.dp), Alignment.Center) { Text("Archivo importado (imagen, audio u otro). No se edita como texto.", color = c.suave, style = Letra.cuerpo) } else Editor(n, t.texto, t.revision, t.estado == Estado.SIN_ACCESO, t::escribir, Modifier.weight(1f)) }
    }

    when (hoja) {
        HojaStudio.ARCHIVOS -> Hoja({ hoja = null }) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Seccion("Archivos", modifier = Modifier.weight(1f))
                BotonIcono(Iconos.Subir, "Importar archivos") { importar.launch("*/*") }
                BotonIcono(Iconos.Nuevo, "Archivo nuevo") { peticion = Peticion("Archivo nuevo", "Nombre", "Crear", pista = "about.html", detalle = "Para meterlo en una carpeta: imagenes/fondo.svg") { n -> t.crearArchivo(n).also { if (it == null) hoja = null } } }
            }
            ListaArchivos(t, { hoja = null }, { peticion = it }) { pregunta = it }
        }
        HojaStudio.PROYECTOS -> Hoja({ hoja = null }) {
            Seccion("Tus proyectos")
            t.proyectos.forEach { x -> Tarjeta(Modifier.fillMaxWidth(), luz = x.id == p?.id, relleno = 14.dp, alPulsar = { t.abrir(x.id); hoja = null }) { Row(verticalAlignment = Alignment.CenterVertically) { Column(Modifier.weight(1f)) { Text(x.name, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text(hace(momento(x.cambiado)), color = c.suave, style = Letra.menor) }; if (x.equipo) Chapa("Team") else if (x.dueno != t.yo) Chapa("De un grupo", c.verde) } } }
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Boton("Nuevo", Modifier.weight(1f), icono = Iconos.Nuevo) { nuevoProyecto(false, false) }; Boton("Nuevo Team", Modifier.weight(1f), Tono.BORDE, Iconos.Colaborar) { nuevoProyecto(true, false) } }
        }
        HojaStudio.HISTORIAL -> Hoja({ hoja = null }) {
            Seccion("Historial", Iconos.Historial); AvisoLinea(t.aviso)
            val v = t.versiones
            if (v == null) Text(if (t.ocupado) "Cargando…" else "No hay nada que mostrar.", color = c.suave, style = Letra.cuerpo) else if (v.isEmpty()) Text("Aún no hay versiones anteriores.", color = c.suave, style = Letra.cuerpo)
            v?.forEach { x -> Row(verticalAlignment = Alignment.CenterVertically) { Column(Modifier.weight(1f)) { Text(x.path, color = c.texto, style = Letra.fuerte, maxLines = 1, overflow = TextOverflow.Ellipsis); Text("Antes de un cambio ${if (x.ia) "de una IA" else "de una persona"} · ${hace(momento(x.fecha))}", color = c.suave, style = Letra.menor) }; Enlace("Restaurar") { pregunta = Pregunta("¿Restaurar ${x.path}?", "Volverá a como estaba. La versión de ahora queda en el historial.", "Restaurar", false) { t.restaurar(x); hoja = null } } } }
        }
        HojaStudio.PUBLICAR -> Hoja({ hoja = null }) {
            var anterior by remember { mutableStateOf<Result<Publicacion?>?>(null) }
            LaunchedEffect(Unit) { anterior = try { Result.success(t.publicacion()) } catch (e: kotlinx.coroutines.CancellationException) { throw e } catch (e: Exception) { Result.failure(e) } }
            Seccion(if (anterior?.getOrNull() != null) "Actualizar publicación" else "Publicar en la Store", Iconos.Store)
            // Hasta saber si ya está publicado no se puede enviar: crearía un duplicado.
            when { anterior == null -> Text("Un momento…", color = c.suave, style = Letra.cuerpo)
                anterior!!.isFailure -> AvisoLinea(Aviso("No hay conexión. Cierra y vuelve a intentarlo.", true))
                else -> { val a = anterior!!.getOrNull(); FormularioStore(a, a?.title ?: t.contenido.nombre.take(60), false, t.ocupado, t.aviso) { ficha, icono -> t.publicar(ficha, icono, a) { hoja = null } } } }
        }
        HojaStudio.APK -> Hoja({ hoja = null }) { CrearApp(t) { hoja = null } }
        null -> {}
    }
    Preguntar(pregunta) { pregunta = null }
    Pedir(peticion) { peticion = null }
}

@Composable
fun ListaArchivos(t: Taller, cerrar: () -> Unit, pedir: (Peticion) -> Unit, preguntar: (Pregunta) -> Unit) {
    val c = LocalColores.current
    val principal = archivoPrincipal(t.contenido)
    Column {
        arbol(t.contenido.archivos.keys, t.cerradas).forEach { r ->
            Row(Modifier.fillMaxWidth().clip(RedondoMenor).background(if (r.ruta == t.archivo) c.relleno.copy(alpha = .13f) else Color.Transparent).clickable(role = Role.Button) { if (r.carpeta) t.plegar(r.ruta) else { t.ver(r.ruta); cerrar() } }.heightIn(min = 48.dp).padding(start = (10 + r.nivel * 16).dp), Arrangement.spacedBy(10.dp), Alignment.CenterVertically) {
                if (r.carpeta) Icon(if (r.ruta in t.cerradas) Iconos.Chevron else Iconos.Abajo, null, Modifier.size(16.dp), c.suave) else Punto(r.ruta)
                Text(r.nombre, Modifier.weight(1f), if (r.carpeta) c.suave else c.texto, style = Letra.cuerpo, maxLines = 1, overflow = TextOverflow.Ellipsis)
                if (r.ruta == principal) Chapa("Principal")
                if (!r.carpeta) MenuPuntos("Opciones de ${r.nombre}", listOfNotNull(
                    Opcion("Usar como principal", Iconos.Estrella) { t.hacerPrincipal(r.ruta) }.takeIf { r.ruta != principal },
                    Opcion("Cambiar nombre", Iconos.Editar) { pedir(Peticion("Cambiar nombre", "Nombre", "Guardar", r.ruta) { t.renombrarArchivo(r.ruta, it) }) },
                    Opcion("Eliminar", Iconos.Borrar, true) { preguntar(Pregunta("¿Eliminar ${r.nombre}?", "Podrás recuperarlo desde el historial.", "Eliminar") { t.borrarArchivo(r.ruta) }) }))
            }
        }
    }
}

/** Un punto del color de cada tipo de archivo. */
@Composable
private fun Punto(nombre: String) { val c = LocalColores.current; Icon(Iconos.Archivo, null, Modifier.size(16.dp), when (extension(nombre)) { "html", "htm", "svg" -> c.ambar; "css" -> c.acento; "js", "mjs", "ts" -> c.morado; "json", "py" -> c.verde; else -> c.suave }) }

private suspend fun traer(contexto: android.content.Context, uri: Uri, t: Taller, preguntar: (Pregunta) -> Unit) {
    val (nombre, bytes) = leerArchivo(contexto, uri, 1_000_000) ?: run { t.fallo("Ese archivo pasa de 1 MB o no se puede leer."); return }
    val limpio = nombre.replace(Regex("[^A-Za-z0-9_. -]"), "_").takeLast(80)
    val texto = if (esTexto(limpio)) bytes.decodeToString() else "data:${contexto.contentResolver.getType(uri) ?: "application/octet-stream"};base64," + java.util.Base64.getEncoder().encodeToString(bytes)
    if (limpio in t.contenido.archivos) preguntar(Pregunta("¿Reemplazar $limpio?", "Ya hay un archivo con ese nombre.", "Reemplazar") { t.crearArchivo(limpio, texto, true) }) else t.crearArchivo(limpio, texto)?.let(t::fallo)
}

/** Nombre y contenido de un archivo elegido, o null si pasa de [maximo] bytes. */
suspend fun leerArchivo(contexto: android.content.Context, uri: Uri, maximo: Int): Pair<String, ByteArray>? = withContext(Dispatchers.IO) {
    runCatching {
        val nombre = contexto.contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { if (it.moveToFirst()) it.getString(0) else null } ?: "archivo"
        val salida = java.io.ByteArrayOutputStream(); val trozo = ByteArray(64 * 1024)
        contexto.contentResolver.openInputStream(uri)!!.use { while (true) { val n = it.read(trozo); if (n < 0) break; salida.write(trozo, 0, n); if (salida.size() > maximo) return@runCatching null } }
        nombre to salida.toByteArray()
    }.getOrNull()
}

private val CATEGORIAS = listOf("web" to "Página", "juego" to "Juego")
private val ORIENTACIONES = listOf("any" to "La del móvil", "portrait" to "Vertical", "landscape" to "Horizontal")

/** Los datos de una publicación. [apk] quita lo que solo sirve para páginas. */
@Composable
fun FormularioStore(anterior: Publicacion?, nombre: String, apk: Boolean, ocupado: Boolean, aviso: Aviso?, enviar: (Ficha, ByteArray?) -> Unit) {
    val c = LocalColores.current
    var titulo by rememberSaveable { mutableStateOf(nombre) }
    var descripcion by rememberSaveable { mutableStateOf(anterior?.description.orEmpty()) }
    var categoria by rememberSaveable { mutableStateOf(anterior?.category ?: "web") }
    var version by rememberSaveable { mutableStateOf(anterior?.version.orEmpty()) }
    var orientacion by rememberSaveable { mutableStateOf(anterior?.orientation ?: "any") }
    var completa by rememberSaveable { mutableStateOf(anterior?.fullscreen == true) }
    var icono by remember { mutableStateOf<ByteArray?>(null) }
    var fallo by remember { mutableStateOf<String?>(null) }
    Campo(titulo, { titulo = it.take(60) }, "Nombre")
    Campo(descripcion, { descripcion = it.take(1000) }, "Descripción", pista = "Qué hace y para quién es", lineas = 3)
    if (!apk) { Elegir("Tipo", CATEGORIAS, categoria) { categoria = it }; Elegir("Orientación", ORIENTACIONES, orientacion) { orientacion = it }; Interruptor(completa, "Pantalla completa", "Oculta las barras del móvil") { completa = it } }
    Campo(version, { version = it.take(20) }, "Versión", pista = "1.0", accion = ImeAction.Done)
    ElegirIcono(icono != null) { bytes -> if (bytes == null) fallo = "No se pudo leer esa imagen." else icono = bytes }
    if (apk) Text("Los APK y programas los revisa administración antes de aparecer en la Store.", color = c.suave, style = Letra.menor)
    AvisoLinea(fallo?.let { Aviso(it, true) } ?: aviso?.takeIf { it.error })
    Text("Gasta 5 créditos y 2 más por cada MB.", color = LocalColores.current.suave, style = Letra.menor)
    Boton(if (anterior != null) "Actualizar" else if (apk) "Enviar a revisión" else "Publicar", Modifier.fillMaxWidth(), ocupado = ocupado) { if (titulo.isBlank()) fallo = "Escribe un nombre." else { fallo = null; enviar(Ficha(titulo.trim(), descripcion.trim(), categoria, version.trim(), orientacion, completa), icono) } }
}

@Composable
fun ElegirIcono(puesto: Boolean, alElegir: (ByteArray?) -> Unit) {
    val contexto = LocalContext.current; val ambito = rememberCoroutineScope()
    val elegir = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri -> if (uri != null) ambito.launch { alElegir(recortarFoto(contexto.contentResolver, uri, Bitmap.CompressFormat.PNG)?.takeIf { it.size <= 500_000 }) } }
    Boton(if (puesto) "Icono elegido. Cambiar" else "Elegir icono (opcional)", Modifier.fillMaxWidth(), Tono.BORDE, if (puesto) Iconos.Bien else Iconos.Subir) { elegir.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)) }
}

@Composable
fun CrearApp(t: Taller, cerrar: () -> Unit) {
    val c = LocalColores.current; val abrir = LocalUriHandler.current
    var titulo by rememberSaveable { mutableStateOf(t.contenido.nombre.take(30)) }
    var icono by remember { mutableStateOf<ByteArray?>(null) }
    var publicar by remember { mutableStateOf<Compilacion?>(null) }
    var plataforma by rememberSaveable { mutableStateOf("apk") }
    val enCurso = t.compilaciones.orEmpty().any { it.status == "compilando" }
    if (enCurso) CadaTanto(10_000, alPrincipio = false) { t.verCompilaciones(true) }
    publicar?.let { x ->
        Seccion("Publicar «${x.title}»", Iconos.Store)
        FormularioStore(null, x.title, true, t.ocupado, t.aviso) { ficha, _ -> t.publicarApk(x, ficha, cerrar) }
        return
    }
    Seccion("Crear app", Iconos.Paquete)
    Selector(listOf("Android (.apk)", "Windows (.exe)"), if (plataforma == "windows") 1 else 0) { plataforma = if (it == 1) "windows" else "apk" }
    Text("Un APK gasta 60 créditos y un programa de Windows 40; si falla, se devuelven. Cada 3 días puedes hacer 1 programa o 2 APK. No pongas claves secretas: cualquiera que tenga la app puede ver sus archivos.", color = c.suave, style = Letra.menor)
    Campo(titulo, { titulo = it.take(30) }, "Nombre de la app", accion = ImeAction.Done)
    ElegirIcono(icono != null) { if (it == null) t.fallo("Ese icono no se puede usar.") else icono = it }
    AvisoLinea(t.aviso)
    Boton("Crear", Modifier.fillMaxWidth(), activo = titulo.isNotBlank() && !enCurso, ocupado = t.ocupado) { t.compilar(titulo, icono, plataforma) }
    t.compilaciones?.forEach { x ->
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) { Text(x.title, color = c.texto, style = Letra.fuerte); Text("${tipo(x.platform)} · " + when (x.status) { "compilando" -> "Compilando…"; "listo" -> "Listo · ${hace(momento(x.creado))}"; else -> "Falló. Créditos devueltos" }, color = when (x.status) { "listo" -> c.verde; "error" -> c.peligro; else -> c.suave }, style = Letra.menor) }
            if (x.status == "listo") { BotonIcono(Iconos.Descargar, "Descargar ${x.title}") { t.bajarApk(x) { runCatching { abrir.openUri(it) } } }; BotonIcono(Iconos.Store, "Publicar ${x.title}") { t.aviso = null; publicar = x } }
        }
    }
}
