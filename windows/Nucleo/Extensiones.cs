using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace IceGloo;

/// <summary>Los colores van como 0xAARRGGBB.</summary>
public record Paleta(Dictionary<string, uint> Colores, double Brillo) { public uint this[string nombre] => Colores[nombre]; }
public record Aspecto(Paleta? Oscuro, Paleta? Claro);
/// <summary>Las pesadas son las que traen una sección completa. «Permisos» incluye los sitios de internet, como «internet:api.ejemplo.com».</summary>
public record Extension(string Nombre, string? Seccion, string[] Permisos, Aspecto? Aspecto, string? Panel = null, string? Herramienta = null)
{
    /// <summary>La página que se abre al probarla.</summary>
    public string? Pagina => Seccion ?? Panel ?? Herramienta;
}

/// <summary>Reglas de las extensiones, las mismas que en Android: qué dice extension.json y qué aspecto se puede poner.</summary>
public static partial class Extensible
{
    public const string Ficha = "extension.json";
    public static readonly (string Clave, string Detalle)[] Permisos = [("perfil", "Tu nombre, tu foto y tu biografía"), ("proyectos", "Tus proyectos y sus archivos"), ("grupos", "Tus grupos y quién está en ellos")];
    public static readonly string[] Colores = ["fondo", "panel", "panelAlto", "campo", "linea", "texto", "suave", "acento", "relleno", "sobreRelleno"];

    const string Internet = "internet:";
    [GeneratedRegex(@"^(\*\.)?([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z][a-z0-9-]*[a-z0-9]\z")] private static partial Regex SitioWeb();
    [GeneratedRegex(@"^data:image/(png|jpeg|webp);base64,.+\z")] private static partial Regex Dibujo();
    public static bool EsInternet(string permiso) => permiso.StartsWith(Internet, StringComparison.Ordinal);
    public static string[] Sitios(IEnumerable<string> permisos) => [.. permisos.Where(EsInternet).Select(p => p[Internet.Length..])];
    public static bool SitioPermitido(string sitio, IEnumerable<string> permitidos) => permitidos.Any(p => p == "*" || p == sitio || p.StartsWith("*.", StringComparison.Ordinal) && sitio.EndsWith(p[1..], StringComparison.Ordinal));
    public static string Detalle(string p) => p == Internet + "*" ? "Conectarse a cualquier sitio de internet" : EsInternet(p) ? "Conectarse a " + p[Internet.Length..] : Permisos.FirstOrDefault(x => x.Clave == p).Detalle ?? p;
    static string[] Textos(JsonObject o, string clave) => o[clave] switch { null => [], JsonArray p => [.. p.Select(x => Texto(x) ?? "")], _ => throw new Explicado($"«{clave}» tiene que ser una lista.") };

    static string? Texto(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? t) ? t : null;
    static double Luz(uint c) { double Canal(int m) { var v = (c >> m & 0xFF) / 255.0; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); } return .2126 * Canal(16) + .7152 * Canal(8) + .0722 * Canal(0); }
    public static double Contraste(uint a, uint b) { double x = Luz(a), y = Luz(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

    /// <summary>Un aspecto que no se lee dejaría a la persona sin poder quitarlo.</summary>
    static Paleta? LeerPaleta(string modo, JsonNode? n)
    {
        if (n == null) return null;
        if (n is not JsonObject o) throw new Explicado($"«{modo}» tiene que ser un grupo de colores.");
        var c = new Dictionary<string, uint>();
        foreach (var nombre in Colores)
        {
            var t = Texto(o[nombre]) ?? throw new Explicado($"A «{modo}» le falta el color «{nombre}».");
            if (t.Length != 7 || t[0] != '#' || !t.Skip(1).All(char.IsAsciiHexDigit)) throw new Explicado($"El color «{nombre}» de «{modo}» tiene que ser como #38BDF8.");
            c[nombre] = 0xFF000000 | uint.Parse(t.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
        foreach (var (letra, fondos, minimo) in new (string, string[], double)[] { ("texto", ["fondo", "panel", "panelAlto", "campo"], 4.5), ("suave", ["fondo", "panel"], 3), ("acento", ["fondo", "panel"], 3), ("sobreRelleno", ["relleno"], 3) })
            foreach (var f in fondos) if (Contraste(c[letra], c[f]) < minimo) throw new Explicado($"En «{modo}», «{letra}» casi no se lee sobre «{f}». Usa colores más distintos.");
        return new(c, o["brillo"] is JsonValue b && b.GetValueKind() == JsonValueKind.Number ? Math.Clamp(b.Deserialize<double>(), 0, 1) : .6);
    }
    public static Aspecto? LeerAspecto(JsonNode? tema)
    {
        if (tema == null) return null;
        if (tema is not JsonObject o) throw new Explicado("«tema» no es válido.");
        var a = new Aspecto(LeerPaleta("oscuro", o["oscuro"]), LeerPaleta("claro", o["claro"]));
        return a is { Oscuro: null, Claro: null } ? throw new Explicado("«tema» necesita «oscuro», «claro» o los dos.") : a;
    }
    /// <summary>Lo guardado que ya no se entiende se ignora.</summary>
    public static Aspecto? AspectoOnada(string? json) { try { return json == null ? null : LeerAspecto(JsonNode.Parse(json)); } catch (Exception e) when (e is JsonException or Explicado or ArgumentException) { return null; } }

    /// <summary>Lee extension.json y explica lo que está mal. El servidor vuelve a comprobarlo al publicar.</summary>
    public static Extension Leer(IReadOnlyDictionary<string, string> archivos)
    {
        if (!archivos.TryGetValue(Ficha, out var json)) throw new Explicado($"Falta el archivo {Ficha}.");
        try
        {
            if (JsonNode.Parse(json) is not JsonObject o) throw new JsonException();
            var nombre = Texto(o["nombre"])?.Trim() ?? "";
            if (nombre.Length is < 1 or > 40) throw new Explicado("«nombre» necesita entre 1 y 40 letras.");
            if (Texto(o["descripcion"])?.Length > 300) throw new Explicado("«descripcion» admite 300 letras como máximo.");
            if (Texto(o["version"])?.Length > 20) throw new Explicado("«version» admite 20 letras como máximo.");
            var permisos = Textos(o, "permisos");
            if (permisos.FirstOrDefault(p => Permisos.All(x => x.Clave != p)) is { } raro) throw new Explicado($"El permiso «{raro}» no existe. Valen: {string.Join(", ", Permisos.Select(p => p.Clave))}.");
            var internet = Textos(o, "internet").Select(x => x.ToLowerInvariant()).ToArray();
            if (internet.FirstOrDefault(x => x != "*" && !SitioWeb().IsMatch(x)) is { } malo) throw new Explicado($"«{malo}» no es un sitio válido. Escribe solo el nombre, como api.ejemplo.com.");
            string? Pagina(string clave) => Texto(o[clave]) is not { } p ? null : archivos.ContainsKey(p) ? p : throw new Explicado($"«{clave}» apunta a «{p}», que no existe.");
            string? seccion = Pagina("seccion"), panel = Pagina("panel"), herramienta = Pagina("herramienta");
            if (o.ContainsKey("tipo") && Texto(o["tipo"]) is not ("ligera" or "pesada")) throw new Explicado("«tipo» tiene que ser «ligera» o «pesada».");
            if (Texto(o["tipo"]) == "ligera" && seccion != null) throw new Explicado("Una extensión ligera no lleva «seccion». Usa «panel» o «herramienta», o cambia «tipo» a «pesada».");
            if (Texto(o["tipo"]) == "pesada" && seccion == null) throw new Explicado("Una extensión pesada necesita «seccion»: la página que se abre.");
            if (o["alto"] is { } alto && !(alto is JsonValue v && v.TryGetValue(out int n) && n is >= 80 and <= 480)) throw new Explicado("«alto» tiene que ser un número entre 80 y 480.");
            if (o["icono"] is { } icono)
            {
                if (!archivos.TryGetValue(Texto(icono) ?? "", out var dibujo)) throw new Explicado("«icono» apunta a un archivo que no existe.");
                if (dibujo.Length > 40_000 || !Dibujo().IsMatch(dibujo)) throw new Explicado("«icono» tiene que ser una imagen PNG, JPG o WebP de 30 KB como máximo.");
            }
            var aspecto = LeerAspecto(o["tema"]);
            if (seccion == null && aspecto == null && panel == null && herramienta == null) throw new Explicado("Añade «tema», «panel», «herramienta» o «seccion»: así la extensión no hace nada.");
            string[] todos = [.. permisos.Concat(internet.Select(x => Internet + x)).Distinct()]; if (todos.Length > 30) throw new Explicado("Son demasiados permisos y sitios. El máximo es 30.");
            return new(nombre, seccion, todos, aspecto, panel, herramienta);
        }
        catch (Exception e) when (e is JsonException or ArgumentException) { throw new Explicado($"{Ficha} tiene un error de escritura. Revisa comas y comillas."); }
    }

    // ---- Plantillas ----
    public static readonly (string Carpeta, string Nombre, string Detalle, string[] Archivos)[] Plantillas =
    [
        ("aspecto", "Ligera: aspecto", "Cambia los colores de toda la app", [Ficha]),
        ("panel", "Ligera: panel en Inicio", "Un recuadro con el tiempo, conectado a un servicio de internet", [Ficha, "index.html", "styles.css", "app.js"]),
        ("herramienta", "Ligera: herramienta de Studio", "Revisa el proyecto abierto y avisa de lo que falta", [Ficha, "index.html", "app.js"]),
        ("seccion", "Pesada: app completa", "Diseño propio, registro con la cuenta, datos e icono para el escritorio", [Ficha, "index.html", "styles.css", "app.js", "icono.png"]),
    ];
    public static Dictionary<string, string> Plantilla(string carpeta) => Plantillas.First(p => p.Carpeta == carpeta).Archivos.ToDictionary(n => n, n =>
    {
        using var s = typeof(Extensible).Assembly.GetManifestResourceStream($"{carpeta}/{n}")!; using var r = new StreamReader(s); return r.ReadToEnd().ReplaceLineEndings("\n");
    });
}

public record Consulta(string Titulo, string Detalle, string Boton);

/// <summary>Lo único que una extensión puede pedir a la app. No hay forma de cambiar nada de la cuenta. Lo que aún no tiene permitido se pregunta en ese momento.</summary>
public abstract class Puente(string nombre, IReadOnlyCollection<string> pide, IReadOnlyCollection<string> concedidos)
{
    const int MaximoPedido = 100_000;
    readonly HashSet<string> concedidos = [.. concedidos]; readonly Dictionary<string, int> negadas = []; readonly SemaphoreSlim turno = new(1, 1);
    /// <summary>Los sitios de internet a los que puede conectarse.</summary>
    public string[] Sitios { get; } = Extensible.Sitios(concedidos);
    /// <summary>Los pone quien enseña la extensión.</summary>
    public Func<Consulta, Task<bool>> Preguntar { get; set; } = _ => Task.FromResult(false);
    public Action Cerrar { get; set; } = () => { };
    protected abstract Task Conceder(string[] permisos);

    /// <summary>Tras dos «no» deja de preguntar hasta que se vuelva a abrir: así nadie insiste hasta cansar.</summary>
    async Task<bool> Consultar(string clave, Consulta c)
    {
        if (negadas.GetValueOrDefault(clave) >= 2) return false;
        var si = await Preguntar(c); if (!si) negadas[clave] = negadas.GetValueOrDefault(clave) + 1; return si;
    }
    protected async Task Registrarse() { if (!await Consultar("entrar", new($"¿Registrarte en «{nombre}»?", "Recibe tu nombre, tu usuario, tu foto y un identificador que solo vale para ella. No recibe tu correo ni tu contraseña.", "Registrarme"))) throw new Explicado("No te has registrado."); }
    protected static JsonObject EnJson((string Id, Contenido Que)? p) => p is not { } x ? throw new Explicado("No hay ningún proyecto abierto en Studio.")
        : new() { ["id"] = x.Id, ["nombre"] = x.Que.Nombre, ["archivos"] = new JsonObject(x.Que.Archivos.Select(a => KeyValuePair.Create(a.Key, (JsonNode?)a.Value))) };
    protected static string Texto(JsonObject o, string clave) => o[clave] is JsonValue v && v.TryGetValue(out string? t) ? t : "";
    protected static bool Comun(JsonObject o) => o["comun"] is JsonValue v && v.TryGetValue(out bool b) && b;
    protected static Explicado Raro(string que) => new($"IceGloo no conoce «{que}».");
    protected abstract Task<JsonNode?> Dar(string que, JsonObject datos);
    public async Task<JsonNode?> Pedir(string que, JsonObject datos)
    {
        if (que == "cerrar") { Cerrar(); return null; }
        var hace = que is "archivos" or "proyecto" ? "proyectos" : que; var protegido = Extensible.Permisos.Any(p => p.Clave == hace);
        if (!protegido && que != "entrar") return await Dar(que, datos);
        // De una en una: nunca hay dos preguntas a la vez.
        await turno.WaitAsync();
        try
        {
            if (!protegido) return await Dar(que, datos);
            if (!concedidos.Contains(hace))
            {
                if (!pide.Contains(hace)) throw new Explicado($"Esta extensión no tiene permiso para ver «{hace}».");
                if (!await Consultar(hace, new($"¿Dejar que «{nombre}» lo vea?", $"{Extensible.Detalle(hace)}. Solo puede leerlo. Puedes quitarle el permiso en Extensiones.", "Permitir"))) throw new Explicado($"No se ha dado permiso para ver «{hace}».");
                await Conceder([.. pide.Where(p => p == hace || concedidos.Contains(p))]); concedidos.Add(hace);
            }
        }
        finally { turno.Release(); }
        return await Dar(que, datos);
    }
    /// <summary>Contesta a una petición. null si no se entiende.</summary>
    public async Task<string?> Responder(string texto)
    {
        JsonObject? pide = null; if (texto.Length > MaximoPedido * 3) return null;
        try { pide = JsonNode.Parse(texto) as JsonObject; } catch (JsonException) { }
        if (pide == null) return null;
        var bien = true; JsonNode? valor;
        try
        {
            var datos = Texto(pide, "data"); if (datos.Length > MaximoPedido) throw new Explicado("Eso es demasiado grande para guardarlo.");
            valor = await Pedir(Texto(pide, "what"), JsonNode.Parse(datos) as JsonObject ?? []);
        }
        catch (Exception e) { bien = false; valor = Seccion.Explicar(e); }
        return new JsonObject { ["turn"] = pide["turn"]?.DeepClone(), ["n"] = pide["n"]?.DeepClone(), ["ok"] = bien, ["value"] = valor }.ToJsonString();
    }
}

/// <summary>«proyecto» da el abierto en Studio, para las herramientas.</summary>
public class PuenteReal(IFuente f, Agregado e, IReadOnlyCollection<string> concedidos, Func<(string, Contenido)?>? proyecto = null) : Puente(e.Name, e.Permissions, concedidos)
{
    readonly string id = e.Id;
    protected override Task Conceder(string[] permisos) => f.AgregarExtension(id, permisos);
    JsonObject Persona(Perfil p) => new() { ["usuario"] = p.Username, ["nombre"] = p.Nombre, ["bio"] = p.Bio, ["foto"] = f.Foto(p.Avatar) };
    protected override async Task<JsonNode?> Dar(string que, JsonObject datos)
    {
        var clave = Texto(datos, "clave"); var comun = Comun(datos);
        switch (que)
        {
            case "perfil": return Persona((await f.Personas([f.Yo]))[f.Yo]);
            case "proyectos": return new JsonArray([.. (await f.Proyectos()).Select(p => new JsonObject { ["id"] = p.Id, ["nombre"] = p.Name, ["equipo"] = p.IsTeam, ["mio"] = p.OwnerId == f.Yo, ["cambiado"] = p.UpdatedAt })]);
            case "archivos":
                if (!Guid.TryParse(Texto(datos, "id"), out var cual) || await f.Proyecto(cual.ToString()) is not { } suyo) throw new Explicado("Ese proyecto no existe.");
                return new JsonObject(suyo.Contenido.Archivos.Select(a => KeyValuePair.Create(a.Key, (JsonNode?)a.Value)));
            case "grupos":
                var miembros = (await f.Miembros()).Where(m => m.Status == "active").ToArray(); var gente = await f.Personas(miembros.Select(m => m.UserId)); var mios = miembros.Where(m => m.UserId == f.Yo).Select(m => m.GroupId).ToHashSet();
                return new JsonArray([.. (await f.Grupos()).Where(g => mios.Contains(g.Id)).Select(g => new JsonObject
                {
                    ["id"] = g.Id, ["nombre"] = g.Name, ["descripcion"] = g.Description, ["mio"] = g.OwnerId == f.Yo,
                    ["miembros"] = new JsonArray([.. miembros.Where(m => m.GroupId == g.Id && gente.ContainsKey(m.UserId)).Select(m => { var p = Persona(gente[m.UserId]); p["rol"] = m.Role; return p; })]),
                })]);
            case "proyecto": return EnJson(proyecto?.Invoke());
            case "entrar":
                if (await f.EntrarExtension(id, false) is not { } r) { await Registrarse(); r = (await f.EntrarExtension(id, true))!; }
                var yo = Persona((await f.Personas([f.Yo]))[f.Yo]); yo.Remove("bio"); yo["id"] = r.Id; yo["codigo"] = r.Codigo; return yo;
            case "leer": return (await f.LeerDatos(id, false, clave, true)).FirstOrDefault()?.Value?.DeepClone();
            case "lista": return new JsonArray([.. (await f.LeerDatos(id, comun, clave, false)).Select(d => { var o = new JsonObject { ["clave"] = d.Key, ["valor"] = d.Value?.DeepClone(), ["mio"] = d.Mine, ["fecha"] = d.UpdatedAt }; if (comun) o["autor"] = d.Author; return o; })]);
            case "guardar": await f.EscribirDato(id, comun, clave, datos["valor"]?.DeepClone()); return null;
            case "borrar": await f.EscribirDato(id, comun, clave, null); return null;
            default: throw Raro(que);
        }
    }
}

/// <summary>Para probar desde Studio: datos inventados que se olvidan al cerrar. Nada de la cuenta sale de aquí.</summary>
public class PuentePrueba(IReadOnlyCollection<string> pide, IReadOnlyCollection<string>? concedidos = null, string nombre = "Extensión", Func<(string, Contenido)?>? proyecto = null) : Puente(nombre, pide, concedidos ?? pide)
{
    /// <summary>Una pesada se prueba como la verá la gente: pregunta antes de ver nada.</summary>
    public PuentePrueba(Extension e, Func<(string, Contenido)?> proyecto) : this(e.Permisos, e.Seccion == null ? null : [.. e.Permisos.Where(Extensible.EsInternet)], e.Nombre, proyecto) { }
    bool registrado; protected override Task Conceder(string[] permisos) => Task.CompletedTask;
    async Task<JsonNode?> Entrar() { if (!registrado) await Registrarse(); registrado = true; return JsonNode.Parse("""{"id":"ejemplo","codigo":"ejemplo","usuario":"ejemplo","nombre":"Persona de ejemplo","foto":null}"""); }
    readonly List<(bool Comun, string Clave, JsonNode Valor)> guardado = [];
    protected override Task<JsonNode?> Dar(string que, JsonObject datos)
    {
        var clave = Texto(datos, "clave"); var comun = Comun(datos);
        void Quitar() => guardado.RemoveAll(d => d.Comun == comun && d.Clave == clave);
        switch (que)
        {
            case "perfil": return Da("""{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"Así se ve un perfil","foto":null}""");
            case "proyectos": return Da("""[{"id":"ejemplo","nombre":"Proyecto de ejemplo","equipo":false,"mio":true,"cambiado":"2026-12-31T12:00:00Z"}]""");
            case "archivos": return Da("""{"index.html":"<h1>Hola</h1>"}""");
            case "grupos": return Da("""[{"id":"ejemplo","nombre":"Grupo de ejemplo","descripcion":"","mio":true,"miembros":[{"usuario":"ejemplo","nombre":"Persona de ejemplo","bio":"","foto":null,"rol":"owner"}]}]""");
            case "proyecto": return Task.FromResult<JsonNode?>(EnJson(proyecto?.Invoke()));
            case "entrar": return Entrar();
            case "leer": return Task.FromResult(guardado.FirstOrDefault(d => !d.Comun && d.Clave == clave).Valor?.DeepClone());
            case "lista": return Task.FromResult<JsonNode?>(new JsonArray([.. guardado.Where(d => d.Comun == comun && d.Clave.StartsWith(clave, StringComparison.Ordinal)).Select(d => { var o = new JsonObject { ["clave"] = d.Clave, ["valor"] = d.Valor.DeepClone(), ["mio"] = true, ["fecha"] = "2026-12-31T12:00:00Z" }; if (comun) o["autor"] = "ejemplo"; return o; })]));
            case "guardar": Quitar(); if (datos["valor"] is { } v) guardado.Insert(0, (comun, clave, v.DeepClone())); return Task.FromResult<JsonNode?>(null);
            case "borrar": Quitar(); return Task.FromResult<JsonNode?>(null);
            default: throw Raro(que);
        }
        static Task<JsonNode?> Da(string json) => Task.FromResult(JsonNode.Parse(json));
    }
}

/// <summary>Las extensiones que hay, las que tiene esta persona y el aspecto puesto en este PC.</summary>
public class Extensiones : Seccion
{
    readonly IRecuerdo recuerdo; Agregado[] todas = []; Dictionary<string, string[]> puestas = []; Envio[] envios = []; string? usado; Aspecto? suyo, probando;
    public Extensiones(IFuente f, CancellationToken vida, IRecuerdo recuerdo) : base(f, vida)
    {
        this.recuerdo = recuerdo; suyo = Extensible.AspectoOnada(recuerdo.Leer("aspecto")); usado = suyo == null ? null : recuerdo.Leer("aspecto-de");
    }
    public Agregado[] Todas { get => todas; private set => Pon(ref todas, value); }
    /// <summary>Lo que se dejó ver a cada extensión agregada.</summary>
    public Dictionary<string, string[]> Puestas { get => puestas; private set => Pon(ref puestas, value); }
    /// <summary>Lo que esta persona ha mandado a revisar. Solo para quien desarrolla.</summary>
    public Envio[] Envios { get => envios; private set => Pon(ref envios, value); }
    /// <summary>La extensión cuyo aspecto se usa. Se recuerda para ponerlo al abrir la app, también sin conexión.</summary>
    public string? Usado => usado;
    public Aspecto? Probando { get => probando; set => Pon(ref probando, value); }
    public Aspecto? Aspecto => probando ?? suyo;
    public Agregado[] Agregadas => [.. todas.Where(e => e.Published && puestas.ContainsKey(e.Id))];
    /// <summary>Las pesadas, para la barra lateral: se abren en su propia ventana.</summary>
    public Agregado[] ConSeccion => [.. Agregadas.Where(e => e.Section != null && Faltan(e).Length == 0)];
    public Agregado[] ConPanel => [.. Agregadas.Where(e => e.Panel != null && Faltan(e).Length == 0)];
    public Agregado[] ConHerramienta => [.. Agregadas.Where(e => e.Tool != null && Faltan(e).Length == 0)];

    protected override async Task<Action> Leer()
    {
        var hay = F.Extensiones(); var mias = F.MisExtensiones(); await Task.WhenAll(hay, mias);
        return () =>
        {
            Todas = hay.Result; Puestas = mias.Result.ToDictionary(p => p.ExtensionId, p => p.Granted);
            // Si la quitaron o la actualizaron, el aspecto de aquí se pone al día.
            if (usado != null) PonerAspecto(Agregadas.FirstOrDefault(e => e.Id == usado));
        };
    }
    public async Task CargarEnvios() { try { Envios = [.. (await F.Envios()).Where(e => e.OwnerId == Yo)]; } catch (Exception) { /* Se queda la lista que hubiera. */ } }
    /// <summary>Lo que hay que aceptar para usarla y todavía no se ha aceptado. Una pesada pregunta lo de la cuenta cuando lo necesita; los sitios de internet, antes.</summary>
    public string[] Faltan(Agregado e) => [.. e.Permissions.Where(p => !e.Pesada || Extensible.EsInternet(p)).Except(puestas.GetValueOrDefault(e.Id) ?? [])];

    void PonerAspecto(Agregado? e)
    {
        var a = Extensible.AspectoOnada(e?.Theme); var id = a == null ? null : e!.Id;
        recuerdo.Poner("aspecto", a == null ? null : e!.Theme); recuerdo.Poner("aspecto-de", id); Pon(ref usado, id); Pon(ref suyo, a);
    }
    public void UsarAspecto(Agregado e, bool si) { Probando = null; PonerAspecto(si ? e : null); if (si && usado == null) Fallo("Ese aspecto no se puede usar en esta versión de IceGloo."); }
    public Task Agregar(Agregado e) => Hacer(async () => { var nueva = !puestas.ContainsKey(e.Id); var ya = puestas.GetValueOrDefault(e.Id) ?? []; var faltan = Faltan(e); await F.AgregarExtension(e.Id, [.. e.Permissions.Where(p => faltan.Contains(p) || ya.Contains(p))]); await Releer(); if (nueva && e.Theme != null) UsarAspecto(e, true); }, $"«{e.Name}» agregada.");
    public Task Quitar(Agregado e) => Hacer(async () => { await F.QuitarExtension(e.Id); await Releer(); }, $"«{e.Name}» quitada.");
    public Task Retirar(Agregado e) => Hacer(async () => { await F.RetirarExtension(e.Id); await Releer(); }, $"«{e.Name}» retirada para todos.");
    /// <summary>Da o quita a una pesada el permiso de ver algo de la cuenta.</summary>
    public Task Permitir(Agregado e, string permiso, bool si) => Hacer(async () => { var ya = puestas.GetValueOrDefault(e.Id) ?? []; await F.AgregarExtension(e.Id, [.. e.Permissions.Where(p => p == permiso ? si : ya.Contains(p))]); await Releer(); });
    /// <summary>Prepara una de sus páginas. «proyecto» da el abierto en Studio.</summary>
    public async Task<EnVisor> Pagina(Agregado e, string cual, Func<(string, Contenido)?>? proyecto = null) =>
        new("ext-" + e.Id, await F.ArchivosExtension(e.Id), cual, Titulo: e.Name, Puente: new PuenteReal(F, e, puestas.GetValueOrDefault(e.Id) ?? [], proyecto));
    public Task Crear(string plantilla, Action<string> luego) => Hacer(async () =>
    {
        var a = Extensible.Plantilla(plantilla); var e = Extensible.Leer(a);
        luego((await F.Crear(new(e.Nombre, e.Pagina ?? Extensible.Ficha, System.Collections.Immutable.ImmutableDictionary.CreateRange(a)), false)).Id);
    });
}
