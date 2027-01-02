using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Los créditos del mes y el menú de la cuenta.</summary>
public static partial class Pantallas
{
    static string NombrePlan(Creditos? c) => c?.Pro == true ? "Pro" : "Gratis";
    static Border ChapaPlan(Creditos c) => Chapa(c.Pro ? "Usuario Pro" : "Usuario Gratis", c.Pro ? C.Acento : C.Suave);
    /// <summary>Morado como en el diseño; ámbar cuando queda poco y rojo cuando no queda nada.</summary>
    static FrameworkElement BarraCreditos(Creditos c) { var parte = c.Limit <= 0 ? 0 : c.Left / c.Limit; return Barra(parte, parte <= 0 ? C.Peligro : parte < .1 ? C.Ambar : C.Morado); }

    /// <summary>La tarjeta que va al pie de la barra lateral.</summary>
    public static FrameworkElement? CreditosLateral(Modelo m)
    {
        if (m.Resumen?.Creditos is not { } c) return null;
        var dentro = Columna(7, Fila(8, Icono(Iconos.Info, 16, C.Suave), Texto("IceGloo App", Letra.Fuerte, lineas: 1).Estira()), Fila(8, Texto("Plan: " + NombrePlan(c), Letra.Etiqueta, C.Suave, 1), ChapaPlan(c)).AlInicio(),
            Fila(6, Texto("Créditos", Letra.Etiqueta, C.Suave, 1).Estira(), Texto($"{Logica.Creditos(c.Left)} / {Logica.Numero(c.Limit)}", Letra.Etiqueta, lineas: 1)), BarraCreditos(c), Texto("Se renuevan el " + Logica.Renueva(c), Letra.Etiqueta, C.Suave, 1));
        return Tarjeta(dentro, relleno: 12, alPulsar: () => Marco.Ir(Ruta.Planes), nombre: $"Te quedan {Logica.Creditos(c.Left)} créditos de {Logica.Numero(c.Limit)}. Se renuevan el {Logica.Renueva(c)}").Margen(10, 6, 10, 12);
    }

    /// <summary>Cuánto queda y para qué alcanza.</summary>
    static FrameworkElement? MisCreditos(Creditos? c)
    {
        if (c == null) return null;
        var resumen = Columna(10, Fila(10, Rotulo("Tus créditos", Iconos.Planes).Estira(), ChapaPlan(c)), Fila(8, Texto(Logica.Creditos(c.Left), Letra.Cifra), Texto("de " + Logica.Numero(c.Limit), color: C.Suave).Margen(arr: 8)).AlInicio(), BarraCreditos(c),
            Texto((c.Left <= 0 ? "No te quedan. Vuelven a estar completos el " : "Vuelven a estar completos el ") + Logica.Renueva(c) + ". Lo que no uses no se acumula.", Letra.Menor, C.Suave));
        var filas = Logica.Servicios(c).Select(s => Caja(Fila(12, Icono(s.Clave switch { "apk" => Iconos.Movil, "windows" => Iconos.Portatil, "ia" => Iconos.Robot, _ => Iconos.Store }, 20, C.Acento),
            Columna(0, Texto(s.Nombre, Letra.Fuerte), Texto(s.Precio, Letra.Menor, C.Suave), s.Usos == 0 ? null : Texto($"{Logica.Numero(s.Usos)} este mes", Letra.Etiqueta, C.Suave)).Estira(),
            Columna(0, Texto(Logica.Numero(s.Quedan), Letra.Seccion, s.Quedan == 0 ? C.Peligro : C.Texto, 1).AlFinal(), Texto(s.Que, Letra.Etiqueta, C.Suave, 1).AlFinal())), C.Campo, 14, C.Linea));
        return Tarjeta(Columna(18, resumen, Columna(8, Texto("Te alcanza para", Letra.Fuerte), EnBaldosas(360, filas, 2)),
            Texto("Cada número es si lo gastas todo en eso. Si un APK o un programa falla, se devuelven. Studio, proyectos, grupos, extensiones y las IA por API no gastan créditos.", Letra.Menor, C.Suave)), true, 20);
    }

    /// <summary>El menú que sale al pulsar la foto.</summary>
    public static void MenuCuenta(Modelo m)
    {
        _ = m.Refrescar();
        Capas.Menu("Tu cuenta", cerrar =>
        {
            FrameworkElement Dato(string que, string valor) => Fila(12, Texto(que, Letra.Menor, C.Suave, 1).Estira(), Texto(valor, Letra.Menor, lineas: 1));
            FrameworkElement Ir(string texto, string icono, Action abrir, bool peligro = false) => Pulsable(Fila(11, Icono(icono, 17, peligro ? C.Peligro : C.Suave), Texto(texto, Letra.Cuerpo, peligro ? C.Peligro : C.Texto, 1).Estira()).Margen(10, 7, 10, 7), texto, () => { cerrar(); abrir(); }).Con(b => b.HorizontalAlignment = HorizontalAlignment.Stretch);
            return Columna(0, new Zona(m, () =>
                {
                    if (m.Cuenta is not { } k) return Texto("Cargando tu cuenta…", color: C.Suave).Margen(16, 16, 16, 16);
                    var r = m.Resumen; var c = r?.Creditos;
                    return Columna(0, Fila(12, Avatar(k.Nombre, k.Foto, 44).Arriba(), Columna(1, Texto(k.Nombre, Letra.Fuerte, lineas: 1), Texto(k.Correo, Letra.Menor, C.Suave, 1)).Estira(), Columna(5, c == null ? null : ChapaPlan(c).AlFinal(), Chapa(k.Admin ? "Administrador" : k.Dev ? "Dev" : "Miembro", C.Suave).AlFinal()).Arriba()).Margen(16, 16, 16, 14), Raya(),
                        Columna(8, c == null ? null : Dato("Plan", NombrePlan(c)), c == null ? null : Dato("Créditos", $"{Logica.Creditos(c.Left)} de {Logica.Numero(c.Limit)}"), c == null ? null : BarraCreditos(c), c == null ? null : Dato("Se renuevan", Logica.Renueva(c)), r == null ? null : Dato("Proyectos", Logica.Numero(r.Proyectos.Length)), r == null ? null : Dato("IA conectadas", Logica.Numero(r.Ias.Length))).Margen(16, 14, 16, 14));
                }), Raya(),
                Columna(2, Ir("Ver perfil", Iconos.Persona, () => VerPerfil(m)), Ir("Configuración de cuenta", Iconos.Ajustes, () => Marco.Ir(Ruta.Ajustes)), Ir("Créditos y planes", Iconos.Planes, () => Marco.Ir(Ruta.Planes))).Margen(6, 8, 6, 8), Raya(),
                Ir("Cerrar sesión", Iconos.Salir, () => _ = Salir(m), true).Margen(6, 8, 6, 8));
        }, 340, 54);
    }
    /// <summary>Cómo ven tu perfil los demás.</summary>
    static void VerPerfil(Modelo m)
    {
        if (m.Cuenta is not { } k) return;
        Capas.Hoja("Tu perfil", Iconos.Persona, cerrar => Columna(16, Fila(16, Avatar(k.Nombre, k.Foto, 72), Columna(2, Texto(k.Nombre, Letra.Seccion), Texto("@" + k.Perfil.Username, color: C.Suave)).Estira()), Texto(string.IsNullOrWhiteSpace(k.Perfil.Bio) ? "Aún no has escrito nada sobre ti." : k.Perfil.Bio, color: string.IsNullOrWhiteSpace(k.Perfil.Bio) ? C.Suave : null),
            Texto("Así te ve la gente de tus grupos. Tu correo no lo ve nadie.", Letra.Menor, C.Suave), Capas.Botones(Boton("Editar perfil", () => { cerrar(); Marco.Ir(Ruta.Ajustes); }, Tono.Borde, Iconos.Editar))), 440, true);
    }
}
