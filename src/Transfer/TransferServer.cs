using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kanko.Transfer;

/// <summary>Bilgisayarın yerel ağdaki bir adresi.</summary>
record LocalNet(string Name, IPAddress Address, IPAddress Mask)
{
    static readonly string[] Unlikely = ["virtual", "vmware", "hyper-v", "vpn", "tap-", "wireguard", "wintun", "tailscale", "zerotier", "hamachi", "bluetooth"];

    /// <summary>Telefonun bulunması en olası ağ başta gelir: ağ geçidi olan, sanal olmayan.</summary>
    public static List<LocalNet> All() =>
        [.. NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp))
            .SelectMany(n =>
            {
                var p = n.GetIPProperties();
                var gate = p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                var virt = Unlikely.Any(u => (n.Description + " " + n.Name).Contains(u, StringComparison.OrdinalIgnoreCase));
                return p.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(a.Address))
                    .Select(a => (Rank: (gate ? 0 : 2) + (virt ? 1 : 0), Net: new LocalNet(n.Name, a.Address, a.IPv4Mask)));
            })
            .OrderBy(x => x.Rank).Select(x => x.Net)];

    static bool IsPrivate(IPAddress a) => a.GetAddressBytes() is var b && (b[0] == 10 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 192 && b[1] == 168);
    public bool Contains(IPAddress other)
    {
        byte[] a = Address.GetAddressBytes(), m = Mask.GetAddressBytes(), b = other.MapToIPv4().GetAddressBytes();
        return Enumerable.Range(0, 4).All(i => (a[i] & m[i]) == (b[i] & m[i]));
    }
}

/// <summary>Bir telefona ayrılan dosya. Id: yalnızca o telefonun bildiği adres.</summary>
record Shared(string Id, string Path, bool Sent);

/// <summary>Bağlı bir telefonun dışarıya verilen hâli. Kind: ios, ipad, android ya da boş. Device: aynı telefonu sonraki bağlantıda tanıtan rastgele sayı.</summary>
record PhoneInfo(int Id, string Kind, string Device, bool Online, bool Picking, IReadOnlyList<Shared> Files);

/// <summary>Süren bir aktarım. Incoming: telefondan bilgisayara.</summary>
sealed class Job(int phone, string name, bool incoming, long size)
{
    public int Phone => phone;
    public string Name => name;
    public bool Incoming => incoming;
    public long Size => size;
    public long Done;
}

/// <summary>
/// Telefonun tarayıcısıyla dosya alıp vermek için yalnızca açıkken çalışan küçük web sunucusu.
/// QR'daki kod kısa ömürlüdür; okutan telefon kendi gizli adresini alır, kod değişse de aktarımı sürer.
/// Her telefon ayrı bir bağlantıdır: yalnızca kendisine ayrılan dosyaları görür, bağlantısı tek başına kapatılabilir.
/// Yalnızca aynı alt ağdaki cihazlara yanıt verir. Olaylar başka iş parçacığından gelir.
/// </summary>
sealed class TransferServer : IDisposable
{
    public const int CodeMs = 30_000;
    const int GraceMs = 10_000, IdleMs = 10 * 60_000, SeenMs = 9_000, GoneMs = 10 * 60_000, MaxHead = 16 * 1024;
    static readonly string[] Assets = ["phone.css", "phone.js", "old.js", "en.js", "lang.js", "ui.js", "sky.js", "fonts/outfit-latin-wght-normal.woff2", "fonts/outfit-latin-ext-wght-normal.woff2"];
    static readonly Dictionary<string, string> Pictures = new(StringComparer.OrdinalIgnoreCase) { [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif", [".webp"] = "image/webp", [".heic"] = "image/heic" };

    readonly LocalNet _net;
    readonly string _web, _folder;
    readonly TcpListener _listener;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _slots = new(48);
    readonly System.Threading.Timer _tick;
    readonly object _gate = new();
    readonly Dictionary<string, Phone> _phones = [];        // gizli adres, telefon
    readonly HashSet<string> _have = [];                    // eksiksiz kaydedilen dosyaların telefondaki kimliği
    readonly Dictionary<string, NetworkStream> _coming = []; // kimliği belli süren aktarımlar
    readonly List<Job> _jobs = [];
    string _code = NewCode();
    string? _old;
    long _codeAt = Now, _oldUntil, _active = Now, _reported;
    int _last;

    sealed class Phone(int id, string kind, string device)
    {
        public int Id => id;
        public string Kind => kind;
        public string Device => device;
        public long Seen = Now;
        /// <summary>Sayfa gerçekten açıldı. Kamera uygulamasının bağlantıya önceden bakması telefon sayılmaz.</summary>
        public bool Live;
        /// <summary>Dosya seçici açıldı; sayfa o sırada arkada kalır ve ses vermez.</summary>
        public long Picked;
        public List<Shared> Files = [];
        public readonly HashSet<NetworkStream> Open = [];
        public bool Shown => Live && (Files.Count > 0 || Now - Seen < GoneMs);
    }

    /// <summary>Kod, bağlı telefonlar ya da ilerleme değişti.</summary>
    public event Action? Changed;
    public event Action<int, string>? Received;
    /// <summary>Yeni bir telefonun sayfası açıldı.</summary>
    public event Action<int>? Joined;
    /// <summary>Uzun süre kullanılmadığı için kapanmalı.</summary>
    public event Action? Idle;

    static long Now => Environment.TickCount64;
    /// <summary>QR'daki kod kısa tutulur ki kareler iri olsun; 72 bit, 30 saniyede tahmin edilemez.</summary>
    static string NewCode() => NewKey(9);
    static string NewKey(int bytes = 16) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    /// <summary>web: arayüz dosyalarının klasörü. folder: gelen dosyaların kaydedileceği yer.</summary>
    public TransferServer(LocalNet net, string web, string folder)
    {
        (_net, _web, _folder) = (net, web, folder);
        _listener = new TcpListener(net.Address, 0);
        _listener.Start();
        _tick = new System.Threading.Timer(_ => Tick(), null, 1000, 1000);
        _ = Accept();
    }

    public LocalNet Net => _net;
    public string Url { get { lock (_gate) return $"http://{_listener.LocalEndpoint}/{_code}"; } }
    /// <summary>Kodun değişmesine kalan süre, milisaniye.</summary>
    public int Left { get { lock (_gate) return (int)Math.Clamp(CodeMs - (Now - _codeAt), 0, CodeMs); } }
    /// <summary>Bağlantısı kapatılmamış telefonlar, bağlanma sırasıyla.</summary>
    public List<PhoneInfo> Phones { get { lock (_gate) return [.. _phones.Values.Where(p => p.Shown).OrderBy(p => p.Id).Select(p => new PhoneInfo(p.Id, p.Kind, p.Device, Now - p.Seen < SeenMs, p.Picked > 0, [.. p.Files]))]; } }
    public List<Job> Jobs { get { lock (_gate) return [.. _jobs]; } }

    void With(int phone, Action<Phone> act)
    {
        lock (_gate) { if (_phones.Values.FirstOrDefault(p => p.Id == phone) is not { } p) return; act(p); _active = Now; }
        Changed?.Invoke();
    }
    /// <summary>Dosyaları yalnızca bu telefonun listesine koyar.</summary>
    public void Give(int phone, IEnumerable<string> files) => With(phone, p => p.Files = [.. p.Files, .. files.Where(f => !p.Files.Any(x => x.Path.Equals(f, StringComparison.OrdinalIgnoreCase))).Distinct(StringComparer.OrdinalIgnoreCase).Select(f => new Shared(NewKey(), f, false))]);
    public void Take(int phone, int index) => With(phone, p => { if (index >= 0 && index < p.Files.Count) p.Files = [.. p.Files.Where((_, i) => i != index)]; });
    public void Empty(int phone) => With(phone, p => p.Files = []);
    /// <summary>Bağlantıyı kapatır: gizli adres geçersiz olur, süren aktarımları kesilir. Öteki telefonlar etkilenmez.</summary>
    public void End(int phone) { if (Find(phone) is { } key) Close(key, null); }
    string? Find(int phone) { lock (_gate) return _phones.FirstOrDefault(p => p.Value.Id == phone).Key; }
    void Close(string key, NetworkStream? keep)
    {
        List<NetworkStream> open;
        lock (_gate) { if (!_phones.Remove(key, out var p)) return; open = [.. p.Open.Where(s => s != keep)]; _active = Now; }
        foreach (var s in open) s.Dispose();
        Changed?.Invoke();
    }

    /// <summary>Kullanıcı istedi: eski kod o anda geçersiz olur. Bağlı telefonlar etkilenmez.</summary>
    public void Renew() { lock (_gate) { Rotate(false); _active = Now; } Changed?.Invoke(); }

    void Rotate(bool grace)
    {
        // Kod tam değişirken okutan telefon açıkta kalmasın.
        (_old, _oldUntil) = grace ? (_code, Now + GraceMs) : (null, 0);
        (_code, _codeAt) = (NewCode(), Now);
    }

    void Tick()
    {
        bool rotated = false, idle, phones;
        lock (_gate)
        {
            if (_stop.IsCancellationRequested) return;
            if (Now - _codeAt >= CodeMs) { Rotate(true); rotated = true; }
            idle = _jobs.Count == 0 && Now - _active > IdleMs;
            phones = _phones.Values.Any(p => Now - p.Seen is >= SeenMs and < SeenMs + 1100 or >= GoneMs and < GoneMs + 1100); // az önce ayrılan var
        }
        if (rotated || phones) Changed?.Invoke();
        if (idle) Idle?.Invoke();
    }

    // ---- Bağlantılar ----
    async Task Accept()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (SocketException) { continue; }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { return; }
            if (client.Client.RemoteEndPoint is not IPEndPoint from || !_net.Contains(from.Address) || !_slots.Wait(0)) { client.Dispose(); continue; }
            _ = Task.Run(async () =>
            {
                try { using (client) await Serve(client); }
                catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { } // telefon ayrıldı
                catch (Exception e) { Log.Error("QR Transfer", e); }
                finally { _slots.Release(); }
            });
        }
    }

    sealed class Request
    {
        public string Method = "", Path = "", Query = "";
        public Dictionary<string, string> Head = new(StringComparer.OrdinalIgnoreCase);
        public byte[] Rest = [];
        public string? Value(string name) => Query.Split('&').Select(p => p.Split('=', 2)).Where(p => p[0] == name && p.Length == 2).Select(p => Uri.UnescapeDataString(p[1].Replace('+', ' '))).FirstOrDefault();
    }

    async Task Serve(TcpClient client)
    {
        client.NoDelay = true;
        var stream = client.GetStream();
        if (await ReadHead(stream) is not { } q) { await Send(stream, 400, "text/plain", "Bad request"u8.ToArray()); return; }
        await Route(stream, q);
        // Yanıt gitmeden bağlantı sıfırlanmasın: karşı taraf kapatana dek kısa süre beklenir.
        client.Client.Shutdown(SocketShutdown.Send);
        using var brief = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        brief.CancelAfter(2000);
        var sink = new byte[8192];
        while (await stream.ReadAsync(sink, brief.Token) > 0) { }
    }

    async Task<Request?> ReadHead(NetworkStream stream)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(15_000);
        var buffer = new byte[MaxHead];
        int count = 0, end;
        while ((end = buffer.AsSpan(0, count).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (count == buffer.Length) return null;
            var n = await stream.ReadAsync(buffer.AsMemory(count), limit.Token);
            if (n == 0) return null;
            count += n;
        }
        var lines = Encoding.Latin1.GetString(buffer, 0, end).Split("\r\n");
        var first = lines[0].Split(' ');
        if (first.Length != 3 || !first[1].StartsWith('/') || !first[2].StartsWith("HTTP/1.")) return null;
        var target = first[1].Split('?', 2);
        var q = new Request { Method = first[0], Path = target[0], Query = target.Length > 1 ? target[1] : "", Rest = buffer[(end + 4)..count] };
        foreach (var line in lines.Skip(1))
        {
            var at = line.IndexOf(':');
            if (at < 1) return null;
            q.Head[line[..at]] = line[(at + 1)..].Trim();
        }
        return q;
    }

    async Task Route(NetworkStream stream, Request q)
    {
        var parts = q.Path[1..].Split('/', 2);
        var key = parts[0];
        var read = q.Method is "GET" or "HEAD";
        if (parts.Length == 1)
        {
            // QR'dan gelen telefon: geçerli kodu kendi gizli adresiyle değiştirir.
            string? phone = null;
            var device = Device(q);
            lock (_gate)
                if (q.Method == "GET" && key.Length > 0 && (key == _code || key == _old && Now < _oldUntil))
                {
                    // Aynı telefon yeniden okutursa ikinci bir bağlantı açılmaz, dosyaları yerinde kalır.
                    if (device is not null) phone = _phones.FirstOrDefault(p => p.Value.Device == device).Key;
                    device ??= NewKey();
                    if (phone is null) _phones[phone = NewKey()] = new(++_last, Kind(q.Head.GetValueOrDefault("User-Agent") ?? ""), device);
                    _phones[phone].Seen = _active = Now;
                    if (key == _code) Rotate(true); // kullanılan kod ekranda kalmasın
                }
            if (phone is null) { await Send(stream, q.Path == "/favicon.ico" ? 404 : 403, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Expired)); return; }
            Changed?.Invoke();
            await Send(stream, 302, "text/plain", [], $"Location: /{phone}/\r\nSet-Cookie: kanko={device}; Max-Age=31536000; Path=/; HttpOnly; SameSite=Lax\r\n");
            return;
        }
        var path = parts[1];
        Phone? from;
        bool fresh = false, joined = false;
        lock (_gate)
            if (_phones.TryGetValue(key, out from))
            {
                fresh = Now - from.Seen >= SeenMs;
                joined = !from.Live && (path is "list" or "up");
                if (joined) from.Live = true;
                from.Seen = _active = Now;
                if (path == "pick") from.Picked = Now; else if ((path is "list" or "up") && Now - from.Picked > 3000) from.Picked = 0;
                from.Open.Add(stream);
            }
        if (from is null) { await Send(stream, 403, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Expired)); return; }
        if (joined) Joined?.Invoke(from.Id);
        if (fresh || joined) Changed?.Invoke();
        try { await Answer(stream, q, key, path, from, read); }
        finally { lock (_gate) from.Open.Remove(stream); }
    }

    /// <summary>Telefonun daha önce aldığı rastgele sayı.</summary>
    static string? Device(Request q) => q.Head.GetValueOrDefault("Cookie")?.Split(';').Select(c => c.Trim()).FirstOrDefault(c => c.StartsWith("kanko="))?[6..] is { Length: >= 16 and <= 40 } d && d.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? d : null;
    static string Kind(string agent) => agent.Contains("iPhone") ? "ios" : agent.Contains("iPad") ? "ipad" : agent.Contains("Android") ? "android" : "";

    async Task Answer(NetworkStream stream, Request q, string key, string path, Phone from, bool read)
    {
        if (read && path == "") await SendAsset(stream, "phone.html");
        else if (read && path == "list") await Send(stream, 200, "application/json", List(from));
        else if (read && path.StartsWith("a/") && Assets.Contains(path[2..])) await SendAsset(stream, path[2..]);
        else if (read && path.StartsWith("f/")) await Download(stream, q, path[2..], from);
        else if (q.Method == "POST" && path == "up") await Upload(stream, q, key, from);
        else if (q.Method == "POST" && path == "pick") await Send(stream, 200, "text/plain", []);
        else if (q.Method == "POST" && path == "bye") { Close(key, stream); await Send(stream, 200, "text/plain", []); }
        else if (read && path == "have") { bool have; lock (_gate) have = _have.Contains(key + "/" + q.Value("id")); await Send(stream, 200, "application/json", have ? "true"u8.ToArray() : "false"u8.ToArray()); }
        else await Send(stream, 404, "text/plain", "Not found"u8.ToArray());
    }

    byte[] List(Phone to)
    {
        List<Shared> files;
        lock (_gate) files = to.Files;
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            pc = Environment.MachineName,
            free = Space(),
            files = files.Select(f => (f.Id, File: new FileInfo(f.Path))).Where(f => f.File.Exists)
                .Select(f => new { id = f.Id, name = f.File.Name, size = f.File.Length, picture = Pictures.ContainsKey(f.File.Extension) }),
        });
    }

    /// <summary>Kayıt diskinde kalan yer; öğrenilemezse sınır yok sayılır.</summary>
    long Space()
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_folder))!).AvailableFreeSpace; }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return long.MaxValue / 1024; }
    }

    // ---- Bilgisayardan telefona ----
    async Task Download(NetworkStream stream, Request q, string id, Phone owner)
    {
        string? path;
        lock (_gate) path = owner.Files.Find(f => f.Id == id)?.Path;
        FileStream file;
        try { file = path is null ? throw new FileNotFoundException() : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Send(stream, 404, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page(L.T("Dosya bulunamadı"), L.T("Bilgisayarda taşınmış, silinmiş ya da listeden çıkarılmış olabilir.")))); return; }
        await using var _ = file;
        long size = file.Length, from = 0, to = size - 1;
        var partial = q.Head.TryGetValue("Range", out var range) && ParseRange(range, size, out from, out to);
        var name = Path.GetFileName(path)!;
        var picture = Pictures.GetValueOrDefault(Path.GetExtension(name));
        // Yalnızca resimler tarayıcıda gösterilir; ötekiler hep iner, sayfa gibi çalıştırılamaz.
        var show = q.Value("ac") == "1" && picture is not null;
        var plain = new string([.. name.Select(c => c is >= ' ' and < (char)127 and not ('"' or '\\' or '%') ? c : '_')]);
        var head = $"Content-Type: {(show ? picture : "application/octet-stream")}\r\nAccept-Ranges: bytes\r\n" +
            $"Content-Disposition: {(show ? "inline" : "attachment")}; filename=\"{plain}\"; filename*=UTF-8''{Uri.EscapeDataString(name)}\r\n" +
            (partial ? $"Content-Range: bytes {from}-{to}/{size}\r\n" : "");
        await Head(stream, partial ? 206 : 200, to - from + 1, head);
        if (q.Method == "HEAD") return;
        var job = Begin(new Job(owner.Id, name, false, size) { Done = from });
        try
        {
            file.Position = from;
            var buffer = new byte[1 << 17];
            for (var left = to - from + 1; left > 0;)
            {
                var n = await file.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), _stop.Token);
                if (n == 0) throw new IOException(L.T("Dosya aktarılırken kısaldı."));
                await Timed(t => stream.WriteAsync(buffer.AsMemory(0, n), t));
                left -= n;
                Step(job, n);
            }
            if (to == size - 1) lock (_gate) owner.Files = [.. owner.Files.Select(f => f.Id == id ? f with { Sent = true } : f)];
        }
        finally { End(job); }
    }

    static bool ParseRange(string text, long size, out long from, out long to)
    {
        (from, to) = (0, size - 1);
        if (!text.StartsWith("bytes=") || text.Contains(',') || size == 0) return false;
        var p = text[6..].Split('-');
        if (p.Length != 2) return false;
        bool a = long.TryParse(p[0], NumberStyles.None, null, out var x), b = long.TryParse(p[1], NumberStyles.None, null, out var y);
        if (a) (from, to) = (x, b ? Math.Min(y, size - 1) : size - 1);
        else if (b && y > 0) from = Math.Max(0, size - y);
        else return false;
        if (from <= to) return true;
        (from, to) = (0, size - 1);
        return false;
    }

    // ---- Telefondan bilgisayara ----
    async Task Upload(NetworkStream stream, Request q, string phone, Phone from)
    {
        // Kopan dosya yeniden geliyorsa yarım kalan bağlantı zaman aşımını beklemeden bırakılır.
        var id = q.Value("id") is { Length: > 0 and <= 40 } own ? phone + "/" + own : null;
        NetworkStream? old = null;
        if (id is not null) lock (_gate) { _coming.Remove(id, out old); _coming[id] = stream; }
        old?.Dispose();
        try { await Receive(stream, q, id, from); }
        finally { if (id is not null) lock (_gate) if (_coming.GetValueOrDefault(id) == stream) _coming.Remove(id); }
    }

    async Task Receive(NetworkStream stream, Request q, string? id, Phone from)
    {
        if (!q.Head.TryGetValue("Content-Length", out var text) || !long.TryParse(text, NumberStyles.None, null, out var size)) { await Send(stream, 411, "text/plain", []); return; }
        if (size > Space() - (64L << 20)) { await Send(stream, 507, "text/plain", []); return; } // diski sonuna kadar doldurma
        var name = SafeName(q.Value("name") ?? "");
        if (q.Head.TryGetValue("Expect", out var expect) && expect.StartsWith("100")) await stream.WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray(), _stop.Token);
        var job = Begin(new Job(from.Id, name, true, size));
        string? temp = null, saved = null;
        try
        {
            Directory.CreateDirectory(_folder);
            temp = Path.Combine(_folder, $"{Guid.NewGuid():N}.yarim");
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, true))
            {
                var first = q.Rest.AsMemory(0, (int)Math.Min(q.Rest.Length, size));
                await file.WriteAsync(first, _stop.Token);
                Step(job, first.Length);
                var buffer = new byte[1 << 17];
                for (var left = size - first.Length; left > 0;)
                {
                    var n = 0;
                    await Timed(async t => n = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), t));
                    if (n == 0) throw new IOException(L.T("Bağlantı koptu."));
                    await file.WriteAsync(buffer.AsMemory(0, n), _stop.Token);
                    left -= n;
                    Step(job, n);
                }
            }
            var ext = Path.GetExtension(name);
            for (var tries = 0; saved is null; tries++)
            {
                var path = Folders.Free(_folder, name[..^ext.Length], ext);
                try { File.Move(temp, path); saved = path; }
                catch (IOException) when (tries < 5 && File.Exists(path)) { } // aynı adla başka bir dosya aynı anda geldi
            }
        }
        finally
        {
            End(job);
            if (saved is null && temp is not null) try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        if (id is not null) lock (_gate) _have.Add(id);
        Received?.Invoke(from.Id, saved);
        await Send(stream, 200, "application/json", JsonSerializer.SerializeToUtf8Bytes(new { name = Path.GetFileName(saved) }));
    }

    /// <summary>Telefondan gelen ad yalnızca ad olarak kullanılır: klasör, denetim ve yön değiştiren karakterler ile Windows'un ayırdığı adlar elenir.</summary>
    public static string SafeName(string name)
    {
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..].Normalize(NormalizationForm.FormC); // iPhone "ş"yi iki parça gönderebilir
        var clean = new string([.. name.Select(c => "<>:\"|?*".Contains(c) ? '_' : c).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))]).Trim().TrimEnd('.', ' ');
        var ext = Path.GetExtension(clean);
        if (ext.Length > 16) ext = "";
        var stem = clean[..^ext.Length].TrimEnd('.', ' ');
        if (stem.Length > 120) stem = stem[..120].TrimEnd('.', ' ');
        if (stem.Length == 0) stem = L.T("Dosya");
        var device = stem.Split('.')[0].Trim().ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" || device.Length == 4 && device[..3] is "COM" or "LPT" && (char.IsDigit(device[3]) || device[3] is '¹' or '²' or '³')) stem = "_" + stem;
        return stem + ext;
    }

    // ---- Ortak ----
    /// <summary>Telefon iki dakika hiç veri almaz ya da göndermezse aktarım bırakılır.</summary>
    async Task Timed(Func<CancellationToken, ValueTask> act)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(120_000);
        await act(limit.Token);
    }

    Job Begin(Job job) { lock (_gate) _jobs.Add(job); Changed?.Invoke(); return job; }
    void End(Job job) { lock (_gate) { _jobs.Remove(job); _active = Now; } Changed?.Invoke(); }
    void Step(Job job, long n)
    {
        Interlocked.Add(ref job.Done, n);
        lock (_gate) { if (Now - _reported < 250) return; _reported = Now; }
        Changed?.Invoke();
    }

    async Task Head(NetworkStream stream, int status, long length, string more)
    {
        var word = status switch { 200 => "OK", 206 => "Partial Content", 302 => "Found", 403 => "Forbidden", 404 => "Not Found", 411 => "Length Required", 507 => "Insufficient Storage", _ => "Bad Request" };
        var head = $"HTTP/1.1 {status} {word}\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\n" +
            "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n" +
            $"Content-Length: {length}\r\n{more}\r\n";
        await Timed(t => stream.WriteAsync(Encoding.Latin1.GetBytes(head), t));
    }
    async Task Send(NetworkStream stream, int status, string type, byte[] body, string more = "")
    {
        await Head(stream, status, body.Length, $"Content-Type: {type}\r\n{more}");
        await Timed(t => stream.WriteAsync(body, t));
    }
    async Task SendAsset(NetworkStream stream, string file) =>
        await Send(stream, 200, Path.GetExtension(file) switch { ".html" => "text/html; charset=utf-8", ".css" => "text/css; charset=utf-8", ".js" => "text/javascript; charset=utf-8", _ => "font/woff2" }, file == "phone.html" && L.En ? Encoding.UTF8.GetBytes((await File.ReadAllTextAsync(Path.Combine(_web, file), _stop.Token)).Replace("<html lang=\"tr\">", "<html lang=\"en\">")) : await File.ReadAllBytesAsync(Path.Combine(_web, file), _stop.Token));

    static string Page(string title, string line) => $"<!DOCTYPE html><html lang={L.Lang}><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>Kanko Desktop</title><body style='margin:0;min-height:100vh;display:grid;place-content:center;text-align:center;padding:24px;box-sizing:border-box;background:linear-gradient(#2a3b74,#8d6fa3 60%,#f0a48c);color:#fff;font:17px/1.5 system-ui'><h1 style='margin:0 0 8px;font-size:24px;font-weight:600'>{title}</h1><p style='margin:0'>{line}</p>";
    static string Expired => Page(L.T("Bu kodun süresi doldu"), L.T("Bilgisayardaki QR kodu yeniden okut."));

    public void Dispose()
    {
        _stop.Cancel();
        _tick.Dispose();
        _listener.Dispose();
    }
}
