using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Kanko.Documents;

/// <summary>Yeni belgedeki bir sayfa: kaçıncı dosyanın kaçıncı sayfası ve kaç derece döneceği.</summary>
record PageRef(int File, int Page, int Turn);

/// <summary>PDF'in sayfalarını düzenleme, damga, sayfa numarası ve şifre.</summary>
static partial class PdfTools
{
    static PdfTools() => GlobalFontSettings.FontResolver ??= new Fonts();

    /// <summary>Uygulamanın kendi yazı tipi; Türkçe harfler her bilgisayarda aynı çıkar.</summary>
    sealed class Fonts : IFontResolver
    {
        public byte[]? GetFont(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "wwwroot", "fonts", "Outfit-Medium.ttf"));
        public FontResolverInfo? ResolveTypeface(string family, bool bold, bool italic) => new("Outfit");
    }

    static int Turn(int degrees) => ((degrees / 90 * 90) % 360 + 360) % 360;

    /// <summary>Seçilen sayfaları verilen sırayla yeni belgeye koyar. Sayfa çıkarılmadıysa belge olduğu gibi korunur (yer imleri, form alanları).</summary>
    public static byte[] Arrange(IReadOnlyList<byte[]> files, IReadOnlyList<PageRef> pages, HashSet<string> notes)
    {
        if (pages.Count == 0) throw new ConvertException(L.T("Kaydedilecek sayfa kalmadı."));
        if (pages.All(p => p.File == pages[0].File) && !Pdf.Signed(files[pages[0].File]) && Whole(files[pages[0].File], pages) is { } same) return same;
        var sources = new Dictionary<int, PdfDocument>();
        try
        {
            using var to = new PdfDocument();
            foreach (var p in pages)
            {
                if (!sources.TryGetValue(p.File, out var from))
                {
                    sources[p.File] = from = Pdf.Open(files[p.File], PdfDocumentOpenMode.Import);
                    var root = from.Internals.Catalog.Elements;
                    if (root.ContainsKey("/Outlines") || root.ContainsKey("/AcroForm")) notes.Add(L.T("Yer imleri ve doldurulabilir alanlar yeni dosyaya geçmez."));
                    // Çıkarılan sayfanın içeriği, kalan sayfaların bağlantıları üzerinden yeni dosyaya sızmasın.
                    foreach (var page in from.Pages) Detach(page);
                }
                if (p.Page < 0 || p.Page >= from.PageCount) throw new ConvertException(L.T("Dosya bu arada değişmiş, yeniden ekle."));
                var added = to.AddPage(from.Pages[p.Page]);
                added.Rotate = Turn(added.Rotate + p.Turn);
            }
            return Pdf.Save(to);
        }
        finally { foreach (var d in sources.Values) d.Dispose(); }
    }

    static byte[]? Whole(byte[] file, IReadOnlyList<PageRef> pages)
    {
        PdfDocument d;
        try { d = Pdf.Open(file, PdfDocumentOpenMode.Modify); }
        catch (ConvertException) { return null; } // değiştirmeye kapalı belge kopyalanarak düzenlenir
        using (d)
        {
            if (d.PageCount != pages.Count || pages.Where((p, i) => p.Page != i).Any()) return null;
            if (pages.All(p => Turn(p.Turn) == 0)) return file;
            for (var i = 0; i < pages.Count; i++) if (Turn(pages[i].Turn) != 0) d.Pages[i].Rotate = Turn(d.Pages[i].Rotate + pages[i].Turn);
            return Pdf.Save(d);
        }
    }

    /// <summary>Sayfanın belgenin başka yerlerine giden bütün bağlarını koparır.</summary>
    static void Detach(PdfPage page)
    {
        foreach (var key in (string[])["/B", "/AA", "/StructParents", "/PieceInfo", "/Thumb"]) page.Elements.Remove(key);
        if (page.Elements.GetArray("/Annots") is { } notes)
            for (var i = notes.Elements.Count - 1; i >= 0; i--)
            {
                if (notes.Elements.GetDictionary(i) is not { } a) { notes.Elements.RemoveAt(i); continue; }
                var web = a.Elements.GetDictionary("/A")?.Elements.GetName("/S") == "/URI";
                if (a.Elements.GetName("/Subtype") is "/Popup" || a.Elements.GetName("/Subtype") == "/Link" && !web) { notes.Elements.RemoveAt(i); continue; }
                foreach (var key in (string[])["/P", "/Parent", "/Popup", "/IRT", "/Dest", "/AA", "/StructParent"]) a.Elements.Remove(key);
                if (!web) a.Elements.Remove("/A");
                else a.Elements.GetDictionary("/A")!.Elements.Remove("/Next");
            }
        Log.Try("PDF kaynakları", 0, () => { Prune(page); return 0; });
    }

    /// <summary>Bazı belgelerde bütün sayfalar tek kaynak listesi kullanır; sayfada geçmeyen resimler listeden çıkar.</summary>
    static void Prune(PdfPage page)
    {
        if (page.Elements.GetDictionary("/Resources") is not { } all || all.Elements.GetDictionary("/XObject") is not { } images || images.Elements.Count == 0) return;
        var text = new StringBuilder();
        foreach (var c in page.Contents) text.Append(Encoding.Latin1.GetString(c.Stream.UnfilteredValue)).Append('\n');
        var used = Names().Matches(text.ToString()).Select(m => m.Value).ToHashSet();
        if (images.Elements.Keys.All(used.Contains)) return;
        // Kendi kaynağı olmayan bir parça sayfanınkini kullanıyor olabilir, o zaman dokunma.
        if (images.Elements.Keys.Where(used.Contains).Any(k => images.Elements.GetDictionary(k) is { } x && x.Elements.GetName("/Subtype") == "/Form" && !x.Elements.ContainsKey("/Resources"))) return;
        PdfDictionary own = new(page.Owner), kept = new(page.Owner);
        foreach (var k in all.Elements.Keys) own.Elements[k] = all.Elements[k];
        foreach (var k in images.Elements.Keys.Where(used.Contains)) kept.Elements[k] = images.Elements[k];
        own.Elements["/XObject"] = kept;
        page.Elements["/Resources"] = own;
    }

    [GeneratedRegex(@"/[^\s/\[\]()<>{}%]+")] private static partial Regex Names();

    /// <summary>Her sayfanın sağ üstüne damga, alt ortasına numara. stamp: sayfanın damgası, yoksa null.</summary>
    public static byte[] Mark(byte[] file, Func<int, string?> stamp, bool number)
    {
        using var d = Pdf.Open(file, PdfDocumentOpenMode.Modify);
        for (var i = 0; i < d.PageCount; i++) Mark(d.Pages[i], stamp(i), number ? $"{i + 1} / {d.PageCount}" : null);
        return Pdf.Save(d);
    }

    static void Mark(PdfPage page, string? stamp, string? number)
    {
        if (stamp is null && number is null) return;
        // Çizim, sayfanın ekranda görünen yüzüne göre yapılır: dönüklük ve kırpma hesaba katılır.
        var turn = Turn(page.Rotate);
        PdfRectangle media = page.MediaBox, crop = page.Elements.ContainsKey("/CropBox") ? page.CropBox : media;
        double x1 = Math.Max(media.X1, crop.X1), y1 = Math.Max(media.Y1, crop.Y1), w = Math.Min(media.X2, crop.X2) - x1, h = Math.Min(media.Y2, crop.Y2) - y1;
        var (width, height) = turn % 180 == 0 ? (w, h) : (h, w);
        page.Rotate = 0;
        page.MediaBox = new PdfRectangle(new XPoint(0, 0), new XPoint(w, h));
        using (var g = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append))
        {
            g.TranslateTransform(x1, -y1);
            if (turn == 90) { g.TranslateTransform(0, h); g.RotateTransform(-90); }
            else if (turn == 180) { g.TranslateTransform(w, h); g.RotateTransform(180); }
            else if (turn == 270) { g.TranslateTransform(w, 0); g.RotateTransform(90); }
            if (stamp is not null)
            {
                var font = new XFont("Outfit", 13);
                var size = g.MeasureString(stamp, font);
                var box = new XRect(width - 26 - size.Width - 16, 22, size.Width + 16, 24);
                g.DrawRectangle(new XPen(XColors.Black, 1), XBrushes.White, box);
                g.DrawString(stamp, font, XBrushes.Black, box, XStringFormats.Center);
            }
            if (number is not null)
            {
                var font = new XFont("Outfit", 10);
                var size = g.MeasureString(number, font);
                var box = new XRect((width - size.Width) / 2 - 5, height - 32, size.Width + 10, 16);
                g.DrawRectangle(XBrushes.White, box); // altta yazı varsa üst üste binip okunmaz olmasın
                g.DrawString(number, font, XBrushes.Black, box, XStringFormats.Center);
            }
        }
        page.MediaBox = media;
        page.Rotate = turn;
    }

    public static byte[] Protect(byte[] file, string password)
    {
        using var d = Pdf.Open(file, PdfDocumentOpenMode.Modify);
        d.SecuritySettings.UserPassword = password;
        d.SecurityHandler.SetEncryptionToV5(); // AES 256
        return Pdf.Save(d);
    }

    /// <summary>Şifresi bilinen PDF'in şifresiz hâli. Şifre yanlışsa null.</summary>
    public static byte[]? Unlock(byte[] file, string password)
    {
        try
        {
            using var d = PdfReader.Open(new MemoryStream(file), password, PdfDocumentOpenMode.Import);
            using var to = new PdfDocument();
            for (var i = 0; i < d.PageCount; i++) to.AddPage(d.Pages[i]);
            return Pdf.Save(to);
        }
        catch (PdfReaderException) { return null; }
    }

    /// <summary>"Ek-1", iki dosya sonra "Ek-3" olur. Sonunda sayı yoksa aynı kalır.</summary>
    public static string Next(string stamp, int by) => LastNumber().Replace(stamp, m => (long.Parse(m.Value) + by).ToString(), 1);
    [GeneratedRegex(@"\d{1,9}(?=\D*$)")] private static partial Regex LastNumber();
}
