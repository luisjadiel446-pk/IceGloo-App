package com.icegloo.app

import com.icegloo.app.datos.versionPublicada
import com.icegloo.app.logica.*
import org.junit.Assert.*
import org.junit.Test
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset

class LogicaTest {
    @Test fun `el correo admite cuentas de administracion`() {
        assertEquals("admin3@admin.icegloo.invalid", correoDeAcceso(" Admin3 "))
        assertEquals("ana@correo.com", correoDeAcceso("ana@correo.com "))
        for (malo in listOf("admin9", "ana", "ana@", "a b@c.d", "")) assertNull(malo, correoDeAcceso(malo))
    }
    @Test fun `nombres de usuario`() {
        assertTrue(usuarioValido("ana_01.b"))
        for (malo in listOf("ab", "Ana", "ana maria", "ñandu", "a".repeat(21))) assertFalse(malo, usuarioValido(malo))
    }
    @Test fun `fuerza de la clave`() {
        assertEquals(0, fuerzaClave(""))
        assertEquals(1, fuerzaClave("Corta1!"))
        assertEquals(1, fuerzaClave("aaaaaaaaaaaaaaaaaa"))
        assertEquals(2, fuerzaClave("abcdefghijkl"))
        assertEquals(5, fuerzaClave("Caballo-Verde-2026"))
    }
    @Test fun `solo vale el enlace propio con codigo`() {
        assertEquals("abc-123_XYZ", codigoDeEnlace("icegloo://login?code=abc-123_XYZ"))
        assertEquals("abc-123_XYZ", codigoDeEnlace("icegloo://login?a=b&code=abc-123_XYZ"))
        for (malo in listOf(null, "", "icegloo://login", "icegloo://otro?code=abcdefgh", "https://login?code=abcdefgh", "icegloo://login?code=corto", "icegloo://login?code=<script>", "icegloo://login?error=access_denied", "no es % un enlace"))
            assertNull(malo, codigoDeEnlace(malo))
    }
    @Test fun `enlace compartido de la Store`() {
        val id = "0b4580a5-cb35-4287-ba5a-4c85a69e3a13"
        assertEquals(id, fichaDeEnlace("icegloo://app?id=$id")); assertEquals(id, fichaDeEnlace("icegloo://app/?id=${id.uppercase()}"))
        for (malo in listOf(null, "", "icegloo://app", "icegloo://app?id=1", "icegloo://login?id=$id", "https://app?id=$id", "icegloo://app?id=$id&x=1", "icegloo://app?id=$id\n")) assertNull(malo, fichaDeEnlace(malo))
    }
    @Test fun `versiones nuevas`() {
        for ((publicada, actual) in listOf("v3.0.0-beta.8" to "3.0.0 beta 7", "v3.0.0-beta.10" to "3.0.0 beta 9", "v3.0.0" to "3.0.0 beta 99", "v3.0.1-beta.1" to "3.0.0", "3.10.0" to "3.9.9")) assertTrue(publicada, esVersionNueva(publicada, actual))
        for ((publicada, actual) in listOf("v3.0.0-beta.7" to "3.0.0 beta 7", "v3.0.0-beta.7" to "3.0.0 beta 8", "v3.0.0-beta.7" to "3.0.0", "v2.9.9" to "3.0.0 beta 1", "otra" to "3.0.0", null to "3.0.0", "v3.0.0" to "?")) assertFalse("$publicada", esVersionNueva(publicada, actual))
        assertEquals("3.0.0 beta 8", versionPublicada("""{"tag_name":"v3.0.0-beta.8","assets":[{"name":"IceGloo.apk"}]}"""))
        for (malo in listOf("", "{}", """{"message":"API rate limit exceeded"}""", """{"tag_name":"v9.0.0","assets":[]}""", """{"tag_name":"nada","assets":[{"name":"IceGloo.apk"}]}""")) assertNull(malo, versionPublicada(malo))
    }
    @Test fun `errores comprensibles`() {
        assertTrue("Revisa el correo" in mensajeError("Invalid login credentials", 400, Accion.ENTRAR))
        assertTrue("Confirma tu correo" in mensajeError("Email not confirmed", 400, Accion.ENTRAR))
        assertTrue("varios intentos" in mensajeError(null, 429, Accion.ENTRAR))
        assertTrue("No hay conexión" in mensajeError("Unable to resolve host", null))
        assertTrue("código" in mensajeError("Invalid TOTP code entered", 422))
    }
    @Test fun `dispositivos de las sesiones`() {
        assertEquals(Dispositivo("Pixel 8 · app 3.0.0", true), dispositivo("IceGloo/3.0.0 (Android 15; Pixel 8)"))
        assertEquals(Dispositivo("Windows · Edge", false), dispositivo("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 Edg/140.0"))
        assertEquals(Dispositivo("iPhone · Safari", true), dispositivo("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile Safari/604.1"))
        assertEquals("Dispositivo desconocido", dispositivo("").nombre)
    }
    @Test fun `tiempo transcurrido`() {
        val ahora = Instant.parse("2026-12-31T12:00:00Z")
        fun t(s: String) = hace(Instant.parse(s), ahora, ZoneOffset.UTC)
        assertEquals("Ahora", t("2026-12-31T12:00:30Z"))
        assertEquals("Hace 5 min", t("2026-12-31T11:55:00Z"))
        assertEquals("Hace 3 h", t("2026-12-31T09:00:00Z"))
        assertEquals("Ayer", t("2026-12-30T11:00:00Z"))
        assertEquals("Hace 4 días", t("2026-12-27T11:00:00Z"))
        assertTrue(t("2026-05-02T11:00:00Z").startsWith("2 may"))
    }
    @Test fun `tamano legible`() {
        assertEquals("0 B", tamano(0)); assertEquals("1,5 KB", tamano(1536)); assertEquals("12 MB", tamano(12L * 1024 * 1024)); assertEquals("5 GB", tamano(ESPACIO_GRATIS))
    }
    @Test fun `actividad por dia`() {
        val hoy = LocalDate.parse("2026-12-31")
        assertEquals(listOf(1, 0, 2), porDia(listOf("2026-12-31T01:00:00Z", "2026-12-31T02:00:00Z", "2026-12-29T02:00:00Z", "2026-12-01T02:00:00Z").map(Instant::parse), 3, hoy, ZoneOffset.UTC))
    }
    @Test fun `precios de los planes`() {
        assertEquals(listOf(0, 39, 89), PLANES.map { it.alMes(true) })
        assertEquals(listOf(0, 49, 111), PLANES.map { it.alMes(false) })
    }
}
