using System.Globalization;

namespace Studio4000.Core.Firmware;

public static class HexParser
{
    public static Dictionary<int, byte> Parse(string text)
    {
        var mem = new Dictionary<int, byte>();
        int ihexBase = 0;
        int lineNo = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0) continue;
            try
            {
                if (line[0] == 'S')
                {
                    int al = line[1] switch { '1' => 2, '2' => 3, '3' => 4, _ => 0 };
                    if (al == 0) continue;
                    int n = Hex(line, 2, 2);
                    int addr = Hex(line, 4, al * 2);
                    int cnt = n - al - 1;
                    for (int i = 0; i < cnt; i++) mem[addr + i] = (byte)Hex(line, 4 + al * 2 + i * 2, 2);
                }
                else if (line[0] == ':')
                {
                    int n = Hex(line, 1, 2), addr = Hex(line, 3, 4), type = Hex(line, 7, 2);
                    if (type == 0) for (int i = 0; i < n; i++) mem[ihexBase + addr + i] = (byte)Hex(line, 9 + i * 2, 2);
                    else if (type == 2) ihexBase = Hex(line, 9, 4) << 4;
                    else if (type == 4) ihexBase = Hex(line, 9, 4) << 16;
                    else if (type == 1) ihexBase = 0;
                }
            }
            catch (Exception e) when (e is ArgumentOutOfRangeException or FormatException)
            {
                throw new FormatException($"{lineNo}. satır okunamadı: {Short(line)}");
            }
        }
        return mem;
    }

    static int Hex(string s, int at, int len) => int.Parse(s.AsSpan(at, len), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    static string Short(string s) => s.Length > 40 ? s[..40] + "…" : s;

    public static byte[] Flatten(IReadOnlyDictionary<int, byte> image, int size = 0x20000)
    {
        var flat = new byte[size];
        Array.Fill(flat, (byte)0xFF);
        foreach (var (a, v) in image) if (a >= 0 && a < size) flat[a] = v;
        return flat;
    }
}
