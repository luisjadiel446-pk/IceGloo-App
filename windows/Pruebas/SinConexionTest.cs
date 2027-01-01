using System.Collections.Immutable;
using System.Net;
using System.Text.Json.Nodes;

namespace IceGloo;

/// <summary>Un servidor con varios proyectos que se puede apagar.</summary>
class Apagable(FuenteFalsa f) : FuenteCon(f)
{
    public bool Apagado, SinEscribir, PierdeRespuesta; public List<string> Hechos { get; } = []; int reloj = 1;
    public Dictionary<string, ProyectoLleno> Todos { get; } = new() { ["p1"] = Nuevo("p1", "Laberinto", ("index.html", "uno"), ("b.js", "b")), ["p2"] = Nuevo("p2", "Otro", ("index.html", "dos")) };
    static ProyectoLleno Nuevo(string id, string nombre, params (string, string)[] a) => new(id, "yo", nombre, a.ToImmutableDictionary(x => x.Item1, x => x.Item2), "index.html", false, "2027-01-01T00:00:00Z");
    void Va() { if (Apagado) throw new HttpRequestException("Unable to resolve host"); }
    public override Task<Proyecto[]> Proyectos() { Va(); return Task.FromResult<Proyecto[]>([.. Todos.Values.Select(p => new Proyecto(p.Id, p.Name, p.OwnerId, p.IsTeam, p.UpdatedAt, p.UpdatedAt))]); }
    public override Task<ProyectoLleno?> Proyecto(string id) { Va(); return Task.FromResult(Todos.GetValueOrDefault(id)); }
    public override Task<string?> Cambiado(string id) { Va(); return Task.FromResult(Todos.GetValueOrDefault(id)?.UpdatedAt); }
    public override Task<ProyectoLleno?> Guardar(string id, IReadOnlyDictionary<string, string> poner, IReadOnlyList<string> quitar, string? nombre, string? principal)
    {
        Va(); Hechos.Add($"guardar {id} {string.Join(",", poner.Keys.Order())} {string.Join(",", quitar)}"); if (SinEscribir || !Todos.TryGetValue(id, out var p)) return Task.FromResult<ProyectoLleno?>(null);
        return Task.FromResult<ProyectoLleno?>(Todos[id] = p with { Files = p.Files!.SetItems(poner).RemoveRange(quitar), Name = nombre ?? p.Name, UpdatedAt = $"2027-01-01T00:00:0{reloj++}Z" });
    }
    public override Task<ProyectoLleno> Crear(Contenido c, bool equipo, string? id = null)
    {
        Va(); if (Todos.ContainsKey(id!)) throw new ErrorServidor("23505 duplicate key", 409);
        Todos[id!] = new(id!, "yo", c.Nombre, c.Archivos, c.Principal, equipo, "2027-01-01T00:01:00Z"); if (PierdeRespuesta) { PierdeRespuesta = false; throw new HttpRequestException("reset"); } return Task.FromResult(Todos[id!]);
    }
    public override Task BorrarProyecto(string id) { Va(); Todos.Remove(id); return Task.CompletedTask; }
    public override Task<Agregado[]> Extensiones() { Va(); return base.Extensiones(); }
    public override Task<Puesta[]> MisExtensiones() { Va(); return base.MisExtensiones(); }
    public override Task AgregarExtension(string id, string[] permisos) { Va(); return base.AgregarExtension(id, permisos); }
    public override Task<Dictionary<string, string>> ArchivosExtension(string id) { Va(); return Task.FromResult(new Dictionary<string, string> { ["index.html"] = id }); }
    public override Task<DatoExtension[]> LeerDatos(string id, bool comun, string clave, bool exacta) { Va(); return base.LeerDatos(id, comun, clave, exacta); }
    public override Task EscribirDato(string id, bool comun, string clave, JsonNode? valor) { Va(); return base.EscribirDato(id, comun, clave, valor); }
    public override Task<Registro?> EntrarExtension(string id, bool aceptar) { Va(); return base.EntrarExtension(id, aceptar); }
    public override Task<Publicacion[]> Store() { Va(); return base.Store(); }
    public override Task<Dictionary<string, string>> Leer(Publicacion p) { Va(); return Task.FromResult(new Dictionary<string, string> { ["index.html"] = p.Title }); }
}

public class SinConexionTest : ConReloj
{
    readonly FuenteFalsa falsa = new(); readonly Apagable s; readonly DiscoEnMemoria d = new(); FuenteLocal f;
    public SinConexionTest() { s = new(falsa); f = new(s, d, "yo"); }
    void Reabrir() => f = new(s, d, "yo");
    static ImmutableDictionary<string, string> A(string a, string b) => ImmutableDictionary<string, string>.Empty.Add(a, b);
    void Falla(Func<Task> hacer) => Assert.ThrowsAny<Explicado>(() => Espera(hacer()));

    [Fact] public void Un_proyecto_abierto_se_edita_sin_conexion_y_se_sube_al_volver()
    {
        Espera(f.Proyectos()); Espera(f.Proyecto("p1")); s.Apagado = true;
        Assert.Equal("uno2", Espera(f.Guardar("p1", A("index.html", "uno2"), [], null, null))!.Files!["index.html"]); Assert.True(f.SinRed && f.SoloAqui("p1"));
        Assert.Equal(["p1"], Espera(f.Proyectos()).Select(p => p.Id)); Falla(() => f.Proyecto("p2"));
        Reabrir(); Assert.Equal("uno2", Espera(f.Proyecto("p1"))!.Files!["index.html"]); Assert.False(Espera(f.Reconectar())); Assert.True(f.PorSubir);
        s.Todos["p1"] = s.Todos["p1"] with { Files = A("index.html", "uno").Add("b.js", "suyo"), UpdatedAt = "otro" }; s.Hechos.Clear(); s.Apagado = false; // otra persona cambia otro archivo
        Assert.True(Espera(f.Reconectar())); Assert.False(f.SinRed || f.PorSubir); Assert.Equal(["guardar p1 index.html "], s.Hechos); Assert.Equal("suyo", s.Todos["p1"].Files!["b.js"]); Assert.Equal("uno2", s.Todos["p1"].Files!["index.html"]); Assert.Equal("suyo", Espera(f.Proyecto("p1"))!.Files!["b.js"]);
    }
    [Fact] public void Un_proyecto_creado_sin_conexion_llega_una_sola_vez()
    {
        Espera(f.Proyectos()); s.Apagado = true; var p = Espera(f.Crear(new("Nuevo", "index.html", A("index.html", "a")), false)); Espera(f.Guardar(p.Id, A("index.html", "b"), [], null, null));
        Assert.Contains(p.Id, Espera(f.Proyectos()).Select(x => x.Id)); Assert.Equal(p.UpdatedAt, Espera(f.Cambiado(p.Id)));
        s.Apagado = false; s.PierdeRespuesta = true; Assert.False(Espera(f.Reconectar())); Assert.True(Espera(f.Reconectar())); Assert.Equal(3, s.Todos.Count); Assert.Equal("b", s.Todos[p.Id].Files!["index.html"]); Assert.False(f.PorSubir);
        s.Apagado = true; var q = Espera(f.Crear(new("Fuera", null, A("a.txt", "")), false)); Espera(f.BorrarProyecto(q.Id)); Assert.False(f.PorSubir);
    }
    [Fact] public void Si_ya_no_se_puede_escribir_se_guarda_una_copia()
    {
        foreach (var permiso in new[] { true, false })
        {
            Espera(f.Proyecto("p1")); s.Apagado = true; Espera(f.Guardar("p1", A("index.html", "mio"), [], null, null)); s.Apagado = false; if (permiso) s.SinEscribir = true; else s.Todos.Remove("p1");
            string? aviso = null; f.AlRescatar = n => aviso = n; Assert.True(Espera(f.Reconectar())); Assert.Equal("Laberinto", aviso); var copia = s.Todos.Values.Single(p => p.Name == "Laberinto (copia)"); Assert.Equal("mio", copia.Files!["index.html"]); Assert.False(f.PorSubir); s.Todos.Remove(copia.Id); s.SinEscribir = false;
        }
    }
    [Fact] public void Extensiones_y_paginas_ya_abiertas()
    {
        var todas = Espera(f.Extensiones()); Espera(f.MisExtensiones()); Espera(f.ArchivosExtension("x1")); Espera(f.AgregarExtension("x4", [])); var p = Espera(f.Store())[0]; Espera(f.Leer(p)); var r = Espera(f.EntrarExtension("x1", true)); s.Apagado = true;
        Assert.Equal(todas.Length, Espera(f.Extensiones()).Length); Assert.Equal("x1", Espera(f.ArchivosExtension("x1"))["index.html"]); Assert.Equal("x4", Espera(f.ArchivosExtension("x4"))["index.html"]); Assert.Equal(p.Title, Espera(f.Leer(p))["index.html"]);
        Falla(() => f.Leer(Espera(f.Store())[1])); Falla(() => f.ArchivosExtension("x3")); var sin = Espera(f.EntrarExtension("x1", false))!; Assert.Equal((r!.Id, ""), (sin.Id, sin.Codigo)); Falla(() => f.EntrarExtension("x3", false)); Falla(() => f.AgregarExtension("x5", []));
    }
    [Fact] public void Los_datos_de_una_extension_no_se_pierden_ni_se_inventan()
    {
        Espera(f.EscribirDato("x1", false, "nota/1", JsonValue.Create("hola"))); Espera(f.EscribirDato("x1", false, "otra", JsonValue.Create("x"))); Reabrir(); d.Vaciar(); Reabrir();
        Espera(f.LeerDatos("x1", false, "nota/", false)); s.Apagado = true; Assert.Equal(["nota/1"], Espera(f.LeerDatos("x1", false, "nota/", false)).Select(x => x.Key)); Assert.Empty(Espera(f.LeerDatos("x1", false, "nota/2", true)));
        Falla(() => f.LeerDatos("x1", false, "otra", true)); Falla(() => f.LeerDatos("x1", false, "", false)); // no se sabe: no se dice que no hay
        Espera(f.EscribirDato("x1", false, "nota/2", JsonValue.Create("dos"))); Espera(f.EscribirDato("x1", false, "nota/1", null)); Falla(() => f.EscribirDato("x1", true, "k", 1));
        Reabrir(); Assert.Equal(["nota/2"], Espera(f.LeerDatos("x1", false, "nota/", false)).Select(x => x.Key)); Assert.True(f.PorSubir); s.Apagado = false; Assert.True(Espera(f.Reconectar())); Assert.False(f.PorSubir);
        Assert.Equal(["nota/2", "otra"], falsa.Guardado.Where(x => x.Value != null).Select(x => x.Key.Item2).Order());
    }
    [Fact] public void Studio_dice_donde_esta_guardado()
    {
        var t = new Taller(f, default, new RecuerdoFalso(), Reloj); Espera(t.Cargar()); Assert.Equal("p1", t.Abierto!.Id); s.Apagado = true;
        t.Escribir("sin red"); Pasa(1000); Pasa(0); Assert.Equal(Estado.Local, t.Estado); Espera(t.PublicarExtension(() => { })); Assert.True(t.Aviso!.Error);
        s.Apagado = false; Assert.True(Espera(f.Reconectar())); Espera(t.Volver()); Assert.Equal(Estado.Guardado, t.Estado); Assert.Equal("sin red", t.Texto); Assert.Equal("sin red", s.Todos["p1"].Files!["index.html"]);
    }
    [Fact] public void Las_bibliotecas_ya_usadas_sirven_sin_conexion()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "icegloo-" + Guid.NewGuid().ToString("N")); var web = new Cdn(); var b = new Bibliotecas(carpeta, web);
        try
        {
            string? Pide(string u) => Espera(b.Pedir("https://unpkg.com" + u, [new("Accept-Encoding", "br"), new("Origin", "null")])) is { } r ? r.Cabeceras["Access-Control-Allow-Origin"] + System.Text.Encoding.UTF8.GetString(r.Datos) : null;
            Assert.Equal("*let a", Pide("/lib.js")); Assert.Null(Pide("/ultima")); Assert.Null(Pide("/mal")); Assert.Equal("null", web.Origen); web.Apagado = true;
            Assert.Equal("*let a", Pide("/lib.js")); Assert.Equal("*let a", Pide("/ultima")); Assert.Null(Pide("/nunca")); b.Vaciar(); Assert.Null(Pide("/lib.js"));
        }
        finally { b.Vaciar(); }
        Assert.True(Bibliotecas.EsBiblioteca("GET", "https://cdn.jsdelivr.net/x")); Assert.False(Bibliotecas.EsBiblioteca("POST", "https://cdn.jsdelivr.net/x")); Assert.False(Bibliotecas.EsBiblioteca("GET", "https://api.ejemplo.com/")); Assert.False(Bibliotecas.EsBiblioteca("GET", "http://unpkg.com/"));
    }
    sealed class Cdn : HttpMessageHandler
    {
        public bool Apagado; public string? Origen;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken c)
        {
            if (Apagado) throw new HttpRequestException("sin red"); Origen = p.Headers.GetValues("Origin").First(); var ruta = p.RequestUri!.AbsolutePath; if (ruta == "/ultima") p = new(HttpMethod.Get, "https://unpkg.com/lib.js");
            var r = new HttpResponseMessage(ruta == "/mal" ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = new StringContent("let a"), RequestMessage = p }; r.Headers.Add("Access-Control-Allow-Origin", "*"); return Task.FromResult(r);
        }
    }
    [Fact] public void Los_enlaces_llevan_la_direccion_bien_escrita()
    {
        Assert.StartsWith("https://claude.ai/customize/connectors?modal=add-custom-connector&connectorName=IceGloo&connectorUrl=https%3A%2F%2F", Enlaces.Claude); Assert.EndsWith(Uri.EscapeDataString(Servidor.Conector), Enlaces.Claude);
        var config = Uri.UnescapeDataString(Enlaces.Cursor.Split("config=")[1]); Assert.Equal(Servidor.Conector, JsonNode.Parse(Convert.FromBase64String(config))!["url"]!.ToString()); Assert.Equal("http", JsonNode.Parse(Uri.UnescapeDataString(Enlaces.VsCode.Split('?', 2)[1]))!["type"]!.ToString());
    }
}
