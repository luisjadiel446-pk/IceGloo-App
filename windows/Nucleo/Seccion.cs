using System.Collections;
using System.Text.RegularExpressions;

namespace IceGloo;

/// <summary>Algo que la ventana dibuja y que avisa cuando cambia.</summary>
public abstract class Observable
{
    public event Action? Cambio;
    /// <summary>Cuántas veces ha cambiado. Sirve para saber si lo dibujado sigue al día.</summary>
    public int Veces { get; private set; }
    protected void Avisar() { Veces++; Cambio?.Invoke(); }
    /// <summary>Guarda el valor y avisa solo si es distinto: así una actualización sin novedades no redibuja nada.</summary>
    protected bool Pon<T>(ref T campo, T valor)
    {
        if (Iguales(campo, valor)) return false;
        campo = valor; Avisar(); return true;
    }
    static bool Iguales(object? a, object? b)
    {
        if (Equals(a, b)) return true;
        if (a is IDictionary x && b is IDictionary y) return x.Count == y.Count && x.Keys.Cast<object>().All(k => y.Contains(k) && Iguales(x[k], y[k]));
        if (a is IList p && b is IList q) { if (p.Count != q.Count) return false; for (var i = 0; i < p.Count; i++) if (!Iguales(p[i], q[i])) return false; return true; }
        return a != null && b != null && a.GetType() == b.GetType() && a.GetType().GetMethod("<Clone>$") != null && a.GetType().GetProperties().Where(d => d.GetIndexParameters().Length == 0).All(d => Iguales(d.GetValue(a), d.GetValue(b)));
    }
}

/// <summary>Lo común a todas las secciones: cargar, hacer algo y avisar.</summary>
public abstract class Seccion(IFuente f, CancellationToken vida) : Observable
{
    protected IFuente F => f;
    protected CancellationToken Vida => vida;
    public string Yo => f.Yo;

    Aviso? aviso; bool cargando, ocupado, lista; int turno; Task? carga;
    public Aviso? Aviso { get => aviso; set => Pon(ref aviso, value); }
    public bool Cargando { get => cargando; private set => Pon(ref cargando, value); }
    public bool Ocupado { get => ocupado; private set => Pon(ref ocupado, value); }
    /// <summary>true cuando ya se ha cargado alguna vez.</summary>
    public bool Lista { get => lista; private set => Pon(ref lista, value); }

    public static string Explicar(Exception e)
    {
        if (e is Explicado) return e.Message;
        var texto = e.Message;
        if (Regex.Match(texto, "ICE: ([^\r\n]+)") is { Success: true } ice) return ice.Groups[1].Value.Trim();
        if (Regex.Match(texto, @"Máximo [\w ]+") is { Success: true } m) return m.Value.Trim() + ".";
        if (texto.Contains("23505") || texto.Contains("duplicate")) return "Eso ya existe.";
        if (texto.Contains("42501") || texto.Contains("row-level security")) return "No tienes permiso para hacer eso.";
        if (texto.Contains("23514") || texto.Contains("check constraint")) return "Algo es demasiado largo o no es válido.";
        return Logica.MensajeError(texto, (e as ErrorServidor)?.Codigo);
    }

    /// <summary>Lee del servidor y devuelve cómo aplicarlo. Si entretanto se pidió otra carga, no se aplica.</summary>
    protected abstract Task<Action> Leer();
    protected async Task Releer() { var aplicar = await Leer(); if (!vida.IsCancellationRequested) aplicar(); }

    /// <summary>Con «callada», un fallo no tapa lo que ya se ve: sirve para las actualizaciones periódicas.</summary>
    public Task Cargar(bool callada = false)
    {
        if (callada && carga is { IsCompleted: false }) return carga;
        return carga = Hacerlo(++turno);
        async Task Hacerlo(int mio)
        {
            if (!callada) { Cargando = true; Aviso = null; }
            try
            {
                var aplicar = await Leer();
                if (mio != turno || vida.IsCancellationRequested) return;
                aplicar(); Lista = true;
                if (Aviso?.Error == true && callada && !Ocupado) Aviso = null;
            }
            catch (Exception e) { if (mio == turno && !vida.IsCancellationRequested && (!callada || !Lista)) Aviso = new(Explicar(e), true); }
            finally { if (mio == turno && !callada) Cargando = false; }
        }
    }

    /// <summary>Hace algo una sola vez aunque se pulse dos. «hecho» es el aviso si sale bien.</summary>
    public async Task Hacer(Func<Task> accion, string? hecho = null, Action? luego = null)
    {
        if (Ocupado) return;
        Ocupado = true; Aviso = null;
        try
        {
            await accion();
            if (vida.IsCancellationRequested) return;
            Aviso = hecho == null ? null : new(hecho); luego?.Invoke();
        }
        catch (Exception e) { if (!vida.IsCancellationRequested) Aviso = new(Explicar(e), true); }
        finally { Ocupado = false; }
    }
    public void Fallo(string texto) => Aviso = new(texto, true);
}

/// <summary>Una por sesión: al salir se tiran todas y no queda nada de la cuenta anterior.</summary>
public class Secciones(IFuente f, CancellationToken vida, IRecuerdo recuerdo, TimeProvider? reloj = null)
{
    public Taller Taller { get; } = new(f, vida, recuerdo, reloj);
    public Tienda Tienda { get; } = new(f, vida);
    public Biblioteca Biblioteca { get; } = new(f, vida);
    public Grupos Grupos { get; } = new(f, vida);
    public EquipoIA Equipo { get; } = new(f, vida);
    public Colaborar Colaborar { get; } = new(f, vida);
    public Conectores Conectores { get; } = new(f, vida);
    public Termux Termux { get; } = new(f, vida);
    public Admin Admin { get; } = new(f, vida);
    public Extensiones Extensiones { get; } = new(f, vida, recuerdo);
}
