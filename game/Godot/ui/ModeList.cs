using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// A list of modes (2026-12-26), the step before a mode, which used to look like two different games: the main menu's
/// words in full-width rows, over the painting of the mode you are about to enter, washed out. The picked row is a gold band
/// that runs into the rift; beyond it that mode's name, rule, reward and one button. Going in clears the wash and the mode's own
/// screen takes over in the same place. PC and phone share all of it. On a PC the mouse picks and a click goes; on a phone the
/// first tap picks, the second one goes. Used by DUEL (DuelModes) and LAN DUEL (LanModes).
/// Only the picked mode's painting is in memory; the old one stays until the next is read, and fades into it.
public abstract partial class ModeList : RiftMenu
{
    protected override string? MusicPath => Md("solo_gate");
    /// A row: its word; `Place` = the painting behind it.
    protected abstract (string Name, string Place)[] Rows { get; }
    /// The words beyond the rift: today's rule over the line, the reward, a line over the button (null = none), the button.
    protected abstract (string? Today, string Line, string? Reward, string? Foot, string Button) Tell(int i);
    /// Where you were: coming back finds its row and its painting again.
    protected abstract int Picked { get; set; }
    protected abstract string Head { get; }
    /// Whose place lies beyond the rift behind the poster wall.
    protected abstract string Rival { get; }
    protected override int ItemCount => Rows.Length;

    // the paper and the night over the painting, and the rift; `clear` 1 = all of the painting
    const string VeilCode = @"shader_type canvas_item;
uniform float clear = 0.0;
uniform vec2 words;   // the words beyond the rift: their middle and half their height, darker behind them
" + CrackFn + @"
void fragment() {
  vec2 uv = SCREEN_UV; float d = crack_d(uv, TIME); vec3 c; float a;
  if (d < 0.0) {
    c = mix(vec3(0.982, 0.975, 0.955), vec3(0.945, 0.93, 0.895), smoothstep(0.1, 0.9, uv.x));
    a = uv.x < 0.26 ? mix(0.9, 0.84, uv.x / 0.26) : mix(0.84, 0.44, min((uv.x - 0.26) / 0.38, 1.0));
  } else {
    c = vec3(0.02, 0.027, 0.11);
    a = 0.56 + 0.29 * smoothstep(1.7, 0.7, abs(uv.y - words.x) / words.y);
  }
  a *= 1.0 - clear;
  float line = clamp(exp(-abs(d) * 230.0) * 1.4, 0.0, 1.0) * (1.0 - clear);
  COLOR = vec4(mix(c, vec3(1.0), line), max(a, line));
}";
    // the picked row, from the screen's left edge into the rift; its rect has PAD of glow above and below
    const string BandCode = @"shader_type canvas_item;
uniform float pad;   // share of the height, each side
" + CrackFn + @"
void fragment() {
  float d = crack_d(SCREEN_UV, TIME), y = (UV.y - pad) / (1.0 - 2.0 * pad);
  vec3 c = mix(vec3(1.0, 0.89, 0.604), vec3(0.937, 0.714, 0.282), smoothstep(0.0, 0.55, y)); c = mix(c, vec3(0.788, 0.541, 0.149), smoothstep(0.55, 1.0, y));
  float t = fwidth(y); c = mix(c, vec3(1.0, 0.95, 0.8), step(y, 2.0 * t)); c = mix(c, vec3(0.541, 0.36, 0.08), step(1.0 - 2.0 * t, y));
  float off = max(-y, y - 1.0) * (1.0 - 2.0 * pad) / pad;
  COLOR = vec4(off > 0.0 ? vec3(1.0, 0.71, 0.18) : c, (off > 0.0 ? 0.55 * pow(max(1.0 - off, 0.0), 2.0) : 1.0) * step(d, 0.0) * COLOR.a);
}";

    protected bool ph, leaving;
    Control list = null!, night = null!;
    ShaderMaterial veil = null!;
    ColorRect band = null!;
    readonly List<Label> names = new();
    float y0, step;
    protected static int ahead;              // tests: the rule of a later day
    protected static Modes.Rule TodaysRule => Modes.Today(DateTime.Today.AddDays(ahead));

    protected void Lay()
    {
        ph = TouchInput.Phone;
        Rift(ph ? 0.6f : 0.672f, ph ? 0.55f : 0.609f);
        HideGround();
        AddChild(stage = new Control { Name = "Stage", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        veil = new ShaderMaterial { Shader = ShaderOf(VeilCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("words", ph ? new Vector2(0.32f, 0.19f) : new Vector2(0.43f, 0.15f));
        AddChild(new ColorRect { Name = "Veil", Size = new Vector2(W, H), Material = veil, MouseFilter = MouseFilterEnum.Ignore });

        AddChild(list = new Control { Name = "List", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        float x0 = ph ? 72 : 100 * W / 1920, fs = ph ? 33 : 45 * H / 1200;
        bool few = Rows.Length <= 6;   // LAN's six: taller rows
        if (few) fs = ph ? 37 : 50 * H / 1200;
        y0 = ph ? 100 : (few ? 206 : 158) * H / 1200; step = ph ? Math.Min(100, (H - y0 - 12) / Rows.Length) : (few ? 140 : 99) * H / 1200;
        float pad = step * 0.3f;
        list.AddChild(band = new ColorRect { Name = "Band", Size = new Vector2(CrackX(0) + 40, step + 2 * pad), MouseFilter = MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = ShaderOf(BandCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("pad", pad / (step + 2 * pad)) });
        for (int i = 0; i < Rows.Length; i++)
        {
            int k = i; float y = y0 + i * step, end = Math.Min(CrackX(y), CrackX(y + step)) - 0.012f * H;
            var row = new Control { Name = $"Row{i}", Position = new Vector2(0, y), Size = new Vector2(end, step) };
            list.AddChild(row);
            names.Add(Exact(row, Rows[i].Name, Title, fs, Ink, new Rect2(x0, 0, end - x0 - 24, step), HorizontalAlignment.Left));
            if (ph) Click(row, () => { if (leaving) return; if (Focus == k) Choose(k); else SetFocus(k); });
            else Hook(row, i);
        }
        TopBack(this, Head);
        night = new Control { Name = "Night", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        night.SetMeta("dark", true);
        AddChild(night);

        SetFocus(Picked);
        shown = Place(Picked); Paint(shown);    // the first one at once, behind the transition
    }

    protected override void OnFocus(int old, int now)
    {
        if (leaving || now < 0 || now >= names.Count) return;   // a hover that lands while the list is still being built
        Picked = now;
        for (int i = 0; i < names.Count; i++) names[i].AddThemeColorOverride("font_color", i == now ? new Color(0.09f, 0.07f, 0.04f) : Ink with { A = 0.86f });
        float at = y0 + now * step - (band.Size.Y - step) / 2;
        if (old < 0) band.Position = new Vector2(0, at);
        else Ink_.Only(this, band).TweenProperty(band, "position:y", at, 0.12).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        foreach (var c in night.GetChildren()) { night.RemoveChild(c); c.QueueFree(); }
        Words(now);
        rest = 0;
    }

    // ---------------------------------------------------------------- the dark side


    void Words(int i)
    {
        var (today, rule, reward, foot, button) = Tell(i);
        float u = ph ? 1 : H / 1200, l = CrackX(0) + (ph ? 24 : 26 * u), w = W - (ph ? 28 : 34 * u) - l, mid = l + w / 2;
        var dusk = new Color(0.024f, 0.031f, 0.125f);
        Label Line(string s, float size, Color c, float y, float h, Font f, bool wrap = false)
        {
            if (!wrap) return Edged(Exact(night, s, f, size, c, new Rect2(l, y, w, h)), dusk, ph ? 7 : 9);
            int n = (int)MathF.Round(size); string said = Lang.Tr(s);
            while (n > 16 && f.GetMultilineStringSize(said, HorizontalAlignment.Center, w, n).Y * 1.12f > h) n--;
            // lines of about the same length: the narrowest box that needs no line more
            float all = f.GetMultilineStringSize(said, HorizontalAlignment.Center, w, n).Y, bw = w;
            while (bw > w * 0.5f && f.GetMultilineStringSize(said, HorizontalAlignment.Center, bw - 8, n) is var q && q.Y <= all && q.X <= bw - 8) bw -= 8;
            var t = Kit.Put(night, s, f, n, c, new Vector2(mid - bw / 2, y), new Vector2(bw, h), HorizontalAlignment.Center, wrap: true);
            t.Size = new Vector2(bw, h); t.MouseFilter = MouseFilterEnum.Ignore;
            return Edged(t, dusk, ph ? 7 : 9);
        }
        float Tall(string s, float size, Font f) => f.GetMultilineStringSize(Lang.Tr(s), HorizontalAlignment.Center, w, (int)MathF.Round(size)).Y * 1.12f;
        float low = ph ? 600 * H / 720 : 1054 * u, bh = ph ? CH : 86 * u, top = ph ? 96 : 340 * u;
        Line(Rows[i].Name, ph ? 50 : 60 * u, GoldLight, top, ph ? 66 : 80 * u, Title);
        Hair(night, new Vector2(mid - (ph ? 45 : 60 * u), top + (ph ? 78 : 96 * u)), ph ? 90 : 120 * u, GoldC, 2);
        float y = top + (ph ? 98 : 126 * u), fs = ph ? 28 : 32 * u, gap = ph ? 26 : 34 * u, room = low - (ph ? 50 : 60 * u) - y;
        if (today != null) { Line(Lang.Tr("TODAY:  ") + Lang.Tr(today), fs, Colors.White, y, fs * 1.5f, Title); y += fs * 1.6f; room -= fs * 1.6f; }
        float pay = reward == null ? 0 : Tall(reward, fs * 0.94f, Body), say = Math.Min(Tall(rule, fs, Body), room - gap - pay);
        Line(rule, fs, new Color(0.95f, 0.96f, 0.985f), y, say + 4, Body, true);
        if (reward != null) Line(reward, fs * 0.94f, GoldLight, y + say + gap, pay + 4, Body, true);
        if (foot != null) Line(foot, ph ? 24 : 27 * u, new Color(0.86f, 0.88f, 0.97f), low - (ph ? 44 : 52 * u), ph ? 36 : 40 * u, Body);
        float bw = Math.Min(ph ? 380 : 350 * u, w);
        Solid(night, new Rect2(mid - bw / 2, low, bw, bh), button, () => { if (!leaving) OnChoose(Focus); }, true);
    }

    // ---------------------------------------------------------------- the painting behind the list

    string Place(int i) => Rows[i].Place;
    /// Its own screen's rift, so that its painting lies here exactly as it does there.
    protected virtual (float Top, float Bottom) LineOf(string place) => place switch
    {
        "tower" or "desert" => ph ? (0.6f, 0.55f) : (0.67f, 0.61f), "observatory" => ObservatoryRift, "map" => ChallengeSelect.Line, "shop" => ph ? (0.5f, 0.451f) : (0.548f, 0.484f),
        _ => ph ? (0.6f, 0.55f) : (0.672f, 0.609f),
    };
    /// The pictures `place` needs, read on another thread before Paint takes them.
    string[] Files(string place) => place switch
    {
        "wall" => new[] { "regular/wall_day.jpg", $"regular/{Rival}_night.jpg" }, "shop" => new[] { "regular/shopwall_day.jpg", "regular/shopwall_night.jpg" },
        "observatory" => new[] { "day", "night" }.Select(n => $"observatory/{n}{(ph ? "_phone" : "")}.jpg").ToArray(),
        "hall" => new[] { "regular/hall_day.jpg", "regular/hall_night.jpg", "regular/hall_board.webp" },
        "tower" => new[] { "gauntlet/night.jpg" }, "desert" => new[] { "tournament/desert.jpg" },
        "map" => ChallengeSelect.Opening(W, H).Parts.Select(p => p.File["res://assets/".Length..]).ToArray(),
        _ => System.Array.Empty<string>(),
    };

    /// Lays `place` on the stage with the code of its own screen; its pictures go with it (each kit lets them go itself).
    void Paint(string place)
    {
        foreach (var c in stage!.GetChildren()) { stage.RemoveChild(c); c.QueueFree(); }
        var mine = (Top, Bottom); var ground = bg;
        (Top, Bottom) = LineOf(place);
        switch (place)
        {
            case "wall": Land("wall", Rival, halo: ph ? new Vector2(0.24f, 0.2f) : new Vector2(0.17f, 0.15f)); break;
            case "shop": Land("shopwall", "shopwall"); break;
            case "hall": ExamHall(); break;
            case "observatory": Observatory(stage); break;
            case "desert": Desert(BracketRows().Mid); break;
            case "tower":
                var (z, left) = TowerFit();
                Tower(z, left, false, light: ph ? new Vector2(0.36f, 0.3f) : new Vector2(0.23f, 0.15f)).Show(TowerLevel(Session.Profile.Gauntlet is { Over: false } g ? g.Index : 0, z));
                NightView(NightMid); break;
            case "map":
                var (look, parts) = ChallengeSelect.Opening(W, H);
                foreach (var (file, at) in parts)
                {
                    var p = Pic(stage, GD.Load<Texture2D>(file), at.Position, at.Size); p.Material = look;
                    p.TreeExiting += () => { if (p.Texture is { } t) { p.Texture = null; t.Dispose(); } };
                }
                break;
        }
        (Top, Bottom) = mine; bg = ground;
        Tilt(Top, Bottom);
    }
    /// The rift of everything on the stage.
    protected void Tilt(float top, float bottom)
    {
        foreach (var c in stage!.FindChildren("*", "CanvasItem", true, false).OfType<CanvasItem>()) if (c.Material is ShaderMaterial m) m.P("top", top).P("bottom", bottom);
    }

    protected string shown = "", coming = "";   // on the stage; being read ("" = nothing)
    double rest;                      // how long the pick has stood still
    Tween? fade;
    readonly List<Texture2D> read = new();

    /// Another place was picked: once the pick rests its painting is read, while the old one stays; then it lies under the old one,
    /// which fades away over it (user 2026-12-26: no blank paper in between), and is let go. Sweeping over the rows changes nothing.
    public override void _Process(double delta)
    {
        base._Process(delta);
        if (leaving || Focus < 0 || old != null) return;
        rest += Math.Min(delta, 0.05);   // a slow frame is not a rest
        string want = Place(Focus);
        if (coming != "")
        {
            if (Files(coming).Any(f => ResourceLoader.LoadThreadedGetStatus("res://assets/" + f) == ResourceLoader.ThreadLoadStatus.InProgress)) return;
            Take(); string got = coming; coming = "";
            if (got == want) Blend(got);
            Drop();
            return;
        }
        if (want == shown || rest < 0.09) return;
        coming = want;
        foreach (var f in Files(want)) ResourceLoader.LoadThreadedRequest("res://assets/" + f);
    }

    protected Control? old;   // the painting that is fading away, over the new one

    void Blend(string place)
    {
        old = stage;
        AddChild(stage = new Control { Name = "Next", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        MoveChild(stage, old!.GetIndex());
        Paint(place); shown = place;
        // drawn as one picture from here on (what a CanvasGroup does): a node's transparency never reaches the paintings' own shaders
        RenderingServer.CanvasItemSetCanvasGroupMode(old.GetCanvasItem(), RenderingServer.CanvasGroupMode.Transparent, 10, true, 10, false);
        fade = CreateTween();
        fade.TweenProperty(old, "self_modulate:a", 0f, 0.26).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        fade.TweenCallback(Callable.From(Gone));
    }
    void Gone()
    {
        if (old == null) return;
        fade?.Kill(); RemoveChild(old); old.QueueFree(); old = null;   // its pictures go as it leaves the tree
        stage!.Name = "Stage";
    }
    void Take() { foreach (var f in Files(coming)) if (ResourceLoader.LoadThreadedGet("res://assets/" + f) is Texture2D t) read.Add(t); }
    /// The kit holds its own by now; what it did not take goes.
    void Drop() { foreach (var t in read) if (!Held(t)) t.Dispose(); read.Clear(); }
    bool Held(Texture2D t) => shown != "" && Files(shown).Contains(t.ResourcePath["res://assets/".Length..]);

    public override void _ExitTree()
    {
        if (coming != "") { Take(); shown = ""; Drop(); coming = ""; }
        base._ExitTree();
    }

    /// Into a mode: the rift tears open, as from every other screen (user 2026-12-26; it only melted over before).
    protected void Enter(string scene) { leaving = true; Transition.Go(this, scene); }
}
