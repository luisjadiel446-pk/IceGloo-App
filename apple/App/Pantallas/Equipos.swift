import SwiftUI

/// Mensajes, del más antiguo al más nuevo, pegados abajo mientras no se suba a leer.
struct Conversacion<M: Identifiable, V: View>: View {
    let mensajes: [M]?; let vacio: String; let detalle: String; @ViewBuilder let uno: (M) -> V
    @Environment(\.colores) private var c
    @State private var abajo = true
    var body: some View {
        if let mensajes, !mensajes.isEmpty {
            ScrollViewReader { r in
                ScrollView {
                    LazyVStack(spacing: 12) { ForEach(mensajes) { uno($0) }; Color.clear.frame(height: 1).id("fin").onAppear { abajo = true }.onDisappear { abajo = false } }.padding(16).enAncho()
                }.defaultScrollAnchor(.bottom).scrollDismissesKeyboard(.interactively).onChange(of: mensajes.last?.id) { if abajo { withAnimation { r.scrollTo("fin", anchor: .bottom) } } }
            }
        } else { VStack { Spacer(); if mensajes == nil { T("Cargando…", .cuerpo, c.suave) } else { Vacio(.chat, vacio, detalle) }; Spacer() }.padding(16).enAncho().frame(maxHeight: .infinity) }
    }
}

private let roles = [("admin", "Administrador"), ("member", "Editor"), ("viewer", "Lector")]
private func nombreRol(_ r: String?) -> String { r == "owner" ? "Creador" : roles.first { $0.0 == r }?.1 ?? r ?? "" }

struct PantallaGrupos: View {
    let g: Grupos; var parte = 0
    var body: some View { Group { if let x = g.abierto { Abierto(g: g, x: x, cual: parte).id(x.id) } else { Lista(g: g) } }.task { g.cargar(callada: g.lista) } }

    private struct Lista: View {
        let g: Grupos
        @Environment(\.colores) private var c
        @State private var creando = false
        var body: some View {
            Pagina(g, "Grupos", "Espacios compartidos con chat y proyectos.") {
                Boton("Crear grupo", icono: .nuevo, lleno: true) { creando = true }
                if g.todos.isEmpty { Vacio(.grupos, "Todavía no estás en ningún grupo", "Crea uno o pide que te inviten con tu nombre de usuario.") }
                ForEach(g.todos.filter(g.invitado) + g.todos.filter { !g.invitado($0) }) { x in
                    if g.invitado(x) {
                        Tarjeta(luz: true) {
                            Chapa("Te han invitado"); T(x.name, .seccion).padding(.top, 8); if !x.description.vacia { T(x.description, .menor, c.suave) }
                            HStack(spacing: 10) { Boton("Aceptar", ocupado: g.ocupado, lleno: true) { g.responder(x, true) }; Boton("Rechazar", .peligro, activo: !g.ocupado, lleno: true) { g.responder(x, false) } }.padding(.top, 12)
                        }
                    } else {
                        Tarjeta(alPulsar: { g.entrar(x) }) { HStack { VStack(alignment: .leading, spacing: 0) { T(x.name, .fuerte, lineas: 1); T(x.description.vacia ? nombreRol(g.miRol(x)) : x.description, .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading); Caras(g: g, x: x) } }
                    }
                }
            }.hoja($creando) { CrearGrupo(g: g) }
        }
    }
    private struct CrearGrupo: View {
        let g: Grupos
        @Environment(\.dismiss) private var cerrar
        @State private var nombre = ""; @State private var detalle = ""
        var body: some View {
            TituloSeccion("Crear grupo", .grupos); Campo("Nombre del grupo", Binding(get: { nombre }, set: { nombre = $0.corta(60) })); Campo("Descripción (opcional)", Binding(get: { detalle }, set: { detalle = $0.corta(500) }))
            if g.aviso?.error == true { AvisoLinea(g.aviso) }; Boton("Crear", activo: !nombre.vacia, ocupado: g.ocupado, lleno: true) { g.crear(nombre, detalle) { cerrar() } }
        }
    }
    /// Avatares montados unos sobre otros.
    private struct Caras: View {
        let g: Grupos; let x: Grupo
        @Environment(\.colores) private var c
        var body: some View {
            let ids = g.de(x).filter { $0.status == "active" }.map(\.userId)
            HStack(spacing: -9) { ForEach(ids.prefix(4), id: \.self) { Avatar(g.nombre($0), g.foto($0), 30).padding(1.5).background(c.panel, in: Circle()) }; if ids.count > 4 { T("+\(ids.count - 4)", .etiqueta, c.suave).padding(.leading, 14) } }
        }
    }
    private struct Abierto: View {
        let g: Grupos; let x: Grupo; @State var cual: Int
        @Environment(Mando.self) private var mando
        @Environment(\.colores) private var c
        @State private var texto = ""; @State private var pregunta: Pregunta?; @State private var usuario = ""; @State private var editor = true
        var body: some View {
            let rol = g.miRol(x)
            VStack(spacing: 0) {
                HStack(spacing: 4) { BotonIcono(.atras, "Ver todos los grupos") { g.salir() }; VStack(alignment: .leading, spacing: 0) { T(x.name, .seccion, lineas: 1); T(nombreRol(rol), .etiqueta, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); Caras(g: g, x: x) }.padding(.leading, 4).padding(.trailing, 16).padding(.top, 6).enAncho()
                Selector(["Chat", "Proyectos", "Miembros"], cual) { cual = $0; g.aviso = nil }.padding(.horizontal, 16).padding(.vertical, 8).enAncho()
                if g.aviso != nil { AvisoLinea(g.aviso).padding(.horizontal, 16).padding(.vertical, 4).enAncho() }
                switch cual {
                case 0:
                    Conversacion(mensajes: g.mensajes, vacio: "Aún no hay mensajes", detalle: "Escribe el primero.") { m in Burbuja(autor: g.nombre(m.userId), hora: Logica.hora(m.createdAt), texto: m.content, mia: m.userId == g.yo, foto: g.foto(m.userId)) }
                    Escribir("Mensaje al grupo", Binding(get: { texto }, set: { texto = $0.corta(2000) }), ocupado: g.ocupado) { g.escribir(texto) { texto = "" } } delante: { EmptyView() }
                case 1: ScrollView { LazyVStack(spacing: 12) { proyectos(rol) }.padding(16).enAncho() }
                default: ScrollView { LazyVStack(spacing: 14) { miembros(rol) }.padding(16).enAncho() }
                }
            }.preguntar($pregunta).cadaTanto(4, alPrincipio: false) { if cual == 0 { await g.mirarChat() } }
        }
        @ViewBuilder private func proyectos(_ rol: String?) -> some View {
            if let ids = g.compartidos {
                let dentro = g.proyectos.filter { ids.contains($0.id) }, libres = g.proyectos.filter { $0.ownerId == g.yo && !ids.contains($0.id) }
                if !libres.isEmpty { Elegir("Añadir un proyecto tuyo", libres.map { ($0.id, $0.name) }, nil) { id in pregunta = Pregunta("¿Añadir el proyecto?", "Todos podrán verlo. Quien sea editor o administrador también podrá cambiarlo.", "Añadir", peligro: false) { g.compartir(id) } } }
                if dentro.isEmpty { Vacio(.carpeta, "Aún no hay proyectos", "Los que añadáis se abren en Studio.") }
                ForEach(dentro) { p in
                    Tarjeta(alPulsar: { mando.abrirProyecto(p.id) }) { T(p.name, .fuerte, lineas: 1).padding(.trailing, 44); T(Logica.hace(p.updatedAt) + (rol == "viewer" && p.ownerId != g.yo ? " · solo lectura" : ""), .menor, c.suave) }
                        .overlay(alignment: .trailing) { if p.ownerId == g.yo || rol == "owner" { BotonIcono(.cerrar, "Quitar \(p.name) del grupo") { pregunta = Pregunta("¿Quitar «\(p.name)» del grupo?", "El proyecto no se borra: solo deja de compartirse.", "Quitar") { g.dejarDeCompartir(p.id) } }.padding(.trailing, 10) } }
                }
            } else { T("Cargando…", .cuerpo, c.suave) }
        }
        @ViewBuilder private func miembros(_ rol: String?) -> some View {
            if rol == "owner" || rol == "admin" {
                Tarjeta(espacio: 12) {
                    Campo("Invitar por nombre de usuario", $usuario, pista: "ana_01", teclado: .usuario); Selector(["Editor", "Solo lectura"], editor ? 0 : 1) { editor = $0 == 0 }
                    Boton("Invitar", icono: .nuevo, activo: !usuario.vacia, ocupado: g.ocupado, lleno: true) { g.invitar(usuario, editor ? "member" : "viewer") { usuario = "" } }
                }
            }
            ForEach(g.de(x), id: \.userId) { m in
                HStack(spacing: 12) {
                    Avatar(g.nombre(m.userId), g.foto(m.userId), 40)
                    VStack(alignment: .leading, spacing: 0) { T(g.nombre(m.userId) + (m.userId == g.yo ? " (tú)" : ""), .fuerte, lineas: 1); T("@" + g.usuario(m.userId) + (m.status == "invited" ? " · invitado" : ""), .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading)
                    Chapa(nombreRol(m.role), m.role == "owner" ? c.acento : c.suave)
                    if m.role != "owner" && m.userId != g.yo {
                        MenuPuntos("Opciones de \(g.nombre(m.userId))", (rol == "owner" ? roles.filter { $0.0 != m.role }.map { r in Opcion("Hacer \(r.1.lowercased())", .llave) { g.ponerRol(m, r.0) } } : [])
                            + (rol == "owner" || rol == "admin" && m.role != "admin" ? [Opcion("Quitar del grupo", .borrar, peligro: true) { pregunta = Pregunta("¿Quitar a \(g.nombre(m.userId))?", "Dejará de ver el chat y los proyectos. Los suyos salen del grupo.", "Quitar") { g.quitar(m) } }] : []))
                    }
                }
            }
            Boton(rol == "owner" ? "Eliminar grupo" : "Salir del grupo", .peligro, icono: .salir, lleno: true) { pregunta = rol == "owner" ? Pregunta("¿Eliminar «\(x.name)»?", "Se borra el chat. Los proyectos siguen siendo de quien los creó.", "Eliminar") { g.abandonar() } : Pregunta("¿Salir de «\(x.name)»?", "Tus proyectos dejarán de compartirse con el grupo.", "Salir") { g.abandonar() } }.padding(.top, 10)
        }
    }
}

struct ChatIA: View {
    let e: EquipoIA; let t: Termux; @State var cual = 0
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var texto = ""; @State private var pregunta: Pregunta?; @State private var peticion: Peticion?
    var body: some View {
        VStack(spacing: 0) {
            VStack(spacing: 8) {
                HStack(alignment: .bottom, spacing: 2) { Elegir("Proyecto en el que trabajan tus IA", e.proyectos.map { ($0.id, $0.name) }, e.proyecto) { e.elegir($0) }; if !e.mensajes.isEmpty && cual == 0 { MenuPuntos("Opciones del chat", [Opcion("Vaciar chat", .borrar, peligro: true) { pregunta = Pregunta("¿Vaciar el chat?", "Se borran todos los mensajes de este proyecto, también para tus IA.", "Vaciar") { e.vaciar() } }]) } }
                Selector(["Chat", "Tareas", "Memoria", "Equipo"], cual) { cual = $0; e.aviso = nil }; AvisoLinea(e.aviso)
            }.padding(.horizontal, 16).padding(.vertical, 8).enAncho()
            if e.lista && e.proyecto == nil && cual != 3 { Vacio(.robot, "Elige un proyecto", "Tus IA solo ven el proyecto que elijas arriba.").padding(16).enAncho(); Spacer() }
            else {
                switch cual {
                case 0:
                    Conversacion(mensajes: e.lista ? e.mensajes : nil, vacio: "Aún no hay mensajes", detalle: e.agentes.isEmpty ? "Conecta una IA en Conectores para que te responda." : "Escribe @ y su nombre para llamar a una IA.") { m in Burbuja(autor: m.authorName, hora: Logica.hora(m.createdAt), texto: m.content, mia: m.authorClient == nil && m.authorName == "Tú", color: c.morado) }
                    if let x = t.pendientes.first(where: { $0.projectId == e.proyecto }) { VStack(spacing: 8) { AvisoLinea(t.aviso); PidePermiso(t: t, x: x) }.padding(.horizontal, 16).padding(.vertical, 6).enAncho() }
                    Escribir("Mensaje a tu equipo", Binding(get: { texto }, set: { texto = $0.corta(4000) }), ocupado: e.ocupado || e.proyecto == nil) { e.escribir(texto) { texto = "" } } delante: { MenuPuntos("Mencionar", (["todos"] + e.agentes.map(\.alias)).map { n in Opcion("@\(n)") { texto = (texto.limpia + " @\(n) ").replacingOccurrences(of: #"\A\s+"#, with: "", options: .regularExpression) } }, icono: .arroba) }
                case 1: ScrollView { LazyVStack(spacing: 12) { tareas }.padding(16).enAncho() }
                case 2: ScrollView { MemoriaIA(e: e).id(e.proyecto).padding(16).enAncho() }.scrollDismissesKeyboard(.interactively)
                default: ScrollView { LazyVStack(spacing: 12) { equipo }.padding(16).enAncho() }
                }
            }
        }.preguntar($pregunta).pedir($peticion).cadaTanto(4) { if !e.ocupado { await e.cargar(callada: e.lista).value }; if !t.ocupado { await t.cargar(callada: t.lista).value } }
    }
    @ViewBuilder private var tareas: some View {
        Boton("Nueva tarea", icono: .nuevo, lleno: true) { peticion = Peticion("Nueva tarea", "Qué hay que hacer", "Añadir", lineas: 2) { e.nuevaTarea($0); return nil } }
        if e.lista && e.tareas.isEmpty { Vacio(.tareas, "No hay tareas", "Tú o la IA coordinadora podéis repartir el trabajo aquí.") }
        ForEach(e.tareas) { x in
            Tarjeta(relleno: 14) {
                HStack { T(x.title, .fuerte, x.status == "terminada" ? c.suave : nil).frame(maxWidth: .infinity, alignment: .leading); BotonIcono(.borrar, "Borrar tarea") { pregunta = Pregunta("¿Borrar la tarea?", x.title, "Borrar") { e.borrar(x) } } }
                HStack(spacing: 10) { Elegir("Estado", [("pendiente", "Pendiente"), ("en_proceso", "En proceso"), ("terminada", "Terminada")], x.status) { var n = x; n.status = $0; e.cambiar(n) }; Elegir("Responsable", [(nil as String?, "Sin asignar")] + e.agentes.map { (Optional($0.id), $0.alias) }, .some(x.assignee)) { var n = x; n.assignee = $0; e.cambiar(n) } }
            }
        }
    }
    @ViewBuilder private var equipo: some View {
        if e.lista && e.agentes.isEmpty { Vacio(.robot, "Todavía no hay ninguna IA", "Conecta Claude, Gemini, ChatGPT u otra.") { Boton("Ir a Conectores", icono: .conectores) { mando.ir(.conectores) } } }
        ForEach(e.agentes) { a in
            Tarjeta(espacio: 8) {
                HStack(spacing: 12) { Avatar(a.alias, nil, 38); VStack(alignment: .leading, spacing: 0) { T(a.alias, .fuerte, lineas: 1); T(a.modelo ?? "Conectada con tu cuenta", .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading); if a.coordina { Chapa("Coordinadora") }; BotonIcono(.editar, "Cambiar nombre de \(a.alias)") { peticion = Peticion("Nombre de la IA", "Nombre", "Guardar", inicial: a.alias) { if $0.count > 40 { return "Usa 40 letras como máximo." }; var n = a; n.alias = $0; e.guardarAgente(n); return nil } } }
                T(a.rol.vacia ? "Sin rol todavía. Lo reparte la coordinadora." : a.rol, .menor, c.suave); if let f = a.fallo { AvisoLinea(Aviso(f, error: true)) }
                if e.proyecto != nil && (!a.coordina || a.proveedor == nil) {
                    HStack(spacing: 10) {
                        if !a.coordina { Boton("Hacer coordinadora", .borde, lleno: true) { var n = a; n.coordina = true; e.guardarAgente(n) } }
                        if a.proveedor == nil { Boton("Copiar instrucción", .borde, icono: .copiar, lleno: true) { Equipo.copiar("Usa IceGloo. Eres «\(a.alias)» en mi equipo. Revisa team_status y el chat, haz tu parte y marca tus tareas. Después llama a wait_for_messages en bucle y responde a lo nuevo hasta que te diga \"para\"."); e.aviso = Aviso("Copiada. Pégala en \(a.alias).") } }
                    }
                }
            }
        }
    }
    private struct MemoriaIA: View {
        let e: EquipoIA
        @Environment(\.colores) private var c
        /// Mientras se edita, lo que llegue del servidor no pisa lo escrito.
        @State private var mia: Memoria?
        private func campo(_ t: String, _ k: WritableKeyPath<Memoria, String>) -> some View { Campo(t, Binding(get: { (mia ?? e.memoria)[keyPath: k] }, set: { var m = mia ?? e.memoria; if m[keyPath: k] != $0 { m[keyPath: k] = $0.corta(4000); mia = m } }), lineas: 4) }
        var body: some View { VStack(alignment: .leading, spacing: 14) { T("Lo que tus IA leen al empezar para no perder el hilo.", .menor, c.suave); campo("Resumen", \.summary); campo("Terminado", \.done); campo("Pendiente", \.pending); Boton("Guardar memoria", activo: mia != nil, ocupado: e.ocupado, lleno: true) { if let m = mia { e.guardarMemoria(m) { mia = nil } } } } }
    }
}

/// Proyectos Team: varias personas editan los mismos archivos.
struct PantallaColaborar: View {
    let k: Colaborar
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var pregunta: Pregunta?; @State private var peticion: Peticion?
    var body: some View {
        Pagina(k, "Colaborar", "Proyectos Team: todos editan los mismos archivos.") {
            if k.equipos.isEmpty { Vacio(.colaborar, "Aún no tienes proyectos Team", "Crea uno desde la lista de proyectos de Studio e invita por correo.") { Boton("Ir a Studio", icono: .studio) { mando.ir(.studio) } } }
            ForEach(k.equipos) { p in let mio = p.ownerId == k.yo, gente = k.invitados[p.id] ?? []
                Tarjeta(espacio: 8) {
                    HStack { T(p.name, .seccion, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); Chapa(mio ? "Mío" : "Invitado") }
                    if gente.isEmpty { T("Sin invitados todavía.", .menor, c.suave) }
                    ForEach(gente, id: \.self) { correo in HStack(spacing: 10) { Avatar(correo, nil, 30); T(correo, .menor, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if mio { BotonIcono(.cerrar, "Quitar a \(correo)") { pregunta = Pregunta("¿Quitar a \(correo)?", "Dejará de ver y editar «\(p.name)».", "Quitar") { k.quitar(p, correo) } } } } }
                    HStack(spacing: 10) {
                        Boton("Abrir", lleno: true) { mando.abrirProyecto(p.id) }
                        if mio { Boton("Invitar", .borde, icono: .correo, lleno: true) { peticion = Peticion("Invitar a «\(p.name)»", "Correo", "Invitar", detalle: "Podrá ver y editar todos los archivos.", pista: "persona@correo.com", teclado: .correo) { if !Logica.correoValido($0.limpia) { return "Escribe un correo válido." }; k.invitar(p, $0); return nil } } }
                        else { Boton("Salir", .peligro, lleno: true) { pregunta = Pregunta("¿Salir de «\(p.name)»?", "Para volver tendrán que invitarte otra vez.", "Salir") { k.salir(p) } } }
                    }
                }
            }
        }.task { k.cargar(callada: k.lista) }.preguntar($pregunta).pedir($peticion)
    }
}
