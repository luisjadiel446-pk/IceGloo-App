using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Paneles y preguntas que salen por encima de la pantalla. Se pueden apilar; Esc cierra el último.</summary>
public static class Capas
{
    static Grid sitio = new(); static readonly List<Action> abiertas = [];
    public static bool Hay => abiertas.Count > 0;
    public static Grid Crear() { abiertas.Clear(); sitio = new Grid(); return sitio; }
    public static bool CerrarUltima() { if (abiertas.Count == 0) return false; abiertas[^1](); return true; }
    public static void CerrarTodas() { while (CerrarUltima()) { } }

    /// <summary>Pone algo encima de todo. Devuelve cómo quitarlo.</summary>
    public static Action Encima(FrameworkElement capa, Action? alCerrar = null)
    {
        var antes = sitio.XamlRoot == null ? null : FocusManager.GetFocusedElement(sitio.XamlRoot) as Control; var cerrada = false;
        void Cerrar() { if (cerrada) return; cerrada = true; abiertas.Remove(Cerrar); sitio.Children.Remove(capa); alCerrar?.Invoke(); if (antes?.IsLoaded == true) antes.Focus(FocusState.Programmatic); }
        // El tabulador da vueltas dentro: no se escapa a lo que queda debajo.
        capa.TabFocusNavigation = KeyboardNavigationMode.Cycle; capa.XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Disabled;
        capa.KeyDown += (_, e) => { if (e.Key == VirtualKey.Escape && !e.Handled) { e.Handled = true; Cerrar(); } };
        abiertas.Add(Cerrar); sitio.Children.Add(capa);
        return Cerrar;
    }
    /// <summary>Un panel con título. Con suelto se cierra también al pulsar fuera; no se usa donde se escribe, para no perder nada.</summary>
    public static Action Hoja(string titulo, string? icono, Func<Action, UIElement> dentro, double ancho = 500, bool suelto = false)
    {
        Action cerrar = () => { }; void Cierra() => cerrar();
        var cabeza = Fila(8, ((FrameworkElement)Rotulo(titulo, icono)).Estira(), BotonIcono(Iconos.Cerrar, "Cerrar", Cierra, tamano: 34));
        var cuerpo = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { cabeza.Margen(22, 14, 12, 10) } };
        var lista = Desplazable(new Border { Child = dentro(Cierra), Padding = new(22, 4, 22, 22) }); Grid.SetRow(lista, 1); cuerpo.Children.Add(lista);
        return cerrar = Panel(cuerpo, titulo, ancho, suelto, Cierra);
    }
    static Action Panel(UIElement cuerpo, string nombre, double ancho, bool suelto, Action cierra)
    {
        var caja = new Border { Child = cuerpo, Background = B(C.Panel), BorderBrush = B(Tema.Con(C.Acento, .35)), BorderThickness = new(1), CornerRadius = new(16), MaxWidth = ancho, Margin = new(24, 60, 24, 32), VerticalAlignment = VerticalAlignment.Center, Shadow = new ThemeShadow(), Translation = new(0, 0, 48) }.Nombrar(nombre);
        var velo = new Border { Background = B(Windows.UI.Color.FromArgb(255, 0, 0, 0), C.Oscuro ? .62 : .38) }; if (suelto) velo.Tapped += (_, _) => cierra();
        var capa = new Grid { Children = { velo, caja } }; AutomationProperties.SetIsDialog(caja, true); AutomationProperties.SetAccessibilityView(caja, AccessibilityView.Control);
        if (Mueve)
        {
            capa.Opacity = 0; capa.OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(140) }; caja.Translation = new(0, 14, 48); caja.TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(200) };
        }
        caja.Loaded += (_, _) => { capa.Opacity = 1; caja.Translation = new(0, 0, 48); if (Primero(caja) is { } c) c.Focus(FocusState.Programmatic); };
        return Encima(capa);
    }
    /// <summary>Un menú bajo el botón de arriba a la derecha. Se cierra al pulsar fuera.</summary>
    public static Action Menu(string nombre, Func<Action, UIElement> dentro, double ancho, double arriba)
    {
        Action cerrar = () => { }; void Cierra() => cerrar();
        var caja = new Border { Child = Desplazable(new Border { Child = dentro(Cierra) }), Background = B(C.Panel), BorderBrush = B(C.Linea), BorderThickness = new(1), CornerRadius = new(14), Width = ancho, Margin = new(0, arriba, 16, 16), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Shadow = new ThemeShadow(), Translation = new(0, 0, 48) }.Nombrar(nombre);
        var fuera = new Border { Background = B(Nada) }; fuera.Tapped += (_, _) => Cierra(); AutomationProperties.SetIsDialog(caja, true); AutomationProperties.SetAccessibilityView(caja, AccessibilityView.Control);
        var capa = new Grid { Children = { fuera, caja } }; if (Mueve) { capa.Opacity = 0; capa.OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(120) }; }
        caja.Loaded += (_, _) => { capa.Opacity = 1; if (Primero(caja) is { } c) c.Focus(FocusState.Programmatic); };
        return cerrar = Encima(capa);
    }
    /// <summary>El primer campo para escribir; si no hay, el último botón de la cabecera.</summary>
    static Control? Primero(DependencyObject e) => Todos(e).FirstOrDefault(c => c is TextBox or PasswordBox) ?? Todos(e).FirstOrDefault(c => c is Button);
    static IEnumerable<Control> Todos(DependencyObject e) { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(e); i++) { var h = VisualTreeHelper.GetChild(e, i); if (h is Control { IsEnabled: true } c) yield return c; foreach (var x in Todos(h)) yield return x; } }

    public static void Preguntar(string titulo, string detalle, string boton, Action hacer, bool peligro = true) => Hoja(titulo, null, cerrar => Columna(18, Texto(detalle, color: C.Suave),
        Botones(Boton("Cancelar", cerrar, Tono.Borde), Boton(boton, () => { cerrar(); hacer(); }, peligro ? Tono.Peligro : Tono.Principal))), 430, true);

    /// <summary>Pide un texto. Al aceptar se devuelve el fallo, o null si vale.</summary>
    public static void Pedir(string titulo, string etiqueta, string boton, Func<string, string?> aceptar, string valor = "", string? detalle = null, string pista = "", int lineas = 1, int maximo = 0) => Hoja(titulo, null, cerrar =>
    {
        var fallo = new Dato<Aviso?>(null); Campo campo = null!;
        void Vale() { var t = campo.Valor.Trim(); fallo.V = t == "" ? new("Escribe algo.", true) : aceptar(t) is { } f ? new(f, true) : null; if (fallo.V == null) cerrar(); }
        campo = new Campo(etiqueta, valor, pista, lineas: lineas, maximo: maximo, alTerminar: Vale);
        return Columna(14, detalle == null ? null : Texto(detalle, Letra.Menor, C.Suave), campo, new Zona(fallo, () => AvisoLinea(fallo.V)), Botones(Boton("Cancelar", cerrar, Tono.Borde), Boton(boton, Vale)));
    }, 430);
    public static FrameworkElement Botones(params FrameworkElement[] botones) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right }; foreach (var b in botones) p.Children.Add(b); return p; }
}
