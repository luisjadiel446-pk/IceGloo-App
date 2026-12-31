using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Extensiones: la lista, la ficha de cada una y su sección abierta.</summary>
public static partial class Pantallas
{
    public static FrameworkElement ExtensionesPagina(Extensiones x, bool admin)
    {
        // La página abierta no se vuelve a crear mientras sea la misma.
        var g = new Grid(); Visor? visor = null; EnVisor? puesta = null; var hecho = false;
        void Poner()
        {
            var ahora = x.Abierta?.Pagina; if (hecho && ReferenceEquals(ahora, puesta)) return;
            hecho = true; puesta = ahora; visor?.Cerrar(); visor = null; g.Children.Clear(); g.Children.Add(ahora == null ? ListaExtensiones(x, admin) : visor = new Visor(ahora));
        }
        void Cambio() => g.DispatcherQueue.TryEnqueue(() => { if (g.IsLoaded) Poner(); });
        g.Loaded += (_, _) => { x.Cambio -= Cambio; x.Cambio += Cambio; Poner(); };
        g.Unloaded += (_, _) => { x.Cambio -= Cambio; visor?.Cerrar(); visor = null; g.Children.Clear(); hecho = false; };
        return g;
    }
    static FrameworkElement ListaExtensiones(Extensiones x, bool admin) => Pagina(x, "Extensiones", "Agregados que cambian o amplían tu IceGloo.", () =>
    [
        x.Probando == null ? null : Tarjeta(Fila(12, Texto("Estás probando un aspecto", Letra.Fuerte).Estira(), Boton("Dejar de probar", () => x.Probando = null, Tono.Borde)), true),
        x.Agregadas.Length == 0 ? Vacio(Iconos.Pieza, "Todavía no has agregado ninguna", "Búscalas en la Store, en «Extensiones».", Boton("Ver la Store", () => Marco.Ir(Ruta.Store), icono: Iconos.Store)) : EnBaldosas(330, x.Agregadas.Select(e => FichaExtension(x, e, admin)), 3),
        .. !admin ? Array.Empty<UIElement?>() :
        [
            Fila(12, Columna(2, Rotulo("Administración", Iconos.Admin), Texto("Crea la extensión, pruébala en Studio y publícala desde su menú.", Letra.Menor, C.Suave)).Estira(), Boton("Crear extensión", () => CrearExtension(x), Tono.Borde, Iconos.Nuevo, ocupado: x.Ocupado)).Margen(arr: 14),
            EnBaldosas(330, x.Todas.Except(x.Agregadas).Select(e => FichaExtension(x, e, admin)), 3),
        ],
    ]);
    static void CrearExtension(Extensiones x)
    {
        x.Aviso = null;
        Capas.Hoja("Crear extensión", Iconos.Pieza, cerrar => Columna(12, [Texto("Elige por dónde empezar. Se crea un proyecto en Studio con un ejemplo que ya funciona.", color: C.Suave), new Zona(x, () => AvisoLinea(x.Aviso)),
            .. Extensible.Plantillas.Select(p => Tarjeta(Columna(2, Texto(p.Nombre, Letra.Fuerte), Texto(p.Detalle, Letra.Menor, C.Suave)), alPulsar: () => _ = x.Crear(p.Carpeta, id => { cerrar(); Marco.AbrirProyecto(id); }), nombre: p.Nombre))]));
    }
    static string TipoExtension(Agregado e) => "Extensión · " + (e.Section != null && e.Theme != null ? "Sección y aspecto" : e.Section != null ? "Sección" : "Aspecto");
    /// <summary>El icono de un aspecto son sus propios colores.</summary>
    static FrameworkElement IconoExtension(Agregado e, double tamano)
    {
        var a = Extensible.AspectoOnada(e.Theme); var p = C.Oscuro ? a?.Oscuro ?? a?.Claro : a?.Claro ?? a?.Oscuro; var c = C.Con(p);
        var luz = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) }; luz.GradientStops.Add(new() { Color = p == null ? Tema.Con(C.Morado, .35) : c.PanelAlto, Offset = 0 }); luz.GradientStops.Add(new() { Color = p == null ? Tema.Con(C.Relleno, .3) : c.Relleno, Offset = 1 });
        return new Border { Width = tamano, Height = tamano, VerticalAlignment = VerticalAlignment.Center, Background = luz, CornerRadius = new(14), Child = Icono(Iconos.Pieza, tamano * .45, c.Texto).AlCentro() };
    }
    static FrameworkElement? ChapaExtension(Extensiones x, Agregado e) => !e.Published ? Chapa("Retirada", C.Peligro) : !x.Puestas.ContainsKey(e.Id) ? null : x.Faltan(e).Length > 0 ? Chapa("Permiso nuevo", C.Ambar) : x.Usado == e.Id ? Chapa("En uso", C.Verde) : Chapa("Agregada");
    static FrameworkElement FichaExtension(Extensiones x, Agregado e, bool admin) => Tarjeta(Fila(14, IconoExtension(e, 58), Columna(3, Texto(e.Name, Letra.Fuerte, lineas: 1), e.Description == "" ? null : Texto(e.Description, Letra.Menor, C.Suave, 2), Texto(TipoExtension(e), Letra.Etiqueta, C.Suave, 1)).Estira(), ChapaExtension(x, e)),
        alPulsar: () => { x.Aviso = null; Capas.Hoja("Extensión", null, cerrar => new Zona(x, () => x.Todas.FirstOrDefault(y => y.Id == e.Id) is { } z ? DetalleExtension(x, z, admin, cerrar) : null), 520, true); }, nombre: $"{e.Name}, extensión");

    /// <summary>La ficha: qué puede ver y qué se puede hacer con ella.</summary>
    static FrameworkElement DetalleExtension(Extensiones x, Agregado e, bool admin, Action cerrar)
    {
        var puesta = x.Puestas.ContainsKey(e.Id); var faltan = x.Faltan(e); var lista = puesta && faltan.Length == 0;
        static FrameworkElement Linea(string icono, string texto, Windows.UI.Color? color = null) => Fila(10, Icono(icono, 17, color ?? C.Acento).Con(i => i.VerticalAlignment = VerticalAlignment.Top), Texto(texto, Letra.Menor, C.Suave).Estira());
        return Columna(14, Fila(16, IconoExtension(e, 76), Columna(4, Texto(e.Name, Letra.Titulo), Texto(TipoExtension(e) + (e.Version == "" ? "" : " · versión " + e.Version), Letra.Menor, C.Suave)).Estira()),
            e.Description == "" ? null : Texto(e.Description, seleccionable: true), AvisoLinea(x.Aviso),
            e.Section == null ? null : Columna(8, [Texto(puesta && !lista ? "Ahora pide ver algo más" : "Podrá ver, sin cambiar nada", Letra.Fuerte), e.Permissions.Length == 0 ? Linea(Iconos.Escudo, "Nada de tu cuenta.") : null,
                .. e.Permissions.Select(p => Linea(Iconos.Ojo, Extensible.Permisos.FirstOrDefault(y => y.Clave == p).Detalle ?? p, puesta && faltan.Contains(p) ? C.Ambar : null)),
                Linea(Iconos.Web, "Puede conectarse a internet: lo que ve podría salir de IceGloo.", C.Ambar), Linea(Iconos.Grupos, "Lo que publiques en su parte común lo ven sus demás usuarios, con tu nombre de usuario.", C.Suave)]),
            !e.Published ? null : !lista ? Boton(puesta ? "Permitir y continuar" : "Agregar", () => _ = x.Agregar(e), icono: Iconos.Nuevo, ocupado: x.Ocupado, ancho: true) : e.Section != null ? Boton("Abrir", () => { cerrar(); Marco.AbrirExtension(e); }, icono: Iconos.Jugar, ocupado: x.Ocupado, ancho: true) : null,
            e.Published && puesta && e.Theme != null ? Interruptor(x.Usado == e.Id, "Usar su aspecto", "Solo en este PC", si => x.UsarAspecto(e, si)) : null,
            !puesta ? null : Boton("Quitar", () => Capas.Preguntar($"¿Quitar «{e.Name}»?", e.Section != null ? "Se borra lo que hayas guardado en ella. Podrás volver a agregarla." : "Podrás volver a agregarla.", "Quitar", () => _ = x.Quitar(e)), Tono.Peligro, Iconos.Borrar, ancho: true),
            !admin || !e.Published ? null : Boton("Retirar para todos", () => Capas.Preguntar($"¿Retirar «{e.Name}»?", "Deja de verse en la Store y de funcionar para todos. Vuelve al publicarla otra vez desde Studio.", "Retirar", () => _ = x.Retirar(e)), Tono.Peligro, Iconos.Retirar, ancho: true));
    }
}
