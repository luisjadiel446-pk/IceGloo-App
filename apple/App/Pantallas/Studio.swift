import SwiftUI
import UniformTypeIdentifiers

private enum HojaStudio: String, Identifiable { case archivos, proyectos, historial, publicar, app; var id: String { rawValue } }

struct Studio: View {
    let t: Taller; let todas: Extensiones; let admin: Bool; let crea: Bool
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @Environment(\.ancho) private var ancho
    @State private var hoja: HojaStudio?; @State private var pregunta: Pregunta?; @State private var peticion: Peticion?
    /// Una extensión se prueba con datos inventados; con un aspecto se pinta la app de verdad.
    private var extensiones: Extensiones? { crea && t.esExtension && t.mio ? todas : nil }
    var body: some View {
        Group {
            if let p = t.abierto {
                HStack(spacing: 0) {
                    if ancho { ScrollView { ListaArchivos(t: t) {}.padding(10) }.frame(width: 230).background(c.panel); c.linea.frame(width: 1) }
                    VStack(spacing: 0) {
                        barra(p); Raya(); pestanas; if t.aviso != nil { AvisoLinea(t.aviso).padding(8) }
                        if let n = t.archivo {
                            if t.texto.hasPrefix("data:") { T("Archivo importado (imagen, audio u otro). No se edita como texto.", .cuerpo, c.suave).padding(32).frame(maxWidth: .infinity, maxHeight: .infinity).background(c.campo) }
                            else { Editor(nombre: n, texto: t.texto, revision: t.revision, soloLeer: t.estado == .sinAcceso) { t.escribir($0) } }
                        } else { Spacer() }
                    }
                }
            } else { Pagina(t, "Studio", "Crea páginas y juegos desde \(Equipo.aparato).") { Vacio(.studio, "Todavía no tienes proyectos", "Empieza con una página de ejemplo lista para editar.") { Boton("Crear proyecto", icono: .nuevo, ocupado: t.ocupado) { peticion = Self.nuevo(t) } } } }
        }.task { if t.abierto == nil { t.cargar(callada: t.lista) } else { await t.volver() } }.cadaTanto(5, alPrincipio: false) { await t.mirar() }
            .hoja($hoja) { h in switch h {
                case .archivos: Archivos(t: t)
                case .proyectos: Proyectos(t: t)
                case .historial: HistorialStudio(t: t)
                case .publicar: Publicar(t: t)
                case .app: CrearApp(t: t)
            } }.preguntar($pregunta).pedir($peticion)
    }
    static func nuevo(_ t: Taller, equipo: Bool = false, copia: Bool = false, luego: @escaping () -> Void = {}) -> Peticion {
        Peticion(copia ? "Duplicar proyecto" : equipo ? "Proyecto Team" : "Proyecto nuevo", "Nombre", "Crear", inicial: copia ? "Copia de \(t.contenido.nombre)".corta(80) : equipo ? "Proyecto en equipo" : "Mi sitio nuevo", detalle: equipo ? "Podrás invitar a otras personas por su correo." : nil) { t.crear($0, equipo: equipo, copia: copia); luego(); return nil }
    }
    private func leida() -> Extension? { do { return try Extensible.leer(t.contenido.archivos) } catch { t.fallo(Seccion.explicar(error)); return nil } }
    private func probar(_ id: String) {
        guard let x = extensiones else { if let n = Estudio.archivoPrincipal(t.contenido) { mando.ver(EnVisor(id: "proyecto-" + id, archivos: t.contenido.archivos, principal: n, titulo: t.contenido.nombre)) }; return }
        guard let e = leida() else { return }
        if let n = e.pagina { let ahora = t.contenido; mando.ver(EnVisor(id: "proyecto-" + id, archivos: t.contenido.archivos, principal: n, titulo: e.nombre, puente: PuentePrueba(e.permisos, nombre: e.nombre, proyecto: { (id, ahora) }))) } else { x.probando = x.probando == nil ? e.aspecto : nil }
    }
    private func barra(_ p: ProyectoLleno) -> some View {
        HStack(spacing: 2) {
            if !ancho { BotonIcono(.carpeta, "Archivos") { hoja = .archivos } }
            Button { hoja = .proyectos } label: {
                VStack(alignment: .leading, spacing: 0) { HStack(spacing: 4) { T(t.contenido.nombre, .fuerte, lineas: 1); Icono(.abajo, 16, c.suave) }; T(t.estado.nombre, .etiqueta, t.estado == .guardado ? c.verde : t.estado == .local ? c.ambar : t.estado == .pendiente || t.estado == .guardando ? c.suave : c.peligro, lineas: 1) }.padding(.horizontal, 8).padding(.vertical, 7).frame(maxWidth: .infinity, alignment: .leading)
            }.buttonStyle(Encima()).accessibilityHint("Cambiar de proyecto")
            if ancho { BotonIcono(.nuevo, "Archivo nuevo") { peticion = Archivos.nuevo(t) {} }; BotonIcono(.carpeta, "Importar archivos") { hoja = .archivos } }
            Button { probar(p.id) } label: { HStack(spacing: 6) { Icono(.jugar, 16, c.sobreRelleno); T("Probar", .fuerte, c.sobreRelleno) }.padding(.horizontal, 14).frame(height: 40).background(c.relleno, in: redondoMenor) }.buttonStyle(.plain)
            MenuPuntos("Opciones del proyecto", opciones(p))
        }.padding(.leading, 6).padding(.trailing, 2).padding(.vertical, 4).background(c.panel)
    }
    private func opciones(_ p: ProyectoLleno) -> [Opcion] {
        var o: [Opcion] = []
        if let x = extensiones {
            o.append(Opcion(admin ? "Publicar extensión" : "Mandar a revisar", .pieza) { pregunta = Pregunta(admin ? "¿Publicar la extensión?" : "¿Mandarla a revisar?", admin ? "La verán todos en la Store, y quien ya la tenga recibirá esta versión." : "Administración verá su código y decidirá si sale en la Store. Mientras, la versión publicada sigue igual.", admin ? "Publicar" : "Mandar", peligro: false) { t.publicarExtension { x.cargar(callada: true) } } })
            o.append(x.probando != nil ? Opcion("Dejar de probar el aspecto", .ojo) { x.probando = nil } : Opcion("Probar el aspecto", .ojo) { if let e = leida() { if let a = e.aspecto { x.probando = a } else { t.fallo("Esta extensión no tiene «tema».") } } })
        }
        for e in todas.conHerramienta { o.append(Opcion(e.name, .pieza) { let ahora = t.contenido; todas.hacer { mando.ver(try await todas.pagina(e, e.tool!, { (p.id, ahora) })) } }) }
        if t.mio { o.append(Opcion("Publicar en la Store", .store) { hoja = .publicar }); o.append(Opcion("Crear app (APK o Windows)", .paquete) { hoja = .app; Task { await t.verCompilaciones() } }) }
        o.append(Opcion("Historial", .historial) { t.verHistorial(); hoja = .historial })
        o.append(Opcion("Cambiar nombre", .editar) { peticion = Peticion("Cambiar nombre", "Nombre del proyecto", "Guardar", inicial: t.contenido.nombre) { t.renombrar($0); return nil } })
        o.append(Opcion("Duplicar", .copiar) { peticion = Self.nuevo(t, copia: true) })
        if p.isTeam { o.append(Opcion("Equipo", .colaborar) { mando.ir(.colaborar) }) }
        if t.estado == .fallo || t.estado == .sinPermiso { o.append(Opcion("Descartar lo no guardado", .recargar, peligro: true) { pregunta = Pregunta("¿Descartar cambios?", "Se perderá lo que no se ha podido guardar.", "Descartar") { t.descartar() } }) }
        if t.mio { o.append(Opcion("Eliminar proyecto", .borrar, peligro: true) { pregunta = Pregunta("¿Eliminar «\(p.name)»?", "Se borran todos sus archivos y su historial. No se puede deshacer.", "Eliminar") { t.borrar() } }) }
        return o
    }
    private var pestanas: some View {
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 0) { ForEach(t.pestanas, id: \.self) { n in let si = n == t.archivo
                HStack(spacing: 7) {
                    Button { t.ver(n) } label: { HStack(spacing: 7) { Punto(nombre: n); T(n.split(separator: "/").last.map(String.init) ?? n, .menor, si ? c.texto : c.suave, lineas: 1) }.padding(.leading, 12).padding(.trailing, t.pestanas.count > 1 ? 0 : 12).frame(height: 42).contentShape(Rectangle()) }.buttonStyle(.plain).accessibilityAddTraits(si ? .isSelected : [])
                    if t.pestanas.count > 1 { Button { t.quitarPestana(n) } label: { Icono(.cerrar, 13, c.suave).frame(width: 34, height: 42).contentShape(Rectangle()) }.buttonStyle(.plain).accessibilityLabel("Cerrar \(n)") }
                }.background(si ? c.campo : .clear)
            } }
        }.frame(maxWidth: .infinity, alignment: .leading).frame(height: 42).background(c.panel)
    }
}
/// Un icono del color de cada tipo de archivo.
private struct Punto: View {
    let nombre: String
    @Environment(\.colores) private var c
    var body: some View { Icono(.archivo, 16, { switch Estudio.terminacion(nombre) { case "html", "htm", "svg": c.ambar; case "css": c.acento; case "js", "mjs", "ts": c.morado; case "json", "py": c.verde; default: c.suave } }()) }
}
private struct Archivos: View {
    let t: Taller
    @Environment(\.dismiss) private var cerrar
    @State private var peticion: Peticion?; @State private var pregunta: Pregunta?; @State private var importando = false
    static func nuevo(_ t: Taller, _ luego: @escaping () -> Void) -> Peticion { Peticion("Archivo nuevo", "Nombre", "Crear", detalle: "Para meterlo en una carpeta: imagenes/fondo.svg", pista: "about.html", teclado: .usuario) { n in let f = t.crearArchivo(n); if f == nil { luego() }; return f } }
    var body: some View {
        HStack(spacing: 0) { TituloSeccion("Archivos"); Spacer(); BotonIcono(.subir, "Importar archivos") { importando = true }; BotonIcono(.nuevo, "Archivo nuevo") { peticion = Self.nuevo(t) { cerrar() } } }.padding(.trailing, 36)
        AvisoLinea(t.aviso); ListaArchivos(t: t) { cerrar() }.pedir($peticion).preguntar($pregunta)
            .fileImporter(isPresented: $importando, allowedContentTypes: [.item], allowsMultipleSelection: true) { if case .success(let l) = $0 { for u in l { traer(u) } } }
    }
    private func traer(_ u: URL) {
        guard let d = Equipo.leer(u, 1_000_000) else { t.fallo("Ese archivo pasa de 1 MB o no se puede leer."); return }
        let limpio = String(u.lastPathComponent.map { $0.isASCII && ($0.isLetter || $0.isNumber || "_. -".contains($0)) ? $0 : "_" }.suffix(80))
        let texto = Estudio.esTexto(limpio) ? String(decoding: d, as: UTF8.self) : "data:\(UTType(filenameExtension: u.pathExtension)?.preferredMIMEType ?? "application/octet-stream");base64," + d.base64EncodedString()
        if t.contenido.archivos[limpio] != nil { pregunta = Pregunta("¿Reemplazar \(limpio)?", "Ya hay un archivo con ese nombre.", "Reemplazar") { t.crearArchivo(limpio, texto, reemplazar: true) } } else if let f = t.crearArchivo(limpio, texto) { t.fallo(f) }
    }
}
struct ListaArchivos: View {
    let t: Taller; let luego: () -> Void
    @Environment(\.colores) private var c
    @State private var peticion: Peticion?; @State private var pregunta: Pregunta?
    var body: some View {
        let principal = Estudio.archivoPrincipal(t.contenido)
        VStack(spacing: 2) {
            ForEach(Estudio.arbol(t.contenido.archivos.keys, t.cerradas)) { r in
                HStack(spacing: 4) {
                    Button { if r.carpeta { t.plegar(r.ruta) } else { t.ver(r.ruta); luego() } } label: {
                        HStack(spacing: 9) { if r.carpeta { Icono(t.cerradas.contains(r.ruta) ? .chevron : .abajo, 16, c.suave) } else { Punto(nombre: r.ruta) }; T(r.nombre, .cuerpo, r.carpeta ? c.suave : c.texto, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if r.ruta == principal { Icono(.estrella, 14, c.acento).accessibilityLabel("Principal").accessibilityHidden(false) } }.padding(.leading, CGFloat(8 + r.nivel * 14)).frame(minHeight: 42).contentShape(Rectangle())
                    }.buttonStyle(.plain)
                    if !r.carpeta { MenuPuntos("Opciones de \(r.nombre)", (r.ruta == principal ? [] : [Opcion("Usar como principal", .estrella) { t.hacerPrincipal(r.ruta) }]) + [
                        Opcion("Cambiar nombre", .editar) { peticion = Peticion("Cambiar nombre", "Nombre", "Guardar", inicial: r.ruta, teclado: .usuario) { t.renombrarArchivo(r.ruta, $0) } },
                        Opcion("Eliminar", .borrar, peligro: true) { pregunta = Pregunta("¿Eliminar \(r.nombre)?", "Podrás recuperarlo desde el historial.", "Eliminar") { t.borrarArchivo(r.ruta) } }]) }
                }.background(r.ruta == t.archivo ? c.relleno.opacity(0.13) : .clear, in: redondoMenor)
            }
        }.pedir($peticion).preguntar($pregunta)
    }
}
private struct Proyectos: View {
    let t: Taller
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    @State private var peticion: Peticion?
    var body: some View {
        TituloSeccion("Tus proyectos")
        HStack(spacing: 10) { Boton("Nuevo", icono: .nuevo, lleno: true) { peticion = Studio.nuevo(t) { cerrar() } }; Boton("Nuevo Team", .borde, icono: .colaborar, lleno: true) { peticion = Studio.nuevo(t, equipo: true) { cerrar() } } }.pedir($peticion)
        ForEach(t.proyectos) { x in Tarjeta(luz: x.id == t.abierto?.id, relleno: 14, alPulsar: { t.abrir(x.id); cerrar() }) { HStack { VStack(alignment: .leading, spacing: 0) { T(x.name, .fuerte, lineas: 1); T(Logica.hace(x.updatedAt), .menor, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); if x.isTeam { Chapa("Team") } else if x.ownerId != t.yo { Chapa("De un grupo", c.verde) } } } }
    }
}
private struct HistorialStudio: View {
    let t: Taller
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    @State private var pregunta: Pregunta?
    var body: some View {
        TituloSeccion("Historial", .historial).preguntar($pregunta); AvisoLinea(t.aviso)
        if let v = t.versiones {
            if v.isEmpty { T("Aún no hay versiones anteriores.", .cuerpo, c.suave) }
            ForEach(v) { x in HStack { VStack(alignment: .leading, spacing: 0) { T(x.path, .fuerte, lineas: 1); T("Antes de un cambio \(x.byAi ? "de una IA" : "de una persona") · \(Logica.hace(x.createdAt))", .menor, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); Enlace("Restaurar") { pregunta = Pregunta("¿Restaurar \(x.path)?", "Volverá a como estaba. La versión de ahora queda en el historial.", "Restaurar", peligro: false) { t.restaurar(x); cerrar() } } } }
        } else { T(t.ocupado ? "Cargando…" : "No hay nada que mostrar.", .cuerpo, c.suave) }
    }
}
private struct Publicar: View {
    let t: Taller
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    /// Hasta saber si ya está publicado no se puede enviar: crearía un duplicado.
    private enum Antes { case mirando, fallo, listo(Publicacion?) }
    @State private var antes = Antes.mirando
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            switch antes {
            case .mirando: TituloSeccion("Publicar en la Store", .store); T("Un momento…", .cuerpo, c.suave)
            case .fallo: TituloSeccion("Publicar en la Store", .store); AvisoLinea(Aviso("No hay conexión. Cierra y vuelve a intentarlo.", error: true))
            case .listo(let a): TituloSeccion(a == nil ? "Publicar en la Store" : "Actualizar publicación", .store); FormularioStore(anterior: a, nombre: a?.title ?? t.contenido.nombre.corta(60), app: false, ocupado: t.ocupado, aviso: t.aviso) { f, i in t.publicar(f, i, a) { cerrar() } }
            }
        }.task { do { antes = .listo(try await t.publicacion()) } catch { if !Task.isCancelled { antes = .fallo } } }
    }
}
private struct CrearApp: View {
    let t: Taller
    @Environment(\.dismiss) private var cerrar
    @Environment(\.colores) private var c
    @State private var titulo = ""; @State private var icono: Data?; @State private var publicar: Compilacion?; @State private var plataforma = "apk"
    var body: some View {
        if let x = publicar { TituloSeccion("Publicar «\(x.title)»", .store); FormularioStore(anterior: nil, nombre: x.title, app: true, ocupado: t.ocupado, aviso: t.aviso) { f, _ in t.publicarApp(x, f) { cerrar() } } }
        else {
            let enCurso = t.compilaciones?.contains { $0.status == "compilando" } == true
            TituloSeccion("Crear app", .paquete).onAppear { if titulo.isEmpty { titulo = t.contenido.nombre.corta(30) } }.cadaTanto(10, enCurso, alPrincipio: false) { if enCurso { await t.verCompilaciones(callada: true) } }
            Selector(["Android (.apk)", "Windows (.exe)"], plataforma == "windows" ? 1 : 0) { plataforma = $0 == 1 ? "windows" : "apk" }
            T("Cada 3 días puedes hacer 1 programa de Windows o 2 APK. No pongas claves secretas: cualquiera que tenga la app puede ver sus archivos.", .menor, c.suave)
            Campo("Nombre de la app", Binding(get: { titulo }, set: { titulo = $0.corta(30) })); ElegirImagen(texto: icono == nil ? "Elegir icono (opcional)" : "Icono elegido. Cambiar", icono: icono == nil ? .subir : .bien, png: true) { if $0 == nil { t.fallo("Ese icono no se puede usar.") } else { icono = $0 } }
            AvisoLinea(t.aviso); Boton("Crear", activo: !titulo.vacia && !enCurso, ocupado: t.ocupado, lleno: true) { t.compilar(titulo, icono, plataforma) }
            ForEach(t.compilaciones ?? []) { x in
                HStack(spacing: 0) {
                    VStack(alignment: .leading, spacing: 0) { T(x.title, .fuerte, lineas: 1); T("\(Logica.tipo(x.platform ?? "apk")) · " + (x.status == "compilando" ? "Compilando…" : x.status == "listo" ? "Listo · \(Logica.hace(x.createdAt))" : "Falló. No gasta cupo"), .menor, x.status == "listo" ? c.verde : x.status == "error" ? c.peligro : c.suave) }.frame(maxWidth: .infinity, alignment: .leading)
                    if x.status == "listo" { BotonIcono(.descargar, "Descargar \(x.title)") { t.bajarApp(x) { Equipo.abrir($0) } }; BotonIcono(.store, "Publicar \(x.title)") { t.aviso = nil; publicar = x } }
                }
            }
        }
    }
}
