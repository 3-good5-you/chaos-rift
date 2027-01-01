using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The Gauntlet's own look (user's pick 2026-12-25): a painted tower in the sky, one open hall per floor with its rival
/// inside between their curtains; a hall you have not reached is closed and tells only how hard
/// and how rich it is. Shared by the tower (GauntletScreen), a floor's setup (DuelSetup) and the results (Results.Tower.cs).
/// Paintings: tools/tower_map (tlay.py holds the same numbers as here).
public abstract partial class RiftMenu
{
    // the tower in its painting, in map units: size, axis, foot, a floor's height, its ledge, half a hall and its height
    protected const float TowerW = 1300, TowerH = 4212, AxisX = 690, FootY = 4022, FloorH = 222, Ledge = 50, HallHalf = 196, HallH = 158, Bulge = 24, WallTop = 385, WallFoot = 430, RoofY = 470;
    /// Where the hall of floor `i` (from 0) stands, from the painting's top edge.
    protected static float HallFoot(int i) => FootY - i * FloorH - Ledge + Bulge - 1;

    const string TowerCode = @"shader_type canvas_item;
uniform float from = 0.0; uniform float across = 1.0;   // the painting's left edge on the screen, the screen's width in paintings
uniform vec2 cut;             // the part of the picture shown, top to bottom (the rest is its neighbours', so no seam shows)
uniform vec2 halo = vec2(0.0);     // the title's corner: how far its light reaches, of the screen
uniform float wash = 0.0;     // paper over the light side, thinning downwards (words stand on it)
uniform float wash_low = 0.0;
uniform float dark = 0.0;     // 1 = the same tower at night beyond the rift, 0 = nothing there
" + CrackFn + @"
void fragment() {
  float d = crack_d(SCREEN_UV, TIME);
  if (d > 0.0 && dark < 0.5) { COLOR = vec4(0.0); }
  else {
    float x = abs((UV.x - from) * across);
    vec3 c = texture(TEXTURE, vec2(clamp(x < 1.0 ? x : 2.0 - x, 0.001, 0.999), mix(cut.x, cut.y, UV.y))).rgb;
    if (d < 0.0) {
      if (halo.x > 0.0) c = mix(c, vec3(0.972, 0.957, 0.918), smoothstep(1.0, 0.35, length((SCREEN_UV - vec2(0.1, 0.045)) / halo)));
      c = mix(c, vec3(0.965, 0.941, 0.878), wash * mix(0.93, wash_low, smoothstep(0.12, 0.36, SCREEN_UV.y)));
      c *= mix(1.0, 0.86, smoothstep(-0.05, 0.0, d));
    } else c = vec3(dot(c, vec3(0.12, 0.08, 0.03)) + 0.01, dot(c, vec3(0.10, 0.13, 0.05)) + 0.02, dot(c, vec3(0.16, 0.20, 0.14)) + 0.06);
    COLOR = vec4(c, 1.0);
  }
}";

    // what lies over all of it: the rift's own light, and (SIDE) a picture of its own on the dark side
    const string RiftHead = @"shader_type canvas_item;
uniform float burst = 0.0;
" + CrackFn;
    const string RiftBody = @"
void fragment() {
  float d = crack_d(SCREEN_UV, TIME);
  vec4 c = vec4(0.0);
  if (d > 0.0) c = side(UV);
  float glow = min(exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0), 1.0), soft = exp(-abs(d) * 30.0) * 0.5;
  vec3 col = mix(c.rgb, vec3(0.81, 0.82, 1.0), soft); float a = max(c.a, soft);
  COLOR = vec4(mix(col, vec3(1.0), glow), max(a, glow));
}";
    const string NoSide = "vec4 side(vec2 uv) { return vec4(0.0); }";
    // the tower from far off under the stars: 1400 x 1200, `fit` = the screen in pictures, its middle at `mid`
    const string NightSide = @"
uniform sampler2D night : filter_linear, repeat_disable; uniform vec2 fit; uniform float mid;
vec4 side(vec2 uv) { return vec4(texture(night, vec2((uv.x - mid) * fit.x + 0.5, uv.y * fit.y)).rgb, 1.0); }";
    // the rival at home, by lamplight: from `left` to the screen's right edge
    const string HomeSide = @"
uniform sampler2D drapes : filter_linear; uniform sampler2D over : filter_linear;
uniform float left; uniform vec4 tint : source_color;
vec4 side(vec2 uv) {
  vec2 p = vec2((uv.x - left) / (1.0 - left), uv.y);
  vec3 c = tint.rgb;
  c = mix(c, vec3(0.04, 0.047, 0.15), 0.52);
  vec4 t = texture(drapes, p); c = mix(c, t.rgb * tint.rgb, t.a);
  t = texture(over, p); c = mix(c, t.rgb, t.a);
  float y = uv.y, k = y < 0.24 ? mix(0.88, 0.45, y / 0.24) : y < 0.5 ? mix(0.45, 0.05, (y - 0.24) / 0.26) : mix(0.05, 0.4, (y - 0.5) * 2.0);
  c = mix(c, vec3(0.02, 0.024, 0.06), k);
  c += vec3(0.2, 0.165, 0.12) * smoothstep(1.2, 0.2, length((p - vec2(0.5, 0.55)) / vec2(0.36, 0.42)));
  return vec4(c, 1.0);
}";

    const string HallCode = @"shader_type canvas_item;
uniform sampler2D man : filter_linear_mipmap, repeat_disable; uniform sampler2D drapes : filter_linear; uniform sampler2D over : filter_linear;
uniform vec4 bust; uniform vec4 tint : source_color; uniform float beaten = 0.0;
vec4 person(vec2 p) { vec2 q = bust.xy + p * bust.zw; return all(greaterThan(p, vec2(0.0))) && all(lessThan(p, vec2(1.0))) && all(greaterThan(q, vec2(0.0))) && all(lessThan(q, vec2(1.0))) ? texture(man, q) : vec4(0.0); }
void fragment() {
  vec2 p = UV * vec2(392.0, 164.0), a = vec2((p.x - 196.0) / 196.0, (p.y - 62.0) / 62.0);
  // a plain wall in the rival's colour, lit behind them (user 2026-12-26: the blurred card there was a mess)
  vec3 c = mix(tint.rgb * 0.42, tint.rgb * 0.75 + vec3(0.25, 0.21, 0.13), smoothstep(1.0, 0.0, length((p - vec2(196.0, 70.0)) / vec2(170.0, 110.0))));
  c = mix(c, vec3(0.07, 0.047, 0.094), UV.y < 0.4 ? mix(0.5, 0.12, UV.y / 0.4) : mix(0.12, 0.55, (UV.y - 0.4) / 0.6));
  vec4 t = texture(drapes, UV); c = mix(c, t.rgb * tint.rgb, t.a);
  t = texture(over, UV); c = mix(c, t.rgb, t.a);
  vec2 m = (p - vec2(77.0, 8.0)) / vec2(238.0, 190.0);
  c *= 1.0 - 0.5 * person(m - vec2(0.022, 0.02)).a;
  t = person(m); c = mix(c, t.rgb, t.a);
  float g = dot(c, vec3(0.3, 0.59, 0.11));
  c = mix(c, mix(mix(vec3(g), c, 0.12), vec3(0.17, 0.15, 0.2), 0.42), beaten);
  COLOR = vec4(c, a.y < 0.0 && dot(a, a) > 1.0 ? 0.0 : 1.0);
}";
    // the drawn curtains part in the middle; what shows of them keeps the arch's shape
    const string PartCode = @"shader_type canvas_item;
uniform float open = 0.0;
void fragment() {
  float x = UV.x < 0.5 ? UV.x + open * 0.5 : UV.x - open * 0.5;
  bool gone = UV.x < 0.5 ? x > 0.5 : x < 0.5;
  COLOR = vec4(texture(TEXTURE, vec2(x, max(UV.y, 0.42 * step(0.001, open)))).rgb, gone ? 0.0 : texture(TEXTURE, UV).a);
}";
    static Shader? towerShader, riftShader, nightShader, homeShader, hallShader, partShader;
    static Texture2D TowerPic(string name) => GD.Load<Texture2D>($"res://assets/gauntlet/{name}.png");
    protected static readonly Color TowerInk = new(0.2f, 0.15f, 0.1f), Sheet = new(0.99f, 0.965f, 0.886f);

    /// The painted tower behind a whole screen: `Z` screen units per map unit, its left edge at `Left`. Only the pieces on
    /// the screen and near it are in memory (each ~12 MB of video memory), and none of it stays for a duel.
    protected sealed partial class TowerLand : Control
    {
        const float PartPx = 1580, PadPx = 8, PxPerUnit = 1.5f, Lap = 2;
        public float Z, Left;
        readonly List<(TextureRect Part, string File, float Top, float Bottom)> parts = new();
        readonly HashSet<string> coming = new();   // being read
        float h;

        public void Lay(float w, float high, float top, float bottom, bool dark, float wash = 0, float washLow = 0, Vector2 light = default)
        {
            h = high; Size = new Vector2(w, high); MouseFilter = MouseFilterEnum.Ignore; ClipContents = true;
            float tall = PartPx + 2 * PadPx, ph = PartPx / PxPerUnit * Z;
            var mat = new ShaderMaterial { Shader = S(ref towerShader, TowerCode) }.P("aspect", w / high).P("top", top).P("bottom", bottom).P("dark", dark ? 1f : 0f).P("wash", wash).P("wash_low", washLow).P("halo", light)
                .P("from", Left / w).P("across", w / (TowerW * Z)).P("cut", new Vector2(PadPx / tall, (PadPx + PartPx + Lap * PxPerUnit / Z) / tall));
            for (int i = 0; i < 4; i++)
            {
                var p = Pic(this, null, new Vector2(0, i * ph), new Vector2(w, ph + Lap));
                p.Material = mat;
                parts.Add((p, $"res://assets/gauntlet/tower_{i}.jpg", i * ph, (i + 1) * ph + Lap));
            }
        }

        /// The painting's top edge at `y0` on the screen (never past its own ends).
        public float Show(float y0)
        {
            y0 = Math.Clamp(y0, h - TowerH * Z, 0);
            float Gap(float top, float bottom) => Math.Max(-(y0 + bottom), y0 + top - h);   // how far off the screen, below 0 = on it
            foreach (var (p, file, top, bottom) in parts)   // all of them first: those in view are then read side by side
                if (p.Texture == null && Gap(top, bottom) < h * 0.3f && coming.Add(file)) ResourceLoader.LoadThreadedRequest(file);
            foreach (var (p, file, top, bottom) in parts)
            {
                float gap = Gap(top, bottom);
                p.Visible = gap < 0; p.Position = new Vector2(0, y0 + top);
                if (p.Texture is { } old) { if (gap > h * 0.5f) { p.Texture = null; old.Dispose(); } }
                else if (coming.Contains(file) && (gap < 0 || ResourceLoader.LoadThreadedGetStatus(file) != ResourceLoader.ThreadLoadStatus.InProgress))
                {
                    coming.Remove(file);
                    var t = ResourceLoader.LoadThreadedGet(file) as Texture2D;   // waits only for one already on the screen
                    if (gap > h * 0.5f) t?.Dispose(); else p.Texture = t;
                }
            }
            return y0;
        }

        public override void _ExitTree()
        {
            foreach (var file in coming) (ResourceLoader.LoadThreadedGet(file) as Texture2D)?.Dispose();
            coming.Clear();
            foreach (var l in parts) if (l.Part.Texture is { } t) { l.Part.Texture = null; t.Dispose(); }
        }
    }

    /// Rift() without its own ground: the tower covers it.
    protected TowerLand Tower(float z, float left, bool dark, float wash = 0, float washLow = 0, Vector2 light = default)
    {
        HideGround();
        var t = new TowerLand { Z = z, Left = left };
        (stage ?? this).AddChild(t);
        t.Lay(W, H, Top, Bottom, dark, wash, washLow, light);
        return t;
    }

    /// The Gauntlet's own view of the tower: its scale and left edge, the right one clear of the rift, the painting past the rift at the top.
    protected (float Z, float Left) TowerFit()
    {
        bool ph = TouchInput.Phone; float edge = CrackX(H);
        float z = ph ? Math.Min(0.86f, (edge - 26) / (WallTop + WallFoot + 60)) : Math.Max(1, H / 1200);
        float left = ph ? edge - 14 - (AxisX + WallFoot + 20) * z : 0;
        return (Math.Max(z, (CrackX(0) + 0.015f * H - left) / TowerW), left);
    }
    /// The painting's top edge when floor `i` is in view.
    protected float TowerLevel(int i, float z) => H * (TouchInput.Phone ? 0.6f : 0.49f) - (HallFoot(i) - 79) * z;
    /// The middle of the dark side (Gauntlet, Tournament).
    protected float NightMid => (CrackX(H * 0.5f) + W) / 2 + (TouchInput.Phone ? 6 : 10);

    ColorRect over = null!;
    ShaderMaterial Over(ref Shader? s, string side)
    {
        bg = new ShaderMaterial { Shader = S(ref s, RiftHead + side + RiftBody) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom);
        (stage ?? this).AddChild(over = new ColorRect { Size = new Vector2(W, H), Material = bg, MouseFilter = MouseFilterEnum.Ignore });
        return bg;
    }
    /// The rift's light over the painting; with it, the whole tower far off at night on the dark side, or the rival's hall.
    protected void RiftLight() => Over(ref riftShader, NoSide);
    protected void NightView(float mid)
    {
        var t = GD.Load<Texture2D>("res://assets/gauntlet/night.jpg");
        var m = Over(ref nightShader, NightSide).P("fit", new Vector2(W / (1400 * H / 1200), 1)).P("mid", mid / W);
        Give(m, "night", t);
        over.TreeExiting += () => { m.P("night", default); t.Dispose(); };   // let go with the screen, not whenever .NET next collects
    }
    protected void HomeView(Duelist d)
    {
        Over(ref homeShader, HomeSide).P("drapes", TowerPic("home_drapes")).P("over", TowerPic("home_over")).P("left", Math.Min(CrackX(0), CrackX(H)) / W - 0.015f).P("tint", Color.FromHtml(d.Color).Lightened(0.12f));
    }

    /// Text of exactly this size, smaller if it has no room (sizes here follow the tower's scale, not Z).
    protected static Label Exact(Control host, string s, Font f, float size, Color c, Rect2 r, HorizontalAlignment a = HorizontalAlignment.Center)
    {
        if (TouchInput.Phone) size = Math.Max(size, 15);
        int n = (int)MathF.Round(size), min = TouchInput.Phone ? 14 : 11;
        float Wide() => f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, n).X;
        while (n > min && Wide() > r.Size.X) n--;
        if (Wide() > r.Size.X || n < size * 0.78f) { f = BodyBold; n = (int)MathF.Round(size); while (n > min && Wide() > r.Size.X) n--; }
        var l = Kit.Put(host, s, f, n, c, r.Position + new Vector2(0, f == BodyBold ? 0 : n * 0.1f), r.Size, a);
        l.VerticalAlignment = VerticalAlignment.Center; l.ClipText = true; l.MouseFilter = MouseFilterEnum.Ignore;
        l.Size = r.Size;   // again: words wider than the box had stretched it
        if (l.Size.Y > r.Size.Y) l.Position -= new Vector2(0, (l.Size.Y - r.Size.Y) / 2);   // a taller line (Arabic) stays centred, it used to hang down on the next one
        return l;
    }

    protected static string PrizeText((int Dp, int Cards) p) => Lang.F("{0:N0} DP", p.Dp) + (p.Cards == 0 ? "" : p.Cards == 1 ? Lang.Tr("  +  1 card") : Lang.F("  +  {0} cards", p.Cards));

    /// One floor on the tower (`host` moves with the painting, `z` its scale, `left` its left edge): beaten = grey with the
    /// LP you had left, windows lit gold; `now` = open and glowing; above it = closed. `reveal` >= 0: the curtains part then.
    protected Control Hall(Control host, Gauntlet run, int i, int now, float z, float left, double reveal = -1)
    {
        var o = run.Order[i]; var d = Tournament.Get(o.Rival);
        bool done = i < now, next = i == now, up = i > now;
        float hw = HallHalf * z, hh = HallH * z, w = 2 * hw;
        var root = new Control { Position = new Vector2(left + AxisX * z, HallFoot(i) * z), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(root);
        if (!up) Windows(root, i, z);
        var box = new Rect2(-hw, -hh, w, hh + 6 * z);
        if (!up)
        {
            var rv = RivalPanels.Of(d);
            var man = RivalPanels.Portrait(rv); var f = RivalPanels.Face(rv);
            float s = f.Z / 0.36f, k = man.GetWidth() / (float)man.GetHeight();   // the face 0.36 of the picture's width, its top just under the arch
            var m = new ShaderMaterial { Shader = S(ref hallShader, HallCode) }.P("man", man).P("bust", new Vector4(f.X + f.Z / 2 - s / 2, f.Y - f.Z * 0.06f * k, s, 0.8f * s * k))
                .P("drapes", TowerPic("hall_drapes")).P("over", TowerPic("hall_over")).P("tint", Color.FromHtml(d.Color).Lightened(0.12f)).P("beaten", done ? 1f : 0f);
            root.AddChild(new ColorRect { Position = box.Position, Size = box.Size, Material = m, MouseFilter = MouseFilterEnum.Ignore });
        }
        if (up || reveal >= 0)
        {
            var c = Pic(root, TowerPic($"closed_{Math.Min(3, i / 4)}"), box.Position, box.Size);
            if (!up)
            {
                var m = new ShaderMaterial { Shader = S(ref partShader, PartCode) }; c.Material = m;
                var tw = c.CreateTween();
                tw.TweenMethod(Callable.From<float>(v => m.P("open", v)), 0f, 1f, 0.9).SetDelay(reveal).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                tw.TweenCallback(Callable.From(c.QueueFree));
            }
        }
        float pad = 44 * z;
        Pic(root, TowerPic(next ? "frame_gold" : "frame"), box.Position - new Vector2(pad, pad), box.Size + new Vector2(pad, pad) * 2);

        // the plaque on the ledge
        float pw = 436 * z, ph = 41 * z, x0 = -pw / 2, y0 = 5 * z, cy = y0 + ph / 2, r = 25 * z;
        var plate = new Control { MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(plate);
        plate.Draw += () =>
        {
            Vector2[] Shape(float inset) { float a = x0 + inset, b = x0 + pw - inset, t = y0 + inset * 0.8f, e = y0 + ph - inset * 0.8f; return new Vector2[] { new(a + 12 * z, t), new(b - 12 * z, t), new(b, cy), new(b - 12 * z, e), new(a + 12 * z, e), new(a, cy) }; }
            for (int g = 3; g > 0; g--) plate.DrawColoredPolygon(Shape(-g * 1.5f).Select(p => p + new Vector2(2, 5) * z).ToArray(), new Color(0, 0, 0, 0.13f));
            var s = Shape(0);
            Color gl = new(1, 0.914f, 0.659f), gm = new(0.878f, 0.647f, 0.239f), gd = new(0.72f, 0.48f, 0.13f), dk = new(0.17f, 0.153f, 0.2f), pa = new(0.914f, 0.875f, 0.776f);
            plate.DrawPolygon(s, next ? new[] { gl, gm, gd, gd, gm, gl } : Enumerable.Repeat(up ? dk : pa, 6).ToArray());
            plate.DrawPolyline(s.Append(s[0]).ToArray(), Bark, 3 * z, true);
            var q = Shape(4.5f * z); plate.DrawPolyline(q.Append(q[0]).ToArray(), next ? new Color(1, 0.95f, 0.77f) : new Color(0.79f, 0.63f, 0.29f), 1.6f * z, true);
            var c = new Vector2(x0 + 16 * z, cy);
            plate.DrawCircle(c, r + 1.5f * z, Bark, true, -1, true);
            plate.DrawCircle(c, r - 1.5f * z, up ? new Color(0.114f, 0.1f, 0.14f) : Sun, true, -1, true);
            plate.DrawArc(c, 20.5f * z, 0, Mathf.Tau, 40, up ? new Color(0.79f, 0.63f, 0.29f) : new Color(1, 0.95f, 0.77f), 1.6f * z, true);
            if (done) plate.DrawPolyline(new[] { c + new Vector2(-8, 0) * z, c + new Vector2(-2, 7) * z, c + new Vector2(10, -8) * z }, TowerInk, 4 * z, true);
        };
        if (!done) Exact(root, $"{i + 1}", Title, 22 * z, next ? TowerInk : GoldLight, new Rect2(x0 + 16 * z - r, cy - r, 2 * r, 2 * r));
        var ink = next ? new Color(0.16f, 0.1f, 0.02f) : done ? new Color(0.42f, 0.38f, 0.33f) : Session.TierColor(o.Level).Lightened(0.15f);
        var sub = next ? new Color(0.35f, 0.21f, 0.02f) : done ? new Color(0.49f, 0.445f, 0.37f) : GoldLight;
        string right = !done ? PrizeText(run.Pays[Math.Min(i, run.Pays.Length - 1)]) : i < run.Left.Count ? Lang.F("{0:N0} LP LEFT", run.Left[i]) : Lang.Tr("BEATEN");
        right = right.Replace("  ", " ");   // a tablet's plate is narrow
        float rw = Math.Min(BodyBold.GetStringSize(right, HorizontalAlignment.Left, -1, (int)MathF.Round(Math.Max(19 * z, TouchInput.Phone ? 15 : 0))).X + 4, pw * 0.62f), lx = x0 + 52 * z, rx = x0 + pw - 16 * z - rw;
        string who = up ? Lang.F("{0} RIVAL", Lang.Tr(o.Tier)) : Lang.Tr(d.Name); float room = rx - lx - 3 * z;
        if (!up && TouchInput.Phone && who.Contains(' ') && BodyBold.GetStringSize(who, HorizontalAlignment.Left, -1, 14).X > room)   // a tablet: PROFESSOR over VIPER
        {
            int cut = who.LastIndexOf(' ');
            foreach (var (s, k) in new[] { (who[..cut], 0), (who[(cut + 1)..], 1) }) Exact(root, s, BodyBold, 14, ink, new Rect2(lx, cy - 15 + 13 * k, room, 16), HorizontalAlignment.Left).AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        }
        else Exact(root, who, Title, 22 * z, ink, new Rect2(lx, y0, room, ph), HorizontalAlignment.Left);
        Exact(root, right, BodyBold, 19 * z, sub, new Rect2(rx, y0, rw, ph), HorizontalAlignment.Right);
        return root;
    }

    /// The side windows of a floor that is yours, lit.
    static void Windows(Control root, int i, float z)
    {
        var c = new Control { MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(c);
        c.Draw += () =>
        {
            float half = Mathf.Lerp(WallTop, WallFoot, (HallFoot(i) - RoofY) / (FootY - RoofY)), foot = FootY - i * FloorH - HallFoot(i);
            foreach (float at in new[] { -0.87f, -0.70f, 0.70f, 0.87f })
            {
                float cos = MathF.Sqrt(1 - at * at), ww = 17 * cos / 0.75f, x = at * half, y = foot + Bulge * cos, b = y - Ledge - 38, t = y - Ledge - 100;
                Vector2[] Arch(float g)
                {
                    var p = new List<Vector2> { new Vector2(x - ww - g, b + g) * z };
                    for (int k = 0; k <= 10; k++) { float a = Mathf.Pi - k / 10f * Mathf.Pi; p.Add(new Vector2(x + MathF.Cos(a) * (ww + g), t - MathF.Sin(a) * (20 + g)) * z); }
                    p.Add(new Vector2(x + ww + g, b + g) * z);
                    return p.ToArray();
                }
                for (int g = 4; g > 0; g--) c.DrawColoredPolygon(Arch(g * 3.5f), Sun with { A = 0.13f });
                var pane = Arch(0);
                c.DrawColoredPolygon(pane, new Color(1, 0.85f, 0.467f));
                var bar = new Color(0.54f, 0.35f, 0.125f);
                c.DrawLine(new Vector2(x, b) * z, new Vector2(x, t - 20) * z, bar, 2 * z, true);
                c.DrawLine(new Vector2(x - ww, y - Ledge - 78) * z, new Vector2(x + ww, y - Ledge - 78) * z, bar, 2 * z, true);
                c.DrawPolyline(pane.Append(pane[0]).ToArray(), new Color(0.29f, 0.24f, 0.235f), 2 * z, true);
            }
        };
    }

    /// Your picture beside a floor, pointing at it.
    protected Control Beside(Control host, Vector2 at, float d)
    {
        var c = new Control { Position = at, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        c.Draw += () =>
        {
            float r = d / 2; var tip = new[] { new Vector2(r * 0.86f, -r * 0.38f), new Vector2(r * 1.5f, 0), new Vector2(r * 0.86f, r * 0.38f) };
            for (int g = 4; g > 0; g--) c.DrawCircle(Vector2.Zero, r + g * 4, Sun with { A = 0.13f }, true, -1, true);
            c.DrawColoredPolygon(tip, Sun); c.DrawPolyline(tip.Append(tip[0]).ToArray(), Bark, 2.5f, true);
        };
        Face(c, Vector2.Zero, d * 1.24f, Tournament.You, true);
        float w = (TouchInput.Phone ? BodyBold : Title).GetStringSize(Lang.Tr("YOU"), HorizontalAlignment.Left, -1, Z(TouchInput.Phone ? 15 : 11)).X + 20;
        Flag(c, "YOU", new Vector2(w / 2, -d * 0.5f - 16), Sun, Ink);
        return c;
    }
}
