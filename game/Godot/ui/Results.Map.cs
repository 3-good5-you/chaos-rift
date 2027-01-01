using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// A challenge's results, on the map it was picked from (2026-12-27), PC and phone alike: by day the stop just played and
/// the ones its trail leads to, by night the same land with the rival, beaten or smug. A first solve turns the stop gold,
/// lights the trail dot by dot, opens the padlocks at its end and walks your picture to the next one. Map: ChallengeMap.cs.
/// Dev: `--case=puzzle` (solved), `--case=puzzleagain|puzzlelost`, `--stop=N`.
public partial class Results
{
    void MapResult(Puzzles.Puzzle z)
    {
        bool ph = TouchInput.Phone;
        int here = Array.IndexOf(Puzzles.All, z);
        Rift(ph ? 0.62f : 0.66f, ph ? 0.58f : 0.6f);
        HideGround();
        float u = ph ? 1 : H / 1200, x = ph ? M + 6 : 90, room = Math.Min(CrackX(0), CrackX(H)) - x - 40, y = ph ? 14 : 56 * u;
        float foot = ph ? 190 : 316 * u, bh = ph ? CH : 76, by = ph ? H - 24 - CH : H - bh - H * 0.05f, d = ph ? 50 : 60;   // foot = the words' end, d = your picture

        var (look, parts, at) = ChallengeSelect.Round(here, W, H, Top, Bottom, (foot + d + by) / 2, foot);
        bg = look;   // Burst
        Soon(parts.Select(p => p.File).ToArray());
        foreach (var (file, r) in parts)
        {
            var p = Pic(this, Now(file), r.Position, r.Size);
            p.Material = look;
            p.TreeExiting += () => { if (p.Texture is { } t) { p.Texture = null; t.Dispose(); } };   // not whenever .NET next collects
        }
        Trail(here, at, foot, by, d);

        string mood = outcome switch { 1 => "_sad", 0 => "_happy", _ => "" };
        float side = CrackX(H * 0.5f) + 60;
        Appear(AtHome(this, rival, mood, ph ? (side + W - M) / 2 : W * 0.815f, H * (ph ? 0.88f : 0.86f), W * (ph ? 0.38f : 0.36f)), 0.2, new Vector2(200, 0));

        void Line(string s, int size, int min, Color c, float h, double when)
        {
            var l = Edged(Fit(this, s, Title, size, min, c, new Rect2(x, y, room, h)), Sheet);
            l.HorizontalAlignment = HorizontalAlignment.Left;
            Appear(l, when);
            y += h;
        }
        Line(Headline, Big(ph ? 84 : 116), 40, Won ? new Color(0.66f, 0.44f, 0.07f) : new Color(0.23f, 0.25f, 0.31f), ph ? 96 : 140 * u, 0.1);
        Line(ChallengeSub(z), ph ? 17 : 24, 13, Bark, ph ? 30 : 40 * u, 0.4);
        Hair(this, new Vector2(x + 2, y + 6), ph ? 160 : 220, GoldC, 3);
        y += ph ? 14 : 26 * u;
        Line((Session.LastDp > 0 ? Lang.F("+{0} DP", Session.LastDp) + "   ·   " : "") + ChallengeLine(z), ph ? 18 : 26, 13, Bark, ph ? 34 : 50 * u, 0.6);

        TourButtons(new Rect2(ph ? M : x, by, ph ? room - (Session.LastReplay != null ? CH + 16 : 0) : Items.Length == 1 ? 400 : Math.Min(Items.Length * 430 - 30, room - 100), bh), ph ? 16 : 30, 1.4);
    }

    /// The trail and stops between the words and the buttons, and your picture on them.
    void Trail(int here, Vector2[] at, float foot, float by, float d)
    {
        bool ph = TouchInput.Phone, fresh = Won && Session.LastDp > 0;
        var before = P.Solved.Where(id => !fresh || id != Puzzles.All[here].Id).ToHashSet();
        float go = fresh ? 0 : 1;   // how far the light has come along the trail
        float Seen(float y, float r) => Math.Clamp(Math.Min(y - r - foot, by - 14 - y - r) / 40, 0, 1);
        var dots = ChallengeSelect.Trail.Select(t => (t.A, Dots: ChallengeSelect.Dots(at, t.A, t.B).Where(p => Seen(p.Y, 7) > 0).ToList())).Where(t => t.Dots.Count > 0).ToList();
        var map = new Control { Name = "Trail", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(map);
        map.Draw += () =>
        {
            foreach (var (a, line) in dots)
                for (int k = 0; k < line.Count; k++)
                {
                    bool gold = (a == here ? go * line.Count > k : true) && P.Solved.Contains(Puzzles.All[a].Id);
                    ChallengeSelect.DrawDot(map, line[k], gold, !gold && !ChallengeSelect.all, Seen(line[k].Y, 7));
                }
        };
        var solved = go > 0 ? P.Solved : before;
        var discs = new List<Control>();
        for (int k = 0; k < at.Length; k++)
        {
            int i = k; float r = ChallengeSelect.Radius(i), a = Seen(at[i].Y, r);
            if (a <= 0) continue;
            var c = new Control { Position = at[i], Modulate = new Color(1, 1, 1, a), MouseFilter = MouseFilterEnum.Ignore };
            map.AddChild(c);
            discs.Add(c);
            var n = Mid(c, $"{i + 1}", Title, ph ? 15 : 19, Ink, new Rect2(-r, -r, 2 * r, 2 * r));
            void Number() { bool open = ChallengeSelect.Open(i, solved); n.Visible = open; n.AddThemeColorOverride("font_color", solved.Contains(Puzzles.All[i].Id) ? Ink : Silver); }
            Number();
            c.Draw += () => { Number(); ChallengeSelect.DrawStop(c, Vector2.Zero, r, i == here, solved.Contains(Puzzles.All[i].Id), ChallengeSelect.Open(i, solved)); };
            // a first solve: this stop turns gold with a hop, the ones it opens do the same when the light reaches them
            bool opens = !ChallengeSelect.Open(i, before) && ChallengeSelect.Open(i, P.Solved);
            if (!fresh || i != here && !opens) continue;
            var hop = CreateTween();
            hop.TweenInterval(i == here ? 0.7 : 1.7);
            hop.TweenCallback(Callable.From(() => { solved = i == here ? before.Append(Puzzles.All[here].Id).ToHashSet() : P.Solved; c.QueueRedraw(); }));
            hop.TweenProperty(c, "scale", new Vector2(1.25f, 1.25f), 0.12);
            hop.TweenProperty(c, "scale", Vector2.One, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Vector2 Over(int i) => at[i] - new Vector2(0, ChallengeSelect.Radius(i) + d / 2 + 6);
        var you = new Control { Name = "You", Position = Over(here), MouseFilter = MouseFilterEnum.Ignore };
        map.AddChild(you);
        Face(you, Vector2.Zero, d, Tournament.You, true);
        if (!fresh) return;
        var light = CreateTween();
        light.TweenInterval(0.9);
        light.TweenMethod(Callable.From<float>(v => { go = v; map.QueueRedraw(); }), 0f, 1f, 0.8);
        if (ChallengeSelect.NextOpen(Puzzles.All[here], P.Solved) is { } z && Array.IndexOf(Puzzles.All, z) is var next && Seen(at[next].Y, ChallengeSelect.Radius(next)) > 0)
            light.TweenProperty(you, "position", Over(next), 0.7).SetDelay(0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
    }
}
