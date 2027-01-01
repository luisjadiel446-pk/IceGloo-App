import CoreImage.CIFilterBuiltins
import SwiftUI

struct Ajustes: View {
    let m: Modelo
    @Environment(\.colores) private var c
    @State private var pregunta: Pregunta?; @State private var saliendo = false; @State private var borrar = Gestion()
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Titular("Cuenta y seguridad", "Tus datos, tu acceso y el aspecto de la app.")
                if let k = m.cuenta {
                    PerfilAjustes(m: m, k: k); if !k.admin { CorreoAjustes(m: m, k: k); ClaveAjustes(m: m, k: k) }; Accesos(m: m, k: k)
                    Bloque("Espacio usado", .disco) {
                        T(k.espacio.map { "\(Logica.tamano($0)) de \(Logica.tamano(Logica.espacioGratis))" } ?? "Calculando…", .fuerte); Barra(parte: Double(k.espacio ?? 0) / Double(Logica.espacioGratis))
                        T("Tus proyectos, publicaciones y foto. El límite es el del plan Creador y todavía no bloquea nada.", .menor, c.suave)
                    }
                } else { T("Cargando tu cuenta…", .cuerpo, c.suave) }
                Bloque("Apariencia", .luna) { Selector(Apariencia.allCases.map(\.rawValue), Apariencia.allCases.firstIndex(of: m.apariencia) ?? 0) { m.apariencia = Apariencia.allCases[$0] } }
                Bloque("Datos de las páginas", .web) {
                    T("Partidas y ajustes que guardan en \(Equipo.aparato) las páginas y juegos que abres.", .menor, c.suave); AvisoLinea(borrar.aviso)
                    Boton("Borrar esos datos", .borde, icono: .borrar, ocupado: borrar.ocupada, lleno: true) { borrar.lanzar { await Equipo.borrarPaginas(); return Aviso("Datos borrados.") } }
                }
                Boton("Cerrar sesión", .peligro, icono: .salir, ocupado: saliendo, lleno: true) { saliendo = true; Task { if await m.quedaSinSubir() { pregunta = Pregunta("¿Salir sin subir los cambios?", "Hay cambios que solo están en \(Equipo.aparato). Si sales ahora, se pierden.", "Salir") { Task { await m.salir() } } } else { await m.salir() }; saliendo = false } }
                T("IceGloo \(Equipo.version)", .menor, c.suave).frame(maxWidth: .infinity).padding(.bottom, 8)
            }.padding(16).enAncho(720)
        }.scrollDismissesKeyboard(.interactively).preguntar($pregunta)
    }
}
private struct Bloque<V: View>: View { let titulo: String; let icono: Dibujo; @ViewBuilder let dentro: () -> V; init(_ t: String, _ i: Dibujo, @ViewBuilder dentro: @escaping () -> V) { titulo = t; icono = i; self.dentro = dentro }; var body: some View { Tarjeta(espacio: 14) { TituloSeccion(titulo, icono); dentro() } } }

private struct PerfilAjustes: View {
    let m: Modelo; let k: Cuenta
    @Environment(\.colores) private var c
    @State private var nombre = ""; @State private var usuario = ""; @State private var bio = ""; @State private var foto = Gestion(); @State private var guardar = Gestion()
    var body: some View {
        let p = k.perfil
        Bloque("Perfil", .persona) {
            HStack(spacing: 16) { Avatar(k.nombre, k.foto, 84); VStack(spacing: 8) { ElegirImagen(texto: "Cambiar foto", ocupado: foto.ocupada) { d in foto.lanzar { if let d { await m.cambiarFoto(d) } else { Aviso("No se pudo leer esa imagen.", error: true) } } }; if k.foto != nil { Boton("Quitar foto", .peligro, icono: .borrar, activo: !foto.ocupada, lleno: true) { foto.lanzar { await m.cambiarFoto(nil) } } } } }
            AvisoLinea(foto.aviso); Campo("Nombre completo", Binding(get: { nombre }, set: { nombre = $0.corta(60) }), pista: "Cómo quieres que te vean"); Campo("Nombre de usuario", Binding(get: { usuario }, set: { usuario = $0.lowercased().limpia.corta(20) }), teclado: .usuario)
            Campo("Biografía corta", Binding(get: { bio }, set: { bio = $0.corta(200) }), pista: "A qué te dedicas, qué creas…", lineas: 2); T("Lo ven las personas de tus grupos.", .menor, c.suave); AvisoLinea(guardar.aviso)
            Boton("Guardar cambios", activo: nombre != p.nombre || usuario != p.username || bio != p.bio, ocupado: guardar.ocupada, lleno: true) { guardar.lanzar { await m.guardarPerfil(usuario, nombre, bio) } }
        }.onChange(of: p.nombre, initial: true) { nombre = p.nombre }.onChange(of: p.username, initial: true) { usuario = p.username }.onChange(of: p.bio, initial: true) { bio = p.bio }
    }
}
private struct CorreoAjustes: View {
    let m: Modelo; let k: Cuenta
    @Environment(\.colores) private var c
    @State private var nuevo = ""; @State private var clave = ""; @State private var tarea = Gestion()
    var body: some View {
        Bloque("Correo electrónico", .correo) {
            VStack(alignment: .leading, spacing: 0) { T("Correo actual", .menor, c.suave); T(k.correo, .fuerte) }; if let p = k.correoPendiente { AvisoLinea(Aviso("Falta confirmar el cambio a \(p).")) }
            Campo("Correo nuevo", $nuevo, pista: "nuevo@correo.com", teclado: .correo); if k.tieneClave { Campo("Tu contraseña", $clave, clave: true) }
            AvisoLinea(tarea.aviso ?? Aviso("Te enviaremos un enlace al correo nuevo y otro al actual."))
            Boton("Cambiar correo", .borde, activo: !nuevo.vacia && (!k.tieneClave || !clave.isEmpty), ocupado: tarea.ocupada, lleno: true) { tarea.lanzar({ await m.cambiarCorreo(nuevo, clave) }) { nuevo = ""; clave = "" } }
        }
    }
}
private struct ClaveAjustes: View {
    let m: Modelo; let k: Cuenta
    @State private var actual = ""; @State private var nueva = ""; @State private var repetida = ""; @State private var tarea = Gestion()
    var body: some View {
        Bloque(k.tieneClave ? "Contraseña" : "Crear una contraseña", .candado) {
            if k.tieneClave { Campo("Contraseña actual", $actual, clave: true) }; Campo("Contraseña nueva", $nueva, pista: "12 caracteres o más", clave: true, teclado: .claveNueva); Fuerza(clave: nueva); Campo("Repite la contraseña nueva", $repetida, clave: true, teclado: .claveNueva); AvisoLinea(tarea.aviso)
            Boton("Actualizar contraseña", activo: !nueva.isEmpty && !repetida.isEmpty && (!k.tieneClave || !actual.isEmpty), ocupado: tarea.ocupada, lleno: true) { tarea.lanzar({ await m.cambiarClave(actual, nueva, repetida) }) { actual = ""; nueva = ""; repetida = "" } }
        }
    }
}
private struct Accesos: View {
    let m: Modelo; let k: Cuenta
    @Environment(\.colores) private var c
    @State private var cerrar = Gestion(); @State private var tarea = Gestion(); @State private var alta: AltaDosPasos?; @State private var quitando = false; @State private var codigo = ""
    var body: some View {
        Bloque("Autenticación y accesos", .escudo) {
            let con = [k.google ? "Google" : nil, k.tieneClave ? "correo y contraseña" : nil].compactMap { $0 }.joined(separator: " y ")
            VStack(alignment: .leading, spacing: 0) { T("Entras con", .menor, c.suave); T(con.prefix(1).uppercased() + con.dropFirst(), .fuerte) }.padding(14).frame(maxWidth: .infinity, alignment: .leading).background(c.relleno.opacity(0.10), in: redondoMenor)
            dosPasos; Raya(); T("Sesiones activas", .fuerte)
            if let l = k.sesiones {
                ForEach(l) { s in let d = Logica.dispositivo(s.device); HStack(spacing: 12) { Icono(d.movil ? .movil : .portatil, 20, c.suave); VStack(alignment: .leading, spacing: 0) { T(d.nombre, .menor); T(Logica.hace(s.seenAt), .etiqueta, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); if s.isCurrent { Chapa(Equipo.aparato.prefix(1).uppercased() + Equipo.aparato.dropFirst(), c.verde) } } }
                AvisoLinea(cerrar.aviso); if l.count > 1 { Boton("Cerrar las demás sesiones", .peligro, ocupado: cerrar.ocupada, lleno: true) { cerrar.lanzar { await m.cerrarOtras() } } }
            } else { T("Buscando tus sesiones…", .menor, c.suave) }
        }
    }
    @ViewBuilder private var dosPasos: some View {
        let si = k.dosPasos == true
        Interruptor(titulo: "Verificación en dos pasos", detalle: k.dosPasos.map { $0 ? "Activa con una app de autenticación" : "Pide un código además de tu acceso" } ?? "Comprobando…", habilitado: k.dosPasos != nil && !tarea.ocupada, activo: si) { quiere in
            codigo = ""; tarea.aviso = nil
            if !quiere { quitando.toggle() } else if alta != nil { alta = nil } else { tarea.lanzar { let (a, aviso) = await m.empezarDosPasos(); alta = a; return aviso } }
        }
        if si { T("Se pide al entrar en la app y en la página donde das permiso a una IA.", .menor, c.suave) }
        AvisoLinea(tarea.aviso)
        if let alta, !si {
            Qr(texto: alta.enlace).frame(width: 180, height: 180).frame(maxWidth: .infinity); Codigo(alta.secreto)
            Boton("Abrir en mi app de códigos", .borde, icono: .movil, lleno: true) { Task { if !(await Equipo.abrirApp(alta.enlace)) { tarea.aviso = Aviso("No encontramos una app de códigos en \(Equipo.aparato). Copia la clave a mano.", error: true) } } }
        }
        if alta != nil && !si || quitando && si {
            CampoCodigo(etiqueta: "Código de 6 cifras", codigo: $codigo)
            Boton(si ? "Quitar la verificación" : "Activar", si ? .peligro : .principal, activo: codigo.count == 6, ocupado: tarea.ocupada, lleno: true) { tarea.lanzar({ if si { await m.quitarDosPasos(codigo) } else if let alta { await m.activarDosPasos(alta, codigo) } else { Aviso("") } }) { alta = nil; quitando = false; codigo = "" } }
        }
    }
}
private struct Qr: View {
    let texto: String
    private var imagen: CGImage? { let f = CIFilter.qrCodeGenerator(); f.message = Data(texto.utf8); f.correctionLevel = "M"; return f.outputImage.flatMap { CIContext().createCGImage($0, from: $0.extent) } }
    var body: some View { if let i = imagen { Image(decorative: i, scale: 1).interpolation(.none).resizable().scaledToFit().padding(10).background(.white, in: redondoMenor).accessibilityElement().accessibilityLabel("Código QR para tu app de autenticación") } }
}
