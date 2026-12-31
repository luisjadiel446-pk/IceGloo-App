package com.icegloo.app.secciones

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.icegloo.app.datos.Explicado
import com.icegloo.app.datos.Fuente
import com.icegloo.app.logica.mensajeError
import com.icegloo.app.ui.Aviso
import io.github.jan.supabase.exceptions.RestException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch

fun explicar(e: Throwable): String = if (e is Explicado) e.message!! else {
    val texto = e.message.orEmpty()
    when {
        "ICE: " in texto -> Regex("ICE: (.+)").find(texto)!!.groupValues[1].trim()
        "Máximo" in texto -> Regex("Máximo [\\w ]+").find(texto)!!.value + "."
        "23505" in texto || "duplicate" in texto -> "Eso ya existe."
        "42501" in texto || "row-level security" in texto -> "No tienes permiso para hacer eso."
        "23514" in texto || "check constraint" in texto -> "Algo es demasiado largo o no es válido."
        else -> mensajeError(texto, (e as? RestException)?.statusCode)
    }
}

/** Lo común a todas las secciones: cargar, hacer algo y avisar. */
abstract class Seccion(protected val f: Fuente, protected val ambito: CoroutineScope) {
    var aviso by mutableStateOf<Aviso?>(null)
    var cargando by mutableStateOf(false); private set
    var ocupado by mutableStateOf(false); private set
    /** true cuando ya se ha cargado alguna vez. */
    var lista by mutableStateOf(false); private set
    private var carga: Job? = null

    protected abstract suspend fun leer()

    /** Con [callada], un fallo no tapa lo que ya se ve: sirve para las actualizaciones periódicas. */
    fun cargar(callada: Boolean = false): Job {
        carga?.takeIf { it.isActive && callada }?.let { return it }
        carga?.cancel()
        return ambito.launch {
            if (!callada) { cargando = true; aviso = null }
            try { leer(); lista = true; if (aviso?.error == true && callada && !ocupado) aviso = null }
            catch (e: CancellationException) { throw e }
            catch (e: Exception) { if (!callada || !lista) aviso = Aviso(explicar(e), true) }
            finally { if (!callada) cargando = false }
        }.also { carga = it }
    }

    /** Hace algo una sola vez aunque se pulse dos. [hecho] es el aviso si sale bien. */
    fun hacer(hecho: String? = null, luego: () -> Unit = {}, accion: suspend () -> Unit): Job? {
        if (ocupado) return null
        ocupado = true; aviso = null
        return ambito.launch {
            try { accion(); aviso = hecho?.let { Aviso(it) }; luego() }
            catch (e: CancellationException) { throw e }
            catch (e: Exception) { aviso = Aviso(explicar(e), true) }
            finally { ocupado = false }
        }
    }
    fun fallo(texto: String) { aviso = Aviso(texto, true) }
}

/** Una por sesión: al salir se tiran todas y no queda nada de la cuenta anterior. */
class Secciones(f: Fuente, ambito: CoroutineScope, recuerdo: Recuerdo) {
    val taller = Taller(f, ambito, recuerdo)
    val tienda = Tienda(f, ambito)
    val biblioteca = Biblioteca(f, ambito)
    val grupos = Grupos(f, ambito)
    val equipo = EquipoIA(f, ambito)
    val colaborar = Colaborar(f, ambito)
    val conectores = Conectores(f, ambito)
    val termux = Termux(f, ambito)
    val admin = Admin(f, ambito)
    val extensiones = Extensiones(f, ambito, recuerdo)
}

/** Preferencias pequeñas de este móvil. */
interface Recuerdo { fun leer(nombre: String): String?; fun poner(nombre: String, valor: String?) }
