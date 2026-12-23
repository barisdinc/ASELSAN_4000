using System.Diagnostics;
using System.IO.Ports;

namespace Studio4000.Core.Protocol;

// 9600 8n1. rs232 çevirici ister, ttl olmaz
public sealed class SerialRadioPort : IRadioPort
{
    readonly SerialPort _sp;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly SemaphoreSlim _data = new(0, int.MaxValue);
    readonly object _writeLock = new();
    readonly CancellationTokenSource _cts = new();
    readonly Task _reader;
    volatile string? _fault;

    public bool IsSimulator => false;
    public string DisplayName { get; }
    public Action<byte>? OnByte { get; set; }
    public double Now => _clock.Elapsed.TotalMilliseconds;
    public string PortName => _sp.PortName;

    public static string[] AvailablePorts() => SerialPort.GetPortNames().Distinct().OrderBy(p => p.Length).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();

    SerialRadioPort(SerialPort sp)
    {
        _sp = sp;
        DisplayName = $"{sp.PortName} · {sp.BaudRate} 8N1";
        _reader = Task.Run(ReadLoop);
    }

    // bazı kablolar dtr/rts'den besleniyor, açık kalsın
    public static SerialRadioPort Open(string portName, int baudRate = 9600, bool dtrRts = true)
    {
        var sp = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            DtrEnable = dtrRts,
            RtsEnable = dtrRts,
            ReadTimeout = SerialPort.InfiniteTimeout,
            WriteTimeout = 3000,
            ReadBufferSize = 16384,
        };
        try { sp.Open(); }
        catch (UnauthorizedAccessException) { sp.Dispose(); throw new RadioException($"{portName} kullanımda: başka bir program (ör. terminal, T4000) portu açık tutuyor olabilir."); }
        catch (IOException e) { sp.Dispose(); throw new RadioException($"{portName} açılamadı: {e.Message}"); }
        sp.DiscardInBuffer();
        return new SerialRadioPort(sp);
    }

    async Task ReadLoop()
    {
        var buf = new byte[4096];
        try
        {
            var s = _sp.BaseStream;
            while (!_cts.IsCancellationRequested)
            {
                int n = await s.ReadAsync(buf, _cts.Token).ConfigureAwait(false);
                if (n <= 0) continue;
                var cb = OnByte;
                for (int i = 0; i < n; i++) cb?.Invoke(buf[i]);
                _data.Release();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { _fault = "Seri port bağlantısı koptu: " + e.Message; _data.Release(); }
    }

    public Task WriteAsync(byte[] bytes)
    {
        if (_fault != null) throw new RadioException(_fault);
        try { lock (_writeLock) _sp.BaseStream.Write(bytes, 0, bytes.Length); }
        catch (Exception e) when (e is IOException or InvalidOperationException or TimeoutException)
        {
            _fault = "Seri porta yazılamadı: " + e.Message;
            throw new RadioException(_fault);
        }
        return Task.CompletedTask;
    }

    public Task SleepAsync(int ms) => Task.Delay(ms);

    public async Task WaitDataAsync(int ms)
    {
        if (_fault != null) throw new RadioException(_fault);
        await _data.WaitAsync(ms).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        OnByte = null;
        _cts.Cancel();
        try { _sp.Close(); } catch { }
        try { await _reader.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); } catch { }
        _sp.Dispose();
        _cts.Dispose();
    }
}
