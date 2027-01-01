using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace IceGloo;

/// <summary>Un proyecto con sus archivos, tal como se edita.</summary>
public record Contenido(string Nombre, string? Principal, ImmutableDictionary<string, string> Archivos);
/// <summary>Una línea del explorador. La ruta acaba en «/» si es una carpeta.</summary>
public record Rama(string Ruta, string Nombre, int Nivel, bool Carpeta);
public enum Tinta { Comentario, Texto, Palabra, Numero, Etiqueta, Atributo }
public readonly record struct Tramo(int Desde, int Hasta, Tinta Tinta);

/// <summary>Reglas del Studio: nombres, árbol, colores del código y unión de cambios.</summary>
public static class Estudio
{
    public static bool NombreArchivoValido(string nombre) => Regex.IsMatch(nombre, @"\A[A-Za-z0-9_. /-]{1,80}\z")
        && nombre.Split('/').All(x => !string.IsNullOrWhiteSpace(x) && x is not ("." or "..")) && nombre is not ("__proto__" or "constructor" or "prototype");
    public static string Extension(string nombre) { var i = nombre.LastIndexOf('.'); return i < 0 ? "" : nombre[(i + 1)..].ToLowerInvariant(); }
    public static bool EsTexto(string nombre) => Extension(nombre) is "html" or "htm" or "css" or "js" or "mjs" or "ts" or "json" or "md" or "txt" or "py" or "svg" or "xml" or "csv";
    public static string? ArchivoPrincipal(Contenido c) => c.Principal != null && c.Archivos.ContainsKey(c.Principal) ? c.Principal : c.Archivos.ContainsKey("index.html") ? "index.html" : c.Archivos.Keys.Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Une lo que llega del servidor sin tocar lo que aquí aún no se ha guardado. La base es lo último que se sabía guardado.</summary>
    public static Contenido Unir(Contenido mio, Contenido baseGuardada, Contenido remoto)
    {
        var archivos = mio.Archivos;
        foreach (var nombre in baseGuardada.Archivos.Keys.Union(remoto.Archivos.Keys))
        {
            if (mio.Archivos.GetValueOrDefault(nombre) != baseGuardada.Archivos.GetValueOrDefault(nombre)) continue;
            archivos = remoto.Archivos.TryGetValue(nombre, out var nuevo) ? archivos.SetItem(nombre, nuevo) : archivos.Remove(nombre);
        }
        return new(mio.Nombre == baseGuardada.Nombre ? remoto.Nombre : mio.Nombre, mio.Principal == baseGuardada.Principal ? remoto.Principal : mio.Principal, archivos);
    }

    public static List<Rama> Arbol(IEnumerable<string> nombres, IReadOnlySet<string> cerradas, string dentro = "", int nivel = 0)
    {
        var todos = nombres.ToList(); var salida = new List<Rama>();
        foreach (var carpeta in todos.Where(x => x[dentro.Length..].Contains('/')).GroupBy(x => x[dentro.Length..].Split('/')[0]).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var ruta = $"{dentro}{carpeta.Key}/";
            salida.Add(new(ruta, carpeta.Key, nivel, true));
            if (!cerradas.Contains(ruta)) salida.AddRange(Arbol(carpeta, cerradas, ruta, nivel + 1));
        }
        salida.AddRange(todos.Where(x => !x[dentro.Length..].Contains('/')).Order(StringComparer.Ordinal).Select(x => new Rama(x, x[dentro.Length..], nivel, false)));
        return salida;
    }

    const string Palabras = "async|await|break|case|catch|class|const|continue|default|delete|do|else|export|extends|false|finally|for|from|function|if|import|in|instanceof|let|new|null|of|return|static|super|switch|this|throw|true|try|typeof|undefined|var|void|while|yield|interface|type|enum|implements|as";
    const string PalabrasPy = "and|as|assert|async|await|break|class|continue|def|del|elif|else|except|False|finally|for|from|global|if|import|in|is|lambda|None|nonlocal|not|or|pass|raise|return|True|try|while|with|yield";
    const string Comillas = """
        "(?>(?:\\.|[^"\\\n])*)"?|'(?>(?:\\.|[^'\\\n])*)'?
        """;
    const string Cifra = @"\b[0-9][\w.]*";
    static Regex R(string patron) => new(patron, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(400));
    // Cada regla tiene un grupo por color, en este orden. Las repeticiones atómicas y los topes evitan que un texto raro cuelgue el editor.
    static readonly Lazy<(Regex, Tinta[])> Js = new(() => (R($$"""(//[^\n]*|/\*[\s\S]*?(?:\*/|\z))|({{Comillas}}|`(?>(?:\\.|[^`\\])*)`?)|\b({{Palabras}})\b|({{Cifra}})"""), [Tinta.Comentario, Tinta.Texto, Tinta.Palabra, Tinta.Numero]));
    static readonly Lazy<(Regex, Tinta[])> Html = new(() => (R("""(<!--[\s\S]*?(?:-->|\z))|("[^"<>]*"|'[^'<>]*')(?=[^<>]{0,500}>)|(</?[A-Za-z][\w-]*|/?>|<!\w+)|((?<![\w:-])(?>[\w:-]+)(?=\s{0,20}=\s{0,20}["']))"""), [Tinta.Comentario, Tinta.Texto, Tinta.Etiqueta, Tinta.Atributo]));
    static readonly Lazy<(Regex, Tinta[])> Css = new(() => (R($$"""(/\*[\s\S]*?(?:\*/|\z))|({{Comillas}})|(@[\w-]+|[.#][A-Za-z](?>[\w-]*)(?=[^;{}]{0,300}\{))|((?<![\w-])(?>[\w-]+)(?=\s{0,20}:[^{}]{0,300}[;}]))|(#[0-9a-fA-F]{3,8}\b|\b[0-9][\w.%]*)"""), [Tinta.Comentario, Tinta.Texto, Tinta.Etiqueta, Tinta.Atributo, Tinta.Numero]));
    static readonly Lazy<(Regex, Tinta[])> Json = new(() => (R($$"""("(?>(?:\\.|[^"\\\n])*)"(?=\s{0,20}:))|({{Comillas}})|\b(true|false|null)\b|(-?{{Cifra}})"""), [Tinta.Atributo, Tinta.Texto, Tinta.Palabra, Tinta.Numero]));
    static readonly Lazy<(Regex, Tinta[])> Py = new(() => (R($$"""(#[^\n]*)|("{3}[\s\S]*?(?:"{3}|\z)|{{Comillas}})|\b({{PalabrasPy}})\b|({{Cifra}})"""), [Tinta.Comentario, Tinta.Texto, Tinta.Palabra, Tinta.Numero]));
    static readonly Lazy<(Regex, Tinta[])> Md = new(() => (R(@"(?m)(^#{1,6} [^\n]*)|(`[^`\n]*`)|(\[[^\]\n]{0,300}\]\([^)\n]{0,2000}\))"), [Tinta.Etiqueta, Tinta.Texto, Tinta.Atributo]));

    /// <summary>A partir de aquí colorear haría lenta la escritura.</summary>
    public const int MaximoColoreado = 40_000;

    public static List<Tramo> Colorear(string texto, string nombre)
    {
        var salida = new List<Tramo>();
        var regla = Extension(nombre) switch { "js" or "mjs" or "ts" => Js, "html" or "htm" or "svg" or "xml" => Html, "css" => Css, "json" => Json, "py" => Py, "md" => Md, _ => null };
        if (regla == null || texto.Length > MaximoColoreado) return salida;
        var (busca, tintas) = regla.Value;
        try
        {
            // El tope de cada regla es por trozo: este es el del texto entero. Lo que no dé tiempo se queda sin color.
            var fin = Environment.TickCount64 + 400;
            for (var m = busca.Match(texto); m.Success && Environment.TickCount64 < fin; m = m.NextMatch())
                for (var i = 0; i < tintas.Length; i++)
                    if (m.Groups[i + 1] is { Success: true, Length: > 0 } g) { salida.Add(new(g.Index, g.Index + g.Length, tintas[i])); break; }
        }
        catch (RegexMatchTimeoutException) { }
        return salida;
    }

    public static readonly Contenido Plantilla = new("Mi sitio", "index.html", new Dictionary<string, string>
    {
        ["index.html"] = """
            <!doctype html>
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

            """.ReplaceLineEndings("\n"),
        ["styles.css"] = """
            body { font-family: system-ui, sans-serif; background: #10121a; color: #fff; display: grid; place-items: center; min-height: 100vh; margin: 0; text-align: center; }
            button { padding: 12px 20px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: inherit; }

            """.ReplaceLineEndings("\n"),
        ["app.js"] = """
            const boton = document.querySelector("#boton");
            const texto = document.querySelector("#texto");
            let cuenta = Number(localStorage.getItem("cuenta") || 0);
            const mostrar = () => (texto.textContent = "Has contado " + cuenta);

            boton.addEventListener("click", () => {
              cuenta += 1;
              localStorage.setItem("cuenta", cuenta);
              mostrar();
            });
            mostrar();

            """.ReplaceLineEndings("\n"),
    }.ToImmutableDictionary());
}
