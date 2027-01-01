using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--records [--part=achievements|replays|speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA, it
/// writes and deletes replays there): RECORDS with real presses through the viewport: pointing, claiming, pages, the tabs; picking, renaming,
/// deleting (cancelled and done) and watching a replay, one this build can't play, none at all. `speed`: what opening, a page, a pick and a claim cost.
public partial class UiSmoke
{
    static List<string> Halls() => new[] { "champions_day.jpg", "champions_night.jpg", "champions_phone_day.jpg", "champions_phone_night.jpg", "champions_niche.webp", "champions_phone_niche.webp", "champions_key.webp", "champions_paper.webp" }.Where(f => ResourceLoader.HasCached("res://assets/regular/" + f)).ToList();
    void HallLook(string what) { Texts(what, Sheet() ? 2 : 4); if (!Sheet()) Taps(what, TouchInput.Phone ? 0.6f : 0.638f, TouchInput.Phone ? 0.555f : 0.612f, c => HasText(c, "CLAIM") && c.GetGlobalRect().Size.Y < 60); }

    /// 3 ready to claim, 6 claimed, the rest on the way.
    static void SomeRecords()
    {
        var p = Session.Profile; p.Stats.Clear(); p.Claimed.Clear(); p.Solved.Clear(); p.Dp = 1000; p.Backs.Clear(); p.Mats.Clear(); p.Frames.Clear();
        p.Stats["wins"] = 64; foreach (var k in new[] { "untouched", "comeback", "expert:yugi", "gauntlet" }) p.Stats[k] = 1; p.Stats["champion"] = 3; p.Stats["matches"] = 6;
        foreach (var r in Tournament.Roster.Take(19)) p.Stats["beat:" + r.Key] = 1;
        foreach (var x in Puzzles.All.Take(4)) p.Solved.Add(x.Id);
        foreach (var id in new[] { "first_blood", "duelist", "comeback", "champion", "gauntlet", "puzzler" }) p.Claimed.Add(id);
        p.Owned.Clear(); foreach (var c in CardDb.Shared.ByIdx.Values.Where(c => c.IsMonster && c.Race == "Dragon" && CardDb.Shared.Canon(c.Idx) == c.Idx).Take(16)) p.Owned[c.Idx] = 1; while (Session.Decks.Count > 1) Session.Decks.RemoveAt(1);
        foreach (var a in Achievements.All) p.Told.Add(a.Id);
    }

    /// Real (short) duels as replays: named, won, lost, tied, a LAN one, and one whose end this build doesn't reach.
    static void SomeReplays(int n)
    {
        string dir = Session.ReplayDir; if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.json")) File.Delete(f);
        Directory.CreateDirectory(dir); var ids = CardDb.Shared.ByIdx.Values.Where(c => c.IsNormalMonster && !c.Name.EndsWith("Token")).Take(40).Select(c => c.Idx).ToList();
        string[] modes = { "Tournament", "Regular", "Match 2", "Gauntlet", "Chaos", "LAN", "Legend" };
        for (int i = 0; i < n; i++)
        {
            var d = new Duel(new PoC.Engine.DuelSetup { Seed = (ulong)i + 3, Main = new[] { ids.ToList(), ids.ToList() } }); var rv = Session.Roster[(i * 5 + 1) % Session.Roster.Length]; bool lan = i == 5; int won = i == 4 ? -1 : i % 3 == 1 ? 1 : 0;
            var r = Replay.Of(d, 0, won, won < 0 ? "both players reached 0 LP" : i % 2 == 0 ? "LP reached 0" : "deck out"); r.You = "Player"; r.Them = lan ? "Marisol" : rv.Name; r.Rival = lan ? null : rv.File; r.Mode = modes[i % 7]; r.Turns = 14 + i * 5; r.When = $"2026-12-{26 - i:00} 21:{40 - i:00}"; r.Mat = Shop.DefaultMat; r.Back = Shop.DefaultBack; r.Back2 = "06_water";
            if (i == 0) r.Name = "Final vs Kaiba"; if (i == 2) r.Name = "The longest name you can give 40 letters"; if (i == 3) { r.Name = "The old one"; r.Hash++; }
            r.Write(Path.Combine(dir, $"202612{26 - i:00}_120000_t{i}.json"));
        }
    }

    async Task RecordsRun()
    {
        Shape(); string part = Demo.Arg("part") ?? ""; await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close(); Session.ClearMode(); SomeRecords(); SomeReplays(11);
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        if (part == "speed") { await RecordsSpeed(); return; }
        if (part is "" or "achievements") await AchRun();
        if (part is "" or "replays") await RepRun();
    }

    /// A finger, as Android sends it: TouchInput makes the mouse of it.
    async Task Swipe(Vector2 from, Vector2 by)
    {
        var k = GetTree().Root.GetFinalTransform(); void In(InputEvent e) => Input.ParseInputEvent(e);
        In(new InputEventScreenTouch { Index = 0, Pressed = true, Position = k * from }); await Wait(0.05);
        for (int i = 1; i <= 10; i++) { In(new InputEventScreenDrag { Index = 0, Position = k * (from + by * i / 10), Relative = by / 10 }); await Wait(0.03); }
        In(new InputEventScreenTouch { Index = 0, Pressed = false, Position = k * (from + by) }); await Wait(0.4);
        foreach (bool down in new[] { true, false }) { In(new InputEventScreenTouch { Index = 0, Pressed = down, Position = k * new Vector2(20, 640) }); await Wait(0.1); }   // a tap on the empty step: the swipe is over (this PC has no touch screen, so the list itself does not move)
    }

    async Task AchRun()
    {
        bool ph = TouchInput.Phone; var p = Session.Profile; var view = GetViewport().GetVisibleRect().Size; Achievements.Def Shown() => (Achievements.Def)Get(Scene, "focus")!; string N(string id) => Lang.Tr(Achievements.All.First(a => a.Id == id).Name);
        var rib = () => (Control)Get(Scene, "ribbon")!; Vector2 RowOf(string id) { var at = ((Dictionary<Achievements.Def, Vector2>)Get(Scene, "rowAt")!)[Achievements.All.First(a => a.Id == id)]; return ((Control)rib().GetParent()).GetGlobalTransform() * (at + new Vector2(300, 50)); }
        bool Has(string id) => ((Dictionary<Achievements.Def, Vector2>)Get(Scene, "rowAt")!).ContainsKey(Achievements.All.First(a => a.Id == id));
        ScrollContainer List() => Scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(s => !s.IsQueuedForDeletion() && s.Size.Y > 300).Last();
        List<Control> Claims() => Clickables().Where(c => !c.IsQueuedForDeletion() && HasText(c, "CLAIM")).ToList(); Control Big() => Claims().First(c => c.GetGlobalRect().Size.Y > 60);
        await Go("res://ui/Achievements.tscn"); await Wait(0.8);
        Check(Halls().Count(f => f.EndsWith(".jpg")) == 2 && Halls().All(f => f is "champions_key.webp" or "champions_paper.webp" || f.Contains("phone") == ph) && Staged().Count == 0, $"only this place's pictures are in memory ({string.Join(" ", Halls())})");
        Check(Told(Lang.F("{0} OF {1} DONE", 9, Achievements.All.Length)), "9 of all are done"); Check(Shown().Id == "untouched" && Claims().Count == 4, $"the first ready one is shown, 3 to claim in the list and the big one ({Claims().Count})"); HallLook("achievements"); await Shot("re_ready" + StageTail);
        if (!ph)
        {
            Move(RowOf("king")); await Wait(0.3); Check(Shown().Id == "king" && Told(Lang.Cosmetic("King's Prism").ToUpperInvariant()) && rib().Visible && rib().GetGlobalRect().HasPoint(RowOf("king")), "pointing at a row shows its prize and lays the ribbon there"); HallLook("king"); await Shot("re_king" + StageTail);
            Move(RowOf("veteran")); await Wait(0.3); Check(Shown().Id == "veteran" && Labels().Count(l => l.IsVisibleInTree() && !l.IsQueuedForDeletion() && l.Text.Contains("64 / 100")) == 2 && Claims().Count == 3, "half way: 64 / 100 twice, no big CLAIM"); HallLook("veteran"); await Shot("re_half" + StageTail);
            await Press(RowOf("veteran")); Check(!p.Claimed.Contains("veteran") && p.Dp == 1000, "a press on one that isn't done claims nothing");
            // pages
            Vector2 Seal(int dir) => new(118 + (1010 * 0.88f) * view.X / 1920 + dir * 88, 1139 * view.Y / 1200);
            await Press(Seal(-1)); Check(Has("untouched"), "no page before the first"); await Press(Seal(1)); Check(!Has("untouched") && Has("half_way") | rowsLeft() > 0, "the next page"); HallLook("page 2"); await Shot("re_page2" + StageTail);
            var mid = new Vector2(view.X * 0.2f, view.Y * 0.5f); Move(mid); for (int k = 0; k < 8 && !Has("duelist"); k++) { Roll(mid); await Wait(0.3); } Check(Has("duelist"), "the wheel turns on to the claimed ones");
            Move(RowOf("duelist")); await Wait(0.3); Check(Shown().Id == "duelist" && Claims().Count == 0 && Labels().Count(l => l.IsVisibleInTree() && !l.IsQueuedForDeletion() && l.Text is "YOURS") >= 1, "claimed: YOURS, no CLAIM"); HallLook("claimed"); await Shot("re_claimed" + StageTail);
            for (int k = 0; k < 8 && !Has("puzzler"); k++) await Press(Seal(1)); await Press(Seal(1)); Check(Has("puzzler"), "no page after the last"); for (int k = 0; k < 8 && !Has("untouched"); k++) await Press(Seal(-1)); Check(Has("untouched"), "and back to the first");
        }
        else
        {
            await Press(RowOf("king")); Check(Shown().Id == "king" && Told(Lang.Cosmetic("King's Prism").ToUpperInvariant()), "a tap shows its prize"); HallLook("king"); await Shot("re_king" + StageTail);
            await Press(RowOf("veteran")); Check(Shown().Id == "veteran" && Claims().Count(c => c.GetGlobalRect().Size.Y > 60) == 0, "half way: no big CLAIM"); HallLook("veteran"); await Shot("re_half" + StageTail);
            List().ScrollVertical = 100000; await Wait(0.3); await Press(RowOf("duelist")); Check(Shown().Id == "duelist" && List().ScrollVertical > 1400, "a tap far down: claimed, the list stays there"); HallLook("claimed"); await Shot("re_claimed" + StageTail);
            List().ScrollVertical = 0; await Wait(0.3);
            await Swipe(RowOf("cups_3"), new Vector2(0, -160)); Check(Shown().Id == "duelist", $"a swipe picks nothing ({Shown().Id})"); List().ScrollVertical = 0; await Wait(0.3); await Press(RowOf("king"));
        }
        // claiming in the row, then with the big one: the DP and the prize at once, saved, once only
        var row = Claims().Where(c => c.GetGlobalRect().Size.Y < 60).First(c => Math.Abs(c.GetGlobalRect().GetCenter().Y - RowOf("cups_3").Y) < 40).GetGlobalRect().GetCenter(); await Press(row); Check(p.Claimed.Contains("cups_3") && p.Dp == 1600 && p.Mats.Contains("obsidian"), $"CLAIM in the row: +600 DP and the mat ({p.Dp})"); Check(ph || Shown().Id == "cups_3", "the claimed prize stays in the niche for a moment"); await Shot("re_claiming" + StageTail);
        await Wait(1.4); if (ph) await Press(RowOf("king")); else { Move(RowOf("king")); await Wait(0.3); }
        await Press(Big().GetGlobalRect().GetCenter()); Check(p.Claimed.Contains("king") && p.Dp == 1900 && p.Backs.Contains("ach_king"), $"the big CLAIM: +300 DP and the card back ({p.Dp})"); await Wait(1.4);
        Check(Told(Lang.F("{0} OF {1} DONE", 9, Achievements.All.Length)) && Achievements.All.Count(a => Achievements.Ready(a, p, 0)) == 1, "one is left to claim"); HallLook("after claiming");
        // over to REPLAYS
        await Press(At("REPLAYS")); await Until(() => Scene is Replays); await Wait(1.2); Check(Scene is Replays, "the ribbon leads to REPLAYS"); await Press(At("ACHIEVEMENTS")); await Until(() => Scene is AchievementsScreen); await Wait(1.2);
        var back = Clickables().Last(c => c.Name == "Back").GetGlobalRect(); Check(back.HasPoint(new Vector2(TouchInput.Phone ? 82 : 70, TouchInput.Phone ? 56 : 82)), $"the way back is where it always is ({back})");
        await Press(back.GetCenter()); await Until(() => Scene is MainMenu); await Wait(1.5); Check(Scene is MainMenu && Halls().Count == 0, $"it leads back, every picture is let go ({string.Join(" ", Halls())})");
        int rowsLeft() => ((System.Collections.ICollection)Get(Scene, "rowAt")!).Count;
    }

    async Task RepRun()
    {
        bool ph = TouchInput.Phone; var view = GetViewport().GetVisibleRect().Size; List<(string Path, Replay R)> All() => (List<(string, Replay)>)Get(Scene, "all")!; int Sel() => (int)Get(Scene, "sel")!; var rib = () => (Control)Get(Scene, "ribbon")!;
        var rows = () => (Dictionary<int, (Vector2 At, Action<bool> Slide)>)Get(Scene, "rowAt")!; Vector2 RowOf(int i) => ((Control)rib().GetParent()).GetGlobalTransform() * (rows()[i].At + new Vector2(300, 50)); int Files() => Directory.GetFiles(Session.ReplayDir, "*.json").Length;
        async Task Type(string s) { foreach (char ch in s) { GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true); await Wait(0.02); } }
        async Task Key_(Key k) { GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = k }, true); GetViewport().PushInput(new InputEventKey { Pressed = false, Keycode = k }, true); await Wait(0.3); }
        await Go("res://ui/Replays.tscn"); await Wait(0.8); Check(Halls().All(f => !f.Contains("niche")) && Halls().Count(f => f.EndsWith(".jpg")) == 2, $"the niche is not loaded here ({string.Join(" ", Halls())})");
        Check(All().Count == 11 && Sel() == 0 && All().Zip(All().Skip(1)).All(x => string.CompareOrdinal(x.First.R.When, x.Second.R.When) > 0) && Told(Lang.F("{0} SAVED", 11)), "11 saved, newest first"); Check(Find("WATCH") != null && Find("RENAME") != null && Find("DELETE") != null, "WATCH, RENAME, DELETE"); HallLook("replays"); await Shot("re_replays" + StageTail);
        Check(Labels().Any(l => l.Text == Lang.Tr("TIE")) && Labels().Any(l => l.Text == Lang.Tr("LOST")) && !Labels().Any(l => l.Text == "DRAW"), "WON, LOST and TIE");
        for (int i = 1; i <= 5; i++)
        {
            if (ph) { ((ScrollContainer)rib().GetParent().GetParent()).ScrollVertical = Math.Max(0, i * 104 - 100); await Wait(0.2); }
            await Press(RowOf(i)); Check(Sel() == i && rib().GetGlobalRect().HasPoint(RowOf(i)) && Find("WATCH") != null == (i != 3), $"picked {i}: {All()[i].R.Title}{(i == 3 ? ", can't be played: no WATCH" : "")}"); if (i == 3) Check(Told("Saved by an older version: cards have changed since, so it can't be played back.") && Find("DELETE") != null, "and it says why");
            HallLook($"replay {i}"); await Shot($"re_replay{i}" + StageTail);
        }
        if (!ph) { var seal = new Vector2(118 + (1010 * 0.88f) * view.X / 1920 + 88, 1139 * view.Y / 1200); await Press(seal); Check(rows().ContainsKey(10) && !rows().ContainsKey(0), "the next page"); HallLook("page 2"); await Press(RowOf(10)); }
        else { ((ScrollContainer)rib().GetParent().GetParent()).ScrollVertical = 9999; await Wait(0.3); await Press(RowOf(10)); }
        Check(Sel() == 10, "the last one picked"); string file = All()[10].Path;
        // renaming: dropped three ways, then kept
        await Press(At("RENAME")); Check(Sheet() && Scene.FindChildren("*", "LineEdit", true, false).Count == 1, "RENAME opens the sheet"); HallLook("rename"); await Shot("re_rename" + StageTail); await Type("nope"); await Press(At("CANCEL")); Check(!Sheet() && Replay.Load(file)!.Name == "", "CANCEL keeps the old name");
        await Press(At("RENAME")); await Type("nope"); await Key_(Key.Escape); Check(!Sheet() && Scene is Replays && Replay.Load(file)!.Name == "", "ESC too"); await Press(At("RENAME")); await Type("nope"); Call("OnBack"); await Wait(0.3); Check(!Sheet() && Scene is Replays && Replay.Load(file)!.Name == "", "and back");
        await Press(At("RENAME")); await Type("My best one"); await Press(At("OK")); await Wait(0.2); Check(!Sheet() && Replay.Load(file)!.Name == "My best one" && Told("MY BEST ONE") && Sel() == 10 && rows().ContainsKey(10), "a new name: saved, shown, the same page"); HallLook("renamed");
        await Press(At("RENAME")); await Type("Mine"); await Key_(Key.Enter); Check(Replay.Load(file)!.Name == "Mine", "ENTER keeps it too");
        // deleting: kept, then gone
        int n = Files(); await Press(At("DELETE")); Check(Sheet() && Find("KEEP") != null && Labels().Any(l => l.Text == Lang.F("Delete \"{0}\"?", "Mine")), "DELETE asks first"); HallLook("delete"); await Shot("re_delete" + StageTail); await Press(At("KEEP")); Check(!Sheet() && Files() == n && All().Count == 11, "KEEP keeps it");
        await Press(At("DELETE")); await Press(new Vector2(20, view.Y - 20)); Check(!Sheet() && Files() == n, "so does a press beside it");
        await Press(At("DELETE")); await Press(Clickables().Last(c => HasText(c, "DELETE")).GetGlobalRect().GetCenter()); await Wait(0.3); Check(!Sheet() && !File.Exists(file) && Files() == n - 1 && All().Count == 10 && Told(Lang.F("{0} SAVED", 10)) && Sel() == 9, "DELETE: the file is gone, the one before it is shown"); HallLook("deleted");
        // watching
        if (ph) { ((ScrollContainer)rib().GetParent().GetParent()).ScrollVertical = 0; await Wait(0.3); } else await Press(new Vector2(118 + (1010 * 0.88f) * view.X / 1920 - 88, 1139 * view.Y / 1200));
        await Press(RowOf(0)); var want = All()[0].R; await Press(At("WATCH")); await Until(() => Scene is DuelField); Check(Scene is DuelField && Session.Watch?.When == want.When && Session.Roster[Session.Selected].File == want.Rival, "WATCH plays the picked one"); await Wait(3); Session.Watch = null;
        // none
        SomeReplays(0); await Go("res://ui/Replays.tscn"); await Wait(0.8); Check(Told("NO REPLAYS YET") && Find("WATCH") == null && Find("DELETE") == null, "none: told so, no buttons"); HallLook("none"); await Shot("re_none" + StageTail);
    }

    /// Runs on the screens before these too.
    async Task RecordsSpeed()
    {
        bool ph = TouchInput.Phone; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var p = Session.Profile;
        async Task Opens(string s) { var ms = new List<double>(); var early = new List<double>(); for (int i = 0; i < 8; i++) { await Go("res://ui/MainMenu.tscn"); var sw = System.Diagnostics.Stopwatch.StartNew(); var painted = typeof(RiftMenu).GetMethod("Painted"); while (painted != null && !(bool)painted.Invoke(null, new object[] { $"res://ui/{s}.tscn" })!) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double read = sw.Elapsed.TotalMilliseconds; GetTree().ChangeSceneToFile($"res://ui/{s}.tscn"); for (int k = 0; k < 4; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (i > 1) { ms.Add(sw.Elapsed.TotalMilliseconds); early.Add(read); } await Wait(0.3); } ms.Sort(); early.Sort(); GD.Print($"SPEED open {s}: {ms[ms.Count / 2]:0} ms, {early[early.Count / 2]:0} of them while the old screen still runs, textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB"); }
        await Opens("Achievements"); await Wait(1); var defs = Achievements.All;
        if (ph) { ScrollContainer Sc() => Scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Last(s => !s.IsQueuedForDeletion() && s.Size.Y > 300); await Measure("achievements, swipe", 60, i => Sc().ScrollVertical = i * 40 % 1800); }
        else { var at = GetViewport().GetVisibleRect().Size * new Vector2(0.2f, 0.5f); Move(at); await Measure("achievements, page turned", 40, i => { var b = i % 4 < 2 ? MouseButton.WheelDown : MouseButton.WheelUp; Mouse(at, true, b); Mouse(at, false, b); }); }
        bool old = Scene.GetType().GetField("rowAt", AnyOf) == null;
        await Measure("achievements, another one shown", 40, i => { if (ph && old) { Scene.GetType().GetField("sel", AnyOf)!.SetValue(Scene, i % 20); Do(Scene, "PhoneBuild"); } else foreach (var m in Scene.GetType().GetMethods(AnyOf)) if (m.Name == "Focus" && m.GetParameters() is [{ } q] && q.ParameterType == typeof(Achievements.Def)) { m.Invoke(Scene, new object[] { defs[i % 20] }); break; } });
        await Measure("achievements, claimed", 20, i => { p.Claimed.Remove("king"); var king = defs.First(a => a.Id == "king"); Do(Scene, ph && old ? "PhoneClaim" : "Claim", king); });
        await Opens("Replays"); await Wait(1);
        await Measure("replays, another one picked", 40, i => { int k = 1 + i % 4; if (Scene.GetType().GetMethod("Pick", AnyOf) != null) Do(Scene, "Pick", k); else { Scene.GetType().GetField("sel", AnyOf)!.SetValue(Scene, k); Do(Scene, ph ? "PhoneBuild" : "Refresh"); } });
    }
}
