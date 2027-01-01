import SwiftUI
import UniformTypeIdentifiers

private let apartados: [(String?, String)] = [(nil, "Todos"), ("web", "Páginas"), ("juego", "Juegos"), ("apk", "APK"), ("windows", "Windows"), ("extensiones", "Extensiones"), ("mias", "Mías")]
private func iconoTipo(_ c: String) -> Dibujo { ["juego": Dibujo.juego, "apk": .paquete, "windows": .portatil][c] ?? .web }

struct Store: View {
    let t: Tienda; let x: Extensiones; let m: Modelo
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var apartado = 0; @State private var clase = 0; @State private var busca = ""
    @State private var abierta: Publicacion?; @State private var extension_: Agregado?; @State private var eligiendo = false; @State private var apk: Subida?
    private struct Subida: Identifiable { var nombre: String; var datos: Data; var id: String { nombre } }
    var body: some View {
        let filtro = apartados[apartado].0, q = busca.limpia
        func va(_ s: String) -> Bool { q.isEmpty || s.range(of: q, options: [.caseInsensitive, .diacriticInsensitive]) != nil }
        let vistas = t.todas.filter { p in (filtro == nil || (filtro == "mias" ? p.ownerId == t.yo : p.category == filtro)) && va(p.title + " " + p.description) }
        let suyas = filtro != nil && filtro != "extensiones" ? [] : x.todas.filter { $0.published && (filtro == nil || clase == 0 || $0.pesada == (clase == 2)) && va($0.name + " " + $0.description) }
        return Pagina(t, "Store", "Páginas, juegos, programas y extensiones de la comunidad.") {
            Campo("Buscar", $busca, pista: "Nombre o descripción")
            Filtros(apartados.map(\.1), apartado) { apartado = $0 }
            if filtro == "extensiones" { Selector(["Todas", "Ligeras", "Pesadas"], clase) { clase = $0 } }
            if filtro == "apk" { Boton("Publicar un APK", .borde, icono: .subir, lleno: true) { eligiendo = true } }
            if (filtro == nil || filtro == "extensiones") && x.aviso?.error == true { AvisoLinea(x.aviso) }
            ForEach(suyas) { e in FilaExtension(x: x, e: e) { extension_ = e } }
            if vistas.isEmpty && suyas.isEmpty { Vacio(.store, q.isEmpty ? "Aún no hay nada aquí" : "Nada coincide con «\(q)»", !q.isEmpty ? "Prueba con otra palabra." : filtro == "extensiones" ? "Las crean los desarrolladores de IceGloo. Vuelve pronto." : "Publica tu proyecto desde Studio.") }
            ForEach(vistas) { p in
                Tarjeta(alPulsar: { abierta = p }) {
                    HStack(spacing: 14) {
                        IconoApp(p: p, imagen: t.imagen(p), lado: 56)
                        VStack(alignment: .leading, spacing: 3) { T(p.title, .fuerte, lineas: 1); if !p.description.vacia { T(p.description, .menor, c.suave, lineas: 2) }; T("\(Logica.tipo(p.category)) · \(Logica.notaMedia(p)) · \(Logica.numero(p.downloads)) usos", .etiqueta, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading)
                        if p.estado != "aprobado" { ChapaRevision(p: p) } else { Color.clear.frame(width: 44, height: 44) }
                    }
                }.overlay(alignment: .trailing) { if p.estado == "aprobado" { Button { usar(p) } label: { Icono(Logica.esDescarga(p.category) ? .descargar : .jugar, 19, c.acento).frame(width: 44, height: 44).background(c.relleno.opacity(0.16), in: redondoMenor) }.buttonStyle(.plain).accessibilityLabel((Logica.esDescarga(p.category) ? "Descargar " : "Abrir ") + p.title).padding(.trailing, 16) } }
            }
        }.task { t.cargar(callada: t.lista); x.cargar(callada: x.lista) }.task(id: m.ficha) { await pedida() }
            .hoja($abierta) { Detalle(t: t, id: $0.id, usar: usar) }.hoja($extension_) { HojaExtension(x: x, id: $0.id, admin: m.cuenta?.admin == true) }
            .hoja($apk) { a in TituloSeccion("Publicar APK", .paquete); FormularioStore(anterior: nil, nombre: String(a.nombre.dropLast(4).prefix(60)), app: true, ocupado: t.ocupado, aviso: t.aviso) { f, i in t.subirApp(a.nombre, a.datos, f, i) { apk = nil } } }
            .fileImporter(isPresented: $eligiendo, allowedContentTypes: [UTType(filenameExtension: "apk") ?? .data, .data]) {
                guard case .success(let u) = $0 else { return }
                guard u.pathExtension.lowercased() == "apk", let d = Equipo.leer(u, 50 * 1024 * 1024) else { t.fallo("Elige un archivo .apk de 50 MB como máximo."); return }
                t.aviso = nil; apk = Subida(nombre: u.lastPathComponent, datos: d)
            }
    }
    private func usar(_ p: Publicacion) { if Logica.esDescarga(p.category) { if !Equipo.abrir(t.enlaceDescarga(p)) { t.fallo("No se ha podido abrir el navegador.") } } else { t.abrir(p) { v in abierta = nil; mando.ver(v) } } }
    /// Llega de un enlace compartido.
    private func pedida() async {
        guard let id = m.ficha else { return }; m.ficha = nil
        if !t.todas.contains(where: { $0.id == id }) { await t.cargar(callada: true).value }
        if let p = t.todas.first(where: { $0.id == id }) { abierta = p } else if t.lista { t.fallo("Esa publicación ya no está en la Store.") }
    }

    struct Detalle: View {
        let t: Tienda; let id: String; let usar: (Publicacion) -> Void
        @Environment(\.colores) private var c
        @Environment(\.dismiss) private var cerrar
        @State private var estrellas = 0; @State private var pregunta: Pregunta?
        var body: some View { if let p = t.todas.first(where: { $0.id == id }) { cuerpo(p).preguntar($pregunta) } else { Color.clear.frame(height: 1).onAppear { cerrar() } } }
        private func cuerpo(_ p: Publicacion) -> some View {
            let baja = Logica.esDescarga(p.category)
            return VStack(alignment: .leading, spacing: 14) {
                HStack(spacing: 16) { IconoApp(p: p, imagen: t.imagen(p), lado: 76); VStack(alignment: .leading, spacing: 4) { T(p.title, .titulo); T(Logica.tipo(p.category) + (p.version.vacia ? "" : " · versión \(p.version)"), .menor, c.suave) } }.padding(.trailing, 30)
                T("\(Logica.notaMedia(p)) · \(Logica.numero(p.downloads)) usos", .menor, c.suave)
                if p.estado != "aprobado" { AvisoLinea(p.estado == "pendiente" ? Aviso("Administración lo está revisando. De momento solo lo ves tú.") : Aviso("No se aprobó: \(p.reviewNote)", error: true)) }
                if !p.description.vacia { T(p.description) }
                AvisoLinea(t.aviso)
                if baja { T("Se descarga en el navegador. Funciona en \(p.category == "windows" ? "un PC con Windows" : "un móvil Android"), no en \(Equipo.aparato). Es una app hecha por otra persona: instálala solo si te fías de su autor.", .menor, c.suave) }
                HStack(spacing: 10) {
                    Boton(baja ? "Descargar" : "Abrir", icono: baja ? .descargar : .jugar, ocupado: t.ocupado, lleno: true) { usar(p) }
                    if !baja, let u = URL(string: Servidor.web + "#app=" + p.id) { ShareLink(item: u, message: Text(verbatim: p.title)) { HStack(spacing: 8) { Icono(.compartir, 18); T("Compartir", .fuerte) }.frame(maxWidth: .infinity) }.buttonStyle(EstiloBoton(tono: .borde)) }
                }
                if p.estado == "aprobado" { HStack(spacing: 0) { T("Tu nota", .fuerte); Spacer(); ForEach(1..<6) { n in Button { estrellas = n; t.puntuar(p, n) } label: { T(n <= estrellas ? "★" : "☆", .titulo, n <= estrellas ? c.ambar : c.suave).frame(width: 42, height: 44).contentShape(Rectangle()) }.buttonStyle(.plain).disabled(t.ocupado).accessibilityLabel("\(n) de 5") } } }
                if p.ownerId == t.yo { Boton("Quitar de la Store", .peligro, icono: .borrar, lleno: true) { pregunta = Pregunta("¿Quitar «\(p.title)» de la Store?", "Dejará de verse y se borran sus archivos publicados. Tu proyecto de Studio no se toca.", "Quitar") { t.retirar(p); cerrar() } } }
            }
        }
    }
}
struct ChapaRevision: View { let p: Publicacion; @Environment(\.colores) private var c; var body: some View { if p.estado == "pendiente" { Chapa("En revisión", c.ambar) } else if p.estado == "rechazado" { Chapa("Rechazado", c.peligro) } } }
struct IconoApp: View {
    let p: Publicacion; let imagen: String?; let lado: CGFloat
    @Environment(\.colores) private var c
    var body: some View { ZStack { LinearGradient(colors: [c.relleno.opacity(0.35), c.morado.opacity(0.3)], startPoint: .topLeading, endPoint: .bottomTrailing); Icono(iconoTipo(p.category), lado * 0.45); if let u = imagen.flatMap(URL.init) { Foto(u) } }.frame(width: lado, height: lado).clipShape(RoundedRectangle(cornerRadius: lado * 0.25, style: .continuous)).accessibilityHidden(true) }
}
/// Los datos de una publicación. «app» quita lo que solo sirve para páginas.
struct FormularioStore: View {
    let anterior: Publicacion?; let nombre: String; let app: Bool; let ocupado: Bool; let aviso: Aviso?; let enviar: (Ficha, Data?) -> Void
    @Environment(\.colores) private var c
    @State private var f = Ficha(titulo: "", descripcion: "", categoria: "web", version: ""); @State private var icono: Data?; @State private var fallo: String?
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Campo("Nombre", Binding(get: { f.titulo }, set: { f.titulo = $0.corta(60) })); Campo("Descripción", Binding(get: { f.descripcion }, set: { f.descripcion = $0.corta(1000) }), pista: "Qué hace y para quién es", lineas: 3)
            if !app {
                Elegir("Tipo", [("web", "Página"), ("juego", "Juego")], f.categoria) { f.categoria = $0 }; Elegir("Orientación", [("any", "La del aparato"), ("portrait", "Vertical"), ("landscape", "Horizontal")], f.orientacion) { f.orientacion = $0 }
                Interruptor(titulo: "Pantalla completa", detalle: "Oculta las barras del móvil", activo: f.completa) { f.completa = $0 }
            }
            Campo("Versión", Binding(get: { f.version }, set: { f.version = $0.corta(20) }), pista: "1.0")
            ElegirImagen(texto: icono == nil ? "Elegir icono (opcional)" : "Icono elegido. Cambiar", icono: icono == nil ? .subir : .bien, png: true) { if $0 == nil { fallo = "No se pudo leer esa imagen." } else { icono = $0; fallo = nil } }
            if app { T("Los APK y programas los revisa administración antes de aparecer en la Store.", .menor, c.suave) }
            AvisoLinea(fallo.map { Aviso($0, error: true) } ?? (aviso?.error == true ? aviso : nil))
            Boton(anterior != nil ? "Actualizar" : app ? "Enviar a revisión" : "Publicar", ocupado: ocupado, lleno: true) { if f.titulo.vacia { fallo = "Escribe un nombre." } else { fallo = nil; enviar(Ficha(titulo: f.titulo.limpia, descripcion: f.descripcion.limpia, categoria: f.categoria, version: f.version.limpia, orientacion: f.orientacion, completa: f.completa), icono) } }
        }.onAppear { if f.titulo.isEmpty { f = Ficha(titulo: nombre, descripcion: anterior?.description ?? "", categoria: anterior?.category ?? "web", version: anterior?.version ?? "", orientacion: anterior?.orientation ?? "any", completa: anterior?.fullscreen == true) } }
    }
}
