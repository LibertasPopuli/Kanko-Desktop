using System.Diagnostics;

namespace Kanko;

/// <summary>
/// Uygulamanın ürettiği bütün dosyalar Belgeler\Kanko Desktop içinde, her araç kendi alt klasöründe durur.
/// Dosya üreten yeni bir araç eklenince buraya adını yaz, Of(ad) ile kullan. Klasör ilk dosyayla birlikte açılır.
/// </summary>
static class Folders
{
    public const string Transfers = "QR Transfer";
    /// <summary>Dil değişse de dosyalar tek yerde kalsın diye var olan klasör sürdürülür.</summary>
    public static string Converted => Directory.Exists(Of("Dönüştürülenler")) || !L.En && !Directory.Exists(Of("Converted")) ? "Dönüştürülenler" : "Converted";
    static string Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    /// <summary>Otomatik testte değiştirilir.</summary>
    public static string Root = Path.Combine(Documents, "Kanko Desktop");
    public static string Of(string name) => Path.Combine(Root, name);

    /// <summary>1.8 ve öncesinin dönüştürme klasörü.</summary>
    public static string Old => Path.Combine(Documents, "Kanko Dönüştürülenler");
    /// <summary>Eski klasör yalnızca boşsa kaldırılır; içinde dosya varsa Windows silmeyi reddeder.</summary>
    public static void RemoveOldIfEmpty()
    {
        try { if (Directory.Exists(Old) && !Directory.EnumerateFileSystemEntries(Old).Any()) Directory.Delete(Old); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Var olan dosyanın üzerine yazılmaz: "ad (2).pdf".</summary>
    public static string Free(string folder, string name, string ext)
    {
        for (var i = 1; ; i++)
        {
            var path = Path.Combine(folder, name + (i > 1 ? $" ({i})" : "") + ext);
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
        }
    }

    public static bool Open(string path) => Start(new(path) { UseShellExecute = true });
    public static bool Show(string path) => Start(new("explorer.exe", $"/select,\"{path}\""));
    static bool Start(ProcessStartInfo info)
    {
        try { Process.Start(info)?.Dispose(); return true; }
        catch (Exception e) { Log.Error("Dosyayı açma", e); return false; }
    }
}
