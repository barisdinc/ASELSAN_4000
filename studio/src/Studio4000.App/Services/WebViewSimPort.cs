using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Studio4000.Core.Protocol;

namespace Studio4000.App.Services;

// deneme modu. board.js gizli bir webview'de döner, telsizmiş gibi konuşuruz onunla
public sealed class WebViewSimPort : SimulatorPortBase
{
    readonly CoreWebView2Controller _ctl;
    readonly Dispatcher _ui;
    readonly string _fw;

    public override string DisplayName => _fw;

    WebViewSimPort(CoreWebView2Controller ctl, Dispatcher ui, string fw) { _ctl = ctl; _ui = ui; _fw = fw; }

    public static async Task<WebViewSimPort> StartAsync(IntPtr hwnd, Dispatcher ui, string firmwareName, byte[]? eeprom, IProgress<double>? boot)
    {
        var ctl = await WebHost.CreateHiddenAsync(hwnd);
        var nav = new TaskCompletionSource<bool>();
        ctl.CoreWebView2.NavigationCompleted += (_, e) => nav.TrySetResult(e.IsSuccess);
        ctl.CoreWebView2.Navigate(WebHost.Origin + "sim_host.html");
        if (!await nav.Task) { ctl.Close(); throw new RadioException("simülatör sayfası açılamadı"); }
        var p = new WebViewSimPort(ctl, ui, firmwareName);
        var r = await p.Eval($"StudioSim.boot(window.FIRMWARE_HEX[{JsonSerializer.Serialize(firmwareName)}], {(eeprom == null ? "null" : "'" + Convert.ToHexStringLower(eeprom) + "'")})");
        if (r.ValueKind != JsonValueKind.Object) { ctl.Close(); throw new RadioException("simülatör firmware'i başlatılamadı: " + firmwareName); }
        for (double f = 0; f < 1;)
        {
            f = (await p.Eval("StudioSim.bootStep(0.25)")).GetDouble();
            boot?.Report(f);
        }
        return p;
    }

    async Task<JsonElement> Eval(string script)
    {
        var json = await await _ui.InvokeAsync(() => _ctl.CoreWebView2.ExecuteScriptAsync(script));
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    protected override async Task<(string OutHex, double TimeMs)> IoAsync(string writeHex, int ms, bool stop)
    {
        var r = await Eval($"StudioSim.io('{writeHex}',{ms},{(stop ? "true" : "false")})").ConfigureAwait(false);
        return (r.GetProperty("o").GetString() ?? "", r.GetProperty("t").GetDouble());
    }

    public async Task<byte[]> EepromAsync() => Convert.FromHexString((await Eval("StudioSim.eeprom()")).GetString()!);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _ui.InvokeAsync(() => { try { _ctl.Close(); } catch { } });
    }
}
