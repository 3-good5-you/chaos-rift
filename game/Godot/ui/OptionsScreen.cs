using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Options (Chaos Rift sample B, locked 2026-11-08): each setting straddles the rift, its name in the light, its
/// choice in the dark. Your profile bottom left: click the name to rename, the picture or frame word to choose.
public partial class OptionsScreen : RiftMenu
{
    readonly List<(Label L, ColorRect A, ColorRect B, float Y)> rows = new();
    readonly List<Action> refresh = new();
    Control? picker;

    protected override void OnBack()
    {
        if (picker != null) { ClosePicker(); return; }
        Session.Save();
        Transition.Go(this, "res://ui/MainMenu.tscn");
    }
    protected override int ItemCount => rows.Count;

    protected override void Build()
    {
        Rift(0.53f, 0.47f);
        Back();
        Put(this, "OPTIONS", Title, 60, Ink, new Vector2(80, 70));
        Hair(this, new Vector2(82, 146), 200, GoldC);
        float y = 260;
        Row(ref y, "LANGUAGE", Lang.All.Select(l => l.Name).ToArray(), () => Lang.Index, i => { Lang.Set(Lang.All[i].Code); Session.Save(); Transition.Go(this, "res://ui/Options.tscn"); });
        Row(ref y, "DUEL SPEED", Settings.Speeds.Select(s => s.Name).ToArray(), () => Settings.Speed, i => Settings.Speed = i);
        Row(ref y, "RESPONSES", Settings.ResponseModes, () => Settings.Responses, i => Settings.Responses = i);   // chain prompts: ON / AUTO / OFF (2026-11-21)
        Slider(ref y, "MUSIC", () => Settings.Music, v => { Settings.Music = v; Settings.Apply(false); });
        Slider(ref y, "SOUND", () => Settings.Sound, v => { Settings.Sound = v; Settings.Apply(false); });
        Row(ref y, "SCREEN", new[] { "FULLSCREEN", "WINDOW" }, () => Settings.Fullscreen ? 0 : 1, i => { Settings.Fullscreen = i == 0; Settings.Apply(); });
        Row(ref y, "SAVE FILE", new[] { "EXPORT", "IMPORT", "SYNC" }, () => -1, i => { if (i == 0) ExportSave(); else if (i == 1) ImportSave(); else SyncSave(); });
        Updates(ref y);
        Profile();
        Button(this, "DONE", new Vector2(W - 240, H - 100), OnBack);
        if (Demo.Arg("state") == "pictures") GetTree().CreateTimer(0.4).Timeout += Pictures;
        if (Demo.Arg("state") is { } us && us.StartsWith("upd")) UpdShow(int.Parse(us[3..]), "2.2.0", us == "upd5" ? "42 / 140 MB" : "", us == "upd5" ? 0.3f : -1);   // dev: the UPDATES row's states
        if (Demo.Arg("state") == "frames") GetTree().CreateTimer(0.4).Timeout += Frames;
    }

    /// The label in the light, right-aligned to the crack, with two diamonds that show on focus.
    Label Label(float y, string s)
    {
        float cx = CrackX(y + 14);
        var l = Put(this, s, Title, 30, Ink, new Vector2(cx - 760, y - 6), new Vector2(700, 44), HorizontalAlignment.Right);
        var a = Pip(this, new Vector2(cx - 30, y + 15), 10); var b = Pip(this, new Vector2(cx + 30, y + 15), 10);
        a.Visible = b.Visible = false;
        int k = rows.Count;
        rows.Add((l, a, b, y));
        var hit = new Control { Position = new Vector2(cx - 760, y - 20), Size = new Vector2(1400, 70) };
        AddChild(hit); MoveChild(hit, 1);
        hit.MouseFilter = MouseFilterEnum.Pass;
        hit.MouseEntered += () => SetFocus(k);
        return l;
    }

    void Row(ref float y, string name, string[] opts, Func<int> get, Action<int> set)
    {
        Label(y, name);
        float x = CrackX(y + 14) + 70;
        var setters = new List<Action<bool>>();
        for (int i = 0; i < opts.Length; i++)
        {
            int k = i;
            var (w, s) = Word(this, opts[i], new Vector2(x, y - 2), 26, get() == i, () => { set(k); UiSound(true); foreach (var f in refresh) f(); });
            setters.Add(s);
            x += w + 46;
        }
        refresh.Add(() => { for (int i = 0; i < setters.Count; i++) setters[i](get() == i); });
        y += 100;
    }

    void Slider(ref float y, string name, Func<float> get, Action<float> set)
    {
        Label(y, name);
        float x = CrackX(y + 14) + 70, w = 460, ly = y + 16;
        Hair(this, new Vector2(x, ly), w, Silver * new Color(1, 1, 1, 0.25f));
        var fill = Hair(this, new Vector2(x, ly - 0.5f), w * get(), GoldC, 2.5f);
        var knob = Pip(this, new Vector2(x + w * get(), ly + 0.5f), 16);
        var val = Put(this, $"{(int)(get() * 100)}", Thin, 24, Silver, new Vector2(x + w + 24, ly - 16));
        var hit = new Control { Position = new Vector2(x - 10, ly - 22), Size = new Vector2(w + 20, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        AddChild(hit);
        void At(float px)
        {
            float v = Mathf.Clamp((px - 10) / w, 0, 1);
            set(v);
            fill.Size = new Vector2(w * v, 2.5f); knob.Position = new Vector2(x + w * v - 8, ly + 0.5f - 8); val.Text = $"{(int)(v * 100)}";
        }
        hit.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb) At(mb.Position.X);
            else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } mm) At(mm.Position.X);
        };
        y += 100;
    }

    protected override void OnFocus(int old, int now)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            var (l, a, b, y) = rows[i];
            bool on = i == now;
            a.Visible = b.Visible = on;
            l.AddThemeColorOverride("font_color", on ? GoldDeep : Ink);
            if (on) bg.P("focus_y", (y + 14) / H);
        }
    }

    // ---------------------------------------------------------------- profile

    Control? profile;

    void Profile()
    {
        profile?.QueueFree();
        profile = new Control { Position = new Vector2(80, H - 200), Size = new Vector2(800, 130) };
        AddChild(profile);
        var pic = Cosmetics.Framed(Avatar, P.Frame, 110);
        profile.AddChild(pic);
        var hit = new Control { Size = new Vector2(110, 110), TooltipText = "Change picture" };
        profile.AddChild(hit);
        Click(hit, Pictures);
        var name = new LineEdit { Text = Settings.PlayerName, Position = new Vector2(124, 8), Size = new Vector2(520, 56), Flat = true, MaxLength = Settings.NameMax, SelectAllOnFocus = true, PlaceholderText = "Your name", TooltipText = "Click to rename" };
        name.AddThemeFontOverride("font", Title); name.AddThemeFontSizeOverride("font_size", 34);
        name.AddThemeColorOverride("font_color", Ink); name.AddThemeColorOverride("caret_color", Ink);
        name.AddThemeColorOverride("selection_color", GoldC with { A = 0.35f });
        name.TextChanged += t => { if (t.Trim().Length > 0) Settings.PlayerName = t.Trim(); };
        name.TextSubmitted += _ => name.ReleaseFocus();
        name.FocusExited += () => { name.Text = Settings.PlayerName; Session.Save(); };
        profile.AddChild(name);
        float x = 132;
        foreach (var (s, act) in new (string, Action)[] { ("RENAME", () => name.GrabFocus()), ("PICTURE", Pictures), ("FRAME", Frames) })
        {
            var l = Put(profile, s, Title, 17, Graphite, new Vector2(x, 72));
            Click(l, act, h => l.AddThemeColorOverride("font_color", h ? GoldDeep : Graphite));
            x += Title.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(17)).X + 34;
        }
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
        Put(picker, title, Title, 40, Silver, new Vector2(0, 110), new Vector2(W, 60), HorizontalAlignment.Center);
        Hair(picker, new Vector2(W / 2 - 100, 172), 200, GoldC);
        const float gap = 26;
        cols = Math.Min(cols, n);
        float x0 = (W - (cols * d + (cols - 1) * gap)) / 2, y0 = 240;
        for (int k = 0; k < n; k++)
        {
            int i = k;
            var cell = make(i);
            cell.Position = new Vector2(x0 + k % cols * (d + gap), y0 + k / cols * (d + gap + 20));
            cell.PivotOffset = new Vector2(d, d) / 2;
            picker.AddChild(cell);
            if (chosen(i)) Pip(picker, cell.Position + new Vector2(d / 2, d + 12), 9);
            Click(cell, () => { pick(i); Session.Save(); ClosePicker(); Profile(); }, h => Ink_.Only(this, cell).TweenProperty(cell, "scale", h ? new Vector2(1.08f, 1.08f) : Vector2.One, 0.12));
        }
        if (note != null) Put(picker, note, Thin, 20, Mist, new Vector2(0, H - 150), new Vector2(W, 30), HorizontalAlignment.Center);
        Button(picker, "BACK", new Vector2(W / 2, H - 90), ClosePicker, 22);
    }

    void ClosePicker() { picker?.QueueFree(); picker = null; }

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
            CurrentFile = save ? $"ChaosRift-{string.Concat(Settings.PlayerName.Where(c => !Path.GetInvalidFileNameChars().Contains(c)))}-{DateTime.Now:yyyy-MM-dd}.crsave" : "",
            CurrentDir = OS.GetSystemDir(OS.SystemDir.Documents),
        };
        d.FileSelected += p => { d.QueueFree(); picked(p); };
        d.Canceled += d.QueueFree;
        AddChild(d);
        d.PopupCentered();
    }

    void ExportSave() => FileWindow(true, p =>
    {
        try { Session.Export(p); Sheet("SAVE EXPORTED", Lang.F("Saved to {0}. Copy it to your other PC and choose IMPORT there.", p), null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Sheet("COULDN'T EXPORT", e.Message, null); }
    });

    void ImportSave() => FileWindow(false, p =>
    {
        SaveData.State s;
        try { s = SaveData.Import(p); }
        catch (SaveData.Changed) { Sheet("CAN'T IMPORT", "This save was changed outside the game, so it can't be loaded.", null); return; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { Sheet("CAN'T IMPORT", "That file isn't a Chaos Rift save, or it's from a newer version of the game.", null); return; }
        Sheet("REPLACE YOUR SAVE?",
            SaveSync.Sum(s) + "\n" +
            Lang.Tr("Your current progress will be replaced by this save."),
            () => { Session.Use(s); Transition.Go(this, "res://ui/MainMenu.tscn"); });
    });

    // ---------------------------------------------------------------- updates (2026-11-21, Menu Lab round 6 pick B)

    // The UPDATES row: the version and CHECK NOW; the answer shows in the row itself (checking, up to date, a new
    // version with UPDATE or DOWNLOAD PAGE, the download with its bar). Replaces a button top right + a dark sheet.
    float updY;
    readonly List<Node> updParts = new();

    void Updates(ref float y)
    {
        Label(y, "UPDATES");
        updY = y;
        UpdShow(0);
        y += 100;
    }

    /// States: 0 ready, 1 checking, 2 up to date, 3 itch.io unreachable, 4 version `v` is out,
    /// 5 downloading / installing (`text` from the Updater; `p` 0..1, or -1 when the size is unknown), 6 failed.
    void UpdShow(int st, string v = "", string text = "", float p = -1)
    {
        if (!IsInstanceValid(this)) return;
        foreach (var n in updParts) if (IsInstanceValid(n)) n.QueueFree();
        updParts.Clear();
        float y = updY, x0 = CrackX(y + 14) + 70, x = x0;
        static float Wd(string s, int size) => Title.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(size)).X;
        void Say(string s, Color c) { updParts.Add(Put(this, s, Title, 26, c, new Vector2(x, y - 2))); x += Wd(s, 26) + 46; }
        void Small(string s, Vector2 at) => updParts.Add(Put(this, s, Thin, 16, Mist, at));
        void Act(string s, Action a)
        {
            float h = MathF.Round(Z(20) * 2.1f), w = Wd(s, 20) + h * 2;   // Button's own size, so it is placed (and styled) on the dark side
            float by = y + 14;
            if (x + w > W - 40) { x = x0; by = y + 14 + 62; }   // longer translations: the button goes under the text
            updParts.Add(Button(this, s, new Vector2(x + w / 2, by), a, 20));
            x += w + 30;
        }
        void Page() => OS.ShellOpen(Updater.Page);
        switch (st)
        {
            case 0:
                int before = GetChildCount();
                x += Word(this, "CHECK NOW", new Vector2(x, y - 2), 26, false, CheckUpdates).W + 46;
                for (int i = before; i < GetChildCount(); i++) updParts.Add(GetChild(i));
                Small(Lang.F("VERSION {0}", Updater.Current), new Vector2(x, y + 6));
                break;
            case 1: Say("CHECKING", Mist); updParts.Add(Dots(new Vector2(x - 20, y + 16))); break;
            case 2: Say("UP TO DATE", Silver); Small(Lang.F("VERSION {0}", Updater.Current), new Vector2(x, y + 6)); break;
            case 3: Say("CAN'T REACH ITCH.IO", Mist); Act("DOWNLOAD PAGE", Page); break;
            case 4: Say(Lang.F("{0} IS OUT", v), GoldLight); if (Updater.CanInstall) Act("UPDATE", () => InstallUpdate(v)); else Act("DOWNLOAD PAGE", Page); break;
            case 5:
                Say(p < 0 && text.Length > 0 && !text.Contains('/') ? "INSTALLING" : Lang.F("DOWNLOADING {0}", v), GoldLight);
                if (p >= 0)
                {
                    updParts.Add(Hair(this, new Vector2(x0, y + 44), 460, Silver * new Color(1, 1, 1, 0.2f), 2));
                    updParts.Add(Hair(this, new Vector2(x0, y + 44), 460 * p, GoldC, 2));
                    Small(text, new Vector2(x0 + 480, y + 32));
                }
                else if (text.Length > 0) Small(text, new Vector2(x0, y + 36));
                break;
            default: Say("COULDN'T UPDATE", Mist); Act("DOWNLOAD PAGE", Page); break;
        }
    }

    /// Three pips that pulse one after another (checking).
    Control Dots(Vector2 at)
    {
        var root = new Control { Position = at, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(root);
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
        return root;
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

    Label Sheet(string title, string text, Action? yes, string yesText = "REPLACE", string noText = "CANCEL", Action? no = null)
    {
        ClosePicker();
        picker = new Control { Size = new Vector2(W, H), ZIndex = 20 };
        picker.SetMeta("dark", true);
        picker.AddChild(new ColorRect { Size = picker.Size, Color = new Color(0.02f, 0.02f, 0.03f, 0.95f), MouseFilter = MouseFilterEnum.Stop });
        AddChild(picker);
        Put(picker, title, Title, 40, Silver, new Vector2(0, H * 0.32f), new Vector2(W, 60), HorizontalAlignment.Center);
        Hair(picker, new Vector2(W / 2 - 100, H * 0.32f + 62), 200, GoldC);
        var t = Put(picker, text, Body, 24, Mist, new Vector2(W / 2 - 520, H * 0.32f + 100), new Vector2(1040, 140), HorizontalAlignment.Center);
        t.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (yes == null) { Button(picker, "OK", new Vector2(W / 2, H * 0.72f), ClosePicker, 24); return t; }
        Button(picker, yesText, new Vector2(W / 2 - 160, H * 0.72f), () => { ClosePicker(); yes(); }, 24);
        Button(picker, noText, new Vector2(W / 2 + 160, H * 0.72f), () => { ClosePicker(); no?.Invoke(); }, 24);
        return t;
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
