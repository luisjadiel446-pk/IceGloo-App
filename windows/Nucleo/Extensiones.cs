using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace IceGloo;

/// <summary>Los colores van como 0xAARRGGBB.</summary>
public record Paleta(Dictionary<string, uint> Colores, double Brillo) { public uint this[string nombre] => Colores[nombre]; }
public record Aspecto(Paleta? Oscuro, Paleta? Claro);
public record Extension(string Nombre, string? Seccion, string[] Permisos, Aspecto? Aspecto);

/// <summary>Reglas de las extensiones, las mismas que en Android: qué dice extension.json y qué aspecto se puede poner.</summary>
public static class Extensible
{
    public const string Ficha = "extension.json";
    public static readonly (string Clave, string Detalle)[] Permisos = [("perfil", "Tu nombre, tu foto y tu biografía"), ("proyectos", "Tus proyectos y sus archivos"), ("grupos", "Tus grupos y quién está en ellos")];
    public static readonly string[] Colores = ["fondo", "panel", "panelAlto", "campo", "linea", "texto", "suave", "acento", "relleno", "sobreRelleno"];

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
            string[] permisos = o["permisos"] switch { null => [], JsonArray p => [.. p.Select(x => Texto(x) ?? "").Distinct()], _ => throw new Explicado("«permisos» tiene que ser una lista.") };
            if (permisos.FirstOrDefault(p => Permisos.All(x => x.Clave != p)) is { } raro) throw new Explicado($"El permiso «{raro}» no existe. Valen: {string.Join(", ", Permisos.Select(p => p.Clave))}.");
            var seccion = Texto(o["seccion"]); if (seccion != null && !archivos.ContainsKey(seccion)) throw new Explicado($"«seccion» apunta a «{seccion}», que no existe.");
            var aspecto = LeerAspecto(o["tema"]);
            if (seccion == null && aspecto == null) throw new Explicado("Añade «seccion», «tema» o los dos: así la extensión no hace nada.");
            return new(nombre, seccion, permisos, aspecto);
        }
        catch (Exception e) when (e is JsonException or ArgumentException) { throw new Explicado($"{Ficha} tiene un error de escritura. Revisa comas y comillas."); }
    }

    // ---- Plantillas ----
    public static readonly (string Carpeta, string Nombre, string Detalle, string[] Archivos)[] Plantillas =
    [
        ("aspecto", "Aspecto", "Cambia los colores de toda la app", [Ficha]), ("seccion", "Sección con datos", "Una pantalla propia, con notas privadas y un tablón común", [Ficha, "index.html", "styles.css", "app.js"]),
    ];
    public static Dictionary<string, string> Plantilla(string carpeta) => Plantillas.First(p => p.Carpeta == carpeta).Archivos.ToDictionary(n => n, n =>
    {
        using var s = typeof(Extensible).Assembly.GetManifestResourceStream($"{carpeta}/{n}")!; using var r = new StreamReader(s); return r.ReadToEnd().ReplaceLineEndings("\n");
    });
}

/// <summary>Lo único que una extensión puede pedir a la app. No hay forma de cambiar nada de la cuenta.</summary>
public abstract class Puente(IReadOnlyCollection<string> permisos)
{
    const int MaximoPedido = 100_000;
    protected static string Texto(JsonObject o, string clave) => o[clave] is JsonValue v && v.TryGetValue(out string? t) ? t : "";
    protected static bool Comun(JsonObject o) => o["comun"] is JsonValue v && v.TryGetValue(out bool b) && b;
    protected static Explicado Raro(string que) => new($"IceGloo no conoce «{que}».");
    protected abstract Task<JsonNode?> Dar(string que, JsonObject datos);
    public Task<JsonNode?> Pedir(string que, JsonObject datos)
    {
        var hace = que == "archivos" ? "proyectos" : que;
        if (Extensible.Permisos.Any(p => p.Clave == hace) && !permisos.Contains(hace)) throw new Explicado($"Esta extensión no tiene permiso para ver «{hace}».");
        return Dar(que, datos);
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

public class PuenteReal(IFuente f, string id, IReadOnlyCollection<string> permisos) : Puente(permisos)
{
    JsonObject Persona(Perfil p) => new() { ["usuario"] = p.Username, ["nombre"] = p.Nombre, ["bio"] = p.Bio, ["foto"] = f.Foto(p.Avatar) };
    protected override async Task<JsonNode?> Dar(string que, JsonObject datos)
    {
        var clave = Texto(datos, "clave"); var comun = Comun(datos);
        switch (que)
        {
            case "perfil": return Persona((await f.Personas([f.Yo]))[f.Yo]);
            case "proyectos": return new JsonArray([.. (await f.Proyectos()).Select(p => new JsonObject { ["id"] = p.Id, ["nombre"] = p.Name, ["equipo"] = p.IsTeam, ["mio"] = p.OwnerId == f.Yo, ["cambiado"] = p.UpdatedAt })]);
            case "archivos":
                if (!Guid.TryParse(Texto(datos, "id"), out var cual) || await f.Proyecto(cual.ToString()) is not { } proyecto) throw new Explicado("Ese proyecto no existe.");
                return new JsonObject(proyecto.Contenido.Archivos.Select(a => KeyValuePair.Create(a.Key, (JsonNode?)a.Value)));
            case "grupos":
                var miembros = (await f.Miembros()).Where(m => m.Status == "active").ToArray(); var gente = await f.Personas(miembros.Select(m => m.UserId)); var mios = miembros.Where(m => m.UserId == f.Yo).Select(m => m.GroupId).ToHashSet();
                return new JsonArray([.. (await f.Grupos()).Where(g => mios.Contains(g.Id)).Select(g => new JsonObject
                {
                    ["id"] = g.Id, ["nombre"] = g.Name, ["descripcion"] = g.Description, ["mio"] = g.OwnerId == f.Yo,
                    ["miembros"] = new JsonArray([.. miembros.Where(m => m.GroupId == g.Id && gente.ContainsKey(m.UserId)).Select(m => { var p = Persona(gente[m.UserId]); p["rol"] = m.Role; return p; })]),
                })]);
            case "leer": return (await f.LeerDatos(id, false, clave, true)).FirstOrDefault()?.Value?.DeepClone();
            case "lista": return new JsonArray([.. (await f.LeerDatos(id, comun, clave, false)).Select(d => { var o = new JsonObject { ["clave"] = d.Key, ["valor"] = d.Value?.DeepClone(), ["mio"] = d.Mine, ["fecha"] = d.UpdatedAt }; if (comun) o["autor"] = d.Author; return o; })]);
            case "guardar": await f.EscribirDato(id, comun, clave, datos["valor"]?.DeepClone()); return null;
            case "borrar": await f.EscribirDato(id, comun, clave, null); return null;
            default: throw Raro(que);
        }
    }
}

/// <summary>Para probar desde Studio: datos inventados que se olvidan al cerrar. Nada de la cuenta sale de aquí.</summary>
public class PuentePrueba(IReadOnlyCollection<string> permisos) : Puente(permisos)
{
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
    readonly IRecuerdo recuerdo; Agregado[] todas = []; Dictionary<string, string[]> puestas = []; (Agregado Cual, EnVisor Pagina)? abierta; string? usado; Aspecto? suyo, probando;
    public Extensiones(IFuente f, CancellationToken vida, IRecuerdo recuerdo) : base(f, vida)
    {
        this.recuerdo = recuerdo; suyo = Extensible.AspectoOnada(recuerdo.Leer("aspecto")); usado = suyo == null ? null : recuerdo.Leer("aspecto-de");
    }
    public Agregado[] Todas { get => todas; private set => Pon(ref todas, value); }
    /// <summary>Lo que se dejó ver a cada extensión agregada.</summary>
    public Dictionary<string, string[]> Puestas { get => puestas; private set => Pon(ref puestas, value); }
    /// <summary>La sección abierta.</summary>
    public (Agregado Cual, EnVisor Pagina)? Abierta { get => abierta; private set { abierta = value; Avisar(); } }
    /// <summary>La extensión cuyo aspecto se usa. Se recuerda para ponerlo al abrir la app, también sin conexión.</summary>
    public string? Usado => usado;
    public Aspecto? Probando { get => probando; set => Pon(ref probando, value); }
    public Aspecto? Aspecto => probando ?? suyo;
    public Agregado[] Agregadas => [.. todas.Where(e => e.Published && puestas.ContainsKey(e.Id))];
    /// <summary>Las que añaden una pantalla, para la barra lateral.</summary>
    public Agregado[] ConSeccion => [.. Agregadas.Where(e => e.Section != null)];

    protected override async Task<Action> Leer()
    {
        var hay = F.Extensiones(); var mias = F.MisExtensiones(); await Task.WhenAll(hay, mias);
        return () =>
        {
            Todas = hay.Result; Puestas = mias.Result.ToDictionary(p => p.ExtensionId, p => p.Granted);
            // Si la quitaron o la actualizaron, el aspecto de aquí se pone al día.
            if (usado != null) PonerAspecto(Agregadas.FirstOrDefault(e => e.Id == usado));
            if (abierta is { } a && ConSeccion.All(e => e.Id != a.Cual.Id)) Abierta = null;
        };
    }
    /// <summary>Lo que una extensión pide ahora y todavía no se le ha dejado.</summary>
    public string[] Faltan(Agregado e) => [.. e.Permissions.Except(puestas.GetValueOrDefault(e.Id) ?? [])];

    void PonerAspecto(Agregado? e)
    {
        var a = Extensible.AspectoOnada(e?.Theme); var id = a == null ? null : e!.Id;
        recuerdo.Poner("aspecto", a == null ? null : e!.Theme); recuerdo.Poner("aspecto-de", id); Pon(ref usado, id); Pon(ref suyo, a);
    }
    public void UsarAspecto(Agregado e, bool si) { Probando = null; PonerAspecto(si ? e : null); if (si && usado == null) Fallo("Ese aspecto no se puede usar en esta versión de IceGloo."); }
    public Task Agregar(Agregado e) => Hacer(async () => { var nueva = !puestas.ContainsKey(e.Id); await F.AgregarExtension(e.Id, e.Permissions); await Releer(); if (nueva && e.Theme != null) UsarAspecto(e, true); }, $"«{e.Name}» agregada.");
    public Task Quitar(Agregado e) => Hacer(async () => { await F.QuitarExtension(e.Id); await Releer(); }, $"«{e.Name}» quitada.");
    public Task Retirar(Agregado e) => Hacer(async () => { await F.RetirarExtension(e.Id); await Releer(); }, $"«{e.Name}» retirada para todos.");
    public Task Entrar(Agregado e)
    {
        if (Faltan(e).Length > 0) { Fallo($"«{e.Name}» pide permisos nuevos. Ábrela en Extensiones para verlos."); return Task.CompletedTask; }
        return Hacer(async () => Abierta = (e, new("ext-" + e.Id, await F.ArchivosExtension(e.Id), e.Section!, Titulo: e.Name, Puente: new PuenteReal(F, e.Id, puestas[e.Id]))));
    }
    public void Salir() { if (abierta != null) Abierta = null; }
    public Task Crear(string plantilla, Action<string> luego) => Hacer(async () =>
    {
        var a = Extensible.Plantilla(plantilla); var e = Extensible.Leer(a);
        luego((await F.Crear(new(e.Nombre, e.Seccion ?? Extensible.Ficha, System.Collections.Immutable.ImmutableDictionary.CreateRange(a)), false)).Id);
    });
}
