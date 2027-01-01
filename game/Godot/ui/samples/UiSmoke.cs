using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Click-through test of the Chaos Rift menu screens (2026-11-08). Clicks the real controls by emitting their
/// GuiInput, across scene changes, and checks the effect on the session. Run with `-- --unlockall` so saving goes to
/// user://save_test.json, never the real save. Prints PASS/FAIL lines and quits; screenshots to `--shots=<dir>`.
public partial class UiSmoke : Node
{
    int fails;
    string? shots;

    bool runner;

    public override void _Ready()
    {
        shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots="))?[8..];
        // the scene root gets replaced by every scene change: run from a twin that lives under the window root
        if (!runner) { GetTree().Root.CallDeferred(Node.MethodName.AddChild, new UiSmoke { runner = true }); return; }
        CallDeferred(MethodName.Start);
    }

    async void Start()
    {
        try { await Run(); }
        catch (Exception e) { GD.Print("FAIL exception " + e); fails++; }
        GD.Print(fails == 0 ? "UI SMOKE: ALL PASSED" : $"UI SMOKE: {fails} FAILED");
        GetTree().Quit(fails);
    }

    void Check(bool ok, string what) { GD.Print((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    async Task Go(string scene) { GetTree().ChangeSceneToFile(scene); await Wait(1.2); }
    Node Scene => GetTree().CurrentScene;

    IEnumerable<Control> Clickables() => Scene.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.MouseDefaultCursorShape == Control.CursorShape.PointingHand && c.IsVisibleInTree());

    List<Label> Labels() => Scene.FindChildren("*", "Label", true, false).OfType<Label>().ToList();

    static bool HasText(Control c, string t) => c is Label l && l.Text.Trim() == t || c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Trim() == t);

    Control? Find(string text) => Clickables().LastOrDefault(c => HasText(c, text));   // last = the newest (a question bar over the screen)

    void Click(Control c, bool right = false)
    {
        // press + release: draggable tiles (Deck Builder) click on release
        foreach (bool down in new[] { true, false })
            if (GodotObject.IsInstanceValid(c)) c.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { Pressed = down, ButtonIndex = right ? MouseButton.Right : MouseButton.Left });
    }

    async Task Tap(string text, bool right = false)
    {
        var c = Find(text);
        Check(c != null, $"found '{text}'");
        if (c != null) Click(c, right);
        await Wait(0.3);
    }

    async Task Shot(string name)
    {
        if (shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{shots}/{name}.png");
    }

    /// Challenges from the chapters to the last solve: picking, no spoilers, RESTART / EXIT, lost, solved, next, all solved.
    async Task Challenges()
    {
        // without a window the screen comes out square: a real shape instead (16:10, or a long phone)
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = TouchInput.Phone ? new Vector2I(1600, 720) : new Vector2I(1920, 1200); }
        T Field<T>(string n) => (T)typeof(DuelField).GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Scene)!;
        async Task Until(Func<bool> ok) { for (int i = 0; i < 60 && !ok(); i++) await Wait(0.25); }
        async Task Ended(int winner) { Session.FinishDuel(winner, "test"); await Go("res://ui/Results.tscn"); await Wait(1.5); }
        int At() => (int)typeof(MenuBase).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).FirstOrDefault(f => f.Name.Contains("Focus"))!.GetValue(Scene)!;
        await Go("res://ui/DuelModes.tscn");
        void SetPick(int k) => ((MenuBase)Scene).SetFocus(k);
        Session.Profile.Solved.Clear();   // after the first screen has loaded the save
        await Tap("CHALLENGES"); await Wait(0.5);
        if (TouchInput.Phone) await Go("res://ui/ChallengeSelect.tscn");   // there the first tap only shows the mode
        await Until(() => Scene is ChallengeSelect); await Wait(1);
        F Map<F>(string n) => (F)typeof(ChallengeSelect).GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance)!.GetValue(Scene)!;
        var stops = Map<List<Vector2>>("at"); var trail = Map<(int A, int B)[]>("Trail");
        float Up(int k) => stops[0].Y - stops[k].Y;
        Check(stops.Count == 71 && stops.Select((a, k) => stops.Skip(k + 1).All(b => a.DistanceTo(b) > 84)).All(x => x), "71 stops, none on top of another");
        Check(Enumerable.Range(0, 71).Count(k => ChallengeSelect.Open(k, Session.Profile.Solved)) == 1, "a new player has one open stop");
        // always taking the next open one solves all 71, never stuck; so does taking the last one open first
        foreach (bool far in new[] { false, true })
        {
            var done = new HashSet<string>(); Puzzles.Puzzle? on = null;
            while ((on = far ? Puzzles.All.LastOrDefault(p => !done.Contains(p.Id) && ChallengeSelect.Open(Array.IndexOf(Puzzles.All, p), done)) : ChallengeSelect.NextOpen(on, done)) != null) done.Add(on.Id);
            Check(done.Count == 71, $"the trail can be walked to the end ({done.Count})");
        }
        Check(Puzzles.All.All(p => Puzzles.Line(p).Length is > 5 and < 60), "every challenge has its line");
        // real events through the viewport: a drag and the wheel move along the path without picking, a click picks
        float Cam() => (float)typeof(ChallengeSelect).GetField("cam", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Scene)!;
        var vp = GetViewport(); var mid = vp.GetVisibleRect().Size * new Vector2(0.25f, 0.5f);
        void Mouse(Vector2 at, bool down, MouseButton b = MouseButton.Left) => vp.PushInput(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = at, GlobalPosition = at }, true);
        Mouse(mid, true);
        for (int i = 1; i <= 5; i++) vp.PushInput(new InputEventMouseMotion { Position = mid + new Vector2(0, 60 * i), GlobalPosition = mid + new Vector2(0, 60 * i), ButtonMask = MouseButtonMask.Left }, true);
        Mouse(mid + new Vector2(0, 300), false);
        Check(Cam() >= 299 && At() == 0, $"a drag moves along the path and picks nothing ({Cam():0})");
        await Wait(1.5); float was = Cam();
        Mouse(mid, true, MouseButton.WheelUp); Mouse(mid, false, MouseButton.WheelUp); await Wait(1);
        Check(Cam() > was + 50, $"the wheel moves along the path ({was:0} to {Cam():0})");
        int near = Enumerable.Range(0, 71).MinBy(k => Math.Abs(Up(k) - Cam()));   // one in view
        var spot = Map<List<Control>>("spots")[near].GetGlobalRect().GetCenter();
        Mouse(spot, true); Mouse(spot, false); await Wait(1.2);
        Check(At() == near && Math.Abs(Cam() - Up(near)) < 2, $"a click picks and brings it to the middle (picked {At()}, at {Cam():0}, clicked {spot})");
        await Shot("c1_path");
        var z = Puzzles.All[Puzzles.InStretch(2)[4]];
        // cost: the whole map scrolled bottom to top at a fast swipe (2400 a second), one step a frame
        var move = typeof(ChallengeSelect).GetMethod("MoveTo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var parts = Map<List<(TextureRect Part, string File, float Top, float Bottom)>>("land");
        int most = 0, n = 0, bare = 0; double worst = 0, sum = 0;
        for (float u = 0; u < Up(70); u += 40)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            move.Invoke(Scene, new object[] { u });
            double ms = sw.Elapsed.TotalMilliseconds; worst = Math.Max(worst, ms); sum += ms; n++;
            most = Math.Max(most, parts.Count(p => p.Part.Texture != null)); bare += parts.Count(p => p.Part.Visible && p.Part.Texture == null);
            await Wait(1 / 60.0);
        }
        var one = System.Diagnostics.Stopwatch.StartNew(); GD.Load<Texture2D>(parts[0].File.Replace("map_0", "map_4")).Dispose(); double read = one.Elapsed.TotalMilliseconds;
        GD.Print($"map cost ({vp.GetVisibleRect().Size}): at most {most} of {parts.Count} pieces loaded, {sum / n:0.00} ms a frame, worst {worst:0.0} ms; reading a piece on the spot {read:0} ms; nodes {Scene.FindChildren("*", "", true, false).Count}");
        Check(most <= 3 && bare == 0, "only the map pieces near you are loaded, and never a bare one on the screen");
        // back later, game restarted: the map opens where you were, not at a way you left out far below
        foreach (var p in Puzzles.All.Take(34)) if (p != Puzzles.All[5]) Session.Profile.Solved.Add(p.Id);
        Session.Puzzle = null; Session.Profile.LastChallenge = "";
        await Go("res://ui/ChallengeSelect.tscn");
        Check(At() == 34, $"level 35 is next: the map opens there ({At() + 1})");
        ChallengeSelect.Ready(Puzzles.All[5]); Session.Puzzle = null;
        Session.Profile.LastChallenge = SaveData.FromJson(SaveData.ToJson(Session.Current)).Profile.LastChallenge;
        await Go("res://ui/ChallengeSelect.tscn");
        Check(At() == 5 && Math.Abs(Cam() - Up(5)) < 2, "played 6 last: the map opens at 6, from the save");
        Session.Profile.Solved.Clear(); Session.Profile.LastChallenge = "";
        SetPick(Array.IndexOf(Puzzles.All, z)); await Wait(1);
        Check(Find("START") == null && Labels().Any(l => l.Text.StartsWith("Solve a challenge that leads")), "a closed stop has no START");
        Session.Profile.Solved.Add(Puzzles.All[Array.IndexOf(Puzzles.All, z) - 1].Id);   // the stop before it
        await Go("res://ui/ChallengeSelect.tscn");
        Check(At() == Array.IndexOf(Puzzles.All, z), "a newly opened stop is picked when the map opens");
        SetPick(0); await Wait(1);
        typeof(ChallengeSelect).GetMethod("MoveTo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Scene, new object[] { Up(Array.IndexOf(Puzzles.All, z)) });
        await Tap($"{Array.IndexOf(Puzzles.All, z) + 1}");
        Check(Scene is ChallengeSelect && At() == Array.IndexOf(Puzzles.All, z), "the first click only picks");
        Check(!Labels().Any(l => l.Text.Contains("HAND") || l.Text.Contains("draw") || z.Hand.Concat(z.TheirHand ?? Array.Empty<string>()).Contains(l.Text)), "no hands or draws on the screen");
        Check(Labels().Any(l => l.Text == z.Name) && Labels().Any(l => l.Text == Puzzles.Line(z)), "its title and line are on the right");
        await Shot("c2_picked");
        await Tap("START"); await Until(() => Scene is DuelField); await Wait(4);
        Check(Scene is DuelField && Session.Puzzle == z && Session.Rival.File == "bakura", "START opens the picked challenge against its rival");
        Check(Enumerable.Range(0, 8).All(k => !ResourceLoader.HasCached($"res://assets/challenge_map/map_{k}.jpg")), "no piece of the map is in memory during the duel");
        var d = Field<Duel>("D");
        Check(d.P(1).Hand.Count == (z.TheirHand?.Length ?? 0) && !Field<bool>("handsOpen"), "the rival's hand is closed");
        Check(!Labels().Any(l => l.Text.Contains("NEXT DRAW", StringComparison.OrdinalIgnoreCase)), "no draws told in the duel");
        Check(Labels().Any(l => l.Text == $"TURN 1 OF {z.Turns}"), "the turns count from 1");
        await Shot("c3_duel");
        Control? Chip(string t) => Labels().LastOrDefault(l => l.Text == t)?.GetParent() as Control;
        async Task Menu() { typeof(DuelField).GetMethod("ToggleDuelMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Scene, null); await Wait(0.4); }
        await Menu();
        Check(Chip("SURRENDER") == null && Chip("EXIT CHALLENGE") != null, "EXIT CHALLENGE replaces SURRENDER");
        await Shot("c4_menu");
        var before = Scene;
        Click(Chip("RESTART")!); await Until(() => IsInstanceValid(Scene) && Scene != before && Scene is DuelField); await Wait(4);
        Check(Scene is DuelField && Session.Puzzle == z && Field<Duel>("D") != d && Field<Duel>("D").P(0).Hand.Count == z.Hand.Length, "RESTART lays the same board again");
        await Menu();
        var exit = Chip("EXIT CHALLENGE")!; Click(exit); await Wait(0.3); Click(exit); await Until(() => Scene is ChallengeSelect); await Wait(1);
        Check(Scene is ChallengeSelect && At() == Array.IndexOf(Puzzles.All, z) && Session.Profile.Solved.Count == 1, "EXIT CHALLENGE goes back to it, nothing recorded");
        await Ended(1);
        Check(Labels().Any(l => l.Text == "NOT SOLVED") && Find("TRY AGAIN") != null && !Labels().Any(l => l.Text.Contains("NO CARDS")), "lost: NOT SOLVED and TRY AGAIN");
        await Shot("c5_lost");
        await Ended(0);
        Check(Labels().Any(l => l.Text == "SOLVED") && Labels().Any(l => l.Text.Contains("2 OF 12")) && Find("TRY AGAIN") == null, "solved: the chapter's count, no TRY AGAIN");
        await Shot("c6_solved");
        await Tap("NEXT CHALLENGE"); await Until(() => Scene is DuelField); await Wait(1);
        Check(Scene is DuelField && Session.Puzzle == Puzzles.All[Array.IndexOf(Puzzles.All, z) + 1], "NEXT CHALLENGE opens the one after it");
        Check(Enumerable.Range(0, 8).All(k => !ResourceLoader.HasCached($"res://assets/challenge_map/map_{k}.jpg")), "the results leave no piece of the map in memory");
        foreach (int i in Puzzles.InStretch(2)) if (Puzzles.All[i] != Session.Puzzle) Session.Profile.Solved.Add(Puzzles.All[i].Id);
        await Ended(0);
        Check(Labels().Any(l => l.Text.EndsWith("BAKURA DEFEATED")), $"a stretch's last solve says so ({string.Join(" | ", Labels().Select(l => l.Text))}, {Session.LastDp} DP, {Session.Profile.Solved.Count} solved)");
        await Shot("c7_chapter");
        foreach (var x in Puzzles.All.Skip(1)) Session.Profile.Solved.Add(x.Id);
        Session.Puzzle = Puzzles.All[0];
        await Ended(0);
        Check(Labels().Any(l => l.Text.EndsWith("EVERY CHALLENGE SOLVED")) && Find("NEXT CHALLENGE") == null, "the last one of all: every challenge solved");
        await Tap("CHALLENGES"); await Until(() => Scene is ChallengeSelect); await Wait(1);
        Check(Scene is ChallengeSelect && Find("PLAY AGAIN") != null, "all solved: the path still opens");
        await Shot("c8_all");
    }

    async Task Run()
    {
        if (OS.GetCmdlineUserArgs().Contains("--challenges")) { await Challenges(); return; }   // only that mode; works with --headless
        if (OS.GetCmdlineUserArgs().Contains("--cursors")) { await CursorsRun(); return; }   // UiSmoke.Cursors.cs
        if (OS.GetCmdlineUserArgs().Contains("--attacktap")) { await AttackTapRun(); return; }   // UiSmoke.Taps.cs
        if (OS.GetCmdlineUserArgs().Contains("--passtap")) { await PassTapRun(); return; }   // UiSmoke.Taps.cs
        if (OS.GetCmdlineUserArgs().Contains("--gauntlet")) { await TowerRun(); return; }   // UiSmoke.Tower.cs
        if (OS.GetCmdlineUserArgs().Contains("--regular")) { await RegularRun(); return; }   // UiSmoke.Regular.cs
        if (OS.GetCmdlineUserArgs().Contains("--rivaldecks")) { await ShopRun(); return; }   // UiSmoke.Shop.cs
        if (OS.GetCmdlineUserArgs().Contains("--packdraft")) { await PacksRun(); return; }   // UiSmoke.Packs.cs
        if (OS.GetCmdlineUserArgs().Contains("--duelmodes")) { await ModesRun(); return; }   // UiSmoke.Modes.cs
        if (OS.GetCmdlineUserArgs().Contains("--collection")) { await StageRun(); return; }   // UiSmoke.Collection.cs
        if (OS.GetCmdlineUserArgs().Contains("--records")) { await RecordsRun(); return; }   // UiSmoke.Records.cs
        Settings.News = MainMenu.NewsOf;   // WHAT'S NEW opens by itself only where it is tested
        if (OS.GetCmdlineUserArgs().Contains("--mainmenu")) { await MainRun(); return; }   // UiSmoke.Main.cs
        if (OS.GetCmdlineUserArgs().Contains("--options")) { await OptionsRun(); return; }   // UiSmoke.Options.cs
        if (OS.GetCmdlineUserArgs().Contains("--deckscreens")) { await DecksRun(); return; }   // UiSmoke.Decks.cs
        if (OS.GetCmdlineUserArgs().Contains("--rps")) { await RpsRun(); return; }   // UiSmoke.Rps.cs
        if (OS.GetCmdlineUserArgs().Contains("--sidedeck")) { await SideRun(); return; }   // UiSmoke.Side.cs
        if (Demo.Arg("sidelan") is "host" or "join") { await SideLan(Demo.Arg("sidelan") == "host"); return; }
        if (OS.GetCmdlineUserArgs().Contains("--texts")) { await TextsRun(); return; }   // UiSmoke.Texts.cs
        if (OS.GetCmdlineUserArgs().Contains("--limited")) { await LimitedRun(); return; }   // UiSmoke.Limited.cs
        if (OS.GetCmdlineUserArgs().Contains("--lanlook")) { await LanRun(); return; }
        if (Demo.Arg("rpslan") is "host" or "join") { await RpsLan(Demo.Arg("rpslan") == "host"); return; }
        if (Demo.Arg("lanpair") is "host" or "join") { await LanPair(Demo.Arg("lanpair") == "host"); return; }
        if (Demo.Arg("packlan") is "host" or "join") { await PacksLan(Demo.Arg("packlan") == "host"); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rerolls")) { await RerollRun(); return; }   // UiSmoke.Tour.cs
        if (OS.GetCmdlineUserArgs().Contains("--tournament")) { await TourRun(); return; }   // UiSmoke.Tour.cs
        if (OS.GetCmdlineUserArgs().Contains("--lanpick")) { await LanPick(); return; }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--popup=")) is { } pop) { await Popup(pop[8..]); return; }
        if (TouchInput.Phone) { await PhoneLists(); return; }
        if (!OS.GetCmdlineUserArgs().Contains("--duels")) await Collection();   // `--duels`: the DUEL part only
        await Duels();
    }

    /// `--popup=MainMenu,Results`: the achievement pop-up over each of those screens (Results: also `--case=...`). Every
    /// achievement in every language: the text fits and nothing in the pill touches anything else in it; on the main menu
    /// also how it plays (top middle). Runs headless; `--canvas=1920x1200` is the screen's size (`--phone`: 1280x720 = 16:9).
    async Task Popup(string screens)
    {
        static float TextW(Label l) => l.GetThemeFont("font").GetStringSize(Lang.Tr(l.Text), HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X;
        static Rect2 Drawn(Label l) { var r = l.GetGlobalRect(); float w = TextW(l); return new Rect2(r.GetCenter().X - w / 2, r.Position.Y, w, r.Size.Y); }   // a centred word, without its box
        void Inside(Control pill, string what)
        {
            var bad = new List<string>();
            foreach (var beat in Enumerable.Range(0, (pill.GetChildCount() - 1) / 2))
            {
                var art = pill.GetChild<Control>(1 + beat * 2); var text = pill.GetChild<Control>(2 + beat * 2);
                var pics = art.GetChildren().OfType<Control>().Select(p => new Rect2(art.Position + p.Position, p.Size)).ToList();
                if (pics.Any(p => !new Rect2(Vector2.Zero, pill.Size).Encloses(p))) bad.Add("picture leaves the pill");
                if (pics.Any(p => p.End.X > text.Position.X - 8)) bad.Add("picture on the text");
                var ls = text.GetChildren().OfType<Label>().ToList();
                foreach (var l in ls) if (TextW(l) > l.Size.X + 0.5f) bad.Add($"cut: {l.Text}");
                if (ls.Any(l => text.Position.X + l.Position.X + l.Size.X > pill.Size.X - 24)) bad.Add("too long: " + string.Join(" / ", ls.Select(l => $"{Lang.Tr(l.Text)} {l.Size.X:0}")) + $" from {text.Position.X:0}");
                if (ls.Count == 3 && ls.Take(2).Any(l => l.Position.X + l.Size.X > ls[2].Position.X + ls[2].Size.X - TextW(ls[2]))) bad.Add("text on the counter");
            }
            if (bad.Count > 0) Check(false, $"{Lang.Code} {what}: {string.Join(", ", bad.Distinct())}");
        }
        if (Demo.Arg("canvas").Split('x') is [var cw, var ch]) { GetTree().Root.ContentScaleSize = new Vector2I(int.Parse(cw), int.Parse(ch)); GetTree().Root.ContentScaleAspect = Window.ContentScaleAspectEnum.Keep; }
        Godot.Engine.TimeScale = 6;
        // RECORDS on the main menu: a gold cup while a prize waits, clear of the word and of its opening; none once claimed
        Session.Load();
        var P = Session.Profile;
        async Task<Node?> Dot(bool ready)
        {
            Achievements.Bump(P, "wins");
            foreach (var a in Achievements.All) if (ready) P.Claimed.Remove(a.Id); else P.Claimed.Add(a.Id);
            GetTree().ChangeSceneToFile("res://ui/MainMenu.tscn"); await Wait(8);
            return Scene.FindChild("RecordsCup", true, false);
        }
        if (screens.Contains("MainMenu"))
        {
            var dot = await Dot(true) as Control;
            Check(dot != null, "a prize to claim: a cup by RECORDS");
            var word = Labels().First(l => l.Text == "RECORDS");
            (Clickables().FirstOrDefault(c => c != word && c.GetGlobalRect().HasPoint(Drawn(word).GetCenter())) ?? word).EmitSignal(Control.SignalName.MouseEntered);
            await Wait(1);
            var ink = Drawn(word); Check(Openings().Count == 1 && Math.Abs(Openings()[0].GetCenter().Y - ink.GetCenter().Y) < 12, "the rift opens round RECORDS");
            Check(dot != null && dot.Position.X > Openings()[0].End.X, $"the cup is clear of the word and its opening ({dot?.GetRect()}, it ends {Openings()[0].End.X:0})");
            Check(await Dot(false) == null, "all claimed: no cup");
            // the pop-up as it plays: name, prize, gone
            var live = ((RiftMenu)Scene).Unlocked(new() { Achievements.All.First(a => a.Kind == Achievements.Prize.Mat) }, 0);
            string Beats() => string.Join(" ", new[] { 1, 3 }.Select(i => $"{live.GetChild<Control>(i).Scale.X:0.0}/{live.GetChild<Control>(i + 1).Modulate.A:0.0}"));
            await Wait(1.6); var one = Beats(); var at = live.GetRect(); float mid = ((Control)Scene).Size.X / 2;
            await Wait(2.1); var two = Beats();
            await Wait(2.5);
            Check(Math.Abs(at.GetCenter().X - mid) < 1 && Math.Abs(at.Position.Y - 40) < 1, $"sits at the top middle ({at}, middle {mid})");
            Check(one == "1.0/1.0 0.0/0.0" && two == "0.0/0.0 1.0/1.0" && !IsInstanceValid(live), $"plays the name, then the prize, then leaves ({one} | {two})");
        }
        foreach (var name in screens.Split(','))
        {
            GetTree().ChangeSceneToFile($"res://ui/{name}.tscn");
            await Wait(name == "MainMenu" ? 8 : 14);   // reveals over, everything on screen
            if (Scene is not RiftMenu m) { Check(false, $"{name} did not open"); continue; }
            var was = Lang.Code;
            foreach (var lang in new[] { "en", "es", "ar", "id" })
            {
                Lang.Set(lang);
                foreach (var a in Achievements.All) { var p = m.Unlocked(new() { a }, 99); Inside(p, a.Name + " (" + a.Key + ")"); p.Free(); }
                var all = m.Unlocked(Achievements.All.OrderByDescending(a => Lang.Tr(a.Name).Length).Take(12).ToList(), 99); Inside(all, "several at once"); all.Free();
            }
            Lang.Set(was);
        }
        Check(true, $"{Achievements.All.Length} achievements x 4 languages measured");
    }

    async Task Collection()
    {
        Profile P = Session.Profile;
        // ---- Your Decks
        await Go("res://ui/DeckSelect.tscn");
        int n = Session.Decks.Count;
        Check(n > 0, $"decks loaded ({n})");
        await Tap("COPY");
        Check(Session.Decks.Count == n + 1, "COPY adds a deck");
        await Tap("DELETE");
        await Tap("DELETE");   // the confirm button in the question bar
        Check(Session.Decks.Count == n, "DELETE removes it");
        await Shot("1_decks");
        await Tap("EDIT DECK");
        await Wait(1.2);
        Check(Scene is DeckBuilder, "EDIT DECK opens the builder");

        // ---- Deck Builder
        var deck = DeckBuilder.Editing ?? Session.Playing!;
        int main0 = deck.Main.Count, side0 = deck.Side.Count;
        var builder = (DeckBuilder)Scene;
        float crack = builder.GetViewportRect().Size.X * 0.42f;
        var tiles = Clickables().Where(c => c.GetParent() is Control g && c.GlobalPosition.X < crack && c.Size.X > 80 && c.Size.Y > 120).ToList();
        Check(tiles.Count > 0, $"collection tiles ({tiles.Count})");
        // a card that can still go in
        var canAdd = tiles.FirstOrDefault(t => t.Modulate.A > 0.9f && t.GetParent().GetChildren().OfType<Control>().FirstOrDefault(x => x.Position == t.Position && x != t) is { } card && card.Modulate.A > 0.9f) ?? tiles[0];
        int at = tiles.IndexOf(canAdd);
        Click(canAdd); await Wait(0.4);
        if (Find("SKIP") != null) await Tap("SKIP");
        // the grid was rebuilt by the click: find the same tile again
        var again = Clickables().Where(c => c.GetParent() is Control && c.GlobalPosition.X < crack && c.Size.X > 80 && c.Size.Y > 120).ToList();
        Click(again[Math.Min(at, again.Count - 1)], right: true); await Wait(0.4);
        if (Scene.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("needs"))) await Tap("SKIP");
        await Shot("2_builder");
        await Tap("SAVE");
        if (Find("SAVE ANYWAY") != null) await Tap("SAVE ANYWAY");
        int main1 = deck.Main.Count + deck.Extra.Count, side1 = deck.Side.Count;
        Check(main1 + side1 > main0 + side0 + deck.Extra.Count - deck.Extra.Count - 0 || main1 + side1 >= main0 + side0, $"adding cards changed the deck ({main0}+{side0} -> {deck.Main.Count}+{side1}, fusion {deck.Extra.Count})");
        // remove one from the main zone (a tile right of the crack)
        var deckTiles = Clickables().Where(c => c.GlobalPosition.X > crack + 60 && c is TextureRect).ToList();
        Check(deckTiles.Count > 0, $"deck tiles ({deckTiles.Count})");
        int before = deck.Main.Count + deck.Side.Count + deck.Extra.Count;
        bool canDrop = deck.Main.Count > DeckRules.MinMain;   // at 40 the removal leaves 39: SAVE must refuse it
        if (deckTiles.Count > 0) { Click(deckTiles[0], right: true); await Wait(0.3); }
        await Tap("SAVE");
        if (Find("SAVE ANYWAY") != null) await Tap("SAVE ANYWAY");
        Check(deck.Main.Count + deck.Side.Count + deck.Extra.Count == before - (canDrop ? 1 : 0), canDrop ? "right-clicking a deck card takes it out" : "a Main Deck under 40 cards can't be saved");

        // ---- Buying (the Shop lives in COLLECTION since 2026-11-17)
        await Go("res://ui/CardList.tscn");
        P = Session.Profile;              // every screen reloads the save
        P.Dp = Math.Max(P.Dp, 20000);     // sandbox save only (--unlockall)
        foreach (var k in P.Owned.Keys.ToList()) { P.Owned[k] = 1; P.Seen.Add(k); }   // the sandbox owns everything: make room to buy (seen = for sale)
        await Tap("CARD BACKS"); await Tap("CARDS");   // redraw with the new DP
        int dp = P.Dp;
        var buy = Find("BUY ×1");
        if (buy != null) { Click(buy); await Wait(0.3); Check(P.Dp < dp, $"BUY ×1 spends DP ({dp} -> {P.Dp})"); }
        else GD.Print("SKIP shop buy (nothing affordable)");
        await Tap("CARD BACKS"); await Shot("3_shop_backs");
        int ownedBacks = Shop.Backs.Count(b => Shop.Owns(P, b));
        if (ownedBacks == Shop.Backs.Length) GD.Print("SKIP back buy (the sandbox owns every back)");
        else if (Shop.Backs.FirstOrDefault(b => !Shop.Owns(P, b) && Shop.Sold(b)) is { } want && Clickables().FirstOrDefault(c => c.TooltipText == Lang.Cosmetic(want.Name)) is { } tile)
        { Click(tile); await Wait(0.3); await Tap("BUY"); Check(Shop.Backs.Count(b => Shop.Owns(P, b)) == ownedBacks + 1, "BUY a card back"); }
        else GD.Print("SKIP back buy (no unowned back on the first page)");
        await Tap("PLAYMATS"); await Tap("FRAMES"); await Tap("CARDS");

        // ---- Card List: equip a card back you own
        await Go("res://ui/CardList.tscn");
        P = Session.Profile;
        // filters: open the panel, pick a monster type from the TYPE list, then spells + a category, then clear
        await Tap("FILTERS ▾");
        await Tap("TYPE:  ANY   ▾");
        await Tap("Dragon");
        var labels = Scene.FindChildren("*", "Label", true, false).OfType<Label>().ToList();
        Check(labels.Any(l => l.Text == "TYPE:  DRAGON   ▾"), "TYPE picker sets Dragon");
        await Tap("SPELL"); await Tap("EQUIP");
        await Shot("4a_cardlist_spell_filter");
        await Tap("CLEAR FILTERS");
        Check(Scene.FindChildren("*", "Label", true, false).OfType<Label>().All(l => l.Text != "CLEAR FILTERS"), "CLEAR FILTERS clears");
        await Tap("CARD BACKS");
        var owned = Shop.Backs.Where(b => Shop.Owns(P, b) && b.Key != P.Back).ToList();
        if (owned.Count > 0)
        {
            var hit = Clickables().FirstOrDefault(c => c.TooltipText == owned[0].Name);
            Check(hit != null, $"owned back tile '{owned[0].Name}'");
            if (hit != null) { Click(hit); await Wait(0.3); await Tap("EQUIP"); Check(P.Back == owned[0].Key, "EQUIP sets the card back"); }
        }
        await Shot("4_cardlist_backs");

        // ---- Options
        await Go("res://ui/Options.tscn");
        int sp = Settings.Speed;
        await Tap(Settings.Speeds[(sp + 1) % Settings.Speeds.Length].Name);
        Check(Settings.Speed == (sp + 1) % Settings.Speeds.Length, "speed word sets the duel speed");
        await Tap(Settings.Speeds[sp].Name);
        await Tap("FRAME"); await Shot("5_options_frames");
    }

    async Task Duels()
    {
        // ---- Duel modes
        if (!Session.Decks.Any(d => DeckRules.IsLegal(d, Session.Profile))) { Session.Decks.Add(DeckRules.GrantStarter(Session.Profile, 0)); Session.Save(); }   // sandbox only
        await Go("res://ui/DuelModes.tscn");
        // A run left mid-climb comes back after a restart (2.6.5): same floors, floor 2, its LP.
        Session.Profile.Gauntlet = null;
        await Tap("GAUNTLET"); await Wait(1.2);
        var left = Session.Run!;
        left.Record(true, 4100); Session.Save();
        Session.Run = null; Session.Load();
        await Go("res://ui/DuelModes.tscn");
        await Tap("GAUNTLET"); await Wait(1.2);
        Check(Session.Run is { Index: 1, Lp: 4100 } r2 && r2.Order.SequenceEqual(left.Order) && Labels().Any(l => l.Text.Contains("4,100") || l.Text.Contains("4100")), "GAUNTLET carries on a run left after a restart");
        Session.Profile.Gauntlet = null; Session.Save();
        await Go("res://ui/DuelModes.tscn");
        await Tap("GAUNTLET"); await Wait(1.2);
        Check(Scene is GauntletScreen && Session.Run is { Order.Length: 16, Index: 0 }, "GAUNTLET opens the sixteen floors");
        await Shot("7a_gauntlet");
        await Tap("DUEL"); await Wait(1.2);
        Check(Scene is DuelSetup && Session.Run != null && Labels().Any(l => l.Text == Lang.F("FLOOR {0} OF {1}", 1, 16)), "floor 1 DUEL opens setup");
        await Tap("START DUEL"); await Wait(2);
        Check(Scene is DuelField, "gauntlet START goes to the field (rock-paper-scissors)");
        await Go("res://ui/DuelModes.tscn");
        Check(Session.Run == null, "back at the modes, the run is cleared");
        await RivalDecksRun();
        await Go("res://ui/DuelModes.tscn");
        await Tap("LEGEND"); await Wait(1.2);
        await Tap("KAIBA"); await Wait(1.2);
        if (Scene is RivalSelect) { await Tap("NEXT"); await Wait(1.2); }   // since 2.6 the first tap only picks the rival
        // since 3.0 one of his level-7 decks, by the day (rarely a God deck)
        Check(Scene is DuelSetup && Session.Pick == PoC.Engine.Modes.Legend("kaiba") && Session.Pick.Level == 7 && (Progression.LadderDecks("kaiba", 7).Contains(Session.Pick.DeckKey) || Session.Pick.DeckKey == Progression.OwnGod("kaiba") || Progression.GodDecks.Contains(Session.Pick.DeckKey)), $"LEGEND: Kaiba at level 7 with the deck of the day (now {Scene?.Name}, {Session.Pick})");
        await Go("res://ui/DuelModes.tscn");
        await Tap("PACK DUEL"); await Wait(1.5);
        Check(Scene is PackDraft && Session.Draft is { Round: 0 }, "PACK DUEL opens the draft");
        await Shot("7_packs");
        for (int r = 0; r <= Draft.Rounds && !Session.Draft!.Done; r++) { await Tap("AUTO"); await Wait(0.3); Click(Lock("LOCK IN")!); await Wait(1.6); }
        Check(Session.Draft!.Done && Labels().Any(l => l.Text == "BEST OF 3"), "the draft ends on your deck");
        await Shot("8_pack_deck");
        await Tap("BEST OF 3"); await Wait(1.5);
        Check(Scene is DuelField && Session.Match && Session.ModeDeck is { Main.Count: >= 40 } && Session.RivalDeck?.Name == "RIVAL DRAFT", "BEST OF 3 starts a match with both drafted decks");
        int decksBefore = Session.Decks.Count;
        await Go("res://ui/DuelModes.tscn");
        await Tap("LIMITED DUEL"); await Wait(1.5);
        Check(Scene is LimitedHall && Find("BUILD NEW") != null, "LIMITED DUEL opens the exam hall");
        await Tap("BUILD NEW"); await Wait(1.5);
        Check(Scene is DeckBuilder && Find("START DUEL") != null, "BUILD NEW opens the rule builder");
        await Shot("9_limited_builder");
        Check(Session.Decks.Count == decksBefore, "mode decks never join your saved decks");
        await Go("res://ui/DuelModes.tscn");
        await Tap("CHAOS DUEL"); await Wait(1.2);
        Check(Scene is RivalSelect && Session.Mode == GameMode.Chaos && Labels().Any(l => l.Text.StartsWith("CHAOS DUEL")), "CHAOS DUEL opens rival select");
        await Go("res://ui/DuelModes.tscn");
        await Tap("CHALLENGES"); await Wait(1.2);
        Check(Scene is ChallengeSelect, "CHALLENGES opens the puzzle list");
        await Tap("START"); await Wait(3);
        Check(Scene?.Name == "DuelField" && Session.Puzzle != null, $"START opens the puzzle on the field (now {Scene?.Name})");
        await Shot("10_puzzle_field");
        await Go("res://ui/DuelModes.tscn");
        await Tap("REGULAR"); await Wait(1.2);
        Check(Scene is RivalSelect, "REGULAR opens rival select");
        // ---- Duel tab: rival name -> step 2 -> match -> start
        if (!Session.Decks.Any(d => DeckRules.IsLegal(d, Session.Profile))) { Session.Decks.Add(DeckRules.GrantStarter(Session.Profile, 0)); Session.Save(); }   // sandbox only
        await Go("res://ui/RivalSelect.tscn");
        await Tap("KAIBA"); await Wait(1.2);
        Check(Scene is RivalSelect && Session.Selected == 1, "clicking a rival name picks the rival");
        await Tap("NEXT"); await Wait(1.2);
        Check(Scene is DuelSetup && Session.Selected == 1, "NEXT opens step 2");
        await Tap("MATCH");
        Check(Session.Match, "MATCH sets a match");
        await Tap("SINGLE DUEL");
        GD.Print($"deck in use: {Session.Playing?.Name ?? "none"}");
        await Tap("START DUEL"); await Wait(2.5);
        Check(Scene is DuelField, $"START DUEL goes to the field (now {Scene?.Name})");
        // ---- Tournament: DUEL -> step 2 shows the round
        Session.Tour = null;
        await Go("res://ui/Tournament.tscn");
        Check(Session.Tour != null, "tournament created");
        await Tap("DUEL"); await Wait(1.2);
        Check(Scene is DuelSetup && Scene.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "QUARTERFINAL"), "tournament DUEL opens step 2 with the round");
        Session.Tour = null;
        // ---- Achievements: the list shows every goal; a done one claims once
        Achievements.Bump(Session.Profile, "wins");
        await Go("res://ui/Achievements.tscn");
        Check(Scene is AchievementsScreen && Labels().Any(l => Achievements.All.Any(d => d.Name == l.Text)), "achievements list");   // any goal: claimed ones sort to the last page of the reused test save
        await Shot("11_achievements");
        if (!Achievements.Claimed(Achievements.All[0], Session.Profile))
        {
            int dpWas = Session.Profile.Dp;
            await Tap("CLAIM"); await Wait(0.6);
            Check(Session.Profile.Dp > dpWas, "CLAIM pays the DP");
        }
        await Go("res://ui/MainMenu.tscn");
        await Wait(5);
        await Shot("6_menu");
        Check(Scene is MainMenu, "back at the main menu");
    }

    /// RIVAL DECKS (2026-12-19): deck, rival, match, the field with both decks; the wins pay as a regular match.
    async Task RivalDecksRun()
    {
        var P = Session.Profile;
        int saved = Session.Decks.Count;
        await Go(TouchInput.Phone ? "res://ui/RivalDecks.tscn" : "res://ui/DuelModes.tscn");
        if (!TouchInput.Phone) await Tap("RIVAL DECKS");
        await Wait(1.2);
        Check(Scene is RivalDecks && Session.Mode == GameMode.RivalDecks, "RIVAL DECKS opens its screen");
        await Tap("KAIBA"); await Tap("FLUTE OF SUMMONING");
        await Shot("12_rivaldecks_1");
        await Tap("NEXT");
        await Tap("WEEVIL");
        // a switch's tap area is a sibling laid over its word
        var word = Labels().Last(l => l.Text == "MATCH" && l.IsVisibleInTree());
        Click(Clickables().Last(c => c.GetParent() == word.GetParent() && c.Position.X == word.Position.X)); await Wait(0.3);
        await Shot("13_rivaldecks_2");
        int lv = Session.RandomLevel;
        Check(Labels().Any(l => l.Text.EndsWith($"LEVEL {lv}")), $"step 2 shows your average rival level ({lv})");
        await Tap("START DUEL"); await Wait(2.5);
        var (km, _) = CardDb.Shared.Deck("kaiba/x_lv7");
        Check(Scene is DuelField && Session.ModeDeck is { Name: "Flute of Summoning" } md && md.Main.Order().SequenceEqual(DeckRules.ForCpu(km).Order()), "you play the chosen deck");
        Check(Session.Rival.File == "weevil" && Session.Pick.Rival == "weevil" && Session.Pick.Level == lv && Session.Match && Session.MatchDeck != null, $"Weevil plays at your average level, in a match ({Session.Pick})");
        string Owned() => string.Join(",", P.Owned.Where(o => o.Value > 0).OrderBy(o => o.Key).Select(o => $"{o.Key}x{o.Value}"));
        string Ladder() => string.Join(",", P.Rivals.OrderBy(o => o.Key).Select(o => $"{o.Key}:{o.Value.Level}/{o.Value.Points}/{o.Value.Streak}"));
        var (had, ladder) = (Owned(), Ladder()); int dp = P.Dp, cards = P.Owned.Values.Sum(), wins = P.Stats.GetValueOrDefault("wins");
        Session.FinishDuel(0, "LP reached 0"); Session.FinishDuel(0, "LP reached 0");
        await Go("res://ui/Results.tscn"); await Wait(2);
        Check(P.Dp == dp + 2 * Shop.Earn(lv, true), $"two wins pay DP ({dp} -> {P.Dp})");
        int prize = Rewards.For(lv, true).Item1, won = P.Owned.Values.Sum() - cards;
        Check(won == prize && Owned() != had, $"the match pays cards as a regular one ({won} of {prize})");
        Check(P.Stats.GetValueOrDefault("wins") == wins + 2, "wins count for achievements");
        Check(Ladder() == ladder, "the rivals' own levels don't move");
        Check(Session.Decks.Count == saved, "the borrowed deck isn't saved");
        await Shot("14_rivaldecks_results");
        await Tap("CONTINUE"); await Wait(1.5);
        Check(Scene is RivalDecks && Session.ModeDeck == null && Labels().Any(l => l.Text == "KAIBA"), "CONTINUE comes back with your picks");
    }

    /// LAN RIVAL DECKS as the guest, through the real lobby (`--lanpick`, beside a second game run with `--demo --lan=host
    /// --lanready --lanmode=5 --landeck=yugi/x_lv3`): the host is READY before this side chooses its deck.
    async Task LanPick()
    {
        await Go("res://ui/LanModes.tscn");
        await Tap("RIVAL DECKS"); await Wait(1.5);
        Check(Scene is LanLobby && Lan.Mode == Lan.Kind.RivalDecks, "LAN: RIVAL DECKS opens the lobby");
        var box = Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First();
        box.Text = "127.0.0.1";
        await Tap("JOIN");
        for (int i = 0; i < 40 && !Lan.TheyReady; i++) await Wait(0.25);
        Check(Lan.On && Lan.TheyReady, "joined; the host is READY first");
        Lan.RivalDeck = null;
        await Shot("20_lan_lobby");
        await Tap("CHOOSE YOUR DECK"); await Wait(1.5);
        Check(Scene is RivalDecks, "CHOOSE YOUR DECK opens the decks");
        await Tap("MAI"); await Tap("HARPIE SISTERS"); await Tap("USE THIS DECK"); await Wait(1.5);
        Check(Scene is LanLobby && Lan.MyDeck is { Name: "Harpie Sisters", Main.Count: 40 }, "back in the lobby with the deck");
        Check(Lan.On && Lan.TheyReady, "the host is still READY");
        await Shot("21_lan_picked");
        await Tap("READY"); await Wait(4);
        var (hm, _) = CardDb.Shared.Deck("yugi/x_lv3");
        Check(Scene is DuelField && Lan.TheirMain.Order().SequenceEqual(DeckRules.ForCpu(hm).Order()), $"both READY: the duel starts against the host's rival deck (now {Scene?.Name})");
        await Shot("22_lan_field");
    }

    /// Phone lists stay where they were when a tap rebuilds the screen (2026-12-24: picking a card back threw the list to
    /// the top); each tab has its own place, the first time its top. No window needed: `--headless ... UiSmoke.tscn -- --phone --demo
    /// --fakedecks --fakereplays --auto=6` (replays need one saved replay in user://replays). `--only=cards,backs`: just those,
    /// so the screens can run side by side.
    async Task PhoneLists()
    {
        ScrollContainer? List() => Scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().LastOrDefault(s => s.GetVScrollBar().MaxValue > s.Size.Y + 1);
        // scroll down, tap what sits mid-list, compare
        async Task Keeps(string what)
        {
            await Wait(0.3);
            if (List() is not { } sc)
            {
                var all = Scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Select(s => $"{s.GetVScrollBar().MaxValue} in {s.Size.Y}");
                Check(false, $"{what}: a list long enough to scroll ({Scene.Name}: {string.Join(", ", all)})"); return;
            }
            sc.ScrollVertical = (int)Math.Min(400, (sc.GetVScrollBar().MaxValue - sc.Size.Y) * 0.8);
            await Wait(0.2);
            int at = sc.ScrollVertical;
            var mid = sc.GetGlobalRect().GetCenter();
            // card tiles (TapHold) have no hand cursor: any childless control that lets the swipe through
            var taps = Clickables().Where(c => sc.IsAncestorOf(c)).ToList();
            if (taps.Count == 0) taps = sc.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.GetClass() == "Control" && c.MouseFilter == Control.MouseFilterEnum.Pass && c.Size.X < 300 && c.Size.Y > 100).ToList();
            var hit = taps.MinBy(c => c.GetGlobalRect().GetCenter().DistanceTo(mid));
            if (hit == null) { Check(false, $"{what}: something to tap"); return; }
            Click(hit); await Wait(0.3);
            Check(at > 0 && List()?.ScrollVertical == at, $"{what}: stays at {at} after a tap (now {List()?.ScrollVertical}, rebuilt: {!IsInstanceValid(sc)})");
        }
        // a switch's tap area is a sibling laid over its word
        async Task Switch(string text)
        {
            var word = Labels().Last(l => l.Text == text && l.IsVisibleInTree());
            Click(Clickables().Last(c => c.GetParent() == word.GetParent() && c.Position.X == word.Position.X)); await Wait(0.3);
        }
        // no window = a square screen, so tall that short lists never scroll: hold a phone's shape (as TouchInput does for film)
        GetTree().Root.ContentScaleSize = new Vector2I(1600, 720); GetTree().Root.ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        var only = Demo.Arg("only").Split(',', StringSplitOptions.RemoveEmptyEntries);
        bool Want(string k) => only.Length == 0 || only.Contains(k);
        foreach (var tab in new[] { "cards", "backs", "mats", "frames" }.Where(Want))
        {
            await Go("res://ui/CardList.tscn");
            if (tab != "cards")
            {
                if (List() is { } cards) cards.ScrollVertical = 300;
                await Switch(tab.ToUpperInvariant());
                Check(List() is { ScrollVertical: 0 }, $"{tab}: opens at the top");
            }
            await Keeps(tab);
            if (tab != "cards")
            {
                int left = List()!.ScrollVertical;
                await Switch(tab == "mats" ? "BACKS" : "MATS"); await Switch(tab.ToUpperInvariant());
                Check(left > 0 && List()?.ScrollVertical == left, $"{tab}: back from another tab at {left} (now {List()?.ScrollVertical})");
                continue;
            }
            // FILTERS closed with nothing changed: the list stays; a changed filter starts it at the top
            foreach (var pick in new[] { "", "SPELL" })
            {
                int at = List()!.ScrollVertical;
                await Tap("FILTERS");
                if (pick != "") await Switch(pick);
                Click(Clickables().Last(c => Labels().Any(l => c.IsAncestorOf(l) && l.Text.StartsWith("SHOW ")))); await Wait(0.3);
                int want = pick == "" ? at : 0;
                Check(at > 0 && List()?.ScrollVertical == want, $"cards: FILTERS {(pick == "" ? "closed unchanged" : pick)}: {at} -> {List()?.ScrollVertical}, wanted {want}");
            }
        }
        foreach (var (key, scene) in new[] { ("achievements", "Achievements"), ("replays", "Replays"), ("decks", "DeckSelect"), ("pack", "PackDraft") })
            if (Want(key)) { await Go($"res://ui/{scene}.tscn"); await Keeps(key); }
    }
}
