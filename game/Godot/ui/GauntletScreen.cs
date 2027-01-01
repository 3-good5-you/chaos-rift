using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Gauntlet (user's pick 2026-12-25, replacing the steps and the phone's list): a tower in the sky you climb, one rival's
/// hall per floor, easiest at the foot. Who waits above is not told: closed curtains, how hard, what it pays. A floor won
/// since you were last here is climbed in front of you and the next curtains part. The dark side is the tower at night:
/// the next rival, what the run pays, DUEL. Drag, swipe, wheel or arrows look up and down. Phone: the same, smaller.
/// Kit: RiftMenu.Tower.cs. Dev: `-- --demo --floor=N` (floors beaten).
public partial class GauntletScreen : RiftMenu
{
    Gauntlet run = null!;
    bool ph, dragging;
    TowerLand land = null!;
    Control pan = null!, you = null!;
    readonly Control?[] halls = new Control?[32];
    float z, left, y0, speed, dragY, low, head;   // head > 0: the title reaches over the halls, they dissolve under it
    int now, was;
    Tween? glide;
    static (Gauntlet? Run, int Index) seen;   // what this screen last showed

    public static string Track => Md("solo_11");   // Duel Setup keeps it between floors
    protected override string? MusicPath => Track;
    protected override void OnBack() => Transition.Go(this, "res://ui/DuelModes.tscn");

    /// The run you left, or a new one, saved from its start (2.6.5: a quit or a crash carries on from its floor and LP).
    public static void Start()
    {
        Session.Mode = GameMode.Gauntlet;
        Session.Run = Session.Profile.Gauntlet is { Over: false } left ? left : Session.Profile.Gauntlet = Gauntlet.Climb(Tournament.Roster, Session.Rng);
        Session.Match = Session.RunRecorded = false;
        Session.Save();
    }

    protected override void Build()
    {
        Demo.Ensure();
        if (Session.Run == null)
        {
            Session.Mode = GameMode.Gauntlet;
            Session.Run = Gauntlet.Climb(Tournament.Roster, new Rng(3));
            if (int.TryParse(Demo.Arg("floor", "0"), out var f)) for (int i = 0; i < Math.Min(f, 15); i++) Session.Run.Record(true, 8000 - 400 * (i + 1));
        }
        else if (Session.Run.Over) Start();   // NEW CLIMB
        run = Session.Run;
        ph = TouchInput.Phone;
        now = run.Index;
        was = seen.Run == run && seen.Index == now - 1 ? seen.Index : now;
        bool fresh = seen != (run, now);
        seen = (run, now);

        Rift(ph ? 0.6f : 0.67f, ph ? 0.55f : 0.61f);
        (z, left) = TowerFit();
        land = Tower(z, left, false, light: ph ? new Vector2(0.36f, 0.3f) : new Vector2(0.23f, 0.15f));
        var ground = new Control { Size = new Vector2(CrackX(0) + 20, H), MouseFilter = MouseFilterEnum.Stop, ClipContents = true };
        AddChild(ground);
        ground.GuiInput += Drag;
        pan = new Control { Name = "Pan", MouseFilter = MouseFilterEnum.Ignore };
        ground.AddChild(pan);
        low = run.Order.Length < 16 ? H * 0.12f - (HallFoot(run.Order.Length - 1) - HallH) * z : 0;   // a run of eight floors from before 3.0 ends there
        you = Beside(pan, YouAt(was), (ph ? 104 : 92) * z);
        int best = P.Stats.GetValueOrDefault(Gauntlet.Best);
        if (best > now && best <= run.Order.Length)
            Flag(pan, "YOUR BEST", new Vector2(Math.Min(left + (AxisX + WallTop + 150) * z, CrackX(H) - 8), (HallFoot(best - 1) - 78) * z), Sheet, Brown);
        head = ph && M + CH + 34 + Title.GetStringSize(Lang.Tr("GAUNTLET"), HorizontalAlignment.Left, -1, 44).X > left + (AxisX - HallHalf - 48) * z ? 104 : 0;
        MoveTo(Level(was));
        if (fresh && halls[now] is { } there && was == now) { there.QueueFree(); halls[now] = Hall(pan, run, now, now, z, left, 0.35); }   // a new run: the first curtains part
        NightView(DarkX);

        TopBack(this, "GAUNTLET");
        var page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        NextRival(page, best);
        if (was != now) Climb();
    }

    // ---------------------------------------------------------------- moving on the tower

    Vector2 YouAt(int i) => new(Math.Max(left + (AxisX - WallFoot - 38) * z, (ph ? 62 : 66) * z), (HallFoot(i) - 78) * z);
    /// The painting's top edge when floor `i` is in view.
    float Level(int i) => TowerLevel(i, z);

    void MoveTo(float y)
    {
        y0 = land.Show(low < 0 ? Math.Min(y, low) : y);
        pan.Position = new Vector2(0, y0);
        for (int i = 0; i < run.Order.Length; i++)
        {
            float foot = y0 + HallFoot(i) * z;
            bool near = foot > -80 * z && foot < H + 230 * z;
            if (near && halls[i] == null) halls[i] = Hall(pan, run, i, i == now && was != now ? now - 1 : now, z, left);   // while you are still below, the next one is closed
            if (halls[i] is not { } c) continue;
            if (c.Visible != near) c.Visible = near;
            if (head > 0 && near) c.Modulate = new Color(1, 1, 1, Math.Clamp((foot - HallH * z * 0.7f - head) / 50, 0, 1));
        }
        if (you.GetIndex() != pan.GetChildCount() - 1) pan.MoveChild(you, -1);
    }

    /// The floor just won: up to the next, whose curtains part as you arrive.
    void Climb()
    {
        var t = CreateTween();
        t.TweenInterval(0.45);
        t.TweenProperty(you, "position", YouAt(now), 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        float from = y0, to = Level(now);
        t.Parallel().TweenMethod(Callable.From<float>(v => { if (!dragging) MoveTo(v); }), from, to, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        t.TweenCallback(Callable.From(() =>
        {
            was = now;
            halls[now]?.QueueFree();
            halls[now] = Hall(pan, run, now, now, z, left, 0);
            pan.MoveChild(you, -1);
            Sfx("card_open");
        }));
    }
    void Sfx(string name)
    {
        var p = new AudioStreamPlayer { Bus = "Sound", VolumeDb = -4, Stream = GD.Load<AudioStream>($"res://assets/audio/se/{name}.wav") };
        AddChild(p); p.Play(); p.Finished += p.QueueFree;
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
            MoveTo(y0 + by);
            speed = Math.Clamp(Mathf.Lerp(speed, by * 60, 0.4f), -2400, 2400);   // carried on after you let go (_Process)
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (dragging) { speed *= MathF.Exp(-(float)delta * 8); return; }   // held still before letting go: no throw
        if (Math.Abs(speed) < 5) return;
        MoveTo(y0 + speed * (float)delta);
        speed *= MathF.Exp(-(float)delta * 4);
    }

    /// Up and down look a floor further; Enter is DUEL.
    public override void _UnhandledInput(InputEvent e)
    {
        int d = e.IsActionPressed("ui_up") ? 1 : e.IsActionPressed("ui_down") ? -1 : 0;
        if (d != 0)
        {
            glide?.Kill(); speed = 0;
            glide = CreateTween();
            glide.TweenMethod(Callable.From<float>(MoveTo), y0, y0 + d * FloorH * z, 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else if (e.IsActionPressed("ui_accept")) Duel();
        else base._UnhandledInput(e);
    }

    // ---------------------------------------------------------------- the night side

    float DarkX => NightMid;
    float DarkW => 2 * (W - DarkX) - (ph ? 2 * M : 100);
    void Duel() => Transition.Go(this, "res://ui/DuelSetup.tscn");

    void NextRival(Control host, int best)
    {
        var o = run.Order[now]; var d = Tournament.Get(o.Rival);
        int n = run.Order.Length;
        float cx = DarkX, w = DarkW, y = ph ? 18 : H * 0.055f;
        Mid(host, now == n - 1 ? "THE LAST RIVAL" : "NEXT RIVAL", Thin, ph ? 13 : 15, Mist, new Rect2(cx - w / 2, y, w, 24));
        y += ph ? 22 : 28;
        Fit(host, Lang.F("FLOOR {0} OF {1}", now + 1, n), Title, ph ? 34 : 38, 18, GoldLight, new Rect2(cx - w / 2, y, w, ph ? 46 : 54));
        y += ph ? 46 : 58;
        if (best > now) Fit(host, Lang.F("YOUR BEST  ·  FLOOR {0}", best), Thin, ph ? 12 : 14, 11, Mist, new Rect2(cx - w / 2, y, w, 22));
        else if (now > 0) Fit(host, "YOUR BEST CLIMB SO FAR", Thin, ph ? 12 : 14, 11, Mist, new Rect2(cx - w / 2, y, w, 22));

        float fd = ph ? Math.Min(124, w / 3.4f) : H * 0.155f, off = Math.Min(w / 4 + 10, fd * 0.78f + 20), half = 2 * off - 24;
        y = ph ? 122 : H * 0.172f;
        var me = UI.Cosmetics.Framed(Avatar, P.Frame, fd * 1.24f);
        me.Position = new Vector2(cx - off - fd * 0.62f, y - fd * 0.12f); host.AddChild(me);
        Face(host, new Vector2(cx + off, y + fd / 2), fd, o.Rival, true);
        Mid(host, "VS", Title, ph ? 30 : 34, Silver, new Rect2(cx - 60, y + fd / 2 - 30, 120, 60));
        y += fd + (ph ? 8 : 16);
        void Under(float x, string name, string line, Color c)
        {
            Fit(host, name, Title, ph ? 15 : 18, 12, Silver, new Rect2(x - half / 2, y, half, 28));
            Fit(host, line, ph ? BodyBold : Title, 14, 11, c, new Rect2(x - half / 2, y + (ph ? 27 : 31), half, 24));
        }
        Under(cx - off, NameOf(Tournament.You), Lang.F("YOUR LP  {0:N0}", run.Lp), GoldLight);
        Under(cx + off, d.Name, $"{Lang.Tr(o.Tier)}  ·  {Lang.Tr("LEVEL")} {o.Level}", Session.TierColor(o.Level));

        // what the run pays: at the top, for this floor, and if you lose it
        var rows = new List<(string What, string Pays, bool On)>();
        if (now < n - 1) rows.Add((Lang.Tr("REACH THE TOP"), PrizeText(run.Pays[n - 1]), false));
        rows.Add((Lang.F("BEAT {0}", Lang.Tr(d.Name)), PrizeText(run.Pays[now]), true));
        rows.Add((Lang.Tr("IF YOU LOSE"), now == 0 ? Lang.Tr("No prize yet") : PrizeText(run.Prize), false));
        float bh = ph ? CH : Math.Min(80, H * 0.067f), by = ph ? H - M + 6 - bh : H - bh - H * 0.05f, rh = ph ? 38 : 40, tw = Math.Min(w, ph ? 560 : 490), top = by - (ph ? 16 : 40) - rows.Count * rh - 12;
        Plate(host, new Rect2(cx - tw / 2, top - 12, tw, rows.Count * rh + 24), Box(new Color(0.03f, 0.035f, 0.08f, 0.86f), default, 0, 12));
        for (int i = 0; i < rows.Count; i++)
        {
            var (what, pays, on) = rows[i];
            var r = new Rect2(cx - tw / 2 + 8, top + i * rh, tw - 16, rh);
            if (on) Plate(host, r, Box(Sun with { A = 0.18f }, Sun, 1, 7));
            // a long name on a narrow screen: said without it
            if (on && BodyBold.GetStringSize(what, HorizontalAlignment.Left, -1, Z(11)).X > tw * 0.53f - 14) what = Lang.Tr("IF YOU WIN");
            Fit(host, what, ph ? BodyBold : Title, 13, 11, on ? GoldLight : Mist, new Rect2(r.Position + new Vector2(14, 0), new Vector2(tw * 0.53f - 14, rh))).HorizontalAlignment = HorizontalAlignment.Left;
            Fit(host, pays, BodyBold, 16, 12, on ? GoldLight : Silver, new Rect2(r.Position + new Vector2(tw * 0.54f, 0), new Vector2(tw * 0.46f - 30, rh))).HorizontalAlignment = HorizontalAlignment.Right;
        }
        float bw = ph ? tw : Math.Min(w, 300);
        Solid(host, new Rect2(cx - bw / 2, by, bw, bh), "DUEL", Duel, true, 0.42f);
    }
}
