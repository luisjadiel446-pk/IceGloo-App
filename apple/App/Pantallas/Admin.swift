import SwiftUI

struct PantallaAdmin: View {
    let a: Admin
    @Environment(Mando.self) private var mando
    @Environment(\.colores) private var c
    @State private var busca = ""; @State private var pregunta: Pregunta?; @State private var peticion: Peticion?; @State private var codigo: Fuentes?; @State private var csv: ArchivoTexto?; @State private var guardando = false
    fileprivate struct Fuentes: Identifiable { var id: String; var archivos: [String: String] }
    var body: some View {
        Pagina(a, "Administración", "Moderación de la Store, cuentas y registro.") {
            if let t = a.totales { HStack(spacing: 8) { total("Cuentas", t.users); total("Suspend.", t.suspended); total("Public.", t.items); total("Revisar", t.pending, t.pending > 0) } }
            Filtros(PestanaAdmin.allCases.map(\.rawValue), PestanaAdmin.allCases.firstIndex(of: a.pestana) ?? 0) { busca = ""; a.ver(PestanaAdmin.allCases[$0]) }
            if a.pestana == .store || a.pestana == .cuentas { HStack(alignment: .bottom, spacing: 10) { Campo("Buscar", $busca, pista: a.pestana == .cuentas ? "Correo o usuario" : "Título o autor", alTerminar: buscar); Boton("Buscar", .borde, alPulsar: buscar) } }
            switch a.pestana { case .revision, .store: articulos; case .extensiones: extensiones; case .cuentas: cuentas; case .registro: registro }
        }.task { a.cargar(callada: a.lista) }.preguntar($pregunta).pedir($peticion).hoja($codigo) { VerCodigo(f: $0) }
            .fileExporter(isPresented: $guardando, document: csv, contentType: .commaSeparatedText, defaultFilename: "icegloo-registro-\(Logica.fecha().prefix(10))") { csv = nil; switch $0 { case .success: a.aviso = Aviso("Registro guardado."); case .failure: a.fallo("No se ha podido guardar el registro.") } }
    }
    private func buscar() { a.busca = busca.limpia; a.cargar() }
    private func total(_ n: String, _ v: Int, _ luz: Bool = false) -> some View { VStack(alignment: .leading, spacing: 0) { T(Logica.numero(v), .titulo, lineas: 1); T(n, .etiqueta, c.suave, lineas: 1) }.padding(10).frame(maxWidth: .infinity, alignment: .leading).background(c.panel, in: redondoMenor).overlay { redondoMenor.strokeBorder(luz ? c.ambar.opacity(0.7) : c.linea) } }
    @ViewBuilder private var articulos: some View {
        let revision = a.pestana == .revision
        if a.articulos.isEmpty && !a.cargando { Vacio(.escudo, revision ? "Nada por revisar" : "Sin resultados", revision ? "Los APK y programas nuevos aparecerán aquí." : "Prueba con otra búsqueda.") }
        ForEach(a.articulos) { x in
            Tarjeta(espacio: 8) {
                HStack(spacing: 8) { T(x.title, .seccion, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); if x.hidden { Chapa("Retirada", c.peligro) } else if x.review == "pendiente" { Chapa("Por revisar", c.ambar) } else if x.review == "rechazado" { Chapa("Rechazada", c.peligro) } }
                T("\(Logica.tipo(x.category))\(x.version.vacia ? "" : " \(x.version)") · @\(x.owner ?? "?") · \(Logica.hace(x.createdAt).lowercased())", .menor, c.suave); if !x.description.vacia { T(x.description, .menor, lineas: 4) }
                if x.review == "pendiente" {
                    T("IceGloo no analiza virus. Descárgalo y pruébalo antes de aprobar.", .menor, c.ambar); if let e = a.enlace(x) { Boton("Descargar para probar", .borde, icono: .descargar, lleno: true) { Equipo.abrir(e) } }
                    decidir(x.title, "Cualquiera podrá descargarla desde la Store.") { a.revisar(x, true) } no: { a.revisar(x, false, $0) }
                } else {
                    HStack(spacing: 10) {
                        Boton(x.hidden ? "Restaurar" : "Retirar", .borde, icono: .retirar, lleno: true) { pregunta = Pregunta(x.hidden ? "¿Restaurar «\(x.title)»?" : "¿Retirar «\(x.title)»?", x.hidden ? "Volverá a verse en la Store." : "Solo la verá su autor.", x.hidden ? "Restaurar" : "Retirar", peligro: !x.hidden) { a.ocultar(x) } }
                        Boton("Borrar", .peligro, icono: .borrar, lleno: true) { pregunta = Pregunta("¿Borrar «\(x.title)»?", "Se borran también sus archivos. No se puede deshacer.", "Borrar") { a.borrar(x) } }
                    }
                }
            }
        }
    }
    private func decidir(_ n: String, _ detalle: String, si: @escaping () -> Void, no: @escaping (String) -> Void) -> some View {
        HStack(spacing: 10) {
            Boton("Aprobar", icono: .bien, activo: !a.ocupado, lleno: true) { pregunta = Pregunta("¿Aprobar «\(n)»?", detalle, "Aprobar", peligro: false, si: si) }
            Boton("Rechazar", .peligro, icono: .cerrar, activo: !a.ocupado, lleno: true) { peticion = Peticion("Rechazar «\(n)»", "Motivo", "Rechazar", detalle: "Lo verá su autor.", lineas: 3) { if $0.count > 300 { return "Usa 300 letras como máximo." }; no($0); return nil } }
        }
    }
    @ViewBuilder private var extensiones: some View {
        if a.envios.isEmpty && !a.cargando { Vacio(.pieza, "Nada por revisar", "Lo que manden los desarrolladores aparecerá aquí.") }
        ForEach(a.envios) { x in
            Tarjeta(espacio: 8) {
                HStack(spacing: 8) { T(x.name, .seccion, lineas: 1).frame(maxWidth: .infinity, alignment: .leading); Chapa(x.pesada ? "Pesada" : "Ligera", x.pesada ? c.morado : c.acento) }
                T("@\(a.autores[x.ownerId]?.username ?? "?")\(x.version.vacia ? "" : " · versión \(x.version)") · \(Logica.hace(x.updatedAt).lowercased())", .menor, c.suave); if !x.description.vacia { T(x.description, .menor) }
                T(x.permissions.isEmpty ? "No pide permisos." : "Pide: " + x.permissions.map(Extensible.detalle).joined(separator: "; ") + ".", .menor, c.ambar)
                HStack(spacing: 10) { Boton("Probar", .borde, icono: .jugar, activo: !a.ocupado, lleno: true) { a.probar(x) { mando.ver($0) } }; Boton("Código", .borde, icono: .archivo, activo: !a.ocupado, lleno: true) { a.codigo(x) { codigo = Fuentes(id: x.id, archivos: $0) } } }
                decidir(x.name, "Saldrá en la Store, y quien ya la tenga recibirá esta versión.") { a.revisar(x, true) } no: { a.revisar(x, false, $0) }
            }
        }
        HStack(spacing: 10) { VStack(alignment: .leading, spacing: 0) { TituloSeccion("Desarrolladores"); T("Solo ellos y administración pueden crear extensiones.", .menor, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); Boton("Nombrar", .borde, icono: .nuevo, activo: !a.ocupado) { peticion = Peticion("Nombrar desarrollador", "Nombre de usuario", "Nombrar", detalle: "Podrá crear extensiones. Lo que mande pasará por esta revisión.", teclado: .usuario) { a.desarrollador($0, true); return nil } } }.padding(.top, 12)
        ForEach(a.desarrolladores, id: \.username) { d in
            Tarjeta(relleno: 14) { HStack(spacing: 12) { Avatar(d.username, nil, 38); VStack(alignment: .leading, spacing: 0) { T("@" + d.username, .fuerte, lineas: 1); T("Desde \(Logica.hace(d.createdAt).lowercased())", .menor, c.suave) }.frame(maxWidth: .infinity, alignment: .leading); Boton("Quitar", .peligro, activo: !a.ocupado) { pregunta = Pregunta("¿Quitar el rol a @\(d.username)?", "No podrá publicar más extensiones. Las que ya están en la Store siguen; puedes retirarlas aparte.", "Quitar") { a.desarrollador(d.username, false) } } } }
        }
    }
    @ViewBuilder private var cuentas: some View {
        ForEach(a.cuentas) { x in let n = x.username ?? "Sin nombre"
            Tarjeta(relleno: 14) {
                HStack(spacing: 12) {
                    Avatar(n, nil, 38); VStack(alignment: .leading, spacing: 0) { T(n, .fuerte, lineas: 1); T(x.email, .menor, c.suave, lineas: 1) }.frame(maxWidth: .infinity, alignment: .leading); if x.suspended { Chapa("Suspendida", c.peligro) }
                    MenuPuntos("Opciones de \(n)", [
                        Opcion("Enviar recuperación", .correo) { pregunta = Pregunta("¿Enviar recuperación?", "\(x.email) recibirá un correo para cambiar su contraseña.", "Enviar", peligro: false) { a.recuperar(x) } },
                        Opcion("Cambiar correo", .editar) { peticion = Peticion("Cambiar correo", "Correo nuevo", "Cambiar", detalle: "Comprueba antes que es la misma persona: quien controle el correo nuevo tendrá la cuenta de \(x.email).", teclado: .correo) { if !Logica.correoValido($0.limpia) { return "Escribe un correo válido." }; a.ponerCorreo(x, $0); return nil } },
                        Opcion("Restablecer perfil", .persona) { pregunta = Pregunta("¿Quitar su nombre y su foto?", x.email, "Restablecer") { a.restablecer(x) } },
                        Opcion(x.suspended ? "Reactivar" : "Suspender", .candado, peligro: !x.suspended) { pregunta = Pregunta(x.suspended ? "¿Reactivar la cuenta?" : "¿Suspender la cuenta?", x.suspended ? x.email : "\(x.email) no podrá entrar y sus IA pierden el acceso.", x.suspended ? "Reactivar" : "Suspender", peligro: !x.suspended) { a.suspender(x) } },
                    ])
                }
            }
        }
    }
    @ViewBuilder private var registro: some View {
        Boton("Exportar a CSV", .borde, icono: .descargar, ocupado: a.ocupado, lleno: true) { a.exportar { csv = ArchivoTexto(Logica.registroCsv($0)); guardando = true } }
        ForEach(Array(a.registro.enumerated()), id: \.offset) { _, x in HStack(alignment: .top, spacing: 12) { Circle().fill(c.acento).frame(width: 8, height: 8).padding(.top, 6); VStack(alignment: .leading, spacing: 0) { T("admin\(x.slot) · \(x.action)", .fuerte); if let d = x.target, !d.vacia { T(d, .menor, c.suave) }; T(Logica.hora(x.createdAt), .etiqueta, c.suave) } } }
    }
    private struct VerCodigo: View {
        let f: Fuentes; @State private var cual = Extensible.ficha
        var body: some View { TituloSeccion("Código", .archivo); Elegir("Archivo", f.archivos.keys.sorted().map { ($0, $0) }, cual) { cual = $0 }; let t = f.archivos[cual] ?? ""; Codigo(t.hasPrefix("data:") ? "Imagen o archivo de \(t.count / 1365 + 1) KB" : t.corta(60_000), copiar: false) }
    }
}
