using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Kanko.Sensors;

/// <summary>
/// Donanımı ayrı bir süreçte okutur. Ekran kartı sürücüsü gibi bir parça yanıt vermezse yalnızca o süreç takılır, pencere etkilenmez.
/// Takılan parça atlanıp okuma yeniden başlatılır. Yönetici izni gerekmez.
/// </summary>
/// <param name="memory">Takılan parçaların yazıldığı dosya. Sonraki açılışta aynı yerde takılınmaz; Kanko'nun ya da ekran kartı sürücüsünün sürümü değişince yeniden denenir.</param>
/// <param name="hang">Yalnızca sınama: adı verilen parça yanıt vermiyormuş gibi davranır.</param>
sealed class SensorClient(string? memory, int limit = 30, string? hang = null) : IDisposable
{
    /// <summary>Atlanabilen parçalar: ekran kartı, disk sıcaklığı, fan kontrolcüsü, Windows sayaçları.</summary>
    public static readonly string[] Parts = ["gpu", "disk", "fan", "pdh"];
    sealed record Memory(string Key, Dictionary<string, int> Stuck);

    readonly Lock _lock = new();
    readonly AutoResetEvent _new = new(false);
    readonly HashSet<string> _skip = [];
    Dictionary<string, int> _stuck = [];
    string? _key;
    Process? _process;
    Sample? _last;
    string _step = "", _background = "";
    int _idle, _pause, _fails;
    long _lines, _seen;
    int _samples;
    readonly List<string> _slow = []; // bir saniyeden uzun süren adımlar; yalnızca sınama okur
    long _at;
    bool _ended;

    /// <summary>Sınama başarısız olursa nerede kaldığı görülsün.</summary>
    public string Describe() { lock (_lock) return $"adım={_step} arka={_background} satır={_lines} ölçüm={_samples} atlanan={string.Join(',', _skip)} takılan={string.Join(',', _stuck)} yavaş={string.Join(',', _slow)}"; }

    public IReadOnlyCollection<string> Skipped { get { lock (_lock) return [.. _skip]; } }
    /// <summary>Bir parça atlanmaya başlandı.</summary>
    public event Action? Changed;

    /// <summary>Sıradaki ölçüm; bir saniyede gelmezse null. Takılma burada fark edilir. Bilgisayar uykudayken geçen süre sayılmaz.</summary>
    public Sample? Next(WaitHandle stop)
    {
        if (_ended) return null;
        if (_process is null && --_pause <= 0) Start();
        var got = WaitHandle.WaitAny([stop, _new], 1000) == 1;
        lock (_lock)
        {
            if (_lines != _seen) { (_seen, _idle) = (_lines, 0); }
            else if (_process is not null) _idle++;
            if (got) { _fails = 0; return _last; }
        }
        if (_process is { } p && !_ended)
        {
            if (Log.Try("Okuma süreci", true, () => p.HasExited)) Restart(null);
            // Sürecin açılması ve Windows sayaçları, bilgisayar yeni açıldığında takılmadan da uzun sürebilir.
            else if (_idle >= (_step is "gpu" or "disk" || _step == "" && _background == "fan" ? limit : limit * 4)) Restart(_step.Length > 0 ? _step : _background);
        }
        return null;
    }

    void Start()
    {
        if (_key is null)
        {
            _key = Key();
            if (memory is not null && Log.Try("Okuma belleği", null, () => File.Exists(memory) ? JsonSerializer.Deserialize<Memory>(File.ReadAllText(memory), Program.Json) : null) is { } m && m.Key == _key)
                lock (_lock) { _stuck = m.Stuck; _skip.UnionWith(m.Stuck.Where(x => x.Value >= 2).Select(x => x.Key)); }
            if (_skip.Count > 0) { Startup.Step("donanım okuma: geçen sefer takılan atlanıyor: " + string.Join(",", _skip)); Changed?.Invoke(); }
        }
        try
        {
            var info = new ProcessStartInfo(Environment.ProcessPath!, ["--read", string.Join(',', _skip), hang ?? ""])
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
            };
            var p = Process.Start(info)!;
            lock (_lock) (_process, _step, _background, _idle, _samples, _at) = (p, "", "", 0, 0, Environment.TickCount64);
            if (_ended) { Close(); return; } // bu arada uygulama kapandı
            new Thread(() => Listen(p)) { IsBackground = true, Name = "Okuma" }.Start();
        }
        catch (Exception e) { Log.Error("Okuma süreci", e); Pause(); }
    }

    void Listen(Process p)
    {
        try
        {
            while (p.StandardOutput.ReadLine() is { } line)
                lock (_lock)
                {
                    if (_process != p) return;
                    // Fan arayışı ayrı iş parçacığında sürer; onun satırı okumanın ilerlediğini göstermez.
                    if (line.StartsWith('+')) { _background = line[1..]; continue; }
                    _lines++;
                    var now = Environment.TickCount64;
                    if (now - _at > 1500 && _slow.Count < 20) _slow.Add($"{(_samples == 0 && _step == "" ? "açılış" : _step)}:{now - _at}");
                    _at = now;
                    if (line.StartsWith('#')) _step = line[1..];
                    else if (line.StartsWith('!')) Log.Add(line[1..]);
                    else if (line.StartsWith('{') && JsonSerializer.Deserialize<Sample>(line, Program.Json) is { } s)
                    {
                        _last = s;
                        _new.Set();
                        if (++_samples == 2) Worked();
                    }
                }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { } // süreç kapatıldı
        catch (Exception e) { Log.Error("Okuma", e); }
    }

    /// <summary>İkinci ölçüm geldiyse okunan parçalar çalışıyordur; önceki yavaşlıkları artık sayılmaz. Kilit altında çağrılır.</summary>
    void Worked()
    {
        var fine = _stuck.Keys.Where(k => !_skip.Contains(k) && k != _background).ToList();
        foreach (var k in fine) _stuck.Remove(k);
        if (fine.Count > 0) Save();
    }

    void Save()
    {
        if (memory is not null) Log.Try("Okuma belleği", 0, () => { Settings.SaveJson(memory, new Memory(_key!, _stuck)); return 0; });
    }

    void Restart(string? part)
    {
        var closed = Close();
        lock (_lock) _slow.Add($"yeniden({part ?? "kapandı"},{closed})");
        Startup.Step($"donanım okuma {(part is null ? "kapandı" : $"takıldı: {(part == "" ? "?" : part)}")}{(closed ? "" : ", süreç kapatılamadı")}");
        if (part is not null && Parts.Contains(part))
        {
            lock (_lock)
            {
                _skip.Add(part);
                // Kapatılamayan süreç kesin olarak sürücüde takılmıştır. Kapatılabilen belki yalnızca yavaştır, ona bir hak daha verilir.
                _stuck[part] = closed ? _stuck.GetValueOrDefault(part) + 1 : 2;
                Save();
            }
            Changed?.Invoke();
        }
        else Pause();
    }

    void Pause() => _pause = Math.Min(60, 1 << Math.Min(6, ++_fails)); // saniye

    /// <summary>Takılma Kanko'nun ya da ekran kartı sürücüsünün yeni sürümünde düzelmiş olabilir.</summary>
    static string Key() => Application.ProductVersion.Split('+')[0] + "|" + Log.Try("Ekran kartı sürücüsü", "", () =>
    {
        using var all = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        return string.Join(',', (all?.GetSubKeyNames() ?? []).Where(n => n.All(char.IsDigit)).Select(n => { using var k = all!.OpenSubKey(n); return k?.GetValue("DriverVersion") as string; }));
    });

    /// <returns>Süreç gerçekten kapandıysa true.</returns>
    bool Close()
    {
        Process? p;
        lock (_lock) (p, _process) = (_process, null);
        if (p is null) return true;
        using (p)
            try
            {
                try { p.StandardInput.Close(); } catch (IOException) { } // okuyan süreç bunu görünce kendiliğinden kapanır
                if (p.WaitForExit(700)) return true;
                p.Kill();
                return p.WaitForExit(3000);
            }
            catch (InvalidOperationException) { return true; }
            catch (Exception e) { Log.Error("Okuma süreci", e); return false; }
    }

    public void Stop() { _ended = true; Close(); }
    public void Dispose() => Stop();
}

/// <summary>Okuyan taraf. Ölçümleri ve o an hangi parçada olduğunu satır satır yazar.</summary>
static class SensorReader
{
    public static int Run(string skip, string hang)
    {
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        var gate = new Lock();
        void Say(string line) { lock (gate) { output.Write(line + "\n"); output.Flush(); } }
        // Ana uygulama kapanınca bu süreç de kapanır; okuma o sırada takılı olsa bile.
        new Thread(() =>
        {
            try { using var input = Console.OpenStandardInput(); while (input.ReadByte() >= 0) { } } catch (IOException) { }
            Process.GetCurrentProcess().Kill();
        }) { IsBackground = true }.Start();
        try
        {
            void Step(string part)
            {
                Say("#" + part);
                if (part.Length > 0 && part == hang) Thread.Sleep(Timeout.Infinite);
            }
            using var hub = new SensorHub(Step, open => Say("+" + (open ? "fan" : "")), [.. skip.Split(',', StringSplitOptions.RemoveEmptyEntries)]);
            var told = 0;
            hub.Read(); // hız sayaçları ilk okumada boştur
            for (var first = true; ; first = false)
            {
                Thread.Sleep(1000);
                Say(JsonSerializer.Serialize(hub.Read(), Program.Json));
                if (first) hub.OpenGpu(); // en son: takılırsa öteki değerler çoktan gelmiş olur
                foreach (var e in Log.Recent.Skip(told)) { Say("!" + e.ReplaceLineEndings(" ")); told++; }
            }
        }
        catch (IOException) { return 0; } // ana uygulama kapandı
    }
}
