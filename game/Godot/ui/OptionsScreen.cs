using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Options, the clock tower (user's pick 2026-12-27; kit: rift/RiftMenu.Clock.cs): the tabs by day, the open one's settings at night. PC tabs PROFILE,
/// GAME, SOUND, SYSTEM (SCREEN, FIELD WORLDS, SAVE FILE with SYNC, UPDATES, RESET PROGRESS); phone tabs PROFILE (with SAVE FILE and RESET), GAME (with
/// UPDATES), SOUND, GRAPHICS, TOUCH. The tabs and rows: OptionsScreen.Phone.cs, one code for both. Here: pickers, save file, updates, reset.
public partial class OptionsScreen : RiftMenu
{
    protected override void OnBack()
    {
        if (CloseSheet != null) { CloseSheet(); return; }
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


    /// Round choices on the board, `cols` side by side (fewer where they don't fit); the picked one sits in a gold gear. Picking one applies it and closes.
    void Picker(string title, int n, float d, int cols, Func<int, float, Control> make, Func<int, bool> chosen, Action<int> pick, string? note = null)
    {
        bool ph = TouchInput.Phone; float gx = ph ? 40 : 38, gy = ph ? 18 : 34, side = ph ? 60 : 72, head = ph ? 92 : 116, foot = (ph ? CH : 74) + (ph ? 40 : 52) + (note != null ? 44 : 0); const float pad = 20;
        cols = Math.Max(1, Math.Min(Math.Min(cols, n), (int)((W - 2 * M - 2 * side + gx) / (d + gx)))); int rows = (n + cols - 1) / cols;
        float gw = cols * (d + gx) - gx, all = rows * (d + gy) - gy + 2 * pad, most = H - 36 - head - foot, h = head + Math.Min(all, most) + foot, w = Math.Max(gw + 2 * side, ph ? 760 : 700);
        var p = AwardSheet(new Vector2(w, h));
        Exact(p, title, Title, 38, Enamel, new Rect2(70, ph ? 36 : 44, w - 140, 56));
        var grid = TouchScroll(p, new Rect2(24, head, w - 48, Math.Min(all, most)), out _); grid.CustomMinimumSize = new Vector2(w - 48, all); float x0 = (w - gw) / 2 - 24;
        for (int k = 0; k < n; k++)
        {
            int i = k; bool on = chosen(i); var mid = new Vector2(x0 + k % cols * (d + gx) + d / 2, pad + k / cols * (d + gy) + d / 2); float size = on ? d * 0.84f : d;
            if (on) { Wheel(grid, "gear", mid, d * 0.62f); var back = new Control { Position = mid, MouseFilter = MouseFilterEnum.Ignore }; back.Draw += () => back.DrawCircle(Vector2.Zero, d * 0.46f, new Color(1, 0.965f, 0.86f), antialiased: true); grid.AddChild(back); }
            var cell = make(i, size); cell.Position = mid - new Vector2(size, size) / 2; cell.PivotOffset = new Vector2(size, size) / 2; grid.AddChild(cell);
            Click(cell, () => { UiSound(true); pick(i); Session.Save(); CloseSheet?.Invoke(); TouchChanged?.Invoke(); }, h_ => Ink_.Only(this, cell).TweenProperty(cell, "scale", h_ ? new Vector2(1.08f, 1.08f) : Vector2.One, 0.12));
        }
        float bh = ph ? CH : 74, by = h - bh - (ph ? 28 : 36);
        if (note != null) Exact(p, note, Award, 23, EnamelDim, new Rect2(60, by - 48, w - 120, 36));
        EnamelKey(p, new Rect2(w / 2 - 150, by, 300, bh), "BACK", () => CloseSheet?.Invoke());
    }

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

    void Updates(Control host, Rect2 r)
    {
        updHost = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore }; host.AddChild(updHost);
        UpdShow(0);
    }

    /// States: 0 ready, 1 checking, 2 up to date, 3 itch.io unreachable, 4 version `v` is out,
    /// 5 downloading / installing (`text` from the Updater; `p` 0..1, or -1 when the size is unknown), 6 failed.
    void UpdShow(int st, string v = "", string text = "", float p = -1)
    {
        if (!IsInstanceValid(this) || updHost == null || !IsInstanceValid(updHost)) return;
        foreach (var n in updHost.GetChildren()) n.QueueFree();
        float w = updHost.Size.X, h = updHost.Size.Y, bw = Math.Min(266, w * 0.46f), bh = TouchInput.Phone ? CH : 70, room = w - bw - 24;
        // one line under the other when `under` is given; a long one goes on to a second line, its size stays
        void Say(string s, Color c, string under = "", float to = 0)
        {
            to = to > 0 ? to : room; float up = under == "" ? h : h * 0.6f; int n = Award.GetMultilineStringSize(Lang.Tr(s), HorizontalAlignment.Left, to, 26).Y > (under == "" ? 80 : 46) ? 21 : 26;
            var l = Edged(Kit.Put(updHost, s, Award, n, c, Vector2.Zero, new Vector2(to, up), HorizontalAlignment.Left, wrap: true), NightEdge, 7); l.VerticalAlignment = VerticalAlignment.Center;
            if (under != "") NightText(updHost, under, Award, 20, Night2, new Rect2(0, up, to, h - up), HorizontalAlignment.Left);
        }
        void Act(string s, Action a) { var r = new Rect2(w - bw, (h - bh) / 2, bw, bh); if (s == "UPDATE") Solid(updHost, r, s, a, true); else EnamelKey(updHost, r, s, a); }
        void Page() => OS.ShellOpen(Updater.Page);
        // WHAT'S NEW, left of the check: the main menu's pages (MainMenu.News.cs). Returns the room left for words.
        float News() { bw = Math.Min(226, w * 0.35f); EnamelKey(updHost, new Rect2(w - 2 * bw - 14, (h - bh) / 2, bw, bh), "WHAT'S NEW", () => { MainMenu.NewsPlease = true; Transition.Go(this, "res://ui/MainMenu.tscn"); }); return w - 2 * bw - 14 - 16; }
        var ver = Lang.F("VERSION {0}", Updater.Current);
        switch (st)
        {
            case 0: room = News(); Say(ver, Night1); Act("CHECK NOW", CheckUpdates); break;
            case 1: Say("CHECKING", Night2); Dots(updHost, new Vector2(w - bw / 2 - 16, h / 2 - 4)); break;
            case 2: room = News(); Say("UP TO DATE", Night1, ver); Act("CHECK NOW", CheckUpdates); break;
            case 3: Say("CAN'T REACH ITCH.IO", Night2); Act("DOWNLOAD PAGE", Page); break;
            case 4: Say(Lang.F("{0} IS OUT", v), NightGold, ver); if (Updater.CanInstall) Act("UPDATE", () => InstallUpdate(v)); else Act("DOWNLOAD PAGE", Page); break;
            case 5:
                Say(p < 0 && text.Length > 0 && !text.Contains('/') ? "INSTALLING" : Lang.F("DOWNLOADING {0}", v), NightGold, p >= 0 ? " " : text, p >= 0 ? w - 170 : w);
                if (p >= 0) { NightText(updHost, Ltr(text), BodyBold, 24, Night1, new Rect2(w - 164, 0, 164, h * 0.6f), HorizontalAlignment.Right); GoldBarAt(updHost, new Rect2(0, h * 0.6f + 4, w, 22), p, true, Slot); }
                break;
            default: Say("COULDN'T UPDATE", Night2); Act("DOWNLOAD PAGE", Page); break;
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
            d.Color = NightGold;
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

    /// A message on the board; with `yes`, CANCEL and a REPLACE (or `yesText`) button, `red` when it leads to losing something. `hold`: it must be held 3 s.
    void Sheet(string title, string text, Action? yes, string yesText = "REPLACE", string noText = "CANCEL", Action? no = null, Action? hold = null, bool red = false)
    {
        bool ph = TouchInput.Phone; float w = Math.Min(W - 2 * M, hold != null ? 900 : 1140), tw = w - 130, bh = ph ? CH : 74, top = ph ? 94 : 112; const int size = 26; const float R = 124;
        float need = Body.GetMultilineStringSize(Lang.Tr(text), HorizontalAlignment.Center, tw, size).Y + 10, h = Math.Min(H - 24, Math.Max(340, top + need + (hold != null ? 2 * R + 60 : 0) + 34 + bh + (ph ? 34 : 46)));
        var p = AwardSheet(new Vector2(w, h), beside: false); float by = h - bh - (ph ? 34 : 46);
        Exact(p, title, Title, 38, Enamel, new Rect2(70, ph ? 36 : 46, w - 140, 56));
        var l = Kit.Put(p, text, Body, size, EnamelDim, new Vector2(65, top), new Vector2(tw, hold != null ? need : by - 24 - top), HorizontalAlignment.Center, wrap: true); if (hold == null) l.VerticalAlignment = VerticalAlignment.Center;
        void Do(Action? a) { CloseSheet?.Invoke(); a?.Invoke(); }
        if (yes == null && hold == null) { Solid(p, new Rect2(w / 2 - 150, by, 300, bh), "OK", () => Do(null), true); return; }
        float Wide(string s) => Award.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, 26).X + 64; float bw = Math.Clamp(Math.Max(Wide(yesText), Wide(noText)), 300, (w - 130 - 24) / 2);
        EnamelKey(p, new Rect2(w / 2 - 12 - bw, by, bw, bh), noText, () => Do(no), 24); var right = new Rect2(w / 2 + 12, by, bw, bh);
        if (hold != null) HoldPlate(p, right, yesText, 3, new Vector2(w / 2, (top + need + by) / 2), Math.Min(R, (by - top - need) / 2 - 24), () => Do(hold));
        else if (red) EnamelKey(p, right, yesText, () => Do(yes), 24, true);
        else Solid(p, right, yesText, () => Do(yes), true, 0.34f);
    }

    // ---------------------------------------------------------------- reset progress (2.6)
    // Two steps so nobody resets by accident: what is lost (with EXPORT suggested), then a button held for 3 s.

    void AskReset() => Sheet("RESET PROGRESS?",
        Lang.Tr("You lose your DP, cards, decks, cosmetics, rival levels and achievements, and pick a new starter deck. Your settings and saved replays stay.") + "\n" +
        (SaveSync.On ? Lang.Tr("Sync is turned off on this PC, so your other PCs keep their save.") + "\n" : "") +
        Lang.Tr("Choose EXPORT first if you might want this save back."),
        HoldReset, "CONTINUE", red: true);

    void HoldReset() => Sheet("ARE YOU SURE?", Lang.Tr("Hold the button for 3 seconds to start over."), null, "HOLD TO RESET", hold: () =>
    {
        Session.Reset();
        Transition.Go(this, "res://ui/MainMenu.tscn");
    });

    void Pictures()
    {
        var ch = Settings.PictureChoices.ToList();
        Picker("PICTURE", ch.Count, TouchInput.Phone ? 124 : 116, 8, (i, d) =>
        {
            var c = new Control { Size = new Vector2(d, d), TooltipText = Settings.PictureName(ch[i]) };
            c.Draw += () => { c.DrawCircle(c.Size / 2 + new Vector2(2, 5), d / 2, new Color(0, 0.05f, 0.08f, 0.25f), antialiased: true); c.DrawCircle(c.Size / 2, d / 2, new Color(0.88f, 0.647f, 0.24f), antialiased: true); };
            Pic(c, Settings.PictureOf(ch[i])!, new Vector2(4, 4), new Vector2(d - 8, d - 8)).Material = Kit.RoundedMat(1, 0.5f);
            return c;
        }, i => ch[i] == Settings.Picture, i => Settings.Picture = ch[i]);
    }

    void Frames()
    {
        var owned = Shop.Frames.Where(f => Shop.Owns(P, f)).ToList(); bool few = owned.Count <= 10;
        Picker("FRAME", owned.Count, TouchInput.Phone ? 168 : few ? 168 : 148, few ? 5 : 8, (i, d) =>
        {
            var c = new Control { Size = new Vector2(d, d), TooltipText = Lang.Cosmetic(owned[i].Name) };
            c.AddChild(Cosmetics.Framed(Avatar, owned[i].Key, d));
            return c;
        }, i => owned[i].Key == P.Frame, i => Shop.Equip(P, owned[i]), owned.Count < Shop.Frames.Length ? "MORE FRAMES IN THE SHOP" : null);
    }
}
