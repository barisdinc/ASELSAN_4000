using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Studio4000.App.Services;

// sayfalar exe'nin içinden geliyor, diske bir şey çıkmaz
public static class WebHost
{
    public const string Origin = "https://studio.local/";
    // harita için bunlara izin var, gerisi kapalı
    static readonly string[] MapHosts = ["cdnjs.cloudflare.com", "tile.openstreetmap.org", "router.project-osrm.org"];
    static Task<CoreWebView2Environment>? _env;
    static readonly Assembly Asm = typeof(WebHost).Assembly;

    public static string? RuntimeVersion
    {
        get { try { return CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { return null; } }
    }

    public const string RuntimeDownloadUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";

    public static Task<CoreWebView2Environment> Environment =>
        _env ??= CoreWebView2Environment.CreateAsync(null, Settings.WebViewDataFolder, new CoreWebView2EnvironmentOptions { Language = "tr-TR" });

    public static byte[]? Resource(string name)
    {
        using var s = Asm.GetManifestResourceStream("web/" + name);
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    // html etiketi daha oluşmadan da çalışabiliyor bu, o yüzden bekliyor
    public static string ThemeScript(string theme) =>
        "(function(){var t='" + (theme == "light" ? "light" : "dark") + "';function a(){var r=document.documentElement;if(!r)return false;r.setAttribute('data-theme',t);return true;}" +
        "if(!a()){var m=new MutationObserver(function(){if(a())m.disconnect();});m.observe(document,{childList:true});}})();";

    public static string ResourceText(string name) => System.Text.Encoding.UTF8.GetString(Resource(name) ?? throw new FileNotFoundException(name));

    static string Mime(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".json" => "application/json",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        _ => "text/plain; charset=utf-8",
    };

    public static async Task InitAsync(WebView2 view)
    {
        await view.EnsureCoreWebView2Async(await Environment);
        Configure(view.CoreWebView2);
    }

    public static async Task<CoreWebView2Controller> CreateHiddenAsync(IntPtr parentHwnd)
    {
        var c = await (await Environment).CreateCoreWebView2ControllerAsync(parentHwnd);
        c.IsVisible = false;
        c.Bounds = new System.Drawing.Rectangle(0, 0, 1, 1);
        Configure(c.CoreWebView2);
        return c;
    }

    static void Configure(CoreWebView2 core)
    {
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDevToolsEnabled = System.Diagnostics.Debugger.IsAttached;
        core.Settings.IsZoomControlEnabled = true;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) =>
        {
            var uri = new Uri(e.Request.Uri);
            if (uri.Scheme == "https" && MapHosts.Contains(uri.Host)) return;
            if (uri.Scheme == "data" || uri.Scheme == "blob") return;
            if (!e.Request.Uri.StartsWith(Origin, StringComparison.OrdinalIgnoreCase))
            {
                e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
                return;
            }
            var name = uri.AbsolutePath.TrimStart('/');
            if (name.Length == 0) name = "index.html";
            var data = Resource(name);
            e.Response = data == null
                ? core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "")
                : core.Environment.CreateWebResourceResponse(new MemoryStream(data), 200, "OK", "Content-Type: " + Mime(name) + "\r\nCache-Control: no-store");
        };
    }
}
