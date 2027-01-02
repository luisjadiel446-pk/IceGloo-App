package com.icegloo.app

import android.app.Application
import android.content.Context
import android.net.Uri
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.icegloo.app.datos.*
import com.icegloo.app.logica.*
import com.icegloo.app.ui.Aviso
import io.github.jan.supabase.auth.status.SessionStatus
import io.github.jan.supabase.exceptions.RestException
import com.icegloo.app.secciones.Recuerdo
import com.icegloo.app.secciones.Secciones
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.withTimeoutOrNull

class IceApp : Application() {
    val nube by lazy { Nube(this) }
    val bibliotecas by lazy { Bibliotecas(java.io.File(cacheDir, "bibliotecas")) }
    private var local: FuenteLocal? = null
    /** Una por persona y para toda la app: las extensiones abiertas aparte usan la misma copia. */
    fun local(persona: String) = local?.takeIf { it.yo == persona } ?: FuenteLocal(nube.fuente, DiscoReal(java.io.File(filesDir, "local/$persona")), persona) { nube.conSesion && nube.usuario?.id == persona }.also { local = it }
}

enum class Fase { CARGANDO, FUERA, CODIGO, DENTRO, SIN_RED }
enum class Apariencia { SISTEMA, OSCURO, CLARO }

@kotlinx.serialization.Serializable data class Cuenta(
    val perfil: Perfil, val foto: String?, val correo: String, val correoPendiente: String? = null, val tieneClave: Boolean = true, val google: Boolean = false,
    val admin: Boolean = false, val dev: Boolean = false, val dosPasos: Boolean? = null, val sesiones: List<Sesion>? = null, val espacio: Long? = null,
) {
    /** Puede crear extensiones. */
    val crea get() = admin || dev
    val nombre get() = perfil.nombre.ifBlank { perfil.username }
}

/** Lo que se puede hacer desde Ajustes. Cada acción devuelve el aviso que se enseña. */
interface AccionesCuenta {
    suspend fun guardarPerfil(usuario: String, nombre: String, bio: String): Aviso
    suspend fun cambiarFoto(imagen: Uri?): Aviso
    suspend fun cambiarCorreo(nuevo: String, clave: String): Aviso
    suspend fun cambiarClave(actual: String, nueva: String, repetida: String): Aviso
    suspend fun empezarDosPasos(): Result<AltaDosPasos>
    suspend fun activarDosPasos(alta: AltaDosPasos, codigo: String): Aviso
    suspend fun quitarDosPasos(codigo: String): Aviso
    suspend fun cerrarOtras(): Aviso
    suspend fun borrarPaginas(): Aviso
    fun ponerApariencia(valor: Apariencia)
    fun salir()
    /** Hay cambios que se perderían al salir. */
    suspend fun quedaSinSubir(): Boolean
}

open class Modelo(app: Application) : AndroidViewModel(app), AccionesCuenta {
    /** Una extensión abierta aparte solo necesita la sesión, no lo que se ve en Inicio. */
    protected open val entera get() = true
    private val nube = (app as IceApp).nube
    private val ajustes = app.getSharedPreferences("icegloo", Context.MODE_PRIVATE)

    var fase by mutableStateOf(Fase.CARGANDO); private set
    var cuenta by mutableStateOf<Cuenta?>(null); private set
    var resumen by mutableStateOf<Resumen?>(null); private set
    var cargando by mutableStateOf(false); private set
    /** Fallo al cargar Inicio o la cuenta. */
    var fallo by mutableStateOf<String?>(null); private set
    var avisoAcceso by mutableStateOf<Aviso?>(null); private set
    var apariencia by mutableStateOf(runCatching { Apariencia.valueOf(ajustes.getString("tema", null)!!) }.getOrDefault(Apariencia.OSCURO)); private set
    val recordar get() = nube.recordar

    /** Las secciones de esta sesión. Al salir se tiran y no queda nada de la cuenta. */
    var secciones by mutableStateOf<Secciones?>(null); private set
    private var vida: Job? = null
    private val recuerdo = object : Recuerdo {
        override fun leer(nombre: String) = ajustes.getString("$persona:$nombre", null)
        override fun poner(nombre: String, valor: String?) = ajustes.edit().putString("$persona:$nombre", valor).apply()
    }

    /** La versión publicada, si es más nueva que esta. */
    var versionNueva by mutableStateOf<String?>(null); private set
    private var versionVista by mutableStateOf(ajustes.getString("version-vista", null))
    /** En Inicio deja de salir al pulsar «Ahora no»; en la campana sigue. */
    val avisaVersion get() = versionNueva != null && versionNueva != versionVista
    fun dejarVersion() { versionVista = versionNueva; ajustes.edit().putString("version-vista", versionNueva).apply() }

    private var persona: String? = null
    private var carga: Job? = null
    private var local by mutableStateOf<FuenteLocal?>(null)
    val sinRed get() = local?.sinRed == true
    var reconectando by mutableStateOf(false); private set
    /** Si ha vuelto la conexión, sube lo que esperaba y pone todo al día. */
    private suspend fun reconectar() {
        val l = local ?: return; val s = secciones ?: return; val antes = l.sinRed
        if (!l.reconectar() || !antes) return
        if (entera) { cargar(); s.taller.volver(); if (s.tienda.lista) s.tienda.cargar(callada = true) }
        s.extensiones.cargar(callada = true)
    }
    fun pedirAvisos() = !ajustes.getBoolean("avisos-pedidos", false).also { ajustes.edit().putBoolean("avisos-pedidos", true).apply() }
    fun probarRed() { if (!reconectando) viewModelScope.launch { reconectando = true; try { reconectar() } finally { reconectando = false } } }

    init {
        if (entera) viewModelScope.launch {
            while (true) {
                ultimaVersion()?.let { versionNueva = it.takeIf { v -> esVersionNueva(v, BuildConfig.VERSION_NAME) } }; versionNueva?.let { AvisoDeVersion.yaVista(app, it) }
                delay(6 * 60 * 60 * 1000L)
            }
        }
        viewModelScope.launch {
            nube.estado.collect { estado ->
                when (estado) {
                    is SessionStatus.Initializing -> fase = Fase.CARGANDO
                    is SessionStatus.Authenticated -> entrarSiPuede()
                    is SessionStatus.NotAuthenticated -> { ajustes.edit().remove("dentro").apply(); vaciar(); fase = Fase.FUERA }
                    is SessionStatus.RefreshFailure -> if (fase != Fase.DENTRO) entrarSinRed()
                }
            }
        }
    }

    private fun entrarSiPuede() {
        val id = nube.usuario?.id
        if (id != persona) { vaciar(); persona = id }
        // Hasta que no se ponga el código, tampoco se entra sin conexión.
        if (nube.faltaCodigo()) { ajustes.edit().remove("dentro").apply(); fase = Fase.CODIGO; return }
        if (id != null) entrar(id)
    }
    /** La sesión ha caducado y no hay conexión para renovarla. Si esta persona ya había entrado del todo aquí, puede usar lo que tiene en el móvil. */
    private fun entrarSinRed() {
        val id = nube.duenoGuardado
        if (id == null || id != ajustes.getString("dentro", null)) { fase = Fase.SIN_RED; return }
        if (id != persona) { vaciar(); persona = id }
        entrar(id)
    }
    private fun entrar(id: String) {
        if (secciones == null) {
            val trabajo = SupervisorJob(viewModelScope.coroutineContext[Job]); vida = trabajo; val ambito = CoroutineScope(viewModelScope.coroutineContext + trabajo)
            val suya = getApplication<IceApp>().local(id); local = suya
            val s = Secciones(suya, ambito, recuerdo); secciones = s
            if (entera) suya.alRescatar = { s.taller.fallo("Ya no puedes escribir en «$it». Lo que hiciste sin conexión está en «$it (copia)».") }
            ambito.launch { reconectar(); while (true) { delay(10_000); if (suya.sinRed) reconectar() } }
        }
        ajustes.edit().putString("dentro", id).apply()
        avisoAcceso = null
        val primera = fase != Fase.DENTRO || cuenta == null
        fase = Fase.DENTRO
        if (primera) { if (entera) cargar(); secciones?.extensiones?.cargar(callada = true) }
    }

    private fun vaciar() { carga?.cancel(); vida?.cancel(); vida = null; secciones = null; local = null; persona = null; cuenta = null; resumen = null; fallo = null; cargando = false }

    fun cargar() {
        carga?.cancel()
        val l = local ?: return
        carga = viewModelScope.launch {
            cargando = true; fallo = null
            try {
                // Lo de la última vez, si no hay conexión. Lo que caduca en minutos no se enseña.
                cuenta = l.recordar("cuenta", Cuenta.serializer()) { leerCuenta(); (cuenta ?: throw SinRed()).copy(sesiones = null, espacio = null) }.copy(sesiones = cuenta?.sesiones, espacio = cuenta?.espacio)
                resumen = l.recordar("resumen", Resumen.serializer()) { nube.resumen() }.let { if (l.sinRed) it.copy(proyectos = try { l.proyectos() } catch (_: SinRed) { emptyList() }, comandos = emptyList(), invitaciones = 0, terminal = false) else it }
            }
            catch (e: CancellationException) { throw e }
            catch (e: Exception) { fallo = explicar(e) }
            cargando = false
        }
    }

    /** Los créditos cambian mientras trabajan las IA: se vuelven a mirar cuando se enseñan. */
    fun ponerCreditos() { val id = persona; viewModelScope.launch { val c = try { nube.creditos() } catch (e: CancellationException) { throw e } catch (_: Exception) { null }; if (c != null && persona == id) resumen = resumen?.copy(creditos = c) } }

    private suspend fun leerCuenta() {
        val perfil = nube.perfil()
        val usuario = nube.usuario ?: return
        val antes = cuenta
        cuenta = Cuenta(perfil, nube.foto(perfil.avatar), usuario.email.orEmpty(), usuario.newEmail, nube.tieneClave, nube.tieneGoogle, antes?.admin ?: nube.esAdmin(), nube.esDev(), antes?.dosPasos, antes?.sesiones, antes?.espacio)
    }

    /** Lo que solo hace falta en Ajustes. */
    fun cargarSeguridad() = viewModelScope.launch {
        val id = persona
        suspend fun <T> pon(leer: suspend () -> T, guardar: Cuenta.(T) -> Cuenta) {
            val valor = runCatching { leer() }.onFailure { if (it is CancellationException) throw it }.getOrNull() ?: return
            if (persona == id) cuenta = cuenta?.guardar(valor)
        }
        launch { pon({ nube.factorActivo() != null }) { copy(dosPasos = it) } }
        launch { pon({ nube.sesiones() }) { copy(sesiones = it) } }
        launch { pon({ nube.espacio() }) { copy(espacio = it) } }
    }

    private fun explicar(e: Throwable, accion: Accion = Accion.OTRA) = mensajeError(e.message, (e as? RestException)?.statusCode, accion)

    // Las acciones siguen aunque se cambie de pantalla.
    private suspend fun intenta(accion: Accion = Accion.OTRA, hacer: suspend () -> Aviso): Aviso = viewModelScope.async {
        try { hacer() } catch (e: CancellationException) { throw e } catch (e: Exception) { Aviso(explicar(e, accion), true) }
    }.await()
    private fun mal(texto: String) = Aviso(texto, true)

    // ---- Acceso ----
    suspend fun entrar(texto: String, clave: String, recordar: Boolean): Aviso {
        avisoAcceso = null
        val correo = correoDeAcceso(texto) ?: return mal("Escribe un correo válido.")
        if (clave.isEmpty()) return mal("Escribe tu contraseña.")
        nube.recordar = recordar
        return intenta(Accion.ENTRAR) { nube.entrar(correo, clave); Aviso("Acceso confirmado.") }
    }
    suspend fun entrarConGoogle(recordar: Boolean): Aviso {
        avisoAcceso = null
        nube.recordar = recordar
        return intenta { nube.entrarConGoogle(); Aviso("Termina de entrar en el navegador. Volverás aquí solo.") }
    }
    /** Ficha de la Store que pidió un enlace y aún no se ha enseñado. Espera a que se entre en la cuenta. */
    var ficha by mutableStateOf<String?>(null)
    fun recibir(enlace: String?) { fichaDeEnlace(enlace)?.let { ficha = it } ?: volverDeGoogle(enlace) }
    /** Vuelta del navegador. */
    fun volverDeGoogle(enlace: String?) {
        if (fase == Fase.DENTRO) return
        val codigo = codigoDeEnlace(enlace)
        if (codigo == null) { avisoAcceso = mal(if (enlace?.contains("error=server_error") == true) "El acceso con Google no funciona ahora. Entra con tu correo; si nunca pusiste contraseña, créala con «¿La olvidaste?»." else "No se completó el acceso con Google."); return }
        avisoAcceso = Aviso("Comprobando tu acceso…")
        viewModelScope.launch {
            try { nube.terminarGoogle(codigo) } catch (e: CancellationException) { throw e } catch (e: Exception) { avisoAcceso = mal("Ese acceso ya no es válido. Vuelve a intentarlo.") }
        }
    }
    suspend fun registrar(correo: String, usuario: String, clave: String): Aviso {
        avisoAcceso = null
        if (!correoValido(correo.trim())) return mal("Escribe un correo válido.")
        if (!usuarioValido(usuario)) return mal("El nombre de usuario lleva de 3 a 20 letras minúsculas, números, punto o guion bajo.")
        if (clave.length < CLAVE_MINIMA) return mal("La contraseña necesita $CLAVE_MINIMA caracteres o más.")
        return intenta(Accion.REGISTRO) {
            if (!nube.nombreLibre(usuario)) return@intenta mal("Ese nombre de usuario ya está en uso.")
            nube.registrar(correo.trim(), clave, usuario)
            Aviso("Si el correo puede registrarse, te llegará un enlace de verificación. Ábrelo y vuelve para entrar.")
        }
    }
    suspend fun recuperar(correo: String): Aviso {
        avisoAcceso = null
        if (!correoValido(correo.trim())) return mal("Escribe un correo válido.")
        return intenta { nube.recuperar(correo.trim()); Aviso("Si el correo tiene cuenta, te llegará un enlace para cambiar la contraseña.") }
    }
    suspend fun comprobarCodigo(codigo: String) = intenta { nube.comprobarCodigo(codigo); Aviso("Código correcto.") }
    fun reintentar() { fase = Fase.CARGANDO; viewModelScope.launch { try { nube.reintentar() } catch (e: CancellationException) { throw e } catch (e: Exception) { if (fase == Fase.CARGANDO) fase = Fase.SIN_RED } } }

    // Sin conexión también hay que poder salir: se borra la sesión de este móvil.
    override suspend fun quedaSinSubir(): Boolean {
        val t = secciones?.taller; val l = local ?: return false
        withTimeoutOrNull(5000) { t?.guardar(); l.reconectar() }
        return l.porSubir || t != null && t.estado !in listOf(com.icegloo.app.secciones.Estado.GUARDADO, com.icegloo.app.secciones.Estado.SIN_PERMISO, com.icegloo.app.secciones.Estado.SIN_ACCESO)
    }
    override fun salir() { viewModelScope.launch { local?.let { carga?.cancel(); vida?.cancel(); it.olvidar() }; runCatching { nube.salir() }.onFailure { if (it is CancellationException) throw it; nube.olvidarSesion() } } }

    // ---- Ajustes ----
    override suspend fun guardarPerfil(usuario: String, nombre: String, bio: String): Aviso {
        if (!usuarioValido(usuario)) return mal("El nombre de usuario lleva de 3 a 20 letras minúsculas, números, punto o guion bajo.")
        return intenta {
            try { nube.guardarPerfil(usuario, nombre.trim(), bio.trim()) }
            catch (e: RestException) {
                val texto = e.message.orEmpty()
                if ("23505" in texto || "duplicate" in texto) return@intenta mal("Ese nombre de usuario ya está en uso.")
                if ("reservado" in texto) return@intenta mal("Ese nombre de usuario está reservado.")
                throw e
            }
            leerCuenta(); Aviso("Perfil guardado.")
        }
    }
    override suspend fun cambiarFoto(imagen: Uri?): Aviso = intenta {
        val jpeg = imagen?.let { recortarFoto(getApplication<Application>().contentResolver, it) ?: return@intenta mal("No se pudo leer esa imagen. Prueba con otra.") }
        nube.cambiarFoto(cuenta?.perfil?.avatar, jpeg); leerCuenta()
        Aviso(if (jpeg == null) "Foto quitada." else "Foto guardada.")
    }
    private suspend fun claveMala(clave: String): Aviso? = try { nube.claveCorrecta(clave); null } catch (e: RestException) {
        if (e.statusCode == 429) Aviso(explicar(e), true) else mal("La contraseña actual no es correcta.")
    }
    override suspend fun cambiarCorreo(nuevo: String, clave: String): Aviso {
        val correo = nuevo.trim().lowercase()
        if (!correoValido(correo) || correo == cuenta?.correo) return mal("Escribe un correo nuevo válido.")
        return intenta {
            if (cuenta?.tieneClave == true) claveMala(clave)?.let { return@intenta it }
            nube.cambiarCorreo(correo); leerCuenta()
            Aviso("Revisa tu correo actual y el nuevo para confirmar el cambio.")
        }
    }
    override suspend fun cambiarClave(actual: String, nueva: String, repetida: String): Aviso {
        if (nueva.length < CLAVE_MINIMA) return mal("La contraseña nueva necesita $CLAVE_MINIMA caracteres o más.")
        if (nueva != repetida) return mal("Las dos contraseñas nuevas no coinciden.")
        return intenta {
            if (cuenta?.tieneClave == true) claveMala(actual)?.let { return@intenta it }
            nube.cambiarClave(nueva); Aviso("Contraseña actualizada.")
        }
    }
    override suspend fun empezarDosPasos() = try { Result.success(viewModelScope.async { runCatching { nube.empezarDosPasos() } }.await().getOrThrow()) } catch (e: CancellationException) { throw e } catch (e: Exception) { Result.failure(Exception(explicar(e))) }
    override suspend fun activarDosPasos(alta: AltaDosPasos, codigo: String) = intenta { nube.comprobarCodigo(codigo, alta.factor); cuenta = cuenta?.copy(dosPasos = true); Aviso("Verificación en dos pasos activada.") }
    override suspend fun quitarDosPasos(codigo: String) = intenta { nube.comprobarCodigo(codigo); nube.quitarDosPasos(); cuenta = cuenta?.copy(dosPasos = false); Aviso("Verificación en dos pasos quitada.") }
    override suspend fun cerrarOtras() = intenta { nube.cerrarOtras(); cuenta = cuenta?.copy(sesiones = nube.sesiones()); Aviso("Se han cerrado las demás sesiones. Pueden tardar hasta una hora en dejar de funcionar.") }
    /** Al dejar la app se guarda lo que estuviera escrito en Studio. */
    fun guardarStudio() { val t = secciones?.taller ?: return; viewModelScope.launch { t.guardar() } }
    override suspend fun borrarPaginas(): Aviso { android.webkit.WebStorage.getInstance().deleteAllData(); val app = getApplication<IceApp>(); kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.IO) { app.bibliotecas.vaciar() }; return Aviso("Datos de las páginas borrados.") }
    override fun ponerApariencia(valor: Apariencia) { apariencia = valor; ajustes.edit().putString("tema", valor.name).apply() }
}
