using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The stone observatory, the look of the PACK DUEL's draft (user's pick 2026-12-26): a rotunda open to the sky, day on the
/// left of the rift and night on the right. Shared by PackDraft and the prize a won Pack Duel lets you choose (Results).
/// Also the booster packs: six wrappers and the clean tear they open with. Paintings: tools/observatory/bake.py.
public abstract partial class RiftMenu
{
    // The roof, the arcade and the ledge keep their shape on every screen: only the plain sky between them stretches.
    const string ObservatoryCode = @"shader_type canvas_item;
uniform sampler2D day : filter_linear, repeat_disable; uniform sampler2D night : filter_linear, repeat_disable;   // the painting's left 3/4, its right half
uniform vec2 view; uniform vec3 cut;   // roof and foot as shares of the painting's height, its width : height
uniform vec4 veil; uniform vec2 halo;  // pale air behind the cards (middle, half size), the title's corner
uniform float burst = 0.0;
" + CrackFn + @"
void fragment() {
  vec2 uv = SCREEN_UV; float d = crack_d(uv, TIME), y = uv.y * view.y, h = view.x / cut.z, roof = cut.x * h, foot = cut.y * h; vec3 c;
  float v = y < roof ? y / h : y > view.y - foot ? 1.0 - (view.y - y) / h : mix(cut.x, 1.0 - cut.y, (y - roof) / max(view.y - roof - foot, 1.0));
  if (d < 0.0) {
    c = texture(day, vec2(clamp(uv.x / 0.75, 0.001, 0.999), v)).rgb;
    c = mix(c, vec3(0.984, 0.961, 0.918), 0.46 * smoothstep(1.25, 0.35, length((uv - veil.xy) / veil.zw)));
    c = mix(c, vec3(0.984, 0.969, 0.933), smoothstep(1.0, 0.45, length((uv - vec2(0.11, 0.05)) / halo)) * 0.95);
    c *= mix(1.0, 0.88, smoothstep(-0.05, 0.0, d));
  } else {
    c = texture(night, vec2(clamp((uv.x - 0.5) * 2.0, 0.001, 0.999), v)).rgb;
    c += vec3(0.55, 0.5, 0.75) * exp(-d * 16.0) * 0.26;
  }
  c += exp(-abs(d) * max(230.0 - 170.0 * burst, 40.0)) * (1.4 + burst * 2.0);
  COLOR = vec4(min(c, vec3(1.0)), 1.0);
}";
    static Shader? observatoryShader, packShader, raysShader;
    protected static (float Top, float Bottom) ObservatoryRift => TouchInput.Phone ? (0.605f, 0.566f) : (0.704f, 0.649f);

    /// The observatory over all of `host`; it lets its two paintings go when it leaves the tree. Set Top and Bottom first.
    protected ShaderMaterial Observatory(Control host)
    {
        bool ph = TouchInput.Phone;
        var m = new ShaderMaterial { Shader = S(ref observatoryShader, ObservatoryCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom).P("view", new Vector2(W, H))
            .P("cut", ph ? new Vector3(110f / 720, 130f / 720, 1600f / 720) : new Vector3(180f / 1200, 300f / 1200, 1.6f))
            .P("veil", ph ? new Vector4(0.29f, 0.56f, 0.3f, 0.45f) : new Vector4(0.33f, 0.54f, 0.32f, 0.38f)).P("halo", ph ? new Vector2(0.24f, 0.17f) : new Vector2(0.17f, 0.12f));
        var held = new[] { "day", "night" }.Select(n => (Name: n, Tex: GD.Load<Texture2D>($"res://assets/observatory/{n}{(ph ? "_phone" : "")}.jpg"))).ToArray();
        foreach (var (n, t) in held) Give(m, n, t);
        var r = new ColorRect { Size = new Vector2(W, H), Material = m, MouseFilter = MouseFilterEnum.Ignore };
        r.TreeExiting += () => { foreach (var (n, t) in held) { m.P(n, default); t.Dispose(); } };
        host.AddChild(r);
        return m;
    }

    /// The stone ledge's top edge.
    protected float LedgeY => TouchInput.Phone ? H - 30 * W / 1600 : H - 142 * W / 1920;
    /// PC lengths: across go with the width, down with the height.
    protected float Sx => W / 1920;
    protected float Sy => H / 1200;
    static readonly Color Dusk = new(0.043f, 0.04f, 0.11f);

    /// What to do, in the light over the cards: `a` left and `b` right on a PC, under each other beside the title on a phone.
    /// Returns where the cards may begin.
    protected float Prompts(Control host, string a, string b, float x0, float x1, string title)
    {
        var gold = new Color(0.46f, 0.3f, 0.05f);
        if (!TouchInput.Phone)
        {
            float mid = (x0 + x1) / 2, y = 186 * Sy;
            Edged(Exact(host, a, Title, 25, Bark, new Rect2(x0, y, mid - x0 - 10, 40), HorizontalAlignment.Left), Sheet);
            Edged(Exact(host, b, Title, 25, Bark, new Rect2(mid + 10, y, x1 - mid - 10, 40), HorizontalAlignment.Right), Sheet);
            return 250 * Sy;
        }
        float from = Title.GetStringSize(Lang.Tr(title), HorizontalAlignment.Left, -1, 44).X + M + CH + 46;
        if (x1 - from > 210)
        {
            Edged(Exact(host, a, Title, 21, Bark, new Rect2(from, 26, x1 - from, 36), HorizontalAlignment.Right), Sheet);
            Edged(Exact(host, b, Title, 21, gold, new Rect2(from, 62, x1 - from, 36), HorizontalAlignment.Right), Sheet);
            return 114;
        }
        Edged(Exact(host, a, Title, 21, Bark, new Rect2(x0, 114, (x1 - x0) * 0.6f, 36), HorizontalAlignment.Left), Sheet);   // a tablet: no room beside the title
        Edged(Exact(host, b, Title, 21, gold, new Rect2(x0 + (x1 - x0) * 0.6f, 114, (x1 - x0) * 0.4f, 36), HorizontalAlignment.Right), Sheet);
        return 158;
    }

    /// Places for `n` cards in rows of `cols`, as large as `area` lets them, in its middle.
    protected static Rect2[] Places(Rect2 area, int n, int cols, float gx, float gy)
    {
        int rows = (n + cols - 1) / cols;
        float w = Math.Min((area.Size.X - (cols - 1) * gx) / cols, (area.Size.Y - (rows - 1) * gy) / rows * 0.686f), h = w / 0.686f;
        var at = area.Position + (area.Size - new Vector2(cols * w + (cols - 1) * gx, rows * h + (rows - 1) * gy)) / 2;
        return Enumerable.Range(0, n).Select(i => new Rect2(at.X + i % cols * (w + gx), at.Y + i / cols * (h + gy), w, h)).ToArray();
    }

    /// A card you can't take any more (all are chosen): darker, never see-through, or the arches show in its text.
    protected static readonly Color Passed = new(0.7f, 0.69f, 0.74f);
    /// A chosen card: a gold outline and a check on its top right corner.
    protected static void Chosen(Control host, Rect2 r, Control card)
    {
        // the glow lies behind the card: a box's shadow is filled, over the card it was a yellow film
        var glow = new Panel { Position = new Vector2(-3, -3), Size = r.Size + new Vector2(6, 6), MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true };
        glow.AddThemeStyleboxOverride("panel", Box(new Color(1, 0.76f, 0.24f), default, 0, 8, 10, new Color(1, 0.76f, 0.24f, 0.6f)));
        card.AddChild(glow);
        var frame = new Panel { Position = r.Position - new Vector2(4, 4), Size = r.Size + new Vector2(8, 8), MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", Box(new Color(0, 0, 0, 0), new Color(0.91f, 0.68f, 0.235f), 3, 8));
        host.AddChild(frame);
        float q = TouchInput.Phone ? 18 : 16;
        var badge = new Control { Position = new Vector2(r.End.X - 4, r.Position.Y + 4) - new Vector2(q, q), Size = new Vector2(q, q) * 2, MouseFilter = MouseFilterEnum.Ignore };
        badge.Draw += () =>
        {
            var c = new Vector2(q, q);
            badge.DrawCircle(c, q, new Color(1, 0.95f, 0.8f)); badge.DrawCircle(c, q - 2, new Color(0.94f, 0.72f, 0.25f));
            badge.DrawPolyline(new[] { c + new Vector2(-0.45f, 0) * q, c + new Vector2(-0.12f, 0.36f) * q, c + new Vector2(0.46f, -0.36f) * q }, Ink, 3, true);
        };
        host.AddChild(badge);
    }

    /// The buttons on the night side: `b` the way on, `a` (or null) beside it.
    protected void NightButtons(Control host, (string Text, Action Do)? a, string b, Action on)
    {
        bool ph = TouchInput.Phone;
        float x0 = CrackX(H) + (ph ? 46 : 65 * Sx), x1 = W - (ph ? M : 32 * Sx), h = ph ? CH : 78 * Sx, y = ph ? H - 28 - CH : H - 114 * Sx, gap = 20;
        if (a is not { } l) { if (!ph) { float cx = 1616 * Sx, w = 444 * Sx; (x0, x1) = (cx - w / 2, cx + w / 2); } Solid(host, new Rect2(x0, y, x1 - x0, h), b, on, true); return; }
        float lw = (x1 - x0 - gap) * (ph ? 0.5f : 0.43f);
        Solid(host, new Rect2(x0, y, lw, h), l.Text, l.Do, false);
        Solid(host, new Rect2(x0 + lw + gap, y, x1 - x0 - lw - gap, h), b, on, true);
    }

    /// The touched card on the night side: large before the brass dial, its name, numbers and text (PC); the card beside its
    /// name and numbers, its text under them (phone). Null = the dial alone.
    protected void ShowCard(Control host, CardData? c)
    {
        foreach (var n in host.GetChildren()) { host.RemoveChild(n); n.QueueFree(); }
        void Lit(RichTextLabel rt) { rt.AddThemeConstantOverride("outline_size", 7); rt.AddThemeColorOverride("font_outline_color", Dusk); }
        if (!TouchInput.Phone)
        {
            float cx = 1616 * Sx, cy = 500 * Sy, h = 500 * Sy, dial = 600 * Sy, w = 530 * Sx;
            Pic(host, GD.Load<Texture2D>("res://assets/observatory/dial.webp"), new Vector2(cx, cy) - new Vector2(dial, dial) / 2, new Vector2(dial, dial));
            if (c == null) return;
            Card(host, c, new Vector2(cx, cy), h, 0, 1f, large: true);
            float y = cy + h / 2 + 24 * Sy;
            Edged(Exact(host, c.Name.ToUpperInvariant(), Title, 30, GoldLight, new Rect2(cx - w / 2, y, w, 42)), Dusk); y += 44;
            if (c.IsMonster) { Edged(Exact(host, $"★{c.Level}   {Lang.Tr("ATK")} {c.AtkText}   {Lang.Tr("DEF")} {c.DefText}", BodyBold, 22, GoldLight, new Rect2(cx - w / 2, y, w, 32)), Dusk); y += 36; }
            y += 6;
            var rt = CardText(host, c, new Vector2(cx - w / 2, y), new Vector2(w, H - 114 * Sx - 14 - y), 21, light: false, min: 13);
            rt.Text = "[center]" + rt.Text + "[/center]"; Lit(rt);
            return;
        }
        if (c == null) return;
        float x0 = CrackX(H * 0.5f) + 56, room = W - M - x0, top = 40, ch = room < 520 ? 230 : 290, cw = ch * 0.686f;
        Card(host, c, new Vector2(x0 + cw / 2, top + ch / 2), ch, 0, 1f, large: true);
        float tx = x0 + cw + 30, tw = W - M - tx;
        // names wrap between words, never inside one: a word too wide for the column (POLYMERIZATION on a 16:10 tablet) takes the name down a size
        string nm = Lang.Tr(c.Name.ToUpperInvariant());
        int ns = 24;
        float High() => Title.GetMultilineStringSize(nm, HorizontalAlignment.Left, tw - 10, Z(ns)).Y;   // the label breaks a line a little sooner than the font's measure
        while (ns > 14 && (nm.Split(' ').Max(wd => Title.GetStringSize(wd, HorizontalAlignment.Left, -1, Z(ns)).X) > tw - 10 || High() > ch * 0.45f)) ns--;
        float nh = High();
        Edged(Kit.Put(host, c.Name.ToUpperInvariant(), Title, Z(ns), GoldLight, new Vector2(tx, top), new Vector2(tw, nh), wrap: true), Dusk).MouseFilter = MouseFilterEnum.Ignore;
        float ty = top + nh + 10;
        void Row(string s, Font f, int size, Color ink, float h) { Edged(Exact(host, s, f, size, ink, new Rect2(tx, ty, tw, h), HorizontalAlignment.Left), Dusk); ty += h + 4; }
        string kind = (c.IsMonster ? $"{Lang.Tr(c.Attribute)}  ·  {Lang.Tr(c.Race)}" : $"{Lang.Tr(c.Frame)} {Lang.Tr(c.Kind.ToString())}").ToUpperInvariant();
        bool split = c.IsMonster && BodyBold.GetStringSize(kind, HorizontalAlignment.Left, -1, 15).X > tw;   // a tablet's narrow column: OSCURIDAD over LANZADOR DE CONJUROS
        foreach (var s in split ? kind.Split("  ·  ") : new[] { kind }) Row(s, Thin, 21, Silver, split ? 27 : 32);
        if (c.IsMonster) { Row($"{Lang.Tr("LEVEL")} {c.Level}", Thin, 21, Silver, 32); Row($"{Lang.Tr("ATK")} {c.AtkText}   {Lang.Tr("DEF")} {c.DefText}", Title, 25, GoldLight, 38); }
        float by = H - 28 - CH, from = Math.Max(top + ch, ty) + 18;
        Lit(CardText(host, c, new Vector2(x0, from), new Vector2(room, by - from - 14), 21, light: false, min: 15));
    }

    // ---------------------------------------------------------------- the packs

    // One wrapper picture (384 x 624, 12 of air round 360 x 600) is all a pack needs: whole, its body under the tear, or the strip torn off.
    const string PackCode = @"shader_type canvas_item;
uniform float part = 0.0;   // 0 the pack with the cut running across it, 1 its body, 2 the strip, bent
uniform float cut = 0.0;    // 0..1 how far the cut has run from the left
void fragment() {
  vec2 p = UV * vec2(384.0, 624.0) - 12.0; vec2 q = p;
  if (part > 1.5) q.y -= 26.0 * pow((p.x - 180.0) / 180.0, 2.0);
  float line = 62.0 + 7.0 * sin(q.x / 360.0 * 3.14159) + sin(q.x * 0.21) * 1.1 + sin(q.x * 0.47 + 1.0) * 0.8, e = q.y - line;
  vec4 c = texture(TEXTURE, (q + 12.0) / vec2(384.0, 624.0));
  float aa = max(fwidth(p.y), 0.6);
  if (part < 0.5) {
    float run = smoothstep(cut * 384.0, cut * 384.0 - 14.0, q.x);
    c.rgb = mix(c.rgb, vec3(1.0, 0.98, 0.86), run * smoothstep(4.5, 1.5, abs(e)));
  } else {
    float inside = part < 1.5 ? e : -e;
    c.rgb = mix(c.rgb, vec3(0.99, 0.99, 1.0), smoothstep(6.0 + aa, 6.0, inside));
    c.rgb = mix(c.rgb, vec3(0.1, 0.06, 0.15), smoothstep(1.4 + aa, 1.2, inside) * 0.7);
    c.a *= smoothstep(-aa * 0.5, aa * 0.5, inside);
  }
  COLOR = c * vec4(COLOR.rgb, COLOR.a);
}";
    const string RaysCode = @"shader_type canvas_item;
uniform float power = 0.0; uniform float turn = 0.0;
" + CrackFn + @"
void fragment() {
  vec2 p = UV * 2.0 - 1.0; float r = length(p), a = atan(p.y, p.x) + turn;
  float beam = smoothstep(0.55, 1.0, abs(sin(a * 13.0))) * smoothstep(1.0, 0.25, r) * step(p.y, 0.1), glow = exp(-r * r * 5.0);
  COLOR = vec4(1.0, 0.94, 0.72, (beam * 0.62 + glow * 0.85) * power * smoothstep(0.0, -0.03, crack_d(SCREEN_UV, TIME)));
}";

    /// A booster pack `h` high (its wrapper, 600 of its own units), its middle at `at`. Torn: its mouth stands open, and what is in
    /// `Inside` (in the pack's own units) rises out of it, behind its front.
    protected sealed partial class Booster : Control
    {
        public readonly Control Inside = new() { MouseFilter = MouseFilterEnum.Ignore };
        readonly TextureRect front, mouth; readonly ShaderMaterial m;
        public TextureRect? Strip;
        public bool Torn { get; private set; }
        static Texture2D Tex(string n) => GD.Load<Texture2D>($"res://assets/observatory/{n}.webp");
        TextureRect Lay(Texture2D t, Vector2 size, ShaderMaterial? mat)
        {
            var r = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Texture = t, Material = mat, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
            AddChild(r); r.Position = new Vector2(-12, -12); r.Size = size;
            return r;
        }
        public Booster(int kind, Vector2 at, float h, bool torn, Shader code)
        {
            Size = new Vector2(360, 600); PivotOffset = Size / 2; Position = at - Size / 2; Scale = Vector2.One * (h / 600); MouseFilter = MouseFilterEnum.Ignore;
            m = new ShaderMaterial { Shader = code };
            mouth = Lay(Tex("mouth"), new Vector2(384, 140), null); mouth.Visible = false;
            AddChild(Inside);
            front = Lay(Tex($"pack_{kind}"), new Vector2(384, 624), m);
            if (torn) Tear(false);
        }
        public void Cut(float to) => m.P("cut", to);
        /// The top comes off; `fly`: its strip is there to drift away.
        public void Tear(bool fly)
        {
            Torn = mouth.Visible = true; m.P("part", 1f);
            if (fly) { Strip = Lay(front.Texture, new Vector2(384, 624), new ShaderMaterial { Shader = m.Shader }.P("part", 2f)); Strip.PivotOffset = new Vector2(192, 50); }
        }
    }
    protected static Booster Pack(Control host, int kind, Vector2 at, float h, bool torn, float tilt = 0)
    {
        var p = new Booster(kind, at, h, torn, S(ref packShader, PackCode)) { Rotation = tilt };
        host.AddChild(p);
        return p;
    }

    /// The moment a pack opens, over the light side: it comes up from `from`, the foil is cut across, light and `n` cards rise face
    /// down, then the cards go to `to` one after another and `land(i)` turns each up. No shake, no zoom (user). A tap calls `skip`.
    /// Free the returned layer to stop it.
    protected Control OpenPack(Control host, int kind, Vector2 from, float small, int n, Rect2[] to, Texture2D back, Action<int> land, Action skip)
    {
        var over = new Control { Size = new Vector2(Math.Min(CrackX(0), CrackX(H)) - 10, LedgeY), ZIndex = 5 };
        host.AddChild(over);
        Click(over, skip);
        bool ph = TouchInput.Phone;
        float h = H * (ph ? 0.5f : 0.465f); var mid = new Vector2(over.Size.X / 2, LedgeY - h / 2 - 8);
        var ray = new ShaderMaterial { Shader = S(ref raysShader, RaysCode) }.P("aspect", W / H).P("top", Top).P("bottom", Bottom);
        float rs = H * 1.15f; var rays = new ColorRect { Material = ray, Size = new Vector2(rs, rs), Position = new Vector2(mid.X, mid.Y - h * 0.39f) - new Vector2(rs, rs) / 2, MouseFilter = MouseFilterEnum.Ignore };
        over.AddChild(rays);
        var p = Pack(over, kind, from, small, false);
        var fan = new TextureRect[n]; const float fh = 362, fw = fh * 0.686f;
        for (int i = 0; i < n; i++) { fan[i] = Pic(p.Inside, back, new Vector2(180 - fw / 2, 84), new Vector2(fw, fh)); fan[i].PivotOffset = new Vector2(fw / 2, 499); fan[i].Visible = false; }

        async void Run()
        {
            while (Transition.Busy) { await over.ToSignal(over.GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(over) || !over.IsInsideTree()) return; }
            var tw = over.CreateTween();   // the layer's own: gone with it
            tw.TweenCallback(Callable.From(() => PackSound("md/se/SE_PACKOPEN_02_PACKOUT_1pack", -9))).SetDelay(0.05);
            tw.TweenProperty(p, "position", mid - p.Size / 2, 0.36).SetDelay(0.1).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.Parallel().TweenProperty(p, "scale", Vector2.One * (h / 600), 0.36).SetDelay(0.1).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenCallback(Callable.From(() => PackSound("md/se/SE_PACKOPEN_03_CUT", -5)));
            tw.TweenMethod(Callable.From<float>(p.Cut), 0f, 1.05f, 0.24);
            tw.TweenCallback(Callable.From(() => { p.Tear(true); foreach (var f in fan) f.Visible = true; PackSound("md/se/SE_PACKOPEN_05_CARDOUT", -5); }));
            tw.TweenMethod(Callable.From<float>(v => { ray.P("power", v); ray.P("turn", v * 0.05f); }), 0f, 1f, 0.34);
            tw.Parallel().TweenCallback(Callable.From(() =>
            {
                if (p.Strip is not { } s) return;
                var fly = over.CreateTween().SetParallel();
                fly.TweenProperty(s, "position", s.Position + new Vector2(300, -70), 0.75).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                fly.TweenProperty(s, "rotation", 0.42f, 0.75).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                fly.TweenProperty(s, "modulate:a", 0f, 0.3).SetDelay(0.45);
            }));
            for (int i = 0; i < n; i++)
            {
                tw.Parallel().TweenProperty(fan[i], "position:y", -279f, 0.36).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                tw.Parallel().TweenProperty(fan[i], "rotation", Mathf.DegToRad((i - (n - 1) / 2f) * Math.Min(5, 36f / Math.Max(1, n))), 0.36).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            }
            tw.TweenInterval(0.1);
            tw.TweenCallback(Callable.From(Deal));
        }
        void Deal()
        {
            var last = over.CreateTween().SetParallel();
            last.TweenProperty(p, "modulate:a", 0f, 0.28).SetDelay(0.06);
            last.TweenMethod(Callable.From<float>(v => ray.P("power", v)), 1f, 0f, 0.4);
            for (int i = 0; i < n; i++)
            {
                int k = i;
                if (to.Length == 0) continue;   // the bonus pack: its kits appear in their rows
                // from where the fan holds it to its place: a card of its own on this layer, so it isn't behind the pack
                var f = fan[i]; var xf = over.GetGlobalTransform().AffineInverse() * f.GetGlobalTransform();
                var c = Pic(over, back, Vector2.Zero, to[i].Size); c.PivotOffset = to[i].Size / 2;
                c.Position = xf * (f.Size / 2) - to[i].Size / 2; c.Rotation = xf.Rotation; float s0 = f.Size.X * xf.Scale.X / to[i].Size.X; c.Scale = new Vector2(s0, s0);
                f.Visible = false;
                var tw = c.CreateTween(); double wait = i * 0.035;
                tw.TweenProperty(c, "position", to[i].Position, 0.34).SetDelay(wait).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                tw.Parallel().TweenProperty(c, "rotation", 0f, 0.34).SetDelay(wait);
                tw.Parallel().TweenProperty(c, "scale", Vector2.One, 0.34).SetDelay(wait);
                tw.TweenProperty(c, "scale:x", 0f, 0.08);
                tw.TweenCallback(Callable.From(() => { c.Visible = false; if (k % 2 == 0) PackSound("md/se/SE_CARD_MOVE_01", -10); land(k); }));
            }
            if (to.Length == 0) for (int k = 0; k < Math.Max(1, n); k++) land(k);
            last.Chain().TweenInterval(to.Length == 0 ? 0.05 : 0.34 + 0.08 + n * 0.035);
            last.Chain().TweenCallback(Callable.From(over.QueueFree));
        }
        Run();
        return over;
    }

    AudioStreamPlayer? packSfx;
    void PackSound(string name, float db)
    {
        if (Shooting) return;
        if (packSfx == null) { packSfx = new AudioStreamPlayer { Bus = "Sound", MaxPolyphony = 6 }; AddChild(packSfx); }
        packSfx.Stream = GD.Load<AudioStream>($"res://assets/audio/{name}.wav"); packSfx.VolumeDb = db; packSfx.Play();
    }
}
