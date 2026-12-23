using System.Text;

namespace Studio4000.Core.Protocol;

// zaman burada simülatörün zamanı. beklemek demek, simülatörü yürütmek demek
public abstract class SimulatorPortBase : IRadioPort
{
    readonly StringBuilder _pending = new();
    double _now;

    public bool IsSimulator => true;
    public abstract string DisplayName { get; }
    public Action<byte>? OnByte { get; set; }
    public double Now => _now;

    protected abstract Task<(string OutHex, double TimeMs)> IoAsync(string writeHex, int ms, bool stop);

    public Task WriteAsync(byte[] bytes)
    {
        lock (_pending) foreach (var b in bytes) _pending.Append(b.ToString("x2"));
        return Task.CompletedTask;
    }

    public Task SleepAsync(int ms) => Run(ms, false);
    public Task WaitDataAsync(int ms) => Run(ms, true);

    public Task FlushAsync() => Run(0, false);

    async Task Run(int ms, bool stop)
    {
        string w;
        lock (_pending) { w = _pending.ToString(); _pending.Clear(); }
        var (o, t) = await IoAsync(w, ms, stop).ConfigureAwait(false);
        _now = t;
        var cb = OnByte;
        for (int i = 0; i + 1 < o.Length; i += 2) cb?.Invoke(Convert.ToByte(o.Substring(i, 2), 16));
    }

    public virtual ValueTask DisposeAsync() { OnByte = null; GC.SuppressFinalize(this); return ValueTask.CompletedTask; }
}
