using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Achievements (list 2026-11-16; the hall of champions 2026-12-27, RiftMenu.Champions.cs): one list by day, finished ones first with CLAIM in the
/// row, claimed ones last; pointing at a row lays the cream ribbon under it and shows its prize large in the lit niche (card back, playmat, icon
/// frame or DP) with what it takes and CLAIM. Goals and prizes: Engine/Achievements.cs.
public partial class AchievementsScreen : RiftMenu
{
    Control body = null!, spot = null!, ribbon = null!;
    Achievements.Def? focus;
    readonly Dictionary<Achievements.Def, Vector2> rowAt = new();   // the rows built now
    (Vector2 Mid, float K) niche;

    protected override string? MusicPath => Md("menu_02");
    protected override void OnBack() { if (CloseSheet != null) { CloseSheet(); return; } Transition.Go(this, "res://ui/MainMenu.tscn"); }
    int Decks => Session.Decks.Count;

    /// Ready to claim first, then in progress, then the ones already claimed.
    List<Achievements.Def> Ordered() => Achievements.All.OrderBy(a => Achievements.Ready(a, P, Decks) ? 0 : Achievements.Claimed(a, P) ? 2 : 1).ToList();

    protected override void Build()
    {
        Demo.Ensure();
        if (TouchInput.Phone) { PhoneBuild(); return; }   // AchievementsScreen.Phone.cs
        Rift(0.638f, 0.612f);
        Champions();
        niche = Niche(this);
        TopBack(this);
        Ribbons(this, 0);
        body = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        spot = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(body); AddChild(spot);
        Fill();
    }

    void Claim(Achievements.Def a)
    {
        if (!Achievements.Claim(a, P, Decks)) return;
        Session.Save();
        Rises(Lang.F("+{0} DP", a.Dp));
        if (TouchInput.Phone) PhoneBuild(); else { focus = a; rest = Time.GetTicksMsec() + 900; Fill(); }
    }
    ulong rest;   // after CLAIM the prize stays in the niche a moment: the row that slides under the mouse took its place at once

    void Fill()
    {
        foreach (var c in body.GetChildren()) c.QueueFree();
        var list = Ordered(); float w = 1010 * Sx, rowH = 99 * Sy; const int rows = 9;
        Paged(body, new Rect2(HeadX, 172 * Sy, w, rows * rowH), list.Count, 1, rows, new Vector2(0, rowH), (i, host, at) =>
        {
            if (i % rows == 0) { rowAt.Clear(); ribbon = RowRibbon(host, new Vector2(w + 28, rowH - 8)); }
            var a = list[i]; bool ready = Achievements.Ready(a, P, Decks);
            var hit = Row(host, a, at, w, rowH);
            Click(hit, () => { if (ready) Claim(a); }, on => { if (on && Time.GetTicksMsec() >= rest) Focus(a); });
            if (a == focus) Mark(a);
        }, default, pager: turn => StonePager(body, new Vector2(HeadX + w * 0.88f, 1139 * Sy), turn));
        Count(body, new Rect2(HeadX, 1119 * Sy, w * 0.72f, 40), 21, 170);
        Focus(focus ?? list[0]);
    }

    /// "9 OF 25 DONE" and its bar on the step.
    void Count(Control host, Rect2 r, int size, float bar)
    {
        var all = Achievements.All; int done = all.Count(a => Achievements.Done(a, P, Decks)); string s = Lang.F("{0} OF {1} DONE", done, all.Length);
        float tw = Award.GetStringSize(s, HorizontalAlignment.Left, -1, size).X + 10, x = Math.Max(tw + 24, TouchInput.Phone ? 286 : 292); bar = Math.Min(bar, r.Size.X - x);
        Exact(host, s, Award, size, SilkInk, new Rect2(r.Position, new Vector2(tw, r.Size.Y)), HorizontalAlignment.Left);
        if (bar > 60) GoldBarAt(host, new Rect2(r.Position.X + x, r.Position.Y + r.Size.Y / 2 - 6, bar, 13), done / (float)all.Length, false);
    }

    void Mark(Achievements.Def a)
    {
        ribbon.Visible = rowAt.TryGetValue(a, out var at);
        ribbon.Position = at + new Vector2(-14, 2);
    }

    int nameSize, descSize; float sizedFor = -1;
    readonly Dictionary<Achievements.Def, Action<bool>> slides = new();

    /// One row: medal, name, what it takes; then CLAIM, ✓ YOURS or how far you are; its prize. Returns what is clicked.
    Control Row(Control host, Achievements.Def a, Vector2 at, float w, float rowH)
    {
        bool ph = TouchInput.Phone, done = Achievements.Done(a, P, Decks), ready = Achievements.Ready(a, P, Decks), claimed = Achievements.Claimed(a, P), thumb = !ph || w > 700;
        float cy = at.Y + rowH / 2 - 2, mw = ph ? 160 : 196, px = at.X + (ph ? w - 66 : w * 0.927f), x = ph ? thumb ? px - 154 : at.X + w - mw / 2 - 6 : at.X + w * 0.735f, tx = at.X + 112, tw = x - mw / 2 - tx - 14;
        rowAt[a] = at;
        if (sizedFor != tw) { sizedFor = tw; nameSize = OneSize(Achievements.All.Select(d => d.Name), Award, tw, 26, Math.Min(22, Least(26))); descSize = OneSize(Achievements.All.Select(d => d.Desc), Body, tw, ph ? 24 : 23, Math.Min(19, Least(23))); }
        Hair(host, new Vector2(at.X, at.Y + rowH - 2), w, new Color(0.5f, 0.647f, 0.533f, 0.55f), 1.6f);
        var hit = new Control { Position = at, Size = new Vector2(w, rowH - 4) }; host.AddChild(hit);
        Decoration(host, new Vector2(at.X + 48, cy), a, done);
        var one = Slides(host, a.Name, Award, nameSize, SilkInk, new Rect2(tx, cy - 36, tw, 36), run: a == focus);
        var two = Slides(host, a.Desc, Body, descSize, SilkDim, new Rect2(tx, cy + 1, tw, 34), run: a == focus);
        slides[a] = on => { one(on); two(on); };
        var r = new Rect2(x - mw / 2, cy - 22, mw, 44);
        if (ready) Solid(host, new Rect2(x - mw / 2, cy - (ph ? 28 : 24), mw, ph ? 56 : 48), "CLAIM", () => Claim(a), true, 0.4f);
        else if (claimed) Yours(host, r, 22, false);
        else if (a.Goal > 1)
        {
            GoldBarAt(host, new Rect2(x - mw / 2, cy - 18, mw, 13), Achievements.Progress(a, P, Decks) / (float)a.Goal, false);
            Exact(host, Progress(a), Award, 22, SilkInk, new Rect2(x - mw / 2, cy + 1, mw, 30));
        }
        else Exact(host, "NOT YET", Award, 21, SilkDim, r);
        if (!thumb) return hit;
        float h = a.Kind switch { Achievements.Prize.Mat => ph ? 64 : 72, Achievements.Prize.Back => 80, Achievements.Prize.Frame => 84, _ => 78 }, pw = a.Kind == Achievements.Prize.Mat ? h * 1.6f : h * 0.686f; var mid = new Vector2(px, cy);
        if (a.Kind is Achievements.Prize.Mat or Achievements.Prize.Back) Hang(host, new Rect2(mid - new Vector2(pw, h) / 2, pw, h));
        Trophy(host, mid, h, a, done, false);
        return hit;
    }

    string Progress(Achievements.Def a) => a.Goal == 1 ? Lang.Tr(Achievements.Done(a, P, Decks) ? "DONE" : "NOT YET") : Ltr($"{Achievements.Progress(a, P, Decks)} / {a.Goal}");   // isolated: Arabic would flip it to "goal / have"

    /// The prize of the row you point at, large in the niche: in full colour, also while you play for it.
    void Focus(Achievements.Def a)
    {
        if (focus != null && focus != a && slides.TryGetValue(focus, out var off)) off(false);
        bool again = focus == a; focus = a;
        if (!again && slides.TryGetValue(a, out var go)) go(true);
        Mark(a);
        foreach (var c in spot.GetChildren()) c.QueueFree();
        bool ph = TouchInput.Phone; float k = niche.K, y = a.Kind == Achievements.Prize.Mat ? ph ? 190 : 330 : ph ? 262 : 400, h = a.Kind switch { Achievements.Prize.Mat => ph ? 130 : 214, Achievements.Prize.Back => ph ? 241 : 344, Achievements.Prize.Frame => ph ? 210 : 300, _ => ph ? 220 : 310 };
        Trophy(spot, niche.Mid + new Vector2(0, y * k), h * k, a, true, true);
        float half = SilkHalf, x = SilkMid - half; float ty = Up(ph ? 478 : 766), dy = ph ? 36 : 44 * Math.Min(1, Sy + 0.05f);
        void Text(string s, Font f, int size, Color c, float at, float box) => Slides(spot, s, f, OneSize(new[] { s }, f, 2 * half, size, Least(size)), c, new Rect2(x, at, 2 * half, box), HorizontalAlignment.Center, edge: NightEdge);
        Text(PrizeTitle(a), Award, ph ? 32 : 36, NightGold, ty, 46);
        string kind = a.Kind switch { Achievements.Prize.Back => Lang.Tr("Card back"), Achievements.Prize.Mat => Lang.Tr("Playmat"), Achievements.Prize.Frame => Lang.Tr("Icon frame"), _ => "" };
        if (kind != "") Text($"{kind}  ·  {Lang.F("+{0} DP", a.Dp)}", Body, 25, Colors.White, ty + dy + (ph ? 6 : 2), 34);
        Text(a.Desc, Body, ph ? 24 : 23, Night1, ty + (kind != "" ? 2 : 1) * dy + (ph ? 4 : 0), 34);
        float by = Up(ph ? 664 : 1138), bw = ph ? 2 * half : 300;
        if (Achievements.Ready(a, P, Decks)) { float bh = ph ? CH : 74; Solid(spot, new Rect2(SilkMid - bw / 2, by - bh / 2, bw, bh), "CLAIM", () => Claim(a), true); }
        else if (Achievements.Claimed(a, P)) Yours(spot, new Rect2(x, by - 26, 2 * half, 52), 32, true);
        else if (a.Goal == 1) NightText(spot, "NOT YET", Award, 28, Night1, new Rect2(x, by - 24, 2 * half, 48));
        else
        {
            float w = Math.Min(ph ? 420 : 380, 2 * half);
            GoldBarAt(spot, new Rect2(SilkMid - w / 2, by - 28, w, 18), Achievements.Progress(a, P, Decks) / (float)a.Goal, true);
            NightText(spot, Progress(a), Award, 28, Colors.White, new Rect2(x, by - 6, 2 * half, 42));
        }
    }

    protected override void OnFocus(int old, int now) { }
    protected override void OnChoose(int i) { }
}
