using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--sidedeck [--part=swap|sizes|match|speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA): SIDE DECK
/// with real presses. `swap`: picking, what stays bright, swapping both ways, the gold tabs, UNDO; `sizes`: small, big and huge decks, long names;
/// `match`: duel 1 to 3 through real duels; `speed`: what a pick and a swap cost.
public partial class UiSmoke
{
    sealed record Lying(CardData D, bool Side, bool From, bool On, bool Came, bool Dim, Control Root, Rect2 Home, object T);
    List<Lying> OnTable() => ((System.Collections.IEnumerable)Get(Scene, "tiles")!).Cast<object>().Select(t => new Lying((CardData)Get(t, "D")!, (bool)Get(t, "Side")!, (bool)Get(t, "From")!, (bool)Get(t, "On")!, (bool)Get(t, "Came")!, (bool)Get(t, "Dim")!, (Control)Get(t, "Root")!, (Rect2)Get(t, "Home")!, t)).ToList();
    Deck SideNow() => (Deck)Get(Scene, "deck")!;
    static string Cards(IEnumerable<int> l) => string.Join(",", l.OrderBy(i => i));
    static string Whole(Deck d) => Cards(d.Main) + "|" + Cards(d.Extra) + "|" + Cards(d.Side);

    /// Every card on the table: as the deck says, on the screen, on its own side of the rift, none on another (piled Fusions aside).
    void Table(string what)
    {
        bool ph = TouchInput.Phone; var view = GetViewport().GetVisibleRect().Size; var all = OnTable(); var d = SideNow();
        Check(Cards(all.Where(t => !t.Side && !t.D.IsFusion).Select(t => t.D.Idx)) == Cards(d.Main) && Cards(all.Where(t => !t.Side && t.D.IsFusion).Select(t => t.D.Idx)) == Cards(d.Extra) && Cards(all.Where(t => t.Side).Select(t => t.D.Idx)) == Cards(d.Side), $"{what}: the table shows the deck ({d.Main.Count} / {d.Extra.Count} / {d.Side.Count})");
        float Crack(float y) => view.X * Mathf.Lerp(ph ? 0.612f : 0.668f, ph ? 0.578f : 0.652f, y / view.Y);
        foreach (var t in all)
        {
            var r = new Rect2(t.Root.Position, t.Root.Size); var home = t.On ? new Rect2(t.Home.Position - new Vector2(0, t.Home.Size.X * 0.1f), t.Home.Size) : t.Home;
            if (r.Position.DistanceTo(home.Position) > 1 || r.Size.DistanceTo(home.Size) > 1) Check(false, $"{what}: {t.D.Name} lies at {r}, not {home}");
            if (r.Position.X < 0 || r.Position.Y < 0 || r.End.X > view.X || r.End.Y > view.Y) Check(false, $"{what}: {t.D.Name} is off the screen {r}");
            if (t.Side ? r.Position.X < Crack(r.Position.Y) + 6 : r.End.X > Crack(r.End.Y) - 6) Check(false, $"{what}: {t.D.Name} lies on the rift {r}");
        }
        var homes = all.Select(t => (t.Home, Fusion: t.D.IsFusion && !t.Side)).ToList(); bool piled = homes.Count(h => h.Fusion) > 1 && homes.Where(h => h.Fusion).Select(h => h.Home.Position.X).Distinct().OrderBy(x => x).Take(2).ToArray() is [var a, var b] && b - a < homes.First(h => h.Fusion).Home.Size.X;
        Check(!homes.Where((h, i) => homes.Skip(i + 1).Any(q => h.Home.Grow(-1).Intersects(q.Home.Grow(-1)) && !(piled && h.Fusion && q.Fusion))).Any(), $"{what}: no card on another{(piled ? " (Fusions piled)" : "")}");
        GD.Print($"     {what}: cards {homes.First(h => !h.Fusion).Home.Size.X:0} wide, side {all.Where(t => t.Side).Select(t => t.Home.Size.X).FirstOrDefault():0}");
        Texts(what, 6);
    }
    Lying Copy(int card, bool side) => OnTable().First(t => t.D.Idx == card && t.Side == side);
    async Task Tap(Lying t) { var r = t.Root.GetGlobalRect(); await Press(r.Position + r.Size * new Vector2(0.25f, 0.5f)); }

    async Task SideRun()
    {
        Shape(); string part = Demo.Arg("part") ?? "", tail = DeckTail;
        await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close(); Session.ClearMode(); Session.Tour = null; Session.RollPicks();
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        if (part == "speed") { await SideSpeed(); return; }
        if (part is "" or "swap") await SideSwap(tail);
        if (part is "" or "sizes") await SideSizes(tail);
        if (part is "" or "match") await SideMatch(tail);
        await Go("res://ui/MainMenu.tscn"); await Wait(0.5); Check(Shrined().Count == 0, $"every painting is let go ({string.Join(" ", Shrined())})");
    }

    /// 40 cards with doubles, 4 Fusions; 9 Side Deck cards, one of them a Fusion and one a copy of a Main Deck card.
    static Deck Sample()
    {
        SomeDecks(2); var own = CardDb.Shared.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0).DistinctBy(c => c.Name).ToList(); var d = Session.Decks[0];
        d.Main[1] = d.Main[2] = d.Main[0]; var fus = own.Where(c => c.IsFusion).Take(5).Select(c => c.Idx).ToList(); d.Extra.AddRange(fus.Take(4));
        d.Side.AddRange(own.Where(c => c.IsTrap).Take(5).Concat(own.Where(c => c.IsMonster && !c.IsFusion && !c.IsNormalMonster).Take(2)).Select(c => c.Idx)); d.Side.Add(fus[4]); d.Side.Add(d.Main[5]);
        return d;
    }
    async Task OpenSide(Deck d, int won = 1, int lost = 0) { Session.Playing = d; Session.Selected = int.TryParse(Demo.Arg("rival"), out int r) ? r : 1; Session.Match = true; (Session.MatchWins, Session.MatchLosses) = (won, lost); Session.MatchDeck = d.Copy(); await Go("res://ui/SideDeck.tscn"); await Wait(0.4); }

    async Task SideSwap(string tail)
    {
        bool ph = TouchInput.Phone; var mine = Sample(); string saved = Whole(mine); await OpenSide(mine); string was = Whole(SideNow());
        Table("open"); await Shot("sd_1_open" + tail); Check(!ReferenceEquals(SideNow(), mine) && was == saved, "a copy of the deck");
        Check(OnTable().All(t => !t.Dim && !t.On && !t.Came), "nothing picked: every card bright");
        Control Undo() => (Control)Get(Scene, "undoBtn")!; Check(Undo().Modulate.A < 0.5f, "nothing to undo yet"); Check(Says(Lang.F("START DUEL {0}", 2)), "START DUEL 2");
        Check(Shrined().Count(f => f.Contains("shrine")) == 2 && Shrined().All(f => f.Contains("phone") == ph || !f.Contains("shrine")), $"only this place's pictures are in memory ({string.Join(" ", Shrined())})");
        int trap = mine.Side[0], fusion = mine.Side[7], out1 = mine.Main[10], twin = mine.Side[8];
        // a Side Deck card first
        await Tap(Copy(trap, true)); var l = OnTable(); Check(l.Count(t => t.On) == 1 && l.First(t => t.On).D.Idx == trap, "picked: it rises");
        Check(l.Where(t => !t.On).All(t => t.Dim == (t.Side || t.D.IsFusion)), "only what it can trade with stays bright: the Main Deck, no Fusion"); Table("picked"); await Shot("sd_2_picked" + tail);
        await Tap(Copy(trap, true)); Check(OnTable().All(t => !t.Dim && !t.On), "picked again: dropped"); await Tap(Copy(trap, true)); Call("OnBack"); await Wait(0.3); Check(Scene is SideDeck && OnTable().All(t => !t.On), "back drops it too");
        await Tap(Copy(trap, true)); await Tap(Copy(mine.Extra[0], false)); Check(Whole(SideNow()) == was, "a Fusion doesn't trade with a Trap"); await Wait(0.3);
        await Tap(Copy(out1, false)); await Wait(0.6);
        Check(SideNow().Main.Contains(trap) && !SideNow().Side.Contains(trap) && SideNow().Side.Contains(out1) && SideNow().Main.Count == 40 && SideNow().Side.Count == 9, "the two have swapped"); Check(OnTable().Count(t => t.Came) == 1 && Copy(trap, false).Came, "the one brought in is marked"); Check(Undo().Modulate.A > 0.9f, "UNDO SWAPS is on");
        Table("one swap");
        // a deck card first; the third copy of three: that very one rises
        var third = OnTable().Where(t => t.D.Idx == mine.Main[0] && !t.Side).OrderBy(t => t.Home.Position.X).Last(); await Tap(third);
        Check(OnTable().First(t => t.On).T == third.T, "of three copies the one you press rises"); Check(OnTable().Where(t => !t.On).All(t => t.Dim == (!t.Side || t.D.IsFusion)), "and the Side Deck stays bright, but its Fusion"); await Shot("sd_2b_picked" + tail);
        await Tap(Copy(mine.Side[1], true)); await Wait(0.6); Check(SideNow().Main.Contains(mine.Side[1]) && SideNow().Main.Count(i => i == mine.Main[0]) == 2, "swapped the other way round");
        // Fusion with Fusion
        await Tap(Copy(fusion, true)); Check(OnTable().Where(t => !t.On).All(t => t.Dim == (t.Side || !t.D.IsFusion)), "a Fusion picked: only Fusions stay bright"); await Tap(Copy(mine.Extra[1], false)); await Wait(0.6);
        Check(SideNow().Extra.Contains(fusion) && SideNow().Side.Contains(mine.Extra[1]) && SideNow().Extra.Count == 4 && OnTable().Count(t => t.Came) == 3, "Fusion for Fusion; three marks"); Table("three swaps"); if (!ph) { Move(Copy(trap, false).Root.GetGlobalRect().GetCenter()); await Wait(0.4); } await Shot("sd_3_swapped" + tail);
        // a second copy of a card the deck has: one mark, on the copy that came
        await Tap(Copy(twin, true)); await Tap(Copy(mine.Main[12], false)); await Wait(0.6); var two = OnTable().Where(t => t.D.Idx == twin).ToList(); Check(two.Count == 2 && two.Count(t => t.Came) == 1 && two.First(t => t.Came).From, "a second copy: only the one that came is marked");
        // and back out by hand: no mark left, as at the start
        await Tap(Copy(mine.Main[12], true)); await Tap(two.First(t => t.Came)); await Wait(0.6); Check(OnTable().Count(t => t.Came) == 3, "swapped back by hand: its mark is gone");
        // quick presses: two swaps without waiting for the cards to land
        Call("Pick", CardDb.Shared.Get(mine.Side[2]), true); Call("Pick", CardDb.Shared.Get(mine.Main[14]), false); await Wait(0.05); Call("Pick", CardDb.Shared.Get(mine.Side[3]), true); Call("Pick", CardDb.Shared.Get(mine.Main[15]), false); await Wait(0.8);
        Check(SideNow().Main.Contains(mine.Side[2]) && SideNow().Main.Contains(mine.Side[3]), "two swaps in a row"); Table("quick swaps");
        await Press(At("UNDO SWAPS")); await Wait(0.6); Check(Whole(SideNow()) == was && OnTable().All(t => !t.Came && t.Side == t.From) && Undo().Modulate.A < 0.5f, "UNDO SWAPS: all as it was"); Table("undone");
        Check(Whole(mine) == saved && Whole(Session.Playing!) == saved, "the saved deck never changed");
        if (ph)
        {
            var c = Copy(mine.Main[3], false).Root.GetGlobalRect().GetCenter(); Mouse(c, true); await Wait(0.7); Mouse(c, false); await Wait(0.4); Check(Sheet() && OnTable().All(t => !t.On), "hold reads the card and picks nothing"); Texts("sheet", 2); await Shot("sd_sheet" + tail); Call("OnBack"); await Wait(0.3);
        }
        else
        {
            var t = Copy(mine.Main[20], false); Move(t.Root.GetGlobalRect().GetCenter()); await Wait(0.6); Check((CardData?)Get(Get(Scene, "tablet")!, "Shown") == t.D, "pointing at a card shows it large");
            Do(Get(Scene, "tablet")!, "Show", CardDb.Shared.ByIdx.Values.Where(c => c.Name.Length > 0).MaxBy(c => Lang.Desc(c).Length)); await Wait(0.3); Texts("longest text", 6); await Shot("sd_long" + tail);
        }
    }

    async Task SideSizes(string tail)
    {
        var own = CardDb.Shared.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0).DistinctBy(c => c.Name).ToList(); var fus = own.Where(c => c.IsFusion).Select(c => c.Idx).ToList(); var rest = own.Where(c => !c.IsFusion).OrderBy(c => c.Idx * 7919 % 1013).Select(c => c.Idx).ToList();
        string me = Settings.PlayerName; int long_ = Array.FindIndex(Session.Roster, r => r.File == "paradox");
        foreach (var (name, m, x, s) in new[] { ("big deck", 60, 20, 15), ("no side", 40, 6, 0), ("no fusion", 41, 0, 15), ("huge", 80, 20, 15), ("80 fusions", 80, 80, 15) })
        {
            var d = new Deck(name, rest.Take(m), fus.Take(x)); d.Side.AddRange(rest.Skip(m).Take(s)); Settings.PlayerName = name == "huge" ? "Christopherson" : name == "big deck" ? "Maximilian Joe" : me;
            await OpenSide(d, 1, 1); if (name != "no side") { Session.Selected = long_; await Go("res://ui/SideDeck.tscn"); await Wait(0.4); }
            Table(name); await Shot($"sd_{name.Replace(' ', '_')}{tail}"); Check(Says(Lang.F("START DUEL {0}", 3)), "START DUEL 3");
            if (s > 0) { await Tap(OnTable().First(t => t.Side)); await Tap(OnTable().Last(t => !t.Side && !t.D.IsFusion)); await Wait(0.6); Check(OnTable().Count(t => t.Came) == 1, $"{name}: swapped"); Table(name + ", swapped"); }
            else { await Tap(OnTable().First()); Check(OnTable().Count(t => t.On) == 1, "no Side Deck: a card can still be picked, nothing breaks"); }
        }
        Settings.PlayerName = me;
    }

    /// A match through real duels: you give up duel 1, swap, win duel 2 (counted as the duel does), swap again, lose duel 3.
    async Task SideMatch(string tail)
    {
        var mine = Sample(); mine.Side.RemoveAt(8); Session.ClearMode(); string saved = Whole(mine); Session.Playing = mine; Session.Selected = 1; Session.Match = true; Session.MatchWins = Session.MatchLosses = 0; Session.MatchDeck = mine.Copy(); Session.RpsCall = false; Session.YouFirst = true;
        Duel? D() => Scene is DuelField ? (Duel?)Get(Scene, "D") : null; int[] Mine() => D()!.P(0).Deck.Concat(D()!.P(0).Hand).Select(c => c.Data.Idx).ToArray();
        async Task Field(string what) { await Until(() => D() != null && D()!.P(0).Hand.Count >= 5, 200); await Wait(3); Check(D() != null && Cards(Mine()) == Cards(Session.MatchDeck!.Main), $"{what}: played with the match's deck"); }
        async Task GiveUp(Func<bool> then) { Call("Surrender"); await Until(then, 200); await Wait(1.2); }
        await Go("res://ui/field/DuelField.tscn"); await Field("duel 1"); await GiveUp(() => Scene is SideDeck);
        Check(Scene is SideDeck && Session.MatchLosses == 1 && Labels().Any(l => l.Text.Contains("0 – 1")), "duel 1 lost: SIDE DECK at 0 – 1"); Table("after duel 1");
        int a = mine.Side[0], b = mine.Side[1]; await Tap(Copy(a, true)); await Tap(Copy(mine.Main[10], false)); await Wait(0.6); Check(SideNow().Main.Contains(a), "swapped");
        await Press(At(Lang.F("START DUEL {0}", 2))); await Until(() => Scene is DuelField, 100); await Field("duel 2"); Check(Mine().Contains(a) && !Mine().Contains(mine.Main[10]), "the card brought in is in it, the other one isn't");
        Check(Session.FinishDuel(0, "test"), "duel 2 won: not over"); await Go("res://ui/SideDeck.tscn"); await Wait(0.5); Check(Labels().Any(l => l.Text.Contains("1 – 1")) && Says(Lang.F("START DUEL {0}", 3)), "SIDE DECK at 1 – 1, START DUEL 3");
        Check(SideNow().Main.Contains(a) && OnTable().All(t => !t.Came), "the deck as you left it, nothing marked yet"); string before3 = Whole(SideNow());
        await Tap(Copy(b, true)); await Tap(Copy(mine.Main[11], false)); await Wait(0.6); await Press(At("UNDO SWAPS")); await Wait(0.6); Check(Whole(SideNow()) == before3, "UNDO SWAPS takes back only this break's swaps"); await Tap(Copy(b, true)); await Tap(Copy(mine.Main[11], false)); await Wait(0.6);
        await Press(At(Lang.F("START DUEL {0}", 3))); await Until(() => Scene is DuelField, 100); await Field("duel 3"); Check(Mine().Contains(a) && Mine().Contains(b), "both cards brought in are in it");
        await GiveUp(() => Scene is Results); Check(Scene is Results && Session.MatchLosses == 2, "duel 3 lost: the results"); Check(Whole(mine) == saved && Whole(Session.Playing!) == saved, "the saved deck is as it was before the match");
        Session.Match = false; Session.MatchDeck = null;
    }

    /// `--sidelan=host` and `--sidelan=join` (two games at once, each its own APPDATA): a LIMITED match. The guest gives up duel 1; both swap, the guest
    /// is ready first; duel 2 is played with the swapped decks; the host gives it up; before duel 3 the guest hangs up.
    async Task SideLan(bool host)
    {
        await LanPair(host); Duel? D() => Scene is DuelField ? (Duel?)Get(Scene, "D") : null; string tail = "_lan_" + (host ? "host" : "join") + DeckTail;
        async Task Rps()   // the host wins and lets the guest begin
        {
            await Until(() => Medals().Count == 3, 100); await Wait(host ? 1.5 : 0.8); await Press(Medals()[host ? 1 : 0]);
            if (host) { await Until(() => Labels().Any(l => l.Text == Lang.Tr("GO SECOND")), 60); await Wait(1); await Press(new Vector2(300, 100)); }
            await Until(() => D() != null && D()!.P(0).Hand.Count >= 5, 100); await Wait(5);
        }
        await Rps(); var deck = Lan.MyDeck!.Copy(); var own = CardDb.Shared.ByIdx.Values.Where(c => c.Name.Length > 0 && Session.Profile.Count(c.Idx) > 0 && DeckRules.Limit(c) > 0 && !deck.Main.Contains(c.Idx)).DistinctBy(c => c.Name).ToList();
        int inn = own.Where(c => c.IsNormalMonster).Skip(host ? 0 : 1).First().Idx, no = own.First(c => c.IsMonster && !c.IsFusion && !c.IsNormalMonster).Idx, outt = deck.Main[3]; deck.Side.AddRange(new[] { inn, no }); Session.MatchDeck = deck;
        if (!host) Call("Surrender");
        await Until(() => Scene is SideDeck, 160); await Wait(1.2); Check(Scene is SideDeck && Labels().Any(l => l.Text.Contains(host ? "1 – 0" : "0 – 1")), "both at the Side Deck, each with its own score"); Table("LAN, open");
        Check(Says(Lan.Rule.Name), "today's rule is on the screen"); Check(Copy(no, true).Dim && !Copy(inn, true).Dim, "the card the rule forbids is dark");
        await Tap(Copy(no, true)); await Wait(0.2); Check(Says("Today's rule doesn't allow this card.") && !Copy(no, true).On, "pressed: it says why"); Texts("LAN, refused", 6); await Shot("sd_7_forbidden" + tail);
        await Tap(Copy(inn, true)); await Tap(Copy(outt, false)); await Wait(0.6); Check(SideNow().Main.Contains(inn), "swapped");
        if (host) { await Until(() => Says(Lang.F("{0} IS READY", Lan.TheirName)), 100); Check(Says(Lang.F("{0} IS READY", Lan.TheirName)), "told that the guest is ready"); Texts("LAN, they are ready", 6); await Shot("sd_8_ready" + tail); await Wait(1); }
        await Press(At(Lang.F("START DUEL {0}", 2)));
        if (!host)
        {
            Check(Scene is SideDeck && Says(Lang.F("WAITING FOR {0}…", Lan.TheirName)) && Find(Lang.F("START DUEL {0}", 2)) == null, "START: waiting for the host, no START any more"); Texts("LAN, waiting", 6); await Shot("sd_6_waiting" + tail);
            string sent = Whole(SideNow()); await Tap(OnTable().First(t => t.Side && !t.Dim)); Call("Reset"); await Wait(0.3); Check(Whole(SideNow()) == sent && OnTable().All(t => !t.On), "the deck is sent: no more swaps, no undo");
        }
        await Until(() => Scene is DuelField, 160); Check(Scene is DuelField, "duel 2 opens for both"); await Rps(); Check(Lan.MyDeck!.Main.Contains(inn) && Lan.TheirMain.Length == 40 && D()!.P(0).Deck.Concat(D()!.P(0).Hand).Concat(D()!.P(1).Deck).Concat(D()!.P(1).Hand).Any(c => c.Data.Idx == inn), "played with the swapped deck");
        await Wait(host ? 2 : 0); if (host) Call("Surrender"); await Until(() => Scene is SideDeck, 160); await Wait(1.2); Check(Scene is SideDeck && Labels().Any(l => l.Text.Contains("1 – 1")) && Says(Lang.F("START DUEL {0}", 3)), "1 – 1, START DUEL 3");
        if (!host) { await Wait(3); Lan.Close(); await Wait(1); return; }
        await Until(() => Scene is LanLobby, 200); await Wait(1); Check(Scene is LanLobby && !Lan.On, "the guest hung up: back in the lobby, no crash"); Texts("lobby after", 3);
    }

    async Task SideSpeed()
    {
        if (DisplayServer.GetName() != "headless") DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var d = Sample(); var db = CardDb.Shared; var open = new List<double>();
        for (int i = 0; i < 5; i++)   // the longest frame while it opens, coming from the main menu; the first one reads the card pictures too
        {
            await OpenSide(d); await Go("res://ui/MainMenu.tscn"); await Wait(0.5); while (!RiftMenu.Painted("res://ui/SideDeck.tscn")) await Wait(0.02); GetTree().ChangeSceneToFile("res://ui/SideDeck.tscn"); double most = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); var run = System.Diagnostics.Stopwatch.StartNew();
            while (run.ElapsedMilliseconds < 600) { sw.Restart(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); most = Math.Max(most, sw.Elapsed.TotalMilliseconds); } open.Add(most);
        }
        GD.Print($"SPEED opening, longest frame: {string.Join(" ", open.Select(x => $"{x:0}"))} ms"); await Wait(1);
        var picks = new List<double>(); var swaps = new List<double>(); var worst = new List<double>(); var rest = new List<double>();
        for (int i = 0; i < 24; i++)
        {
            var side = db.Get(SideNow().Side.Where(k => !db.Get(k).IsFusion).ElementAt(i % 7)); var main = db.Get(SideNow().Main[(i * 5) % 40]);
            var sw = System.Diagnostics.Stopwatch.StartNew(); Do(Scene, "Pick", side, true); picks.Add(sw.Elapsed.TotalMilliseconds); await Wait(0.25);
            sw.Restart(); Do(Scene, "Pick", main, false); swaps.Add(sw.Elapsed.TotalMilliseconds);
            double most = 0; var run = System.Diagnostics.Stopwatch.StartNew(); while (run.ElapsedMilliseconds < 700) { sw.Restart(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double f = sw.Elapsed.TotalMilliseconds; most = Math.Max(most, f); rest.Add(f); }
            worst.Add(most);
        }
        foreach (var l in new[] { picks, swaps, worst, rest }) l.Sort();
        GD.Print($"SPEED pick {picks[12]:0.0} ms (90% {picks[21]:0.0}), swap {swaps[12]:0.0} ms (90% {swaps[21]:0.0}), longest frame during a swap {worst[12]:0.0} ms (90% {worst[21]:0.0}), ordinary frame {rest[rest.Count / 2]:0.0} ms, nodes {Scene.FindChildren("*", "", true, false).Count}, textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB");
    }
}
