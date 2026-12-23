using System.Text.Json;

namespace Studio4000.Core.Firmware;

// firmware.js'i okur: hex'ler, tarihler, parmak izleri
public sealed class FirmwareCatalog
{
    public Dictionary<string, string> Hex { get; } = [];
    public Dictionary<string, string> Time { get; } = [];
    public Dictionary<string, string> Kimlik { get; } = [];

    public static FirmwareCatalog Parse(string js)
    {
        var c = new FirmwareCatalog();
        foreach (var raw in js.Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith("window.FIRMWARE_", StringComparison.Ordinal)) continue;
            int eq = line.IndexOf('=');
            if (eq < 0) continue;
            var name = line[7..eq].Trim();
            var json = line[(eq + 1)..].Trim().TrimEnd(';');
            var target = name switch { "FIRMWARE_HEX" => c.Hex, "FIRMWARE_TIME" => c.Time, "FIRMWARE_KIMLIK" => c.Kimlik, _ => null };
            if (target == null) continue;
            using var doc = JsonDocument.Parse(json);
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String) target[p.Name] = p.Value.GetString()!;
        }
        return c;
    }

    public string Label(string name) => Time.TryGetValue(name, out var t) ? name + "  ·  " + t : name;

    public string? OriginalByKimlik(string kimlik) => Kimlik.FirstOrDefault(kv => kv.Value == kimlik).Key;
}
