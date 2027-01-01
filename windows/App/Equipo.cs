using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Win32;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace IceGloo;

/// <summary>Lo que se le pide a Windows: archivos, portapapeles, navegador y datos guardados.</summary>
public static class Equipo
{
#if MUESTRA
    public const string Carpeta = "IceGloo Muestra";
#else
    public const string Carpeta = "IceGloo Beta";
#endif
    public static readonly string Datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Carpeta);
    /// <summary>«3.0.0 beta 8». Sale de IceGloo.csproj.</summary>
    public static readonly string Nombre = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(Equipo).Assembly)!.InformationalVersion;

    public static void Copiar(string texto)
    {
        // Otro programa puede tener ocupado el portapapeles un momento.
        for (var i = 0; i < 4; i++) try { var d = new DataPackage(); d.SetText(texto); Clipboard.SetContent(d); Clipboard.Flush(); return; } catch (COMException) { Thread.Sleep(30); }
    }
#if MUESTRA
    public static bool SinAbrir; public static string? Abierto;
#endif
    /// <summary>Abre una dirección web en el navegador. Nada que no sea http o https.</summary>
    public static bool Abrir(string? enlace)
    {
        if (!Uri.TryCreate(enlace, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")) return false;
#if MUESTRA
        if (SinAbrir) { Abierto = enlace; return true; }
#endif
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); return true; } catch (Exception) { return false; }
    }

    /// <summary>Le pasa un enlace de instalación a Cursor o a VS Code. false si no está instalado.</summary>
    public static bool AbrirEditor(string enlace)
    {
        if (!enlace.StartsWith("cursor://anysphere.cursor-deeplink/", StringComparison.Ordinal) && !enlace.StartsWith("vscode:mcp/", StringComparison.Ordinal)) return false;
        try { using var hay = Registry.ClassesRoot.OpenSubKey(enlace[..enlace.IndexOf(':')]); if (hay == null) return false; Process.Start(new ProcessStartInfo(enlace) { UseShellExecute = true })?.Dispose(); return true; } catch (Exception) { return false; }
    }

    static FileOpenPicker Selector(string[] tipos) { var p = new FileOpenPicker(Ventana.W.AppWindow.Id); foreach (var t in tipos) p.FileTypeFilter.Add(t); return p; }
    public static async Task<string?> ElegirArchivo(params string[] tipos) => (await Selector(tipos).PickSingleFileAsync())?.Path;
    public static async Task<string[]> ElegirArchivos() => [.. (await Selector(["*"]).PickMultipleFilesAsync()).Select(a => a.Path)];
    /// <summary>El archivo entero, o null si pasa del máximo o no se puede leer.</summary>
    public static async Task<byte[]?> Leer(string ruta, long maximo)
    {
        try { return new FileInfo(ruta).Length > maximo ? null : await File.ReadAllBytesAsync(ruta); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
    public static async Task<bool> Guardar(string nombre, string extension, string texto)
    {
        var p = new FileSavePicker(Ventana.W.AppWindow.Id) { SuggestedFileName = nombre, DefaultFileExtension = extension }; p.FileTypeChoices.Add(extension[1..].ToUpperInvariant(), [extension]);
        if ((await p.PickSaveFileAsync())?.Path is not { } ruta) return false;
        await File.WriteAllTextAsync(ruta, texto, new UTF8Encoding(false)); return true;
    }
    /// <summary>Elige una imagen y la deja cuadrada, a 400 × 400. (false, null) si no se eligió nada.</summary>
    public static async Task<(bool Elegida, byte[]? Datos)> ElegirImagen(bool png)
    {
        if (await ElegirArchivo(".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif") is not { } ruta) return (false, null);
        try
        {
            if (await Leer(ruta, 40_000_000) is not { } bytes) return (true, null);
            using var entrada = new InMemoryRandomAccessStream(); await entrada.WriteAsync(bytes.AsBuffer()); entrada.Seek(0);
            var d = await BitmapDecoder.CreateAsync(entrada); const uint lado = 400;
            var escala = (double)lado / Math.Min(d.PixelWidth, d.PixelHeight);
            uint w = Math.Max(lado, (uint)Math.Round(d.PixelWidth * escala)), h = Math.Max(lado, (uint)Math.Round(d.PixelHeight * escala));
            var corte = new BitmapTransform { ScaledWidth = w, ScaledHeight = h, InterpolationMode = BitmapInterpolationMode.Fant, Bounds = new() { X = (w - lado) / 2, Y = (h - lado) / 2, Width = lado, Height = lado } };
            var px = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, png ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, corte, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
            using var salida = new InMemoryRandomAccessStream(); var e = await BitmapEncoder.CreateAsync(png ? BitmapEncoder.PngEncoderId : BitmapEncoder.JpegEncoderId, salida);
            e.SetPixelData(BitmapPixelFormat.Bgra8, png ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, lado, lado, 96, 96, px.DetachPixelData()); await e.FlushAsync();
            var fin = new byte[salida.Size]; salida.Seek(0); await salida.ReadAsync(fin.AsBuffer(), (uint)fin.Length, InputStreamOptions.None);
            return (true, png && fin.Length > 500_000 ? null : fin);
        }
        catch (Exception e) when (e is COMException or IOException or ArgumentException or InvalidOperationException) { return (true, null); }
    }

    /// <summary>Cómo se presenta este PC en la lista de sesiones.</summary>
    public static string Agente
    {
        get
        {
            var modelo = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName", null) as string ?? "";
            modelo = new string([.. modelo.Where(x => char.IsAsciiLetterOrDigit(x) || x is ' ' or '-' or '_' or '.')]).Trim();
            if (modelo.Length is < 3 or > 40 || modelo.Contains("Product Name", StringComparison.OrdinalIgnoreCase) || modelo.Contains("O.E.M", StringComparison.OrdinalIgnoreCase) || modelo.Contains("Default", StringComparison.OrdinalIgnoreCase)) modelo = "PC";
            return $"IceGloo/3.0.0 (Windows {(Environment.OSVersion.Version.Build >= 22000 ? 11 : 10)}; {modelo})";
        }
    }
    /// <summary>Hace que icegloo:// vuelva a esta app. Al abrirse solo ocupa el sitio si está libre; al entrar con Google lo toma, por si la 2.0.0 también está instalada.</summary>
    public static void RegistrarEnlace(bool soloSiFalta = false)
    {
        try
        {
            if (soloSiFalta) { using var hay = Registry.CurrentUser.OpenSubKey(@"Software\Classes\icegloo\shell\open\command"); if (hay != null) return; }
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\icegloo"); k.SetValue(null, "URL:IceGloo"); k.SetValue("URL Protocol", "");
            using var c = k.CreateSubKey(@"shell\open\command"); c.SetValue(null, $"\"{Environment.ProcessPath}\" \"%1\"");
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException) { }
    }
    public static void Apuntar(Exception e)
    {
        try { Directory.CreateDirectory(Datos); var ruta = Path.Combine(Datos, "fallos.txt"); if (File.Exists(ruta) && new FileInfo(ruta).Length > 200_000) File.Delete(ruta); File.AppendAllText(ruta, $"{DateTime.Now:s} {e}\n\n"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Datos pequeños en un archivo de la carpeta de la app. Cifrado, solo lo puede leer esta cuenta de Windows.</summary>
public sealed class Guardado : IRecuerdo
{
    readonly string ruta; readonly bool cifrado; readonly Dictionary<string, string> datos = [];
    public Guardado(string nombre, bool cifrado)
    {
        ruta = Path.Combine(Equipo.Datos, nombre); this.cifrado = cifrado;
        try { if (File.Exists(ruta)) { var b = File.ReadAllBytes(ruta); if (cifrado) b = ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser); datos = JsonSerializer.Deserialize<Dictionary<string, string>>(b) ?? []; } }
        catch (Exception e) when (e is IOException or CryptographicException or JsonException or UnauthorizedAccessException) { }
    }
    public string[] Claves => [.. datos.Keys];
    public string? Leer(string nombre) => datos.GetValueOrDefault(nombre);
    public void Poner(string nombre, string? valor)
    {
        if (datos.GetValueOrDefault(nombre) == valor) return;
        if (valor == null) datos.Remove(nombre); else datos[nombre] = valor;
        try
        {
            Directory.CreateDirectory(Equipo.Datos); var b = JsonSerializer.SerializeToUtf8Bytes(datos); if (cifrado) b = ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser);
            // Primero aparte y luego se cambia: si se va la luz no queda a medias.
            File.WriteAllBytes(ruta + ".nuevo", b); File.Move(ruta + ".nuevo", ruta, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Equipo.Apuntar(e); }
    }
}
