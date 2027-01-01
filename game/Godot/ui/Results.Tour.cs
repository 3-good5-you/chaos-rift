using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// A tournament round's results (user's picks 2026-12-25), PC and phone alike, in the stadium the bracket leads to: day on
/// the light side of the rift, floodlights on the dark one. Won it all: your picture in a laurel over the three you beat
/// (no podium: many rivals' pictures end at the waist), then the prize cards on a beam of light. Any other round: the
/// split results, with who waits in the next round, or your prize when you are out. Kit: RiftMenu.Desert.cs.
/// Dev: `--case=champion`, `--tour --case=matchwin|matchloss --rival=N`.
public partial class Results
{
    void TourResult(Tournament t)
    {
        if (t.Place == 0) Champion(t); else TourSplit(t);
    }

    // ---------------------------------------------------------------- champion

    void Champion(Tournament t)
    {
        bool ph = TouchInput.Phone;
        Rift(0.5f, 0.5f);
        Stadium(ph ? 0.6f : 0.68f);
        float cx = W / 2;
        var ribbon = Ribbon(this, "CHAMPION", new Vector2(cx, ph ? 66 : H * 0.1f), ph ? 480 : 760, ph ? 72 : H * 0.1f, ph ? 44 : 72);
        Appear(ribbon, 0.2, new Vector2(0, -160));

        // beat 1: you in the laurel, the cup, and the three beaten on the way
        var first = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(first);
        float d = ph ? 190 : H * 0.27f, my = ph ? 262 : H * 0.385f;
        Laurel(first, new Vector2(cx, my), d);
        var me = Face(null, d * 1.12f); me.Position = new Vector2(cx, my) - me.Size / 2; first.AddChild(me);
        Cup(first, new Vector2(cx, my + d * 0.56f), d * 0.42f);
        Edged(Fit(first, NameOf(Tournament.You), Title, ph ? 26 : 38, 16, Brown, new Rect2(cx - W * 0.2f, my + d * 0.79f, W * 0.4f, 50)));
        float gap = ph ? 34 : 56, bw = Math.Min(ph ? 300 : 390, (W - 2 * M - 2 * gap) / 3), bh = ph ? 54 : 82, x0 = cx - (3 * bw + 2 * gap) / 2;
        for (int r = 0; r < 3; r++)
        {
            int m = Array.IndexOf(t.Winners[r], Tournament.You);
            var (a, b) = t.Pair(r, m);
            var flag = Banner(first, new Vector2(x0 + r * (bw + gap), H - (ph ? 82 : H * 0.14f)), bw, bh, a == Tournament.You ? b : a, under: Tournament.RoundNames[r]);
            Appear(flag, 0.9 + r * 0.3, new Vector2(0, 80));
        }
        AddChild(new Party { Size = new Vector2(W, H), Wait = 0.6, MouseFilter = MouseFilterEnum.Ignore });
        Burst(0.5);

        // beat 2: that sinks away, the ribbon steps back, the cards take the stage
        double t0 = 3.8;
        var back = CreateTween().SetParallel();
        back.TweenProperty(first, "modulate:a", 0f, 0.5).SetDelay(t0);
        back.TweenProperty(first, "position:y", 120f, 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        back.TweenProperty(ribbon, "scale", new Vector2(0.62f, 0.62f), 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        back.TweenProperty(ribbon, "position:y", (ph ? 32 : H * 0.05f) - ribbon.Size.Y / 2, 0.5).SetDelay(t0).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        t0 += 0.5;

        // the finalist's ace (the last card) in the middle, the rest either side; turned over in turn, the ace last
        float y = H * (ph ? 0.44f : 0.45f), big = ph ? 330 : H * 0.375f, ch = ph ? 230 : H * 0.24f, step = ch * 0.686f + (ph ? 22 : 30), off = (big + ch) * 0.343f + (ph ? 26 : 40);
        Appear(Beam(new Vector2(cx, H * 0.78f), W * 0.13f), t0);
        MoveChild(ribbon, -1);
        double cue = t0 + 0.8;
        var rest = cards.Take(Math.Max(0, cards.Count - 1)).ToList();
        int left = (rest.Count + 1) / 2;
        for (int i = 0; i < rest.Count; i++)
        {
            int side = i < left ? -1 : 1, k = i < left ? left - 1 - i : i - left;
            cue = Reveal(this, rest[i], new Vector2(cx + side * (off + k * step), y + 20), ch, t0 + 0.3 + i * 0.12, cue);
        }
        if (cards.Count > 0) cue = Reveal(this, cards[^1], new Vector2(cx, y), big, t0, cue + 0.2);

        // the DP straight on the sand; achievements this win finished slide in once it's all open (PopupAt)
        double end = cue + 0.4;
        var dp = Edged(Mid(this, Lang.F("+{0:N0} DP", 0), Title, ph ? 42 : 62, Brown, new Rect2(0, ph ? H - M - CH - 82 : H * 0.7f, W, ph ? 66 : 90)), px: 14);
        Appear(dp, end);
        CreateTween().TweenMethod(Callable.From<int>(n => dp.Text = Lang.F("+{0:N0} DP", n)), 0, Session.LastDp, 1.0).SetDelay(end).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        done = end + 1.2;
        float w = ph ? 660 : 700, h = ph ? CH : 76;
        TourButtons(new Rect2(cx - w / 2, ph ? H - M - CH : H - h - H * 0.05f, w, h), ph ? 16 : 40, done);
    }

    /// Light from above onto the sand at `foot`, `half` wide there.
    Control Beam(Vector2 foot, float half)
    {
        var c = new Control { MouseFilter = MouseFilterEnum.Ignore };
        c.Draw += () =>
        {
            Color a = new(1, 0.95f, 0.76f, 0.2f), b = new(1, 0.82f, 0.4f, 0.1f);
            for (int i = 0; i < 6; i++)   // a few inside one another: a soft edge
            {
                float k = 1 - i * 0.09f, low = half * k, top = half * 0.38f * k;
                var pts = new List<Vector2> { new(foot.X - top, 0), new(foot.X + top, 0) }; var ink = new List<Color> { a, a };
                for (int j = 0; j <= 20; j++) { float r = j / 20f * Mathf.Pi; pts.Add(foot + new Vector2(Mathf.Cos(r) * low, Mathf.Sin(r) * low * 0.24f)); ink.Add(b); }
                c.DrawPolygon(pts.ToArray(), ink.ToArray());
            }
        };
        AddChild(c);
        return c;
    }

    // ---------------------------------------------------------------- a round won, or knocked out

    void TourSplit(Tournament t)
    {
        bool ph = TouchInput.Phone;
        Rift(ph ? 0.62f : 0.66f, ph ? 0.58f : 0.6f);
        Stadium(0.62f).P("wash", 1f);
        float x = ph ? M + 6 : 90, room = Math.Min(CrackX(0), CrackX(H)) - x - 40, y = ph ? 14 : H * 0.05f;
        Label Line(string s, Font f, int size, int min, Color c, float h, double at)
        {
            var l = Edged(Fit(this, s, f, size, min, c, new Rect2(x, y, room, h)));
            l.HorizontalAlignment = HorizontalAlignment.Left;
            Appear(l, at);
            y += h;
            return l;
        }
        Line(Won ? "VICTORY" : "DEFEAT", Title, Big(ph ? 88 : 116), 40, Won ? new Color(0.66f, 0.44f, 0.07f) : new Color(0.23f, 0.25f, 0.31f), ph ? 104 : 136, 0.1);
        string who = rival.Name.ToUpperInvariant(), round = Lang.Tr(Tournament.RoundNames[Math.Min(2, t.LostRound >= 0 ? t.LostRound : t.Round - 1)]);
        Line(outcome switch { 1 => Lang.F("{0} DEFEATED", who), 0 => Lang.F("{0} WINS", who), _ => Lang.Tr("NO ONE WINS") } + "  ·  " + round, Title, ph ? 17 : 24, 13, Bark, ph ? 30 : 38, 0.4);
        Hair(this, new Vector2(x + 2, y + 6), ph ? 160 : 220, GoldC, 3);
        y += ph ? 16 : 24;
        var stats = new List<string>();
        if (Session.LastDp > 0) stats.Add(Lang.F("+{0} DP", Session.LastDp));
        if (match) stats.Add(Lang.F("MATCH  {0} – {1}", scoreYou, scoreThem));
        if (stats.Count > 0) Line(string.Join("      ", stats), Title, ph ? 19 : 28, 13, Bark, ph ? 34 : 44, 0.6);

        float bh = ph ? CH : 74, by = ph ? H - M - CH : H - bh - H * 0.05f, mid = (y + by) / 2, right = CrackX(mid) - (ph ? 34 : 60);
        cardsArea = new Rect2(x, y + 14, right - x, by - y - 34);
        if (cards.Count > 0) PDeal(0.8);
        else if (t.Foe is { } next)
        {
            // who waits in the next round
            float fw = Math.Min(ph ? 330 : 400, (right - x - (ph ? 76 : 120)) / 2), fh = ph ? 70 : 96;
            var head = Edged(Fit(this, t.Round == 1 ? "ON TO THE SEMIFINAL" : "ON TO THE FINAL", Title, ph ? 24 : 34, 15, Brown, new Rect2(x, mid - fh / 2 - (ph ? 66 : 92), right - x, 44)));
            Appear(head, 0.9);
            Appear(Banner(this, new Vector2(x + 6, mid), fw, fh, Tournament.You), 1.1, new Vector2(-80, 0));
            Appear(Banner(this, new Vector2(right - fw, mid), fw, fh, next.Key), 1.4, new Vector2(80, 0));
            Appear(Edged(Mid(this, "VS", Title, ph ? 30 : 44, Bark, new Rect2((x + right) / 2 - 60, mid - 34, 120, 68))), 1.6);
        }
        string mood = outcome switch { 1 => "_sad", 0 => "_happy", _ => "" };
        float dark = ph ? CrackX(H * 0.5f) + 60 : 0;
        Standing(rival, mood, H * (ph ? 0.92f : 0.9f), new Vector2(ph ? (dark + W - M) / 2 : W * 0.82f, H + 10), 0.2);
        TourButtons(new Rect2(ph ? M : x, by, ph ? room - (Session.LastReplay != null ? CH + 16 : 0) : 630, bh), ph ? 16 : 30, Math.Min(3.0, Math.Max(1.4, cards.Count > 0 ? RevealEnd - 0.3 : 1.6)));
    }

    // ---------------------------------------------------------------- the way on

    /// MAIN MENU and BRACKET across `r`, and SAVE REPLAY as a small round button beside them, level.
    void TourButtons(Rect2 r, float gap, double at)
    {
        var items = Items;
        float bw = (r.Size.X - gap * (items.Length - 1)) / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            int k = i;
            var b = Solid(this, new Rect2(r.Position + new Vector2(i * (bw + gap), 0), new Vector2(bw, r.Size.Y)), items[i].Label, () => Choose(k), i == items.Length - 1);
            Appear(b, at);
            buttons.Add(b);
            targets.Add(items[i].Target);
        }
        if (Session.LastReplay != null) Appear(ReplayDot(new Vector2(r.End.X + (TouchInput.Phone ? 16 : 20), r.Position.Y), r.Size.Y), at);
    }

    /// SAVE REPLAY: a turning arrow round a play sign, its name over it while the mouse is on it; a tick once saved.
    Control ReplayDot(Vector2 at, float d)
    {
        var c = new Control { Position = at, Size = new Vector2(d, d) };
        AddChild(c);
        bool hov = false, saved = false;
        var name = Edged(Mid(c, "SAVE REPLAY", Title, 14, Brown, new Rect2(d / 2 - 160, -40, 320, 30)));
        name.Visible = false;
        c.Draw += () =>
        {
            var o = new Vector2(d, d) / 2; float u = d / 76;
            var ink = new Color(0.94f, 0.9f, 0.81f);
            c.DrawCircle(o, d / 2, GoldC, true, -1, true);
            c.DrawCircle(o, d / 2 - 2, hov && !saved ? new Color(0.2f, 0.18f, 0.2f) : new Color(0.09f, 0.082f, 0.11f), true, -1, true);
            if (saved) { c.DrawPolyline(new[] { o + new Vector2(-13, 1) * u, o + new Vector2(-3, 11) * u, o + new Vector2(15, -11) * u }, GoldLight, 5 * u, true); return; }
            c.DrawArc(o, 19 * u, Mathf.DegToRad(-140), Mathf.DegToRad(165), 40, ink, 4.5f * u, true);
            c.DrawColoredPolygon(new[] { o + new Vector2(-23, -19) * u, o + new Vector2(-17, -4) * u, o + new Vector2(-4, -13) * u }, ink);
            c.DrawColoredPolygon(new[] { o + new Vector2(-5, -8) * u, o + new Vector2(9, 0) * u, o + new Vector2(-5, 8) * u }, GoldLight);
        };
        Click(c, () =>
        {
            if (saved || Session.LastReplay is not { } r) return;
            UiSound(true);
            NamePrompt("NAME THIS REPLAY", r.Title, n =>
            {
                r.Name = n;
                try { r.Save(Session.ReplayDir); Session.LastReplay = null; saved = true; name.Text = Lang.Tr("REPLAY SAVED"); name.Visible = true; c.QueueRedraw(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr($"replay: {e.Message}"); }
            });
        }, on => { if (saved) return; hov = on; name.Visible = on; c.QueueRedraw(); });
        return c;
    }
}
