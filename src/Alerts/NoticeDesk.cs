namespace Kanko.Alerts;

/// <summary>Bir bildirim. Sticky: "Tamam" denene kadar durur; değilse görüldükten kısa süre sonra kendiliğinden gider.</summary>
sealed record Notice(string Id, string Title, string Text, bool Sticky, List<(string Name, Action Act)> Actions);

/// <summary>
/// Adada ve mini pencerede gösterilecek bildirimlerin ortak sırası. Birinde kapatılan ötekinde de kapanır.
/// Bir ekranı oyun kaplıyorsa oradaki pencere bildirimi göstermez, sıra bekler. Sağ alt köşe Windows'a aittir, burayla ilgisi yoktur.
/// </summary>
sealed class NoticeDesk(Action changed, Action first)
{
    const int Visible = 9000;
    readonly List<Notice> _list = [];
    readonly HashSet<string> _seen = [];
    long _until, _turned;

    /// <summary>Sıradaki bildirim az önce geldi.</summary>
    public bool JustTurned => Environment.TickCount64 - _turned < 400;

    public int Count => _list.Count;
    public Notice? Now => _list.Count > 0 ? _list[0] : null;

    public void Add(Notice n)
    {
        if (_list.Any(x => x.Id == n.Id)) return;
        _list.Add(n);
        if (_list.Count > 60) _list.RemoveAt(0);
        changed();
    }
    public void Remove(string id)
    {
        if (_list.RemoveAll(n => n.Id == id) == 0) return;
        _seen.Remove(id);
        (_until, _turned) = (0, Environment.TickCount64);
        changed();
    }
    /// <summary>Kendiliğinden gidenleri siler: gösterilecek yer kalmadığında beklemesinler.</summary>
    public void DropPassing() { if (_list.RemoveAll(n => !n.Sticky) > 0) { _until = 0; changed(); } }

    /// <summary>Bir pencere sıradakini ekrana çizdi. İlk gösterimde ses çalınır, geçici bildirimin süresi başlar.</summary>
    public void Shown(Notice n)
    {
        if (n != Now || !_seen.Add(n.Id)) return;
        if (!n.Sticky) _until = Environment.TickCount64 + Visible;
        first();
    }
    public void Tick() { if (_until > 0 && Environment.TickCount64 >= _until && Now is { Sticky: false } n) Remove(n.Id); }
}
