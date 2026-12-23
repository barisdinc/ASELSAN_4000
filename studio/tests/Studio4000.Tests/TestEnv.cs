using System.Diagnostics;
using System.Text.Json;
using Studio4000.Core.Protocol;

namespace Studio4000.Tests;

public static class TestEnv
{
    public static string Root { get; } = FindRoot();
    public static string Repo => Path.GetDirectoryName(Root)!;
    public static string SimDir => Path.Combine(Repo, "disasm", "sim");
    public static string WebDir => Path.Combine(Root, "src", "Studio4000.App", "Web");
    public static string OriginalHex => Path.Combine(Repo, "YA4000S.HEX");
    public static string CustomHex => Path.Combine(Repo, "ozel_firmware", "YA4000S_FREKANS_YATOLYE.HEX");

    static string FindRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "BUILD-ALL.cmd"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("proje kökü bulunamadı");
    }

    public static string? Node { get; } = FindNode();

    static string? FindNode()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try { var p = Path.Combine(dir.Trim('"'), "node.exe"); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }

    static readonly Lazy<JsonElement> _golden = new(() =>
    {
        var psi = new ProcessStartInfo(Node!, $"\"{Path.Combine(Root, "tools", "golden_node.js")}\" \"{SimDir}\" \"{OriginalHex}\" \"{CustomHex}\"")
        { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        using var p = Process.Start(psi)!;
        var json = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return JsonDocument.Parse(json).RootElement;
    });

    public static JsonElement Golden => _golden.Value;
}

// board.js node'da döner, stdin/stdout'tan konuşuruz
public sealed class NodeSimPort : SimulatorPortBase
{
    readonly Process _p;
    readonly SemaphoreSlim _gate = new(1, 1);
    public override string DisplayName => "Simülatör (Node)";

    public int DropEvery { get; set; }
    public int Dropped { get; private set; }
    int _writes;

    NodeSimPort(Process p) { _p = p; }

    public static async Task<NodeSimPort> StartAsync(string hexPath, byte[]? ee = null, bool boot = true)
    {
        var psi = new ProcessStartInfo(TestEnv.Node!, $"\"{Path.Combine(TestEnv.Root, "tools", "simhost_node.js")}\" \"{TestEnv.SimDir}\" \"{TestEnv.WebDir}\"")
        { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardInputEncoding = new System.Text.UTF8Encoding(false) };
        var port = new NodeSimPort(Process.Start(psi)!);
        await port.Call(new { c = "boot", hex = hexPath, ee = ee == null ? null : Convert.ToHexString(ee) });
        if (boot) { double f = 0; while (f < 1) f = (await port.Call(new { c = "bootStep", s = 1.0 })).GetProperty("f").GetDouble(); }
        return port;
    }

    public async Task<JsonElement> Call(object q)
    {
        await _gate.WaitAsync();
        try
        {
            await _p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(q));
            await _p.StandardInput.FlushAsync();
            var line = await _p.StandardOutput.ReadLineAsync() ?? throw new IOException("simhost kapandı");
            var r = JsonDocument.Parse(line).RootElement;
            if (r.TryGetProperty("err", out var err)) throw new InvalidOperationException(err.GetString());
            return r;
        }
        finally { _gate.Release(); }
    }

    protected override async Task<(string OutHex, double TimeMs)> IoAsync(string writeHex, int ms, bool stop)
    {
        if (DropEvery > 0 && writeHex.Length > 20 && ++_writes % DropEvery == 0)
        {
            // ortadan bir bayt düşür
            int at = (writeHex.Length / 2 / 2) * 2;
            writeHex = writeHex.Remove(at, 2); Dropped++;
        }
        var r = await Call(new { c = "io", w = writeHex, ms, stop });
        return (r.GetProperty("o").GetString()!, r.GetProperty("t").GetDouble());
    }

    public async Task<byte[]> EepromAsync() => Convert.FromHexString((await Call(new { c = "eeprom" })).GetProperty("ee").GetString()!);
    public async Task<byte[]> FlashAsync() => Convert.FromHexString((await Call(new { c = "flash" })).GetProperty("fl").GetString()!);
    public Task PokeEepromAsync(int a, byte v) => Call(new { c = "poke", a, v });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        try { _p.StandardInput.Close(); if (!_p.WaitForExit(3000)) _p.Kill(); } catch { }
        _p.Dispose();
    }
}

public sealed class NodeFactAttribute : FactAttribute
{
    public NodeFactAttribute() { if (TestEnv.Node == null) Skip = "Node.js bulunamadı (simülatör onunla dönüyor)"; }
}

