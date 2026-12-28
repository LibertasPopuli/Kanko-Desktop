using Kanko.Clip;
using Kanko.Documents;
using Kanko.Transfer;

namespace Kanko.Widgets;

/// <summary>Adanın açıkken gösterilen bir sayfası.</summary>
record PageView(string Id, string Name, List<Cell> Cells, bool Clips, bool Converts, bool Sends);

/// <summary>
/// Ekranın üst ortasında duran, fare üzerine gelince büyüyen gösterge.
/// Küçükken tıklamalar altındaki pencereye geçer, böylece tarayıcı sekmelerini kapatmaz.
/// </summary>
sealed class Island : Overlay
{
    const int Columns = 3, ClipRows = 5;
    readonly Settings _settings;
    readonly ClipStore _clips;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 60 };
    List<Cell> _small = [];
    List<PageView> _pages = [];
    float _open, _smallWidth;     // _open: 0 küçük, 1 büyük
    float _turn = 1;              // sayfa değişimi: 0 başladı, 1 bitti
    SizeF _turnFrom;
    bool _target, _covered;
    long _holdUntil, _hoverSince, _leftSince, _lastTick, _lastTurn;
    int _wheel;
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
    /// <summary>En son bakılan sayfa; silinmişse ilk sayfa.</summary>
    int Current => Math.Max(0, _pages.FindIndex(p => p.Id == _settings.LastPage));

    public void Set(List<Cell> small, List<PageView> pages, bool layoutChanged)
    {
        _small = small;
        _pages = pages;
        if (layoutChanged) _smallWidth = 0;
        _covered = _settings.IslandHideFullscreen && Fullscreen(Target);
        Redraw();
    }

    /// <summary>Fare uzakta olsa da kısa süre açık tutar; dosya seçme penceresi kapanınca düğmeler görünsün.</summary>
    void Hold(int ms) => _holdUntil = Environment.TickCount64 + ms;

    protected override bool FilesOver()
    {
        if (_pages.Count == 0) return false;
        if (_pages[Current] is { Converts: true } or { Sends: true }) return true;
        var page = _pages.FindIndex(p => p.Converts || p.Sends);
        ShowPage(page);
        return page >= 0;
    }

    public void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Count || index == Current) return;
        using (var g = Canvas()) _turnFrom = PageSize(g, _pages[Current]);
        _turn = 0;
        _stay = _stay.IsEmpty ? _bounds : Rectangle.Union(_stay, _bounds);
        _settings.LastPage = _pages[index].Id;
        _settings.Save();
        Redraw();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var now = Environment.TickCount64;
        if (_open < .6f || _pages.Count < 2 || now - _lastTurn < 160) return; // tek kaydırmada birkaç sayfa atlamasın
        if (Math.Sign(e.Delta) != Math.Sign(_wheel)) _wheel = 0;
        _wheel += e.Delta;
        if (Math.Abs(_wheel) < 120) return;
        ShowPage((Current + (_wheel < 0 ? 1 : _pages.Count - 1)) % _pages.Count);
        (_wheel, _lastTurn) = (0, now);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ClickThrough = true;
        _timer.Start();
        Redraw();
    }

    bool Tiny => _settings.IslandHide || _small.Count == 0;

    void Step()
    {
        var now = Environment.TickCount64;
        var p = Cursor.Position;
        var screen = Target.Bounds;
        // Küçükken: üst kenara değen ya da göstergenin üzerinde kısa süre bekleyen fare açar.
        var zone = _bounds.Width == 0 ? new Rectangle(screen.Left + screen.Width / 2 - (int)S(110), screen.Top, (int)S(220), 2)
            : Rectangle.FromLTRB(_bounds.Left, screen.Top, _bounds.Right, _bounds.Bottom);
        var over = !_covered && (zone.Contains(p) || _target && _stay.Contains(p) || now < _holdUntil) || ForceOpen;
        if (over) { _leftSince = 0; if (_hoverSince == 0) _hoverSince = now; } else { _hoverSince = 0; if (_leftSince == 0) _leftSince = now; }
        var edge = p.Y <= screen.Top + 1;
        if (!_target && over && (edge || ForceOpen || now - _hoverSince > 250)) { _target = true; ClickThrough = false; }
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
    float TabsHeight => _pages.Count > 1 ? S(40) : 0;
    Graphics Canvas() { var g = CreateGraphics(); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; return g; }

    float TabsWidth(Graphics g)
    {
        if (_pages.Count < 2) return 0;
        using var f = Plain(12.5f);
        return _pages.Sum(p => Measure(g, p.Name, f) + S(22)) + S(16);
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
        if (rows == 0 && page is { Clips: false, Converts: false, Sends: false }) { width = S(300); height = TileHeight; }
        return new(Math.Max(width, TabsWidth(g)), height + TabsHeight + S(22));
    }

    int ClipRowCount => _settings.Clip ? Math.Clamp(Math.Max(_clips.Recent.Take(ClipRows).Count(), _clips.Pinned.Take(ClipRows).Count()), 1, ClipRows) : 1;

    public override void Redraw()
    {
        if (!Visible) return;
        using Font bold = Bold(14), plain = Plain(12.5f);
        float gap = S(16), smallHeight = S(32);
        float Inner(Cell c) => c.Short.Length > 0 ? S(5) : 0; // saatin önünde ad yok, boşluk da olmasın
        float need, t = Ease(_open), turn = Ease(_turn);
        var page = _pages.Count > 0 ? _pages[Current] : new("", "", [], false, false, false);
        SizeF big;
        using (var g = Canvas())
        {
            need = _small.Sum(c => Measure(g, c.Short, plain) + c.Values.Sum(v => Inner(c) + Measure(g, v.Value!, bold))) + Math.Max(0, _small.Count - 1) * gap + S(36);
            _smallWidth = Math.Max(_smallWidth, need);
            big = PageSize(g, page);
            if (turn < 1) big = new(_turnFrom.Width + (big.Width - _turnFrom.Width) * turn, _turnFrom.Height + (big.Height - _turnFrom.Height) * turn);
        }
        var small = Tiny ? new SizeF(S(70), S(4)) : new SizeF(_smallWidth, smallHeight);
        var size = new Size((int)MathF.Ceiling(small.Width + (big.Width - small.Width) * t), (int)MathF.Ceiling(small.Height + (big.Height - small.Height) * t));
        var screen = Target.Bounds;
        var at = new Point(screen.Left + (screen.Width - size.Width) / 2, screen.Top + (Tiny && _open == 0 ? 0 : (int)S(6)));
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
                var x = (size.Width - (need - S(36))) / 2;
                foreach (var c in _small)
                {
                    Write(g, c.Short, plain, Fade(Soft, smallAlpha), x, (smallHeight - plain.Height) / 2);
                    x += Measure(g, c.Short, plain);
                    foreach (var v in c.Values)
                    {
                        x += Inner(c);
                        Write(g, v.Value!, bold, Fade(LevelColor(v.Level), smallAlpha), x, (smallHeight - bold.Height) / 2);
                        x += Measure(g, v.Value!, bold);
                    }
                    x += gap;
                }
            }
            var bigAlpha = t * 2 - 1;
            if (bigAlpha <= 0) return;
            DrawTabs(g, size.Width, bigAlpha);
            DrawPage(g, page, size.Width, bigAlpha * turn);
            if (t < 1 || turn < 1) Hits.Clear(); // hareket ederken yanlış yere tıklanmasın
        });
    }

    void DrawTabs(Graphics g, float width, float alpha)
    {
        if (_pages.Count < 2) return;
        using Font f = Plain(12.5f);
        var x = (width - (TabsWidth(g) - S(16))) / 2;
        for (var i = 0; i < _pages.Count; i++)
        {
            var index = i;
            var id = "tab:" + _pages[i].Id;
            var r = new RectangleF(x, S(11), Measure(g, _pages[i].Name, f) + S(22), S(27));
            var on = i == Current;
            if (on || Hover == id)
            {
                using var shape = Rounded(r, S(13.5f));
                using var fill = new SolidBrush(Fade(Color.FromArgb(on ? 255 : 34, 255, 255, 255), alpha));
                g.FillPath(fill, shape);
            }
            Write(g, _pages[i].Name, f, Fade(on ? OnWhite : Soft, alpha), x + S(11), r.Y + (r.Height - f.Height) / 2);
            Hits.Add((r, id, () => ShowPage(index)));
            x += r.Width;
        }
    }

    void DrawPage(Graphics g, PageView page, float width, float alpha)
    {
        using Font plain = Plain(12.5f), text = Plain(13.5f), value = Plain(21);
        using var plate = new SolidBrush(Fade(Color.FromArgb(24, 255, 255, 255), alpha));
        var top = S(12) + TabsHeight;
        if (page.Cells.Count == 0 && page is { Clips: false, Converts: false, Sends: false }) { Write(g, "Bu sayfa boş. Uygulamalar, Ada bölümünden bir şeyler ekle.", plain, Fade(Soft, alpha), Pad, top + S(12)); return; }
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
        var bottom = PageSize(g, page).Height - S(14);
        if (page.Sends)
        {
            var box = S(SendHeight(false));
            DrawSend(g, new RectangleF(Pad, bottom - box, width - 2 * Pad, box), text, plain, alpha, false);
            bottom -= box + S(12);
        }
        if (page.Converts) DrawConvert(g, new RectangleF(Pad, bottom - S(ConvertHeight), width - 2 * Pad, S(ConvertHeight)), text, plain, alpha);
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
        var none = !_settings.Clip ? "Pano geçmişi kapalı. Ana pencereden açabilirsin." : _settings.ClipPaused ? "Pano duraklatıldı" : "Henüz bir şey kopyalanmadı";
        Column(_settings.Clip && _settings.ClipPaused ? "Son kopyalananlar (duraklatıldı)" : "Son kopyalananlar", recent, none, left, pinned.Count > 0 ? half : full);
        if (pinned.Count > 0) Column("Sabitlenenler", pinned, "", left + half + S(12), half);
    }

    /// <summary>Çok değer seçilen kutuda yazıyı sığacak kadar küçültür.</summary>
    Font Fit(Graphics g, Cell c, float width, Font f)
    {
        var need = c.Values.Sum(v => Measure(g, v.Value!, f)) + (c.Values.Count - 1) * S(9);
        return new Font(f.FontFamily, Math.Max(S(10), f.Size * Math.Min(1, width / Math.Max(1, need))), GraphicsUnit.Pixel);
    }

    protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
}
