using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--limited` and `--lanlook [--part=list|find|vs|side|build]`, both with [--phone] [--wide] [--lang=es] [--shots=dir] (work with --headless): LIMITED
/// DUEL's exam hall (every rule: the decks offered are the ones that fit, BUILD NEW, NEXT, back again), the LAN duel types and the
/// lobby in all six places and every state, that every text fits, and that no painting stays in memory.
/// `--lanpair=host` and `--lanpair=join` (two games, each its own APPDATA): a guest who chose another type joins a LIMITED host and duels.
public partial class UiSmoke
{
    object? Call(string method, params object[] args) => Scene.GetType().GetMethod(method, Inner)!.Invoke(Scene, args);
    static List<string> Painted() => InMemory();

    /// Decks to lie on the desk: `n` that keep to every rule (40 different level 4 or lower Normal monsters and spells), one that breaks most.
    static void SomeDecks(int n)
    {
        Session.Decks.Clear();
        var db = CardDb.Shared; var own = db.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0).DistinctBy(c => c.Name).ToList();
        var plain = own.Where(c => c.IsNormalMonster && c.Level <= 4).ToList(); var spells = own.Where(c => !c.IsMonster && !c.IsTrap).ToList();
        for (int i = 0; i < n; i++) Session.Decks.Add(new Deck($"Exam {i + 1}", plain.Skip(i * 3).Take(24).Concat(spells.Skip(i * 5).Take(16)).Select(c => c.Idx)));
        var bad = own.Where(c => c.IsMonster && !c.IsNormalMonster && !c.IsFusion && c.Level > 4).Take(18).Concat(own.Where(c => c.IsTrap).Take(10)).Concat(plain.Take(12)).Select(c => c.Idx).ToList();
        bad.Add(bad[^1]);
        Session.Decks.Add(new Deck("Breaks it", bad));
        Session.Playing = Session.Decks[0];
    }

    /// Clickable things lie on the screen, on their own side of the rift, no button on another.
    void Taps(string where, float top, float bottom, Func<Control, bool>? skip = null)
    {
        var view = GetViewport().GetVisibleRect().Size; float Crack(float y) => view.X * Mathf.Lerp(top, bottom, y / view.Y);
        var all = Clickables().Where(c => !c.IsQueuedForDeletion()).Select(c => (C: c, R: c.GetGlobalRect())).ToList();
        bool Rolls(Node n) { for (var p = n; p != null; p = p.GetParent()) if (p is ScrollContainer) return true; return false; }   // swiped out of sight, perhaps
        all.RemoveAll(x => Rolls(x.C) || skip?.Invoke(x.C) == true);
        foreach (var (c, r) in all)
        {
            string s = c is Label l0 ? l0.Text : c.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? c.Name;
            if (r.Position.X < -1 || r.Position.Y < -1 || r.End.X > view.X + 1 || r.End.Y > view.Y + 1) Check(false, $"{where}: '{s}' is off the screen {r}");
            if (r.GetCenter().X < Crack(r.GetCenter().Y) ? r.End.X > Crack(r.GetCenter().Y) : r.Position.X < Crack(r.GetCenter().Y)) Check(false, $"{where}: '{s}' lies on the rift {r}");
            foreach (var (d, q) in all) if (d != c && !d.IsAncestorOf(c) && !c.IsAncestorOf(d) && r.Grow(-2).Intersects(q.Grow(-2))) { if (c.GetIndex() <= d.GetIndex()) Check(false, $"{where}: '{s}' {r} lies on another button {q}"); }
        }
    }

    async Task LimitedRun()
    {
        Shape(); bool ph = TouchInput.Phone;
        await Go("res://ui/DuelModes.tscn");
        string tail = (ph ? "_phone" : "") + (Lang.Code == "en" ? "" : "_" + Lang.Code);
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        var ahead = typeof(LimitedHall).GetField("ahead", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        Deck? Now() => (Deck?)typeof(LimitedHall).GetField("current", Inner)!.GetValue(Scene);
        List<Deck> Offered() => (List<Deck>)typeof(LimitedHall).GetField("decks", Inner)!.GetValue(Scene)!;
        async Task Open() { await Go("res://ui/LimitedHall.tscn"); await Wait(0.4); }
        void Look(string what) { Texts(what, 4); Taps(what, ph ? 0.6f : 0.672f, ph ? 0.55f : 0.609f); }
        float t = ph ? 0.6f : 0.672f;

        // every rule on the board; only decks that fit
        SomeDecks(3); if (!ph) Session.Decks[1].Name = "THE LONGEST DECK NAME 24";
        Check(Session.Decks.All(d => DeckRules.IsLegal(d, Session.Profile)), "the test's decks are legal");
        for (int i = 0; i < Modes.LimitedRules.Length; i++)
        {
            ahead.SetValue(null, i); var rule = Modes.LimitedRules[i]; await Open();
            Check(Session.Rule == rule && Session.Mode == GameMode.Limited && Says(rule.Name) && Labels().Any(l => l.Text == Lang.Duel(rule.Text)), $"{rule.Name}: on the board");
            Check(Offered().Count == (rule.Name == "SPEED DUEL" ? 4 : 3) && Offered().All(d => Modes.Fits(rule, d.Main.Concat(d.Extra))), $"{rule.Name}: {Offered().Count} of 4 decks offered");
            Check(Labels().Any(l => l.Text.Contains(rule.Lp.ToString()) || l.Text.Contains(rule.Lp.ToString("N0"))) || rule.Lp == 8000, $"{rule.Name}: its LP told");
            Look(rule.Name); await Shot($"lh_rule_{i}" + tail);
        }
        // a copy more than the rule allows
        var twice = new Deck("Twice", Session.Decks[0].Main.Skip(1).Append(Session.Decks[0].Main[1]));
        Check(!Modes.Fits(Modes.LimitedRules[4], twice.Main) && Modes.Fits(Modes.LimitedRules[0], twice.Main), "ONE OF EACH refuses a second copy, the others don't");
        ahead.SetValue(null, 0);
        // what is in memory
        Check(Painted().Count == 3 && Painted().All(f => f.Contains("hall_")), $"only the hall is in memory ({string.Join(" ", Painted())})");
        // picking, NEXT, back
        await Open();
        Check(Now() == Session.Decks[0], "the deck in use is picked");
        if (ph) Click(Clickables().First(c => HasText(c, "EXAM 3"))); else { var tag = Labels().First(l => l.Text == "EXAM 3").GetGlobalRect().GetCenter(); Click(Clickables().Last(c => c.GetGlobalRect().HasPoint(tag))); }
        await Wait(0.3); Check(Now()?.Name == "Exam 3" && Says("EXAM 3"), $"a tap picks another ({Now()?.Name})"); Look("picked");
        int saved = Session.Decks.Count; var playing = Session.Playing;
        await Tap("NEXT"); await Until(() => Scene is RivalSelect); await Wait(1);
        Check(Scene is RivalSelect && Session.ModeDeck is { Name: "Exam 3" } md && !ReferenceEquals(md, Session.Decks[2]) && Session.Mode == GameMode.Limited && Session.Rule != null, "NEXT: a copy of it goes on to the rivals");
        Check(Session.Playing == playing, "your deck in use elsewhere stays");
        Call("OnBack"); await Until(() => Scene is LimitedHall); await Wait(0.8);
        Check(Now()?.Name == "Exam 3" && Offered().Count == 3, "back from the rivals: the same deck picked, none added");
        // through the setup, REBUILD included
        await Tap("NEXT"); await Until(() => Scene is RivalSelect); await Wait(1);
        ((MenuBase)Scene).Choose(1); await Until(() => Scene is DuelSetup); await Wait(1);
        Check(Scene is DuelSetup && Says("EXAM 3") | Labels().Any(l => l.Text == "Exam 3"), "the setup shows it");
        await Tap("REBUILD"); await Until(() => Scene is DeckBuilder); await Wait(1);
        Check(Scene is DeckBuilder && DeckBuilder.Temp != null && ((Deck)typeof(DeckBuilder).GetField("deck", Inner)!.GetValue(Scene)!).Main.Count == 40, "REBUILD opens a copy of it with the rule's cards");
        Call("Leave"); await Until(() => Scene is LimitedHall); await Wait(0.8); Check(Scene is LimitedHall, "the builder goes back to the hall");
        // a new one
        await Tap("BUILD NEW"); await Until(() => Scene is DeckBuilder); await Wait(1);
        var building = (Deck)typeof(DeckBuilder).GetField("deck", Inner)!.GetValue(Scene)!;
        Check(building.Main.Count == 0, "BUILD NEW starts empty");
        building.Main.AddRange(Session.Decks[1].Main.Skip(1).Append(Session.Decks[2].Main.First(i => !Session.Decks[1].Main.Contains(i)))); Call("UseTemp"); await Until(() => Scene is RivalSelect); await Wait(1);
        Check(Scene is RivalSelect && Session.ModeDeck is { Name: "LIMITED DECK", Main.Count: 40 }, "START DUEL plays it");
        Call("OnBack"); await Until(() => Scene is LimitedHall); await Wait(0.8);
        Check(Now()?.Name == "LIMITED DECK" && Offered().Count == 4 && Session.Decks.Count == saved, "the hall offers the new one too, it isn't saved"); Look("with the new one"); await Shot("lh_built" + tail);
        // to the field
        await Tap("NEXT"); await Until(() => Scene is RivalSelect); await Wait(1); ((MenuBase)Scene).Choose(1); await Until(() => Scene is DuelSetup); await Wait(1);
        await Tap("START DUEL"); await Until(() => Scene is DuelField); await Wait(5);
        Check(Scene is DuelField && Painted().Count == 0, $"the duel starts, nothing painted stays ({string.Join(" ", Painted())})");
        // many, and none
        LimitedHall.Built = null; SomeDecks(13); await Open(); Check(Offered().Count == 13, "13 fit"); Look("13 decks"); await Shot("lh_many" + tail);
        if (!ph)
            for (int p = 0; p < 2; p++) { Click((Control)Scene.FindChild("Later", true, false)); await Wait(0.3); Look($"page {p + 2}"); }
        if (!ph) { Check(Labels().Count(l => l.Text.StartsWith("EXAM ")) >= 3 && Labels().Any(l => l.Text == "EXAM 13"), "the arrows turn to the last ones"); Click((Control)Scene.FindChild("Earlier", true, false)); await Wait(0.3); Check(Labels().Any(l => l.Text == "EXAM 7"), "and back"); }
        Session.Decks.Clear(); Session.Playing = null; await Open();
        Check(Now() == null && Find("NEXT") == null && Find("BUILD NEW") != null && Labels().Any(l => l.Text.StartsWith("None of your decks fits")), "no deck fits: said, BUILD NEW is the way on"); Look("none"); Check(Labels().First(l => l.Text.StartsWith("None of your")).GetGlobalRect().End.X < GetViewport().GetVisibleRect().Size.X * (ph ? 0.55f : 0.609f), "said on the light side"); await Shot("lh_none" + tail);
        Click(Clickables().Last(c => HasText(c, "BUILD NEW"))); await Until(() => Scene is DeckBuilder); Check(Scene is DeckBuilder, "and it opens the builder"); await Wait(0.8);
        await Go("res://ui/MainMenu.tscn"); await Wait(0.5); Check(Painted().Count == 0, $"every painting is let go ({string.Join(" ", Painted())})");
        ahead.SetValue(null, -1);
    }

    async Task LanRun()
    {
        Shape(); bool ph = TouchInput.Phone; string part = Demo.Arg("part") ?? "", tail = (ph ? "_phone" : "") + (Lang.Code == "en" ? "" : "_" + Lang.Code);
        await Go("res://ui/DuelModes.tscn"); Settings.LastAddress = "";
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        SomeDecks(12); Lan.RivalDeck = null; Godot.Engine.TimeScale = shots == null ? 3 : 1;   // nothing below depends on real time
        var kinds = Lan.Kinds; string At() => (string)typeof(LanLobby).GetField("at", Inner)!.GetValue(Scene)!;
        string[] file = { "regular/wall", "regular/shopwall", "regular/wall", "regular/hall", "observatory/", "regular/shopwall" };
        void Look(string what) { Texts(what, 4); Taps(what, 0.6f, ph ? 0.55f : 0.54f); }
        void Held(string what, int k) => Check(Painted().Count is 2 or 3 && Painted().All(f => f.StartsWith(file[k]) || file[k] == "regular/wall" && f == "regular/city_night.jpg"), $"{what}: only its place is in memory ({string.Join(" ", Painted())})");
        async Task Lobby(int k) { Lan.SetMode(kinds[k].Kind, 0, 1, false); if (Session.Decks.Count > 1) Session.Decks[1].Name = !ph && k == 3 ? "THE LONGEST DECK NAME 24" : "Exam 2"; await Go("res://ui/LanLobby.tscn"); await Wait(0.3); }

        if (part is "" or "list")
        {
            Lan.Mode = Lan.Kind.Duel; await Go("res://ui/LanModes.tscn"); await Wait(0.5);
            var rows = Enumerable.Range(0, 6).Select(i => (Control)Scene.FindChild($"Row{i}", true, false)).ToList();
            Check(rows.Zip(kinds).All(x => HasText(x.First, x.Second.Name)) && rows.All(r => r.Size.Y >= 84 || !ph), $"six types, {rows[0].Size.Y:0} high");
            for (int k = 0; k < 6; k++)
            {
                ((MenuBase)Scene).SetFocus(k); await Wait(0.15); await Until(() => (string)typeof(ModeList).GetField("shown", Inner)!.GetValue(Scene)! == LanLobby.PlaceFor(kinds[k].Kind)); await Wait(0.3);
                Held(kinds[k].Name, k); Texts(kinds[k].Name, 8); await Shot($"ll_{k}" + tail);
            }
            for (int k = 0; k < 6; k++)
            {
                await Go("res://ui/LanModes.tscn"); ((MenuBase)Scene).SetFocus(k); await Wait(0.5); await Tap("NEXT"); await Until(() => Scene is LanLobby); await Wait(0.6);
                Check(Scene is LanLobby && Lan.Mode == kinds[k].Kind && At() == LanLobby.PlaceFor(kinds[k].Kind), $"{kinds[k].Name}: NEXT opens its lobby in the {At()}");
                Call("OnBack"); await Until(() => Scene is LanModes); await Wait(0.5); Check((int)typeof(MenuBase).GetField("Focus", Inner)!.GetValue(Scene)! == k, $"{kinds[k].Name}: back on its row");
            }
            Call("OnBack"); await Until(() => Scene is DuelModes); Check(Scene is DuelModes, "back to the modes");
        }
        if (part is "" or "find")
            for (int k = 0; k < 6; k++)
            {
                Session.LastReplay = null; await Lobby(k); string n = kinds[k].Name;
                Check(Labels().Any(l => l.Text == "SEARCHING…"), $"{n}: searching"); Look($"{n}, searching"); Held(n, k);
                var heard = (System.Collections.IDictionary)typeof(LanLobby).GetField("heard", Inner)!.GetValue(Scene)!;
                for (int i = 0; i < 6; i++) heard[$"192.168.100.{120 + i}"] = (i == 1 ? "WWWWWWWWWWWWWWWW" : $"Mokuba {i}", (int)kinds[i].Kind, 1e9);
                await Wait(0.3); int shown = Clickables().Count(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith("MOKUBA") || l.Text.StartsWith("WWWW")));
                Check(shown >= (ph ? 2 : 5), $"{n}: {shown} duelists to click"); Look($"{n}, found"); await Shot($"lb_find_{k}" + tail);
                heard.Clear(); await Wait(0.3);
                Check(Find("HOST DUEL") != null, $"{n}: HOST DUEL");
                if (k is 0 or 3) { Call("Host"); await Wait(0.4); Check(Find("CANCEL") != null && Labels().Any(l => l.Text == "WAITING FOR A DUELIST"), $"{n}: hosting"); Look($"{n}, hosting"); await Shot($"lb_host_{k}" + tail); await Tap("CANCEL"); Check(Find("HOST DUEL") != null, $"{n}: CANCEL"); }
            }
        if (part is "" or "vs")
        {
            for (int k = 0; k < 6; k++)
                foreach (int state in new[] { 0, 1, 2 })   // they are ready, both, a match under way with a deck of the mode
                {
                    var kind = kinds[k].Kind; string n = $"{kinds[k].Name} vs {state}";
                    Lan.PackDeck = Lan.RivalDeck = null; Lan.Wins = Lan.Losses = 0; Session.LastReplay = null;
                    await Lobby(k);
                    if (state > 0)
                    {
                        var longest = CardDb.Shared.RivalDecks.MaxBy(d => Lang.Tr(d.Name.ToUpperInvariant()).Length)!; var (m, x) = CardDb.Shared.Deck("yugi/x_lv3");
                        Lan.PackDeck = new Deck("PACK DECK", m, x); Lan.RivalDeck = RivalDecks.Borrow(longest);
                        if (state == 2) { Lan.Bo3 = true; Lan.Wins = Lan.Losses = 1; Lan.DupKey = "paradox/x_lv7"; }
                    }
                    Lan.TheyReady = true; Call("DevVs", state == 1); if (state != 1) { Lan.TheyReady = true; Call("TheirStatus"); }
                    typeof(LanLobby).GetField("starting", Inner)!.SetValue(Scene, true);   // no link: nothing may be read from it
                    await Wait(0.3);
                    Check(Says("YOUR OPPONENT") && Labels().Any(l => l.Text == "MOKUBA") && Find(state == 1 ? "NOT READY" : "READY") != null, $"{n}: the opponent, the button");
                    if (!ph) Check(Labels().First(l => l.Text == "Waiting for you").IsVisibleInTree() == (state != 1), $"{n}: 'Waiting for you' only while they wait");
                    Look(n); await Shot($"lb_vs_{k}_{state}" + tail);
                    Lan.Them = null; Lan.TheyReady = false; Lan.Bo3 = false; Lan.DupKey = "";
                }
            // the host's type arrives: the place changes under you
            Lan.PackDeck = null; await Lobby(0);
            foreach (int k in new[] { 3, 1, 4, 3, 2, 5, 0 })
            {
                Session.Decks[1].Name = "Exam 2"; Lan.SetMode(kinds[k].Kind, 0, 1, false); Call("Kinds"); Call("Decks"); await Wait(0.3);
                Check(At() == LanLobby.PlaceFor(kinds[k].Kind) && Says(kinds[k].Name), $"now {kinds[k].Name}: the {At()}"); Held(kinds[k].Name, k); Look($"changed to {kinds[k].Name}");
            }
            // SAVE REPLAY has its place, no deck has its words
            Session.LastReplay = new Replay();
            foreach (int k in new[] { 0, 3 }) { await Lobby(k); Check(Find("SAVE REPLAY") != null, "SAVE REPLAY"); Look($"{kinds[k].Name}, replay"); await Shot($"lb_replay_{k}" + tail); }
            Session.LastReplay = null; Session.Decks.Clear(); Session.Playing = null;
            foreach (int k in new[] { 0, 3 }) { await Lobby(k); Look($"{kinds[k].Name}, no deck"); await Shot($"lb_none_{k}" + tail); }
        }
        if (part is "" or "side") await RuleInMatch(tail);
        if (part is "" or "build") await LanBuild(tail);
        await Go("res://ui/MainMenu.tscn"); await Wait(0.5); Check(Painted().Count == 0, $"every painting is let go ({string.Join(" ", Painted())})");
    }

    /// Between the duels of a LAN LIMITED match the rule still holds: cards it forbids can't come in from the Side Deck, and a
    /// deck that breaks it is refused, there and in the lobby. A real link, both ends in this game (its own port).
    async Task RuleInMatch(string tail)
    {
        Godot.Engine.TimeScale = 1;
        var db = CardDb.Shared; var own = db.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0).DistinctBy(c => c.Name).ToList();
        SomeDecks(1); var good = Session.Decks[0]; var bad = good.Copy(); var trap = own.First(c => c.IsTrap); bad.Main[0] = trap.Idx;
        int spare = own.First(c => c.IsNormalMonster && c.Level <= 4 && !good.Main.Contains(c.Idx)).Idx; var high = own.First(c => c.IsMonster && !c.IsFusion && !c.IsNormalMonster && c.Level > 4);
        LanLink far = null!;
        async Task Link(int rule, bool bo3 = true)
        {
            Lan.Close(); far?.Dispose(); await Wait(0.2);
            var host = LanLink.Host(default); await Wait(0.2); far = await LanLink.Join("127.0.0.1", default); Lan.Link = await host;
            Lan.Them = new Lan.Peer("Mokuba", 0, Shop.DefaultMat, Shop.DefaultBack, Shop.DefaultFrame, "joey", "");
            Lan.SetMode(Lan.Kind.Limited, rule, 0, bo3); Lan.Wins = 1; Session.Playing = good;
        }
        async Task Side(int rule, params int[] side) { await Link(rule); Session.MatchDeck = good.Copy(); Session.MatchDeck.Side.AddRange(side); await Go("res://ui/SideDeck.tscn"); }
        Deck Now() => (Deck)typeof(SideDeck).GetField("deck", Inner)!.GetValue(Scene)!;
        void Tap(int card, bool side) => Call("Pick", db.Get(card), side);
        async Task Try(int inn, int outt, bool allowed, string what)
        {
            Call("Reset"); Tap(inn, true); Tap(outt, false); await Wait(0.7);
            Check(Now().Main.Contains(inn) == allowed && Now().Side.Contains(inn) != allowed, $"{what}: {(allowed ? "comes in" : "stays out")}, its card picked first");
            Call("Reset"); Tap(outt, false); Tap(inn, true); await Wait(0.7);
            Check(Now().Main.Contains(inn) == allowed && Now().Side.Contains(inn) != allowed, $"{what}: the same the other way round");
            Check(Modes.Fits(Lan.Rule, Now().Main.Concat(Now().Extra)), $"{what}: the deck keeps to {Lan.Rule.Name}");
        }
        await Side(1, trap.Idx, spare); await Try(trap.Idx, good.Main[0], false, "NO TRAPS, a Trap"); await Try(spare, good.Main[0], true, "NO TRAPS, a monster");
        Call("Reset"); Tap(trap.Idx, true); await Wait(0.3); Check(Says("Today's rule doesn't allow this card.") && Labels().Any(l => l.Text.Contains(Lang.Tr("NO TRAPS"))), "it says why, the rule is on the screen"); Texts("side deck", 4); Tap(good.Main[0], false); await Wait(0.4); await Shot("sd_rule" + tail);
        await Side(0, high.Idx, spare); await Try(high.Idx, good.Main[0], false, "NORMAL MONSTERS ONLY, an Effect monster");
        // ONE OF EACH: a second copy only in exchange for the first
        await Side(4, good.Main[0], spare); Tap(good.Main[0], true); Tap(good.Main[1], false); await Wait(0.7);
        Check(Now().Main.Count(i => i == good.Main[0]) == 1 && Now().Main.Contains(good.Main[1]), "ONE OF EACH: no second copy"); await Try(spare, good.Main[1], true, "ONE OF EACH, a new card");
        // no rule, no limits: a DUEL match, and a match against the CPU
        await Link(1); Lan.SetMode(Lan.Kind.Duel, 1, 0, true); Session.MatchDeck = good.Copy(); Session.MatchDeck.Side.Add(trap.Idx); await Go("res://ui/SideDeck.tscn");
        Tap(trap.Idx, true); Tap(good.Main[0], false); await Wait(0.7); Check(Now().Main.Contains(trap.Idx), "a DUEL match takes any card");
        Lan.Mode = Lan.Kind.Limited; Lan.Close(); Session.MatchDeck = good.Copy(); Session.MatchDeck.Side.Add(trap.Idx); Session.Match = true; Session.Mode = GameMode.Regular; await Go("res://ui/SideDeck.tscn");
        Tap(trap.Idx, true); Tap(good.Main[0], false); await Wait(0.7); Check(Now().Main.Contains(trap.Idx), "so does a match against the CPU"); Session.Match = false;

        // the deck that arrives
        void Send(Deck d) => far.Send(new LanLink.Msg { T = "deck", Main = d.Main.ToArray(), Extra = d.Extra.ToArray() });
        await Side(1, spare); Send(good); await Wait(0.6); Check(Scene is SideDeck && Lan.On && Lan.TheirMain.SequenceEqual(good.Main), "between duels a deck that fits is taken");
        await Side(1, spare); Send(bad); await Until(() => Scene is LanLobby, 20); await Wait(0.5);
        Check(Scene is LanLobby && !Lan.On && Says("Your opponent's deck breaks today's rule."), "between duels one that breaks it is refused, and the lobby says why"); Texts("refused", 4);
        await Go("res://ui/LanModes.tscn"); await Go("res://ui/LanLobby.tscn"); Check(!Says("Your opponent's deck breaks today's rule."), "said once");
        Session.MatchDeck = null; await Link(1, false); Lan.Wins = 0; await Go("res://ui/LanLobby.tscn"); Send(good); await Wait(0.6); Check(Lan.On && Lan.TheyReady, "in the lobby a deck that fits is taken");
        await Link(1, false); Lan.Wins = 0; await Go("res://ui/LanLobby.tscn"); Send(bad); await Wait(0.8); Check(!Lan.On && !Lan.TheyReady && Says("Your opponent's deck breaks today's rule."), "in the lobby one that breaks it is refused");
        Lan.Close(); far.Dispose(); Session.MatchDeck = null;
    }

    /// BUILD NEW in the LAN LIMITED lobby, before and after a friend joined (a real link, both ends in this game).
    async Task LanBuild(string tail)
    {
        Godot.Engine.TimeScale = 1; bool ph = TouchInput.Phone;
        void Look(string what) { Texts(what, 4); Taps(what, 0.6f, ph ? 0.55f : 0.54f); }
        Deck Making() => (Deck)typeof(DeckBuilder).GetField("deck", Inner)!.GetValue(Scene)!;
        SomeDecks(3); var playing = Session.Playing = Session.Decks[^1]; int saved = Session.Decks.Count; LimitedHall.Built = null;   // in use: the one that breaks the rule
        var cards = Session.Decks[1].Main.Skip(1).Append(Session.Decks[2].Main.First(i => !Session.Decks[1].Main.Contains(i))).ToList();
        Lan.Close(); Lan.SetMode(Lan.Kind.Limited, 1, 0, false); await Go("res://ui/LanLobby.tscn"); await Wait(0.3);
        Check(Session.Playing == playing && Lan.MyDeck != null && Modes.Fits(Lan.Rule, Lan.MyDeck.Main), "a deck that fits is picked, your deck in use elsewhere stays"); Look("lobby"); await Shot("lx_lobby" + tail);
        await Tap("BUILD NEW"); await Until(() => Scene is DeckBuilder); await Wait(1);
        Check(Scene is DeckBuilder && Making().Main.Count == 0 && DeckBuilder.Temp?.Rule == Lan.Rule.Name && DeckBuilder.Temp.Pool.Owned.Keys.All(i => !CardDb.Shared.Get(i).IsTrap), "BUILD NEW opens the builder, empty, with the host's rule's cards");
        Check(Find("USE THIS DECK") != null && Find("START DUEL") == null, "its button takes the deck to the lobby"); Texts("builder", 4); await Shot("lx_builder" + tail);
        Call("OnBack"); await Until(() => Scene is LanLobby); await Wait(0.8); Check(Scene is LanLobby && Lan.Mode == Lan.Kind.Limited, "back goes to the lobby");
        await Tap("BUILD NEW"); await Until(() => Scene is DeckBuilder); await Wait(1); Making().Main.AddRange(cards);
        await Tap("USE THIS DECK"); await Until(() => Scene is LanLobby); await Wait(0.8);
        Check(Scene is LanLobby && Lan.MyDeck is { Name: "LIMITED DECK" } b && b.Main.Order().SequenceEqual(cards.Order()) && Session.Decks.Count == saved && Session.Playing == playing, "USE THIS DECK: picked in the lobby, not saved"); Look("built"); await Shot("lx_built" + tail);
        await Tap("REBUILD"); await Until(() => Scene is DeckBuilder); await Wait(1); Check(Scene is DeckBuilder && Making().Main.Count == 40, "REBUILD opens it again"); Call("OnBack"); await Until(() => Scene is LanLobby); await Wait(0.8);
        Check(Lan.MyDeck is { Name: "LIMITED DECK" }, "leaving without a change keeps it");
        // hosting: leaving would stop it
        Call("Host"); await Wait(0.4); Check(Find("BUILD NEW") == null && Find("REBUILD") == null, "no building while hosting"); Look("hosting"); await Tap("CANCEL");
        // a friend is there, ready while you build
        var h = LanLink.Host(default); await Wait(0.2); using var far = await LanLink.Join("127.0.0.1", default); Lan.Link = await h;
        Lan.Them = new Lan.Peer("Mokuba", 0, Shop.DefaultMat, Shop.DefaultBack, Shop.DefaultFrame, "joey", "");
        LimitedHall.Built = null; await Go("res://ui/LanLobby.tscn"); await Wait(0.3);
        await Tap("BUILD NEW"); await Until(() => Scene is DeckBuilder); await Wait(0.5); far.Send(new LanLink.Msg { T = "deck", Main = Session.Decks[0].Main.ToArray(), Extra = System.Array.Empty<int>() }); await Wait(0.5);
        Making().Main.AddRange(cards); await Tap("USE THIS DECK"); await Until(() => Scene is LanLobby); await Wait(0.8);
        Check(Lan.On && Lan.TheyReady && Lan.MyDeck is { Name: "LIMITED DECK" }, "still connected, they are READY, your deck picked"); Look("connected");
        await Tap("READY"); LanLink.Msg? got = null; for (int i = 0; i < 20 && got?.T != "deck"; i++) { while (far.TryRead(out var m)) if (m.T == "deck") { got = m; break; } await Wait(0.1); }
        Check(got?.Main != null && got.Main.Order().SequenceEqual(cards.Order()), "READY sends the deck you built"); await Until(() => Scene is DuelField, 40); Check(Scene is DuelField, "and the duel starts"); await Wait(3);
        Lan.Close();
        // nothing fits: BUILD NEW is still there; a new rule drops a built deck that breaks it
        LimitedHall.Built = null; Session.Decks.RemoveRange(0, 3); Lan.SetMode(Lan.Kind.Limited, 1, 0, false); await Go("res://ui/LanLobby.tscn"); await Wait(0.4);
        Check(Lan.MyDeck == null && Find("BUILD NEW") != null && Labels().Any(l => l.Text.StartsWith("None of your decks fits")), "no deck fits: BUILD NEW"); Look("none"); await Shot("lx_none" + tail);
        LimitedHall.Built = Session.Decks[0].Copy("LIMITED DECK"); await Go("res://ui/LanLobby.tscn"); await Wait(0.3); Check(Lan.MyDeck == null, "a built deck that breaks the host's rule isn't offered");
        LimitedHall.Built = null; Check(DeckBuilder.Temp == null, "the builder is the ordinary one again");
    }

    async Task LanPair(bool host)
    {
        Shape(); await Go("res://ui/DuelModes.tscn"); SomeDecks(3); Lan.SetMode(host ? Lan.Kind.Limited : Lan.Kind.Pack, 0, 0, host);
        if (!host) Session.Playing = Session.Decks[^1];   // breaks the rule: may not come along
        await Go("res://ui/LanLobby.tscn"); await Wait(0.5);
        if (host) Call("Host"); else { await Wait(2); Call("Join", "127.0.0.1"); }
        await Until(() => Lan.On && Lan.Them != null && Lan.Mode == Lan.Kind.Limited, 100); await Wait(0.5);
        string at = (string)typeof(LanLobby).GetField("at", Inner)!.GetValue(Scene)!;
        Check(Lan.On && Lan.Mode == Lan.Kind.Limited && Lan.BestOf3 && at == "hall", $"both in the exam hall, best of three (at {at})");
        Check(Lan.MyDeck != null && Modes.Fits(Lan.Rule, Lan.MyDeck.Main), $"a deck that fits is picked ({Lan.MyDeck?.Name})");
        Texts("pair", 4); if (!host) Check(Labels().Any(l => l.Text.Contains(Lang.Tr("SET BY THE HOST"))), "the guest is told who chose");
        await Tap("READY"); await Until(() => Scene is DuelField, 100); await Wait(3);
        Check(Scene is DuelField && Session.Rule == Lan.Rule && Lan.TheirMain.Length == 40 && Painted().Count == 0, $"both READY: the duel starts under the rule (now {Scene?.Name})");
        await Wait(3);
    }
}
