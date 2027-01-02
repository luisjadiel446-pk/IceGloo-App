using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Conectores, Termux, Novedades y Administración.</summary>
public static partial class Pantallas
{
    const string EntrarEn = "Inicia sesión en IceGloo cuando te lo pida y elige los permisos.";
    record Guia(string Nombre, string Donde, (string Texto, string? Orden)[] Pasos, string? Nota = null, string? Abrir = null);
    const string Pega = "Pega la dirección. Ya está copiada:";
    static readonly Guia[] Guias =
    [
        new("Claude", "App y web", [("Claude se abre con IceGloo ya escrito: confirma con «Add».", null), (EntrarEn, null), ("En un chat, activa IceGloo desde el botón +.", null)], "Si la ventana sale vacía, pega la dirección: ya está copiada. El plan gratis de Claude solo admite un conector propio.", Enlaces.Claude),
        new("ChatGPT", "Web", [("En «Plugins», pulsa + y elige «Add custom MCP server».", null), (Pega, Servidor.Conector), (EntrarEn, null)], "Según OpenAI, es para cuentas Business, Enterprise y Edu, y solo en la web.", "https://chatgpt.com/plugins"),
        new("Gemini", "Web", [("Abre Ajustes → «Connected Apps» y busca «Custom apps».", null), (Pega, Servidor.Conector), (EntrarEn, null)], "Solo con cuenta personal, desde la web y, por ahora, con Gemini en inglés.", "https://gemini.google.com/apps"),
        new("Grok", "Web", [("Pulsa «New Connector» y elige «Custom».", null), (Pega, Servidor.Conector), (EntrarEn, null)], "Suele pedir un plan de pago.", "https://grok.com/connectors"),
        new("Mistral", "Le Chat, web", [("Pulsa «Add Connector» y abre «Custom MCP Connector».", null), (Pega, Servidor.Conector), ("De nombre pon icegloo, sin espacios.", null), (EntrarEn, null)], null, "https://chat.mistral.ai/connections"),
        new("Perplexity", "Web", [("Elige «Add custom» → «Add MCP connector» y marca «Remote».", null), (Pega, Servidor.Conector), (EntrarEn, null)], "Necesita un plan de pago.", "https://www.perplexity.ai/account/connectors"),
        new("Cursor", "Editor", [("Cursor se abre con IceGloo ya escrito: confirma con «Install».", null), (EntrarEn, null)], "Cursor tiene que estar instalado en este PC.", Enlaces.Cursor),
        new("VS Code", "Editor", [("VS Code se abre con IceGloo ya escrito: confirma con «Install».", null), (EntrarEn, null)], "VS Code tiene que estar instalado en este PC.", Enlaces.VsCode),
        new("Claude Code", "Terminal", [("Añade IceGloo:", "claude mcp add --transport http --scope user icegloo " + Servidor.Conector), ("Abre Claude Code, escribe este comando y entra en icegloo:", "/mcp"), (EntrarEn, null)]),
        new("Gemini CLI", "Terminal", [("Añade IceGloo:", "gemini mcp add --transport http --scope user icegloo " + Servidor.Conector), ("Abre Gemini CLI y escribe:", "/mcp auth icegloo"), (EntrarEn, null)]),
        new("Codex CLI", "Terminal", [("Añade IceGloo:", "codex mcp add icegloo --url " + Servidor.Conector), ("Inicia sesión:", "codex mcp login icegloo"), (EntrarEn, null)]),
        new("Otra app", "Cualquier cliente MCP", [("Busca «MCP» en los ajustes de tu app y añade un servidor remoto (Streamable HTTP, con OAuth).", null), ("Si pide la dirección:", Servidor.Conector), ("Si pide un archivo de configuración:", "{\n  \"mcpServers\": {\n    \"icegloo\": { \"url\": \"" + Servidor.Conector + "\" }\n  }\n}"), (EntrarEn, null)]),
    ];
    static readonly (string Clave, string Nombre, string Llaves)[] Proveedores = [("gemini", "Gemini", "https://aistudio.google.com/apikey"), ("openai", "OpenAI", "https://platform.openai.com/api-keys"), ("anthropic", "Anthropic", "https://console.anthropic.com/settings/keys"), ("openrouter", "OpenRouter", "https://openrouter.ai/keys"), ("groq", "Groq", "https://console.groq.com/keys")];
    static FrameworkElement Pasos(IEnumerable<(string Texto, string? Orden)> pasos) => Columna(14, pasos.Select((p, i) => Columna(7, Texto($"{i + 1}. {p.Texto}"), p.Orden == null ? null : Codigo(p.Orden))));

    public static FrameworkElement Conectores(Conectores k)
    {
        void Ir(Guia g)
        {
            if (g.Abrir is not { } enlace) return; Equipo.Copiar(Servidor.Conector);
            if (!Equipo.Abrir(enlace) && !Equipo.AbrirEditor(enlace)) k.Aviso = new($"No se ha podido abrir {g.Nombre}. Comprueba que esté instalado.", true);
        }
        void Abrir(Guia g) => Capas.Hoja("Conectar " + g.Nombre, null, _ => Columna(14, new Zona(k, () => AvisoLinea(k.Aviso is { Error: true } a ? a : null)), Pasos(g.Pasos), g.Nota == null ? null : Texto(g.Nota, Letra.Menor, C.Suave), g.Abrir == null ? null : Boton("Abrir otra vez", () => Ir(g), icono: Iconos.Web, ancho: true)), 560, true);
        void Conectar(string nombre0, string url0)
        {
            k.Prueba = null; k.Aviso = null; var toca = new Marcha(); Campo nombre = new("Nombre", nombre0, maximo: 60), url = new("Dirección", url0, "https://…/mcp", alCambiar: toca.Tocar); PruebaMcp? Bien() => k.Prueba is { } p && p.Url == url.Valor.Trim() ? p.Datos : null;
            Capas.Hoja("Conectar un servidor MCP", Iconos.Web, cerrar => Columna(14, Texto("Se prueba antes de guardar. Solo se leen sus herramientas.", Letra.Menor, C.Suave), nombre, url, new Zona(k, () => AvisoLinea(k.Aviso is { Error: true } a ? a : null)),
                new Zona([k, toca], () => Bien() is not { } b ? null : Columna(6, [AvisoLinea(new($"{b.ServerName} {b.ServerVersion} responde con {b.Tools?.Length ?? 0} herramientas.")), .. (b.Tools ?? []).Take(8).Select(h => Texto("• " + h.Name, Letra.Menor, C.Suave))])),
                new Zona([k, toca], () => Boton(Bien() == null ? "Probar" : "Guardar", () => _ = Bien() == null ? k.Probar(url.Valor) : k.Guardar(nombre.Valor, cerrar), activo: url.Valor.Trim().StartsWith("https://", StringComparison.Ordinal), ocupado: k.Ocupado, ancho: true))));
        }
        return Pagina(k, "Conectores", "Conecta tus IA y otros servicios.", () => [
            Rotulo("Usa IceGloo desde tu IA", Iconos.Conectores), Texto("Pulsa tu IA y se abre donde se añade el conector.", Letra.Menor, C.Suave), EnBaldosas(150, Guias.Select(g => Tarjeta(Columna(0, Texto(g.Nombre, Letra.Fuerte), Texto(g.Donde, Letra.Menor, C.Suave)), alPulsar: () => { k.Aviso = null; Abrir(g); Ir(g); })), 6),
            Rotulo("Apps con acceso a tu cuenta", Iconos.Llave).Margen(arr: 14), k.Apps.Length == 0 ? Texto("Ninguna app tiene acceso.", color: C.Suave) : EnBaldosas(360, k.Apps.Select(a =>
            {
                var nombre = a.ClientName ?? "IA"; return Tarjeta(Fila(12, Avatar(nombre, null, 38), Columna(0, Texto(nombre, Letra.Fuerte), Texto("Puede leer" + (a.CanWrite ? ", escribir" : "") + (a.CanPublish ? ", publicar" : "") + " · " + (a.LastUsedAt == null ? "sin usar" : "usada " + Logica.Hace(a.LastUsedAt).ToLowerInvariant()), Letra.Menor, C.Suave)).Estira(), Enlace("Quitar", () => Capas.Preguntar($"¿Quitar el acceso a {nombre}?", "Tendrás que volver a conectarla para usarla con IceGloo.", "Quitar", () => _ = k.Revocar(a)))), relleno: 14);
            }), 2),
            Rotulo("IA con tu clave de API", Iconos.Robot).Margen(arr: 14), Texto("Responden en el Chat IA. La clave se guarda cifrada en el servidor y el proveedor te cobra según su tarifa.", Letra.Menor, C.Suave),
            k.Ias.Length == 0 ? null : EnBaldosas(360, k.Ias.Select(a => Tarjeta(Fila(12, Avatar(a.Alias, null, 38), Columna(0, Texto(a.Alias, Letra.Fuerte), Texto(a.Fallo ?? $"{a.Proveedor} · {a.Modelo}", Letra.Menor, a.Fallo != null ? C.Peligro : C.Suave)).Estira(), Enlace("Quitar", () => Capas.Preguntar($"¿Quitar «{a.Alias}»?", "También se borra su clave.", "Quitar", () => _ = k.Quitar(a)))), relleno: 14)), 2), Boton("Añadir una IA", () => AgregarIA(k), Tono.Borde, Iconos.Nuevo).AlInicio(),
            Rotulo("Servidores MCP", Iconos.Web).Margen(arr: 14), k.Conexiones == null ? AvisoLinea(new("El servidor de conexiones no responde ahora. Lo demás funciona.", true)) : k.Conexiones.Length == 0 ? Texto("No hay conexiones guardadas.", color: C.Suave) : EnBaldosas(360, k.Conexiones.Select(x => Tarjeta(Columna(2, Texto(x.Name, Letra.Fuerte), Texto(x.Url, Letra.Menor, C.Suave, 1), Texto($"{x.Tools?.Length ?? 0} herramientas · probada {Logica.Hace(x.TestedAt).ToLowerInvariant()}", Letra.Menor, C.Suave),
                Fila(4, Enlace("Probar otra vez", () => Conectar(x.Name, x.Url)), Enlace("Eliminar", () => Capas.Preguntar($"¿Eliminar «{x.Name}»?", "Solo se borra de IceGloo.", "Eliminar", () => _ = k.Borrar(x)))).AlInicio().Margen(-8)), relleno: 14)), 2),
            k.Conexiones == null ? null : Boton("Conectar un servidor", () => Conectar("", ""), Tono.Borde, Iconos.Nuevo).AlInicio()]);
    }
    static void AgregarIA(Conectores k)
    {
        k.Modelos = []; k.Aviso = null; var toca = new Marcha(); var proveedor = "gemini"; string? modelo = null; var escribe = false; Campo clave = null!;
        void Olvidar() { modelo = null; k.Modelos = []; toca.Tocar(); }
        clave = new Campo("Clave de API", clave: true, alCambiar: Olvidar); var nombre = new Campo("Nombre en el chat", pista: "Gemini", maximo: 40); var resto = new StackPanel { Spacing = 14 };
        Capas.Hoja("Añadir una IA", Iconos.Robot, cerrar =>
        {
            resto.Children.Add(new Zona(k, () => Elegir("Modelo", [.. k.Modelos.Select(x => (x, x))], modelo, v => { modelo = v; toca.Tocar(); }))); resto.Children.Add(nombre); resto.Children.Add(Interruptor(false, "Puede cambiar archivos", "Del proyecto elegido en el Chat IA. Cada cambio queda en el historial.", v => escribe = v));
            return Columna(14, Elegir("Proveedor", [.. Proveedores.Select(p => (p.Clave, p.Nombre))], proveedor, v => { proveedor = v; Olvidar(); }), clave, Enlace("Conseguir una clave", () => Equipo.Abrir(Proveedores.First(p => p.Clave == proveedor).Llaves)).Margen(-8, -6), new Zona(k, () => AvisoLinea(k.Aviso is { Error: true } a ? a : null)),
                new Zona(k, () => { resto.Visibility = k.Modelos.Length > 0 ? Visibility.Visible : Visibility.Collapsed; return null; }), resto,
                new Zona([k, toca], () => k.Modelos.Length == 0 ? Boton("Comprobar clave", () => _ = k.BuscarModelos(proveedor, clave.Valor), activo: clave.Valor.Trim().Length >= 10, ocupado: k.Ocupado, ancho: true) : Boton("Añadir", () => _ = k.Agregar(nombre.Valor, proveedor, clave.Valor, modelo!, escribe, cerrar), activo: modelo != null, ocupado: k.Ocupado, ancho: true)),
                Texto("Se envía a tu servidor de IceGloo, que la guarda cifrada. En este equipo no se guarda.", Letra.Menor, C.Suave));
        });
    }

    /// <summary>El aviso de una IA que quiere usar la terminal. Sale en Termux y en Chat IA.</summary>
    static FrameworkElement PidePermiso(Termux t, ComandoTerminal x)
    {
        var todo = t.PuedeTodo(x);
        // Entero, aunque sea largo: nadie debe aprobar algo que no ha podido leer.
        var orden = Codigo(Logica.Visible(x.Command), false); orden = new ScrollViewer { Content = orden, MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        return Tarjeta(Columna(10, Chapa("Pide permiso", C.Ambar), Texto($"{x.AuthorName} quiere ejecutar en «{t.Nombres.GetValueOrDefault(x.ProjectId, "proyecto")}»{(x.Folder == "" ? "" : ", carpeta " + Logica.Visible(x.Folder))}:"), orden,
            Texto(x.Decision == "aprobado" ? "Aprobado. Esperando a la terminal…" : x.Decision != null ? "Rechazado. Esperando a la terminal…" : todo ? "Si permites todo, no volverá a preguntarte hasta que cierres el servidor. Puede hacer lo mismo que tú en ese equipo." : "Léelo antes: puede hacer lo mismo que tú en esa terminal.", Letra.Menor, C.Suave),
            x.Decision != null ? null : Fila(10, todo ? Boton("Permitir todo", () => _ = t.PermitirTodo(x), icono: Iconos.Bien, activo: !t.Ocupado) : null, Boton(todo ? "Solo esta vez" : "Aprobar", () => _ = t.Decidir(x, true), todo ? Tono.Borde : Tono.Principal, todo ? null : Iconos.Bien, !t.Ocupado),
                Boton("Rechazar", () => _ = t.Decidir(x, false), Tono.Peligro, Iconos.Cerrar, !t.Ocupado)).AlInicio()), true, 18);
    }

    static readonly (string Orden, string Que)[] Atajos = [("icegloo servir", "Conectar este equipo"), ("icegloo list", "Ver tus proyectos"), ("icegloo pull", "Traer cambios"), ("icegloo status", "Ver qué cambiaste"), ("icegloo push", "Subir cambios"), ("icegloo chat", "Leer el chat"), ("icegloo login --publicar", "Permiso para publicar"), ("icegloo logout", "Cerrar sesión")];
    public static FrameworkElement Termux(Termux t)
    {
        void Guia() => Capas.Hoja("Conecta tu terminal", Iconos.Termux, _ =>
        {
            return Columna(14, Texto("Conecta este PC, tu móvil o los dos. Tus IA trabajarán en el que dejes abierto.", Letra.Menor, C.Suave),
                Texto("En Windows (PowerShell)", Letra.Fuerte), Pasos([("Instala Node (si ya lo tienes, sáltalo) y abre otra ventana:", "winget install OpenJS.NodeJS.LTS"), ("Instala IceGloo:", "irm https://raw.githubusercontent.com/luisjadiel446-pk/icegGoo/main/cli/instalar.ps1 | iex"), ("Abre el servidor y déjalo abierto:", "icegloo servir")]),
                Texto("En Android (Termux) o Linux", Letra.Fuerte), Pasos([("Instala Node (si ya lo tienes, sáltalo):", "pkg install nodejs-lts"), ("Instala IceGloo:", "curl -fsSL https://raw.githubusercontent.com/luisjadiel446-pk/icegGoo/main/cli/instalar.sh | sh"), ("Abre el servidor y déjalo abierto:", "icegloo servir")]),
                Texto("Cuando una IA quiera trabajar, pulsa «Permitir todo» aquí o en Chat IA, o escríbele el código que sale en la terminal. Solo te lo pide una vez, hasta que cierres el servidor.", Letra.Menor, C.Suave),
                Texto("¿Prefieres aprobar cada comando? Dentro de la carpeta de un proyecto: icegloo terminal --web", Letra.Menor, C.Suave));
        }, 620, true);
        FrameworkElement Hecho(ComandoTerminal x)
        {
            var salida = x.Output?.TrimEnd() ?? ""; var (dice, color) = x.Status switch { "terminado" => x.ExitCode == 0 ? ("Terminado", C.Verde) : ($"Terminó con el código {x.ExitCode}", C.Peligro), "ejecutando" => ("Ejecutando…", C.Ambar), "rechazado" => ("Rechazado", C.Peligro), _ => ("Caducó sin respuesta", C.Suave) };
            // Salidas muy largas: se enseña el final, que es donde suele estar el resultado.
            return Columna(2, Texto("$ " + Logica.Visible(x.Command), Letra.Menor, C.Acento, mono: true, seleccionable: true), salida == "" ? null : Texto((salida.Length > 3000 ? "…" : "") + Logica.Visible(salida[Math.Max(0, salida.Length - 3000)..].Replace("\t", "    ")), Letra.Menor, mono: true, seleccionable: true), Texto($"{dice} · {Logica.Hora(x.CreatedAt)}", Letra.Etiqueta, color));
        }
        return Pagina(t, "Termux", "Tus IA trabajan en tu equipo, con tu permiso.", () => [
            Tarjeta(Fila(14, Icono(Iconos.Termux, 26, t.Abiertas.Length == 0 ? C.Suave : C.Verde), Columna(0, Texto(t.Abiertas.Length == 0 ? "Sin terminal abierta" : "Terminal conectada", Letra.Fuerte), Texto(t.Abiertas.Length == 0 ? "Ábrela en tu PC o en Termux con «icegloo servir»." : string.Join(", ", t.Abiertas.Select(a => a.Nombre + (a.Equipo != "" ? " · " + a.Equipo : a.Aislada ? " (aislada)" : ""))), Letra.Menor, C.Suave)).Estira(), Enlace("Cómo conectar", Guia)), t.Abiertas.Length > 0),
            .. t.Pendientes.Select(x => PidePermiso(t, x)),
            t.Permisos.Length == 0 ? null : Tarjeta(Columna(10, [Texto("Pueden trabajar sin preguntar", Letra.Fuerte), Texto("Hasta que cierres el servidor o se lo quites.", Letra.Menor, C.Suave),
                .. t.Permisos.Select(x => Fila(12, Avatar(x.Name, null, 34), Texto(x.Name, Letra.Cuerpo, lineas: 1).Estira(), Boton("Quitar", () => _ = t.QuitarPermiso(x), Tono.Peligro, activo: !t.Ocupado)))])),
            new Baldosas { Minimo = 0, Espacio = 8 }.Con(b => { foreach (var (orden, que) in Atajos) b.Children.Add(Pulsable(Caja(Columna(0, Texto(orden, Letra.Menor, mono: true, lineas: 1), Texto(que + " · copiar", Letra.Etiqueta, C.Suave, 1)), C.Panel, borde: C.Linea).Con(c => c.Padding = new(12, 8, 12, 8)), $"Copiar {orden}", () => { Equipo.Copiar(orden); t.Aviso = new("Copiado: " + orden); })); }),
            Caja(Columna(14, t.Hechos.Length == 0 ? [Texto("Aquí saldrán los comandos que pidan tus IA.", Letra.Menor, C.Suave, mono: true)] : t.Hechos.Select(Hecho)), C.Campo, 18, C.Linea, new(14)),
            Tarjeta(Interruptor(t.Automaticos, "Consultas sin preguntar", "Aprueba solo: pwd, ls, ls -l, ls -la, date, uptime, uname -a y df -h. Todo lo demás te lo sigue pidiendo.", si =>
            {
                if (si == t.Automaticos) return; if (!si) { _ = t.PonerAutomaticos(false); return; }
                t.Aviso = new("Falta confirmarlo para activarlo."); // Vuelve a dibujar el interruptor como estaba.
                Capas.Preguntar("¿Aprobar consultas sin preguntar?", "Tus IA podrán ver qué archivos hay en la carpeta del proyecto y datos básicos del sistema sin pedirte permiso. No pueden cambiar nada con esos comandos.", "Activar", () => { t.Aviso = null; _ = t.PonerAutomaticos(true); }, false);
            }, !t.Ocupado))], recargar: false).CadaTanto(4000, () => t.Ocupado ? Task.CompletedTask : t.Cargar(t.Lista));
    }

    static readonly (string Version, string Fecha, string[] Cambios)[] Cambios =
    [
        ("3.0 beta", "2 ene 2027", ["Las apps de la Store se guardan en su propio almacén, así puede descargarlas más gente.", "Créditos: 1.000 cada mes para crear APK y programas, publicar en la Store y usar tus IA. Mira cuántos te quedan y para qué alcanzan en Planes.", "Menú de la cuenta al pulsar tu foto.", "Más seguridad: lo publicado en la Store no se puede cambiar después de revisarlo, solo valora quien lo ha usado y la terminal avisa de todo lo que alcanza.", "Conecta tu PC o tu móvil con «icegloo servir»: autorizas a una IA una vez y trabaja en la terminal sin preguntarte cada comando.", "Da o quita ese permiso desde Chat IA, Termux o el chat de la propia IA.", "Apps para iPhone y Mac.", "Modo sin conexión: sigue en Studio, en tus extensiones y en las páginas que ya abriste. Lo que cambies se sube al volver internet.", "Pulsa Claude, ChatGPT, Cursor u otra IA en Conectores y se abre donde se añade IceGloo.", "La app te avisa cuando hay una versión nueva, también cerrada.", "Los enlaces compartidos de la Store se abren en la app.", "Icono nuevo.", "Extensiones ligeras: cambian los colores, ponen paneles en Inicio o suman herramientas a Studio.", "Extensiones pesadas: programas completos con su propio diseño y ventana. Puedes ponerles un icono y abrirlas fuera de IceGloo.", "Tú decides qué ve cada extensión, a qué sitios se conecta y si te registras en ella.", "App de Windows nueva, escrita en C#: ya no es la web por dentro.", "Diseño v2.5 en todas las secciones, con tema claro.", "Studio con explorador, colores y la página en vivo al lado del código.", "Busca secciones y proyectos con Ctrl+K.", "Roles en los grupos: administrador, editor y lector.", "Crea programas de Windows desde Studio (cupo compartido: 1 de Windows o 2 APK cada 3 días).", "Los APK y programas se revisan antes de salir en la Store.", "Verificación en dos pasos y sesiones activas.", "Consultas de terminal sin preguntar (apagado por defecto)."]),
        ("2.0", "31 dic 2026", ["Diseño nuevo en toda la aplicación.", "Apps para Windows y Android.", "Pantallas de Inicio, Colaborar, Analíticas e Historial.", "Vista previa en vivo en Studio.", "Aprueba los comandos de tus IA desde la app (icegloo terminal --web).", "Si falla la conexión, Studio reintenta guardar."]),
        ("1.3", "31 dic 2026", ["Crea un programa de Windows (.exe) de tu proyecto desde Studio.", "Cupo compartido cada 3 días: 1 de Windows o 2 APK de Android."]),
        ("1.2", "30 dic 2026", ["Crea un APK de tu proyecto desde Studio (2 cada 3 días)."]),
        ("1.1", "30 dic 2026", ["La terminal ya no aísla por defecto (se activa con --aislar).", "Las IA pueden dejar servidores encendidos y apagarlos, con tu permiso.", "Sin límite de 2 minutos."]),
        ("1.0", "30 dic 2026", ["Cuentas de administración protegidas."]),
        ("0.9", "30 dic 2026", ["Secciones nuevas: Biblioteca, Grupos, Novedades y Cuenta.", "Nombre de usuario y foto de perfil.", "Cambio de correo y de clave."]),
        ("0.8", "30 dic 2026", ["Conectores rediseñado, con atajos para conectar cada IA y la terminal."]),
        ("0.7", "30 dic 2026", ["Las IA pueden pedir comandos en tu terminal; tú apruebas cada uno."]),
        ("0.6", "29 dic 2026", ["El equipo de IA trabaja por proyecto.", "Studio nuevo con explorador, pestañas y chat."]),
        ("0.5", "29 dic 2026", ["Guía para las IA.", "Borrar, renombrar y publicar APK desde los conectores y la terminal."]),
        ("0.4", "28 dic 2026", ["Equipo de IA con memoria, tareas, historial y chat en tiempo real.", "IA por API."]),
        ("0.3", "28 dic 2026", ["Chat y conector MCP propio con inicio de sesión."]),
        ("0.2", "27 dic 2026", ["Visor completo, apartados en la Store y proyectos Team."]),
        ("0.1", "27 dic 2026", ["Studio, Store y publicación de páginas."]),
    ];
    public static FrameworkElement Novedades() => EnPagina(Columna(12, [Titular("Novedades", "Lo que ha ido cambiando en IceGloo.").Margen(aba: 6), .. Cambios.Select((n, i) => Tarjeta(Columna(8, [Fila(10, Texto("Versión " + n.Version, Letra.Seccion).Estira(), i == 0 ? Chapa("Última") : Texto(n.Fecha, Letra.Etiqueta, C.Suave)), .. n.Cambios.Select(x => Fila(10, Icono(Iconos.Bien, 15, C.Acento).Arriba().Margen(arr: 3), Texto(x).Estira()))]), i == 0, 18))]), 860);

    public static FrameworkElement Administracion(Admin a)
    {
        Campo busca = null!; void Ya() { a.Busca = busca.Valor.Trim(); _ = a.Cargar(); } busca = new Campo(null, pista: "Título, autor, correo o usuario", nombre: "Buscar", alTerminar: Ya);
        var caja = Fila(10, busca.Estira(), Boton("Buscar", Ya, Tono.Borde));
        var fijo = Columna(14, new Zona(a, () => a.Totales is not { } t ? null : EnBaldosas(130, new[] { ("Cuentas", t.Users), ("Suspendidas", t.Suspended), ("Publicaciones", t.Items), ("Por revisar", t.Pending) }.Select((x, i) => Caja(Columna(0, Texto(Logica.Numero(x.Item2), Letra.Titulo, lineas: 1), Texto(x.Item1, Letra.Etiqueta, C.Suave, 1)), C.Panel, 14, i == 3 && x.Item2 > 0 ? Tema.Con(C.Ambar, .7) : C.Linea)), 4)),
            new Zona(a, () => Filtros(["Revisión", "Extensiones", "Store", "Cuentas", "Registro"], (int)a.Pestana, i => { busca.Valor = ""; a.Ver((PestanaAdmin)i); })), new Zona(a, () => { caja.Visibility = a.Pestana is PestanaAdmin.Store or PestanaAdmin.Cuentas ? Visibility.Visible : Visibility.Collapsed; return null; }), caja);
        return Pagina(a, "Administración", "Moderación de la Store, cuentas y registro.", () => a.Pestana switch
        {
            PestanaAdmin.Cuentas => [EnBaldosas(380, a.Cuentas.Select(x => Tarjeta(Fila(12, Avatar(x.Username, null, 38), Columna(0, Texto(string.IsNullOrEmpty(x.Username) ? "Sin nombre" : x.Username, Letra.Fuerte), Texto(x.Email, Letra.Menor, C.Suave, 1)).Estira(), !string.IsNullOrEmpty(x.Username) && a.Pros.Contains(x.Username) ? Chapa("Pro") : null, x.Suspended ? Chapa("Suspendida", C.Peligro) : null, MenuPuntos("Opciones de " + x.Username, [
                new("Enviar recuperación", () => Capas.Preguntar("¿Enviar recuperación?", x.Email + " recibirá un correo para cambiar su contraseña.", "Enviar", () => _ = a.Recuperar(x), false)),
                new("Cambiar correo", () => Capas.Pedir("Cambiar correo", "Correo nuevo", "Cambiar", c => { if (!Logica.CorreoValido(c)) return "Escribe un correo válido."; _ = a.PonerCorreo(x, c); return null; }, detalle: $"Comprueba antes que es la misma persona: quien controle el correo nuevo tendrá la cuenta de {x.Email}.")),
                .. string.IsNullOrEmpty(x.Username) ? Array.Empty<Opcion>() : [a.Pros.Contains(x.Username) ? new("Quitar Pro", () => Capas.Preguntar($"¿Quitar Pro a @{x.Username}?", "Volverá a 1.000 créditos al mes desde ahora. Lo que ya ha gastado cuenta.", "Quitar", () => _ = a.Pro(x.Username, false))) : new("Dar Pro", () => Capas.Preguntar($"¿Dar Pro a @{x.Username}?", "Tendrá 3.000 créditos al mes desde ahora, sin pagar.", "Dar Pro", () => _ = a.Pro(x.Username, true), false))],
                new("Restablecer perfil", () => Capas.Preguntar("¿Quitar su nombre y su foto?", x.Email, "Restablecer", () => _ = a.Restablecer(x))),
                new(x.Suspended ? "Reactivar" : "Suspender", () => Capas.Preguntar(x.Suspended ? "¿Reactivar la cuenta?" : "¿Suspender la cuenta?", x.Suspended ? x.Email : x.Email + " no podrá entrar y sus IA pierden el acceso.", x.Suspended ? "Reactivar" : "Suspender", () => _ = a.Suspender(x), !x.Suspended), !x.Suspended)])), relleno: 14)), 2)],
            PestanaAdmin.Extensiones => [a.Envios.Length == 0 ? Vacio(Iconos.Pieza, "Nada por revisar", "Lo que manden los desarrolladores aparecerá aquí.") : EnBaldosas(400, a.Envios.Select(x => Recibida(a, x)), 2),
                Fila(12, Columna(2, Rotulo("Desarrolladores"), Texto("Solo ellos y administración pueden crear extensiones.", Letra.Menor, C.Suave)).Estira(), Boton("Nombrar", () => Capas.Pedir("Nombrar desarrollador", "Nombre de usuario", "Nombrar", u => { _ = a.Desarrollador(u, true); return null; }, detalle: "Podrá crear extensiones. Lo que mande pasará por esta revisión."), Tono.Borde, Iconos.Nuevo, !a.Ocupado)).Margen(arr: 14),
                EnBaldosas(380, a.Desarrolladores.Select(d => Tarjeta(Fila(12, Avatar(d.Username, null, 38), Columna(0, Texto("@" + d.Username, Letra.Fuerte), Texto("Desde " + Logica.Hace(d.CreatedAt).ToLowerInvariant(), Letra.Menor, C.Suave)).Estira(),
                    Boton("Quitar", () => Capas.Preguntar($"¿Quitar el rol a @{d.Username}?", "No podrá publicar más extensiones. Las que ya están en la Store siguen; puedes retirarlas aparte.", "Quitar", () => _ = a.Desarrollador(d.Username, false)), Tono.Peligro, activo: !a.Ocupado)), relleno: 14)), 2)],
            PestanaAdmin.Registro => [Boton("Exportar a CSV", () => { a.Aviso = null; _ = a.Exportar(async filas => { if (await Equipo.Guardar($"icegloo-registro-{DateTime.Now:yyyy-MM-dd}", ".csv", Logica.RegistroCsv(filas))) a.Aviso = new("Registro guardado."); }); }, Tono.Borde, Iconos.Descargar, ocupado: a.Ocupado).AlInicio(),
                .. a.Registro.Select(x => Fila(12, new Border { Width = 8, Height = 8, CornerRadius = new(4), Background = B(C.Acento) }.Arriba().Margen(arr: 7), Columna(0, Texto($"admin{x.Slot} · {x.Action}", Letra.Fuerte), string.IsNullOrWhiteSpace(x.Target) ? null : Texto(x.Target, Letra.Menor, C.Suave), Texto(Logica.Hora(x.CreatedAt), Letra.Etiqueta, C.Suave)).Estira()))],
            _ => a.Articulos.Length == 0 ? [Vacio(Iconos.Escudo, a.Pestana == PestanaAdmin.Revision ? "Nada por revisar" : "Sin resultados", a.Pestana == PestanaAdmin.Revision ? "Los APK y programas nuevos aparecerán aquí." : "Prueba con otra búsqueda.")] : [EnBaldosas(400, a.Articulos.Select(x => Articulo(a, x)), 2)],
        }, fijo);
    }
    /// <summary>Una extensión que espera revisión: qué pide, probarla y leer su código.</summary>
    static FrameworkElement Recibida(Admin a, Envio x) => Tarjeta(Columna(10, Fila(8, Texto(x.Name, Letra.Seccion, lineas: 1).Estira(), Chapa(x.Pesada ? "Pesada" : "Ligera", x.Pesada ? C.Morado : C.Acento)),
        Texto($"@{a.Autores.GetValueOrDefault(x.OwnerId)?.Username ?? "?"}{(x.Version == "" ? "" : " · versión " + x.Version)} · {Logica.Hace(x.UpdatedAt).ToLowerInvariant()}", Letra.Menor, C.Suave), x.Description == "" ? null : Texto(x.Description, Letra.Menor),
        Texto(x.Permissions.Length == 0 ? "No pide permisos." : "Pide: " + string.Join("; ", x.Permissions.Select(Extensible.Detalle)) + ".", Letra.Menor, C.Ambar),
        Fila(10, Boton("Probar", () => _ = a.Probar(x, Marco.Ver), Tono.Borde, Iconos.Jugar, !a.Ocupado), Boton("Código", () => _ = a.Codigo(x, archivos => Capas.Hoja("Código de " + x.Name, Iconos.Archivo, _ => Columna(12, archivos.OrderBy(f => f.Key, StringComparer.Ordinal).SelectMany(f => new UIElement[] { Texto(f.Key, Letra.Fuerte), Codigo(f.Value.StartsWith("data:") ? $"Imagen o archivo de {f.Value.Length / 1365 + 1} KB" : f.Value.Length > 60_000 ? f.Value[..60_000] + "…" : f.Value, false) })), 820)), Tono.Borde, Iconos.Archivo, !a.Ocupado)).AlInicio(),
        Fila(10, Boton("Aprobar", () => Capas.Preguntar($"¿Aprobar «{x.Name}»?", "Saldrá en la Store, y quien ya la tenga recibirá esta versión.", "Aprobar", () => _ = a.Revisar(x, true), false), icono: Iconos.Bien, activo: !a.Ocupado),
            Boton("Rechazar", () => Capas.Pedir($"Rechazar «{x.Name}»", "Motivo", "Rechazar", m => { if (m.Length > 300) return "Usa 300 letras como máximo."; _ = a.Revisar(x, false, m); return null; }, detalle: "Lo verá su autor.", lineas: 2), Tono.Peligro, Iconos.Cerrar, !a.Ocupado)).AlInicio()), relleno: 18);
    static FrameworkElement Articulo(Admin a, ArticuloAdmin x) => Tarjeta(Columna(10, Fila(8, Texto(x.Title, Letra.Seccion, lineas: 1).Estira(), x.Hidden ? Chapa("Retirada", C.Peligro) : x.Review == "pendiente" ? Chapa("Por revisar", C.Ambar) : x.Review == "rechazado" ? Chapa("Rechazada", C.Peligro) : null),
        Texto($"{Logica.Tipo(x.Category)}{(x.Version == "" ? "" : " " + x.Version)} · @{(string.IsNullOrEmpty(x.Owner) ? "?" : x.Owner)} · {Logica.Hace(x.CreatedAt).ToLowerInvariant()}", Letra.Menor, C.Suave), x.Description == "" ? null : Texto(x.Description, Letra.Menor, lineas: 4),
        x.Review != "pendiente" ? null : Texto("IceGloo no analiza virus. Descárgalo y pruébalo antes de aprobar.", Letra.Menor, C.Ambar), x.Review != "pendiente" || a.Enlace(x) is not { } e ? null : Boton("Descargar para probar", () => Equipo.Abrir(e), Tono.Borde, Iconos.Descargar).AlInicio(),
        x.Review == "pendiente" ? Fila(10, Boton("Aprobar", () => Capas.Preguntar($"¿Aprobar «{x.Title}»?", "Cualquiera podrá descargarla desde la Store.", "Aprobar", () => _ = a.Revisar(x, true), false), icono: Iconos.Bien, activo: !a.Ocupado),
            Boton("Rechazar", () => Capas.Pedir($"Rechazar «{x.Title}»", "Motivo", "Rechazar", m => { if (m.Length > 300) return "Usa 300 letras como máximo."; _ = a.Revisar(x, false, m); return null; }, detalle: "Lo verá su autor.", lineas: 2), Tono.Peligro, Iconos.Cerrar, !a.Ocupado)).AlInicio()
        : Fila(10, Boton(x.Hidden ? "Restaurar" : "Retirar", () => Capas.Preguntar(x.Hidden ? $"¿Restaurar «{x.Title}»?" : $"¿Retirar «{x.Title}»?", x.Hidden ? "Volverá a verse en la Store." : "Solo la verá su autor.", x.Hidden ? "Restaurar" : "Retirar", () => _ = a.Ocultar(x), !x.Hidden), Tono.Borde, Iconos.Retirar), Boton("Borrar", () => Capas.Preguntar($"¿Borrar «{x.Title}»?", "Se borran también sus archivos. No se puede deshacer.", "Borrar", () => _ = a.Borrar(x)), Tono.Peligro, Iconos.Borrar)).AlInicio()), relleno: 18);
}
