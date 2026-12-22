using System.IO;
using System.Windows;
using System.Windows.Threading;
using Studio4000.App.Services;

namespace Studio4000.App;

public partial class App : Application
{
    public static Settings Settings { get; private set; } = new();

    // --smoke ile açılınca kendini dener, sonra kapanır
    public static bool Smoke { get; private set; }
    public static string? SmokeLog { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        Smoke = e.Args.Contains("--smoke");
        var i = Array.IndexOf(e.Args, "--smoke-log");
        if (i >= 0 && i + 1 < e.Args.Length) SmokeLog = e.Args[i + 1];
        DispatcherUnhandledException += OnUnhandled;
        Settings = Settings.Load();
        if (Smoke && Environment.GetEnvironmentVariable("STUDIO_BACKUP_DIR") is { Length: > 0 } bd) Settings.BackupFolder = bd;
        ThemeService.Apply(Settings.Theme);
        base.OnStartup(e);
        new MainWindow().Show();
    }

    void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log("HATA: " + e.Exception);
        if (Smoke) { Shutdown(3); e.Handled = true; return; }
        MessageBox.Show("Beklenmeyen bir hata oluştu:\n\n" + e.Exception.Message, "4000 Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    public static void Log(string s)
    {
        if (SmokeLog == null) return;
        try { File.AppendAllText(SmokeLog, DateTime.Now.ToString("HH:mm:ss.fff ") + s + Environment.NewLine); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Settings.Save();
        base.OnExit(e);
    }
}
