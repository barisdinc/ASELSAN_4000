using System.Windows;
using System.Windows.Threading;
using Studio4000.App.Services;
using Studio4000.App.ViewModels;
using Studio4000.App.Views;

namespace Studio4000.App;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm = new();
    SimulatorView? _sim;
    LoaderView? _loader;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        var s = App.Settings;
        Width = Math.Max(MinWidth, s.WindowWidth); Height = Math.Max(MinHeight, s.WindowHeight);
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
        _vm.PageChanged += ShowPage;
        Closing += OnClosing;
        if (App.Smoke) Loaded += async (_, _) => await SmokeAsync();
    }

    void ShowPage(Page p)
    {
        if (p == Page.Simulator && _sim == null) { _sim = new SimulatorView(_vm); Host.Children.Add(_sim); }
        if (p == Page.Loader && _loader == null) { _loader = new LoaderView(_vm.Loader); Host.Children.Add(_loader); }
        HomeView.Visibility = p == Page.Home ? Visibility.Visible : Visibility.Collapsed;
        if (_sim != null) _sim.Visibility = p == Page.Simulator ? Visibility.Visible : Visibility.Collapsed;
        if (_loader != null) _loader.Visibility = p == Page.Loader ? Visibility.Visible : Visibility.Collapsed;
    }

    void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_vm.Loader.IsBusy && !App.Smoke)
        {
            var r = MessageBox.Show(this, "Telsizle bir işlem sürüyor. Şimdi kapatırsanız işlem yarıda kalır" +
                (_vm.Loader.IsWritingFirmware ? " ve telsiz açılmayabilir (telsizi KAPATMAYIN, yeniden bağlanıp yüklemeyi tekrarlayın)." : ".") +
                "\n\nYine de kapatılsın mı?", "4000 Studio", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
        }
        var s = App.Settings;
        s.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal) { s.WindowWidth = Width; s.WindowHeight = Height; }
        s.Save();
        _ = _vm.Loader.DisconnectQuietAsync();
    }

    void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    async Task SmokeAsync()
    {
        int code = 0;
        try
        {
            App.Log("pencere açıldı; " + _vm.WebViewInfo);
            _vm.CurrentPage = Page.Simulator;
            var lcd = await _sim!.WaitReadyAsync(TimeSpan.FromSeconds(60));
            App.Log("simülatör hazır; LCD: " + lcd);
            _vm.ExpertMode = !_vm.ExpertMode; await Task.Delay(300); _vm.ExpertMode = !_vm.ExpertMode;
            _vm.IsDark = !_vm.IsDark; await Task.Delay(300); _vm.IsDark = !_vm.IsDark;
            _vm.CurrentPage = Page.Loader;
            await _loader!.WaitEditorReadyAsync(TimeSpan.FromSeconds(60));
            App.Log("yükleyici hazır; COM portları: " + string.Join(",", Studio4000.Core.Protocol.SerialRadioPort.AvailablePorts()));
            if (Environment.GetEnvironmentVariable("STUDIO_SMOKE_SIM") == "1")
            {
                var r = await _vm.Loader.SmokeSimulatorFlowAsync();
                App.Log("simülatör akışı: " + r);
                if (!r.StartsWith("tamam")) code = 5;
            }
            _vm.CurrentPage = Page.Home;
        }
        catch (Exception ex) { App.Log("SMOKE HATA: " + ex); code = 4; }
        App.Log("çıkış " + code);
        await Dispatcher.InvokeAsync(() => Application.Current.Shutdown(code), DispatcherPriority.Background);
    }
}
