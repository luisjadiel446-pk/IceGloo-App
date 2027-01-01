using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Extensiones: la lista, la ficha de cada una y su sección abierta.</summary>
public static partial class Pantallas
{
    /// <summary>Los paneles que las extensiones ligeras ponen en Inicio. No se vuelven a crear mientras sean los mismos.</summary>
    static FrameworkElement Paneles(Extensiones x)
    {
        var g = new StackPanel { Spacing = 16 }; var vistas = new List<Visor>(); string? puestos = null;
        void Limpiar() { foreach (var v in vistas) v.Cerrar(); vistas.Clear(); g.Children.Clear(); }
        async void Llenar(Agregado e, Border hueco)
        {
            try { var p = await x.Pagina(e, e.Panel!); if (!hueco.IsLoaded) return; var v = new Visor(p); vistas.Add(v); hueco.Child = v; }
            catch (Exception falla) { hueco.Child = Texto(Seccion.Explicar(falla), Letra.Menor, C.Suave).AlCentro(); }
        }
        void Poner()
        {
            var ahora = string.Join("\n", x.ConPanel.Select(e => $"{e.Id} {e.Revision}")); if (ahora == puestos) return; puestos = ahora; Limpiar(); g.Visibility = ahora == "" ? Visibility.Collapsed : Visibility.Visible;
            foreach (var e in x.ConPanel)
            {
                var hueco = new Border { Height = e.PanelHeight, CornerRadius = new(0, 0, 12, 12), Child = Girando(20).AlCentro() };
                hueco.Loaded += (_, _) => { if (hueco.Child is not Visor) Llenar(e, hueco); };
                g.Children.Add(Tarjeta(Columna(0, Fila(10, IconoExtension(e, 24), Texto(e.Name, Letra.Menor, C.Suave, 1).Estira()).Margen(14, 10, 14, 8), hueco), relleno: 0));
            }
        }
        void Cambio() => g.DispatcherQueue.TryEnqueue(() => { if (g.IsLoaded) Poner(); });
        g.Loaded += (_, _) => { x.Cambio -= Cambio; x.Cambio += Cambio; Poner(); }; g.Unloaded += (_, _) => { x.Cambio -= Cambio; Limpiar(); puestos = null; };
        return g;
    }
    public static FrameworkElement ExtensionesPagina(Extensiones x, bool admin, bool crea) { if (crea) _ = x.CargarEnvios(); return ListaExtensiones(x, admin, crea); }
    static FrameworkElement ListaExtensiones(Extensiones x, bool admin, bool crea) => Pagina(x, "Extensiones", "Agregados que cambian o amplían tu IceGloo.", () =>
    [
        x.Probando == null ? null : Tarjeta(Fila(12, Texto("Estás probando un aspecto", Letra.Fuerte).Estira(), Boton("Dejar de probar", () => x.Probando = null, Tono.Borde)), true),
        x.Agregadas.Length == 0 ? Vacio(Iconos.Pieza, "Todavía no has agregado ninguna", "Búscalas en la Store, en «Extensiones».", Boton("Ver la Store", () => Marco.Ir(Ruta.Store), icono: Iconos.Store)) : null,
        .. new[] { false, true }.Where(pesada => x.Agregadas.Any(e => e.Pesada == pesada)).SelectMany(pesada => new UIElement[] { Columna(2, Rotulo(pesada ? "Pesadas" : "Ligeras"), Texto(pesada ? "Programas completos: se abren en su ventana y pueden tener su propio icono." : "Cambian o amplían IceGloo.", Letra.Menor, C.Suave)).Margen(arr: 4), EnBaldosas(330, x.Agregadas.Where(e => e.Pesada == pesada).Select(e => FichaExtension(x, e, admin)), 3) }),
        .. !crea ? Array.Empty<UIElement?>() :
        [
            Fila(12, Columna(2, Rotulo("Desarrollo", Iconos.Studio), Texto(admin ? "Crea la extensión, pruébala en Studio y publícala desde su menú." : "Crea la extensión, pruébala en Studio y mándala a revisar desde su menú.", Letra.Menor, C.Suave)).Estira(), Boton("Crear extensión", () => CrearExtension(x), Tono.Borde, Iconos.Nuevo, ocupado: x.Ocupado)).Margen(arr: 14),
            x.Envios.Length == 0 ? null : EnBaldosas(330, x.Envios.Select(e => Tarjeta(Columna(4, Fila(10, Texto(e.Name, Letra.Fuerte, lineas: 1).Estira(), e.Status == "rechazado" ? Chapa("Rechazada", C.Peligro) : Chapa("En revisión", C.Ambar)),
                Texto(e.Status != "rechazado" ? "Saldrá en la Store cuando administración la apruebe." : e.Note == "" ? "Cámbiala en Studio y vuelve a mandarla." : "Motivo: " + e.Note, Letra.Menor, C.Suave)))), 3),
            EnBaldosas(330, x.Todas.Except(x.Agregadas).Where(e => admin || e.OwnerId == x.Yo).Select(e => FichaExtension(x, e, admin)), 3),
        ],
    ]);
    static void CrearExtension(Extensiones x)
    {
        x.Aviso = null;
        Capas.Hoja("Crear extensión", Iconos.Pieza, cerrar => Columna(12, [Texto("Elige por dónde empezar. Se crea un proyecto en Studio con un ejemplo que ya funciona.", color: C.Suave), new Zona(x, () => AvisoLinea(x.Aviso)),
            .. Extensible.Plantillas.Select(p => Tarjeta(Columna(2, Texto(p.Nombre, Letra.Fuerte), Texto(p.Detalle, Letra.Menor, C.Suave)), alPulsar: () => _ = x.Crear(p.Carpeta, id => { cerrar(); Marco.AbrirProyecto(id); }), nombre: p.Nombre))]));
    }
    static string TipoExtension(Agregado e) => e.Pesada ? "Extensión pesada" : "Extensión ligera: " + string.Join(", ", new[] { e.Theme != null ? "aspecto" : null, e.Panel != null ? "panel en Inicio" : null, e.Tool != null ? "herramienta de Studio" : null }.Where(t => t != null));
    static async void Dibujar(Microsoft.UI.Xaml.Media.Imaging.BitmapImage i, string datos) { try { using var s = new MemoryStream(Convert.FromBase64String(datos[(datos.IndexOf(',') + 1)..])).AsRandomAccessStream(); await i.SetSourceAsync(s); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException or FormatException) { } }
    /// <summary>El icono que trae la extensión. El de un aspecto son sus propios colores.</summary>
    static FrameworkElement IconoExtension(Agregado e, double tamano)
    {
        if (e.Icon is { } datos) { var i = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage { DecodePixelWidth = (int)(tamano * 2) }; Dibujar(i, datos); return new Border { Width = tamano, Height = tamano, VerticalAlignment = VerticalAlignment.Center, CornerRadius = new(tamano < 40 ? 6 : 14), Background = new ImageBrush { ImageSource = i, Stretch = Stretch.UniformToFill } }; }
        var a = Extensible.AspectoOnada(e.Theme); var p = C.Oscuro ? a?.Oscuro ?? a?.Claro : a?.Claro ?? a?.Oscuro; var c = C.Con(p);
        var luz = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) }; luz.GradientStops.Add(new() { Color = p == null ? Tema.Con(C.Morado, .35) : c.PanelAlto, Offset = 0 }); luz.GradientStops.Add(new() { Color = p == null ? Tema.Con(C.Relleno, .3) : c.Relleno, Offset = 1 });
        return new Border { Width = tamano, Height = tamano, VerticalAlignment = VerticalAlignment.Center, Background = luz, CornerRadius = new(tamano < 40 ? 6 : 14), Child = Icono(Iconos.Pieza, tamano * .45, c.Texto).AlCentro() };
    }
    static FrameworkElement? ChapaExtension(Extensiones x, Agregado e) => !e.Published ? Chapa("Retirada", C.Peligro) : !x.Puestas.ContainsKey(e.Id) ? null : x.Faltan(e).Length > 0 ? Chapa("Permiso nuevo", C.Ambar) : x.Usado == e.Id ? Chapa("En uso", C.Verde) : Chapa("Agregada");
    static FrameworkElement FichaExtension(Extensiones x, Agregado e, bool admin) => Tarjeta(Fila(14, IconoExtension(e, 58), Columna(3, Texto(e.Name, Letra.Fuerte, lineas: 1), e.Description == "" ? null : Texto(e.Description, Letra.Menor, C.Suave, 2), Texto(TipoExtension(e), Letra.Etiqueta, C.Suave, 1)).Estira(), ChapaExtension(x, e)),
        alPulsar: () => { x.Aviso = null; Capas.Hoja("Extensión", null, cerrar => new Zona(x, () => x.Todas.FirstOrDefault(y => y.Id == e.Id) is { } z ? DetalleExtension(x, z, admin, cerrar) : null), 520, true); }, nombre: $"{e.Name}, extensión");

    /// <summary>La ficha: qué puede ver y qué se puede hacer con ella.</summary>
    static FrameworkElement DetalleExtension(Extensiones x, Agregado e, bool admin, Action cerrar)
    {
        var puesta = x.Puestas.ContainsKey(e.Id); var faltan = x.Faltan(e); var lista = puesta && faltan.Length == 0;
        static FrameworkElement Linea(string icono, string texto, Windows.UI.Color? color = null) => Fila(10, Icono(icono, 17, color ?? C.Acento).Con(i => i.VerticalAlignment = VerticalAlignment.Top), Texto(texto, Letra.Menor, C.Suave).Estira());
        var internet = e.Permissions.Where(Extensible.EsInternet).ToArray(); var cuenta = e.Permissions.Except(internet).ToArray(); var corre = e.Section != null || e.Panel != null || e.Tool != null;
        async void Bajar() { x.Aviso = null; var bien = await EnEscritorio.Crear(e, x.Yo); x.Aviso = bien ? new($"Listo: «{e.Name}» está en el escritorio y en el menú Inicio.") : new("No se ha podido crear el icono.", true); }
        return Columna(14, Fila(16, IconoExtension(e, 76), Columna(4, Texto(e.Name, Letra.Titulo), Texto(TipoExtension(e) + (e.Version == "" ? "" : " · versión " + e.Version), Letra.Menor, C.Suave)).Estira()),
            e.Description == "" ? null : Texto(e.Description, seleccionable: true), AvisoLinea(x.Aviso),
            !corre ? null : Columna(8, [Texto(puesta && !lista ? "Ahora pide algo más" : e.Pesada ? "Te pedirá permiso para ver" : "Podrá ver, sin cambiar nada", Letra.Fuerte), cuenta.Length == 0 ? Linea(Iconos.Escudo, "Nada de tu cuenta.") : null,
                // Una pesada pregunta al usarla; aquí se puede cambiar de idea.
                .. cuenta.Select(p => e.Pesada && lista ? Interruptor(x.Puestas[e.Id].Contains(p), char.ToUpper(p[0]) + p[1..], Extensible.Detalle(p), si => _ = x.Permitir(e, p, si)) : Linea(Iconos.Ojo, Extensible.Detalle(p), puesta && faltan.Contains(p) ? C.Ambar : null)),
                .. internet.Select(p => Linea(Iconos.Web, Extensible.Detalle(p), puesta && faltan.Contains(p) ? C.Ambar : null)),
                internet.Length == 0 ? Linea(Iconos.SinRed, "No se conecta a internet.", C.Suave) : cuenta.Length == 0 ? null : Linea(Iconos.Alerta, "Lo que le dejes ver podría salir de IceGloo hacia esos sitios.", C.Ambar),
                e.Pesada ? Linea(Iconos.Persona, "Puede ofrecerte registrarte con tu cuenta. Nunca recibe tu correo ni tu contraseña.", C.Suave) : null, Linea(Iconos.Grupos, "Lo que publiques en su parte común lo ven sus demás usuarios, con tu nombre de usuario.", C.Suave)]),
            !e.Published ? null : !lista ? Boton(puesta ? "Permitir y continuar" : "Agregar", () => _ = x.Agregar(e), icono: Iconos.Nuevo, ocupado: x.Ocupado, ancho: true) : e.Section != null ? Boton("Abrir", () => { cerrar(); Marco.AbrirExtension(e); }, icono: Iconos.Jugar, ocupado: x.Ocupado, ancho: true) : null,
            !lista || !e.Published || e.Section == null ? null : Boton("Descargar como programa", Bajar, Tono.Borde, Iconos.Descargar, ancho: true),
            lista && e.Panel != null ? Linea(Iconos.Inicio, "Su panel está en Inicio.", C.Suave) : null, lista && e.Tool != null ? Linea(Iconos.Studio, "Ábrela desde el menú de un proyecto de Studio.", C.Suave) : null,
            e.Published && puesta && e.Theme != null ? Interruptor(x.Usado == e.Id, "Usar su aspecto", "Solo en este PC", si => x.UsarAspecto(e, si)) : null,
            !puesta ? null : Boton("Quitar", () => Capas.Preguntar($"¿Quitar «{e.Name}»?", corre ? "Se borra lo que hayas guardado en ella. Podrás volver a agregarla." : "Podrás volver a agregarla.", "Quitar", () => _ = x.Quitar(e)), Tono.Peligro, Iconos.Borrar, ancho: true),
            !(admin || e.OwnerId == x.Yo) || !e.Published ? null : Boton("Retirar para todos", () => Capas.Preguntar($"¿Retirar «{e.Name}»?", "Deja de verse en la Store y de funcionar para todos. Vuelve al publicarla otra vez desde Studio.", "Retirar", () => _ = x.Retirar(e)), Tono.Peligro, Iconos.Retirar, ancho: true));
    }
}
