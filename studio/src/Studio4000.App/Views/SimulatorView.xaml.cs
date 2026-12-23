using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Studio4000.App.Services;
using Studio4000.App.ViewModels;

namespace Studio4000.App.Views;

// disasm/sim/index.html olduğu gibi burada açılır
public partial class SimulatorView : UserControl
{
    readonly MainViewModel _vm;
    readonly TaskCompletionSource<string> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public SimulatorView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Loaded += async (_, _) => await InitOnce();
        vm.ExpertModeChanged += _ => PushState();
        ThemeService.Changed += _ => PushState();
        UpdateHint();
    }

    bool _started;
    async Task InitOnce()
    {
        if (_started) return;
        _started = true;
        if (WebHost.RuntimeVersion == null) { Missing.Visibility = Visibility.Visible; Web.Visibility = Visibility.Collapsed; _ready.TrySetException(new InvalidOperationException("WebView2 Runtime yok")); return; }
        try
        {
            await WebHost.InitAsync(Web);
            var core = Web.CoreWebView2;
            await core.AddScriptToExecuteOnDocumentCreatedAsync("window.__studio=" + StateJson() + ";\n" + WebHost.ResourceText("studio_sim_shell.js"));
            core.NavigationStarting += OnNavigationStarting;
            core.NewWindowRequested += (_, e) => { e.Handled = true; Route(e.Uri); };
            core.DownloadStarting += OnDownloadStarting;
            core.WebMessageReceived += OnMessage;
            core.NavigationCompleted += (_, e) => App.Log($"simülatör sayfası: {(e.IsSuccess ? "yüklendi" : "yüklenemedi " + e.WebErrorStatus)} ({core.Source})");
            if (App.SmokeLog != null)
            {
                await core.CallDevToolsProtocolMethodAsync("Runtime.enable", "{}");
                core.GetDevToolsProtocolEventReceiver("Runtime.exceptionThrown").DevToolsProtocolEventReceived += (_, e) => App.Log("JS hata: " + e.ParameterObjectAsJson[..Math.Min(600, e.ParameterObjectAsJson.Length)]);
                core.GetDevToolsProtocolEventReceiver("Runtime.consoleAPICalled").DevToolsProtocolEventReceived += (_, e) => App.Log("JS konsol: " + e.ParameterObjectAsJson[..Math.Min(300, e.ParameterObjectAsJson.Length)]);
            }
            core.Navigate(WebHost.Origin + "index.html");
            _vm.Status = "Simülatör açılıyor…";
        }
        catch (Exception e)
        {
            _ready.TrySetException(e);
            MessageBox.Show(Window.GetWindow(this), "Simülatör başlatılamadı:\n" + e.Message, "4000 Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    string StateJson() => JsonSerializer.Serialize(new { theme = ThemeService.Current, expert = _vm.ExpertMode });

    void PushState()
    {
        UpdateHint();
        try { Web.CoreWebView2?.PostWebMessageAsJson(StateJson()); } catch { }
    }

    void UpdateHint() => ExpertHint.Text = _vm.ExpertMode ? " Uzman Modu: tüm sekmeler açık." : " Seri port, pinler ve hata ayıklama için Uzman Modu'nu açın.";

    void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var u = new Uri(e.Uri);
        if (e.Uri.StartsWith(WebHost.Origin, StringComparison.OrdinalIgnoreCase) && (u.AbsolutePath is "/" or "/index.html")) return;
        e.Cancel = true;
        Route(e.Uri);
    }

    void Route(string uri)
    {
        if (uri.Contains("yukle.html", StringComparison.OrdinalIgnoreCase)) _vm.CurrentPage = ViewModels.Page.Loader;
        else if (uri.Contains("eeprom.html", StringComparison.OrdinalIgnoreCase)) { _vm.Loader.StepIndex = 2; _vm.CurrentPage = ViewModels.Page.Loader; }
        else if (uri.Contains("surumler.html", StringComparison.OrdinalIgnoreCase)) NotesWindow.ShowFor(Window.GetWindow(this));
        else if (uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !uri.StartsWith(WebHost.Origin, StringComparison.OrdinalIgnoreCase))
            Dialogs.OpenExternal(Window.GetWindow(this), uri);
    }

    void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        var def = e.GetDeferral();
        var suggested = System.IO.Path.GetFileName(e.ResultFilePath);
        Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var path = Dialogs.SaveFile(Window.GetWindow(this), suggested, Dialogs.FilterFor(suggested));
                if (path == null) e.Cancel = true;
                else { e.ResultFilePath = path; e.Handled = true; _vm.Status = "Kaydedildi: " + path; }
            }
            finally { def.Complete(); }
        });
    }

    void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var d = JsonDocument.Parse(e.WebMessageAsJson);
        var t = d.RootElement.TryGetProperty("t", out var tv) ? tv.GetString() : null;
        switch (t)
        {
            case "ready":
                var lcd = d.RootElement.GetProperty("lcd").GetString() ?? "";
                _vm.Status = "Simülatör çalışıyor";
                _ready.TrySetResult(lcd);
                break;
            case "timeout": _ready.TrySetException(new TimeoutException("simülatör başlamadı")); _vm.Status = "Simülatör başlamadı"; break;
            case "error": _vm.Status = "Simülatör hatası: " + d.RootElement.GetProperty("msg").GetString(); App.Log(_vm.Status); break;
        }
    }

    public async Task<string> WaitReadyAsync(TimeSpan timeout) => await _ready.Task.WaitAsync(timeout);

    void Reload_Click(object sender, RoutedEventArgs e) => Web.CoreWebView2?.Reload();
    void Notes_Click(object sender, RoutedEventArgs e) => NotesWindow.ShowFor(Window.GetWindow(this));
    void Download_Click(object sender, RoutedEventArgs e) => Dialogs.OpenExternal(Window.GetWindow(this), WebHost.RuntimeDownloadUrl);
}

