using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using QRCoder;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Inicio, Planes y Ajustes.</summary>
public static partial class Pantallas
{
    public static FrameworkElement Inicio(Modelo m) => EnPagina(Columna(16, new Zona(m, () => InicioArriba(m)), m.Secciones is { } s ? Paneles(s.Extensiones) : null, new Zona(m, () => InicioAbajo(m))));
    /// <summary>Hay una versión nueva. Sin «dejar» no se puede quitar: es como sale en la campana.</summary>
    public static FrameworkElement AvisoVersion(string version, Action? dejar = null)
    {
        var detalle = Texto("Se instala encima de esta. Tu cuenta y tus proyectos se quedan.", Letra.Menor, C.Suave);
        return Tarjeta(Columna(12, Columna(4, Texto("Nueva versión: IceGloo " + version, Letra.Fuerte), detalle),
            Fila(10, Boton("Descargar", () => { if (Equipo.Abrir(Actualizacion.Descarga)) detalle.Text = "Cuando termine la descarga, cierra IceGloo y abre IceGloo-Setup.exe."; }, icono: Iconos.Descargar), dejar == null ? null : Boton("Ahora no", dejar, Tono.Borde))), true);
    }
    static FrameworkElement InicioArriba(Modelo m)
    {
        var r = m.Resumen; var k = m.Cuenta;
        var cabeza = Fila(12, Titular("Hola" + (k == null ? "" : ", " + k.Nombre.Split(' ')[0]), r != null ? Logica.Contar(r.Ias.Length, "IA conectada", "IA conectadas") + " · " + Logica.Contar(r.Proyectos.Length, "proyecto", "proyectos") : m.Fallo == null ? "Cargando tu espacio…" : null).Estira(), m.Cargando ? Girando(20).Margen(10, 10, 10, 10) : BotonIcono(Iconos.Recargar, "Actualizar", () => _ = m.Cargar()));
        var fallo = m.Fallo == null ? null : Columna(10, AvisoLinea(new(m.Fallo, true)), Boton("Reintentar", () => _ = m.Cargar(), Tono.Borde, Iconos.Recargar, ocupado: m.Cargando).AlInicio());
        var version = m.AvisaVersion ? AvisoVersion(m.VersionNueva!, m.DejarVersion) : null;
        if (r == null) return Columna(16, cabeza, version, fallo);
        static FrameworkElement Dato(string titulo, Ruta ruta, params FrameworkElement?[] dentro) => Tarjeta(Columna(4, [Fila(8, Texto(titulo, Letra.Menor, C.Suave).Estira(), Icono(Iconos.Flecha, 16, C.Suave)), .. dentro]), alPulsar: () => Marco.Ir(ruta), nombre: titulo);
        return Columna(16, cabeza, version, fallo,
            EnBaldosas(200, [
                Dato("Proyectos", Ruta.Studio, Fila(8, Cifra("proyectos", r.Proyectos.Length).Estira(), r.Nuevos == 0 ? null : Texto("+" + r.Nuevos, Letra.Etiqueta, C.Verde).Nombrar($"{r.Nuevos} esta semana")), Grafica(r.Actividad, $"{r.Actividad.Sum()} cambios de archivos en 14 días", 40)),
                Dato("IA conectadas", Ruta.Conectores, Cifra("ias", r.Ias.Length), Texto(r.Ias.Length == 0 ? "Ninguna todavía" : string.Join(", ", r.Ias.Take(2)), Letra.Menor, C.Suave, 2)),
                Dato("Termux", Ruta.Termux, Icono(Iconos.Termux, 24, r.Terminal ? C.Verde : C.Suave).AlInicio().Margen(arr: 6, aba: 6), Texto(r.Terminal ? "Conectado" : "Sin terminal abierta", Letra.Menor, r.Terminal ? C.Verde : C.Suave)),
                Dato("Publicaciones", Ruta.Biblioteca, Cifra("publicaciones", r.Publicaciones), Texto("En la Store", Letra.Menor, C.Suave)),
            ], 4));
    }
    static FrameworkElement? InicioAbajo(Modelo m)
    {
        if (m.Resumen is not { } r) return null; var k = m.Cuenta;
        return Columna(16,
            Rotulo("Proyectos recientes").Margen(arr: 10),
            r.Proyectos.Length == 0 ? Tarjeta(Columna(2, Texto("Todavía no tienes proyectos.", Letra.Fuerte), Texto("Los que crees en Studio aparecerán aquí.", Letra.Menor, C.Suave))) : EnBaldosas(320, r.Proyectos.Take(6).Select(p => Tarjeta(Columna(4,
                Fila(10, Texto(p.Name, Letra.Fuerte, lineas: 1).Estira(), p.IsTeam ? Chapa("Team") : p.OwnerId == k?.Perfil.UserId ? Chapa("Mío", C.Suave) : Chapa("De un grupo", C.Verde)), Texto(Logica.Hace(p.UpdatedAt), Letra.Menor, C.Suave)), alPulsar: () => Marco.AbrirProyecto(p.Id))), 2),
            Rotulo("Accesos rápidos").Margen(arr: 10),
            EnBaldosas(150, new[] { ("Studio", Iconos.Studio, Ruta.Studio), ("Terminal", Iconos.Termux, Ruta.Termux), ("Conectores", Iconos.Conectores, Ruta.Conectores), ("Planes", Iconos.Planes, Ruta.Planes) }.Select(x => Tarjeta(Fila(12, Icono(x.Item2, 20, C.Acento), Texto(x.Item1, Letra.Fuerte, lineas: 1).Estira()), relleno: 14, alPulsar: () => Marco.Ir(x.Item3))), 4));
    }

    public static FrameworkElement Planes(Modelo m)
    {
        _ = m.Refrescar(); var anual = new Dato<bool>(true);
        return EnPagina(Columna(18, Titular("Planes", "Tus créditos de este mes y los planes que vendrán."), new Zona(m, () => MisCreditos(m.Resumen?.Creditos)), Rotulo("Planes").Margen(arr: 6), AvisoLinea(new("Los cobros todavía no están activos. Los precios son orientativos y hoy nadie paga nada.")),
            new Zona(anual, () => Selector(["Mensual", "Anual · ahorra 20 %"], anual.V ? 1 : 0, i => anual.V = i == 1)) { MaxWidth = 400, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 340 },
            new Zona(anual, () => EnBaldosas(270, Logica.Planes.Select(p => Tarjeta(Plan(p, anual.V), p.Destacado, 24)), 3).Con(b => b.Espacio = 18)).Margen(arr: 8)));
    }
    static FrameworkElement Plan(Plan p, bool anual)
    {
        var boton = Boton("Próximamente", () => { }, p.Destacado ? Tono.Principal : Tono.Borde, activo: false, ancho: true).Con(b => b.VerticalAlignment = VerticalAlignment.Bottom);
        var arriba = Columna(4, p.Destacado ? Chapa("Recomendado").Margen(aba: 8) : null, Texto(p.Nombre, Letra.Titulo), Texto(p.Para, Letra.Menor, C.Suave),
            Fila(7, Fila(0, Texto("$", Letra.Cifra), Cifra("plan " + p.Nombre, p.AlMes(anual))), Texto(p.Anual == 0 || !anual ? "al mes" : "al mes, pago anual", Letra.Menor, C.Suave).Margen(arr: 8)).Margen(arr: 10, aba: 12),
            Columna(10, p.Incluye.Select(x => Fila(10, Icono(Iconos.Bien, 17, C.Acento).Arriba().Margen(arr: 2), Texto(x).Estira()))));
        Grid.SetRow(boton, 1); return new Grid { RowSpacing = 22, RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { arriba, boton } };
    }

    static FrameworkElement Bloque(string titulo, string icono, params IEnumerable<UIElement?> dentro) => Tarjeta(Columna(14, [Rotulo(titulo, icono), .. dentro]), relleno: 20);
    public static FrameworkElement Ajustes(Modelo m)
    {
        _ = m.CargarSeguridad(); var borrar = new Marcha();
        // Se crea cada vez: la misma pieza no puede estar en dos sitios, y esta sale mientras carga la cuenta y también después.
        FrameworkElement Aspecto() => Bloque("Apariencia", Iconos.Luna, new Zona(m, () => Selector(["Oscuro", "Claro", "Sistema"], (int)m.Apariencia, i => m.Apariencia = (Apariencia)i)));
        var paginas = Bloque("Datos de las páginas", Iconos.Web, Texto("Partidas y ajustes que guardan en este equipo las páginas y juegos que abres.", Letra.Menor, C.Suave), new Zona(borrar, () => AvisoLinea(borrar.Aviso)), new Zona(borrar, () => Boton("Borrar esos datos", () => borrar.Lanzar(Visor.BorrarDatos), Tono.Borde, Iconos.Borrar, ocupado: borrar.Ocupada).AlInicio()));
        var salir = Fila(14, Texto("IceGloo " + Equipo.Nombre, Letra.Menor, C.Suave).Estira(), Boton("Cerrar sesión", () => _ = Salir(m), Tono.Peligro, Iconos.Salir));
        return EnPagina(Columna(18, Titular("Cuenta y seguridad", "Tus datos, tu acceso y el aspecto de la app."), Cuando(m, () => m.Cuenta != null, () =>
            {
                var k = m.Cuenta!; FrameworkElement[] izq = [Perfil(m), .. k.Admin ? [] : new[] { Clave(m) }, Aspecto()], der = [Accesos(m), .. k.Admin ? [] : new[] { Correo(m) }, Espacio(m), paginas];
                return EnBaldosas(420, [Columna(16, izq), Columna(16, der)], 2).Con(b => b.Espacio = 16);
            }, () => Columna(16, new Zona(m, () => m.Fallo == null ? Texto("Cargando tu cuenta…", color: C.Suave) : AvisoLinea(new(m.Fallo, true))), Aspecto())), Raya(), salir));
    }
    static async Task Salir(Modelo m)
    {
        // Lo que se estaba escribiendo se guarda antes de salir.
        if (await m.QuedaSinSubir()) { Capas.Preguntar("¿Salir sin subir los cambios?", "Hay cambios que solo están en este equipo. Si sales ahora, se pierden.", "Salir", () => _ = Irse(m)); return; }
        await Irse(m);
    }
    static async Task Irse(Modelo m) { await m.Salir(); Visor.Bibliotecas.Vaciar();
    }
    static FrameworkElement Perfil(Modelo m)
    {
        var p = m.Cuenta!.Perfil; Marcha foto = new(), guardar = new(); Campo nombre = null!, usuario = null!, bio = null!;
        async void Elegir() { var (si, datos) = await Equipo.ElegirImagen(false); if (si) foto.Lanzar(() => datos == null ? Task.FromResult(new Aviso("No se pudo leer esa imagen.", true)) : m.CambiarFoto(datos)); }
        string Usuario() => usuario.Valor.Trim().ToLowerInvariant();
        nombre = new Campo("Nombre completo", p.DisplayName == "" ? p.Nombre : p.DisplayName, "Cómo quieres que te vean", maximo: 60, alCambiar: guardar.Tocar); usuario = new Campo("Nombre de usuario", p.Username, maximo: 20, alCambiar: guardar.Tocar); bio = new Campo("Biografía corta", p.Bio, "A qué te dedicas, qué creas…", lineas: 2, maximo: 200, alCambiar: guardar.Tocar);
        return Bloque("Perfil", Iconos.Persona,
            new Zona([m, foto], () => m.Cuenta is not { } k ? null : Fila(18, Avatar(k.Nombre, k.Foto, 84), Columna(8, Boton("Cambiar foto", Elegir, Tono.Borde, Iconos.Subir, ocupado: foto.Ocupada), k.Foto == null ? null : Boton("Quitar foto", () => foto.Lanzar(() => m.CambiarFoto(null)), Tono.Peligro, Iconos.Borrar, !foto.Ocupada)))),
            new Zona(foto, () => AvisoLinea(foto.Aviso)), nombre, usuario, bio, Texto("Lo ven las personas de tus grupos.", Letra.Menor, C.Suave), new Zona(guardar, () => AvisoLinea(guardar.Aviso)),
            new Zona([guardar, m], () => m.Cuenta?.Perfil is not { } q ? null : Boton("Guardar cambios", () => guardar.Lanzar(() => m.GuardarPerfil(Usuario(), nombre.Valor.Trim(), bio.Valor.Trim())), activo: nombre.Valor.Trim() != q.Nombre || Usuario() != q.Username || bio.Valor.Trim() != q.Bio, ocupado: guardar.Ocupada).AlInicio()));
    }
    static FrameworkElement Correo(Modelo m)
    {
        var tarea = new Marcha(); var tiene = m.Cuenta!.TieneClave; var nuevo = new Campo("Correo nuevo", pista: "nuevo@correo.com", alCambiar: tarea.Tocar); var clave = new Campo("Tu contraseña", clave: true, alCambiar: tarea.Tocar);
        return Bloque("Correo electrónico", Iconos.Correo, new Zona(m, () => m.Cuenta is not { } k ? null : Columna(12, Columna(0, Texto("Correo actual", Letra.Menor, C.Suave), Texto(k.Correo, Letra.Fuerte, seleccionable: true)), k.CorreoPendiente == null ? null : AvisoLinea(new($"Falta confirmar el cambio a {k.CorreoPendiente}.")))),
            nuevo, tiene ? clave : null, new Zona(tarea, () => AvisoLinea(tarea.Aviso ?? new("Te enviaremos un enlace al correo nuevo y otro al actual."))),
            new Zona(tarea, () => Boton("Cambiar correo", () => tarea.Lanzar(() => m.CambiarCorreo(nuevo.Valor, clave.Valor), () => { nuevo.Valor = ""; clave.Valor = ""; }), Tono.Borde, activo: nuevo.Valor.Trim() != "" && (!tiene || clave.Valor != ""), ocupado: tarea.Ocupada).AlInicio()));
    }
    static FrameworkElement Clave(Modelo m)
    {
        var tarea = new Marcha(); var tiene = m.Cuenta!.TieneClave; Campo actual = new("Contraseña actual", clave: true, alCambiar: tarea.Tocar), nueva = new("Contraseña nueva", pista: "12 caracteres o más", clave: true, alCambiar: tarea.Tocar), otra = new("Repite la contraseña nueva", clave: true, alCambiar: tarea.Tocar);
        return Bloque(tiene ? "Contraseña" : "Crear una contraseña", Iconos.Candado, tiene ? actual : null, nueva, new Zona(tarea, () => Acceso.Fuerza(Logica.FuerzaClave(nueva.Valor))), otra, new Zona(tarea, () => AvisoLinea(tarea.Aviso)),
            new Zona(tarea, () => Boton("Actualizar contraseña", () => tarea.Lanzar(() => m.CambiarClave(actual.Valor, nueva.Valor, otra.Valor), () => { actual.Valor = nueva.Valor = otra.Valor = ""; }), activo: nueva.Valor != "" && otra.Valor != "" && (!tiene || actual.Valor != ""), ocupado: tarea.Ocupada).AlInicio()));
    }
    static FrameworkElement Accesos(Modelo m)
    {
        var cerrar = new Marcha();
        return Bloque("Autenticación y accesos", Iconos.Escudo,
            new Zona(m, () => m.Cuenta is not { } k ? null : new Border { Background = B(C.Relleno, .10), CornerRadius = new(10), Padding = new(14), Child = Columna(0, Texto("Entras con", Letra.Menor, C.Suave), Texto(k switch { { Google: true, TieneClave: true } => "Google y correo y contraseña", { Google: true } => "Google", _ => "Correo y contraseña" }, Letra.Fuerte)) }),
            DosPasos(m), Raya(), Texto("Sesiones activas", Letra.Fuerte),
            new Zona([m, cerrar], () => m.Cuenta is not { } k ? null : k.Sesiones is not { } s ? Texto("Buscando tus sesiones…", Letra.Menor, C.Suave) : Columna(12, [.. s.Select(x =>
            {
                var d = Logica.Dispositivo(x.Device); return Fila(12, Icono(d.Movil ? Iconos.Movil : Iconos.Portatil, 20, C.Suave), Columna(0, Texto(d.Nombre, Letra.Menor), Texto(Logica.Hace(x.SeenAt), Letra.Etiqueta, C.Suave)).Estira(), x.IsCurrent ? Chapa("Este equipo", C.Verde) : null);
            }), AvisoLinea(cerrar.Aviso), s.Length < 2 ? null : Boton("Cerrar las demás sesiones", () => cerrar.Lanzar(m.CerrarOtras), Tono.Peligro, ocupado: cerrar.Ocupada).AlInicio()])));
    }
    static FrameworkElement DosPasos(Modelo m)
    {
        var tarea = new Marcha(); var alta = new Dato<AltaDosPasos?>(null); var quitando = new Dato<bool>(false); Campo codigo = null!; string Cifras() => new([.. codigo.Valor.Where(char.IsAsciiDigit)]);
        codigo = new Campo("Código de 6 cifras", pista: "000000", maximo: 7, alCambiar: tarea.Tocar);
        bool Activa() => m.Cuenta?.DosPasos == true; bool Pide() => alta.V != null && !Activa() || quitando.V && Activa();
        void Tocar()
        {
            codigo.Valor = ""; tarea.Aviso = null; if (Activa()) quitando.V = !quitando.V; else if (alta.V != null) alta.V = null;
            else tarea.Lanzar(async () => { var (a, aviso) = await m.EmpezarDosPasos(); alta.V = a; return aviso; });
        }
        var pie = new Border { Child = codigo }; void Ver() => pie.Visibility = Pide() ? Visibility.Visible : Visibility.Collapsed; Ver(); foreach (var o in new Observable[] { alta, quitando }) o.Cambio += Ver;
        pie.Loaded += (_, _) => m.Cambio += Ver; pie.Unloaded += (_, _) => m.Cambio -= Ver;
        return Columna(12, new Zona([m, tarea, alta, quitando], () => Interruptor(Activa(), "Verificación en dos pasos", m.Cuenta?.DosPasos switch { null => "Comprobando…", true => "Activa con una app de autenticación", _ => "Pide un código además de tu acceso" }, _ => Tocar(), m.Cuenta?.DosPasos != null && !tarea.Ocupada)),
            new Zona(m, () => Activa() ? Texto("Se pide al entrar en la app y en la página donde das permiso a una IA.", Letra.Menor, C.Suave) : null), new Zona(tarea, () => AvisoLinea(tarea.Aviso)),
            new Zona([m, alta], () => alta.V is not { } a || Activa() ? null : Columna(12, Qr(a.Enlace).AlCentro(), Codigo(string.Join(' ', a.Secreto.Chunk(4).Select(x => new string(x)))))), pie,
            new Zona([m, tarea, alta, quitando], () => !Pide() ? null : Boton(Activa() ? "Quitar la verificación" : "Activar", () => { var a = alta.V; tarea.Lanzar(() => Activa() ? m.QuitarDosPasos(Cifras()) : m.ActivarDosPasos(a!, Cifras()), () => { alta.V = null; quitando.V = false; codigo.Valor = ""; }); }, Activa() ? Tono.Peligro : Tono.Principal, activo: Cifras().Length == 6, ocupado: tarea.Ocupada).AlInicio()));
    }
    static FrameworkElement Qr(string texto)
    {
        using var g = new QRCodeGenerator(); using var d = g.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M); var puntos = new GeometryGroup { FillRule = FillRule.Nonzero }; var n = d.ModuleMatrix.Count;
        for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) if (d.ModuleMatrix[y][x]) puntos.Children.Add(new RectangleGeometry { Rect = new(x, y, 1.02, 1.02) });
        var lienzo = new Canvas { Width = n, Height = n, Children = { new Microsoft.UI.Xaml.Shapes.Path { Data = puntos, Fill = B(Windows.UI.Color.FromArgb(255, 0, 0, 0)) } } };
        return new Border { Background = B(Windows.UI.Color.FromArgb(255, 255, 255, 255)), CornerRadius = new(10), Width = 196, Height = 196, Child = new Viewbox { Child = lienzo } }.Nombrar("Código QR para tu app de autenticación");
    }
    static FrameworkElement Espacio(Modelo m) => Bloque("Espacio usado", Iconos.Disco, new Zona(m, () => Columna(10, Texto(m.Cuenta?.Espacio is { } u ? $"{Logica.Tamano(u)} de {Logica.Tamano(Logica.EspacioGratis)}" : "Calculando…", Letra.Fuerte), Barra((double)(m.Cuenta?.Espacio ?? 0) / Logica.EspacioGratis))), Texto("Tus proyectos, publicaciones y foto. El límite es el del plan Creador y todavía no bloquea nada.", Letra.Menor, C.Suave));
}
