// swift-tools-version: 6.0
import PackageDescription

// La lógica, sin pantallas: así se prueba también en Linux. La app se genera con project.yml.
let package = Package(
    name: "IceGloo", platforms: [.iOS(.v17), .macOS(.v14)],
    targets: [
        .target(name: "Nucleo", path: "Nucleo"),
        .testTarget(name: "Pruebas", dependencies: ["Nucleo"], path: ".", exclude: ["App", "Nucleo", "PruebasApp", "PruebasPantalla", "project.yml", "imagenes.py", "empaquetar.sh"], sources: ["Pruebas", "Muestra"]),
    ],
    swiftLanguageModes: [.v5]
)
