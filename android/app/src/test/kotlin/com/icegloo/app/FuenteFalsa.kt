package com.icegloo.app

import com.icegloo.app.datos.*
import com.icegloo.app.logica.Contenido
import com.icegloo.app.logica.PLANTILLA
import com.icegloo.app.secciones.Plantilla
import com.icegloo.app.secciones.Recuerdo
import kotlinx.serialization.json.*
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset

private val AHORA = Instant.now()
private fun hace(segundos: Long) = AHORA.minusSeconds(segundos).toString()
val PUBLICACIONES = listOf(
    Publicacion("a", "yo", "Laberinto de hielo", "Escapa antes de que se derrita el suelo. Tres niveles y marcador.", "juego", files = listOf(Archivo("index.html", "yo/a/index.html")), downloads = 1240, rating = 4.6, votes = 38, version = "1.2"),
    Publicacion("b", "otra", "Panadería Sol", "Carta, horario y pedidos por mensaje.", "web", files = listOf(Archivo("index.html", "otra/b/index.html")), downloads = 87, rating = 4.0, votes = 2),
    Publicacion("c", "yo", "Marcador de pádel", "Lleva la cuenta desde el móvil.", "apk", files = listOf(Archivo("marcador.apk", "yo/c/marcador.apk")), version = "0.9", review = "pendiente"),
    Publicacion("d", "yo", "Linterna", "", "apk", files = listOf(Archivo("linterna.apk", "yo/d/linterna.apk")), review = "rechazado", nota = "Pide permisos que no necesita."),
)
val GRUPOS = listOf(Grupo("g1", "Estudio Norte", "Juegos pequeños los fines de semana", "yo"), Grupo("g2", "Clase de diseño", "Trabajos del trimestre", "bea"))

val EXTENSIONES = listOf(
    Agregado("x1", "Notas", "Notas para ti y un tablón para todos los que la usan.", "1.0", listOf("perfil"), "index.html"),
    Agregado("x2", "Aurora", "Verdes y violetas para toda la app.", "1.0", theme = Json.parseToJsonElement(Plantilla.ASPECTO.leer().getValue("extension.json")).jsonObject["tema"]!!.jsonObject),
    Agregado("x3", "Panel de grupos", "Tareas y calendario para cada grupo.", "2.1", listOf("grupos", "internet:api.ejemplo.com", "perfil"), "index.html", icon = Plantilla.SECCION.leer().getValue("icono.png")),
    Agregado("x4", "El tiempo", "La temperatura de tu ciudad, en Inicio.", "1.0", listOf("internet:api.open-meteo.com"), panel = "index.html", alto = 150),
    Agregado("x5", "Revisor", "Avisa de lo que conviene arreglar en un proyecto.", "1.0", listOf("proyectos"), tool = "index.html"),
)

/** Lo que una prueba no espera usar falla con su nombre. */
private fun nada(): Fuente = java.lang.reflect.Proxy.newProxyInstance(Fuente::class.java.classLoader, arrayOf(Fuente::class.java)) { _, m, _ -> throw UnsupportedOperationException(m.name) } as Fuente

open class FuenteFalsa : Fuente by nada() {
    val hechos = mutableListOf<String>()
    var servidor = ProyectoLleno("p1", "yo", "Laberinto de hielo", PLANTILLA.archivos + mapOf("js/juego.js" to "// Niveles\nconst nivel = 3;\nfunction empezar() {\n  return \"listo\";\n}\n", "img/logo.svg" to "<svg/>"), "index.html", false, hace(60))
    override val yo = "yo"
    override val correo = "ana@correo.com"
    override fun foto(ruta: String?): String? = null
    override fun enlaceArchivo(ruta: String) = "https://ejemplo.invalid/$ruta"
    override suspend fun proyectos() = listOf(Proyecto("p1", "yo".let { servidor.name }, "yo", false, hace(9000), servidor.cambiado), Proyecto("p2", "Web de la panadería", "yo", true, hace(90000), hace(4000)), Proyecto("p3", "Marcador", "bea", true, hace(90000), hace(80000)))
    override suspend fun proyecto(id: String): ProyectoLleno? = servidor.copy(id = id)
    override suspend fun cambiado(id: String): String? = servidor.cambiado
    override suspend fun guardar(id: String, poner: Map<String, String>, quitar: List<String>, nombre: String?, principal: String?): ProyectoLleno? {
        hechos += "guardar ${poner.keys.sorted()} $quitar"
        servidor = servidor.copy(files = servidor.files + poner - quitar.toSet(), name = nombre ?: servidor.name, principal = principal ?: servidor.principal, cambiado = Instant.parse(servidor.cambiado).plusSeconds(1).toString())
        return servidor
    }
    override fun soloAqui(id: String) = false
    override suspend fun crear(contenido: Contenido, equipo: Boolean, id: String?) = ProyectoLleno("nuevo", "yo", contenido.nombre, contenido.archivos, contenido.principal, equipo, hace(0)).also { servidor = it; hechos += "crear ${it.name}" }
    override suspend fun versiones(proyecto: String?, cuantas: Long) = listOf(Version(3, "p1", "js/juego.js", "yo", true, hace(300)), Version(2, "p1", "index.html", "yo", false, hace(4000)), Version(1, "p3", "styles.css", "bea", false, hace(90000)))
    override suspend fun invitados() = listOf(Invitado("p2", "bea@correo.com"), Invitado("p3", "ana@correo.com"))
    override suspend fun personas(ids: Collection<String>) = listOf(Perfil("yo", "ana_01", null, "Ana Ruiz"), Perfil("bea", "bea", null, "Bea Sol"), Perfil("leo", "leo_dev")).filter { it.id in ids }.associateBy { it.id }
    override suspend fun store() = PUBLICACIONES
    override suspend fun usos() = (0L..29).map { Uso("a", LocalDate.now(ZoneOffset.UTC).minusDays(it).toString(), (it * 7 + 3) % 19) }
    override suspend fun grupos() = GRUPOS
    override suspend fun miembros() = listOf(Miembro("g1", "yo", "owner"), Miembro("g1", "bea", "admin"), Miembro("g1", "leo", "viewer", "invited"), Miembro("g2", "bea", "owner"), Miembro("g2", "yo", "member", "invited"))
    override suspend fun proyectosDeGrupo(grupo: String) = listOf("p1")
    override suspend fun mensajesGrupo(grupo: String) = listOf(MensajeGrupo(1, "bea", "He subido el segundo nivel. ¿Lo pruebas?", hace(500)), MensajeGrupo(2, "yo", "Voy. El salto va mucho mejor ahora.", hace(300)), MensajeGrupo(3, "bea", "¡Genial! Me falta el sonido.", hace(60)))
    override suspend fun proyectoIA(): String? = "p1"
    override suspend fun mensajesIA(proyecto: String) = listOf(MensajeIA(1, null, "Tú", "@Claude revisa el menú del juego en móviles.", hace(900)), MensajeIA(2, "c1", "Claude", "Hecho: el menú ya cabe a 320 px. @Gemini, ¿pruebas el salto?", hace(700)), MensajeIA(3, "c2", "Gemini", "El salto funciona. Queda ajustar el sonido.", hace(100)))
    override suspend fun tareas(proyecto: String) = listOf(Tarea(1, "Ajustar el sonido del salto", "c2", "en_proceso"), Tarea(2, "Menú en pantallas pequeñas", "c1", "terminada"))
    override suspend fun memoria(proyecto: String) = Memoria("Juego de laberintos", "Menú", "Sonido")
    override suspend fun agentes(proyecto: String?) = listOf(Agente("c1", "Claude", "Revisa y coordina", true), Agente("c2", "Gemini", "", false, "gemini", "gemini-3-flash", "La clave ya no sirve."))
    override suspend fun apps() = listOf(AppConectada("c1", "Claude", true, false, hace(90000), hace(200)))
    override suspend fun conexiones(): List<ConexionMcp> = listOf(ConexionMcp("m1", "Documentación", "https://docs.ejemplo.com/mcp", List(4) { Herramienta("h$it") }, hace(7000)))
    var puestas = listOf(Puesta("x1", listOf("perfil")), Puesta("x2", emptyList()), Puesta("x3", listOf("grupos", "internet:api.ejemplo.com")))
    val datos = LinkedHashMap<Pair<Boolean, String>, JsonElement>()
    override suspend fun extensiones() = EXTENSIONES
    override suspend fun misExtensiones() = puestas
    override suspend fun agregarExtension(id: String, permisos: List<String>) { hechos += "agregar $id $permisos"; puestas = puestas.filter { it.extension != id } + Puesta(id, permisos) }
    override suspend fun quitarExtension(id: String) { hechos += "quitar $id"; puestas = puestas.filter { it.extension != id } }
    override suspend fun archivosExtension(id: String) = Plantilla.SECCION.leer()
    override suspend fun leerDatos(id: String, comun: Boolean, clave: String, exacta: Boolean) = datos.filter { (k, _) -> k.first == comun && if (exacta) k.second == clave else k.second.startsWith(clave) }.map { (k, v) -> DatoExtension(k.second, v, "ana_01", true, hace(1)) }
    override suspend fun escribirDato(id: String, comun: Boolean, clave: String, valor: JsonElement) { if (valor is JsonNull) datos.remove(comun to clave) else datos[comun to clave] = valor }
    override suspend fun publicarExtension(proyecto: String) = true.also { hechos += "publicar extensión $proyecto" }
    var registro: Registro? = null
    override suspend fun entrarExtension(id: String, aceptar: Boolean) = (registro ?: if (aceptar) Registro("r-$id", "c1") else null).also { registro = it }
    override suspend fun envios() = listOf(Envio("v1", "Radio Norte", "Emisoras del norte en directo.", "0.3", listOf("internet:api.radio.com", "perfil"), "pesada", "index.html", dueno = "leo", fecha = hace(3000)), Envio("v2", "Marea", "Azules suaves.", "1.0", status = "rechazado", nota = "El texto se lee mal en claro.", dueno = "yo", fecha = hace(9000)))
    override suspend fun archivosEnvio(id: String) = Plantilla.SECCION.leer()
    override suspend fun revisarEnvio(id: String, bien: Boolean, nota: String) { hechos += "revisar $id $bien $nota" }
    override suspend fun desarrolladores() = listOf(Desarrollador("leo_dev", hace(400000)))
    override suspend fun pros() = listOf(Desarrollador("ana_01", hace(5000)))
    override suspend fun ponerPro(usuario: String, si: Boolean) { hechos += "pro $usuario $si" }
    override suspend fun ponerDesarrollador(usuario: String, si: Boolean) { hechos += "dev $usuario $si" }
    override suspend fun terminales() = listOf(SesionTerminal("p1", false, Instant.now().toString(), "s1", "Android (Termux) · bash · localhost"))
    override suspend fun permisosTerminal() = listOf(PermisoTerminal("c2", "Gemini", "s1"))
    override suspend fun permitirTodo(id: Long): Boolean { hechos += "permitir $id"; return true }
    override suspend fun quitarPermiso(ia: String): Boolean { hechos += "quitar permiso $ia"; return true }
    override suspend fun comandos() = listOf(ComandoTerminal(1, "p1", "Claude", "npm test", "pendiente", creado = hace(5)), ComandoTerminal(0, "p1", "Claude", "ls -la", "terminado", "aprobado", "index.html\nstyles.css\n", 0, hace(400)))
    override suspend fun decidir(id: Long, si: Boolean): Boolean { hechos += "decidir $id $si"; return true }
    override suspend fun automaticos() = false
    override suspend fun compilaciones() = listOf(Compilacion("k2", "Laberinto", "listo", hace(4000), "windows"), Compilacion("k1", "Laberinto", "error", hace(9000)))
    override suspend fun compilar(proyecto: String, titulo: String, icono: ByteArray?, plataforma: String) { hechos += "compilar $proyecto $titulo $plataforma" }
    override suspend fun totales() = Totales(128, 2, 41, 1, 1)
    override suspend fun articulos(soloPendientes: Boolean, busca: String) = listOf(ArticuloAdmin("c", "Marcador de pádel", "Lleva la cuenta desde el móvil.", "apk", "0.9", PUBLICACIONES[2].files, false, "pendiente", "ana_01", hace(4000)))
}
class RecuerdoFalso : Recuerdo { val datos = HashMap<String, String?>(); override fun leer(nombre: String) = datos[nombre]; override fun poner(nombre: String, valor: String?) { datos[nombre] = valor } }
