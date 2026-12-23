namespace Studio4000.Core.Firmware;

public sealed class ImageCheckResult
{
    public bool Ok => Errors.Count == 0;
    public List<string> Errors { get; } = [];
    public List<string> Notes { get; } = [];
    public Dictionary<int, byte> Image { get; init; } = [];
    public RomHeader? Header { get; set; }
    public int LoaderAt { get; set; } = -1;
    public int Blocks { get; set; }
}

// yukle.html'deki denetimin aynısı
public static class ImageChecker
{
    public const int LoaderLo = 0x010100, LoaderHi = 0x0105C8;

    public static ImageCheckResult Check(IReadOnlyDictionary<int, byte> image, IReadOnlyDictionary<int, byte>? reference)
    {
        var img = new Dictionary<int, byte>();
        int outside = 0;
        foreach (var (a, v) in image) { if (a >= 0x2000 && a < 0x20000) img[a] = v; else outside++; }
        var r = new ImageCheckResult { Image = img };
        if (outside > 0) r.Notes.Add($"{outside} bayt 0x2000–0x1FFFF dışında, yazılmayacak");

        if (!img.TryGetValue(0xFFFE, out var lo) || !img.TryGetValue(0xFFFF, out var hi)) r.Errors.Add("reset vektörü (0xFFFE) yok");
        else if ((hi << 8 | lo) < 0x2000) r.Errors.Add("reset vektörü geçersiz: 0x" + (hi << 8 | lo).ToString("x"));

        if (reference != null)
        {
            // bu blok dosyada yoksa telsiz bir daha seriden güncellenemez
            var l = new byte[LoaderHi - LoaderLo];
            for (int a = LoaderLo; a < LoaderHi; a++) l[a - LoaderLo] = reference.TryGetValue(a, out var x) ? x : (byte)0xFF;
            var flat = HexParser.Flatten(img);
            r.LoaderAt = FindBytes(flat, l);
            if (r.LoaderAt < 0) r.Errors.Add("seri yükleyici bulunamadı (bilinen 1224 baytlık yükleyici dosyada yok). Bu dosya yüklenirse telsiz bir daha seri porttan güncellenemez");
            else if (r.LoaderAt != LoaderLo) r.Notes.Add("seri yükleyici 0x" + r.LoaderAt.ToString("X") + " adresinde (1999 sürümlerinde 0x010100)");
        }
        else
        {
            int missing = 0;
            for (int a = LoaderLo; a < LoaderHi; a++) if (!img.ContainsKey(a)) missing++;
            if (missing > 0) r.Errors.Add($"seri yükleyici (0x010100–0x0105C7) eksik: {missing} bayt");
        }
        for (int a = 0x10000; a < 0x10010; a++) if (!img.ContainsKey(a)) { r.Errors.Add("sürüm başlığı (0x010000) eksik"); break; }

        if (r.Errors.Count == 0)
        {
            var h = new byte[0x80];
            for (int a = 0x10000; a < 0x10080; a++) h[a - 0x10000] = img.TryGetValue(a, out var x) ? x : (byte)0xFF;
            var header = RomHeader.Parse(h);
            var c = FlashImage.CheckRomChecksum(img);
            if (!c.Ok)
            {
                FlashImage.FixRomChecksum(img);
                r.Notes.Add("ROM sağlama toplamı düzeltildi: 0x" + c.Sum.ToString("X") + " (dosyada 0x" + (c.Stored < 0 ? "yok" : c.Stored.ToString("X")) + "); yoksa telsiz \"ERR FLSH\" verirdi");
            }
            r.Header = header with { RomSum = FlashImage.CheckRomChecksum(img).Sum };
            r.Blocks = FlashImage.Blocks(img, 128).Count;
        }
        return r;
    }

    static int FindBytes(byte[] hay, byte[] needle)
    {
        byte first = needle[0];
        for (int i = 0x2000; i <= hay.Length - needle.Length; i++)
        {
            if (hay[i] != first) continue;
            if (hay.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        }
        return -1;
    }
}
