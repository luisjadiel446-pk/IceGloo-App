import SwiftUI

private struct Centrada<V: View>: View {
    var halo = UnitPoint(x: 0.5, y: 0.2); @ViewBuilder let dentro: () -> V
    var body: some View { GeometryReader { g in ScrollView { VStack(spacing: 0) { dentro() }.padding(20).frame(maxWidth: 480).frame(maxWidth: .infinity, minHeight: g.size.height) }.scrollBounceBehavior(.basedOnSize).scrollDismissesKeyboard(.interactively) }.background { Fondo(halo: halo) } }
}
enum ModoAcceso { case portada, entrar, registro, recuperar }

struct Acceso: View {
    let m: Modelo; @State var modo = ModoAcceso.portada
    var body: some View {
        Centrada(halo: UnitPoint(x: 0.5, y: 0.12)) { if modo == .portada { Portada { modo = $0 }.transition(.opacity) } else { Formulario(m: m, modo: $modo).transition(.opacity) } }.animation(.easeOut(duration: 0.2), value: modo)
            .onChange(of: m.avisoAcceso, initial: true) { if m.avisoAcceso != nil && modo == .portada { modo = .entrar } }
    }
}
private struct Portada: View {
    let ir: (ModoAcceso) -> Void
    @Environment(\.colores) private var c
    var body: some View {
        Marca(lado: 92); Chapa("IceGloo \(Equipo.version)").padding(.top, 18)
        (Text("De la idea\nal proyecto.\n") + Text("Todo en tu IceGloo.").foregroundStyle(LinearGradient(colors: [c.relleno, c.oscuro ? Color(hex: 0x7DE7FF) : c.acento], startPoint: .leading, endPoint: .trailing))).letra(.portada).foregroundStyle(c.texto).multilineTextAlignment(.center).padding(.top, 22)
        T("Crea páginas y juegos, trabaja con tu equipo y tus IA, y publícalos en la Store.", .cuerpo, c.suave).multilineTextAlignment(.center).frame(maxWidth: 340).padding(.top, 16)
        Boton("Comenzar gratis", lleno: true) { ir(.registro) }.padding(.top, 34)
        Boton("Ya tengo cuenta", .borde, lleno: true) { ir(.entrar) }.padding(.top, 14)
    }
}
private struct Formulario: View {
    let m: Modelo; @Binding var modo: ModoAcceso
    @Environment(\.colores) private var c
    @State private var correo = ""; @State private var usuario = ""; @State private var clave = ""; @State private var recordar = true
    @State private var tarea = Gestion(); @State private var google = Gestion()
    private func enviar() {
        google.aviso = nil; let modo = modo
        tarea.lanzar { switch modo { case .registro: await m.registrar(correo, usuario, clave); case .recuperar: await m.recuperar(correo); default: await m.entrar(correo, clave, recordar: recordar) } }
    }
    var body: some View {
        Tarjeta(relleno: 22) {
            VStack(spacing: 8) {
                Marca(lado: 58); T(modo == .registro ? "Crea tu cuenta" : modo == .recuperar ? "Recupera tu acceso" : "Bienvenido a IceGloo", .titulo).multilineTextAlignment(.center).accessibilityAddTraits(.isHeader)
                T(modo == .registro ? "Empieza gratis con tu correo" : modo == .recuperar ? "Te enviaremos un enlace para cambiar la contraseña" : "Inicia sesión para entrar en tu espacio", .menor, c.suave).multilineTextAlignment(.center)
            }.frame(maxWidth: .infinity).padding(.bottom, 20)
            if modo != .recuperar {
                Button { tarea.aviso = nil; google.lanzar { await m.entrarConGoogle(recordar: recordar) { Equipo.abrir($0) } } } label: { HStack(spacing: 10) { DibujoLleno(partes: logoGoogle, caja: 24, lado: 19); T(google.ocupada ? "Un momento…" : "Continuar con Google", .fuerte) }.frame(maxWidth: .infinity) }.buttonStyle(EstiloBoton(tono: .borde)).disabled(google.ocupada)
                HStack(spacing: 10) { Raya(); T("o con tu correo", .menor, c.suave).fixedSize(); Raya() }.padding(.vertical, 16)
            }
            VStack(spacing: 14) {
                Campo("Correo electrónico", $correo, pista: "nombre@correo.com", teclado: .correo, alTerminar: enviar)
                if modo == .registro { Campo("Nombre de usuario", Binding(get: { usuario }, set: { usuario = $0.lowercased().limpia }), pista: "ana_01", teclado: .usuario) }
                if modo != .recuperar { Campo("Contraseña", $clave, pista: modo == .registro ? "12 caracteres o más" : "", clave: true, teclado: modo == .registro ? .claveNueva : .clave, alTerminar: enviar) }
                if modo == .registro { Fuerza(clave: clave) }
            }
            if modo == .entrar { HStack { Casilla(texto: "Mantener sesión", puesta: $recordar); Spacer(); Enlace("¿La olvidaste?") { modo = .recuperar } }.padding(.top, 6).padding(.bottom, 10) } else { Color.clear.frame(height: 16) }
            if let a = tarea.aviso ?? google.aviso ?? m.avisoAcceso { AvisoLinea(a).padding(.bottom, 14) }
            Boton(modo == .registro ? "Crear cuenta" : modo == .recuperar ? "Enviar enlace" : "Entrar a mi espacio", ocupado: tarea.ocupada, lleno: true, alPulsar: enviar)
            HStack(spacing: 2) { if modo == .entrar { T("¿No tienes cuenta?", .menor, c.suave); Enlace("Regístrate") { modo = .registro } } else { Enlace(modo == .registro ? "Ya tengo cuenta" : "Volver a entrar") { modo = .entrar } } }.frame(maxWidth: .infinity).padding(.top, 10)
        }.onAppear { recordar = m.recordar }.onChange(of: modo) { tarea.aviso = nil; google.aviso = nil }
            .onChange(of: m.avisoAcceso) { if m.avisoAcceso != nil { tarea.aviso = nil; google.aviso = nil } }
    }
}
private let logoGoogle: [(UInt32, String)] = [
    (0x4285F4, "M22.56,12.25c0,-0.78 -0.07,-1.53 -0.2,-2.25H12v4.26h5.92c-0.26,1.37 -1.04,2.53 -2.21,3.31v2.77h3.57c2.08,-1.92 3.28,-4.74 3.28,-8.09z"), (0x34A853, "M12,23c2.97,0 5.46,-0.98 7.28,-2.66l-3.57,-2.77c-0.98,0.66 -2.23,1.06 -3.71,1.06 -2.86,0 -5.29,-1.93 -6.16,-4.53H2.18v2.84C3.99,20.53 7.7,23 12,23z"),
    (0xFBBC05, "M5.84,14.09c-0.22,-0.66 -0.35,-1.36 -0.35,-2.09s0.13,-1.43 0.35,-2.09V7.07H2.18C1.43,8.55 1,10.22 1,12s0.43,3.45 1.18,4.93l3.66,-2.84z"), (0xEA4335, "M12,5.38c1.62,0 3.06,0.56 4.21,1.64l3.15,-3.15C17.45,2.09 14.97,1 12,1 7.7,1 3.99,3.47 2.18,7.07l3.66,2.84c0.87,-2.6 3.3,-4.53 6.16,-4.53z"),
]
private struct Casilla: View {
    let texto: String; @Binding var puesta: Bool
    @Environment(\.colores) private var c
    var body: some View {
        Button { puesta.toggle() } label: { HStack(spacing: 9) { let r = RoundedRectangle(cornerRadius: 5); r.fill(puesta ? c.relleno : .clear).overlay { r.strokeBorder(puesta ? c.relleno : c.suave, lineWidth: 1.5); if puesta { Icono(.bien, 14, c.sobreRelleno) } }.frame(width: 19, height: 19); T(texto, .menor) }.frame(minHeight: 44).contentShape(Rectangle()) }.buttonStyle(.plain).accessibilityAddTraits(puesta ? .isSelected : [])
    }
}
struct Fuerza: View {
    let clave: String
    @Environment(\.colores) private var c
    var body: some View {
        let n = Logica.fuerzaClave(clave), color = n <= 1 ? c.peligro : n == 2 ? c.ambar : c.verde
        HStack(spacing: 6) { ForEach(0..<5, id: \.self) { Barra(parte: $0 < n ? 1 : 0, color: color) }; T(Logica.nombreFuerza(n), .etiqueta, color).frame(width: 66, alignment: .trailing) }.frame(minHeight: 16)
    }
}
/// Seis cifras y nada más.
struct CampoCodigo: View { let etiqueta: String; @Binding var codigo: String; var alTerminar: (() -> Void)?; var body: some View { Campo(etiqueta, Binding(get: { codigo }, set: { codigo = String($0.filter { $0.isASCII && $0.isNumber }.prefix(6)) }), pista: "000000", teclado: .codigo, alTerminar: alTerminar) } }

struct PideCodigo: View {
    let m: Modelo
    @Environment(\.colores) private var c
    @State private var codigo = ""; @State private var tarea = Gestion()
    private func enviar() { if codigo.count == 6 { tarea.lanzar { await m.comprobarCodigo(codigo) } } }
    var body: some View {
        Centrada {
            Tarjeta(luz: true, relleno: 22) {
                Icono(.escudo, 34, c.acento).padding(.bottom, 12); Titular("Verificación en dos pasos", "Escribe el código de 6 cifras de tu app de autenticación.")
                CampoCodigo(etiqueta: "Código", codigo: $codigo, alTerminar: enviar).padding(.vertical, 16); if let a = tarea.aviso { AvisoLinea(a).padding(.bottom, 14) }
                Boton("Continuar", activo: codigo.count == 6, ocupado: tarea.ocupada, lleno: true, alPulsar: enviar); Enlace("Entrar con otra cuenta") { Task { await m.salir() } }.frame(maxWidth: .infinity).padding(.top, 8)
            }
        }
    }
}
struct SinRedPantalla: View {
    let m: Modelo
    @Environment(\.colores) private var c
    var body: some View {
        Centrada {
            Icono(.sinRed, 40, c.suave); T("Sin conexión", .titulo).padding(.top, 14); T("Tu sesión sigue guardada. Revisa internet y vuelve a intentarlo.", .cuerpo, c.suave).multilineTextAlignment(.center).padding(.top, 6).padding(.bottom, 22)
            Boton("Reintentar", icono: .recargar, lleno: true) { Task { await m.reintentar() } }; Enlace("Cerrar sesión") { Task { await m.salir() } }.padding(.top, 8)
        }
    }
}
struct Cargando: View { var body: some View { Centrada { Marca(lado: 72); ProgressView().padding(.top, 22) } } }
