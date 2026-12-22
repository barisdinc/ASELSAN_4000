using Studio4000.Core.Eeprom;
using Studio4000.Core.Firmware;
using Studio4000.Core.Protocol;
using Xunit.Abstractions;

namespace Studio4000.Tests;

// simülatördeki telsizle baştan sona. gerçek telsiz değil yani
public class EndToEndTests(ITestOutputHelper output)
{
    RadioClient Client(IRadioPort p) => new(p, s => output.WriteLine(s));

    [NodeFact]
    public async Task Connect_header_eeprom_backup_and_nothing_written()
    {
        await using var port = await NodeSimPort.StartAsync(TestEnv.OriginalHex);
        var eeBefore = await port.EepromAsync();
        var c = Client(port);
        await c.ConnectAsync();
        Assert.True(await c.PingAsync());
        var h = await c.ReadHeaderAsync();
        Assert.Equal("AS V2-3", h.Version);
        Assert.Equal("23.11.1999", h.Date);
        Assert.Contains(h.Texts, t => t.Contains("SERISI TELSIZ"));
        var ee = await c.ReadEepromAsync();
        Assert.Equal(eeBefore, ee);
        Assert.Equal(eeBefore, await port.EepromAsync());
    }

    [NodeFact]
    public async Task Flash_backup_equals_radio_and_is_identified()
    {
        await using var port = await NodeSimPort.StartAsync(TestEnv.CustomHex);
        var c = Client(port);
        await c.ConnectAsync();
        var h = await c.ReadHeaderAsync();
        Assert.Matches(@"^AT V\d-\d+$", h.Version);
        var img = await c.ReadFlashAsync();
        var real = await port.FlashAsync();
        Assert.Equal(real[0x2000..], img[0x2000..]);
        Assert.Equal(h.RomSum, FlashImage.RomSum(img));
        var known = new Dictionary<string, Dictionary<int, byte>> { ["YA4000S_FREKANS_YATOLYE.HEX"] = HexParser.Parse(File.ReadAllText(TestEnv.CustomHex)) };
        var id = FlashImage.Identify(img, known);
        Assert.Equal(0, id[0].Diff + id[0].Extra);
    }

    [NodeFact]
    public async Task Lossy_line_still_reads_correctly()
    {
        await using var port = await NodeSimPort.StartAsync(TestEnv.OriginalHex);
        var c = Client(port);
        await c.ConnectAsync();
        port.DropEvery = 7;
        var ee = await c.ReadEepromAsync();
        port.DropEvery = 0;
        Assert.True(port.Dropped > 0);
        Assert.Equal(await port.EepromAsync(), ee);
    }

    [NodeFact]
    public async Task No_radio_gives_clear_error()
    {
        await using var port = new SilentPort();
        var e = await Assert.ThrowsAsync<RadioException>(() => Client(port).ConnectAsync());
        Assert.StartsWith("telsiz cevap vermiyor", e.Message);
    }

    [NodeFact]
    public async Task Eeprom_write_only_changed_pages_then_radio_boots_with_new_channel()
    {
        await using var port = await NodeSimPort.StartAsync(TestEnv.OriginalHex);
        var c = Client(port);
        await c.ConnectAsync();
        var cur = await c.ReadEepromAsync();
        var f = (byte[])cur.Clone();
        EepromImage.SetChannel(f, 1, 145.6e6, 145.7e6, "GERI YUK");
        f[0x018] |= 0x80;
        var chk = EepromChecker.Check(f, cur);
        Assert.True(chk.Ok);
        Assert.Contains(chk.Notes, n => n.StartsWith("sağlama toplamı tutmayan blok düzeltildi"));
        int pages = await c.WriteEepromAsync(chk.Ee!, cur);
        Assert.InRange(pages, 1, 6);
        Assert.Equal(chk.Ee, await port.EepromAsync());
        await port.SleepAsync(9000);
        await c.ConnectAsync();
        var now = await c.ReadEepromAsync();
        Assert.Equal("GERI YUK", EepromImage.GetChannel(now, 1)!.Name);
    }

    [NodeFact]
    public async Task Firmware_update_through_radio_loader_then_new_firmware_boots()
    {
        await using var port = await NodeSimPort.StartAsync(TestEnv.OriginalHex);
        var eeBefore = await port.EepromAsync();
        var c = Client(port);
        await c.ConnectAsync();
        var file = HexParser.Parse(File.ReadAllText(TestEnv.CustomHex));
        var chk = ImageChecker.Check(file, HexParser.Parse(File.ReadAllText(TestEnv.OriginalHex)));
        Assert.True(chk.Ok, string.Join("; ", chk.Errors));
        var phases = new List<string>();
        await c.WriteFirmwareAsync(chk.Image, phases.Add);
        Assert.Equal(["silme", "yazma", "doğrulama", "reset"], phases);
        var fl = await port.FlashAsync();
        int bad = 0; for (int a = 0x2000; a < 0x20000; a++) if (fl[a] != (chk.Image.TryGetValue(a, out var v) ? v : 0xFF)) bad++;
        Assert.Equal(0, bad);
        Assert.Equal(eeBefore, await port.EepromAsync());
        await port.SleepAsync(12000);
        await c.ConnectAsync();
        var h = await c.ReadHeaderAsync();
        Assert.Equal(chk.Header!.RomSum, h.RomSum);
        Assert.Equal("AT", h.Version[..2]);
    }

    sealed class SilentPort : SimulatorPortBase
    {
        double _t;
        public override string DisplayName => "sessiz";
        protected override Task<(string, double)> IoAsync(string w, int ms, bool stop) { _t += ms; return Task.FromResult(("", _t)); }
    }
}
