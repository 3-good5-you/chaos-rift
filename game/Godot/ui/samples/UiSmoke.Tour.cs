using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--tournament [--phone] [--lang=es] [--wide]` (works with --headless): the desert bracket and the stadium results in every
/// state, driven through the real classes: what they say, what they pay, where the buttons lead, that every text fits and
/// none lies on another, and that no painting stays in memory. `--wide` = 16:9 instead of 16:10 / a tablet's shape on a phone.
public partial class UiSmoke
{
    async Task TourRun()
    {
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = ph ? new Vector2I(wide ? 1152 : 1600, 720) : new Vector2I(1920, wide ? 1080 : 1200); }
        var shape = GetViewport().GetVisibleRect().Size;
        Godot.Engine.TimeScale = 4;   // nothing here depends on real time
        await Go("res://ui/DuelModes.tscn");   // the save is loaded
        GD.Print($"screen {shape}, {Lang.Code}");
        string was = Settings.PlayerName;
        Settings.PlayerName = "Wolfgang Maximilian"[..Math.Min(19, Settings.NameMax)];
        // decks to choose from, more than a page of them
        for (int i = Session.Decks.Count; i < 12; i++) { var (dm, dx) = CardDb.Shared.Deck(DeckRules.Starters[i % DeckRules.Starters.Length].Key); Session.Decks.Add(new Deck($"Blue-Eyes Deck {i + 1}", dm, dx)); }
        if (Demo.Arg("part") != "look") await TourResume(ph ? "_phone" : "");
        if (Demo.Arg("part") == "resume") { Settings.PlayerName = was; return; }
        string[] names = { "viper", "paradox", "keith", "sartorius", "crowler", "pegasus", "bastion" };
        var P = Session.Profile;
        async Task Until(Func<bool> ok) { for (int i = 0; i < 60 && !ok(); i++) await Wait(0.25); }

        // a tournament as far as `wins` of your rounds, then lost if `lose`; the others' matches are written in, not played
        Tournament At(int wins, bool lose = false)
        {
            var t = new Tournament(new Rng(7), names);
            void Others() { if (t.Round < 3) for (int m = 0; m < t.Winners[t.Round].Length; m++) { var (a, b) = t.Pair(t.Round, m); if (a != Tournament.You && b != Tournament.You) t.Winners[t.Round][m] ??= m % 2 == 0 ? a : b; } }
            for (int i = 0; i < wins; i++) { Others(); t.Record(true); }
            if (lose) { for (int r = t.Round; r < 3; r++) { } Others(); t.Record(false); } else Others();
            return t;
        }


        // ---- the bracket
        foreach (var (what, t) in new[] { ("new", At(0)), ("semifinal", At(1)), ("final", At(2)), ("champion", At(3)), ("out first", At(0, true)), ("out in the final", At(2, true)) })
        {
            Session.Tour = t;
            await Go("res://ui/Tournament.tscn"); await Wait(what == "champion" ? 1.5 : 0.2);
            Texts("bracket, " + what);
            Check(Find("DUEL") != null == (t.Foe != null) && Find("NEW TOURNAMENT") != null == (t.Foe == null), $"bracket, {what}: the right button");
            if (what == "champion") Check(Says("YOU ARE THE"), "the champion is told so");
            if (what.StartsWith("out")) Check(Says("KNOCKED OUT") && t.Champion != Tournament.You, "knocked out is told so");
            await Shot("t_" + what.Replace(' ', '_') + (ph ? "_phone" : ""));
        }
        P.Tour = null;   // the brackets above were put there by hand; Results ends one
        await Tap("NEW TOURNAMENT"); await Until(() => Session.Tour?.Round == 0 && Session.Tour.Foe != null); await Wait(1.2);
        Check(Scene is TournamentScreen && Session.Tour is { Round: 0, YouOut: false }, "NEW TOURNAMENT starts one");
        await Tap("DUEL"); await Until(() => Scene is DuelSetup);
        Check(Scene is DuelSetup, "DUEL goes to the duel setup");
        await Wait(0.8);
        Check(Session.Playing != null && !Labels().Any(l => l.Text.StartsWith("No deck is legal")), "a deck is ready");
        Texts("duel setup"); await Shot("t_setup" + (ph ? "_phone" : ""));
        Check(ResourceLoader.HasCached("res://assets/tournament/stadium.jpg") && Find("START DUEL") != null, "duel setup stands in the stadium");
        Check(!Says("DUEL TYPE"), "a round has no duel type to choose");
        Check(!ResourceLoader.HasCached("res://assets/tournament/desert.jpg"), "the bracket's painting is let go");
        await Tap("START DUEL"); await Until(() => Scene is DuelField); await Wait(8);
        Check(Scene is DuelField && Session.Match && !ResourceLoader.HasCached("res://assets/tournament/stadium.jpg"), $"START DUEL opens the match, nothing painted stays for it ({Scene?.GetType().Name}, match {Session.Match}, stadium {ResourceLoader.HasCached("res://assets/tournament/stadium.jpg")})");
        Session.Tour = null; Session.Match = false; Session.Mode = GameMode.Regular; Session.Selected = 0;
        await Go("res://ui/DuelSetup.tscn");
        Check(Says("DUEL TYPE") && !ResourceLoader.HasCached("res://assets/tournament/stadium.jpg"), "an ordinary duel keeps its own setup");

        // ---- the results, through the real bookkeeping: a best of three won or lost, then Results pays
        foreach (var (what, wins, won) in new[] { ("quarterfinal won", 0, true), ("semifinal won", 1, true), ("out first", 0, false), ("out in the semifinal", 1, false), ("runner-up", 2, false), ("champion", 2, true) })
        {
            var t = Session.Tour = At(wins);
            Session.Puzzle = null; Session.Match = true; (Session.MatchWins, Session.MatchLosses) = (won ? 1 : 0, won ? 0 : 1);
            Session.Mode = GameMode.Regular;
            string foe = t.Foe!.Name;
            Session.FinishDuel(won ? 0 : 1, "test");
            Session.LastReplay = new Replay();
            int cards = P.Owned.Values.Sum(), dp = P.Dp;
            await Go("res://ui/Results.tscn");
            int place = t.Place ?? -1, pays = place < 0 ? 0 : Tournament.Ladder[place].Cards + (place == 0 ? 1 : 0);
            Check(P.Owned.Values.Sum() - cards == pays && P.Dp - dp == (place < 0 ? 0 : Tournament.Ladder[place].Dp), $"results, {what}: pays {pays} cards, {P.Dp - dp} DP");
            if (what == "champion")
            {
                await Wait(1.2);
                Texts("results, champion, first beat"); await Shot("r_champion_1" + (ph ? "_phone" : ""));
                await Wait(9);
                Check(Labels().Any(l => l.Text == Lang.F("+{0:N0} DP", 1500)), "the DP count up to 1,500");
            }
            else
            {
                await Wait(4);
                Check(Says(won ? "VICTORY" : "DEFEAT") && Labels().Any(l => l.Text.Contains(foe) || l.Text.Contains(Lang.Tr(foe))), $"results, {what}: who and what");
                if (won) Check(Says(wins == 0 ? "ON TO THE SEMIFINAL" : "ON TO THE FINAL") && t.Foe != null, $"results, {what}: what comes next");
            }
            Texts("results, " + what); await Shot("r_" + what.Replace(' ', '_') + (ph ? "_phone" : ""));
            var dot = Clickables().Where(c => c.Size.X == c.Size.Y && HasText(c, "SAVE REPLAY")).ToList();
            var bar = Find("BRACKET");
            Check(dot.Count == 1 && bar != null && Math.Abs(dot[0].GlobalPosition.Y - bar.GlobalPosition.Y) < 1, $"results, {what}: the replay button is level with the others");
            await Tap("BRACKET"); await Until(() => Scene is TournamentScreen); await Wait(2.6);
            Check(Scene is TournamentScreen, "BRACKET goes back to it");
            Check(!ResourceLoader.HasCached("res://assets/tournament/stadium.jpg"), "the stadium's painting is let go");
            Texts("bracket after " + what);
        }
        Session.Tour = null; Session.LastReplay = null; Session.Match = false; Settings.PlayerName = was;
    }

    /// Leaving a tournament and carrying on (3.0), through the save file on disk: closed at the bracket, in the middle of a duel, and
    /// between a match's last duel and its results. `--part=resume` = only this, `--part=look` = all but this.
    async Task TourResume(string tail)
    {
        int row = PoC.Engine.Modes.All.Length;   // TOURNAMENT comes right after the engine's modes
        async Task Pick() { Call("OnFocus", -1, row); await Wait(0.4); }
        async Task Enter(Func<bool> there) { Call("OnChoose", row); await Until(there); await Wait(1.5); }
        Duel? D() => Scene is DuelField ? (Duel?)Get(Scene, "D") : null;
        async Task Field(string what) { await Until(() => D() != null && D()!.P(0).Hand.Count >= 5, 200); await Wait(2); Check(D() != null && Cards(D()!.P(0).Deck.Concat(D()!.P(0).Hand).Select(c => c.Data.Idx)) == Cards(Session.MatchDeck!.Main), $"{what}: played with the match's deck"); }
        const string Lost = "The game was closed during your duel, so it counts as a loss.";
        bool Told(string what = Lost) => Labels().Any(l => l.Text == what || l.Text == Lang.Tr(what));
        string dash(int a, int b) => $"{a} \u2013 {b}";

        // ---- closed at the bracket
        Session.Profile.Tour = null; Session.Tour = null; var mine = Sample(); mine.Side.RemoveAt(8); Session.Decks.Add(mine); Session.Playing = mine;
        await Go("res://ui/DuelModes.tscn"); await Pick(); Check(Find("PLAY") != null && Find("CONTINUE") == null, "no tournament: PLAY");
        await Enter(() => Scene is TournamentScreen);
        var seats = Session.Tour!.Seats; Check(Disk().Profile.Tour?.Seats.SequenceEqual(seats) == true, "a new tournament is in the file at once");
        await Relaunch(); await Pick();
        string foe = Session.Profile.Tour!.Foe!.Name;
        Check(Find("CONTINUE") != null && Labels().Any(l => l.Text.Contains(foe)), "TOURNAMENT says CONTINUE and who is next"); Texts("menu, a tournament to continue"); await Shot("t_menu" + tail);
        await Enter(() => Scene is TournamentScreen); Check(Session.Tour!.Seats.SequenceEqual(seats) && Find("DUEL") != null, "the same bracket, no match begun: DUEL");
        await Tap("DUEL"); await Until(() => Scene is DuelSetup); Check(Scene is DuelSetup, "its duel setup");

        // ---- another mode in between doesn't end it
        await Go("res://ui/DuelModes.tscn"); Call("OnChoose", 0); await Until(() => Scene is not DuelModes); await Wait(1); Check(Session.Tour == null, "another mode is no tournament duel");
        await Go("res://ui/DuelModes.tscn"); await Enter(() => Scene is TournamentScreen); Check(Session.Tour?.Seats.SequenceEqual(seats) == true, "after another mode: still the same tournament");

        // what START DUEL sets, without rock-paper-scissors
        async Task Begin() { Session.Match = true; Session.MatchWins = Session.MatchLosses = 0; Session.MatchDeck = Session.Playing!.Copy(); Session.RivalDeck = null; Session.RivalSeen = new(); Session.RpsCall = false; await Go("res://ui/field/DuelField.tscn"); await Field("duel 1"); }

        // ---- closed in the middle of duel 1: lost
        Session.Playing = mine = Session.Decks.Last(d => d.Side.Count > 0); string whole = Whole(mine);
        await Begin(); Check(Disk().Profile.Tour is { Open: true, Now: { Wins: 0, Losses: 0 } }, "a duel under way is in the file");
        await Relaunch(); await Enter(() => Scene is TournamentScreen);
        Check(Told() && Disk().Profile.Tour is { Open: false, Now: { Wins: 0, Losses: 1 } }, "closed in the middle of duel 1: told, and lost"); await Shot("t_notice" + tail); await Tap("OK"); await Wait(0.3);
        Check(Labels().Any(l => l.Text.Contains(dash(0, 1))) && Find("CONTINUE") != null && Find("DUEL") == null, "the bracket: 0 - 1 and CONTINUE"); Texts("bracket, in the middle of a match"); await Shot("t_match" + tail);
        await Relaunch(); await Pick(); Check(Labels().Any(l => l.Text.Contains(dash(0, 1))), "the menu tells the match's score"); Texts("menu, in the middle of a match"); await Shot("t_menu_match" + tail);
        await Enter(() => Scene is TournamentScreen); Check(!Told() && Disk().Profile.Tour?.Now is { Losses: 1 }, "lost once, not again");
        await Tap("CONTINUE"); await Until(() => Scene is SideDeck); await Wait(1); Check(Scene is SideDeck && Says(Lang.F("START DUEL {0}", 2)) && Session.YouFirst, "SIDE DECK before duel 2, you begin");
        int inn = SideNow().Side[0], outt = SideNow().Main[10]; await Tap(Copy(inn, true)); await Tap(Copy(outt, false)); await Wait(0.6);
        await Press(At(Lang.F("START DUEL {0}", 2))); await Until(() => Scene is DuelField, 100); await Field("duel 2");

        // ---- duel 2 won, closed before duel 3: between duels, so nothing is lost and all is kept
        Session.MatchResult(0); Session.RivalSides(D()!); string swapped = Whole(Session.MatchDeck!), theirs = Whole(Session.RivalDeck!); int seen = Session.RivalSeen.Duels;
        await Relaunch(); await Enter(() => Scene is TournamentScreen); Check(!Told() && Labels().Any(l => l.Text.Contains(dash(1, 1))) && Disk().Profile.Tour?.Now is { Wins: 1, Losses: 1 }, "closed between duels: 1 - 1 stands, nothing lost");
        await Tap("CONTINUE"); await Until(() => Scene is SideDeck); await Wait(1);
        Check(Scene is SideDeck && Says(Lang.F("START DUEL {0}", 3)) && Whole(SideNow()) == swapped && swapped != whole, "SIDE DECK before duel 3, the swaps kept");
        Check(Whole(Session.RivalDeck!) == theirs && Session.RivalSeen.Duels == seen && seen == 1 && !Session.YouFirst, "the rival's deck, what they saw, and they begin (you won duel 2)");
        await Press(At(Lang.F("START DUEL {0}", 3))); await Until(() => Scene is DuelField, 100); await Field("duel 3");

        // ---- closed in the middle of duel 3: the match is lost with it; its prize is paid, once
        await Relaunch(); int dp = Session.Profile.Dp, cards = Session.Profile.Owned.Values.Sum();
        await Enter(() => Scene is Results); await Wait(3); (int Dp, int Cards) pays = (0, 0);   // the first round, left: nothing
        Check(Told(Session.GaveUpFirst), "told why it is lost and pays nothing"); await Shot("t_notice_lost" + tail); await Tap("OK"); await Wait(0.3);
        Check(Scene is Results && Says("DEFEAT") && Session.Profile.Dp - dp == pays.Dp && Session.Profile.Owned.Values.Sum() - cards == pays.Cards, "straight to the results: DEFEAT, no prize"); Texts("results after a relaunch"); await Shot("t_results" + tail);
        Check(Disk().Profile.Tour is { Round: 0, Now: null } again && again.Seats.SequenceEqual(seats), "the same line-up waits in the file");
        await Tap("BRACKET"); await Until(() => Scene is TournamentScreen); await Wait(1); Check(Says("KNOCKED OUT") && Session.Profile.Dp - dp == pays.Dp, "the bracket: knocked out, not paid twice");
        await Relaunch(); await Pick(); Check(Find("CONTINUE") != null, "after it: the same tournament again");

        // ---- given up, then closed while the end is shown: one loss, not two
        await Enter(() => Scene is TournamentScreen); await Begin(); Call("Surrender"); Check(Disk().Profile.Tour is { Open: false, Now: { Wins: 0, Losses: 1 } }, "a surrender is in the file at once");
        await Relaunch(); await Enter(() => Scene is TournamentScreen); Check(!Told() && Session.Tour?.Now is { Losses: 1 }, "closed after a surrender: one loss, nothing more");
        Session.Profile.Tour = null; Session.Tour = null; Session.Save(); await Go("res://ui/DuelModes.tscn");

        // ---- a won match, closed before its results: on to the semifinal
        await Enter(() => Scene is TournamentScreen); Session.Match = true; (Session.MatchWins, Session.MatchLosses) = (1, 1); Session.MatchDeck = Session.Playing!.Copy(); Session.MatchResult(0);
        await Relaunch(); await Enter(() => Scene is Results); await Wait(3); Check(Says("VICTORY") && Says("ON TO THE SEMIFINAL"), "a won match: VICTORY, on to the semifinal");
        Check(Disk().Profile.Tour is { Round: 1, Now: null }, "the semifinal is in the file"); await Relaunch(); await Enter(() => Scene is TournamentScreen); Check(Session.Tour!.Round == 1 && Find("DUEL") != null, "and there after a relaunch");
        Session.Tour = null; Session.Profile.Tour = null; Session.Match = false; Session.MatchDeck = null;

        // ---- the Gauntlet: closed between floors is fine, in the middle of a duel ends the run
        row = Array.FindIndex(PoC.Engine.Modes.All, m => m.Mode == GameMode.Gauntlet);
        var run = Session.Profile.Gauntlet = Gauntlet.Climb(Tournament.Roster, new Rng(7)); for (int i = 0; i < 3; i++) run.Record(true, 7000); Session.Save();
        await Relaunch(); await Enter(() => Scene is GauntletScreen); Check(!Told() && Session.Run is { Index: 3, Lp: 7000 }, "Gauntlet: closed between floors, the run goes on");
        Session.Match = false; Session.MatchDeck = null; Session.RivalDeck = null; Session.RpsCall = false; await Go("res://ui/field/DuelField.tscn"); await Until(() => D() != null && D()!.P(0).Hand.Count >= 5, 200); await Wait(2); Check(Disk().Profile.Gauntlet is { Open: true, Index: 3 }, "floor 4: under way in the file");
        await Relaunch(); dp = Session.Profile.Dp; await Enter(() => Scene is Results); await Wait(3);
        Check(Scene is Results && Session.Profile.Dp - dp == Gauntlet.Floors[2].Dp && Disk().Profile.Gauntlet == null, "Gauntlet: closed in the middle of a duel = lost, the run ends and pays the three floors");
        Check(Told(), "Gauntlet: told why"); await Shot("g_notice_lost" + tail); await Tap("OK");
        // a won floor, then closed
        run = Session.Profile.Gauntlet = Gauntlet.Climb(Tournament.Roster, new Rng(7)); Session.Run = run; Session.Mode = GameMode.Gauntlet; Session.DuelBegins(); Session.GauntletResult(true, 5000); Session.RunRecorded = false;
        Check(Disk().Profile.Gauntlet is { Open: false, Index: 1, Lp: 5000 }, "a finished duel isn't under way any more");
        Session.Profile.Gauntlet = null; Session.Run = null; Session.Save();
    }

    static SaveData.State Disk() => SaveData.Read(ProjectSettings.GlobalizePath("user://save_test.json"), out _)!;
    /// As if the game was closed and started again: everything from the file, nothing left in memory.
    async Task Relaunch()
    {
        var s = Disk();
        Session.MatchWins = Session.MatchLosses = 0; Session.Match = false; Session.RivalDeck = null; Session.RivalSeen = new(); Session.LastDuel = null; Session.LastReplay = null; Session.YouFirst = false; Session.RpsCall = false; Session.RandomOn = false;
        Session.Use(s); Check(Session.Tour == null && Session.MatchDeck == null && Session.Draft == null, "nothing is left in memory");
        await Go("res://ui/DuelModes.tscn"); await Wait(0.5);
    }

    /// `--rerolls [--part=pack|quit|rps|random]`: leaving, giving up or closing the game never deals a better hand of packs, rivals or medals (user 2026-12-27).
    async Task RerollRun()
    {
        Shape(); Godot.Engine.TimeScale = 4; string part = Demo.Arg("part"), tail = TouchInput.Phone ? "_phone" : "";
        await Go("res://ui/DuelModes.tscn"); var P = () => Session.Profile;
        P().Draft = null; P().Rolled = null; P().Tour = null; P().Gauntlet = null; Session.Tour = null; Session.Playing = Session.Decks.FirstOrDefault() ?? Sample(); if (!Session.Decks.Contains(Session.Playing)) Session.Decks.Add(Session.Playing); Session.Save();
        int Row(string name) => name == "TOURNAMENT" ? PoC.Engine.Modes.All.Length : Array.FindIndex(PoC.Engine.Modes.All, m => m.Name == name);
        async Task Enter(string mode, Func<bool> there) { if (Scene is not DuelModes) { await Go("res://ui/DuelModes.tscn"); await Wait(0.4); } Call("OnChoose", Row(mode)); await Until(there); await Wait(1.5); }
        bool Told(string what) => Labels().Any(l => l.Text == what || l.Text == Lang.Tr(what));
        Duel? D() => Scene is DuelField ? (Duel?)Get(Scene, "D") : null;
        async Task Playing() { await Until(() => D() != null && D()!.P(0).Hand.Count >= 5, 200); await Wait(2); }
        static string Deal(Draft d) => string.Join("|", d.Packs.SelectMany(p => p).Select(k => string.Join(",", k.Select(s => s.Card)))) + "/" + string.Join(",", d.Kits.SelectMany(k => k)) + "/" + Cards(d.Kept[0].Select(s => s.Card)) + "/" + Cards(d.Kept[1].Select(s => s.Card)) + "/" + string.Join(",", d.Kit) + "/" + d.Round;

        if (part is "" or "pack")
        {
            await Enter("PACK DUEL", () => Scene is PackDraft); string dealt = Deal(Session.Draft!); Check(Deal(Disk().Profile.Draft!) == dealt, "the packs are in the file as the first one opens");
            Call("OnBack"); await Until(() => Scene is DuelModes); await Wait(0.8); Call("OnFocus", -1, Row("PACK DUEL")); await Wait(0.4); Check(Session.Draft == null && Find("CONTINUE") != null, "back: PACK DUEL says CONTINUE"); Texts("menu, a draft to continue"); await Shot("rr_menu" + tail);
            await Enter("PACK DUEL", () => Scene is PackDraft); Check(Deal(Session.Draft!) == dealt, "back and in again: the same packs");
            for (int r = 0; r < 2; r++) { await Until(() => Opening == null, 16); await Wait(0.3); Click(Lock("AUTO")!); await Wait(0.3); Click(Lock("LOCK IN")!); await Wait(0.3); }
            dealt = Deal(Session.Draft!); await Relaunch(); await Enter("PACK DUEL", () => Scene is PackDraft); Check(Session.Draft!.Round == 2 && Deal(Session.Draft) == dealt, "closed in round 3: the same packs and picks");
            while (!Session.Draft!.Done) { await Until(() => Opening == null, 16); await Wait(0.5); Click(Lock("AUTO")!); await Wait(0.3); Click(Lock("LOCK IN")!); await Wait(0.5); }
            dealt = Deal(Session.Draft); await Relaunch(); await Enter("PACK DUEL", () => Scene is PackDraft); Check(Deal(Session.Draft!) == dealt && Find("ONE DUEL") != null, "closed on the last page: the same finished deck");
            Call("Play", false); await Until(() => Scene is DuelField); await Wait(1); Session.RpsCall = false; await Go("res://ui/field/DuelField.tscn"); await Playing();
            await Relaunch(); await Enter("PACK DUEL", () => Scene is PackDraft); Check(Deal(Session.Draft!) == dealt, "closed in the middle of the duel: the same deck");
            Call("Play", false); await Until(() => Scene is DuelField); await Wait(1); Session.RpsCall = false; await Go("res://ui/field/DuelField.tscn"); await Playing(); Call("Surrender"); await Until(() => Scene is Results, 200); await Wait(1);
            await Enter("PACK DUEL", () => Scene is PackDraft); Check(Deal(Session.Draft!) == dealt, "given up: still the same deck");
            Session.Match = true; (Session.MatchWins, Session.MatchLosses) = (0, 0); Session.FinishDuel(1, "test"); Check(Disk().Profile.Draft != null, "a match isn't over after one duel"); Session.FinishDuel(1, "test"); Check(Disk().Profile.Draft == null, "played to its end: the draft is used up");
            Session.Match = false; await Enter("PACK DUEL", () => Scene is PackDraft); Check(Deal(Session.Draft!) != dealt && Session.Draft!.Round == 0, "then new packs");
        }
        if (part is "" or "quit")
        {
            async Task Lose() { Session.RpsCall = false; await Go("res://ui/field/DuelField.tscn"); await Playing(); Call("Surrender"); }
            void Round() { Session.Match = true; (Session.MatchWins, Session.MatchLosses) = (0, 1); Session.MatchDeck = Session.Playing!.Copy(); Session.RivalDeck = null; Session.RivalSeen = new(); }
            await Enter("TOURNAMENT", () => Scene is TournamentScreen); var seats = Session.Tour!.Seats; var gods = Session.Tour.Gods.ToList(); int dp = P().Dp, cards = P().Owned.Values.Sum();
            Round(); await Lose(); await Until(() => Scene is Results, 200); await Wait(3);
            Check(P().Dp == dp && P().Owned.Values.Sum() == cards && Told(Session.GaveUpFirst), "tournament given up in the first round: no prize, told so"); await Shot("rr_quit" + tail); await Tap("OK"); await Wait(0.3); Texts("results, given up", 3);
            await Tap("BRACKET"); await Until(() => Scene is TournamentScreen); await Wait(1); Check(Says("KNOCKED OUT"), "the bracket: knocked out"); Texts("bracket, given up");
            await Tap("NEW TOURNAMENT"); await Until(() => Session.Tour?.Foe != null); await Wait(1.5); Check(Session.Tour!.Seats.SequenceEqual(seats) && Session.Tour.Gods.SequenceEqual(gods) && Session.Tour.Round == 0, "NEW TOURNAMENT: the same line-up, God decks too");
            await Relaunch(); await Enter("TOURNAMENT", () => Scene is TournamentScreen); Check(Session.Tour!.Seats.SequenceEqual(seats), "after a restart too");
            Round(); Session.MatchResult(1); Session.FinishDuel(1, "test"); await Go("res://ui/Results.tscn"); await Wait(2);
            Check(P().Dp - dp == Tournament.Ladder[3].Dp && P().Tour == null && !Told(Session.GaveUpFirst), "really lost: the quarterfinal's prize as before, and a new line-up next");
            Session.Tour = new Tournament(new Rng(7)); Session.Tour.PlayOthers(); Session.Tour.Record(true); dp = P().Dp; Round(); Session.MatchResult(1, quit: true); Session.FinishDuel(1, "Surrender"); await Go("res://ui/Results.tscn"); await Wait(2);
            Check(P().Dp - dp == Tournament.Ladder[2].Dp && P().Tour == null, "given up in the semifinal: what you had earned");
            Session.Tour = null; Session.Match = false; Session.MatchDeck = null;
            await Enter("GAUNTLET", () => Scene is GauntletScreen); var order = Session.Run!.Order; await Lose(); await Until(() => Scene is Results, 200); await Wait(3); Check(Told(Session.GaveUpFirst), "Gauntlet given up on floor 1: told"); await Tap("OK"); await Wait(0.3);
            await Tap("NEW CLIMB"); await Until(() => Scene is GauntletScreen); await Wait(1); Check(Session.Run is { Index: 0, Lost: false } && Session.Run.Order.SequenceEqual(order), "NEW CLIMB: the same rivals");
            Session.GauntletResult(true, 6000); Session.RunRecorded = false; Session.GauntletResult(false, 0, quit: true); Session.RunRecorded = false; Check(Disk().Profile.Gauntlet == null, "given up on floor 2: the run is over, a new line-up next"); Session.Run = null;
        }
        if (part is "" or "rps")
        {
            var rig = (Queue<int>)typeof(DuelField).GetField("rigged", Inner | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            async Task Open(string mode, bool restart) { if (restart) await Relaunch(); await Enter(mode, () => Scene is GauntletScreen or TournamentScreen); Session.MatchWins = Session.MatchLosses = 0; Session.Match = mode == "TOURNAMENT"; Session.MatchDeck = Session.Match ? Session.Playing!.Copy() : null; Session.RpsCall = true; await Go("res://ui/field/DuelField.tscn"); }
            int Kept(string mode) => mode == "TOURNAMENT" ? Disk().Profile.Tour!.Call : Disk().Profile.Gauntlet!.Call;
            foreach (var mode in new[] { "GAUNTLET", "TOURNAMENT" })
            {
                Session.Run = null; Session.Tour = null; P().Gauntlet = null; P().Tour = null; Session.Save(); rig.Clear(); rig.Enqueue(1); rig.Enqueue(0);   // paper against your rock, then they go first
                await Open(mode, false); await Until(() => Medals().Count == 3); await Wait(0.8); Check(Kept(mode) == 0, $"{mode}: nothing kept before the signs"); await Press(Medals()[0]); await Until(() => Kept(mode) != 0, 20); Check(Kept(mode) == 3, $"{mode}: lost, in the file at once");
                await Open(mode, true); await Until(() => Labels().Any(l => l.Text == Lang.Tr("YOU GO SECOND") || l.Text == "YOU GO SECOND")); Check(Medals().Count != 3, $"{mode}: closed there: not played again"); await Shot($"rr_rps_{mode}" + tail); await Playing();
                Check(!Session.YouFirst && Kept(mode) == 0 && rig.Count == 0, $"{mode}: the rival goes first; gone once the duel begins"); Session.RpsCall = false;
                Session.Run = null; Session.Tour = null; P().Gauntlet = null; P().Tour = null; Session.Save(); rig.Clear(); rig.Enqueue(2);   // scissors: rock wins
                await Open(mode, false); await Until(() => Medals().Count == 3); await Wait(0.8); await Press(Medals()[0]); await Until(() => Kept(mode) != 0, 20); Check(Kept(mode) == 1, $"{mode}: won, in the file");
                await Open(mode, true); await Until(() => Labels().Any(l => l.Text == Lang.Tr("GO FIRST") || l.Text == "GO FIRST")); await Wait(1); Check(Labels().Any(l => l.Text == Lang.Tr("GO SECOND") || l.Text == "GO SECOND"), $"{mode}: closed there: you still choose"); var v = GetViewport().GetVisibleRect().Size; await Press(new Vector2(v.X * 0.3f, v.Y * 0.8f)); await Playing(); Check(Session.YouFirst, $"{mode}: you go first");
            }
            Session.Run = null; Session.Tour = null; P().Gauntlet = null; P().Tour = null; Session.Match = false; Session.MatchDeck = null;
        }
        if (part is "" or "random")
        {
            async Task<string> Roll(string mode = "REGULAR") { await Enter(mode, () => Scene is RivalSelect); typeof(RivalSelect).GetMethod("Show", Inner)!.Invoke(Scene, new object[] { -1 }); await Wait(1.6); await Tap("NEXT"); await Until(() => Scene is DuelSetup, 120); await Wait(1); return $"{Session.Rival.File} {Session.Pick}"; }
            string who = await Roll(); string file = Session.Rival.File; Check(Disk().Profile.Rolled?.Rival == file, "the rolled rival is in the file");
            Call("OnBack"); await Until(() => Scene is RivalSelect); await Wait(1); Check(await Roll() == who, "back and NEXT again: the same rival and deck");
            await Relaunch(); Check(await Roll() == who, "after a restart too"); Check((await Roll("LEGEND")).StartsWith(file + " "), "another mode: the same rival"); Check(await Roll() == who, "and back again");
            Session.Match = false; Session.LastLp = 0; Session.FinishDuel(1, "test"); Check(Disk().Profile.Rolled == null, "dueled: the next RANDOM rolls a new one");
            await Roll(); Session.Match = false; Session.Selected = (Session.Selected + 1) % 4; file = P().Rolled!.Rival; if (Session.Roster[Session.Selected].File != file) { Session.FinishDuel(1, "test"); Check(P().Rolled?.Rival == file, "a duel with someone else doesn't use it up"); }
        }
        P().Draft = null; P().Rolled = null; P().Tour = null; P().Gauntlet = null; Session.Tour = null; Session.ClearMode(); Session.Save();
    }

    /// Every text on the screen: inside it, not wider than its box, on its own side of the rift, not on another one
    void Texts(string where, int least = 4, Control? only = null)
    {
        bool ph = TouchInput.Phone; var shape = GetViewport().GetVisibleRect().Size;
        var seen = new List<(string S, Rect2 R)>();
        var sheet = Scene.FindChildren("Sheet", "Control", true, false).OfType<Control>().LastOrDefault(s => !s.IsQueuedForDeletion());   // a sheet covers the screen behind it
        foreach (var l in Labels())
        {
            if (sheet != null && !sheet.IsAncestorOf(l) || only != null && !only.IsAncestorOf(l)) continue;
            float a = 1; for (Node? n = l; n is CanvasItem ci; n = n.GetParent()) a *= ci.Modulate.A;
            a *= l.SelfModulate.A;   // a label only measured with
            bool over = false; for (Node? n = l; n is CanvasItem ci && n != only; n = n.GetParent()) over |= ci.ZIndex >= 20 || ci is ScrollContainer sc && !sc.GetGlobalRect().Encloses(l.GetGlobalRect()) || n!.Name == "Pan" && !new Rect2(Vector2.Zero, shape).Encloses(l.GetGlobalRect());   // or swiped out of a list

            if (over) continue;   // an achievement's pop-up, over everything for a moment
            if (!l.IsVisibleInTree() || a < 0.05f || l.Text.Trim().Length == 0) continue;
            var tl = new TextLine(); tl.AddString(l.AutoTranslateMode == Node.AutoTranslateModeEnum.Disabled ? l.Text : Lang.Tr(l.Text), l.GetThemeFont("font"), l.GetThemeFontSize("font_size"), Lang.Code);
            var box = l.GetGlobalRect(); float k = l.GetGlobalTransform().Scale.X, w = tl.GetSize().X * k, h = l.GetThemeFontSize("font_size") * 0.8f * k;
            if (l.ClipText && w > box.Size.X + 2) Check(false, $"{where}: '{l.Text}' is cut ({w:0} in {box.Size.X:0})");
            if (ph && l.GetThemeFontSize("font_size") < 14) Check(false, $"{where}: '{l.Text}' is only {l.GetThemeFontSize("font_size")} high");
            if (l.AutowrapMode != TextServer.AutowrapMode.Off) { w = box.Size.X; var wf = l.GetThemeFont("font"); int ws = l.GetThemeFontSize("font_size"); string said = l.AutoTranslateMode == Node.AutoTranslateModeEnum.Disabled ? l.Text : Lang.Tr(l.Text); h = wf.GetMultilineStringSize(said, HorizontalAlignment.Center, l.Size.X, ws).Y; if (Lang.Code == "ar" && l.HasThemeConstantOverride("line_spacing")) h += (Mathf.Round(h / wf.GetStringSize(said, HorizontalAlignment.Left, -1, ws).Y) - 1) * l.GetThemeConstant("line_spacing"); Check(h <= box.Size.Y + 2, $"{where}: '{l.Text}' has room for its lines"); }
            float x = l.HorizontalAlignment switch { HorizontalAlignment.Center => box.GetCenter().X - w / 2, HorizontalAlignment.Right => box.End.X - w, _ => l.GetThemeFont("font") is { } && Lang.Code == "ar" && l.HorizontalAlignment == HorizontalAlignment.Fill ? box.End.X - w : box.Position.X };
            float y = l.VerticalAlignment == VerticalAlignment.Center ? box.GetCenter().Y - h / 2 : box.Position.Y + (l.AutowrapMode != TextServer.AutowrapMode.Off ? 0 : h * 0.2f);
            var r = new Rect2(x, y, w, h);
            if (l.AutowrapMode == TextServer.AutowrapMode.Off && l.VerticalAlignment == VerticalAlignment.Center) (y, h) = Inked(tl, box, k); else y = float.NaN;   // the letters themselves: Arabic ones hang far below the line
            if (!float.IsNaN(y)) r = new Rect2(x, y, w, h);
            if (r.Position.X < 0 || r.End.X > shape.X || r.Position.Y < -2 || r.End.Y > shape.Y + 1) Check(false, $"{where}: '{l.Text}' runs off the screen {r}");
            foreach (var (s, q) in seen) { var both = q.Intersection(r); if (both.Size.X > 3 && both.Size.Y > 4) Check(false, $"{where}: '{l.Text}' {r} lies on '{s}' {q}"); }
            seen.Add((l.Text, r));
        }
        Check(seen.Count >= least, $"{where}: {seen.Count} texts looked at");
    }
    /// Top and height of what is really drawn of a line centred in `box`.
    static (float Y, float H) Inked(TextLine tl, Rect2 box, float k)
    {
        var ts = TextServerManager.GetPrimaryInterface(); float up = float.MaxValue, low = float.MinValue;
        foreach (var g in ts.ShapedTextGetGlyphs(tl.GetRid()))
        {
            var font = g["font_rid"].AsRid(); int size = g["font_size"].AsInt32(); long index = g["index"].AsInt64();
            if (!font.IsValid || index == 0) continue;
            var fs = new Vector2I(size, 0); var at = ts.FontGetGlyphOffset(font, fs, index); var sz = ts.FontGetGlyphSize(font, fs, index);
            if (sz.Y < 1) continue;
            float o = g["offset"].AsVector2().Y; up = Math.Min(up, o + at.Y); low = Math.Max(low, o + at.Y + sz.Y);
        }
        if (up > low) return (float.NaN, 0);
        float baseline = box.GetCenter().Y + (tl.GetLineAscent() - tl.GetLineDescent()) / 2 * k;
        return (baseline + up * k, (low - up) * k);
    }
    bool Says(string s) => Labels().Any(l => l.IsVisibleInTree() && (l.Text.Contains(s) || l.Text.Contains(Lang.Tr(s))));   // a label keeps its English key
}
