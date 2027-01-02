using System.Collections.Immutable;
using static IceGloo.Logica;
using static IceGloo.Estudio;

namespace IceGloo;

public class LogicaTest
{
    [Fact] public void El_correo_admite_cuentas_de_administracion()
    {
        Assert.Equal("admin3@admin.icegloo.invalid", CorreoDeAcceso(" Admin3 ")); Assert.Equal("ana@correo.com", CorreoDeAcceso("ana@correo.com "));
        Assert.All(["admin9", "ana", "ana@", "a b@c.d", ""], malo => Assert.Null(CorreoDeAcceso(malo)));
    }
    [Fact] public void Nombres_de_usuario() { Assert.True(UsuarioValido("ana_01.b")); Assert.All(["ab", "Ana", "ana maria", "ñandu", new string('a', 21), "ana\n"], malo => Assert.False(UsuarioValido(malo))); }
    [Theory, InlineData("", 0), InlineData("Corta1!", 1), InlineData("aaaaaaaaaaaaaaaaaa", 1), InlineData("abcdefghijkl", 2), InlineData("Caballo-Verde-2026", 5)]
    public void Fuerza_de_la_clave(string clave, int nivel) => Assert.Equal(nivel, FuerzaClave(clave));
    [Fact] public void Solo_vale_el_enlace_propio_con_codigo()
    {
        Assert.Equal("abc-123_XYZ", CodigoDeEnlace("icegloo://login?code=abc-123_XYZ")); Assert.Equal("abc-123_XYZ", CodigoDeEnlace("icegloo://login?a=b&code=abc-123_XYZ"));
        Assert.Equal("abc-123_XYZ", CodigoDeEnlace("icegloo://login/?code=abc-123_XYZ")); // Windows puede añadir la barra
        Assert.All([null, "", "icegloo://login", "icegloo://otro?code=abcdefgh", "https://login?code=abcdefgh", "icegloo://login?code=corto", "icegloo://login?code=<script>", "icegloo://login?error=access_denied", "no es % un enlace"], malo => Assert.Null(CodigoDeEnlace(malo)));
    }
    [Fact] public void Enlace_compartido_de_la_Store()
    {
        const string id = "0b4580a5-cb35-4287-ba5a-4c85a69e3a13";
        Assert.Equal(id, FichaDeEnlace("icegloo://app?id=" + id)); Assert.Equal(id, FichaDeEnlace("icegloo://app/?id=" + id.ToUpperInvariant())); // Windows puede añadir la barra
        Assert.All([null, "", "icegloo://app", "icegloo://app?id=1", "icegloo://login?id=" + id, "https://app?id=" + id, $"icegloo://app?id={id}&x=1", $"icegloo://app?id={id}\n"], malo => Assert.Null(FichaDeEnlace(malo)));
    }
    [Theory]
    [InlineData("v3.0.0-beta.8", "3.0.0 beta 7", true)] [InlineData("v3.0.0-beta.10", "3.0.0 beta 9", true)] [InlineData("v3.0.0", "3.0.0 beta 99", true)] [InlineData("v3.0.1-beta.1", "3.0.0", true)] [InlineData("3.10.0", "3.9.9", true)]
    [InlineData("v3.0.0-beta.7", "3.0.0 beta 7", false)] [InlineData("v3.0.0-beta.7", "3.0.0 beta 8", false)] [InlineData("v3.0.0-beta.7", "3.0.0", false)] [InlineData("v2.9.9", "3.0.0 beta 1", false)] [InlineData("otra", "3.0.0", false)] [InlineData(null, "3.0.0", false)] [InlineData("v3.0.0", "?", false)]
    public void Versiones_nuevas(string? publicada, string actual, bool nueva) => Assert.Equal(nueva, Actualizacion.EsNueva(publicada, actual));
    [Fact] public void Las_dos_apps_llevan_la_misma_version()
    {
        static string Aqui([System.Runtime.CompilerServices.CallerFilePath] string ruta = "") => Path.GetDirectoryName(ruta)!;
        string Saca(string archivo, string patron) => System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(Aqui(), "..", "..", archivo)), patron).Groups[1].Value;
        var app = Saca("windows/App/IceGloo.csproj", "<InformationalVersion>(.+?)<"); var gradle = "android/app/build.gradle.kts";
        Assert.Equal(app, Saca("windows/instalador.iss", @"AppVersion=([^\r\n]+)")); Assert.Equal(app, Saca(gradle, "val version = \"(.+?)\"") + " " + Saca(gradle, "val etapa = \"(.+?)\""));
    }
    [Fact] public void Errores_comprensibles()
    {
        Assert.Contains("Revisa el correo", MensajeError("Invalid login credentials", 400, Accion.Entrar)); Assert.Contains("Confirma tu correo", MensajeError("Email not confirmed", 400, Accion.Entrar));
        Assert.Contains("varios intentos", MensajeError(null, 429, Accion.Entrar)); Assert.Contains("No hay conexión", MensajeError("Unable to resolve host", null)); Assert.Contains("código", MensajeError("Invalid TOTP code entered", 422));
    }
    [Fact] public void Dispositivos_de_las_sesiones()
    {
        Assert.Equal(new("Pixel 8 · app 3.0.0", true), Dispositivo("IceGloo/3.0.0 (Android 15; Pixel 8)")); Assert.Equal(new("HP Pavilion · app 3.0.0", false), Dispositivo("IceGloo/3.0.0 (Windows 11; HP Pavilion)"));
        Assert.Equal(new("Windows · Edge", false), Dispositivo("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 Edg/140.0"));
        Assert.Equal(new("iPhone · Safari", true), Dispositivo("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile Safari/604.1")); Assert.Equal("Dispositivo desconocido", Dispositivo("").Nombre);
    }
    [Theory, InlineData("2026-12-31T12:00:30Z", "Ahora"), InlineData("2026-12-31T11:55:00Z", "Hace 5 min"), InlineData("2026-12-31T09:00:00Z", "Hace 3 h"), InlineData("2026-12-30T11:00:00Z", "Ayer"), InlineData("2026-12-27T11:00:00Z", "Hace 4 días"), InlineData("2026-05-02T11:00:00Z", "2 may 2026")]
    public void Tiempo_transcurrido(string fecha, string dice) => Assert.Equal(dice, Hace(Momento(fecha), Momento("2026-12-31T12:00:00Z"), TimeZoneInfo.Utc));
    [Fact] public void Tamano_legible() { Assert.Equal("0 B", Tamano(0)); Assert.Equal("1,5 KB", Tamano(1536)); Assert.Equal("12 MB", Tamano(12L * 1024 * 1024)); Assert.Equal("5 GB", Tamano(EspacioGratis)); }
    [Fact] public void Actividad_por_dia() => Assert.Equal([1, 0, 2], PorDia(new[] { "2026-12-31T01:00:00Z", "2026-12-31T02:00:00Z", "2026-12-29T02:00:00Z", "2026-12-01T02:00:00Z" }.Select(Momento), 3, new(2026, 12, 31), TimeZoneInfo.Utc));
    [Fact] public void Precios_de_los_planes() { Assert.Equal([0, 39, 89], Planes.Select(p => p.AlMes(true))); Assert.Equal([0, 49, 111], Planes.Select(p => p.AlMes(false))); }

    static Contenido C(string nombre, params (string, string)[] a) => new(nombre, null, a.ToImmutableDictionary(x => x.Item1, x => x.Item2));
    [Fact] public void Al_unir_gana_lo_mio_solo_en_lo_que_he_tocado()
    {
        var r = Unir(C("N", ("a", "mio"), ("b", "1"), ("z", "1")), C("N", ("a", "1"), ("b", "1"), ("z", "1")), C("R", ("a", "otro"), ("b", "otro"), ("d", "nuevo")));
        Assert.Equal("R", r.Nombre); Assert.Equal([("a", "mio"), ("b", "otro"), ("d", "nuevo")], r.Archivos.OrderBy(x => x.Key).Select(x => (x.Key, x.Value)));
        Assert.Equal(["nuevo"], Unir(C("N", ("nuevo", "x")), C("N", ("viejo", "1")), C("N", ("viejo", "2"))).Archivos.Keys);
    }
    [Fact] public void Nombres_de_archivo() { Assert.All(["index.html", "js/juego.js", "a b.css"], x => Assert.True(NombreArchivoValido(x))); Assert.All(["", "../a", "/a", "a/", "a//b", "ñ.html", new string('a', 81), "a\n"], x => Assert.False(NombreArchivoValido(x))); }
    [Fact] public void El_explorador_agrupa_y_pliega()
    {
        string[] n = ["index.html", "js/a.js", "js/lib/b.js"];
        Assert.Equal(["js/", "js/lib/", "js/lib/b.js", "js/a.js", "index.html"], Arbol(n, ImmutableHashSet<string>.Empty).Select(r => r.Ruta)); Assert.Equal(["js/", "index.html"], Arbol(n, ImmutableHashSet.Create("js/")).Select(r => r.Ruta));
    }
    [Fact] public void Los_colores_caen_dentro_del_texto_y_sin_pisarse()
    {
        var t = "<a href=\"x\">1</a><!-- <b> -->"; var fin = 0;
        foreach (var x in Colorear(t, "a.html")) { Assert.True(x.Desde >= fin && x.Hasta <= t.Length && x.Hasta > x.Desde); fin = x.Hasta; }
        Assert.True(fin > 0); Assert.Empty(Colorear(new string('x', 50_000), "a.js"));
    }
    [Fact(Timeout = 20000)] public async Task Un_texto_retorcido_no_cuelga_el_editor()
    {
        static string Rep(string t, int n) => string.Concat(Enumerable.Repeat(t, n));
        await Parallel.ForEachAsync(new[] { "a.js", "a.css", "a.html", "a.py", "a.json", "a.md" }, async (n, _) =>
        {
            await Task.Yield();
            foreach (var t in new[] { Rep("\"\\", 19_000), Rep("<!--", 9_000), Rep("/*", 19_000) }.Concat(new[] { "a", ".a", "\"", " ", "a:", "a=", "<a ", "`", "[", "{", "'\\" }.Select(x => Rep(x, 39_000 / x.Length))))
            { var reloj = System.Diagnostics.Stopwatch.StartNew(); Colorear(t, n); Assert.True(reloj.ElapsedMilliseconds < 1500, $"{n} {t[..4]} {reloj.ElapsedMilliseconds} ms"); }
        });
    }
    [Fact] public void Cada_cosa_lleva_su_color()
    {
        static (string, Tinta)[] De(string t, string n) => [.. Colorear(t, n).Select(x => (t[x.Desde..x.Hasta], x.Tinta))];
        Assert.Equal([(".a", Tinta.Etiqueta), ("color", Tinta.Atributo), ("#fff", Tinta.Numero)], De(".a { color: #fff; }", "a.css"));
        Assert.Equal([("<a", Tinta.Etiqueta), ("href", Tinta.Atributo), ("\"x\"", Tinta.Texto), (">", Tinta.Etiqueta)], De("<a href=\"x\">", "a.html"));
        Assert.Equal([("\"k\"", Tinta.Atributo), ("\"v\"", Tinta.Texto)], De("{\"k\": \"v\"}", "a.json"));
        Assert.Equal([("const", Tinta.Palabra), ("\"a\\\"b\"", Tinta.Texto), ("// c", Tinta.Comentario)], De("const x = \"a\\\"b\"; // c", "a.js"));
        Assert.Equal([("def", Tinta.Palabra), ("\"\"\"d\"\"\"", Tinta.Texto)], De("def f(): \"\"\"d\"\"\"", "a.py"));
    }
    [Fact] public void Un_comando_disfrazado_se_ve() { Assert.Equal("ls \\u{202e}fr- mr", Visible("ls \u202Efr- mr")); Assert.Equal("a\nb", Visible("a\nb")); Assert.Equal("'a'\\''b'", EntreComillas("a'b")); }
    [Fact] public void El_csv_no_lleva_formulas_ni_rompe_casillas() { var t = RegistroCsv([new(1, "=1+1", "di \"hola\", tú", "2026")]); Assert.Contains("\"'=1+1\"", t); Assert.Contains("\"di \"\"hola\"\", tú\"", t); }
    [Fact] public void La_plantilla_no_lleva_saltos_de_Windows() => Assert.All(Plantilla.Archivos.Values, t => { Assert.DoesNotContain("\r", t); Assert.EndsWith("\n", t); });

    [Fact] public void Los_creditos_dicen_para_cuanto_alcanza()
    {
        Creditos C(double quedan) => new(false, 1000, quedan, "2027-02-01", new() { ["apk"] = 60, ["windows"] = 40, ["ia"] = .1, ["store"] = 5, ["store_mb"] = 2 }, [new("ia", 1234, 123.4)]);
        Assert.Equal([16L, 25, 10000, 142], Logica.Servicios(C(1000)).Select(x => x.Quedan)); Assert.Equal([0L, 0, 3, 0], Logica.Servicios(C(.3)).Select(x => x.Quedan)); Assert.Equal(1234, Logica.Servicios(C(1000))[2].Usos);
        Assert.Equal("1 crédito cada 10 acciones", Logica.Servicios(C(1000))[2].Precio); Assert.Equal("1 de febrero", Logica.Renueva(C(1))); Assert.Equal("2.611,5", Logica.Creditos(2611.5));
    }
}
