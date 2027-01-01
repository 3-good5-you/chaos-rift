using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Challenges, PC and phone alike (2026-12-25, user's reference: a campaign map). Light side: a painted map you climb, one
/// round stop per challenge on a dotted trail that splits and joins again (ChallengeMap.cs); solved stops and the trail
/// out of them are gold, stops not yet open carry a padlock, your picture stands at the next one. Drag, swipe, wheel or
/// arrows. Dark side: the picked one's title, one vague line, the rival, limit, reward, START. Nothing about the board is
/// told here: no hands, no draws, no hints. A click picks, a second click or START plays. Dev: `--pick=N`, `--openall`.
public partial class ChallengeSelect : RiftMenu
{
    static readonly string[] Rivals = { "joey", "mai", "bakura", "marik", "kaiba", "yugi" };   // who you play in each stretch
    public static RivalPanels.Rival RivalOf(Puzzles.Puzzle z) => RivalPanels.Of(Tournament.Get(Rivals[Puzzles.Stretch(Array.IndexOf(Puzzles.All, z))]));

    /// Make `z` the duel to play next.
    public static void Ready(Puzzles.Puzzle z)
    {
        Session.Puzzle = z;
        Session.Match = false;
        Session.Selected = Array.FindIndex(Session.Roster, r => r.File == RivalOf(z).File);
        Session.ModeDeck = null;
        Session.Profile.LastChallenge = z.Id;
        Session.Save();
    }

    /// The one played last, also after a restart; a save from before this was kept: the furthest one solved.
    static Puzzles.Puzzle? Last => Session.Puzzle ?? Puzzles.Get(P.LastChallenge) ?? Puzzles.All.LastOrDefault(z => P.Solved.Contains(z.Id));

    readonly List<Control> spots = new();
    Control back = null!, pan = null!, page = null!;   // the land; the trail and stops on it; the picked one's words
    float cam, speed, dragY;   // cam = how far up the map the view is
    bool dragging, ph;
    Tween? glide;

    protected override string? MusicPath => Md("solo_06");
    protected override int ItemCount => Puzzles.All.Length;
    protected override void OnBack() => Transition.Go(this, "res://ui/DuelModes.tscn");
    bool Solved(int i) => P.Solved.Contains(Puzzles.All[i].Id);
    bool Open(int i) => Open(i, P.Solved);

    protected override void Build()
    {
        Demo.Ensure();
        Session.Mode = GameMode.Challenges;
        ph = TouchInput.Phone;
        Rift(Line.Top, Line.Bottom);
        ((CanvasItem)GetChild(GetChildCount() - 1)).Visible = false;   // the land covers all of it (its smoke is the dearest part of a menu)
        back = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(back);
        var ground = new Control { Size = new Vector2(CrackX(0) + 20, H), MouseFilter = MouseFilterEnum.Stop, ClipContents = true };
        AddChild(ground);
        ground.GuiInput += Drag;
        pan = new Control { MouseFilter = MouseFilterEnum.Pass };
        ground.AddChild(pan);
        Land();
        Trails();
        for (int i = 0; i < ItemCount; i++) Spot(i);
        int here = Array.IndexOf(Puzzles.All, NextOpen(Last, P.Solved));
        if (here >= 0)
        {
            float d = ph ? 50 : 60;
            var you = new Control { Position = at[here] - new Vector2(0, Radius(here) + d / 2 + 6), MouseFilter = MouseFilterEnum.Ignore };
            pan.AddChild(you);
            Face(you, Vector2.Zero, d, Tournament.You, true);
            Fades(you, at[here].Y);
        }

        TopBack(this, "CHALLENGES");
        Put(this, Lang.F("SOLVED {0} / {1}", P.Solved.Count(id => Puzzles.Get(id) != null), ItemCount), Title, ph ? 16 : 18, GoldDeep, ph ? new Vector2(M + 4, 112) : new Vector2(HeadX + 2, 124));
        page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);

        int first = int.TryParse(Demo.Arg("pick"), out var pk) ? Math.Clamp(pk, 0, ItemCount - 1) : First();
        MoveTo(at[0].Y - at[first].Y);
        SetFocus(first);
    }

    internal static float Radius(int i) => (TouchInput.Phone ? 27 : 30) + 3 * Puzzles.All[i].Turns;

    /// One stop: a disc with its number (a little bigger for more turns); a padlock while it is closed.
    void Spot(int i)
    {
        bool solved = Solved(i), open = Open(i);
        float r = Radius(i), s = 2 * r + 24;
        var spot = new Control { Position = at[i] - new Vector2(s, s) / 2, Size = new Vector2(s, s) };
        pan.AddChild(spot);
        var c = spot.Size / 2;
        spot.Draw += () => DrawStop(spot, c, r, i == Focus, solved, open);
        if (open) Mid(spot, $"{i + 1}", Title, ph ? 15 : 19, solved ? Ink : Silver, new Rect2(Vector2.Zero, spot.Size));
        Click(spot, () => { if (i == Focus && Open(i)) Choose(i); else SetFocus(i); }, release: true);
        spots.Add(spot);
        Fades(spot, at[i].Y);
    }

    /// The disc of a stop without its number, also on the results.
    internal static void DrawStop(CanvasItem o, Vector2 c, float r, bool on, bool solved, bool open)
    {
        o.DrawCircle(c + new Vector2(0, 5), r + 4, new Color(0, 0, 0, 0.35f), true, -1, true);
        if (on) o.DrawCircle(c, r + 11, GoldLight with { A = 0.6f }, true, -1, true);
        o.DrawCircle(c, r + 2, on ? GoldLight : open ? Colors.White : Mist, true, -1, true);
        o.DrawCircle(c, r - 3, solved ? GoldC : open ? Ink : new Color(0.3f, 0.31f, 0.35f), true, -1, true);
        if (open) return;
        o.DrawArc(c + new Vector2(0, -4), 7, Mathf.Pi, Mathf.Tau, 16, Silver, 3, true);
        o.DrawStyleBox(Box(Silver, default, 0, 3), new Rect2(c + new Vector2(-10, -4), new Vector2(20, 15)));
    }

    // ---------------------------------------------------------------- moving on the map

    readonly List<(CanvasItem What, float Y)> fades = new();
    /// Map pieces dissolve under the title, and those off the screen aren't drawn.
    void Fades(CanvasItem c, float y) => fades.Add((c, y));

    void MoveTo(float up)
    {
        cam = Math.Clamp(up, 0, at[0].Y - at[^1].Y);
        float y0 = TopEdge(cam - at[0].Y, H, scale), head = ph ? 150 : 170;
        pan.Position = back.Position = new Vector2(0, y0);
        ShowLand(y0);
        foreach (var (c, y) in fades)
        {
            float a = Math.Clamp((y0 + y - head) / 80, 0, 1);
            bool show = a > 0 && y0 + y < H + 220;
            if (c.Visible != show) c.Visible = show;
            if (show && c.Modulate.A != a) c.Modulate = new Color(1, 1, 1, a);
        }
    }

    void GlideTo(int i)
    {
        glide?.Kill();
        speed = 0;
        float to = at[0].Y - at[i].Y;
        glide = CreateTween();
        glide.TweenMethod(Callable.From<float>(MoveTo), cam, to, Math.Clamp(Math.Abs(to - cam) / 2600, 0.25, 0.9)).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    void Drag(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } mb)
        {
            glide?.Kill();
            if (mb.ButtonIndex == MouseButton.Left) { dragY = mb.GlobalPosition.Y; dragging = true; speed = 0; }
            else if (mb.ButtonIndex == MouseButton.WheelUp) speed = Math.Max(speed, 0) + 900;
            else if (mb.ButtonIndex == MouseButton.WheelDown) speed = Math.Min(speed, 0) - 900;
        }
        else if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left }) dragging = false;
        else if (dragging && e is InputEventMouseMotion m)
        {
            float by = m.GlobalPosition.Y - dragY;
            dragY = m.GlobalPosition.Y;
            MoveTo(cam + by);
            speed = Math.Clamp(Mathf.Lerp(speed, by * 60, 0.4f), -2400, 2400);   // carried on after you let go (_Process)
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (dragging) { speed *= MathF.Exp(-(float)delta * 8); return; }   // held still before letting go: no throw
        if (Math.Abs(speed) < 5) return;
        MoveTo(cam + speed * (float)delta);
        speed *= MathF.Exp(-(float)delta * 4);
    }

    /// The map climbs: up and right go on, down and left go back.
    public override void _UnhandledInput(InputEvent e)
    {
        int d = e.IsActionPressed("ui_up") || e.IsActionPressed("ui_right") ? 1 : e.IsActionPressed("ui_down") || e.IsActionPressed("ui_left") ? -1 : 0;
        if (d != 0) SetFocus(Math.Clamp(Focus + d, 0, ItemCount - 1));
        else base._UnhandledInput(e);
    }

    // ---------------------------------------------------------------- the picked one, on the dark side

    protected override void OnFocus(int old, int now)
    {
        if (now < 0) return;
        if (old >= 0) { spots[old].QueueRedraw(); GlideTo(now); }
        spots[now].QueueRedraw();
        foreach (var c in page.GetChildren()) c.QueueFree();
        var z = Puzzles.All[now];
        string go = Solved(now) ? "PLAY AGAIN" : "START";
        var rival = RivalOf(z);
        float x = CrackX(0) + (ph ? 46 : 80), w = W - x - (ph ? M : 90), y = ph ? 40 : H * 0.2f;
        Put(page, $"{now + 1}", Title, ph ? 24 : 30, GoldLight, new Vector2(x, y));
        y += ph ? 42 : 52;
        float Wrapped(string s, Font f, int size, int min, Color c, float room, float h)
        {
            float Tall() => f.GetMultilineStringSize(Lang.Tr(s), HorizontalAlignment.Left, room, size).Y;
            while (size > min && Tall() > h) size--;
            Kit.Put(page, s, f, size, c, new Vector2(x, y), new Vector2(room, h), wrap: true);
            return Math.Min(h, Tall());
        }
        y += Wrapped(z.Name, Title, ph ? 38 : 54, 20, Silver, w, ph ? 100 : 140) + 12;
        Hair(page, new Vector2(x, y), 150, GoldC);
        y += ph ? 16 : 26;
        Wrapped(Puzzles.Line(z), Body, ph ? 23 : 28, 16, Silver * new Color(1, 1, 1, 0.86f), w, ph ? 130 : 160);

        float fy = ph ? H - M - CH - 116 : H * 0.64f;
        void Row(string s, int size, Color c, float dy) => Fit(page, s, Title, size, 11, c, new Rect2(x, fy + dy, w, 34)).HorizontalAlignment = HorizontalAlignment.Left;
        Row(rival.Name.ToUpperInvariant(), ph ? 20 : 26, Silver, 0);
        Row(z.Limit, ph ? 15 : 19, GoldLight, ph ? 32 : 38);
        Row(Solved(now) ? Lang.Tr("SOLVED") : Lang.F("REWARD  {0} DP", z.Dp), ph ? 15 : 19, Solved(now) ? GoldLight : Mist, ph ? 60 : 70);
        if (!Open(now))
        {
            var l = Kit.Put(page, "Solve a challenge that leads here to open it.", Body, ph ? 23 : 26, Mist, new Vector2(x, ph ? H - M - CH + 8 : H - 160), new Vector2(w, 80), wrap: true);
            l.MouseFilter = MouseFilterEnum.Ignore;
        }
        else if (ph) PButton(page, new Rect2(x, H - M - CH, w, CH), go, false, () => OnChoose(now), main: true);
        else Button(page, go, new Vector2(x + 180, H - 130), () => OnChoose(now), 28);
    }

    protected override void OnChoose(int i)
    {
        if (!Open(i)) return;   // Enter on a closed stop
        Ready(Puzzles.All[i]);
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }
}
