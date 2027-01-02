package com.icegloo.app.secciones

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.datos.*
import com.icegloo.app.logica.PLANTILLA
import com.icegloo.app.logica.correoValido
import com.icegloo.app.logica.leerExtension
import com.icegloo.app.logica.usuarioValido
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.launch
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset

/** Una página abierta a pantalla completa. */
data class EnVisor(val id: String, val archivos: Map<String, String>, val principal: String, val completa: Boolean = false, val orientacion: String = "any", val puente: Puente? = null)

class Tienda(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var todas by mutableStateOf<List<Publicacion>>(emptyList()); private set
    val yo get() = f.yo
    override suspend fun leer() { todas = f.store() }
    fun imagen(p: Publicacion) = p.images.firstOrNull()?.let(f::enlaceArchivo)
    private fun anotar(p: Publicacion) { ambito.launch { runCatching { f.anotarUso(p.id) } } }
    fun abrir(p: Publicacion, ver: (EnVisor) -> Unit) { anotar(p); hacer { ver(EnVisor(p.id, f.leer(p), p.principal ?: p.files.first().name, p.fullscreen, p.orientation)) } }
    fun enlaceApk(p: Publicacion): String { anotar(p); val a = p.files.first(); return f.enlaceArchivo(a.path) + "?download=" + java.net.URLEncoder.encode(a.name, "UTF-8") }
    fun puntuar(p: Publicacion, n: Int) = hacer("Gracias por tu valoración.") { f.puntuar(p.id, n); leer() }
    fun retirar(p: Publicacion) = hacer("Publicación retirada.") { f.retirar(p); leer() }
    fun subirApk(nombre: String, bytes: ByteArray, ficha: Ficha, icono: ByteArray?, luego: () -> Unit) = hacer("Enviado. Aparecerá en la Store cuando administración lo apruebe.", luego) { f.publicar(ficha, icono, null, null, nombre, listOf(nombre to bytes)); leer() }
}

class Biblioteca(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var mias by mutableStateOf<List<Publicacion>>(emptyList()); private set
    /** Usos de los últimos 30 días; el último es hoy. */
    var porDia by mutableStateOf<List<Pair<LocalDate, Long>>>(emptyList()); private set
    var versiones by mutableStateOf<List<Version>>(emptyList()); private set
    var proyectos by mutableStateOf<Map<String, String>>(emptyMap()); private set
    var personas by mutableStateOf<Map<String, Perfil>>(emptyMap()); private set
    val yo get() = f.yo
    override suspend fun leer() = coroutineScope {
        val store = async { f.store().filter { it.dueno == f.yo } }
        val usos = async { f.usos() }
        val nombres = async { f.proyectos().associate { it.id to it.name } }
        val log = f.versiones(null, 100)
        val gente = f.personas(log.mapNotNull { it.autor }.toSet())
        val sumas = usos.await().groupBy { it.day }.mapValues { (_, v) -> v.sumOf { it.uses } }
        val hoy = LocalDate.now(ZoneOffset.UTC) // la base cuenta los días en hora universal
        porDia = (29 downTo 0).map { hoy.minusDays(it.toLong()) }.map { it to (sumas[it.toString()] ?: 0L) }
        mias = store.await(); proyectos = nombres.await(); versiones = log; personas = gente
    }
    fun imagen(p: Publicacion) = p.images.firstOrNull()?.let(f::enlaceArchivo)
}

class Grupos(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var grupos by mutableStateOf<List<Grupo>>(emptyList()); private set
    var miembros by mutableStateOf<Map<String, List<Miembro>>>(emptyMap()); private set
    var personas by mutableStateOf<Map<String, Perfil>>(emptyMap()); private set
    var proyectos by mutableStateOf<List<Proyecto>>(emptyList()); private set
    var abierto by mutableStateOf<Grupo?>(null); private set
    var compartidos by mutableStateOf<List<String>?>(null); private set
    var mensajes by mutableStateOf<List<MensajeGrupo>?>(null); private set
    val yo get() = f.yo
    fun foto(id: String) = f.foto(personas[id]?.avatar)
    fun nombre(id: String) = personas[id]?.let { it.nombre.ifBlank { it.username } } ?: "Antiguo miembro"
    fun de(g: Grupo) = miembros[g.id].orEmpty()
    fun miRol(g: Grupo) = de(g).firstOrNull { it.persona == yo }?.role
    fun invitado(g: Grupo) = de(g).firstOrNull { it.persona == yo }?.status == "invited"

    override suspend fun leer() = coroutineScope {
        val lista = async { f.grupos() }; val suyos = async { f.proyectos() }
        val gente = f.miembros()
        personas = f.personas(gente.map { it.persona }.toSet())
        miembros = gente.groupBy { it.grupo }; grupos = lista.await(); proyectos = suyos.await()
        abierto = abierto?.let { a -> grupos.firstOrNull { it.id == a.id && !invitado(it) } }
        abierto?.let { g -> val c = f.proyectosDeGrupo(g.id); if (abierto?.id == g.id) compartidos = c }
        leerMensajes()
    }
    private suspend fun leerMensajes() {
        val g = abierto ?: return
        val m = f.mensajesGrupo(g.id)
        val nuevos = m.map { it.autor }.toSet() - personas.keys
        if (nuevos.isNotEmpty()) personas = personas + f.personas(nuevos)
        if (abierto?.id == g.id) mensajes = m
    }
    suspend fun mirarChat() { try { leerMensajes() } catch (e: kotlinx.coroutines.CancellationException) { throw e } catch (_: Exception) {} }
    fun entrar(g: Grupo) { abierto = g; compartidos = null; mensajes = null; cargar() }
    fun salir() { abierto = null; mensajes = null; aviso = null }
    fun crear(nombre: String, descripcion: String, luego: () -> Unit) = hacer(luego = luego) { val g = f.crearGrupo(nombre.trim(), descripcion.trim()); leer(); entrar(g) }
    fun responder(g: Grupo, si: Boolean) = hacer(if (si) "Ya estás en el grupo." else null) { if (si) f.aceptarGrupo(g.id) else f.quitarMiembro(g.id, yo); leer() }
    fun invitar(usuario: String, rol: String, luego: () -> Unit) {
        val limpio = usuario.trim().removePrefix("@").lowercase()
        if (!usuarioValido(limpio)) { fallo("Escribe su nombre de usuario, no su correo."); return }
        hacer("Invitación enviada. La verá en su sección Grupos.", luego) { if (!f.invitarAlGrupo(abierto!!.id, limpio, rol)) throw Explicado("No existe nadie con ese nombre de usuario."); leer() }
    }
    fun quitar(m: Miembro) = hacer("Ya no está en el grupo.") { f.quitarMiembro(m.grupo, m.persona); leer() }
    fun ponerRol(m: Miembro, rol: String) = hacer("Rol cambiado.") { f.ponerRol(m.grupo, m.persona, rol); leer() }
    fun compartir(proyecto: String) = hacer("Proyecto añadido.") { f.compartir(abierto!!.id, proyecto); leer() }
    fun dejarDeCompartir(proyecto: String) = hacer("Proyecto quitado del grupo.") { f.dejarDeCompartir(abierto!!.id, proyecto); leer() }
    fun abandonar() = hacer { val g = abierto!!; if (g.dueno == yo) f.borrarGrupo(g.id) else f.quitarMiembro(g.id, yo); abierto = null; leer() }
    fun escribir(texto: String, luego: () -> Unit) { val g = abierto ?: return; if (texto.isNotBlank()) hacer(luego = luego) { f.escribirGrupo(g.id, texto.trim().take(2000)); leerMensajes() } }
}

/** El chat con tus IA. Todo es del proyecto elegido. */
class EquipoIA(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var proyecto by mutableStateOf<String?>(null); private set
    var proyectos by mutableStateOf<List<Proyecto>>(emptyList()); private set
    var mensajes by mutableStateOf<List<MensajeIA>>(emptyList()); private set
    var tareas by mutableStateOf<List<Tarea>>(emptyList()); private set
    var agentes by mutableStateOf<List<Agente>>(emptyList()); private set
    var memoria by mutableStateOf(Memoria()); private set
    val nombreProyecto get() = proyectos.firstOrNull { it.id == proyecto }?.name

    override suspend fun leer() = coroutineScope {
        val mios = async { f.proyectos().filter { it.dueno == f.yo } }
        val id = f.proyectoIA()
        if (id != proyecto) { mensajes = emptyList(); tareas = emptyList(); memoria = Memoria() }
        proyecto = id
        val a = async { f.agentes(id) }
        if (id != null) {
            val t = async { f.tareas(id) }; val m = async { f.memoria(id) }
            mensajes = f.mensajesIA(id); tareas = t.await(); memoria = m.await()
        }
        agentes = a.await(); proyectos = mios.await()
    }
    fun elegir(id: String) = hacer { f.ponerProyectoIA(id); leer() }
    fun escribir(texto: String, luego: () -> Unit) { val p = proyecto ?: return; if (texto.isNotBlank()) hacer(luego = luego) { f.escribirIA(p, texto.trim().take(4000)); mensajes = f.mensajesIA(p) } }
    fun vaciar() { val p = proyecto ?: return; hacer("Chat vaciado.") { f.vaciarChat(p); mensajes = emptyList() } }
    fun nuevaTarea(titulo: String, luego: () -> Unit) { val p = proyecto ?: return; if (titulo.isNotBlank()) hacer(luego = luego) { f.nuevaTarea(p, titulo.trim().take(200)); tareas = f.tareas(p) } }
    fun cambiar(t: Tarea) { val p = proyecto ?: return; hacer { f.cambiarTarea(t); tareas = f.tareas(p) } }
    fun borrar(t: Tarea) { val p = proyecto ?: return; hacer { f.borrarTarea(t.id); tareas = f.tareas(p) } }
    fun guardarMemoria(m: Memoria) { val p = proyecto ?: return; hacer("Memoria guardada.") { f.guardarMemoria(p, m); memoria = m } }
    fun guardarAgente(a: Agente) { val p = proyecto ?: return fallo("Elige primero un proyecto."); hacer("Guardado.") { f.guardarAgente(p, a); agentes = f.agentes(p) } }
}

class Colaborar(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var equipos by mutableStateOf<List<Proyecto>>(emptyList()); private set
    var invitados by mutableStateOf<Map<String, List<String>>>(emptyMap()); private set
    val yo get() = f.yo
    override suspend fun leer() = coroutineScope {
        val p = async { f.proyectos().filter { it.equipo } }
        invitados = f.invitados().groupBy({ it.proyecto }, { it.email }); equipos = p.await()
    }
    fun invitar(p: Proyecto, correo: String, luego: () -> Unit) {
        val limpio = correo.trim().lowercase()
        if (!correoValido(limpio)) { fallo("Escribe un correo válido."); return }
        hacer("Invitación guardada. Verá el proyecto al entrar con ese correo.", luego) { f.invitar(p.id, limpio); leer() }
    }
    fun quitar(p: Proyecto, correo: String) = hacer("Ya no tiene acceso.") { f.quitarInvitado(p.id, correo); leer() }
    fun salir(p: Proyecto) = hacer("Has salido del equipo.") { f.quitarInvitado(p.id, f.correo); leer() }
}

class Conectores(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var apps by mutableStateOf<List<AppConectada>>(emptyList()); private set
    var ias by mutableStateOf<List<Agente>>(emptyList()); private set
    /** null si ese servidor, que es aparte, no responde. */
    var conexiones by mutableStateOf<List<ConexionMcp>?>(emptyList()); private set
    var modelos by mutableStateOf<List<String>>(emptyList())
    var prueba by mutableStateOf<Pair<String, PruebaMcp>?>(null)
    override suspend fun leer() = coroutineScope {
        val a = async { f.apps() }; val c = async { runCatching { f.conexiones() }.getOrNull() }
        ias = f.agentes(null).filter { it.proveedor != null }; apps = a.await(); conexiones = c.await()
    }
    fun revocar(a: AppConectada) = hacer("Acceso quitado.") { f.revocar(a.id); leer() }
    fun buscarModelos(proveedor: String, clave: String) = hacer { modelos = emptyList(); modelos = f.modelos(proveedor, clave.trim()); if (modelos.isEmpty()) throw Explicado("Esa clave no tiene modelos.") }
    fun agregar(nombre: String, proveedor: String, clave: String, modelo: String, escribe: Boolean, luego: () -> Unit) {
        if (nombre.isBlank()) { fallo("Escribe un nombre para la IA."); return }
        hacer("IA agregada.", { modelos = emptyList(); luego() }) { f.agregarIA(nombre.trim(), proveedor, clave.trim(), modelo, escribe); leer() }
    }
    fun quitar(a: Agente) = hacer("IA quitada y clave borrada.") { f.quitarIA(a.id); leer() }
    fun probar(url: String) = hacer { prueba = null; prueba = url.trim() to f.probarConexion(url.trim()) }
    fun guardar(nombre: String, luego: () -> Unit) { val p = prueba ?: return; if (nombre.isBlank()) { fallo("Escribe un nombre para la conexión."); return }; hacer("Conexión guardada.", luego) { f.guardarConexion(nombre.trim(), p.first); prueba = null; leer() } }
    fun borrar(c: ConexionMcp) = hacer("Conexión eliminada.") { f.borrarConexion(c.id); leer() }
}

data class TerminalAbierta(val proyecto: String, val nombre: String, val aislada: Boolean, val servidor: Boolean, val equipo: String)
class Termux(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var abiertas by mutableStateOf<List<TerminalAbierta>>(emptyList()); private set
    /** Las IA que pueden trabajar sin preguntar mientras siga abierto ese servidor. */
    var permisos by mutableStateOf<List<PermisoTerminal>>(emptyList()); private set
    var pendientes by mutableStateOf<List<ComandoTerminal>>(emptyList()); private set
    var hechos by mutableStateOf<List<ComandoTerminal>>(emptyList()); private set
    var nombres by mutableStateOf<Map<String, String>>(emptyMap()); private set
    var automaticos by mutableStateOf(false); private set
    override suspend fun leer() = coroutineScope {
        val s = async { f.terminales() }; val a = async { f.automaticos() }
        val p = async { f.proyectos().associate { it.id to it.name } }
        val q = async { f.permisosTerminal() }
        val c = f.comandos(); val ahora = Instant.now()
        nombres = p.await()
        val vivas = s.await().filter { momento(it.vista) > ahora.minusSeconds(30) }
        abiertas = vivas.map { TerminalAbierta(it.proyecto, nombres[it.proyecto] ?: "proyecto", it.isolated, it.session != null, it.info) }
        permisos = q.await().filter { x -> vivas.any { it.session == x.session } }
        pendientes = c.filter { it.status == "pendiente" && momento(it.creado) > ahora.minusSeconds(600) }.reversed()
        hechos = (c - pendientes.toSet()).reversed(); automaticos = a.await()
    }
    fun puedeTodo(c: ComandoTerminal) = abiertas.any { it.servidor && it.proyecto == c.proyecto }
    fun permitirTodo(c: ComandoTerminal) = hacer { val bien = f.permitirTodo(c.id); leer(); if (!bien) throw Explicado("Ya no se puede: la terminal se cerró o ese comando caducó.") }
    fun quitarPermiso(x: PermisoTerminal) = hacer("${x.name} tendrá que volver a pedirte permiso.") { f.quitarPermiso(x.ia); leer() }
    fun decidir(c: ComandoTerminal, si: Boolean) = hacer { val bien = f.decidir(c.id, si); leer(); if (!bien) throw Explicado("Ese comando ya no espera respuesta.") }
    fun ponerAutomaticos(si: Boolean) = hacer { f.ponerAutomaticos(si); automaticos = si }
}

enum class PestanaAdmin(val nombre: String) { REVISION("Por revisar"), EXTENSIONES("Extensiones"), STORE("Store"), CUENTAS("Cuentas"), REGISTRO("Registro") }
class Admin(f: Fuente, ambito: CoroutineScope) : Seccion(f, ambito) {
    var totales by mutableStateOf<Totales?>(null); private set
    var pestana by mutableStateOf(PestanaAdmin.REVISION); private set
    var articulos by mutableStateOf<List<ArticuloAdmin>>(emptyList()); private set
    var cuentas by mutableStateOf<List<CuentaAdmin>>(emptyList()); private set
    var registro by mutableStateOf<List<Apunte>>(emptyList()); private set
    var envios by mutableStateOf<List<Envio>>(emptyList()); private set
    var desarrolladores by mutableStateOf<List<Desarrollador>>(emptyList()); private set
    var autores by mutableStateOf<Map<String, Perfil>>(emptyMap()); private set
    /** Nombres de usuario con el plan Pro. */
    var pros by mutableStateOf<Set<String>>(emptySet()); private set
    var busca = ""
    override suspend fun leer() = coroutineScope {
        val t = async { runCatching { f.totales() }.getOrNull() }
        when (pestana) {
            PestanaAdmin.REVISION, PestanaAdmin.STORE -> articulos = f.articulos(pestana == PestanaAdmin.REVISION, busca)
            PestanaAdmin.EXTENSIONES -> { val d = async { f.desarrolladores() }; val e = f.envios().filter { it.status == "pendiente" }; autores = f.personas(e.map { it.dueno }.distinct()); envios = e; desarrolladores = d.await() }
            PestanaAdmin.CUENTAS -> { val p = async { f.pros() }; val x = f.cuentas(busca); pros = p.await().map { it.username }.toSet(); cuentas = x }
            PestanaAdmin.REGISTRO -> registro = f.registro(false)
        }
        totales = t.await() ?: totales
    }
    fun ver(p: PestanaAdmin) { pestana = p; articulos = emptyList(); busca = ""; cargar() }
    fun enlace(a: ArticuloAdmin) = a.files.firstOrNull()?.let { f.enlaceArchivo(it.path) + "?download=" + java.net.URLEncoder.encode(it.name, "UTF-8") }
    fun revisar(a: ArticuloAdmin, bien: Boolean, motivo: String = "") = hacer(if (bien) "Aprobado: ya se ve en la Store." else "Rechazado. Su autor verá el motivo.") { f.revisar(a, bien, motivo); leer() }
    fun ocultar(a: ArticuloAdmin) = hacer(if (a.hidden) "Restaurada." else "Retirada de la Store.") { f.ocultar(a.id, !a.hidden); leer() }
    fun borrar(a: ArticuloAdmin) = hacer("Borrada.") { f.borrarArticulo(a.id); leer() }
    fun recuperar(c: CuentaAdmin) = hacer("Correo enviado.") { f.enviarRecuperacion(c.id) }
    fun correo(c: CuentaAdmin, nuevo: String) { if (!correoValido(nuevo.trim())) { fallo("Escribe un correo válido."); return }; hacer("Correo cambiado y recuperación enviada.") { f.cambiarCorreoDe(c.id, nuevo.trim()); leer() } }
    fun suspender(c: CuentaAdmin) = hacer(if (c.suspended) "Cuenta reactivada." else "Cuenta suspendida.") { f.suspender(c.id, !c.suspended); leer() }
    fun restablecer(c: CuentaAdmin) = hacer("Perfil restablecido.") { f.restablecerPerfil(c.id); leer() }
    /** Se prueba con datos inventados: lo que aún no se ha revisado no ve nada de la cuenta. */
    fun probar(e: Envio, ver: (EnVisor) -> Unit) = hacer {
        val a = f.archivosEnvio(e.id); val x = leerExtension(a); val cual = x.pagina ?: throw Explicado("Solo cambia los colores: míralos en su código.")
        ver(EnVisor("envio-${e.id}", a, cual, puente = PuentePrueba(x, "ejemplo" to PLANTILLA)))
    }
    fun codigo(e: Envio, luego: (Map<String, String>) -> Unit) = hacer { luego(f.archivosEnvio(e.id)) }
    fun revisar(e: Envio, bien: Boolean, motivo: String = "") = hacer(if (bien) "Aprobada: ya se ve en la Store." else "Rechazada. Su autor verá el motivo.") { f.revisarEnvio(e.id, bien, motivo); leer() }
    fun desarrollador(usuario: String, si: Boolean) { val u = usuario.trim().removePrefix("@"); hacer(if (si) "@$u ya puede crear extensiones." else "@$u ya no puede publicar extensiones.") { f.ponerDesarrollador(u, si); leer() } }
    fun pro(usuario: String, si: Boolean) = hacer(if (si) "@$usuario ya tiene el plan Pro." else "@$usuario vuelve al plan Gratis.") { f.ponerPro(usuario, si); leer() }
    fun exportar(luego: (List<Apunte>) -> Unit) = hacer { luego(f.registro(true)) }
}
