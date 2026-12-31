using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Kanko.Clip;
using Kanko.Documents;
using Kanko.Media;
using Kanko.Transfer;

namespace Kanko.Widgets;

/// <summary>Kenarları yumuşak, saydam, hep üstte duran ve odağı hiç almayan pencere.</summary>
abstract partial class Overlay : Form
{
    protected static Color White(int alpha) => Sky.Dark ? Color.FromArgb(alpha, 214, 216, 223) : Color.FromArgb(alpha, Color.White);
    protected static Color Ink => White(255);
    protected static Color Soft => White(208);
    protected static Color Accent => Sky.Dark ? Color.FromArgb(219, 168, 120) : Color.FromArgb(255, 196, 138);
    static readonly Color Warm = Color.FromArgb(255, 178, 122), Hot = Color.FromArgb(255, 157, 143);
    /// <summary>Beyaz düğmenin üstündeki yazı.</summary>
    protected static readonly Color OnWhite = Color.FromArgb(30, 42, 80);
    /// <summary>Son çizilen görüntü; otomatik testte kaydedilir.</summary>
    public Bitmap? LastFrame { get; private set; }
    public bool KeepFrames;
    /// <summary>Son çizilen yer.</summary>
    public Rectangle Drawn { get; private set; }

    protected Overlay(Action openMain, Action close, string name)
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Kanko " + name;
        var menu = new ContextMenuStrip();
        menu.Items.Add(L.T("Ana pencereyi aç"), null, (_, _) => openMain());
        menu.Items.Add(L.T(name + " kapat"), null, (_, _) => close());
        ContextMenuStrip = menu;
        OpenMain = openMain;
        DoubleClick += (_, _) => { if (HitAt() is null) openMain(); };
    }

    // ---- Tıklanabilir alanlar: her çizimde yeniden doldurulur ----
    protected readonly Action OpenMain;
    protected readonly List<(RectangleF Area, string Id, Action Act)> Hits = [];
    protected string? Hover;
    string? _down;

    string? HitAt() { var p = PointToClient(Cursor.Position); return Hits.FindLast(h => h.Area.Contains(p)).Id; }
    void Track()
    {
        var id = HitAt();
        if (id == Hover) return;
        Hover = id;
        Cursor = id is null ? Cursors.Default : Cursors.Hand;
        Redraw();
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_slide is null) Track(); else SlideTo(e.X); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Hover is not null) { Hover = null; Redraw(); } }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _down = e.Button == MouseButtons.Left ? HitAt() : null;
        if (_down is null || _sliders.Find(s => s.Id == _down) is not { Id: not null } slider) return;
        _slide = slider;
        SlideTo(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_slide is { } slide)
        {
            (_slide, _down) = (null, null);
            if (!slide.Live) slide.Set(_slideAt);
            Redraw();
            return;
        }
        var id = _down;
        _down = null;
        if (e.Button != MouseButtons.Left || id is null || id != HitAt()) return;
        Hits.FindLast(h => h.Id == id).Act();
        if (!IsDisposed) Redraw();
    }
    /// <summary>Sürükleme başladı, bırakınca tıklama sayılmasın.</summary>
    protected void CancelClick() => _down = null;

    // ---- Sürgüler: oynatma çubuğu ve ses ----
    readonly List<(RectangleF Track, string Id, Action<double> Set, bool Live)> _sliders = [];
    (RectangleF Track, string Id, Action<double> Set, bool Live)? _slide;
    double _slideAt;
    /// <summary>Bir sürgü tutuluyor; pencere o sırada taşınmaz, ada kapanmaz.</summary>
    protected bool Sliding => _slide is not null;
    void SlideTo(float x)
    {
        if (_slide is not { } s) return;
        _slideAt = Math.Clamp((x - s.Track.X) / s.Track.Width, 0, 1);
        if (s.Live) s.Set(_slideAt);
        Redraw();
    }
    /// <summary>live: kaydırırken uygulanır, değilse bırakınca. set null ise yalnızca gösterir. Çizilen değeri döndürür.</summary>
    double Slider(Graphics g, RectangleF track, string id, double value, float alpha, Action<double>? set, bool live)
    {
        var held = _slide?.Id == id;
        if (held) value = _slideAt;
        value = Math.Clamp(value, 0, 1);
        using Brush rest = new SolidBrush(Fade(White(48), alpha)), bar = new SolidBrush(Fade(set is null ? Soft : Ink, alpha));
        using (var p = Rounded(track, track.Height / 2)) g.FillPath(rest, p);
        var done = track with { Width = (float)(track.Width * value) };
        if (done.Width >= track.Height) using (var p = Rounded(done, track.Height / 2)) g.FillPath(bar, p);
        if (set is null) return value;
        if (held || Hover == id) { var d = S(11); g.FillEllipse(bar, track.X + done.Width - d / 2, track.Y + (track.Height - d) / 2, d, d); }
        _sliders.Add((track, id, set, live));
        Hits.Add((RectangleF.Inflate(track, S(5), S(8)), id, () => { }));
        return value;
    }

    // ---- Sayfalar: bulunulan sayfanın adı, ötekiler birer nokta ----
    protected List<PageView> Views = [];
    /// <summary>En son bakılan sayfanın kimliği; ayarlarda durur.</summary>
    protected abstract string? LastPage { get; set; }
    /// <summary>En son bakılan sayfa; silinmişse ilk sayfa.</summary>
    protected int Current => Math.Max(0, Views.FindIndex(p => p.Id == LastPage));
    protected virtual bool CanTurn => true;
    int _wheel;
    long _lastTurn;

    public virtual void ShowPage(int index)
    {
        if (index < 0 || index >= Views.Count || index == Current) return;
        LastPage = Views[index].Id;
        Redraw();
    }

    /// <summary>Tekerlek ya da dokunmatik yüzeyde kaydırma. Artı değer önceki sayfadır.</summary>
    void Turn(int delta)
    {
        var now = Environment.TickCount64;
        if (!CanTurn || Views.Count < 2 || now - _lastTurn < 160) return; // tek kaydırmada birkaç sayfa atlamasın
        if (Math.Sign(delta) != Math.Sign(_wheel)) _wheel = 0;
        _wheel += delta;
        if (Math.Abs(_wheel) < 120) return;
        ShowPage((Current + (_wheel < 0 ? 1 : Views.Count - 1)) % Views.Count);
        (_wheel, _lastTurn) = (0, now);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Hover is "media-volume" or "media-mute" && Media?.Now is { Volume: { } level } n) { Media.SetVolume((n.Muted ? 0 : level) + e.Delta / 120.0 * .04); Redraw(); }
        else Turn(e.Delta);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x020E) { Turn(-(short)((long)m.WParam >> 16)); m.Result = 1; return; } // WM_MOUSEHWHEEL
        base.WndProc(ref m);
    }

    const float DotStep = 19;
    protected float DotsHeight => Views.Count > 1 ? S(33) : 0;
    protected float DotsWidth(Graphics g)
    {
        if (Views.Count < 2) return 0;
        using var f = Bold(12.5f);
        return Views.Max(p => Measure(g, p.Name, f)) + S(16) + (Views.Count - 1) * S(DotStep) + S(20);
    }
    /// <summary>
    /// Şerit pencerenin sabit kenarındadır (ada altta dururken altta, yoksa üstte) ve eni değişmez: sayfaların boyu farklı olsa da yuvarlaklar farenin altından kaçmaz. top: şeridin üst kenarı. side: -1 sola, 1 sağa yaslı; köşede duran pencerenin eni sayfayla değişince şerit yana kaymasın.
    /// </summary>
    protected void DrawDots(Graphics g, float width, float top, float alpha, int side = 0)
    {
        if (Views.Count < 2) return;
        using var f = Bold(12.5f);
        float name = Views.Max(p => Measure(g, p.Name, f)) + S(16), full = name + (Views.Count - 1) * S(DotStep) + S(12), height = S(25);
        var box = new RectangleF(side < 0 ? S(14) : side > 0 ? width - S(14) - full : (width - full) / 2, top, full, height);
        using (var shape = Rounded(box, height / 2)) using (var fill = new SolidBrush(Fade(White(30), alpha))) g.FillPath(fill, shape);
        var x = box.X + S(6);
        for (var i = 0; i < Views.Count; i++)
        {
            if (i == Current) { Write(g, Views[i].Name, f, Fade(Ink, alpha), x + (name - Measure(g, Views[i].Name, f)) / 2, box.Y + (height - f.Height) / 2); x += name; continue; }
            var index = i;
            var id = "tab:" + Views[i].Id;
            var d = S(Hover == id ? 9 : 7);
            using var dot = new SolidBrush(Fade(White(Hover == id ? 255 : 120), alpha));
            g.FillEllipse(dot, x + (S(DotStep) - d) / 2, box.Y + (height - d) / 2, d, d);
            Hits.Add((new RectangleF(x, box.Y, S(DotStep), height), id, () => ShowPage(index)));
            x += S(DotStep);
        }
    }

    // ---- Medya alanı ----
    public MediaHub? Media;
    protected float MediaHeight => Media?.Now is null ? 84 : 136;

    static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    protected void DrawMedia(Graphics g, RectangleF r, Font f, Font small, float alpha)
    {
        if (Media is not { } media) return;
        media.Touch();
        if (media.Now is not { } now)
        {
            void Center(string text, Font font, Color c, float y) => Write(g, text, font, Fade(c, alpha), Math.Max(r.X, r.X + (r.Width - Measure(g, text, font)) / 2), y, r.Width);
            Center(L.T("Şu an bir şey çalmıyor"), f, Ink, r.Y + S(20));
            Center(L.T("Spotify, YouTube ya da video açınca gelir"), small, Soft, r.Y + S(43));
            return;
        }
        float art = S(54), tx = r.X + art + S(13), tw = r.Right - tx;
        var frame = new RectangleF(r.X, r.Y, art, art);
        using (var shape = Rounded(frame, S(12)))
        {
            using var plate = new SolidBrush(Fade(White(34), alpha));
            g.FillPath(plate, shape);
            if (now.Art is { } picture)
            {
                // Kenarları yumuşak kalsın diye resim kırpılmaz, fırça olarak doldurulur.
                using var fade = new ImageAttributes();
                fade.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
                using var brush = new TextureBrush(picture, new Rectangle(0, 0, picture.Width, picture.Height), fade);
                brush.TranslateTransform(frame.X, frame.Y);
                brush.ScaleTransform(art / picture.Width, art / picture.Height);
                g.FillPath(brush, shape);
            }
            else Icons.Draw(g, "media", Fade(Soft, alpha), r.X + art / 2 - S(11), r.Y + art / 2 - S(11), S(22));
        }
        using (var title = Bold(14.5f)) Write(g, now.Title, title, Fade(Ink, alpha), tx, r.Y - S(1), tw);
        var alone = now.Artist.Length == 0;
        if (!alone) Write(g, now.Artist, small, Fade(Soft, alpha), tx, r.Y + S(20), tw);
        var app = now.Sources > 1 ? $"{now.App}, {now.Source}/{now.Sources}" : now.App;
        var ay = r.Y + S(alone ? 21 : 38);
        Write(g, app, small, Fade(now.Sources > 1 ? Hover == "media-source" ? Ink : Accent : White(160), alpha), tx, ay, tw);
        if (now.Sources > 1) Hits.Add((new RectangleF(tx, ay - S(2), Math.Min(tw, Measure(g, app, small)), S(20)), "media-source", media.Switch));

        if (now.Length > 0)
        {
            var part = Slider(g, new RectangleF(r.X, r.Y + S(66), r.Width, S(5)), "media-seek", now.Now / now.Length, alpha, now.CanSeek ? media.Seek : null, false);
            var end = Clock(now.Length);
            Write(g, Clock(part * now.Length), small, Fade(Soft, alpha), r.X, r.Y + S(76));
            Write(g, end, small, Fade(Soft, alpha), r.Right - Measure(g, end, small), r.Y + S(76));
        }

        float cy = r.Y + S(116), x = r.X;
        void Button(string id, float size, bool on, Action act, Action<Color, float, float> draw, bool main = false)
        {
            var b = new RectangleF(x, cy - size / 2, size, size);
            if (main || on && Hover == id) { using var fill = new SolidBrush(Fade(White(main ? on ? Hover == id ? 225 : 255 : 90 : 34), alpha)); g.FillEllipse(fill, b); }
            draw(Fade(main ? OnWhite : on ? Ink : White(80), alpha), b.X + size / 2, cy);
            if (on) Hits.Add((b, id, act));
            x += size + S(4);
        }
        void Shape(Color c, params PointF[] points) { using var b = new SolidBrush(c); using var p = new Pen(c, S(1.6f)) { LineJoin = LineJoin.Round }; g.FillPolygon(b, points); g.DrawPolygon(p, points); }
        void Skip(Color c, float px, float py, int way)
        {
            float w = S(4.6f) * way, h = S(4.8f);
            Shape(c, new(px - w, py - h), new(px - w, py + h), new(px + w * .7f, py));
            using var pen = new Pen(c, S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, px + w * 1.25f, py - h, px + w * 1.25f, py + h);
        }
        Button("media-previous", S(32), now.CanPrevious, media.Previous, (c, px, py) => Skip(c, px, py, -1));
        Button("media-toggle", S(38), now.CanToggle, media.Toggle, (c, px, py) =>
        {
            if (!now.Runs) { Shape(c, new(px - S(4), py - S(6)), new(px - S(4), py + S(6)), new(px + S(6), py)); return; }
            using var pen = new Pen(c, S(3.4f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, px - S(3.8f), py - S(5), px - S(3.8f), py + S(5));
            g.DrawLine(pen, px + S(3.8f), py - S(5), px + S(3.8f), py + S(5));
        }, true);
        Button("media-next", S(32), now.CanNext, media.Next, (c, px, py) => Skip(c, px, py, 1));

        // Uygulamanın kendi sesi; bilgisayarın genel sesine dokunulmaz.
        var known = now.Volume is not null;
        var silent = now.Muted || now.Volume is <= 0;
        var track = Math.Min(S(150), r.Right - x - S(46));
        x = r.Right - track - S(40);
        Button("media-mute", S(32), known, media.Mute, (c, px, py) =>
        {
            Shape(c, new(px - S(7), py - S(2.5f)), new(px - S(4), py - S(2.5f)), new(px, py - S(6)), new(px, py + S(6)), new(px - S(4), py + S(2.5f)), new(px - S(7), py + S(2.5f)));
            using var pen = new Pen(c, S(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (silent) { g.DrawLine(pen, px + S(3.5f), py - S(3), px + S(8.5f), py + S(3)); g.DrawLine(pen, px + S(3.5f), py + S(3), px + S(8.5f), py - S(3)); return; }
            g.DrawArc(pen, px - S(2), py - S(4), S(7), S(8), -50, 100);
            if (now.Volume > .5f) g.DrawArc(pen, px - S(3.5f), py - S(7), S(12), S(14), -50, 100);
        });
        if (known) Slider(g, new RectangleF(r.Right - track, cy - S(2.5f), track, S(5)), "media-volume", now.Muted ? 0 : now.Volume!.Value, alpha, media.SetVolume, true);
        else Write(g, L.T("Ses bulunamadı"), small, Fade(White(150), alpha), r.Right - track, cy - small.Height / 2f, track);
    }

    /// <summary>Tek satırlık pano kaydı. Tıklanınca panoya kopyalar.</summary>
    protected void DrawClip(Graphics g, ClipStore clips, ClipItem c, RectangleF r, Font f, float alpha)
    {
        var id = "clip:" + c.Id;
        Hits.Add((r, id, () => clips.Copy(c.Id)));
        int A(int a) => (int)(a * Math.Clamp(alpha, 0, 1));
        if (Hover == id)
        {
            using var shape = Rounded(r, S(7));
            using var fill = new SolidBrush(White(A(28)));
            g.FillPath(fill, shape);
        }
        float x = r.X + S(8), end = r.Right - S(8);
        if (clips.JustCopied(c.Id)) { Write(g, L.T("Kopyalandı, yapıştırabilirsin"), f, Color.FromArgb(A(255), Accent), x, r.Y + (r.Height - f.Height) / 2, end - x); return; }
        if (c.Kind == "image" && clips.Thumbnail(c) is { } picture)
        {
            var side = r.Height - S(6);
            var width = Math.Clamp(side * picture.Width / picture.Height, side * .6f, side * 2.2f);
            using var fade = new ImageAttributes();
            fade.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
            g.DrawImage(picture, new Rectangle((int)x, (int)(r.Y + S(3)), (int)width, (int)side), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, fade);
            x += width + S(8);
        }
        Write(g, c.Label, f, Color.FromArgb(A(255), c.Kind == "link" ? Accent : Ink), x, r.Y + (r.Height - f.Height) / 2, end - x);
    }

    // ---- Dosya bırakma: Dönüştür ve QR Transfer alanları ----
    protected const float ConvertHeight = 96;
    /// <summary>Dosya seçme penceresini açar.</summary>
    Action? _pickConvert, _pickSend;
    ConvertDesk? _desk;
    bool _tools; // dosyaya özel işlemler açık mı
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public Action? OpenTools { get; init; }
    TransferDesk? _send;
    RectangleF _convertArea, _sendArea; // her çizimde yeniden doldurulur
    bool _files;                        // üzerinde dosya sürükleniyor
    string? _drop;                      // bırakılırsa gideceği yer

    protected void AcceptFiles(ConvertDesk desk, TransferDesk send, Action pickConvert, Action pickSend) { (_desk, _send, _pickConvert, _pickSend) = (desk, send, pickConvert, pickSend); AllowDrop = true; }
    /// <summary>Üzerine dosya getirildi. Açık sayfada bırakılacak alan yoksa olan ilk sayfaya geçer; hiç yoksa false döner.</summary>
    bool FilesOver()
    {
        if (Views.Count == 0) return false;
        if (Views[Current] is { Converts: true } or { Sends: true }) return true;
        var page = Views.FindIndex(p => p.Converts || p.Sends);
        ShowPage(page);
        return page >= 0;
    }
    string? DropTarget() =>
        !_files ? null
        : !_sendArea.IsEmpty && (_convertArea.IsEmpty || _sendArea.Contains(PointToClient(Cursor.Position))) ? "send"
        : !_convertArea.IsEmpty ? "convert" : null;
    void Dragging(DragEventArgs e)
    {
        // Dosya sürüklerken sayfa adının üstüne gelmek o sayfaya geçirir.
        if (_files && HitAt() is { } id && id.StartsWith("tab:")) Hits.FindLast(h => h.Id == id).Act();
        var next = DropTarget();
        if (next != _drop) { _drop = next; Redraw(); }
        e.Effect = _files ? DragDropEffects.Copy : DragDropEffects.None;
    }
    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        _files = _desk is not null && e.Data?.GetDataPresent(DataFormats.FileDrop) == true && FilesOver();
        Dragging(e);
    }
    protected override void OnDragOver(DragEventArgs e) { base.OnDragOver(e); Dragging(e); }
    protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); _files = false; _drop = null; Redraw(); }
    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        var target = DropTarget();
        _files = false;
        _drop = null;
        if (target is not null && e.Data?.GetData(DataFormats.FileDrop) is string[] files) { if (target == "send") _send!.Add(files); else _desk!.Add(files); }
        Redraw();
    }

    protected static Color Fade(Color c, float alpha) => Color.FromArgb((int)(c.A * Math.Clamp(alpha, 0, 1)), c);
    /// <summary>Hap biçimli düğme çizer, bir sonrakinin başlayacağı yeri döndürür.</summary>
    float Pill(Graphics g, Font f, string id, string label, float x, float y, float alpha, Action act, bool main = false)
    {
        var b = new RectangleF(x, y, PillWidth(g, f, label), S(27));
        using var shape = Rounded(b, S(13.5f));
        using var fill = new SolidBrush(Fade(White(main ? Hover == id ? 225 : 255 : Hover == id ? 72 : 42), alpha));
        g.FillPath(fill, shape);
        Write(g, label, f, Fade(main ? OnWhite : Ink, alpha), x + S(11), y + (b.Height - f.Height) / 2);
        Hits.Add((b, id, act));
        return b.Right + S(6);
    }
    float PillWidth(Graphics g, Font f, string label) => Measure(g, label, f) + S(22);
    void Dashed(Graphics g, RectangleF r, bool hot, bool dropping, float alpha)
    {
        using var shape = Rounded(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), S(16));
        using var fill = new SolidBrush(Fade(Color.FromArgb(hot ? 34 : 12, dropping ? Accent : White(255)), alpha));
        using var pen = new Pen(Fade(hot ? Ink : White(100), alpha), S(1.2f)) { DashStyle = DashStyle.Dash };
        g.FillPath(fill, shape);
        g.DrawPath(pen, shape);
    }
    void Progress(Graphics g, float x, float y, float width, double part, float alpha)
    {
        using Brush track = new SolidBrush(Fade(White(40), alpha)), bar = new SolidBrush(Fade(Accent, alpha));
        var line = new RectangleF(x, y, width, S(5));
        using (var p = Rounded(line, S(3))) g.FillPath(track, p);
        line.Width *= (float)Math.Clamp(part, .06, 1);
        using (var p = Rounded(line, S(3))) g.FillPath(bar, p);
    }

    // ---- QR Transfer alanı ----
    const float QrSide = 148;
    /// <summary>stacked: dar pencerede yazılar kodun altına iner.</summary>
    protected float SendHeight(bool stacked) => _send?.On != true ? ConvertHeight : stacked ? QrSide + 92 : QrSide + 8;

    protected void DrawSend(Graphics g, RectangleF r, Font f, Font small, float alpha, bool stacked)
    {
        if (_send is not { } send) return;
        _sendArea = r;
        void Center(string text, Font font, Color c, float y) => Write(g, text, font, Fade(c, alpha), Math.Max(r.X + S(8), r.X + (r.Width - Measure(g, text, font)) / 2), y, r.Width - S(16));
        if (_drop == "send") { Dashed(g, r, true, true, alpha); Center(L.T("Bırak, telefona gönderelim"), f, Ink, r.Y + (r.Height - f.Height) / 2); return; }
        if (!send.On)
        {
            Dashed(g, r, false, false, alpha);
            if (send.Waiting) { Center(L.T("Yönetici izni bekleniyor…"), f, Ink, r.Y + (r.Height - f.Height) / 2); return; }
            Center(send.Notice ?? L.T("Telefonunla dosya alıp gönder"), send.Notice is null ? f : small, Ink, r.Y + S(18));
            string show = L.T("QR göster"), pick = L.T("Dosya seç");
            var at = r.X + (r.Width - PillWidth(g, f, show) - PillWidth(g, f, pick) - S(6)) / 2;
            at = Pill(g, f, "send-on", show, at, r.Y + S(50), alpha, () => _ = send.Start(), true);
            Pill(g, f, "send-pick", pick, at, r.Y + S(50), alpha, () => _pickSend?.Invoke());
            return;
        }
        if (send.Asking && send.Phones is { Count: > 0 } phones)
        {
            // Birden fazla telefon bağlı: dosyanın kime gideceği burada seçilir.
            Center(send.Pending.Count == 1 ? L.T("Bu dosya kime gitsin?") : L.F($"{send.Pending.Count} dosya kime gitsin?"), f, Ink, r.Y + S(12));
            Center(string.Join(", ", send.Pending.Select(Path.GetFileName)), small, Soft, r.Y + S(34));
            float px = r.X, py = r.Y + S(62);
            foreach (var p in phones)
            {
                if (px > r.X && px + PillWidth(g, f, p.Name) > r.Right) (px, py) = (r.X, py + S(33));
                if (py + S(60) > r.Bottom) break; // sığmayanlar ana penceredeki sayfadan seçilir
                px = Pill(g, f, "send-to:" + p.Id, p.Name, px, py, alpha, () => send.Choose(p.Id), true);
            }
            Pill(g, f, "send-cancel", L.T("Vazgeç"), r.X, r.Bottom - S(30), alpha, send.Cancel);
            return;
        }
        var side = S(QrSide);
        var plate = new RectangleF(stacked ? r.X + (r.Width - side) / 2 : r.X, r.Y, side, side);
        using (var shape = Rounded(plate, S(14))) using (var white = new SolidBrush(Fade(Hover == "send-new" ? White(235) : White(255), alpha))) g.FillPath(white, shape);
        if (send.Matrix is { Length: > 0 } m)
        {
            // Kareler tam piksele otursun ki kamera kolay okusun.
            var cell = Math.Max(1, (int)(side / m.Length));
            float left = MathF.Round(plate.X + (side - cell * m.Length) / 2), top = MathF.Round(plate.Y + (side - cell * m.Length) / 2);
            using var dark = new SolidBrush(Fade(Color.FromArgb(18, 24, 48), alpha));
            var before = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            for (var y = 0; y < m.Length; y++) for (var x = 0; x < m[y].Length; x++) if (m[y][x]) g.FillRectangle(dark, left + x * cell, top + y * cell, cell, cell);
            g.SmoothingMode = before;
        }
        Hits.Add((plate, "send-new", send.Renew));
        Progress(g, plate.X + S(10), plate.Bottom + S(4), side - S(20), send.Left, alpha * .8f);

        float tx = stacked ? r.X : plate.Right + S(16), ty = stacked ? plate.Bottom + S(16) : r.Y + S(6), tw = r.Right - tx, by = r.Bottom - S(stacked ? 27 : 35);
        var job = send.Jobs.FirstOrDefault();
        var last = send.Results.FirstOrDefault();
        Write(g, job is not null ? job.Incoming ? L.T("Telefondan geliyor") : L.T("Telefona gidiyor") : L.T("Telefonun kamerasıyla okut"), f, Fade(Ink, alpha), tx, ty, tw);
        ty += S(22);
        if (job is not null)
        {
            var part = job.Done / (double)Math.Max(1, job.Size);
            Write(g, L.F($"%{Math.Min(100, part * 100):0} {job.Name}"), small, Fade(Soft, alpha), tx, ty, tw);
            if (!stacked) Progress(g, tx, ty + S(24), tw, part, alpha);
        }
        else Write(g, send.Notice ?? (last is not null ? L.F($"Geldi: {Path.GetFileName(last.Path)}") : send.Phones is { Count: > 0 } on ? on.Count == 1 ? L.F($"{on[0].Name} bağlı") : L.F($"{on.Count} telefon bağlı") : send.Pending.Count > 0 ? L.F($"{send.Pending.Count} dosya telefona hazır") : L.T("Telefon aynı ağda olmalı")), small, Fade(last is not null && send.Notice is null ? Accent : Soft, alpha), tx, ty, tw);
        var next = Pill(g, f, "send-pick", L.T("Dosya ekle"), tx, by, alpha, () => _pickSend?.Invoke());
        if (last is not null) next = Pill(g, f, "send-open", L.T("Aç"), next, by, alpha, () => send.Open(last.Id));
        Pill(g, f, "send-off", L.T("Bitir"), next, by, alpha, send.Stop);
    }

    // ---- Dosya dönüştürme alanı ----
    /// <summary>Boşken bırakma alanı, dosya varken tür düğmeleri, bitince sonuç.</summary>
    protected void DrawConvert(Graphics g, RectangleF r, Font f, Font small, float alpha)
    {
        if (_desk is not { } desk) return;
        _convertArea = r;
        Color C(Color c) => Fade(c, alpha);
        float Button(string id, string label, float x, float y, Action act, bool main = false) => Pill(g, f, id, label, x, y, alpha, act, main);
        void Close(string id, Action act)
        {
            var b = new RectangleF(r.Right - S(24), r.Y, S(24), S(22));
            using (var pen = new Pen(C(Hover == id ? Ink : Soft), S(1.4f)))
            {
                float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2, d = S(4.5f);
                g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
                g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d);
            }
            Hits.Add((b, id, act));
        }
        if (desk.Files.Count == 0 || desk.Tools is null) _tools = false;
        if (desk.Busy)
        {
            Write(g, desk.Total > 1 ? L.F($"Dönüştürülüyor, {Math.Min(desk.Done + 1, desk.Total)} / {desk.Total}") : L.T("Dönüştürülüyor…"), f, C(Ink), r.X, r.Y + S(24), r.Width);
            Progress(g, r.X, r.Y + S(52), r.Width, desk.Done / (double)Math.Max(1, desk.Total), alpha);
            return;
        }
        var dropping = _drop == "convert";
        if (dropping || desk.Files.Count == 0 && desk.Last is null)
        {
            Dashed(g, r, dropping || Hover == "conv-pick", dropping, alpha);
            void Center(string text, Font font, Color c, float y) => Write(g, text, font, C(c), Math.Max(r.X + S(8), r.X + (r.Width - Measure(g, text, font)) / 2), y, r.Width - S(16));
            Center(dropping ? L.T("Bırak, dönüştürelim") : L.T("Dosyayı buraya bırak ya da tıkla"), f, Ink, r.Y + S(26));
            Center(desk.Notice ?? L.T("PDF, Word, UDF, resim, metin"), small, Soft, r.Y + S(50));
            if (!dropping) Hits.Add((r, "conv-pick", () => _pickConvert?.Invoke()));
            return;
        }
        if (desk.Last is { } last && desk.Results.Count > 0)
        {
            var (id, result) = desk.Results[0];
            var many = last.Ok + last.Failed > 1;
            var bad = desk.Results.Take(last.Ok + last.Failed).FirstOrDefault(x => x.Result.Error is not null).Result;
            var text = !many ? result.Error ?? Path.GetFileName(result.Output)! : last.Failed == 0 ? L.F($"{last.Ok} dosya hazır") : L.F($"{last.Ok} dosya hazır, {last.Failed} dosya olmadı");
            Write(g, text, f, C(last.Failed > 0 ? Warm : Accent), r.X, r.Y + S(3), r.Width - S(28));
            Write(g, desk.Notice ?? (many ? bad is null ? null : $"{Path.GetFileName(bad.Source)}: {bad.Error}" : result.Note) ?? (last.Ok > 0 ? L.T("Dönüştürülenler klasörüne kaydedildi.") : ""), small, C(Soft), r.X, r.Y + S(27), r.Width);
            Close("conv-clear", desk.Clear);
            var x = r.X;
            if (last.Ok == 1 && !many) x = Button("conv-open", L.T("Aç"), x, r.Y + S(60), () => desk.Open(id), true);
            if (last.Ok > 0) x = Button("conv-folder", many ? L.T("Klasörü aç") : L.T("Klasörde göster"), x, r.Y + S(60), () => { if (many) desk.OpenFolder(); else desk.Show(id); }, many);
            Button("conv-new", L.T("Yeni dosya"), x, r.Y + S(60), () => { desk.Clear(); _pickConvert?.Invoke(); });
            return;
        }
        Write(g, desk.Files.Count == 1 ? Path.GetFileName(desk.Files[0]) : L.F($"{desk.Files.Count} dosya"), f, C(Ink), r.X, r.Y + S(3), r.Width - S(28));
        Close("conv-clear", desk.Clear);
        float at = r.X, top = r.Y + S(33);
        void Choice(string id, string label, Action act)
        {
            if (at > r.X && at + Measure(g, label, f) + S(22) > r.Right) { at = r.X; top += S(32); }
            at = Button(id, label, at, top, act);
        }
        if (_tools)
        {
            Choice("conv-back", L.T("‹ Geri"), () => { _tools = false; Redraw(); });
            foreach (var t in desk.Tools!.Quick) Choice("conv:" + t.Id, t.Id == "shrink" ? L.F($"{Converter.Limit(desk.Megabytes)} altına küçült") : t.Name, () => { _tools = false; _ = desk.Run(t.Id); });
            if (desk.Tools.Kind != "mixed") Choice("conv-more", desk.Tools.Kind == "doc" ? L.T("Hepsi") : L.T("Sayfaları düzenle"), () => { _tools = false; Redraw(); OpenTools?.Invoke(); });
            return;
        }
        foreach (var t in desk.Targets) Choice("conv:" + t.Id, t.Name, () => _ = desk.Run(t.Id));
        if (desk.Tools is { } own) Choice("conv-tools", own.Name, () => { _tools = true; Redraw(); });
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        // katmanlı, etkinleşmez, Alt+Tab'da görünmez, üstte
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x08000000 | 0x80 | 0x8; return p; }
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { e.Cancel = true; base.OnDpiChanged(e); Redraw(); }

    protected float Scale96 => DeviceDpi / 96f;
    /// <summary>Kullanıcının seçtiği boyut, yüzde.</summary>
    protected abstract int Zoom { get; }
    protected float S(float v) => v * Scale96 * Math.Clamp(Zoom, Settings.SmallestSize, Settings.LargestSize) / 100f;
    protected static Color LevelColor(int level) => level switch { 2 => Hot, 1 => Warm, _ => Ink };
    // Uygulamanın yazı tipi; yüklenemezse Windows'unki.
    static readonly System.Drawing.Text.PrivateFontCollection Fonts = new();
    static readonly FontFamily BoldFamily = LoadFont("Outfit-Medium.ttf", "Segoe UI Semibold"), PlainFamily = LoadFont("Outfit-Regular.ttf", "Segoe UI");
    static FontFamily LoadFont(string file, string fallback) => Log.Try("Yazı tipi", new FontFamily(fallback), () =>
    {
        var before = Fonts.Families.Select(f => f.Name).ToHashSet();
        Fonts.AddFontFile(Path.Combine(AppContext.BaseDirectory, "wwwroot", "fonts", file));
        return Fonts.Families.First(f => !before.Contains(f.Name));
    });
    protected Font Bold(float px) => new(BoldFamily, S(px), GraphicsUnit.Pixel);
    protected Font Plain(float px) => new(PlainFamily, S(px), GraphicsUnit.Pixel);
    /// <summary>Kopyalanan yazıda ve dosya adında her harf olabilir; yazı tipinde olmayanlar Windows'unkiyle çizilir.</summary>
    static bool Covered(string text) => text.All(c => c is < '\u0250' or >= '\u2010' and < '\u2040' or '€' or '↑' or '↓' or '−');

    public abstract void Redraw();

    /// <summary>Oyunlar kendini üste aldığında pencere altta kalmasın.</summary>
    public void KeepOnTop() { if (Visible) { SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); Redraw(); } } // yeniden çizmek camı da hemen altına alır

    protected bool ClickThrough
    {
        set
        {
            var style = GetWindowLongPtrW(Handle, -20);
            var next = value ? style | 0x20 : style & ~0x20;
            if (next != style) SetWindowLongPtrW(Handle, -20, next);
        }
    }

    protected static readonly StringFormat Format = new(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, Trimming = StringTrimming.EllipsisCharacter };
    protected static float Measure(Graphics g, string text, Font f) => g.MeasureString(text, f, int.MaxValue, Format).Width;
    protected static void Write(Graphics g, string text, Font f, Color c, float x, float y, float width = 10000)
    {
        using var b = new SolidBrush(c);
        using var other = Covered(text) ? null : new Font("Segoe UI", f.Size, f.Unit);
        if (Shade > 0 && c.GetBrightness() > .5f)
        {
            using var dark = new SolidBrush(Color.FromArgb((int)(c.A * Shade * .75f), 6, 12, 32));
            foreach (var (dx, dy) in new[] { (0f, 1f), (1f, 0f), (-1f, 0f), (0f, -1f) }) g.DrawString(text, other ?? f, dark, new RectangleF(x + dx, y + dy, width, f.Height * 1.4f), Format);
        }
        g.DrawString(text, other ?? f, b, new RectangleF(x, y, width, f.Height * 1.4f), Format);
    }

    protected static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // ---- Buzlu cam ----
    /// <summary>Arkadaki görüntüyü Windows'un kendisi bulanıklaştırır, uygulama ekranı hiç okumaz. Oyun açıkken kapatılır, cam aynı renkte ama daha dolgun olur.</summary>
    public bool Glass = true;
    /// <summary>Windows ayarlarında "Saydamlık efektleri" kapalıysa cam da kapanır.</summary>
    static bool Transparency => Log.Try("Saydamlık ayarı", true, () => Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) is not 0);
    /// <summary>Pil tasarrufunda ya da güçsüz ekran kartında Windows bulanıklık yerine siyah verir; o zaman cam hiç kullanılmaz.</summary>
    public static bool Effects => Log.Try("Saydamlık desteği", true, () => (_ui ??= new()).AdvancedEffectsEnabled);
    static Windows.UI.ViewManagement.UISettings? _ui;
    bool _blurred;
    readonly bool _transparency = Transparency;

    /// <summary>Kullanıcının seçtiği saydamlık, yüzde.</summary>
    protected abstract int Clear { get; }
    /// <summary>Cam saydamlaştıkça açık renkli yazının arkasına düşen gölge; beyaz bir pencerenin üstünde de okunsun. Pencereler aynı iş parçacığında sırayla çizilir.</summary>
    internal static float Shade { get; private set; }

    /// <summary>Kutunun camını, ışık alan üst kenarını ve ince çerçevesini çizer.</summary>
    protected void DrawGlass(Graphics g, Size size, float radius)
    {
        var (_, horizon, glass) = Sky.Now();
        var box = new RectangleF(.5f, .5f, size.Width - 1, size.Height - 1);
        using var shape = Rounded(box, radius);
        double usual = _blurred ? Sky.Dark ? 206 : 176 : 238, clear = Math.Clamp(Clear, 0, 100);
        // Cam katmanı da aynı oranda incelir (Backdrop), böylece bulanıklık veremeyen bilgisayarda da saydamlaşır, siyaha dönmez.
        var alpha = (int)Math.Round(clear <= 30 ? 255 + (usual - 255) * clear / 30 : usual + (26 - usual) * (clear - 30) / 70);
        Shade = (float)Math.Clamp((usual - alpha) / (usual - 26), 0, 1);
        using var fill = new LinearGradientBrush(new RectangleF(0, -1, size.Width, size.Height + 2), Color.FromArgb(alpha, glass), Color.FromArgb(alpha, Sky.Mix(glass, horizon, Sky.Dark ? .1 : .2)), 90f);
        g.FillPath(fill, shape);
        using var edge = new LinearGradientBrush(new RectangleF(0, -1, size.Width, size.Height + 2), White(Sky.Dark ? 58 : 120), White(Sky.Dark ? 26 : 46), 90f);
        using var pen = new Pen(edge);
        g.DrawPath(pen, shape);
    }

    GlassPane? _pane;
    /// <summary>Otomatik test için: cam kurulabildi mi?</summary>
    public bool HasPane => _pane is not null;
    void Backdrop(Point at, Size size, float radius, bool visible)
    {
        _blurred = visible && Glass && _transparency && Effects && (_pane ??= GlassPane.Create()) is not null;
        if (_blurred) _pane!.Place(Handle, at, size, radius, Math.Clamp((100 - Clear) / 70f, 0, 1)); else _pane?.Hide();
    }

    /// <summary>Öndeki pencere bir ekranı tümüyle kaplıyor mu? screen boşsa bütün ekranlara bakılır.</summary>
    public static bool Fullscreen(Screen? screen = null)
    {
        var w = GetForegroundWindow();
        if (w == 0 || !GetWindowRect(w, out var r)) return false;
        // Kanko'nun kendisi ve başlık çubuğu olan büyütülmüş pencereler (görev çubuğu gizliyken ekranı kaplarlar) oyun ya da video sayılmaz.
        GetWindowThreadProcessId(w, out var process);
        const long maximized = 0x01000000 | 0x00C00000;
        if (process == Environment.ProcessId || (GetWindowLongPtrW(w, -16) & maximized) == maximized) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassNameW(w, name, 64);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false; // masaüstü
        return (screen is null ? Screen.AllScreens : [screen]).Any(s => r.Left <= s.Bounds.Left && r.Top <= s.Bounds.Top && r.Right >= s.Bounds.Right && r.Bottom >= s.Bounds.Bottom);
    }

    /// <summary>radius: kutunun köşesi. visible: false ise pencere tamamen saydamdır, bulanıklık da kapanır.</summary>
    protected unsafe void Render(Point at, Size size, float radius, bool visible, Action<Graphics> draw)
    {
        if (!IsHandleCreated || size.Width <= 0 || size.Height <= 0) return;
        Drawn = new(at, size);
        Backdrop(at, size, radius, visible);
        _convertArea = _sendArea = RectangleF.Empty;
        _sliders.Clear();
        nint screen = GetDC(0), dc = CreateCompatibleDC(screen);
        var info = new BitmapInfo { Size = 40, Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
        var dib = CreateDIBSection(screen, ref info, 0, out var bits, 0, 0);
        try
        {
            if (dib == 0) return;
            using var bmp = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                draw(g);
            }
            if (KeepFrames) { LastFrame?.Dispose(); LastFrame = bmp.Clone(new Rectangle(Point.Empty, size), PixelFormat.Format32bppArgb); }
            var old = SelectObject(dc, dib);
            var src = Point.Empty;
            var blend = new Blend { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(Handle, screen, ref at, ref size, dc, ref src, 0, ref blend, 2);
            SelectObject(dc, old);
        }
        finally
        {
            if (dib != 0) DeleteObject(dib);
            DeleteDC(dc);
            ReleaseDC(0, screen);
        }
    }

    protected override void Dispose(bool disposing) { if (disposing) { LastFrame?.Dispose(); _pane?.Dispose(); } base.Dispose(disposing); }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint w, out int process);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint w, out Rect r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint w, System.Text.StringBuilder name, int size);
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfo { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Color; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern nint GetDC(nint w);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint w, nint dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(nint w, nint screen, ref Point at, ref Size size, nint dc, ref Point src, int key, ref Blend blend, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint w, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern nint GetWindowLongPtrW(nint w, int index);
    [DllImport("user32.dll")] static extern nint SetWindowLongPtrW(nint w, int index, nint value);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint bits, nint section, uint offset);
}
