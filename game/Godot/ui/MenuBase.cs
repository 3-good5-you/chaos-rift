using Godot;

namespace PoC.Game.UI;

/// Shared plumbing for menu screens: menu entries, keyboard/mouse focus, sounds, and a screenshot
/// mode (`-- --shot=path.png [--hover=N] [--delay=S]`) used to capture previews.
public abstract partial class MenuBase : Control
{
    public static readonly string[] Items = { "Duel", "Tournament", "LAN Duel", "Deck Builder", "Card List", "Shop", "Options", "Quit" };

    protected int Focus = -1;

    /// Number of focusable entries (defaults to the main menu items).
    protected virtual int ItemCount => Items.Length;

    /// Esc / back button. Nothing by default.
    protected virtual void OnBack() { }

    /// True on screens redone in the ink look: the shared chips, panels and card tiles draw in cream ink (Kit.InkTheme).
    protected virtual bool Inked => false;

    /// Background music; null for none. Master Duel OST in `assets/audio/md/`.
    protected virtual string? MusicPath => Md("menu_01");

    /// A Master Duel track; with a count, a random one of `<kind>_01..count`.
    protected static string Md(string kind, int count = 0) =>
        $"res://assets/audio/md/{kind}{(count > 0 ? $"_{GD.RandRange(1, count):00}" : "")}.mp3";
    AudioStreamPlayer? music, sfx;
    AudioStream? cursorSnd, decideSnd;
    string? shotPath;
    int shotHover = -1;
    double shotDelay = 3.2, clock;
    bool shotDone;
    static bool wentTo;

    /// Phone (TouchInput.Phone, Android 2026-12-06): how many canvas units tall this screen is laid out. 720 = the phone
    /// canvas as it is (everything 1.5x a PC); a screen with more to show asks for more and is drawn that much smaller,
    /// so nothing runs off the screen.
    protected virtual float PhoneHeight => 720;
    /// The size this screen lays out in: the viewport, or on a phone the taller canvas PhoneHeight asks for.
    protected Vector2 Canvas;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Canvas = GetViewportRect().Size;
        if (TouchInput.Phone && PhoneHeight > Canvas.Y + 1)
        {
            float s = Canvas.Y / PhoneHeight;
            Canvas /= s;
            SetAnchorsPreset(LayoutPreset.TopLeft);
            Position = Vector2.Zero; Size = Canvas; Scale = Vector2.One * s;
        }
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--shot=")) shotPath = a[7..];
            else if (a.StartsWith("--hover=")) shotHover = int.Parse(a[8..]);
            else if (a.StartsWith("--goto=") && !wentTo) { wentTo = true; var to = a[7..]; GetTree().CreateTimer(1.5).Timeout += () => Transition.Go(this, to); } // transition test (once: the next screen reads the same args)
            else if (a.StartsWith("--delay=")) shotDelay = double.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture);
        }
        Session.Load();
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--lang=")) is { } lg) Lang.Set(lg[7..]);   // dev: screenshots per language
        Kit.InkTheme = Inked;
        Settings.Apply(window: shotPath == null && !DuelField.Rehearsing);
        if (shotPath == null && !DuelField.Rehearsing)
        {
            music = Music(this, MusicPath);
            sfx = new AudioStreamPlayer { VolumeDb = -6, Bus = "Sound" };
            AddChild(sfx);
            cursorSnd = GD.Load<AudioStream>("res://assets/audio/md/se/SE_MENU_SELECT_01.wav");
            decideSnd = GD.Load<AudioStream>("res://assets/audio/md/se/SE_MENU_DECIDE.wav");
        }
        Late.Opening = this is RiftMenu;
        try { Build(); } finally { Late.Opening = false; }
        AfterBuild();
        Fonts.Lab(this);
    }

    /// True while capturing a screenshot (`--shot`): no audio.
    protected bool Shooting => shotPath != null;

    static AudioStreamPlayer? shared;
    static string? playing;
    static bool looping = true;
    static Tween? fade;
    static bool MenuTrack(string? p) => p != null && (p.Contains("/menu_") || p.Contains("/solo_gate"));

    /// One music player for the whole game (on the tree root), so changing screens never restarts the song:
    /// a menu screen keeps whatever menu track is already playing; other tracks (duel, a mode's own) swap in; null stops it.
    static AudioStreamPlayer? Music(Node from, string? path)
    {
        if (shared == null || !IsInstanceValid(shared))
        {
            shared = new AudioStreamPlayer { VolumeDb = -3, Bus = "Music" };
            shared.Finished += () => { if (looping) shared.Play(); };
            from.GetTree().Root.CallDeferred(Node.MethodName.AddChild, shared);
            playing = null;
        }
        if (path == null) { fade?.Kill(); shared.Stop(); playing = null; return shared; }
        if (path == playing || (MenuTrack(path) && MenuTrack(playing))) return shared;
        Swap(path, true);
        return shared;
    }

    /// Change the song: over a playing one it dips and rises instead of a hard cut. The fade belongs to the player, not to
    /// the screen, so leaving a screen halfway through it can't leave the music quiet.
    static void Swap(string path, bool loop)
    {
        fade?.Kill();
        playing = path;
        var stream = GD.Load<AudioStream>(path);   // read now, not halfway through the fade
        if (!shared!.Playing) { shared.VolumeDb = -3; Start(); return; }
        fade = shared.CreateTween();
        fade.TweenProperty(shared, "volume_db", -40f, 0.7).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        fade.TweenCallback(Callable.From(Start));
        fade.TweenProperty(shared, "volume_db", -3f, 0.9).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        void Start()
        {
            looping = loop;
            shared.Stream = stream;
            if (shared.IsInsideTree()) shared.Play(); else shared.Autoplay = true;
        }
    }

    /// Swap the background music (the duel's keycard / climax tracks). Ignored while shooting.
    protected void SetMusic(string path, bool loop = true)
    {
        if (music != null) Swap(path, loop);
    }

    /// Build the scene graph and start the intro animation.
    protected abstract void Build();

    /// Runs once the screen is built (Rift menus: the achievement unlock pop-ups).
    protected virtual void AfterBuild() { }

    /// Visual update when the focused item changes (old may be -1).
    protected abstract void OnFocus(int old, int now);

    /// Visual feedback when an item is chosen. No screens exist behind the items yet.
    protected abstract void OnChoose(int index);

    public void SetFocus(int i)
    {
        if (i == Focus) return;
        int old = Focus;
        Focus = i;
        OnFocus(old, i);
        Play(cursorSnd);
    }

    public void Choose(int i)
    {
        SetFocus(i);
        Play(decideSnd);
        OnChoose(i);
    }

    /// The cursor tick or the decide sound, for screens with their own buttons.
    protected void UiSound(bool decide) => Play(decide ? decideSnd : cursorSnd);

    void Play(AudioStream? s)
    {
        if (sfx == null || s == null) return;
        sfx.Stream = s;
        sfx.Play();
    }

    /// Right click = back (the same as Esc), unless what is under the cursor has a right click of its own ("rmb").
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) return;
        for (Node? n = GetViewport().GuiGetHoveredControl(); n != null; n = n.GetParent()) if (n.HasMeta("rmb")) return;
        GetViewport().SetInputAsHandled();
        Input.ParseInputEvent(new InputEventAction { Action = "ui_cancel", Pressed = true });
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel")) { OnBack(); return; }
        if (e.IsActionPressed("ui_down") || e.IsActionPressed("ui_right")) SetFocus(Focus < 0 ? 0 : (Focus + 1) % ItemCount);
        else if (e.IsActionPressed("ui_up") || e.IsActionPressed("ui_left")) SetFocus(Focus < 0 ? 0 : (Focus + ItemCount - 1) % ItemCount);
        else if (e.IsActionPressed("ui_accept") && Focus >= 0) Choose(Focus);
    }

    public override void _Process(double delta)
    {
        clock += delta; screen = this;
        PrepareStep();
        // Phones: the menus ran as fast as the screen could show (115 fps on a Galaxy A54), heating it before the duel. Not while
        // things are prepared: that goes a step a frame.
        if (TouchInput.Phone && this is not DuelField) Godot.Engine.MaxFps = DuelField.Preparing || WarmLeft > 0 ? 0 : 60;
        if (shotPath == null || shotDone) return;
        if (shotHover >= 0 && clock > shotDelay - 0.9 && Focus != shotHover) SetFocus(shotHover);
        if (clock < shotDelay) return;
        shotDone = true;
        Capture();
    }

    /// One frame's worth of what duels need compiled: from every menu, and on a first start already from the loading screen (Loading.cs).
    public static void PrepareStep()
    {
        if (worldWanted.Count > 0 && worldLists is { IsCompletedSuccessfully: true }) QueueWorlds();
        if (worldsOld.TryDequeue(out var old) && !worldLooks.Contains(old)) old.Drop();
        var look = worldLooks.Find(l => l.Made == null);   // Field Spell worlds asked for by WarmWorlds
        if ((look != null || warmQueue is { Count: > 0 }) && !FxHolding && !DuelField.FlatFirst && Time.GetTicksUsec() >= warmRest && WorkersThrough())
        {
            // A shader not in the disk cache yet blocks the frame it compiles in, long on a phone. One in every frame was
            // seconds of stutter as the duel opened (2026-12-24 phone test): a slow one is followed by a rest.
            // Then Godot's workers compile it, first come first served, and whatever is new on screen waits behind all they
            // were given: two decks' worlds at once held DUEL -> rock-paper-scissors for 20 s (Galaxy A54, 2026-12-24).
            // So one at a time: the next only when they are through with the last.
            ulong t0 = Time.GetTicksUsec();
            if (look != null && (Screen is { WorldNow: true } || warmQueue is not { Count: > 0 })) look.Make(); else WarmShaders(4);
            ulong now = Time.GetTicksUsec();
            if (now - t0 > 6000 && !Loading.Preparing) warmRest = now + (now - t0) * 5;
            warmRun = WorkerThreadPool.AddTask(Callable.From(() => { }), highPriority: true);
        }
        DuelField.WarmLooks();
    }

    /// Nothing is left to prepare: effects, and the Field Spells of the deck in use.
    public static bool Prepared => WarmLeft == 0 && !(worldWanted.Count > 0 && worldLists is { IsFaulted: false }) && !DuelField.Preparing;

    /// The screen is in the middle of something that must run smoothly: nothing is compiled meanwhile.
    protected virtual bool KeepSmooth => false;
    /// A Field Spell's world is about to be seen: its shaders go before the effects'.
    protected virtual bool WorldNow => false;
    /// Effects and worlds wait: the table goes first (a world begun beside it froze rock-paper-scissors for up to 1.1 s).
    protected virtual bool FxLast => false;
    static MenuBase? screen;   // the one running
    protected static MenuBase? Screen => IsInstanceValid(screen) ? screen : null;
    /// Nothing is prepared now: a screen slides, a finger scrolls, or something must run smoothly.
    protected static bool Holding => Transition.Busy || TouchInput.Down || Time.GetTicksMsec() / 1000.0 - TouchInput.LastTouch < 0.5 || Screen is { KeepSmooth: true };
    protected static bool FxHolding => Holding || Screen is { FxLast: true };
    static ulong warmRest;
    static long warmRun = -1;   // a task in Godot's worker queue, behind the last shader made above
    static bool WorkersThrough()
    {
        if (warmRun < 0) return true;
        if (!WorkerThreadPool.IsTaskCompleted(warmRun)) return false;
        WorkerThreadPool.WaitForTaskCompletion(warmRun);   // Godot forgets the task
        warmRun = -1;
        return true;
    }

    async void Capture()
    {
        // Let two full frames finish so the readback holds one complete frame.
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(shotPath);
        GetTree().Quit();
    }

    /// Wire a control so hovering focuses item i and clicking chooses it.
    protected void Hook(Control c, int i)
    {
        c.MouseFilter = MouseFilterEnum.Stop;
        c.MouseDefaultCursorShape = CursorShape.PointingHand;
        c.MouseEntered += () => { if (shotPath == null) SetFocus(i); }; // screenshots ignore the real cursor
        c.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Choose(i); };
    }

    // ---- small helpers

    // Kept: Godot drops a texture once its last effect is freed, and the next effect read the file again (3-4 ms each).
    static readonly Dictionary<string, Texture2D> texs = new();
    protected static Texture2D Tex(string path) => texs.TryGetValue(path, out var t) ? t : texs[path] = GD.Load<Texture2D>(path);

    protected static Font Sys(string[] names, int weight = 400, bool italic = false, int stretch = 100) => Fonts.Get(names, weight, italic, stretch);

    protected static Label Text(string s, Font f, int size, Color c, int outline = 0, Color? outlineColor = null)
    {
        var l = new Label { Text = s };
        l.AddThemeFontOverride("font", f);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c);
        if (outline > 0)
        {
            l.AddThemeConstantOverride("outline_size", outline);
            l.AddThemeColorOverride("font_outline_color", outlineColor ?? Colors.Black);
        }
        return l;
    }

    protected static bool TexReady(string path) => texs.ContainsKey(path);
    protected static void TexKeep(string path, Texture2D t) => texs.TryAdd(path, t);
    protected static List<Shader> WarmedShaders(string type) => shaders.Where(s => s.Key.StartsWith(type, StringComparison.Ordinal)).Select(s => s.Value).ToList();

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Shader> shaders = new();   // a baked world's builder asks for its few on a worker (DuelField.PartsOf)
    protected static ShaderMaterial Mat(string code, params (string, Variant)[] uniforms)
    {
        var m = new ShaderMaterial { Shader = ShaderOf(code) };
        foreach (var (k, v) in uniforms) m.SetShaderParameter(k, v);
        return m;
    }

    // Compiling a shader takes 10-40 ms on the main thread (more on Macs): the first Trap Hole, destroy or attack of a
    // session hitched. Every shader the game has made is listed in WarmFile (added to whenever the game runs from the
    // editor). The loading screen makes the 2D ones, the menus the rest while you are in them (_Process): the menu waited
    // for all 269, 12 of the 20 s to the first menu on a Galaxy A54 (2026-12-24).
    const string WarmFile = "res://assets/shader_warm.txt", WarmSep = "\n//----warm----\n";
    static HashSet<string>? recorded;
    static Queue<string>? warmQueue;
    static HashSet<string> startList = new();   // all that was ever in it

    /// One Shader per source text: compiling it again for every material froze the duel's start (2 per card).
    /// Phones: the worlds' fractal noise (w3fbm) sums 4 octaves, not 6. Octaves 5-6 are finer than a pixel at a phone's
    /// render scale, and the ground shader calls w3fbm ~5 times a pixel (S23, 2026-12-21). The cache and the warm lists
    /// stay keyed by the original code, so a warm list recorded on the PC still matches.
    const string Fbm6 = "for (int i = 0; i < 6; i++) { v += a * w3n(p);";
    protected static readonly bool phoneGpu = OS.HasFeature("mobile") || OS.GetCmdlineUserArgs().Contains("--phonegpu");   // dev: a phone's shaders on the PC
    static string GpuCode(string code) => OneLook(phoneGpu ? Cells(PhoneMat(code).Replace(Fbm6, "for (int i = 0; i < 4; i++) { v += a * w3n(p);")) : code);

    /// Phones: every noise in the game (depths, mat, sky, 609 of the worlds' 788 shaders) blends four corner values, each
    /// worked out from the same hash, for every pixel and octave. Here the four come out of a table with one read: the same
    /// values, so the same picture (it repeats after 512 cells; the hash itself never did, nothing on the table is that big).
    static readonly System.Text.RegularExpressions.Regex Corners = new(@"return mix\(mix\((\w+)\(i\), \1\(i ?\+ ?vec2\(1, ?0\)\), (\w)\.x\), mix\(\1\(i ?\+ ?vec2\(0, ?1\)\), \1\(i ?\+ ?vec2\(1, ?1\)\), \2\.x\), \2\.y\);");
    const string CellHash = "(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }";
    const string CellRead = "uniform sampler2D noise_cells : filter_nearest, repeat_enable;\nfloat noise_cell(vec2 i, vec2 u) { vec4 c = textureGather(noise_cells, (i + 1.0) / 512.0); return mix(mix(c.w, c.z, u.x), mix(c.x, c.y, u.x), u.y); }\n";
    static string Cells(string code)
    {
        if (Corners.Match(code) is not { Success: true } m || !code.Contains($"float {m.Groups[1].Value}{CellHash}") || RenderingServer.GetRenderingDevice() == null) return code;   // no such read in the old OpenGL renderer
        string hash = $"float {m.Groups[1].Value}{CellHash}";
        return Corners.Replace(code, x => x.Groups[1].Value == m.Groups[1].Value ? $"return noise_cell(i, {x.Groups[2].Value});" : x.Value).Replace(hash, CellRead + hash);
    }

    /// Phones: the mat's gold veins are the same on every mat and never move: read from a picture (assets/baked/vein.bake), not
    /// five octaves of noise a pixel. And the table's two side lights are worked out right here for a flat top, not by the
    /// engine for every pixel (DuelField leaves the mat out of their reach on phones); cards keep the real ones.
    static string PhoneMat(string code)
    {
        const string vein = "float vein = 1.0 - smoothstep(0.0, 0.012, abs(fbm(p * 0.7 + 3.0) - 0.5));", end = "  EMISSION = em * dk", head = "uniform float full = 0.0;\n";
        if (!code.Contains("Engraved seal")) return code;
        if (!code.Contains(vein) || !code.Contains(end) || !code.Contains(head)) { GD.PushError("PhoneMat: the mat's text changed, phones draw it the long way"); return code; }
        return code.Replace(vein, "float vein = texture(vein_map, p / vec2(7.3, 4.9) + 0.5).r;")
            .Replace(end, end + " + base * dk * 0.75 * (rim(p, -3.6, 7.0) * 1.4 * col_them.rgb + rim(p, 3.6, 6.5) * 0.7 * col_you.rgb) * (1.0 - table_dim * 0.85) * rims")
            .Replace(head, head + "uniform sampler2D vein_map : filter_linear_mipmap;\nuniform float rims = 1.0;\nfloat rim(vec2 p, float z, float range) { vec3 to = vec3(p.x, 2.2, p.y - z); float d = length(to), o = d / range; o = max(1.0 - o * o * o * o, 0.0); return o * o / d * 2.2 / d; }\n");
    }

    static ImageTexture? veins;
    static ImageTexture Veins()
    {
        if (veins != null) return veins;
        using var img = new Image(); img.LoadWebpFromBuffer(Godot.FileAccess.GetFileAsBytes("res://assets/baked/vein.bake")); img.Convert(Image.Format.R8); img.GenerateMipmaps();
        return veins = ImageTexture.CreateFromImage(img);
    }

    static ImageTexture? cells;
    static ImageTexture NoiseCells()
    {
        if (cells != null) return cells;
        static float Fract(float x) => x - MathF.Floor(x);
        var v = new float[512 * 512];
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            {
                float px = x < 256 ? x : x - 512, py = y < 256 ? y : y - 512;   // cells -256..255, the table's middle in the middle
                float a = Fract(px * 0.1031f), b = Fract(py * 0.1031f), c = a, d = a * (b + 33.33f) + b * (c + 33.33f) + c * (a + 33.33f);
                v[y * 512 + x] = Fract((a + d + b + d) * (c + d));
            }
        var bytes = new byte[v.Length * 4]; Buffer.BlockCopy(v, 0, bytes, 0, bytes.Length);
        using var img = Image.CreateFromData(512, 512, false, Image.Format.Rf, bytes);
        return cells = ImageTexture.CreateFromImage(img);
    }

    /// The text a shader was made from: its own Code is a phone's version of it. For shaders built from another's text: from
    /// Code they missed their entry on the warm lists, and Umi's first picture waited for the masked mat (2026-12-24).
    protected static string SourceOf(Shader sh) => shaders.FirstOrDefault(x => x.Value == sh).Key ?? sh.Code;

    static Shader NewShader(string code)
    {
        var sh = new Shader { Code = GpuCode(code) };
        if (phoneGpu && sh.Code.Contains("noise_cells")) sh.SetDefaultTextureParameter("noise_cells", NoiseCells());
        if (phoneGpu && sh.Code.Contains("uniform sampler2D vein_map")) sh.SetDefaultTextureParameter("vein_map", Veins());
        return sh;
    }

    /// The ground shader with its look fixed (DuelField.Shade: `const int mode = N;`) without the text of the 44 other looks.
    /// They can never run, but were read and compiled every time: 45 KB a ground, 30-60 ms and then a 60-230 ms frame each,
    /// on the duel setup screen (2026-12-24). Any other shader comes back as it is.
    protected static string OneLook(string code)
    {
        const string fix = "\nconst int mode = ", first = "\n  if (mode == 0) {", orElse = "\n  } else if (mode == ", last = "\n  } else {", end = "\n  }\n";
        int at = code.IndexOf(fix), start = code.IndexOf(first);
        if (at < 0 || start < 0) return code;
        int stop = code.IndexOf(end, start);   // the chain's own closing brace: everything inside is indented further
        if (stop < 0) return code;
        string mode = code[(at + fix.Length)..code.IndexOf(';', at)], chain = code[start..stop];
        int from = mode == "0" ? 0 : chain.IndexOf(orElse + mode + ") {");
        if (from < 0) from = chain.IndexOf(last);
        if (from < 0) return code;
        from = chain.IndexOf('{', from) + 1;
        int to = chain.IndexOf("\n  } else", from);
        return code[..start] + "\n  {" + (to < 0 ? chain[from..] : chain[from..to]) + code[stop..];
    }

    protected internal static Shader ShaderOf(string code)
    {
        code = code.Replace("\r\n", "\n");   // a CRLF checkout (the release tree) puts \r in @"" shader text: same key as the LF lists
        if (!shaders.TryGetValue(code, out var sh)) { shaders[code] = sh = NewShader(code); if (WorldTag == null) Record(code); }
        if (WorldTag != null) RecordWorld(code);   // a world's shaders stay off the startup list
        return sh;
    }

    // Field Spell worlds: ~520 shaders in all, too many to compile at startup (12.8 s on a cached PC). Each world's
    // own list goes in WorldsFile (recorded from the editor while that world is built, WorldTag = its card), and a
    // duel queues only the lists of the Field Spells in its two decks, compiled a few per frame (WarmShaders(4) in
    // _Process) long before one can be played. Mac LAN player froze for seconds on the first Field Spell, 2026-11-28.
    const string WorldsFile = "res://assets/shader_warm_worlds.txt";
    /// In the same file, "fx:Card Name": what only that card's own effect uses (Mirror Force, Dark Magician...), so a duel
    /// prepares it only when the card is in one of the two decks. Moved there by hand from WarmFile, 2026-12-25.
    const string OwnFx = "fx:";
    protected static string? WorldTag;
    static HashSet<string>? worldRecorded;

    const string OwnPair = "const int kind2 = ";   // DuelField.Depths: made for each table's pair of worlds, 121 in all: too many to prepare ahead
    static void RecordWorld(string code)
    {
        if (code.Contains(OwnPair) || code.EndsWith("//phone")) return;
        if (!OS.HasFeature("editor")) return;
        worldRecorded ??= Entries(WorldsFile).ToHashSet();
        var entry = WorldTag + "\n" + code;
        if (worldRecorded.Add(entry))
            try { File.AppendAllText(ProjectSettings.GlobalizePath(WorldsFile), entry + WarmSep); } catch (IOException) { worldRecorded.Remove(entry); }
    }

    /// Queues the shaders of these cards' Field Spell worlds for warming (cards without a world are skipped), once the
    /// lists are read (_Process). They replace the last duel's: a deck looked at and left behind is not worth the wait.
    public static void WarmWorlds(IEnumerable<string> cards)
    {
        PreloadWorlds();
        foreach (var c in cards) { worldWanted.Add(OwnFx + c); if (Settings.FieldWorlds) worldWanted.Add(c); }
    }

    static readonly HashSet<string> worldWanted = new();
    protected static int WorldsLeft => worldLooks.Count(l => !l.Ready);   // Field Spell looks still being prepared

    /// One shader of the Field Spell worlds (shared by the worlds that use it): made here, then its pipelines are prepared
    /// (DuelField.WarmLooks), and the world waits for that.
    protected sealed class WorldLook
    {
        public required string Code;
        public Shader? Made;
        public bool Ready;
        public bool Solid => Code.StartsWith("shader_type spatial", StringComparison.Ordinal);
        public void Make() { Made = MadeShader(Code); Ready = !Solid; }
        /// Emptied, not only forgotten: a forgotten shader stays until .NET has collected every material that used it.
        public void Drop() { if (Made == null || startList.Contains(Code)) return; shaders.TryRemove(Code, out _); Made.Code = ""; Made = null; Ready = false; }
    }
    protected static List<WorldLook> worldLooks = new();   // this duel's, in the order they are prepared

    /// The next world shader whose pipelines can be prepared; null: none left, or it isn't made yet.
    protected static WorldLook? NextWorldLook() => worldLooks.Find(l => !l.Ready) is { Made: not null } l ? l : null;

    /// The graphics settings changed (anti-aliasing): every world's pipelines are to be prepared again.
    protected static void WorldLooksAgain() { if (worldLists is { IsCompletedSuccessfully: true }) foreach (var l in worldLists.Result.Values.SelectMany(w => w)) if (l.Solid) l.Ready = false; }

    /// Whether this card's world is still being prepared; if so it goes before the others.
    protected static bool WorldFirst(string card)
    {
        if (worldWanted.Contains(card)) return worldLists is { IsFaulted: false };   // the lists are still being read
        if (worldLists is not { IsCompletedSuccessfully: true } || !worldLists.Result.TryGetValue(card, out var mine) || mine.All(l => l.Ready)) return false;
        worldLooks = mine.Concat(worldLooks.Except(mine)).ToList();
        return true;
    }

    /// This card's world still has shaders to prepare (none of its things are built before that).
    protected static bool WorldPending(string card) => worldWanted.Contains(card) || worldLists is { IsCompletedSuccessfully: true } && worldLists.Result.TryGetValue(card, out var mine) && !mine.All(l => l.Ready);

    static void QueueWorlds()
    {
        worldLooks = worldWanted.OrderBy(c => !c.StartsWith(OwnFx)).SelectMany(c => worldLists!.Result.TryGetValue(c, out var l) ? l : new()).Distinct().ToList();
        worldWanted.Clear();
        worldsOld = new(worldLists!.Result.Values.SelectMany(l => l).Distinct().Where(l => l.Made != null));
    }

    // Worlds neither deck can play, one shader a frame: kept until the game closed, every world seen held 90 MB on a PC and
    // 110 on a Galaxy A54 (4.2 GB after all 48, 2026-12-25). Wanted again they come from the shader cache on disk.
    static Queue<WorldLook> worldsOld = new();

    static Task<Dictionary<string, List<WorldLook>>>? worldLists;
    /// Reads the world lists (8.6 MB of text) on a worker, once.
    protected static void PreloadWorlds() => worldLists ??= Task.Run(() =>
    {
        var worldWarm = new Dictionary<string, List<WorldLook>>(); var one = new Dictionary<string, WorldLook>();
        foreach (var e in Entries(WorldsFile))
            if (e.IndexOf('\n') is int nl and > 0) { var k = e[..nl]; if (!worldWarm.TryGetValue(k, out var l)) worldWarm[k] = l = new(); foreach (var code in DuelField.BakedOf(k) is { } bw ? DuelField.BakedLooks(bw, e[(nl + 1)..]) : phoneGpu && DuelField.GroundCodes(e[(nl + 1)..]) is { } g ? new[] { g.Paint, g.Show } : new[] { e[(nl + 1)..] }) { if (!one.TryGetValue(code, out var look)) one[code] = look = new() { Code = code }; if (!l.Contains(look)) l.Add(look); } }
        foreach (var (k, l) in worldWarm) if (DuelField.BakedOf(k) != null) foreach (var code in new[] { DuelField.BackdropCode.Replace("\r\n", "\n"), DuelField.CatcherCode.Replace("\r\n", "\n") }) { if (!one.TryGetValue(code, out var look)) one[code] = look = new WorldLook { Code = code }; l.Add(look); }
        return worldWarm;
    });

    static readonly bool InLab = OS.GetCmdlineUserArgs().Any(a => a.EndsWith("lab"));
    static string[] Entries(string file) => Godot.FileAccess.FileExists(file) ? Godot.FileAccess.GetFileAsString(file).Replace("\r\n", "\n").Split(WarmSep, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
    static void Record(string code)
    {
        if (!OS.HasFeature("editor") || code.Contains(OwnPair) || code.EndsWith("//phone")) return;
        if (InLab) return;   // the labs keep every look that was ever tried: 56 of the 104 effects prepared for each duel were no longer in the game (2026-12-25)
        recorded ??= Entries(WarmFile).Concat(Entries(WorldsFile).Where(e => e.StartsWith(OwnFx)).Select(e => e[(e.IndexOf('\n') + 1)..])).ToHashSet();
        if (!recorded.Add(code)) return;
        // two editor windows (LAN test) append at once: skip, never let the bookkeeping kill the duel (froze 2026-11-30)
        try { File.AppendAllText(ProjectSettings.GlobalizePath(WarmFile), code + WarmSep); } catch (IOException) { recorded.Remove(code); }
    }

    /// Shaders still waiting to be warmed; the 2D ones among them (the phone loading line).
    public static int WarmLeft => warmQueue?.Count ?? 0;
    public static int FlatLeft => warmQueue?.Count(Flat) ?? 0;
    static bool Flat(string code) => code.AsSpan().TrimStart().StartsWith("shader_type canvas_item");

    /// Compiles listed shaders (`flat`: only the 2D ones, they come first) for about `budgetMs` this frame; true once all are done.
    public static bool WarmShaders(double budgetMs, bool flat = false)
    {
        // CRLF checkouts (the release tree) would hide every separator and warm nothing: one broken shader of all of them
        warmQueue ??= new(Entries(WarmFile).OrderBy(c => !Flat(c)));
        if (startList.Count == 0) startList = warmQueue.ToHashSet();
        ulong start = Time.GetTicksUsec();
        bool More() => warmQueue.TryPeek(out var next) && (!flat || Flat(next));
        while (More() && (Time.GetTicksUsec() - start) / 1000.0 < budgetMs) MadeShader(warmQueue.Dequeue());
        return !More();
    }

    static Shader MadeShader(string code)
    {
        if (!shaders.TryGetValue(code, out var sh)) { shaders[code] = sh = NewShader(code); sh.GetRid(); }   // GetRid: Godot makes it now, not at its first use
        return sh;
    }
}
