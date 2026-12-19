using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Options: one tab layout on PC and phone (Android round-1 variant A, locked 2026-12-06; PC moved onto it for 2.6):
/// a tab rail on the light side, the open tab's rows on the dark side (OptionsScreen.Phone.cs). PC tabs PROFILE, GAME,
/// SOUND, SYSTEM (SCREEN, SAVE FILE with SYNC, UPDATES, RESET PROGRESS); phone tabs keep GRAPHICS and TOUCH.
public partial class OptionsScreen : RiftMenu
{
    Control? picker;

    protected override void OnBack()
    {
        if (picker != null) { ClosePicker(); return; }
        Session.Save();
        Transition.Go(this, "res://ui/MainMenu.tscn");
    }

    protected override void Build()
    {
        TabBuild();   // OptionsScreen.Phone.cs
        if (Demo.Arg("state") == "pictures") GetTree().CreateTimer(0.4).Timeout += Pictures;
        if (Demo.Arg("state") == "frames") GetTree().CreateTimer(0.4).Timeout += Frames;
        if (Demo.Arg("state") is { } us && us.StartsWith("upd")) UpdShow(int.Parse(us[3..]), "2.2.0", us == "upd5" ? "42 / 140 MB" : "", us == "upd5" ? 0.3f : -1);   // dev: the UPDATES row's states (with --phonetab=SYSTEM)
        if (Demo.Arg("state") == "reset") GetTree().CreateTimer(0.4).Timeout += AskReset;
        if (Demo.Arg("state") == "resethold") GetTree().CreateTimer(0.4).Timeout += HoldReset;
    }


    /// A grid of round choices over a dark sheet; picking one applies it and closes.
    void Picker(string title, int n, float d, int cols, Func<int, Control> make, Func<int, bool> chosen, Action<int> pick, string? note = null)
    {
        ClosePicker();
        picker = new Control { Size = new Vector2(W, H), ZIndex = 20 };
        picker.SetMeta("dark", true);
        var shade = new ColorRect { Size = picker.Size, Color = new Color(0.02f, 0.02f, 0.03f, 0.95f), MouseFilter = MouseFilterEnum.Stop };
        shade.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) ClosePicker(); };
        shade.SetMeta("rmb", true); picker.AddChild(shade);
        AddChild(picker);
        bool ph = TouchInput.Phone;
        Put(picker, title, Title, ph ? 34 : 40, Silver, new Vector2(0, ph ? 26 : 110), new Vector2(W, 60), HorizontalAlignment.Center);
        Hair(picker, new Vector2(W / 2 - 100, ph ? 80 : 172), 200, GoldC);
        const float gap = 26;
        // phone: as many columns as fit, the grid swipes up and down between the title and BACK
        if (ph) cols = Math.Max(1, (int)((W - 2 * M + gap) / (d + gap)));
        cols = Math.Min(cols, n);
        Control grid = picker;
        float x0 = (W - (cols * d + (cols - 1) * gap)) / 2, y0 = 240;
        if (ph)
        {
            float top = 104, bottom = H - M - CH - (note != null ? 52 : 16);
            grid = TouchScroll(picker, new Rect2(0, top, W, bottom - top), out _);
            grid.CustomMinimumSize = new Vector2(W, 14 + (n + cols - 1) / cols * (d + gap + 20));
            y0 = 14;
        }
        for (int k = 0; k < n; k++)
        {
            int i = k;
            var cell = make(i);
            cell.Position = new Vector2(x0 + k % cols * (d + gap), y0 + k / cols * (d + gap + 20));
            cell.PivotOffset = new Vector2(d, d) / 2;
            grid.AddChild(cell);
            if (chosen(i)) Pip(grid, cell.Position + new Vector2(d / 2, d + 12), 9);
            Click(cell, () => { pick(i); Session.Save(); ClosePicker(); TouchChanged?.Invoke(); }, h => Ink_.Only(this, cell).TweenProperty(cell, "scale", h ? new Vector2(1.08f, 1.08f) : Vector2.One, 0.12));
        }
        if (note != null) Put(picker, note, Thin, ph ? 18 : 20, Mist, new Vector2(0, ph ? H - M - CH - 44 : H - 150), new Vector2(W, 30), HorizontalAlignment.Center);
        if (ph) PButton(picker, new Rect2(W / 2 - 160, H - M - CH, 320, CH), "BACK", false, ClosePicker);
        else Button(picker, "BACK", new Vector2(W / 2, H - 90), ClosePicker, 22);
    }

    void ClosePicker() { picker?.QueueFree(); picker = null; }

    protected override void DevOverlay(string o)
    {
        if (o == "picture") Pictures();
        else if (o == "frame") Frames();
        else if (o == "sheet") Sheet("REPLACE YOUR SAVE?", "Your current progress will be replaced by this save.", () => { });
        else base.DevOverlay(o);
    }


    // ---------------------------------------------------------------- save file (2026-11-18)
    // EXPORT writes your progress (signed + scrambled, Engine/SaveData.cs Pack) where you choose: carry it to
    // another PC and IMPORT it there. A file edited by hand, or anything that isn't a save, is refused.

    /// The system's own open / save window.
    void FileWindow(bool save, Action<string> picked)
    {
        var d = new FileDialog
        {
            FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true, Filters = new[] { "*.crsave ; " + Lang.Tr("Chaos Rift save") },
            CurrentFile = save ? SaveName() : "",
            CurrentDir = OS.GetSystemDir(OS.SystemDir.Documents),
        };
        d.FileSelected += p => { d.QueueFree(); picked(p); };
        d.Canceled += d.QueueFree;
        AddChild(d);
        d.PopupCentered();
    }

    /// Android's picker answers content://...primary%3ADocuments%2FChaosRift.crsave: show it as Documents/ChaosRift.crsave.
    static string Shown(string p) => p.StartsWith("content://") ? Uri.UnescapeDataString(p).Split(':').Last() : p;

    static string SaveName() => $"ChaosRift-{string.Concat(Settings.PlayerName.Where(c => !Path.GetInvalidFileNameChars().Contains(c)))}-{DateTime.Now:yyyy-MM-dd-HHmm}.crsave";

    void ExportSave()
    {
        // Android: straight into Download, no picker. Writing to the picker's content:// address said EXPORTED but left
        // no file on players' phones (2.6.4 report). An app may add its own files to Download without any permission.
        if (OS.HasFeature("android"))
        {
            var p = Path.Combine(OS.GetSystemDir(OS.SystemDir.Downloads), SaveName());
            try
            {
                Session.Export(p);
                Sheet("SAVE EXPORTED", Lang.F("Saved to {0}. Copy it to your other PC and choose IMPORT there.", "Download/" + Path.GetFileName(p)), null);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Export to Download failed: {e.Message}"); }
        }
        FileWindow(true, p =>
        {
            try { Session.Export(p); Sheet("SAVE EXPORTED", Lang.F("Saved to {0}. Copy it to your other PC and choose IMPORT there.", Shown(p)), null); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Sheet("COULDN'T EXPORT", e.Message, null); }
        });
    }

    void ImportSave() => FileWindow(false, p =>
    {
        SaveData.State s;
        try { s = SaveData.ImportText(Session.ReadPicked(p)); }
        catch (SaveData.Changed) { Sheet("CAN'T IMPORT", "This save was changed outside the game, so it can't be loaded.", null); return; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { Sheet("CAN'T IMPORT", "That file isn't a Chaos Rift save, or it's from a newer version of the game.", null); return; }
        Sheet("REPLACE YOUR SAVE?",
            SaveSync.Sum(s) + "\n" +
            Lang.Tr("Your current progress will be replaced by this save."),
            () => { Session.Use(s); Transition.Go(this, "res://ui/MainMenu.tscn"); });
    });

    // ---------------------------------------------------------------- updates (2026-11-21; in the SYSTEM tab for 2.6)

    // The UPDATES row: what the check says on the left, its button on the right (CHECK NOW, UPDATE or DOWNLOAD PAGE),
    // the download bar under it.
    Control? updHost;

    float Updates(Control host, Vector2 at, float w)
    {
        Put(host, "UPDATES", Title, 20, Mist, at + new Vector2(6, 0));
        updHost = new Control { Position = at + new Vector2(0, 36), Size = new Vector2(w, CH + 36) };
        host.AddChild(updHost);
        UpdShow(0);
        return at.Y + 36 + CH + 36 + 18;
    }

    /// States: 0 ready, 1 checking, 2 up to date, 3 itch.io unreachable, 4 version `v` is out,
    /// 5 downloading / installing (`text` from the Updater; `p` 0..1, or -1 when the size is unknown), 6 failed.
    void UpdShow(int st, string v = "", string text = "", float p = -1)
    {
        if (!IsInstanceValid(this) || updHost == null || !IsInstanceValid(updHost)) return;
        foreach (var n in updHost.GetChildren()) n.QueueFree();
        float w = updHost.Size.X, half = w / 2;
        void Say(string s, Color c) => Put(updHost, s, Title, 24, c, new Vector2(6, CH / 2 - 26), new Vector2(half - 20, 36)).ClipText = true;
        void Small(string s) => Put(updHost, s, Thin, 16, Mist, new Vector2(6, CH / 2 + 8));
        void Act(string s, Action a) => PButton(updHost, new Rect2(half, 0, half, CH), s, false, a, main: s == "UPDATE");
        void Page() => OS.ShellOpen(Updater.Page);
        var ver = Lang.F("VERSION {0}", Updater.Current);
        switch (st)
        {
            case 0: Say(ver, Silver); Act("CHECK NOW", CheckUpdates); break;
            case 1: Say("CHECKING", Mist); Dots(updHost, new Vector2(half + 30, CH / 2 - 4)); break;
            case 2: Say("UP TO DATE", Silver); Small(ver); Act("CHECK NOW", CheckUpdates); break;
            case 3: Say("CAN'T REACH ITCH.IO", Mist); Act("DOWNLOAD PAGE", Page); break;
            case 4: Say(Lang.F("{0} IS OUT", v), GoldLight); Small(ver); if (Updater.CanInstall) Act("UPDATE", () => InstallUpdate(v)); else Act("DOWNLOAD PAGE", Page); break;
            case 5:
                Say(p < 0 && text.Length > 0 && !text.Contains('/') ? "INSTALLING" : Lang.F("DOWNLOADING {0}", v), GoldLight);
                if (p >= 0)
                {
                    Hair(updHost, new Vector2(6, CH + 14), w - 12, Silver * new Color(1, 1, 1, 0.2f), 2);
                    Hair(updHost, new Vector2(6, CH + 14), (w - 12) * p, GoldC, 2);
                    Put(updHost, text, Thin, 16, Mist, new Vector2(half, CH / 2 - 10));
                }
                else if (text.Length > 0) Small(text);
                break;
            default: Say("COULDN'T UPDATE", Mist); Act("DOWNLOAD PAGE", Page); break;
        }
    }

    /// Three pips that pulse one after another (checking).
    static void Dots(Control host, Vector2 at)
    {
        var root = new Control { Position = at, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(root);
        for (int i = 0; i < 3; i++)
        {
            var d = Pip(root, new Vector2(i * 16, 0), 8);
            d.Color = Mist;
            var tw = d.CreateTween().SetLoops();
            tw.TweenInterval(i * 0.15);
            tw.TweenProperty(d, "modulate:a", 0.2f, 0.3);
            tw.TweenProperty(d, "modulate:a", 1f, 0.3);
            tw.TweenInterval(0.3 - i * 0.15);
        }
    }

    void CheckUpdates()
    {
        UpdShow(1);
        Updater.Look(this, v => UpdShow(v == null ? 3 : v == "" ? 2 : 4, v ?? ""));
    }

    void InstallUpdate(string v)
    {
        UpdShow(5, v);
        Updater.Install(this, text =>
        {
            // "Downloading the update...  12 / 140 MB": the numbers drive the bar
            var m = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)\s*/\s*(\d+)");
            float all = m.Success ? float.Parse(m.Groups[2].Value) : 0;
            if (all > 0) UpdShow(5, v, $"{m.Groups[1].Value} / {m.Groups[2].Value} MB", Math.Clamp(float.Parse(m.Groups[1].Value) / all, 0, 1));
            else UpdShow(5, v, Lang.Tr(text));
        }, why => { GD.PrintErr("update failed: " + why); UpdShow(6); });
    }

    /// A message over a dark sheet; with `yes`, a REPLACE (or `yesText`) button too.
    /// SYNC (2026-11-30): a shared folder (Dropbox, OneDrive, Google Drive, a NAS) that every save also goes to
    /// (ui/SaveSync.cs). Pick the same folder on each PC. Already set: shows it, with TURN OFF.
    void SyncSave()
    {
        if (SaveSync.On)
        {
            Sheet("SYNC FOLDER", Lang.F("Your progress is also saved to {0}.", SaveSync.Folder), () => { SaveSync.Off(); Sheet("SYNC OFF", Lang.Tr("Your progress is saved on this PC only."), null); }, "TURN OFF");
            return;
        }
        var d = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenDir, Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true,
            CurrentDir = OS.GetSystemDir(OS.SystemDir.Documents),
        };
        d.DirSelected += p => { d.QueueFree(); SyncTo(p); };
        d.Canceled += d.QueueFree;
        AddChild(d);
        d.PopupCentered();
    }

    void SyncTo(string folder)
    {
        string on = Lang.F("Your progress is now also saved to {0}. Choose the same folder on your other PCs.", folder);
        SaveSync.Use(folder);
        switch (SaveSync.Pending(Session.Current))
        {
            case null: Sheet("SYNC ON", on, null); break;
            case { Theirs: null }:
                SaveSync.Off();
                Sheet("CAN'T SYNC", Lang.Tr("The save in that folder can't be loaded. It may be from a newer version of the game."), null);
                break;
            case var o:
                Sheet("SAVE FOUND", Lang.Tr("This folder already has a save.") + "\n" + Lang.Tr("Folder") + " — " + SaveSync.Sum(o.Theirs) + "\n" + Lang.Tr("This PC") + " — " + SaveSync.Sum(Session.Current),
                    () => { SaveSync.Take(o); Transition.Go(this, "res://ui/MainMenu.tscn"); }, "USE FOLDER SAVE",
                    "KEEP THIS PC'S", () => { SaveSync.Keep(o); Sheet("SYNC ON", on, null); });
                break;
        }
    }

    /// `hold`: the yes button must be held 3 s (RESET PROGRESS).
    Label Sheet(string title, string text, Action? yes, string yesText = "REPLACE", string noText = "CANCEL", Action? no = null, Action? hold = null)
    {
        ClosePicker();
        picker = new Control { Size = new Vector2(W, H), ZIndex = 20 };
        picker.SetMeta("dark", true);
        picker.AddChild(new ColorRect { Size = picker.Size, Color = new Color(0.02f, 0.02f, 0.03f, 0.95f), MouseFilter = MouseFilterEnum.Stop });
        AddChild(picker);
        bool ph = TouchInput.Phone;
        float ty = H * (ph ? 0.2f : 0.32f);
        Put(picker, title, Title, 40, Silver, new Vector2(0, ty), new Vector2(W, 60), HorizontalAlignment.Center);
        Hair(picker, new Vector2(W / 2 - 100, ty + 62), 200, GoldC);
        var t = Put(picker, text, Body, 24, Mist, new Vector2(W / 2 - 520, ty + 100), new Vector2(1040, 140), HorizontalAlignment.Center);
        t.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (hold != null)
        {
            float by = ph ? H - M - CH : H * 0.72f - CH / 2;
            PButton(picker, new Rect2(W / 2 - 330, by, 320, CH), noText, false, ClosePicker);
            HoldButton(picker, new Rect2(W / 2 + 10, by, 320, CH), yesText, 3, () => { ClosePicker(); hold(); });
            return t;
        }
        if (ph)
        {
            // phone: the choices as touch buttons at the foot, the main one gold
            if (yes == null) { PButton(picker, new Rect2(W / 2 - 160, H - M - CH, 320, CH), "OK", false, ClosePicker, main: true); return t; }
            PButton(picker, new Rect2(W / 2 - 330, H - M - CH, 320, CH), noText, false, () => { ClosePicker(); no?.Invoke(); });
            PButton(picker, new Rect2(W / 2 + 10, H - M - CH, 320, CH), yesText, false, () => { ClosePicker(); yes(); }, main: true);
            return t;
        }

        if (yes == null) { Button(picker, "OK", new Vector2(W / 2, H * 0.72f), ClosePicker, 24); return t; }
        Button(picker, yesText, new Vector2(W / 2 - 160, H * 0.72f), () => { ClosePicker(); yes(); }, 24);
        Button(picker, noText, new Vector2(W / 2 + 160, H * 0.72f), () => { ClosePicker(); no?.Invoke(); }, 24);
        return t;
    }

    // ---------------------------------------------------------------- reset progress (2.6)
    // Two steps so nobody resets by accident: what is lost (with EXPORT suggested), then a button held for 3 s.

    void AskReset() => Sheet("RESET PROGRESS?",
        Lang.Tr("You lose your DP, cards, decks, cosmetics, rival levels and achievements, and pick a new starter deck. Your settings and saved replays stay.") + "\n" +
        (SaveSync.On ? Lang.Tr("Sync is turned off on this PC, so your other PCs keep their save.") + "\n" : "") +
        Lang.Tr("Choose EXPORT first if you might want this save back."),
        HoldReset, "CONTINUE");

    void HoldReset() => Sheet("ARE YOU SURE?", Lang.Tr("Hold the button for 3 seconds to start over."), null, "HOLD TO RESET", hold: () =>
    {
        Session.Reset();
        Transition.Go(this, "res://ui/MainMenu.tscn");
    });

    /// A pill that fills while pressed and fires after `secs`; letting go or sliding off empties it.
    Control HoldButton(Control host, Rect2 r, string s, float secs, Action act)
    {
        var root = new Control { Position = r.Position, Size = r.Size, MouseDefaultCursorShape = CursorShape.PointingHand };
        host.AddChild(root);
        float p = 0;
        Tween? tw = null;
        var red = new Color(0.86f, 0.27f, 0.27f);
        int rad = (int)(r.Size.Y / 2);
        root.Draw += () =>
        {
            root.DrawStyleBox(Box(new Color(0, 0, 0, 0.45f), red with { A = 0.75f }, 1.5f, rad), new Rect2(Vector2.Zero, r.Size));
            if (p > 0) root.DrawStyleBox(Box(red with { A = 0.85f }, default, 0, rad), new Rect2(0, 0, Math.Max(r.Size.Y, r.Size.X * p), r.Size.Y));
        };
        var l = Put(root, s, Title, 20, Silver, new Vector2(0, Z(20) * 0.12f), r.Size, HorizontalAlignment.Center);
        l.VerticalAlignment = VerticalAlignment.Center;
        void Stop() { tw?.Kill(); tw = null; p = 0; root.QueueRedraw(); }
        root.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
            if (!mb.Pressed) { Stop(); return; }
            if (tw != null) return;
            UiSound(false);
            tw = root.CreateTween();
            tw.TweenMethod(Callable.From<float>(v => { p = v; root.QueueRedraw(); }), 0f, 1f, secs);
            tw.TweenCallback(Callable.From(() => { tw = null; UiSound(true); act(); }));
        };
        root.MouseExited += Stop;
        if (Demo.Arg("state") == "resethold") { p = 0.55f; root.QueueRedraw(); }   // dev shot: half held
        return root;
    }

    void Pictures()
    {
        var ch = Settings.PictureChoices.ToList();
        Picker("PICTURE", ch.Count, 110, 8, i =>
        {
            var c = new Control { Size = new Vector2(110, 110), TooltipText = Settings.Pictures[ch[i]] };
            Pic(c, CardArt.Picture(Settings.PictureCard(ch[i])!), new Vector2(5, 5), new Vector2(100, 100)).Material = Kit.RoundedMat(1, 0.5f);
            return c;
        }, i => ch[i] == Settings.Picture, i => Settings.Picture = ch[i]);
    }

    void Frames()
    {
        var owned = Shop.Frames.Where(f => Shop.Owns(P, f)).ToList();
        Picker("FRAME", owned.Count, 150, 6, i =>
        {
            var c = new Control { Size = new Vector2(150, 150), TooltipText = Lang.Cosmetic(owned[i].Name) };
            c.AddChild(Cosmetics.Framed(Avatar, owned[i].Key, 150));
            return c;
        }, i => owned[i].Key == P.Frame, i => Shop.Equip(P, owned[i]), owned.Count < Shop.Frames.Length ? "MORE FRAMES IN THE SHOP" : null);
    }
}
