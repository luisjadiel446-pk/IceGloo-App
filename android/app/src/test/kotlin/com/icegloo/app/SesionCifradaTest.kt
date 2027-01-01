package com.icegloo.app

import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.icegloo.app.datos.SesionCifrada
import io.github.jan.supabase.auth.SessionManager
import io.github.jan.supabase.auth.user.UserSession
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import javax.crypto.KeyGenerator

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36])
class SesionCifradaTest {
    private class Antes(var hay: UserSession? = null) : SessionManager {
        override suspend fun saveSession(session: UserSession) { hay = session }
        override suspend fun loadSession(): UserSession = checkNotNull(hay)
        override suspend fun deleteSession() { hay = null }
    }
    private val ajustes = ApplicationProvider.getApplicationContext<Context>().getSharedPreferences("prueba", Context.MODE_PRIVATE)
    private val sesion = UserSession(accessToken = "acceso-secreto", refreshToken = "renovar-secreto", expiresIn = 3600, tokenType = "bearer", user = null)
    private val clave = KeyGenerator.getInstance("AES").apply { init(256) }.generateKey()

    @Test fun `la sesion de antes pasa a estar cifrada sin volver a entrar`() = runBlocking {
        val antes = Antes(sesion); val s = SesionCifrada(ajustes, antes) { clave }
        assertEquals("renovar-secreto", s.loadSession().refreshToken)
        assertNull(antes.hay)
        assertFalse(ajustes.all.values.any { "secreto" in it.toString() }); assertEquals(1, ajustes.all.size)
        val otra = SesionCifrada(ajustes, antes) { clave }.loadSession()
        assertEquals(sesion.accessToken to sesion.expiresAt, otra.accessToken to otra.expiresAt)
        s.deleteSession(); assertTrue(ajustes.all.isEmpty())
        assertTrue(runCatching { s.loadSession() }.isFailure)
    }
    @Test fun `si el almacen del movil falla se sigue como antes`() = runBlocking {
        val antes = Antes(); val s = SesionCifrada(ajustes, antes) { error("sin almacén") }
        s.saveSession(sesion); assertEquals(sesion, antes.hay); assertEquals(sesion, s.loadSession())
    }
    @Test fun `con otra clave no se abre`() = runBlocking {
        SesionCifrada(ajustes, Antes()) { clave }.saveSession(sesion)
        assertTrue(runCatching { SesionCifrada(ajustes, Antes()) { KeyGenerator.getInstance("AES").apply { init(256) }.generateKey() }.loadSession() }.isFailure)
    }
}
