namespace Studio4000.Core.Eeprom;

public sealed record Channel(int Number, bool NameOk, double Tx, double Rx, int RxTone, int XShift, int SelCall, int TxTone, string Name, byte[] Bytes);

// yerleşim board.js'tekiyle aynı
public static class EepromImage
{
    public const int Size = 2048;
    public const int Ch0 = 0x2E, Cfg = 0x58B;
    const double Unit = 2500;

    // telsiz açılışta bunlara bakıyor, toplam hemen arkalarında
    public static readonly (int Addr, int Len, string Name)[] Sums =
    [
        (0x578, 0x45, "0x578 kalibrasyon"),
        (0x000, 0x05, "0x000 seçenek"),
        (0x008, 0x0E, "0x008 seçenek"),
        (0x018, 0x51D, "0x018 parametre + kanallar"),
    ];

    // p4000 fazladan üç bloğu daha düzeltiyor
    public static readonly (int Addr, int Len, string Name)[] P4000Sums =
    [
        (0x000, 0x05, "SABİT"), (0x008, 0x0E, "SERVİS"), (0x018, 0x51D, "AKTARMA"), (0x578, 0x45, "TEST-AYAR"),
        (0x54B, 0x07, "KULLANICI"), (0x600, 0xD2, "ANALOG VERİ"), (0x7E0, 0x14, "KSYS"),
    ];

    public static byte[] FixSumsP4000(byte[] ee)
    {
        foreach (var (a, n, _) in P4000Sums)
        {
            int s = Sum(ee, a, n);
            ee[a + n] = (byte)(s >> 8 & 0xFF); ee[a + n + 1] = (byte)(s & 0xFF);
        }
        return ee;
    }

    static int Sum(ReadOnlySpan<byte> ee, int a, int n) { int s = 0; for (int i = 0; i < n; i++) s += ee[a + i]; return s; }

    public static bool[] CheckSums(ReadOnlySpan<byte> ee)
    {
        var r = new bool[Sums.Length];
        for (int i = 0; i < Sums.Length; i++)
        {
            var (a, n, _) = Sums[i];
            r[i] = (ee[a + n] << 8 | ee[a + n + 1]) == (Sum(ee, a, n) & 0xFFFF);
        }
        return r;
    }

    public static byte[] FixSums(byte[] ee)
    {
        foreach (var (a, n, _) in Sums)
        {
            int s = Sum(ee, a, n);
            ee[a + n] = (byte)(s >> 8 & 0xFF); ee[a + n + 1] = (byte)(s & 0xFF);
        }
        return ee;
    }

    public static int Base(ReadOnlySpan<byte> ee) => ee[Cfg + 1] << 8 | ee[Cfg + 2];

    public static int FreqToWord(double f, int b) => (int)Math.Round(f / Unit, MidpointRounding.AwayFromZero) - b * 10;
    public static double WordToFreq(int w, int b) => (b * 10 + w) * Unit;

    static bool NameOkChar(int c) => c is >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39 or 0x20 or 0x5F or 0x2D or 0x2F;

    public static Channel? GetChannel(ReadOnlySpan<byte> ee, int n)
    {
        int a = Ch0 + (n - 1) * 13, b = Base(ee);
        int tw = (ee[a] & 0x3F) << 8 | ee[a + 1], rw = (ee[a + 2] & 0x3F) << 8 | ee[a + 3];
        if (tw == 0x3FFF) return null;
        int txTone = 0;
        if ((ee[a + 5] & 0x80) != 0) for (int i = 0; i < 6; i++) txTone = txTone << 1 | ee[a + 6 + i] >> 7;
        var name = new char[8];
        bool nameOk = true;
        for (int i = 0; i < 8; i++)
        {
            int c = ee[a + 5 + i] & 0x7F;
            name[i] = c >= 32 && c < 127 ? (char)c : '·';
            if (!NameOkChar(c)) nameOk = false;
        }
        return new Channel(n, nameOk, WordToFreq(tw, b), WordToFreq(rw, b), ee[a + 4] & 0x3F, ee[a + 4] >> 6 & 1, ee[a + 4] >> 7,
            txTone, new string(name), ee.Slice(a, 13).ToArray());
    }

    public static void SetChannel(byte[] ee, int n, double rxHz, double txHz, string name = "", int rxTone = 0, int txTone = 0, bool xshift = false, bool selcall = false)
    {
        int b = Base(ee), a = Ch0 + (n - 1) * 13;
        int tw = FreqToWord(txHz, b), rw = FreqToWord(rxHz, b);
        if (tw < 0 || tw > 0x3FFE || rw < 0 || rw > 0x3FFE) throw new ArgumentOutOfRangeException(nameof(rxHz), "frekans taban..taban+40,9 MHz dışında");
        Array.Fill(ee, (byte)0, a, 13);
        ee[a] = (byte)(tw >> 8); ee[a + 1] = (byte)(tw & 0xFF); ee[a + 2] = (byte)(rw >> 8); ee[a + 3] = (byte)(rw & 0xFF);
        ee[a + 4] = (byte)(rxTone & 0x3F | (xshift ? 0x40 : 0) | (selcall ? 0x80 : 0));
        var nm = new string(name.ToUpperInvariant().Select(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '_' or '-' or '/' ? c : ' ').ToArray()).PadRight(8)[..8];
        for (int i = 0; i < 8; i++) ee[a + 5 + i] = (byte)nm[i];
        int tt = txTone & 0x3F;
        if (tt != 0) { ee[a + 5] |= 0x80; for (int i = 0; i < 6; i++) if ((tt >> (5 - i) & 1) != 0) ee[a + 6 + i] |= 0x80; }
    }

    // deneme için, gerçek telsizden değil
    public static byte[] Default()
    {
        var ee = new byte[Size];
        Array.Fill(ee, (byte)0xFF, Ch0, 0x535 - Ch0);
        int b = 136000000 / 25000;
        ee[Cfg + 1] = (byte)(b >> 8); ee[Cfg + 2] = (byte)(b & 0xFF);
        ee[0x014] = 0x08; ee[0x018] = 0x01; ee[0x01E] = 0x20; ee[0x01F] = 0x10; ee[0x023] = 0x10; ee[0x024] = 0x02;
        ee[0x029] = 0x08; ee[0x02A] = 0x04; ee[0x02B] = 0x03; ee[0x02C] = 0x10;
        Array.Fill(ee, (byte)0x80, 0x591, 10); Array.Fill(ee, (byte)0xB0, 0x59B, 10); Array.Fill(ee, (byte)0x10, 0x5A5, 10);
        for (int n = 1; n <= 16; n++) { double f = 156.000e6 + (n - 1) * 25e3; SetChannel(ee, n, f, f, "KANAL " + n.ToString("00")); }
        return FixSums(ee);
    }

    public static int DiffCount(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        int d = 0;
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++) if (a[i] != b[i]) d++;
        return d + Math.Abs(a.Length - b.Length);
    }
}
