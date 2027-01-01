using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace IceGloo;

/// <summary>Bibliotecas y letras que las páginas cargan de internet. Se guarda una copia para que lo ya abierto siga funcionando sin conexión.</summary>
public sealed class Bibliotecas(string carpeta, HttpMessageHandler? tubo = null, long maximo = 200L * 1024 * 1024)
{
    public record Respuesta(int Codigo, string Motivo, Dictionary<string, string> Cabeceras, byte[] Datos);
    record Ficha(string Url, string Final, string Motivo, Dictionary<string, string> Cabeceras, DateTimeOffset Hasta);
    readonly HttpClient http = new(tubo ?? new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, ConnectTimeout = TimeSpan.FromSeconds(8) }) { Timeout = TimeSpan.FromSeconds(30) };
    static readonly HashSet<string> sitios = ["cdn.jsdelivr.net", "fastly.jsdelivr.net", "unpkg.com", "cdnjs.cloudflare.com", "esm.sh", "cdn.skypack.dev", "cdn.tailwindcss.com", "code.jquery.com", "ajax.googleapis.com", "fonts.googleapis.com", "fonts.gstatic.com", "stackpath.bootstrapcdn.com", "maxcdn.bootstrapcdn.com", "use.fontawesome.com"];
    static readonly HashSet<string> suyas = new(["accept-encoding", "range", "cache-control", "pragma", "if-none-match", "if-modified-since", "host", "connection"], StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> fuera = new(["content-encoding", "content-length", "transfer-encoding", "connection"], StringComparer.OrdinalIgnoreCase);
    public static IEnumerable<string> Sitios => sitios;
    public static bool EsBiblioteca(string metodo, string url) => metodo == "GET" && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && sitios.Contains(u.Host);

    string Ruta(string url) => Path.Combine(carpeta, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url))));
    /// <summary>null si no se puede servir desde aquí: entonces lo pide la propia página.</summary>
    public async Task<Respuesta?> Pedir(string url, IEnumerable<KeyValuePair<string, string>> cabeceras)
    {
        var (ficha, datos) = Guardada(url);
        if (ficha != null && ficha.Hasta > DateTimeOffset.UtcNow) return ficha.Final == url ? new(200, ficha.Motivo, ficha.Cabeceras, datos!) : await Viva(url) ? null : new(200, ficha.Motivo, ficha.Cabeceras, datos!);
        try
        {
            using var p = new HttpRequestMessage(HttpMethod.Get, url); foreach (var (k, v) in cabeceras) if (!suyas.Contains(k)) p.Headers.TryAddWithoutValidation(k, v);
            using var r = await http.SendAsync(p); if (r.StatusCode != HttpStatusCode.OK) return null;
            var b = await r.Content.ReadAsByteArrayAsync(); var c = r.Headers.Concat(r.Content.Headers).Where(h => !fuera.Contains(h.Key)).ToDictionary(h => h.Key, h => string.Join(", ", h.Value));
            var final = r.RequestMessage?.RequestUri?.AbsoluteUri is { } f && f != new Uri(url).AbsoluteUri ? f : url;
            if (r.Headers.CacheControl?.NoStore != true) Guardar(new(url, final, r.ReasonPhrase ?? "OK", c, DateTimeOffset.UtcNow + (r.Headers.CacheControl?.MaxAge ?? TimeSpan.Zero)), b);
            // Con una redirección las direcciones relativas cambiarían: se deja a la página, pero la copia ya queda hecha.
            return final == url ? new(200, r.ReasonPhrase ?? "OK", c, b) : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or InvalidOperationException) { return ficha == null ? null : new(200, ficha.Motivo, ficha.Cabeceras, datos!); }
    }
    async Task<bool> Viva(string url) { try { using var p = new HttpRequestMessage(HttpMethod.Head, url); using var r = await http.SendAsync(p); return true; } catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return false; } }
    (Ficha?, byte[]?) Guardada(string url)
    {
        try
        {
            var todo = File.ReadAllBytes(Ruta(url)); var largo = BitConverter.ToInt32(todo); var f = JsonSerializer.Deserialize<Ficha>(todo.AsSpan(4, largo));
            if (f?.Url != url) return (null, null); File.SetLastWriteTimeUtc(Ruta(url), DateTime.UtcNow); return (f, todo[(4 + largo)..]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { return (null, null); }
    }
    void Guardar(Ficha f, byte[] datos)
    {
        try
        {
            Directory.CreateDirectory(carpeta); var ficha = JsonSerializer.SerializeToUtf8Bytes(f); var nuevo = Ruta(f.Url) + "." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(nuevo, [.. BitConverter.GetBytes(ficha.Length), .. ficha, .. datos]); File.Move(nuevo, Ruta(f.Url), true);
            // Lo que hace más que no se usa deja sitio.
            long suma = 0; foreach (var a in new DirectoryInfo(carpeta).GetFiles().OrderByDescending(a => a.LastWriteTimeUtc)) if ((suma += a.Length) > maximo) a.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* Sin copia solo se pierde el uso sin conexión. */ }
    }
    public void Vaciar() { try { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
