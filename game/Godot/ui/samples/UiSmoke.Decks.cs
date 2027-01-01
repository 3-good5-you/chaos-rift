using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--deckscreens [--part=menu|build|speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA):
/// YOUR DECKS and the DECK BUILDER with real presses, drags and drops through the viewport. `speed`: what a page, a card added and a swipe cost.
public partial class UiSmoke
{
    async Task DecksRun()
    {
        Shape(); string part = Demo.Arg("part") ?? "";
        await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close(); Session.ClearMode();
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        if (part == "speed") { await DecksSpeed(); return; }
        if (part is "" or "menu") await DecksMenu();
        if (part is "" or "build") await DecksBuild();
        await Go("res://ui/MainMenu.tscn"); await Wait(0.5); Check(Shrined().Count == 0, $"every painting is let go ({string.Join(" ", Shrined())})");
    }

    static List<string> Shrined() => new[] { "shrine_day.jpg", "shrine_night.jpg", "shrine_phone_day.jpg", "shrine_phone_night.jpg", "stone_day.webp", "stone_night.webp", "plate_day.webp", "plate_gold.webp", "signs.webp" }.Where(f => ResourceLoader.HasCached("res://assets/regular/" + f)).ToList();
    string DeckTail => (TouchInput.Phone ? OS.GetCmdlineUserArgs().Contains("--wide") ? "_tablet" : "_phone" : "") + "_" + Lang.Code;

    // ---- real input, through the viewport
    void Move(Vector2 at, MouseButtonMask held = 0, Vector2 by = default) => GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = by, ButtonMask = held }, true);
    void Mouse(Vector2 at, bool down, MouseButton b = MouseButton.Left) => GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down && b == MouseButton.Left ? MouseButtonMask.Left : 0 }, true);
    async Task Press(Vector2 at, MouseButton b = MouseButton.Left) { Move(at); await Wait(0.05); Mouse(at, true, b); await Wait(0.05); Mouse(at, false, b); await Wait(0.3); }
    async Task Drag(Vector2 from, Vector2 to)
    {
        Move(from); await Wait(0.05); Mouse(from, true);
        for (int i = 1; i <= 10; i++) { Move(from.Lerp(to, i / 10f), MouseButtonMask.Left, (to - from) / 10); await Wait(0.03); }
        Mouse(to, false); await Wait(0.4);
    }
    bool Sheet() => Scene.FindChildren("Sheet", "Control", true, false).Any(s => !s.IsQueuedForDeletion());
    Vector2 At(string text) { var c = Find(text); Check(c != null, $"found '{text}'"); return c?.GetGlobalRect().GetCenter() ?? Vector2.Zero; }

    async Task DecksMenu()
    {
        bool ph = TouchInput.Phone; Deck? Sel() => (Deck?)typeof(DeckSelect).GetField("sel", Inner)!.GetValue(Scene);
        async Task Open() { await Go("res://ui/DeckSelect.tscn"); await Wait(0.5); }
        void Look(string what) { Texts(what, 4); if (!Sheet()) Taps(what, ph ? 0.6f : 0.575f, ph ? 0.55f : 0.535f); }
        SomeDecks(11); Session.Decks[1].Name = "THE LONGEST DECK NAME 24"; Session.Decks[1].Side.AddRange(Session.Decks[5].Main.Take(6)); Session.Playing = Session.Decks[0];
        await Open();
        Check(Session.Decks.Count == 12 && Sel() == Session.Decks[0] && Says("IN USE"), "12 decks, the one in use picked and marked");
        Check(Shrined().All(f => f.Contains("phone") == ph || !f.Contains("shrine")) && Shrined().Count(f => f.Contains("shrine")) == 2, $"only this place's pictures are in memory ({string.Join(" ", Shrined())})");
        Look("12 decks"); await Shot("dk_menu" + DeckTail);
        if (!ph) Check(Labels().Count(l => l.IsVisibleInTree() && Session.Decks.Any(d => d.Name.ToUpperInvariant() == l.Text)) >= 12, "all 12 on one page");
        Control Case(string name) { var r = Labels().Last(l => l.IsVisibleInTree() && l.Text == name.ToUpperInvariant()).GetGlobalRect().GetCenter() - new Vector2(0, 60); return Clickables().Last(c => c.GetGlobalRect().HasPoint(r)); }
        // pointing at a deck (a phone: tapping it) shows it
        var mid = Case("THE LONGEST DECK NAME 24").GetGlobalRect().GetCenter();
        if (ph) await Press(mid); else { Move(mid - new Vector2(3, 0)); Move(mid); await Wait(0.3); }
        Check(Sel() == Session.Decks[1] && Scene is DeckSelect, $"it shows the deck pointed at ({Sel()?.Name})"); Look("longest name");
        Check(ph || Labels().Any(l => l.Text == Lang.F("Main {0}  ·  Side {1}  ·  Fusion {2}", 40, 6, 0)), "its counts");
        // rename: click the name, type
        LineEdit Name() => Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(e => !e.IsQueuedForDeletion());
        await Press(Name().GetGlobalRect().GetCenter()); Check(Name().HasFocus(), "a click on the name edits it"); await Shot("dk_name" + DeckTail);
        Name().Text = ""; foreach (char ch in "Dragons") GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true);
        GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = Key.Enter }, true); await Wait(0.4);
        Check(Session.Decks[1].Name == "Dragons" && Labels().Any(l => l.Text == "DRAGONS"), $"renamed ({Session.Decks[1].Name})");
        // copy, delete (asks first)
        async Task Act(string word) { if (ph) { var dots = (Control)Scene.GetType().GetField("detail", Inner)!.GetValue(Scene)!; await Press(dots.GetChildren().OfType<Control>().Last().GetGlobalRect().GetCenter()); Look("more"); } await Press(At(word)); }
        await Act("COPY"); Check(Session.Decks.Count == 13 && Sel() == Session.Decks[2] && Sel()!.Name == "Dragons copy", $"COPY: a copy beside it, picked ({Sel()?.Name})"); Look("13 decks");
        await Act("DELETE"); Check(Session.Decks.Count == 13 && Find("KEEP") != null, "DELETE asks first"); await Press(At("KEEP")); Check(Session.Decks.Count == 13, "KEEP keeps it");
        await Act("DELETE"); await Press(Clickables().Last(c => HasText(c, "DELETE")).GetGlobalRect().GetCenter()); Check(Session.Decks.Count == 12 && Session.Decks.All(d => d.Name != "Dragons copy"), "and DELETE deletes it");
        // pages
        SomeDecks(30); await Open(); Look("31 decks");
        if (!ph) { Move(new Vector2(500, 500)); Mouse(new Vector2(500, 500), true, MouseButton.WheelDown); await Wait(0.3); Check(Labels().Any(l => l.Text == "EXAM 13") && !Labels().Any(l => !l.IsQueuedForDeletion() && l.Text == "EXAM 12"), "the wheel turns the page"); Look("page 2"); }
        // a deck that can't be played says why
        var bad = Session.Decks[0]; bad.Main.RemoveRange(0, 7); await Open(); string why = Lang.Duel(DeckRules.Problem(bad, Session.Profile)!);
        Check(Labels().Any(l => l.IsVisibleInTree() && l.Text == why), $"why it can't be played: {why}"); Look("illegal"); await Shot("dk_illegal" + DeckTail);
        // clicking opens it
        await Press(ph ? At("EDIT DECK") : Case("Exam 2").GetGlobalRect().GetCenter()); await Until(() => Scene is DeckBuilder); Check(Scene is DeckBuilder && DeckBuilder.Editing == Session.Decks[ph ? 0 : 1], "a click opens it in the builder");
        await Wait(1); for (int k = 0; k < 4 && Scene is DeckBuilder; k++) { Call("OnBack"); await Wait(2); } await Wait(1); Check(Sel() == DeckBuilder.Editing, "back: the same deck picked");
        // none
        Session.Decks.Clear(); Session.Playing = null; await Open(); Check(Says("NO DECKS YET") && Find("NEW DECK") != null && Find("IMPORT") != null, "no decks: NEW DECK and IMPORT"); Look("none"); await Shot("dk_none" + DeckTail);
        await Press(At("NEW DECK")); await Until(() => Scene is DeckBuilder); await Wait(1); Check(Scene is DeckBuilder && Session.Decks.Count == 0, "NEW DECK opens an empty one, not saved yet");
        for (int k = 0; k < 4 && Scene is DeckBuilder; k++) { Call("OnBack"); await Wait(2); } await Wait(0.8); Check(Scene is DeckSelect && Session.Decks.Count == 0, "backing out leaves nothing behind");
    }

    async Task DecksBuild()
    {
        bool ph = TouchInput.Phone; var db = CardDb.Shared;
        Deck D() => (Deck)typeof(DeckBuilder).GetField("deck", Inner)!.GetValue(Scene)!;
        void Look(string what) { Texts(what, 4); if (!Sheet()) Taps(what, ph ? 0.48f : 0.658f, ph ? 0.43f : 0.642f, c => c is TextureRect); }   // the Side Deck's cards lie over each other
        object G() => typeof(DeckBuilder).GetField(ph ? "grid" : "browser", Inner)!.GetValue(Scene)!;
        List<(CardData D, Control Card, Control Hit)> Tiles()
        {
            var t = G().GetType().GetField("tiles", Inner)!.GetValue(G())!;
            var all = ph ? ((Dictionary<Control, List<(CardData, Control, Control)>>)t).Values.SelectMany(x => x) : (IEnumerable<(CardData, Control, Control)>)t;
            var view = GetViewport().GetVisibleRect(); return all.Where(x => GodotObject.IsInstanceValid(x.Item3) && view.Encloses(x.Item3.GetGlobalRect())).Select(x => (x.Item1, x.Item2, x.Item3)).ToList();
        }
        (CardData D, Vector2 At) Of(Func<CardData, bool> want) { var x = Tiles().First(t => want(t.D)); return (x.D, x.Hit.GetGlobalRect().GetCenter()); }
        string Plate(CardData d) { var c = Tiles().First(t => t.D == d).Card; return c.HasMeta("tab") ? c.GetMeta("tab").As<Control>().GetNode("Tab").GetChild<Label>(0).Text : ""; }
        Vector2 InZone(int card, bool side)   // the topmost copy of it in the deck; its free left end when others lie on it
        {
            var host = (Control)typeof(DeckBuilder).GetField(ph ? "pane" : "zones", Inner)!.GetValue(Scene)!; var small = CardArt.Small(db.Get(card));
            var pics = host.GetChildren().OfType<TextureRect>().Where(t => !t.IsQueuedForDeletion() && t.Texture == small).ToList(); var p = (side ? pics.Last() : pics.First()).GetGlobalRect(); return p.Position + new Vector2(8, p.Size.Y / 2);
        }
        SomeDecks(3); var mine = Session.Decks[0]; mine.Side.AddRange(Session.Decks[2].Main.TakeLast(3)); DeckBuilder.Temp = null; DeckBuilder.Editing = mine;
        await Go("res://ui/DeckBuilder.tscn"); await Wait(0.8);
        Check(D().Main.Count == 40 && !ReferenceEquals(D(), mine), "a working copy of the deck"); Look("builder"); await Shot("db_builder" + DeckTail);
        Check(Shrined().Count(f => f.Contains("shrine")) == 2, $"only this place's pictures are in memory ({string.Join(" ", Shrined())})");
        // add: click / tap
        var (a, at) = Of(c => !D().Main.Contains(c.Idx) && !c.IsFusion && DeckRules.CanAdd(D(), c, Session.Profile) && DeckRules.MissingMaterials(D(), c).Count == 0);
        await Press(at); Check(D().Main.Count(i => i == a.Idx) == 1 && D().Main.Count == 41, $"a click adds {a.Name}"); Check(Plate(a) == Lang.F("{0} IN DECK", 1), $"its plate: {Plate(a)}");
        await Press(at); await Press(at); Check(D().Copies(a.Idx) == 3 && Plate(a) == Lang.F("{0} IN DECK", 3) && Tiles().First(t => t.D == a).Card is { Modulate.A: 1 } pc && pc.GetNodeOrNull<Control>("Veil")?.Visible == true, $"3 in: {Plate(a)}, pale"); Look("3 in deck"); await Shot("db_three" + DeckTail);
        await Press(at); Check(D().Copies(a.Idx) == 3 && Says(a.Name), "a 4th is refused, and why"); await Wait(2);
        if (!ph)
        {
            // right click takes out, here and in the deck
            await Press(at, MouseButton.Right); Check(D().Copies(a.Idx) == 2, "right click takes one out"); await Press(InZone(a.Idx, false), MouseButton.Right); Check(D().Copies(a.Idx) == 1, "and so in the deck");
            // drags: into the Side Deck, on to MAIN, back to the cards, over the tablet
            var side = (Zone(D(), "Side"), Zone(D(), "Main")); int s0 = D().Side.Count, m0 = D().Main.Count;
            await Drag(at, side.Item1.GetCenter()); Check(D().Side.Count == s0 + 1 && D().Side.Contains(a.Idx) && D().Main.Count == m0, "dragged into SIDE");
            await Drag(InZone(a.Idx, true), Zone(D(), "Main").GetCenter()); Check(D().Side.Count == s0 && D().Main.Count(i => i == a.Idx) == 2, $"dragged from SIDE to MAIN ({D().Side.Count}, {D().Main.Count(i => i == a.Idx)})");
            await Drag(InZone(a.Idx, false), new Vector2(700, 560)); Check(D().Copies(a.Idx) == 1, "dragged back to your cards");
            await Drag(InZone(a.Idx, false), new Vector2(250, 900)); Check(D().Copies(a.Idx) == 0, "dragged onto the tablet: out too");
        }
        else
        {
            // hold: the card sheet, + and - for Main and Side
            Mouse(at, true); await Wait(0.7); Mouse(at, false); await Wait(0.4);
            Check(Scene.FindChildren("Sheet", "Control", true, false).Count > 0 && D().Copies(a.Idx) == 3, "hold opens the card sheet and adds nothing"); Texts("card sheet", 3); await Shot("db_sheet" + DeckTail);
            typeof(RiftMenu).GetField("CloseSheet", Inner)!.GetValue(Scene); Call("OnBack"); await Wait(0.3);
            for (int k = 0; k < 3; k++) { DeckRules.Remove(D(), a); } Call("PChanged"); await Wait(0.2); Check(Plate(a) == "", "no plate without a copy");
        }
        Look("after the edits");
        // unsaved: back asks; REVERT; SAVE
        at = Of(c => c == a).At; await Press(at); Check(D().Main.Count == 41 && mine.Main.Count == 40, "added again, the saved deck is untouched");
        Call("OnBack"); await Wait(0.3); Check(Scene is DeckBuilder && Find("DISCARD") != null, "back with unsaved changes asks"); Texts("unsaved", 4); Call("OnBack"); await Wait(0.3);
        if (!ph) Check(Says("UNSAVED CHANGES"), "UNSAVED CHANGES shows");
        await Press(At("REVERT")); Check(D().Main.Count == 40 && D().SameAs(mine), "REVERT goes back to the saved one");
        await Press(at); await Press(At("SAVE")); Check(mine.Main.Count == 41 && mine.Main.Contains(a.Idx), "SAVE keeps it"); await Wait(1.5); if (!ph) Check(!Says("UNSAVED CHANGES"), "and nothing is unsaved");
        // rename
        LineEdit Name() => Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Last(e => !e.IsQueuedForDeletion() && e.MaxLength == 24);
        await Press(Name().GetGlobalRect().GetCenter()); Name().Text = ""; foreach (char ch in "Exam X") GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true);
        GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = Key.Enter }, true); await Wait(0.4); Check(D().Name == "Exam X" && mine.Name == "Exam 1", $"renamed in the copy ({D().Name})"); await Press(At("SAVE")); Check(mine.Name == "Exam X", "saved with its new name"); await Wait(1.5);
        // cover
        int cover = D().CoverCard(); Call(ph ? "PCover" : "CoverPick"); await Wait(0.6); Texts("cover", 0, ph ? null : (Control)typeof(RiftMenu).GetField("toast", Inner)!.GetValue(Scene)!); await Shot("db_cover" + DeckTail); var other = D().Main.Select(db.Get).First(c => c.Idx != cover);
        var pick = Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Last(t => t.IsVisibleInTree() && !t.IsQueuedForDeletion() && t.Texture == CardArt.Small(other)); await Press(pick.GetGlobalRect().GetCenter()); await Wait(0.3);
        Check(D().CoverCard() != cover, "another cover card"); await Press(At("REVERT"));
        // under 40 can't be saved
        D().Main.RemoveRange(0, 5); Call("Changed"); await Wait(0.2); Look("36 cards"); await Shot("db_short" + DeckTail); await Press(At("SAVE")); Check(mine.Main.Count == 41 && Labels().Any(l => l.Text.Contains("40")), "under 40: refused"); await Wait(2); D().Main.Clear(); D().Main.AddRange(mine.Main); Call("Changed");
        // a Fusion monster asks for what it needs
        var fus = db.ByIdx.Values.First(c => c.IsFusion && Session.Profile.Count(c.Idx) > 0 && DeckRules.MissingMaterials(D(), c).Count > 1 && DeckRules.MissingMaterials(D(), c).All(x => db.ByName[x.Name].Any(y => DeckRules.CanAdd(D(), y, Session.Profile))));
        int before = D().Main.Count; Call("Add", fus, false); await Wait(0.3); Check(D().Extra.Contains(fus.Idx) && Find("ADD") != null, $"{fus.Name} offers its materials"); await Press(At("ADD")); Check(D().Main.Count > before && DeckRules.MissingMaterials(D(), fus).Count == 0, "ADD puts them in"); await Wait(1.8);
        // 60 and 80 cards, 15 side, all in view
        var own = db.ByIdx.Values.Where(c => !c.IsFusion && c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0).DistinctBy(c => c.Name).ToList(); var fu = db.ByIdx.Values.Where(c => c.IsFusion && Session.Profile.Count(c.Idx) > 0).DistinctBy(c => c.Name).ToList();
        foreach (int n in new[] { 60, 80 })
        {
            D().Main.Clear(); D().Main.AddRange(own.Take(n).Select(c => c.Idx)); D().Side.Clear(); D().Side.AddRange(own.Skip(100).Take(15).Select(c => c.Idx)); D().Extra.Clear(); D().Extra.AddRange(fu.Take(20).Select(c => c.Idx)); Call("Changed"); await Wait(0.3);
            var host = (Control)typeof(DeckBuilder).GetField(ph ? "pane" : "zones", Inner)!.GetValue(Scene)!; var view = GetViewport().GetVisibleRect().Size; float foot = Clickables().Last(c => HasText(c, "SAVE")).GetGlobalRect().Position.Y;
            var pics = host.GetChildren().OfType<TextureRect>().Where(t => !t.IsQueuedForDeletion()).Select(t => new Rect2(t.GlobalPosition, t.Size)).ToList();
            Check(pics.Count == n + 35 && pics.All(p => p.End.Y < foot && p.End.X < view.X), $"{n} main, 15 side, 20 fusion cards all in view, {pics[0].Size.X:0} wide"); Look($"{n} cards"); await Shot($"db_{n}" + DeckTail);
        }
        await Press(At("REVERT"));
        if (!ph) await BuilderSearch(Look); else await PhoneFilters(Look);
        // the Limited builder
        var rule = Modes.LimitedRules[0]; DeckBuilder.Temp = DeckBuilder.ForRule(rule, false); Session.ModeDeck = null; await Go("res://ui/DeckBuilder.tscn"); await Wait(0.8);
        Check(Says(rule.Name) && Labels().Any(l => l.Text == Lang.Duel(rule.Text) || ph) && Find("START DUEL") != null && Find("SAVE") == null && Find("REVERT") == null, "Limited: the rule, START DUEL, no SAVE"); Check(!Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Any(e => e.MaxLength == 24 && e.IsVisibleInTree()), "no name"); Look("limited"); await Shot("db_limited" + DeckTail);
        int saved = Session.Decks.Count; at = Of(c => DeckRules.CanAdd(D(), c, DeckBuilder.Temp.Pool)).At; await Press(at); Check(D().Main.Count == 1, "adding works there too"); Call("OnBack"); await Until(() => Scene is LimitedHall); await Wait(0.8); Check(Scene is LimitedHall && Session.Decks.Count == saved, "back without a question, nothing saved");
        DeckBuilder.Temp = null; Session.ClearMode();
    }

    Rect2 Zone(Deck _, string name)
    {
        var lay = typeof(DeckBuilder).GetMethod("Lay", Inner)!; float h = GetViewport().GetVisibleRect().Size.Y, w = GetViewport().GetVisibleRect().Size.X, sy = h / 1200, top = 138 * sy;
        var z = lay.Invoke(Scene, new object[] { new Rect2(1306 * w / 1920, top, 572 * w / 1920, 1034 * sy - top), false, 8, 32f, 26 * sy })!; return (Rect2)z.GetType().GetProperty(name)!.GetValue(z)!;
    }

    /// PC: search, kinds, the filter panel, sort, pages; the tablet's text.
    async Task BuilderSearch(Action<string> look)
    {
        var b = (RiftMenu.CardBrowser)typeof(DeckBuilder).GetField("browser", Inner)!.GetValue(Scene)!; var all = b.Count; var view = GetViewport().GetVisibleRect().Size;
        async Task Word(string w) => await Press(At(w));
        await Word("SPELL"); Check(b.Q.Kind == Kind.Spell && b.Count < all, "SPELL"); look("spells");
        await Press(Clickables().First(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr("FILTERS")))).GetGlobalRect().GetCenter()); look("spell filters"); await Shot("db_filters_spell" + DeckTail);
        await Word(Lang.Tr("Equip").ToUpperInvariant()); Check(b.Q.Frame == "Equip" && b.Count > 0, $"EQUIP ({b.Count})"); await Word("MONSTER"); look("monster filters");
        var light = Clickables().First(c => c.TooltipText == "LIGHT"); await Press(light.GetGlobalRect().GetCenter()); await Word(Lang.Tr("Normal").ToUpperInvariant()); Check(b.Q.Attribute == "LIGHT" && b.Q.Frame == "Normal", "LIGHT, NORMAL");
        await Press(Clickables().First(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr("TYPE") + ":"))).GetGlobalRect().GetCenter()); await Shot("db_types" + DeckTail);
        var dragon = Labels().Last(l => l.Text == Lang.Tr("Dragon")); await Press(dragon.GetGlobalRect().GetCenter()); Check(b.Q.Race == "Dragon" && b.Count is > 0 and < 30, $"Dragon ({b.Count})"); look("3 filters"); await Shot("db_filters" + DeckTail);
        await Word("CLEAR FILTERS"); Check(b.Q.Extra == 0, "CLEAR FILTERS"); await Press(Clickables().First(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr("FILTERS")))).GetGlobalRect().GetCenter()); await Word("ALL"); Check(b.Count == all, "ALL");
        var box = Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(e => !e.IsQueuedForDeletion() && e.MaxLength != 24); await Press(box.GetGlobalRect().GetCenter()); foreach (char ch in "kuri") GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true);
        await Wait(0.3); Check(b.Q.Text == "kuri" && b.Count is > 0 and < 60, $"typing searches ({b.Count})"); await Shot("db_search" + DeckTail); box.Text = ""; box.EmitSignal(LineEdit.SignalName.TextChanged, ""); await Wait(0.2);
        await Press(Clickables().First(c => c.TooltipText == "Sort").GetGlobalRect().GetCenter()); Check(b.Sort == 1, "sorted by ATK"); look("by ATK");
        var on = new Vector2(view.X * 0.45f, view.Y * 0.5f); Move(on); Mouse(on, true, MouseButton.WheelDown); await Wait(0.3); Check(b.Page == 1, "the wheel turns the page");
        // the wheel on the card shown scrolls its long text, then turns the page; on any other card it turns the page
        {
            var tiles = (List<(CardData D, Control Card, Control Hit)>)b.GetType().GetField("tiles", Inner)!.GetValue(b)!; CardData? Now() => (CardData?)Get(Get(Scene, "tablet")!, "Shown");
            while (!tiles.Any(t => Lang.Desc(t.D).Length > 480) && b.Page < 40) { b.Page++; b.BuildGrid(); }
            var lg = tiles.First(t => Lang.Desc(t.D).Length > 480); var p = lg.Hit.GetGlobalRect().GetCenter(); Move(new Vector2(view.X * 0.5f, 20)); await Wait(0.1); Move(p); await Wait(0.7); int page = b.Page;
            RichTextLabel X() => Scene.FindChildren("*", "RichTextLabel", true, false).OfType<RichTextLabel>().Last(t => !t.IsQueuedForDeletion());
            Mouse(p, true, MouseButton.WheelDown); await Wait(0.1); Check(Now() == lg.D && X().GetVScrollBar().Value > 0 && b.Page == page, $"the wheel on {lg.D.Name} scrolls its text ({X().GetVScrollBar().Value:0})");
            for (int i = 0; i < 12; i++) { Mouse(p, true, MouseButton.WheelDown); await Wait(0.03); } var sb = X().GetVScrollBar(); Check(sb.Value + sb.Page >= sb.MaxValue - 1 && b.Page == page, "to its end, the page stays"); await Shot("db_wheel" + DeckTail);
            await Wait(0.7); Mouse(p, true, MouseButton.WheelDown); await Wait(0.2); Check(b.Page == page + 1, "a moment later it turns the page");
        }
        // the tablet: one size of card and letters for every card, a long text scrolls and can be read to its end
        var db = CardDb.Shared; var cards = db.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0).ToList(); RichTextLabel T() => Scene.FindChildren("*", "RichTextLabel", true, false).OfType<RichTextLabel>().Last(t => !t.IsQueuedForDeletion());
        var show = typeof(DeckBuilder).GetMethods(Inner).First(m => m.Name == "ShowCard" && m.DeclaringType == typeof(DeckBuilder)); void Show(CardData c) => show.Invoke(Scene, new object[] { c });
        int scrolls = 0; foreach (var c in cards.OrderByDescending(c => Lang.Desc(c).Length).Take(40).Concat(cards.Where((_, i) => i % 97 == 0))) { Show(c); await Wait(0.02); if (T().GetThemeFontSize("normal_font_size") != 20) Check(false, $"{c.Name}: other letters"); if (T().GetContentHeight() > T().Size.Y) scrolls++; if (T().Size.Y < 110) Check(false, $"{c.Name}: only {T().Size.Y:0} for its text"); }
        Check(scrolls > 0, $"long texts scroll ({scrolls} of the ones shown)");
        if (DisplayServer.GetName() != "headless")   // the mouse's speed is only known in a window
        {
            CardData Shown() => (CardData)Get(Get(Scene, "tablet")!, "Shown")!; var longest = cards.MaxBy(c => Lang.Desc(c).Length)!; float k = DisplayServer.WindowGetSize().X / view.X;
            async Task Glide(Vector2 from, Vector2 to, int steps, double beat = 0.012) { for (int i = 1; i <= steps; i++) { var p = from.Lerp(to, i / (float)steps) * k; Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = (to - from) / steps * k }); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await Wait(beat); } }
            var row = view * new Vector2(0.58f, 0.36f); await Glide(row + new Vector2(0, 5), row, 3); await Wait(0.5); Show(longest); await Wait(0.2);
            await Glide(row, view * new Vector2(0.12f, 0.6f), 16); await Wait(0.5); Check(Shown() == longest, $"moving over other cards to the tablet keeps the long text ({Shown().Name})");
            Show(longest); foreach (var (to, how) in new[] { (new Vector2(0.12f, 0.6f), "slowly"), (new Vector2(0.12f, 0.85f), "slowly, far down") })
            {
                await Glide(view * new Vector2(0.12f, 0.6f), row, 10); await Wait(0.6); Show(longest); await Wait(0.2);
                await Glide(row, view * to, 45, 0.045); await Wait(0.5); Check(Shown() == longest, $"{how} too ({Shown().Name})");
            }
            await Glide(view * new Vector2(0.12f, 0.6f), row, 16); await Wait(0.5); Check(Shown() != longest, $"pointing at a card shows it ({Shown().Name})");
        }
        Show(cards.MaxBy(c => Lang.Desc(c).Length)!); await Wait(0.2); look("longest text"); await Shot("db_long" + DeckTail); var tc = T().GetGlobalRect().GetCenter(); Move(tc); for (int i = 0; i < 12; i++) { Mouse(tc, true, MouseButton.WheelDown); Mouse(tc, false, MouseButton.WheelDown); await Wait(0.02); }
        var bar = T().GetVScrollBar(); Check(bar.Value > 10 && bar.Value + bar.Page >= bar.MaxValue - 1, $"the wheel reads it to its end ({bar.Value:0} + {bar.Page:0} of {bar.MaxValue:0})");
    }

    async Task PhoneFilters(Action<string> look)
    {
        var q = (RiftMenu.CardQuery)typeof(DeckBuilder).GetField("pq", Inner)!.GetValue(Scene)!;
        await Press(At("FILTERS")); await Wait(0.3); look("filters"); await Shot("db_filters" + DeckTail);
        await Press(At("MONSTER")); Check(q.Kind == Kind.Monster, "MONSTER"); await Press(Clickables().First(c => c.TooltipText == "LIGHT").GetGlobalRect().GetCenter()); Check(q.Attribute == "LIGHT", "LIGHT"); Texts("filters, two", 4); await Shot("db_filters2" + DeckTail);
        await Press(Clickables().Last(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains(((IEnumerable<CardData>)typeof(DeckBuilder).GetField("owned", Inner)!.GetValue(Scene)!).Count(q.Match).ToString("N0")))).GetGlobalRect().GetCenter()); await Wait(0.4);
        Check(Scene.FindChildren("Sheet", "Control", true, false).OfType<Control>().All(c => c.IsQueuedForDeletion()), "SHOW closes the sheet"); look("filtered");
    }

    const System.Reflection.BindingFlags AnyOf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
    static object? Get(object o, string f) { for (var t = o.GetType(); t != null; t = t.BaseType) if (t.GetField(f, AnyOf) is { } i) return i.GetValue(o); return null; }
    static void Do(object o, string m, params object?[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) if (t.GetMethods(AnyOf).FirstOrDefault(x => x.Name == m && x.GetParameters().Length == a.Length) is { } i) { i.Invoke(o, a); return; } throw new Exception("no " + m); }
    async Task Measure(string what, int n, Action<int> act)
    {
        var ms = new List<double>(); var frames = new List<double>();
        for (int i = 0; i < n; i++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); act(i); ms.Add(sw.Elapsed.TotalMilliseconds);
            for (int k = 0; k < 6; k++) { sw.Restart(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); frames.Add(sw.Elapsed.TotalMilliseconds); }
        }
        ms.Sort(); frames.Sort();
        GD.Print($"SPEED {what}: {ms[n / 2]:0.0} ms (90%: {ms[n * 9 / 10]:0.0}), frames after it 99%: {frames[frames.Count * 99 / 100]:0.0} ms, nodes {Scene.FindChildren("*", "", true, false).Count}, textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB");
    }

    async Task DecksSpeed()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        SomeDecks(12); var db = CardDb.Shared; var own = db.ByIdx.Values.Where(c => c.IsTrap && Session.Profile.Count(c.Idx) > 0).Take(60).ToList();
        await Go("res://ui/DeckSelect.tscn"); await Wait(2);
        await Measure("deck screen, another deck", 40, i => { if (TouchInput.Phone) { typeof(DeckSelect).GetField("sel", Inner)!.SetValue(Scene, Session.Decks[i % 6]); Do(Scene, "Refresh"); return; } var r = Labels().Last(l => !l.IsQueuedForDeletion() && l.Text == $"EXAM {(i + 1) % 6 + 1}" && l.GetGlobalRect().Position.X < 900).GetGlobalRect().GetCenter() - new Vector2(0, 60); Clickables().Last(c => c.GetGlobalRect().HasPoint(r)).EmitSignal(Control.SignalName.MouseEntered); });
        DeckBuilder.Temp = null; DeckBuilder.Editing = Session.Decks[0]; await Go("res://ui/DeckBuilder.tscn"); await Wait(2);
        if (TouchInput.Phone)
        {
            var sc = (ScrollContainer)Get(Get(Scene, "grid")!, "Scroll")!;
            await Measure("builder, swipe", 150, i => sc.ScrollVertical += 90);
            sc.ScrollVertical = 0; await Wait(0.5);
        }
        else
        {
            var b = Get(Scene, "browser")!;
            await Measure("builder, page turned", 40, _ => Do(b, "Turn", 1));
            await Measure("builder, page turned back", 38, _ => Do(b, "Turn", -1));
            await Measure("builder, another card shown", 40, i => Do(Scene, "ShowCard", own[i]));
        }
        await Measure("builder, card added", 20, i => Do(Scene, "Add", own[i], false));
        await Measure("builder, card taken out", 20, i => { DeckRules.Remove((Deck)Get(Scene, "deck")!, own[i]); Do(Scene, "Changed"); });
    }
}
