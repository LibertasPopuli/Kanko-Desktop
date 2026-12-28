using System.Globalization;
using Kanko.Sensors;

namespace Kanko.Widgets;

/// <summary>Bir göstergeye eklenebilen tek bir değer. Name, seçim listesinde parçanın başlığı altında görünür. Sensors: ek sensörler açıkken okunur. Level: 0 normal, 1 dikkat, 2 yüksek.</summary>
record WidgetItem(string Key, string Group, string Label, string Short, string Name, string? Value, int Level = 0, bool Sensors = false);
record Cell(string Label, string Short, List<WidgetItem> Values);

/// <summary>Adanın ya da mini pencerenin gösterilmeye hazır bir sayfası.</summary>
record PageView(string Id, string Name, List<Cell> Cells, List<string> Items)
{
    public bool Clips => Items.Contains(WidgetData.Clip);
    public bool Converts => Items.Contains(WidgetData.Convert);
    public bool Sends => Items.Contains(WidgetData.Send);
    public bool Media => Items.Contains(WidgetData.Media);
    public bool Timer => Items.Contains(WidgetData.Timer);
    public bool Notes => Items.Contains(WidgetData.Notes);
    public bool Tools => Converts || Sends || Media || Timer || Notes;
    public bool Empty => Cells.Count == 0 && !Clips && !Tools;
}

static class WidgetData
{
    public const string Fps = "fps", Clip = "clip", Convert = "convert", Send = "send", Media = "media", Timer = "timer", Notes = "notes";

    internal static string? F(double? v, string unit, string before = "", int digits = 0) => v is { } x && double.IsFinite(x) ? L.En && before == "%" ? x.ToString("N" + digits, L.Culture) + "%" + unit : before + x.ToString("N" + digits, L.Culture) + unit : null;
    static int Heat(double? v, double warm, double hot) => v >= hot ? 2 : v >= warm ? 1 : 0;

    public static string Bytes(double v)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (v >= 1000 && i < 4) { v /= 1024; i++; }
        return v.ToString(i > 0 && v < 100 ? "N1" : "N0", L.Culture) + " " + units[i];
    }

    /// <summary>Şu anda seçilebilen bütün değerler, gösterilecekleri sırayla.</summary>
    public static List<WidgetItem> Catalog(Sample s, KeyValues k, List<BatterySample> batteries, Func<int, string> fanName, string? countdown = null)
    {
        var gpu = s.Gpus.MaxBy(g => g.Sensors.Count)?.Sensors;
        double? vram = KeyValues.Pick(gpu, "SmallData", "gpu memory used", "dedicated memory used"), gpuFan = KeyValues.Pick(gpu, "Fan", "fan");
        var list = new List<WidgetItem>
        {
            new(Clip, "tool", L.T("Pano"), L.T("Pano"), L.T("Pano"), null), // değer değil araçtır, pencereler kendisi çizer
            new(Convert, "tool", L.T("Dönüştür"), L.T("Dönüştür"), L.T("Dönüştür"), null),
            new(Send, "tool", "QR Transfer", "QR", "QR Transfer", null),
            new(Media, "tool", L.T("Medya"), L.T("Medya"), L.T("Medya"), null),
            new(Timer, "tool", L.T("Zamanlayıcı"), L.T("Zamanlayıcı"), L.T("Zamanlayıcı"), null),
            new(Notes, "tool", L.T("Notlar"), L.T("Notlar"), L.T("Notlar"), null),
            new("time", "time", L.T("Saat"), "", L.T("Saat"), DateTime.Now.ToString("HH:mm", L.Culture)), // küçük adada saat kendini anlatır, adı yazılmaz
            new("date", "date", L.T("Tarih"), "", L.T("Tarih"), DateTime.Now.ToString(L.T("d MMM ddd"), L.Culture)),
            new("countdown", "countdown", L.T("Geri sayım"), "", L.T("Geri sayım"), countdown), // yalnızca geri sayım sürerken görünür
            new(Fps, "fps", "FPS", "FPS", "FPS", F(k.Fps, "")),
            new("cpuTemp", "cpu", L.T("İşlemci"), "CPU", L.T("Sıcaklık"), F(k.CpuTemp, "°"), Heat(k.CpuTemp, 80, 92), true),
            new("cpuLoad", "cpu", L.T("İşlemci"), "CPU", L.T("Kullanım"), F(k.CpuLoad, "", "%")),
            new("cpuPower", "cpu", L.T("İşlemci"), "CPU", L.T("Güç"), F(k.CpuPower, " W"), 0, true),
            new("cpuClock", "cpu", L.T("İşlemci"), "CPU", L.T("Hız"), F(s.Cpu.Clock / 1000, " GHz", "", 2)),
            new("gpuTemp", "gpu", L.T("Ekran kartı"), "GPU", L.T("Sıcaklık"), F(k.GpuTemp, "°"), Heat(k.GpuTemp, 70, 84)),
            new("gpuLoad", "gpu", L.T("Ekran kartı"), "GPU", L.T("Kullanım"), F(k.GpuLoad, "", "%")),
            new("gpuPower", "gpu", L.T("Ekran kartı"), "GPU", L.T("Güç"), F(k.GpuPower, " W")),
            new("vram", "gpu", L.T("Ekran kartı"), "GPU", L.T("Bellek"), F(vram / 1024, " GB", "", 1)),
            new("gpuFan", "gpu", L.T("Ekran kartı"), "GPU", "Fan", F(gpuFan, " RPM")),
            new("mem", "mem", L.T("Bellek"), "RAM", L.T("Yüzde"), F(k.MemPercent, "", "%"), Heat(k.MemPercent, 80, 92)),
            new("memGb", "mem", L.T("Bellek"), "RAM", L.T("Miktar"), F(k.MemUsedGb, " GB", "", 1)),
            new("boardTemp", "board", L.T("Anakart"), L.T("Anakart"), L.T("Sıcaklık"), F(k.BoardTemp, "°"), Heat(k.BoardTemp, 55, 70), true),
            new("netDown", "net", L.T("İnternet"), L.T("Ağ"), L.T("İndirme"), "↓ " + Bytes(s.Net.Sum(n => n.Down)) + L.T("/sn")),
            new("netUp", "net", L.T("İnternet"), L.T("Ağ"), L.T("Yükleme"), "↑ " + Bytes(s.Net.Sum(n => n.Up)) + L.T("/sn")),
        };
        if (s.Gpus.Count == 0) list.RemoveAll(i => i.Group == "gpu"); // okunabilen ekran kartı yoksa seçenek de olmasın
        foreach (var v in s.Volumes.Where(v => v.Total > 0))
        {
            var full = 100.0 * v.Used / v.Total;
            list.Add(new("vol:" + v.Letter, "vol:" + v.Letter, L.F($"{v.Letter} disk"), v.Letter, L.T("Doluluk"), F(full, "", "%"), Heat(full, 90, 97)));
            list.Add(new("free:" + v.Letter, "vol:" + v.Letter, L.F($"{v.Letter} disk"), v.Letter, L.T("Boş alan"), Bytes(v.Total - v.Used) + L.T(" boş"), Heat(full, 90, 97)));
        }
        foreach (var d in s.Disks.Where(d => d.Temp is not null))
        {
            var letters = d.Letters.Length > 0 ? string.Join(" ", d.Letters) : L.F($"Harfsiz disk {d.Index}"); // markası Donanım sayfasında yazıyor
            list.Add(new("diskTemp:" + d.Index, "disk:" + d.Index, L.F($"{letters} sıcaklık"), letters, letters, F(d.Temp, "°"), Heat(d.Temp, 60, 72)));
        }
        for (var i = 0; i < (s.Fans?.Rpm.Length ?? 0); i++)
            list.Add(new("fan:" + i, "fan:" + i, fanName(i), fanName(i), fanName(i), s.Fans!.Rpm[i] > 0 ? F(s.Fans.Rpm[i], " RPM") : L.T("Duruyor")));
        if (s.Power is { } pc) // yalnızca pili olan bilgisayarda seçenek olur
        {
            var low = pc is { Percent: <= 20, Plugged: false } ? pc.Percent <= 10 ? 2 : 1 : 0;
            list.Add(new("pcBat", "power", L.T("Pil"), L.T("Pil"), L.T("Yüzde"), F(pc.Percent, pc.Charging ? L.T(" şarjda") : "", "%"), low));
            list.Add(new("pcBatTime", "power", L.T("Pil"), L.T("Pil"), L.T("Kalan süre"), pc.Minutes is { } min ? min >= 60 ? L.F($"{min / 60} sa {min % 60} dk") : L.F($"{min} dk") : null, low));
        }
        foreach (var b in batteries.Where(b => b.Percent is not null || !b.Online)) // pilini hiç bildirmeyen cihaz seçeneklerde yer kaplamasın
        {
            var full = L.T(b.Name); var name = full == b.Name && b.Name.Split(' ', 2) is [_, var model] ? model : full; // marka adı olmadan kısa kalsın
            list.Add(new("bat:" + b.Name, "bat:" + b.Name, name, KindName(b.Kind), name,
                b.Percent is { } p ? F(p, b.Charging ? L.T(" şarjda") : b.Online ? "" : L.T(" uykuda"), "%") : null, b is { Percent: <= 20, Charging: false } ? 1 : 0));
        }
        return list;
    }

    static string KindName(string kind) => kind switch { "mouse" => L.T("Fare"), "keyboard" => L.T("Klavye"), "headset" => L.T("Kulaklık"), "gamepad" => L.T("Kol"), "speaker" => L.T("Hoparlör"), "phone" => L.T("Telefon"), _ => L.T("Pil") };

    /// <summary>Seçilen değerleri donanıma göre gruplar. Okunamayan değer yer kaplamaz; FPS oyun yokken "–" görünür.</summary>
    public static List<Cell> Cells(List<WidgetItem> catalog, IReadOnlyCollection<string> keys) =>
        [.. catalog.Where(i => keys.Contains(i.Key) && (i.Value is not null || i.Key == Fps))
            .Select(i => i.Value is null ? i with { Value = "–" } : i)
            .GroupBy(i => i.Group).Select(g => new Cell(g.First().Label, g.First().Short, [.. g]))];
}
