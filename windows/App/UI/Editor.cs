using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Editor de código con números de línea y colores.
/// Se escribe en un TextBox de letra transparente; debajo, un texto igual lleva los colores y lo sigue al desplazarse.</summary>
public sealed partial class Editor : Grid
{
    readonly TextBox caja; readonly TextBlock pintado, numeros; readonly TranslateTransform mover = new(), moverNumeros = new(); readonly Action<string> alCambiar;
    string nombre = "", actual = ""; List<int> inicios = [0]; List<Tramo> tramos = []; bool colores, medir; double baja; int primera, ultima; ScrollViewer? rollo;

    public Editor(Action<string> alCambiar)
    {
        this.alCambiar = alCambiar; Background = B(C.Campo);
        ColumnDefinitions.Add(new() { Width = GridLength.Auto }); ColumnDefinitions.Add(new());
        pintado = new() { FontFamily = Mono, FontSize = 13.5, Foreground = B(C.Texto), TextWrapping = TextWrapping.NoWrap, IsHitTestVisible = false, RenderTransform = mover, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        numeros = new() { FontFamily = Mono, FontSize = 13.5, Foreground = B(C.Suave, .7), TextAlignment = TextAlignment.Right, RenderTransform = moverNumeros, Margin = new(14, 0, 12, 0), MinWidth = 26, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetAccessibilityView(pintado, AccessibilityView.Raw); AutomationProperties.SetAccessibilityView(numeros, AccessibilityView.Raw);
        caja = new()
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, FontFamily = Mono, FontSize = 13.5, Padding = new(12, 12, 24, 40), BorderThickness = new(0), CornerRadius = new(0),
            SelectionHighlightColor = B(C.Relleno, .38), VerticalContentAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(caja, ScrollBarVisibility.Auto); ScrollViewer.SetVerticalScrollBarVisibility(caja, ScrollBarVisibility.Auto);
        foreach (var k in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled", "TextControlBorderBrushFocused", "TextControlBorderBrushPointerOver" }) caja.Resources[k] = B(Nada);
        caja.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
        // Lienzos: el texto puede salirse sin empujar nada, y se recorta al borde.
        var margen = new Canvas { Background = B(C.Panel), Width = 52, Children = { numeros } }; Recortar(margen); numeros.SizeChanged += (_, e) => margen.Width = e.NewSize.Width + 26;
        var fondo = new Canvas { Children = { pintado }, IsHitTestVisible = false }; Recortar(fondo);
        var centro = new Grid { Children = { fondo, caja } }; SetColumn(centro, 1); Children.Add(margen); Children.Add(centro);

        caja.TextChanged += (_, _) => { var t = Limpio(caja.Text); if (t == actual) return; actual = t; Pintar(); alCambiar(t); };
        caja.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != VirtualKey.Tab || caja.IsReadOnly || Pulsada(VirtualKey.Shift) || Pulsada(VirtualKey.Control)) return; // Mayús+Tab sale del editor
            e.Handled = true; caja.SelectedText = "  "; caja.Select(caja.SelectionStart + 2, 0);
        };
        caja.Loaded += (_, _) => { rollo ??= Buscar(caja); if (rollo != null) { rollo.ViewChanged -= AlMover; rollo.ViewChanged += AlMover; } Colocar(); };
        caja.SizeChanged += (_, _) => Colocar(); caja.LayoutUpdated += (_, _) => Colocar();
    }
    static bool Pulsada(VirtualKey t) => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(t).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    static void Recortar(FrameworkElement e) => e.SizeChanged += (_, a) => e.Clip = new() { Rect = new(0, 0, a.NewSize.Width, a.NewSize.Height) };
    static ScrollViewer? Buscar(DependencyObject e) { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(e); i++) { var h = VisualTreeHelper.GetChild(e, i); if (h is ScrollViewer s) return s; if (Buscar(h) is { } d) return d; } return null; }
    static string Limpio(string t) => t.Replace("\r\n", "\n").Replace('\r', '\n');
    void AlMover(object? s, ScrollViewerViewChangedEventArgs e) => Colocar();
    // Solo se pintan las líneas que se ven y unas cuantas más, ancladas a donde el TextBox dice que está la primera:
    // los dos controles redondean distinto el alto de línea y en un archivo largo se separarían.
    const int DeMas = 40;
    /// <summary>Dónde empieza una línea, sin contar lo desplazado.</summary>
    Rect Sitio(int linea) => inicios[linea] < actual.Length ? caja.GetRectFromCharacterIndex(inicios[linea], false) : linea == 0 ? new(0, 0, 0, 16) : Debajo(Sitio(linea - 1));
    static Rect Debajo(Rect r) => new(r.X, r.Y + r.Height, 0, r.Height);
    int LineaEn(double y) { int a = 0, b = inicios.Count - 1; while (a < b) { var m = (a + b + 1) / 2; if (Sitio(m).Y <= y) a = m; else b = m - 1; } return a; }
    void Colocar()
    {
        if (!caja.IsLoaded || caja.Text.Length != actual.Length) return;
        double dy = rollo?.VerticalOffset ?? 0, alto = Math.Max(200, caja.ActualHeight);
        if (medir || primera > 0 && Sitio(primera).Y > dy || ultima < inicios.Count - 1 && Sitio(ultima).Y < dy + alto) { medir = false; Escribir(Math.Max(0, LineaEn(dy) - DeMas), Math.Min(inicios.Count - 1, LineaEn(dy + alto) + DeMas)); }
        // Sitio() cuenta desde el texto del TextBox, que está más adentro por el margen y se mueve al desplazarse.
        var r = Sitio(primera); var origen = rollo?.Content is UIElement hoja ? hoja.TransformToVisual(caja).TransformPoint(default) : new(caja.Padding.Left, caja.Padding.Top); double x = origen.X + r.X, y = origen.Y + r.Y - baja;
        if (Math.Abs(mover.X - x) > .01) mover.X = x; if (Math.Abs(mover.Y - y) > .01) mover.Y = moverNumeros.Y = y;
    }
    void Escribir(int desde, int hasta)
    {
        primera = desde; ultima = hasta; int a = inicios[desde], b = hasta + 1 < inicios.Count ? inicios[hasta + 1] - 1 : actual.Length;
        pintado.TextHighlighters.Clear(); pintado.Text = colores ? actual[a..b] : ""; numeros.Text = string.Join('\n', Enumerable.Range(desde + 1, hasta - desde + 1)); numeros.MinWidth = Math.Max(26, inicios.Count.ToString().Length * 8 + 2);
        foreach (var g in tramos.Where(t => t.Hasta > a && t.Desde < b).GroupBy(t => t.Tinta))
        {
            var h = new TextHighlighter { Foreground = B(De(g.Key)), Background = B(Nada) }; foreach (var t in g) { var i = Math.Max(a, t.Desde); h.Ranges.Add(new() { StartIndex = i - a, Length = Math.Min(b, t.Hasta) - i }); }
            pintado.TextHighlighters.Add(h);
        }
        // Con emojis hay líneas más altas que otras: ahí se deja el alto natural.
        var fin = hasta > desde && inicios[hasta] >= actual.Length ? hasta - 1 : hasta; var linea = fin > desde && !actual.AsSpan(a, b - a).ContainsAnyInRange('\uD800', '\uDFFF') ? (Sitio(fin).Y - Sitio(desde).Y) / (fin - desde) : 0;
        foreach (var t in new[] { pintado, numeros }) { t.LineStackingStrategy = linea > 8 ? LineStackingStrategy.BlockLineHeight : LineStackingStrategy.MaxHeight; t.LineHeight = linea > 8 ? linea : 0; }
        baja = numeros.ContentStart.GetCharacterRect(LogicalDirection.Forward) is { Height: > 0 } letra ? letra.Y : 0; // lo que el alto fijo baja la letra
    }
#if MUESTRA
    public string Dice { get { var o = ((UIElement)rollo!.Content).TransformToVisual(caja).TransformPoint(default); var p = pintado.ContentStart.GetCharacterRect(LogicalDirection.Forward); return $"origen {o.X:0.00},{o.Y:0.00} rollo {rollo.VerticalOffset:0.00} de {rollo.ExtentHeight:0.00}; línea 0 {Sitio(0)}; línea 1 {Sitio(Math.Min(1, inicios.Count - 1))}; primera {primera} {Sitio(primera)}; alto {pintado.LineHeight:0.000}; letra {p}; mover {mover.X:0.00},{mover.Y:0.00}"; } }
    bool sinColor;
    /// <summary>Enseña la letra del propio TextBox, para comparar dónde cae con la pintada.</summary>
    public void SinColor(bool si) { sinColor = si; Pintar(); }
#endif
    /// <summary>Enseña un archivo. Si es el mismo, conserva dónde estaba el cursor.</summary>
    public void Poner(string archivo, string texto, bool soloLeer)
    {
        caja.IsReadOnly = soloLeer; texto = Limpio(texto); var otro = archivo != nombre;
        if (!otro && texto == actual) return;
        nombre = archivo; caja.Nombrar("Código de " + archivo); var donde = otro ? 0 : Math.Min(caja.SelectionStart, texto.Length);
        actual = texto; caja.Text = texto; caja.Select(donde, 0); if (otro) { caja.ClearUndoRedoHistory(); rollo?.ChangeView(0, 0, null, true); }
        Pintar();
    }
    void Pintar()
    {
        // Con tabuladores el ancho no coincide en los dos textos: se enseña el de escribir, sin colores.
        colores = actual.Length <= Estudio.MaximoColoreado && !actual.Contains('\t');
#if MUESTRA
        colores &= !sinColor;
#endif
        caja.Foreground = B(colores ? Nada : C.Texto);
        foreach (var k in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" }) caja.Resources[k] = caja.Foreground;
        caja.Resources["TextControlSelectionHighlightColor"] = caja.SelectionHighlightColor;
        tramos = colores ? [.. Estudio.Colorear(actual, nombre)] : []; inicios = [0]; for (var i = actual.IndexOf('\n'); i >= 0; i = actual.IndexOf('\n', i + 1)) inicios.Add(i + 1);
        // Lo que había se cambia ya, y se vuelve a medir cuando el TextBox haya colocado el texto nuevo.
        primera = Math.Min(primera, inicios.Count - 1); ultima = Math.Min(Math.Max(ultima, primera + DeMas), inicios.Count - 1); if (caja.IsLoaded && caja.Text.Length == actual.Length) Escribir(primera, ultima); medir = true; caja.InvalidateArrange();
    }
    static Color De(Tinta t) => t switch { Tinta.Comentario => C.Suave, Tinta.Texto => C.Verde, Tinta.Palabra => C.Morado, Tinta.Etiqueta => C.Acento, _ => C.Ambar };
    public void Enfocar() => caja.Focus(FocusState.Programmatic);
}
