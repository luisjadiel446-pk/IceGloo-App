using System.Text.Json;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.System;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Ejecuta una página dentro de un marco aislado. No tiene acceso a la sesión, a los archivos ni al código de la app.</summary>
public sealed partial class Visor : Grid
{
    const string Sitio = "visor.icegloo.invalid"; // no existe en internet: lo sirve la propia app
    static Task<CoreWebView2Environment>? entorno;
    static string CarpetaPaginas => System.IO.Path.Combine(Equipo.Datos, "paginas");
    public static readonly Bibliotecas Bibliotecas = new(System.IO.Path.Combine(Equipo.Datos, "bibliotecas"));
    readonly WebView2 web = new(); EnVisor pagina; bool cerrado;
    /// <summary>La página ha pedido, o ha dejado, la pantalla completa.</summary>
    public event Action<bool>? PideTodo;

    public Visor(EnVisor pagina) { this.pagina = pagina; Children.Add(web); web.DefaultBackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255); web.Nombrar("Página " + pagina.Titulo); Loaded += Empezar; }
    static readonly string Fotos = Servidor.Url + "/storage/v1/object/public/avatars/";
    // Las preguntas salen de una en una: Windows no deja abrir dos a la vez en la misma ventana.
    static readonly SemaphoreSlim turno = new(1, 1); ContentDialog? pregunta;
    async Task<bool> Preguntar(Consulta c)
    {
        await turno.WaitAsync();
        try
        {
            if (cerrado || XamlRoot == null) return false;
            pregunta = new ContentDialog { XamlRoot = XamlRoot, Title = Texto(c.Titulo, Letra.Seccion), Content = Texto(c.Detalle, color: C.Suave), PrimaryButtonText = c.Boton, CloseButtonText = "Cancelar", Background = B(C.Panel), RequestedTheme = C.Oscuro ? ElementTheme.Dark : ElementTheme.Light };
            return await pregunta.ShowAsync() == ContentDialogResult.Primary;
        }
        catch (System.Runtime.InteropServices.COMException x) { Equipo.Apuntar(x); return false; }
        finally { pregunta = null; turno.Release(); }
    }
    async void Empezar(object s, RoutedEventArgs e)
    {
        Loaded -= Empezar;
        try { await Preparar(web); if (cerrado) return; Escuchar(); Ir(); }
        catch (Exception x) when (!cerrado) { Equipo.Apuntar(x); Decir("Falta Microsoft Edge WebView2, que es lo que abre las páginas. Instálalo desde la web de Microsoft y vuelve a intentarlo."); }
        catch (Exception) { }
    }
    /// <summary>Solo las extensiones pueden hablar con la app.</summary>
    void Ir() { if (pagina.Puente is { } p) p.Preguntar = Preguntar; web.CoreWebView2.Settings.IsWebMessageEnabled = pagina.Puente != null; web.CoreWebView2.Navigate($"https://{Sitio}/visor.html"); }
    static async Task Preparar(WebView2 web)
    {
        entorno ??= CoreWebView2Environment.CreateWithOptionsAsync(null, CarpetaPaginas, new()).AsTask();
        try { await web.EnsureCoreWebView2Async(await entorno); } catch { entorno = null; throw; }
        var c = web.CoreWebView2; c.SetVirtualHostNameToFolderMapping(Sitio, System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "visor"), CoreWebView2HostResourceAccessKind.DenyCors);
        var a = c.Settings; a.AreDevToolsEnabled = a.AreDefaultContextMenusEnabled = a.AreHostObjectsAllowed = a.IsStatusBarEnabled = a.IsPasswordAutosaveEnabled = a.IsGeneralAutofillEnabled = a.IsBuiltInErrorPageEnabled = false;
        a.IsWebMessageEnabled = a.AreBrowserAcceleratorKeysEnabled = false;
    }
    void Escuchar()
    {
        var c = web.CoreWebView2; var abierta = false;
        static bool Web(string u) => u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        static bool Propia(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Host == Sitio;
        c.NavigationStarting += (_, e) => { abierta = false; if (Propia(e.Uri)) return; e.Cancel = true; if (e.IsUserInitiated) Equipo.Abrir(e.Uri); };
        c.FrameNavigationStarting += (_, e) => { if (!Web(e.Uri) && e.Uri is not ("about:blank" or "about:srcdoc") && !e.Uri.StartsWith("blob:") && !e.Uri.StartsWith("data:")) e.Cancel = true; };
        // La lista de sitios aceptados la aplica la propia página; aquí, que tampoco se vaya entera a otro.
        c.FrameNavigationStarting += (_, e) => { if (pagina.Puente is { } p && !p.Sitios.Contains("*") && Web(e.Uri) && !Propia(e.Uri) && !(Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && u.Scheme == "https" && Extensible.SitioPermitido(u.Host, p.Sitios))) e.Cancel = true; };
        // Un enlace hacia fuera se abre en el navegador, y solo si se ha pulsado.
        c.NewWindowRequested += (_, e) => { e.Handled = true; if (e.IsUserInitiated) Equipo.Abrir(e.Uri); };
        // Las bibliotecas pasan por la app, que guarda copia para cuando no haya conexión.
        foreach (var s in Bibliotecas.Sitios)
            try { c.AddWebResourceRequestedFilter($"https://{s}/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All); } catch (Exception) { /* Con un WebView2 antiguo, la página lo pide ella misma. */ break; }
        c.WebResourceRequested += async (_, e) =>
        {
            if (!Bibliotecas.EsBiblioteca(e.Request.Method, e.Request.Uri)) return;
            using var espera = e.GetDeferral();
            try
            {
                if (await Bibliotecas.Pedir(e.Request.Uri, [.. e.Request.Headers]) is not { } r || cerrado) return;
                var datos = new Windows.Storage.Streams.InMemoryRandomAccessStream(); await datos.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(r.Datos)); datos.Seek(0);
                e.Response = c.Environment.CreateWebResourceResponse(datos, r.Codigo, r.Motivo, string.Join("\r\n", r.Cabeceras.Select(h => $"{h.Key}: {h.Value}")));
            }
            catch (Exception x) when (x is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException) { }
        };
        c.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.Handled = true; };
        c.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
        c.ContainsFullScreenElementChanged += (_, _) => PideTodo?.Invoke(c.ContainsFullScreenElement);
        c.ProcessFailed += (_, e) => { if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Decir("La página se quedó sin memoria o dejó de responder, y se cerró."); };
        c.NavigationCompleted += async (_, e) => { if (abierta || !e.IsSuccess || cerrado) return; abierta = true; await c.ExecuteScriptAsync("abrir(" + JsonSerializer.Serialize(new { id = pagina.Id, entry = pagina.Principal, files = pagina.Archivos, extension = pagina.Puente == null ? null : new { oscuro = C.Oscuro, colores = C.ParaWeb(), internet = pagina.Puente.Sitios, fotos = Fotos } }) + ")"); };
        // Lo recibe solo el documento de la app, que está fuera del marco donde corre la extensión.
        c.WebMessageReceived += async (_, e) =>
        {
            if (pagina.Puente is not { } puente || !Propia(e.Source)) return;
            try { if (await puente.Responder(e.TryGetWebMessageAsString()) is { } r && !cerrado) await c.ExecuteScriptAsync($"responder({r})"); }
            catch (Exception x) when (x is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException) { }
        };
    }
    void Decir(string texto) { Cerrar(); Children.Clear(); Children.Add(new Border { Background = B(C.Campo), Padding = new(32), Child = Texto(texto, color: C.Suave, donde: TextAlignment.Center) }); }
    /// <summary>Vuelve a empezar con otros archivos.</summary>
    public void Cambiar(EnVisor otra) { pagina = otra; if (!cerrado && web.CoreWebView2 != null) Ir(); }
    public void Cerrar() { if (cerrado) return; cerrado = true; pregunta?.Hide(); try { web.Close(); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { } }
#if MUESTRA
    public Task<string> Probar(string js) => web.CoreWebView2.ExecuteScriptAsync(js).AsTask();
#endif

    /// <summary>Borra las partidas y ajustes que guardan las páginas.</summary>
    public static async Task<Aviso> BorrarDatos()
    {
        var w = new WebView2 { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false, IsTabStop = false }; Ventana.Raiz.Children.Add(w);
        try { await Preparar(w); await w.CoreWebView2.Profile.ClearBrowsingDataAsync(); return new("Datos de las páginas borrados."); }
        catch (Exception e) { Equipo.Apuntar(e); return new("No se pudieron borrar. Vuelve a intentarlo.", true); }
        finally { w.Close(); Ventana.Raiz.Children.Remove(w); }
    }

    /// <summary>La página sobre toda la ventana, con una barra para volver.</summary>
    public static Visor Abrir(EnVisor p)
    {
        var v = new Visor(p); Border flota = null!; Action cerrar = () => { }; var completa = false;
        var barra = new Grid { Height = 48, Background = B(C.Panel) }; var titulo = Texto(p.Titulo == "" ? "Vista de la página" : p.Titulo, Letra.Fuerte, lineas: 1).Margen(4);
        var arrastre = new Border { Background = B(Nada), Child = titulo }.Estira(); var salir = BotonIcono(Iconos.Cerrar, "Salir de pantalla completa", () => Todo(false), tamano: 40, color: Windows.UI.Color.FromArgb(255, 255, 255, 255));
        barra.Children.Add(Fila(4, BotonIcono(Iconos.Atras, "Cerrar la página", () => cerrar()).Margen(8), arrastre, BotonIcono(Iconos.Subir, "Pantalla completa (F11)", () => Todo(true))).Margen(der: Ventana.Botones));
        flota = new Border { Child = salir, Background = B(Windows.UI.Color.FromArgb(150, 0, 0, 0)), CornerRadius = new(20), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(10), Visibility = Visibility.Collapsed };
        SetRow(v, 1); SetRowSpan(flota, 2);
        var capa = new Grid { Background = B(C.Fondo), RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { barra, v, flota } };
        void Todo(bool si)
        {
            if (completa == si) return; completa = si; Ventana.Completa(si); barra.Visibility = si ? Visibility.Collapsed : Visibility.Visible; flota.Visibility = si ? Visibility.Visible : Visibility.Collapsed;
        }
        v.PideTodo += Todo; capa.KeyDown += (_, e) => { if (e.Key == VirtualKey.F11) { e.Handled = true; Todo(!completa); } else if (e.Key == VirtualKey.Escape && completa) { e.Handled = true; Todo(false); } };
        capa.Loaded += (_, _) => { Ventana.Arrastre(arrastre); if (p.Completa) Todo(true); };
        if (p.Puente is { } puente) puente.Cerrar = () => cerrar();
        cerrar = Capas.Encima(capa, () => { Todo(false); v.Cerrar(); Ventana.Arrastre(null); });
        return v;
    }
}
