import SwiftUI

private let novedades: [(version: String, fecha: String, cambios: [String])] = [
    ("3.0 beta", "1 ene 2027", ["IceGloo también en iPhone y Mac, con una app propia hecha en Swift.", "Conecta tu móvil o tu PC con «icegloo servir»: autorizas a una IA una vez y trabaja en la terminal sin preguntarte cada comando.", "Da o quita ese permiso desde Chat IA, Termux o el chat de la propia IA.", "Apps para iPhone y Mac.", "Modo sin conexión: sigue en Studio, en tus extensiones y en las páginas que ya abriste. Lo que cambies se sube al volver internet.", "Toca Claude, ChatGPT, Gemini u otra IA en Conectores y se abre donde se añade IceGloo.", "La app te avisa cuando hay una versión nueva.", "Los enlaces compartidos de la Store se abren en la app.", "Icono nuevo.", "Extensiones ligeras: cambian los colores, ponen paneles en Inicio o suman herramientas a Studio.", "Extensiones pesadas: apps completas con su propio diseño. Puedes ponerles un icono y abrirlas fuera de IceGloo.", "Tú decides qué ve cada extensión, a qué sitios se conecta y si te registras en ella.", "App de Android nueva, escrita en Kotlin: ya no es la web por dentro.", "Diseño v2.5 en todas las secciones, con tema claro.", "Roles en los grupos: administrador, editor y lector.", "Crea programas de Windows desde Studio (cupo compartido: 1 de Windows o 2 APK cada 3 días).", "Los APK y programas se revisan antes de salir en la Store.", "Verificación en dos pasos y sesiones activas.", "Consultas de terminal sin preguntar (apagado por defecto)."]),
    ("2.0", "31 dic 2026", ["Diseño nuevo en toda la aplicación.", "Apps para Windows y Android.", "Pantallas de Inicio, Colaborar, Analíticas e Historial.", "Vista previa en vivo en Studio.", "Aprueba los comandos de tus IA desde la app (icegloo terminal --web).", "Si falla la conexión, Studio reintenta guardar."]),
    ("1.3", "31 dic 2026", ["Crea un programa de Windows (.exe) de tu proyecto desde Studio.", "Cupo compartido cada 3 días: 1 de Windows o 2 APK de Android."]),
    ("1.2", "30 dic 2026", ["Crea un APK de tu proyecto desde Studio (2 cada 3 días)."]),
    ("1.1", "30 dic 2026", ["La terminal ya no aísla por defecto (se activa con --aislar).", "Las IA pueden dejar servidores encendidos y apagarlos, con tu permiso.", "Sin límite de 2 minutos."]),
    ("1.0", "30 dic 2026", ["Cuentas de administración protegidas."]),
    ("0.9", "30 dic 2026", ["Secciones nuevas: Biblioteca, Grupos, Novedades y Cuenta.", "Nombre de usuario y foto de perfil.", "Cambio de correo y de clave."]),
    ("0.8", "30 dic 2026", ["Conectores rediseñado, con atajos para conectar cada IA y la terminal."]),
    ("0.7", "30 dic 2026", ["Las IA pueden pedir comandos en tu terminal; tú apruebas cada uno."]),
    ("0.6", "29 dic 2026", ["El equipo de IA trabaja por proyecto.", "Studio nuevo con explorador, pestañas y chat."]),
    ("0.5", "29 dic 2026", ["Guía para las IA.", "Borrar, renombrar y publicar APK desde los conectores y la terminal."]),
    ("0.4", "28 dic 2026", ["Equipo de IA con memoria, tareas, historial y chat en tiempo real.", "IA por API."]),
    ("0.3", "28 dic 2026", ["Chat y conector MCP propio con inicio de sesión."]),
    ("0.2", "27 dic 2026", ["Visor completo, apartados en la Store y proyectos Team."]),
    ("0.1", "27 dic 2026", ["Studio, Store y publicación de páginas."]),
]
struct Novedades: View {
    @Environment(\.colores) private var c
    var body: some View {
        Pagina(nil, "Novedades", "Lo que ha ido cambiando en IceGloo.") {
            ForEach(Array(novedades.enumerated()), id: \.offset) { i, n in
                Tarjeta(luz: i == 0, espacio: 8) { HStack { T("Versión \(n.version)", .seccion); Spacer(); if i == 0 { Chapa("Última") } else { T(n.fecha, .etiqueta, c.suave) } }; ForEach(n.cambios, id: \.self) { x in HStack(alignment: .top, spacing: 9) { Icono(.bien, 15, c.acento).padding(.top, 3); T(x) } } }
            }
        }
    }
}
