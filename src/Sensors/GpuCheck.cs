using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

namespace Kanko.Sensors;

/// <summary>
/// Bazı bilgisayarlarda ekran kartı sürücüsü yanıt vermez ve onu çağıran programı pencere açılmadan dondurur.
/// Bu yüzden Kanko'nun ya da sürücünün yeni sürümünde ekran kartı bir kez kısa ömürlü ayrı bir süreçte denenir, süreç hemen kapanır.
/// Sorun yoksa okumayı uygulamanın kendisi yapar; takılırsa o bilgisayarda ekran kartı okunmaz.
/// </summary>
/// <param name="file">Sonucun saklandığı dosya; null ise saklanmaz.</param>
/// <param name="limit">Denemenin en uzun süresi, saniye.</param>
/// <param name="hang">Yalnızca sınama: ekran kartı yanıt vermiyormuş gibi davranır.</param>
sealed class GpuCheck(string? file, int limit = 30, bool hang = false)
{
    /// <param name="Passed">Deneme sorunsuz bitti.</param>
    /// <param name="Slow">Kaç deneme süresinde bitmedi; ikincide vazgeçilir.</param>
    /// <param name="Opening">Uygulama ekran kartını açmaya başladı. Açılışta hâlâ doğruysa geçen sefer orada donmuştur.</param>
    /// <param name="Skip">Okunmayacak parçalar: gpu, disk.</param>
    sealed record Memory(string Key, bool Passed = false, int Slow = 0, bool Opening = false, string[]? Skip = null);

    readonly Lock _lock = new();
    Memory? _memory;
    Process? _process;
    bool _ended;

    /// <summary>Kaç kez ayrı süreç açıldığı.</summary>
    public int Runs { get; private set; }
    public string[] Skipped { get { lock (_lock) return Load().Skip ?? []; } }
    /// <summary>Bir parça okunmamaya başlandı.</summary>
    public event Action? Changed;

    Memory Load()
    {
        if (_memory is not null) return _memory;
        var key = Key();
        var old = file is null ? null : Log.Try("Ekran kartı denemesi", null, () => File.Exists(file) ? JsonSerializer.Deserialize<Memory>(File.ReadAllText(file), Program.Json) : null);
        _memory = old?.Key == key ? old : new(key);
        if (_memory.Opening) { Startup.Step("ekran kartı geçen sefer takılmış, okunmayacak"); Save(_memory with { Opening = false, Skip = [.. _memory.Skip ?? [], "gpu"] }); }
        return _memory;
    }

    void Save(Memory m)
    {
        _memory = m;
        if (file is not null) Settings.SaveJson(file, m);
    }

    /// <summary>Takılma Kanko'nun ya da ekran kartı sürücüsünün yeni sürümünde düzelmiş olabilir; sürüm değişince her şey yeniden denenir.</summary>
    static string Key() => Application.ProductVersion.Split('+')[0] + "|" + Log.Try("Ekran kartı sürücüsü", "", () =>
    {
        using var all = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        return string.Join(',', (all?.GetSubKeyNames() ?? []).Where(n => n.All(char.IsDigit)).Select(n => { using var k = all!.OpenSubKey(n); return k?.GetValue("DriverVersion") as string; }));
    });

    /// <summary>Ekran kartı okunabilir mi? Bu sürümde denenmediyse bekletir, pencereden ayrı bir iş parçacığında çağrılmalı.</summary>
    public bool Run()
    {
        Process p;
        lock (_lock)
        {
            var m = Load();
            if (m.Skip?.Contains("gpu") == true || _ended) return false;
            if (m.Passed) return true;
            Startup.Step("ekran kartı denemesi…");
            try { p = _process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["--gpu-check", hang ? "hang" : ""]) { UseShellExecute = false, CreateNoWindow = true })!; }
            catch (Exception e) { Log.Error("Ekran kartı denemesi", e); return true; } // denenemedi, eskisi gibi doğrudan okunur
            Runs++;
        }
        var done = p.WaitForExit(limit * 1000);
        var closed = done || Kill(p);
        var fine = done && p.ExitCode == 0;
        lock (_lock)
        {
            _process = null;
            p.Dispose();
            if (_ended) return false;
            var m = Load();
            if (fine) { Startup.Step("ekran kartı denemesi tamam"); Save(m with { Passed = true, Slow = 0 }); return true; }
            Startup.Step(done ? "ekran kartı denemesi çöktü" : "donanım okuma takıldı: gpu" + (closed ? "" : ", süreç kapatılamadı"));
            // Kapatılamayan süreç kesin olarak sürücüde takılmıştır. Ötekiler belki bir kereliktir, bir hak daha verilir.
            var slow = closed ? m.Slow + 1 : 2;
            Save(m with { Slow = slow, Skip = slow >= 2 ? [.. m.Skip ?? [], "gpu"] : m.Skip });
            if (slow < 2) _memory = _memory! with { Skip = [.. m.Skip ?? [], "gpu"] }; // yalnızca bu açılışta
        }
        Changed?.Invoke();
        return false;
    }

    /// <summary>Uygulama ekran kartını kendi açarken çağrılır. Bitmeden donarsa bir sonraki açılışta ekran kartı atlanır.</summary>
    public void Opening(bool on) { lock (_lock) Save(Load() with { Opening = on }); }

    /// <summary>Uygulama çalışırken bir parça takıldı.</summary>
    public void Hung(string part)
    {
        lock (_lock) { var m = Load(); Save(m with { Opening = false, Skip = [.. m.Skip ?? [], part] }); }
        Startup.Step("donanım okuma takıldı: " + part);
        Changed?.Invoke();
    }

    public void Stop()
    {
        lock (_lock)
        {
            _ended = true;
            if (_process is { } p) Kill(p);
            if (_memory is { Opening: true } m) Save(m with { Opening = false }); // donmadı, tam o sırada kapatıldı
        }
    }

    static bool Kill(Process p)
    {
        try { p.Kill(); return p.WaitForExit(3000); }
        catch (InvalidOperationException) { return true; }
        catch (Exception e) { Log.Error("Ekran kartı denemesi", e); return false; }
    }

    /// <summary>Ayrı süreçte çalışan deneme.</summary>
    public static int Child(bool hang)
    {
        // Ana uygulama kapansa da geride kalmaz.
        new Thread(() => { Thread.Sleep(60_000); Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();
        if (hang) Thread.Sleep(Timeout.Infinite);
        using var gpu = new GpuReader();
        gpu.Read();
        gpu.Read();
        return 0;
    }
}
