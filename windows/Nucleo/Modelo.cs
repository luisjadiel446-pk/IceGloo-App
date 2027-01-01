namespace IceGloo;

public enum Fase { Cargando, Fuera, Codigo, Dentro, SinRed }
public enum Apariencia { Oscuro, Claro, Sistema }
public record Cuenta(Perfil Perfil, string? Foto, string Correo, string? CorreoPendiente = null, bool TieneClave = true, bool Google = false, bool Admin = false, bool Dev = false, bool? DosPasos = null, SesionActiva[]? Sesiones = null, long? Espacio = null)
{
    public string Nombre => Perfil.Nombre;
    /// <summary>Quién puede crear extensiones.</summary>
    public bool Crea => Admin || Dev;
}

/// <summary>La cuenta y en qué punto está la app. Las acciones devuelven el aviso que se enseña.</summary>
public class Modelo : Observable
{
    const string MalUsuario = "El nombre de usuario lleva de 3 a 20 letras minúsculas, números, punto o guion bajo.";
    readonly Nube nube; readonly IRecuerdo ajustes; readonly TimeProvider? reloj; readonly Func<string, IDisco> disco; FuenteLocal? local;
    Conexion Sb => nube.Conexion;
    Fase fase; Cuenta? cuenta; Resumen? resumen; bool cargando; string? fallo; Aviso? avisoAcceso; Secciones? secciones; Apariencia apariencia;
    string? persona; int turno; CancellationTokenSource? vida;

    public Fase Fase { get => fase; private set => Pon(ref fase, value); }
    public Cuenta? Cuenta { get => cuenta; private set => Pon(ref cuenta, value); }
    public Resumen? Resumen { get => resumen; private set => Pon(ref resumen, value); }
    public bool Cargando { get => cargando; private set => Pon(ref cargando, value); }
    /// <summary>Fallo al cargar Inicio o la cuenta.</summary>
    public string? Fallo { get => fallo; private set => Pon(ref fallo, value); }
    public Aviso? AvisoAcceso { get => avisoAcceso; private set => Pon(ref avisoAcceso, value); }
    /// <summary>Las secciones de esta sesión. Al salir se tiran y no queda nada de la cuenta.</summary>
    public Secciones? Secciones { get => secciones; private set { secciones = value; Avisar(); } }
    public Apariencia Apariencia { get => apariencia; set { if (Pon(ref apariencia, value)) ajustes.Poner("tema", value.ToString()); } }
    public bool Recordar { get => Sb.Recordar; private set { Sb.Recordar = value; ajustes.Poner("recordar", value ? "si" : "no"); } }

    public Modelo(Nube nube, IRecuerdo ajustes, TimeProvider? reloj = null, Func<string, IDisco>? disco = null)
    {
        this.nube = nube; this.ajustes = ajustes; this.reloj = reloj; this.disco = disco ?? (_ => new DiscoEnMemoria());
        if (Enum.TryParse<Apariencia>(ajustes.Leer("tema"), out var tema)) apariencia = tema;
        Sb.Recordar = ajustes.Leer("recordar") != "no";
        Sb.Cambio += Mirar;
    }
    public Task Empezar() => Sb.Empezar();

    void Mirar()
    {
        switch (Sb.Estado)
        {
            case EstadoSesion.Cargando: Fase = Fase.Cargando; break;
            case EstadoSesion.Fuera: ajustes.Poner("dentro", null); Vaciar(); Fase = Fase.Fuera; break;
            case EstadoSesion.SinRed: if (Fase != Fase.Dentro) { if (nube.Usuario?.Id is { } id && id == ajustes.Leer("dentro")) Entrar(id); else Fase = Fase.SinRed; } break;
            case EstadoSesion.Dentro: EntrarSiPuede(); break;
        }
    }
    /// <summary>Una extensión abierta desde su icono solo necesita la sesión. Lo demás espera a que se vea la ventana.</summary>
    public bool SoloExtension { get; set; }
    void EntrarSiPuede()
    {
        var id = nube.Usuario!.Id;
        if (id != persona) { Vaciar(); persona = id; }
        if (Sb.FaltaCodigo) { ajustes.Poner("dentro", null); /* Hasta que no se ponga el código, tampoco se entra sin conexión. */ Fase = Fase.Codigo; return; }
        Entrar(id);
    }
    /// <summary>Con la sesión al día. O caducada y sin conexión para renovarla, si esta persona ya había entrado del todo en este equipo.</summary>
    void Entrar(string id)
    {
        if (id != persona) { Vaciar(); persona = id; }
        if (Secciones == null)
        {
            vida = new(); var suya = local = new(nube.Fuente, disco(id), id); var s = new Secciones(suya, vida.Token, new DePersona(ajustes, id), reloj); Secciones = s;
            suya.Cambio += Avisar; suya.AlRescatar = n => s.Taller.Fallo($"Ya no puedes escribir en «{n}». Lo que hiciste sin conexión está en «{n} (copia)».");
            _ = Vigilar(suya, vida.Token);
        }
        ajustes.Poner("dentro", id);
        AvisoAcceso = null;
        var primera = Fase != Fase.Dentro || Cuenta == null;
        Fase = Fase.Dentro;
        if (primera) { if (!SoloExtension) _ = Cargar(); _ = Secciones!.Extensiones.Cargar(true); }
    }
    async Task Vigilar(FuenteLocal l, CancellationToken corte)
    {
        if (l.PorSubir) await Reconectar();
        try { while (true) { await Task.Delay(TimeSpan.FromSeconds(10), reloj ?? TimeProvider.System, corte); if (l.SinRed) await Reconectar(); } } catch (OperationCanceledException) { }
    }
    public bool SinRed => local?.SinRed == true;
    bool reconectando; public bool Reconectando { get => reconectando; private set => Pon(ref reconectando, value); }
    /// <summary>Si ha vuelto la conexión, sube lo que esperaba y pone todo al día.</summary>
    public async Task Reconectar()
    {
        if (Reconectando || local is not { } l || Secciones is not { } s) return;
        Reconectando = true;
        try
        {
            var antes = l.SinRed; if (!await l.Reconectar() || !antes || Secciones != s) return;
            _ = Cargar(); _ = s.Extensiones.Cargar(true); if (s.Tienda.Lista) _ = s.Tienda.Cargar(true); await s.Taller.Volver();
        }
        catch (Exception) { /* Se volverá a probar en unos segundos. */ }
        finally { Reconectando = false; }
    }
    /// <summary>Hay cambios que se perderían al salir.</summary>
    public async Task<bool> QuedaSinSubir()
    {
        if (local is not { } l || Secciones is not { } s) return false;
        async Task Intentar() { await s.Taller.Guardar(); if (l.PorSubir) await l.Reconectar(); }
        await Task.WhenAny(Intentar(), Task.Delay(5000));
        return l.PorSubir || s.Taller.Estado is Estado.Pendiente or Estado.Guardando or Estado.Fallo;
    }
    sealed class DePersona(IRecuerdo todo, string persona) : IRecuerdo
    {
        public string? Leer(string nombre) => todo.Leer($"{persona}:{nombre}");
        public void Poner(string nombre, string? valor) => todo.Poner($"{persona}:{nombre}", valor);
    }
    void Vaciar() { turno++; vida?.Cancel(); vida = null; local = null; Secciones = null; persona = null; Cuenta = null; Resumen = null; Fallo = null; Cargando = false; }

    public async Task Cargar()
    {
        var mio = ++turno;
        Cargando = true; Fallo = null;
        try
        {
            if (local is not { } l) return;
            // Lo de la última vez, si no hay conexión. Lo que caduca en minutos no se enseña.
            var c = await l.ConCopia("cuenta", async () => { await LeerCuenta(); return Cuenta! with { Sesiones = null, Espacio = null }; }); if (mio == turno) Cuenta = c with { Sesiones = Cuenta?.Sesiones, Espacio = Cuenta?.Espacio };
            var r = await l.ConCopia("resumen", nube.Resumen);
            if (l.SinRed) { Proyecto[] mios = []; try { mios = await l.Proyectos(); } catch (SinRed) { } r = r with { Proyectos = mios, Comandos = [], Invitaciones = 0, Terminal = false }; }
            if (mio == turno) Resumen = r;
        }
        catch (Exception e) { if (mio == turno) Fallo = Explicar(e); }
        if (mio == turno) Cargando = false;
    }
    /// <summary>Actualiza Inicio y los avisos sin enseñar que se está cargando.</summary>
    public async Task Refrescar()
    {
        if (Fase != Fase.Dentro || Cargando || Cuenta == null || SinRed) return;
        var mio = turno;
        try { var r = await nube.Resumen(); if (mio == turno) { Resumen = r; Fallo = null; } } catch (Exception) { /* Se volverá a probar en unos segundos. */ }
    }
    async Task LeerCuenta()
    {
        var id = persona; var antes = Cuenta;
        var perfil = await nube.Perfil(); var admin = antes?.Admin ?? await nube.EsAdmin(); var dev = await nube.EsDev();
        if (nube.Usuario is not { } u || persona != id) return;
        bool Con(string p) => u.Identities?.Any(i => i.Provider == p) == true;
        Cuenta = new(perfil, nube.Fuente.Foto(perfil.Avatar), u.Email ?? "", string.IsNullOrEmpty(u.NewEmail) ? null : u.NewEmail, Con("email"), Con("google"), admin, dev, Cuenta?.DosPasos, Cuenta?.Sesiones, Cuenta?.Espacio);
    }
    /// <summary>Lo que solo hace falta en Ajustes.</summary>
    public Task CargarSeguridad()
    {
        var id = persona;
        async Task Uno<T>(Func<Task<T>> leer, Func<Cuenta, T, Cuenta> poner) { try { var v = await leer(); if (persona == id && Cuenta != null) Cuenta = poner(Cuenta, v); } catch (Exception) { /* Se queda como «Comprobando…». */ } }
        return Task.WhenAll(Uno(nube.FactorActivo, (c, v) => c with { DosPasos = v != null }), Uno(nube.Sesiones, (c, v) => c with { Sesiones = v }), Uno(nube.Espacio, (c, v) => c with { Espacio = v }));
    }

    static string Explicar(Exception e, Accion accion = Accion.Otra) => e is Explicado ? e.Message : Logica.MensajeError(e.Message, (e as ErrorServidor)?.Codigo, accion);
    static async Task<Aviso> Intenta(Func<Task<Aviso>> hacer, Accion accion = Accion.Otra) { try { return await hacer(); } catch (Exception e) { return new(Explicar(e, accion), true); } }
    static Aviso Mal(string texto) => new(texto, true);

    // ---- Acceso ----
    public async Task<Aviso> Entrar(string texto, string clave, bool recordar)
    {
        AvisoAcceso = null;
        if (Logica.CorreoDeAcceso(texto) is not { } correo) return Mal("Escribe un correo válido.");
        if (clave == "") return Mal("Escribe tu contraseña.");
        Recordar = recordar;
        return await Intenta(async () => { await Sb.Entrar(correo, clave); return new("Acceso confirmado."); }, Accion.Entrar);
    }
    public Task<Aviso> EntrarConGoogle(bool recordar, Func<string, Task<bool>> abrir)
    {
        AvisoAcceso = null; Recordar = recordar;
        return Intenta(async () => await abrir(Sb.EmpezarGoogle()) ? new("Termina de entrar en el navegador. Volverás aquí solo.") : Mal("No se pudo abrir el navegador."));
    }
    string? versionNueva;
    /// <summary>La versión publicada, si es más nueva que esta.</summary>
    public string? VersionNueva { get => versionNueva; private set => Pon(ref versionNueva, value); }
    /// <summary>En Inicio deja de salir al pulsar «Ahora no»; en la campana sigue.</summary>
    public bool AvisaVersion => VersionNueva != null && VersionNueva != ajustes.Leer("version-vista");
    public void DejarVersion() { ajustes.Poner("version-vista", VersionNueva); Avisar(); }
    public async Task MirarVersion(string actual, HttpMessageHandler? tubo = null) { if (await Actualizacion.Leer(tubo) is { } v) VersionNueva = Actualizacion.EsNueva(v, actual) ? v : null; }
    /// <summary>Ficha de la Store que pidió un enlace y aún no se ha enseñado. Espera a que se entre en la cuenta.</summary>
    public string? Ficha { get; set; }
    public Task Recibir(string enlace) { if (Logica.FichaDeEnlace(enlace) is not { } id) return VolverDeGoogle(enlace); Ficha = id; return Task.CompletedTask; }
    /// <summary>Vuelta del navegador.</summary>
    public async Task VolverDeGoogle(string? enlace)
    {
        if (Fase == Fase.Dentro) return;
        if (Logica.CodigoDeEnlace(enlace) is not { } codigo) { AvisoAcceso = Mal(enlace?.Contains("error=server_error") == true ? "El acceso con Google no funciona ahora. Entra con tu correo; si nunca pusiste contraseña, créala con «¿La olvidaste?»." : "No se completó el acceso con Google."); return; }
        AvisoAcceso = new("Comprobando tu acceso…");
        try { await Sb.TerminarGoogle(codigo); } catch (Exception e) { AvisoAcceso = Mal(e is HttpRequestException ? Explicar(e) : "Ese acceso ya no es válido. Vuelve a intentarlo."); }
    }
    public async Task<Aviso> Registrar(string correo, string usuario, string clave)
    {
        AvisoAcceso = null;
        if (!Logica.CorreoValido(correo.Trim())) return Mal("Escribe un correo válido.");
        if (!Logica.UsuarioValido(usuario)) return Mal(MalUsuario);
        if (clave.Length < Logica.ClaveMinima) return Mal($"La contraseña necesita {Logica.ClaveMinima} caracteres o más.");
        return await Intenta(async () =>
        {
            if (!await nube.NombreLibre(usuario)) return Mal("Ese nombre de usuario ya está en uso.");
            await Sb.Registrar(correo.Trim(), clave, usuario);
            return new("Si el correo puede registrarse, te llegará un enlace de verificación. Ábrelo y vuelve para entrar.");
        }, Accion.Registro);
    }
    public async Task<Aviso> Recuperar(string correo)
    {
        AvisoAcceso = null;
        if (!Logica.CorreoValido(correo.Trim())) return Mal("Escribe un correo válido.");
        return await Intenta(async () => { await Sb.Recuperar(correo.Trim()); return new("Si el correo tiene cuenta, te llegará un enlace para cambiar la contraseña."); });
    }
    public Task<Aviso> ComprobarCodigo(string codigo) => Intenta(async () => { await nube.ComprobarCodigo(codigo); return new("Código correcto."); });
    public Task Reintentar() { Fase = Fase.Cargando; return Sb.Reintentar(); }
    /// <summary>Sin conexión también hay que poder salir: se borra la sesión de este equipo.</summary>
    public async Task Salir()
    {
        vida?.Cancel(); turno++; if (local is { } l) await l.Olvidar();
        try { await Sb.Salir(); } catch (Exception) { Sb.Olvidar(); }
    }

    // ---- Ajustes ----
    public async Task<Aviso> GuardarPerfil(string usuario, string nombre, string bio)
    {
        if (!Logica.UsuarioValido(usuario)) return Mal(MalUsuario);
        return await Intenta(async () =>
        {
            try { await nube.GuardarPerfil(usuario, nombre.Trim(), bio.Trim()); }
            catch (ErrorServidor e) when (e.Message.Contains("23505") || e.Message.Contains("duplicate")) { return Mal("Ese nombre de usuario ya está en uso."); }
            catch (ErrorServidor e) when (e.Message.Contains("reservado")) { return Mal("Ese nombre de usuario está reservado."); }
            await LeerCuenta(); return new("Perfil guardado.");
        });
    }
    /// <param name="jpeg">Ya recortada, o null para quitarla.</param>
    public Task<Aviso> CambiarFoto(byte[]? jpeg) => Intenta(async () => { await nube.CambiarFoto(Cuenta?.Perfil.Avatar, jpeg); await LeerCuenta(); return new(jpeg == null ? "Foto quitada." : "Foto guardada."); });
    async Task<Aviso?> ClaveMala(string clave)
    {
        if (Cuenta?.TieneClave != true) return null;
        try { await Sb.ComprobarClave(nube.Usuario!.Email!, clave); return null; }
        catch (ErrorServidor e) { return e.Codigo == 429 || e.Codigo >= 500 ? Mal(Explicar(e)) : Mal("La contraseña actual no es correcta."); }
    }
    public async Task<Aviso> CambiarCorreo(string nuevo, string clave)
    {
        var correo = nuevo.Trim().ToLowerInvariant();
        if (!Logica.CorreoValido(correo) || correo == Cuenta?.Correo) return Mal("Escribe un correo nuevo válido.");
        return await Intenta(async () =>
        {
            if (await ClaveMala(clave) is { } malo) return malo;
            await Sb.CambiarUsuario(new { email = correo }); await LeerCuenta();
            return new("Revisa tu correo actual y el nuevo para confirmar el cambio.");
        });
    }
    public async Task<Aviso> CambiarClave(string actual, string nueva, string repetida)
    {
        if (nueva.Length < Logica.ClaveMinima) return Mal($"La contraseña nueva necesita {Logica.ClaveMinima} caracteres o más.");
        if (nueva != repetida) return Mal("Las dos contraseñas nuevas no coinciden.");
        return await Intenta(async () =>
        {
            if (await ClaveMala(actual) is { } malo) return malo;
            await Sb.CambiarUsuario(new { password = nueva }); return new("Contraseña actualizada.");
        });
    }
    public async Task<(AltaDosPasos? Alta, Aviso Aviso)> EmpezarDosPasos()
    {
        try { return (await Sb.EmpezarDosPasos(), new("Escanea el código o copia la clave en tu app de autenticación.")); } catch (Exception e) { return (null, Mal(Explicar(e))); }
    }
    public Task<Aviso> ActivarDosPasos(AltaDosPasos alta, string codigo) => Intenta(async () => { await nube.ComprobarCodigo(codigo, alta.Factor); if (Cuenta != null) Cuenta = Cuenta with { DosPasos = true }; return new("Verificación en dos pasos activada."); });
    public Task<Aviso> QuitarDosPasos(string codigo) => Intenta(async () => { await nube.ComprobarCodigo(codigo); await nube.QuitarDosPasos(); if (Cuenta != null) Cuenta = Cuenta with { DosPasos = false }; return new("Verificación en dos pasos quitada."); });
    public Task<Aviso> CerrarOtras() => Intenta(async () => { await Sb.SalirDeOtras(); var s = await nube.Sesiones(); if (Cuenta != null) Cuenta = Cuenta with { Sesiones = s }; return new("Se han cerrado las demás sesiones. Pueden tardar hasta una hora en dejar de funcionar."); });
}
