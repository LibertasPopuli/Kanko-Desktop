using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Kanko.Clip;
using Kanko.Documents;

namespace Kanko.Widgets;

/// <summary>Kenarları yumuşak, saydam, hep üstte duran ve odağı hiç almayan pencere.</summary>
abstract class Overlay : Form
{
    protected static readonly Color Ink = Color.White, Soft = Color.FromArgb(208, 255, 255, 255), Accent = Color.FromArgb(255, 196, 138);
    static readonly Color Warm = Color.FromArgb(255, 178, 122), Hot = Color.FromArgb(255, 157, 143);
    /// <summary>Beyaz düğmenin üstündeki yazı.</summary>
    protected static readonly Color OnWhite = Color.FromArgb(30, 42, 80);
    /// <summary>Son çizilen görüntü; otomatik testte kaydedilir.</summary>
    public Bitmap? LastFrame { get; private set; }
    public bool KeepFrames;

    protected Overlay(Action openMain, Action close, string name)
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Kanko " + name;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Ana pencereyi aç", null, (_, _) => openMain());
        menu.Items.Add(name + " kapat", null, (_, _) => close());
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
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Track(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Hover is not null) { Hover = null; Redraw(); } }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = e.Button == MouseButtons.Left ? HitAt() : null; }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var id = _down;
        _down = null;
        if (e.Button != MouseButtons.Left || id is null || id != HitAt()) return;
        Hits.FindLast(h => h.Id == id).Act();
        if (!IsDisposed) Redraw();
    }
    /// <summary>Sürükleme başladı, bırakınca tıklama sayılmasın.</summary>
    protected void CancelClick() => _down = null;

    /// <summary>Tek satırlık pano kaydı. Tıklanınca panoya kopyalar.</summary>
    protected void DrawClip(Graphics g, ClipStore clips, ClipItem c, RectangleF r, Font f, float alpha)
    {
        var id = "clip:" + c.Id;
        Hits.Add((r, id, () => clips.Copy(c.Id)));
        int A(int a) => (int)(a * Math.Clamp(alpha, 0, 1));
        if (Hover == id)
        {
            using var shape = Rounded(r, S(7));
            using var fill = new SolidBrush(Color.FromArgb(A(28), 255, 255, 255));
            g.FillPath(fill, shape);
        }
        float x = r.X + S(8), end = r.Right - S(8);
        if (clips.JustCopied(c.Id)) { Write(g, "Kopyalandı, yapıştırabilirsin", f, Color.FromArgb(A(255), Accent), x, r.Y + (r.Height - f.Height) / 2, end - x); return; }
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

    // ---- Dosya dönüştürme alanı ----
    protected const float ConvertHeight = 96;
    /// <summary>Dosya seçme penceresini açar.</summary>
    protected Action? PickFiles;
    ConvertDesk? _desk;
    bool _dropping;

    protected void AcceptFiles(ConvertDesk desk, Action pick) { _desk = desk; PickFiles = pick; AllowDrop = true; }
    /// <summary>Üzerine dosya getirildi. Dönüştürme alanı yoksa false döner.</summary>
    protected virtual bool FilesOver() => false;
    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        _dropping = _desk is not null && e.Data?.GetDataPresent(DataFormats.FileDrop) == true && FilesOver();
        e.Effect = _dropping ? DragDropEffects.Copy : DragDropEffects.None;
        Redraw();
    }
    protected override void OnDragOver(DragEventArgs e) { base.OnDragOver(e); e.Effect = _dropping ? DragDropEffects.Copy : DragDropEffects.None; }
    protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); _dropping = false; Redraw(); }
    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (_dropping && e.Data?.GetData(DataFormats.FileDrop) is string[] files) _desk!.Add(files);
        _dropping = false;
        Redraw();
    }

    /// <summary>Boşken bırakma alanı, dosya varken tür düğmeleri, bitince sonuç.</summary>
    protected void DrawConvert(Graphics g, RectangleF r, Font f, Font small, float alpha)
    {
        if (_desk is not { } desk) return;
        Color C(Color c) => Color.FromArgb((int)(c.A * Math.Clamp(alpha, 0, 1)), c);
        float Button(string id, string label, float x, float y, Action act, bool main = false)
        {
            var b = new RectangleF(x, y, Measure(g, label, f) + S(22), S(27));
            using var shape = Rounded(b, S(13.5f));
            using var fill = new SolidBrush(C(Color.FromArgb(main ? Hover == id ? 225 : 255 : Hover == id ? 72 : 42, 255, 255, 255)));
            g.FillPath(fill, shape);
            Write(g, label, f, C(main ? OnWhite : Ink), x + S(11), y + (b.Height - f.Height) / 2);
            Hits.Add((b, id, act));
            return b.Right + S(6);
        }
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
        if (desk.Busy)
        {
            Write(g, desk.Total > 1 ? $"Dönüştürülüyor, {Math.Min(desk.Done + 1, desk.Total)} / {desk.Total}" : "Dönüştürülüyor…", f, C(Ink), r.X, r.Y + S(24), r.Width);
            using Brush track = new SolidBrush(C(Color.FromArgb(40, 255, 255, 255))), bar = new SolidBrush(C(Accent));
            var line = new RectangleF(r.X, r.Y + S(52), r.Width, S(5));
            using (var p = Rounded(line, S(3))) g.FillPath(track, p);
            line.Width *= Math.Max(.06f, desk.Done / (float)Math.Max(1, desk.Total));
            using (var p = Rounded(line, S(3))) g.FillPath(bar, p);
            return;
        }
        if (_dropping || desk.Files.Count == 0 && desk.Last is null)
        {
            var box = new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1);
            using var shape = Rounded(box, S(16));
            var hot = _dropping || Hover == "conv-pick";
            using var fill = new SolidBrush(C(Color.FromArgb(hot ? 34 : 12, _dropping ? Accent : Color.White)));
            using var pen = new Pen(C(hot ? Ink : Color.FromArgb(100, 255, 255, 255)), S(1.2f)) { DashStyle = DashStyle.Dash };
            g.FillPath(fill, shape);
            g.DrawPath(pen, shape);
            void Center(string text, Font font, Color c, float y) => Write(g, text, font, C(c), Math.Max(r.X + S(8), r.X + (r.Width - Measure(g, text, font)) / 2), y, r.Width - S(16));
            Center(_dropping ? "Bırak, dönüştürelim" : "Dosyayı buraya bırak ya da tıkla", f, Ink, r.Y + S(26));
            Center(desk.Notice ?? "PDF, Word, UDF, resim, metin", small, Soft, r.Y + S(50));
            if (!_dropping) Hits.Add((r, "conv-pick", () => PickFiles?.Invoke()));
            return;
        }
        if (desk.Last is { } last && desk.Results.Count > 0)
        {
            var (id, result) = desk.Results[0];
            var many = last.Ok + last.Failed > 1;
            var bad = desk.Results.Take(last.Ok + last.Failed).FirstOrDefault(x => x.Result.Error is not null).Result;
            var text = !many ? result.Error ?? Path.GetFileName(result.Output)! : last.Failed == 0 ? $"{last.Ok} dosya hazır" : $"{last.Ok} dosya hazır, {last.Failed} dosya olmadı";
            Write(g, text, f, C(last.Failed > 0 ? Warm : Accent), r.X, r.Y + S(3), r.Width - S(28));
            Write(g, desk.Notice ?? (many ? bad is null ? null : $"{Path.GetFileName(bad.Source)}: {bad.Error}" : result.Note) ?? (last.Ok > 0 ? "Dönüştürülenler klasörüne kaydedildi." : ""), small, C(Soft), r.X, r.Y + S(27), r.Width);
            Close("conv-clear", desk.Clear);
            var x = r.X;
            if (last.Ok == 1 && !many) x = Button("conv-open", "Aç", x, r.Y + S(60), () => desk.Open(id), true);
            if (last.Ok > 0) x = Button("conv-folder", many ? "Klasörü aç" : "Klasörde göster", x, r.Y + S(60), () => { if (many) desk.OpenFolder(); else desk.Show(id); }, many);
            Button("conv-new", "Yeni dosya", x, r.Y + S(60), () => { desk.Clear(); PickFiles?.Invoke(); });
            return;
        }
        Write(g, desk.Files.Count == 1 ? Path.GetFileName(desk.Files[0]) : $"{desk.Files.Count} dosya", f, C(Ink), r.X, r.Y + S(3), r.Width - S(28));
        Close("conv-clear", desk.Clear);
        float at = r.X, top = r.Y + S(33);
        foreach (var t in desk.Targets)
        {
            var label = t.Id == "shrink" ? $"{Converter.Limit(desk.Megabytes)} altına küçült" : t.Name;
            if (at > r.X && at + Measure(g, label, f) + S(22) > r.Right) { at = r.X; top += S(32); }
            at = Button("conv:" + t.Id, label, at, top, () => _ = desk.Run(t.Id));
        }
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        // katmanlı, etkinleşmez, Alt+Tab'da görünmez, üstte
        get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x08000000 | 0x80 | 0x8; return p; }
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { e.Cancel = true; base.OnDpiChanged(e); Redraw(); }

    protected float Scale96 => DeviceDpi / 96f;
    protected float S(float v) => v * Scale96;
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
    public void KeepOnTop() { if (Visible) SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }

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
    bool _blurred, _transparency = Transparency;
    (Size Size, int Radius) _region;

    /// <summary>Kutunun camını, ışık alan üst kenarını ve ince çerçevesini çizer.</summary>
    protected void DrawGlass(Graphics g, Size size, float radius)
    {
        var (_, horizon, glass) = Sky.Now();
        var box = new RectangleF(.5f, .5f, size.Width - 1, size.Height - 1);
        using var shape = Rounded(box, radius);
        var alpha = _blurred ? 176 : 238;
        using var fill = new LinearGradientBrush(new RectangleF(0, -1, size.Width, size.Height + 2), Color.FromArgb(alpha, glass), Color.FromArgb(alpha, Sky.Mix(glass, horizon, .2)), 90f);
        g.FillPath(fill, shape);
        using var edge = new LinearGradientBrush(new RectangleF(0, -1, size.Width, size.Height + 2), Color.FromArgb(120, 255, 255, 255), Color.FromArgb(46, 255, 255, 255), 90f);
        using var pen = new Pen(edge);
        g.DrawPath(pen, shape);
    }

    /// <summary>Bulanıklığı açar ya da kapatır ve kutunun yuvarlak biçimine kırpar.</summary>
    void Backdrop(Size size, float radius, bool visible)
    {
        var on = visible && Glass && _transparency;
        var region = on ? (size, (int)(radius * 2)) : default;
        if (region != _region)
        {
            _region = region;
            SetWindowRgn(Handle, on ? CreateRoundRectRgn(0, 0, size.Width + 1, size.Height + 1, region.Item2, region.Item2) : 0, false); // bölgenin sahibi artık Windows
        }
        if (on == _blurred) return;
        _blurred = on;
        SetBlur(on ? BlurState : 0);
    }

    /// <summary>3: bulanık, 4: Windows 11'in buzlu camı.</summary>
    public static int BlurState = 4;
    unsafe void SetBlur(int state)
    {
        var accent = new AccentPolicy { State = state, Color = 0x01000000 };
        var data = new Composition { Attribute = 19, Data = (nint)(&accent), Size = sizeof(AccentPolicy) };
        SetWindowCompositionAttribute(Handle, ref data);
    }

    /// <summary>Öndeki pencere bir ekranı tümüyle kaplıyor mu? screen boşsa bütün ekranlara bakılır.</summary>
    public static bool Fullscreen(Screen? screen = null)
    {
        var w = GetForegroundWindow();
        if (w == 0 || !GetWindowRect(w, out var r)) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassNameW(w, name, 64);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false; // masaüstü
        return (screen is null ? Screen.AllScreens : [screen]).Any(s => r.Left <= s.Bounds.Left && r.Top <= s.Bounds.Top && r.Right >= s.Bounds.Right && r.Bottom >= s.Bounds.Bottom);
    }

    /// <summary>radius: kutunun köşesi. visible: false ise pencere tamamen saydamdır, bulanıklık da kapanır.</summary>
    protected unsafe void Render(Point at, Size size, float radius, bool visible, Action<Graphics> draw)
    {
        if (!IsHandleCreated || size.Width <= 0 || size.Height <= 0) return;
        Backdrop(size, radius, visible);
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

    protected override void Dispose(bool disposing) { if (disposing) LastFrame?.Dispose(); base.Dispose(disposing); }

    [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int State, Flags; public uint Color; public int Animation; }
    [StructLayout(LayoutKind.Sequential)] struct Composition { public int Attribute; public nint Data; public int Size; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(nint w, ref Composition data);
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint w, nint region, bool redraw);
    [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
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
