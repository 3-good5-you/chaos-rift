using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--regular [--part=pick|setup|results] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless): the poster wall with every rival
/// at home, RANDOM, the setup and the results of every kind of duel, through the real classes: who and what is shown, that
/// every text fits, that every rival reaches their ledge, where the buttons lead, and that no painting stays in memory.
public partial class UiSmoke
{
    async Task RegularRun()
    {
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = ph ? new Vector2I(wide ? 1152 : 1600, 720) : new Vector2I(1920, wide ? 1200 : 1080); }
        Godot.Engine.TimeScale = 4;   // nothing here depends on real time
        await Go("res://ui/DuelModes.tscn");   // the save is loaded
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        var P = Session.Profile; string tail = ph ? "_phone" : "";
        for (int i = Session.Decks.Count; i < 12; i++) { var (dm, dx) = CardDb.Shared.Deck(DeckRules.Starters[i % DeckRules.Starters.Length].Key); Session.Decks.Add(new Deck($"Blue-Eyes Deck {i + 1}", dm, dx)); }
        async Task Until(Func<bool> ok) { for (int i = 0; i < 80 && !ok(); i++) await Wait(0.25); }
        var places = Session.Roster.Select(r => RiftMenu.PlaceOf(r.File)).Append("wall").Distinct().ToList();
        List<string> Held() => places.SelectMany(p => new[] { p + "_day", p + "_night" }).Where(f => ResourceLoader.HasCached($"res://assets/regular/{f}.jpg")).ToList();
        float Rim(TextureRect t) => t.Material is ShaderMaterial m && m.GetShaderParameter("rim").VariantType == Variant.Type.Float ? m.GetShaderParameter("rim").AsSingle() : 0;
        TextureRect? Man() => Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().LastOrDefault(t => t.IsVisibleInTree() && !t.IsQueuedForDeletion() && Rim(t) > 0);
        string part = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part="))?[7..] ?? "";
        void Mode(GameMode m) { Session.Mode = m; Session.Tour = null; Session.Run = null; Session.Puzzle = null; Session.ModeDeck = null; Session.ModePick = null; Session.Draft = null; Session.RandomOn = false; Session.RollPicks(); }
        if (part is "" or "pick") await PickPart();
        if (part is "" or "setup") await SetupPart();
        if (part is "" or "results") await ResultsPart();

        async Task PickPart()
        {
        Check(places.Count == 13 && Session.Roster.All(r => RiftMenu.PlaceOf(r.File) is var p && ResourceLoader.Exists($"res://assets/regular/{p}_day.jpg") && ResourceLoader.Exists($"res://assets/regular/rail_{p}.webp")), $"every rival has a painted place ({places.Count - 1} places)");
        Mode(GameMode.Regular); Session.Selected = 0;
        await Go("res://ui/RivalSelect.tscn"); await Wait(2);
        var show = typeof(RivalSelect).GetMethod("Show", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var view = GetViewport().GetVisibleRect().Size; float ledge = view.Y * (ph ? 0.583f : 0.69f);
        for (int i = 0; i < Session.Roster.Length; i++)
        {
            var r = Session.Roster[i];
            P.Of(r.File).Streak = i % 3 == 0 ? 0 : 12; P.Of(r.File).LastWon = i % 2 == 0;
            show.Invoke(Scene, new object[] { i }); await Wait(1.6);
            await Until(() => Held().Count == 2);   // a busy PC: the old place still fading
            Texts("pick, " + r.Name, 20);
            var man = Man()?.GetGlobalRect() ?? default;
            Check(man.End.Y >= ledge + 8 && man.Position.Y >= view.Y * 0.1f && man.Position.X >= view.X * 0.5f && man.End.X <= view.X * 1.04f && man.Size.X > view.X * 0.1f, $"{r.Name} stands behind the ledge, on the dark side ({man}, ledge {ledge:0})");
            Check(Held().SequenceEqual(new[] { "wall_day", RiftMenu.PlaceOf(r.File) + "_night" }.OrderBy(f => places.IndexOf(f[..f.LastIndexOf('_')]))), $"{r.Name}: at home, only the wall and that place are held ({string.Join(" ", Held())})");
            await Shot("rp_" + r.File + tail);
        }
        // quickly from one to the next: the last one's place wins
        foreach (int i in new[] { 0, 1, 5, 10, 11, 9, 2 }) { show.Invoke(Scene, new object[] { i }); await Wait(0.05); }
        await Wait(3);
        Check(Held().Contains(RiftMenu.PlaceOf(Session.Roster[2].File) + "_night") && Held().Count == 2, $"picking fast ends in the last one's place ({string.Join(" ", Held())})");
        // RANDOM
        show.Invoke(Scene, new object[] { -1 }); await Wait(1.6);
        Texts("pick, RANDOM", 20); await Shot("rp_random" + tail);
        Check(Says("Any rival, picked when you press NEXT.") && Held().Contains("wall_night") && Man() == null, "RANDOM: the wall by night, no rival told");
        await Tap("NEXT"); await Wait(1.5); await Shot("rp_rolling" + tail); await Until(() => Scene is DuelSetup); await Wait(2);
        Check(Scene is DuelSetup && Session.RandomOn && Labels().Any(l => l.Text == Session.Rival.Name.ToUpperInvariant()), "RANDOM rolls, lands and goes to the setup");
        Mode(GameMode.Regular); Session.Selected = 0;
        // first tap picks, the second opens
        await Go("res://ui/RivalSelect.tscn"); await Wait(1.5);
        string who = Session.Roster[1].Name.ToUpperInvariant();
        await Tap(who); await Wait(1); Check(Scene is RivalSelect && Session.Selected == 1, "a tap on a poster only picks");
        await Tap(who); await Until(() => Scene is DuelSetup); Check(Scene is DuelSetup && Session.Selected == 1, "a tap on the picked poster opens the setup");
        foreach (var m in new[] { GameMode.Legend, GameMode.Chaos, GameMode.Limited })
        {
            Mode(m); if (m == GameMode.Limited) Session.Rule = Modes.Today(DateTime.Today);
            await Go("res://ui/RivalSelect.tscn"); await Wait(2);
            Texts($"pick, {m}", 15); await Shot($"rp_{m}" + tail);
            Check(Labels().Any(l => l.Text == Modes.Of(m).Line) && (m != GameMode.Legend || !Says("NEXT LEVEL")), $"{m}: its rule is told");
        }
        }

        async Task SetupPart()
        {
        foreach (var place in places.Where(p => p != "wall"))
        {
            Mode(GameMode.Regular); Session.Selected = Array.FindIndex(Session.Roster, r => RiftMenu.PlaceOf(r.File) == place); Session.Match = place == "coast";
            await Go("res://ui/DuelSetup.tscn"); await Wait(2);
            Texts("setup, " + place, 8); await Shot("rs_" + place + tail);
            Check(Held().Count == 2 && Held().All(f => f.StartsWith(place + "_")) && Man() != null && Says("DUEL TYPE"), $"setup, {place}: day and night of the same place ({string.Join(" ", Held())})");
        }
        foreach (var m in new[] { GameMode.Legend, GameMode.Chaos }) { Mode(m); await Go("res://ui/DuelSetup.tscn"); await Wait(2); Texts($"setup, {m}", 6); await Shot($"rs_{m}" + tail); Check(Find("SINGLE DUEL") == null && Says(Modes.Of(m).Name), $"setup, {m}: its name, no duel type to choose"); }
        Mode(GameMode.Regular); await Go("res://ui/DuelSetup.tscn"); await Wait(1.5);
        async Task On(string word) { var c = Labels().First(l => l.Text == word).GetGlobalRect().GetCenter(); Click(Clickables().Last(k => k.GetGlobalRect().HasPoint(c))); await Wait(0.5); }   // the phone's switch has its words beside what is tapped
        await On("MATCH"); Check(Session.Match, "MATCH chooses a match"); await On("SINGLE DUEL"); Check(!Session.Match, "SINGLE DUEL chooses one duel");
        await Tap("START DUEL"); await Until(() => Scene is DuelField); await Wait(8);
        Check(Scene is DuelField && Held().Count == 0 && !ResourceLoader.HasCached("res://assets/regular/posters.webp"), $"START DUEL opens the duel, nothing painted stays for it ({string.Join(" ", Held())})");
        }

        async Task ResultsPart()
        {
        int at = 0;
        foreach (var (what, win, match, m) in new[] { ("won", 0, false, GameMode.Regular), ("lost", 1, false, GameMode.Regular), ("draw", -1, false, GameMode.Regular), ("match on", 0, true, GameMode.Regular), ("match won", 0, true, GameMode.Regular),
            ("match lost", 1, true, GameMode.Regular), ("legend won", 0, false, GameMode.Legend), ("legend lost", 1, false, GameMode.Legend), ("kaiba won", 0, false, GameMode.Regular), ("sartorius lost", 1, false, GameMode.Regular), ("expert match won", 0, true, GameMode.Regular), ("chaos won", 0, false, GameMode.Chaos) })
        {
            Mode(m);
            string file = what.StartsWith("kaiba") ? "kaiba" : what.StartsWith("sartorius") ? "sartorius" : places[at++ % 12] is var pl ? Session.Roster.First(r => RiftMenu.PlaceOf(r.File) == pl && (m != GameMode.Legend || Modes.HasLegend(r.File))).File : "";
            Session.Selected = Array.FindIndex(Session.Roster, r => r.File == file);
            Session.Match = match; Session.MatchWins = what.Contains("match won") ? 1 : 0; Session.MatchLosses = what == "match lost" ? 1 : 0;
            if (what.StartsWith("expert")) Session.Picks[Session.Selected] = Session.Picks[Session.Selected] with { Level = 7 };
            int cards = P.Owned.Values.Sum(), pays = m == GameMode.Legend ? (win == 0 ? Modes.LegendPrize.Item2 : 0) : win != 0 || what == "match on" ? 0 : Rewards.For(Session.Pick.Level, match).Count;
            Session.FinishDuel(win, "test"); Session.LastReplay = new Replay();
            await Go("res://ui/Results.tscn");
            int got = P.Owned.Values.Sum() - cards;
            Check(got == pays, $"results, {what}: {got} of {pays} cards paid");
            await Wait(9);
            Texts("results, " + what, 4); await Shot("rr_" + what.Replace(' ', '_') + tail);
            Check(Held().Count == 2 && Held().All(f => f.StartsWith(RiftMenu.PlaceOf(file) + "_")) && Man() != null, $"results, {what}: in {file}'s place");
            var view = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
            var shown = Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Where(t => t.IsVisibleInTree() && Math.Abs(t.Size.X / t.Size.Y - 0.686f) < 0.02f && t.Size.Y > 90).Select(t => t.GetGlobalRect()).ToList();
            int backs = what == "match on" ? Rewards.For(Session.Pick.Level, true).Count : pays;
            Check(shown.Count == backs && shown.All(r => view.Encloses(r)) && !shown.Any(a => shown.Any(b => a != b && a.Grow(-3).Intersects(b.Grow(-3)))), $"results, {what}: {shown.Count} of {backs} cards on the screen, none on another");
            if (shown.Count > 0) Check(shown.Min(r => r.Size.Y) >= (ph ? wide ? 110 : 150 : 200), $"results, {what}: the cards are {shown.Min(r => r.Size.Y):0} high");
            string on = what == "match on" ? "NEXT DUEL" : m == GameMode.Regular ? "CONTINUE" : "MODES";
            Check(Find(on) != null && (what == "match on" || Find("MAIN MENU") != null), $"results, {what}: {on}");
        }
        await Tap("MODES"); await Until(() => Scene is DuelModes); Check(Scene is DuelModes, "MODES goes to the modes");
        // a won Pack Duel: choose, keep, dealt here
        Mode(GameMode.Pack); var (pm, px) = CardDb.Shared.Deck(DeckRules.Starters[1].Key); Session.ModeDeck = new Deck("Pack Deck", pm, px); Session.Selected = 4; Session.Match = false;
        Session.FinishDuel(0, "test"); Session.LastReplay = null;
        await Go("res://ui/Results.tscn"); await Wait(5); Texts("results, pack", 5); await Shot("rr_pack" + tail);
        await Tap("CHOOSE YOUR PRIZE"); await Wait(1); await Shot("rr_pack_choose" + tail);
        Check(Says("CHOOSE YOUR PRIZE") && Lock("KEEP") != null, "the prize to choose from lies open");
        }
        await Go("res://ui/MainMenu.tscn"); await Wait(1);
        Check(Held().Count == 0, $"every painting is let go ({string.Join(" ", Held())})");
        Mode(GameMode.Regular); Session.LastReplay = null;
    }
}
