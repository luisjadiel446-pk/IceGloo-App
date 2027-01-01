using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Una extensión pesada en su propia ventana, sin nada de IceGloo alrededor, como si fuera otro programa.</summary>
public static class VentanaExtension
{
    static readonly Dictionary<string, (Window Ventana, Visor? Vista)> abiertas = [];
    public static int Cuantas => abiertas.Count;
    public static Visor? Vista(string id) => abiertas.GetValueOrDefault(id).Vista;
    public static void CerrarTodas() { foreach (var v in abiertas.Values.ToArray()) v.Ventana.Close(); }

    public static async Task Abrir(Modelo m, string id)
    {
        if (abiertas.TryGetValue(id, out var ya)) { Ventana.Delante(ya.Ventana); return; }
        if (m.Secciones?.Extensiones is not { } x) return;
        var raiz = new Grid { Background = B(C.Fondo), RequestedTheme = C.Oscuro ? ElementTheme.Dark : ElementTheme.Light, Children = { Girando(28).AlCentro() } };
        var w = new Window { Title = "Extensión de IceGloo", Content = raiz }; var a = w.AppWindow; abiertas[id] = (w, null); var viva = true;
        a.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "iceberg.ico")); EnEscritorio.Separar(WinRT.Interop.WindowNative.GetWindowHandle(w), id);
        var zona = DisplayArea.GetFromWindowId(a.Id, DisplayAreaFallback.Primary).WorkArea; var escala = Ventana.Escala(w); int ancho = (int)Math.Min(1100 * escala, zona.Width * .9), alto = (int)Math.Min(760 * escala, zona.Height * .9);
        a.MoveAndResize(new(zona.X + (zona.Width - ancho) / 2, zona.Y + (zona.Height - alto) / 2, ancho, alto));
        w.Closed += (_, _) => { viva = false; abiertas[id].Vista?.Cerrar(); abiertas.Remove(id); Ventana.SalirSiNadaSeVe(); };
        w.Activate();
        void Decir(string titulo, string detalle) { raiz.Children.Clear(); raiz.Children.Add(Columna(12, Texto(titulo, Letra.Titulo, donde: TextAlignment.Center), Texto(detalle, color: C.Suave, donde: TextAlignment.Center), Boton("Abrir IceGloo", () => { Ventana.AlFrente(); w.Close(); }).AlCentro()).Con(c => { c.VerticalAlignment = VerticalAlignment.Center; c.MaxWidth = 460; })); }
        try
        {
            await x.Cargar(x.Lista); if (!viva) return;
            if (x.Agregadas.FirstOrDefault(y => y.Id == id && y.Section != null) is not { } e) { if (x.Lista) Decir("Ya no tienes esta extensión", "La quitaste o la han retirado. Búscala en la Store."); else Decir("No se ha podido abrir", x.Aviso?.Texto ?? "Comprueba tu conexión y vuelve a intentarlo."); return; }
            w.Title = e.Name; if (await EnEscritorio.Icono(e) is { } icono && viva) a.SetIcon(icono); if (!viva) return;
            if (x.Faltan(e).Length > 0) { Decir($"«{e.Name}» pide permisos nuevos", "Ábrela desde Extensiones para verlos y aceptarlos."); return; }
            var pagina = await x.Pagina(e, e.Section!); if (!viva) return;
            pagina.Puente!.Cerrar = w.Close; var v = new Visor(pagina); v.PideTodo += si => a.SetPresenter(si ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Overlapped);
            raiz.Children.Clear(); raiz.Children.Add(v); abiertas[id] = (w, v);
        }
        catch (Exception e) { Equipo.Apuntar(e); if (viva) Decir("No se ha podido abrir", Seccion.Explicar(e)); }
    }
}

/// <summary>Los iconos de extensiones en el escritorio y en el menú Inicio.</summary>
public static class EnEscritorio
{
    static readonly string carpeta = System.IO.Path.Combine(Equipo.Datos, "iconos");
    static string[] Sitios => [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs)];
    static Guardado Lista => new("accesos.json", false);
    static string Aparte(string id) => "IceGloo.Extension." + id;

    /// <summary>El icono de la extensión como archivo .ico, o null si no trae ninguno.</summary>
    public static async Task<string?> Icono(Agregado e)
    {
        if (e.Icon is not { } texto) return null;
        try
        {
            var ruta = System.IO.Path.Combine(carpeta, $"{Guid.Parse(e.Id):N}-{e.Revision}.ico"); if (File.Exists(ruta)) return ruta;
            using var entrada = new InMemoryRandomAccessStream(); await entrada.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(Convert.FromBase64String(texto[(texto.IndexOf(',') + 1)..]))); entrada.Seek(0);
            var d = await BitmapDecoder.CreateAsync(entrada); uint[] lados = [256, 48, 32, 16]; var dibujos = new List<byte[]>();
            foreach (var lado in lados)
            {
                var px = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new() { ScaledWidth = lado, ScaledHeight = lado, InterpolationMode = BitmapInterpolationMode.Fant }, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
                using var salida = new InMemoryRandomAccessStream(); var c = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, salida); c.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, lado, lado, 96, 96, px.DetachPixelData()); await c.FlushAsync();
                var b = new byte[salida.Size]; salida.Seek(0); await salida.ReadAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(b), (uint)b.Length, InputStreamOptions.None); dibujos.Add(b);
            }
            using var ico = new MemoryStream(); using var w = new BinaryWriter(ico); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)lados.Length); var donde = 6 + 16 * lados.Length;
            for (var i = 0; i < lados.Length; i++) { w.Write((byte)lados[i]); w.Write((byte)lados[i]); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32); w.Write(dibujos[i].Length); w.Write(donde); donde += dibujos[i].Length; }
            foreach (var b in dibujos) w.Write(b);
            Directory.CreateDirectory(carpeta); await File.WriteAllBytesAsync(ruta, ico.ToArray()); return ruta;
        }
        catch (Exception x) when (x is COMException or IOException or ArgumentException or FormatException or UnauthorizedAccessException) { return null; }
    }
    static string Limpio(string nombre) { var malos = System.IO.Path.GetInvalidFileNameChars(); var n = new string([.. nombre.Select(c => malos.Contains(c) ? ' ' : c)]).Trim(' ', '.'); return n == "" ? "Extensión" : n; }

    /// <summary>Pone los iconos. Devuelve si ha podido.</summary>
    public static async Task<bool> Crear(Agregado e, string persona)
    {
        try
        {
            var icono = await Icono(e) ?? System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "iceberg.ico"); var nombre = Limpio(e.Name);
            // No se pisa el acceso directo de otro programa que se llame igual.
            if (Anotado(e.Id)?.Nombre is { } suyo && suyo != nombre) Borrar(suyo);
            if (Anotado(e.Id)?.Nombre != nombre && Sitios.Any(s => File.Exists(System.IO.Path.Combine(s, nombre + ".lnk")))) nombre += " (IceGloo)";
            foreach (var s in Sitios) Escribir(System.IO.Path.Combine(s, nombre + ".lnk"), e, icono);
            Lista.Poner(e.Id, $"{persona}|{e.Revision}|{nombre}"); return true;
        }
        catch (Exception x) when (x is COMException or IOException or UnauthorizedAccessException) { Equipo.Apuntar(x); return false; }
    }
    static (string Persona, string Revision, string Nombre)? Anotado(string id) => Lista.Leer(id)?.Split('|', 3) is [var p, var r, var n] ? (p, r, n) : null;
    static bool Borrar(string nombre) { var habia = false; foreach (var s in Sitios) { var ruta = System.IO.Path.Combine(s, nombre + ".lnk"); try { if (File.Exists(ruta)) { habia = true; File.Delete(ruta); } } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } } return habia; }
    /// <summary>El icono sigue a su extensión: cambia con ella y se va si se quita. Los de otra persona de este PC no se tocan.</summary>
    public static async Task AlDia(Extensiones x)
    {
        var lista = Lista; foreach (var id in lista.Claves)
        {
            if (Anotado(id) is not { } a || a.Persona != x.Yo) continue;
            if (x.Agregadas.FirstOrDefault(e => e.Id == id && e.Section != null) is not { } e) { Borrar(a.Nombre); Lista.Poner(id, null); }
            else if (a.Revision != e.Revision.ToString() && Sitios.Any(s => File.Exists(System.IO.Path.Combine(s, a.Nombre + ".lnk")))) await Crear(e, x.Yo);
        }
    }
    /// <summary>Lo llama el desinstalador.</summary>
    public static void QuitarTodos() { foreach (var id in Lista.Claves) if (Anotado(id) is { } a) Borrar(a.Nombre); }

    /// <summary>Lo anclado a la barra de tareas guarda el icono que había al anclarlo: aquí pasa a ser el de ahora.</summary>
    public static void RenovarAnclado()
    {
        var anclados = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); var icono = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "iceberg.ico"); var cambio = false;
        try
        {
            if (!Directory.Exists(anclados)) return;
            foreach (var ruta in Directory.GetFiles(anclados, "*.lnk"))
            {
                var o = (object)new Enlace();
                try
                {
                    var l = (IShellLinkW)o; ((IPersistFile)o).Load(ruta, 2);
                    if (!string.Equals(Leer((t, n) => l.GetPath(t, n, 0, 0)), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) || Leer((t, n) => l.GetArguments(t, n)) != "" || string.Equals(Leer((t, n) => l.GetIconLocation(t, n, out _)), icono, StringComparison.OrdinalIgnoreCase)) continue;
                    l.SetIconLocation(icono, 0); ((IPersistFile)o).Save(ruta, true); SHChangeNotify(0x2000, 5, ruta, 0); cambio = true;
                }
                catch (Exception x) when (x is COMException or IOException or UnauthorizedAccessException) { /* Ese se queda como estaba. */ }
                finally { Marshal.FinalReleaseComObject(o); }
            }
            if (cambio) SHChangeNotify(0x08000000, 0, null, 0);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
    static string Leer(Action<nint, int> pedir) { const int largo = 1024; var t = Marshal.AllocCoTaskMem(largo * 2); try { Marshal.WriteInt16(t, 0); pedir(t, largo); return Marshal.PtrToStringUni(t) ?? ""; } finally { Marshal.FreeCoTaskMem(t); } }

    // ---- Lo que solo ofrece Windows por COM ----
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int que, uint como, string? ruta, nint nada);
    static void Escribir(string ruta, Agregado e, string icono)
    {
        var o = (object)new Enlace(); var l = (IShellLinkW)o; l.SetPath(Environment.ProcessPath!); l.SetArguments("--extension " + e.Id); l.SetWorkingDirectory(AppContext.BaseDirectory); l.SetDescription(e.Name + ", extensión de IceGloo"); l.SetIconLocation(icono, 0);
        Poner((IPropertyStore)o, Aparte(e.Id)); ((IPersistFile)o).Save(ruta, true); Marshal.FinalReleaseComObject(o);
    }
    /// <summary>La barra de tareas la trata como otro programa, con su propio botón.</summary>
    public static void Separar(nint ventana, string id)
    {
        try { var cual = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(ventana, ref cual, out var p) == 0) { Poner(p, Aparte(id)); Marshal.ReleaseComObject(p); } } catch (COMException) { /* Sin esto comparte botón con IceGloo, nada más. */ }
    }
    static void Poner(IPropertyStore p, string id)
    {
        var clave = new Clave { Grupo = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Numero = 5 }; var v = new Valor { Tipo = 31, Texto = Marshal.StringToCoTaskMemUni(id) };
        try { p.SetValue(ref clave, ref v); p.Commit(); } finally { Marshal.FreeCoTaskMem(v.Texto); }
    }
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(nint ventana, ref Guid cual, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore p);
    [StructLayout(LayoutKind.Sequential)] struct Clave { public Guid Grupo; public uint Numero; }
    [StructLayout(LayoutKind.Sequential)] struct Valor { public ushort Tipo, A, B, C; public nint Texto, Mas; }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class Enlace;
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out Clave c); void GetValue(ref Clave c, out Valor v); void SetValue(ref Clave c, ref Valor v); void Commit(); }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath(nint texto, int largo, nint datos, uint como); void GetIDList(out nint lista); void SetIDList(nint lista);
        void GetDescription(nint texto, int largo); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string texto);
        void GetWorkingDirectory(nint texto, int largo); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string ruta);
        void GetArguments(nint texto, int largo); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string texto);
        void GetHotkey(out short tecla); void SetHotkey(short tecla); void GetShowCmd(out int como); void SetShowCmd(int como);
        void GetIconLocation(nint texto, int largo, out int cual); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string ruta, int cual);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string ruta, uint nada); void Resolve(nint ventana, uint como); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string ruta);
    }
}
