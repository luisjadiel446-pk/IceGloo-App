package com.icegloo.app.logica

/* Reglas del Studio: nombres, árbol, colores del código y unión de cambios. Probadas en EstudioTest. */

/** Un proyecto con sus archivos, tal como se edita. */
data class Contenido(val nombre: String, val principal: String?, val archivos: Map<String, String>)

fun nombreArchivoValido(nombre: String) = Regex("[A-Za-z0-9_. /-]{1,80}").matches(nombre) &&
    nombre.split("/").none { it.isBlank() || it == "." || it == ".." } && nombre !in setOf("__proto__", "constructor", "prototype")

fun extension(nombre: String) = nombre.substringAfterLast('.', "").lowercase()
fun esTexto(nombre: String) = extension(nombre) in setOf("html", "htm", "css", "js", "mjs", "ts", "json", "md", "txt", "py", "svg", "xml", "csv")

fun archivoPrincipal(c: Contenido): String? = c.principal?.takeIf { it in c.archivos } ?: "index.html".takeIf { it in c.archivos } ?: c.archivos.keys.minOrNull()

/** Une lo que llega del servidor sin tocar lo que aquí aún no se ha guardado. [base] es lo último que se sabía guardado. */
fun unir(mio: Contenido, base: Contenido, remoto: Contenido): Contenido {
    val archivos = mio.archivos.toMutableMap()
    for (nombre in base.archivos.keys + remoto.archivos.keys) {
        if (mio.archivos[nombre] != base.archivos[nombre]) continue
        val nuevo = remoto.archivos[nombre]
        if (nuevo != null) archivos[nombre] = nuevo else archivos.remove(nombre)
    }
    return Contenido(if (mio.nombre == base.nombre) remoto.nombre else mio.nombre, if (mio.principal == base.principal) remoto.principal else mio.principal, archivos)
}

/** Una línea del explorador. [ruta] acaba en «/» si es una carpeta. */
data class Rama(val ruta: String, val nombre: String, val nivel: Int, val carpeta: Boolean)

fun arbol(nombres: Collection<String>, cerradas: Set<String>, dentro: String = "", nivel: Int = 0): List<Rama> {
    val (con, sin) = nombres.partition { '/' in it.removePrefix(dentro) }
    val carpetas = con.groupBy { it.removePrefix(dentro).substringBefore('/') }.toSortedMap()
    return carpetas.flatMap { (nombre, hijos) ->
        val ruta = "$dentro$nombre/"
        listOf(Rama(ruta, nombre, nivel, true)) + if (ruta in cerradas) emptyList() else arbol(hijos, cerradas, ruta, nivel + 1)
    } + sin.sorted().map { Rama(it, it.removePrefix(dentro), nivel, false) }
}

enum class Tinta { COMENTARIO, TEXTO, PALABRA, NUMERO, ETIQUETA, ATRIBUTO }
data class Tramo(val desde: Int, val hasta: Int, val tinta: Tinta)

private const val PALABRAS = "async|await|break|case|catch|class|const|continue|default|delete|do|else|export|extends|false|finally|for|from|function|if|import|in|instanceof|let|new|null|of|return|static|super|switch|this|throw|true|try|typeof|undefined|var|void|while|yield|interface|type|enum|implements|as"
private const val PALABRAS_PY = "and|as|assert|async|await|break|class|continue|def|del|elif|else|except|False|finally|for|from|global|if|import|in|is|lambda|None|nonlocal|not|or|pass|raise|return|True|try|while|with|yield"
private const val COMILLAS = """"(?:\\.|[^"\\\n])*+"?|'(?:\\.|[^'\\\n])*+'?"""
private const val CIFRA = """\b\d[\w.]*"""
// Cada regla tiene un grupo por color, en este orden. Las repeticiones «*+» y los topes evitan que un texto raro cuelgue o cierre el editor.
private val REGLAS: Map<String, Pair<Regex, List<Tinta>>> = run {
    val js = Regex("""(//[^\n]*|/\*[\s\S]*?(?:\*/|$))|($COMILLAS|`(?:\\.|[^`\\])*+`?)|\b($PALABRAS)\b|($CIFRA)""") to listOf(Tinta.COMENTARIO, Tinta.TEXTO, Tinta.PALABRA, Tinta.NUMERO)
    val html = Regex("""(<!--[\s\S]*?(?:-->|$))|("[^"<>]*"|'[^'<>]*')(?=[^<>]{0,500}>)|(</?[A-Za-z][\w-]*|/?>|<!\w+)|((?<![\w:-])[\w:-]++(?=\s{0,20}=\s{0,20}["']))""") to listOf(Tinta.COMENTARIO, Tinta.TEXTO, Tinta.ETIQUETA, Tinta.ATRIBUTO)
    val css = Regex("""(/\*[\s\S]*?(?:\*/|$))|($COMILLAS)|(@[\w-]+|[.#][A-Za-z][\w-]*+(?=[^;{}]{0,300}\{))|((?<![\w-])[\w-]++(?=\s{0,20}:[^{}]{0,300}[;}]))|(#[0-9a-fA-F]{3,8}\b|\b\d[\w.%]*)""") to listOf(Tinta.COMENTARIO, Tinta.TEXTO, Tinta.ETIQUETA, Tinta.ATRIBUTO, Tinta.NUMERO)
    val json = Regex("""("(?:\\.|[^"\\\n])*+"(?=\s{0,20}:))|($COMILLAS)|\b(true|false|null)\b|(-?$CIFRA)""") to listOf(Tinta.ATRIBUTO, Tinta.TEXTO, Tinta.PALABRA, Tinta.NUMERO)
    val py = Regex("""(#[^\n]*)|("{3}[\s\S]*?(?:"{3}|$)|$COMILLAS)|\b($PALABRAS_PY)\b|($CIFRA)""") to listOf(Tinta.COMENTARIO, Tinta.TEXTO, Tinta.PALABRA, Tinta.NUMERO)
    val md = Regex("""(?m)(^#{1,6} [^\n]*)|(`[^`\n]*`)|(\[[^\]\n]{0,300}]\([^)\n]{0,2000}\))""") to listOf(Tinta.ETIQUETA, Tinta.TEXTO, Tinta.ATRIBUTO)
    mapOf("js" to js, "mjs" to js, "ts" to js, "html" to html, "htm" to html, "svg" to html, "xml" to html, "css" to css, "json" to json, "py" to py, "md" to md)
}
/** A partir de aquí colorear haría lenta la escritura. */
const val MAXIMO_COLOREADO = 40_000

fun colorear(texto: String, nombre: String): List<Tramo> {
    val (regla, tintas) = REGLAS[extension(nombre)] ?: return emptyList()
    if (texto.length > MAXIMO_COLOREADO) return emptyList()
    // Lo que no dé tiempo se queda sin color: nunca frena la escritura.
    val fin = System.nanoTime() + 400_000_000
    return regla.findAll(texto).takeWhile { System.nanoTime() < fin }.mapNotNull { hallado ->
        val i = tintas.indices.firstOrNull { hallado.groups[it + 1] != null } ?: return@mapNotNull null
        hallado.groups[i + 1]!!.range.let { Tramo(it.first, it.last + 1, tintas[i]) }
    }.toList()
}

/** Los caracteres invisibles pueden disfrazar un comando: se muestran. */
fun visible(texto: String) = buildString {
    texto.codePoints().forEach { c ->
        val tipo = Character.getType(c).toByte()
        if (c != '\n'.code && (tipo == Character.CONTROL || tipo == Character.FORMAT || tipo == Character.LINE_SEPARATOR || tipo == Character.PARAGRAPH_SEPARATOR)) append("\\u{").append(c.toString(16)).append('}')
        else appendCodePoint(c)
    }
}

/** Para pegar un nombre en la terminal sin que lo interprete. */
fun entreComillas(texto: String) = "'" + texto.replace(Regex("\\p{Cntrl}"), " ").replace("'", "'\\''") + "'"

/** Una casilla de CSV. Lo que empieza como una fórmula se neutraliza: Excel la ejecutaría. */
fun casilla(texto: String) = "\"" + (if (texto.firstOrNull() in setOf('=', '+', '-', '@', '\t', '\r')) "'$texto" else texto).replace("\"", "\"\"") + "\""

val PLANTILLA = Contenido("Mi sitio", "index.html", mapOf(
    "index.html" to """<!doctype html>
<html lang="es">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Mi sitio</title>
  <link rel="stylesheet" href="styles.css">
</head>
<body>
  <main>
    <h1>Mi sitio</h1>
    <button id="boton" type="button">Contar</button>
    <p id="texto"></p>
  </main>
  <script src="app.js"></script>
</body>
</html>
""",
    "styles.css" to """body { font-family: system-ui, sans-serif; background: #10121a; color: #fff; display: grid; place-items: center; min-height: 100vh; margin: 0; text-align: center; }
button { padding: 12px 20px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: inherit; }
""",
    "app.js" to """const boton = document.querySelector("#boton");
const texto = document.querySelector("#texto");
let cuenta = Number(localStorage.getItem("cuenta") || 0);
const mostrar = () => (texto.textContent = "Has contado " + cuenta);

boton.addEventListener("click", () => {
  cuenta += 1;
  localStorage.setItem("cuenta", cuenta);
  mostrar();
});
mostrar();
""",
))
