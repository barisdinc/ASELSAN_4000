using System.Text;

namespace Studio4000.Core.Firmware;

public sealed record FlashBlock(int Addr, byte[] Data);

public sealed record RomChecksumInfo(int Sum, int Stored, bool Ok);

public sealed record RomHeader(string Version, int RomSum, string Date, IReadOnlyList<string> Texts)
{
    public string Option => Texts.FirstOrDefault(t => t.Contains("VERSIYON", StringComparison.OrdinalIgnoreCase) || t.Contains("OPSIYON", StringComparison.OrdinalIgnoreCase)) ?? "—";

    public static RomHeader Parse(IReadOnlyList<byte> h)
    {
        var txt = new List<string>();
        var s = new StringBuilder();
        for (int i = 9; i < h.Count; i++)
        {
            int c = h[i];
            if (c >= 32 && c < 127) s.Append((char)c);
            else { if (s.ToString().Trim().Length >= 4) txt.Add(s.ToString().Trim()); s.Clear(); }
        }
        if (s.ToString().Trim().Length >= 4) txt.Add(s.ToString().Trim());
        string ver = h[2] < 100 ? (h[2] / 10).ToString() + (h[2] % 10 != 0 ? (h[2] % 10).ToString() : "") : "?";
        return new RomHeader(
            $"{(char)h[9]}{(char)h[10]} {(char)h[0]}{h[1]}-{ver}",
            h[3] << 8 | h[4],
            $"{h[5]:00}.{h[6]:00}.{h[7] | h[8] << 8}",
            txt.Where(t => t != "AS").ToList());
    }
}

public static class FlashImage
{
    public const int FlashLo = 0x2000, FlashHi = 0x20000;

    public static List<FlashBlock> Blocks(IReadOnlyDictionary<int, byte> image, int size, int lo = FlashLo, int hi = FlashHi)
    {
        var mem = new byte[hi];
        Array.Fill(mem, (byte)0xFF);
        var used = new bool[hi];
        foreach (var (a, v) in image) if (a >= lo && a < hi) { mem[a] = v; used[a] = true; }
        var outList = new List<FlashBlock>();
        for (int a = lo; a < hi; a += size)
        {
            bool any = false;
            for (int i = 0; i < size && a + i < hi; i++) if (used[a + i] && mem[a + i] != 0xFF) { any = true; break; }
            if (any) outList.Add(new FlashBlock(a, mem.AsSpan(a, Math.Min(size, hi - a)).ToArray()));
        }
        return outList;
    }

    // tutmazsa açılışta "ERR FLSH" verir telsiz
    public static int RomChecksum(IReadOnlyDictionary<int, byte> image)
    {
        int s = 0;
        for (int a = 0x2000; a < 0x10000; a++) s = (s + (image.TryGetValue(a, out var v) ? v : 0xFF)) & 0xFFFF;
        return s;
    }

    public static RomChecksumInfo CheckRomChecksum(IReadOnlyDictionary<int, byte> image)
    {
        int sum = RomChecksum(image);
        int stored = image.TryGetValue(0x10003, out var hi) && image.TryGetValue(0x10004, out var lo) ? hi << 8 | lo : -1;
        return new RomChecksumInfo(sum, stored, sum == stored);
    }

    public static RomChecksumInfo FixRomChecksum(Dictionary<int, byte> image)
    {
        var c = CheckRomChecksum(image);
        if (!c.Ok) { image[0x10003] = (byte)(c.Sum >> 8); image[0x10004] = (byte)(c.Sum & 0xFF); }
        return c;
    }

    public static int RomSum(byte[] img)
    {
        int s = 0;
        for (int a = 0x2000; a < 0x10000; a++) s = (s + img[a]) & 0xFFFF;
        return s;
    }

    // firmware.js'teki FIRMWARE_KIMLIK ile aynı hesap
    public static string Kimlik(byte[] img)
    {
        uint h = 0x811C9DC5;
        for (int a = 0x2000; a < 0x20000; a++) { h ^= a < img.Length ? img[a] : (byte)0xFF; h = unchecked(h * 0x01000193); }
        return h.ToString("x8");
    }

    public sealed record IdentifyResult(string Name, int Diff, int Extra, int Bytes);

    public static List<IdentifyResult> Identify(byte[] img, IReadOnlyDictionary<string, Dictionary<int, byte>> known)
    {
        var outList = new List<IdentifyResult>();
        foreach (var (name, m) in known)
        {
            int diff = 0, n = 0, extra = 0;
            foreach (var (a, v) in m) if (a >= FlashLo && a < FlashHi) { n++; if (img[a] != v) diff++; }
            for (int a = FlashLo; a < FlashHi; a++) if (img[a] != 0xFF && !m.ContainsKey(a)) extra++;
            outList.Add(new IdentifyResult(name, diff, extra, n));
        }
        return outList.OrderBy(x => x.Diff + x.Extra).ToList();
    }

    public static int DiffCount(byte[] img, IReadOnlyDictionary<int, byte> image)
    {
        int n = 0;
        for (int a = FlashLo; a < FlashHi; a++) { int v = image.TryGetValue(a, out var x) ? x : 0xFF; if (img[a] != v) n++; }
        return n;
    }

    public static string ToSrec(byte[] img, int lo = FlashLo, int hi = FlashHi, string header = "radio")
    {
        static string Rec(string t, int addrLen, int addr, IReadOnlyList<byte> data)
        {
            var body = new List<int> { data.Count + addrLen + 1 };
            for (int i = addrLen - 1; i >= 0; i--) body.Add(addr >> (8 * i) & 0xFF);
            foreach (var d in data) body.Add(d);
            int sum = ~body.Sum() & 0xFF;
            var sb = new StringBuilder(t);
            foreach (var x in body) sb.Append(x.ToString("X2"));
            sb.Append(sum.ToString("X2"));
            return sb.ToString();
        }
        var lines = new List<string> { Rec("S0", 2, 0, Encoding.ASCII.GetBytes(header)) };
        for (int a = lo; a < hi; a += 16)
        {
            var d = img.AsSpan(a, Math.Min(16, hi - a)).ToArray();
            if (d.Any(x => x != 0xFF)) lines.Add(Rec("S2", 3, a, d));
        }
        lines.Add(Rec("S9", 2, 0, []));
        return string.Join("\r\n", lines) + "\r\n";
    }
}
