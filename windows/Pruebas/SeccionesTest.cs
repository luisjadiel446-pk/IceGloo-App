namespace IceGloo;

public class SeccionesTest : ConReloj
{
    readonly FuenteFalsa f = new(); readonly CancellationTokenSource vida = new();
    Taller Abrir(FuenteFalsa? g = null) { var t = new Taller(g ?? f, vida.Token, new RecuerdoFalso(), Reloj); _ = t.Cargar(); Seguir(); return t; }
    class Cambiante : FuenteFalsa
    {
        public Func<Task<bool>>? Antes; public bool SinPermiso, SinGrupos, SinConexiones, ComandoViejo; public int Veces;
        public override async Task<ProyectoLleno?> Guardar(string id, IReadOnlyDictionary<string, string> poner, IReadOnlyList<string> quitar, string? nombre, string? principal) { Veces++; if (Antes != null) await Antes(); return SinPermiso ? null : await base.Guardar(id, poner, quitar, nombre, principal); }
        public override Task<Grupo[]> Grupos() => SinGrupos ? throw new HttpRequestException("sin red") : base.Grupos();
        public override Task<ConexionMcp[]> Conexiones() => SinConexiones ? throw new HttpRequestException("caído") : base.Conexiones();
        public override Task<ComandoTerminal[]> Comandos() => ComandoViejo ? Task.FromResult<ComandoTerminal[]>([new(1, "p1", "IA", "ls", "pendiente", null, null, null, DateTimeOffset.UtcNow.AddSeconds(-700).ToString("O"))]) : base.Comandos();
    }

    [Fact] public void Crea_un_programa_de_Windows()
    {
        var t = Abrir(); _ = t.Compilar(" Laberinto ", null, "windows"); Seguir();
        Assert.Equal(["compilar p1 Laberinto windows"], f.Hechos); Assert.Equal(["windows", "apk"], t.Compilaciones!.Select(c => c.Platform));
    }
    [Fact] public void Abre_el_principal_y_guarda_solo_al_dejar_de_escribir()
    {
        var t = Abrir(); Assert.Equal("index.html", t.Archivo); Assert.Equal(Estado.Guardado, t.Estado);
        t.Escribir("a"); Pasa(500); t.Escribir("ab"); Pasa(500); Assert.Empty(f.Hechos); Assert.Equal(Estado.Pendiente, t.Estado);
        Pasa(400); Assert.Equal(["guardar [index.html] []"], f.Hechos); Assert.Equal("ab", f.ServidorTiene.Files!["index.html"]); Assert.Equal(Estado.Guardado, t.Estado);
    }
    [Fact] public void Si_falla_la_red_avisa_y_reintenta_sin_perder_nada()
    {
        var g = new Cambiante { Antes = () => throw new HttpRequestException("sin red") }; var t = Abrir(g); t.Escribir("mio"); Pasa(900);
        Assert.Equal(Estado.Fallo, t.Estado); Assert.Equal("mio", t.Texto);
        _ = t.Abrir("p2"); Seguir(); Assert.Equal("p1", t.Abierto?.Id); Assert.True(t.Aviso!.Error);
        g.Antes = null; Pasa(10_100); Assert.Equal("mio", g.ServidorTiene.Files!["index.html"]); Assert.Equal(Estado.Guardado, t.Estado);
    }
    [Fact] public void Escribir_mientras_se_guarda_no_se_pierde_ni_corta_el_guardado()
    {
        var puerta = new TaskCompletionSource<bool>(); var g = new Cambiante { Antes = () => puerta.Task }; var t = Abrir(g);
        t.Escribir("uno"); Pasa(900); Assert.Equal(Estado.Guardando, t.Estado); t.Escribir("dos"); puerta.SetResult(true); Seguir();
        Assert.Equal("dos", t.Texto); Assert.Equal("uno", g.ServidorTiene.Files!["index.html"]); Assert.Equal(Estado.Pendiente, t.Estado);
        Pasa(900); Assert.Equal("dos", g.ServidorTiene.Files!["index.html"]); Assert.Equal(2, g.Hechos.Count);
    }
    [Fact] public void Sin_permiso_no_reintenta() { var g = new Cambiante { SinPermiso = true }; var t = Abrir(g); t.Escribir("x"); Pasa(60_000); Pasa(60_000); Assert.Equal(1, g.Veces); Assert.Equal(Estado.SinPermiso, t.Estado); }
    [Fact] public void Lo_que_cambia_otra_persona_llega_sin_pisar_lo_mio()
    {
        var t = Abrir(); t.Escribir("mio"); f.ServidorTiene = f.ServidorTiene with { Files = f.ServidorTiene.Files!.SetItem("styles.css", "suyo").SetItem("index.html", "suyo"), UpdatedAt = "2030-01-01T00:00:00Z" };
        _ = t.Mirar(); Seguir(); Assert.Equal("suyo", t.Contenido.Archivos["styles.css"]); Assert.Equal("mio", t.Texto);
        Pasa(900); Assert.Equal("mio", f.ServidorTiene.Files!["index.html"]); Assert.Equal("suyo", f.ServidorTiene.Files!["styles.css"]);
    }
    [Fact] public void Renombrar_y_borrar_archivos()
    {
        var t = Abrir(); Assert.NotNull(t.CrearArchivo("index.html")); Assert.NotNull(t.CrearArchivo("../x")); Assert.Null(t.CrearArchivo("a.html"));
        Assert.Null(t.RenombrarArchivo("index.html", "inicio.html")); Assert.Equal("inicio.html", t.Contenido.Principal); t.BorrarArchivo("a.html"); Assert.DoesNotContain("a.html", t.Pestanas);
        Pasa(900); Assert.False(f.ServidorTiene.Files!.ContainsKey("index.html")); Assert.True(f.ServidorTiene.Files!.ContainsKey("inicio.html"));
    }
    [Fact] public void Pulsar_dos_veces_hace_una_sola_cosa() { var g = new Cambiante(); var t = Abrir(g); var puerta = new TaskCompletionSource<bool>(); g.Antes = () => puerta.Task; t.Escribir("x"); _ = t.Crear("Uno"); _ = t.Crear("Uno"); puerta.SetResult(true); Seguir(); Assert.Equal(1, g.Hechos.Count(h => h == "crear Uno")); }
    [Fact] public void Una_actualizacion_callada_que_falla_no_borra_lo_que_se_ve()
    {
        var g = new Cambiante(); var s = new Grupos(g, vida.Token); _ = s.Cargar(); Seguir(); g.SinGrupos = true; _ = s.Cargar(true); Seguir(); Assert.Equal(2, s.Todos.Length); Assert.Null(s.Aviso);
        _ = s.Cargar(); Seguir(); Assert.True(s.Aviso!.Error); Assert.False(s.Cargando);
    }
    [Fact] public void Una_actualizacion_sin_novedades_no_redibuja() { var s = new Grupos(f, vida.Token); s.Entrar(new("g1", "Estudio Norte", "Juegos pequeños los fines de semana", "yo")); Seguir(); var veces = 0; s.Cambio += () => veces++; _ = s.Cargar(true); Seguir(); _ = s.MirarChat(); Seguir(); Assert.Equal(0, veces); }
    [Fact] public void Al_cerrar_la_sesion_no_llega_nada_tarde() { var s = new Tienda(f, vida.Token); vida.Cancel(); _ = s.Cargar(); Seguir(); Assert.Empty(s.Todas); Assert.False(s.Lista); }
    [Fact] public void El_servidor_de_conexiones_caido_no_tapa_lo_demas() { var s = new Conectores(new Cambiante { SinConexiones = true }, vida.Token); _ = s.Cargar(); Seguir(); Assert.Null(s.Conexiones); Assert.Single(s.Apps); Assert.Null(s.Aviso); }
    [Fact] public void La_biblioteca_suma_solo_lo_mio_y_cubre_treinta_dias() { var s = new Biblioteca(f, vida.Token); _ = s.Cargar(); Seguir(); Assert.Equal(30, s.PorDia.Length); Assert.Equal(3, s.PorDia[^1].Usos); Assert.All(s.Mias, p => Assert.Equal("yo", p.OwnerId)); }
    [Fact] public void Un_comando_pendiente_viejo_no_se_puede_aprobar() { var s = new Termux(new Cambiante { ComandoViejo = true }, vida.Token); _ = s.Cargar(); Seguir(); Assert.Empty(s.Pendientes); Assert.Single(s.Hechos); }
    [Fact] public void Permitir_todo_y_quitarlo()
    {
        var s = new Termux(f, vida.Token); _ = s.Cargar(); Seguir(); Assert.True(s.PuedeTodo(s.Pendientes[0])); Assert.Equal("Gemini", Assert.Single(s.Permisos).Name);
        _ = s.PermitirTodo(s.Pendientes[0]); Seguir(); _ = s.QuitarPermiso(s.Permisos[0]); Seguir(); Assert.Equal(["permitir 1", "quitar permiso c2"], f.Hechos);
    }
    [Fact] public void Los_permisos_del_servidor_se_explican() { Assert.Equal("No tienes permiso para hacer eso.", Seccion.Explicar(new ErrorServidor("42501 new row violates row-level security", 403))); Assert.Equal("Máximo 20 proyectos.", Seccion.Explicar(new ErrorServidor("P0001 Máximo 20 proyectos", 400))); }
}
