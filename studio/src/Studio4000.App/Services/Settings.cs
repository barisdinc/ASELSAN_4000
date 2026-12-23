using System.IO;
using System.Text.Json;
using Studio4000.Core.Files;

namespace Studio4000.App.Services;

public sealed class Settings
{
    public string Theme { get; set; } = "dark";
    public bool ExpertMode { get; set; }
    public string BackupFolder { get; set; } = BackupStore.DefaultFolder;
    public string? LastPort { get; set; }
    public bool SerialDtrRts { get; set; } = true;
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 840;
    public bool WindowMaximized { get; set; }

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "4000 Studio");
    static string FilePath => Path.Combine(Dir, "ayarlar.json");
    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static Settings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new();
    }

    public void Save()
    {
        if (App.Smoke) return;
        try { SafeFile.WriteVerified(FilePath, System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, Opts))); }
        catch { }
    }

    public static string WebViewDataFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "4000 Studio", "WebView2");
}
