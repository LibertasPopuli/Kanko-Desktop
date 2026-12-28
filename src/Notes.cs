using System.Security.Cryptography;
using System.Text.Json;

namespace Kanko;

/// <summary>Bir not. İlk dolu satırı başlığıdır.</summary>
sealed record Note(string Id, string Text, long Time, bool Pinned)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Title => Text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) is { } t ? t.Length > 120 ? t[..120] : t : L.T("Boş not");
    /// <summary>Başlıktan sonrası.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Body => Text.TrimStart() is var t && t.IndexOf('\n') is >= 0 and var i ? t[(i + 1)..].Trim('\n', '\r', ' ') : "";
}

/// <summary>Notlar. Dosya Windows hesabına bağlı şifrelenir, yalnızca bu bilgisayarda açılır.</summary>
sealed class NoteDesk
{
    public const int MaxNotes = 500, MaxLength = 100_000;
    readonly string _file;
    readonly Action _changed;
    /// <summary>Sabitlenenler başta, sonra en son yazılan.</summary>
    public List<Note> Items { get; private set; } = [];

    public NoteDesk(string file, Action changed)
    {
        (_file, _changed) = (file, changed);
        if (!File.Exists(file)) return;
        try { Put(JsonSerializer.Deserialize<List<Note>>(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser), Program.Json) ?? []); }
        catch (Exception e)
        {
            Log.Error("Notlar", e);
            Log.Try("Not yedeği", 0, () => { File.Copy(file, file + ".bozuk", true); return 0; }); // okunamayan dosyanın üstüne yazılmasın
        }
    }

    void Put(IEnumerable<Note> list) => Items = [.. list.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.Time)];
    void Change(IEnumerable<Note> list)
    {
        Put(list);
        Log.Try("Not kaydı", 0, () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllBytes(_file + ".tmp", ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(Items, Program.Json), null, DataProtectionScope.CurrentUser));
            File.Move(_file + ".tmp", _file, true);
            return 0;
        });
        _changed();
    }

    /// <summary>Notu yazar, yoksa ekler. Yeni ve boş not kaydedilmez.</summary>
    public void Save(string id, string text)
    {
        if (id.Length is 0 or > 40 || text.Length > MaxLength) return;
        var old = Items.Find(n => n.Id == id);
        if (old is null ? string.IsNullOrWhiteSpace(text) || Items.Count >= MaxNotes : old.Text == text) return;
        Change([.. Items.Where(n => n.Id != id), new(id, text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), old?.Pinned ?? false)]);
    }
    public void Pin(string id, bool on) => Change(Items.Select(n => n.Id == id ? n with { Pinned = on } : n));
    public void Remove(string id) => Change(Items.Where(n => n.Id != id));
    public object State => new { type = "notes", items = Items, max = MaxNotes };
}
