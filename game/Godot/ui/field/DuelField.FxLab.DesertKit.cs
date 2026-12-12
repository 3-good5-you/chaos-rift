using Godot;

namespace PoC.Game.UI;

/// DESERT & FIRE worlds (2026-11-27, lab rows 719+). Same rules as the Dark set: own idea per card, detail packed round
/// the table, a plain field under the cards, and something always moving.
public partial class DuelField
{
    /// Layered desert rock (mesas, canyon walls, buttes): bands of red, ochre and cream by height, jagged faces,
    /// erosion streaks running down.
    const string XStrataShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float jag = 0.6;
varying vec3 wp;
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float n = w3fbm(vec2(atan(VERTEX.z, VERTEX.x) * 1.8 + w.x * 0.5, w.y * 2.2 + w.z * 0.3));
  VERTEX.xz *= 1.0 + (n - 0.5) * jag;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  float b = wp.y * 4.0 + w3fbm(wp.xz * 0.8) * 1.5;
  float band = fract(b * 0.5);
  vec3 c = band < 0.3 ? vec3(0.62, 0.32, 0.18) : band < 0.55 ? vec3(0.78, 0.55, 0.32) : band < 0.75 ? vec3(0.86, 0.72, 0.52) : vec3(0.55, 0.3, 0.2);
  c *= 0.75 + 0.35 * w3fbm(vec2(atan(wp.z, wp.x) * 6.0 + wp.x, wp.y * 14.0));
  c *= 1.0 - smoothstep(0.035, 0.0, abs(fract(b) - 0.5) - 0.45) * 0.3;                       // ledges between layers
  c *= 0.85 + 0.2 * w3n(vec2(wp.x * 30.0 + wp.z * 30.0, wp.y * 2.0));                        // streaks
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  c = mix(c, vec3(0.85, 0.7, 0.5), smoothstep(0.7, 0.95, wn.y) * 0.4);                        // sand on the tops
  ALBEDO = c; ROUGHNESS = 0.92;
}";

    /// A rock body (mesa, butte, wall block): a jagged cylinder of strata.
    static Transform3D XRock(Vector3 foot, float w, float h, float d, float yaw) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(w, h, d)), foot + Vector3.Up * h / 2);

    /// Spinning dust: a column of blown sand, turning.
    void XDustDevil(Node3D grp, Vector3 p, float h, Random r)
    {
        var m = Shade("shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void fragment() {
  float n = w3fbm(vec2(UV.x * 6.0 + TIME * 2.5 + UV.y * 3.0, UV.y * 4.0 - TIME * 1.2));
  float a = smoothstep(0.35, 0.75, n) * smoothstep(0.0, 0.2, UV.y) * smoothstep(1.0, 0.6, UV.y) * 0.55;
  ALBEDO = vec3(0.82, 0.68, 0.48); ALPHA = a;
}");
        var piv = new Node3D { Position = p }; grp.AddChild(piv);
        DAdd(piv, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.08f, Height = h, RadialSegments = 20, Rings = 6, CapTop = false, CapBottom = false }, m, false).Position = Vector3.Up * h / 2;
        var tw = piv.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        tw.TweenProperty(piv, "position", p + new Vector3(Rf(r, -1.2f, 1.2f), 0, Rf(r, -1.5f, 1.5f)), 7); tw.TweenProperty(piv, "position", p, 7);
        var spin = piv.CreateTween().SetLoops(); spin.TweenProperty(piv, "rotation:y", Mathf.Tau, 1.2).From(0f);
    }

    /// A wing (or tail) surface with its feathers painted on: rows of small rounded coverts near the leading edge,
    /// then the flight feathers, each with a vane, a pale shaft and a dark overlap edge, darkening to the tips, barred
    /// on barred species; the trailing edge scalloped feather by feather; on the hand the primaries part into
    /// separate fingers toward the tips. UV.x runs along the span (feather index), UV.y from leading to trailing edge.
    const string XWingShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 back : source_color = vec3(0.1);
uniform vec3 tip : source_color = vec3(0.05);
uniform vec3 barc : source_color = vec3(0.2);
uniform float bars = 0.0;
uniform float sheen = 0.0;
uniform float edge = 0.0;
uniform float nfeath = 12.0;
uniform float fingers = 0.0;
uniform float cov = 0.42;
void fragment() {
  float u = UV.x, v = UV.y;
  float fu = u * nfeath; float fx = fract(fu);
  if (fingers > 0.5) { float gap = smoothstep(0.45, 1.0, v) * 0.32 * smoothstep(0.15, 0.55, u); if (abs(fx - 0.5) > 0.5 - gap) discard; }
  float tipv = 1.0 - 0.07 * (1.0 - sqrt(max(0.0, 1.0 - pow(fx * 2.0 - 1.0, 2.0))));
  if (v > tipv) discard;
  float cl = cov + 0.04 * sin(u * 23.0);
  vec3 c;
  if (v < cl) {
    vec2 q = vec2(u * nfeath * 1.7, v * 10.0); float row = floor(q.y); q.x += mod(row, 2.0) * 0.5; vec2 f = fract(q) - vec2(0.5, 0.0);
    float sc = smoothstep(0.55, 0.28, length(f * vec2(1.0, 0.85)));
    c = back * (0.68 + 0.42 * sc) * (0.92 + 0.1 * w3n(q * 4.0));
  } else {
    float t = (v - cl) / (1.0 - cl);
    c = mix(back, tip, smoothstep(0.15, 1.0, t));
    c *= 0.86 + 0.18 * smoothstep(0.5, 0.08, abs(fx - 0.5));
    c *= 1.0 - smoothstep(0.06, 0.0, fx) * 0.3;
    c = mix(c, c * 1.4 + 0.025, smoothstep(0.035, 0.0, abs(fx - 0.5)) * 0.45);
    c *= 0.94 + 0.08 * w3fbm(vec2(fu * 1.5, v * 6.0));
    if (bars > 0.5) c = mix(c, barc, smoothstep(0.42, 0.55, fract(t * bars + 0.2)) * 0.78);
    c = mix(c, vec3(0.86, 0.82, 0.74), edge * smoothstep(0.9, 1.0, v / tipv));
    c *= 1.0 - smoothstep(0.03, 0.0, abs(v - cl)) * 0.35;
  }
  if (!FRONT_FACING) c *= 0.72;
  ALBEDO = c; ROUGHNESS = mix(0.66, 0.26, sheen); SPECULAR = 0.3 + 0.45 * sheen; METALLIC = 0.15 * sheen;
}";

    /// Body plumage: rows of overlapping scalloped feathers, the back dark, the underside paler (streaked on hawks),
    /// the head its own colour where asked (an eagle's golden nape, a vulture's bare skin).
    const string XPlumeShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 back : source_color = vec3(0.1);
uniform vec3 belly : source_color = vec3(0.15);
uniform vec3 headc : source_color = vec3(0.1);
uniform float headon = 0.0;
uniform float streak = 0.0;
uniform float sheen = 0.0;
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  vec2 q = vec2(UV.x * 26.0, UV.y * 40.0); float row = floor(q.y); q.x += mod(row, 2.0) * 0.5;
  vec2 f = fract(q) - vec2(0.5, 0.0);
  float sc = smoothstep(0.55, 0.3, length(f * vec2(1.0, 0.8)));
  float under = smoothstep(0.15, -0.45, wn.y);
  vec3 c = mix(back, belly, under) * (0.72 + 0.36 * sc) * (0.92 + 0.12 * w3n(q * 3.0));
  if (streak > 0.5) c = mix(c, back * 0.75, under * step(abs(f.x), 0.07) * step(0.3, f.y) * 0.85 * step(UV.y, 0.75));
  c = mix(c, headc * (0.85 + 0.25 * sc), headon * smoothstep(0.7, 0.8, UV.y));
  ALBEDO = c; ROUGHNESS = mix(0.72, 0.3, sheen); SPECULAR = 0.3 + 0.45 * sheen;
}";

    /// A surface on a (u, v) grid from a point function (wings, the tail fan), two-sided by its shader.
    static ArrayMesh XSheet(Func<float, float, Vector3> P, int nu, int nv)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { float u = i / (float)nu, v = j / (float)nv; st.SetUV(new Vector2(u, v)); st.AddVertex(P(u, v)); }
        for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { int a = i * (nv + 1) + j, b = a + nv + 1; st.AddIndex(a); st.AddIndex(a + 1); st.AddIndex(b); st.AddIndex(b); st.AddIndex(a + 1); st.AddIndex(b + 1); }
        st.GenerateNormals();
        return st.Commit();
    }

    /// The look of each kind of bird: 0 raven, 1 vulture, 2 golden eagle, 3 red-tailed hawk, 4 skylark, 5 gull.
    static readonly (string Back, string Belly, string Tip, string Bar, float WingBars, string Tail, float TailBars, float Sheen, float Edge, bool Streak, string Beak, bool Hook, string Cere, string Eye, string Head, float Span)[] XBirdKinds =
    {
        ("#17171d", "#1d1d25", "#0c0c10", "#16161c", 0, "#121218", 0, 1f, 0, false, "#121214", false, "", "#2a1a10", "", 1.0f),
        ("#3a2a1c", "#4a3826", "#1a120a", "#2a1e14", 0, "#2a1e14", 0, 0.1f, 0.35f, false, "#d8c8a0", true, "", "#4a1a08", "#c89080", 1.3f),
        ("#3e2918", "#4a3018", "#140c06", "#7a6a54", 0, "#4a3420", 5, 0.1f, 0, false, "#e8c040", true, "#e8c040", "#c08020", "#b08848", 1.3f),
        ("#6a4426", "#e6d8bc", "#2a1a10", "#2e1e12", 6, "#b05a2a", 6, 0.05f, 0.25f, true, "#202020", true, "#e8c040", "#d0a020", "", 1.15f),
        ("#7a6448", "#d8c8a8", "#3a2a1a", "#3a2a1a", 0, "#5a4632", 0, 0.05f, 0.4f, true, "#4a3a2a", false, "", "#1a1008", "", 0.9f),
        ("#a6acb4", "#f4f4f2", "#16161a", "#a6acb4", 0, "#f0f0f0", 0, 0.05f, 0.3f, false, "#e8c040", false, "", "#d8c040", "#f4f4f2", 1.1f),   // 5 herring gull
    };

    /// A bird built from parts, facing -Z: one smooth body running from tail to forehead in scalloped plumage, a
    /// hooked or straight beak with a cere, eyes with iris and pupil; each wing two smooth feathered surfaces (the arm
    /// with its secondaries, the hand with primaries fanning out into fingers) on a shoulder and a wrist; a fanned
    /// tail. Flying: flaps a few beats then glides. Perched: wings folded on legs with toes gripping, the head turning,
    /// now and then a shake of the wings.
    Node3D XBird(Node3D parent, Color col, float s, bool fly, Random r, bool vulture = false, int kind = -1)
    {
        if (kind < 0) kind = vulture ? 1 : 0;
        var K = XBirdKinds[kind];
        bool big = kind == 1 || kind == 2;
        var b = new Node3D { Scale = Vector3.One * s }; parent.AddChild(b);
        var F = Vector3.Forward; var U = Vector3.Up; var S = Vector3.Right;
        Color backC = kind == 0 ? col : Hx(K.Back);
        var plume = Shade(XPlumeShader, ("back", backC), ("belly", Hx(K.Belly)), ("headc", K.Head != "" ? Hx(K.Head) : backC), ("headon", K.Head != "" ? 1f : 0f), ("streak", K.Streak ? 1f : 0f), ("sheen", K.Sheen));
        ShaderMaterial WM(float n, float fingers, string tp, float bars, string bk) => Shade(XWingShader, ("back", Hx(bk)), ("tip", Hx(tp)), ("barc", Hx(K.Bar)), ("bars", bars), ("sheen", K.Sheen), ("edge", K.Edge), ("nfeath", n), ("fingers", fingers));
        float sp = K.Span;
        // the body: tail root, belly, neck, head, closing to the beak
        var spine = DBez(-F * 0.17f + U * 0.012f, -F * 0.04f - U * 0.018f, F * 0.12f - U * 0.004f, F * 0.2f + U * 0.058f, 26);
        float Prof(float t) => t < 0.66f ? 0.014f + 0.052f * MathF.Sin(MathF.PI * MathF.Min(1, 0.08f + t * 1.15f) * 0.92f) * (t > 0.5f ? 1 - (t - 0.5f) * 2.2f : 1)
                             : t < 0.76f ? 0.034f : 0.034f + 0.012f * MathF.Sin((t - 0.76f) / 0.24f * MathF.PI * 0.8f) - (t > 0.94f ? (t - 0.94f) * 0.45f : 0);
        float bulk = kind == 4 ? 1f : kind == 0 ? 1.1f : 1.25f;
        DAdd(b, DTube(spine, t => Prof(t) * (t < 0.7f ? bulk : 1 + (bulk - 1) * 0.5f), 20), plume, false);
        var hc = spine[22]; var fwd = (spine[^1] - spine[20]).Normalized();
        var head = new Node3D { Position = hc }; b.AddChild(head);
        if (kind == 1) DAdd(b, new TorusMesh { InnerRadius = 0.026f, OuterRadius = 0.05f, Rings = 18, RingSegments = 8 }, Shade(XPlumeShader, ("back", Hx("#e8e0d0")), ("belly", Hx("#f0e8dc"))), false).Transform = new Transform3D(new Basis(Vector3.Right, 1.25f), spine[17]);
        var tipP = spine[^1] - hc;
        var beakM = W3M(Hx(K.Beak), 0.32f, 0.1f);
        var bp = K.Hook ? DBez(tipP - fwd * 0.012f, tipP + fwd * 0.02f + U * 0.004f, tipP + fwd * 0.04f, tipP + fwd * 0.042f - U * 0.026f, 10)
                        : DBez(tipP - fwd * 0.012f, tipP + fwd * 0.02f, tipP + fwd * 0.045f - U * 0.004f, tipP + fwd * (kind == 4 ? 0.035f : 0.065f) - U * 0.01f, 10);
        DAdd(head, DTube(bp, t => (kind == 4 ? 0.009f : 0.016f) * (1 - t * 0.85f) + 0.0015f, 10), beakM, false);
        if (K.Cere != "") DAdd(head, new SphereMesh { Radius = 0.013f, Height = 0.022f, RadialSegments = 10, Rings = 6 }, W3M(Hx(K.Cere), 0.5f), false).Position = tipP - fwd * 0.006f + U * 0.006f;
        foreach (int sd in new[] { -1, 1 })
        {
            var ep = S * sd * 0.03f + U * 0.012f + fwd * 0.012f;
            DAdd(head, new SphereMesh { Radius = 0.0095f, Height = 0.019f, RadialSegments = 10, Rings = 6 }, W3M(Hx(K.Eye), 0.12f, 0, Hx(K.Eye).Darkened(0.6f), 0.3f), false).Position = ep;
            DAdd(head, new SphereMesh { Radius = 0.0048f, Height = 0.0096f, RadialSegments = 8, Rings = 4 }, W3M(Hx("#000000"), 0.04f), false).Position = ep + S * sd * 0.007f + fwd * 0.002f;
            if (K.Hook) DAdd(head, new SphereMesh { Radius = 0.012f, Height = 0.012f, IsHemisphere = true, RadialSegments = 10, Rings = 4 }, plume, false).Transform = new Transform3D(Basis.FromScale(new Vector3(1.1f, 0.5f, 1.2f)), ep + U * 0.008f - S * sd * 0.002f);   // the brow over the eye
        }
        // the tail fan
        float tl = 0.17f * sp, spread = big ? 0.5f : 0.32f;
        var tail = XSheet((u, v) => { float th = (u - 0.5f) * 2 * spread; float rr = 0.008f + v * tl; return -F * 0.15f + U * 0.012f + new Vector3(MathF.Sin(th) * rr, -v * v * 0.012f, MathF.Cos(th) * rr); }, 12, 6);
        DAdd(b, tail, Shade(XWingShader, ("back", Hx(K.Tail)), ("tip", Hx(K.Tail).Darkened(0.25f)), ("barc", Hx(K.Bar)), ("bars", K.TailBars), ("sheen", K.Sheen), ("edge", K.Edge), ("nfeath", 10f), ("cov", 0.3f)), false);
        // the wings: an arm surface and a hand surface, each with feathers painted on
        float arm = 0.2f * sp, hand = (big ? 0.3f : 0.27f) * sp, ch = (big ? 0.19f : 0.15f) * sp;
        var armMesh = XSheet((u, v) => new Vector3(u * arm, 0.014f * MathF.Sin(MathF.PI * v) * (1 - v * 0.4f), -0.035f + 0.01f * MathF.Sin(MathF.PI * u) + v * ch * (1 + 0.08f * MathF.Sin(MathF.PI * u))), 10, 8);
        var handMesh = XSheet((u, v) =>
        {
            float al = u * (big ? 1.05f : 0.95f);
            var le = new Vector3(u * hand, 0, -0.035f + 0.05f * u * u);
            var dir = new Vector3(MathF.Sin(al), 0, MathF.Cos(al));
            float c = ch * (1 - u * (big ? 0.25f : 0.45f)) * 1.06f;
            return le + dir * v * c + Vector3.Up * 0.012f * MathF.Sin(MathF.PI * v) * (1 - u);
        }, 14, 8);
        var armM = WM(12, 0, K.Tip, K.WingBars, kind == 0 ? K.Back : K.Back);
        var handM = WM(big ? 7 : 9, 1, K.Tip, K.WingBars, K.Back);
        var shoulders = new List<(Node3D sh, Node3D wr, int sd)>();
        foreach (int sd in new[] { -1, 1 })
        {
            var sh = new Node3D { Position = S * sd * 0.03f + U * 0.035f + F * 0.035f, Scale = new Vector3(sd, 1, 1) }; b.AddChild(sh);
            DAdd(sh, armMesh, armM, false);
            DAdd(sh, DTube(new List<Vector3> { new(0, 0.004f, -0.03f), new(arm * 0.5f, 0.006f, -0.028f), new(arm, 0.004f, -0.035f) }, t => 0.012f * (1 - t * 0.4f), 8), plume, false);   // the leading edge
            var wr = new Node3D { Position = new Vector3(arm, 0, 0) }; sh.AddChild(wr);
            DAdd(wr, handMesh, handM, false);
            shoulders.Add((sh, wr, sd));
        }
        if (fly)
        {
            var tw = b.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            tw.TweenInterval(r.NextDouble() * 1.5);
            int beats = big ? 1 : kind == 4 ? 5 : 3;
            for (int k = 0; k < beats; k++)
            {
                bool first = true;
                foreach (var (sh, wr, sd) in shoulders) { if (first) tw.TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, sd * 36), 0.24); else tw.Parallel().TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, sd * 36), 0.24); tw.Parallel().TweenProperty(wr, "rotation_degrees", new Vector3(0, 0, -16), 0.24); first = false; }
                first = true;
                foreach (var (sh, wr, sd) in shoulders) { if (first) tw.TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, -sd * 26), 0.28); else tw.Parallel().TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, -sd * 26), 0.28); tw.Parallel().TweenProperty(wr, "rotation_degrees", new Vector3(0, 0, 12), 0.28); first = false; }
            }
            bool f2 = true;
            foreach (var (sh, wr, sd) in shoulders) { if (f2) tw.TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, sd * 5), 0.4); else tw.Parallel().TweenProperty(sh, "rotation_degrees", new Vector3(0, 0, sd * 5), 0.4); tw.Parallel().TweenProperty(wr, "rotation_degrees", new Vector3(0, 0, -3), 0.4); f2 = false; }
            tw.TweenInterval(big ? 3.5 : 1.4 + r.NextDouble());
        }
        else
        {
            // folded: the arm laid back along the body, the hand folded back over it
            foreach (var (sh, wr, sd) in shoulders) { sh.RotationDegrees = new Vector3(0, -sd * 78, -sd * 14); wr.RotationDegrees = new Vector3(0, -165, 6); }
            var legM = W3M(Hx(kind == 0 ? "#141416" : "#c8a040"), 0.5f);
            foreach (int sd in new[] { -1, 1 })
            {
                var hip = S * sd * 0.022f - U * 0.03f + F * 0.01f; var foot = S * sd * 0.025f - U * 0.085f + F * 0.015f;
                DAdd(b, DTube(new List<Vector3> { hip, hip.Lerp(foot, 0.5f) - F * 0.006f, foot }, t => 0.006f, 6), legM, false);
                for (int i = -1; i <= 1; i++) DAdd(b, DTube(new List<Vector3> { foot, foot + (F * 0.03f + S * i * 0.012f) * 0.6f - U * 0.002f, foot + F * 0.03f + S * i * 0.012f - U * 0.004f }, t => 0.0045f * (1 - t * 0.5f), 5), legM, false);
                DAdd(b, DTube(new List<Vector3> { foot, foot - F * 0.012f, foot - F * 0.022f - U * 0.004f }, t => 0.0045f, 5), legM, false);
            }
            DSwing(head, new Vector3(0, 40, 0), 2.6f + (float)r.NextDouble() * 2, (float)r.NextDouble() * 2);
            double wait = 4 + r.NextDouble() * 5;
            foreach (var (sh, wr, sd) in shoulders)
            {
                var ruff = sh.CreateTween().SetLoops(); ruff.TweenInterval(wait);
                ruff.TweenProperty(sh, "rotation_degrees", new Vector3(0, -sd * 50, sd * 22), 0.18); ruff.TweenProperty(sh, "rotation_degrees", new Vector3(0, -sd * 78, -sd * 14), 0.25);
            }
        }
        return b;
    }

    /// Birds wheeling round p: each on its own radius, height and speed, banked into the turn, rising and falling.
    void XBirds(Node3D grp, Vector3 p, int n, float rad, Color col, Random r, float s = 1f, bool vulture = false, int kind = -1)
    {
        for (int i = 0; i < n; i++)
        {
            bool cw = i % 3 != 2;
            var piv = new Node3D { Position = p + Vector3.Up * Rf(r, -0.2f, 0.2f), RotationDegrees = new Vector3(0, i * 360f / n + Rf(r, -20, 20), 0) }; grp.AddChild(piv);
            var bob = new Node3D { Position = new Vector3(rad * Rf(r, 0.85f, 1.15f), 0, 0), RotationDegrees = new Vector3(0, cw ? 0 : 180, cw ? 22 : -22) }; piv.AddChild(bob);
            XBird(bob, col, s * Rf(r, 0.9f, 1.08f), true, r, vulture, kind);
            var up = bob.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            up.TweenProperty(bob, "position:y", 0.18f, Rf(r, 2.5f, 4f)); up.TweenProperty(bob, "position:y", -0.15f, Rf(r, 2.5f, 4f));
            var circ = piv.CreateTween().SetLoops(); circ.TweenProperty(piv, "rotation:y", piv.Rotation.Y + (cw ? Mathf.Tau : -Mathf.Tau), Rf(r, 11, 17) * (vulture || kind == 2 ? 1.5f : 1));
        }
    }

    // ---------------------------------------------------------------- Wasteland

    /// A dry riverbed in the badlands: the table on its floor of sun-cracked mud, the old channel winding round it,
    /// layered mesas and buttes close about, a great beast's skeleton half-buried on your left; tumbleweeds roll, a
    /// dust devil wanders, vultures circle, dust blows.
    void CWasteland(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var rocks = new List<Transform3D>();
        // the great mesa on your left, buttes and hoodoos round, smaller further in front
        rocks.Add(XRock(new Vector3(-7.4f, 0, -1.6f), 3.2f, 2.6f, 3.6f, 0.3f));
        rocks.Add(XRock(new Vector3(-6.3f, 0, 1.4f), 1.4f, 1.6f, 1.6f, 1.1f));
        for (int i = 0; i < 60; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + Rf(r, 1.4f, 4.5f), ell.Y + Rf(r, 1.0f, 3.5f));
            if (q.X < -5.5f && MathF.Abs(q.Y) < 3) continue;
            bool front = q.Y > 3.6f; float h = (front ? Rf(r, 0.15f, 0.5f) : Rf(r, 0.5f, 2.2f)), w = Rf(r, 0.4f, 1.4f) * (front ? 0.6f : 1);
            rocks.Add(XRock(new Vector3(q.X, 0, q.Y), w, h, w * Rf(r, 0.7f, 1.3f), Rf(r, 0, 3)));
            if (!front && r.NextDouble() < 0.35) rocks.Add(XRock(new Vector3(q.X + Rf(r, -0.5f, 0.5f), 0, q.Y + Rf(r, -0.5f, 0.5f)), w * 0.3f, h * 1.4f, w * 0.3f, 0));   // a hoodoo
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.48f, BottomRadius = 0.55f, Height = 1, RadialSegments = 9, Rings = 10 }, Shade(XStrataShader), rocks);
        // the dry channel winding round the court, its bed of pebbles and cracked silt
        var bed = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + "\nvarying vec3 wp; void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\nvoid fragment() { float e = abs(UV.x - 0.5) * 2.0; if (e > 0.9 + (w3fbm(wp.xz * 3.0) - 0.5) * 0.3) discard; vec3 c = vec3(0.4, 0.31, 0.22) * (0.75 + 0.35 * w3fbm(wp.xz * 4.0)); float peb = step(0.78, w3n(wp.xz * 40.0)); c = mix(c, vec3(0.42, 0.38, 0.33) * (0.7 + 0.6 * w3n(wp.xz * 90.0)), peb); c *= mix(0.75, 1.0, smoothstep(0.9, 0.5, e)); ALBEDO = c; ROUGHNESS = 0.9; }");
        var ch = new List<Vector2>(); for (int i = 0; i <= 80; i++) { float t = i / 80f, a = Mathf.Lerp(-0.6f, Mathf.Pi + 0.5f, t); var q = SE(a, ell.X + 0.65f + MathF.Sin(t * 9) * 0.15f, ell.Y + 0.55f + MathF.Sin(t * 7) * 0.12f); ch.Add(q); }
        CRibbon(ch, 0.6f, LG + 0.008f, bed);
        // the skeleton on your left: a spine arching out of the ground, ribs, a horned skull resting on the mud
        var boneM = Shade(DBoneShader, ("col", Hx("#d8ccb0")), ("rib", 3f));
        var sc = new Vector3(-5.1f, 0, 1.2f);
        var spine = DBez(sc + new Vector3(-0.3f, -0.1f, -2.4f), sc + new Vector3(0.1f, 0.9f, -1.6f), sc + new Vector3(0.1f, 0.8f, -0.4f), sc + new Vector3(0.2f, 0.15f, 0.4f), 24);
        var vert = new List<Transform3D>();
        for (int i = 0; i < spine.Count; i++) { vert.Add(CBox(spine[i], new Vector3(0.12f, 0.1f, 0.09f))); vert.Add(CBox(spine[i] + Vector3.Up * 0.08f, new Vector3(0.03f, 0.1f, 0.03f))); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, boneM, vert);
        for (int i = 3; i < 17; i += 2)
            foreach (int sd in new[] { -1, 1 })
            {
                var v0 = spine[i]; float hgt = v0.Y + 0.05f;
                DAdd(grp, DTube(DBez(v0, v0 + new Vector3(sd * 0.35f, 0.05f, 0), v0 + new Vector3(sd * 0.55f, -hgt * 0.5f, 0.05f), new Vector3(v0.X + sd * 0.5f, -0.02f, v0.Z + 0.08f), 12), t => 0.028f * (1 - t * 0.5f), 6), boneM);
            }
        var sk = spine[^1];
        DAdd(grp, DTube(DBez(sk, sk + new Vector3(0.05f, 0.05f, 0.2f), sk + new Vector3(0.05f, 0, 0.45f), sk + new Vector3(0, -0.08f, 0.65f), 14), t => 0.16f * (1 - t * 0.6f), 12), boneM);
        foreach (int sd in new[] { -1, 1 }) DAdd(grp, DTube(DBez(sk + new Vector3(sd * 0.12f, 0.1f, 0.05f), sk + new Vector3(sd * 0.3f, 0.3f, -0.05f), sk + new Vector3(sd * 0.4f, 0.4f, 0.15f), sk + new Vector3(sd * 0.35f, 0.42f, 0.32f), 12), t => 0.05f * (1 - t) + 0.004f, 8), boneM);
        // dead shrubs: twisted twigs
        var bark = Shade(DBarkShader, ("col", Hx("#6a5a48")));
        for (int i = 0; i < 22; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + Rf(r, 0.4f, 1.6f), ell.Y + Rf(r, 0.35f, 1.2f)); var b0 = new Vector3(q.X, 0, q.Y);
            for (int j = 0; j < 5; j++) { var d = new Vector3(Rf(r, -1, 1), Rf(r, 0.6f, 1.2f), Rf(r, -1, 1)).Normalized(); float L = Rf(r, 0.2f, 0.45f); DAdd(grp, DTube(DBez(b0, b0 + d * L * 0.4f + new Vector3(Rf(r, -0.05f, 0.05f), 0, 0), b0 + d * L * 0.8f, b0 + d * L + Vector3.Up * 0.03f, 6), t => 0.012f * (1 - t * 0.8f), 4), DMat(DBarkShader, r, 0.02f, Vector3.Right, ("col", Hx("#6a5a48"))), false); }
        }
        // tumbleweeds rolling across; a dust devil; vultures over the mesa; blowing dust
        var tumbleM = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec3 d = normalize(lp); float t = abs(sin(d.x * 30.0 + d.y * 17.0)) * abs(sin(d.y * 26.0 - d.z * 21.0)) * abs(sin(d.z * 28.0 + d.x * 13.0)); if (t < 0.18) discard; ALBEDO = vec3(0.6, 0.48, 0.32) * (0.7 + 0.4 * t); ROUGHNESS = 0.9; }");
        foreach (var (z0, delay) in new[] { (3.75f, 0.0), (-3.9f, 3.0), (3.95f, 7.0) })
        {
            var tw0 = DAdd(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 20, Rings = 12 }, tumbleM);
            tw0.Scale = Vector3.One * 0.38f; tw0.Position = new Vector3(-7, 0.19f, z0);
            var tw = tw0.CreateTween().SetLoops(); tw.TweenInterval(delay);
            tw.TweenProperty(tw0, "position", new Vector3(7, 0.19f, z0 + 0.4f), 9.0).From(new Vector3(-7, 0.19f, z0));
            tw.Parallel().TweenProperty(tw0, "rotation:z", -Mathf.Tau * 6, 9.0).From(0f);
        }
        XDustDevil(grp, new Vector3(5.4f, 0, -2.4f), 2.4f, r);
        XBirds(grp, new Vector3(-3.9f, 2.9f, -1.0f), 3, 1.0f, Hx("#3a2c20"), r, 1.3f, true);
        W3Particles(2, new Color(0.85f, 0.72f, 0.52f, 0.5f), 220, 4f, 1.2f, 0.03f, LG, LG + 0.6f, 0, new Vector3(1, 0.05f, 0.2f), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(22, "#a07e58", 22, "#ac8a62", ell, 7, "#8a6a48");
    }

    // ---------------------------------------------------------------- Necrovalley

    /// A seated Gravekeeper colossus cut from the cliff at p facing +x: plinth, legs, body, arms on the knees, a striped
    /// headcloth, a beard.
    void XColossus(Node3D grp, Vector3 p, float s, Material stone, Material plinthM)
    {
        var X = Vector3.Right; var U = Vector3.Up; var Z = Vector3.Back;
        MeshInstance3D Put(Mesh m, Material mm, Vector3 o, Basis b) { var mi = DAdd(grp, m, mm); mi.Transform = new Transform3D(b, p + o * s); return mi; }
        Basis Sc(float x, float y, float z) => Basis.FromScale(new Vector3(x, y, z) * s);
        Basis Along(Vector3 d, float r, float len) => new Basis(new Quaternion(Vector3.Up, d.Normalized())) * Sc(r * 2, len, r * 2);
        Put(new BoxMesh(), plinthM, new(0, 0.3f, 0), Sc(1.0f, 0.6f, 0.9f));                                                   // plinth
        Put(new BoxMesh(), plinthM, new(0, 0.63f, 0), Sc(1.06f, 0.06f, 0.96f));                                                // its moulding
        var cap = new CapsuleMesh { Radius = 0.5f, Height = 2f, RadialSegments = 16, Rings = 6 };
        var cyl = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 16 };
        Put(new BoxMesh(), stone, new(-0.12f, 0.78f, 0), Sc(0.5f, 0.24f, 0.62f));                                              // the throne seat
        Put(new BoxMesh(), stone, new(-0.32f, 1.35f, 0), Sc(0.12f, 1.2f, 0.66f));                                              // its back
        foreach (int sd in new[] { -1, 1 })
        {
            Put(cap, stone, new(0.08f, 0.98f, sd * 0.13f), Along(X, 0.12f, 0.24f));                                            // thigh
            Put(cyl, stone, new(0.3f, 0.82f, sd * 0.13f), Sc(0.2f, 0.36f, 0.2f));                                              // shin
            Put(new BoxMesh(), stone, new(0.36f, 0.67f, sd * 0.13f), Sc(0.26f, 0.06f, 0.13f));                                 // foot
            Put(cap, stone, new(-0.06f, 1.62f, sd * 0.25f), Along(new Vector3(0.1f, -1, 0), 0.08f, 0.18f));                    // upper arm
            Put(cap, stone, new(0.12f, 1.38f, sd * 0.25f), Along(new Vector3(1, -0.15f, 0), 0.07f, 0.17f));                    // forearm on the thigh
            Put(new SphereMesh { Radius = 0.5f, Height = 1 }, stone, new(0.3f, 1.08f, sd * 0.2f), Sc(0.13f, 0.08f, 0.1f));    // hand on the knee
            Put(new BoxMesh(), stone, new(-0.02f, 1.85f, sd * 0.16f), new Basis(Vector3.Right, sd * 0.25f) * Sc(0.12f, 0.34f, 0.1f));   // headcloth lappet
        }
        Put(cap, stone, new(-0.08f, 1.5f, 0), Sc(0.4f, 0.34f, 0.52f));                                                        // torso
        Put(new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 }, stone, new(-0.08f, 1.88f, 0), Sc(0.33f, 0.18f, 0.5f) * new Basis(Vector3.Up, Mathf.Pi / 4));   // broad shoulders, collar
        Put(new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, stone, new(-0.01f, 2.16f, 0), Sc(0.27f, 0.3f, 0.25f));   // head
        Put(new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 }, stone, new(-0.07f, 2.2f, 0), Sc(0.36f, 0.34f, 0.5f) * new Basis(Vector3.Up, Mathf.Pi / 4));   // the nemes headcloth
        Put(cyl, stone, new(0.1f, 1.94f, 0), Sc(0.06f, 0.18f, 0.06f));                                                         // the plaited beard
        Put(new SphereMesh { Radius = 0.5f, Height = 1 }, stone, new(0.12f, 2.16f, 0), Sc(0.06f, 0.08f, 0.05f));              // nose
    }

    /// The valley of the Gravekeepers: the table on the valley floor of rippled sand over old paving, the cliffs close on
    /// both sides; in the left wall a tomb door between two seated colossi, torches burning; carved niches; sand pours
    /// from the cliff tops; sand blows down the valley; ravens wheel overhead.
    void CNecrovalley(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var wall = new List<Transform3D>();
        // the cliffs: stacked, jagged rock masses down both sides and closing behind
        for (float z = -7f; z <= 6f; z += 0.7f)
        {
            float hL = 3.4f + W3H(z * 3, 1) * 1.2f, hR = 3.0f + W3H(z * 3, 2) * 1.0f;
            wall.Add(XRock(new Vector3(-6.7f - W3H(z, 4) * 0.5f, 0, z), 2.6f, hL, 1.6f, W3H(z, 5) * 6));
            wall.Add(XRock(new Vector3(6.4f + W3H(z, 6) * 0.5f, 0, z), 2.4f, hR, 1.6f, W3H(z, 7) * 6));
        }
        for (float x = -6f; x <= 6f; x += 0.9f) wall.Add(XRock(new Vector3(x, 0, -5.6f - W3H(x, 8) * 0.5f), 1.2f, 3.0f + W3H(x, 9), 1.4f, W3H(x, 10)));
        foreach (var (x, z) in new[] { (-5.5f, -3.3f), (5.2f, -3.4f), (5.4f, 2.6f), (-5.6f, 3.1f) }) wall.Add(XRock(new Vector3(x, 0, z), 0.9f, 1.4f, 1.1f, 0.4f));   // fallen blocks
        W3Many(grp, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.56f, Height = 1, RadialSegments = 16, Rings = 18 }, Shade(XStrataShader, ("jag", 1.0f)), wall);
        // the tomb in the left wall: a doorway, its lintel, two colossi, carved niches, torches
        var carved = new List<Transform3D>();
        var dc = new Vector3(-5.55f, 0, -0.3f);
        var sand = Shade(XMonolithShader, ("base", Hx("#a8865a")), ("rune", 0f), ("grain_amt", 0f));
        var flags = Shade(CStreetShader, ("mode", 24), ("stone", Hx("#a8865a")), ("wet_amt", -1f));
        XColossus(grp, dc + new Vector3(0, 0, -1.25f), 1.0f, sand, flags); XColossus(grp, dc + new Vector3(0, 0, 1.25f), 1.0f, sand, flags);
        // the pylon doorway: battered jambs (tapering prisms), a cavetto cornice, a winged disc over the door
        var jamb = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 };
        foreach (int sd in new[] { -1, 1 }) DAdd(grp, jamb, sand).Transform = new Transform3D(Basis.FromScale(new Vector3(0.5f, 1.95f, 0.36f) * 1.41f) * new Basis(Vector3.Up, Mathf.Pi / 4), dc + new Vector3(0, 0.975f, sd * 0.62f));
        DAdd(grp, new BoxMesh(), sand).Transform = new Transform3D(Basis.FromScale(new Vector3(0.42f, 0.26f, 1.45f)), dc + new Vector3(0, 2.0f, 0));
        DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.36f, Height = 1, RadialSegments = 4 }, sand).Transform = new Transform3D(Basis.FromScale(new Vector3(0.62f, 0.16f, 1.6f) * new Vector3(1.41f, 1, 1.41f)) * new Basis(Vector3.Up, Mathf.Pi / 4), dc + new Vector3(0, 2.2f, 0));
        var disc = W3M(Hx("#c8a050"), 0.35f, 0.6f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.09f, Height = 0.03f, RadialSegments = 20 }, disc).Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2), dc + new Vector3(0.22f, 2.0f, 0));
        foreach (int sd in new[] { -1, 1 }) DAdd(grp, new BoxMesh(), disc).Transform = new Transform3D(new Basis(Vector3.Right, sd * 0.12f) * Basis.FromScale(new Vector3(0.02f, 0.07f, 0.4f)), dc + new Vector3(0.22f, 2.0f, sd * 0.28f));
        for (int i = 0; i < 4; i++) carved.Add(CBox(dc + new Vector3(0.12f, 0.06f + i * 0.12f, 0), new(0.9f - i * 0.2f, 0.12f, 1.0f)));   // steps down to the floor
        W3Many(grp, new BoxMesh(), flags, carved);
        W3Many(grp, new BoxMesh(), W3M(Hx("#0a0604"), 0.95f), new List<Transform3D> { CBox(dc + new Vector3(-0.15f, 0.9f, 0), new(0.1f, 1.8f, 0.98f)) }, false);
        foreach (int sd in new[] { -1, 1 })
        {
            var tp = dc + new Vector3(0.35f, 0, sd * 0.78f);
            DAdd(grp, new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.035f, Height = 1.1f, RadialSegments = 8 }, W3M(Hx("#2a1a10"), 0.8f)).Position = tp + Vector3.Up * 0.55f;
            DFire(tp + Vector3.Up * 1.12f, 0.18f, Hx("#ff8a30"));
        }
        // sand pouring from the cliff tops, glinting as it falls
        var fallM = Shade("shader_type spatial;\nrender_mode unshaded, blend_mix, cull_disabled, depth_draw_never;\n" + W3Noise + "\nvoid fragment() { float s = w3fbm(vec2(UV.x * 8.0, UV.y * 6.0 - TIME * 3.0)); float e = 1.0 - abs(UV.x - 0.5) * 2.0; ALBEDO = vec3(0.88, 0.74, 0.5) * (0.8 + 0.3 * s); ALPHA = smoothstep(0.3, 0.7, s) * e * smoothstep(0.0, 0.1, UV.y) * 0.8; }");
        foreach (var (x, z, h) in new[] { (5.3f, -1.3f, 3.0f), (-5.2f, 2.4f, 3.4f), (2.3f, -4.6f, 3.0f), (5.4f, 1.0f, 2.8f) })
        {
            var q = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.18f, h) }, MaterialOverride = fallM, Position = new Vector3(x, CG + h / 2, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
            q.RotationDegrees = new Vector3(0, x > 0 ? 90 : -90, 0); q.Visible = false; After(2.0, () => { if (IsInstanceValid(q)) q.Visible = true; });
            W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true }, Shade(CStreetShader, ("mode", 23), ("stone", Hx("#d0b080")), ("wet_amt", -1f)), new List<Transform3D> { new(Basis.FromScale(new Vector3(0.9f, 0.35f, 0.9f)), new Vector3(x, 0, z)) });   // the heap it makes
        }
        // potsherds, bones, scattered stones on the floor near the court
        var k = new CCity { R = r, TrimColor = "#a88a64" };
        CScatter(k, 50, (x, z) => SEd(x, z, ell.X + 0.3f, ell.Y + 0.3f) > 1 && MathF.Abs(x) < 5.6f && z > -5.0f, p => CRubble(k, p));
        CCommit(k, grp, Hx("#ffc080"));
        W3Particles(2, new Color(0.9f, 0.78f, 0.55f, 0.45f), 260, 4f, 1.4f, 0.025f, LG, LG + 0.9f, 0, new Vector3(0.05f, 0.05f, 1), Vector2.Zero, new Vector2(5f, 6f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        // ravens: wheeling low over both cliffs and the far end, and perched on the colossi, the lintel and fallen blocks
        var raven = Hx("#1a1a20");
        XBirds(grp, new Vector3(-3.8f, 2.7f, -0.9f), 3, 0.85f, raven, r, 1.15f);
        XBirds(grp, new Vector3(3.9f, 2.6f, 0.9f), 3, 0.85f, raven, r, 1.15f);
        XBirds(grp, new Vector3(0.5f, 2.9f, -3.4f), 2, 0.8f, raven, r, 1.15f);
        foreach (var (pp, yaw) in new[] { (dc + new Vector3(-0.04f, 2.46f, -1.25f), -100f), (dc + new Vector3(-0.04f, 2.46f, 1.25f), -70f), (dc + new Vector3(0.12f, 2.37f, 0.35f), -95f), (new Vector3(-5.5f, 1.5f, -3.3f), -120f), (new Vector3(5.2f, 1.5f, -3.4f), 123f) })
        {
            var perch = new Node3D { Position = pp, RotationDegrees = new Vector3(0, yaw, 0) }; grp.AddChild(perch);
            XBird(perch, raven, 1.15f, false, r);
        }
        CLand(23, "#c8a474", 23, "#d0ac7c", ell, 7, "#a88660");
    }

    // ---------------------------------------------------------------- Mausoleum of the Emperor

    /// The emperor's tomb by night: the table on a forecourt of sandstone flags ringed with carved glyphs; on your left
    /// the shrine: a stepped dais up to the eternal flame on its altar between two obelisks, jackal-headed guardians
    /// either side, sphinxes at the foot of the stair; braziers burn round the court; broken columns and fallen drums,
    /// sand drifting into the corners; embers rise.
    void CMausoleum(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new CCity { R = r, Day = false, LitScale = 0, TrimColor = "#b49a6c", ColStone = Hx("#b8a074") };
        var stone = Shade(CStreetShader, ("mode", 24), ("stone", Hx("#b09468")), ("wet_amt", -1f));
        var blocks = new List<Transform3D>();
        var sc = new Vector3(-6.1f, 0, 0);
        for (int i = 0; i < 5; i++) blocks.Add(CBox(sc + new Vector3(-0.1f * i, 0.1f + i * 0.2f, 0), new(2.4f - i * 0.25f, 0.2f, 3.4f - i * 0.3f)));   // the stepped dais
        for (int i = 0; i < 6; i++) blocks.Add(CBox(sc + new Vector3(1.3f - i * 0.13f, 0.07f + i * 0.14f, 0), new(0.14f, 0.14f + i * 0.28f, 1.1f)));     // the stair up its front
        float top = 1.0f;
        blocks.Add(CBox(sc + new Vector3(-0.3f, top + 0.25f, 0), new(0.7f, 0.5f, 0.8f)));      // the altar
        foreach (int sd in new[] { -1, 1 })
        {
            blocks.Add(CBox(sc + new Vector3(-0.3f, top + 0.08f, sd * 1.0f), new(0.45f, 0.16f, 0.45f)));
            blocks.Add(new Transform3D(Basis.FromScale(new Vector3(0.3f, 2.6f, 0.3f)), sc + new Vector3(-0.3f, top + 1.46f, sd * 1.0f)));   // obelisk shafts
            blocks.Add(CBox(sc + new Vector3(1.35f, 0.25f, sd * 0.85f), new(0.5f, 0.5f, 0.3f)));   // sphinx plinths
            blocks.Add(CBox(sc + new Vector3(0.35f, top + 0.6f, sd * 0.55f), new(0.18f, 1.2f, 0.18f)));   // guardian bodies
        }
        W3Many(grp, new BoxMesh(), stone, blocks);
        var gold = W3M(Hx("#d8b060"), 0.28f, 0.65f, Hx("#3a2808"), 1f);
        var pyr = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 };
        foreach (int sd in new[] { -1, 1 })
        {
            DAdd(grp, pyr, gold).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4) * Basis.FromScale(new Vector3(0.42f, 0.32f, 0.42f)), sc + new Vector3(-0.3f, top + 2.92f, sd * 1.0f));   // gilded pyramidions
            // a jackal-headed guardian: head, snout, tall ears, a staff
            var gp = sc + new Vector3(0.35f, top + 1.3f, sd * 0.55f);
            DAdd(grp, new BoxMesh { Size = new Vector3(0.18f, 0.16f, 0.14f) }, W3M(Hx("#16120e"), 0.4f, 0.3f)).Position = gp;
            DAdd(grp, new BoxMesh { Size = new Vector3(0.18f, 0.07f, 0.07f) }, W3M(Hx("#16120e"), 0.4f, 0.3f)).Position = gp + new Vector3(0.14f, -0.03f, 0);
            foreach (int e in new[] { -1, 1 }) DAdd(grp, pyr, W3M(Hx("#16120e"), 0.4f, 0.3f)).Transform = new Transform3D(Basis.FromScale(new Vector3(0.05f, 0.18f, 0.04f)), gp + new Vector3(-0.02f, 0.16f, e * 0.05f));
            DAdd(grp, new BoxMesh { Size = new Vector3(0.12f, 0.08f, 0.22f) }, gold).Position = gp + new Vector3(0.02f, -0.12f, 0);   // the collar
            DAdd(grp, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 1.5f, RadialSegments = 6 }, gold).Position = gp + new Vector3(0.12f, -0.55f, sd * 0.12f);
            // a sphinx on its plinth: lion body, paws, a headcloth
            var sp = sc + new Vector3(1.35f, 0.5f, sd * 0.85f);
            DAdd(grp, new CapsuleMesh { Radius = 0.1f, Height = 0.45f }, stone).Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2), sp + new Vector3(-0.05f, 0.1f, 0));
            DAdd(grp, new BoxMesh { Size = new Vector3(0.2f, 0.05f, 0.06f) }, stone).Position = sp + new Vector3(0.22f, 0.03f, 0.04f);
            DAdd(grp, new BoxMesh { Size = new Vector3(0.2f, 0.05f, 0.06f) }, stone).Position = sp + new Vector3(0.22f, 0.03f, -0.04f);
            DAdd(grp, new BoxMesh { Size = new Vector3(0.12f, 0.16f, 0.14f) }, stone).Position = sp + new Vector3(0.16f, 0.22f, 0);
            DAdd(grp, pyr, stone).Transform = new Transform3D(new Basis(Vector3.Forward, -0.3f) * Basis.FromScale(new Vector3(0.2f, 0.16f, 0.2f)), sp + new Vector3(0.14f, 0.32f, 0));
        }
        DAdd(grp, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.18f, Height = 0.14f, RadialSegments = 20 }, gold).Position = sc + new Vector3(-0.3f, top + 0.57f, 0);
        DFire(sc + new Vector3(-0.3f, top + 0.6f, 0), 0.6f, Hx("#ff9a30"));   // the eternal flame
        // braziers round the court
        for (int i = 0; i < 8; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * (i + 0.5f) / 8; if (MathF.Cos(a) < -0.75f) continue;
            var q = SE(a, ell.X + 0.45f, ell.Y + 0.4f); var p = new Vector3(q.X, 0, q.Y);
            DAdd(grp, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.12f, Height = 0.45f, RadialSegments = 10 }, stone).Position = p + Vector3.Up * 0.22f;
            DAdd(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.07f, Height = 0.1f, RadialSegments = 14 }, gold).Position = p + Vector3.Up * 0.5f;
            DFire(p + Vector3.Up * 0.52f, 0.22f, Hx("#ff8a30"));
        }
        // broken columns and fallen drums round the court, low walls with reliefs, sand drifts
        foreach (var (x, z, br) in new[] { (5.2f, -2.6f, true), (5.3f, 1.6f, false), (2.6f, -4.0f, true), (-2.2f, -4.1f, false), (4.6f, 3.3f, true), (-4.4f, 3.3f, true) })
            CColumn(k, new Vector3(x, 0, z), 1.6f, 0.14f, br);
        CBlock(k.Walls, 4.9f, -1.0f, 5.3f, 0.8f, 0, 0.55f, Hx("#a88c60"), 70, 4);
        CBlock(k.Walls, -1.0f, -4.6f, 1.6f, -4.25f, 0, 0.5f, Hx("#a88c60"), 71, 4);
        CCommit(k, grp, Hx("#ffb060"));
        W3Particles(0, new Color(1f, 0.6f, 0.2f, 0.9f), 120, 3f, 0.4f, 0.018f, LG + 0.5f, LG + 1.5f, 0, null, new Vector2(-6.4f, 0), new Vector2(0.5f, 0.5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(23, "#6a6250", 24, "#a88c60", ell, 14, "#4a4036");
    }

    // ---------------------------------------------------------------- Molten Destruction

    /// Jagged volcanic rock (boulders, levees, fallen bombs): faceted, pitted with gas holes, ash on the tops; `heat`
    /// makes the foot and the cracks glow where it sits in or beside lava.
    const string XLavaRockShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform float heat = 0.0;
uniform float jag = 0.4;
varying vec3 lp; varying vec3 wp;
float rn(vec3 v, vec2 sd) { return w3fbm(v.xz * 2.3 + v.y * 1.7 + sd) * 0.6 + w3fbm(v.xy * 3.1 - v.z * 1.3 + sd.yx) * 0.4; }
void vertex() {
  vec2 sd = MODEL_MATRIX[3].xz * 3.7;
  lp = VERTEX;
  float n = rn(VERTEX, sd);
  VERTEX += NORMAL * ((mix(n, floor(n * 5.0) / 5.0, 0.6) - 0.5) * jag);
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  vec3 c = vec3(0.1, 0.085, 0.08) * (0.6 + 0.7 * w3fbm(wp.xz * 9.0 + wp.y * 6.0));
  c *= 1.0 - step(0.8, w3n(wp.xz * 70.0 + wp.y * 40.0)) * 0.55;
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  c = mix(c, vec3(0.3, 0.27, 0.25), smoothstep(0.6, 0.95, wn.y) * 0.55 * step(0.45, w3fbm(wp.xz * 4.0)));
  float low = smoothstep(0.1, -0.45, lp.y);
  float crack = smoothstep(0.04, 0.0, abs(w3fbm(wp.xz * 5.0 + wp.y * 3.0) - 0.5));
  EMISSION = vec3(1.0, 0.32, 0.05) * heat * (low * 1.4 + crack * (0.25 + low) * 1.2) * (0.75 + 0.25 * sin(TIME * 1.7 + wp.x * 3.0));
  ALBEDO = c; ROUGHNESS = 0.82;
}";

    /// Basalt columns: hexagonal prisms, cross-fractured in joints, weathered paler on the tops, hot at the foot.
    const string XColumnShader = "shader_type spatial;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float h = w3h(floor(MODEL_MATRIX[3].xz * 13.0));
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  vec3 c = vec3(0.17, 0.16, 0.17) * (0.7 + 0.5 * h) * (0.8 + 0.3 * w3fbm(vec2(wp.y * 6.0, (wp.x + wp.z) * 8.0)));
  float j = fract(wp.y * (2.2 + h * 1.5) + h * 7.0);
  c *= 1.0 - smoothstep(0.45, 0.5, abs(j - 0.5)) * 0.65 * step(wn.y, 0.5);
  c *= 1.0 - smoothstep(0.03, 0.0, abs(w3fbm(vec2(wp.y * 3.0, (wp.x - wp.z) * 5.0)) - 0.5)) * 0.4;
  c = mix(c, vec3(0.3, 0.28, 0.27) * (0.7 + 0.5 * w3n(wp.xz * 30.0)), smoothstep(0.7, 0.95, wn.y));
  EMISSION = vec3(1.0, 0.3, 0.05) * smoothstep(-0.12, -0.3, wp.y) * 0.9;
  ALBEDO = c; ROUGHNESS = 0.72;
}";

    /// A ribbon following pts in 3D (lava down a slope): UV.x across 0..1, UV.y along in metres, width w(t).
    void XRibbon3D(Node3D grp, IList<Vector3> pts, Func<float, float> w, Material m)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        int n = pts.Count; float along = 0;
        for (int i = 0; i < n; i++)
        {
            var tg = (pts[Math.Min(i + 1, n - 1)] - pts[Math.Max(i - 1, 0)]).Normalized();
            var side = tg.Cross(Vector3.Up).Normalized(); var nrm = side.Cross(tg).Normalized();
            if (i > 0) along += (pts[i] - pts[i - 1]).Length();
            float hw = w(i / (float)(n - 1)) / 2;
            st.SetNormal(nrm); st.SetUV(new Vector2(0, along)); st.AddVertex(pts[i] + side * hw);
            st.SetNormal(nrm); st.SetUV(new Vector2(1, along)); st.AddVertex(pts[i] - side * hw);
        }
        for (int i = 0; i < n - 1; i++) { int a = i * 2; st.AddIndex(a); st.AddIndex(a + 2); st.AddIndex(a + 1); st.AddIndex(a + 1); st.AddIndex(a + 2); st.AddIndex(a + 3); }
        DAdd(grp, st.Commit(), m, false);
    }

    /// Charred wood: blocks of charcoal split in a grid, embers breathing in the splits.
    const string XCharShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float len = 1.0;
void fragment() {
  vec2 q = vec2(UV.x * 8.0, UV.y * len * 10.0);
  vec2 cq = fract(q) - 0.5; vec2 ci = floor(q);
  float blk = max(abs(cq.x), abs(cq.y));
  float crack = smoothstep(0.4, 0.5, blk + (w3n(q * 3.0) - 0.5) * 0.14);
  vec3 c = vec3(0.05, 0.045, 0.045) * (0.7 + 0.6 * w3h(ci)) + vec3(0.05) * smoothstep(0.3, 0.0, blk);
  ALBEDO = mix(c, vec3(0.02), crack);
  EMISSION = vec3(1.0, 0.32, 0.05) * crack * step(0.5, w3h(ci + 3.0)) * (0.6 + 0.4 * sin(TIME * 2.0 + ci.x + ci.y * 1.3)) * 1.8;
  ROUGHNESS = 0.6;
}";

    /// Lava in a channel: crust plates riding on it, crowding to the banks, the hot gaps between them, faster in the
    /// middle; ragged edges. Ribbon UV: x across, y along in metres.
    const string XLavaFlowShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float speed = 0.22;
uniform float wid = 0.6;
uniform float pool = 0.0;
uniform vec2 ctr = vec2(0.0);
uniform float prad = 0.78;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
vec3 lvor(vec2 p) {
  vec2 i = floor(p), f = fract(p); float md = 9.0, md2 = 9.0; vec2 id = vec2(0.0);
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
    vec2 g = vec2(float(x), float(y)); vec2 o = vec2(w3h(i + g), w3h(i + g + 5.3));
    float d = length(g + o - f);
    if (d < md) { md2 = md; md = d; id = i + g; } else if (d < md2) md2 = d;
  }
  return vec3(md2 - md, id);
}
void fragment() {
  float e; vec2 q;
  if (pool > 0.5) {
    vec2 rel = wp.xz - ctr; float an = TIME * 0.04; rel = mat2(vec2(cos(an), sin(an)), vec2(-sin(an), cos(an))) * rel;
    e = clamp(length(rel) / prad, 0.0, 1.0); q = rel;
  } else {
    e = abs(UV.x - 0.5) * 2.0;
    q = vec2(UV.x * wid, UV.y - TIME * speed);
    q.x += sin(q.y * 1.3 + TIME * 0.2) * 0.04;
    if (e > 0.88 + (w3fbm(vec2(UV.x * 3.0, UV.y * 4.0)) - 0.5) * 0.3) discard;
  }
  vec2 wq = q * vec2(7.0, 4.5); wq += (vec2(w3fbm(q * 2.5), w3fbm(q * 2.5 + 5.0)) - 0.5) * 2.4;
  vec3 v = lvor(wq * (0.75 + 0.5 * w3fbm(q * 0.6 + 3.0)));
  float plate = step(0.42 - e * 0.4, w3h(v.yz + 3.0));
  float crust = plate * smoothstep(0.03, 0.1 + 0.06 * (1.0 - e), v.x + (w3n(q * 60.0) - 0.5) * 0.05);
  float flick = w3fbm(q * vec2(6.0, 2.0) + vec2(0.0, -TIME * 0.5));
  vec3 hot = mix(vec3(1.0, 0.5, 0.1), vec3(0.85, 0.18, 0.02), smoothstep(0.0, 0.9, e)) * (0.5 + 0.6 * flick);
  vec3 cc = vec3(0.09, 0.07, 0.065) * (0.6 + 0.6 * w3n(q * 40.0));
  ALBEDO = mix(vec3(0.3, 0.08, 0.02), cc, crust);
  EMISSION = hot * (1.0 - crust) * 1.1 + vec3(1.0, 0.3, 0.05) * crust * smoothstep(0.08, 0.0, v.x) * 0.35;
  ROUGHNESS = mix(0.35, 0.9, crust);
}";

    /// The scorched bank either side of a lava channel: black crust glowing nearest the lava, fading out raggedly.
    const string XScorchShader = "shader_type spatial;\nrender_mode cull_disabled, blend_mix, depth_draw_never;\n" + W3Noise + @"
uniform float inner = 0.6;
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0; float d = (e - inner) / (1.0 - inner);
  if (d < -0.05) discard;
  float n = w3fbm(vec2(UV.x * 6.0, UV.y * 5.0));
  ALBEDO = vec3(0.06, 0.05, 0.045) * (0.7 + 0.6 * n);
  EMISSION = vec3(1.0, 0.3, 0.05) * smoothstep(0.45, 0.0, d) * 0.45 * (0.8 + 0.2 * sin(TIME * 1.5 + UV.y * 2.0));
  ALPHA = smoothstep(1.0, 0.55, d + (n - 0.5) * 0.6); ROUGHNESS = 0.9;
}";

    /// The volcano: a concave cone with ribs and gullies, rivulets of lava down it (two great streams toward the court),
    /// hot at the crater, crusting over lower down; ash fans on the flanks. A CylinderMesh of radius 1, open at the
    /// top (a lava lake fills the crater), is reshaped.
    const string XVolcanoShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float rb = 1.65; uniform float rt = 0.32; uniform float h = 1.9; uniform float a0 = 0.0; uniform float a1 = 1.5;
varying float va; varying float vt; varying vec3 wp;
float adiff(float a, float b) { return abs(mod(a - b + 3.14159, 6.28318) - 3.14159); }
float chan(float a, float t) {
  vec2 pa = vec2(cos(a), sin(a));
  float m = smoothstep(0.03, 0.0, abs(w3fbm(pa * 2.6 + vec2(t * 0.5, 1.0)) - 0.5)) * smoothstep(0.0, 0.25, t + 0.1);
  float m2 = smoothstep(0.022, 0.0, abs(w3fbm(pa * 3.4 + vec2(7.0, t * 0.9)) - 0.5)) * smoothstep(0.15, 0.55, t);
  float w = 0.13 - t * 0.07;
  float s0 = smoothstep(w, w * 0.3, adiff(a, a0 + sin(t * 7.0) * 0.07));
  float s1 = smoothstep(w * 0.8, w * 0.25, adiff(a, a1 + sin(t * 6.0 + 1.0) * 0.06));
  return clamp(m + m2 + s0 + s1, 0.0, 1.0);
}
vec3 vpos(float a, float t) {
  vec2 pa = vec2(cos(a), sin(a));
  float g = w3fbm(pa * 1.8 + vec2(t * 2.0, -t * 1.3));
  float rib = pow(abs(sin(a * 9.0 + g * 5.0)), 3.0);
  float r = rt + (rb - rt) * (1.0 - t) * (1.0 - t);
  float calm = smoothstep(0.3, 0.12, min(adiff(a, a0), adiff(a, a1)));   // smooth flank where the two streams run
  r *= 1.0 + (0.07 * rib + (g - 0.5) * 0.18) * (1.0 - t * 0.5) * (1.0 - calm);
  r -= chan(a, t) * 0.035;
  return vec3(pa.x * r, (t - 0.5) * h, pa.y * r);
}
void vertex() {
  float a = atan(VERTEX.z, VERTEX.x);
  float t = clamp(VERTEX.y / h + 0.5, 0.0, 1.0);
  va = a; vt = t;
  vec3 p0 = vpos(a, t);
  NORMAL = normalize(cross(vpos(a, t + 0.01) - p0, vpos(a + 0.01, t) - p0));
  VERTEX = p0;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  float t = vt, a = va;
  {
    vec2 pa = vec2(cos(a), sin(a));
    vec3 c = vec3(0.12, 0.095, 0.085) * (0.55 + 0.6 * w3fbm(pa * 6.0 + vec2(wp.y * 5.0, 0.0))) * (0.85 + 0.3 * w3n(wp.xz * 40.0 + wp.y * 20.0));
    c = mix(c, vec3(0.26, 0.22, 0.2), smoothstep(0.55, 0.8, w3fbm(pa * 3.0 + wp.y * 2.0)) * 0.4 * (1.0 - t));
    float ch = chan(a, t);
    float pulse = 0.55 + 0.3 * sin(t * 26.0 - TIME * 2.4 + a * 3.0);
    vec3 lava = mix(vec3(1.0, 0.28, 0.03), vec3(1.0, 0.72, 0.25), smoothstep(0.5, 1.0, t));
    float over = smoothstep(0.55, 0.75, w3fbm(pa * 8.0 + vec2(t * 12.0 - TIME * 0.3, 0.0)));
    ALBEDO = mix(c, vec3(0.18, 0.05, 0.01), ch);
    EMISSION = lava * ch * pulse * mix(0.6, 2.0, t) * (1.0 - over * 0.7) + vec3(1.0, 0.4, 0.08) * smoothstep(0.92, 1.0, t) * 0.8;
    ROUGHNESS = 0.85;
  }
}";

    /// A charred dead tree: a leaning trunk and crooked limbs of split charcoal with embers in the splits.
    Vector3 XCharTree(Node3D grp, Vector3 b, float h, Random r)
    {
        var m = Shade(XCharShader, ("len", h));
        var lean = new Vector3(Rf(r, -0.25f, 0.25f), 0, Rf(r, -0.25f, 0.25f));
        var top = b + Vector3.Up * h + lean;
        var trunk = DBez(b, b + Vector3.Up * h * 0.35f, top - lean * 0.3f - Vector3.Up * h * 0.2f, top, 14);
        DAdd(grp, DTube(trunk, t => 0.09f * h * (1 - t * 0.8f) + 0.012f, 10), m);
        foreach (var sd in new[] { -1, 1 }) DAdd(grp, DTube(DBez(b, b + new Vector3(sd * 0.1f, 0.02f, 0.05f), b + new Vector3(sd * 0.2f, -0.03f, 0.08f), b + new Vector3(sd * 0.28f, -0.06f, 0.1f), 6), t => 0.04f * (1 - t) + 0.008f, 6), m);   // roots
        for (int i = 0; i < 5; i++)
        {
            float t = 0.4f + i * 0.13f; var p = trunk[(int)(t * (trunk.Count - 1))];
            float a = i * 2.4f + Rf(r, -0.4f, 0.4f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            float L = h * (0.55f - i * 0.07f);
            var end = p + d * L + Vector3.Up * L * Rf(r, 0.2f, 0.7f);
            DAdd(grp, DTube(DBez(p, p + d * L * 0.4f + Vector3.Up * 0.02f, end - d * L * 0.25f - Vector3.Up * L * 0.15f, end, 10), tt => 0.035f * h * (1 - tt * 0.85f) + 0.006f, 7), m);
            var tw = end + d.Rotated(Vector3.Up, 0.9f) * L * 0.35f + Vector3.Up * L * 0.25f;
            DAdd(grp, DTube(DBez(end - d * L * 0.2f, end, tw - Vector3.Up * 0.05f, tw, 6), tt => 0.012f * (1 - tt) + 0.004f, 5), m);
        }
        return top;
    }

    /// Molten Destruction: the table on a plateau of cooled ropy lava whose split lobes still glow; the volcano at the
    /// back on your left, lava running down its flanks in rivulets and two streams that become rivers: one round the
    /// back and the right side into a crusting pool, one down the left that pours off the plateau's edge into the lava
    /// sea; crust plates ride the rivers; basalt columns and charred trees stand about; fallen bombs smoke; the crater
    /// throws up lava and bombs under a column of ash; steam vents hiss; cinders and ash fall.
    void CMolten(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        Vector2 Rim(float a) => LRim(a, 6.4f, 5.6f, 4.8f, 4.1f, 17);
        // the volcano
        var vc = new Vector3(-5.1f, 0, -1.7f); const float VH = 1.75f, VB = 1.4f;
        float A(Vector2 to) => MathF.Atan2(to.Y - vc.Z, to.X - vc.X);
        var footA = new Vector2(vc.X + VB * MathF.Cos(-0.9f), vc.Z + VB * MathF.Sin(-0.9f)); var footB = new Vector2(vc.X + VB * MathF.Cos(1.35f), vc.Z + VB * MathF.Sin(1.35f));
        DAdd(grp, new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = VH, RadialSegments = 140, Rings = 90, CapBottom = false, CapTop = false }, Shade(XVolcanoShader, ("rb", VB), ("rt", 0.28f), ("h", VH), ("a0", A(footA)), ("a1", A(footB)))).Position = vc + Vector3.Up * (VH / 2 - 0.06f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.02f, RadialSegments = 24 }, Shade(XLavaFlowShader, ("pool", 1f), ("ctr", new Vector2(vc.X, vc.Z)), ("prad", 0.3f)), false).Position = vc + Vector3.Up * (VH - 0.14f);
        var cr = vc + Vector3.Up * VH;
        // the eruption: a fountain of lava, bombs flung out, a column of ash, the glow
        W3Particles(0, new Color(0.55f, 0.16f, 0.03f, 0.45f), 30, 1.2f, 2.3f, 0.04f, LG + VH - 0.15f, LG + VH, 0, Vector3.Up, new Vector2(vc.X, vc.Z), new Vector2(0.12f, 0.12f));
        var fx = w3Fx[^1]; fx.VisibilityAabb = new Aabb(new Vector3(-6, -3, -6), new Vector3(12, 12, 12)); ((ParticleProcessMaterial)fx.ProcessMaterial).Gravity = new Vector3(0, -3.5f, 0); ((ParticleProcessMaterial)fx.ProcessMaterial).Spread = 20;
        var bombs = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.12f, Direction = Vector3.Up, Spread = 32, InitialVelocityMin = 2.6f, InitialVelocityMax = 4.2f, Gravity = new Vector3(0, -5f, 0), ScaleMin = 0.6f, ScaleMax = 1.4f, AngularVelocityMin = -200, AngularVelocityMax = 200 };
        var bombMat = Shade(XLavaRockShader, ("heat", 1.6f), ("jag", 0.5f));
        w3Fx.Add(Tmp(new GpuParticles3D { Amount = 16, Lifetime = 2.2, Preprocess = 2, ProcessMaterial = bombs, Position = new Vector3(cr.X, CG + VH, cr.Z), DrawPass1 = new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 8, Rings = 5, Material = bombMat }, VisibilityAabb = new Aabb(new Vector3(-6, -4, -6), new Vector3(12, 12, 12)), Emitting = false }, world));
        var smoke = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.25f, Direction = new Vector3(-0.3f, 1, -0.2f), Spread = 10, InitialVelocityMin = 0.45f, InitialVelocityMax = 0.7f, Gravity = Vector3.Zero, ScaleMin = 1.5f, ScaleMax = 3f, Color = new Color(0.2f, 0.17f, 0.15f, 0.4f) };
        var sgrow = new Curve(); sgrow.AddPoint(new Vector2(0, 0.35f)); sgrow.AddPoint(new Vector2(1, 1.6f)); smoke.ScaleCurve = new CurveTexture { Curve = sgrow };
        var sfade = new Gradient(); sfade.SetColor(0, new Color(1, 1, 1, 0)); sfade.AddPoint(0.15f, Colors.White); sfade.SetColor(sfade.GetPointCount() - 1, new Color(1, 1, 1, 0)); smoke.ColorRamp = new GradientTexture1D { Gradient = sfade };
        w3Fx.Add(Tmp(new GpuParticles3D { Amount = 36, Lifetime = 7, Preprocess = 7, ProcessMaterial = smoke, Position = new Vector3(cr.X - 0.3f, CG + VH + 0.9f, cr.Z - 0.2f), DrawPass1 = new QuadMesh { Size = Vector2.One * 0.5f, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoTexture = W3Dot(), BillboardKeepScale = true } }, VisibilityAabb = new Aabb(new Vector3(-6, -2, -6), new Vector3(12, 14, 12)), Emitting = false }, world));
        DLight(cr + Vector3.Up * 1.3f + new Vector3(0.6f, 0, 0.4f), Hx("#ff6a20"), 1.1f, 4f, true);
        // the rivers
        var r1 = new List<Vector2>(); foreach (var seg in new[] { CWind(footA, new Vector2(3.4f, -3.95f), 0.15f, 3), CWind(new Vector2(3.4f, -3.95f), new Vector2(5.15f, -2.3f), 0.06f, 4), CWind(new Vector2(5.15f, -2.3f), new Vector2(5.05f, 2.35f), 0.14f, 5) }) r1.AddRange(r1.Count == 0 ? seg : seg.Skip(1));
        float ea = MathF.Atan2(3.95f, -3.4f); var edge = Rim(ea);
        var r2 = new List<Vector2>(); foreach (var seg in new[] { CWind(footB, new Vector2(-4.95f, 2.3f), 0.14f, 6), CWind(new Vector2(-4.95f, 2.3f), edge * 0.995f, 0.08f, 7) }) r2.AddRange(r2.Count == 0 ? seg : seg.Skip(1));
        var flowM = Shade(XLavaFlowShader, ("speed", 0.22f), ("wid", 0.55f));
        // down the flank: from the crater lip along each stream's line (the same wobble the shader's glow follows),
        // sitting in its groove, widening to the river's width where it reaches the ground
        foreach (var (a0, w) in new[] { (-0.9f, 0.55f), (1.35f, 0.45f) })
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 40; i++)
            {
                float t = 0.97f * (1 - i / 40f), a = a0 + MathF.Sin(t * 7) * (a0 < 0 ? 0.07f : 0.06f) * (a0 < 0 ? 1 : 1);
                if (a0 > 0) a = a0 + MathF.Sin(t * 6 + 1) * 0.06f - MathF.Sin(1) * 0.06f * (1 - t);
                float rr = 0.28f + (VB - 0.28f) * (1 - t) * (1 - t) - 0.02f;
                pts.Add(vc + new Vector3(MathF.Cos(a) * rr, MathF.Max(0.016f, t * VH - 0.06f + 0.012f), MathF.Sin(a) * rr));
            }
            pts.Add(vc + new Vector3(MathF.Cos(a0) * (VB + 0.05f), 0.016f, MathF.Sin(a0) * (VB + 0.05f)));
            XRibbon3D(grp, pts, t => MathF.Max(0.1f, w * MathF.Pow(t, 0.7f)), flowM);
        }
        foreach (var (path, w) in new[] { (r1, 0.55f), (r2, 0.45f) })
        {
            CRibbon(path, w + 0.75f, LG + 0.009f, Shade(XScorchShader, ("inner", w / (w + 0.75f) * 0.85f)));
            CRibbon(path, w, LG + 0.014f, flowM);
        }
        // levee boulders along the banks, crust plates stranded on them
        var lev = new List<Transform3D>();
        foreach (var (path, w) in new[] { (r1, 0.55f), (r2, 0.45f) })
            for (int i = 1; i < path.Count - 1; i++)
                foreach (int sd in new[] { -1, 1 })
                {
                    if (r.NextDouble() < 0.35) continue;
                    var d = (path[i + 1] - path[i - 1]).Normalized(); var nn = new Vector2(-d.Y, d.X) * sd * (w / 2 + Rf(r, 0.02f, 0.14f));
                    float s = Rf(r, 0.07f, 0.17f);
                    lev.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * Rf(r, 1, 1.6f), s * Rf(r, 0.5f, 0.9f), s)), new Vector3(path[i].X + nn.X, 0.01f, path[i].Y + nn.Y)));
                }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, Shade(XLavaRockShader, ("heat", 0.8f)), lev);
        // the pool where the right river ends: crust plates turning on it, bubbles swelling and bursting, a rocky lip
        var pc = new Vector3(5.1f, 0, 3.1f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.78f, BottomRadius = 0.78f, Height = 0.02f, RadialSegments = 48 }, Shade(XLavaFlowShader, ("pool", 1f), ("ctr", new Vector2(pc.X, pc.Z)), ("prad", 0.78f)), false).Position = pc + Vector3.Up * 0.014f;
        var lip = new List<Transform3D>();
        for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26 + Rf(r, -0.1f, 0.1f); float s = Rf(r, 0.12f, 0.24f); var q = pc + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (0.8f + Rf(r, -0.04f, 0.08f)); if (MathF.Abs(a - 4.6f) < 0.25f) continue; lip.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.3f, s * 0.7f, s)), q)); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, Shade(XLavaRockShader, ("heat", 1.0f)), lip);
        var bubM = W3M(Hx("#401004"), 0.3f, 0, Hx("#ff6a18"), 2.2f);
        for (int i = 0; i < 6; i++)
        {
            var bub = DAdd(grp, new SphereMesh { Radius = 0.1f, Height = 0.1f, IsHemisphere = true, RadialSegments = 14, Rings = 6 }, bubM, false);
            Vector3 Spot() { float a = Rf(r, 0, Mathf.Tau), d = Rf(r, 0.1f, 0.55f); return pc + new Vector3(MathF.Cos(a) * d, 0.02f, MathF.Sin(a) * d); }
            bub.Position = Spot(); bub.Scale = Vector3.One * 0.01f;
            var tw = bub.CreateTween().SetLoops(); tw.TweenInterval(Rf(r, 0.2f, 2.5f));
            tw.TweenProperty(bub, "scale", Vector3.One * Rf(r, 0.7f, 1.4f), Rf(r, 0.8f, 1.5f)).SetTrans(Tween.TransitionType.Sine);
            tw.TweenProperty(bub, "scale", new Vector3(1.6f, 0.05f, 1.6f), 0.08); tw.TweenProperty(bub, "scale", Vector3.One * 0.01f, 0.05);
            tw.TweenCallback(Callable.From(() => bub.Position = Spot()));
        }
        DLight(pc + Vector3.Up * 0.5f, Hx("#ff6a20"), 0.9f, 2.5f, true);
        // the lava fall off the plateau's edge into the sea
        var outD = new Vector3(edge.X, 0, edge.Y).Normalized();
        var fall = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.5f, 0.75f) }, MaterialOverride = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + "\nvoid fragment() { float e = abs(UV.x - 0.5) * 2.0; float s = w3fbm(vec2(UV.x * 5.0, UV.y * 3.0 - TIME * 1.2)); if (e > 0.85 + (s - 0.5) * 0.4) discard; vec3 hot = mix(vec3(1.0, 0.8, 0.3), vec3(1.0, 0.3, 0.04), e); float cr = smoothstep(0.55, 0.7, s); ALBEDO = vec3(0.2, 0.05, 0.01); EMISSION = hot * (1.0 - cr * 0.8) * 1.8; }"), Position = new Vector3(edge.X, LG - 0.32f, edge.Y) + outD * 0.06f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        fall.Rotation = new Vector3(0, MathF.Atan2(outD.X, outD.Z), 0); fall.Visible = false; After(1.5, () => { if (IsInstanceValid(fall)) fall.Visible = true; });
        // basalt column clusters
        var cols = new List<Transform3D>();
        foreach (var (cx, cz, n, hmax) in new[] { (-5.85f, 1.35f, 22, 0.45f), (5.6f, -3.35f, 16, 0.42f), (-1.6f, -4.75f, 10, 0.32f), (3.5f, 4.15f, 8, 0.22f), (-5.6f, 3.1f, 10, 0.35f) })
        {
            var placed = new List<Vector2>();
            for (int tries = 0; placed.Count < n && tries < 400; tries++)
            {
                var q = new Vector2(cx, cz) + new Vector2(Rf(r, -1, 1), Rf(r, -1, 1)) * 0.6f;
                if (placed.Any(o => o.DistanceTo(q) < 0.25f)) continue;
                placed.Add(q);
                float d = q.DistanceTo(new Vector2(cx, cz)) / 0.85f, hh = hmax * (1.05f - d * 0.6f) * Rf(r, 0.6f, 1.05f) + 0.08f;
                cols.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 1)) * new Basis(Vector3.Right, Rf(r, -0.06f, 0.06f)) * Basis.FromScale(new Vector3(Rf(r, 0.24f, 0.3f), hh, Rf(r, 0.24f, 0.3f))), new Vector3(q.X, hh / 2 - 0.05f, q.Y)));
            }
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6, Rings = 1 }, Shade(XColumnShader), cols);
        // charred trees, one still burning
        var burning = XCharTree(grp, new Vector3(5.75f, 0, -0.9f), 1.3f, r);
        XCharTree(grp, new Vector3(-4.6f, 0, -3.95f), 0.9f, r);
        XCharTree(grp, new Vector3(-4.6f, 0, 3.75f), 0.55f, r);
        DFire(burning - Vector3.Up * 0.15f, 0.32f, Hx("#ff7a20"));
        // fallen bombs, still glowing and smoking, and loose boulders
        var fallen = new List<Transform3D>();
        foreach (var (x, z) in new[] { (-4.5f, 2.95f), (4.68f, -0.4f), (1.9f, -4.4f), (-2.3f, 3.85f), (5.7f, 1.3f), (0.8f, 4.0f), (-2.6f, -4.0f) })
        {
            float s = Rf(r, 0.14f, 0.22f);
            fallen.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.2f, s * 0.8f, s)), new Vector3(x, s * 0.2f, z)));
            W3Particles(0, new Color(0.35f, 0.32f, 0.3f, 0.35f), 14, 3f, 0.35f, 0.18f, LG + 0.1f, LG + 0.15f, 0, new Vector3(0.1f, 1, 0), new Vector2(x, z), new Vector2(0.03f, 0.03f));
            w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-2, -1, -2), new Vector3(4, 5, 4));
        }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, Shade(XLavaRockShader, ("heat", 1.3f)), fallen);
        var loose = new List<Transform3D>();
        for (int i = 0; i < 70; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + Rf(r, 0.15f, 1.6f), ell.Y + Rf(r, 0.15f, 1.3f));
            if (new Vector2(q.X - vc.X, q.Y - vc.Z).Length() < VB + 0.1f) continue;
            float s = Rf(r, 0.05f, 0.16f);
            loose.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.3f, s * 0.7f, s)), new Vector3(q.X, 0, q.Y)));
        }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 8 }, Shade(XLavaRockShader), loose);
        // steam vents in the crust, hissing
        foreach (var (x, z) in new[] { (2.4f, 3.75f), (-1.2f, 3.85f), (4.62f, 1.25f), (0.6f, -3.75f) })
        {
            W3Particles(0, new Color(0.92f, 0.9f, 0.88f, 0.3f), 30, 2.2f, 0.55f, 0.18f, LG, LG + 0.05f, 0, new Vector3(0.1f, 1, 0), new Vector2(x, z), new Vector2(0.04f, 0.04f));
            w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-3, -1, -3), new Vector3(6, 6, 6));
            DAdd(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.15f, Height = 0.08f, RadialSegments = 10 }, Shade(XLavaRockShader, ("heat", 0.6f), ("jag", 0.15f))).Position = new Vector3(x, 0.04f, z);
        }
        // cinders and ash falling
        W3Particles(1, new Color(1f, 0.5f, 0.15f, 0.9f), 120, 5f, 0.6f, 0.02f, LG + 0.1f, LG + 3.5f, 0, new Vector3(0.2f, -1, 0), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        W3Particles(2, new Color(0.45f, 0.42f, 0.4f, 0.4f), 140, 7f, 0.3f, 0.03f, LG + 0.1f, LG + 3f, 0, new Vector3(0.3f, -1, 0), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        // the lava sea round the plateau, crusted, veined with heat; spires standing in it
        DSurface(LG - 0.6f, "", @"
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.45; float f = w3fbm(p + vec2(TIME * 0.05, TIME * 0.03));
  float cr = smoothstep(0.06, 0.0, abs(f - 0.5)); float hot = smoothstep(0.6, 0.85, w3fbm(p * 0.55 - TIME * 0.04));
  ALBEDO = vec3(0.07, 0.03, 0.02) * (0.7 + 0.5 * w3fbm(p * 6.0));
  EMISSION = vec3(1.0, 0.28, 0.04) * clamp(cr * 0.9 + hot * 0.7, 0.0, 1.0) * 0.75; ROUGHNESS = 0.8;
}");
        var spires = new List<Transform3D>();
        for (int i = 0; i < 40; i++) { float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 1.1f, 1.6f); float h = Rf(r, 0.6f, 2.0f), w = Rf(r, 0.3f, 0.7f); spires.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(w, h + 1, w)), new Vector3(q.X, -0.9f + (h + 1) / 2, q.Y))); }
        W3Many(grp, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.5f, Height = 1, RadialSegments = 7, Rings = 14 }, Shade(DSpireShader), spires);
        LIsle(Rim, 0.75f, "#232226", "#161416", "#ff4a10", 25, 0.8f, new Color(1f, 0.35f, 0.05f));
        CLand(25, "#232226", 25, "#29272b", ell, 14, "#2a2220", false, 0.8f, new Color(1f, 0.35f, 0.05f));
    }

    // ---------------------------------------------------------------- Mound of the Bound Creator

    /// Weathered monolith stone (the pillars, standing stones): long grain, cracks, lichen, moss at the foot, and rows
    /// of carved runes that glow and breathe when `rune` is on.
    const string XMonolithShader = "shader_type spatial;\n" + W3Noise + @"
uniform float rune = 1.0;
uniform float grain_amt = 1.0;
uniform vec3 base : source_color = vec3(0.34, 0.33, 0.31);
varying vec3 wp; varying vec3 lp;
void vertex() {
  lp = VERTEX; vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  vec2 pa = normalize(VERTEX.xz + vec2(0.0001));
  VERTEX.xz *= 1.0 + (w3fbm(pa * 2.0 + vec2(w.y * 3.0, w.x)) - 0.5) * 0.14;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  float ga = grain_amt * step(abs(normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz).y), 0.6);   // tops weather evenly, not in radial streaks
  float a = atan(lp.z, lp.x); vec2 pa = mix(wp.xz * 1.5 + vec2(wp.y), vec2(cos(a), sin(a)), ga);
  float grain = mix(w3fbm(wp.xz * 5.0 + vec2(wp.y * 4.0, -wp.y * 3.0)), w3fbm(vec2(a * 14.0, wp.y * 1.2)), ga);
  vec3 c = base * (0.6 + 0.6 * grain) * (0.85 + 0.25 * w3n(mix(wp.xz * 40.0 + wp.y * 30.0, vec2(a * 60.0, wp.y * 40.0), ga)));
  c *= 1.0 - smoothstep(0.03, 0.0, abs(w3fbm(pa * 3.0 + vec2(wp.y * 2.0, 5.0)) - 0.5)) * 0.6;
  c = mix(c, vec3(0.18, 0.26, 0.1) * (0.7 + 0.5 * w3n(wp.xz * 40.0 + wp.y * 30.0)), smoothstep(0.22, 0.0, wp.y + 0.3) * step(0.5, w3fbm(pa * 4.0 + vec2(wp.y * 6.0, 0.0))));
  c = mix(c, vec3(0.62, 0.64, 0.46), step(0.72, w3fbm(pa * 6.0 + vec2(wp.y * 5.0, 9.0))) * 0.35);
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  float yy = wp.y * 6.0; float row = floor(yy);
  float inBand = step(0.86, w3h(vec2(row, floor(MODEL_MATRIX[3].x * 7.0 + MODEL_MATRIX[3].z * 3.0)))) * rune * step(abs(wn.y), 0.6);
  vec2 rc = vec2(a * 10.0 / 3.14159, yy); vec2 rf = fract(rc) - 0.5; float k = w3h(floor(rc) + 2.0);
  float st = k < 0.33 ? step(abs(rf.x), 0.07) * step(abs(rf.y), 0.33) + step(abs(rf.y - rf.x * 0.8), 0.07) * step(abs(rf.x), 0.28)
           : k < 0.66 ? step(abs(abs(rf.x) - 0.2 + rf.y * 0.4), 0.07) * step(abs(rf.y), 0.33)
           : step(abs(length(rf) - 0.24), 0.06) + step(abs(rf.x), 0.06) * step(rf.y, -0.1) * step(-0.4, rf.y);
  float rn = clamp(st, 0.0, 1.0) * inBand;
  c *= 1.0 - rn * 0.5;
  c *= 1.0 - smoothstep(0.42, 0.5, abs(fract(yy) - 0.5)) * inBand * 0.5;
  ALBEDO = c;
  EMISSION = vec3(1.0, 0.75, 0.3) * rn * (0.7 + 0.5 * sin(TIME * 1.8 + wp.y * 2.0 + wp.x)) * 1.3;
  ROUGHNESS = 0.88;
}";

    /// Links along a polyline, alternating their turn.
    void XChainPath(Node3D grp, IList<Vector3> pts, Material m, float s = 1f)
    {
        float step = 0.09f * s, acc = 0; int idx = 0;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i]; var b = pts[i + 1]; float L = (b - a).Length(); if (L < 1e-4f) continue; var d = (b - a) / L;
            for (; acc < L; acc += step)
            {
                var link = DAdd(grp, new TorusMesh { InnerRadius = 0.03f * s, OuterRadius = 0.05f * s, Rings = 12, RingSegments = 6 }, m);
                link.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, d)) * new Basis(Vector3.Up, idx++ % 2 == 0 ? 0 : Mathf.Pi / 2) * new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(1, 1, 1.4f)), a + d * acc);
            }
            acc -= L;
        }
    }

    /// One of the creator's pillars at p: a stepped plinth, a shaft of weathered drums (rune rows glowing), a broken
    /// jagged crown, iron bands with rivets, a heavy chain wound round it, an iron eye facing the orb; rubble and moss.
    /// Returns the eye's position for the chain to the orb.
    Vector3 XPillar(Node3D grp, Vector3 p, float h, float rad, Vector3 orb, Random r)
    {
        var stone = Shade(XMonolithShader, ("base", Hx("#56544e")));
        var plain = Shade(XMonolithShader, ("base", Hx("#4c4a46")), ("rune", 0f));
        DAdd(grp, new CylinderMesh { TopRadius = rad * 1.5f, BottomRadius = rad * 1.62f, Height = 0.16f, RadialSegments = 8, Rings = 2 }, plain).Position = p + Vector3.Up * 0.08f;
        DAdd(grp, new CylinderMesh { TopRadius = rad * 1.25f, BottomRadius = rad * 1.32f, Height = 0.13f, RadialSegments = 8, Rings = 2 }, plain).Position = p + Vector3.Up * 0.225f;
        float y = 0.29f; int drums = 5; float dh = (h - y) / drums;
        for (int i = 0; i < drums; i++)
        {
            float rr = rad * (1.02f - i * 0.03f) * Rf(r, 0.97f, 1.03f);
            var d = DAdd(grp, new CylinderMesh { TopRadius = rr * 0.98f, BottomRadius = rr, Height = dh - 0.02f, RadialSegments = 28, Rings = 8 }, stone);
            d.Transform = new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.025f, 0.025f)), p + new Vector3(Rf(r, -0.02f, 0.02f), y + dh / 2, Rf(r, -0.02f, 0.02f)));
            y += dh;
        }
        // the broken top: a last drum split and tipped, weathered chunks lying on the break
        float ta = Rf(r, 0, 6);
        DAdd(grp, new CylinderMesh { TopRadius = rad * 0.86f, BottomRadius = rad * 0.92f, Height = 0.2f, RadialSegments = 28, Rings = 3 }, plain).Transform = new Transform3D(new Basis(new Vector3(MathF.Cos(ta), 0, MathF.Sin(ta)), 0.16f), p + Vector3.Up * (h + 0.07f));
        var chunks = new List<Transform3D>();
        for (int i = 0; i < 3; i++)
        {
            float a = ta + i * 2.1f + Rf(r, -0.3f, 0.3f), cs = rad * Rf(r, 0.35f, 0.55f);
            chunks.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(cs * 1.3f, cs * 0.6f, cs)), p + new Vector3(MathF.Cos(a) * rad * 0.4f, h + 0.2f + cs * 0.15f, MathF.Sin(a) * rad * 0.4f)));
        }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 7, Rings = 4 }, plain, chunks);
        // iron bands with rivets, the chain wound between them, the eye toward the orb
        var iron = W3M(Hx("#2e2a26"), 0.45f, 0.65f);
        var rivets = new List<Transform3D>();
        foreach (float by in new[] { 0.55f, h * 0.5f, h - 0.3f })
        {
            DAdd(grp, new CylinderMesh { TopRadius = rad * 1.04f, BottomRadius = rad * 1.04f, Height = 0.1f, RadialSegments = 32, CapTop = false, CapBottom = false }, iron).Position = p + Vector3.Up * by;
            for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; rivets.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.035f), p + new Vector3(MathF.Cos(a) * rad * 1.05f, by, MathF.Sin(a) * rad * 1.05f))); }
        }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 4 }, iron, rivets);
        var helix = new List<Vector3>();
        float a0 = Rf(r, 0, 6);
        for (int i = 0; i <= 60; i++) { float t = i / 60f, a = a0 + t * Mathf.Tau * 2.2f; helix.Add(p + new Vector3(MathF.Cos(a) * rad * 1.08f, 0.62f + t * (h - 1.0f) - MathF.Sin(t * 20) * 0.015f, MathF.Sin(a) * rad * 1.08f)); }
        XChainPath(grp, helix, iron, 1.15f);
        var toOrb = new Vector3(orb.X - p.X, 0, orb.Z - p.Z).Normalized();
        var eye = p + toOrb * (rad * 1.12f) + Vector3.Up * (h - 0.3f);
        DAdd(grp, new TorusMesh { InnerRadius = 0.06f, OuterRadius = 0.11f, Rings = 18, RingSegments = 8 }, iron).Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(toOrb.X, toOrb.Z)) * new Basis(Vector3.Forward, Mathf.Pi / 2), eye);
        // rubble and moss tufts round the foot
        var k = new List<Transform3D>();
        for (int i = 0; i < 9; i++) { float a = Rf(r, 0, Mathf.Tau), d = rad * Rf(r, 1.7f, 2.4f), s = Rf(r, 0.06f, 0.16f); k.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.8f, s)), p + new Vector3(MathF.Cos(a) * d, s * 0.3f, MathF.Sin(a) * d))); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 8 }, Shade(XLavaRockShader, ("jag", 0.35f)), k);
        return eye + toOrb * 0.1f;
    }

    /// Lightning that strikes: a jagged bolt from a to b with forks, re-shaped on each strike, flashing twice, lighting
    /// the place with a flash.
    void XBolt(Node3D grp, Vector3 a, Vector3 b, Random r, float every = 2.5f, Color? core = null, Color? glow = null)
    {
        var m = W3M(core ?? Hx("#fff8d0"), 0.2f, 0, glow ?? Hx("#ffe878"), 7f);
        var mf = W3M(core ?? Hx("#fff0b0"), 0.2f, 0, glow ?? Hx("#ffd860"), 4f);
        for (int v = 0; v < 3; v++)
        {
            var piv = new Node3D(); grp.AddChild(piv); piv.Visible = false;
            var pts = new List<Vector3>(); int n = 14;
            for (int i = 0; i <= n; i++) { float t = i / (float)n; var p = a.Lerp(b, t); if (i > 0 && i < n) p += new Vector3(Rf(r, -0.16f, 0.16f), Rf(r, -0.16f, 0.16f), Rf(r, -0.16f, 0.16f)) * MathF.Sin(t * Mathf.Pi) * 1.4f; pts.Add(p); }
            DAdd(piv, DTube(pts, t => 0.028f * (1 - t * 0.4f), 5), m, false);
            for (int f = 0; f < 3; f++)
            {
                int at = 3 + r.Next(n - 6); var fp = new List<Vector3> { pts[at] }; var dir = (pts[at + 1] - pts[at]).Normalized();
                for (int i = 1; i <= 5; i++) fp.Add(fp[^1] + (dir + new Vector3(Rf(r, -0.8f, 0.8f), Rf(r, -0.8f, 0.4f), Rf(r, -0.8f, 0.8f))).Normalized() * 0.09f);
                DAdd(piv, DTube(fp, t => 0.014f * (1 - t * 0.7f), 4), mf, false);
            }
            var tw = piv.CreateTween().SetLoops(); tw.TweenInterval(every * 0.4 + r.NextDouble() * every + v * every * 0.5);
            tw.TweenCallback(Callable.From(() => piv.Visible = true)); tw.TweenInterval(0.08); tw.TweenCallback(Callable.From(() => piv.Visible = false));
            tw.TweenInterval(0.06); tw.TweenCallback(Callable.From(() => piv.Visible = true)); tw.TweenInterval(0.05); tw.TweenCallback(Callable.From(() => piv.Visible = false));
        }
    }

    /// A tattered banner on a pole, streaming in the wind: dark cloth, a gold rune, a ragged fly edge.
    void XBanner(Node3D grp, Vector3 p, float h, float yaw, Color cloth, Random r)
    {
        var wood = W3M(Hx("#2a2018"), 0.8f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.03f, Height = h, RadialSegments = 8 }, wood).Position = p + Vector3.Up * h / 2;
        DAdd(grp, new SphereMesh { Radius = 0.04f, Height = 0.08f, RadialSegments = 8, Rings = 4 }, W3M(Hx("#a08040"), 0.35f, 0.7f)).Position = p + Vector3.Up * (h + 0.03f);
        var m = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 cloth : source_color;
uniform float seed = 0.0;
void vertex() {
  float w = UV.x;
  VERTEX.z += (sin(UV.x * 7.0 - TIME * 4.5 + seed) * 0.07 + sin(UV.x * 13.0 - TIME * 7.0 + seed) * 0.02) * w;
  VERTEX.y -= w * w * 0.05;
}
void fragment() {
  float rag = w3fbm(vec2(UV.y * 9.0 + seed, 1.0));
  if (UV.x > 0.82 + (rag - 0.5) * 0.35) discard;
  if (w3n(UV * vec2(30.0, 24.0) + seed) > 0.93 && UV.x > 0.4) discard;
  vec3 c = cloth * (0.75 + 0.35 * w3fbm(UV * vec2(20.0, 3.0))) * (0.85 + 0.15 * sin(UV.y * 300.0));
  vec2 q = (UV - vec2(0.32, 0.45)) * vec2(1.6, 1.0);
  float g = step(abs(length(q) - 0.16), 0.025) + step(abs(q.x), 0.022) * step(abs(q.y), 0.24) + step(abs(q.y + 0.08), 0.022) * step(abs(q.x), 0.12);
  c = mix(c, vec3(0.75, 0.58, 0.25), clamp(g, 0.0, 1.0));
  float hem = step(UV.y, 0.04) + step(0.96, UV.y);
  c = mix(c, vec3(0.6, 0.45, 0.2), hem * 0.6);
  ALBEDO = c; ROUGHNESS = 0.9; BACKLIGHT = vec3(0.3);
}", ("cloth", cloth), ("seed", Rf(r, 0, 10)));
        var piv = new Node3D { Position = p + Vector3.Up * (h - 0.3f), Rotation = new Vector3(0, yaw, 0) }; grp.AddChild(piv);
        var q = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(0.55f, 0.5f), SubdivideWidth = 20, SubdivideDepth = 4, Orientation = PlaneMesh.OrientationEnum.Z }, MaterialOverride = m, Position = new Vector3(0.29f, 0, 0) };
        piv.AddChild(q);
        DAdd(piv, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.3f, RadialSegments = 6 }, wood).Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2), new Vector3(0.15f, 0.25f, 0));
    }

    /// The summit where the creator lies bound: the table on an ancient ring of grey flagstones carved with a band of
    /// glowing runes, at the top of a peak with the storm wheeling round and below it; on your left three great broken
    /// pillars of rune-carved stone, bound in iron and wound with chains, their chains converging on a blazing orb held
    /// between them, its rune rings turning, lightning striking out of it to the pillars and the ground; standing
    /// stones round the court, tattered banners streaming in the wind.
    void CBoundCreator(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        Vector2 Rim(float a) => LRim(a, 6.6f, 5.2f, 4.4f, 4.0f, 23);
        LIsle(Rim, 5f, "#5a6048", "#55554e", "#3a4050", 3);
        // the orb and the pillars round it
        var oc = new Vector3(-4.75f, 1.95f, -0.05f);
        var spots = new[] { (new Vector3(-4.55f, 0, -1.85f), 2.05f, 0.42f), (new Vector3(-4.7f, 0, 1.95f), 2.2f, 0.42f), (new Vector3(-5.6f, 0, -0.05f), 2.5f, 0.48f) };
        var iron = W3M(Hx("#2e2a26"), 0.45f, 0.65f);
        var orb = new Node3D { Position = oc }; grp.AddChild(orb);
        DAdd(orb, new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 32, Rings = 16 }, Shade("shader_type spatial;\nrender_mode unshaded;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec3 d = normalize(lp); float sw = w3fbm(vec2(atan(d.z, d.x) * 2.0 + TIME * 0.6, d.y * 3.0 - TIME * 0.4)); vec3 c = mix(vec3(1.0, 0.72, 0.25), vec3(1.0, 0.98, 0.85), smoothstep(0.35, 0.75, sw)); ALBEDO = c * (1.4 + 0.3 * sin(TIME * 2.0)); }"), false);
        var rays = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 1.9f }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + "\nvoid vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }\nvoid fragment() { vec2 q = UV * 2.0 - 1.0; float d = length(q); float a = atan(q.y, q.x); float ray = pow(abs(sin(a * 7.0 + TIME * 0.4)), 10.0) + pow(abs(sin(a * 11.0 - TIME * 0.7 + 1.0)), 14.0) * 0.7; float glow = smoothstep(1.0, 0.2, d) * 0.5 + ray * smoothstep(1.0, 0.25, d) * (0.6 + 0.4 * w3fbm(vec2(a * 3.0, TIME))); ALBEDO = vec3(1.0, 0.8, 0.4) * glow * 0.9; }") };
        orb.AddChild(rays);
        var runeRing = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled;\n" + W3Noise + "\nvoid fragment() { vec2 q = vec2(UV.x * 48.0, UV.y); float k = w3h(vec2(floor(q.x), 1.0)); vec2 f = vec2(fract(q.x) - 0.5, UV.y - 0.5); float g = k < 0.5 ? step(abs(f.x), 0.12) : step(abs(abs(f.x) - 0.25 + f.y * 0.5), 0.12); ALBEDO = mix(vec3(0.5, 0.32, 0.1), vec3(1.0, 0.9, 0.55), g) * (1.2 + 0.4 * sin(TIME * 3.0 + UV.x * 20.0)); }");
        foreach (var (rr, tilt, per) in new[] { (0.5f, 0.5f, 7f), (0.62f, -0.9f, -11f) })
        {
            var ring = new Node3D { Rotation = new Vector3(tilt, 0, tilt * 0.6f) }; orb.AddChild(ring);
            DAdd(ring, new TorusMesh { InnerRadius = rr - 0.025f, OuterRadius = rr, Rings = 64, RingSegments = 6 }, runeRing, false);
            var spin = ring.CreateTween().SetLoops(); spin.TweenProperty(ring, "rotation:y", MathF.Sign(per) * Mathf.Tau, MathF.Abs(per)).From(0f);
        }
        var pulse = orb.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); pulse.TweenProperty(orb, "scale", Vector3.One * 1.07f, 1.2); pulse.TweenProperty(orb, "scale", Vector3.One, 1.2);
        foreach (var (p, h, rad) in spots)
        {
            var eye = XPillar(grp, p, h, rad, oc, r);
            var toEye = (eye - oc).Normalized();
            var pts = new List<Vector3>(); for (int i = 0; i <= 20; i++) { float t = i / 20f; pts.Add((oc + toEye * 0.34f).Lerp(eye, t) + Vector3.Down * 0.12f * 4 * t * (1 - t)); }
            XChainPath(grp, pts, iron, 1.2f);
            XBolt(grp, oc, p + Vector3.Up * h * 0.75f + new Vector3(oc.X - p.X, 0, oc.Z - p.Z).Normalized() * rad, r, 2.2f);
        }
        XBolt(grp, oc, new Vector3(-3.95f, 0.02f, -0.6f), r, 4f);
        XBolt(grp, oc, new Vector3(-4.2f, 0.02f, 1.0f), r, 5f);
        DLight(oc, Hx("#ffc060"), 2.4f, 5.5f, true);
        // the court's edge: standing stones (some fallen, broken), banners streaming
        var stones = new List<Transform3D>();
        var k = new CCity { R = r, TrimColor = "#7a7a72" };
        for (int i = 0; i < 16; i++)
        {
            float a = -1.75f + i * 0.24f; var q = SE(a, ell.X + 0.45f, ell.Y + 0.42f);
            if (q.X < -3.9f) continue;
            if (W3H(i, 3) < 0.28f) { CRubble(k, new Vector3(q.X, 0, q.Y)); var fl = q * 1.04f; stones.Add(new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Forward, 1.45f) * Basis.FromScale(new Vector3(0.22f, 0.55f, 0.2f)), new Vector3(fl.X, 0.1f, fl.Y))); continue; }
            float hh = q.Y > 3 ? 0.32f : Rf(r, 0.6f, 1.05f);
            stones.Add(new Transform3D(new Basis(Vector3.Up, -a) * new Basis(Vector3.Forward, Rf(r, -0.08f, 0.08f)) * Basis.FromScale(new Vector3(0.24f, hh, 0.17f)), new Vector3(q.X, hh / 2 - 0.03f, q.Y)));
        }
        W3Many(grp, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6, Rings = 6 }, Shade(XMonolithShader, ("base", Hx("#6a6860"))), stones);
        foreach (var (x, z, h, yaw) in new[] { (-1.7f, -3.4f, 0.9f, 0.5f), (1.9f, -3.4f, 0.9f, 0.4f), (4.85f, -1.5f, 1.1f, 0.3f), (4.85f, 2.3f, 1.1f, 0.2f), (-4.4f, 3.1f, 1.2f, 0.2f) })
            XBanner(grp, new Vector3(x, 0, z), h, yaw, Hx("#3a2440"), r);
        CScatter(k, 70, (x, z) => SEd(x, z, ell.X + 0.5f, ell.Y + 0.45f) > 1 && x > -4.3f, p => { if (r.NextDouble() < 0.55) CBush(k, p, Rf(r, 0.35f, 0.7f)); else CRubble(k, p); });
        CCommit(k, grp, Hx("#ffd080"));
        // storm clouds wheeling round the peak, below and level with it
        var x2 = new LX { PuffLit = Hx("#8a909e"), PuffShade = Hx("#2a2e3a") };
        var swirl = new Node3D(); grp.AddChild(swirl);
        var pf = new List<Transform3D>();
        for (int i = 0; i < 520; i++) { float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 1.05f, 2.4f); float s2 = Rf(r, 0.8f, 2.0f); pf.Add(new Transform3D(Basis.FromScale(new Vector3(s2 * 1.4f, s2 * 0.6f, s2 * 1.4f)), new Vector3(q.X, Rf(r, -2.6f, -0.6f), q.Y))); }
        W3Many(swirl, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 }, Shade(LPuffShader, ("lit", x2.PuffLit), ("shade", x2.PuffShade), ("deep", Hx("#1a1e28"))), pf, false);
        var turn = swirl.CreateTween().SetLoops(); turn.TweenProperty(swirl, "rotation:y", Mathf.Tau, 90).From(0f);
        DMist(LG - 1.2f, Hx("#3a4050"), 0.8f, 0.35f, 2.5f);
        W3Particles(2, new Color(0.8f, 0.85f, 0.9f, 0.35f), 200, 3f, 1.6f, 0.02f, LG, LG + 1.5f, 0, new Vector3(1, 0, 0.3f), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        W3Particles(0, new Color(1f, 0.85f, 0.45f, 0.8f), 50, 3f, 0.25f, 0.025f, LG + 1.2f, LG + 2.8f, 0, Vector3.Up, new Vector2(oc.X, oc.Z), new Vector2(0.7f, 0.7f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-3, -3, -3), new Vector3(6, 6, 6));
        CLand(24, "#6e6e66", 24, "#7a7a72", ell, 14, "#6a6a62", false, 0.7f, new Color(1f, 0.78f, 0.35f));
    }

    void DesertRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "719  Wasteland · built", new (string, Func<Task>)[] { ("A · a dry riverbed in the badlands: cracked mud, mesas, a buried skeleton, tumbleweeds, a dust devil, vultures", () => CityShow("Wasteland", CWasteland, "desert")) });
        add(G, "720  Necrovalley · built", new (string, Func<Task>)[] { ("A · the Gravekeepers' canyon: a tomb door between colossi on your left, torches, sand pouring from the cliffs", () => CityShow("Necrovalley", CNecrovalley, "desert")) });
        add(G, "721  Mausoleum of the Emperor · built", new (string, Func<Task>)[] { ("A · the emperor's tomb by night: the eternal flame between obelisks on your left, jackal guards, braziers", () => CityShow("Mausoleum of the Emperor", CMausoleum, "tomb")) });
        add(G, "722  Molten Destruction · built", new (string, Func<Task>)[] { ("A · a basalt plateau among lava rivers, the volcano erupting on your left, steam vents, falling cinders", () => CityShow("Molten Destruction", CMolten, "volcano")) });
        add(G, "723  Mound of the Bound Creator · built", new (string, Func<Task>)[] { ("A · a summit in a wheeling storm: three chained pillars hold a glowing orb on your left, lightning", () => CityShow("Mound of the Bound Creator", CBoundCreator, "storm")) });
    }
}
