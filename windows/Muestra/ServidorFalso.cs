using System.Globalization;
using System.Net;
using System.Text;

namespace IceGloo;

/// <summary>GitHub con una versión publicada.</summary>
public class VersionFalsa(string cuerpo = """{"tag_name":"v3.0.0-beta.2","assets":[{"name":"IceGloo-Setup.exe"}]}""", int estado = 200) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken c) => Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)estado) { Content = new StringContent(cuerpo) });
}
/// <summary>Contesta como Supabase, sin red. Para las pruebas y las capturas.</summary>
public class ServidorFalso : HttpMessageHandler
{
    public List<string> Pedidos { get; } = [];
    public List<string> Cuerpos { get; } = [];
    /// <summary>Cabeceras de cada pedido, para comprobar a quién se le manda la sesión.</summary>
    public List<string> Cabeceras { get; } = [];
    /// <summary>Respuestas que mandan sobre las normales: método y trozo de la dirección.</summary>
    public Dictionary<string, Func<(int Codigo, string Texto)>> Reglas { get; } = [];
    public bool SinRed { get; set; }
    public bool DosPasos { get; set; }
    public bool Admin { get; set; }
    /// <summary>Quién entra. Cada cuenta tiene su identificador y su correo.</summary>
    public string Persona { get; set; } = "yo";
    /// <summary>Lo que tarda cada respuesta, como en una red de verdad.</summary>
    public int Tarda { get; set; }
    public int Entradas { get; private set; }

    static string Hace(double s) => DateTimeOffset.UtcNow.AddSeconds(-s).ToString("O", CultureInfo.InvariantCulture);
    string Usuario => """{"id":"PERSONA","email":"ana@correo.com","identities":[{"provider":"email"},{"provider":"google"}],"factors":[FACTORES]}""".Replace("PERSONA", Persona).Replace("FACTORES", DosPasos ? """{"id":"f1","status":"verified","factor_type":"totp"}""" : "");
    public string Sesion(string nivel = "aal1", int dura = 3600)
    {
        var datos = Convert.ToBase64String(Encoding.UTF8.GetBytes($$"""{"aal":"{{nivel}}"}""")).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $$"""{"access_token":"x.{{datos}}.{{++Entradas}}","refresh_token":"r{{Entradas}}","expires_in":{{dura}},"user":{{Usuario}}}""";
    }
    (int, string) Contestar(string metodo, string ruta) => ruta switch
    {
        _ when ruta.Contains("/token?") => (200, Sesion()),
        _ when ruta.EndsWith("/verify") => (200, Sesion("aal2")),
        _ when ruta.EndsWith("/challenge") => (200, """{"id":"reto"}"""),
        _ when ruta.EndsWith("/factors") => (200, """{"id":"f1","totp":{"secret":"JBSWY3DPEHPK3PXP","uri":"otpauth://totp/IceGloo:ana@correo.com?secret=JBSWY3DPEHPK3PXP&issuer=IceGloo"}}"""),
        _ when ruta.Contains("/auth/v1/user") => (200, Usuario),
        _ when metodo != "GET" && ruta.Contains("/rpc/my_sessions") => (200, $$"""[{"id":"s1","device":"IceGloo/3.0.0 (Windows 11; HP Pavilion)","seen_at":"{{Hace(20)}}","is_current":true},{"id":"s2","device":"IceGloo/3.0.0 (Android 15; Pixel 8)","seen_at":"{{Hace(9000)}}","is_current":false}]"""),
        _ when ruta.Contains("/rpc/my_credits") => (200, """{"pro":true,"limit":3000,"left":2611.5,"renews":"2027-02-01","prices":{"apk":60,"windows":40,"ia":0.1,"store":5,"store_mb":1},"use":[{"kind":"apk","uses":3,"credits":180},{"kind":"store","uses":2,"credits":112},{"kind":"ia","uses":965,"credits":96.5}]}"""),
        _ when ruta.Contains("/rpc/my_storage") => (200, "1395864371"),
        _ when ruta.Contains("/rpc/username_available") => (200, "true"),
        _ when metodo != "GET" => (204, ""),
        _ when ruta.Contains("/ice_profiles") => (200, """[{"user_id":"PERSONA","username":"ana_01","avatar":null,"display_name":"Ana Ruiz","bio":"Hago juegos pequeños."}]""".Replace("PERSONA", Persona)),
        _ when ruta.Contains("/ice_devs") => (200, "[]"),
        _ when ruta.Contains("/ice_admins") => (200, Admin ? """[{"slot":1}]""" : "[]"),
        _ when ruta.Contains("/ice_file_versions") => (200, "[" + string.Join(",", new[] { 0, 0, 1, 2, 2, 2, 4, 5, 5, 7, 8, 8, 8, 8, 10, 12, 12 }.Select(d => $$"""{"created_at":"{{Hace(d * 86400)}}"}""")) + "]"),
        _ when ruta.Contains("/store_items") => (200, """[{"id":"a"},{"id":"c"},{"id":"d"}]"""),
        _ when ruta.Contains("/mcp_tokens") => (200, """[{"client_name":"Claude"}]"""),
        _ when ruta.Contains("/team_agents") => (200, """[{"model":"gemini-3-flash"}]"""),
        _ when ruta.Contains("/terminal_sessions") => (200, $$"""[{"seen_at":"{{Hace(2)}}"}]"""),
        _ when ruta.Contains("/terminal_commands") => (200, $$"""[{"id":1,"author_name":"Claude","command":"npm test","created_at":"{{Hace(5)}}"}]"""),
        _ when ruta.Contains("/ice_group_members") => (200, """[{"group_id":"g2"}]"""),
        _ => (200, "[]"),
    };
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken corte)
    {
        var ruta = peticion.RequestUri!.PathAndQuery; var linea = $"{peticion.Method} {ruta}";
        Pedidos.Add(linea); Cabeceras.Add(peticion.RequestUri.Host + " " + peticion.Headers + peticion.Content?.Headers); Cuerpos.Add(peticion.Content == null ? "" : await peticion.Content.ReadAsStringAsync(corte));
        if (Tarda > 0) await Task.Delay(Tarda + Pedidos.Count * 37 % Tarda, corte);
        if (SinRed) throw new HttpRequestException("Unable to resolve host");
        var regla = Reglas.FirstOrDefault(r => linea.Contains(r.Key)).Value;
        var (codigo, texto) = regla?.Invoke() ?? Contestar(peticion.Method.Method, ruta);
        return new((HttpStatusCode)codigo) { Content = new StringContent(texto, Encoding.UTF8, "application/json") };
    }
}
