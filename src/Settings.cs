using System.Text.Json;
using Microsoft.Win32;

namespace Kanko;

/// <summary>Adanın ya da mini pencerenin bir sayfası. Items: gösterge anahtarları ve araçlar (clip, convert, send, media, timer, notes).</summary>
sealed record IslandPage(string Id, string Name, List<string> Items);

/// <summary>Pencerenin büyütülmemiş hâlinin yeri ve tam ekran büyütülmüş olup olmadığı.</summary>
sealed record WindowPlace(int X, int Y, int Width, int Height, bool Maximized)
{
    /// <summary>Başlık çubuğu hiçbir ekranda tutulamıyorsa (monitör çıkarılmıştır) pencere ilk ekranın ortasına gelir ve oraya sığar. areas: görev çubuğu dışındaki alanlar, ana ekran başta.</summary>
    public Rectangle Fit(IReadOnlyList<Rectangle> areas)
    {
        var saved = new Rectangle(X, Y, Width, Height);
        var title = new Rectangle(X, Y, Width, 32);
        if (areas.Any(a => Rectangle.Intersect(a, title) is { Width: >= 160, Height: >= 16 })) return saved;
        var main = areas[0];
        var size = new Size(Math.Min(Width, main.Width), Math.Min(Height, main.Height));
        return new(main.X + (main.Width - size.Width) / 2, main.Y + (main.Height - size.Height) / 2, size.Width, size.Height);
    }
}

/// <summary>
/// Kullanıcı ayarları. İki kural var:
/// 1. Güncelleme, kullanıcının ayarını hiç değiştirmez ve yeni özelliği kendiliğinden eklemez; yenilik yalnızca "Bu sürümde yeni" ekranında anlatılır.
/// 2. İlk kurulumda her şey kapalı ve boştur (Fresh). Buradaki başlangıç değerleri eski ayar dosyasında bulunmayan alanlar içindir, bu yüzden değiştirilmez;
///    yeni eklenen ayar kapalı başlamalı.
/// </summary>
sealed class Settings
{
    public bool Tray { get; set; }
    public bool Mini { get; set; }
    public bool Report { get; set; }
    public bool Battery { get; set; } = true;
    public bool TrayHintShown { get; set; }
    /// <summary>İlk kurulum karşılaması henüz geçilmedi.</summary>
    public bool FirstRun { get; set; }
    /// <summary>Yenilikleri en son görülen sürüm. 1.6 ve öncesi bunu yazmazdı, Load ayar dosyasından çıkarır.</summary>
    public string? SeenVersion { get; set; }
    public int? MiniX { get; set; }
    public int? MiniY { get; set; }
    public List<string> Games { get; set; } = [];
    // Listeler başka iş parçacıklarından okunur; yerinde değiştirilmez, yenisiyle değiştirilir.
    /// <summary>1.9 ve öncesinden kalmadır, mini pencerenin ilk sayfasına taşınır.</summary>
    public List<string> MiniItems { get; set; } = ["cpuTemp", "cpuLoad", "gpuTemp", "gpuLoad", "gpuPower", "mem", "memGb"];
    public bool Island { get; set; }
    public List<string> IslandSmall { get; set; } = ["cpuLoad", "gpuTemp"];
    public List<string> IslandBig { get; set; } = ["cpuTemp", "cpuLoad", "gpuTemp", "gpuLoad", "gpuPower", "mem", "netDown", "vol:C:"];
    /// <summary>Adanın sayfaları. IslandBig 1.4 ve öncesinden kalmadır, ilk sayfaya taşınır.</summary>
    public List<IslandPage> Pages { get; set; } = [];
    public string? LastPage { get; set; }
    public List<IslandPage> MiniPages { get; set; } = [];
    public string? MiniLastPage { get; set; }
    /// <summary>Saydamlık, yüzde. 30 camın 1.16'daki hâlidir; 0 dolgun, 100 en saydam.</summary>
    public int MiniClear { get; set; } = 30;
    public int IslandClear { get; set; } = 30;
    /// <summary>Boyut, yüzde. 100, 1.17 ve öncesindeki boydur.</summary>
    public int MiniSize { get; set; } = 100;
    public int IslandSize { get; set; } = 100;
    public const int SmallestSize = 70, LargestSize = 160;
    /// <summary>Adanın durduğu yer: top, top-left, top-right, bottom, bottom-left, bottom-right.</summary>
    public string IslandPlace { get; set; } = "top";
    public static readonly string[] Places = ["top-left", "top", "top-right", "bottom-left", "bottom", "bottom-right"];
    /// <summary>Ana pencerenin son yeri ve boyu; boşsa ortada açılır.</summary>
    public WindowPlace? Window { get; set; }
    public bool Clip { get; set; }
    public bool ClipPaused { get; set; }
    /// <summary>QR Transfer'de seçilen ağ; boşsa en olası ağ kullanılır.</summary>
    public string? TransferNet { get; set; }
    /// <summary>Kurulmaya çalışılan son sürüm. Uygulama yine eskisiyle açılırsa kurulum yarım kalmış demektir.</summary>
    public string? UpdateTried { get; set; }
    /// <summary>QR Transfer'de telefonlara verilen adlar: telefonun rastgele numarası, ad.</summary>
    public Dictionary<string, string> TransferNames { get; set; } = [];
    /// <summary>Boşsa Belgeler\Kanko Desktop\Dönüştürülenler.</summary>
    public string? ConvertFolder { get; set; }
    public double ConvertMb { get; set; } = 5;
    // Bildirimin çıkacağı yerler. NotifyCorner 1.12 ve öncesinde yoktu; o sürümlerde sağ alt bildirim tepsi açıkken gelirdi, Upgrade aynısını korur.
    public bool? NotifyCorner { get; set; }
    public bool NotifyIsland { get; set; }
    public bool NotifyMini { get; set; }
    public bool NotifySound { get; set; }
    /// <summary>tr ya da en. İlk kurulumda boştur, karşılama ekranında sorulur; 1.15 ve öncesinden gelenler Türkçe kalır.</summary>
    public string? Language { get; set; }
    /// <summary>normal, dark ya da night (güneş batınca koyu).</summary>
    public string Theme { get; set; } = "normal";
    /// <summary>Arka plandaki manzara: mountain, city, sea ya da sky.</summary>
    public string Scene { get; set; } = "mountain";
    public static readonly string[] Scenes = ["mountain", "city", "sea", "sky"];
    /// <summary>Uygulamalar sayfasındaki kutuların sırası; boşsa kendi sırası.</summary>
    public List<string> TileOrder { get; set; } = [];
    public int ClipDays { get; set; } = 7;
    public bool IslandHide { get; set; }
    public bool IslandHideFullscreen { get; set; } = true;
    public string? IslandScreen { get; set; }
    public Dictionary<int, string> FanNames { get; set; } = [];

    public string FanName(int i) => FanNames.GetValueOrDefault(i) ?? $"Fan {i + 1}";
    public bool WantsFps => Mini && MiniPages.Any(p => p.Items.Contains("fps")) || Island && (IslandSmall.Contains("fps") || Pages.Any(p => p.Items.Contains("fps")));

    static string File => Path.Combine(DataFolder, "settings.json");

    // Kurulum klasörü güncellemede yenilendiği için veriler ayrı klasörde durur.
    public static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KankoPCHardware.Data");

    public static Settings Load() => Log.Try("Ayarlar", Fresh(), () =>
        System.IO.File.Exists(File) ? Parse(System.IO.File.ReadAllText(File)) : Fresh()).Upgrade();

    /// <summary>Uygulamayı ilk kez kuranın ayarları: hiçbir özellik açık, hiçbir değer seçili değil.</summary>
    public static Settings Fresh() => new() { FirstRun = true, Battery = false, NotifyCorner = false, MiniItems = [], IslandSmall = [], IslandBig = [] };

    public static Settings Parse(string json)
    {
        var s = JsonSerializer.Deserialize<Settings>(json, Program.Json) ?? new();
        s.SeenVersion ??= json.Contains("\"convertPageAdded\"") ? "1.6.0" : json.Contains("\"clipPageAdded\"") ? "1.5.0" : "1.4.0";
        return s;
    }

    /// <summary>Eski sürümün ayarını yeni biçime taşır; kullanıcının gördüğü hiçbir şey değişmez.</summary>
    public Settings Upgrade()
    {
        if (Pages.Count == 0) Pages = [new("genel", "Genel", IslandBig)];
        if (MiniPages.Count == 0) MiniPages = [new("mini", "Genel", MiniItems)];
        if (!FirstRun) Language ??= "tr";
        NotifyCorner ??= Tray;
        return this;
    }

    /// <summary>Uygulamanın kendi verdiği sayfa adları da dille değişir; kullanıcının yazdıklarına dokunulmaz.</summary>
    public void SetLanguage(string language)
    {
        L.Lang = "en";
        var pairs = new[] { "Genel", "Yeni sayfa", "Sayfa" }.Select(tr => (Tr: tr, En: L.T(tr))).ToList();
        L.Lang = language;
        string Name(string n) => language == "en" ? pairs.FirstOrDefault(p => p.Tr == n).En ?? n : pairs.FirstOrDefault(p => p.En == n).Tr ?? n;
        Pages = [.. Pages.Select(p => p with { Name = Name(p.Name) })];
        MiniPages = [.. MiniPages.Select(p => p with { Name = Name(p.Name) })];
    }

    public const int MaxPages = 8;
    static string PageName(string name, string fallback) => name.Trim() is { Length: > 0 } n ? n[..Math.Min(16, n.Length)] : fallback;
    static List<IslandPage> Added(List<IslandPage> list, string name, List<string> items) =>
        list.Count < MaxPages ? [.. list, new(Guid.NewGuid().ToString("N")[..8], PageName(name, L.T("Sayfa")), items)] : list;
    public void AddPage(string name, params List<string> items) => Pages = Added(Pages, name, items);
    public void AddMiniPage(string name, params List<string> items) => MiniPages = Added(MiniPages, name, items);
    /// <summary>Sayfa hangi listedeyse onu değiştirir; kimlikler iki listede de benzersizdir.</summary>
    void Change(string id, Func<List<IslandPage>, List<IslandPage>> by)
    {
        if (Pages.Any(p => p.Id == id)) Pages = by(Pages);
        else if (MiniPages.Any(p => p.Id == id)) MiniPages = by(MiniPages);
    }
    public void RenamePage(string id, string name) => Change(id, l => [.. l.Select(p => p.Id == id ? p with { Name = PageName(name, p.Name) } : p)]);
    public void SetPageItems(string id, Func<List<string>, List<string>> by) => Change(id, l => [.. l.Select(p => p.Id == id ? p with { Items = by(p.Items) } : p)]);
    public void RemovePage(string id) => Change(id, l => l.Count > 1 ? [.. l.Where(p => p.Id != id)] : l);
    public void MovePage(string id, int by) => Change(id, l =>
    {
        List<IslandPage> next = [.. l];
        int from = next.FindIndex(p => p.Id == id), to = from + by;
        if (to < 0 || to >= next.Count) return l;
        (next[from], next[to]) = (next[to], next[from]);
        return next;
    });

    public void Save() => SaveJson(File, this);

    /// <summary>Yarım kalan yazma eski dosyayı bozmasın diye önce geçici dosyaya yazar.</summary>
    public static void SaveJson<T>(string path, T value) => Log.Try("Kaydetme", 0, () =>
    {
        Directory.CreateDirectory(DataFolder);
        System.IO.File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value, Program.Json));
        System.IO.File.Move(path + ".tmp", path, true);
        return 0;
    });

    // Windows ile açılma ayarının tek kaynağı kayıt defteridir.
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "KankoPCHardware";

    public static bool Autostart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(RunName) is not null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(RunName, false);
        }
    }
}
