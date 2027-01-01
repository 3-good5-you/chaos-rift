using System.Reflection;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The final test's route through the finished game (3.0, 2026-12-27), driven by itself with real touches, nothing but what a player
/// can do: every menu screen with its lists swiped, the Collection card by card, two scripted duels with three Field Spells each, a
/// normal duel and one of more than 20 turns against the CPU, the results after them, and the menus and the Collection once more to
/// see what stays in memory. No labs. Each step is one "PERF part" line; ends with "PERF done" and closes the game.
/// `--quick`: a short pass (PC). `--only=menus,collection,scripted,normal,long`. PC: `--offscreen` puts the window out of the way.
public partial class PerfProbe
{
    /// The test copy asks here instead of OS.GetCmdlineUserArgs (build_test.py): started without any "--", as on a phone, it plays by itself.
    public static readonly string[] Args = OS.Singleton.Call("get_cmdline_user_args").AsStringArray() is var g && g.Any(a => a.StartsWith("--")) ? g : new[] { "--selfplay", "--autoplay", "--rps=first", "--seed=3", "--unlockall" };
    public static readonly bool Testing = OS.HasFeature("self_play") || OS.GetCmdlineUserArgs().Contains("--selfplay");
    public static readonly bool PhoneLimits = OS.HasFeature("mobile") || OS.GetCmdlineUserArgs().Contains("--phone");   // the phone's picture budget on the PC too
    /// A test duel is on. `Scripted`: both sides play the script, no CPU, so every run is the same duel.
    public static bool Playing, Scripted; static int script; static int lp = 8000;

    // What each side holds and draws, in order (five cards, then one a turn). Each round has its own three Field Spells.
    static readonly string[][] Fields = { new[] { "Umi", "Necrovalley", "Forest" }, new[] { "Molten Destruction", "Wetlands", "The Sanctuary in the Sky" } };
    static string[] Yours => new[] { Fields[script][0], "Celtic Guardian", "Pot of Greed", "Mirror Force", "Raigeki", "Summoned Skull", "Battle Ox", Fields[script][1], "Dark Hole", Fields[script][2],
        "Monster Reborn", "Dark Magician", "Mystical Space Typhoon", "Vorse Raider", "Change of Heart", "Swords of Revealing Light", "Blue-Eyes White Dragon", "Harpie's Feather Duster", "Gemini Elf", "Magic Cylinder",
        "Jinzo", "Brain Control", "Mystical Elf", "Time Wizard", "Heavy Storm" };
    static readonly string[] Theirs = { "Gemini Elf", "Trap Hole", "Vorse Raider", "Negate Attack", "Mystical Space Typhoon", "Battle Ox", "Gaia The Fierce Knight", "Torrential Tribute", "Celtic Guardian", "Dark Hole",
        "Vorse Raider", "Summoned Skull", "Monster Reborn", "Gemini Elf", "Ring of Destruction", "Raigeki", "Battle Ox", "Heavy Storm", "Red-Eyes B. Dragon", "Mirror Force" };
    public static int FieldFirst(List<Opt> o) => o.FindIndex(x => x.Act == Act.Activate && x.Card is { } c && Fields[script].Contains(c.Name));

    /// DuelField: the test's own duel in place of the shuffled one.
    public static void Stack(PoC.Engine.DuelSetup s, int me)
    {
        if (!Playing) return;
        s.StartingLp = lp;
        if (!Scripted) return;
        s.Shuffle = false; s.FirstPlayer = me;
        foreach (var (side, names) in new[] { (me, Yours), (1 - me, Theirs) })
        {
            s.Main[side].Clear(); s.Extra[side].Clear();
            for (int i = 0; i < 40; i++) s.Main[side].Add(CardDb.Shared.Named(names[i % names.Length]).Idx);
        }
    }

    // ---------------------------------------------------------------- a finger

    async Task Sec(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    async Task Next() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Send(InputEvent e) => Input.ParseInputEvent(e);
    Vector2 Px(Vector2 at) => GetTree().Root.GetFinalTransform() * at;   // canvas units to the window's pixels, as the screen sends them
    async Task Tap(Vector2 at)
    {
        Send(new InputEventScreenTouch { Index = 0, Position = Px(at), Pressed = true }); await Sec(0.06);
        Send(new InputEventScreenTouch { Index = 0, Position = Px(at), Pressed = false }); await Next();
    }
    async Task Swipe(Vector2 from, Vector2 to, double secs)
    {
        Send(new InputEventScreenTouch { Index = 0, Position = Px(from), Pressed = true }); var was = from;
        for (ulong t = Time.GetTicksUsec(); ;)
        {
            await Next(); float k = Math.Min(1, (float)(Ms(t, Time.GetTicksUsec()) / 1000 / secs)); var at = from.Lerp(to, k);
            Send(new InputEventScreenDrag { Index = 0, Position = Px(at), Relative = Px(at) - Px(was) }); was = at;
            if (k >= 1) break;
        }
        Send(new InputEventScreenTouch { Index = 0, Position = Px(to), Pressed = false }); await Next();
    }

    /// One stroke over a list. Godot's lists follow a finger only where there is a touch screen: on a PC the list is moved by hand.
    async Task Stroke(ScrollContainer sc, Vector2 from, Vector2 to, double secs)
    {
        await Swipe(from, to, secs); if (OS.HasFeature("mobile") || !IsInstanceValid(sc)) return;
        for (int i = 0; i < 8 && IsInstanceValid(sc); i++) { sc.ScrollVertical += (int)((from.Y - to.Y) / 8); sc.ScrollHorizontal += (int)((from.X - to.X) / 8); await Next(); }
    }

    /// Every list on the screen that has more than it shows: four strokes on, two back. A list that does not follow is a FAIL.
    async Task Lists(string name, int strokes = 4)
    {
        await Next(); await Next();
        var scene = GetTree().CurrentScene; var view = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size); int n = 0;
        foreach (var sc in scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(x => x.IsVisibleInTree()).ToList())
        {
            if (!IsInstanceValid(sc) || GetTree().CurrentScene != scene) break;
            bool down = sc.GetVScrollBar() is { } v && v.MaxValue - v.Page > 40, across = !down && sc.GetHScrollBar() is { } h && h.MaxValue - h.Page > 40;
            var r = sc.GetGlobalRect().Intersection(view); if (!down && !across || r.Size.X < 60 || r.Size.Y < 60) continue;
            n++; double was = down ? sc.ScrollVertical : sc.ScrollHorizontal, far = 0; var c = r.GetCenter(); var arm = down ? new Vector2(0, r.Size.Y * 0.36f) : new Vector2(r.Size.X * 0.36f, 0);
            for (int i = 0; i < strokes + strokes / 2 && IsInstanceValid(sc) && GetTree().CurrentScene == scene; i++)
            {
                await Stroke(sc, i < strokes ? c + arm : c - arm, i < strokes ? c - arm : c + arm, 0.18); await Sec(0.35);
                if (IsInstanceValid(sc)) far = Math.Max(far, Math.Abs((down ? sc.ScrollVertical : sc.ScrollHorizontal) - was));
            }
            Log($"PERF list {name} | {(down ? "down" : "across")} moved={far:0}"); if (far < 20) Log($"PERF FAIL {name}: a list did not follow the finger");
        }
        if (n == 0 && scene == GetTree().CurrentScene)   // paintings that are dragged themselves (the challenge map, the tower)
        {
            var c = new Vector2(view.Size.X * 0.3f, view.Size.Y * 0.5f); var arm = new Vector2(0, view.Size.Y * 0.28f);
            for (int i = 0; i < 4 && GetTree().CurrentScene == scene; i++) { await Swipe(i % 4 < 2 ? c - arm : c + arm, i % 4 < 2 ? c + arm : c - arm, 0.25); await Sec(0.3); }
        }
        if (GetTree().CurrentScene != scene) { Log($"PERF note {name}: a swipe left the screen"); await Settle(); }
    }

    // ---------------------------------------------------------------- screens

    static string Path(string scene) => $"res://ui/{scene}.tscn";
    bool At(string scene) => GetTree().CurrentScene is { } s && s.SceneFilePath == Path(scene) && !Transition.Busy;
    async Task Settle() { for (int i = 0; i < 400 && (Transition.Busy || GetTree().CurrentScene == null); i++) await Sec(0.05); }

    async Task<bool> On(string scene, double max)
    {
        for (ulong t = Time.GetTicksUsec(); Ms(t, Time.GetTicksUsec()) < max * 1000;) { if (At(scene)) return true; await Next(); }
        Log($"PERF FAIL {scene} did not open in {max} s"); return false;
    }

    /// Opens a screen as its own step, and times it from the press to the screen standing still.
    async Task<bool> Go(string scene, string step)
    {
        await Settle(); Part(step); ulong t = Time.GetTicksUsec();
        Transition.Go(GetTree().CurrentScene, Path(scene));
        bool ok = await On(scene, 40); double ms = Ms(t, Time.GetTicksUsec());
        Log($"PERF open {step} | ms={N(ms)}"); if (ok && ms > 2500) Log($"PERF FAIL {step}: {ms:0} ms from the tap until the screen stands");
        return ok;
    }

    bool quick;

    async void Tour()
    {
        GetTree().QuitOnGoBack = false;
        var args = OS.GetCmdlineUserArgs(); quick = args.Contains("--quick");
        if (args.Contains("--offscreen")) DisplayServer.WindowSetPosition(new Vector2I(DisplayServer.ScreenGetSize().X + 200, 60));
        var only = args.FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Do(string name, Func<Task> run)
        {
            if (only != null && !only.Contains(name)) return;
            try { await run(); } catch (Exception e) { Log($"PERF FAIL {name}: {e}"); }
        }
        try
        {
            Settings.News = MainMenu.NewsOf;   // WHAT'S NEW would stand over the menu
            if (!await On("MainMenu", 240)) return;
            Part("Main menu"); await Sec(quick ? 3 : 12); await Tap(new Vector2(4, 4)); await Sec(quick ? 1 : 6);   // the tap ends its intro
            GcCost("at the start");
            if (only?.Contains("rps") == true) { Scripted = true; await PlayDuel("Into the duel", 16000, 0, 99); }   // a minute: only the way into the first duel
            await Do("scripted", () => Scripts(0));   // straight into a duel after installing: the hardest case
            if (OS.HasFeature("costs_run") || only?.Contains("costs") == true) await Do("costs", Costs);   // before anything that may end the run early (the S9 froze in the second duel, 2026-12-28)
            await Do("scripted", () => Scripts(1));
            await Do("menus", () => Menus(1));
            await Do("collection", () => Collection(1));
            await Do("normal", () => PlayDuel("Normal duel", 8000, quick ? 30 : 240, 99));
            await Do("long", () => PlayDuel("Long duel", 99999, quick ? 40 : 600, 23));
            if (!quick)
            {
                await Do("collection", () => Collection(2));
                if (Time.GetTicksMsec() < 38 * 60000) await Do("menus", () => Menus(2)); else Log("PERF note no time left for the menus once more");
            }
            if (await Go("MainMenu", "Main menu at the end")) await Sec(5);
            GcCost("at the end"); MemLine("the end"); PartEnd();
            Log("PERF done");
        }
        catch (Exception e) { Log($"PERF FAIL {e}"); }
        finally { lock (gate) file?.Flush(); await Sec(1); over = true; GetTree().Quit(); }
    }

    async Task Menus(int round)
    {
        string R(string s) => round == 1 ? "Menu: " + s : $"Menu again: {s}";
        foreach (var scene in new[] { "DuelModes", "RivalSelect", "RivalDecks", "ChallengeSelect", "Gauntlet", "Tournament", "PackDraft", "LimitedHall", "LanModes", "LanLobby", "DeckSelect", "DeckBuilder", "SideDeck", "Achievements", "Replays", "Options" })
        {
            if (OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--screens=")) is { } want && !want[10..].Split(',').Contains(scene)) continue;   // PC: one screen, before and after
            Session.ClearMode(); Session.Tour = null; Session.Match = false; Session.MatchDeck = null; Session.Playing ??= Session.Decks.FirstOrDefault();
            if (scene == "RivalSelect") { Session.RollPicks(); Session.Selected = 0; }
            if (scene == "DeckBuilder") DeckBuilder.Editing = Session.Decks.FirstOrDefault();
            if (scene == "SideDeck") { Session.Match = true; Session.MatchWins = Session.MatchLosses = 1; Session.Selected = 0; }
            if (!await Go(scene, R(scene))) { await Settle(); continue; }
            await Sec(quick ? 0.3 : 1); await Lists(scene, quick ? 2 : 4); await Sec(0.3);
        }
        Session.ClearMode(); Session.Match = false; Session.MatchDeck = null; Session.Draft = null; Session.ModePick = null;
        if (round > 1) return;
        string was = Lang.Code;
        foreach (var l in Lang.All.Select(l => l.Code).Where(c => c != was)) { Lang.Set(l); if (await Go("DuelModes", $"Menu: DuelModes in {l}")) await Sec(1); }   // other letters, drawn for the first time
        Lang.Set(was);
        Part("Saving the game 5 times");
        for (int i = 0; i < 5; i++) { ulong t = Time.GetTicksUsec(); Session.Save(); Log($"PERF save | ms={N(Ms(t, Time.GetTicksUsec()))}"); await Sec(0.3); }
    }

    /// Swipes through the cards and taps some of each screenful, as a player looks for one. Only what is on screen and about one
    /// screenful more may stay: the memory after 20 cards and after the last are compared.
    async Task Collection(int round)
    {
        int cards = quick ? 24 : round == 1 ? 100 : 40, items = quick ? 6 : 20;
        if (!await Go("CardList", $"Collection {round}: opening the screen")) return;
        await Sec(1); var before = Mem();
        CardList C() => (CardList)GetTree().CurrentScene;
        Part($"Collection {round}: swiping fast through the cards");
        for (int i = 0; i < (quick ? 6 : 30); i++) { var r = C().ProbeGrid(); await Stroke(C().ProbeList, r.GetCenter() + new Vector2(0, r.Size.Y * 0.4f), r.GetCenter() - new Vector2(0, r.Size.Y * 0.4f), 0.12); await Sec(0.1); }
        MemLine("after the fast swipes");
        Part($"Collection {round}: looking at {cards} cards"); Memo at20 = default; int missed = 0; var rnd = new Random(7);
        for (int i = 0; i < cards; i++)
        {
            var r = C().ProbeGrid();
            if (i % 4 == 0) { bool up = i / 4 % 8 == 7; await Stroke(C().ProbeList, r.GetCenter() + new Vector2(0, r.Size.Y * (up ? -0.35f : 0.35f)), r.GetCenter() + new Vector2(0, r.Size.Y * (up ? 0.35f : -0.35f)), 0.25); await Sec(0.5); }
            var was = C().ProbePicked; Note("a card was tapped");
            var tiles = C().ProbeTiles(); if (tiles.Count == 0) { missed++; continue; } await Tap(tiles[rnd.Next(tiles.Count)]); await Sec(0.6); if (C().ProbePicked == was) missed++;   // now and then it is the one already chosen
            if (i % 10 == 9) MemLine($"after {i + 1} cards"); if (i == 19) at20 = Mem();
        }
        var now = Mem(); Log($"PERF check Collection {round} | taps that picked nothing new={missed} of {cards} ram20={at20.Ram} ram={now.Ram} video20={at20.Video} video={now.Video}");
        if (missed > cards / 3) Log($"PERF FAIL Collection {round}: most taps picked nothing");
        if (now.Ram - at20.Ram > 200 || now.Video - at20.Video > 150) Log($"PERF FAIL Collection {round}: memory keeps growing with the cards you look at");
        foreach (var (tab, i) in new[] { ("backs", 1), ("mats", 2), ("frames", 3) })
        {
            Part($"Collection {round}: {tab}"); ulong t = Time.GetTicksUsec(); await Tap(C().ProbeTabAt(i));
            while (Late.Busy) await Next(); Log($"PERF open Collection tab {tab} | ms={N(Ms(t, Time.GetTicksUsec()))}"); await Sec(0.5);
            if (C().ProbeTab != tab) { Log($"PERF FAIL Collection {round}: the {tab} tab did not open"); continue; }
            await Lists($"Collection {tab}", quick ? 2 : 4);
            for (int k = 0; k < items; k++)
            {
                var r = C().GetTree().CurrentScene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(x => x.IsVisibleInTree()).Select(x => x.GetGlobalRect()).OrderByDescending(x => x.Area).FirstOrDefault(); if (r.Area < 1) break;
                await Tap(r.Position + r.Size * new Vector2(0.15f + 0.7f * rnd.NextSingle(), 0.2f + 0.6f * rnd.NextSingle())); await Sec(0.4); if (k % 5 == 4) await Swipe(r.GetCenter() + new Vector2(0, r.Size.Y * 0.3f), r.GetCenter() - new Vector2(0, r.Size.Y * 0.3f), 0.2);
            }
            MemLine($"after the {tab}");
        }
        if (await Go("MainMenu", $"Collection {round}: back on the menu")) await Sec(quick ? 2 : 6);
        var end = Mem(); Log($"PERF check Collection {round} left behind | dram={end.Ram - before.Ram} dvideo={end.Video - before.Video}");
    }

    // ---------------------------------------------------------------- duels

    async Task Scripts(int round) { Scripted = true; script = round; try { await PlayDuel($"Scripted duel {round + 1}", 16000, quick ? 40 : 170, 99); } finally { Scripted = false; } }

    /// The way a player goes: opponent, duel setup, rock-paper-scissors, the field; until the duel ends, `secs` are over or `turns` are
    /// reached (then it is surrendered from the menu's own button), and the results after it.
    async Task PlayDuel(string name, int startLp, double secs, int turns)
    {
        Session.ClearMode(); Session.Tour = null; Session.RollPicks(); Session.Selected = 0; Session.Playing = Session.Decks.First(); Session.Match = false; Session.MatchDeck = null; lp = startLp;
        if (!await Go("DuelModes", $"{name}: DUEL")) return; await Sec(1);
        if (!await Go("RivalSelect", $"{name}: choosing the opponent")) return;
        await Sec(quick ? 1.5 : 3); Session.Selected = 0;
        if (!await Go("DuelSetup", $"{name}: duel setup")) return;
        await Sec(4); Playing = true;
        try
        {
            Part($"{name}: into rock-paper-scissors");
            typeof(DuelSetup).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(GetTree().CurrentScene, null);
            if (!await On("field/DuelField", 40)) return;
            async Task While(string step, double max, Func<bool> still)
            {
                for (ulong t = Time.GetTicksUsec(); Ms(t, Time.GetTicksUsec()) < max * 1000 && At("field/DuelField") && still();) await Next();
                if (step != "" && At("field/DuelField")) Part($"{name}: {step}");
            }
            await While("out of rock-paper-scissors, the field opens", 60, () => Where().Contains("RPS"));
            await While("first 6 seconds on the field", 30, () => Where().Contains("opening"));
            await While("the duel", 6, () => true);
            int seen = 0; await While("", secs, () => { int t = TurnNow(); if (t != seen) { seen = t; if (!OS.HasFeature("mobile")) GetViewport().GetTexture().GetImage().SavePng($"user://{name.Replace(' ', '_')}_{t}.png"); if (t % 5 == 0) MemLine($"{name} turn {t}"); } return t < turns; });
            EndDuel(name, secs, turns);
            if (await On("Results", 60)) { Part($"{name}: results"); await Sec(quick ? 3 : 8); }
        }
        finally { Playing = false; }
        if (await Go("MainMenu", $"{name}: back on the menu")) { await Sec(quick ? 1 : 4); MemLine($"after {name}"); if (!OS.HasFeature("mobile")) { await Sec(8); Log("PERF note held on the menu: " + CardArt.Held()); } }
    }

    // not in PlayDuel itself: a waiting method would keep the finished duel, and all its pictures, in memory
    int TurnNow() => (GetTree().CurrentScene as DuelField)?.ProbeTurn ?? 0;
    void EndDuel(string name, double secs, int turns)
    {
        if (GetTree().CurrentScene is not DuelField f) { Log($"PERF note {name} ended by itself"); return; }
        Log($"PERF duel {name} | {f.ProbeState()}"); if (turns < 50 && f.ProbeTurn < turns) Log($"PERF note {name}: only turn {f.ProbeTurn} in {secs:0} s"); f.ProbeSurrender();
    }

    // ---------------------------------------------------------------- when the frames stop

    static ulong beat; static string where = ""; static volatile bool over;
    /// A thread of its own: no frame for 8 s, and it writes what every thread of the game is waiting in (the A54 froze without a word, 2026-12-27).
    void Watchdog()
    {
        beat = Time.GetTicksUsec(); GetTree().ProcessFrame += () => where = part; ulong last = 0; var since = System.Diagnostics.Stopwatch.StartNew();
        new System.Threading.Thread(() =>
        {
            for (ulong told = 0; !over; System.Threading.Thread.Sleep(1000))
            {
                ulong b = beat, now = b + (ulong)since.Elapsed.TotalMicroseconds; if (b != last) { last = b; since.Restart(); continue; } if (now < b + 8_000_000 || told == b) continue; told = b;
                Log($"PERF FAIL no frame for {(now - b) / 1000000} s in {where}");
                if (OS.HasFeature("android")) try
                    {
                        string Of(string f) { try { return File.ReadAllText(f).Trim(); } catch (Exception) { return "?"; } }
                        foreach (var d in Directory.GetDirectories("/proc/self/task")) { var st = Of(d + "/stat"); Log($"PERF thread {Of(d + "/comm")} state={(st.LastIndexOf(')') is > 0 and var i ? st[(i + 2)..(i + 3)] : "?")} in={Of(d + "/wchan")} call={Of(d + "/syscall")}"); }
                    }
                    catch (Exception e) { Log($"PERF no threads: {e.Message}"); }
                lock (gate) file?.Flush();
            }
        }) { IsBackground = true, Name = "Watchdog" }.Start();
    }
}

// ---------------------------------------------------------------- the few private things the test needs

public partial class CardList
{
    public Rect2 ProbeGrid() => grid.Scroll.GetGlobalRect(); public ScrollContainer ProbeList => grid.Scroll;
    /// The middles of the cards that are wholly on screen.
    public List<Vector2> ProbeTiles() { var r = ProbeGrid(); return grid.Scroll.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.MouseFilter != MouseFilterEnum.Ignore && c.Size.X is > 90 and < 260 && c.Size.Y > c.Size.X && r.Encloses(c.GetGlobalRect())).Select(c => c.GetGlobalRect().GetCenter()).ToList(); }
    public string ProbeTab => tab; public CardData? ProbePicked => grid.Selected;
    public Vector2 ProbeTabAt(int i) { float gap = 14, w = (M + LW - HeadX - 3 * gap) / 4; return new Vector2(HeadX + i * (w + gap) + w / 2, 50); }
}

public partial class DuelField
{
    public int ProbeTurn => D?.Turn ?? 0;
    public string ProbeState() => $"turn={D.Turn} commands={D.Log.Count} lp={D.P(Me).Lp}/{D.P(1 - Me).Lp}";
    public void ProbeSurrender() => Surrender();

    /// The scripted duel's moves, for both sides: Field Spells and big Spells first, then the strongest monster, Traps set, attack.
    Command? ProbeMove(Prompt p)
    {
        var o = p.Options; int First(Func<Opt, bool> f) => o.FindIndex(x => f(x)); int k = -1;
        if (p.Kind == Ask.Main)
        {
            if (actionsTurn != D.Turn) { actionsTurn = D.Turn; actions = 0; }
            if (actions++ < 8)
            {
                k = PerfProbe.FieldFirst(o);
                if (k < 0) k = First(x => x.Act == Act.Activate && x.Card?.Data.IsSpell == true);
                if (k < 0) k = Enumerable.Range(0, o.Count).Where(i => o[i].Act is Act.Summon or Act.Special).OrderByDescending(i => o[i].Card!.Data.Atk).DefaultIfEmpty(-1).First();
                if (k < 0) k = First(x => x.Act == Act.SetSpell && x.Card?.Data.IsTrap == true);
            }
            if (k < 0) k = First(x => x.Act == Act.ToBattle);
            if (k < 0) k = First(x => x.Act == Act.EndTurn);
        }
        else if (p.Kind == Ask.Respond) { k = First(x => x.Act != Act.Pass && x.Card?.Data.IsTrap == true); if (k < 0) k = First(x => x.Act == Act.Pass); }
        return k < 0 ? null : new Command(p.Player, new[] { k });
    }
}
