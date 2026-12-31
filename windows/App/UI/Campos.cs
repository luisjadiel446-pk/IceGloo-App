using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using static IceGloo.Tema;
using static IceGloo.Piezas;

namespace IceGloo;

/// <summary>Un campo con su etiqueta. Con clave, no se ve lo que se escribe.</summary>
public sealed partial class Campo : StackPanel
{
    readonly TextBox? texto; readonly PasswordBox? clave;
    public event Action? Cambia;
    public string Valor { get => (texto?.Text.Replace('\r', '\n') ?? clave!.Password); set { if (texto != null) { if (texto.Text != value) texto.Text = value; } else clave!.Password = value; } }

    public Campo(string? etiqueta, string valor = "", string pista = "", bool clave = false, int lineas = 1, int maximo = 0, Action? alTerminar = null, Letra letra = Letra.Cuerpo, Action? alCambiar = null, string? nombre = null)
    {
        Spacing = 6; var (familia, tamano, _) = De(letra);
        if (etiqueta != null) Children.Add(Texto(etiqueta, Letra.Menor));
        Control c;
        if (clave) { c = this.clave = new PasswordBox { Password = valor, PlaceholderText = pista, MaxLength = maximo }; this.clave.PasswordChanged += (_, _) => Cambia?.Invoke(); }
        else
        {
            c = texto = new TextBox { Text = valor, PlaceholderText = pista, MaxLength = maximo, IsSpellCheckEnabled = lineas > 1, SelectionHighlightColor = B(C.Relleno, .45) };
            if (lineas > 1) { texto.AcceptsReturn = true; texto.TextWrapping = TextWrapping.Wrap; texto.MinHeight = lineas * 22 + 24; texto.MaxHeight = (lineas + 4) * 22 + 24; ScrollViewer.SetVerticalScrollBarVisibility(texto, ScrollBarVisibility.Auto); }
            texto.TextChanged += (_, _) => Cambia?.Invoke();
        }
        c.FontFamily = familia; c.FontSize = tamano; c.MinHeight = Math.Max(c.MinHeight, 44); c.Padding = new(13, 11, 13, 10); c.CornerRadius = new(10); c.Nombrar(nombre ?? etiqueta ?? pista);
        if (alTerminar != null && lineas == 1) c.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { e.Handled = true; alTerminar(); } };
        if (alCambiar != null) Cambia += alCambiar;
        Children.Add(c);
    }
    public void Enfocar() => ((Control?)texto ?? clave!).Focus(FocusState.Programmatic);
    /// <summary>Escribe algo donde está el cursor.</summary>
    public void Meter(string algo) { if (texto == null) return; texto.SelectedText = algo; texto.Select(texto.SelectionStart + algo.Length, 0); Enfocar(); }
}

public record Opcion(string Texto, Action AlPulsar, bool Peligro = false);

public static partial class Piezas
{
    public static FrameworkElement Interruptor(bool activo, string titulo, string detalle, Action<bool> alCambiar, bool habilitado = true)
    {
        var i = new ToggleSwitch { IsOn = activo, OnContent = null, OffContent = null, MinWidth = 0, IsEnabled = habilitado, VerticalAlignment = VerticalAlignment.Center }.Nombrar(titulo);
        AutomationProperties.SetHelpText(i, detalle); i.Toggled += (_, _) => alCambiar(i.IsOn);
        return Fila(14, Columna(2, Texto(titulo, Letra.Fuerte), Texto(detalle, Letra.Menor, C.Suave)).Estira(), i);
    }
    /// <summary>Dos o más opciones juntas; la elegida se ilumina.</summary>
    public static FrameworkElement Selector(IReadOnlyList<string> opciones, int elegida, Action<int> alElegir)
    {
        var g = new Grid { Padding = new(4) };
        for (var i = 0; i < opciones.Count; i++)
        {
            var n = i; var si = i == elegida; g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            var b = Pulsable(new Border { Child = Texto(opciones[i], Letra.Menor, si ? C.Acento : C.Suave, donde: TextAlignment.Center), Padding = new(12, 8, 12, 8), CornerRadius = new(7), Background = B(C.Relleno, si ? .16 : 0), BorderBrush = B(C.Acento, si ? .6 : 0), BorderThickness = new(1) }, opciones[i], () => { if (!si) alElegir(n); });
            b.CornerRadius = new(7); b.HorizontalAlignment = HorizontalAlignment.Stretch; if (si) AutomationProperties.SetItemStatus(b, "Elegida"); Grid.SetColumn(b, i); g.Children.Add(b);
        }
        return Caja(g, C.Campo, borde: C.Linea);
    }
    public static FrameworkElement Filtros(IReadOnlyList<string> opciones, int elegida, Action<int> alElegir)
    {
        var f = new Baldosas { Minimo = 0, Espacio = 8 };
        for (var i = 0; i < opciones.Count; i++)
        {
            var n = i; var si = i == elegida;
            var b = Pulsable(new Border { Child = Texto(opciones[i], Letra.Menor, si ? C.Acento : C.Suave, 1), Padding = new(16, 7, 16, 8), CornerRadius = new(17), Background = B(si ? Tema.Con(C.Relleno, .16) : C.Panel), BorderBrush = B(si ? Tema.Con(C.Acento, .7) : C.Linea), BorderThickness = new(1) }, opciones[i], () => alElegir(n), encoge: true);
            b.CornerRadius = new(17); if (si) AutomationProperties.SetItemStatus(b, "Elegido"); f.Children.Add(b);
        }
        return f;
    }
    /// <summary>Un campo que se elige de una lista.</summary>
    public static FrameworkElement Elegir<T>(string etiqueta, IReadOnlyList<(T Valor, string Nombre)> opciones, T? elegida, Action<T> alElegir, string vacio = "Elige…", bool conEtiqueta = true)
    {
        var c = new ComboBox { PlaceholderText = vacio, HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 44, FontFamily = De(Letra.Cuerpo).Familia, FontSize = 14.5, CornerRadius = new(10), IsEnabled = opciones.Count > 0, Padding = new(13, 9, 0, 9), MaxDropDownHeight = 420 }.Nombrar(etiqueta);
        foreach (var o in opciones) c.Items.Add(o.Nombre);
        c.SelectedIndex = opciones.ToList().FindIndex(o => Equals(o.Valor, elegida));
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) alElegir(opciones[c.SelectedIndex].Valor); };
        return conEtiqueta ? Columna(6, Texto(etiqueta, Letra.Menor), c) : c;
    }
    public static Button? MenuPuntos(string nombre, IEnumerable<Opcion?> opciones, string? icono = null, double tamano = 38)
    {
        var lista = opciones.OfType<Opcion>().ToList(); if (lista.Count == 0) return null;
        Button b = null!; b = BotonIcono(icono ?? Iconos.Puntos, nombre, () =>
        {
            var m = new MenuFlyout();
            foreach (var o in lista)
            {
                var i = new MenuFlyoutItem { Text = o.Texto, FontFamily = De(Letra.Cuerpo).Familia, FontSize = 14 };
                if (o.Peligro) { i.Foreground = B(C.Peligro); i.Resources["MenuFlyoutItemForegroundPointerOver"] = B(C.Peligro); i.Resources["MenuFlyoutItemForegroundPressed"] = B(C.Peligro); }
                i.Click += (_, _) => o.AlPulsar(); m.Items.Add(i);
            }
            m.ShowAt(b);
        }, tamano: tamano);
        return b;
    }
    /// <summary>Caja para escribir en un chat. Intro envía; Mayús+Intro baja de línea.</summary>
    public static (FrameworkElement Vista, Campo Campo) Escribir(string pista, int maximo, Seccion s, Func<string, Action, Task> enviar, Func<bool>? puede = null, Func<Campo, FrameworkElement?>? delante = null)
    {
        Campo campo = null!; void Enviar() { if (!s.Ocupado && puede?.Invoke() != false && !string.IsNullOrWhiteSpace(campo.Valor)) _ = enviar(campo.Valor, () => { campo.Valor = ""; campo.Enfocar(); }); }
        campo = new Campo(null, pista: pista, maximo: maximo, alTerminar: Enviar, nombre: pista);
        var boton = new Zona(s, () => Boton("Enviar", Enviar, icono: Iconos.Enviar, activo: !s.Ocupado && puede?.Invoke() != false));
        return (new Border { Child = Fila(8, delante?.Invoke(campo), campo.Estira(), boton), Padding = new(16, 10, 16, 14) }, campo);
    }
}

/// <summary>Coloca las piezas en columnas iguales, tantas como quepan. Con mínimo 0, una detrás de otra.</summary>
public sealed partial class Baldosas : Panel
{
    public double Minimo { get; set; } = 220; public double Espacio { get; set; } = 12; public int Maximo { get; set; } = 99;
    readonly List<Windows.Foundation.Rect> sitios = [];
    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size hueco)
    {
        sitios.Clear(); var ancho = double.IsInfinity(hueco.Width) ? 900 : hueco.Width; double y = 0;
        if (Minimo == 0)
        {
            double x = 0, alto = 0;
            foreach (var h in Children) { h.Measure(new(ancho, double.PositiveInfinity)); var d = h.DesiredSize; if (x > 0 && x + d.Width > ancho) { x = 0; y += alto + Espacio; alto = 0; } sitios.Add(new(x, y, d.Width, d.Height)); x += d.Width + Espacio; alto = Math.Max(alto, d.Height); }
            return new(ancho, y + alto);
        }
        var columnas = Math.Clamp((int)((ancho + Espacio) / (Minimo + Espacio)), 1, Math.Max(1, Math.Min(Maximo, Children.Count))); var cada = (ancho - Espacio * (columnas - 1)) / columnas;
        for (var i = 0; i < Children.Count; i += columnas)
        {
            var fila = Children.Skip(i).Take(columnas).ToList(); double alto = 0;
            foreach (var h in fila) { h.Measure(new(cada, double.PositiveInfinity)); alto = Math.Max(alto, h.DesiredSize.Height); }
            for (var j = 0; j < fila.Count; j++) sitios.Add(new(j * (cada + Espacio), y, cada, alto));
            y += alto + Espacio;
        }
        return new(ancho, Math.Max(0, y - Espacio));
    }
    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size final) { for (var i = 0; i < Children.Count && i < sitios.Count; i++) Children[i].Arrange(sitios[i]); return final; }
}
public static partial class Piezas
{
    public static Baldosas EnBaldosas(double minimo, IEnumerable<UIElement> hijos, int maximo = 99) { var b = new Baldosas { Minimo = minimo, Maximo = maximo }; foreach (var h in hijos) b.Children.Add(h); return b; }
}

public static partial class Piezas
{
    /// <summary>Espera a que haya datos y entonces dibuja una sola vez: así un formulario no se borra mientras se escribe.</summary>
    public static Grid Cuando(Observable o, Func<bool> listo, Func<UIElement> crear, Func<UIElement?>? mientras = null)
    {
        var g = new Grid(); var hecho = false;
        void Mirar() { if (hecho) return; if (listo()) { hecho = true; g.Children.Clear(); g.Children.Add(crear()); } else if (g.Children.Count == 0 && mientras?.Invoke() is { } m) g.Children.Add(m); }
        Mirar(); if (hecho) return g;
        void Cambio() => g.DispatcherQueue.TryEnqueue(Mirar);
        g.Loaded += (_, _) => { o.Cambio -= Cambio; o.Cambio += Cambio; Mirar(); }; g.Unloaded += (_, _) => o.Cambio -= Cambio;
        return g;
    }
    /// <summary>Repite algo mientras la pieza esté a la vista y la ventana no esté minimizada.</summary>
    public static T CadaTanto<T>(this T e, int ms, Func<Task> hacer) where T : FrameworkElement
    {
        var reloj = e.DispatcherQueue.CreateTimer(); reloj.Interval = TimeSpan.FromMilliseconds(ms); var haciendo = false;
        reloj.Tick += async (_, _) => { if (haciendo || !Ventana.SeVe) return; haciendo = true; try { await hacer(); } catch (Exception x) when (x is not OutOfMemoryException) { } finally { haciendo = false; } };
        e.Loaded += (_, _) => reloj.Start(); e.Unloaded += (_, _) => reloj.Stop();
        return e;
    }
    /// <summary>Una página normal: título, aviso y lo que tenga la sección.</summary>
    public static FrameworkElement Pagina(Seccion s, string titulo, string detalle, Func<IEnumerable<UIElement?>> contenido, FrameworkElement? fijo = null, bool recargar = true)
    {
        _ = s.Cargar(s.Lista);
        return EnPagina(Columna(16,
            Fila(12, Titular(titulo, detalle).Con(t => ((FrameworkElement)t).Estira()), recargar ? new Zona(s, () => s.Cargando ? Girando(20).Margen(10, 10, 10, 10) : BotonIcono(Iconos.Recargar, "Actualizar", () => _ = s.Cargar())) : null),
            new Zona(s, () => AvisoLinea(s.Aviso)),
            fijo,
            new Zona(s, () => s.Lista ? Columna(12, contenido()) : s.Cargando ? Texto("Cargando…", color: C.Suave) : Boton("Reintentar", () => _ = s.Cargar(), Tono.Borde, Iconos.Recargar).AlInicio())));
    }
    // El Grid de en medio hace falta: ScrollViewer coloca mal lo que tiene un ancho máximo.
    public static ScrollViewer EnPagina(FrameworkElement dentro, double ancho = 1080) { dentro.MaxWidth = ancho; dentro.Margin = new(32, 26, 32, 40); return Desplazable(new Grid { Children = { dentro } }); }
    public static ProgressRing Girando(double tamano) => new() { Width = tamano, Height = tamano, MinWidth = 0, MinHeight = 0, IsActive = true, Foreground = B(C.Acento) };
}

/// <summary>Una parte de la pantalla que se vuelve a dibujar cuando cambia lo que enseña.</summary>
public sealed partial class Zona : Grid
{
    readonly Observable[] miradas; readonly Func<UIElement?> pintar; bool pendiente, sucia; long vista;
    public Zona(Observable mirada, Func<UIElement?> pintar) : this([mirada], pintar) { }
    public Zona(Observable[] miradas, Func<UIElement?> pintar)
    {
        this.miradas = miradas; this.pintar = pintar; Pintar();
        var puesta = false;
        Loaded += (_, _) => { if (puesta) return; puesta = true; foreach (var m in miradas) m.Cambio += AlCambiar; if (vista != Ahora) Pintar(); };
        Unloaded += (_, _) => { if (IsLoaded || !puesta) return; puesta = false; foreach (var m in miradas) m.Cambio -= AlCambiar; };
    }
    long Ahora => miradas.Sum(m => (long)m.Veces);
    // Muchos cambios seguidos se dibujan una sola vez.
    void AlCambiar() { if (pendiente) return; pendiente = true; if (!DispatcherQueue.TryEnqueue(() => { pendiente = false; if (IsLoaded) Pintar(); })) pendiente = false; }
    public void Pintar()
    {
        if (sucia) return; sucia = true; vista = Ahora;
        try
        {
            // Si el teclado estaba en un botón de aquí, sigue en el que ocupa su lugar.
            string? nombre = null; var modo = FocusState.Unfocused;
            if (XamlRoot != null && FocusManager.GetFocusedElement(XamlRoot) is Control c && Dentro(c)) { nombre = AutomationProperties.GetName(c); modo = c.FocusState; }
            Children.Clear(); var nuevo = pintar(); if (nuevo != null) Children.Add(nuevo); Visibility = nuevo == null ? Visibility.Collapsed : Visibility.Visible; // vacía no ocupa sitio
            if (!string.IsNullOrEmpty(nombre)) { UpdateLayout(); Buscar(this, nombre)?.Focus(modo); }
        }
        finally { sucia = false; }
    }
    bool Dentro(DependencyObject? e) { for (; e != null; e = VisualTreeHelper.GetParent(e)) if (e == this) return true; return false; }
    static Control? Buscar(DependencyObject e, string nombre)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(e); i++) { var h = VisualTreeHelper.GetChild(e, i); if (h is Control { IsEnabled: true, IsTabStop: true } c && AutomationProperties.GetName(c) == nombre) return c; if (Buscar(h, nombre) is { } dentro) return dentro; }
        return null;
    }
}

/// <summary>Un valor suelto de una pantalla, como la pestaña elegida.</summary>
public sealed class Dato<T>(T inicial) : Observable { T v = inicial; public T V { get => v; set => Pon(ref v, value); } }

/// <summary>Una acción en marcha con su aviso.</summary>
public sealed class Marcha : Observable
{
    bool ocupada; Aviso? aviso;
    public bool Ocupada { get => ocupada; private set => Pon(ref ocupada, value); }
    public Aviso? Aviso { get => aviso; set => Pon(ref aviso, value); }
    public async void Lanzar(Func<Task<Aviso>> hacer, Action? alIrBien = null)
    {
        if (Ocupada) return;
        Ocupada = true; Aviso = null;
        try { var a = await hacer(); if (!a.Error) alIrBien?.Invoke(); Aviso = a; }
        catch (Exception e) { Aviso = new(Seccion.Explicar(e), true); }
        finally { Ocupada = false; }
    }
    /// <summary>Vuelve a dibujar lo que depende de un formulario.</summary>
    public void Tocar() => Avisar();
}
