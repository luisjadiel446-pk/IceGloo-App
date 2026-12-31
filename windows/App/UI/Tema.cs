using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace IceGloo;

/// <summary>Colores de la app, los mismos que en Android. Para cambiar el aspecto, empieza por aquí.</summary>
public sealed record Colores(Color Fondo, Color Panel, Color PanelAlto, Color Campo, Color Linea, Color Texto, Color Suave, Color Acento, Color Relleno, Color SobreRelleno,
    Color Rejilla, Color Morado, Color Verde, Color Ambar, Color Peligro, double Brillo, bool Oscuro)
{
    static Color H(uint v) => Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    public static readonly Colores DeNoche = new(H(0xFF08090B), H(0xFF121419), H(0xFF1A1D24), H(0xFF0D0F13), H(0xFF262A33), H(0xFFF3F6FC), H(0xFF9AA3B2), H(0xFF45C2FB), H(0xFF38BDF8), H(0xFF04121C),
        H(0x0AFFFFFF), H(0xFFC49BFF), H(0xFF4ADE80), H(0xFFF5B842), H(0xFFFF7B8A), 1, true);
    public static readonly Colores DeDia = new(H(0xFFF3F6FA), H(0xFFFFFFFF), H(0xFFEEF2F7), H(0xFFF8FAFC), H(0xFFD5DDE7), H(0xFF101828), H(0xFF55606F), H(0xFF0369A1), H(0xFF0284C7), H(0xFFFFFFFF),
        H(0x0A0F172A), H(0xFF6D3BBF), H(0xFF147A3D), H(0xFF92600A), H(0xFFC2334D), .45, false);
    /// <summary>Los colores de una extensión. Los de avisos y errores no cambian.</summary>
    public Colores Con(Paleta? p) => p == null ? this : this with { Fondo = H(p["fondo"]), Panel = H(p["panel"]), PanelAlto = H(p["panelAlto"]), Campo = H(p["campo"]), Linea = H(p["linea"]), Texto = H(p["texto"]), Suave = H(p["suave"]), Acento = H(p["acento"]), Relleno = H(p["relleno"]), SobreRelleno = H(p["sobreRelleno"]), Brillo = p.Brillo };
    /// <summary>Lo que recibe una extensión para parecerse a la app.</summary>
    public Dictionary<string, string> ParaWeb() => new (string Nombre, Color C)[] { ("fondo", Fondo), ("panel", Panel), ("panelAlto", PanelAlto), ("campo", Campo), ("linea", Linea), ("texto", Texto), ("suave", Suave), ("acento", Acento), ("relleno", Relleno), ("sobreRelleno", SobreRelleno) }.ToDictionary(x => x.Nombre, x => $"#{x.C.R:X2}{x.C.G:X2}{x.C.B:X2}");
}

public enum Letra { Portada, Titulo, Cifra, Seccion, Fuerte, Cuerpo, Menor, Etiqueta }

public static class Tema
{
    static readonly UISettings Sistema = new();
    public static Colores C { get; private set; } = Colores.DeNoche;
    /// <summary>false si Windows tiene quitadas las animaciones.</summary>
    public static bool Mueve { get; private set; } = true;
    /// <summary>El sistema ha cambiado de tema. Llega desde otro hilo.</summary>
    public static event Action? CambiaElSistema;
    static Tema() => Sistema.ColorValuesChanged += (_, _) => CambiaElSistema?.Invoke();

    static FontFamily Inter(string peso) => new($"ms-appx:///Assets/Inter-{peso}.ttf#IceGloo Inter {peso}");
    static readonly FontFamily Regular = Inter("Regular"), Medium = Inter("Medium"), SemiBold = Inter("SemiBold"), Bold = Inter("Bold");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");
    public static (FontFamily Familia, double Tamano, double Alto) De(Letra l) => l switch
    {
        Letra.Portada => (Bold, 46, 54), Letra.Titulo => (Bold, 25, 32), Letra.Cifra => (Bold, 28, 36), Letra.Seccion => (SemiBold, 17, 24), Letra.Fuerte => (SemiBold, 14.5, 21),
        Letra.Menor => (Regular, 13, 19), Letra.Etiqueta => (Medium, 12, 16), _ => (Regular, 14.5, 22),
    };
    public static SolidColorBrush B(Color c, double fuerza = 1) => new(Con(c, fuerza));
    public static Color Con(Color c, double fuerza) => Color.FromArgb((byte)Math.Round(c.A * Math.Clamp(fuerza, 0, 1)), c.R, c.G, c.B);
    public static readonly Color Nada = Color.FromArgb(0, 0, 0, 0);

    public static bool SistemaOscuro { get { var f = Sistema.GetColorValue(UIColorType.Background); return f.R + f.G + f.B < 384; } }

    public static void Poner(Apariencia a, Aspecto? aspecto = null)
    {
        C = (a == Apariencia.Sistema ? SistemaOscuro : a == Apariencia.Oscuro) ? Colores.DeNoche.Con(aspecto?.Oscuro) : Colores.DeDia.Con(aspecto?.Claro);
        Mueve = Sistema.AnimationsEnabled;
        // Los menús, las listas y los campos de Windows toman los colores de aquí.
        var r = Application.Current.Resources;
        void P(Color c, params string[] claves) { foreach (var k in claves) r[k] = B(c); }
        P(C.Campo, "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled", "ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");
        P(C.Linea, "TextControlBorderBrush", "ComboBoxBorderBrush", "MenuFlyoutPresenterBorderBrush", "ComboBoxDropDownBorderBrush", "ToolTipBorderBrush", "MenuFlyoutSeparatorBackground");
        P(Con(C.Acento, .55), "TextControlBorderBrushPointerOver", "ComboBoxBorderBrushPointerOver", "ComboBoxBorderBrushPressed");
        P(C.Acento, "TextControlBorderBrushFocused", "ComboBoxBackgroundBorderBrushFocused");
        P(C.Texto, "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused", "TextControlForegroundDisabled", "ComboBoxForeground", "ComboBoxForegroundFocused", "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ToolTipForeground", "ToolTipForegroundBrush",
            "MenuFlyoutItemForeground", "MenuFlyoutItemForegroundPointerOver", "MenuFlyoutItemForegroundPressed", "CheckBoxForegroundUnchecked", "CheckBoxForegroundUncheckedPointerOver", "CheckBoxForegroundUncheckedPressed", "CheckBoxForegroundChecked", "CheckBoxForegroundCheckedPointerOver", "CheckBoxForegroundCheckedPressed");
        P(C.Suave, "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused", "ComboBoxPlaceHolderForeground", "ComboBoxPlaceHolderForegroundFocusedPressed", "ComboBoxDropDownGlyphForeground", "TextControlButtonForeground");
        P(C.PanelAlto, "MenuFlyoutPresenterBackground", "ComboBoxDropDownBackground", "ToolTipBackground", "ToolTipBackgroundBrush");
        P(Con(C.Relleno, .14), "MenuFlyoutItemBackgroundPointerOver", "MenuFlyoutItemBackgroundPressed", "ComboBoxItemBackgroundPointerOver", "ComboBoxItemBackgroundSelected", "ComboBoxItemBackgroundSelectedPointerOver", "ComboBoxItemBackgroundPressed", "ComboBoxItemBackgroundSelectedPressed");
        P(C.Relleno, "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed", "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed", "ToggleSwitchStrokeOn", "ToggleSwitchStrokeOnPointerOver");
        P(C.SobreRelleno, "CheckBoxCheckGlyphForegroundChecked", "CheckBoxCheckGlyphForegroundCheckedPointerOver", "CheckBoxCheckGlyphForegroundCheckedPressed", "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed");
        r["TextControlBorderThemeThickness"] = new Thickness(1); r["TextControlBorderThemeThicknessFocused"] = new Thickness(1.5);
        r["ControlCornerRadius"] = new CornerRadius(10); r["OverlayCornerRadius"] = new CornerRadius(12);
        r["ContentControlThemeFontFamily"] = Regular;
    }
}
