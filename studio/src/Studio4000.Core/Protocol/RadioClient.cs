using Studio4000.Core.Firmware;

namespace Studio4000.Core.Protocol;

public sealed class RadioException(string message) : Exception(message);

// seri_istemci.js'in c# hali, adımlar aynı
public sealed class RadioClient
{
    readonly IRadioPort _port;
    readonly int _timeout, _tries;
    readonly Action<string> _log;
    readonly FrameParser _parser;
    readonly Queue<byte[]> _rxq = new();
    readonly object _lock = new();
    int _seq = 1;

    public RadioClient(IRadioPort port, Action<string>? log = null, int timeout = 1500, int tries = 4)
    {
        _port = port; _timeout = timeout; _tries = tries; _log = log ?? (_ => { });
        _parser = new FrameParser(OnFrame);
        port.OnByte = b => { lock (_lock) _parser.Push(b); };
    }

    public IRadioPort Port => _port;

    void OnFrame(byte[] f)
    {
        // gelen her veriye ack şart
        if (f.Length > 1 && f[0] == 4) _ = _port.WriteAsync(Framing.Frame([2, (byte)(f[1] + 1), 1, 0]));
        _rxq.Enqueue(f);
    }

    void ClearQueue() { lock (_lock) _rxq.Clear(); }

    async Task<byte[]?> WaitFrame(Func<byte[], bool> match, int? ms = null)
    {
        double until = _port.Now + (ms ?? _timeout);
        for (;;)
        {
            lock (_lock)
                while (_rxq.Count > 0) { var f = _rxq.Dequeue(); if (match(f)) return f; }
            double left = until - _port.Now;
            if (left < 0) return null;
            await _port.WaitDataAsync((int)Math.Clamp(Math.Ceiling(left), 1, 50)).ConfigureAwait(false);
        }
    }

    Task Send(params byte[] body) => _port.WriteAsync(Framing.Frame(body));

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        for (int i = 0; i < 5; i++)
        {
            ct.ThrowIfCancellationRequested();
            ClearQueue(); await Send(1).ConfigureAwait(false);
            if (await WaitFrame(f => f.Length > 0 && f[0] == 2).ConfigureAwait(false) != null) { _seq = 1; _log("bağlantı kuruldu"); return; }
        }
        throw new RadioException("telsiz cevap vermiyor: kablo, seri port ve 9600 baud ayarını kontrol edin, telsiz açık olmalı");
    }

    async Task<byte[]?> Request(byte[] payload, bool wantReply)
    {
        for (int t = 0; t < _tries; t++)
        {
            ClearQueue();
            await Send([4, (byte)_seq, 1, 0, .. payload]).ConfigureAwait(false);
            var ack = await WaitFrame(f => f.Length > 1 && f[0] == 2).ConfigureAwait(false);
            if (ack == null) { _log($"cevap yok, tekrar ({t + 1})"); continue; }
            if (ack[1] != ((_seq + 1) & 0xFF)) { _log($"sıra no. {_seq} → {ack[1]}"); _seq = ack[1]; continue; }
            _seq = ack[1];
            if (!wantReply) return [];
            var rep = await WaitFrame(f => f.Length > 0 && f[0] == 4).ConfigureAwait(false);
            if (rep != null) return rep.Length >= 4 ? rep[4..] : [];
            _log("veri cevabı yok, tekrar");
        }
        throw new RadioException("telsiz cevap vermiyor (komut " + string.Join(" ", payload.Take(2).Select(x => x.ToString("x2"))) + ")");
    }

    public async Task<bool> PingAsync() { var r = await Request([0x0C], true).ConfigureAwait(false); return r is { Length: > 0 } && r[0] == 0x0C; }

    public async Task<byte[]> ReadEepromBlockAsync(int addr, int n)
    {
        for (int t = 0; ; t++)
        {
            var r = (await Request([3, 1, 1, 0, (byte)(addr >> 8), (byte)addr, (byte)n], true).ConfigureAwait(false))!;
            if (r.Length >= 6 && r[0] == 3 && r[1] == 4 && r[2] == 1 && (r[4] << 8 | r[5]) == addr && r.Length - 6 >= n) return r[6..(6 + n)];
            if (t >= 3) throw new RadioException("beklenmeyen EEPROM cevabı @" + addr.ToString("x"));
            _log("beklenmeyen cevap, tekrar");
        }
    }

    public async Task<byte[]> ReadMemoryBlockAsync(int addr, int n)
    {
        for (int t = 0; ; t++)
        {
            var r = (await Request([3, 1, 2, (byte)(addr >> 16), (byte)(addr >> 8), (byte)addr, (byte)n], true).ConfigureAwait(false))!;
            if (r.Length >= 6 && r[0] == 3 && r[1] == 4 && r[2] == 2 && (r[3] << 16 | r[4] << 8 | r[5]) == addr && r.Length - 6 >= n) return r[6..(6 + n)];
            if (t >= 3) throw new RadioException("beklenmeyen bellek cevabı @" + addr.ToString("x"));
            _log("beklenmeyen cevap, tekrar");
        }
    }

    public async Task<byte[]> ReadEepromAsync(IProgress<double>? progress = null, CancellationToken ct = default, int size = 2048, int chunk = 64)
    {
        var ee = new byte[size];
        for (int a = 0; a < size; a += chunk)
        {
            ct.ThrowIfCancellationRequested();
            (await ReadEepromBlockAsync(a, chunk).ConfigureAwait(false)).CopyTo(ee, a);
            progress?.Report((double)(a + chunk) / size);
        }
        return ee;
    }

    // 0x2000'in altı okunmaz, ram ve sfr var orada
    public async Task<byte[]> ReadFlashAsync(IProgress<double>? progress = null, CancellationToken ct = default, int lo = 0x2000, int hi = 0x20000, int chunk = 128)
    {
        var img = new byte[0x20000];
        Array.Fill(img, (byte)0xFF);
        for (int a = lo; a < hi; a += chunk)
        {
            ct.ThrowIfCancellationRequested();
            (await ReadMemoryBlockAsync(a, chunk).ConfigureAwait(false)).CopyTo(img, a);
            progress?.Report((double)(a + chunk - lo) / (hi - lo));
        }
        return img;
    }

    public async Task<RomHeader> ReadHeaderAsync() => RomHeader.Parse(await ReadMemoryBlockAsync(0x10000, 128).ConfigureAwait(false));

    public async Task<int> WriteEepromAsync(byte[] ee, byte[]? current, IProgress<double>? progress = null, int attempts = 3, bool reset = true)
    {
        var pages = new List<int>();
        for (int a = 0; a < ee.Length; a += 16)
        {
            if (current != null && current.Length == ee.Length && ee.AsSpan(a, 16).SequenceEqual(current.AsSpan(a, 16))) continue;
            pages.Add(a);
        }
        _log($"EEPROM: {pages.Count} sayfa × 16 bayt yazılacak" + (current != null ? " (yalnız farklı olanlar)" : ""));
        int done = 0;
        foreach (var a in pages)
        {
            var d = ee[a..(a + 16)];
            for (int t = 1; ; t++)
            {
                await Request([3, 3, 1, 0, (byte)(a >> 8), (byte)a, .. d], false).ConfigureAwait(false);
                var back = await ReadEepromBlockAsync(a, 16).ConfigureAwait(false);
                if (back.AsSpan().SequenceEqual(d)) break;
                if (t >= attempts) throw new RadioException($"EEPROM doğrulama: 0x{a:x3} sayfası {attempts} denemede yazılamadı");
                _log($"0x{a:x} sayfası tutmadı, yeniden yazılıyor");
            }
            progress?.Report((double)++done / (pages.Count + 1));
        }
        for (int t = 1; ; t++)
        {
            // adreste bayt kaybolursa sayfa başka yere yazılır, tek tek okuyunca görünmez bu
            // o yüzden en sonda hepsine bir daha bakıyoruz
            var now = await ReadEepromAsync().ConfigureAwait(false);
            var bad = new List<int>();
            for (int a = 0; a < ee.Length; a += 16) if (!ee.AsSpan(a, 16).SequenceEqual(now.AsSpan(a, 16))) bad.Add(a);
            if (bad.Count == 0) break;
            if (t >= attempts) throw new RadioException($"EEPROM doğrulama: {bad.Count} sayfa tutmuyor ({attempts} tam okumada)");
            _log($"tam karşılaştırma: {bad.Count} sayfa farklı (0x{string.Join(", 0x", bad.Select(x => x.ToString("x")))}), yeniden yazılıyor");
            foreach (var a in bad) await Request([3, 3, 1, 0, (byte)(a >> 8), (byte)a, .. ee[a..(a + 16)]], false).ConfigureAwait(false);
        }
        _log("EEPROM tamamı doğrulandı");
        progress?.Report(1);
        if (reset)
        {
            await Request([4, 1], false).ConfigureAwait(false);
            _log("reset gönderildi: telsiz yeni EEPROM ile açılıyor");
        }
        return pages.Count;
    }

    // yarıda kalırsa telsizi kapatma. yükleyici ram'de duruyor, tekrar çağırmak yeter
    public async Task WriteFirmwareAsync(IReadOnlyDictionary<int, byte> image, Action<string>? onPhase = null, IProgress<double>? progress = null,
        bool verify = true, int attempts = 3, int eraseTimeout = 30000)
    {
        const int chunk = 128;
        var phase = onPhase ?? (_ => { });
        var blks = FlashImage.Blocks(image, chunk);
        _log($"yükleme: {blks.Count} blok × {chunk} bayt" + (verify ? ", doğrulamalı" : ""));
        // hatta sağlama yok, kayan baytı ancak doğrulama yakalar
        // silmeden düzelmiyor, baştan alıyoruz
        for (int attempt = 1; ; attempt++)
        {
            try { await WriteOnce(blks, verify, phase, progress, attempt, eraseTimeout).ConfigureAwait(false); break; }
            catch (RadioException e) when (e.Message.StartsWith("doğrulama", StringComparison.Ordinal))
            {
                if (attempt >= attempts) throw new RadioException(e.Message + $" ({attempts} denemede de). Telsizi KAPATMAYIN: yükleyici RAM'de çalışıyor; kabloyu kontrol edip yeniden bağlanın ve yüklemeyi tekrar başlatın");
                _log(e.Message + $" → baştan (deneme {attempt + 1}/{attempts})");
            }
        }
        phase("reset");
        await Request([4, 1], false).ConfigureAwait(false);
        _log("reset gönderildi: yeni firmware açılıyor");
    }

    async Task WriteOnce(List<FlashBlock> blks, bool verify, Action<string> phase, IProgress<double>? progress, int attempt, int eraseTimeout)
    {
        const int chunk = 128;
        int total = blks.Count * (verify ? 2 : 1), done = 0;
        phase(attempt > 1 ? $"silme (deneme {attempt})" : "silme");
        await Request([0x0D, 0x03], false).ConfigureAwait(false);
        _log("0D 03 gönderildi: yükleyici RAM'de, flash siliniyor");
        await _port.SleepAsync(300).ConfigureAwait(false);
        double t0 = _port.Now;
        for (;;)
        {
            var d = await ReadMemoryBlockAsync(0x2000, 16).ConfigureAwait(false);
            if (d.All(x => x == 0xFF)) break;
            if (_port.Now - t0 > eraseTimeout) throw new RadioException("flash silinmedi (30 s)");
            await _port.SleepAsync(250).ConfigureAwait(false);
        }
        _log($"flash silindi ({(_port.Now - t0) / 1000 + 0.3:F1} s)");

        phase("yazma");
        foreach (var b in blks)
        {
            await Request([3, 3, 2, (byte)(b.Addr >> 16), (byte)(b.Addr >> 8), (byte)b.Addr, .. b.Data], false).ConfigureAwait(false);
            progress?.Report((double)++done / total);
        }
        _log($"yazıldı: {blks.Count} blok");

        if (verify)
        {
            phase("doğrulama");
            int bad = 0;
            foreach (var b in blks)
            {
                var d = await ReadMemoryBlockAsync(b.Addr, chunk).ConfigureAwait(false);
                for (int i = 0; i < chunk; i++)
                    if (d[i] != b.Data[i]) { if (bad < 5) _log($"fark 0x{b.Addr + i:x}: {d[i]:x} ≠ {b.Data[i]:x}"); bad++; }
                progress?.Report((double)++done / total);
            }
            if (bad > 0) throw new RadioException($"doğrulama: {bad} bayt farklı");
            _log("doğrulandı");
        }
    }
}
