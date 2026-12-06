using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// FX Lab "summons", LOCKED 2026-12-05 for 2.5 and played in real duels (SummonFx in DuelField.Signature.cs):
/// Summoned Skull = violet mist with the skull's own face looming in it, Dark Magician Girl = ribbon cocoon, Elemental
/// HERO Neos = aurora veil. Built from Master Duel textures (assets/vfx/md4), every piece soft-edged (M4 soft) and no
/// Flash() point lights (they lit the glossy zone tiles into hard boxes); nothing lands on or scars the table. Still
/// camera, lit table; each ends by burning the card in. One sound track per effect (game/tools/summonsfx.py).
/// Lab rows 121-123.
public partial class DuelField
{
    void SummonLabRows(Action<int, string, Func<int, Task>, string[]> row)
    {
        void Card(int n, string name, params (string Idea, Func<View, St, Task> Fx)[] ideas) =>
            row(n, name, style => { var v = Of(0, name); return ideas[style - 1].Fx(v, Mon(v, 2, 0)); }, ideas.Select(x => x.Idea).ToArray());
        Card(121, "Summoned Skull", ("violet mist + skull", SkullMist));   // round 3: picked (A) 2026-12-05
        Card(122, "Dark Magician Girl", ("ribbon cocoon", DmgRibbons));   // round 3: B picked; designed sound track
        Card(123, "Elemental HERO Neos", ("aurora veil", NeosAurora));   // round 3: B picked; MD-sample sound track
    }

    static readonly Color SuPurple = new(0.62f, 0.32f, 1f), SuPale = new(0.86f, 0.75f, 1f);
    static readonly Color DgPink = new(1f, 0.45f, 0.78f), DgCyan = new(0.45f, 0.85f, 1f), DgPale = new(1f, 0.85f, 0.95f);
    static readonly Color NeBlue = new(0.45f, 0.78f, 1f), NePale = new(0.85f, 0.95f, 1f), NeViolet = new(0.55f, 0.4f, 1f);

    MeshInstance3D Piece(string frag, Vector3 at, Vector2 size, double life, Color col, Color col2, Basis basis, bool mix, params (string, Variant)[] u)
    {
        var q = FxQuad(frag, at, size, life, col, basis, mix, null, u);
        ((ShaderMaterial)q.MaterialOverride).SetShaderParameter("col2", col2);
        return q;
    }

    static ShaderMaterial M(MeshInstance3D q) => (ShaderMaterial)q.MaterialOverride;

    // ================================================================ Dark Magician Girl

    /// A star-shaped spark of glitter that falls with a little drift and twinkles out.
    void Glitter(Vector3 at, Color c, Vector3 vel, double life, float size, float fall = 0.6f)
    {
        var q = FxQuad(SparkleFx, at, new Vector2(size, size), life, c, Bill);
        float ph = R(0, 6.28);
        q.CreateTween().TweenMethod(Callable.From<float>(k => { float s = k * (float)life; q.Position = at + vel * s + Vector3.Down * fall * s * s + Bill.X * Mathf.Sin(ph + s * 6) * 0.04f; }), 0f, 1f, life);
    }

    /// A soft satin ribbon with a moving sheen; UV.x runs along it (1 = the head), UV.y across.
    const string RibbonFx = @"void fragment() {
  float y = abs(UV.y - 0.5) * 2.0;
  float sheen = 0.55 + 0.45 * sin(UV.x * 40.0 - TIME * 8.0 + seed);
  float edge = smoothstep(1.0, 0.75, y);
  float trim = exp(-pow((y - 0.82) / 0.06, 2.0));
  ALBEDO = mix(col.rgb * (0.7 + 0.5 * sheen), vec3(1.0), trim * 0.6 + pow(sheen, 6.0) * 0.35);
  ALPHA = edge * smoothstep(0.0, 0.25, UV.x) * amt * (0.75 + 0.25 * sheen);
}";

    /// A ribbon drawn along `path(u)` for u in `span()` (both re-read every frame), `width` tall, laid as a strip.
    MeshInstance3D Ribbon(Func<float, Vector3> path, Func<(float From, float To)> span, float width, Color c, double life)
    {
        var im = new ImmediateMesh();
        var m = FxMat(RibbonFx, c, false, null, ("amt", 1f));
        var mi = new MeshInstance3D { Mesh = im, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-6, -6, -6), new Vector3(12, 12, 12)) };
        world.AddChild(mi);
        mi.CreateTween().TweenMethod(Callable.From<float>(_ =>
        {
            var (u0, u1) = span();
            im.ClearSurfaces();
            if (u1 - u0 < 0.002f) return;
            im.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            const int N = 70;
            for (int i = 0; i <= N; i++)
            {
                float k = i / (float)N, u = Mathf.Lerp(u0, u1, k);
                var q = path(u); var hw = Vector3.Up * width * 0.5f * (0.4f + 0.6f * Mathf.Sin(Mathf.Min(1, k * 1.3f) * Mathf.Pi / 2));
                im.SurfaceSetUV(new Vector2(k, 0)); im.SurfaceAddVertex(q + hw);
                im.SurfaceSetUV(new Vector2(k, 1)); im.SurfaceAddVertex(q - hw);
            }
            im.SurfaceEnd();
        }), 0f, 1f, life);
        mi.CreateTween().TweenCallback(Callable.From(mi.QueueFree)).SetDelay(life);
        return mi;
    }

    /// C: a pink and a blue ribbon spiral up out of the zone and wind round each other into a glowing cocoon, which
    /// spins, then the ribbons whip open outward and fall away in a shower of glitter as she burns in.
    async Task DmgRibbons(View v, St at)
    {
        var p = Grid3(at);
        Snd("C_SUM_DMG_RIBBON");   // one designed track: silk swishes + rising bell arpeggio, glow chime at 0.95, whip + glitter burst at 1.35
        FxQuad(GroundGlowFx, p + Vector3.Up * 0.02f, new Vector2(1.6f, 1.6f), 2.6, DgPink);
        double t0 = Time.GetTicksMsec() / 1000.0; float open = 0f;   // open: 0 wrapped .. 1 whipped away
        double Now() => Time.GetTicksMsec() / 1000.0 - t0;
        Func<float, Vector3> Helix(float phase) => u =>
        {
            float h = u * 1.5f, rad = Mathf.Lerp(0.62f, 0.34f, Mathf.Sin(Mathf.Min(1, u) * Mathf.Pi) * 0.9f) * (1 + open * 2.2f);
            float a = phase + u * 1.7f * Mathf.Tau + (float)Now() * (2.5f + open * 6f);
            return p + new Vector3(Mathf.Cos(a) * rad, h * (1 - open * 0.4f) + 0.05f, Mathf.Sin(a) * rad * 0.85f);
        };
        (float, float) Span() { float g = Mathf.Clamp((float)Now() / 0.85f, 0, 1); g = 1 - (1 - g) * (1 - g); return (Mathf.Max(0, open * 1.1f - 0.1f), g); }
        var r1 = Ribbon(Helix(0), Span, 0.13f, DgPink, 2.4);
        var r2 = Ribbon(Helix(Mathf.Pi), Span, 0.13f, DgCyan, 2.4);
        for (int i = 0; i < 20; i++) { double d = i * 0.045; After(d, () => Glitter(p + new Vector3(R(-0.4, 0.4), R(0.1, 1.1), R(-0.3, 0.3)), DgPale, new Vector3(0, R(0.1, 0.3), 0), 0.8, 0.12f, 0f)); }
        await Wait(0.9);
        // the cocoon glows
        var core = FxStand(PillarFx, p, new Vector2(0.9f, 1.4f), 0.8, DgPink, false, null, ("amt", 0.5f));
        FxQuad(CoreGlowFx, p + Vector3.Up * 0.6f, new Vector2(1.4f, 1.4f), 0.7, DgPale, Bill);
        await Wait(0.45);
        // the ribbons whip open
        CreateTween().TweenMethod(Callable.From<float>(k => open = k), 0f, 1f, 0.5).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        Anim(M(r1), "amt", 1f, 0f, 0.45, 0.1); Anim(M(r2), "amt", 1f, 0f, 0.45, 0.1);
        FxQuad(RingFx, p + Vector3.Up * 0.04f, new Vector2(2.5f, 2.5f), 0.5, DgPale);
        for (int i = 0; i < 40; i++)
        {
            double d = R(0, 0.3); var c = i % 3 == 0 ? DgCyan : i % 3 == 1 ? DgPink : Colors.White;
            After(d, () => Glitter(p + new Vector3(R(-0.9, 0.9), R(0.6, 1.5), R(-0.7, 0.7)), c, new Vector3(R(-0.3, 0.3), R(0, 0.3), R(-0.3, 0.3)), R(0.9, 1.3), R(0.1, 0.2), 1.2f));
        }
        await BuildIn(v, at, DgPink, 0.45, new Vector2(0.5f, 0.5f), 7f, null, 0.5f);
        Cue("land");
        await Wait(0.8);
    }

    // ================================================================ shared

    // ================================================================ the kit: Master Duel textures, layered (round 2)

    /// A cell (or a flipbook run when `flip`) of an md4 texture (Master Duel, assets/vfx/md4), on CellFx.
    MeshInstance3D M4(string tex, Vector3 at, Vector2 size, double life, Color col, Basis? basis = null, Vector2? grid = null, int cell = -1,
        bool flip = false, bool keep = false, float boost = 1.6f, float fin = 0.04f, float fout = 0.4f, bool mix = false, float soft = 0.18f)
    {
        var g = grid ?? Vector2.One; int n = (int)(g.X * g.Y);
        return FxQuad(CellFx, at, size, life, col, basis ?? Bill, mix, "md4/" + tex, ("grid", g), ("cell", (float)(cell < 0 ? GD.RandRange(0, n - 1) : cell)), ("flip", flip ? 1f : 0f),
            ("keep", keep ? 1f : 0f), ("boost", boost), ("amt", 1f), ("fin", fin), ("fout", fout), ("soft", soft));
    }

    /// `q` grows from `s0` to `s1` (times its size) over `dur`, easing out (rings, bursts).
    static void Grow(Node3D q, float s0, float s1, double dur, Tween.TransitionType tr = Tween.TransitionType.Cubic)
    {
        q.Scale = Vector3.One * s0;
        q.CreateTween().TweenProperty(q, "scale", Vector3.One * s1, dur).SetTrans(tr).SetEase(Tween.EaseType.Out);
    }

    /// A standing piece whose foot stays on `foot` while it grows up from nothing (pillars, eruptions).
    MeshInstance3D Rise(string tex, Vector3 foot, Vector2 size, double life, Color col, double up, float boost = 1.8f, Vector2? grid = null, int cell = 0)
    {
        var q = M4(tex, foot + Bill.Y * size.Y / 2, size, life, col, Bill, grid, cell, boost: boost, fin: 0.02f, fout: 0.45f);
        q.CreateTween().TweenMethod(Callable.From<float>(k => { float e = 1 - (1 - k) * (1 - k) * (1 - k); q.Scale = new Vector3(1, Mathf.Max(0.01f, e), 1); q.Position = foot + Bill.Y * size.Y * e / 2; }), 0f, 1f, up);
        return q;
    }

    /// The layered hit every summon here lands with: white-hot core, a spiked burst, a cross glint, a flat shock ring
    /// racing out over the table, a standing spike ring, a puff of light rays; `col` tints, `pale` is the hot colour.
    /// No Flash(): a point light lights the glossy zone tiles into hard boxes (rejected 2026-12-05).
    void SummonHit(Vector3 p, Color col, Color pale, float size = 1f)
    {
        var c = p + Vector3.Up * 0.35f;
        FxQuad(CoreGlowFx, c, new Vector2(1.6f, 1.6f) * size, 0.35, pale, Bill);
        var rays = M4("rays", c, new Vector2(2.4f, 2.4f) * size, 0.4, pale, Bill * new Basis(Vector3.Back, R(0, 6.28)), boost: 2f, fin: 0.01f, fout: 0.7f); Grow(rays, 0.5f, 1.2f, 0.4);
        for (int i = 0; i < 2; i++) { var sp = M4("impspike", c, new Vector2(1.7f, 1.7f) * size, 0.3, i == 0 ? pale : col, Bill * new Basis(Vector3.Back, R(0, 6.28)), new Vector2(2, 2), boost: 2.2f, fin: 0.01f, fout: 0.6f); Grow(sp, 0.6f, 1.25f, 0.3); }
        var x = M4("impx", c, new Vector2(1.3f, 1.3f) * size, 0.3, Colors.White, Bill, new Vector2(2, 2), boost: 2.4f, fin: 0.01f, fout: 0.6f); Grow(x, 0.7f, 1.4f, 0.3);
        var flat = M4("shockring", p + Vector3.Up * 0.03f, new Vector2(1f, 1f) * size, 0.55, pale, Flat, boost: 2.2f, fin: 0.01f, fout: 0.7f); Grow(flat, 0.6f, 3.4f, 0.55);
        var stand = M4("spikering", c, new Vector2(1f, 1f) * size, 0.45, col, Bill, boost: 2f, fin: 0.01f, fout: 0.6f); Grow(stand, 0.5f, 2.4f, 0.45);
    }

    /// Smoke from the MD 8x8 flipbook, rolling out from `p` in a ring along the table.
    void SmokeRoll(Vector3 p, Color c, float r, int n, float size, double life = 1.0)
    {
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n + R(-0.15, 0.15); var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a) * 0.8f);
            var q = M4("smk88", p + dir * r * 0.4f + Vector3.Up * 0.12f, new Vector2(size, size) * R(0.85, 1.15), life, c, Bill * new Basis(Vector3.Back, R(0, 6.28)), new Vector2(8, 8), flip: true, boost: 1f, fin: 0.06f, fout: 0.55f, mix: true);
            var to = p + dir * r + Vector3.Up * R(0.15, 0.35);
            q.CreateTween().TweenProperty(q, "position", to, life).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        }
    }

    /// Electric arcs from MD's lightning sheet flickering over the table round `p` (flat), or standing when `stand`.
    void Sparkle4(Vector3 p, Color c, float r, double dur, int n, bool stand = false)
    {
        for (int i = 0; i < n; i++)
        {
            double d = R(0, dur * 0.9);
            After(d, () =>
            {
                float a = R(0, 6.28); var at = p + new Vector3(Mathf.Cos(a) * r * R(0.3, 1), stand ? R(0.1, 0.9) : 0.04f, Mathf.Sin(a) * r * R(0.3, 0.9));
                var b = stand ? Bill * new Basis(Vector3.Back, R(-1.4, 1.4)) : Flat * new Basis(Vector3.Back, a + Mathf.Pi / 2 + R(-0.4, 0.4));
                M4("tnd14", at, new Vector2(R(0.6, 1.0), R(0.18, 0.26)), R(0.08, 0.15), c, b, new Vector2(1, 4), boost: 2.6f, fin: 0.01f, fout: 0.5f);
            });
        }
    }

    // ================================================================ Summoned Skull (round 2: MD layered)

    /// A face taken from the card's own picture (`crop` = x, y, w, h in its UV), glowing out of smoke: its bright parts
    /// only, wavering, eaten at the edges by drifting noise; `amt` brings it in.
    const string GhostFx = @"uniform vec4 crop = vec4(0.0, 0.0, 1.0, 1.0);
void fragment() {
  float n = texture(noise, UV * 1.4 + vec2(seed, -TIME * 0.18)).r; float n2 = texture(noise, UV * 3.0 + vec2(TIME * 0.1, seed)).r;
  vec2 uv = crop.xy + (UV + (vec2(n, n2) - 0.5) * 0.035) * crop.zw;
  vec3 c = texture(tex, uv).rgb; float lum = dot(c, vec3(0.3, 0.59, 0.11));
  float v = smoothstep(0.3, 0.75, lum);
  float mask = smoothstep(1.0, 0.4, length((UV - 0.5) * vec2(1.7, 1.5)));
  float eat = smoothstep(1.0 - amt, 1.15 - amt, n * 0.7 + mask * 0.5);
  ALBEDO = mix(col.rgb, vec3(1.0, 0.9, 1.0), v * v * 0.35) * (0.45 + 0.6 * v);
  ALPHA = clamp(v * mask * eat * 1.3, 0.0, 1.0) * env(0.05, 0.2);
}";

    /// B: black-violet mist wisps circle the zone and climb in a spiral, a violet light column rising inside them with
    /// lightning flickering through it; the wisps snap inward (a ring of light closes on the zone), then blow out
    /// with the layered hit and Skull burns in.
    async Task SkullMist(View v, St at)
    {
        var p = Grid3(at);
        Snd("C_SUM_SKULL_MIST");   // one designed track: wind, drone, crackle, the skull's roar at 0.62, the riser, the hit at 1.53
        var dark = new Color(0.16f, 0.08f, 0.22f, 0.9f);
        SmokeRoll(p, dark, 0.5f, 8, 1.0f, 1.6);
        var wisps = new List<MeshInstance3D>();
        for (int i = 0; i < 10; i++)
        {
            float a0 = i * Mathf.Tau / 10; int k = i;
            var w = M4("wisps", p, new Vector2(0.9f, 0.9f), 1.6, i % 2 == 0 ? dark : new Color(0.45f, 0.2f, 0.7f, 0.8f), Bill, new Vector2(2, 2), boost: 1.2f, fin: 0.15f, fout: 0.25f, mix: i % 2 == 0);
            w.CreateTween().TweenMethod(Callable.From<float>(e =>
            {
                float a = a0 + e * 5.5f, rad = 0.95f - 0.25f * e, h = 0.15f + e * 0.9f + 0.12f * Mathf.Sin(a0 * 3);
                w.Position = p + new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad * 0.8f);
                w.Transform = new Transform3D(Bill * new Basis(Vector3.Back, a * 0.7f), w.Position);
            }), 0f, 1f, 1.25);
            wisps.Add(w);
        }
        var col = Rise("rise", p, new Vector2(1.1f, 2.2f), 1.5, SuPurple, 0.6, 1.4f);
        Sparkle4(p, SuPale, 0.45f, 1.2, 16, true);
        // the skull looms in the mist: Summoned Skull's own face from its picture, glowing violet, growing slowly
        var gp = p + Vector3.Up * 1.3f + Vector3.Back * 0.05f;
        var skull = FxQuad(GhostFx, gp, new Vector2(1.5f, 1.5f), 1.65, new Color(0.7f, 0.4f, 1f), Bill, false, null, ("amt", 0f), ("crop", new Vector4(0.22f, 0.02f, 0.56f, 0.56f)));
        M(skull).SetShaderParameter("tex", CardArt.Picture(v.Card.Data));
        After(0.5, () => { Anim(M(skull), "amt", 0f, 1f, 0.45, 0, Tween.TransitionType.Sine, Tween.EaseType.Out); Grow(skull, 0.85f, 1.12f, 0.75, Tween.TransitionType.Sine); });
        After(0.62, () => { FxQuad(CoreGlowFx, gp - Vector3.Up * 0.75f, new Vector2(0.9f, 0.9f), 0.6, SuPurple, Bill); Sparkle4(gp - Vector3.Up * 0.75f, SuPale, 0.4f, 0.5, 8, true); });
        await Wait(1.25);
        // it is pulled down into the zone with the mist
        skull.CreateTween().TweenProperty(skull, "position", p + Vector3.Up * 0.35f, 0.26).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        skull.CreateTween().TweenProperty(skull, "scale", Vector3.One * 0.3f, 0.26).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        // the mist snaps in: a ring of light closes on the zone
        var ring = M4("spikering", p + Vector3.Up * 0.04f, new Vector2(3.2f, 3.2f), 0.28, SuPale, Flat, boost: 2.2f, fin: 0.05f, fout: 0.2f);
        ring.CreateTween().TweenProperty(ring, "scale", Vector3.One * 0.2f, 0.28).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        foreach (var w in wisps) { var from = w.Position; w.CreateTween().TweenProperty(w, "position", p + Vector3.Up * 0.4f, 0.25).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In); }
        await Wait(0.28);
        if (IsInstanceValid(skull)) skull.QueueFree();
        foreach (var w in wisps) if (IsInstanceValid(w)) w.QueueFree();
        SummonHit(p, SuPurple, SuPale, 1.15f);
        SmokeRoll(p, dark, 1.4f, 14, 1.0f, 1.1);
        await BuildIn(v, at, SuPale, 0.45, new Vector2(0.5f, 1f), 8f, (s, k) => { if (GD.Randf() < 0.6f) Crawl(s, SuPale); s.Set("glow_col", SuPurple); s.Set("glow", (1 - k) * 0.7f); });
        Cue("land");
        await Wait(0.8);
    }

    // ================================================================ Elemental HERO Neos (round 3)
    // Round 2 rejected: its light pieces showed hard box edges and the meteor's landing (crater, rocks, dust) ruined
    // the field. Round 3: every light here falls off softly to nothing (procedural glows or soft-edged MD pieces),
    // and nothing lands on or marks the table: Neos arrives in the air above the zone and burns in.

    /// Northern-light curtain: soft rays of light hanging down, bright at the hem and fading up and to the sides,
    /// rippling; `amt` lets it grow up from the hem (0..1).
    const string AuroraFx = @"void fragment() {
  float x = UV.x, y = 1.0 - UV.y;   // y: 0 at the hem, 1 at the top
  float n = texture(noise, vec2(x * 1.3 + TIME * 0.07 + seed, y * 0.2 - TIME * 0.04)).r;
  float r1 = texture(noise, vec2(x * 3.5 + n * 0.5 - TIME * 0.12 + seed * 2.0, 0.37)).r;
  float rays = 0.2 + 2.0 * r1 * r1 * r1;
  float hem = smoothstep(0.0, 0.3, y) * smoothstep(1.0, 0.45, y);
  float sides = smoothstep(0.0, 0.45, x) * smoothstep(1.0, 0.55, x);
  float grow = smoothstep(amt + 0.05, amt - 0.25, y + (n - 0.5) * 0.2);
  vec3 c = mix(col.rgb, col2.rgb, smoothstep(0.1, 0.8, y + (n - 0.5) * 0.3));
  ALBEDO = c * (0.8 + rays * 0.6);
  ALPHA = clamp(rays * hem * sides * grow * 1.1, 0.0, 1.0) * env(0.05, 0.3);
}";

    /// B: curtains of northern light rise round the zone, teal at the hem and violet above, rippling while stars twinkle
    /// in them; they sweep inward and fold together into one soft seam of light over the zone, which opens: Neos burns
    /// in from its middle and the light drifts up into the stars.
    async Task NeosAurora(View v, St at)
    {
        var p = Grid3(at);
        Snd("C_SUM_NEOS_AURORA");   // one designed track: airy shimmer pad 0-1.1, the fold 1.1, the seam opening 1.35
        var teal = new Color(0.35f, 1f, 0.85f);
        var veils = new List<(MeshInstance3D Q, float A)>();
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5 + 0.3f;
            var q = Piece(AuroraFx, p, new Vector2(1.3f, 2.0f), 1.75, i % 2 == 0 ? teal : NeBlue, NeViolet, Bill, false, ("amt", 0f));
            Anim(M(q), "amt", 0f, 1.1f, 0.8, i * 0.06, Tween.TransitionType.Sine, Tween.EaseType.Out);
            veils.Add((q, a));
        }
        double t0 = Time.GetTicksMsec() / 1000.0; float fold = 0f;
        var mover = CreateTween();
        mover.TweenMethod(Callable.From<float>(_ =>
        {
            float s = (float)(Time.GetTicksMsec() / 1000.0 - t0);
            foreach (var (q, a0) in veils)
            {
                if (!IsInstanceValid(q)) continue;
                float a = a0 + s * 0.9f, rad = 0.9f * (1 - fold * 0.95f);
                q.Position = p + new Vector3(Mathf.Cos(a) * rad, 0.95f + 0.04f * Mathf.Sin(s * 3 + a0), Mathf.Sin(a) * rad * 0.7f);
                q.Scale = new Vector3(1 - fold * 0.75f, 1, 1);
            }
        }), 0f, 1f, 1.75);
        for (int i = 0; i < 22; i++) { double d = R(0.2, 1.1); After(d, () => FxQuad(SparkleFx, p + new Vector3(R(-0.9, 0.9), R(0.4, 1.7), R(-0.6, 0.6)), new Vector2(0.22f, 0.22f) * R(0.6, 1.2), R(0.4, 0.7), NePale, Bill)); }
        await Wait(1.1);
        // they sweep in and fold into one seam of light
        CreateTween().TweenMethod(Callable.From<float>(k => fold = k), 0f, 1f, 0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        await Wait(0.25);
        var seam = FxQuad(CoreGlowFx, p + Vector3.Up * 0.75f, new Vector2(0.35f, 2.2f), 0.75, NePale, Bill);
        seam.CreateTween().TweenProperty(seam, "scale:x", 4f, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        var hot = FxQuad(CoreGlowFx, p + Vector3.Up * 0.6f, new Vector2(1.2f, 1.2f), 0.45, teal, Bill); Grow(hot, 0.5f, 1.6f, 0.45, Tween.TransitionType.Sine);
        await Wait(0.1);
        foreach (var (q, _) in veils) if (IsInstanceValid(q)) Anim(M(q), "amt", 1.1f, -0.3f, 0.35, 0);
        for (int i = 0; i < 26; i++) { double d = R(0, 0.5); var c = i % 3 == 0 ? teal : i % 3 == 1 ? NeViolet : NePale; After(d, () => Glitter(p + new Vector3(R(-0.4, 0.4), R(0.3, 1.3), R(-0.3, 0.3)), c, new Vector3(R(-0.15, 0.15), R(0.5, 1.0), 0), R(0.9, 1.3), R(0.07, 0.13), -0.2f)); }
        await BuildIn(v, at, teal, 0.5, new Vector2(0.5f, 0.5f), 7f, (s, k) => { s.Set("glow_col", NeBlue); s.Set("glow", (1 - k) * 0.7f); }, 0.4f);
        Cue("land");
        await Wait(0.8);
    }
}
