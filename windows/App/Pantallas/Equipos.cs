using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static IceGloo.Piezas;
using static IceGloo.Tema;

namespace IceGloo;

/// <summary>Grupos, Chat IA y Colaborar.</summary>
public static partial class Pantallas
{
    static readonly (string Clave, string Nombre)[] Roles = [("admin", "Administrador"), ("member", "Editor"), ("viewer", "Lector")];
    static string NombreRol(string? rol) => rol == "owner" ? "Creador" : Roles.FirstOrDefault(r => r.Clave == rol).Nombre ?? rol ?? "";
    /// <summary>Avatares montados unos sobre otros.</summary>
    static FrameworkElement Caras(Grupos g, IReadOnlyCollection<string> ids)
    {
        var f = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var id in ids.Take(4)) f.Children.Add(new Border { Child = Avatar(g.Nombre(id), g.Foto(id), 30), Background = B(C.Panel), CornerRadius = new(16.5), Padding = new(1.5), Margin = new(f.Children.Count == 0 ? 0 : -9, 0, 0, 0) });
        if (ids.Count > 4) f.Children.Add(Texto("+" + (ids.Count - 4), Letra.Etiqueta, C.Suave).Margen(6)); return f;
    }
    /// <summary>Mensajes pegados abajo mientras no se suba a leer.</summary>
    static ScrollViewer Conversacion(Observable de, Func<IReadOnlyList<UIElement>?> mensajes, string vacio, Func<string> detalle)
    {
        var abajo = true; ScrollViewer rollo = null!;
        var zona = new Zona(de, () => mensajes() is not { } l ? Texto("Cargando…", color: C.Suave) : l.Count == 0 ? Vacio(Iconos.Chat, vacio, detalle()) : Columna(14, l)) { MaxWidth = 900, Margin = new(32, 16, 32, 8), VerticalAlignment = VerticalAlignment.Bottom };
        rollo = Desplazable(new Grid { Children = { zona } }); rollo.ViewChanged += (_, e) => { if (!e.IsIntermediate) abajo = rollo.VerticalOffset >= rollo.ScrollableHeight - 60; };
        void Bajar() { if (abajo) rollo.DispatcherQueue.TryEnqueue(() => rollo.ChangeView(null, rollo.ScrollableHeight, null, true)); }
        zona.SizeChanged += (_, _) => Bajar(); rollo.SizeChanged += (_, _) => Bajar(); return rollo;
    }
    static Grid EnFilas(params (UIElement E, bool Llena)[] filas) { var g = new Grid(); foreach (var (e, llena) in filas) { g.RowDefinitions.Add(new() { Height = llena ? new(1, GridUnitType.Star) : GridLength.Auto }); Grid.SetRow((FrameworkElement)e, g.RowDefinitions.Count - 1); g.Children.Add(e); } return g; }

    public static FrameworkElement Grupos(Grupos g, int parte = 0)
    {
        // Entrar o salir de un grupo cambia la pantalla entera; lo demás lo dibuja cada parte.
        var hueco = new Grid(); string? puesto = "";
        void Poner() { if (puesto == g.Abierto?.Id) return; puesto = g.Abierto?.Id; hueco.Children.Clear(); hueco.Children.Add(g.Abierto is { } x ? GrupoAbierto(g, x, parte) : ListaGrupos(g)); }
        void AlCambiar() => hueco.DispatcherQueue.TryEnqueue(Poner); hueco.Loaded += (_, _) => { g.Cambio += AlCambiar; Poner(); }; hueco.Unloaded += (_, _) => g.Cambio -= AlCambiar; Poner(); return hueco;
    }
    static FrameworkElement ListaGrupos(Grupos g)
    {
        void Crear()
        {
            g.Aviso = null; var toca = new Marcha(); Campo nombre = new("Nombre del grupo", maximo: 60, alCambiar: toca.Tocar), detalle = new("Descripción (opcional)", maximo: 500);
            Capas.Hoja("Crear grupo", Iconos.Grupos, cerrar => Columna(14, nombre, detalle, new Zona(g, () => AvisoLinea(g.Aviso is { Error: true } a ? a : null)), new Zona([g, toca], () => Boton("Crear", () => _ = g.Crear(nombre.Valor, detalle.Valor, cerrar), activo: nombre.Valor.Trim() != "", ocupado: g.Ocupado, ancho: true))));
        }
        return Pagina(g, "Grupos", "Espacios compartidos con chat y proyectos.", () => [g.Todos.Length == 0 ? Vacio(Iconos.Grupos, "Todavía no estás en ningún grupo", "Crea uno o pide que te inviten con tu nombre de usuario.") : EnBaldosas(360, g.Todos.OrderByDescending(g.Invitado).Select(x => g.Invitado(x)
            ? Tarjeta(Columna(4, Chapa("Te han invitado"), Texto(x.Name, Letra.Seccion).Margen(arr: 4), x.Description == "" ? null : Texto(x.Description, Letra.Menor, C.Suave), Fila(10, Boton("Aceptar", () => _ = g.Responder(x, true), ocupado: g.Ocupado), Boton("Rechazar", () => _ = g.Responder(x, false), Tono.Peligro, activo: !g.Ocupado)).AlInicio().Margen(arr: 10)), true, 18)
            : Tarjeta(Fila(12, Columna(2, Texto(x.Name, Letra.Fuerte, lineas: 1), Texto(x.Description == "" ? NombreRol(g.MiRol(x)) : x.Description, Letra.Menor, C.Suave, 1)).Estira(), Caras(g, [.. g.De(x).Where(m => m.Status == "active").Select(m => m.UserId)])), relleno: 18, alPulsar: () => g.Entrar(x), nombre: x.Name)), 2)], Boton("Crear grupo", Crear, icono: Iconos.Nuevo).AlInicio());
    }
    static FrameworkElement GrupoAbierto(Grupos g, Grupo x, int parte)
    {
        var cual = new Dato<int>(parte); string? Rol() => g.MiRol(x); Miembro[] Gente() => g.De(x);
        var cabeza = new Border { Padding = new(24, 14, 32, 0), Child = new Zona(g, () => Fila(10, BotonIcono(Iconos.Atras, "Ver todos los grupos", g.Salir), Columna(0, Texto(x.Name, Letra.Seccion, lineas: 1), Texto(NombreRol(Rol()), Letra.Etiqueta, C.Suave)).Estira(), Caras(g, [.. Gente().Where(m => m.Status == "active").Select(m => m.UserId)]))) };
        var parteAlta = Columna(10, new Zona(cual, () => Selector(["Chat", "Proyectos", "Miembros"], cual.V, i => { g.Aviso = null; cual.V = i; })) { Width = 460, HorizontalAlignment = HorizontalAlignment.Left }, new Zona(g, () => AvisoLinea(g.Aviso))).Margen(32, 10, 32, 4);
        var chat = EnFilas((Conversacion(g, () => g.Mensajes?.Select(m => (UIElement)Burbuja(g.Nombre(m.UserId), Logica.Hora(m.CreatedAt), m.Content, m.UserId == g.Yo, g.Foto(m.UserId))).ToList(), "Aún no hay mensajes", () => "Escribe el primero."), true), (Escribir("Mensaje al grupo", 2000, g, g.Escribir).Vista.Con(e => { e.MaxWidth = 932; }), false));
        var proyectos = EnPagina(new Zona(g, () =>
        {
            var dentro = g.Proyectos.Where(p => g.Compartidos?.Contains(p.Id) == true).ToList(); var libres = g.Proyectos.Where(p => p.OwnerId == g.Yo && g.Compartidos?.Contains(p.Id) != true).ToList(); if (g.Compartidos == null) return Texto("Cargando…", color: C.Suave);
            return Columna(14, libres.Count == 0 ? null : Elegir("Añadir un proyecto tuyo", [.. libres.Select(p => (p.Id, p.Name))], null, id => Capas.Preguntar("¿Añadir el proyecto?", "Todos podrán verlo. Quien sea editor o administrador también podrá cambiarlo.", "Añadir", () => _ = g.Compartir(id), false)),
                dentro.Count == 0 ? Vacio(Iconos.Carpeta, "Aún no hay proyectos", "Los que añadáis se abren en Studio.") : EnBaldosas(320, dentro.Select(p =>
                {
                    var quita = p.OwnerId == g.Yo || Rol() == "owner"; var t = Tarjeta(Columna(2, Texto(p.Name, Letra.Fuerte, lineas: 1), Texto(Logica.Hace(p.UpdatedAt) + (Rol() == "viewer" && p.OwnerId != g.Yo ? " · solo lectura" : ""), Letra.Menor, C.Suave)).Margen(der: quita ? 44 : 0), alPulsar: () => Marco.AbrirProyecto(p.Id));
                    return new Grid { Children = { t, quita ? BotonIcono(Iconos.Cerrar, $"Quitar {p.Name} del grupo", () => Capas.Preguntar($"¿Quitar «{p.Name}» del grupo?", "El proyecto no se borra: solo deja de compartirse.", "Quitar", () => _ = g.DejarDeCompartir(p.Id)), tamano: 34, color: C.Suave).AlFinal().Margen(der: 12) : new Border() } };
                }), 2));
        }));
        var usuario = (Campo)null!; var toca = new Marcha(); var rol = "member"; usuario = new Campo("Invitar por nombre de usuario", pista: "ana_01", maximo: 20, alCambiar: toca.Tocar); var elegido = new Dato<int>(0);
        var invitar = Tarjeta(Columna(12, usuario, Fila(12, new Zona(elegido, () => Selector(["Editor", "Solo lectura"], elegido.V, i => { elegido.V = i; rol = i == 0 ? "member" : "viewer"; })).Estira(), new Zona([g, toca], () => Boton("Invitar", () => _ = g.Invitar(usuario.Valor, rol, () => usuario.Valor = ""), icono: Iconos.Nuevo, activo: usuario.Valor.Trim() != "", ocupado: g.Ocupado)))));
        var miembros = EnPagina(Columna(18, new Zona(g, () => { invitar.Visibility = Rol() is "owner" or "admin" ? Visibility.Visible : Visibility.Collapsed; return null; }), invitar, new Zona(g, () => Columna(14, [.. Gente().Select(m =>
        {
            var nombre = g.Nombre(m.UserId); var opciones = new List<Opcion>(); if (m.Role != "owner" && m.UserId != g.Yo)
            {
                if (Rol() == "owner") opciones.AddRange(Roles.Where(r => r.Clave != m.Role).Select(r => new Opcion("Hacer " + r.Nombre.ToLowerInvariant(), () => _ = g.PonerRol(m, r.Clave))));
                if (Rol() == "owner" || Rol() == "admin" && m.Role != "admin") opciones.Add(new("Quitar del grupo", () => Capas.Preguntar($"¿Quitar a {nombre}?", "Dejará de ver el chat y los proyectos. Los suyos salen del grupo.", "Quitar", () => _ = g.Quitar(m)), true));
            }
            return Fila(12, Avatar(nombre, g.Foto(m.UserId), 40), Columna(0, Texto(nombre + (m.UserId == g.Yo ? " (tú)" : ""), Letra.Fuerte, lineas: 1), Texto("@" + g.Usuario(m.UserId) + (m.Status == "invited" ? " · invitado" : ""), Letra.Menor, C.Suave)).Estira(), Chapa(NombreRol(m.Role), m.Role == "owner" ? C.Acento : C.Suave), MenuPuntos("Opciones de " + nombre, opciones));
        }), Rol() == "owner" ? Boton("Eliminar grupo", () => Capas.Preguntar($"¿Eliminar «{x.Name}»?", "Se borra el chat. Los proyectos siguen siendo de quien los creó.", "Eliminar", () => _ = g.Abandonar()), Tono.Peligro, Iconos.Salir).AlInicio().Margen(arr: 10)
            : Boton("Salir del grupo", () => Capas.Preguntar($"¿Salir de «{x.Name}»?", "Tus proyectos dejarán de compartirse con el grupo.", "Salir", () => _ = g.Abandonar()), Tono.Peligro, Iconos.Salir).AlInicio().Margen(arr: 10)])))); _ = g.Cargar(true);
        return EnFilas((cabeza, false), (parteAlta, false), (new Zona(cual, () => cual.V switch { 0 => chat, 1 => proyectos, _ => miembros }), true)).CadaTanto(4000, () => cual.V == 0 ? g.MirarChat() : Task.CompletedTask);
    }

    static readonly (string, string)[] Estados = [("pendiente", "Pendiente"), ("en_proceso", "En proceso"), ("terminada", "Terminada")];
    public static FrameworkElement ChatIA(EquipoIA e, Termux t, int parte = 0)
    {
        var cual = new Dato<int>(parte); _ = e.Cargar(e.Lista); _ = t.Cargar(t.Lista);
        var arriba = Columna(10,
            new Zona([e, cual], () => Fila(10, Elegir("Proyecto en el que trabajan tus IA", [.. e.Proyectos.Select(p => (p.Id, p.Name))], e.Proyecto, id => { if (id != e.Proyecto) _ = e.Elegir(id); }).Estira(), e.Mensajes.Length > 0 && cual.V == 0 ? MenuPuntos("Opciones del chat", [new("Vaciar chat", () => Capas.Preguntar("¿Vaciar el chat?", "Se borran todos los mensajes de este proyecto, también para tus IA.", "Vaciar", () => _ = e.Vaciar()), true)])?.Con(b => b.VerticalAlignment = VerticalAlignment.Bottom) : null)),
            new Zona(cual, () => Selector(["Chat", "Tareas", "Memoria", "Equipo"], cual.V, i => { e.Aviso = null; cual.V = i; })), new Zona(e, () => AvisoLinea(e.Aviso))).Con(c => { c.MaxWidth = 900; c.Margin = new(32, 18, 32, 4); });
        var chat = EnFilas((Conversacion(e, () => !e.Lista ? null : e.Mensajes.Select(m => (UIElement)Burbuja(m.AuthorName, Logica.Hora(m.CreatedAt), m.Content, m.AuthorClient == null && m.AuthorName == "Tú", color: C.Morado)).ToList(), "Aún no hay mensajes", () => e.Agentes.Length == 0 ? "Conecta una IA en Conectores para que te responda." : "Escribe @ y su nombre para llamar a una IA."), true),
            (new Zona([t, e], () => t.Pendientes.FirstOrDefault(x => x.ProjectId == e.Proyecto) is { } x ? Columna(8, AvisoLinea(t.Aviso), PidePermiso(t, x)).Con(v => { v.MaxWidth = 900; v.Margin = new(32, 4, 32, 8); }) : null), false),
            (Escribir("Mensaje a tu equipo", 4000, e, e.Escribir, () => e.Proyecto != null, campo => new Zona(e, () => MenuPuntos("Mencionar", new[] { "todos" }.Concat(e.Agentes.Select(a => a.Alias)).Select(n => new Opcion("@" + n, () => campo.Meter($"@{n} "))), Iconos.Arroba, 44))).Vista.Con(v => { v.MaxWidth = 932; }), false));
        var tareas = EnPagina(Columna(14, Boton("Nueva tarea", () => Capas.Pedir("Nueva tarea", "Qué hay que hacer", "Añadir", x => { _ = e.NuevaTarea(x); return null; }, lineas: 2, maximo: 200), icono: Iconos.Nuevo).AlInicio(), new Zona(e, () => e.Lista && e.Tareas.Length == 0 ? Vacio(Iconos.Tareas, "No hay tareas", "Tú o la IA coordinadora podéis repartir el trabajo aquí.") : Columna(12, e.Tareas.Select(x => Tarjeta(Columna(10,
            Fila(8, Texto(x.Title, Letra.Fuerte, x.Status == "terminada" ? C.Suave : C.Texto).Estira(), BotonIcono(Iconos.Borrar, "Borrar tarea", () => Capas.Preguntar("¿Borrar la tarea?", x.Title, "Borrar", () => _ = e.Borrar(x)), tamano: 34, color: C.Suave)),
            EnBaldosas(200, [Elegir("Estado", Estados, x.Status, v => { if (v != x.Status) _ = e.Cambiar(x with { Status = v }); }), Elegir<string?>("Responsable", [(null, "Sin asignar"), .. e.Agentes.Select(a => ((string?)a.Id, a.Alias))], x.Assignee, v => { if (v != x.Assignee) _ = e.Cambiar(x with { Assignee = v }); })], 2))))))), 900);
        var memoria = EnPagina(Memoria(e), 900);
        var equipo = EnPagina(new Zona(e, () => Columna(12, [e.Lista && e.Agentes.Length == 0 ? Vacio(Iconos.Robot, "Todavía no hay ninguna IA", "Conecta Claude, Gemini, ChatGPT u otra.", Boton("Ir a Conectores", () => Marco.Ir(Ruta.Conectores), icono: Iconos.Conectores)) : null, .. e.Agentes.Select(a => Tarjeta(Columna(10,
            Fila(12, Avatar(a.Alias, null, 38), Columna(0, Texto(a.Alias, Letra.Fuerte), Texto(a.Modelo ?? "Conectada con tu cuenta", Letra.Menor, C.Suave)).Estira(), a.Coordina ? Chapa("Coordinadora") : null, BotonIcono(Iconos.Editar, "Cambiar nombre de " + a.Alias, () => Capas.Pedir("Nombre de la IA", "Nombre", "Guardar", n => { if (n.Length > 40) return "Usa 40 letras como máximo."; _ = e.GuardarAgente(a with { Alias = n }); return null; }, a.Alias), tamano: 34, color: C.Suave)),
            Texto(a.Rol == "" ? "Sin rol todavía. Lo reparte la coordinadora." : a.Rol, Letra.Menor, C.Suave), a.Fallo == null ? null : AvisoLinea(new(a.Fallo, true)),
            e.Proyecto == null || a.Coordina && a.Proveedor != null ? null : Fila(10, a.Coordina ? null : Boton("Hacer coordinadora", () => _ = e.GuardarAgente(a with { Coordina = true }), Tono.Borde, activo: !e.Ocupado), a.Proveedor != null ? null : Boton("Copiar instrucción", () => { Equipo.Copiar($"Usa IceGloo. Eres «{a.Alias}» en mi equipo. Revisa team_status y el chat, haz tu parte y marca tus tareas. Después llama a wait_for_messages en bucle y responde a lo nuevo hasta que te diga \"para\"."); e.Aviso = new($"Copiada. Pégala en {a.Alias}."); }, Tono.Borde, Iconos.Copiar)).AlInicio())))])), 900);
        var elige = EnPagina(Vacio(Iconos.Robot, "Elige un proyecto", "Tus IA solo ven el proyecto que elijas arriba."), 900);
        var falta = new Dato<bool>(e.Lista && e.Proyecto == null); void Mirar() => falta.V = e.Lista && e.Proyecto == null;
        var g = EnFilas((arriba, false), (new Zona([cual, falta], () => falta.V && cual.V != 3 ? elige : cual.V switch { 0 => chat, 1 => tareas, 2 => memoria, _ => equipo }), true)).CadaTanto(4000, () => e.Ocupado || Capas.Hay ? Task.CompletedTask : Task.WhenAll(e.Cargar(e.Lista), t.Ocupado ? Task.CompletedTask : t.Cargar(t.Lista)));
        g.Loaded += (_, _) => { e.Cambio += Mirar; Mirar(); }; g.Unloaded += (_, _) => e.Cambio -= Mirar; return g;
    }
    /// <summary>Mientras se edita, lo que llegue del servidor no pisa lo escrito.</summary>
    static FrameworkElement Memoria(EquipoIA e)
    {
        var toca = new Marcha(); var puesta = e.Memoria; var de = e.Proyecto; Campo resumen = null!, hecho = null!, falta = null!; Memoria Escrita() => new(resumen.Valor, hecho.Valor, falta.Valor); static string L(string t) => t.Replace("\r\n", "\n");
        bool Tocada() => Escrita() != new Memoria(L(puesta.Summary), L(puesta.Done), L(puesta.Pending));
        resumen = new Campo("Resumen", puesta.Summary, lineas: 4, maximo: 4000, alCambiar: toca.Tocar); hecho = new Campo("Terminado", puesta.Done, lineas: 4, maximo: 4000, alCambiar: toca.Tocar); falta = new Campo("Pendiente", puesta.Pending, lineas: 4, maximo: 4000, alCambiar: toca.Tocar);
        void Traer() { if (e.Memoria == puesta && e.Proyecto == de || e.Proyecto == de && Tocada()) return; puesta = e.Memoria; de = e.Proyecto; resumen.Valor = puesta.Summary; hecho.Valor = puesta.Done; falta.Valor = puesta.Pending; toca.Tocar(); }
        var c = Columna(14, Texto("Lo que tus IA leen al empezar para no perder el hilo.", Letra.Menor, C.Suave), resumen, hecho, falta, new Zona([toca, e], () => Boton("Guardar memoria", () => { var m = Escrita(); _ = e.GuardarMemoria(m, () => { puesta = m; toca.Tocar(); }); }, activo: Tocada(), ocupado: e.Ocupado).AlInicio()));
        void AlCambiar() => c.DispatcherQueue.TryEnqueue(Traer); c.Loaded += (_, _) => { e.Cambio += AlCambiar; Traer(); }; c.Unloaded += (_, _) => e.Cambio -= AlCambiar; return c;
    }

    /// <summary>Proyectos Team: varias personas editan los mismos archivos.</summary>
    public static FrameworkElement Colaborar(Colaborar k) => Pagina(k, "Colaborar", "Proyectos Team: todos editan los mismos archivos.", () => [k.Equipos.Length == 0 ? Vacio(Iconos.Colaborar, "Aún no tienes proyectos Team", "Crea uno desde la lista de proyectos de Studio e invita por correo.", Boton("Ir a Studio", () => Marco.Ir(Ruta.Studio), icono: Iconos.Studio)) : EnBaldosas(380, k.Equipos.Select(p =>
    {
        var mio = p.OwnerId == k.Yo; var gente = k.Invitados[p.Id].ToList();
        return Tarjeta(Columna(10, [Fila(10, Texto(p.Name, Letra.Seccion, lineas: 1).Estira(), Chapa(mio ? "Mío" : "Invitado")), gente.Count == 0 ? Texto("Sin invitados todavía.", Letra.Menor, C.Suave) : null,
            .. gente.Select(correo => Fila(10, Avatar(correo, null, 30), Texto(correo, Letra.Menor, lineas: 1).Estira(), mio ? BotonIcono(Iconos.Cerrar, "Quitar a " + correo, () => Capas.Preguntar($"¿Quitar a {correo}?", $"Dejará de ver y editar «{p.Name}».", "Quitar", () => _ = k.Quitar(p, correo)), tamano: 32, color: C.Suave) : null)),
            Fila(10, Boton("Abrir", () => Marco.AbrirProyecto(p.Id)), mio ? Boton("Invitar", () => Capas.Pedir($"Invitar a «{p.Name}»", "Correo", "Invitar", c => { if (!Logica.CorreoValido(c)) return "Escribe un correo válido."; _ = k.Invitar(p, c); return null; }, detalle: "Podrá ver y editar todos los archivos.", pista: "persona@correo.com"), Tono.Borde, Iconos.Correo)
                : Boton("Salir", () => Capas.Preguntar($"¿Salir de «{p.Name}»?", "Para volver tendrán que invitarte otra vez.", "Salir", () => _ = k.Salir(p)), Tono.Peligro)).AlInicio().Margen(arr: 4)]), relleno: 18);
    }), 2)]);
}
