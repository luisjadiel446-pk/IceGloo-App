import SwiftUI

private struct PiezaWeb { let nombre: String; let html: String; let css: String }
private let piezas = [
    PiezaWeb(nombre: "Botón con brillo", html: #"<button class="brillo">Comenzar</button>"#, css: #"""
.brillo { padding: 12px 22px; border: 0; border-radius: 10px; background: #38bdf8; color: #04121c; font: 700 16px system-ui; box-shadow: 0 0 22px #38bdf866; cursor: pointer; transition: transform .2s; }
.brillo:active { transform: translateY(-2px); }
"""#),
    PiezaWeb(nombre: "Tarjeta con luz", html: #"<div class="luz"><p>Mi tarjeta</p></div>"#, css: #"""
.luz { position: relative; overflow: hidden; padding: 2px; border-radius: 14px; background: #252a33; font: 16px system-ui; }
.luz::before { content: ""; position: absolute; inset: -100%; background: conic-gradient(#38bdf8, transparent 25% 75%, #38bdf8); animation: luz 6s linear infinite; }
.luz p { position: relative; margin: 0; padding: 18px 26px; border-radius: 12px; background: #14171c; color: #f3f6fc; }
@keyframes luz { to { transform: rotate(1turn); } }
"""#),
    PiezaWeb(nombre: "Título que aparece", html: #"<h1 class="aparece">Hola, mundo</h1>"#, css: #"""
.aparece { margin: 0; color: #38bdf8; font: 800 24px system-ui; animation: aparece 3s infinite alternate; }
@keyframes aparece { from { opacity: 0; filter: blur(10px); } 60%, to { opacity: 1; filter: none; } }
"""#),
    PiezaWeb(nombre: "Cargando", html: #"<div class="cargando"></div>"#, css: #"""
.cargando { width: 34px; height: 34px; border: 4px solid #252a33; border-top-color: #38bdf8; border-radius: 50%; animation: gira 1s linear infinite; }
@keyframes gira { to { transform: rotate(1turn); } }
"""#),
]

struct PantallaBiblioteca: View {
    let b: Biblioteca; @State var cual = 0
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    var body: some View {
        Pagina(b, "Biblioteca", "Cómo van tus publicaciones, tus cambios y piezas para copiar.") {
            Filtros(["Analíticas", "Historial", "Piezas"], cual) { cual = $0 }
            switch cual { case 0: analiticas; case 1: historial; default: muestrario }
        }.task { b.cargar(callada: b.lista) }
    }
    @ViewBuilder private var analiticas: some View {
        let votos = b.mias.reduce(0) { $0 + $1.votes }
        Rejilla(minimo: 160) {
            cuenta("Usos en total", Logica.numero(b.mias.reduce(0) { $0 + $1.downloads })); cuenta("Últimos 30 días", Logica.numero(b.usos.reduce(0, +))); cuenta("Publicaciones", Logica.numero(b.mias.count))
            cuenta("Nota media", votos == 0 ? "—" : "★ " + Logica.decimal(b.mias.reduce(0) { $0 + $1.rating * Double($1.votes) } / Double(votos), 1))
        }
        UsosPorDia(usos: b.usos); TituloSeccion("Tus publicaciones").padding(.top, 6)
        if b.mias.isEmpty { Vacio(.store, "Todavía no has publicado nada", "Abre un proyecto en Studio y elige «Publicar en la Store».") }
        ForEach(b.mias.sorted { $0.downloads > $1.downloads }) { p in
            Tarjeta(alPulsar: { mando.ir(.store) }) {
                HStack(spacing: 12) { IconoApp(p: p, imagen: b.imagen(p), lado: 44); VStack(alignment: .leading, spacing: 0) { T(p.title, .fuerte, lineas: 1); T("\(Logica.tipo(p.category)) · \(Logica.notaMedia(p))", .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading); ChapaRevision(p: p); T(Logica.numero(p.downloads), .seccion) }
                if p.estado == "rechazado" { T(p.reviewNote, .menor, c.peligro).padding(.top, 8) }
            }
        }
    }
    private func cuenta(_ t: String, _ v: String) -> some View { Tarjeta(relleno: 14) { T(t, .menor, c.suave, lineas: 1); T(v, .cifra, lineas: 1) } }
    @ViewBuilder private var historial: some View {
        if b.versiones.isEmpty { Vacio(.historial, "Sin cambios guardados todavía", "Aquí saldrán los archivos que cambies tú, tu equipo o tus IA.") }
        ForEach(b.versiones) { v in
            Button { mando.abrirProyecto(v.projectId) } label: {
                HStack(spacing: 12) { Icono(v.byAi ? .robot : .editar, 20, v.byAi ? c.morado : c.acento); VStack(alignment: .leading, spacing: 0) { T(v.path, .fuerte, lineas: 1); T("\(b.proyectos[v.projectId] ?? "Proyecto") · \(v.byAi ? "Una IA" : v.savedBy == b.yo ? "Tú" : v.savedBy.flatMap { b.personas[$0]?.username } ?? "Alguien") · \(Logica.hace(v.createdAt))", .menor, c.suave, lineas: 1) }; Spacer(minLength: 0) }.padding(.vertical, 6).padding(.horizontal, 6)
            }.buttonStyle(Encima()).disabled(b.proyectos[v.projectId] == nil)
        }
    }
    @ViewBuilder private var muestrario: some View {
        ForEach(piezas, id: \.nombre) { p in let codigo = "<style>\n\(p.css)\n</style>\n\(p.html)\n"
            Tarjeta {
                T(p.nombre, .fuerte); Codigo(p.html, copiar: false).padding(.vertical, 10)
                HStack(spacing: 10) { Boton("Ver", .borde, icono: .jugar, lleno: true) { mando.ver(EnVisor(id: "pieza", archivos: ["index.html": "<!doctype html><meta name=viewport content=\"width=device-width\"><body style=\"margin:0;min-height:100vh;display:grid;place-items:center;background:#08090b\">" + codigo], principal: "index.html", titulo: p.nombre)) }; Boton("Copiar", icono: .copiar, lleno: true) { Equipo.copiar(codigo); b.aviso = Aviso("Copiado: \(p.nombre)") } }
            }
        }
    }
}
/// Una barra por día. Al tocar una, o pasar el ratón, se lee su valor.
private struct UsosPorDia: View {
    let usos: [Int]
    @Environment(\.colores) private var c
    @State private var elegido: Int?
    private func dice(_ i: Int) -> String { "\(Logica.dia(Biblioteca.dia(i))): " + Logica.contar(usos[i], "uso", "usos") }
    var body: some View {
        let alto = max(1, usos.max() ?? 1)
        Tarjeta {
            T("Usos por día", .fuerte); T(elegido.map(dice) ?? (usos.allSatisfy { $0 == 0 } ? "Sin usos en los últimos 30 días" : "Toca un día para ver sus usos"), .menor, c.suave)
            HStack(alignment: .bottom, spacing: 2) {
                ForEach(usos.indices, id: \.self) { i in
                    Button { elegido = i } label: { VStack { Spacer(minLength: 0); UnevenRoundedRectangle(topLeadingRadius: 4, topTrailingRadius: 4).fill(usos[i] == 0 ? c.linea : elegido == nil || elegido == i ? c.relleno : c.relleno.opacity(0.4)).frame(height: max(2, 108 * CGFloat(usos[i]) / CGFloat(alto))) }.contentShape(Rectangle()) }.buttonStyle(.plain).accessibilityLabel(dice(i)).onHover { if $0 { elegido = i } }
                }
            }.frame(height: 108).padding(.top, 12)
            HStack { T(Logica.dia(Biblioteca.dia(0)), .etiqueta, c.suave); Spacer(); T("Hoy", .etiqueta, c.suave) }.padding(.top, 6)
        }
    }
}
