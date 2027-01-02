package com.icegloo.app.ui.pantallas

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import com.icegloo.app.datos.Creditos
import com.icegloo.app.logica.PLANES
import com.icegloo.app.logica.Plan
import com.icegloo.app.ui.*

@Composable
fun Planes(creditos: Creditos? = null) {
    var anual by rememberSaveable { mutableStateOf(true) }
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), Arrangement.spacedBy(16.dp)) {
        Titular("Planes", "Tus créditos de este mes y los planes que vendrán.")
        if (creditos != null) { MisCreditos(creditos); Seccion("Planes") }
        AvisoLinea(Aviso("Los cobros todavía no están activos. Los precios son orientativos y hoy nadie paga nada."))
        Selector(listOf("Mensual", "Anual · ahorra 20 %"), if (anual) 1 else 0) { anual = it == 1 }
        PLANES.forEach { TarjetaPlan(it, anual) }
    }
}

@Composable
private fun TarjetaPlan(plan: Plan, anual: Boolean) {
    val c = LocalColores.current
    Tarjeta(Modifier.fillMaxWidth(), luz = plan.destacado, relleno = 20.dp) {
        if (plan.destacado) Chapa("Recomendado", modifier = Modifier.padding(bottom = 10.dp))
        Text(plan.nombre, color = c.texto, style = Letra.titulo)
        Text(plan.para, color = c.suave, style = Letra.menor)
        Row(Modifier.padding(top = 10.dp), Arrangement.spacedBy(6.dp), Alignment.Bottom) {
            Row { Text("$", color = c.texto, style = Letra.cifra); CifraAnimada(plan.alMes(anual).toLong()) }
            Text(if (plan.anual == 0) "al mes" else if (anual) "al mes, pago anual" else "al mes", Modifier.padding(bottom = 6.dp), c.suave, style = Letra.menor)
        }
        Column(Modifier.padding(vertical = 14.dp), Arrangement.spacedBy(9.dp)) {
            plan.incluye.forEach { Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) { Icon(Iconos.Bien, null, Modifier.padding(top = 2.dp).size(17.dp), c.acento); Text(it, color = c.texto, style = Letra.cuerpo) } }
        }
        Boton("Próximamente", Modifier.fillMaxWidth(), if (plan.destacado) Tono.PRINCIPAL else Tono.BORDE, activo = false) {}
    }
}
