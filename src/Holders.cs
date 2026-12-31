using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Kanko;

/// <summary>
/// Bir klasörü hangi programların açık tuttuğunu söyler. Yalnızca klasörün kendisine sorulur;
/// başka programların belleğine ya da tutamaçlarına dokunulmaz, bu yüzden oyun korumalarını ilgilendirmez.
/// </summary>
static class Holders
{
    const int ProcessIdsUsingFile = 47;

    /// <summary>Klasörü tutan, kullanıcının kapatabileceği programların adları.</summary>
    public static List<string> Names(string folder)
    {
        var names = new List<string>();
        foreach (var id in Find(folder))
            try
            {
                using var p = Process.GetProcessById(id);
                if (p.SessionId == 0 || p.ProcessName is "KankoPCHardware" or "msedgewebview2" or "Update") continue;
                var title = p.MainWindowTitle.Trim();
                names.Add(p.ProcessName == "explorer" ? L.T("Dosya Gezgini") : title.Length is > 0 and <= 60 ? title : p.ProcessName);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { } // bu arada kapandı
        return [.. names.Distinct().Take(3)];
    }

    /// <summary>Klasörü, alt klasörlerini ya da içindeki bir dosyayı açık tutan süreçler.</summary>
    public static HashSet<int> Find(string folder)
    {
        var ids = new HashSet<int>();
        Ask(folder, ids);
        foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })) Ask(path, ids);
        ids.Remove(0);
        ids.Remove(Environment.ProcessId); // soruyu sorarken klasörü bu süreç de açar
        return ids;
    }

    static void Ask(string path, HashSet<int> ids)
    {
        // Yalnızca öznitelik izniyle açılır (0x80), kimseyi engellemez. 0x02000000: klasör de açılabilsin.
        using var file = CreateFile(path, 0x80, 7, 0, 3, 0x02000000, 0);
        if (file.IsInvalid) return;
        var buffer = new byte[8 + 8 * 256];
        if (NtQueryInformationFile(file, out _, buffer, buffer.Length, ProcessIdsUsingFile) != 0) return;
        var count = Math.Min(BitConverter.ToInt32(buffer, 0), 256);
        for (var i = 0; i < count; i++) ids.Add((int)BitConverter.ToInt64(buffer, 8 + 8 * i));
    }

    [StructLayout(LayoutKind.Sequential)] struct IoStatus { public nint Status, Information; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint mode, uint flags, nint template);
    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationFile(SafeFileHandle file, out IoStatus status, byte[] buffer, int length, int kind);
}
