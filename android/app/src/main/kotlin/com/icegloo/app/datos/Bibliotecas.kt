package com.icegloo.app.datos

import okhttp3.Cache
import okhttp3.CacheControl
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import java.io.File
import java.io.IOException
import java.util.concurrent.TimeUnit

/** Bibliotecas y letras que las páginas cargan de internet. Se guarda una copia para que lo ya abierto siga funcionando sin conexión. */
class Bibliotecas(carpeta: File, tamano: Long = 200L * 1024 * 1024) {
    private val http = OkHttpClient.Builder().cache(Cache(carpeta, tamano)).connectTimeout(8, TimeUnit.SECONDS).build()
    fun vaciar() { runCatching { http.cache?.evictAll() } }

    /** null si no se puede servir desde aquí: entonces lo pide la propia página. */
    fun pedir(url: String, cabeceras: Map<String, String>): Response? {
        val pide = try { Request.Builder().url(url).apply { cabeceras.forEach { (k, v) -> if (k.lowercase() !in SUYAS) header(k, v) } }.build() } catch (_: IllegalArgumentException) { return null }
        val r = try { http.newCall(pide).execute() } catch (_: IOException) {
            try { return http.newCall(pide.newBuilder().cacheControl(CacheControl.FORCE_CACHE).build()).execute().let { if (it.isSuccessful) it else { it.close(); null } } } catch (_: IOException) { return null }
        }
        // Con una redirección las direcciones relativas cambiarían: se deja a la página, pero la copia ya queda hecha.
        if (r.isSuccessful && r.priorResponse == null) return r
        runCatching { if (r.isSuccessful) r.body.bytes() }; r.close(); return null
    }
    companion object {
        private val SUYAS = setOf("accept-encoding", "range", "cache-control", "pragma", "if-none-match", "if-modified-since")
        private val SITIOS = setOf("cdn.jsdelivr.net", "fastly.jsdelivr.net", "unpkg.com", "cdnjs.cloudflare.com", "esm.sh", "cdn.skypack.dev", "cdn.tailwindcss.com", "code.jquery.com", "ajax.googleapis.com", "fonts.googleapis.com", "fonts.gstatic.com", "stackpath.bootstrapcdn.com", "maxcdn.bootstrapcdn.com", "use.fontawesome.com")
        fun esBiblioteca(metodo: String, esquema: String?, sitio: String?) = metodo == "GET" && esquema == "https" && sitio?.lowercase() in SITIOS
    }
}
