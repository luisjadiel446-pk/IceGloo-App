using System.Text.Json.Nodes;

namespace IceGloo;

public class ExtensionesTest
{
    readonly FuenteFalsa f = new(); readonly RecuerdoFalso r = new();
    Extensiones Nueva() => new(f, CancellationToken.None, r);
    static Extension Lee(string json) => Extensible.Leer(new Dictionary<string, string> { [Extensible.Ficha] = json, ["a.html"] = "" });
    static JsonObject D(string json = "{}") => (JsonObject)JsonNode.Parse(json)!;
    static string[] Todo => [.. Extensible.Permisos.Select(p => p.Clave)];

    [Fact] public void Las_plantillas_son_validas() { Assert.NotNull(Extensible.Leer(Extensible.Plantilla("aspecto")).Aspecto?.Claro); Assert.Equal("index.html", Extensible.Leer(Extensible.Plantilla("seccion")).Seccion); }
    [Theory]
    [InlineData("error de escritura", "{\"nombre\"")] [InlineData("error de escritura", "[]")] [InlineData("error de escritura", "{\"nombre\":\"A\",\"nombre\":\"B\"}")] [InlineData("«nombre»", "{}")] [InlineData("así la extensión", "{\"nombre\":\"A\"}")] [InlineData("que no existe", "{\"nombre\":\"A\",\"seccion\":\"b.html\"}")]
    [InlineData("El permiso «correo»", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":[\"correo\"]}")] [InlineData("le falta el color", "{\"nombre\":\"A\",\"tema\":{\"oscuro\":{}}}")] [InlineData("tiene que ser una lista", "{\"nombre\":\"A\",\"seccion\":\"a.html\",\"permisos\":\"perfil\"}")]
    public void Explica_lo_que_esta_mal(string dice, string json) => Assert.Contains(dice, Assert.Throws<Explicado>(() => Lee(json)).Message);
    [Fact] public void Un_aspecto_ilegible_no_se_acepta() => Assert.Contains("casi no se lee", Assert.Throws<Explicado>(() => Lee(Extensible.Plantilla("aspecto")[Extensible.Ficha].Replace("#F4F1FF", "#15132A"))).Message);
    [Fact] public async Task Sin_permiso_no_se_ve_nada_y_nunca_sale_el_correo()
    {
        var nada = new PuenteReal(f, "x1", []); foreach (var que in new[] { "perfil", "proyectos", "archivos", "grupos", "sesion", "store" }) await Assert.ThrowsAsync<Explicado>(async () => await nada.Pedir(que, D()));
        var todo = new PuenteReal(f, "x1", Todo); var salida = ""; foreach (var que in new[] { "perfil", "proyectos", "grupos" }) salida += (await todo.Pedir(que, D()))!.ToJsonString();
        Assert.Contains("ana_01", salida); Assert.Contains("Estudio Norte", salida); Assert.DoesNotContain("@", salida); Assert.DoesNotContain("Clase de dise", salida); // a ese grupo solo está invitada
        Assert.DoesNotContain("ana", (await new PuentePrueba(Todo).Pedir("perfil", D()))!.ToJsonString());
    }
    [Fact] public async Task Cada_parte_guarda_en_su_sitio()
    {
        foreach (var p in new Puente[] { new PuenteReal(f, "x1", []), new PuentePrueba([]) })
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
    [Fact] public async Task Si_pide_permisos_nuevos_no_se_abre_hasta_aceptarlos()
    {
        f.Puestas.Clear(); f.Puestas.Add(new("x3", ["perfil"])); var x = Nueva(); var e = FuenteFalsa.Extendidas[2]; await x.Cargar(); await x.Entrar(e); Assert.Null(x.Abierta); Assert.Equal(["grupos"], x.Faltan(e));
        await x.Agregar(e); await x.Entrar(e); Assert.Equal("ext-x3", x.Abierta?.Pagina.Id); await x.Quitar(e); Assert.Null(x.Abierta);
    }
    [Fact] public async Task Crear_abre_un_proyecto_con_la_plantilla() { string? id = null; await Nueva().Crear("seccion", i => id = i); Assert.Equal("nuevo", id); Assert.Equal(["crear Notas"], f.Hechos); }
    [Fact] public void El_servidor_explica_por_que_no() => Assert.Equal("Solo administración puede hacer eso.", Seccion.Explicar(new ErrorServidor("ICE: Solo administración puede hacer eso.", 400)));
}
