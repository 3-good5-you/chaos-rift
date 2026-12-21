using Godot;

namespace PoC.Game.UI;

/// WATER worlds (2026-11-27, lab rows 730+): Umi, Umiiruka, A Legendary Ocean. Each its own idea, the landmark on your
/// left, a plain field under the cards, and the water always moving.
public partial class DuelField
{
    // ---------------------------------------------------------------- the sea

    /// The sea: crossing Gerstner swells (sharp crests, broad troughs) that settle against the shore, foam on the
    /// crests, a surging foam line at the shore, a reef's breaking line further out if asked, light through the crests,
    /// fine ripples. `clear` makes the shallows see-through (a lagoon over sand).
    static string NOceanBody(bool clear) => @"
uniform vec3 deep : source_color = vec3(0.02, 0.12, 0.22);
uniform vec3 shallow : source_color = vec3(0.1, 0.4, 0.5);
uniform vec3 foamc : source_color = vec3(0.95, 0.97, 1.0);
uniform float amp = 0.15;
uniform float wl = 3.0;
uniform float speed = 1.0;
uniform float foam_amt = 1.0;
uniform vec2 shore = vec2(5.0, 4.0);
uniform float reef = 0.0;
uniform float clear = 0.0;
uniform vec2 wdir = vec2(0.8, 0.6);
varying float crest; varying float sdv;
// the shore's wobble: 3 octaves are all a vertex grid this fine can show (octaves 4-6 were finer than the spacing);
// + 0.0547 = the mean of the dropped octaves, so the shoreline stays where the 6-octave w3fbm put it
float sfbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 3; i++) { v += a * w3n(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p; a *= 0.5; } return v + 0.0547; }
float sed(vec2 p) { vec2 q = abs(p) / shore; return (pow(pow(q.x, 4.0) + pow(q.y, 4.0), 0.25) - 1.0) * min(shore.x, shore.y) + (sfbm(p * 0.7) - 0.5) * 0.6; }
void vertex() {
  // graded grid: vertices crowd round the island (0.16 m apart, as the old even 440 grid) and thin out to ~1 m at the
  // far edges nobody sees up close; x' = x * (a + (1 - a) x^2) over the 70 x 56 plane keeps it inside its own bounds
  vec2 gu = VERTEX.xz / vec2(35.0, 28.0); VERTEX.xz *= 0.455 + 0.545 * gu * gu;
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; vec2 p = w.xz;
  float sd = sed(p); sdv = sd;
  float damp = smoothstep(-0.2, 1.2, sd);
  vec3 disp = vec3(0.0); float dx = 0.0, dz = 0.0, hs = 0.0;
  for (int i = 0; i < 5; i++) {
    float fi = float(i);
    float ang = atan(wdir.y, wdir.x) + (fi - 2.0) * 0.35 + sin(fi * 7.1) * 0.2;
    vec2 d = vec2(cos(ang), sin(ang));
    float L = wl * (1.0 - fi * 0.15); float k = 6.2832 / L; float c = sqrt(9.8 / k) * speed * 0.35;
    float a = amp * (1.0 - fi * 0.17) * damp; float Q = min(0.55 / (k * max(a, 0.0001) * 5.0), 0.9);
    float f = k * (dot(d, p) - c * TIME) + fi * 1.7;
    disp.xz += Q * a * d * cos(f); disp.y += a * sin(f);
    dx += d.x * k * a * cos(f); dz += d.y * k * a * cos(f); hs += a;
  }
  VERTEX += disp;
  crest = disp.y / max(hs, 0.0001);
  NORMAL = normalize(vec3(-dx, 1.0, -dz));
  wp = w + disp;
}
void fragment() {
  vec2 p = wp.xz;
  float n = w3fbm(p * 1.5 + vec2(TIME * 0.2, TIME * 0.1));
  float sd = sdv;
  float ring = fract(TIME * 0.25);   // the outgoing foam ring fades in and out, so its restart never shows
  float shoreF = smoothstep(0.3, 0.0, sd + (n - 0.5) * 0.35) * (0.55 + 0.45 * sin(TIME * 1.3 - sd * 6.0)) + smoothstep(0.12, 0.0, abs(sd - 0.45 - 0.25 * ring) + (n - 0.5) * 0.2) * 0.6 * sin(3.1416 * ring);
  float crestF = smoothstep(0.45, 0.85, crest + (n - 0.5) * 0.5) * smoothstep(0.06, 0.2, amp);   // calm water does not whitecap
  float reefF = reef > 0.0 ? smoothstep(0.4, 0.0, abs(sd - reef) + (n - 0.5) * 0.35) * (0.55 + 0.45 * sin(TIME * 0.9 - p.x * 0.5)) : 0.0;
  float streak = w3fbm(p * vec2(3.0, 1.2) + n * 2.0 + TIME * 0.05);
  float foam = smoothstep(0.35, 0.75, clamp((crestF + shoreF + reefF) * foam_amt, 0.0, 1.0) * (0.35 + 0.8 * streak));
  vec3 c = mix(shallow, deep, smoothstep(0.0, 3.0, sd));
  c *= 0.6 + 0.55 * smoothstep(-0.9, 0.9, crest);
  c += shallow * 0.35 * smoothstep(0.3, 0.95, crest);
  ALBEDO = mix(c, foamc, foam);
  vec2 rp = p * 6.0 + vec2(TIME * 0.4, -TIME * 0.3);
  NORMAL_MAP = normalize(vec3((w3n(rp) - 0.5) * 0.5, (w3n(rp + 3.7) - 0.5) * 0.5, 1.0)) * 0.5 + 0.5;
  ROUGHNESS = mix(0.04, 0.7, foam); SPECULAR = 0.7; METALLIC = 0.05;
" + (clear ? "  ALPHA = max(mix(1.0 - clear, 0.97, smoothstep(0.2, 3.5, sd)), foam);\n" : "") + "}";

    void NOcean(float y, bool clear, params (string, Variant)[] u) =>
        DSurface(y, clear ? "render_mode cull_disabled, blend_mix, depth_draw_always;" : "render_mode cull_disabled;", NOceanBody(clear), 200, u);   // graded in the shader: ~11 verts per shortest swell by the island (at an even 220 the sharp crests hopped vertex to vertex), 40k verts not 194k

    /// Spray bursting where the swell hits a rock: a puff of white thrown up and falling, again and again.
    void NSpray(Vector3 p, float size, float every)
    {
        var pm = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = size * 0.4f, Direction = new Vector3(0.2f, 1, 0.1f), Spread = 45,
            InitialVelocityMin = size * 2.5f, InitialVelocityMax = size * 4.5f, Gravity = new Vector3(0.3f, -4.5f, 0), ScaleMin = 0.6f, ScaleMax = 1.6f, Color = new Color(1, 1, 1, 0.8f),
        };
        var fade = new Gradient(); fade.SetColor(0, new Color(1, 1, 1, 0.9f)); fade.SetColor(fade.GetPointCount() - 1, new Color(1, 1, 1, 0)); pm.ColorRamp = new GradientTexture1D { Gradient = fade };
        var draw = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoTexture = W3Dot(), BillboardKeepScale = true };
        var sp = Tmp(new GpuParticles3D { Amount = 35, Lifetime = 1.4, Explosiveness = 0.85f, ProcessMaterial = pm, Position = p + new Vector3(0, CG, 0), Emitting = false, DrawPass1 = new QuadMesh { Size = Vector2.One * size * 0.11f, Material = draw }, VisibilityAabb = new Aabb(new Vector3(-3, -2, -3), new Vector3(6, 6, 6)) }, world);
        sp.Lifetime = every; w3Fx.Add(sp);
    }

    /// Sea rocks standing in the swell: faceted dark stone, weed and barnacles at the waterline.
    void NSeaRocks(Node3D grp, IList<(Vector3 p, Vector3 s)> rocks, string col = "#3e3c3a")
    {
        var l = new List<Transform3D>();
        foreach (var (p, s) in rocks) l.Add(new Transform3D(new Basis(Vector3.Up, (p.X * 7 + p.Z * 3) % 6) * Basis.FromScale(s), p + Vector3.Up * s.Y * 0.25f));
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 20, Rings = 14 }, Shade(NRockShader, ("base", Hx(col)), ("moss", Hx("#2e3e22")), ("moss_amt", 0.35f), ("jag", 0.42f)), l);
    }

    // ---------------------------------------------------------------- creatures

    /// A dolphin, facing -Z: a smooth body from beak through melon to tail stock, dorsal and pectoral fins, flukes;
    /// grey above, pale below.
    Node3D NDolphin(Node3D parent, float s)
    {
        var d = new Node3D { Scale = Vector3.One * s }; parent.AddChild(d);
        var skin = Shade(NSkinShader, ("col", Hx("#6a7a88")), ("dark", Hx("#4a5866")), ("belly", Hx("#dce4ea")));
        var F = Vector3.Forward;
        float Prof(float t) => t < 0.07f ? 0.018f + t * 0.15f : t < 0.16f ? 0.03f + (t - 0.07f) * 0.55f : t < 0.45f ? 0.08f + 0.045f * MathF.Sin((t - 0.16f) / 0.29f * MathF.PI * 0.5f) : 0.125f * (1 - MathF.Pow((t - 0.45f) / 0.55f, 1.4f)) + 0.014f;
        DAdd(d, DTube(DBez(F * 0.72f, F * 0.3f, -F * 0.2f, -F * 0.75f + Vector3.Up * 0.03f, 30), Prof, 20), skin, false);
        Mesh Tri(Vector3 a, Vector3 b, Vector3 c) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); foreach (var v in new[] { a, b, c }) { st.SetNormal(Vector3.Right); st.AddVertex(v); } st.GenerateNormals(); return st.Commit(); }
        DAdd(d, Tri(new Vector3(0, 0.12f, 0.05f), new Vector3(0, 0.12f, 0.28f), new Vector3(0, 0.29f, 0.3f)), Shade("shader_type spatial;\nrender_mode cull_disabled;\nvoid fragment() { ALBEDO = vec3(0.3, 0.36, 0.41); ROUGHNESS = 0.4; }"), false);   // dorsal fin
        var fin2 = Shade("shader_type spatial;\nrender_mode cull_disabled;\nvoid fragment() { ALBEDO = vec3(0.32, 0.38, 0.43); ROUGHNESS = 0.4; }");
        foreach (int sd in new[] { -1, 1 })
        {
            DAdd(d, Tri(new Vector3(sd * 0.08f, -0.06f, -0.2f), new Vector3(sd * 0.08f, -0.06f, -0.08f), new Vector3(sd * 0.26f, -0.14f, 0.02f)), fin2, false);   // pectorals
            DAdd(d, Tri(new Vector3(0, 0.03f, 0.7f), new Vector3(sd * 0.24f, 0.02f, 0.86f), new Vector3(sd * 0.05f, 0.03f, 0.8f)), fin2, false);   // flukes
        }
        return d;
    }

    /// A dolphin leaping again and again: up out of the water in an arc and back in, nose first, a splash at each end.
    void NDolphinLeap(Node3D grp, Vector3 from, Vector3 dir, float len, float hgt, float wy, double delay, Random r)
    {
        var piv = new Node3D(); grp.AddChild(piv);
        var body = NDolphin(piv, Rf(r, 0.85f, 1.05f));
        dir = dir.Normalized();
        GpuParticles3D Splash(Vector3 at)
        {
            var pm = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.12f, Direction = Vector3.Up, Spread = 40, InitialVelocityMin = 1.2f, InitialVelocityMax = 2.4f, Gravity = new Vector3(0, -6f, 0), ScaleMin = 0.5f, ScaleMax = 1.4f, Color = new Color(1, 1, 1, 0.85f) };
            var draw = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoTexture = W3Dot(), BillboardKeepScale = true };
            return Tmp(new GpuParticles3D { Amount = 50, Lifetime = 0.9, OneShot = true, Explosiveness = 0.9f, ProcessMaterial = pm, Position = at + new Vector3(0, CG, 0), Emitting = false, DrawPass1 = new QuadMesh { Size = Vector2.One * 0.09f, Material = draw }, VisibilityAabb = new Aabb(new Vector3(-3, -2, -3), new Vector3(6, 6, 6)) }, world);
        }
        Vector3 P(float t) => from + dir * len * t + Vector3.Up * (wy - 0.35f + (hgt + 0.35f) * 4 * t * (1 - t));
        var s1 = Splash(P(0.12f) with { Y = wy }); var s2 = Splash(P(0.88f) with { Y = wy });
        void Pose(float t)
        {
            var p = P(t); var q = P(MathF.Min(t + 0.01f, 1)) - P(MathF.Max(t - 0.01f, 0));
            piv.Position = p; piv.Basis = Basis.LookingAt(q.Normalized(), Vector3.Up) * new Basis(Vector3.Forward, MathF.Sin(t * 3) * 0.1f);
        }
        Pose(0);
        var tw = piv.CreateTween().SetLoops();
        tw.TweenInterval(delay);
        tw.TweenMethod(Callable.From<float>(Pose), 0f, 0.12f, 0.25);
        tw.TweenCallback(Callable.From(() => { if (IsInstanceValid(s1)) s1.Restart(); }));
        tw.TweenMethod(Callable.From<float>(Pose), 0.12f, 0.88f, 1.3);
        tw.TweenCallback(Callable.From(() => { if (IsInstanceValid(s2)) s2.Restart(); }));
        tw.TweenMethod(Callable.From<float>(Pose), 0.88f, 1f, 0.25);
        tw.TweenInterval(Rf(r, 2.5f, 5f));
    }

    /// Fish: a little lofted body, its tail fin, swimming with a wagging tail; striped silver and colour.
    const string NFishShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 back : source_color = vec3(0.2, 0.4, 0.6);
uniform vec3 belly : source_color = vec3(0.85, 0.88, 0.9);
uniform vec3 stripe : source_color = vec3(0.95, 0.8, 0.2);
varying vec3 lp; varying float ph;
void vertex() {
  lp = VERTEX; vec3 o = MODEL_MATRIX[3].xyz; ph = o.x * 3.1 + o.z * 1.7 + o.y * 2.3;
  VERTEX.x += sin(TIME * 11.0 + ph - VERTEX.z * 6.0) * 0.12 * smoothstep(-0.1, 0.5, VERTEX.z);
}
void fragment() {
  vec3 c = mix(belly, back, smoothstep(-0.03, 0.06, lp.y));
  c = mix(c, stripe, smoothstep(0.012, 0.0, abs(lp.y - 0.01 - sin(lp.z * 9.0) * 0.008)) * 0.9);
  c *= 0.9 + 0.15 * w3n(lp.xz * 80.0);
  ALBEDO = c; ROUGHNESS = 0.25; METALLIC = 0.35; SPECULAR = 0.8;
}";

    static ArrayMesh? nFish;
    /// A fish one unit long along +Z (nose at -0.5): an oval body and a forked tail fin.
    static ArrayMesh NFishMesh()
    {
        if (nFish != null) return nFish;
        var k = new NK();
        NTube(k, DBez(new Vector3(0, 0, -0.5f), new Vector3(0, 0.01f, -0.2f), new Vector3(0, 0, 0.15f), new Vector3(0, 0, 0.32f), 14), t => 0.012f + 0.11f * MathF.Sin(MathF.PI * MathF.Min(1, 0.1f + t * 0.95f)) * (1 - t * 0.55f), 10);
        int b0 = k.BarkN;
        foreach (var v in new[] { new Vector3(0, 0, 0.3f), new Vector3(0, 0.14f, 0.52f), new Vector3(0, 0.02f, 0.42f), new Vector3(0, 0, 0.3f), new Vector3(0, -0.02f, 0.42f), new Vector3(0, -0.14f, 0.52f), new Vector3(0, 0.08f, -0.08f), new Vector3(0, 0.15f, 0.08f), new Vector3(0, 0.08f, 0.14f) })
        { k.Bark.SetNormal(Vector3.Right); k.Bark.SetUV(Vector2.Zero); k.Bark.AddVertex(v); }
        for (int i = 0; i < 9; i++) k.Bark.AddIndex(b0 + i);
        k.BarkN += 9;
        return nFish = k.Bark.Commit();
    }

    /// A school of fish milling round c in a loose ring, the whole school wheeling.
    void NSchool(Node3D grp, Vector3 c, int n, float rad, float size, string back, string stripe, float period, Random r)
    {
        var piv = new Node3D { Position = c }; grp.AddChild(piv);
        var l = new List<Transform3D>();
        for (int i = 0; i < n; i++)
        {
            float a = Rf(r, 0, Mathf.Tau), rr = rad * Rf(r, 0.75f, 1.25f);
            var p = new Vector3(MathF.Cos(a) * rr, Rf(r, -0.25f, 0.25f) * rad * 0.5f, MathF.Sin(a) * rr);
            var tangent = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a));
            l.Add(new Transform3D(Basis.LookingAt(-tangent, Vector3.Up) * Basis.FromScale(Vector3.One * size * Rf(r, 0.85f, 1.15f)), p));
        }
        W3Many(piv, NFishMesh(), Shade(NFishShader, ("back", Hx(back)), ("stripe", Hx(stripe))), l, false);
        var tw = piv.CreateTween().SetLoops(); tw.TweenProperty(piv, "rotation:y", -Mathf.Tau, period).From(0f);
        var bob = piv.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); bob.TweenProperty(piv, "position:y", c.Y + 0.2f, 3.5); bob.TweenProperty(piv, "position:y", c.Y - 0.1f, 3.5);
    }

    /// Moves `body` (facing -Z) round a rounded-square loop about c, nose along the path, banked into the turn, rising
    /// and falling a little; `ccw` picks the way round.
    void NCruise(Node3D body, Vector3 c, float rx, float rz, float period, bool ccw, float bank, float bob, float phase)
    {
        float dir = ccw ? 1 : -1;
        Vector3 At(float a) { var q = SE(a, rx, rz); return c + new Vector3(q.X, bob * MathF.Sin(a * 3), q.Y); }
        void Put(float t)
        {
            float a = (t + phase) * dir; var p = At(a); var d = At(a + 0.02f * dir) - p;
            body.Position = p; body.Rotation = new Vector3(0, MathF.Atan2(-d.X, -d.Z), bank * dir);
        }
        Put(0);
        body.CreateTween().SetLoops().TweenMethod(Callable.From<float>(Put), 0f, Mathf.Tau, period);
    }

    /// A sea turtle cruising a loop: a domed shell in scutes, a pale plastron, a head, four flippers that row.
    void NTurtle(Node3D grp, Vector3 c, float rx, float rz, float s, float period)
    {
        var mv = new Node3D(); grp.AddChild(mv);
        var t = new Node3D { Scale = Vector3.One * s }; mv.AddChild(t);
        var shell = Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec2 q = lp.xz * vec2(5.0, 4.0); vec2 i = floor(q); vec2 f = fract(q); float e = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)); vec3 c = mix(vec3(0.28, 0.2, 0.1), vec3(0.5, 0.38, 0.18), w3fbm(lp.xz * 9.0 + i)) * (0.75 + 0.3 * w3h(i)); c *= mix(0.5, 1.0, smoothstep(0.0, 0.08, e)); c = mix(c, vec3(0.62, 0.52, 0.32), smoothstep(0.3, 0.0, length(f - 0.5)) * 0.25); ALBEDO = c; ROUGHNESS = 0.45; }");
        DAdd(t, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 28, Rings = 10 }, shell).Scale = new Vector3(0.7f, 0.45f, 0.9f);
        DAdd(t, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.48f, Height = 0.04f, RadialSegments = 28 }, W3M(Hx("#c8b890"), 0.7f)).Scale = new Vector3(0.68f, 1, 0.88f);
        var skin = Shade(NSkinShader, ("col", Hx("#6a6a4a")), ("dark", Hx("#3a3a28")), ("belly", Hx("#b0a880")));
        DAdd(t, new CapsuleMesh { Radius = 0.08f, Height = 0.26f, RadialSegments = 12 }, skin).Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(0, 0.02f, -0.5f));
        foreach (var (x, z, len, front) in new[] { (-1, -0.2f, 0.42f, true), (1, -0.2f, 0.42f, true), (-1, 0.32f, 0.2f, false), (1, 0.32f, 0.2f, false) })
        {
            var f = new Node3D { Position = new Vector3(x * 0.3f, 0, z) }; t.AddChild(f);
            DAdd(f, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 6 }, skin).Transform = new Transform3D(new Basis(Vector3.Up, -x * (front ? 0.5f : 0.9f)) * Basis.FromScale(new Vector3(len, 0.03f, len * 0.35f)), new Vector3(x * len * 0.45f, 0, len * 0.15f));
            var tw = f.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); tw.TweenProperty(f, "rotation:z", x * (front ? 0.45f : 0.2f), 1.1); tw.TweenProperty(f, "rotation:z", -x * (front ? 0.3f : 0.15f), 1.1);
        }
        NCruise(mv, c, rx, rz, period, true, 0.12f, 0.12f, 0.8f);
    }

    /// A manta ray, facing -Z: a thick body flowing into swept, pointed wings with a concave trailing edge (top and
    /// belly as two surfaces), the wings beating in slow waves from root to tip; charcoal above with pale shoulder
    /// chevrons, white below with dark margins and gill slits; curled head fins, eyes at the sides, a whip tail.
    void NManta(Node3D grp, Vector3 c, float rx, float rz, float s, float period)
    {
        var mv = new Node3D(); grp.AddChild(mv);
        var m = new Node3D { Scale = Vector3.One * s }; mv.AddChild(m);
        Vector3 P(float u, float v, float side)
        {
            float x = (u - 0.5f) * 2, ax = MathF.Abs(x);
            float lead = -0.42f + 0.52f * MathF.Pow(ax, 1.2f) - 0.04f * MathF.Sin(ax * MathF.PI);
            float trail = 0.36f - 0.2f * ax - 0.14f * MathF.Sin(ax * MathF.PI);
            float th = (0.1f * MathF.Pow(1 - ax, 1.8f) + 0.005f) * MathF.Pow(MathF.Sin(MathF.PI * v), 0.7f);
            return new Vector3(x, -0.06f * ax * ax + side * th * (side > 0 ? 1f : 0.6f), lead + (trail - lead) * v);
        }
        const string flap = "float ax = abs(VERTEX.x); VERTEX.y += sin(TIME * 1.15 - ax * 1.7) * pow(ax, 1.5) * 0.34;";
        var top = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; " + flap + @" }
void fragment() {
  vec3 c = vec3(0.09, 0.1, 0.12) * (0.8 + 0.3 * w3n(lp.xz * 60.0)) * (0.9 + 0.15 * w3fbm(lp.xz * 6.0));
  vec2 q = vec2(abs(lp.x) - 0.25, lp.z + 0.12); q = mat2(vec2(0.89, -0.46), vec2(0.46, 0.89)) * q;
  float ch = smoothstep(1.0, 0.45, length(q / vec2(0.2, 0.055)) + (w3n(lp.xz * 28.0) - 0.5) * 0.45);
  c = mix(c, vec3(0.5, 0.53, 0.56), ch * 0.75);
  c *= 0.8 + 0.3 * smoothstep(0.0, 0.6, UV.y);
  c = mix(c, vec3(0.26, 0.28, 0.3), smoothstep(0.9, 1.0, UV.y) * 0.6);
  ALBEDO = c; ROUGHNESS = 0.45; SPECULAR = 0.4;
}");
        var belly = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; " + flap + @" }
void fragment() {
  float ax = abs(lp.x);
  vec3 c = vec3(0.9, 0.91, 0.92) * (0.9 + 0.1 * w3n(lp.xz * 40.0));
  c = mix(c, vec3(0.2, 0.22, 0.25), smoothstep(0.55, 0.95, ax + w3n(lp.xz * 20.0) * 0.1) * 0.8);
  float gill = step(0.16, ax) * step(ax, 0.2) * step(abs(fract(lp.z * 25.0 + 0.5) - 0.5), 0.18) * step(-0.24, lp.z) * step(lp.z, -0.04);
  c = mix(c, vec3(0.3, 0.3, 0.32), gill);
  for (int i = 0; i < 6; i++) { vec2 sp = vec2(w3h(vec2(float(i), 1.0)) * 0.5 - 0.25, w3h(vec2(float(i), 2.0)) * 0.3 - 0.05); c *= 1.0 - smoothstep(0.03, 0.015, length(lp.xz - sp)) * 0.7; }
  ALBEDO = c; ROUGHNESS = 0.55;
}");
        DAdd(m, XSheet((u, v) => P(u, v, 1), 36, 14), top, false);
        DAdd(m, XSheet((u, v) => P(u, v, -1), 36, 14), belly, false);
        var dark = W3M(Hx("#16181c"), 0.45f);
        foreach (int sd in new[] { -1, 1 })
        {
            DAdd(m, DTube(DBez(new Vector3(sd * 0.13f, 0, -0.36f), new Vector3(sd * 0.145f, -0.01f, -0.46f), new Vector3(sd * 0.12f, -0.025f, -0.51f), new Vector3(sd * 0.075f, -0.03f, -0.49f), 10), t => 0.03f * (1 - t * 0.5f), 8), dark, false).Scale = new Vector3(1, 0.45f, 1);   // head fins
            DAdd(m, new SphereMesh { Radius = 0.022f, Height = 0.044f, RadialSegments = 8, Rings = 4 }, W3M(Hx("#050608"), 0.15f), false).Position = new Vector3(sd * 0.19f, 0.01f, -0.33f);
        }
        DAdd(m, DTube(new List<Vector3> { new(0, 0.01f, 0.28f), new(0, 0.01f, 0.7f), new(0, -0.02f, 1.15f) }, t => 0.016f * (1 - t * 0.85f), 6), dark, false);
        DAdd(m, new PrismMesh { Size = new Vector3(0.06f, 0.06f, 0.008f) }, dark, false).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0, 0.05f, 0.27f));   // the little dorsal fin
        NCruise(mv, c, rx, rz, period, false, 0.18f, 0.15f, 2.4f);
    }

    /// Kelp: tall ruffled blades rising and swaying in the swell.
    const string NKelpShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying float ph;
void vertex() { vec3 o = MODEL_MATRIX[3].xyz; ph = o.x * 2.3 + o.z * 1.7; VERTEX.x += sin(TIME * 0.9 + ph + UV.y * 3.0) * 0.35 * UV.y * UV.y; VERTEX.z += cos(TIME * 0.7 + ph + UV.y * 2.0) * 0.2 * UV.y * UV.y; }
void fragment() {
  float x = abs(UV.x - 0.5) * 2.0; float rf = 0.75 + 0.25 * sin(UV.y * 60.0 + ph);
  if (x > rf) discard;
  vec3 c = mix(vec3(0.26, 0.22, 0.06), vec3(0.45, 0.42, 0.12), UV.y) * (0.75 + 0.35 * w3n(UV * vec2(8.0, 40.0)));
  c *= 1.0 - smoothstep(0.08, 0.0, x) * 0.3;
  ALBEDO = c; ROUGHNESS = 0.5; BACKLIGHT = vec3(0.4, 0.35, 0.1);
}";

    static ArrayMesh? nKelp;
    static ArrayMesh NKelpMesh() => nKelp ??= XSheet((u, v) => new Vector3(u - 0.5f, v, 0), 2, 16);

    /// Coral: polyp texture, paler tips; `brain` gives a meandering ridge pattern.
    const string NCoralShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.9, 0.4, 0.4);
uniform float brain = 0.0;
varying vec3 lp; varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec3 c = col * (0.75 + 0.3 * w3n(wp.xz * 120.0 + wp.y * 90.0));
  if (brain > 0.5) { float m = abs(sin(w3fbm(lp.xz * 6.0 + lp.y * 4.0) * 26.0)); c *= 0.6 + 0.5 * smoothstep(0.2, 0.8, m); }
  else c = mix(c, vec3(1.0, 0.95, 0.85), smoothstep(0.03, 0.25, wp.y + 0.3) * 0.3);
  ALBEDO = c; ROUGHNESS = 0.6; BACKLIGHT = col * 0.3;
}";

    /// Corals on a seabed at y: branching corals, brain corals, sea fans, in bright patches, kept low.
    void NCorals(Node3D grp, Random r, int n, Func<float, float, bool> free, float y, float maxH)
    {
        var br = new Dictionary<string, NK>();
        var brains = new Dictionary<string, List<Transform3D>>();
        string[] cols = { "#e86a6a", "#f0a040", "#c870d0", "#f0d060", "#60c0b0", "#e88aa8" };
        for (int i = 0, tries = 0; i < n && tries < n * 40; tries++)
        {
            float x = Rf(r, -7.5f, 7.5f), z = Rf(r, -6.5f, 5.5f); if (!free(x, z)) continue;
            string c = cols[r.Next(cols.Length)]; var p = new Vector3(x, y, z);
            if (r.NextDouble() < 0.45)
            {
                if (!br.TryGetValue(c, out var k)) br[c] = k = new NK();
                for (int b = 0; b < 6; b++) { var d = new Vector3(Rf(r, -0.5f, 0.5f), 1, Rf(r, -0.5f, 0.5f)).Normalized(); float L = Rf(r, 0.4f, 1f) * maxH; var e = p + d * L; NTube(k, new List<Vector3> { p, p.Lerp(e, 0.5f) + new Vector3(Rf(r, -0.03f, 0.03f), 0, 0), e }, t => 0.025f * (1 - t * 0.6f), 6); var d2 = (d + new Vector3(Rf(r, -0.6f, 0.6f), 0.3f, Rf(r, -0.6f, 0.6f))).Normalized(); NTube(k, new List<Vector3> { p.Lerp(e, 0.6f), p.Lerp(e, 0.6f) + d2 * L * 0.4f }, t => 0.016f * (1 - t * 0.5f), 5); }
            }
            else
            {
                if (!brains.TryGetValue(c, out var l)) brains[c] = l = new List<Transform3D>();
                float s = Rf(r, 0.12f, 0.28f); l.Add(new Transform3D(Basis.FromScale(new Vector3(s * 1.2f, MathF.Min(s, maxH), s)), p));
            }
            i++;
        }
        foreach (var (c, k) in br) DAdd(grp, k.Bark.Commit(), Shade(NCoralShader, ("col", Hx(c))), false);
        foreach (var (c, l) in brains) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 18, Rings = 8 }, Shade(NCoralShader, ("col", Hx(c)), ("brain", 1f)), l, false);
    }

    /// A palm: a curving ringed trunk, a crown of long drooping fronds that sway, coconuts.
    static void NPalm(NK k, Vector3 p, float h, Vector3 lean, Random r, List<Transform3D> nuts)
    {
        var top = p + Vector3.Up * h + lean * h * 0.45f;
        NTube(k, DBez(p, p + Vector3.Up * h * 0.35f, top - Vector3.Up * h * 0.3f + lean * 0.05f, top, 16), t => 0.07f * (1 - t * 0.35f) + 0.025f * MathF.Pow(1 - t, 6), 10);
        for (int i = 0; i < 11; i++)
        {
            float a = i * Mathf.Tau / 11 + Rf(r, -0.15f, 0.15f), L = Rf(r, 0.8f, 1.15f);
            k.Frond.Add(new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Right, Rf(r, -0.1f, 0.35f)) * Basis.FromScale(new Vector3(L * 0.36f, L * 1.2f, L)), top));
        }
        for (int i = 0; i < 4; i++) nuts.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.07f), top + new Vector3(Rf(r, -0.07f, 0.07f), -0.06f, Rf(r, -0.07f, 0.07f))));
    }

    /// Weathered limestone in coursed blocks, sunk under the sea: algae on what faces up, crusts of coral, sponge.
    const string NStoneShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 base : source_color = vec3(0.6, 0.6, 0.52);
uniform float algae = 0.6;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  float row = floor(wp.y * 4.0); float hx = (wp.x + wp.z) * 2.2 + mod(row, 2.0) * 0.5;
  float jy = smoothstep(0.0, 0.05, min(fract(wp.y * 4.0), 1.0 - fract(wp.y * 4.0)));
  float jx = smoothstep(0.0, 0.05, min(fract(hx), 1.0 - fract(hx)));
  float j = min(jy, mix(1.0, jx, step(abs(wn.y), 0.6)));
  vec3 c = base * (0.7 + 0.35 * w3h(vec2(floor(hx), row))) * (0.85 + 0.2 * w3fbm(wp.xz * 5.0 + wp.y * 4.0)) * mix(0.45, 1.0, j);
  float up = smoothstep(0.2, 0.8, wn.y) + 0.35;
  c = mix(c, vec3(0.2, 0.3, 0.14) * (0.7 + 0.5 * w3n(wp.xz * 50.0 + wp.y * 40.0)), clamp(up * smoothstep(0.42, 0.62, w3fbm(wp.xz * 2.0 + wp.y * 1.5)) * algae, 0.0, 0.85));
  float crust = step(0.74, w3fbm(wp.xz * 3.0 + wp.y * 3.0 + 7.0));
  vec3 cc = w3h(floor(wp.xz * 2.0 + wp.y)) < 0.5 ? vec3(0.85, 0.45, 0.4) : vec3(0.7, 0.5, 0.8);
  c = mix(c, cc * (0.7 + 0.4 * w3n(wp.xz * 90.0 + wp.y * 70.0)), crust * 0.75);
  ALBEDO = c; ROUGHNESS = 0.85;
}";

    /// Shafts of light down through water, soft-edged, flickering with the surface.
    void NRay(Node3D grp, Vector3 p, float yaw, float tilt, float w, float h, float phase)
    {
        var m = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float phase = 0.0;
void fragment() {
  float side = exp(-pow((UV.x - 0.5) * 4.0, 2.0));
  float fall = smoothstep(1.0, 0.25, UV.y) * smoothstep(0.0, 0.25, UV.y);
  float fl = 0.65 + 0.35 * w3n(vec2(UV.x * 8.0 + phase, TIME * 0.6 + phase));
  ALBEDO = vec3(0.6, 0.9, 1.0) * side * fall * fl * 0.42;
}", ("phase", phase));
        Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(w, h) }, MaterialOverride = m, Position = new Vector3(p.X, CG + h / 2 * MathF.Cos(tilt), p.Z), Rotation = new Vector3(0, yaw, tilt), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, grp.GetParent());
    }

    static ArrayMesh? nStar;
    static ArrayMesh NStarMesh()
    {
        if (nStar != null) return nStar;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 10; i++)
        {
            float a0 = i * Mathf.Tau / 10, a1 = (i + 1) * Mathf.Tau / 10; float r0 = i % 2 == 0 ? 0.5f : 0.18f, r1 = i % 2 == 0 ? 0.18f : 0.5f;
            foreach (var v in new[] { new Vector3(0, 0.08f, 0), new Vector3(MathF.Cos(a1) * r1, 0, MathF.Sin(a1) * r1), new Vector3(MathF.Cos(a0) * r0, 0, MathF.Sin(a0) * r0) }) { st.SetNormal(Vector3.Up); st.AddVertex(v); }
        }
        st.GenerateNormals();
        return nStar = st.Commit();
    }

    // ---------------------------------------------------------------- Umi

    /// Umi: the open sea in a gale. The table stands on a small island of wave-washed rock hardly bigger than the
    /// court, nothing else in sight; heavy storm swells roll in and break white all round it, spray bursting up over
    /// the rim, spume blown across, rain slanting down. Skerries at its foot, weed and barnacles along the rim.
    void CUmi(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(3.9f, 2.75f);
        Vector2 Rim(float a) => LRim(a, 4.2f, 4.15f, 3.05f, 3.0f, 51);
        LIsle(Rim, 2.2f, "#3a3836", "#2e2c2a", "#2a4a60", 28);
        float sea = LG - 0.62f;
        NOcean(sea, false, ("deep", Hx("#0a2a48")), ("shallow", Hx("#2a7a90")), ("amp", 0.36f), ("wl", 4.4f), ("shore", new Vector2(4.15f, 3.0f)),
            ("speed", 1.5f), ("foam_amt", 1.5f), ("wdir", new Vector2(0.9f, 0.45f)));
        // skerries hugging the island's foot, and the breakers bursting over the rim
        var rocks = new List<(Vector3, Vector3)>();
        for (int i = 0; i < 16; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * (i + Rf(r, 0.1f, 0.9f)) / 16; var q = Rim(a) * Rf(r, 1.04f, 1.1f); float s = Rf(r, 0.35f, 0.7f);
            rocks.Add((new Vector3(q.X, sea - CG - 0.15f, q.Y), new Vector3(s * 1.4f, s * 1.3f, s)));
        }
        NSeaRocks(grp, rocks, "#34322f");
        for (int i = 0; i < 8; i++) { float a = -Mathf.Pi + Mathf.Tau * (i + Rf(r, 0.2f, 0.8f)) / 8; var q = Rim(a) * 1.04f; NSpray(new Vector3(q.X, sea - CG + 0.2f, q.Y), Rf(r, 0.7f, 1.05f), Rf(r, 2.2f, 3.8f)); }
        // the rim: barnacled boulders, weed and wrack thrown up by the waves
        var k = new NK();
        NEdge(k, ell, r, 220, 0.8f, 0.1f, 0f, 0f, 0.1f);
        var ins = LInside(Rim);
        for (int i = 0, tries = 0; i < 40 && tries < 1500; tries++)
        {
            float x = Rf(r, -4.5f, 4.5f), z = Rf(r, -3.3f, 3.3f);
            if (SEd(x, z, ell.X + 0.08f, ell.Y + 0.08f) < 1 || ins(x, z) < 0.05f) continue;
            float sz = Rf(r, 0.1f, 0.26f) * (z > 3.1f ? 0.6f : 1); k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.4f, sz * 0.7f, sz)), new Vector3(x, sz * 0.1f, z))); i++;
        }
        for (int i = 0; i < 30; i++) { float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * 0.96f; for (int j = 0; j < 4; j++) k.Frond.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, -1.2f) * Basis.FromScale(new Vector3(0.12f, 0.3f, 0.35f)), new Vector3(q.X + Rf(r, -0.1f, 0.1f), 0.02f, q.Y + Rf(r, -0.1f, 0.1f)))); }   // wrack
        NCommit(k, grp, "#5a8a34", "#44702c", fern: "#2e3e1a", bark: "#5a4a3a", rock: "#34322f", moss: "#2a3a20", grassRoot: "#2a3a1a", grassTip: "#6a7a3a", wind: 2.2f);
        // the gale: spume driven across, rain slanting down
        W3Particles(2, new Color(1f, 1f, 1f, 0.22f), 50, 3f, 1.6f, 0.05f, LG - 0.4f, LG + 0.5f, 0, new Vector3(1, 0.05f, 0.3f), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(28, "#3e3c3a", 28, "#46443f", ell, 14, "#3a3a38", false);
    }

    // ---------------------------------------------------------------- Umiiruka

    /// The dolphin lagoon: the table on a white sand bar in a clear turquoise lagoon, coral heads and sand showing
    /// through the shallows; surf breaks white on the reef further out; on your left palms lean over the bar's end,
    /// rocks at their feet; dolphins leap round the bar; shells and a starfish on the sand, driftwood, gulls.
    void CUmiiruka(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        Vector2 Rim(float a) => LRim(a, 4.9f, 4.85f, 3.7f, 3.65f, 61);
        LIsle(Rim, 0.35f, "#e8dcc0", "#d8c8a0", "#60b8c8", 29);
        float sea = LG - 0.08f;
        // the lagoon floor under clear water, its corals
        var bed = Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(44, 34) }, MaterialOverride = Shade(CStreetShader, ("mode", 29), ("stone", Hx("#6a9c98")), ("wet_amt", -1f), ("grid_glow", 0.15f), ("glow_col", new Color(0.8f, 1f, 1f))), Position = new Vector3(0, LG - 0.34f, -3) }, world);
        var ins = LInside(Rim);
        NCorals(grp, r, 160, (x, z) => ins(x, z) < -0.3f && SEd(x, z, 7.6f, 5.8f) < 1, -0.34f, 0.24f);
        NOcean(sea, true, ("deep", Hx("#0a4c8c")), ("shallow", Hx("#10b2c6")), ("amp", 0.05f), ("wl", 1.8f), ("shore", new Vector2(4.85f, 3.65f)), ("reef", 1.15f), ("clear", 0.22f), ("speed", 0.8f));
        // the palms and rocks at the bar's left end
        var k = new NK(); var nuts = new List<Transform3D>();
        foreach (var (x, z, h, lx, lz) in new[] { (-4.5f, -1.5f, 2.0f, -0.4f, -0.2f), (-4.6f, -0.3f, 1.7f, -0.5f, 0.1f), (-4.45f, 0.95f, 1.5f, -0.35f, 0.3f), (-4.0f, -2.5f, 1.3f, -0.25f, -0.4f) })
            NPalm(k, new Vector3(x, 0, z), h, new Vector3(lx, 0, lz), r, nuts);
        NPalm(k, new Vector3(4.1f, 0, -2.4f), 1.4f, new Vector3(0.35f, 0, -0.2f), r, nuts);
        foreach (var (x, z, s) in new[] { (-4.75f, -0.9f, 0.4f), (-4.6f, 1.5f, 0.3f), (-4.1f, -3.0f, 0.32f), (4.6f, 1.9f, 0.3f), (-5.5f, -1.9f, 0.45f), (-5.3f, 0.6f, 0.35f) }) k.Rock.Add(new Transform3D(new Basis(Vector3.Up, x) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.8f, s)), new Vector3(x, x < -5.2f ? -0.3f : s * 0.1f, z)));
        // the beach: shells, a starfish, driftwood, wrack
        var shells = new List<Transform3D>();
        for (int i = 0; i < 70; i++) { float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X * Rf(r, 1.01f, 1.06f), ell.Y * Rf(r, 1.01f, 1.07f)); shells.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.04f, 0.015f, 0.03f)), new Vector3(q.X, 0.005f, q.Y))); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 10, Rings = 4 }, W3M(Hx("#f0e4d4"), 0.5f), shells, false);
        W3Many(grp, NStarMesh(), W3M(Hx("#e8582a"), 0.7f), new List<Transform3D> { new(new Basis(Vector3.Up, 0.4f) * Basis.FromScale(new Vector3(0.13f, 0.08f, 0.13f)), new Vector3(4.2f, 0.01f, 2.9f)), new(new Basis(Vector3.Up, 1.4f) * Basis.FromScale(new Vector3(0.11f, 0.07f, 0.11f)), new Vector3(-3.0f, 0.01f, -3.4f)) }, false);
        NTube(k, DBez(new Vector3(2.2f, 0.04f, 3.3f), new Vector3(2.7f, 0.08f, 3.35f), new Vector3(3.1f, 0.05f, 3.4f), new Vector3(3.4f, 0.03f, 3.35f), 10), t => 0.05f * (1 - t * 0.5f), 8);
        NEdge(k, ell, r, 90, 0.2f, 0.5f, 0f, 0f, 0.14f);
        NCommit(k, grp, "#4a8a34", "#3a7a2c", fern: "#5a9a34", bark: "#8a7458", rock: "#7a7064", moss: "#5a6a3a", grassRoot: "#5a6a2a", grassTip: "#b0b060", wind: 1.2f);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, W3M(Hx("#5a3a1e"), 0.6f), nuts, false);
        // dolphins leaping round the bar
        NDolphinLeap(grp, new Vector3(5.6f, 0, -3.2f), new Vector3(0.05f, 0, 1), 2.6f, 0.8f, sea - CG, 0.5, r);
        NDolphinLeap(grp, new Vector3(-0.5f, 0, -4.3f), new Vector3(1, 0, 0), 2.8f, 0.7f, sea - CG, 2.4, r);
        NDolphinLeap(grp, new Vector3(5.5f, 0, 0.6f), new Vector3(0, 0, 1), 2.2f, 0.65f, sea - CG, 4.3, r);
        NDolphinLeap(grp, new Vector3(-5.6f, 0, 1.6f), new Vector3(0.1f, 0, -1), 2.0f, 0.6f, sea - CG, 3.2, r);
        NDolphinLeap(grp, new Vector3(-2.8f, 0, 4.25f), new Vector3(1, 0, 0), 2.6f, 0.55f, sea - CG, 1.5, r);
        XBirds(grp, new Vector3(-0.5f, 2.6f, -3.6f), 3, 1.1f, Colors.White, r, 0.85f, false, 5);
        CLand(29, "#e8dcc0", 29, "#ece2c8", ell, 7, "#d8c8a0", false);
    }

    // ---------------------------------------------------------------- A Legendary Ocean

    /// The sunken city: the table on a drowned plaza paved in great flags with a ring of wave mosaic, light rippling
    /// over it; on your left the ruined lighthouse-tower of the old city, tier on tier of arches, its grand stair down
    /// to the plaza; a colonnade half fallen round the court, broken arches; kelp forests swaying; schools of fish
    /// wheeling, a turtle gliding past, a manta overhead; shafts of light down from the surface, bubbles, sea snow.
    void CLegendaryOcean(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var stone = Shade(NStoneShader, ("base", Hx("#a8a48c")));
        var ruin = new NK();
        // the tower: a podium, three tiers of arched walls narrowing, balcony rings, a broken top
        var tc = new Vector3(-5.35f, 0, -2.1f);
        DAdd(grp, new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.15f, Height = 0.4f, RadialSegments = 32 }, stone).Position = tc + Vector3.Up * 0.2f;
        string inv(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        var arch = Shade(NStoneShader.Replace("void fragment() {", "void fragment() {\n  float aa = atan(wp.z - (" + inv(tc.Z) + "), wp.x - (" + inv(tc.X) + "));\n  float cl = fract(aa / 6.2832 * 10.0) - 0.5; float ty = fract((wp.y - 0.4) / 0.93);\n  if ((abs(cl) < 0.2 && ty > 0.14 && ty < 0.58) || length(vec2(cl / 0.2, (ty - 0.58) / 0.16)) < 1.0) discard;"), ("base", Hx("#a8a48c")));
        float y0 = 0.4f;
        foreach (var (rad, h) in new[] { (0.9f, 0.85f), (0.72f, 0.85f), (0.55f, 0.85f) })
        {
            DAdd(grp, new CylinderMesh { TopRadius = rad, BottomRadius = rad, Height = h, RadialSegments = 40, Rings = 4, CapTop = false, CapBottom = false }, arch).Position = tc + Vector3.Up * (y0 + h / 2);
            DAdd(grp, new CylinderMesh { TopRadius = rad * 0.82f, BottomRadius = rad * 0.82f, Height = h, RadialSegments = 24, CapTop = false, CapBottom = false }, Shade(NStoneShader, ("base", Hx("#6a6858")))).Position = tc + Vector3.Up * (y0 + h / 2);   // the inner wall
            DAdd(grp, new CylinderMesh { TopRadius = rad + 0.08f, BottomRadius = rad + 0.04f, Height = 0.08f, RadialSegments = 40 }, stone).Position = tc + Vector3.Up * (y0 + h + 0.04f);
            y0 += h + 0.08f;
        }
        for (int i = 0; i < 7; i++) { float a = i * 0.9f; ruin.Rock.Add(new Transform3D(new Basis(Vector3.Up, a) * Basis.FromScale(new Vector3(0.2f, Rf(r, 0.1f, 0.35f), 0.25f)), tc + new Vector3(MathF.Cos(a) * 0.5f, y0 + 0.05f, MathF.Sin(a) * 0.5f))); }
        // the grand stair from the tower down to the plaza
        for (int i = 0; i < 6; i++) DAdd(grp, new BoxMesh(), stone).Transform = new Transform3D(Basis.FromScale(new Vector3(0.7f, 0.4f - i * 0.065f, 0.16f)), tc + new Vector3(0.2f, (0.4f - i * 0.065f) / 2, 1.12f + i * 0.15f));
        // the colonnade round the court: columns, lintels, a few fallen; broken arches
        var cols = new List<Transform3D>(); var caps = new List<Transform3D>(); var lint = new List<Transform3D>();
        var standing = new List<Vector3>();
        for (float a = -2.4f; a < 1.6f; a += 0.24f)
        {
            var q = SE(a, ell.X + 0.55f, ell.Y + 0.5f); var p = new Vector3(q.X, 0, q.Y);
            if (p.X < -4.0f && p.Z < 0) continue;
            float hh = W3H(a * 9, 2) < 0.25f ? Rf(r, 0.3f, 0.8f) : 1.5f;
            if (p.Z > 3.0f) hh = MathF.Min(hh, 0.45f);
            cols.Add(new Transform3D(Basis.FromScale(new Vector3(0.22f, hh, 0.22f)), p + Vector3.Up * hh / 2));
            if (hh >= 1.5f) { caps.Add(new Transform3D(Basis.FromScale(new Vector3(0.34f, 0.12f, 0.34f)), p + Vector3.Up * (hh + 0.06f))); standing.Add(p); }
            else ruin.Rock.Add(new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Forward, 1.4f) * Basis.FromScale(new Vector3(0.22f, 0.5f, 0.22f)), p + new Vector3(0.3f, 0.11f, 0.2f)));
        }
        for (int i = 0; i + 1 < standing.Count; i++) if (standing[i].DistanceTo(standing[i + 1]) < 1.2f && W3H(i, 5) > 0.3f) { var m = (standing[i] + standing[i + 1]) / 2; var d = standing[i + 1] - standing[i]; lint.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-d.Z, d.X)) * Basis.FromScale(new Vector3(d.Length() + 0.3f, 0.16f, 0.3f)), m + Vector3.Up * 1.7f)); }
        W3Many(grp, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.5f, Height = 1, RadialSegments = 16, Rings = 3 }, stone, cols);
        var colAt = cols.Select(t => new Vector2(t.Origin.X, t.Origin.Z)).ToList();
        bool Clear(float x, float z, float d) => colAt.All(c => c.DistanceTo(new Vector2(x, z)) > d) && new Vector2(x - tc.X, z - tc.Z).Length() > 1.35f + d
            && !(MathF.Abs(x - 5.3f) < d + 0.2f && z > 0.2f && z < 2.0f) && !(MathF.Abs(z + 4.3f) < d + 0.2f && x > -1.4f && x < 0.8f) && SEd(x, z, ell.X + 0.15f, ell.Y + 0.15f) > 1;
        W3Many(grp, new BoxMesh(), stone, caps); W3Many(grp, new BoxMesh(), stone, lint);
        foreach (var (a, b) in new[] { (new Vector3(5.3f, 0, 0.4f), new Vector3(5.3f, 0, 1.8f)), (new Vector3(-1.2f, 0, -4.2f), new Vector3(0.6f, 0, -4.4f)) })
        {
            var pts = new List<Vector3>(); for (int i = 0; i <= 24; i++) { float t = i / 24f; pts.Add(a.Lerp(b, t) + Vector3.Up * MathF.Sin(t * MathF.PI) * 1.2f); }
            NTube(ruin, pts.Take(19).ToList(), t => 0.16f, 10);   // broken off
        }
        DAdd(grp, ruin.Bark.Commit(), stone);
        if (ruin.Rock.Count > 0) W3Many(grp, new BoxMesh(), stone, ruin.Rock);
        // kelp forests, corals among the ruins
        var kelp = new List<Transform3D>();
        foreach (var (cx, cz, n) in new[] { (-4.4f, 1.6f, 16), (5.85f, -1.6f, 14), (5.9f, 3.2f, 10), (-2.4f, -4.4f, 10), (2.6f, -4.6f, 9), (-4.6f, 3.4f, 8) })
            for (int i = 0, tries = 0; i < n && tries < 200; tries++)
            {
                float x = cx + Rf(r, -0.6f, 0.6f), z = cz + Rf(r, -0.5f, 0.5f); if (!Clear(x, z, 0.3f)) continue;
                kelp.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(Rf(r, 0.1f, 0.16f), Rf(r, 1.0f, 1.7f) * (cz > 2.5f ? 0.55f : 1), 1)), new Vector3(x, 0, z))); i++;
            }
        W3Many(grp, NKelpMesh(), Shade(NKelpShader), kelp, false);
        NCorals(grp, r, 70, (x, z) => Clear(x, z, 0.3f) && SEd(x, z, 7.5f, 5.6f) < 1, 0f, 0.25f);
        var k = new NK();
        NEdge(k, ell, r, 160, 0.5f, 0f, 0f, 0f, 0.1f);
        NCommit(k, grp, "#4a7a3a", "#3a6a30", rock: "#8a8670", moss: "#3a5a2a");
        // life: schools, a turtle, a manta; light shafts; bubbles; sea snow
        // above the colonnade (tops at 1.9) and clear of the tower, so nothing swims through stone or kelp
        NSchool(grp, new Vector3(4.3f, 2.25f, -1.8f), 40, 0.8f, 0.16f, "#2a6aa8", "#f0d040", 14, r);
        NSchool(grp, new Vector3(-3.3f, 1.6f, 3.5f), 30, 0.65f, 0.13f, "#c0c8d0", "#4a90c0", 11, r);
        NSchool(grp, new Vector3(4.5f, 2.25f, 2.5f), 24, 0.5f, 0.18f, "#e8702a", "#f8f0e0", 12, r);
        NTurtle(grp, new Vector3(0.2f, 1.4f, 0.1f), 4.2f, 3.7f, 0.7f, 44);
        NManta(grp, new Vector3(0.5f, 3.2f, 0.2f), 4.1f, 3.8f, 0.85f, 52);
        foreach (var (x, z, yaw, tilt, w, ph) in new[] { (-3.6f, -2.6f, 0.4f, 0.25f, 1.0f, 0f), (3.9f, -2.2f, -0.3f, 0.25f, 0.8f, 1.3f), (-3.9f, 2.4f, 0.2f, 0.2f, 0.9f, 2.6f), (4.2f, 2.2f, -0.5f, 0.25f, 0.7f, 3.7f), (0.4f, -4.0f, 0.1f, 0.2f, 1.1f, 4.4f) })
            NRay(grp, new Vector3(x, 0, z), yaw, tilt, w, 4.2f, ph);
        W3Particles(0, new Color(0.85f, 0.95f, 1f, 0.7f), 60, 4f, 0.5f, 0.035f, LG, LG + 0.1f, 0, Vector3.Up, new Vector2(-5.0f, -1.8f), new Vector2(1.2f, 1.2f));   // bubbles from the tower
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        W3Particles(2, new Color(0.9f, 0.95f, 1f, 0.35f), 220, 9f, 0.06f, 0.018f, LG, LG + 3f, 0, Vector3.Down, Vector2.Zero, new Vector2(7f, 5f));   // sea snow
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        DSurface(LG + 3.6f, "render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;", @"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.5; float n = w3fbm(p + vec2(TIME * 0.06, TIME * 0.04));
  float glint = smoothstep(0.62, 0.8, w3fbm(p * 2.5 - vec2(TIME * 0.1, 0.0)));
  // the table seen through this layer lies inside a window, kept clear so the cards read (camera at (0, 11.07, 6.67))
  vec2 q = (wp.xz - vec2(0.0, 2.35)) / 0.648; vec2 qe = abs(q) / vec2(4.0, 2.9); float sdq = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25);
  float win = smoothstep(1.0, 1.25, sdq);
  ALBEDO = mix(vec3(0.05, 0.28, 0.38), vec3(0.5, 0.85, 0.95), glint * 0.6) * (0.85 + 0.3 * n); ALPHA = (0.3 + glint * 0.08) * win;
}");
        CLand(29, "#8a9c90", 30, "#8a8e84", ell, 14, "#5e6a6c", true, 0.1f, new Color(0.75f, 1f, 1f));
    }

    void WaterRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "730  Umi · built", new (string, Func<Task>)[] { ("A · the open sea in a gale: a small rock island under the table, heavy swells breaking all round it, spray", () => CityShow("Umi", CUmi, "sea")) });
        add(G, "731  Umiiruka · built", new (string, Func<Task>)[] { ("A · the dolphin lagoon: a sand islet just the size of the court in clear water over coral, palms on your left, dolphins leaping", () => CityShow("Umiiruka", CUmiiruka, "lagoon")) });
        add(G, "732  A Legendary Ocean · built", new (string, Func<Task>)[] { ("A · the sunken city: a drowned plaza, the ruined tower on your left, kelp, fish, a turtle, light from above", () => CityShow("A Legendary Ocean", CLegendaryOcean, "deep")) });
    }
}
