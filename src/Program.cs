using System.Text.Json;
using Kanko.Sensors;
using Kanko.Sensors.Battery;
using Velopack;

namespace Kanko;

static class Program
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    [STAThread]
    static int Main(string[] args)
    {
        // Güncelleyici uygulamayı kendi klasöründe başlatır, buradan açılan programlar da o klasörü devralıp
        // sonraki güncellemeyi engeller. Bu yüzden çalışma klasörü baştan başka yere alınır.
        try { Environment.CurrentDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } catch (Exception) { }

        // Yönetici izniyle açılan yardımcı süreç; arayüz ve güncelleme sistemiyle işi yoktur.
        if (args is ["--sensors", var pipe, var features]) return ExtraSensorsHelper.Run(pipe, features);
        if (args is ["--gpu-check", var hang]) return GpuCheck.Child(hang == "hang");
        if (args is ["--firewall"]) return Transfer.Firewall.Run();
        if (args is ["--fps-test", var fpsFile]) return FpsTest(fpsFile);

        // Kurulum ve güncelleme olaylarını Velopack karşılar; her şeyden önce çalışmalı.
        VelopackApp.Build().OnBeforeUninstallFastCallback(_ => Settings.Autostart = false).Run();

        if (args is ["--selftest", var file]) return SelfTest(file);
        var smoke = args is ["--smoke", var png] ? png : null;

        using var single = new Mutex(true, "KankoPCHardware.SingleInstance", out var first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, "KankoPCHardware.Show");
        using var shown = new EventWaitHandle(false, EventResetMode.AutoReset, "KankoPCHardware.Shown");
        L.Lang = smoke is not null ? "tr" : Settings.Load().Language ?? L.Default;
        if (!first)
        {
            AllowSetForegroundWindow(-1);
            shown.Reset();
            show.Set(); // zaten açık olan pencereyi öne getir
            // Açık olan takıldıysa hiçbir şey olmuyormuş gibi görünmesin.
            if (!shown.WaitOne(20_000)) MessageBox.Show(L.T("Kanko zaten açık ama yanıt vermiyor. Bilgisayarı yeniden başlatıp tekrar dene."), "Kanko Desktop", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 0;
        }
        Startup.Begin(smoke is not null ? smoke + ".acilis.txt" : Path.Combine(Settings.DataFolder, "acilis.txt"), Application.ProductVersion.Split('+')[0]);
        ApplicationConfiguration.Initialize();
        // Tepsi kapalıyken gizli başlamak uygulamayı ulaşılmaz yapar.
        var hidden = smoke is not null || args.Contains("--tray") && Settings.Load().Tray;
        Application.Run(new MainForm(hidden, smoke, show, shown));
        return 0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

    /// <summary>Otomatik test: birkaç saniye kare sayar, süreç numarasına göre sonuçları yazar.</summary>
    static int FpsTest(string file)
    {
        try
        {
            using var counter = new FpsCounter();
            Thread.Sleep(6000);
            File.WriteAllLines(file, counter.Read().Select(x => $"{x.Key} {x.Value:0}"));
            return 0;
        }
        catch (Exception e) { File.WriteAllText(file + ".error.txt", e.ToString()); return 1; }
    }

    static void TestLogic()
    {

        // 10 dakikalık oyun: 60-80 °C, sabit 180 W
        GameReport? done = null;
        var t = new GameTracker(null, r => done = r ?? done);
        HashSet<string> on = new(StringComparer.OrdinalIgnoreCase) { "CS2", "explorer" }, off = ["explorer"];
        long now = 1_000_000;
        t.Scan(off, [], now);
        Check(t.Active is null, "oyun yokken oturum açılmamalı");
        t.Scan(on, [], now);
        Check(t.Active == "Counter-Strike 2", "oyun adı");
        for (var i = 0; i <= 600; i++) t.Add(new(40, null, 95, i < 300 ? 60 : 80, 180, 50, 16), now + i * 1000);
        t.Scan(off, [], now + 605_000);
        Check(done is null, "tek kayıp taramada bitmemeli");
        t.Scan(off, [], now + 610_000);
        Check(done is { Seconds: 600, GpuTemp.Max: 80, GpuPower.Average: 180, CpuTemp: null } && Math.Abs(done.GpuWh!.Value - 30) < 0.1, "rapor değerleri");
        t.Scan(["ozel"], ["ozel"], now);
        Check(t.Active == "ozel", "eklenen oyun");
        t.Scan(off, [], now + 5000); t.Scan(off, [], now + 10_000);
        Check(t.Reports.Count == 1, "kısa oturum kaydedilmemeli");

        Check(Math.Abs(FpsCounter.Rate([.. Enumerable.Range(0, 145).Select(i => i * 1000 / 144.0)]) - 144) < 0.01, "FPS hesabı");
        var s = new Sample(0, 0, new(40, 5000, []), new(16L << 30, 32L << 30, 0, 0), [], [new(0, 0, 0, 0, 41, ["C:", "D:"])], [new("C:", "", 95, 100)], [], new([900, 0], [40, 40]), null);
        var cat = Widgets.WidgetData.Catalog(s, KeyValues.From(s), [new("Razer Fare", "mouse", 15, false, true)], i => "Arka");
        var cells = Widgets.WidgetData.Cells(cat, ["fps", "cpuLoad", "cpuTemp", "mem", "memGb", "vol:C:", "diskTemp:0", "fan:0", "bat:Razer Fare", "yok"]);
        Check(string.Join("|", cells.Select(c => c.Label + "=" + string.Join(",", c.Values.Select(v => v.Value + v.Level)))) ==
            "FPS=–0|İşlemci=%400|Bellek=%500,16,0 GB0|C: disk=%951|C: D: sıcaklık=41°0|Arka=900 RPM0|Fare=%151", "gösterge içeriği");

        TestPower(s);
        TestTime();
        TestNotes();
        TestBatteries();
        TestClips();
        TestDocuments();
        TestTransfer().GetAwaiter().GetResult();
        TestShortcut();
        TestHolders();
        var q = Razer.Request(0x80);
        Check(q.Length == 91 && q[89] == (0x02 ^ 0x07 ^ 0x80), "Razer sağlama toplamı");
    }

    /// <summary>Sunucuyu yalnızca bu bilgisayara açıp telefon gibi davranır.</summary>
    static async Task TestTransfer()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kanko-qr-" + Guid.NewGuid().ToString("N"));
        try
        {
            Check(Transfer.TransferServer.SafeName("../a/b\\Şikâyet?.pdf") == "Şikâyet_.pdf" && Transfer.TransferServer.SafeName("con.txt") == "_con.txt" && Transfer.TransferServer.SafeName("x\u202Egpj.exe") == "xgpj.exe" && Transfer.TransferServer.SafeName("..") == "Dosya", "gelen dosya adı");
            Directory.CreateDirectory(folder);
            var source = Path.Combine(folder, "dilekçe ğüş.txt");
            File.WriteAllText(source, "merhaba");
            using var server = new Transfer.TransferServer(new("sınama", System.Net.IPAddress.Loopback, System.Net.IPAddress.Parse("255.0.0.0")), Path.Combine(AppContext.BaseDirectory, "wwwroot"), Path.Combine(folder, "gelen"));
            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone)");
            var old = server.Url;
            server.Renew();
            Check((await http.GetAsync(old)).StatusCode == System.Net.HttpStatusCode.Forbidden, "yenilenen eski kod geçmemeli");
            var used = server.Url;
            var page = await http.GetAsync(used);
            Check(page.IsSuccessStatusCode && server.Url != used && server.Phones.Count == 0, "telefon bağlanmalı, kullanılan kod değişmeli");
            var root = page.RequestMessage!.RequestUri!;
            var joined = 0;
            server.Joined += _ => joined++;
            await http.GetStringAsync(new Uri(root, "list"));
            Check(server.Phones is [{ Kind: "ios", Online: true }] && joined == 1, "sayfası açılan telefon görünmeli");
            var first = server.Phones[0].Id;
            await http.PostAsync(new Uri(root, "pick"), null);
            Check(server.Phones[0].Picking, "dosya seçildiği görünmeli");
            server.Give(first, [source, source.ToUpperInvariant()]);
            Check(server.Phones[0].Files.Count == 1, "aynı dosya bir kez eklenmeli");
            using var list = System.Text.Json.JsonDocument.Parse(await http.GetStringAsync(new Uri(root, "list")));
            Check(await http.GetStringAsync(new Uri(root, "f/" + list.RootElement.GetProperty("files")[0].GetProperty("id").GetString())) == "merhaba" && server.Phones[0].Files[0].Sent, "telefona indirme");
            // İkinci telefon ayrı bir bağlantıdır: ötekinin dosyasını ne görür ne indirir, bağlantısı tek başına biter.
            var handler = new HttpClientHandler();
            using (var other = new HttpClient(handler))
            {
                var second = (await other.GetAsync(server.Url)).RequestMessage!.RequestUri!;
                Check(!(await other.GetStringAsync(new Uri(second, "list"))).Contains("dilek") && server.Phones.Count == 2 && joined == 2, "ikinci telefon ayrı olmalı");
                Check((await other.GetAsync(new Uri(second, "f/" + server.Phones[0].Files[0].Id))).StatusCode == System.Net.HttpStatusCode.NotFound, "başkasının dosyası inmemeli");
                var own = Path.Combine(folder, "ikinci.txt");
                File.WriteAllText(own, "ikinci");
                server.Give(server.Phones[1].Id, [own]);
                Check((await other.GetStringAsync(new Uri(second, "list"))).Contains("ikinci.txt") && !(await http.GetStringAsync(new Uri(root, "list"))).Contains("ikinci.txt"), "dosya yalnızca seçilen telefona gitmeli");
                Check((await other.GetAsync(server.Url)).RequestMessage!.RequestUri == second && server.Phones.Count == 2, "yeniden okutan telefon aynı bağlantıda kalmalı");
                using var live = new System.Net.Sockets.TcpClient();
                await live.ConnectAsync(root.Host, root.Port);
                await live.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes($"POST {second.AbsolutePath}up?id=z&name=z.jpg HTTP/1.1\r\nContent-Length: 900\r\n\r\nyarim"));
                for (var i = 0; i < 50 && server.Jobs.Count == 0; i++) await Task.Delay(50);
                Check(server.Jobs is [{ } running] && running.Phone == server.Phones[1].Id, "aktarımın telefonu");
                server.End(server.Phones[1].Id);
                for (var i = 0; i < 50 && server.Jobs.Count > 0; i++) await Task.Delay(50);
                Check(server.Jobs.Count == 0 && server.Phones.Count == 1 && (await other.GetAsync(new Uri(second, "list"))).StatusCode == System.Net.HttpStatusCode.Forbidden && (await http.GetAsync(new Uri(root, "list"))).IsSuccessStatusCode, "bilgisayar tek bağlantıyı kapatabilmeli");
                second = (await other.GetAsync(server.Url)).RequestMessage!.RequestUri!;
                await other.GetStringAsync(new Uri(second, "list"));
                Check(server.Phones is [_, { Files.Count: 0 }], "yeniden bağlanan telefon boş listeyle başlamalı");
                Check((await other.PostAsync(new Uri(second, "bye"), null)).IsSuccessStatusCode && server.Phones.Count == 1 && (await other.GetAsync(new Uri(second, "list"))).StatusCode == System.Net.HttpStatusCode.Forbidden, "telefon bağlantıyı kapatabilmeli");
            }
            for (var i = 0; i < 2; i++) await http.PostAsync(new Uri(root, "up?name=" + Uri.EscapeDataString("fotoğraf.jpg")), new ByteArrayContent([1, 2, 3]));
            Check(string.Join("|", Directory.GetFiles(Path.Combine(folder, "gelen")).Select(Path.GetFileName).Order()) == "fotoğraf (2).jpg|fotoğraf.jpg", "telefondan gelen dosyalar");
            // Kopan aktarım yarım dosya bırakmamalı, aynı dosya yeniden gelince tek kez kaydedilmeli.
            using (var cut = new System.Net.Sockets.TcpClient())
            {
                await cut.ConnectAsync(root.Host, root.Port);
                await cut.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes($"POST {root.AbsolutePath}up?id=k1&name=k.jpg HTTP/1.1\r\nContent-Length: 900\r\n\r\nyarim"));
                for (var i = 0; i < 50 && server.Jobs.Count == 0; i++) await Task.Delay(50);
                Check(await http.GetStringAsync(new Uri(root, "have?id=k1")) == "false", "yarım dosya kaydedilmiş sayılmamalı");
                Check((await http.PostAsync(new Uri(root, "up?id=k1&name=k.jpg"), new ByteArrayContent([1, 2]))).IsSuccessStatusCode, "kopan dosya yeniden gönderilebilmeli");
                for (var i = 0; i < 50 && server.Jobs.Count > 0; i++) await Task.Delay(50);
                Check(server.Jobs.Count == 0 && await http.GetStringAsync(new Uri(root, "have?id=k1")) == "true" && Directory.GetFiles(Path.Combine(folder, "gelen")).Length == 3, "kopan aktarım toparlanmalı");
            }
            Check((await http.GetAsync(new Uri(root, "a/../app.js"))).StatusCode != System.Net.HttpStatusCode.OK && (await http.GetAsync(new Uri(root, "f/yok"))).StatusCode == System.Net.HttpStatusCode.NotFound, "başka dosyaya ulaşılmamalı");
        }
        finally { Log.Try("Sınama klasörü", 0, () => { Directory.Delete(folder, true); return 0; }); }
    }

    /// <summary>Takılan ekran kartı denemesi süresinde bırakılmalı, ikinciden sonra bir daha denenmemeli, geride süreç kalmamalı.</summary>
    static void TestGpuCheck()
    {
        var file = Path.Combine(Path.GetTempPath(), "kanko-okuma-" + Guid.NewGuid().ToString("N") + ".json");
        (bool Fine, int Runs, bool Skipped) Go(bool hang)
        {
            var c = new GpuCheck(file, hang ? 3 : 60, hang);
            var fine = c.Run();
            return (fine, c.Runs, c.Skipped.Contains("gpu"));
        }
        try
        {
            Check(Go(true) is (false, 1, true), "takılan ekran kartı bırakılmalı");
            Check(Go(true) is (false, 1, true), "bir kez takılan ekran kartı yeniden denenmeli");
            Check(Go(false) is (false, 0, true), "iki kez takılan ekran kartı bir daha denenmemeli");
            File.Delete(file);
            Check(Go(true) is (false, 1, true) && Go(false) is (true, 1, false), "sonradan çalışan ekran kartı okunmalı");
            Check(Go(false) is (true, 0, false), "çalışan ekran kartı her açılışta denenmemeli");
            new GpuCheck(file).Opening(true); // uygulama tam burada dondu
            Check(Go(false) is (false, 0, true), "uygulamayı donduran ekran kartı sonraki açılışta atlanmalı");
            File.Delete(file);
            var closing = new GpuCheck(file, 30, true);
            var run = Task.Run(closing.Run);
            Thread.Sleep(1500);
            closing.Stop();
            Check(run.Wait(4000) && !run.Result, "uygulama kapanınca deneme de bitmeli");
            var left = System.Diagnostics.Process.GetProcessesByName("KankoPCHardware").Length;
            Check(left == 1, $"deneme süreci geride kalmamalı ({left})");
        }
        finally { File.Delete(file); }
    }

    /// <summary>Bir programın çalışma klasörü olan yer taşınamaz; o program adıyla bulunmalı.</summary>
    static void TestHolders()
    {
        Check(!Environment.CurrentDirectory.TrimEnd('\\').Equals(AppContext.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase), "çalışma klasörü uygulamanınki olmamalı");
        var folder = Path.Combine(Path.GetTempPath(), "kanko-tutan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "alt"));
        System.Diagnostics.Process Hold(string where) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { WorkingDirectory = where, CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Check(Holders.Names(folder).Count == 0, "boş klasörü tutan olmamalı");
            foreach (var where in new[] { folder, Path.Combine(folder, "alt") })
            {
                using var p = Hold(where);
                Thread.Sleep(500);
                var found = Holders.Find(folder).Contains(p.Id);
                var blocked = false;
                try { Directory.Move(folder, folder + "x"); Directory.Move(folder + "x", folder); } catch (IOException) { blocked = true; }
                p.Kill(); p.WaitForExit();
                Check(blocked, "tutulan klasör taşınamamalı");
                Check(found, "klasörü tutan program bulunmalı");
                Thread.Sleep(300);
                Check(!Holders.Find(folder).Contains(p.Id), "kapanan program listede kalmamalı");
            }
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }

    static void TestShortcut()
    {
        var link = Path.Combine(Path.GetTempPath(), "Kanko deneme.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic made = shell.CreateShortcut(link);
        made.TargetPath = Environment.ProcessPath; made.Arguments = "--x"; made.IconLocation = Environment.ProcessPath + ",0"; made.Save();
        var icon = Path.Combine(AppContext.BaseDirectory, "kanko-desktop.ico");
        Check(File.Exists(icon) && !ShellIcon.Point(link, @"C:\baska.exe", icon) && ShellIcon.Point(link, Environment.ProcessPath!, icon) && !ShellIcon.Point(link, Environment.ProcessPath!, icon), "kısayol simgesi");
        dynamic now = shell.CreateShortcut(link);
        Check(((string)now.IconLocation).StartsWith(icon, StringComparison.OrdinalIgnoreCase) && (string)now.Arguments == "--x", "kısayolun kalanı değişmemeli");
        File.Delete(link);
    }

    static void TestClips()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kanko-pano-" + Guid.NewGuid().ToString("N"));
        try
        {
            string pinned, picture;
            using (var c = new Clip.ClipStore(folder, () => { }))
            {
                c.AddText("Müvekkil MÜŞTEKİ Ilgın'da"); c.AddText("https://uyap.gov.tr/a"); c.AddText("  "); c.AddText("Müvekkil MÜŞTEKİ Ilgın'da");
                Check(c.Items.Count == 2 && c.Items[0].Kind == "text" && c.Items[1] is { Kind: "link", Label: "uyap.gov.tr/a" }, "pano yinelenen kayıt");
                Check(c.Find("musteki ilgin").Count == 1 && c.Find("UYAP").Count == 1 && c.Find("yok").Count == 0, "pano araması");
                using var bmp = new Bitmap(800, 400);
                c.AddPicture(Clip.ClipStore.Encode(bmp));
                picture = Directory.GetFiles(folder, "*.img").Single();
                pinned = c.Items[1].Id;
                c.Pin(pinned, true);
            }
            var raw = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(folder, "items.dat")));
            Check(!raw.Contains("vekkil") && !raw.Contains("uyap"), "pano şifreli olmalı");
            using (var c = new Clip.ClipStore(folder, () => { }))
            {
                Check(c.Items.Count == 3 && c.Pinned.Single().Text.StartsWith("Müvekkil") && c.Items[0] is { Width: 800, Label: "Resim 800×400" } && c.Thumbnail(c.Items[0])?.Width == 360, "pano yeniden açılış");
                Thread.Sleep(20);
                c.Expire(0);
                Check(c.Items.Count == 1 && c.Items[0].Id == pinned, "pano süresi");
            }
            Check(!File.Exists(picture), "silinen resim diskte kalmamalı");
            using (var c = new Clip.ClipStore(folder, () => { }))
            {
                for (var i = 0; i < 320; i++) c.AddText("kayıt " + i);
                Check(c.Recent.Count() == 300 && c.Pinned.Count() == 1 && c.Items[0].Text == "kayıt 319", "pano sınırı");
            }
        }
        finally { Log.Try("Sınama klasörü", 0, () => { Directory.Delete(folder, true); return 0; }); }

        Check(Settings.Parse("{}").SeenVersion == "1.4.0" && Settings.Parse("{\"clipPageAdded\":false}").SeenVersion == "1.5.0" && Settings.Parse("{\"clipPageAdded\":true,\"convertPageAdded\":true}").SeenVersion == "1.6.0"
            && Settings.Parse(System.Text.Json.JsonSerializer.Serialize(new Settings { SeenVersion = "1.7.0" }, Json)) is { SeenVersion: "1.7.0", FirstRun: false }, "önceki sürümün anlaşılması");
        // Güncelleme: 1.9'un ayar dosyasındaki hiçbir değer değişmemeli, sayfa eklenmemeli.
        const string old = """{"tray":true,"mini":true,"report":false,"battery":true,"trayHintShown":true,"firstRun":false,"seenVersion":"1.9.0","miniX":5,"miniY":7,"games":["oyun"],"miniItems":["cpuLoad","clip"],"island":true,"islandSmall":[],"islandBig":["mem"],"pages":[{"id":"genel","name":"Benim","items":["fps"]}],"lastPage":"genel","clip":true,"clipPaused":true,"clipPageAdded":false,"convertPageAdded":false,"sendPageAdded":false,"transferNet":"Wi-Fi","convertFolder":"D:\\Belge","convertMb":3.5,"clipDays":30,"islandHide":true,"islandHideFullscreen":false,"islandScreen":"x","fanNames":{"0":"Alt"}}""";
        var kept = Settings.Parse(old).Upgrade();
        using (System.Text.Json.JsonDocument was = System.Text.Json.JsonDocument.Parse(old), now = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(kept, Json)))
            foreach (var p in was.RootElement.EnumerateObject().Where(p => !p.Name.EndsWith("PageAdded")))
                Check(now.RootElement.TryGetProperty(p.Name, out var v) && System.Text.Json.JsonElement.DeepEquals(v, p.Value), "güncelleme ayarı değiştirmemeli: " + p.Name);
        Check(kept is { NotifyCorner: true, NotifyIsland: false, NotifyMini: false, NotifySound: false } && Settings.Parse("{\"tray\":false}").Upgrade().NotifyCorner == false, "güncelleme sonrası bildirimler eskisi gibi gelmeli");
        Check(kept.MiniPages is [{ Id: "mini", Name: "Genel", Items: ["cpuLoad", "clip"] }], "mini pencere güncellemeden sonra aynı kalmalı");
        // İlk kurulum: her şey kapalı ve boş.
        var fresh = Settings.Fresh().Upgrade();
        Check(fresh is { NotifyCorner: false, NotifyIsland: false, NotifyMini: false, NotifySound: false, FirstRun: true, Tray: false, Mini: false, Island: false, Report: false, Battery: false, Clip: false, IslandSmall: [], Pages: [{ Items: [] }], MiniPages: [{ Items: [] }], WantsFps: false }, "ilk kurulumda her şey kapalı olmalı");

        Check(fresh.Language is null && Settings.Parse("{}").Upgrade().Language == "tr" && Settings.Parse(System.Text.Json.JsonSerializer.Serialize(new Settings { Language = "en" }, Json)).Upgrade().Language == "en", "dil: yeni kurulumda sorulmalı, eski kullanıcı Türkçe kalmalı, seçim korunmalı");

        var s = new Settings { IslandBig = ["mem", "fps"], Island = true, Pages = [] }.Upgrade();
        Check(s.Pages is [{ Name: "Genel", Items: ["mem", "fps"] }] && s.WantsFps, "eski ada ayarı ilk sayfaya taşınmalı");
        s.AddMiniPage("Medya", "media");
        s.RenamePage("mini", "Sayılar"); s.SetPageItems("mini", _ => ["mem"]); s.MovePage("mini", 1);
        Check(s.MiniPages is [{ Name: "Medya" }, { Name: "Sayılar", Items: ["mem"] }] && s.Pages[0].Name == "Genel", "mini pencere sayfaları adadan ayrı olmalı");
        s.RemovePage(s.MiniPages[0].Id); s.RemovePage("mini");
        Check(s.Upgrade().MiniPages.Count == 1, "mini pencerenin son sayfası silinmemeli");
        const string volume = @"{0.0.0.00000000}.{a}|\Device\HarddiskVolume3\";
        Check(Media.AppVolume.Matches("Spotify.exe", volume + @"Users\a\Spotify\Spotify.exe%b{0}") && Media.AppVolume.Matches("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", volume + @"Program Files\WindowsApps\SpotifyAB.SpotifyMusic_1.2.3.0_x64__zpdnekdrzrea0\Spotify.exe%b{0}")
            && Media.AppVolume.Matches("Chrome", volume + @"Google\chrome.exe%b{0}") && Media.AppVolume.Matches("308046B0AF4A39CB", volume + @"Mozilla Firefox\firefox.exe%b{0}") && Media.AppVolume.Matches("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "{a}|Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic%b{0}")
            && Media.AppVolume.Matches("mpc-hc64.exe", volume + @"MPC\mpc-hc64.exe%b{0}") && !Media.AppVolume.Matches("Chrome", volume + @"Steam\cs2.exe%b{0}") && !Media.AppVolume.Matches("MSEdge", volume + @"x\msedgewebview2.exe%b{0}"), "ses oturumunun uygulamayla eşleşmesi");
        s.AddPage("Pano", "clip"); s.MovePage(s.Pages[1].Id, -1); s.RenamePage("genel", "  Oyun  ");
        Check(string.Join(",", s.Pages.Select(p => p.Name)) == "Pano,Oyun", "ada sayfaları");
        s.RemovePage(s.Pages[0].Id); s.RemovePage("genel");
        Check(s.Pages.Count == 1, "son sayfa silinmemeli");
    }

    /// <summary>Pili olan bilgisayarın Windows yanıtları: pilde, şarjda, sınırlı şarjda, değerler bilinmezken ve pil yokken.</summary>
    static void TestPower(Sample s)
    {
        static PcBattery.PowerStatus St(byte ac, byte flag, byte percent, int seconds) => new() { Ac = ac, Flag = flag, Percent = percent, Seconds = seconds };
        static PcBattery.BatteryState Bat(int rate, uint max = 50000) => new() { Present = 1, MaxCapacity = max, Rate = rate };
        Check(System.Runtime.InteropServices.Marshal.SizeOf<PcBattery.PowerStatus>() == 12 && System.Runtime.InteropServices.Marshal.SizeOf<PcBattery.BatteryState>() == 32, "pil yapılarının boyu");
        Check(PcBattery.From(St(0, 1, 72, 12030), Bat(-14600)) == new PowerSample(72, false, false, 200, 14.6), "pilden çalışma");
        Check(PcBattery.From(St(1, 8, 58, -1), Bat(45200)) == new PowerSample(58, true, true, null, 45.2), "şarj olma");
        Check(PcBattery.From(St(1, 0, 80, -1), Bat(0)) == new PowerSample(80, true, false, null, null), "prizde bekleme");
        Check(PcBattery.From(St(0, 0, 255, -1), Bat(int.MinValue)) == new PowerSample(null, false, false, null, null) && PcBattery.From(St(0, 0, 50, -1), Bat(-900, 100))!.Watts is null && PcBattery.From(St(0, 0, 50, -1), null)!.Watts is null, "bilinmeyen pil değerleri");
        Check(PcBattery.From(St(1, 128, 255, -1), null) is null && PcBattery.From(St(255, 255, 255, -1), null) is null, "pil yokken gösterilmemeli");
        string Show(PowerSample? p) => string.Join(",", Widgets.WidgetData.Cells(Widgets.WidgetData.Catalog(s with { Power = p }, KeyValues.From(s), [], i => ""), ["pcBat", "pcBatTime"]).SelectMany(c => c.Values).Select(v => v.Value + "/" + v.Level));
        Check(Show(new(72, false, false, 200, null)) == "%72/0,3 sa 20 dk/0" && Show(new(58, true, true, null, null)) == "%58 şarjda/0" && Show(new(9, false, false, 12, null)) == "%9/2,12 dk/2" && Show(null) == "", "pilin göstergedeki hâli");
        var here = PcBattery.Read(); // gerçek Windows çağrıları hata vermemeli
        Check(here is null || here.Percent is null or >= 0 and <= 100, "bu bilgisayarın pili");
    }

    static void Check(bool ok, string what) { if (!ok) throw new Exception("Sınama başarısız: " + what); }

    /// <summary>Elimizde olmayan cihazların yerine, belgelenmiş yanıtlarını veren sahte cihazlar koyar.</summary>
    sealed class FakeLink(Func<byte[], byte[]?> answer) : ILink
    {
        readonly Queue<byte[]> _replies = new([[1, 2, 3, 4, 5, 6, 7, 8]]); // araya giren ilgisiz rapor
        public void Send(byte[] report) { if (answer(report) is { } r) { Array.Resize(ref r, Math.Max(r.Length, 20)); _replies.Enqueue(r); } }
        public byte[]? Receive(int milliseconds) { if (_replies.TryDequeue(out var r)) return r; Thread.Sleep(5); return null; }
        public byte[]? GetFeature(byte id, int length) => answer([id]);
        public bool SetFeature(byte[] report) { Send(report); return true; }
    }

    /// <summary>Otomatik testlerde kullanılan küçük dilekçe.</summary>
    public static Documents.Doc SampleDoc()
    {
        using var bmp = new Bitmap(200, 100);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.SteelBlue);
        using var png = new MemoryStream();
        bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
        var table = new Documents.Table { Columns = [1, 2] };
        table.Rows.Add(new() { Cells = [new() { Down = 2, Paras = [new() { Runs = [new("Birleşik")] }] }, new() { Paras = [new() { Runs = [new("Üst")] }] }] });
        table.Rows.Add(new() { Cells = [new() { Paras = [new() { Runs = [new("Alt")] }] }] });
        table.FillMerged();
        return new()
        {
            PageNumbers = true, Header = [new() { Runs = [new("Örnek Büro")] }],
            Body = [new Documents.Para { Align = Documents.Align.Center, Runs = [new("ÖRNEK MAHKEMESİ'NE") { Bold = true, Size = 14 }] }, new Documents.Para { Runs = [new("DAVACI\t: ğüşıöç İĞÜŞÖÇ") { Underline = true }] },
                new Documents.Para { Align = Documents.Align.Justify, First = 35, Runs = [new(string.Concat(Enumerable.Repeat("Sözleşme uyarınca bedel ödenmemiştir. ", 12)).Trim())] }, table,
                new Documents.Para { Runs = [new("") { Image = new(png.ToArray(), 150, 75) }] }, new Documents.PageBreak(), new Documents.Para { Runs = [new("İkinci sayfa")] }],
        };
    }

    static void TestDocuments()
    {
        string Text(Documents.Doc d) => string.Join("|", d.Text().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        var original = Text(SampleDoc());
        Check(original.Contains("ÖRNEK MAHKEMESİ'NE") && original.Contains("Birleşik") && original.Contains("İkinci sayfa"), "örnek belge");
        var udf = Documents.Udf.Read(Documents.Udf.Write(SampleDoc()));
        Check(Text(udf) == original && udf.PageNumbers && udf.Body.OfType<Documents.PageBreak>().Count() == 1, "UDF gidiş dönüş: " + Text(udf));
        Check(((Documents.Para)udf.Body[0]) is { Align: Documents.Align.Center } p && p.Runs[0] is { Bold: true, Size: 14 } && udf.Body.OfType<Documents.Para>().Any(x => x.Runs.Any(r => r.Image is not null)), "UDF biçimi");
        var docx = Documents.Docx.Read(Documents.Docx.Write(SampleDoc()));
        Check(Text(docx) == original && docx.PageNumbers && docx.Header.Count == 1 && docx.Body.OfType<Documents.Table>().Single().Rows[1].Cells[0].Continued, "Word gidiş dönüş: " + Text(docx));

        using var noise = new Bitmap(1600, 1200);
        var random = new Random(1);
        for (var y = 0; y < 1200; y += 4) for (var x = 0; x < 1600; x += 4) noise.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
        using var s = new MemoryStream();
        noise.Save(s, System.Drawing.Imaging.ImageFormat.Png);
        var png = s.ToArray();
        foreach (var t in (string[])["jpg", "webp", "tiff"]) Check(Documents.Images.To(Documents.Images.To(png, t)[0], "png").Count == 1, "resim " + t);
        Check(Documents.Images.Shrink(png, 100_000) is { Length: > 1000 and <= 100_000 }, "resim küçültme");
        var one = Documents.Pdf.FromImage(png);
        var two = Documents.Pdf.Merge([one, one]);
        var count = 0;
        Documents.Pdf.ToImages(two, false, (_, n, data) => { count++; using var i = Image.FromStream(new MemoryStream(data)); Check(n == 2 && i.Width > i.Height && i.Width > 1000, "PDF sayfası resmi"); });
        Check(count == 2, "PDF birleştirme");
        var big = Documents.Pdf.FromImage(Documents.Images.To(png, "jpg")[0]);
        Check(Documents.Pdf.Shrink(big, big.Length / 3) is { Reached: true }, "PDF küçültme");
        try { Documents.Pdf.Read(two); Check(false, "taranmış PDF"); } catch (Documents.ConvertException) { }
        try { Documents.Udf.Read([1, 2, 3]); Check(false, "bozuk UDF"); } catch (Documents.ConvertException) { }
        Check(string.Join(",", Documents.Converter.Targets(["a.pdf", "b.PDF"]).Select(t => t.Id)) == "docx,udf,txt,jpg,png" && Documents.Converter.Targets(["a.docx", "b.jpg"]).Select(t => t.Id).SequenceEqual(["pdf"]) && Documents.Converter.Targets(["a.exe"]).Count == 0, "dönüşüm seçenekleri");
        string Own(params string[] f) => Documents.Converter.ToolsFor(f) is { } t ? $"{t.Name}/{t.Kind}/{string.Join(",", t.Quick.Select(q => q.Id))}" : "yok";
        Check((Own("a.pdf"), Own("a.pdf", "b.PDF"), Own("a.jpg", "b.JPEG"), Own("a.jpg", "b.png"), Own("a.tif"), Own("a.udf"), Own("a.docx", "b.udf"), Own("a.txt"), Own("a.txt", "b.pdf"))
            == ("PDF işlemleri/pdf/shrink", "PDF işlemleri/pdf/merge,shrink", "JPG işlemleri/image/merge,shrink", "Resim işlemleri/image/merge,shrink", "TIFF işlemleri/tiff/", "UDF işlemleri/doc/", "Belge işlemleri/doc/merge", "yok", "Dosya işlemleri/mixed/merge"), "dosyaya özel işlemler");
        TestTools(png).GetAwaiter().GetResult();
    }

    /// <summary>Dosyaya özel işlemler: gerçek dosyalarla, sonuç yeniden açılarak denetlenir.</summary>
    static async Task TestTools(byte[] png)
    {
        var temp = Directory.CreateTempSubdirectory("kanko-test-");
        try
        {
            string At(string name, byte[] data) { var p = Path.Combine(temp.FullName, name); File.WriteAllBytes(p, data); return p; }
            // Genişliği 101, 102, 103 olan üç sayfa; ilk sayfadan ikinciye bağlantı ve ortak kaynak listesi var.
            static byte[] Pages(params int[] widths)
            {
                using var d = new PdfSharp.Pdf.PdfDocument();
                foreach (var w in widths) { var p = d.AddPage(); p.Width = PdfSharp.Drawing.XUnit.FromPoint(w * 3); p.Height = PdfSharp.Drawing.XUnit.FromPoint(500); }
                if (widths.Length > 1) d.Pages[0].AddDocumentLink(new PdfSharp.Pdf.PdfRectangle(new PdfSharp.Drawing.XRect(5, 5, 50, 50)), 2);
                return Documents.Pdf.Save(d);
            }
            static (string Pages, int Objects) Look(byte[] file)
            {
                using var d = Documents.Pdf.Open(file, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                return (string.Join(" ", d.Pages.Cast<PdfSharp.Pdf.PdfPage>().Select(p => $"{Math.Round(p.MediaBox.Width / 3)}:{p.Rotate}")), d.Internals.GetAllObjects().OfType<PdfSharp.Pdf.PdfDictionary>().Count(o => o.Elements.GetName("/Type") == "/Page"));
            }
            string a = At("a.pdf", Pages(101, 102, 103)), b = At("b.pdf", Pages(104));
            var converter = new Documents.Converter(_ => throw new InvalidOperationException());
            async Task<List<Documents.Result>> Run(string[] files, Documents.ToolJob job, double mb = 5) => await converter.Tool(files, job, Path.Combine(temp.FullName, "sonuç"), mb, _ => { });
            static byte[] Out(Documents.Result r) => File.ReadAllBytes(r.Output ?? throw new Exception("işlem: " + r.Error));
            static List<Documents.PageRef> P(params (int, int, int)[] p) => [.. p.Select(x => new Documents.PageRef(x.Item1, x.Item2, x.Item3))];

            Check(Look(Out((await Run([a], new("pdf", P((0, 2, 0), (0, 0, 90)))))[0])) == ("103:0 101:90", 2), "sayfa sıralama, döndürme ve silme; silinen sayfa dosyada kalmamalı");
            Check(Look(Out((await Run([a], new("pdf", P((0, 0, 0), (0, 1, 270), (0, 2, 0)))))[0])) == ("101:0 102:270 103:0", 3), "yalnızca döndürme");
            var joined = (await Run([a, b], new("pdf", P((1, 0, 0), (0, 0, 0), (0, 1, 0)), Number: true, Stamp: "Ek-1")))[0];
            Check(Look(Out(joined)).Pages == "104:0 101:0 102:0", "sayfa düzenleyerek birleştirme");
            using (var text = UglyToad.PdfPig.PdfDocument.Open(Out(joined)))
                Check(string.Join("|", text.GetPages().Select(p => p.Text.Replace(" ", ""))) == "Ek-11/3|Ek-22/3|3/3", "damga ve numara: " + string.Join("|", text.GetPages().Select(p => p.Text)));
            var split = (await Run([a], new("split", P((0, 0, 0), (0, 1, 0), (0, 2, 0)), Every: 2)))[0];
            Check(Directory.GetFiles(split.Output!).Order().Select(f => Look(File.ReadAllBytes(f)).Pages).SequenceEqual(["101:0 102:0", "103:0"]), "PDF bölme");
            Check((await Run([a, b], new("each", P((0, 0, 0), (1, 0, 180))))).Select(r => Look(Out(r)).Pages).SequenceEqual(["101:0", "104:180"]), "ayrı ayrı kaydetme");

            var closed = At("kilitli.pdf", Out((await Run([a], new("pdf", P((0, 0, 0), (0, 1, 0), (0, 2, 0)), Password: "gizli")))[0]));
            Check((await Run([closed], new("pdf", P((0, 0, 0)))))[0].Error == Documents.Pdf.Locked && !await converter.Unlock(closed, "yanlış") && await converter.Unlock(closed, "gizli"), "PDF şifresi");
            Check(Look(Out((await Run([closed], new("pdf", P((0, 0, 0), (0, 1, 0)))))[0])).Pages == "101:0 102:0", "şifresi yazılan PDF");
            var thumbs = 0;
            await converter.Thumbs(closed, (i, n, jpg) => { using var t = Image.FromStream(new MemoryStream(jpg)); if (n == 3 && Math.Max(t.Width, t.Height) is >= 238 and <= 241) thumbs++; return i < 1; });
            Check(thumbs == 2, "küçük resimler");

            // Konum bilgisi olan fotoğraf
            byte[] photo;
            using (var i = new ImageMagick.MagickImage(png))
            {
                i.Resize(400, 300);
                var exif = new ImageMagick.ExifProfile();
                exif.SetValue(ImageMagick.ExifTag.GPSLatitudeRef, "N");
                exif.SetValue(ImageMagick.ExifTag.Make, "KankoFoto");
                i.SetProfile(exif);
                photo = i.ToByteArray(ImageMagick.MagickFormat.Jpeg);
            }
            string j = At("foto.jpg", photo), k = At("resim.png", png);
            (uint, uint, bool) Photo(byte[] x) { using var i = new ImageMagick.MagickImage(x); return (i.Width, i.Height, i.GetExifProfile() is not null || x.AsSpan().IndexOf("KankoFoto"u8) >= 0); }
            Check(Photo(photo) == (400, 300, true) && Photo(Out((await Run([j], new("each", P((0, 0, 90)), Strip: true)))[0])) == (300, 400, false) && Photo(Out((await Run([j], new("each", P((0, 0, 0)))))[0])) == (400, 300, true), "resim döndürme ve konum silme");
            var sheet = Out((await Run([j], new("each", P((0, 0, 0)), Strip: true)))[0]);
            Check(!Photo(sheet).Item3, "yalnızca konum silme");
            Check(Out((await Run([k], new("each", P((0, 0, 0)), Shrink: true), 0.1))[0]).Length <= 104_858, "resim işlemi küçültme");
            var tiff = At("çok.tiff", Out((await Run([j, k], new("tiff", P((1, 0, 0), (0, 0, 0)))))[0]));
            using (var all = Documents.Images.Open(File.ReadAllBytes(tiff))) Check(all.Count == 2 && all[0].Width == 1600 && all[1].Width == 400, "tek TIFF");
            var parts = (await Run([tiff], new("jpg", P((0, 1, 0), (0, 0, 0)))))[0];
            Check(Directory.GetFiles(parts.Output!, "*.jpg").Order().Select(f => Photo(File.ReadAllBytes(f)).Item1).SequenceEqual([400u, 1600u]), "TIFF sayfalarını ayırma");
            using (var pdf = Documents.Pdf.Open(Out((await Run([j, k], new("pdf", P((0, 0, 90), (1, 0, 0)), Strip: true)))[0]), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import)) Check(pdf.PageCount == 2 && pdf.Pages[0].Height > pdf.Pages[0].Width, "resimlerden PDF");

            string u = At("bir.udf", Documents.Udf.Write(SampleDoc())), w = At("iki.docx", Documents.Docx.Write(SampleDoc()));
            Check(Documents.Udf.Read(Out((await Run([u, w], new("join")))[0])).Text().Split("İkinci sayfa").Length == 3 && Documents.Docx.Read(Out((await Run([w, u], new("join")))[0])).Text().Split("İkinci sayfa").Length == 3, "belge birleştirme");
            Check((await Run([u, w], new("images"))).All(r => r.Error is null && (File.Exists(r.Output) || Directory.EnumerateFiles(r.Output!).Any())), "belgeden resim çıkarma");
        }
        finally { temp.Delete(true); }
    }

    static void TestNotes()
    {
        var folder = Directory.CreateTempSubdirectory("kanko-test-");
        try
        {
            var file = Path.Combine(folder.FullName, "n.dat");
            var changes = 0;
            NoteDesk d = new(file, () => changes++);
            d.Save("a", "  \n"); d.Save("a", new string('x', NoteDesk.MaxLength + 1)); d.Save("", "x");
            Check(d.Items.Count == 0 && changes == 0, "boş ya da çok uzun not eklenmemeli");
            d.Save("a", "\n Müvekkil: görüşme \r\nsaat 10:30\n\nson"); Thread.Sleep(5);
            d.Save("b", "ikinci"); d.Save("b", "ikinci");
            Check(changes == 2 && d.Items[0].Id == "b" && d.Items[1] is { Title: "Müvekkil: görüşme", Body: "saat 10:30\n\nson" } && d.Items[0].Body == "", "not başlığı ve sırası");
            d.Pin("a", true); d.Save("b", "");
            Check(d.Items[0].Id == "a" && d.Items[1] is { Text: "", Title: "Boş not" }, "sabitleme ve boşaltılan not");
            Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("vekkil"), "notlar şifreli olmalı");
            d = new(file, () => { });
            Check(d.Items.Count == 2 && d.Items[0] is { Pinned: true, Text: "\n Müvekkil: görüşme \r\nsaat 10:30\n\nson" }, "notlar yeniden açılmalı");
            d.Remove("a");
            Check(new NoteDesk(file, () => { }).Items is [{ Id: "b" }], "not silme");
            File.WriteAllText(file, "bozuk");
            Check(new NoteDesk(file, () => { }).Items.Count == 0 && File.Exists(file + ".bozuk"), "bozuk not dosyası yedeklenmeli");
        }
        finally { folder.Delete(true); }
        Check(Settings.Parse("{}").Upgrade() is { MiniSize: 100, IslandSize: 100, IslandPlace: "top", Window: null, Scene: "mountain", Theme: "normal" }, "boyut ve yer güncellemede değişmemeli");
        Rectangle main = new(0, 0, 1920, 1040), second = new(-1920, 0, 1920, 1080);
        Check(new WindowPlace(-1700, 50, 1300, 800, false) is var there && there.Fit([main, second]) == new Rectangle(-1700, 50, 1300, 800) && there.Fit([main]) == new Rectangle(310, 120, 1300, 800), "pencere: monitör çıkarılınca ana ekrana gelmeli");
        Check(new WindowPlace(5000, 50, 3000, 2000, true).Fit([main]) == main && new WindowPlace(-7, 0, 974, 1047, false).Fit([main]).X == -7, "pencere: ekrana sığmalı, kenara yaslanan yerinde kalmalı");
        Check(Settings.Parse("{}").Upgrade().TileOrder.Count == 0 && Settings.Fresh().TileOrder.Count == 0, "kutu sırası kendiliğinden değişmemeli");
    }

    static void TestTime()
    {
        static long At(string t) => new DateTimeOffset(DateTime.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
        static string Next(string at, string repeat, int day, string now) => DateTimeOffset.FromUnixTimeMilliseconds(Alerts.TimeDesk.After(At(at), repeat, day, At(now))).LocalDateTime.ToString("yyyy-MM-dd HH:mm");
        Check(Next("2026-12-28 09:00", "day", 28, "2026-12-28 09:00") == "2026-12-29 09:00" && Next("2026-01-05 09:00", "day", 5, "2026-12-28 10:00") == "2026-12-29 09:00", "her gün");
        Check(Next("2026-12-25 09:00", "weekday", 25, "2026-12-25 09:00") == "2026-12-28 09:00" && Next("2026-01-05 09:00", "weekday", 5, "2027-01-02 12:00") == "2027-01-04 09:00", "hafta içi");
        Check(Next("2026-12-28 09:00", "week", 28, "2027-01-05 09:00") == "2027-01-11 09:00", "her hafta");
        Check(Next("2027-01-31 09:00", "month", 31, "2027-01-31 09:00") == "2027-02-28 09:00" && Next("2027-02-28 09:00", "month", 31, "2027-02-28 09:00") == "2027-03-31 09:00", "her ay, 31'i olmayan ay");

        var folder = Directory.CreateTempSubdirectory("kanko-test-");
        try
        {
            var file = Path.Combine(folder.FullName, "h.dat");
            var now = At("2026-12-28 10:00");
            List<Alerts.Due> rung = [];
            Alerts.TimeDesk Desk() => new(file, () => { }, d => rung.AddRange(d), () => now);
            var t = Desk();
            t.Start(5 * 60_000, " çay  demle "); t.Start(60_000); t.Pause(t.Timers[1].Id);
            Check(t.Save(null, "", new(2026, 12, 29, 9, 0, 0), "none") is not null && t.Save(null, "geç", new(2026, 12, 28, 9, 0, 0), "none") is not null, "eksik ya da geçmiş hatırlatıcı");
            Check(t.Save(null, "Müvekkil toplantısı", new(2026, 12, 28, 10, 3, 0), "none") is null && t.Save(null, "Yedek al", new(2026, 12, 28, 9, 0, 0), "day") is null && t.Reminders[0].Text == "Müvekkil toplantısı" && t.Reminders[1].At == At("2026-12-29 09:00"), "hatırlatıcı ekleme");
            now += 4 * 60_000; t.Tick(); t.Tick();
            Check(rung is [{ Text: "Müvekkil toplantısı", Timer: false }] && t.Reminders.Count == 1 && t.Timers.Count == 2, "hatırlatıcı bir kez çalmalı");
            t.Snooze(t.Waiting[0].Id);
            now += 60_000; t.Tick();
            Check(rung.Count == 2 && rung[1] is { Text: "çay demle", Timer: true, Late: false } && t.Timers is [{ Left: 60_000 }] && t.Reminders[0].At == now + 4 * 60_000, "geri sayım, duraklatma ve erteleme");
            Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("vekkil"), "hatırlatıcılar şifreli olmalı");
            now += 26 * 60 * 60_000; t = Desk(); t.Tick();
            Check(rung.Count == 4 && rung[2].Late && rung[3] is { Text: "Yedek al", Late: true } && t.Waiting.Count == 3 && t.Reminders is [{ Text: "Yedek al" }] && t.Reminders[0].At == At("2026-12-30 09:00"), "kapalıyken kaçan hatırlatıcı");
            t.Done(t.Waiting[0].Id);
            Check(Desk().Waiting.Count == 2, "kapatılan bildirim geri gelmemeli");
            Check(Alerts.TimeDesk.Clock(299_100) == "5:00" && Alerts.TimeDesk.Clock(3_661_000) == "1:01:01" && Alerts.TimeDesk.Span(5_400_000) == "1 saat 30 dakika", "süre yazıları");
        }
        finally { folder.Delete(true); }
        int first = 0;
        var desk = new Alerts.NoticeDesk(() => { }, () => first++);
        Alerts.Notice a = new("a", "A", "", true, []), b = new("b", "B", "", false, []);
        desk.Add(a); desk.Add(a); desk.Add(b);
        desk.Shown(a); desk.Shown(a); desk.Shown(b); desk.Tick();
        Check(desk.Count == 2 && first == 1 && desk.Now == a, "bildirim sırası");
        desk.DropPassing(); desk.Remove("a");
        Check(desk.Now is null, "bildirimlerin kapanması");
    }

    static void TestBatteries()
    {
        static Level? Of(int vid, int pid, Func<byte[], byte[]?> answer) => Models.All[(vid, pid)].Single().Read(new FakeLink(answer));
        void Same(Level? got, Level? want, string what) => Check(got == want, $"{what}: {got} yerine {want} olmalı");

        // Tablo: Nova 7 yüzde ve beş adımlı, kapalıyken yok
        Same(Of(0x1038, 0x22A1, q => q[0] == 0xB0 ? [0xB0, 3, 57, 3] : null), new(57, false), "Nova 7");
        Same(Of(0x1038, 0x2202, q => [0xB0, 3, 3, 1]), new(75, true), "Nova 7 adımlı");
        Same(Of(0x1038, 0x22A1, q => [0xB0, 3, 57, 0]), null, "Nova 7 kapalı");
        Same(Of(0x1038, 0x1838, q => q[0] == 0xD2 ? [0xD2, 0x80 | 11] : null), new(50, true), "Aerox 3");
        Same(Of(0x1038, 0x12AD, q => q[1] == 0x14 ? [6, 0x14, 3] : [6, 0x18, 88]), new(88, false), "Arctis 7");
        Same(Of(0x1038, 0x230A, q => [0xB0, 0, 0, 3, 3, 90, 40]), new(40, false), "GameBuds");
        Same(Of(0x1B1C, 0x0A55, q => [0x64, 0, 0x80 | 66, 0xB1, 1]), new(66, false), "Corsair Void");
        Same(Of(0x03F0, 0x05B7, q => q[1] == 0x89 ? [0x66, 0x89, 0x0F, 0xA0, 73] : [0x66, 0x8A, 1]), new(73, true), "HyperX Cloud III");
        Same(Of(0x03F0, 0x05B7, q => [0x66, q[1], 0, 0, 0]), null, "HyperX kapalı");
        // Aynı kulaklığın farklı alıcıları aynı dili konuşur
        foreach (var pid in new[] { 0x02CC, 0x06BE })
            Same(Of(0x03F0, pid, q => q[0] == 0x0C ? [0x0C, 2, 3, 1, 0, q[5], q[5] switch { 2 => 2, 6 => 68, _ => 0 }] : null), new(68, false), "HyperX Cloud III S");
        Same(Of(0x0951, 0x16EA, q => [0x0B, 0, 0xBB, q[15], 1, 0x0F, 0xA0, 55]), new(55, true), "Cloud Flight S");
        Same(Of(0x0951, 0x1723, q => [0x21, 0xFF, 5, 0x0F, 0xA0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]), new(100, false, true), "Cloud Flight");
        // Yeni Logitech kulaklıkları: köprü 3, pil özelliği 5; ilk satır "aldım" yanıtıdır, atlanmalı
        foreach (var (pid, prefix) in new[] { (0x0AF7, new byte[] { 0x51 }), (0x0B18, new byte[] { 0x50, 0x23 }) })
        {
            byte[] Reply(params byte[] p) => [.. prefix, (byte)(p.Length + 1), 0, .. p, 0, 0, 0];
            Same(Of(0x046D, pid, q => { var p = q[(prefix.Length + 2)..]; return p[0] == 0 ? Reply(0, 1, 3) : p[5] == 0 ? Reply(3, 0x10, 0, 4, 0, 0, 1, 5) : p[5] == 5 ? Reply(3, 0x10, 0, 6, 0, 5, 1, 93, 0, 1) : null; }), new(93, true), "Logitech kulaklığı");
            Same(Of(0x046D, pid, q => q[prefix.Length + 2] == 0 ? Reply(0, 1, 3) : Reply(3, 0x11)), null, "Logitech kulaklığı kapalı");
        }
        Same(Of(0x1532, 0x0555, q => q[10] is 0x21 or 0x2A ? [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, q[10], 1, 1, q[10] == 0x21 ? (byte)80 : (byte)0, 0] : null), new(80, false), "BlackShark V2 Pro");
        Same(Of(0x1532, 0x053A, q => q[8] is 0x21 or 0x2A ? [1, 0, 0, 0x50, 0x49, 0, 0, 0, 0, 0, 0, 0, 0, q[8], 1, 1, q[8] == 0x21 ? (byte)34 : (byte)1, 0] : null), new(34, true), "Barracuda Pro");
        Same(Of(0x1532, 0x0565, q => [2, 2, q[2], 0, 0, 0, 5, 0, 0x80, 0x80, q[10], 1, 1, q[10] == 0x21 ? (byte)45 : (byte)0]), new(45, false), "BlackShark V2 HyperSpeed");
        Same(Of(0x03F0, 0x098D, q => q[2] switch { 3 => [0x21, 0xBB, 3, 2], 0x0B => [0x21, 0xBB, 0x0B, 81], _ => [0x21, 0xBB, 0x0C, 0] }), new(81, false), "Cloud Alpha");
        Same(Of(0x0ECB, 0x205C, q => q[0] == 0x68 ? [0x68, 1] : [0x49, 44]), new(44, false), "JBL 610");
        Same(Of(0x0ECB, 0x2125, q => [0x86, 0, 0xDD, 1, 0, 1, 0, 0, 0, 0, 0, 0x0D, 0, 1, 0, 0x80 | 70]), new(70, true), "JBL 650");
        Same(Of(0x0ECB, 0x2125, q => null), null, "yanıtsız cihaz");
        Check(Models.All.All(g => g.Count() == 1), "tabloda yinelenen cihaz");

        // Logitech: 2. yuvada fare, 1. yuva boş
        var name = "G PRO X SUPERLIGHT"u8.ToArray();
        var logitech = new FakeLink(q =>
        {
            if (q[1] == 1) return [0x10, 1, 0x8F, q[2], q[3], 9, 0];
            byte[]? data = (q[2], q[3] >> 4, q[4] << 8 | q[5]) switch
            {
                (0, 0, 0x1004) => [6], (0, 0, 0x0005) => [3], (0, _, _) => [0],
                (6, 1, _) => [83, 8, 0], (3, 0, _) => [(byte)name.Length], (3, 1, _) => name[q[4]..Math.Min(q[4] + 16, name.Length)], (3, 2, _) => [3], _ => null,
            };
            return data is null ? null : [0x11, q[1], q[2], q[3], .. data];
        });
        Check(new Logitech(logitech, null).ReadSlot(1) is null, "boş Logitech yuvası");
        Check(new Logitech(logitech, null).ReadSlot(2) is { Name: "Logitech G PRO X SUPERLIGHT", Kind: "mouse", Percent: 83, Charging: false, Online: true }, "Logitech faresi");
        Same(Logitech.Parse(0x1001, [0x0E, 0xE3, 0]), new(50, false, true), "Logitech voltajı");

        // Corsair alıcısı: 1. yuvada fare, 2. yuvada klavye. Kulaklık yanıtında ek rapor numarası var.
        var corsair = Corsair.ReadDevice(new FakeLink(q =>
        {
            var v = (q[0], q[2]) switch { (8, 0x36) => 6, (9, 0x0F) => 640, (9, 0x10) => 2, (9, 0x12) => 0x1BD6, (10, 0x0F) => 1000, (10, 0x10) => 1, (10, 0x12) => 0x1BAB, _ => -1 };
            return v < 0 ? null : [(byte)(q[0] - 8), 2, 0, (byte)v, (byte)(v >> 8)];
        }), 0x1BDC);
        Check(string.Join("|", corsair.Select(b => $"{b.Name} {b.Kind} {b.Percent} {b.Charging}")) == "Corsair M65 RGB Ultra Wireless mouse 64 False|Corsair K100 Air Wireless keyboard 100 True", "Corsair alıcısı");
        var virtuoso = Corsair.ReadDevice(new FakeLink(q => q[1] != 9 ? null : q[3] == 0x0F ? [1, 1, 2, 0, 0x20, 3] : q[3] == 0x10 ? [1, 1, 2, 0, 2, 0] : [1, 1, 2, 5, 0, 0]), 0x0A64);
        Check(Corsair.ReadDevice(new FakeLink(q => q[1] == 9 && q[3] == 0x0F ? [1, 1, 2, 0, 0x20, 3] : null), 0x0A6B) is [{ Percent: 80, Name: "Corsair HS80 RGB Wireless" }], "Corsair HS80");
        Check(virtuoso is [{ Percent: 80, Kind: "headset", Charging: false }], "Corsair kulaklığı");

        var pad = new byte[64]; pad[0] = 1; pad[53] = 0x17;
        var sense = new FakeLink(q => pad); sense.Send([]);
        Same(Controllers.ReadSony(sense, true, false), new(70, true), "DualSense");

        // Bağlı Samsung kulaklık (pil alt kayıtta), bağlı ama pilsiz hoparlör, eşleşmiş ama bağlı olmayan JBL
        var bt = Bluetooth.Group([
            new(@"BTHENUM\DEV_A1B2C3D4E5F6\8&1&0&BLUETOOTHDEVICE_A1B2C3D4E5F6", "Galaxy Buds3 Pro", null, true, 0x240404),
            new(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_VID&00010075_PID&A013\8&1&0&A1B2C3D4E5F6_C00000000", "Galaxy Buds3 Pro Hands-Free", 70, null, null),
            new(@"BTHENUM\DEV_111111111111\8&1&0&BLUETOOTHDEVICE_111111111111", "Salon", null, true, 0x240414),
            new(@"BTHENUM\DEV_222222222222\8&1&0&BLUETOOTHDEVICE_222222222222", "JBL Tune", 40, false, 0x240404)]);
        Check(string.Join("|", bt.Select(b => $"{b.Name} {b.Kind} {b.Percent}")) == "Galaxy Buds3 Pro headset 70|Salon speaker ", "Bluetooth");
        Check(Batteries.LooksWireless("Acme 2.4G Receiver") && !Batteries.LooksWireless("USB Bluetooth Dongle") && !Batteries.LooksWireless("Gaming Keyboard"), "kablosuz adı");
        Check(Batteries.Merge([new("A", "mouse", 50, false, false), new("A", "mouse", 60, true, true)]) is [{ Percent: 60 }], "aynı cihaz");
    }

    /// <summary>Arayüz açmadan bütün okuyucuları çalıştırıp sonucu dosyaya yazar.</summary>
    static int SelfTest(string file)
    {
        try
        {
            var report = new byte[32];
            report[0] = 1; report[1] = 40; report[11] = 0xDC; report[12] = 0x05; report[29] = 0x10; report[30] = 0x0E;
            var parsed = ArcticFans.Parse(report) ?? throw new Exception("Fan raporu çözülemedi");
            if (parsed.Rpm[0] != 1500 || parsed.Rpm[9] != 3600 || parsed.Pct[0] != 40) throw new Exception("Fan raporu yanlış çözüldü");

            TestLogic();
            TestGpuCheck();
            using var hub = new SensorHub();
            hub.Read();
            hub.OpenGpu();
            Thread.Sleep(1200);
            var sample = hub.Read();
            var inventory = Inventory.Collect();
            File.WriteAllText(file, JsonSerializer.Serialize(new { sample, inventory, batteries = Batteries.Read(), errors = Log.Recent }, new JsonSerializerOptions(Json) { WriteIndented = true }));
            if (sample.Cpu.Cores.Count == 0) throw new Exception("CPU çekirdekleri okunamadı");
            if (sample.Mem.Total == 0) throw new Exception("Bellek okunamadı");
            if (inventory.Count == 0) throw new Exception("Donanım listesi boş");
            return 0;
        }
        catch (Exception e)
        {
            File.WriteAllText(file + ".error.txt", e.ToString());
            return 1;
        }
    }
}

/// <summary>Bir okuyucu çalışmazsa uygulama durmaz; hata bir kez kaydedilir.</summary>
static class Log
{
    static readonly HashSet<string> Seen = [];
    public static List<string> Recent { get { lock (Seen) return [.. Seen]; } }

    public static void Error(string where, Exception e)
    {
        lock (Seen) if (Seen.Count < 200) Seen.Add($"{where}: {e.GetType().Name}: {e.Message}");
    }

    public static T Try<T>(string where, T fallback, Func<T> read)
    {
        try { return read(); }
        catch (Exception e) { Error(where, e); return fallback; }
    }
}
