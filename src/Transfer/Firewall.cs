using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace Kanko.Transfer;

/// <summary>Telefonun bilgisayara ulaşabilmesi için Windows güvenlik duvarına bir kez eklenen kural: yalnızca bu program, yalnızca yerel ağ.</summary>
static class Firewall
{
    const string Name = "Kanko QR Transfer";
    static string Exe => Environment.ProcessPath!;

    /// <summary>İzin var mı? Kuralları okumak yönetici izni istemez.</summary>
    public static bool Allowed() => Log.Try("Güvenlik duvarı", false, () =>
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules");
        var mine = (k?.GetValueNames() ?? []).Select(n => k!.GetValue(n) as string ?? "")
            .Select(r => r.Split('|')).Where(r => r.Contains("Active=TRUE") && r.Contains("Dir=In") && r.Any(p => p.StartsWith("App=", StringComparison.OrdinalIgnoreCase) && string.Equals(Environment.ExpandEnvironmentVariables(p[4..]), Exe, StringComparison.OrdinalIgnoreCase))).ToList();
        return mine.Any(r => r.Contains("Name=" + Name) && r.Contains("Action=Allow")) && !mine.Any(r => r.Contains("Action=Block"));
    });

    /// <summary>Yönetici izni isteyip kuralı ekler. Kullanıcı reddederse false döner.</summary>
    public static async Task<bool> Allow()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Exe, ["--firewall"]) { UseShellExecute = true, Verb = "runas" });
            if (p is null) return false;
            await p.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(1));
            if (p.ExitCode != 0) Log.Error("Güvenlik duvarı", new InvalidOperationException($"netsh {p.ExitCode}"));
            return true; // kural eklenemediyse de denensin; duvar kapalı ya da başka bir programda olabilir
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return false; } // "Hayır" dendi
        catch (Exception e) { Log.Error("Güvenlik duvarı", e); return false; }
    }

    /// <summary>Yönetici izniyle açılan kısa süreç.</summary>
    public static int Run()
    {
        // Windows'un sorusuna önceden "İptal" denmişse oluşan engel kuralı da kalksın.
        Netsh("delete", "rule", "name=all", $"program={Exe}");
        return Netsh("add", "rule", "name=" + Name, "dir=in", "action=allow", $"program={Exe}", "protocol=TCP", "remoteip=localsubnet", "profile=any");
    }

    static int Netsh(params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), ["advfirewall", "firewall", .. args]) { UseShellExecute = false, CreateNoWindow = true })!;
        return p.WaitForExit(20_000) ? p.ExitCode : -1;
    }
}
