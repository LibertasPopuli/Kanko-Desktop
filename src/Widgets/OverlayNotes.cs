namespace Kanko.Widgets;

// Adanın ve mini pencerenin not alanı. Bu pencereler odağı almadığı için burada okunur, uygulamada yazılır.
abstract partial class Overlay
{
    public NoteDesk? Notes;
    /// <summary>Notu uygulamada açar; null yeni nottur.</summary>
    public Action<string?>? OpenNote;
    const int NoteRows = 4, NoteLines = 9;
    string? _note;          // okunan not
    long _copied;           // "Kopyalandı" yazısının süresi

    Note? Reading => _note is null ? null : Notes?.Items.Find(n => n.Id == _note);
    static float LinesHeight(Graphics g, string text, Font f, float width, int most)
    {
        using var face = Face(text, f);
        return Math.Min(f.Height * (most + .2f), MathF.Ceiling(g.MeasureString(text, face, new SizeF(width, 100000), Lines).Height));
    }
    /// <summary>Not alanının width genişliğinde kaplayacağı boy (piksel).</summary>
    protected float NotesHeight(Graphics g, float width)
    {
        if (Reading is not { } n) return Math.Clamp(Notes?.Items.Count ?? 0, 1, NoteRows) * S(30) + S(8) + S(27);
        using Font title = Bold(15), text = Plain(13.5f);
        var body = Cut(n.Body);
        return LinesHeight(g, n.Title, title, width, 2) + (body.Length > 0 ? S(6) + LinesHeight(g, body, text, width, NoteLines) : 0) + S(12) + S(27);
    }
    static string Cut(string text) => text.Length > 1500 ? text[..1500] : text; // görünmeyecek kısmı ölçmeye gerek yok

    protected void DrawNotes(Graphics g, RectangleF r, Font f, Font small, float alpha)
    {
        if (Notes is not { } desk) return;
        using var title = Bold(15);
        float x = r.X, by = r.Bottom - S(27);
        void Button(string id, string label, Action act) => x = Pill(g, f, id, label, x, by, alpha, act);
        if (Reading is { } n)
        {
            var body = Cut(n.Body);
            var top = LinesHeight(g, n.Title, title, r.Width, 2);
            using (var ink = new SolidBrush(Fade(Ink, alpha))) using (var face = Face(n.Title, title)) g.DrawString(n.Title, face, ink, new RectangleF(r.X, r.Y, r.Width, top + S(2)), Lines);
            if (body.Length > 0)
            {
                using var soft = new SolidBrush(Fade(Color.FromArgb(232, 255, 255, 255), alpha));
                using var face = Face(body, f);
                g.DrawString(body, face, soft, new RectangleF(r.X, r.Y + top + S(6), r.Width, LinesHeight(g, body, f, r.Width, NoteLines) + S(1)), Lines);
            }
            Button("note-back", "‹ Geri", () => _note = null);
            Button("note-edit", "Düzenle", () => OpenNote?.Invoke(n.Id));
            Button("note-copy", Environment.TickCount64 < _copied ? "Kopyalandı" : "Kopyala", () => { if (Log.Try("Not kopyalama", false, () => { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, n.Text), true, 5, 60); return true; })) _copied = Environment.TickCount64 + 1500; });
            return;
        }
        if (desk.Items.Count == 0) Write(g, "Henüz not yok", f, Fade(Soft, alpha), r.X, r.Y + (S(30) - f.Height) / 2, r.Width);
        var y = r.Y;
        foreach (var item in desk.Items.Take(NoteRows))
        {
            var id = "note:" + item.Id;
            var row = new RectangleF(r.X - S(8), y, r.Width + S(16), S(29));
            if (Hover == id) { using var shape = Rounded(row, S(7)); using var fill = new SolidBrush(Fade(Color.FromArgb(28, 255, 255, 255), alpha)); g.FillPath(fill, shape); }
            if (item.Pinned) { var d = S(6); using var dot = new SolidBrush(Fade(Accent, alpha)); g.FillEllipse(dot, r.X, y + (S(29) - d) / 2, d, d); }
            var tx = r.X + (item.Pinned ? S(13) : 0);
            Write(g, item.Title, f, Fade(Ink, alpha), tx, y + (S(29) - f.Height) / 2, r.Right - tx);
            Hits.Add((row, id, () => _note = item.Id));
            y += S(30);
        }
        Button("note-new", "Yeni not", () => OpenNote?.Invoke(null));
        if (desk.Items.Count > NoteRows) Button("note-all", $"Hepsi ({desk.Items.Count})", () => OpenNote?.Invoke(""));
    }
}
