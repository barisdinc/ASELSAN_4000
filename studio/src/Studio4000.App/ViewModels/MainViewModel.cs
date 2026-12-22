using System.Windows.Input;
using Studio4000.App.Mvvm;
using Studio4000.App.Services;

namespace Studio4000.App.ViewModels;

public enum Page { Home, Simulator, Loader }

public sealed class MainViewModel : ObservableObject
{
    Page _page = Page.Home;
    string _status = "Hazır";

    public MainViewModel()
    {
        GoHome = new RelayCommand(() => CurrentPage = Page.Home);
        OpenSimulator = new RelayCommand(() => CurrentPage = Page.Simulator);
        OpenLoader = new RelayCommand(() => CurrentPage = Page.Loader);
        ToggleTheme = new RelayCommand(() => IsDark = !IsDark);
        Loader = new LoaderViewModel(this);
    }

    public LoaderViewModel Loader { get; }

    public ICommand GoHome { get; }
    public ICommand OpenSimulator { get; }
    public ICommand OpenLoader { get; }
    public ICommand ToggleTheme { get; }

    public Page CurrentPage
    {
        get => _page;
        set { if (Set(ref _page, value)) { OnPropertyChanged(nameof(IsHome)); OnPropertyChanged(nameof(IsSimulator)); OnPropertyChanged(nameof(IsLoader)); OnPropertyChanged(nameof(Title)); PageChanged?.Invoke(value); } }
    }

    public event Action<Page>? PageChanged;

    public bool IsHome => _page == Page.Home;
    public bool IsSimulator => _page == Page.Simulator;
    public bool IsLoader => _page == Page.Loader;
    public string Title => _page switch { Page.Simulator => "Simülatör", Page.Loader => "Firmware Yükleyici", _ => "" };

    public bool ExpertMode
    {
        get => App.Settings.ExpertMode;
        set { if (App.Settings.ExpertMode == value) return; App.Settings.ExpertMode = value; App.Settings.Save(); OnPropertyChanged(); ExpertModeChanged?.Invoke(value); }
    }

    public event Action<bool>? ExpertModeChanged;

    public bool IsDark
    {
        get => ThemeService.Current == "dark";
        set { var t = value ? "dark" : "light"; if (ThemeService.Current == t) return; ThemeService.Apply(t); App.Settings.Theme = t; App.Settings.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ThemeGlyph)); OnPropertyChanged(nameof(ThemeTip)); }
    }

    public string ThemeGlyph => IsDark ? "" : "";
    public string ThemeTip => IsDark ? "Açık temaya geç" : "Koyu temaya geç";

    public string Status { get => _status; set => Set(ref _status, value); }

    public string WebViewInfo => WebHost.RuntimeVersion is { } v ? "WebView2 " + v : "WebView2 Runtime yok";
}
