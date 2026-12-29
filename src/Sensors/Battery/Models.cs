namespace Kanko.Sensors.Battery;

/// <param name="Page">Konuşulacak HID bölümü; 0 ise üreticiye özel herhangi bir bölüm.</param>
/// <param name="Interface">USB arayüz numarası; -1 ise farketmez.</param>
sealed record Model(int Vid, int Pid, string Name, string Kind, int Page, int Interface, Func<ILink, Level?> Read);

/// <summary>
/// Tek soruyla pilini söyleyen cihazlar. Buradaki isteklerin hepsi durum sorgusudur; hiçbir ayar yazılmaz.
/// Protokol bilgisi: HeadsetControl, HyperHeadset, rivalcfg, OpenLinkHub, HaloBattery.
/// </summary>
static class Models
{
    public static readonly ILookup<(int Vid, int Pid), Model> All = Build().ToLookup(m => (m.Vid, m.Pid));

    static IEnumerable<Model> Build()
    {
        const int Steel = 0x1038, Corsair = 0x1B1C, Hp = 0x03F0, Kingston = 0x0951, Jbl = 0x0ECB, Logitech = 0x046D, Razer = 0x1532;
        return
        [
            .. List(Steel, "headset", 0xFFC0, 3, l => Nova7(l, false), "22A1 SteelSeries Arctis Nova 7;227E SteelSeries Arctis Nova 7 Gen 2;2258 SteelSeries Arctis Nova 7X;229E SteelSeries Arctis Nova 7X;22AD SteelSeries Arctis Nova 7X;22A5 SteelSeries Arctis Nova 7X;22A9 SteelSeries Arctis Nova 7;22A7 SteelSeries Arctis Nova 7P;2298 SteelSeries Arctis Nova 7P"),
            .. List(Steel, "headset", 0xFFC0, 3, l => Nova7(l, true), "2202 SteelSeries Arctis Nova 7;2206 SteelSeries Arctis Nova 7X;22A4 SteelSeries Arctis Nova 7X;223A SteelSeries Arctis Nova 7;227A SteelSeries Arctis Nova 7;220A SteelSeries Arctis Nova 7P"),
            .. List(Steel, "headset", 0xFFC0, 3, Nova5, "2232 SteelSeries Arctis Nova 5;2253 SteelSeries Arctis Nova 5X;2269 SteelSeries Arctis Nova 3P;226D SteelSeries Arctis Nova 3X"),
            .. List(Steel, "headset", 0xFFC0, 3, Arctis7Plus, "220E SteelSeries Arctis 7+;2212 SteelSeries Arctis 7+;2216 SteelSeries Arctis 7+;2236 SteelSeries Arctis 7+"),
            .. List(Steel, "headset", 0xFFC0, 3, GameBuds, "230A SteelSeries Arctis GameBuds;2317 SteelSeries Arctis GameBuds"),
            .. List(Steel, "headset", 0xFFC0, 3, NovaProOmni, "2290 SteelSeries Arctis Nova Pro Omni"),
            .. List(Steel, "headset", 0xFF43, 3, Arctis1, "12B3 SteelSeries Arctis 1 Wireless;12B6 SteelSeries Arctis 1 Wireless;12D7 SteelSeries Arctis 7X;12D5 SteelSeries Arctis 7P"),
            .. List(Steel, "headset", 0, 5, l => Arctis7(l, true), "12AD SteelSeries Arctis 7"),
            .. List(Steel, "headset", 0, 5, l => Arctis7(l, false), "1260 SteelSeries Arctis 7;1252 SteelSeries Arctis Pro Wireless"),
            .. List(Steel, "headset", 0, 0, Arctis9, "12C2 SteelSeries Arctis 9;12C4 SteelSeries Arctis 9"),
            .. List(Steel, "headset", 0, -1, NovaPro, "12E0 SteelSeries Arctis Nova Pro Wireless;12E5 SteelSeries Arctis Nova Pro Wireless;225D SteelSeries Arctis Nova Pro Wireless"),
            .. List(Steel, "mouse", 0xFFC0, -1, Rival, "1830 SteelSeries Rival 3 Wireless;1872 SteelSeries Rival 3 Wireless Gen 2;1726 SteelSeries Rival 650 Wireless;172B SteelSeries Rival 650 Wireless"),
            .. List(Steel, "mouse", 0xFFC0, -1, l => Aerox(l, 0xD2), "1838 SteelSeries Aerox 3 Wireless;1878 SteelSeries Aerox 3 Wireless;1852 SteelSeries Aerox 5 Wireless;185C SteelSeries Aerox 5 Wireless;1860 SteelSeries Aerox 5 Wireless;1858 SteelSeries Aerox 9 Wireless;1874 SteelSeries Aerox 9 Wireless;1840 SteelSeries Prime Wireless;1848 SteelSeries Prime Mini Wireless"),
            .. List(Steel, "mouse", 0xFFC0, -1, l => Aerox(l, 0x92), "183A SteelSeries Aerox 3 Wireless;187A SteelSeries Aerox 3 Wireless;1854 SteelSeries Aerox 5 Wireless;185E SteelSeries Aerox 5 Wireless;1862 SteelSeries Aerox 5 Wireless;185A SteelSeries Aerox 9 Wireless;1876 SteelSeries Aerox 9 Wireless;1842 SteelSeries Prime Wireless;184A SteelSeries Prime Mini Wireless"),
            .. List(Steel, "mouse", 0xFFC0, -1, l => AeroxGen2(l, 0xD2), "1890 SteelSeries Aerox 3 Wireless Gen 2"),
            .. List(Steel, "mouse", 0xFFC0, -1, l => AeroxGen2(l, 0x92), "1892 SteelSeries Aerox 3 Wireless Gen 2"),

            .. List(Corsair, "headset", 0xFFC5, 3, CorsairVoid, "1B1C Corsair Void;1B27 Corsair Void Wireless;0A14 Corsair Void Wireless;0A16 Corsair Void Wireless;0A17 Corsair Void Wireless;0A1A Corsair Void Pro Wireless;0A1D Corsair Void Pro Wireless;1B2A Corsair Void Pro Wireless;1B23 Corsair Void Pro Wireless;1B29 Corsair Void Pro Wireless;0A55 Corsair Void Elite Wireless;0A51 Corsair Void Elite Wireless;0A52 Corsair Void Elite;0A2B Corsair Void Pro Wireless;0A75 Corsair Void Elite Wireless;0A56 Corsair Void Elite Wireless;0A38 Corsair HS70 Wireless;0A4F Corsair HS70 Pro Wireless"),

            .. List(Hp, "headset", 0xFF13, -1, HyperX66, "05B7 HyperX Cloud III Wireless;0C9D HyperX Cloud III Wireless;0FCC HyperX Cloud III Wireless;069F HyperX Cloud II Core Wireless;0795 HyperX Cloud II Core Wireless;0995 HyperX Cloud II Core Wireless"),
            .. List(Hp, "headset", 0x01C0, -1, CloudIIIS, "02CC HyperX Cloud III S Wireless;06BE HyperX Cloud III S Wireless;03C6 HyperX Cloud Stinger 3 Wireless"),
            .. List(Hp, "headset", 0xFF90, -1, CloudII, "0696 HyperX Cloud II Wireless;018B HyperX Cloud II Wireless;0C8C HyperX Cloud Flight"),
            .. List(Hp, "headset", 0xFF13, -1, HyperX50, "08BE HyperX Cloud Alpha 2 Wireless"),
            .. List(Hp, "headset", 0xFF43, -1, CloudAlpha, "098D HyperX Cloud Alpha Wireless"),
            .. List(Kingston, "headset", 0xFF43, -1, CloudAlpha, "1743 HyperX Cloud Alpha Wireless;1765 HyperX Cloud Alpha Wireless"),
            .. List(Kingston, "headset", 0, -1, CloudFlight, "16C4 HyperX Cloud Flight;1723 HyperX Cloud Flight;1749 HyperX Cloud Flight"),
            .. List(Kingston, "headset", 0xFF13, -1, CloudFlightS, "16EA HyperX Cloud Flight S;16EB HyperX Cloud Flight S"),
            .. List(Hp, "mouse", 0xFF00, -1, HyperX51, "028E HyperX Pulsefire Haste Wireless;048E HyperX Pulsefire Haste Wireless"),
            .. List(Kingston, "mouse", 0xFF00, -1, HyperX51, "16E1 HyperX Pulsefire Dart"),
            .. List(Hp, "mouse", 0xFF00, -1, HyperX50, "0D97 HyperX Pulsefire Haste 2 Wireless;0F98 HyperX Pulsefire Haste 2 Wireless;0AB5 HyperX Pulsefire Haste 2 Core Wireless;0DA0 HyperX Pulsefire Haste 2 Mini;06BF HyperX Pulsefire Saga Pro"),
            .. List(Hp, "mouse", 0xFF90, -1, HyperX50, "0BB8 HyperX Pulsefire Haste 2 S;0AB8 HyperX Pulsefire Haste 2 S"),

            .. List(Jbl, "headset", 0xFF12, -1, JblV3, "2125 JBL Quantum 650;2126 JBL Quantum 650;213B JBL Quantum 650X;213D JBL Quantum 650X;2127 JBL Quantum 950;2128 JBL Quantum 950;213E JBL Quantum 950X;2140 JBL Quantum 950X;218D JBL Quantum 520;218E JBL Quantum 520;21A7 JBL Quantum 520X;21A9 JBL Quantum 520X;219A JBL Quantum 850;219B JBL Quantum 850"),
            .. List(Jbl, "headset", -1, 3, JblFeature, "206B JBL Quantum 350"),
            .. List(Jbl, "headset", -1, 5, JblFeature, "2115 JBL Quantum 360;205C JBL Quantum 610;2069 JBL Quantum 810"),

            .. List(Logitech, "headset", 0xFFA0, -1, LogitechG325, "0B21 Logitech G325"),
            .. List(Logitech, "headset", 0xFFA0, -1, l => Centurion(l, [0x51]) ?? ProX2(l), "0AF7 Logitech G PRO X 2 LIGHTSPEED"),
            .. List(Logitech, "headset", 0xFFA0, -1, l => Centurion(l, [0x50, 0x23]), "0B45 Logitech PRO X 3 LIGHTSPEED;0B18 Logitech G522 LIGHTSPEED;0B35 Logitech Astro A20 X"),
            .. List(Logitech, "headset", 0xFF32, -1, AstroA50, "0B1C Logitech Astro A50;0B0B Logitech Astro A50 X"),

            .. List(Razer, "headset", 0xFF00, -1, l => RazerPa(l, false), "0555 Razer BlackShark V2 Pro;0556 Razer BlackShark V2 Pro;0A49 Razer BlackShark V2 Pro"),
            .. List(Razer, "headset", 0xFF00, -1, l => RazerPa(l, true), "053A Razer Barracuda Pro"),
            .. List(Razer, "headset", 0xFF00, -1, BlackShark2020, "0528 Razer BlackShark V2 Pro"),
            .. List(Razer, "headset", 0xFF14, -1, l => RazerMtk(l, 0x80), "0565 Razer BlackShark V2 HyperSpeed;056C Razer Kraken V4;0588 Razer Kraken Kitty V3 Pro;0574 Razer Barracuda X Chroma"),
            .. List(Razer, "headset", 0xFF14, -1, l => RazerMtk(l, 0), "056E Razer BlackShark V2 HyperSpeed;056B Razer Kraken V4;0567 Razer Kraken V4 Pro;0587 Razer Kraken Kitty V3 Pro"),
            .. List(Razer, "headset", 0, -1, l => RazerMtk(l, 0x80), "0568 Razer Kraken V4 Pro"),
        ];
    }

    static IEnumerable<Model> List(int vid, string kind, int page, int mi, Func<ILink, Level?> read, string models) =>
        models.Split(';').Select(m => new Model(vid, Convert.ToInt32(m[..4], 16), m[5..], kind, page, mi, read));

    /// <summary>0-100 dışındaki değer pil değildir; yanlış sayı göstermektense hiç gösterme.</summary>
    static Level? Ok(int percent, bool charging) => percent is >= 0 and <= 100 ? new(percent, charging) : null;

    // ---- SteelSeries ----

    static byte[]? SteelStatus(ILink l) => l.Ask([0xB0], r => r.Length >= 7 && r[0] == 0xB0);

    public static Level? Nova7(ILink l, bool fiveSteps) =>
        SteelStatus(l) is { } r && r[1] == 3 && r[3] != 0 ? Ok(r[2] * (fiveSteps ? 25 : 1), r[3] is 1 or 2) : null;
    static Level? Nova5(ILink l) => SteelStatus(l) is { } r && r[1] != 2 ? Ok(r[3], r[4] == 1) : null;
    static Level? Arctis7Plus(ILink l) => SteelStatus(l) is { } r && r[1] != 1 ? Ok(r[2] * 25, r[3] == 1) : null;
    public static Level? GameBuds(ILink l)
    {
        if (SteelStatus(l) is not { } r) return null;
        int? left = r[3] == 3 ? r[5] : null, right = r[4] == 3 ? r[6] : null;
        return (left ?? right) is { } any ? Ok(Math.Min(left ?? any, right ?? any), false) : null;
    }
    static Level? NovaProOmni(ILink l) =>
        l.Ask([0x01, 0xB0], r => r.Length >= 16 && r[0] == 1 && r[1] == 0xB0) is { } r && r[15] != 1 ? Ok(r[6], r[15] == 2) : null;
    static Level? NovaPro(ILink l) =>
        l.Ask([0x06, 0xB0], r => r.Length >= 16 && r[0] == 6 && r[1] == 0xB0) is { } r && r[15] != 1 && r[6] <= 8 ? new(r[6] * 100 / 8, r[15] == 2, true) : null;
    static Level? Arctis1(ILink l) => l.Ask([0x06, 0x12], r => r.Length >= 4 && r[0] == 6 && r[1] == 0x12) is { } r && r[2] != 1 ? Ok(r[3], false) : null;
    static Level? Arctis7(ILink l, bool checkLink) =>
        checkLink && l.Ask([0x06, 0x14], r => r.Length >= 3 && r[0] == 6 && r[1] == 0x14) is not [_, _, 3, ..] ? null
        : l.Ask([0x06, 0x18], r => r.Length >= 3 && r[0] == 6 && r[1] == 0x18) is { } r && r[2] > 0 ? Ok(Math.Min((int)r[2], 100), false) : null;
    static Level? Arctis9(ILink l) =>
        l.Ask([0x20], r => r.Length >= 5 && r[0] is 0xAA or 0x55) is { } r && r[0] == 0xAA && r[1] == 1 ? Ok((Math.Clamp((int)r[3], 0x64, 0x9A) - 0x64) * 100 / 54, r[4] == 1) : null;

    static Level? Rival(ILink l)
    {
        // Yazılıma göre yanıt komutla ya da doğrudan yüzdeyle başlıyor.
        var r = l.Ask([0xAA, 0x01], r => r.Length >= 4 && (r[0] == 0xAA || r[0] <= 100 && r[2] <= 1));
        return r is null ? null : r[0] == 0xAA ? Ok(r[1], r[3] != 0) : Ok(r[0], r[2] == 1);
    }
    public static Level? Aerox(ILink l, byte command)
    {
        if (l.Ask([command], r => r.Length >= 2 && r[0] == command) is not { } r) return null;
        var v = r[1] & 0x7F;
        // 1-21 arası yüzde beşlik adım, 0x7F "tam dolu", üstü doğrudan yüzde.
        return v == 0 ? null : v == 0x7F ? new(100, r[1] >= 0x80) : Ok(v > 21 ? v : (v - 1) * 5, r[1] >= 0x80);
    }
    static Level? AeroxGen2(ILink l, byte command) =>
        l.Ask([command], r => r.Length >= 3 && r[0] == command) is { } r && r[1] <= 2 ? Ok(r[2], r[1] != 0) : null;

    // ---- Corsair Void ve HS70 ----

    public static Level? CorsairVoid(ILink l) =>
        l.Ask([0xC9, 0x64], r => r.Length >= 5 && r[0] == 0x64) is { } r && r[4] is 1 or 2 or 4 or 5 ? Ok(r[2] & 0x7F, r[4] >= 4) : null;

    // ---- HyperX ----

    public static Level? HyperX66(ILink l)
    {
        byte[]? Ask(byte c) => l.Ask([0x66, c], r => r.Length >= 5 && r[0] == 0x66 && r[1] == c, 1200);
        if (Ask(0x89) is not { } r || r[2] == 0 && r[3] == 0) return null; // voltaj 0: kulaklık kapalı
        return Ok(r[4], Ask(0x8A) is { } c && c[2] is 1 or 2);
    }
    static Level? CloudIIIS(ILink l)
    {
        byte[]? Ask(byte op) => l.Ask([0x0C, 2, 3, 1, 0, op], r => r.Length >= 7 && r[0] == 0x0C && r[3] == 1 && r[5] == op);
        return Ask(0x02) is { } on && on[6] == 2 && Ask(0x06) is { } r ? Ok(r[6], Ask(0x48) is { } c && c[6] == 1) : null;
    }
    static Level? CloudII(ILink l)
    {
        byte[]? Ask(byte c) => l.Ask([0x06, 0xFF, 0xBB, c], r => r.Length >= 8 && r[0] == 6 && r[1] == 0xFF && r[2] == 0xBB && r[3] == c);
        if (Ask(0x02) is not { } r || r[5] == 0 && r[6] == 0) return null;
        return Ok(r[7], Ask(0x03) is { } c && c[4] == 1);
    }
    static Level? CloudAlpha(ILink l)
    {
        byte[]? Ask(byte c) => l.Ask([0x21, 0xBB, c], r => r.Length >= 4 && r[0] == 0x21 && r[1] == 0xBB && r[2] == c);
        return Ask(0x03) is { } on && on[3] != 1 && Ask(0x0B) is { } r ? Ok(r[3], Ask(0x0C) is { } c && c[3] == 1) : null;
    }
    static Level? HyperX50(ILink l)
    {
        if (l.Ask([0x52, 1], r => r.Length >= 3 && r[0] == 0x53 && r[1] == 1) is { } on && on[2] == 0) return null;
        return l.Ask([0x50, 2], r => r.Length >= 8 && r[0] == 0x51 && r[1] == 2) is { } r && (r[2] > 0 || r[6] + r[7] > 0) ? Ok(r[2], r[3] is 1 or 2) : null;
    }
    static Level? HyperX51(ILink l) =>
        l.Ask([0x51], r => r.Length >= 6 && r[0] == 0x51) is { } r && r[4] > 0 ? Ok(r[4], r[5] is 1 or 2) : null;

    /// <summary>Yalnızca voltaj bildirir, yüzde yaklaşıktır. Şarjdayken voltaj doluluğu göstermediği için okunmaz.</summary>
    static Level? CloudFlight(ILink l)
    {
        if (l.Ask([0x21, 0xFF, 0x05], r => r.Length >= 15 && r[0] == 0x21 && r[2] == 0x05, 1000) is not { } r) return null;
        double v = r[3] << 8 | r[4];
        if (v is < 3000 or > 4107) return null;
        var p = v <= 3648 ? 0.00125 * v : v > 3975 ? 100 : 0.00000002547505 * Math.Pow(v, 4) - 0.0003900299 * Math.Pow(v, 3) + 2.238321 * v * v - 5706.256 * v + 5452299.0;
        return new((int)Math.Round(Math.Clamp(p, 0, 100)), false, true);
    }
    /// <summary>Eski Kingston alıcılarının uzun isteği.</summary>
    static Level? CloudFlightS(ILink l)
    {
        byte[]? Ask(byte c)
        {
            var q = new byte[62];
            new byte[] { 0x06, 0, 2, 0, 0x9A, 0, 0, 0x68, 0x4A, 0x8E, 0x0A, 0, 0, 0, 0xBB, c }.CopyTo(q, 0);
            return l.Ask(q, r => r.Length >= 8 && r[0] == 0x0B && r[2] == 0xBB && r[3] == c, 1000);
        }
        return Ask(0x02) is { } r && (r[5] | r[6]) != 0 ? Ok(r[7], Ask(0x03) is { } c && c[4] is 1 or 2) : null;
    }

    // ---- JBL ----

    static Level? JblV3(ILink l)
    {
        if (!l.SetFeature([0x88, 0, 0xDD, 1, 0, 1, 0, 2, 0, 0x0D, 0])) return null;
        var end = Environment.TickCount64 + 900;
        while (Environment.TickCount64 < end)
            if (l.Receive(200) is { Length: >= 16 } r && r[0] == 0x86 && r[2] == 0xDD && r[11] == 0x0D && r[12] == 0)
                return (r[13] | r[14] << 8) >= 1 && (r[10] & 0x80) == 0 ? Ok(r[15] & 0x7F, r[15] >= 0x80) : null;
        return null;
    }
    static Level? JblFeature(ILink l) =>
        l.GetFeature(0x68, 2) is { } on && on[0] == 0x68 && on[1] == 1 && l.GetFeature(0x49, 2) is { } r && r[0] == 0x49 ? Ok(r[1], false) : null;

    // ---- Logitech'in ortak dili konuşmayan kulaklıkları ----

    static Level? LogitechG325(ILink l) =>
        l.Ask([0x50, 0x23, 0x0B, 0, 3, 0x1A, 0, 3, 0, 7, 0x0A], r => r.Length >= 14 && r[0] == 0x50 && r[1] == 0x23 && r[2] == 0x0B && r[5] == 0x10, 1500) is { } r && r[12] > 0 ? Ok(r[12], r[13] == 2) : null;
    static Level? AstroA50(ILink l) =>
        l.Ask([0x02, 0x0C, 3, 0, 6, 0x0C], r => r.Length >= 9 && r[0] == 2 && r[1] == 0x0C && r[4] == 6) is { } r ? Ok(r[6], r[8] != 0) : null;

    /// <summary>Yeni Logitech kulaklıkları: önce alıcıya köprünün, sonra kulaklığa pil özelliğinin yeri sorulur.</summary>
    public static Level? Centurion(ILink l, byte[] prefix)
    {
        byte[]? Ask(byte[] payload, Func<byte[], bool> match)
        {
            var q = new byte[64];
            prefix.CopyTo(q, 0);
            q[prefix.Length] = (byte)(payload.Length + 1);
            payload.CopyTo(q, prefix.Length + 2);
            byte[]? found = null;
            l.Ask(q, r =>
            {
                var at = prefix.Length;
                if (r.Length < at + 2 || !r.AsSpan(0, at).SequenceEqual(prefix) || r[at] < 2 || r[at + 1] != 0 || at + 1 + r[at] > r.Length) return false;
                var p = r[(at + 2)..(at + 1 + r[at])];
                if (!match(p)) return false;
                found = p;
                return true;
            }, 1000);
            return found;
        }
        // Köprü yanıtı: [0] köprü, [1] 1x, [5] özellik, [6] işlev, ardından değer. Alıcının "aldım" yanıtı kısa olduğundan elenir.
        byte[]? Through(byte bridge, byte feature, params byte[] more) =>
            Ask([bridge, 0x11, 0, (byte)(3 + more.Length), 0, feature, 1, .. more], p => p.Length >= 8 && p[0] == bridge && p[1] == 0x10 && p[4] == 0 && (p[5] == feature && p[6] == 1 || p[5] == 0xFF)) is { } p && p[5] == feature ? p[7..] : null;

        if (Ask([0, 1, 0, 3], p => p.Length >= 3 && p[0] == 0 && p[1] == 1) is not { } b || b[2] == 0) return null;
        if (Through(b[2], 0, 1, 4) is not { } f || f[0] == 0) return null;
        return Through(b[2], f[0]) is { } v ? Ok(v[0], v.Length >= 3 && v[2] is >= 1 and <= 3) : null;
    }
    /// <summary>Pil özelliğini listelemeyen eski yazılımlar için sabit istek.</summary>
    static Level? ProX2(ILink l) =>
        l.Ask([0x51, 8, 0, 3, 0x1A, 0, 3, 0, 4, 0x0A], r => r.Length >= 13 && r[0] == 0x51 && r[1] == 0x0B && r[8] == 4, 1000) is { } r ? Ok(r[10], r[12] is 1 or 2) : null;

    // ---- Razer kulaklıkları ----

    /// <summary>Soru, alıcının kulaklığa iletmesi için geçici olarak açılan kanaldan gider; iş bitince kanal kapatılır.</summary>
    public static Level? RazerPa(ILink l, bool barracuda)
    {
        byte[] Frame(byte length, byte group, byte type, byte command, byte value = 0)
        {
            var q = new byte[64];
            (barracuda ? [1, 0x80, length, 0x50, 0x41, group, 8, type, command, value] : new byte[] { 2, 0x80, length, 0, 0, 0x50, 0x41, group, 0, type, command, value }).CopyTo(q, 0);
            return q;
        }
        void Remote(bool on) { l.Send(Frame(7, 0x0E, 2, 0xE1, on ? (byte)1 : (byte)0)); Thread.Sleep(35); }
        var at = barracuda ? 13 : 12;
        byte? Ask(byte command)
        {
            for (var i = 0; i < 3; i++)
            {
                Remote(true);
                if (l.Ask(Frame(8, 8, 3, command), r => r.Length > at + 3 && r[0] == (barracuda ? 1 : 2) && r[at] == command && r[at + 1] == 1 && r[at + 2] > 0, 200) is { } r) return r[at + 3];
            }
            return null;
        }
        try { return Ask(0x21) is { } level ? Ok(level, Ask(0x2A) is > 0) : null; }
        finally { Remote(false); }
    }
    static Level? BlackShark2020(ILink l)
    {
        var q = new byte[64];
        new byte[] { 0xFF, 0x0A, 0, 0xFD, 4, 0x12, 0xF1, 2, 5 }.CopyTo(q, 0);
        if (!l.SetFeature(q)) return null;
        for (var i = 0; i < 6; i++)
        {
            Thread.Sleep(100);
            if (l.GetFeature(0xFF, 64) is not { Length: >= 15 } r || !r.AsSpan(0, 9).SequenceEqual(new byte[] { 0xFF, 0x0F, 5, 0xFE, 0x12, 4, 0x1F, 8, 5 })) continue;
            return (r[12] | r[13]) != 0 && r[14] <= 100 ? new(r[14], r[11] == 9, true) : null; // voltaj 0: kulaklık kapalı
        }
        return null;
    }
    public static Level? RazerMtk(ILink l, byte target)
    {
        byte? Ask(byte command, byte turn)
        {
            var q = new byte[64];
            (q[0], q[2], q[6], q[9], q[10]) = (2, (byte)(0x60 | turn), 4, target, command);
            for (var i = 0; i < 62; i++) q[62] ^= q[i];
            return l.Ask(q, r => r.Length >= 14 && r[0] == 2 && (r[2] & 31) == turn && r[8] == 0x80 && (r[9] == target || target == 0 && r[9] == 0x80) && r[10] == command && r[11] == 1 && r[12] > 0, 1000) is { } r ? r[13] : null;
        }
        if (Ask(0x21, 0) is not { } level) return null;
        Thread.Sleep(20);
        return Ok(level, Ask(0x2A, 1) is 1);
    }
}
