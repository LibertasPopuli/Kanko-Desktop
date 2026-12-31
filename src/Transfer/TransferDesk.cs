using System.Net.NetworkInformation;
using QRCoder;

namespace Kanko.Transfer;

record Arrival(string Id, string Path, long Size, long Time, string From);

/// <summary>Bağlı telefonun adıyla birlikte gösterilen hâli.</summary>
record PhoneView(int Id, string Name, bool Online, bool Picking, IReadOnlyList<Shared> Files);

/// <summary>QR Transfer masası: sayfa, ada ve mini pencere aynı kodu, telefonları ve gelenleri gösterir. Her dosya tek bir telefona ayrılır. Yalnızca arayüz iş parçacığında kullanılır.</summary>
sealed class TransferDesk : IDisposable
{
    const int MaxFiles = 200;
    // Telefondan gelen program ya da betik tek tıkla çalışmasın, klasörde gösterilsin.
    static readonly HashSet<string> Safe = new(".pdf .udf .docx .doc .odt .rtf .xlsx .xls .ods .pptx .ppt .odp .csv .txt .jpg .jpeg .png .gif .webp .heic .heif .bmp .tif .tiff .mp4 .mov .m4v .mkv .webm .avi .mp3 .m4a .aac .wav .ogg .opus .flac .zip .rar .7z".Split(' '), StringComparer.OrdinalIgnoreCase);
    readonly Settings _settings;
    readonly Action<Action> _ui;
    readonly Action _changed;
    readonly Action<List<Arrival>> _arrived;
    readonly List<Arrival> _results = [], _batch = [];
    TransferServer? _server;
    List<LocalNet> _nets = [];
    string? _url;
    bool[][] _matrix = [];
    bool? _allowed;

    public TransferDesk(Settings settings, Action<Action> ui, Action changed, Action<List<Arrival>> arrived)
    {
        (_settings, _ui, _changed, _arrived) = (settings, ui, changed, arrived);
        NetworkChange.NetworkAddressChanged += OnNetwork;
    }

    readonly Dictionary<string, int> _numbers = []; // aynı türden ikinci telefon "iPhone 2" olur
    /// <summary>Henüz hiçbir telefona ayrılmamış dosyalar.</summary>
    public List<string> Pending { get; private set; } = [];
    /// <summary>Birden fazla telefon bağlıyken eklendi: kime gideceğini kullanıcı seçer. false ise ilk bağlanan telefona gider.</summary>
    public bool Asking { get; private set; }
    public IReadOnlyList<Arrival> Results => _results;
    public string? Notice { get; private set; }
    /// <summary>Yönetici izni bekleniyor.</summary>
    public bool Waiting { get; private set; }
    public bool On => _server is not null;
    public List<PhoneView> Phones => [.. (_server?.Phones ?? []).Select(p => new PhoneView(p.Id, NameOf(p), p.Online, p.Picking, p.Files))];
    string NameOf(PhoneInfo p)
    {
        if (_settings.TransferNames.TryGetValue(p.Device, out var own)) return own;
        var kind = p.Kind switch { "ios" => "iPhone", "ipad" => "iPad", "android" => L.T("Android telefon"), _ => L.T("Telefon") };
        if (!_numbers.TryGetValue(p.Kind + p.Device, out var n)) _numbers[p.Kind + p.Device] = n = _numbers.Keys.Count(k => k.StartsWith(p.Kind) && k.Length == p.Kind.Length + p.Device.Length) + 1;
        return n > 1 ? $"{kind} {n}" : kind;
    }
    /// <summary>Verilen ad o telefonun sonraki bağlantılarında da kullanılır; boş bırakılırsa kendi adına döner.</summary>
    public void Name(int phone, string name)
    {
        if (_server?.Phones.Find(p => p.Id == phone) is not { } p) return;
        name = name.Trim();
        _settings.TransferNames.Remove(p.Device);
        if (name.Length > 0) _settings.TransferNames[p.Device] = name[..Math.Min(24, name.Length)];
        while (_settings.TransferNames.Count > 30) _settings.TransferNames.Remove(_settings.TransferNames.Keys.First());
        _settings.Save();
        _changed();
    }
    public List<Job> Jobs => _server?.Jobs ?? [];
    public string? Url => _server?.Url;
    /// <summary>Kodun kalan ömrü, 1'den 0'a.</summary>
    public float Left => (_server?.Left ?? 0) / (float)TransferServer.CodeMs;
    public static string Folder => Folders.Of(Folders.Transfers);

    /// <summary>QR'ın kareleri, dört karelik boş kenarıyla. true koyu demektir.</summary>
    public bool[][] Matrix
    {
        get
        {
            if (_server?.Url is not { } url) return [];
            if (url != _url)
            {
                using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
                (_url, _matrix) = (url, [.. data.ModuleMatrix.Select(row => row.Cast<bool>().ToArray())]);
            }
            return _matrix;
        }
    }

    /// <summary>to: gideceği telefon. Verilmezse tek telefon varsa ona gider, birden fazlaysa sorulur, hiç yoksa ilk bağlananı bekler.</summary>
    public void Add(IEnumerable<string> paths, int? to = null)
    {
        var phones = Phones;
        var target = to is null ? phones is [var only] ? only : null : phones.Find(p => p.Id == to);
        var added = paths.ToList();
        var good = added.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Notice = added.Any(Directory.Exists) ? L.T("Klasör gönderilemez, içindeki dosyaları seç.") : null;
        if (good.Count > 0)
        {
            if (target is not null) _server!.Give(target.Id, good.Take(MaxFiles - target.Files.Count));
            else { Asking = phones.Count > 0; Pending = [.. Pending.Union(good, StringComparer.OrdinalIgnoreCase).Take(MaxFiles)]; }
        }
        _changed();
        if (good.Count > 0) _ = Start();
    }
    /// <summary>Bekleyen dosyaları seçilen telefona ayırır.</summary>
    public void Choose(int phone)
    {
        if (Pending.Count == 0 || !Phones.Any(p => p.Id == phone)) return;
        var files = Pending;
        (Pending, Asking) = ([], false);
        _server!.Give(phone, files);
        _changed();
    }
    public void Cancel() { (Pending, Asking) = ([], false); _changed(); }
    public void End(int phone) => _server?.End(phone);
    public void Remove(int phone, int i) => _server?.Take(phone, i);
    /// <summary>Dil değişince eski dildeki ileti kalmaz.</summary>
    public void Forget() { Notice = null; _changed(); }
    public void Clear(int phone) => _server?.Empty(phone);

    public async Task Start()
    {
        if (On || Waiting) return;
        Notice = null;
        if (!Firewall.Allowed())
        {
            Waiting = true;
            _changed();
            var allowed = await Firewall.Allow();
            Waiting = false;
            if (!allowed) { Notice = L.T("Yönetici izni verilmedi. Telefonun bu bilgisayara ulaşması için bir kez gerekli."); _changed(); return; }
        }
        _allowed = true;
        Listen();
    }

    void Listen()
    {
        _nets = Log.Try("Ağlar", [], LocalNet.All);
        var net = _nets.Find(n => n.Name == _settings.TransferNet) ?? _nets.FirstOrDefault();
        if (net is null) { Notice = L.T("Bu bilgisayar bir ağa bağlı görünmüyor."); _changed(); return; }
        try
        {
            var server = _server = new TransferServer(net, Path.Combine(AppContext.BaseDirectory, "wwwroot"), Folder);
            server.Changed += () => _ui(() => { if (_server == server) _changed(); });
            server.Idle += () => _ui(() => { if (_server != server) return; Stop(); Notice = L.T("Uzun süre kullanılmadığı için kapandı."); _changed(); });
            server.Received += (phone, path) => _ui(() => OnReceived(phone, path));
            server.Joined += phone => _ui(() => { if (_server == server && Pending.Count > 0 && !Asking) Choose(phone); });
        }
        catch (Exception e) { Log.Error("QR Transfer", e); _server = null; Notice = L.T("Bağlantı açılamadı. Tekrar dene."); }
        _changed();
    }

    public void Stop()
    {
        if (_server is null) return;
        _server.Dispose();
        _server = null;
        if (Asking) (Pending, Asking) = ([], false); // seçilecek telefon kalmadı, yanlış kişiye gitmesin
        Flush();
        _changed();
    }

    public void Renew() => _server?.Renew();
    public void Use(string net)
    {
        _settings.TransferNet = net;
        _settings.Save();
        if (!On) return;
        _server!.Dispose();
        _server = null;
        if (Asking) (Pending, Asking) = ([], false);
        Listen();
    }

    void OnNetwork(object? sender, EventArgs e) => _ui(() =>
    {
        if (_server is null || Log.Try("Ağlar", [], LocalNet.All).Any(n => n.Address.Equals(_server.Net.Address))) return;
        Stop();
        Notice = L.T("Ağ bağlantısı değişti. QR kodu yeniden göster.");
        _changed();
    });

    void OnReceived(int phone, string path)
    {
        var a = new Arrival(Guid.NewGuid().ToString("N")[..8], path, Log.Try("Gelen dosya", 0L, () => new FileInfo(path).Length), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Phones.Find(p => p.Id == phone)?.Name ?? "");
        _results.Insert(0, a);
        if (_results.Count > 50) _results.RemoveAt(50);
        _batch.Add(a);
        // Art arda gelen dosyalar tek bildirimde toplanır.
        var count = _batch.Count;
        _ = Task.Delay(1500).ContinueWith(_ => _ui(() => { if (count == _batch.Count && !Jobs.Any(j => j.Incoming)) Flush(); }));
        _changed();
    }
    void Flush() { if (_batch.Count == 0) return; _arrived([.. _batch]); _batch.Clear(); }

    string? Output(string id) => _results.Find(r => r.Id == id)?.Path is { } p && File.Exists(p) ? p : null;
    public void Open(string id)
    {
        if (Output(id) is not { } p) { Notice = L.T("Dosya artık yerinde değil."); _changed(); }
        else if (!(Safe.Contains(Path.GetExtension(p)) ? Folders.Open(p) : Folders.Show(p))) { Notice = L.T("Bu dosyayı açacak bir program bulunamadı."); _changed(); }
    }
    public void Show(string id) { if (Output(id) is { } p) Folders.Show(p); else { Notice = L.T("Dosya artık yerinde değil."); _changed(); } }
    public void OpenFolder() => Folders.Open(Log.Try("Klasör", Folder, () => Directory.CreateDirectory(Folder).FullName));

    public object State => new
    {
        type = "send", allowed = _allowed ??= Firewall.Allowed(), On, Waiting, Notice, Folder, code = Matrix.Select(r => string.Concat(r.Select(b => b ? '1' : '0'))), left = _server?.Left ?? 0, life = TransferServer.CodeMs,
        phones = Phones.Select(p => new { p.Id, p.Name, p.Online, p.Picking, files = p.Files.Select(f => new { name = Path.GetFileName(f.Path), size = Log.Try("Dosya", 0L, () => new FileInfo(f.Path) is { Exists: true } i ? i.Length : 0), f.Sent }) }),
        pending = Pending.Select(Path.GetFileName), Asking,
        jobs = Jobs.Select(j => new { j.Phone, j.Name, j.Incoming, j.Size, j.Done }),
        results = _results.Select(r => new { r.Id, name = Path.GetFileName(r.Path), r.Size, r.Time, r.From }),
        nets = _nets.Select(n => new { id = n.Name, name = $"{n.Name}, {n.Address}" }), net = _server?.Net.Name,
    };

    public void Dispose() { NetworkChange.NetworkAddressChanged -= OnNetwork; _server?.Dispose(); _server = null; }
}
