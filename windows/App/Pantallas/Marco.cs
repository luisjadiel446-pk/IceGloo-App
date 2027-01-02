using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

public enum Ruta { Inicio, Studio, Termux, Grupos, Store, Extensiones, Chat, Conectores, Colaborar, Biblioteca, Novedades, Planes, Ajustes, Admin }

/// <summary>La app una vez dentro: barra lateral, barra de arriba y la sección abierta.</summary>
public sealed partial class Marco : Grid
{
    record Sitio(Ruta Ruta, string Nombre, string Icono, string Detalle, Agregado? Extension = null);
    static readonly Sitio[] Sitios =
    [
        new(Ruta.Inicio, "Inicio", Iconos.Inicio, "Resumen de tu espacio"), new(Ruta.Studio, "Studio", Iconos.Studio, "Edita tus proyectos"), new(Ruta.Termux, "Termux", Iconos.Termux, "Terminal y permisos de las IA"), new(Ruta.Grupos, "Grupos", Iconos.Grupos, "Espacios compartidos y chat"),
        new(Ruta.Store, "Store", Iconos.Store, "Páginas, juegos y programas"), new(Ruta.Extensiones, "Extensiones", Iconos.Pieza, "Agregados para tu IceGloo"), new(Ruta.Chat, "Chat IA", Iconos.Chat, "Habla con tu equipo de IA"), new(Ruta.Conectores, "Conectores", Iconos.Conectores, "Conecta Claude, Gemini y más"), new(Ruta.Colaborar, "Colaborar", Iconos.Colaborar, "Proyectos Team"),
        new(Ruta.Biblioteca, "Biblioteca", Iconos.Biblioteca, "Analíticas, historial y piezas"), new(Ruta.Novedades, "Novedades", Iconos.Novedades, "Qué ha cambiado"), new(Ruta.Planes, "Planes", Iconos.Planes, "Tus créditos y los planes"), new(Ruta.Ajustes, "Ajustes", Iconos.Ajustes, "Cuenta, seguridad y aspecto"), new(Ruta.Admin, "Administración", Iconos.Admin, "Moderación y registro"),
    ];
    const double Alto = 42; static Ruta actual = Ruta.Inicio; static Modelo? de;
    readonly Modelo m; readonly Dato<Ruta> ruta; readonly Dato<bool> estrecho = new(false); readonly Grid hueco = new(); readonly ColumnDefinition lado = new() { Width = new(236) };
    static Marco? puesto;

    public Marco(Modelo m)
    {
        if (de != m || m.Secciones == null) actual = Ruta.Inicio; de = m; this.m = m; puesto = this; ruta = new(actual);
        ColumnDefinitions.Add(lado); ColumnDefinitions.Add(new());
        Children.Add(Lateral());
        var centro = new Grid { RowDefinitions = { new() { Height = new(56) }, new() { Height = GridLength.Auto }, new() } }; centro.Children.Add(Arriba()); var tira = SinConexion(); SetRow(tira, 1); centro.Children.Add(tira); SetRow(hueco, 2); centro.Children.Add(hueco);
        var fondo = Fondo(.85, 0, centro); SetColumn(fondo, 1); Children.Add(fondo);
        SizeChanged += (_, e) => { estrecho.V = e.NewSize.Width < 980; lado.Width = new(estrecho.V ? 68 : 236); };
        var buscar = new KeyboardAccelerator { Key = VirtualKey.K, Modifiers = VirtualKeyModifiers.Control }; buscar.Invoked += (_, e) => { e.Handled = true; if (!Capas.Hay) Buscar(); }; KeyboardAccelerators.Add(buscar); KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        this.CadaTanto(30_000, m.Refrescar); Mostrar(); Loaded += (_, _) => VerFicha();
    }
    /// <summary>Enseña la ficha que pidió un enlace compartido, si ya se ha entrado en la cuenta.</summary>
    public static async void VerFicha()
    {
        if (puesto is not { IsLoaded: true } || de is not { Ficha: { } id, Secciones.Tienda: { } t } m) return;
        m.Ficha = null; Ir(Ruta.Store);
        if (!t.Todas.Any(p => p.Id == id)) await t.Cargar(true);
        if (puesto is not { IsLoaded: true } || m.Secciones?.Tienda != t) return;
        if (t.Todas.Any(p => p.Id == id)) Pantallas.AbrirFicha(t, id); else if (t.Lista) t.Fallo("Esa publicación ya no está en la Store.");
    }
    /// <summary>Quien entra después empieza en Inicio, no donde lo dejó la cuenta anterior.</summary>
    public static void DesdeElPrincipio() { actual = Ruta.Inicio; puesto = null; }
    public static void Ir(Ruta r) { if (puesto is { } p && (r != Ruta.Admin || p.m.Cuenta?.Admin == true)) { if (actual == r && p.hueco.Children.Count > 0) return; actual = r; p.ruta.V = r; p.Mostrar(); } }
    public static void AbrirProyecto(string id) { if (de?.Secciones is not { } s) return; Ir(Ruta.Studio); _ = s.Taller.Abrir(id); }
    public static void AbrirExtension(Agregado e) { if (de is { } m) _ = VentanaExtension.Abrir(m, e.Id); }
    /// <summary>Las secciones que ve esta persona. Las de sus extensiones van junto a «Extensiones».</summary>
    IEnumerable<Sitio> Visibles => Sitios.Where(x => x.Ruta != Ruta.Admin || m.Cuenta?.Admin == true).SelectMany(x => x.Ruta != Ruta.Extensiones ? [x] : (Sitio[])[x, .. (m.Secciones?.Extensiones.ConSeccion ?? []).Select(e => new Sitio(x.Ruta, e.Name, x.Icono, "Extensión pesada", e))]);
    void Abrir(Sitio x) { if (x.Extension is { } e) AbrirExtension(e); else Ir(x.Ruta); }
    Observable[] ConExtensiones(params Observable[] otras) => m.Secciones is { } s ? [.. otras, s.Extensiones] : otras;
    public static void Ver(EnVisor p) => Visor.Abrir(p);

    void Mostrar()
    {
        hueco.Children.Clear(); if (m.Secciones is not { } s) return;
        if (actual == Ruta.Admin && m.Cuenta?.Admin != true) actual = Ruta.Inicio;
        FrameworkElement p = m.SinRed && conRed.Contains(actual) ? EnPagina(Tarjeta(Columna(8, Icono(Iconos.SinRed, 28, C.Acento).AlInicio(), Texto(Sitios.First(x => x.Ruta == actual).Nombre + " necesita conexión", Letra.Fuerte), Texto("Volverá sola cuando tengas internet. Mientras, puedes seguir en Studio, en tus extensiones y en las páginas que ya habías abierto.", color: C.Suave))).Con(t => t.VerticalAlignment = VerticalAlignment.Top)) : actual switch
        {
            Ruta.Studio => new Studio(s.Taller, s.Extensiones, m.Cuenta?.Admin == true, m.Cuenta?.Crea == true), Ruta.Termux => Pantallas.Termux(s.Termux), Ruta.Grupos => Pantallas.Grupos(s.Grupos), Ruta.Store => Pantallas.Store(s.Tienda, s.Extensiones, m.Cuenta?.Admin == true), Ruta.Extensiones => Pantallas.ExtensionesPagina(s.Extensiones, m.Cuenta?.Admin == true, m.Cuenta?.Crea == true), Ruta.Chat => Pantallas.ChatIA(s.Equipo, s.Termux), Ruta.Conectores => Pantallas.Conectores(s.Conectores),
            Ruta.Colaborar => Pantallas.Colaborar(s.Colaborar), Ruta.Biblioteca => Pantallas.Biblioteca(s.Biblioteca), Ruta.Novedades => Pantallas.Novedades(), Ruta.Planes => Pantallas.Planes(m), Ruta.Ajustes => Pantallas.Ajustes(m), Ruta.Admin => Pantallas.Administracion(s.Admin), _ => Pantallas.Inicio(m),
        };
        if (Mueve) { p.Opacity = 0; p.OpacityTransition = new() { Duration = TimeSpan.FromMilliseconds(160) }; p.Loaded += (_, _) => p.Opacity = 1; }
        hueco.Children.Add(p);
    }

    /// <summary>Lo que vive entero en el servidor.</summary>
    static readonly HashSet<Ruta> conRed = [Ruta.Termux, Ruta.Grupos, Ruta.Chat, Ruta.Conectores, Ruta.Colaborar, Ruta.Biblioteca, Ruta.Admin];
    Zona SinConexion()
    {
        var antes = m.SinRed;
        return new(m, () =>
        {
            if (antes != m.SinRed) { antes = m.SinRed; if (conRed.Contains(actual)) Mostrar(); }
            return !m.SinRed ? null : new Border { Background = B(C.Ambar, .12), Padding = new(22, 4, 14, 4), Child = Fila(12, Icono(Iconos.SinRed, 18, C.Ambar), Texto("Sin conexión. Sigue en Studio, en tus extensiones y en las páginas que ya habías abierto.", Letra.Menor).Estira(), Enlace(m.Reconectando ? "Probando…" : "Reintentar", () => _ = m.Reconectar())) };
        });
    }

    FrameworkElement Lateral()
    {
        // La luz se mueve hasta la sección elegida.
        var luz = new Border { Height = Alto - 4, Margin = new(10, 2, 10, 0), VerticalAlignment = VerticalAlignment.Top, CornerRadius = new(10), Background = B(C.Relleno, .13), BorderBrush = B(C.Acento, .45), BorderThickness = new(1) };
        if (Mueve) luz.TranslationTransition = new() { Duration = TimeSpan.FromMilliseconds(240) };
        var lista = new Zona(ConExtensiones(ruta, estrecho, m), () =>
        {
            var visibles = Visibles.ToList(); bool Es(Sitio x) => x.Ruta == ruta.V && x.Extension == null; var i = visibles.FindIndex(Es); luz.Translation = new(0, (float)(Math.Max(0, i) * Alto), 0);
            return Columna(0, visibles.Select(x =>
            {
                var si = Es(x); var color = si ? C.Acento : C.Suave; var cuenta = x.Ruta == Ruta.Termux ? m.Resumen?.Comandos.Length ?? 0 : x.Ruta == Ruta.Grupos ? m.Resumen?.Invitaciones ?? 0 : 0;
                var globo = cuenta == 0 ? null : new Border { Child = Texto(cuenta.ToString(), Letra.Etiqueta, C.SobreRelleno, 1), Background = B(C.Relleno), CornerRadius = new(9), Padding = new(7, 0, 7, 1), VerticalAlignment = VerticalAlignment.Center };
                var dentro = estrecho.V ? (FrameworkElement)new Grid { Children = { Icono(x.Icono, 20, color).AlCentro() } } : Fila(12, Icono(x.Icono, 19, color), Texto(x.Nombre, si ? Letra.Fuerte : Letra.Cuerpo, si ? C.Texto : C.Suave, 1).Estira(), globo).Margen(12, 0, 10);
                var b = Pulsable(dentro, x.Nombre + (cuenta > 0 ? $", {cuenta} pendientes" : ""), () => Abrir(x), encima: Tema.Con(C.Texto, .05)); b.Height = Alto - 4; b.Margin = new(10, 2, 10, 2); b.HorizontalAlignment = HorizontalAlignment.Stretch;
                if (si) AutomationProperties.SetItemStatus(b, "Sección abierta"); if (estrecho.V) ToolTipService.SetToolTip(b, x.Nombre); return b;
            }));
        });
        var cabeza = new Zona(estrecho, () => estrecho.V ? Marca(34).AlCentro() : Fila(11, Marca(34), Columna(0, Texto("IceGloo", Letra.Seccion), Texto("Beta", Letra.Etiqueta, C.Suave))).Margen(18)) { Height = 64 };
        var rollo = Desplazable(new Grid { Children = { luz, lista }, Margin = new(0, 6, 0, 16) }); SetRow(rollo, 1);
        var creditos = new Zona([m, estrecho], () => estrecho.V ? null : Pantallas.CreditosLateral(m)); SetRow(creditos, 2);
        var g = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new(), new() { Height = GridLength.Auto } }, Children = { cabeza, rollo, creditos } }; AutomationProperties.SetLandmarkType(g, AutomationLandmarkType.Navigation);
        return new Border { Child = g, Background = B(C.Panel, C.Oscuro ? .75 : 1), BorderBrush = B(C.Linea), BorderThickness = new(0, 0, 1, 0) };
    }
    FrameworkElement Arriba()
    {
        var titulo = new Zona(ruta, () => Texto(Sitios.First(x => x.Ruta == ruta.V).Nombre, Letra.Seccion, lineas: 1).Margen(32)); var tira = new Border { Child = titulo, Background = B(Nada) }.Estira(); tira.Loaded += (_, _) => Ventana.Arrastre(tira, true);
        var buscar = Pulsable(Caja(Fila(9, Icono(Iconos.Buscar, 16, C.Suave), Texto("Buscar", Letra.Menor, C.Suave, 1).Estira(), Texto("Ctrl K", Letra.Etiqueta, C.Suave, 1)), C.Campo, borde: C.Linea).Con(b => b.Padding = new(12, 0, 10, 0)), "Buscar secciones y proyectos", Buscar); buscar.Height = 36; buscar.Width = 220; buscar.VerticalAlignment = VerticalAlignment.Center;
        var avisos = new Zona(m, () => BotonIcono(Iconos.Aviso, "Avisos", Avisos, m.VersionNueva != null || m.Resumen is { } r && r.Comandos.Length + r.Invitaciones > 0));
        var cara = new Zona(m, () => { var b = Pulsable(Avatar(m.Cuenta?.Nombre, m.Cuenta?.Foto, 32), "Tu cuenta", () => Pantallas.MenuCuenta(m)); b.CornerRadius = new(16); b.VerticalAlignment = VerticalAlignment.Center; ToolTipService.SetToolTip(b, m.Cuenta?.Nombre ?? "Tu cuenta"); return b; });
        return new Border { Child = Fila(10, tira, buscar, avisos, cara).Margen(der: Ventana.Botones + 6), BorderBrush = B(C.Linea), BorderThickness = new(0, 0, 0, 1) };
    }
    /// <summary>Avisos de verdad: versión nueva, comandos que esperan permiso e invitaciones a grupos.</summary>
    void Avisos()
    {
        _ = m.Refrescar();
        Capas.Hoja("Avisos", Iconos.Aviso, cerrar => new Zona(m, () =>
        {
            var nueva = m.VersionNueva is { } v ? Pantallas.AvisoVersion(v) : null;
            var r = m.Resumen; if (r == null || r.Comandos.Length == 0 && r.Invitaciones == 0) return nueva ?? Texto("No tienes nada pendiente.", color: C.Suave);
            return Columna(12, [nueva, .. r.Comandos.Select(x => Tarjeta(Columna(4, Texto($"{x.AuthorName} pide permiso para ejecutar:", Letra.Fuerte), Texto("$ " + Logica.Visible(x.Command), Letra.Menor, C.Suave, 3, mono: true)), true, alPulsar: () => { cerrar(); Ir(Ruta.Termux); })),
                r.Invitaciones == 0 ? null : Tarjeta(Texto(Logica.Contar(r.Invitaciones, "invitación a un grupo", "invitaciones a grupos"), Letra.Fuerte), alPulsar: () => { cerrar(); Ir(Ruta.Grupos); })]);
        }), 460, true);
    }
    void Buscar() => Capas.Hoja("Buscar", Iconos.Buscar, cerrar =>
    {
        var texto = new Dato<string>(""); List<(string Titulo, string Detalle, string Icono, Action Abrir)> salen = [];
        var campo = new Campo(null, pista: "Secciones y proyectos", alTerminar: () => { if (salen.Count > 0) { cerrar(); salen[0].Abrir(); } }, nombre: "Buscar"); campo.Cambia += () => texto.V = campo.Valor.Trim();
        return Columna(10, campo, new Zona([texto, m], () =>
        {
            bool Va(string t) => Logica.ES.CompareInfo.IndexOf(t, texto.V, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
            salen = [.. texto.V == "" ? [] : (m.Resumen?.Proyectos ?? []).Where(p => Va(p.Name)).Take(20).Select(p => (p.Name, "Proyecto", Iconos.Studio, (Action)(() => AbrirProyecto(p.Id)))), .. Visibles.Where(x => (texto.V == "" || Va(x.Nombre) || Va(x.Detalle))).Select(x => (x.Nombre, x.Detalle, x.Icono, (Action)(() => Abrir(x))))];
            if (salen.Count == 0) return Texto($"Nada coincide con «{texto.V}».", color: C.Suave).Margen(4, 8);
            return Columna(2, salen.Select(x => Pulsable(Fila(14, Icono(x.Icono, 20, C.Acento), Columna(0, Texto(x.Titulo, Letra.Fuerte, lineas: 1), Texto(x.Detalle, Letra.Menor, C.Suave, 1)).Estira()).Margen(10, 7, 10, 7), $"{x.Titulo}, {x.Detalle}", () => { cerrar(); x.Abrir(); }).Con(b => b.HorizontalAlignment = HorizontalAlignment.Stretch)));
        }));
    }, 520, true);
}
