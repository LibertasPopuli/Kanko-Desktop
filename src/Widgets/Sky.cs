namespace Kanko.Widgets;

/// <summary>
/// Ada, mini pencere ve başlık çubuğunun rengi: günün saatine göre gökyüzünden gelir.
/// Hesap ve renkler src/wwwroot/sky.js ile aynıdır; pencere kapalıyken de gerektiği için burada da durur.
/// </summary>
static class Sky
{
    /// <summary>Güneşin ufka göre açısı; gökyüzünün tepesi, ufku ve camın rengi.</summary>
    static readonly (double At, int Top, int Horizon, int Glass)[] Looks =
    [
        (-14, 0x070b1f, 0x26315f, 0x141c40), (-5, 0x161d49, 0x84578a, 0x1a2048), (1, 0x2a3b74, 0xf0a48c, 0x1c2545),
        (10, 0x2a5190, 0xcfb9b6, 0x1b2e59), (24, 0x1f5ca8, 0x8fc0e4, 0x163862),
    ];
    static (long Minute, Color Top, Color Horizon, Color Glass) _now = (-1, default, default, default);

    public static (Color Top, Color Horizon, Color Glass) Now()
    {
        var minute = DateTimeOffset.Now.ToUnixTimeSeconds() / 60;
        if (_now.Minute != minute) { var c = At(DateTimeOffset.Now); _now = (minute, c.Top, c.Horizon, c.Glass); }
        return (_now.Top, _now.Horizon, _now.Glass);
    }

    public static (Color Top, Color Horizon, Color Glass) At(DateTimeOffset time)
    {
        var alt = Altitude(time);
        var i = 1;
        while (i < Looks.Length - 1 && Looks[i].At < alt) i++;
        var (a, b) = (Looks[i - 1], Looks[i]);
        var t = Math.Clamp((alt - a.At) / (b.At - a.At), 0, 1);
        return (Mix(Rgb(a.Top), Rgb(b.Top), t), Mix(Rgb(a.Horizon), Rgb(b.Horizon), t), Mix(Rgb(a.Glass), Rgb(b.Glass), t));
    }

    public static double Altitude(DateTimeOffset time)
    {
        const double rad = Math.PI / 180, lat = 39 * rad;
        double zone = time.Offset.TotalMinutes, lon = zone == 180 ? 35 : zone / 4;
        var utc = time.UtcDateTime;
        double b = 2 * Math.PI * (utc.DayOfYear - 81) / 364, dec = 23.44 * rad * Math.Sin(b);
        var equation = 9.87 * Math.Sin(2 * b) - 7.53 * Math.Cos(b) - 1.5 * Math.Sin(b);
        var hour = ((utc.TimeOfDay.TotalMinutes + lon * 4 + equation) / 4 - 180) * rad;
        return Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(hour)) / rad;
    }

    static Color Rgb(int v) => Color.FromArgb(v >> 16, v >> 8 & 255, v & 255);
    public static Color Mix(Color a, Color b, double t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}
