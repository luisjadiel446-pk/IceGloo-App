using System.Globalization;
using System.Text.RegularExpressions;

namespace IceGloo;

public enum Accion { Entrar, Registro, Otra }
public record Dispositivo(string Nombre, bool Movil);
/// <summary>AlMes: precio al mes. El anual ya lleva el 20 % de descuento.</summary>
public record Plan(string Nombre, string Para, int Anual, string[] Incluye, bool Destacado = false)
{
    public int AlMes(bool pagoAnual) => pagoAnual ? Anual : (int)Math.Round(Anual / 0.8, MidpointRounding.AwayFromZero);
}

/// <summary>Reglas sin pantalla ni conexión, iguales a las de Android. Cada una tiene su prueba.</summary>
public static class Logica
{
    public static readonly CultureInfo ES = CultureInfo.GetCultureInfo("es-ES");
    public const int ClaveMinima = 12;
    public const long EspacioGratis = 5L * 1024 * 1024 * 1024;

    /// <summary>Las cuentas de administración entran con su identificador: admin1 … admin8.</summary>
    public static string? CorreoDeAcceso(string texto)
    {
        var limpio = texto.Trim();
        if (Regex.IsMatch(limpio, @"\A[Aa][Dd][Mm][Ii][Nn][1-8]\z")) return limpio.ToLowerInvariant() + "@admin.icegloo.invalid";
        return CorreoValido(limpio) ? limpio : null;
    }
    public static bool CorreoValido(string texto) => Regex.IsMatch(texto, @"\A[^@\s]+@[^@\s]+\.[^@\s]+\z");
    public static bool UsuarioValido(string texto) => Regex.IsMatch(texto, @"\A[a-z0-9_.]{3,20}\z");

    /// <summary>De 0 (vacía o corta) a 5 (muy fuerte).</summary>
    public static int FuerzaClave(string clave)
    {
        if (clave.Length < ClaveMinima) return clave.Length >= 6 ? 1 : 0;
        var tipos = new[] { clave.Any(char.IsLower), clave.Any(char.IsUpper), clave.Any(char.IsDigit), clave.Any(x => !char.IsLetterOrDigit(x)) }.Count(x => x);
        var variedad = clave.Distinct().Count() < 6 ? 0 : tipos;
        return Math.Clamp(1 + variedad + (clave.Length >= 16 && variedad > 0 ? 1 : 0), 1, 5);
    }
    public static string NombreFuerza(int nivel) => new[] { "", "Débil", "Justa", "Buena", "Fuerte", "Muy fuerte" }[nivel];

    /// <summary>El código de icegloo://login?code=…, o null si el enlace no es ese o viene mal.</summary>
    public static string? CodigoDeEnlace(string? enlace)
    {
        if (!Uri.TryCreate(enlace, UriKind.Absolute, out var uri) || uri.Scheme != "icegloo" || uri.Host != "login") return null;
        var codigo = uri.Query.TrimStart('?').Split('&').FirstOrDefault(x => x.StartsWith("code=", StringComparison.Ordinal))?[5..];
        return codigo != null && Regex.IsMatch(codigo, @"\A[A-Za-z0-9_-]{8,256}\z") ? codigo : null;
    }

    /// <summary>La publicación de icegloo://app?id=…, que es lo que abre un enlace compartido de la Store.</summary>
    public static string? FichaDeEnlace(string? enlace) => Regex.Match(enlace ?? "", @"\Aicegloo://app/?\?id=([0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12})\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) is { Success: true } m ? m.Groups[1].Value.ToLowerInvariant() : null;

    /// <summary>Traduce los errores de Supabase a algo que se entienda. Sin código es que no hubo respuesta.</summary>
    public static string MensajeError(string? texto, int? codigo, Accion accion = Accion.Otra)
    {
        var m = (texto ?? "").ToLowerInvariant();
        if (codigo == 429 || m.Contains("rate limit") || m.Contains("too many requests")) return "Has hecho varios intentos. Espera un momento y vuelve a probar.";
        if (m.Contains("email not confirmed") || m.Contains("email_not_confirmed")) return "Confirma tu correo desde el enlace que te enviamos y vuelve a entrar.";
        if (m.Contains("weak") || m.Contains("password should be")) return $"Esa contraseña es fácil de adivinar. Usa otra de {ClaveMinima} caracteres o más.";
        if (m.Contains("same_password") || m.Contains("different from the old")) return "La contraseña nueva tiene que ser distinta de la anterior.";
        if (m.Contains("invalid totp") || m.Contains("mfa_verification_failed")) return "Ese código no es correcto o ha caducado.";
        if (accion == Accion.Entrar && (codigo == 400 || m.Contains("invalid"))) return "No se pudo iniciar sesión. Revisa el correo y la contraseña.";
        if (codigo == null) return "No hay conexión con IceGloo. Revisa internet e inténtalo otra vez.";
        return "No se pudo completar. Inténtalo de nuevo en unos minutos.";
    }

    /// <summary>Convierte el «user agent» de una sesión en algo reconocible.</summary>
    public static Dispositivo Dispositivo(string agente)
    {
        var app = Regex.Match(agente, @"^IceGloo/(\S+) \((\w+)[^;)]*; ([^)]+)\)");
        if (app.Success) return new($"{app.Groups[3].Value} · app {app.Groups[1].Value}", app.Groups[2].Value == "Android");
        static string? Primero(string donde, params (string Pista, string Nombre)[] pistas) => pistas.FirstOrDefault(p => donde.Contains(p.Pista, StringComparison.Ordinal)).Nombre;
        var sistema = Primero(agente, ("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"), ("Mac OS", "Mac"), ("CrOS", "Chromebook"), ("Linux", "Linux"));
        if (sistema == null) return new("Dispositivo desconocido", false);
        var navegador = Primero(agente, ("Edg/", "Edge"), ("EdgA/", "Edge"), ("OPR/", "Opera"), ("SamsungBrowser", "Samsung Internet"), ("Firefox/", "Firefox"), ("FxiOS", "Firefox"), ("Chrome/", "Chrome"), ("CriOS", "Chrome"), ("Safari/", "Safari"));
        return new(navegador == null ? sistema : $"{sistema} · {navegador}", sistema is "iPhone" or "iPad" or "Android");
    }

    public static DateTimeOffset Momento(string? texto) => DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var m) ? m : DateTimeOffset.UnixEpoch;

    public static string Hace(DateTimeOffset momento, DateTimeOffset? ahora = null, TimeZoneInfo? zona = null)
    {
        var minutos = (long)((ahora ?? DateTimeOffset.UtcNow) - momento).TotalMinutes;
        if (minutos < 1) return "Ahora";
        if (minutos < 60) return $"Hace {minutos} min";
        if (minutos < 24 * 60) return $"Hace {minutos / 60} h";
        if (minutos < 48 * 60) return "Ayer";
        if (minutos < 7 * 24 * 60) return $"Hace {minutos / 1440} días";
        return TimeZoneInfo.ConvertTime(momento, zona ?? TimeZoneInfo.Local).ToString("d MMM yyyy", ES);
    }
    public static string Hace(string fecha) => Hace(Momento(fecha));
    /// <summary>La hora si es de hoy; si no, el día y la hora.</summary>
    public static string Hora(string fecha) { var m = Momento(fecha).ToLocalTime(); return m.ToString(m.Date == DateTime.Today ? "HH:mm" : "d MMM, HH:mm", ES); }

    // ---- Créditos ----
    public static string Creditos(double n) => n.ToString("#,0.#", ES);
    /// <summary>«1 de febrero».</summary>
    public static string Renueva(Creditos c) => DateOnly.TryParse(c.Renews, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d.ToString("d 'de' MMMM", ES) : "mes que viene";
    /// <summary>Qué gasta créditos: lo que cuesta, para cuántas veces alcanza y cuántas se ha usado este mes.</summary>
    public static (string Clave, string Nombre, string Precio, long Quedan, string Que, int Usos)[] Servicios(Creditos c)
    {
        double P(string k) => c.Prices.GetValueOrDefault(k); int U(string k) => c.Use.FirstOrDefault(x => x.Kind == k)?.Uses ?? 0;
        long Q(double precio) => precio <= 0 ? 0 : (long)Math.Floor(c.Left / precio + 1e-6);
        return [("apk", "Crear un APK", $"{Creditos(P("apk"))} créditos", Q(P("apk")), "APK", U("apk")), ("windows", "Crear un programa de Windows", $"{Creditos(P("windows"))} créditos", Q(P("windows")), "programas", U("windows")),
            ("ia", "IA conectadas y terminal", P("ia") is > 0 and < 1 ? $"1 crédito cada {Creditos(1 / P("ia"))} acciones" : $"{Creditos(P("ia"))} créditos por acción", Q(P("ia")), "acciones", U("ia")),
            ("store", "Publicar en la Store", $"{Creditos(P("store"))} créditos y {Creditos(P("store_mb"))} más por cada MB", Q(P("store") + P("store_mb")), "páginas de 1 MB", U("store"))];
    }

    public static string Numero(long valor) => valor.ToString("N0", ES);
    public static string Contar(int n, string uno, string varios) => $"{n} {(n == 1 ? uno : varios)}";

    public static string Tamano(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        var valor = bytes / 1024.0; var unidad = 0;
        while (valor >= 1024 && unidad < 2) { valor /= 1024; unidad++; }
        return valor.ToString(valor < 10 ? "0.#" : "0", ES) + " " + new[] { "KB", "MB", "GB" }[unidad];
    }

    /// <summary>Cuántos momentos caen en cada uno de los últimos días; el último es hoy.</summary>
    public static int[] PorDia(IEnumerable<DateTimeOffset> momentos, int dias, DateOnly? hoy = null, TimeZoneInfo? zona = null)
    {
        var fin = hoy ?? DateOnly.FromDateTime(DateTime.Now);
        var cuenta = momentos.CountBy(m => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(m, zona ?? TimeZoneInfo.Local).DateTime)).ToDictionary();
        return Enumerable.Range(0, dias).Select(i => cuenta.GetValueOrDefault(fin.AddDays(i - dias + 1))).ToArray();
    }

    /// <summary>Los caracteres invisibles pueden disfrazar un comando: se muestran.</summary>
    public static string Visible(string texto)
    {
        var s = new System.Text.StringBuilder();
        foreach (var r in texto.EnumerateRunes())
            if (r.Value != '\n' && (System.Text.Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)) s.Append("\\u{").Append(r.Value.ToString("x")).Append('}');
            else s.Append(r.ToString());
        return s.ToString();
    }

    /// <summary>Para pegar un nombre en la terminal sin que lo interprete.</summary>
    public static string EntreComillas(string texto) => "'" + Regex.Replace(texto, @"\p{Cc}", " ").Replace("'", "'\\''") + "'";

    /// <summary>Una casilla de CSV. Lo que empieza como una fórmula se neutraliza: Excel la ejecutaría.</summary>
    public static string Casilla(string? texto)
    {
        texto ??= "";
        return "\"" + (texto.Length > 0 && "=+-@\t\r".Contains(texto[0]) ? "'" + texto : texto).Replace("\"", "\"\"") + "\"";
    }
    public static string RegistroCsv(IEnumerable<Apunte> filas) => "\uFEFFfecha,administrador,accion,detalle\r\n" + string.Concat(filas.Select(f => string.Join(",", new[] { f.CreatedAt, "admin" + f.Slot, f.Action, f.Target }.Select(Casilla)) + "\r\n"));

    public static bool EsDescarga(string categoria) => categoria is "apk" or "windows";
    public static string Tipo(string categoria) => categoria switch { "juego" => "Juego", "apk" => "APK", "windows" => "Windows", _ => "Página" };
    public static string NotaMedia(Publicacion p) => p.Votes == 0 ? "Sin votos" : $"★ {p.Rating.ToString("0.0", ES)} ({Numero(p.Votes)})";

    public static readonly Plan[] Planes =
    [
        new("Creador", "Solo", 0, ["1 espacio personal", "Studio y Store", "IA básica (Gemini)", "5 GB de almacenamiento", "Soporte de la comunidad"]),
        new("Equipo", "Agencia", 39, ["Hasta 10 miembros", "Studio colaborativo", "Chat IA con MCP avanzado", "50 GB en la nube", "Soporte prioritario 24/7"], true),
        new("Dev", "IA Power User", 89, ["Miembros ilimitados", "Servidores MCP dedicados", "API y SDK de IceGloo", "200 GB + CDN", "Soporte dedicado"]),
    ];
}
