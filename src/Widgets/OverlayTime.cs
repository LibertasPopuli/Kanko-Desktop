using Kanko.Alerts;

namespace Kanko.Widgets;

// Adanın ve mini pencerenin zamanlayıcı alanı ile bildirimleri.
abstract partial class Overlay
{
    public TimeDesk? Time;
    public NoticeDesk? Notices;
    /// <summary>Uygulamanın Zamanlayıcı sayfasını açar.</summary>
    public Action? OpenTimer;
    /// <summary>Bu pencerenin durduğu ekranı oyun ya da video kaplıyor; bildirim bitmesini bekler.</summary>
    protected bool Busy;
    protected abstract bool TakesNotices { get; }
    /// <summary>Şu an bu pencerede gösterilecek bildirim.</summary>
    public Notice? Notice => TakesNotices && !Busy ? Notices?.Now : null;

    static readonly StringFormat Lines = new(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.LineLimit, Trimming = StringTrimming.EllipsisWord };
    static Font Face(string text, Font f) => Covered(text) ? (Font)f.Clone() : new Font("Segoe UI", f.Size, f.Unit);
    float TitleHeight(Graphics g, Notice n, Font f, float width)
    {
        using var face = Face(n.Title, f);
        return Math.Min(f.Height * 3.2f, MathF.Ceiling(g.MeasureString(n.Title, face, new SizeF(width, 10000), Lines).Height));
    }
    /// <summary>Bildirimin width genişliğinde kaplayacağı boy.</summary>
    protected float NoticeHeight(Graphics g, Notice n, float width)
    {
        using Font title = Bold(16), small = Plain(12.5f);
        return TitleHeight(g, n, title, width) + S(4) + small.Height + S(14) + S(27);
    }
    protected void DrawNotice(Graphics g, Notice n, RectangleF r, float alpha)
    {
        using Font title = Bold(16), small = Plain(12.5f), f = Plain(13.5f), face = Face(n.Title, title);
        var height = TitleHeight(g, n, title, r.Width);
        using (var ink = new SolidBrush(Fade(Ink, alpha))) g.DrawString(n.Title, face, ink, new RectangleF(r.X, r.Y, r.Width, height + S(2)), Lines);
        var count = Notices!.Count > 1 ? $"1/{Notices.Count}" : "";
        var y = r.Y + height + S(4);
        if (count.Length > 0) Write(g, count, small, Fade(Soft, alpha), r.Right - Measure(g, count, small), y);
        Write(g, n.Text, small, Fade(Accent, alpha), r.X, y, r.Width - S(34));
        var x = r.X;
        foreach (var (name, act) in n.Actions) x = Pill(g, f, "notice:" + name, name, x, r.Bottom - S(27), alpha, () => { if (!Notices.JustTurned) act(); }, x == r.X); // çift tıklama sıradaki bildirimi de kapatmasın
        if (alpha >= 1) Notices.Shown(n);
    }

    // ---- Zamanlayıcı alanı ----
    const int TimerRows = 3;
    protected float TimerHeight
    {
        get
        {
            var rows = Time is null ? 0 : Math.Min(TimerRows, Time.Timers.Count);
            return rows * 34 + (Time?.Reminders.Count > 0 ? 24 : 0) + (rows == 0 && Time?.Reminders.Count is not > 0 ? 24 : 0) + 8 + 27;
        }
    }
    protected void DrawTimer(Graphics g, RectangleF r, Font f, Font small, float alpha)
    {
        if (Time is not { } time) return;
        using var big = Bold(19);
        var y = r.Y;
        foreach (var t in time.Timers.OrderBy(time.Left).Take(TimerRows))
        {
            var left = TimeDesk.Clock(time.Left(t));
            string stop = t.Left is null ? L.T("Duraklat") : L.T("Sürdür"), x = L.T("Sil");
            Write(g, left, big, Fade(t.Left is null ? Ink : Soft, alpha), r.X, y + S(3));
            var bx = r.Right - PillWidth(g, small, stop) - PillWidth(g, small, x) - S(6);
            var name = r.X + Math.Max(S(62), Measure(g, left, big) + S(12));
            if (bx - name > S(24)) Write(g, t.Name.Length > 0 ? t.Name : TimeDesk.Span(t.Length), small, Fade(Soft, alpha), name, y + S(9), bx - name - S(8));
            bx = Pill(g, small, "timer-stop:" + t.Id, stop, bx, y + S(2), alpha, () => time.Pause(t.Id));
            Pill(g, small, "timer-x:" + t.Id, x, bx, y + S(2), alpha, () => time.RemoveTimer(t.Id));
            y += S(34);
        }
        if (time.Reminders.Count > 0)
        {
            var next = time.Reminders[0];
            var when = TimeDesk.When(next.At);
            Write(g, when, small, Fade(Accent, alpha), r.X, y + S(3));
            var x = r.X + Measure(g, when, small) + S(9);
            Write(g, next.Text, small, Fade(Ink, alpha), x, y + S(3), r.Right - x);
        }
        else if (time.Timers.Count == 0) Write(g, L.T("Geri sayım başlat"), small, Fade(Soft, alpha), r.X, y + S(3));
        // Bu pencereler odağı hiç almadığı için yazı yazılamaz: hazır süreler burada, gerisi uygulamada.
        float at = r.X, by = r.Bottom - S(27);
        foreach (var minutes in (int[])[5, 10, 25]) at = Pill(g, f, "timer-go:" + minutes, L.F($"{minutes} dk"), at, by, alpha, () => time.Start(minutes * TimeDesk.Minute));
        string more = L.T("Hatırlatıcı"), less = L.T("Diğer");
        var label = at + PillWidth(g, f, more) <= r.Right + 1 ? more : less;
        Pill(g, f, "timer-more", label, at, by, alpha, () => OpenTimer?.Invoke());
    }
}
