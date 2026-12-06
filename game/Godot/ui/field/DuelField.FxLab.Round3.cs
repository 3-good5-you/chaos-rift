using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Round 3 Lab (`--r3lab`, game/round3lab.bat), its own lab. Round 2 of it (2026-11-22, after the user's picks):
/// 301 phase jump = B (arc fan) redone: opens only on RIGHT click of the phase circle, BATTLE / MAIN 2 / END top to
///     bottom, spaced clear of the circle. B1 pills, B2 round badges.
/// 302 who goes first = A (RPS showdown) redone as a screen BEFORE the field, split by a HORIZONTAL rift (the menu's
///     rift shader turned on its side: you in the light below, the rival in the dark above) with own hand art
///     (tools/rpsforge.py -> assets/rps). A1 tiles meet on the rift, A2 fanned like a hand of cards.
/// 303 winner picks = B (rift halves) on the same horizontal rift. B1 plain, B2 with big numerals.
/// 306 the whole thing: RPS -> pick -> the rift opens onto the field.
/// 401+ every Field Spell (38): its own scene over the WHOLE field (PoC rule, picked 2026-11-22), upright for its owner,
///     judged one by one (FsRecipes, FieldWorldShader). 301 / 305 are built into the game; 302 A1 / 303 B1 picked.
public partial class DuelField
{
    void Round3Rows(Action<string, string, (string, Func<Task>)[]> add)
    {
        const string G = "ROUND 3 · PICK ONE PER ROW (all clickable)";
        CityRows(add);   // 700+: worlds built in 3D to the references' detail (DuelField.FxLab.CityKit.cs)
        if (ArtBatch.Length > 0 || ArtAll) { WorldArtRows(add); return; }   // a Field Spell art batch under test: only its rows
        World3DRows(add);   // 501-502: Umi and Mountain as real 3D (DuelField.FxLab.World3D.cs); the 2D 401+ rows are parked until a direction is picked
        add(G, "306  Pre-duel flow, own sounds (A1 + B1 picked)", new (string, Func<Task>)[]
        {
            ("RPS → pick → into the field", () => PreDuel(0, 0, true)),
        });
    }

    // ---------------------------------------------------------------- shared

    static readonly Color R3Gold = new(0.98f, 0.8f, 0.42f), R3Ink = new(0.03f, 0.032f, 0.045f, 0.94f),
        R3Graphite = new(0.1f, 0.1f, 0.12f), R3Paper = new(0.97f, 0.955f, 0.92f), R3Lacquer = new(0.035f, 0.035f, 0.045f);

    /// Waits for a click (tcs) up to `idle` s; returns `auto` when nobody clicked.
    async Task<int> R3Choice(TaskCompletionSource<int> tcs, double idle, int auto)
    {
        if (!fxLab && !autoplay) return await tcs.Task;   // a real duel waits for the player; the lab picks by itself when left alone
        for (double s = 0; s < idle && !tcs.Task.IsCompleted; s += 0.1) await Wait(0.1);
        return tcs.Task.IsCompleted ? tcs.Task.Result : auto;
    }

    Label R3Text(Control parent, string s, int size, Color c, Vector2 at, Vector2 box, Font? f = null, int outline = 6)
    {
        var l = Put(parent, s, f ?? Impact, size, c, at, box, HorizontalAlignment.Center, outline);
        l.VerticalAlignment = VerticalAlignment.Center;
        return l;
    }

    void R3Note(string s) => R3Text(Tmp(new Control { Size = new Vector2(W, 60), MouseFilter = MouseFilterEnum.Ignore }), s, 22, new Color(1, 1, 1, 0.78f), new Vector2(0, 24), new Vector2(W, 30), Cond);

    void R3Tween(ShaderMaterial m, string key, float from, float to, double dur, Tween.TransitionType tr = Tween.TransitionType.Sine) =>
        CreateTween().TweenMethod(Callable.From<float>(k => m.SetShaderParameter(key, k)), from, to, dur).SetTrans(tr).SetEase(Tween.EaseType.InOut);

    // ---------------------------------------------------------------- 301 phase jump

    /// The lab starts in MAIN 1. Right click the phase circle: the phases you can jump to fan out on an arc to its left
    /// (top to bottom in order); left click a phase to jump, left click the circle = next phase. END passes back to MAIN 1.
    async Task PjDemo(int style)
    {
        string oldName = phaseName.Text, oldTurn = phaseTurn.Text;
        int cur = 2;
        bool open = false, busy = false;
        double idle = 0;
        var root = Tmp(new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        var cc = phaseCircle.Position + phaseCircle.Size / 2;
        var items = new List<Control>();
        R3Text(root, "Right click the phase circle to open the jump menu · left click the circle = next phase", 22, new Color(1, 1, 1, 0.75f), new Vector2(0, 24), new Vector2(W, 30), Cond);

        void SetCircle()
        {
            phaseName.Text = PhaseNames[cur]; phaseTurn.Text = "TURN 3";
            phaseCircle.Scale = new Vector2(1.1f, 1.1f);
            phaseCircle.CreateTween().TweenProperty(phaseCircle, "scale", Vector2.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }

        void Close()
        {
            open = false;
            foreach (var it in items)
            {
                var tw = it.CreateTween().SetParallel();
                tw.TweenProperty(it, "position", cc - it.Size / 2, 0.18).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
                tw.TweenProperty(it, "modulate:a", 0f, 0.15);
                tw.Chain().TweenCallback(Callable.From(it.QueueFree));
            }
            items.Clear();
        }

        async Task Jump(int to)
        {
            if (busy || to <= cur) return;
            busy = true; idle = 0;
            Close();
            for (int p = cur + 1; p < to; p++) { phaseName.Text = PhaseNames[p]; phaseName.Modulate = new Color(1, 1, 1, 0.45f); Sfx("SE_DUEL_SELECT"); await Wait(0.12); }
            phaseName.Modulate = Colors.White;
            cur = to; SetCircle();
            FieldTitle(PhaseNames[cur] + " PHASE", 0, cur == 3 ? FxEmber : RivalPanels.Gold, 110);
            if (cur == 5) { await Wait(1.1); cur = 2; SetCircle(); }
            busy = false;
        }

        void Open()
        {
            if (busy) return;
            if (open) { Close(); return; }
            open = true; idle = 0;
            Sfx("SE_DECK_WINDOW_OPEN");
            var next = Enumerable.Range(cur + 1, 5 - cur).ToList();   // BATTLE, MAIN 2, END (what is still ahead)
            int n = next.Count;
            for (int i = 0; i < n; i++)
            {
                int ph = next[i];
                float ang = Mathf.DegToRad(180 + ((n - 1) / 2f - i) * (style == 0 ? 31 : 36));   // > 180 = above the circle's middle
                string name = ph == 5 ? "END TURN" : PhaseNames[ph];
                var col = ph == 3 ? FxEmber : ph == 5 ? EmSilver : R3Gold;
                Control it;
                Vector2 home;
                if (style == 0)
                {
                    // B1: a pill whose right end sits on the arc, 190 px out (the circle is 75)
                    var s = new Vector2(176, 50);
                    var p = new Panel { Size = s, PivotOffset = s / 2, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
                    p.AddThemeStyleboxOverride("panel", EmBox(R3Ink, col, 25, 2, 0.5f, 12));
                    R3Text(p, name, 22, Colors.White, Vector2.Zero, s, Cond);
                    p.AddChild(new ColorRect { Position = new Vector2(18, s.Y / 2 - 4), Size = new Vector2(8, 8), Color = col, Rotation = Mathf.Pi / 4, PivotOffset = new Vector2(4, 4), MouseFilter = MouseFilterEnum.Ignore });
                    it = p;
                    home = cc + Vector2.FromAngle(ang) * 148 - new Vector2(s.X, s.Y / 2);
                }
                else
                {
                    // B2: a round badge on the arc (140 px out) with the full name to its left
                    var s = new Vector2(300, 68);
                    var c = new Control { Size = s, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand, PivotOffset = new Vector2(s.X - 34, 34) };
                    var b = new Panel { Position = new Vector2(s.X - 68, 0), Size = new Vector2(68, 68), MouseFilter = MouseFilterEnum.Ignore };
                    b.AddThemeStyleboxOverride("panel", EmBox(R3Ink, col, 34, 3, 0.55f, 14));
                    c.AddChild(b);
                    R3Text(b, ph == 3 ? "BP" : ph == 4 ? "M2" : "EP", 24, col, Vector2.Zero, b.Size);
                    Put(c, name, Cond, 24, Colors.White, new Vector2(0, 17), new Vector2(s.X - 84, 34), HorizontalAlignment.Right, 6);
                    it = c;
                    home = cc + Vector2.FromAngle(ang) * 140 - new Vector2(s.X - 34, 34);
                }
                it.MouseEntered += () => it.CreateTween().TweenProperty(it, "scale", new Vector2(1.06f, 1.06f), 0.1);
                it.MouseExited += () => it.CreateTween().TweenProperty(it, "scale", Vector2.One, 0.1);
                it.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _ = Jump(ph); };
                root.AddChild(it);
                it.Position = cc - it.Size / 2; it.Modulate = new Color(1, 1, 1, 0);
                var tw = it.CreateTween().SetParallel();
                tw.TweenProperty(it, "position", home, 0.26).SetDelay(i * 0.045).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                tw.TweenProperty(it, "modulate:a", 1f, 0.16).SetDelay(i * 0.045);
                items.Add(it);
            }
        }

        void OnCircle(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: true } mb) return;
            if (mb.ButtonIndex == MouseButton.Right) Open();
            else if (mb.ButtonIndex == MouseButton.Left && !open) _ = Jump(cur == 4 ? 5 : cur + 1);
        }

        phaseCircle.GuiInput += OnCircle;
        try
        {
            SetCircle();
            await Wait(1.0);
            Open();                  // the demo: the menu opens as if right clicked, END TURN is chosen
            await Wait(1.4);
            await Jump(5);
            for (idle = 0; idle < 14; idle += 0.1) await Wait(0.1);
        }
        finally
        {
            phaseCircle.GuiInput -= OnCircle;
            phaseName.Text = oldName; phaseTurn.Text = oldTurn;
        }
    }

    // ---------------------------------------------------------------- 302 / 303 / 306 the pre-duel screen

    static readonly string[] RpsNames = { "ROCK", "PAPER", "SCISSORS" };
    static readonly string[] RpsFiles = { "rock", "paper", "scissors" };
    static bool RpsBeats(int a, int b) => (a - b + 3) % 3 == 1;

    /// The pre-duel screen: the main menu's rift background turned on its side (light below = you, dark above = the
    /// rival). `Rift` is where the crack runs: 0.5 = the middle, higher = more light.
    sealed class PreScreen
    {
        public Control Root = null!;
        public ShaderMaterial Bg = null!;
        public float Rift = 0.5f;
    }

    PreScreen PreOpen()
    {
        var ps = new PreScreen();
        ps.Root = Tmp(new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop, ZIndex = 100 }, hud ?? (Node)this);   // a real duel: before the HUD exists
        var noise = new NoiseTexture2D { Width = 512, Height = 512, Seamless = true, Noise = new FastNoiseLite { Frequency = 0.01f } };
        ps.Bg = Shade(RiftMenu.BgCode, ("aspect", H / W), ("noise_tex", noise), ("top", 0.51f), ("bottom", 0.49f), ("draw", 0f));
        // the rect is H wide and W tall, turned a quarter left: its x runs up the screen, so the light side is below
        ps.Root.AddChild(new ColorRect { Size = new Vector2(H, W), Rotation = -Mathf.Pi / 2, Position = new Vector2(0, H), Material = ps.Bg, MouseFilter = MouseFilterEnum.Ignore });
        R3Tween(ps.Bg, "draw", 0, 1, 0.5, Tween.TransitionType.Cubic);   // the rift tears across as the screen opens
        Sfx("G_rps_open");
        ps.Root.Modulate = new Color(1, 1, 1, 0);
        ps.Root.CreateTween().TweenProperty(ps.Root, "modulate:a", 1f, 0.25);
        return ps;
    }

    void PreRift(PreScreen ps, float to, double dur = 0.35)
    {
        float from = ps.Rift; ps.Rift = to;
        CreateTween().TweenMethod(Callable.From<float>(k => { ps.Bg.SetShaderParameter("top", k + 0.01f); ps.Bg.SetShaderParameter("bottom", k - 0.01f); }), from, to, dur)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    float RiftY(PreScreen ps) => H * (1 - ps.Rift);

    void PreBurst(PreScreen ps)
    {
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(k => ps.Bg.SetShaderParameter("burst", k)), 0f, 1f, 0.08);
        tw.TweenMethod(Callable.From<float>(k => ps.Bg.SetShaderParameter("burst", k)), 1f, 0f, 0.5);
    }

    /// A sign tile: cream paper with a graphite edge (yours, in the light) or black lacquer with a silver edge (theirs).
    Panel RpsTile(Control parent, bool mine, Vector2 centre, int sign, Action? click)
    {
        var s = new Vector2(200, 250);
        var p = new Panel { Position = centre - s / 2, Size = s, PivotOffset = s / 2, MouseFilter = click == null ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", EmBox(mine ? R3Paper : R3Lacquer, mine ? R3Graphite : EmSilver * new Color(1, 1, 1, 0.7f), 22, 2, mine ? 0.25f : 0.6f, 22));
        var inner = new Panel { Position = new Vector2(8, 8), Size = s - new Vector2(16, 16), MouseFilter = MouseFilterEnum.Ignore };
        inner.AddThemeStyleboxOverride("panel", EmBox(Colors.Transparent, (mine ? R3Graphite : EmSilver) * new Color(1, 1, 1, 0.22f), 16, 1, 0, 0));
        p.AddChild(inner);
        parent.AddChild(p);
        RpsFace(p, mine, sign);
        if (click != null)
        {
            p.MouseDefaultCursorShape = CursorShape.PointingHand;
            p.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                var tw = p.CreateTween();
                tw.TweenProperty(p, "scale", new Vector2(0.92f, 0.92f), 0.06);
                tw.TweenProperty(p, "scale", Vector2.One, 0.2).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                Sfx("G_rps_pick");
                click();
            };
        }
        return p;
    }

    /// The tile's face: the hand sign and its name, or (sign -1) the sealed side: a silver diamond.
    void RpsFace(Panel p, bool mine, int sign)
    {
        foreach (var ch in p.GetChildren().Skip(1)) ((Node)ch).QueueFree();
        if (sign < 0)
        {
            var d = new Panel { Size = new Vector2(56, 56), Position = p.Size / 2 - new Vector2(28, 28), Rotation = Mathf.Pi / 4, PivotOffset = new Vector2(28, 28), MouseFilter = MouseFilterEnum.Ignore };
            d.AddThemeStyleboxOverride("panel", EmBox(Colors.Transparent, EmSilver * new Color(1, 1, 1, 0.55f), 4, 2, 0, 0));
            p.AddChild(d);
            var d2 = new Panel { Size = new Vector2(20, 20), Position = p.Size / 2 - new Vector2(10, 10), Rotation = Mathf.Pi / 4, PivotOffset = new Vector2(10, 10), MouseFilter = MouseFilterEnum.Ignore };
            d2.AddThemeStyleboxOverride("panel", EmBox(EmSilver * new Color(1, 1, 1, 0.7f), Colors.Transparent, 2, 0, 0, 0));
            p.AddChild(d2);
            return;
        }
        p.AddChild(new TextureRect
        {
            Texture = Tex($"res://assets/rps/{RpsFiles[sign]}_{(mine ? "ink" : "chrome")}.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new Vector2(20, 16), Size = new Vector2(160, 160),
            MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        });
        Put(p, RpsNames[sign], RiftMenu.Title, 20, mine ? R3Graphite : EmSilver, new Vector2(0, 190), new Vector2(p.Size.X, 30), HorizontalAlignment.Center);
    }

    Label PreWord(PreScreen ps, string s, bool light, float y, int size = 56)
    {
        var l = Put(ps.Root, s, RiftMenu.Title, size, light ? R3Graphite : EmSilver, new Vector2(0, y), new Vector2(W, size + 20), HorizontalAlignment.Center);
        l.VerticalAlignment = VerticalAlignment.Center;
        FadeIn(l, 0.25f, new Vector2(0, light ? 16 : -16));
        return l;
    }

    /// Rock-paper-scissors on the horizontal rift. style 0 = rows of tiles, 1 = fanned like a hand of cards.
    /// Returns true when you won the call.
    async Task<bool> PreRps(PreScreen ps, int style)
    {
        var rng = new Random();
        Put(ps.Root, "RIVAL", RiftMenu.Title, 26, EmSilver * new Color(1, 1, 1, 0.7f), new Vector2(48, 36), new Vector2(400, 34));
        Put(ps.Root, "YOU", RiftMenu.Title, 26, R3Graphite * new Color(1, 1, 1, 0.8f), new Vector2(48, H - 70), new Vector2(400, 34));
        for (int round = 0; round < 5; round++)
        {
            var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
            ps.Root.AddChild(layer);
            var title = Put(layer, "ROCK · PAPER · SCISSORS", RiftMenu.Title, 30, EmSilver * new Color(1, 1, 1, 0.8f), new Vector2(0, H / 2 - 64), new Vector2(W, 40), HorizontalAlignment.Center);
            var tcs = new TaskCompletionSource<int>();
            var mine = new List<Panel>(); var theirs = new List<Panel>();
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                float off = i - 1;
                Vector2 me = style == 0 ? new Vector2(W / 2 + off * 250, H * 0.77f) : new Vector2(W / 2 + off * 175, H * 0.8f + Mathf.Abs(off) * 22);
                Vector2 them = style == 0 ? new Vector2(W / 2 + off * 250, H * 0.23f) : new Vector2(W / 2 + off * 175, H * 0.2f - Mathf.Abs(off) * 22);
                var t = RpsTile(layer, true, me, k, () => tcs.TrySetResult(k));
                var b = RpsTile(layer, false, them, -1, null);
                if (style == 1) { t.Rotation = off * 0.16f; b.Rotation = -off * 0.16f; }
                // hover: the tile rises toward the rift (and a fanned one straightens)
                float rest = t.Position.Y, restRot = t.Rotation;
                t.MouseEntered += () => { if (t.MouseFilter == MouseFilterEnum.Stop) { Sfx("G_rps_hover"); var tw = t.CreateTween().SetParallel(); tw.TweenProperty(t, "position:y", rest - 30, 0.14); tw.TweenProperty(t, "rotation", restRot * 0.3f, 0.14); } };
                t.MouseExited += () => { if (t.MouseFilter == MouseFilterEnum.Stop) { var tw = t.CreateTween().SetParallel(); tw.TweenProperty(t, "position:y", rest, 0.14); tw.TweenProperty(t, "rotation", restRot, 0.14); } };
                foreach (var (p, n) in new[] { (t, i), (b, i) }) { p.Modulate = new Color(1, 1, 1, 0); p.CreateTween().TweenProperty(p, "modulate:a", 1f, 0.2).SetDelay(0.05 * n); }
                mine.Add(t); theirs.Add(b);
            }
            int you = await R3Choice(tcs, 12, rng.Next(3));
            foreach (var p in mine) p.MouseFilter = MouseFilterEnum.Ignore;
            // LAN: both sides send their sign and wait for the other's
            if (Lan.On) { Lan.Link!.Send(new LanLink.Msg { T = "rps", P = you, Turn = round }); title.Text = Lang.Tr("RIVAL IS CHOOSING"); }
            int them2 = Lan.On ? Math.Clamp((await CallHear("rps")).P, 0, 2) : rng.Next(3);
            title.CreateTween().TweenProperty(title, "modulate:a", 0f, 0.15);
            for (int i = 0; i < 3; i++)
            {
                if (i != you) mine[i].CreateTween().TweenProperty(mine[i], "modulate:a", 0f, 0.2);
                if (i != them2) theirs[i].CreateTween().TweenProperty(theirs[i], "modulate:a", 0f, 0.2);
            }
            // both picks meet on the rift: yours rises from the light, theirs comes down from the dark
            var a = mine[you]; var r = theirs[them2];
            float ry = RiftY(ps);
            Sfx("G_rps_rise");
            var ta = a.CreateTween().SetParallel();
            ta.TweenProperty(a, "position", new Vector2(W / 2 - 100, ry + 14), 0.36).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            ta.TweenProperty(a, "rotation", 0f, 0.36);
            var tr = r.CreateTween().SetParallel();
            tr.TweenProperty(r, "position", new Vector2(W / 2 - 100, ry - 264), 0.36).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tr.TweenProperty(r, "rotation", 0f, 0.36);
            await Wait(0.45);
            var flip = r.CreateTween();
            flip.TweenProperty(r, "scale:x", 0f, 0.12);
            flip.TweenCallback(Callable.From(() => { RpsFace(r, false, them2); Sfx("G_rps_flip"); }));
            flip.TweenProperty(r, "scale:x", 1f, 0.12);
            await Wait(0.4);
            PreBurst(ps); Sfx("G_rps_clash");
            await Wait(0.25);
            if (you == them2)
            {
                var w = PreWord(ps, "DRAW · AGAIN", false, ry - 360, 44);
                Sfx("G_rps_draw");
                await Wait(1.3);
                w.QueueFree(); layer.QueueFree();
                continue;
            }
            bool win = RpsBeats(you, them2);
            // the winner's side floods past the middle, the losing sign falls back into its half and fades
            PreRift(ps, win ? 0.62f : 0.38f, 0.5);
            var lose = win ? r : a;
            var tl = lose.CreateTween().SetParallel();
            tl.TweenProperty(lose, "position:y", lose.Position.Y + (win ? -140 : 140), 0.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tl.TweenProperty(lose, "rotation", win ? -0.2f : 0.2f, 0.5);
            tl.TweenProperty(lose, "modulate:a", 0f, 0.5);
            var winT = win ? a : r;
            var tw2 = winT.CreateTween().SetParallel();
            tw2.TweenProperty(winT, "scale", new Vector2(1.08f, 1.08f), 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw2.TweenProperty(winT, "position:y", win ? RiftY(ps) + 60 : RiftY(ps) - 310, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            Sfx(win ? "G_rps_win" : "G_rps_lose");
            var word = PreWord(ps, win ? "YOU WIN THE CALL" : "RIVAL WINS THE CALL", win, win ? H * 0.75f + 60 : H * 0.12f, 52);
            await Wait(1.7);
            var fade = layer.CreateTween().SetParallel();
            fade.TweenProperty(layer, "modulate:a", 0f, 0.3);
            fade.TweenProperty(word, "modulate:a", 0f, 0.3);
            await Wait(0.35);
            layer.QueueFree(); word.QueueFree();
            return win;
        }
        return !Lan.On || Lan.First == Lan.Seat;   // five draws: you (LAN: the host's coin)
    }

    /// You won: choose FIRST (the light, below) or SECOND (the dark, above). Hovering a half pushes the rift away from
    /// it; clicking floods the screen with the chosen side. style 1 adds big ghost numerals and one-line meanings.
    async Task<bool> PrePick(PreScreen ps, int style)
    {
        var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop };
        ps.Root.AddChild(layer);
        PreRift(ps, 0.5f, 0.3);
        Put(layer, "YOU WON THE CALL · CHOOSE", RiftMenu.Title, 24, EmSilver * new Color(1, 1, 1, 0.6f), new Vector2(0, 40), new Vector2(W, 34), HorizontalAlignment.Center);
        Label? n1 = null, n2 = null;
        if (style == 1)
        {
            n2 = Put(layer, "2", RiftMenu.Title, 300, EmSilver * new Color(1, 1, 1, 0.14f), new Vector2(W / 2 - 720, 0), new Vector2(300, H / 2), HorizontalAlignment.Center);
            n1 = Put(layer, "1", RiftMenu.Title, 300, R3Graphite * new Color(1, 1, 1, 0.14f), new Vector2(W / 2 - 720, H / 2), new Vector2(300, H / 2), HorizontalAlignment.Center);
            n1.VerticalAlignment = n2.VerticalAlignment = VerticalAlignment.Center;
        }
        var second = Put(layer, "GO SECOND", RiftMenu.Title, 66, EmSilver, new Vector2(0, H * 0.25f - 50), new Vector2(W, 90), HorizontalAlignment.Center);
        var first = Put(layer, "GO FIRST", RiftMenu.Title, 66, R3Graphite, new Vector2(0, H * 0.75f - 50), new Vector2(W, 90), HorizontalAlignment.Center);
        if (style == 1)
        {
            Put(layer, "you answer the opening move", RiftMenu.Body, 24, EmSilver * new Color(1, 1, 1, 0.6f), new Vector2(0, H * 0.25f + 40), new Vector2(W, 34), HorizontalAlignment.Center);
            Put(layer, "you open the duel", RiftMenu.Body, 24, R3Graphite * new Color(1, 1, 1, 0.7f), new Vector2(0, H * 0.75f + 40), new Vector2(W, 34), HorizontalAlignment.Center);
        }
        foreach (var l in new[] { first, second }) { l.VerticalAlignment = VerticalAlignment.Center; l.PivotOffset = new Vector2(W / 2, 45); FadeIn(l, 0.25f); }
        int hover = -1;
        var tcs = new TaskCompletionSource<int>();
        layer.MouseDefaultCursorShape = CursorShape.PointingHand;
        layer.GuiInput += e =>
        {
            if (tcs.Task.IsCompleted) return;
            if (e is InputEventMouseMotion mm)
            {
                int h = mm.Position.Y > H / 2 ? 0 : 1;
                if (h == hover) return;
                hover = h;
                PreRift(ps, h == 0 ? 0.6f : 0.4f, 0.3);
                (h == 0 ? first : second).CreateTween().TweenProperty(h == 0 ? first : second, "scale", new Vector2(1.08f, 1.08f), 0.2);
                (h == 0 ? second : first).CreateTween().TweenProperty(h == 0 ? second : first, "scale", Vector2.One, 0.2);
                Sfx("G_rps_lean");
            }
            else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) tcs.TrySetResult(mb.Position.Y > H / 2 ? 0 : 1);
        };
        int pick = await R3Choice(tcs, 12, 0);
        if (Lan.On) Lan.Link!.Send(new LanLink.Msg { T = "first", First = pick == 0 ? Lan.Seat : 1 - Lan.Seat });
        layer.MouseFilter = MouseFilterEnum.Ignore;
        Sfx("G_rps_choose");
        PreBurst(ps);
        // the chosen side floods the screen; the other word goes with its half
        PreRift(ps, pick == 0 ? 1.15f : -0.15f, 0.55);
        var gone = pick == 0 ? second : first;
        gone.CreateTween().TweenProperty(gone, "modulate:a", 0f, 0.3);
        if (n1 != null) { n1.CreateTween().TweenProperty(n1, "modulate:a", 0f, 0.3); n2!.CreateTween().TweenProperty(n2, "modulate:a", 0f, 0.3); }
        var keep = pick == 0 ? first : second;
        keep.CreateTween().TweenProperty(keep, "position:y", H / 2 - 45, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        keep.Text = pick == 0 ? "YOU GO FIRST" : "YOU GO SECOND";
        await Wait(1.6);
        layer.QueueFree();
        return pick == 0;
    }

    /// The rival won the call: their choice is written in the dark half.
    async Task<bool> PreRivalPicks(PreScreen ps)
    {
        PreRift(ps, 0.5f, 0.3);
        var w = PreWord(ps, "RIVAL IS CHOOSING", false, H * 0.25f - 40, 40);
        var heard = Lan.On ? CallHear("first") : null;   // LAN: the opponent's choice
        for (int i = 0; i < 6 || heard is { IsCompleted: false }; i++) { w.Text = Lang.Tr("RIVAL IS CHOOSING") + new string('.', i % 3 + 1); await Wait(0.25); }
        bool rivalFirst = heard != null ? (await heard).First != Lan.Seat : new Random().Next(2) == 0;
        w.Text = rivalFirst ? "RIVAL GOES FIRST" : "RIVAL GOES SECOND";
        w.AddThemeFontSizeOverride("font_size", 60);
        var y = PreWord(ps, rivalFirst ? "you go second" : "you go first", true, H * 0.75f - 30, 36);
        Sfx("G_rps_choose");
        await Wait(0.9);
        // like your own pick (2026-12-04): the side you play floods the screen, white when you open, dark when they do
        PreBurst(ps);
        PreRift(ps, rivalFirst ? -0.15f : 1.15f, 0.55);
        var (keep, gone) = rivalFirst ? (w, y) : (y, w);
        gone.CreateTween().TweenProperty(gone, "modulate:a", 0f, 0.3);
        if (!rivalFirst) keep.Text = "YOU GO FIRST";
        keep.AddThemeFontSizeOverride("font_size", 60);
        keep.CreateTween().TweenProperty(keep, "position:y", H / 2 - keep.Size.Y / 2, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        await Wait(1.6);
        w.QueueFree(); y.QueueFree();
        return !rivalFirst;
    }

    /// Off to the duel: the rift flares, a white flash, the field shows through, DUEL START.
    async Task PreEnter(PreScreen ps)
    {
        // a pick already flooded the screen with its side: it stays (playtest 2026-12-04: it snapped back to two halves)
        if (ps.Rift is > 0 and < 1) { PreRift(ps, 0.5f, 0.35); await Wait(0.4); }
        PreBurst(ps);
        Sfx("G_rps_enter");
        var white = new ColorRect { Size = new Vector2(W, H), Color = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore };
        ps.Root.AddChild(white);
        var tw = CreateTween();
        tw.TweenProperty(white, "color:a", 0.85f, 0.18);
        tw.TweenCallback(Callable.From(() => { foreach (var c in ps.Root.GetChildren().OfType<Control>().Where(c => c != white)) c.Visible = false; ps.Root.MouseFilter = MouseFilterEnum.Ignore; }));
        tw.TweenProperty(white, "color:a", 0f, 0.5);
        await Wait(0.45);
        FieldTitle("DUEL START", 0, RivalPanels.Gold, 120);
        await Wait(1.6);
    }

    /// Real duels and LAN duels (the lab's picks A1 + B1): rock-paper-scissors, the winner picks FIRST / SECOND, then Build
    /// deals the table with that order and PreEnter opens the rift onto it (from the end of Build).
    PreScreen? preEnter;
    async Task CallFirst()
    {
        var ps = PreOpen();
        await Wait(0.5);
        try { Session.YouFirst = await PreRps(ps, 0) ? await PrePick(ps, 0) : await PreRivalPicks(ps); }
        catch (CallLost) { Session.YouFirst = Lan.First == Lan.Seat; }   // the link dropped: the duel opens and reports it
        if (Lan.On) Lan.First = Session.YouFirst ? Lan.Seat : 1 - Lan.Seat;   // Lan.Setup deals with this order
        if (autoplay) GD.Print($"rps: seat {Lan.Seat} goes {(Session.YouFirst ? "first" : "second")}");
        preEnter = ps;
        Build();
    }

    /// LAN: the opponent's next `t` message during the call ("rps" their sign, "first" the seat that goes first). The
    /// host's "setup" coin (Lan.First) only breaks five draws in a row. The duel reads the link after Build.
    sealed class CallLost : Exception { }
    static async Task<LanLink.Msg> CallHear(string t)
    {
        while (true)
        {
            var m = await Lan.Link!.Read();
            // 2026-12-05 playtest: a surrender during the call was skipped here and this side waited forever; the field
            // opens and LanWatch ends it as a surrender (the reader thread set TheySurrendered).
            if (m == null || m.T is "bye" or "surrender") throw new CallLost();
            if (m.T == t) return m;
        }
    }

    async Task EnterField(PreScreen ps) { await PreEnter(ps); ps.Root.QueueFree(); }

    /// rps: -1 skip, else the RPS style. pick: -1 skip, else the picker style. enter: finish into the field.
    async Task PreDuel(int rps, int pick, bool enter)
    {
        var ps = PreOpen();
        await Wait(0.5);
        bool won = rps < 0 || await PreRps(ps, rps);
        if (pick >= 0) { if (won) await PrePick(ps, pick); else await PreRivalPicks(ps); }
        if (enter) await PreEnter(ps);
        else await Wait(0.4);
    }

    // ---------------------------------------------------------------- 304 / 305 Field Spells

    /// A Field Spell's world over the WHOLE field (PoC rule: one Field Spell on the field), upright for its owner.
    /// Drawn here, never the card stretched: 11 scene kinds (FsRecipe), each card with its own colours (sky0 zenith,
    /// sky1 horizon, g0 / g1 ground far / near, acc light) and features (opt). Dark wells under every zone keep the
    /// slots readable. `t` reveals it from the Field Zone (a tide).
    const string FieldWorldShader = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
uniform float t = 0.0;
uniform float fade = 1.0;
uniform float kind = 0.0;
uniform vec3 sky0 : source_color = vec3(0.1, 0.2, 0.5);
uniform vec3 sky1 : source_color = vec3(0.7, 0.8, 0.9);
uniform vec3 g0 : source_color = vec3(0.2, 0.3, 0.2);
uniform vec3 g1 : source_color = vec3(0.1, 0.2, 0.1);
uniform vec3 acc : source_color = vec3(1.0, 0.9, 0.7);
uniform vec4 opt = vec4(0.0);
uniform float seed = 0.0;
uniform float mirror = 0.0;
uniform float zoom = 1.0;
uniform vec2 org = vec2(0.0);
uniform vec4 rim : source_color = vec4(1.0, 0.8, 0.4, 1.0);
uniform float aspect = 1.5;
uniform float strength = 0.97;
uniform vec2 zones[28];
uniform int zone_count = 0;
varying vec3 wp;
float hh(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
  return mix(mix(hh(i), hh(i + vec2(1, 0)), f.x), mix(hh(i + vec2(0, 1)), hh(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 5; i++) { v += a * vn(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p; a *= 0.5; } return v; }
float range_h(float x, float s) { float h = 0.0, a = 0.5, f = 1.0; for (int i = 0; i < 5; i++) { float n = 1.0 - abs(vn(vec2(x * f + s, s * 3.1)) * 2.0 - 1.0); h += a * n * n; f *= 2.15; a *= 0.48; } return h; }
float rbox(vec2 p, vec2 b, float r) { vec2 q = abs(p) - b + r; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r; }
float ridges(vec2 p) { return pow(1.0 - abs(fbm(p) * 2.0 - 1.0), 14.0); }
vec3 hue(float h) { return clamp(abs(fract(h + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0); }
float cells(vec2 p) {   // distance to the nearest cell edge (cracks)
  vec2 i = floor(p), f = fract(p); float d1 = 8.0, d2 = 8.0;
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
    vec2 g = vec2(float(x), float(y)); vec2 o = vec2(hh(i + g), hh(i + g + 7.3));
    float d = length(g + o - f); if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d; }
  return d2 - d1;
}
vec3 clouds(vec3 sky, float x, float v, float top, float tm, vec3 lit, vec3 shade) {
  float c = fbm(vec2(x * 1.3 + tm * 0.012 + seed, v * 7.0 - 3.0)) + fbm(vec2(x * 3.5 - tm * 0.02, v * 14.0)) * 0.35;
  float m = smoothstep(0.62, 0.8, c) * smoothstep(top + 0.02, top - 0.12, v);
  float s = smoothstep(0.62, 0.95, fbm(vec2(x * 1.3 + tm * 0.012 + seed, v * 7.0 - 3.04)));
  return mix(sky, mix(shade, lit, s), m);
}
vec3 skyc(float x, float v, float h0, float tm, float cl) {
  vec3 c = mix(sky0, sky1, pow(clamp(v / h0, 0.0, 1.0), 1.3));
  return cl > 0.0 ? clouds(c, x, v, h0 - 0.02, tm, mix(sky1, vec3(1.0), 0.6), mix(sky0, sky1, 0.4) * 0.8) : c;
}
vec3 sun(vec3 col, float x, float v, vec2 at, vec3 c, float size) {
  vec2 d = vec2(x - at.x, (v - at.y) * 3.0); float r = length(d);
  return col + c * smoothstep(size, size * 0.8, r) * 1.2 + c * exp(-r / (size * 4.0)) * 0.35 + c * exp(-abs(d.y) * 40.0) * exp(-abs(d.x) * 1.5) * 0.2;
}
float rays(float x, float v, vec2 at, float tm) {
  vec2 d = vec2(x - at.x, (v - at.y) * 3.0); float a = atan(d.y, d.x);
  return vn(vec2(a * 9.0, tm * 0.15)) * vn(vec2(a * 23.0 + 4.0, -tm * 0.1)) * exp(-length(d) * 0.9) * smoothstep(-0.05, 0.3, d.y);
}
// a far-to-near perspective depth for ground below the horizon h0
float depth(float v, float h0) { return 0.09 / (max(v - h0, 0.0) + 0.015); }

// 0 SEA: opt.x rocks, opt.y sunken columns, opt.z storm swell, opt.w sun x
vec3 k_sea(float x, float v, float tm) {
  float h0 = 0.27; vec2 sp = vec2(opt.w, h0 - 0.06);
  vec3 col;
  if (v < h0) { col = skyc(x, v, h0, tm, 1.0); col = sun(col, x, v, sp, acc, 0.07); }
  else {
    float dz = v - h0, z = depth(v, h0), wx = x * z;
    float amp = 1.0 + opt.z * 1.5;
    float sw = sin(z * 2.2 / amp - tm * (1.1 + opt.z) + fbm(vec2(wx * 0.4, z * 0.3)) * 4.0);
    float w = fbm(vec2(wx * 0.5, z * 0.7 - tm * 0.22)) * 0.6 + (sw * 0.5 + 0.5) * 0.4;
    col = mix(g0, g1, smoothstep(0.25, 0.75, w));
    float crest = smoothstep(0.82 - opt.z * 0.15, 0.97, sw) * smoothstep(0.45, 0.65, fbm(vec2(wx * 1.2, z * 1.5 - tm * 0.3)));
    col = mix(col, vec3(0.85, 0.9, 0.92), crest * (0.6 + opt.z * 0.3) * smoothstep(0.02, 0.4, dz));
    float path = exp(-abs(x - sp.x) * (1.4 + 5.0 * dz));
    col += acc * (step(0.78, vn(vec2(wx * 4.0, z * 6.0 - tm * 1.8))) * path + path * 0.15 * (1.0 - dz));
    col = mix(col, sky1, exp(-dz * 35.0) * 0.55);
  }
  if (opt.x > 0.5) for (int i = 0; i < 3; i++) {
    float cx = i == 0 ? -0.55 : i == 1 ? -0.15 : 0.6, w = i == 0 ? 0.24 : i == 1 ? 0.1 : 0.09;
    float ht = i == 0 ? 0.2 : i == 1 ? 0.1 : 0.07, base = h0 + (i == 0 ? 0.06 : 0.025);
    float prof = smoothstep(w, w * 0.2, abs(x - cx)) * (0.7 + 0.3 * range_h(x * 5.0, float(i) * 7.0 + seed));
    float top = base - ht * prof;
    if (v > top && v < base && prof > 0.03) {
      float lit = smoothstep(-0.02, 0.1, x - cx + (v - top) * 0.2);
      col = mix(vec3(0.03, 0.035, 0.05), mix(g1, vec3(0.45, 0.36, 0.3), 0.7), lit * 0.75) * (0.6 + 0.6 * fbm(vec2(x * 18.0, v * 60.0)));
      col += acc * smoothstep(0.01, 0.0, v - top) * lit * 0.5;
    }
    col += vec3(0.85, 0.9, 0.92) * exp(-abs(v - base) * 90.0) * smoothstep(w * 1.15, w * 0.3, abs(x - cx)) * (0.5 + 0.5 * sin(tm * 2.0 + x * 30.0)) * 0.45;
  }
  if (opt.y > 0.5) for (int i = 0; i < 7; i++) {   // drowned colonnade standing out of the water
    float fi = float(i), cx = -0.68 + fi * 0.22, base = h0 + 0.12 + 0.05 * sin(fi * 2.0);
    float ht = 0.1 + hh(vec2(fi, seed)) * 0.12;
    float w = 0.022 * (1.0 + (base - h0) * 3.0);
    if (abs(x - cx) < w && v > base - ht && v < base) col = mix(g1 * 1.5, vec3(0.75, 0.8, 0.78), 0.55) * (0.55 + 0.6 * smoothstep(-w, w, x - cx)) * (0.8 + 0.3 * vn(vec2(x * 80.0, v * 20.0)));
    if (abs(x - cx) < w * 1.6 && abs(v - (base - ht)) < 0.008) col = mix(g1, vec3(0.8), 0.5);
  }
  return col;
}

// 1 DARK: opt.x eyes, opt.y spires, opt.z lightning, opt.w 1 rainbow ribbons / 2 ghost wisps
vec3 k_dark(float x, float v, float tm) {
  vec2 p = vec2(x, v * 1.4) + seed;
  vec2 q = vec2(fbm(p * 1.1 + tm * 0.03), fbm(p * 1.1 + vec2(5.2, 1.3) - tm * 0.03));
  float f = fbm(p * 1.6 + 2.6 * q);
  vec3 col = mix(sky0, sky1, f * f * 1.8);
  col += acc * ridges(p * 2.4 + q * 3.0) * 0.5;
  if (opt.w > 0.5 && opt.w < 1.5) { float rb = smoothstep(0.4, 0.0, abs(fbm(vec2(x * 0.7 + tm * 0.02, v * 2.0)) - 0.5 + (v - 0.3) * 0.4)); col += hue(x * 0.25 + v + tm * 0.03) * rb * 0.35; }
  if (opt.w > 1.5) for (int i = 0; i < 4; i++) {
    float fi = float(i), cx = -0.6 + fi * 0.42 + sin(tm * 0.3 + fi) * 0.08, cy = 0.35 + 0.1 * sin(tm * 0.4 + fi * 2.0);
    vec2 d = vec2(x - cx + sin(v * 18.0 + tm * 2.0 + fi) * 0.02, (v - cy) * 0.6);
    col += mix(acc, vec3(1.0), 0.4) * exp(-length(d * vec2(14.0, 6.0))) * 0.5 * smoothstep(cy + 0.2, cy - 0.05, v);
  }
  if (opt.z > 0.5) {
    float slot = floor(tm / 2.3), ph = fract(tm / 2.3);
    float flash = step(0.55, hh(vec2(slot, 3.0 + seed))) * exp(-ph * 14.0) * step(0.02, ph);
    float bx = (hh(vec2(slot, 7.0)) - 0.5) * 1.4;
    float bolt = x - bx - (fbm(vec2(v * 9.0, slot)) - 0.5) * 0.35 - (vn(vec2(v * 40.0, slot)) - 0.5) * 0.05;
    col += mix(acc, vec3(1.0), 0.5) * (exp(-abs(bolt) * 220.0) * step(v, 0.6) * 1.6 + 0.3) * flash;
  }
  if (opt.x > 0.5) {
    vec2 c = vec2(x * 3.2, v * 6.0); vec2 cell = floor(c), fr = fract(c) - 0.5;
    float r = hh(cell + 17.0 + seed);
    if (r > 0.82 && v < 0.56) {
      float open = smoothstep(0.2, 0.6, sin(tm * 0.9 + r * 40.0));
      for (int s = -1; s <= 1; s += 2) {
        vec2 e = (fr - vec2(float(s) * 0.17, 0.0)) * vec2(1.0, 2.6 / max(open, 0.05));
        float d = length(e);
        col += acc * smoothstep(0.1, 0.03, d) * open * 1.1 + acc * exp(-d * 9.0) * open * 0.2;
        col *= 1.0 - smoothstep(0.035, 0.0, abs(e.x)) * smoothstep(0.08, 0.0, d) * open * 0.8;
      }
    }
  }
  float ground = 0.76;
  if (opt.y > 0.5) for (int i = 0; i < 7; i++) {
    float fi = float(i);
    float cx = -0.72 + fi * 0.24 + (hh(vec2(fi, 1.0 + seed)) - 0.5) * 0.1, ht = 0.18 + hh(vec2(fi, 2.0 + seed)) * 0.22;
    float k = clamp((ground - v) / ht, 0.0, 1.0);
    float bend = (hh(vec2(fi, 3.0 + seed)) - 0.5) * 0.4 * k * k;
    float d = abs(x - cx - bend) - (0.05 * (1.0 - k) + 0.003);
    if (v < ground && k < 1.0 && d < 0.0) col = g1 + acc * smoothstep(-0.01, 0.0, d) * 0.5;
  }
  if (v > ground) {
    col = g1;
    col += acc * ridges(vec2(x * 3.0, v * 10.0) + seed) * (0.6 + 0.4 * sin(tm * 1.7 + x * 3.0)) + g0 * exp(-(v - ground) * 25.0) * 0.6;
  }
  col += g0 * fbm(vec2(x * 3.0 - tm * 0.05, v * 6.0)) * smoothstep(0.6, 1.0, v) * 0.4;
  return col;
}

// 2 MOUNTAINS: opt.x snow, opt.y lake, opt.z cloud sea, opt.w 1 wind streaks / 2 glowing ley lines (acc)
vec3 k_mountain_scene(float x, float v, float tm) {
  vec3 col = skyc(x, v, 0.4, tm, 1.0);
  col = sun(col, x, v, vec2(0.6, 0.1), acc, 0.04);
  for (int i = 0; i < 4; i++) {
    float fi = float(i);
    float sc = 1.6 + fi * 0.7, amp = 0.3 - fi * 0.05, base = 0.42 + fi * 0.12;
    float rh = pow(range_h(x * sc, fi * 11.0 + 2.0 + seed), 1.6) * 1.2;
    float top = base - amp * rh;
    vec3 tint = mix(mix(sky1, g0, 0.55), g1, fi / 3.0);
    if (v > top) {
      float slope = range_h(x * sc + 0.015, fi * 11.0 + 2.0 + seed) - range_h(x * sc - 0.015, fi * 11.0 + 2.0 + seed);
      float lit = clamp(0.8 + slope * 6.0, 0.45, 1.25);
      float rock = fbm(vec2(x * 9.0 + v * 4.0, v * 11.0 + fi * 5.0));
      vec3 c = tint * lit * (0.62 + 0.6 * rock) * mix(1.12, 0.72, smoothstep(0.0, 0.22, v - top));
      if (i < 2 && opt.x > 0.5) c = mix(c, vec3(0.88, 0.9, 0.95) * (0.5 + 0.45 * lit), smoothstep(0.012, 0.0, v - top - 0.025 * rh) * smoothstep(0.6, 0.85, rh) * smoothstep(0.35, 0.6, rock));
      if (opt.w > 1.5) c += acc * ridges(vec2(x * 5.0 + fi, v * 7.0) + seed) * (0.6 + 0.4 * sin(tm * 1.2 + x * 4.0)) * 0.8;
      c += acc * smoothstep(0.004, 0.0, v - top) * clamp(slope * 30.0, 0.0, 1.0) * 0.4;
      col = c;
    }
    if (i == 1 && opt.z > 0.5) {
      float cs = fbm(vec2(x * 2.2 + tm * 0.02, v * 8.0)) + 0.2 * fbm(vec2(x * 7.0 - tm * 0.03, v * 20.0));
      col = mix(col, mix(sky1, vec3(1.0), 0.5), smoothstep(0.52, 0.7, cs) * smoothstep(0.06, 0.0, abs(v - (base + 0.1))) * 0.85);
    }
  }
  if (opt.w > 0.5 && opt.w < 1.5) {   // wind: long streaks racing across
    float s = smoothstep(0.75, 1.0, vn(vec2(x * 1.5 - tm * 0.9, v * 60.0))) * smoothstep(0.85, 0.2, v);
    col = mix(col, vec3(1.0), s * 0.5);
  }
  return col;
}
vec3 k_mountain(float x, float v, float tm) {
  float lake = 0.86;
  if (opt.y < 0.5 || v < lake) return k_mountain_scene(x, v, tm);
  float rv = lake - (v - lake) * 1.6 + (vn(vec2(x * 30.0, v * 80.0 - tm * 0.8)) - 0.5) * 0.012;
  return k_mountain_scene(x, rv, tm) * mix(g1, vec3(0.6), 0.6) + vec3(0.9) * exp(-(v - lake) * 120.0) * 0.12;
}

// 3 PLAINS: opt.x flowers, opt.y volcano on the horizon, opt.z tree clumps, opt.w sun rays
vec3 k_plains(float x, float v, float tm) {
  float h0 = 0.34; vec2 sp = vec2(-0.45, 0.06);
  vec3 col = skyc(x, v, h0, tm, 1.0);
  col = sun(col, x, v, sp, acc, 0.045);
  if (opt.w > 0.5) col += acc * rays(x, v, sp, tm) * 0.35 * step(v, h0);
  if (opt.y > 0.5) {   // a volcano with a smoking, glowing top
    float cx = 0.35, top = h0 - 0.17 + abs(x - cx) * 0.55;
    if (v > top && abs(x - cx) < 0.32) col = mix(vec3(0.12, 0.1, 0.09), vec3(0.3, 0.2, 0.15), smoothstep(-0.1, 0.1, x - cx)) * (0.7 + 0.4 * fbm(vec2(x * 20.0, v * 20.0)));
    col += vec3(1.0, 0.4, 0.1) * exp(-length(vec2(x - cx, (v - (h0 - 0.17)) * 3.0)) * 25.0) * 0.8;
    float sm = fbm(vec2(x * 3.0 - tm * 0.05, v * 5.0 + tm * 0.1)) * smoothstep(h0 - 0.16, 0.0, v) * smoothstep(0.25, 0.0, abs(x - cx - (h0 - 0.17 - v) * 0.8));
    col = mix(col, vec3(0.25, 0.22, 0.22), smoothstep(0.35, 0.7, sm) * 0.8);
  }
  float hill = h0 - 0.1 * pow(range_h(x * 1.6, 9.0 + seed), 1.5) - 0.01;
  if (v > hill && v < h0) col = mix(mix(sky1, g0, 0.4) * 0.8, g0 * 0.8, smoothstep(hill, h0, v));
  if (v > h0) {
    float dz = v - h0, z = depth(v, h0);
    float wind = sin(x * z * 0.9 + z * 0.6 - tm * 1.3 + fbm(vec2(x * z * 0.3, z * 0.3)) * 3.0);
    vec3 g = mix(g0, g1, smoothstep(0.0, 0.6, dz)) * (0.86 + 0.2 * wind) * (0.85 + 0.25 * fbm(vec2(x * 60.0, v * 40.0 + wind * 0.3)) * smoothstep(0.0, 0.4, dz));
    if (opt.x > 0.5) {
      vec2 cc = vec2(x * 30.0, v * 34.0); vec2 cell = floor(cc), fr = fract(cc) - 0.5; float r = hh(cell + seed);
      g = mix(g, r > 0.96 ? acc : vec3(0.98, 0.95, 0.9), step(0.9, r) * smoothstep(0.24, 0.1, length(fr)) * smoothstep(0.25, 0.55, dz));
    }
    col = mix(g, sky1, exp(-dz * 40.0) * 0.5);
    float bx = x * 40.0 + sin(tm * 1.4 + x * 2.0) * (1.0 - v) * 4.0;
    float bh = 0.86 + hh(vec2(floor(bx), 5.0)) * 0.08;
    col = mix(col, g1 * 0.35, step(bh, v) * smoothstep(0.5, 0.15 * (v - bh) * 12.0, abs(fract(bx) - 0.5)) * 0.9);
  }
  if (opt.z > 0.5) for (int i = 0; i < 9; i++) {   // round tree crowns standing in the field
    float fi = float(i), cx = -0.7 + fi * 0.18 + (hh(vec2(fi, seed)) - 0.5) * 0.1, by = h0 + 0.02 + hh(vec2(fi, 4.0)) * 0.12;
    float s = 0.03 + (by - h0) * 0.35;
    float d = length(vec2(x - cx, (v - (by - s)) * 1.3)) - s;
    if (d < 0.0 || (abs(x - cx) < s * 0.15 && v < by && v > by - s)) col = mix(g1 * 0.5, g0 * 0.9, smoothstep(-s, s, (x - cx) - (v - by + s))) * (0.8 + 0.3 * vn(vec2(x * 90.0, v * 90.0)));
  }
  return col;
}

// 4 FOREST: opt.x spider web, opt.y swamp pools, opt.z fireflies, opt.w light shafts
vec3 k_forest(float x, float v, float tm) {
  vec3 col = skyc(x, v, 0.3, tm, 1.0);
  if (opt.w > 0.5) col += acc * rays(x, v, vec2(0.2, 0.05), tm) * 0.5;
  for (int i = 0; i < 4; i++) {
    float fi = float(i), freq = 9.0 + fi * 5.0, base = 0.34 + fi * 0.12;
    float tx = x * freq + seed + fi * 3.7, tr = fract(tx) - 0.5;
    float ht = (0.08 + 0.05 * hh(vec2(floor(tx), fi))) * (1.0 + fi * 0.25);
    float cone = (1.0 - abs(tr) * 2.0) * ht;                          // pines
    float top = base - cone - 0.02 * vn(vec2(x * 60.0, fi));
    if (v > top) {
      vec3 c = mix(mix(sky1, g0, 0.5 + fi * 0.15), g1, fi / 3.0) * (0.75 + 0.35 * smoothstep(-0.2, 0.3, tr));
      col = mix(c, sky1, (1.0 - fi / 3.0) * 0.25);
    }
  }
  if (v > 0.78) {
    col = g1 * (0.6 + 0.6 * fbm(vec2(x * 12.0, v * 20.0)));
    if (opt.y > 0.5) {
      float pool = smoothstep(0.52, 0.6, fbm(vec2(x * 2.5 + seed, v * 6.0)));
      vec3 wtr = mix(acc * 0.35, g0, 0.5) + acc * smoothstep(0.92, 1.0, vn(vec2(x * 30.0, v * 30.0 - tm))) * 0.6;
      col = mix(col, wtr, pool);
      vec2 b = vec2(x * 14.0, v * 14.0); vec2 bc = floor(b); float br = hh(bc + seed);
      float bub = fract(tm * 0.4 + br);
      col += acc * step(0.9, br) * smoothstep(0.06, 0.0, abs(length(fract(b) - 0.5) - bub * 0.35)) * (1.0 - bub) * pool;
    }
  }
  if (opt.z > 0.5) {
    vec2 c = vec2(x * 9.0, v * 9.0 + tm * 0.1); vec2 cell = floor(c); float r = hh(cell + seed);
    vec2 o = vec2(hh(cell + 1.3), hh(cell + 2.7)) - 0.5 + 0.2 * vec2(sin(tm + r * 9.0), cos(tm * 0.8 + r * 7.0));
    col += acc * step(0.75, r) * exp(-length(fract(c) - 0.5 - o * 0.6) * 30.0) * (0.6 + 0.4 * sin(tm * 3.0 + r * 20.0)) * 1.5;
  }
  if (opt.x > 0.5) {   // a web strung over the whole field
    vec2 p = vec2(x, (v - 0.5) * 1.4);
    float r = length(p), a = atan(p.y, p.x);
    float spokes = smoothstep(0.012, 0.0, abs(sin(a * 8.0)) * r);
    float rings = smoothstep(0.01, 0.0, abs(fract(r * 6.0 + sin(a * 8.0) * 0.05) - 0.5) * 0.16);
    col = mix(col, acc, clamp(spokes + rings, 0.0, 1.0) * smoothstep(0.95, 0.1, r) * 0.65);
  }
  return col;
}

// 5 DESERT / CANYON: opt.x canyon walls, opt.y pyramid, opt.z lava (volcano + glowing cracks), opt.w cracked earth
vec3 k_desert(float x, float v, float tm) {
  float h0 = 0.32;
  vec3 col = skyc(x, v, h0, tm, opt.z > 0.5 ? 0.0 : 1.0);
  col = sun(col, x, v, vec2(-0.35, 0.1), acc, 0.05);
  if (opt.z > 0.5) {   // ash sky and a volcano spilling lava
    col = mix(col, vec3(0.2, 0.08, 0.05), fbm(vec2(x * 2.0 + tm * 0.03, v * 4.0)) * 0.6);
    float cx = -0.25, top = h0 - 0.2 + abs(x - cx) * 0.7;
    if (v > top && abs(x - cx) < 0.35) col = vec3(0.07, 0.05, 0.05) * (0.7 + 0.6 * fbm(vec2(x * 20.0, v * 20.0))) + acc * ridges(vec2(x * 10.0, v * 3.0 - tm * 0.2)) * smoothstep(top + 0.25, top, v);
    col += acc * exp(-length(vec2(x - cx, (v - (h0 - 0.2)) * 3.0)) * 12.0);
  }
  if (opt.y > 0.5) {
    float cx = 0.4, apex = h0 - 0.24, half_w = (v - apex) * 1.1;
    if (v > apex && v < h0 + 0.01 && abs(x - cx) < half_w) col = mix(g0 * 0.55, mix(g0, acc, 0.35) * 1.15, step(cx, x)) * (0.85 + 0.2 * step(0.5, fract((v - apex) * 60.0)));
  }
  if (v > h0) {
    float dz = v - h0, z = depth(v, h0);
    float dune = sin(x * z * 0.5 + fbm(vec2(x * z * 0.2, z * 0.4)) * 6.0 + z * 0.4);
    col = mix(g0, g1, smoothstep(0.0, 0.6, dz)) * (0.8 + 0.25 * dune) * (0.9 + 0.2 * fbm(vec2(x * 40.0, v * 60.0)));
    if (opt.w > 0.5) col *= 0.45 + 0.55 * smoothstep(0.0, 0.05 + dz * 0.02, cells(vec2(x * z * 0.6, z * 0.6) + seed));
    if (opt.z > 0.5) col += acc * ridges(vec2(x * z * 0.3, z * 0.4 + seed)) * (0.7 + 0.3 * sin(tm * 2.0 + x * 5.0)) * 1.4;
    col = mix(col, sky1, exp(-dz * 40.0) * 0.5);
  }
  if (opt.x > 0.5) {   // canyon walls closing in from both sides, banded strata
    float wall = aspect * 0.5 - 0.18 - (1.0 - v) * 0.35 + (fbm(vec2(v * 6.0, seed)) - 0.5) * 0.12;
    if (abs(x) > wall) {
      float s = fbm(vec2(abs(x) * 3.0, v * 30.0));
      col = mix(g0 * 0.4, g0 * 0.9, s) * (0.6 + 0.5 * smoothstep(wall, wall + 0.1, abs(x)) * step(0.0, -x) + 0.2);
    }
  }
  return col;
}

// 6 CITY at night: opt.x clock tower, opt.y searchlights, opt.z rain, opt.w moon
vec3 k_city(float x, float v, float tm) {
  vec3 col = skyc(x, v, 0.42, tm, 1.0);
  if (opt.w > 0.5) col += vec3(0.95, 0.95, 0.85) * smoothstep(0.045, 0.04, length(vec2(x - 0.55, (v - 0.1) * 3.0))) + vec3(0.6, 0.65, 0.8) * exp(-length(vec2(x - 0.55, (v - 0.1) * 3.0)) * 6.0) * 0.3;
  if (opt.y > 0.5) for (int i = 0; i < 3; i++) {
    float fi = float(i), ang = sin(tm * 0.4 + fi * 2.1) * 0.5, bx = -0.5 + fi * 0.5;
    float d = abs((x - bx) - (0.6 - v) * tan(ang));
    col += acc * smoothstep(0.06 + (0.6 - v) * 0.05, 0.0, d) * step(v, 0.6) * 0.35;
  }
  for (int i = 0; i < 3; i++) {
    float fi = float(i), w = 0.06 - fi * 0.012, base = 0.52 + fi * 0.14;
    float bx = (x + seed * 0.1 + fi * 0.37) / w, col_id = floor(bx);
    float ht = (0.12 + 0.26 * hh(vec2(col_id, fi))) * (1.0 + fi * 0.3);
    float top = base - ht;
    if (v > top) {
      vec3 b = mix(mix(sky0, g0, 0.6), g1, fi / 2.0);
      vec2 wn = vec2(fract(bx) * 4.0, (v - top) * (40.0 + fi * 14.0));
      float lit = step(0.8, hh(floor(wn) + col_id * 3.1 + fi)) * step(0.25, fract(wn.x)) * step(0.3, fract(wn.y)) * step(0.06, fract(bx)) * step(fract(bx), 0.94);
      col = b * (0.8 + 0.3 * step(0.5, fract(bx))) + acc * lit * (0.25 + 0.15 * fi) * (0.7 + 0.3 * sin(tm * 0.5 + col_id));
    }
  }
  if (opt.x > 0.5) {   // the clock tower with a glowing face and turning hands
    float cx = -0.2;
    if (abs(x - cx) < 0.07 && v > 0.08) col = mix(sky0, g1, 0.7) * (0.7 + 0.3 * step(cx, x));
    if (abs(x - cx) < 0.04 * (v - 0.0) / 0.08 && v < 0.08 && v > 0.0) col = g1;
    vec2 d = vec2(x - cx, (v - 0.17) * 2.4); float r = length(d);
    if (r < 0.055) {
      col = acc * 0.9;
      float a = atan(d.y, d.x);
      float hand1 = smoothstep(0.006, 0.0, abs(dot(d, vec2(-sin(tm * 0.5), cos(tm * 0.5))))) * step(0.0, dot(d, vec2(cos(tm * 0.5), sin(tm * 0.5)))) * step(r, 0.045);
      float hand2 = smoothstep(0.006, 0.0, abs(dot(d, vec2(-sin(tm * 0.05), cos(tm * 0.05))))) * step(0.0, dot(d, vec2(cos(tm * 0.05), sin(tm * 0.05)))) * step(r, 0.03);
      col = mix(col, vec3(0.05), max(hand1, hand2));
      col = mix(col, vec3(0.1), smoothstep(0.004, 0.0, abs(r - 0.052)));
    }
  }
  if (v > 0.8) {   // wet street reflecting the lights
    float rv = 0.8 - (v - 0.8) * 2.0;
    col = mix(g1 * 0.6, acc * 0.35, smoothstep(0.7, 1.0, vn(vec2(x * 25.0, rv * 4.0 + tm * 0.1)))) + acc * exp(-abs(fract(x * 4.0 + seed) - 0.5) * 30.0) * 0.12;
  }
  if (opt.z > 0.5) col = mix(col, mix(sky1, vec3(0.8), 0.5), smoothstep(0.86, 1.0, vn(vec2(x * 160.0 + v * 30.0, v * 6.0 - tm * 14.0))) * 0.35);
  return col;
}

// 7 HEAVEN: a sea of cloud under a bright sky. opt.x temple, opt.y halo rings, opt.z sparks, opt.w 1 barrier walls / 2 prism
vec3 k_heaven(float x, float v, float tm) {
  float h0 = 0.4;
  vec3 col = mix(sky0, sky1, pow(clamp(v / h0, 0.0, 1.0), 1.2));
  col += acc * rays(x, v, vec2(0.0, -0.05), tm) * 0.55;
  col = sun(col, x, v, vec2(0.0, -0.02), acc, 0.08);
  if (opt.y > 0.5) for (int i = 0; i < 3; i++) {
    float fi = float(i); vec2 d = vec2(x, (v - 0.12 - fi * 0.06) * 6.0);
    col += acc * smoothstep(0.012, 0.0, abs(length(d) - (0.35 + fi * 0.18))) * (0.5 + 0.3 * sin(tm * 1.5 + fi * 2.0));
  }
  if (v > h0 - 0.05) {   // cloud floor
    float dz = v - h0, z = depth(v, h0 - 0.02);
    float c = fbm(vec2(x * z * 0.35 + tm * 0.02, z * 0.5)) + 0.4 * fbm(vec2(x * z * 1.1, z * 1.4 - tm * 0.03));
    vec3 cl = mix(mix(sky1, vec3(1.0), 0.5), g1, smoothstep(0.7, 1.2, c)) * (0.75 + 0.35 * smoothstep(0.4, 1.0, c));
    col = mix(col, cl, smoothstep(h0 - 0.05, h0 + 0.02, v + (c - 0.6) * 0.04));
  }
  if (opt.x > 0.5) {   // a temple floating on the clouds
    float cx = 0.0, w = 0.36, floor_v = h0 + 0.04, roof = floor_v - 0.2;
    if (abs(x - cx) < w && v < floor_v && v > roof) {
      float col_i = fract((x - cx + w) / (2.0 * w) * 7.0);
      if (step(0.35, col_i) * step(col_i, 0.65) > 0.5 || v < roof + 0.03 || v > floor_v - 0.015) col = mix(g0, vec3(1.0), 0.3) * (0.85 + 0.2 * smoothstep(0.35, 0.65, col_i));
    }
    float ped = roof - (w - abs(x - cx)) * 0.25;
    if (abs(x - cx) < w + 0.02 && v < roof && v > ped) col = mix(g0, acc, 0.3);
  }
  if (opt.w > 0.5 && opt.w < 1.5) for (int i = 0; i < 5; i++) {   // light barrier walls
    float bx = -0.6 + float(i) * 0.3;
    col += acc * smoothstep(0.02, 0.0, abs(x - bx)) * (0.5 + 0.5 * sin(v * 40.0 - tm * 4.0)) * 0.5 + acc * exp(-abs(x - bx) * 25.0) * 0.15;
  }
  if (opt.w > 1.5) {   // prism: crystal facets splitting the light
    float f = cells(vec2(x * 3.0, v * 4.0) + seed);
    col = mix(col, col * 0.7 + hue(x * 0.4 + v * 0.6 + tm * 0.02) * 0.35, 0.5) + vec3(1.0) * smoothstep(0.03, 0.0, f) * 0.25;
  }
  if (opt.z > 0.5) {
    vec2 c = vec2(x * 14.0, v * 14.0); vec2 cell = floor(c); float r = hh(cell + seed);
    float tw = pow(max(sin(tm * 3.0 + r * 30.0), 0.0), 8.0);
    vec2 d = fract(c) - 0.5;
    col += acc * step(0.8, r) * tw * (smoothstep(0.02, 0.0, abs(d.x)) + smoothstep(0.02, 0.0, abs(d.y))) * smoothstep(0.4, 0.0, length(d)) * 1.5;
  }
  return col;
}

// 8 COSMOS: stars and nebula. opt.x planet, opt.y plasma, opt.z vortex, opt.w the Seal of Orichalcos
vec3 k_cosmos(float x, float v, float tm) {
  vec2 p = vec2(x, v * 1.5) + seed;
  float n = fbm(p * 1.3 + vec2(tm * 0.01, 0.0));
  vec3 col = mix(sky0, sky1, smoothstep(0.35, 0.8, n)) + acc * pow(fbm(p * 2.6 - n), 4.0) * 0.6;
  vec2 sc = vec2(x * 60.0, v * 60.0); float sr = hh(floor(sc));
  col += vec3(1.0) * step(0.985, sr) * smoothstep(0.3, 0.0, length(fract(sc) - 0.5)) * (0.5 + 0.5 * sin(tm * 2.0 + sr * 50.0));
  if (opt.x > 0.5) {
    vec2 d = vec2(x - 0.45, (v - 0.32) * 1.5); float r = length(d);
    if (r < 0.22) {
      float l = clamp(dot(normalize(vec3(d, sqrt(max(0.0484 - r * r, 0.0)))), normalize(vec3(-0.6, -0.5, 0.6))), 0.0, 1.0);
      vec3 surf = mix(g0, g1, smoothstep(0.45, 0.6, fbm(d * 9.0 + vec2(tm * 0.01, 0.0))));
      surf = mix(surf, vec3(1.0), smoothstep(0.6, 0.75, fbm(d * 6.0 - tm * 0.015)) * 0.7);
      col = surf * (0.08 + l * 1.1);
    }
    col += sky1 * smoothstep(0.03, 0.0, abs(r - 0.225)) * 0.6;
  }
  if (opt.y > 0.5) col += acc * ridges(p * 1.8 + vec2(sin(tm * 0.3), tm * 0.1)) * 1.6 + acc * ridges(p * 3.2 - tm * 0.15) * 0.8;
  if (opt.z > 0.5) {
    vec2 d = vec2(x, (v - 0.5) * 1.4); float r = length(d), a = atan(d.y, d.x);
    float sw = fract(a / 6.2832 * 3.0 + log(r + 0.03) * 1.4 - tm * 0.2);
    col += acc * smoothstep(0.35, 0.0, abs(sw - 0.5)) * smoothstep(0.9, 0.1, r) * 0.8 + vec3(1.0) * exp(-r * 18.0) * 0.8;
  }
  if (opt.w > 0.5) {   // the Seal: a green ring and hexagram burning on a dark floor
    col *= 0.55;
    vec2 d = vec2(x, (v - 0.5) * 1.5); float r = length(d), a = atan(d.y, d.x);
    float glow = smoothstep(0.012, 0.0, abs(r - 0.62)) + smoothstep(0.008, 0.0, abs(r - 0.56));
    for (int k = 0; k < 6; k++) {   // two triangles = 6 lines
      float ang = float(k) * 1.0472 + (k < 3 ? 0.0 : 0.5236) + tm * 0.02;
      vec2 nrm = vec2(cos(ang), sin(ang));
      glow += smoothstep(0.01, 0.0, abs(dot(d, nrm) - 0.28)) * step(r, 0.56);
    }
    glow += smoothstep(0.008, 0.0, abs(r - 0.6)) * step(0.5, fract(a * 6.0 + tm * 0.1)) * 0.6;   // runes
    col += acc * glow * (1.2 + 0.3 * sin(tm * 2.0)) + acc * exp(-abs(r - 0.6) * 8.0) * 0.2;
  }
  return col;
}

// 9 CASTLE / RUINS: opt.x gold castle, opt.y ruined arches + rainbow, opt.z toon (flat colours, black outlines)
vec3 k_castle(float x, float v, float tm) {
  float h0 = 0.5;
  vec3 col = skyc(x, v, h0, tm, 1.0);
  if (opt.y > 0.5) { float r = length(vec2(x, (v - 0.62) * 1.3)); col = mix(col, hue(clamp((r - 0.55) * 6.0, 0.0, 0.75)), smoothstep(0.08, 0.0, abs(r - 0.62)) * 0.45); }
  float hill = h0 - 0.06 * range_h(x * 1.3, 3.0 + seed);
  if (v > hill) col = mix(g0, g1, smoothstep(hill, 1.0, v)) * (0.85 + 0.25 * fbm(vec2(x * 10.0, v * 12.0)));
  float edge = 0.0;
  if (opt.x > 0.5 || opt.z > 0.5) {   // the castle: keep, wall with battlements, towers with cone roofs
    float wall_top = h0 - 0.12, keep_top = h0 - 0.3;
    float bat = step(0.5, fract(x * 30.0)) * 0.012;
    bool in_wall = abs(x) < 0.5 && v > wall_top - bat && v < h0 + 0.02;
    bool in_keep = abs(x) < 0.12 && v > keep_top && v < h0;
    bool in_tower = false, in_roof = false;
    for (int i = -2; i <= 2; i++) {
      float tx = float(i) * 0.26, tt = wall_top - 0.1 - (i == 0 ? 0.12 : 0.0);
      if (abs(x - tx) < 0.045 && v > tt && v < h0) in_tower = true;
      if (v < tt && v > tt - 0.14 && abs(x - tx) < (v - (tt - 0.14)) * 0.36) in_roof = true;
    }
    if (in_wall || in_keep || in_tower) {
      vec3 stone = opt.z > 0.5 ? g0 * 1.3 : mix(g0, acc, 0.45);
      col = stone * (0.7 + 0.4 * step(0.0, x - (v - 0.3) * 0.2));
      vec2 wn = vec2(x * 40.0, v * 30.0);
      col += acc * step(0.82, hh(floor(wn) + seed)) * step(0.3, fract(wn.x)) * step(0.4, fract(wn.y)) * 0.6;
    }
    if (in_roof) col = opt.z > 0.5 ? acc : mix(acc, vec3(1.0), 0.2) * 0.9;
    if (opt.z > 0.5) {   // toon: black outline from the shape's edge
      float e = 0.0;
      for (int k = 0; k < 4; k++) { vec2 o = vec2(k == 0 ? 0.006 : k == 1 ? -0.006 : 0.0, k == 2 ? 0.006 : k == 3 ? -0.006 : 0.0); e += 0.0 * o.x; }
      edge = smoothstep(0.004, 0.0, min(abs(abs(x) - 0.5), abs(v - (wall_top - bat)))) * step(abs(x), 0.5) * step(wall_top - 0.02, v) * step(v, h0);
    }
  }
  if (opt.y > 0.5) for (int i = 0; i < 4; i++) {   // ruined arches
    float cx = -0.6 + float(i) * 0.4, base = h0 + 0.05, r = 0.12;
    vec2 d = vec2(x - cx, (v - (base - 0.12)) * 1.2);
    float arch = step(abs(length(d) - r), 0.02) * step(d.y, 0.0) + step(abs(abs(x - cx) - r), 0.02) * step(base - 0.12, v) * step(v, base);
    if (arch > 0.5 && hh(vec2(float(i), floor(v * 20.0))) > 0.15) col = mix(g0, vec3(0.7, 0.68, 0.62), 0.5) * (0.75 + 0.3 * vn(vec2(x * 60.0, v * 60.0)));
  }
  if (opt.z > 0.5) { col = floor(col * 5.0 + 0.5) / 5.0; col = mix(col, vec3(0.02), edge); }
  return col;
}

// 10 DUNGEON: stone floor in perspective, walls of arches, torches, glowing dice faces in the floor
vec3 k_dungeon(float x, float v, float tm) {
  float h0 = 0.3;
  vec3 col;
  if (v < h0) {
    vec2 b = vec2(x * 8.0, v * 14.0); b.x += step(1.0, mod(floor(b.y), 2.0)) * 0.5;
    col = g0 * (0.6 + 0.4 * hh(floor(b))) * (0.7 + 0.3 * smoothstep(0.0, 0.06, min(fract(b.x), fract(b.y))));
    float ax = fract(x * 1.6 + seed) - 0.5;
    if (length(vec2(ax * 1.2, (v - 0.12) * 1.5)) < 0.18 || (abs(ax) < 0.15 && v > 0.12)) col *= 0.25;   // arches
  } else {
    float z = depth(v, h0);
    vec2 f = vec2(x * z * 0.5, z * 0.5);
    vec2 tile = floor(f), fr = fract(f);
    col = g1 * (0.55 + 0.45 * hh(tile + seed)) * (0.75 + 0.3 * fbm(f * 3.0));
    col *= smoothstep(0.0, 0.05, min(min(fr.x, 1.0 - fr.x), min(fr.y, 1.0 - fr.y))) * 0.6 + 0.4;
    if (hh(tile + 3.3) > 0.88) {   // a dice face glows in this tile
      float pips = floor(hh(tile + 9.1) * 6.0) + 1.0; vec2 c = fr - 0.5; float dot_ = 0.0;
      for (int k = 0; k < 6; k++) {
        if (float(k) >= pips) break;
        vec2 pp = vec2(k == 0 || k == 3 ? -0.22 : k == 1 || k == 4 ? 0.22 : 0.0, k < 2 ? -0.22 : k < 4 ? 0.22 : (k == 4 ? 0.0 : 0.0));
        dot_ += smoothstep(0.08, 0.05, length(c - pp));
      }
      col += acc * dot_ * (0.6 + 0.4 * sin(tm * 2.0 + tile.x));
    }
    col *= mix(0.45, 1.0, smoothstep(0.0, 0.5, v - h0));
  }
  for (int i = -2; i <= 2; i++) {   // torches on the far wall
    vec2 d = vec2(x - float(i) * 0.36, (v - 0.2) * 2.0);
    float fl = 0.8 + 0.2 * sin(tm * 9.0 + float(i) * 3.0) * vn(vec2(tm * 5.0, float(i)));
    col += acc * exp(-length(d) * 9.0) * 0.6 * fl + vec3(1.0, 0.8, 0.4) * smoothstep(0.02, 0.0, length(d * vec2(1.0, 0.6))) * fl;
  }
  return col;
}

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float x = (UV.x - 0.5) * aspect * (mirror > 0.5 ? -1.0 : 1.0) / zoom, v = 1.0 - (1.0 - UV.y) / zoom;   // zoom: closer in, anchored at your edge
  float tm = TIME;
  int k = int(kind + 0.5);
  vec3 col = k == 0 ? k_sea(x, v, tm) : k == 1 ? k_dark(x, v, tm) : k == 2 ? k_mountain(x, v, tm) : k == 3 ? k_plains(x, v, tm)
           : k == 4 ? k_forest(x, v, tm) : k == 5 ? k_desert(x, v, tm) : k == 6 ? k_city(x, v, tm) : k == 7 ? k_heaven(x, v, tm)
           : k == 8 ? k_cosmos(x, v, tm) : k == 9 ? k_castle(x, v, tm) : k_dungeon(x, v, tm);
  float lum = dot(col, vec3(0.3, 0.59, 0.11));
  col = mix(vec3(lum), col, 1.2);
  col = pow(max(col, 0.0), vec3(2.2)) * 0.95;    // painted in sRGB; ALBEDO is linear (else they show pale)
  float well = 0.0, halo = 0.0;
  for (int i = 0; i < 28; i++) {
    if (i >= zone_count) break;
    float d = rbox(wp.xz - zones[i], vec2(0.36, 0.495), 0.05);
    well = max(well, smoothstep(0.03, -0.03, d));
    halo = max(halo, smoothstep(0.14, 0.0, d));
  }
  float l = dot(col, vec3(0.3, 0.59, 0.11));
  col = mix(col, mix(vec3(l), col, 0.4) * 0.2, well * 0.92);
  col *= 1.0 - halo * (1.0 - well) * 0.25;
  float n = fbm(wp.xz * 1.5 + tm * 0.05);
  float d = length(wp.xz - org) + (n - 0.5) * 0.6, r = t * 9.0;
  float m = smoothstep(r, r - 0.6, d);
  float edge = exp(-abs(d - r) * 7.0) * (1.0 - t);
  float f = smoothstep(0.0, 0.015, UV.x) * smoothstep(0.0, 0.015, 1.0 - UV.x) * smoothstep(0.0, 0.015, UV.y) * smoothstep(0.0, 0.015, 1.0 - UV.y);
  ALBEDO = col + rim.rgb * edge * 1.4;
  ALPHA = clamp((m * strength + edge * 0.7) * f * fade, 0.0, 1.0);
}";

    /// One Field Spell's scene: kind (0 sea, 1 dark, 2 mountains, 3 plains, 4 forest, 5 desert, 6 city, 7 heaven,
    /// 8 cosmos, 9 castle, 10 dungeon), colours (sky zenith / horizon, ground far / near, light) and features (see each
    /// kind in the shader). Every Field Spell in the game has one; the user approves each in the Round 3 Lab.
    sealed record FsRecipe(int Kind, string Sky0, string Sky1, string G0, string G1, string Acc, Vector4 Opt, float Seed = 0);

    static readonly Dictionary<string, FsRecipe> FsRecipes = new()
    {
        // sea: rocks, sunken columns, storm swell, sun x
        ["Umi"] = new(0, "#2c5a8c", "#b9d3df", "#0a2a44", "#1d6a80", "#fff2d0", new(1, 0, 0, 0.55f)),
        ["Umiiruka"] = new(0, "#1d3a5c", "#8fb0c0", "#061c30", "#155870", "#e8f4ff", new(0, 0, 1, -0.4f), 3),
        ["A Legendary Ocean"] = new(0, "#0e3550", "#5fa3a8", "#04202c", "#0f6170", "#c8fff2", new(0, 1, 0, 0.3f), 5),
        // dark: eyes, spires, lightning, 1 rainbow / 2 ghosts
        ["Yami"] = new(1, "#050008", "#4a0e5e", "#3a0a4a", "#040006", "#d050ff", new(1, 1, 1, 0)),
        ["Advanced Dark"] = new(1, "#04030a", "#24123a", "#2a1040", "#030208", "#8c6cff", new(0, 1, 0, 1), 2),
        ["Dark Sanctuary"] = new(1, "#03060c", "#1c2a3e", "#1a2a44", "#020306", "#a8d8ff", new(1, 0, 0, 2), 4),
        ["Pandemonium"] = new(1, "#120000", "#6a1206", "#5a0d05", "#0a0202", "#ff5a20", new(1, 1, 1, 0), 6),
        ["Fallen Paradise"] = new(1, "#0a0812", "#3a3040", "#40364a", "#08060c", "#ffd27a", new(0, 1, 1, 2), 8),
        // mountains: snow, lake, cloud sea, 1 wind / 2 glowing lines
        ["Mountain"] = new(2, "#1a3a70", "#9eb4c8", "#5a5a62", "#1a2414", "#fff0d0", new(1, 1, 1, 0)),
        ["Rising Air Current"] = new(2, "#2a5a9a", "#c8dcec", "#6a7a8a", "#2a3440", "#ffffff", new(1, 0, 1, 1), 3),
        ["Gaia Power"] = new(2, "#23502e", "#a8c8a0", "#4a6a3a", "#13240f", "#7dff8a", new(0, 0, 0, 2), 5),
        ["Mound of the Bound Creator"] = new(2, "#3a2414", "#c8946a", "#6a4a32", "#1e140c", "#ff9a3a", new(0, 0, 0, 2), 7),
        // plains: flowers, volcano, trees, sun rays
        ["Sogen"] = new(3, "#1e4a90", "#a8c0cc", "#8a9a3a", "#234a12", "#fff5d0", new(1, 0, 0, 1)),
        ["Jurassic World"] = new(3, "#2a4a5a", "#c0a888", "#4a6a22", "#17300c", "#ffd080", new(0, 1, 1, 0), 4),
        // forest: web, swamp, fireflies, light shafts
        ["Forest"] = new(4, "#2a5070", "#a0b8a8", "#2a4a2a", "#0c1a0c", "#fff2b0", new(0, 0, 0, 1)),
        ["Spider Web"] = new(4, "#08060e", "#2a2438", "#241e30", "#06050a", "#d8d8f0", new(1, 0, 0, 0), 2),
        ["Venom Swamp"] = new(4, "#0e0a16", "#3a3a28", "#2a3a1a", "#0a0e06", "#9cff3a", new(0, 1, 1, 0), 5),
        // desert: canyon, pyramid, lava, cracks
        ["Wasteland"] = new(5, "#3a5a80", "#d8c0a0", "#9a7a52", "#4a3622", "#fff0c8", new(0, 0, 0, 1)),
        ["Necrovalley"] = new(5, "#2a2a44", "#b89a7a", "#8a6a46", "#3a2818", "#ffd890", new(1, 0, 0, 0), 3),
        ["Mausoleum of the Emperor"] = new(5, "#2a3a6a", "#e0c090", "#c09a5a", "#6a4a24", "#ffd060", new(0, 1, 0, 0), 5),
        ["Molten Destruction"] = new(5, "#1a0604", "#6a2410", "#3a1a10", "#120806", "#ff6a1a", new(0, 0, 1, 1), 7),
        // city at night: clock tower, searchlights, rain, moon
        ["Dark City"] = new(6, "#04060c", "#1c2436", "#1a2030", "#05070c", "#ffd86a", new(0, 0, 1, 0)),
        ["Skyscraper"] = new(6, "#0a1030", "#3a4a7a", "#1a2240", "#070a14", "#ffe08a", new(0, 1, 0, 1), 2),
        ["Skyscraper 2 - Hero City"] = new(6, "#102050", "#6a7ab0", "#2a3460", "#0a1024", "#fff0a0", new(0, 1, 0, 0), 4),
        ["Clock Tower Prison"] = new(6, "#0a0a14", "#2e2a3a", "#24202c", "#060508", "#ffe2a0", new(1, 0, 0, 1), 6),
        // heaven: temple, halos, sparks, 1 barrier walls / 2 prism
        ["The Sanctuary in the Sky"] = new(7, "#6a9ad8", "#fff4d8", "#e8dcc0", "#c8b890", "#ffe8a0", new(1, 0, 0, 0)),
        ["Chorus of Sanctuary"] = new(7, "#5a7ac8", "#f4ecff", "#e8e0f0", "#b8b0d0", "#fff0c0", new(0, 1, 0, 0), 2),
        ["Luminous Spark"] = new(7, "#1a2a6a", "#c8d8ff", "#c8d4f0", "#8090c0", "#e0f0ff", new(0, 0, 1, 0), 4),
        ["Light Barrier"] = new(7, "#3a4a8a", "#f0e8d0", "#e0d8c0", "#a09880", "#fff6c8", new(0, 0, 0, 1), 6),
        ["Clear World"] = new(7, "#a8c8e8", "#f8fbff", "#f0f4fa", "#c0d0e0", "#ffffff", new(0, 0, 1, 2), 8),
        // cosmos: planet, plasma, vortex, the Seal
        ["Neo Space"] = new(8, "#03040c", "#1a2a5a", "#1e5aa8", "#2a7a3a", "#8ab0ff", new(1, 0, 0, 0)),
        ["Mystic Plasma Zone"] = new(8, "#05020c", "#2a0a3a", "#200830", "#05020a", "#c060ff", new(0, 1, 0, 0), 3),
        ["Fusion Gate"] = new(8, "#04030a", "#2a1050", "#2a1050", "#04030a", "#b080ff", new(0, 0, 1, 0), 5),
        ["The Seal of Orichalcos"] = new(8, "#020604", "#0a2012", "#0a2012", "#020604", "#30ff70", new(0, 0, 0, 1), 7),
        // castle / ruins: gold castle, ruins + rainbow, toon
        ["Golden Castle of Stromberg"] = new(9, "#1a2a5a", "#d8b880", "#3a4a2a", "#1a2410", "#ffc840", new(1, 0, 0, 0)),
        ["Ancient City - Rainbow Ruins"] = new(9, "#3a6aa8", "#d8e4ec", "#6a7a5a", "#2a3420", "#ffe8b0", new(0, 1, 0, 0), 3),
        ["Toon Kingdom"] = new(9, "#3a8ae8", "#c8ecff", "#8ad85a", "#3a9a2a", "#ff5a8a", new(0, 0, 1, 0), 5),
        // dungeon
        ["Dice Dungeon"] = new(10, "#2a2420", "#4a4038", "#3a342c", "#2e2822", "#ffb050", new(0, 0, 0, 0)),
    };
    static readonly string[] FsKinds = { "sea", "darkness", "mountains", "plains", "forest", "desert / canyon", "city at night", "heaven", "cosmos", "castle / ruins", "dungeon" };

    /// Rows 401+: every Field Spell in the game, A to Z, each with four takes to pick from (FsVariant).
    void FieldSpellRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        int n = 401;
        foreach (var name in FsRecipes.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
        {
            bool dark = new Color(FsRecipes[name].Sky1).Luminance < 0.35f;
            add($"FIELD SPELLS · WHOLE FIELD ({FsRecipes.Count}) · PICK A TAKE", $"{n++}  {name}", new (string, Func<Task>)[]
            {
                ($"A · as drawn ({FsKinds[FsRecipes[name].Kind]})", () => FsShow(name, 0)),
                (dark ? "B · brighter glow" : "B · dusk light", () => FsShow(name, 1)),
                ("C · other layout (mirrored, one more feature)", () => FsShow(name, 2)),
                ("D · closer in (bigger scene)", () => FsShow(name, 3)),
            });
        }
    }

    /// The four takes of a card: 0 as drawn, 1 other light (dusk for a bright scene, a brighter glow for a dark one),
    /// 2 mirrored with one more feature of its kind, 3 closer in.
    static (FsRecipe R, bool Mirror, float Zoom) FsVariant(FsRecipe r, int vi)
    {
        Color C(string h) => new(h);
        string H(Color c) => "#" + c.ToHtml(false);
        switch (vi)
        {
            case 1:
                if (C(r.Sky1).Luminance < 0.35f)
                    return (r with { Sky1 = H(C(r.Sky1).Lightened(0.35f)), G0 = H(C(r.G0).Lightened(0.25f)), Acc = H(C(r.Acc).Lightened(0.3f)) }, false, 1);
                return (r with { Sky0 = H(C(r.Sky0).Lerp(C("#1a1030"), 0.6f)), Sky1 = H(C(r.Sky1).Lerp(C("#ff9a5a"), 0.55f)), G0 = H(C(r.G0).Lerp(C("#5a3020"), 0.35f).Darkened(0.2f)),
                    G1 = H(C(r.G1).Darkened(0.35f)), Acc = "#ffb070" }, false, 1);
            case 2:
                var o = r.Opt;
                switch (r.Kind)
                {
                    case 0: o.X = 1; o.Y = 1 - o.Y; o.W = -o.W; break;
                    case 1: o.X = 1; o.Z = 1; break;
                    case 2: o.Z = 1 - o.Z; o.Y = 1 - o.Y; break;
                    case 3: o.Z = 1; o.X = 1; break;
                    case 4: o.Z = 1; o.W = 1; break;
                    case 5: o.W = 1; break;
                    case 6: o.Z = 1 - o.Z; o.W = 1; break;
                    case 7: o.Z = 1; break;
                    case 8: if (o.W < 0.5f) o.Y = 1; break;
                    case 9: o.Y = 1; break;
                }
                return (r with { Opt = o, Seed = r.Seed + 13 }, true, 1);
            case 3: return (r with { Seed = r.Seed + 5 }, false, 1.5f);
            default: return (r, false, 1);
        }
    }

    /// The world over the whole mat, upright for its owner, with dark wells under all 28 zones.
    (MeshInstance3D Q, ShaderMaterial M) FieldWorld(int owner, string card, Vector3 origin, Color rim, int take = 0)
    {
        var (r, mirror, zoom) = FsVariant(FsRecipes[card], take);
        float w = MatW - 0.2f, d = MatD - 0.2f;
        var basis = owner == 1 ? new Basis(Vector3.Up, Mathf.Pi) * Flat : Flat;
        var zones = new List<Vector2>();
        foreach (int sd in new[] { 0, 1 })
        {
            for (int i = 0; i < 5; i++) foreach (var l in new[] { Loc.Monster, Loc.Spell }) { var z = ZonePos(l, i, sd); zones.Add(new Vector2(z.X, z.Z)); }
            foreach (var l in new[] { Loc.Field, Loc.Grave, Loc.Deck, Loc.Extra }) { var z = ZonePos(l, 0, sd); zones.Add(new Vector2(z.X, z.Z)); }
        }
        var m = Shade(FieldWorldShader, ("kind", (float)r.Kind), ("sky0", new Color(r.Sky0)), ("sky1", new Color(r.Sky1)), ("g0", new Color(r.G0)), ("g1", new Color(r.G1)),
            ("acc", new Color(r.Acc)), ("opt", r.Opt), ("seed", r.Seed), ("rim", rim), ("aspect", w / d), ("org", new Vector2(origin.X, origin.Z)),
            ("zones", zones.ToArray()), ("zone_count", zones.Count), ("mirror", mirror ? 1f : 0f), ("zoom", zoom));
        m.RenderPriority = -1;
        var q = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(w, d) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        q.Transform = new Transform3D(basis, new Vector3(0, 0.004f, 0));
        return (q, m);
    }

    static St FieldSt(int side) => new(Loc.Field, 0, 1, true, false, side, 0, 0);

    /// A Field Spell from the hand to its owner's Field Zone; its world floods the whole field from there.
    async Task<ShaderMaterial> FsActivate(int side, string card, int take = 0)
    {
        var v = Of(side, card);
        Place(v, HandOf(side, 0, 1, side == 0));
        await Wait(0.35);
        Move(v, FieldSt(side), 0, 0.45f, 0.6f);
        Cue("flip_st");
        await Wait(0.55);
        Cue("rays_spell");
        var m = FieldWorld(side, card, ZonePos(Loc.Field, 0, side), side == 0 ? R3Gold : EmSilver, take).M;
        R3Tween(m, "t", 0, 1, 2.2);
        return m;
    }

    async Task FsShow(string card, int take)
    {
        R3Note($"{card} · take {(char)('A' + take)} · the whole field (PoC rule), upright for whoever activates it");
        await FsActivate(0, card, take);
        await Wait(7.0);
    }
}
