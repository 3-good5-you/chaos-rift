using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--duelmodes [--part=look|blend|mouse] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless): the DUEL list: every row, its words and its
/// painting (only that one in memory), hover and taps through real events, a sweep over the rows, today's rule, a saved
/// Gauntlet, where each mode leads, coming back to the same row, and nothing painted left for a duel.
public partial class UiSmoke
{
    static readonly string[] Lands = { "regular/wall_day.jpg", "regular/shopwall_day.jpg", "regular/shopwall_night.jpg", "regular/hall_day.jpg", "regular/hall_night.jpg", "regular/hall_board.webp", "gauntlet/night.jpg", "observatory/day.jpg", "observatory/night.jpg",
        "observatory/day_phone.jpg", "observatory/night_phone.jpg", "tournament/desert.jpg", "gauntlet/tower_0.jpg", "gauntlet/tower_1.jpg", "gauntlet/tower_2.jpg", "gauntlet/tower_3.jpg" };
    static List<string> InMemory() => Lands.Concat(Enumerable.Range(0, 8).Select(i => $"challenge_map/map_{i}.jpg")).Concat("academy castle city coast crystal fair haunted peaks swamp temple town volcano".Split(' ').Select(p => $"regular/{p}_night.jpg"))
        .Where(f => ResourceLoader.HasCached("res://assets/" + f)).ToList();

    async Task ModesRun()
    {
        Shape();
        bool ph = TouchInput.Phone;
        F Of<F>(string n) => (F)typeof(DuelModes).GetField(n, Inner)!.GetValue(Scene)!;
        int At() => (int)typeof(MenuBase).GetField("Focus", Inner)!.GetValue(Scene)!;
        string Shown() => Of<string>("shown");
        bool Blending() => Of<Control?>("old") != null;
        List<Control> Rows() => Enumerable.Range(0, 10).Select(i => (Control)Scene.FindChild($"Row{i}", true, false)).ToList();
        async Task Here(int row) { await Go("res://ui/DuelModes.tscn"); ((MenuBase)Scene).SetFocus(row); await Settled(); }
        string[] names = { "REGULAR", "RIVAL DECKS", "GAUNTLET", "PACK DUEL", "LIMITED DUEL", "LEGEND", "CHAOS DUEL", "CHALLENGES", "TOURNAMENT", "LAN DUEL" };
        string[] places = { "wall", "shop", "tower", "observatory", "hall", "wall", "wall", "map", "desert", "wall" };
        string[] files = { "regular/", "regular/", "gauntlet/", "observatory/", "regular/", "regular/", "regular/", "challenge_map/", "tournament/", "regular/" };
        async Task Settled() { await Wait(0.15); await Until(() => Shown() == places[At()] && !Blending()); }

        async Task Mouse()   // real events
        {
            var vp = GetViewport();
            void Move(Vector2 p) => vp.PushInput(new InputEventMouseMotion { Position = p, GlobalPosition = p }, true);
            void Press(Vector2 p) { foreach (bool down in new[] { true, false }) vp.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = p, GlobalPosition = p }, true); }
            Vector2 End(int i) => new(Rows()[i].GetGlobalRect().End.X - 6, Rows()[i].GetGlobalRect().GetCenter().Y);   // far from the word
            if (!ph)
            {
                vp.NotifyMouseEntered();   // a window ignores a pointer that never came in
                foreach (int row in new[] { 5, 7 }) { Move(End(row) - new Vector2(40, 0)); await Wait(0.05); Move(End(row)); await Until(() => At() == row, 4); Check(At() == row, $"the mouse picks {names[row]} anywhere on its row (picked {At()})"); }
            }
            else { Press(End(7)); await Wait(0.2); Check(At() == 7 && Scene is DuelModes, "the first tap only picks"); await Settled(); }
            await Settled(); Press(End(7)); vp.NotifyMouseExited(); await Until(() => Scene is ChallengeSelect); Check(Scene is ChallengeSelect, ph ? "the second tap goes" : "a click goes");
            await Wait(0.8); ((ChallengeSelect)Scene).Call("OnBack"); await Until(() => Scene is DuelModes); await Wait(0.8);
            Check(Scene is DuelModes && At() == 7 && Shown() == "map" && !Blending(), "back on the row you came from, its painting there at once");
        }

        await Go("res://ui/DuelModes.tscn");   // the save is loaded
        string tail = (ph ? "_phone" : "") + (Lang.Code == "en" ? "" : "_" + Lang.Code);
        Session.Profile.Gauntlet = null; Session.Tour = null; Session.Puzzle = null; Session.Profile.Solved.Clear(); Session.Profile.LastChallenge = "";
        if (!Session.Decks.Any(d => DeckRules.IsLegal(d, Session.Profile))) Session.Decks.Add(DeckRules.GrantStarter(Session.Profile, 0));
        await Go("res://ui/DuelModes.tscn"); await Settled();
        var view = GetViewport().GetVisibleRect().Size;
        GD.Print($"screen {view}, {Lang.Code}");

        // the rows
        var rows = Rows(); float Crack(float y) => view.X * Mathf.Lerp(ph ? 0.6f : 0.672f, ph ? 0.55f : 0.609f, y / view.Y);
        Check(rows.Zip(names).All(x => HasText(x.First, x.Second)), "ten modes, in their order");
        Check(rows.All(r => r.GetGlobalRect() is var q && q.Position.X <= 0 && q.End.Y <= view.Y && Crack(q.GetCenter().Y) - q.End.X is > 0 and var gap && gap < view.X * 0.03f), "each row can be clicked from the screen's edge to the rift");
        Check(rows.Zip(rows.Skip(1)).All(x => Math.Abs(x.First.GetGlobalRect().End.Y - x.Second.GetGlobalRect().Position.Y) < 0.5f) && rows.All(r => r.Size.Y >= (ph ? 60 : 80)), $"no gap between rows, {rows[0].Size.Y:0} high");

        // every mode: words, painting, memory
        for (int i = 0; i < 10; i++)
        {
            ((MenuBase)Scene).SetFocus(i); await Settled();
            var band = (Control)Scene.FindChild("Band", true, false); var r = rows[i].GetGlobalRect();
            Check(Shown() == places[i] && Math.Abs(band.GetGlobalRect().GetCenter().Y - r.GetCenter().Y) < 1, $"{names[i]}: its place shows ({(Shown() == "" ? "plain" : Shown())}), the band is on it");
            var mem = InMemory();
            Check(places[i] == "" ? mem.Count == 0 : mem.Count > 0 && mem.All(f => f.StartsWith(files[i])) && mem.Count <= 4, $"{names[i]}: only its painting is in memory ({string.Join(" ", mem)})");
            var night = Scene.FindChild("Night", true, false).FindChildren("*", "Label", true, false).OfType<Label>().ToList();
            Check(night.Count(l => l.Text.Length > 0) == (i == 4 ? 5 : 4), $"{names[i]}: name, rule, reward, button ({night.Count})");
            Check(night.All(l => l.GetGlobalRect().Position.X > Crack(0) && l.GetGlobalRect().End.X <= view.X), $"{names[i]}: its words lie clear of the rift");
            Texts(names[i], 14); await Shot($"dm_{i}" + tail);
        }
        if (shots != null) foreach (var (from, to) in new[] { (0, 4), (4, 7), (3, 8) })
            { ((MenuBase)Scene).SetFocus(from); await Settled(); ((MenuBase)Scene).SetFocus(to); int n = 0; for (int k = 0; k < 900 && n < 12 && (Shown() != places[to] || Blending()); k++) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (Blending() && ++n % 4 == 1) await Shot($"dm_blend_{from}_{to}_{n:00}" + tail); } }
        if (Demo.Arg("part") == "blend") return;
        if (shots != null)   // the painting with the wash off, and the screen it leads to: one must lie on the other
            foreach (var (row, scene) in new[] { (0, "RivalSelect"), (2, "Gauntlet"), (3, "PackDraft"), (4, "LimitedHall"), (7, "ChallengeSelect"), (8, "Tournament") })
            {
                await Here(row);
                var line = ((float, float))typeof(DuelModes).GetMethod("LineOf", Inner)!.Invoke(Scene, new object[] { places[row] })!;
                typeof(DuelModes).GetMethod("Tilt", Inner)!.Invoke(Scene, new object[] { line.Item1, line.Item2 });
                foreach (var part in new[] { "Veil", "List", "Night" }) ((Control)Scene.FindChild(part, true, false)).Visible = false;
                await Wait(0.1); await Shot($"into_{row}a" + tail);
                if (row == 2) GauntletScreen.Start();
                await Go($"res://ui/{scene}.tscn"); await Wait(2); await Shot($"into_{row}b" + tail);
                Session.ClearMode(); Session.Profile.Gauntlet = null; Session.Tour = null;
            }
        if (Demo.Arg("part") == "look") return;   // the pictures only
        if (Demo.Arg("part") == "mouse") { await Mouse(); return; }
        var today = Modes.Today(DateTime.Today);
        ((MenuBase)Scene).SetFocus(4); await Wait(0.2);
        Check(Labels().Any(l => l.Text.Contains(Lang.Tr(today.Name))) && Says(Lang.Duel(today.Text)), $"LIMITED DUEL tells today's rule: {today.Name}");
        var ahead = typeof(ModeList).GetField("ahead", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        for (int k = 1; k < Modes.LimitedRules.Length; k++)
        {
            ahead.SetValue(null, k); ((MenuBase)Scene).SetFocus(3); ((MenuBase)Scene).SetFocus(4); await Wait(0.2);
            Texts($"LIMITED DUEL, {Modes.Today(DateTime.Today.AddDays(k)).Name}", 14);
        }
        ahead.SetValue(null, 0);
        ((MenuBase)Scene).SetFocus(8); await Wait(0.2);
        Check(Says("Champion: 1,500 DP + 5 cards") && Tournament.Ladder[0] is (1500, 4, _), "the Tournament's prize is what it pays: 4 cards and the finalist's ace");

        // a sweep over the rows reads nothing
        ((MenuBase)Scene).SetFocus(0); await Settled();
        for (int i = 1; i < 10; i++) { ((MenuBase)Scene).SetFocus(i); await Wait(0.02); if (Shown() != "wall" || Of<string>("coming") != "") Check(false, $"sweeping past {names[i]} already changes the painting"); }
        ((MenuBase)Scene).SetFocus(0); await Wait(0.4);
        Check(Shown() == "wall" && !Blending(), "a sweep over the rows leaves the painting alone");
        // the change itself: the old painting stays until the next lies under it, then fades; never a moment without one
        foreach (var (from, to) in new[] { (0, 1), (1, 3), (3, 7), (7, 2), (2, 8), (8, 4), (4, 0) })
        {
            ((MenuBase)Scene).SetFocus(from); await Settled(); ((MenuBase)Scene).SetFocus(to); bool bare = false, both = false; float last = 1; bool down = true; int seenFrames = 0;
            for (int k = 0; k < 600 && !(Shown() == places[to] && !Blending()); k++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var stage = (Control)typeof(RiftMenu).GetField("stage", Inner)!.GetValue(Scene)!; bare |= stage.GetChildCount() == 0;
                if (Of<Control?>("old") is { } o) { both = true; seenFrames++; bare |= o.GetChildCount() == 0 || o.GetIndex() < stage.GetIndex(); down &= o.SelfModulate.A <= last + 0.001f; last = o.SelfModulate.A; }
            }
            Check(!bare && both && down && last < 0.3f, $"{names[from]} to {names[to]}: one painting fades into the next, no blank between ({seenFrames} frames)");
        }
        // picks changed at every moment of the change
        var rng = new Random(4);
        for (int k = 0; k < 40; k++) { ((MenuBase)Scene).SetFocus(rng.Next(10)); await Wait(rng.NextDouble() * 0.35); }
        ((MenuBase)Scene).SetFocus(3); await Settled();
        Check(Shown() == "observatory" && !Blending() && InMemory() is { Count: 2 } m2 && m2.All(f => f.StartsWith("observatory/")), $"40 quick picks later the right painting, alone ({string.Join(" ", InMemory())})");

        await Mouse();

        // where each leads, by the button and by a click before the painting is there
        (int Row, Func<bool> Ok)[] ways = { (0, () => Scene is RivalSelect && Session.Mode == GameMode.Regular), (1, () => Scene is RivalDecks), (2, () => Scene is GauntletScreen && Session.Run is { Index: 0 }), (3, () => Scene is PackDraft),
            (4, () => Scene is LimitedHall && Session.Rule != null), (5, () => Scene is RivalSelect && Session.Mode == GameMode.Legend), (6, () => Scene is RivalSelect && Session.Mode == GameMode.Chaos), (7, () => Scene is ChallengeSelect), (8, () => Scene is TournamentScreen), (9, () => Scene is LanModes) };
        foreach (var (row, ok) in ways)
        {
            await Here(row); await Tap("PLAY"); await Until(ok, 20); Check(ok(), $"{names[row]}: PLAY goes there"); await Wait(0.4);
            await Go("res://ui/DuelModes.tscn"); ((MenuBase)Scene).SetFocus((row + 3) % 10); await Wait(0.05); ((MenuBase)Scene).Choose(row); await Until(ok, 20); Check(ok(), $"{names[row]}: chosen at once, it goes there too"); await Wait(0.4);
        }
        // a run left behind
        Session.ClearMode(); Session.Profile.Gauntlet = null;
        await Here(2); await Tap("PLAY"); await Until(() => Scene is GauntletScreen); Session.Run!.Record(true, 4100);
        await Here(2);
        Check(Find("CONTINUE") != null && Find("PLAY") == null && Labels().Any(l => l.Text.Contains("4,100")), "a saved Gauntlet: its floor, your LP, CONTINUE"); Texts("saved run", 15); await Shot("dm_saved" + tail);
        await Tap("CONTINUE"); await Until(() => Scene is GauntletScreen); Check(Session.Run is { Index: 1, Lp: 4100 }, "CONTINUE carries it on");
        Session.Profile.Gauntlet = null; Session.Tour = null;
        // nothing stays
        await Here(0); await Go("res://ui/MainMenu.tscn"); await Wait(0.5);
        Check(InMemory().Count == 0, $"nothing painted stays behind ({string.Join(" ", InMemory())})");
        await Here(7); ((MenuBase)Scene).SetFocus(8); await Wait(0.24); await Go("res://ui/MainMenu.tscn"); await Wait(0.5);
        Check(InMemory().Count == 0, $"nor when you leave while one is being read ({string.Join(" ", InMemory())})");
    }
}
