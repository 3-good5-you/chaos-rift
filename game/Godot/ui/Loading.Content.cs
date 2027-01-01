using Godot;

namespace PoC.Game.UI;

/// Android first start (2026-12-11): the APK carries the code only, so the art and audio (the content pack and its
/// add-on; after an update only the add-on) download once into the game's storage before anything else loads (Updater.GetContent). Asks first (mobile
/// data); on a failure says why and offers TRY AGAIN. Then the normal loading screen.
/// Look (2026-12-23): the menu's rift is the progress bar. It tears down the dark screen as the data comes in, cards
/// fly into its tip, and light floods out of it at 100%. Only assets/boot is in the APK this early.
/// Dev (PC): `res://ui/Loading.tscn -- --phone --content` = the question; `--content=37` = a made-up download that stops
/// at 37% (100 = to the end, into the menu), `--content=fail` = the error. `--shot=p.png [--shotat=sec]`.
public partial class Loading
{
    static readonly string? devContent = OS.GetCmdlineUserArgs().FirstOrDefault(a => a == "--content" || a.StartsWith("--content="));

    Label? cText, cPct;
    Button? cGo;
    Control? cLeft, cCards;
    ShaderMaterial? cRift;
    CpuParticles2D? cSparks;
    float cWant, cShown;   // 0..1: downloaded, and what the rift shows (it follows smoothly)
    bool cBusy;
    double cNextCard;
    int cCard;
    const float RiftTop = 0.6f, RiftBottom = 0.46f;   // the phone menu's rift

    void ContentBuild()
    {
        Session.Load();   // the save's language
        var vp = GetViewportRect().Size;
        cRift = new ShaderMaterial { Shader = new Shader { Code = RiftMenu.BgCode } }.P("aspect", vp.X / vp.Y).P("top", RiftTop).P("bottom", RiftBottom).P("draw", 0f).P("reveal", 0f)
            .P("noise_tex", RiftMenu.RiftNoise);
        AddChild(new ColorRect { Size = vp, Material = cRift, MouseFilter = MouseFilterEnum.Ignore });
        cCards = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(cCards);
        cSparks = new CpuParticles2D { Emitting = false, Amount = 40, Lifetime = 0.7, Spread = 180, Gravity = new Vector2(0, 260), InitialVelocityMin = 40, InitialVelocityMax = 190,
            ScaleAmountMin = 1.5f, ScaleAmountMax = 3.5f, Color = new Color(1f, 0.9f, 0.65f) };
        AddChild(cSparks);

        // right: the logo, where the menu has it
        float lw = vp.X * 0.32f, cx = vp.X * 0.79f, y = vp.Y * 0.3f;
        foreach (var (file, w) in new[] { ("logo", lw), ("name", lw * 0.8f) })
        {
            var tex = GD.Load<Texture2D>($"res://assets/boot/{file}.png");
            float h = w * tex.GetHeight() / tex.GetWidth();
            AddChild(new TextureRect { Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Position = new Vector2(cx - w / 2, y), Size = new Vector2(w, h), MouseFilter = MouseFilterEnum.Ignore });
            y += h * 0.86f;
        }

        // left: how far, the words, the button or a tip
        float x = 72, lwid = vp.X * 0.4f, mid = vp.Y / 2;
        cLeft = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(cLeft);
        Label Text(Font f, int size, Color c, float top, float h)
        {
            var l = new Label { Position = new Vector2(x, top), Size = new Vector2(lwid, h), AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = Lang.Code == "ar" ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            l.AddThemeFontOverride("font", f);
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", c);
            cLeft.AddChild(l);
            return l;
        }
        cPct = Text(RiftMenu.Title, 110, RiftMenu.GoldLight, mid - 190, 140);
        cText = Text(RiftMenu.Body, 26, RiftMenu.Silver, mid - 40, 110);
        tip = Text(RiftMenu.Body, 21, RiftMenu.Mist, vp.Y - 120, 60);
        cGo = new Button { Position = new Vector2(Lang.Code == "ar" ? x + lwid - 320 : x, mid + 104), Size = new Vector2(320, 84) };
        cGo.AddThemeFontOverride("font", RiftMenu.Title);
        cGo.AddThemeFontSizeOverride("font_size", 26);
        foreach (var (state, fill) in new[] { ("normal", 0.1f), ("hover", 0.18f), ("pressed", 0.34f), ("focus", 0f) })
        {
            var box = new StyleBoxFlat { BgColor = RiftMenu.GoldC with { A = fill }, BorderColor = RiftMenu.GoldLight with { A = 0.8f } };
            box.SetBorderWidthAll(2); box.SetCornerRadiusAll(42);
            cGo.AddThemeStyleboxOverride(state, box);
        }
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) cGo.AddThemeColorOverride(state, RiftMenu.GoldLight);
        cGo.Pressed += ContentGet;
        cLeft.AddChild(cGo);
        ContentSay(Updater.HasOldContent ? Lang.F("This update downloads the new card art and sounds (about {0} MB). Wi-Fi is best.", Updater.AddonMB)
            : Lang.F("The first start downloads the card art and sounds (about {0} MB). Wi-Fi is best.", Updater.ContentMB + Updater.AddonMB), "DOWNLOAD");
        if (devContent?.Contains('=') == true) ContentGet();
        if (devContent != null) DevShot(double.TryParse(Demo.Arg("shotat"), out var at) ? at : 3);
    }

    void ContentSay(string text, string? button)
    {
        cText!.Text = text;
        cGo!.Visible = button != null;
        if (button != null) cGo.Text = Lang.Tr(button);
        cBusy = cSparks!.Emitting = tip!.Visible = button == null;
        cPct!.Visible = button == null || cWant > 0;   // after a failure the part already here still counts
    }

    /// Where the rift has torn to.
    Vector2 RiftTip() => new Vector2(Mathf.Lerp(RiftTop, RiftBottom, cShown), cShown) * GetViewportRect().Size;

    void ContentTick(double delta)
    {
        cShown = Mathf.Lerp(cShown, cWant, (float)Math.Min(1, delta * 3));
        cRift!.P("draw", Math.Max(cShown, 0.03f) / 1.15f);   // the shader's tear ends at draw * 1.15
        cPct!.Text = $"{(int)(cShown * 100 + 0.5f)}%";
        cSparks!.Position = RiftTip();
        if (!cBusy) return;
        if ((tipT += delta) > 6) { tipT = 0; tipAt++; ShowTip(); }
        if ((cNextCard -= delta) > 0) return;
        cNextCard = 0.55;
        // a card drifts in and is drawn into the tip: down or up along the rift, or from the right under the logo (never across the words)
        var vp = GetViewportRect().Size;
        bool left = cCard % 2 == 0, low = GD.Randf() < 0.5f;
        var from = left ? new Vector2(vp.X * (low ? 0.4f : 0.5f), low ? vp.Y + 140 : -140) : new Vector2(vp.X + 120, vp.Y * (float)GD.RandRange(0.65, 1.1));
        var card = new TextureRect { Texture = GD.Load<Texture2D>($"res://assets/boot/back{cCard++ % 4}.png"), Position = from - new Vector2(82, 120), PivotOffset = new Vector2(82, 120),
            Rotation = (float)GD.RandRange(-0.6, 0.6), Modulate = new Color(1, 1, 1, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        cCards!.AddChild(card);
        float bend = left ? 0 : (float)GD.RandRange(0, 120), spin = card.Rotation + (left ? 3.5f : -3.5f);
        var tw = card.CreateTween().SetParallel();
        tw.TweenMethod(Callable.From<float>(t =>
        {
            var to = RiftTip();   // it moves while the card flies
            card.Position = from.Lerp(to, t) + new Vector2(0, bend * Mathf.Sin(t * Mathf.Pi)) - card.PivotOffset;
        }), 0f, 1f, 3.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenProperty(card, "rotation", spin, 3.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenProperty(card, "scale", new Vector2(0.04f, 0.04f), 3.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(card.QueueFree));
    }

    void ContentGet()
    {
        ContentSay(Lang.Tr("Downloading the game data..."), null);
        ShowTip();
        double tLast = Time.GetTicksMsec() / 1000.0, speed = 0;
        long nLast = -1;   // the first report sets it: a resumed download starts at what is already on disk
        void Shown(long n, long all)
        {
            if (!IsInstanceValid(this)) return;
            double now = Time.GetTicksMsec() / 1000.0;
            if (nLast < 0 || n < nLast) { nLast = n; tLast = now; }   // start, or a failed piece asked again
            else if (now - tLast >= 1) { double s = (n - nLast) / (now - tLast); speed = speed == 0 ? s : speed * 0.7 + s * 0.3; tLast = now; nLast = n; }   // smoothed bytes/s
            string mb(long b) => (b / 1048576.0).ToString("0");
            var line = all > 0 ? $"{mb(n)} / {mb(all)} MB" : $"{mb(n)} MB";
            if (speed > 0) line += $"   ·   {speed / 1048576.0:0.0} MB/s";
            if (speed > 0 && all > n) { var left = TimeSpan.FromSeconds((all - n) / speed); line += "   ·   " + Lang.F("{0} left", left.TotalMinutes >= 1 ? $"{(int)left.TotalMinutes}:{left.Seconds:00}" : $"0:{left.Seconds:00}"); }
            cText!.Text = Lang.Tr("Downloading the game data...") + "\n" + line;
            if (all > 0) cWant = Mathf.Clamp((float)n / all, 0, 1);
        }
        void Done(string? why)
        {
            if (!IsInstanceValid(this)) return;
            if (why != null) { GD.PrintErr("content: " + why); ContentSay(Lang.Tr("The download stopped. Check the connection and try again.") + $"\n({why})", "TRY AGAIN"); return; }
            ContentOut();
        }
        if (devContent != null) DevDownload(Shown, Done); else Updater.GetContent(this, Shown, Done);
    }

    /// All here: the tear reaches the bottom, light floods out of it, then the plain black the menu's intro starts from.
    void ContentOut()
    {
        cWant = 1;
        cBusy = cSparks!.Emitting = false;
        var black = new ColorRect { Size = GetViewportRect().Size, Color = new Color(0.008f, 0.008f, 0.012f, 0) };
        AddChild(black);
        var tw = CreateTween();
        tw.TweenInterval(1.2);
        tw.TweenProperty(cLeft, "modulate:a", 0f, 0.25);
        tw.TweenMethod(Callable.From<float>(v => cRift!.P("reveal", v)), 0f, 1f, 0.5).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenMethod(Callable.From<float>(v => cRift!.P("burst", v)), 1f, 0f, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(black, "color:a", 1f, 0.5);
        tw.TweenCallback(Callable.From(() =>
        {
            foreach (var n in GetChildren()) if (n != GetChild(0)) n.QueueFree();
            cRift = null;
            tip = null;
            Begin();
        }));
    }

    async void DevDownload(Action<long, long> shown, Action<string?> done)
    {
        const long all = 660L << 20;
        bool fail = devContent!.EndsWith("fail");
        long to = fail ? all / 3 : all * (long.TryParse(devContent[(devContent.IndexOf('=') + 1)..], out var p) ? p : 100) / 100;
        for (long n = 0; n < to; n = Math.Min(to, n + (6L << 20))) { shown(n, all); await ToSignal(GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout); }
        shown(to, all);
        if (fail) done("download: timeout"); else if (to == all) done(null);
    }

    void DevShot(double after)
    {
        if (Demo.Arg("shot") is not { Length: > 0 } shot) return;
        GetTree().CreateTimer(after).Timeout += async () => { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(shot); GetTree().Quit(); };
    }
}
