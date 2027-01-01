using System.Text.Json;
using System.Text.RegularExpressions;

namespace IceGloo;

/// <summary>Mira en GitHub si hay una versión publicada más nueva que esta. No envía nada de la cuenta.</summary>
public static class Actualizacion
{
    public const string Descarga = "https://github.com/luisjadiel446-pk/IceGloo-App/releases/latest/download/IceGloo-Setup.exe";
    public const string Pagina = "https://luisjadiel446-pk.github.io/icegGoo/";
    const string Ultima = "https://api.github.com/repos/luisjadiel446-pk/IceGloo-App/releases/latest";

    /// <summary>La última versión publicada, como «3.0.0 beta 8». Null si no se pudo saber o si no trae el instalador.</summary>
    public static async Task<string?> Leer(HttpMessageHandler? tubo = null)
    {
        try
        {
            using var http = tubo == null ? new HttpClient() : new HttpClient(tubo, false);
            http.Timeout = TimeSpan.FromSeconds(15); http.DefaultRequestHeaders.UserAgent.ParseAdd("IceGloo");
            using var d = JsonDocument.Parse(await http.GetStringAsync(Ultima));
            return d.RootElement.GetProperty("assets").EnumerateArray().Any(a => a.GetProperty("name").GetString() == "IceGloo-Setup.exe") ? Nombre(d.RootElement.GetProperty("tag_name").GetString()) : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
    /// <summary>«v3.0.0-beta.8» y «3.0.0 beta 8» son la misma. Una versión sin «beta» es posterior a todas sus betas.</summary>
    static (int, int, int, int)? Partes(string? v) => Regex.Match(v ?? "", @"\Av?([0-9]{1,4})\.([0-9]{1,4})\.([0-9]{1,4})(?:[ -]beta[ .]([0-9]{1,4}))?\z") is { Success: true } m
        ? (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : int.MaxValue) : null;
    static string? Nombre(string? etiqueta) => Partes(etiqueta) is var (a, b, c, beta) ? $"{a}.{b}.{c}" + (beta == int.MaxValue ? "" : $" beta {beta}") : null;
    public static bool EsNueva(string? publicada, string actual) => Partes(publicada) is { } p && Partes(actual) is { } q && p.CompareTo(q) > 0;
}
