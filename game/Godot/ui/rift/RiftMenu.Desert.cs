using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The tournament's own look (user's pick 2026-12-25): a painted desert by day on the light side of the rift and at night
/// on the dark side, with the stadium under floodlights; duelists as cloth banners with a portrait shield. Shared by the
/// bracket (TournamentScreen), a round's setup (DuelSetup) and the tournament's results (Results.Tour.cs). Paintings: tools/tournament_map.
public abstract partial class RiftMenu
{
    const string DesertCode = @"shader_type canvas_item;
uniform vec4 day;     // the part of the picture on the light side: origin, size (of the whole screen)
uniform vec4 night;   // the same for the dark side; a negative width mirrors it
uniform vec4 lamp;    // the arena in the picture: centre, radii
uniform float lit = 1.0;     // its floodlights
uniform float head = 0.0;    // the title's height: the land dissolves into the light above it
uniform float wash = 0.0;    // paper over the light side, thinning downwards (words stand on it)
uniform float wash_low = 0.12;   // what is left of it from the middle down
uniform float shade = 0.0;   // darker at the top and the foot of the dark side
uniform float burst = 0.0;
" + CrackFn + @"
void fragment() {
  float d = crack_d(UV, TIME);
  vec2 p = d < 0.0 ? day.xy + UV * day.zw : night.xy + UV * night.zw;
  vec3 a = texture(TEXTURE, clamp(p, vec2(0.001), vec2(0.999))).rgb, c;
  if (d < 0.0) {
    c = a * mix(1.0, 0.8, smoothstep(-0.06, 0.0, d));
    if (head > 0.0) c = mix(vec3(0.965, 0.95, 0.91), c, smoothstep(head * 0.7, head * 1.25, UV.y));
    c = mix(c, vec3(0.972, 0.95, 0.886), wash * mix(0.93, wash_low, smoothstep(0.0, 0.55, UV.y)));
  } else {
    c = (dot(a, vec3(0.3, 0.59, 0.11)) * vec3(0.20, 0.23, 0.37) + vec3(0.0, 0.007, 0.028)) * (0.8 + 0.25 * a);
    float e = length((p - lamp.xy) / lamp.zw);
    float in_ = 1.0 / (1.0 + exp((e - 1.02) * 13.0));
    c = mix(c, a * vec3(1.0, 0.86, 0.6) * 0.86, in_ * mix(0.16, 0.95, lit));
    c += a * vec3(1.0, 0.8, 0.5) * exp(-max(e - 1.0, 0.0) * 2.4) * (1.0 - in_) * 0.3 * lit;
    c *= mix(1.0, mix(0.22, 1.0, smoothstep(0.05, 0.5, UV.y)) * mix(1.0, 0.4, smoothstep(0.62, 1.0, UV.y)), shade);
    c += vec3(0.55, 0.5, 0.75) * exp(-d * 14.0) * 0.28;
  }
  c += exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0);
  COLOR = vec4(min(c, vec3(1.0)), 1.0);
}";

    const string ClothCode = @"shader_type canvas_item;
uniform vec2 size;            // of this rectangle, the cloth lies PAD inside it
uniform vec4 base : source_color; uniform vec4 tail : source_color;
uniform float notch = 20.0; uniform float band = 38.0; uniform float glow = 0.0;
const float PAD = 20.0;
float cloth(vec2 p, vec2 s) {
  float y = p.y - s.y * 0.5 - sin(p.x / s.x * 6.283) * s.y * 0.05, hh = s.y * 0.5;
  return max(max(abs(y) - hh, -p.x), (p.x - s.x + notch * (1.0 - min(abs(y) / hh, 1.0))) * 0.85);
}
void fragment() {
  vec2 s = size - vec2(PAD * 2.0), p = UV * size - vec2(PAD);
  float d = cloth(p, s), x = p.x / s.x;
  float fold = 0.94 + 0.09 * sin(x * 15.0 + 0.9) + 0.03 * sin(x * 37.0);
  vec3 c = mix(base.rgb, tail.rgb, step(s.x - band, p.x) + step(s.x - band - 6.0, p.x) * step(p.x, s.x - band - 3.0)) * fold;
  c = mix(c, vec3(0.17, 0.15, 0.13), smoothstep(-3.2, -1.8, d));
  float on = smoothstep(0.8, -0.8, d) * base.a, sh = smoothstep(9.0, -7.0, cloth(p - vec2(3.0, 7.0), s)) * 0.38;
  vec4 under = mix(vec4(0.0, 0.0, 0.0, sh), vec4(1.0, 0.71, 0.18, 0.75), glow * smoothstep(17.0, 0.0, d));
  COLOR = vec4(mix(under.rgb, c, on), max(on, under.a)) * COLOR;
}";

    const string ShieldCode = @"shader_type canvas_item;
uniform float size; uniform vec4 ring : source_color; uniform vec4 back : source_color; uniform float grey = 0.0; uniform float pic = 1.0;
varying float seen;
void vertex() { seen = COLOR.a; }   // in fragment() COLOR has the portrait in it: where that is see-through the shield and its ring were too
void fragment() {
  float t = max(UV.y - 0.52, 0.0) / 0.47;
  float d = max(abs(UV.x - 0.5) - 0.49 * sqrt(max(1.0 - pow(t, 2.2), 0.0)), max(0.01 - UV.y, UV.y - 0.99));
  vec2 g = vec2(dFdx(d) / max(dFdx(UV.x), 1e-5), dFdy(d) / max(dFdy(UV.y), 1e-5));
  d = d * size / max(length(g), 0.7);
  vec4 q = texture(TEXTURE, clamp((UV - vec2(0.5, 0.46)) * 1.12 + 0.5, vec2(0.0), vec2(1.0)));
  vec3 c = mix(back.rgb, q.rgb, q.a * pic);
  c = mix(c, vec3(dot(c, vec3(0.3, 0.59, 0.11))) * 0.8 + 0.06, grey);
  vec3 ink = vec3(0.17, 0.15, 0.13);
  c = mix(c, ink, smoothstep(-7.6, -6.8, d)); c = mix(c, ring.rgb, smoothstep(-6.2, -5.4, d)); c = mix(c, ink, smoothstep(-2.4, -1.6, d));
  COLOR = vec4(c, smoothstep(0.7, -0.7, d) * seen);
}";

    static Shader? desertShader, clothShader, shieldShader;
    protected static readonly Color Cloth = new(0.97f, 0.94f, 0.86f), ClothGold = new(1f, 0.89f, 0.63f), Sun = new(1f, 0.76f, 0.24f), Bark = new(0.17f, 0.15f, 0.13f), Brown = new(0.42f, 0.26f, 0.04f), Cream = new(1f, 0.945f, 0.79f);

    /// The painting over the whole screen, instead of the plain rift. Its picture (9-14 MB of video memory) is let go with
    /// the screen, not whenever .NET next collects: none of it stays for a duel.
    protected ShaderMaterial Painting(string file, Vector4 day, Vector4 night, Vector4 lamp)
    {
        HideGround();
        var pic = Pic(stage ?? this, GD.Load<Texture2D>($"res://assets/tournament/{file}.jpg"), Vector2.Zero, new Vector2(W, H));
        pic.TreeExiting += () => { if (pic.Texture is { } t) { pic.Texture = null; t.Dispose(); } };
        bg = new ShaderMaterial { Shader = S(ref desertShader, DesertCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("day", day).P("night", night).P("lamp", lamp);
        pic.Material = bg;
        return bg;
    }

    protected const float LandW = 1300, LandH = 1200, CupX = 1076, CupY = 642;
    /// The bracket's desert, its stadium level with `mid`; returns its scale (screen units per map unit).
    protected float Desert(float mid)
    {
        bool ph = TouchInput.Phone;
        float z = Math.Max((CrackX(0) + 0.02f * W) / LandW, H / LandH);
        z = Math.Max(z, Math.Max(mid / CupY, (H - mid) / (LandH - CupY)));   // never past its own edge
        float oy = CupY * z - mid;
        // the dark side: the stadium close up, mirrored
        float qx = NightMid, qy = H * (ph ? 0.59f : 0.555f), k = ph ? 1.45f : 1.75f * H / 1200;
        k = Math.Max(k, Math.Max(qy / (CupY + 10), Math.Max((H - qy) / (LandH - CupY - 10), (qx - CrackX(H) + 0.02f * W) / (LandW - CupX))));
        Painting("desert", new Vector4(0, oy / (LandH * z), W / (LandW * z), H / (LandH * z)),
                new Vector4(CupX / LandW + qx / (LandW * k), (CupY + 10) / LandH - qy / (LandH * k), -W / (LandW * k), H / (LandH * k)),   // mirrored
                new Vector4(CupX / LandW, (CupY + 8) / LandH, 125 / LandW, 62 / LandH))
            .P("head", (ph ? 118f : 172f) / H).P("shade", 1f);
        return z;
    }
    /// The middle of the bracket's eight rows, and what they leave free above and below.
    protected (float Top, float Foot, float Mid) BracketRows() { float top = TouchInput.Phone ? 128 : 178, foot = TouchInput.Phone ? 22 : H * 0.055f; return (top, foot, top + (H - top - foot) / 2); }

    // the stadium in its painting (1920 x 1200, tools/tournament_map/paint_stadium.py): the middle and radii of the sand
    static readonly Vector4 Sand = new(960 / 1920f, 818 / 1200f, 560 / 1920f, 268 / 1200f);

    /// The stadium's painting fills the screen (results, duel setup), its sand `y` down (0..1 of the height).
    protected ShaderMaterial Stadium(float y)
    {
        float s = Math.Max(W / 1920, H / 1200), w = W / (1920 * s), h = H / (1200 * s);
        var part = new Vector4((1 - w) / 2, Math.Clamp(Sand.Y - y * h, 0, 1 - h), w, h);
        return Painting("stadium", part, part, Sand);
    }

    /// A duelist's banner: rod, cloth with a tail in their colour, portrait shield, name (long ones on two lines), and an
    /// optional small line under the name. `key` null = still open. Returns it; its left end stands at `at`, mid-height.
    protected Control Banner(Control host, Vector2 at, float w, float h, string? key, bool beaten = false, string? under = null)
    {
        bool ph = TouchInput.Phone, you = key == Tournament.You;
        var root = new Control { Position = at - new Vector2(0, h / 2), Size = new Vector2(w, h), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(root);
        var own = key == null || beaten ? new Color(0.55f, 0.53f, 0.49f) : you ? new Color(0.88f, 0.65f, 0.24f) : Color.FromHtml(Tournament.Get(key).Color);
        const float pad = 20;
        var size = new Vector2(w + 2 * pad, h + 2 * pad);
        float band = ph ? 20 : 38;
        root.AddChild(new ColorRect { Position = new Vector2(-pad, -pad), Size = size, MouseFilter = MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = S(ref clothShader, ClothCode) }
            .P("size", size).P("base", key == null ? Cloth with { A = 0.62f } : beaten ? new Color(0.81f, 0.785f, 0.73f, 0.95f) : you ? ClothGold : Cloth).P("tail", own).P("band", band).P("notch", ph ? 11f : 20f).P("glow", you && !beaten ? 1f : 0f) });
        var rod = new Control { Size = root.Size, MouseFilter = MouseFilterEnum.Ignore };
        rod.Draw += () =>
        {
            rod.DrawStyleBox(Box(new Color(0.48f, 0.35f, 0.2f), Bark, 2, 4), new Rect2(-7, -10, 9, h + 22));
            rod.DrawCircle(new Vector2(-2.5f, -12), 7.5f, Bark, true, -1, true);
            rod.DrawCircle(new Vector2(-2.5f, -12), 5.2f, beaten ? own : Sun, true, -1, true);
        };
        root.AddChild(rod);
        if (key == null) { Mid(root, "?", Title, 24, Graphite, new Rect2(0, 0, w - band, h)); return root; }
        float d = h + 14;
        var face = you ? Avatar : RivalPanels.FaceTex(RivalPanels.Of(Tournament.Get(key)));
        var sh = Pic(root, face ?? Blank, new Vector2(8, -7), new Vector2(d, d));
        sh.Material = new ShaderMaterial { Shader = S(ref shieldShader, ShieldCode) }.P("size", d).P("ring", beaten ? new Color(0.67f, 0.64f, 0.59f) : you ? Sun : Colors.White).P("back", own).P("grey", beaten ? 1f : 0f).P("pic", face == null ? 0f : 1f);
        float x = d + (ph ? 13 : 18), room = w - x - band - (ph ? 5 : 10);
        var ink = beaten ? new Color(0.44f, 0.42f, 0.39f) : you ? new Color(0.44f, 0.28f, 0.03f) : Bark;
        BannerName(root, key, new Rect2(x, under == null ? 0 : h * 0.06f, room, under == null ? h : h * 0.54f), ink, beaten);
        if (under != null) Fit(root, under, ph ? BodyBold : Title, 14, 11, new Color(0.45f, 0.33f, 0.12f), new Rect2(x, h * 0.54f, room, h * 0.36f)).HorizontalAlignment = HorizontalAlignment.Left;
        return root;
    }
    static ImageTexture? blank;
    static Texture2D Blank => blank ??= ImageTexture.CreateFromImage(Image.CreateEmpty(4, 4, false, Image.Format.Rgba8));

    protected static string NameOf(string key) => key == Tournament.You ? Settings.PlayerName.ToUpperInvariant() : Tournament.Get(key).Name;

    /// One line as large as fits; a name of two words that would get small stands on two lines instead.
    void BannerName(Control host, string key, Rect2 r, Color ink, bool struck)
    {
        bool ph = TouchInput.Phone;
        var f = ph ? BodyBold : Title;
        int big = r.Size.Y > 70 ? 24 : 16, low = ph ? 11 : 12;   // before Z: 15 on a phone
        string name = key == Tournament.You ? NameOf(key) : Lang.Tr(NameOf(key));   // whole: its halves have no translation
        float Wide(string s, Font g, int size) => g.GetStringSize(s, HorizontalAlignment.Left, -1, Z(size)).X;
        int cut = name.LastIndexOf(' ');
        var lines = cut > 0 && Wide(name, f, low) > r.Size.X && r.Size.Y >= 36 ? new[] { name[..cut], name[(cut + 1)..] } : new[] { name };
        float lh = lines.Length == 1 ? r.Size.Y : r.Size.Y * 0.44f, y = r.Position.Y + (r.Size.Y - lh * lines.Length) / 2;
        int size = lines.Length == 1 ? big : low;
        foreach (var s in lines)
        {
            // (Fit: too long even when small = the narrow bold face)
            var l = Fit(host, s, f, size, low, ink, new Rect2(r.Position.X, y, r.Size.X, lh));
            l.HorizontalAlignment = HorizontalAlignment.Left;
            l.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            if (struck)
            {
                // measured as the label shapes it (joined Arabic letters are far narrower than the loose ones)
                var tl = new TextLine();
                tl.AddString(l.Text, l.GetThemeFont("font"), l.GetThemeFontSize("font_size"), Lang.Code);
                Hair(host, new Vector2(r.Position.X, y + lh / 2 + (Lang.Code == "ar" ? 5 : 1)), Math.Min(r.Size.X, tl.GetSize().X), ink with { A = 0.7f }, 1.5f);
            }
            y += lh;
        }
    }

    /// Words straight on the painting, with a soft pale edge so they read on sand and on the crowd (no box behind them: user).
    protected static T Edged<T>(T l, Color? edge = null, int px = 9) where T : Label
    {
        l.AddThemeConstantOverride("outline_size", px);
        l.AddThemeColorOverride("font_outline_color", edge ?? Cream);
        return l;
    }

    /// A small square flag ("YOU") on a banner's top edge; `right` = its right end.
    protected void Flag(Control host, string text, Vector2 right, Color bg, Color fg)
    {
        int size = TouchInput.Phone ? 15 : 11;
        var f = TouchInput.Phone ? BodyBold : Title;
        float w = f.GetStringSize(Lang.Tr(text), HorizontalAlignment.Left, -1, Z(size)).X + 20, h = Z(size) + 10;
        var r = new Rect2(right.X - w, right.Y - h / 2, w, h);
        Plate(host, r, Box(bg, Bark, 2, 3));
        Mid(host, text, f, size, fg, r);
    }

    /// The gold laurel round a picture `d` across.
    protected static Control Laurel(Control host, Vector2 centre, float d)
    {
        var c = new Control { Position = centre, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        c.Draw += () =>
        {
            for (int i = 5; i > 0; i--) c.DrawCircle(Vector2.Zero, d * (0.5f + 0.09f * i), Sun with { A = 0.1f }, true, -1, true);
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 13; i++)
                {
                    float a = Mathf.DegToRad(14 + i * 11.5f);   // from the foot up
                    var at = new Vector2(Mathf.Sin(a) * side, Mathf.Cos(a)) * d * 0.66f;
                    var along = new Vector2(Mathf.Cos(a) * side, -Mathf.Sin(a));
                    foreach (bool outer in new[] { false, true })
                    {
                        var dir = along.Rotated((outer ? -1 : 1) * side * 0.56f * -1); var n = dir.Orthogonal();
                        float l = d * (outer ? 0.172f : 0.148f);
                        var leaf = new Vector2[17];
                        for (int k = 0; k <= 8; k++)
                        {
                            float t = k / 8f, b = Mathf.Pow(Math.Max(0, Mathf.Sin(Mathf.Pi * Mathf.Pow(t, 0.8f))), 0.9f) * l * 0.21f;
                            leaf[k] = at + dir * l * t + n * b;
                            if (k is > 0 and < 8) leaf[16 - k] = at + dir * l * t - n * b;
                        }
                        leaf[16] = leaf[0];
                        c.DrawColoredPolygon(leaf[..16], outer ? new Color(0.94f, 0.74f, 0.29f) : new Color(0.79f, 0.56f, 0.17f));
                        c.DrawPolyline(leaf, new Color(0.29f, 0.2f, 0.06f), 1.6f, true);
                    }
                }
        };
        return c;
    }

    /// CHAMPION on a cloth ribbon with folded ends, centred on `centre`.
    protected Control Ribbon(Control host, string text, Vector2 centre, float w, float h, int size)
    {
        var c = new Control { Position = centre - new Vector2(w, h) / 2, Size = new Vector2(w, h), PivotOffset = new Vector2(w, h) / 2, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        c.Draw += () =>
        {
            float t = h * 0.55f, sag = h * 0.05f;
            c.DrawStyleBox(Box(new Color(0, 0, 0, 0.01f), default, 0, 4, 16, new Color(0, 0, 0, 0.4f), new Vector2(0, 8)), new Rect2(0, 0, w, h));
            foreach (int side in new[] { 0, 1 })
            {
                float X(float x) => side == 0 ? x : w - x;
                var end = new[] { new Vector2(X(h * 0.25f), h * 0.22f), new Vector2(X(-t * 1.5f), h * 0.28f), new Vector2(X(-t * 0.95f), h * 0.75f), new Vector2(X(-t * 1.5f), h * 1.22f), new Vector2(X(h * 0.25f), h * 1.18f) };
                c.DrawColoredPolygon(end, new Color(0.79f, 0.56f, 0.17f));
                c.DrawPolyline(end.Append(end[0]).ToArray(), Bark, 3, true);
            }
            const int n = 40;
            var top = new Vector2[n + 1]; var low = new Vector2[n + 1];
            for (int i = 0; i <= n; i++) { float x = i / (float)n, s = -Mathf.Sin(x * Mathf.Pi) * sag; top[i] = new Vector2(x * w, s); low[i] = new Vector2(x * w, h + s); }
            for (int i = 0; i < n; i++)
            {
                float k = 0.95f + 0.07f * Mathf.Sin(i / (float)n * 15 + 0.9f);
                c.DrawColoredPolygon(new[] { top[i], top[i + 1], low[i + 1], low[i] }, new Color(1 * k, 0.915f * k, 0.7f * k));
            }
            c.DrawPolyline(top.Concat(low.Reverse()).Append(top[0]).ToArray(), Bark, 3, true);
        };
        Fit(c, text, Title, size, 16, new Color(0.48f, 0.3f, 0.02f), new Rect2(h * 0.3f, -h * 0.03f, w - h * 0.6f, h));
        return c;
    }

    /// Fireworks and falling paper in one drawing. `bursts` = where rockets open; none = paper only.
    protected sealed partial class Party : Control
    {
        public Vector2[] Bursts = System.Array.Empty<Vector2>();
        public int Paper = 90;
        public float Big = 95;
        public double Wait;
        double t;
        static readonly Color[] Inks = { new(1, 0.82f, 0.4f), new(0.88f, 0.65f, 0.24f), new(1, 0.94f, 0.74f), new(0.85f, 0.2f, 0.29f), new(0.5f, 0.71f, 0.91f) };
        static float R(int i, int k) { float v = Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.547f; return v - Mathf.Floor(v); }
        public override void _Process(double delta) { t += delta; QueueRedraw(); }
        public override void _Draw()
        {
            float s = (float)(t - Wait);
            if (s < 0) return;
            for (int i = 0; i < Paper; i++)
            {
                float fall = s * (70 + 80 * R(i, 1)) - R(i, 2) * Size.Y * 0.9f;
                if (fall < 0) continue;
                var at = new Vector2(R(i, 3) * Size.X + Mathf.Sin(s * 1.3f + i) * 18, fall % (Size.Y + 40) - 20);
                DrawSetTransform(at, R(i, 4) * 6 + s * (R(i, 5) * 4 - 2), new Vector2(1, 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(s * 2.4f + i))));
                DrawRect(new Rect2(-6, -3.5f, 12, 7), Inks[i % Inks.Length]);
            }
            DrawSetTransform(Vector2.Zero);
            for (int b = 0; b < Bursts.Length; b++)
            {
                float k = s / 2.6f - b * 0.27f;
                if (k < 0) continue;
                k -= Mathf.Floor(k);
                float grow = 1 - Mathf.Pow(1 - Math.Min(k * 1.7f, 1), 3), a = Math.Clamp((1 - k) * 2.2f, 0, 1), big = Big * (b % 2 == 0 ? 1 : 0.7f);
                var ink = Inks[new[] { 0, 4, 3, 0 }[b % 4]];
                foreach (var (ring, turn) in new[] { (1f, 0f), (0.65f, 0.17f) })
                    for (int i = 0; i < 18; i++)
                    {
                        var dir = Vector2.Right.Rotated(i * Mathf.Pi / 9 + turn);
                        var drop = new Vector2(0, k * k * 26);
                        DrawLine(Bursts[b] + dir * big * ring * grow * (0.35f + 0.4f * k) + drop, Bursts[b] + dir * big * ring * grow + drop, ink with { A = a }, 2.5f, true);
                        DrawCircle(Bursts[b] + dir * big * ring * grow + drop, 2.6f, Colors.White with { A = a });
                    }
            }
        }
    }

    /// A solid button for a painted background (the kit's see-through ones got lost on the crowd), as in the approved
    /// samples: `main` = the way on, shaded gold with a glow; else near-black with a gold rim. `text` = its lettering's
    /// share of the height.
    protected Control Solid(Control host, Rect2 r, string s, Action act, bool main, float text = 0.36f)
    {
        if (theatre && !main) return ClothKey(host, r, s, act);
        if (champions && !main) return SilkKey(host, r, s, act);
        if (clockwork && !main) return EnamelKey(host, r, s, act);
        if (skyward && !main) return NightKey(host, r, s, act);
        const float pad = 24;
        var c = new Control { Position = r.Position, Size = r.Size, PivotOffset = r.Size / 2 };
        host.AddChild(c);
        var size = r.Size + new Vector2(pad, pad) * 2;
        var mat = new ShaderMaterial { Shader = S(ref pillShader, PillCode) }.P("size", size).P("gold", main ? 1f : 0f);
        c.AddChild(new ColorRect { Position = new Vector2(-pad, -pad), Size = size, Material = mat, MouseFilter = MouseFilterEnum.Ignore });
        Fit(c, s, Title, Math.Max(23, (int)(r.Size.Y * text)), 15, main ? new Color(0.08f, 0.067f, 0.047f) : new Color(0.94f, 0.9f, 0.81f), new Rect2(16, 0, r.Size.X - 32, r.Size.Y));   // from 23 up Z leaves it alone
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); mat.P("hot", on ? 1f : 0f); });
        return c;
    }

    const string PillCode = @"shader_type canvas_item;
uniform vec2 size; uniform float gold = 1.0; uniform float hot = 0.0;
const float PAD = 24.0;
float pill(vec2 p, vec2 half_box) { vec2 q = abs(p) - half_box + half_box.y; return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - half_box.y; }
void fragment() {
  vec2 h = size * 0.5 - vec2(PAD), p = (UV - 0.5) * size;
  float d = pill(p, h), t = clamp((p.x / h.x + p.y / h.y) * 0.25 + 0.5, 0.0, 1.0);
  vec3 g = t < 0.5 ? mix(vec3(1.0, 0.914, 0.659), vec3(0.878, 0.647, 0.239), t * 2.0) : mix(vec3(0.878, 0.647, 0.239), vec3(0.659, 0.435, 0.102), t * 2.0 - 1.0);
  vec3 c = mix(mix(vec3(0.09, 0.082, 0.11), vec3(0.2, 0.18, 0.2), hot), g * (1.0 + 0.12 * hot), gold);
  c = mix(c, mix(vec3(0.85, 0.643, 0.255), vec3(0.353, 0.227, 0.031), gold), smoothstep(-2.6, -1.4, d));
  float on = smoothstep(0.7, -0.7, d);
  float glow = exp(-max(d, 0.0) * 0.16) * smoothstep(23.0, 12.0, d) * mix(0.0, 0.5 + 0.2 * hot, gold);
  float sh = smoothstep(12.0, -6.0, pill(p - vec2(0.0, 5.0), h)) * 0.35 * (1.0 - gold);
  vec4 under = vec4(vec3(1.0, 0.71, 0.18) * gold, max(glow, sh));
  COLOR = vec4(mix(under.rgb, c, on), max(on, under.a) * COLOR.a);
}";
    static Shader? pillShader;
}
