using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using static IceGloo.Tema;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace IceGloo;

public enum Tono { Principal, Borde, Peligro }

/// <summary>Las piezas con las que se arman todas las pantallas.</summary>
public static partial class Piezas
{
    static readonly CornerRadius Redondo = new(14), RedondoMenor = new(10), Circulo = new(3);

    // ---- Texto y colocación ----
    public static TextBlock Texto(string? texto, Letra letra = Letra.Cuerpo, Color? color = null, int lineas = 0, TextAlignment donde = TextAlignment.Left, bool mono = false, bool seleccionable = false)
    {
        var (familia, tamano, alto) = De(letra);
        var t = new TextBlock { Text = texto ?? "", FontFamily = mono ? Mono : familia, FontSize = tamano, Foreground = B(color ?? C.Texto), TextWrapping = lineas == 1 ? TextWrapping.NoWrap : TextWrapping.Wrap, TextAlignment = donde, IsTextSelectionEnabled = seleccionable, VerticalAlignment = VerticalAlignment.Center };
        // Con LineHeight el aire sobrante va debajo de la letra y no queda centrada: en una sola línea se reparte a mano.
        var aire = Math.Max(0, (alto - tamano * 1.21) / 2); if (lineas != 1) t.LineHeight = alto; if (!mono) t.Padding = new(0, aire, 0, lineas == 1 ? aire : 0);
        if (lineas > 0) { t.MaxLines = lineas; t.TextTrimming = TextTrimming.CharacterEllipsis; }
        if (seleccionable) t.SelectionHighlightColor = B(C.Relleno, .4);
        if (letra is Letra.Titulo or Letra.Portada) AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level1);
        else if (letra == Letra.Seccion) AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2);
        return t;
    }
    public static StackPanel Columna(double espacio, params IEnumerable<UIElement?> hijos)
    {
        var p = new StackPanel { Spacing = espacio };
        foreach (var h in hijos) if (h != null) p.Children.Add(h);
        return p;
    }
    /// <summary>Marca lo que ocupa el sitio que sobra dentro de una fila.</summary>
    public static T Estira<T>(this T e) where T : FrameworkElement { e.Tag = "estira"; return e; }
    public static T Margen<T>(this T e, double izq = 0, double arr = 0, double der = 0, double aba = 0) where T : FrameworkElement { e.Margin = new(izq, arr, der, aba); return e; }
    public static T Con<T>(this T e, Action<T> algo) { algo(e); return e; }
    public static T Nombrar<T>(this T e, string nombre) where T : DependencyObject { AutomationProperties.SetName(e, nombre); return e; }
    public static T Arriba<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Top; return e; }
    public static T AlCentro<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; return e; }
    public static T AlFinal<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
    public static T AlInicio<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

    public static Grid Fila(double espacio, params IEnumerable<FrameworkElement?> hijos)
    {
        var g = new Grid { ColumnSpacing = espacio }; var i = 0;
        foreach (var h in hijos)
        {
            if (h == null) continue;
            g.ColumnDefinitions.Add(new() { Width = h.Tag as string == "estira" ? new(1, GridUnitType.Star) : GridLength.Auto });
            if (h is StackPanel { VerticalAlignment: VerticalAlignment.Stretch }) h.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(h, i++); g.Children.Add(h);
        }
        return g;
    }
    public static Border Caja(UIElement? dentro, Color fondo, double relleno = 0, Color? borde = null, CornerRadius? esquinas = null) =>
        new() { Child = dentro, Background = B(fondo), Padding = new(relleno), BorderBrush = B(borde ?? C.Linea), BorderThickness = new(borde == null ? 0 : 1), CornerRadius = esquinas ?? RedondoMenor };
    public static Border Raya() => new() { Height = 1, Background = B(C.Linea) };
    public static ScrollViewer Desplazable(UIElement dentro) => new() { Content = dentro, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    // ---- Iconos y dibujos ----
    static Path Trazo(string datos) => new() { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), datos) };
    public static FrameworkElement Icono(string datos, double tamano = 20, Color? color = null)
    {
        var p = Trazo(datos); p.Stroke = B(color ?? C.Texto); p.StrokeThickness = 1.75; p.StrokeStartLineCap = p.StrokeEndLineCap = PenLineCap.Round; p.StrokeLineJoin = PenLineJoin.Round;
        return Dibujo(tamano, 24, p);
    }
    static Viewbox Dibujo(double tamano, double lienzo, params Path[] partes)
    {
        var c = new Canvas { Width = lienzo, Height = lienzo }; foreach (var p in partes) c.Children.Add(p);
        var v = new Viewbox { Width = tamano, Height = tamano, Child = c, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(v, AccessibilityView.Raw);
        return v;
    }
    static Path Pinta(uint color, string datos) { var p = Trazo(datos); p.Fill = B(Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color)); return p; }
    public static FrameworkElement Marca(double tamano) => Dibujo(tamano, 120,
        Pinta(0x0284C7, "M23,50 L36,30 L44,35 L58,10 L78,29 L95,45 L66,55Z"), Pinta(0x67E8F9, "M23,50 L36,30 L44,35 L41,52Z"), Pinta(0x22D3EE, "M41,52 L44,35 L58,10 L59,38 L66,55Z"), Pinta(0x0EA5E9, "M58,10 L78,29 L59,38Z"), Pinta(0x0284C7, "M59,38 L78,29 L95,45 L66,55Z"),
        Pinta(0x4C1D95, "M16,59 L66,65 L103,52.5 L86,81 L52,112 L32,86Z"), Pinta(0xA855F7, "M16,59 L66,65 L59,91 L32,86Z"), Pinta(0x7E22CE, "M66,65 L103,52.5 L86,81 L59,91Z"), Pinta(0x6B21A8, "M32,86 L59,91 L52,112Z"), Pinta(0x4C1D95, "M59,91 L86,81 L52,112Z"));
    public static FrameworkElement Google(double tamano) => Dibujo(tamano, 24,
        Pinta(0x4285F4, "M22.56,12.25 C22.56,11.47 22.49,10.72 22.36,10 H12 V14.26 H17.92 C17.66,15.63 16.88,16.79 15.71,17.57 V20.34 H19.28 C21.36,18.42 22.56,15.6 22.56,12.25Z"),
        Pinta(0x34A853, "M12,23 C14.97,23 17.46,22.02 19.28,20.34 L15.71,17.57 C14.73,18.23 13.48,18.63 12,18.63 C9.14,18.63 6.71,16.7 5.84,14.1 H2.18 V16.94 C3.99,20.53 7.7,23 12,23Z"),
        Pinta(0xFBBC05, "M5.84,14.09 C5.62,13.43 5.49,12.73 5.49,12 C5.49,11.27 5.62,10.57 5.84,9.91 V7.07 H2.18 C1.43,8.55 1,10.22 1,12 C1,13.78 1.43,15.45 2.18,16.93 L5.84,14.09Z"),
        Pinta(0xEA4335, "M12,5.38 C13.62,5.38 15.06,5.94 16.21,7.02 L19.36,3.87 C17.45,2.09 14.97,1 12,1 C7.7,1 3.99,3.47 2.18,7.07 L5.84,9.91 C6.71,7.31 9.14,5.38 12,5.38Z"));

    /// <summary>Fondo con rejilla fina y un halo cian.</summary>
    public static Grid Fondo(double haloX, double haloY, UIElement dentro)
    {
        var rejilla = new Path { Stroke = B(C.Rejilla), StrokeThickness = 1, IsHitTestVisible = false };
        var luz = new RadialGradientBrush { Center = new(haloX, haloY), GradientOrigin = new(haloX, haloY), RadiusX = .55, RadiusY = .75 };
        luz.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, .16 * C.Brillo), Offset = 0 }); luz.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, 0), Offset = 1 });
        var g = new Grid { Background = B(C.Fondo), Children = { new Canvas { Children = { rejilla }, IsHitTestVisible = false }, new Rectangle { Fill = luz, IsHitTestVisible = false }, dentro } };
        g.SizeChanged += (_, e) =>
        {
            var lineas = new GeometryGroup();
            for (var x = 32.5; x < e.NewSize.Width; x += 32) lineas.Children.Add(new LineGeometry { StartPoint = new(x, 0), EndPoint = new(x, e.NewSize.Height) });
            for (var y = 32.5; y < e.NewSize.Height; y += 32) lineas.Children.Add(new LineGeometry { StartPoint = new(0, y), EndPoint = new(e.NewSize.Width, y) });
            rejilla.Data = lineas;
        };
        return g;
    }
    /// <summary>Resplandor suave alrededor de una pieza redondeada.</summary>
    static Grid Resplandor(double fuerza, double radio, double salida)
    {
        var g = new Grid { IsHitTestVisible = false };
        for (var i = 5; i > 0; i--) { var s = salida * i / 5; g.Children.Add(new Border { Margin = new(-s), CornerRadius = new(radio + s), Background = B(C.Relleno, fuerza * C.Brillo * .055) }); }
        return g;
    }

    // ---- Lo que se pulsa ----
    static readonly Lazy<ControlTemplate> Desnuda = new(() => (ControlTemplate)XamlReader.Load("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <ContentPresenter Content="{TemplateBinding Content}" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{TemplateBinding CornerRadius}"
            Padding="{TemplateBinding Padding}" HorizontalContentAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalContentAlignment="{TemplateBinding VerticalContentAlignment}" AutomationProperties.AccessibilityView="Raw"/>
        </ControlTemplate>
        """));
    /// <summary>Un botón sin adornos: teclado, lector de pantalla y foco los pone Windows.</summary>
    public static Button Pulsable(UIElement dentro, string nombre, Action alPulsar, Color? fondo = null, Color? encima = null, bool encoge = false)
    {
        var normal = B(fondo ?? Nada); var sobre = B(encima ?? Tema.Con(C.Relleno, .10));
        var b = new Button { Template = Desnuda.Value, Content = dentro, Background = normal, BorderThickness = new(0), Padding = new(0), CornerRadius = RedondoMenor, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, UseSystemFocusVisuals = true, FocusVisualPrimaryBrush = B(C.Acento), FocusVisualSecondaryBrush = B(C.Fondo) }.Nombrar(nombre);
        b.Click += (_, _) => alPulsar();
        b.PointerEntered += (_, _) => b.Background = sobre; b.PointerExited += (_, _) => b.Background = normal; b.PointerCanceled += (_, _) => b.Background = normal;
        if (encoge && Mueve)
        {
            b.ScaleTransition = new() { Duration = TimeSpan.FromMilliseconds(120) };
            void Escala(float e) { b.CenterPoint = new((float)b.ActualWidth / 2, (float)b.ActualHeight / 2, 0); b.Scale = new(e, e, 1); }
            b.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Escala(.98f)), true);
            foreach (var suelta in new[] { UIElement.PointerReleasedEvent, UIElement.PointerExitedEvent, UIElement.PointerCaptureLostEvent, UIElement.PointerCanceledEvent }) b.AddHandler(suelta, new PointerEventHandler((_, _) => Escala(1)), true);
        }
        return b;
    }
    /// <summary>Tarjeta. Con luz lleva borde luminoso; si se puede pulsar, un foco sigue al ratón.</summary>
    public static FrameworkElement Tarjeta(UIElement dentro, bool luz = false, double relleno = 16, Action? alPulsar = null, string? nombre = null)
    {
        var foco = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new(60, 0), GradientOrigin = new(60, 0), RadiusX = 260, RadiusY = 260 };
        foco.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, .22), Offset = 0 }); foco.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, 0), Offset = 1 });
        var borde = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        borde.GradientStops.Add(new() { Color = C.Acento, Offset = 0 }); borde.GradientStops.Add(new() { Color = Tema.Con(C.Acento, .25), Offset = .5 }); borde.GradientStops.Add(new() { Color = Tema.Con(C.Acento, .8), Offset = 1 });
        var brillo = new Border { Background = foco, BorderBrush = borde, BorderThickness = new(1.2), CornerRadius = Redondo, Opacity = luz ? .7 : 0, IsHitTestVisible = false };
        var g = new Grid(); if (luz) g.Children.Add(Resplandor(.7, 14, 14));
        g.Children.Add(new Border { Background = B(C.Panel), BorderBrush = B(C.Linea), BorderThickness = new(1), CornerRadius = Redondo });
        g.Children.Add(brillo); g.Children.Add(new Border { Child = dentro, Padding = new(relleno) });
        if (alPulsar == null) return g;
        if (Mueve) brillo.OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(180) };
        g.PointerMoved += (_, e) => foco.Center = foco.GradientOrigin = e.GetCurrentPoint(g).Position;
        g.PointerEntered += (_, _) => brillo.Opacity = 1; g.PointerExited += (_, _) => brillo.Opacity = luz ? .7 : 0;
        return Pulsable(g, nombre ?? Leer(dentro), alPulsar, encima: Nada, encoge: true).Con(b => { b.CornerRadius = Redondo; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.VerticalAlignment = VerticalAlignment.Stretch; });
    }
    /// <summary>El texto de una pieza, para el lector de pantalla.</summary>
    static string Leer(UIElement? e) => e switch
    {
        TextBlock t => t.Text, Border b => Leer(b.Child), Panel p => string.Join(", ", p.Children.Select(Leer).Where(x => x != "")), _ => "",
    };
    public static Button Boton(string texto, Action alPulsar, Tono tono = Tono.Principal, string? icono = null, bool activo = true, bool ocupado = false, FrameworkElement? dibujo = null, bool ancho = false)
    {
        var frente = tono switch { Tono.Principal => C.SobreRelleno, Tono.Borde => C.Texto, _ => C.Peligro };
        var fondo = tono switch { Tono.Principal => C.Relleno, Tono.Borde => C.PanelAlto, _ => Tema.Con(C.Peligro, .10) };
        FrameworkElement? delante = ocupado ? new ProgressRing { Width = 18, Height = 18, Foreground = B(frente), IsActive = true } : icono != null ? Icono(icono, 18, frente) : dibujo;
        var dentro = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (delante != null) dentro.Children.Add(delante);
        dentro.Children.Add(Texto(ocupado ? "Un momento…" : texto, Letra.Fuerte, frente, 1));
        var caja = new Border { Child = dentro, Background = B(fondo), CornerRadius = RedondoMenor, BorderThickness = new(tono == Tono.Principal ? 0 : 1), BorderBrush = B(tono == Tono.Peligro ? Tema.Con(C.Peligro, .5) : C.Linea), MinHeight = 42, Padding = new(18, 8, 18, 8) };
        var velo = new Border { Background = B(C.Oscuro || tono == Tono.Principal ? Color.FromArgb(255, 255, 255, 255) : C.Relleno), CornerRadius = RedondoMenor, Opacity = 0, IsHitTestVisible = false };
        var g = new Grid(); if (tono == Tono.Principal && activo) g.Children.Add(Resplandor(.8, 10, 9)); g.Children.Add(caja); g.Children.Add(velo);
        var b = Pulsable(g, texto, alPulsar, encima: Nada, encoge: true); b.IsEnabled = activo && !ocupado; b.Opacity = activo || ocupado ? 1 : .5;
        if (Mueve) velo.OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(150) };
        b.PointerEntered += (_, _) => velo.Opacity = tono == Tono.Principal ? .18 : .07; b.PointerExited += (_, _) => velo.Opacity = 0;
        if (ancho) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        return b;
    }
    public static Button BotonIcono(string icono, string nombre, Action alPulsar, bool aviso = false, double tamano = 40, Color? color = null)
    {
        var g = new Grid { Width = tamano, Height = tamano, Children = { Icono(icono, tamano * .5, color).AlCentro() } };
        if (aviso) g.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = B(C.Relleno), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, tamano * .2, tamano * .2, 0) });
        var b = Pulsable(g, nombre, alPulsar); b.VerticalAlignment = VerticalAlignment.Center; ToolTipService.SetToolTip(b, nombre); return b;
    }
    public static Button Enlace(string texto, Action alPulsar) => Pulsable(new Border { Child = Texto(texto, Letra.Menor, C.Acento, 1).Con(t => t.FontFamily = De(Letra.Fuerte).Familia), Padding = new(8, 7, 8, 7) }, texto, alPulsar).Con(b => { b.VerticalAlignment = VerticalAlignment.Center; b.HorizontalAlignment = HorizontalAlignment.Left; });

    // ---- Datos ----
    public static Border Chapa(string texto, Color? color = null)
    {
        var c = color ?? C.Acento;
        return new Border { Child = Texto(texto, Letra.Etiqueta, c, 1), Background = B(c, .12), BorderBrush = B(c, .45), BorderThickness = new(1), CornerRadius = new(11), Padding = new(9, 2, 9, 3), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
    }
    public static FrameworkElement? AvisoLinea(Aviso? a)
    {
        if (a == null) return null;
        var color = a.Error ? C.Peligro : C.Acento;
        var texto = Texto(a.Texto, Letra.Menor); AutomationProperties.SetLiveSetting(texto, a.Error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        texto.Loaded += (_, _) => FrameworkElementAutomationPeer.FromElement(texto)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        return new Border { Child = Fila(10, Icono(a.Error ? Iconos.Alerta : Iconos.Info, 17, color).Arriba().Margen(arr: 1), texto.Estira()), Background = B(color, .10), BorderBrush = B(color, .35), BorderThickness = new(1), CornerRadius = RedondoMenor, Padding = new(12) };
    }
    public static FrameworkElement Avatar(string? nombre, string? foto, double tamano = 36)
    {
        var letra = string.IsNullOrWhiteSpace(nombre) ? "?" : nombre.Trim()[..1].ToUpperInvariant();
        var g = new Grid { Width = tamano, Height = tamano, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Background = B(C.Relleno, .18), BorderBrush = B(C.Acento, .7), BorderThickness = new(1.5), CornerRadius = new(tamano / 2), Child = Texto(letra, tamano > 60 ? Letra.Cifra : Letra.Fuerte, C.Acento, 1).AlCentro() } } };
        if (foto != null) g.Children.Add(new Ellipse { Fill = new ImageBrush { ImageSource = new BitmapImage(new(foto)) { DecodePixelWidth = (int)(tamano * 2) }, Stretch = Stretch.UniformToFill } });
        AutomationProperties.SetAccessibilityView(g, AccessibilityView.Raw);
        return g;
    }
    public static FrameworkElement Titular(string titulo, string? detalle = null) => Columna(4, Texto(titulo, Letra.Titulo), detalle == null ? null : Texto(detalle, color: C.Suave));
    public static FrameworkElement Rotulo(string texto, string? icono = null) => Fila(9, icono == null ? null : Icono(icono, 19, C.Suave), Texto(texto, Letra.Seccion));
    static readonly Dictionary<string, long> vistas = [];
    /// <summary>Número que cuenta hasta su valor la primera vez que se ve.</summary>
    public static TextBlock Cifra(string clave, long valor)
    {
        var desde = vistas.GetValueOrDefault(clave); vistas[clave] = valor;
        var t = Texto(Logica.Numero(valor), Letra.Cifra, lineas: 1);
        if (!Mueve || desde == valor) return t;
        t.Nombrar(Logica.Numero(valor)); t.Text = Logica.Numero(desde);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        void Paso(object? s, object e)
        {
            var p = Math.Min(1, reloj.ElapsedMilliseconds / 700.0); t.Text = Logica.Numero(desde + (long)((valor - desde) * (1 - Math.Pow(1 - p, 3))));
            if (p >= 1) CompositionTarget.Rendering -= Paso;
        }
        t.Loaded += (_, _) => { reloj.Restart(); CompositionTarget.Rendering += Paso; }; t.Unloaded += (_, _) => { CompositionTarget.Rendering -= Paso; t.Text = Logica.Numero(valor); };
        return t;
    }
    public static FrameworkElement Barra(double parte, Color? color = null)
    {
        var lleno = new Border { Background = B(color ?? C.Relleno), CornerRadius = Circulo }; var p = Math.Clamp(parte, 0, 1);
        var g = new Grid { ColumnDefinitions = { new() { Width = new(p, GridUnitType.Star) }, new() { Width = new(1 - p, GridUnitType.Star) } }, Children = { lleno } };
        return new Border { Height = 6, CornerRadius = Circulo, Background = B(C.Linea), Child = g, VerticalAlignment = VerticalAlignment.Center };
    }
    /// <summary>Línea de actividad.</summary>
    public static FrameworkElement Grafica(int[] valores, string dice, double alto)
    {
        var linea = new Path { Stroke = B(C.Acento), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var verde = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) }; verde.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, .28), Offset = 0 }); verde.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, 0), Offset = 1 });
        var area = new Path { Fill = verde };
        var g = new Canvas { Height = alto, Children = { area, linea } }.Nombrar(dice); AutomationProperties.SetAccessibilityView(g, AccessibilityView.Content);
        g.SizeChanged += (_, e) =>
        {
            if (valores.Length < 2) return;
            var w = e.NewSize.Width; var max = Math.Max(1, valores.Max());
            Windows.Foundation.Point P(int i) => new(w * i / (valores.Length - 1), alto - 3 - (alto - 6) * valores[i] / max);
            PathFigure Curva(Windows.Foundation.Point inicio)
            {
                var f = new PathFigure { StartPoint = inicio };
                for (var i = 1; i < valores.Length; i++) { var (a, b) = (P(i - 1), P(i)); var m = (a.X + b.X) / 2; f.Segments.Add(new BezierSegment { Point1 = new(m, a.Y), Point2 = new(m, b.Y), Point3 = b }); }
                return f;
            }
            linea.Data = new PathGeometry { Figures = { Curva(P(0)) } };
            var cerrada = Curva(P(0)); cerrada.Segments.Add(new LineSegment { Point = new(w, alto) }); cerrada.Segments.Add(new LineSegment { Point = new(0, alto) }); cerrada.IsClosed = true;
            area.Data = new PathGeometry { Figures = { cerrada } };
        };
        return g;
    }
    public static FrameworkElement Vacio(string icono, string titulo, string detalle, UIElement? accion = null) => Tarjeta(Columna(4, Icono(icono, 28, C.Acento).AlInicio().Margen(aba: 6), Texto(titulo, Letra.Fuerte), Texto(detalle, Letra.Menor, C.Suave), accion == null ? null : new Border { Child = accion, Padding = new(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }), relleno: 22);
    /// <summary>Un comando o texto con su botón para copiarlo.</summary>
    public static FrameworkElement Codigo(string texto, bool copiar = true)
    {
        var t = Texto(texto, Letra.Menor, mono: true, seleccionable: true).Margen(12, 10, 12, 10).Estira();
        return Caja(copiar ? Fila(0, t, BotonIcono(Iconos.Copiar, "Copiar", () => Equipo.Copiar(texto), tamano: 38).Margen(der: 2)) : t, C.Campo, borde: C.Linea);
    }
    public static FrameworkElement Burbuja(string? autor, string hora, string texto, bool mia, string? foto = null, Color? color = null)
    {
        var caja = new Border { MaxWidth = 560, Child = Columna(3, Fila(8, mia ? null : Texto(autor, Letra.Etiqueta, color ?? C.Acento, 1), Texto(hora, Letra.Etiqueta, C.Suave, 1)), Texto(texto, seleccionable: true)), Background = B(mia ? Tema.Con(C.Relleno, .16) : C.Panel), BorderBrush = B(mia ? Tema.Con(C.Acento, .4) : C.Linea), BorderThickness = new(1), CornerRadius = Redondo, Padding = new(13, 9, 13, 10) };
        var f = Fila(10, mia ? null : Avatar(autor, foto, 34).Arriba(), caja); f.HorizontalAlignment = mia ? HorizontalAlignment.Right : HorizontalAlignment.Left; return f;
    }
}
