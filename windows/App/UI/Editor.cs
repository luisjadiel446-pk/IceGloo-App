using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Editor de código con números de línea y colores.
/// Se escribe en un TextBox de letra transparente; debajo, un texto igual lleva los colores y lo sigue al desplazarse.</summary>
public sealed partial class Editor : Grid
{
    readonly TextBox caja; readonly TextBlock pintado, numeros; readonly TranslateTransform mover = new(), moverNumeros = new(); readonly Action<string> alCambiar;
    string nombre = "", actual = ""; int lineas = -1, medidas = -1; ScrollViewer? rollo;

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
    /// <summary>Pone el texto pintado justo encima del que se escribe: donde diga el propio TextBox que está la primera letra.</summary>
    void Colocar()
    {
        if (!caja.IsLoaded) return;
        // Los dos controles redondean distinto el alto de línea; en un archivo largo se nota. Se copia el del TextBox.
        // Con emojis hay líneas más altas que otras y se deja el natural, que en ambos crece igual.
        if (medidas != lineas && actual.Length > 0)
        {
            medidas = lineas; var alto = 0.0;
            if (lineas > 1 && !actual.Any(char.IsSurrogate)) { var ultima = actual.LastIndexOf('\n'); alto = (caja.GetRectFromCharacterIndex(ultima, true).Y - caja.GetRectFromCharacterIndex(0, false).Y) / (lineas - 2 > 0 ? lineas - 2 : 1); }
            foreach (var t in new[] { pintado, numeros }) { t.LineStackingStrategy = lineas > 2 && alto > 8 ? LineStackingStrategy.BlockLineHeight : LineStackingStrategy.MaxHeight; t.LineHeight = lineas > 2 && alto > 8 ? alto : 0; }
        }
        double x, y; // GetRectFromCharacterIndex no descuenta lo desplazado
        if (actual.Length > 0) { var r = caja.GetRectFromCharacterIndex(0, false); (x, y) = (r.X - (rollo?.HorizontalOffset ?? 0), r.Y - (rollo?.VerticalOffset ?? 0)); } else (x, y) = (caja.Padding.Left, caja.Padding.Top);
        if (Math.Abs(mover.X - x) > .01) mover.X = x; if (Math.Abs(mover.Y - y) > .01) mover.Y = moverNumeros.Y = y;
    }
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
        var colores = actual.Length <= Estudio.MaximoColoreado && !actual.Contains('\t');
        caja.Foreground = B(colores ? Nada : C.Texto);
        foreach (var k in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" }) caja.Resources[k] = caja.Foreground;
        caja.Resources["TextControlSelectionHighlightColor"] = caja.SelectionHighlightColor;
        pintado.TextHighlighters.Clear(); pintado.Text = colores ? actual : "";
        if (colores) foreach (var g in Estudio.Colorear(actual, nombre).GroupBy(t => t.Tinta))
            {
                var h = new TextHighlighter { Foreground = B(De(g.Key)), Background = B(Nada) }; foreach (var t in g) h.Ranges.Add(new() { StartIndex = t.Desde, Length = t.Hasta - t.Desde });
                pintado.TextHighlighters.Add(h);
            }
        var n = actual.AsSpan().Count('\n') + 1; if (n != lineas || actual.Any(char.IsSurrogate)) { lineas = n; medidas = -1; numeros.Text = string.Join('\n', Enumerable.Range(1, n)); }
        Colocar();
    }
    static Color De(Tinta t) => t switch { Tinta.Comentario => C.Suave, Tinta.Texto => C.Verde, Tinta.Palabra => C.Morado, Tinta.Etiqueta => C.Acento, _ => C.Ambar };
    public void Enfocar() => caja.Focus(FocusState.Programmatic);
}
