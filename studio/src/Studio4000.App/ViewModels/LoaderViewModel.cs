using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Studio4000.App.Mvvm;
using Studio4000.App.Services;
using Studio4000.Core.Eeprom;
using Studio4000.Core.Files;
using Studio4000.Core.Firmware;
using Studio4000.Core.Protocol;
using Studio4000.Core.Safety;

namespace Studio4000.App.ViewModels;

public interface IP4000Bridge
{
    Task ShowAsync(byte[]? work);
    Task<byte[]> ToP40Async(byte[] ee);
    Task<int> P40BaseAsync(byte[] raw);
    Task<(byte[] Ee, string[] Warnings)> FromP40Async(byte[] raw, byte[] baseEe, bool setBase);
    Task<byte[]> TargetAsync(byte[] work, byte[] eeData);
    Task<byte[]> DefaultEepromAsync();
    Task<(int Min, int Max)?> BandRangeAsync(byte[] ee);
    Task<(byte[] Ee, int Count)> RebaseAsync(byte[] ee, int newBase);
}

public sealed class StepItem(int no, string title) : ObservableObject
{
    string _sub = ""; bool _done, _locked;
    public int No { get; } = no;
    public string Title { get; } = title;
    public string Sub { get => _sub; set => Set(ref _sub, value); }
    public bool Done { get => _done; set { if (Set(ref _done, value)) { OnPropertyChanged(nameof(Glyph)); OnPropertyChanged(nameof(GlyphIsIcon)); } } }
    public bool Locked { get => _locked; set { if (Set(ref _locked, value)) { OnPropertyChanged(nameof(Glyph)); OnPropertyChanged(nameof(GlyphIsIcon)); } } }
    public string Glyph => _locked ? "" : _done ? "" : No.ToString();
    public bool GlyphIsIcon => _locked || _done;
}

public sealed record ChannelRow(string No, string Rx, string Tx, string Name, string Tones);
public sealed record FwOption(string Key, string Label, string Text) { public override string ToString() => Label; }

public sealed class LoaderViewModel : ObservableObject
{
    readonly MainViewModel _main;
    readonly LoaderGate _g = new();
    readonly StringBuilder _log = new();
    public FirmwareCatalog Catalog { get; }
    // seri yükleyici bloğu buna bakarak aranıyor
    readonly Dictionary<int, byte>? _ref;
    readonly Dictionary<string, Dictionary<int, byte>> _known = [];

    IRadioPort? _port;
    RadioClient? _client;
    RomHeader? _header;

    public IP4000Bridge? P4 { get; set; }

    public event Action<string>? Reveal;

    public LoaderViewModel(MainViewModel main)
    {
        _main = main;
        Catalog = FirmwareCatalog.Parse(WebHost.ResourceText("firmware.js"));
        foreach (var (k, v) in Catalog.Hex) { try { _known[k] = HexParser.Parse(v); } catch { } }
        _ref = _known.Values.FirstOrDefault();
        Steps = [new(1, "Bağlantı"), new(2, "EEPROM yedeği"), new(3, "EEPROM düzenle ve yaz"), new(4, "Flash yedeği"), new(5, "Firmware yükle")];
        SimFirmwares = Catalog.Hex.Keys.ToList();
        _simFw = SimFirmwares.FirstOrDefault();
        foreach (var k in Catalog.Hex.Keys) FwOptions.Add(new FwOption(k, Catalog.Label(k), Catalog.Hex[k]));
        RefreshPorts();
        main.ExpertModeChanged += _ => OnPropertyChanged(nameof(Expert));
        ThemeService.Changed += _ => OnPropertyChanged(nameof(LinkBrush));

        RefreshPortsCmd = new RelayCommand(RefreshPorts, () => !IsConnected && !IsBusy);
        ConnectCmd = new RelayCommand(() => _ = Connect(), () => _g.CanConnect && (ModeSim ? SelectedSimFirmware != null : SelectedPort != null));
        DisconnectCmd = new RelayCommand(() => _ = Disconnect(), () => _g.CanDisconnect);
        ReadEepromCmd = new RelayCommand(() => _ = ReadEeprom(), () => _g.CanReadEeprom);
        SaveEeAsCmd = new RelayCommand(SaveEeAs, () => _eeData != null);
        OpenBackupFolderCmd = new RelayCommand(() => Dialogs.OpenFolder(BackupFolder));
        OpenP40Cmd = new RelayCommand(() => _ = OpenP40(), () => !IsBusy && P4 != null);
        OpenBinCmd = new RelayCommand(() => _ = OpenBin(), () => !IsBusy);
        SaveWorkP40Cmd = new RelayCommand(() => _ = SaveWorkP40(), () => _work != null && P4 != null);
        SaveWorkBinCmd = new RelayCommand(SaveWorkBin, () => _work != null);
        ChangeBandCmd = new RelayCommand(() => _ = ChangeBand(), () => CanChangeBand && !IsBusy);
        UndoCmd = new RelayCommand(() => _ = Undo(), () => (_work != null && (WorkDiff > 0 || _check?.Diff > 0)) && !IsBusy);
        WriteEepromCmd = new RelayCommand(() => _ = WriteEeprom(), () => _g.CanWriteEeprom);
        ReadFlashCmd = new RelayCommand(() => _ = ReadFlash(), () => _g.CanReadFlash);
        SaveFlashAsCmd = new RelayCommand(SaveFlashAs, () => _flashImg != null);
        OpenFwFileCmd = new RelayCommand(OpenFwFile, () => !IsBusy);
        WriteFirmwareCmd = new RelayCommand(() => _ = WriteFirmware(), () => _g.CanWriteFirmware);
        ClearLogCmd = new RelayCommand(() => { _log.Clear(); OnPropertyChanged(nameof(LogText)); });
        CopyLogCmd = new RelayCommand(() => { try { Clipboard.SetText(_log.ToString()); } catch { } });
        GoStepCmd = new RelayCommand(p => { if (p is int i) StepIndex = i; else if (int.TryParse(p as string, out var j)) StepIndex = j; });
        ShowNotesCmd = new RelayCommand(() => Views.NotesWindow.ShowFor(Owner));
        ShowFileCmd = new RelayCommand(p => { if (p is string s && File.Exists(s)) Dialogs.ShowInFolder(s); });

        SelectedFw = FwOptions.FirstOrDefault(o => o.Key == "YA4000S_FREKANS_YATOLYE.HEX") ?? FwOptions.FirstOrDefault();
        Refresh();
    }

    static Window? Owner => Application.Current?.MainWindow;
    public bool Expert => _main.ExpertMode;

    // komutlar
    public ICommand RefreshPortsCmd { get; }
    public ICommand ConnectCmd { get; }
    public ICommand DisconnectCmd { get; }
    public ICommand ReadEepromCmd { get; }
    public ICommand SaveEeAsCmd { get; }
    public ICommand OpenBackupFolderCmd { get; }
    public ICommand OpenP40Cmd { get; }
    public ICommand OpenBinCmd { get; }
    public ICommand SaveWorkP40Cmd { get; }
    public ICommand SaveWorkBinCmd { get; }
    public ICommand ChangeBandCmd { get; }
    public ICommand UndoCmd { get; }
    public ICommand WriteEepromCmd { get; }
    public ICommand ReadFlashCmd { get; }
    public ICommand SaveFlashAsCmd { get; }
    public ICommand OpenFwFileCmd { get; }
    public ICommand WriteFirmwareCmd { get; }
    public ICommand ClearLogCmd { get; }
    public ICommand CopyLogCmd { get; }
    public ICommand GoStepCmd { get; }
    public ICommand ShowNotesCmd { get; }
    public ICommand ShowFileCmd { get; }

    // adımlar
    public ObservableCollection<StepItem> Steps { get; }
    int _step;
    public int StepIndex { get => _step; set { if (Set(ref _step, Math.Clamp(value, 0, 4))) OnPropertyChanged(nameof(StepTitle)); } }
    public string StepTitle => Steps[_step].Title;

    // genel durum
    bool _busy;
    public bool IsBusy { get => _busy; private set { _busy = value; _g.Busy = value; Refresh(); } }
    public bool IsWritingFirmware { get; private set; }
    public bool IsConnected => _client != null;
    public bool IsSimLink => _port?.IsSimulator == true;
    public string LinkText => _port == null ? "" : (_port.IsSimulator ? "SİMÜLATÖR · " : "GERÇEK TELSİZ · ") + _port.DisplayName;
    public Brush LinkBrush => (Brush)(Application.Current.TryFindResource(IsSimLink ? "Sim" : "Real") ?? Brushes.Orange);
    public string BackupFolder => IsSimLink || ModeSim ? Path.Combine(App.Settings.BackupFolder, "Simülatör") : App.Settings.BackupFolder;

    string _connStatus = "Bağlı değil"; string _connKind = "";
    public string ConnStatus { get => _connStatus; set => Set(ref _connStatus, value); }
    public string ConnKind { get => _connKind; set => Set(ref _connKind, value); }

    // bağlantı
    bool _modeSim;
    public bool ModeSim { get => _modeSim; set { if (Set(ref _modeSim, value)) { OnPropertyChanged(nameof(ModeReal)); OnPropertyChanged(nameof(BackupFolder)); } } }
    public bool ModeReal { get => !_modeSim; set => ModeSim = !value; }
    public ObservableCollection<string> Ports { get; } = [];
    string? _selPort;
    public string? SelectedPort { get => _selPort; set => Set(ref _selPort, value); }
    public List<string> SimFirmwares { get; }
    string? _simFw;
    public string? SelectedSimFirmware { get => _simFw; set => Set(ref _simFw, value); }
    public string NoPortsText => Ports.Count == 0 ? "COM port bulunamadı. USB-RS232 dönüştürücüyü takın (sürücüsü yüklü olmalı) ve Yenile'ye basın." : "";

    void RefreshPorts()
    {
        var cur = SelectedPort ?? App.Settings.LastPort;
        Ports.Clear();
        foreach (var p in SerialRadioPort.AvailablePorts()) Ports.Add(p);
        SelectedPort = Ports.Contains(cur ?? "") ? cur : Ports.FirstOrDefault();
        OnPropertyChanged(nameof(NoPortsText));
    }

    public string HeaderVersion => _header?.Version ?? "";
    public string HeaderDate => _header?.Date ?? "";
    public string HeaderOption => _header?.Option ?? "";
    public string HeaderRomSum => _header == null ? "" : "0x" + _header.RomSum.ToString("X4");
    public string HeaderTexts => _header == null ? "" : string.Join(" · ", _header.Texts);
    public bool HasHeader => _header != null;

    async Task Connect() => await Run(async () =>
    {
        if (ModeSim)
        {
            ConnStatus = "Simülatör açılıyor…"; ConnKind = "";
            var hwnd = new System.Windows.Interop.WindowInteropHelper(Owner!).Handle;
            var boot = new Progress<double>(f => ConnStatus = $"Simülatör telsizi açılıyor… %{f * 100:0}");
            _port = await WebViewSimPort.StartAsync(hwnd, Application.Current.Dispatcher, SelectedSimFirmware!, null, boot);
            Log("simülatör: " + SelectedSimFirmware + " (varsayılan EEPROM)");
        }
        else
        {
            ConnStatus = SelectedPort + " açılıyor…"; ConnKind = "";
            _port = SerialRadioPort.Open(SelectedPort!, 9600, App.Settings.SerialDtrRts);
            App.Settings.LastPort = SelectedPort; App.Settings.Save();
            Log($"seri port açıldı ({SelectedPort}, 9600 8N1)");
        }
        ConnStatus = "Telsize bağlanılıyor…";
        var c = new RadioClient(_port, LogFromAnyThread);
        try { await c.ConnectAsync(); }
        catch { await _port.DisposeAsync(); _port = null; throw; }
        _client = c;
        ConnStatus = "Bağlı"; ConnKind = "ok";
        _header = await c.ReadHeaderAsync();
        Log($"yazılım: {_header.Version}, {_header.Date}, {_header.Option}");
        if (_lastSel != null) LoadImage(_lastSel.Value.Name, _lastSel.Value.Text);
        _main.Status = (IsSimLink ? "Simülatöre" : "Gerçek telsize") + " bağlandı: " + _header.Version;
    });

    async Task Disconnect() => await Run(async () =>
    {
        await DisconnectQuietAsync();
        ConnStatus = "Bağlı değil"; ConnKind = "";
        Log("bağlantı kesildi");
        _main.Status = "Bağlantı kesildi";
    });

    // araya başka telsiz takılabilir, eski yedeği saymıyoruz o yüzden
    public async Task DisconnectQuietAsync()
    {
        var p = _port;
        _port = null; _client = null; _header = null;
        if (p != null) { try { await p.DisposeAsync(); } catch { } }
        _eeData = null; _eeSum = null; Channels.Clear();
        _g.EepromRead = _g.EepromBackupSaved = false;
        _flashImg = null; _g.FlashRead = _g.FlashBackupSaved = false;
        await Recheck();
    }

    // EEPROM yedeği
    byte[]? _eeData;
    EepromSummary? _eeSum;
    string? _eeBackupPath, _eeP40Path;
    double _eeProg; string _eeProgText = "";
    public double EeProgress { get => _eeProg; set => Set(ref _eeProg, value); }
    public string EeProgressText { get => _eeProgText; set => Set(ref _eeProgText, value); }
    public bool HasEeprom => _eeData != null;
    public string? EeBackupPath { get => _eeBackupPath; set { Set(ref _eeBackupPath, value); OnPropertyChanged(nameof(EeBackupText)); } }
    public string? EeP40Path { get => _eeP40Path; set => Set(ref _eeP40Path, value); }
    public string EeBackupText => _g.EepromBackupSaved ? "✓ Yedek bilgisayarınıza kaydedildi ve doğrulandı: " + EeBackupPath
        : _eeData != null ? "⚠ YEDEK HENÜZ BİLGİSAYARINIZDA DEĞİL: \"Farklı kaydet\" ile .bin dosyasını kaydedin. Telsize yazma ancak bundan sonra açılır." : "";
    public bool EeBackupOk => _g.EepromBackupSaved;
    public ObservableCollection<ChannelRow> Channels { get; } = [];
    public string EeSums => _eeSum == null ? "" : string.Join("\n", _eeSum.Sums.Select((ok, i) => (ok ? "✓ " : "✗ ") + EepromImage.Sums[i].Name));
    public bool EeSumsOk => _eeSum?.SumsOk ?? true;
    public string EeBand => _eeSum == null ? "" : (_eeSum.BaseHz / 1e6).ToString("F3", CultureInfo.GetCultureInfo("tr-TR")) + " MHz (" + _eeSum.Band + ")";
    public string EeRef => _eeSum?.Reference ?? "";
    public string EeLanguage => _eeSum?.Language ?? "";
    public string EeAltMenu => _eeSum == null ? "" : (_eeSum.AltMenu ? "açık" : "kapalı") + "  (EE 0x018 bit 5)";
    public string EeKeypad => _eeSum == null ? "" : (_eeSum.Keypad ? "açık" : "kapalı") + "  (EE 0x014 bit 3)";
    public string EePassword => _eeSum?.Password ?? "";
    public string EeChannelCount => _eeSum?.Channels.Count.ToString() ?? "";

    async Task ReadEeprom() => await Run(async () =>
    {
        EeProgress = 0; var sw = Stopwatch.StartNew();
        Log("EEPROM okunuyor");
        var ee = await _client!.ReadEepromAsync(Prog(v => EeProgress = v, t => EeProgressText = t, sw));
        Log($"EEPROM okundu ({ee.Length} bayt, {sw.Elapsed.TotalSeconds:F1} s)");
        _eeData = ee;
        _g.EepromRead = true; _g.EepromBackupSaved = false;
        EeBackupPath = null; EeP40Path = null;
        var stamp = SafeFile.Stamp();
        try
        {
            EeBackupPath = new BackupStore(BackupFolder).Save($"aselsan_eeprom_{stamp}.bin", ee);
            _g.EepromBackupSaved = true;
            Log("EEPROM yedeği kaydedildi: " + EeBackupPath);
        }
        catch (Exception e) { Log("EEPROM yedeği otomatik kaydedilemedi: " + e.Message + " → \"Farklı kaydet\" ile kaydedin"); }
        if (P4 != null)
        {
            try { EeP40Path = new BackupStore(BackupFolder).Save($"aselsan_{stamp}.p40", await P4.ToP40Async(ee)); }
            catch (Exception e) { Log(".p40 kütüğü kaydedilemedi: " + e.Message); }
        }
        await ShowEeprom(ee);
    });

    async Task ShowEeprom(byte[] ee)
    {
        _eeSum = EepromSummary.From(ee);
        Channels.Clear();
        var tr = CultureInfo.InvariantCulture;
        foreach (var c in _eeSum.Channels)
            Channels.Add(new ChannelRow(c.Number.ToString("00"), (c.Rx / 1e6).ToString("F4", tr), (c.Tx / 1e6).ToString("F4", tr), c.Name,
                (c.RxTone == 0 ? "–" : c.RxTone.ToString()) + " / " + (c.TxTone == 0 ? "–" : c.TxTone.ToString())));
        if (!_eeSum.SumsOk) Log("sağlama toplamı tutmayan blok var: telsiz açılışta \"ARZ PRG\" gösterebilir ya da okuma hatalı olabilir; bir kez daha okuyun");
        await WsFromRadio(ee);
        OnAllChanged();
    }

    void SaveEeAs()
    {
        var path = Dialogs.SaveFile(Owner, $"aselsan_eeprom_{SafeFile.Stamp()}.bin", Dialogs.BinFilter, BackupFolder);
        if (path == null) return;
        try
        {
            SafeFile.WriteVerified(path, _eeData!);
            EeBackupPath = path; _g.EepromBackupSaved = true;
            Log("EEPROM yedeği kaydedildi: " + path);
        }
        catch (Exception e) { Dialogs.Info(Owner, "Kaydedilemedi: " + e.Message, true); }
        Refresh();
    }

    // EEPROM yazma (P4000)
    byte[]? _work, _orig;
    string _wsSrc = "", _wsName = "", _wsBase = "";
    EepromCheckResult? _check;
    int _checkVersion;
    double _wsProg; string _wsProgText = "", _wsResult = "", _wsResultKind = "";
    bool _eeRisk, _eeWarnAcc;

    public bool HasWork => _work != null;
    public int WorkDiff { get { if (_work == null || _orig == null) return 0; int d = 0; for (int a = 0; a < 2048; a++) if (_work[a] != _orig[a]) d++; return d; } }
    public string WorkState
    {
        get
        {
            if (_work == null) return "Önce EEPROM yedeği adımında telsizden okuyun ya da bir kütük / EEPROM dosyası açın.";
            var src = _wsSrc == "telsiz" ? "telsizden okunan EEPROM" : _wsSrc == "bin" ? "EEPROM dosyası " + _wsName
                : "kütük " + _wsName + (_eeData != null ? " (telsizden okunanın üzerine)" : " (varsayılan EEPROM üzerine; telsize yazarken yalnızca P4000 alanları aktarılır)");
            var c = _check; int d = WorkDiff;
            return "Kaynak: " + src + " · " + (c != null ? (c.Diff > 0 ? $"telsizdekinden {c.Diff} bayt farklı, yazılmadı" : "telsizdekiyle aynı") : d > 0 ? $"{d} bayt değişti" : "değişiklik yok");
        }
    }
    public bool WorkPending => _check?.Diff > 0 || (_check == null && WorkDiff > 0);
    public string CheckErrors => _check is { Ok: false } ? string.Join("\n", _check.Errors.Select(e => "• " + e)) : "";
    public string CheckNotes => _check is { Ok: true } ? string.Join("\n", _check.Notes) : "";
    public string CheckWarnings => _check is { Ok: true } ? string.Join("\n", _check.Warnings.Select(w => "⚠ " + w)) : "";
    public bool EeWriteVisible => _g.EeWriteSectionVisible;
    public bool EeWarnRowVisible => _g.EeWarningsRowVisible;
    public bool EeRisk { get => _eeRisk; set { _eeRisk = value; _g.EeRiskAccepted = value; Refresh(); } }
    public bool EeWarnAccept { get => _eeWarnAcc; set { _eeWarnAcc = value; _g.EeWarningsAccepted = value; Refresh(); } }
    public string EeWriteHint => _g.EeWriteHint;
    public double WsProgress { get => _wsProg; set => Set(ref _wsProg, value); }
    public string WsProgressText { get => _wsProgText; set => Set(ref _wsProgText, value); }
    public string WsResult { get => _wsResult; set => Set(ref _wsResult, value); }
    public string WsResultKind { get => _wsResultKind; set => Set(ref _wsResultKind, value); }
    public string KilitMesaji => LoaderGate.KilitMesaji + " (ya da EEPROM adımında \"Değişiklikleri geri al\")";

    async Task WsSet(string src, string name, byte[] img)
    {
        _wsSrc = src; _wsName = name; _wsBase = "";
        _orig = (byte[])img.Clone(); _work = (byte[])img.Clone();
        if (P4 != null) await P4.ShowAsync(_work);
        await Recheck();
    }

    async Task WsFromRadio(byte[] ee)
    {
        if (_work != null && WorkDiff > 0 && !Ask($"EEPROM adımında telsize yazılmamış değişiklikler var ({_wsName}).\n\nTamam: telsizden okunan yüklensin, değişiklikler atılsın.\nİptal: değişiklikler kalsın."))
        {
            Log("telsiz okundu; yazılmamış değişiklikler korundu"); await Recheck(); return;
        }
        await WsSet("telsiz", "telsizden okunan", ee);
    }

    public async Task OnEditorChanged(byte[] work)
    {
        if (_work == null || work.Length != 2048) return;
        _work = work;
        await Recheck();
    }

    // bağlanmadan açılan .p40'ta sadece p4000 alanları gider telsize
    async Task<byte[]> WsTarget()
    {
        if (_wsSrc == "p40" && _wsBase != "telsiz" && _eeData != null && P4 != null) return await P4.TargetAsync(_work!, _eeData);
        return EepromImage.FixSumsP4000((byte[])_work!.Clone());
    }

    async Task Recheck()
    {
        int v = ++_checkVersion;
        EepromCheckResult? c = null;
        if (_work != null && _eeData != null) c = EepromChecker.Check(await WsTarget(), _eeData);
        if (v != _checkVersion) return;
        _check = c;
        _g.HasWorkCopy = _work != null;
        _g.WorkCheckOk = c?.Ok; _g.WorkDiff = c?.Diff; _g.WorkHasWarnings = c?.Warnings.Count > 0;
        if (!EeWarnRowVisible) _eeWarnAcc = _g.EeWarningsAccepted = false;
        await ShowBand();
        Refresh();
    }

    async Task OpenP40()
    {
        var f = Dialogs.OpenFile(Owner, Dialogs.P40Filter, "P4000 kütüğü aç");
        if (f == null || P4 == null) return;
        try
        {
            var raw = await File.ReadAllBytesAsync(f);
            int fb = await P4.P40BaseAsync(raw);
            var b = _work ?? _eeData ?? await P4.DefaultEepromAsync();
            bool onDefault = _work == null && _eeData == null;
            var (ee, warnings) = await P4.FromP40Async(raw, b, onDefault);
            if (!onDefault && fb != EepromImage.Base(b))
                throw new InvalidOperationException($"Kütüğün frekans bandı ({(fb * 0.025).ToString("F3", CultureInfo.InvariantCulture)} MHz) telsizinkiyle ({(EepromImage.Base(b) * 0.025).ToString("F3", CultureInfo.InvariantCulture)} MHz) aynı değil; P4000 de bu kütüğü bu telsize yazmaz.");
            if (_work != null) { _work = ee; await P4.ShowAsync(_work); await Recheck(); }
            else { await WsSet("p40", Path.GetFileName(f), b); _wsBase = _eeData != null ? "telsiz" : "varsayılan"; _work = ee; await P4.ShowAsync(_work); await Recheck(); }
            Log("P4000 kütüğü açıldı: " + Path.GetFileName(f) + (warnings.Length > 0 ? $" ({warnings.Length} uyarı)" : ""));
            if (warnings.Length > 0) Dialogs.Info(Owner, string.Join("\n", warnings));
            StepIndex = 2;
        }
        catch (Exception e) { Dialogs.Info(Owner, Path.GetFileName(f) + ": " + e.Message, true); }
    }

    async Task OpenBin() { var f = Dialogs.OpenFile(Owner, Dialogs.BinFilter, "EEPROM dosyası aç"); if (f != null) await OpenBinFile(f); }

    public async Task OpenBinFile(string f)
    {
        if (IsBusy) return;
        var raw = await File.ReadAllBytesAsync(f);
        if (raw.Length != 2048) { Dialogs.Info(Owner, $"{Path.GetFileName(f)}: 2048 bayt değil ({raw.Length})", true); return; }
        if (_work != null && WorkDiff > 0 && !Ask("Programlama alanındaki yazılmamış değişiklikler atılacak. Devam edilsin mi?")) return;
        await WsSet("bin", Path.GetFileName(f), raw);
        Log("EEPROM dosyası programlama alanına açıldı: " + Path.GetFileName(f));
        StepIndex = 2;
    }

    async Task SaveWorkP40()
    {
        var path = Dialogs.SaveFile(Owner, $"aselsan_{SafeFile.Stamp()}.p40", Dialogs.P40Filter, BackupFolder);
        if (path == null) return;
        try { SafeFile.WriteVerified(path, await P4!.ToP40Async(_work!)); Log("kütük kaydedildi: " + path); }
        catch (Exception e) { Dialogs.Info(Owner, "Kaydedilemedi: " + e.Message, true); }
    }

    void SaveWorkBin()
    {
        var path = Dialogs.SaveFile(Owner, $"aselsan_eeprom_{SafeFile.Stamp()}.bin", Dialogs.BinFilter, BackupFolder);
        if (path == null) return;
        try { SafeFile.WriteVerified(path, EepromImage.FixSumsP4000((byte[])_work!.Clone())); Log("EEPROM dosyası kaydedildi: " + path); }
        catch (Exception e) { Dialogs.Info(Owner, "Kaydedilemedi: " + e.Message, true); }
    }

    string _newBand = "", _bandInfo = "";
    public string NewBand { get => _newBand; set => Set(ref _newBand, value); }
    public string BandInfo { get => _bandInfo; set => Set(ref _bandInfo, value); }
    public bool CanChangeBand => _work != null && P4 != null && _wsSrc != "p40";

    static string Mhz(int b) => (b * 0.025).ToString("0.000", CultureInfo.InvariantCulture) + " MHz";

    async Task ShowBand()
    {
        if (!CanChangeBand) { BandInfo = ""; return; }
        int b = EepromImage.Base(_work!);
        var r = await P4!.BandRangeAsync(_work!);
        BandInfo = "şu an " + Mhz(b) + (r is { } s ? $", seçilebilir {Mhz(s.Min)} – {Mhz(s.Max)}" : ", bilinen bir bantta değil");
    }

    public async Task ChangeBand()
    {
        if (!CanChangeBand) return;
        if (!double.TryParse(NewBand.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v <= 0 || v > 1000 || Math.Abs(Math.Round(v * 40) / 40 - v) > 1e-9)
        { Dialogs.Info(Owner, "Taban 25 kHz adımında bir MHz değeri olmalı (ör. 144 ya da 144.025).", true); return; }
        int eski = EepromImage.Base(_work!), yeni = (int)Math.Round(v * 40), ilk = EepromImage.Base(_orig!);
        if (yeni == eski) return;
        try
        {
            var (ee, n) = await P4!.RebaseAsync(_work!, yeni);
            _work = ee;
            await P4.ShowAsync(_work);
            await Recheck();
            Log($"bant tabanı {Mhz(eski)} → {Mhz(yeni)}, {n} frekans kaydı taşındı");
            if (yeni < ilk && !App.Smoke) Dialogs.Info(Owner, $"Telsizin bandının ({Mhz(ilk)} ve üstü) altına indiniz. Donanım bu frekanslarda çalışmayabilir, önce bir alma frekansıyla deneyin.");
        }
        catch (InvalidOperationException e) { Dialogs.Info(Owner, "Bant değiştirilmedi:\n" + e.Message, true); }
    }

    async Task Undo()
    {
        if (_work == null) return;
        if (_eeData != null) await WsSet("telsiz", "telsizden okunan", _eeData);
        else { _work = (byte[])_orig!.Clone(); if (P4 != null) await P4.ShowAsync(_work); await Recheck(); }
    }

    async Task WriteEeprom()
    {
        var c = _check;
        if (c is not { Ok: true } || c.Diff is not > 0) return;
        if (!Ask($"DİKKAT: GERİ DÖNÜLEMEYECEK SORUNLAR OLUŞABİLİR. BU İŞLEMİ KENDİ RİSKİNİZLE YAPIYORSUNUZ.\n\n{c.Diff} bayt telsizin EEPROM'una yazılacak, ardından telsiz yeniden başlatılacak.\n\nEEPROM yedeği: {EeBackupPath}\n\nDevam edilsin mi?", true)) return;
        await Run(async () =>
        {
            WsResult = ""; WsResultKind = ""; WsProgress = 0;
            var sw = Stopwatch.StartNew();
            var target = c.Ee!;
            Log($"EEPROM YAZILIYOR: {c.Diff} bayt ({_wsName})");
            int pages;
            try { pages = await _client!.WriteEepromAsync(target, _eeData, Prog(v => WsProgress = v, t => WsProgressText = t, sw)); }
            catch (Exception e)
            {
                WsResultKind = "bad";
                Reveal?.Invoke("ws");
                WsResult = "Yazma tamamlanmadı: " + e.Message + "\n\nEEPROM'un bir kısmı yazılmış olabilir. Telsizi kapatmadan kabloyu kontrol edip tekrar deneyin; gerekirse yedeği (" + EeBackupPath + ") \"EEPROM dosyası aç (.bin)\" ile açıp yazın.";
                throw;
            }
            Log($"EEPROM yazıldı: {pages} sayfa ({sw.Elapsed.TotalSeconds:F0} s); telsiz yeniden açılıyor");
            WsProgressText = "Telsiz yeniden açılıyor…";
            // açılması 8 sn kadar sürüyor
            await _client.Port.SleepAsync(9000);
            await _client.ConnectAsync();
            var now = await _client.ReadEepromAsync();
            int d = EepromImage.DiffCount(now, target);
            _eeData = now; _work = null;
            try { var p = new BackupStore(BackupFolder).Save($"aselsan_eeprom_{SafeFile.Stamp()}_yazildiktan_sonra.bin", now); Log("yazdıktan sonraki EEPROM kaydedildi: " + p); }
            catch (Exception e) { Log("yazdıktan sonraki EEPROM kaydedilemedi: " + e.Message); }
            await ShowEeprom(now);
            EeRisk = false; EeWarnAccept = false;
            WsResultKind = d == 0 ? "ok" : "warn";
            WsResult = d == 0 ? "✓ EEPROM yazıldı. Telsiz yeniden açıldı; okunan EEPROM yazılanla birebir aynı."
                : $"EEPROM yazıldı ve doğrulandı, ancak yeniden açılıştan sonra {d} bayt yazılandan farklı (firmware açılışta bazı değerleri kendisi güncelliyor olabilir).";
            Log(d == 0 ? "EEPROM doğrulandı" : $"açılıştan sonra {d} bayt farklı");
            Reveal?.Invoke("ws");
            _main.Status = "EEPROM yazıldı";
        });
    }

    // flash yedeği
    byte[]? _flashImg;
    double _flProg; string _flProgText = "";
    string? _flHexPath, _flBinPath;
    string _flSum = "", _flId = "", _flCand = ""; bool _flSumOk, _flIdOk;
    public double FlProgress { get => _flProg; set => Set(ref _flProg, value); }
    public string FlProgressText { get => _flProgText; set => Set(ref _flProgText, value); }
    public bool HasFlash => _flashImg != null;
    public string? FlHexPath { get => _flHexPath; set => Set(ref _flHexPath, value); }
    public string? FlBinPath { get => _flBinPath; set => Set(ref _flBinPath, value); }
    public string FlBackupText => _g.FlashBackupSaved ? "✓ Flash yedeği kaydedildi ve doğrulandı: " + FlHexPath + "  (+ .bin)" : _flashImg != null ? "⚠ Flash okundu ama bilgisayarınıza kaydedilemedi: \"Farklı kaydet\" ile kaydedin." : "";
    public bool FlBackupOk => _g.FlashBackupSaved;
    public string FlSum { get => _flSum; set => Set(ref _flSum, value); }
    public bool FlSumOk { get => _flSumOk; set => Set(ref _flSumOk, value); }
    public string FlId { get => _flId; set => Set(ref _flId, value); }
    public bool FlIdOk { get => _flIdOk; set => Set(ref _flIdOk, value); }
    public string FlCandidates { get => _flCand; set => Set(ref _flCand, value); }
    public bool FlashLocked => _g.FlashStepLocked;

    async Task ReadFlash() => await Run(async () =>
    {
        FlProgress = 0; var sw = Stopwatch.StartNew();
        Log("flash okunuyor (0x2000–0x1FFFF)");
        var img = await _client!.ReadFlashAsync(Prog(v => FlProgress = v, t => FlProgressText = t, sw));
        Log($"flash okundu ({sw.Elapsed.TotalSeconds:F0} s)");
        _flashImg = img; _g.FlashRead = true; _g.FlashBackupSaved = false;
        var name = "aselsan_flash_" + SafeFile.Stamp();
        try
        {
            var store = new BackupStore(BackupFolder);
            FlHexPath = store.Save(name + ".HEX", FlashImage.ToSrec(img));
            FlBinPath = store.Save(name + ".bin", img);
            _g.FlashBackupSaved = true;
            Log("flash yedeği kaydedildi: " + FlHexPath);
        }
        catch (Exception e) { Log("flash yedeği otomatik kaydedilemedi: " + e.Message); }
        if (_lastSel != null) LoadImage(_lastSel.Value.Name, _lastSel.Value.Text);
        int sum = FlashImage.RomSum(img), stored = img[0x10003] << 8 | img[0x10004];
        FlSumOk = sum == stored;
        FlSum = (FlSumOk ? "✓ tutuyor" : "✗ tutmuyor") + $"  (hesap 0x{sum:X}, kayıtlı 0x{stored:X})" + (FlSumOk ? "" : "\nOkuma hatalı olabilir, bir kez daha okuyun. (Telsiz bu durumda açılışta \"ERR FLSH\" verirdi.)");
        var id = FlashImage.Identify(img, _known);
        var orj = Catalog.OriginalByKimlik(FlashImage.Kimlik(img));
        var best = id.FirstOrDefault();
        FlIdOk = orj != null || best is { Diff: 0, Extra: 0 };
        FlId = orj != null ? "✓ ASELSAN orijinal " + orj + " ile birebir aynı"
            : best is { Diff: 0, Extra: 0 } ? "✓ " + best.Name + " ile birebir aynı"
            : best != null ? $"Bilinen dosyalardan hiçbiriyle aynı değil. En yakını {best.Name}: {best.Diff} bayt farklı, {best.Extra} bayt fazla" : "Bilinen dosya yok";
        FlCandidates = string.Join(" · ", id.Skip(1).Take(3).Select(x => $"{x.Name} ({x.Diff + x.Extra})"));
        Log("tanıma: " + (orj != null ? "orijinal " + orj : best != null ? $"{best.Name} ({best.Diff + best.Extra} fark)" : "—"));
        OnAllChanged();
    });

    void SaveFlashAs()
    {
        var path = Dialogs.SaveFile(Owner, $"aselsan_flash_{SafeFile.Stamp()}.HEX", "S-record (*.HEX)|*.HEX|128 KB ham görüntü (*.bin)|*.bin", BackupFolder);
        if (path == null) return;
        try
        {
            if (path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)) { SafeFile.WriteVerified(path, _flashImg!); FlBinPath = path; }
            else { SafeFile.WriteVerified(path, FlashImage.ToSrec(_flashImg!)); FlHexPath = path; }
            _g.FlashBackupSaved = true;
            Log("flash yedeği kaydedildi: " + path);
        }
        catch (Exception e) { Dialogs.Info(Owner, "Kaydedilemedi: " + e.Message, true); }
        Refresh();
    }

    // firmware yükleme
    public ObservableCollection<FwOption> FwOptions { get; } = [];
    FwOption? _selFw;
    public FwOption? SelectedFw { get => _selFw; set { if (Set(ref _selFw, value) && value != null) LoadImage(value.Key.StartsWith("dosya: ") ? value.Key[7..] : value.Key, value.Text); } }
    (string Name, string Text)? _lastSel;
    ImageCheckResult? _wr; string _wrName = ""; bool _famWarn;
    string _fwInfo = "", _fwErrors = "", _fwNotes = "", _fwFamily = "", _fwCompare = ""; bool _fwCompareBad;
    bool _c1, _c2, _c3, _c4, _c5, _recover;
    string _phase = "", _fwProgText = "", _fwResult = "", _fwResultKind = ""; double _fwProg;

    public string FwInfo { get => _fwInfo; set => Set(ref _fwInfo, value); }
    public string FwErrors { get => _fwErrors; set => Set(ref _fwErrors, value); }
    public string FwNotes { get => _fwNotes; set => Set(ref _fwNotes, value); }
    public string FwFamily { get => _fwFamily; set => Set(ref _fwFamily, value); }
    public string FwCompare { get => _fwCompare; set => Set(ref _fwCompare, value); }
    public bool FwCompareBad { get => _fwCompareBad; set => Set(ref _fwCompareBad, value); }
    public bool FwOk => _wr != null;
    public bool FwGateOpen => _g.FwGateOpen;
    public bool FwFamilyVisible => _wr != null && _famWarn;
    public bool FwNoFlashVisible => _g.FwNoFlashWarningVisible;
    public string FwNoFlashTitle => _flashImg != null ? "⚠ FLASH YEDEĞİ OKUNDU AMA BİLGİSAYARINIZA KAYDEDİLMEDİ" : "⚠ FLASH YEDEĞİ ALMADINIZ";
    public string FwBackupsText => "EEPROM yedeğini" + (_g.FwFlashBackupMentioned ? " ve flash yedeğini" : "") + " bilgisayarıma kaydettim.";
    public bool FwC1 { get => _c1; set { _c1 = value; _g.FwPowerConfirmed = value; Refresh(); } }
    public bool FwC2 { get => _c2; set { _c2 = value; _g.FwBackupsConfirmed = value; Refresh(); } }
    public bool FwC3 { get => _c3; set { _c3 = value; _g.FwFamilyAccepted = value; Refresh(); } }
    public bool FwC4 { get => _c4; set { _c4 = value; _g.FwRiskAccepted = value; Refresh(); } }
    public bool FwC5 { get => _c5; set { _c5 = value; _g.FwNoFlashAccepted = value; Refresh(); } }
    public bool Recovery { get => _recover; set { _recover = value; _g.Recovery = value; Refresh(); } }
    public string FwHint => _g.FwHint;
    public bool FwLocked => _g.PendingEepromChanges && !IsBusy && IsConnected && !_recover;
    public string Phase { get => _phase; set => Set(ref _phase, value); }
    public double FwProgress { get => _fwProg; set => Set(ref _fwProg, value); }
    public string FwProgressText { get => _fwProgText; set => Set(ref _fwProgText, value); }
    public string FwResult { get => _fwResult; set => Set(ref _fwResult, value); }
    public string FwResultKind { get => _fwResultKind; set => Set(ref _fwResultKind, value); }

    void OpenFwFile()
    {
        var f = Dialogs.OpenFile(Owner, Dialogs.HexFilter, "Firmware dosyası seç");
        if (f != null) LoadFwFile(f);
    }

    public void LoadFwFile(string f)
    {
        if (IsBusy) return;
        string text;
        try { text = File.ReadAllText(f); } catch (Exception e) { Dialogs.Info(Owner, "Dosya okunamadı: " + e.Message, true); return; }
        var key = "dosya: " + Path.GetFileName(f);
        var old = FwOptions.FirstOrDefault(o => o.Key == key);
        if (old != null) FwOptions.Remove(old);
        var opt = new FwOption(key, key, text);
        FwOptions.Add(opt);
        Log($"dosya açıldı: {Path.GetFileName(f)} ({new FileInfo(f).Length} bayt)");
        SelectedFw = opt;
        StepIndex = 4;
    }

    void LoadImage(string name, string text)
    {
        _lastSel = (name, text);
        ImageCheckResult r;
        try { r = ImageChecker.Check(HexParser.Parse(text), _ref); }
        catch (Exception e) { r = new ImageCheckResult(); r.Errors.Add("dosya okunamadı: " + e.Message); }
        _wr = r.Ok ? r : null; _wrName = name;
        FwFamily = ""; FwCompare = ""; FwCompareBad = false;
        if (r.Ok)
        {
            var h = r.Header!;
            int sec = (int)Math.Round(r.Blocks * 0.37 + 3);
            var cmp = VersionNumber.Compare(h.Version, _header?.Version);
            FwCompare = cmp switch { 0 => "telsizdekiyle aynı sürüm", 1 => "telsizdeki " + _header!.Version + " sürümünden yeni", -1 => "⚠ telsizdeki " + _header!.Version + " bu dosyadan yeni; yüklerseniz eski sürüme dönersiniz", _ => "" };
            FwCompareBad = cmp == -1;
            // ilk harf ürün ailesi, "AS V2-3" ise A
            char fam = h.Version[0], radioFam = _header != null ? _header.Version[0] : 'A';
            _famWarn = fam != radioFam;
            if (_famWarn) FwFamily = $"⚠ Dosya \"{h.Version[..2]}\" ailesinden, telsiz \"{(_header != null ? _header.Version[..2] : "A?")}\": başka bir modelin firmware'i olabilir.";
            var info = $"Dosya: {name}\nSürüm: {h.Version}, {h.Date}, {h.Option}\nSüre: ≈ {sec / 60} dk {sec % 60} sn · ✓ dosya denetimden geçti";
            if (_flashImg != null) { int d = FlashImage.DiffCount(_flashImg, r.Image); info += "\nTelsizdekine göre: " + (d > 0 ? $"{d} bayt değişecek" : "telsizdeki firmware ile aynı"); }
            FwInfo = info;
            FwErrors = "";
            FwNotes = string.Join("\n", r.Notes);
        }
        else
        {
            _famWarn = false;
            FwInfo = "Dosya: " + name;
            FwErrors = string.Join("\n", r.Errors.Select(e => "• " + e));
            FwNotes = "";
        }
        _g.ImageOk = _wr != null; _g.ImageFamilyWarning = _wr != null && _famWarn;
        _c3 = _g.FwFamilyAccepted = false;
        Refresh();
    }

    async Task WriteFirmware()
    {
        var wr = _wr;
        if (wr == null) return;
        bool rec = _recover, flTamam = _flashImg != null && _g.FlashBackupSaved;
        if (!Ask($"DİKKAT: GERİ DÖNÜLEMEYECEK SORUNLAR OLUŞABİLİR. KENDİ RİSKİNİZLE.\n\n{_wrName} yüklenecek (≈ 5 dk).\n\n" +
            (rec ? "" : $"Yedekleriniz:\n  EEPROM: {EeBackupPath}\n  Flash:  {(flTamam ? FlHexPath : "YOK")}\nBu dosyaların bilgisayarınızda olduğunu kontrol edin.\n\n") +
            "Bitene kadar gücü kesmeyin, kabloyu çıkarmayın, programı kapatmayın. Devam edilsin mi?", true)) return;
        if (!rec && !flTamam && !Ask("SON UYARI: FLASH YEDEĞİ YOK.\n\nTelsizdeki firmware silinecek ve kopyası yok; eskisine dönemeyebilirsiniz.\n\nYedek almak için İptal (Flash yedeği adımı). Yedeksiz yüklemek için Tamam.", true)) return;
        await Run(async () =>
        {
            FwResult = ""; FwResultKind = ""; FwProgress = 0; IsWritingFirmware = true; Phase = "Başlıyor"; Reveal?.Invoke("fw");
            var sw = Stopwatch.StartNew();
            Log("YÜKLEME BAŞLADI: " + _wrName);
            try
            {
                await _client!.WriteFirmwareAsync(wr.Image,
                    p => Ui(() => { Phase = char.ToUpper(p[0], CultureInfo.GetCultureInfo("tr-TR")) + p[1..]; Log("aşama: " + p); }),
                    Prog(v => FwProgress = v, t => FwProgressText = t, sw));
            }
            catch (Exception e)
            {
                FwResultKind = "bad";
                FwResult = "Yükleme tamamlanmadı: " + e.Message + "\n\nTelsizi KAPATMAYIN. Kabloyu kontrol edin; gerekirse \"Bağlantıyı kes\", sonra yeniden \"Bağlan\" ve yüklemeyi tekrar başlatın. Kurtarma kutusu işaretlendi: yedek istenmeden yeniden yükleyebilirsiniz.";
                Recovery = true;
                Reveal?.Invoke("fw");
                throw;
            }
            finally { IsWritingFirmware = false; }
            Log($"yükleme bitti ({sw.Elapsed.TotalSeconds:F0} s); telsiz yeniden açılıyor");
            Phase = "Telsiz yeniden açılıyor";
            await _client.Port.SleepAsync(12000);
            await _client.ConnectAsync();
            var h = await _client.ReadHeaderAsync();
            _header = h;
            Log($"yazılım: {h.Version}, {h.Date}, {h.Option}");
            bool ok = h.RomSum == wr.Header!.RomSum;
            FwResultKind = ok ? "ok" : "warn";
            FwResult = ok ? $"✓ Yükleme tamamlandı. Telsiz yeni firmware ile açıldı ({h.Version}, ROM toplamı 0x{h.RomSum:X})."
                : $"Yükleme ve doğrulama tamamlandı, ancak telsizin bildirdiği ROM toplamı beklenenden farklı (0x{h.RomSum:x} ≠ 0x{wr.Header.RomSum:x}). Flash yedeğini yeniden alıp karşılaştırın.";
            Phase = ok ? "Bitti" : "Kontrol edin";
            _recover = _g.Recovery = false;
            _flashImg = null; _g.FlashRead = false; _g.FlashBackupSaved = false;
            // her yüklemede baştan onay istesin
            _c1 = _c2 = _c3 = _c4 = _c5 = false;
            _g.FwPowerConfirmed = _g.FwBackupsConfirmed = _g.FwFamilyAccepted = _g.FwRiskAccepted = _g.FwNoFlashAccepted = false;
            Reveal?.Invoke("fw");
            Log(ok ? "yeni firmware doğrulandı" : "ROM toplamı farklı");
            _main.Status = ok ? "Firmware yüklendi: " + h.Version : "Firmware yüklendi; ROM toplamını kontrol edin";
            OnAllChanged();
        });
    }

    // günlük, ufak tefek
    public string LogText => _log.ToString();

    void Log(string s)
    {
        _log.Append(DateTime.Now.ToString("HH:mm:ss")).Append("  ").AppendLine(s);
        OnPropertyChanged(nameof(LogText));
        App.Log("yükleyici: " + s);
    }

    void LogFromAnyThread(string s) => Ui(() => Log(s));

    static void Ui(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) a(); else d.BeginInvoke(a);
    }

    bool Ask(string text, bool danger = false) => App.Smoke || Dialogs.Confirm(Owner, text, "4000 Studio", danger);

    static IProgress<double> Prog(Action<double> set, Action<string> text, Stopwatch sw) => new Progress<double>(f =>
    {
        set(f);
        double el = sw.Elapsed.TotalSeconds, left = f > 0.02 ? el / f - el : 0;
        text($"%{Math.Round(f * 100)}" + (left > 0 ? " · kalan ≈ " + (left >= 60 ? $"{(int)(left / 60)} dk " : "") + $"{Math.Round(left % 60)} sn" : ""));
    });

    async Task Run(Func<Task> fn)
    {
        IsBusy = true;
        try { await fn(); }
        catch (Exception e)
        {
            Log("HATA: " + e.Message);
            ConnStatus = e.Message; ConnKind = "bad";
            _main.Status = "Hata: " + e.Message;
            if (_port != null && e is RadioException && e.Message.StartsWith("Seri port")) await DisconnectQuietAsync();
        }
        finally { IsBusy = false; }
    }

    void Refresh()
    {
        _g.Connected = _client != null;
        var s = Steps;
        s[0].Done = IsConnected; s[0].Sub = IsConnected ? (IsSimLink ? "Simülatör · " : "") + (_header?.Version ?? "bağlı") : "Bağlı değil";
        s[1].Done = _g.EepromBackupSaved; s[1].Sub = _g.EepromBackupSaved ? "Yedek kaydedildi" : _eeData != null ? "Okundu, kaydedilmedi" : "Telsizden okuyun";
        s[2].Done = false; s[2].Sub = _work == null ? "P4000 sayfaları" : _check?.Diff > 0 ? $"{_check.Diff} bayt yazılmadı" : WorkDiff > 0 ? $"{WorkDiff} bayt değişti" : "Değişiklik yok";
        s[3].Locked = _g.FlashStepLocked; s[3].Done = _g.FlashBackupSaved; s[3].Sub = _g.FlashStepLocked ? "Kilitli: önce EEPROM'u yazın" : _g.FlashBackupSaved ? "Yedek kaydedildi" : "İsteğe bağlı, önerilir";
        s[4].Locked = FwLocked; s[4].Sub = FwLocked ? "Kilitli: önce EEPROM'u yazın" : IsWritingFirmware ? "Yükleniyor…" : _wr != null ? _wr.Header!.Version : "Dosya seçin";
        OnAllChanged();
        CommandManager.InvalidateRequerySuggested();
    }

    // kendi kendini deneme
    public async Task<string> SmokeSimulatorFlowAsync()
    {
        ModeSim = true;
        await Connect();
        if (!IsConnected) return "hata: bağlanamadı " + ConnStatus;
       
        await ReadEeprom();
        StepIndex = 1;
        StepIndex = 2;
        if (!_g.EepromBackupSaved || EeBackupPath == null || !File.Exists(EeBackupPath)) return "hata: EEPROM yedeği kaydedilmedi";
        if (!EepromImage.DiffCount(File.ReadAllBytes(EeBackupPath), _eeData!).Equals(0)) return "hata: yedek dosyası farklı";
        if (_g.CanWriteEeprom) return "hata: değişiklik yokken yazma açık";
        var w = (byte[])_work!.Clone();
        EepromImage.SetChannel(w, 2, 145.500e6, 145.500e6, "STUDIO");
        if (P4 != null) await P4.ShowAsync(w);
        await OnEditorChanged(w);
        if (!_g.PendingEepromChanges || _g.CanReadFlash || _g.FwGateOpen) return "hata: bekleyen değişiklikte kilit yok";
        if (_g.CanWriteEeprom) return "hata: onaysız yazma açık";
        int bant = EepromImage.Base(_work);
        NewBand = "144"; await ChangeBand();
        if (EepromImage.Base(_work) != 5760 || EepromImage.GetChannel(_work, 2)?.Rx != 145.500e6) return "hata: bant değişmedi";
        NewBand = (bant * 0.025).ToString(CultureInfo.InvariantCulture); await ChangeBand();
        if (EepromImage.Base(_work) != bant || _check?.Warnings.Count != 0) return "hata: bant geri alınmadı";
        StepIndex = 4;
        StepIndex = 2;
        EeRisk = true;
        if (!_g.CanWriteEeprom) return "hata: yazma açılmadı: " + EeWriteHint;
       
        await WriteEeprom();
        StepIndex = 4;
        if (WsResultKind != "ok") return "hata: EEPROM yazma: " + WsResult;
        if (_eeSum!.Channels.FirstOrDefault(c => c.Number == 2)?.Name != "STUDIO  ") return "hata: kanal adı yazılmadı";
        if (!_g.CanReadFlash) return "hata: yazdıktan sonra flash kilitli";
        var extra = "";
        if (Environment.GetEnvironmentVariable("STUDIO_SMOKE_FULL") == "1")
        {
            await ReadFlash();
            StepIndex = 3;
            if (!_g.FlashBackupSaved || !FlIdOk || !FlSumOk) return "hata: flash yedeği / tanıma: " + FlId + " " + FlSum;
            StepIndex = 4;
            if (_g.CanWriteFirmware) return "hata: onaysız yükleme açık";
            FwC1 = FwC2 = FwC4 = true;
            if (!_g.CanWriteFirmware) return "hata: yükleme açılmadı: " + FwHint;
           
            await WriteFirmware();
           
            if (FwResultKind != "ok") return "hata: firmware yükleme: " + FwResult;
            extra = ", flash yedeği, firmware yükleme ve ROM toplamı";
        }
        await DisconnectQuietAsync();
        return "tamam: bağlantı, EEPROM yedeği (" + Path.GetFileName(EeBackupPath) + "), kilitler, EEPROM yazma ve doğrulama" + extra;
    }
}
