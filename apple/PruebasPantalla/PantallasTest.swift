import XCTest

/// Recorre la app como lo haría una persona, tocando botones, y guarda una imagen de cada pantalla.
final class PantallasTest: XCTestCase {
    private var app: XCUIApplication!
    override func setUp() { continueAfterFailure = true }
    @MainActor private func abrir(_ opciones: String...) { app = XCUIApplication(); app.launchArguments = (opciones + ["ApplePersistenceIgnoreState"]).flatMap { ["-" + $0, "YES"] }; app.launch() }
    @MainActor private func foto(_ n: String, _ espera: Double = 0.8) {
        Thread.sleep(forTimeInterval: espera)
        #if os(macOS)
        let s = app.windows.firstMatch.screenshot()
        #else
        let s = XCUIScreen.main.screenshot()
        #endif
        let a = XCTAttachment(screenshot: s, quality: .medium); a.name = n; a.lifetime = .keepAlways; add(a)
    }
    @MainActor private func boton(_ n: String) -> XCUIElement { let q = app.buttons.matching(NSPredicate(format: "label == %@", n)); if q.count > 0 { return q.element(boundBy: q.count - 1) }
        #if os(macOS)
        for m in [app.menuButtons, app.popUpButtons] { let x = m.matching(NSPredicate(format: "label == %@ OR title == %@", n, n)).firstMatch; if x.exists { return x } }
        #endif
        return app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", n)).firstMatch }
    @MainActor private func pulsa(_ b: XCUIElement) {
        #if os(macOS)
        b.click()
        #else
        b.tap()
        #endif
    }
    @MainActor private func toca(_ n: String, bajar: Int = 6, linea: UInt = #line) {
        var b = boton(n); if !b.waitForExistence(timeout: 6) && bajar == 0 { XCTFail("no está el botón \(n)", line: linea); return }
        for _ in 0..<bajar where !(b.exists && b.isHittable) {
            #if os(macOS)
            // Primero la parte central; si no aparece, la barra lateral.
            for x in [0.6, 0.06] where !(boton(n).exists && boton(n).isHittable) { app.windows.firstMatch.coordinate(withNormalizedOffset: CGVector(dx: x, dy: 0.7)).scroll(byDeltaX: 0, deltaY: -260) }
            #else
            app.swipeUp(velocity: .slow)
            #endif
            b = boton(n)
        }
        if b.exists && b.isHittable { pulsa(b) } else { 
            #if os(macOS)
            XCTFail("no se puede tocar \(n). Parecidos: " + app.windows.firstMatch.debugDescription.split(separator: "\n").filter { $0.contains("Opciones") || $0.contains("MenuButton") || $0.contains("PopUpButton") }.prefix(6).joined(separator: " ~ "), line: linea)
            #else
            XCTFail("no se puede tocar \(n)", line: linea)
            #endif
        }
    }
    @MainActor private func cerrarHoja() { toca("Cerrar"); Thread.sleep(forTimeInterval: 0.6) }
    @MainActor private func cerrarPagina() {
        #if os(macOS)
        app.typeKey("w", modifierFlags: .command)
        #else
        toca("Cerrar la página")
        #endif
        Thread.sleep(forTimeInterval: 0.8)
    }
    @MainActor private func hay(_ t: String, _ segundos: Double = 10, _ linea: UInt = #line) { let p = NSPredicate(format: "label CONTAINS %@ OR value CONTAINS %@", t, t), fin = Date().addingTimeInterval(segundos); var si = false
        while !si && Date() < fin { si = app.staticTexts.matching(p).count > 0 || app.buttons.matching(p).count > 0; if !si { Thread.sleep(forTimeInterval: 0.3) } }; XCTAssertTrue(si, "no se ve «\(t)»", line: linea) }
    @MainActor private func deLado(_ n: String) {
        #if os(iOS)
        boton(n).swipeLeft()
        #endif
    }
    @MainActor private func baja(subir: Bool = false) {
        #if os(macOS)
        app.windows.firstMatch.coordinate(withNormalizedOffset: CGVector(dx: 0.6, dy: 0.7)).scroll(byDeltaX: 0, deltaY: subir ? 900 : -500)
        #else
        if subir { app.swipeDown(velocity: .fast) } else { app.swipeUp() }
        #endif
    }
    /// Por la barra de abajo o por «Más» en el iPhone; por la lateral en el Mac.
    @MainActor private func ir(_ r: String) {
        #if os(iOS)
        if !["Inicio", "Studio", "Termux", "Grupos", "Más"].contains(r) { if !boton("Más").exists { toca("Volver") }; toca("Más"); Thread.sleep(forTimeInterval: 0.4) }
        #endif
        toca(r); Thread.sleep(forTimeInterval: 0.4)
    }

    @MainActor func test1Acceso() {
        abrir(); hay("Comenzar gratis"); foto("01-portada"); toca("Comenzar gratis"); foto("02-registro"); toca("Ya tengo cuenta"); foto("03-entrar")
        let correo = app.textFields.firstMatch; pulsa(correo); correo.typeText("ana@correo.com"); let clave = app.secureTextFields.firstMatch; pulsa(clave); clave.typeText("unaclave"); foto("03-teclado"); clave.typeText("\n"); hay("Hola, Ana"); foto("04-inicio", 1.5)
    }
    @MainActor func test2Principales() {
        abrir("dentro", "version"); hay("Nueva versión: IceGloo 3.0.0 beta 10"); foto("05-version", 1.5); toca("Ahora no"); toca("Avisos"); foto("06-avisos"); cerrarHoja(); toca("Buscar"); foto("07-buscar"); cerrarHoja()
        ir("Studio"); hay("Laberinto de hielo"); foto("08-studio", 1.5); toca("Opciones del proyecto"); foto("09-menu")
        #if os(macOS)
        app.typeKey(.escape, modifierFlags: [])
        #else
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.1, dy: 0.9)).tap()
        #endif
        Thread.sleep(forTimeInterval: 0.6); toca("Laberinto de hielo"); foto("10-proyectos"); cerrarHoja(); toca("Probar"); Thread.sleep(forTimeInterval: 3); XCTAssertTrue(app.webViews.buttons["Contar"].waitForExistence(timeout: 30), "la página se ve"); foto("11-visor"); cerrarPagina()
        ir("Termux"); hay("Pide permiso"); foto("12-termux"); toca("Cómo conectar"); foto("13-guia-termux"); cerrarHoja()
        ir("Grupos"); foto("14-grupos"); toca("Estudio Norte"); foto("15-grupo", 1.2); toca("Miembros"); foto("16-miembros"); toca("Proyectos"); foto("16-proyectos-grupo"); toca("Ver todos los grupos")
        ir("Inicio"); toca("Actualizar"); foto("17-inicio")
    }
    @MainActor func test3Servicios() {
        abrir("dentro"); hay("Hola, Ana"); ir("Store"); foto("20-store"); toca("Notas rápidas"); foto("21-ficha"); cerrarHoja()
        ir("Chat IA"); foto("22-chat", 1.2); toca("Tareas"); foto("23-tareas"); toca("Memoria"); foto("24-memoria"); toca("Equipo"); foto("25-equipo")
        ir("Conectores"); foto("26-conectores"); toca("Claude"); foto("27-guia"); cerrarHoja(); toca("Añadir una IA"); foto("28-anadir"); cerrarHoja()
        ir("Colaborar"); foto("29-colaborar"); ir("Biblioteca"); foto("30-biblioteca"); toca("Historial"); foto("31-historial"); toca("Piezas"); foto("32-piezas"); ir("Novedades"); foto("33-novedades"); ir("Planes"); foto("34-planes")
    }
    @MainActor func test4Cuenta() {
        abrir("dentro"); hay("Hola, Ana"); ir("Ajustes"); foto("40-ajustes"); baja(); foto("41-ajustes"); baja(); foto("42-ajustes")
        ir("Administración"); foto("43-admin"); for p in ["Extensiones", "Cuentas", "Registro"] { if p == "Registro" && !boton(p).isHittable { deLado("Cuentas") }; toca(p); foto("44-admin-\(p.lowercased())", 1) }
    }
    @MainActor func test5Extensiones() {
        abrir("dentro"); hay("Hola, Ana"); ir("Extensiones"); foto("50-extensiones"); toca("Panel de grupos, "); foto("51-ficha"); cerrarHoja(); toca("Crear extensión"); foto("52-crear"); cerrarHoja()
        baja(subir: true); toca("Notas, "); foto("53-notas"); toca("Abrir"); Thread.sleep(forTimeInterval: 4)
        foto("54-pesada")
        #if os(macOS)
        XCTAssertEqual(app.windows.count, 2, "se abre en su propia ventana")
        #endif
        cerrarPagina()
        Thread.sleep(forTimeInterval: 1); toca("Aurora, "); let i = app.switches.firstMatch; if i.waitForExistence(timeout: 4) { pulsa(i) } else { toca("Usar su aspecto") }; cerrarHoja(); foto("55-aspecto"); ir("Inicio"); foto("56-aspecto-inicio")
    }
    @MainActor func test6SinConexion() {
        abrir("dentro", "sinred"); hay("Sin conexión. Sigue en Studio"); foto("60-sin-conexion", 1.5); ir("Grupos"); hay("Grupos necesita conexión"); foto("61-sin-conexion"); ir("Studio"); foto("62-studio")
    }
    @MainActor func test7Claro() {
        abrir("claro"); foto("70-portada", 1.5); abrir("dentro", "claro"); hay("Hola, Ana"); foto("71-inicio", 1.5); ir("Studio"); foto("72-studio", 1.2); ir("Termux"); foto("73-termux"); ir("Store"); foto("74-store"); ir("Chat IA"); foto("75-chat"); ir("Ajustes"); foto("76-ajustes")
    }
}
