// Eski sürüm kurulu gibi davranıp verilen adresten son sürümü bulur ve indirir.
// 1.9.0 ve öncesi, sayfanın eski adına (Kanko-PC-Hardware) bakar; o adres çalışmayı sürdürmeli.
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

foreach (var repo in args)
{
    var folder = Directory.CreateTempSubdirectory("kanko-").FullName;
    var manager = new UpdateManager(new GithubSource(repo, null, false), new UpdateOptions { ExplicitChannel = "win" }, new TestVelopackLocator("KankoPCHardware", "1.8.0", folder));
    var update = await manager.CheckForUpdatesAsync() ?? throw new Exception(repo + ": güncelleme bulunamadı");
    await manager.DownloadUpdatesAsync(update);
    Console.WriteLine($"GUNCELLEME {repo} -> {update.TargetFullRelease.Version} " + string.Join(", ", new DirectoryInfo(folder).GetFiles("*.nupkg").Select(f => $"{f.Name} {f.Length}")));
}
