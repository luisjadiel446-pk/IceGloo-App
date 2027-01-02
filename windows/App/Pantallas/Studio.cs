using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Studio: archivos a la izquierda, código en el centro y la página en vivo a la derecha.</summary>
public sealed partial class Studio : Grid
{
    static bool viva = true;
    readonly Taller t; readonly Editor editor; readonly Grid ladoVivo = new(); readonly ColumnDefinition anchoVivo = new() { Width = new(0) };
    readonly Dato<bool> previa = new(viva); Visor? visor; string? enVisor; readonly Microsoft.UI.Dispatching.DispatcherQueueTimer espera;

    readonly Extensiones extensiones; readonly bool admin, crea; PuentePrueba? prueba; string permisos = "";
    public Studio(Taller t, Extensiones extensiones, bool admin, bool crea)
    {
        this.extensiones = extensiones; this.admin = admin; this.crea = crea;
        this.t = t; editor = new Editor(t.Escribir); _ = t.Cargar(t.Lista); this.CadaTanto(5000, t.Mirar);
        espera = DispatcherQueue.CreateTimer(); espera.Interval = TimeSpan.FromMilliseconds(700); espera.IsRepeating = false; espera.Tick += (_, _) => Ventana.Seguro(Refrescar);
        var lleno = Lleno(); var vacio = new Zona(t, () => t.Abierto != null ? null : EnPagina(Columna(16, Titular("Studio", "Crea páginas y juegos desde tu PC."), AvisoLinea(t.Aviso),
            !t.Lista ? t.Cargando ? Texto("Cargando…", color: C.Suave) : Boton("Reintentar", () => _ = t.Cargar(), Tono.Borde, Iconos.Recargar).AlInicio()
            : Vacio(Iconos.Studio, "Todavía no tienes proyectos", "Empieza con una página de ejemplo lista para editar.", Boton("Crear proyecto", () => Nuevo(false, false), icono: Iconos.Nuevo, ocupado: t.Ocupado)))));
        Children.Add(lleno); Children.Add(vacio);
        void Poner()
        {
            lleno.Visibility = t.Abierto != null ? Visibility.Visible : Visibility.Collapsed; if (t.Archivo is not { } a) return;
            var datos = t.Texto.StartsWith("data:", StringComparison.Ordinal); editor.Visibility = datos ? Visibility.Collapsed : Visibility.Visible; if (!datos) editor.Poner(a, t.Texto, t.Estado == Estado.SinAcceso);
            if (previa.V) { espera.Stop(); espera.Start(); }
        }
        // El editor es siempre el mismo: solo cambia de archivo. Al llegar algo del servidor no se pierde el cursor.
        void AlCambiar() => DispatcherQueue.Luego(Poner);
        Loaded += (_, _) => { t.Cambio -= AlCambiar; t.Cambio += AlCambiar; Poner(); Acomodar(); if (previa.V) Refrescar(); }; Unloaded += (_, _) => { t.Cambio -= AlCambiar; espera.Stop(); visor?.Cerrar(); visor = null; enVisor = null; ladoVivo.Children.Clear(); };
        SizeChanged += (_, _) => Acomodar(); previa.Cambio += () => { viva = previa.V; Acomodar(); if (previa.V) Refrescar(); };
        Atajo(VirtualKey.S, VirtualKeyModifiers.Control, () => _ = t.Guardar()); Atajo(VirtualKey.F5, VirtualKeyModifiers.None, Probar); Poner();
    }
    void Atajo(VirtualKey tecla, VirtualKeyModifiers con, Action hacer) { var k = new KeyboardAccelerator { Key = tecla, Modifiers = con }; k.Invoked += (_, e) => { e.Handled = true; if (!Capas.Hay && t.Abierto != null) hacer(); }; KeyboardAccelerators.Add(k); KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden; }
    bool Cabe => ActualWidth >= 860;
    void Acomodar() { anchoVivo.Width = previa.V && Cabe ? new(.8, GridUnitType.Star) : new(0); ladoVivo.Visibility = previa.V && Cabe ? Visibility.Visible : Visibility.Collapsed; if (!(previa.V && Cabe)) { visor?.Cerrar(); visor = null; enVisor = null; ladoVivo.Children.Clear(); } else if (visor == null && IsLoaded) Refrescar(); }
    Extensiones? DeExtension => crea && t.EsExtension && t.Mio ? extensiones : null;
    (string, Contenido)? Abierto() => t.Abierto is { } p ? (p.Id, t.Contenido) : null;
    EnVisor? Pagina
    {
        get
        {
            if (t.Abierto is not { } p) return null;
            if (DeExtension == null) return Estudio.ArchivoPrincipal(t.Contenido) is { } a ? new("proyecto-" + p.Id, t.Contenido.Archivos, a, Titulo: t.Contenido.Nombre) : null;
            // Una extensión se prueba con datos inventados. Mientras su ficha tenga un error, se queda la vista anterior.
            Extension e; try { e = Extensible.Leer(t.Contenido.Archivos); } catch (Explicado) { return null; }
            var ahora = p.Id + e.Nombre + (e.Seccion != null) + string.Join(",", e.Permisos); if (prueba == null || ahora != permisos) { permisos = ahora; prueba = new(e, Abierto); }
            return e.Pagina == null ? null : new("proyecto-" + p.Id, t.Contenido.Archivos, e.Pagina, Titulo: e.Nombre, Puente: prueba);
        }
    }
    void Probar() { if (Pagina is { } p) Marco.Ver(p); else if (DeExtension != null) ProbarAspecto(); }
    void ProbarAspecto()
    {
        if (DeExtension is not { } x) return; if (x.Probando != null) { x.Probando = null; return; }
        try { x.Probando = Extensible.Leer(t.Contenido.Archivos).Aspecto ?? throw new Explicado("Esta extensión no tiene «tema»."); } catch (Explicado e) { t.Fallo(e.Message); }
    }
    void Refrescar()
    {
        if (!IsLoaded || !previa.V || !Cabe || Capas.Hay || Pagina is not { } p) return;
        // Solo se vuelve a cargar si han cambiado los archivos.
        var ahora = p.Id + "\n" + p.Principal + "\n" + string.Join("\n", p.Archivos.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + ":" + x.Value.Length + ":" + x.Value.GetHashCode())); if (ahora == enVisor) return; enVisor = ahora;
        if (visor == null) { visor = new Visor(p); ladoVivo.Children.Clear(); ladoVivo.Children.Add(visor); } else visor.Cambiar(p);
    }

    Grid Lleno()
    {
        var barra = new Border { Child = new Zona([t, previa, extensiones], Barra), Background = B(C.Panel, C.Oscuro ? .85 : 1), BorderBrush = B(C.Linea), BorderThickness = new(0, 0, 0, 1), Padding = new(12, 7, 14, 7) };
        var archivos = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Background = B(C.Panel, C.Oscuro ? .85 : 1) };
        archivos.Children.Add(Fila(0, Texto("Archivos", Letra.Fuerte).Margen(14).Estira(), BotonIcono(Iconos.Subir, "Importar archivos", () => _ = Importar(), tamano: 34), BotonIcono(Iconos.Nuevo, "Archivo nuevo", () => Capas.Pedir("Archivo nuevo", "Nombre", "Crear", n => t.CrearArchivo(n), pista: "about.html", detalle: "Para meterlo en una carpeta: imagenes/fondo.svg", maximo: 80), tamano: 34)).Margen(0, 6, 6, 4));
        var arbol = Desplazable(new Zona(t, Arbol).Margen(6, 0, 6, 16)); SetRow(arbol, 1); archivos.Children.Add(arbol);
        var centro = new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto }, new() }, Background = B(C.Campo) };
        var avisos = new Zona(t, () => AvisoLinea(t.Aviso)?.Con(a => a.Margin = new(10))); SetRow(avisos, 1);
        var noTexto = new Zona(t, () => t.Texto.StartsWith("data:", StringComparison.Ordinal) ? Importado() : null); SetRow(noTexto, 2); SetRow(editor, 2);
        centro.Children.Add(new Border { Child = new Zona(t, Pestanas), Background = B(C.Panel), BorderBrush = B(C.Linea), BorderThickness = new(0, 0, 0, 1) }); centro.Children.Add(avisos); centro.Children.Add(editor); centro.Children.Add(noTexto);
        var g = new Grid { ColumnDefinitions = { new() { Width = new(226) }, new() { Width = new(1, GridUnitType.Star) }, anchoVivo }, Children = { archivos } };
        var marcoCentro = new Border { Child = centro, BorderBrush = B(C.Linea), BorderThickness = new(1, 0, 1, 0) }; SetColumn(marcoCentro, 1); g.Children.Add(marcoCentro); SetColumn(ladoVivo, 2); g.Children.Add(ladoVivo);
        SetRow(g, 1); return new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { barra, g } };
    }
    FrameworkElement Importado()
    {
        var ext = Estudio.Extension(t.Archivo ?? ""); FrameworkElement? imagen = null;
        if (ext is "png" or "jpg" or "jpeg" or "gif" or "webp" or "bmp") try
            {
                var b = Convert.FromBase64String(t.Texto[(t.Texto.IndexOf(',') + 1)..]); var mapa = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(); _ = mapa.SetSourceAsync(new MemoryStream(b).AsRandomAccessStream());
                imagen = new Image { Source = mapa, MaxWidth = 360, MaxHeight = 320, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
            }
            catch (FormatException) { }
        return new Border { Background = B(C.Campo), Padding = new(32), Child = Columna(16, imagen?.AlCentro(), Texto("Archivo importado (imagen, audio u otro). No se edita como texto.", color: C.Suave, donde: TextAlignment.Center)).Con(x => x.VerticalAlignment = VerticalAlignment.Center) };
    }
    UIElement? Barra()
    {
        if (t.Abierto is not { } p) return null;
        var color = t.Estado switch { Estado.Guardado => C.Verde, Estado.Local => C.Ambar, Estado.Pendiente or Estado.Guardando => C.Suave, _ => C.Peligro };
        var estado = Texto(Taller.Nombre(t.Estado), Letra.Etiqueta, color, 1);
        var nombre = Pulsable(Fila(6, Columna(0, Texto(t.Contenido.Nombre, Letra.Fuerte, lineas: 1).Con(x => x.MaxWidth = 340), estado), Icono(Iconos.Abajo, 16, C.Suave)).Margen(10, 4, 10, 4), "Cambiar de proyecto", Proyectos);
        var menu = MenuPuntos("Opciones del proyecto", [
            DeExtension is { } x ? new(admin ? "Publicar extensión" : "Mandar a revisar", () => Capas.Preguntar(admin ? "¿Publicar la extensión?" : "¿Mandarla a revisar?", admin ? "La verán todos en la Store, y quien ya la tenga recibirá esta versión." : "Administración verá su código y decidirá si sale en la Store. Mientras, la versión publicada sigue igual.", admin ? "Publicar" : "Mandar", () => _ = t.PublicarExtension(() => _ = x.Cargar(true)), false)) : null, DeExtension == null ? null : new(DeExtension.Probando != null ? "Dejar de probar el aspecto" : "Probar el aspecto", ProbarAspecto),
            .. extensiones.ConHerramienta.Select(h => new Opcion(h.Name, () => _ = extensiones.Hacer(async () => Marco.Ver(await extensiones.Pagina(h, h.Tool!, Abierto))))),
            t.Mio ? new("Publicar en la Store", Publicar) : null, t.Mio ? new("Crear app (APK o Windows)", CrearApp) : null, new("Historial", Historial),
            new("Cambiar nombre", () => Capas.Pedir("Cambiar nombre", "Nombre del proyecto", "Guardar", n => { t.Renombrar(n); return null; }, t.Contenido.Nombre, maximo: 80)), new("Duplicar", () => Nuevo(false, true)), p.IsTeam ? new("Equipo", () => Marco.Ir(Ruta.Colaborar)) : null,
            t.Estado is Estado.Fallo or Estado.SinPermiso ? new("Descartar lo no guardado", () => Capas.Preguntar("¿Descartar cambios?", "Se perderá lo que no se ha podido guardar.", "Descartar", () => _ = t.Descartar()), true) : null,
            t.Mio ? new("Eliminar proyecto", () => Capas.Preguntar($"¿Eliminar «{p.Name}»?", "Se borran todos sus archivos y su historial. No se puede deshacer.", "Eliminar", () => _ = t.Borrar()), true) : null]);
        var vista = BotonIcono(Iconos.Ojo, previa.V ? "Ocultar la vista en vivo" : "Ver la página en vivo", () => previa.V = !previa.V, color: previa.V ? C.Acento : C.Suave);
        return Fila(8, nombre, new Border().Estira(), t.Ocupado ? Girando(18) : null, vista, Boton("Probar", Probar, icono: Iconos.Jugar).Con(b => ToolTipService.SetToolTip(b, "Abrir la página entera (F5)")), menu);
    }
    UIElement Pestanas()
    {
        var f = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var n in t.Pestanas)
        {
            var si = n == t.Archivo; var corto = n[(n.LastIndexOf('/') + 1)..];
            var b = Pulsable(Fila(8, Punto(n), Texto(corto, Letra.Menor, si ? C.Texto : C.Suave, 1)).Margen(13, 0, t.Pestanas.Length > 1 ? 4 : 13), n, () => t.Ver(n), encima: Tema.Con(C.Texto, .04)); b.Height = 38; b.CornerRadius = new(0); if (si) AutomationProperties.SetItemStatus(b, "Abierto");
            f.Children.Add(new Border { Background = B(si ? C.Campo : Nada), BorderBrush = B(si ? C.Acento : Nada), BorderThickness = new(0, 2, 0, 0), Child = Fila(0, b, t.Pestanas.Length > 1 ? BotonIcono(Iconos.Cerrar, "Cerrar " + corto, () => t.QuitarPestana(n), tamano: 26, color: C.Suave).Margen(der: 6) : null) });
        }
        return new ScrollViewer { Content = f, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Auto, VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }
    /// <summary>Un icono del color de cada tipo de archivo.</summary>
    static FrameworkElement Punto(string nombre) => Icono(Iconos.Archivo, 16, Estudio.Extension(nombre) switch { "html" or "htm" or "svg" => C.Ambar, "css" => C.Acento, "js" or "mjs" or "ts" => C.Morado, "json" or "py" => C.Verde, _ => C.Suave });
    UIElement Arbol()
    {
        var principal = Estudio.ArchivoPrincipal(t.Contenido);
        return Columna(0, Estudio.Arbol(t.Contenido.Archivos.Keys, t.Cerradas).Select(r =>
        {
            var si = r.Ruta == t.Archivo; var fila = Fila(8, r.Carpeta ? Icono(t.Cerradas.Contains(r.Ruta) ? Iconos.Chevron : Iconos.Abajo, 16, C.Suave) : Punto(r.Ruta), Texto(r.Nombre, Letra.Menor, r.Carpeta ? C.Suave : C.Texto, 1).Estira(), r.Ruta == principal ? Icono(Iconos.Estrella, 13, C.Acento).Con(x => ToolTipService.SetToolTip(x, "Principal")) : null).Margen(10 + r.Nivel * 16);
            var b = Pulsable(fila, (r.Carpeta ? "Carpeta " : "") + r.Nombre + (r.Ruta == principal ? ", principal" : ""), () => { if (r.Carpeta) t.Plegar(r.Ruta); else { t.Ver(r.Ruta); editor.Enfocar(); } }, si ? Tema.Con(C.Relleno, .14) : null); b.Height = 34; b.HorizontalAlignment = HorizontalAlignment.Stretch;
            return Fila(0, b.Estira(), r.Carpeta ? null : MenuPuntos("Opciones de " + r.Nombre, [
                r.Ruta == principal ? null : new("Usar como principal", () => t.HacerPrincipal(r.Ruta)), new("Cambiar nombre", () => Capas.Pedir("Cambiar nombre", "Nombre", "Guardar", n => t.RenombrarArchivo(r.Ruta, n), r.Ruta, maximo: 80)),
                new("Eliminar", () => Capas.Preguntar($"¿Eliminar {r.Nombre}?", "Podrás recuperarlo desde el historial.", "Eliminar", () => t.BorrarArchivo(r.Ruta)), true)], tamano: 30));
        }));
    }

    void Nuevo(bool equipo, bool copia)
    {
        var de = "Copia de " + t.Contenido.Nombre;
        Capas.Pedir(copia ? "Duplicar proyecto" : equipo ? "Proyecto Team" : "Proyecto nuevo", "Nombre", "Crear", n => { _ = t.Crear(n, equipo, copia); return null; }, copia ? de[..Math.Min(80, de.Length)] : equipo ? "Proyecto en equipo" : "Mi sitio nuevo", equipo ? "Podrás invitar a otras personas por su correo." : null, maximo: 80);
    }
    void Proyectos() => Capas.Hoja("Tus proyectos", null, cerrar => new Zona(t, () => Columna(10, [
        EnBaldosas(200, [Boton("Nuevo", () => { cerrar(); Nuevo(false, false); }, icono: Iconos.Nuevo, ancho: true), Boton("Nuevo Team", () => { cerrar(); Nuevo(true, false); }, Tono.Borde, Iconos.Colaborar, ancho: true)], 2).Margen(aba: 4),
        .. t.Proyectos.Select(x => Tarjeta(Fila(10, Columna(0, Texto(x.Name, Letra.Fuerte, lineas: 1), Texto(Logica.Hace(x.UpdatedAt), Letra.Menor, C.Suave)).Estira(), x.IsTeam ? Chapa("Team") : x.OwnerId != t.Yo ? Chapa("De un grupo", C.Verde) : null), x.Id == t.Abierto?.Id, 14, () => { cerrar(); _ = t.Abrir(x.Id); }))])), 480, true);
    void Historial()
    {
        _ = t.VerHistorial();
        Capas.Hoja("Historial", Iconos.Historial, cerrar => new Zona(t, () => Columna(12, [AvisoLinea(t.Aviso), t.Versiones == null ? Texto(t.Ocupado ? "Cargando…" : "No hay nada que mostrar.", color: C.Suave) : t.Versiones.Length == 0 ? Texto("Aún no hay versiones anteriores.", color: C.Suave) : null,
            .. (t.Versiones ?? []).Select(x => Fila(10, Columna(0, Texto(x.Path, Letra.Fuerte, lineas: 1), Texto($"Antes de un cambio {(x.ByAi ? "de una IA" : "de una persona")} · {Logica.Hace(x.CreatedAt)}", Letra.Menor, C.Suave)).Estira(), Enlace("Restaurar", () => Capas.Preguntar($"¿Restaurar {x.Path}?", "Volverá a como estaba. La versión de ahora queda en el historial.", "Restaurar", () => { cerrar(); _ = t.Restaurar(x); }, false))))])), 540, true);
    }
    async Task Importar()
    {
        foreach (var ruta in await Equipo.ElegirArchivos())
        {
            if (await Equipo.Leer(ruta, 1_000_000) is not { } b) { t.Fallo("Ese archivo pasa de 1 MB o no se puede leer."); continue; }
            var nombre = new string([.. System.IO.Path.GetFileName(ruta).Select(x => char.IsAsciiLetterOrDigit(x) || x is '_' or '.' or ' ' or '-' ? x : '_')]); if (nombre.Length > 80) nombre = nombre[^80..];
            var texto = Estudio.EsTexto(nombre) ? new StreamReader(new MemoryStream(b)).ReadToEnd() : $"data:{Tipo(nombre)};base64,{Convert.ToBase64String(b)}";
            if (t.Contenido.Archivos.ContainsKey(nombre)) Capas.Preguntar($"¿Reemplazar {nombre}?", "Ya hay un archivo con ese nombre.", "Reemplazar", () => t.CrearArchivo(nombre, texto, true)); else if (t.CrearArchivo(nombre, texto) is { } fallo) t.Fallo(fallo);
        }
    }
    static string Tipo(string nombre) => Estudio.Extension(nombre) switch { "png" => "image/png", "jpg" or "jpeg" => "image/jpeg", "gif" => "image/gif", "webp" => "image/webp", "bmp" => "image/bmp", "ico" => "image/x-icon", "mp3" => "audio/mpeg", "wav" => "audio/wav", "ogg" => "audio/ogg", "mp4" => "video/mp4", "webm" => "video/webm", "woff" => "font/woff", "woff2" => "font/woff2", "ttf" => "font/ttf", "pdf" => "application/pdf", _ => "application/octet-stream" };

    void Publicar()
    {
        var sabe = new Dato<(bool Ya, bool Mal, Publicacion? Hay)>(default); t.Aviso = null;
        async void Mirar() { try { sabe.V = (true, false, await t.Publicacion()); } catch (Exception e) when (e is HttpRequestException or ErrorServidor or Explicado or TaskCanceledException) { sabe.V = (true, true, null); } }
        Mirar(); // Hasta saber si ya está publicado no se puede enviar: crearía un duplicado.
        Capas.Hoja("Publicar en la Store", Iconos.Store, cerrar => Cuando(sabe, () => sabe.V.Ya, () => sabe.V.Mal ? AvisoLinea(new("No hay conexión. Cierra y vuelve a intentarlo.", true))!
            : Pantallas.FormularioStore(sabe.V.Hay, sabe.V.Hay?.Title ?? t.Contenido.Nombre, false, t, (ficha, icono) => _ = t.Publicar(ficha, icono, sabe.V.Hay, cerrar)), () => Texto("Un momento…", color: C.Suave)));
    }
    void CrearApp()
    {
        t.Aviso = null; _ = t.VerCompilaciones(); var plataforma = new Dato<string>("windows"); var icono = new Dato<byte[]?>(null); Campo titulo = null!; var toca = new Marcha(); var corto = t.Contenido.Nombre;
        titulo = new Campo("Nombre de la app", corto[..Math.Min(30, corto.Length)], maximo: 30, alCambiar: toca.Tocar); bool Curso() => t.Compilaciones?.Any(x => x.Status == "compilando") == true;
        Capas.Hoja("Crear app", Iconos.Paquete, cerrar => Columna(14,
            new Zona(plataforma, () => Selector(["Windows (.exe)", "Android (.apk)"], plataforma.V == "windows" ? 0 : 1, i => plataforma.V = i == 0 ? "windows" : "apk")),
            Texto("Un APK gasta 60 créditos y un programa de Windows 40; si falla, se devuelven. Cada 3 días puedes hacer 1 programa o 2 APK. No pongas claves secretas: cualquiera que tenga la app puede ver sus archivos.", Letra.Menor, C.Suave), titulo, Pantallas.ElegirIcono(icono, () => t.Fallo("Ese icono no se puede usar.")), new Zona(t, () => AvisoLinea(t.Aviso)),
            new Zona([t, toca], () => Boton("Crear", () => _ = t.Compilar(titulo.Valor, icono.V, plataforma.V), activo: titulo.Valor.Trim() != "" && !Curso(), ocupado: t.Ocupado, ancho: true)),
            new Zona(t, () => Columna(10, (t.Compilaciones ?? []).Select(x => Fila(6, Columna(0, Texto(x.Title, Letra.Fuerte, lineas: 1), Texto($"{Logica.Tipo(x.Platform)} · " + x.Status switch { "compilando" => "Compilando…", "listo" => "Listo · " + Logica.Hace(x.CreatedAt), _ => "Falló. Créditos devueltos" }, Letra.Menor, x.Status switch { "listo" => C.Verde, "error" => C.Peligro, _ => C.Suave })).Estira(),
                x.Status != "listo" ? null : BotonIcono(Iconos.Descargar, "Descargar " + x.Title, () => _ = t.BajarApp(x, u => Equipo.Abrir(u))),
                x.Status != "listo" ? null : BotonIcono(Iconos.Store, "Publicar " + x.Title, () => { t.Aviso = null; cerrar(); Capas.Hoja($"Publicar «{x.Title}»", Iconos.Store, c2 => Pantallas.FormularioStore(null, x.Title, true, t, (ficha, sinIcono) => _ = t.PublicarApp(x, ficha, c2), false)); })))))
        ).CadaTanto(10_000, () => Curso() ? t.VerCompilaciones(true) : Task.CompletedTask), 520);
    }
}
