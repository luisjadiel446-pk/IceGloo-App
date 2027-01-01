using System.Text.Json.Nodes;

namespace IceGloo;

public class ExtensionesTest
{
    readonly FuenteFalsa f = new(); readonly RecuerdoFalso r = new();
    Extensiones Nueva() => new(f, CancellationToken.None, r);
    static Extension Lee(string json) => Extensible.Leer(new Dictionary<string, string> { [Extensible.Ficha] = json, ["a.html"] = "" });
    static JsonObject D(string json = "{}") => (JsonObject)JsonNode.Parse(json)!;
    static string[] Todo => [.. Extensible.Permisos.Select(p => p.Clave)];

    [Fact] public void Las_plantillas_son_validas() { Assert.NotNull(Extensible.Leer(Extensible.Plantilla("aspecto")).Aspecto?.Claro); foreach (var p in Extensible.Plantillas.Skip(1)) Assert.Equal("index.html", Extensible.Leer(Extensible.Plantilla(p.Carpeta)).Pagina); }
    [Theory]
    [InlineData("error de escritura", "{\"nombre\"")] [InlineData("error de escritura", "[]")] [InlineData("error de escritura", "{\"nombre\":\"A\",\"nombre\":\"B\"}")] [InlineData("«nombre»", "{}")] [InlineData("así la extensión", "{\"nombre\":\"A\"}")] [InlineData("que no existe", "{\"nombre\":\"A\",\"seccion\":\"b.html\"}")]
    [InlineData("El permiso «correo»", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":[\"correo\"]}")] [InlineData("le falta el color", "{\"nombre\":\"A\",\"tema\":{\"oscuro\":{}}}")] [InlineData("tiene que ser una lista", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":\"perfil\"}")]
    [InlineData("necesita «seccion»", "{\"nombre\":\"A\",\"tipo\":\"pesada\",\"panel\":\"a.html\"}")] [InlineData("no lleva «seccion»", "{\"nombre\":\"A\",\"tipo\":\"ligera\",\"seccion\":\"a.html\"}")] [InlineData("«ligera» o «pesada»", "{\"nombre\":\"A\",\"tipo\":\"media\",\"panel\":\"a.html\"}")]
    [InlineData("no es un sitio", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"internet\":[\"https://a.com/x\"]}")] [InlineData("«alto»", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"alto\":9000}")] [InlineData("«icono»", "{\"nombre\":\"A\",\"panel\":\"a.html\",\"icono\":\"a.html\"}")]
    public void Explica_lo_que_esta_mal(string dice, string json) => Assert.Contains(dice, Assert.Throws<Explicado>(() => Lee(json)).Message);
    [Fact] public void Un_aspecto_ilegible_no_se_acepta() => Assert.Contains("casi no se lee", Assert.Throws<Explicado>(() => Lee(Extensible.Plantilla("aspecto")[Extensible.Ficha].Replace("#F4F1FF", "#15132A"))).Message);
    [Fact] public async Task Sin_permiso_no_se_ve_nada_y_nunca_sale_el_correo()
    {
        var nada = new PuenteReal(f, FuenteFalsa.Extendidas[1], []); foreach (var que in new[] { "perfil", "proyectos", "archivos", "grupos", "sesion", "store" }) await Assert.ThrowsAsync<Explicado>(async () => await nada.Pedir(que, D()));
        var todo = new PuenteReal(f, FuenteFalsa.Extendidas[1], Todo); var salida = ""; foreach (var que in new[] { "perfil", "proyectos", "grupos" }) salida += (await todo.Pedir(que, D()))!.ToJsonString();
        Assert.Contains("ana_01", salida); Assert.Contains("Estudio Norte", salida); Assert.DoesNotContain("@", salida); Assert.DoesNotContain("Clase de dise", salida); // a ese grupo solo está invitada
        Assert.DoesNotContain("ana", (await new PuentePrueba(Todo).Pedir("perfil", D()))!.ToJsonString());
    }
    [Fact] public async Task Cada_parte_guarda_en_su_sitio()
    {
        foreach (var p in new Puente[] { new PuenteReal(f, FuenteFalsa.Extendidas[1], []), new PuentePrueba([]) })
        {
            await p.Pedir("guardar", D("""{"clave":"a","valor":{"n":1}}""")); await p.Pedir("guardar", D("""{"clave":"a","valor":2,"comun":true}"""));
            Assert.Equal("""{"n":1}""", (await p.Pedir("leer", D("""{"clave":"a"}""")))!.ToJsonString()); Assert.Single((JsonArray)(await p.Pedir("lista", D("""{"comun":true}""")))!);
            await p.Pedir("borrar", D("""{"clave":"a"}""")); Assert.Null(await p.Pedir("leer", D("""{"clave":"a"}"""))); Assert.Single((JsonArray)(await p.Pedir("lista", D("""{"comun":true}""")))!);
        }
    }
    [Fact] public async Task Las_respuestas_llevan_su_numero_y_los_fallos_se_explican()
    {
        var p = new PuentePrueba([]); var o = JsonNode.Parse((await p.Responder("""{"turn":3,"n":9,"what":"perfil","data":"{}"}"""))!)!; Assert.Equal(3, (int)o["turn"]!); Assert.Equal(9, (int)o["n"]!); Assert.False((bool)o["ok"]!); Assert.Contains("permiso", (string)o["value"]!);
        Assert.Null(await p.Responder("basura")); Assert.Contains("\"ok\":false", await p.Responder("""{"n":1,"what":"leer","data":"{"}"""));
    }
    [Fact] public async Task Agregar_un_aspecto_lo_pone_y_se_recuerda_al_volver()
    {
        f.Puestas.Clear(); var x = Nueva(); await x.Cargar(); Assert.Null(x.Aspecto); await x.Agregar(FuenteFalsa.Extendidas[1]); Assert.Equal("x2", x.Usado); Assert.NotNull(Nueva().Aspecto);
        var antes = x.Aspecto; await x.Cargar(); Assert.Same(antes, x.Aspecto); // si no ha cambiado, la ventana no se vuelve a dibujar
        await x.Quitar(FuenteFalsa.Extendidas[1]); Assert.Null(x.Aspecto); Assert.Null(Nueva().Aspecto); Assert.Equal(["agregar x2", "quitar x2"], f.Hechos);
    }
    [Fact] public async Task Las_ligeras_se_aceptan_enteras_y_las_pesadas_solo_internet()
    {
        f.Puestas.Clear(); var x = Nueva(); await x.Cargar(); var (pesada, ligera) = (FuenteFalsa.Extendidas[2], FuenteFalsa.Extendidas[4]); Assert.Equal(["internet:api.ejemplo.com"], x.Faltan(pesada)); Assert.Equal(["proyectos"], x.Faltan(ligera));
        await x.Agregar(pesada); await x.Agregar(ligera); Assert.Equal(["agregar x3 internet:api.ejemplo.com", "agregar x5 proyectos"], f.Hechos); Assert.Equal("x3", Assert.Single(x.ConSeccion).Id); Assert.Equal("x5", Assert.Single(x.ConHerramienta).Id);
        await x.Permitir(pesada, "grupos", true); Assert.Equal("agregar x3 grupos,internet:api.ejemplo.com", f.Hechos[^1]); await x.Permitir(pesada, "grupos", false); Assert.Equal(["internet:api.ejemplo.com"], f.Puestas[^1].Granted);
    }
    [Fact] public async Task Una_pesada_pregunta_al_usarlo_y_no_insiste()
    {
        var digo = false; var veces = 0; var p = new PuenteReal(f, FuenteFalsa.Extendidas[2], ["internet:api.ejemplo.com"]) { Preguntar = _ => { veces++; return Task.FromResult(digo); } }; Assert.Equal(["api.ejemplo.com"], p.Sitios);
        Task Niega(string que) => Assert.ThrowsAsync<Explicado>(() => p.Pedir(que, D()));
        await Niega("proyectos"); Assert.Equal(0, veces); // no lo pide en su ficha: ni se pregunta
        await Niega("grupos"); await Niega("grupos"); await Niega("grupos"); Assert.Equal(2, veces);
        digo = true; await p.Pedir("perfil", D()); await p.Pedir("perfil", D()); Assert.Equal(3, veces); Assert.Equal("agregar x3 internet:api.ejemplo.com,perfil", f.Hechos[^1]);
    }
    [Fact] public async Task Registrarse_pregunta_una_vez_y_no_da_el_correo()
    {
        var p = new PuenteReal(f, FuenteFalsa.Extendidas[2], []); await Assert.ThrowsAsync<Explicado>(() => p.Pedir("entrar", D())); Assert.Null(f.Registrado); var veces = 0; p.Preguntar = _ => { veces++; return Task.FromResult(true); };
        var yo = (await p.Pedir("entrar", D()))!; await p.Pedir("entrar", D()); Assert.Equal(1, veces); Assert.Equal("r-x3", (string)yo["id"]!); Assert.DoesNotContain("@", yo.ToJsonString()); Assert.DoesNotContain("\"yo\"", yo.ToJsonString());
    }
    [Fact] public async Task Una_herramienta_recibe_el_proyecto_abierto()
    {
        var e = FuenteFalsa.Extendidas[4]; await Assert.ThrowsAsync<Explicado>(() => new PuenteReal(f, e, ["proyectos"]).Pedir("proyecto", D()));
        Assert.Contains("index.html", (await new PuenteReal(f, e, ["proyectos"], () => ("p1", Estudio.Plantilla)).Pedir("proyecto", D()))!.ToJsonString());
    }
    [Fact] public void Solo_entra_a_los_sitios_aceptados()
    {
        string[] s = ["api.a.com", "*.b.com"]; Assert.True(Extensible.SitioPermitido("api.a.com", s)); Assert.True(Extensible.SitioPermitido("x.b.com", s)); Assert.True(Extensible.SitioPermitido("z.net", ["*"]));
        foreach (var no in new[] { "a.com", "api.a.com.malo.net", "malob.com", "b.com" }) Assert.False(Extensible.SitioPermitido(no, s), no);
    }
    [Fact] public async Task Lo_de_un_desarrollador_espera_revision()
    {
        var x = Nueva(); await x.CargarEnvios(); Assert.Equal("Marea", Assert.Single(x.Envios).Name);
        var a = new Admin(f, CancellationToken.None); a.Ver(PestanaAdmin.Extensiones); await a.Cargar(); Assert.Equal("Radio Norte", Assert.Single(a.Envios).Name); Assert.Equal("leo_dev", a.Autores["leo"].Username);
        await a.Revisar(a.Envios[0], false, "Falta el icono"); await a.Desarrollador(" @ana_01 ", true); Assert.Equal(["revisar v1 False Falta el icono", "dev ana_01 True"], f.Hechos);
    }
    [Fact] public async Task Crear_abre_un_proyecto_con_la_plantilla() { string? id = null; await Nueva().Crear("seccion", i => id = i); Assert.Equal("nuevo", id); Assert.Equal(["crear Notas"], f.Hechos); }
    [Fact] public void El_servidor_explica_por_que_no() => Assert.Equal("Solo administración puede hacer eso.", Seccion.Explicar(new ErrorServidor("ICE: Solo administración puede hacer eso.", 400)));
}
