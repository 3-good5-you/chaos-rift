using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Tournament (user's pick 2026-12-25, "painted bracket", replacing the white one that felt empty): the bracket left to
/// right over a painted desert, every duelist a banner, solid roads (yours gold) to the stadium with the cup. The dark
/// side is that stadium at night: the next match, the prizes, DUEL; champion = fireworks, knocked out = its lights off.
/// Phone: the same painting and bracket, smaller. Kit: RiftMenu.Desert.cs. `-- --demo --state=new|mid|won|out [--phone]`.
public partial class TournamentScreen : RiftMenu
{
    Tournament tour = null!;
    bool ph;
    static (Tournament? T, int Round) seen;   // what this screen last showed: a round won since then is walked in front of you

    public static string Track => Md("solo_04");   // Duel Setup keeps it between rounds
    protected override string? MusicPath => Track;
    protected override void OnBack() => Transition.Go(this, "res://ui/DuelModes.tscn");

    // the painting in map units (tools/tournament_map/paint_bracket.py): its size and the middle of the stadium's sand

    protected override void Build()
    {
        Demo.Ensure();
        Stage();
        if (Session.Tour == null && P.Tour == null) Again();
        tour = Session.Tour ??= P.Tour!;
        if (tour.Foe != null && P.Tour != tour) { P.Tour = tour; Session.Save(); }   // from here on it is in the save
        ph = TouchInput.Phone;
        Rift(ph ? 0.6f : 0.67f, ph ? 0.55f : 0.61f);

        // eight rows under the round names; the painting is moved so that its stadium lies level with their middle
        var (top, foot, mid) = BracketRows(); float sp = (H - top - foot) / 8;
        float z = Desert(mid);
        bg.P("lit", tour.YouOut ? 0f : 1f);
        TopBack(this, "TOURNAMENT");
        Bracket(top, sp, new Vector2(CupX * z, mid), z);
        var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        if (ph) PNext(page); else NextMatch(page);
        seen = (tour, tour.Round);
    }

    /// The middle of the dark side.
    float DarkX => NightMid;
    float DarkW => 2 * (W - DarkX) - (ph ? 2 * M : 100);

    // ---------------------------------------------------------------- the bracket

    bool Lost(string k)
    {
        for (int r = 0; r < 3; r++)
            for (int m = 0; m < tour.Winners[r].Length; m++)
            {
                var (a, b) = tour.Pair(r, m);
                if ((a == k || b == k) && tour.Winners[r][m] is { } w && w != k) return true;
            }
        return false;
    }
    /// The furthest column a duelist reached (0 = first round).
    int Depth(string k)
    {
        int d = 0;
        for (int r = 0; r < 3; r++) if (tour.Winners[r].Contains(k)) d = r + 1;
        return d;
    }

    /// Round names on top, eight banners on the left, the winners further right, the stadium last (`cup`, its sand).
    void Bracket(float top, float sp, Vector2 cup, float z)
    {
        var ys = new List<float[]> { Enumerable.Range(0, 8).Select(i => top + (i + 0.5f) * sp).ToArray() };
        for (int r = 1; r < 3; r++) ys.Add(Enumerable.Range(0, 8 >> r).Select(m => (ys[r - 1][2 * m] + ys[r - 1][2 * m + 1]) / 2).ToArray());
        float left = ph ? M + 8 : 86, gap = ph ? 36 : 84, w = (cup.X - 128 * z - left - 2 * gap + (ph ? 0 : 10)) / 3;
        float X(int r) => left + r * (w + gap);
        float[] hs = { Math.Min(ph ? 40 : 58, sp - (ph ? 26 : 34)), ph ? 48 : 64, ph ? 48 : 62 };

        // round names over their columns: the current one gold with a diamond under it
        int now = tour.Champion != null ? 3 : tour.Round;
        string[] heads = { "QUARTERFINAL", "SEMIFINAL", "FINAL", "CHAMPION" };
        for (int r = 0; r < 4; r++)
        {
            float cx = r == 3 ? cup.X : X(r) + w / 2, room = r == 3 ? Math.Min(w + gap - 6, 2 * (CrackX(top) - cup.X) - 16) : w + gap - 6, y = top - (ph ? 34 : 38);
            var col = r == now ? new Color(0.54f, 0.34f, 0.02f) : Graphite;
            Edged(Fit(this, heads[r], ph ? BodyBold : Title, ph ? 15 : r == now ? 16 : 14, ph ? 12 : 11, col, new Rect2(cx - room / 2, y, room, 26)), Cream with { A = 0.8f }, 6);
            if (r == now) Pip(this, new Vector2(cx, y + (ph ? 29 : 32)), 7);
        }

        // roads under the banners, the plain ones first and yours last
        int walked = tour.Champion == Tournament.You ? 3 : tour.Round;
        bool walk = seen.T == tour && seen.Round < tour.Round && !tour.YouOut;
        var roads = new List<(int Kind, int R, int I)>();
        for (int r = 0; r < 3; r++)
            for (int i = 0; i < ys[r].Length; i++)
            {
                var (a, b) = tour.Pair(r, i / 2);
                var who = i % 2 == 0 ? a : b; var win = tour.Winners[r][i / 2];
                bool live = who == Tournament.You && tour.Foe != null && r == tour.Round;
                roads.Add((live ? 3 : who == null || who != win ? 0 : who == Tournament.You ? 2 : 1, r, i));
            }
        foreach (var (kind, r, i) in roads.OrderBy(x => x.Kind))
        {
            var from = new Vector2(X(r) + w - (ph ? 4 : 2), ys[r][i]);
            // the upper final road comes in over the far rim, the lower one ends at the foot of the wall
            var to = r < 2 ? new Vector2(X(r + 1), ys[r + 1][i / 2]) : cup + (i == 0 ? new Vector2(-52, -66) : new Vector2(-91, 99)) * z;
            Road(from, to, kind, !walk ? 0 : kind == 2 && r == walked - 1 ? 0.5 : kind == 3 ? 1.5 : 0);
        }

        for (int r = 0; r < 3; r++)
            for (int i = 0; i < ys[r].Length; i++)
            {
                var (a, b) = tour.Pair(r, i / 2);
                var key = i % 2 == 0 ? a : b;
                bool beaten = key != null && Lost(key) && r == Depth(key);
                var flag = Banner(this, new Vector2(X(r), ys[r][i]), w, hs[r], key, beaten);
                if (key == Tournament.You && r == Depth(key) && tour.Champion != key) Flag(flag, "YOU", new Vector2(w - (ph ? 2 : 16), -2), Sun, Ink);
                if (walk && key == Tournament.You && r == walked) Arrive(flag, 1.3);
            }

        // the cup on the sand; once it's decided the champion stands over it
        string line = Lang.F("{0:N0} DP", Tournament.Ladder[0].Dp);
        if (tour.Champion is { } ch)
        {
            var face = Face(this, cup + new Vector2(0, -64 * z), (ch == Tournament.You ? 170 : 128) * z, ch, true);   // your picture's frame is part of its size
            Cup(this, cup + new Vector2(0, 22 * z), 74 * z);
            line = NameOf(ch);
            if (walk && ch == Tournament.You) Arrive(face, 1.3);
        }
        else Cup(this, cup + new Vector2(0, -26 * z), 128 * z);
        float half = Math.Min(130 * z, CrackX(cup.Y + 140 * z) - cup.X - 6);
        Edged(Fit(this, line, Title, ph ? 16 : 22, 12, Brown, new Rect2(cup.X - half, cup.Y + 116 * z, 2 * half, 34)));
    }

    /// The next stop of your road: there once the road has reached it.
    void Arrive(Control c, double at)
    {
        c.Modulate = Colors.Transparent;
        c.PivotOffset = c.Size / 2; c.Scale = Vector2.One * 0.8f;
        var t = CreateTween().SetParallel();
        t.TweenProperty(c, "modulate", Colors.White, 0.25).SetDelay(at);
        t.TweenProperty(c, "scale", Vector2.One, 0.35).SetDelay(at).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    /// A road with the bend the land was painted for: 0 = not (or no longer) in play, 1 = a winner's, 2 = yours, 3 = yours
    /// to the match ahead (it breathes). `walk` > 0: it runs out in front of you after that many seconds.
    void Road(Vector2 a, Vector2 b, int kind, double walk)
    {
        var pts = new Vector2[41];
        float dx = b.X - a.X;
        Vector2 p1 = a + new Vector2(dx * 0.65f, 0), p2 = b - new Vector2(dx * 0.65f, 0);
        for (int i = 0; i < pts.Length; i++) { float t = i / 40f; pts[i] = a.Lerp(p1, t).Lerp(p1.Lerp(p2, t), t).Lerp(p1.Lerp(p2, t).Lerp(p2.Lerp(b, t), t), t); }
        float k = walk > 0 ? 0 : 1, u = ph ? 0.75f : 1, wide = (kind >= 2 ? 13 : kind == 1 ? 11 : 8) * u;
        var c = new Control { MouseFilter = MouseFilterEnum.Ignore };
        c.Draw += () =>
        {
            int n = (int)MathF.Ceiling(k * 40);
            if (n < 1) return;
            var part = pts[..(n + 1)];
            if (kind >= 2) for (int g = 3; g > 0; g--) c.DrawPolyline(part, Sun with { A = 0.13f }, wide + 9 * g * u, true);
            Color rim = kind >= 2 ? new Color(0.35f, 0.23f, 0.03f) : kind == 1 ? new Color(0.23f, 0.2f, 0.19f) : new Color(0.52f, 0.46f, 0.38f), top = kind >= 2 ? Sun : kind == 1 ? new Color(1, 0.965f, 0.875f) : new Color(0.75f, 0.69f, 0.58f);
            foreach (var (ink, w) in new[] { (rim, wide + 5 * u), (top, wide) })
            {
                c.DrawPolyline(part, ink, w, true);
                c.DrawCircle(part[0], w / 2, ink, true, -1, true); c.DrawCircle(part[^1], w / 2, ink, true, -1, true);
            }
            if (kind >= 2) for (int i = 1; i + 1 < n; i += 4) c.DrawPolyline(pts[i..(i + 3)], new Color(1, 0.95f, 0.77f), 3 * u, true);
        };
        AddChild(c);
        if (walk > 0) CreateTween().TweenMethod(Callable.From<float>(v => { k = v; c.QueueRedraw(); }), 0f, 1f, 0.8).SetDelay(walk).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        else if (kind == 3) { var t = c.CreateTween().SetLoops(); t.TweenProperty(c, "modulate:a", 0.55f, 0.9); t.TweenProperty(c, "modulate:a", 1f, 0.9); }
    }

    // ---------------------------------------------------------------- the night side

    /// The next one: a new line-up, or the same after giving up in the first round (Tournament.Same).
    static void Again() => Session.Tour = P.Tour?.Foe != null ? P.Tour : new Tournament(new Rng((ulong)Session.Rng.Int(1 << 30)));
    /// A match you left goes on where it stood: at the Side Deck, before its next duel.
    void Duel() => Transition.Go(this, Session.ResumeMatch() ?? "res://ui/DuelSetup.tscn");
    string DuelWord => tour.Now == null ? "DUEL" : "CONTINUE";
    void NewOne() { Again(); Transition.Go(this, "res://ui/Tournament.tscn"); }

    /// "Syrus beat you. Aster won the tournament."
    string OutLine()
    {
        static string N(string k) => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(NameOf(k).ToLowerInvariant());
        string by = Beater, ch = tour.Champion!;
        return by == ch ? Lang.F("{0} beat you and won the tournament.", N(by)) : Lang.F("{0} beat you. {1} won the tournament.", N(by), N(ch));
    }
    /// It, as large as fits, on two lines where one has no room.
    void OutWords(Control host, Rect2 r, int size)
    {
        string s = OutLine();
        while (size > 12 && Body.GetMultilineStringSize(s, HorizontalAlignment.Center, r.Size.X, Z(size)).Y > r.Size.Y) size--;
        Kit.Put(host, s, Body, Z(size), new Color(0.8f, 0.83f, 0.9f), r.Position, r.Size, HorizontalAlignment.Center, wrap: true).MouseFilter = MouseFilterEnum.Ignore;
    }
    string Beater => Enumerable.Range(0, tour.Winners[tour.LostRound].Length).Where(m => tour.Pair(tour.LostRound, m) is var (a, b) && (a == Tournament.You || b == Tournament.You)).Select(m => tour.Winners[tour.LostRound][m]!).First();

    /// You and the other one, side by side; `faded` = you, beaten. Returns the y under the names.
    float Pair(Control host, float y, float d, string foe, bool faded)
    {
        float cx = DarkX, off = Math.Min(DarkW / 4 + 10, d * 0.78f + 20), half = 2 * off - 24;
        var me = UI.Cosmetics.Framed(Avatar, P.Frame, d * 1.12f);
        me.Position = new Vector2(cx - off - d * 0.56f, y - d * 0.06f); host.AddChild(me);
        if (faded) me.Modulate = new Color(0.45f, 0.45f, 0.5f);
        Face(host, new Vector2(cx + off, y + d / 2), d, foe, true);
        if (!faded) Mid(host, tour.Now is { } m ? Ltr($"{m.Wins} \u2013 {m.Losses}") : "VS", Title, ph ? 30 : 34, Silver, new Rect2(cx - 60, y + d / 2 - 30, 120, 60));
        y += d + (ph ? 10 : 16);
        Fit(host, NameOf(Tournament.You), Title, ph ? 16 : 18, 12, faded ? Mist : Silver, new Rect2(cx - off - half / 2, y, half, 28));
        Fit(host, NameOf(foe), Title, ph ? 16 : 18, 12, Silver, new Rect2(cx + off - half / 2, y, half, 28));
        return y + (ph ? 28 : 32);
    }

    void Head(Control host, string small, string big, Color ink)
    {
        float x = DarkX - DarkW / 2, y = ph ? 22 : H * 0.055f;
        Mid(host, small, Thin, ph ? 14 : 15, Mist, new Rect2(x, y, DarkW, 24));
        Fit(host, big, Title, ph ? 34 : 38, 18, ink, new Rect2(x, y + (ph ? 24 : 28), DarkW, 54));
    }

    void Rockets(Control host)
    {
        float r = DarkW / 2;
        host.AddChild(new Party { Size = new Vector2(W, H), Paper = 0, Big = ph ? 62 : 90, MouseFilter = MouseFilterEnum.Ignore,
            Bursts = new[] { new Vector2(DarkX - r * 0.8f, H * 0.23f), new Vector2(DarkX + r * 0.82f, H * 0.2f), new Vector2(DarkX - r * 0.62f, H * 0.44f), new Vector2(DarkX + r * 0.7f, H * 0.42f) } });
    }

    void NextMatch(Control host)
    {
        float cx = DarkX, w = Math.Min(DarkW, 480), y = H * 0.17f;
        if (tour.Foe is { } foe)
        {
            Head(host, "NEXT MATCH", Tournament.RoundNames[tour.Round], GoldLight);
            float d = H * 0.155f, off = Math.Min(DarkW / 4 + 10, d * 0.78f + 20);
            y = Pair(host, y, d, foe.Key, false);
            Mid(host, new OpponentPick(foe.Key, foe.Deck, foe.Level).Tier, Title, 14, Session.TierColor(foe.Level), new Rect2(cx + off - 110, y - 2, 220, 22));
        }
        else if (tour.Champion == Tournament.You)
        {
            Head(host, "YOU ARE THE", "CHAMPION", GoldLight);
            Rockets(host);
            Face(host, new Vector2(cx, y + H * 0.105f), H * 0.22f, Tournament.You, true);
            Cup(host, new Vector2(cx, H * 0.53f), H * 0.22f);
        }
        else
        {
            Head(host, Tournament.RoundNames[tour.LostRound], "KNOCKED OUT", Silver);
            y = Pair(host, y, H * 0.145f, Beater, true);
            OutWords(host, new Rect2(cx - DarkW / 2, y + 6, DarkW, 62), 20);
        }

        // what each place pays; gold = what is yours already (or what you got)
        float rh = Math.Min(40, H * 0.034f), top = H * 0.7f;
        int mine = tour.NoPrize ? -1 : tour.Place ?? 3 - tour.Round;
        Plate(host, new Rect2(cx - w / 2, top - 12, w, 4 * rh + 24), Box(new Color(0.03f, 0.035f, 0.08f, 0.72f), default, 0, 12));
        for (int i = 0; i < 4; i++)
        {
            var (dp, n, _) = Tournament.Ladder[i];
            if (i == 0) n++;   // the champion also gets the finalist's ace (Results)
            var r = new Rect2(cx - w / 2 + 8, top + i * rh, w - 16, rh);
            if (i == mine) Plate(host, r, Box(Sun with { A = 0.18f }, Sun, 1, 7));
            Fit(host, Tournament.PlaceNames[i], Title, 13, 11, i == mine ? GoldLight : Mist, new Rect2(r.Position + new Vector2(14, 0), new Vector2(w * 0.46f, rh))).HorizontalAlignment = HorizontalAlignment.Left;
            Fit(host, Lang.F("{0:N0} DP", dp) + Cards(n), BodyBold, 16, 12, i == mine ? GoldLight : Silver, new Rect2(r.Position + new Vector2(w * 0.5f, 0), new Vector2(w * 0.5f - 30, rh))).HorizontalAlignment = HorizontalAlignment.Right;
        }
        bool duel = tour.Foe != null;
        float bw = Math.Min(w, duel ? 300 : 440), bh = Math.Min(80, H * 0.067f);
        Solid(host, new Rect2(cx - bw / 2, H - bh - H * 0.05f, bw, bh), duel ? DuelWord : "NEW TOURNAMENT", duel ? Duel : NewOne, true, duel ? 0.42f : 0.34f);
    }

    static string Cards(int n) => n == 1 ? Lang.Tr("  +  1 card") : Lang.F("  +  {0} cards", n);

    /// Screenshots: `--demo --state=new|mid|walk|won|out`.
    static void Stage()
    {
        if (!OS.GetCmdlineUserArgs().Contains("--demo")) return;
        var state = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--state="))?[8..] ?? "new";
        var t = new Tournament(new Rng(7));
        if (state is "mid" or "walk" or "won") { t.PlayOthers(); t.Record(true); }
        if (state == "won") { t.PlayOthers(); t.Record(true); t.PlayOthers(); t.Record(true); }
        if (state == "out") { t.PlayOthers(); t.Record(false); }
        if (state == "walk") seen = (t, 0);   // trailer: your road is walked in front of you
        Session.Tour = t;
    }
}
