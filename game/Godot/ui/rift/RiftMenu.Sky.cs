using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The open sky, the look of the MAIN MENU (user's picks 2026-12-27): day on the left, a starry night on the right, each in the main colour of the
/// random card that stands in it. The picked word shines gold in an opening of the rift; a question stands in a wide one. The sky lies in the rift's
/// own shader, so the loading screen, the intro and the menu are one picture. `skyward` puts this place's questions and quiet buttons into the
/// shared functions (Ask, CloseToast, Solid). Cloud shapes, cup and the cards' colours: tools/regular_map/sky.py.
public abstract partial class RiftMenu
{
    protected bool skyward;
    protected static readonly Color DayInk = new(0.078f, 0.141f, 0.243f), DayEdge = new(0.957f, 0.98f, 1), NightInk = new(0.95f, 0.957f, 1), SkyNight = new(0.047f, 0.055f, 0.165f);
    static IEnumerable<string> SkyPictures() { yield return "res://assets/regular/sky.webp"; yield return "res://assets/regular/sky_cup.webp"; }

    // ---------------------------------------------------------------- the ground

    // BgCode's rift, line for line: with `smoke` 0 and `reveal` 0 (the loading screen, the intro before it strikes) both draw the same picture.
    const string SkyCode = @"shader_type canvas_item;
uniform sampler2D clouds : filter_linear, repeat_disable;   // sky.webp: red how much, green how lit; the day's part, then the night's
uniform vec4 part = vec4(0.0, 0.0, 1.0, 1.0);               // of the 1920 x 1200 painting
uniform vec3 day0; uniform vec3 day1; uniform vec3 day2; uniform vec3 day_shade;
uniform vec3 night0; uniform vec3 night1; uniform vec3 night2; uniform vec3 night3; uniform vec3 night_lit; uniform vec3 night_shade; uniform vec3 night_glow; uniform float glow = 0.7;
uniform vec4 halo_l : source_color = vec4(0.85, 0.75, 0.55, 1.0); uniform vec4 halo_d : source_color = vec4(0.7, 0.72, 0.8, 1.0);
uniform float draw = 1.0; uniform float reveal = 1.0; uniform float smoke = 1.0; uniform float burst = 0.0;   // the intro's, as in BgCode
" + CrackFn + @"
float round_(vec2 p, vec2 at, float r) { vec2 q = (p * vec2(1920.0, 1200.0) - at) * vec2(1.0, 1.15) / r; return exp(-dot(q, q) * 2.2); }
vec3 day(vec2 p) {
  vec3 c = p.y < 0.45 ? mix(day0, day1, p.y / 0.45) : mix(day1, day2, (p.y - 0.45) / 0.55);
  c = mix(c, vec3(1.0, 0.996, 0.965), round_(p, vec2(376.0, 690.0), 760.0) * 0.75);
  vec2 k = texture(clouds, vec2(clamp(p.x, 0.001, 0.638) / 1.24, p.y)).rg;
  return mix(c, mix(day_shade, vec3(1.0, 0.996, 0.98), k.g), k.r);
}
vec3 night(vec2 p, float star) {
  vec3 c = p.y < 0.4 ? mix(night0, night1, p.y / 0.4) : p.y < 0.78 ? mix(night1, night2, (p.y - 0.4) / 0.38) : mix(night2, night3, (p.y - 0.78) / 0.22);
  c = mix(c, night_glow, round_(p, vec2(1530.0, 750.0), 690.0) * glow) + star * smoothstep(0.95, 0.6, p.y);
  vec2 k = texture(clouds, vec2((0.64 + clamp(p.x - 0.4, 0.002, 0.599)) / 1.24, p.y)).rg;
  return mix(c, mix(night_shade, night_lit, k.g), k.r);
}
void fragment() {
  vec2 uv = UV; float t = TIME; float d = crack_d(uv, t); bool cover = COLOR.r < 0.5;   // a black rect: only the night and the rift, over a picture on the day side (WHAT'S NEW)
  float lit_side = step(d, 0.0) * smoothstep(-reveal * 3.2 - 0.001, -reveal * 3.2 + 0.08, d);
  float star = step(0.998, h21(floor(uv * vec2(900.0, 560.0)))) * 0.7 * (0.4 + 0.4 * sin(t + uv.x * 70.0));
  vec2 p = part.xy + uv * part.zw; vec3 c = vec3(0.008, 0.008, 0.012) + star;
  if (d >= 0.0 && smoke > 0.0) c = mix(c, night(p, star), smoke);
  if (lit_side > 0.0) c = mix(c, day(p), lit_side);
  vec3 side = mix(d < 0.0 ? halo_l.rgb : halo_d.rgb, vec3(0.79, 0.8, 1.0), smoke);
  c += halo_d.rgb * exp(-max(d, 0.0) * 12.0) * 0.22 * step(0.0, d) * draw * mix(1.0, 0.45, smoke);
  float core = (1.0 + burst * 2.5) * exp(-abs(d) * max(420.0 - 170.0 * smoke - 300.0 * burst, 60.0)) * (0.9 + 0.1 * n1(t * 6.0 + uv.y * 3.0));
  float halo = exp(-abs(d) * max(34.0 - 22.0 * burst, 10.0)) * (0.35 + burst * 2.0) * (d < 0.0 ? 0.45 : 1.0);
  float torn = smoothstep(draw * 1.15, draw * 1.15 - 0.06, uv.y);
  float tip = exp(-pow((uv.y - draw * 1.15) * 30.0, 2.0)) * step(draw, 0.99) * step(0.001, draw);
  c += (vec3(1.0) * core * mix(1.3, 1.7, smoke) + side * halo * 0.5) * torn + vec3(1.0, 0.95, 1.0) * tip * exp(-abs(d) * 30.0) * 2.0;
  c = mix(c, vec3(1.0), clamp(smoothstep(0.0044, 0.0024, abs(d)) + exp(-abs(d) * 95.0) * 0.55, 0.0, 1.0) * smoke * torn);
  COLOR = vec4(c + (h21(uv * 977.0) - 0.5) * 0.008 * smoke, 1.0);
  if (cover && d < 0.0) COLOR = vec4(1.0, 1.0, 1.0, clamp(smoothstep(0.0044, 0.0024, -d) + exp(d * 95.0) * 0.55, 0.0, 1.0));   // above: a grain, or the wide soft shades show steps
}";

    /// The ten colours of a sky. `day` / `night`: the hues it is mixed from; null = the plain blue one (the starter pick).
    static Color[] SkyOf(float? day, float? night)
    {
        static Color C(float h, float s, float v) => Color.FromHsv(Mathf.PosMod(h, 1), s, v);
        Color d0 = new(0.373f, 0.651f, 0.863f), d1 = new(0.663f, 0.827f, 0.933f), d2 = new(0.965f, 0.937f, 0.878f), ds = new(0.69f, 0.792f, 0.886f);
        if (day is { } h) (d0, d1, d2, ds) = (C(h, 0.5f, 0.93f), C(h, 0.27f, 0.98f), new Color(1, 0.98f, 0.94f), C(h, 0.26f, 0.93f));
        Color n0 = new(0.043f, 0.051f, 0.157f), n1 = new(0.09f, 0.11f, 0.29f), n2 = new(0.165f, 0.155f, 0.37f), n3 = new(0.227f, 0.173f, 0.4f), lit = new(0.486f, 0.455f, 0.745f), sh = new(0.078f, 0.078f, 0.22f), gl = new(0.424f, 0.439f, 0.808f, 0.62f);
        if (night is > 0.045f and < 0.26f)   // gold, orange, yellow: their own dark is brown or olive, so they glow over a plum evening
            (n1, n2, n3, lit, sh, gl) = (new(0.165f, 0.122f, 0.337f), new(0.361f, 0.192f, 0.408f), new(0.541f, 0.275f, 0.408f), new(0.839f, 0.588f, 0.667f), new(0.173f, 0.094f, 0.275f), new(0.965f, 0.69f, 0.439f, 0.5f));
        else if (night is { } k) (n1, n2, n3, lit, sh, gl) = (new Color(0.102f, 0.11f, 0.298f).Lerp(C(k, 0.75f, 0.42f), 0.35f), C(k, 0.74f, 0.46f), C(k, 0.66f, 0.66f), C(k, 0.42f, 0.86f), C(k, 0.8f, 0.26f), C(k, 0.68f, 0.86f) with { A = 0.7f });
        return new[] { d0, d1, d2, ds, n0, n1, n2, n3, lit, sh, gl };
    }
    static readonly string[] SkyNames = { "day0", "day1", "day2", "day_shade", "night0", "night1", "night2", "night3", "night_lit", "night_shade", "night_glow" };
    Color[] sky = Array.Empty<Color>();
    void SkyPaint(Color[] c) { sky = c; for (int i = 0; i < c.Length; i++) bg.P(SkyNames[i], new Vector3(c[i].R, c[i].G, c[i].B)); bg.P("glow", c[^1].A); }

    /// Rift() with the sky as its ground, in the colours of these two cards.
    protected ColorRect OpenSky(float top, float bottom, CardData? day, CardData? night)
    {
        Rift(top, bottom); skyward = true; var r = (ColorRect)GetChild(GetChildCount() - 1);
        float s = Math.Max(W / 1920, H / 1200), w = W / (1920 * s), h = H / (1200 * s);
        r.Material = bg = new ShaderMaterial { Shader = S(ref skyShader, SkyCode) }.P("aspect", W / H).P("top", top).P("bottom", bottom).P("part", new Vector4((1 - w) / 2, (1 - h) / 2, w, h));
        Give(bg, "clouds", Stone("sky")); var m = bg; TreeExiting += () => m.P("clouds", default);
        SkyPaint(SkyOf(day == null ? null : SkyHues.Of(day.Idx), night == null ? null : SkyHues.Of(night.Idx)));
        return r;
    }
    /// The sky drifts into other colours (null = the plain blue one).
    protected void SkyTurns(CardData? day, CardData? night, double secs = 0.5) => SkyHued(day == null ? null : SkyHues.Of(day.Idx), night == null ? (float?)null : SkyHues.Of(night.Idx), secs);
    /// The same by hue; `deep`: how much darker the night is than a card's.
    protected void SkyHued(float? day, float? night, double secs = 0.5, float deep = 0)
    {
        var from = sky; var to = SkyOf(day, night).Select((c, i) => i < 4 ? c : c.Darkened(deep)).ToArray();
        Ink_.Only(this, bg).TweenMethod(Callable.From<float>(v => SkyPaint(from.Select((c, i) => c.Lerp(to[i], v)).ToArray())), 0f, 1f, secs);
    }
    static Shader? skyShader, tearShader, skyInk;

    // ---------------------------------------------------------------- words on the sky

    // the outline and the letters come one after the other: the outline is drawn in black, the letters in white
    const string SkyInkCode = @"shader_type canvas_item;
uniform float lit = 0.0; uniform float high = 60.0; uniform float letters = 46.0;
" + CrackFn + @"
varying vec4 ink; varying float y;
void vertex() { ink = COLOR; y = (VERTEX.y - high * 0.5) / letters + 0.5; }
void fragment() {
  float d = crack_d(SCREEN_UV, TIME); bool day = d < 0.0;
  vec3 plain = ink.r > 0.5 ? (day ? vec3(0.078, 0.141, 0.243) : vec3(0.95, 0.957, 1.0)) : day ? vec3(0.957, 0.98, 1.0) : vec3(0.047, 0.055, 0.165);
  float g = clamp((y - 0.15) / 0.7, 0.0, 1.0);
  vec3 gold = ink.r > 0.5 ? (g < 0.5 ? mix(vec3(1.0, 0.953, 0.753), vec3(0.961, 0.753, 0.298), g * 2.0) : mix(vec3(0.961, 0.753, 0.298), vec3(0.788, 0.525, 0.165), g * 2.0 - 1.0)) : vec3(0.102, 0.055, 0.063);
  plain = mix(plain, vec3(1.0), exp(-abs(d) * 75.0) * 0.8);   // the rift's light falls on them
  COLOR = vec4(mix(plain, gold, lit), COLOR.a);
}";
    /// A word across the rift: dark on the day, light on the night, each with an edge of the other. `lit` 1 = gold. As wide as its letters.
    protected Label SkyWord(Control host, string s, Font f, int size, Vector2 mid, int edge = 14, float room = 0)
    {
        float w = f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, size).X; while (room > 0 && w > room && size > 14) w = f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, --size).X;
        float h = size * 1.5f; var l = Kit.Put(host, s, f, size, Colors.White, mid - new Vector2(w / 2 + 10, h / 2), new Vector2(w + 20, h), HorizontalAlignment.Center);
        l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; if (l.Size.Y > h) l.Position = new Vector2(l.Position.X, mid.Y - l.Size.Y / 2);
        l.AddThemeColorOverride("font_outline_color", Colors.Black); l.AddThemeConstantOverride("outline_size", edge);
        l.Material = new ShaderMaterial { Shader = S(ref skyInk, SkyInkCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("high", l.Size.Y).P("letters", (float)size);
        return l;
    }
    /// Words that stay on the day side.
    protected static Label DayText(Control host, string s, Font f, float size, Rect2 r) => Edged(Exact(host, s, f, size, DayInk, r, HorizontalAlignment.Left), DayEdge with { A = 0.9f }, 11);

    // ---------------------------------------------------------------- the rift tears open

    const string TearCode = @"shader_type canvas_item;
uniform vec2 box; uniform vec2 span; uniform float open = 0.0; uniform float seed = 0.0; uniform vec2 bow = vec2(2.4, 1.15); uniform vec4 tint = vec4(0.0);
float h1(float x) { x = fract(x * 0.1031); x *= x + 33.33; x *= x + x; return fract(x); }
float h2(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float jag(float x) { float i = floor(x); return mix(h1(i), h1(i + 1.0), x - i) - 0.5; }   // straight from point to point: torn, not wavy
float wide() { return span.x * min(1.0, open * 1.35); }
float body(float x) { return 1.4 + span.y * open * pow(1.0 - pow(clamp(abs(x) / wide(), 0.0, 1.0), bow.x), bow.y); }
float rim(float x, float m) {
  float e = body(x), k = bow.x > 5.0 ? 1.7 : 1.0;
  return e + (jag((x + 4000.0) / 13.0 / k + seed * 7.0 + m * 91.0) * 12.0 + jag((x + 4000.0) / 41.0 / k + seed * 3.0 + m * 37.0) * 7.0) * min(1.0, e / 30.0);
}
void fragment() {
  vec2 p = (UV - 0.5) * box; float w = wide(), q = p.x / w;
  p.y -= 3.0 * sin(clamp(q, -1.0, 1.0) * 7.0 + seed);
  float m = p.y < 0.0 ? 0.0 : 1.0, e = rim(p.x, m), s = (rim(p.x + 1.5, m) - rim(p.x - 1.5, m)) / 3.0;
  float d = (abs(p.y) - e) / sqrt(1.0 + s * s);
  float s2 = (body(p.x + 6.0) - body(p.x - 6.0)) / 12.0, soft = (abs(p.y) - body(p.x)) / sqrt(1.0 + s2 * s2);   // the wide glow follows the shape, not every tooth
  if (abs(q) > 1.0) d = soft = length(vec2((abs(q) - 1.0) * w, max(abs(p.y) - 1.4, 0.0)));
  float y = abs(p.y) / (span.y + 8.0);
  vec3 c = mix(vec3(0.11, 0.102, 0.322), vec3(0.02, 0.024, 0.102), clamp(y, 0.0, 1.0));
  vec2 g = p / vec2(w, span.y * 0.9) - vec2(0.0, 0.2); c = mix(c, tint.rgb, tint.a * exp(-dot(g, g) * 3.0));
  vec2 cell = floor(p / 15.0), at = fract(p / 15.0) - 0.5; float k = h2(cell + seed * 13.0 + 200.0);
  c += step(0.93, k) * smoothstep(0.11, 0.03, length(at - (vec2(h2(cell + 7.0), h2(cell + 19.0)) - 0.5) * 0.6)) * (0.35 + 0.6 * h2(cell + 31.0)) * smoothstep(0.35, 0.75, tint.a > 0.0 ? 1.0 : y);
  float f = 0.92 + 0.08 * sin(TIME * 5.0 + p.x * 0.02), line = smoothstep(3.6, 2.2, abs(d)), near = exp(-abs(d) * 0.22) * 0.75 * f, far = exp(-max(soft, 0.0) * 0.075) * 0.55 * f * smoothstep(48.0, 20.0, soft);
  c = mix(c, vec3(1.0), clamp(near + line, 0.0, 1.0));
  float over = clamp(max(line, max(near, far)), 0.0, 1.0);
  vec3 light = mix(vec3(0.79, 0.8, 1.0), vec3(1.0), clamp(line + near, 0.0, 1.0));
  COLOR = d < 0.0 ? vec4(c, COLOR.a) : vec4(light, over * COLOR.a);
  COLOR.a *= smoothstep(0.0, 0.06, open);
}";
    /// An opening of the rift round `mid`, `half` wide and high to each side; closed until Tears() opens it. `board`: long and full, for a question.
    protected ColorRect Tear(Control host, Vector2 mid, Vector2 half, float seed, bool board = false)
    {
        var box = 2 * half + new Vector2(110, 120);
        var r = new ColorRect { Position = mid - box / 2, Size = box, MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            Material = new ShaderMaterial { Shader = S(ref tearShader, TearCode) }.P("box", box).P("span", half).P("seed", seed).P("bow", board ? new Vector2(7, 0.75f) : new Vector2(2.4f, 1.15f)).P("open", 0f) };
        if (board) { var g = sky[^1]; r.Mat().P("tint", new Vector4(g.R * 0.62f, g.G * 0.55f, g.B * 0.7f, 0.42f)); }
        host.AddChild(r); return r;
    }
    /// Tears it open (or shut), `with` runs along from 0 to 1.
    protected Tween Tears(ColorRect tear, bool open, Action<float>? with = null, double secs = 0)
    {
        var m = tear.Mat(); float from = (float)m.GetShaderParameter("open"), to = open ? 1 : 0; tear.Visible = true; var t = Ink_.Only(this, tear);
        t.TweenMethod(Callable.From<float>(v => { m.P("open", v); with?.Invoke(Math.Clamp(v, 0, 1)); }), from, to, secs > 0 ? secs : open ? 0.3 : 0.16).SetTrans(open ? Tween.TransitionType.Back : Tween.TransitionType.Quad).SetEase(open ? Tween.EaseType.Out : Tween.EaseType.In);
        if (!open) t.TweenCallback(Callable.From(() => tear.Visible = false));
        return t;
    }

    /// The gold cup: a prize waits.
    protected TextureRect SkyCup(Control host, Vector2 mid) => Pic(host, Stone("sky_cup"), mid - new Vector2(40, 38), new Vector2(80, 70));

    /// The other button of a question: night glass with a pale rim.
    Control NightKey(Control host, Rect2 r, string s, Action act)
    {
        var c = new Control { Position = r.Position, Size = r.Size, PivotOffset = r.Size / 2 }; host.AddChild(c); bool hov = false; int n = (int)(r.Size.Y / 2);
        c.Draw += () => c.DrawStyleBox(Box(hov ? new Color(0.2f, 0.21f, 0.45f, 0.95f) : new Color(0.04f, 0.043f, 0.14f, 0.88f), hov ? Colors.White : new Color(0.85f, 0.86f, 1), 2, n), new Rect2(Vector2.Zero, r.Size));
        Fit(c, s, Title, Math.Max(23, (int)(r.Size.Y * 0.34f)), 15, NightInk, new Rect2(16, 0, r.Size.X - 32, r.Size.Y));
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
        return c;
    }

    // ---------------------------------------------------------------- questions

    /// The words of the menu make room for a question, and come back.
    protected virtual void SkyClears(bool away) { }
    /// What the arrow keys and Enter go through while a question or the starter pick is open: (its control, what it does).
    protected readonly List<(Control C, Action Do)> keys = new();
    int keyAt = -1;
    protected void KeysOff() { keys.Clear(); keyAt = -1; }
    protected bool KeyMoves(InputEvent e)
    {
        if (keys.Count == 0) return false;
        int by = e.IsActionPressed("ui_right") || e.IsActionPressed("ui_down") ? 1 : e.IsActionPressed("ui_left") || e.IsActionPressed("ui_up") ? -1 : 0;
        if (by != 0) { if (keyAt >= 0) keys[keyAt].C.EmitSignal(Control.SignalName.MouseExited); keyAt = keyAt < 0 ? 0 : (keyAt + by + keys.Count) % keys.Count; keys[keyAt].C.EmitSignal(Control.SignalName.MouseEntered); return true; }
        if (!e.IsActionPressed("ui_accept") || keyAt < 0) return false;
        UiSound(true); keys[keyAt].Do(); return true;
    }

    ColorRect? askTear; Control? askWords;
    /// Opens the rift for a question of `half` this size: what is put on the returned control (its middle is 0, 0) shows as it opens.
    protected Control AskTear(Vector2 half, float? midY = null)
    {
        CloseToast(); SkyClears(true); KeysOff();
        var root = new Control { Name = "Sheet", Size = new Vector2(W, H), ZIndex = 15 }; root.SetMeta("dark", true); AddChild(root); toast = root;
        var dim = new ColorRect { Size = root.Size, Color = new Color(0.075f, 0.065f, 0.235f, 0), MouseFilter = MouseFilterEnum.Stop }; root.AddChild(dim); CreateTween().TweenProperty(dim, "color:a", 0.22f, 0.25);
        var mid = new Vector2(W / 2, midY ?? H * (TouchInput.Phone ? 0.545f : 0.518f)); askTear = Tear(root, mid, new Vector2(Math.Min(half.X, W / 2 - 24), half.Y), 31, true);
        askWords = new Control { Position = mid, Modulate = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore }; root.AddChild(askWords); var words = askWords;
        Tears(askTear, true, v => { if (IsInstanceValid(words)) words.Modulate = new Color(1, 1, 1, Math.Max(0, v * 2 - 1)); }, 0.36);
        return words;
    }
    /// CloseToast() here: the rift closes over the question.
    void TearShuts()
    {
        var root = toast; var tear = askTear; var words = askWords; toast = null; toastText = null; toastKeep = false; askTear = null; askWords = null; KeysOff(); SkyClears(false);
        if (root == null) return;
        root.Name = "Closed"; foreach (var c in root.FindChildren("*", "Control", true, false).OfType<Control>().Append(root)) { c.MouseFilter = MouseFilterEnum.Ignore; c.MouseDefaultCursorShape = CursorShape.Arrow; }
        if (tear == null || words == null) { root.QueueFree(); return; }
        CreateTween().TweenProperty(root.GetChild(0), "color:a", 0f, 0.18); Tears(tear, false, v => { if (IsInstanceValid(words)) words.Modulate = new Color(1, 1, 1, Math.Max(0, v * 2 - 1)); }, 0.2).TweenCallback(Callable.From(root.QueueFree));
    }

    protected Label AskLine(Control host, string s, float y, float w, int size = 34, float x = 0)
    {
        float h = Body.GetMultilineStringSize(Lang.Tr(s), HorizontalAlignment.Center, w, size).Y + 4;
        var l = Kit.Put(host, s, Body, size, new Color(0.965f, 0.945f, 0.886f), new Vector2(x - w / 2, y - h / 2), new Vector2(w, h), HorizontalAlignment.Center, wrap: true); l.VerticalAlignment = VerticalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore;
        return Edged(l, NightEdge, 7);
    }
    /// A question's buttons side by side round `x`, the first one gold.
    protected void AskKeys(Control host, float x, float y, float w, bool gold, params (string Label, Action Do)[] choices)
    {
        float h = TouchInput.Phone ? CH : 74, gap = 28, at = x - (choices.Length * w + (choices.Length - 1) * gap) / 2;
        foreach (var (label, act) in choices) { keys.Add((Solid(host, new Rect2(at, y - h / 2, w, h), label, act, gold, 0.35f), act)); gold = false; at += w + gap; }
    }

    /// Ask() in an opening of the rift. No choices: it closes by itself, unless `toastKeep`.
    void AskInRift(string text, (string Label, Action Do)[] choices)
    {
        bool ph = TouchInput.Phone; float half = ph ? Math.Min(560, W / 2 - 60) : 650, tw = half * 1.5f, need = Body.GetMultilineStringSize(Lang.Tr(text), HorizontalAlignment.Center, tw, 34).Y, bh = choices.Length == 0 ? 0 : (ph ? CH : 74) + 34;
        var p = AskTear(new Vector2(half, Math.Max(choices.Length == 0 ? 120 : 170, (need + bh) / 2 + 74))); toastText = AskLine(p, text, -bh / 2, tw);
        if (choices.Length > 0) AskKeys(p, 0, (need + bh) / 2 - (ph ? CH : 74) / 2f, Math.Min(300, (tw - 28 * (choices.Length - 1)) / choices.Length), true, choices);
        var mine = toast; if (choices.Length == 0) GetTree().CreateTimer(1.9).Timeout += () => { if (IsInstanceValid(this) && !toastKeep && toast == mine) CloseToast(); };
    }

    /// A crack that fills with gold: how far a download is.
    protected sealed partial class GoldCrack : Control
    {
        float at; readonly Vector2[] line = Enumerable.Range(0, 61).Select(i => new Vector2(i / 60f, ((i * 7919 + 13) % 101 / 100f - 0.5f) * 9)).ToArray();
        public float At { get => at; set { at = Math.Clamp(value, 0, 1); QueueRedraw(); } }
        public override void _Draw()
        {
            var p = line.Select(v => new Vector2(v.X * Size.X, v.Y + Size.Y / 2)).ToArray(); DrawPolyline(p, new Color(0.353f, 0.373f, 0.612f), 5, true);
            int n = Math.Max(2, (int)(at * 60) + 1); var g = p.Take(n).ToList(); if (n < 61) g.Add(p[n - 1].Lerp(p[n], at * 60 - (n - 1)));
            foreach (var (w, a) in new[] { (24f, 0.1f), (17f, 0.16f), (11f, 0.3f) }) DrawPolyline(g.ToArray(), new Color(1, 0.706f, 0.165f, a), w, true);
            DrawPolyline(g.ToArray(), new Color(1, 0.847f, 0.47f), 7, true); DrawCircle(g[^1], 9, new Color(1, 0.965f, 0.816f), antialiased: true);
        }
    }
}
