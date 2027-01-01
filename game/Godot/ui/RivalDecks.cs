using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// RIVAL DECKS (user 2026-12-19): duel with a rival's own pre-made deck. Step 1 YOUR DECK: a duelist and one of their
/// decks, cover and name only. Step 2 YOUR RIVAL: who you face, SINGLE DUEL or MATCH. The rival plays at your average
/// rival level (as RANDOM RIVAL does) with a deck you don't see or choose. The deck is for this duel only: its cards
/// aren't unlocked. Wins pay cards and DP as a regular duel at that level; the rival's own level doesn't move. PC and
/// phone share the screen. LAN (Lan.Kind.RivalDecks): step 1 only, USE THIS DECK goes back to the lobby.
/// Look (user's pick 2026-12-26): Grandpa's game shop (RiftMenu.Shop.cs). By day the shelf with a deck box for every duelist;
/// at night their decks in the lit glass counter, then the rival at the counter with their own place through the window.
/// Dev: `--step=2`, `--you=<deck key>`, `--foe=<rival>`, `--go` (press START DUEL).
public partial class RivalDecks : RiftMenu
{
    static string mine = "", foe = "";   // the deck key and the rival, kept for CONTINUE after a duel
    string shown = "";                   // whose decks step 1 shows
    int step;
    bool leaving;
    public static bool ForLan;           // set by the LAN lobby just before it opens this screen
    bool lan;
    PlaceLand room = null!;
    Control page = null!, side = null!;  // this step's shelf and title; the dark side, laid again for another duelist
    readonly List<Action> boxes = new(), cases = new();   // show which box / deck is picked

    static IReadOnlyList<CardDb.RivalDeck> All => Db.RivalDecks;
    static CardDb.RivalDeck Mine => All.FirstOrDefault(d => d.Key == mine) ?? All[0];
    static bool Ph => TouchInput.Phone;
    static readonly Color Dusk = new(0.024f, 0.04f, 0.11f);   // round words on the night side

    // the PC's sizes are given for a 1920 x 1200 screen
    float U => Ph ? 1 : H / 1200;
    float Strip => Ph ? 134 : 220 * U;                        // the wall over the shelves
    float GlassTop => Ph ? 134 : 226 * U;
    float GlassEnd => Ph ? H - 128 : 1054 * U;                // the glass rows end on the counter's front
    float GlassRow => (GlassEnd - GlassTop) / (Ph ? 2 : 3);
    float Ledge => Ph ? H * 0.65f : 868 * U;                  // step 2: the counter the rival stands behind
    float SideX => Top * W + (Ph ? 34 : 38 * U);
    float SideEnd => W - (Ph ? 26 : 40 * U);

    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() { if (step == 1) Go(0); else Transition.Go(this, lan ? "res://ui/LanLobby.tscn" : "res://ui/DuelModes.tscn"); }

    protected override void Build()
    {
        Demo.Ensure();
        (lan, ForLan) = (ForLan, false);
        if (!lan)
        {
            Session.ClearMode();
            Session.Tour = null;
            Session.Mode = GameMode.RivalDecks;
        }
        if (Demo.Arg("you") is { Length: > 0 } y) mine = y;
        if (Demo.Arg("foe") is { Length: > 0 } f) foe = f;
        mine = Mine.Key;
        if (Session.Roster.All(r => r.File != foe)) foe = "kaiba";
        shown = Mine.Rival;
        step = Demo.Arg("step") == "2" ? 1 : 0;
        Rift(Ph ? 0.5f : 0.548f, Ph ? 0.451f : 0.484f);
        // the window's panes, where window.webp / window_phone.webp has them (shop.py)
        float wx = 0.46f * W, ww = 0.54f * W;
        var panes = Ph ? new Rect2(wx + ww * 100 / 864, Ledge * 22 / 468, ww * 738 / 864, Ledge * 422 / 468) : new Rect2(wx + ww * 209 / 1037, Ledge * 196 / 868, ww * 786 / 1037, Ledge * 640 / 868);
        room = ShopRoom(Strip, GlassTop, GlassRow, GlassEnd, Ledge, panes);
        Lay();
        if (OS.GetCmdlineUserArgs().Contains("--go")) GetTree().CreateTimer(1.5).Timeout += Start;
    }

    void Go(int s) { step = s; UiSound(false); Lay(); }

    /// This step's whole page: the shelf, the title, the dark side.
    void Lay()
    {
        page?.QueueFree();
        page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        bg.P("rival", (float)step);
        Shelf();
        string title = step == 0 ? "YOUR DECK" : "YOUR RIVAL";
        TopBack(page, title);
        side = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.AddChild(side);
        Side();
    }

    void Side()
    {
        foreach (var c in side.GetChildren()) c.QueueFree();
        cases.Clear();
        if (step == 0) Decks(); else Foe();
    }

    /// The duelists' deck boxes in the pigeonholes (the same order as the posters'), names on paper tags; a swipe or the wheel shows the rest,
    /// the painted shelf goes along.
    void Shelf()
    {
        boxes.Clear();
        float x0 = Ph ? 32 : W * 0.018f, right = CrackX(H) - 14;
        int cols = Math.Clamp((int)MathF.Round((right - x0) / (Ph ? 166 : 146 * U)), 3, 9);
        float pitch = (right - x0) / cols, s = pitch / 146, row = 205 * s, over = 12 * s;   // the picked box reaches a little over the first row
        bg.P("shelf_row", row).P("shelf_y", 0f);
        var content = TouchScroll(page, new Rect2(0, Strip - over, right + 20, H - Strip + over), out var scroll);
        var list = Session.Roster.OrderBy(r => Array.IndexOf(PosterOrder, r.File) is >= 0 and var i ? i : 99).ToList();
        int rows = (list.Count + cols - 1) / cols;
        content.CustomMinimumSize = new Vector2(right + 20, over + rows * row);
        scroll.GetVScrollBar().ValueChanged += v => bg.P("shelf_y", (float)v);
        for (int i = 0; i < list.Count; i++)
        {
            var r = list[i];
            var root = new Control { Position = new Vector2(x0 + (i % cols + 0.5f) * pitch - 65 * s, over + i / cols * row + 8 * s), Size = new Vector2(130 * s, 194 * s) };
            content.AddChild(root);
            var box = new Control { Size = new Vector2(130 * s, 150 * s), PivotOffset = new Vector2(65 * s, 150 * s), MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(box);
            var rim = DeckBox(box, "", new Vector2(62, 150) * s, 120 * s);
            DeckBox(box, r.File, new Vector2(62, 150) * s, 120 * s);
            var at = new Rect2(-1 * s, 161 * s, 126 * s, 26 * s);
            var tag = PaperTag(root, at, 0);
            string who = r.Name.ToUpperInvariant(); var words = at.GrowIndividual(-4 * s, 0, -4 * s, 0);
            if (who.Length > 12) TagWords(root, who, words, 14 * s); else Exact(root, who, Title, 16 * s, new Color(0.14f, 0.095f, 0.07f), words);
            void Show(bool hot)
            {
                bool on = r.File == (step == 0 ? shown : foe);
                rim.Visible = on; tag.RegionRect = TagPart(on ? 2 : 0);
                box.Scale = Vector2.One * (on ? 1.03f : hot ? 1.02f : 1);
            }
            Show(false);
            boxes.Add(() => Show(false));
            Click(root, () =>
            {
                if (leaving || r.File == (step == 0 ? shown : foe)) return;
                if (step == 1) foe = r.File;
                else { shown = r.File; mine = All.First(d => d.Rival == shown).Key; }
                UiSound(false);
                foreach (var f in boxes) f();
                Side();
            }, Show);
        }
        // the picked one in view
        int on = list.FindIndex(r => r.File == (step == 0 ? shown : foe)) / cols;
        float room = H - Strip;
        if ((on + 1) * row > room) Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = (int)Math.Min((on - 0.5f) * row, rows * row - room); }).CallDeferred();
    }

    /// Step 1: the duelist's decks in the glass counter, weakest first, cover and name, nothing else. More than fit
    /// (3.0: 17 and up) scroll, glass and all, with a thin gold bar.
    void Decks()
    {
        float x = SideX, w = SideEnd - (Ph ? 0 : 14 * U) - x, mid = x + w / 2;
        // the moonlit little window hangs at the right: the name keeps clear of it
        float nq = Ph ? (Top * W + W - 150) / 2 : mid, nw = 2 * (W - (Ph ? 134 : 224 * U) - nq);
        Edged(Exact(side, Session.Roster.First(r => r.File == shown).Name.ToUpperInvariant(), Title, Ph ? 42 : 60 * U, new Color(1, 0.84f, 0.48f), new Rect2(nq - nw / 2, Ph ? 26 : 50 * U, nw, Ph ? 54 : 68 * U)), Dusk, 12);

        var ds = All.Where(d => d.Rival == shown).ToList();
        int per = Math.Clamp((int)MathF.Round(w / (Ph ? 149 : 194 * U)), 3, 7);
        float cell = w / per, row = GlassRow, lab = row * (Ph ? 53f / 238 : 54f / 276), foot = row - lab - 3, ch = Math.Min(foot - (Ph ? 24 : 27 * U), cell * 0.8f / 0.686f), cw = ch * 0.686f, k = ch / 190;
        float view = GlassEnd - GlassTop; int rows = (ds.Count + per - 1) / per;
        bg.P("glass_y", 0f);
        var content = TouchScroll(side, new Rect2(x - 8, GlassTop, w + 16, view), out var scroll);
        content.CustomMinimumSize = new Vector2(w + 16, rows * row);
        scroll.GetVScrollBar().ValueChanged += v => bg.P("glass_y", (float)v);
        for (int i = 0; i < ds.Count; i++)
        {
            var d = ds[i];
            var root = new Control { Position = new Vector2(8 + i % per * cell, i / per * row), Size = new Vector2(cell, row) };
            content.AddChild(root);
            var stack = Stack(root, d, new Vector2(cell / 2 - 5 * k, foot), ch, out var ring);
            var at = new Rect2(6, foot + 12 * (Ph ? 1 : U), cell - 12, lab - 15 * (Ph ? 1 : U));
            var tag = PaperTag(root, at, 1);
            TagWords(root, d.Name.ToUpperInvariant(), at.GrowIndividual(-3, 0, -3, 0), Ph ? 16 : 17 * U);
            void Show() { bool on = d.Key == mine; foreach (var g in ring) g.Visible = on; stack.Position = new Vector2(0, on ? -8 * k : 0); tag.RegionRect = TagPart(on ? 2 : 1); }
            Show(); cases.Add(Show);
            Click(root, () => { if (leaving || mine == d.Key) return; mine = d.Key; UiSound(false); foreach (var f in cases) f(); });
        }
        if (rows * row > view + 2)
        {
            var bar = new Control { Position = new Vector2(W - (Ph ? 15 : 23 * U), GlassTop + 12), Size = new Vector2(5, view - 24), MouseFilter = MouseFilterEnum.Ignore };
            bar.Draw += () =>
            {
                float all = rows * row, h = bar.Size.Y * view / all, y = (bar.Size.Y - h) * scroll.ScrollVertical / (all - view);
                bar.DrawStyleBox(Box(Colors.White with { A = 0.18f }, default, 0, 2), new Rect2(Vector2.Zero, bar.Size)); bar.DrawStyleBox(Box(Sun, default, 0, 2), new Rect2(0, y, 5, h));
            };
            side.AddChild(bar);
            scroll.GetVScrollBar().ValueChanged += _ => bar.QueueRedraw();
            int on = Math.Max(0, ds.FindIndex(d => d.Key == mine)) / per;
            if ((on + 1) * row > view + 2) Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = (int)Math.Min(on * row, rows * row - view); }).CallDeferred();
        }
        if (!Ph) foreach (int i in new[] { -1, 0, 1 })   // the counter's panelled front
            Plate(side, new Rect2(mid + (i * 324 - 143) * U, GlassEnd + 36 * U, 286 * U, H - GlassEnd - 60 * U), Box(new Color(0.07f, 0.04f, 0.08f, 0.28f), new Color(0.08f, 0.047f, 0.094f, 0.65f), 4 * U, 4));
        float bw = Ph ? w : (lan ? 470 : 340) * U;
        Solid(side, new Rect2(mid - bw / 2, Ph ? H - 14 - CH : 1092 * U, bw, Ph ? CH : 84 * U), lan ? "USE THIS DECK" : "NEXT", lan ? UseForLan : () => Go(1), true, Ph ? 0.36f : 0.42f);
    }

    /// A deck standing up, its cover over your card back, `foot` = the front card's foot. `ring`: what shows only on the picked one.
    Control Stack(Control host, CardDb.RivalDeck d, Vector2 foot, float ch, out Control[] ring)
    {
        float cw = ch * 0.686f, k = ch / 190; var p = foot - new Vector2(cw / 2, ch);
        var c = new Control { MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        var glow = Plate(c, new Rect2(p - new Vector2(4, 4), new Vector2(cw + 8, ch + 8)), Box(Sun, default, 0, 5, (int)Math.Max(10, 16 * k), Sun with { A = 0.55f }));
        for (int b = 3; b >= 1; b--)
        {
            var at = p + new Vector2(b * 4.5f, -b * 2.6f) * k;
            Pic(c, UI.Cosmetics.Back(P.Back, 256), at, new Vector2(cw, ch)).Modulate = new Color(1, 1, 1).Darkened(0.12f * b);
            Plate(c, new Rect2(at, new Vector2(cw, ch)), Box(default, new Color(0.13f, 0.08f, 0.06f), Math.Max(1.3f, 1.6f * k), (int)MathF.Round(cw * 34 / 813)));   // each card's own edge, round like its corners
        }
        Card(c, Db.Get(d.Cover), p + new Vector2(cw, ch) / 2, ch, 0, 0.5f).GetChildren().OfType<TextureRect>().Last().Material = UI.Cosmetics.RoundCard();
        var edge = Plate(c, new Rect2(p - new Vector2(4, 4), new Vector2(cw + 8, ch + 8)), Box(new Color(0, 0, 0, 0), Sun, 4, 5));
        ring = new Control[] { glow, edge };
        return c;
    }

    /// Step 2: the rival at the counter, their own place through the window; the level they play at, your deck on the
    /// counter, SINGLE DUEL or MATCH, START DUEL.
    void Foe()
    {
        int lv = Session.RandomLevel;
        var r = Session.Roster.First(q => q.File == foe);
        room.Night(ViewOf(foe));
        // the rival, down to the counter's edge
        var clip = new Control { Size = new Vector2(W, Ledge + 1), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        side.AddChild(clip);
        // Sartorius's portrait is cut off at its left: that edge goes under the rift
        BehindLedge(clip, r, foe == "sartorius" ? 0 : W * (Ph ? 0.845f : 0.823f), Ledge, Ph ? W < 1300 ? 138 : 40 : 214 * U, Ph ? 116 : 190 * U, CrackX(Ledge));

        // phone: the name beside the rival (Sartorius stands at the left)
        float nw = Ph ? W * 0.2f : W - 40 * U - SideX, nx = !Ph ? SideX : foe == "sartorius" ? W - 44 - nw : Top * W + 44;
        Edged(Exact(side, r.Name.ToUpperInvariant(), Title, Ph ? 42 : 60 * U, new Color(1, 0.84f, 0.48f), new Rect2(nx, Ph ? 34 : 40 * U, nw, Ph ? 50 : 66 * U)), Dusk, 12);
        Edged(Exact(side, $"{Lang.Tr(new OpponentPick("", "", lv).Tier)}  ·  {Lang.Tr("LEVEL")} {lv}", Title, Ph ? 18 : 20 * U, Session.TierColor(lv).Lightened(0.15f), new Rect2(nx, (Ph ? 86 : 110 * U) + (Lang.Code == "ar" ? Ph ? 8 : 12 * U : 0), nw, Ph ? 28 : 30 * U)), Dusk, Ph ? 6 : 10);
        Edged(Exact(side, "YOUR AVERAGE LEVEL", Title, 15 * U, new Color(0.83f, 0.85f, 0.925f), new Rect2(nx, (Ph ? 114 : 142 * U) + (Lang.Code == "ar" ? Ph ? 8 : 12 * U : 0), nw, Ph ? 24 : 26 * U)), Dusk, Ph ? 6 : 8);

        // the deck you picked stands on the counter, its name on the front
        float x = SideX, w = SideEnd - x, th = Ph ? 32 : 36 * U, ty = Ledge + (Ph ? 25 : 32 * U), dh = Ph ? 196 : 232 * U;
        Stack(side, Mine, new Vector2(x + dh * 0.343f - 2, Ledge + (Ph ? 5 : 8 * U)), dh, out _);
        float fs = Ph ? 18 : 18 * U, lw = Math.Min(w * 0.4f, Title.GetStringSize(Lang.Tr("YOU PLAY"), HorizontalAlignment.Left, -1, (int)fs).X + 8);
        Edged(Exact(side, "YOU PLAY", Title, fs, new Color(1, 0.84f, 0.48f), new Rect2(x, ty, lw, th), HorizontalAlignment.Left), Dusk, 6);
        string name = Mine.Name.ToUpperInvariant();
        float ts = Ph ? 20 : 19 * U, tw = Math.Min(w - lw - 16, BodyBold.GetStringSize(Lang.Tr(name), HorizontalAlignment.Left, -1, (int)MathF.Ceiling(ts)).X + 40);
        var at = new Rect2(x + lw + 14, ty, tw, th);
        PaperTag(side, at, 2);
        TagWords(side, name, at.GrowIndividual(-8, 0, -8, 0), ts);

        float sh = Ph ? CH : 88 * U, sy = Ph ? H - 14 - sh : 1056 * U, gh = Ph ? 78 : 72 * U;
        Seg(side, new Rect2(x, Ph ? sy - 10 - gh : 956 * U, w, gh), new PRow("", new[] { "SINGLE DUEL", "MATCH" }, () => Session.Match ? 1 : 0, k => Session.Match = k == 1), false, rich: true);
        Solid(side, new Rect2(x, sy, w, sh), "START DUEL", Start, true, Ph ? 0.36f : 0.4f);
    }

    /// The rival's deck as one you can play, side deck included, under the same copy limits the CPU's decks follow.
    public static Deck Borrow(CardDb.RivalDeck d)
    {
        var (main, extra) = Db.Deck(d.Key);
        var deck = new Deck(d.Name, DeckRules.ForCpu(main), extra) { Cover = d.Cover };
        deck.Side.AddRange(Db.DeckSide(d.Key));
        return deck;
    }

    void UseForLan()
    {
        if (leaving) return;
        leaving = true;
        Lan.RivalDeck = Borrow(Mine);
        Session.MatchDeck = null;
        Transition.Go(this, "res://ui/LanLobby.tscn");
    }

    void Start()
    {
        if (leaving) return;
        leaving = true;
        var deck = Borrow(Mine);
        Session.ModeDeck = deck; Session.Borrowed = Mine.Rival;
        Session.Selected = Array.FindIndex(Session.Roster, r => r.File == foe);
        Session.ModePick = Progression.Pick(foe, Session.Profile, Session.Rng, Session.RandomLevel);
        Session.MatchWins = Session.MatchLosses = 0;
        Session.MatchDeck = Session.Match ? deck.Copy() : null;
        (Session.RivalDeck, Session.RivalSeen) = (null, new CpuSide.Seen());
        Session.RpsCall = true;
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }
}
