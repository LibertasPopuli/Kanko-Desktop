using System.Runtime.InteropServices;

namespace Kanko.Media;

/// <summary>Bir uygulamanın ses düzeyi; Windows'un ses karıştırıcısındaki sürgünün aynısı. Hiçbir programın içine bakılmaz, yalnızca Windows'un ses oturumu listesi okunur.</summary>
static class AppVolume
{
    /// <summary>Uygulamanın ses oturumu yoksa null.</summary>
    public static (float Level, bool Muted)? Read(string app)
    {
        (float, bool)? found = null;
        var active = false;
        Each(app, (volume, state) =>
        {
            if (active || found is not null && state != 1) return;
            volume.GetMasterVolume(out var level);
            volume.GetMute(out var mute);
            found = (level, mute);
            active = state == 1;
        });
        return found;
    }

    public static void Set(string app, float? level, bool? mute) => Each(app, (volume, _) =>
    {
        var none = Guid.Empty;
        if (level is { } l) volume.SetMasterVolume(Math.Clamp(l, 0, 1), ref none);
        if (mute is { } m) volume.SetMute(m, ref none);
    });

    static void Each(string app, Action<ISimpleAudioVolume, int> act)
    {
        var devices = (IMMDeviceEnumerator)new DeviceEnumerator();
        IMMDeviceCollection? list = null;
        try
        {
            if (devices.EnumAudioEndpoints(0, 1, out list) != 0 || list is null) return; // açık hoparlör ve kulaklıklar
            list.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                object? manager = null;
                IAudioSessionEnumerator? sessions = null;
                list.Item(i, out var device);
                try
                {
                    var id = typeof(IAudioSessionManager2).GUID;
                    if (device.Activate(ref id, 23, 0, out manager) != 0 || manager is not IAudioSessionManager2 m || m.GetSessionEnumerator(out sessions) != 0) continue;
                    sessions.GetCount(out var n);
                    for (var j = 0; j < n; j++)
                    {
                        if (sessions.GetSession(j, out var session) != 0) continue;
                        try
                        {
                            if (session.GetSessionIdentifier(out var name) != 0 || name is null || !Matches(app, name)) continue;
                            session.GetState(out var state);
                            if (state != 2) act((ISimpleAudioVolume)session, state); // 2: süresi dolmuş
                        }
                        finally { Marshal.ReleaseComObject(session); }
                    }
                }
                finally
                {
                    if (sessions is not null) Marshal.ReleaseComObject(sessions);
                    if (manager is not null) Marshal.ReleaseComObject(manager);
                    Marshal.ReleaseComObject(device);
                }
            }
        }
        finally
        {
            if (list is not null) Marshal.ReleaseComObject(list);
            Marshal.ReleaseComObject(devices);
        }
    }

    /// <summary>app: medya oturumunun uygulama kimliği. session: "{cihaz}|\Device\…\Spotify.exe%b{…}" biçimindeki ses oturumu adı.</summary>
    public static bool Matches(string app, string session)
    {
        var at = session.IndexOf('|');
        if (at < 0) return false;
        var path = session[(at + 1)..];
        if (path.IndexOf("%b", StringComparison.Ordinal) is >= 0 and var end) path = path[..end];
        const StringComparison any = StringComparison.OrdinalIgnoreCase;
        if (app.IndexOf('!') is > 0 and var mark)
        {
            // Mağaza uygulaması: kimlik ad_yayıncı!uygulama, yol ...\ad_sürüm_x64__yayıncı\program.exe
            var family = app[..mark];
            var cut = family.LastIndexOf('_');
            return path.StartsWith(family, any) || cut > 0 && path.Contains("\\" + family[..cut] + "_", any) && path.Contains("__" + family[(cut + 1)..] + "\\", any);
        }
        var file = path[(path.LastIndexOf('\\') + 1)..];
        var exe = file.EndsWith(".exe", any) ? file[..^4] : file;
        if (exe.Length == 0) return false;
        if (MediaApps.Find(app).Exe is { } known) return exe.Equals(known, any);
        var own = app[(app.LastIndexOf('\\') + 1)..];
        return exe.Equals(own.EndsWith(".exe", any) ? own[..^4] : own, any);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator;
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection list); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { void GetCount(out int count); void Item(int index, out IMMDevice device); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid id, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object? result); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        void GetAudioSessionControl(nint id, int flags, out nint control);
        void GetSimpleAudioVolume(nint id, int flags, out nint volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator list);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { void GetCount(out int count); [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        void GetState(out int state);
        void GetDisplayName(out nint name);
        void SetDisplayName(nint name, nint context);
        void GetIconPath(out nint path);
        void SetIconPath(nint path, nint context);
        void GetGroupingParam(out Guid group);
        void SetGroupingParam(nint group, nint context);
        void RegisterAudioSessionNotification(nint events);
        void UnregisterAudioSessionNotification(nint events);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid context);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
