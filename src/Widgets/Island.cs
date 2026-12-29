using Kanko.Alerts;
using Kanko.Clip;
using Kanko.Documents;
using Kanko.Transfer;

namespace Kanko.Widgets;

/// <summary>
/// Ekranın üst ya da alt kenarında duran, fare üzerine gelince büyüyen gösterge.
/// Küçükken tıklamalar altındaki pencereye geçer, böylece tarayıcı sekmelerini kapatmaz.
/// </summary>
sealed class Island : Overlay
{
    const int Columns = 3, ClipRows = 5;
    readonly Settings _settings;
    readonly ClipStore _clips;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 60 };
    List<Cell> _small = [];
    float _open, _smallWidth;     // _open: 0 küçük, 1 büyük
    float _turn = 1;              // sayfa değişimi: 0 başladı, 1 bitti
    SizeF _turnFrom;
    bool _target, _covered;
    Notice? _notice;              // şu an çizilen bildirim; varken sayfaların yerini alır
    long _holdUntil, _hoverSince, _leftSince, _lastTick;
    Rectangle _bounds, _stay;     // _stay: kısa bir sayfaya geçince fare dışarıda kalıp ada kapanmasın
    /// <summary>Otomatik testte fare olmadan büyütmek için.</summary>
    public bool ForceOpen;
    public bool IsOpen => _open >= 1;
    public Point HitCenter(string id) { var a = Hits.Find(h => h.Id == id).Area; return PointToScreen(new Point((int)(a.X + a.Width / 2), (int)(a.Y + a.Height / 2))); }

    public Island(Settings settings, ClipStore clips, ConvertDesk desk, TransferDesk send, Action<bool> pick, Action openMain, Action close) : base(openMain, close, "Ada")
    {
        _settings = settings;
        _clips = clips;
        void Pick(bool toPhone) { pick(toPhone); Hold(4000); }
        AcceptFiles(desk, send, () => Pick(false), () => Pick(true));
        Location = Target.Bounds.Location; // doğru monitörün ölçeği alınsın
        _timer.Tick += (_, _) => Step();
    }

    Screen Target => Screen.AllScreens.FirstOrDefault(s => s.DeviceName == _settings.IslandScreen) ?? Screen.PrimaryScreen!;
    bool Low => _settings.IslandPlace.StartsWith("bottom");
    int Side => _settings.IslandPlace.EndsWith("left") ? -1 : _settings.IslandPlace.EndsWith("right") ? 1 : 0;
    /// <summary>Altta görev çubuğunun üstünde durur; üstte ekranın kenarına dayanır.</summary>
    static int Floor(Screen s) => s.WorkingArea.Bottom;
    int Start(Screen s, int width) => Side switch
    {
        -1 => s.WorkingArea.Left + (int)(12 * Scale96),
        // Sağ üstte pencerelerin küçült, büyüt ve kapat düğmeleri açık kalsın.
        1 => s.WorkingArea.Right - (int)((Low ? 12 : 160) * Scale96) - width,
        _ => s.Bounds.Left + (s.Bounds.Width - width) / 2,
    };

    public void Set(List<Cell> small, List<PageView> pages, bool layoutChanged)
    {
        _small = small;
        Views = pages;
        if (layoutChanged) _smallWidth = 0;
        Busy = Fullscreen(Target);
        _covered = _settings.IslandHideFullscreen && Busy;
        Redraw();
    }

    /// <summary>Fare uzakta olsa da kısa süre açık tutar; dosya seçme penceresi kapanınca düğmeler görünsün.</summary>
    void Hold(int ms) => _holdUntil = Environment.TickCount64 + ms;

    protected override string? LastPage { get => _settings.LastPage; set { _settings.LastPage = value; _settings.Save(); } }
    protected override int Clear => _settings.IslandClear;
    protected override int Zoom => _settings.IslandSize;
    public void Resized() { _smallWidth = 0; _stay = Rectangle.Empty; Preview(); }
    /// <summary>Saydamlık ayarlanırken görünecek bir şey kalsın: küçük hâli gizliyse ada açılır.</summary>
    public void Preview() { if (Tiny) Hold(1500); Redraw(); }
    protected override bool TakesNotices => _settings.NotifyIsland;
    protected override bool CanTurn => _open >= .6f && _notice is null;

    public override void ShowPage(int index)
    {
        if (index < 0 || index >= Views.Count || index == Current) return;
        Turned();
        _stay = _stay.IsEmpty ? _bounds : Rectangle.Union(_stay, _bounds);
        base.ShowPage(index);
    }

    void Turned() { using var g = Canvas(); _turnFrom = BodySize(g); _turn = 0; }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ClickThrough = true;
        _timer.Start();
        Redraw();
    }

    /// <summary>Yeni açılan ada hiç görünmezse çalışmıyor sanılır; içi tümüyle boşken bunu yazar.</summary>
    bool Blank => !_settings.IslandHide && _settings.IslandSmall.Count == 0 && _settings.Pages.All(p => p.Items.Count == 0);
    bool Tiny => !Blank && (_settings.IslandHide || _small.Count == 0);
    static string BlankText => L.T("Ada boş");

    void Step()
    {
        var now = Environment.TickCount64;
        var p = Cursor.Position;
        var target = Target;
        var screen = target.Bounds;
        if (Notice != _notice)
        {
            if (_open > 0) Turned(); else _turn = 1;
            _notice = Notice;
            if (_open > 0) Redraw();
        }
        // Küçükken: ekranın kenarına değen ya da göstergenin üzerinde kısa süre bekleyen fare açar.
        // Altta görev çubuğu varsa kenar sayılmaz: çubuğa giden fare adanın üstünden hızla geçer, orada beklemesi gerekir.
        int wide = (int)S(220), floor = Floor(target);
        var bar = Low && floor < screen.Bottom;
        var zone = _bounds.Width == 0 ? new Rectangle(Start(target, wide), Low ? floor - (bar ? 10 : 2) : screen.Top, wide, bar ? 10 : 2)
            : Low ? Rectangle.FromLTRB(_bounds.Left, _bounds.Top, _bounds.Right, floor) : Rectangle.FromLTRB(_bounds.Left, screen.Top, _bounds.Right, _bounds.Bottom);
        var over = !_covered && (zone.Contains(p) || _target && _stay.Contains(p) || now < _holdUntil) || ForceOpen || Sliding || _notice is not null;
        if (over) { _leftSince = 0; if (_hoverSince == 0) _hoverSince = now; } else { _hoverSince = 0; if (_leftSince == 0) _leftSince = now; }
        var edge = Low ? !bar && p.Y >= screen.Bottom - 2 : p.Y <= screen.Top + 1;
        if (!_target && over && (edge || ForceOpen || _notice is not null || now - _hoverSince > 250)) { _target = true; ClickThrough = false; }
        else if (_target && !over && now - _leftSince > 250) { _target = false; _stay = Rectangle.Empty; ClickThrough = true; }

        var goal = _target ? 1f : 0f;
        if (_open == goal && _turn >= 1) { _timer.Interval = 60; _lastTick = 0; return; }
        if (_lastTick == 0) { _lastTick = now; _timer.Interval = 15; }
        var step = SystemInformation.UIEffectsEnabled ? Math.Max(1, now - _lastTick) / 190f : 1;
        _lastTick = now;
        _open = goal > _open ? Math.Min(1, _open + step) : Math.Max(0, _open - step);
        _turn = Math.Min(1, _turn + step);
        Redraw();
    }

    static float Ease(float t) => 1 - MathF.Pow(1 - t, 3); // yatay hareket olmadan yumuşak yavaşlama
    float TileWidth => S(172);
    float TileHeight => S(74); // aradaki boşlukla
    float Gap => S(8);
    float Pad => S(16);
    Graphics Canvas() { var g = CreateGraphics(); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; return g; }

    /// <summary>Açık adanın boyu: bildirim varsa onun, yoksa sayfanın.</summary>
    SizeF BodySize(Graphics g)
    {
        if (_notice is not { } n) return PageSize(g, Views.Count > 0 ? Views[Current] : new("", "", [], []));
        return new(S(380) + 2 * Pad, NoticeHeight(g, n, S(380)) + 2 * S(16));
    }

    SizeF PageSize(Graphics g, PageView page)
    {
        var cols = Math.Clamp(page.Cells.Count, 1, Columns);
        var rows = (page.Cells.Count + cols - 1) / cols;
        float width = cols * TileWidth + 2 * Pad - Gap, height = rows * TileHeight;
        if (page.Clips)
        {
            width = Math.Max(width, S(_settings.Clip && _clips.Pinned.Any() ? 620 : 440));
            height += (rows > 0 ? S(8) : 0) + S(26) + ClipRowCount * S(29);
        }
        if (page.Converts)
        {
            width = Math.Max(width, S(440));
            height += S(ConvertHeight) + (height > 0 ? S(12) : S(4));
        }
        if (page.Sends)
        {
            width = Math.Max(width, S(440));
            height += S(SendHeight(false)) + (height > 0 ? S(12) : S(4));
        }
        if (page.Media)
        {
            width = Math.Max(width, S(440));
            height += S(MediaHeight) + (height > 0 ? S(12) : S(4));
        }
        if (page.Timer)
        {
            width = Math.Max(width, S(440));
            height += S(TimerHeight) + (height > 0 ? S(12) : S(4));
        }
        if (page.Notes)
        {
            width = Math.Max(width, S(440));
            height += NotesHeight(g, width - 2 * Pad) + (height > 0 ? S(12) : S(4));
        }
        if (page.Empty) { width = S(300); height = TileHeight; }
        return new(Math.Max(width, DotsWidth(g) + 2 * Pad), height + DotsHeight + S(22));
    }

    int ClipRowCount => _settings.Clip ? Math.Clamp(Math.Max(_clips.Recent.Take(ClipRows).Count(), _clips.Pinned.Take(ClipRows).Count()), 1, ClipRows) : 1;

    public override void Redraw()
    {
        if (!Visible) return;
        using Font bold = Bold(14), plain = Plain(12.5f);
        float gap = S(16), smallHeight = S(32);
        float Inner(Cell c) => c.Short.Length > 0 ? S(5) : 0; // saatin önünde ad yok, boşluk da olmasın
        float need, t = Ease(_open), turn = Ease(_turn);
        var page = Views.Count > 0 ? Views[Current] : new("", "", [], []);
        SizeF big;
        using (var g = Canvas())
        {
            need = _small.Sum(c => Measure(g, c.Short, plain) + c.Values.Sum(v => Inner(c) + Measure(g, v.Value!, bold))) + Math.Max(0, _small.Count - 1) * gap + S(36);
            if (Blank) need = Measure(g, BlankText, plain) + S(36);
            _smallWidth = Math.Max(_smallWidth, need);
            big = BodySize(g);
            if (turn < 1) big = new(_turnFrom.Width + (big.Width - _turnFrom.Width) * turn, _turnFrom.Height + (big.Height - _turnFrom.Height) * turn);
        }
        var small = Tiny ? new SizeF(S(70), S(4)) : new SizeF(_smallWidth, smallHeight);
        var size = new Size((int)MathF.Ceiling(small.Width + (big.Width - small.Width) * t), (int)MathF.Ceiling(small.Height + (big.Height - small.Height) * t));
        var screen = Target;
        var margin = Tiny && _open == 0 ? 0 : (int)S(6);
        var at = new Point(Start(screen, size.Width), Low ? Floor(screen) - margin - size.Height : screen.Bounds.Top + margin);
        var hidden = _covered && !ForceOpen || Tiny && _open == 0;
        _bounds = hidden ? Rectangle.Empty : new Rectangle(at, size);
        Hits.Clear();
        var radius = S(16) + S(12) * t;
        Render(at, size, radius, !hidden, g =>
        {
            if (hidden) return; // tamamen saydam
            DrawGlass(g, size, radius);
            var smallAlpha = Tiny ? 0 : 1 - t * 2.5f;
            if (smallAlpha > 0)
            {
                // Büyürken yazı, adanın sabit duran kenarında kalır.
                var x = (Side < 0 ? 0 : Side > 0 ? size.Width - small.Width : (size.Width - small.Width) / 2) + (small.Width - (need - S(36))) / 2;
                var y = Low ? size.Height - smallHeight : 0;
                if (Blank) Write(g, BlankText, plain, Fade(Soft, smallAlpha), x, y + (smallHeight - plain.Height) / 2);
                foreach (var c in _small)
                {
                    Write(g, c.Short, plain, Fade(Soft, smallAlpha), x, y + (smallHeight - plain.Height) / 2);
                    x += Measure(g, c.Short, plain);
                    foreach (var v in c.Values)
                    {
                        x += Inner(c);
                        Write(g, v.Value!, bold, Fade(LevelColor(v.Level), smallAlpha), x, y + (smallHeight - bold.Height) / 2);
                        x += Measure(g, v.Value!, bold);
                    }
                    x += gap;
                }
            }
            var bigAlpha = t * 2 - 1;
            if (bigAlpha <= 0) return;
            // Boyu değişirken içerik sayfa noktalarının üstüne taşmasın.
            if (turn < 1) g.SetClip(RectangleF.FromLTRB(0, _notice is not null ? 0 : Low ? S(6) : DotsHeight + S(4), size.Width, size.Height - (Low && _notice is null ? DotsHeight + S(4) : S(6))));
            if (_notice is { } n) DrawNotice(g, n, new RectangleF(Pad + S(4), S(16), size.Width - 2 * Pad - S(8), size.Height - 2 * S(16)), t < 1 || turn < 1 ? Math.Min(.99f, bigAlpha * turn) : 1);
            else
            {
                // Altta dururken ada yukarı doğru büyür; içerik alt kenara göre yerinde kalsın.
                if (Low) g.TranslateTransform(0, size.Height - MathF.Ceiling(PageSize(g, page).Height));
                DrawPage(g, page, size.Width, bigAlpha * turn);
                g.ResetTransform();
            }
            g.ResetClip();
            if (_notice is null) DrawDots(g, size.Width, Low ? size.Height - S(11 + 25) : S(11), bigAlpha, Side);
            if (t < 1 || turn < 1) Hits.Clear(); // hareket ederken yanlış yere tıklanmasın
        });
    }

    void DrawPage(Graphics g, PageView page, float width, float alpha)
    {
        using Font plain = Plain(12.5f), text = Plain(13.5f), value = Plain(21);
        using var plate = new SolidBrush(Fade(White(24), alpha));
        var top = (Low ? 0 : DotsHeight) + S(14);
        if (page.Empty) { Write(g, L.T("Bu sayfa boş. Uygulamalar, Ada bölümünden bir şeyler ekle."), plain, Fade(Soft, alpha), Pad, top + S(12)); return; }
        var cols = Math.Clamp(page.Cells.Count, 1, Columns);
        // Pano ya da sekmeler sayfayı genişletince kutular alana yayılır.
        var tile = (width - 2 * Pad + Gap) / cols;
        for (var i = 0; i < page.Cells.Count; i++)
        {
            var plateBox = new RectangleF(Pad + i % cols * tile, top + i / cols * TileHeight, tile - Gap, TileHeight - Gap);
            using (var shape = Rounded(plateBox, S(16))) g.FillPath(plate, shape);
            float x = plateBox.X + S(13), y = plateBox.Y, w = plateBox.Width - S(26);
            Icons.Draw(g, page.Cells[i].Values[0].Group, Fade(Soft, alpha), x, y + S(10), S(15));
            Write(g, page.Cells[i].Label, plain, Fade(Soft, alpha), x + S(21), y + S(9), w - S(21));
            var vx = x;
            using var f = Fit(g, page.Cells[i], w, value);
            foreach (var v in page.Cells[i].Values)
            {
                Write(g, v.Value!, f, Fade(LevelColor(v.Level), alpha), vx, y + S(30), x + w - vx + S(4));
                vx += Measure(g, v.Value!, f) + S(9);
            }
        }
        var bottom = PageSize(g, page).Height - S(14) - (Low ? DotsHeight : 0);
        if (page.Sends)
        {
            var box = S(SendHeight(false));
            DrawSend(g, new RectangleF(Pad, bottom - box, width - 2 * Pad, box), text, plain, alpha, false);
            bottom -= box + S(12);
        }
        if (page.Converts) { DrawConvert(g, new RectangleF(Pad, bottom - S(ConvertHeight), width - 2 * Pad, S(ConvertHeight)), text, plain, alpha); bottom -= S(ConvertHeight) + S(12); }
        if (page.Media) { DrawMedia(g, new RectangleF(Pad, bottom - S(MediaHeight), width - 2 * Pad, S(MediaHeight)), text, plain, alpha); bottom -= S(MediaHeight) + S(12); }
        if (page.Timer) { DrawTimer(g, new RectangleF(Pad, bottom - S(TimerHeight), width - 2 * Pad, S(TimerHeight)), text, plain, alpha); bottom -= S(TimerHeight) + S(12); }
        if (page.Notes) { var box = NotesHeight(g, width - 2 * Pad); DrawNotes(g, new RectangleF(Pad, bottom - box, width - 2 * Pad, box), text, plain, alpha); }
        if (!page.Clips) return;
        var rows = (page.Cells.Count + cols - 1) / cols;
        top += rows * TileHeight + (rows > 0 ? S(8) : 0);
        var pinned = _settings.Clip ? _clips.Pinned.Take(ClipRows).ToList() : [];
        var recent = _settings.Clip ? _clips.Recent.Take(ClipRows).ToList() : [];
        void Column(string title, List<ClipItem> items, string empty, float x, float w)
        {
            Write(g, title, plain, Fade(Soft, alpha), x + S(8), top + S(3), w);
            if (items.Count == 0) Write(g, empty, text, Fade(Soft, alpha), x + S(8), top + S(30), w);
            for (var i = 0; i < items.Count; i++) DrawClip(g, _clips, items[i], new RectangleF(x, top + S(26) + i * S(29), w, S(28)), text, alpha);
        }
        float left = Pad - S(8), full = width - 2 * left, half = (full - S(12)) / 2;
        var none = !_settings.Clip ? L.T("Pano geçmişi kapalı. Ana pencereden açabilirsin.") : _settings.ClipPaused ? L.T("Pano duraklatıldı") : L.T("Henüz bir şey kopyalanmadı");
        Column(_settings.Clip && _settings.ClipPaused ? L.T("Son kopyalananlar (duraklatıldı)") : L.T("Son kopyalananlar"), recent, none, left, pinned.Count > 0 ? half : full);
        if (pinned.Count > 0) Column(L.T("Sabitlenenler"), pinned, "", left + half + S(12), half);
    }

    /// <summary>Çok değer seçilen kutuda yazıyı sığacak kadar küçültür.</summary>
    Font Fit(Graphics g, Cell c, float width, Font f)
    {
        var need = c.Values.Sum(v => Measure(g, v.Value!, f)) + (c.Values.Count - 1) * S(9);
        return new Font(f.FontFamily, Math.Max(S(10), f.Size * Math.Min(1, width / Math.Max(1, need))), GraphicsUnit.Pixel);
    }

    protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
}
