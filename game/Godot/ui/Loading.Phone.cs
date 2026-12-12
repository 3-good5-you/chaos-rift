using Godot;

namespace PoC.Game.UI;

/// Loading on a phone (PLAN_ANDROID_SCREENS §3.1): the same black, plus what a phone needs on its slower first start
/// (shaders compile for several seconds): a thin gold line filling at the bottom (the shader queue + the menu load)
/// and one touch tip at a time, fading every 3 s. PC: the line only, faded in after 0.4 s so a quick start stays plain
/// black (a cold shader cache after a driver update made it seconds of black with no sign of life, 2026-12-12). Dev: `res://ui/Loading.tscn -- --phone --hold [--shot=p.png]` (stays up).
public partial class Loading
{
    static readonly string[] Tips =
    {
        "Tap a card to pick it. Tap it again to play it.",
        "Hold any card to read it.",
        "Swipe a row of cards sideways to see the rest.",
        "Back (or swipe from the edge) cancels and steps back.",
    };

    ColorRect? bar;
    Label? tip;
    int total, tipAt;
    double tipT;
    readonly bool hold = OS.GetCmdlineUserArgs().Contains("--hold");

    void PhoneBuild()
    {
        var vp = GetViewportRect().Size;
        MenuBase.WarmShaders(0);   // makes the queue
        total = Math.Max(1, MenuBase.WarmLeft);
        float w = vp.X * 0.4f, x = (vp.X - w) / 2, y = vp.Y - 96;
        var line = new Control();
        AddChild(line);
        line.AddChild(new ColorRect { Position = new Vector2(x, y), Size = new Vector2(w, 2), Color = new Color(1, 1, 1, 0.12f) });
        bar = new ColorRect { Position = new Vector2(x, y), Size = new Vector2(hold ? w * 0.62f : 0, 2), Color = new Color(0.86f, 0.7f, 0.36f) };
        line.AddChild(bar);
        if (hold && OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shot=")) is { } shot)   // dev shot of the held screen
            GetTree().CreateTimer(1.5).Timeout += async () => { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(shot[7..]); GetTree().Quit(); };
        if (!TouchInput.Phone)
        {
            line.Modulate = new Color(1, 1, 1, hold ? 1 : 0);
            CreateTween().TweenProperty(line, "modulate:a", 1f, 0.3).SetDelay(0.4);
            return;
        }
        Session.Load();   // the save's language, for the tips (loaded once; the menu reuses it)
        tip = new Label { Position = new Vector2(0, y + 22), Size = new Vector2(vp.X, 30), HorizontalAlignment = HorizontalAlignment.Center };
        tip.AddThemeFontOverride("font", RiftMenu.Body);
        tip.AddThemeFontSizeOverride("font_size", 19);
        tip.AddThemeColorOverride("font_color", new Color(0.62f, 0.64f, 0.7f));
        AddChild(tip);
        tipAt = hold ? 0 : (int)(Time.GetUnixTimeFromSystem() % Tips.Length);
        ShowTip();
    }

    void ShowTip()
    {
        if (tip == null) return;
        tip.Text = Lang.Tr(Tips[tipAt % Tips.Length]);
        tip.Modulate = new Color(1, 1, 1, 0);
        CreateTween().TweenProperty(tip, "modulate:a", 1f, 0.4);
    }

    void PhoneTick(double delta)
    {
        if ((tipT += delta) > 3) { tipT = 0; tipAt++; ShowTip(); }
        if (hold) return;
        var p = new Godot.Collections.Array();
        ResourceLoader.LoadThreadedGetStatus(Menu, p);
        float load = p.Count > 0 ? (float)p[0] : 1f, warm = 1f - (float)MenuBase.WarmLeft / total;
        float want = 0.3f * load + 0.7f * warm, w = GetViewportRect().Size.X * 0.4f;
        bar!.Size = new Vector2(Mathf.Lerp(bar.Size.X, want * w, (float)Math.Min(1, delta * 10)), 2);
    }
}
