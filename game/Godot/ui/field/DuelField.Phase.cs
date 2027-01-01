using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Phase control, Master Duel style: a round phase button at the right-middle showing the turn and phase,
/// plus a centre callout on each change. While you can act in Main/Battle the button pulses: left click goes
/// to the next phase, right click lists the phases you can go to now.
public partial class DuelField
{
    Label phaseTurn = null!, phaseName = null!;
    Panel phaseCircle = null!;
    Control? phaseMenu;
    int endTurnAfterBattle = -1;   // END TURN picked in the Battle Phase: the turn number whose Main Phase 2 is passed straight through
    Tween? pulse;
    int lastTurn = -1;
    Prompt? phasePrompt;
    Color phaseColor = RivalPanels.Gold;

    static readonly Act[] PhaseActs = { Act.ToBattle, Act.ToMain2, Act.EndTurn };
    static string PhaseActName(Act a) => a switch { Act.ToBattle => "BATTLE PHASE", Act.ToMain2 => "MAIN PHASE 2", _ => "END TURN" };

    static StyleBoxFlat Pill(Color bg, Color border, int radius, float skew = 0, Color? glow = null, int glowSize = 0, int bw = 1) => new()
    {
        BgColor = bg, BorderColor = border,
        BorderWidthTop = bw, BorderWidthBottom = bw, BorderWidthLeft = bw, BorderWidthRight = bw,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        CornerDetail = 12, AntiAliasing = true, Skew = new Vector2(skew, 0),
        ShadowColor = glow ?? new Color(0, 0, 0, 0), ShadowSize = glowSize,
    };

    void BuildPhase()
    {
        const float D = 150;
        var c = new Vector2(W - (Phone ? 20 : 24) - D, H / 2 - D / 2);
        phaseCircle = Box(hud, new Rect2(c, new Vector2(D, D)), Pill(new Color(0.03f, 0.03f, 0.045f, 0.92f), RivalPanels.Gold, (int)(D / 2), 0, null, 0, 3));
        phaseCircle.PivotOffset = new Vector2(D / 2, D / 2);
        phaseCircle.MouseFilter = MouseFilterEnum.Stop;
        phaseCircle.GuiInput += PhaseInput;
        phaseTurn = Put(phaseCircle, "", Cond, 19, new Color(1, 1, 1, 0.6f), new Vector2(0, 38), new Vector2(D, 24), HorizontalAlignment.Center);
        phaseName = Put(phaseCircle, "", Impact, 32, Colors.White, new Vector2(0, 62), new Vector2(D, 44), HorizontalAlignment.Center, 6);
    }

    void ShowPhase(Phase p, int side, int turn, bool callout = true)
    {
        var c = side == 0 ? Pm.You : Pm.Them;
        phaseColor = c;
        int now = (int)p;
        bool newTurn = turn != lastTurn;
        lastTurn = turn;
        phaseTurn.Text = D?.Setup.Board is { } board ? Lang.F("TURN {0} OF {1}", Math.Clamp((turn - 1) / 2, 1, board.Turns), board.Turns) : Lang.F("TURN {0}", turn);   // a Challenge counts your turns (it starts on the engine's turn 3)
        phaseTurn.AddThemeColorOverride("font_color", c);
        phaseName.Text = PhaseNames[now];
        int ps = 32;   // "PRINCIPAL 1" / Arabic touched the circle's edge: measured as the label draws it
        do phaseName.AddThemeFontSizeOverride("font_size", ps);
        while (phaseName.GetMinimumSize().X > 124 && --ps > 18);
        phaseCircle.AddThemeStyleboxOverride("panel", Pill(new Color(0.03f, 0.03f, 0.045f, 0.92f), c, 75, 0, new Color(c, 0.4f), 18, 3));
        phaseCircle.Scale = new Vector2(1.12f, 1.12f);
        CreateTween().TweenProperty(phaseCircle, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        // The phase's name lies on the turn player's half of the field (Battle in ember, as its zone wave).
        if (!newTurn && callout) FieldTitle(PhaseNames[now] + " PHASE", side, p == Phase.Battle ? FxEmber : side == 0 ? RivalPanels.Gold : Pm.Them, 110);
        for (int i = 0; i < 2; i++)
        {
            var pc = i == 0 ? Pm.You : Pm.Them;
            profile[i].AddThemeStyleboxOverride("panel", Glass(pc * new Color(1, 1, 1, i == side ? 0.95f : 0.3f), i == side ? 0.35f : 0));
        }
    }

    /// Master Duel style: the new phase's name flashes across the middle of the field.
    Label? callout;
    Tween? calloutTw;

    void Callout(string text, Color c)
    {
        // Phases can change faster than a callout fades: drop the old one (and its tween) first.
        calloutTw?.Kill();
        callout?.QueueFree();
        var l = callout = Put(hud, text, Impact, 82, c, new Vector2(0, H / 2 - 60), new Vector2(W, 110), HorizontalAlignment.Center, 14);
        l.PivotOffset = new Vector2(W / 2, 55);
        l.Scale = new Vector2(1.25f, 1.25f);
        l.Modulate = new Color(1, 1, 1, 0);
        var tw = calloutTw = CreateTween().SetParallel();
        tw.TweenProperty(l, "modulate:a", 1f, 0.12);
        tw.TweenProperty(l, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.Chain().TweenInterval(0.35);
        tw.Chain().TweenProperty(l, "modulate:a", 0f, 0.3);
        tw.Parallel().TweenProperty(l, "scale", new Vector2(0.92f, 0.92f), 0.3);
        tw.Chain().TweenCallback(Callable.From(() => { if (callout == l) callout = null; l.QueueFree(); }));
    }

    // ---- your phase changes

    /// Next phase in order: Battle, then Main 2, then end of turn (whichever the engine offers first).
    static int NextPhase(Prompt p)
    {
        foreach (var a in PhaseActs)
        {
            int i = p.Options.FindIndex(o => o.Act == a);
            if (i >= 0) return i;
        }
        return -1;
    }

    void PhaseInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || phasePrompt == null) return;
        if (mb.ButtonIndex == MouseButton.Left && TouchInput.On) OpenMenu(phasePrompt);   // touch: a tap shows the phases to pick, no stray skips
        else if (mb.ButtonIndex == MouseButton.Left) PhaseLeft();
        else if (mb.ButtonIndex == MouseButton.Right) OpenMenu(phasePrompt);
    }

    void PhaseLeft()
    {
        if (phasePrompt == null) return;
        CancelAttack();
        int i = NextPhase(phasePrompt);
        if (i >= 0) Answer(i);
    }

    /// Right click on the phase circle (picked in the Round 3 Lab, 2026-11-22): the phases you can go to fan out as pills
    /// on an arc to the circle's left, in order top to bottom (BATTLE, MAIN 2, END TURN). Right click again closes it.
    void OpenMenu(Prompt p)
    {
        if (phaseMenu != null) { CloseMenu(); return; }
        var opts = Enumerable.Range(0, p.Options.Count).Where(i => PhaseActs.Contains(p.Options[i].Act))
            .OrderBy(i => Array.IndexOf(PhaseActs, p.Options[i].Act)).Select(i => (idx: i, act: p.Options[i].Act)).ToList();
        // Battle Phase (player feedback 2.2): the engine only offers MAIN 2 here; END TURN goes through it and on.
        if (p.Kind == Ask.Battle && opts.FirstOrDefault(o => o.act == Act.ToMain2) is { act: Act.ToMain2 } m2 && !opts.Any(o => o.act == Act.EndTurn))
            opts.Add((m2.idx, Act.EndTurn));
        if (opts.Count == 0) return;
        var cc = phaseCircle.Position + phaseCircle.Size / 2;
        var menu = phaseMenu = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        hud.AddChild(menu);
        Sfx("SE_DECK_WINDOW_OPEN");
        int n = opts.Count;
        for (int k = 0; k < n; k++)
        {
            var (idx, act) = opts[k];
            bool viaMain2 = act == Act.EndTurn && p.Options[idx].Act == Act.ToMain2;
            var col = act == Act.ToBattle ? FxEmber : act == Act.EndTurn ? EmSilver : RivalPanels.Gold;
            var s = Phone ? new Vector2(250, 84) : new Vector2(200, 50);   // phone: thumb-sized pills (84 = 48dp)
            var pill = new Panel { Size = s, PivotOffset = s / 2, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
            pill.AddThemeStyleboxOverride("panel", EmBox(new Color(0.03f, 0.032f, 0.045f, 0.94f), col, 25, 2, 0.5f, 12));
            var l = Put(pill, PhaseActName(act), Cond, Phone ? 28 : 21, Colors.White, new Vector2(16, 0), new Vector2(s.X - 16, s.Y), HorizontalAlignment.Center);
            l.VerticalAlignment = VerticalAlignment.Center;
            pill.AddChild(new ColorRect { Position = new Vector2(18, s.Y / 2 - 4), Size = new Vector2(8, 8), Color = col, Rotation = Mathf.Pi / 4, PivotOffset = new Vector2(4, 4), MouseFilter = MouseFilterEnum.Ignore });
            pill.MouseEntered += () => pill.CreateTween().TweenProperty(pill, "scale", new Vector2(1.06f, 1.06f), 0.1);
            pill.MouseExited += () => pill.CreateTween().TweenProperty(pill, "scale", Vector2.One, 0.1);
            pill.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                CancelAttack(); CloseMenu();
                if (viaMain2) endTurnAfterBattle = D.Turn;
                Answer(idx);
            };
            menu.AddChild(pill);
            // > 180 degrees = above the circle's middle; the pill's right end sits on the arc, 148 px out (the circle is 75)
            float ang = Mathf.DegToRad(180 + ((n - 1) / 2f - k) * 31);
            var home = cc + Vector2.FromAngle(ang) * (Phone ? 200 : 148) - new Vector2(s.X, s.Y / 2);
            pill.Position = cc - s / 2; pill.Modulate = new Color(1, 1, 1, 0);
            var tw = pill.CreateTween().SetParallel();
            tw.TweenProperty(pill, "position", home, 0.26).SetDelay(k * 0.045).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(pill, "modulate:a", 1f, 0.16).SetDelay(k * 0.045);
        }
    }

    void CloseMenu()
    {
        phaseMenu?.QueueFree();
        phaseMenu = null;
    }
}
