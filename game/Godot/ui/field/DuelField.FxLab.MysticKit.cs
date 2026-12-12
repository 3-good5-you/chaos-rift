using Godot;

namespace PoC.Game.UI;

/// MYSTIC & SPACE worlds (2026-11-28, lab rows 733+): Neo Space, Mystic Plasma Zone, Fusion Gate, The Seal of
/// Orichalcos. Each its own idea, the landmark on your left, a plain field under the cards, something always moving.
public partial class DuelField
{
    // ---------------------------------------------------------------- shared pieces

    /// Segment distance and a rune: three strokes between points of a 3x3 lattice inside a cell (f in 0..1).
    const string MGlsl = @"
float mseg(vec2 p, vec2 a, vec2 b) { vec2 pa = p - a, ba = b - a; return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0)); }
float mrune(vec2 f, float id) {
  float d = 9.0;
  for (int k = 0; k < 3; k++) {
    float fk = float(k);
    vec2 a = vec2(floor(w3h(vec2(id, fk * 3.1)) * 3.0), floor(w3h(vec2(id + 7.0, fk * 5.3)) * 3.0)) * 0.3 + 0.2;
    vec2 b = vec2(floor(w3h(vec2(id + 3.0, fk * 1.7)) * 3.0), floor(w3h(vec2(id + 11.0, fk * 2.9)) * 3.0)) * 0.3 + 0.2;
    if (length(a - b) < 0.1) b = vec2(0.8) - a + 0.2;
    d = min(d, mseg(f, a, b));
  }
  return d;
}
vec3 mrainbow(float t) { return 0.5 + 0.5 * cos(6.2832 * (t + vec3(0.0, 0.33, 0.67))); }
";

    /// A ground surface from a grid of points, every triangle facing up, smooth-shaded.
    static ArrayMesh MSurf(Func<int, int, Vector3> P, int nu, int nv, bool wrapU = false)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void T(Vector3 a, Vector3 b, Vector3 c) { if ((b - a).Cross(c - a).Y > 0) (b, c) = (c, b); st.SetUV(new Vector2(a.X, a.Z)); st.AddVertex(a); st.SetUV(new Vector2(b.X, b.Z)); st.AddVertex(b); st.SetUV(new Vector2(c.X, c.Z)); st.AddVertex(c); }
        for (int i = 0; i < nu; i++)
        {
            int i1 = wrapU ? (i + 1) % nu : i + 1;
            for (int j = 0; j < nv; j++) { var a = P(i, j); var b = P(i1, j); var c = P(i1, j + 1); var d = P(i, j + 1); T(a, b, c); T(a, c, d); }
        }
        st.Index(); st.GenerateNormals();
        return st.Commit();
    }

    static ArrayMesh? mCryst;
    /// A crystal one unit tall: a six-sided prism with a pointed tip, flat facets.
    static ArrayMesh MCrystalMesh()
    {
        if (mCryst != null) return mCryst;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 R(int i, float y) { float a = i * Mathf.Tau / 6; return new(MathF.Cos(a) * 0.5f, y, MathF.Sin(a) * 0.5f); }
        void T(Vector3 a, Vector3 b, Vector3 c) { var o = (a + b + c) / 3 - new Vector3(0, 0.35f, 0); if ((b - a).Cross(c - a).Dot(o) > 0) (b, c) = (c, b); st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); }
        var tip = new Vector3(0, 1, 0);
        for (int i = 0; i < 6; i++) { T(R(i, -0.1f), R(i, 0.72f), R(i + 1, 0.72f)); T(R(i, -0.1f), R(i + 1, 0.72f), R(i + 1, -0.1f)); T(R(i, 0.72f), tip, R(i + 1, 0.72f)); }
        st.GenerateNormals();
        return mCryst = st.Commit();
    }

    /// Crystal: iridescent facets (rainbow by height and angle), light moving inside; `tint` > 0 pulls it to one colour.
    const string MCrystalShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + MGlsl + @"
uniform float glow = 1.0;
uniform vec3 tint : source_color = vec3(1.0);
uniform float tint_amt = 0.0;
varying vec3 lp; varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
  vec3 c = mrainbow(wp.y * 0.3 + fres * 0.7 + TIME * 0.04 + w3fbm(wp.xz * 1.5) * 0.5);
  c = mix(c, tint, tint_amt);
  float inner = w3fbm(vec2(lp.y * 4.0 - TIME * 0.3, atan(lp.z, lp.x) * 1.5));
  ALBEDO = mix(vec3(0.06, 0.05, 0.1), c, 0.3 + fres * 0.5);
  EMISSION = c * (0.15 + 0.75 * inner * inner + fres * 0.5) * glow;
  ROUGHNESS = 0.06; SPECULAR = 0.9; METALLIC = 0.15;
}";

    /// Dressed stone in coursed blocks with runes cut in some, glowing.
    const string MRuneStoneShader = "shader_type spatial;\n" + W3Noise + MGlsl + @"
uniform vec3 base : source_color = vec3(0.3, 0.27, 0.34);
uniform vec3 rune_col : source_color = vec3(1.0, 0.75, 0.3);
uniform float rune_amt = 1.0;
uniform float scale = 1.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 bq = vec2(wp.x * 0.8 + wp.z * 0.6, wp.y) * vec2(3.0, 4.0) * scale; float row = floor(bq.y); bq.x += mod(row, 2.0) * 0.5;
  vec2 bc = floor(bq); vec2 bf = fract(bq); float j = smoothstep(0.0, 0.07, min(min(bf.x, 1.0 - bf.x), min(bf.y, 1.0 - bf.y)));
  vec3 c = base * (0.7 + 0.4 * w3h(bc)) * (0.85 + 0.25 * w3fbm(wp.xz * 6.0 + wp.y * 5.0)) * mix(0.45, 1.0, j);
  c *= 1.0 - smoothstep(0.62, 0.8, w3fbm(wp.xz * 3.0 + wp.y * 2.0)) * 0.3;
  float ln = smoothstep(0.06, 0.0, mrune(bf, bc.x * 13.0 + bc.y * 7.0)) * step(0.5, w3h(bc + 5.0)) * rune_amt;
  c = mix(c, rune_col * 0.45, ln);
  ALBEDO = c; ROUGHNESS = 0.75;
  EMISSION = rune_col * ln * (0.8 + 0.5 * sin(TIME * 2.0 + bc.x * 1.3 + bc.y));
}";

    /// Orichalcos stone: glossy black, green veins and rune bands burning in it, pulsing upward.
    const string MOrichShader = "shader_type spatial;\n" + W3Noise + MGlsl + @"
uniform vec3 vein : source_color = vec3(0.2, 1.0, 0.45);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec3 c = vec3(0.045, 0.055, 0.055) * (0.8 + 0.4 * w3fbm(wp.xz * 5.0 + wp.y * 4.0));
  float v = smoothstep(0.022, 0.0, abs(w3fbm(vec2(wp.x + wp.z, wp.y) * 2.5) - 0.5)) * step(0.42, w3fbm(wp.xz * 1.3 + wp.y));
  vec2 rq = vec2((wp.x - wp.z) * 6.0, wp.y * 6.0); vec2 rc = floor(rq);
  float band = step(abs(fract(wp.y * 1.2) - 0.5), 0.09);
  float rn = smoothstep(0.07, 0.0, mrune(fract(rq), rc.x + rc.y * 17.0)) * band;
  float pulse = 0.65 + 0.35 * sin(TIME * 1.8 - wp.y * 2.5);
  ALBEDO = c + vein * (v + rn) * 0.25; ROUGHNESS = 0.16; SPECULAR = 0.85;
  EMISSION = vein * (v * 0.9 + rn * 1.3) * pulse;
}";

    /// A big additive layer over the ground (seals, swirls of light): `body` writes ALBEDO from wp.
    void MGlow(float y, string body, params (string, Variant)[] u) =>
        DSurface(y, "render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;", MGlsl + "void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\n" + body, 0, u);

    // ---------------------------------------------------------------- Neo Space

    /// Neo Space: the table on the flat crown of a small moon, its grey dust pitted with craters; past the court the
    /// ground rounds away on every side into deep space, where a rainbow nebula swirls among stars and comets streak
    /// by; on your left a great spire of iridescent crystal bursts from the moon, light moving inside it; rainbow
    /// aurora ribbons ripple over the moon's shoulders; crystal shards glint in the dust.
    void CNeoSpace(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        const float RX = 4.5f, RZ = 3.35f;
        float Drop(float s) => s <= 1 ? 0 : -MathF.Pow((s - 1) * 6.5f, 2f) * (1 + (s - 1) * 2);
        float At(float x, float z) => Drop(SEd(x, z, RX, RZ));
        // space below: the nebula, stars
        DSurface(LG - 11f, "render_mode unshaded, cull_disabled;", MGlsl + @"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz - vec2(-2.0, -3.0); float rr = length(p); float a = atan(p.y, p.x);
  float sw = a + rr * 0.3 - TIME * 0.035;
  vec2 q = vec2(cos(sw), sin(sw)) * rr;
  float n = w3fbm(q * 0.22 + vec2(TIME * 0.01, 0.0)); float n2 = w3fbm(q * 0.6 - TIME * 0.02);
  float arms = pow(0.5 + 0.5 * sin(sw * 2.0 + n * 5.0), 2.0);
  float dens = smoothstep(0.32, 0.8, n * 0.7 + n2 * 0.4) * (0.35 + 0.9 * arms);
  vec3 c = vec3(0.008, 0.006, 0.025) + mrainbow(n * 1.4 + rr * 0.025 + TIME * 0.008) * dens * dens * 0.75;
  c += vec3(1.0, 0.95, 0.9) * pow(dens, 3.0) * 0.4;
  vec2 sp = wp.xz * 3.0; vec2 si = floor(sp); float h = w3h(si);
  c += vec3(0.9, 0.92, 1.0) * step(0.982, h) * smoothstep(0.22, 0.0, length(fract(sp) - 0.5)) * (0.55 + 0.45 * sin(TIME * 2.5 + h * 60.0));
  vec2 sp2 = wp.xz * 9.0; c += vec3(0.6) * step(0.993, w3h(floor(sp2))) * smoothstep(0.3, 0.0, length(fract(sp2) - 0.5));
  ALBEDO = c;
}");
        // the moon: a flat crown under the court, rounding away past it
        const int NA = 240, NS = 22;
        Vector3 MP(int i, int j)
        {
            float a = -Mathf.Pi + Mathf.Tau * i / NA, c = MathF.Cos(a), s0 = MathF.Sin(a);
            float s = j == 0 ? 0 : 1 + 0.42f * MathF.Pow((j - 1) / (float)(NS - 2), 1.2f);
            var q = SE(a, RX, RZ) * (j == 0 ? 0 : s) * (j <= 1 ? 1 : 1 + (W3Fbm(c * 3 + 5, s0 * 3) - 0.5f) * 0.05f);
            return new Vector3(q.X, LG - 0.002f + Drop(s), q.Y);
        }
        Tmp(new MeshInstance3D { Mesh = MSurf(MP, NA, NS - 1, true), MaterialOverride = Shade(CStreetShader, ("mode", 31), ("stone", Hx("#8a8890")), ("wet_amt", -1f), ("grid_glow", 1f), ("glow_col", new Color(0.8f, 0.7f, 1f))) }, world);
        // the crystal spire on your left, its cluster, the rock it breaks out of
        var k = new NK();
        var big = new List<Transform3D>(); var small = new List<Transform3D>();
        var sp = new Vector3(-4.6f, At(-4.6f, -0.9f), -0.9f);
        big.Add(new Transform3D(new Basis(new Vector3(0.2f, 0, 1).Normalized(), -0.22f) * Basis.FromScale(new Vector3(0.6f, 2.5f, 0.6f)), sp + new Vector3(0, -0.2f, 0)));
        foreach (var (dx, dz, h, tx, tz) in new[] { (0.45f, 0.3f, 1.7f, -0.35f, 0.2f), (-0.35f, 0.4f, 1.4f, 0.3f, -0.35f), (0.3f, -0.45f, 1.9f, -0.25f, -0.3f), (-0.3f, -0.35f, 1.2f, 0.35f, 0.25f), (0.7f, -0.1f, 1.0f, -0.55f, 0.1f), (0.1f, 0.65f, 0.9f, 0.1f, -0.6f) })
        {
            var p = sp + new Vector3(dx, At(sp.X + dx, sp.Z + dz) - sp.Y - 0.15f, dz);
            big.Add(new Transform3D(new Basis(new Vector3(tz, 0, -tx).Normalized(), new Vector2(tx, tz).Length()) * Basis.FromScale(new Vector3(0.36f, h, 0.36f) * Rf(r, 0.85f, 1.1f)), p));
        }
        for (int i = 0; i < 7; i++) { float a = i * 0.9f + 0.3f; var p = sp + new Vector3(MathF.Cos(a) * 0.75f, 0, MathF.Sin(a) * 0.6f); p.Y = At(p.X, p.Z) - 0.05f; k.Rock.Add(new Transform3D(new Basis(Vector3.Up, a) * Basis.FromScale(new Vector3(0.55f, 0.32f, 0.5f)), p)); }
        // shards in the dust, boulders, the court's edge
        for (int i = 0, tries = 0; i < 46 && tries < 2000; tries++)
        {
            float x = Rf(r, -6.2f, 6.2f), z = Rf(r, -4.8f, 4.6f); float s = SEd(x, z, RX, RZ);
            if (s < 1.02f || s > 1.3f) continue;
            float y = At(x, z); var up = new Vector3(Rf(r, -0.5f, 0.5f), 1, Rf(r, -0.5f, 0.5f)).Normalized();
            int n = 2 + r.Next(3);
            for (int c = 0; c < n; c++) small.Add(new Transform3D(new Basis(new Vector3(up.Z, 0, -up.X).Normalized(), Rf(r, 0.2f, 0.7f)) * new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.07f, Rf(r, 0.18f, 0.42f), 0.07f)), new Vector3(x + Rf(r, -0.1f, 0.1f), y - 0.04f, z + Rf(r, -0.1f, 0.1f))));
            i++;
        }
        for (int i = 0, tries = 0; i < 60 && tries < 2000; tries++)
        {
            float x = Rf(r, -6.2f, 6.2f), z = Rf(r, -4.8f, 4.6f); float s = SEd(x, z, RX, RZ);
            if (s < 0.99f || s > 1.32f) continue;
            float sz = Rf(r, 0.1f, 0.38f) * (z > 3f ? 0.6f : 1); k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.3f, sz * 0.65f, sz)), new Vector3(x, At(x, z) + sz * 0.05f, z))); i++;
        }
        NEdge(k, ell, r, 150, 1f, 0f, 0f, 0f, 0.1f);
        var cm = Shade(MCrystalShader, ("glow", 1.1f));
        W3Many(grp, MCrystalMesh(), cm, big);
        W3Many(grp, MCrystalMesh(), Shade(MCrystalShader, ("glow", 0.9f)), small, false);
        NCommit(k, grp, "#555", "#555", rock: "#6e6c74", moss: "#5a5870");
        DLight(sp + new Vector3(0.4f, 1.6f, 0.3f), Hx("#b890ff"), 2.2f, 5f, true);
        // aurora: rainbow ribbons rippling over the moon's shoulders
        var aur = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + MGlsl + @"
uniform float seed = 0.0;
void vertex() { VERTEX.y += sin(UV.x * 18.0 + TIME * 0.9 + seed) * 0.08 * UV.y; VERTEX.x += sin(UV.x * 11.0 - TIME * 0.6 + seed) * 0.12 * UV.y; }
void fragment() {
  float streak = w3n(vec2(UV.x * 160.0 + seed, TIME * 0.4)) * 0.6 + w3n(vec2(UV.x * 40.0 - TIME * 0.2, seed)) * 0.4;
  float fall = smoothstep(0.0, 0.12, UV.y) * smoothstep(1.0, 0.35, UV.y) * smoothstep(0.0, 0.08, UV.x) * smoothstep(1.0, 0.92, UV.x);
  ALBEDO = mrainbow(UV.x * 2.5 + UV.y * 0.3 + TIME * 0.05 + seed) * (0.35 + 0.65 * streak) * fall * 0.95;
}");
        foreach (var (a0, a1, h, sd) in new[] { (-2.9f, -1.5f, 1.3f, 0f), (-0.9f, 0.5f, 0.9f, 2f), (1.1f, 2.0f, 0.55f, 4f), (2.5f, 3.4f, 0.8f, 6f) })
        {
            var m = (ShaderMaterial)aur.Duplicate(); m.SetShaderParameter("seed", sd);
            DAdd(grp, XSheet((u, v) => { float a = a0 + (a1 - a0) * u; var q = SE(a, RX, RZ) * 1.1f; return new Vector3(q.X, Drop(1.1f) - 0.25f + v * h * (MathF.Sin(a) > 0.5f ? 0.6f : 1f), q.Y); }, 60, 6), m, false);
        }
        // comets crossing below, glints drifting
        W3Particles(1, new Color(0.85f, 0.9f, 1f, 0.8f), 5, 3.5f, 6f, 0.07f, LG - 7.5f, LG - 5.5f, 14f, new Vector3(1, -0.25f, 0.35f), new Vector2(-2f, -1f), new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-14, -12, -12), new Vector3(28, 16, 24));
        W3Particles(2, new Color(0.85f, 0.8f, 1f, 0.5f), 40, 6f, 0.15f, 0.03f, LG, LG + 1.2f, 0, null, new Vector2(-4.6f, -1.2f), new Vector2(1.4f, 1.4f));
        CLand(31, "#8a8890", 31, "#8e8c94", ell, 14, "#6e6c74", false, 1f, new Color(0.8f, 0.7f, 1f));
    }

    // ---------------------------------------------------------------- Mystic Plasma Zone

    /// The plasma zone: the table on a slab of scorched slate in a dark moor of wind-torn grass and heather, plasma
    /// crawling violet in its cracks; jagged crags round it, pointed stones that throw arcs of plasma from tip to tip;
    /// on your left a plasma storm touches down, a twisting funnel of violet light with lightning inside it, debris
    /// whirling at its foot; lightning strikes the crags; violet mist creeps over the moor.
    void CPlasmaZone(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var violet = new Color(0.72f, 0.42f, 1f);
        var k = new NK();
        var tw = new Vector3(-4.6f, 0, -1.6f);
        bool Free(float x, float z) => SEd(x, z, ell.X + 0.1f, ell.Y + 0.1f) > 1 && new Vector2(x - tw.X, z - tw.Z).Length() > 0.9f;
        NGrassField(k, 2600, r, Free, (x, z) => z > 3.4f ? 0.12f : 0.2f);
        for (int i = 0, tries = 0; i < 260 && tries < 3000; tries++) { float x = Rf(r, -6.5f, 6.5f), z = Rf(r, -5f, 4.8f); if (!Free(x, z)) continue; k.Flower[2].Add(new Transform3D(Basis.FromScale(new Vector3(0.05f, 0.035f, 0.05f)), new Vector3(x, 0.03f, z))); i++; }
        NEdge(k, ell, r, 140, 0.7f, 0.5f, 0f, 0f, 0.14f);
        // crags at the back and right, low in front; the pointed stones that carry the arcs
        foreach (var (x, z, h) in new[] { (-2.8f, -4.5f, 1.3f), (-1.2f, -4.8f, 1.6f), (0.9f, -4.6f, 1.2f), (2.6f, -4.7f, 1.7f), (4.4f, -4.3f, 1.4f), (5.9f, -3.0f, 1.8f), (6.2f, -0.6f, 1.3f), (6.0f, 1.7f, 1.5f), (5.6f, 3.6f, 0.8f), (2.3f, 4.5f, 0.45f), (-1.6f, 4.6f, 0.4f), (-5.6f, 3.4f, 0.7f), (-6.2f, 1.2f, 1.0f) })
        {
            k.Rock.Add(new Transform3D(new Basis(Vector3.Up, x * 1.7f) * new Basis(Vector3.Forward, Rf(r, -0.15f, 0.15f)) * Basis.FromScale(new Vector3(h * 0.55f, h * 1.3f, h * 0.45f)), new Vector3(x, h * 0.3f, z)));
            k.Rock.Add(new Transform3D(new Basis(Vector3.Up, z) * Basis.FromScale(new Vector3(h * 0.45f, h * 0.6f, h * 0.4f)), new Vector3(x + h * 0.4f, h * 0.1f, z + Rf(r, -0.3f, 0.3f))));
        }
        var tips = new List<Vector3>();
        var stoneM = Shade(NRockShader, ("base", Hx("#3a3640")), ("jag", 0.18f));
        var spike = new List<Transform3D>();
        foreach (var (x, z, h) in new[] { (-2.4f, -3.85f, 1.15f), (1.4f, -3.9f, 1.25f), (4.75f, -2.4f, 1.3f), (4.9f, 1.2f, 1.1f), (3.6f, 3.75f, 0.6f), (-3.4f, 3.8f, 0.55f) })
        {
            spike.Add(new Transform3D(new Basis(Vector3.Up, x) * Basis.FromScale(new Vector3(0.32f, h, 0.28f)), new Vector3(x, 0, z)));
            tips.Add(new Vector3(x, h * 0.93f, z));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.5f, Height = 1, RadialSegments = 7, Rings = 6 }, stoneM, spike.Select(t => new Transform3D(t.Basis, t.Origin + Vector3.Up * t.Basis.Scale.Y * 0.5f)).ToList());
        var orb = W3M(Hx("#2a1040"), 0.2f, 0, violet, 5f);
        foreach (var t in tips) { DAdd(grp, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 10, Rings = 6 }, orb, false).Position = t + Vector3.Up * 0.04f; DLight(t, violet, 0.6f, 1.6f, true); }
        for (int i = 0; i < tips.Count; i++) { var a = tips[i]; var b = tips[(i + 1) % tips.Count]; if (a.DistanceTo(b) < 4.6f) XBolt(grp, a + Vector3.Up * 0.04f, b + Vector3.Up * 0.04f, r, 1.6f, Hx("#e8d8ff"), violet); }
        XBolt(grp, new Vector3(2.0f, 6.5f, -5.6f), new Vector3(2.6f, 2.2f, -4.7f), r, 3.2f, Hx("#f0e8ff"), violet);
        NCommit(k, grp, "#555", "#555", rock: "#34303a", moss: "#2a3424", grassRoot: "#141a14", grassTip: "#4e5a44", wind: 2.6f);
        // the plasma storm touching down
        var fun = new Node3D { Position = tw }; grp.AddChild(fun);
        Vector3 FP(float u, float v, float sc)
        {
            float a = u * Mathf.Tau, fl = Mathf.SmoothStep(0.7f, 1f, v), rad = (0.15f + 0.55f * MathF.Pow(v, 1.5f) + 0.4f * fl * fl) * sc;
            return new Vector3(MathF.Cos(a) * rad + 0.45f * v * v, v * 2.5f - fl * 0.25f, MathF.Sin(a) * rad - 0.35f * v);
        }
        var cloud = Shade("shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void fragment() {
  float s = UV.x * 2.0 + UV.y * 1.6 - TIME * 0.7;
  float n = w3fbm(vec2(s * 3.0, UV.y * 5.0 - TIME * 0.5)) * 0.75 + w3n(vec2(UV.x * 40.0 - TIME * 3.0, UV.y * 10.0)) * 0.25;
  vec3 c = mix(vec3(0.16, 0.09, 0.28), vec3(0.72, 0.58, 1.0), smoothstep(0.45, 0.85, n));
  c += vec3(0.5, 0.35, 1.0) * smoothstep(0.75, 0.95, n) * (0.6 + 0.4 * sin(TIME * 9.0 + UV.y * 20.0));
  ALBEDO = c; ALPHA = smoothstep(0.28, 0.55, n) * smoothstep(0.0, 0.12, UV.y) * smoothstep(1.0, 0.8, UV.y + (w3n(vec2(UV.x * 14.0 - TIME * 0.3, 2.0)) - 0.5) * 0.25) * 0.92;
}");
        DAdd(fun, XSheet((u, v) => FP(u, v, 1f), 40, 24), cloud, false);
        DAdd(fun, XSheet((u, v) => FP(u, v, 0.45f), 24, 24), Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + "\nvoid fragment() { float n = w3fbm(vec2(UV.x * 6.0 + UV.y * 3.0 - TIME * 2.0, UV.y * 6.0)); ALBEDO = vec3(0.7, 0.55, 1.0) * smoothstep(0.45, 0.8, n) * smoothstep(0.0, 0.1, UV.y) * 0.8; }"), false);
        var spin = fun.CreateTween().SetLoops(); spin.TweenProperty(fun, "rotation:y", -Mathf.Tau, 6).From(0f);
        XBolt(grp, tw + new Vector3(0.8f, 2.4f, -0.3f), tw + new Vector3(0.05f, 0.02f, 0), r, 1.4f, Hx("#f4ecff"), violet);
        XBolt(grp, tw + new Vector3(0.45f, 1.9f, -0.2f), tw + new Vector3(-0.3f, 0.6f, 0.2f), r, 2.1f, Hx("#f4ecff"), violet);
        DAdd(grp, new CylinderMesh { TopRadius = 0.85f, BottomRadius = 0.85f, Height = 0.01f, RadialSegments = 32 }, Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { float rr = length(lp.xz) / 0.85; float a = atan(lp.z, lp.x); float sw = w3fbm(vec2(a * 2.0 + rr * 4.0 + TIME * 2.0, rr * 3.0)); ALBEDO = vec3(0.6, 0.35, 1.0) * smoothstep(1.0, 0.2, rr) * smoothstep(0.45, 0.8, sw) * 0.7; }"), false).Position = tw + Vector3.Up * 0.02f;
        DLight(tw + Vector3.Up * 1.2f, violet, 2.4f, 4.5f, true);
        W3Particles(2, new Color(0.75f, 0.6f, 1f, 0.7f), 60, 2.5f, 1.2f, 0.035f, LG, LG + 1.0f, 0, null, new Vector2(tw.X, tw.Z), new Vector2(0.7f, 0.7f));
        W3Particles(0, new Color(0.8f, 0.6f, 1f, 0.6f), 50, 5f, 0.35f, 0.025f, LG, LG + 0.4f, 0, null, Vector2.Zero, new Vector2(6.5f, 4.8f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        DMist(LG + 0.1f, new Color(0.42f, 0.28f, 0.62f), 0.25f, 0.5f, 1.6f);
        CLand(34, "#2e3a2c", 33, "#3a3644", ell, 14, "#36323e", true, 0.45f, violet);
    }

    // ---------------------------------------------------------------- Fusion Gate

    /// The fusion gate: the table on a platform of dark rune-cut stone inlaid with the card's neon grid, standing in
    /// the eye of a great vortex; violet and gold streams spiral round it and down into the dark below, carrying carved
    /// monster tablets and broken stones inward until they sink; ruined walls and arches cling to the vortex's rim;
    /// on your left, on the platform's end, the Gate: an arch-ring of rune-carved voussoirs on a stepped plinth between
    /// two pylons, a vortex of its own turning inside it.
    void CFusionGate(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var green = new Color(0.3f, 1f, 0.55f);
        Vector2 Rim(float a) => LRim(a, 5.55f, 4.8f, 3.6f, 3.55f, 17);
        var ins = LInside(Rim);
        LIsle(Rim, 2.4f, "#2e2a38", "#3a3448", "#1a0c30", 32, 0.6f, green);
        // the vortex: a bowl of spiralling light round the platform, deepest at its foot
        const float B0 = -1.5f;
        float Bowl(float s) => B0 + 1.7f * MathF.Pow(Mathf.Clamp((s - 1) / 1.6f, 0, 1), 0.8f);
        float SAt(float x, float z) { float a = MathF.Atan2(z, x); return new Vector2(x, z).Length() / Rim(a).Length(); }
        Tmp(new MeshInstance3D { Mesh = MSurf((i, j) => { float a = -Mathf.Pi + Mathf.Tau * i / 200, s = 0.97f + 1.8f * j / 30f; var q = Rim(a) * s; return new Vector3(q.X, LG + Bowl(MathF.Max(s, 1)) - (s < 1 ? 0.3f : 0), q.Y); }, 200, 30, true),
            MaterialOverride = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * vec2(1.0, 1.3); float rr = length(p); float a = atan(p.y, p.x);
  float sw = a * 2.0 + log(rr) * 6.0 + TIME * 0.55;
  float n = w3fbm(vec2(sw * 1.2, log(rr) * 3.0 - TIME * 0.3));
  float brush = w3fbm(vec2(sw * 9.0, log(rr) * 2.5 - TIME * 0.6));
  float fine = w3n(vec2(sw * 40.0, log(rr) * 6.0 - TIME * 1.2));
  float band = 0.5 + 0.5 * sin(sw + n * 3.5);
  float g = smoothstep(0.5, 0.72, band);
  vec3 c = mix(mix(vec3(0.16, 0.03, 0.42), vec3(0.52, 0.2, 0.98), brush), mix(vec3(0.95, 0.5, 0.05), vec3(1.0, 0.86, 0.38), brush), g);
  c = mix(c, vec3(0.25, 0.75, 1.0), smoothstep(0.44, 0.5, band) * smoothstep(0.56, 0.5, band) * 0.7);
  c *= 0.3 + 0.85 * smoothstep(0.25, 0.75, brush) + 0.2 * fine;
  float deep = smoothstep(-1.45, -0.7, wp.y + 0.3);
  c *= mix(0.1, 1.0, deep);
  ALBEDO = c * 0.25; EMISSION = c * 0.32; ROUGHNESS = 0.7;
}") }, world);
        // tablets and broken stones carried round and inward until they sink
        var tab = Shade("shader_type spatial;\n" + W3Noise + MGlsl + @"
uniform vec3 base : source_color = vec3(0.46, 0.4, 0.52);
varying vec3 lp; varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 q = lp.xy / vec2(0.4, 0.55);
  float face = step(0.04, abs(lp.z));
  vec3 c = base * (0.75 + 0.35 * w3fbm(lp.xy * 7.0 + lp.z * 3.0)) * (0.9 + 0.15 * w3n(lp.xy * 90.0));
  float fr = max(abs(q.x), abs(q.y));
  float frame = smoothstep(0.02, 0.0, abs(fr - 0.86) - 0.04);
  vec2 e = q * vec2(1.0, 0.73); float rr = length(e);
  float circ = smoothstep(0.025, 0.0, abs(rr - 0.58));
  float st = 9.0;
  for (int t = 0; t < 2; t++) for (int i = 0; i < 3; i++) {
    float a0 = 1.5708 + float(t) * 1.0472 + float(i) * 2.0944, a1 = a0 + 2.0944;
    st = min(st, mseg(e, vec2(cos(a0), sin(a0)) * 0.5, vec2(cos(a1), sin(a1)) * 0.5));
  }
  float star = smoothstep(0.03, 0.0, st);
  float band = step(0.68, abs(q.y)) * step(abs(q.y), 0.8) * step(abs(q.x), 0.7);
  float rn = band * smoothstep(0.08, 0.0, mrune(vec2(fract(q.x * 4.0), fract((abs(q.y) - 0.68) / 0.12)), floor(q.x * 4.0) + sign(q.y) * 9.0));
  float carve = face * clamp(frame + circ + star + rn, 0.0, 1.0);
  c = mix(c, c * 0.45, carve * 0.8);
  c *= 1.0 - smoothstep(0.6, 0.85, w3fbm(lp.xy * 3.0 + 9.0)) * 0.35;
  ALBEDO = c; ROUGHNESS = 0.85;
  EMISSION = vec3(1.0, 0.7, 0.3) * face * (star + circ) * 0.35 * (0.7 + 0.3 * sin(TIME * 2.0 + wp.x));
}");
        var stone = Shade(MRuneStoneShader, ("base", Hx("#4a4258")), ("rune_col", Hx("#ffc060")), ("scale", 1.6f));
        var plain = Shade(MRuneStoneShader, ("base", Hx("#4a4258")), ("rune_amt", 0f), ("scale", 2.2f));
        var tabMesh = new BoxMesh { Size = new Vector3(0.8f, 1.1f, 0.1f) };
        var chunk = new BoxMesh { Size = new Vector3(0.36f, 0.26f, 0.3f) };
        for (int i = 0; i < 18; i++)
        {
            bool isTab = i % 3 == 0;
            var tn = new Node3D(); grp.AddChild(tn);
            float sc = isTab ? Rf(r, 0.75f, 1.0f) : Rf(r, 0.6f, 1.3f);
            DAdd(tn, isTab ? tabMesh : chunk, isTab ? tab : plain).Scale = Vector3.One * sc;
            float a0 = i * Mathf.Tau / 18 + Rf(r, -0.2f, 0.2f), spinA = Rf(r, -2f, 2f), tilt = Rf(r, 0.3f, 1.2f), per = Rf(r, 26f, 34f);
            void Put(float t)
            {
                float s = 1.42f - 0.4f * t, a = a0 - t * 1.6f;
                var q = Rim(a) * s; float y = Bowl(s) + (isTab ? 0.35f : 0.12f) * sc - Mathf.SmoothStep(0.8f, 1f, t) * 1.0f - Mathf.SmoothStep(0.06f, 0f, t) * 0.8f;
                tn.Transform = new Transform3D(new Basis(Vector3.Up, a + spinA * t) * new Basis(Vector3.Right, tilt + t * 0.4f), new Vector3(q.X, y, q.Y));
            }
            float off = Rf(r, 0, 1);
            Put(off);
            var mv = tn.CreateTween().SetLoops(); mv.TweenMethod(Callable.From<float>(Put), off, 1f, per * (1 - off)); mv.TweenMethod(Callable.From<float>(Put), 0f, off, per * off);
        }
        // ruined walls and an arch on the vortex's rim
        var blocks = new List<Transform3D>();
        void Wall(float x, float z, float yaw, int n, int rows)
        {
            float y0 = Bowl(SAt(x, z)) - 0.1f;
            var dir = new Vector3(MathF.Cos(yaw), 0, MathF.Sin(yaw));
            for (int row = 0; row < rows; row++)
                for (int c = 0; c < n - row + (row == 0 ? 0 : r.Next(2) - 1); c++)
                {
                    if (r.NextDouble() < 0.12) continue;
                    var p = new Vector3(x, y0 + 0.21f + row * 0.4f, z) + dir * ((c - n / 2f) * 0.52f + (row % 2) * 0.26f);
                    blocks.Add(new Transform3D(new Basis(Vector3.Up, -yaw + Rf(r, -0.05f, 0.05f)) * Basis.FromScale(new Vector3(0.5f, 0.38f, 0.42f)), p));
                }
        }
        Wall(5.4f, 3.45f, -0.6f, 4, 3); Wall(-5.2f, 3.3f, 0.5f, 3, 2); Wall(5.55f, -3.1f, 0.7f, 3, 3); Wall(-1.8f, -4.35f, 0.05f, 4, 2); Wall(2.4f, 4.2f, 0.1f, 3, 2);
        W3Many(grp, new BoxMesh(), plain, blocks);
        {   // a broken arch on the right
            float y0 = Bowl(SAt(5.75f, 0.6f)) - 0.1f;
            var arch = new NK();
            var pts = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float t = i / 20f; pts.Add(new Vector3(5.75f, y0 + MathF.Sin(t * MathF.PI) * 1.6f, -0.3f + t * 2.2f)); }
            NTube(arch, pts, t => 0.2f, 8);
            DAdd(grp, arch.Bark.Commit(), plain);
        }
        // the gate on the platform's end
        var n = new Vector3(0.85f, 0.3f, 0.43f).Normalized();
        var up = (Vector3.Up - n * n.Y).Normalized(); var side = n.Cross(up).Normalized();
        var gc = new Vector3(-4.75f, 1.15f, -1.05f);
        var gb = new Basis(side, n, side.Cross(n));
        for (int k = 0; k < 18; k++)   // the voussoirs, joints between, a keystone at the crown
        {
            float th = k * Mathf.Tau / 18; var d = up * MathF.Cos(th) + side * MathF.Sin(th); var tg = -up * MathF.Sin(th) + side * MathF.Cos(th);
            bool key = k == 0;
            DAdd(grp, new BoxMesh { Size = new Vector3(0.3f, key ? 0.42f : 0.32f, key ? 0.34f : 0.28f) }, stone).Transform = new Transform3D(new Basis(tg, d, tg.Cross(d)), gc + d * (key ? 0.92f : 0.88f));
        }
        DAdd(grp, new TorusMesh { InnerRadius = 0.7f, OuterRadius = 0.75f, Rings = 64, RingSegments = 6 }, W3M(Hx("#c89a40"), 0.3f, 0.8f, Hx("#5a3a10"), 0.6f)).Transform = new Transform3D(gb, gc);
        DAdd(grp, new CylinderMesh { TopRadius = 0.72f, BottomRadius = 0.72f, Height = 0.01f, RadialSegments = 48 }, Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, shadows_disabled;\n" + W3Noise + @"
varying vec3 lp; void vertex() { lp = VERTEX; }
void fragment() {
  float rr = length(lp.xz) / 0.72; float a = atan(lp.z, lp.x);
  float sw = a * 2.0 + log(rr + 0.05) * 4.5 + TIME * 2.2;
  float arm = 0.5 + 0.5 * sin(sw + w3fbm(lp.xz * 6.0) * 3.0);
  vec3 c = mix(vec3(0.4, 0.14, 0.9), vec3(1.0, 0.75, 0.22), smoothstep(0.4, 0.9, 0.5 + 0.5 * sin(sw * 0.5 + 1.0)));
  c *= (0.3 + 1.1 * arm) * (0.75 + 0.5 * w3fbm(vec2(sw * 4.0, rr * 8.0)));
  c = mix(vec3(0.02, 0.0, 0.05), c, smoothstep(0.05, 0.5, rr));
  ALBEDO = c;
}"), false).Transform = new Transform3D(gb, gc - n * 0.02f);
        var bottom = gc - up * 1.05f; float yaw = MathF.Atan2(-side.Z, side.X);
        foreach (var (w, d, y) in new[] { (2.3f, 1.3f, 0.07f), (1.9f, 1.0f, 0.2f), (1.5f, 0.72f, 0.32f) })   // the stepped plinth
            DAdd(grp, new BoxMesh { Size = new Vector3(w, 0.13f, d) }, stone).Transform = new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(bottom.X, y, bottom.Z));
        foreach (int sd in new[] { -1, 1 })   // the pylons: a base, a tapering shaft, a capital, a lantern stone
        {
            var p = new Vector3(gc.X, 0, gc.Z) + new Vector3(side.X, 0, side.Z).Normalized() * 1.35f * sd;
            DAdd(grp, new BoxMesh { Size = new Vector3(0.46f, 0.2f, 0.46f) }, stone).Transform = new Transform3D(new Basis(Vector3.Up, yaw), p + Vector3.Up * 0.1f);
            DAdd(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.18f, Height = 1.5f, RadialSegments = 4 }, stone).Transform = new Transform3D(new Basis(Vector3.Up, yaw + Mathf.Pi / 4), p + Vector3.Up * 0.95f);
            DAdd(grp, new BoxMesh { Size = new Vector3(0.3f, 0.1f, 0.3f) }, stone).Transform = new Transform3D(new Basis(Vector3.Up, yaw), p + Vector3.Up * 1.75f);
            DAdd(grp, MCrystalMesh(), Shade(MCrystalShader, ("tint", Hx("#b070ff")), ("tint_amt", 0.6f), ("glow", 1.4f)), false).Transform = new Transform3D(Basis.FromScale(new Vector3(0.14f, 0.3f, 0.14f)), p + Vector3.Up * 1.8f);
        }
        DLight(gc + n * 0.6f, Hx("#b070ff"), 2.4f, 4.5f, true);
        W3Particles(2, new Color(0.85f, 0.65f, 1f, 0.7f), 60, 3f, 0.6f, 0.03f, LG + 0.3f, LG + 2f, 0, null, new Vector2(gc.X + 0.2f, gc.Z), new Vector2(0.8f, 0.8f));
        // the platform's kerb: carved stones round its edge
        var kerb = new List<Transform3D>();
        for (int i = 0; i < 120; i++) { float a = -Mathf.Pi + Mathf.Tau * i / 120; var q = Rim(a) * 0.985f; var q2 = Rim(a + Mathf.Tau / 120) * 0.985f; var t = q2 - q; kerb.Add(new Transform3D(new Basis(Vector3.Up, -MathF.Atan2(t.Y, t.X)) * Basis.FromScale(new Vector3(t.Length() * 0.92f, 0.12f, 0.2f)), new Vector3(q.X, 0.04f, q.Y))); }
        W3Many(grp, new BoxMesh(), plain, kerb);
        CLand(32, "#2e2a38", 32, "#332e3e", ell, 14, "#26222e", false, 0.6f, green);
    }

    // ---------------------------------------------------------------- The Seal of Orichalcos

    /// The seal: the table on the black basalt floor of a drowned Atlantean court, green veins burning in its joints;
    /// round the table the Seal of Orichalcos blazes, its double ring and runes and the six-pointed star, a wall of
    /// green light rising from the ring; obelisks of Orichalcos stone at the star's points; on your left the temple
    /// tower of Atlantis in tiers of black stone, the green Orichalcos crystal burning on its crown; green fire in
    /// braziers, broken columns, sparks drifting up, a low green mist.
    void COrichalcos(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var green = new Color(0.25f, 1f, 0.45f);
        const float SX = 5.3f, SZ = 4.0f;
        var tc = new Vector3(-5.0f, 0, -0.8f); float at = MathF.Atan2(tc.Z / SZ, tc.X / SX);
        // the seal
        MGlow(LG + 0.012f, @"
uniform vec2 rad = vec2(5.0, 3.75);
void fragment() {
  vec2 q = wp.xz / rad; float rr = length(q); float a = atan(q.y, q.x);
  float px = 1.0 / min(rad.x, rad.y);
  float ring1 = smoothstep(0.016, 0.0, abs(rr - 1.0)), ring2 = smoothstep(0.012, 0.0, abs(rr - 0.88));
  float band = step(0.885, rr) * step(rr, 0.995);
  float ca = a / 6.2832 * 40.0; float cell = floor(ca);
  float glyph = band * smoothstep(0.07, 0.0, mrune(vec2(fract(ca), (rr - 0.885) / 0.11), cell + 3.0));
  float st = 9.0;
  for (int t = 0; t < 2; t++) for (int i = 0; i < 3; i++) {
    float a0 = 1.5708 + float(t) * 1.0472 + float(i) * 2.0944, a1 = a0 + 2.0944;
    st = min(st, mseg(q, vec2(cos(a0), sin(a0)) * 0.88, vec2(cos(a1), sin(a1)) * 0.88));
  }
  float star = smoothstep(0.012, 0.0, st);
  float flick = 0.7 + 0.3 * w3n(vec2(a * 30.0, TIME * 4.0));
  float halo = smoothstep(0.08, 0.0, abs(rr - 1.0)) * 0.25 + smoothstep(0.05, 0.0, st) * 0.15;
  ALBEDO = vec3(0.25, 1.0, 0.5) * ((ring1 + ring2 * 0.8 + glyph + star) * flick * 1.3 + halo * (0.7 + 0.3 * sin(TIME * 1.7)));
}", ("rad", new Vector2(SX, SZ)));
        // the wall of light rising from the ring (low in front so it never crosses the cards)
        var wall = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void fragment() {
  float streak = w3n(vec2(UV.x * 220.0, TIME * 0.5 - UV.y * 2.0)) * 0.6 + w3n(vec2(UV.x * 60.0, -TIME * 0.8 + UV.y * 3.0)) * 0.4;
  float fall = smoothstep(1.0, 0.0, UV.y) * smoothstep(0.0, 0.03, UV.y);
  ALBEDO = vec3(0.25, 1.0, 0.5) * (0.25 + 0.75 * streak * streak) * fall * fall * 0.6 * (0.8 + 0.2 * sin(TIME * 2.0 + UV.x * 30.0));
}");
        DAdd(grp, XSheet((u, v) => { float a = at + 0.38f + u * (Mathf.Tau - 0.76f); float s = MathF.Sin(a); return new Vector3(MathF.Cos(a) * SX, v * (s > 0 ? 1.3f - 0.9f * s : 1.3f), s * SZ); }, 160, 8), wall, false);
        // obelisks at the star's points
        var orich = Shade(MOrichShader);
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Pi / 2 + i * Mathf.Pi / 3; var p = new Vector3(MathF.Cos(a) * SX * 1.07f, 0, MathF.Sin(a) * SZ * 1.07f);
            if (AD(a, at) < 0.45f) continue;   // the tower stands at this point
            float h = MathF.Sin(a) > 0.5f ? 0.55f : MathF.Sin(a) > -0.5f ? 1.25f : 1.5f;
            DAdd(grp, new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.2f, Height = h, RadialSegments = 4 }, orich).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), p + Vector3.Up * h / 2);
            DAdd(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.135f, Height = 0.2f, RadialSegments = 4 }, orich).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), p + Vector3.Up * (h + 0.1f));
            DAdd(grp, new BoxMesh { Size = new Vector3(0.5f, 0.12f, 0.5f) }, orich).Position = p + Vector3.Up * 0.06f;
        }
        // the temple tower of Atlantis
        var blk = Shade(MRuneStoneShader, ("base", Hx("#2a2e30")), ("rune_col", Hx("#40ff70")), ("rune_amt", 0.8f), ("scale", 1.3f));
        DAdd(grp, new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.15f, Height = 0.3f, RadialSegments = 8 }, blk).Position = tc + Vector3.Up * 0.15f;
        float y = 0.3f;
        foreach (var (rad, h) in new[] { (0.85f, 0.95f), (0.64f, 0.8f), (0.45f, 0.7f) })
        {
            DAdd(grp, new CylinderMesh { TopRadius = rad * 0.92f, BottomRadius = rad, Height = h, RadialSegments = 8 }, blk).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 8), tc + Vector3.Up * (y + h / 2));
            DAdd(grp, new CylinderMesh { TopRadius = rad * 0.95f, BottomRadius = rad * 1.02f, Height = 0.07f, RadialSegments = 8 }, orich).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 8), tc + Vector3.Up * (y + h + 0.035f));
            for (int i = 0; i < 8; i++) { float a = i * Mathf.Pi / 4; DAdd(grp, new BoxMesh { Size = new Vector3(0.12f, h * 0.9f, 0.16f) }, blk).Transform = new Transform3D(new Basis(Vector3.Up, -a), tc + new Vector3(MathF.Cos(a) * rad * 0.98f, y + h * 0.45f, MathF.Sin(a) * rad * 0.98f)); }
            y += h + 0.07f;
        }
        var crown = new List<Transform3D> { new(Basis.FromScale(new Vector3(0.3f, 0.95f, 0.3f)), tc + Vector3.Up * (y - 0.05f)) };
        for (int i = 0; i < 5; i++) { float a = i * 1.26f; crown.Add(new Transform3D(new Basis(new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)), 0.45f) * Basis.FromScale(new Vector3(0.14f, 0.42f, 0.14f)), tc + new Vector3(MathF.Cos(a) * 0.12f, y - 0.05f, MathF.Sin(a) * 0.12f))); }
        W3Many(grp, MCrystalMesh(), Shade(MCrystalShader, ("tint", Hx("#40ff78")), ("tint_amt", 0.85f), ("glow", 1.6f)), crown, false);
        DLight(tc + Vector3.Up * (y + 0.5f), green, 2.6f, 5f, true);
        // braziers of green fire, broken columns, the court's edge
        foreach (var (x, z) in new[] { (5.6f, -2.2f), (5.7f, 2.0f), (-1.8f, -4.5f), (2.2f, -4.6f), (-5.6f, 2.2f) })
        {
            DAdd(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.1f, Height = 0.12f, RadialSegments = 10 }, orich).Position = new Vector3(x, 0.5f, z);
            DAdd(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.12f, Height = 0.44f, RadialSegments = 8 }, blk).Position = new Vector3(x, 0.22f, z);
            DFire(new Vector3(x, 0.62f, z), 0.32f, new Color(0.2f, 1f, 0.4f));
            DLight(new Vector3(x, 0.8f, z), green, 0.7f, 2f, true);
        }
        var k = new NK();
        var cols = new List<Transform3D>();
        foreach (var (x, z, h) in new[] { (6.1f, -0.2f, 1.1f), (4.6f, -4.3f, 0.7f), (-3.6f, -4.4f, 1.2f), (0.2f, -4.7f, 0.5f), (4.2f, 4.2f, 0.35f), (-4.0f, 4.2f, 0.3f), (-6.1f, 0.2f, 0.9f) })
        {
            cols.Add(new Transform3D(Basis.FromScale(new Vector3(0.36f, h, 0.36f)), new Vector3(x, h / 2, z)));
            k.Rock.Add(new Transform3D(new Basis(Vector3.Up, x) * Basis.FromScale(new Vector3(0.4f, 0.22f, 0.32f)), new Vector3(x + 0.35f, 0.06f, z + 0.2f)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.5f, Height = 1, RadialSegments = 14 }, blk, cols);
        NEdge(k, ell, r, 120, 1f, 0f, 0f, 0f, 0.1f);
        NCommit(k, grp, "#555", "#555", rock: "#2a2e30", moss: "#1e3a24");
        W3Particles(0, new Color(0.35f, 1f, 0.55f, 0.7f), 90, 5f, 0.4f, 0.03f, LG, LG + 0.3f, 0, null, Vector2.Zero, new Vector2(6.5f, 4.8f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        DMist(LG + 0.08f, new Color(0.12f, 0.35f, 0.2f), 0.3f, 0.45f, 1.0f);
        CLand(33, "#24282a", 33, "#2a2e30", ell, 14, "#26292b", true, 0.35f, green);
    }

    // ---------------------------------------------------------------- Luminous Spark

    /// Luminous Spark: the table on a court of white-hot stone, every surface blazing; red and black lines of light race
    /// across it and across the land around, as if the whole place were moving at speed; on your left a white obelisk
    /// holds the blazing star that throws the light; black shards jut from the ground, leaning away from it; streaks fly past.
    void CLuminousSpark(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new NK();
        // the light's source: an obelisk with the blazing star
        var src = new Vector3(-4.85f, 0, -1.1f);
        var white = Shade(MRuneStoneShader, ("base", Hx("#e8e4dc")), ("rune_amt", 0f), ("scale", 1.8f));
        DAdd(grp, new BoxMesh { Size = new Vector3(0.6f, 0.18f, 0.6f) }, white).Position = src + Vector3.Up * 0.09f;
        DAdd(grp, new BoxMesh { Size = new Vector3(0.9f, 0.14f, 0.9f) }, white).Position = src + Vector3.Up * 0.02f;
        DAdd(grp, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.2f, Height = 1.5f, RadialSegments = 4 }, white).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), src + Vector3.Up * 0.93f);
        var star = new List<Transform3D> { new(Basis.FromScale(new Vector3(0.22f, 0.5f, 0.22f)), src + Vector3.Up * 1.66f) };
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; star.Add(new Transform3D(new Basis(new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)), 1.2f) * Basis.FromScale(new Vector3(0.1f, 0.32f, 0.1f)), src + Vector3.Up * 1.8f)); }
        W3Many(grp, MCrystalMesh(), Shade(MCrystalShader, ("tint", Hx("#fff8f0")), ("tint_amt", 0.85f), ("glow", 3.5f)), star, false);
        DAdd(grp, new QuadMesh { Size = new Vector2(2.2f, 2.2f) }, Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }
void fragment() {
  vec2 q = UV * 2.0 - 1.0; float rr = length(q); float a = atan(q.y, q.x);
  float rays = pow(0.5 + 0.5 * sin(a * 12.0 + TIME * 0.8), 6.0) * 0.6 + pow(0.5 + 0.5 * sin(a * 7.0 - TIME * 0.5), 8.0) * 0.4;
  ALBEDO = vec3(1.0, 0.97, 0.92) * (smoothstep(0.35, 0.0, rr) * 1.2 + rays * smoothstep(1.0, 0.1, rr) * 0.5);
}"), false).Position = src + Vector3.Up * 1.85f;
        DLight(src + Vector3.Up * 1.8f, Hx("#fff4e8"), 3f, 7f, true);
        // black shards leaning away from the light
        var shards = new List<Transform3D>();
        var away = new Vector3(1, 0, 0.15f).Normalized();
        for (int i = 0, tries = 0; i < 22 && tries < 2000; tries++)
        {
            float x = Rf(r, -6.2f, 6.2f), z = Rf(r, -4.7f, 4.5f);
            if (SEd(x, z, ell.X + 0.25f, ell.Y + 0.25f) < 1 || new Vector2(x - src.X, z - src.Z).Length() < 1.0f) continue;
            float h = Rf(r, 0.3f, 0.9f) * (z > 3.2f ? 0.45f : 1);
            int n = 2 + r.Next(4);
            for (int c = 0; c < n; c++)
            {
                var lean = (away + new Vector3(Rf(r, -0.4f, 0.4f), 0, Rf(r, -0.4f, 0.4f))).Normalized();
                shards.Add(new Transform3D(new Basis(new Vector3(lean.Z, 0, -lean.X).Normalized(), Rf(r, 0.3f, 0.8f)) * new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.14f, h * Rf(r, 0.5f, 1.1f), 0.14f)), new Vector3(x + Rf(r, -0.15f, 0.15f), -0.05f, z + Rf(r, -0.15f, 0.15f))));
            }
            i++;
        }
        W3Many(grp, MCrystalMesh(), W3M(Hx("#0c0a0e"), 0.08f, 0.4f), shards);
        NEdge(k, ell, r, 120, 1f, 0f, 0f, 0f, 0.1f);
        NCommit(k, grp, "#555", "#555", rock: "#1a1618", moss: "#2a1a1a");
        // streaks flying past, behind and in front of the table, never across it
        foreach (var (z0, z1) in new[] { (-4.6f, -3.6f), (3.4f, 4.4f) })
            foreach (var col in new[] { new Color(1f, 1f, 1f, 0.8f), new Color(1f, 0.15f, 0.1f, 0.8f) })
            {
                W3Particles(1, col, 22, 0.55f, 15f, 0.022f, LG + 0.1f, LG + 0.9f, 28f, new Vector3(1, 0, 0.12f), new Vector2(-4f, (z0 + z1) / 2), new Vector2(4f, (z1 - z0) / 2));
                w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-14, -5, -8), new Vector3(28, 10, 16));
            }
        CLand(35, "#dcd6ce", 35, "#e4ded6", ell, 14, "#c4beb6", true, 0.55f, Colors.White);
    }

    void MysticRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "733  Neo Space · built", new (string, Func<Task>)[] { ("A · a small moon in deep space: craters, a rainbow nebula below, an iridescent crystal spire on your left, aurora", () => CityShow("Neo Space", CNeoSpace, "space")) });
        add(G, "734  Mystic Plasma Zone · built", new (string, Func<Task>)[] { ("A · a dark moor in a plasma storm: a violet funnel touching down on your left, arcs between pointed stones", () => CityShow("Mystic Plasma Zone", CPlasmaZone, "plasma")) });
        add(G, "735  Fusion Gate · built", new (string, Func<Task>)[] { ("A · a rune-stone platform in the eye of a violet-gold vortex: tablets swept inward, ruins on the rim, the arched gate on your left", () => CityShow("Fusion Gate", CFusionGate, "gate")) });
        add(G, "736  The Seal of Orichalcos · built", new (string, Func<Task>)[] { ("A · Atlantean basalt court: the seal blazing round the table, obelisks, the temple tower on your left", () => CityShow("The Seal of Orichalcos", COrichalcos, "seal")) });
        add(G, "737  Luminous Spark · built", new (string, Func<Task>)[] { ("A · a white-hot court, red and black light racing across it from the blazing star on its obelisk on your left", () => CityShow("Luminous Spark", CLuminousSpark, "spark")) });
    }
}
