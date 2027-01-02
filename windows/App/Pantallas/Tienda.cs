using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Store y Biblioteca.</summary>
public static partial class Pantallas
{
    public static FrameworkElement ElegirIcono(Dato<byte[]?> icono, Action alFallar)
    {
        async void Elegir() { var (si, datos) = await Equipo.ElegirImagen(true); if (!si) return; if (datos == null) alFallar(); else icono.V = datos; }
        return new Zona(icono, () => Boton(icono.V != null ? "Icono elegido. Cambiar" : "Elegir icono (opcional)", Elegir, Tono.Borde, icono.V != null ? Iconos.Bien : Iconos.Subir, ancho: true));
    }
    /// <summary>Los datos de una publicación. Con app se quita lo que solo sirve para páginas.</summary>
    public static FrameworkElement FormularioStore(Publicacion? anterior, string nombre, bool app, Seccion s, Action<Ficha, byte[]?> enviar, bool conIcono = true)
    {
        var categoria = anterior?.Category ?? "web"; var orientacion = anterior?.Orientation ?? "any"; var completa = anterior?.Fullscreen == true; var icono = new Dato<byte[]?>(null); var fallo = new Dato<string?>(null);
        Campo titulo = new("Nombre", nombre[..Math.Min(60, nombre.Length)], maximo: 60), descripcion = new("Descripción", anterior?.Description ?? "", "Qué hace y para quién es", lineas: 3, maximo: 1000), version = new("Versión", anterior?.Version ?? "", "1.0", maximo: 20);
        void Enviar() { if (titulo.Valor.Trim() == "") { fallo.V = "Escribe un nombre."; return; } fallo.V = null; enviar(new(titulo.Valor.Trim(), descripcion.Valor.Trim(), categoria, version.Valor.Trim(), orientacion, completa), icono.V); }
        return Columna(14, titulo, descripcion, app ? null : EnBaldosas(180, [Elegir("Tipo", [("web", "Página"), ("juego", "Juego")], categoria, v => categoria = v), Elegir("Orientación en el móvil", [("any", "La del móvil"), ("portrait", "Vertical"), ("landscape", "Horizontal")], orientacion, v => orientacion = v)], 2),
            app ? null : Interruptor(completa, "Pantalla completa", "Oculta las barras del móvil y de la ventana", v => completa = v), version, conIcono ? ElegirIcono(icono, () => fallo.V = "No se pudo leer esa imagen.") : null,
            app ? Texto("Los APK y programas los revisa administración antes de aparecer en la Store.", Letra.Menor, C.Suave) : null, new Zona([s, fallo], () => AvisoLinea(fallo.V != null ? new(fallo.V, true) : s.Aviso is { Error: true } a ? a : null)),
            Texto("Gasta 5 créditos y 2 más por cada MB.", Letra.Menor, C.Suave), new Zona(s, () => Boton(anterior != null ? "Actualizar" : app ? "Enviar a revisión" : "Publicar", Enviar, ocupado: s.Ocupado, ancho: true)));
    }
    static readonly (string? Clave, string Nombre)[] Apartados = [(null, "Todos"), ("web", "Páginas"), ("juego", "Juegos"), ("windows", "Windows"), ("apk", "APK"), ("extensiones", "Extensiones"), ("mias", "Mías")];
    static string IconoTipo(string categoria) => categoria switch { "juego" => Iconos.Juego, "apk" => Iconos.Paquete, "windows" => Iconos.Portatil, _ => Iconos.Web };
    static FrameworkElement? ChapaRevision(Publicacion p) => p.Review switch { "pendiente" => Chapa("En revisión", C.Ambar), "rechazado" => Chapa("Rechazado", C.Peligro), _ => null };
    static FrameworkElement IconoApp(Publicacion p, string? imagen, double tamano)
    {
        var luz = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) }; luz.GradientStops.Add(new() { Color = Tema.Con(C.Relleno, .35), Offset = 0 }); luz.GradientStops.Add(new() { Color = Tema.Con(C.Morado, .3), Offset = 1 });
        var g = new Grid { Width = tamano, Height = tamano, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Background = luz, CornerRadius = new(14), Child = Icono(IconoTipo(p.Category), tamano * .45).AlCentro() } } };
        if (imagen != null) g.Children.Add(new Border { CornerRadius = new(14), Background = new ImageBrush { ImageSource = new BitmapImage(new(imagen)) { DecodePixelWidth = (int)(tamano * 2) }, Stretch = Stretch.UniformToFill } });
        return g;
    }
    static void Usar(Tienda t, Publicacion p) { if (Logica.EsDescarga(p.Category)) Equipo.Abrir(t.EnlaceDescarga(p)); else _ = t.Abrir(p, Marco.Ver); }
    public static void AbrirFicha(Tienda t, string id) => Capas.Hoja("Ficha", null, cerrar => new Zona(t, () => t.Todas.FirstOrDefault(p => p.Id == id) is { } p ? DetalleStore(t, p, () => Usar(t, p), cerrar) : null), 520, true);
    public static FrameworkElement Store(Tienda t, Extensiones x, bool admin)
    {
        _ = x.Cargar(x.Lista);
        var apartado = new Dato<int>(0); var clase = new Dato<int>(0); var texto = new Dato<string>(""); var busca = new Campo(null, pista: "Buscar en la Store", nombre: "Buscar en la Store"); busca.Cambia += () => texto.V = busca.Valor.Trim();
        async void Subir()
        {
            if (await Equipo.ElegirArchivo(".exe", ".apk") is not { } ruta) return; var nombre = System.IO.Path.GetFileName(ruta);
            if (System.IO.Path.GetExtension(nombre).ToLowerInvariant() is not (".exe" or ".apk") || await Equipo.Leer(ruta, 50 * 1024 * 1024) is not { } datos) { t.Fallo("Elige un archivo .exe o .apk de 50 MB como máximo."); return; }
            t.Aviso = null; Capas.Hoja("Publicar una app", Iconos.Paquete, cerrar => FormularioStore(null, System.IO.Path.GetFileNameWithoutExtension(nombre), true, t, (ficha, icono) => _ = t.SubirApp(nombre, datos, ficha, icono, cerrar)));
        }
        return Pagina(t, "Store", "Páginas, juegos y apps de la comunidad.", () => [new Zona([apartado, clase, texto, x], () =>
        {
            var filtro = Apartados[apartado.V].Clave; var vistas = t.Todas.Where(p => (filtro == null || (filtro == "mias" ? p.OwnerId == t.Yo : p.Category == filtro)) && $"{p.Title} {p.Description}".Contains(texto.V, StringComparison.CurrentCultureIgnoreCase)).ToList();
            var extensiones = filtro is null or "extensiones" ? x.Todas.Where(e => e.Published && (filtro == null || clase.V == 0 || e.Pesada == (clase.V == 2)) && $"{e.Name} {e.Description}".Contains(texto.V, StringComparison.CurrentCultureIgnoreCase)).ToList() : [];
            if (filtro == "extensiones" && x.Aviso is { Error: true }) return AvisoLinea(x.Aviso);
            if (vistas.Count == 0 && extensiones.Count == 0) return Vacio(Iconos.Store, texto.V == "" ? "Aún no hay nada aquí" : $"Nada coincide con «{texto.V}»", texto.V == "" ? filtro == "extensiones" ? "Las crean los desarrolladores de IceGloo. Vuelve pronto." : "Publica tu proyecto desde Studio." : "Prueba con otra palabra.");
            return EnBaldosas(330, extensiones.Select(e => FichaExtension(x, e, admin)).Concat<UIElement>(vistas.Select(p =>
            {
                var boton = p.Review != "aprobado" ? ChapaRevision(p) : BotonIcono(Logica.EsDescarga(p.Category) ? Iconos.Descargar : Iconos.Jugar, (Logica.EsDescarga(p.Category) ? "Descargar " : "Abrir ") + p.Title, () => Usar(t, p), color: C.Acento).Con(b => b.Background = B(C.Relleno, .16));
                var ficha = Tarjeta(Fila(14, IconoApp(p, t.Imagen(p), 58), Columna(3, Texto(p.Title, Letra.Fuerte, lineas: 1), p.Description == "" ? null : Texto(p.Description, Letra.Menor, C.Suave, 2), Texto($"{Logica.Tipo(p.Category)} · {Logica.NotaMedia(p)} · {Logica.Numero(p.Downloads)} usos", Letra.Etiqueta, C.Suave, 1)).Estira(), new Border { Width = p.Review == "aprobado" ? 40 : 88 }), alPulsar: () => AbrirFicha(t, p.Id), nombre: $"{p.Title}, {Logica.Tipo(p.Category)}");
                // El botón va encima y no dentro: un botón dentro de otro no se puede usar con el teclado.
                if (boton != null) { boton.HorizontalAlignment = HorizontalAlignment.Right; boton.VerticalAlignment = VerticalAlignment.Center; boton.Margin = new(0, 0, 16, 0); }
                return new Grid { Children = { ficha, boton ?? new Border() } };
            })), 3);
        })], Columna(12, Fila(12, busca.Estira(), Boton("Publicar una app", Subir, Tono.Borde, Iconos.Subir)), new Zona(apartado, () => Filtros([.. Apartados.Select(a => a.Nombre)], apartado.V, i => apartado.V = i)),
            new Zona([apartado, clase], () => Apartados[apartado.V].Clave != "extensiones" ? null : Filtros(["Todas", "Ligeras", "Pesadas"], clase.V, i => clase.V = i))));
    }
    static FrameworkElement DetalleStore(Tienda t, Publicacion p, Action usar, Action cerrar)
    {
        var baja = Logica.EsDescarga(p.Category); var bien = p.Review == "aprobado";
        var estrellas = new Dato<int>(0); void Compartir() { Equipo.Copiar($"{p.Title}\n{Servidor.Web}#app={p.Id}"); t.Aviso = new("Enlace copiado. Pégalo donde quieras compartirlo."); }
        return Columna(14, Fila(16, IconoApp(p, t.Imagen(p), 76), Columna(4, Texto(p.Title, Letra.Titulo), Texto(Logica.Tipo(p.Category) + (p.Version == "" ? "" : " · versión " + p.Version), Letra.Menor, C.Suave)).Estira()), Texto($"{Logica.NotaMedia(p)} · {Logica.Numero(p.Downloads)} usos", Letra.Menor, C.Suave),
            bien ? null : AvisoLinea(p.Review == "pendiente" ? new("Administración lo está revisando. De momento solo lo ves tú.") : new("No se aprobó: " + p.ReviewNote, true)), p.Description == "" ? null : Texto(p.Description, seleccionable: true), AvisoLinea(t.Aviso),
            baja ? Texto($"Se descarga en el navegador{(p.Category == "apk" ? " y funciona en un móvil Android, no en el PC" : "")}. Es una app hecha por otra persona: instálala solo si te fías de su autor.", Letra.Menor, C.Suave) : null,
            EnBaldosas(180, new[] { Boton(baja ? "Descargar" : "Abrir", usar, icono: baja ? Iconos.Descargar : Iconos.Jugar, ocupado: t.Ocupado, ancho: true), baja ? null : Boton("Compartir", Compartir, Tono.Borde, Iconos.Compartir, ancho: true) }.OfType<Button>(), 2),
            !bien ? null : Fila(2, Texto("Tu nota", Letra.Fuerte).Estira(), new Zona(estrellas, () => { var f = new StackPanel { Orientation = Orientation.Horizontal }; for (var i = 1; i <= 5; i++) { var n = i; f.Children.Add(Pulsable(Texto(n <= estrellas.V ? "★" : "☆", Letra.Titulo, n <= estrellas.V ? C.Ambar : C.Suave).Margen(7, 3, 7, 5), $"{n} de 5", () => { if (t.Ocupado) return; estrellas.V = n; _ = t.Puntuar(p, n); })); } return f; })),
            p.OwnerId != t.Yo ? null : Boton("Quitar de la Store", () => Capas.Preguntar($"¿Quitar «{p.Title}» de la Store?", "Dejará de verse y se borran sus archivos publicados. Tu proyecto de Studio no se toca.", "Quitar", () => { cerrar(); _ = t.Retirar(p); }), Tono.Peligro, Iconos.Borrar, ancho: true));
    }

    static readonly (string Nombre, string Html, string Css)[] Ejemplos =
    [
        ("Botón con brillo", """<button class="brillo">Comenzar</button>""", """
            .brillo { padding: 12px 22px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: 700 16px system-ui; box-shadow: 0 0 22px #38bdf866; cursor: pointer; transition: transform .2s; }
            .brillo:active { transform: translateY(-2px); }
            """),
        ("Tarjeta con luz", """<div class="luz"><p>Mi tarjeta</p></div>""", """
            .luz { position: relative; overflow: hidden; padding: 2px; border-radius: 14px; background: #252a33; font: 16px system-ui; }
            .luz::before { content: ""; position: absolute; inset: -100%; background: conic-gradient(#38bdf8, transparent 25% 75%, #38bdf8); animation: luz 6s linear infinite; }
            .luz p { position: relative; margin: 0; padding: 18px 26px; border-radius: 12px; background: #14171c; color: #f3f6fc; }
            @keyframes luz { to { transform: rotate(1turn); } }
            """),
        ("Título que aparece", """<h1 class="aparece">Hola, mundo</h1>""", """
            .aparece { margin: 0; color: #38bdf8; font: 800 24px system-ui; animation: aparece 3s infinite alternate; }
            @keyframes aparece { from { opacity: 0; filter: blur(10px); } 60%, to { opacity: 1; filter: none; } }
            """),
        ("Cargando", """<div class="cargando"></div>""", """
            .cargando { width: 34px; height: 34px; border: 4px solid #252a33; border-top-color: #38bdf8; border-radius: 50%; animation: gira 1s linear infinite; }
            @keyframes gira { to { transform: rotate(1turn); } }
            """),
    ];
    public static FrameworkElement Biblioteca(Biblioteca b, int parte = 0)
    {
        var cual = new Dato<int>(parte); static FrameworkElement Cuenta(string titulo, string valor) => Tarjeta(Columna(0, Texto(titulo, Letra.Menor, C.Suave), Texto(valor, Letra.Cifra, lineas: 1)), relleno: 16);
        IEnumerable<UIElement?> Analiticas()
        {
            var votos = b.Mias.Sum(p => p.Votes);
            yield return EnBaldosas(190, [Cuenta("Usos en total", Logica.Numero(b.Mias.Sum(p => p.Downloads))), Cuenta("Últimos 30 días", Logica.Numero(b.PorDia.Sum(d => d.Usos))), Cuenta("Publicaciones", Logica.Numero(b.Mias.Length)), Cuenta("Nota media", votos == 0 ? "—" : "★ " + (b.Mias.Sum(p => p.Rating * p.Votes) / votos).ToString("0.0", Logica.ES))], 4);
            yield return UsosPorDia(b.PorDia); yield return Rotulo("Tus publicaciones").Margen(arr: 8);
            if (b.Mias.Length == 0) yield return Vacio(Iconos.Store, "Todavía no has publicado nada", "Abre un proyecto en Studio y elige «Publicar en la Store».");
            else yield return EnBaldosas(340, b.Mias.OrderByDescending(p => p.Downloads).Select(p => Tarjeta(Columna(8, Fila(12, IconoApp(p, b.Imagen(p), 46), Columna(0, Texto(p.Title, Letra.Fuerte, lineas: 1), Texto($"{Logica.Tipo(p.Category)} · {Logica.NotaMedia(p)}", Letra.Menor, C.Suave)).Estira(), ChapaRevision(p), Texto(Logica.Numero(p.Downloads), Letra.Seccion)), p.Review == "rechazado" ? Texto(p.ReviewNote, Letra.Menor, C.Peligro) : null), alPulsar: () => Marco.Ir(Ruta.Store))), 2);
        }
        IEnumerable<UIElement?> Cambios() => b.Versiones.Length == 0 ? [Vacio(Iconos.Historial, "Sin cambios guardados todavía", "Aquí saldrán los archivos que cambies tú, tu equipo o tus IA.")] : [Tarjeta(Columna(2, b.Versiones.Select(v =>
        {
            var quien = v.ByAi ? "Una IA" : v.SavedBy == b.Yo ? "Tú" : v.SavedBy != null && b.Personas.TryGetValue(v.SavedBy, out var x) ? x.Username : "Alguien"; var hay = b.Proyectos.TryGetValue(v.ProjectId, out var proyecto);
            var fila = Fila(12, Icono(v.ByAi ? Iconos.Robot : Iconos.Editar, 20, v.ByAi ? C.Morado : C.Acento), Columna(0, Texto(v.Path, Letra.Fuerte, lineas: 1), Texto($"{proyecto ?? "Proyecto"} · {quien} · {Logica.Hace(v.CreatedAt)}", Letra.Menor, C.Suave, 1)).Estira()).Margen(10, 8, 10, 8);
            return hay ? Pulsable(fila, $"{v.Path}, {proyecto}", () => Marco.AbrirProyecto(v.ProjectId)).Con(p => p.HorizontalAlignment = HorizontalAlignment.Stretch) : (UIElement)fila;
        })), relleno: 8)];
        IEnumerable<UIElement?> LasPiezas() => [EnBaldosas(380, Ejemplos.Select(p =>
        {
            var codigo = $"<style>\n{p.Css}\n</style>\n{p.Html}\n"; var copiado = new Dato<bool>(false);
            return Tarjeta(Columna(12, Texto(p.Nombre, Letra.Fuerte), Codigo(p.Html, false), Fila(10, Boton("Ver", () => Marco.Ver(new("pieza", new Dictionary<string, string> { ["index.html"] = "<!doctype html><meta name=viewport content=\"width=device-width\"><body style=\"margin:0;min-height:100vh;display:grid;place-items:center;background:#08090b\">" + codigo }, "index.html", Titulo: p.Nombre)), Tono.Borde, Iconos.Jugar),
                new Zona(copiado, () => Boton(copiado.V ? "Copiado" : "Copiar", () => { Equipo.Copiar(codigo); copiado.V = true; }, icono: copiado.V ? Iconos.Bien : Iconos.Copiar))).AlInicio()));
        }), 2)];
        return Pagina(b, "Biblioteca", "Cómo van tus publicaciones, tus cambios y piezas para copiar.", () => [new Zona(cual, () => Columna(12, cual.V switch { 0 => Analiticas(), 1 => Cambios(), _ => LasPiezas() }))], new Zona(cual, () => Filtros(["Analíticas", "Historial", "Piezas"], cual.V, i => cual.V = i)));
    }
    /// <summary>Una barra por día. Al pasar por una se lee su valor.</summary>
    static FrameworkElement? UsosPorDia((DateOnly Dia, long Usos)[] dias)
    {
        if (dias.Length == 0) return null;
        var max = Math.Max(1, dias.Max(d => d.Usos)); string Dice(int i) => $"{dias[i].Dia.ToString("d MMM", Logica.ES)}: {Logica.Numero(dias[i].Usos)} {(dias[i].Usos == 1 ? "uso" : "usos")}";
        var dice = Texto("", Letra.Menor, C.Suave); var normal = dias.All(d => d.Usos == 0) ? "Sin usos en los últimos 30 días" : "Pasa por un día para ver sus usos"; dice.Text = normal; var g = new Grid { Height = 130, ColumnSpacing = 4 }; var barras = new List<Border>();
        void Marcar(int n) { dice.Text = n < 0 ? normal : Dice(n); for (var i = 0; i < barras.Count; i++) barras[i].Opacity = n < 0 || n == i || dias[i].Usos == 0 ? 1 : .4; }
        for (var i = 0; i < dias.Length; i++)
        {
            var n = i; g.ColumnDefinitions.Add(new()); var barra = new Border { VerticalAlignment = VerticalAlignment.Bottom, Height = Math.Max(3, 130.0 * dias[i].Usos / max), CornerRadius = new(4, 4, 0, 0), Background = B(dias[i].Usos == 0 ? C.Linea : C.Relleno) }; barras.Add(barra);
            var zona = new Grid { Background = B(Nada), Children = { barra } }.Nombrar(Dice(i)); zona.PointerEntered += (_, _) => Marcar(n); zona.PointerExited += (_, _) => Marcar(-1); Grid.SetColumn(zona, i); g.Children.Add(zona);
        }
        return Tarjeta(Columna(8, Columna(0, Texto("Usos por día", Letra.Fuerte), dice), g.Margen(arr: 6), Fila(0, Texto(dias[0].Dia.ToString("d MMM", Logica.ES), Letra.Etiqueta, C.Suave).Estira(), Texto("Hoy", Letra.Etiqueta, C.Suave))), relleno: 20);
    }
}
