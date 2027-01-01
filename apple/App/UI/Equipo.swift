import ImageIO
#if os(iOS)
import PhotosUI
#endif
import Security
import SwiftUI
import UniformTypeIdentifiers
#if os(iOS)
import UIKit
#else
import AppKit
#endif

/// Lo que se le pide al iPhone o al Mac: portapapeles, navegador, archivos y datos guardados.
@MainActor enum Equipo {
    static let carpeta = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent(Bundle.main.bundleIdentifier ?? "IceGloo", isDirectory: true)
    /// «3.0.0 beta 9». Sale de project.yml.
    static let version = Bundle.main.object(forInfoDictionaryKey: "VersionVisible") as? String ?? "3.0.0"
    #if os(iOS)
    static let aparato = UIDevice.current.userInterfaceIdiom == .pad ? "este iPad" : "este iPhone"
    #else
    static let aparato = "este Mac"
    #endif
    static let bibliotecas = Bibliotecas(FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0].appendingPathComponent("bibliotecas", isDirectory: true))

    static func copiar(_ t: String) {
        #if os(iOS)
        UIPasteboard.general.string = t
        #else
        NSPasteboard.general.clearContents(); NSPasteboard.general.setString(t, forType: .string)
        #endif
        AccessibilityNotification.Announcement("Copiado").post()
    }
    #if MUESTRA
    static var abierto: String?
    #endif
    /// Abre una dirección web en el navegador. Nada que no sea http o https.
    @discardableResult static func abrir(_ enlace: String?) -> Bool {
        guard let enlace, let u = URL(string: enlace), ["http", "https"].contains(u.scheme?.lowercased()) else { return false }
        return lanzar(u)
    }
    /// Abre la app de códigos, Cursor, VS Code o Atajos. false si no hay ninguna instalada.
    static func abrirApp(_ enlace: String) async -> Bool {
        guard ["otpauth://totp/", "cursor://anysphere.cursor-deeplink/", "vscode:mcp/", "shortcuts://create-shortcut"].contains(where: enlace.hasPrefix), let u = URL(string: enlace) else { return false }
        #if os(iOS)
        return await UIApplication.shared.open(u)
        #else
        return NSWorkspace.shared.urlForApplication(toOpen: u) != nil && lanzar(u)
        #endif
    }
    private static func lanzar(_ u: URL) -> Bool {
        #if MUESTRA
        abierto = u.absoluteString; return true
        #elseif os(iOS)
        UIApplication.shared.open(u); return true
        #else
        return NSWorkspace.shared.open(u)
        #endif
    }

    /// Cómo se presenta este aparato en la lista de sesiones.
    static var agente: String {
        let v = ProcessInfo.processInfo.operatingSystemVersion, version = "\(v.majorVersion).\(v.minorVersion)"
        #if os(iOS)
        return "IceGloo/3.0.0 (iOS \(version); \(UIDevice.current.userInterfaceIdiom == .pad ? "iPad" : "iPhone"))"
        #else
        return "IceGloo/3.0.0 (macOS \(version); Mac)"
        #endif
    }

    /// El archivo entero, o nil si pasa del máximo o no se puede leer.
    static func leer(_ u: URL, _ maximo: Int) -> Data? {
        let permiso = u.startAccessingSecurityScopedResource(); defer { if permiso { u.stopAccessingSecurityScopedResource() } }
        guard let t = try? u.resourceValues(forKeys: [.fileSizeKey]).fileSize, t <= maximo, let d = try? Data(contentsOf: u), d.count <= maximo else { return nil }
        return d
    }
    /// La deja cuadrada, a 400 × 400. nil si no es una imagen o no cabe.
    nonisolated static func recortar(_ datos: Data, png: Bool) -> Data? {
        let lado = 400
        guard let f = CGImageSourceCreateWithData(datos as CFData, nil), let p = CGImageSourceCopyPropertiesAtIndex(f, 0, nil) as? [CFString: Any], let w = p[kCGImagePropertyPixelWidth] as? Int, let h = p[kCGImagePropertyPixelHeight] as? Int, min(w, h) > 0 else { return nil }
        let mayor = min(Int((Double(lado) * Double(max(w, h)) / Double(min(w, h))).rounded(.up)), 8000)
        let como: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: mayor]
        guard let i = CGImageSourceCreateThumbnailAtIndex(f, 0, como as CFDictionary), let l = CGContext(data: nil, width: lado, height: lado, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: (png ? CGImageAlphaInfo.premultipliedLast : .noneSkipLast).rawValue) else { return nil }
        if !png { l.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1)); l.fill(CGRect(x: 0, y: 0, width: lado, height: lado)) }
        let e = Double(lado) / Double(min(i.width, i.height)), ancho = Double(i.width) * e, alto = Double(i.height) * e
        l.interpolationQuality = .high; l.draw(i, in: CGRect(x: (Double(lado) - ancho) / 2, y: (Double(lado) - alto) / 2, width: ancho, height: alto))
        guard let fin = l.makeImage() else { return nil }
        let s = NSMutableData(); guard let d = CGImageDestinationCreateWithData(s, (png ? UTType.png : .jpeg).identifier as CFString, 1, nil) else { return nil }
        CGImageDestinationAddImage(d, fin, [kCGImageDestinationLossyCompressionQuality: 0.85] as CFDictionary)
        return CGImageDestinationFinalize(d) && (!png || s.length <= 500_000) ? s as Data : nil
    }
}

/// Ajustes pequeños que no son secretos.
@MainActor final class Ajuste: Recuerdo {
    nonisolated init() {}
    func leer(_ n: String) -> String? { UserDefaults.standard.string(forKey: n) }
    func poner(_ n: String, _ v: String?) { if let v { UserDefaults.standard.set(v, forKey: n) } else { UserDefaults.standard.removeObject(forKey: n) } }
}
/// La sesión va en el llavero del sistema, solo para este aparato y nunca en copias de seguridad.
@MainActor final class Llavero: Recuerdo {
    /// Lo último puesto. Si el llavero no responde, la sesión dura lo que la app abierta.
    private var visto: [String: String?] = [:]
    nonisolated init() {}
    private func ficha(_ n: String) -> [CFString: Any] { [kSecClass: kSecClassGenericPassword, kSecAttrService: Bundle.main.bundleIdentifier ?? "IceGloo", kSecAttrAccount: n] }
    func leer(_ n: String) -> String? {
        if let v = visto[n] { return v }
        var f = ficha(n), sale: CFTypeRef?; f[kSecReturnData] = true; f[kSecMatchLimit] = kSecMatchLimitOne
        let v = SecItemCopyMatching(f as CFDictionary, &sale) == errSecSuccess ? (sale as? Data).flatMap { String(data: $0, encoding: .utf8) } : nil
        visto[n] = .some(v); return v
    }
    func poner(_ n: String, _ v: String?) {
        if let ya = visto[n], ya == v { return }
        visto[n] = .some(v); guard let d = v.map({ Data($0.utf8) }) else { SecItemDelete(ficha(n) as CFDictionary); return }
        if SecItemUpdate(ficha(n) as CFDictionary, [kSecValueData: d] as CFDictionary) == errSecItemNotFound { var f = ficha(n); f[kSecValueData] = d; f[kSecAttrAccessible] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly; SecItemAdd(f as CFDictionary, nil) }
    }
}

/// Una acción en marcha con su aviso.
@MainActor @Observable final class Gestion {
    private(set) var ocupada = false; var aviso: Aviso?
    func lanzar(_ hacer: @escaping () async -> Aviso, alIrBien: @escaping () -> Void = {}) {
        if ocupada { return }; ocupada = true; aviso = nil
        Task { let a = await hacer(); aviso = a; ocupada = false; if !a.error { alIrBien() } }
    }
}

/// Botón que elige una imagen: de Fotos en el iPhone, de un archivo en el Mac. Entrega nil si no se puede leer.
struct ElegirImagen: View {
    let texto: String; var icono = Dibujo.subir; var png = false; var ocupado = false; let alElegir: (Data?) -> Void
    @State private var abierto = false; @State private var leyendo = false
    #if os(iOS)
    @State private var foto: PhotosPickerItem?
    #endif
    private func poner(_ d: Data?) { let png = png; leyendo = true; Task { let r = await Task.detached { d.flatMap { Equipo.recortar($0, png: png) } }.value; leyendo = false; alElegir(r) } }
    var body: some View {
        let b = Boton(texto, .borde, icono: icono, ocupado: ocupado || leyendo, lleno: true) { abierto = true }
        #if os(iOS)
        b.photosPicker(isPresented: $abierto, selection: $foto, matching: .images).onChange(of: foto) { _, f in guard let f else { return }; foto = nil; leyendo = true; Task { poner(try? await f.loadTransferable(type: Data.self)) } }
        #else
        b.fileImporter(isPresented: $abierto, allowedContentTypes: [.image]) { if case .success(let u) = $0 { poner(Equipo.leer(u, 40_000_000)) } }
        #endif
    }
}
/// Un texto que se guarda en un archivo.
struct ArchivoTexto: FileDocument {
    static let readableContentTypes = [UTType.commaSeparatedText]
    var texto: String; init(_ t: String) { texto = t }
    init(configuration: ReadConfiguration) throws { texto = "" }
    func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper { FileWrapper(regularFileWithContents: Data(texto.utf8)) }
}
