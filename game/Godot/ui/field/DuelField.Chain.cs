using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Response windows ON / AUTO / OFF (2026-11-21, FX Lab row 301 pick B): one small tab on your profile's top edge
/// shows the mode; hovering it slides the other two out to the left, a click picks one and it closes again.
/// Dim while the mouse is elsewhere; after a change a short line by it says what the mode does. Same setting as Options.
public partial class DuelField
{
    static readonly string[] ChainSays = { "Asks at every chance to chain.", "Asks when it matters.", "Never asks." };
    static readonly Color ChainInk = new(0.03f, 0.032f, 0.045f, 0.95f), ChainCream = new(1f, 0.95f, 0.84f);
    const float ChainDim = 0.5f, ChainGap = 4;
    // phone (2026-12-11): finger-sized tabs; a tap opens, a tap picks, no hover (a tap fired hover + click at once)
    static float ChainTabW => Phone ? 88 : 60;
    static float ChainTabH => Phone ? 38 : 24;

    /// Should this response window ask you? ON: always; OFF: never; AUTO: only the ones worth it.
    bool AskThis(Prompt p) => Settings.Responses switch { 0 => true, 2 => false, _ => Worth(p) };

    static StyleBoxFlat ChainBox(bool on)
    {
        var edge = RivalPanels.Gold * new Color(1, 1, 1, on ? 0.9f : 0.3f);
        return new StyleBoxFlat
        {
            BgColor = on ? new Color(RivalPanels.Gold, 0.9f) : ChainInk, BorderColor = edge,
            BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
            CornerRadiusTopLeft = 9, CornerRadiusTopRight = 9, CornerDetail = 8, AntiAliasing = true,
            ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 6, ShadowOffset = new Vector2(0, -1),
        };
    }

    Control? chainTabs;   // hidden once the duel is over: it showed over the Exodia finish (2026-12-10)

    void BuildChainTabs()
    {
        if (fxLab) return;
        var p = profile[0];
        float right = p.Size.X - 16;
        var root = new Control { Position = new Vector2(p.Position.X, p.Position.Y - (ChainTabH + 3) * p.Scale.Y), Size = new Vector2(p.Size.X, ChainTabH + 4), Scale = p.Scale, MouseFilter = MouseFilterEnum.Ignore };   // phone: the profile is drawn smaller
        hud.AddChild(root);
        chainTabs = root;
        root.Modulate = new Color(1, 1, 1, ChainDim);
        var say = Put(root, "", Ui, 13, ChainCream, new Vector2(16, 4 + (ChainTabH - 18) / 2), new Vector2(p.Size.X - 40 - ChainTabW - ChainGap, 18));
        say.ClipText = true; say.Modulate = new Color(1, 1, 1, 0);

        var tabs = new Panel[3];
        var words = new Label[3];
        bool opened = false;
        int openTick = 0;
        Tween? sayTw = null;
        float X(int i) => right - (3 - i) * ChainTabW - (2 - i) * ChainGap;

        void Layout(bool anim)
        {
            for (int i = 0; i < 3; i++)
            {
                bool show = opened || i == Settings.Responses;
                float x = opened ? X(i) : X(2);
                tabs[i].MouseFilter = show ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
                tabs[i].ZIndex = i == Settings.Responses ? 1 : 0;
                if (!anim) { tabs[i].Position = new Vector2(x, 4); tabs[i].Modulate = new Color(1, 1, 1, show ? 1 : 0); continue; }
                var t = tabs[i].CreateTween().SetParallel();
                t.TweenProperty(tabs[i], "position:x", x, 0.18).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                t.TweenProperty(tabs[i], "modulate:a", show ? 1f : 0f, 0.14);
            }
        }
        void Paint()
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = i == Settings.Responses;
                tabs[i].AddThemeStyleboxOverride("panel", ChainBox(on));
                words[i].AddThemeColorOverride("font_color", on ? ChainInk : ChainCream * new Color(1, 1, 1, 0.75f));
            }
        }
        bool Over() => tabs.Any(t => t.MouseFilter == MouseFilterEnum.Stop && t.GetGlobalRect().HasPoint(GetViewport().GetMousePosition()));
        void Fade(float a) => root.CreateTween().TweenProperty(root, "modulate:a", a, 0.15);
        void Open(bool o)
        {
            if (opened == o) return;
            opened = o; Layout(true);
            if (!Phone) return;
            Fade(o ? 1 : ChainDim);
            int me = ++openTick;   // phone: no mouse-leave, so an untouched open row closes by itself
            if (o) GetTree().CreateTimer(3).Timeout += () => { if (IsInstanceValid(root) && me == openTick) Open(false); };
        }
        void Set(int m)
        {
            Settings.Responses = m;
            Session.Save();
            Sfx("SE_DUEL_SELECT");
            Paint();
            opened = false; openTick++; Layout(true);
            say.Text = Lang.Tr(ChainSays[m]);
            sayTw?.Kill();
            say.Modulate = Colors.White; root.Modulate = Colors.White;
            sayTw = say.CreateTween();
            sayTw.TweenInterval(1.8);
            sayTw.TweenProperty(say, "modulate:a", 0f, 0.4);
            sayTw.Parallel().TweenProperty(root, "modulate:a", ChainDim, 0.4);
        }

        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var tab = tabs[i] = new Panel { Size = new Vector2(ChainTabW, ChainTabH), MouseDefaultCursorShape = CursorShape.PointingHand };
            root.AddChild(tab);
            words[i] = Put(tab, Settings.ResponseModes[i], Cond, Phone ? 19 : 15, ChainCream, new Vector2(0, (ChainTabH - 25) / 2), new Vector2(ChainTabW, 25), HorizontalAlignment.Center);
            tab.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                tab.AcceptEvent();   // the tap stays on the tab, not the card under it
                if (!opened) Open(true); else Set(k);
            };
            if (Phone) continue;
            tab.MouseEntered += () => { Fade(1); Open(true); };
            tab.MouseExited += () => GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (!IsInstanceValid(root) || Over()) return;
                Open(false);
                if (sayTw == null || !sayTw.IsRunning()) Fade(ChainDim);
            };
        }
        Paint();
        Layout(false);
    }
}
