using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Studio4000.Core.Eeprom;
using Studio4000.Core.Firmware;
using Studio4000.Core.Protocol;

namespace Studio4000.Tests;

// c# ile js aynı sonucu veriyor mu, ona bakar
public class GoldenTests
{
    static JsonElement G => TestEnv.Golden;
    static Dictionary<int, byte> Orig => HexParser.Parse(File.ReadAllText(TestEnv.OriginalHex));
    static Dictionary<int, byte> Custom => HexParser.Parse(File.ReadAllText(TestEnv.CustomHex));
    static string[] Strs(JsonElement e) => e.EnumerateArray().Select(x => x.GetString()!).ToArray();

    [NodeFact]
    public void HexParse_matches_js()
    {
        var m = Orig;
        Assert.Equal(G.GetProperty("mapCount").GetInt32(), m.Count);
        long s = 0; foreach (var (a, v) in m) s = (s + (long)a * 31 + v) % 1000000007;
        Assert.Equal(G.GetProperty("mapSum").GetInt64(), s);
        Assert.Equal(G.GetProperty("blocks128").GetInt32(), FlashImage.Blocks(m, 128).Count);
        var c = FlashImage.CheckRomChecksum(m);
        Assert.Equal(G.GetProperty("romChecksum").GetProperty("sum").GetInt32(), c.Sum);
        Assert.True(c.Ok);
    }

    [NodeFact]
    public void Header_kimlik_srec_match_js()
    {
        var flat = HexParser.Flatten(Orig);
        var h = RomHeader.Parse(flat[0x10000..0x10080]);
        var gh = G.GetProperty("header");
        Assert.Equal(gh.GetProperty("version").GetString(), h.Version);
        Assert.Equal(gh.GetProperty("date").GetString(), h.Date);
        Assert.Equal(gh.GetProperty("romSum").GetInt32(), h.RomSum);
        Assert.Equal(Strs(gh.GetProperty("texts")), h.Texts);
        Assert.Equal("STANDART VERSIYON", h.Option);
        Assert.Equal(G.GetProperty("kimlik").GetString(), FlashImage.Kimlik(flat));
        Assert.Equal("7633a944", FlashImage.Kimlik(flat));
        Assert.Equal(G.GetProperty("romSum").GetInt32(), FlashImage.RomSum(flat));
        var srec = FlashImage.ToSrec(flat);
        Assert.Equal(G.GetProperty("srecLen").GetInt32(), srec.Length);
        Assert.Equal(G.GetProperty("srecSha").GetString(), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(srec))));
        var back = HexParser.Parse(srec);
        foreach (var (a, v) in Orig) if (a >= 0x2000) Assert.Equal(v, back.TryGetValue(a, out var x) ? x : (byte)0xFF);
    }

    [NodeFact]
    public void CheckImage_matches_js()
    {
        var r = ImageChecker.Check(Orig, Custom);
        var g = G.GetProperty("checkImage");
        Assert.Equal(g.GetProperty("ok").GetBoolean(), r.Ok);
        Assert.Equal(Strs(g.GetProperty("errors")), r.Errors);
        Assert.Equal(Strs(g.GetProperty("notes")), r.Notes);
        Assert.Equal(g.GetProperty("loaderAt").GetInt32(), r.LoaderAt);
        Assert.Equal(g.GetProperty("blocks").GetInt32(), r.Blocks);
        Assert.Equal(g.GetProperty("header").GetProperty("version").GetString(), r.Header!.Version);
    }

    [NodeFact]
    public void DefaultEeprom_and_channels_match_js()
    {
        var ee = EepromImage.Default();
        Assert.Equal(G.GetProperty("defaultEeprom").GetString(), Convert.ToHexStringLower(ee));
        Assert.All(EepromImage.CheckSums(ee), Assert.True);
        var chans = G.GetProperty("channels").EnumerateArray().ToList();
        var sum = EepromSummary.From(ee);
        Assert.Equal(chans.Count, sum.Channels.Count);
        for (int i = 0; i < chans.Count; i++)
        {
            Assert.Equal(chans[i].GetProperty("n").GetInt32(), sum.Channels[i].Number);
            Assert.Equal(chans[i].GetProperty("rx").GetDouble(), sum.Channels[i].Rx);
            Assert.Equal(chans[i].GetProperty("tx").GetDouble(), sum.Channels[i].Tx);
            Assert.Equal(chans[i].GetProperty("name").GetString(), sum.Channels[i].Name);
        }
        Assert.Equal("VHF", sum.Band);
    }

    [NodeFact]
    public void CheckEeprom_matches_js()
    {
        var ee = EepromImage.Default();
        void Same(string key, byte[] input)
        {
            var g = G.GetProperty(key);
            var r = EepromChecker.Check(input, ee);
            Assert.Equal(g.GetProperty("ok").GetBoolean(), r.Ok);
            Assert.Equal(Strs(g.GetProperty("errors")), r.Errors);
            Assert.Equal(Strs(g.GetProperty("warnings")), r.Warnings);
            Assert.Equal(Strs(g.GetProperty("notes")), r.Notes);
            if (g.GetProperty("diff").ValueKind == JsonValueKind.Number) Assert.Equal(g.GetProperty("diff").GetInt32(), r.Diff);
            if (g.GetProperty("ee").ValueKind == JsonValueKind.String && r.Ok) Assert.Equal(g.GetProperty("ee").GetString(), Convert.ToHexStringLower(r.Ee!));
        }
        var bad = (byte[])ee.Clone(); bad[0x100] ^= 0x55; Same("checkBadSum", bad);
        var other = (byte[])ee.Clone(); other[0x58B] ^= 2; EepromImage.FixSums(other); Same("checkOther", other);
        var cal = (byte[])ee.Clone(); cal[0x591] = 0x11; EepromImage.FixSums(cal); Same("checkCal", cal);
    }

    [NodeFact]
    public void P4000_checksums_match_js()
    {
        var x = EepromImage.Default();
        x[0x54C] ^= 1; x[0x610] = 7; x[0x7E3] = 9; x[0x100] ^= 3;
        Assert.Equal(G.GetProperty("p4FixSums").GetString(), Convert.ToHexStringLower(EepromImage.FixSumsP4000(x)));
    }

    [Fact]
    public void Firmware_catalog_from_js_firmware_js()
    {
        var c = FirmwareCatalog.Parse(File.ReadAllText(Path.Combine(TestEnv.SimDir, "firmware.js")));
        Assert.Contains("YA4000S_FREKANS_YATOLYE.HEX", c.Hex.Keys);
        Assert.Equal(8, c.Kimlik.Count);
        Assert.StartsWith("YA4000S_FREKANS_YATOLYE.HEX  ·  AT V0-", c.Label("YA4000S_FREKANS_YATOLYE.HEX"));
        var a = HexParser.Parse(c.Hex["YA4000S_FREKANS_YATOLYE.HEX"]);
        var b = HexParser.Parse(File.ReadAllText(TestEnv.CustomHex));
        Assert.Equal(b.Count, a.Count);
        Assert.All(b, kv => Assert.Equal(kv.Value, a[kv.Key]));
        Assert.Equal("YA4000S.HEX", c.OriginalByKimlik(FlashImage.Kimlik(HexParser.Flatten(HexParser.Parse(File.ReadAllText(TestEnv.OriginalHex))))));
    }

    [NodeFact]
    public void Frame_matches_js()
    {
        var g = G.GetProperty("frame").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        Assert.Equal(g, Framing.Frame([4, 1, 1, 0, 0x10, 3, 0x10, 0x10]));
    }
}
