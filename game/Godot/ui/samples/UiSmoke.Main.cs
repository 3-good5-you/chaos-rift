using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--mainmenu [--part=speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA, it writes the test save
/// there): the MAIN MENU with real presses and keys through the viewport: every entry there and back, the profile, the cup by RECORDS, the update,
/// download and sync questions, the phone's quit question, the starter pick, the intro (nothing can be pressed during it, it ends in the menu's own
/// places) and a second visit without it; many pairs of cards; its pictures are let go. `speed`: what opening it and moving through it cost.
public partial class UiSmoke
{
    static List<string> Skies() => new[] { "sky.webp", "sky_cup.webp" }.Where(f => ResourceLoader.HasCached("res://assets/regular/" + f)).ToList();
    /// The openings of the rift you see now, without their glow.
    List<Rect2> Openings() => Scene.FindChildren("*", "ColorRect", true, false).OfType<ColorRect>().Where(c => c.IsVisibleInTree() && !c.IsQueuedForDeletion() && c.Material is ShaderMaterial m && m.Shader.Code.Contains("uniform float open") && (float)m.GetShaderParameter("open") > 0.5f).Select(c => c.GetGlobalRect().GrowIndividual(-55, -60, -55, -60)).ToList();

    async Task MainRun()
    {
        Shape(); await Go("res://ui/Options.tscn"); await Wait(1); Lan.Close(); Session.ClearMode();
        bool ph = TouchInput.Phone; var view = GetViewport().GetVisibleRect().Size; var p = Session.Profile; GD.Print($"screen {view}, {Lang.Code}"); Settings.PlayerName = "Seto Kaiba the"; p.Dp = 1234567;
        if (Demo.Arg("part") == "speed") { await MainSpeed(); return; }
        if (Demo.Arg("part") == "news") { await NewsRun(); return; }
        void Prize(bool ready) { Achievements.Bump(p, "wins"); foreach (var a in Achievements.All) if (ready) p.Claimed.Remove(a.Id); else p.Claimed.Add(a.Id); }
        async Task Key_(Key k) { GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = k }, true); GetViewport().PushInput(new InputEventKey { Pressed = false, Keycode = k }, true); await Wait(0.35); }
        async Task Menu() { await Go("res://ui/MainMenu.tscn"); await Wait(1.2); }
        string On() { var o = Openings(); return o.Count != 1 ? $"{o.Count} openings" : Labels().Where(l => l.IsVisibleInTree() && l.Material is ShaderMaterial).OrderBy(l => l.GetGlobalRect().GetCenter().DistanceTo(o[0].GetCenter())).First().Text; }
        var said = new[] { "DUEL", "DECKS", "COLLECTION", "RECORDS", "OPTIONS", "QUIT" }.Take(ph ? 5 : 6).ToArray();
        Vector2 Spot(string w) => Labels().First(l => l.Text == w).GetGlobalRect().GetCenter();
        void Looks(string what, int least) { Texts(what, least); if (ph) foreach (var c in Clickables().Where(c => c.Size.Y < 83.9f)) Check(false, $"{what}: a button only {c.Size.Y:0} high"); }

        // the intro: the first visit, nothing can be pressed until it is over
        Prize(true); typeof(MainMenu).GetField("introPlayed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.SetValue(null, false);
        GetTree().ChangeSceneToFile("res://ui/MainMenu.tscn"); await Wait(0.8); var first = Scene;
        foreach (var w in said) await Press(Spot(w)); await Key_(Key.Down); await Key_(Key.Enter); Check(Scene == first && !Transition.Busy && Openings().Count == 0, "the intro takes no press and no key");
        await Until(() => Openings().Count == 1); await Wait(0.8); var logo = (TextureRect)Get(Scene, "logoPic")!; var home = (Rect2)Get(Scene, "logoHome")!;
        Check(logo.GetRect().Position.DistanceTo(home.Position) < 0.6f && Math.Abs(logo.Size.X - home.Size.X) < 0.6f && ((Control)Scene).Position == Vector2.Zero, $"the logo lands in its corner ({logo.GetRect()} in {home})"); var m = (ShaderMaterial)Get(Scene, "bg")!;
        Check(new[] { "draw", "reveal", "smoke" }.All(k => (float)m.GetShaderParameter(k) == 1) && (float)m.GetShaderParameter("burst") == 0, "the rift is through and the light is in"); Check(On() == "DUEL", $"DUEL is picked ({On()})"); await Shot("mm_after_intro" + StageTail);
        await Go("res://ui/Options.tscn"); Check(Skies().Count == 0, $"its pictures are let go ({string.Join(" ", Skies())})"); GetTree().ChangeSceneToFile("res://ui/MainMenu.tscn"); await Wait(1.3); Check(On() == "DUEL", "a second visit has no intro");

        // every entry with a press, by keys, and back
        Looks("the menu", said.Length + 2); if (!ph) Taps("the menu", 0.58f, 0.44f, c => c is Label); await Shot("mm_menu" + StageTail);
        Check(Labels().Any(l => l.Text == "SETO KAIBA THE") && Labels().Any(l => l.Text == Lang.F("{0:N0} DP", 1234567)), "your name and DP");
        foreach (var (w, ok) in new (string, Func<bool>)[] { ("DUEL", () => Scene is DuelModes), ("DECKS", () => Scene is DeckSelect), ("COLLECTION", () => Scene is CardList), ("RECORDS", () => Scene is AchievementsScreen), ("OPTIONS", () => Scene is OptionsScreen) })
        {
            await Menu(); await Press(Spot(w)); await Until(ok); Check(ok(), $"{w} opens"); await Wait(1); Call("OnBack"); await Until(() => Scene is MainMenu); await Wait(1.2); Check(Scene is MainMenu && On() == "DUEL", $"and back from {w}");
        }
        for (int i = 1; i <= said.Length; i++) { await Key_(Key.Down); Check(On() == said[i % said.Length], $"down: {said[i % said.Length]} ({On()})"); }
        await Key_(Key.Up); Check(On() == said[^1], $"up goes round to {said[^1]}"); while (On() != "DECKS") await Key_(Key.Up); await Key_(Key.Enter); await Until(() => Scene is DeckSelect); Check(Scene is DeckSelect, "Enter opens the picked one");
        await Menu(); if (!ph) foreach (var w in said) { Move(Spot(w)); await Wait(0.4); Check(On() == w, $"the mouse on {w} opens the rift there ({On()})"); await Shot($"mm_{w.ToLowerInvariant()}" + StageTail); }
        if (ph) { var bands = Clickables().Where(c => c.Size.X > 500).ToList(); Check(bands.Count == 5 && bands.All(b => b.Size.Y >= 84), "five rows, each a thumb high"); await Press(bands[1].GetGlobalRect().GetCenter() - new Vector2(280, 0)); await Until(() => Scene is DeckSelect); Check(Scene is DeckSelect, "a tap beside the word counts"); await Menu(); }
        await Press(Clickables().Last(c => c.Name == "You").GetGlobalRect().GetCenter()); await Until(() => Scene is OptionsScreen); Check(Scene is OptionsScreen, "the profile opens OPTIONS");

        // a prize waits, or none
        await Menu(); Control? Cup() => Scene.FindChild("RecordsCup", true, false) as Control; ((MenuBase)Scene).SetFocus(3); await Wait(0.6); Check(Cup() != null && Cup()!.GetGlobalRect().Position.X > Openings()[0].End.X - 2 && On() == "RECORDS", "the cup stands clear of the open RECORDS"); await Shot("mm_records_cup" + StageTail);
        Prize(false); await Menu(); Check(Cup() == null, "nothing to claim: no cup");
        // cards of every shape and colour: always clear of the words and inside the screen
        for (int i = 0; i < 6; i++)
        {
            await Menu(); var two = ((List<Control>)Get(Scene, "pair")!).Select(c => { var r = c.GetGlobalRect(); return new Rect2(c.GlobalPosition, c.Size); }).ToList(); Check(two.Count == 2, "two cards"); if (i > 0) continue;
            foreach (int k in Enumerable.Range(0, said.Length)) { ((MenuBase)Scene).SetFocus(k); await Wait(0.4); var o = Openings()[0]; foreach (var c in (List<Control>)Get(Scene, "pair")!) { var r = c.GetTransform() * new Rect2(Vector2.Zero, c.Size); Check(!r.Grow(-6).Intersects(o) && r.Position.X >= 0 && r.End.X <= view.X && r.End.Y <= view.Y + 1, $"{said[k]}: its opening is clear of the cards ({o} | {r})"); } }
        }

        // an update is out
        bool Hidden() => said.All(w => Labels().Where(l => l.Text == w).All(l => !l.IsVisibleInTree())); var here = Scene;
        Do(Scene, "AskUpdate", "9.9.9"); await Wait(0.6); Check(Sheet() && Hidden() && Openings().Count == 1, "a question: the words step aside"); Looks("update found", 3); await Shot("mm_update" + StageTail);
        await Key_(Key.Down); foreach (float y in new[] { 0.36f, 0.6f, 0.75f }) await Press(new Vector2(view.X * 0.5f, view.Y * 0.05f)); Check(Scene == here && Sheet(), "nothing under it takes a press"); await Press(At("LATER")); await Wait(0.3); Check(!Sheet() && !Hidden() && Scene == here && Openings().Count == 1, "LATER: the menu is back");
        Do(Scene, "AskUpdate", "9.9.9"); await Wait(0.5); await Key_(Key.Right); await Key_(Key.Right); await Key_(Key.Enter); await Wait(0.3); Check(!Sheet() && !Hidden(), "the same by keys"); Do(Scene, "AskUpdate", "9.9.9"); await Wait(0.5); await Key_(Key.Escape); await Wait(0.3); Check(!Sheet() && Scene == here, "and by Esc / Back");
        // it loads: the words count, the crack fills
        Do(Scene, "Loading_", "9.9.9"); await Wait(0.5); Check(Sheet() && (bool)Get(Scene, "toastKeep")!, "the download stays up"); Do(Scene, "Loaded", Lang.F("Downloading the update...  {0} / {1} MB", 160, 640)); await Wait(0.1); var crack = Get(Scene, "crack")!; float Full() => (float)crack.GetType().GetProperty("At")!.GetValue(crack)!; Check(Math.Abs(Full() - 0.25f) < 0.01f && Labels().Any(l => l.Text.Contains("160 / 640")), "160 of 640 MB: a quarter gold"); Looks("downloading", 1); await Shot("mm_download" + StageTail);
        Do(Scene, "Loaded", "Installing: the game restarts when it is done."); await Wait(0.1); Check(!((Control)crack).Visible, "installing: no crack");
        if (ph)
        {
            Do(Scene, "Loaded", Lang.F("Downloading the update...  {0} / {1} MB", 320, 640)); Call("OnBack"); await Wait(0.6); Check(Find("STAY") != null && Find("QUIT") != null, "Back over the download asks"); Looks("quit over the download", 3); Do(Scene, "Loaded", Lang.F("Downloading the update...  {0} / {1} MB", 480, 640)); Check(Labels().Any(l => l.IsVisibleInTree() && Lang.Tr(l.Text) == Lang.Tr("Leave Chaos Rift?")), "the count doesn't write into the question");
            await Press(At("STAY")); await Wait(0.6); crack = Get(Scene, "crack")!; Check(Sheet() && Math.Abs(Full() - 0.75f) < 0.01f, "STAY: the download again, where it is by now");
        }
        Do(Scene, "CloseToast"); await Wait(0.4); Check(!Sheet() && !Hidden(), "closed");
        // both PCs played
        int took = 0, kept = 0; void Ask() => Do(Scene, "AskSync", "Seto Kaiba the: 1,234,567 DP, 10,107 cards, 24 decks.", "Seto Kaiba the: 1,134,567 DP, 9,107 cards, 23 decks.", () => { took++; Do(Scene, "CloseToast"); }, () => { kept++; Do(Scene, "CloseToast"); });
        Ask(); await Wait(0.6); Looks("sync question", 7); await Shot("mm_sync" + StageTail); var b1 = Find("USE FOLDER SAVE")!.GetGlobalRect(); var b2 = Find("KEEP THIS PC'S")!.GetGlobalRect(); Check(!b1.Intersects(b2) && b1.End.X < view.X / 2 && b2.Position.X > view.X / 2, $"its two buttons stand apart ({b1} {b2})");
        await Key_(Key.Escape); Check(Sheet() && took + kept == 0, "Esc doesn't decide it"); if (ph) { Check(Find("STAY") != null, "Back asks to leave"); await Press(At("STAY")); await Wait(0.6); }
        await Press(At("USE FOLDER SAVE")); await Wait(0.4); Check(took == 1 && kept == 0 && !Sheet(), "USE FOLDER SAVE"); Ask(); await Wait(0.5); await Press(At("KEEP THIS PC'S")); await Wait(0.4); Check(took == 1 && kept == 1 && !Sheet(), "KEEP THIS PC'S");
        // the real way: a folder save this PC hasn't seen, both played; then one that can't be read, then one that was taken
        string dir = ProjectSettings.GlobalizePath("user://menu_sync"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); var state = Session.Current; int dp = p.Dp; p.Dp = 777; string other = SaveData.ToJson(Session.Current); p.Dp = dp;
        SaveSync.AtStart = new SaveSync.Offer(SaveData.FromJson(other), DateTime.Now, true, "x"); Do(Scene, "SyncNews"); await Wait(0.6); Check(Sheet() && Labels().Any(l => l.Text.Contains("777")) && SaveSync.AtStart == null, "both played: it names both saves"); Do(Scene, "CloseToast"); await Wait(0.4);
        SaveSync.AtStart = new SaveSync.Offer(null, DateTime.Now, true, "x"); Do(Scene, "SyncNews"); await Wait(0.6); Looks("unreadable save", 2); await Press(At("OK")); await Wait(0.4); Check(!Sheet(), "a folder save it can't load: OK"); SaveSync.Took = true; Do(Scene, "SyncNews"); await Wait(0.6); Looks("newer progress", 1); Check(Sheet(), "newer progress was loaded: it says so"); await Wait(2.4); Check(!Sheet() && !Hidden(), "and goes by itself");
        if (ph) { Call("OnBack"); await Wait(0.6); Looks("quit question", 3); await Shot("mm_quit" + StageTail); await Press(At("STAY")); await Wait(0.4); Check(!Sheet() && Scene == here, "STAY"); Call("OnBack"); await Wait(0.5); Call("OnBack"); await Wait(0.5); Check(!Sheet(), "Back twice: still here"); }
        else { Call("OnBack"); await Wait(0.3); Check(!Sheet(), "Esc alone does nothing on the PC"); }

        // the first start: four decks
        var owned = p.Owned.ToDictionary(x => x.Key, x => x.Value); var decks = Session.Decks.ToList(); var playing = Session.Playing;
        foreach (int k in new[] { 1, 3 })
        {
            p.Owned.Clear(); p.Starters.Clear(); Session.Decks.Clear(); await Go("res://ui/MainMenu.tscn"); await Wait(k == 1 ? 1.6 : 0.4);
            if (k == 3) { await Press(Spot("DECKS")); await Wait(0.8); }   // an entry pressed first asks for the deck too
            var names = DeckRules.Starters.Select(s => s.Name.ToUpperInvariant()).ToArray(); Check(Scene is MainMenu && names.All(n => Find(n) != null || Labels().Any(l => l.Text == n && l.IsVisibleInTree())) && Hidden(), "four starters on the open sky"); await Wait(0.4); Looks("starter pick", 5); Vector2 Deck_(int i) { var l = Labels().First(l => l.Text == names[i]); return l.GetGlobalRect().GetCenter() - new Vector2(0, view.Y * 0.25f); }
            var other_ = Deck_(0);
            if (ph)
            {
                await Press(Deck_(0)); await Wait(0.3); Check(p.Owned.Count == 0 && Find("TAKE THIS DECK") != null && Openings().Count == 1, "a tap only picks"); await Press(Deck_(k)); await Wait(0.4); Looks("starter picked", 6); await Shot("mm_starter" + StageTail); Check(p.Owned.Count == 0 && On() == names[k], $"another tap picks another ({On()})"); await Press(k == 1 ? At("TAKE THIS DECK") : Deck_(k));
            }
            else { Move(Deck_(k)); await Wait(0.5); Check(On() == names[k], $"the mouse lights {names[k]} ({On()})"); await Shot("mm_starter" + StageTail); if (k == 1) await Press(Deck_(k)); else { for (int i = 0; i <= k; i++) await Key_(Key.Right); await Key_(Key.Enter); } }
            await Press(other_); await Wait(0.9); Check(Session.Decks.Count == 1 && Session.Playing == Session.Decks[0] && Session.Decks[0].Name == DeckRules.Starters[k].Name && p.Starters.Count == 1, $"{DeckRules.Starters[k].Name} is yours, only that one ({string.Join(", ", Session.Decks.Select(d => d.Name))})"); Check(!Hidden() && Scene.FindChildren("Starter", "Control", true, false).Count == 0, "and the menu is back"); await Press(Spot("DECKS")); await Until(() => Scene is DeckSelect); Check(Scene is DeckSelect, "it works on");
        }
        p.Owned.Clear(); foreach (var (a, b) in owned) p.Owned[a] = b; Session.Decks.Clear(); Session.Decks.AddRange(decks); Session.Playing = playing;
        // none of it during a duel
        await Menu(); Check(Skies().Count >= 1, "the sky is in memory here"); await Go("res://ui/field/DuelField.tscn"); await Wait(2); Check(Skies().Count == 0, $"none of its pictures during a duel ({string.Join(" ", Skies())})");
    }

    /// `--part=news`: WHAT'S NEW opens once by itself, not to a new player; every page in this language and shape; keys, marks, NEXT, Back; from OPTIONS and back; its pictures are let go.
    async Task NewsRun()
    {
        bool ph = TouchInput.Phone; string big(string f) => "res://assets/" + f; var pics = new[] { big("challenge_map/map_6.jpg"), big("regular/castle_day.jpg"), big("regular/castle_night.jpg"), big("gauntlet/tower_0.jpg"), big("tournament/stadium.jpg") };
        async Task Key_(Key k) { GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = k }, true); GetViewport().PushInput(new InputEventKey { Pressed = false, Keycode = k }, true); await Wait(0.1); }
        bool Open() => Scene is MainMenu && Get(Scene, "news") != null; int Page() => (int)Get(Scene, "newsAtPage")!; async Task Turned(int i) { await Until(() => Page() == i && !(bool)Get(Scene, "newsTurning")!); Check(Page() == i, $"page {i + 1} is up ({Page() + 1})"); }
        bool Menu() => Labels().Any(l => l.Text == "DECKS" && l.IsVisibleInTree() && l.Modulate.A > 0.9f);

        Settings.News = ""; await Go("res://ui/MainMenu.tscn"); await Until(Open); Check(Open() && Settings.News == MainMenu.NewsOf, "after the update it opens by itself and is noted as seen"); await Turned(0);
        for (int i = 0; i < 6; i++)
        {
            await Turned(i); await Wait(i is 2 or 4 ? 3.8 : 1.9); Check(!Menu(), "the menu's words are out of the way"); var art = (Control)Get(Scene, "newsArt")!; art.Visible = i != 4; Texts($"news {i + 1}", 5); art.Visible = true; /* the tower goes on below the screen, a floor's plate with it */ await Shot($"news_{i + 1}" + StageTail);
            var room = newsRoom(); foreach (var l in Labels().Where(l => l.IsVisibleInTree() && ((Node)Get(Scene, "newsWords")!).IsAncestorOf(l))) { var r = l.GetGlobalRect(); Check(r.Position.X >= room.Left - 1 && r.End.X <= room.Right + 1, $"page {i + 1}: '{l.Text}' stays in the night ({r.Position.X:0}-{r.End.X:0} in {room.Left:0}-{room.Right:0})"); }
            if (ph) foreach (var c in Clickables().Where(c => c.IsVisibleInTree() && c.Size.Y < 83.9f)) Check(false, $"news: a button only {c.Size.Y:0} high");
            Check(Find(i == 5 ? "PATCH NOTES" : "NEXT") != null && Find(i == 5 ? "NEXT" : "PATCH NOTES") == null, i == 5 ? "the last page leads to the patch notes" : "NEXT"); if (i < 5) await Press(At("NEXT"));
        }
        (float Left, float Right) newsRoom() { float w = GetViewport().GetVisibleRect().Size.X, h = GetViewport().GetVisibleRect().Size.Y; return (((MainMenu)Scene).RiftLine is { } r ? Mathf.Lerp(r.X, r.Y, 0.18f) * w : 0, w); }
        await Key_(Key.Right); await Wait(0.3); Check(Page() == 5, "nothing after the last page"); await Key_(Key.Left); await Turned(4); await Key_(Key.Right); await Key_(Key.Left); await Key_(Key.Left); await Key_(Key.Left); await Wait(0.3); await Until(() => !(bool)Get(Scene, "newsTurning")!); await Turned(2);   // faster than the light: it ends where you asked
        var pip = ((List<ColorRect>)Get(Scene, "newsPips")!)[0]; await Press(pip.GetGlobalTransform() * (pip.Size / 2)); await Turned(0);
        Do(Scene, "AskUpdate", "9.9.9"); await Wait(0.6); await Press(At("LATER")); await Wait(0.5); Check(Open() && !Menu(), "a question over it leaves it open"); await Key_(Key.Escape); await Wait(1.6); Check(!Open() && Menu() && Scene is MainMenu, "Back closes it: the menu again"); var bgr = (ColorRect)Get(Scene, "bgRect")!; Check(bgr.Visible, "and its sky");
        await Press(Labels().First(l => l.Text == "DECKS").GetGlobalRect().GetCenter()); await Until(() => Scene is DeckSelect); Check(Scene is DeckSelect, "the menu works again");
        await Go("res://ui/MainMenu.tscn"); await Wait(2.4); Check(!Open(), "a second visit: only once"); Check(!pics.Any(f => ResourceLoader.HasCached(f)), $"its pictures are let go ({string.Join(" ", pics.Where(f => ResourceLoader.HasCached(f)))})");

        // from OPTIONS and back to the same tab
        OptionsScreen.OpenAt = ph ? "GAME" : "SYSTEM"; await Go("res://ui/Options.tscn"); await Wait(1); Texts("options with WHAT'S NEW", 5); await Shot("news_options" + StageTail); await Press(At("WHAT'S NEW")); await Until(Open); await Turned(0); await Press(At("CLOSE")); await Until(() => Scene is OptionsScreen); await Wait(0.8); Check(Scene is OptionsScreen && Find("WHAT'S NEW") != null, "from OPTIONS and back to its tab");
        // a new player: the starter pick, no news
        var p = Session.Profile; var owned = p.Owned.ToDictionary(x => x.Key, x => x.Value); p.Owned.Clear(); Settings.News = ""; await Go("res://ui/MainMenu.tscn"); await Wait(2.6); Check(!Open() && Get(Scene, "starter") != null, "a new player gets the starter pick, not the news"); foreach (var (a, b) in owned) p.Owned[a] = b;
        Settings.News = MainMenu.NewsOf;
    }

    /// Runs on the menu before this one too (its class names are the same).
    async Task MainSpeed()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var ms = new List<double>(); var early = new List<double>(); async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (int i = 0; i < 9; i++)
        {
            await Go("res://ui/Options.tscn"); var sw = System.Diagnostics.Stopwatch.StartNew(); while (!RiftMenu.Painted("res://ui/MainMenu.tscn")) await Frame(); double read = sw.Elapsed.TotalMilliseconds;
            GetTree().ChangeSceneToFile("res://ui/MainMenu.tscn"); for (int k = 0; k < 4; k++) await Frame(); if (i > 1) { ms.Add(sw.Elapsed.TotalMilliseconds); early.Add(read); } await Wait(0.3);
        }
        ms.Sort(); early.Sort(); GD.Print($"SPEED open: {ms[ms.Count / 2]:0} ms, {early[early.Count / 2]:0} of them while the old screen still runs");
        await Wait(2); GD.Print($"SPEED textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB"); int n = TouchInput.Phone ? 5 : 6; await Measure("another entry", 60, i => ((MenuBase)Scene).SetFocus(i % n));
        await Wait(1); double t0 = Time.GetTicksUsec(); for (int i = 0; i < 400; i++) await Frame(); GD.Print($"SPEED a still frame: {(Time.GetTicksUsec() - t0) / 400000:0.00} ms");
        double worst = 0; for (int r = 0; r < 12; r++) { ((MenuBase)Scene).SetFocus(r % n); for (int i = 0; i < 40; i++) { double a = Time.GetTicksUsec(); await Frame(); worst = Math.Max(worst, (Time.GetTicksUsec() - a) / 1000); } } GD.Print($"SPEED moving through it, the longest frame: {worst:0.0} ms");
    }
}
