using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--options [--part=speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA, it resets the test save
/// there): OPTIONS with real presses through the viewport: every tab, choice, switch and slider, the name, picture and frame, the language, EXPORT,
/// IMPORT and SYNC (the file window is answered by the test), every state of UPDATES, RESET PROGRESS dropped at each step and done.
/// `speed`: what opening, another tab and a press cost.
public partial class UiSmoke
{
    static List<string> Clocks() => "day.jpg night.jpg phone_day.jpg phone_night.jpg dial.webp glass.webp bell.webp swing.webp gear.webp gear2.webp key.webp gold.webp red.webp board.webp".Split(' ').Where(f => ResourceLoader.HasCached("res://assets/regular/clock_" + f)).ToList();
    void ClockLook(string what, int least = 6) { bool sheet = Sheet(); Texts(what, sheet ? 2 : least); if (!sheet) Taps(what, TouchInput.Phone ? 0.352f : 0.345f, TouchInput.Phone ? 0.307f : 0.295f); foreach (var c in Clickables().Where(c => TouchInput.Phone && !c.IsQueuedForDeletion() && !(sheet && c.Size.Y < 130 && c.Size.X == c.Size.Y))) if (c.GetGlobalRect().Size.Y < 83.5f) Check(false, $"{what}: a button only {c.GetGlobalRect().Size.Y:0} high ({c.Name})"); }

    async Task OptionsRun()
    {
        Shape(); await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close(); Session.ClearMode();
        bool ph = TouchInput.Phone; string lang = Lang.Code; var view = GetViewport().GetVisibleRect().Size; var p = Session.Profile; GD.Print($"screen {view}, {lang}"); string dir = ProjectSettings.GlobalizePath("user://options_test"); Directory.CreateDirectory(dir);
        (Settings.Speed, Settings.Responses, Settings.Quality, Settings.FrameRate, Settings.Haptics) = (0, 1, 0, 1, 1); (Settings.ShowFps, Settings.FieldWorlds, Settings.Fullscreen) = (false, true, true); (Settings.Music, Settings.Sound) = (0.8f, 0.9f); Settings.PlayerName = "Player"; Settings.Picture = Settings.FirstPicture; p.Dp = 4850;
        p.Frames.Clear(); foreach (var f in new[] { "gold", "water", "fire" }) p.Frames.Add(f); p.Frame = "gold"; Session.Save();
        if (Demo.Arg("part") == "speed") { await OptionsSpeed(); return; }
        SaveData.State OnDisk() => SaveData.ImportText(File.ReadAllText(ProjectSettings.GlobalizePath("user://save_test.json")));
        async Task Tab(string t) { await Press(At(t)); await Wait(0.2); Check((int)Get(Scene, "tab")! == Array.IndexOf(ph ? new[] { "PROFILE", "GAME", "SOUND", "GRAPHICS", "TOUCH" } : new[] { "PROFILE", "GAME", "SOUND", "SYSTEM" }, t), $"the tab {t} opens"); ClockLook(t.ToLowerInvariant()); await Shot("op_" + t.ToLowerInvariant() + StageTail); }
        async Task Pick(string word, Func<bool> ok) { await Press(At(word)); Check(ok(), $"{word} is set at once"); }
        async Task Type(string s) { foreach (char ch in s) { GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true); await Wait(0.02); } }
        async Task Key_(Key k) { GetViewport().PushInput(new InputEventKey { Pressed = true, Keycode = k }, true); GetViewport().PushInput(new InputEventKey { Pressed = false, Keycode = k }, true); await Wait(0.3); }

        await Go("res://ui/Options.tscn"); await Wait(0.8); var had = Clocks(); Check(had.Count(f => f.EndsWith(".jpg")) == 2 && had.All(f => !f.EndsWith(".jpg") || f.StartsWith("phone") == ph) && !had.Any(f => f is "dial.webp" or "bell.webp" or "swing.webp" or "board.webp") && Halls().Count + Staged().Count + Shrined().Count == 0, $"only this place's pictures are in memory ({string.Join(" ", had)})");
        // GAME
        await Tab("SOUND"); await Tab("GAME"); await Pick("FASTER", () => Settings.Speed == 2); await Pick("FAST", () => Settings.Speed == 1); await Pick("NORMAL", () => Settings.Speed == 0); await Pick("OFF", () => Settings.Responses == 2); await Pick("ON", () => Settings.Responses == 0); await Pick("AUTO", () => Settings.Responses == 1); ClockLook("game, changed");
        if (Demo.Arg("lang") == "") foreach (var l in Lang.All.Where(l => l.Code != lang).Append(Lang.All.First(l => l.Code == lang)))
        {
            var was = Scene; await Press(At(l.Name)); await Until(() => IsInstanceValid(Scene) && Scene != was && Scene is OptionsScreen); await Wait(0.8); Check(Lang.Code == l.Code && OnDisk().Options.Lang == l.Code && Labels().Any(x => x.Text == Lang.Tr("DUEL SPEED") || x.Text == "DUEL SPEED"), $"{l.Name}: the screen comes back in it, saved"); ClockLook("game in " + l.Code);
        }
        // the switches and sliders
        if (ph)
        {
            await Tab("GRAPHICS"); await Pick("BATTERY", () => Settings.Quality == 1); await Pick("BEST", () => Settings.Quality == 3); await Pick("AUTO", () => Settings.Quality == 0); await Pick("30", () => Settings.FrameRate == 0); await Pick("60", () => Settings.FrameRate == 1);
            await Press(At("OFF")); Check(Settings.ShowFps && Find("OFF") == null, "FPS COUNTER on"); await Press(Clickables().First(c => HasText(c, "ON")).GetGlobalRect().GetCenter()); Check(!Settings.ShowFps, "and off"); await Press(At("ON")); Check(!Settings.FieldWorlds, "FIELD WORLDS off"); ClockLook("graphics, off"); await Press(At("OFF")); Check(Settings.FieldWorlds, "and on");
            await Tab("TOUCH"); await Pick("HIGH", () => Settings.Haptics == 2); await Pick("OFF", () => Settings.Haptics == 0); await Pick("LOW", () => Settings.Haptics == 1);
        }
        else
        {
            await Tab("SYSTEM"); await Pick("WINDOW", () => !Settings.Fullscreen); await Pick("FULLSCREEN", () => Settings.Fullscreen); await Press(At("ON")); Check(!Settings.FieldWorlds && Find("OFF") != null, "FIELD WORLDS off"); await Press(At("OFF")); Check(Settings.FieldWorlds, "and on");
        }
        await Tab("SOUND");
        foreach (var (name, get, bus) in new (string, Func<float>, string)[] { ("MUSIC", () => Settings.Music, "Music"), ("SOUND", () => Settings.Sound, "Sound") })
        {
            float y = Labels().Last(l => l.Text == name && l.IsVisibleInTree() && l.GetGlobalRect().Position.X > view.X * 0.36f).GetGlobalRect().GetCenter().Y; var rail = Scene.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => !c.IsQueuedForDeletion() && c.MouseFilter == Control.MouseFilterEnum.Stop && c.Size.Y is > 120 and < 140 && c.Size.X > 200).MinBy(c => Math.Abs(c.GetGlobalRect().GetCenter().Y - y) + (Tightly() ? Math.Abs(c.GetGlobalRect().Position.Y - y) : 0))!.GetGlobalRect();
            Vector2 On(float v) => new(rail.Position.X + 44 + (rail.Size.X - 104 - 44) * v, rail.GetCenter().Y);
            await Press(On(0.25f)); Check(Math.Abs(get() - 0.25f) < 0.01f && Told("25"), $"{name}: a press sets 25 ({get():0.00})"); await Drag(On(0.25f), On(0.6f)); Check(Math.Abs(get() - 0.6f) < 0.02f && Math.Abs(AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(bus)) - Mathf.LinearToDb(get() * get() * get())) < 0.1f, $"{name}: dragged to 60, heard at once ({get():0.00})");
            await Drag(On(0.6f), On(0) - new Vector2(60, 0)); Check(get() == 0 && AudioServer.IsBusMute(AudioServer.GetBusIndex(bus)) && Told("0"), $"{name}: past the end is 0, silent"); await Drag(On(0), On(1) + new Vector2(50, 0)); Check(get() == 1 && Told("100"), $"{name}: and 100"); ClockLook("sound, " + name);
        }
        // your name
        await Tab("PROFILE"); Check(Told(Lang.F("{0:N0} DP", 4850)), "your DP");
        if (ph)
        {
            await Press(At("RENAME")); Check(Sheet() && Told("YOUR NAME"), "RENAME opens the board"); ClockLook("rename"); await Shot("op_rename" + StageTail); await Type("Nope"); await Press(At("CANCEL")); Check(!Sheet() && Settings.PlayerName == "Player", "CANCEL keeps the old one"); await Press(At("RENAME")); await Type("Nope"); Call("OnBack"); await Wait(0.2); Check(!Sheet() && Scene is OptionsScreen && Settings.PlayerName == "Player", "so does back");
            await Press(At("RENAME")); await Type("Seto Kaiba the Great"); await Press(At("OK")); await Wait(0.2); Check(!Sheet() && Settings.PlayerName == "Seto Kaiba the" && OnDisk().Options.Name == "Seto Kaiba the" && Labels().Any(l => l.Text == "Seto Kaiba the"), $"a new name, 14 letters at most, saved ({Settings.PlayerName})");
        }
        else
        {
            var e = Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(x => !x.IsQueuedForDeletion()); await Press(At("RENAME")); Check(e.HasFocus() && e.GetSelectedText() == "Player", "RENAME: the name is ready to be typed over"); await Shot("op_rename" + StageTail);
            await Type("Seto Kaiba the Great"); await Key_(Key.Enter); Check(!e.HasFocus() && Settings.PlayerName == "Seto Kaiba the" && OnDisk().Options.Name == "Seto Kaiba the", $"ENTER: 14 letters at most, saved ({Settings.PlayerName})");
            await Press(e.GetGlobalRect().GetCenter()); Check(e.HasFocus(), "a press on the name too"); await Press(e.GetGlobalRect().GetCenter()); await Key_(Key.End); for (int i = 0; i < 14; i++) await Key_(Key.Backspace); await Press(At("SOUND")); await Press(At("PROFILE")); Check(Settings.PlayerName.Length > 0, $"an empty name is never kept ({Settings.PlayerName})");
        }
        ClockLook("profile, long name"); await Shot("op_long_name" + StageTail);
        // picture and frame
        var ch = Settings.PictureChoices.ToList(); string Name(int i) => Settings.PictureName(ch[i]); Control Cell(string tip) => Clickables().Last(c => c.TooltipText == tip && !c.IsQueuedForDeletion());
        await Press(At("PICTURE")); Check(Sheet() && Clickables().Count(c => ch.Any(i => Settings.PictureName(i) == c.TooltipText)) == ch.Count && ch.Count == 40, $"all {ch.Count} pictures"); ClockLook("picture", 2); await Shot("op_picture" + StageTail); await Press(At("BACK")); Check(!Sheet() && Settings.Picture == ch[0], "BACK changes nothing");
        await Press(At("PICTURE")); await Press(new Vector2(6, view.Y - 6)); Check(!Sheet() && Settings.Picture == ch[0], "nor does a press beside it"); await Press(At("PICTURE")); Call("OnBack"); await Wait(0.2); Check(!Sheet() && Scene is OptionsScreen, "back closes it first");
        await Press(At("PICTURE")); await Press(Cell(Name(1)).GetGlobalRect().GetCenter()); Check(!Sheet() && Settings.Picture == ch[1] && OnDisk().Options.Picture == ch[1], "another picture, saved"); await Press(new Vector2(ph ? FaceAt().X : FaceAt().X, FaceAt().Y)); Check(Sheet(), "a press on your picture opens them too"); await Press(At("BACK"));
        await Press(At("FRAME")); Check(Sheet() && Told("MORE FRAMES IN THE SHOP") && Clickables().Count(c => Shop.Frames.Any(f => Lang.Cosmetic(f.Name) == c.TooltipText)) == Shop.Frames.Count(f => Shop.Owns(p, f)), "only the frames you own, and where the others are"); ClockLook("frame", 2); await Shot("op_frame" + StageTail);
        await Press(Cell(Lang.Cosmetic(Shop.Frames.First(f => f.Key == "water").Name)).GetGlobalRect().GetCenter()); Check(!Sheet() && p.Frame == "water" && OnDisk().Profile.Frame == "water", "another frame, saved"); foreach (var f in Shop.Frames) p.Frames.Add(f.Key);
        await Press(At("FRAME")); Check(!Told("MORE FRAMES IN THE SHOP"), "all of them owned: no word about the shop"); ClockLook("all frames", 2); await Shot("op_frames_all" + StageTail); await Press(At("BACK"));
        // the save file: the system's window is answered here
        if (!ph) await Tab("SYSTEM");
        FileDialog Window() => Scene.FindChildren("*", "FileDialog", true, false).OfType<FileDialog>().Last(d => !d.IsQueuedForDeletion()); string file = dir + "/mine.crsave"; if (File.Exists(file)) File.Delete(file);
        await Press(At("EXPORT")); Window().EmitSignal(FileDialog.SignalName.FileSelected, file); await Wait(0.3); Check(File.Exists(file) && Sheet() && Told("SAVE EXPORTED") && Labels().Any(l => l.Text.Contains("mine.crsave")), "EXPORT: written, and it says where"); ClockLook("exported"); await Shot("op_exported" + StageTail); await Press(new Vector2(6, view.Y - 6)); Check(Sheet(), "a press beside a message leaves it"); await Press(At("OK")); Check(!Sheet(), "OK closes it");
        p.Dp = 77; await Press(At("IMPORT")); Window().EmitSignal(FileDialog.SignalName.FileSelected, file); await Wait(0.3); Check(Sheet() && Told("REPLACE YOUR SAVE?") && Labels().Any(l => l.Text.Contains("4850")), "IMPORT asks first and says what is in it"); ClockLook("import"); await Shot("op_import" + StageTail); await Press(At("CANCEL")); Check(!Sheet() && p.Dp == 77 && Session.Profile == p, "CANCEL keeps yours");
        File.WriteAllText(dir + "/bad.crsave", "nothing"); await Press(At("IMPORT")); Window().EmitSignal(FileDialog.SignalName.FileSelected, dir + "/bad.crsave"); await Wait(0.3); Check(Told("CAN'T IMPORT") && Session.Profile == p, "a file that isn't a save is refused"); ClockLook("can't import"); await Press(At("OK"));
        await Press(At("IMPORT")); Window().EmitSignal(FileDialog.SignalName.FileSelected, file); await Wait(0.3); await Press(At("REPLACE")); await Until(() => Scene is MainMenu); await Wait(1.5); Check(Session.Profile != p, "REPLACE: the save from the file is the one in play"); p = Session.Profile;   // --unlockall fills its DP and cards again
        await Go("res://ui/Options.tscn"); await Wait(0.5);
        if (!ph)
        {
            await Press(At("SYSTEM")); string sync = dir + "/sync"; if (Directory.Exists(sync)) Directory.Delete(sync, true); Directory.CreateDirectory(sync);
            await Press(At("SYNC")); Window().EmitSignal(FileDialog.SignalName.DirSelected, sync); await Wait(0.3); Check(Sheet() && SaveSync.On && Told("SYNC ON"), "SYNC with an empty folder"); ClockLook("sync on"); await Press(At("OK")); await Press(At("SYNC")); Check(Told("SYNC FOLDER") && Find("TURN OFF") != null, "again: where it is, and TURN OFF"); ClockLook("sync folder"); await Press(At("CANCEL")); Check(SaveSync.On, "CANCEL leaves it on"); await Press(At("SYNC")); await Press(At("TURN OFF")); Check(!SaveSync.On && Told("SYNC OFF"), "TURN OFF"); ClockLook("sync off"); await Press(At("OK"));
            Do(Scene, "Sheet", "SAVE FOUND", Lang.Tr("This folder already has a save.") + "\n" + Lang.Tr("Folder") + " — " + SaveSync.Sum(Session.Current) + "\n" + Lang.Tr("This PC") + " — " + SaveSync.Sum(Session.Current), () => { }, "USE FOLDER SAVE", "KEEP THIS PC'S", null, null, false); await Wait(0.3); ClockLook("save found"); await Shot("op_save_found" + StageTail); Call("OnBack"); await Wait(0.2);
        }
        // UPDATES in each state
        if (ph) await Press(At("GAME"));
        foreach (int st in Enumerable.Range(0, 7)) { Do(Scene, "UpdShow", st, "3.10.0", st == 5 ? "142 / 1140 MB" : "", st == 5 ? 0.3f : -1f); await Wait(0.2); ClockLook($"updates {st}"); if (st is 3 or 4 or 5) await Shot($"op_updates{st}" + StageTail); }
        Do(Scene, "UpdShow", 5, "3.10.0", Lang.Tr("Unpacking..."), -1f); await Wait(0.2); ClockLook("updates, installing");
        // RESET PROGRESS: dropped at every step, then done
        if (ph) await Press(At("PROFILE")); int dp = p.Dp, cards = p.Owned.Count; bool Same() => Session.Profile == p && p.Dp == dp && p.Owned.Count == cards && Scene is OptionsScreen;
        await Press(At("START OVER")); Check(Sheet() && Told("RESET PROGRESS?"), "START OVER asks"); ClockLook("reset"); await Shot("op_reset" + StageTail); await Press(At("CANCEL")); Check(!Sheet() && Same(), "CANCEL: nothing lost");
        await Press(At("START OVER")); await Press(At("CONTINUE")); Check(Sheet() && Told("ARE YOU SURE?"), "CONTINUE asks again"); ClockLook("reset 2"); var hold = At("HOLD TO RESET"); await Press(hold); await Wait(3.4); Check(Sheet() && Same(), "a short press resets nothing");
        Move(hold); Mouse(hold, true); await Wait(2.2); await Shot("op_hold" + StageTail); Mouse(hold, false); await Wait(1.6); Check(Sheet() && Same(), "let go after 2 seconds: nothing"); Move(hold); Mouse(hold, true); await Wait(1.5); Move(hold - new Vector2(0, 200), MouseButtonMask.Left); await Wait(2.2); Check(Sheet() && Same(), "slid off: nothing"); Mouse(hold - new Vector2(0, 200), false); await Press(At("CANCEL")); Check(!Sheet() && Same(), "CANCEL: nothing lost");
        await Press(At("START OVER")); await Press(At("CONTINUE")); Call("OnBack"); await Wait(0.2); Check(!Sheet() && Same(), "back: nothing lost");
        // the way back
        var back = Clickables().Last(c => c.Name == "Back").GetGlobalRect(); Check(back.HasPoint(new Vector2(TouchInput.Phone ? 82 : 70, TouchInput.Phone ? 56 : 82)), $"the way back is where it always is ({back})"); await Press(new Vector2(TouchInput.Phone ? 82 : 70, TouchInput.Phone ? 56 : 82)); await Until(() => Scene is MainMenu); await Wait(1.5); Check(Scene is MainMenu && Clocks().Count == 0, $"it leads back, every picture is let go ({string.Join(" ", Clocks())})");
        await Go("res://ui/Options.tscn"); await Wait(0.5); if (!ph) await Press(At("SYSTEM")); else await Press(At("PROFILE")); await Press(At("START OVER")); await Press(At("CONTINUE")); hold = At("HOLD TO RESET"); Move(hold); Mouse(hold, true); await Until(() => Scene is MainMenu); Mouse(hold, false); await Wait(1.5); Check(Scene is MainMenu && Session.Profile != p && File.Exists(ProjectSettings.GlobalizePath("user://save_test.before-reset.json")) | File.Exists(ProjectSettings.GlobalizePath("user://save.before-reset.json")) && Settings.PlayerName.Length > 0 && Lang.Code == lang, "held 3 seconds: a new start, your settings stay"); Directory.Delete(dir, true);

        bool Tightly() => ph && view.X < 1450;
        Vector2 FaceAt() => Clickables().Last(c => c.TooltipText == "PICTURE" && !c.IsQueuedForDeletion()).GetGlobalRect().GetCenter();
    }

    /// Runs on the screen before this one too.
    async Task OptionsSpeed()
    {
        bool ph = TouchInput.Phone; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var ms = new List<double>(); var early = new List<double>();
        for (int i = 0; i < 8; i++)
        {
            await Go("res://ui/MainMenu.tscn"); var sw = System.Diagnostics.Stopwatch.StartNew(); var painted = typeof(RiftMenu).GetMethod("Painted"); while (painted != null && !(bool)painted.Invoke(null, new object[] { "res://ui/Options.tscn" })!) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double read = sw.Elapsed.TotalMilliseconds;
            GetTree().ChangeSceneToFile("res://ui/Options.tscn"); for (int k = 0; k < 4; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (i > 1) { ms.Add(sw.Elapsed.TotalMilliseconds); early.Add(read); } await Wait(0.3);
        }
        ms.Sort(); early.Sort(); GD.Print($"SPEED open: {ms[ms.Count / 2]:0} ms, {early[early.Count / 2]:0} of them while the old screen still runs, textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB");
        await Wait(1); var tabs = ph ? new[] { "PROFILE", "GAME", "SOUND", "GRAPHICS", "TOUCH" } : new[] { "PROFILE", "GAME", "SOUND", "SYSTEM" };
        void Hit(string w) { var c = Find(w)!; Click(c); }
        foreach (var t in tabs) { int k = Array.IndexOf(tabs, t); await Measure($"tab {t}", 20, i => Hit(i % 2 == 0 ? t : tabs[(k + 1) % tabs.Length])); }
        Hit("GAME"); await Wait(0.5); await Measure("a choice", 40, i => Hit(i % 2 == 0 ? "FAST" : "NORMAL")); Hit("SOUND"); await Wait(0.5);
        var slider = Scene.FindChildren("*", "Control", true, false).OfType<Control>().First(c => !c.IsQueuedForDeletion() && c.MouseFilter == Control.MouseFilterEnum.Stop && c.Size.Y is > 60 and < 140 && c.Size.X > 200 && c is not ScrollContainer);
        await Measure("a slider moved", 60, i => slider.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = new Vector2(100 + i * 5, 40) }));
        await Wait(1); double t0 = Time.GetTicksUsec(); for (int i = 0; i < 300; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); GD.Print($"SPEED a still frame: {(Time.GetTicksUsec() - t0) / 300000:0.00} ms");
    }
}
