using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// FX Lab round "OG icons" (2026-11-21): twelve iconic early cards that had no signature effect yet. Every card has
/// three different ideas, each with its own sound, and every idea comes as a dark-table and a lit-table version
/// (user rule 2026-11-13). Rows 101-112; all in one batch.
public partial class DuelField
{
    void Batch7Rows(Action<int, string, Func<int, Task>, string[]> row)
    {
        void Ico(int n, string name, Color tint, params (string Idea, Func<Action, Task> Run)[] ideas)
        {
            var opts = ideas.Select((x, i) => $"{(char)('A' + i)} · {x.Idea}").ToArray();   // lit only: dark tables are for the Gods (user 2026-11-21)
            row(n, name, style => ideas[style - 1].Run(() => { }), opts);
        }
        Ico(101, "Summoned Skull", SkViolet, ("rift rises", SkullRift), ("plasma charge", SkullPlasma), ("shadow-flame ring", SkullFlames));
        Ico(102, "Dark Magician Girl", DmgPink, ("spiral of stars", DmgSpiral), ("dark burning", DmgBurning), ("sparkle shower", DmgShower));
        Ico(103, "Gaia The Fierce Knight", GaGold, ("cavalry charge", GaiaCharge), ("twin lances", GaiaLances), ("whirlwind drop", GaiaWhirl));
        Ico(104, "Buster Blader", BbSteel, ("great slash", BladerSlash), ("planted sword", BladerSword), ("dragon slayer", BladerSlayer));
        Ico(105, "Blue-Eyes Ultimate Dragon", UdIce, ("three-head braid", UltimateBraid), ("vortex", UltimateVortex), ("triangle of light", UltimateTriangle));
        Ico(106, "Kuriboh", KuBrown, ("puffball shield", KuribohPuff), ("multiply", KuribohMultiply), ("bounce away", KuribohBounce));
        Ico(107, "Fissure", FiLava, ("split under it", FissureSplit), ("quake line", FissureQuake), ("magma surge", FissureMagma));
        Ico(108, "Graceful Charity", GcGold, ("angel wings", CharityWings), ("halo", CharityHalo), ("blessing light", CharityBlessing));
        Ico(109, "Snatch Steal", SnGold, ("gold chain", SnatchChain), ("lasso ring", SnatchLasso), ("shadow dash", SnatchDash));
        Ico(110, "Thousand Knives", TkSteel, ("fan volley", KnivesFan), ("closing ring", KnivesRing), ("knife rain", KnivesRain));
        Ico(111, "Solemn Judgment", SjGold, ("pillar of judgment", SolemnPillar), ("seal stamp", SolemnSeal), ("the price", SolemnPrice));
        Ico(112, "Waboku", WaBlue, ("three veils", WabokuVeils), ("three lights", WabokuLights), ("still water", WabokuWater));
    }

    /// Style 1..6 = idea A dark, A lit, B dark, ... The dark version dims the table first (light-based, effects stay
    /// bright); the idea calls `lift` on its big moment (a strike-flash, then normal light). Lit: lift does nothing.
    async Task OgVariant(int style, Color tint, Func<Action, Task>[] ideas)
    {
        int idea = (style - 1) / 2; bool dark = (style - 1) % 2 == 0;
        Action lift = () => { };
        if (dark) { lift = DarkHold(tint, 0.6); await Wait(0.6); }
        try { await ideas[Math.Min(idea, ideas.Length - 1)](lift); }
        finally { lift(); }
    }

    static readonly Color SkViolet = new(0.62f, 0.35f, 1f), SkPale = new(0.86f, 0.76f, 1f), SkDeep = new(0.2f, 0.08f, 0.35f, 0.9f);
    static readonly Color DmgPink = new(1f, 0.45f, 0.75f), DmgPale = new(1f, 0.86f, 0.95f), DmgBlue = new(0.45f, 0.5f, 1f);
    static readonly Color GaGold = new(1f, 0.82f, 0.45f), GaDust = new(0.62f, 0.54f, 0.42f, 0.55f);
    static readonly Color BbSteel = new(0.78f, 0.88f, 1f), BbBlue = new(0.4f, 0.62f, 1f);
    static readonly Color UdIce = new(0.65f, 0.85f, 1f);
    static readonly Color KuBrown = new(0.55f, 0.36f, 0.2f), KuFluff = new(0.85f, 0.7f, 0.5f);
    static readonly Color FiLava = new(1f, 0.45f, 0.12f), FiHot = new(1f, 0.85f, 0.45f), FiDust = new(0.5f, 0.42f, 0.34f, 0.55f);
    static readonly Color GcGold = new(1f, 0.88f, 0.6f);
    static readonly Color SnGold = new(1f, 0.78f, 0.35f);
    static readonly Color TkSteel = new(0.82f, 0.86f, 0.95f), TkGrip = new(0.35f, 0.2f, 0.45f);
    static readonly Color SjGold = new(1f, 0.8f, 0.4f);
    static readonly Color WaBlue = new(0.6f, 0.85f, 1f);

    Vector3 MyZone(int z) => ZonePos(Loc.Monster, z, 0);
    Vector3 DeckPos(int side) => Grid3(new St(Loc.Deck, 0, 1, false, false, side, 0, 0));
    Vector3 YouPos => MyZone(2) + new Vector3(0, 0.35f, 1.5f);   // in front of your monster row (a direct attack's end)

    // ---------------------------------------------------------------- new pieces

    /// A four-point glint (soft rays, a hot core), twinkling.
    const string SparkleFx = @"void fragment() {
  vec2 p = UV * 2.0 - 1.0; float r = length(p);
  float rays = exp(-abs(p.x) * 38.0) * exp(-abs(p.y) * 2.6) + exp(-abs(p.y) * 38.0) * exp(-abs(p.x) * 2.6);
  float core = exp(-r * r * 28.0);
  float tw = 0.65 + 0.35 * sin(TIME * 17.0 + seed * 7.0);
  ALBEDO = mix(col.rgb, vec3(1.0), core); ALPHA = clamp((rays * 0.9 + core) * tw, 0.0, 1.0) * env(0.15, 0.5) * smoothstep(1.0, 0.7, r);
}";

    MeshInstance3D Sparkle(Vector3 at, float size, double life, Color c) => FxQuad(SparkleFx, at, new Vector2(size, size), life, c, Bill);

    /// A throwing knife, point at the quad's bottom: steel blade with a running glint, dark guard and grip (col2).
    const string KnifeFx = @"void fragment() {
  float x = (UV.x - 0.5) * 2.0;
  float hw = 0.4 * (1.0 - smoothstep(0.6, 1.0, UV.y)) + 0.03;
  float body = smoothstep(0.05, -0.03, abs(x) - hw) * smoothstep(0.29, 0.31, UV.y);
  float spine = exp(-pow((x + hw * 0.25) / 0.1, 2.0)) * body;
  float guard = smoothstep(0.22, 0.24, UV.y) * smoothstep(0.31, 0.29, UV.y) * smoothstep(0.85, 0.75, abs(x));
  float grip = smoothstep(0.23, 0.21, UV.y) * smoothstep(0.3, 0.2, abs(x));
  float shine = exp(-pow((UV.y - fract(TIME * 1.4 + seed) * 1.4 + 0.2) / 0.06, 2.0)) * body;
  vec3 steel = mix(col.rgb * 0.6, vec3(1.0), clamp(spine * 0.8 + shine, 0.0, 1.0));
  float hilt = clamp(guard + grip, 0.0, 1.0);
  ALBEDO = mix(steel * 1.3, col2.rgb, hilt); ALPHA = clamp(body + hilt, 0.0, 1.0) * amt * (1.0 - smoothstep(0.88, 1.0, t));
}";

    /// A knife at `at` pointing along `dir`, `len` long, facing the camera as far as it can.
    MeshInstance3D Knife(Vector3 at, Vector3 dir, float len, double life, Color? steel = null, Color? grip = null)
    {
        var q = FxQuad(KnifeFx, at, new Vector2(len * 0.22f, len), life, steel ?? TkSteel, KnifeBasis(at, dir), true, null, ("col2", grip ?? TkGrip), ("amt", 1f));
        return q;
    }

    Basis KnifeBasis(Vector3 at, Vector3 dir)
    {
        var y = -dir.Normalized(); var z = (cam.GlobalPosition - at).Normalized();
        var x = y.Cross(z); if (x.LengthSquared() < 1e-4f) x = Vector3.Right; x = x.Normalized(); z = x.Cross(y).Normalized();
        return new Basis(x, y, z);
    }

    /// A knife flies from a to b (point first) in `dur`, sticks there `stay` s, then fades.
    void ThrowKnife(Vector3 a, Vector3 b, double delay, double dur, double stay, float len = 0.55f, Action? hit = null, Color? steel = null, Color? grip = null)
    {
        After(delay, () =>
        {
            var q = Knife(a, b - a, len, dur + stay + 0.3, steel, grip);
            var tw = q.CreateTween();
            tw.TweenProperty(q, "position", b, dur).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            if (hit != null) tw.TweenCallback(Callable.From(hit));
        });
    }

    /// A jagged split in the table along the quad's length: drawn from the left by `amt` (0..1), opened by `open`
    /// (0..1): a dark gap, its walls glowing `col`, white-hot deep inside.
    const string FissureFx = @"uniform float gap_open = 0.0;
void fragment() {
  float x = UV.x; float y = (UV.y - 0.5) * 2.0;
  float run = smoothstep(x - 0.03, x, amt * 1.04);
  float j = (texture(noise, vec2(x * 1.6 + seed, 0.3)).r - 0.5) * 0.9 + (texture(noise, vec2(x * 7.0 + seed, 0.7)).r - 0.5) * 0.35;
  float w = (0.05 + 0.3 * gap_open) * (0.35 + 0.65 * sin(x * 3.14159));
  float d = abs(y - j);
  float gap = smoothstep(w, w * 0.55, d);
  float rim = exp(-pow((d - w) / 0.05, 2.0));
  float glow = exp(-max(d - w, 0.0) * 7.0) * 0.45;
  float deep = smoothstep(0.8, 0.0, d / max(w, 0.001));
  vec3 inner = mix(vec3(0.03, 0.01, 0.0), mix(col.rgb, vec3(1.0, 0.95, 0.7), deep), gap_open * deep);
  ALBEDO = mix(inner, col.rgb * 1.3, clamp(rim * 0.8 + glow * (1.0 - gap), 0.0, 1.0));
  ALPHA = clamp(gap + rim * 0.9 + glow, 0.0, 1.0) * run * smoothstep(0.0, 0.06, x) * smoothstep(1.0, 0.94, x) * (1.0 - smoothstep(0.85, 1.0, t));
}";

    /// A split lying on the table from a to b, `width` across; returns its material (animate amt / open).
    ShaderMaterial Fissure(Vector3 a, Vector3 b, float width, double life, Color c)
    {
        var d = b - a; var mid = (a + b) / 2;
        var q = FxQuad(FissureFx, mid with { Y = 0.012f }, new Vector2(d.Length(), width), life, c, new Basis(Vector3.Up, Mathf.Atan2(-d.Z, d.X)) * Flat, true, null, ("amt", 0f));
        return (ShaderMaterial)q.MaterialOverride;
    }

    /// A soft standing curtain of light with folds, rising from its foot by amt; `hit` (UV) / `hit_t` = a ripple.
    const string VeilFx = @"uniform vec2 hit = vec2(0.5); uniform float hit_t = 0.0;
void fragment() {
  float n = texture(noise, vec2(UV.x * 1.4 + seed, UV.y * 0.5 - TIME * 0.25)).r;
  float n2 = texture(noise, vec2(UV.x * 5.0 - TIME * 0.4, UV.y * 1.2 + seed)).r;
  float folds = 0.55 + 0.45 * sin(UV.x * 24.0 + n * 6.0 + TIME * 1.5);
  float edge = smoothstep(0.0, 0.14, UV.x) * smoothstep(1.0, 0.86, UV.x) * smoothstep(0.0, 0.25, UV.y) * smoothstep(1.0, 0.92, UV.y);
  float show = smoothstep(0.0, 0.2, amt * 1.2 - (1.0 - UV.y));
  float rd = length((UV - hit) * vec2(1.0, 0.6));
  float rip = exp(-pow((rd - hit_t * 0.9) / 0.05, 2.0)) * (1.0 - hit_t) * step(0.001, hit_t);
  ALBEDO = mix(col.rgb, vec3(1.0), clamp(pow(n2, 3.0) * 0.8 + rip, 0.0, 1.0));
  ALPHA = clamp((0.12 + 0.28 * folds * n + pow(n2, 4.0) * 0.5) * edge * show + rip * edge, 0.0, 1.0) * env(0.08, 0.35);
}";

    /// A soft ring of light that stays (halos, lassos).
    const string HaloFx = @"void fragment() {
  vec2 p = UV * 2.0 - 1.0; float r = length(p);
  float n = texture(noise, vec2(atan(p.y, p.x) * 0.6 + TIME * 0.4, seed)).r;
  float ring = exp(-pow((r - 0.8) / (0.045 + 0.03 * n), 2.0));
  float glow = exp(-pow((r - 0.8) / 0.22, 2.0)) * 0.35;
  ALBEDO = mix(col.rgb, vec3(1.0), ring * 0.7); ALPHA = clamp(ring + glow, 0.0, 1.0) * env(0.12, 0.3) * amt;
}";

    /// A negation seal: two rings, ticks between them, a cross over the middle.
    const string SealFx = @"void fragment() {
  vec2 p = UV * 2.0 - 1.0; float r = length(p);
  float ring = exp(-pow((r - 0.86) / 0.035, 2.0)) + exp(-pow((r - 0.72) / 0.015, 2.0));
  vec2 q = abs(mat2(vec2(0.7071, -0.7071), vec2(0.7071, 0.7071)) * p);
  float cr = exp(-pow(min(q.x, q.y) / 0.05, 2.0)) * smoothstep(0.74, 0.7, r);
  float ticks = step(0.5, fract(atan(p.y, p.x) / 6.28318 * 36.0)) * step(0.75, r) * step(r, 0.83) * 0.6;
  float v = ring + cr + ticks;
  ALBEDO = mix(col.rgb, vec3(1.0), clamp(v * 0.4, 0.0, 1.0)); ALPHA = clamp(v, 0.0, 1.0) * env(0.04, 0.35) * amt;
}";

    /// A gold chain seen from the side along the quad's length (`links` links), reaching out by `reach`.
    const string ChainFx = @"uniform float links = 12.0; uniform float reach = 0.0;
void fragment() {
  float x = UV.x * links; float y = (UV.y - 0.5) * 2.0;
  float cell = fract(x); float odd = mod(floor(x), 2.0);
  vec2 c = vec2((cell - 0.5) * 2.0, y);
  float oval = abs(length(c * vec2(0.72, 1.5)) - 0.72);
  float ring = exp(-pow(oval / 0.13, 2.0));
  float bar = exp(-pow(y / 0.16, 2.0)) * smoothstep(1.15, 0.8, abs(c.x));
  float v = mix(ring, bar, odd);
  float shine = 0.75 + 0.6 * (1.0 - abs(y)) + 0.4 * exp(-pow(fract(UV.x * 2.0 - TIME * 1.5) - 0.5, 2.0) * 60.0);
  ALBEDO = col.rgb * shine; ALPHA = clamp(v, 0.0, 1.0) * smoothstep(reach + 0.01, reach - 0.01, UV.x) * (1.0 - smoothstep(0.85, 1.0, t));
}";

    /// A furry ball (Kuriboh's fluff): ragged fur edge, lit from the top left.
    const string FuzzFx = @"void fragment() {
  vec2 p = UV * 2.0 - 1.0; float r = length(p); float a = atan(p.y, p.x);
  float fur = texture(noise, vec2(cos(a) * 0.8 + seed, sin(a) * 0.8 + TIME * 0.1)).r;
  float hair = texture(noise, vec2(cos(a) * 5.0 + seed, sin(a) * 5.0 + r * 1.5)).r;
  float edge = 0.74 + (fur - 0.5) * 0.22 + (hair - 0.5) * 0.2;
  float body = smoothstep(edge, edge - 0.07, r);
  float shade = 0.5 + 0.5 * smoothstep(0.9, -0.7, p.y * 0.8 - p.x * 0.4);
  float rim = smoothstep(edge - 0.3, edge, r) * body;
  ALBEDO = col.rgb * shade * (0.7 + 0.55 * hair) + col2.rgb * rim * 0.45; ALPHA = body * env(0.06, 0.2) * amt;
}";

    /// A copy of a card's picture standing or lying anywhere (no real card attached); free it or burn it.
    Sheet Copy(View v, Transform3D xf) => NewSheet(CardArt.Small(v.Card.Data), xf);

    Transform3D FlatAt(Vector3 p, float spin = 0) => new(new Basis(Vector3.Up, spin), p);

    // ================================================================ 101 Summoned Skull

    /// A: a violet rift opens in the zone, dark smoke rolls out, arcs leap from its lips and the Skull builds up
    /// out of it from the near end. Rumble, then the dark hit.
    async Task SkullRift(Action lift)
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("C_mat_rumble");
        var slit = FxQuad(SlitFx, p with { Y = 0.012f }, new Vector2(0.9f, 1.3f), 2.4, SkViolet, Flat, true, null, ("amt", 0f));
        Anim((ShaderMaterial)slit.MaterialOverride, "amt", 0f, 1.6f, 0.6, 0, Tween.TransitionType.Back, Tween.EaseType.Out);
        Shake(0.04f);
        for (int i = 0; i < 9; i++) { double d = 0.2 + i * 0.07; After(d, () => Puffs(p + new Vector3(R(-0.3, 0.3), 0.05f, R(-0.5, 0.5)), 1, SkDeep, R(0.7, 1.1), 0.5f, 0.3f)); }
        for (int i = 0; i < 6; i++) { double d = 0.35 + i * 0.09; After(d, () => { var a = p + new Vector3(R(-0.15, 0.15), 0.02f, R(-0.6, 0.6)); Jag(a, a + new Vector3(R(-0.5, 0.5), R(0.4, 0.9), R(-0.2, 0.2)), SkPale, 4, 0.14, 0.35f, 0.08f); }); }
        await Wait(0.8);
        lift();
        Snd("SE_ATTACK_A_DARK_DEFAULT_01");
        Warp(p + Vector3.Up * 0.05f, 3.5f, 0.5, 1.4f); Shake(0.12f);
        FxQuad(GroundGlowFx, p with { Y = 0.02f }, new Vector2(1.8f, 1.8f), 0.7, SkViolet);
        await BuildIn(v, at, SkPale, 0.6, new Vector2(0.5f, 1f), 6f, (s, k) => { if (GD.Randf() < 0.5f) Crawl(s, SkPale); });
        Cue("land");
        await Wait(0.6);
    }

    /// B: arcs crawl in over the table from far points to a violet ball of plasma swelling over the zone; it drops
    /// into the zone and the Skull builds up with lightning over it. Electric hum, then the dark special hit.
    async Task SkullPlasma(Action lift)
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at); var core = p + Vector3.Up * 0.7f;
        Snd("SE_SOLO_GATE078_ELECTRIC");
        var orb = FxQuad(OrbFx, core, new Vector2(0.3f, 0.3f), 1.7, SkViolet, Bill, false, null, ("amt", 1.4f));
        orb.CreateTween().TweenProperty(orb, "scale", Vector3.One * 3.2f, 1.2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        for (int i = 0; i < 10; i++)
        {
            double d = i * 0.11;
            After(d, () =>
            {
                float a = R(0, 6.28); var far = p + new Vector3(Mathf.Cos(a) * R(2.2, 3.2), 0.03f, Mathf.Sin(a) * R(1.4, 2.0));
                Jag(far, core, i % 2 == 0 ? SkPale : SkViolet, 7, 0.18, 0.45f, 0.22f);
                Flash(core, SkViolet, 4f);
            });
        }
        await Wait(1.25);
        orb.CreateTween().TweenProperty(orb, "position", p + Vector3.Up * 0.1f, 0.12).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.12);
        lift();
        Snd("SE_ATTACK_A_DARK_SPECIAL_01");
        ScreenFlash(SkViolet, 0.3f, 0.3); Warp(p + Vector3.Up * 0.05f, 5f, 0.6, 2f); Shake(0.18f);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(2.8f, 2.8f), 0.55, SkPale);
        Streaks(p + Vector3.Up * 0.1f, SkPale, 18, 3.5f);
        await BuildIn(v, at, SkPale, 0.5, new Vector2(0.5f, 0.5f), 7f, (s, k) => { if (GD.Randf() < 0.8f) Crawl(s, SkPale); s.Set("glow_col", SkViolet); s.Set("glow", (1 - k) * 0.7f); });
        Cue("land");
        await Wait(0.6);
    }

    /// C: a ring of violet-black flame wide round the zone closes in on it, meets in a burst of dark fire and the
    /// Skull burns in from the middle. Fire roar, then a smoke blast.
    async Task SkullFlames(Action lift)
    {
        var v = Of(0, "Summoned Skull"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_ATTACK_A_FIRE_DEFAULT_01");
        var deepFire = new Color(0.35f, 0.12f, 0.6f);
        for (int ring = 0; ring < 5; ring++)
        {
            float rad = 1.7f - ring * 0.32f; int n = 12 - ring;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.Tau / n + ring * 0.3f; var q = p + new Vector3(Mathf.Cos(a) * rad, -0.04f, Mathf.Sin(a) * rad * 0.8f);
                double d = ring * 0.16 + i * 0.01;
                After(d, () => FxStand(SoftFireFx, q, new Vector2(0.5f, 0.85f), 0.55, deepFire, false, null, ("col2", SkPale), ("amt", 1.1f)));
            }
        }
        await Wait(0.85);
        lift();
        Snd("C_smoke_blast");
        for (int i = 0; i < 3; i++) FxStand(SoftFireFx, p + new Vector3((i - 1) * 0.25f, -0.05f, 0), new Vector2(1.1f, 2.4f), 0.9, deepFire, false, null, ("col2", SkPale), ("amt", 1.3f));
        Puffs(p + Vector3.Up * 0.1f, 5, SkDeep, 1.2f, 0.8f, 0.5f);
        Warp(p + Vector3.Up * 0.05f, 4f, 0.5, 1.5f); Shake(0.14f);
        await BuildIn(v, at, SkPale, 0.65, new Vector2(0.5f, 0.5f), 5f, null, 1.4f);
        Cue("land");
        await Wait(0.6);
    }

    // ================================================================ 102 Dark Magician Girl

    /// A: eight pink lights rise round the zone in a spiral, meet above it and burst into glints; she builds down
    /// from the top. Sparkle chime, a bright landing.
    async Task DmgSpiral(Action lift)
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at); var top = p + Vector3.Up * 1.5f;
        Snd("SE_SYS_VERIFY_KIRAKIRA_01");
        for (int i = 0; i < 8; i++)
        {
            float a0 = i * Mathf.Tau / 8;
            Orb(k => { float a = a0 + k * 2.2f * Mathf.Pi, rad = 1.0f * (1 - k * 0.85f); return p + new Vector3(Mathf.Cos(a) * rad, 0.1f + k * 1.4f, Mathf.Sin(a) * rad * 0.8f); }, i % 2 == 0 ? DmgPink : DmgPale, 1.1, 0.32f, null, Tween.EaseType.InOut);
        }
        await Wait(1.1);
        lift();
        FxQuad(CoreGlowFx, top, new Vector2(1.3f, 1.3f), 0.4, DmgPink, Bill);
        for (int i = 0; i < 14; i++)
        {
            float a = R(0, 6.28); var to = top + new Vector3(Mathf.Cos(a) * R(0.6, 1.4), R(-1.2, 0.4), Mathf.Sin(a) * R(0.3, 0.8));
            var s = Sparkle(top, R(0.25, 0.45), R(0.7, 1.0), i % 3 == 0 ? DmgBlue : DmgPink);
            s.CreateTween().TweenProperty(s, "position", to, 0.7).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        await BuildIn(v, at, DmgPink, 0.6, new Vector2(0.5f, 0f), 6f);
        Snd("SE_LAND_NORMAL_HIGH");
        Sparkle(p + new Vector3(0.25f, 0.3f, -0.3f), 0.5f, 0.6, DmgPale);
        Cue("land");
        await Wait(0.6);
    }

    /// B: her Dark Burning Attack in reverse: a pink-violet ball streaks down from high up and slams into the zone;
    /// she builds out of the blast. A whoosh, then a bright magic hit.
    async Task DmgBurning(Action lift)
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var from = p + new Vector3(-2.6f, 3.4f, -1.4f);
        Snd("SE_SMN_CMN_CARD_02");
        Orb(Line(from, p + Vector3.Up * 0.15f), DmgPink, 0.5, 0.9f);
        Orb(Line(from + new Vector3(0.1f, 0.05f, 0), p + Vector3.Up * 0.15f), DmgBlue, 0.5, 0.55f);
        await Wait(0.5);
        lift();
        Snd("SE_ATTACK_A_LIGHT_SPECIAL_01");
        ScreenFlash(DmgPink, 0.35f, 0.3); Warp(p + Vector3.Up * 0.05f, 6f, 0.6, 2.2f); Shake(0.2f); HitStop(0.05);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(3.0f, 3.0f), 0.55, DmgPink);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(1.8f, 1.8f), 0.45, DmgBlue);
        Streaks(p + Vector3.Up * 0.1f, DmgPale, 26, 4f);
        FxQuad(CoreGlowFx, p + Vector3.Up * 0.25f, new Vector2(1.8f, 1.8f), 0.35, DmgPink, Bill);
        await BuildIn(v, at, DmgPale, 0.45, new Vector2(0.5f, 0.5f), 8f);
        Cue("land");
        await Wait(0.6);
    }

    /// C: a shower of glints falls onto the zone and she builds in from the top as they land; a last twinkle at
    /// her corners. A glittering card-get sound.
    async Task DmgShower(Action lift)
    {
        var v = Of(0, "Dark Magician Girl"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_STRUCTURE_CARD_GET");
        for (int i = 0; i < 40; i++)
        {
            double d = i * 0.025;
            After(d, () =>
            {
                var x = p + new Vector3(R(-0.45, 0.45), 0, R(-0.6, 0.6));
                var s = Sparkle(x + Vector3.Up * R(1.8, 2.6), R(0.15, 0.32), 0.75, GD.Randf() < 0.25f ? DmgBlue : DmgPink);
                s.CreateTween().TweenProperty(s, "position", x + Vector3.Up * 0.05f, 0.7).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
            });
        }
        await Wait(0.65);
        lift();
        await BuildIn(v, at, DmgPink, 0.8, new Vector2(0.5f, 0f), 5f, null, 1.5f);
        Snd("SE_CARDVIEW_APPLY_02");
        foreach (var c in new[] { new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.05f), new Vector2(0.05f, 0.95f), new Vector2(0.95f, 0.95f) })
            Sparkle(p + new Vector3((c.X - 0.5f) * CW, 0.06f, (c.Y - 0.5f) * CH), 0.45f, 0.5, DmgPale);
        FxQuad(GroundGlowFx, p with { Y = 0.02f }, new Vector2(1.3f, 1.3f), 0.5, DmgPink);
        Cue("land");
        await Wait(0.6);
    }

    // ================================================================ 103 Gaia The Fierce Knight

    /// A: the card gallops in from the left edge of your field, bobbing on every stride, a dust trail and a
    /// hoofbeat on each landing; it pulls up on its zone in a cloud of dust.
    async Task GaiaCharge(Action lift)
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0);
        Place(v, at); var home = Target(v, at); var start = home.Translated(new Vector3(-4.2f, 0, 0.2f));
        Snd("C_GALE");
        const int strides = 6; const double dur = 0.9;
        Path(v, 0, dur, k =>
        {
            float e = 1 - (1 - k) * (1 - k);
            float hop = Mathf.Abs(Mathf.Sin(e * strides * Mathf.Pi)) * 0.12f * (1 - e * 0.7f);
            var t = start.InterpolateWith(home, e);
            return new Transform3D(t.Basis * new Basis(Vector3.Right, -hop * 0.8f), t.Origin + Vector3.Up * hop);
        });
        for (int i = 1; i <= strides; i++)
        {
            double tk = dur * (1 - Mathf.Sqrt(1 - i / (float)strides));
            After(tk, () => { Snd("C_mat_hit_light"); var q = v.Root.GlobalPosition; Puffs(q with { Y = 0.05f }, 2, GaDust, 0.6f, 0.25f, 0.2f); });
        }
        await Wait(dur);
        lift();
        Snd("SE_LAND_NORMAL_MIDDLE");
        var p = Grid3(at);
        for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Puffs(p + new Vector3(Mathf.Cos(a) * 0.6f, 0.05f, Mathf.Sin(a) * 0.7f), 1, GaDust, 0.8f, 0.3f, 0.1f); }
        Shake(0.1f); FxQuad(GroundGlowFx, p with { Y = 0.02f }, new Vector2(1.4f, 1.4f), 0.5, GaGold);
        Cue("land");
        await Wait(0.7);
    }

    /// B: two gold lances fly in from either side and stab down crossing over the zone; light runs from the
    /// crossing and the knight builds out of it. Two spear hits and a heavy landing.
    async Task GaiaLances(Action lift)
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var steel = new Color(1f, 0.9f, 0.6f); var grip = new Color(0.25f, 0.3f, 0.6f);
        foreach (var sx in new[] { -1f, 1f })
        {
            var tip = p + new Vector3(sx * 0.25f, 0.05f, 0);
            var from = tip + new Vector3(-sx * 2.6f, 2.4f, -0.8f);
            ThrowKnife(from, tip, sx < 0 ? 0 : 0.18, 0.22, 0.9, 1.7f, () =>
            {
                Snd("C_SPEAR"); Streaks(tip + Vector3.Up * 0.05f, GaGold, 10, 2.5f); Shake(0.06f);
                FxQuad(RingFx, tip with { Y = 0.04f }, new Vector2(0.9f, 0.9f), 0.35, GaGold);
            }, steel, grip);
        }
        await Wait(0.55);
        lift();
        Snd("SE_LAND_ADVANCE_MIDDLE");
        Warp(p + Vector3.Up * 0.05f, 3.5f, 0.45, 1.4f);
        FxQuad(GroundGlowFx, p with { Y = 0.02f }, new Vector2(1.5f, 1.5f), 0.6, GaGold);
        await BuildIn(v, at, GaGold, 0.55, new Vector2(0.5f, 0.45f), 6f);
        Cue("land");
        await Wait(0.7);
    }

    /// C: a tight whirl of dust spins up on the zone; the card drops out of the sky spinning, lands in its eye and
    /// the whirl blows out. Wind, then a gate whoosh on the landing.
    async Task GaiaWhirl(Action lift)
    {
        var v = Of(0, "Gaia The Fierce Knight"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_ATTACK_A_WIND_DEFAULT_01");
        FxQuad(DustSwirlFx, p with { Y = 0.03f }, new Vector2(2.2f, 2.2f), 1.5, new Color(0.75f, 0.65f, 0.5f, 0.9f), Flat, true, null, ("amt", 1.6f));
        for (int i = 0; i < 8; i++) { double d = i * 0.08; After(d, () => { float a = R(0, 6.28); Puffs(p + new Vector3(Mathf.Cos(a) * 0.8f, 0.05f, Mathf.Sin(a) * 0.7f), 1, GaDust, 0.7f, 0.5f, 0.1f); }); }
        await Wait(0.35);
        Place(v, at); var home = Target(v, at);
        Path(v, 0, 0.6, k =>
        {
            float e = k * k;
            return new Transform3D(new Basis(Vector3.Up, (1 - e) * 4f * Mathf.Pi) * home.Basis, home.Origin + Vector3.Up * 2.6f * (1 - e));
        });
        await Wait(0.6);
        lift();
        Snd("C_whoosh_gate");
        Streaks(p + Vector3.Up * 0.1f, new Color(0.85f, 0.75f, 0.6f), 22, 4.2f, 0.6f);
        for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; Puffs(p + new Vector3(Mathf.Cos(a) * 0.9f, 0.05f, Mathf.Sin(a) * 0.8f), 1, GaDust, 0.9f, 0.2f, 0.15f); }
        Shake(0.1f);
        Cue("land");
        await Wait(0.7);
    }

    // ================================================================ 104 Buster Blader

    /// A: one great slash of light cuts across the zone on the diagonal; the knight builds in from the cut. A
    /// bright blade swing and a snap of air.
    async Task BladerSlash(Action lift)
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_ATTACK_A_LIGHT_DEFAULT_01");
        FxQuad(CrescentFx, p + Vector3.Up * 0.6f, new Vector2(2.8f, 2.8f), 0.55, BbSteel, Bill * new Basis(Vector3.Back, -0.7f), false, null, ("amt", 1f));
        await Wait(0.18);
        lift();
        Snd("SE_ATTACK_A_EARTH_DEFAULT_01");
        var a = p + new Vector3(-0.55f, 0.04f, -0.65f); var b = p + new Vector3(0.55f, 0.04f, 0.65f);
        Arc(a, b, Colors.White, 0.6f, 0.35); Arc(a, b, BbBlue, 1.4f, 0.5);
        for (int i = 0; i < 8; i++) Streaks(a.Lerp(b, i / 7f), BbSteel, 3, 2.2f);
        Shake(0.12f); HitStop(0.05); ScreenFlash(BbSteel, 0.2f, 0.25);
        await BuildIn(v, at, BbSteel, 0.5, new Vector2(0.5f, 0.5f), 9f);
        Cue("land");
        await Wait(0.6);
    }

    /// B: a giant sword falls point down into the middle of the zone and stands there; light spreads out from its
    /// point, the knight builds in round it and the sword fades. A rift strike and a heavy landing.
    async Task BladerSword(Action lift)
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var tip = p + Vector3.Up * 0.02f;
        var q = Knife(tip + Vector3.Up * 4.5f, Vector3.Down, 2.4f, 2.0, BbSteel, new Color(0.25f, 0.3f, 0.55f));
        q.CreateTween().TweenProperty(q, "position", tip + Vector3.Up * 1.2f, 0.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.2);
        lift();
        Snd("G_rift_strike");
        Warp(tip + Vector3.Up * 0.04f, 4f, 0.5, 1.8f); Shake(0.16f); HitStop(0.04);
        FxQuad(RingFx, tip with { Y = 0.04f }, new Vector2(2.4f, 2.4f), 0.5, BbSteel);
        Puffs(tip, 6, new Color(0.6f, 0.62f, 0.7f, 0.5f), 0.8f, 0.3f, 0.5f);
        Streaks(tip + Vector3.Up * 0.05f, BbSteel, 16, 3f);
        await Wait(0.25);
        Snd("SE_LAND_ADVANCE_MIDDLE", 0.3);
        await BuildIn(v, at, BbBlue, 0.7, new Vector2(0.5f, 0.5f), 6f, (s, k) => { if (GD.Randf() < 0.3f) Sparkle(s.World(new Vector2(R(0.1, 0.9), R(0.1, 0.9))) + Vector3.Up * 0.03f, 0.2f, 0.4, BbSteel); });
        Anim((ShaderMaterial)q.MaterialOverride, "amt", 1f, 0f, 0.35);
        Cue("land");
        await Wait(0.7);
    }

    /// C: what he is known for: he builds in, then a cold glint wave runs over their side and every dragon there
    /// gets a quick cross of blade light and shudders; his own frame flares as his ATK climbs.
    async Task BladerSlayer(Action lift)
    {
        var v = Of(0, "Buster Blader"); var at = Mon(v, 2, 0); var p = Grid3(at);
        var dragons = new List<View>();
        foreach (var (name, zone) in new[] { ("Blue-Eyes White Dragon", 1), ("Curse of Dragon", 3) }) { var d = Of(1, name); Place(d, Mon(d, zone, 1)); dragons.Add(d); }
        var ox = Of(1, "Battle Ox"); Place(ox, Mon(ox, 2, 1));
        await Wait(0.3);
        Snd("SE_MONSTER_CUTIN_LIGHT");
        await BuildIn(v, at, BbSteel, 0.45, null, 6f);
        await Wait(0.2);
        lift();
        Snd("SE_BUFF_ATTACK");
        ShockRing(p, BbSteel, 0.2f, 9f, 0.6);
        foreach (var d in dragons)
        {
            var dp = d.Root.GlobalPosition;
            After(dp.DistanceTo(p) / 8.0, () =>
            {
                Snd("SE_ATTACK_A_EARTH_DEFAULT_01");
                Arc(dp + new Vector3(-0.35f, 0.06f, -0.45f), dp + new Vector3(0.35f, 0.06f, 0.45f), BbSteel, 0.5f, 0.25);
                After(0.06, () => Arc(dp + new Vector3(0.35f, 0.06f, -0.45f), dp + new Vector3(-0.35f, 0.06f, 0.45f), BbSteel, 0.5f, 0.25));
                var s = Overlay(d, 0.7); s.Set("glitch_col", BbBlue); Anim(s.M, "glitch", 0.8f, 0f, 0.6); Anim(s.M, "darken", 0.5f, 0f, 0.6);
            });
        }
        await Wait(0.5);
        FrameBurst(v, BbBlue, 0.9f, 1.35f);
        Snd("G_stat_up_soft");
        await Wait(0.9);
    }

    // ================================================================ 105 Blue-Eyes Ultimate Dragon

    List<View> ThreeBlueEyes() => Enumerable.Range(0, 3).Select(i => { var b = Of(0, "Blue-Eyes White Dragon", i); Place(b, Mon(b, i * 2, 0)); return b; }).ToList();

    /// A: the three Blue-Eyes burn away into three white lights that braid round each other as they climb over the
    /// zone, then dive into it; the Ultimate Dragon builds with lightning over it.
    async Task UltimateBraid(Action lift)
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at); var top = p + Vector3.Up * 2.0f;
        Snd("SE_SMN_FUSION_01_01");
        for (int i = 0; i < 3; i++)
        {
            var m = mats[i]; var from = m.Root.GlobalPosition + Vector3.Up * 0.2f; float ph = i * Mathf.Tau / 3;
            BurnAway(CardSheet(m), UdIce, 0.5, null, 0, 0.8f, 6f);
            Orb(k =>
            {
                var c = from.Lerp(top, Mathf.SmoothStep(0, 1, k)); float rad = 0.45f * Mathf.Sin(k * Mathf.Pi), a = ph + k * 4 * Mathf.Pi;
                return c + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad * 0.7f);
            }, i == 1 ? Colors.White : UdIce, 1.1, 0.5f, null, Tween.EaseType.InOut);
        }
        await Wait(1.1);
        Orb(Line(top, p + Vector3.Up * 0.1f), Colors.White, 0.18, 1.2f);
        await Wait(0.18);
        lift();
        Snd("SE_LAND_FUSION_HIGH");
        ScreenFlash(UdIce, 0.35f, 0.35); Warp(p + Vector3.Up * 0.05f, 6f, 0.6, 2.2f); Shake(0.22f);
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; var q = p + new Vector3(Mathf.Cos(a) * 0.7f, 0, Mathf.Sin(a) * 0.6f); LightningHit(q, UdIce, 0.6f, dim: false); }
        await BuildIn(v, at, UdIce, 0.6, new Vector2(0.5f, 0.5f), 7f, (s, k) => { if (GD.Randf() < 0.7f) Crawl(s, UdIce); });
        Cue("land");
        await Wait(0.6);
    }

    /// B: a blue vortex opens over the zone and pulls the three Blue-Eyes in, twisting; it collapses in a white
    /// flash and the Ultimate Dragon is there.
    async Task UltimateVortex(Action lift)
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at);
        Snd("SE_SMN_FUSION_02");
        var vx = FxQuad(VortexFx, p with { Y = 0.03f }, new Vector2(3.2f, 3.2f), 1.6, UdIce * new Color(0.6f, 0.6f, 0.7f), Flat, false, null, ("col2", Colors.White), ("amt", 4f));
        await Wait(0.3);
        Snd("SE_SUMMON_FUS_MATERIAL");
        foreach (var m in mats)
        {
            var s = CardSheet(m);
            s.Set("pull_to", s.Local(p + Vector3.Up * 0.05f)); s.Set("twist", 6f); s.Set("lag", 0.8f);
            Anim(s.M, "pull", 0f, 1f, 0.9, 0, Tween.TransitionType.Quad, Tween.EaseType.In);
            s.Set("glow_col", UdIce); Anim(s.M, "glow", 0f, 0.9f, 0.9);
            After(0.95, () => { if (IsInstanceValid(s.Mi)) s.Mi.QueueFree(); });
        }
        await Wait(0.95);
        vx.CreateTween().TweenProperty(vx, "scale", Vector3.One * 0.05f, 0.15).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.15);
        lift();
        Snd("SE_LAND_FUSION_MIDDLE");
        ScreenFlash(Colors.White, 0.45f, 0.3); Warp(p + Vector3.Up * 0.05f, 5f, 0.5, -2f); Shake(0.18f);
        FxQuad(CoreGlowFx, p + Vector3.Up * 0.3f, new Vector2(2.2f, 2.2f), 0.4, UdIce, Bill);
        await Materialise(v, at, UdIce, 0.35, new Vector2(0.5f, 0.5f), 7f);
        Cue("land");
        await Wait(0.6);
    }

    /// C: the three Blue-Eyes lift and stand up glowing; a beam runs from each to the middle; where the three meet
    /// the light bursts, the three burn away and the Ultimate Dragon builds.
    async Task UltimateTriangle(Action lift)
    {
        var mats = ThreeBlueEyes(); await Wait(0.4);
        var v = Of(0, "Blue-Eyes Ultimate Dragon"); var at = Mon(v, 2, 0); var p = Grid3(at); var meet = p + new Vector3(0, 0.9f, -0.2f);
        Snd("SE_SMN_FUSION_01_03");
        var sheets = new List<Sheet>();
        foreach (var m in mats)
        {
            var s = CardSheet(m); sheets.Add(s); var x0 = s.Mi.GlobalTransform;
            s.Set("glow_col", UdIce); Anim(s.M, "glow", 0f, 0.8f, 0.5);
            var up = new Transform3D(new Basis(Vector3.Right, 1.1f), x0.Origin + Vector3.Up * 0.7f);
            s.Mi.CreateTween().TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = x0.InterpolateWith(up, k)), 0f, 1f, 0.45).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        await Wait(0.55);
        foreach (var s in sheets)
        {
            var from = s.Mi.GlobalPosition; var d = meet - from;
            var basis = Basis.LookingAt(d.Normalized(), Vector3.Up) * new Basis(Vector3.Up, Mathf.Pi / 2) * new Basis(Vector3.Right, Mathf.Pi / 2);
            FxQuad(BeamFx, (from + meet) / 2, new Vector2(d.Length(), 0.35f), 0.7, UdIce, basis);
        }
        await Wait(0.4);
        lift();
        Snd("SE_ATTACK_A_DIVINE_SPECIAL_01");
        ScreenFlash(Colors.White, 0.4f, 0.35); Warp(meet, 5f, 0.6, 2f, false, Bill); Shake(0.2f);
        FxQuad(CoreGlowFx, meet, new Vector2(2.4f, 2.4f), 0.5, UdIce, Bill);
        foreach (var s in sheets) BurnAway(s, UdIce, 0.4, new Vector2(0.5f, 0.5f), 0, 0.6f, 6f);
        await BuildIn(v, at, UdIce, 0.5, new Vector2(0.5f, 0f), 7f);
        Cue("land");
        await Wait(0.6);
    }

    // ================================================================ 106 Kuriboh

    /// Their Gaia (zone 2) and your hand with Kuriboh in it: Kuriboh is first.
    (View kuri, View atk) KuribohStage()
    {
        var hand = DealHand(0, 5);
        var a = Of(1, "Gaia The Fierce Knight"); Place(a, Mon(a, 2, 1));
        return (hand[0], a);
    }

    /// A: the attack comes in; Kuriboh flies out of your hand and swells into a big fuzzy ball in front of you; the
    /// attack sinks into the fluff, squashing it, and bounces back; the ball pops into fluff. A guard thud and a pop.
    async Task KuribohPuff(Action lift)
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        await Wait(0.2);
        Fly(k, Stand(YouPos + Vector3.Up * 0.3f, 0.6f), 0.3f, Tween.TransitionType.Back);
        await Wait(0.3);
        var ball = FxQuad(FuzzFx, YouPos + Vector3.Up * 0.5f, new Vector2(1.6f, 1.6f), 1.6, KuBrown, Bill, true, null, ("col2", KuFluff), ("amt", 1f));
        ball.Scale = Vector3.One * 0.3f;
        ball.CreateTween().TweenProperty(ball, "scale", Vector3.One, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Snd("SE_CARD_MOVE_02");
        Place(k, GyOf(0)); HideFor(k, 2.0);
        Charge(a, YouPos, 0.3, 0.7f);
        await Wait(0.3);
        lift();
        Snd("SE_ATTACK_GUARD");
        var sq = ball.CreateTween();
        sq.TweenProperty(ball, "scale", new Vector3(1.25f, 0.75f, 1), 0.08);
        sq.TweenProperty(ball, "scale", Vector3.One, 0.3).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        Shake(0.06f);
        GoHome(a, 0.45f);
        await Wait(0.6);
        Snd("C_smoke_blast");
        ball.CreateTween().TweenProperty(ball, "scale", Vector3.One * 1.3f, 0.08);
        await Wait(0.08);
        ball.Visible = false;
        Puffs(YouPos + Vector3.Up * 0.5f, 6, new Color(KuFluff, 0.7f), 0.8f, 0.5f, 0.4f);
        for (int i = 0; i < 16; i++) Ember(YouPos + Vector3.Up * 0.5f, KuFluff, new Vector3(R(-1, 1), R(-0.3, 1), R(-0.6, 0.6)) * 1.5f, R(0.6, 1.0), 0.06f, -0.3f);
        await Wait(0.8);
    }

    /// B: Multiply, as in the show: Kuriboh jumps out and splits into a wall of copies across your field; the
    /// attack crashes into the wall, and the copies pop one after another. Comical pops.
    async Task KuribohMultiply(Action lift)
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        var mid = YouPos + new Vector3(0, 0.25f, -0.2f);
        Fly(k, Stand(mid, 0.6f), 0.3f, Tween.TransitionType.Back);
        await Wait(0.35);
        Snd("SE_SOLO_COMICAL_CRASH_1");
        var copies = new List<Sheet>();
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * 0.62f, z = (i % 2) * 0.25f;
            var s = Copy(k, Stand(mid, 0.6f));
            copies.Add(s);
            var to = Stand(mid + new Vector3(x, (i % 3) * 0.08f, z), 0.6f, spin: R(-0.15, 0.15));
            var from = s.Mi.GlobalTransform;
            s.Mi.CreateTween().TweenMethod(Callable.From<float>(e => s.Mi.GlobalTransform = from.InterpolateWith(to, e)), 0f, 1f, 0.3 + Math.Abs(i - 4) * 0.03).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Place(k, GyOf(0)); HideFor(k, 3.0);
        await Wait(0.45);
        Charge(a, mid, 0.3, 0.75f);
        await Wait(0.3);
        lift();
        Snd("SE_ATTACK_GUARD"); Shake(0.08f);
        GoHome(a, 0.5f);
        var order = copies.Select((s, i) => (s, i)).OrderBy(x => Math.Abs(x.i - 4)).ToList();
        for (int j = 0; j < order.Count; j++)
        {
            var s = order[j].s; double d = j * 0.09;
            After(d, () =>
            {
                if (!IsInstanceValid(s.Mi)) return;
                var at = s.Mi.GlobalPosition;
                Snd("SE_SOLO_COMICAL_CRASH_2");
                Puffs(at, 2, new Color(KuFluff, 0.6f), 0.5f, 0.4f, 0.15f);
                for (int e = 0; e < 5; e++) Ember(at, KuFluff, new Vector3(R(-0.6, 0.6), R(0, 0.8), R(-0.3, 0.3)), 0.6, 0.05f, -0.2f);
                s.Mi.QueueFree();
            });
        }
        await Wait(order.Count * 0.09 + 0.6);
    }

    /// C: Kuriboh hops in front of you and takes the hit; it tumbles away end over end into the Graveyard trailing
    /// fluff, and the attacker is left with nothing. A repel whoosh.
    async Task KuribohBounce(Action lift)
    {
        var (k, a) = KuribohStage(); await Wait(0.5);
        Charge(a, YouPos, 0.5, 0.25f);
        await Wait(0.15);
        Fly(k, Stand(YouPos + Vector3.Up * 0.2f, 0.7f), 0.3f, Tween.TransitionType.Back);
        Snd("SE_CARD_MOVE_01");
        await Wait(0.3);
        Charge(a, YouPos, 0.25, 0.7f);
        await Wait(0.25);
        lift();
        Snd("G_whoosh_repel"); Shake(0.07f); HitStop(0.04);
        Streaks(YouPos + Vector3.Up * 0.3f, KuFluff, 14, 2.5f);
        GoHome(a, 0.5f);
        var from = k.Root.GlobalTransform; var gy = GyPos(0) + Vector3.Up * 0.05f;
        var mid = from.Origin.Lerp(gy, 0.5f) + Vector3.Up * 1.3f;
        k.Tw?.Kill();
        var tw = CreateTween(); k.Tw = tw;
        tw.TweenMethod(Callable.From<float>(e =>
        {
            var pos = from.Origin.Lerp(mid, e).Lerp(mid.Lerp(gy, e), e);
            k.Root.GlobalTransform = new Transform3D(new Basis(Vector3.Forward, e * 3 * Mathf.Tau) * new Basis(Vector3.Right, 0.6f * (1 - e)), pos);
            if (GD.Randf() < 0.5f) Ember(pos, KuFluff, new Vector3(R(-0.2, 0.2), R(0, 0.3), R(-0.2, 0.2)), 0.6, 0.05f, -0.2f);
        }), 0f, 1f, 0.75).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        await Wait(0.75);
        Place(k, GyOf(0));
        Snd("SE_CEMETERY_CARD");
        FxQuad(RingFx, gy with { Y = 0.03f }, new Vector2(1.0f, 1.0f), 0.4, KuFluff);
        await Wait(0.6);
    }

    // ================================================================ 107 Fissure

    View FissureTarget() { var foes = TheirMonsters(); return foes.OrderBy(f => f.Card.Data.Atk).First(); }

    /// The weakest card drops into the table: its sheet shakes, sinks and darkens; then it is gone.
    void DropInto(Sheet s, double dur)
    {
        Anim(s.M, "flutter", 0f, 1.5f, 0.2); Anim(s.M, "sink", 0f, 1.4f, dur, 0.15, Tween.TransitionType.Quad, Tween.EaseType.In);
        Anim(s.M, "darken", 0f, 0.9f, dur, 0.15);
        var x0 = s.Mi.GlobalTransform;
        s.Mi.CreateTween().TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = new Transform3D(x0.Basis.Scaled(new Vector3(1 - 0.5f * k, 1, 1 - 0.3f * k)), x0.Origin + Vector3.Down * 0.4f * k * k)), 0f, 1f, dur + 0.15);
        After(dur + 0.2, () => { if (IsInstanceValid(s.Mi)) s.Mi.QueueFree(); });
    }

    /// A: the table splits open right under the weakest monster, glowing from deep down; the card shakes, drops in
    /// and the split grinds shut. Convulsion rumble.
    async Task FissureSplit(Action lift)
    {
        var t = FissureTarget();
        await PlayCard("Fissure", FxGreen, sound: "SE_EV_CONVULSION_OF_NATURE_a");
        var tp = t.Root.GlobalPosition;
        var m = Fissure(tp + new Vector3(-0.9f, 0, 0.15f), tp + new Vector3(0.9f, 0, -0.15f), 1.3f, 2.4, FiLava);
        Anim(m, "amt", 0f, 1f, 0.3, 0, Tween.TransitionType.Quad, Tween.EaseType.Out);
        Shake(0.05f);
        await Wait(0.3);
        lift();
        Snd("C_mat_rumble");
        Anim(m, "gap_open", 0f, 1f, 0.35, 0, Tween.TransitionType.Back, Tween.EaseType.Out);
        Flash(tp, FiLava, 6f);
        var s = CardSheet(t);
        DropInto(s, 0.6);
        for (int i = 0; i < 18; i++) { double d = 0.1 + i * 0.04; After(d, () => Ember(tp + new Vector3(R(-0.5, 0.5), 0, R(-0.1, 0.1)), FiHot, new Vector3(R(-0.1, 0.1), R(0.4, 0.9), 0), 0.9, 0.05f, 0.4f)); }
        for (int i = 0; i < 6; i++) { double d = 0.2 + i * 0.06; After(d, () => Puffs(tp + new Vector3(R(-0.6, 0.6), 0.05f, R(-0.3, 0.3)), 1, FiDust, 0.7f, 0.4f, 0.2f)); }
        await Wait(1.0);
        Snd("G_grind_scrape");
        Anim(m, "gap_open", 1f, 0f, 0.4, 0, Tween.TransitionType.Quad, Tween.EaseType.In);
        Shake(0.06f);
        await Wait(0.8);
    }

    /// B: an earthquake: the whole table jolts again and again while a split races along their monster row; every
    /// card on it shudders, only the weakest one falls in. Convulsion (second half) and a break.
    async Task FissureQuake(Action lift)
    {
        var t = FissureTarget();
        await PlayCard("Fissure", FxGreen, sound: "SE_EV_CONVULSION_OF_NATURE_b");
        var row = ZonePos(Loc.Monster, 2, 1);
        for (int i = 0; i < 3; i++) { int k = i; After(i * 0.28, () => { TableJolt(new Vector3(0, 0, 0), 9f); Shake(0.05f + k * 0.02f); }); }
        var m = Fissure(row + new Vector3(-3.4f, 0, 0.55f), row + new Vector3(3.4f, 0, 0.55f), 0.7f, 2.6, FiLava);
        Anim(m, "amt", 0f, 1f, 0.8, 0.1, Tween.TransitionType.Sine, Tween.EaseType.InOut);
        Anim(m, "gap_open", 0f, 0.35f, 0.8, 0.1);
        for (int i = 0; i < 10; i++) { float x = -3.2f + i * 0.7f; double d = 0.1 + i * 0.08; After(d, () => Puffs(row + new Vector3(x, 0.05f, 0.55f), 1, FiDust, 0.6f, 0.5f, 0.15f)); }
        await Wait(0.95);
        lift();
        Snd("SE_CARD_BREAK"); Shake(0.12f);
        var tp = t.Root.GlobalPosition;
        var m2 = Fissure(tp + new Vector3(-0.1f, 0, 0.6f), tp + new Vector3(0.1f, 0, -0.6f), 1.2f, 1.6, FiLava);
        Anim(m2, "amt", 0f, 1f, 0.15); Anim(m2, "gap_open", 0f, 1f, 0.3, 0.1, Tween.TransitionType.Back, Tween.EaseType.Out);
        var s = CardSheet(t);
        Anim(s.M, "crumple", 0f, 0.3f, 0.5);
        DropInto(s, 0.55);
        Flakes(s, 14, uv => new Vector3(R(-0.4, 0.4), R(0.3, 1.0), R(-0.3, 0.3)), 0.8, 0.3, null, 0.12f, 3f);
        await Wait(1.3);
    }

    /// C: the split runs from your Fissure across to the weakest monster and fills with magma; fire climbs out of it
    /// and burns the card from the bottom up, leaving scorched ground. Fire burst and an ember tail.
    async Task FissureMagma(Action lift)
    {
        var t = FissureTarget();
        var card = await PlayCard("Fissure", FxGreen);
        var a = card.Root.GlobalPosition + new Vector3(0, 0, -0.5f); var tp = t.Root.GlobalPosition;
        var m = Fissure(a, tp, 0.9f, 2.6, FiLava);
        Snd("C_mat_rumble");
        Anim(m, "amt", 0f, 1f, 0.55, 0, Tween.TransitionType.Sine, Tween.EaseType.In);
        Anim(m, "gap_open", 0f, 0.7f, 0.5, 0.3);
        await Wait(0.6);
        lift();
        Snd("SE_ATTACK_A_FIRE_SPECIAL_02");
        for (int i = 0; i < 7; i++) { var q = a.Lerp(tp, 0.4f + i * 0.1f); double d = i * 0.05; After(d, () => FxStand(SoftFireFx, q, new Vector2(0.6f, 1.1f), 0.9, FiLava, false, null, ("col2", FiHot), ("amt", 1.2f))); }
        FxStand(SoftFireFx, tp, new Vector2(1.2f, 2.0f), 1.1, FiLava, false, null, ("col2", FiHot), ("amt", 1.3f));
        Flash(tp, FiLava, 8f); Shake(0.1f);
        var s = CardSheet(t);
        BurnAway(s, FiHot, 0.8, new Vector2(0.5f, 1f), 0.1, 1.4f, 6f);
        SootMark(tp, 1.2f, 2.2);
        Snd("G_ember_tail", 0.5);
        await Wait(1.5);
    }

    // ================================================================ 108 Graceful Charity

    /// A: white angel wings open behind your Deck and beat slowly; feathers drift down as three cards are drawn,
    /// then two cards from your hand float up into the light and fade. Wingbeats.
    async Task CharityWings(Action lift)
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var deck = DeckPos(0); var root = deck + new Vector3(0, 1.0f, -0.2f);
        Snd("C_WINGBEAT");
        SolidWing(root - Bill.X * 0.04f, -1, 1.5f, new Color(1f, 0.97f, 0.9f), Colors.White, 0.45, 2.2, 3f);
        SolidWing(root + Bill.X * 0.04f, 1, 1.5f, new Color(1f, 0.97f, 0.9f), Colors.White, 0.45, 2.2, 3f);
        FxQuad(CoreGlowFx, root, new Vector2(1.4f, 1.4f), 2.6, GcGold, Bill);
        for (int i = 0; i < 9; i++)
        {
            var x0 = root + new Vector3(R(-1.2, 1.2), R(0.0, 0.6), R(-0.2, 0.2)); float sway = R(0.2, 0.5), ph = R(0, 6.28);
            double d = 0.3 + i * 0.18;
            After(d, () => FlyingFeather(tt => x0 + new Vector3(Mathf.Sin(ph + tt * 2.5f) * sway, -tt * 0.55f, 0), 2.0, 0.3f, R(-0.8, 0.8)));
        }
        await Wait(0.6);
        lift();
        await Draws(0, hand, 3, 0.2);
        Snd("C_WINGBEAT");
        foreach (var v in new[] { hand[1], hand[3] })
        {
            var s = CardSheet(v); var x0 = s.Mi.GlobalTransform;
            s.Set("glow_col", GcGold); Anim(s.M, "glow", 0f, 1f, 0.5);
            s.Mi.CreateTween().TweenMethod(Callable.From<float>(k => s.Mi.GlobalTransform = x0.InterpolateWith(new Transform3D(x0.Basis, root), k)), 0f, 1f, 0.9).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            BurnAway(s, Colors.White, 0.5, null, 0.6, 0.8f, 4f, -0.2f);
            Place(v, GyOf(0)); HideFor(v, 1.3);
        }
        Gone(card);
        await Wait(1.4);
    }

    /// B: a gold halo forms over your Deck; a thread of light drops from it for each card drawn; the two discards
    /// are lifted into the halo as lights and fall from it into your Graveyard. Special draw, recovery chime.
    async Task CharityHalo(Action lift)
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var deck = DeckPos(0); var halo = deck + Vector3.Up * 1.3f;
        Snd("SE_LP_RECOVERY_PLAYER");
        var h = FxQuad(HaloFx, halo, new Vector2(1.3f, 1.3f), 3.4, GcGold, new Basis(Vector3.Right, -1.25f), false, null, ("amt", 1f));
        h.Scale = Vector3.One * 0.2f; h.CreateTween().TweenProperty(h, "scale", Vector3.One, 0.4).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        await Wait(0.5);
        lift();
        Snd("SE_DUEL_SP_DRAW");
        for (int i = 0; i < 3; i++) { double d = i * 0.2; After(d, () => FxStand(PillarFx, deck, new Vector2(0.25f, 1.3f), 0.5, GcGold, false, null, ("amt", 1.2f))); }
        await Draws(0, hand, 3, 0.2);
        foreach (var v in new[] { hand[1], hand[3] })
        {
            var s = CardSheet(v); var from = s.Mi.GlobalPosition;
            BurnAway(s, GcGold, 0.35, new Vector2(0.5f, 0.5f), 0, 0.6f, 5f);
            Orb(Line(from, halo, 0.4f), GcGold, 0.55, 0.35f, () => Orb(Line(halo, GyPos(0) + Vector3.Up * 0.1f, 0.3f), GcGold, 0.4, 0.3f, () => FxQuad(RingFx, GyPos(0) with { Y = 0.03f }, new Vector2(1f, 1f), 0.4, GcGold)));
            Place(v, GyOf(0)); HideFor(v, 1.1);
        }
        Gone(card);
        await Wait(1.4);
    }

    /// C: a soft column of gold light falls on Graceful Charity; glints float in it; the three draws arrive with a
    /// gold frame burst each; the two discards smoulder away in gold.
    async Task CharityBlessing(Action lift)
    {
        var hand = DealHand(0, 3);
        var card = await PlayCard("Graceful Charity", FxGreen);
        var cp = card.Root.GlobalPosition;
        Snd("SE_CARDVIEW_APPLY_01");
        FxStand(PillarFx, cp, new Vector2(1.3f, 6f), 2.2, GcGold, false, null, ("amt", 0.8f));
        for (int i = 0; i < 12; i++) { double d = i * 0.12; After(d, () => { var s = Sparkle(cp + new Vector3(R(-0.4, 0.4), R(0.2, 1.6), R(-0.2, 0.2)), R(0.15, 0.3), 0.9, GcGold); s.CreateTween().TweenProperty(s, "position:y", s.Position.Y + 0.5f, 0.9); }); }
        await Wait(0.5);
        lift();
        var news = new List<View>();
        await Draws(0, news, 3, 0.2);
        foreach (var v in news) FrameBurst(v, GcGold, 0.8f, 1.2f);
        Snd("SE_CARDVIEW_APPLY_02");
        await Wait(0.5);
        foreach (var v in new[] { hand[0], hand[2] })
        {
            var s = CardSheet(v);
            BurnAway(s, GcGold, 0.7, new Vector2(0.5f, 0f), 0, 1f, 4f);
            Place(v, GyOf(0)); HideFor(v, 0.9);
        }
        Gone(card);
        await Wait(1.2);
    }

    // ================================================================ 109 Snatch Steal

    View SnatchTarget() { var foes = TheirMonsters(); return foes[1]; }

    /// A: a gold chain shoots from Snatch Steal and wraps the monster with a clasp; the chain pulls it over to your
    /// side; their LP glows up by 1000. Clasp, then a heavy slide.
    async Task SnatchChain(Action lift)
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var a = card.Root.GlobalPosition + Vector3.Up * 0.06f; var b = t.Root.GlobalPosition + Vector3.Up * 0.06f;
        var d = b - a;
        var q = FxQuad(ChainFx, (a + b) / 2, new Vector2(d.Length(), 0.16f), 2.2, SnGold, new Basis(Vector3.Up, Mathf.Atan2(-d.Z, d.X)) * Flat, true, null, ("links", d.Length() * 8f), ("reach", 0f));
        var cm = (ShaderMaterial)q.MaterialOverride;
        Snd("G_thread_glide");
        Anim(cm, "reach", 0f, 1.02f, 0.35, 0, Tween.TransitionType.Quad, Tween.EaseType.Out);
        await Wait(0.35);
        lift();
        Snd("G_equip_clasp");
        FxQuad(HaloFx, b, new Vector2(1.1f, 1.1f), 1.2, SnGold, Flat, false, null, ("amt", 1f));
        Sparkle(b + Vector3.Up * 0.1f, 0.6f, 0.4, SnGold);
        await Wait(0.3);
        Snd("SE_CARD_MOVE_03");
        Move(t, Mon(t, 2, 0), 0, 0.8f, 0.2f);
        // the chain reels in behind the card
        q.CreateTween().TweenMethod(Callable.From<float>(k =>
        {
            var e = t.Root.GlobalPosition + Vector3.Up * 0.06f; var dd = e - a;
            if (dd.Length() < 0.05f) { q.Visible = false; return; }
            q.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-dd.Z, dd.X)) * Flat * Basis.FromScale(new Vector3(dd.Length() / d.Length(), 1, 1)), (a + e) / 2);
        }), 0f, 1f, 0.8);
        await Wait(0.85);
        Anim(cm, "reach", 1.02f, 0f, 0.2);
        Cue("land");
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL");
        await Wait(1.0);
    }

    /// B: a ring of gold light drops over the monster and pulls tight round it; the monster is lifted off its zone
    /// and carried over to yours in a high arc, the ring still on it. A glide and the rival's recovery chime.
    async Task SnatchLasso(Action lift)
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var b = t.Root.GlobalPosition;
        Snd("C_FEATHER_SWISH");
        var ring = FxQuad(HaloFx, b + Vector3.Up * 1.5f, new Vector2(1.6f, 1.6f), 2.6, SnGold, Flat, false, null, ("amt", 1f));
        var tw = ring.CreateTween();
        tw.TweenProperty(ring, "position", b + Vector3.Up * 0.1f, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenProperty(ring, "scale", Vector3.One * 0.75f, 0.15).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        await Wait(0.5);
        lift();
        Snd("G_equip_clasp");
        Flash(b, SnGold, 5f);
        Move(t, Mon(t, 2, 0), 0, 0.9f, 1.2f);
        ring.CreateTween().TweenMethod(Callable.From<float>(k => ring.GlobalPosition = t.Root.GlobalPosition + Vector3.Up * 0.1f), 0f, 1f, 0.95);
        await Wait(0.95);
        Cue("land");
        FxQuad(RingFx, t.Root.GlobalPosition with { Y = 0.04f }, new Vector2(1.6f, 1.6f), 0.5, SnGold);
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL");
        await Wait(1.0);
    }

    /// C: a dark streak shoots from Snatch Steal into the monster, which glitches and blinks out; it blinks back in on
    /// your side, its afterimages catching up behind it. Wind slash and static.
    async Task SnatchDash(Action lift)
    {
        var t = SnatchTarget();
        var card = await PlayCard("Snatch Steal", FxGreen);
        var a = card.Root.GlobalPosition; var b = t.Root.GlobalPosition;
        Snd("SE_ATTACK_A_WIND_SPECIAL_01");
        var d = b - a;
        FxQuad(GustFx, (a + b) / 2 + Vector3.Up * 0.1f, new Vector2(d.Length() + 0.6f, 0.6f), 0.4, new Color(0.35f, 0.3f, 0.5f), new Basis(Vector3.Up, Mathf.Atan2(-d.Z, d.X)) * Flat, false, null, ("amt", 1.4f));
        await Wait(0.25);
        lift();
        Snd("G_glitch_static");
        var s = Overlay(t, 0.35); s.Set("glitch_col", SnGold); Anim(s.M, "glitch", 0f, 1f, 0.3);
        await Wait(0.35);
        var to = Mon(t, 2, 0); var end = Target(t, to); var from = t.Root.GlobalTransform;
        for (int i = 1; i <= 3; i++)
        {
            var ghost = Copy(t, from.InterpolateWith(end, i / 4f));
            ghost.Set("glow_col", SnGold); ghost.Set("glow", 0.6f);
            double dd = i * 0.05;
            Anim(ghost.M, "burn", 0.001f, 1f, 0.35, dd);
            After(dd + 0.4, () => { if (IsInstanceValid(ghost.Mi)) ghost.Mi.QueueFree(); });
        }
        Place(t, to);
        var s2 = Overlay(t, 0.3); s2.Set("glitch_col", SnGold); Anim(s2.M, "glitch", 1f, 0f, 0.3);
        Cue("land");
        LpHit(1, 8000, 9000); Snd("SE_LP_RECOVERY_RIVAL", 0.3);
        await Wait(1.1);
    }

    // ================================================================ 110 Thousand Knives

    (View dm, View t) KnivesStage()
    {
        var dm = MineAt("Dark Magician", 2);
        var foes = TheirMonsters();
        return (dm, foes[0]);
    }

    /// The target comes apart under the knives: shards of its picture thrown back, the rest burned away.
    void KnivesFinish(View t, Vector3 push)
    {
        var s = CardSheet(t);
        Flakes(s, 26, uv => push * R(0.6, 1.4) + new Vector3(R(-0.4, 0.4), R(0.2, 0.9), R(-0.3, 0.3)), 0.9, 0.15, TkSteel, 0.14f, 3f);
        BurnAway(s, TkSteel, 0.35, null, 0.05, 0.6f, 4f);
    }

    /// A: a fan of knives appears in the air behind Dark Magician, glinting, then flies at the target in quick
    /// volleys, each knife sticking where it lands; the card is torn apart. The Thousand Knives sound.
    async Task KnivesFan(Action lift)
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen, sound: "SE_EV_THOUSANDKNIVES");
        var c = dm.Root.GlobalPosition + new Vector3(0, 1.1f, 0.3f); var tp = t.Root.GlobalPosition;
        var spots = new List<Vector3>();
        for (int i = 0; i < 14; i++) { float a = Mathf.Pi * (0.1f + 0.8f * i / 13f); spots.Add(c + new Vector3(Mathf.Cos(a) * 1.3f, Mathf.Sin(a) * 0.7f, 0)); }
        var held = new List<MeshInstance3D>();
        for (int i = 0; i < spots.Count; i++) { int k = i; After(k * 0.03, () => { held.Add(Knife(spots[k], tp - spots[k], 0.5f, 0.8)); Sparkle(spots[k], 0.25f, 0.3, TkSteel); }); }
        await Wait(0.7);
        lift();
        for (int i = 0; i < spots.Count; i++)
        {
            var hit = tp + new Vector3(R(-0.25, 0.25), 0.05f, R(-0.35, 0.35));
            ThrowKnife(spots[i], hit, (i / 5) * 0.12 + (i % 5) * 0.02, 0.16, 0.4, 0.5f, () => Streaks(hit, TkSteel, 3, 1.5f));
        }
        await Wait(0.55);
        Shake(0.1f); HitStop(0.04);
        KnivesFinish(t, (tp - dm.Root.GlobalPosition).Normalized() * 0.8f);
        Gone(card);
        await Wait(1.2);
    }

    /// B: knives appear one by one in a ring round the target, points in, and turn; the ring snaps shut and every
    /// knife strikes at once. A zing per knife, then the card breaks.
    async Task KnivesRing(Action lift)
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen);
        var tp = t.Root.GlobalPosition + Vector3.Up * 0.35f;
        const int n = 12;
        var ks = new MeshInstance3D[n];
        for (int i = 0; i < n; i++)
        {
            int k = i;
            After(k * 0.05, () =>
            {
                float a = k * Mathf.Tau / n; var at = tp + new Vector3(Mathf.Cos(a) * 1.1f, Mathf.Sin(a) * 0.15f, Mathf.Sin(a) * 0.8f);
                ks[k] = Knife(at, tp - at, 0.5f, 1.6);
                Snd("G_pillar_zing");
            });
        }
        await Wait(n * 0.05 + 0.1);
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(e =>
        {
            float rad = 1.1f * (1 - e * e * 0.7f), spin = e * 1.4f;
            for (int k = 0; k < n; k++)
            {
                if (ks[k] == null || !IsInstanceValid(ks[k])) continue;
                float a = k * Mathf.Tau / n + spin; var at = tp + new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * 0.15f, Mathf.Sin(a) * rad * 0.73f);
                ks[k].Transform = new Transform3D(KnifeBasis(at, tp - at), at);
            }
        }), 0f, 1f, 0.6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        await Wait(0.6);
        for (int k = 0; k < n; k++) { var q = ks[k]; if (q != null && IsInstanceValid(q)) q.CreateTween().TweenProperty(q, "position", tp + (q.Position - tp) * 0.25f, 0.08).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In); }
        await Wait(0.08);
        lift();
        Snd("SE_CARD_BREAK");
        ScreenFlash(Colors.White, 0.25f, 0.2); Warp(tp, 3f, 0.4, 1.4f, false, Bill); Shake(0.12f); HitStop(0.05);
        Sparkle(tp, 1.2f, 0.3, Colors.White);
        KnivesFinish(t, Vector3.Zero);
        for (int k = 0; k < n; k++) { var q = ks[k]; if (q != null && IsInstanceValid(q)) Anim((ShaderMaterial)q.MaterialOverride, "amt", 1f, 0f, 0.3, 0.2); }
        Gone(card);
        await Wait(1.1);
    }

    /// C: rows of knives appear high over the target pointing down, then drop row after row and pin the card to the
    /// table; it darkens and burns away from the pins. Spear thuds, then a spell-break.
    async Task KnivesRain(Action lift)
    {
        var (dm, t) = KnivesStage();
        var card = await PlayCard("Thousand Knives", FxGreen);
        var tp = t.Root.GlobalPosition;
        var grid = new List<(Vector3 top, Vector3 hit, int row)>();
        for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++)
            {
                var hit = tp + new Vector3((c - 2) * 0.13f + R(-0.03, 0.03), 0.03f, (r - 1.5f) * 0.2f);
                grid.Add((hit + Vector3.Up * (2.4f + r * 0.1f), hit, r));
            }
        foreach (var g in grid) { var gg = g; After(gg.row * 0.05 + R(0, 0.08), () => Knife(gg.top, Vector3.Down, 0.42f, 0.55)); }
        Snd("SE_CARDCHEAT_APPEAR");
        await Wait(0.55);
        lift();
        for (int r = 0; r < 4; r++)
        {
            int rr = r;
            After(r * 0.09, () => { Snd("C_SPEAR"); Shake(0.04f); });
            foreach (var g in grid.Where(x => x.row == r)) ThrowKnife(g.top, g.hit + Vector3.Up * 0.2f, r * 0.09, 0.14, 0.9 - r * 0.09, 0.42f, () => Streaks(g.hit, TkSteel, 2, 1.2f));
        }
        await Wait(0.5);
        Snd("SE_CARD_ST_BREAK");
        var s = CardSheet(t);
        Anim(s.M, "darken", 0f, 0.6f, 0.3);
        BurnAway(s, TkSteel, 0.7, new Vector2(0.5f, 0.5f), 0.2, 1f, 5f);
        Gone(card);
        await Wait(1.3);
    }

    // ================================================================ 111 Solemn Judgment

    /// Their Summoned Skull comes down onto their middle zone (not burned in: it is being summoned when the trap hits).
    async Task<View> SolemnStage()
    {
        var trap = Of(0, "Solemn Judgment"); Place(trap, SpellZ(2, 0, false));
        var sk = Of(1, "Summoned Skull"); var at = Mon(sk, 2, 1);
        Place(sk, at); var home = Target(sk, at);
        Path(sk, 0, 0.35, k => new Transform3D(home.Basis, home.Origin + Vector3.Up * 1.4f * (1 - k) * (1 - k)));
        Snd("SE_SUMMON_ADVANCE");
        await Wait(0.45);
        await Flip(trap, FxPink);
        return sk;
    }

    /// A: half your LP leaves as gold motes for the trap; a great pillar of gold light slams down on the summoned
    /// card and presses it into the table, where it burns away. The Solemn Judgment sound.
    async Task SolemnPillar(Action lift)
    {
        var sk = await SolemnStage();
        Snd("SE_EV_SOLEMNJUDGMENT");
        LpHit(0, 8000, 4000);
        SoulStream(YouPos + Vector3.Up * 0.3f, Grid3(new St(Loc.Spell, 2, 0, true, false, 0, 0, 0)) + Vector3.Up * 0.1f, 14, SjGold, 0.6, 0.5f);
        await Wait(0.7);
        var p = sk.Root.GlobalPosition;
        var pil = FxStand(PillarFx, p + Vector3.Up * 3f, new Vector2(1.4f, 7f), 1.3, SjGold, false, null, ("amt", 1.4f));
        pil.CreateTween().TweenProperty(pil, "position", pil.Position + Vector3.Down * 3f, 0.12).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.12);
        lift();
        FxStand(PillarFx, p, new Vector2(0.45f, 7f), 0.9, Colors.White, false, null, ("amt", 1f));
        ScreenFlash(SjGold, 0.3f, 0.3); Warp(p + Vector3.Up * 0.05f, 4f, 0.5, 1.6f); Shake(0.18f); HitStop(0.05);
        FxQuad(RingFx, p with { Y = 0.05f }, new Vector2(2.4f, 2.4f), 0.5, SjGold);
        var s = CardSheet(sk);
        Anim(s.M, "sink", 0f, 0.35f, 0.3); s.Set("glow_col", SjGold); Anim(s.M, "glow", 0f, 1f, 0.2);
        BurnAway(s, SjGold, 0.7, new Vector2(0.5f, 0.5f), 0.25, 1.2f, 6f);
        await Wait(1.3);
    }

    /// B: a gold seal (two rings and a cross) drops from above onto the summoned card and stamps it; the card goes
    /// dark and flakes away under the seal. Effect-invalid tone, then the stamp.
    async Task SolemnSeal(Action lift)
    {
        var sk = await SolemnStage();
        LpHit(0, 8000, 4000); Snd("SE_COST_DAMAGE");
        await Wait(0.4);
        var p = sk.Root.GlobalPosition;
        Snd("SE_EFFECT_INVALID");
        var seal = FxQuad(SealFx, p + Vector3.Up * 1.6f, new Vector2(1.6f, 1.6f), 1.6, SjGold, Flat, false, null, ("amt", 1f));
        seal.Scale = Vector3.One * 2.2f;
        var tw = seal.CreateTween();
        tw.TweenProperty(seal, "position", p + Vector3.Up * 0.04f, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(seal, "scale", Vector3.One, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await Wait(0.3);
        lift();
        Snd("SE_CARD_EXCLUSION");
        Warp(p + Vector3.Up * 0.05f, 3.5f, 0.45, 1.6f); Shake(0.15f); HitStop(0.05);
        FxQuad(GroundGlowFx, p with { Y = 0.02f }, new Vector2(1.6f, 1.6f), 0.6, SjGold);
        var s = CardSheet(sk);
        Anim(s.M, "darken", 0f, 0.8f, 0.3);
        Flakes(s, 30, uv => new Vector3(R(-0.3, 0.3), R(0.4, 1.0), R(-0.3, 0.3)), 1.0, 0.5, SjGold, 0.12f, -0.4f);
        BurnAway(s, SjGold, 0.6, null, 0.2, 0.5f, 3f);
        await Wait(1.3);
    }

    /// C: the price is paid in the open: a stream of gold runs from your side into the trap, which charges and fires
    /// one beam across the table into the summoned card; the card glitches and burns away. Cost hit, then a cancel.
    async Task SolemnPrice(Action lift)
    {
        var sk = await SolemnStage();
        var trapAt = Grid3(new St(Loc.Spell, 2, 0, true, false, 0, 0, 0)) + Vector3.Up * 0.1f;
        Snd("SE_COST_DAMAGE");
        LpHit(0, 8000, 4000);
        SoulStream(YouPos + Vector3.Up * 0.3f, trapAt, 24, SjGold, 0.8, 0.9f, 0.02);
        FxQuad(CoreGlowFx, trapAt + Vector3.Up * 0.2f, new Vector2(0.6f, 0.6f), 1.2, SjGold, Bill);
        await Wait(1.0);
        var p = sk.Root.GlobalPosition;
        lift();
        Snd("SE_DUEL_CANCEL");
        Beam(trapAt, p + Vector3.Up * 0.1f, 0.6f, 0.6, SjGold);
        Beam(trapAt, p + Vector3.Up * 0.1f, 0.2f, 0.5, Colors.White);
        await Wait(0.15);
        Shake(0.12f); Flash(p, SjGold, 6f);
        var s = CardSheet(sk);
        s.Set("glitch_col", SjGold); Anim(s.M, "glitch", 0f, 1f, 0.15);
        BurnAway(s, SjGold, 0.6, new Vector2(0.5f, 1f), 0.2, 1f, 5f);
        await Wait(1.3);
    }

    // ================================================================ 112 Waboku

    (View me, View atk, View trap) WabokuStage()
    {
        var me = MineAt("Celtic Guardian", 2);
        var a = Of(1, "Gaia The Fierce Knight"); Place(a, Mon(a, 2, 1));
        var trap = Of(0, "Waboku"); Place(trap, SpellZ(2, 0, false));
        return (me, a, trap);
    }

    /// A: three soft veils of light rise in front of your monster row; the attack strikes the middle one, which
    /// ripples and turns it back; nothing is hurt. Ghostly bells, then the defence tone.
    async Task WabokuVeils(Action lift)
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition;
        Charge(a, mp, 0.4, 0.2f);
        await Flip(trap, FxPink, "SE_EV_GHOSTBELLE");
        var veils = new List<ShaderMaterial>();
        for (int i = 0; i < 3; i++)
        {
            var foot = MyZone(1 + i) + new Vector3(0, 0, -0.7f);
            var q = FxStand(VeilFx, foot, new Vector2(0.95f, 1.5f), 2.2, WaBlue, false, null, ("amt", 0f));
            var m = (ShaderMaterial)q.MaterialOverride; veils.Add(m);
            Anim(m, "amt", 0f, 1f, 0.5, i * 0.1);
        }
        await Wait(0.6);
        Charge(a, mp, 0.25, 0.55f);
        await Wait(0.25);
        lift();
        Snd("SE_DISP_DEFENS");
        veils[1].SetShaderParameter("hit", new Vector2(0.5f, 0.6f)); Anim(veils[1], "hit_t", 0.01f, 1f, 0.6);
        Shake(0.05f);
        GoHome(a, 0.5f);
        await Wait(1.4);
    }

    /// B: three small lights rise from Waboku and circle your monster, then spread into a shining barrier in front of
    /// it; the attack glances off the barrier in sparks. The guardian-angel sound.
    async Task WabokuLights(Action lift)
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition;
        Charge(a, mp, 0.4, 0.2f);
        await Flip(trap, FxPink, "SE_EV_GHOSTRICK_ANGEL");
        var from = trap.Root.GlobalPosition + Vector3.Up * 0.1f;
        for (int i = 0; i < 3; i++)
        {
            float a0 = i * Mathf.Tau / 3;
            Orb(k => { var c = from.Lerp(mp + Vector3.Up * 0.5f, Mathf.Min(1, k * 2)); float a1 = a0 + k * 3 * Mathf.Pi, rad = 0.6f * Mathf.Min(1, k * 2); return c + new Vector3(Mathf.Cos(a1) * rad, 0, Mathf.Sin(a1) * rad * 0.7f); }, WaBlue, 0.9, 0.35f, null, Tween.EaseType.InOut);
        }
        await Wait(0.9);
        var pane = FxQuad(HexFx, mp + new Vector3(0, 0.5f, -0.65f), new Vector2(1.5f, 1.1f), 1.5, WaBlue, new Basis(Vector3.Right, -0.6f), false, null, ("amt", 1f), ("cells", new Vector2(8f, 4f)));
        Charge(a, mp, 0.25, 0.55f);
        await Wait(0.25);
        lift();
        Snd("SE_ATTACK_GUARD");
        Streaks(mp + new Vector3(0, 0.5f, -0.65f), Colors.White, 16, 3f, 2.2f, new Vector3(0, 0.5f, -1f));
        Flash(mp + new Vector3(0, 0.5f, -0.65f), WaBlue, 5f); Shake(0.05f);
        GoHome(a, 0.5f);
        await Wait(1.3);
    }

    /// C: still water: rings of water spread slowly under your field; the attacker's lunge slows down as it reaches
    /// the water, splashes, and it drifts back; nothing is hurt. A water strike.
    async Task WabokuWater(Action lift)
    {
        var (me, a, trap) = WabokuStage(); await Wait(0.4);
        var mp = me.Root.GlobalPosition; var water = new Color(0.35f, 0.6f, 0.9f); var foam = new Color(0.85f, 0.95f, 1f);
        await Flip(trap, FxPink, "SE_ATTACK_A_WATER_DEFAULT_01");
        FxQuad(GroundGlowFx, mp with { Y = 0.02f }, new Vector2(3.6f, 1.8f), 2.4, water);
        for (int i = 0; i < 4; i++) { double d = i * 0.35; After(d, () => ShockRing(mp, foam, 0.3f, 2.6f, 1.4)); }
        await Wait(0.4);
        var from = a.Root.Transform; var to = mp;
        Path(a, 0, 0.9, k =>
        {
            float e = 1 - Mathf.Pow(1 - k, 3);   // fast start, slowing in the water
            return new Transform3D(from.Basis, from.Origin.Lerp(to, 0.5f * e) + Vector3.Up * 0.25f * e);
        });
        await Wait(0.9);
        lift();
        Snd("C_absorb_soul_short");
        var sp = a.Root.GlobalPosition with { Y = 0f };
        FxStand(SoftFireFx, sp, new Vector2(1.2f, 1.0f), 0.7, water, false, null, ("col2", foam), ("amt", 1f));
        for (int i = 0; i < 14; i++) Ember(sp + Vector3.Up * 0.1f, foam, new Vector3(R(-0.8, 0.8), R(0.6, 1.4), R(-0.5, 0.5)), 0.7, 0.05f, -1.5f);
        GoHome(a, 0.8f);
        await Wait(1.3);
    }
}
