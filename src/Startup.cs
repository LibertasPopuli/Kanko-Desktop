using System.Diagnostics;

namespace Kanko;

/// <summary>
/// Açılışın adımlarını veri klasöründeki acilis.txt'ye yazar. Uygulama bir bilgisayarda açılmazsa nerede kaldığı buradan okunur.
/// Yalnızca adım adları yazılır, kişisel bilgi yazılmaz; her açılışta baştan başlar.
/// </summary>
static class Startup
{
    static readonly Lock Gate = new();
    static readonly Stopwatch Watch = Stopwatch.StartNew();
    static string? _file;

    public static void Begin(string file, string version)
    {
        _file = file;
        Log.Try("Açılış kaydı", 0, () => { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, ""); return 0; });
        Step($"Kanko {version}, {Environment.OSVersion.VersionString}");
    }

    public static void Step(string what)
    {
        if (_file is not { } file) return;
        lock (Gate)
            try { if (new FileInfo(file) is not { Exists: true, Length: > 50_000 }) File.AppendAllText(file, $"{Watch.Elapsed.TotalSeconds,7:0.0} {what}\r\n"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Başladığını ve bittiğini yazar; bitişi olmayan adım takılmış demektir.</summary>
    public static T Run<T>(string what, Func<T> work)
    {
        Step(what + "…");
        var result = work();
        Step(what + " tamam");
        return result;
    }
}
