using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--gauntlet [--phone] [--lang=es] [--wide] [--shots=dir]` (works with --headless): the sky tower, its duel setup and its results in
/// every state, through the real classes: who is shown and who is not yet, what is paid, where the buttons lead, that every
/// text fits, and that no painting stays in memory.
public partial class UiSmoke
{
    async Task TowerRun()
    {
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = ph ? new Vector2I(wide ? 1152 : 1600, 720) : new Vector2I(1920, wide ? 1080 : 1200); }
        Godot.Engine.TimeScale = 4;   // nothing here depends on real time
        await Go("res://ui/DuelModes.tscn");   // the save is loaded
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        string was = Settings.PlayerName, tail = ph ? "_phone" : "";
        Settings.PlayerName = "Wolfgang Maximilian"[..Math.Min(19, Settings.NameMax)];
        for (int i = Session.Decks.Count; i < 12; i++) { var (dm, dx) = CardDb.Shared.Deck(DeckRules.Starters[i % DeckRules.Starters.Length].Key); Session.Decks.Add(new Deck($"Blue-Eyes Deck {i + 1}", dm, dx)); }
        var P = Session.Profile;
        P.Stats.Remove(Gauntlet.Best); P.Gauntlet = null;
        async Task Until(Func<bool> ok) { for (int i = 0; i < 60 && !ok(); i++) await Wait(0.25); }
        bool Loaded() => Enumerable.Range(0, 4).Any(i => ResourceLoader.HasCached($"res://assets/gauntlet/tower_{i}.jpg"));
        string Name(OpponentPick o) => Tournament.Get(o.Rival).Name;

        // a run with the long names in it, as far as `beaten`
        string[] mix = { "pegasus", "espa", "weevil", "paradox", "crowler", "arkana", "viper", "adrian", "ishizu", "bakura", "syrus", "keith", "sartorius", "yubel", "bastion", "marik" };
        Gauntlet At(int beaten, int floors = 16)
        {
            var r = new Gauntlet(mix.Take(floors).Select(k => Tournament.Get(k)).Select(d => new OpponentPick(d.Key, d.Deck, d.Level)));
            for (int i = 0; i < beaten; i++) r.Record(true, 8000 - 450 * i);
            Session.Mode = GameMode.Gauntlet; Session.Tour = null; Session.Puzzle = null; Session.Match = false; Session.RunRecorded = false;
            return Session.Run = P.Gauntlet = r;
        }

        // `--part=tower` or `--part=results`: one half alone (each takes about a minute)
        string part = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part="))?[7..] ?? "";
        if (part != "results") await TowerPart();
        if (part != "tower") await ResultsPart();

        // ---- the tower
        async Task TowerPart()
        {
        foreach (var (what, beaten, floors) in new[] { ("start", 0, 16), ("floor 7", 6, 16), ("floor 12", 11, 16), ("top", 15, 16), ("an old run", 6, 8) })
        {
            var run = At(beaten, floors);
            P.Stats[Gauntlet.Best] = what == "floor 7" ? 9 : beaten;
            await Go("res://ui/Gauntlet.tscn"); await Wait(2);
            Texts("tower, " + what);
            Check(Says(Name(run.Order[beaten])), $"tower, {what}: the next rival is named");
            Check(run.Order.Skip(beaten + 1).All(o => !Labels().Any(l => l.Text == Name(o) || l.Text == Lang.Tr(Name(o)))), $"tower, {what}: nobody above is told");
            if (beaten < floors - 1) Check(Labels().Any(l => l.Text == Lang.F("{0} RIVAL", Lang.Tr(run.Order[beaten + 1].Tier))), $"tower, {what}: how hard the next one up is");
            if (beaten > 0) Check(Labels().Any(l => l.Text == Lang.F("{0:N0} LP LEFT", run.Left[beaten - 1])), $"tower, {what}: the LP left on the floor below");
            Check(Find("DUEL") != null && Says("IF YOU LOSE"), $"tower, {what}: DUEL and what a loss pays");
            Check(Labels().Any(l => l.Text == Lang.F("YOUR BEST  ·  FLOOR {0}", 9)) == (what == "floor 7"), $"tower, {what}: your best climb");
            await Shot("g_" + what.Replace(' ', '_') + tail);
        }
        // looking around: up to the roof and down to the foot, halls are made as they come into view
        At(6); await Go("res://ui/Gauntlet.tscn"); await Wait(1);
        foreach (var act in new[] { "ui_up", "ui_down" })
        {
            for (int i = 0; i < 18; i++) { Input.ParseInputEvent(new InputEventAction { Action = act, Pressed = true }); await Wait(0.35); }
            Check(act == "ui_up" ? Labels().Any(l => l.Text == "16" && l.IsVisibleInTree()) : Labels().Any(l => l.Text == Lang.F("{0:N0} LP LEFT", 8000) && l.IsVisibleInTree()), $"tower: {act} reaches the {(act == "ui_up" ? "top" : "foot")}");
            await Shot("g_look_" + act + tail);
        }
        await Tap("DUEL"); await Until(() => Scene is DuelSetup); await Wait(4);
        Check(Scene is DuelSetup && Session.Rival.File == mix[6], "DUEL goes to the setup, against that floor's rival");
        Texts("duel setup"); await Shot("g_setup" + tail);
        Check(Labels().Any(l => l.Text == Lang.F("FLOOR {0} OF {1}", 7, 16)) && !Says("DUEL TYPE") && Session.Decks.Count(d => DeckRules.IsLegal(d, P)) > 1, "setup: the floor, no duel type, decks to choose from");
        await Tap("START DUEL"); await Until(() => Scene is DuelField); await Wait(8);
        Check(Scene is DuelField && !Session.Match && !Loaded() && !ResourceLoader.HasCached("res://assets/gauntlet/night.jpg"), $"START DUEL opens the duel, nothing painted stays for it ({Scene?.GetType().Name}, match {Session.Match}, tower {Loaded()}, night {ResourceLoader.HasCached("res://assets/gauntlet/night.jpg")})");
        }

        // ---- the results, through the real bookkeeping
        async Task ResultsPart()
        {
        foreach (var (what, beaten, floors, won) in new[] { ("floor 1 won", 0, 16, true), ("floor 7 won", 6, 16, true), ("lost at once", 0, 16, false), ("lost on 2", 1, 16, false), ("lost on 3", 2, 16, false), ("lost on 12", 11, 16, false), ("lost at the top", 15, 16, false), ("old run cleared", 7, 8, true), ("cleared", 15, 16, true) })
        {
            var run = At(beaten, floors);
            Session.Selected = Array.FindIndex(Session.Roster, r => r.File == run.Current!.Rival);
            Session.LastLp = won ? 1250 : 0;
            P.Stats[Gauntlet.Best] = 3;
            string foe = Name(run.Current!), file = run.Current!.Rival;
            P.Told.Remove("beat:" + file); foreach (var k in mix) P.Stats.Remove("beat:" + k);
            Session.GauntletResult(won, Session.LastLp);
            Session.FinishDuel(won ? 0 : 1, "test");
            Session.LastReplay = new Replay();
            int cards = P.Owned.Values.Sum(), dp = P.Dp, clears = P.Stats.GetValueOrDefault("gauntlet");
            var pays = run.Over ? run.Prize : (Dp: 0, Cards: 0);
            await Go("res://ui/Results.tscn");
            Check(P.Owned.Values.Sum() - cards == pays.Cards && P.Dp - dp == pays.Dp, $"results, {what}: pays {pays.Dp} DP and {pays.Cards} cards");
            Check(P.Stats[Gauntlet.Best] == Math.Max(3, run.Index) && P.Stats.GetValueOrDefault("gauntlet") - clears == (run.Cleared ? 1 : 0) && (P.Gauntlet == null) == run.Over, $"results, {what}: best climb, clears and the saved run");
            Check(mix.All(k => P.Stats.ContainsKey("beat:" + k) == (won && k == file)), $"results, {what}: only the beaten rival counts as beaten");
            if (run.Cleared)
            {
                await Wait(1.2);
                Texts($"results, {what}, first beat", 3); await Shot("gr_" + what.Replace(' ', '_') + "_1" + tail);
                if (floors == 16)   // a click turns them all over
                {
                    await Wait(3.4);
                    var skip = Scene.GetNodeOrNull<Control>("Skip"); Check(skip != null, "the cards can be turned at once");
                    if (skip != null) Click(skip);
                    await Wait(3);
                }
                else await Wait(12);
                Check(Labels().Any(l => l.Text == Lang.F("+{0:N0} DP", pays.Dp)), $"results, {what}: the DP count up");
                Check(Scene.GetNodeOrNull("Skip") == null, "nothing lies over the buttons any more");
            }
            else
            {
                await Wait(7);
                Check(Says(won ? "VICTORY" : "DEFEAT") && Labels().Any(l => l.Text.Contains(Lang.F(won ? "{0} DEFEATED" : "{0} WINS", Lang.Tr(foe)))), $"results, {what}: who and what");
                if (won) Check(Says(Name(run.Current!)), $"results, {what}: the next one is shown");
            }
            Texts("results, " + what); await Shot("gr_" + what.Replace(' ', '_') + tail);
            // the prize cards: all on the screen, none on another, big enough to read
            var shown = Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Where(t => t.IsVisibleInTree() && Math.Abs(t.Size.X / t.Size.Y - 0.686f) < 0.02f && t.Size.Y > 90).Select(t => t.GetGlobalRect()).ToList();
            var view = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
            if (pays.Cards > 0)
            {
                Check(shown.Count == pays.Cards && shown.All(r => view.Encloses(r)) && !shown.Any(a => shown.Any(b => a != b && a.Grow(-3).Intersects(b.Grow(-3)))), $"results, {what}: {shown.Count} of {pays.Cards} cards on the screen, none on another");
                Check(shown.Min(r => r.Size.Y) >= (ph ? wide ? 120 : 165 : 230), $"results, {what}: the cards are {shown.Min(r => r.Size.Y):0} high");
            }
            string on = run.Over ? "NEW CLIMB" : "NEXT FLOOR";
            var next = run.Current;
            await Tap(on); await Until(() => Scene is GauntletScreen); await Wait(3);
            Check(Scene is GauntletScreen && (run.Over ? Session.Run is { Index: 0, Order.Length: 16 } && Session.Run != run && P.Gauntlet == Session.Run : Session.Run == run && Says(Name(next!))), $"{on} goes {(run.Over ? "to a new run" : "up")}");
            Texts("tower after " + what);
        }
        }
        await Go("res://ui/MainMenu.tscn");
        Check(!Loaded(), "the tower's painting is let go");
        P.Gauntlet = null; Session.Run = null; Session.LastReplay = null; Session.Mode = GameMode.Regular; Settings.PlayerName = was;
    }
}
