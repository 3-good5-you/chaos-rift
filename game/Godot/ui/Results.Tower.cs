using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// A Gauntlet floor's results, on the tower (user's picks 2026-12-25), PC and phone alike. A floor won: the beaten hall goes
/// dark and the next one's curtains part. The run lost: what the floors you beat pay, in one or two rows of cards. The
/// tower cleared: you in a laurel under the dome, then all the cards in two rows; a click turns them over at once.
/// Kit: RiftMenu.Tower.cs. Dev: `--case=gauntlet` (cleared), `--case=floorwon|floorlost [--floor=N]`.
public partial class Results
{
    void TowerResult(Gauntlet run)
    {
        if (run.Cleared) TowerCleared(run); else TowerSplit(run);
    }

    /// The prize cards in `area`: up to five in a row, more in two. Returns when the last one is open. `step` = the pause
    /// between two of them.
    double DealRows(Control host, Rect2 area, float gap, double start, double step)
    {
        int n = cards.Count, rows = n > 5 ? 2 : 1, per = (n + rows - 1) / rows;
        float h = Math.Min((area.Size.Y - gap * (rows - 1)) / rows, ((area.Size.X + gap) / Math.Max(per, 3) - gap) / 0.686f), w = h * 0.686f;
        double cue = start + 0.8;
        for (int i = 0; i < n; i++)
        {
            int r = i / per, inRow = Math.Min(per, n - r * per);
            var at = new Vector2(area.GetCenter().X + (i % per - (inRow - 1) / 2f) * (w + gap), area.GetCenter().Y + (r - (rows - 1) / 2f) * (h + gap));
            Reveal(host, cards[i], at, h, start + i * 0.06, cue);
            cue += step;
        }
        return cue + 0.9;
    }

    // ---------------------------------------------------------------- a floor won, or the run over

    void TowerSplit(Gauntlet run)
    {
        bool ph = TouchInput.Phone;
        int n = run.Order.Length, floor = Won ? run.Index - 1 : run.Index;   // the one just played
        Rift(ph ? 0.62f : 0.66f, ph ? 0.58f : 0.6f);
        float z = ph ? 0.8f : Math.Max(1, H / 1200), left = ph ? CrackX(H) - 30 - (AxisX + WallFoot) * z : -20;
        z = Math.Max(z, (CrackX(0) + 0.015f * H - left) / TowerW);
        var land = Tower(z, left, true, wash: 1);
        bool halls = Won || cards.Count == 0;
        float y0 = land.Show((halls ? H * (ph ? 0.8f : 0.81f) : H * 0.72f) - HallFoot(floor) * z);
        if (halls)
        {
            var pan = new Control { Name = "Pan", Position = new Vector2(0, y0), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(pan);
            for (int i = Math.Max(0, floor - 1); i <= Math.Min(n - 1, floor + 1); i++)
                if (i <= run.Index) Hall(pan, run, i, run.Index, z, left, Won && i == run.Index ? 1.1 : -1);
            if (Won) Appear(Beside(pan, new Vector2(Math.Max(left + (AxisX - WallFoot - 34) * z, 62 * z), (HallFoot(run.Index) - 78) * z), 92 * z), 1.0, new Vector2(0, FloorH * z));
        }
        RiftLight();

        float x = ph ? M + 6 : 90, room = Math.Min(CrackX(0), CrackX(H)) - x - 40, y = ph ? 14 : H * 0.05f;
        void Line(string s, Font f, int size, int min, Color c, float h, double at)
        {
            var l = Edged(Fit(this, s, f, size, min, c, new Rect2(x, y, room, h)), Sheet);
            l.HorizontalAlignment = HorizontalAlignment.Left;
            Appear(l, at);
            y += h;
        }
        Line(outcome == 2 ? "DRAW" : Won ? "VICTORY" : "DEFEAT", Title, Big(ph ? 80 : 116), 40, Won ? new Color(0.66f, 0.44f, 0.07f) : new Color(0.23f, 0.25f, 0.31f), ph ? 92 : 136, 0.1);
        string who = Lang.Tr(rival.Name.ToUpperInvariant());
        Line(outcome switch { 1 => Lang.F("{0} DEFEATED", who), 0 => Lang.F("{0} WINS", who), _ => Lang.Tr("NO ONE WINS") } + "  ·  " + Lang.F("FLOOR {0} OF {1}", floor + 1, n), Title, ph ? 16 : 22, 13, Bark, ph ? 28 : 38, 0.4);
        Hair(this, new Vector2(x + 2, y + 6), ph ? 160 : 220, GoldC, 3);
        y += ph ? 14 : 24;
        string tells = Won ? Lang.F("{0:N0} LP CARRIED UP", run.Lp)
            : run.Index == 0 ? Lang.Tr("NO FLOOR BEATEN") : (run.Index == 1 ? Lang.Tr("1 FLOOR BEATEN") : Lang.F("{0} FLOORS BEATEN", run.Index)) + "  ·  " + Lang.F("+{0:N0} DP", Session.LastDp);
        Line(tells, Title, ph ? 18 : 24, 13, Bark, ph ? 32 : 44, 0.6);

        float bh = ph ? CH : 74, by = ph ? H - 24 - CH : H - bh - H * 0.05f, right = CrackX((y + by) / 2) - (ph ? 34 : 44);
        double open = 1.6;
        if (cards.Count > 0) open = DealRows(this, new Rect2(x, y + 12, right - x, by - y - (ph ? 26 : 40)), ph ? 16 : 22, 0.8, 0.5);
        string mood = outcome switch { 1 => "_sad", 0 => "_happy", _ => "" };
        float dark = ph ? CrackX(H * 0.5f) + 60 : 0;
        Standing(rival, mood, H * (ph ? 0.92f : 0.9f), new Vector2(ph ? (dark + W - M) / 2 : W * 0.82f, H + 10), 0.2);
        TourButtons(new Rect2(ph ? M : x, by, ph ? room - (Session.LastReplay != null ? CH + 16 : 0) : 630, bh), ph ? 16 : 30, Math.Min(3.0, open));
    }

    // ---------------------------------------------------------------- the tower cleared

    void TowerCleared(Gauntlet run)
    {
        bool ph = TouchInput.Phone;
        Rift(0.5f, 0.5f);
        float z = Math.Max(W / 1200, H / 750), left = W / 2 - AxisX * z, cx = W / 2;
        Tower(z, left, true).Show(ph ? -50 * z : 0);
        RiftLight();
        var ribbon = Ribbon(this, "TOWER CLEARED", new Vector2(cx, ph ? 58 : H * 0.085f), ph ? 600 : 1020, ph ? 66 : H * 0.1f, ph ? 40 : 72);
        Appear(ribbon, 0.2, new Vector2(0, -160));

        // beat 1: you, with what LP you had left
        var first = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(first);
        float d = ph ? 230 : H * 0.283f, my = ph ? 330 : H * 0.517f;
        Laurel(first, new Vector2(cx, my), d);
        var me = Face(null, d * 1.24f); me.Position = new Vector2(cx, my) - me.Size / 2; first.AddChild(me);
        float ty = my + d * 0.76f;
        Edged(Fit(first, NameOf(Tournament.You), Title, ph ? 30 : 42, 16, Brown, new Rect2(cx - W * 0.2f, ty, W * 0.4f, ph ? 40 : 52)));
        Edged(Fit(first, Lang.F("{0:N0} LP LEFT", run.Lp), Title, ph ? 18 : 22, 14, Brown, new Rect2(cx - W * 0.2f, ty + (ph ? 40 : 52), W * 0.4f, ph ? 30 : 36)));
        AddChild(new Party { Size = new Vector2(W, H), Wait = 0.6, MouseFilter = MouseFilterEnum.Ignore });
        Burst(0.5);

        // beat 2: that sinks away and the cards take the stage
        double t0 = 3.4;
        turning = new();
        var back = CreateTween().SetParallel();
        turning.Add(back);
        back.TweenProperty(first, "modulate:a", 0f, 0.5).SetDelay(t0);
        back.TweenProperty(first, "position:y", 120f, 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        float small = ph ? 0.56f : 0.6f;
        back.TweenProperty(ribbon, "scale", new Vector2(small, small), 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        back.TweenProperty(ribbon, "position:y", (ph ? 28 : H * 0.053f) - ribbon.Size.Y / 2, 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        t0 += 0.4;
        float bh = ph ? CH : 76, by = ph ? H - 34 - bh : H - bh - H * 0.06f, dh = ph ? 54 : 84, top = ph ? 68 : H * 0.12f;
        Appear(Beam(new Vector2(cx, H * 0.8f), W * 0.42f), t0);
        MoveChild(ribbon, -1);
        double end = DealRows(this, new Rect2(ph ? M : 90, top, W - 2 * (ph ? M : 90), by - dh - (ph ? 18 : 30) - top), ph ? 22 : 28, t0, 0.45);
        var dp = Edged(Mid(this, Lang.F("+{0:N0} DP", 0), Title, ph ? 42 : 62, Brown, new Rect2(0, by - dh - (ph ? 8 : 14), W, dh)), px: 14);
        Appear(dp, end);
        var count = CreateTween();
        turning.Add(count);
        count.TweenMethod(Callable.From<int>(v => dp.Text = Lang.F("+{0:N0} DP", v)), 0, Session.LastDp, 1.0).SetDelay(end).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        done = end + 0.8;
        float w = ph ? 676 : 700;
        TourButtons(new Rect2(cx - w / 2, by, w, bh), ph ? 16 : 40, done);

        // a click while they turn: all of it at once
        var skip = new Control { Name = "Skip", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop };
        AddChild(skip);
        var all = turning; turning = null;
        void Finish()
        {
            if (!IsInstanceValid(skip) || skip.IsQueuedForDeletion()) return;
            skip.QueueFree();
            foreach (var t in all) if (t.IsValid()) t.CustomStep(60);
        }
        skip.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Finish(); };
        GetTree().CreateTimer(done).Timeout += () => { if (IsInstanceValid(skip)) skip.QueueFree(); };
    }
    List<Tween>? turning;   // while the cleared tower is laid out: everything its second beat still has to play
}
