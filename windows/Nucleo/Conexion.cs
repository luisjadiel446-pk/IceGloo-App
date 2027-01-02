using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IceGloo;

/// <summary>Dirección y clave pública del servidor, las mismas que usa Android. Los permisos los aplica la base de datos.</summary>
public static class Servidor
{
    public const string Url = "https://uwqmmnlxapcxejtnnhzs.supabase.co";
    public const string Clave = "sb_publishable_4kSjmVRyLvesfJo_gkLVtQ_Dy0dbG72";
    /// <summary>Página que devuelve de Google, abre los enlaces de los correos y enseña las fichas compartidas.</summary>
    public const string Web = "https://luisjadiel446-pk.github.io/icegGoo/";
    public const string Mcp = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/mcp";
    /// <summary>La dirección que se pega en Claude, ChatGPT y las demás para usar IceGloo desde ellas.</summary>
    public const string Conector = "https://ptwlwzbhjwdrreeyiisu.supabase.co/functions/v1/icegloo";
}

public record Identidad(string Provider);
public record Factor(string Id, string Status, string FactorType) { public bool Activo => Status == "verified"; }
public record Usuario(string Id, string? Email, string? NewEmail, Identidad[]? Identities, Factor[]? Factors);
public record Sesion(string AccessToken, string RefreshToken, long ExpiresIn, long Caduca, Usuario User)
{
    /// <summary>Hasta dónde se ha demostrado la identidad: aal2 si ya se puso el código de dos pasos.</summary>
    public string? Nivel
    {
        get
        {
            try
            {
                var parte = AccessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
                using var json = JsonDocument.Parse(Convert.FromBase64String(parte.PadRight((parte.Length + 3) / 4 * 4, '=')));
                return json.RootElement.TryGetProperty("aal", out var nivel) ? nivel.GetString() : null;
            }
            catch (Exception e) when (e is FormatException or JsonException or IndexOutOfRangeException) { return null; }
        }
    }
}

public enum EstadoSesion { Cargando, Fuera, Dentro, SinRed }

/// <summary>Habla con Supabase por HTTP y cuida la sesión: la guarda, la renueva y la olvida.</summary>
public sealed class Conexion : IDisposable
{
    public static readonly JsonSerializerOptions Formato = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NumberHandling = JsonNumberHandling.AllowReadingFromString };
    readonly HttpClient http, largo;
    readonly IRecuerdo guardado;
    readonly SemaphoreSlim renovando = new(1, 1);
    readonly TimeProvider reloj;

    public Sesion? Sesion { get; private set; }
    public EstadoSesion Estado { get; private set; } = EstadoSesion.Cargando;
    public event Action? Cambio;
    /// <summary>Sin marcar, la sesión dura hasta cerrar la app.</summary>
    public bool Recordar { get; set; } = true;

    /// <param name="guardado">Tiene que ser privado: contiene la sesión.</param>
    public Conexion(IRecuerdo guardado, string agente, HttpMessageHandler? tubo = null, TimeProvider? reloj = null)
    {
        this.guardado = guardado; this.reloj = reloj ?? TimeProvider.System;
        tubo ??= new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(20), PooledConnectionLifetime = TimeSpan.FromMinutes(5), AutomaticDecompression = DecompressionMethods.All };
        http = new HttpClient(tubo) { Timeout = TimeSpan.FromMinutes(2) };
        largo = new HttpClient(tubo, disposeHandler: false) { Timeout = TimeSpan.FromMinutes(15) }; // 50 MB con una conexión lenta
        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", agente);
    }
    public void Dispose() { largo.Dispose(); http.Dispose(); }

    // ---- Peticiones ----
    async Task<string> Enviar(HttpMethod metodo, string url, HttpContent? cuerpo, string? token, params (string, string)[] cabeceras)
    {
        using var peticion = new HttpRequestMessage(metodo, url) { Content = cuerpo };
        // El servidor de conectores es otro proyecto: esta clave no es suya.
        if (url.StartsWith(Servidor.Url, StringComparison.Ordinal)) peticion.Headers.TryAddWithoutValidation("apikey", Servidor.Clave);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Servidor.Clave);
        foreach (var (nombre, valor) in cabeceras) peticion.Headers.TryAddWithoutValidation(nombre, valor);
        HttpResponseMessage respuesta;
        try { respuesta = await http.SendAsync(peticion); }
        catch (TaskCanceledException e) { throw new HttpRequestException("El servidor tarda demasiado.", e); }
        using (respuesta)
        {
            var texto = await respuesta.Content.ReadAsStringAsync();
            if (respuesta.IsSuccessStatusCode) return texto;
            throw new ErrorServidor(Motivo(texto), (int)respuesta.StatusCode);
        }
    }
    static string Motivo(string texto)
    {
        try
        {
            using var json = JsonDocument.Parse(texto);
            if (json.RootElement.ValueKind == JsonValueKind.Object)
                return string.Join(" ", new[] { "error_code", "code", "error", "error_description", "msg", "message" }.Select(x => json.RootElement.TryGetProperty(x, out var v) ? v.ToString() : "").Where(x => x != ""));
        }
        catch (JsonException) { }
        return "El servidor respondió con un error.";
    }
    static StringContent Json(object? cuerpo) => new(JsonSerializer.Serialize(cuerpo, Formato), Encoding.UTF8, "application/json");
    public static T Leer<T>(string texto) => JsonSerializer.Deserialize<T>(texto, Formato)!;

    /// <summary>Petición con la sesión actual. Si el servidor dice que ha caducado, la renueva y repite una vez.</summary>
    public async Task<string> Pedir(HttpMethod metodo, string ruta, Func<HttpContent?>? cuerpo = null, params (string, string)[] cabeceras)
    {
        var url = ruta.StartsWith("https://", StringComparison.Ordinal) ? ruta : Servidor.Url + ruta;
        var token = await Token();
        try { return await Enviar(metodo, url, cuerpo?.Invoke(), token, cabeceras); }
        catch (ErrorServidor e) when (e.Codigo == 401 && Sesion != null)
        {
            if (Sesion.AccessToken == token) await Renovar(token);
            return await Enviar(metodo, url, cuerpo?.Invoke(), await Token(), cabeceras);
        }
    }
    public Task<string> Pedir(HttpMethod metodo, string ruta, object cuerpo, params (string, string)[] cabeceras) => Pedir(metodo, ruta, () => Json(cuerpo), cabeceras);
    public async Task<byte[]> Bajar(string enlace)
    {
        try { return await http.GetByteArrayAsync(enlace); }
        catch (HttpRequestException e) when (e.StatusCode != null) { throw new Explicado("No se pudo descargar el archivo."); }
        catch (TaskCanceledException e) { throw new HttpRequestException("El servidor tarda demasiado.", e); }
    }

    // ---- Tablas y archivos ----
    public async Task<T[]> Filas<T>(string tabla, string consulta) => Leer<T[]>(await Pedir(HttpMethod.Get, $"/rest/v1/{tabla}?{consulta}"));
    public Task Insertar(string tabla, object fila) => Pedir(HttpMethod.Post, $"/rest/v1/{tabla}", fila, ("Prefer", "return=minimal"));
    public async Task<T[]> Insertar<T>(string tabla, object fila, string campos) => Leer<T[]>(await Pedir(HttpMethod.Post, $"/rest/v1/{tabla}?select={campos}", fila, ("Prefer", "return=representation")));
    public Task Unir(string tabla, object fila) => Pedir(HttpMethod.Post, $"/rest/v1/{tabla}", fila, ("Prefer", "resolution=merge-duplicates,return=minimal"));
    public Task Cambiar(string tabla, string filtro, object fila) => Pedir(HttpMethod.Patch, $"/rest/v1/{tabla}?{filtro}", fila, ("Prefer", "return=minimal"));
    public async Task<T[]> Cambiar<T>(string tabla, string filtro, object fila, string campos) => Leer<T[]>(await Pedir(HttpMethod.Patch, $"/rest/v1/{tabla}?{filtro}&select={campos}", fila, ("Prefer", "return=representation")));
    public Task Borrar(string tabla, string filtro) => Pedir(HttpMethod.Delete, $"/rest/v1/{tabla}?{filtro}", cuerpo: null, ("Prefer", "return=minimal"));
    public Task<string> Rpc(string nombre, object datos) => Pedir(HttpMethod.Post, $"/rest/v1/rpc/{nombre}", datos);
    public async Task<T> Rpc<T>(string nombre, object datos) => Leer<T>(await Rpc(nombre, datos));

    public Task Subir(string cubo, string ruta, byte[] datos, string tipo) => Pedir(HttpMethod.Post, $"/storage/v1/object/{cubo}/{ruta}", () =>
    {
        var c = new ByteArrayContent(datos); c.Headers.ContentType = MediaTypeHeaderValue.Parse(tipo); return c;
    }, ("Cache-Control", "max-age=3600"), ("x-upsert", "false"));
    /// <summary>Sube a un enlace ya firmado de otro servidor: aquí no se manda nunca la sesión.</summary>
    public async Task SubirFirmado(string enlace, byte[] datos, IReadOnlyDictionary<string, string> cabeceras)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Put, enlace) { Content = new ByteArrayContent(datos) };
        foreach (var (nombre, valor) in cabeceras) if (!peticion.Headers.TryAddWithoutValidation(nombre, valor)) peticion.Content.Headers.TryAddWithoutValidation(nombre, valor);
        try
        {
            using var respuesta = await largo.SendAsync(peticion);
            if (!respuesta.IsSuccessStatusCode) throw new Explicado("No se pudo subir el archivo. Inténtalo de nuevo.");
        }
        catch (TaskCanceledException e) { throw new HttpRequestException("El servidor tarda demasiado.", e); }
    }
    public Task BorrarArchivos(string cubo, IReadOnlyCollection<string> rutas) => Pedir(HttpMethod.Delete, $"/storage/v1/object/{cubo}", new { prefixes = rutas });
    public static string EnlacePublico(string cubo, string ruta) => $"{Servidor.Url}/storage/v1/object/public/{cubo}/{string.Join("/", ruta.Split('/').Select(Uri.EscapeDataString))}";

    // ---- Sesión ----
    void Poner(Sesion? sesion, EstadoSesion estado)
    {
        Sesion = sesion; Estado = estado;
        guardado.Poner("sesion", sesion != null && Recordar ? JsonSerializer.Serialize(sesion, Formato) : null);
        Cambio?.Invoke();
    }
    Sesion Nueva(string texto)
    {
        var s = Leer<Sesion>(texto);
        return s with { Caduca = reloj.GetUtcNow().ToUnixTimeSeconds() + s.ExpiresIn };
    }
    Task<string> Entrada(string ruta, object cuerpo) => Enviar(HttpMethod.Post, Servidor.Url + "/auth/v1/" + ruta, Json(cuerpo), null);

    /// <summary>Recupera la sesión guardada al abrir la app.</summary>
    public async Task Empezar()
    {
        Sesion? s = null;
        try { if (guardado.Leer("sesion") is { } texto) s = Leer<Sesion>(texto); } catch (JsonException) { }
        if (s?.RefreshToken == null || s.User == null) { Poner(null, EstadoSesion.Fuera); return; }
        Sesion = s;
        if (s.Caduca - 60 > reloj.GetUtcNow().ToUnixTimeSeconds()) { Estado = EstadoSesion.Dentro; Cambio?.Invoke(); }
        else await Reintentar();
    }
    public async Task Reintentar()
    {
        if (Sesion == null) { Poner(null, EstadoSesion.Fuera); return; }
        try { await Renovar(Sesion.AccessToken); }
        catch (Exception e) when (e is HttpRequestException or ErrorServidor) { if (Sesion != null) { Estado = EstadoSesion.SinRed; Cambio?.Invoke(); } }
    }
    async Task<string?> Token()
    {
        if (Sesion == null) return null;
        if (Sesion.Caduca - 60 < reloj.GetUtcNow().ToUnixTimeSeconds()) await Renovar(Sesion.AccessToken);
        return Sesion?.AccessToken;
    }
    /// <summary>Renueva una sola vez aunque lo pidan varias peticiones a la vez: el permiso de renovación solo sirve una vez.</summary>
    async Task Renovar(string? viejo)
    {
        await renovando.WaitAsync();
        try
        {
            if (Sesion == null || Sesion.AccessToken != viejo) return;
            string texto;
            try { texto = await Entrada("token?grant_type=refresh_token", new { refresh_token = Sesion.RefreshToken }); }
            catch (ErrorServidor e) when (e.Codigo is >= 400 and < 500 and not 429) { Poner(null, EstadoSesion.Fuera); throw; }
            // Si mientras tanto se ha cerrado la sesión, no se vuelve a abrir.
            if (Sesion?.AccessToken == viejo) Poner(Nueva(texto), EstadoSesion.Dentro);
        }
        finally { renovando.Release(); }
    }
    public Task Renovar() => Renovar(Sesion?.AccessToken);

    public async Task Entrar(string correo, string clave) => Poner(Nueva(await Entrada("token?grant_type=password", new { email = correo, password = clave })), EstadoSesion.Dentro);
    /// <summary>Comprueba una clave sin tocar la sesión abierta.</summary>
    public async Task ComprobarClave(string correo, string clave)
    {
        var otra = Nueva(await Entrada("token?grant_type=password", new { email = correo, password = clave }));
        try { await Enviar(HttpMethod.Post, Servidor.Url + "/auth/v1/logout?scope=local", null, otra.AccessToken); } catch (Exception e) when (e is HttpRequestException or ErrorServidor) { }
    }
    static string AlAzar(int bytes) => Base64Url(RandomNumberGenerator.GetBytes(bytes));
    static string Base64Url(byte[] datos) => Convert.ToBase64String(datos).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    /// <summary>Página donde se elige la cuenta de Google. Solo este equipo puede usar el código que devuelve.</summary>
    public string EmpezarGoogle()
    {
        var secreto = AlAzar(48);
        guardado.Poner("google", secreto);
        var reto = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(secreto)));
        return $"{Servidor.Url}/auth/v1/authorize?provider=google&redirect_to={Uri.EscapeDataString(Servidor.Web)}&code_challenge={reto}&code_challenge_method=s256&prompt=select_account";
    }
    public async Task TerminarGoogle(string codigo)
    {
        var secreto = guardado.Leer("google") ?? throw new Explicado("Ese acceso no se pidió desde aquí.");
        guardado.Poner("google", null);
        Poner(Nueva(await Entrada("token?grant_type=pkce", new { auth_code = codigo, code_verifier = secreto })), EstadoSesion.Dentro);
    }
    // Los correos se abren en cualquier dispositivo: su enlace vuelve a esa página y no depende de esta app.
    static string VueltaWeb => "?redirect_to=" + Uri.EscapeDataString(Servidor.Web);
    public Task Registrar(string correo, string clave, string usuario) => Entrada("signup" + VueltaWeb, new { email = correo, password = clave, data = new { username = usuario } });
    public Task Recuperar(string correo) => Entrada("recover" + VueltaWeb, new { email = correo });
    public async Task Salir()
    {
        if (Sesion == null) return;
        // Un 401 o un 404 significan que esa sesión ya no existía.
        try { await Pedir(HttpMethod.Post, "/auth/v1/logout?scope=local"); } catch (ErrorServidor) { }
        Olvidar();
    }
    public void Olvidar() => Poner(null, EstadoSesion.Fuera);
    public Task SalirDeOtras() => Pedir(HttpMethod.Post, "/auth/v1/logout?scope=others");

    public async Task<Usuario> LeerUsuario() => PonerUsuario(Leer<Usuario>(await Pedir(HttpMethod.Get, "/auth/v1/user")));
    public async Task CambiarUsuario(object cambio) => PonerUsuario(Leer<Usuario>(await Pedir(HttpMethod.Put, "/auth/v1/user" + VueltaWeb, cambio)));
    Usuario PonerUsuario(Usuario u) { if (Sesion != null && Sesion.User.Id == u.Id) { Sesion = Sesion with { User = u }; if (Recordar) guardado.Poner("sesion", JsonSerializer.Serialize(Sesion, Formato)); } return u; }

    // ---- Dos pasos ----
    public bool FaltaCodigo => Sesion is { } s && s.User.Factors?.Any(f => f.Activo) == true && s.Nivel != "aal2";
    record Alta(string Id, DatosTotp Totp); record DatosTotp(string Secret, string Uri); record Reto(string Id);
    public async Task<AltaDosPasos> EmpezarDosPasos()
    {
        // Un intento a medias impediría crear otro con el mismo nombre.
        foreach (var f in (await LeerUsuario()).Factors ?? []) if (!f.Activo) await QuitarFactor(f.Id);
        var alta = Leer<Alta>(await Pedir(HttpMethod.Post, "/auth/v1/factors", new { factor_type = "totp", friendly_name = "IceGloo", issuer = "IceGloo" }));
        return new(alta.Id, alta.Totp.Secret, alta.Totp.Uri);
    }
    public async Task ComprobarCodigo(string factor, string codigo)
    {
        var reto = Leer<Reto>(await Pedir(HttpMethod.Post, $"/auth/v1/factors/{factor}/challenge", new { }));
        Poner(Nueva(await Pedir(HttpMethod.Post, $"/auth/v1/factors/{factor}/verify", new { challenge_id = reto.Id, code = codigo })), EstadoSesion.Dentro);
    }
    public Task QuitarFactor(string factor) => Pedir(HttpMethod.Delete, $"/auth/v1/factors/{factor}");
}
