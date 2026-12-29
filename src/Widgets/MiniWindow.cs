using Kanko.Clip;
using Kanko.Documents;
using Kanko.Transfer;

namespace Kanko.Widgets;

/// <summary>Sürüklenebilen küçük gösterge. Her donanım bir satırdır.</summary>
sealed class MiniWindow : Overlay
{
    readonly Settings _settings;
    readonly ClipStore _clips;
    Point _at, _shown; // _shown: ekrana sığsın diye kaydırılmış yeri
    Point? _grab;
    bool _dragging;
    Size _size;
    float _width;

    public MiniWindow(Settings settings, ClipStore clips, ConvertDesk desk, TransferDesk send, Action<bool> pick, Action openMain, Action close) : base(openMain, close, "Mini pencere")
    {
        _settings = settings;
        _clips = clips;
        AcceptFiles(desk, send, () => pick(false), () => pick(true));
        var area = Screen.PrimaryScreen!.WorkingArea;
        var fallback = new Point(area.Right - 260, area.Top + 16);
        var saved = settings is { MiniX: { } x, MiniY: { } y } ? new Point(x, y) : fallback;
        // Kayıtlı yer artık bağlı olmayan bir monitördeyse görünür alana dön.
        _at = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(saved, new Size(120, 40)))) ? saved : fallback;
        Location = _at;
    }

    public void Set(List<PageView> pages, bool layoutChanged)
    {
        Views = pages;
        if (layoutChanged) _width = 0;
        Busy = Fullscreen(Screen.FromPoint(_shown));
        Redraw();
    }

    protected override int Clear => _settings.MiniClear;
    protected override int Zoom => _settings.MiniSize;
    /// <summary>Boyut değişince ekranın sağ yarısındaki pencere sola doğru büyür, kenardan taşmaz.</summary>
    public void Resized()
    {
        var area = Screen.FromPoint(_shown).Bounds;
        var right = _at.X + _size.Width;
        var fromRight = _at.X + _size.Width / 2 > area.Left + area.Width / 2;
        _width = 0;
        Redraw();
        if (!fromRight || right == _at.X + _size.Width) return;
        _at.X = right - _size.Width;
        (_settings.MiniX, _settings.MiniY) = (_at.X, _at.Y);
        Redraw();
    }
    protected override bool TakesNotices => _settings.NotifyMini;
    protected override string? LastPage { get => _settings.MiniLastPage; set { _settings.MiniLastPage = value; _settings.Save(); } }
    public Point HitCenter(string id) { var a = Hits.Find(h => h.Id == id).Area; return PointToScreen(new Point((int)(a.X + a.Width / 2), (int)(a.Y + a.Height / 2))); }

    public override void Redraw()
    {
        if (!Visible || Views.Count == 0) return;
        using var bold = Bold(15);
        using var plain = Plain(13.5f);
        using var tiny = Plain(12);
        float pad = S(16), row = S(29), gap = S(12), icon = S(16), left = pad + icon + S(9);
        var page = Views[Current];
        var cells = page.Cells;
        // Pano seçiliyse son üç kayıt ve ilk üç sabit altta satır olarak durur.
        List<ClipItem> clips = page.Clips && _settings.Clip ? [.. _clips.Recent.Take(3), .. _clips.Pinned.Take(3)] : [];
        var note = !page.Clips || clips.Count > 0 ? null : _settings.Clip ? L.T("Pano boş") : L.T("Pano geçmişi kapalı");
        var extra = Math.Max(clips.Count, note is null ? 0 : 1);
        var values = page.Empty || cells.Count == 0 && !page.Tools && extra == 0 ? 1 : cells.Count;
        var notice = Notice;
        float width, told = 0, notes = 0;
        using (var g = CreateGraphics())
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float Need(PageView p) => Math.Max(S(p.Tools ? 270 : p.Clips ? 230 : 150), (p.Cells.Count == 0 ? 0 : p.Cells.Max(c => Math.Min(S(150), Measure(g, c.Label, plain)) + c.Values.Sum(v => gap + Measure(g, v.Value!, bold)))) + S(4) + left - pad);
            // Sayılar ya da sayfa değiştikçe pencere titremesin: genişlik bütün sayfalara yeter ve yalnızca büyür.
            _width = Math.Max(_width, Math.Max(DotsWidth(g), Views.Max(Need)) + 2 * pad);
            width = notice is null ? _width : Math.Max(_width, S(300));
            if (page.Notes) notes = NotesHeight(g, width - 2 * pad) + S(12);
            if (notice is not null) told = NoticeHeight(g, notice, width - 2 * pad) + S(18);
        }
        var top = values * row + (extra > 0 ? extra * row + (values > 0 ? S(9) : 0) : 0); // satırların boyu
        float convert = page.Converts ? S(ConvertHeight) + S(12) : 0, send = page.Sends ? S(SendHeight(true)) + S(12) : 0, media = page.Media ? S(MediaHeight) + S(12) : 0, timer = page.Timer ? S(TimerHeight) + S(12) : 0;
        var size = new Size((int)MathF.Ceiling(width), (int)(told + top + S(18) + convert + send + media + timer + notes + (page.Tools ? values + extra > 0 ? S(2) : S(-4) : 0) + DotsHeight));
        // Uzun bir sayfa ekranın altından taşacaksa pencere o sayfada yukarı kayar.
        var shown = _at;
        if (!_dragging) shown.Y = Math.Max(Math.Min(_at.Y, Screen.FromPoint(_at).Bounds.Bottom - size.Height), Math.Min(_at.Y, Screen.FromPoint(_at).Bounds.Top));
        // Yukarı kaymışken fare üstündeyse kısa sayfaya geçince geri inmez, yuvarlaklar farenin altında kalır.
        if (!_dragging && shown.X == _shown.X && _shown.Y < shown.Y && new Rectangle(_shown, _size).Contains(Cursor.Position)) shown.Y = _shown.Y;
        (_shown, _size) = (shown, size);
        Hits.Clear();
        Render(shown, size, S(20), true, g =>
        {
            DrawGlass(g, size, S(20));
            DrawDots(g, size.Width, S(9), 1);
            var head = DotsHeight;
            // Bildirim sayfanın altına eklenir, üstündeki değerler yerinden oynamaz.
            if (notice is not null)
            {
                var from = size.Height - told;
                using var line = new Pen(White(44));
                g.DrawLine(line, pad, from, size.Width - pad, from);
                DrawNotice(g, notice, new RectangleF(pad, from + S(8), size.Width - 2 * pad, told - S(18)), 1);
            }
            if (page.Empty) Write(g, L.T("Bu sayfa boş"), plain, Soft, pad, head + S(12));
            for (var i = 0; i < cells.Count; i++)
            {
                float y = head + S(9) + i * row, right = size.Width - pad;
                for (var j = cells[i].Values.Count - 1; j >= 0; j--)
                {
                    var v = cells[i].Values[j];
                    right -= Measure(g, v.Value!, bold);
                    Write(g, v.Value!, bold, LevelColor(v.Level), right, y + (row - bold.Height) / 2);
                    right -= gap;
                }
                Icons.Draw(g, cells[i].Values[0].Group, Soft, pad, y + (row - icon) / 2, icon);
                Write(g, cells[i].Label, plain, Soft, left, y + (row - plain.Height) / 2, right - left);
            }
            var bottom = size.Height - S(12) - told;
            RectangleF Box(float height) => new(pad, bottom - S(height), size.Width - 2 * pad, S(height));
            if (page.Sends) { DrawSend(g, Box(SendHeight(true)), plain, tiny, 1, true); bottom -= send; }
            if (page.Converts) { DrawConvert(g, Box(ConvertHeight), plain, tiny, 1); bottom -= convert; }
            if (page.Media) { DrawMedia(g, Box(MediaHeight), plain, tiny, 1); bottom -= media; }
            if (page.Timer) { DrawTimer(g, Box(TimerHeight), plain, tiny, 1); bottom -= timer; }
            if (page.Notes) DrawNotes(g, new RectangleF(pad, bottom - notes + S(12), size.Width - 2 * pad, notes - S(12)), plain, tiny, 1);
            if (extra == 0) return;
            top = head + S(9) + values * row;
            if (values > 0) { using var line = new Pen(White(44)); g.DrawLine(line, pad, top + S(4), size.Width - pad, top + S(4)); top += S(9); }
            if (note is not null) Write(g, note, plain, Soft, pad, top + (row - plain.Height) / 2);
            for (var i = 0; i < clips.Count; i++) DrawClip(g, _clips, clips[i], new RectangleF(S(6), top + i * row, size.Width - S(12), row), plain, 1);
        });
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Redraw(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && !Sliding) _grab = new Point(Cursor.Position.X - _shown.X, Cursor.Position.Y - _shown.Y);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_grab is { } g)
        {
            var next = new Point(Cursor.Position.X - g.X, Cursor.Position.Y - g.Y);
            // Satıra tıklarken elin titremesi sürükleme sayılmasın.
            if (!_dragging && Math.Abs(next.X - _shown.X) + Math.Abs(next.Y - _shown.Y) > S(5)) { _dragging = true; CancelClick(); }
            if (_dragging) { _at = next; Redraw(); return; }
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging) { (_settings.MiniX, _settings.MiniY) = (_at.X, _at.Y); _settings.Save(); }
        _grab = null;
        _dragging = false;
        base.OnMouseUp(e);
    }
}
