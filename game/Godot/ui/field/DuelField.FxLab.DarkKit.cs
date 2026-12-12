using Godot;

namespace PoC.Game.UI;

/// DARK worlds (2026-11-27, lab rows 712+), take 2. The locked paintings set the quality bar, not the layout: each
/// world is its own idea, its detail packed close round the table (the camera sees little else), and something in it
/// always moves (claws flexing, lava running, eyes looking and blinking, a spider walking, water rippling, a dragon
/// breathing). Shared pieces: tubes along a curve that can sway, fire, lava ribbons, mist, great surfaces.
public partial class DuelField
{
    // ---------------------------------------------------------------- shared

    static List<Vector3> DBez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int n = 24)
    {
        var l = new List<Vector3>();
        for (int i = 0; i <= n; i++) { float t = i / (float)n, u = 1 - t; l.Add(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d); }
        return l;
    }

    /// A tube along pts, radius rad(t); UV.x round it (0..1), UV.y along it (0..1).
    static ArrayMesh DTube(IList<Vector3> pts, Func<float, float> rad, int seg = 14)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        int n = pts.Count;
        var t0 = (pts[1] - pts[0]).Normalized();
        var nrm = t0.Cross(MathF.Abs(t0.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        for (int i = 0; i < n; i++)
        {
            var tg = (pts[Math.Min(i + 1, n - 1)] - pts[Math.Max(i - 1, 0)]).Normalized();
            nrm = (nrm - tg * nrm.Dot(tg)).Normalized();
            var bin = tg.Cross(nrm);
            float t = i / (float)(n - 1), r = rad(t);
            for (int j = 0; j <= seg; j++)
            {
                float a = j * Mathf.Tau / seg;
                var dir = nrm * MathF.Cos(a) + bin * MathF.Sin(a);
                st.SetNormal(dir); st.SetUV(new Vector2(j / (float)seg, t)); st.AddVertex(pts[i] + dir * r);
            }
        }
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * (seg + 1) + j, b = a + seg + 1;
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(a + 1);
                st.AddIndex(a + 1); st.AddIndex(b); st.AddIndex(b + 1);
            }
        return st.Commit();
    }

    MeshInstance3D DAdd(Node3D parent, Mesh m, Material mat, bool shadow = true)
    {
        var mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(mi); return mi;
    }

    /// A great surface (abyss, lava sea, water, mist): `body` is its shader after the header.
    MeshInstance3D DSurface(float y, string head, string body, int sub = 0, params (string, Variant)[] u)
    {
        var m = Shade("shader_type spatial;\n" + head + "\n" + W3Noise + "\nvarying vec3 wp;\n" + body, u);
        var q = Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(70, 56), SubdivideWidth = sub, SubdivideDepth = sub }, MaterialOverride = m, Position = new Vector3(0, y, -3), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        return q;
    }

    /// Drifting mist in a layer at y: soft, moving, its colour.
    void DMist(float y, Color col, float alpha, float cover, float speed = 1f)
    {
        DSurface(y, "render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;", @"
uniform vec3 col : source_color;
uniform float alpha = 0.5;
uniform float cover = 0.4;
uniform float speed = 1.0;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.35;
  float n = w3fbm(p + vec2(TIME * 0.05, TIME * 0.02) * speed) * 0.6 + w3fbm(p * 2.3 - vec2(TIME * 0.04, -TIME * 0.03) * speed) * 0.4;
  ALBEDO = col * (0.8 + 0.4 * n); ALPHA = smoothstep(cover, cover + 0.35, n) * alpha;
}", 0, ("col", col), ("alpha", alpha), ("cover", cover), ("speed", speed));
    }

    /// A tongue of fire on a fixture at p (world-ground coords): a flickering billboard flame and its light.
    void DFire(Vector3 p, float size, Color col)
    {
        var m = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color;
uniform float seed = 0.0;
void vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }
void fragment() {
  vec2 q = UV * 2.0 - 1.0; q.y = -q.y;
  float n = w3fbm(vec2(q.x * 2.2 + seed, q.y * 1.6 - TIME * 3.0));
  float body = length(vec2(q.x * (1.6 + q.y * 1.2), (q.y + 0.55) * 0.75));
  float shape = smoothstep(0.85, 0.15, body + (n - 0.5) * 0.7);
  vec3 c = mix(col, vec3(1.0, 0.92, 0.6), smoothstep(0.45, 0.95, shape));
  ALBEDO = c * shape * 1.5;
}", ("col", col), ("seed", (float)(p.X * 3.1f + p.Z)));
        var q = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(size, size * 1.7f) }, MaterialOverride = m, Position = p + new Vector3(0, CG + size * 0.7f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        q.Visible = false;
        After(1.9, () =>
        {
            if (!IsInstanceValid(q)) return;
            q.Visible = true;
            var l = Tmp(new OmniLight3D { Position = p + new Vector3(0, CG + size, 0), LightColor = col, LightEnergy = 0.9f, OmniRange = size * 6, OmniAttenuation = 1.3f, ShadowEnabled = false }, world);
            var tw = l.CreateTween().SetLoops();
            tw.TweenProperty(l, "light_energy", 1.2f, 0.13); tw.TweenProperty(l, "light_energy", 0.75f, 0.17); tw.TweenProperty(l, "light_energy", 1.05f, 0.11);
        });
    }

    /// Lava running along a ribbon: a bright core under a moving crust.
    ShaderMaterial DLavaMat(float speed = 0.5f) => Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled;\n" + W3Noise + @"
uniform float speed = 0.5;
void fragment() {
  float f = UV.y * 2.2 - TIME * speed;
  float crust = w3fbm(vec2(UV.x * 3.0, f));
  float e = abs(UV.x - 0.5) * 2.0;
  vec3 hot = mix(vec3(1.0, 0.5, 0.1), vec3(0.8, 0.18, 0.02), e);
  vec3 c = mix(hot, vec3(0.12, 0.03, 0.01), smoothstep(0.52, 0.68, crust) * (0.4 + 0.6 * e));
  ALBEDO = c * 0.75 * (0.85 + 0.25 * sin(TIME * 2.0 + UV.y * 5.0));
}", ("speed", speed));

    /// Sways a node to and fro (degrees), forever.
    static void DSwing(Node3D n, Vector3 deg, float period, float delay = 0)
    {
        var r0 = n.RotationDegrees;
        var tw = n.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        if (delay > 0) tw.TweenInterval(delay);
        tw.TweenProperty(n, "rotation_degrees", r0 + deg, period / 2); tw.TweenProperty(n, "rotation_degrees", r0 - deg * 0.4f, period / 2);
    }

    /// Sway for tube shaders: the far end of the tube moves most.
    const string DSway = @"
uniform float sway = 0.0;
uniform float sway_speed = 1.0;
uniform float phase = 0.0;
uniform vec3 sway_dir = vec3(1.0, 0.0, 0.0);
void vertex() { VERTEX += sway_dir * sin(TIME * sway_speed + phase + UV.y * 2.5) * sway * UV.y * UV.y; }
";

    /// Horn and claw: dark at the root, red, paling to the tip; growth rings, grooves, gloss.
    const string DHornShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + DSway + @"
uniform vec3 base : source_color = vec3(0.14, 0.02, 0.04);
uniform vec3 mid : source_color = vec3(0.55, 0.06, 0.1);
uniform vec3 tip : source_color = vec3(0.85, 0.42, 0.42);
void fragment() {
  float t = UV.y;
  vec3 c = t < 0.6 ? mix(base, mid, t / 0.6) : mix(mid, tip, (t - 0.6) / 0.4);
  float ring = smoothstep(0.0, 0.25, abs(fract(t * 26.0 + w3n(UV * vec2(4.0, 30.0)) * 0.4) - 0.5));
  float groove = 0.8 + 0.2 * sin(UV.x * 6.2832 * 9.0 + t * 3.0);
  c *= mix(0.5, 1.0, ring) * groove * (0.85 + 0.25 * w3fbm(UV * vec2(6.0, 40.0)));
  ALBEDO = c; ROUGHNESS = 0.25; SPECULAR = 0.75;
}";

    /// Bone: pale, ribbed, cracked, stained dark in its grooves.
    const string DBoneShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + DSway + @"
uniform vec3 col : source_color = vec3(0.62, 0.6, 0.48);
uniform float rib = 18.0;
void fragment() {
  float r = abs(fract(UV.y * rib) - 0.5);
  float fl = 0.72 + 0.28 * pow(abs(sin(UV.x * 6.2832 * 6.0)), 0.6);
  vec3 c = col * (0.6 + 0.45 * w3fbm(UV * vec2(5.0, 25.0))) * fl * mix(0.4, 1.0, smoothstep(0.0, 0.2, r));
  c *= 1.0 - smoothstep(0.03, 0.0, abs(w3n(UV * vec2(12.0, 60.0)) - 0.5)) * 0.55;
  c = mix(c, c * vec3(0.55, 0.45, 0.3), smoothstep(0.55, 0.8, w3fbm(UV * vec2(3.0, 9.0) + 4.0)));
  ALBEDO = c; ROUGHNESS = 0.6; SPECULAR = 0.35;
}";

    /// Bark: deep twisting grooves, lichen.
    /// Basalt spires: jagged faces, strata, cracks glowing with heat that grows toward the lava.
    const string DSpireShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
varying vec3 wp;
varying vec3 lp;
void vertex() {
  lp = VERTEX;
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float n = w3fbm(vec2(atan(VERTEX.z, VERTEX.x) * 1.6 + w.x * 0.7, w.y * 1.3 + w.z * 0.5));
  VERTEX.xz *= 0.7 + 0.65 * n;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  float a = atan(lp.z, lp.x);
  float strata = w3fbm(vec2(wp.y * 5.0 + a, a * 0.5));
  vec3 c = vec3(0.12, 0.1, 0.09) * (0.55 + 0.7 * strata) * (0.8 + 0.3 * w3n(wp.xz * 20.0 + wp.y * 10.0));
  float heat = smoothstep(-1.2, -3.6, wp.y);
  float crack = smoothstep(0.035, 0.0, abs(w3fbm(vec2(a * 3.0, wp.y * 2.2)) - 0.5));
  vec3 em = vec3(1.0, 0.33, 0.05) * crack * (0.15 + 1.4 * heat) + vec3(1.0, 0.3, 0.05) * heat * 0.3;
  ALBEDO = c; EMISSION = em; ROUGHNESS = 0.85;
}";

/// Snakeskin: olive scales in rows, a chain of dark diamonds down the back, a pale belly.
    const string DSnakeShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float len = 3.0;
void fragment() {
  vec2 q = vec2(UV.x * 20.0, UV.y * len * 40.0); float row = floor(q.y); q.x += mod(row, 2.0) * 0.5;
  vec2 f = fract(q); float sc = smoothstep(0.5, 0.3, length(f - vec2(0.5, 0.65)));
  float back = abs(fract(UV.x + 0.25) - 0.5) * 2.0;
  float dia = step(abs(fract(UV.y * len * 6.0) - 0.5) * 1.6 + back * 1.2, 0.55);
  float belly = smoothstep(0.55, 0.8, back);
  vec3 c = vec3(0.26, 0.32, 0.12) * (0.7 + 0.4 * w3n(q * 0.3));
  c = mix(c, vec3(0.06, 0.07, 0.03), dia * 0.85);
  c = mix(c, vec3(0.62, 0.58, 0.38), belly);
  c *= 0.75 + 0.35 * sc;
  ALBEDO = c; ROUGHNESS = 0.3; SPECULAR = 0.6;
}";

    const string DBarkShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + DSway + @"
uniform vec3 col : source_color = vec3(0.4, 0.36, 0.32);
uniform float twist = 2.0;
uniform float len = 4.0;
void fragment() {
  vec2 q = vec2(UV.x * 8.0 + UV.y * twist, UV.y * len * 3.0);
  float g = abs(w3fbm(vec2(q.x * 2.0, q.y * 0.35)) - 0.5);
  vec3 c = col * (0.45 + 0.7 * smoothstep(0.0, 0.2, g)) * (0.85 + 0.25 * w3n(q * vec2(6.0, 2.0)));
  c = mix(c, vec3(0.42, 0.48, 0.34), smoothstep(0.62, 0.78, w3fbm(q * 0.5 + 3.0)) * 0.5);
  ALBEDO = c; ROUGHNESS = 0.9;
}";

    static ShaderMaterial DMat(string sh, Random r, float sway, Vector3 dir, params (string, Variant)[] u)
    {
        var l = new List<(string, Variant)>(u) { ("sway", sway), ("phase", (float)r.NextDouble() * 6.28f), ("sway_dir", dir), ("sway_speed", 0.6f + (float)r.NextDouble() * 0.6f) };
        return Shade(sh, l.ToArray());
    }

    /// A pair of glowing eyes that blink now and then.
    void DEyesGlow(Node3D parent, Vector3 p, Vector3 face, float s, Color col, Random r)
    {
        var piv = new Node3D { Position = p }; parent.AddChild(piv);
        var side = face.Cross(Vector3.Up).Normalized();
        if (side.LengthSquared() < 0.01f) side = Vector3.Right;
        var m = W3M(col.Darkened(0.7f), 0.3f, 0, col, 4f);
        foreach (int sd in new[] { -1, 1 })
            piv.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 6 }, MaterialOverride = m, Position = side * sd * s * 0.9f, Scale = new Vector3(s, s * 0.35f, s * 0.6f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var tw = piv.CreateTween().SetLoops();
        tw.TweenInterval(2 + r.NextDouble() * 4);
        tw.TweenProperty(piv, "scale", new Vector3(1, 0.05f, 1), 0.09); tw.TweenProperty(piv, "scale", Vector3.One, 0.12);
    }

    void DLight(Vector3 p, Color c, float e, float range, bool pulse = false)
    {
        After(0, () =>
        {
            if (!IsInstanceValid(world)) return;
            var l = Tmp(new OmniLight3D { Position = p + new Vector3(0, CG, 0), LightColor = c, LightEnergy = e, OmniRange = range, OmniAttenuation = 1.2f, ShadowEnabled = false }, world);
            if (pulse) { var tw = l.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); tw.TweenProperty(l, "light_energy", e * 0.4f, 1.6); tw.TweenProperty(l, "light_energy", e, 1.6); }
        });
    }

    // ---------------------------------------------------------------- Yami

    /// The grip of the dark: the table on an obsidian dais cut with a glowing sigil, a thin ledge of broken obsidian
    /// round it, then the drop into a churning pit of shadow; claws of every size rise from the pit and slowly flex,
    /// curling over the ledge; shadow tendrils writhe across it; eyes open and blink in the dark; sparks drift up.
    void CYami(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.2f);
        Vector2 Rim(float a) => LRim(a, 5.05f, 4.95f, 3.95f, 3.7f, 11);
        LIsle(Rim, 7f, "#1a141c", "#2a1620", "#06030a", 16, 0.9f, new Color(0.85f, 0.1f, 0.5f));
        var sig = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled;\nvoid fragment() { ALBEDO = vec3(0.95, 0.15, 0.55) * (0.6 + 0.4 * sin(TIME * 1.4 + UV.y * 0.8)); }");
        foreach (float g in new[] { 0.06f, 0.2f })
        {
            var ring = new List<Vector2>(); for (int i = 0; i < 160; i++) ring.Add(SE(-Mathf.Pi + Mathf.Tau * i / 160, ell.X + g, ell.Y + g));
            CRibbon(ring, 0.03f, LG + 0.008f, sig, true);
        }
        var runes = new List<Transform3D>();
        for (int i = 0; i < 64; i++) { float a = -Mathf.Pi + Mathf.Tau * i / 64; var q = SE(a, ell.X + 0.13f, ell.Y + 0.13f); var t = SE(a + 0.01f, ell.X, ell.Y) - SE(a - 0.01f, ell.X, ell.Y); runes.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X) + (i % 3) * 0.6f) * Basis.FromScale(new Vector3(0.07f, 0.004f, 0.012f + (i % 2) * 0.03f)), new(q.X, 0.006f, q.Y))); }
        W3Many(grp, new BoxMesh(), W3M(Hx("#300818"), 0.3f, 0, Hx("#ff2a90"), 2.2f), runes, false);
        var shard = new List<Transform3D>();
        for (int i = 0; i < 260; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 0.9f, 0.99f); if (SEd(q.X, q.Y, ell.X + 0.3f, ell.Y + 0.3f) < 1) continue;
            float h = Rf(r, 0.06f, 0.35f) * (q.Y > 3.3f ? 0.5f : 1); var o = new Vector3(q.X, 0, q.Y).Normalized();
            shard.Add(new Transform3D(new Basis(o.Cross(Vector3.Up).Normalized(), -Rf(r, 0.1f, 0.6f)) * Basis.FromScale(new Vector3(h * 0.4f, h, h * 0.3f)), new Vector3(q.X, h * 0.35f, q.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 4, Rings = 1 }, W3M(Hx("#120a14"), 0.08f, 0.3f), shard);
        float[] at = { 2.6f, 2.95f, -2.95f, -2.5f, -2.1f, -1.7f, -1.3f, -0.9f, -0.45f, 0.05f, 0.45f, 0.85f, 1.25f, 1.95f, 2.3f };
        foreach (float a0 in at)
        {
            float a = a0 + Rf(r, -0.06f, 0.06f);
            var rim = Rim(a); var o = new Vector3(rim.X, 0, rim.Y).Normalized(); var flat = new Vector3(rim.X, 0, rim.Y);
            bool front = MathF.Sin(a) > 0.55f, left = MathF.Cos(a) < -0.85f;
            float H = front ? Rf(r, 0.55f, 0.85f) : left ? Rf(r, 2.4f, 3.0f) : Rf(r, 1.3f, 2.3f), rad = left ? 0.5f : front ? 0.26f : Rf(r, 0.32f, 0.45f);
            var root = flat + o * 0.5f + Vector3.Down * 2.5f;
            var piv = new Node3D { Position = root }; grp.AddChild(piv);
            var side = Vector3.Up.Cross(o) * Rf(r, -0.35f, 0.35f);
            var p1 = o * 0.35f + Vector3.Up * (2.5f + H * 0.6f) + side;
            var p2 = -o * 0.15f + Vector3.Up * (2.5f + H * 1.1f) + side * 1.4f;
            var p3 = -o * (front ? 0.75f : 1.05f) + Vector3.Up * (2.5f + H * 0.7f) + side * 1.8f;
            DAdd(piv, DTube(DBez(Vector3.Zero, p1, p2, p3, 32), t => rad * MathF.Pow(1 - t, 0.8f) * (1 + 0.12f * MathF.Max(0, MathF.Sin(t * 22))) + 0.004f, 16), Shade(DHornShader));
            DSwing(piv, o.Cross(Vector3.Up).Normalized() * Rf(r, 4f, 7f), Rf(r, 3.5f, 6f), (float)r.NextDouble() * 2);
        }
        for (int i = 0; i < 14; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); if (MathF.Sin(a) > 0.7f) continue;
            var q = Rim(a); var o = new Vector3(q.X, 0, q.Y).Normalized(); var e = new Vector3(q.X, 0, q.Y);
            var tside = Vector3.Up.Cross(o) * Rf(r, -0.5f, 0.5f);
            var pts = DBez(e + o * 0.4f + Vector3.Down * 0.6f, e + o * 0.1f + Vector3.Up * 0.15f, e - o * 0.25f + tside + Vector3.Up * 0.06f, e - o * Rf(r, 0.45f, 0.7f) + tside * 1.6f + Vector3.Up * 0.03f, 20);
            DAdd(grp, DTube(pts, t => 0.06f * (1 - t) + 0.006f, 8), DMat(DHornShader, r, 0.06f, (Vector3.Up + tside.Normalized() * 0.5f).Normalized(), ("base", Hx("#0a0610")), ("mid", Hx("#2a0c28")), ("tip", Hx("#6a2050"))), false);
        }
        foreach (var (a, d) in new[] { (0.2f, 1.6f), (-0.5f, 1.9f), (1.0f, 1.2f), (-1.6f, 1.5f), (2.2f, 1.4f), (-2.6f, 1.7f), (0.7f, 2.3f) })
        { var q = Rim(a) * 1.08f; DEyesGlow(grp, new Vector3(q.X, -d, q.Y), -new Vector3(q.X, 0, q.Y).Normalized(), 0.07f, Hx("#ff2040"), r); }
        DSurface(LG - 6f, "render_mode unshaded;", @"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.12; float rr = length(p);
  float a = atan(p.y, p.x) + rr * 3.2 - TIME * 0.12;
  float sw = w3fbm(vec2(a * 2.0, rr * 3.0 - TIME * 0.1));
  ALBEDO = mix(vec3(0.004, 0.0, 0.008), vec3(0.2, 0.01, 0.1), smoothstep(0.5, 0.85, sw)) + vec3(0.6, 0.05, 0.3) * smoothstep(0.84, 0.95, sw) * 0.35;
}");
        DMist(LG - 1.6f, Hx("#3a0a30"), 0.75f, 0.42f, 2f);
        W3Particles(0, new Color(1f, 0.25f, 0.6f, 0.7f), 160, 4f, 0.35f, 0.025f, LG - 2.5f, LG - 0.5f, 0, null, Vector2.Zero, new Vector2(6.5f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        DLight(new Vector3(0, -1.5f, 0), Hx("#ff2a90"), 1.5f, 9f, true);
        CLand(16, "#1c161e", 16, "#241c26", ell, 14, "#261c24", false, 0.9f, new Color(0.85f, 0.1f, 0.5f));
    }

    // ---------------------------------------------------------------- Pandemonium

    /// The archfiends' forum: the table on a court of black-green stone ringed by a channel of running lava (stone
    /// curbs, bone braziers burning along it), the lava spilling through four sluices over the court's edge in falls;
    /// bone spires and flying buttresses rise out of the lava sea; on your left the horned gate, its skull's eyes
    /// burning; embers rise all round.
    void CPandemonium(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.3f, 3.15f);
        Vector2 Rim(float a) => LRim(a, 6.2f, 5.05f, 4.1f, 3.8f, 5);
        LIsle(Rim, 3.4f, "#2a2824", "#2a2a20", "#ff5a18", 17, 0.8f, new Color(1f, 0.4f, 0.08f));
        var lc = new List<Vector2>(); for (int i = 0; i < 200; i++) lc.Add(SE(-Mathf.Pi + Mathf.Tau * i / 200, ell.X + 0.3f, ell.Y + 0.3f));
        CRibbon(lc, 0.2f, LG + 0.004f, DLavaMat(0.35f), true);
        var k = new CCity { R = r, TrimColor = "#3a3a2c" };
        for (int i = 0; i < 200; i++)
            foreach (float g in new[] { 0.17f, 0.43f })
            {
                float a = -Mathf.Pi + Mathf.Tau * i / 200; var q = SE(a, ell.X + g, ell.Y + g); var t = SE(a + 0.02f, ell.X, ell.Y) - SE(a - 0.02f, ell.X, ell.Y);
                k.Trim.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X)) * Basis.FromScale(new Vector3(0.16f, 0.06f, 0.06f)), new(q.X, 0.03f, q.Y)));
            }
        foreach (float a in new[] { -0.55f, 0.6f, 2.55f, -2.55f })
        {
            var q0 = SE(a, ell.X + 0.3f, ell.Y + 0.3f); var q1 = Rim(a) * 1.02f;
            CRibbon(new List<Vector2> { q0, q1 }, 0.16f, LG + 0.006f, DLavaMat(0.6f));
            var m = new CMesh(); var o = new Vector3(q1.X, 0, q1.Y).Normalized(); var sd = Vector3.Up.Cross(o) * 0.1f; var b = new Vector3(q1.X, LG + 0.006f, q1.Y);
            for (int s = 0; s < 8; s++) { float y0 = -s * 0.45f, y1 = -(s + 1) * 0.45f; var c0 = b + Vector3.Up * y0 + o * (0.04f * s); var c1 = b + Vector3.Up * y1 + o * (0.04f * (s + 1)); m.Quad(c0 - sd, c0 + sd, c1 + sd, c1 - sd, new(0, -y0), new(1, -y0), new(1, -y1), new(0, -y1), o); }
            Tmp(new MeshInstance3D { Mesh = m.St.Commit(), MaterialOverride = DLavaMat(1.4f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * (i + 0.5f) / 8; if (AD(a, Mathf.Pi / 2) < 0.3f) continue;
            var q = SE(a, ell.X + 0.62f, ell.Y + 0.62f); var p = new Vector3(q.X, 0, q.Y);
            for (int j = 0; j < 3; j++) { float b = j * Mathf.Tau / 3; var dd = new Vector3(MathF.Cos(b), 0, MathF.Sin(b)); var f = p + dd * 0.14f; DAdd(grp, DTube(DBez(f, f + Vector3.Up * 0.12f - dd * 0.04f, p + Vector3.Up * 0.3f + dd * 0.02f, p + Vector3.Up * 0.42f + dd * 0.12f, 10), t => 0.02f, 6), W3M(Hx("#1c1814"), 0.45f, 0.6f)); }
            DAdd(grp, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.07f, Height = 0.08f, RadialSegments = 16 }, W3M(Hx("#2a2018"), 0.4f, 0.6f)).Position = p + Vector3.Up * 0.44f;
            DFire(p + Vector3.Up * 0.45f, 0.22f, Hx("#ff7020"));
        }
        var spires = new List<Transform3D>();
        for (int i = 0; i < 95; i++)
        {
            float aa = Rf(r, -Mathf.Pi, Mathf.Pi); var rq = Rim(aa) * Rf(r, 1.08f, 1.9f); float x = rq.X, z = rq.Y;
            if (z > 4.0f && r.NextDouble() < 0.7) continue;
            if (x < -5.0f && MathF.Abs(z) < 1.8f) continue;
            float H = Rf(r, 1.4f, 4.2f) * (z > 4 ? 0.4f : 1) + 3.6f, w = Rf(r, 0.35f, 0.85f);
            var tilt = new Basis(new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 0.14f)) * new Basis(Vector3.Up, Rf(r, 0, 6.28f));
            spires.Add(new Transform3D(tilt * Basis.FromScale(new Vector3(w, H, w * Rf(r, 0.7f, 1f))), new Vector3(x, -3.6f + H / 2, z)));
            if (r.NextDouble() < 0.6) { float h2 = H * Rf(r, 0.4f, 0.7f); spires.Add(new Transform3D(tilt * Basis.FromScale(new Vector3(w * 0.55f, h2, w * 0.5f)), new Vector3(x + Rf(r, -0.5f, 0.5f) * w, -3.6f + h2 / 2, z + Rf(r, -0.5f, 0.5f) * w))); }
        }
        var spireMesh = new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.5f, Height = 1, RadialSegments = 7, Rings = 14 };
        W3Many(grp, spireMesh, Shade(DSpireShader), spires);
        // the archfiends' gate on your left: two great basalt fangs leaning together, a horned skull keystone, fire bowls
        var gc = new Vector3(-5.45f, 0, 0f);
        var gate = new List<Transform3D>();
        var iron = W3M(Hx("#1c1814"), 0.45f, 0.6f);
        foreach (int sd in new[] { -1, 1 })
        {
            gate.Add(new Transform3D(new Basis(Vector3.Right, -sd * 0.2f) * Basis.FromScale(new Vector3(0.8f, 3.6f, 0.75f)), gc + new Vector3(0, 1.4f, sd * 1.0f)));
            gate.Add(new Transform3D(new Basis(Vector3.Right, -sd * 0.4f) * Basis.FromScale(new Vector3(0.45f, 1.8f, 0.45f)), gc + new Vector3(0.35f, 0.6f, sd * 1.45f)));
            var h0 = gc + new Vector3(0.15f, 2.75f, sd * 0.28f);
            DAdd(grp, DTube(DBez(h0, h0 + new Vector3(0.1f, 0.5f, sd * 0.5f), h0 + new Vector3(0.3f, 1.2f, sd * 0.7f), h0 + new Vector3(0.6f, 1.1f, sd * 0.4f), 20), t => 0.15f * (1 - t) + 0.005f, 14), Shade(DHornShader, ("base", Hx("#1a160e")), ("mid", Hx("#4a3c22")), ("tip", Hx("#c8b480"))));
            var fb = gc + new Vector3(0.85f, 0, sd * 1.35f);
            DAdd(grp, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.06f, Height = 0.6f, RadialSegments = 8 }, iron).Position = fb + Vector3.Up * 0.3f;
            DAdd(grp, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.08f, Height = 0.12f, RadialSegments = 16 }, iron).Position = fb + Vector3.Up * 0.62f;
            DFire(fb + Vector3.Up * 0.66f, 0.34f, Hx("#ff6a18"));
        }
        W3Many(grp, spireMesh, Shade(DSpireShader), gate);
        DAdd(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 14 }, Shade(DBoneShader, ("rib", 3f))).Transform = new Transform3D(Basis.FromScale(new Vector3(0.5f, 0.46f, 0.58f)), gc + new Vector3(0.12f, 2.7f, 0));
        var fangs = new List<Transform3D>();
        for (int i = -2; i <= 2; i++) fangs.Add(new Transform3D(new Basis(Vector3.Right, Mathf.Pi) * Basis.FromScale(new Vector3(0.05f, 0.16f, 0.05f)), gc + new Vector3(0.36f, 2.46f, i * 0.07f)));
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, W3M(Hx("#d0c8a8"), 0.4f), fangs);
        DEyesGlow(grp, gc + new Vector3(0.36f, 2.74f, 0), Vector3.Right, 0.07f, Hx("#ff5a10"), r);
        DLight(gc + new Vector3(0.6f, 2.7f, 0), Hx("#ff6a20"), 1.2f, 2.5f, true);
        var steps = new List<Transform3D>();
        for (int i = 0; i < 5; i++) steps.Add(CBox(gc + new Vector3(0.95f - i * 0.18f, 0.04f + i * 0.08f, 0), new(0.2f, 0.08f + i * 0.16f, 1.5f)));
        W3Many(grp, new BoxMesh(), Shade(CStreetShader, ("mode", 17), ("stone", Hx("#34302a")), ("wet_amt", -1f)), steps);
        CCommit(k, grp, Hx("#ff8040"));
        DSurface(LG - 3.5f, "render_mode unshaded;", @"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.45;
  float f = w3fbm(p + vec2(TIME * 0.06, TIME * 0.04));
  float cr = smoothstep(0.07, 0.0, abs(f - 0.5));
  float hot = smoothstep(0.5, 0.8, w3fbm(p * 0.55 - TIME * 0.05));
  ALBEDO = mix(vec3(0.09, 0.025, 0.01), vec3(1.0, 0.32, 0.04), clamp(cr * 0.9 + hot * 0.8, 0.0, 1.0)) + vec3(1.0, 0.75, 0.3) * cr * hot;
}");
        W3Particles(0, new Color(1f, 0.55f, 0.15f, 0.9f), 260, 3.5f, 0.6f, 0.02f, LG - 3f, LG - 0.5f, 0, null, Vector2.Zero, new Vector2(8f, 6f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(17, "#2a2824", 17, "#34302a", ell, 14, "#323628", false, 0.7f, new Color(1f, 0.4f, 0.08f));
    }

    // ---------------------------------------------------------------- Fallen Paradise

    /// Eden withered: the table on the old garden's terrace of pale marble, broken and heaved up by roots; the great
    /// dead tree on your left, limbs creaking in the wind, eyes blinking in its bark, a serpent coiled on a low limb,
    /// its head swaying; roots crawl over the terrace's edge; dead hedges, a dry fountain, fallen apples, ash drifting.
    void CFallenParadise(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var bark = Shade(DBarkShader);
        var k = new CCity { R = r, TrimColor = "#b8b2a6" };
        var tc = new Vector3(-5.2f, 0, -0.6f);
        var trunk = DBez(tc, tc + new Vector3(0.3f, 1.2f, 0.2f), tc + new Vector3(-0.3f, 2.2f, -0.2f), tc + new Vector3(0.1f, 3.3f, 0), 30);
        DAdd(grp, DTube(trunk, t => 0.62f * (1 - t * 0.55f) + 0.4f * MathF.Max(0, 0.18f - t) * 5, 22), Shade(DBarkShader, ("twist", 3f), ("len", 3.3f)));
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + 0.3f; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); DAdd(grp, DTube(DBez(tc + Vector3.Up * 0.6f, tc + d * 0.4f + Vector3.Up * 0.3f, tc + d * 0.8f + Vector3.Up * 0.05f, tc + d * 1.1f, 10), t => 0.22f * (1 - t * 0.8f), 10), bark); }
        void Limb(Vector3 a, Vector3 dir, float len, float rad, int depth)
        {
            var b = a + dir * len; var bend = new Vector3(Rf(r, -0.3f, 0.3f), Rf(r, 0, 0.3f), Rf(r, -0.3f, 0.3f)) * len;
            DAdd(grp, DTube(DBez(a, a + dir * len * 0.35f + bend, b - dir * len * 0.25f + bend, b, 10), t => rad * (1 - t * 0.7f) + 0.006f, depth > 1 ? 10 : 6), DMat(DBarkShader, r, 0.05f * (4 - depth), new Vector3(Rf(r, -1, 1), 0.3f, Rf(r, -1, 1)).Normalized()), depth > 1);
            if (depth == 0) return;
            for (int i = 0; i < 2 + (depth > 1 ? 1 : 0); i++) Limb(b, (dir + new Vector3(Rf(r, -0.9f, 0.9f), Rf(r, 0.1f, 0.6f), Rf(r, -0.9f, 0.9f))).Normalized(), len * Rf(r, 0.55f, 0.75f), rad * 0.55f, depth - 1);
        }
        var crown = trunk[^1];
        for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5 + Rf(r, -0.3f, 0.3f); Limb(crown - Vector3.Up * 0.2f, new Vector3(MathF.Cos(a), 0.65f, MathF.Sin(a)).Normalized(), Rf(r, 1.1f, 1.5f), 0.2f, 3); }
        for (int i = 0; i < 7; i++) { int ix = r.Next(6, 22); var pc = trunk[ix]; float a = Rf(r, -1.0f, 1.0f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); float rr = 0.62f * (1 - ix / 30f * 0.55f); DEyesGlow(grp, pc + d * (rr + 0.01f), d, 0.06f, Hx("#7aff40"), r); }
        // the serpent on a low limb: coiled round it (clear of the bark), its forepart hanging off the end, head raised
        // toward the table, tongue flicking
        var lb = tc + new Vector3(0.2f, 1.5f, 0.4f); var ld = new Vector3(0.8f, 0.25f, 0.55f).Normalized();
        float LimbR(float u) => 0.1f * (1 - u * 0.6f);
        DAdd(grp, DTube(DBez(lb, lb + ld * 0.6f, lb + ld * 1.2f + Vector3.Up * 0.04f, lb + ld * 1.7f + Vector3.Up * 0.06f, 14), t => LimbR(t), 12), bark);
        var ls = ld.Cross(Vector3.Up).Normalized(); var lu = ls.Cross(ld);
        var body = new List<Vector3>();
        for (int i = 0; i <= 70; i++)
        {
            float t = i / 70f, sAlong = 0.15f + t * 1.05f, a = t * Mathf.Tau * 2.6f;
            body.Add(lb + ld * sAlong + Vector3.Up * (0.04f * sAlong / 1.7f) + (ls * MathF.Cos(a) + lu * MathF.Sin(a)) * (LimbR(sAlong / 1.7f) + 0.052f));
        }
        var toT = new Vector3(-tc.X, 0, -tc.Z).Normalized();
        var hb = lb + ld * 1.45f + toT * 0.35f + Vector3.Up * 0.12f;
        var neck = DBez(body[^1], body[^1] + ld * 0.2f + Vector3.Down * 0.22f, hb - toT * 0.25f + Vector3.Down * 0.18f, hb, 16);
        body.AddRange(neck.Skip(1));
        var snakeM = Shade(DSnakeShader, ("len", 3.2f));
        DAdd(grp, DTube(body, t => 0.045f * MathF.Min(1, t * 12 + 0.3f) * (t > 0.9f ? 1 - (t - 0.9f) * 2.5f : 1), 10), snakeM);
        // the tail hanging under the limb
        var tail = DBez(body[0], body[0] + Vector3.Down * 0.1f - ld * 0.05f, body[0] + Vector3.Down * 0.25f - ld * 0.1f, body[0] + Vector3.Down * 0.38f - ld * 0.04f, 12);
        DAdd(grp, DTube(tail, t => 0.04f * (1 - t) + 0.004f, 8), snakeM);
        var hdir = (toT + Vector3.Up * 0.2f).Normalized();
        var hp = new Node3D { Position = hb }; grp.AddChild(hp);
        hp.Basis = Basis.LookingAt(hdir, Vector3.Up);
        var F = Vector3.Forward; var U = Vector3.Up; var S = Vector3.Right;
        DAdd(hp, DTube(DBez(-F * 0.04f, F * 0.04f + U * 0.01f, F * 0.11f + U * 0.005f, F * 0.16f - U * 0.01f, 10), t => 0.05f * (1 - t * 0.55f) + 0.012f * MathF.Sin(t * 3.14f), 12), snakeM);   // skull and snout
        DAdd(hp, DTube(DBez(F * 0.0f - U * 0.025f, F * 0.06f - U * 0.04f, F * 0.11f - U * 0.035f, F * 0.15f - U * 0.025f, 8), t => 0.028f * (1 - t * 0.5f), 8), snakeM);   // the jaw
        foreach (int sd in new[] { -1, 1 })
        {
            DAdd(hp, new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 10, Rings = 6 }, W3M(Hx("#2a2000"), 0.15f, 0, Hx("#ffcc10"), 2.5f), false).Position = S * sd * 0.04f + U * 0.022f + F * 0.05f;
            DAdd(hp, new BoxMesh { Size = new Vector3(0.004f, 0.022f, 0.004f) }, W3M(Hx("#000000"), 0.3f), false).Position = S * sd * 0.054f + U * 0.022f + F * 0.05f;   // the slit pupil
        }
        var tongue = new Node3D { Position = F * 0.15f - U * 0.012f }; hp.AddChild(tongue);
        var tm = W3M(Hx("#c01830"), 0.4f);
        DAdd(tongue, new BoxMesh { Size = new Vector3(0.006f, 0.004f, 0.06f) }, tm, false).Position = F * 0.03f;
        foreach (int sd in new[] { -1, 1 }) DAdd(tongue, new BoxMesh { Size = new Vector3(0.004f, 0.004f, 0.03f) }, tm, false).Transform = new Transform3D(new Basis(Vector3.Up, sd * 0.35f), F * 0.07f + S * sd * 0.006f);
        tongue.Scale = new Vector3(1, 1, 0.01f);
        var flick = tongue.CreateTween().SetLoops();
        flick.TweenInterval(1.5); for (int i = 0; i < 2; i++) { flick.TweenProperty(tongue, "scale", Vector3.One, 0.08); flick.TweenProperty(tongue, "scale", new Vector3(1, 1, 0.01f), 0.08); }
        DSwing(hp, new Vector3(6, 18, 0), 3.4f);
        // the terrace's heaved, broken marble edge
        var slabs = new List<Transform3D>();
        for (int i = 0; i < 140; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * i / 140; var q = SE(a, ell.X + 0.2f, ell.Y + 0.2f); var t = SE(a + 0.02f, ell.X, ell.Y) - SE(a - 0.02f, ell.X, ell.Y);
            float tilt = W3H(i, 3) < 0.35f ? Rf(r, 0.1f, 0.4f) : 0;
            slabs.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X)) * new Basis(Vector3.Right, tilt * (W3H(i, 5) < 0.5f ? 1 : -1)) * Basis.FromScale(new Vector3(0.22f, 0.05f, 0.34f)), new Vector3(q.X, 0.025f + tilt * 0.1f, q.Y)));
        }
        W3Many(grp, new BoxMesh(), Shade(CStreetShader, ("mode", 14), ("stone", Hx("#a8a49c")), ("wet_amt", -1f)), slabs);
        void Root(Vector3 a, Vector3 dir, float len, float rad, int depth)
        {
            var pts = new List<Vector3>(); var p = a; var d = dir;
            int n = (int)(len / 0.15f);
            for (int i = 0; i <= n; i++)
            {
                pts.Add(p + Vector3.Up * (rad * 0.5f + 0.03f));
                d = (d + new Vector3(Rf(r, -0.35f, 0.35f), 0, Rf(r, -0.35f, 0.35f))).Normalized();
                var np = p + d * 0.15f;
                if (SEd(np.X, np.Z, ell.X - 0.05f, ell.Y - 0.05f) < 1) { var o = new Vector3(np.X, 0, np.Z).Normalized(); d = (d + o * 1.4f).Normalized(); np = p + d * 0.15f; }
                p = np;
            }
            if (pts.Count < 3) return;
            DAdd(grp, DTube(pts, t => rad * (1 - t * 0.85f) + 0.005f, 8), DMat(DBarkShader, r, 0.025f, Vector3.Up), false);
            if (depth > 0) for (int i = 0; i < 2; i++) { int kx = r.Next(pts.Count / 3, pts.Count - 1); Root(pts[kx] - Vector3.Up * rad * 0.5f, (d + new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1))).Normalized(), len * 0.55f, rad * 0.6f, depth - 1); }
        }
        for (int i = 0; i < 8; i++) { float a = -1.0f + i * 0.3f + Rf(r, -0.1f, 0.1f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); Root(tc + d * 0.8f, d, Rf(r, 4f, 9f), Rf(r, 0.1f, 0.16f), 2); }
        var fc = new Vector3(4.6f, 0, 3.0f);
        k.TrimCyl.Add(CBox(fc + Vector3.Up * 0.08f, new(0.9f, 0.16f, 0.9f))); k.TrimCyl.Add(CBox(fc + Vector3.Up * 0.2f, new(0.18f, 0.25f, 0.18f)));
        k.Rock.Add(CBox(fc + new Vector3(0.1f, 0.18f, -0.1f), new(0.5f, 0.1f, 0.4f)));
        var dead = new List<Transform3D>(); var apples = new List<Transform3D>(); var grass = new List<Transform3D>();
        CScatter(k, 110, (x, z) => SEd(x, z, ell.X + 0.45f, ell.Y + 0.45f) > 1 && new Vector2(x - tc.X, z - tc.Z).Length() > 1.3f, p =>
        {
            double v = r.NextDouble();
            if (v < 0.4) for (int i = 0; i < 4; i++) { float cr = Rf(r, 0.06f, 0.13f); dead.Add(CBox(p + new Vector3(Rf(r, -0.12f, 0.12f), cr * 0.6f, Rf(r, -0.12f, 0.12f)), new Vector3(cr * 2, cr * 1.5f, cr * 2))); }
            else if (v < 0.6) CRubble(k, p);
            else for (int i = 0; i < 6; i++) grass.Add(new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 0.5f)) * Basis.FromScale(new Vector3(0.01f, Rf(r, 0.08f, 0.18f), 0.01f)), p + new Vector3(Rf(r, -0.06f, 0.06f), 0.05f, Rf(r, -0.06f, 0.06f))));
        });
        for (int i = 0; i < 9; i++) { var q = SE(Rf(r, -Mathf.Pi, Mathf.Pi), ell.X + Rf(r, 0.5f, 1.0f), ell.Y + Rf(r, 0.4f, 0.8f)); apples.Add(CBox(new Vector3(q.X, 0.05f, q.Y), Vector3.One * Rf(r, 0.09f, 0.12f))); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 14, Rings = 8 }, Shade(CLeafShader, ("leaf", Hx("#5a4a3a")), ("flowers", 0f)), dead);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, W3M(Hx("#a0101a"), 0.25f, 0.05f), apples);
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 }, W3M(Hx("#7a6a4a"), 0.9f), grass);
        CCommit(k, grp, Hx("#c0c8b0"));
        DMist(LG + 0.25f, Hx("#4a3a60"), 0.35f, 0.5f, 1.5f);
        W3Particles(1, new Color(0.75f, 0.72f, 0.7f, 0.6f), 260, 6f, 0.25f, 0.018f, LG + 0.1f, LG + 3f, 0, new Vector3(0.3f, -1, 0.1f), Vector2.Zero, new Vector2(7f, 5.5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(14, "#5e5a54", 18, "#8a857c", ell, 14, "#9a968e");
    }

    // ---------------------------------------------------------------- Dark Sanctuary

    const string DEyeShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform vec3 iris : source_color = vec3(0.95, 0.45, 0.08);
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  vec3 d = normalize(lp);
  float z = d.z, ir = length(d.xy);
  vec3 c = vec3(0.93, 0.86, 0.82) * (0.7 + 0.3 * z);
  float vein = smoothstep(0.03, 0.0, abs(w3fbm(d.xy * 5.0 + d.z * 4.0) - 0.5)) * smoothstep(0.85, 0.2, z);
  c = mix(c, vec3(0.65, 0.05, 0.06), vein * 0.9);
  c = mix(c, vec3(0.7, 0.35, 0.35), smoothstep(0.3, -0.4, z) * 0.6);
  vec3 em = vec3(0.0);
  if (z > 0.0 && ir < 0.46) {
    float rr = ir / 0.46, a = atan(d.y, d.x);
    float fib = 0.65 + 0.35 * w3n(vec2(a * 14.0, rr * 5.0)) + 0.15 * sin(a * 60.0);
    c = mix(iris * 1.2, iris * 0.35, rr) * fib;
    c = mix(c, vec3(0.05, 0.01, 0.0), smoothstep(0.85, 0.98, rr));
    em = iris * 0.4 * (1.0 - rr);
    float slit = abs(d.x) - 0.07 * (1.0 - pow(d.y / 0.42, 2.0));
    if (slit < 0.0 && abs(d.y) < 0.42) { c = vec3(0.01); em = vec3(0.0); }
  }
  ALBEDO = c; ROUGHNESS = 0.05; SPECULAR = 1.0; EMISSION = em;
}";

    /// Flesh: wet red folds, darker veins, a slow breath.
    const string DFleshShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
varying vec3 wp;
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float n = w3fbm(w.xz * 1.4 + w.y * 1.1);
  VERTEX += NORMAL * ((n - 0.45) * 0.45 + 0.04 * sin(TIME * 1.1 + w.x * 0.7 + w.z * 0.5));
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  float v = smoothstep(0.04, 0.0, abs(w3fbm(wp.xz * 2.2 + wp.y) - 0.5));
  vec3 c = vec3(0.5, 0.06, 0.06) * (0.6 + 0.5 * w3fbm(wp.xz * 3.0));
  c = mix(c, vec3(0.18, 0.0, 0.04), v * 0.8);
  ALBEDO = c; ROUGHNESS = 0.18; SPECULAR = 0.7; BACKLIGHT = vec3(0.4, 0.02, 0.02);
}";

    /// One great eye at p: the ball (its gaze roving), a glossy lens, two fleshy lids that blink.
    void DEye(Node3D parent, Vector3 p, Vector3 look, float s, Random r, Color iris)
    {
        var piv = new Node3D { Position = p }; parent.AddChild(piv);
        piv.Basis = new Basis(new Quaternion(Vector3.Back, look.Normalized()));
        var sock = DAdd(piv, new TorusMesh { InnerRadius = 0.48f * s, OuterRadius = 0.78f * s, Rings = 40, RingSegments = 14 }, Shade(DFleshShader), false);
        sock.RotationDegrees = new Vector3(90, 0, 0); sock.Position = new Vector3(0, 0, -0.08f * s); sock.Scale = new Vector3(1, 1.6f, 1);
        var ball = new Node3D(); piv.AddChild(ball);
        DAdd(ball, new SphereMesh { Radius = 0.5f * s, Height = s, RadialSegments = 36, Rings = 18 }, Shade(DEyeShader, ("iris", iris)), false);
        DAdd(ball, new SphereMesh { Radius = 0.51f * s, Height = 1.02f * s, RadialSegments = 36, Rings = 18 }, W3M(new Color(1, 1, 1, 0.08f), 0.0f, 0.2f, null, 1, true), false);
        var flesh = Shade(DFleshShader);
        foreach (int sd in new[] { -1, 1 })
        {
            var lid = new Node3D(); piv.AddChild(lid);
            var mi = DAdd(lid, new SphereMesh { Radius = 0.56f * s, Height = 0.56f * s, IsHemisphere = true, RadialSegments = 32, Rings = 10 }, flesh, false);
            mi.RotationDegrees = new Vector3(sd < 0 ? 180 : 0, 0, 0);
            var lashM = W3M(Hx("#120608"), 0.6f);
            for (int i = 0; i < 11; i++)
            {
                float a = 0.25f + i * 0.24f; var dir = new Vector3(MathF.Cos(a), sd * 0.7f, MathF.Sin(a)).Normalized();
                var lash = DAdd(lid, new CylinderMesh { TopRadius = 0, BottomRadius = 0.012f * s, Height = 0.16f * s, RadialSegments = 4 }, lashM, false);
                lash.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, dir)), new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 0.56f * s + dir * 0.07f * s);
            }
            lid.RotationDegrees = new Vector3(sd * -55, 0, 0);
            var tw = lid.CreateTween().SetLoops();
            tw.TweenInterval(2.5f + (float)r.NextDouble() * 3.5f);
            tw.TweenProperty(lid, "rotation_degrees", new Vector3(sd * -2, 0, 0), 0.1).SetTrans(Tween.TransitionType.Quad);
            tw.TweenProperty(lid, "rotation_degrees", new Vector3(sd * -55, 0, 0), 0.16).SetTrans(Tween.TransitionType.Quad);
        }
        var gaze = ball.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        for (int i = 0; i < 4; i++) { gaze.TweenInterval(0.6 + r.NextDouble() * 1.5); gaze.TweenProperty(ball, "rotation_degrees", new Vector3(Rf(r, -18, 18), Rf(r, -28, 28), 0), 0.35); }
    }

    /// The dark cathedral's forecourt: the table on black flagstones cut with a channel of blood-red light, the court's
    /// lip falling into a breathing sea of flesh where great eyes rove and blink; the cathedral on your left: a tall
    /// nave, twin spired towers, flying buttresses, pinnacles, a burning rose window.
    void CDarkSanctuary(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.2f);
        Vector2 Rim(float a) => LRim(a, 7.8f, 5.0f, 4.0f, 3.72f, 21);
        LIsle(Rim, 2.4f, "#24181a", "#1e1214", "#3a0608", 14, 0.55f, new Color(1f, 0.08f, 0.06f));
        var flesh = new List<Transform3D>();
        for (int i = 0; i < 700; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 1.0f, 2.6f); float s = Rf(r, 0.6f, 1.5f);
            flesh.Add(new Transform3D(Basis.FromScale(new Vector3(s * 1.3f, s * 0.6f, s * 1.3f)), new(q.X, Rf(r, -0.7f, -0.3f) - (q.Length() - Rim(a).Length()) * 0.15f, q.Y)));
        }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 }, Shade(DFleshShader), flesh, false);
        foreach (var ep in new Vector2[] { new(5.6f, -2.3f), new(5.65f, 0.4f), new(2.6f, -4.55f), new(-1.4f, -4.55f), new(3.9f, 4.15f), new(0.6f, 4.35f), new(-2.6f, 4.3f) })
        {
            var e = new Vector3(ep.X, 0.18f, ep.Y); var look = (new Vector3(0, 2.6f, 3.0f) - e).Normalized();
            DEye(grp, e, look, Rf(r, 0.95f, 1.2f), r, r.NextDouble() < 0.5 ? Hx("#f07010") : Hx("#d01818"));
        }
        // iron candle stands round the court, each with a cluster of burning candles
        var ironC = W3M(Hx("#16100e"), 0.4f, 0.6f); var wax = W3M(Hx("#d8ccb0"), 0.6f);
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * (i + 0.5f) / 10; if (MathF.Cos(a) < -0.8f) continue;
            var q = SE(a, ell.X + 0.42f, ell.Y + 0.42f); var cp = new Vector3(q.X, 0, q.Y);
            DAdd(grp, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.05f, Height = 0.7f, RadialSegments = 8 }, ironC).Position = cp + Vector3.Up * 0.35f;
            DAdd(grp, new TorusMesh { InnerRadius = 0.1f, OuterRadius = 0.12f, Rings = 16, RingSegments = 6 }, ironC).Position = cp + Vector3.Up * 0.7f;
            for (int j = 0; j < 3; j++) { float b = j * Mathf.Tau / 3; var cc = cp + new Vector3(MathF.Cos(b) * 0.11f, 0.76f, MathF.Sin(b) * 0.11f); DAdd(grp, new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.02f, Height = 0.12f, RadialSegments = 8 }, wax).Position = cc; }
            DFire(cp + Vector3.Up * 0.82f, 0.1f, Hx("#ff6030"));
        }
        var chan = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled;\nvoid fragment() { ALBEDO = vec3(0.9, 0.05, 0.04) * (0.55 + 0.45 * sin(TIME * 2.0 - UV.y * 3.0)); }");
        var cr = new List<Vector2>(); for (int i = 0; i < 160; i++) cr.Add(SE(-Mathf.Pi + Mathf.Tau * i / 160, ell.X + 0.12f, ell.Y + 0.12f));
        CRibbon(cr, 0.05f, LG + 0.006f, chan, true);
        var k = new CCity { R = r, LitScale = 0.9f, LitCol = Hx("#ff2a18"), TrimColor = "#2e2024", RoofKind = 1 };
        var wall = Hx("#2a1e24"); var roof = Hx("#1a1218");
        // the castle on your left: a great keep ringed by spired towers of many heights, a gothic hall, a curtain wall
        CHouse(k, -7.5f, -1.4f, -6.1f, 1.4f, 5, 1, 0, false, wall, roof, 0, false, 2);
        CRoundTower(k, -6.4f, 0f, 0.58f, 3.5f, wall, roof, 1, 2.2f, Hx("#5a0808"));
        foreach (var (tx, tz, tr, th, tch) in new[] { (-5.45f, -2.3f, 0.32f, 2.2f, 1.3f), (-5.4f, 2.3f, 0.32f, 2.0f, 1.2f), (-5.3f, -0.95f, 0.22f, 1.4f, 0.9f), (-5.3f, 0.95f, 0.22f, 1.5f, 0.95f), (-6.9f, -2.2f, 0.36f, 2.7f, 1.6f), (-6.9f, 2.2f, 0.34f, 2.4f, 1.4f), (-7.7f, 0f, 0.3f, 3.0f, 1.7f), (-6.1f, -1.55f, 0.2f, 3.0f, 1.3f), (-6.1f, 1.55f, 0.2f, 2.9f, 1.3f) })
        {
            CRoundTower(k, tx, tz, tr, th, wall, roof, 1, tch);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.Tau / 4 + 0.4f; k.DarkPin.Add(new Transform3D(Basis.FromScale(new Vector3(0.05f, 0.32f, 0.05f)), new(tx + MathF.Cos(a) * (tr + 0.03f), th + 0.16f, tz + MathF.Sin(a) * (tr + 0.03f)))); }
        }
        CBlock(k.Walls, -5.5f, -2.0f, -5.15f, 2.0f, 0, 0.95f, wall, 60, 1, 0, 2, 0.6f, 0.3f, 0.3f);
        for (float z = -1.95f; z <= 1.96f; z += 0.16f) k.Trim.Add(CBox(new(-5.32f, 1.0f, z), new(0.36f, 0.1f, 0.08f)));
        k.Dark.Add(CBox(new(-5.14f, 0.3f, 0), new(0.02f, 0.6f, 0.45f)));
        DLight(new Vector3(-4.9f, 0.4f, 0), Hx("#ff3020"), 0.8f, 1.6f, true);
        Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.62f, 0.62f) }, MaterialOverride = Shade("shader_type spatial;\nrender_mode unshaded;\nvoid fragment() { vec2 q = UV * 2.0 - 1.0; float r = length(q), a = atan(q.y, q.x); if (r > 1.0) discard; float lead = step(abs(fract(a / 6.2832 * 12.0) - 0.5), 0.06) + step(abs(r - 0.5), 0.04) + step(0.92, r); ALBEDO = mix(vec3(1.0, 0.15, 0.08) * (0.6 + 0.5 * (1.0 - r)), vec3(0.05), clamp(lead, 0.0, 1.0)) * (0.85 + 0.15 * sin(TIME * 1.5)); }"), Position = new Vector3(-5.81f, CG + 2.6f, 0), RotationDegrees = new Vector3(0, 90, 0) }, world);
        CCommit(k, grp, Hx("#ff4030"));
        DMist(LG - 0.15f, Hx("#4a0808"), 0.5f, 0.5f, 1.2f);
        DSurface(LG - 1.4f, "render_mode unshaded;", "void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\nvoid fragment() { ALBEDO = vec3(0.2, 0.015, 0.02) * (0.6 + 0.6 * w3fbm(wp.xz * 0.8)); }");
        CLand(14, "#24181a", 19, "#3a2024", ell, 14, "#281a1c", false, 0.6f, new Color(1f, 0.08f, 0.06f));
    }

    // ---------------------------------------------------------------- Spider Web

    void DThread(List<Transform3D> silk, List<Transform3D> dew, Random r, Vector3 a, Vector3 b, float w = 0.005f, float sag = 0)
    {
        int n = Math.Max(1, (int)((b - a).Length() / 0.15f));
        for (int k = 0; k < n; k++)
        {
            float t0 = k / (float)n, t1 = (k + 1) / (float)n;
            var p0 = a.Lerp(b, t0) + Vector3.Down * sag * 4 * t0 * (1 - t0); var p1 = a.Lerp(b, t1) + Vector3.Down * sag * 4 * t1 * (1 - t1); var d = p1 - p0;
            if (d.Length() < 0.004f) continue;
            silk.Add(new Transform3D(new Basis(new Quaternion(Vector3.Up, d.Normalized())) * Basis.FromScale(new Vector3(w, d.Length(), w)), (p0 + p1) / 2));
            if (r.NextDouble() < 0.4) dew.Add(CBox(p0.Lerp(p1, 0.5f) + Vector3.Down * 0.004f, Vector3.One * Rf(r, 0.008f, 0.016f)));
        }
    }

    /// An orb web: hub, spokes, frame, a spiral beaded with dew; returns its frame points.
    Vector3[] DOrbWeb(List<Transform3D> silk, List<Transform3D> dew, Random r, Vector3 c, Vector3 right, Vector3 up, float rad)
    {
        int spokes = 26; var rim = new Vector3[spokes];
        for (int i = 0; i < spokes; i++) { float a = i * Mathf.Tau / spokes + Rf(r, -0.04f, 0.04f); rim[i] = c + (right * MathF.Cos(a) + up * MathF.Sin(a)) * rad * Rf(r, 0.9f, 1.04f); }
        for (int i = 0; i < spokes; i++) { DThread(silk, dew, r, c, rim[i]); DThread(silk, dew, r, rim[i], rim[(i + 1) % spokes], 0.008f); }
        for (float t = 0.08f; t < 0.95f; t += 0.035f)
            for (int i = 0; i < spokes; i++) { int j = (i + 1) % spokes; DThread(silk, dew, r, c.Lerp(rim[i], t), c.Lerp(rim[j], t + 0.035f / spokes)); }
        // the hub: a little mat of silk
        for (int i = 0; i < 12; i++) { float a = i * 0.9f; DThread(silk, dew, r, c + (right * MathF.Cos(a) + up * MathF.Sin(a)) * 0.05f, c + (right * MathF.Cos(a + 2.4f) + up * MathF.Sin(a + 2.4f)) * 0.06f, 0.004f); }
        return rim;
    }

    /// Ties a web's frame to the world: points near a crystal run to its tip, low points run down to the ground, the top
    /// ones climb out of sight to the cave roof.
    void DAnchor(List<Transform3D> silk, List<Transform3D> dew, Random r, Vector3[] rim, Vector3 c, Vector3 up, float rad, Vector3[] tips)
    {
        for (int i = 0; i < rim.Length; i += 2)
        {
            var q = rim[i]; float v = (q - c).Dot(up) / rad;
            if (v < -0.55f) DThread(silk, dew, r, q, new Vector3(q.X + Rf(r, -0.2f, 0.2f), 0.01f, q.Z + Rf(r, -0.2f, 0.2f)), 0.007f);
            else if (v > 0.7f) DThread(silk, dew, r, q, q + up * 3.5f + Vector3.Up * 2f, 0.007f);
            else { var t = tips.OrderBy(tp => (tp - q).Length()).First(); DThread(silk, dew, r, q, t, 0.007f, 0.02f); }
        }
    }

    /// The spider's lair: a cave floor of dark earth and rock; violet crystal spires round the table with great orb
    /// webs hanging upright between them, beaded with dew; silk cocoons, egg sacs and old bones; the great spider
    /// paces on your left, legs stepping, eyes glowing; the crystals pulse.
    void CSpiderWeb(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.2f);
        var crys = new List<Transform3D>(); var silk = new List<Transform3D>(); var dew = new List<Transform3D>(); var rock = new List<Transform3D>(); var cocoon = new List<Transform3D>(); var eggs = new List<Transform3D>();
        var spots = new List<Vector3>();
        foreach (float a in new[] { -2.3f, -1.75f, -1.2f, -0.7f, -0.2f, 0.35f, 0.85f, 2.3f })
        {
            var q = SE(a, ell.X + 0.9f, ell.Y + 0.75f); var p = new Vector3(q.X, 0, q.Y); spots.Add(p);
            LCluster(crys, r, p, MathF.Sin(a) > 0.5f ? Rf(r, 0.45f, 0.6f) : Rf(r, 1.0f, 1.5f));
        }
        // the great web on your left, strung between two tall crystal spires, tied to the floor and up to the roof
        var gA = new Vector3(-5.65f, 0, -2.2f); var gB = new Vector3(-5.65f, 0, 1.9f);
        LCluster(crys, r, gA, 2.2f); LCluster(crys, r, gB, 2.0f);
        var gUp = new Vector3(0.24f, 1, 0).Normalized(); var gC = new Vector3(-5.5f, 1.55f, -0.15f);
        var gRim = DOrbWeb(silk, dew, r, gC, Vector3.Back, gUp, 1.5f);
        DAnchor(silk, dew, r, gRim, gC, gUp, 1.5f, new[] { gA + Vector3.Up * 1.9f, gA + Vector3.Up * 1.1f, gB + Vector3.Up * 1.7f, gB + Vector3.Up * 1.0f });
        // two smaller webs, on the right and behind, tied the same way
        var rC = new Vector3(5.35f, 0.95f, -0.4f); var rUp = new Vector3(-0.25f, 1, 0).Normalized();
        DAnchor(silk, dew, r, DOrbWeb(silk, dew, r, rC, Vector3.Back, rUp, 0.85f), rC, rUp, 0.85f, new[] { spots[3] + Vector3.Up * 1.0f, spots[4] + Vector3.Up * 1.0f, spots[5] + Vector3.Up * 0.8f });
        var bC = new Vector3(0.6f, 0.9f, -4.35f); var bUp = new Vector3(0, 1, 0.3f).Normalized();
        DAnchor(silk, dew, r, DOrbWeb(silk, dew, r, bC, Vector3.Right, bUp, 0.8f), bC, bUp, 0.8f, new[] { spots[1] + Vector3.Up * 1.0f, spots[2] + Vector3.Up * 1.0f });
        var k = new CCity { R = r, TrimColor = "#d8d0c0" };
        CScatter(k, 60, (x, z) => SEd(x, z, ell.X + 0.3f, ell.Y + 0.3f) > 1 && SEd(x, z, ell.X + 1.6f, ell.Y + 1.3f) < 1, p =>
        {
            double v = r.NextDouble();
            if (v < 0.3) cocoon.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * new Basis(Vector3.Forward, Mathf.Pi / 2 + Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(0.12f, Rf(r, 0.3f, 0.45f), 0.12f)), p + Vector3.Up * 0.06f));
            else if (v < 0.5) for (int i = 0; i < 9; i++) eggs.Add(CBox(p + new Vector3(Rf(r, -0.08f, 0.08f), Rf(r, 0.02f, 0.08f), Rf(r, -0.08f, 0.08f)), Vector3.One * Rf(r, 0.04f, 0.06f)));
            else if (v < 0.7) { for (int i = 0; i < 4; i++) k.Trim.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(Rf(r, 0.15f, 0.3f), 0.025f, 0.025f)), p + new Vector3(Rf(r, -0.1f, 0.1f), 0.015f, Rf(r, -0.1f, 0.1f)))); }
            else CRubble(k, p);
        });
        CScatter(k, 90, (x, z) => SEd(x, z, ell.X + 1.7f, ell.Y + 1.3f) > 1, p => { float h = Rf(r, 0.4f, 1.6f) * (p.Z > 3.5f ? 0.35f : 1); rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(h * 0.35f, h, h * 0.35f)), p + Vector3.Up * h * 0.5f)); });
        W3Many(grp, LCrystalMesh(), Shade(LCrystalShader, ("tint", Hx("#7a4ab8")), ("glow", 0.3f)), crys);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 4, Rings = 1 }, W3M(new Color(0.92f, 0.9f, 1f, 0.75f), 0.3f, 0, Hx("#a8a0c0"), 0.5f, true), silk, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 5 }, W3M(new Color(0.95f, 0.97f, 1f, 0.8f), 0.02f, 0.4f, Hx("#c0c8ff"), 0.8f, true), dew, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { float w = 0.75 + 0.25 * sin((lp.y * 3.0 + atan(lp.z, lp.x)) * 14.0) * sin((lp.y * 3.0 - atan(lp.z, lp.x)) * 11.0); ALBEDO = vec3(0.86, 0.84, 0.78) * w * (0.85 + 0.2 * w3n(lp.xz * 30.0)); ROUGHNESS = 0.7; BACKLIGHT = vec3(0.3); }"), cocoon);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, W3M(new Color(0.85f, 0.88f, 0.7f, 0.85f), 0.2f, 0, Hx("#506030"), 0.3f, true), eggs);
        W3Many(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.5f, Height = 1, RadialSegments = 9, Rings = 4 }, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 wp; void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\nvoid fragment() { ALBEDO = vec3(0.3, 0.22, 0.18) * (0.6 + 0.5 * w3fbm(vec2(atan(wp.z, wp.x) * 4.0, wp.y * 12.0))); ROUGHNESS = 0.6; }"), rock);
        // the spider, pacing on your left
        var nrm = new Vector3(gUp.Y, -gUp.X, 0);   // the web's face toward the table
        Vector3 OnWeb(float y, float z) => gC + gUp * ((y - gC.Y) / gUp.Y) + Vector3.Back * 0 + new Vector3(0, 0, z - gC.Z) + nrm * 0.08f;
        var sp = new Node3D { Position = OnWeb(1.0f, -0.4f) }; grp.AddChild(sp);
        sp.Basis = new Basis(Vector3.Back, nrm, gUp);
        var body = new Node3D { Position = Vector3.Up * 0.32f }; sp.AddChild(body);
        var chitin = Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec3 c = vec3(0.07, 0.05, 0.07) * (0.7 + 0.5 * w3fbm(lp.xz * 9.0)); float hg = step(abs(lp.x), 0.12 - abs(lp.z + 0.1) * 0.5) * step(abs(lp.z + 0.1), 0.2) * step(0.3, lp.y); c = mix(c, vec3(0.7, 0.04, 0.04), hg); ALBEDO = c; ROUGHNESS = 0.25; SPECULAR = 0.7; }");
        var abd = DAdd(body, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 14 }, chitin); abd.Position = new Vector3(0, 0.08f, -0.42f); abd.Scale = new Vector3(0.6f, 0.5f, 0.7f);
        var cep = DAdd(body, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 20, Rings = 12 }, chitin); cep.Scale = new Vector3(0.38f, 0.26f, 0.42f);
        DEyesGlow(body, new Vector3(0, 0.06f, 0.2f), Vector3.Back, 0.025f, Hx("#ff2020"), r);
        DEyesGlow(body, new Vector3(0, 0.09f, 0.17f), Vector3.Back, 0.018f, Hx("#ff2020"), r);
        foreach (int sd in new[] { -1, 1 }) DAdd(body, DTube(DBez(new Vector3(sd * 0.05f, -0.02f, 0.2f), new Vector3(sd * 0.06f, -0.08f, 0.26f), new Vector3(sd * 0.04f, -0.14f, 0.27f), new Vector3(sd * 0.02f, -0.18f, 0.24f), 6), t => 0.025f * (1 - t) + 0.003f, 6), W3M(Hx("#200808"), 0.3f));
        var legM = Shade(DHornShader, ("base", Hx("#0c080c")), ("mid", Hx("#1a121a")), ("tip", Hx("#3a2a30")));
        for (int i = 0; i < 4; i++)
            foreach (int sd in new[] { -1, 1 })
            {
                float z = 0.14f - i * 0.1f;
                var hip = new Node3D { Position = new Vector3(sd * 0.15f, 0, z) }; body.AddChild(hip);
                float spread = (i - 1.5f) * 0.45f;
                var d = new Vector3(sd * MathF.Cos(spread), 0, -MathF.Sin(spread));
                var knee = d * 0.42f + Vector3.Up * 0.3f; var foot = d * 0.95f + Vector3.Down * 0.32f;
                DAdd(hip, DTube(DBez(Vector3.Zero, d * 0.15f + Vector3.Up * 0.2f, knee, knee + d * 0.05f, 10), t => 0.035f, 8), legM);
                DAdd(hip, DTube(DBez(knee, knee + d * 0.25f, foot + Vector3.Up * 0.25f, foot, 12), t => 0.03f * (1 - t * 0.7f), 8), legM);
                DSwing(hip, new Vector3(sd * 7, (i % 2 == 0 ? 1 : -1) * 14, 0), 0.7f, i % 2 == 0 ? 0 : 0.35f);
            }
        var qWeb = sp.Quaternion;
        Quaternion Ground(Vector3 d) { d = d.Normalized(); return new Basis(Vector3.Up.Cross(d), Vector3.Up, d).GetRotationQuaternion(); }
        var walk = sp.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        void Go(Vector3 to, Quaternion q, float dur) { walk.TweenProperty(sp, "position", to, dur); walk.Parallel().TweenProperty(sp, "quaternion", q, MathF.Min(dur, 1.0f)); }
        Go(OnWeb(2.2f, 0.25f), qWeb, 5.5f); walk.TweenInterval(1.2);
        Go(OnWeb(0.35f, 0.3f), qWeb, 5.0f);
        Go(new Vector3(-4.95f, 0, 0.45f), Ground(Vector3.Back), 1.2f);            // down off the web onto the floor
        Go(new Vector3(-4.85f, 0, 2.3f), Ground(Vector3.Back), 4.0f); walk.TweenInterval(1.0);
        Go(new Vector3(-4.85f, 0, 2.25f), Ground(Vector3.Forward), 1.0f);
        Go(new Vector3(-4.9f, 0, -2.4f), Ground(Vector3.Forward), 7.5f); walk.TweenInterval(1.2);
        Go(new Vector3(-4.9f, 0, -2.35f), Ground(Vector3.Back), 1.0f);
        Go(new Vector3(-4.95f, 0, 0.45f), Ground(Vector3.Back), 4.5f);
        Go(OnWeb(0.35f, 0.3f), qWeb, 1.2f);                                        // up onto the web again
        Go(OnWeb(1.0f, -0.4f), qWeb, 3.0f); walk.TweenInterval(1.5);
        foreach (var p in spots) if (r.NextDouble() < 0.5) DLight(p + Vector3.Up * 0.6f, Hx("#a070ff"), 0.9f, 2.2f, true);
        CCommit(k, grp, Hx("#c0a0ff"));
        DMist(LG + 0.08f, Hx("#2a2034"), 0.4f, 0.5f, 0.6f);
        CLand(20, "#3a2a24", 20, "#4a3a2e", ell, 7, "#46362a");
    }

    // ---------------------------------------------------------------- Venom Swamp

    /// The table on an old plank deck on stilts over a black swamp: the water ripples, scummed with green, lily pads and
    /// rotting logs float, bubbles rise and burst, toxic pools glow; reeds and cattails sway round the deck; mossy dead
    /// trees stand in the water, moss swinging; poison-green lanterns flicker on the deck's posts; mist creeps.
    void CVenomSwamp(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new CCity { R = r, TrimColor = "#4a3a28" };
        var posts = new List<Transform3D>(); var beams = new List<Transform3D>();
        var deck = ell + new Vector2(0.35f, 0.3f);
        for (int i = 0; i < 44; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * i / 44; var q = SE(a, deck.X, deck.Y); var q2 = SE(a + Mathf.Tau / 44, deck.X, deck.Y); var d = q2 - q;
            beams.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-d.Y, d.X)) * Basis.FromScale(new Vector3(d.Length() + 0.02f, 0.14f, 0.12f)), new Vector3((q.X + q2.X) / 2, -0.08f, (q.Y + q2.Y) / 2)));
            posts.Add(CBox(new Vector3(q.X, -0.55f, q.Y), new(0.12f, 1.1f, 0.12f)));
            if (i % 2 == 0 && !(AD(a, Mathf.Pi / 2) < 0.25f) && W3H(i, 7) > 0.2f)
            {
                posts.Add(CBox(new Vector3(q.X, 0.25f, q.Y), new(0.08f, 0.5f, 0.08f)));
                if (W3H(i, 9) > 0.3f) beams.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-d.Y, d.X)) * new Basis(Vector3.Back, W3H(i, 2) < 0.25f ? 0.25f : 0) * Basis.FromScale(new Vector3(d.Length() * 2, 0.05f, 0.05f)), new Vector3(q2.X, 0.42f, q2.Y)));
            }
        }
        var wood = Shade(CStreetShader, ("mode", 15), ("stone", Hx("#5a4630")), ("wet_amt", -1f));
        W3Many(grp, new BoxMesh(), wood, beams); W3Many(grp, new BoxMesh(), W3M(Hx("#3a2c1e"), 0.9f), posts);
        foreach (float a in new[] { -2.5f, -0.6f, 0.6f, 2.5f })
        {
            var q = SE(a, deck.X + 0.05f, deck.Y + 0.05f); var p = new Vector3(q.X, 0, q.Y);
            DAdd(grp, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.05f, Height = 1.1f, RadialSegments = 8 }, W3M(Hx("#2a2018"), 0.9f)).Position = p + Vector3.Up * 0.55f;
            DAdd(grp, new BoxMesh { Size = new Vector3(0.12f, 0.16f, 0.12f) }, W3M(Hx("#0c2a08"), 0.2f, 0.3f, Hx("#60ff40"), 2.2f), false).Position = p + new Vector3(0, 1.15f, 0);
            DFire(p + Vector3.Up * 1.08f, 0.1f, Hx("#60ff40"));
        }
        DSurface(LG - 0.42f, "render_mode cull_back;", @"
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float a1 = w.x * 1.1 + w.z * 0.3 + TIME * 1.3, a2 = w.z * 1.6 - TIME * 1.0 + w.x * 0.4;
  VERTEX.y += sin(a1) * 0.04 + sin(a2) * 0.03 + (w3n(w.xz * 1.2 + TIME * 0.25) - 0.5) * 0.04;
  NORMAL = normalize(vec3(-cos(a1) * 0.044 - cos(a2) * 0.012, 1.0, -cos(a1) * 0.012 - cos(a2) * 0.048));
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  vec2 p = wp.xz;
  float s1 = smoothstep(0.5, 0.62, w3fbm(p * 0.55 + vec2(TIME * 0.01, 0.0))), s2 = smoothstep(0.6, 0.7, w3fbm(p * 2.0 + 5.0));
  float sc = clamp(s1 * 0.85 + s2 * 0.45, 0.0, 1.0);
  float pool = smoothstep(0.72, 0.8, w3fbm(p * 0.3 + 11.0));
  vec3 algae = vec3(0.14, 0.19, 0.05) * (0.6 + 0.5 * w3n(p * 40.0)) * (0.8 + 0.3 * w3fbm(p * 5.0));
  vec3 c = mix(vec3(0.02, 0.03, 0.025), algae, sc);
  vec3 em = vec3(0.2, 0.9, 0.15) * pool * (0.4 + 0.3 * sin(TIME * 1.5 + p.x)) * (1.0 - sc);
  float ripple = sin(length(p - vec2(sin(TIME * 0.3) * 4.0, 1.0)) * 9.0 - TIME * 2.0) * 0.5 + w3n(p * 6.0 + TIME * 0.4) - 0.5;
  NORMAL_MAP = normalize(vec3(0.5 + ripple * 0.12 * (1.0 - sc), 0.5 + (w3n(p * 7.0 - TIME * 0.5) - 0.5) * 0.24 * (1.0 - sc), 1.0));
  ALBEDO = c; EMISSION = em; ROUGHNESS = mix(0.08, 0.9, sc); SPECULAR = mix(0.6, 0.15, sc);
}", 180);
        var pads = new List<Transform3D>(); var logs = new List<Transform3D>();
        float wy = -0.41f;
        for (int i = 0; i < 160; i++)
        {
            float x = Rf(r, -9, 9), z = Rf(r, -7, 7); if (SEd(x, z, deck.X + 0.2f, deck.Y + 0.2f) < 1) continue;
            pads.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6.28f)) * Basis.FromScale(new Vector3(Rf(r, 0.12f, 0.25f), 0.006f, Rf(r, 0.12f, 0.25f))), new Vector3(x, wy + 0.006f, z)));
        }
        for (int i = 0; i < 8; i++) { var q = SE(Rf(r, -Mathf.Pi, Mathf.Pi), deck.X + Rf(r, 0.4f, 1.4f), deck.Y + Rf(r, 0.4f, 1.2f)); logs.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(Rf(r, 0.14f, 0.22f), Rf(r, 0.8f, 1.6f), 0.18f)), new Vector3(q.X, wy + 0.02f, q.Y))); }
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 18 }, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { float a = atan(lp.z, lp.x); if (abs(a) < 0.25 && length(lp.xz) > 0.05) discard; float vein = step(abs(fract(a / 6.2832 * 9.0) - 0.5), 0.04); ALBEDO = vec3(0.16, 0.26, 0.08) * (0.7 + 0.4 * w3n(lp.xz * 20.0)) * (1.0 - vein * 0.3); ROUGHNESS = 0.35; }"), pads);
        foreach (var lt in logs)   // the logs ride the swell
        {
            var lg = DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 12 }, Shade(DBarkShader, ("col", Hx("#3a3224"))));
            lg.Transform = lt;
            var tw = lg.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); float ph = (float)r.NextDouble();
            tw.TweenInterval(ph * 2); tw.TweenProperty(lg, "position:y", lt.Origin.Y + 0.05f, 1.6); tw.TweenProperty(lg, "position:y", lt.Origin.Y - 0.03f, 1.6);
        }
        // a rowboat tied to the deck, rocking: hull, gunwale, thwarts, an oar, the rope to a post
        var boat = new Node3D { Position = new Vector3(-2.9f, wy + 0.02f, 4.25f), RotationDegrees = new Vector3(0, 78, 0) }; grp.AddChild(boat);
        var plank = Shade(CStreetShader, ("mode", 15), ("stone", Hx("#4a3824")), ("wet_amt", -1f));
        var hull = DAdd(boat, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 24, Rings = 8 }, plank); hull.RotationDegrees = new Vector3(180, 0, 0); hull.Scale = new Vector3(0.62f, 0.5f, 1.5f);
        var gun = DAdd(boat, new TorusMesh { InnerRadius = 0.46f, OuterRadius = 0.5f, Rings = 32, RingSegments = 6 }, W3M(Hx("#3a2a1a"), 0.8f)); gun.Scale = new Vector3(0.62f, 1, 1.5f); gun.Position = Vector3.Up * 0.01f;
        foreach (float z in new[] { -0.25f, 0.2f }) DAdd(boat, new BoxMesh { Size = new Vector3(0.56f, 0.03f, 0.1f) }, plank).Position = new Vector3(0, -0.04f, z);
        DAdd(boat, new BoxMesh { Size = new Vector3(0.03f, 0.02f, 1.1f) }, W3M(Hx("#6a5034"), 0.8f)).Transform = new Transform3D(new Basis(Vector3.Up, 0.4f), new Vector3(0.12f, 0.0f, 0.1f));
        var bob = boat.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        bob.TweenProperty(boat, "rotation_degrees", new Vector3(4, 82, -5), 1.8); bob.TweenProperty(boat, "rotation_degrees", new Vector3(-3, 74, 4), 1.8);
        DAdd(grp, DTube(DBez(new Vector3(-2.75f, wy + 0.05f, 3.75f), new Vector3(-2.7f, wy - 0.02f, 3.55f), new Vector3(-2.6f, -0.05f, 3.45f), new Vector3(-2.55f, 0.0f, 3.38f), 10), t => 0.012f, 5), W3M(Hx("#8a7a5a"), 0.9f), false);
        // barrels, crates, a coil of rope on the deck's corners
        var barrelM = Shade(DBarkShader, ("col", Hx("#5a4028")), ("twist", 0f)); var crateM = Shade(CStreetShader, ("mode", 15), ("stone", Hx("#6a5236")), ("wet_amt", -1f));
        foreach (var (bx, bz) in new[] { (4.25f, 2.45f), (4.45f, 2.05f), (-4.3f, -2.5f) })
        {
            var bp = new Vector3(bx, 0.17f, bz);
            DAdd(grp, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 0.34f, RadialSegments = 14 }, barrelM).Position = bp;
            foreach (float y in new[] { -0.12f, 0.12f }) DAdd(grp, new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.165f, Rings = 18, RingSegments = 5 }, W3M(Hx("#1a1612"), 0.5f, 0.6f)).Position = bp + Vector3.Up * y;
        }
        foreach (var (cx, cz, cs) in new[] { (4.3f, -2.45f, 0.3f), (4.0f, -2.75f, 0.22f), (-4.35f, 2.4f, 0.28f) }) DAdd(grp, new BoxMesh { Size = Vector3.One * cs }, crateM).Transform = new Transform3D(new Basis(Vector3.Up, cx), new Vector3(cx, cs / 2, cz));
        DAdd(grp, new TorusMesh { InnerRadius = 0.06f, OuterRadius = 0.14f, Rings = 24, RingSegments = 8 }, W3M(Hx("#8a7a5a"), 0.9f)).Position = new Vector3(-4.05f, 0.03f, 2.75f);
        for (int i = 0; i < 22; i++)
        {
            var q = SE(Rf(r, -Mathf.Pi, Mathf.Pi), deck.X + Rf(r, 0.3f, 2.2f), deck.Y + Rf(r, 0.3f, 1.6f));
            var b = DAdd(grp, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 12, Rings = 6 }, W3M(new Color(0.45f, 0.6f, 0.25f, 0.55f), 0.05f, 0.3f, null, 1, true), false);
            b.Position = new Vector3(q.X, wy, q.Y); b.Scale = Vector3.One * 0.001f;
            var tw = b.CreateTween().SetLoops(); float s = Rf(r, 0.06f, 0.16f);
            tw.TweenInterval(r.NextDouble() * 4); tw.TweenProperty(b, "scale", Vector3.One * s, 1.2 + r.NextDouble()); tw.TweenProperty(b, "scale", Vector3.One * s * 1.25f, 0.1); tw.TweenProperty(b, "scale", Vector3.One * 0.001f, 0.06);
        }
        var cat = new List<Transform3D>();
        var reedSh = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + DSway + "\nvoid fragment() { ALBEDO = vec3(0.3, 0.38, 0.14) * (0.6 + 0.5 * UV.y); ROUGHNESS = 0.8; }";
        var reedM = DMat(reedSh, r, 0.08f, new Vector3(1, 0, 0.4f).Normalized());
        for (int i = 0; i < 70; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); if (MathF.Sin(a) > 0.75f) continue; var q = SE(a, deck.X + Rf(r, 0.15f, 0.7f), deck.Y + Rf(r, 0.15f, 0.5f));
            var b0 = new Vector3(q.X, wy, q.Y);
            for (int j = 0; j < 3; j++) { var o = new Vector3(Rf(r, -0.08f, 0.08f), 0, Rf(r, -0.08f, 0.08f)); float h = Rf(r, 0.4f, 0.9f); DAdd(grp, DTube(new List<Vector3> { b0 + o, b0 + o + new Vector3(Rf(r, -0.05f, 0.05f), h * 0.5f, 0), b0 + o + new Vector3(Rf(r, -0.12f, 0.12f), h, Rf(r, -0.05f, 0.05f)) }, t => 0.008f * (1 - t * 0.7f), 4), reedM, false); if (j == 0 && r.NextDouble() < 0.5) cat.Add(new Transform3D(Basis.FromScale(new Vector3(0.028f, 0.1f, 0.028f)), b0 + o + Vector3.Up * (h * 0.85f))); }
        }
        var bark = Shade(DBarkShader, ("col", Hx("#5a564c")));
        var mossSh = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + DSway + "\nvoid fragment() { ALBEDO = vec3(0.28, 0.32, 0.18) * (0.6 + 0.5 * w3n(UV * vec2(8.0, 30.0))); ROUGHNESS = 0.9; }";
        for (int i = 0; i < 26; i++)
        {
            float ta = Rf(r, -Mathf.Pi, Mathf.Pi); var tq = SE(ta, deck.X + Rf(r, 0.8f, 2.6f), deck.Y + Rf(r, 0.6f, 2.0f));
            if (tq.Y > 4.0f && MathF.Abs(tq.X) < 4.5f) continue;
            bool big = tq.X < -4.5f;
            float H = Rf(r, 1.4f, 3.0f) * (big ? 1.4f : 1), rad = Rf(r, 0.1f, 0.2f) * (big ? 1.5f : 1);
            var b0 = new Vector3(tq.X, wy - 0.3f, tq.Y); var lean = new Vector3(Rf(r, -0.3f, 0.3f), 0, Rf(r, -0.3f, 0.3f));
            var tr = DBez(b0, b0 + Vector3.Up * H * 0.3f + lean * 0.3f, b0 + Vector3.Up * H * 0.7f + lean, b0 + Vector3.Up * H + lean * 1.3f, 16);
            DAdd(grp, DTube(tr, t => rad * (1 - t * 0.7f) + rad * MathF.Max(0, 0.1f - t) * 5, 10), bark);
            for (int j = 0; j < 4; j++)
            {
                var c = tr[r.Next(6, 15)]; float a = Rf(r, 0, Mathf.Tau); var d = new Vector3(MathF.Cos(a), Rf(r, 0.1f, 0.7f), MathF.Sin(a)).Normalized(); float L = Rf(r, 0.4f, 1.0f);
                DAdd(grp, DTube(DBez(c, c + d * L * 0.3f, c + d * L * 0.7f + Vector3.Up * 0.1f, c + d * L, 6), t => rad * 0.4f * (1 - t * 0.8f), 6), bark, false);
                for (int m = 0; m < 3; m++) { var hang = c + d * L * Rf(r, 0.3f, 0.9f); DAdd(grp, DTube(new List<Vector3> { hang, hang + new Vector3(0.01f, -0.25f, 0), hang + new Vector3(0, -Rf(r, 0.4f, 0.8f), 0.01f) }, t => 0.02f * (1 - t * 0.6f), 5), DMat(mossSh, r, 0.06f, new Vector3(1, 0, 0.3f).Normalized()), false); }
            }
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 8 }, W3M(Hx("#3a2414"), 0.9f), cat);
        var sk = new Vector3(-5.2f, wy - 0.05f, 1.4f);
        var boneM = Shade(DBoneShader, ("col", Hx("#b8b098")), ("rib", 4f));
        DAdd(grp, DTube(DBez(sk, sk + new Vector3(0.25f, 0.05f, 0.1f), sk + new Vector3(0.5f, 0.0f, 0.2f), sk + new Vector3(0.8f, -0.05f, 0.3f), 16), t => 0.34f * (1 - t * 0.55f), 16), boneM);
        foreach (int sd in new[] { -1, 1 })
        {
            var h0 = sk + new Vector3(-0.05f, 0.18f, sd * 0.22f);
            DAdd(grp, DTube(DBez(h0, h0 + new Vector3(-0.2f, 0.3f, sd * 0.3f), h0 + new Vector3(-0.1f, 0.7f, sd * 0.6f), h0 + new Vector3(0.3f, 0.8f, sd * 0.7f), 18), t => 0.11f * (1 - t) + 0.005f, 10), boneM);
            DAdd(grp, new SphereMesh { Radius = 0.06f, Height = 0.1f }, W3M(Hx("#0c0a06"), 0.9f)).Position = sk + new Vector3(0.22f, 0.15f, sd * 0.16f);
        }
        CCommit(k, grp, Hx("#80ff60"));
        DMist(LG - 0.3f, Hx("#5a6a40"), 0.35f, 0.5f, 1.0f);
        DMist(LG + 0.35f, Hx("#4a5a38"), 0.14f, 0.58f, 0.7f);
        CLand(15, "#5a4630", 15, "#5e4a34", deck, 15, "#5a4630", false);
    }

    // ---------------------------------------------------------------- Advanced Dark

    /// Scales: rows of overlapping rounded scales, each catching light on its lower lip; black with an oil-slick sheen at
    /// grazing angles; paler plates down the belly; the body breathing, a slow ripple running along it.
    const string DDragonShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float circ = 2.8;
uniform float len = 26.0;
uniform vec3 tint : source_color = vec3(0.06, 0.05, 0.08);
uniform float breathe = 0.0;
void vertex() { VERTEX += NORMAL * (sin(TIME * 1.2) * 0.025 + sin(UV.y * 40.0 - TIME * 2.0) * 0.012) * breathe; }
void fragment() {
  vec2 q = vec2(UV.x * circ, UV.y * len) / vec2(0.15, 0.12);
  q += vec2(w3n(vec2(UV.y * len * 0.8, 0.0)) * 0.6, 0.0);
  float row = floor(q.y); q.x += mod(row, 2.0) * 0.5;
  vec2 f = fract(q); vec2 id = vec2(floor(q.x), row);
  float sc = length((f - vec2(0.5, 0.95)) * vec2(1.0, 0.85));
  float lip = smoothstep(0.62, 0.5, sc) * smoothstep(0.2, 0.55, sc);
  float edge = smoothstep(0.5, 0.62, sc);
  float belly = smoothstep(0.32, 0.46, abs(UV.x - 0.5));
  float fr = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.2);
  vec3 slick = 0.5 + 0.5 * cos(6.2832 * (vec3(0.0, 0.33, 0.67) + fr * 1.5 + UV.y * 3.0 + w3h(id) * 0.3));
  vec3 c = tint * (0.7 + 0.5 * w3h(id)) * (0.85 + 0.35 * lip) * mix(1.0, 0.75, edge) * (0.8 + 0.4 * w3fbm(vec2(UV.x * 4.0, UV.y * len * 0.5)));
  c += slick * fr * 0.35 * (1.0 - belly);
  vec3 plate = tint * 3.5 * (0.7 + 0.4 * step(0.12, fract(UV.y * len / 0.12)));
  c = mix(c, plate, belly);
  ALBEDO = c; ROUGHNESS = mix(0.18, 0.45, edge); SPECULAR = 0.8; METALLIC = 0.2;
}";

    /// Advanced Dark: the seven Crystal Beasts' gems stand round the table as great crystal pillars, each being swallowed
    /// by the dark: a crust of black obsidian crystal climbing it, dark tendrils coiling up it and writhing, the gem's
    /// light pulsing through; the table on a floor of black glass with rainbow light crawling through it; seven gem
    /// sockets glow in the floor round the court; dark mist rolls, motes of light rise.
    void CAdvancedDark(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        string[] gc = { "#ff2030", "#ff8020", "#ffd020", "#30e060", "#30b0ff", "#4a50ff", "#c040ff" };
        var spots = new (Vector3 p, float h)[] { (new(-5.35f, 0, -1.7f), 3.3f), (new(-5.25f, 0, 1.4f), 2.7f), (new(-2.3f, 0, -4.25f), 2.0f), (new(1.9f, 0, -4.3f), 2.2f), (new(5.3f, 0, -1.9f), 2.5f), (new(5.35f, 0, 1.3f), 1.9f), (new(1.0f, 0, 4.2f), 0.75f) };
        var crust = new List<Transform3D>();
        var tendril = DMat(DHornShader, r, 0.05f, Vector3.Right, ("base", Hx("#050308")), ("mid", Hx("#1a1022")), ("tip", Hx("#3a2050")));
        for (int i = 0; i < 7; i++)
        {
            var (p, h) = spots[i]; var col = Hx(gc[i]);
            var ring = new List<Transform3D>();
            var pil = DAdd(grp, LCrystalMesh(0.82f), Shade(LCrystalShader, ("tint", col), ("glow", 0.8f)), false);
            pil.Transform = new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized(), Rf(r, 0.02f, 0.08f)) * Basis.FromScale(new Vector3(h * 0.27f, h, h * 0.27f)), p);
            for (int j = 0; j < 7; j++) { float a = j * Mathf.Tau / 7 + Rf(r, -0.3f, 0.3f); LCluster(ring, r, p + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * h * 0.2f, h * Rf(r, 0.18f, 0.32f)); }
            W3Many(grp, LCrystalMesh(), Shade(LCrystalShader, ("tint", col.Lerp(Colors.White, 0.2f)), ("glow", 0.5f)), ring, false);
            // the dark crust: black crystal shards crowding its foot and climbing a third of the way up
            for (int j = 0; j < 22; j++)
            {
                float a = Rf(r, 0, Mathf.Tau), y = MathF.Pow((float)r.NextDouble(), 1.6f) * h * 0.4f; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                float sz = Rf(r, 0.12f, 0.3f) * (1 - y / h);
                crust.Add(new Transform3D(new Basis(new Vector3(-d.Z, 0, d.X), Rf(r, 0.4f, 1.1f)) * Basis.FromScale(new Vector3(sz * 0.45f, sz * 1.6f, sz * 0.45f)), p + d * (h * 0.12f + Rf(r, 0, 0.12f)) + Vector3.Up * y));
            }
            // tendrils of dark coiling up it, writhing
            for (int j = 0; j < 3; j++)
            {
                var pts = new List<Vector3>(); float ph = j * 2.1f + Rf(r, 0, 1);
                for (int s2 = 0; s2 <= 40; s2++) { float t = s2 / 40f, a = ph + t * Mathf.Tau * 1.6f; pts.Add(p + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (h * 0.13f + 0.04f) * (1.1f - t * 0.5f) + Vector3.Up * t * h * 0.85f); }
                DAdd(grp, DTube(pts, t => 0.055f * (1 - t) + 0.008f, 8), tendril, false);
            }
            DLight(p + Vector3.Up * h * 0.6f, col, 1.5f, 2.8f, true);
            // its socket in the floor: a small gem of its colour set in a dark ring by the court's edge
            float ga = MathF.Atan2(p.Z / ell.Y, p.X / ell.X); var sq = SE(ga, ell.X + 0.28f, ell.Y + 0.28f);
            var sock = DAdd(grp, LCrystalMesh(0.5f), Shade(LCrystalShader, ("tint", col), ("glow", 1.2f)), false);
            sock.Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.1f, 0.24f, 0.1f)), new Vector3(sq.X, 0.04f, sq.Y));
            DAdd(grp, new TorusMesh { InnerRadius = 0.11f, OuterRadius = 0.17f, Rings = 24, RingSegments = 6 }, W3M(Hx("#120e18"), 0.2f, 0.6f)).Position = new Vector3(sq.X, 0.01f, sq.Y);
        }
        W3Many(grp, LCrystalMesh(), Shade(LCrystalShader, ("tint", Hx("#0e0a12")), ("glow", 0.04f)), crust);
        // a ring of dark crystal teeth round the court, broken by the sockets
        var teeth = new List<Transform3D>();
        for (int i = 0; i < 90; i++) { float a = -Mathf.Pi + Mathf.Tau * i / 90; if (i % 3 != 0) continue; var q = SE(a, ell.X + 0.5f, ell.Y + 0.5f); var o = new Vector3(q.X, 0, q.Y).Normalized(); float sz = Rf(r, 0.1f, 0.22f) * (q.Y > 3 ? 0.6f : 1); teeth.Add(new Transform3D(new Basis(new Vector3(-o.Z, 0, o.X), -Rf(r, 0.2f, 0.5f)) * Basis.FromScale(new Vector3(sz * 0.4f, sz * 1.5f, sz * 0.4f)), new Vector3(q.X, 0, q.Y))); }
        W3Many(grp, LCrystalMesh(), Shade(LCrystalShader, ("tint", Hx("#1a1424")), ("glow", 0.08f)), teeth);
        DMist(LG + 0.12f, Hx("#160c24"), 0.5f, 0.48f, 1.2f);
        W3Particles(0, new Color(0.85f, 0.75f, 1f, 0.8f), 220, 4f, 0.3f, 0.02f, LG, LG + 2.2f, 0, null, Vector2.Zero, new Vector2(6.5f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(21, "#0c0a10", 21, "#110d16", ell, 14, "#1a1622");
    }

    void DarkRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "712  Yami · built", new (string, Func<Task>)[] { ("A · an obsidian dais over a churning pit, claws rising and flexing, eyes blinking in the dark", () => CityShow("Yami", CYami, "abyss")) });
        add(G, "713  Pandemonium · built", new (string, Func<Task>)[] { ("A · the archfiends' forum: a lava channel round the court, falls, braziers, bone spires, the horned gate", () => CityShow("Pandemonium", CPandemonium, "hell")) });
        add(G, "714  Fallen Paradise · built", new (string, Func<Task>)[] { ("A · Eden withered: the dead tree with blinking eyes and a serpent, roots over broken marble, ash", () => CityShow("Fallen Paradise", CFallenParadise, "gloom")) });
        add(G, "715  Dark Sanctuary · built", new (string, Func<Task>)[] { ("A · the dark cathedral's court over a breathing flesh sea, great eyes roving and blinking", () => CityShow("Dark Sanctuary", CDarkSanctuary, "blood")) });
        add(G, "716  Spider Web · built", new (string, Func<Task>)[] { ("A · the spider's lair: a great web on your left with the spider climbing it, webs tied to the crystals, cocoons", () => CityShow("Spider Web", CSpiderWeb, "cave")) });
        add(G, "717  Venom Swamp · built", new (string, Func<Task>)[] { ("A · a plank deck on stilts over a rippling black swamp, bubbles, reeds, mossy dead trees, green lanterns", () => CityShow("Venom Swamp", CVenomSwamp, "swamp")) });
        add(G, "718  Advanced Dark · built", new (string, Func<Task>)[] { ("A · seven Crystal Beast gem pillars swallowed by the dark: obsidian crust, writhing tendrils, a black glass floor", () => CityShow("Advanced Dark", CAdvancedDark, "gem")) });
    }
}
