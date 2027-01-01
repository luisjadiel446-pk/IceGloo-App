import SwiftUI

struct Inicio: View {
    let m: Modelo
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    var body: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 12) {
                HStack(alignment: .top) {
                    Titular("Hola" + (m.cuenta.map { ", " + ($0.nombre.split(separator: " ").first.map(String.init) ?? "") } ?? ""), m.resumen.map { Logica.contar($0.ias.count, "IA conectada", "IA conectadas") + " · " + Logica.contar($0.proyectos.count, "proyecto", "proyectos") } ?? (m.fallo == nil ? "Cargando tu espacio…" : nil)).frame(maxWidth: .infinity, alignment: .leading)
                    BotonIcono(.recargar, "Actualizar") { Task { await m.cargar() } }
                }
                if m.avisaVersion, let v = m.versionNueva { AvisoVersion(version: v) { m.dejarVersion() } }
                if let f = m.fallo { AvisoLinea(Aviso(f, error: true)); Boton("Reintentar", .borde, icono: .recargar, ocupado: m.cargando) { Task { await m.cargar() } } }
                if let r = m.resumen {
                    datos(r)
                    if let x = m.secciones?.extensiones { ForEach(x.conPanel) { PanelExtension(x: x, e: $0) } }
                    TituloSeccion("Proyectos recientes").padding(.top, 8)
                    if r.proyectos.isEmpty { Tarjeta { T("Todavía no tienes proyectos.", .fuerte); T("Los que crees en Studio aparecerán aquí.", .menor, c.suave) } }
                    ForEach(r.proyectos.prefix(5)) { p in
                        Tarjeta(alPulsar: { mando.abrirProyecto(p.id) }) {
                            HStack(spacing: 10) { T(p.name, .fuerte, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if p.isTeam { Chapa("Team") } else if p.ownerId == m.cuenta?.perfil.userId { Chapa("Mío", c.suave) } else { Chapa("De un grupo", c.verde) } }
                            T(Logica.hace(p.updatedAt), .menor, c.suave).padding(.top, 4)
                        }
                    }
                    TituloSeccion("Accesos rápidos").padding(.top, 8)
                    HStack(spacing: 8) { atajo("Studio", .studio, .studio); atajo("Terminal", .termux, .termux); atajo("Conectores", .conectores, .conectores); atajo("Planes", .planes, .planes) }
                }
            }.padding(16).enAncho()
        }
    }
    @ViewBuilder private func datos(_ r: Resumen) -> some View {
        let piezas = Group {
            dato("Proyectos", .studio) { HStack { CifraAnimada(valor: r.proyectos.count); Spacer(); if r.nuevos > 0 { T("+\(r.nuevos)", .etiqueta, c.verde).accessibilityLabel("\(r.nuevos) esta semana") } }; Grafica(valores: r.actividad, descripcion: "\(r.actividad.reduce(0, +)) cambios de archivos en 14 días").frame(height: 32).padding(.top, 6) }
            dato("IA conectadas", .conectores) { CifraAnimada(valor: r.ias.count); T(r.ias.isEmpty ? "Ninguna todavía" : r.ias.prefix(2).joined(separator: ", "), .menor, c.suave, lineas: 2) }
            dato("Termux", .termux) { Icono(.termux, 24, r.terminal ? c.verde : c.suave).padding(.vertical, 5); T(r.terminal ? "Conectado" : "Sin terminal abierta", .menor, r.terminal ? c.verde : c.suave) }
            dato("Publicaciones", .biblioteca) { CifraAnimada(valor: r.publicaciones); T("En la Store", .menor, c.suave) }
        }
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 12) { piezas.frame(minWidth: 160, maxWidth: .infinity) }
            ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 12) { piezas.frame(width: 176) }.padding(.horizontal, 16).padding(.vertical, 4) }.padding(.horizontal, -16)
        }
    }
    private func dato<V: View>(_ titulo: String, _ r: Ruta, @ViewBuilder _ dentro: @escaping () -> V) -> some View {
        Tarjeta(relleno: 14, alPulsar: { mando.ir(r) }) { HStack { T(titulo, .menor, c.suave, lineas: 1); Spacer(); Icono(.flecha, 16, c.suave) }.padding(.bottom, 4); VStack(alignment: .leading, spacing: 0) { dentro(); Spacer(minLength: 0) }.frame(height: 74, alignment: .top) }
    }
    private func atajo(_ t: String, _ i: Dibujo, _ r: Ruta) -> some View {
        Button { mando.ir(r) } label: { VStack(spacing: 7) { Icono(i, 22, c.acento).frame(width: 50, height: 50).background(c.panelAlto, in: redondo).overlay { redondo.strokeBorder(c.linea) }; T(t, .etiqueta, lineas: 1) }.padding(.vertical, 8).frame(maxWidth: .infinity) }.buttonStyle(Encima(forma: AnyShape(redondo)))
    }
}
/// Hay una versión nueva. Sin «dejar» no se puede quitar: es como sale en la campana.
struct AvisoVersion: View {
    let version: String; var dejar: (() -> Void)?
    @Environment(\.colores) private var c
    var body: some View {
        Tarjeta(luz: true) {
            T("Nueva versión: IceGloo \(version)", .fuerte); T("Se instala encima de esta. Tu cuenta y tus proyectos se quedan.", .menor, c.suave).padding(.top, 4).padding(.bottom, 12)
            HStack(spacing: 10) { Boton("Descargar", icono: .descargar, lleno: true) { Equipo.abrir(Actualizacion.pagina) }; if let dejar { Boton("Ahora no", .borde, lleno: true, alPulsar: dejar) } }
        }
    }
}
/// Avisos de verdad: versión nueva, comandos que esperan permiso e invitaciones a grupos.
struct Avisos: View {
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    var body: some View {
        let m = mando.modelo, r = m.resumen
        TituloSeccion("Avisos", .aviso)
        if let v = m.versionNueva { AvisoVersion(version: v) } else if r == nil || r!.comandos.isEmpty && r!.invitaciones == 0 { T("No tienes nada pendiente.", .cuerpo, c.suave) }
        ForEach(r?.comandos ?? []) { x in Tarjeta(luz: true, alPulsar: { mando.ir(.termux) }) { T("\(x.authorName) pide permiso para ejecutar:", .fuerte); T("$ " + Logica.visible(x.command), .menor.codigo, c.suave, lineas: 3).padding(.top, 4) } }
        if let r, r.invitaciones > 0 { Tarjeta(alPulsar: { mando.ir(.grupos) }) { T(Logica.contar(r.invitaciones, "invitación a un grupo", "invitaciones a grupos"), .fuerte) } }
        Color.clear.frame(height: 0).task { await m.refrescar() }
    }
}
/// Buscador: proyectos, extensiones y secciones.
struct Buscador: View {
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var texto = ""
    private struct Hallazgo: Identifiable { var id: String; var titulo: String; var detalle: String; var icono: Dibujo; var abrir: () -> Void }
    private var salen: [Hallazgo] {
        let m = mando.modelo, t = texto.limpia; func va(_ s: String) -> Bool { t.isEmpty || s.range(of: t, options: [.caseInsensitive, .diacriticInsensitive]) != nil }
        let proyectos = t.isEmpty ? [] : (m.resumen?.proyectos ?? []).filter { va($0.name) }.prefix(20).map { p in Hallazgo(id: p.id, titulo: p.name, detalle: "Proyecto", icono: .studio) { mando.abrirProyecto(p.id) } }
        let ext = (m.secciones?.extensiones.conSeccion ?? []).filter { va($0.name) }.map { e in Hallazgo(id: e.id, titulo: e.name, detalle: "Extensión", icono: .pieza) { mando.abrir(e) } }
        let rutas = Ruta.allCases.filter { $0 != .mas && ($0 != .admin || m.cuenta?.admin == true) && (va($0.nombre) || va($0.ficha.detalle)) }.map { r in Hallazgo(id: r.rawValue, titulo: r.nombre, detalle: r.ficha.detalle, icono: r.icono) { mando.ir(r) } }
        return proyectos + ext + rutas
    }
    var body: some View {
        let l = salen
        Campo("Buscar", $texto, pista: "Secciones y proyectos") { l.first?.abrir() }.padding(.top, 14)
        VStack(spacing: 2) { ForEach(l) { x in Button(action: x.abrir) { HStack(spacing: 14) { Icono(x.icono, 20, c.acento); VStack(alignment: .leading, spacing: 0) { T(x.titulo, .fuerte, lineas: 1); T(x.detalle, .menor, c.suave, lineas: 1) }; Spacer() }.padding(.horizontal, 8).frame(minHeight: 52) }.buttonStyle(Encima()) } }
        if l.isEmpty { T("Nada coincide con «\(texto)».", .cuerpo, c.suave) }
    }
}
/// Tarjetas del mismo alto, tantas por fila como quepan.
struct Rejilla<V: View>: View { var minimo: CGFloat = 150; @ViewBuilder let dentro: () -> V; var body: some View { LazyVGrid(columns: [GridItem(.adaptive(minimum: minimo), spacing: 12, alignment: .top)], spacing: 12, content: dentro) } }
struct Mas: View {
    let m: Modelo
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    var body: some View {
        ScrollView {
            VStack(spacing: 12) {
                if let k = m.cuenta { Tarjeta(luz: true, alPulsar: { mando.ir(.ajustes) }) { HStack(spacing: 14) { Avatar(k.nombre, k.foto, 48); VStack(alignment: .leading, spacing: 0) { T(k.nombre, .seccion, lineas: 1); T("@" + k.perfil.username, .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading); if k.crea { Chapa(k.admin ? "Administrador" : "Dev") }; Icono(.chevron, 20, c.suave) } } }
                Rejilla {
                    ForEach(Ruta.allCases.filter { !Ruta.principales.contains($0) && ($0 != .admin || m.cuenta?.admin == true) }) { r in
                        sitio(r.nombre, r.ficha.detalle, r.icono) { mando.ir(r) }
                        if r == .extensiones { ForEach(m.secciones?.extensiones.conSeccion ?? []) { e in sitio(e.name, "Extensión pesada", .pieza) { mando.abrir(e) } } }
                    }
                }
            }.padding(16).enAncho()
        }
    }
    private func sitio(_ n: String, _ d: String, _ i: Dibujo, _ abrir: @escaping () -> Void) -> some View { Tarjeta(alPulsar: abrir) { Icono(i, 24, c.acento); T(n, .fuerte, lineas: 1).padding(.top, 10); T(d, .menor, c.suave, lineas: 2).frame(height: 36, alignment: .topLeading) } }
}
struct Planes: View {
    @State private var anual = true
    @Environment(\.colores) private var c
    @Environment(\.ancho) private var ancho
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Titular("Planes", "Elige cómo quieres crear en IceGloo."); AvisoLinea(Aviso("Los cobros todavía no están activos. Los precios son orientativos y hoy nadie paga nada."))
                Selector(["Mensual", "Anual · ahorra 20 %"], anual ? 1 : 0) { anual = $0 == 1 }
                let forma = ancho ? AnyLayout(HStackLayout(alignment: .top, spacing: 14)) : AnyLayout(VStackLayout(spacing: 16)); forma { ForEach(Logica.planes, id: \.nombre) { plan($0) } }
            }.padding(16).enAncho(1000)
        }
    }
    private func plan(_ p: Plan) -> some View {
        Tarjeta(luz: p.destacado, relleno: 20) {
            if p.destacado { Chapa("Recomendado").padding(.bottom, 10) }; T(p.nombre, .titulo); T(p.para, .menor, c.suave)
            HStack(alignment: .lastTextBaseline, spacing: 0) { T("$", .cifra); CifraAnimada(valor: p.alMes(anual)); T(p.anual != 0 && anual ? "al mes, pago anual" : "al mes", .menor, c.suave).padding(.leading, 6) }.padding(.top, 10)
            VStack(alignment: .leading, spacing: 9) { ForEach(p.incluye, id: \.self) { x in HStack(alignment: .top, spacing: 10) { Icono(.bien, 17, c.acento).padding(.top, 2); T(x) } } }.padding(.vertical, 14)
            Boton("Próximamente", p.destacado ? .principal : .borde, activo: false, lleno: true) {}
        }
    }
}
