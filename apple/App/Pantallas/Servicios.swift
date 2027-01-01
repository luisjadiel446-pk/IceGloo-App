import SwiftUI

private let entrar: (String, String?) = ("Inicia sesión en IceGloo cuando te lo pida y elige los permisos.", nil)
private let mcp = Servidor.conector
private struct Guia: Identifiable { var nombre: String; var donde: String; var pasos: [(String, String?)]; var nota: String?; var abrir: String?; var id: String { nombre } }
private let pega: (String, String?) = ("Pega la dirección. Ya está copiada:", mcp)
@MainActor private let guias: [Guia] = {
    var g = [
        Guia(nombre: "Claude", donde: "App y web", pasos: [("Claude se abre con IceGloo ya escrito: confirma con «Add».", nil), entrar, ("En un chat, activa IceGloo desde el botón +.", nil)], nota: "Si la ventana sale vacía, pega la dirección: ya está copiada. El plan gratis de Claude solo admite un conector propio.", abrir: Enlaces.claude),
        Guia(nombre: "ChatGPT", donde: "Web", pasos: [("En «Plugins», toca + y elige «Add custom MCP server».", nil), pega, entrar], nota: "Según OpenAI, es para cuentas Business, Enterprise y Edu, y solo en la web.", abrir: "https://chatgpt.com/plugins"),
        Guia(nombre: "Gemini", donde: "Web", pasos: [("Abre Ajustes → «Connected Apps» y busca «Custom apps».", nil), pega, entrar], nota: "Solo con cuenta personal, desde la web y, por ahora, con Gemini en inglés.", abrir: "https://gemini.google.com/apps"),
        Guia(nombre: "Grok", donde: "Web", pasos: [("Toca «New Connector» y elige «Custom».", nil), pega, entrar], nota: "Suele pedir un plan de pago.", abrir: "https://grok.com/connectors"),
        Guia(nombre: "Mistral", donde: "Le Chat, web", pasos: [("Toca «Add Connector» y abre «Custom MCP Connector».", nil), pega, ("De nombre pon icegloo, sin espacios.", nil), entrar], abrir: "https://chat.mistral.ai/connections"),
        Guia(nombre: "Perplexity", donde: "Web", pasos: [("Elige «Add custom» → «Add MCP connector» y marca «Remote».", nil), pega, entrar], nota: "Necesita un plan de pago.", abrir: "https://www.perplexity.ai/account/connectors"),
    ]
    #if os(macOS)
    g += [
        Guia(nombre: "Cursor", donde: "Editor", pasos: [("Cursor se abre con IceGloo ya escrito: confirma con «Install».", nil), entrar], nota: "Cursor tiene que estar instalado en este Mac.", abrir: Enlaces.cursor),
        Guia(nombre: "VS Code", donde: "Editor", pasos: [("VS Code se abre con IceGloo ya escrito: confirma con «Install».", nil), entrar], nota: "VS Code tiene que estar instalado en este Mac.", abrir: Enlaces.vsCode),
    ]
    #endif
    g += [
        Guia(nombre: "Claude Code", donde: "Terminal", pasos: [("Añade IceGloo:", "claude mcp add --transport http --scope user icegloo \(mcp)"), ("Abre Claude Code, escribe este comando y entra en icegloo:", "/mcp"), entrar]),
        Guia(nombre: "Gemini CLI", donde: "Terminal", pasos: [("Añade IceGloo:", "gemini mcp add --transport http --scope user icegloo \(mcp)"), ("Abre Gemini CLI y escribe:", "/mcp auth icegloo"), entrar]),
        Guia(nombre: "Codex CLI", donde: "Terminal", pasos: [("Añade IceGloo:", "codex mcp add icegloo --url \(mcp)"), ("Inicia sesión:", "codex mcp login icegloo"), entrar]),
        Guia(nombre: "Otra app", donde: "Cualquiera con MCP", pasos: [("Busca «MCP» en los ajustes de tu app y añade un servidor remoto (Streamable HTTP, con OAuth).", nil), ("Si pide la dirección:", mcp), ("Si pide un archivo de configuración:", "{\n  \"mcpServers\": {\n    \"icegloo\": { \"url\": \"\(mcp)\" }\n  }\n}"), entrar]),
    ]
    return g
}()
private let proveedores = [("gemini", "Gemini"), ("openai", "OpenAI"), ("anthropic", "Anthropic"), ("openrouter", "OpenRouter"), ("groq", "Groq")]
private let claves = ["gemini": "https://aistudio.google.com/apikey", "openai": "https://platform.openai.com/api-keys", "anthropic": "https://console.anthropic.com/settings/keys", "openrouter": "https://openrouter.ai/keys", "groq": "https://console.groq.com/keys"]
@MainActor private func conectar(_ g: Guia, _ k: Conectores) {
    guard let e = g.abrir else { return }; Equipo.copiar(mcp)
    if e.hasPrefix("https:") { if !Equipo.abrir(e) { k.fallo("No se ha podido abrir el navegador.") } } else { Task { if !(await Equipo.abrirApp(e)) { k.fallo("\(g.nombre) no está instalado en \(Equipo.aparato).") } } }
}

struct PantallaConectores: View {
    let k: Conectores
    @Environment(\.colores) private var c
    @State private var guia: Guia?; @State private var pregunta: Pregunta?; @State private var agregando = false; @State private var conectando: Servidor_?
    fileprivate struct Servidor_: Identifiable { var nombre: String; var url: String; var id: String { url } }
    var body: some View {
        Pagina(k, "Conectores", "Conecta tus IA y otros servicios.") {
            TituloSeccion("Usa IceGloo desde tu IA", .conectores); T("Toca tu IA y se abre donde se añade el conector.", .menor, c.suave)
            Rejilla { ForEach(guias) { g in Tarjeta(relleno: 14, alPulsar: { guia = g; conectar(g, k) }) { T(g.nombre, .fuerte, lineas: 1); T(g.donde, .menor, c.suave, lineas: 1) } } }
            TituloSeccion("Apps con acceso a tu cuenta", .llave).padding(.top, 8)
            if k.apps.isEmpty { T("Ninguna app tiene acceso.", .cuerpo, c.suave) }
            ForEach(k.apps) { a in let n = a.clientName ?? "IA"
                conAvatar(n, "Puede " + ["leer", a.canWrite ? "escribir" : nil, a.canPublish ? "publicar" : nil].compactMap { $0 }.joined(separator: ", ") + " · " + (a.lastUsedAt.map { "usada " + Logica.hace($0).lowercased() } ?? "sin usar")) { pregunta = Pregunta("¿Quitar el acceso a \(n)?", "Tendrás que volver a conectarla para usarla con IceGloo.", "Quitar") { k.revocar(a) } }
            }
            TituloSeccion("IA con tu clave de API", .robot).padding(.top, 8); T("Responden en el Chat IA. La clave se guarda cifrada en el servidor y el proveedor te cobra según su tarifa.", .menor, c.suave)
            ForEach(k.ias) { a in conAvatar(a.alias, a.fallo ?? "\(a.proveedor ?? "") · \(a.modelo ?? "")", a.fallo != nil) { pregunta = Pregunta("¿Quitar «\(a.alias)»?", "También se borra su clave.", "Quitar") { k.quitar(a) } } }
            Boton("Añadir una IA", .borde, icono: .nuevo, lleno: true) { k.modelos = []; k.aviso = nil; agregando = true }
            servidores
        }.task { k.cargar(callada: k.lista) }.preguntar($pregunta)
            .hoja($guia) { g in
                TituloSeccion("Conectar \(g.nombre)")
                ForEach(Array(g.pasos.enumerated()), id: \.offset) { i, p in VStack(alignment: .leading, spacing: 8) { T("\(i + 1). \(p.0)"); if let t = p.1 { Codigo(t) } } }
                if let n = g.nota { T(n, .menor, c.suave) }; if k.aviso?.error == true { AvisoLinea(k.aviso) }; if g.abrir != nil { Boton("Abrir otra vez", icono: .web, lleno: true) { conectar(g, k) } }
            }.hoja($agregando) { AgregarIA(k: k) }.hoja($conectando) { NuevoServidor(k: k, nombre: $0.nombre, url: $0.url) }
    }
    @ViewBuilder private var servidores: some View {
        TituloSeccion("Servidores MCP", .web).padding(.top, 8)
        if let l = k.conexiones {
            if l.isEmpty { T("No hay conexiones guardadas.", .cuerpo, c.suave) }
            ForEach(l) { x in
                Tarjeta(relleno: 14) {
                    T(x.name, .fuerte); T(x.url, .menor, c.suave, lineas: 1); T("\(x.tools.count) herramientas · probada \(Logica.hace(x.testedAt).lowercased())", .menor, c.suave)
                    HStack(spacing: 8) { Enlace("Probar otra vez") { nuevo(x.name, x.url) }; Enlace("Eliminar") { pregunta = Pregunta("¿Eliminar «\(x.name)»?", "Solo se borra de IceGloo.", "Eliminar") { k.borrar(x) } } }.padding(.leading, -6)
                }
            }
            Boton("Conectar un servidor", .borde, icono: .nuevo, lleno: true) { nuevo("", "") }
        } else { AvisoLinea(Aviso("El servidor de conexiones no responde ahora. Lo demás funciona.", error: true)) }
    }
    private func nuevo(_ n: String, _ u: String) { k.prueba = nil; k.aviso = nil; conectando = Servidor_(nombre: n, url: u) }
    private func conAvatar(_ n: String, _ d: String, _ mal: Bool = false, _ quitar: @escaping () -> Void) -> some View { Tarjeta(relleno: 14) { HStack(spacing: 12) { Avatar(n, nil, 38); VStack(alignment: .leading, spacing: 0) { T(n, .fuerte, lineas: 1); T(d, .menor, mal ? c.peligro : c.suave) }.frame(maxWidth: .infinity, alignment: .leading); Enlace("Quitar", alPulsar: quitar) } } }
}
private struct NuevoServidor: View {
    let k: Conectores; @State var nombre: String; @State var url: String
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    var body: some View {
        let bien = k.prueba?.url == url.limpia ? k.prueba?.datos : nil
        TituloSeccion("Conectar un servidor MCP", .web); T("Se prueba antes de guardar. Solo se leen sus herramientas.", .menor, c.suave)
        Campo("Nombre", Binding(get: { nombre }, set: { nombre = $0.corta(60) })); Campo("Dirección", $url, pista: "https://…/mcp", teclado: .enlace); if k.aviso?.error == true { AvisoLinea(k.aviso) }
        if let bien { AvisoLinea(Aviso("\(bien.serverName) \(bien.serverVersion) responde con \(bien.tools.count) herramientas.")); ForEach(Array(bien.tools.prefix(8).enumerated()), id: \.offset) { T("• \($0.element.name)", .menor, c.suave) } }
        Boton(bien == nil ? "Probar" : "Guardar", activo: url.limpia.hasPrefix("https://"), ocupado: k.ocupado, lleno: true) { if bien == nil { k.probar(url) } else { k.guardar(nombre) { cerrar() } } }
    }
}
private struct AgregarIA: View {
    let k: Conectores
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    @State private var proveedor = "gemini"; @State private var nombre = ""; @State private var clave = ""; @State private var modelo: String?; @State private var escribe = false
    private func olvidar() { k.modelos = []; modelo = nil }
    var body: some View {
        TituloSeccion("Añadir una IA", .robot); Elegir("Proveedor", proveedores, proveedor) { proveedor = $0; olvidar() }
        Campo("Clave de API", Binding(get: { clave }, set: { if $0 != clave { clave = $0; olvidar() } }), clave: true, teclado: .usuario); Enlace("Conseguir una clave") { Equipo.abrir(claves[proveedor]) }.padding(.leading, -6); if k.aviso?.error == true { AvisoLinea(k.aviso) }
        if k.modelos.isEmpty { Boton("Comprobar clave", activo: clave.limpia.count >= 10, ocupado: k.ocupado, lleno: true) { k.buscarModelos(proveedor, clave) } }
        else {
            Elegir("Modelo", k.modelos.map { ($0, $0) }, modelo) { modelo = $0 }; Campo("Nombre en el chat", Binding(get: { nombre }, set: { nombre = $0.corta(40) }), pista: "Gemini")
            Interruptor(titulo: "Puede cambiar archivos", detalle: "Del proyecto elegido en el Chat IA. Cada cambio queda en el historial.", activo: escribe) { escribe = $0 }
            Boton("Añadir", activo: modelo != nil, ocupado: k.ocupado, lleno: true) { if let modelo { k.agregar(nombre, proveedor, clave, modelo, escribe) { cerrar() } } }
        }
        T("Se envía a tu servidor de IceGloo, que la guarda cifrada.", .menor, c.suave)
    }
}

private let bajar = "curl -fsSL https://raw.githubusercontent.com/luisjadiel446-pk/icegGoo/main/cli/instalar.sh | sh"
private let pasosMac = [("Instala Node desde nodejs.org o con Homebrew (si ya lo tienes, sáltalo):", "brew install node"), ("Instala IceGloo:", bajar), ("Abre el servidor y déjalo abierto:", "~/.local/bin/icegloo servir")]
private let pasosAndroid = [("Instala Node (si ya lo tienes, sáltalo):", "pkg install nodejs-lts"), ("Instala IceGloo:", bajar), ("Abre el servidor y déjalo abierto:", "icegloo servir")]
private let pasosPc = [("Instala Node (si ya lo tienes, sáltalo) y abre otra ventana:", "winget install OpenJS.NodeJS.LTS"), ("Instala IceGloo:", "irm https://raw.githubusercontent.com/luisjadiel446-pk/icegGoo/main/cli/instalar.ps1 | iex"), ("Abre el servidor y déjalo abierto:", "icegloo servir")]
private let ordenes = [("icegloo servir", "Conectar este equipo"), ("icegloo list", "Ver tus proyectos"), ("icegloo pull", "Traer cambios"), ("icegloo status", "Ver qué cambiaste"), ("icegloo push", "Subir cambios"), ("icegloo chat", "Leer el chat"), ("icegloo login --publicar", "Permiso para publicar"), ("icegloo logout", "Cerrar sesión")]

/// El aviso de una IA que quiere usar la terminal. Sale en Termux y en Chat IA.
struct PidePermiso: View {
    let t: Termux; let x: ComandoTerminal
    @Environment(\.colores) private var c
    var body: some View {
        let todo = t.puedeTodo(x), orden = Logica.visible(x.command)
        Tarjeta(luz: true, espacio: 10) {
            Chapa("Pide permiso", c.ambar); T("\(x.authorName) quiere ejecutar en «\(t.nombres[x.projectId] ?? "proyecto")»\(x.folder.isEmpty ? "" : ", carpeta " + Logica.visible(x.folder)):")
            // Entero, aunque sea largo: nadie debe aprobar algo que no ha podido leer.
            ViewThatFits(in: .vertical) { Codigo(orden, copiar: false); ScrollView { Codigo(orden, copiar: false) } }.frame(maxHeight: 180).fixedSize(horizontal: false, vertical: true)
            T(x.decision == "aprobado" ? "Aprobado. Esperando a la terminal…" : x.decision != nil ? "Rechazado. Esperando a la terminal…" : todo ? "Si permites todo, no volverá a preguntarte hasta que cierres el servidor. Puede hacer lo mismo que tú en ese equipo." : "Léelo antes: puede hacer lo mismo que tú en esa terminal.", .menor, c.suave)
            if x.decision == nil {
                if todo { Boton("Permitir todo", icono: .bien, activo: !t.ocupado, lleno: true) { t.permitirTodo(x) } }
                HStack(spacing: 10) { Boton(todo ? "Solo esta vez" : "Aprobar", todo ? .borde : .principal, icono: todo ? nil : .bien, activo: !t.ocupado, lleno: true) { t.decidir(x, true) }; Boton("Rechazar", .peligro, icono: .cerrar, activo: !t.ocupado, lleno: true) { t.decidir(x, false) } }
            }
        }
    }
}
struct PantallaTermux: View {
    let t: Termux
    @Environment(\.colores) private var c
    @State private var guia = false; @State private var pregunta: Pregunta?
    var body: some View {
        Pagina(t, "Termux", "Tus IA trabajan en tu equipo, con tu permiso.", recargar: false) {
            Tarjeta(luz: !t.abiertas.isEmpty) {
                HStack(spacing: 12) {
                    Icono(.termux, 26, t.abiertas.isEmpty ? c.suave : c.verde)
                    VStack(alignment: .leading, spacing: 0) { T(t.abiertas.isEmpty ? "Sin terminal abierta" : "Terminal conectada", .fuerte); T(t.abiertas.isEmpty ? "Ábrela en un Mac, un PC o Termux con «icegloo servir»." : t.abiertas.map { $0.nombre + (!$0.equipo.isEmpty ? " · " + $0.equipo : $0.aislada ? " (aislada)" : "") }.joined(separator: ", "), .menor, c.suave) }.frame(maxWidth: .infinity, alignment: .leading)
                    Enlace("Cómo conectar") { guia = true }
                }
            }
            ForEach(t.pendientes) { PidePermiso(t: t, x: $0) }
            if !t.permisos.isEmpty {
                Tarjeta(espacio: 10) {
                    T("Pueden trabajar sin preguntar", .fuerte); T("Hasta que cierres el servidor o se lo quites.", .menor, c.suave)
                    ForEach(t.permisos, id: \.clientId) { x in HStack(spacing: 12) { Avatar(x.name, nil, 34); T(x.name, .cuerpo, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); Boton("Quitar", .peligro, activo: !t.ocupado) { t.quitarPermiso(x) } } }
                }
            }
            ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 8) { ForEach(ordenes, id: \.0) { o in Button { Equipo.copiar(o.0); t.aviso = Aviso("Copiado: \(o.0)") } label: { VStack(alignment: .leading, spacing: 0) { T(o.0, .menor.codigo, lineas: 1); T("\(o.1) · copiar", .etiqueta, c.suave, lineas: 1) }.padding(.horizontal, 12).padding(.vertical, 9).background(c.panel, in: redondoMenor).overlay { redondoMenor.strokeBorder(c.linea) } }.buttonStyle(.plain) } }.padding(.vertical, 1) }
            VStack(alignment: .leading, spacing: 12) {
                if t.hechos.isEmpty { T("Aquí saldrán los comandos que pidan tus IA.", .menor.codigo, c.suave) }
                ForEach(t.hechos) { x in hecho(x) }
            }.textSelection(.enabled).padding(14).frame(maxWidth: .infinity, alignment: .leading).background(c.campo, in: redondo).overlay { redondo.strokeBorder(c.linea) }
            Tarjeta { Interruptor(titulo: "Consultas sin preguntar", detalle: "Aprueba solo: pwd, ls, ls -l, ls -la, date, uptime, uname -a y df -h. Todo lo demás te lo sigue pidiendo.", habilitado: !t.ocupado, activo: t.automaticos) { if $0 { pregunta = Pregunta("¿Aprobar consultas sin preguntar?", "Tus IA podrán ver qué archivos hay en la carpeta del proyecto y datos básicos del sistema sin pedirte permiso. No pueden cambiar nada con esos comandos.", "Activar", peligro: false) { t.ponerAutomaticos(true) } } else { t.ponerAutomaticos(false) } } }
        }.cadaTanto(4) { if !t.ocupado { await t.cargar(callada: t.lista).value } }.preguntar($pregunta)
            .hoja($guia) {
                TituloSeccion("Conecta tu terminal", .termux); T("En tu Mac, en un PC o en un móvil Android. Tus IA trabajarán en el que dejes abierto.", .menor, c.suave)
                T("En Mac o Linux (Terminal)", .fuerte); pasos(pasosMac); T("En Android (Termux)", .fuerte); pasos(pasosAndroid); T("En Windows (PowerShell)", .fuerte); pasos(pasosPc)
                T("Cuando una IA quiera trabajar, pulsa «Permitir todo» aquí o en Chat IA, o escríbele el código que sale en la terminal. Solo te lo pide una vez, hasta que cierres el servidor.", .menor, c.suave)
                T("¿Prefieres aprobar cada comando? Dentro de la carpeta de un proyecto: icegloo terminal --web", .menor, c.suave)
            }
    }
    private func pasos(_ l: [(String, String)]) -> some View { ForEach(Array(l.enumerated()), id: \.offset) { i, p in VStack(alignment: .leading, spacing: 6) { T("\(i + 1). \(p.0)"); Codigo(p.1) } } }
    private func hecho(_ x: ComandoTerminal) -> some View {
        let sale = (x.output ?? "").replacingOccurrences(of: #"\s+\z"#, with: "", options: .regularExpression)
        let (dice, color): (String, Color) = switch x.status { case "terminado": x.exitCode == 0 ? ("Terminado", c.verde) : ("Terminó con el código \(x.exitCode.map(String.init) ?? "?")", c.peligro); case "ejecutando": ("Ejecutando…", c.ambar); case "rechazado": ("Rechazado", c.peligro); default: ("Caducó sin respuesta", c.suave) }
        return VStack(alignment: .leading, spacing: 0) {
            T("$ " + Logica.visible(x.command), .menor.codigo, c.acento)
            // Salidas muy largas: se enseña el final, que es donde suele estar el resultado.
            if !sale.isEmpty { T((sale.count > 3000 ? "…" : "") + Logica.visible(sale.suffix(3000).replacingOccurrences(of: "\t", with: "    ")), .menor.codigo) }
            T("\(dice) · \(Logica.hora(x.createdAt))", .etiqueta, color)
        }
    }
}
