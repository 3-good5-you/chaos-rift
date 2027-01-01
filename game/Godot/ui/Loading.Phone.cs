using Godot;

namespace PoC.Game.UI;

/// The loading screen (2026-12-23, was a plain black with a thin gold line): the logo stands where the menu's intro has
/// it, and the menu's rift is the progress bar (the shader queue + the menu load), tearing down behind it to 80% of the
/// screen. The intro goes on from this very picture (LogoShown, Torn): the same rift strikes through the rest and splits
/// the screen in two. Phone: one touch tip at a time too. Dev: `res://ui/Loading.tscn -- [--phone] --hold [--shot=p.png]`
/// (stays up at 62%); `--slowload` adds 5 s.
public partial class Loading
{
    static readonly string[] Tips =
    {
        "Tap a card to pick it. Tap it again to play it.",
        "Hold any card to read it.",
        "Swipe a row of cards sideways to see the rest.",
        "Back (or swipe from the edge) cancels and steps back.",
    };

    /// How visible the logo was when the menu took over, 0..1: its intro starts from there instead of from black.
    public static float LogoShown { get; private set; }
    /// How far down the rift had torn by then (the shader's `draw`): the intro strikes on from there.
    public static float Torn { get; private set; }

    Control? scene;
    ShaderMaterial? bar;
    CpuParticles2D? sparks;
    float fill;
    bool leaving;
    Label? tip;
    int total, tipAt;
    double tipT;
    readonly bool hold = OS.GetCmdlineUserArgs().Contains("--hold");
    double slow = OS.GetCmdlineUserArgs().Contains("--slowload") ? 5 : 0;

    void PhoneBuild()
    {
        var vp = GetViewportRect().Size;
        MenuBase.WarmShaders(0);   // makes the queue
        total = Math.Max(1, MenuBase.FlatLeft);
        var (top, bottom) = MainMenu.RiftAt;
        // the menu's own background just before its rift strikes (no smoke, no light yet), so nothing jumps when it takes over
        bar = new ShaderMaterial { Shader = new Shader { Code = RiftMenu.BgCode } }.P("aspect", vp.X / vp.Y).P("top", top).P("bottom", bottom).P("draw", 0f).P("reveal", 0f).P("smoke", 0f);
        AddChild(new ColorRect { Size = vp, Material = bar, MouseFilter = MouseFilterEnum.Ignore });
        scene = new Control { Size = vp, Modulate = new Color(1, 1, 1, hold ? 1 : 0), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(scene);
        var (logo, name) = MainMenu.IntroSpots(vp.X, vp.Y);
        scene.AddChild(MainMenu.IntroGlow(vp.X, logo));
        foreach (var (file, r) in new[] { ("logo", logo), ("name", name) })
            scene.AddChild(new TextureRect { Texture = GD.Load<Texture2D>($"res://assets/title/rift/R0_{file}.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.LinearWithMipmaps, Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore });
        sparks = new CpuParticles2D { Amount = 36, Lifetime = 0.6, Spread = 180, Gravity = new Vector2(0, 320), InitialVelocityMin = 50, InitialVelocityMax = 230, ScaleAmountMin = 1.5f, ScaleAmountMax = 3.5f, Color = new Color(1f, 0.92f, 1f) };
        scene.AddChild(sparks);   // over the logo: they show how far the tear is while it runs behind the letters
        fill = hold ? 0.62f : 0;
        Tear();
        if (hold) DevShot(1.5);
        if (!hold) CreateTween().TweenProperty(scene, "modulate:a", 1f, 0.4);
        if (!TouchInput.Phone && !Preparing) return;
        Session.Load();   // the save's language, for the tips (loaded once; the menu reuses it)
        if (Preparing)
        {
            var first = Line(vp, vp.Y - 96, 24, new Color(0.9f, 0.88f, 0.82f));
            first.Text = Lang.Tr("Preparing the game for first use. The next start will be quick.");
        }
        if (!TouchInput.Phone) return;
        tip = Line(vp, vp.Y - 60, 21, new Color(0.62f, 0.64f, 0.7f));
        tipAt = hold ? 0 : (int)(Time.GetUnixTimeFromSystem() % Tips.Length);
        ShowTip();
    }

    Label Line(Vector2 vp, float y, int size, Color color)
    {
        var l = new Label { Position = new Vector2(0, y), Size = new Vector2(vp.X, 30), HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontOverride("font", RiftMenu.Body);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        scene!.AddChild(l);
        return l;
    }

    void ShowTip()
    {
        if (tip == null) return;
        tip.Text = Lang.Tr(Tips[tipAt % Tips.Length]);
        tip.Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(tip, "modulate:a", 1f, 0.4);
    }

    void Tear()
    {
        Torn = fill * 0.7f;
        bar!.P("draw", Torn);
        var (top, bottom) = MainMenu.RiftAt;
        float y = Torn * 1.15f;   // where the shader's tear ends
        sparks!.Position = new Vector2(Mathf.Lerp(top, bottom, y), y) * GetViewportRect().Size;
    }

    void PhoneTick(double delta)
    {
        if ((tipT += delta) > 3) { tipT = 0; tipAt++; ShowTip(); }
        if (hold) return;
        slow -= delta;
        var p = new Godot.Collections.Array();
        ResourceLoader.LoadThreadedGetStatus(Menu, p);
        float load = p.Count > 0 ? (float)p[0] : 1f, warm = 1f - (float)MenuBase.FlatLeft / total;
        float want = leaving ? 1 : slow > 0 ? 1 - (float)slow / 5 : 0.3f * load + 0.7f * warm;
        if (Preparing) want = 0.2f * want + (madeMaterials ? 0.2f * (1f - (float)MenuBase.WarmLeft / solid) + 0.5f * DuelField.FxDone + (rehearsal != null ? 0.05f : 0) : 0);   // most of a first start
        fill = Mathf.Lerp(fill, Math.Max(fill, want), (float)Math.Min(1, delta * 10));
        Tear();
    }

    /// Everything is loaded: the tip fades while the tear catches up, then the menu's intro takes over logo and rift.
    void Leave(Action go)
    {
        leaving = true;
        var tw = CreateTween();
        tw.TweenInterval(0.3);
        if (tip != null) tw.Parallel().TweenProperty(tip, "self_modulate:a", 0f, 0.3);
        tw.TweenCallback(Callable.From(() => { LogoShown = scene!.Modulate.A; go(); }));
    }
}
