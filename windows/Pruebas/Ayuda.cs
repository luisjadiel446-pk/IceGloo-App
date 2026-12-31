using Microsoft.Extensions.Time.Testing;

namespace IceGloo;

/// <summary>Un solo hilo y un reloj que se mueve a mano: las esperas de la app se prueban al instante y siempre igual.</summary>
public abstract class ConReloj : SynchronizationContext, IDisposable
{
    readonly Queue<(SendOrPostCallback, object?)> cola = new(); readonly SynchronizationContext? antes = Current;
    protected FakeTimeProvider Reloj { get; } = new(DateTimeOffset.UtcNow);
    protected ConReloj() => SetSynchronizationContext(this);
    public override void Post(SendOrPostCallback d, object? state) { lock (cola) cola.Enqueue((d, state)); }
    public override SynchronizationContext CreateCopy() => this;
    protected void Seguir() { while (true) { (SendOrPostCallback D, object? E) t; lock (cola) if (!cola.TryDequeue(out t)) return; t.D(t.E); } }
    protected void Pasa(int ms) { Seguir(); Reloj.Advance(TimeSpan.FromMilliseconds(ms)); Seguir(); }
    protected T Espera<T>(Task<T> tarea) { Espera((Task)tarea); return tarea.Result; }
    protected void Espera(Task tarea) { for (var i = 0; i < 2000 && !tarea.IsCompleted; i++) { Seguir(); if (!tarea.IsCompleted) Thread.Sleep(1); } Assert.True(tarea.IsCompleted, "No ha terminado"); tarea.GetAwaiter().GetResult(); Seguir(); }
    void IDisposable.Dispose() { SetSynchronizationContext(antes); GC.SuppressFinalize(this); }
}
