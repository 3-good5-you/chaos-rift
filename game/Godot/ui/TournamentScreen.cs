using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Tournament (Menu Lab pick 2026-11-16, replacing the mirrored bracket: players couldn't tell where they were): the
/// bracket left to right in the light (round names over the columns, your plate gold with YOU, your rival's with
/// NEXT, the cup at the end); the dark side holds only the next match and DUEL. `-- --demo --state=new|mid|won|out`.
public partial class TournamentScreen : RiftMenu
{
    Tournament tour = null!;

    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() => Transition.Go(this, "res://ui/DuelModes.tscn");

    protected override void Build()
    {
        Demo.Ensure();
        Stage();
        Session.Tour ??= new Tournament(new Rng((ulong)Session.Rng.Int(1 << 30)));
        tour = Session.Tour;
        if (TouchInput.Phone) { PhoneBuild(); return; }   // TournamentScreen.Phone.cs
        Rift(0.67f, 0.61f);
        Back("MODES");
        Put(this, "TOURNAMENT", Title, 38, Ink, new Vector2(80, 58));
        Hair(this, new Vector2(82, 106), 140, GoldC);
        Bracket(new Rect2(84, 150, CrackX(H) - 84 - 60, H - 150 - 70), false);
        NextMatch(new Rect2(CrackX(H * 0.5f) + 40, 70, W - CrackX(H * 0.5f) - 100, H - 130));
    }

    // ---------------------------------------------------------------- pieces (Menu Lab pick 2026-11-16: the user's
    // reference bracket, left to right; the dark side shows only the next match, DUEL at the bottom)

    static string NameOf(string k) => k == Tournament.You ? Settings.PlayerName.ToUpperInvariant() : Tournament.Get(k).Name;
    string Status => tour.Champion is { } c ? (c == Tournament.You ? "YOU ARE THE CHAMPION" : Lang.F("{0} WINS", NameOf(c))) : tour.YouOut ? "KNOCKED OUT" : Tournament.RoundNames[tour.Round];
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

    /// The bracket in `area`: round names on top, eight seats on the left, winners further right, the cup last.
    /// `rings` = round pictures with the name beside them instead of name plates.
    void Bracket(Rect2 area, bool rings)
    {
        // phone: the same bracket in the light side's width, every text at least 15 (the Touch Kit floor)
        bool ph = TouchInput.Phone;
        float top = area.Position.Y + 60, sp = (area.End.Y - top) / 8f, plateH = Math.Min(ph ? 52 : 62, sp - 16);
        int Fz(int pc) => ph ? Math.Max(15, pc) : pc;
        float gap = ph ? 24 : 70, pw = (area.Size.X - 3 * gap - 90) / 3, w0 = ph ? pw : 230, w1 = ph ? pw : 215, w2 = ph ? pw : 200;
        float[] colX = { area.Position.X, area.Position.X + w0 + gap, area.Position.X + w0 + w1 + 2 * gap };
        float[] colW = { w0, w1, w2 };
        float cupX = colX[2] + w2 + gap + (ph ? 45 : 60), cupR = ph ? 48 : 59;
        var ys = new List<float[]> { Enumerable.Range(0, 8).Select(i => top + (i + 0.5f) * sp).ToArray() };
        for (int r = 1; r < 4; r++) ys.Add(Enumerable.Range(0, 8 >> r).Select(m => (ys[r - 1][2 * m] + ys[r - 1][2 * m + 1]) / 2).ToArray());

        // round names over their columns: done ones ticked, the current one gold with a diamond under it
        int now = tour.Champion != null ? 3 : tour.Round;
        string[] heads = { "QUARTERFINAL", "SEMIFINAL", "FINAL", "CHAMPION" };
        for (int r = 0; r < 4; r++)
        {
            float cx = r == 3 ? cupX : colX[r] + colW[r] / 2;
            var col = r == now ? GoldDeep : r < now ? Graphite : Graphite * new Color(1, 1, 1, 0.45f);
            // phone: one plain bold face for every head and name, so the narrow columns never mix two fonts
            // (no tick on phone: a done round's head is already the dimmer ink, and QUARTERFINAL alone fills its column)
            if (ph) Fit(this, heads[r], BodyBold, 15, 15, col, new Rect2(cx - (r == 3 ? 60 : colW[r] / 2 + gap / 2 - 2), area.Position.Y, r == 3 ? 120 : colW[r] + gap - 4, 26));
            else Mid(this, (r < now ? "✓  " : "") + heads[r], Title, r == now ? 16 : 14, col, new Rect2(cx - 120, area.Position.Y, 240, 26));
            if (r == now) Pip(this, new Vector2(cx, area.Position.Y + 36), 8);
        }

        // lines under the plates; your road gold, the live match pulsing
        for (int r = 0; r < 3; r++)
            for (int m = 0; m < (8 >> (r + 1)); m++)
            {
                var (pa, pb) = tour.Pair(r, m);
                var win = tour.Winners[r][m];
                bool live = r == tour.Round && tour.Champion == null && !tour.YouOut && (pa == Tournament.You || pb == Tournament.You);
                for (int k = 0; k < 2; k++)
                {
                    var who = k == 0 ? pa : pb;
                    var a = new Vector2(colX[r] + colW[r], ys[r][2 * m + k]);
                    var b = new Vector2(r == 2 ? cupX - cupR + 1 : colX[r + 1], ys[r + 1][m]);
                    float mx = a.X + gap / 2;
                    bool mine = who == Tournament.You && (win == Tournament.You || live);
                    bool lit = win != null && win == who;
                    var col = mine ? GoldC : lit ? Ink * new Color(1, 1, 1, 0.6f) : Ink * new Color(1, 1, 1, 0.16f);
                    var line = new Line2D { Points = new[] { a, new Vector2(mx, a.Y), new Vector2(mx, b.Y), b }, Width = mine ? 3.5f : lit ? 2 : 1.5f, DefaultColor = col, JointMode = Line2D.LineJointMode.Round };
                    AddChild(line);
                    if (live && who == Tournament.You) { var tw = line.CreateTween().SetLoops(); tw.TweenProperty(line, "modulate:a", 0.35f, 0.7); tw.TweenProperty(line, "modulate:a", 1f, 0.7); }
                }
            }

        void Seat(int r, int i, string? key)
        {
            float w = colW[r], h = r == 0 ? plateH : plateH * 0.9f, y = ys[r][i];
            var rect = new Rect2(colX[r], y - h / 2, w, h);
            if (key == null)
            {
                Plate(this, rect, Box(new Color(1, 1, 1, 0.3f), Ink * new Color(1, 1, 1, 0.14f), 1.5f, 99));
                if (ph) Fit(this, "TO BE DECIDED", BodyBold, 15, 15, Graphite * new Color(1, 1, 1, 0.45f), rect.Grow(-10));
                else Mid(this, "TO BE DECIDED", Thin, 11, Graphite * new Color(1, 1, 1, 0.45f), rect);
                return;
            }
            bool you = key == Tournament.You, beaten = Lost(key) && r == Depth(key), next = tour.Foe?.Key == key && r == tour.Round;
            if (!rings)
            {
                var s = you ? Box(new Color(1f, 0.96f, 0.86f), GoldC, 2.5f, 99, 14, GoldC with { A = 0.3f }, new Vector2(0, 3))
                    : next ? Box(Colors.White, Ink * new Color(1, 1, 1, 0.8f), 2, 99, 10, new Color(0, 0, 0, 0.15f), new Vector2(0, 3))
                    : Box(new Color(1, 1, 1, beaten ? 0.35f : 0.9f), new Color(0, 0, 0, 0.08f), 1, 99, beaten ? 0 : 6, new Color(0, 0, 0, 0.1f), new Vector2(0, 2));
                Plate(this, rect, s);
            }
            float d = rings ? h + 6 : h - 8;
            Face(this, new Vector2(rect.Position.X + h / 2, y), d, key, you || next, beaten ? 0.45f : 1);
            float tagW = 0;
            var nameBox = ph ? new Rect2(rect.Position.X + h + 2, y - 13, w - h - 10, 26) : new Rect2(rect.Position.X + h + 6, y - 13, w - h - 14 - tagW, 26);
            var nameCol = you ? GoldDeep : Ink * new Color(1, 1, 1, beaten ? 0.4f : 1);
            var name = ph ? Fit(this, NameOf(key), BodyBold, 16, 15, nameCol, nameBox) : Put(this, NameOf(key), Title, r == 0 ? 15 : 14, nameCol, nameBox.Position + new Vector2(0, 2), nameBox.Size);
            name.VerticalAlignment = VerticalAlignment.Center; name.ClipText = true;
            if (ph) name.HorizontalAlignment = HorizontalAlignment.Left;
            if (beaten)
            {
                // measured as the label shapes it (joined Arabic letters are far narrower than the loose ones)
                var tl = new TextLine();
                tl.AddString(name.Text, name.GetThemeFont("font"), name.GetThemeFontSize("font_size"), Lang.Code);
                bool ar = Lang.Code == "ar";
                Hair(this, new Vector2(nameBox.Position.X, y + (ar ? 5 : 1)), Math.Min(nameBox.Size.X, tl.GetSize().X), Ink * new Color(1, 1, 1, 0.4f), 1.5f);
            }
            // small tags hanging on the plate's top edge, clear of the name
            if (you && r == Depth(key) && !tour.YouOut && tour.Champion == null) Tag(this, "YOU", new Vector2(rect.End.X - 34, rect.Position.Y - 1), GoldC, Ink, Fz(10));
            if (next) Tag(this, "NEXT", new Vector2(rect.End.X - 38, rect.Position.Y - 1), Ink, GoldLight, Fz(10));
        }
        for (int i = 0; i < 8; i++) Seat(0, i, tour.Seats[i]);
        for (int r = 1; r < 3; r++) for (int m = 0; m < (8 >> r); m++) Seat(r, m, tour.Winners[r - 1][m]);

        // the cup, with the champion's face on it once decided
        var cc = new Vector2(cupX, ys[3][0]);
        if (tour.Champion is { } ch) { Face(this, cc, 110, ch, true); Mid(this, NameOf(ch), Title, 15, GoldDeep, new Rect2(cc + new Vector2(-110, 62), new Vector2(220, 24))); }
        else Cup(this, cc, 2 * cupR);
        Mid(this, Lang.F("{0:N0} DP", Tournament.Ladder[0].Dp), Title, 15, GoldDeep, new Rect2(cc + new Vector2(-110, 90), new Vector2(220, 24)));
    }


    /// The next match on the dark side on the dark side: you VS them, their difficulty, DUEL, and one line on what winning is worth.
    void NextMatch(Rect2 r)
    {
        float cx = r.GetCenter().X, y = r.Position.Y + 60;
        Mid(this, tour.Foe != null ? "NEXT MATCH" : "RESULT", Thin, 15, Mist, new Rect2(r.Position.X, y, r.Size.X, 22));
        Mid(this, Status, Title, 32, GoldLight, new Rect2(r.Position.X, y + 28, r.Size.X, 44));
        y += 130;
        if (tour.Foe is { } foe)
        {
            var yb = UI.Cosmetics.Framed(Avatar, P.Frame, 140); yb.Position = new Vector2(cx - 200, y); AddChild(yb);
            Face(this, new Vector2(cx + 130, y + 70), 140, foe.Key, true);
            Mid(this, "VS", Title, 32, Silver, new Rect2(cx - 60, y + 40, 120, 60));
            Fit(this, Settings.PlayerName.ToUpperInvariant(), Title, 16, 11, Silver, new Rect2(cx - 230, y + 150, 200, 24));
            Fit(this, foe.Name, Title, 16, 11, Silver, new Rect2(cx + 30, y + 150, 200, 24));
            Mid(this, new OpponentPick(foe.Key, foe.Deck, foe.Level).Tier, Title, 13, Session.TierColor(foe.Level), new Rect2(cx + 30, y + 178, 200, 20));
            Button(this, "DUEL", new Vector2(cx, r.End.Y - 20), () => Transition.Go(this, "res://ui/DuelSetup.tscn"), 30);
            int next = Math.Min(2, tour.Round + 1);
            string win = tour.Round == 2 ? Lang.F("Win: champion  ·  {0:N0} DP", Tournament.Ladder[0].Dp) : Lang.F("Win: on to the {0}  ·  {1:N0} DP sure", Tournament.RoundNames[next], Tournament.Ladder[2 - tour.Round].Dp);
            Mid(this, win, Body, 18, Mist, new Rect2(r.Position.X, y + 230, r.Size.X, 26));
        }
        else Button(this, "NEW TOURNAMENT", new Vector2(cx, r.End.Y - 20), () => { Session.Tour = new Tournament(new Rng((ulong)Session.Rng.Int(1 << 30))); Transition.Go(this, "res://ui/Tournament.tscn"); }, 28);
    }

    /// Screenshots: `--demo --state=new|mid|won|out`.
    static void Stage()
    {
        if (!OS.GetCmdlineUserArgs().Contains("--demo")) return;
        var state = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--state="))?[8..] ?? "new";
        var t = new Tournament(new Rng(7));
        if (state is "mid" or "won") { t.PlayOthers(); t.Record(true); }
        if (state == "won") { t.PlayOthers(); t.Record(true); t.PlayOthers(); t.Record(true); }
        if (state == "out") { t.PlayOthers(); t.Record(false); }
        Session.Tour = t;
    }
}
