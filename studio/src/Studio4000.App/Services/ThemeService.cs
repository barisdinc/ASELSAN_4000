using System.Windows;

namespace Studio4000.App.Services;

public static class ThemeService
{
    public static string Current { get; private set; } = "dark";
    public static event Action<string>? Changed;

    public static void Apply(string theme)
    {
        Current = theme == "light" ? "light" : "dark";
        var dicts = Application.Current.Resources.MergedDictionaries;
        var uri = new Uri($"Themes/{(Current == "light" ? "Light" : "Dark")}.xaml", UriKind.Relative);
        var old = dicts.FirstOrDefault(d => d.Source != null && (d.Source.OriginalString.EndsWith("Dark.xaml") || d.Source.OriginalString.EndsWith("Light.xaml")));
        var fresh = new ResourceDictionary { Source = uri };
        if (old != null) dicts[dicts.IndexOf(old)] = fresh; else dicts.Insert(0, fresh);
        Changed?.Invoke(Current);
    }
}
