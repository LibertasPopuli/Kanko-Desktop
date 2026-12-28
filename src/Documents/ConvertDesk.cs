using System.Runtime.InteropServices;

namespace Kanko.Documents;

/// <summary>Dönüştürme masası: sayfa, ada ve mini pencere aynı dosyaları ve sonuçları gösterir. Yalnızca arayüz iş parçacığında kullanılır.</summary>
sealed class ConvertDesk(Settings settings, Func<string, Task<byte[]>> printPdf, Action changed)
{
    const int MaxFiles = 200;
    readonly Converter _converter = new(printPdf);
    readonly List<(string Id, Result Result)> _results = [];

    public List<string> Files { get; private set; } = [];
    public List<Target> Targets { get; private set; } = [];
    /// <summary>Dosya türüne özel işlemler; yoksa null.</summary>
    public Tools? Tools { get; private set; }
    public IReadOnlyList<(string Id, Result Result)> Results => _results;
    public bool Busy { get; private set; }
    public int Done { get; private set; }
    public int Total { get; private set; }
    /// <summary>Dosya eklenince ya da iş bitince gösterilecek kısa bilgi.</summary>
    public string? Notice { get; private set; }
    /// <summary>Son bitirilen iş; yeni dosya eklenince silinir.</summary>
    public (int Ok, int Failed)? Last { get; private set; }

    public double Megabytes => settings.ConvertMb;
    public string Folder => settings.ConvertFolder is { Length: > 0 } f ? f : Folders.Of(Folders.Converted);

    public void Add(IEnumerable<string> paths)
    {
        if (Busy) { Notice = L.T("Önce süren iş bitsin."); changed(); return; }
        // Aynı anda bırakılanlar Dosya Gezgini'ndeki sırayla dizilir: "sayfa 2", "sayfa 10"dan önce gelir.
        var added = paths.Where(p => !Files.Contains(p, StringComparer.OrdinalIgnoreCase)).Order(Comparer<string>.Create(StrCmpLogicalW)).ToList();
        var good = added.Where(p => Converter.KindOf(p) is not null && File.Exists(p)).ToList();
        var bad = added.Except(good).ToList();
        Files = [.. Files, .. good.Take(MaxFiles - Files.Count)];
        Last = null;
        Notice = bad.Count == 0 ? null : bad.Count == 1 ? L.F($"“{Path.GetFileName(bad[0])}” desteklenmiyor.") : L.F($"{bad.Count} dosya desteklenmediği için eklenmedi.");
        Refresh();
    }

    public void Remove(int i) { if (Busy || i < 0 || i >= Files.Count) return; Files = [.. Files.Where((_, k) => k != i)]; Refresh(); }
    public void Up(int i) { if (Busy || i < 1 || i >= Files.Count) return; List<string> next = [.. Files]; (next[i], next[i - 1]) = (next[i - 1], next[i]); Files = next; Refresh(); }
    /// <summary>Dil değişince eski dildeki ileti kalmaz.</summary>
    public void Forget() { Notice = null; changed(); }
    public void Clear() { if (Busy) return; Files = []; Notice = null; Last = null; Refresh(); }
    void Refresh()
    {
        (Targets, Tools) = (Converter.Targets(Files), Converter.ToolsFor(Files));
        if (Files.Count > 1 && Targets.Count == 0) Notice ??= L.T("Dosyaların türleri farklı, yalnızca tek PDF'te birleştirilebilir.");
        changed();
    }

    public async Task Run(string target)
    {
        if (Busy || !Targets.Concat(Tools?.Quick ?? []).Any(t => t.Id == target)) return;
        var files = Files;
        (Busy, Done, Total, Notice, Last) = (true, 0, files.Count, null, null);
        changed();
        int ok = 0, failed = 0;
        void Finish(Result r) { if (Keep(r)) ok++; else failed++; }
        try
        {
            if (target == "merge") Finish(await _converter.Merge(files, Folder, n => { Done = n; changed(); }));
            else foreach (var f in files) { Finish(await _converter.Run(f, target, Folder, settings.ConvertMb)); Done++; changed(); }
        }
        finally
        {
            Busy = false;
            Last = (ok, failed);
            // Hata olduysa dosyalar yerinde kalsın, yeniden denenebilsin.
            if (failed == 0) Files = [];
            Refresh();
        }
    }

    bool Keep(Result r)
    {
        _results.Insert(0, (Guid.NewGuid().ToString("N")[..8], r));
        if (_results.Count > 50) _results.RemoveAt(50);
        return r.Error is null;
    }

    /// <summary>Dosya türüne özel işlem. Dosyalar listede kalır, aynı dosyayla başka işlem de yapılabilsin.</summary>
    public async Task RunTool(ToolJob job)
    {
        if (Busy || Tools is null) return;
        var files = Files;
        (Busy, Done, Total, Notice, Last) = (true, 0, job.Op is "each" or "images" or "join" ? files.Count : 1, null, null);
        changed();
        try
        {
            var made = await _converter.Tool(files, job, Folder, settings.ConvertMb, n => { Done = n; changed(); });
            foreach (var r in Enumerable.Reverse(made)) Keep(r);
            Last = (made.Count(r => r.Error is null), made.Count(r => r.Error is not null));
        }
        finally { Busy = false; Refresh(); }
    }

    int _pages;
    /// <summary>Küçük resimleri sırayla gönderir. from: ilk istenen dosya, token: isteğin adı; yeni istek gelince eskisi durur.</summary>
    public async Task LoadPages(int from, string token, Action<object> say)
    {
        var turn = ++_pages;
        var files = Files;
        for (var f = from; f < files.Count && turn == _pages; f++)
        {
            var at = f;
            try
            {
                await _converter.Thumbs(files[f], (i, n, jpg) =>
                {
                    if (i == 0) say(new { type = "convPages", token, file = at, count = n });
                    say(new { type = "convThumb", token, file = at, page = i, src = Convert.ToBase64String(jpg) });
                    return turn == _pages;
                });
            }
            catch (Exception e)
            {
                if (e is not ConvertException) Log.Error("Küçük resim", e);
                say(new { type = "convPages", token, file = at, count = 0, locked = e.Message == Pdf.Locked, error = e is ConvertException ? e.Message : L.T("Bu dosya açılamadı.") });
            }
        }
    }

    public async Task Unlock(int file, string password, string token, Action<object> say)
    {
        if (file < 0 || file >= Files.Count || password.Length == 0) return;
        var ok = false;
        try { ok = await _converter.Unlock(Files[file], password); }
        catch (Exception e) { Log.Error("PDF şifresi", e); }
        say(new { type = "convUnlock", token, file, ok });
    }

    string? Output(string id) => _results.Find(r => r.Id == id).Result?.Output is { } o && Path.Exists(o) ? o : null;
    /// <summary>Yalnızca kendi ürettiği dosyaları açar.</summary>
    public void Open(string id) { if (Output(id) is not { } o) Lost(); else if (!Folders.Open(o)) { Notice = L.T("Bu dosyayı açacak bir program bulunamadı."); changed(); } }
    public void Show(string id) { if (Output(id) is { } o) Folders.Show(o); else Lost(); }
    void Lost() { Notice = L.T("Dosya artık yerinde değil."); changed(); }
    public void OpenFolder() => Folders.Open(Log.Try("Klasör", Folder, () => Directory.CreateDirectory(Folder).FullName));

    public object State => new
    {
        type = "convert", files = Files.Select(Path.GetFileName), keys = Files.Select(f => f.GetHashCode()), Targets, Tools, last = Last is { } l ? new { l.Ok, l.Failed } : null, Busy, Done, Total, Notice, Folder, mb = settings.ConvertMb,
        results = _results.Select(r => new { r.Id, source = Path.GetFileName(r.Result.Source), name = Path.GetFileName(r.Result.Output), r.Result.Note, r.Result.Error, folder = r.Result.Output is { } o && Directory.Exists(o) }),
    };

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
}
