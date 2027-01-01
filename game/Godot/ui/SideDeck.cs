using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Side-decking between the duels of a match, in the Deck Builder's hall of the stone tablets (user's pick 2026-12-27, RiftMenu.Shrine.cs). By day
/// the card you point at in the stone tablet, then MAIN and FUSION; at night the score and the Side Deck in a tablet of its own.
/// Pick a card on one side and the cards it can trade with stay bright on the other; picking one of them swaps the two (one-for-one, Fusion only
/// with Fusion). Swaps change the match's copy of the deck (Session.MatchDeck), never the saved deck; a card brought in keeps a gold tab behind
/// it. UNDO SWAPS takes them back. The cards on the screen are made once: a swap moves them, nothing is built again.
/// Screenshot args: `-- --demo [--state=picked|swapped] [--rival=N] [--score=1-0]`.
public partial class SideDeck : RiftMenu
{
    /// A card on the screen. `From`: where it lay when the screen opened.
    sealed class Tile
    {
        public CardData D = null!; public bool Side, From, On, Came, Dim;
        public Control Root = null!; public ColorRect Veil = null!;
        public Rect2 Home;
    }
    Deck deck = null!, start = null!;
    Tile? pick;
    readonly List<Tile> tiles = new();
    Func<int, Rect2> mainAt = null!, fusionAt = null!, sideAt = null!;   // where the n-th card of each part lies
    TabletCard? tablet;   // PC
    Control startBtn = null!, undoBtn = null!;
    Rect2 toldAt;   // the line over START
    static readonly Color FusionInk = new(0.42f, 0.23f, 0.58f);

    protected override int ItemCount => 1;
    protected override void OnBack() { if (pick != null) Choose(pick); }
    public override void _Input(InputEvent e) { if (e is InputEventMouseMotion) tablet?.Moved(); base._Input(e); }

    protected override void Build()
    {
        DemoMatch();
        deck = Session.MatchDeck ??= (Lan.On ? Lan.MyDeck : Session.ModeDeck ?? Session.Playing)!.Copy();
        start = deck.Copy();
        if (TouchInput.Phone) PhoneBuild(); else PcBuild();
        foreach (var (ids, side) in new[] { (deck.Main, false), (deck.Extra, false), (deck.Side, true) }) foreach (int i in ids) Make(Db.Get(i), side);
        Settle(false);
        tablet?.Show(Db.Get(deck.Side.Count > 0 ? deck.Side[0] : deck.Main[0]));

        if (Lan.On && OS.GetCmdlineUserArgs().Contains("--lanready")) { GD.Print($"lan: side deck at {Lan.Wins}-{Lan.Losses}"); GetTree().CreateTimer(1.5).Timeout += Next; }   // dev: LAN autoplay runs on
        var st = Demo.Arg("state");
        if (st is "picked" or "swapped" && deck.Side.Count > 0) GetTree().CreateTimer(0.6).Timeout += () =>
        {
            var s = Db.Get(deck.Side.First(i => !Db.Get(i).IsFusion));
            Pick(s, true);
            if (st == "swapped") GetTree().CreateTimer(0.3).Timeout += () => Pick(Db.Get(deck.Main.First(i => Db.Get(i).Kind == s.Kind)), false);
        };
    }

    /// Screenshots: a match at 1-0 against Kaiba with a dozen Side Deck cards.
    static void DemoMatch()
    {
        if (!Demo.On) return;
        Demo.Ensure();
        Session.Selected = int.TryParse(Demo.Arg("rival", "1"), out var r) ? r : 1;
        var sc = Demo.Arg("score", "1-0").Split('-');
        Session.Match = true; Session.MatchWins = int.Parse(sc[0]); Session.MatchLosses = int.Parse(sc[1]);
        var m = Session.Playing!.Copy();
        foreach (var c in Db.ByIdx.Values.Where(c => Session.Profile.Count(c.Idx) > 0 && (c.IsTrap || c.IsSpell)).OrderBy(c => c.Name))
            if (m.Side.Count < 12) DeckRules.Add(m, c, Session.Profile, side: true);
        Session.MatchDeck = m;
    }

    // ---------------------------------------------------------------- layout

    void PcBuild()
    {
        Rift(0.668f, 0.652f);
        var nt = new Rect2(1306 * Sx, 158 * Sy, 574 * Sx, 866 * Sy);
        Shrine(nt);
        Tablet(this, nt, true);
        tablet = new TabletCard(this);
        var t = Put(this, "SIDE DECK", Title, 40, Ink, new Vector2(60, BackAt.Y), new Vector2(0, BackD));   // where every screen's title is
        t.VerticalAlignment = VerticalAlignment.Center;
        if (t.Size.Y > BackD) t.Position -= new Vector2(0, (t.Size.Y - BackD) / 2);
        Hair(this, new Vector2(62, BackAt.Y + BackD - 2), 140, GoldC);

        Day(new Rect2(540 * Sx, 134 * Sy, 686 * Sx, 896 * Sy), 34, 24 * Sy, 8, 6, 9, 50, 19);
        float mid = nt.GetCenter().X;
        Score(new Rect2(nt.Position.X, 62 * Sy - 32, nt.Size.X, 64), 48, new Rect2(nt.Position.X, 122 * Sy - 14, nt.Size.X, 28), 17);
        Night(new Rect2(nt.Position.X + 46, nt.Position.Y + 34 * Sy, nt.Size.X - 92, nt.Size.Y - 34 * Sy - 40), 38, 18, 19);

        float y = 1134 * Sy; toldAt = new Rect2(nt.Position.X, 1065 * Sy - 15, nt.Size.X, 30);
        undoBtn = Solid(this, new Rect2(mid - 278, y - 28, 250, 56), "UNDO SWAPS", Reset, false);
        startBtn = Solid(this, new Rect2(mid - 12, y - 35, 300, 70), Lang.F("START DUEL {0}", Duel1), Next, true);
    }
    static (int Won, int Lost, string Them) At => Lan.On ? (Lan.Wins, Lan.Losses, Lan.TheirName) : (Session.MatchWins, Session.MatchLosses, Session.Rival.Name.ToUpperInvariant());
    static int Duel1 => At.Won + At.Lost + 1;

    /// MAIN and FUSION in `r`, one card size: the largest with which every card is in view (Main Decks go up to 80 cards). A swap never changes how many
    /// there are. Many Fusions lie over each other in one row where the cards would get smaller than `least`.
    void Day(Rect2 r, float head, float gap, int cols, float g, float under, float least, int size)
    {
        int n = Math.Max(deck.Main.Count, DeckRules.MinMain), f = deck.Extra.Count; bool pile = false; float cw, step, row; int rows;
        for (int first = cols; ; cols++)
        {
            step = (r.Size.X + g) / cols; cw = step - g; row = cw * 1.458f + (under > 8 ? Math.Max(under, cw * 0.17f) : under); rows = (n + cols - 1) / cols;
            if (2 * head + gap + (rows + (pile ? 1 : Math.Max(1, (f + cols - 1) / cols))) * row <= r.Size.Y || cw < 24) break;
            if (cw < least && !pile) { pile = true; cols = first - 1; }
        }
        float x = r.Position.X, y = r.Position.Y; var sz = new Vector2(cw, cw * 1.458f); int c = cols;
        void Head(string name, int count, Color ink, float at)
        {
            Edged(Exact(this, name, Title, size, ink, new Rect2(x, at, r.Size.X * 0.7f, head - 4), HorizontalAlignment.Left), Sheet, 6);
            Edged(Exact(this, $"{count}", Title, size + 1, ink, new Rect2(x + r.Size.X * 0.75f, at, r.Size.X * 0.25f, head - 4), HorizontalAlignment.Right), Sheet, 6);
        }
        Head("MAIN", deck.Main.Count, StoneInk, y); y += head;
        float my = y, fy = y + rows * row + gap + head, fs = pile ? Math.Min(step, (r.Size.X - cw) / Math.Max(1, f - 1)) : step; int fc = pile ? 999 : c;
        Head("FUSION", f, FusionInk, fy - head);
        mainAt = i => new Rect2(new Vector2(x + i % c * step, my + i / c * row), sz);
        fusionAt = i => new Rect2(new Vector2(x + i % fc * fs, fy + i / fc * row), sz);
        if (f == 0) Plate(this, fusionAt(0), Box(new Color(0.54f, 0.4f, 0.22f, 0.16f), default, 0, 5));
    }

    /// The Side Deck's 15 places in `r`, as large as they fit, and its name over them.
    void Night(Rect2 r, float head, float under, int size)
    {
        NightText(this, "SIDE", Title, size, Teal, new Rect2(r.Position, new Vector2(r.Size.X * 0.64f, head - 6)), HorizontalAlignment.Left);
        NightText(this, Ltr($"{deck.Side.Count} / {DeckRules.MaxSide}"), Title, size + 1, Teal, new Rect2(r.Position.X + r.Size.X * 0.66f, r.Position.Y, r.Size.X * 0.34f, head - 6), HorizontalAlignment.Right);
        float h = r.Size.Y - head, cw = 0, row = 0; int cols = 0;
        for (int c = 3; c <= 8; c++)
        {
            int rows = (DeckRules.MaxSide + c - 1) / c; float w = Math.Min((r.Size.X - (c - 1) * 6) / c, (h - (rows - 1) * Math.Min(under, 8)) / rows / 1.458f);
            if (w > cw) (cw, cols, row) = (w, c, w * 1.458f + (rows > 1 ? Math.Min(under, (h - rows * w * 1.458f) / (rows - 1)) : 0));
        }
        float step = Math.Min((r.Size.X - cw) / (cols - 1), cw * 1.35f), x = r.Position.X + (r.Size.X - (cols - 1) * step - cw) / 2, y = r.Position.Y + head;
        sideAt = i => new Rect2(x + i % cols * step, y + i / cols * row, cw, cw * 1.458f);
        var bed = new Control { MouseFilter = MouseFilterEnum.Ignore }; var soft = Box(Teal with { A = 0.1f }, default, 0, 5);
        bed.Draw += () => { for (int i = 0; i < DeckRules.MaxSide; i++) bed.DrawStyleBox(soft, sideAt(i)); };
        AddChild(bed);
    }

    /// The match so far: you, the two numbers in gold, the rival; under it BEST OF 3 (and in a LAN LIMITED match today's rule).
    void Score(Rect2 r, int size, Rect2 under, int small)
    {
        var (won, lost, them) = At; string s = $"{won} – {lost}";
        float d = Title.GetStringSize(s, HorizontalAlignment.Left, -1, size).X / 2 + size * (r.Size.X < 460 ? 0.28f : 0.5f), w = r.Size.X / 2 - d; var c = r.GetCenter();
        NightText(this, Ltr(s), Title, size, NightGold, new Rect2(c.X - d, r.Position.Y, 2 * d, r.Size.Y));
        void Name(string who, float x, HorizontalAlignment a)
        {
            float n = size * 0.58f; float Wide(string q) => Title.GetStringSize(q, HorizontalAlignment.Left, -1, (int)n).X;
            if (Wide(who) <= w || !who.Contains(' ')) { NightText(this, who, Title, n, Night1, new Rect2(x, r.Position.Y, w, r.Size.Y), a); return; }
            int cut = Enumerable.Range(1, who.Length - 2).Where(i => who[i] == ' ').MinBy(i => Math.Max(Wide(who[..i]), Wide(who[(i + 1)..])));   // a long name in two lines
            while (n > 15 && Math.Max(Wide(who[..cut]), Wide(who[(cut + 1)..])) > w) n--;   // both lines in one size and font
            float h = n * 1.12f;
            NightText(this, who[..cut], Title, n, Night1, new Rect2(x, c.Y - h, w, h), a); NightText(this, who[(cut + 1)..], Title, n, Night1, new Rect2(x, c.Y, w, h), a);
        }
        Name(Settings.PlayerName.ToUpperInvariant(), r.Position.X, HorizontalAlignment.Right); Name(them, c.X + d, HorizontalAlignment.Left);
        NightText(this, Kind, Title, small, Night2, under);
    }

    // ---------------------------------------------------------------- cards

    static readonly StyleBoxFlat shade = Box(new Color(0.08f, 0.05f, 0.14f, 0.3f), default, 0, 4, 7, new Color(0.08f, 0.05f, 0.14f, 0.35f), new Vector2(2, 5)),
        lit = Box(new Color(1, 0.78f, 0.29f), default, 0, 9, 14, new Color(1, 0.75f, 0.24f, 0.7f));

    void Make(CardData d, bool side)
    {
        var root = new Control(); var t = new Tile { D = d, Side = side, From = side, Root = root };
        root.Draw += () =>
        {
            var all = new Rect2(Vector2.Zero, root.Size); float w = root.Size.X, tab = Math.Max(8, w * 0.15f);
            root.DrawStyleBox(shade, all);
            if (t.Came) root.DrawStyleBox(tabBox, new Rect2(w * 0.12f, root.Size.Y - 10, w * 0.76f, 10 + tab));   // it looks out from behind the card
            if (t.On) root.DrawStyleBox(lit, all.Grow(Math.Max(4, w * 0.05f)));
        };
        AddChild(root);
        var pic = Pic(root, CardArt.Small(d), Vector2.Zero, Vector2.One);
        root.AddChild(t.Veil = new ColorRect { Visible = false, MouseFilter = MouseFilterEnum.Ignore });
        root.Resized += () => { pic.Size = t.Veil.Size = root.Size; root.PivotOffset = root.Size / 2; root.QueueRedraw(); };
        tiles.Add(t);
        if (TouchInput.Phone)   // no hover on a phone: tap picks / swaps, hold reads the card
        {
            TapHold(root, () => Choose(t), () => PSheet(d), this);
            return;
        }
        Click(root, () => Choose(t), h =>
        {
            root.ZIndex = h ? 3 : t.On ? 2 : 0;
            Ink_.Only(this, root, "hov").TweenProperty(root, "scale", h ? new Vector2(1.07f, 1.07f) : Vector2.One, 0.12);
            if (h) tablet!.Point(d, root.GlobalPosition.X); else tablet!.Off();
        });
        root.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } mb && mb.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp) tablet!.Scroll(mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1); };
    }

    static List<Tile> Sorted(IEnumerable<Tile> l) => l.OrderBy(t => t.D.Kind).ThenByDescending(t => t.D.Level).ThenByDescending(t => t.D.Atk).ThenBy(t => t.D.Name).ToList();

    /// Every card to its place, bright or dark, with its marks. `cross`: the two that have just been swapped, they fly in an arc.
    void Settle(bool live, params Tile[] cross)
    {
        // brought in: as many copies as the deck has more of than when the screen opened, those that really came first
        foreach (var g in tiles.Where(t => !t.Side).GroupBy(t => t.D.Idx))
        {
            int more = g.Count() - tiles.Count(t => !t.From && t.D.Idx == g.Key), k = 0;
            foreach (var t in g.OrderByDescending(t => t.From)) Mark(t, k++ < more);
        }
        foreach (var t in tiles) if (t.Side) Mark(t, false);
        foreach (var (l, at) in new[] { (Sorted(tiles.Where(t => !t.Side && !t.D.IsFusion)), mainAt), (Sorted(tiles.Where(t => !t.Side && t.D.IsFusion)), fusionAt), (Sorted(tiles.Where(t => t.Side)), sideAt) })
            for (int i = 0; i < l.Count; i++) { l[i].Home = at(i); if (at == fusionAt) MoveChild(l[i].Root, -1); }   // piled Fusions lie in their order
        Show(live, cross);
    }
    static void Mark(Tile t, bool came) { if (t.Came == came) return; t.Came = came; t.Root.QueueRedraw(); }

    void Show(bool live, params Tile[] cross)
    {
        foreach (var t in tiles)
        {
            bool dim = Barred(t.D, t.Side) || pick is { } k && (t.Side == k.Side ? t != k : t.D.IsFusion != k.D.IsFusion || !(t.Side ? Fair(k.D, t.D) : Fair(t.D, k.D)));
            if (dim != t.Dim || !live)
            {
                t.Dim = dim; var full = t.Side ? new Color(0.043f, 0.055f, 0.188f, 0.62f) : new Color(0.945f, 0.89f, 0.76f, 0.74f);   // the night, or the wall's own colour
                t.Veil.Visible = true;
                if (!live) { t.Veil.Color = full with { A = dim ? full.A : 0 }; t.Veil.Visible = dim; }
                else { t.Veil.Color = full with { A = t.Veil.Color.A }; var tw = Ink_.Only(this, t.Veil); tw.TweenProperty(t.Veil, "color:a", dim ? full.A : 0f, 0.15); if (!dim) tw.TweenCallback(Callable.From(t.Veil.Hide)); }
            }
            bool on = t == pick;
            if (on != t.On) { t.On = on; t.Root.QueueRedraw(); if (on) t.Root.ZIndex = 2; else if (!cross.Contains(t)) t.Root.ZIndex = 0; }
            var to = new Rect2(t.Home.Position - new Vector2(0, on ? t.Home.Size.X * 0.1f : 0), t.Home.Size);
            if (!live) { t.Root.Position = to.Position; t.Root.Size = to.Size; t.Root.SetMeta("to", to); continue; }
            if (t.Root.GetMeta("to").AsRect2() == to) continue;
            t.Root.SetMeta("to", to);
            var go = Ink_.Only(this, t.Root, "go");
            if (cross.Contains(t))
            {
                var a = new Rect2(t.Root.Position, t.Root.Size); var mid = (a.Position + to.Position) / 2 + new Vector2(0, -140); var r = t.Root; r.ZIndex = 5;
                go.TweenMethod(Callable.From<float>(v => { r.Size = a.Size.Lerp(to.Size, v); r.Position = (1 - v) * (1 - v) * a.Position + 2 * (1 - v) * v * mid + v * v * to.Position; }), 0f, 1f, 0.42).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                go.TweenCallback(Callable.From(() => r.ZIndex = 0));
            }
            else   // the size too: it may have been caught in flight by the next swap
            {
                var (kind, time) = on ? (Tween.TransitionType.Back, 0.15) : (Tween.TransitionType.Cubic, 0.28); go.SetParallel().SetTrans(kind).SetEase(Tween.EaseType.Out);
                go.TweenProperty(t.Root, "position", to.Position, time); go.TweenProperty(t.Root, "size", to.Size, time);
            }
        }
        bool can = !ready && tiles.Any(t => t.Came);
        undoBtn.Modulate = new Color(1, 1, 1, can ? 1 : 0.42f); undoBtn.MouseFilter = can ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore;
    }

    // ---------------------------------------------------------------- today's rule (a LAN LIMITED match, 2026-12-26)

    static bool Ruled => Lan.On && Lan.Mode == Lan.Kind.Limited;
    static string Kind => Lang.Tr("BEST OF 3") + (Ruled ? "  ·  " + Lang.Tr(Lan.Rule.Name) : "");
    /// Whether the deck still keeps to the rule with `inCard` in for `outCard`.
    bool Fair(CardData outCard, CardData inCard)
    {
        if (!Ruled) return true;
        var cards = deck.Main.Concat(deck.Extra).ToList();
        cards.Remove(outCard.Idx); cards.Add(inCard.Idx);
        return Lan.Keeps(cards);
    }
    /// A Side Deck card that may not come in for any card: it stays dark.
    bool Barred(CardData d, bool side) => Ruled && side && !deck.Main.Concat(deck.Extra).Distinct().Select(Db.Get).Any(c => c.IsFusion == d.IsFusion && Fair(c, d)) && deck.Main.Concat(deck.Extra).Any(i => Db.Get(i).IsFusion == d.IsFusion);
    ulong sayUntil;
    void Refuse(Tile t) { Shake(t); sayUntil = Time.GetTicksMsec() + 2500; }

    // ---------------------------------------------------------------- picking and swapping

    void Pick(CardData d, bool side) => Choose(tiles.First(t => t.D == d && t.Side == side));   // screenshots and tests

    /// First pick: the card rises in gold light, and on the other side only the cards it can trade with stay bright. Second pick on the other side
    /// swaps; picking it again drops it.
    void Choose(Tile t)
    {
        if (ready) return;   // LAN: your deck was already sent
        if (pick is { } p && p.Side != t.Side)
        {
            var (o, i) = t.Side ? (p, t) : (t, p);
            if (!Fair(o.D, i.D)) { Refuse(t); return; }
            if (!DeckRules.Swap(deck, o.D, i.D)) { Shake(t); return; }
            UiSound(true);
            (o.Side, i.Side, pick) = (true, false, null);
            Settle(true, o, i);
            return;
        }
        if (Barred(t.D, t.Side)) { Refuse(t); return; }
        UiSound(false);
        pick = pick == t ? null : t;
        Show(true);
    }

    void Shake(Tile t)
    {
        var c = t.Root; float x = c.GetMeta("to").AsRect2().Position.X; var tw = Ink_.Only(this, c, "shake");
        for (int i = 0; i < 3; i++) { tw.TweenProperty(c, "position:x", x + 6, 0.04); tw.TweenProperty(c, "position:x", x - 6, 0.04); }
        tw.TweenProperty(c, "position:x", x, 0.04);
    }

    void Reset()
    {
        if (ready) return;
        deck.Main.Clear(); deck.Main.AddRange(start.Main);
        deck.Extra.Clear(); deck.Extra.AddRange(start.Extra);
        deck.Side.Clear(); deck.Side.AddRange(start.Side);
        pick = null;
        var back = tiles.Where(t => t.Side != t.From).ToArray();
        foreach (var t in back) t.Side = t.From;
        Settle(true, back);
    }

    void Next()
    {
        if (!Lan.On) { if (Session.Tour?.Now != null) Session.Save(); Transition.Go(this, "res://ui/field/DuelField.tscn"); return; }
        if (ready) return;
        ready = true;   // the swaps are final: your deck goes to the opponent
        pick = null; Show(true);
        startBtn.Visible = false;
        NightText(this, Lang.F("WAITING FOR {0}…", Lan.TheirName), Title, TouchInput.Phone ? 27 : 22, Night1, new Rect2(startBtn.Position, startBtn.Size));
        Lan.SendDeck();
        Pump();
    }

    // ---------------------------------------------------------------- LAN match (2026-11-30)
    // Straight from here to the next duel, no lobby in between (playtest: it felt like starting over): START sends
    // your deck; once both did, the host deals and both open the field. A hang-up drops you to the lobby.

    bool ready, theyReady, going;
    Label? told;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Lan.On && !going) Pump();
    }

    void Pump()
    {
        var link = Lan.Link!;
        while (!going && link.TryRead(out var m))
        {
            if (m.T == "bye") { Leave(); return; }
            if (m.T == "deck")
            {
                if (!Lan.Sane(m.Main ?? Array.Empty<int>(), m.Extra ?? Array.Empty<int>())) { Leave("Your opponent's deck could not be read."); return; }
                if (!Lan.Keeps(m.Main!.Concat(m.Extra!))) { Leave(Lan.Broke); return; }
                (Lan.TheirMain, Lan.TheirExtra, theyReady) = (m.Main!, m.Extra!, true);
            }
            else if (m.T == "setup" && !link.IsHost) { (Lan.Seed, Lan.First, Lan.DupKey) = (m.Seed, m.First, m.Deck ?? ""); Go(); return; }
        }
        if (link.Closed) { Leave(); return; }
        if (ready && theyReady && link.IsHost) { Lan.Deal(); Go(); return; }
        bool no = Time.GetTicksMsec() < sayUntil; string say = no ? "Today's rule doesn't allow this card." : theyReady && !ready ? Lang.F("{0} IS READY", Lan.TheirName) : "";
        if ((told?.Text ?? "") == say) return;
        told?.Hide(); told?.QueueFree();   // a new one, sized for what it says
        told = say == "" ? null : NightText(this, say, BodyBold, 22, no ? Night1 : NightGold, toldAt);
    }

    void Go()
    {
        going = true;
        Lan.Begin();
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }

    void Leave(string why = "")
    {
        going = true;
        Lan.Parting = why;
        Lan.Close();
        Transition.Go(this, "res://ui/LanLobby.tscn");
    }
}
