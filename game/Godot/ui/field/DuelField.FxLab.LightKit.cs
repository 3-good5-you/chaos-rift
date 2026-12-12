using Godot;

namespace PoC.Game.UI;

/// LIGHT & SKY worlds (2026-11-27, lab rows 708+), built after the locked paintings in assets/fieldart:
/// islands above a sea of cloud, gold and marble. Shared pieces: an island (its ground and its rock cliffs going down
/// into the clouds, so nothing floats), cloud puffs, gold parts, a balustrade.
public partial class DuelField
{
    /// Gold and cloud props the city kit has no list for.
    sealed class LX
    {
        public readonly List<Transform3D> Gold = new(), GoldCyl = new(), GoldBall = new(), GoldDome = new(), GoldCone = new(), Flame = new(), Puff = new(), Rose = new(), Skin = new(), White = new(), Hair = new(), GoldRing = new(), Petal = new(), Bud = new(), RoseLeaf = new(), Cloth = new(), Iron = new(), Feather = new();
        public readonly List<(Transform3D, Color)> Tinted = new();
        public Color PuffLit = new(1.0f, 0.97f, 0.9f), PuffShade = new(0.56f, 0.58f, 0.72f);
    }

    const string LPuffShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform vec3 lit : source_color = vec3(1.0, 0.97, 0.9);
uniform vec3 shade : source_color = vec3(0.56, 0.58, 0.72);
uniform vec3 deep : source_color = vec3(0.62, 0.6, 0.72);
varying vec3 wn;
varying float wy;
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wy = w.y;
  float n = w3fbm(w.xz * 1.4 + w.y * 1.1) * 0.7 + w3n(w.xy * 5.0 + w.z * 3.0) * 0.3;
  VERTEX += NORMAL * (n - 0.45) * 0.55;
  wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
void fragment() {
  float u = clamp(wn.y * 0.5 + 0.5, 0.0, 1.0);
  vec3 c = mix(shade, lit, smoothstep(0.35, 0.85, u)) * (0.92 + 0.1 * w3n(wn.xz * 6.0));
  c = mix(c, deep, smoothstep(-1.4, -2.8, wy) * 0.55);   // the lower heaps lie in the haze
  ALBEDO = c; ROUGHNESS = 1.0; SPECULAR = 0.0; BACKLIGHT = vec3(0.35);
}";

    /// Rock cliffs: layered strata, cracks, a grassy lip, lost in haze as they go down.
    const string LCliffShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 rock : source_color;
uniform vec3 grass : source_color;
uniform vec3 haze : source_color;
uniform float top_y;
uniform float depth;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float t = clamp((top_y - wp.y) / depth, 0.0, 1.0);
  float ang = atan(wp.z, wp.x);
  float warp = w3fbm(vec2(ang * 3.0, wp.y * 0.6)) * 0.35;
  float strata = w3fbm(vec2(wp.y * 7.0 + warp * 6.0, ang * 0.7));
  vec3 c = rock * (0.68 + 0.5 * strata) * (0.85 + 0.25 * w3n(vec2(ang * 90.0, wp.y * 40.0)));
  float bed = abs(fract(wp.y * 4.5 + warp * 2.0) - 0.5);
  c *= mix(0.6, 1.0, smoothstep(0.0, 0.05, bed));
  float crack = smoothstep(0.035, 0.0, abs(w3n(vec2(ang * 30.0, wp.y * 2.0)) - 0.5));
  c *= 1.0 - crack * 0.5;
  c = mix(c, grass * (0.7 + 0.4 * w3n(vec2(ang * 200.0, wp.y * 60.0))), smoothstep(0.12, 0.0, top_y - wp.y + (w3n(vec2(ang * 50.0, 1.0)) - 0.5) * 0.12) * 0.85);
  c = mix(c, haze, smoothstep(0.3, 0.95, t) * 0.8);
  ALBEDO = c; ROUGHNESS = 0.92; SPECULAR = 0.2;
}";

    /// An island's rim at angle a: a rounded square, `l`/`rt` wide to the left/right, `bk`/`fr` deep behind/in front,
    /// its edge ragged.
    static Vector2 LRim(float a, float l, float rt, float bk, float fr, float seed)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        var q = SE(a, c < 0 ? l : rt, s > 0 ? fr : bk);
        return q * (1 + (W3Fbm(c * 2.2f + seed, s * 2.2f) - 0.5f) * 0.14f + (W3N(c * 9 + seed, s * 9) - 0.5f) * 0.05f);
    }

    /// How far (x, z) lies inside the rim (negative: outside), along its direction from the centre.
    static Func<float, float, float> LInside(Func<float, Vector2> rim)
    {
        const int M = 720; var rad = new float[M];
        for (int i = 0; i < M * 4; i++) { var q = rim(-Mathf.Pi + Mathf.Tau * i / (M * 4)); int b = (int)((MathF.Atan2(q.Y, q.X) + Mathf.Pi) / Mathf.Tau * M) % M; rad[b] = MathF.Max(rad[b], q.Length()); }
        for (int i = 0; i < M; i++) if (rad[i] == 0) rad[i] = rad[(i + M - 1) % M];
        return (x, z) => rad[(int)((MathF.Atan2(z, x) + Mathf.Pi) / Mathf.Tau * M) % M] - new Vector2(x, z).Length();
    }

    /// The island: its grass top (to the rim) and its cliffs, faceted rock going `depth` down into the clouds.
    void LIsle(Func<float, Vector2> rim, float depth, string grass, string rock, string haze, int topMode = 3, float glow = 0, Color? glowCol = null)
    {
        const int N = 220, B = 10;
        var P = new Vector3[N + 1, B + 1];
        for (int i = 0; i < N; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * i / N, c = MathF.Cos(a), s = MathF.Sin(a);
            var q = rim(a);
            for (int b = 0; b <= B; b++)
            {
                float t = b / (float)B;
                float f = b == 0 ? 1 : 1 - 0.12f * t + (W3Fbm(c * 4 + b * 0.9f, s * 4 + b * 1.7f) - 0.5f) * 0.18f + (b == 1 ? 0.02f : 0);
                P[i, b] = new Vector3(q.X * f, LG - depth * MathF.Pow(t, 1.3f) - (b == 0 ? 0 : 0.03f), q.Y * f);
            }
        }
        for (int b = 0; b <= B; b++) P[N, b] = P[0, b];
        var top = new CMesh(); var cl = new CMesh();
        var ctr = new Vector3(0, LG, 0);
        for (int i = 0; i < N; i++)
        {
            top.Tri(ctr, P[i, 0], P[i + 1, 0], Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector3.Up);
            for (int b = 0; b < B; b++)
            {
                var mid = (P[i, b] + P[i + 1, b + 1]) / 2;
                cl.Face(P[i, b], P[i + 1, b], P[i + 1, b + 1], P[i, b + 1], Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, new Vector3(mid.X, 0.15f, mid.Z));
            }
        }
        Tmp(new MeshInstance3D { Mesh = top.St.Commit(), MaterialOverride = Shade(CStreetShader, ("mode", topMode), ("stone", Hx(grass)), ("wet_amt", -1f), ("grid_glow", glow), ("glow_col", glowCol ?? new Color(1, 0.3f, 0.1f))) }, world);
        Tmp(new MeshInstance3D { Mesh = cl.St.Commit(), MaterialOverride = Shade(LCliffShader, ("rock", Hx(rock)), ("grass", Hx(grass)), ("haze", Hx(haze)), ("top_y", LG), ("depth", depth)) }, world);
    }

    void LCommit(LX x, Node3D grp)
    {
        var gold = W3M(Hx("#e2bc68"), 0.28f, 0.55f, Hx("#3a2808"), 1f);
        var box = new BoxMesh { Size = Vector3.One };
        if (x.Gold.Count > 0) W3Many(grp, box, gold, x.Gold);
        if (x.GoldCyl.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 24, Rings = 1 }, gold, x.GoldCyl);
        if (x.GoldBall.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 10 }, gold, x.GoldBall);
        if (x.GoldDome.Count > 0) W3Many(grp, new SphereMesh { Radius = 1, Height = 1, IsHemisphere = true, RadialSegments = 32, Rings = 12 }, gold, x.GoldDome);
        if (x.GoldCone.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 20, Rings = 1 }, gold, x.GoldCone);
        if (x.Flame.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 10, Rings = 2 }, W3M(Hx("#ffb040"), 0.5f, 0, Hx("#ff9a30"), 4f), x.Flame, false);
        var ball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 10 };
        if (x.GoldRing.Count > 0) W3Many(grp, new TorusMesh { InnerRadius = 0.4f, OuterRadius = 0.5f, Rings = 24, RingSegments = 8 }, W3M(Hx("#ffd878"), 0.3f, 0.5f, Hx("#ffcc60"), 1.5f), x.GoldRing, false);
        if (x.Petal.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 6, IsHemisphere = true }, Shade(LPetalShader, ("col", Hx("#c41a2c"))), x.Petal);
        if (x.Bud.Count > 0) W3Many(grp, ball, Shade(LPetalShader, ("col", Hx("#7a0814"))), x.Bud);
        if (x.RoseLeaf.Count > 0) W3Many(grp, ball, Shade(CLeafShader, ("leaf", Hx("#2c5428")), ("flowers", 0f)), x.RoseLeaf);
        if (x.Cloth.Count > 0) W3Many(grp, box, W3M(Hx("#f4efe4"), 0.85f), x.Cloth);
        if (x.Iron.Count > 0) W3Many(grp, box, W3M(Hx("#1c1712"), 0.5f, 0.3f), x.Iron);
        if (x.Feather.Count > 0) W3Many(grp, ball, Shade(LFeatherShader), x.Feather);
        foreach (var g in x.Tinted.GroupBy(f => f.Item2)) W3Many(grp, box, W3M(g.Key, 0.6f, 0.05f), g.Select(f => f.Item1).ToList());
        if (x.Rose.Count > 0) W3Many(grp, ball, Shade(CLeafShader, ("leaf", Hx("#2e5a2c")), ("flowers", 2f)), x.Rose);
        if (x.Skin.Count > 0) W3Many(grp, ball, W3M(Hx("#e8b898"), 0.6f), x.Skin);
        if (x.White.Count > 0) W3Many(grp, ball, W3M(Hx("#fbf8f2"), 0.7f), x.White);
        if (x.Hair.Count > 0) W3Many(grp, ball, Shade(LCurlShader), x.Hair);
        if (x.Puff.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 32, Rings = 16 }, Shade(LPuffShader, ("lit", x.PuffLit), ("shade", x.PuffShade), ("deep", x.PuffShade.Lerp(new Color(0.55f, 0.6f, 0.78f), 0.5f))), x.Puff, false);
    }

    /// A rose petal (a cupped half-sphere): deep at its heart, lighter and velvety toward its rolled edge.
    const string LPetalShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color;
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float edge = smoothstep(0.0, 0.5, lp.y);
  vec3 c = col * mix(0.45, 1.25, edge) * (0.9 + 0.15 * w3n(lp.xz * 40.0));
  ALBEDO = c; ROUGHNESS = 0.65; SPECULAR = 0.3; BACKLIGHT = col * 0.4;
}";

    /// Curls: golden-brown hair with a sheen running round each curl.
    const string LCurlShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float sw = 0.5 + 0.5 * sin(atan(lp.z, lp.x) * 3.0 + lp.y * 30.0);
  ALBEDO = vec3(0.62, 0.4, 0.18) * (0.6 + 0.6 * sw); ROUGHNESS = 0.45; SPECULAR = 0.5;
}";

    /// A feather: a pale vane with a quill down its middle and fine barbs.
    const string LFeatherShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float quill = smoothstep(0.03, 0.0, abs(lp.x));
  float barbs = 0.9 + 0.1 * sin((lp.y - abs(lp.x) * 0.8) * 160.0);
  vec3 c = vec3(0.98, 0.96, 0.92) * barbs * mix(1.0, 0.86, quill) * (0.85 + 0.15 * smoothstep(-0.5, 0.5, lp.y));
  ALBEDO = c; ROUGHNESS = 0.8; BACKLIGHT = vec3(0.3);
}";

    /// A rose bush at p: a mound of leaf clumps, open roses (rings of cupped petals round a bud) set into its surface.
    static void LRoseBush(LX x, Random r, Vector3 p, float s, int blooms)
    {
        for (int i = 0; i < 5; i++) { float cr = Rf(r, 0.07f, 0.11f) * s; x.RoseLeaf.Add(CBox(p + new Vector3(Rf(r, -0.09f, 0.09f) * s, cr * 0.7f, Rf(r, -0.09f, 0.09f) * s), new Vector3(cr * 2, cr * 1.5f, cr * 2))); }
        for (int b = 0; b < blooms; b++)
        {
            float a = Rf(r, 0, Mathf.Tau), el = Rf(r, 0.35f, 1.3f);
            var n = new Vector3(MathF.Cos(a) * MathF.Cos(el), MathF.Sin(el), MathF.Sin(a) * MathF.Cos(el));
            var c = p + new Vector3(0, 0.1f * s, 0) + n * 0.11f * s;
            LRose(x, r, c, n, Rf(r, 0.04f, 0.055f) * s);
        }
    }

    /// One open rose at c facing n, radius rr: five outer petals, three inner, a tight bud.
    static void LRose(LX x, Random r, Vector3 c, Vector3 n, float rr)
    {
        var up = n.Normalized(); var side = up.Cross(MathF.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var fwd = side.Cross(up);
        var frame = new Basis(side, up, fwd);
        float spin = Rf(r, 0, Mathf.Tau);
        for (int ring = 0; ring < 2; ring++)
        {
            int np = ring == 0 ? 5 : 4; float rad = ring == 0 ? 0.5f : 0.25f, tilt = ring == 0 ? 0.55f : 0.18f, sz = ring == 0 ? 0.75f : 0.55f;
            for (int i = 0; i < np; i++)
            {
                float a = spin + i * Mathf.Tau / np + ring * 0.6f;
                var dir = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                var pb = frame * new Basis(Vector3.Up, Mathf.Pi / 2 - a) * new Basis(Vector3.Right, tilt);   // the petal's face toward the heart, leaning out: a cup
                x.Petal.Add(new Transform3D(pb * Basis.FromScale(new Vector3(sz, sz * 1.1f, sz * 0.3f) * rr * 1.7f), c + frame * (dir * rad * rr + Vector3.Up * rr * 0.1f * ring)));
            }
        }
        x.Bud.Add(new Transform3D(frame * Basis.FromScale(new Vector3(0.5f, 0.6f, 0.5f) * rr), c + frame * Vector3.Up * rr * 0.3f));
    }

    /// A balustrade along the ring rr: a plinth, turned balusters, a top rail, square posts every `every` metres
    /// (`post` puts something on each); none where `gap`.
    static void LBalustrade(CCity k, Vector2 rr, Func<Vector2, bool> gap, float h, float every, Action<Vector3>? post)
    {
        float acc = 0, accP = every; var prev = SE(-Mathf.Pi, rr.X, rr.Y); Vector2? start = null;
        void Rail(Vector2 a, Vector2 b)
        {
            var d = b - a; float yaw = MathF.Atan2(-d.Y, d.X), L = d.Length() + 0.01f; var m = (a + b) / 2;
            k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(L, 0.03f, 0.065f)), new(m.X, h - 0.015f, m.Y)));
            k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(L, 0.035f, 0.075f)), new(m.X, 0.0175f, m.Y)));
        }
        for (int s = 1; s <= 3000; s++)
        {
            float a = -Mathf.Pi + Mathf.Tau * s / 3000;
            var q = SE(a, rr.X, rr.Y);
            float d = (q - prev).Length(); prev = q;
            if (gap(q)) { if (start is { } st0) Rail(st0, q); start = null; accP = every; continue; }
            start ??= q;
            if ((q - start.Value).Length() > 0.25f) { Rail(start.Value, q); start = q; }
            acc += d; accP += d;
            if (accP >= every) { accP = 0; acc = 0; k.Trim.Add(CBox(new(q.X, (h + 0.05f) / 2, q.Y), new(0.09f, h + 0.05f, 0.09f))); post?.Invoke(new Vector3(q.X, h + 0.05f, q.Y)); }
            else if (acc >= 0.06f) { acc = 0; k.TrimCyl.Add(CBox(new(q.X, h / 2, q.Y), new(0.026f, h - 0.04f, 0.026f))); k.TrimCyl.Add(CBox(new(q.X, h * 0.4f, q.Y), new(0.04f, 0.05f, 0.04f))); }
        }
        if (start is { } st1) Rail(st1, prev);
    }

    /// A round temple (tholos): stepped base, a ring of columns, entablature, gold dome and lantern.
    static void LTholos(CCity k, LX x, Vector3 c, float rad, float h)
    {
        k.TrimCyl.Add(CBox(c + Vector3.Up * 0.03f, new(2 * rad + 0.24f, 0.06f, 2 * rad + 0.24f)));
        k.TrimCyl.Add(CBox(c + Vector3.Up * 0.09f, new(2 * rad + 0.12f, 0.06f, 2 * rad + 0.12f)));
        for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; CColumn(k, c + new Vector3(MathF.Cos(a) * rad, 0.12f, MathF.Sin(a) * rad), h, 0.042f, false); }
        float top = 0.12f + 0.13f + h + 0.135f;
        k.TrimCyl.Add(CBox(c + Vector3.Up * (top + 0.05f), new(2 * rad + 0.14f, 0.1f, 2 * rad + 0.14f)));
        k.TrimCyl.Add(CBox(c + Vector3.Up * (top + 0.12f), new(2 * rad + 0.2f, 0.04f, 2 * rad + 0.2f)));
        x.GoldDome.Add(new Transform3D(Basis.FromScale(new Vector3(rad + 0.05f, rad * 0.85f, rad + 0.05f)), c + Vector3.Up * (top + 0.14f)));
        float dt = top + 0.14f + rad * 0.85f;
        x.GoldCyl.Add(CBox(c + Vector3.Up * (dt + 0.05f), new(0.1f, 0.1f, 0.1f)));
        x.GoldCone.Add(CBox(c + Vector3.Up * (dt + 0.16f), new(0.1f, 0.14f, 0.1f)));
        x.GoldBall.Add(CBox(c + Vector3.Up * (dt + 0.25f), Vector3.One * 0.04f));
    }

    /// A gold winged figure on a plinth at p (the temple's crowning statue), `s` its height scale.
    static void LWinged(CCity k, LX x, Vector3 p, float s, float yaw)
    {
        var b = new Basis(Vector3.Up, yaw);
        Vector3 At(float dx, float dy, float dz) => p + b * new Vector3(dx, dy, dz) * s;
        k.Trim.Add(new Transform3D(b * Basis.FromScale(new Vector3(0.2f, 0.1f, 0.2f) * s), At(0, 0.05f, 0)));
        x.GoldCone.Add(new Transform3D(b * Basis.FromScale(new Vector3(0.16f, 0.36f, 0.14f) * s), At(0, 0.28f, 0)));     // the robe
        x.GoldCyl.Add(new Transform3D(b * Basis.FromScale(new Vector3(0.07f, 0.14f, 0.06f) * s), At(0, 0.44f, 0)));      // the body
        x.GoldBall.Add(new Transform3D(b * Basis.FromScale(Vector3.One * 0.07f * s), At(0, 0.55f, 0)));                  // the head
        foreach (int sd in new[] { -1, 1 })
        {
            // a wing: three feathered blades, raised and swept back
            for (int f = 0; f < 3; f++)
                x.Gold.Add(new Transform3D(b * new Basis(Vector3.Forward, sd * (0.35f + f * 0.32f)) * new Basis(Vector3.Up, sd * 0.35f) * Basis.FromScale(new Vector3(0.05f, 0.34f - f * 0.07f, 0.012f) * s), At(sd * (0.08f + f * 0.03f), 0.58f - f * 0.05f, -0.04f)));
        }
        x.Gold.Add(new Transform3D(b * new Basis(Vector3.Forward, -0.25f) * Basis.FromScale(new Vector3(0.022f, 0.2f, 0.022f) * s), At(0.06f, 0.62f, 0.03f)));   // the raised arm
        x.GoldCyl.Add(new Transform3D(b * new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.07f, 0.01f, 0.07f) * s), At(0.09f, 0.73f, 0.03f)));   // the wreath
    }

    // ---------------------------------------------------------------- The Sanctuary in the Sky (the_sanctuary_in_the_sky_1)

    /// The table on the marble court of a mountain top above the clouds: a balustrade with gold fire bowls round the
    /// court, a temple on your left (peristyle, pediments, a gold winged figure on the roof), round temples with gold
    /// domes, cypresses and flowers on the grass; in front, a stair cut down the cliff into the cloud sea.
    void CSanctuary(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Day = true, LitScale = 0, TrimColor = "#ddd5c5", ColStone = Hx("#d8d0c0") };
        var x = new LX { PuffLit = new Color(1f, 0.95f, 0.86f), PuffShade = new Color(0.66f, 0.6f, 0.7f) };
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.5f, 3.3f);
        var marble = Hx("#ddd6c8");
        Vector2 Rim(float a) => LRim(a, 8.6f, 5.9f, 4.6f, 3.8f, 3);
        var RimAt = LInside(Rim);
        LIsle(Rim, 4.2f, "#8aa24c", "#b8a88c", "#e8e0d4");
        // the temple on your left, broadside to the court, a broad stair down to it
        float x0 = -7.25f, x1 = -4.95f, z0 = -3.35f, z1 = 0.35f, zc = (z0 + z1) / 2;
        for (int i = 0; i < 3; i++) { float ins = i * 0.12f; k.Trim.Add(CBox(new((x0 + x1) / 2, 0.06f + i * 0.12f, zc), new(x1 - x0 + 0.5f - ins * 2, 0.12f, z1 - z0 + 0.5f - ins * 2))); }
        for (int i = 0; i < 4; i++) k.Trim.Add(CBox(new(x1 + 0.25f + 0.65f - i * 0.16f, 0.045f + i * 0.09f, zc), new(0.18f + i * 0.0f, 0.09f + i * 0.18f, 1.7f)));
        k.Trim.Add(CBox(new(x1 + 1.15f, 0.01f, zc), new(1.0f, 0.02f, 1.7f)));   // the walk from the court
        const float sy = 0.36f, ch = 1.0f;
        var cols = new List<Vector3>();
        for (int i = 0; i < 9; i++) { float z = Mathf.Lerp(z0 + 0.12f, z1 - 0.12f, i / 8f); cols.Add(new(x1 - 0.12f, 0, z)); cols.Add(new(x0 + 0.12f, 0, z)); }
        for (int i = 1; i < 5; i++) { float xx = Mathf.Lerp(x0 + 0.12f, x1 - 0.12f, i / 5f); cols.Add(new(xx, 0, z0 + 0.12f)); cols.Add(new(xx, 0, z1 - 0.12f)); }
        foreach (var c in cols) CColumn(k, c + Vector3.Up * sy, ch, 0.075f, false);
        float et = sy + 0.13f + ch + 0.135f;
        CBlock(k.Walls, x0 + 0.5f, z0 + 0.5f, x1 - 0.5f, z1 - 0.5f, sy, et, marble, 11, 0);                      // the cella
        CBlock(k.Walls, x0 + 0.03f, z0 + 0.03f, x1 - 0.03f, z1 - 0.03f, et, et + 0.12f, marble, 12, 0);         // architrave
        CBlock(k.Walls, x0 + 0.02f, z0 + 0.02f, x1 - 0.02f, z1 - 0.02f, et + 0.12f, et + 0.26f, Hx("#e2dccd"), 13, 0);   // frieze
        for (float z = z0 + 0.1f; z < z1 - 0.05f; z += 0.16f)   // triglyphs and gold rosettes between them along both long sides
            foreach (float xx in new[] { x0, x1 })
            {
                k.Dark.Add(CBox(new(xx, et + 0.19f, z), new(0.012f, 0.11f, 0.05f)));
                x.GoldCyl.Add(new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.05f, 0.01f, 0.05f)), new(xx, et + 0.19f, z + 0.08f)));
            }
        float ct = et + 0.3f;
        k.Trim.Add(CBox(new((x0 + x1) / 2, ct - 0.02f, zc), new(x1 - x0 + 0.12f, 0.06f, z1 - z0 + 0.12f)));   // the cornice
        float ridge = ct + 0.42f, xm = (x0 + x1) / 2, ex0 = x0 - 0.06f, ex1 = x1 + 0.06f, ez0 = z0 - 0.06f, ez1 = z1 + 0.06f;
        var R = k.Roofs; R.Tint = Hx("#d8ccb8"); R.Info = new Color(5, 0, 0, 0);
        float sl = new Vector2(xm - ex0, ridge - ct).Length();
        R.Face(new(ex0, ct, ez1), new(ex0, ct, ez0), new(xm, ridge, ez0), new(xm, ridge, ez1), new(0, 0), new(z1 - z0, 0), new(z1 - z0, sl), new(0, sl), new Vector3(-1, 1, 0));
        R.Face(new(ex1, ct, ez0), new(ex1, ct, ez1), new(xm, ridge, ez1), new(xm, ridge, ez0), new(0, 0), new(z1 - z0, 0), new(z1 - z0, sl), new(0, sl), new Vector3(1, 1, 0));
        var W = k.Walls; W.Tint = Hx("#e4ddce"); W.Info = new Color(14, 0, 0, 0); W.Len = 0;
        foreach (float ez in new[] { z0 - 0.02f, z1 + 0.02f })
        {
            W.TriF(new(x0, ct, ez), new(x1, ct, ez), new(xm, ridge - 0.03f, ez), new(0, 0), new(x1 - x0, 0), new((x1 - x0) / 2, 0.4f), new Vector3(0, 0, ez - zc));
            float sd = MathF.Sign(ez - zc);
            foreach (int side in new[] { -1, 1 })   // the raking cornices
            {
                var a = new Vector3(side < 0 ? ex0 : ex1, ct + 0.02f, ez + sd * 0.03f); var b2 = new Vector3(xm, ridge + 0.02f, ez + sd * 0.03f); var d = b2 - a;
                k.Trim.Add(new Transform3D(new Basis(Vector3.Back, MathF.Atan2(d.Y, d.X)) * Basis.FromScale(new Vector3(d.Length(), 0.05f, 0.08f)), (a + b2) / 2));
            }
            x.GoldBall.Add(new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.16f, 0.03f, 0.16f)), new(xm, ct + 0.17f, ez + sd * 0.02f)));   // a gold shield in the pediment
            foreach (float xx in new[] { ex0, ex1 }) x.GoldCone.Add(CBox(new(xx, ct + 0.08f, ez), new(0.07f, 0.12f, 0.07f)));   // corner acroteria
        }
        k.Trim.Add(CBox(new(xm, ridge + 0.01f, zc), new(0.07f, 0.04f, z1 - z0 + 0.12f)));   // the ridge
        LWinged(k, x, new Vector3(xm, ridge + 0.02f, zc), 1.7f, Mathf.Pi / 2);
        foreach (float ez in new[] { ez0, ez1 }) x.GoldCone.Add(CBox(new(xm, ridge + 0.1f, ez), new(0.08f, 0.18f, 0.08f)));
        // round temples with gold domes: behind on the right, in front on the left
        LTholos(k, x, new Vector3(2.9f, 0, -3.95f), 0.4f, 0.6f);
        LTholos(k, x, new Vector3(-5.6f, 0, 2.85f), 0.48f, 0.66f);
        // the balustrade round the court, gold fire bowls on its posts
        int bowls = 0;
        LBalustrade(k, ell + Vector2.One * 0.14f, q => (q.X < 0 && q.Y > z0 + 0.6f && q.Y < z1 - 0.6f) || (MathF.Abs(q.X) < 0.6f && q.Y > 0), 0.24f, 1.25f, p =>
        {
            x.GoldCyl.Add(CBox(p + Vector3.Up * 0.03f, new(0.05f, 0.06f, 0.05f)));
            x.GoldBall.Add(CBox(p + Vector3.Up * 0.09f, new(0.15f, 0.08f, 0.15f)));
            x.Flame.Add(CBox(p + Vector3.Up * 0.17f, new(0.07f, 0.13f, 0.07f)));
            if (bowls++ % 2 == 0) k.LightsC.Add((p + Vector3.Up * 0.25f, Hx("#ffc070")));
        });
        foreach (int sd in new[] { -1, 1 })   // gold urns flanking the temple stair
        {
            var p = new Vector3(x1 + 1.2f, 0, zc + sd * 1.0f);
            k.Trim.Add(CBox(p + Vector3.Up * 0.14f, new(0.14f, 0.28f, 0.14f)));
            x.GoldBall.Add(CBox(p + Vector3.Up * 0.34f, new(0.2f, 0.14f, 0.2f)));
            x.Flame.Add(CBox(p + Vector3.Up * 0.46f, new(0.09f, 0.18f, 0.09f)));
            k.LightsC.Add((p + Vector3.Up * 0.5f, Hx("#ffc070")));
        }
        // the path to the cliff and the stair cut down it into the clouds
        float zr = Rim(Mathf.Pi / 2).Y;
        k.Trim.Add(CBox(new(0, 0.01f, (ell.Y + zr) / 2 + 0.1f), new(1.1f, 0.02f, zr - ell.Y)));
        for (int i = 0; i < 22; i++)
        {
            float top = -0.07f * (i + 1), z = zr - 0.25f + i * 0.15f;
            k.Trim.Add(CBox(new(0, top - 0.02f, z - 0.01f), new(1.02f, 0.04f, 0.17f)));   // the tread, its nosing over the riser
            CBlock(k.Walls, -0.5f, z - 0.075f, 0.5f, z + 0.075f, -3.5f, top - 0.04f, marble, 20 + i, 0);
            foreach (int sd in new[] { -1, 1 }) k.Trim.Add(CBox(new(sd * 0.55f, (top + 0.12f - 3.5f) / 2, z), new(0.1f, 3.5f + top + 0.12f, 0.15f)));
        }
        // the grass: cypresses, olive-like trees, flowering shrubs
        bool Free(float xx, float zz)
        {
            if (RimAt(xx, zz) < 0.3f) return false;
            if (SEd(xx, zz, ell.X + 0.4f, ell.Y + 0.4f) < 1) return false;
            if (xx > x0 - 0.4f && xx < x1 + 1.7f && zz > z0 - 0.4f && zz < z1 + 0.4f) return false;
            if (MathF.Abs(xx) < 0.8f && zz > 3) return false;
            if (new Vector2(xx - 2.9f, zz + 3.95f).Length() < 0.8f || new Vector2(xx + 5.6f, zz - 2.85f).Length() < 0.95f) return false;
            return true;
        }
        CScatter(k, 140, (xx, zz) => Free(xx, zz) && zz < 2.4f && RimAt(xx, zz) > 0.7f, p => { double v = r.NextDouble(); if (v < 0.55) CTree(k, p, Rf(r, 1.9f, 2.6f), 1); else if (v < 0.7) CTree(k, p, Rf(r, 1.4f, 1.9f), 0); else CTree(k, p, Rf(r, 1.2f, 1.8f), 2); });
        CScatter(k, 120, Free, p => { if (r.NextDouble() < 0.5) CBush(k, p, Rf(r, 0.6f, 1.0f)); else CTree(k, p, Rf(r, 1.0f, 1.4f), 2); });
        // clouds round the cliffs and over the sea below
        for (int i = 0; i < 420; i++)   // heaped round the cliffs: a big puff with smaller ones on it (cauliflower tops)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 1.02f, 1.3f); float s = Rf(r, 0.6f, 1.4f), y = Rf(r, -1.9f, -1.0f);
            x.Puff.Add(new Transform3D(Basis.FromScale(new Vector3(s * 1.3f, s * 0.85f, s * 1.3f)), new(q.X, y, q.Y)));
            for (int j = 0; j < 2; j++) { float s2 = s * Rf(r, 0.35f, 0.6f); x.Puff.Add(new Transform3D(Basis.FromScale(Vector3.One * s2), new(q.X + Rf(r, -0.4f, 0.4f) * s, y + s * 0.3f, q.Y + Rf(r, -0.4f, 0.4f) * s))); }
        }
        for (int i = 0; i < 420; i++)
        {
            float xx = Rf(r, -16, 16), zz = Rf(r, -14, 11);
            if (RimAt(xx, zz) > -0.4f) continue;
            float s = Rf(r, 1.2f, 2.8f);
            float y = Rf(r, -2.9f, -1.6f);
            x.Puff.Add(new Transform3D(Basis.FromScale(new Vector3(s * 1.5f, s * 0.7f, s * 1.5f)), new(xx, y, zz)));
            for (int j = 0; j < 2; j++) { float s2 = s * Rf(r, 0.3f, 0.55f); x.Puff.Add(new Transform3D(Basis.FromScale(Vector3.One * s2), new(xx + Rf(r, -0.5f, 0.5f) * s, y + s * 0.25f, zz + Rf(r, -0.5f, 0.5f) * s))); }
        }
        CClouds(LG - 3.0f, 1f, -0.4f, 0.7f);
        CCommit(k, grp, Hx("#ffd890"));
        LCommit(x, grp);
        CLand(3, "#8aa24c", 11, "#dcd3c2", ell, 11, "#d6cdbb", false);
    }

    /// A cherub at p facing yaw (sitting on its pedestal's edge, legs dangling): a chubby body with belly and chest,
    /// a round head with cheeks, a nose and ears under a mop of curls, a laurel wreath and halo; plump arms with
    /// hands; a sash; two wings of layered feathers; a gold trumpet (bell and tube) or a lyre (arms and strings).
    static void LCherub(LX x, Vector3 p, float s, float yaw, bool trumpet)
    {
        var b = new Basis(Vector3.Up, yaw);
        Vector3 At(float dx, float dy, float dz) => p + b * new Vector3(dx, dy, dz) * s;
        Transform3D T(Vector3 sc, Vector3 at, Basis? rot = null) => new((b * (rot ?? Basis.Identity)) * Basis.FromScale(sc * s), at);
        Transform3D Limb(Vector3 a, Vector3 e, float w) { var d = e - a; float L = d.Length(); return new(new Basis(new Quaternion(Vector3.Up, d / L)) * Basis.FromScale(new Vector3(w, L * 1.15f, w)), (a + e) / 2); }
        // body: hips, belly, chest, shoulders
        x.Skin.Add(T(new(0.15f, 0.1f, 0.12f), At(0, 0.06f, 0)));
        x.Skin.Add(T(new(0.14f, 0.13f, 0.13f), At(0, 0.12f, 0.012f)));
        x.Skin.Add(T(new(0.13f, 0.1f, 0.1f), At(0, 0.19f, 0)));
        foreach (int sd in new[] { -1, 1 })
        {
            // legs: thigh forward over the edge, calf hanging, a little foot
            var hip = At(sd * 0.045f, 0.05f, 0.02f); var knee = At(sd * 0.055f, 0.04f, 0.11f); var ankle = At(sd * 0.05f, -0.06f, 0.13f);
            x.Skin.Add(Limb(hip, knee, 0.065f * s)); x.Skin.Add(Limb(knee, ankle, 0.05f * s));
            x.Skin.Add(T(new(0.04f, 0.03f, 0.06f), At(sd * 0.05f, -0.08f, 0.15f)));
            // arms: shoulder, elbow, hand, reaching to the instrument
            var sh = At(sd * 0.07f, 0.2f, 0); var el = At(sd * 0.09f, 0.14f, 0.06f); var hd = At(sd * (trumpet ? 0.03f : 0.06f), trumpet ? 0.22f : 0.16f, 0.12f);
            x.Skin.Add(Limb(sh, el, 0.045f * s)); x.Skin.Add(Limb(el, hd, 0.038f * s));
            x.Skin.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.035f * s), hd));
            x.Skin.Add(T(Vector3.One * 0.05f, sh));
            // wings: three rows of feathers fanning up and back, the long flight feathers below
            for (int row = 0; row < 3; row++)
                for (int f = 0; f < 6 - row; f++)
                {
                    float len = (0.07f + row * 0.035f) * (1 - f * 0.05f), ang = sd * (0.25f + f * 0.2f + row * 0.05f);
                    var root = At(sd * (0.04f + row * 0.012f), 0.21f - row * 0.01f, -0.06f - row * 0.006f);
                    var rot = new Basis(Vector3.Up, sd * 0.55f) * new Basis(Vector3.Forward, ang) * new Basis(Vector3.Right, -0.25f);
                    x.Feather.Add(new Transform3D(b * rot * Basis.FromScale(new Vector3(0.028f, len, 0.012f) * s), root + b * rot * new Vector3(0, len * 0.5f, 0) * s));
                }
        }
        // head: a round head, a mop of curls, a halo
        x.Skin.Add(T(new(0.15f, 0.145f, 0.14f), At(0, 0.3f, 0)));
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16, up = 0.3f + 0.035f * MathF.Sin(i * 1.7f);
            if (MathF.Sin(a) > 0.55f) continue;   // the face stays clear
            x.Hair.Add(T(Vector3.One * Rf(new Random(i), 0.04f, 0.055f), At(MathF.Cos(a) * 0.065f, up + 0.03f, MathF.Sin(a) * 0.06f - 0.005f)));
        }
        for (int i = 0; i < 7; i++) x.Hair.Add(T(Vector3.One * 0.05f, At((i - 3) * 0.018f, 0.37f, -0.01f + MathF.Sin(i) * 0.015f)));
        x.GoldRing.Add(T(new(0.13f, 0.13f, 0.13f), At(0, 0.42f, -0.02f)));
        // a sash across the chest and over one shoulder
        x.Cloth.Add(T(new(0.15f, 0.03f, 0.005f), At(0, 0.15f, 0.07f), new Basis(Vector3.Back, 0.6f)));
        x.Cloth.Add(T(new(0.04f, 0.1f, 0.03f), At(-0.07f, 0.06f, -0.02f), new Basis(Vector3.Back, -0.2f)));
        if (trumpet)
        {
            var mouth = At(0, 0.28f, 0.08f); var bell = At(0, 0.36f, 0.3f); var d = bell - mouth;
            var tb = new Basis(new Quaternion(Vector3.Up, d.Normalized()));
            x.GoldCyl.Add(new Transform3D(tb * Basis.FromScale(new Vector3(0.012f, d.Length(), 0.012f) * new Vector3(s, 1, s)), (mouth + bell) / 2));
            x.GoldCone.Add(new Transform3D(tb * new Basis(Vector3.Right, Mathf.Pi) * Basis.FromScale(new Vector3(0.07f * s, 0.07f * s, 0.07f * s)), bell));
            x.GoldRing.Add(new Transform3D(tb * Basis.FromScale(new Vector3(0.025f, 0.025f, 0.025f) * s), mouth + d * 0.45f));
        }
        else
        {
            // a lyre held upright before the chest: curved arms, a yoke, strings
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                foreach (int sd in new[] { -1, 1 }) x.GoldBall.Add(T(Vector3.One * 0.018f, At(sd * (0.035f + 0.03f * MathF.Sin(t * Mathf.Pi)), 0.1f + t * 0.16f, 0.14f)));
            }
            x.GoldCyl.Add(T(new(0.012f, 0.11f, 0.012f), At(0, 0.26f, 0.14f), new Basis(Vector3.Back, Mathf.Pi / 2)));
            x.GoldCyl.Add(T(new(0.018f, 0.06f, 0.018f), At(0, 0.1f, 0.14f), new Basis(Vector3.Back, Mathf.Pi / 2)));
            for (int i = -2; i <= 2; i++) x.Cloth.Add(T(new(0.003f, 0.15f, 0.003f), At(i * 0.012f, 0.18f, 0.14f)));
        }
    }

    // ---------------------------------------------------------------- Chorus of Sanctuary (chorus_of_sanctuary_1)

    /// A round marble floor resting on a bank of cloud (the cloud heaps over its edge), a ring of marble planters
    /// spilling red roses round it, cherubs on pedestals between them playing trumpets and lyres, and the gold gate of
    /// heaven on its two pillars on your left.
    void CChorus(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Day = true, LitScale = 0, TrimColor = "#e4ddd0" };
        var x = new LX { PuffLit = new Color(1f, 0.985f, 0.975f), PuffShade = new Color(0.86f, 0.75f, 0.84f) };
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.2f); var floor = new Vector2(5.25f, 4.0f);
        var marble = Hx("#e2dbcd");
        const float gateA = Mathf.Pi;
        float[] cher = { -2.2f, -0.95f, 0.35f, 1.2f, 1.95f, 2.6f };
        bool Gap(float a) => AD(a, gateA) < 0.2f || cher.Any(c => AD(a, c) < 0.06f);
        // the planters: low marble troughs with a moulded lip, roses heaped in them and spilling over
        var pIn = ell + new Vector2(0.22f, 0.22f); var pOut = pIn + new Vector2(0.3f, 0.3f);
        const int segs = 120;
        for (int j = 0; j < segs; j++)
        {
            float a0 = -Mathf.Pi + Mathf.Tau * j / segs, a1 = a0 + Mathf.Tau / segs, am = (a0 + a1) / 2;
            if (Gap(am)) continue;
            CWedge(k, a0, a1, pIn, pOut, 0.16f, marble, Gap(am - Mathf.Tau / segs), Gap(am + Mathf.Tau / segs), 0, null, 0, 4, true);
            var q = SE(am, pIn.X + 0.15f, pIn.Y + 0.15f);
            LRoseBush(x, r, new Vector3(q.X + Rf(r, -0.04f, 0.04f), 0.14f, q.Y + Rf(r, -0.04f, 0.04f)), Rf(r, 1.4f, 1.8f), r.Next(4, 7));
            if (r.NextDouble() < 0.3) { var o = SE(am, pOut.X + 0.12f, pOut.Y + 0.12f); LRoseBush(x, r, new Vector3(o.X, -0.02f, o.Y), Rf(r, 1.0f, 1.3f), r.Next(2, 4)); }
        }
        // cherubs on pedestals in the gaps, facing the table
        for (int i = 0; i < cher.Length; i++)
        {
            var q = SE(cher[i], pIn.X + 0.15f, pIn.Y + 0.15f);
            k.Trim.Add(CBox(new(q.X, 0.13f, q.Y), new(0.24f, 0.26f, 0.24f)));
            k.Trim.Add(CBox(new(q.X, 0.275f, q.Y), new(0.28f, 0.03f, 0.28f)));
            k.TrimCyl.Add(CBox(new(q.X, 0.015f, q.Y), new(0.32f, 0.03f, 0.32f)));
            LCherub(x, new Vector3(q.X, 0.3f, q.Y), 2.1f, MathF.Atan2(-q.X, -q.Y), i % 2 == 0);
        }
        // the gate of heaven on your left: two pillars, gold gates with an arched crest, urns on top
        float gx = -5.35f, gz = 0f, gw = 0.62f;
        foreach (int sd in new[] { -1, 1 })
        {
            float pz = gz + sd * (gw + 0.17f);
            CBlock(k.Walls, gx - 0.17f, pz - 0.17f, gx + 0.17f, pz + 0.17f, 0, 1.45f, marble, 30 + sd, 0);
            k.Trim.Add(CBox(new(gx, 0.05f, pz), new(0.42f, 0.1f, 0.42f)));
            k.Trim.Add(CBox(new(gx, 1.48f, pz), new(0.42f, 0.06f, 0.42f)));
            k.Trim.Add(CBox(new(gx, 1.54f, pz), new(0.36f, 0.06f, 0.36f)));
            x.GoldCyl.Add(CBox(new(gx, 1.6f, pz), new(0.12f, 0.06f, 0.12f)));
            x.GoldBall.Add(CBox(new(gx, 1.7f, pz), new(0.22f, 0.18f, 0.22f)));
            x.GoldCone.Add(CBox(new(gx, 1.86f, pz), new(0.06f, 0.16f, 0.06f)));
        }
        for (float z = gz - gw + 0.03f; z <= gz + gw - 0.02f; z += 0.055f)
        {
            float u = (z - gz) / gw, top = 1.0f + 0.32f * MathF.Cos(u * Mathf.Pi / 2);
            x.GoldCyl.Add(CBox(new(gx, top / 2, z), new(0.016f, top, 0.016f)));
            x.GoldCone.Add(CBox(new(gx, top + 0.04f, z), new(0.03f, 0.07f, 0.03f)));
        }
        foreach (float y in new[] { 0.12f, 0.55f, 0.95f }) x.GoldCyl.Add(new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.022f, gw * 2, 0.022f)), new(gx, y, gz)));
        for (int i = 0; i < 8; i++)   // scrolls between the rails
        {
            float z = gz - gw + 0.08f + i * (gw * 2 - 0.16f) / 7;
            x.GoldCyl.Add(new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.11f, 0.012f, 0.11f)), new(gx, 0.34f, z)));
            x.GoldCyl.Add(new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.07f, 0.014f, 0.07f)), new(gx, 0.75f, z)));
        }
        for (int i = 0; i <= 20; i++)   // the arched crest
        {
            float u = -1 + i / 10f; float z = gz + u * gw, y = 1.0f + 0.32f * MathF.Cos(u * Mathf.Pi / 2);
            x.GoldBall.Add(CBox(new(gx, y, z), new(0.03f, 0.03f, 0.05f)));
        }
        x.GoldBall.Add(new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.24f, 0.02f, 0.24f)), new(gx, 1.18f, gz)));
        for (int i = 0; i < 3; i++) k.Trim.Add(CBox(new(gx - 0.3f - i * 0.22f, -0.05f - i * 0.06f, gz), new(0.24f, 0.1f, gw * 2 + 0.2f)));   // steps down into the cloud beyond
        // the cloud bank: heaped over the floor's rim, rolling away on every side
        for (int i = 0; i < 1400; i++)
        {
            float xx = Rf(r, -15, 15), zz = Rf(r, -13, 10);
            float d = SEd(xx, zz, floor.X, floor.Y);
            if (d < 0.97f) continue;
            if (MathF.Abs(xx - gx + 0.1f) < 0.5f && MathF.Abs(zz - gz) < gw + 0.4f) continue;
            float near = Mathf.Clamp((d - 1) * 3, 0, 1);
            float s = Rf(r, 0.5f, 1.1f) + near * Rf(r, 0, 1.6f), y = Mathf.Lerp(-0.05f, -0.55f, near) + Rf(r, -0.1f, 0.05f);
            x.Puff.Add(new Transform3D(Basis.FromScale(new Vector3(s * 1.3f, s * 0.7f, s * 1.3f)), new(xx, y, zz)));
            if (near < 0.5f) x.Puff.Add(new Transform3D(Basis.FromScale(Vector3.One * s * 0.5f), new(xx + Rf(r, -0.2f, 0.2f), y + s * 0.28f, zz + Rf(r, -0.2f, 0.2f))));
        }
        CClouds(LG - 0.7f, 1f, -0.4f, 0.8f);
        CCommit(k, grp, Hx("#ffe8c0"));
        LCommit(x, grp);
        CLand(3, "#ffffff", 11, "#e4dccd", floor, 11, "#dcd3c2", false);
    }

    // ---------------------------------------------------------------- Clear World (clear_world_2)

    /// One crystal: a hexagonal prism with a pointed tip, base at 0 (buried a little), tip at 1, radius 0.5.
    static ArrayMesh LCrystalMesh(float body = 0.72f)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = (b - a).Cross(c - a).Normalized(); var mid = (a + b + c) / 3;
            if (n.Dot(new Vector3(mid.X, 0, mid.Z)) < 0 && MathF.Abs(n.Y) < 0.99f) { n = -n; (b, c) = (c, b); }
            foreach (var v in new[] { a, c, b }) { st.SetNormal(n); st.SetUV(new Vector2(v.Y, 0)); st.AddVertex(v); }
        }
        for (int i = 0; i < 6; i++)
        {
            float a0 = i * Mathf.Tau / 6, a1 = (i + 1) * Mathf.Tau / 6;
            var p0 = new Vector3(MathF.Cos(a0) * 0.5f, 0, MathF.Sin(a0) * 0.5f); var p1 = new Vector3(MathF.Cos(a1) * 0.5f, 0, MathF.Sin(a1) * 0.5f);
            var lo = Vector3.Down * 0.1f; var tip = Vector3.Up;
            Tri(p0 + lo, p1 + lo, p1 + Vector3.Up * body); Tri(p0 + lo, p1 + Vector3.Up * body, p0 + Vector3.Up * body);
            Tri(p0 + Vector3.Up * body, p1 + Vector3.Up * body, tip);
        }
        return st.Commit();
    }

    const string LCrystalShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 tint : source_color;
uniform float glow = 0.18;
varying vec3 wp;
varying vec3 lp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; lp = VERTEX; }
void fragment() {
  float fr = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.2);
  vec3 irid = 0.5 + 0.5 * cos(6.2832 * (vec3(0.0, 0.33, 0.67) + fr * 1.3 + lp.y * 0.9 + w3n(wp.xz * 3.0) * 0.6));
  float inner = w3fbm(vec2(lp.y * 3.0, atan(lp.z, lp.x) * 1.5) + wp.xz * 2.0);
  float veil = smoothstep(0.015, 0.0, abs(fract(lp.y * 4.0 + inner) - 0.5) - 0.2) * 0.25;   // growth layers inside
  vec3 c = tint * (0.45 + 0.4 * inner) + irid * 0.16 + veil;
  ALBEDO = c; ROUGHNESS = 0.05; SPECULAR = 1.0; METALLIC = 0.15;
  EMISSION = tint * glow * (0.5 + inner) + irid * fr * 0.45 + tint * smoothstep(0.7, 1.0, lp.y) * glow * 2.0;
}";

    /// A cluster of crystals growing from p: a few big ones and smaller ones leaning out, size s.
    static void LCluster(List<Transform3D> l, Random r, Vector3 p, float s)
    {
        int n = r.Next(4, 9);
        for (int i = 0; i < n; i++)
        {
            float big = i == 0 ? 1 : Rf(r, 0.35f, 0.85f);
            float a = Rf(r, 0, Mathf.Tau), lean = i == 0 ? Rf(r, 0, 0.15f) : Rf(r, 0.25f, 0.7f);
            var axis = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
            var b = new Basis(axis, lean) * new Basis(Vector3.Up, Rf(r, 0, 1));
            float h = s * big, w = s * big * Rf(r, 0.22f, 0.32f);
            var off = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (i == 0 ? 0 : s * Rf(r, 0.05f, 0.2f));
            l.Add(new Transform3D(b * Basis.FromScale(new Vector3(w, h, w)), p + off));
        }
    }

    /// An endless plain of crystal: the floor in hexagonal plates, the table on a dais ringed with small crystals,
    /// clusters growing from the plates all round (bigger further out), and the card's great blue crystal standing
    /// on its own cluster on your left, glowing.
    void CClearWorld(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var small = new List<Transform3D>(); var pale = new List<Transform3D>(); var blue = new List<Transform3D>();
        // the dais's rim: small crystals along it, leaning out
        for (int i = 0; i < 160; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * i / 160;
            if (AD(a, Mathf.Pi / 2) < 0.06f) continue;
            var q = SE(a, ell.X + 0.18f, ell.Y + 0.18f);
            if (i % 2 == 0) small.Add(new Transform3D(new Basis(new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)), Rf(r, -0.6f, -0.2f)) * new Basis(Vector3.Up, Rf(r, 0, 1)) * Basis.FromScale(new Vector3(0.09f, Rf(r, 0.18f, 0.4f), 0.09f)), new(q.X, 0, q.Y)));
            if (i % 5 == 0 && AD(a, Mathf.Pi / 2) > 0.5f) LCluster(pale, r, new Vector3(q.X, 0, q.Y) * 1.05f, Rf(r, 0.35f, 0.55f));
        }
        // clusters all round, bigger further out; only low ones in front
        CCity k = new() { R = r };
        CScatter(k, 170, (xx, zz) => SEd(xx, zz, ell.X + 0.5f, ell.Y + 0.5f) > 1 && !(xx < -4.4f && xx > -6.6f && zz > -2.2f && zz < 0.8f), p =>
        {
            float d = SEd(p.X, p.Z, ell.X, ell.Y);
            float s = Mathf.Clamp(0.45f + (d - 1) * 1.6f, 0.45f, 1.9f) * Rf(r, 0.55f, 1.0f);
            if (p.Z > 3.3f) s = MathF.Min(s, 0.5f);
            LCluster(r.NextDouble() < 0.75 ? pale : small, r, p, s);
        }, 14, -12, 9);
        // the great crystal on your left: an upright hexagonal spindle on a ring of crystals, glowing blue
        var gc = new Vector3(-5.3f, 0, -0.7f);
        for (int i = 0; i < 9; i++) { float a = i * Mathf.Tau / 9; LCluster(pale, r, gc + new Vector3(MathF.Cos(a) * 0.5f, 0, MathF.Sin(a) * 0.4f), Rf(r, 0.5f, 0.85f)); }
        blue.Add(new Transform3D(Basis.FromScale(new Vector3(0.62f, 2.6f, 0.62f)), gc + Vector3.Down * 0.05f));
        var mesh = LCrystalMesh();
        W3Many(grp, mesh, Shade(LCrystalShader, ("tint", Hx("#d8d0f4")), ("glow", 0.14f)), pale);
        W3Many(grp, mesh, Shade(LCrystalShader, ("tint", Hx("#b8b0f0")), ("glow", 0.22f)), small);
        W3Many(grp, LCrystalMesh(0.85f), Shade(LCrystalShader, ("tint", Hx("#4a7ae8")), ("glow", 0.55f)), blue);
        After(1.8, () => { if (IsInstanceValid(world)) Tmp(new OmniLight3D { Position = gc + new Vector3(0, CG + 1.6f, 0), LightColor = Hx("#9ab8ff"), LightEnergy = 1.2f, OmniRange = 4f, OmniAttenuation = 1.2f, ShadowEnabled = false }, world); });
        CLand(12, "#b4acdc", 12, "#cdc6ee", ell, 12, "#c6bfea");
    }

    void LightRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "708  The Sanctuary in the Sky · built", new (string, Func<Task>)[] { ("A · a marble court on a mountain top above the clouds, temple with a gold winged figure on your left, stair down into the cloud sea", () => CityShow("The Sanctuary in the Sky", CSanctuary, "heaven")) });
        add(G, "709  Chorus of Sanctuary · built", new (string, Func<Task>)[] { ("A · a round marble floor on a cloud bank, rose planters, cherubs playing, the gold gate of heaven on your left", () => CityShow("Chorus of Sanctuary", CChorus, "heaven")) });
        add(G, "710  Clear World · built", new (string, Func<Task>)[] { ("A · an endless plain of crystal plates, clusters growing all round, the great blue crystal on your left", () => CityShow("Clear World", CClearWorld, "crystal")) });
        add(G, "711  Light Barrier · built", new (string, Func<Task>)[] { ("A · the Arcana hall: zodiac floor, tarot niches, gold knights, curtains of light, a giant gold coin turning on your left", () => CityShow("Light Barrier", CLightBarrier, "gold")) });
    }

    // ---------------------------------------------------------------- Light Barrier (light_barrier_2)

    /// A tarot panel in a niche: a dark blue field in a gold border, the arcana's sign (sun, moon, star, wheel, eye,
    /// tower) and its numeral bars.
    const string LTarotShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform float idx = 0.0;
void fragment() {
  vec2 q = UV * vec2(1.0, 2.0) - vec2(0.5, 1.0); q.y = -q.y;   // x -0.5..0.5, y -1..1
  float arch = q.y > 0.5 ? length(q - vec2(0.0, 0.5)) - 0.5 : abs(q.x) - 0.5;
  if (arch > 0.0) discard;
  vec3 gold = vec3(0.95, 0.74, 0.35);
  vec3 c = mix(vec3(0.05, 0.08, 0.22), vec3(0.16, 0.12, 0.32), (q.y + 1.0) * 0.5) * (0.8 + 0.3 * w3fbm(q * 8.0 + idx));
  float ink = step(-0.04, arch) + step(abs(arch + 0.07), 0.01);
  vec2 s = q - vec2(0.0, 0.2); float r = length(s), a = atan(s.y, s.x);
  float k = mod(idx, 6.0), sg = 0.0;
  if (k < 0.5) sg = step(r, 0.17) + step(abs(fract(a / 6.2832 * 12.0) - 0.5), 0.12) * step(0.21, r) * step(r, 0.33);
  else if (k < 1.5) sg = step(r, 0.24) * step(0.2, length(s - vec2(0.1, 0.06)));
  else if (k < 2.5) sg = step(r * (0.6 + 0.4 * cos(a * 5.0 + 1.57)), 0.15);
  else if (k < 3.5) sg = step(abs(r - 0.26), 0.025) + step(abs(r - 0.08), 0.03) + step(abs(sin(a * 4.0)) * r, 0.012) * step(r, 0.26);
  else if (k < 4.5) sg = step(abs(length(s * vec2(1.0, 1.9)) - 0.22), 0.025) + step(r, 0.06) + step(abs(s.y + abs(s.x) * 1.4 - 0.32), 0.02) * step(abs(s.x), 0.3) * step(-0.05, s.y);
  else sg = step(abs(s.x), 0.11) * step(abs(s.y + 0.02), 0.28) + step(abs(s.x), 0.15) * step(abs(s.y - 0.27), 0.04);
  float bars = 0.0, n = 1.0 + mod(idx * 7.0, 5.0);
  for (float i = 0.0; i < 5.0; i++) if (i < n) bars += step(abs(q.x - (i - (n - 1.0) * 0.5) * 0.09), 0.018) * step(abs(q.y + 0.7), 0.1);
  float g = clamp(ink + sg + bars, 0.0, 1.0);
  c = mix(c, gold * (0.85 + 0.2 * w3n(q * 60.0)), g);
  ALBEDO = c; ROUGHNESS = mix(0.6, 0.25, g); METALLIC = g * 0.5; EMISSION = gold * g * 0.18 + vec3(0.05, 0.07, 0.2) * (1.0 - g) * 0.3;
}";

    /// The coin's face: a raised rim, a ring of stars, the sun's face (rays and a disc) in relief.
    const string LCoinShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float back = 0.0;
void fragment() {
  vec2 q = UV * 2.0 - 1.0; float r = length(q), a = atan(q.y, q.x);
  if (r > 1.0) discard;
  float h = 0.0;
  h += smoothstep(0.86, 0.9, r);                                                         // the rim
  h += step(0.72, r) * step(r, 0.82) * step(0.6, fract(a / 6.2832 * 24.0)) * 0.6;         // the milled band
  if (back < 0.5) {
    h += smoothstep(0.32, 0.3, r) * 0.8;                                                 // the sun disc
    h += step(0.36, r) * step(r, 0.66) * smoothstep(0.1, 0.0, abs(fract(a / 6.2832 * 16.0) - 0.5) - 0.12 * (0.66 - r)) * 0.7;   // rays
  } else {
    float st = length(vec2(abs(q.x), q.y)), sa = atan(q.y, abs(q.x));
    h += step(st * (0.65 + 0.35 * cos(atan(q.y, q.x) * 5.0)), 0.25) * 0.8;               // a star
    h += step(abs(r - 0.5), 0.02) * 0.6;
  }
  vec3 gold = vec3(0.92, 0.72, 0.34);
  vec3 c = gold * (0.55 + 0.5 * clamp(h, 0.0, 1.0)) * (0.9 + 0.12 * w3n(q * 30.0));
  ALBEDO = c; METALLIC = 0.7; ROUGHNESS = mix(0.4, 0.18, clamp(h, 0.0, 1.0)); EMISSION = gold * 0.08;
}";

    /// The Arcana hall: the table on a gold-and-cream marble floor with the zodiac round it; a curved wall behind and
    /// on both sides (open toward you) of arched niches holding tarot panels, gold pilasters between them, a gold
    /// knight before each; curtains of light falling in front of the niches; on your left a giant gold coin standing
    /// on its plinth, turning slowly (the toss of the card).
    void CLightBarrier(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Day = true, LitScale = 0, Gilded = true, TrimColor = "#d8b06a", ColStone = Hx("#d6a956") };
        var x = new LX();
        var grp = W3Group(new Vector3(0, CG, 0));
        var wr = new Vector2(5.75f, 4.35f);
        const float wh = 2.5f;
        const int bays = 14;
        float A0 = Mathf.Pi * 0.72f, A1 = Mathf.Pi * 2.28f;   // from front-left round the back to front-right
        float BA(int i) => A0 + (A1 - A0) * i / bays;
        var cream = Hx("#d8c49a");
        for (int i = 0; i < bays; i++)
        {
            float a0 = BA(i), a1 = BA(i + 1), am = (a0 + a1) / 2;
            int sub = 6;
            for (int j = 0; j < sub; j++) CWedge(k, a0 + (a1 - a0) * j / sub, a0 + (a1 - a0) * (j + 1) / sub, wr, wr + Vector2.One * 0.3f, wh, cream, i == 0 && j == 0, i == bays - 1 && j == sub - 1, 0, null, 0, 2);
            var q = SE(am, wr.X - 0.02f, wr.Y - 0.02f); var d = -new Vector2(q.X, q.Y).Normalized();
            float yaw = MathF.Atan2(d.X, d.Y);
            // the tarot panel, its gold arch and frame
            Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.62f, 1.24f) }, MaterialOverride = Shade(LTarotShader, ("idx", (float)i)), Position = new Vector3(q.X, CG + 1.05f, q.Y), Rotation = new Vector3(0, yaw, 0) }, grp.GetParent());
            for (int t = 0; t <= 12; t++)
            {
                float u = Mathf.Pi * t / 12; var off = new Vector3(MathF.Cos(u) * 0.34f, 1.36f + MathF.Sin(u) * 0.34f, 0);
                x.GoldBall.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.06f, 0.06f, 0.04f)), new Vector3(q.X, 0, q.Y) + new Basis(Vector3.Up, yaw) * off));
            }
            foreach (int sd in new[] { -1, 1 }) x.GoldCyl.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.035f, 0.95f, 0.035f)), new Vector3(q.X, 0.88f, q.Y) + new Basis(Vector3.Up, yaw) * new Vector3(sd * 0.34f, 0, 0)));
            x.Gold.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.8f, 0.06f, 0.08f)), new Vector3(q.X, 0.38f, q.Y)));   // the sill
            // a curtain of light falling before the niche
            var cq = SE(am, wr.X - 0.55f, wr.Y - 0.55f);
            if (AD(am, Mathf.Pi) > 0.2f) LCurtain(grp, new Vector3(cq.X, 0, cq.Y), yaw, r.NextSingle() * 6);
            // the gold pilaster at the bay's edge and a knight before it
            var pq = SE(a0, wr.X - 0.12f, wr.Y - 0.12f);
            CColumn(k, new Vector3(pq.X, 0, pq.Y), wh - 0.27f, 0.1f, false);
            var kq = SE(a0, wr.X - 0.55f, wr.Y - 0.55f);
            if (i > 0) LKnight(k, x, new Vector3(kq.X, 0, kq.Y), MathF.Atan2(-kq.X, -kq.Y));
        }
        CColumn(k, new Vector3(SE(A1, wr.X - 0.12f, wr.Y - 0.12f).X, 0, SE(A1, wr.X - 0.12f, wr.Y - 0.12f).Y), wh - 0.27f, 0.1f, false);
        // the cornice along the wall's top
        for (int s = 0; s < 140; s++)
        {
            float a = Mathf.Lerp(A0, A1, (s + 0.5f) / 140f); var q = SE(a, wr.X + 0.12f, wr.Y + 0.12f); var t = SE(a + 0.01f, wr.X, wr.Y) - SE(a - 0.01f, wr.X, wr.Y);
            float yaw = MathF.Atan2(-t.Y, t.X);
            k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.2f, 0.1f, 0.5f)), new(q.X, wh + 0.05f, q.Y)));
            x.Gold.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.2f, 0.04f, 0.42f)), new(q.X, wh - 0.06f, q.Y)));
        }
        // the coin on your left: a stepped plinth, a gold yoke, the coin turning between its arms
        var cc = new Vector3(-4.9f, 0, 0f);
        for (int i = 0; i < 3; i++) k.Trim.Add(CBox(cc + Vector3.Up * (0.07f + i * 0.14f), new(1.3f - i * 0.25f, 0.14f, 0.9f - i * 0.2f)));
        x.GoldCyl.Add(CBox(cc + new Vector3(0, 0.45f, 0), new(0.5f, 0.06f, 0.5f)));     // the cup the coin spins in
        x.GoldCyl.Add(CBox(cc + new Vector3(0, 0.5f, 0), new(0.36f, 0.05f, 0.36f)));
        foreach (int sd in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) x.GoldBall.Add(CBox(cc + new Vector3(sd * 0.5f, 0.5f, sz * 0.35f), Vector3.One * 0.1f));
        var piv = Tmp(new Node3D { Position = new Vector3(cc.X, CG + 1.38f, cc.Z) }, world);
        var gm = W3M(Hx("#d8a850"), 0.25f, 0.7f, Hx("#4a3208"), 1f);
        piv.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.86f, BottomRadius = 0.86f, Height = 0.12f, RadialSegments = 64, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = gm, RotationDegrees = new Vector3(0, 0, 90) });
        foreach (int sd in new[] { -1, 1 })
            piv.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.72f, 1.72f) }, MaterialOverride = Shade(LCoinShader, ("back", sd < 0 ? 1f : 0f)), Position = new Vector3(sd * 0.061f, 0, 0), RotationDegrees = new Vector3(0, sd * 90, 0) });
        piv.Visible = false; After(1.8, () => { if (IsInstanceValid(piv)) piv.Visible = true; });
        var tw = piv.CreateTween().SetLoops(); tw.TweenProperty(piv, "rotation:y", Mathf.Tau, 9.0).From(0f);
        k.LightsC.Add((cc + new Vector3(1.0f, 1.6f, 0), Hx("#ffd890")));
        CCommit(k, grp, Hx("#ffd890"));
        LCommit(x, grp);
        CLand(13, "#e6d4ae", 13, "#e6d4ae", new Vector2(4.4f, 3.2f), 13, "#e2cfa6");
    }

    /// A gold knight on a moulded plinth at p facing yaw, both gauntlets resting on the pommel of a great sword
    /// planted point-down before him: sabatons, greaves with knee cops, cuisses, a skirt of lames, a ridged
    /// breastplate with a belt, layered pauldrons, rerebraces and vambraces, a gorget, a great helm with a visor slit,
    /// breaths and a plume; a red cape falling behind in folds, a kite shield slung at his side with a boss and cross.
    static void LKnight(CCity k, LX x, Vector3 p, float yaw)
    {
        var b = new Basis(Vector3.Up, yaw);
        const float K = 1.4f;
        Vector3 At(float dx, float dy, float dz) => p + b * new Vector3(dx, dy, dz) * K;
        Transform3D T(Vector3 sc, Vector3 at, Basis? rot = null) => new((b * (rot ?? Basis.Identity)) * Basis.FromScale(sc * K), at);
        var red = Hx("#8a1a1e");
        // the plinth: base, die, cap mouldings
        k.Trim.Add(T(new(0.36f, 0.06f, 0.36f), At(0, 0.03f, 0)));
        k.Trim.Add(T(new(0.3f, 0.2f, 0.3f), At(0, 0.16f, 0)));
        k.Trim.Add(T(new(0.34f, 0.03f, 0.34f), At(0, 0.275f, 0)));
        float y0 = 0.29f;
        foreach (int sd in new[] { -1, 1 })
        {
            float lx = sd * 0.045f;
            x.GoldBall.Add(T(new(0.045f, 0.03f, 0.08f), At(lx, y0 + 0.015f, 0.015f)));                 // sabaton
            x.GoldCyl.Add(T(new(0.04f, 0.16f, 0.045f), At(lx, y0 + 0.1f, 0)));                         // greave
            x.GoldBall.Add(T(new(0.05f, 0.04f, 0.05f), At(lx, y0 + 0.19f, 0.008f)));                   // knee cop
            x.GoldBall.Add(T(Vector3.One * 0.02f, At(lx + sd * 0.022f, y0 + 0.19f, 0.01f)));           // its side wing
            x.GoldCyl.Add(T(new(0.05f, 0.14f, 0.055f), At(lx, y0 + 0.27f, 0)));                        // cuisse
            // arm: shoulder down to the hands on the pommel
            x.GoldCyl.Add(T(new(0.035f, 0.1f, 0.035f), At(sd * 0.1f, y0 + 0.55f, 0.01f), new Basis(Vector3.Right, -0.2f)));   // rerebrace
            x.GoldBall.Add(T(Vector3.One * 0.035f, At(sd * 0.1f, y0 + 0.49f, 0.03f)));                  // couter
            x.GoldCyl.Add(T(new(0.032f, 0.1f, 0.032f), At(sd * 0.065f, y0 + 0.46f, 0.07f), new Basis(Vector3.Forward, sd * 0.9f) * new Basis(Vector3.Right, 0.5f)));   // vambrace
            x.GoldBall.Add(T(new(0.035f, 0.03f, 0.04f), At(sd * 0.02f, y0 + 0.43f, 0.1f)));             // gauntlet
            // pauldrons: three lames each, overlapping down the shoulder
            for (int l = 0; l < 3; l++) x.GoldBall.Add(T(new(0.085f - l * 0.012f, 0.05f, 0.09f - l * 0.01f), At(sd * (0.09f + l * 0.008f), y0 + 0.63f - l * 0.03f, 0)));
        }
        // the skirt of lames, the belt, the breastplate with its ridge, the gorget
        for (int l = 0; l < 3; l++) x.GoldCyl.Add(T(new(0.15f + l * 0.012f, 0.035f, 0.12f + l * 0.01f), At(0, y0 + 0.4f - l * 0.032f, 0)));
        x.Iron.Add(T(new(0.14f, 0.02f, 0.11f), At(0, y0 + 0.43f, 0)));
        x.GoldBall.Add(T(Vector3.One * 0.025f, At(0, y0 + 0.43f, 0.055f)));                            // the buckle
        x.GoldCyl.Add(T(new(0.15f, 0.16f, 0.11f), At(0, y0 + 0.52f, 0)));
        x.GoldBall.Add(T(new(0.14f, 0.12f, 0.12f), At(0, y0 + 0.56f, 0.012f)));                         // the chest's swell
        x.Gold.Add(T(new(0.008f, 0.12f, 0.01f), At(0, y0 + 0.55f, 0.07f)));                              // its ridge
        x.GoldCyl.Add(T(new(0.08f, 0.04f, 0.08f), At(0, y0 + 0.66f, 0)));
        // the great helm: a drum, a domed top, the visor's slits and breaths, a crest of plume
        x.GoldCyl.Add(T(new(0.085f, 0.1f, 0.09f), At(0, y0 + 0.73f, 0)));
        x.GoldBall.Add(T(new(0.085f, 0.06f, 0.09f), At(0, y0 + 0.78f, 0)));
        x.Iron.Add(T(new(0.07f, 0.008f, 0.01f), At(0, y0 + 0.745f, 0.044f)));
        for (int i = -2; i <= 2; i++) x.Iron.Add(T(new(0.005f, 0.004f, 0.01f), At(i * 0.012f, y0 + 0.715f, 0.044f)));
        x.Gold.Add(T(new(0.006f, 0.09f, 0.012f), At(0, y0 + 0.73f, 0.046f)));                            // the nasal ridge
        for (int i = 0; i < 6; i++) x.Tinted.Add((T(new(0.02f, 0.05f, 0.03f), At(0, y0 + 0.83f + i * 0.004f, -0.03f + i * 0.015f), new Basis(Vector3.Right, 0.3f + i * 0.2f)), red));   // plume
        // the cape: folds falling from the shoulders behind, flaring to the ground
        for (int i = -3; i <= 3; i++)
        {
            float u = i / 3f;
            x.Tinted.Add((T(new(0.045f, 0.56f, 0.015f), At(u * 0.11f, y0 + 0.34f, -0.08f - MathF.Abs(u) * 0.02f - (i % 2 == 0 ? 0.008f : 0)), new Basis(Vector3.Right, 0.1f) * new Basis(Vector3.Forward, u * 0.12f)), i % 2 == 0 ? red : red.Darkened(0.25f)));
        }
        // the great sword planted before him: blade, fuller, cross-guard, grip, pommel
        x.Gold.Add(T(new(0.03f, 0.4f, 0.008f), At(0, y0 + 0.2f, 0.12f)));
        x.Iron.Add(T(new(0.006f, 0.34f, 0.009f), At(0, y0 + 0.22f, 0.12f)));
        x.Gold.Add(T(new(0.16f, 0.018f, 0.02f), At(0, y0 + 0.4f, 0.12f)));
        foreach (int sd in new[] { -1, 1 }) x.GoldBall.Add(T(Vector3.One * 0.022f, At(sd * 0.08f, y0 + 0.4f, 0.12f)));
        x.Tinted.Add((T(new(0.016f, 0.06f, 0.016f), At(0, y0 + 0.44f, 0.12f)), Hx("#4a2a14")));
        x.GoldBall.Add(T(Vector3.One * 0.03f, At(0, y0 + 0.48f, 0.12f)));
        // the kite shield slung at his left side: a face, a rim, a boss and a red cross
        var sb = new Basis(Vector3.Up, -0.5f);
        x.GoldCyl.Add(T(new(0.17f, 0.012f, 0.22f), At(-0.15f, y0 + 0.4f, 0.03f), sb * new Basis(Vector3.Forward, Mathf.Pi / 2)));
        x.Tinted.Add((T(new(0.005f, 0.16f, 0.03f), At(-0.157f, y0 + 0.4f, 0.03f), sb), red));
        x.Tinted.Add((T(new(0.005f, 0.03f, 0.12f), At(-0.157f, y0 + 0.43f, 0.03f), sb), red));
        x.GoldBall.Add(T(Vector3.One * 0.035f, At(-0.165f, y0 + 0.43f, 0.03f)));
    }

    /// A curtain of light: a few soft vertical streaks falling to the floor, brightest at the floor and fading upward,
    /// gently pulsing.
    void LCurtain(Node3D grp, Vector3 p, float yaw, float phase)
    {
        var m = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float phase = 0.0;
void fragment() {
  float streak = w3n(vec2(UV.x * 14.0 + phase, TIME * 0.15)) * 0.7 + w3n(vec2(UV.x * 40.0, phase)) * 0.3;
  float side = exp(-pow((UV.x - 0.5) * 4.2, 2.0));
  float fall = smoothstep(0.0, 0.75, UV.y) * smoothstep(1.0, 0.82, UV.y);
  float pulse = 0.8 + 0.2 * sin(TIME * 1.3 + phase);
  ALBEDO = vec3(1.0, 0.84, 0.5) * (0.55 + 0.45 * streak) * side * fall * pulse * 0.75;
}", ("phase", phase));
        Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.0f, 2.8f) }, MaterialOverride = m, Position = new Vector3(p.X, CG + 1.3f, p.Z), Rotation = new Vector3(0, yaw, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, grp.GetParent());
    }
}
