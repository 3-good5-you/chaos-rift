using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Rock-paper-scissors for who goes first, before the table is dealt (user's pick 2026-12-27: medals, everything on the centre line, no picture
/// of the rival). The rift lies across the screen: your three gold medals below in the day, the rival's closed silver ones above in the night.
/// The two signs meet on the rift, the winner's side pushes it away, the winner takes 1 or 2, their side floods the screen, and a crack opens onto
/// the field. Pictures: tools/rps/medals.py -> assets/rps. Mockups: samples_shots/rps/round2, drawn 1200 high: `U` turns their sizes into this
/// screen's. Test: UiSmoke.tscn -- --unlockall --rps (UiSmoke.Rps.cs). CallFirst and Prep, which run it: DuelField.FxLab.Round3.cs.
public partial class DuelField
{
    static readonly string[] RpsNames = { "ROCK", "PAPER", "SCISSORS" }, RpsFiles = { "rock", "paper", "scissors" };
    static bool RpsBeats(int a, int b) => (a - b + 3) % 3 == 1;
    /// Tests: what the CPU rival does next (0-2 = its sign; when it won the call 0 = it goes first, 1 = second).
    static readonly Queue<int> rigged = new();
    static int RivalDraws(int of) => rigged.TryDequeue(out int k) ? k : new Random().Next(of);

    static readonly Color CallInk = new(0.165f, 0.125f, 0.063f), CallPaper = new(0.992f, 0.965f, 0.886f), CallBronze = new(0.541f, 0.345f, 0.024f), CallCream = new(1, 0.965f, 0.863f),
        CallGold = new(1, 0.85f, 0.51f), CallIvory = new(0.957f, 0.925f, 0.839f), CallNight = new(0.024f, 0.039f, 0.11f);
    float U => H / 1200;
    float CallY(float y) => y * U;
    string CallRival => Lan.On ? Lan.TheirName : Rival.Name;

    /// `Rift` is where the crack runs: 0.5 = the middle, higher = more day.
    sealed class PreScreen
    {
        public Control Root = null!;
        public ShaderMaterial Bg = null!;
        public float Rift = 0.5f;
        public Label? Head, You;                          // the two names on the edges
        public bool? RivalFirst;                          // what the rival takes, drawn with the signs (Session.Called)
        public Medal? Mine, Theirs;                       // the two signs, while the rival chooses
        public readonly List<CanvasItem> Last = new();    // left standing until the field opens through them
        public readonly Dictionary<string, Texture2D> Pics = new();
        public Texture2D Pic(string name) => Pics.TryGetValue(name, out var t) ? t : Pics[name] = GD.Load<Texture2D>($"res://assets/rps/{name}.webp");
    }

    /// The rift on its side between two painted skies. The way in (2026-12-23): a crack runs across the screen (`tear`, from the middle out) and
    /// the two halves slide apart (`gap`, in screen heights) with burning edges; the duel field lies between them.
    const string PreGap = RiftMenu.CrackFn + @"
float gap_j(float x) { return (n1(x * 9.0 + 3.0) - 0.5) * 0.034 + (n1(x * 41.0) - 0.5) * 0.009 + 0.011; }   // + : through the middle of the word
";
    const string PreBgCode = @"shader_type canvas_item;
uniform sampler2D day : filter_linear, repeat_disable; uniform sampler2D night : filter_linear, repeat_disable;
uniform vec2 cover = vec2(1.0);   // the part of the pictures this screen's shape shows
uniform float draw = 1.0; uniform float burst = 0.0; uniform float tear = 0.0; uniform float gap = 0.0;
" + PreGap + @"
void fragment() {
  float t = TIME, go = UV.x - 0.5 - gap_j(UV.y), gq = abs(UV.y - 0.5) * 2.0, gw = max(gq - 0.35, 0.0) / 0.65;
  float gg = max(gap - 0.09 * gw * gw * (1.0 - smoothstep(0.1, 0.4, gap)), 0.0);   // the ends open a little later
  vec2 uv = UV - vec2(sign(go) * gg, 0.0), s = vec2(uv.y, 1.0 - uv.x), p = (s - 0.5) * cover + 0.5;   // the rect lies on its side: s = on the screen
  float d = crack_d(uv, t), far = abs(d); vec3 c;
  if (d < 0.0) c = texture(day, p).rgb;
  else {
    vec2 cell = floor(s / vec2(aspect, 1.0) * 170.0), at = fract(s / vec2(aspect, 1.0) * 170.0) - 0.5; float k = h21(cell + 40.0);
    c = texture(night, p).rgb + step(0.975, k) * smoothstep(0.27, 0.06, length(at)) * (0.3 + 0.7 * h21(cell + 9.0)) * (0.75 + 0.25 * sin(t * 1.3 + k * 900.0)) * smoothstep(0.98, 0.5, s.y);
  }
  float torn = smoothstep(draw * 1.15, draw * 1.15 - 0.06, uv.y), tip = exp(-pow((uv.y - draw * 1.15) * 30.0, 2.0)) * step(draw, 0.99) * step(0.001, draw);
  c = mix(c, vec3(0.81, 0.82, 1.0), exp(-far * 95.0) * 0.75 * torn);
  c = mix(c, vec3(1.0), clamp(smoothstep(0.0031, 0.0016, far) + burst * exp(-far * 16.0), 0.0, 1.0) * torn);
  c += vec3(1.0, 0.95, 1.0) * tip * exp(-far * 30.0) * 2.0;
  float ge = abs(go) - gg, gon = step(0.001, tear) * (1.0 - smoothstep(tear * 1.04 - 0.04, tear * 1.04, gq));
  vec3 hot = mix(vec3(0.72, 0.76, 0.95), vec3(0.82, 0.56, 0.16), step(d, 0.0));   // silver in the night, gold in the day
  if (ge < 0.0) COLOR = vec4(mix(hot, vec3(1.0, 0.98, 0.93), exp(ge * 130.0)), exp(ge * 20.0) * 0.9);
  else COLOR = vec4(mix(mix(c, hot, exp(-ge * 55.0) * 0.8 * gon), vec3(1.0, 0.98, 0.93), exp(-ge * 480.0) * gon), 1.0);
}";
    /// Half of a word or medal on that screen: `side` 1 = what stands above the crack, -1 = below; it moves with its half.
    const string PreWordCode = "shader_type canvas_item;\n" + PreGap + @"
uniform float side = 1.0; uniform float gap = 0.0; uniform float height = 1080.0;
void vertex() { VERTEX.y -= side * gap * height; }
void fragment() { COLOR.a *= step(0.0, side * (0.5 - SCREEN_UV.y - side * gap - gap_j(SCREEN_UV.x))); }";

    PreScreen PreOpen()
    {
        var ps = new PreScreen();
        ps.Root = Tmp(new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop, ZIndex = 100 }, hud ?? (Node)this);   // a real duel: before the HUD exists
        float wide = W / H / 1.6f;
        ps.Bg = Shade(PreBgCode, ("aspect", H / W), ("cover", new Vector2(Math.Min(1, wide), Math.Min(1, 1 / wide))), ("top", 0.51f), ("bottom", 0.49f), ("draw", 0f));
        ps.Bg.SetShaderParameter("day", ps.Pic("day")); ps.Bg.SetShaderParameter("night", ps.Pic("night"));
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

    void PreBurst(PreScreen ps)
    {
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(k => ps.Bg.SetShaderParameter("burst", k)), 0f, 1f, 0.08);
        tw.TweenMethod(Callable.From<float>(k => ps.Bg.SetShaderParameter("burst", k)), 1f, 0f, 0.5);
    }

    static void CallFade(CanvasItem? n, float to, double dur = 0.3) { if (n != null && IsInstanceValid(n)) n.CreateTween().TweenProperty(n, "modulate:a", to, dur); }

    // ---------------------------------------------------------------- its words and medals

    enum Tone { Day, DayGold, Night, NightGold }
    static void Paint(Label l, Tone t)
    {
        l.AddThemeColorOverride("font_color", t switch { Tone.Day => CallInk, Tone.DayGold => CallBronze, Tone.Night => CallIvory, _ => CallGold });
        l.AddThemeColorOverride("font_outline_color", t switch { Tone.Day => CallPaper, Tone.DayGold => CallCream, _ => CallNight });
    }

    /// A line of the screen on the centre line, or round `x`; `y` and `size` as in the mockups. It gets smaller rather than wider than `room`.
    Label CallWord(Control host, string s, Tone tone, float y, float size, float? x = null, float room = 0)
    {
        s = Lang.Tr(s); room = room > 0 ? room : W * 0.9f;
        int px = (int)Math.Max(size * U, Phone ? 21 : 20); while (px > 13 && RiftMenu.Title.GetStringSize(s, HorizontalAlignment.Left, -1, px).X > room) px--;
        float h = px * 1.5f;
        var l = Put(host, s, RiftMenu.Title, px, Colors.White, new Vector2((x ?? W / 2) - room / 2, CallY(y) - h / 2), new Vector2(room, h), HorizontalAlignment.Center, Math.Max(6, px / 4));
        l.AutoTranslateMode = AutoTranslateModeEnum.Disabled;   // done above; a LAN name is nobody's word to translate
        l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; l.PivotOffset = new Vector2(room / 2, h / 2);
        Paint(l, tone);
        return l;
    }

    /// A medal: `At` its middle and `R` its radius in the mockups' sizes. It is a plain square to the mouse.
    sealed partial class Medal : Control
    {
        public TextureRect Face = null!, Light = null!;
        const float Pic = 560, Ring = 245;   // the picture and the medal in it
        Tween? move;
        float u, r0;

        public static Medal On(Control host, PreScreen ps, string pic, Vector2 at, float r, float u)
        {
            var m = new Medal { u = u, r0 = r * u, Size = Vector2.One * r * u * 2, PivotOffset = Vector2.One * r * u, Position = at - Vector2.One * r * u, MouseFilter = MouseFilterEnum.Ignore };
            float glow = m.r0 * 1.28f, face = m.r0 * Pic / Ring / 2;
            TextureRect Rect(string p, float half) => new() { Texture = ps.Pic(p), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Position = Vector2.One * (m.r0 - half), Size = Vector2.One * half * 2, PivotOffset = Vector2.One * half,
                MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
            m.AddChild(m.Light = Rect("glow", glow)); m.Light.Modulate = new Color(1, 1, 1, 0);
            m.AddChild(m.Face = Rect(pic, face));
            host.AddChild(m);
            return m;
        }

        /// Goes to `at` (screen) and radius `r`, shining or not, `alpha` seen.
        public void Go(Vector2 at, float r, double dur, bool shine = false, float alpha = 1, Tween.TransitionType how = Tween.TransitionType.Cubic)
        {
            move?.Kill(); move = CreateTween().SetParallel();
            move.TweenProperty(this, "position", at - PivotOffset, dur).SetTrans(how).SetEase(Tween.EaseType.Out);
            move.TweenProperty(this, "scale", Vector2.One * (r * u / r0), dur).SetTrans(how).SetEase(Tween.EaseType.Out);
            move.TweenProperty(this, "modulate:a", alpha, dur);
            move.TweenProperty(Light, "modulate:a", shine ? 0.9f : 0f, dur);
        }
        /// Turns over onto another face.
        public Tween Flip(Texture2D to, System.Action? half = null)
        {
            var f = CreateTween();
            f.TweenProperty(Face, "scale:x", 0f, 0.12);
            f.TweenCallback(Callable.From(() => { Face.Texture = to; half?.Invoke(); }));
            f.TweenProperty(Face, "scale:x", 1f, 0.12);
            return f;
        }
    }

    // ---------------------------------------------------------------- the call

    /// Returns true when you won the call.
    async Task<bool> PreRps(PreScreen ps)
    {
        var mid = new Vector2(W / 2, 0); Vector2 On(float y) => mid + new Vector2(0, CallY(y));
        float gap = Math.Min(470 * U, W * 0.3f);
        ps.Head = CallWord(ps.Root, CallRival, Tone.NightGold, 56, 40); ps.You = CallWord(ps.Root, "YOU", Tone.Day, 1152, 40);
        for (int round = 0; round < 5; round++)
        {
            var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
            ps.Root.AddChild(layer);
            var title = CallWord(layer, "CHOOSE YOUR SIGN", Tone.Day, 664, 30);
            var tcs = new TaskCompletionSource<int>();
            var mine = new List<Medal>(); var theirs = new List<Medal>(); var names = new List<Label>();
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                Vector2 me = On(880) + new Vector2((i - 1) * gap, 0), them = On(320) + new Vector2((i - 1) * gap, 0);
                var m = Medal.On(layer, ps, "gold_" + RpsFiles[i], me, 140, U); var t = Medal.On(layer, ps, "silver_seal", them, 140, U);
                var n = CallWord(layer, RpsNames[i], Tone.Day, 1074, 36, me.X, gap * 0.96f);
                m.MouseFilter = MouseFilterEnum.Stop; m.MouseDefaultCursorShape = CursorShape.PointingHand;
                // pointed at: it grows and shines
                m.MouseEntered += () => { if (tcs.Task.IsCompleted) return; Sfx("G_rps_hover"); m.Go(me, 158, 0.14, true); Paint(n, Tone.DayGold); };
                m.MouseExited += () => { if (tcs.Task.IsCompleted) return; m.Go(me, 140, 0.14); Paint(n, Tone.Day); };
                m.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && tcs.TrySetResult(k)) Sfx("G_rps_pick"); };
                foreach (var c in new CanvasItem[] { m, t, n }) { c.Modulate = new Color(1, 1, 1, 0); c.CreateTween().TweenProperty(c, "modulate:a", 1f, 0.2).SetDelay(0.05 * i); }
                mine.Add(m); theirs.Add(t); names.Add(n);
            }
            int you = await R3Choice(tcs, 11, new Random().Next(3));
            tcs.TrySetResult(you);
            foreach (var m in mine) m.MouseFilter = MouseFilterEnum.Ignore;
            // LAN: both sides send their sign and wait for the other's
            if (Lan.On)
            {
                Lan.Link!.Send(new LanLink.Msg { T = "rps", P = you, Turn = round });
                title.QueueFree(); title = CallWord(layer, Lang.F("{0} IS CHOOSING", CallRival), Tone.Night, 528, 30);
                mine[you].Go(On(880) + new Vector2((you - 1) * gap, 0), 158, 0.14, true); Paint(names[you], Tone.DayGold);
            }
            int them2 = Lan.On ? Math.Clamp((await CallHear("rps")).P, 0, 2) : devRps == "" ? RivalDraws(3) : (you + (devRps == "lose" ? 1 : 2)) % 3;
            // known: kept at once in the Gauntlet and a tournament, or closing the game here would play it again
            if (!Lan.On && you != them2) { if (RpsBeats(you, them2)) Session.Called(1); else { ps.RivalFirst = RivalDraws(2) == 0; Session.Called(ps.RivalFirst.Value ? 3 : 2); } }
            CallFade(title, 0, 0.15);
            for (int i = 0; i < 3; i++)
            {
                CallFade(names[i], 0, 0.2);
                if (i != you) CallFade(mine[i], 0, 0.2);
                if (i != them2) CallFade(theirs[i], 0, 0.2);
            }
            // both signs meet on the rift: yours rises out of the day, theirs comes down out of the night
            var a = mine[you]; var r = theirs[them2];
            Sfx("G_rps_rise");
            a.Go(On(835), 222, 0.36); r.Go(On(365), 222, 0.36);
            await Wait(0.45);
            r.Flip(ps.Pic("silver_" + RpsFiles[them2]), () => Sfx("G_rps_flip"));
            await Wait(0.4);
            PreBurst(ps); Sfx("G_rps_clash"); CallSparks(ps, H / 2);
            await Wait(0.25);
            if (you == them2)
            {
                a.Go(On(900), 180, 0.2); r.Go(On(300), 180, 0.2);
                var w = CallWord(layer, "DRAW · AGAIN", Tone.NightGold, 604, 74); w.AddThemeConstantOverride("outline_size", (int)(26 * U)); FadeIn(w, 0.2f);
                Sfx("G_rps_draw");
                await Wait(1.3);
                CallFade(layer, 0, 0.2); await Wait(0.2);
                layer.QueueFree();
                continue;
            }
            bool win = RpsBeats(you, them2);
            // the winner's side pushes the rift away, their sign grows, the other falls back into its half
            PreRift(ps, win ? 1 - 330 / 1200f : 1 - 870 / 1200f, 0.5);
            CallFade(ps.Head, 0, 0.12); CallFade(ps.You, 0, 0.12);
            var (up, down) = win ? (a, r) : (r, a);
            up.Go(On(win ? 640 : 560), 262, 0.5, win); down.Go(On(win ? 170 : 1030), 104, 0.5, false, 0.6f);
            Sfx(win ? "G_rps_win" : "G_rps_lose");
            await Wait(0.15);   // the names are gone: a long one stood where the line comes
            FadeIn(CallWord(layer, win ? "YOU WIN THE CALL" : Lang.F("{0} WINS THE CALL", CallRival), win ? Tone.DayGold : Tone.NightGold, win ? 996 : 126, 66), 0.25f, new Vector2(0, win ? 16 : -16));
            await Wait(1.6);
            if (win) CallFade(layer, 0);
            else   // the signs stay up while they choose
            {
                foreach (var m in new[] { a, r }) m.Reparent(ps.Root);
                (ps.Mine, ps.Theirs) = (a, r); CallFade(layer, 0);
            }
            await Wait(0.35);
            layer.QueueFree();
            return win;
        }
        CallFade(ps.Head, 0); CallFade(ps.You, 0);
        return !Lan.On || Lan.First == Lan.Seat;   // five draws: you (LAN: the host's coin)
    }

    void CallSparks(PreScreen ps, float y) => ps.Root.AddChild(new CpuParticles2D { Position = new Vector2(W / 2, y), Amount = 60, Lifetime = 0.8, OneShot = true, Emitting = true, Explosiveness = 0.95f, EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
        EmissionRectExtents = new Vector2(W * 0.16f, 6), Spread = 180, Gravity = new Vector2(0, 160), InitialVelocityMin = 40, InitialVelocityMax = 360 * U, ScaleAmountMin = 2, ScaleAmountMax = 5 * U + 1, Color = new Color(1f, 0.86f, 0.5f) });

    /// You won: 1 (first) lies in the day below, 2 (second) in the night above. Pointing at a half pushes the rift away from it; a press takes it.
    async Task<bool> PrePick(PreScreen ps)
    {
        var layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
        ps.Root.AddChild(layer);
        PreRift(ps, 0.5f, 0.3);
        Vector2 On(float y) => new(W / 2, CallY(y));
        float[] at = { 834, 222 };   // first, second
        var medal = new[] { Medal.On(layer, ps, "gold_1", On(at[0]), 140, U), Medal.On(layer, ps, "silver_2", On(at[1]), 140, U) };
        var word = new[] { CallWord(layer, "GO FIRST", Tone.Day, 1034, 56), CallWord(layer, "GO SECOND", Tone.Night, 422, 56) };
        var line = new[] { CallWord(layer, "YOU OPEN THE DUEL", Tone.Day, 1094, 26), CallWord(layer, Lang.F("{0} OPENS THE DUEL", CallRival), Tone.Night, 482, 26) };
        var head = CallWord(layer, "YOU WON THE CALL · CHOOSE", Tone.NightGold, 38, 26);
        FadeIn(layer, 0.25f);
        int hover = -1;
        var tcs = new TaskCompletionSource<int>();
        layer.GuiInput += e =>
        {
            if (tcs.Task.IsCompleted) return;
            if (e is InputEventMouseMotion mm)
            {
                int h = mm.Position.Y > H / 2 ? 0 : 1;
                if (h == hover) return;
                hover = h;
                PreRift(ps, h == 0 ? 0.55f : 0.45f, 0.3);
                for (int i = 0; i < 2; i++) { medal[i].Go(On(at[i]), i == h ? 158 : 140, 0.2, i == h && i == 0); Paint(word[i], i == h ? i == 0 ? Tone.DayGold : Tone.NightGold : i == 0 ? Tone.Day : Tone.Night); }
                Sfx("G_rps_lean");
            }
            else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) tcs.TrySetResult(mb.Position.Y > H / 2 ? 0 : 1);
        };
        int pick = await R3Choice(tcs, 12, 0);
        tcs.TrySetResult(pick);
        if (Lan.On) Lan.Link!.Send(new LanLink.Msg { T = "first", First = pick == 0 ? Lan.Seat : 1 - Lan.Seat });
        layer.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var n in new CanvasItem[] { head, word[0], word[1], line[0], line[1], medal[1 - pick] }) CallFade(n, 0, 0.25);
        medal[pick].Reparent(ps.Root);
        await PreFlood(ps, medal[pick], pick == 0);
        layer.QueueFree();
        return pick == 0;
    }

    /// The rival won: they choose while both signs stay up.
    async Task<bool> PreRivalPicks(PreScreen ps)
    {
        PreRift(ps, 0.5f, 0.3);
        Vector2 On(float y) => new(W / 2, CallY(y));
        ps.Theirs?.Go(On(270), 140, 0.35); ps.Mine?.Go(On(930), 140, 0.35);
        CallFade(ps.Head, 1); CallFade(ps.You, 1);
        string says = Lang.F("{0} IS CHOOSING", CallRival);
        var w = CallWord(ps.Root, says + "...", Tone.Night, 488, 46); w.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping; FadeIn(w, 0.25f);
        var heard = Lan.On ? CallHear("first") : null;   // LAN: the opponent's choice
        for (int i = 0; i < 6 || heard is { IsCompleted: false }; i++) { w.VisibleCharacters = says.Length + i % 3 + 1; await Wait(0.25); }
        bool rivalFirst = heard != null ? (await heard).First != Lan.Seat : ps.RivalFirst ?? RivalDraws(2) == 0;
        foreach (var n in new CanvasItem?[] { w, ps.Theirs, ps.Mine, ps.Head, ps.You }) CallFade(n, 0, 0.25);
        // like your own pick (2026-12-04): the side you play floods the screen, day when you open, night when they do
        var m = Medal.On(ps.Root, ps, rivalFirst ? "silver_2" : "gold_1", On(rivalFirst ? 270 : 930), 140, U); m.Modulate = new Color(1, 1, 1, 0);
        await PreFlood(ps, m, !rivalFirst);
        foreach (var n in new Node?[] { w, ps.Theirs, ps.Mine }) n?.QueueFree();
        return !rivalFirst;
    }

    /// Called before the game was closed (Session.Call): you still choose if you had won it, else it is shown as it was decided.
    async Task<bool> PreCalled(PreScreen ps, int call)
    {
        if (call == 1) return await PrePick(ps);
        bool first = call == 2;
        await PreFlood(ps, Medal.On(ps.Root, ps, first ? "gold_1" : "silver_2", new Vector2(W / 2, CallY(first ? 930 : 270)), 140, U), first);
        return first;
    }

    /// Your side floods the whole screen, your number stands in the middle with who opens the duel under it.
    async Task PreFlood(PreScreen ps, Medal m, bool first)
    {
        Sfx("G_rps_choose");
        PreBurst(ps); PreRift(ps, first ? 1.15f : -0.15f, 0.55);
        m.Go(new Vector2(W / 2, CallY(480)), 250, 0.45, first);
        var w = CallWord(ps.Root, first ? "YOU GO FIRST" : "YOU GO SECOND", first ? Tone.DayGold : Tone.NightGold, 850, 84);
        var l = CallWord(ps.Root, first ? "YOU OPEN THE DUEL" : Lang.F("{0} OPENS THE DUEL", CallRival), first ? Tone.Day : Tone.Night, 936, 30);
        FadeIn(w, 0.35f, new Vector2(0, 16)); FadeIn(l, 0.45f, new Vector2(0, 16));
        ps.Last.AddRange(new CanvasItem[] { m.Light, m.Face, w, l });
        await Wait(1.3);
    }

    /// Off to the duel: a crack runs across the screen and through medal and words, and its two halves slide apart onto the
    /// field (PreBgCode). `opened`: the field is in view.
    async Task PreEnter(PreScreen ps, System.Action? opened = null)
    {
        // a pick already flooded the screen with its side: it stays (playtest 2026-12-04: it snapped back to two halves)
        if (ps.Rift is > 0 and < 1) { PreRift(ps, 0.5f, 0.35); await Wait(0.4); }
        // The table's first frames are long ones (pictures uploaded, pipelines made) and must not eat the tear: it starts
        // after three smooth frames in a row, or a second at the latest.
        ulong t0 = Time.GetTicksMsec(), last = t0;
        for (int smooth = 0; smooth < 3 && last - t0 < 1000;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ulong now = Time.GetTicksMsec();
            smooth = now - last < 36 ? smooth + 1 : 0;   // 36: phones set to 30 FPS too
            last = now;
        }
        var mats = new List<ShaderMaterial> { ps.Bg };
        var halves = new[] { 1f, -1f }.Select(side => Shade(PreWordCode, ("side", side), ("height", H))).ToArray(); mats.AddRange(halves);
        foreach (var n in ps.Last)
        {
            // the medal is drawn larger than it was made: its halves must move by screen heights, not by its own
            float k = n.GetGlobalTransform().Scale.Y; var (up, down) = (halves[0], halves[1]);
            if (Math.Abs(k - 1) > 0.01f) { (up, down) = (Shade(PreWordCode, ("side", 1f), ("height", H / k)), Shade(PreWordCode, ("side", -1f), ("height", H / k))); mats.Add(up); mats.Add(down); }
            var twin = (CanvasItem)n.Duplicate();
            n.AddSibling(twin); n.Material = up; twin.Material = down;
        }
        Sfx("G_rps_enter");
        R3Tween(ps.Bg, "tear", 0, 1, 0.28);
        await Wait(0.3);
        ps.Root.MouseFilter = MouseFilterEnum.Ignore;
        var sparks = new CpuParticles2D { Position = new Vector2(W / 2, H / 2), Amount = 90, Lifetime = 0.9, OneShot = true, Explosiveness = 0.8f, EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(W / 2, 6),
            Spread = 180, Gravity = new Vector2(0, 420), InitialVelocityMin = 60, InitialVelocityMax = 420, ScaleAmountMin = 2, ScaleAmountMax = 4.5f, Color = new Color(1f, 0.86f, 0.55f) };
        ps.Root.AddChild(sparks);
        ps.Root.CreateTween().TweenMethod(Callable.From<float>(k => { foreach (var m in mats) m.SetShaderParameter("gap", k); }), 0f, 0.62f, 0.95).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        await Wait(0.45);
        FieldTitle("DUEL START", 0, RivalPanels.Gold, 120);
        await Wait(0.4);
        opened?.Invoke();
        await Wait(0.5);
        ps.Root.Visible = false;
    }
}
