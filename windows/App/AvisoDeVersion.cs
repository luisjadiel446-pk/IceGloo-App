using System.Security;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace IceGloo;

/// <summary>Con la app cerrada, al entrar en Windows se mira un momento si hay versión nueva. Cada una se avisa una sola vez. Se puede apagar en «Aplicaciones de arranque».</summary>
static class AvisoDeVersion
{
    const string Arranque = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Id = Equipo.Carpeta.Replace(' ', '.');
    static readonly string Nombre = "Avisos de " + Equipo.Carpeta;
    static string Registro => @"Software\Classes\AppUserModelId\" + Id;

    public static void Programar()
    {
        try { using var k = Registry.CurrentUser.CreateSubKey(Arranque); k.SetValue(Nombre, $"\"{Environment.ProcessPath}\" --avisar"); } catch (Exception e) when (e is UnauthorizedAccessException or IOException or SecurityException) { }
    }
    /// <summary>Lo llama el desinstalador.</summary>
    public static void Quitar()
    {
        try { using (var k = Registry.CurrentUser.OpenSubKey(Arranque, true)) k?.DeleteValue(Nombre, false); Registry.CurrentUser.DeleteSubKeyTree(Registro, false); } catch (Exception e) when (e is UnauthorizedAccessException or IOException or SecurityException) { }
    }
    static Guardado Vistas => new("avisos.json", false);
    /// <summary>Lo que ya se ha visto dentro de la app no se repite fuera.</summary>
    public static void YaVista(string version) => Vistas.Poner("version", version);

    public static async Task Mirar()
    {
        // Recién encendido, el equipo puede tardar en tener conexión.
        string? v = null; for (var i = 0; i < 8 && v == null; i++) { if (i > 0) await Task.Delay(TimeSpan.FromSeconds(20)); v = await Actualizacion.Leer(); }
        if (v == null || !Actualizacion.EsNueva(v, Equipo.Nombre) || Vistas.Leer("version") == v) return;
        if (Ensenar(v)) YaVista(v);
    }
#if MUESTRA
    /// <summary>Cuántos avisos nuestros hay en el centro de notificaciones.</summary>
    public static int Puestos => ToastNotificationManager.History.GetHistory(Id).Count;
#endif
    public static bool Ensenar(string version)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Registro)) { k.SetValue("DisplayName", "IceGloo"); k.SetValue("IconUri", Path.Combine(AppContext.BaseDirectory, "Assets", "iceberg.ico")); }
            var x = new XmlDocument(); x.LoadXml($"""
                <toast activationType="protocol" launch="{Actualizacion.Pagina}"><visual><binding template="ToastGeneric"><text>Nueva versión: IceGloo {SecurityElement.Escape(version)}</text><text>Se instala encima de esta. Tu cuenta y tus proyectos siguen igual.</text></binding></visual>
                <actions><action content="Descargar" activationType="protocol" arguments="{Actualizacion.Descarga}"/><action content="Ahora no" activationType="system" arguments="dismiss"/></actions></toast>
                """);
            ToastNotificationManager.CreateToastNotifier(Id).Show(new ToastNotification(x) { Tag = "version" }); return true;
        }
        catch (Exception e) { Equipo.Apuntar(e); return false; }
    }
}

/// <summary>La copia local de una persona, cifrada: solo la puede leer esta cuenta de Windows.</summary>
sealed class DiscoReal(string persona) : IDisco
{
    readonly string carpeta = Path.Combine(Equipo.Datos, "local", Nombre(persona));
    static string Nombre(string x) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(x)));
    public string? Leer(string nombre)
    {
        var ruta = Path.Combine(carpeta, Nombre(nombre)); if (!File.Exists(ruta)) return null;
        try { return System.Text.Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(ruta), null, System.Security.Cryptography.DataProtectionScope.CurrentUser)); } catch (System.Security.Cryptography.CryptographicException) { return null; }
    }
    public void Poner(string nombre, string? valor)
    {
        var ruta = Path.Combine(carpeta, Nombre(nombre));
        try
        {
            if (valor == null) { if (File.Exists(ruta)) File.Delete(ruta); return; }
            Directory.CreateDirectory(carpeta); File.WriteAllBytes(ruta + ".nuevo", System.Security.Cryptography.ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(valor), null, System.Security.Cryptography.DataProtectionScope.CurrentUser)); File.Move(ruta + ".nuevo", ruta, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Explicado("No se ha podido guardar en este equipo. Comprueba que quede espacio."); }
    }
    public void Vaciar() { try { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Equipo.Apuntar(e); } }
}
