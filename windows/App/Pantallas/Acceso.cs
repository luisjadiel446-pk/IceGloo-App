using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

public enum Modo { Portada, Entrar, Registro, Recuperar }

/// <summary>Todo lo que se ve antes de entrar.</summary>
public static class Acceso
{
    /// <summary>Contenido centrado, con el fondo y sitio arriba para mover la ventana.</summary>
    // La rejilla de en medio hace falta: al maximizar, un ScrollViewer no centra lo que tiene un ancho máximo.
    static Grid Centrada(FrameworkElement dentro, double ancho)
    {
        dentro.MaxWidth = ancho; dentro.Margin = new(28, 60, 28, 40); dentro.VerticalAlignment = VerticalAlignment.Center;
        var tira = new Border { Height = 48, VerticalAlignment = VerticalAlignment.Top, Background = B(Nada), Margin = new(0, 0, Ventana.Botones, 0) }; tira.Loaded += (_, _) => Ventana.Arrastre(tira, true);
        return Fondo(.5, .1, new Grid { Children = { Desplazable(new Grid { Children = { dentro } }).Con(s => s.VerticalContentAlignment = VerticalAlignment.Center), tira } });
    }
    static StackPanel AlMedio(double espacio, params IEnumerable<FrameworkElement?> hijos) => Columna(espacio, hijos.Select(h => h?.AlCentro()));

    public static Grid Cargando() => Centrada(AlMedio(22, Marca(76), Girando(26)), 300);
    public static Grid SinRed(Modelo m) => Centrada(AlMedio(10, Icono(Iconos.SinRed, 40, C.Suave), Texto("Sin conexión", Letra.Titulo), Texto("Tu sesión sigue guardada. Revisa internet y vuelve a intentarlo.", color: C.Suave, donde: TextAlignment.Center).Margen(aba: 14), Boton("Reintentar", () => _ = m.Reintentar(), icono: Iconos.Recargar), Enlace("Cerrar sesión", () => _ = m.Salir())), 420);

    public static Grid PideCodigo(Modelo m)
    {
        var tarea = new Marcha(); Campo codigo = null!; string Cifras() => new([.. codigo.Valor.Where(char.IsAsciiDigit)]);
        void Enviar() { if (Cifras().Length == 6) tarea.Lanzar(() => m.ComprobarCodigo(Cifras())); }
        codigo = new Campo("Código", pista: "000000", maximo: 7, alTerminar: Enviar, letra: Letra.Cifra, alCambiar: tarea.Tocar); codigo.Loaded += (_, _) => codigo.Enfocar();
        return Centrada(Tarjeta(Columna(16, Icono(Iconos.Escudo, 34, C.Acento).AlInicio(), Titular("Verificación en dos pasos", "Escribe el código de 6 cifras de tu app de autenticación."), codigo, new Zona(tarea, () => AvisoLinea(tarea.Aviso)),
            new Zona(tarea, () => Boton("Continuar", Enviar, activo: Cifras().Length == 6, ocupado: tarea.Ocupada, ancho: true)), Enlace("Entrar con otra cuenta", () => _ = m.Salir()).AlCentro()), true, 26), 440);
    }

    static Modo ultimo;
    public static Grid Entrada(Modelo m)
    {
        var hueco = new Grid(); var correo = "";
#if MUESTRA
        ultimo = Capturas.Modo;
#endif
        void Poner(Modo modo) { ultimo = modo; hueco.Children.Clear(); hueco.Children.Add(modo == Modo.Portada ? Portada(Poner) : Formulario(m, modo, Poner, () => correo, v => correo = v)); }
        Poner(m.AvisoAcceso != null && ultimo == Modo.Portada ? Modo.Entrar : ultimo);
        void AlCambiar() => hueco.DispatcherQueue.TryEnqueue(() => { if (m.AvisoAcceso != null && ultimo == Modo.Portada) Poner(Modo.Entrar); });
        hueco.Loaded += (_, _) => m.Cambio += AlCambiar; hueco.Unloaded += (_, _) => m.Cambio -= AlCambiar;
        return hueco;
    }
    static Grid Portada(Action<Modo> ir)
    {
        var luz = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) }; luz.GradientStops.Add(new() { Color = C.Relleno, Offset = .2 }); luz.GradientStops.Add(new() { Color = C.Oscuro ? Windows.UI.Color.FromArgb(255, 0x7D, 0xE7, 0xFF) : C.Acento, Offset = .8 });
        var lema = Texto("", Letra.Portada, donde: TextAlignment.Center); lema.Inlines.Add(new Run { Text = "De la idea al proyecto." }); lema.Inlines.Add(new LineBreak()); lema.Inlines.Add(new Run { Text = "Todo en tu IceGloo.", Foreground = luz });
        return Centrada(AlMedio(22, Marca(104), Chapa("IceGloo " + Equipo.Nombre), lema.Margen(arr: 4),
            Texto("Crea páginas y juegos, trabaja con tu equipo y tus IA, y publícalos en la Store.", color: C.Suave, donde: TextAlignment.Center).Con(t => { t.MaxWidth = 460; t.FontSize = 16; t.LineHeight = 25; }),
            Fila(14, Boton("Comenzar gratis", () => ir(Modo.Registro)), Boton("Ya tengo cuenta", () => ir(Modo.Entrar), Tono.Borde)).Margen(arr: 14)), 720);
    }
    static Grid Formulario(Modelo m, Modo modo, Action<Modo> ir, Func<string> leerCorreo, Action<string> ponerCorreo)
    {
        Marcha tarea = new(), google = new(); Campo correo = null!, usuario = null!, clave = null!;
        var mantener = new CheckBox { Content = Texto("Mantener sesión", Letra.Menor), IsChecked = m.Recordar, MinWidth = 0, CornerRadius = new(5), VerticalAlignment = VerticalAlignment.Center }.Nombrar("Mantener sesión");
        void Enviar()
        {
            google.Aviso = null; tarea.Lanzar(() => modo switch { Modo.Registro => m.Registrar(correo.Valor, usuario.Valor.Trim().ToLowerInvariant(), clave.Valor), Modo.Recuperar => m.Recuperar(correo.Valor), _ => m.Entrar(correo.Valor, clave.Valor, mantener.IsChecked == true) });
        }
        correo = new Campo("Correo electrónico", leerCorreo(), "nombre@correo.com", alTerminar: Enviar); correo.Cambia += () => ponerCorreo(correo.Valor); correo.Loaded += (_, _) => correo.Enfocar();
        usuario = new Campo("Nombre de usuario", pista: "ana_01", maximo: 20, alTerminar: Enviar);
        var fuerza = new Dato<int>(0); clave = new Campo("Contraseña", pista: modo == Modo.Registro ? "12 caracteres o más" : "", clave: true, alTerminar: Enviar, alCambiar: () => fuerza.V = Logica.FuerzaClave(clave.Valor));
        return Centrada(Tarjeta(Columna(14,
            AlMedio(8, Marca(58), Texto(modo switch { Modo.Registro => "Crea tu cuenta", Modo.Recuperar => "Recupera tu acceso", _ => "Bienvenido a IceGloo" }, Letra.Titulo, donde: TextAlignment.Center),
                Texto(modo switch { Modo.Registro => "Empieza gratis con tu correo", Modo.Recuperar => "Te enviaremos un enlace para cambiar la contraseña", _ => "Inicia sesión para entrar en tu espacio" }, Letra.Menor, C.Suave, donde: TextAlignment.Center)).Margen(aba: 8),
            modo == Modo.Recuperar ? null : Columna(14, new Zona(google, () => Boton("Continuar con Google", () =>
                {
                    tarea.Aviso = null; google.Lanzar(() => m.EntrarConGoogle(mantener.IsChecked == true, u => { Equipo.RegistrarEnlace(); return Task.FromResult(Equipo.Abrir(u)); }));
                }, Tono.Borde, ocupado: google.Ocupada, dibujo: Google(18), ancho: true)), Fila(10, Raya().Estira(), Texto("o con tu correo", Letra.Menor, C.Suave), Raya().Estira())),
            correo, modo == Modo.Registro ? usuario : null, modo == Modo.Recuperar ? null : clave,
            modo == Modo.Registro ? new Zona(fuerza, () => Fuerza(fuerza.V)) : null,
            modo == Modo.Entrar ? Fila(0, mantener, new Border().Estira(), Enlace("¿La olvidaste?", () => ir(Modo.Recuperar))) : null,
            new Zona([tarea, google, m], () => AvisoLinea(tarea.Aviso ?? google.Aviso ?? m.AvisoAcceso)),
            new Zona(tarea, () => Boton(modo switch { Modo.Registro => "Crear cuenta", Modo.Recuperar => "Enviar enlace", _ => "Entrar a mi espacio" }, Enviar, ocupado: tarea.Ocupada, ancho: true)),
            modo == Modo.Entrar ? Fila(0, Texto("¿No tienes cuenta?", Letra.Menor, C.Suave), Enlace("Regístrate", () => ir(Modo.Registro))).AlCentro() : Enlace(modo == Modo.Registro ? "Ya tengo cuenta" : "Volver a entrar", () => ir(Modo.Entrar)).AlCentro()
        ), relleno: 28), 460);
    }
    public static FrameworkElement Fuerza(int nivel)
    {
        var color = nivel <= 1 ? C.Peligro : nivel == 2 ? C.Ambar : C.Verde; var g = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < 5; i++) { g.ColumnDefinitions.Add(new()); var b = Barra(i < nivel ? 1 : 0, color); Grid.SetColumn(b, i); g.Children.Add(b); }
        return Fila(10, g.Estira(), Texto(Logica.NombreFuerza(nivel), Letra.Etiqueta, color, donde: TextAlignment.Right).Con(t => t.MinWidth = 70));
    }
}
