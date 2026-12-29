using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Kanko.Media;

/// <summary>Çalan şey. Position, Stamp anındaki saniyedir. Volume null ise uygulamanın sesi bulunamadı.</summary>
sealed record Playing(string App, string Title, string Artist, bool Runs, bool CanToggle, bool CanPrevious, bool CanNext, bool CanSeek,
    double Length, double Position, long Stamp, double Rate, float? Volume, bool Muted, int Source, int Sources, Bitmap? Art)
{
    public double Now => Math.Clamp(Position + (Runs ? (Environment.TickCount64 - Stamp) / 1000.0 * Rate : 0), 0, Math.Max(0, Length));
}

static class MediaApps
{
    // Uygulama kimliğinde geçen parça, görünen ad, programın dosya adı
    static readonly (string Part, string Name, string? Exe)[] Known =
    [
        ("spotify", "Spotify", "spotify"), ("msedge", "Edge", "msedge"), ("microsoftedge", "Edge", "msedge"), ("operagx", "Opera GX", "opera"), ("opera", "Opera", "opera"),
        ("brave", "Brave", "brave"), ("vivaldi", "Vivaldi", "vivaldi"), ("yandex", "Yandex", "browser"), ("chrome", "Chrome", "chrome"), ("firefox", "Firefox", "firefox"),
        ("applemusic", "Apple Music", null), ("zunemusic", L.T("Medya Oynatıcı"), null), ("zunevideo", L.T("Filmler ve TV"), null), ("vlc", "VLC", "vlc"),
    ];
    public static (string? Name, string? Exe) Find(string app)
    {
        foreach (var k in Known) if (app.Contains(k.Part, StringComparison.OrdinalIgnoreCase)) return (k.Name, k.Exe);
        // Firefox kimlik olarak kurulum klasörünün 16 haneli özetini kullanır.
        return app.Length == 16 && app.All(char.IsAsciiHexDigit) ? ("Firefox", "firefox") : (null, null);
    }

    static readonly ConcurrentDictionary<string, string> Names = new();
    public static string Name(string app) => Names.GetOrAdd(app, id =>
    {
        if (Find(id).Name is { } name) return name;
        if (id.Contains('!')) return Log.Try("Uygulama adı", L.T("Medya"), () => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) ? Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(id).DisplayInfo.DisplayName : L.T("Medya"));
        var file = id[(id.LastIndexOf('\\') + 1)..];
        return file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file.Length is > 0 and < 24 ? file : L.T("Medya");
    });
}

/// <summary>
/// Windows'un ortak medya denetimi üzerinden (klavyedeki oynat ve durdur tuşlarının kullandığı yol) çalan şeyi okur ve yönetir.
/// Yalnızca medya alanı ekrandayken çalışır: çizen taraf her çizimde Touch çağırır.
/// </summary>
sealed class MediaHub : IDisposable
{
    readonly Action _changed;
    readonly AutoResetEvent _wake = new(false);
    readonly ConcurrentQueue<Func<Session, Task>> _commands = new();
    readonly object _gate = new();
    volatile bool _stop;
    volatile Playing? _now;
    long _seen;
    int _fast;                                  // komuttan sonra birkaç kez sık bakılır
    (float? Level, bool? Mute) _wanted;         // sürgü kayarken yalnızca son değer uygulanır
    (double At, long Tick)? _sought;
    Manager? _manager;
    string? _chosen;
    int _step;
    HashSet<string> _running = [];
    string _artKey = "";
    int _artTries;
    Bitmap? _art;

    public MediaHub(Action changed)
    {
        _changed = changed;
        new Thread(Loop) { IsBackground = true, Name = "Media" }.Start();
    }

    public Playing? Now => _now;

    volatile bool _tell; // uzun aradan sonraki ilk okuma, bir şey değişmemiş olsa da bildirilir
    /// <summary>Bilgi zaten güncelse true; değilse yenisi okunur ve değişiklik olarak bildirilir.</summary>
    public bool Touch()
    {
        var now = Environment.TickCount64;
        if (now - Interlocked.Exchange(ref _seen, now) <= 2500) return true;
        _tell = true;
        _wake.Set();
        return false;
    }

    public void Toggle()
    {
        if (_now is { } n) _now = n with { Runs = !n.Runs, Position = n.Now, Stamp = Environment.TickCount64 };
        Do(s => s.TryTogglePlayPauseAsync().AsTask());
    }
    public void Next() => Do(s => s.TrySkipNextAsync().AsTask());
    public void Previous() => Do(s => s.TrySkipPreviousAsync().AsTask());
    /// <summary>part: 0 başı, 1 sonu.</summary>
    public void Seek(double part)
    {
        if (_now is not { Length: > 0 } n) return;
        var at = Math.Clamp(part, 0, 1) * n.Length;
        lock (_gate) _sought = (at, Environment.TickCount64);
        _now = n with { Position = at, Stamp = Environment.TickCount64 };
        Do(s => s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(at).Ticks).AsTask());
    }
    public void SetVolume(double level)
    {
        var to = (float)Math.Clamp(level, 0, 1);
        if (_now is not { Volume: not null } n) return;
        lock (_gate) _wanted = (to, false);
        _now = n with { Volume = to, Muted = false };
        _wake.Set();
    }
    public void Mute()
    {
        if (_now is not { Volume: not null } n) return;
        lock (_gate) _wanted = (_wanted.Level, !n.Muted);
        _now = n with { Muted = !n.Muted };
        _wake.Set();
    }
    /// <summary>Aynı anda birkaç uygulama açıksa sıradakine geçer.</summary>
    public void Switch() { Interlocked.Increment(ref _step); _wake.Set(); }

    void Do(Func<Session, Task> command) { _commands.Enqueue(command); _wake.Set(); }

    void Loop()
    {
        while (!_stop)
        {
            _wake.WaitOne(_fast > 0 ? 250 : Environment.TickCount64 - Interlocked.Read(ref _seen) < 2500 ? 1000 : Timeout.Infinite);
            if (_stop) return;
            if (_fast > 0) _fast--;
            try { Read(); }
            catch (Exception e) { Log.Error("Medya", e); _manager = null; _fast = 0; Thread.Sleep(1000); }
        }
    }

    static T Wait<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();

    void Read()
    {
        _manager ??= Wait(Manager.RequestAsync().AsTask());
        // Aynı uygulamanın birden fazla oturumu olabilir; kimliğe sırası eklenir.
        var seen = new Dictionary<string, int>();
        var all = _manager.GetSessions().Select(s =>
        {
            var app = s.SourceAppUserModelId ?? "";
            seen[app] = seen.GetValueOrDefault(app) + 1;
            return (Session: s, App: app, Id: app + "#" + seen[app], Runs: s.GetPlaybackInfo()?.PlaybackStatus == Status.Playing);
        }).ToList();
        var before = _now;
        if (all.Count == 0)
        {
            (_chosen, _running, _now) = (null, [], null);
            _commands.Clear();
            Interlocked.Exchange(ref _step, 0);
            if (before is not null || _tell) { _tell = false; _changed(); }
            return;
        }
        // Yeni çalmaya başlayan öne geçer. Durdurulan yerinde kalır ki aynı düğmeyle sürdürülebilsin.
        var at = all.FindIndex(s => s.Id == _chosen);
        var fresh = all.FindIndex(s => s.Runs && !_running.Contains(s.Id));
        if (fresh >= 0 && (at < 0 || !all[at].Runs)) at = fresh;
        if (at < 0) at = Math.Max(0, all.FindIndex(s => s.App == _manager.GetCurrentSession()?.SourceAppUserModelId));
        at = (at + Interlocked.Exchange(ref _step, 0)) % all.Count;
        _running = [.. all.Where(s => s.Runs).Select(s => s.Id)];
        _chosen = all[at].Id;
        var (session, app, id, _) = all[at];

        while (_commands.TryDequeue(out var command)) { command(session).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(); _fast = 4; }
        (float? Level, bool? Mute) wanted;
        lock (_gate) (wanted, _wanted) = (_wanted, default);
        if (wanted != default) AppVolume.Set(app, wanted.Level, wanted.Mute);

        var info = session.GetPlaybackInfo();
        var line = session.GetTimelineProperties();
        var text = Wait(session.TryGetMediaPropertiesAsync().AsTask());
        var can = info.Controls;
        var runs = info.PlaybackStatus == Status.Playing;
        double rate = info.PlaybackRate is > 0 and { } r ? r : 1, length = (line.EndTime - line.StartTime).TotalSeconds, position = (line.Position - line.StartTime).TotalSeconds;
        var age = (DateTimeOffset.Now - line.LastUpdatedTime).TotalSeconds;
        if (runs && age is > 0 and < 86400) position += age * rate;
        lock (_gate) if (_sought is { } s)
        {
            // Uygulama yeni yeri bildirene kadar çubuk eski yerine sıçramasın.
            var passed = (Environment.TickCount64 - s.Tick) / 1000.0;
            if (passed < 2) position = s.At + (runs ? passed * rate : 0); else _sought = null;
        }
        var volume = Log.Try("Uygulama sesi", null, () => AppVolume.Read(app));
        var title = text.Title is { Length: > 0 } t ? t : MediaApps.Name(app);
        ReadArt(text, id + "|" + title + "|" + text.Artist);
        var next = new Playing(MediaApps.Name(app), title, text.Artist ?? "", runs, can.IsPlayPauseToggleEnabled || (runs ? can.IsPauseEnabled : can.IsPlayEnabled), can.IsPreviousEnabled, can.IsNextEnabled, can.IsPlaybackPositionEnabled && length > 0,
            length is > 0 and < 864000 ? length : 0, position, Environment.TickCount64, rate, volume?.Level, volume?.Muted ?? false, at + 1, all.Count, _art);
        _now = next;
        if (before is null || _tell || Math.Abs(before.Now - next.Now) > 1 || before with { Position = 0, Stamp = 0 } != next with { Position = 0, Stamp = 0 }) { _tell = false; _changed(); }
    }

    // Tarayıcılar kapak resmini başlıktan biraz sonra bildirebiliyor, bu yüzden birkaç kez bakılır.
    void ReadArt(GlobalSystemMediaTransportControlsSessionMediaProperties text, string key)
    {
        if (key != _artKey) (_artKey, _artTries, _art) = (key, 0, null);
        if (_artTries is not (0 or 2 or 5) || text.Thumbnail is not { } picture) { _artTries = Math.Min(6, _artTries + 1); return; }
        _artTries++;
        _art = Log.Try("Kapak resmi", _art, () =>
        {
            using var source = Wait(picture.OpenReadAsync().AsTask());
            if (source.Size is 0 or > 8_000_000) return _art;
            using var stream = source.AsStreamForRead();
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            using var full = Image.FromStream(copy);
            // Geniş video kapağının ortası alınır.
            var side = Math.Min(full.Width, full.Height);
            var small = new Bitmap(128, 128);
            using var g = Graphics.FromImage(small);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(full, new Rectangle(0, 0, 128, 128), (full.Width - side) / 2, (full.Height - side) / 2, side, side, GraphicsUnit.Pixel);
            return small; // eskisi o anda çiziliyor olabilir, bırakmayı çöp toplayıcı yapar
        });
    }

    public void Dispose() { _stop = true; _wake.Set(); }
}
