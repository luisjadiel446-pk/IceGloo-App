package com.icegloo.app.datos

import com.icegloo.app.logica.nombreVersion
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import java.net.HttpURLConnection
import java.net.URL

const val DESCARGA = "https://github.com/luisjadiel446-pk/IceGloo-App/releases/latest/download/IceGloo.apk"
private const val ULTIMA = "https://api.github.com/repos/luisjadiel446-pk/IceGloo-App/releases/latest"

/** La última versión publicada en GitHub, como «3.0.0 beta 8». Null si no se pudo saber. No envía nada de la cuenta. */
suspend fun ultimaVersion(): String? = withContext(Dispatchers.IO) {
    runCatching {
        val red = URL(ULTIMA).openConnection() as HttpURLConnection
        try {
            red.connectTimeout = 15_000; red.readTimeout = 15_000; red.setRequestProperty("User-Agent", "IceGloo")
            versionPublicada(red.inputStream.bufferedReader().readText())
        } finally { red.disconnect() }
    }.getOrNull()
}

/** Lee la respuesta de GitHub. Una publicación sin el APK no cuenta. */
fun versionPublicada(respuesta: String): String? = runCatching {
    val datos = Json.parseToJsonElement(respuesta).jsonObject
    if (datos.getValue("assets").jsonArray.none { it.jsonObject["name"]?.jsonPrimitive?.content == "IceGloo.apk" }) null
    else nombreVersion(datos.getValue("tag_name").jsonPrimitive.content)
}.getOrNull()
