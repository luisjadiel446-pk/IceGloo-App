import Foundation

/// La misma base de datos que usan Android y Windows. Los permisos los aplica el servidor.
@MainActor final class FuenteNube: Fuente {
    private struct Fila: Decodable { var id: String }
    private struct Cambiada: Decodable { var updatedAt: String }
    private struct Enlazado: Decodable { var projectId: String? }
    private struct Auto: Decodable { var auto: Bool }
    private struct Ficho: Decodable { var clientId: String?; var clientName: String? }
    private struct AgenteApi: Decodable { var clientId: String; var provider: String; var model: String; var lastError: String? }
    private struct Puesto: Decodable { var clientId: String; var alias: String; var role: String?; @Quiza var coordinator: Bool; var projectId: String? }
    private struct ConArchivos: Decodable { @Quiza var files: [String: String] }
    private struct Resultado<T: Decodable>: Decodable { var result: T }
    private struct Nombres: Decodable { var models: [String] }
    private static let campos = "id,owner_id,name,files,main_file,is_team,updated_at"
    private let sb: Conexion
    init(_ sb: Conexion) { self.sb = sb }

    var yo: String { sb.sesion?.user.id ?? "" }
    var correo: String { (sb.sesion?.user.email ?? "").lowercased() }
    func soloAqui(_ id: String) -> Bool { false }
    private var ahora: String { Logica.fecha() }

    /// Llama a una función del servidor con la sesión actual.
    @discardableResult private func llamar(_ url: String, _ cuerpo: Json) async throws -> Data {
        do { return try await sb.pedir("POST", url, cuerpo) }
        catch let e as ErrorServidor { throw Explicado(e.codigo >= 500 && e.dice("El servidor respondió") ? "El servidor no respondió. Inténtalo de nuevo." : e.texto) }
    }
    @discardableResult private func funcion(_ nombre: String, _ cuerpo: Json) async throws -> Data { try await llamar("/functions/v1/" + nombre, cuerpo) }
    private func resultado<T: Decodable>(_ nombre: String, _ cuerpo: Json, _ t: T.Type = T.self) async throws -> T { try Formato.leer(Resultado<T>.self, await funcion(nombre, cuerpo)).result }
    private func admin(_ cuerpo: Json) async throws { try await funcion("admin", cuerpo) }

    // ---- Studio ----
    func proyectos() async throws -> [Proyecto] { try await sb.filas("ice_code_projects", "select=id,name,owner_id,is_team,created_at,updated_at&order=updated_at.desc") }
    func proyecto(_ id: String) async throws -> ProyectoLleno? { try await sb.filas("ice_code_projects", "select=\(Self.campos)&id=eq.\(id)", ProyectoLleno.self).first }
    func cambiado(_ id: String) async throws -> String? { try await sb.filas("ice_code_projects", "select=updated_at&id=eq.\(id)", Cambiada.self).first?.updatedAt }
    func guardar(_ id: String, poner: [String: String], quitar: [String], nombre: String?, principal: String?) async throws -> ProyectoLleno? {
        try await sb.rpc("save_ice_project", ["p_id": .texto(id), "p_set": .objeto(poner.mapValues(Json.texto)), "p_delete": .lista(quitar.map(Json.texto)), "p_name": Json(nombre), "p_main": Json(principal)], [ProyectoLleno].self).first
    }
    func crear(_ c: Contenido, equipo: Bool, id: String?) async throws -> ProyectoLleno {
        try await sb.insertar("ice_code_projects", ["id": .texto(id ?? Self.nuevo()), "owner_id": .texto(yo), "name": .texto(c.nombre), "files": .objeto(c.archivos.mapValues(Json.texto)), "main_file": Json(c.principal), "is_team": .bool(equipo)], Self.campos)
    }
    static func nuevo() -> String { UUID().uuidString.lowercased() }
    func borrarProyecto(_ id: String) async throws { try await sb.borrar("ice_code_projects", "id=eq.\(id)") }
    func versiones(_ proyecto: String?, cuantas: Int) async throws -> [Version] { try await sb.filas("ice_file_versions", "select=id,project_id,path,saved_by,by_ai,created_at&order=id.desc&limit=\(cuantas)" + (proyecto.map { "&project_id=eq.\($0)" } ?? "")) }
    func restaurar(_ version: Int) async throws -> ProyectoLleno? { try await sb.rpc("restore_file_version", ["p_id": .numero(Double(version))], [ProyectoLleno].self).first }
    func invitados() async throws -> [Invitado] { try await sb.filas("ice_code_members", "select=project_id,email&order=email.asc") }
    func invitar(_ proyecto: String, _ correo: String) async throws { try await sb.insertar("ice_code_members", ["project_id": .texto(proyecto), "email": .texto(correo)]) }
    func quitarInvitado(_ proyecto: String, _ correo: String) async throws { try await sb.borrar("ice_code_members", "project_id=eq.\(proyecto)&email=eq.\(correo.enUrl)") }
    func personas(_ ids: [String]) async throws -> [String: Perfil] {
        let l = Set(ids).sorted().joined(separator: ","); if l.isEmpty { return [:] }
        return Dictionary(try await sb.filas("ice_profiles", "select=*&user_id=in.(\(l))", Perfil.self).map { ($0.userId, $0) }) { a, _ in a }
    }
    func foto(_ ruta: String?) -> String? { ruta.map { Conexion.enlacePublico("avatars", $0) } }

    // ---- Extensiones ----
    func extensiones() async throws -> [Agregado] { try await sb.filas("ice_extensions", "select=id,name,description,version,permissions,section,theme,published,panel,panel_height,tool,icon,owner_id,revision&order=updated_at.desc&limit=200") }
    func misExtensiones() async throws -> [Puesta] { try await sb.filas("ice_extension_users", "select=extension_id,granted") }
    func agregarExtension(_ id: String, _ permisos: [String]) async throws { try await sb.rpc("add_extension", ["p_id": .texto(id), "p_granted": .lista(permisos.map(Json.texto))]) }
    func quitarExtension(_ id: String) async throws { try await sb.borrar("ice_extension_users", "extension_id=eq.\(id)&user_id=eq.\(yo)") }
    func archivosExtension(_ id: String) async throws -> [String: String] { guard let f = try await sb.filas("ice_extensions", "select=files&id=eq.\(id)", ConArchivos.self).first else { throw Explicado("Esa extensión ya no está disponible.") }; return f.files }
    func leerDatos(_ id: String, comun: Bool, clave: String, exacta: Bool) async throws -> [DatoExtension] { try await sb.rpc("extension_read", ["p_id": .texto(id), "p_shared": .bool(comun), "p_key": .texto(clave), "p_exact": .bool(exacta)], [DatoExtension].self) }
    func escribirDato(_ id: String, comun: Bool, clave: String, valor: Json?) async throws { try await sb.rpc("extension_write", ["p_id": .texto(id), "p_shared": .bool(comun), "p_key": .texto(clave), "p_value": valor ?? .nulo]) }
    func publicarExtension(_ proyecto: String) async throws -> Bool { try await sb.rpc("publish_extension", ["p_project": .texto(proyecto)], String?.self) != nil }
    func entrarExtension(_ id: String, aceptar: Bool) async throws -> Registro? { try await sb.rpc("extension_login", ["p_id": .texto(id), "p_accept": .bool(aceptar)], Registro?.self) }
    func envios() async throws -> [Envio] { try await sb.filas("ice_extension_reviews", "select=id,name,description,version,permissions,kind,status,note,owner_id,updated_at&order=updated_at&limit=200") }
    func archivosEnvio(_ id: String) async throws -> [String: String] { guard let f = try await sb.filas("ice_extension_reviews", "select=files&id=eq.\(id)", ConArchivos.self).first else { throw Explicado("Ese envío ha cambiado. Actualiza la lista.") }; return f.files }
    func revisarEnvio(_ id: String, _ bien: Bool, _ nota: String) async throws { try await sb.rpc("review_extension", ["p_id": .texto(id), "p_ok": .bool(bien), "p_note": .texto(nota)]) }
    func desarrolladores() async throws -> [Desarrollador] { try await sb.rpc("list_devs", [:], [Desarrollador].self) }
    func ponerDesarrollador(_ usuario: String, _ si: Bool) async throws { try await sb.rpc("set_dev", ["p_username": .texto(usuario), "p_on": .bool(si)]) }
    func retirarExtension(_ id: String) async throws { try await sb.rpc("withdraw_extension", ["p_id": .texto(id)]) }

    // ---- Store ----
    func store() async throws -> [Publicacion] { try await sb.filas("store_list", "select=*&order=created_at.desc&limit=200") }
    func publicacionDe(_ proyecto: String) async throws -> Publicacion? { try await sb.filas("store_items", "select=*&project_id=eq.\(proyecto)", Publicacion.self).first }
    func publicar(_ ficha: Ficha, icono: Data?, anterior: Publicacion?, proyecto: String?, principal: String, archivos: [String: Data]) async throws {
        let carpeta = "\(yo)/\(Self.nuevo())"; var subidos: [String] = []
        let windows = proyecto == nil && principal.lowercased().hasSuffix(".exe")
        let (final, tipo) = proyecto != nil ? ("", "text/plain;charset=utf-8") : windows ? (".exe", "application/vnd.microsoft.portable-executable") : (".apk", "application/vnd.android.package-archive")
        do {
            // La ruta usa un número para admitir cualquier nombre; el nombre real queda en la base.
            var lista: [Json] = []
            for (nombre, datos) in archivos.sorted(by: { ($0.key == principal ? 0 : 1, $0.key) < ($1.key == principal ? 0 : 1, $1.key) }) {
                let ruta = "\(carpeta)/\(lista.count)\(final)"; try await sb.subir("store", ruta, datos, tipo); subidos.append(ruta); lista.append(["name": .texto(nombre), "path": .texto(ruta)])
            }
            var imagenes = anterior?.images ?? []
            if let icono { try await sb.subir("store", "\(carpeta)/icon", icono, "image/png"); subidos.append("\(carpeta)/icon"); imagenes = ["\(carpeta)/icon"] }
            let fila: Json = [
                "title": .texto(ficha.titulo), "description": .texto(ficha.descripcion), "category": .texto(proyecto != nil ? ficha.categoria : windows ? "windows" : "apk"), "version": .texto(ficha.version),
                "orientation": .texto(proyecto == nil ? "any" : ficha.orientacion), "fullscreen": .bool(proyecto != nil && ficha.completa),
                "images": .lista(imagenes.map(Json.texto)), "files": .lista(lista), "main_file": proyecto == nil ? .nulo : .texto(principal), "project_id": Json(proyecto),
            ]
            if let anterior { if try await sb.contarCambio("store_items", "id=eq.\(anterior.id)", fila, "id") != 1 { throw Explicado("No se pudo publicar. Inténtalo de nuevo.") } }
            else { _ = try await sb.insertar("store_items", fila, "id", Fila.self) }
        } catch { await limpiar(subidos); throw error }
        if let anterior { await limpiar(anterior.files.map(\.path) + (icono != nil ? anterior.images : [])) }
    }
    // Lo publicado ya está bien aunque queden restos de lo anterior.
    private func limpiar(_ rutas: [String]) async { if !rutas.isEmpty { try? await sb.borrarArchivos("store", rutas) } }
    func retirar(_ p: Publicacion) async throws { try await sb.borrar("store_items", "id=eq.\(p.id)"); await limpiar(p.files.map(\.path) + p.images) }
    func puntuar(_ id: String, _ estrellas: Int) async throws { try await sb.unir("store_ratings", ["item_id": .texto(id), "user_id": .texto(yo), "stars": .numero(Double(estrellas))]) }
    func anotarUso(_ id: String) async throws { try await sb.rpc("store_download", ["p_id": .texto(id)]) }
    func usos() async throws -> [Uso] { try await sb.rpc("store_daily", [:], [Uso].self) }
    func enlaceArchivo(_ ruta: String) -> String { Conexion.enlacePublico("store", ruta) }
    func leer(_ p: Publicacion) async throws -> [String: String] {
        try await withThrowingTaskGroup(of: (String, String).self) { g in
            for a in p.files { let enlace = enlaceArchivo(a.path); g.addTask { @MainActor in (a.name, String(decoding: try await self.sb.bajar(enlace), as: UTF8.self)) } }
            return try await g.reduce(into: [:]) { $0[$1.0] = $1.1 }
        }
    }
    func bajar(_ enlace: String) async throws -> Data { try await sb.bajar(enlace) }
    func compilaciones() async throws -> [Compilacion] { try await resultado("apk-build", ["action": "list"]) }
    func compilar(_ proyecto: String, _ titulo: String, _ icono: Data?, _ plataforma: String) async throws {
        var cuerpo: [String: Json] = ["action": "build", "platform": .texto(plataforma), "project_id": .texto(proyecto), "title": .texto(titulo)]
        if let icono { cuerpo["icon"] = .texto(icono.base64EncodedString()) }
        try await funcion("apk-build", .objeto(cuerpo))
    }
    func descarga(_ id: String) async throws -> Descarga { try await resultado("apk-build", ["action": "download", "id": .texto(id)]) }

    // ---- Grupos ----
    func grupos() async throws -> [Grupo] { try await sb.filas("ice_groups", "select=id,name,description,owner_id&order=created_at.asc") }
    func miembros() async throws -> [Miembro] { try await sb.filas("ice_group_members", "select=group_id,user_id,role,status&order=created_at.asc") }
    func crearGrupo(_ nombre: String, _ descripcion: String) async throws -> Grupo { try await sb.insertar("ice_groups", ["name": .texto(nombre), "description": .texto(descripcion)], "id,name,description,owner_id") }
    func borrarGrupo(_ id: String) async throws { try await sb.borrar("ice_groups", "id=eq.\(id)") }
    func aceptarGrupo(_ id: String) async throws { try await sb.cambiar("ice_group_members", "group_id=eq.\(id)&user_id=eq.\(yo)", ["status": "active"]) }
    func quitarMiembro(_ grupo: String, _ persona: String) async throws { try await sb.borrar("ice_group_members", "group_id=eq.\(grupo)&user_id=eq.\(persona)") }
    func invitarAlGrupo(_ grupo: String, _ usuario: String, _ rol: String) async throws -> Bool {
        guard let id = try await sb.rpc("find_user", ["p_username": .texto(usuario)], String?.self) else { return false }
        try await sb.insertar("ice_group_members", ["group_id": .texto(grupo), "user_id": .texto(id), "role": .texto(rol)]); return true
    }
    func ponerRol(_ grupo: String, _ persona: String, _ rol: String) async throws { if !(try await sb.rpc("set_group_role", ["p_group": .texto(grupo), "p_user": .texto(persona), "p_role": .texto(rol)], Bool.self)) { throw Explicado("Solo quien creó el grupo puede cambiar los roles.") } }
    func proyectosDeGrupo(_ grupo: String) async throws -> [String] { try await sb.filas("ice_group_projects", "select=project_id&group_id=eq.\(grupo)", Enlazado.self).compactMap(\.projectId) }
    func compartir(_ grupo: String, _ proyecto: String) async throws { try await sb.insertar("ice_group_projects", ["group_id": .texto(grupo), "project_id": .texto(proyecto)]) }
    func dejarDeCompartir(_ grupo: String, _ proyecto: String) async throws { try await sb.borrar("ice_group_projects", "group_id=eq.\(grupo)&project_id=eq.\(proyecto)") }
    func mensajesGrupo(_ grupo: String) async throws -> [MensajeGrupo] { try await sb.filas("ice_group_messages", "select=id,user_id,content,created_at&group_id=eq.\(grupo)&order=id.desc&limit=100").reversed() }
    func escribirGrupo(_ grupo: String, _ texto: String) async throws { try await sb.insertar("ice_group_messages", ["group_id": .texto(grupo), "content": .texto(texto)]) }

    // ---- Equipo de IA ----
    func proyectoIA() async throws -> String? { try await sb.filas("team_focus", "select=project_id", Enlazado.self).first?.projectId }
    func ponerProyectoIA(_ id: String) async throws { if try await sb.contarCambio("team_focus", "user_id=eq.\(yo)", ["project_id": .texto(id)], "project_id") == 0 { try await sb.insertar("team_focus", ["project_id": .texto(id)]) } }
    func mensajesIA(_ proyecto: String) async throws -> [MensajeIA] { try await sb.filas("team_messages", "select=id,author_client,author_name,content,created_at&project_id=eq.\(proyecto)&order=id.desc&limit=100").reversed() }
    func escribirIA(_ proyecto: String, _ texto: String) async throws {
        try await sb.insertar("team_messages", ["content": .texto(texto), "project_id": .texto(proyecto)])
        // Despierta a las IA por API. El mensaje ya está guardado aunque esto falle.
        _ = try? await funcion("team-ai", ["action": "wake"])
    }
    func vaciarChat(_ proyecto: String) async throws { try await sb.borrar("team_messages", "project_id=eq.\(proyecto)") }
    func tareas(_ proyecto: String) async throws -> [Tarea] { try await sb.filas("team_tasks", "select=id,title,assignee,status&project_id=eq.\(proyecto)&order=id.asc&limit=100") }
    func nuevaTarea(_ proyecto: String, _ titulo: String) async throws { try await sb.insertar("team_tasks", ["title": .texto(titulo), "project_id": .texto(proyecto)]) }
    func cambiarTarea(_ t: Tarea) async throws { try await sb.cambiar("team_tasks", "id=eq.\(t.id)", ["status": .texto(t.status), "assignee": Json(t.assignee), "updated_at": .texto(ahora)]) }
    func borrarTarea(_ id: Int) async throws { try await sb.borrar("team_tasks", "id=eq.\(id)") }
    func memoria(_ proyecto: String) async throws -> Memoria { try await sb.filas("team_memory", "select=summary,done,pending&project_id=eq.\(proyecto)").first ?? Memoria() }
    func guardarMemoria(_ proyecto: String, _ m: Memoria) async throws {
        let suyo: [String: Json] = ["summary": .texto(m.summary), "done": .texto(m.done), "pending": .texto(m.pending)]
        if try await sb.contarCambio("team_memory", "project_id=eq.\(proyecto)", .objeto(suyo.merging(["updated_at": .texto(ahora)]) { a, _ in a }), "project_id") == 0 { try await sb.insertar("team_memory", .objeto(suyo.merging(["project_id": .texto(proyecto)]) { a, _ in a })) }
    }
    func agentes(_ proyecto: String?) async throws -> [Agente] {
        async let f = sb.filas("mcp_tokens", "select=client_id,client_name&expires_at=gt.\(ahora)", Ficho.self)
        async let a = sb.filas("team_agents", "select=client_id,provider,model,last_error", AgenteApi.self)
        async let p = sb.filas("team_members", "select=client_id,alias,role,coordinator,project_id", Puesto.self)
        let (fichas, apis, puestos) = try await (f, a, p)
        var orden: [String] = [], nombres: [String: String] = [:]
        for x in fichas { if let id = x.clientId { if nombres[id] == nil { orden.append(id) }; nombres[id] = x.clientName ?? "IA" } }
        for x in apis where nombres[x.clientId] == nil { orden.append(x.clientId); nombres[x.clientId] = "IA" }
        return orden.map { id in
            // En un proyecto nuevo, la IA conserva el nombre que tenía en otro.
            let suyos = puestos.filter { $0.clientId == id }, aqui = proyecto == nil ? nil : suyos.first { $0.projectId == proyecto }, api = apis.first { $0.clientId == id }
            return Agente(id: id, alias: (aqui ?? suyos.first)?.alias ?? nombres[id]!.corta(40), rol: aqui?.role ?? "", coordina: aqui?.coordinator == true, proveedor: api?.provider, modelo: api?.model, fallo: api?.lastError)
        }
    }
    func guardarAgente(_ proyecto: String, _ a: Agente) async throws {
        // Solo puede haber una coordinadora por proyecto: primero se quita la anterior.
        if a.coordina { try await sb.cambiar("team_members", "project_id=eq.\(proyecto)&coordinator=eq.true&client_id=neq.\(a.id.enUrl)", ["coordinator": false]) }
        if try await sb.contarCambio("team_members", "project_id=eq.\(proyecto)&client_id=eq.\(a.id.enUrl)", ["alias": .texto(a.alias), "coordinator": .bool(a.coordina)], "project_id") == 0 {
            try await sb.insertar("team_members", ["client_id": .texto(a.id), "project_id": .texto(proyecto), "alias": .texto(a.alias), "coordinator": .bool(a.coordina)])
        }
    }
    func modelos(_ proveedor: String, _ clave: String) async throws -> [String] { try Formato.leer(Nombres.self, await funcion("team-ai", ["action": "models", "provider": .texto(proveedor), "key": .texto(clave)])).models }
    func agregarIA(_ nombre: String, _ proveedor: String, _ clave: String, _ modelo: String, _ escribe: Bool) async throws { try await funcion("team-ai", ["action": "add", "name": .texto(nombre), "provider": .texto(proveedor), "key": .texto(clave), "model": .texto(modelo), "can_write": .bool(escribe)]) }
    func quitarIA(_ id: String) async throws { try await funcion("team-ai", ["action": "delete", "client_id": .texto(id)]) }
    func apps() async throws -> [AppConectada] { try await sb.filas("mcp_tokens", "select=id,client_name,can_write,can_publish,created_at,last_used_at&expires_at=gt.\(ahora)&order=created_at.desc") }
    func revocar(_ id: String) async throws { try await sb.borrar("mcp_tokens", "id=eq.\(id)") }
    func conexiones() async throws -> [ConexionMcp] { try Formato.leer([ConexionMcp].self, await llamar(Servidor.mcp, ["action": "list"])) }
    func probarConexion(_ url: String) async throws -> PruebaMcp { try Formato.leer(PruebaMcp.self, await llamar(Servidor.mcp, ["action": "test", "url": .texto(url)])) }
    func guardarConexion(_ nombre: String, _ url: String) async throws { try await llamar(Servidor.mcp, ["action": "save", "name": .texto(nombre), "url": .texto(url)]) }
    func borrarConexion(_ id: String) async throws { try await llamar(Servidor.mcp, ["action": "delete", "id": .texto(id)]) }

    // ---- Terminal ----
    func terminales() async throws -> [SesionTerminal] { try await sb.filas("terminal_sessions", "select=project_id,isolated,seen_at,session,info") }
    func comandos() async throws -> [ComandoTerminal] { try await sb.filas("terminal_commands", "select=id,project_id,author_name,command,status,decision,output,exit_code,created_at,folder&order=id.desc&limit=20") }
    func decidir(_ id: Int, _ si: Bool) async throws -> Bool { try await sb.rpc("terminal_decide", ["p_id": .numero(Double(id)), "p_ok": .bool(si)], Bool.self) }
    func permisosTerminal() async throws -> [PermisoTerminal] { try await sb.filas("terminal_grants", "select=client_id,name,session&order=created_at") }
    func permitirTodo(_ id: Int) async throws -> Bool { try await sb.rpc("terminal_allow", ["p_id": .numero(Double(id))], Bool.self) }
    func quitarPermiso(_ ia: String) async throws -> Bool { try await sb.rpc("terminal_revoke", ["p_client": .texto(ia)], Bool.self) }
    func automaticos() async throws -> Bool { try await sb.filas("terminal_settings", "select=auto", Auto.self).first?.auto == true }
    func ponerAutomaticos(_ si: Bool) async throws { if try await sb.contarCambio("terminal_settings", "user_id=eq.\(yo)", ["auto": .bool(si)], "auto") == 0 { try await sb.insertar("terminal_settings", ["auto": .bool(si)]) } }

    // ---- Administración: el servidor comprueba otra vez quién pide cada cosa ----
    func totales() async throws -> Totales { try await resultado("admin", ["action": "stats"]) }
    func articulos(soloPendientes: Bool, busca: String) async throws -> [ArticuloAdmin] { try await resultado("admin", ["action": .texto(soloPendientes ? "reviews" : "store"), "query": .texto(busca)]) }
    func revisar(_ a: ArticuloAdmin, _ bien: Bool, _ motivo: String) async throws { try await admin(["action": "review", "id": .texto(a.id), "ok": .bool(bien), "note": .texto(motivo), "path": Json(a.files.first?.path)]) }
    func ocultar(_ id: String, _ si: Bool) async throws { try await admin(["action": "hide", "id": .texto(id), "hidden": .bool(si)]) }
    func borrarArticulo(_ id: String) async throws { try await admin(["action": "delete_item", "id": .texto(id)]) }
    func cuentas(_ busca: String) async throws -> [CuentaAdmin] { try await resultado("admin", ["action": "users", "query": .texto(busca)]) }
    func enviarRecuperacion(_ id: String) async throws { try await admin(["action": "recover", "user_id": .texto(id)]) }
    func cambiarCorreoDe(_ id: String, _ correo: String) async throws { try await admin(["action": "change_email", "user_id": .texto(id), "email": .texto(correo)]) }
    func suspender(_ id: String, _ si: Bool) async throws { try await admin(["action": "suspend", "user_id": .texto(id), "suspended": .bool(si)]) }
    func restablecerPerfil(_ id: String) async throws { try await admin(["action": "reset_profile", "user_id": .texto(id)]) }
    func registro(entero: Bool) async throws -> [Apunte] { try await resultado("admin", ["action": .texto(entero ? "export" : "log")]) }
}

/// Lo que se pide para la cuenta y para la pantalla de Inicio.
@MainActor final class Nube {
    private struct Fecha: Decodable { var createdAt: String }
    private struct SoloId: Decodable { var id: String }
    private struct Cliente: Decodable { var clientName: String? }
    private struct ModeloIA: Decodable { var model: String }
    private struct Vista: Decodable { var seenAt: String }
    let conexion: Conexion, fuente: Fuente
    private var sb: Conexion { conexion }
    private var yo: String { fuente.yo }
    var usuario: Usuario? { sb.sesion?.user }
    init(_ c: Conexion, _ f: Fuente) { conexion = c; fuente = f }

    func nombreLibre(_ n: String) async throws -> Bool { try await sb.rpc("username_available", ["p_username": .texto(n)], Bool.self) }
    func perfil() async throws -> Perfil { guard let p = try await sb.filas("ice_profiles", "select=*&user_id=eq.\(yo)", Perfil.self).first else { throw Explicado("No se encontró tu perfil. Inténtalo de nuevo.") }; return p }
    func esAdmin() async throws -> Bool { !(try await sb.filas("ice_admins", "select=slot&user_id=eq.\(yo)", Json.self)).isEmpty }
    func esDev() async throws -> Bool { !(try await sb.filas("ice_devs", "select=user_id&user_id=eq.\(yo)", Json.self)).isEmpty }
    func guardarPerfil(_ usuario: String, _ nombre: String, _ bio: String) async throws { try await sb.cambiar("ice_profiles", "user_id=eq.\(yo)", ["username": .texto(usuario), "display_name": .texto(nombre), "bio": .texto(bio)]) }
    func cambiarFoto(_ anterior: String?, _ jpeg: Data?) async throws {
        let ruta = jpeg == nil ? nil : "\(yo)/\(FuenteNube.nuevo()).jpg"
        if let jpeg, let ruta { try await sb.subir("avatars", ruta, jpeg, "image/jpeg") }
        try await sb.cambiar("ice_profiles", "user_id=eq.\(yo)", ["avatar": Json(ruta)])
        // La foto nueva ya está puesta aunque la vieja no se pueda borrar.
        if let anterior { try? await sb.borrarArchivos("avatars", [anterior]) }
    }
    func sesiones() async throws -> [SesionActiva] { try await sb.rpc("my_sessions", [:], [SesionActiva].self) }
    func espacio() async throws -> Int { try await sb.rpc("my_storage", [:], Int.self) }
    func factorActivo() async throws -> String? { try await sb.leerUsuario().factors.first(where: \.activo)?.id }
    func comprobarCodigo(_ codigo: String, factor: String? = nil) async throws {
        var f = factor; if f == nil { f = try await factorActivo() }
        guard let f else { throw Explicado("La verificación en dos pasos no está activa.") }
        try await sb.comprobarCodigo(f, codigo)
    }
    func quitarDosPasos() async throws { if let f = try await factorActivo() { try await sb.quitarFactor(f) }; try await sb.renovar() }

    func resumen() async throws -> Resumen {
        let ahora = Date(); @Sendable func t(_ s: Double) -> String { Logica.fecha(ahora.addingTimeInterval(s)) }
        async let proyectos = fuente.proyectos()
        async let cambios = sb.filas("ice_file_versions", "select=created_at&created_at=gte.\(t(-14 * 86400))&limit=1000", Fecha.self)
        async let publicaciones = sb.filas("store_items", "select=id&owner_id=eq.\(yo)", SoloId.self)
        async let conectadas = sb.filas("mcp_tokens", "select=client_name&expires_at=gt.\(t(0))", Cliente.self)
        async let agentes = sb.filas("team_agents", "select=model", ModeloIA.self)
        async let terminales = sb.filas("terminal_sessions", "select=seen_at", Vista.self)
        async let comandos = sb.filas("terminal_commands", "select=id,author_name,command,created_at&status=eq.pendiente&decision=is.null&created_at=gte.\(t(-600))", Comando.self)
        async let invitaciones = sb.filas("ice_group_members", "select=group_id&user_id=eq.\(yo)&status=eq.invited", Json.self)
        let p = try await proyectos; var ias: [String] = []
        for n in try await conectadas.map({ $0.clientName ?? "IA" }) + agentes.map(\.model) where !ias.contains(n) { ias.append(n) }
        return Resumen(proyectos: p, nuevos: p.filter { Logica.momento($0.createdAt) > ahora.addingTimeInterval(-7 * 86400) }.count, actividad: Logica.porDia(try await cambios.map { Logica.momento($0.createdAt) }, 14), publicaciones: try await publicaciones.count,
                       ias: ias, terminal: try await terminales.contains { Logica.momento($0.seenAt) > ahora.addingTimeInterval(-30) }, comandos: try await comandos, invitaciones: try await invitaciones.count)
    }
}
