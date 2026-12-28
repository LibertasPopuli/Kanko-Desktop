using System.Drawing.Drawing2D; using System.Numerics; using System.Runtime.InteropServices; using Windows.UI.Composition; using Windows.UI.Composition.Desktop; using WinRT;
static class P {
 [STAThread] static void Main(string[] a) {
  Application.EnableVisualStyles();
  var log = new List<string>();
  var back = new Form { FormBorderStyle = 0, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds };
  back.Paint += (_, e) => { for (var y = 0; y < back.Height; y += 24) for (var x = 0; x < back.Width; x += 60) { using var b = new SolidBrush(Color.FromArgb(x * 7 % 256, y * 5 % 256, (x + y) * 3 % 256)); e.Graphics.FillRectangle(b, x, y, 60, 24); e.Graphics.DrawString("Örnek", back.Font, Brushes.White, x, y); } };
  back.Shown += async (_, _) => {
   try {
    var o = new { S = -1, SizeOf = 12 };
    var opt = new Dq { Size = 12, Thread = 2, Apartment = 2 }; log.Add("dq " + CreateDispatcherQueueController(opt, out var ctl).ToString("x"));
    W Make(int i, int ex, string name) { var w = new W(ex) { Bounds = new Rectangle(20 + i % 3 * 330, 20 + i / 3 * 160, 300, 130), Text = name }; w.Show(); return w; }
    var w1 = Make(0, 0x80000, "A"); Accent(w1, 3); Rgn(w1); w1.Layer(110);
    var w2 = Make(1, 0x80000, "B"); Accent(w2, 4); Rgn(w2); w2.Layer(110);
    var w3 = Make(2, 0, "C"); Accent(w3, 4); Rgn(w3);
    var w4 = Make(3, 0, "D"); int v = 3; log.Add("38 " + DwmSetWindowAttribute(w4.Handle, 38, ref v, 4).ToString("x")); v = 2; DwmSetWindowAttribute(w4.Handle, 33, ref v, 4); var m = new M { l = -1, r = -1, t = -1, b = -1 }; DwmExtendFrameIntoClientArea(w4.Handle, ref m);
    foreach (var (i, ex, n) in new[] { (4, 0x200000, "E"), (5, 0x200000 | 0x80000 | 0x20, "F") }) try {
     var w5 = Make(i, ex, n); if ((ex & 0x80000) != 0) SetLayeredWindowAttributes(w5.Handle, 0, 255, 2);
     v = 1; log.Add("17 " + DwmSetWindowAttribute(w5.Handle, 17, ref v, 4).ToString("x"));
     var c = new Compositor(); var iid = new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"); var abi = MarshalInspectable<Compositor>.FromManaged(c);
     Marshal.ThrowExceptionForHR(Marshal.QueryInterface(abi, in iid, out var interop));
     var hr = Target(interop, w5.Handle, out var target); log.Add("hedef " + hr.ToString("x"));
     var t = DesktopWindowTarget.FromAbi(target); var sv = c.CreateSpriteVisual(); sv.Size = new Vector2(300, 130); sv.Brush = c.CreateHostBackdropBrush(); var clip = c.CreateRectangleClip(0, 0, 300, 130); var rr = new Vector2(28); clip.TopLeftRadius = clip.TopRightRadius = clip.BottomLeftRadius = clip.BottomRightRadius = rr; sv.Clip = clip; t.Root = sv; keep.Add(t); keep.Add(c);
     log.Add(n + " altı " + (WindowFromPoint(new Point(w5.Left + 150, w5.Top + 60)) == w5.Handle));
    } catch (Exception x) { log.Add(n + " " + x); }
    await Task.Delay(2500);
   } catch (Exception x) { log.Add(x.ToString()); }
   log.Add("saydamlık " + Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "yok") + " " + Environment.OSVersion);
   File.WriteAllLines(a[0], log); await Task.Delay(6000); Environment.Exit(0);
  };
  Application.Run(back);
 }
 static unsafe int Target(nint i, nint w, out nint t) { nint x; var hr = ((delegate* unmanaged[Stdcall]<nint, nint, int, nint*, int>)(*(void***)i)[3])(i, w, 0, &x); t = x; return hr; }
 static readonly List<object> keep = [];
 static void Rgn(Form f) => SetWindowRgn(f.Handle, CreateRoundRectRgn(0, 0, 301, 131, 56, 56), true);
 static unsafe void Accent(Form f, int s) { var p = new Pol { State = s, Color = 0x01000000 }; var d = new Data { Attr = 19, Ptr = (nint)(&p), Size = sizeof(Pol) }; SetWindowCompositionAttribute(f.Handle, ref d); }
 class W : Form { readonly int _ex; public W(int ex) { _ex = ex; FormBorderStyle = 0; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; BackColor = Color.Black; }
  protected override bool ShowWithoutActivation => true;
  protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= _ex | 0x08000000 | 0x80 | 8; return p; } }
  public void Layer(int alpha) { using var bmp = new Bitmap(300, 130, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; using var gp = new GraphicsPath(); gp.AddArc(0, 0, 56, 56, 180, 90); gp.AddArc(243, 0, 56, 56, 270, 90); gp.AddArc(243, 73, 56, 56, 0, 90); gp.AddArc(0, 73, 56, 56, 90, 90); gp.CloseFigure(); using var b = new SolidBrush(Color.FromArgb(alpha, 28, 37, 69)); g.FillPath(b, gp); g.DrawString(Text, new Font("Segoe UI", 20), Brushes.White, 20, 20); }
   nint sc = GetDC(0), dc = CreateCompatibleDC(sc), h = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, h); var at = Location; var sz = Size; var z = Point.Empty; uint bl = 0x01FF0000; UpdateLayeredWindow(Handle, sc, ref at, ref sz, dc, ref z, 0, ref bl, 2); SelectObject(dc, old); } }
 struct Pol { public int State, Flags; public uint Color; public int An; } struct Data { public int Attr; public nint Ptr; public int Size; } struct M { public int l, r, t, b; } struct Dq { public int Size, Thread, Apartment; }
 [DllImport("coremessaging.dll")] static extern int CreateDispatcherQueueController(Dq o, out nint c);
 [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(nint w, ref Data d); [DllImport("user32.dll")] static extern int SetWindowRgn(nint w, nint r, bool d); [DllImport("gdi32.dll")] static extern nint CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint w, int a, ref int v, int s); [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(nint w, ref M m); [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint w, int k, byte a, int f);
 [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p); [DllImport("user32.dll")] static extern nint GetDC(nint w); [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint d); [DllImport("gdi32.dll")] static extern nint SelectObject(nint d, nint o);
 [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(nint w, nint s, ref Point at, ref Size z, nint dc, ref Point src, int key, ref uint blend, int flags);
}
