using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Replays (2026-11-09; the hall of champions 2026-12-27, RiftMenu.Champions.cs): the duels you saved (SAVE REPLAY on Results / the LAN lobby),
/// newest first, by day: who in a small gold frame, mode and date, WON / LOST / TIE on a ribbon. The chosen one at night on a rolled-down screen:
/// how it ended, WATCH, RENAME and DELETE (asks first). A replay this build no longer plays the same way (made before a card fix) says so
/// instead of WATCH.
public partial class Replays : RiftMenu
{
    List<(string Path, Replay R)> all = new();
    Control list = null!, detail = null!, ribbon = null!;
    readonly Dictionary<int, (Vector2 At, Action<bool> Slide)> rowAt = new();   // the rows built now
    readonly Dictionary<string, bool> plays = new();   // Replay.Plays runs the whole duel: once per file
    int sel, page;

    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() { if (CloseSheet != null) { CloseSheet(); return; } Transition.Go(this, "res://ui/MainMenu.tscn"); }

    protected override void Build()
    {
        Demo.Ensure();
        Session.Watch = null;
        all = Replay.List(Session.ReplayDir);
        if (OS.GetCmdlineUserArgs().Contains("--fakereplays") && all.Count > 0) Fake();
        if (TouchInput.Phone) { PhoneBuild(); return; }   // Replays.Phone.cs
        Rift(0.638f, 0.612f);
        Champions();
        TopBack(this);
        Ribbons(this, 1);
        list = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(list); AddChild(detail);
        Refresh();
    }

    void Refresh()
    {
        if (TouchInput.Phone) { PhoneBuild(); return; }
        foreach (var c in list.GetChildren()) c.QueueFree();
        rowAt.Clear();
        if (all.Count == 0) { None(list, new Rect2(HeadX, 0, 1010 * Sx, H * 0.93f)); return; }
        sel = Math.Clamp(sel, 0, all.Count - 1);
        float w = 1010 * Sx, rowH = 99 * Sy; const int rows = 9; int back = page; Action<int> turn = null!;
        Paged(list, new Rect2(HeadX, 172 * Sy, w, rows * rowH), all.Count, 1, rows, new Vector2(0, rowH), (i, host, at) =>
        {
            if (i % rows == 0) { rowAt.Clear(); page = i / rows; ribbon = RowRibbon(host, new Vector2(w + 28, rowH - 8)); }
            Click(Row(host, i, at, w, rowH), () => Pick(i));
            if (i == sel) Mark();
        }, default, pager: t => { turn = t; return StonePager(list, new Vector2(HeadX + w * 0.88f, 1139 * Sy), t); });
        if (back > 0) turn(back);   // renamed or deleted: the same page again
        Exact(list, Lang.F("{0} SAVED", all.Count), Award, 21, SilkInk, new Rect2(HeadX, 1119 * Sy, w * 0.6f, 40), HorizontalAlignment.Left);
        Detail();
    }

    void Pick(int i)
    {
        if (i == sel) return;
        UiSound(false);
        if (rowAt.TryGetValue(sel, out var was)) was.Slide(false);
        sel = i; Mark(); Detail();
        if (rowAt.TryGetValue(sel, out var now)) now.Slide(true);
    }
    void Mark() { ribbon.Visible = rowAt.TryGetValue(sel, out var r); ribbon.Position = r.At + new Vector2(-14, 2); }

    /// One row: who you played, its name, mode and date, how it ended. Returns what is clicked.
    Control Row(Control host, int i, Vector2 at, float w, float rowH)
    {
        var r = all[i].R; bool ph = TouchInput.Phone; float cy = at.Y + rowH / 2 - 2, a = ph ? 74 : 68, tx = at.X + (ph ? 118 : 112), ow = w < 700 ? 112 : 132, tw = at.X + w - 30 - ow - 18 - tx;
        Hair(host, new Vector2(at.X, at.Y + rowH - 2), w, new Color(0.5f, 0.647f, 0.533f, 0.55f), 1.6f);
        var hit = new Control { Position = at, Size = new Vector2(w, rowH - 4) }; host.AddChild(hit);
        Portrait(host, new Rect2(at.X + 16, cy - a / 2, a, a), r);
        var one = Slides(host, Name(r), Award, 26, SilkInk, new Rect2(tx, cy - 36, tw, 36), run: i == sel);
        if (metaFor != tw) { metaFor = tw; metaSize = OneSize(all.Select(e => Meta(e.R)), Body, tw, ph ? 24 : 23, Least(ph ? 24 : 23)); }
        var two = Slides(host, Meta(r), Body, metaSize, SilkDim, new Rect2(tx, cy + 1, tw, 34), run: i == sel);
        Outcome(host, at.X + w - 30, cy, ow, Res(r), r.Winner == 0, w < 700 ? 19 : 21);
        rowAt[i] = (at, on => { one(on); two(on); });
        return hit;
    }

    int metaSize; float metaFor = -1;
    static string Meta(Replay r) => $"{ModeTitle(r.Mode)}  ·  {Ltr(r.When)}";

    /// Nothing saved yet: a word by day, the empty screen at night.
    void None(Control host, Rect2 r)
    {
        foreach (var c in detail.GetChildren()) c.QueueFree();
        Exact(host, "NO REPLAYS YET", Title, TouchInput.Phone ? 36 : 40, SilkInk, new Rect2(r.Position.X, r.GetCenter().Y - 56, r.Size.X, 52));
        const string how = "After a duel, press SAVE REPLAY on the results screen."; float hh = Body.GetMultilineStringSize(Lang.Tr(how), HorizontalAlignment.Center, r.Size.X, 26).Y + 6;
        Kit.Put(host, how, Body, 26, SilkDim, new Vector2(r.Position.X, r.GetCenter().Y + 6), new Vector2(r.Size.X, hh), HorizontalAlignment.Center, wrap: true);
        RolledScreen(detail, null, Reel.Empty);
    }

    /// The result in the game language ("DRAW" would read as the draw-a-card word).
    static string Res(Replay r) => Lang.Tr(r.Winner switch { 0 => "WON", 1 => "LOST", _ => "TIE" });

    /// "Regular", "Match 2"… in the game language.
    static string ModeTitle(string m) => m.StartsWith("Match ") ? Lang.F("Match {0}", m[6..]) : Lang.Tr(m);

    /// Its name, or VS + rival in the game language.
    static string Name(Replay r) => (r.Name.Length > 0 ? r.Name : $"{Lang.Tr("VS")} {Lang.Tr(r.Them)}").ToUpperInvariant();

    bool Plays((string Path, Replay R) e) => plays.TryGetValue(e.Path, out var ok) ? ok : plays[e.Path] = e.R.Plays();

    void Detail()
    {
        foreach (var c in detail.GetChildren()) c.QueueFree();
        var e = all[sel]; var r = e.R; bool ph = TouchInput.Phone, ok = Plays(e);
        RolledScreen(detail, r, ok ? Reel.Plays : Reel.Old);
        float half = SilkHalf, x = SilkMid - half, y = Up(ph ? 372 : 760), dy = ph ? 32 : 42 * Math.Min(1, Sy + 0.05f);
        void Text(string s, Font f, int size, Color c, float at) => Slides(detail, s, f, OneSize(new[] { s }, f, 2 * half, size, Least(size)), c, new Rect2(x, at, 2 * half, ph ? 36 : 44), HorizontalAlignment.Center, edge: NightEdge);
        Text(Name(r), Award, ph ? 30 : 36, NightGold, y);
        Text((r.Name.Length > 0 ? $"{Lang.Tr("VS")} {Lang.Tr(r.Them)}  ·  " : "") + $"{Res(r)}  ·  {Lang.Tr(r.Reason)}", Body, ph ? 24 : 25, Colors.White, y + dy + (ph ? 2 : 4));
        Text(Lang.F("{0}  ·  {1} turns  ·  {2}", ModeTitle(r.Mode), r.Turns, Ltr(r.When)), Body, ph ? 22 : 23, Night1, y + 2 * dy + (ph ? 2 : 4));
        float kw = ph ? half - 8 : 232, kh = ph ? CH : 58, ky = Up(ph ? 532 : 1024) - kh / 2, gap = ph ? 16 : 24;
        Solid(detail, new Rect2(SilkMid - gap / 2 - kw, ky, kw, kh), "RENAME", () => Rename(e), false, 0.3f);
        Solid(detail, new Rect2(SilkMid + gap / 2, ky, kw, kh), "DELETE", () => Delete(e), false, 0.3f);
        float bw = ph ? 2 * half : 300, bh = ph ? CH : 74, by = Up(ph ? 662 : 1138);
        if (ok)
        {
            var go = Solid(detail, new Rect2(SilkMid - bw / 2, by - bh / 2, bw, bh), "WATCH", () => Watch(r), true); var word = go.GetChildren().OfType<Label>().Last();
            float tw = word.GetThemeFont("font").GetStringSize(Lang.Tr("WATCH"), HorizontalAlignment.Left, -1, word.GetThemeFontSize("font_size")).X; word.Position += new Vector2(20, 0);
            var sign = new Control { Position = new Vector2(bw / 2 - tw / 2 - 12, bh / 2), MouseFilter = MouseFilterEnum.Ignore }; sign.Draw += () => sign.DrawColoredPolygon(new Vector2[] { new(-13, -15), new(13, 0), new(-13, 15) }, new Color(0.08f, 0.067f, 0.047f)); go.AddChild(sign);
        }
        else
        {
            var why = Kit.Put(detail, "Saved by an older version: cards have changed since, so it can't be played back.", Body, ph ? 22 : 24, Colors.White, new Vector2(x, by - 50), new Vector2(2 * half, 100), HorizontalAlignment.Center, wrap: true);
            why.VerticalAlignment = VerticalAlignment.Center; why.MouseFilter = MouseFilterEnum.Ignore; why.AddThemeConstantOverride("line_spacing", -2); Edged(why, NightEdge, 8);
        }
    }

    void Rename((string Path, Replay R) e) => NamePrompt("RENAME THIS REPLAY", e.R.Title, name =>
    {
        e.R.Name = name;
        try { e.R.Write(e.Path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { GD.PrintErr(ex.Message); }
        Refresh();
    });

    /// Asks first; the file goes to the recycle bin, not gone for good.
    void Delete((string Path, Replay R) e) => AskOnPaper(Lang.F("Delete \"{0}\"?", e.R.Name.Length > 0 ? e.R.Name : Name(e.R)), e.R, ("DELETE", () =>
    {
        CloseToast();
        if (OS.MoveToTrash(e.Path) == Error.Ok) { all.Remove(e); Refresh(); }
    }), ("KEEP", CloseToast));

    void Watch(Replay r)
    {
        Session.ClearMode();
        Session.Tour = null;
        Session.Match = false;
        int i = Array.FindIndex(Session.Roster, x => x.File == r.Rival);
        Session.Selected = i < 0 ? 0 : i;
        Session.Watch = r;
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }

    /// Dev (`--fakereplays`): copies of the first replay against other rivals, so a full list can be judged.
    void Fake()
    {
        var (path, _) = all[0];
        var who = new[] { ("kaiba", "Kaiba", 1, "Match 2"), ("joey", "Joey", 0, "Regular"), ("pegasus", "Pegasus", 0, "Tournament"), ("mai", "Mai", 1, "Chaos"), ("jaden", "Jaden", 0, "Gauntlet"), ("bakura", "Bakura", -1, "Regular"), ("marik", "Marik", 0, "Match 3") };
        for (int i = 0; i < who.Length; i++)
        {
            if (Replay.Load(path) is not { } r) return;
            (r.Rival, r.Them, r.Winner, r.Mode) = who[i];
            r.Reason = r.Winner == 1 ? "LP reached 0" : r.Winner == -1 ? "both players reached 0 LP" : i == 2 ? "Exodia" : "deck out";
            r.Turns = 9 + i * 3; r.When = $"2026-12-0{5 - i / 2} {20 - i}:{i * 7:00}"; r.Name = i == 2 ? "Final vs Pegasus" : "";
            all.Add((path, r));
        }
    }
}
