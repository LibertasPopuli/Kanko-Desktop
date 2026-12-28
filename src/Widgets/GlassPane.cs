using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace Kanko.Widgets;

/// <summary>
/// Ada ve mini pencerenin hemen altında duran buzlu cam. Bulanıklığı Windows 11'in kendisi çizer (DWMWA_USE_HOSTBACKDROPBRUSH); uygulama ekranı okumaz.
/// Fareyi hiç tutmaz. Windows bulanıklık veremezse düz koyu renk çıkar, köşeler yine yuvarlaktır.
/// </summary>
sealed class GlassPane : NativeWindow, IDisposable
{
    static bool _failed;
    static object? _queue; // iş parçacığında bir tane olmalı ve yaşamalı
    readonly Compositor _compositor;
    readonly DesktopWindowTarget _target;
    readonly SpriteVisual _visual;
    readonly RectangleClip _clip;
    (Point At, Size Size, float Radius) _last;
    bool _shown;

    /// <summary>Windows 10'da ya da bir sorun çıkarsa null döner; o zaman cam düz renkle çizilir.</summary>
    public static GlassPane? Create()
    {
        if (_failed || Environment.OSVersion.Version.Build < 22000) return null;
        var pane = Log.Try("Buzlu cam", (GlassPane?)null, () => new GlassPane());
        _failed = pane is null;
        return pane;
    }

    GlassPane()
    {
        if (_queue is null)
        {
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new QueueOptions { Size = 12, Thread = 2, Apartment = 2 }, out var queue));
            _queue = queue;
        }
        // Alt+Tab'da görünmez, etkinleşmez, fareyi alttaki pencereye geçirir, içeriğini yalnızca Windows'un birleştiricisi çizer.
        CreateHandle(new CreateParams { Caption = "Kanko cam", Style = unchecked((int)0x80000000), ExStyle = 0x00200000 | 0x80000 | 0x20 | 0x08000000 | 0x80 | 0x8, Width = 1, Height = 1 });
        SetLayeredWindowAttributes(Handle, 0, 255, 2);
        var on = 1;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle, 17, ref on, 4));
        _compositor = new Compositor();
        _target = TargetFor(_compositor, Handle);
        _clip = _compositor.CreateRectangleClip();
        _visual = _compositor.CreateSpriteVisual();
        _visual.Brush = _compositor.CreateHostBackdropBrush();
        _visual.Clip = _clip;
        _target.Root = _visual;
    }

    static unsafe DesktopWindowTarget TargetFor(Compositor compositor, nint window)
    {
        var id = new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"); // ICompositorDesktopInterop
        var unknown = MarshalInspectable<Compositor>.FromManaged(compositor);
        nint interop = 0, target = 0;
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in id, out interop));
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, nint, int, nint*, int>)(*(void***)interop)[3])(interop, window, 0, &target));
            return DesktopWindowTarget.FromAbi(target);
        }
        finally { foreach (var p in new[] { target, interop, unknown }) if (p != 0) Marshal.Release(p); }
    }

    /// <summary>Camı owner penceresinin tam altına koyar. strength: 1 tam cam, azaldıkça arkası olduğu gibi görünür.</summary>
    public void Place(nint owner, Point at, Size size, float radius, float strength)
    {
        if (_visual.Opacity != strength) _visual.Opacity = strength;
        if (_last != (at, size, radius))
        {
            _last = (at, size, radius);
            // Kenar, üstteki çizimin yumuşak kenarının altında kalsın.
            (_clip.Left, _clip.Top, _clip.Right, _clip.Bottom) = (1, 1, size.Width - 1, size.Height - 1);
            _clip.TopLeftRadius = _clip.TopRightRadius = _clip.BottomLeftRadius = _clip.BottomRightRadius = new Vector2(Math.Min(radius, size.Height / 2f));
            _visual.Size = new Vector2(size.Width, size.Height);
        }
        SetWindowPos(Handle, owner, at.X, at.Y, size.Width, size.Height, 0x0010 | (_shown ? 0u : 0x0040));
        _shown = true;
    }

    public void Hide()
    {
        if (!_shown) return;
        _shown = false;
        SetWindowPos(Handle, 0, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0080);
    }

    public void Dispose()
    {
        _target.Dispose();
        _compositor.Dispose();
        DestroyHandle();
    }

    struct QueueOptions { public int Size, Thread, Apartment; }
    [DllImport("coremessaging.dll")] static extern int CreateDispatcherQueueController(QueueOptions options, out nint controller);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint w, int key, byte alpha, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint w, nint after, int x, int y, int cx, int cy, uint flags);
}
