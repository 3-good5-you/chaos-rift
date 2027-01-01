using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Deck Builder, opened from Your Decks, in the same hall of the stone tablets (user's pick 2026-12-26, RiftMenu.Shrine.cs). By day the card
/// you point at in the stone tablet (left; card and letters always one size, a long text scrolls) and your cards beside it under search,
/// kinds and FILTERS; at night only the deck: MAIN, SIDE and FUSION. Left-click adds a copy (Fusion monsters go to the Fusion Deck),
/// right-click takes one out, dragging moves a card between your cards, the Main Deck and the Side Deck. A plate on your cards counts the
/// copies already in the deck. Adding a card offers what it needs (Fusion materials, Ritual Spell).
/// Edits are a working copy until SAVE. `-- --demo`.
public partial class DeckBuilder : RiftMenu
{
    /// The deck to edit (set by Your Decks); null = the deck in use.
    public static Deck? Editing;

    /// A deck for one game mode only (Limited Duel, opened from LimitedHall or the LAN lobby): built from `Pool` (a pretend collection with the
    /// mode's rule applied), never saved or exported; USE THIS DECK puts it in Session.ModeDeck and goes to `Next`.
    public sealed record TempBuild(string Name, string Rule, Profile Pool, bool ForLan)
    {
        public string Next => ForLan ? Home : "res://ui/RivalSelect.tscn";
        public string Home => ForLan ? "res://ui/LanLobby.tscn" : "res://ui/LimitedHall.tscn";
        public string Go => ForLan ? "USE THIS DECK" : "START DUEL";
    }
    public static TempBuild? Temp;
    /// The builder for a Limited rule: your own cards that it allows, at most as many copies as it allows.
    public static TempBuild ForRule(Modes.Rule rule, bool lan)
    {
        var pool = new Profile();
        foreach (var (idx, n) in Session.Profile.Owned)
            if (n > 0 && rule.Allowed(Db.Get(idx))) pool.Owned[idx] = Math.Min(n, Modes.MaxCopies(rule));
        return new TempBuild("LIMITED DECK", rule.Name, pool, lan);
    }
    static new Profile P => Temp?.Pool ?? Session.Profile;
    Deck source = null!, deck = null!;
    CardBrowser browser = null!;
    Control zones = null!;
    Label? legal;   // why it can't be played, or else that it isn't saved
    TabletCard tablet = null!;   // the card pointed at
    LineEdit nameEdit = null!;
    TextureRect cover = null!;
    float dx, dw;
    int justAdded = -1;

    bool Dirty => !deck.SameAs(source);

    protected override string? MusicPath => Md("solo_24");

    protected override void OnBack()
    {
        if (toast != null) { CloseToast(); return; }
        if (CloseSheet != null) { CloseSheet(); return; }
        if (!Dirty || Temp != null) { Leave(); return; }
        Ask("Unsaved changes.", ("SAVE", () => { if (Save()) Leave(); }), ("DISCARD", Leave));
    }

    void Leave() => Transition.Go(this, Temp?.Home ?? "res://ui/DeckSelect.tscn");

    protected override void Build()
    {
        Demo.Ensure();
        source = Temp != null ? new Deck(Temp.Name) : Editing ?? Session.Playing ?? Session.Decks.FirstOrDefault() ?? AddNew();
        if (Temp != null && Session.ModeDeck != null) { source = Session.ModeDeck; }   // rebuilding: start from the deck you made
        deck = source.Copy();
        if (TouchInput.Phone) { PhoneBuild(); return; }
        Rift(0.658f, 0.642f);
        Shrine();
        dx = 1306 * Sx; dw = 572 * Sx;   // the deck on the right
        // anything dropped on the light side goes back to your cards
        var leftDrop = new Control { Size = new Vector2(CrackX(H) - 20, H), MouseFilter = MouseFilterEnum.Pass };
        AddChild(leftDrop);
        Wire(leftDrop, 'c', null);
        tablet = new TabletCard(this) { Made = text => Wire(text, 'c', null) };   // a card dropped on its text goes back too
        TopBack(this);

        var owned = Db.ByIdx.Values.Where(d => P.Count(d.Idx) > 0 && d.Name.Length > 0).ToList();
        browser = new CardBrowser(this, new Rect2(534 * Sx, 142 * Sy, 658 * Sx, 890 * Sy), 96, () => owned, new[] { "NAME", "ATK", "DEF", "LEVEL" })
        { Plate = new Rect2(HeadX, 52, 1196 * Sx - HeadX, 60), Foot = 1130 * Sy, GroupKinds = true, ReleaseClick = true };
        Wire(browser.Grid, 'c', null);
        browser.Decorate = (hit, d, size) =>
        {
            if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); });
            Wire(hit, 'c', d);
        };
        browser.Faded = d => !DeckRules.CanAdd(deck, d, P) && !DeckRules.CanAdd(deck, d, P, side: true);
        browser.Picked = d => Add(d, false);
        browser.Right = TakeOut;
        browser.Behind = (d, card, live) => InDeck(card, deck.Copies(d.Idx), live);
        browser.Hovered = d => tablet.Point(d, browser.PlaceOf(d).X);
        browser.Unhovered = tablet.Off;
        browser.Wheel = tablet.Scroll;
        browser.Refresh();

        // Limited (Temp): no cover, no name (user 2026-11-17): the rule instead
        if (Temp == null)
        {
            var coverHit = new Control { Position = new Vector2(dx, 52 * Sy), Size = new Vector2(68, 68), TooltipText = "Choose the cover card" };
            AddChild(coverHit);
            var rim = Plate(coverHit, new Rect2(Vector2.Zero, coverHit.Size), Box(GoldC, default, 0, 6));
            cover = Pic(coverHit, null, new Vector2(3, 3), new Vector2(62, 62));
            Click(coverHit, CoverPick, h => { cover.SelfModulate = h ? new Color(1.15f, 1.15f, 1.15f) : Colors.White; rim.SelfModulate = h ? new Color(1.25f, 1.25f, 1.2f) : Colors.White; });
            nameEdit = NameField(this, deck.Name, new Rect2(dx + 80, 52 * Sy + 7, dw - 80, 54), 34, HorizontalAlignment.Left);
            nameEdit.TextChanged += t => { if (t.Trim().Length > 0) deck.Name = t.Trim(); Told(); };
        }
        else
        {
            NightText(this, Temp.Rule, Title, 28, NightGold, new Rect2(dx, 44 * Sy, dw, 40), HorizontalAlignment.Left);
            var text = Lang.Duel(Modes.LimitedRules.First(x => x.Name == Temp.Rule).Text); int n = 19;
            while (n > 15 && Body.GetStringSize(text, HorizontalAlignment.Left, -1, n).X > dw) n--;   // one line, or else two
            while (n > 13 && Body.GetMultilineStringSize(text, HorizontalAlignment.Left, dw, n).Y > 44) n--;
            var l = Edged(Kit.Put(this, text, Body, n, Night1, new Vector2(dx, 44 * Sy + (Lang.Code == "ar" ? 44 : 38)), new Vector2(dw, 46), HorizontalAlignment.Left, wrap: true), NightEdge, 7);
            l.Size = new Vector2(dw, 46); l.MouseFilter = MouseFilterEnum.Ignore;
        }
        zones = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(zones);
        // actions bottom right (user 2026-11-17)
        float fy = 1130 * Sy, end = dx + dw;
        if (Temp != null) Solid(this, new Rect2(end - 330, fy - 33, 330, 66), Temp.Go, UseTemp, true);
        else
        {
            Solid(this, new Rect2(end - 210, fy - 33, 210, 66), "SAVE", () => Save(), true);
            Solid(this, new Rect2(end - 210 - 16 - 210, fy - 28, 210, 56), "REVERT", () => { deck = source.Copy(); nameEdit.Text = deck.Name; nameEdit.EmitSignal(LineEdit.SignalName.TextChanged, deck.Name); Changed(); }, false);
        }
        Changed();
        if (deck.CoverCard() is >= 0 and var cv0) ShowCard(Db.Get(cv0)); else if (owned.Count > 0) ShowCard(owned[0]);
        if (Film.On) FilmDeck();
    }

    /// Limited: the deck must be legal against the pool; then it is played, never saved.
    void UseTemp()
    {
        var why = DeckRules.Problem(deck, P);
        if (why != null) { Ask(Lang.Duel(why)); return; }
        LimitedHall.Built = deck.Copy();
        if (Temp!.ForLan) Lan.LimitedDeck = LimitedHall.Built; else Session.ModeDeck = LimitedHall.Built;
        Transition.Go(this, Temp!.Next);
    }

    static Deck AddNew() => new("New Deck");   // joins Session.Decks on SAVE, never before

    // ---------------------------------------------------------------- edits

    void Add(CardData d, bool side)
    {
        if (!DeckRules.Add(deck, d, P, side)) { Ask(Why(d, side)); return; }
        justAdded = d.Idx;
        UiSound(false);
        Changed();
        if (!side) OfferMaterials(d);
    }

    string Why(CardData d, bool side)
    {
        if (deck.Copies(d.Idx) >= P.Count(d.Idx)) return Lang.F("You have {0} {1} and they're all in the deck.", P.Count(d.Idx), d.Name);
        if (deck.CopiesNamed(d.Name) >= DeckRules.Limit(d)) return Lang.F("{0}: {1} copies at most.", d.Name, DeckRules.Limit(d));
        return side ? Lang.F("The Side Deck holds {0} cards.", DeckRules.MaxSide) : Lang.F("The Main Deck holds {0} cards.", DeckRules.MaxMain);
    }

    void OfferMaterials(CardData d)
    {
        var missing = DeckRules.MissingMaterials(deck, d);
        if (missing.Count == 0) return;
        var names = string.Join(", ", missing.GroupBy(m => m.Name).Select(g => g.Count() > 1 ? $"{Lang.Tr(g.Key)} ×{g.Count()}" : Lang.Tr(g.Key)));
        bool any = missing.Any(m => Db.ByName[m.Name].Any(c => DeckRules.CanAdd(deck, c, P)));
        if (any) Ask(Lang.F("{0} needs {1}.", d.Name, names), ("ADD", () => { CloseToast(); var f = DeckRules.AddMaterials(deck, d, P); Changed(); if (f.Count > 0) Ask(Lang.F("Not in your cards: {0}.", string.Join(", ", f.Select(x => Lang.Tr(x.Name)).Distinct()))); }), ("SKIP", CloseToast));
        else Ask(Lang.F("{0} needs {1}. Not in your cards.", d.Name, names));
    }

    /// What the deck still needs, or that it isn't saved yet.
    void Told()
    {
        if (TouchInput.Phone) return;
        var (say, bad) = Need();
        if (legal?.Text == say) return;
        legal?.QueueFree();   // a new one, sized for what it says
        legal = NightText(this, say, Body, 19, bad ? NightRed : NightGold, new Rect2(dx + dw * 0.3f, 138 * Sy, dw * 0.6f, 28));   // on MAIN's line
    }
    (string Say, bool Bad) Need() => DeckRules.Problem(deck, P) is { } why ? (Lang.Duel(why), true) : (Dirty && Temp == null ? "UNSAVED CHANGES" : "", false);

    bool Save(bool force = false)
    {
        // a deck under 40 cards can't be saved (user 2026-11-17)
        if (deck.Main.Count < DeckRules.MinMain) { Ask(Lang.F("The Main Deck needs at least {0} cards.", DeckRules.MinMain)); return false; }
        var bare = DeckRules.FusionsMissingMaterials(deck);
        if (bare.Count > 0 && !force)
        {
            Ask(Lang.F("Materials missing for {0}.", string.Join(", ", bare.Select(f => f.Name))),
                ("ADD", () => { CloseToast(); foreach (var f in bare) DeckRules.AddMaterials(deck, f, P); Changed(); }),
                ("SAVE ANYWAY", () => { CloseToast(); Save(true); }));
            return false;
        }
        source.Name = deck.Name; source.Cover = deck.Cover;
        source.Main.Clear(); source.Main.AddRange(deck.Main);
        source.Extra.Clear(); source.Extra.AddRange(deck.Extra);
        source.Side.Clear(); source.Side.AddRange(deck.Side);
        if (!Session.Decks.Contains(source)) Session.Decks.Add(source);
        Session.Playing ??= source;
        Session.Save();
        Flash("SAVED");
        Told();
        return true;
    }

    /// Right-click on one of your cards: one copy leaves the deck (Main / Fusion first, then the Side Deck).
    void TakeOut(CardData d)
    {
        if (!DeckRules.Remove(deck, d) && !DeckRules.Remove(deck, d, true)) return;
        UiSound(false); Changed();
    }

    public override void _Input(InputEvent e) { if (e is InputEventMouseMotion) tablet?.Moved(); base._Input(e); }
    void ShowCard(CardData d) => tablet.Show(d);

    // ---------------------------------------------------------------- drag and drop

    /// Make `c` part of the drag-and-drop: it accepts drops for `zone` ('c' your cards, 'm' Main, 's' Side, 'x'
    /// Fusion), and with a card it can be picked up from there.
    void Wire(Control c, char zone, CardData? d) => c.SetDragForwarding(
        Callable.From<Vector2, Variant>(_ =>
        {
            if (d == null) return default;
            var ghost = new Control();
            Pic(ghost, CardArt.Small(d), new Vector2(-45, -66), new Vector2(90, 131)).Modulate = new Color(1, 1, 1, 0.85f);
            c.SetDragPreview(ghost);
            return $"{zone}{d.Idx}";
        }),
        Callable.From<Vector2, Variant, bool>((_, data) => data.VariantType == Variant.Type.String && Group(data.AsString()[0]) != Group(zone)),
        Callable.From<Vector2, Variant>((_, data) => Drop(data.AsString(), zone)));

    static char Group(char zone) => zone == 'x' ? 'm' : zone;   // Main and Fusion are one place: the card knows which

    void Drop(string data, char to)
    {
        char from = Group(data[0]); to = Group(to);
        var d = Db.Get(int.Parse(data[1..]));
        if (from == 'c') { Add(d, to == 's'); return; }
        bool ok = to == 'c' ? DeckRules.Remove(deck, d, from == 's') : DeckRules.Move(deck, d, to == 's');
        if (!ok) { Ask(to == 's' ? Lang.F("The Side Deck holds {0} cards.", DeckRules.MaxSide) : Lang.F("The Main Deck holds {0} cards.", DeckRules.MaxMain)); return; }
        if (to != 'c') justAdded = d.Idx;
        UiSound(false); Changed();
    }

    // ---------------------------------------------------------------- the deck: MAIN, SIDE, FUSION

    static List<CardData> Sorted(IEnumerable<int> ids) => ids.Select(CardDb.Shared.Get).OrderBy(c => c.Kind).ThenByDescending(c => c.Level).ThenByDescending(c => c.Atk).ThenBy(c => c.Name).ToList();

    /// Where the three zones lie: MAIN in rows, SIDE and FUSION one row each, their cards over each other when there are many; on a phone these two
    /// share a line (`share`). The cards get smaller until everything is in `r` (Main Decks go up to 80 cards).
    sealed record Zoning(int Cols, float Cw, float Step, float Row, Rect2 Main, Rect2 Side, Rect2 Fusion);
    Zoning Lay(Rect2 r, bool share, int cols, float head, float gap)
    {
        int n = Math.Max(deck.Main.Count, DeckRules.MinMain); float g = share ? 5.5f : 6;
        for (; ; cols++)
        {
            float cw = (r.Size.X - (cols - 1) * g) / cols, ch = cw * 1.458f, main = (n + cols - 1) / cols * (ch + g) - g, all = head + main + (share ? 1 : 2) * (gap + head + ch);
            if (all > r.Size.Y && cw > 24) continue;
            float y = r.Position.Y + head + main + gap, sw = share ? r.Size.X * 0.6f : r.Size.X, x = r.Position.X;
            return new Zoning(cols, cw, cw + g, ch + g, new Rect2(x, r.Position.Y + head, r.Size.X, main), new Rect2(x, y + head, sw, ch),
                share ? new Rect2(x + sw + 28, y + head, r.Size.X - sw - 28, ch) : new Rect2(x, y + head + ch + gap + head, sw, ch));
        }
    }
    static float StepIn(Rect2 z, float cw, float step, int cards) => Math.Min(step, (z.Size.X - cw) / Math.Max(1, cards - 1));

    /// The three zones: names, counts, beds and cards; `wire` makes a card clickable, `bed` gets each zone's whole place.
    void DrawZones(Control host, Zoning z, float head, float size, Action<TextureRect, CardData, char> wire, Action<Control, char>? bed = null)
    {
        void Zone(string name, string count, Color tint, Color num, Rect2 r, List<CardData> cards, char zone, int cols, float step)
        {
            var b = new Control { Position = new Vector2(r.Position.X - 10, r.Position.Y - head), Size = new Vector2(r.Size.X + 20, r.Size.Y + head + 8), MouseFilter = MouseFilterEnum.Pass };
            var soft = Box(tint with { A = 0.1f }, default, 0, 5); int have = cards.Count; float ch = z.Cw * 1.458f;
            b.Draw += () =>
            {
                if (zone != 'm') { b.DrawStyleBox(soft, new Rect2(10, head, r.Size)); return; }
                for (int i = have; i < DeckRules.MinMain; i++) b.DrawStyleBox(soft, new Rect2(10 + i % cols * step, head + i / cols * z.Row, z.Cw, ch));
            };
            host.AddChild(b); bed?.Invoke(b, zone);
            float hh = head - 4, half = r.Size.X * 0.36f;
            NightText(host, name, Title, size, tint, new Rect2(r.Position.X, r.Position.Y - head, r.Size.X - half, hh), HorizontalAlignment.Left);
            NightText(host, Ltr(count), Title, size + 1, num, new Rect2(r.End.X - half, r.Position.Y - head, half, hh), HorizontalAlignment.Right);
            for (int i = 0; i < cards.Count; i++)
            {
                var d = cards[i];
                var t = Pic(host, CardArt.Small(d), r.Position + new Vector2(i % cols * step, i / cols * z.Row), new Vector2(z.Cw, ch));
                t.PivotOffset = new Vector2(z.Cw, ch) / 2;
                if (d.Idx == justAdded && (i + 1 == cards.Count || cards[i + 1].Idx != d.Idx)) { t.Scale = new Vector2(1.3f, 1.3f); CreateTween().TweenProperty(t, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out); }
                wire(t, d, zone);
            }
        }
        var main = Sorted(deck.Main); var side = Sorted(deck.Side); var ex = Sorted(deck.Extra);
        // just the count (user 2026-11-17: no "40–80"), red while under 40; adding past 80 is refused
        Zone("MAIN", $"{main.Count}", Silver, main.Count < DeckRules.MinMain ? NightRed : Silver, z.Main, main, 'm', z.Cols, z.Step);
        Zone("SIDE", $"{side.Count} / {DeckRules.MaxSide}", Teal, Teal, z.Side, side, 's', 99, StepIn(z.Side, z.Cw, z.Step, DeckRules.MaxSide));
        Zone("FUSION", $"{ex.Count}", Violet, Violet, z.Fusion, ex, 'x', 999, StepIn(z.Fusion, z.Cw, z.Step, ex.Count));
        justAdded = -1;
    }

    void Changed()
    {
        if (TouchInput.Phone) { PChanged(); return; }
        browser.Marks();
        foreach (var c in zones.GetChildren()) c.QueueFree();
        if (Temp == null) cover.Texture = deck.CoverCard() is >= 0 and var cv ? CardArt.Picture(Db.Get(cv)) : null;
        Told();
        float top = 138 * Sy; const float head = 32;
        DrawZones(zones, Lay(new Rect2(dx, top, dw, 1034 * Sy - top), false, 8, head, 26 * Sy), head, 19, (t, d, zone) =>
        {
            bool side = zone == 's';
            t.TooltipText = d.Name;
            Click(t, () => Add(d, side),
                h => { t.Scale = h ? new Vector2(1.08f, 1.08f) : Vector2.One; t.ZIndex = h ? 1 : 0; if (h) tablet.Point(d, t.GlobalPosition.X); else tablet.Off(); },
                () => { DeckRules.Remove(deck, d, side); UiSound(false); Changed(); }, release: true);
            t.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } mb && mb.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp) tablet.Scroll(mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1); };
            Wire(t, zone, d);
        }, (b, zone) => Wire(b, zone, null));
    }

    /// Pick the cover from the deck's own cards: a night tablet over the hall. Left the deck as it will look with the card you point at, right its
    /// cards, the present cover in gold light.
    void CoverPick()
    {
        var ids = deck.Main.Concat(deck.Extra).Distinct().Select(Db.Get).OrderBy(c => c.Kind).ThenByDescending(c => c.Level).ThenBy(c => c.Name).ToList();
        if (ids.Count == 0) return;
        CloseToast();
        toast = new Control { Size = new Vector2(W, H), ZIndex = 40 };
        toast.SetMeta("dark", true);
        AddChild(toast);
        var dim = new ColorRect { Size = toast.Size, Color = new Color(0.02f, 0.02f, 0.09f, 0.66f), MouseFilter = MouseFilterEnum.Stop };
        toast.AddChild(dim); Click(dim, CloseToast); dim.MouseDefaultCursorShape = CursorShape.Arrow;
        var r = new Rect2(W / 2 - 730 * Sx, 96 * Sy, 1460 * Sx, 1000 * Sy);
        var board = new Control { Position = r.Position, Size = r.Size, PivotOffset = r.Size / 2, MouseFilter = MouseFilterEnum.Stop };
        toast.AddChild(board);
        Tablet(board, new Rect2(Vector2.Zero, r.Size), true);
        // left: the deck with that cover
        float lw = 430 * Sx, x0 = 60 * Sx, ch = 520 * Sy;
        NightText(board, "COVER CARD", Title, 32 * Sy, NightGold, new Rect2(x0, 58 * Sy, lw, 48 * Sy));
        Hair(board, new Vector2(x0 + lw / 2 - 56, 116 * Sy), 112, GoldC);
        var look = new Control { MouseFilter = MouseFilterEnum.Ignore }; board.AddChild(look);
        NightText(board, deck.Name.ToUpperInvariant(), Title, 28 * Sy, Night1, new Rect2(x0, 178 * Sy + ch + 24 * Sy, lw, 44 * Sy));
        CardData? seen = null;
        void Look(CardData d)
        {
            if (seen == d) return;
            seen = d;
            foreach (var c in look.GetChildren()) { look.RemoveChild(c); c.QueueFree(); }
            DeckStack(look, new Deck(deck.Name, deck.Main, deck.Extra) { Cover = d.Idx }, new Vector2(x0 + lw / 2 - ch * 0.343f - 12, 178 * Sy), ch, false, large: true);
        }
        // right: its cards
        float gx = x0 + lw + 44 * Sx, gw = r.Size.X - gx - 52 * Sx, top = 104 * Sy;
        foreach (var (k, a) in new[] { (0f, 0.55f), (1.6f, 0.25f) }) board.AddChild(new ColorRect { Position = new Vector2(gx - 24 * Sx + k, 60 * Sy), Size = new Vector2(1.6f, r.Size.Y - 120 * Sy), Color = (k == 0 ? GoldC : NightEdge) with { A = a }, MouseFilter = MouseFilterEnum.Ignore });
        var sc = new ScrollContainer { Position = new Vector2(gx, top), Size = new Vector2(gw, r.Size.Y - top - 44 * Sy), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sc.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); GoldBar(sc.GetVScrollBar());
        board.AddChild(sc);
        const int cols = 7; const float gap = 18; float tw = (gw - 34 - (cols - 1) * gap) / cols, th = tw * 1.458f;
        var holder = new Control { CustomMinimumSize = new Vector2(gw - 14, (ids.Count + cols - 1) / cols * (th + gap) + 20), MouseFilter = MouseFilterEnum.Pass };
        sc.AddChild(holder);
        int now = deck.CoverCard();
        for (int i = 0; i < ids.Count; i++)
        {
            var d = ids[i];
            var at = new Vector2(10 + i % cols * (tw + gap), i / cols * (th + gap) + 12);
            if (d.Idx == now) Plate(holder, new Rect2(at - new Vector2(4, 4), new Vector2(tw, th) + new Vector2(8, 8)), Box(new Color(1, 0.76f, 0.24f), default, 0, 6, 12, new Color(1, 0.72f, 0.2f, 0.65f)));
            var t = Pic(holder, CardArt.Small(d), at, new Vector2(tw, th));
            t.PivotOffset = new Vector2(tw, th) / 2;
            Click(t, () => { UiSound(true); deck.Cover = d.Idx; CloseToast(); Changed(); }, h =>
            {
                t.ZIndex = h ? 1 : 0; Ink_.Only(this, t).TweenProperty(t, "scale", h ? new Vector2(1.08f, 1.08f) : Vector2.One, 0.12);
                if (h) Look(d);
            });
        }
        Look(Db.Get(now));
        RoundKey(board, new Vector2(r.Size.X - 58 * Sx, 58 * Sy), 48, (c, col) => { var o = c.Size / 2; c.DrawLine(o - new Vector2(8, 8), o + new Vector2(8, 8), col, 3, true); c.DrawLine(o + new Vector2(-8, 8), o + new Vector2(8, -8), col, 3, true); }, CloseToast);
        toast.Modulate = new Color(1, 1, 1, 0); board.Scale = new Vector2(0.96f, 0.96f);
        var show = toast.CreateTween().SetParallel(); show.TweenProperty(toast, "modulate:a", 1f, 0.14); show.TweenProperty(board, "scale", Vector2.One, 0.22).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
}
