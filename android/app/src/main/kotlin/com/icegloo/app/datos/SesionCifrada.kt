package com.icegloo.app.datos

import android.content.SharedPreferences
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import io.github.jan.supabase.auth.SessionManager
import io.github.jan.supabase.auth.user.UserSession
import kotlinx.serialization.json.Json
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

private const val ALIAS = "icegloo-sesion"
private const val DATO = "sesion-cifrada"

/** Clave que no sale del chip de seguridad del móvil. */
private fun claveDelMovil(): SecretKey {
    (KeyStore.getInstance("AndroidKeyStore").apply { load(null) }.getKey(ALIAS, null) as? SecretKey)?.let { return it }
    return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore").apply {
        init(KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT).setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build())
    }.generateKey()
}

/**
 * Guarda la sesión cifrada. [anterior] es donde estaba sin cifrar: lo que hubiera se pasa aquí, para que nadie tenga que volver a entrar.
 * Si el almacén de claves del móvil falla, se sigue usando [anterior]: es preferible a cerrar la sesión en cada arranque.
 */
class SesionCifrada(private val ajustes: SharedPreferences, private val anterior: SessionManager, private val clave: () -> SecretKey = ::claveDelMovil) : SessionManager {
    private val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    override suspend fun saveSession(session: UserSession) {
        val cifrado = runCatching {
            val c = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.ENCRYPT_MODE, clave()) }
            Base64.encodeToString(c.iv + c.doFinal(json.encodeToString(UserSession.serializer(), session).encodeToByteArray()), Base64.NO_WRAP)
        }.getOrNull()
        if (cifrado == null) { ajustes.edit().remove(DATO).apply(); anterior.saveSession(session); return }
        ajustes.edit().putString(DATO, cifrado).apply()
        anterior.deleteSession()
    }

    override suspend fun loadSession(): UserSession {
        val guardado = ajustes.getString(DATO, null) ?: return anterior.loadSession().also { saveSession(it) }
        val b = Base64.decode(guardado, Base64.NO_WRAP)
        val c = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, clave(), GCMParameterSpec(128, b, 0, 12)) }
        return json.decodeFromString(UserSession.serializer(), c.doFinal(b, 12, b.size - 12).decodeToString())
    }

    override suspend fun deleteSession() { ajustes.edit().remove(DATO).apply(); anterior.deleteSession() }
}
