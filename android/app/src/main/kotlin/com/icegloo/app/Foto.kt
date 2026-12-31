package com.icegloo.app

import android.content.ContentResolver
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.media.ExifInterface
import android.net.Uri
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream

private const val LADO = 400

/** Recorta la foto en cuadrado y la reduce en el móvil. Al rehacerla se pierde la ubicación que pueda llevar. */
suspend fun recortarFoto(archivos: ContentResolver, uri: Uri, formato: Bitmap.CompressFormat = Bitmap.CompressFormat.JPEG): ByteArray? = withContext(Dispatchers.IO) {
    runCatching {
        val medida = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        archivos.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, medida) }
        val corto = minOf(medida.outWidth, medida.outHeight)
        if (corto <= 0) return@runCatching null
        val giro = archivos.openInputStream(uri)?.use {
            when (ExifInterface(it).getAttributeInt(ExifInterface.TAG_ORIENTATION, 1)) { 6 -> 90f; 3 -> 180f; 8 -> 270f; else -> 0f }
        } ?: 0f
        val opciones = BitmapFactory.Options().apply { inSampleSize = Integer.highestOneBit((corto / LADO).coerceAtLeast(1)) }
        val imagen = archivos.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, opciones) } ?: return@runCatching null
        val lado = minOf(imagen.width, imagen.height)
        val cambio = Matrix().apply { val e = LADO.toFloat() / lado; postScale(e, e); postRotate(giro) }
        val lista = Bitmap.createBitmap(imagen, (imagen.width - lado) / 2, (imagen.height - lado) / 2, lado, lado, cambio, true)
        ByteArrayOutputStream().also { lista.compress(formato, 88, it) }.toByteArray()
    }.getOrNull()
}
