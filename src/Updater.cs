using Velopack;
using Velopack.Sources;

namespace Kanko;

record UpdateState(string Type, string State, string? Version = null, int Progress = 0, string? Message = null);

/// <summary>GitHub sürümlerini denetler. İndirme ve kurulum yalnızca kullanıcı düğmeye basınca başlar.</summary>
sealed class Updater(Action<UpdateState> report, Action beforeRestart, Settings settings)
{
    public const string Repo = "https://github.com/LibertasPopuli/Kanko-Desktop";
    readonly UpdateManager _manager = new(new GithubSource(Repo, null, false));
    readonly SemaphoreSlim _busy = new(1, 1);
    UpdateInfo? _available;
    bool _warned;

    public async Task CheckAsync()
    {
        if (!_manager.IsInstalled)
        {
            report(new("update", "dev", Message: L.Key("Güncellemeler yalnızca kurulum dosyasıyla kurulan sürümde çalışır.")));
            return;
        }
        if (!await _busy.WaitAsync(0)) return;
        try
        {
            report(new("update", "checking"));
            _available = await _manager.CheckForUpdatesAsync();
            report(_available is null
                ? new("update", "current")
                : new("update", "available", _available.TargetFullRelease.Version.ToString(), Message: Failed(_available.TargetFullRelease.Version.ToString())));
        }
        catch (Exception e)
        {
            Log.Error("Güncelleme denetimi", e);
            report(new("update", "error", Message: L.Key("Güncelleme denetlenemedi. İnternet bağlantını kontrol edip tekrar dene.")));
        }
        finally { _busy.Release(); }
    }

    static string Close(List<string> names) => L.F($"Güncelleme için önce şunu kapat: {string.Join(", ", names)}. Sonra yeniden dene.");

    /// <summary>Bu sürüm denendiği hâlde eskisi açıldıysa nedeni söylenir, yoksa kullanıcı aynı düğmeye basıp durur.</summary>
    string? Failed(string version)
    {
        if (settings.UpdateTried != version) return null;
        var names = Log.Try("Klasörü tutanlar", [], () => Holders.Names(AppContext.BaseDirectory));
        return names.Count > 0 ? Close(names) : L.Key("Güncelleme kurulamadı, açık bir program engelliyor. Bilgisayarı yeniden başlatıp ilk iş yeniden dene.");
    }

    public async Task InstallAsync()
    {
        if (_available is not { } update || !await _busy.WaitAsync(0)) return;
        var version = update.TargetFullRelease.Version.ToString();
        try
        {
            report(new("update", "downloading", version));
            await _manager.DownloadUpdatesAsync(update, p => report(new("update", "downloading", version, p)));
            // Klasörü tutan program varsa kurulum boşa gider. Bir kez söylenir; yeniden basılırsa yine de denenir.
            if (!_warned && Log.Try("Klasörü tutanlar", [], () => Holders.Names(AppContext.BaseDirectory)) is { Count: > 0 } names)
            {
                _warned = true;
                report(new("update", "available", version, Message: Close(names)));
                return;
            }
            settings.UpdateTried = version;
            settings.Save();
            beforeRestart(); // yardımcı süreç dosyaları kilitli tutmasın
            _manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception e)
        {
            Log.Error("Güncelleme kurulumu", e);
            report(new("update", "available", version, Message: L.Key("Güncelleme indirilemedi. Tekrar deneyebilirsin.")));
        }
        finally { _busy.Release(); }
    }
}
