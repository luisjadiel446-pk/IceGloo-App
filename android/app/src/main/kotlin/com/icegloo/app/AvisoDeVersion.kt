package com.icegloo.app

import android.Manifest
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.job.JobInfo
import android.app.job.JobParameters
import android.app.job.JobScheduler
import android.app.job.JobService
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import com.icegloo.app.datos.ultimaVersion
import com.icegloo.app.logica.esVersionNueva
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch

/** Con la app cerrada, Android la despierta un momento un par de veces al día para mirar si hay versión nueva. Cada una se avisa una sola vez. */
class AvisoDeVersion : JobService() {
    private val ambito = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    override fun onStartJob(p: JobParameters): Boolean {
        ambito.launch { ultimaVersion()?.let { avisar(this@AvisoDeVersion, it) }; jobFinished(p, false) }
        return true
    }
    override fun onStopJob(p: JobParameters) = true
    override fun onDestroy() { ambito.cancel(); super.onDestroy() }

    companion object {
        private const val TAREA = 1; private const val CANAL = "versiones"; private const val HORAS = 12L
        fun programar(c: Context) {
            val s = c.getSystemService(JobScheduler::class.java) ?: return
            if (s.getPendingJob(TAREA) == null) s.schedule(JobInfo.Builder(TAREA, ComponentName(c, AvisoDeVersion::class.java)).setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY).setPeriodic(HORAS * 3_600_000).setPersisted(true).build())
        }
        fun puede(c: Context) = Build.VERSION.SDK_INT < 33 || c.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED
        /** Lo que ya se ha visto dentro de la app no se repite fuera. */
        fun yaVista(c: Context, version: String) { ajustes(c).edit().putString("version-avisada", version).apply(); gestor(c).cancel(TAREA) }
        private fun ajustes(c: Context) = c.getSharedPreferences("icegloo", Context.MODE_PRIVATE)
        private fun gestor(c: Context) = c.getSystemService(NotificationManager::class.java)

        fun avisar(c: Context, version: String, actual: String = BuildConfig.VERSION_NAME) {
            if (!esVersionNueva(version, actual) || ajustes(c).getString("version-avisada", null) == version || !puede(c)) return
            gestor(c).createNotificationChannel(NotificationChannel(CANAL, "Versiones nuevas", NotificationManager.IMPORTANCE_DEFAULT))
            val abrir = PendingIntent.getActivity(c, 0, Intent(c, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
            gestor(c).notify(TAREA, Notification.Builder(c, CANAL).setSmallIcon(R.drawable.aviso).setContentTitle("Nueva versión: IceGloo $version").setContentText("Toca para descargarla. Se instala encima de esta.").setContentIntent(abrir).setAutoCancel(true).build())
            ajustes(c).edit().putString("version-avisada", version).apply()
        }
    }
}
