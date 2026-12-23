using System.Globalization;

namespace Studio4000.Core.Eeprom;

public sealed class EepromCheckResult
{
    public bool Ok => Errors.Count == 0;
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    public List<string> Notes { get; } = [];
    public byte[]? Ee { get; init; }
    public int? Diff { get; set; }
}

public static class EepromChecker
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static EepromCheckResult Check(byte[]? ee, byte[]? cur)
    {
        if (ee == null || ee.Length != EepromImage.Size)
        {
            var bad = new EepromCheckResult();
            bad.Errors.Add($"dosya 2048 bayt olmalı (24C16 EEPROM yedeği); bu dosya {ee?.Length ?? 0} bayt");
            return bad;
        }
        var img = (byte[])ee.Clone();
        var r = new EepromCheckResult { Ee = img };
        if (img.All(x => x == 0xFF) || img.All(x => x == 0)) r.Errors.Add("dosya boş (tamamı " + (img[0] != 0 ? "FF" : "00") + ")");
        // kart tipi tutmazsa "ERR HW" deyip kapanıyor telsiz
        if (cur != null && ((img[0x58B] ^ cur[0x58B]) & 2) != 0)
            r.Errors.Add($"donanım tipi farklı (EE 0x58B bit 1: dosyada {img[0x58B] >> 1 & 1}, telsizde {cur[0x58B] >> 1 & 1}). Bu yedek başka tip bir telsizden; yüklenirse telsiz açılışta \"ERR HW\" / \"ARZ DN\" verip kapanır");
        if (r.Errors.Count == 0)
        {
            var sums = EepromImage.CheckSums(img);
            if (!sums.All(x => x))
            {
                EepromImage.FixSums(img);
                var names = EepromImage.Sums.Where((b, i) => !sums[i]).Select(b => "0x" + b.Addr.ToString("x3"));
                r.Notes.Add("sağlama toplamı tutmayan blok düzeltildi (" + string.Join(", ", names) + "); yoksa telsiz \"ARZ PRG\" verirdi");
            }
            if (cur != null)
            {
                int calDiff = 0;
                for (int a = 0x578; a < 0x5BD; a++) if (img[a] != cur[a]) calDiff++;
                if (calDiff > 0) r.Warnings.Add($"kalibrasyon bloğu (0x578–0x5BC) telsizdekinden {calDiff} baytta farklı: yedek başka bir telsize ait olabilir; güç, frekans ve bant ayarları değişir");
                if (EepromImage.Base(img) != EepromImage.Base(cur))
                    r.Warnings.Add("bant tabanı farklı: dosyada " + (EepromImage.Base(img) * 0.025).ToString("F3", Inv) + " MHz, telsizde " + (EepromImage.Base(cur) * 0.025).ToString("F3", Inv) + " MHz");
            }
        }
        if (cur != null && cur.Length == EepromImage.Size) r.Diff = EepromImage.DiffCount(img, cur);
        return r;
    }
}

public sealed record EepromSummary(bool[] Sums, double BaseHz, string Band, string Reference, string Language, bool AltMenu, bool Keypad, string Password, IReadOnlyList<Channel> Channels)
{
    public bool SumsOk => Sums.All(x => x);

    public static EepromSummary From(byte[] ee)
    {
        double b = EepromImage.Base(ee) * 25e3;
        var pw = ee.AsSpan(0x54E, 4).ToArray();
        string pwTxt = pw.All(x => x == 0xFF) ? "yok" : pw.All(x => x <= 9) ? "var: " + string.Concat(pw) : "tanımsız içerik (" + string.Join(" ", pw.Select(x => x.ToString("x2"))) + ")";
        var chans = new List<Channel>();
        for (int n = 1; n <= 99; n++) { var c = EepromImage.GetChannel(ee, n); if (c != null) chans.Add(c); }
        return new EepromSummary(EepromImage.CheckSums(ee), b, b < 250e6 ? "VHF" : "UHF", ee[0x58F] != 0 ? "13,0 MHz" : "12,8 MHz",
            (ee[0x018] & 0x80) != 0 ? "Türkçe" : "İngilizce", (ee[0x018] & 0x20) != 0, (ee[0x014] & 0x08) != 0, pwTxt, chans);
    }
}
