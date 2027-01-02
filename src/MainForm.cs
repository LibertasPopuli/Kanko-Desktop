using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Kanko.Alerts;
using Kanko.Clip;
using Kanko.Documents;
using Kanko.Sensors;
using Kanko.Media;
using Kanko.Transfer;
using Kanko.Widgets;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Kanko;

sealed class MainForm : Form
{
    const string Host = "kanko.app";
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(22, 19, 16) };
    readonly CancellationTokenSource _stop = new();
    readonly Settings _settings = Settings.Load();
    readonly Updater _updater;
    readonly ExtraSensors _extra;
    readonly GameTracker _games;
    readonly NotifyIcon _tray = new() { Text = "Kanko Desktop" };
    readonly GpuCheck _gpuCheck;
    volatile bool _gpuReady;
    volatile string _step = "";
    volatile int _steps, _sensorRun;
    readonly EventWaitHandle _showSignal, _shownSignal;
    readonly AutoResetEvent _batteryNow = new(false);
    readonly string? _smoke;
    // Arayüz sonradan açılırsa son durumları kaçırmasın diye tür başına son ileti saklanır.
    readonly ConcurrentDictionary<string, string> _state = new();
    readonly ClipStore _clips;
    readonly ConvertDesk _desk;
    readonly TransferDesk _send;
    readonly MediaHub _media;
    readonly TimeDesk _time;
    readonly NoteDesk _notes;
    readonly NoticeDesk _notices;
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 250 };
    string? _balloonPage;   // sağ alttaki bildirime tıklanınca açılacak sayfa
    long _hideTray;         // tepsi kapalıyken simge yalnızca bildirim süresince görünür
    // Office gibi programlar tek kopyada birkaç bildirim gönderir; son bildirimden biraz sonra bir kez okunur.
    readonly System.Windows.Forms.Timer _clipTimer = new() { Interval = 120 };
    int _clipTries;
    bool _clipListening;
    MiniWindow? _mini;
    Island? _island;
    List<Device> _devices = [];
    volatile List<BatterySample> _batteries = [];
    volatile bool _layoutChanged = true;
    string _catalog = "";
    bool _begun, _mayShow, _pageReady, _quitting, _extraStarted;

    public MainForm(bool hidden, string? smoke, EventWaitHandle showSignal, EventWaitHandle shownSignal)
    {
        _smoke = smoke;
        (_showSignal, _shownSignal) = (showSignal, shownSignal);
        // Otomatik sınamada ekran kartı okuması bilerek takılır; pencere ve öteki her şey yine çalışmalı.
        _gpuCheck = smoke is null ? new(Path.Combine(Settings.DataFolder, "okuma.json")) : new(null, 4, true);
        _gpuCheck.Changed += PostReader;
        _mayShow = !hidden;
        _extra = new(s => Post(s.Type, s), Settings.DataFolder);
        _updater = new(s => Post(s.Type, s), () => { _extra.Stop(); _gpuCheck.Stop(); }, _settings);
        _clips = new(_smoke is null ? Path.Combine(Settings.DataFolder, "pano") : smoke + ".pano", OnClips);
        _desk = new(_settings, PrintPdf, OnConvert);
        _send = new(_settings, Ui, OnSend, OnArrived);
        _media = new(() => Ui(() => { _mini?.Redraw(); _island?.Redraw(); if (Environment.TickCount64 - _mediaAsked < 2500) PostMedia(); }));
        _notices = new(() => { _mini?.Redraw(); _island?.Redraw(); }, NoticeSound);
        _time = new(_smoke is null ? Path.Combine(Settings.DataFolder, "hatirlatici.dat") : smoke + ".hatirlatici", OnTime, Ring);
        _notes = new(_smoke is null ? Path.Combine(Settings.DataFolder, "notlar.dat") : smoke + ".notlar", OnNotes);
        _clock.Tick += (_, _) => { _time.Tick(); _notices.Tick(); if (_hideTray > 0 && Environment.TickCount64 > _hideTray) { _hideTray = 0; _tray.Visible = _settings.Tray; } };
        _clipTimer.Tick += (_, _) => { _clipTimer.Stop(); if (!_clips.Capture() && ++_clipTries < 8) _clipTimer.Start(); };
        _games = new(Path.Combine(Settings.DataFolder, "reports.json"), OnGame);
        Text = "Kanko Desktop";
        Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "app.ico"));
        Sky.Theme = _settings.Theme;
        BackColor = _web.DefaultBackgroundColor = Sky.Now().Top;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(900, 620);
        ClientSize = new Size(1320, 860);
        StartPosition = _settings.Window is null ? FormStartPosition.CenterScreen : FormStartPosition.Manual;
        Controls.Add(_web);

        _tray.Icon = Icon;
        TrayMenu();
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };
        _tray.BalloonTipClicked += (_, _) => OpenPage(_balloonPage);
    }

    void TrayMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(L.T("Aç"), null, (_, _) => ShowMain());
        menu.Items.Add(L.T("Mini pencere"), null, (_, _) => Set("mini", !_settings.Mini));
        menu.Items.Add(L.T("Ada"), null, (_, _) => Set("island", !_settings.Island));
        menu.Items.Add(L.T("Çıkış"), null, (_, _) => Quit());
        var old = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = menu;
        old?.Dispose();
    }

    /// <summary>Dil değişince yazısı baştan kurulan her şey yenilenir; sayfa yeni dille yeniden yüklenir.</summary>
    void SetLanguage(string language)
    {
        _settings.Language = language;
        _settings.SetLanguage(language);
        TrayMenu();
        _mini?.Dispose(); _island?.Dispose();
        (_mini, _island) = (null, null);
        PostApp();
        ApplySettings();
        _desk.Forget(); _send.Forget(); OnTime(); OnNotes();
        _pageReady = false;
        _web.CoreWebView2.Navigate(PageAddress);
    }

    static string PageAddress => $"https://{Host}/index.html" + (L.En ? "?dil=en" : "");

    // Tepside başlarken pencere hiç gösterilmez, WebView2 de ilk açılışa kadar yüklenmez.
    protected override void SetVisibleCore(bool value)
    {
        if (!_begun)
        {
            _begun = true;
            if (!IsHandleCreated) CreateHandle();
            Begin();
        }
        base.SetVisibleCore(value && _mayShow);
    }

    void Begin()
    {
        if (_smoke is not null) { _settings.FirstRun = false; _settings.Language = "tr"; _settings.SeenVersion = Version; _settings.Mini = _settings.Island = _settings.Report = true; _settings.IslandHideFullscreen = false; _settings.IslandSmall = ["cpuLoad", "mem", "fps"]; _settings.Clip = true; _settings.ClipPaused = false; _settings.Pages = [new("genel", L.T("Genel"), [.. new Settings().IslandBig, "pcBat", "pcBatTime", "fps", "cpuClock", "memGb", "free:C:", "netUp", "time", "date"]), new("pano", L.T("Pano"), [WidgetData.Clip])]; Folders.Root = Path.Combine(Path.GetDirectoryName(_smoke)!, "Kanko Desktop"); _settings.ConvertFolder = null; _settings.MiniPages = [new("mini", L.T("Genel"), [.. new Settings().MiniItems, "time", "date", "clip", "convert"])]; _ = SmokeAsync(_smoke); }
        Startup.Step("hazırlık");
        new Thread(WatchStart) { IsBackground = true, Name = "Start" }.Start();
        PostApp();
        ApplySettings();
        PostReports();
        _clips.Expire(_settings.ClipDays);
        OnClips();
        OnConvert();
        OnSend();
        OnTime();
        OnNotes();
        foreach (var d in _time.Waiting) Remind(d); // geçen sefer kapatılmamış olanlar
        _clock.Start();
        if (_smoke is null) _ = Task.Run(() => { ShellIcon.Refresh(); Folders.RemoveOldIfEmpty(); });
        StartSensors();
        _ = Task.Run(() => { _gpuReady = _gpuCheck.Run(); if (_gpuCheck.Skipped.Length > 0) PostReader(); });
        new Thread(BatteryLoop) { IsBackground = true, Name = "Batteries" }.Start();
        _ = Task.Run(() => { _devices = Startup.Run("donanım listesi", Inventory.Collect); Post("inventory", new { type = "inventory", devices = _devices }); });
        _ = Task.Run(UpdateLoop); // ağ ayarları yavaş okunursa pencere beklemesin
        ThreadPool.RegisterWaitForSingleObject(_showSignal, (_, _) => Ui(() => { ShowMain(); _shownSignal.Set(); }), null, -1, false);
        Startup.Step("hazırlık tamam");
    }

    /// <summary>Açılışta pencere yanıt vermezse bunu açılış kaydına yazar.</summary>
    void WatchStart()
    {
        using var alive = new ManualResetEventSlim();
        Ui(alive.Set);
        if (!alive.Wait(20_000)) Startup.Step("PENCERE YANIT VERMİYOR");
        // Okuma çalışırken takılırsa takılan parça olmadan yeniden başlatılır. Uykuda geçen süre sayılmaz.
        for (int still = 0, seen = -1; !_stop.Token.WaitHandle.WaitOne(5000);)
        {
            if (_step is not { Length: > 0 } part || _steps != seen) { (seen, still) = (_steps, 0); continue; }
            if (++still != 6 || part is not ("gpu" or "disk")) continue;
            _sensorRun++;
            _gpuReady &= part != "gpu";
            _gpuCheck.Hung(part);
            StartSensors();
        }
    }

    void PostReader() => Post("reader", new { type = "reader", skipped = _gpuCheck.Skipped });
    void StartSensors() { var run = _sensorRun; new Thread(() => SensorLoop(run)) { IsBackground = true, Name = "Sensors" }.Start(); }

    static string Version => Application.ProductVersion.Split('+')[0];
    void PostApp() => Post("app", new { type = "app", version = Version, first = _settings.FirstRun, seen = _settings.SeenVersion, language = _settings.Language });

    void ShowMain()
    {
        if (_quitting) return;
        _mayShow = true;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    void Quit()
    {
        Shutdown();
        Application.ExitThread();
    }

    void Shutdown()
    {
        if (_quitting) return;
        _quitting = true;
        _games.Stop();
        _stop.Cancel();
        _batteryNow.Set();
        _clipTimer.Stop();
        _clock.Stop();
        if (_clipListening) RemoveClipboardFormatListener(Handle);
        _clips.Dispose();
        _send.Dispose();
        _media.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _extra.Stop();
        _gpuCheck.Stop();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var on = 1;
        DwmSetWindowAttribute(Handle, 20, ref on, 4); // koyu başlık çubuğu
        PaintCaption(BackColor);
    }

    /// <summary>Başlık çubuğu gökyüzünün tepesiyle aynı renkte olur. Windows 10 yok sayar.</summary>
    void PaintCaption(Color c)
    {
        int back = c.R | c.G << 8 | c.B << 16, ink = 0xFFFFFF;
        DwmSetWindowAttribute(Handle, 35, ref back, 4);
        DwmSetWindowAttribute(Handle, 36, ref ink, 4);
    }

    // Simge durumundayken arayüz görünmez sayılır: manzara ve cam hiç çizilmez.
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        _web.Visible = WindowState != FormWindowState.Minimized;
        if (WindowState != _lastState) { _lastState = WindowState; RememberPlace(); }
    }
    protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); RememberPlace(); }

    FormWindowState _lastState;
    bool _placed; // ilk kez gösterilip yerine konana kadar kaydedilmez
    /// <summary>Pencere bir sonraki açılışta aynı yerde ve boyda açılsın.</summary>
    void RememberPlace()
    {
        if (!_placed || WindowState == FormWindowState.Minimized) return;
        var max = WindowState == FormWindowState.Maximized;
        var r = max ? RestoreBounds : Bounds;
        // Başka monitörde büyütüldüyse orada açılsın.
        var screen = Screen.FromControl(this);
        if (max && !screen.Bounds.Contains(r.X + r.Width / 2, r.Y + r.Height / 2)) r.Location = new Point(screen.WorkingArea.X + 40, screen.WorkingArea.Y + 40);
        var place = new WindowPlace(r.X, r.Y, r.Width, r.Height, max);
        if (place == _settings.Window) return;
        _settings.Window = place;
        _settings.Save();
    }
    void RestorePlace()
    {
        if (_settings.Window is { Width: > 0, Height: > 0 } w)
        {
            var r = w.Fit([.. Screen.AllScreens.OrderByDescending(s => s.Primary).Select(s => s.WorkingArea)]);
            // Ölçeği farklı monitöre geçince Windows boyu değiştirir; ikincisi kayıtlı boyu geri verir.
            Bounds = r;
            Bounds = r;
            if (w.Maximized) WindowState = FormWindowState.Maximized;
        }
        _lastState = WindowState;
        _placed = true;
    }

    /// <summary>Aynı klasörü kullanan bütün alanlar aynı seçeneklerle açılmalı. Dil, tarih ve saat kutularının biçimini belirler.</summary>
    static readonly string BrowserLanguage = L.Culture.Name;
    static Task<CoreWebView2Environment> Browser() => CoreWebView2Environment.CreateAsync(null, Settings.DataFolder, new CoreWebView2EnvironmentOptions { Language = BrowserLanguage });

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        RestorePlace();
        Startup.Step("arayüz…");
        try { await _web.EnsureCoreWebView2Async(await Browser()); }
        catch (Exception ex)
        {
            if (_smoke is not null) { File.WriteAllText(_smoke + ".error.txt", ex.ToString()); Environment.Exit(1); }
            MessageBox.Show(L.F($"Arayüz açılamadı. Microsoft Edge WebView2 kurulu olmayabilir.\n\n{ex.Message}"), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Quit();
            return;
        }
        var core = _web.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.Deny);
        core.NavigationStarting += (_, a) => a.Cancel = !a.Uri.StartsWith($"https://{Host}/");
        core.NewWindowRequested += (_, a) => a.Handled = true;
        core.WebMessageReceived += (_, a) => OnMessage(a.TryGetWebMessageAsString(), a.AdditionalObjects);
        core.Navigate(PageAddress);
    }

    void OnMessage(string message, IReadOnlyList<object>? objects = null)
    {
        var parts = message.Split(':', 3);
        switch (parts[0])
        {
            case "ready":
                _pageReady = true;
                Startup.Step("arayüz tamam");
                foreach (var json in _state.Values) _web.CoreWebView2.PostWebMessageAsJson(json);
                // Yönetici izni penceresi bilgisayar açılırken değil, uygulama görününce sorulur.
                if (_extraStarted) break;
                _extraStarted = true;
                if (_smoke is not null) _extra.Enable();
                _extra.Apply(_settings.WantsFps);
                break;
            case "seen": (_settings.FirstRun, _settings.SeenVersion) = (false, Version); _settings.Save(); PostApp(); break;
            case "sky" when parts.Length == 2 && parts[1].Length == 6 && int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var rgb): PaintCaption(Color.FromArgb(rgb >> 16, rgb >> 8 & 255, rgb & 255)); break;
            case "check": _ = _updater.CheckAsync(); break;
            case "extras-on": _extra.Enable(); break;
            case "fps-retry": _extra.Apply(_settings.WantsFps, true); break;
            case "item": SetItem(message.Split(':', 4)); break;
            case "island-screen": _settings.IslandScreen = message.Split(':', 2)[1]; ApplySettings(); break;
            case "fan-name" when parts.Length == 3 && int.TryParse(parts[1], out var fan) && fan is >= 0 and < 10: SetFanName(fan, parts[2]); break;
            case "page-add": if (parts[^1] == "mini") _settings.AddMiniPage(L.T("Yeni sayfa")); else _settings.AddPage(L.T("Yeni sayfa")); ApplySettings(); break;
            case "page-name" when parts.Length == 3: _settings.RenamePage(parts[1], parts[2]); ApplySettings(); break;
            case "page-move" when parts.Length == 3: _settings.MovePage(parts[1], parts[2] == "1" ? 1 : -1); ApplySettings(); break;
            case "page-remove" when parts.Length == 2: _settings.RemovePage(parts[1]); ApplySettings(); break;
            case "clip-copy" when parts.Length == 2: Post("clipCopied", new { type = "clipCopied", id = parts[1], ok = _clips.Copy(parts[1]) }); break;
            case "clip-pin" when parts.Length == 3: _clips.Pin(parts[1], parts[2] == "1"); break;
            case "clip-delete" when parts.Length == 2: _clips.Remove(parts[1]); break;
            case "clip-clear": _clips.Clear(); break;
            case "clip-days" when parts.Length == 2 && int.TryParse(parts[1], out var days) && days is >= 1 and <= 365: _settings.ClipDays = days; _clips.Expire(days); ApplySettings(); break;
            case "clip-find": { var q = message.Split(':', 2)[^1]; Post("clipFound", new { type = "clipFound", query = q, ids = _clips.Find(q) }); break; }
            case "conv-drop": _desk.Add((objects ?? []).OfType<CoreWebView2File>().Select(f => f.Path).Where(p => p.Length > 0)); break;
            case "conv-pick": PickFiles(this, false); break;
            case "conv-clear": _desk.Clear(); break;
            case "conv-remove" when parts.Length == 2 && int.TryParse(parts[1], out var at): _desk.Remove(at); break;
            case "conv-up" when parts.Length == 2 && int.TryParse(parts[1], out var up): _desk.Up(up); break;
            case "conv-run" when parts.Length == 2: _ = _desk.Run(parts[1]); break;
            case "conv-tool": if (Log.Try("İşlem isteği", null, () => JsonSerializer.Deserialize<ToolJob>(message[10..], Program.Json)) is { Op: not null } job) _ = _desk.RunTool(job); break;
            case "conv-pages" when parts.Length == 3 && int.TryParse(parts[1], out var first) && first >= 0: _ = _desk.LoadPages(first, parts[2], Say); break;
            case "conv-unlock" when message.Split(':', 4) is [_, var token, var locked, var password] && int.TryParse(locked, out var which): _ = _desk.Unlock(which, password, token, Say); break;
            case "conv-open" when parts.Length == 2: _desk.Open(parts[1]); break;
            case "conv-show" when parts.Length == 2: _desk.Show(parts[1]); break;
            case "conv-folder-open": _desk.OpenFolder(); break;
            case "conv-folder": PickFolder(); break;
            case "conv-mb" when parts.Length == 2:
                if (double.TryParse(parts[1].Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out var mb) && mb is >= 0.1 and <= 500) { _settings.ConvertMb = Math.Round(mb, 2); _settings.Save(); }
                OnConvert();
                break;
            case "send-drop": _send.Add((objects ?? []).OfType<CoreWebView2File>().Select(f => f.Path).Where(p => p.Length > 0), PhoneOf(parts)); break;
            case "send-pick": PickFiles(this, true, PhoneOf(parts)); break;
            case "send-on": _ = _send.Start(); break;
            case "send-off": _send.Stop(); break;
            case "send-new": _send.Renew(); break;
            case "send-clear" when PhoneOf(parts) is { } p: _send.Clear(p); break;
            case "send-to" when PhoneOf(parts) is { } p: _send.Choose(p); break;
            case "send-cancel": _send.Cancel(); break;
            case "send-end" when PhoneOf(parts) is { } p: _send.End(p); break;
            case "send-name" when PhoneOf(parts) is { } p && parts.Length > 2: _send.Name(p, message.Split(':', 3)[2]); break;
            case "send-remove" when PhoneOf(parts) is { } p && parts.Length == 3 && int.TryParse(parts[2], out var gone): _send.Remove(p, gone); break;
            case "send-open" when parts.Length == 2: _send.Open(parts[1]); break;
            case "send-show" when parts.Length == 2: _send.Show(parts[1]); break;
            case "send-folder": _send.OpenFolder(); break;
            case "send-net": _send.Use(message.Split(':', 2)[^1]); break;
            case "note-save" when parts.Length == 3: _notes.Save(parts[1], parts[2]); break;
            case "note-pin" when parts.Length == 3: _notes.Pin(parts[1], parts[2] == "1"); break;
            case "note-remove" when parts.Length == 2: _notes.Remove(parts[1]); break;
            // Kaydırırken yalnızca pencere yenilenir, bırakınca kaydedilir.
            case "clear" when parts.Length == 3 && int.TryParse(parts[2], out var clear):
                clear = Math.Clamp(clear, 0, 100);
                if (parts[1] == "mini") { _settings.MiniClear = clear; _mini?.Redraw(); } else { _settings.IslandClear = clear; _island?.Preview(); }
                break;
            case "size" when parts.Length == 3 && int.TryParse(parts[2], out var percent):
                percent = Math.Clamp(percent, Settings.SmallestSize, Settings.LargestSize);
                if (parts[1] == "mini") { _settings.MiniSize = percent; _mini?.Resized(); } else { _settings.IslandSize = percent; _island?.Resized(); }
                break;
            case "slide-save": ApplySettings(); break;
            case "media-watch": WatchMedia(); break;
            case "media-do" when parts.Length == 2: if (parts[1] == "toggle") _media.Toggle(); else if (parts[1] == "next") _media.Next(); if (Environment.TickCount64 - _mediaAsked < 2500) PostMedia(); break;
            case "island-place" when parts.Length == 2 && Settings.Places.Contains(parts[1]): _settings.IslandPlace = parts[1]; ApplySettings(); _island?.Resized(); break;
            case "language" when parts.Length == 2 && parts[1] is ("tr" or "en"): SetLanguage(parts[1]); break;
            case "theme" when parts.Length == 2 && parts[1] is ("normal" or "dark" or "night"): _settings.Theme = parts[1]; ApplySettings(); break;
            case "scene" when parts.Length == 2 && Settings.Scenes.Contains(parts[1]): _settings.Scene = parts[1]; ApplySettings(); break;
            case "tiles" when parts.Length == 2: _settings.TileOrder = [.. parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries).Where(k => k.Length <= 20).Distinct().Take(40)]; ApplySettings(); break;
            case "timer-start" when parts.Length == 3 && double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var seconds): _time.Start((long)(seconds * 1000), parts[2]); break;
            case "timer-pause" when parts.Length == 2: _time.Pause(parts[1]); break;
            case "timer-remove" when parts.Length == 2: _time.RemoveTimer(parts[1]); break;
            case "remind": SaveReminder(message[7..]); break;
            case "remind-remove" when parts.Length == 2: _time.RemoveReminder(parts[1]); break;
            case "due-ok" when parts.Length == 2: Dismiss(parts[1]); break;
            case "due-later" when parts.Length == 2: Dismiss(parts[1], true); break;
            case "notify-test": Notify(L.T("Deneme bildirimi"), L.T("Bildirimler buradan gelecek"), null); break;
            case "extras-off": _extra.Disable(); break;
            case "extras-check": _extra.Check(); break;
            case "install": _ = _updater.InstallAsync(); break;
            case "repo": Process.Start(new ProcessStartInfo(Updater.Repo) { UseShellExecute = true }); break;
            case "set" when parts.Length == 3: Set(parts[1], parts[2] == "1"); break;
            case "game-add" when parts.Length > 1: AddGame(string.Join(':', parts[1..])); break;
            case "game-remove" when parts.Length > 1: _settings.Games.Remove(parts[1]); ApplySettings(); break;
            case "reports-clear": _games.Clear(); break;
        }
    }

    void Set(string name, bool on)
    {
        switch (name)
        {
            case "tray": _settings.Tray = on; break;
            case "mini": _settings.Mini = on; break;
            case "island": _settings.Island = on; break;
            case "islandHide": _settings.IslandHide = on; break;
            case "islandHideFullscreen": _settings.IslandHideFullscreen = on; break;
            case "clip":
                _settings.Clip = on;
                _settings.ClipPaused = false;
                break;
            case "clipPaused": _settings.ClipPaused = on; break;
            case "notifyCorner": _settings.NotifyCorner = on; break;
            case "notifyIsland": _settings.NotifyIsland = on; break;
            case "notifyMini": _settings.NotifyMini = on; break;
            case "notifySound": _settings.NotifySound = on; break;
            case "battery": _settings.Battery = on; _batteryNow.Set(); break;
            case "report": _settings.Report = on; if (!on) _games.Stop(); break;
            case "autostart": Log.Try("Windows ile açılma", 0, () => { Settings.Autostart = on; return 0; }); break;
        }
        ApplySettings();
    }

    // Biçim: item:<liste>:<0|1>:<değer anahtarı>
    void SetItem(string[] p)
    {
        if (p.Length != 4) return;
        List<string> Change(List<string> list, int max) =>
            p[2] != "1" ? [.. list.Where(k => k != p[3])] : list.Contains(p[3]) || list.Count >= max ? list : [.. list, p[3]];
        switch (p[1])
        {
            case "small": _settings.IslandSmall = Change(_settings.IslandSmall, 3); break;
            case var l when l.StartsWith("page-"): _settings.SetPageItems(l[5..], items => Change(items, 40)); break;
        }
        ApplySettings();
    }

    void SetFanName(int fan, string name)
    {
        name = name.Trim();
        var names = new Dictionary<int, string>(_settings.FanNames);
        if (name.Length == 0) names.Remove(fan); else names[fan] = name[..Math.Min(24, name.Length)];
        _settings.FanNames = names;
        ApplySettings();
    }

    void AddGame(string name)
    {
        name = name.Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        if (name.Length is 0 or > 80 || _settings.Games.Count >= 50 || _settings.Games.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
        _settings.Games = [.. _settings.Games, name]; // tarama başka iş parçacığında sürdüğü için liste yerinde değiştirilmez
        ApplySettings();
    }

    void ApplySettings()
    {
        _settings.Save();
        Sky.Theme = _settings.Theme;
        _tray.Visible = _settings.Tray || _hideTray > 0;
        ListenClipboard(_settings.Clip && !_settings.ClipPaused);
        if (_settings.Mini && _mini is null)
        {
            _mini = new MiniWindow(_settings, _clips, _desk, _send, p => PickFiles(null, p), ShowMain, () => Set("mini", false)) { Media = _media, OpenTools = OpenTools, Time = _time, Notices = _notices, OpenTimer = () => OpenPage("timer"), Notes = _notes, OpenNote = OpenNote };
            _mini.Show();
        }
        else if (!_settings.Mini && _mini is not null)
        {
            _mini.Dispose();
            _mini = null;
        }
        if (_settings.Island && _island is null)
        {
            _island = new Island(_settings, _clips, _desk, _send, p => PickFiles(null, p), ShowMain, () => Set("island", false)) { Media = _media, OpenTools = OpenTools, Time = _time, Notices = _notices, OpenTimer = () => OpenPage("timer"), Notes = _notes, OpenNote = OpenNote };
            _island.Show();
        }
        else if (!_settings.Island && _island is not null)
        {
            _island.Dispose();
            _island = null;
        }
        _layoutChanged = true;
        if (!NoticePlace) _notices.DropPassing();
        if (_extraStarted) _extra.Apply(_settings.WantsFps);
        Post("settings", new { type = "settings", _settings.Theme, _settings.Scene, _settings.TileOrder, _settings.NotifyCorner, _settings.NotifyIsland, _settings.NotifyMini, _settings.NotifySound, _settings.Tray, _settings.Mini, _settings.Report, _settings.Battery, autostart = Log.Try("Windows ile açılma", false, () => Settings.Autostart), _settings.Games,
            _settings.MiniPages, _settings.Island, _settings.IslandSmall, _settings.Pages, Settings.MaxPages, _settings.Clip, _settings.ClipPaused, _settings.ClipDays, _settings.IslandHide, _settings.IslandHideFullscreen, _settings.IslandClear, _settings.MiniClear, _settings.IslandSize, _settings.MiniSize, _settings.IslandPlace, fanNames = _settings.FanNames.ToDictionary(x => x.Key.ToString(), x => x.Value),
            islandScreen = _settings.IslandScreen ?? Screen.PrimaryScreen?.DeviceName, screens = Screen.AllScreens.Select((s, i) => new { id = s.DeviceName, name = L.F($"Monitör {i + 1}, {s.Bounds.Width}×{s.Bounds.Height}{(s.Primary ? L.T(", ana") : "")}") }) });
    }

    void ListenClipboard(bool on)
    {
        if (on == _clipListening) return;
        if (on) AddClipboardFormatListener(Handle); else { RemoveClipboardFormatListener(Handle); _clipTimer.Stop(); }
        _clipListening = on;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x031D && _clipListening) { _clipTries = 0; _clipTimer.Stop(); _clipTimer.Start(); } // WM_CLIPBOARDUPDATE
        base.WndProc(ref m);
    }

    void OnClips()
    {
        Post("clips", new { type = "clips", items = _clips.Items.Select(i => new { i.Id, i.Kind, text = i.Kind == "image" ? i.Label : ClipStore.Cut(i.Text, 600), i.Time, i.Pinned, i.Thumb }) });
        _mini?.Redraw();
        _island?.Redraw();
    }

    void OnConvert()
    {
        Post("convert", _desk.State);
        _mini?.Redraw();
        _island?.Redraw();
    }

    /// <summary>Adadan ya da mini pencereden çağrılır: sayfa düzenleme büyük pencerede yapılır.</summary>
    void OpenTools() { ShowMain(); Say(new { type = "tools" }); }

    void OnSend()
    {
        Post("send", _send.State);
        _mini?.Redraw();
        _island?.Redraw();
    }

    // ---- Bildirimler: nereden çıkacağı Ayarlar'da seçilir ----
    /// <summary>Seçilen ve açık olan bir ada ya da mini pencere var mı?</summary>
    bool NoticePlace => _settings.NotifyIsland && _island is not null || _settings.NotifyMini && _mini is not null;

    void OpenPage(string? page) { ShowMain(); if (page is not null) Say(new { type = "open", page }); }

    void Balloon(string title, string text, string? page)
    {
        if (_settings.NotifyCorner != true) return;
        _balloonPage = page;
        if (!_settings.Tray) { _tray.Visible = true; _hideTray = Environment.TickCount64 + 30_000; }
        _tray.ShowBalloonTip(8000, title, text, ToolTipIcon.None);
    }

    /// <summary>Kısa süre görünüp kendiliğinden giden bilgi.</summary>
    void Notify(string title, string text, string? page)
    {
        if (_quitting) return;
        Balloon(title, text, page);
        if (!NoticePlace) return;
        var id = Guid.NewGuid().ToString("N");
        List<(string, Action)> actions = [(L.T("Tamam"), () => _notices.Remove(id))];
        if (page is not null) actions.Add((L.T("Aç"), () => { _notices.Remove(id); OpenPage(page); }));
        _notices.Add(new(id, title, text, false, actions));
    }

    /// <summary>Ada ve mini pencerede "Tamam" denene kadar durur.</summary>
    void Remind(Due d) => _notices.Add(new(d.Id, d.Text, DueText(d), true, [(L.T("Tamam"), () => Dismiss(d.Id)), (L.T("5 dk ertele"), () => Dismiss(d.Id, true))]));
    static string DueText(Due d) => d.Timer ? L.T("Süre doldu") : $"{(d.Late ? L.T("Kaçırılan hatırlatıcı") : L.T("Hatırlatıcı"))}, {TimeDesk.When(d.At)}";

    void Ring(List<Due> due)
    {
        foreach (var d in due) Remind(d);
        if (due.Count == 1) Balloon(due[0].Text, DueText(due[0]), "timer");
        else Balloon(L.F($"{due.Count} hatırlatıcı"), string.Join("\n", due.Take(4).Select(d => d.Text)), "timer");
    }

    void Dismiss(string id, bool later = false)
    {
        if (later) _time.Snooze(id); else _time.Done(id);
        _notices.Remove(id);
    }

    /// <summary>Sağ alttaki bildirimin sesini Windows çalar, iki ses üst üste binmesin.</summary>
    void NoticeSound() { if (_settings.NotifySound && _settings.NotifyCorner != true) PlaySoundW("Notification.Default", 0, 0x00010000 | 0x0001 | 0x00200000); } // SND_ALIAS | SND_ASYNC | SND_SYSTEM

    void OnNotes()
    {
        Post("notes", _notes.State);
        _mini?.Redraw();
        _island?.Redraw();
    }

    /// <summary>Ada ve mini pencereden: null yeni not, boş yazı yalnızca sayfa.</summary>
    void OpenNote(string? id) { ShowMain(); Say(new { type = "note", id }); }

    void OnTime()
    {
        Post("timers", _time.State);
        _mini?.Redraw();
        _island?.Redraw();
    }

    sealed record ReminderForm(string? Id, string? Text, string? At, string? Repeat);
    void SaveReminder(string json)
    {
        var form = Log.Try("Hatırlatıcı isteği", null, () => JsonSerializer.Deserialize<ReminderForm>(json, Program.Json));
        var error = form is not null && DateTime.TryParseExact(form.At, "yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var at) && at.Year is > 2000 and < 2100
            ? _time.Save(form.Id, form.Text, at, form.Repeat ?? "none") : L.T("Gün ve saati seç.");
        Say(new { type = "reminded", error });
    }

    /// <summary>Telefondan dosya geldi. Pencere öndeyse zaten görünüyor, bildirim yalnızca arkadayken çıkar.</summary>
    void OnArrived(List<Arrival> files)
    {
        if (_quitting || Form.ActiveForm == this) return;
        Notify(files.Count == 1 ? L.T("Telefondan dosya geldi") : L.F($"Telefondan {files.Count} dosya geldi"), files.Count == 1 ? Path.GetFileName(files[0].Path) : L.T("QR Transfer klasörüne kaydedildi."), "send");
    }

    /// <summary>"send-…:telefon" iletisindeki telefon.</summary>
    static int? PhoneOf(string[] parts) => parts.Length > 1 && int.TryParse(parts[1], out var id) ? id : null;

    /// <summary>Adadan ya da mini pencereden çağrılınca sahibi yoktur; pencere arkada kalmasın diye görünmez bir üst pencere kullanılır.</summary>
    void PickFiles(Form? owner, bool toPhone, int? phone = null)
    {
        if (!toPhone && _desk.Busy) return;
        using var dialog = new OpenFileDialog { Title = toPhone ? L.T("Telefona gönderilecek dosyaları seç") : L.T("Dönüştürülecek dosyaları seç"), Filter = toPhone ? L.T("Bütün dosyalar|*.*") : Converter.Filter, Multiselect = true };
        using var top = owner is null ? new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen, Size = new Size(1, 1), Opacity = 0, TopMost = true } : null;
        top?.Show();
        top?.Activate();
        if (dialog.ShowDialog(owner ?? top) != DialogResult.OK) return;
        if (toPhone) _send.Add(dialog.FileNames, phone); else _desk.Add(dialog.FileNames);
    }

    void PickFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = L.T("Dönüştürülen dosyalar nereye kaydedilsin?"), UseDescriptionForTitle = true, InitialDirectory = _desk.Folder };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _settings.ConvertFolder = dialog.SelectedPath;
        _settings.Save();
        OnConvert();
    }

    /// <summary>Belgeyi görünmeyen ayrı bir tarayıcı alanında PDF'e yazdırır. Sayfa bellekten verilir, internete çıkamaz.</summary>
    async Task<byte[]> PrintPdf(string html)
    {
        const string address = "https://belge.kanko/";
        var environment = await Browser();
        var controller = await environment.CreateCoreWebView2ControllerAsync(Handle);
        try
        {
            controller.IsVisible = false;
            controller.Bounds = new Rectangle(0, 0, 1200, 900);
            var core = controller.CoreWebView2;
            var page = System.Text.Encoding.UTF8.GetBytes(html);
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, a) => a.Response = a.Request.Uri == address
                ? environment.CreateWebResourceResponse(new MemoryStream(page), 200, "OK", "Content-Type: text/html; charset=utf-8")
                : a.Request.Uri.StartsWith("data:") ? null : environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
            core.NavigationStarting += (_, a) => a.Cancel = a.Uri != address;
            core.NewWindowRequested += (_, a) => a.Handled = true;
            var loaded = new TaskCompletionSource<bool>();
            core.NavigationCompleted += (_, a) => loaded.TrySetResult(a.IsSuccess);
            core.Navigate(address);
            if (!await loaded.Task.WaitAsync(TimeSpan.FromMinutes(1))) throw new ConvertException(L.T("PDF hazırlanamadı."));
            var answer = await core.CallDevToolsProtocolMethodAsync("Page.printToPDF", """{"preferCSSPageSize":true,"printBackground":true}""").WaitAsync(TimeSpan.FromMinutes(3));
            using var json = JsonDocument.Parse(answer);
            return json.RootElement.GetProperty("data").GetBytesFromBase64();
        }
        catch (TimeoutException) { throw new ConvertException(L.T("PDF hazırlanırken yanıt alınamadı.")); }
        finally { controller.Close(); }
    }

    void SensorLoop(int run)
    {
        using var hub = new SensorHub(s => { if (run == _sensorRun) { _step = s; _steps++; } }, _gpuCheck.Skipped);
        hub.Read(); // hız sayaçları ilk okumada boştur
        var gpu = false;
        for (var tick = 0; !_stop.Token.WaitHandle.WaitOne(1000); tick++)
        {
            if (run != _sensorRun) return; // takılmıştı, yerine yenisi başladı
            try
            {
                var open = _gpuReady && !gpu;
                if (open) { gpu = true; _gpuCheck.Opening(true); hub.OpenGpu(); }
                var sample = hub.Read() with { Extra = _extra.Current };
                if (open) _gpuCheck.Opening(false);
                if (_smoke is not null) sample = sample with { Power = new(72, false, false, 200, 14.6) }; // deneme makinesinde pil yok, görünümü örnekle çekilir
                var key = KeyValues.From(sample) with { Fps = ForegroundFps() };
                if (_settings.Report)
                {
                    if (tick % 5 == 0) _games.Scan(GameTracker.RunningProcesses(), _settings.Games, Environment.TickCount64 + Epoch);
                    _games.Add(key, Environment.TickCount64 + Epoch);
                }
                Post("sample", new { type = "sample", data = sample });
                var catalog = WidgetData.Catalog(sample, key, _batteries, _settings.FanName, _time?.Next is { } soon ? TimeDesk.Clock(_time.Left(soon)) : null);
                PostCatalog(catalog);
                List<PageView> Views(List<IslandPage> list) => [.. list.Select(p => new PageView(p.Id, p.Name, WidgetData.Cells(catalog, p.Items), p.Items))];
                var (mini, small, pages) = (Views(_settings.MiniPages), WidgetData.Cells(catalog, _settings.IslandSmall), Views(_settings.Pages));
                var changed = _layoutChanged;
                _layoutChanged = false;
                var now = tick;
                Ui(() =>
                {
                    // Oyun açıkken camın bulanıklığı kapanır, ekran kartına iş çıkmaz.
                    var glass = !(_settings.Report && _games.Active is not null) && !Overlay.Fullscreen();
                    foreach (var o in new Overlay?[] { _mini, _island }) if (o is not null) o.Glass = glass;
                    _mini?.Set(mini, changed);
                    _island?.Set(small, pages, changed);
                    if (now % 600 == 599) _clips.Expire(_settings.ClipDays);
                    if (now % 3 != 0) return;
                    _mini?.KeepOnTop();
                    _island?.KeepOnTop();
                    _tray.Text = TrayText(key);
                });
            }
            catch (Exception e) { Log.Error("Örnekleme", e); }
        }
    }

    // Ayarlar sayfası seçilebilir değerlerin listesini buradan alır; yalnızca liste değişince gönderilir.
    void PostCatalog(List<WidgetItem> catalog)
    {
        var items = catalog.Select(i => new { i.Key, i.Name, i.Sensors, group = i.Group is "date" or "countdown" ? "time" : i.Group.StartsWith("vol:") ? i.Group : i.Group.Split(':')[0] }).ToList();
        var json = JsonSerializer.Serialize(items, Program.Json);
        if (json == _catalog) return;
        _catalog = json;
        Post("widgets", new { type = "widgets", items });
    }

    double? ForegroundFps()
    {
        if (_extra.Fps is not { } fps) return null;
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        return fps.TryGetValue(pid, out var v) && v >= 1 ? v : null;
    }

    // Saat ayarı değişse de süreler bozulmasın diye açılıştaki fark sabit tutulur.
    static readonly long Epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Environment.TickCount64;

    static string TrayText(KeyValues v) =>
        "Kanko Desktop" + (v.GpuTemp is { } g ? L.F($"\nEkran kartı {g:0} °C") : "") + (v.CpuTemp is { } c ? L.F($"\nİşlemci {c:0} °C") : L.F($"\nİşlemci %{v.CpuLoad:0}"));

    void BatteryLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            var devices = _settings.Battery ? Log.Try("Piller", [], Batteries.Read) : [];
            _batteries = devices;
            Post("battery", new { type = "battery", devices });
            // Uyuyan cihaz uyanınca değer çabuk gelsin; yanıt varken cihazı boşuna meşgul etme.
            _batteryNow.WaitOne(TimeSpan.FromSeconds(devices.Any(d => !d.Online) ? 30 : 120));
        }
    }

    void OnGame(GameReport? finished)
    {
        PostReports();
        if (finished is null) return;
        Ui(() => Notify(L.F($"{finished.Game} raporu"), GameTracker.Summary(finished), "game"));
    }

    // Genel bakış açıkken sayfa saniyede bir sorar; sormayı bırakınca ona bir şey gönderilmez.
    long _mediaAsked = -10000;
    (Bitmap? From, string? Data) _mediaArt;
    void WatchMedia()
    {
        var first = Environment.TickCount64 - _mediaAsked > 2500;
        _mediaAsked = Environment.TickCount64;
        if (_media.Touch() && first) PostMedia();
    }
    void PostMedia()
    {
        var n = _media.Now;
        if (!ReferenceEquals(n?.Art, _mediaArt.From)) _mediaArt = (n?.Art, n?.Art is { } art ? Log.Try("Kapak resmi", null, () => { using var m = new MemoryStream(); art.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); return Convert.ToBase64String(m.ToArray()); }) : null);
        Post("media", new { type = "media", app = n?.App, title = n?.Title, artist = n?.Artist, runs = n?.Runs ?? false, canToggle = n?.CanToggle ?? false, canNext = n?.CanNext ?? false, art = _mediaArt.Data });
    }

    void PostReports() => Post("reports", new { type = "reports", active = _games.Active, items = _games.Reports });

    async Task UpdateLoop()
    {
        Startup.Step("güncelleme denetimi…");
        while (!_stop.IsCancellationRequested)
        {
            await _updater.CheckAsync();
            Startup.Step("güncelleme denetimi tamam");
            try { await Task.Delay(TimeSpan.FromHours(4), _stop.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Otomatik test: tepside başlar, sonra pencereyi açar, sayfaların yazılarını ve görüntüsünü kaydeder.</summary>
    async Task SmokeAsync(string file)
    {
        await Task.Delay(4000);
        ShowMain();
        // Pano: yazı, link, resim kaydedilmeli; parola yöneticisi işareti taşıyan kaydedilmemeli.
        async Task Put(DataObject d) { Clipboard.SetDataObject(d, true, 10, 100); await Task.Delay(700); }
        Set("clip", true);
        await Put(new DataObject(DataFormats.UnicodeText, "Sayın müvekkil,\r\nduruşma günü 14 Ocak saat 10.30"));
        await Put(new DataObject(DataFormats.UnicodeText, "https://github.com/LibertasPopuli/Kanko-Desktop"));
        var hidden = new DataObject(DataFormats.UnicodeText, "GIZLI-PAROLA");
        hidden.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream([0, 0, 0, 0]));
        await Put(hidden);
        hidden = new DataObject(DataFormats.UnicodeText, "GIZLI-PAROLA-2");
        hidden.SetData("CanIncludeInClipboardHistory", new MemoryStream([0, 0, 0, 0]));
        await Put(hidden);
        using (var picture = new Bitmap(320, 200))
        {
            using (var g = Graphics.FromImage(picture)) { g.Clear(Color.SteelBlue); g.FillEllipse(Brushes.Gold, 110, 50, 100, 100); }
            var d = new DataObject(); d.SetImage(picture);
            await Put(d);
        }
        if (_clips.Items.LastOrDefault() is { } first) { _clips.Pin(first.Id, true); _clips.Copy(first.Id); await Task.Delay(700); }
        var clipLog = string.Join("|", _clips.Items.Select(i => $"{i.Kind}:{i.Label}:{i.Pinned}")) + "\nPANO GERI: " + Clipboard.GetText().ReplaceLineEndings(" / ");
        await Task.Delay(36000);
        async Task<string> Text() => JsonSerializer.Deserialize<string>(await _web.CoreWebView2.ExecuteScriptAsync("document.body.innerText"))!;
        using (var f = File.Create(file))
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
        async Task Shot(string name)
        {
            using var full = new MemoryStream();
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full);
            using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3); // günlüğe sığsın
            small.Save(Path.Combine(Path.GetDirectoryName(file)!, name), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        async Task<string> Visit(string script, string? shot = null)
        {
            await _web.CoreWebView2.ExecuteScriptAsync(script);
            await Task.Delay(1300);
            if (shot is not null) await Shot(shot);
            return "\n---- " + script + "\n" + await Text();
        }
        // Karşılama ekranları: düğmeler doğru sayfaya götürmeli, sürüm görüldü diye kaydedilmeli.
        _settings.SeenVersion = "1.6.0";
        var welcome = await Visit("app.seen = '1.6.0'; welcome()", "yenilik.png");
        welcome += await Visit("document.getElementById('w-first').click()");
        welcome += $"\nGORULDU={_settings.SeenVersion == Version}";
        welcome += await Visit("app.first = true; welcome()") + await Visit("document.getElementById('w-first').click()", "kilavuz.png");
        File.WriteAllText(file + ".karsilama.txt", welcome);
        var text = await Visit("open('home')", "ana.png") + await Visit("open('hw')", "donanim.png") + await Visit("open('cpu')") + await Visit("open('sensors')");
        foreach (var page in new[] { "apps", "battery", "game", "clip", "timer", "notes", "convert", "send", "mini", "island", "settings", "look", "devices" }) text += await Visit($"open('{page}')", page is "apps" or "island" ? page + ".png" : null);
        // Kutu büyüyüp yerine dönmeli.
        text += "\nBUYUME=" + await Visit("open('apps'); document.getElementById('w-hw').click()") + await Visit("document.getElementById('back').click()");
        text += "\nYERINDE=" + await _web.CoreWebView2.ExecuteScriptAsync("app.page + ' ' + document.querySelectorAll('.ghost').length");
        File.WriteAllText(file + ".pano.txt", "PANO: " + clipLog);
        File.WriteAllText(file + ".txt", text);
        void Save(Overlay? o, string name) => o?.LastFrame?.Save(Path.Combine(Path.GetDirectoryName(file)!, name));
        foreach (var o in new Overlay?[] { _mini, _island }) if (o is not null) { o.KeepFrames = true; o.Redraw(); }
        Save(_mini, "mini.png");
        Save(_island, "ada-kucuk.png");
        if (_island is not null) { _island.ForceOpen = true; await Task.Delay(1500); Save(_island, "ada-buyuk.png"); _island.ShowPage(1); await Task.Delay(1200); Save(_island, "ada-pano.png"); }
        await GlassTest(Path.GetDirectoryName(file)!);
        if (_island is not null) File.WriteAllText(file + ".fare.txt", "FARE: " + await MouseTest(_island));
        await _web.CoreWebView2.ExecuteScriptAsync("open('clip')");
        await Task.Delay(1500);
        await Shot("pano-sayfasi.png");
        if (_island is not null) File.WriteAllText(file + ".donusum.txt", "DONUSUM: " + await ConvertTest(_island, Path.GetDirectoryName(file)!));
        if (_island is not null) { File.WriteAllText(file + ".qr.txt", "QR: " + await TransferTest(_island, Path.GetDirectoryName(file)!)); await Shot("qr-sayfasi.png"); }
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".zaman.txt", "ZAMAN: " + await TimeTest(_island, _mini, Path.GetDirectoryName(file)!));
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".not.txt", "NOT: " + await NoteTest(_island, _mini, Path.GetDirectoryName(file)!));
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".medya.txt", "MEDYA: " + await MediaTest(_island, _mini, Path.GetDirectoryName(file)!));
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".koyu.txt", "KOYU: " + await DarkTest(_island, _mini, Path.GetDirectoryName(file)!));
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".ust.txt", "UST: " + await TopTest(_island, _mini, Path.GetDirectoryName(file)!));
        File.WriteAllText(file + ".manzara.txt", "MANZARA: " + await SceneTest(Path.GetDirectoryName(file)!));
        if (_island is not null && _mini is not null) File.WriteAllText(file + ".yer.txt", "YER: " + await PlaceTest(_island, _mini, Path.GetDirectoryName(file)!));
        File.WriteAllText(file + ".dil.txt", "DIL: " + await LangTest(Path.GetDirectoryName(file)!));
        File.WriteAllText(file + ".fps.txt", "FPS: " + await FpsOffTest(Path.GetDirectoryName(file)!));
        Quit();
    }

    /// <summary>Otomatik test: FPS kaldırılınca sensörler açık kalsa da Windows'taki kayıt gerçekten durmalı; sensörler kapanınca kurulu sürücü hatırlatılmalı.</summary>
    async Task<string> FpsOffTest(string folder)
    {
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        static bool Counting() => Microsoft.Diagnostics.Tracing.Session.TraceEventSession.GetActiveSessionNames().Contains("KankoFps");
        static bool Helper() => System.Diagnostics.Process.GetProcessesByName("KankoPCHardware").Length > 1;
        var before = Counting() && _extra.Fps is not null && _extra.Current is not null && Helper();
        static List<IslandPage> Without(List<IslandPage> list) => [.. list.Select(p => p with { Items = [.. p.Items.Where(i => i != "fps")] })];
        (_settings.IslandSmall, _settings.Pages, _settings.MiniPages) = ([.. _settings.IslandSmall.Where(i => i != "fps")], Without(_settings.Pages), Without(_settings.MiniPages));
        ApplySettings();
        await Task.Delay(4000);
        var stopped = !Counting() && _extra.Fps is null;
        var kept = Helper() && _extra.Current is not null;
        var quiet = await Js("open('devices'); String(document.getElementById('driver-note').innerText.includes('hâlâ kurulu'))") == "false";
        await Js("send('extras-off'); 1");
        await Task.Delay(5000);
        var told = await Js("String(document.getElementById('driver-note').innerText.includes('hâlâ kurulu'))") == "true";
        using (var full = new MemoryStream())
        {
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full); using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3);
            small.Save(Path.Combine(folder, "surucu.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        var ended = !Helper();
        return $"{(before && stopped && kept && quiet && told && ended ? "TAMAM" : "HATA")} sayiyordu={before} durdu={stopped} sensorlerKaldi={kept} sessizdi={quiet} hatirlatti={told} yardimciKapandi={ended}";
    }

    /// <summary>Otomatik test: Ayarlar'dan seçilen koyu görünüm sayfada, adada ve mini pencerede aynı anda uygulanmalı, kaydedilmeli, geri alınınca eskisi gibi olmalı.</summary>
    async Task<string> DarkTest(Island island, MiniWindow mini, string folder)
    {
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        async Task<string> Pick(string theme) { await Js($"open('look'); document.getElementById('theme-{theme}').click()"); await Task.Delay(900); return await Js("document.documentElement.classList.contains('dark') + ' ' + document.getElementById('theme-" + theme + "').getAttribute('aria-pressed')"); }
        static int Light(Overlay o) { o.Redraw(); using var b = new Bitmap(o.LastFrame!); long sum = 0; var n = 0; for (var y = 4; y < b.Height - 4; y += 3) for (var x = 24; x < b.Width - 24; x += 3) { var c = b.GetPixel(x, y); sum += c.R + c.G + c.B; n++; } return (int)(sum / Math.Max(1, n) / 3); }
        // Sayfanın ve pencerelerin hesabı ayrı yazılı: iki taraf aynı rengi bulmalı.
        async Task<bool> Same() { var s = Sky.Now(); var js = await Js("(() => { const c = sky.look(sky.sun(new Date()).alt); return c[0].concat(c[11]).join(' '); })()"); var a = js.Split(' ').Select(int.Parse).ToArray(); var b = new[] { s.Top.R, s.Top.G, s.Top.B, s.Glass.R, s.Glass.G, s.Glass.B }; return a.Length == 6 && a.Zip(b).All(p => Math.Abs(p.First - p.Second) <= 3); }
        island.ForceOpen = true; island.ShowPage(0); await Task.Delay(1200);
        var first = _settings.Theme; var normal = await Pick("normal"); int i0 = Light(island), m0 = Light(mini); var same0 = await Same();
        var dark = await Pick("dark"); int i1 = Light(island), m1 = Light(mini); var same1 = await Same(); var saved = Settings.Load().Theme;
        island.LastFrame?.Save(Path.Combine(folder, "ada-koyu.png")); mini.LastFrame?.Save(Path.Combine(folder, "mini-koyu.png"));
        var night = await Pick("night"); var expected = Sky.Altitude(DateTimeOffset.Now) < -.83; var nightOk = Sky.Dark == expected && night == (expected ? "true true" : "false true");
        var back = await Pick("normal");
        var ok = first == "normal" && normal == "false true" && dark == "true true" && i1 < i0 && m1 < m0 && same0 && same1 && nightOk && back == "false true" && Math.Abs(Light(island) - i0) < 6 && !Sky.Dark;
        return (ok ? "TAMAM" : "HATA") + $" ilk={first} normal={normal} koyu={dark} gece={night}/{expected} geri={back} ada={i0}>{i1} mini={m0}>{m1} aynirenk={same0},{same1} kayit={saved}";
    }

    /// <summary>Otomatik test: sayfa yuvarlakları sayfanın boyu değişse de aynı yerde durmalı; saydamlık çubuğu yalnızca kendi penceresini değiştirmeli ve kaydedilmeli.</summary>
    async Task<string> TopTest(Island island, MiniWindow mini, string folder)
    {
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        List<IslandPage> Set(string k) => [new(k + "1", "Genel", ["time"]), new(k + "2", "Zamanlayıcı uzun", ["cpuLoad", "memLoad", "date", WidgetData.Timer]), new(k + "3", "Pano", [WidgetData.Clip, WidgetData.Send])];
        (_settings.Pages, _settings.MiniPages, _settings.LastPage, _settings.MiniLastPage) = (Set("a"), Set("m"), "a1", "m1");
        ApplySettings();
        island.ForceOpen = true;
        await Task.Delay(1800);
        // Aynı yuvarlağın yeri: 1. ve 2. sayfadayken 3. sayfanın yuvarlağı, 2. ve 3. sayfadayken 1. sayfanınki.
        async Task<bool> Still(Overlay o, Func<string, Point> center, string k)
        {
            var spots = new List<(Point First, Point Last, int Height)>();
            for (var i = 0; i < 3; i++) { o.ShowPage(i); await Task.Delay(1200); spots.Add((center($"tab:{k}1"), center($"tab:{k}3"), o.LastFrame!.Height)); }
            static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) <= 2 && Math.Abs(a.Y - b.Y) <= 1;
            return Near(spots[0].Last, spots[1].Last) && Near(spots[1].First, spots[2].First) && spots.Select(s => s.Height).Distinct().Count() == 3 && spots[0].Last.Y < o.Top + 60;
        }
        Cursor.Position = new Point(5, Screen.PrimaryScreen!.Bounds.Bottom - 5);
        var adaStill = await Still(island, island.HitCenter, "a");
        var miniStill = await Still(mini, mini.HitCenter, "m");
        static int Alpha(Overlay o) { o.Redraw(); using var b = new Bitmap(o.LastFrame!); long sum = 0; var n = 0; for (var y = 6; y < b.Height - 6; y += 3) for (var x = 24; x < b.Width - 24; x += 3) { sum += b.GetPixel(x, y).A; n++; } return (int)(sum / n); }
        async Task Slide(string page, string kind, int value) { await Js($"open('{page}'); (() => {{ const e = document.getElementById('{kind}-clear'); e.value = {value}; e.dispatchEvent(new Event('input')); e.dispatchEvent(new Event('change')); }})()"); await Task.Delay(700); }
        island.ShowPage(1); mini.ShowPage(1);
        await Task.Delay(900);
        using var back = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds, TopMost = true, BackColor = Color.White };
        back.Paint += (_, e) => { for (var y = 0; y < back.Height; y += 22) e.Graphics.DrawString("Beyaz bir belge üzerinde siyah yazılar, ada ve mini pencere arkasını ne kadar gösteriyor. Beyaz bir belge üzerinde siyah yazılar.", Font, Brushes.Black, 20, y); };
        back.Height -= 60;
        async Task Shoot(string name)
        {
            back.Show(); mini.KeepOnTop(); island.KeepOnTop();
            await Task.Delay(700);
            var flag = Path.Combine(folder, name + ".cek");
            File.WriteAllText(flag, "");
            for (var i = 0; i < 40 && File.Exists(flag); i++) await Task.Delay(100);
            back.Hide();
        }
        int a0 = Alpha(island), m0 = Alpha(mini);
        await Shoot("saydam-30");
        await Slide("island", "island", 80);
        int a1 = Alpha(island), m1 = Alpha(mini);
        await Slide("mini", "mini", 100);
        int a2 = Alpha(island), m2 = Alpha(mini);
        await Shoot("saydam-80-100");
        var saved = Settings.Load() is { IslandClear: 80, MiniClear: 100 };
        await Slide("island", "island", 0); await Slide("mini", "mini", 60);
        int a3 = Alpha(island), m3 = Alpha(mini);
        await Shoot("saydam-0-60");
        await Slide("island", "island", 30); await Slide("mini", "mini", 30);
        var back30 = Math.Abs(Alpha(island) - a0) <= 2 && Math.Abs(Alpha(mini) - m0) <= 2;
        var ok = adaStill && miniStill && a1 < a0 - 40 && Math.Abs(m1 - m0) <= 2 && Math.Abs(a2 - a1) <= 2 && m2 < m0 - 60 && saved && a3 > 245 && m3 < m0 && m3 > m2 && back30;
        return (ok ? "TAMAM" : "HATA") + $" adaSabit={adaStill} miniSabit={miniStill} ada={a0}>{a1}>{a2}>{a3} mini={m0}>{m1}>{m2}>{m3} kayit={saved} geri={back30} destek={Overlay.Effects}";
    }

    /// <summary>Otomatik test: her manzara seçilince arkada o çizilmeli ve kaydedilmeli; başka hiçbir ayar değişmemeli.</summary>
    async Task<string> SceneTest(string folder)
    {
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        var log = ""; var ok = _settings.Scene == "mountain";
        var before = Settings.Load(); before.Scene = "";
        foreach (var scene in Settings.Scenes.Skip(1).Append("mountain"))
        {
            await Js($"open('look'); document.getElementById('scene-{scene}').click()");
            await Task.Delay(500);
            var seen = await Js("[document.querySelector('#scene svg').dataset.scene, document.querySelectorAll('#scene svg').length, document.querySelector('.scenes [aria-pressed=true]').id, document.querySelectorAll('.scenes svg').length, localStorage.getItem('scene')].join(' ')");
            var after = Settings.Load();
            var good = seen == $"{scene} 1 scene-{scene} 4 {scene}" && after.Scene == scene;
            after.Scene = ""; good &= JsonSerializer.Serialize(after) == JsonSerializer.Serialize(before);
            ok &= good; log += $" {scene}={(good ? "+" : "HATA[" + seen + "]")}";
            using var full = new MemoryStream();
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full); using var small = new Bitmap(page, page.Width / 2, page.Height / 2);
            small.Save(Path.Combine(folder, $"manzara-{scene}.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        return (ok ? "TAMAM" : "HATA") + log;
    }

    /// <summary>Otomatik test: ada altı yerde de ekranda kalmalı, altta yuvarlakları sabit durmalı; boyut çubuğu yalnızca kendi penceresini değiştirmeli; ana pencerenin yeri kaydedilmeli.</summary>
    async Task<string> PlaceTest(Island island, MiniWindow mini, string folder)
    {
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        List<IslandPage> Set(string k) => [new(k + "1", "Genel", ["time"]), new(k + "2", "Zamanlayıcı", ["cpuLoad", "memLoad", "date", WidgetData.Timer]), new(k + "3", "Pano", [WidgetData.Clip, WidgetData.Send])];
        var screen = Screen.PrimaryScreen!;
        var area = screen.WorkingArea;
        (_settings.Pages, _settings.MiniPages, _settings.LastPage, _settings.MiniLastPage) = (Set("y"), Set("z"), "y1", "z1");
        ApplySettings();
        await Js("open('island')");
        Cursor.Position = new Point(area.X + 3, area.Y + area.Height / 2);
        var log = "";
        var ok = true;
        void Test(string name, bool good, string detail = "") { ok &= good; log += $" {name}={(good ? "+" : "HATA")}{detail}"; }
        using var back = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = area, TopMost = true, BackColor = Color.SteelBlue };
        foreach (var place in Settings.Places)
        {
            await Js($"document.getElementById('place-{place}').click()");
            island.ForceOpen = false; island.ShowPage(0);
            await Task.Delay(900);
            var small = island.Drawn;
            island.ForceOpen = true;
            await Task.Delay(800);
            // Yuvarlakların yeri sayfadan sayfaya değişmemeli.
            var spots = new List<Point>(); var boxes = new List<Rectangle>();
            for (var i = 0; i < 3; i++) { if (i > 0) { island.ShowPage(i); await Task.Delay(700); } spots.Add(island.HitCenter(i == 0 ? "tab:y3" : "tab:y1")); boxes.Add(island.Drawn); }
            var last = island.LastFrame!;
            var low = place.StartsWith("bottom");
            bool Side(Rectangle r) => place.EndsWith("left") ? r.Left - area.Left is >= 0 and < 40 : place.EndsWith("right") ? area.Right - r.Right is >= 0 and < 200 && (low || area.Right - r.Right >= 138) : Math.Abs(r.Left + r.Width / 2 - screen.Bounds.Left - screen.Bounds.Width / 2) <= 1;
            bool Edge(Rectangle r) => low ? area.Bottom - r.Bottom is >= 0 and < 12 : r.Top - screen.Bounds.Top is >= 0 and < 12;
            var fits = boxes.Append(small).All(r => Side(r) && Edge(r) && screen.Bounds.Contains(r)) && small.Height < boxes[0].Height;
            var still = Math.Abs(spots[1].Y - spots[2].Y) <= 1 && Math.Abs(spots[1].X - spots[2].X) <= 1 && Math.Abs(spots[0].Y - spots[1].Y) <= 1 && (low ? area.Bottom - spots[1].Y < 60 : spots[1].Y - screen.Bounds.Top < 60);
            Test(place, fits && still && _settings.IslandPlace == place && Settings.Load().IslandPlace == place, fits && still ? "" : $"[{small} {string.Join(' ', boxes)} {string.Join(' ', spots)}]");
            last.Save(Path.Combine(folder, $"yer-{place}.png"));
        }
        async Task Shoot(string name)
        {
            back.Show(); mini.KeepOnTop(); island.KeepOnTop();
            await Task.Delay(500);
            var flag = Path.Combine(folder, name + ".tam");
            File.WriteAllText(flag, "");
            for (var i = 0; i < 40 && File.Exists(flag); i++) await Task.Delay(100);
            back.Hide();
        }
        // Altta gerçek fareyle: adanın üstünde bekleyince açılır, çekilince kapanır.
        island.ForceOpen = false; island.ShowPage(0);
        await Js("document.getElementById('place-bottom').click()");
        await Task.Delay(900);
        var closed = !island.IsOpen;
        var at = island.Drawn;
        Cursor.Position = new Point(at.Left + at.Width / 2, at.Top + at.Height / 2);
        await Task.Delay(1000);
        var opened = island.IsOpen;
        Cursor.Position = island.HitCenter("tab:y2"); await Task.Delay(250);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0); await Task.Delay(800);
        var turned = _settings.LastPage == "y2" && island.IsOpen;
        await Shoot("yer-alt");
        Cursor.Position = new Point(area.X + 3, area.Y + area.Height / 3);
        await Task.Delay(1000);
        Test("fare", closed && opened && turned && !island.IsOpen, $"({closed},{opened},{turned},{!island.IsOpen})");

        // Boyut: her çubuk yalnızca kendi penceresini büyütür; sağ yarıdaki mini pencerenin sağ kenarı yerinde kalır.
        async Task Slide(string page, string kind, int value) { await Js($"open('{page}'); (() => {{ const e = document.getElementById('{kind}-size'); e.value = {value}; e.dispatchEvent(new Event('input')); e.dispatchEvent(new Event('change')); }})()"); await Task.Delay(700); }
        await Js("document.getElementById('place-top-left').click()");
        island.ForceOpen = true; mini.ShowPage(1); await Task.Delay(1000);
        Rectangle i0 = island.Drawn, m0 = mini.Drawn;
        await Slide("island", "island", 150); Rectangle i1 = island.Drawn, m1 = mini.Drawn;
        await Slide("mini", "mini", 150); Rectangle i2 = island.Drawn, m2 = mini.Drawn;
        await Shoot("boyut-150");
        await Slide("mini", "mini", 70); await Slide("island", "island", 70); Rectangle i3 = island.Drawn, m3 = mini.Drawn;
        await Shoot("boyut-70");
        var kept = Settings.Load() is { IslandSize: 70, MiniSize: 70 };
        await Slide("mini", "mini", 100); await Slide("island", "island", 100); Rectangle i4 = island.Drawn, m4 = mini.Drawn;
        static bool Times(Rectangle a, Rectangle b, double k) => Math.Abs(b.Height - a.Height * k) <= a.Height * .04 && b.Width / (double)a.Width is var w && Math.Abs(w - k) < .1;
        static bool Same(Rectangle a, Rectangle b) => Math.Abs(a.Width - b.Width) <= 12 && Math.Abs(a.Height - b.Height) <= 2;
        Test("boyut", Times(i0, i1, 1.5) && Same(m0, m1) && Same(i1, i2) && Times(m0, m2, 1.5) && Math.Abs(m2.Right - m0.Right) <= 1 && Times(i0, i3, .7) && Times(m0, m3, .7) && kept && Same(i0, i4) && Same(m0, m4), $"(ada {i0.Size}>{i1.Size}>{i3.Size}>{i4.Size} mini {m0}>{m2}>{m3}>{m4} kayit {kept})");
        await Js("open('island'); document.getElementById('place-top').click()");

        // Ana pencere: yeri, boyu ve büyütülmüş hâli kaydedilip geri gelmeli.
        ShowMain();
        await Task.Delay(500);
        var wide = new Rectangle(area.X + 37, area.Y + 21, MinimumSize.Width + 60, MinimumSize.Height + 20);
        Bounds = wide; wide = Bounds; RememberPlace();
        var first = Settings.Load().Window == new WindowPlace(wide.X, wide.Y, wide.Width, wide.Height, false);
        WindowState = FormWindowState.Maximized; await Task.Delay(400);
        var max = Settings.Load().Window == new WindowPlace(wide.X, wide.Y, wide.Width, wide.Height, true);
        WindowState = FormWindowState.Normal; await Task.Delay(300);
        Bounds = new Rectangle(area.X, area.Y, MinimumSize.Width, MinimumSize.Height);
        _settings.Window = new(wide.X, wide.Y, wide.Width, wide.Height, false); RestorePlace();
        Test("pencere", first && max && Bounds == wide, $"({first},{max},{Bounds == wide} {wide})");
        return (ok ? "TAMAM" : "HATA") + log;
    }

    /// <summary>Otomatik test: Ayarlar'dan İngilizce seçilince sayfa, ada, mini pencere, tepsi ve telefon sayfası değişmeli; ayarlar ve kullanıcının adları kalmalı, Türkçeye dönülebilmeli.</summary>
    async Task<string> LangTest(string folder)
    {
        async Task<string> Js(string script) => JsonSerializer.Deserialize<JsonElement>(await _web.CoreWebView2.ExecuteScriptAsync(script)).ToString();
        async Task Pick(string language)
        {
            await Js($"open('settings'); document.getElementById('lang-{language}').click()");
            for (var i = 0; i < 40 && !(_pageReady && await Js("document.documentElement.lang + (typeof app === 'object' && app.settled)") == language + "true"); i++) await Task.Delay(250);
            await Task.Delay(2500);
        }
        _settings.Theme = "normal";
        _settings.Pages = [new("genel", "Genel", ["cpuLoad", "memLoad", "date", WidgetData.Send]), new("p", "Dosyam", [WidgetData.Clip]), new("n", "Notlar", [WidgetData.Notes, WidgetData.Timer])];
        _settings.MiniPages = [new("mini", "Genel", ["time", "date", "cpuLoad", "memLoad", WidgetData.Convert, WidgetData.Timer])];
        ApplySettings();
        var (cpu, clips, tiles) = (_settings.Mini, _settings.Clip, string.Join(',', _settings.TileOrder));
        await Pick("en");
        foreach (var o in new Overlay?[] { _mini, _island }) if (o is not null) { o.KeepFrames = true; o.Redraw(); }
        if (_island is not null) { _island.ForceOpen = true; _island.ShowPage(0); await Task.Delay(1500); _island.Redraw(); _island.LastFrame?.Save(Path.Combine(folder, "ada-en.png")); }
        _mini?.Redraw(); _mini?.LastFrame?.Save(Path.Combine(folder, "mini-en.png"));
        var menu = string.Join(" / ", _tray.ContextMenuStrip!.Items.Cast<ToolStripItem>().Select(i => i.Text));
        var text = await Js("document.querySelector('#page').innerText.includes('Run in the tray') + ' ' + document.querySelector('#lang-en').getAttribute('aria-pressed')");
        // Uygulamanın kendi yazılarında Türkçe kalmamalı; notlar, pano, dosya ve cihaz adları kullanıcınındır.
        var left = await Js("""
            (() => { const own = ['Türkçe', 'Dosyam'], out = new Set();
              for (const k of ['home', 'hw', 'cpu', 'gpu', 'mem', 'disk', 'fans', 'net', 'battery', 'sensors', 'parts', 'game', 'timer', 'mini', 'island', 'settings', 'look', 'devices']) { open(k);
                const w = document.createTreeWalker(document.body, 4);
                while (w.nextNode()) { const e = w.currentNode.parentElement, t = w.currentNode.data.trim(); if (/SCRIPT|STYLE/.test(e.tagName) || e.closest('.clips') || own.includes(t)) continue; if (/[çğıöşüÇĞİÖŞÜ]|undefined|NaN|\{\d\}/.test(t)) out.add(k + ': ' + t.slice(0, 60)); } }
              open('settings'); return [...out].join(' | '); })()
            """);
        await Task.Delay(700);
        using (var full = new MemoryStream())
        {
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full);
            using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3);
            small.Save(Path.Combine(folder, "ayarlar-en.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        var saved = Settings.Load();
        var english = $"sayfa={text} menu={menu} adlar={string.Join(',', _settings.Pages.Select(p => p.Name))} sayi={WidgetData.F(45, "", "%")} kayit={saved.Language} kaldi={saved.Mini == cpu && saved.Clip == clips && string.Join(',', saved.TileOrder) == tiles}";
        var ok = text == "true true" && menu.Contains("Exit") && _settings.Pages is [{ Name: "General" }, { Name: "Dosyam" }, ..] && WidgetData.F(45, "", "%") == "45%" && left == "" && _mini is not null && _island is not null;
        await Pick("tr");
        var back = await Js("document.querySelector('#page').innerText.includes('Tepside çalış')") + " " + _settings.Pages[0].Name + " " + _tray.ContextMenuStrip!.Items[^1].Text;
        return (ok && back is "True Genel Çıkış" or "true Genel Çıkış" ? "TAMAM " : "HATA ") + english + $" kalan=[{left}] geri={back}";
    }

    /// <summary>Otomatik test: sayfada yazılan not adada ve mini pencerede okunmalı, kopyalanmalı, düzenlemeye açılmalı; kutu sırası kalmalı.</summary>
    async Task<string> NoteTest(Island island, MiniWindow mini, string folder)
    {
        void Save(Overlay o, string name) { o.Redraw(); o.LastFrame?.Save(Path.Combine(folder, name)); }
        async Task Click(Point at) { Cursor.Position = at; mouse_event(0x0001, 1, 0, 0, 0); await Task.Delay(250); mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0); await Task.Delay(700); }
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        _settings.Pages = [new("genel", "Genel", ["cpuLoad"]), new("n", "Notlar", [WidgetData.Notes])];
        _settings.MiniPages = [new("mini", "Genel", ["time"]), new("mn", "Notlar", [WidgetData.Notes])];
        (_settings.LastPage, _settings.MiniLastPage) = ("n", "mn");
        ApplySettings();
        island.ForceOpen = true;
        await Js("open('notes'); openNote(null); document.execCommand('insertText', false, 'Alınacaklar'); openNote(null); document.execCommand('insertText', false, 'Duruşma hazırlığı: 3 iş\\nTanık listesini güncelle\\nBilirkişi raporuna itirazı yazdır'); 1");
        await Task.Delay(1500);
        var log = $"yazildi={_notes.Items is [{ Title: "Duruşma hazırlığı: 3 iş" }, { Text: "Alınacaklar" }]} kaydedildi={await Js("document.querySelector('.notebar .info').textContent === 'Kaydedildi'")}";
        if (_notes.Items.Count == 0) return log;
        var note = _notes.Items[0];
        using (var full = new MemoryStream())
        {
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full);
            using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3);
            small.Save(Path.Combine(folder, "not-sayfasi.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        Save(island, "ada-notlar.png");
        await Click(mini.HitCenter("note:" + note.Id));
        Save(mini, "mini-not.png");
        await Click(mini.HitCenter("note-back"));
        Save(mini, "mini-notlar.png");
        await Click(island.HitCenter("note:" + note.Id));
        await Click(island.HitCenter("note-copy"));
        log += $" kopyalandi={Clipboard.GetText().ReplaceLineEndings("\n") == note.Text.ReplaceLineEndings("\n")}";
        Save(island, "ada-not.png");
        await Js("open('home'); 1");
        await Task.Delay(500);
        await Click(island.HitCenter("note-edit"));
        await Task.Delay(700);
        log += $" duzenle={await Js("app.page === 'notes' && document.getElementById('note-text').value.startsWith('Duru')")}";
        await Js("send('tiles:notes,hw'); 1");
        await Task.Delay(500);
        await Js("open('apps'); 1");
        await Task.Delay(500);
        log += $" sira={_settings.TileOrder is ["notes", "hw"] && await Js("document.querySelector('.apps .tile').id") == "tile-notes"}";
        await Js("send('tiles:'); 1");
        foreach (var n in _notes.Items) _notes.Remove(n.Id);
        await Task.Delay(400);
        Save(mini, "mini-not-bos.png");
        island.ForceOpen = false;
        return log + " " + string.Join(" | ", Log.Recent);
    }

    /// <summary>Otomatik test: sayfadan geri sayım kurar; bildirim adada ve mini pencerede çıkmalı, gerçek fareyle kapanmalı, odak değişmemeli.</summary>
    async Task<string> TimeTest(Island island, MiniWindow mini, string folder)
    {
        void Save(Overlay o, string name) { o.Redraw(); o.LastFrame?.Save(Path.Combine(folder, name)); }
        async Task Click(Point at) { Cursor.Position = at; mouse_event(0x0001, 1, 0, 0, 0); await Task.Delay(250); mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0); await Task.Delay(700); }
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        _settings.Pages = [new("genel", "Genel", ["cpuLoad", "countdown"]), new("z", "Zamanlayıcı", [WidgetData.Timer])];
        _settings.MiniPages = [new("mini", "Genel", ["time", "cpuLoad", "mem"]), new("mz", "Zamanlayıcı", [WidgetData.Timer])];
        (_settings.LastPage, _settings.MiniLastPage) = ("z", "mz");
        Set("notifyCorner", false);
        island.ForceOpen = true;
        await _web.CoreWebView2.ExecuteScriptAsync("open('settings')");
        await Task.Delay(1500);
        var log = $"uyari={await Js("!!document.getElementById('no-notify')")}";
        Set("notifyIsland", true); Set("notifyMini", true);
        await Task.Delay(1500);
        log += $" uyariGitti={await Js("!document.getElementById('no-notify')")}";
        await Click(island.HitCenter("timer-go:10"));
        log += $" adadanKuruldu={_time.Timers.Count == 1}";
        await _web.CoreWebView2.ExecuteScriptAsync("open('timer')");
        await Js("app.remind.text = 'Örnek dosyanın süresi yarın doluyor, dilekçeyi göndermeyi unutma'; app.remind.day = '2099-01-05'; saveReminder(new Event('x')); 1");
        await Task.Delay(1000);
        log += $" hatirlatici={_time.Reminders.Count == 1}";
        Save(island, "ada-zaman.png");
        Save(mini, "mini-zaman.png");
        island.ForceOpen = false;
        Cursor.Position = new Point(Screen.PrimaryScreen!.Bounds.Left + 5, Screen.PrimaryScreen.Bounds.Bottom - 200);
        await Task.Delay(900);
        var front = GetForegroundWindow();
        await Js("send('timer-start:2:Çay demlendi mi'); 1");
        for (var i = 0; i < 60 && _time.Waiting.Count == 0; i++) await Task.Delay(100);
        await Task.Delay(900);
        log += $" adaAcildi={island.IsOpen && island.Notice is not null} mini={mini.Notice is not null} odak={GetForegroundWindow() == front}";
        Save(island, "ada-bildirim.png");
        Save(mini, "mini-bildirim.png");
        using (var full = new MemoryStream())
        {
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full);
            using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3);
            small.Save(Path.Combine(folder, "zaman-sayfasi.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        await Click(island.HitCenter("notice:5 dk ertele"));
        log += $" ertelendi={_time.Waiting.Count == 0 && _time.Timers.Any(t => t.Name == "Çay demlendi mi") && mini.Notice is null}";
        Cursor.Position = new Point(Screen.PrimaryScreen.Bounds.Left + 5, Screen.PrimaryScreen.Bounds.Bottom - 200);
        await Task.Delay(900);
        log += $" adaKapandi={!island.IsOpen}";
        await Js("send('timer-start:1:Mini'); 1");
        for (var i = 0; i < 60 && _time.Waiting.Count == 0; i++) await Task.Delay(100);
        await Task.Delay(900);
        await Click(mini.HitCenter("notice:Tamam"));
        log += $" minidenKapandi={_time.Waiting.Count == 0 && island.Notice is null}";
        foreach (var t in _time.Timers) _time.RemoveTimer(t.Id);
        Set("notifyIsland", false); Set("notifyMini", false);
        return log + " " + string.Join(" | ", Log.Recent);
    }

    /// <summary>Otomatik test: bu pencere bir müzik çalar gibi davranır; ada ve mini penceredeki düğmelere gerçek fareyle basılır.</summary>
    async Task<string> MediaTest(Island island, MiniWindow mini, string folder)
    {
        void Save(Overlay o, string name) { o.Redraw(); o.LastFrame?.Save(Path.Combine(folder, name)); }
        async Task Click(Point at) { Cursor.Position = at; mouse_event(0x0001, 1, 0, 0, 0); await Task.Delay(200); mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0); await Task.Delay(1500); }
        _settings.Pages = [new("genel", "Genel", ["cpuLoad"]), new("m", "Medya", [WidgetData.Media]), new("d", "Dönüştür", [WidgetData.Convert])];
        _settings.MiniPages = [new("mini", "Genel", ["time", "cpuLoad", "mem"]), new("mm", "Medya", [WidgetData.Media]), new("mp", "Pano", [WidgetData.Clip])];
        (_settings.LastPage, _settings.MiniLastPage) = ("m", "mini");
        ApplySettings();
        island.ForceOpen = true;
        await Task.Delay(2500);
        Save(island, "ada-medya-bos.png");
        Save(mini, "mini-sayfa.png");
        var controls = Windows.Media.SystemMediaTransportControlsInterop.GetForWindow(Handle);
        controls.IsEnabled = controls.IsPlayEnabled = controls.IsPauseEnabled = controls.IsNextEnabled = true;
        var (next, sought) = (0, -1.0);
        void Line(double at) => controls.UpdateTimelineProperties(new() { StartTime = TimeSpan.Zero, MinSeekTime = TimeSpan.Zero, Position = TimeSpan.FromSeconds(at), MaxSeekTime = TimeSpan.FromSeconds(220), EndTime = TimeSpan.FromSeconds(220) });
        controls.ButtonPressed += (_, e) =>
        {
            if (e.Button == Windows.Media.SystemMediaTransportControlsButton.Next) next++;
            else controls.PlaybackStatus = e.Button == Windows.Media.SystemMediaTransportControlsButton.Play ? Windows.Media.MediaPlaybackStatus.Playing : Windows.Media.MediaPlaybackStatus.Paused;
        };
        controls.PlaybackPositionChangeRequested += (_, e) => { sought = e.RequestedPlaybackPosition.TotalSeconds; Line(sought); };
        controls.DisplayUpdater.Type = Windows.Media.MediaPlaybackType.Music;
        controls.DisplayUpdater.MusicProperties.Title = "Örnek Şarkı, uzun adı sığmayınca kısalan";
        controls.DisplayUpdater.MusicProperties.Artist = "Örnek Sanatçı";
        controls.DisplayUpdater.Thumbnail = Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(await Windows.Storage.StorageFile.GetFileFromPathAsync(Path.Combine(folder, "belge.png")));
        controls.DisplayUpdater.Update();
        controls.PlaybackStatus = Windows.Media.MediaPlaybackStatus.Playing;
        Line(72);
        for (var i = 0; i < 80 && _media.Now is not { Runs: true, Length: > 0, Art: not null }; i++) await Task.Delay(100);
        if (_media.Now is not { } n) return "goruldu=False " + string.Join(" | ", Log.Recent);
        var log = $"goruldu={n.Title.StartsWith("Örnek") && n.Runs && n.Length == 220 && n.Now is > 71 and < 90} kapak={n.Art is not null}";
        Save(island, "ada-medya.png");
        // Genel bakış: çalan şey ve geri sayım kart olarak çıkmalı, düğmesi çalışmalı, iş bitince kart kaybolmalı.
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        await Js("open('home'); send('timer-start:90:Çay'); 1");
        await Task.Delay(2600);
        var cards = await Js("[...document.querySelectorAll('.shelf .soon')].map(e => e.id + (e.querySelector('img') ? '+resim ' : ' ') + e.innerText.replace(/\\s+/g, ' ')).join(' / ')");
        using (var full = new MemoryStream())
        {
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
            using var page = Image.FromStream(full); using var small = new Bitmap(page, page.Width * 2 / 3, page.Height * 2 / 3);
            small.Save(Path.Combine(folder, "genel-bakis.png"), System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        await Js("document.getElementById('m-toggle').click()"); await Task.Delay(1500);
        var held = controls.PlaybackStatus == Windows.Media.MediaPlaybackStatus.Paused && await Js("document.getElementById('m-toggle').getAttribute('aria-label')") == "Sürdür";
        await Js("document.getElementById('m-toggle').click()"); await Task.Delay(1500);
        held &= controls.PlaybackStatus == Windows.Media.MediaPlaybackStatus.Playing;
        await Js("document.getElementById('m-next').click()"); await Task.Delay(1000);
        held &= next == 1; next = 0;
        foreach (var t in _time.Timers.ToList()) await Js($"send('timer-remove:{t.Id}'); 1");
        await Task.Delay(800);
        var gone = await Js("!document.querySelector('.shelf .soon[id^=tile-run]') && !!document.querySelector('.front time').innerText.match(/^\\d\\d:\\d\\d$/) && !!document.querySelector('.state').innerText.trim()");
        log += $" kart={cards.Contains("Çay 1:2") && cards.Contains("tile-media+resim Örnek Sanatçı Örnek Şarkı")} kartDugme={held} kartGitti={gone == "true"} [{cards}]";
        await Js("open('hw')");
        await Click(island.HitCenter("media-toggle"));
        log += $" durdu={controls.PlaybackStatus == Windows.Media.MediaPlaybackStatus.Paused && _media.Now?.Runs == false}";
        await Click(island.HitCenter("media-seek"));
        log += $" sardi={sought is > 105 and < 115}";
        // Mini pencerede yuvarlağa basınca Medya sayfası açılmalı, pencere yerinden oynamamalı.
        var place = mini.Bounds.Location;
        await Click(mini.HitCenter("tab:mm"));
        log += $" sayfa={_settings.MiniLastPage == "mm"}";
        await Click(mini.HitCenter("media-toggle"));
        log += $" surdu={controls.PlaybackStatus == Windows.Media.MediaPlaybackStatus.Playing}";
        await Click(mini.HitCenter("media-next"));
        log += $" sonraki={next == 1} onceki={_media.Now?.CanPrevious == false}";
        Save(mini, "mini-medya.png");
        mouse_event(0x0800, 0, 0, -120, 0);
        await Task.Delay(800);
        log += $" tekerlek={_settings.MiniLastPage == "mp"} yerinde={mini.Bounds.Location == place}";
        controls.IsEnabled = false;
        return log + $" uygulama={n.App} ses={n.Volume} " + string.Join(" | ", Log.Recent);
    }

    /// <summary>Otomatik test: ada ve mini pencerenin arkasına renkli bir pencere koyar. Ekranın resmini uygulama değil, testi çalıştıran betik çeker.</summary>
    async Task GlassTest(string folder)
    {
        async Task Ask(string name)
        {
            _mini?.KeepOnTop(); _island?.KeepOnTop();
            await Task.Delay(700);
            var flag = Path.Combine(folder, name + ".cek");
            File.WriteAllText(flag, "");
            for (var i = 0; i < 40 && File.Exists(flag); i++) await Task.Delay(100);
        }
        using var back = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen!.Bounds, TopMost = true };
        back.Paint += (_, e) =>
        {
            for (var y = 0; y < back.Height; y += 24) for (var x = 0; x < back.Width; x += 60)
            {
                using var b = new SolidBrush(Color.FromArgb(x * 7 % 256, y * 5 % 256, (x + y) * 3 % 256));
                e.Graphics.FillRectangle(b, x, y, 60, 24);
                e.Graphics.DrawString("Örnek yazı", Font, Brushes.White, x, y);
            }
        };
        back.Height -= 60;
        back.Show();
        await Ask("cam");
        back.Bounds = Screen.PrimaryScreen.Bounds;
        back.Activate();
        await Task.Delay(300);
        var own = Overlay.Fullscreen(); // kendi penceremiz oyun sayılmamalı
        back.Close();
        // Oyun yerine geçen, bütün ekranı kaplayan yabancı pencere: bulanıklık kapanmalı.
        const string script = "Add-Type -AssemblyName System.Windows.Forms,System.Drawing; $f = New-Object Windows.Forms.Form; $f.FormBorderStyle = 'None'; $f.StartPosition = 'Manual'; $f.Bounds = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $f.BackColor = 'SteelBlue'; $f.Add_Shown({ $f.Activate() }); $f.ShowDialog()";
        using var game = Process.Start(new ProcessStartInfo("powershell", ["-NoProfile", "-Command", script]) { CreateNoWindow = true })!;
        for (var i = 0; i < 400 && !Overlay.Fullscreen(); i++) await Task.Delay(100);
        var other = Overlay.Fullscreen();
        await Task.Delay(1200);
        // Oyun ekranı kaplarken bildirim beklemeli, bitince kendiliğinden çıkmalı.
        (_settings.NotifyIsland, _settings.NotifyMini) = (true, true);
        _notices.Add(new("oyun", "Oyunda bekleyen", "Deneme", true, []));
        await Task.Delay(1200);
        var waits = _island?.Notice is null && _mini?.Notice is null && _notices.Count == 1;
        await Ask("cam-oyun");
        File.WriteAllText(Path.Combine(folder, "window.png.cam.txt"), $"CAM: ada={_island?.HasPane} mini={_mini?.HasPane} kendisi={own} oyun={other} camOyunda={_island?.Glass} " + string.Join(" | ", Log.Recent));
        game.Kill();
        for (var i = 0; i < 40 && Overlay.Fullscreen(); i++) await Task.Delay(100);
        await Task.Delay(1500);
        File.WriteAllText(Path.Combine(folder, "window.png.oyunbildirim.txt"), $"OYUNDA: bekledi={waits} sonraAda={_island?.Notice?.Id == "oyun"} sonraMini={_mini?.Notice?.Id == "oyun"}");
        _notices.Remove("oyun");
        (_settings.NotifyIsland, _settings.NotifyMini) = (false, false);
        ShowMain();
        await Task.Delay(1200);
    }

    /// <summary>Otomatik test: gerçek fareyle adaya dosya sürükler, düğmeye basar, sonra bütün belge türlerini dener.</summary>
    async Task<string> ConvertTest(Island island, string folder)
    {
        // Günlüğe sığsın diye küçültülür.
        void Small(Image page, float scale, string name) { using (page) { using var small = new Bitmap(page, (int)(page.Width * scale), (int)(page.Height * scale)); small.Save(Path.Combine(folder, name), System.Drawing.Imaging.ImageFormat.Jpeg); } }
        void Save(Overlay o, string name) { o.Redraw(); o.LastFrame?.Save(Path.Combine(folder, name)); }
        var log = "";
        island.ForceOpen = false;
        _settings.AddPage("Dönüştür", WidgetData.Convert);
        ApplySettings();
        await Task.Delay(1500);
        var source = Path.Combine(folder, "dilekçe örneği.udf");
        File.WriteAllBytes(source, Udf.Write(Program.SampleDoc()));
        var screen = Screen.PrimaryScreen!.Bounds;
        using (var from = new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(screen.Left + 20, screen.Bottom - 320, 200, 200), TopMost = true, FormBorderStyle = FormBorderStyle.None })
        {
            var dropped = DragDropEffects.None;
            from.MouseDown += (_, _) => dropped = from.DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { source }), DragDropEffects.Copy);
            from.Show();
            await Task.Delay(500);
            await Task.Run(async () =>
            {
                async Task Go(int x, int y, int wait) { Cursor.Position = new Point(x, y); mouse_event(0x0001, 1, 0, 0, 0); await Task.Delay(wait); }
                await Go(screen.Left + 120, screen.Bottom - 220, 300);
                mouse_event(0x0002, 0, 0, 0, 0);
                await Task.Delay(400);
                for (var i = 1; i <= 10; i++) await Go(screen.Left + 120 + (screen.Width / 2 - 120) * i / 10, screen.Bottom - 220 - (screen.Height - 220) * i / 10, 30);
                await Go(screen.Left + screen.Width / 2, screen.Top, 900);
                await Go(screen.Left + screen.Width / 2, screen.Top + 60, 700);
                BeginInvoke(() => Save(island, "ada-birak.png"));
                await Task.Delay(300);
                mouse_event(0x0004, 0, 0, 0, 0);
                await Task.Delay(700);
            });
            log += $"suruklendi={dropped == DragDropEffects.Copy && _desk.Files.Count == 1}";
        }
        Save(island, "ada-secenek.png");
        if (_mini is not null) Save(_mini, "mini-secenek.png");
        async Task<bool> Finish() { for (var i = 0; i < 200 && _desk.Busy; i++) await Task.Delay(100); return !_desk.Busy; }
        Cursor.Position = island.HitCenter("conv:pdf");
        await Task.Delay(200);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        await Task.Delay(200);
        log += $" tiklandi={await Finish() && _desk.Results.Count == 1}";
        Save(island, "ada-hazir.png");
        async Task<string?> Make(string target, params string[] files)
        {
            _desk.Clear();
            _desk.Add(files);
            await _desk.Run(target);
            var r = _desk.Results[0].Result;
            log += $"\n{Path.GetExtension(files[0])} -> {target}: {Path.GetFileName(r.Output) ?? "HATA " + r.Error} | {r.Note}";
            return r.Output;
        }
        var pdf = _desk.Results.FirstOrDefault().Result?.Output ?? "yok";
        var docx = await Make("docx", source) ?? "yok";
        var fromWord = await Make("pdf", docx) ?? "yok";
        var text = await Make("txt", fromWord);
        await Make("udf", docx);
        await Make("docx", pdf);
        await Make("merge", pdf, source, docx);
        if (await Make("jpg", pdf) is { } pages) Small(Image.FromFile(Directory.GetFiles(pages).Order().First()), .42f, "belge.png");
        log += "\nMETIN: " + (text is null ? "" : File.ReadAllText(text).ReplaceLineEndings(" / ").Replace('\f', ' '));
        _desk.Clear();
        _desk.Add([pdf, docx]);
        ShowMain();
        await _web.CoreWebView2.ExecuteScriptAsync("open('convert')");
        await Task.Delay(1200);
        using var full = new MemoryStream();
        await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, full);
        Small(Image.FromStream(full), .66f, "donustur-sayfasi.png");

        // PDF işlemleri: adadaki düğmeyle açılır, sayfada gerçek tıklamalarla sayfa döndürülür, silinir ve kaydedilir.
        async Task<string> Js(string script) => (await _web.CoreWebView2.ExecuteScriptAsync(script)).Trim('"');
        async Task Click(string id) { Cursor.Position = island.HitCenter(id); await Task.Delay(250); mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0); await Task.Delay(500); }
        var three = Path.Combine(folder, "üç sayfa.pdf");
        File.WriteAllBytes(three, Pdf.Merge([File.ReadAllBytes(pdf), Pdf.FromImage(File.ReadAllBytes(Path.Combine(folder, "belge.png")))]));
        _desk.Clear();
        _desk.Add([three]);
        await _web.CoreWebView2.ExecuteScriptAsync("open('home')");
        await Task.Delay(700);
        Cursor.Position = new Point(screen.Left + screen.Width / 2, screen.Top + 2);
        await Task.Delay(1500);
        await Click("conv-tools");
        Save(island, "ada-islemler.png");
        await Click("conv-more");
        for (var i = 0; i < 80 && await Js("app.page + tools.thumbs.size + (tools.items.length === tools.thumbs.size)") is not ("convert3true" or "convert4true"); i++) await Task.Delay(100);
        var pagesBefore = await Js("tools.items.length");
        await Js("document.getElementById('pg-0-1').click()");
        await Js("document.getElementById('pg-right').click()");
        await Js("document.getElementById('pg-0-1').click()");
        await Js("document.getElementById('pg-0-0').click()");
        await Js("document.getElementById('pg-delete').click()");
        await Js("document.getElementById('opt-mark').click()");
        await Js("document.getElementById('opt-number').click()");
        await Js("document.getElementById('tool-pdf').click()");
        await Task.Delay(300);
        var saved = await Finish() ? _desk.Results[0].Result : null;
        var turned = "";
        if (saved?.Output is { } made)
        {
            using (var d = Pdf.Open(File.ReadAllBytes(made), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import)) turned = $"{d.PageCount}/{d.Pages[0].Rotate}";
            Pdf.ToImages(File.ReadAllBytes(made), false, (i, n, data) => { if (i == 0) Small(Image.FromStream(new MemoryStream(data)), .42f, "islem-sonucu.png"); });
        }
        log += $"\nISLEM: acildi={await Js("tools.open") == "true"} kaydetti={saved?.Error is null && turned == $"{int.Parse(pagesBefore) - 1}/90"} kaldi={_desk.Files.Count == 1} | {pagesBefore} {turned} {saved?.Error}";
        await Task.Delay(500);
        using var after = new MemoryStream();
        await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, after);
        Small(Image.FromStream(after), .66f, "islemler-sayfasi.png");
        return log;
    }

    /// <summary>Otomatik test: adadaki düğmeyle QR'ı açar, telefon gibi bağlanıp iki yönde dosya aktarır.</summary>
    async Task<string> TransferTest(Island island, string folder)
    {
        void Save(Overlay? o, string name) { o?.Redraw(); o?.LastFrame?.Save(Path.Combine(folder, name)); }
        var before = Firewall.Allowed();
        _settings.AddPage("QR Transfer", WidgetData.Send);
        _settings.MiniPages = [new("mini", "Genel", ["time", "date", "cpuLoad", WidgetData.Send]), .. _settings.MiniPages.Skip(1)];
        ApplySettings();
        island.ForceOpen = true;
        await Task.Delay(1500);
        island.ShowPage(_settings.Pages.Count - 1);
        await Task.Delay(1200);
        Save(island, "ada-qr-kapali.png");
        Cursor.Position = island.HitCenter("send-on");
        await Task.Delay(200);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        for (var i = 0; i < 300 && !_send.On; i++) await Task.Delay(100);
        if (!_send.On) return $"acildi=False {_send.Notice}";
        await Task.Delay(300);
        Save(island, "ada-qr.png");
        Save(_mini, "mini-qr.png");
        var url = _send.Url!;
        var file = Path.Combine(folder, "dilekçe örneği.udf");
        _send.Add([file]);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone)");
        var root = (await http.GetAsync(url)).RequestMessage!.RequestUri!;
        await http.GetStringAsync(new Uri(root, "list"));
        for (var i = 0; i < 50 && _send.Pending.Count > 0; i++) await Task.Delay(100);
        using var list = JsonDocument.Parse(await http.GetStringAsync(new Uri(root, "list")));
        var got = await http.GetByteArrayAsync(new Uri(root, "f/" + list.RootElement.GetProperty("files")[0].GetProperty("id").GetString()));
        var sent = await http.PostAsync(new Uri(root, "up?name=" + Uri.EscapeDataString("Şikâyet dilekçesi.pdf")), new ByteArrayContent(new byte[300_000]));
        await Task.Delay(600);
        var arrived = sent.IsSuccessStatusCode && File.Exists(Path.Combine(folder, "Kanko Desktop", "QR Transfer", "Şikâyet dilekçesi.pdf")) && _send.Results.Count == 1;
        Save(island, "ada-qr-geldi.png");
        // İkinci telefon: dosya sorulmalı, adadan seçilince yalnızca ona gitmeli.
        using var http2 = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http2.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14)");
        var root2 = (await http2.GetAsync(_send.Url)).RequestMessage!.RequestUri!;
        await http2.GetStringAsync(new Uri(root2, "list"));
        await Task.Delay(300);
        var second = Path.Combine(folder, "ikinci dosya.txt");
        File.WriteAllText(second, "ikinci");
        _send.Name(_send.Phones[0].Id, "Annem");
        _send.Add([second]);
        await Task.Delay(300);
        var asked = _send.Asking && _send.Pending.Count == 1;
        Save(island, "ada-qr-kime.png");
        Save(_mini, "mini-qr-kime.png");
        Cursor.Position = island.HitCenter("send-to:" + _send.Phones[1].Id);
        await Task.Delay(200);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        for (var i = 0; i < 50 && _send.Asking; i++) await Task.Delay(100);
        var separate = asked && (await http2.GetStringAsync(new Uri(root2, "list"))).Contains("ikinci dosya") && !(await http.GetStringAsync(new Uri(root, "list"))).Contains("ikinci dosya");
        await _web.CoreWebView2.ExecuteScriptAsync("open('send')");
        await Task.Delay(1500);
        var log = $"oncekiIzin={before} izin={Firewall.Allowed()} acildi=True kod={(await _web.CoreWebView2.ExecuteScriptAsync("!!document.querySelector('.code path')"))} indirdi={got.SequenceEqual(File.ReadAllBytes(file)) && _send.Phones[0].Files[0].Sent} geldi={arrived} ayri={separate} ad={_send.Results[0].From == "iPhone" && _send.Phones[0].Name == "Annem"} adres={url}";
        return log;
    }

    /// <summary>Otomatik test: gerçek fareyle adayı açar, tekerlekle sayfa değiştirir, pano satırına tıklar.</summary>
    async Task<string> MouseTest(Island island)
    {
        island.ForceOpen = false;
        var screen = Screen.PrimaryScreen!.Bounds;
        Cursor.Position = new Point(screen.Left + 5, screen.Bottom - 200);
        await Task.Delay(1000);
        var closed = !island.IsOpen;
        _settings.LastPage = _settings.Pages[0].Id;
        Cursor.Position = new Point(screen.Left + screen.Width / 2, screen.Top);
        await Task.Delay(900);
        var opened = island.IsOpen;
        Cursor.Position = new Point(screen.Left + screen.Width / 2, screen.Top + 60);
        await Task.Delay(200);
        mouse_event(0x0800, 0, 0, -120, 0);
        await Task.Delay(900);
        var wheel = _settings.LastPage == _settings.Pages[1].Id && island.IsOpen;
        Clipboard.SetText("baska");
        await Task.Delay(700);
        var row = island.HitCenter("clip:" + _clips.Items.First(i => i.Kind == "link").Id);
        Cursor.Position = row;
        await Task.Delay(200);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        await Task.Delay(500);
        var click = Clipboard.GetText().StartsWith("https://github.com/");
        Cursor.Position = new Point(screen.Left + 5, screen.Bottom - 200);
        await Task.Delay(1000);
        return $"kapali={closed} acildi={opened} tekerlek={wheel} tiklama={click} kapandi={!island.IsOpen}";
    }

    void Post(string type, object message)
    {
        var json = JsonSerializer.Serialize(message, message.GetType(), Program.Json);
        if (type != "sample") _state[type] = json;
        Ui(() => { if (_pageReady) _web.CoreWebView2?.PostWebMessageAsJson(json); });
    }

    /// <summary>Saklanmayan, tek seferlik ileti.</summary>
    void Say(object message)
    {
        var json = JsonSerializer.Serialize(message, message.GetType(), Program.Json);
        Ui(() => { if (_pageReady) _web.CoreWebView2?.PostWebMessageAsJson(json); });
    }

    void Ui(Action action)
    {
        if (_quitting || !IsHandleCreated) return;
        try { BeginInvoke(() => { if (!_quitting && !IsDisposed) action(); }); }
        catch (InvalidOperationException) { } // pencere bu arada kapandı
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && _settings.Tray && !_quitting)
        {
            e.Cancel = true;
            Hide();
            if (!_settings.TrayHintShown)
            {
                _settings.TrayHintShown = true;
                _settings.Save();
                _tray.ShowBalloonTip(6000, L.T("Kanko arka planda çalışıyor"), L.T("Tamamen kapatmak için tepsideki simgeye sağ tıklayıp Çıkış'ı seç."), ToolTipIcon.None);
            }
        }
        else Shutdown();
        base.OnFormClosing(e);
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(string name, nint module, uint flags);
    [DllImport("user32.dll")] static extern void mouse_event(int flags, int x, int y, int data, nint extra);
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(nint window);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(nint window);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
