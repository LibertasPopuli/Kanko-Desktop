using System.Security.Cryptography;
using System.Text.Json;

namespace Kanko.Alerts;

/// <summary>Geri sayım. End: biteceği an (UTC, ms). Left: duraklatıldıysa kalan süre.</summary>
sealed record Countdown(string Id, string Name, long Length, long End, long? Left);
/// <summary>Hatırlatıcı. Repeat: none, day, weekday, week, month. Day: aylık tekrarda ayın asıl günü (31'i olmayan ayda son güne iner, sonra 31'e döner).</summary>
sealed record Reminder(string Id, string Text, long At, string Repeat, int Day);
/// <summary>Vakti gelmiş, henüz "Tamam" denmemiş kayıt. Late: Kanko kapalıyken kaçmış.</summary>
sealed record Due(string Id, string Text, bool Timer, long At, bool Late);

/// <summary>Zamanlayıcı ve hatırlatıcılar. Hatırlatıcı yazısı özel olabileceği için dosya Windows hesabına bağlı şifrelenir.</summary>
sealed class TimeDesk
{
    sealed record Saved(List<Countdown> Timers, List<Reminder> Reminders, List<Due> Due);
    public const long Minute = 60_000;
    public const int MaxTimers = 10, MaxReminders = 200, MaxText = 120;
    readonly string? _file;
    readonly Action _changed;
    readonly Action<List<Due>> _ring;
    readonly Func<long> _now;

    public List<Countdown> Timers { get; private set; } = [];
    /// <summary>En yakını başta.</summary>
    public List<Reminder> Reminders { get; private set; } = [];
    public List<Due> Waiting { get; private set; } = [];

    public TimeDesk(string? file, Action changed, Action<List<Due>> ring, Func<long>? now = null)
    {
        (_file, _changed, _ring) = (file, changed, ring);
        _now = now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        if (file is null || !File.Exists(file)) return;
        try
        {
            if (JsonSerializer.Deserialize<Saved>(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser), Program.Json) is { } s)
                (Timers, Reminders, Waiting) = (s.Timers ?? [], s.Reminders ?? [], s.Due ?? []);
        }
        catch (Exception e)
        {
            Log.Error("Hatırlatıcılar", e);
            Log.Try("Hatırlatıcı yedeği", 0, () => { File.Copy(file, file + ".bozuk", true); return 0; }); // okunamayan dosyanın üstüne yazılmasın
        }
    }

    static string NewId() => Guid.NewGuid().ToString("N")[..8];
    static string Clean(string? text) { var t = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)); return t.Length > MaxText ? t[..MaxText] : t; }
    void Changed()
    {
        if (_file is not null) Log.Try("Hatırlatıcı kaydı", 0, () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllBytes(_file + ".tmp", ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(new Saved(Timers, Reminders, Waiting), Program.Json), null, DataProtectionScope.CurrentUser));
            File.Move(_file + ".tmp", _file, true);
            return 0;
        });
        _changed();
    }

    // ---- Geri sayım ----
    public long Left(Countdown t) => Math.Max(0, t.Left ?? t.End - _now());
    /// <summary>Süren sayaçlardan en önce bitecek olan.</summary>
    public Countdown? Next => Timers.Where(t => t.Left is null).MinBy(t => t.End);
    public void Start(long length, string? name = null)
    {
        if (length < 1000 || length > 100 * 60 * Minute || Timers.Count >= MaxTimers) return;
        Timers = [.. Timers, new(NewId(), Clean(name), length, _now() + length, null)];
        Changed();
    }
    public void Pause(string id) { Timers = [.. Timers.Select(t => t.Id != id ? t : t.Left is { } left ? t with { End = _now() + left, Left = null } : t with { Left = Left(t) })]; Changed(); }
    public void RemoveTimer(string id) { Timers = [.. Timers.Where(t => t.Id != id)]; Changed(); }

    // ---- Hatırlatıcı ----
    /// <summary>Kaydeder; id boşsa yenisini ekler. Olmadıysa nedenini döndürür.</summary>
    public string? Save(string? id, string? text, DateTime local, string repeat)
    {
        if (Clean(text) is not { Length: > 0 } name) return "Neyi hatırlatayım?";
        if (repeat is not ("none" or "day" or "weekday" or "week" or "month")) return "Tekrar seçimi anlaşılamadı.";
        var at = Ms(local);
        if (at <= _now()) { if (repeat == "none") return "Bu saat geçmiş, ileri bir zaman seç."; at = After(at, repeat, local.Day, _now()); }
        if (Reminders.All(r => r.Id != id) && Reminders.Count >= MaxReminders) return $"En çok {MaxReminders} hatırlatıcı kurulabilir.";
        Put([.. Reminders.Where(r => r.Id != id), new(id is { Length: > 0 } ? id : NewId(), name, at, repeat, local.Day)]);
        Changed();
        return null;
    }
    void Put(List<Reminder> list) => Reminders = [.. list.OrderBy(r => r.At)];
    public void RemoveReminder(string id) { Put([.. Reminders.Where(r => r.Id != id)]); Changed(); }

    static long Ms(DateTime local) => new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Local)).ToUnixTimeMilliseconds();
    /// <summary>Tekrarlayan hatırlatıcının now'dan sonraki ilk zamanı. Saat yerel saate göre sabit kalır.</summary>
    public static long After(long at, string repeat, int day, long now)
    {
        var d = DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime;
        var today = DateTimeOffset.FromUnixTimeMilliseconds(now).LocalDateTime.Date;
        // Aylarca kapalı kalmış uygulama gün gün saymasın.
        if (repeat is "day" or "weekday" && (today - d.Date).Days > 7) d = today.AddDays(-7) + d.TimeOfDay;
        while (Ms(d) <= now)
            d = repeat switch
            {
                "week" => d.AddDays(7),
                "month" => MonthAfter(d, day),
                "weekday" => d.AddDays(d.DayOfWeek switch { DayOfWeek.Friday => 3, DayOfWeek.Saturday => 2, _ => 1 }),
                _ => d.AddDays(1),
            };
        return Ms(d);
    }
    static DateTime MonthAfter(DateTime d, int day)
    {
        var m = new DateTime(d.Year, d.Month, 1).AddMonths(1);
        return m.AddDays(Math.Min(day, DateTime.DaysInMonth(m.Year, m.Month)) - 1) + d.TimeOfDay;
    }

    // ---- Vakti gelenler ----
    /// <summary>Saniyede bir çağrılır.</summary>
    public void Tick()
    {
        var now = _now();
        List<Due> due = [.. Timers.Where(t => t.Left is null && t.End <= now).Select(t => new Due(t.Id, t.Name.Length > 0 ? t.Name : Span(t.Length), true, t.End, now - t.End > Minute)),
            .. Reminders.Where(r => r.At <= now).Select(r => new Due(NewId(), r.Text, false, r.At, now - r.At > Minute))];
        if (due.Count == 0) return;
        Timers = [.. Timers.Where(t => t.Left is not null || t.End > now)];
        Put([.. Reminders.Where(r => r.At > now || r.Repeat != "none").Select(r => r.At > now ? r : r with { At = After(r.At, r.Repeat, r.Day, now) })]);
        Waiting = [.. Waiting, .. due];
        if (Waiting.Count > 50) Waiting = Waiting[^50..];
        Changed();
        _ring(due);
    }
    public void Done(string id) { if (Waiting.All(d => d.Id != id)) return; Waiting = [.. Waiting.Where(d => d.Id != id)]; Changed(); }
    public void Snooze(string id)
    {
        if (Waiting.Find(d => d.Id == id) is not { } d) return;
        Waiting = [.. Waiting.Where(x => x.Id != id)];
        if (d.Timer) Timers = [.. Timers, new(NewId(), d.Text, 5 * Minute, _now() + 5 * Minute, null)];
        else Put([.. Reminders, new(NewId(), d.Text, _now() + 5 * Minute, "none", 1)]);
        Changed();
    }

    // ---- Yazılar ----
    /// <summary>"25 dakika", "1 saat 30 dakika", "40 saniye".</summary>
    public static string Span(long ms)
    {
        var t = TimeSpan.FromMilliseconds(ms);
        return string.Join(' ', new[] { (int)t.TotalHours is > 0 and var h ? $"{h} saat" : "", t.Minutes > 0 ? $"{t.Minutes} dakika" : "", t.Seconds > 0 ? $"{t.Seconds} saniye" : "" }.Where(p => p.Length > 0));
    }
    /// <summary>Kalan süre, "4:59" ya da "1:04:59".</summary>
    public static string Clock(long ms)
    {
        var s = (ms + 999) / 1000;
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
    static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
    /// <summary>"14.30", "Yarın 14.30", "14 Oca 09.00".</summary>
    public static string When(long at)
    {
        var d = DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime;
        var days = (d.Date - DateTime.Today).Days;
        return (days == 0 ? "" : days == 1 ? "Yarın " : days == -1 ? "Dün " : d.ToString(Math.Abs(days) > 300 ? "d MMM yyyy " : "d MMM ", Tr)) + d.ToString("HH.mm", Tr);
    }

    public object State => new { type = "timers", Timers, Reminders, Waiting };
}
