using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using Studio4000.App.Services;

namespace Studio4000.App.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        Ver.Text = $"Sürüm {v?.ToString(3)} · .NET {Environment.Version} · " + (WebHost.RuntimeVersion is { } w ? "WebView2 " + w : "WebView2 Runtime yok");
        Folder.Text = App.Settings.BackupFolder;
        DtrRts.IsChecked = App.Settings.SerialDtrRts;
        License.Text = System.Text.Encoding.UTF8.GetString(WebHost.Resource("LICENSE.txt") ?? []);
    }

    void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Otomatik yedek klasörü", InitialDirectory = App.Settings.BackupFolder };
        if (d.ShowDialog(this) != true) return;
        App.Settings.BackupFolder = d.FolderName; App.Settings.Save();
        Folder.Text = d.FolderName;
    }

    void OpenFolder_Click(object sender, RoutedEventArgs e) => Dialogs.OpenFolder(App.Settings.BackupFolder);
    void DtrRts_Click(object sender, RoutedEventArgs e) { App.Settings.SerialDtrRts = DtrRts.IsChecked == true; App.Settings.Save(); }
    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
