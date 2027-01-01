using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;
using Windows.Graphics;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

public static partial class Programa
{
    static readonly string Id = "IceGloo-" + Equipo.Carpeta.Replace(' ', '-') + "-" + Environment.UserName;
    /// <summary>Así llega la orden de abrir una extensión sola, desde su icono.</summary>
    public const string Aparte = "extension:";
    [LibraryImport("user32.dll")] private static partial int AllowSetForegroundWindow(int proceso);

    [STAThread]
    public static int Main(string[] args)
    {
        var orden = args.FirstOrDefault(a => a.StartsWith("icegloo://", StringComparison.OrdinalIgnoreCase)) ?? "";
        if (args is ["--quitar-accesos"]) { EnEscritorio.QuitarTodos(); AvisoDeVersion.Quitar(); return 0; }
        if (args is ["--avisar"]) { WinRT.ComWrappersSupport.InitializeComWrappers(); AvisoDeVersion.Mirar().GetAwaiter().GetResult(); return 0; }
        if (args is ["--extension", var cual] && Guid.TryParse(cual, out var id)) orden = Aparte + id;
        using var unica = new Mutex(true, @"Local\" + Id, out var primera);
        if (!primera) { Mandar(orden); return 0; }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception x) Equipo.Apuntar(x); };
        TaskScheduler.UnobservedTaskException += (_, e) => { Equipo.Apuntar(e.Exception); e.SetObserved(); };
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(inicio =>
        {
            SynchronizationContext.SetSynchronizationContext(new Contexto(DispatcherQueue.GetForCurrentThread()));
            _ = new App(args, orden);
        });
        return App.Salida;
    }
    // Una sola ventana: la segunda copia le pasa el enlace a la primera y se cierra.
    static void Mandar(string orden)
    {
        try { AllowSetForegroundWindow(-1); using var tubo = new NamedPipeClientStream(".", Id, PipeDirection.Out, PipeOptions.CurrentUserOnly); tubo.Connect(5000); tubo.Write(Encoding.UTF8.GetBytes(orden)); }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { }
    }
    public static async Task Escuchar(Action<string> alLlegar)
    {
        while (true) try
            {
                using var tubo = new NamedPipeServerStream(Id, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await tubo.WaitForConnectionAsync();
                using var corte = new CancellationTokenSource(3000); var b = new byte[2048]; var n = await tubo.ReadAtLeastAsync(b, b.Length, false, corte.Token); // un enlace de entrada nunca es más largo
                alLlegar(Encoding.UTF8.GetString(b, 0, n));
            }
            catch (Exception e) when (e is IOException or OperationCanceledException) { await Task.Delay(200); }
    }
}

public sealed partial class App : Application, IXamlMetadataProvider
{
    readonly XamlControlsXamlMetaDataProvider tipos = new(); readonly string[] args; readonly string orden;
    public static int Salida { get; set; }
    public App(string[] args, string orden)
    {
        this.args = args; this.orden = orden;
        UnhandledException += (_, e) => { Equipo.Apuntar(e.Exception); e.Handled = true; Ventana.Avisar(); };
    }
    public IXamlType GetXamlType(Type type) => tipos.GetXamlType(type);
    public IXamlType GetXamlType(string fullName) => tipos.GetXamlType(fullName);
    public XmlnsDefinition[] GetXmlnsDefinitions() => tipos.GetXmlnsDefinitions();

    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        XamlControlsXamlMetaDataProvider.Initialize(); Resources.MergedDictionaries.Add(new XamlControlsResources());
#if MUESTRA
        _ = Capturas.Empezar(args);
#else
        var ajustes = new Guardado("ajustes.json", false); var cx = new Conexion(new Guardado("sesion.bin", true), Equipo.Agente);
        var m = new Modelo(new Nube(cx, new FuenteNube(cx)), ajustes, disco: p => new DiscoReal(p));
        string? sola = null;
        // Si hace falta entrar en la cuenta, se enseña la ventana de siempre y la extensión espera.
        void AbrirSola() { if (sola == null || m.Fase == Fase.Cargando) return; if (m.Fase != Fase.Dentro) { Ventana.AlFrente(); return; } var id = sola; sola = null; _ = VentanaExtension.Abrir(m, id); }
        void Hacer(string t) { if (t.StartsWith(Programa.Aparte) && Guid.TryParse(t[Programa.Aparte.Length..], out var id)) { sola = id.ToString(); AbrirSola(); } else { Ventana.AlFrente(); if (t != "") { _ = m.Recibir(t); Marco.VerFicha(); } } }
        var aparte = orden.StartsWith(Programa.Aparte); m.SoloExtension = aparte; Ventana.Abrir(m, ajustes, oculta: aparte);
        m.Cambio += () => Ventana.W.DispatcherQueue.Luego(() => { AbrirSola(); if (m.Fase is Fase.Fuera or Fase.Codigo) VentanaExtension.CerrarTodas(); });
        Equipo.RegistrarEnlace(soloSiFalta: true); _ = m.Empezar(); if (orden != "") Hacer(orden);
        async Task Versiones() { while (true) { await m.MirarVersion(Equipo.Nombre); if (m.VersionNueva is { } v) AvisoDeVersion.YaVista(v); await Task.Delay(TimeSpan.FromHours(6)); } }
        _ = Versiones(); AvisoDeVersion.Programar(); EnEscritorio.RenovarAnclado();
        _ = Programa.Escuchar(t => Ventana.W.DispatcherQueue.Luego(() => Hacer(t)));
#endif
    }
}

/// <summary>Por donde siguen las tareas al volver a la ventana. Un fallo aquí se apunta: si no, Windows cierra la app de golpe.</summary>
public sealed partial class Contexto(DispatcherQueue cola) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? estado) => cola.TryEnqueue(() => { SetSynchronizationContext(this); Ventana.Seguro(() => d(estado)); });
    public override void Send(SendOrPostCallback d, object? estado) => throw new NotSupportedException();
    public override SynchronizationContext CreateCopy() => new Contexto(cola);
}

/// <summary>La ventana: tamaño, barra de título y qué pantalla toca.</summary>
public static partial class Ventana
{
    [LibraryImport("user32.dll")] private static partial uint GetDpiForWindow(nint h);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetForegroundWindow(nint h);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ShowWindow(nint h, int como);
    /// <summary>Sitio que ocupan los botones de minimizar, ampliar y cerrar.</summary>
    public const double Botones = 144;
    public static Window W { get; private set; } = null!;
    public static Grid Raiz { get; private set; } = null!;
    public static Modelo M { get; private set; } = null!;
    public static bool SeVe { get; private set; } = true;
    static readonly Grid pantalla = new(); static UIElement? arrastre; static Fase? puesta; static bool cerrando;
    static nint Mango => WinRT.Interop.WindowNative.GetWindowHandle(W);

    public static double Escala(Window w) => GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(w)) / 96.0;
    /// <summary>La app está abierta solo por una extensión, o se cerró la ventana y queda alguna extensión abierta.</summary>
    static bool oculta;
    static void Irse() { if (VentanaExtension.Cuantas > 0) { oculta = true; W.AppWindow.Hide(); } else { cerrando = true; W.Close(); } }
    public static void SalirSiNadaSeVe() { if (oculta && VentanaExtension.Cuantas == 0) Application.Current.Exit(); }

    public static void Abrir(Modelo m, IRecuerdo ajustes, SizeInt32? tamano = null, bool oculta = false)
    {
        M = m; W = new Window { Title = "IceGloo", ExtendsContentIntoTitleBar = true }; var a = W.AppWindow; a.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "iceberg.ico"));
        a.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall; var escala = GetDpiForWindow(Mango) / 96.0;
        if (a.Presenter is OverlappedPresenter o) { o.PreferredMinimumWidth = (int)(760 * escala); o.PreferredMinimumHeight = (int)(560 * escala); }
        Colocar(ajustes.Leer("ventana"), escala, tamano);
        a.Changed += (_, _) => SeVe = a.IsVisible && a.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        a.Closing += async (_, e) =>
        {
            Recordar(ajustes); if (cerrando) return;
            if (M.Secciones?.Taller is not { Estado: Estado.Pendiente or Estado.Guardando or Estado.Fallo } t) { if (VentanaExtension.Cuantas > 0) { e.Cancel = true; Irse(); } return; }
            // Lo escrito en el último segundo todavía no se ha guardado.
            e.Cancel = true; var bien = false; try { bien = await t.Guardar().WaitAsync(TimeSpan.FromSeconds(8)); } catch (TimeoutException) { }
            if (bien) Irse(); else Capas.Preguntar("¿Cerrar sin guardar?", "Hay cambios en Studio que no se han podido guardar. Si cierras ahora, se pierden.", "Cerrar", Irse);
        };
        W.Activated += (_, e) => { if (e.WindowActivationState != WindowActivationState.Deactivated && M.Fase == Fase.Dentro) _ = M.Refrescar(); };
        Raiz = new Grid(); W.Content = Raiz; Tema.Poner(m.Apariencia); Montar();
        var tema = m.Apariencia; Aspecto? aspecto = null; Extensiones? mira = null;
        void AlDia()
        {
            // El aspecto de una extensión es de cada persona: fuera de la cuenta se ve el de siempre.
            var x = m.Secciones?.Extensiones; if (!ReferenceEquals(x, mira)) { if (mira != null) mira.Cambio -= Pronto; mira = x; if (x != null) x.Cambio += Pronto; }
            if (x is { Lista: true }) _ = EnEscritorio.AlDia(x);
            var suyo = m.Fase == Fase.Dentro ? x?.Aspecto : null; if (m.Apariencia == tema && ReferenceEquals(suyo, aspecto)) { Decidir(); return; }
            tema = m.Apariencia; aspecto = suyo; Tema.Poner(tema, aspecto); Montar();
        }
        void Pronto() => W.DispatcherQueue.Luego(AlDia);
        m.Cambio += Pronto;
        CambiaElSistema += () => W.DispatcherQueue.Luego(() => { if (m.Apariencia == Apariencia.Sistema && SistemaOscuro != C.Oscuro) { Tema.Poner(m.Apariencia, aspecto); Montar(); } });
        Ventana.oculta = oculta; if (!oculta) W.Activate();
    }
    static void Colocar(string? guardada, double escala, SizeInt32? tamano)
    {
        var a = W.AppWindow; var zona = DisplayArea.GetFromWindowId(a.Id, DisplayAreaFallback.Primary).WorkArea; var n = guardada?.Split(',').Select(x => int.TryParse(x, out var v) ? v : 0).ToArray();
        if (tamano is { } t) { a.Resize(t); return; }
        if (n is [_, _, > 300, > 300, _])
        {
            var r = new RectInt32(n[0], n[1], n[2], n[3]); var suya = DisplayArea.GetFromRect(r, DisplayAreaFallback.Nearest).WorkArea;
            // Si la pantalla donde estaba ya no existe, se trae a una que sí.
            r.Width = Math.Min(r.Width, suya.Width); r.Height = Math.Min(r.Height, suya.Height); r.X = Math.Clamp(r.X, suya.X - 8, suya.X + suya.Width - r.Width + 8); r.Y = Math.Clamp(r.Y, suya.Y, suya.Y + suya.Height - r.Height + 8);
            a.MoveAndResize(r); if (n[4] == 1) (a.Presenter as OverlappedPresenter)?.Maximize(); return;
        }
        int w = (int)Math.Min(1280 * escala, zona.Width * .94), h = (int)Math.Min(820 * escala, zona.Height * .94); a.MoveAndResize(new(zona.X + (zona.Width - w) / 2, zona.Y + (zona.Height - h) / 2, w, h));
    }
    static void Recordar(IRecuerdo ajustes)
    {
        if (W.AppWindow.Presenter is not OverlappedPresenter o || o.State == OverlappedPresenterState.Minimized) return;
        var a = W.AppWindow; var antes = ajustes.Leer("ventana")?.Split(',');
        ajustes.Poner("ventana", o.State == OverlappedPresenterState.Maximized && antes is { Length: 5 } ? string.Join(',', antes[..4]) + ",1" : $"{a.Position.X},{a.Position.Y},{a.Size.Width},{a.Size.Height},{(o.State == OverlappedPresenterState.Maximized ? 1 : 0)}");
    }
    /// <summary>Dibuja todo de nuevo, por ejemplo al cambiar de tema.</summary>
    static void Montar()
    {
        Capas.CerrarTodas(); Raiz.Children.Clear(); Raiz.RequestedTheme = C.Oscuro ? ElementTheme.Dark : ElementTheme.Light; Raiz.Background = B(C.Fondo);
        var b = W.AppWindow.TitleBar; b.ButtonBackgroundColor = b.ButtonInactiveBackgroundColor = Nada; b.ButtonForegroundColor = C.Texto; b.ButtonInactiveForegroundColor = C.Suave; b.ButtonHoverBackgroundColor = b.ButtonPressedBackgroundColor = C.PanelAlto; b.ButtonHoverForegroundColor = b.ButtonPressedForegroundColor = C.Texto;
        pantalla.Children.Clear(); Raiz.Children.Add(pantalla); Raiz.Children.Add(Capas.Crear()); puesta = null; Decidir();
    }
    static void Decidir()
    {
        if (M.Fase == puesta) return;
        puesta = M.Fase; if (puesta is Fase.Fuera or Fase.Codigo) Marco.DesdeElPrincipio(); Capas.CerrarTodas(); pantalla.Children.Clear();
        pantalla.Children.Add(M.Fase switch { Fase.Dentro => new Marco(M), Fase.Fuera => Acceso.Entrada(M), Fase.Codigo => Acceso.PideCodigo(M), Fase.SinRed => Acceso.SinRed(M), _ => Acceso.Cargando() });
    }
    /// <summary>La parte de la que se tira para mover la ventana. null vuelve a la de la pantalla.</summary>
    public static void Arrastre(UIElement? e, bool dePantalla = false) { if (dePantalla) arrastre = e; W.SetTitleBar(e ?? arrastre); }
    public static void Completa(bool si) => W.AppWindow.SetPresenter(si ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Overlapped);
    public static void AlFrente()
    {
        if (oculta) { oculta = false; W.AppWindow.Show(); }
        if (M.SoloExtension) { M.SoloExtension = false; if (M.Fase == Fase.Dentro) _ = M.Cargar(); }
        Delante(W);
    }
    public static void Delante(Window w) { var h = WinRT.Interop.WindowNative.GetWindowHandle(w); if (w.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized }) ShowWindow(h, 9); w.Activate(); SetForegroundWindow(h); }
    /// <summary>Lo deja para el siguiente momento libre de la ventana. Siempre por aquí: Windows cierra la app si falla algo puesto directamente en su cola.</summary>
    public static bool Luego(this DispatcherQueue cola, Action hacer) => cola.TryEnqueue(() => Seguro(hacer));
    public static void Seguro(Action hacer) { try { hacer(); } catch (Exception e) when (e is not OutOfMemoryException) { Equipo.Apuntar(e); Avisar(); } }
    /// <summary>Algo ha fallado donde no debía: se apunta y la app sigue.</summary>
    public static void Avisar() { if (M?.Secciones is { } s) s.Taller.Fallo("Algo no ha ido bien. Si se repite, cierra la app y vuelve a abrirla."); }
}
