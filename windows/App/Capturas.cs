#if MUESTRA
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace IceGloo;

/// <summary>Recorre la app con datos inventados, comprueba lo que no se puede probar fuera de Windows y guarda una imagen de cada pantalla.</summary>
static class Capturas
{
    public static Modo Modo = Modo.Portada;
    static string carpeta = ""; static int fallos; static readonly List<string> dicho = [];
    static void Bien(bool si, string que) { if (!si) fallos++; dicho.Add((si ? "OK     " : "FALLA  ") + que); Paso(dicho[^1]); }
    /// <summary>Se escribe al momento: si la app se cierra de golpe, se sabe dónde.</summary>
    static void Paso(string que) => File.AppendAllText(Path.Combine(carpeta, "pasos.txt"), que + "\n");
    public static async Task Empezar(string[] args)
    {
        carpeta = args.FirstOrDefault() ?? "capturas"; Directory.CreateDirectory(carpeta); foreach (var v in Directory.GetFiles(Equipo.Datos is var d && Directory.Exists(d) ? d : carpeta, "fallos.txt")) File.Delete(v);
        try { if (args.Contains("cuentas")) await Cuentas(); else await Recorrer(); } catch (Exception e) { fallos++; dicho.Add("FALLA  " + e); }
        var ruta = Path.Combine(Equipo.Datos, "fallos.txt"); if (File.Exists(ruta)) { fallos++; dicho.Add("FALLA  hubo errores:\n" + File.ReadAllText(ruta)); }
        File.WriteAllLines(Path.Combine(carpeta, "resultado.txt"), dicho); Environment.Exit(fallos == 0 ? 0 : 1);
    }
    /// <summary>Salir desde cada sección y entrar con otra cuenta, como lo hace una persona y con una red que tarda.</summary>
    static async Task Cuentas()
    {
        Modo = Modo.Entrar; var servidor = new ServidorFalso { Admin = true }; var caja = new RecuerdoFalso(); var cx = new Conexion(caja, Equipo.Agente, servidor); var m = new Modelo(new Nube(cx, new FuenteFalsa()), caja);
        Ventana.Abrir(m, caja, new(1280, 820)); await m.Empezar(); await Pausa(400); var vuelta = 0;
        async Task Entrar(int tarda)
        {
            servidor.Persona = "cuenta" + ++vuelta; servidor.Admin = vuelta % 2 == 0; servidor.Tarda = tarda; await Hasta(() => Buscar<PasswordBox>().Any()); Buscar<TextBox>().First().Text = "ana@correo.com"; var c = Buscar<PasswordBox>().First(); c.Password = "x"; c.Focus(FocusState.Keyboard); await Pausa(80);
            Paso($"       entra {servidor.Persona}, tarda {tarda}"); Buscar<Button>().First(b => AutomationProperties.GetName(b) == "Entrar a mi espacio").Focus(FocusState.Keyboard); Pulsar("Entrar a mi espacio");
            // Ajustes, abierta antes de que lleguen los datos de la cuenta.
            if (tarda > 0) { await Hasta(() => m.Fase == Fase.Dentro); await Pausa(30); Marco.Ir(Ruta.Ajustes); Paso("       Ajustes, " + (m.Cuenta == null ? "sin la cuenta todavía" : "con la cuenta")); }
            await Hasta(() => m.Resumen != null && m.Cuenta != null); await Pausa(tarda * 4 + 500);
        }
        await Entrar(0);
        foreach (var tarda in new[] { 0, 60, 250 })
            foreach (var ruta in new[] { Ruta.Ajustes, Ruta.Inicio, Ruta.Studio, Ruta.Termux, Ruta.Chat, Ruta.Ajustes })
            {
                Marco.Ir(ruta); await Pausa(ruta == Ruta.Studio ? 2500 : 300 + tarda * 2); Paso($"       sale desde {ruta}"); if (ruta == Ruta.Ajustes) Pulsar("Cerrar sesión"); else _ = m.Salir();
                await Hasta(() => m.Fase == Fase.Fuera); await Pausa(ruta == Ruta.Studio ? 1500 : 250); await Entrar(tarda);
                Bien(m.Fase == Fase.Dentro && m.Cuenta?.Perfil.UserId == servidor.Persona, $"de {ruta} a otra cuenta (red {tarda} ms)");
            }
        Bien(!File.Exists(Path.Combine(Equipo.Datos, "fallos.txt")), "sin fallos apuntados"); Ventana.W.DispatcherQueue.Luego(() => throw new InvalidOperationException("a propósito")); await Pausa(300); var apuntado = Path.Combine(Equipo.Datos, "fallos.txt"); Bien(File.Exists(apuntado) && File.ReadAllText(apuntado).Contains("a propósito"), "un fallo inesperado se apunta y no cierra la app"); File.Delete(apuntado);
        await Foto("50-otra-cuenta");
    }
    static async Task Recorrer()
    {
        var servidor = new ServidorFalso { Admin = true }; var falsa = new FuenteFalsa(); var caja = new RecuerdoFalso(); var cx = new Conexion(caja, Equipo.Agente, servidor); var m = new Modelo(new Nube(cx, falsa), caja);
        Ventana.Abrir(m, caja, new(1280, 820)); await m.Empezar(); await Foto("01-portada");
        Ventana.W.AppWindow.Resize(new(1900, 1000)); await Foto("01-portada-grande", 700); var portada = (FrameworkElement)((Grid)Buscar<ScrollViewer>().First().Content).Children[0]; Bien(Math.Abs(portada.TransformToVisual(Ventana.Raiz).TransformPoint(new(portada.ActualWidth / 2, 0)).X - Ventana.Raiz.ActualSize.X / 2) < 3, "la portada queda centrada en grande"); Ventana.W.AppWindow.Resize(new(1280, 820)); await Pausa(300);
        foreach (var (modo, nombre) in new[] { (Modo.Entrar, "02-entrar"), (Modo.Registro, "03-registro") }) { Modo = modo; m.Apariencia = Apariencia.Claro; await Pausa(120); m.Apariencia = Apariencia.Oscuro; await Foto(nombre); }
        servidor.DosPasos = true; await m.Entrar("ana@correo.com", "x", true); await Foto("04-codigo"); await m.ComprobarCodigo("123456"); servidor.DosPasos = false; await Hasta(() => m.Resumen != null); Bien(m.Fase == Fase.Dentro, "entra con dos pasos"); await Foto("05-inicio", 1200);

        await m.MirarVersion("3.0.0 beta 1", new VersionFalsa()); await Foto("05-version", 700); Bien(m.AvisaVersion && Buscar<TextBlock>().Any(t => t.Text == "Nueva versión: IceGloo 3.0.0 beta 2"), "avisa de la versión nueva"); m.DejarVersion(); await Pausa(300); Bien(m.VersionNueva != null && !Buscar<TextBlock>().Any(t => t.Text.StartsWith("Nueva versión")), "«Ahora no» la quita de Inicio"); Pulsar("Avisos"); await Foto("05-version-campana", 600); Capas.CerrarTodas();
        Pulsar("Tu cuenta"); await Foto("05-cuenta", 700); Bien(Buscar<TextBlock>().Any(t => t.Text == "2.611,5 de 3.000"), "el menú de la cuenta dice los créditos"); Pulsar("Ver perfil"); await Foto("05-perfil"); Capas.CerrarTodas();
        Marco.Ir(Ruta.Studio); await Foto("06-studio", 4500); var editor = Buscar<Editor>().First(); var caja1 = Buscar<TextBox>(editor).First(); var pintado = Buscar<TextBlock>(editor).First(b => b.TextHighlighters.Count > 0);
        var t = m.Secciones!.Taller; t.Ver("js/juego.js"); await Pausa(300); Bien(pintado.Text == t.Texto, "el editor pinta el archivo abierto"); await Encajan(editor, "los colores caen sobre las letras");
        caja1.Select(0, 0); caja1.SelectedText = string.Concat(Enumerable.Range(0, 200).Select(i => $"const muy = \"{new string('x', i * 37 % 29)}\"; // una línea bastante larga para que haga falta desplazarse a los lados y se vea el final, prueba\n")); await Hasta(() => t.Texto.StartsWith("const muy")); Bien(t.Texto.StartsWith("const muy") && t.Texto.Count(c => c == '\n') > 80, "lo escrito llega al proyecto");
        caja1.Focus(FocusState.Programmatic); caja1.Select(caja1.Text.IndexOf("const", 21000) + 3, 0); Buscar<ScrollViewer>(caja1).First().ChangeView(0, 2600, null, true); await Pausa(400); Bien(Buscar<ScrollViewer>(caja1).First().VerticalOffset > 100, "el editor se desplaza"); await Encajan(editor, "siguen encajando al desplazarse"); await Foto("07-editor"); caja1.Select(0, 0); caja1.SelectedText = "// 🎮 emojis 🎮\n// 🎮\n// 🎮\n"; await Pausa(300); caja1.Select(caja1.Text.IndexOf("const", 12000) + 3, 0); Buscar<ScrollViewer>(caja1).First().ChangeView(0, 1000, null, true); await Pausa(400); foreach (var v in new[] { 1000, 0, 2200, 500 }) { Buscar<ScrollViewer>(caja1).First().ChangeView(0, v, null, true); await Encajan(editor, $"encajan con emojis en {v}"); } Buscar<ScrollViewer>(caja1).First().ChangeView(0, 1000, null, true); await Pausa(300); await Foto("07-emojis"); await Hasta(() => t.Estado == Estado.Guardado); Bien(t.Estado == Estado.Guardado, "se guarda solo");
        t.Ver("index.html"); await Pausa(200); var mia = Buscar<Visor>().FirstOrDefault(); Bien(mia != null, "hay vista en vivo");
        if (mia != null) { string r = ""; for (var i = 0; i < 40; i++) { await Pausa(250); try { r = await mia.Probar("[document.querySelectorAll('iframe').length,document.getElementById('error').textContent,document.querySelector('iframe')?.getAttribute('sandbox')].join('|')"); } catch (Exception e) { r = e.Message; } if (r.StartsWith("\"1|")) break; } Bien(r.StartsWith("\"1||allow-scripts") && !r.Contains("same-origin"), "la página corre aislada: " + r); await Pausa(1200); await Web(mia, "08-vista-en-vivo"); await Pantalla("08-studio-real"); }
        var datos = await Visor.BorrarDatos(); Bien(!datos.Error, "se borran los datos de las páginas");
        Pulsar("Opciones del proyecto"); await Pausa(300); Bien(VisualTreeHelper.GetOpenPopupsForXamlRoot(Ventana.Raiz.XamlRoot).Count > 0, "se abre el menú del proyecto"); foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(Ventana.Raiz.XamlRoot)) p.IsOpen = false;
        await Pausa(200); Pulsar("Cambiar de proyecto"); await Foto("09-proyectos"); Bien(Capas.Hay, "se abre un panel"); Capas.CerrarTodas();

        foreach (var (ruta, nombre) in new[] { (Ruta.Termux, "10-termux"), (Ruta.Grupos, "11-grupos"), (Ruta.Store, "13-store"), (Ruta.Chat, "15-chat"), (Ruta.Conectores, "18-conectores"), (Ruta.Colaborar, "20-colaborar"), (Ruta.Biblioteca, "21-biblioteca"), (Ruta.Novedades, "22-novedades"), (Ruta.Planes, "23-planes"), (Ruta.Ajustes, "24-ajustes"), (Ruta.Admin, "25-admin") })
        {
            Marco.Ir(ruta); await Foto(nombre);
            if (ruta == Ruta.Grupos) { m.Secciones.Grupos.Entrar(m.Secciones.Grupos.Todos[0]); await Foto("12-grupo"); Pulsar("Miembros"); await Foto("12-miembros"); }
            if (ruta == Ruta.Store) { Pulsar("Notas rápidas, Windows"); await Foto("14-ficha"); Capas.CerrarTodas(); }
            if (ruta == Ruta.Chat) { Pulsar("Tareas"); await Foto("16-tareas"); Pulsar("Memoria"); await Foto("16-memoria"); Pulsar("Equipo"); await Foto("17-equipo"); }
            if (ruta == Ruta.Conectores) { Equipo.SinAbrir = true; Pulsar("Claude, App y web"); await Foto("19-guia"); Bien(Equipo.Abierto == Enlaces.Claude, "Claude se abre con IceGloo ya escrito"); Equipo.SinAbrir = false; Capas.CerrarTodas(); Pulsar("Añadir una IA"); await Foto("19-anadir"); Capas.CerrarTodas(); }
            if (ruta == Ruta.Ajustes) { await m.EmpezarDosPasos(); Pulsar("Verificación en dos pasos"); await Foto("24-dos-pasos", 900); }
        }
        // Extensiones: la lista, su ficha, una sección que habla con la app y un aspecto.
        var x = m.Secciones.Extensiones; Marco.Ir(Ruta.Extensiones); await Foto("34-extensiones"); Pulsar("Panel de grupos, extensión"); await Foto("35-ficha-extension"); Capas.CerrarTodas();
        Pulsar("Crear extensión"); await Foto("35-crear-extension"); Capas.CerrarTodas(); falsa.Guardado[(false, "n")] = System.Text.Json.Nodes.JsonNode.Parse("{\"texto\":\"Comprar pan\"}")!; falsa.Guardado[(true, "n")] = System.Text.Json.Nodes.JsonNode.Parse("{\"texto\":\"Hola a todos\"}")!;
        // Una pesada se abre en su propia ventana, sin nada de IceGloo.
        Pulsar("Notas"); await Hasta(() => VentanaExtension.Vista("x1") != null); await Pausa(3500); var ext = VentanaExtension.Vista("x1"); Bien(ext != null, "la extensión pesada se abre en su ventana");
        if (ext != null)
        {
            await Web(ext, "36-extension"); await Pantalla("36-extension-real"); Bien(await ext.Probar("typeof chrome.webview.postMessage") == "\"function\"", "la app escucha a la extensión");
            var prueba = new EnVisor("prueba", new Dictionary<string, string> { ["index.html"] = "<script>(async()=>{const va=async f=>{try{await f();return 'si'}catch(e){return 'no'}};const yo=await IceGloo.perfil();await IceGloo.datos.guardar('a',{n:7});const a=await IceGloo.datos.leer('a');const no=await va(()=>IceGloo.proyectos());const red=await va(()=>fetch('https://example.com/',{mode:'no-cors'}));await IceGloo.datos.guardar('fin',[yo.usuario,a.n,no,red,IceGloo.tema.colores.fondo].join('-'))})()</script>" }, "index.html", Puente: new PuenteReal(falsa, FuenteFalsa.Extendidas[0], ["perfil"]));
            ext.Cambiar(prueba); for (var i = 0; i < 150 && !falsa.Guardado.ContainsKey((false, "fin")); i++) await Pausa(100); var fin = falsa.Guardado.GetValueOrDefault((false, "fin"))?.ToString(); Bien(fin == "ana_01-7-no-no-#08090B", "la extensión solo recibe lo permitido y no sale a internet: " + fin);
            // Registrarse abre una pregunta de verdad, y hasta que no se responde no recibe nada.
            var puente = new PuenteReal(falsa, FuenteFalsa.Extendidas[0], ["perfil"]); falsa.Guardado.Clear(); ext.Cambiar(new("entrar", new Dictionary<string, string> { ["index.html"] = "<body style='background:#f4ecd8;font:30px Georgia;padding:40px'>Notas<script>IceGloo.entrar().then(r=>IceGloo.datos.guardar('fin',r.id),()=>IceGloo.datos.guardar('fin','no'))</script>" }, "index.html", Puente: puente));
            ContentDialog? Pregunta() => VisualTreeHelper.GetOpenPopupsForXamlRoot(ext.XamlRoot).Select(p => p.Child).SelectMany(c => c is ContentDialog d ? [d] : c is null ? [] : Buscar<ContentDialog>(c)).FirstOrDefault();
            await Hasta(() => Pregunta() != null); await Pausa(800); await Pantalla("36-registro-real"); Bien(falsa.Registrado == null, "no se registra sin permiso"); Pregunta()?.Hide(); await Hasta(() => falsa.Guardado.ContainsKey((false, "fin"))); Bien(falsa.Guardado.GetValueOrDefault((false, "fin"))?.ToString() == "no" && falsa.Registrado == null, "cancelar es que no");
            // Con el sitio aceptado, la misma petición sí sale.
            falsa.Guardado.Clear(); ext.Cambiar(new("red", new Dictionary<string, string> { ["index.html"] = "<script>fetch('https://example.com/',{mode:'no-cors'}).then(()=>'si',()=>'no').then(r=>IceGloo.datos.guardar('fin',r))</script>" }, "index.html", Puente: new PuenteReal(falsa, FuenteFalsa.Extendidas[0], ["internet:example.com"])));
            for (var i = 0; i < 150 && !falsa.Guardado.ContainsKey((false, "fin")); i++) await Pausa(100); Bien(falsa.Guardado.GetValueOrDefault((false, "fin"))?.ToString() == "si", "un sitio aceptado sí conecta");
            // Las bibliotecas pasan por la app, también desde el marco aislado, y queda copia.
            Visor.Bibliotecas.Vaciar(); falsa.Guardado.Clear(); ext.Cambiar(new("biblioteca", new Dictionary<string, string> { ["index.html"] = "<script src='https://cdn.jsdelivr.net/npm/marked@12.0.2/marked.min.js'></script><script>IceGloo.datos.guardar('fin',typeof window.marked)</script>" }, "index.html", Puente: new PuenteReal(falsa, FuenteFalsa.Extendidas[0], [])));
            for (var i = 0; i < 150 && !falsa.Guardado.ContainsKey((false, "fin")); i++) await Pausa(100); Bien(falsa.Guardado.GetValueOrDefault((false, "fin"))?.ToString() == "object", "la página carga su biblioteca"); Bien(Directory.Exists(Path.Combine(Equipo.Datos, "bibliotecas")) && Directory.GetFiles(Path.Combine(Equipo.Datos, "bibliotecas")).Length == 1, "y se guarda para usarla sin conexión");
            falsa.Guardado.Clear(); ext.Cambiar(new("normal", new Dictionary<string, string> { ["index.html"] = "<title>x</title>" }, "index.html")); await Pausa(1500); Bien(await ext.Probar("typeof (window.chrome && chrome.webview && chrome.webview.postMessage)") != "\"function\"" || falsa.Guardado.Count == 0, "una página normal no habla con la app");
        }
        VentanaExtension.CerrarTodas(); await Hasta(() => VentanaExtension.Cuantas == 0); Bien(VentanaExtension.Cuantas == 0 && Ventana.W.AppWindow.IsVisible, "se cierra sola y IceGloo sigue");
        // El icono en el escritorio. El identificador tiene que ser de verdad, como los del servidor.
        var suya = FuenteFalsa.Extendidas[0] with { Id = "0b7f3c1e-5a54-4c0e-9a51-2f1f6f0c0a01", Name = "Ñandú: notas", Icon = FuenteFalsa.Extendidas[2].Icon }; var enlace = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ñandú  notas.lnk");
        var hecho = await EnEscritorio.Crear(suya, "yo"); Bien(hecho && File.Exists(enlace), "crea el icono en el escritorio"); var ico = await EnEscritorio.Icono(suya); Bien(ico != null && new FileInfo(ico).Length > 1000, "con su propio dibujo");
        if (File.Exists(enlace)) { dynamic consola = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!; var copia = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ice.lnk"); File.Copy(enlace, copia, true); string orden = consola.CreateShortcut(copia).Arguments; Bien(orden == "--extension " + suya.Id, "el icono abre la extensión: " + orden); }
        await EnEscritorio.AlDia(x); Bien(!File.Exists(enlace), "y se va al quitar la extensión");
        // Las ligeras: panel en Inicio y herramienta en Studio.
        await x.Agregar(x.Todas.First(e => e.Id == "x4")); await x.Agregar(x.Todas.First(e => e.Id == "x5")); Marco.Ir(Ruta.Inicio); await Hasta(() => Buscar<Visor>().Any()); await Pausa(2500); await Pantalla("38-panel-real"); var panel = Buscar<Visor>().FirstOrDefault(); Bien(panel != null, "el panel sale en Inicio"); if (panel != null) await Web(panel, "38-panel");
        Marco.Ir(Ruta.Extensiones); await Foto("34-extensiones-todas"); Pulsar("Revisor, extensión"); await Foto("35-ficha-ligera"); Capas.CerrarTodas();
        m.Secciones.Admin.Ver(PestanaAdmin.Extensiones); Marco.Ir(Ruta.Admin); await Foto("33-revisar-extensiones", 900); Marco.Ir(Ruta.Store); await Pausa(400); Pulsar("Extensiones"); await Foto("33-store-extensiones", 700); Marco.Ir(Ruta.Inicio); await Pausa(500);
        // Sin conexión.
        servidor.SinRed = falsa.SinRed = true; await m.Cargar(); Bien(m.SinRed && m.Cuenta != null && m.Resumen != null, "sin conexión sigue dentro"); await Foto("39-sin-conexion"); Marco.Ir(Ruta.Grupos); await Foto("39-sin-conexion-grupos"); Marco.Ir(Ruta.Extensiones); await Foto("39-sin-conexion-extensiones");
        Marco.Ir(Ruta.Grupos); servidor.SinRed = falsa.SinRed = false; await m.Reconectar(); await Hasta(() => !m.SinRed && !m.Cargando); Bien(!m.SinRed, "al volver se pone al día"); await Foto("39-vuelve"); Bien(!Buscar<TextBlock>().Any(b => b.Text == "Grupos necesita conexión"), "y la sección vuelve sola"); Marco.Ir(Ruta.Inicio);
        Bien(AvisoDeVersion.Ensenar("3.0.0 beta 99"), "Windows acepta el aviso de versión"); await Hasta(() => AvisoDeVersion.Puestos > 0); Bien(AvisoDeVersion.Puestos == 1, "y queda en el centro de notificaciones"); await Pausa(900); await Pantalla("40-aviso-real"); AvisoDeVersion.Quitar();
        var antesDe = Tema.C.Fondo; x.UsarAspecto(x.Todas[1], true); await Foto("37-aspecto", 1200); Bien(Tema.C.Fondo != antesDe && Tema.C.Verde == Colores.DeNoche.Verde, "el aspecto cambia los colores"); Marco.Ir(Ruta.Inicio); await Foto("37-aspecto-inicio", 900); x.UsarAspecto(x.Todas[1], false); await Pausa(600); Bien(Tema.C.Fondo == antesDe, "y se puede quitar");
        Marco.Ir(Ruta.Inicio); await Pausa(300); Capas.Preguntar("¿Eliminar «Laberinto»?", "Se borran todos sus archivos y su historial. No se puede deshacer.", "Eliminar", () => { }); await Foto("26-pregunta"); Capas.CerrarTodas();
        Pulsar("Buscar secciones y proyectos"); await Foto("27-buscar"); Bien(Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(Ventana.Raiz.XamlRoot) is TextBox, "el buscador tiene el cursor"); Capas.CerrarTodas();
        m.Apariencia = Apariencia.Claro; await Foto("28-inicio-claro", 900); Marco.Ir(Ruta.Studio); await Foto("29-studio-claro", 2500); Marco.Ver(new("pieza", new Dictionary<string, string> { ["index.html"] = "<body style='background:#123;color:#fff;font:40px sans-serif'>Hola</body>" }, "index.html", Titulo: "Prueba")); await Pausa(2500); await Pantalla("29-visor-real"); Capas.CerrarTodas(); Marco.Ir(Ruta.Ajustes); await Foto("30-ajustes-claro");
        m.Apariencia = Apariencia.Oscuro; Ventana.W.AppWindow.Resize(new(780, 700)); Marco.Ir(Ruta.Inicio); await Foto("31-estrecha", 900); Marco.Ir(Ruta.Studio); await Foto("32-estrecha-studio", 900);
        // Memoria: ir y venir por todas las secciones no debe acumular nada.
        long Mide() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }
        async Task Vuelta() { foreach (var r in Enum.GetValues<Ruta>()) { Marco.Ir(r); await Pausa(60); } }
        await Vuelta(); await Pausa(500); var antes = Mide(); for (var i = 0; i < 6; i++) await Vuelta(); await Pausa(800); var crece = (Mide() - antes) / 1024; Bien(crece < 6000, $"la memoria no crece al navegar (+{crece} KB)");
        await m.Salir(); await Foto("33-fuera"); Bien(m.Fase == Fase.Fuera && caja.Leer("sesion") == null, "al salir no queda sesión");
    }
    /// <summary>Compara los píxeles de la letra pintada con los de la que escribe el TextBox.</summary>
    static async Task Encajan(Editor e, string que)
    {
        int w = 0, h = 0;
        async Task<bool[]> Tinta()
        {
            await Pausa(350); var r = new RenderTargetBitmap(); await r.RenderAsync(e); var px = (await r.GetPixelsAsync()).ToArray(); w = r.PixelWidth; h = r.PixelHeight; var t = new bool[w * h];
            for (var y = 0; y < h; y++) for (var x = 62; x < Math.Min(w - 20, 300); x++) { var i = (y * w + x) * 4; t[y * w + x] = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) > 95; }
            return t;
        }
        // Punto a punto: las filas se parecen tanto que contando solo la tinta de cada una se confunde una línea con la siguiente.
        (int X, int Y) Corrido(bool[] a, bool[] b) => (from dy in Enumerable.Range(-25, 51) from dx in Enumerable.Range(-3, 7) orderby Math.Abs(dy) + Math.Abs(dx) select (dx, dy)).MaxBy(d =>
        {
            var iguales = 0; for (var y = 25; y < h - 25; y++) for (var x = 66; x < Math.Min(w - 24, 296); x++) if (a[y * w + x] && b[(y + d.dy) * w + x + d.dx]) iguales++; return iguales;
        });
        // Vale la medida en la que nada se ha movido: la primera y la tercera foto son iguales.
        bool[] pintada = [], suya = []; var quieto = false;
        for (var i = 0; i < 6 && !quieto; i++) { pintada = await Tinta(); e.SinColor(true); suya = await Tinta(); e.SinColor(false); quieto = Corrido(pintada, await Tinta()) == (0, 0); }
        Bien(quieto, que + ": se queda quieto"); var (cx, cy) = Corrido(pintada, suya); int na = pintada.Count(t => t), nb = suya.Count(t => t); var bien = na > 500 && nb > 500 && Math.Abs(cx) <= 1 && Math.Abs(cy) <= 2;
        if (!bien) { await Foto("fallo-pintada"); e.SinColor(true); await Foto("fallo-suya"); e.SinColor(false); }
        Bien(bien, $"{que} (corrido {cx},{cy} px; {na} y {nb} puntos)");
    }
    static IEnumerable<T> Buscar<T>(DependencyObject? de = null) where T : DependencyObject { de ??= Ventana.Raiz; for (var i = 0; i < VisualTreeHelper.GetChildrenCount(de); i++) { var h = VisualTreeHelper.GetChild(de, i); if (h is T t) yield return t; foreach (var x in Buscar<T>(h)) yield return x; } }
    static void Pulsar(string nombre)
    {
        var c = Buscar<Control>().LastOrDefault(b => b is Button or ToggleSwitch && AutomationProperties.GetName(b) == nombre); if (c == null) { Bien(false, "no está el botón " + nombre); return; }
        if (c is ToggleSwitch s) s.IsOn = !s.IsOn; else ((IInvokeProvider)new ButtonAutomationPeer((Button)c).GetPattern(PatternInterface.Invoke)).Invoke();
    }
    static Task Pausa(int ms) => Task.Delay(ms);
    static async Task Hasta(Func<bool> listo) { for (var i = 0; i < 100 && !listo(); i++) await Pausa(50); }
    static async Task Foto(string nombre, int espera = 550)
    {
        await Pausa(espera); var r = new RenderTargetBitmap(); await r.RenderAsync(Ventana.Raiz); var px = (await r.GetPixelsAsync()).ToArray(); uint w = (uint)r.PixelWidth, h = (uint)r.PixelHeight; if (w == 0) { Bien(false, "captura vacía " + nombre); return; }
        using var s = new InMemoryRandomAccessStream(); var e = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, s, [new("ImageQuality", new BitmapTypedValue(.72f, Windows.Foundation.PropertyType.Single))]);
        e.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, w, h, 96, 96, px); await e.FlushAsync(); await Escribir(s, nombre);
    }
    /// <summary>Lo que se ve de verdad, con las páginas incluidas: la hace el flujo de GitHub al ver el archivo.</summary>
    static async Task Pantalla(string nombre) { var pide = Path.Combine(carpeta, nombre + ".pide"); File.WriteAllText(pide, ""); for (var i = 0; i < 60 && File.Exists(pide); i++) await Pausa(100); }
    static async Task Web(Visor v, string nombre) { using var s = new InMemoryRandomAccessStream(); await Buscar<WebView2>(v).First().CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Jpeg, s); await Escribir(s, nombre); }
    static async Task Escribir(InMemoryRandomAccessStream s, string nombre) { var b = new byte[s.Size]; s.Seek(0); await s.ReadAsync(b.AsBuffer(), (uint)b.Length, InputStreamOptions.None); File.WriteAllBytes(Path.Combine(carpeta, nombre + ".jpg"), b); }
}
#endif
