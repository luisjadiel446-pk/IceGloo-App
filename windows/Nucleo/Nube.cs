namespace IceGloo;

/// <summary>Lo que se pide para la cuenta y para la pantalla de Inicio.</summary>
public class Nube(Conexion sb, IFuente fuente)
{
    record Fecha(string CreatedAt); record SoloId(string Id); record Cliente(string? ClientName); record ModeloIA(string Model); record Vista(string SeenAt); record Invitacion(string GroupId); record Puesto(int Slot);
    public Conexion Conexion => sb;
    public IFuente Fuente => fuente;
    public Usuario? Usuario => sb.Sesion?.User;
    string Yo => fuente.Yo;

    public Task<bool> NombreLibre(string nombre) => sb.Rpc<bool>("username_available", new { p_username = nombre });
    public async Task<Perfil> Perfil() => (await sb.Filas<Perfil>("ice_profiles", $"select=*&user_id=eq.{Yo}"))[0];
    public async Task<bool> EsAdmin() => (await sb.Filas<Puesto>("ice_admins", $"select=slot&user_id=eq.{Yo}")).Length > 0;
    record Dev(string UserId);
    public async Task<bool> EsDev() => (await sb.Filas<Dev>("ice_devs", $"select=user_id&user_id=eq.{Yo}")).Length > 0;
    public Task GuardarPerfil(string usuario, string nombre, string bio) => sb.Cambiar("ice_profiles", $"user_id=eq.{Yo}", new { username = usuario, display_name = nombre, bio });
    public async Task CambiarFoto(string? anterior, byte[]? jpeg)
    {
        var ruta = jpeg == null ? null : $"{Yo}/{Guid.NewGuid()}.jpg";
        if (jpeg != null) await sb.Subir("avatars", ruta!, jpeg, "image/jpeg");
        await sb.Cambiar("ice_profiles", $"user_id=eq.{Yo}", new { avatar = ruta });
        // La foto nueva ya está puesta aunque la vieja no se pueda borrar.
        if (anterior != null) try { await sb.BorrarArchivos("avatars", [anterior]); } catch (Exception e) when (e is ErrorServidor or HttpRequestException) { }
    }
    public Task<SesionActiva[]> Sesiones() => sb.Rpc<SesionActiva[]>("my_sessions", new { });
    public Task<long> Espacio() => sb.Rpc<long>("my_storage", new { });
    public async Task<string?> FactorActivo() => (await sb.LeerUsuario()).Factors?.FirstOrDefault(f => f.Activo)?.Id;
    public async Task ComprobarCodigo(string codigo, string? factor = null) => await sb.ComprobarCodigo(factor ?? await FactorActivo() ?? throw new Explicado("La verificación en dos pasos no está activa."), codigo);
    public async Task QuitarDosPasos() { if (await FactorActivo() is { } f) await sb.QuitarFactor(f); await sb.Renovar(); }

    public async Task<Resumen> Resumen()
    {
        var id = Yo; var ahora = DateTimeOffset.UtcNow;
        static string T(DateTimeOffset m) => m.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture);
        var proyectos = fuente.Proyectos();
        var cambios = sb.Filas<Fecha>("ice_file_versions", $"select=created_at&created_at=gte.{T(ahora.AddDays(-14))}&limit=1000");
        var publicaciones = sb.Filas<SoloId>("store_items", $"select=id&owner_id=eq.{id}");
        var conectadas = sb.Filas<Cliente>("mcp_tokens", $"select=client_name&expires_at=gt.{T(ahora)}");
        var agentes = sb.Filas<ModeloIA>("team_agents", "select=model");
        var terminales = sb.Filas<Vista>("terminal_sessions", "select=seen_at");
        var comandos = sb.Filas<Comando>("terminal_commands", $"select=id,author_name,command,created_at&status=eq.pendiente&decision=is.null&created_at=gte.{T(ahora.AddMinutes(-10))}");
        var invitaciones = sb.Filas<Invitacion>("ice_group_members", $"select=group_id&user_id=eq.{id}&status=eq.invited");
        var creditos = Creditos();
        await Task.WhenAll(creditos, proyectos, cambios, publicaciones, conectadas, agentes, terminales, comandos, invitaciones);
        return new(proyectos.Result, proyectos.Result.Count(p => Logica.Momento(p.CreatedAt) > ahora.AddDays(-7)), Logica.PorDia(cambios.Result.Select(c => Logica.Momento(c.CreatedAt)), 14), publicaciones.Result.Length,
            [.. conectadas.Result.Select(c => c.ClientName ?? "IA").Concat(agentes.Result.Select(a => a.Model)).Distinct()],
            terminales.Result.Any(t => Logica.Momento(t.SeenAt) > ahora.AddSeconds(-30)), comandos.Result, invitaciones.Result.Length, creditos.Result);
    }
    /// <summary>Si no se pueden leer, Inicio sale igual.</summary>
    async Task<Creditos?> Creditos() { try { return await sb.Rpc<Creditos?>("my_credits", new { }); } catch (Exception e) when (e is ErrorServidor or System.Text.Json.JsonException) { return null; } }
}
