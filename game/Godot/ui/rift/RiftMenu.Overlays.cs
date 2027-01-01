using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Things on top of screens, on a phone (PLAN_ANDROID_SCREENS §3.18): the ask bar and the name box with touch buttons
/// (the name box sits at the TOP: the Android keyboard covers the bottom half). Dev on any Rift screen:
/// `--overlay=ask|toast|name|flash` (Options adds picture|frame|sheet).
public partial class RiftMenu
{
    /// Ask on a phone: the message (wrapped) over a dark bar at the bottom, its choices as touch buttons, the first (the action) gold.
    void PAsk(string text, (string Label, Action Do)[] choices)
    {
        float tw = Math.Min(1000, W - 2 * M);
        float th = Body.GetMultilineStringSize(Lang.Tr(text), HorizontalAlignment.Center, tw, Z(22)).Y;
        float h = 34 + th + (choices.Length > 0 ? 22 + CH : 0) + 30;
        toast = new Control { Size = new Vector2(W, h), Position = new Vector2(0, H - h), ZIndex = 40 };
        toast.SetMeta("dark", true);
        AddChild(toast);
        toast.AddChild(new ColorRect { Size = toast.Size, Color = new Color(0.02f, 0.02f, 0.03f, 0.94f), MouseFilter = MouseFilterEnum.Stop });
        Hair(toast, Vector2.Zero, W, GoldC with { A = 0.6f });
        toastText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = Lang.Tr(text), HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(W / 2 - tw / 2, 30), Size = new Vector2(tw, th + 4), MouseFilter = MouseFilterEnum.Ignore };
        toastText.AddThemeFontOverride("font", Body); toastText.AddThemeFontSizeOverride("font_size", Z(22)); toastText.AddThemeColorOverride("font_color", Silver);
        toast.AddChild(toastText);
        const float bw = 300, gap = 20;
        float x = W / 2 - (choices.Length * bw + (choices.Length - 1) * gap) / 2;
        for (int i = 0; i < choices.Length; i++)
        {
            var (label, act) = choices[i];
            PButton(toast, new Rect2(x, 34 + th + 22, bw, CH), label, false, act, main: i == 0);   // the first choice is the action (UPDATE, QUIT, KEEP MINE): gold
            x += bw + gap;
        }
        Darken(toast);
        var mine = toast;
        if (choices.Length == 0) GetTree().CreateTimer(1.6).Timeout += () => { if (IsInstanceValid(this) && !toastKeep && toast == mine) CloseToast(); };
    }

    /// The name box on a phone: across the top (the keyboard takes the bottom), CANCEL | the name | gold OK.
    void PNamePrompt(string title, string start, Action<string> done)
    {
        const float h = 180;
        var box = new Control { Size = new Vector2(W, h), ZIndex = 40 };
        box.SetMeta("dark", true);
        AddChild(box);
        box.AddChild(new ColorRect { Size = box.Size, Color = new Color(0.02f, 0.02f, 0.03f, 0.96f), MouseFilter = MouseFilterEnum.Stop });
        Hair(box, new Vector2(0, h - 1), W, GoldC with { A = 0.6f });
        Mid(box, title, Title, 16, Mist, new Rect2(0, 18, W, 24));
        const float bw = 220;
        float ex = M + bw + 24, ew = W - 2 * ex;
        var e = new LineEdit { Text = start, Position = new Vector2(ex, 60), Size = new Vector2(ew, CH), MaxLength = 40, SelectAllOnFocus = true, Alignment = HorizontalAlignment.Center, Flat = true, VirtualKeyboardEnabled = true };
        e.AddThemeFontOverride("font", Title); e.AddThemeFontSizeOverride("font_size", Z(30)); e.AddThemeColorOverride("font_color", Silver); e.AddThemeColorOverride("caret_color", Silver);
        box.AddChild(e);
        Hair(box, new Vector2(ex, 60 + CH), ew, Silver * new Color(1, 1, 1, 0.3f));
        void Ok() { var t = e.Text.Trim(); box.QueueFree(); if (t.Length > 0) done(t); }
        e.TextSubmitted += _ => Ok();
        e.GuiInput += ev => { if (ev.IsActionPressed("ui_cancel")) { box.QueueFree(); e.AcceptEvent(); } };
        PButton(box, new Rect2(M, 60, bw, CH), "CANCEL", false, () => box.QueueFree());
        PButton(box, new Rect2(W - M - bw, 60, bw, CH), "OK", false, Ok, main: true);
        Darken(box);
        e.GrabFocus();
    }

    /// Dev (`--overlay=`): shows one overlay over the screen for a shot.
    protected virtual void DevOverlay(string o)
    {
        switch (o)
        {
            case "ask": Ask(Lang.Tr("Leave Chaos Rift?"), ("QUIT", () => { }), ("STAY", CloseToast)); break;
            case "askone": Ask(Lang.F("Chaos Rift {0} is out (you have {1}).", "2.6.0", "2.5.1"), ("UPDATE", () => { }), ("LATER", CloseToast)); break;
            case "toast": Ask(Lang.Tr("Loaded your newer progress from the sync folder.")); toastKeep = true; break;
            case "name": NamePrompt("NAME THIS REPLAY", "Duel vs Kaiba", _ => { }); break;
            case "flash": Flash("IN USE FOR YOUR NEXT DUEL"); break;
            case "ach": Unlocked(new() { Achievements.All.First(a => a.Kind == Achievements.Prize.Mat) }, 0); break;   // the unlock pop-up
            case "ach3": Unlocked(Achievements.All.Where(a => a.Kind != Achievements.Prize.Dp).Take(3).ToList(), 0); break;
        }
    }
}
