using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Emotes in real duels (2026-11-28, FX Lab row 201 pick D). The round chat button right of your profile opens the
/// wheel: one page of faces round a hub (scroll or Q / E turns the page), click a face to send it. It stands bare beside
/// your profile (EmBare); in a LAN duel it also goes to the other PC as an `emote` message and shows beside your box there.
/// Faces, pages and the look come from DuelField.FxLab.Emotes.cs.
public partial class DuelField
{
    static int emPage;                              // the page the wheel opens on (the last one used)
    Action<InputEvent>? emWheelInput;               // set while the wheel is open; _Input hands it every event
    readonly Control?[] emShown = new Control?[2];  // each side's face on screen (a new one replaces it)

    Control? emButton;   // the chat button: one of the controls the phone hand fits beside (FitHand)

    void BuildEmoteButton()
    {
        if (fxLab || lab) return;
        var b = emButton = EmChatButton(tmp: false);
        b.MouseFilter = MouseFilterEnum.Stop;
        b.MouseDefaultCursorShape = CursorShape.PointingHand;
        b.Modulate = new Color(1, 1, 1, 0.75f);
        b.MouseEntered += () => b.Modulate = Colors.White;
        b.MouseExited += () => b.Modulate = new Color(1, 1, 1, 0.75f);
        b.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            b.AcceptEvent();
            EmPress(b);
            EmWheelOpen();
        };
    }

    /// Shows a face for a side (style D) and, for yours in a LAN duel, sends it. Unknown ids (a newer set) are skipped.
    void EmSend(int side, string id)
    {
        var st = EmStickers.FirstOrDefault(s => s.Card == id);
        if (st.Card == null) return;
        if (emShown[side] is { } old && IsInstanceValid(old)) old.QueueFree();
        Sfx(side == 0 ? "SE_POPUP" : "SE_DUEL_SELECT");
        emShown[side] = EmBare(side, null, st, 2.4);
        if (side == 0 && Lan.On) Lan.Link?.Send(new LanLink.Msg { T = "emote", Name = id });
    }

    /// The other PC's faces (LanLink keeps them apart from the duel's messages).
    void EmReceive()
    {
        if (Lan.On && Lan.Link is { } l)
            while (l.Emotes.TryDequeue(out var id)) EmSend(1, id);
    }

    void EmWheelOpen()
    {
        if (emWheelInput != null) return;
        var root = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop };
        hud.AddChild(root);
        root.AddChild(new ColorRect { Size = new Vector2(W, H), Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore });
        var c = new Vector2(W / 2, H / 2);
        const float R = 300, chipS = 124, hubR = 92, iconS = 112;
        Vector2[] Circle(float r) { var v = new Vector2[97]; for (int i = 0; i < v.Length; i++) v[i] = Vector2.FromAngle(i * Mathf.Tau / 96) * r; return v; }
        root.AddChild(new Line2D { Width = 60, DefaultColor = new Color(0.02f, 0.02f, 0.03f, 0.55f), Antialiased = true, Position = c, Points = Circle(R) });
        root.AddChild(new Line2D { Width = 1.5f, DefaultColor = new Color(RivalPanels.Gold, 0.25f), Antialiased = true, Position = c, Points = Circle(R * 1.11f) });
        var hub = new Panel { Position = c - new Vector2(hubR, hubR), Size = new Vector2(hubR * 2, hubR * 2), MouseFilter = MouseFilterEnum.Ignore };
        hub.AddThemeStyleboxOverride("panel", EmBox(EmInk, new Color(1, 1, 1, 0.12f), (int)hubR, 2, 0.5f, 24));
        root.AddChild(hub);
        var dots = new List<Panel>();
        for (int i = 0; i < EmSets.Length; i++)
        {
            var d = new Panel { Size = new Vector2(10, 10), Position = new Vector2(hubR - 5 - (EmSets.Length - 1) * 10 + i * 20, 146), MouseFilter = MouseFilterEnum.Ignore, PivotOffset = new Vector2(5, 5) };
            d.AddThemeStyleboxOverride("panel", EmBox(new Color(1, 1, 1, 0.3f), Colors.Transparent, 5, 0, 0, 0));
            hub.AddChild(d); dots.Add(d);
        }
        var say = Put(root, "", Cond, 30, EmCream, new Vector2(c.X - 300, c.Y + R + 74), new Vector2(600, 40), HorizontalAlignment.Center);
        say.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
        say.AddThemeConstantOverride("outline_size", 8);
        var arc = new Line2D { Width = 5, DefaultColor = RivalPanels.Gold, Antialiased = true, Position = c, BeginCapMode = Line2D.LineCapMode.Round, EndCapMode = Line2D.LineCapMode.Round, Modulate = new Color(1, 1, 1, 0) };
        var ap = new Vector2[13];
        for (int i = 0; i < ap.Length; i++) ap[i] = Vector2.FromAngle(Mathf.DegToRad(-20 + i * 40f / 12)) * 106;
        arc.Points = ap;
        root.AddChild(arc);

        Control? icon = null;
        var chips = new List<EmChip>();
        EmChip? lit = null;
        int n = 8, page = Math.Clamp(emPage, 0, EmSets.Length - 1);
        float Ang(int i) => -Mathf.Pi / 2 + i * Mathf.Tau / n;

        void Fill(int dir)
        {
            float step = Mathf.Tau / n * dir;
            foreach (var ch in chips)   // the old page spins on out
            {
                var p = ch.P; var a0 = (p.Position + p.Size / 2 - c).Angle();
                var tw = p.CreateTween().SetParallel();
                tw.TweenMethod(Callable.From<float>(k => p.Position = c + Vector2.FromAngle(a0 + step * k) * R - p.Size / 2), 0f, 1f, 0.18);
                tw.TweenProperty(p, "modulate:a", 0f, 0.15);
                tw.Chain().TweenCallback(Callable.From(p.QueueFree));
            }
            chips = new List<EmChip>();
            lit = null; arc.Modulate = new Color(1, 1, 1, 0); say.Text = "";
            n = EmSets[page].Length;
            step = Mathf.Tau / n * dir;
            for (int i = 0; i < n; i++)
            {
                var ch = EmMakeChip(root, c, null, EmStickers[EmSets[page][i]], new Vector2(chipS, chipS));
                chips.Add(ch);
                ch.P.Modulate = new Color(1, 1, 1, 0); ch.P.Scale = new Vector2(0.7f, 0.7f);
                float from = Ang(i) - step, to = Ang(i), r0 = dir == 0 ? R / 2 : R;
                var p = ch.P;
                double d = (dir == 0 ? 0 : 0.08) + i * 0.02;
                var tw = p.CreateTween().SetParallel();
                tw.TweenMethod(Callable.From<float>(k => p.Position = c + Vector2.FromAngle(Mathf.Lerp(from, to, k)) * Mathf.Lerp(r0, R, k) - p.Size / 2), 0f, 1f, 0.28)
                  .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                tw.TweenProperty(p, "scale", Vector2.One, 0.28).SetDelay(d);
                tw.TweenProperty(p, "modulate:a", 1f, 0.15).SetDelay(d);
            }
            icon?.QueueFree();
            icon = EmSticker(hub, EmStickers[EmSets[page][0]].Card, new Vector2(hubR - iconS / 2, 22), iconS);
            for (int i = 0; i < dots.Count; i++)
            {
                ((StyleBoxFlat)dots[i].GetThemeStylebox("panel")).BgColor = i == page ? RivalPanels.Gold : new Color(1, 1, 1, 0.3f);
                dots[i].Scale = i == page ? new Vector2(1.35f, 1.35f) : Vector2.One;
            }
            if (dir != 0) Sfx("SE_DUEL_SELECT");
        }
        void Turn(int dir)
        {
            page = (page + dir + EmSets.Length) % EmSets.Length;
            emPage = page;
            Fill(dir);
        }
        // the face under the mouse: on the ring band, by angle
        void Hover(Vector2 m)
        {
            var v = m - c;
            int i = v.Length() is > R - chipS * 0.75f and < R + chipS * 0.75f
                ? Mathf.PosMod(Mathf.RoundToInt((v.Angle() + Mathf.Pi / 2) / (Mathf.Tau / n)), n) : -1;
            var h = i >= 0 && i < chips.Count ? chips[i] : null;
            if (h == lit) return;
            if (lit != null) EmLit(lit, false);
            lit = h;
            if (lit == null) { arc.Modulate = new Color(1, 1, 1, 0); say.Text = ""; return; }
            EmLit(lit, true);
            say.Text = lit.Sticker!.Value.Say;
            arc.Modulate = Colors.White;
            arc.CreateTween().TweenProperty(arc, "rotation", Ang(i), 0.16).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        void Close()
        {
            emWheelInput = null;
            root.MouseFilter = MouseFilterEnum.Ignore;
            root.PivotOffset = c;
            var shut = root.CreateTween().SetParallel();
            shut.TweenProperty(root, "modulate:a", 0f, 0.2);
            shut.TweenProperty(root, "scale", new Vector2(0.94f, 0.94f), 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            shut.Chain().TweenCallback(Callable.From(root.QueueFree));
        }

        emWheelInput = e =>
        {
            switch (e)
            {
                case InputEventMouseMotion: Hover(root.GetLocalMousePosition()); return;   // motion stays unhandled: card hover etc. keep working
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }: Turn(1); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }: Turn(-1); break;
                // touch: a swipe is no tap, and a tap on the hub (the page dots) turns the page (phone test 2026-12-10)
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } when TouchInput.On && TouchInput.Dragging: break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } when TouchInput.On && (root.GetLocalMousePosition() - c).Length() < hubR: Turn(1); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }:
                    Hover(root.GetLocalMousePosition());
                    var send = lit?.Sticker;
                    Close();
                    if (send != null) { Sfx("SE_DUEL_DECIDE"); EmSend(0, send.Value.Card); }
                    break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }: Close(); break;
                case InputEventKey { Pressed: true, Echo: false, Keycode: Key.E }: Turn(1); break;
                case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q }: Turn(-1); break;
                case InputEventKey { Pressed: true } when e.IsActionPressed("ui_cancel"): Close(); break;
                case InputEventMouseButton or InputEventKey: break;   // swallowed while open
                default: return;
            }
            GetViewport().SetInputAsHandled();
        };
        Fill(0);
        FadeIn(root, 0.15f);
    }
}
