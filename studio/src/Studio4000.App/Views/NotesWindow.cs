using System.Windows;
using Microsoft.Web.WebView2.Wpf;
using Studio4000.App.Services;

namespace Studio4000.App.Views;

public sealed class NotesWindow : Window
{
    static NotesWindow? _open;
    readonly WebView2 _web = new() { DefaultBackgroundColor = System.Drawing.Color.Transparent };

    public static void ShowFor(Window? owner)
    {
        if (WebHost.RuntimeVersion == null) { Dialogs.Info(owner, "Sürüm notları için WebView2 Runtime gerekli."); return; }
        if (_open != null) { _open.Activate(); return; }
        _open = new NotesWindow { Owner = owner };
        _open.Closed += (_, _) => _open = null;
        _open.Show();
    }

    NotesWindow()
    {
        Title = "Sürüm notları · 4000 Studio";
        Width = 860; Height = 720; MinWidth = 420; MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Bg");
        Content = _web;
        Loaded += async (_, _) =>
        {
            await WebHost.InitAsync(_web);
            var core = _web.CoreWebView2;
            await core.AddScriptToExecuteOnDocumentCreatedAsync(WebHost.ThemeScript(ThemeService.Current) +
                "document.addEventListener('DOMContentLoaded',()=>{const s=document.createElement('style');s.textContent='#themeBtn,header nav a[href=\"./\"],header nav a[href=\"yukle.html\"],header nav a[href=\"eeprom.html\"]{display:none!important}';document.head.appendChild(s);});");
            core.NavigationStarting += (_, e) =>
            {
                if (e.Uri.EndsWith("/surumler.html", StringComparison.OrdinalIgnoreCase) || e.Uri.Contains("/surumler.html#", StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true;
                if (!e.Uri.StartsWith(WebHost.Origin, StringComparison.OrdinalIgnoreCase)) Dialogs.OpenExternal(this, e.Uri);
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; if (!e.Uri.StartsWith(WebHost.Origin, StringComparison.OrdinalIgnoreCase)) Dialogs.OpenExternal(this, e.Uri); };
            core.Navigate(WebHost.Origin + "surumler.html");
        };
    }
}
