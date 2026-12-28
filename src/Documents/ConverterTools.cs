using System.IO.Compression;

namespace Kanko.Documents;

/// <summary>Dosya türüne özel işlemler. Kind: arayüzün hangi bölümü açacağı. Quick: adada ve mini pencerede de yapılabilen kısa işler.</summary>
record Tools(string Name, string Kind, List<Target> Quick);

/// <summary>Arayüzden gelen istek. Op: pdf, each, split, tiff, jpg, join, images.</summary>
record ToolJob(string Op, List<PageRef>? Pages = null, bool Number = false, string? Stamp = null, bool StampAll = false, string? Password = null, bool Shrink = false, bool Strip = false, int Every = 1);

sealed partial class Converter
{
    static readonly Target MergeAll = new("merge", "Tek PDF yap"), Smaller = new("shrink", "Küçült");
    readonly Dictionary<string, string> _passwords = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Seçilen dosyalara özgü işlemler; işe yarayacak bir şey yoksa null.</summary>
    public static Tools? ToolsFor(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return null;
        var many = files.Count > 1;
        List<Target> merge = many ? [MergeAll] : [];
        var kinds = files.Select(KindOf).ToHashSet();
        var types = files.Select(f => Path.GetExtension(f).ToLowerInvariant() switch { ".jpg" or ".jpeg" or ".jfif" => "JPG", ".tif" or ".tiff" => "TIFF", ".heic" or ".heif" => "HEIC", ".docx" or ".docm" or ".doc" => "Word", var x => x.TrimStart('.').ToUpperInvariant() }).ToHashSet();
        var type = types.Count == 1 ? types.First() : null;
        if (kinds.SetEquals(["pdf"])) return new(L.T("PDF işlemleri"), "pdf", [.. merge, Smaller]);
        if (kinds.SetEquals(["image"])) return new((type ?? L.T("Resim")) + L.T(" işlemleri"), type == "TIFF" ? "tiff" : "image", type == "TIFF" ? merge : [.. merge, Smaller]);
        if (kinds.IsSubsetOf(["docx", "doc", "udf"])) return new((type ?? L.T("Belge")) + L.T(" işlemleri"), "doc", merge);
        return many ? new(L.T("Dosya işlemleri"), "mixed", merge) : null;
    }

    /// <summary>Şifreli PDF'in şifresini bu oturum için hatırlar; dosya bundan sonra bütün işlemlerde açılabilir.</summary>
    public async Task<bool> Unlock(string file, string password)
    {
        var data = await File.ReadAllBytesAsync(file);
        if (await Task.Run(() => PdfTools.Unlock(data, password)) is null) return false;
        _passwords[file] = password;
        return true;
    }

    /// <summary>Sayfaların küçük resimleri. page: sıra, toplam, JPEG; false dönerse durur.</summary>
    public async Task Thumbs(string file, Func<int, int, byte[], bool> page)
    {
        var data = await ReadFile(file, []);
        await Task.Run(() => { if (KindOf(file) == "pdf") Pdf.Thumbs(data, 240, page); else Images.Thumbs(data, 240, page); });
    }

    public async Task<List<Result>> Tool(IReadOnlyList<string> files, ToolJob job, string folder, double megabytes, Action<int> progress)
    {
        var kind = ToolsFor(files)?.Kind;
        if (kind is null) return [];
        if (kind == "mixed" || kind == "doc" && job.Op == "pdf") return [await Merge(files, folder, progress)];
        var current = files[0];
        try
        {
            if (kind == "doc")
            {
                if (job.Op == "join") return [await Work(folder, NameOf(files[0]) + L.T(" (birleşik)"), files[0], notes => Join(files, notes, f => current = f, progress))];
                List<Result> each = [];
                foreach (var f in files)
                {
                    try { each.Add(await Work(folder, NameOf(f), current = f, notes => DocImages(f, notes), L.T(" (resimler)"))); }
                    catch (Exception e) { each.Add(Failed(f, e)); }
                    progress(each.Count);
                }
                return each;
            }
            var pages = (job.Pages ?? []).Where(p => p.File >= 0 && p.File < files.Count).Distinct().ToList();
            if (pages.Count == 0) throw new ConvertException(L.T("Kaydedilecek sayfa kalmadı."));
            var max = job.Shrink ? (long)(megabytes * 1024 * 1024) : 0;
            var used = pages.Select(p => p.File).Distinct().ToList();
            if (job.Op == "each" && used.Count > 1)
            {
                List<Result> each = [];
                foreach (var f in used)
                {
                    try { each.Add(await Make(files, [.. pages.Where(p => p.File == f)], job, kind, folder, max, each.Count, f => current = f)); }
                    catch (Exception e) { each.Add(Failed(files[f], e)); }
                    progress(each.Count);
                }
                return each;
            }
            return [await Make(files, pages, job, kind, folder, max, 0, f => current = f)];
        }
        catch (Exception e) { return [Failed(current, e)]; }
    }

    static string NameOf(string file) => Path.GetFileNameWithoutExtension(file);

    Task<Result> Make(IReadOnlyList<string> files, List<PageRef> pages, ToolJob job, string kind, string folder, long max, int stampFrom, Action<string> at)
    {
        var used = pages.Select(p => p.File).Distinct().ToList();
        var name = NameOf(files[used[0]]) + (used.Count > 1 ? L.T(" (birleşik)") : L.T(" (düzenlendi)"));
        if (job.Op is "split" or "jpg") name = NameOf(files[used[0]]);
        return Work(folder, name, files[used[0]], async notes =>
        {
            var data = new byte[files.Count][];
            async Task<byte[]> Load(int f) { at(files[f]); return data[f] ??= await ReadFile(files[f], notes); }
            if (kind == "pdf")
            {
                foreach (var f in used) await Load(f);
                return await Task.Run(() =>
                {
                    var parts = job.Op == "split" ? pages.Chunk(Math.Clamp(job.Every, 1, 10_000)).ToList() : [[.. pages]];
                    return parts.Select((part, n) => (parts.Count == 1 ? "" : $" - {(n + 1).ToString(new string('0', Math.Max(2, parts.Count.ToString().Length)))}", ".pdf", Finish(Marked(PdfTools.Arrange(data, part, notes), part), notes))).ToList();
                });
            }
            // Resimler: aynı anda yalnızca bir dosya açık tutulur, yüzlerce fotoğraf belleği doldurmasın.
            using var open = new ImageFrames();
            if (job.Op == "pdf")
            {
                List<(byte[], int, int)> sheets = [];
                foreach (var p in pages) { var d = await Load(p.File); sheets.Add(await Task.Run(() => open.ForPdf(p.File, d, p.Page, p.Turn, job.Strip))); Free(p); }
                return [("", ".pdf", await Task.Run(() => Finish(Pdf.FromImages(sheets), notes)))];
            }
            if (job.Op == "tiff" || job.Op == "each" && Path.GetExtension(files[used[0]]).StartsWith(".tif", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var p in pages) { var d = await Load(p.File); await Task.Run(() => open.Keep(p.File, d, p.Page, p.Turn, job.Strip)); Free(p); }
                return [("", ".tiff", await Task.Run(open.Tiff))];
            }
            List<(string, string, byte[])> made = [];
            foreach (var p in pages)
            {
                var d = await Load(p.File);
                var (ext, bytes) = await Task.Run(() => open.Single(p.File, d, p.Page, p.Turn, job.Strip, job.Op == "jpg"));
                if (max > 0 && bytes.Length > max) (ext, bytes) = (".jpg", await Task.Run(() => Images.Shrink(bytes, max)) ?? throw new ConvertException(L.T("Resim bu boyuta indirilemedi.")));
                made.Add((pages.Count == 1 ? "" : $" - {made.Count + 1:00}", ext, bytes));
                Free(p);
            }
            return made;
            void Free(PageRef p) { if (pages.FindLast(q => q.File == p.File) == p) data[p.File] = null!; }
        }, job.Op == "split" ? L.T(" (parçalar)") : L.T(" (sayfalar)"));

        byte[] Marked(byte[] pdf, IReadOnlyList<PageRef> part)
        {
            var stamp = job.Stamp?.Trim() is { Length: > 0 } s ? s : null;
            if (stamp is null && !job.Number) return pdf;
            return PdfTools.Mark(pdf, i => stamp is null || !job.StampAll && pages.FindIndex(q => q.File == part[i].File) != pages.IndexOf(part[i]) ? null : PdfTools.Next(stamp, stampFrom + used.IndexOf(part[i].File)), job.Number);
        }
        byte[] Finish(byte[] pdf, HashSet<string> notes)
        {
            if (max > 0 && pdf.Length > max)
                try
                {
                    (pdf, var reached) = Pdf.Shrink(pdf, max);
                    if (!reached) notes.Add(L.F($"İstenen boyuta inemedi, en fazla {Size(pdf.Length)} oldu."));
                }
                catch (ConvertException e) { notes.Add(e.Message); }
            return job.Password is { Length: > 0 } password ? PdfTools.Protect(pdf, password) : pdf;
        }
    }

    async Task<List<(string, string, byte[])>> Join(IReadOnlyList<string> files, HashSet<string> notes, Action<string> at, Action<int> progress)
    {
        Doc? all = null;
        var done = 0;
        foreach (var f in files)
        {
            at(f);
            if (KindOf(f) == "doc" && !WordApp.Available) throw new ConvertException(L.T("Bu tür için bilgisayarda Microsoft Word kurulu olmalı."));
            var doc = await ReadDoc(KindOf(f)!, f, notes);
            if (all is null) all = doc;
            else { all.Body.Add(new PageBreak()); all.Body.AddRange(doc.Body); all.Notes.UnionWith(doc.Notes); }
            progress(++done);
        }
        notes.Add(L.T("Üst ve alt bilgi ilk dosyadan gelir, düzeni kontrol et."));
        notes.UnionWith(all!.Notes);
        var udf = KindOf(files[0]) == "udf";
        if (udf) notes.Add(L.T("Göndermeden önce UYAP Editör'de kontrol et."));
        return [("", udf ? ".udf" : ".docx", await Task.Run(() => udf ? Udf.Write(all) : Docx.Write(all)))];
    }

    async Task<List<(string, string, byte[])>> DocImages(string file, HashSet<string> notes)
    {
        if (KindOf(file) == "doc" && !WordApp.Available) throw new ConvertException(L.T("Bu tür için bilgisayarda Microsoft Word kurulu olmalı."));
        var data = KindOf(file) == "doc" ? await ByWord(file, WordApp.Docx, notes) : await ReadFile(file, notes);
        var found = await Task.Run(() =>
        {
            if (KindOf(file) == "udf")
            {
                var doc = Udf.Read(data);
                return doc.Header.Concat(doc.Paras).Concat(doc.Footer).SelectMany(p => p.Runs).Select(r => r.Image?.Data).OfType<byte[]>().ToList();
            }
            try
            {
                using var zip = new ZipArchive(new MemoryStream(data));
                return [.. zip.Entries.Where(e => e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.Name.Length).ThenBy(e => e.Name).Take(1000).Select(SafeXml.Read)];
            }
            catch (InvalidDataException) { throw new ConvertException(L.T("Belge bozuk ya da şifreli, açılamadı.")); }
        });
        var known = found.Select(b => (Ext: Images.Extension(b), Data: b)).Where(x => x.Ext is not null).ToList();
        if (known.Count == 0) throw new ConvertException(L.T("Bu belgede çıkarılacak resim yok."));
        return [.. known.Select((x, i) => (known.Count == 1 ? L.T(" (resim)") : $" - {i + 1:00}", x.Ext!, x.Data))];
    }
}
