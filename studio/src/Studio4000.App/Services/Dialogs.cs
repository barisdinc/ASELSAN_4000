using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Studio4000.App.Services;

public static class Dialogs
{
    public const string HexFilter = "Firmware (*.hex;*.s19;*.s28;*.s37;*.srec;*.mot;*.ihx;*.txt)|*.hex;*.s19;*.s28;*.s37;*.srec;*.mot;*.ihx;*.txt|Tüm dosyalar|*.*";
    public const string BinFilter = "EEPROM yedeği (*.bin;*.eep;*.e2p)|*.bin;*.eep;*.e2p|Tüm dosyalar|*.*";
    public const string P40Filter = "P4000 kütüğü (*.p40)|*.p40|Tüm dosyalar|*.*";

    public static string FilterFor(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".bin" or ".eep" or ".e2p" => BinFilter,
        ".p40" => P40Filter,
        ".hex" or ".s19" or ".s28" or ".srec" or ".mot" => HexFilter,
        _ => "Tüm dosyalar|*.*",
    };

    public static string? OpenFile(Window? owner, string filter, string? title = null)
    {
        var d = new OpenFileDialog { Filter = filter, Title = title ?? "Dosya aç", CheckFileExists = true };
        return d.ShowDialog(owner) == true ? d.FileName : null;
    }

    public static string? SaveFile(Window? owner, string suggested, string filter, string? folder = null)
    {
        var d = new SaveFileDialog { FileName = suggested, Filter = filter, OverwritePrompt = true, AddExtension = true };
        if (folder != null && Directory.Exists(folder)) d.InitialDirectory = folder;
        return d.ShowDialog(owner) == true ? d.FileName : null;
    }

    public static bool Confirm(Window? owner, string text, string title = "4000 Studio", bool danger = false) =>
        MessageBox.Show(owner!, text, title, MessageBoxButton.OKCancel, danger ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    public static void Info(Window? owner, string text, bool error = false) =>
        MessageBox.Show(owner!, text, "4000 Studio", MessageBoxButton.OK, error ? MessageBoxImage.Error : MessageBoxImage.Information);

    public static void OpenExternal(Window? owner, string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
        if (MessageBox.Show(owner!, "Bu bağlantı varsayılan tarayıcıda açılacak (internet gerekir):\n\n" + url, "4000 Studio", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    public static void OpenFolder(string folder)
    {
        try { Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true }); } catch { }
    }

    public static void ShowInFolder(string file)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + file + "\"") { UseShellExecute = true }); } catch { }
    }
}
