using System.Runtime.InteropServices;

namespace Kanko.Sensors;

/// <summary>Dizüstü bilgisayarın pili. Percent ve Minutes Windows bilmiyorsa boştur. Watts: şarjda pile giren, pilde harcanan güç.</summary>
record PowerSample(int? Percent, bool Plugged, bool Charging, int? Minutes, double? Watts);

/// <summary>
/// Pil bilgisini görev çubuğundaki pil simgesi gibi doğrudan Windows'tan alır; sürücü, yönetici izni ya da cihaz bağlantısı gerekmez.
/// Pili olmayan bilgisayarda null döner, arayüzde hiçbir şey görünmez.
/// </summary>
static class PcBattery
{
    public static PowerSample? Read()
    {
        if (!GetSystemPowerStatus(out var s)) return null;
        BatteryState? state = CallNtPowerInformation(5 /* SystemBatteryState */, 0, 0, out var b, Marshal.SizeOf<BatteryState>()) == 0 ? b : null;
        return From(s, state);
    }

    public static PowerSample? From(PowerStatus s, BatteryState? state)
    {
        if (s.Flag == 255 || (s.Flag & 128) != 0) return null; // 255: bilinmiyor, 128: pil yok
        bool plugged = s.Ac == 1, charging = plugged && (s.Flag & 8) != 0;
        // Bazı piller gücü miliwatt yerine göreli birimle bildirir; o zaman kapasite de çok küçüktür ve değer watt sayılmaz.
        double? watts = state is { MaxCapacity: > 1000 and < 1_000_000 } b && b.Rate != int.MinValue && Math.Abs((double)b.Rate) is >= 100 and <= 300_000 and var mw ? mw / 1000 : null;
        return new(s.Percent <= 100 ? s.Percent : null, plugged, charging, !plugged && s.Seconds is > 0 and < 48 * 3600 ? s.Seconds / 60 : null, watts);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PowerStatus { public byte Ac, Flag, Percent, Saver; public int Seconds, FullSeconds; }

    /// <summary>SYSTEM_BATTERY_STATE</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BatteryState
    {
        public byte Ac, Present, Charging, Discharging, Spare1, Spare2, Spare3, Tag;
        public uint MaxCapacity, Remaining;
        public int Rate; // mW, pilden harcanırken eksi
        public uint EstimatedTime, Alert1, Alert2;
    }

    [DllImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("powrprof")] static extern int CallNtPowerInformation(int level, nint input, int inputSize, out BatteryState output, int outputSize);
}
