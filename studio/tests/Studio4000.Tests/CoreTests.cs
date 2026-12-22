using Studio4000.Core.Eeprom;
using Studio4000.Core.Files;
using Studio4000.Core.Firmware;
using Studio4000.Core.Protocol;
using Studio4000.Core.Safety;

namespace Studio4000.Tests;

public class FramingTests
{
    [Fact]
    public void Dle_is_doubled_and_parser_restores_body()
    {
        byte[] body = [4, 7, 1, 0, 0x10, 0x10, 3, 0x16, 0x02];
        var f = Framing.Frame(body);
        Assert.Equal([0x16, 0x10, 0x02], f[..3]);
        Assert.Equal([0x10, 0x03, 0, 0], f[^4..]);
        var got = new List<byte[]>();
        var p = new FrameParser(got.Add);
        foreach (var b in new byte[] { 0xAA, 0x03 }.Concat(f)) p.Push(b);
        Assert.Single(got);
        Assert.Equal(body, got[0]);
    }
}

public class HexTests
{
    [Fact]
    public void Intel_hex_with_extended_address()
    {
        var m = HexParser.Parse(":020000040001F9\n:0400100001020304E2\n:00000001FF\n");
        Assert.Equal(4, m.Count);
        Assert.Equal(1, m[0x10010]); Assert.Equal(4, m[0x10013]);
    }

    [Fact]
    public void Broken_line_reports_line_number()
    {
        var e = Assert.Throws<FormatException>(() => HexParser.Parse("S00A000062617474657279FA\nS214ZZ"));
        Assert.Contains("2. satır", e.Message);
    }

    [Fact]
    public void Image_without_loader_or_vector_is_rejected_and_checksum_fixed()
    {
        var orig = HexParser.Parse(File.ReadAllText(TestEnv.OriginalHex));
        var noVec = new Dictionary<int, byte>(orig); noVec.Remove(0xFFFE);
        Assert.Contains("reset vektörü (0xFFFE) yok", ImageChecker.Check(noVec, orig).Errors);
        var noLoader = new Dictionary<int, byte>(orig); noLoader[ImageChecker.LoaderLo + 5] ^= 0xFF;
        Assert.Contains(ImageChecker.Check(noLoader, orig).Errors, e => e.StartsWith("seri yükleyici bulunamadı"));
        var changed = new Dictionary<int, byte>(orig); changed[0x3000] = (byte)(changed[0x3000] + 8);
        var r = ImageChecker.Check(changed, orig);
        Assert.True(r.Ok);
        Assert.Contains(r.Notes, n => n.StartsWith("ROM sağlama toplamı düzeltildi"));
        Assert.True(FlashImage.CheckRomChecksum(r.Image).Ok);
        Assert.False(FlashImage.CheckRomChecksum(changed).Ok);
    }
}

public class EepromTests
{
    [Fact]
    public void Wrong_size_and_empty_are_rejected()
    {
        Assert.False(EepromChecker.Check(new byte[100], null).Ok);
        var ff = new byte[2048]; Array.Fill(ff, (byte)0xFF);
        Assert.Contains("dosya boş (tamamı FF)", EepromChecker.Check(ff, null).Errors);
    }

    [Fact]
    public void Channel_roundtrip_with_tones()
    {
        var ee = EepromImage.Default();
        EepromImage.SetChannel(ee, 3, 145.600e6, 145.000e6, "geri yük", rxTone: 9, txTone: 12);
        var c = EepromImage.GetChannel(ee, 3)!;
        Assert.Equal(145.600e6, c.Rx); Assert.Equal(145.000e6, c.Tx);
        Assert.Equal("GERI Y K", c.Name);
        Assert.Equal(9, c.RxTone); Assert.Equal(12, c.TxTone);
    }
}

public class SafeFileTests
{
    [Fact]
    public void Writes_and_verifies_atomically()
    {
        var dir = Path.Combine(Path.GetTempPath(), "4000studio-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new BackupStore(dir);
            var p = store.Save("a.bin", [1, 2, 3]);
            Assert.Equal([1, 2, 3], File.ReadAllBytes(p));
            store.Save("a.bin", [9]);
            Assert.Equal([9], File.ReadAllBytes(p));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}

// kilitler düzgün kapanıp açılıyor mu
public class LoaderGateTests
{
    [Fact]
    public void Firmware_write_needs_saved_eeprom_backup_and_all_confirmations()
    {
        var g = new LoaderGate { ImageOk = true };
        Assert.False(g.CanWriteFirmware);
        Assert.StartsWith("Yüklemek için: önce bağlanın", g.FwHint);
        g.Connected = true; g.EepromRead = true;
        Assert.False(g.FwGateOpen);
        Assert.Equal("Önce EEPROM yedeğini bilgisayarınıza kaydedin.", g.FwHint);
        g.EepromBackupSaved = true;
        Assert.True(g.FwGateOpen);
        Assert.True(g.FwNoFlashWarningVisible);
        g.FwPowerConfirmed = g.FwBackupsConfirmed = g.FwRiskAccepted = true;
        Assert.False(g.CanWriteFirmware);
        g.FwNoFlashAccepted = true;
        Assert.True(g.CanWriteFirmware);
        g.ImageFamilyWarning = true;
        Assert.False(g.CanWriteFirmware);
        Assert.Equal("Ürün ailesi uyarısını onaylayın.", g.FwHint);
        g.FwFamilyAccepted = true;
        Assert.True(g.CanWriteFirmware);
        g.Busy = true;
        Assert.False(g.CanWriteFirmware);
    }

    [Fact]
    public void Pending_eeprom_changes_lock_flash_and_firmware_steps()
    {
        var g = new LoaderGate { Connected = true, EepromRead = true, EepromBackupSaved = true, HasWorkCopy = true, WorkCheckOk = true, WorkDiff = 0 };
        Assert.True(g.CanReadFlash); Assert.True(g.FwGateOpen); Assert.False(g.EeWriteSectionVisible);
        g.WorkDiff = 1;
        Assert.False(g.CanReadFlash); Assert.True(g.FlashStepLocked); Assert.False(g.FwGateOpen);
        Assert.Equal(LoaderGate.KilitMesaji, g.FwHint);
        Assert.True(g.EeWriteSectionVisible);
        Assert.False(g.CanWriteEeprom);
        g.EeRiskAccepted = true;
        Assert.True(g.CanWriteEeprom);
        g.WorkHasWarnings = true;
        Assert.False(g.CanWriteEeprom);
        g.EeWarningsAccepted = true;
        Assert.True(g.CanWriteEeprom);
        g.Recovery = true;
        Assert.True(g.FwGateOpen);
    }

    [Fact]
    public void Eeprom_write_refused_when_check_fails()
    {
        var g = new LoaderGate { Connected = true, EepromRead = true, EepromBackupSaved = true, HasWorkCopy = true, WorkCheckOk = false, WorkDiff = 5, EeRiskAccepted = true };
        Assert.False(g.CanWriteEeprom);
        Assert.Equal("Yazılamaz (sebebi yukarıda kırmızıyla yazıyor).", g.EeWriteHint);
    }

    [Fact]
    public void Version_compare()
    {
        Assert.Equal(1, VersionNumber.Compare("AT V0-33", "AT V0-16"));
        Assert.Equal(-1, VersionNumber.Compare("AT V0-2", "AT V0-16"));
        Assert.Equal(0, VersionNumber.Compare("AT V0-33", "AT V0-33"));
        Assert.Null(VersionNumber.Compare("AT V0-33", "AS V2-3"));
    }
}

