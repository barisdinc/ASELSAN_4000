using System.Text.RegularExpressions;

namespace Studio4000.Core.Safety;

// yazma ne zaman açılır, hepsi burada. kurallar yukle.html'deki gibi
public sealed class LoaderGate
{
    public const string KilitMesaji = "EEPROM ayarlarında değişiklik yaptınız, bunları cihaza yazdırdıktan sonra diğer adımlara devam edebilirsiniz.";

    public bool Connected { get; set; }
    public bool Busy { get; set; }
    public bool EepromRead { get; set; }
    public bool EepromBackupSaved { get; set; }
    public bool FlashRead { get; set; }
    public bool FlashBackupSaved { get; set; }

    public bool HasWorkCopy { get; set; }
    public bool? WorkCheckOk { get; set; }
    public int? WorkDiff { get; set; }
    public bool WorkHasWarnings { get; set; }
    public bool EeRiskAccepted { get; set; }
    public bool EeWarningsAccepted { get; set; }

    public bool ImageOk { get; set; }
    public bool ImageFamilyWarning { get; set; }
    public bool Recovery { get; set; }
    public bool FwPowerConfirmed { get; set; }
    public bool FwBackupsConfirmed { get; set; }
    public bool FwFamilyAccepted { get; set; }
    public bool FwNoFlashAccepted { get; set; }
    public bool FwRiskAccepted { get; set; }

    public bool PendingEepromChanges => WorkDiff is > 0;

    public bool CanConnect => !Connected && !Busy;
    public bool CanDisconnect => Connected && !Busy;
    public bool CanReadEeprom => Connected && !Busy;
    public bool CanReadFlash => Connected && !Busy && !PendingEepromChanges;
    public bool FlashStepLocked => PendingEepromChanges && !Busy;

    public bool EeWriteSectionVisible => HasWorkCopy && !(WorkCheckOk == true && WorkDiff == 0);
    public bool EeWarningsRowVisible => WorkCheckOk == true && WorkHasWarnings;

    public bool CanWriteEeprom =>
        Connected && WorkCheckOk == true && WorkDiff is > 0 && EepromBackupSaved && EeRiskAccepted && (!EeWarningsRowVisible || EeWarningsAccepted) && !Busy;

    public string EeWriteHint =>
        !Connected ? "Yazmak için: önce bağlanın ve telsizin EEPROM'unu okuyun."
        : !EepromRead ? "Önce telsizin EEPROM'unu okuyun (EEPROM yedeği adımı)."
        : !EepromBackupSaved ? "Önce EEPROM yedeğini bilgisayarınıza kaydedin."
        : WorkCheckOk != true ? "Yazılamaz (sebebi yukarıda kırmızıyla yazıyor)."
        : !EeRiskAccepted ? "Onay kutusunu işaretleyin."
        : EeWarningsRowVisible && !EeWarningsAccepted ? "Uyarıları onaylayın." : "";

    public bool FwGateOpen => Connected && (Recovery || !PendingEepromChanges && EepromRead && EepromBackupSaved);
    bool FlashDone => FlashRead && FlashBackupSaved;
    bool FlashOk => Recovery || FlashDone || FwNoFlashAccepted;
    public bool FwNoFlashWarningVisible => !(Recovery || FlashDone);
    public bool FwFlashBackupMentioned => FlashDone;

    public bool CanWriteFirmware =>
        FwGateOpen && ImageOk && FwPowerConfirmed && FwBackupsConfirmed && FwRiskAccepted && FlashOk && (!ImageFamilyWarning || FwFamilyAccepted) && !Busy;

    public string FwHint =>
        !Connected ? "Yüklemek için: önce bağlanın ve EEPROM yedeğini alın. Flash yedeği önerilir."
        : !FwGateOpen ? (PendingEepromChanges ? KilitMesaji : EepromRead ? "Önce EEPROM yedeğini bilgisayarınıza kaydedin." : "Önce EEPROM yedeğini alın.")
        : !ImageOk ? "Geçerli bir firmware seçin (dosya denetimden geçmedi, sebebi yukarıda kırmızıyla yazıyor)."
        : !(FwPowerConfirmed && FwBackupsConfirmed && FwRiskAccepted && FlashOk) ? "Onay kutularını işaretleyin."
        : ImageFamilyWarning && !FwFamilyAccepted ? "Ürün ailesi uyarısını onaylayın." : "";
}

public static partial class VersionNumber
{
    public sealed record Info(string Prefix, int No, string Name);

    [GeneratedRegex(@"^(\S\S) V(\d+)-(\d+)$")]
    private static partial Regex Rx();

    public static Info? Parse(string? v)
    {
        var m = Rx().Match(v ?? "");
        return m.Success ? new Info(m.Groups[1].Value, int.Parse(m.Groups[2].Value) * 1000 + int.Parse(m.Groups[3].Value), m.Groups[2].Value + "-" + m.Groups[3].Value) : null;
    }

    public static int? Compare(string fileVersion, string? radioVersion)
    {
        var sec = Parse(fileVersion); var tel = Parse(radioVersion);
        if (sec == null || tel == null || sec.Prefix != tel.Prefix) return null;
        return sec.No == tel.No ? 0 : tel.No < sec.No ? 1 : -1;
    }
}
