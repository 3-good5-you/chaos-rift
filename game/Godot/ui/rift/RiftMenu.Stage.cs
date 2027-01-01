using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The theatre stage, the look of the COLLECTION (user's pick 2026-12-26): an ivory curtain by day, a blue one in the spotlight at night. The tabs are
/// pennants on the beam, search and filters a paper ticket, the picked choice on it red, what you look at hangs in a gold frame under a lamp.
/// `theatre` turns the Deck Builder's stone (StonePlate, StoneChoice, StonePager, sheets) into these, so both places share one search and one
/// filter panel. Paintings: tools/regular_map/stage.py; cloth and paper are drawn here.
public abstract partial class RiftMenu
{
    protected bool theatre;
    protected static readonly Color Wine = new(0.59f, 0.14f, 0.23f), Candle = new(1, 0.94f, 0.78f), StageInk = new(0.165f, 0.1f, 0.063f);
    static readonly Color ClothEdge = new(0.54f, 0.4f, 0.22f), Thread = new(0.75f, 0.54f, 0.19f), Ivory0 = new(0.85f, 0.745f, 0.57f), Ivory1 = new(0.984f, 0.94f, 0.847f), Paper0 = new(1, 0.98f, 0.925f), Paper1 = new(0.945f, 0.875f, 0.73f),
        Red0 = new(0.486f, 0.1f, 0.17f), Red1 = new(0.72f, 0.196f, 0.29f), RedEdge = new(0.35f, 0.08f, 0.125f), ThreadLight = new(1, 0.84f, 0.48f);

    /// Rift() with the stage instead of its own ground.
    protected void Curtain() { theatre = true; Scenery("curtain"); }
    /// Where the pennants hang: just under the beam's edge.
    protected float Beam => 14 * H / (TouchInput.Phone ? 720f : 1200f);

    // ---------------------------------------------------------------- cloth

    static Vector2[] PennantShape(float w, float h, float d) => new[] { new Vector2(d, 0), new Vector2(w - d, 0), new Vector2(w - d, h - 14 - d * 0.6f), new Vector2(w / 2, h + 4 - d * 1.1f), new Vector2(d, h - 14 - d * 0.6f) };
    static Vector2[] Moved(Vector2[] p, Vector2 by) => p.Select(q => q + by).ToArray();
    static void Outline(CanvasItem c, Vector2[] p, Color col, float w) => c.DrawPolyline(p.Append(p[0]).ToArray(), col, w, true);
    static void ClothShadow(CanvasItem c, Vector2[] p) { c.DrawColoredPolygon(Moved(p, new Vector2(2, 5)), new Color(0.16f, 0.08f, 0.03f, 0.2f)); c.DrawColoredPolygon(Moved(p, new Vector2(4, 9)), new Color(0.16f, 0.08f, 0.03f, 0.13f)); }

    /// One pennant, `h` to its tip, red (the open tab) or ivory.
    static void DrawPennant(CanvasItem c, float w, float h, bool red, bool hov, params float[] studs)
    {
        var p = PennantShape(w, h, 0); ClothShadow(c, p);
        Color a = red ? Red0 : Ivory0, b = red ? Red1 : Ivory1; if (hov) { a = a.Lightened(0.12f); b = b.Lightened(0.12f); }
        float mid = h * 0.6f, k = (h - 14 - mid) / (h + 4 - mid); var low = b.Darkened(red ? 0.16f : 0.07f); var side = b.Lerp(low, k);
        c.DrawPolygon(new[] { p[0], p[1], new Vector2(w, mid), new Vector2(0, mid) }, new[] { a, a, b, b });
        c.DrawPolygon(new[] { new Vector2(0, mid), new Vector2(w, mid), p[2], p[3], p[4] }, new[] { b, b, side, low, side });
        Outline(c, p, red ? RedEdge : ClothEdge, 1.6f); Outline(c, PennantShape(w, h, 7), red ? ThreadLight : Thread, red ? 2.4f : 1.6f);
        foreach (float x in studs) { var at = new Vector2(w * x, 2); c.DrawCircle(at, 7, new Color(0.35f, 0.23f, 0.03f), antialiased: true); c.DrawCircle(at, 5.6f, new Color(0.88f, 0.65f, 0.24f), antialiased: true); c.DrawCircle(at - new Vector2(1.6f, 1.6f), 2.2f, new Color(1, 0.93f, 0.7f), antialiased: true); }
    }

    static void Chevron(CanvasItem c, Vector2 at, float dir, float z, Color col, float w) => c.DrawPolyline(new[] { at + new Vector2(-dir * z * 0.36f, -z), at + new Vector2(dir * z * 0.58f, 0), at + new Vector2(-dir * z * 0.36f, z) }, col, w, true);

    /// The tabs: a pennant each, the open one red and longer. Returns the setter: the new one drops, the old one rolls up.
    protected Action<int> Pennants(Control host, string[] labels, int on, float x, float w, float gap, float h, float size, Action<int> pick)
    {
        // one size for all the words
        Font f = Title; float n = size; bool Over() => labels.Any(s => f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, (int)n).X > w - 20);
        while (n > size * 0.78f && Over()) n--;
        if (Over()) { f = BodyBold; n = size; while (n > 14 && Over()) n--; }
        float up = h * 0.8f; int now = on; var len = new float[labels.Length]; var roots = new Control[labels.Length]; var words = new Label[labels.Length]; var hov = new bool[labels.Length];
        void Lay(int i) { words[i].Size = new Vector2(w - 20, len[i] - 14); roots[i].QueueRedraw(); }
        void Ink_(int i) => words[i].AddThemeColorOverride("font_color", i == now ? Candle : new Color(0.35f, 0.235f, 0.11f));
        for (int i = 0; i < labels.Length; i++)
        {
            int k = i; len[i] = i == on ? h : up;
            var c = roots[i] = new Control { Position = new Vector2(x + i * (w + gap), Beam), Size = new Vector2(w, h), MouseFilter = MouseFilterEnum.Ignore };
            host.AddChild(c);
            c.Draw += () => DrawPennant(c, w, len[k], k == now, hov[k] && k != now, 0.12f, 0.88f);
            words[i] = Exact(c, labels[i], f, n, Candle, new Rect2(10, 0, w - 20, up - 14));
            Lay(i); Ink_(i);
            Click(c, () => { if (k != now) { UiSound(false); pick(k); } }, o => { hov[k] = o; c.QueueRedraw(); });
        }
        return to_ =>
        {
            if (to_ == now) return;
            int was = now; now = to_; Ink_(was); Ink_(to_);
            foreach (var (i, to, s) in new[] { (to_, h, 0.32), (was, up, 0.18) })
            {
                var t = roots[i].CreateTween();
                t.TweenMethod(Callable.From<float>(v => { len[i] = v; Lay(i); }), len[i], to, s).SetTrans(i == to_ ? Tween.TransitionType.Back : Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            }
        };
    }

    /// TopBack() on the stage: a small ivory pennant from the same beam, in the same corner as every back button.
    void BackPennant(Control host)
    {
        bool ph = TouchInput.Phone; float w = ph ? 86 : 62, h = (ph ? 96 : 104) * (ph ? 1 : Math.Min(1, H / 1200)); bool hov = false;
        var root = new Control { Name = "Back", Position = new Vector2(BackAt.X - 1, Beam), Size = new Vector2(w, h) };
        host.AddChild(root);
        root.Draw += () => { DrawPennant(root, w, h, false, hov, 0.5f); Chevron(root, new Vector2(w / 2 - (hov ? 3 : 0), h * 0.5f), -1, ph ? 17 : 13, Wine, ph ? 6.5f : 5); };
        Click(root, OnBack, on => { if (on) UiSound(false); hov = on; root.QueueRedraw(); });
        if (host == this) Callable.From(() => { if (IsInstanceValid(root) && root.GetParent() == this) MoveChild(root, -1); }).CallDeferred();
    }

    /// A page arrow: a small pennant lying on its side, its tip the way.
    Control Flag(Control host, Vector2 mid, int dir, Action act)
    {
        const float w = 48, h = 34; var c = new Control { Position = mid - new Vector2(32, 26), Size = new Vector2(64, 52) }; bool hov = false;
        host.AddChild(c);
        Vector2[] Shape(float q) => new[] { (-w / 2 + q, -h / 2 + q), (w / 2 - 12 - q * 0.4f, -h / 2 + q), (w / 2 + 1 - q * 1.3f, 0), (w / 2 - 12 - q * 0.4f, h / 2 - q), (-w / 2 + q, h / 2 - q) }.Select(p => new Vector2(32 + dir * (p.Item1 + (hov ? 3 : 0)), 26 + p.Item2)).ToArray();
        c.Draw += () =>
        {
            var p = Shape(0); ClothShadow(c, p); var (a, b) = hov ? (Colors.White, Ivory1) : (Ivory1, Ivory1.Lerp(Ivory0, 0.4f));
            c.DrawPolygon(p, new[] { a, a, a.Lerp(b, 0.5f), b, b }); Outline(c, p, ClothEdge, 1.5f); Outline(c, Shape(4.5f), Thread, 1.4f);
            Chevron(c, new Vector2(32 + dir * (3 + (hov ? 3 : 0)), 26), dir, 7, Wine, 3.2f);
        };
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
        return c;
    }

    // ---------------------------------------------------------------- paper

    /// The ticket: notched at both ends, torn into parts at `cuts` (from its left edge).
    protected Control Ticket(Control host, Rect2 r, params float[] cuts)
    {
        var c = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(c);
        c.Draw += () =>
        {
            float w = c.Size.X, h = c.Size.Y, e = 13; const float n = 9; var p = new List<Vector2>();
            void Arc(Vector2 at, float rad, float from, float to) { for (int i = 0; i <= 10; i++) p.Add(at + Vector2.FromAngle(Mathf.Lerp(from, to, i / 10f)) * rad); }
            p.Add(Vector2.Zero); foreach (float x in cuts) Arc(new Vector2(x, 0), n, Mathf.Pi, 0);
            p.Add(new Vector2(w, 0)); Arc(new Vector2(w, h / 2), e, -Mathf.Pi / 2, -Mathf.Pi * 1.5f);
            p.Add(new Vector2(w, h)); foreach (float x in cuts.Reverse()) Arc(new Vector2(x, h), n, 0, -Mathf.Pi);
            p.Add(new Vector2(0, h)); Arc(new Vector2(0, h / 2), e, Mathf.Pi / 2, -Mathf.Pi / 2);
            c.DrawStyleBox(ticketShade, new Rect2(4, 4, w - 8, h - 6));
            var shape = p.ToArray(); c.DrawPolygon(shape, shape.Select(q => Paper0.Lerp(Paper1, q.Y / h)).ToArray()); Outline(c, shape, ClothEdge, 1.6f);
            var ends = cuts.Prepend(0).Append(w).ToArray();
            for (int i = 0; i + 1 < ends.Length; i++) { float a = ends[i] + (i == 0 ? 20 : 12), b = ends[i + 1] - (i + 2 == ends.Length ? 20 : 12); c.DrawStyleBox(ticketLine, new Rect2(a, 6, b - a, h - 12)); }
            foreach (float x in cuts) for (float y = n + 6; y < h - n - 4; y += 6.5f) c.DrawCircle(new Vector2(x, y), 1.3f, ClothEdge);
        };
        return c;
    }
    static readonly StyleBoxFlat ticketShade = Box(new Color(0.3f, 0.18f, 0.05f, 0.3f), default, 0, 6, 9, new Color(0.23f, 0.13f, 0.03f, 0.3f), new Vector2(2, 6)), ticketLine = Hollow(new Color(0.75f, 0.54f, 0.19f, 0.85f), 4);
    static StyleBoxFlat Hollow(Color c, int radius) { var b = Box(default, c, 1.5f, radius); b.DrawCenter = false; return b; }

    /// The quiet button of this place, for Solid()'s black one: ivory with a gold thread.
    Control ClothKey(Control host, Rect2 r, string s, Action act)
    {
        var c = new Control { Position = r.Position, Size = r.Size }; bool hov = false; int round = (int)(r.Size.Y / 2);
        host.AddChild(c);
        c.Draw += () => { c.DrawStyleBox(Box(hov ? Colors.White : Ivory1, ClothEdge, 2, round, 7, new Color(0.16f, 0.08f, 0.03f, 0.35f), new Vector2(0, 4)), new Rect2(Vector2.Zero, c.Size)); c.DrawStyleBox(Hollow(Thread, round - 5), new Rect2(new Vector2(6, 6), c.Size - new Vector2(12, 12))); };
        Fit(c, s, Title, Math.Max(23, (int)(r.Size.Y * 0.3f)), 15, Wine, new Rect2(18, 0, r.Size.X - 36, r.Size.Y));
        Click(c, () => { UiSound(true); act(); }, on => { if (on) UiSound(false); hov = on; c.QueueRedraw(); });
        return c;
    }

    // ---------------------------------------------------------------- what hangs there

    /// The gilded frame round a picture lying at `pic`.
    protected void Gilded(Control host, Rect2 pic, float k) => Slab(host, "curtain_frame", pic.Grow(26 * k), 24, 56, k);

    const string DullCode = @"shader_type canvas_item; uniform float aspect = 1.0; uniform float radius = 0.0;
void fragment() {
  vec2 h = vec2(aspect, 1.0) * 0.5 - radius; float d = length(max(abs(UV - 0.5) * vec2(aspect, 1.0) - h, 0.0)) - radius;
  COLOR.rgb = mix(vec3(dot(COLOR.rgb, vec3(0.3, 0.59, 0.11))), COLOR.rgb, 0.34) * vec3(0.68, 0.66, 0.64) + 0.13;
  if (radius > 0.0) COLOR.a *= 1.0 - smoothstep(-0.004, 0.004, d);
}";
    static Shader? dullShader; static ShaderMaterial? dull;
    /// What you don't own (a card, a prize): solid, its colours gone dull (see-through ones showed the curtain, user 2026-12-26).
    protected static ShaderMaterial Dulled(float aspect = 1, float radius = 0) => new ShaderMaterial { Shader = S(ref dullShader, DullCode) }.P("aspect", aspect).P("radius", radius);
    static void Dull(Control card, bool on) { if (card.GetChildren().OfType<TextureRect>().LastOrDefault() is { } p) p.Material = on ? dull ??= Dulled() : null; }

    static Font? tight;
    /// Title with its letters close: names under small pictures.
    protected static Font Tight => tight ??= Fonts.Spaced(Sys(new[] { "Perpetua Titling MT", "Castellar" }, 700), 1);

    /// The shadows of what hangs in a list, one node for all of them: the soft ones are a shader each, and a list cut them into a box.
    protected static void Hang(Control host, params Rect2[] all) { var c = new Control { MouseFilter = MouseFilterEnum.Ignore }; c.Draw += () => { foreach (var r in all) c.DrawStyleBox(hungShade, r); }; host.AddChild(c); }
    static readonly StyleBoxFlat hungShade = Box(new Color(0.2f, 0.12f, 0.05f, 0.3f), default, 0, 8, 8, new Color(0.2f, 0.12f, 0.05f, 0.26f), new Vector2(3, 6));

    static readonly StyleBoxFlat ringBox = Box(new Color(0.93f, 0.7f, 0.3f), new Color(0.42f, 0.27f, 0.03f), 1, 8, 10, new Color(1, 0.72f, 0.2f, 0.75f)), roundRing = Box(new Color(1, 0.76f, 0.26f, 0.55f), default, 0, 999, 16, new Color(1, 0.72f, 0.2f, 0.6f));
    /// The gold light round the picked one, behind it.
    protected static Panel Ring(Control host, Rect2 r, bool round = false) { var p = Plate(host, round ? r.Grow(-r.Size.X * 0.06f) : r.Grow(4), round ? roundRing : ringBox); return p; }
    /// The picked card's ring in a list: it comes and goes with `on`, the card stays.
    protected static void RingCard(Control card, bool on)
    {
        var ring = card.HasMeta("ring") ? card.GetMeta("ring").As<Control>() : null;
        if (on == (ring != null)) return;
        if (!on) { card.RemoveMeta("ring"); ring!.QueueFree(); return; }
        var host = card.GetParent<Control>(); ring = Ring(host, new Rect2(card.Position, card.Size)); host.MoveChild(ring, card.GetIndex()); card.SetMeta("ring", ring);
    }

    const string FadeCode = @"shader_type canvas_item; uniform float cut = 100000.0; varying float y; void vertex() { y = VERTEX.y; } void fragment() { COLOR.a *= mix(0.12, 1.0, smoothstep(cut, cut - 58.0, y)); }";
    static Shader? fadeShader;
    /// A card's text on the night side, always one size; one with more to read scrolls (gold bar, the last lines fade): the wheel, a finger, or `turn`.
    protected ScrollContainer Reader(Control host, CardData d, Rect2 r, int size, bool centre)
    {
        var sc = new ScrollContainer { Position = r.Position, Size = r.Size, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sc.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        string text = LabText.Card(Lang.Desc(d), false); var mat = new ShaderMaterial { Shader = S(ref fadeShader, FadeCode) };
        var t = new RichTextLabel { BbcodeEnabled = true, Text = centre ? "[center]" + text + "[/center]" : text, FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass, Material = mat };
        t.AddThemeFontOverride("normal_font", BodyRegular); t.AddThemeFontOverride("bold_font", BodyBold);
        t.AddThemeFontSizeOverride("normal_font_size", size); t.AddThemeFontSizeOverride("bold_font_size", size); t.AddThemeConstantOverride("line_separation", 3);
        t.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = centre ? 14 : 0, ContentMarginRight = 14 });   // air beside the bar
        t.AddThemeColorOverride("default_color", Night1); t.AddThemeColorOverride("font_outline_color", NightEdge); t.AddThemeConstantOverride("outline_size", 6);
        host.AddChild(sc); sc.AddChild(t);
        var bar = sc.GetVScrollBar(); GoldBar(bar);
        void Cut() => mat.P("cut", bar.MaxValue - bar.Page - bar.Value > 2 ? (float)(bar.Value + bar.Page) : 100000f);
        bar.ValueChanged += _ => Cut(); bar.Changed += Cut;
        return sc;
    }
    protected Texture2D StageLamp => Stone("curtain_lamp");
    /// Is there more text than fits?
    protected static bool Longer(ScrollContainer sc) => sc.GetVScrollBar() is { } b && b.MaxValue > b.Page + 1;
}
