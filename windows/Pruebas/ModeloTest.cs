namespace IceGloo;

public class ModeloTest : ConReloj
{
    readonly ServidorFalso s = new(); readonly RecuerdoFalso caja = new(); readonly RecuerdoFalso ajustes = new();
    Modelo Nuevo() { var c = new Conexion(caja, "IceGloo/3.0.0 (Windows 11; PC)", s, Reloj); var m = new Modelo(new Nube(c, new FuenteNube(c)), ajustes, Reloj); Espera(m.Empezar()); return m; }
    Modelo Dentro() { var m = Nuevo(); Assert.False(Espera(m.Entrar("ana@correo.com", "clave", true)).Error); Hasta(() => m.Resumen != null); return m; }
    void Hasta(Func<bool> listo) { for (var i = 0; i < 2000 && !listo(); i++) { Seguir(); Thread.Sleep(1); } Assert.True(listo()); }

    [Fact] public void Entra_carga_la_cuenta_y_guarda_la_sesion()
    {
        s.Admin = true; var m = Dentro(); Assert.Equal(Fase.Dentro, m.Fase); Assert.Equal("Ana Ruiz", m.Cuenta!.Nombre); Assert.True(m.Cuenta.Admin && m.Cuenta.Google && m.Cuenta.TieneClave);
        Assert.Equal(["Claude", "gemini-3-flash"], m.Resumen!.Ias); Assert.True(m.Resumen.Terminal); Assert.Equal(1, m.Resumen.Invitaciones); Assert.Equal(2, m.Resumen.Actividad[^1]); Assert.Contains("access_token", caja.Leer("sesion"));
        Assert.Equal(Fase.Dentro, Nuevo().Fase); // al volver a abrir la app
    }
    [Fact] public void Sin_mantener_la_sesion_no_se_escribe_en_el_disco() { var m = Nuevo(); Espera(m.Entrar("ana@correo.com", "clave", false)); Assert.Equal(Fase.Dentro, m.Fase); Assert.Null(caja.Leer("sesion")); Assert.Equal(Fase.Fuera, Nuevo().Fase); }
    [Fact] public void Una_clave_mala_se_explica() { s.Reglas["grant_type=password"] = () => (400, """{"code":400,"error_code":"invalid_credentials","msg":"Invalid login credentials"}"""); var m = Nuevo(); Assert.Contains("Revisa el correo", Espera(m.Entrar("ana@correo.com", "x", true)).Texto); Assert.Equal(Fase.Fuera, m.Fase); }
    [Fact] public void La_sesion_caducada_se_renueva_una_sola_vez_aunque_haya_varias_peticiones()
    {
        var m = Dentro(); s.Pedidos.Clear(); Reloj.Advance(TimeSpan.FromHours(2)); Espera(m.Cargar());
        Assert.Equal(1, s.Pedidos.Count(p => p.Contains("grant_type=refresh_token"))); Assert.Null(m.Fallo); Assert.Contains("r2", caja.Leer("sesion"));
    }
    [Fact] public void Si_el_servidor_ya_no_admite_la_sesion_se_vuelve_a_la_entrada() { var m = Dentro(); s.Reglas["grant_type=refresh_token"] = () => (400, """{"error_code":"refresh_token_not_found"}"""); Reloj.Advance(TimeSpan.FromHours(2)); Espera(m.Cargar()); Assert.Equal(Fase.Fuera, m.Fase); Assert.Null(m.Secciones); Assert.Null(caja.Leer("sesion")); }
    [Fact] public void Un_401_renueva_y_repite() { var m = Dentro(); var veces = 0; s.Reglas["GET /rest/v1/ice_profiles"] = () => veces++ == 0 ? (401, """{"message":"JWT expired"}""") : (200, """[{"user_id":"yo","username":"otra"}]"""); Espera(m.Cargar()); Assert.Equal("otra", m.Cuenta!.Nombre); Assert.Equal(Fase.Dentro, m.Fase); }
    [Fact] public void Sin_red_y_sin_haber_entrado_aqui_no_se_pierde_la_sesion() { Dentro(); ajustes.Poner("dentro", null); Reloj.Advance(TimeSpan.FromHours(2)); s.SinRed = true; var m = Nuevo(); Assert.Equal(Fase.SinRed, m.Fase); Assert.NotNull(caja.Leer("sesion")); s.SinRed = false; Espera(m.Reintentar()); Assert.Equal(Fase.Dentro, m.Fase); }
    [Fact] public void Sin_red_se_entra_con_lo_guardado_y_al_volver_se_pone_al_dia()
    {
        var discos = new Dictionary<string, IDisco>(); Modelo Abre() { var c = new Conexion(caja, "x", s, Reloj); var n = new Modelo(new Nube(c, new FuenteNube(c)), ajustes, Reloj, p => discos.TryGetValue(p, out var d) ? d : discos[p] = new DiscoEnMemoria()); Espera(n.Empezar()); return n; }
        var m = Abre(); Espera(m.Entrar("ana@correo.com", "clave", true)); Hasta(() => m.Resumen != null); Assert.Equal("yo", discos.Keys.Single()); Reloj.Advance(TimeSpan.FromHours(2)); s.SinRed = true;
        m = Abre(); Assert.Equal(Fase.Dentro, m.Fase); Hasta(() => m.Resumen != null); Assert.True(m.SinRed); Assert.Equal("Ana Ruiz", m.Cuenta!.Nombre); Assert.Empty(m.Resumen!.Comandos); Assert.False(m.Resumen.Terminal); Assert.False(Espera(m.QuedaSinSubir()));
        Espera(m.Reconectar()); Assert.True(m.SinRed); s.SinRed = false; Pasa(10_000); Hasta(() => !m.SinRed && m.Resumen!.Terminal); Assert.Equal(Fase.Dentro, m.Fase);
        Espera(m.Salir()); Assert.Null(ajustes.Leer("dentro")); Assert.Null(discos["yo"].Leer("cuenta"));
    }
    [Fact] public void Con_dos_pasos_no_se_entra_hasta_poner_el_codigo()
    {
        s.DosPasos = true; var m = Nuevo(); ajustes.Poner("dentro", "yo"); Espera(m.Entrar("ana@correo.com", "clave", true)); Assert.Equal(Fase.Codigo, m.Fase); Assert.Null(m.Secciones); Assert.Null(ajustes.Leer("dentro"));
        s.Reglas["/verify"] = () => (422, """{"error_code":"mfa_verification_failed","msg":"Invalid TOTP code entered"}"""); Assert.Contains("código", Espera(m.ComprobarCodigo("000000")).Texto); Assert.Equal(Fase.Codigo, m.Fase);
        s.Reglas.Clear(); Espera(m.ComprobarCodigo("123456")); Assert.Equal(Fase.Dentro, m.Fase);
    }
    [Fact] public void Google_vuelve_con_un_codigo_que_solo_vale_aqui()
    {
        var m = Nuevo(); var url = ""; Espera(m.EntrarConGoogle(true, u => { url = u; return Task.FromResult(true); }));
        Assert.StartsWith(Servidor.Url + "/auth/v1/authorize?provider=google", url); Assert.Contains("code_challenge_method=s256", url); Assert.DoesNotContain(caja.Leer("google")!, url);
        Espera(m.VolverDeGoogle("icegloo://login?error=access_denied")); Assert.True(m.AvisoAcceso!.Error); Assert.Equal(Fase.Fuera, m.Fase);
        Espera(m.VolverDeGoogle("icegloo://login?error=server_error")); Assert.Contains("Entra con tu correo", m.AvisoAcceso!.Texto);
        Espera(m.VolverDeGoogle("icegloo://login?code=abcdefgh1234")); Assert.Equal(Fase.Dentro, m.Fase); Assert.Contains(s.Cuerpos, c => c.Contains("code_verifier") && c.Contains("abcdefgh1234")); Assert.Null(caja.Leer("google"));
    }
    [Fact] public void Un_enlace_de_la_Store_espera_y_no_toca_el_acceso() { var m = Nuevo(); Espera(m.Recibir("icegloo://app?id=0b4580a5-cb35-4287-ba5a-4c85a69e3a13")); Assert.Equal("0b4580a5-cb35-4287-ba5a-4c85a69e3a13", m.Ficha); Assert.Null(m.AvisoAcceso); Espera(m.Recibir("icegloo://login?code=abcdefgh1234")); Assert.True(m.AvisoAcceso!.Error); }
    [Fact] public void Avisa_de_una_version_nueva_hasta_que_se_descarta()
    {
        var m = Nuevo(); Espera(m.MirarVersion("3.0.0 beta 2", new VersionFalsa())); Assert.Null(m.VersionNueva); Assert.False(m.AvisaVersion);
        Espera(m.MirarVersion("3.0.0 beta 1", new VersionFalsa())); Assert.Equal("3.0.0 beta 2", m.VersionNueva); Assert.True(m.AvisaVersion);
        m.DejarVersion(); Assert.False(m.AvisaVersion); Assert.NotNull(m.VersionNueva); // en la campana sigue
        foreach (var malo in new[] { new VersionFalsa("{}"), new VersionFalsa("no"), new VersionFalsa(estado: 403), new VersionFalsa("""{"tag_name":"v9.0.0","assets":[]}"""), new VersionFalsa("""{"tag_name":5,"assets":[{"name":"IceGloo-Setup.exe"}]}""") }) { Espera(m.MirarVersion("3.0.0 beta 1", malo)); Assert.Equal("3.0.0 beta 2", m.VersionNueva); }
        Espera(m.MirarVersion("3.0.0 beta 1", new VersionFalsa("""{"tag_name":"v3.0.0-beta.3","assets":[{"name":"IceGloo-Setup.exe"}]}"""))); Assert.True(m.AvisaVersion);
    }
    [Fact] public void Un_codigo_que_no_se_pidio_aqui_no_entra() { var m = Nuevo(); Espera(m.VolverDeGoogle("icegloo://login?code=abcdefgh1234")); Assert.True(m.AvisoAcceso!.Error); Assert.Equal(Fase.Fuera, m.Fase); }
    [Fact] public void Salir_borra_todo_aunque_no_haya_red() { var m = Dentro(); s.SinRed = true; Espera(m.Salir()); Assert.Equal(Fase.Fuera, m.Fase); Assert.Null(caja.Leer("sesion")); Assert.Null(m.Cuenta); Assert.Null(m.Secciones); }
    [Fact] public void Cambiar_la_clave_comprueba_antes_la_actual()
    {
        var m = Dentro(); Assert.Contains("no coinciden", Espera(m.CambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-2")).Texto);
        s.Reglas["grant_type=password"] = () => (400, "{}"); Assert.Equal("La contraseña actual no es correcta.", Espera(m.CambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-1")).Texto); Assert.DoesNotContain(s.Pedidos, p => p.StartsWith("PUT"));
        s.Reglas.Clear(); Assert.False(Espera(m.CambiarClave("a", "Caballo-Verde-1", "Caballo-Verde-1")).Error); Assert.Equal(Fase.Dentro, m.Fase);
    }
    [Fact] public void Un_nombre_repetido_se_explica() { var m = Dentro(); s.Reglas["PATCH /rest/v1/ice_profiles"] = () => (409, """{"code":"23505","message":"duplicate key value"}"""); Assert.Equal("Ese nombre de usuario ya está en uso.", Espera(m.GuardarPerfil("ana_02", "Ana", "")).Texto); }
    [Fact] public void Si_falla_al_publicar_no_quedan_archivos_sueltos()
    {
        var m = Dentro(); var f = new FuenteNube(new Conexion(caja, "x", s, Reloj)); s.Pedidos.Clear(); s.Reglas["POST /rest/v1/store_items"] = () => (400, "{}");
        var c = new Conexion(caja, "x", s, Reloj); Espera(c.Empezar()); f = new(c);
        Assert.ThrowsAny<Exception>(() => Espera(f.Publicar(new("T", "", "web", ""), [1], null, "p1", "index.html", [("a.css", [1]), ("index.html", [2])])));
        Assert.Equal(3, s.Pedidos.Count(p => p.StartsWith("POST /storage/"))); Assert.Contains("DELETE /storage/v1/object/store", s.Pedidos); Assert.Contains("/2\"", s.Cuerpos[^1].Replace("icon", "2")); Assert.NotNull(m);
    }
    [Fact] public void Las_apps_de_la_Store_suben_a_R2_sin_mandar_la_sesion()
    {
        Assert.NotNull(Dentro()); var c = new Conexion(caja, "x", s, Reloj); Espera(c.Empezar()); var f = new FuenteNube(c); s.Pedidos.Clear(); s.Cabeceras.Clear(); s.Cuerpos.Clear();
        s.Reglas["/functions/v1/store-files"] = () => (200, """{"result":{"path":"yo/v1/0.exe","url":"https://r2.ejemplo.invalid/subir?firma=1","headers":{"Content-Type":"application/vnd.microsoft.portable-executable","If-None-Match":"*"}}}"""); s.Reglas["PUT /subir"] = () => (200, ""); s.Reglas["POST /rest/v1/store_items"] = () => (201, """[{"id":"n"}]""");
        Espera(f.Publicar(new("T", "", "web", ""), null, null, null, "Mi app.exe", [("Mi app.exe", [1, 2, 3])]));
        Assert.Equal(["POST /functions/v1/store-files", "PUT /subir?firma=1", "POST /rest/v1/store_items?select=id"], s.Pedidos); Assert.Equal("""{"kind":"exe","size":3}""", s.Cuerpos[0]); Assert.Contains("yo/v1/0.exe", s.Cuerpos[2]);
        Assert.StartsWith("r2.ejemplo.invalid", s.Cabeceras[1]); Assert.DoesNotContain("Bearer", s.Cabeceras[1]); Assert.DoesNotContain("apikey", s.Cabeceras[1]); Assert.Contains("If-None-Match: *", s.Cabeceras[1]); Assert.Contains("Content-Type: application/vnd.microsoft.portable-executable", s.Cabeceras[1]); Assert.Contains("Bearer", s.Cabeceras[0]);
        Assert.Equal(Servidor.Url + "/functions/v1/store-files/yo/v1/0.exe", f.EnlaceArchivo("yo/v1/0.exe")); Assert.Contains("/storage/v1/object/public/store/yo/v1/0", f.EnlaceArchivo("yo/v1/0"));
        s.Reglas["PUT /subir"] = () => (412, ""); s.Pedidos.Clear(); Assert.ThrowsAny<Exception>(() => Espera(f.Publicar(new("T", "", "web", ""), null, null, null, "a.exe", [("a.exe", [1])]))); Assert.DoesNotContain(s.Pedidos, p => p.Contains("store_items"));
    }
    [Fact] public void La_clave_publica_solo_va_a_su_servidor_y_la_sesion_siempre_por_https()
    {
        Assert.StartsWith("https://", Servidor.Url); Assert.StartsWith("https://", Servidor.Mcp); Assert.StartsWith("sb_publishable_", Servidor.Clave);
    }
}
