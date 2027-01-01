import ImageIO
import SwiftUI

/// Las que tiene esta persona, por clases, y las suyas si desarrolla.
struct PantallaExtensiones: View {
    let x: Extensiones; let admin: Bool; let crea: Bool
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var ficha: Agregado?; @State private var creando = false
    var body: some View {
        Pagina(x, "Extensiones", "Agregados que cambian o amplían tu IceGloo.") {
            if x.probando != nil { Tarjeta(luz: true) { T("Estás probando un aspecto", .fuerte); Boton("Dejar de probar", .borde) { x.probando = nil }.padding(.top, 10) } }
            if x.agregadas.isEmpty { Vacio(.pieza, "Todavía no has agregado ninguna", "Búscalas en la Store, en «Extensiones».") { Boton("Ver la Store", icono: .store) { mando.ir(.store) } } }
            ForEach([false, true], id: \.self) { pesada in
                let suyas = x.agregadas.filter { $0.pesada == pesada }
                if !suyas.isEmpty {
                    VStack(alignment: .leading, spacing: 2) { TituloSeccion(pesada ? "Pesadas" : "Ligeras"); T(pesada ? "Apps completas: se abren aparte y pueden tener su propio icono." : "Cambian o amplían IceGloo.", .menor, c.suave) }.padding(.top, 4)
                    ForEach(suyas) { e in FilaExtension(x: x, e: e) { ficha = e } }
                }
            }
            if crea {
                TituloSeccion("Desarrollo", .studio).padding(.top, 12); T(admin ? "Crea la extensión, pruébala en Studio y publícala desde su menú." : "Crea la extensión, pruébala en Studio y mándala a revisar desde su menú.", .menor, c.suave)
                Boton("Crear extensión", .borde, icono: .nuevo, ocupado: x.ocupado, lleno: true) { creando = true }
                ForEach(x.envios) { e in
                    Tarjeta {
                        HStack(spacing: 10) { T(e.name, .fuerte, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if e.status == "rechazado" { Chapa("Rechazada", c.peligro) } else { Chapa("En revisión", c.ambar) } }
                        T(e.status != "rechazado" ? "Saldrá en la Store cuando administración la apruebe." : e.note.vacia ? "Cámbiala en Studio y vuelve a mandarla." : "Motivo: \(e.note)", .menor, c.suave)
                    }
                }
                ForEach(x.todas.filter { e in !x.agregadas.contains { $0.id == e.id } && (admin || e.ownerId == x.yo) }) { e in FilaExtension(x: x, e: e) { ficha = e } }
            }
        }.task { x.cargar(callada: x.lista); if crea { await x.cargarEnvios() } }
            .hoja($ficha) { HojaExtension(x: x, id: $0.id, admin: admin) }.hoja($creando) { Crear(x: x) }
    }
    private struct Crear: View {
        let x: Extensiones
        @Environment(Mando.self) private var mando
        @Environment(\.dismiss) private var cerrar
        @Environment(\.colores) private var c
        var body: some View {
            TituloSeccion("Crear extensión", .pieza); T("Elige por dónde empezar. Se crea un proyecto en Studio con un ejemplo que ya funciona.", .cuerpo, c.suave); AvisoLinea(x.aviso)
            ForEach(Extensible.plantillas, id: \.carpeta) { p in Tarjeta(alPulsar: { x.crear(p.carpeta) { id in cerrar(); mando.abrirProyecto(id) } }) { T(p.nombre, .fuerte); T(p.detalle, .menor, c.suave) } }
        }
    }
}
/// El icono que trae la extensión. El de un aspecto son sus propios colores.
struct IconoExtension: View {
    let e: Agregado; let lado: CGFloat
    @Environment(\.colores) private var c
    static func datos(_ e: Agregado) -> Data? { e.icon.flatMap { $0.hasPrefix("data:") ? $0.split(separator: ",", maxSplits: 1).last.flatMap { Data(base64Encoded: String($0)) } : nil } }
    static func imagen(_ e: Agregado) -> CGImage? { datos(e).flatMap { CGImageSourceCreateWithData($0 as CFData, nil) }.flatMap { CGImageSourceCreateImageAtIndex($0, 0, nil) } }
    var body: some View {
        Group {
            if let i = Self.imagen(e) { Image(decorative: i, scale: 1).resizable().scaledToFill() }
            else {
                let suyo = Extensible.aspectoOnada(e.aspecto), p = suyo.map { c.con(c.oscuro ? $0.oscuro ?? $0.claro : $0.claro ?? $0.oscuro) }
                LinearGradient(colors: p.map { [$0.panelAlto, $0.relleno] } ?? [c.morado.opacity(0.35), c.relleno.opacity(0.3)], startPoint: .topLeading, endPoint: .bottomTrailing).overlay { Icono(.pieza, lado * 0.45, p?.texto ?? c.texto) }
            }
        }.frame(width: lado, height: lado).clipShape(RoundedRectangle(cornerRadius: lado * 0.25, style: .continuous)).accessibilityHidden(true)
    }
}
struct FilaExtension: View {
    let x: Extensiones; let e: Agregado; let alPulsar: () -> Void
    @Environment(\.colores) private var c
    static func tipo(_ e: Agregado) -> String { e.pesada ? "Extensión pesada" : "Extensión ligera: " + [e.aspecto != nil ? "aspecto" : nil, e.panel != nil ? "panel en Inicio" : nil, e.tool != nil ? "herramienta de Studio" : nil].compactMap { $0 }.joined(separator: ", ") }
    var body: some View {
        Tarjeta(alPulsar: alPulsar) {
            HStack(spacing: 14) {
                IconoExtension(e: e, lado: 56)
                VStack(alignment: .leading, spacing: 3) { T(e.name, .fuerte, lineas: 1); if !e.description.vacia { T(e.description, .menor, c.suave, lineas: 2) }; T(Self.tipo(e), .etiqueta, c.suave, lineas: 2) }.frame(maxWidth: .infinity, alignment: .leading)
                if !e.published { Chapa("Retirada", c.peligro) } else if x.puestas[e.id] != nil { if !x.faltan(e).isEmpty { Chapa("Permiso nuevo", c.ambar) } else if x.usado == e.id { Chapa("En uso", c.verde) } else { Chapa("Agregada") } }
            }
        }
    }
}
/// La ficha: qué puede ver y qué se puede hacer con ella.
struct HojaExtension: View {
    let x: Extensiones; let id: String; let admin: Bool
    @Environment(Mando.self) private var mando
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    @State private var pregunta: Pregunta?; @State private var acceso = false
    var body: some View { if let e = x.todas.first(where: { $0.id == id }) { detalle(e).preguntar($pregunta).hoja($acceso) { GuiaAcceso(e: e) } } else { Color.clear.frame(height: 1).onAppear { cerrar() } } }
    private func linea(_ i: Dibujo, _ t: String, _ k: Color? = nil) -> some View { HStack(alignment: .top, spacing: 10) { Icono(i, 18, k ?? c.acento).padding(.top, 1); T(t, .menor, c.suave) } }
    private func detalle(_ e: Agregado) -> some View {
        let puesta = x.puestas[e.id] != nil, faltan = x.faltan(e), lista = puesta && faltan.isEmpty, internet = e.permissions.filter(Extensible.esInternet), cuenta = e.permissions.filter { !Extensible.esInternet($0) }, codigo = e.section != nil || e.panel != nil || e.tool != nil
        return VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 16) { IconoExtension(e: e, lado: 76); VStack(alignment: .leading, spacing: 4) { T(e.name, .titulo); T(FilaExtension.tipo(e) + (e.version.vacia ? "" : " · versión \(e.version)"), .menor, c.suave) } }.padding(.trailing, 30)
            if !e.description.vacia { T(e.description) }
            AvisoLinea(x.aviso)
            if codigo {
                VStack(alignment: .leading, spacing: 8) {
                    T(puesta && !faltan.isEmpty ? "Ahora pide algo más" : e.pesada ? "Te pedirá permiso para ver" : "Podrá ver, sin cambiar nada", .fuerte)
                    if cuenta.isEmpty { linea(.escudo, "Nada de tu cuenta.") }
                    // Una pesada pregunta al usarla; aquí se puede cambiar de idea.
                    if e.pesada && lista { ForEach(cuenta, id: \.self) { p in Interruptor(titulo: p.capitalized, detalle: Extensible.detalle(p), habilitado: !x.ocupado, activo: x.puestas[e.id]?.contains(p) == true) { x.permitir(e, p, $0) } } }
                    else { ForEach(cuenta, id: \.self) { p in linea(.ojo, Extensible.detalle(p), puesta && faltan.contains(p) ? c.ambar : nil) } }
                    ForEach(internet, id: \.self) { p in linea(.web, Extensible.detalle(p), puesta && faltan.contains(p) ? c.ambar : nil) }
                    if internet.isEmpty { linea(.sinRed, "No se conecta a internet.", c.suave) } else if !cuenta.isEmpty { linea(.alerta, "Lo que le dejes ver podría salir de IceGloo hacia esos sitios.", c.ambar) }
                    if e.pesada { linea(.persona, "Puede ofrecerte registrarte con tu cuenta. Nunca recibe tu correo ni tu contraseña.", c.suave) }
                    linea(.grupos, "Lo que publiques en su parte común lo ven sus demás usuarios, con tu nombre de usuario.", c.suave)
                }
            }
            if e.published {
                if !lista { Boton(puesta ? "Permitir y continuar" : "Agregar", icono: .nuevo, ocupado: x.ocupado, lleno: true) { x.agregar(e) } }
                else if e.section != nil {
                    Boton("Abrir", icono: .jugar, ocupado: x.ocupado, lleno: true) { cerrar(); mando.abrir(e) }
                    Boton("Descargar como app", .borde, icono: .descargar, lleno: true) { descargar(e) }
                }
                if lista && e.panel != nil { linea(.inicio, "Su panel está en Inicio.", c.suave) }
                if lista && e.tool != nil { linea(.studio, "Ábrela desde el menú de un proyecto de Studio.", c.suave) }
                if puesta && e.aspecto != nil { Interruptor(titulo: "Usar su aspecto", detalle: "Solo en \(Equipo.aparato)", activo: x.usado == e.id) { x.usarAspecto(e, $0) } }
            }
            if puesta { Boton("Quitar", .peligro, icono: .borrar, lleno: true) { pregunta = Pregunta("¿Quitar «\(e.name)»?", codigo ? "Se borra lo que hayas guardado en ella. Podrás volver a agregarla." : "Podrás volver a agregarla.", "Quitar") { x.quitar(e); AccesoDirecto.quitar(e.id) } } }
            if (admin || e.ownerId == x.yo) && e.published { Boton("Retirar para todos", .peligro, icono: .retirar, lleno: true) { pregunta = Pregunta("¿Retirar «\(e.name)»?", "Deja de verse en la Store y de funcionar para todos. Vuelve al publicarla otra vez desde Studio.", "Retirar") { x.retirar(e) } } }
        }
    }
    private func descargar(_ e: Agregado) {
        #if os(iOS)
        acceso = true
        #else
        if let f = AccesoDirecto.crear(e) { x.fallo(f) } else { x.aviso = Aviso("Listo: «\(e.name)» está en tu carpeta Aplicaciones y en Launchpad.") }
        #endif
    }
}
/// En el iPhone el icono lo pone la persona con Atajos: iOS no deja que una app añada otras.
private struct GuiaAcceso: View {
    let e: Agregado
    @Environment(\.colores) private var c
    @State private var fallo = false
    var body: some View {
        TituloSeccion("Ponerla en la pantalla de inicio", .movil).padding(.trailing, 30); T("iOS no deja que una app añada iconos, pero la app Atajos de Apple sí. Son cuatro pasos:", .cuerpo, c.suave)
        ForEach(Array(["Abre Atajos con el botón de abajo. Se crea uno nuevo.", "Añade la acción «Abrir URL» y pega el enlace. Ya está copiado.", "Toca el nombre de arriba y elige «Añadir a pantalla de inicio».", "Ponle el nombre «\(e.name)» y la imagen que quieras."].enumerated()), id: \.offset) { i, t in T("\(i + 1). \(t)") }
        Codigo(AccesoDirecto.enlace(e.id)); if fallo { AvisoLinea(Aviso("No encontramos la app Atajos. Instálala desde el App Store.", error: true)) }
        Boton("Copiar y abrir Atajos", icono: .copiar, lleno: true) { Equipo.copiar(AccesoDirecto.enlace(e.id)); Task { fallo = !(await Equipo.abrirApp("shortcuts://create-shortcut")) } }
    }
}
/// El icono propio de una extensión pesada.
@MainActor enum AccesoDirecto {
    static func enlace(_ id: String) -> String { "icegloo://extension?id=" + id }
    #if os(iOS)
    static func quitar(_ id: String) {}
    #else
    private static let carpeta = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Applications/IceGloo", isDirectory: true)
    private static let marca = "IceGlooExtension"
    /// Una app pequeña que solo abre la extensión. Devuelve por qué no se ha podido, o nil.
    static func crear(_ e: Agregado, en destino: URL? = nil) -> String? {
        let bien = casa(#"\A[0-9a-zA-Z-]{1,64}\z"#, e.id) != nil; guard bien else { return "No se ha podido crear el icono." }
        let nombre = e.name.components(separatedBy: CharacterSet(charactersIn: "/:\\").union(.controlCharacters)).joined(separator: " ").limpia.drop { $0 == "." }, app = (destino ?? carpeta).appendingPathComponent((nombre.isEmpty ? "Extensión" : String(nombre)) + ".app", isDirectory: true), f = FileManager.default
        if f.fileExists(atPath: app.path) { guard dueno(app) == e.id else { return "Ya hay una app con ese nombre en tu carpeta Aplicaciones." }; try? f.removeItem(at: app) }
        do {
            let dentro = app.appendingPathComponent("Contents"), macos = dentro.appendingPathComponent("MacOS"), recursos = dentro.appendingPathComponent("Resources"); try f.createDirectory(at: macos, withIntermediateDirectories: true); try f.createDirectory(at: recursos, withIntermediateDirectories: true)
            let ficha: [String: Any] = ["CFBundleIdentifier": "com.icegloo.extension." + e.id, "CFBundleName": e.name, "CFBundleDisplayName": e.name, "CFBundleExecutable": "abrir", "CFBundleIconFile": "icono", "CFBundlePackageType": "APPL", "CFBundleShortVersionString": "1", "CFBundleVersion": "1", "LSUIElement": true, marca: e.id]
            try PropertyListSerialization.data(fromPropertyList: ficha, format: .xml, options: 0).write(to: dentro.appendingPathComponent("Info.plist"))
            let guion = macos.appendingPathComponent("abrir"); try Data("#!/bin/sh\nexec /usr/bin/open '\(enlace(e.id))'\n".utf8).write(to: guion); try f.setAttributes([.posixPermissions: 0o755], ofItemAtPath: guion.path)
            if let d = icono(e) { try d.write(to: recursos.appendingPathComponent("icono.icns")) }
            return nil
        } catch { try? f.removeItem(at: app); return "No se ha podido crear el icono." }
    }
    private static func dueno(_ app: URL) -> String? { ((try? Data(contentsOf: app.appendingPathComponent("Contents/Info.plist"))).flatMap { try? PropertyListSerialization.propertyList(from: $0, format: nil) } as? [String: Any])?[marca] as? String }
    /// Al quitar la extensión se va también su icono. Solo toca las que creó IceGloo.
    static func quitar(_ id: String) { for app in (try? FileManager.default.contentsOfDirectory(at: carpeta, includingPropertiesForKeys: nil)) ?? [] where app.pathExtension == "app" && dueno(app) == id { try? FileManager.default.removeItem(at: app) } }
    private static func icono(_ e: Agregado) -> Data? {
        let r = ImageRenderer(content: Group { if let i = IconoExtension.imagen(e) { Image(decorative: i, scale: 1).resizable().scaledToFill() } else { LinearGradient(colors: [Color(hex: 0x8B5CF6), Color(hex: 0x0284C7)], startPoint: .topLeading, endPoint: .bottomTrailing).overlay { Text(verbatim: e.name.limpia.prefix(1).uppercased()).font(.system(size: 400, weight: .bold)).foregroundStyle(.white) } } }.frame(width: 824, height: 824).clipShape(RoundedRectangle(cornerRadius: 185, style: .continuous)).frame(width: 1024, height: 1024))
        guard let i = r.cgImage else { return nil }; let s = NSMutableData(); guard let d = CGImageDestinationCreateWithData(s, "com.apple.icns" as CFString, 1, nil) else { return nil }
        // Un .icns no admite 1024 a una sola densidad: se guarda a 512.
        guard let l = CGContext(data: nil, width: 512, height: 512, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        l.interpolationQuality = .high; l.draw(i, in: CGRect(x: 0, y: 0, width: 512, height: 512)); guard let chica = l.makeImage() else { return nil }; CGImageDestinationAddImage(d, chica, nil); return CGImageDestinationFinalize(d) ? s as Data : nil
    }
    #endif
}
/// Una extensión pesada, sola y sin nada de IceGloo alrededor.
struct ExtensionSola: View {
    let x: Extensiones; let id: String; let cerrar: () -> Void
    @Environment(\.colores) private var c
    @State private var pagina: EnVisor?; @State private var fallo: (titulo: String, detalle: String)?
    var body: some View {
        Group {
            if let pagina { Visor(pagina: pagina, cerrar: cerrar) }
            else if let fallo { VStack(spacing: 12) { T(fallo.titulo, .titulo).multilineTextAlignment(.center); T(fallo.detalle, .cuerpo, c.suave).multilineTextAlignment(.center); Boton("Volver a IceGloo", alPulsar: cerrar).padding(.top, 8) }.padding(32).frame(maxWidth: .infinity, maxHeight: .infinity).background { Fondo() } }
            else { Cargando() }
        }.task {
            await x.cargar(callada: x.lista).value
            guard let e = x.agregadas.first(where: { $0.id == id && $0.section != nil }) else { fallo = x.aviso.map { ("No se ha podido abrir", $0.texto) } ?? ("Ya no tienes esta extensión", "La quitaste o la han retirado. Búscala en la Store."); return }
            #if os(macOS)
            Ventanas.abierta("ext-" + id)?.title = e.name
            #endif
            if !x.faltan(e).isEmpty { fallo = ("«\(e.name)» pide permisos nuevos", "Ábrela desde Extensiones para verlos y aceptarlos."); return }
            do { pagina = try await x.pagina(e, e.section!) } catch is CancellationError {} catch { fallo = ("No se ha podido abrir", Seccion.explicar(error)) }
        }
    }
}
/// El panel que una extensión ligera pone en Inicio.
struct PanelExtension: View {
    let x: Extensiones; let e: Agregado
    @Environment(\.colores) private var c
    @State private var pagina: EnVisor?; @State private var fallo: String?
    var body: some View {
        Tarjeta(relleno: 0) {
            HStack(spacing: 10) { IconoExtension(e: e, lado: 24); T(e.name, .menor, c.suave, lineas: 1) }.padding(.horizontal, 14).padding(.top, 10).padding(.bottom, 8)
            Group { if let pagina { Marco(pagina: pagina) } else { T(fallo ?? "Abriendo…", .menor, c.suave) } }.frame(maxWidth: .infinity).frame(height: CGFloat(min(600, max(80, e.panelHeight ?? 180))))
        }.task(id: e) { pagina = nil; do { pagina = try await x.pagina(e, e.panel!) } catch { if !Task.isCancelled { fallo = Seccion.explicar(error) } } }
    }
}
