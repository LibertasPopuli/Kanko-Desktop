using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Kanko;

/// <summary>
/// Windows simgeleri dosya yoluna göre hatırlar. Program dosyasının yolu güncellemede değişmediği için kısayol eski simgeyle kalır.
/// Çözüm: kısayol simgeyi adı sürüme bağlı ayrı bir dosyadan alır. Simge değişince File adını da değiştir.
/// </summary>
static class ShellIcon
{
    const string File = "kanko-desktop.ico";

    public static void Refresh() => Log.Try("Kısayol simgesi", 0, () =>
    {
        var exe = Environment.ProcessPath!;
        var icon = Path.Combine(AppContext.BaseDirectory, File);
        if (!System.IO.File.Exists(icon)) return 0;
        string Of(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        string[] places = [Of(Environment.SpecialFolder.Programs), Of(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Of(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")];
        var changed = 0;
        foreach (var link in places.Where(Directory.Exists).SelectMany(p => Directory.EnumerateFiles(p, "*anko*.lnk", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true })))
            if (Log.Try("Kısayol simgesi", false, () => Point(link, exe, icon))) { changed++; SHChangeNotify(0x2000, 0x1005, link, null); } // SHCNE_UPDATEITEM, yol olarak
        if (changed > 0) SHChangeNotify(0x08000000, 0, null, null); // simgeler yeniden okunsun
        return changed;
    });

    /// <summary>Kısayol bu programı açıyorsa simgesini değiştirir; zaten doğruysa dokunmaz.</summary>
    public static bool Point(string link, string exe, string icon)
    {
        var shell = (IShellLinkW)new ShellLink();
        try
        {
            var file = (IPersistFile)shell;
            file.Load(link, 2);
            var text = new StringBuilder(1024);
            shell.GetPath(text, text.Capacity, 0, 0);
            if (!string.Equals(text.ToString(), exe, StringComparison.OrdinalIgnoreCase)) return false;
            shell.GetIconLocation(text, text.Capacity, out _);
            if (string.Equals(text.ToString(), icon, StringComparison.OrdinalIgnoreCase)) return false;
            shell.SetIconLocation(icon, 0);
            file.Save(link, true);
            return true;
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int change, int flags, string? item, string? other);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink;
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, nint data, int flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);
        void Resolve(nint window, int flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
