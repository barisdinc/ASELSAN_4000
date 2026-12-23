using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Studio4000.App.Services;
using Studio4000.App.ViewModels;

namespace Studio4000.App.Views;

public partial class LoaderView : UserControl, IP4000Bridge
{
    readonly LoaderViewModel _vm;
    readonly TaskCompletionSource _editorReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _started;

    public LoaderView(LoaderViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        InitializeComponent();
        Loaded += async (_, _) => await InitEditor();
        Drop += OnDrop;
        vm.Reveal += which => Dispatcher.BeginInvoke(() => { FrameworkElement el = which == "ws" ? WsResultBox : FwResult(); el.BringIntoView(); }, System.Windows.Threading.DispatcherPriority.Loaded);
        SizeChanged += (_, e) => { bool narrow = e.NewSize.Width < 1150; SideCol.Width = new GridLength(narrow ? 200 : 250); EditCol.Width = new GridLength(narrow ? 320 : 380); };
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        ThemeService.Changed += t => _ = Eval($"studio.theme('{t}')");
    }

    async Task InitEditor()
    {
        if (_started) return;
        _started = true;
        if (WebHost.RuntimeVersion == null)
        {
            Editor.Visibility = Visibility.Collapsed; EditorMissing.Visibility = Visibility.Visible;
            _editorReady.TrySetResult();
            return;
        }
        try
        {
            await WebHost.InitAsync(Editor);
            var core = Editor.CoreWebView2;
            await core.AddScriptToExecuteOnDocumentCreatedAsync(WebHost.ThemeScript(ThemeService.Current));
            core.WebMessageReceived += OnEditorMessage;
            core.NavigationStarting += (_, e) => { if (!e.Uri.EndsWith("/p4editor.html", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.Navigate(WebHost.Origin + "p4editor.html");
        }
        catch (Exception e)
        {
            App.Log("P4000 düzenleyici açılamadı: " + e);
            Editor.Visibility = Visibility.Collapsed; EditorMissing.Visibility = Visibility.Visible;
            _editorReady.TrySetResult();
        }
    }

    async void OnEditorMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var d = JsonDocument.Parse(e.WebMessageAsJson);
        switch (d.RootElement.GetProperty("t").GetString())
        {
            case "ready":
                _vm.P4 = this;
                _editorReady.TrySetResult();
                if (_pendingShow != null) await ShowAsync(_pendingShow);
                break;
            case "change":
                await _vm.OnEditorChanged(Convert.FromHexString(d.RootElement.GetProperty("hex").GetString()!));
                break;
        }
    }

    public Task WaitEditorReadyAsync(TimeSpan timeout) => _editorReady.Task.WaitAsync(timeout);

    async Task<JsonElement> Eval(string script)
    {
        if (Editor.CoreWebView2 == null) throw new InvalidOperationException("P4000 düzenleyicisi hazır değil");
        var json = await Editor.CoreWebView2.ExecuteScriptAsync(script);
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    static string Js(string s) => JsonSerializer.Serialize(s);

    // p4000 köprüsü
    byte[]? _pendingShow;
    public async Task ShowAsync(byte[]? work)
    {
        if (!_editorReady.Task.IsCompleted || _vm.P4 == null) { _pendingShow = work; return; }
        _pendingShow = null;
        await Eval($"studio.show({(work == null ? "''" : Js(Convert.ToHexStringLower(work)))}, true)");
    }

    public async Task<byte[]> ToP40Async(byte[] ee) => Convert.FromBase64String((await Eval($"studio.toP40({Js(Convert.ToHexStringLower(ee))})")).GetString()!);

    public async Task<int> P40BaseAsync(byte[] raw) => (await Eval($"studio.p40Base({Js(Convert.ToBase64String(raw))})")) is { ValueKind: JsonValueKind.Number } n ? n.GetInt32() : 0;

    public async Task<(byte[] Ee, string[] Warnings)> FromP40Async(byte[] raw, byte[] baseEe, bool setBase)
    {
        var r = await Eval($"studio.fromP40({Js(Convert.ToBase64String(raw))}, {Js(Convert.ToHexStringLower(baseEe))}, {(setBase ? "true" : "false")})");
        if (r.TryGetProperty("error", out var err)) throw new InvalidOperationException(err.GetString());
        return (Convert.FromHexString(r.GetProperty("ee").GetString()!), r.GetProperty("warnings").EnumerateArray().Select(x => x.GetString()!).ToArray());
    }

    public async Task<byte[]> TargetAsync(byte[] work, byte[] eeData) =>
        Convert.FromHexString((await Eval($"studio.target({Js(Convert.ToHexStringLower(work))}, {Js(Convert.ToHexStringLower(eeData))})")).GetString()!);

    public async Task<(int Min, int Max)?> BandRangeAsync(byte[] ee)
    {
        var r = await Eval($"studio.bandRange({Js(Convert.ToHexStringLower(ee))})");
        return r.ValueKind == JsonValueKind.Object ? (r.GetProperty("min").GetInt32(), r.GetProperty("max").GetInt32()) : null;
    }

    public async Task<(byte[] Ee, int Count)> RebaseAsync(byte[] ee, int newBase)
    {
        var r = await Eval($"studio.rebase({Js(Convert.ToHexStringLower(ee))}, {newBase})");
        if (r.TryGetProperty("errors", out var errs)) throw new InvalidOperationException(string.Join("\n", errs.EnumerateArray().Take(8).Select(x => x.GetString())));
        return (Convert.FromHexString(r.GetProperty("ee").GetString()!), r.GetProperty("count").GetInt32());
    }

    public async Task<byte[]> DefaultEepromAsync() => Convert.FromHexString((await Eval("studio.defaultEeprom()")).GetString()!);

    // sürükle bırak
    async void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        var f = files[0];
        var ext = Path.GetExtension(f).ToLowerInvariant();
        if (ext == ".p40") { Dialogs.Info(Window.GetWindow(this), "P4000 kütüğünü \"Kütük aç (.p40)\" ile açın."); return; }
        // 2048 baytsa eeprom'dur, değilse firmware
        if (new FileInfo(f).Length == 2048 && ext is not (".hex" or ".s19" or ".s28" or ".s37" or ".srec" or ".mot" or ".ihx" or ".txt")) await _vm.OpenBinFile(f);
        else _vm.LoadFwFile(f);
    }

    FrameworkElement FwResult() => _vm.FwResult.Length > 0 ? FwResultBox : FwProgBox;

    void LogBox_TextChanged(object sender, TextChangedEventArgs e) => LogBox.ScrollToEnd();
}
