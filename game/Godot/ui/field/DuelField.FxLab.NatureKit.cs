using Godot;

namespace PoC.Game.UI;

/// NATURE worlds (2026-11-27, lab rows 724+): Forest, Sogen, Mountain, Gaia Power, Jurassic World, Rising Air Current.
/// Same rules as the Dark and Desert sets: each its own idea, the landmark on your left, detail packed round the table,
/// a plain field under the cards, and something always moving (wind in the grass and the leaves, birds, water, light).
public partial class DuelField
{
    // ---------------------------------------------------------------- shared shaders

    /// Leaf clumps: lumpy, made of little lit leaves with dark gaps between, warm on the sunlit tops, dark in the
    /// hollows, swaying in the wind by height.
    const string NLeafShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform vec3 leaf : source_color = vec3(0.3, 0.55, 0.22);
uniform vec3 leaf_b : source_color = vec3(0.22, 0.45, 0.2);
uniform float sway = 0.04;
uniform float lumpy = 0.5;
uniform float glow = 0.0;
varying vec3 wp; varying float ao; varying vec3 org;
void vertex() {
  org = MODEL_MATRIX[3].xyz;
  float d = w3fbm(VERTEX.xz * 2.2 + VERTEX.y * 1.7 + org.xz * 3.0);
  float d2 = w3n(VERTEX.xy * 7.0 + org.zx * 3.0);
  float disp = (d - 0.5) * lumpy * 2.0 + (d2 - 0.5) * 0.14;
  VERTEX += NORMAL * disp * 0.5;
  ao = clamp(0.55 + disp * 1.4, 0.0, 1.0);
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float s = sin(TIME * 1.3 + org.x * 0.8 + org.z * 0.6) + 0.5 * sin(TIME * 2.7 + org.z * 1.7);
  w.xz += vec2(0.8, 0.4) * s * sway * max(0.0, w.y + 0.3);
  VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
  wp = w;
}
void fragment() {
  vec3 fn = normalize(cross(dFdx(wp), dFdy(wp))); vec3 vn = normalize((VIEW_MATRIX * vec4(fn, 0.0)).xyz); if (dot(vn, NORMAL) < 0.0) vn = -vn;
  NORMAL = normalize(mix(NORMAL, vn, 0.45));
  float h = w3h(floor(org.xz * 7.0));
  vec3 base = mix(leaf, leaf_b, h);
  vec3 g = wp * 18.0;
  float cel = w3n(g.xz + g.y * 1.3) * 0.6 + w3n(g.xy * 1.7 - g.z) * 0.4;
  vec3 c = base * (0.55 + 0.6 * cel) * mix(0.45, 1.0, smoothstep(0.25, 0.45, cel));
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  c *= mix(0.5, 1.1, ao) * (0.75 + 0.35 * clamp(wn.y, 0.0, 1.0));
  c = mix(c, c * vec3(1.15, 1.12, 0.7), smoothstep(0.6, 1.0, wn.y) * 0.4);
  ALBEDO = c; ROUGHNESS = 0.8; SPECULAR = 0.3; BACKLIGHT = base * 0.4;
  EMISSION = base * glow * step(0.82, cel) * (0.6 + 0.4 * sin(TIME * 2.0 + org.x * 3.0));
}";

    /// Conifer tiers (cones): ragged drooping edges, needle streaks, dark beneath, snow on top if asked; sway.
    const string NNeedleShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 leaf : source_color = vec3(0.16, 0.3, 0.18);
uniform float sway = 0.03;
uniform float snow = 0.0;
varying vec3 lp; varying vec3 org; varying vec3 wp;
void vertex() {
  lp = VERTEX; org = MODEL_MATRIX[3].xyz;
  float a = atan(VERTEX.z, VERTEX.x);
  float rag = w3n(vec2(a * 6.0 + org.x * 5.0, org.z)) * 0.5 + 0.5 * abs(sin(a * 11.0 + org.x));
  float rim = smoothstep(0.1, -0.5, VERTEX.y);
  VERTEX.xz *= 1.0 + (rag - 0.5) * 0.35 * rim;
  VERTEX.y -= rim * rag * 0.18;
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  w.xz += vec2(0.8, 0.4) * sin(TIME * 1.2 + org.x * 0.7 + org.z * 0.5) * sway * max(0.0, w.y + 0.3);
  VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz; wp = w;
}
void fragment() {
  float a = atan(lp.z, lp.x);
  float st = w3n(vec2(a * 40.0, lp.y * 10.0 + org.x)) * 0.6 + w3n(vec2(a * 90.0, lp.y * 24.0)) * 0.4;
  vec3 c = leaf * (0.55 + 0.6 * st) * (0.8 + 0.3 * w3h(floor(org.xz * 9.0)));
  c *= mix(0.45, 1.05, smoothstep(-0.5, 0.4, lp.y));
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  if (!FRONT_FACING) c *= 0.4;
  c = mix(c, vec3(0.9, 0.93, 0.97), snow * smoothstep(0.5, 0.9, wn.y) * step(0.35, st));
  ALBEDO = c; ROUGHNESS = 0.85; BACKLIGHT = leaf * 0.3;
}";

    /// Bark on merged tube meshes (UV.x round each limb): furrows, moss on the upper side and near the ground; a
    /// travelling green glow in the furrows when `glow` is on (Gaia's roots).
    const string NBarkShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.32, 0.26, 0.2);
uniform vec3 moss : source_color = vec3(0.22, 0.34, 0.12);
uniform float moss_amt = 0.5;
uniform float furrow = 10.0;
uniform float glow = 0.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 q = vec2(UV.x * furrow, wp.y * 4.0 + UV.y * 3.0);
  float f = abs(mix(w3fbm(vec2(q.x * 1.6, q.y * 0.6)), w3fbm(vec2(q.x * 1.6 - furrow * 1.6, q.y * 0.6)), UV.x) - 0.5);
  float ridge = smoothstep(0.0, 0.16, f);
  float det = mix(w3n(q * vec2(5.0, 3.0)), w3n((q - vec2(furrow, 0.0)) * vec2(5.0, 3.0)), UV.x);
  vec3 c = col * (0.4 + 0.7 * ridge) * (0.85 + 0.25 * det);
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  float m = (smoothstep(0.3, 0.8, wn.y) * 0.8 + smoothstep(0.3, -0.25, wp.y) * 0.6) * smoothstep(0.45, 0.72, w3fbm(wp.xz * 1.5 + wp.y + 3.0)) * moss_amt * 1.6;
  c = mix(c, moss * (0.7 + 0.5 * w3n(wp.xz * 30.0 + wp.y * 20.0)), clamp(m, 0.0, 0.85));
  ALBEDO = c; ROUGHNESS = 0.9;
  float flow = 0.5 + 0.5 * sin(UV.y * 14.0 - TIME * 2.2);
  float vein = smoothstep(0.035, 0.0, f) * (1.0 - clamp(m, 0.0, 1.0));
  EMISSION = vec3(0.35, 1.0, 0.45) * glow * vein * (0.3 + 1.2 * flow);
}";

    /// A frond (fern, tree fern, cycad): leaflets either side of a rib, drooping, swaying.
    const string NFernShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.25, 0.5, 0.18);
uniform float sway = 0.03;
uniform float stiff = 0.0;
void vertex() { vec3 o = MODEL_MATRIX[3].xyz; VERTEX.y += sin(TIME * 1.7 + o.x * 3.0 + o.z * 2.0) * sway * UV.y; }
void fragment() {
  float t = UV.y; float x = abs(UV.x - 0.5) * 2.0;
  float env = sin(clamp(t * 1.1 + 0.05, 0.0, 1.0) * 3.1416);
  float pin = fract(t * mix(18.0, 11.0, stiff) - x * 0.35);
  float lw = env * mix(0.35 + 0.65 * smoothstep(0.0, 0.45, pin) * smoothstep(1.0, 0.55, pin), 0.9 * step(0.15, pin), stiff);
  if (x > lw && x > 0.05) discard;
  float rib = smoothstep(0.06, 0.0, x);
  vec3 c = col * (0.65 + 0.45 * t) * (0.85 + 0.25 * w3n(UV * vec2(30.0, 60.0))) * (0.8 + 0.3 * w3h(floor(MODEL_MATRIX[3].xz * 11.0)));
  c *= 0.75 + 0.35 * smoothstep(0.0, 0.6, pin);
  c = mix(c, col * 0.5 + vec3(0.06, 0.04, 0.0), rib);
  ALBEDO = c; ROUGHNESS = 0.7; BACKLIGHT = col * 0.5;
}";

    /// Grass blades in wind: waves of gusts sweeping across (the blades bow and catch the light), a flutter, dry
    /// patches, cloud shadows drifting over.
    const string NGrassShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 root : source_color = vec3(0.12, 0.22, 0.06);
uniform vec3 tip : source_color = vec3(0.55, 0.7, 0.25);
uniform vec3 dry : source_color = vec3(0.7, 0.65, 0.35);
uniform float dry_amt = 0.3;
uniform float wind = 1.0;
uniform vec2 wdir = vec2(1.0, 0.35);
uniform float shadows = 1.0;
varying vec3 org; varying float hgt; varying float gst;
void vertex() {
  org = MODEL_MATRIX[3].xyz; hgt = UV.y;
  vec2 d = normalize(wdir);
  float bh = length(MODEL_MATRIX[1].xyz);
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float ph = dot(org.xz, d) * 0.9 - TIME * 1.5 + w3n(org.xz * 0.3) * 2.0;
  float g = 0.5 + 0.5 * sin(ph); g = g * g; gst = g;
  float fl = sin(TIME * 5.0 + org.x * 13.0 + org.z * 7.0) * 0.15;
  float bend = (0.2 + 0.9 * g + fl) * wind * UV.y * UV.y;
  w.xz += d * bend * bh * 0.6; w.y -= bend * bend * bh * 0.2;
  VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
}
void fragment() {
  vec3 c = mix(root, tip, hgt) * (0.8 + 0.35 * w3h(floor(org.xz * 9.0)));
  c = mix(c, dry * (0.6 + 0.5 * hgt), smoothstep(0.55, 0.75, w3fbm(org.xz * 0.35 + 5.0)) * dry_amt);
  c *= 0.85 + 0.4 * gst * hgt;
  c *= 1.0 - 0.32 * shadows * smoothstep(0.55, 0.72, w3fbm(org.xz * 0.16 + vec2(TIME * 0.05, TIME * 0.02)));
  ALBEDO = c; ROUGHNESS = 0.75; SPECULAR = 0.3; BACKLIGHT = tip * 0.35;
}";

    /// Rock: faceted (flat facets from the screen-space normal), grain, faint strata, lichen; moss on the tops and snow
    /// above a line where asked.
    const string NRockShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + @"
uniform vec3 base : source_color = vec3(0.45, 0.43, 0.4);
uniform vec3 moss : source_color = vec3(0.22, 0.34, 0.12);
uniform float moss_amt = 0.0;
uniform float snow = 0.0;
uniform float snow_line = 0.5;
uniform float jag = 0.35;
varying vec3 wp;
void vertex() {
  vec2 sd = MODEL_MATRIX[3].xz * 2.3;
  float n = w3fbm(VERTEX.xz * 2.0 + VERTEX.y * 1.5 + sd) * 0.65 + w3fbm(VERTEX.xy * 3.3 - VERTEX.z * 1.1 + sd.yx) * 0.35;
  VERTEX += NORMAL * (mix(n, floor(n * 6.0) / 6.0, 0.55) - 0.5) * jag;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  vec3 fn = normalize(cross(dFdx(wp), dFdy(wp))); if (dot(fn, wn) < 0.0) fn = -fn;
  NORMAL = normalize((VIEW_MATRIX * vec4(fn, 0.0)).xyz);
  vec3 c = base * (0.65 + 0.5 * w3fbm(wp.xz * 4.0 + wp.y * 3.0)) * (0.85 + 0.25 * w3n(wp.xz * 40.0 + wp.y * 30.0));
  c *= 0.9 + 0.1 * sin(wp.y * 14.0 + w3fbm(wp.xz * 2.0) * 4.0);
  float up = smoothstep(0.35, 0.85, fn.y);
  c = mix(c, moss * (0.7 + 0.5 * w3n(wp.xz * 30.0)), up * moss_amt * step(0.4, w3fbm(wp.xz * 3.0 + wp.y)));
  c = mix(c, vec3(0.62, 0.66, 0.5), step(0.78, w3fbm(wp.xz * 7.0 + wp.y * 5.0)) * 0.25);
  float sn = snow * smoothstep(snow_line, snow_line + 0.25, wp.y) * smoothstep(0.62, 0.85, fn.y) * smoothstep(0.35, 0.55, w3fbm(wp.xz * 2.5 + wp.y));
  c = mix(c, vec3(0.92, 0.94, 0.98) * (0.9 + 0.1 * w3n(wp.xz * 20.0)), clamp(sn * 1.6, 0.0, 1.0));
  ALBEDO = c; ROUGHNESS = 0.85;
}";

    /// Still water (a tarn, a lake) on a disc: deeper in the middle, ripples catching the sky, rings from things
    /// touching the surface.
    const string NWaterShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 deep : source_color = vec3(0.05, 0.12, 0.16);
uniform vec3 shallow : source_color = vec3(0.2, 0.32, 0.3);
uniform vec2 ctr = vec2(0.0);
uniform vec2 rad = vec2(1.0);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 q = (wp.xz - ctr) / rad; float d = length(q);
  if (d > 1.0) discard;
  vec2 p = wp.xz * 3.0;
  float n1 = w3fbm(p + vec2(TIME * 0.15, TIME * 0.1)), n2 = w3fbm(p * 1.7 - vec2(TIME * 0.12, -TIME * 0.08));
  float ring = 0.0;
  for (int i = 0; i < 3; i++) { vec2 c2 = ctr + (vec2(w3h(vec2(float(i), floor(TIME * 0.3 + float(i) * 0.37))), w3h(vec2(float(i) + 4.0, floor(TIME * 0.3 + float(i) * 0.37)))) - 0.5) * rad * 1.2; float age = fract(TIME * 0.3 + float(i) * 0.37); ring += sin(length(wp.xz - c2) * 40.0 - age * 30.0) * smoothstep(0.3, 0.0, abs(length(wp.xz - c2) - age * 0.5)) * (1.0 - age); }
  NORMAL_MAP = normalize(vec3((n1 - n2) * 0.6 + ring * 0.08, (n2 - 0.5) * 0.6 + ring * 0.08, 1.0)) * 0.5 + 0.5;
  ALBEDO = mix(deep, shallow, smoothstep(0.55, 1.0, d)); ROUGHNESS = 0.04; SPECULAR = 0.8; METALLIC = 0.1;
}";

    /// A butterfly's wing (a flat quad): two lobes, the card's colour, dark veins and border, white spots.
    const string NWingShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.95, 0.6, 0.1);
void fragment() {
  vec2 q = UV * 2.0 - 1.0;
  float up = length((q - vec2(0.0, -0.35)) * vec2(0.9, 1.3)), lo = length((q - vec2(-0.1, 0.45)) * vec2(1.3, 1.6));
  float sh = min(up, lo); if (sh > 0.72) discard;
  vec3 c = col * (0.8 + 0.3 * w3n(UV * 12.0));
  c = mix(c, vec3(0.04), smoothstep(0.55, 0.65, sh));
  c = mix(c, vec3(0.04), smoothstep(0.03, 0.0, abs(fract(atan(q.y + 0.9, q.x) * 3.0) - 0.5) - 0.44) * 0.6);
  c = mix(c, vec3(0.95), step(length(q - vec2(0.35, -0.55)), 0.1) + step(length(q - vec2(0.5, -0.25)), 0.07));
  ALBEDO = c; ROUGHNESS = 0.6; BACKLIGHT = col * 0.5;
}";

    // ---------------------------------------------------------------- shared pieces

    /// A batch of nature props, committed together: bark (one merged tube mesh), leaves, needles, fronds, rocks,
    /// grass, flowers, mushrooms.
    sealed class NK
    {
        public readonly SurfaceTool Bark = new(); public int BarkN;
        public readonly List<Transform3D> Leaf = new(), Leaf2 = new(), Needle = new(), Frond = new(), Rock = new(), MossRock = new(), Grass = new(), Shroom = new(), Cap = new();
        public readonly List<Transform3D>[] Flower = { new(), new(), new() };
        public readonly List<Transform3D> Wood = new(), Egg = new();
        public NK() { Bark.Begin(Mesh.PrimitiveType.Triangles); }
    }

    /// Appends a tube to the batch's bark mesh (same layout as DTube).
    static void NTube(NK k, IList<Vector3> pts, Func<float, float> rad, int seg = 9)
    {
        int n = pts.Count, b0 = k.BarkN;
        var t0 = (pts[1] - pts[0]).Normalized();
        var nrm = t0.Cross(MathF.Abs(t0.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        for (int i = 0; i < n; i++)
        {
            var tg = (pts[Math.Min(i + 1, n - 1)] - pts[Math.Max(i - 1, 0)]).Normalized();
            nrm = (nrm - tg * nrm.Dot(tg)).Normalized(); var bin = tg.Cross(nrm);
            float t = i / (float)(n - 1), r = rad(t);
            for (int j = 0; j <= seg; j++)
            {
                float a = j * Mathf.Tau / seg; var dir = nrm * MathF.Cos(a) + bin * MathF.Sin(a);
                k.Bark.SetNormal(dir); k.Bark.SetUV(new Vector2(j / (float)seg, t)); k.Bark.AddVertex(pts[i] + dir * r);
            }
        }
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = b0 + i * (seg + 1) + j, b = a + seg + 1;
                k.Bark.AddIndex(a); k.Bark.AddIndex(b); k.Bark.AddIndex(a + 1); k.Bark.AddIndex(a + 1); k.Bark.AddIndex(b); k.Bark.AddIndex(b + 1);
            }
        k.BarkN += n * (seg + 1);
    }

    static Transform3D NBall(Vector3 p, float rx, float ry, float rz, float yaw = 0) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(rx, ry, rz) * 2), p);

    /// A broadleaf tree (oak-like): a leaning trunk with root flare, limbs forking into branches, lumpy leaf clumps at
    /// the ends and along, a full crown.
    static void NOak(NK k, Vector3 p, float h, Random r, float spread = 1f)
    {
        var lean = new Vector3(Rf(r, -0.12f, 0.12f), 0, Rf(r, -0.12f, 0.12f)) * h;
        var top = p + Vector3.Up * h * 0.55f + lean * 0.5f;
        NTube(k, DBez(p, p + Vector3.Up * h * 0.2f, top - Vector3.Up * h * 0.15f, top, 10), t => h * (0.065f * (1 - t * 0.5f) + 0.05f * MathF.Pow(1 - t, 6)), 10);
        for (int i = 0; i < 4; i++) { float a = i * 1.57f + Rf(r, -0.3f, 0.3f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); NTube(k, DBez(p + Vector3.Up * h * 0.06f, p + d * h * 0.08f + Vector3.Up * h * 0.02f, p + d * h * 0.14f, p + d * h * 0.18f - Vector3.Up * 0.02f, 6), t => h * 0.03f * (1 - t) + 0.006f, 6); }
        int nb = r.Next(4, 6);
        for (int b = 0; b < nb; b++)
        {
            float a = b * Mathf.Tau / nb + Rf(r, -0.4f, 0.4f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var st = top + Vector3.Up * Rf(r, -0.05f, 0.1f) * h;
            var end = st + d * Rf(r, 0.28f, 0.4f) * h * spread + Vector3.Up * Rf(r, 0.18f, 0.32f) * h;
            NTube(k, DBez(st, st + d * 0.1f * h + Vector3.Up * 0.08f * h, end - Vector3.Up * 0.05f * h, end, 8), t => h * 0.035f * (1 - t * 0.7f) + 0.005f, 7);
            for (int c = 0; c < 2; c++)
            {
                var d2 = d.Rotated(Vector3.Up, Rf(r, -0.9f, 0.9f));
                var e2 = end + d2 * Rf(r, 0.1f, 0.18f) * h + Vector3.Up * Rf(r, 0.04f, 0.12f) * h;
                NTube(k, DBez(end, end + d2 * 0.05f * h, e2 - Vector3.Up * 0.02f * h, e2, 5), t => h * 0.012f * (1 - t * 0.7f) + 0.003f, 5);
                NClumps(k, e2 + Vector3.Up * 0.04f * h, 0.13f * h, 7, r);
            }
            NClumps(k, end + Vector3.Up * 0.05f * h, 0.15f * h, 8, r);
        }
        NClumps(k, top + Vector3.Up * h * 0.4f + lean * 0.3f, 0.22f * h * spread, 14, r);
    }

    /// A cloud of small leaf clumps round c (radius R), flatter below, so a crown reads as masses of foliage.
    static void NClumps(NK k, Vector3 c, float R, int n, Random r)
    {
        for (int i = 0; i < n; i++)
        {
            var d = new Vector3(Rf(r, -1, 1), Rf(r, -0.45f, 0.8f), Rf(r, -1, 1)); if (d.Length() > 1) d = d.Normalized();
            float cr = R * Rf(r, 0.32f, 0.5f);
            (r.NextDouble() < 0.5 ? k.Leaf : k.Leaf2).Add(NBall(c + d * R * 0.75f, cr * 1.15f, cr * 0.85f, cr, Rf(r, 0, 6)));
        }
    }

    /// A conifer: a straight trunk, tiers of drooping needle cones narrowing to a spire.
    static void NPine(NK k, Vector3 p, float h, Random r, float lean = 0)
    {
        var tip = p + Vector3.Up * h + new Vector3(lean, 0, 0);
        NTube(k, new List<Vector3> { p, p.Lerp(tip, 0.5f), tip }, t => h * 0.035f * (1 - t) + 0.006f, 8);
        int tiers = 6 + r.Next(3);
        for (int i = 0; i < tiers; i++)
        {
            float t = 0.22f + i * 0.78f / tiers, w = h * 0.27f * (1 - t * 0.85f) + 0.05f, th = h * 0.24f * (1 - t * 0.4f);
            var at = p.Lerp(tip, t) + Vector3.Up * th * 0.3f;
            k.Needle.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.06f, 0.06f)) * Basis.FromScale(new Vector3(w * 2, th, w * 2)), at));
        }
    }

    /// A clump of fern: fronds radiating and arching from the crown.
    static void NFern(NK k, Vector3 p, float s, Random r, int n = 7, float pitch = 0.6f)
    {
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n + Rf(r, -0.3f, 0.3f);
            k.Frond.Add(new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Right, -Rf(r, pitch - 0.25f, pitch + 0.15f)) * Basis.FromScale(new Vector3(s * Rf(r, 0.28f, 0.36f), s, s * Rf(r, 0.85f, 1.1f))), p + Vector3.Up * 0.01f));
        }
    }

    static ArrayMesh? nFrond, nBlade;
    /// The frond: a strip along +Z (0..1) arching up then drooping; UV.x across, UV.y along.
    static ArrayMesh NFrondMesh()
    {
        if (nFrond != null) return nFrond;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        const int N = 14;
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N, y = 0.32f * MathF.Sin(t * MathF.PI * 0.75f) - 0.28f * t * t;
            foreach (float x in new[] { -0.5f, 0.5f }) { st.SetNormal(Vector3.Up); st.SetUV(new Vector2(x + 0.5f, t)); st.AddVertex(new Vector3(x, y + MathF.Abs(x) * -0.08f, t)); }
        }
        for (int i = 0; i < N; i++) { int a = i * 2; st.AddIndex(a); st.AddIndex(a + 2); st.AddIndex(a + 1); st.AddIndex(a + 1); st.AddIndex(a + 2); st.AddIndex(a + 3); }
        st.GenerateNormals();
        return nFrond = st.Commit();
    }

    /// A grass blade: height 1, tapering to a point, curved; UV.y 0 at the root.
    static ArrayMesh NBladeMesh() => parts != null ? nBladeFar ??= NBlade(2) : nBlade ??= NBlade(4);   // a baked world on a phone: half the triangles, 9,000-15,000 blades in some
    static ArrayMesh? nBladeFar;
    static ArrayMesh NBlade(int N)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N, w = 0.035f * (1 - t), z = 0.12f * t * t;
            st.SetNormal(Vector3.Back); st.SetUV(new Vector2(0, t)); st.AddVertex(new Vector3(-w, t, z));
            st.SetNormal(Vector3.Back); st.SetUV(new Vector2(1, t)); st.AddVertex(new Vector3(w, t, z));
        }
        for (int i = 0; i < N; i++) { int a = i * 2; st.AddIndex(a); st.AddIndex(a + 2); st.AddIndex(a + 1); st.AddIndex(a + 1); st.AddIndex(a + 2); st.AddIndex(a + 3); }
        return st.Commit();
    }

    /// Grass over the land where `free`, blade heights from `hgt`.
    static void NGrassField(NK k, int n, Random r, Func<float, float, bool> free, Func<float, float, float> hgt, float xr = 7.5f, float z0 = -6.5f, float z1 = 5.5f)
    {
        for (int i = 0, tries = 0; i < n && tries < n * 6; tries++)
        {
            float x = Rf(r, -xr, xr), z = Rf(r, z0, z1);
            if (!free(x, z)) continue;
            float hh = hgt(x, z) * Rf(r, 0.6f, 1.2f);
            k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.2f, 0.2f)) * Basis.FromScale(new Vector3(Rf(r, 0.8f, 1.3f), hh, 1)), new Vector3(x, 0, z)));
            i++;
        }
    }

    static void NMushrooms(NK k, Vector3 p, Random r, int n = 5)
    {
        for (int i = 0; i < n; i++)
        {
            var q = p + new Vector3(Rf(r, -0.12f, 0.12f), 0, Rf(r, -0.12f, 0.12f)); float s = Rf(r, 0.6f, 1.3f);
            k.Shroom.Add(new Transform3D(Basis.FromScale(new Vector3(0.018f, 0.06f, 0.018f) * s), q + Vector3.Up * 0.03f * s));
            k.Cap.Add(new Transform3D(Basis.FromScale(new Vector3(0.05f, 0.03f, 0.05f) * s), q + Vector3.Up * 0.058f * s));
        }
    }

    /// Commits a batch with its colours.
    void NCommit(NK k, Node3D grp, string leaf, string leaf2, string needle = "#28462a", string bark = "#4a3c30", string rock = "#6a665e", string moss = "#3a5a22",
                 string fern = "#3f7a2a", string grassRoot = "#1e3410", string grassTip = "#8ab048", float wind = 1f, float snow = 0, float leafGlow = 0, string cap = "#c84a2a", float capGlow = 0, float rockSnowLine = 0.5f, float barkGlow = 0)
    {
        if (k.BarkN > 0) DAdd(grp, k.Bark.Commit(), Shade(NBarkShader, ("col", Hx(bark)), ("moss", Hx(moss)), ("glow", barkGlow)));
        var ball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 20, Rings = 12 };
        if (k.Leaf.Count > 0) W3Many(grp, ball, Shade(NLeafShader, ("leaf", Hx(leaf)), ("leaf_b", Hx(leaf2)), ("glow", leafGlow)), k.Leaf);
        if (k.Leaf2.Count > 0) W3Many(grp, ball, Shade(NLeafShader, ("leaf", Hx(leaf2)), ("leaf_b", Hx(leaf).Darkened(0.1f)), ("glow", leafGlow)), k.Leaf2);
        if (k.Needle.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 24, Rings = 4, CapBottom = false }, Shade(NNeedleShader, ("leaf", Hx(needle)), ("snow", snow)), k.Needle);
        if (k.Frond.Count > 0) W3Many(grp, NFrondMesh(), Shade(NFernShader, ("col", Hx(fern))), k.Frond, false);
        if (k.Rock.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 10 }, Shade(NRockShader, ("base", Hx(rock)), ("moss", Hx(moss)), ("moss_amt", 0.2f), ("snow", snow), ("snow_line", rockSnowLine)), k.Rock);
        if (k.MossRock.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 10 }, Shade(NRockShader, ("base", Hx(rock)), ("moss", Hx(moss)), ("moss_amt", 1f)), k.MossRock);
        if (k.Grass.Count > 0) W3Many(grp, NBladeMesh(), Shade(NGrassShader, ("root", Hx(grassRoot)), ("tip", Hx(grassTip)), ("wind", wind)), k.Grass, false);
        string[] fc = { "#f4f0e0", "#f0c830", "#b070d8" };
        for (int i = 0; i < 3; i++) if (k.Flower[i].Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 4 }, W3M(Hx(fc[i]), 0.6f), k.Flower[i], false);
        if (k.Wood.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 18 }, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { float rr = length(lp.xz) * 2.0; vec3 c = vec3(0.66, 0.5, 0.32) * (0.8 + 0.2 * sin(rr * 40.0 + w3n(lp.xz * 20.0) * 3.0)); c = mix(c, vec3(0.3, 0.22, 0.15), smoothstep(0.85, 0.95, rr)); c *= 1.0 - smoothstep(0.02, 0.0, abs(fract(atan(lp.z, lp.x) * 1.2) - 0.5) - 0.45) * step(rr, 0.8) * 0.4; ALBEDO = c; ROUGHNESS = 0.85; }"), k.Wood);
        if (k.Egg.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 14, Rings = 8 }, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 wp; void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\nvoid fragment() { vec3 c = vec3(0.88, 0.84, 0.72) * (0.9 + 0.1 * w3n(wp.xz * 60.0)); c = mix(c, vec3(0.45, 0.35, 0.25), step(0.78, w3n(wp.xz * 90.0 + wp.y * 70.0))); ALBEDO = c; ROUGHNESS = 0.5; }"), k.Egg);
        if (k.Shroom.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.5f, Height = 1, RadialSegments = 8 }, W3M(Hx("#e8e0cc"), 0.7f), k.Shroom, false);
        if (k.Cap.Count > 0) W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 12, Rings = 4 }, W3M(Hx(cap), 0.5f, 0, capGlow > 0 ? (Color?)Hx(cap) : null, capGlow), k.Cap, false);
    }

    /// A butterfly wandering round c: two wings beating, drifting from flower to flower.
    void NButterfly(Node3D grp, Vector3 c, Color col, Random r, float range = 1.2f)
    {
        var piv = new Node3D { Position = c + Vector3.Up * 0.5f }; grp.AddChild(piv);
        var wm = Shade(NWingShader, ("col", col));
        foreach (int sd in new[] { -1, 1 })
        {
            var h = new Node3D(); piv.AddChild(h);
            var q = DAdd(h, new QuadMesh { Size = new Vector2(0.09f, 0.09f) }, wm, false);
            q.Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2) * Basis.FromScale(new Vector3(sd, 1, 1)), new Vector3(sd * 0.046f, 0, 0));
            var f = Twn(h).SetLoops(); f.TweenProperty(h, "rotation:z", sd * 1.2f, 0.09); f.TweenProperty(h, "rotation:z", -sd * 0.2f, 0.09);
        }
        var w = Twn(piv).SetLoops().SetTrans(Tween.TransitionType.Sine);
        for (int i = 0; i < 6; i++) w.TweenProperty(piv, "position", c + new Vector3(Rf(r, -range, range), Rf(r, 0.15f, 0.8f), Rf(r, -range, range)), Rf(r, 1.4f, 2.6f));
    }

    /// Leaves (or petals, or seeds) drifting down and tumbling over an area.
    void NLeafFall(Color col, int amount, float y0, float y1, Vector2 ext, float size = 0.05f, Vector3? drift = null, float fall = -0.25f)
    {
        var pm = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(ext.X, (y1 - y0) / 2, ext.Y), Direction = Vector3.Down, Spread = 40,
            InitialVelocityMin = 0.05f, InitialVelocityMax = 0.2f, Gravity = (drift ?? new Vector3(0.15f, 0, 0.05f)) + new Vector3(0, fall, 0), AngleMin = 0, AngleMax = 360,
            AngularVelocityMin = -160, AngularVelocityMax = 160, TurbulenceEnabled = true, TurbulenceNoiseStrength = 0.8f, TurbulenceNoiseScale = 1.5f, ScaleMin = 0.6f, ScaleMax = 1.3f, Color = col,
        };
        var fade = new Gradient(); fade.SetColor(0, new Color(1, 1, 1, 0)); fade.AddPoint(0.1f, Colors.White); fade.AddPoint(0.85f, Colors.White); fade.SetColor(fade.GetPointCount() - 1, new Color(1, 1, 1, 0));
        pm.ColorRamp = new GradientTexture1D { Gradient = fade };
        var draw = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, AlbedoTexture = W3Dot(), BillboardKeepScale = true, Roughness = 0.8f };
        var p = Tmp(new GpuParticles3D { Amount = amount, Lifetime = 8, Preprocess = 8, ProcessMaterial = pm, Position = new Vector3(0, (y0 + y1) / 2, 0), Emitting = false, DrawPass1 = new QuadMesh { Size = new Vector2(size, size * 0.7f), Material = draw }, VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16)) }, world);
        w3Fx.Add(p);
    }

    /// A ring of clouds round and below an island, slowly turning; `streams` sends layers drifting past instead.
    void NClouds(Node3D grp, Func<float, Vector2> rim, Random r, string lit, string shade, int n, float y0, float y1, float period, bool streams = false)
    {
        var m = Shade(LPuffShader, ("lit", Hx(lit)), ("shade", Hx(shade)), ("deep", Hx(shade).Darkened(0.2f)));
        var ball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 };
        if (!streams)
        {
            var swirl = new Node3D(); grp.AddChild(swirl);
            var pf = new List<Transform3D>();
            for (int i = 0; i < n / 8; i++) { float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = rim(a) * Rf(r, 1.05f, 2.2f); NCloud(pf, new Vector3(q.X, Rf(r, y0, y1), q.Y), Rf(r, 0.6f, 1.3f), r); }
            W3Many(swirl, ball, m, pf, false);
            var turn = Twn(swirl).SetLoops(); turn.TweenProperty(swirl, "rotation:y", Mathf.Tau, period).From(0f);
            return;
        }
        // three layers, each a strip of puffs 32 wide drawn twice end to end and slid along by its own width, so the
        // stream never shows a seam or a gap; the top layer keeps off the island itself
        var ins = LInside(rim);
        for (int layer = 0; layer < 3; layer++)
        {
            var pf = new List<Transform3D>();
            for (int i = 0; i < n / 24; i++)
            {
                float x = Rf(r, -16, 16), z = Rf(r, -9, 8);
                if (layer == 2 && ins(x, z) > -0.6f) continue;
                NCloud(pf, new Vector3(x, layer == 2 ? Rf(r, -1.1f, -0.6f) : Rf(r, y0, y1), z), Rf(r, 0.5f, 1.1f), r);
            }
            float per = period * (1 + layer * 0.4f);
            foreach (float off in new[] { 0f, -32f })
            {
                var node = new Node3D { Position = new Vector3(off, 0, 0) }; grp.AddChild(node);
                W3Many(node, ball, m, pf, false);
                var tw = Twn(node).SetLoops(); tw.TweenProperty(node, "position:x", off + 32f, per).From(off);
            }
        }
    }

    /// Dressing just outside the court's edge, all the way round, so the table sits in the place: small stones, tufts
    /// of grass, ferns and flowers in the given mix; low in front of you.
    static void NEdge(NK k, Vector2 ell, Random r, int n, float rock, float tuft, float fern, float flower, float h = 0.2f, int flowerKind = -1)
    {
        float tot = rock + tuft + fern + flower;
        for (int i = 0; i < n; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X * Rf(r, 1.0f, 1.12f), ell.Y * Rf(r, 1.0f, 1.15f)); var p = new Vector3(q.X, 0, q.Y);
            float low = q.Y > 2.9f ? 0.6f : 1f;
            float c = Rf(r, 0, tot);
            if (c < rock) { float sz = Rf(r, 0.04f, 0.12f) * low; k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.4f, sz * 0.7f, sz)), p + Vector3.Up * sz * 0.1f)); }
            else if (c < rock + tuft) for (int j = 0; j < 9; j++) k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.35f, 0.35f)) * Basis.FromScale(new Vector3(0.8f, h * Rf(r, 0.5f, 1.1f) * low, 1)), p + new Vector3(Rf(r, -0.06f, 0.06f), 0, Rf(r, -0.06f, 0.06f))));
            else if (c < rock + tuft + fern) NFern(k, p, Rf(r, 0.2f, 0.32f) * low, r, 6);
            else { int fk = flowerKind >= 0 ? flowerKind : r.Next(3); for (int j = 0; j < 4; j++) { var fp = p + new Vector3(Rf(r, -0.08f, 0.08f), 0, Rf(r, -0.08f, 0.08f)); k.Flower[fk].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.03f, 0.045f)), fp + Vector3.Up * Rf(r, 0.08f, 0.16f) * low)); k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.5f, Rf(r, 0.08f, 0.15f) * low, 1)), fp)); } }
        }
    }

    /// A four-legged beast built from parts, idling: 0 a red deer stag (antlers), 1 a horse (mane, long tail), 2 an
    /// ibex (great curved horns). Body, jointed legs and hooves, a neck that lowers to graze and lifts to look round,
    /// ears, eyes, a flicking tail.
    void NBeast(Node3D grp, Vector3 p, float yaw, float s, int kind, Random r)
    {
        var root = new Node3D { Position = p, Rotation = new Vector3(0, yaw, 0), Scale = Vector3.One * s }; grp.AddChild(root);
        string[] col = { "#8a5632", r.NextDouble() < 0.5 ? "#6a3a22" : "#cfc6b8", "#8a7a62" }, dk = { "#4a2c18", "#3a2214", "#4a4034" }, bl = { "#d8c8a8", "#e0d8cc", "#d8ccb4" };
        var skin = Shade(NSkinShader, ("col", Hx(col[kind])), ("dark", Hx(dk[kind])), ("belly", Hx(bl[kind])));
        var hoof = W3M(Hx("#1e1a16"), 0.5f);
        float legL = kind == 1 ? 0.62f : kind == 2 ? 0.42f : 0.55f, bodyL = kind == 1 ? 0.8f : kind == 2 ? 0.55f : 0.65f, by = legL + 0.16f;
        DAdd(root, new CapsuleMesh { Radius = 0.5f, Height = 2, RadialSegments = 18, Rings = 8 }, skin).Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.34f, bodyL * 0.5f, 0.38f)), new Vector3(0, by, 0));
        foreach (var (x, z, front) in new[] { (-0.1f, -bodyL * 0.36f, true), (0.1f, -bodyL * 0.36f, true), (-0.1f, bodyL * 0.36f, false), (0.1f, bodyL * 0.36f, false) })
        {
            float kz = front ? 0.03f : -0.06f;
            DAdd(root, DTube(new List<Vector3> { new(x, by - 0.05f, z), new(x, legL * 0.5f, z + kz), new(x, 0.04f, z + kz * 0.3f) }, t => (front ? 0.045f : 0.06f) * (1 - t * 0.55f) + 0.012f, 8), skin);
            DAdd(root, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.028f, Height = 0.05f, RadialSegments = 8 }, hoof).Position = new Vector3(x, 0.025f, z + kz * 0.3f);
        }
        var neck = new Node3D { Position = new Vector3(0, by + 0.08f, -bodyL * 0.42f) }; root.AddChild(neck);
        var top = new Vector3(0, kind == 1 ? 0.38f : 0.32f, -0.16f);
        DAdd(neck, DTube(DBez(Vector3.Zero, new Vector3(0, 0.12f, -0.04f), top - new Vector3(0, 0.1f, -0.02f), top, 10), t => 0.1f * (1 - t * 0.45f), 10), skin);
        var head = new Node3D { Position = top }; neck.AddChild(head);
        DAdd(head, new CapsuleMesh { Radius = 0.05f, Height = kind == 1 ? 0.3f : 0.24f, RadialSegments = 12 }, skin).Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2 + 0.7f), new Vector3(0, -0.04f, -0.08f));
        DAdd(head, new SphereMesh { Radius = 0.03f, Height = 0.06f }, W3M(Hx("#1a1410"), 0.4f), false).Position = new Vector3(0, -0.12f, -0.17f);   // muzzle
        foreach (int sd in new[] { -1, 1 })
        {
            DAdd(head, new SphereMesh { Radius = 0.011f, Height = 0.022f }, W3M(Hx("#0a0806"), 0.1f), false).Position = new Vector3(sd * 0.045f, 0.0f, -0.05f);
            DAdd(head, new CylinderMesh { TopRadius = 0, BottomRadius = 0.025f, Height = 0.07f, RadialSegments = 6 }, skin, false).Transform = new Transform3D(new Basis(Vector3.Forward, -sd * 0.9f), new Vector3(sd * 0.05f, 0.04f, 0.01f));
            if (kind == 0)
            {
                var b = new Vector3(sd * 0.03f, 0.05f, 0.0f); var tip = b + new Vector3(sd * 0.16f, 0.26f, 0.06f);
                DAdd(head, DTube(DBez(b, b + new Vector3(sd * 0.04f, 0.1f, 0.04f), tip - new Vector3(sd * 0.04f, 0.06f, 0), tip, 8), t => 0.012f * (1 - t * 0.6f), 6), W3M(Hx("#c8b898"), 0.6f), false);
                for (int j = 1; j <= 3; j++) { var bp = b.Lerp(tip, j * 0.25f); DAdd(head, DTube(new List<Vector3> { bp, bp + new Vector3(sd * 0.03f, 0.06f, -0.05f), bp + new Vector3(sd * 0.04f, 0.1f, -0.06f) }, t => 0.008f * (1 - t * 0.6f), 5), W3M(Hx("#c8b898"), 0.6f), false); }
            }
            if (kind == 2)
            {
                var hp = new List<Vector3>(); for (int j = 0; j <= 12; j++) { float t = j / 12f, a = t * 2.6f; hp.Add(new Vector3(sd * (0.025f + t * 0.05f), 0.04f + MathF.Sin(a) * 0.17f, 0.02f + (1 - MathF.Cos(a)) * 0.14f)); }
                DAdd(head, DTube(hp, t => 0.022f * (1 - t * 0.75f), 8), W3M(Hx("#5a5044"), 0.6f), false);
            }
        }
        if (kind == 1) for (int j = 0; j < 9; j++) { float t = j / 8f; DAdd(neck, new BoxMesh { Size = new Vector3(0.025f, 0.07f, 0.05f) }, W3M(Hx("#2a1a10"), 0.8f), false).Position = DBez(Vector3.Zero, new Vector3(0, 0.12f, -0.04f), top - new Vector3(0, 0.1f, -0.02f), top, 8)[j] + new Vector3(0, 0.08f, 0.04f); }
        var tail = new Node3D { Position = new Vector3(0, by + 0.06f, bodyL * 0.5f) }; root.AddChild(tail);
        DAdd(tail, DTube(DBez(Vector3.Zero, new Vector3(0, -0.03f, 0.06f), new Vector3(0, -0.12f, 0.1f), new Vector3(0, kind == 1 ? -0.45f : -0.12f, kind == 1 ? 0.12f : 0.1f), 8), t => (kind == 1 ? 0.05f : 0.03f) * (1 - t * 0.5f), 6), kind == 1 ? W3M(Hx("#2a1a10"), 0.8f) : skin, false);
        // idling: graze, lift the head to look round, flick the tail
        var g = Twn(neck).SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        g.TweenInterval(Rf(r, 0.5f, 3f));
        g.TweenProperty(neck, "rotation", new Vector3(-1.05f, 0, 0), 1.4); g.TweenInterval(Rf(r, 3f, 6f));
        g.TweenProperty(neck, "rotation", new Vector3(0.05f, Rf(r, -0.5f, 0.5f), 0), 1.2); g.TweenInterval(Rf(r, 2f, 4f));
        g.TweenProperty(neck, "rotation", new Vector3(0, 0, 0), 0.8);
        var f = Twn(tail).SetLoops(); f.TweenInterval(Rf(r, 1f, 3f)); f.TweenProperty(tail, "rotation:y", 0.5f, 0.15); f.TweenProperty(tail, "rotation:y", -0.4f, 0.2); f.TweenProperty(tail, "rotation:y", 0f, 0.15);
    }

    /// A cloud: a cluster of puffs round c, flat-bottomed, bigger in the middle.
    static void NCloud(List<Transform3D> pf, Vector3 c, float s, Random r)
    {
        int n = 6 + r.Next(6);
        for (int j = 0; j < n; j++)
        {
            float t = j / (float)n; var o = new Vector3(Rf(r, -1.3f, 1.3f) * s, Rf(r, 0f, 0.45f) * s * (1 - MathF.Abs(t - 0.5f)), Rf(r, -0.7f, 0.7f) * s);
            float sz = s * Rf(r, 0.45f, 0.85f) * (1.2f - MathF.Abs(o.X) / (s * 2.6f));
            pf.Add(new Transform3D(Basis.FromScale(new Vector3(sz * 1.3f, sz * 0.75f, sz)), c + o));
        }
    }

    // ---------------------------------------------------------------- Forest

    /// An old-wood glade: the table on mossy leaf-litter in a sunlit clearing, oaks and firs crowding close round it
    /// over ferns, brambles and mossy stones; on your left a great moss-grown outcrop with an ancient oak clinging to
    /// its top, roots spilling over the rock; a fallen log with fungi; a deer path wandering off. Canopies sway,
    /// leaves drift down, shafts of sun shift, butterflies wander, motes glitter.
    void CForest(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new NK();
        // the outcrop and its oak
        var oc = new Vector3(-5.5f, 0, -1.2f);
        foreach (var (o, s) in new[] { (new Vector3(0, 0, 0), new Vector3(1.5f, 1.1f, 1.3f)), (new Vector3(0.5f, 0, 0.8f), new Vector3(0.9f, 0.7f, 0.8f)), (new Vector3(-0.4f, 0, -0.9f), new Vector3(1.1f, 0.9f, 1.0f)), (new Vector3(0.7f, 0, -0.5f), new Vector3(0.6f, 0.45f, 0.6f)), (new Vector3(0.1f, 0, 1.5f), new Vector3(0.55f, 0.4f, 0.5f)) })
            k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(s), oc + o + Vector3.Up * s.Y * 0.32f));
        var ot = oc + new Vector3(-0.35f, 0.62f, -0.3f);
        NOak(k, ot, 2.0f, r, 0.9f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 1.05f + Rf(r, -0.2f, 0.2f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var e = oc + d * Rf(r, 0.85f, 1.05f);
            NTube(k, DBez(ot - Vector3.Up * 0.05f, ot + d * 0.35f - Vector3.Up * 0.08f, oc + d * 0.82f + Vector3.Up * 0.3f, e - Vector3.Up * 0.04f, 14), t => 0.045f * (1 - t * 0.7f) + 0.008f, 7);
        }
        // trees round the glade: oaks and firs, tall at the sides, only crowns showing beyond the far edge
        for (int i = 0, tries = 0; i < 64 && tries < 1400; tries++)
        {
            float x = Rf(r, -7.5f, 7.5f), z = Rf(r, -6.5f, 3.8f);
            if (SEd(x, z, ell.X + 0.4f, ell.Y + 0.35f) < 1 || new Vector2(x - oc.X, z - oc.Z).Length() < 1.7f) continue;
            if (z > 3.2f && MathF.Abs(x) < 4.5f || new Vector2(x - 4.9f, z + 1.1f).Length() < 0.9f) continue;
            float h = Rf(r, 1.6f, 2.5f);
            if (r.NextDouble() < 0.4) NPine(k, new Vector3(x, 0, z), h * 1.1f, r); else NOak(k, new Vector3(x, 0, z), h, r);
            i++;
        }
        // a sure ring of trunks close round the glade (right and back as well), and lower trees at the front corners
        for (float a = -Mathf.Pi; a < Mathf.Pi; a += 0.3f)
        {
            var q = SE(a + Rf(r, -0.08f, 0.08f), ell.X + Rf(r, 0.75f, 1.3f), ell.Y + Rf(r, 0.6f, 1.0f));
            if (new Vector2(q.X - oc.X, q.Y - oc.Z).Length() < 1.9f || (q.Y > 3.2f && MathF.Abs(q.X) < 4.3f) || new Vector2(q.X - 4.9f, q.Y + 1.1f).Length() < 0.9f) continue;
            float h = q.Y > 3.2f ? Rf(r, 1.0f, 1.4f) : Rf(r, 1.7f, 2.4f);
            if (r.NextDouble() < 0.35) NPine(k, new Vector3(q.X, 0, q.Y), h * 1.1f, r); else NOak(k, new Vector3(q.X, 0, q.Y), h, r);
        }
        // stumps, bluebells, a fallen branch
        foreach (var (x, z) in new[] { (4.6f, 0.4f), (-4.2f, 3.1f), (2.6f, -3.8f), (5.2f, 2.4f) })
        {
            float sr = Rf(r, 0.12f, 0.18f), sh = Rf(r, 0.15f, 0.3f);
            NTube(k, new List<Vector3> { new(x, -0.02f, z), new(x, sh * 0.5f, z), new(x, sh, z) }, t => sr * (1.25f - t * 0.25f), 14);
            k.Wood.Add(new Transform3D(Basis.FromScale(new Vector3(sr * 2, 0.02f, sr * 2)), new Vector3(x, sh, z)));
            NMushrooms(k, new Vector3(x + sr * 1.2f, 0, z + 0.05f), r, 3);
        }
        for (int i = 0; i < 9; i++)
        {
            var c = new Vector3(Rf(r, -6.5f, 6.5f), 0, Rf(r, -5.5f, 4f)); if (SEd(c.X, c.Z, ell.X + 0.3f, ell.Y + 0.3f) < 1) continue;
            for (int j = 0; j < 22; j++) { var fp = c + new Vector3(Rf(r, -0.45f, 0.45f), 0, Rf(r, -0.35f, 0.35f)); k.Flower[2].Add(new Transform3D(Basis.FromScale(new Vector3(0.025f, 0.04f, 0.025f)), fp + Vector3.Up * Rf(r, 0.1f, 0.18f))); k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.6f, 0.16f, 1)), fp)); }
        }
        NEdge(k, ell, r, 260, 0.25f, 0.4f, 0.25f, 0.1f, 0.18f);
        // the floor: ferns, bushes, mossy stones, mushrooms, the fallen log
        CForestFloor(k, r, ell, oc, 110);
        var lg = new Vector3(3.9f, 0.12f, 3.55f);
        NTube(k, new List<Vector3> { lg + new Vector3(-0.9f, 0, -0.2f), lg, lg + new Vector3(0.9f, -0.02f, 0.25f) }, t => 0.13f - t * 0.03f, 12);
        NTube(k, DBez(lg + new Vector3(-0.3f, 0.05f, -0.1f), lg + new Vector3(-0.3f, 0.2f, -0.2f), lg + new Vector3(-0.2f, 0.32f, -0.35f), lg + new Vector3(-0.15f, 0.38f, -0.4f), 5), t => 0.03f * (1 - t) + 0.005f, 6);
        for (int i = 0; i < 4; i++) k.Cap.Add(new Transform3D(Basis.FromScale(new Vector3(0.12f, 0.03f, 0.08f)), lg + new Vector3(-0.5f + i * 0.3f, 0.02f + (i % 2) * 0.04f, 0.13f)));
        // the deer path out through the trees
        CRibbon(CWind(new Vector2(2.6f, 3.4f), new Vector2(5.8f, 6.5f), 0.25f, 2), 0.5f, LG + 0.008f, CPathMat("#6a5236"));
        CRibbon(CWind(new Vector2(-1.5f, -3.3f), new Vector2(-2.6f, -7f), 0.2f, 4), 0.45f, LG + 0.008f, CPathMat("#6a5236"));
        NCommit(k, grp, "#4e8a32", "#386e28", "#26422a", "#4a3c2e", "#6a665c", "#3e6224", "#3f7a2a", grassRoot: "#1e300e", grassTip: "#6a9a34", wind: 0.5f);
        NBeast(grp, new Vector3(4.9f, 0, -1.1f), 0.5f, 0.95f, 0, r);
        // light, life, motion
        foreach (var (x, z, yaw, ph) in new[] { (-3.9f, -2.6f, 0.5f, 0f), (4.1f, 1.8f, -0.4f, 1.7f) }) LCurtain(grp, new Vector3(x, 0, z), yaw, ph);
        NLeafFall(Hx("#b08a38"), 60, LG + 0.3f, LG + 2.8f, new Vector2(6.5f, 4.5f));
        NLeafFall(Hx("#6a8a30"), 30, LG + 0.3f, LG + 2.5f, new Vector2(6.5f, 4.5f));
        foreach (var (x, z, c) in new[] { (-4.6f, 2.6f, "#f0a020"), (4.7f, 1.2f, "#e8e8f0"), (2.2f, -3.8f, "#60a0f0") }) NButterfly(grp, new Vector3(x, 0, z), Hx(c), r);
        W3Particles(2, new Color(1f, 0.92f, 0.6f, 0.5f), 120, 5f, 0.08f, 0.02f, LG + 0.3f, LG + 2.2f, 0, Vector3.Up, Vector2.Zero, new Vector2(6f, 4f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(26, "#4a3a28", 26, "#5a4630", ell, 7, "#5a4a34");
    }

    /// Ferns, bushes, stones and mushrooms under trees, outside the court.
    static void CForestFloor(NK k, Random r, Vector2 ell, Vector3 avoid, int n, float fernScale = 1f)
    {
        for (int i = 0, tries = 0; i < n && tries < n * 30; tries++)
        {
            float x = Rf(r, -7, 7), z = Rf(r, -6, 4.6f);
            if (SEd(x, z, ell.X + 0.15f, ell.Y + 0.15f) < 1 || new Vector2(x - avoid.X, z - avoid.Z).Length() < 1.2f) continue;
            var p = new Vector3(x, 0, z); double c = r.NextDouble();
            if (c < 0.5) NFern(k, p, Rf(r, 0.35f, 0.6f) * fernScale, r);
            else if (c < 0.72) NClumps(k, p + Vector3.Up * 0.12f, Rf(r, 0.16f, 0.26f), 7, r);
            else if (c < 0.9) { float s = Rf(r, 0.1f, 0.3f); k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.7f, s)), p + Vector3.Up * s * 0.15f)); }
            else NMushrooms(k, p, r);
            i++;
        }
    }

    // ---------------------------------------------------------------- Sogen

    /// The grass sea: the table on a trampled flat in a vast meadow whose tall grass runs in waves under the wind,
    /// cloud shadows sliding over it; wildflowers; a clear stream winding down the right side over pebbles with
    /// stepping stones; on your left a ring of old standing stones on a low rise and a wind-bent thorn tree; lone
    /// trees and bramble. Skylarks hover, butterflies wander, seeds blow.
    void CSogen(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new NK();
        var sc = new Vector3(-5.15f, 0, -0.9f);
        // the stream
        var stream = new List<Vector2>(); foreach (var seg in new[] { CWind(new Vector2(2.2f, -7f), new Vector2(5.2f, -2.4f), 0.4f, 1), CWind(new Vector2(5.2f, -2.4f), new Vector2(5.0f, 2.6f), 0.35f, 2), CWind(new Vector2(5.0f, 2.6f), new Vector2(3.0f, 6.5f), 0.3f, 3) }) stream.AddRange(stream.Count == 0 ? seg : seg.Skip(1));
        CRibbon(stream, 0.95f, LG + 0.006f, CPathMat("#6a5e48"));
        CRibbon(stream, 0.6f, LG + 0.012f, CRiverMat("#2a4a50", "#6a9a90"));
        Func<float, float, bool> wet = (x, z) => stream.Any(q => q.DistanceSquaredTo(new Vector2(x, z)) < 0.36f);
        for (int i = 1; i < stream.Count - 1; i++) foreach (int sd in new[] { -1, 1 }) { if (r.NextDouble() < 0.4) continue; var d = (stream[i + 1] - stream[i - 1]).Normalized(); var q = stream[i] + new Vector2(-d.Y, d.X) * sd * Rf(r, 0.3f, 0.45f); float s = Rf(r, 0.05f, 0.12f); k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.6f, s)), new Vector3(q.X, 0.01f, q.Y))); }
        for (int i = 4; i < stream.Count - 4; i += 7) { var q = stream[i]; k.Rock.Add(new Transform3D(Basis.FromScale(new Vector3(0.26f, 0.12f, 0.22f)), new Vector3(q.X, 0.03f, q.Y))); }
        // the standing stones on their rise, the thorn tree
        var stones = new List<Transform3D>();
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.Tau / 9; if (i == 4) continue;
            var q = sc + new Vector3(MathF.Cos(a) * 0.95f, 0, MathF.Sin(a) * 1.05f); float h = Rf(r, 0.55f, 0.95f);
            stones.Add(new Transform3D(new Basis(Vector3.Up, -a + Rf(r, -0.2f, 0.2f)) * new Basis(Vector3.Forward, Rf(r, -0.12f, 0.12f)) * Basis.FromScale(new Vector3(0.5f, h * 1.25f, 0.36f)), q + Vector3.Up * (h * 0.62f - 0.04f)));
        }
        stones.Add(new Transform3D(new Basis(Vector3.Up, 0.3f) * new Basis(Vector3.Forward, 1.4f) * Basis.FromScale(new Vector3(0.28f, 0.8f, 0.2f)), sc + new Vector3(MathF.Cos(4 * Mathf.Tau / 9) * 1.1f, 0.1f, MathF.Sin(4 * Mathf.Tau / 9) * 1.15f)));   // one fallen
        foreach (int sd in new[] { -1, 1 }) stones.Add(new Transform3D(Basis.FromScale(new Vector3(0.42f, 1.5f, 0.34f)), sc + new Vector3(-0.15f, 0.72f, sd * 0.36f)));   // the trilithon
        stones.Add(new Transform3D(new Basis(Vector3.Right, 0.04f) * Basis.FromScale(new Vector3(0.46f, 0.26f, 1.15f)), sc + new Vector3(-0.15f, 1.56f, 0)));
        W3Many(grp, new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.5f, Height = 1, RadialSegments = 7, Rings = 6 }, Shade(XMonolithShader, ("base", Hx("#8a8678")), ("rune", 0f), ("grain_amt", 0.3f)), stones);
        DAdd(grp, new SphereMesh { Radius = 1, Height = 0.5f, IsHemisphere = true, RadialSegments = 40, Rings = 8 }, Shade(CStreetShader, ("mode", 3), ("stone", Hx("#5e7a34")), ("wet_amt", -1f))).Transform = new Transform3D(Basis.FromScale(new Vector3(1.55f, 0.35f, 1.6f)), sc + Vector3.Down * 0.02f);
        var thorn = sc + new Vector3(-0.45f, 0, 2.05f);
        var tTop = thorn + new Vector3(0.45f, 0.78f, 0.12f);
        NTube(k, DBez(thorn, thorn + new Vector3(0.02f, 0.35f, 0), thorn + new Vector3(0.22f, 0.62f, 0.05f), tTop, 14), t => 0.075f * (1 - t * 0.6f) + 0.012f, 10);
        foreach (int sd in new[] { -1, 1 }) NTube(k, DBez(thorn, thorn + new Vector3(sd * 0.08f, 0.02f, 0.06f), thorn + new Vector3(sd * 0.16f, -0.02f, 0.1f), thorn + new Vector3(sd * 0.22f, -0.05f, 0.12f), 6), t => 0.035f * (1 - t) + 0.006f, 6);
        for (int i = 0; i < 5; i++)
        {
            var bs = thorn + new Vector3(0.12f + i * 0.08f, 0.45f + i * 0.07f, 0.03f);
            var be = bs + new Vector3(Rf(r, 0.35f, 0.6f), Rf(r, 0.05f, 0.2f), Rf(r, -0.35f, 0.35f));
            NTube(k, DBez(bs, bs + new Vector3(0.1f, 0.06f, 0), be - new Vector3(0.1f, 0, 0), be, 8), t => 0.025f * (1 - t * 0.7f) + 0.005f, 6);
            NClumps(k, be + new Vector3(0.06f, 0.05f, 0), 0.2f, 6, r);
        }
        NClumps(k, tTop + new Vector3(0.12f, 0.08f, 0), 0.28f, 9, r);
        // lone trees and brambles beyond, mostly at the sides
        foreach (var (x, z, h) in new[] { (6.4f, -3.6f, 2.0f), (-3.2f, -5.6f, 2.2f), (6.8f, 1.2f, 1.8f), (-6.6f, 2.8f, 1.6f), (1.0f, -6.2f, 2.3f) }) NOak(k, new Vector3(x, 0, z), h, r, 1.2f);
        for (int i = 0, tries = 0; i < 18 && tries < 400; tries++) { float x = Rf(r, -7, 7), z = Rf(r, -6, 5); if (SEd(x, z, ell.X + 0.6f, ell.Y + 0.5f) < 1 || wet(x, z) || new Vector2(x - sc.X, z - sc.Z).Length() < 1.6f) continue; var p = new Vector3(x, 0, z); for (int j = 0; j < 4; j++) { float cr = Rf(r, 0.1f, 0.2f); (j % 2 == 0 ? k.Leaf : k.Leaf2).Add(NBall(p + new Vector3(Rf(r, -0.2f, 0.2f), cr * 0.6f, Rf(r, -0.2f, 0.2f)), cr * 1.2f, cr, cr * 1.1f)); } i++; }
        // the grass sea and its flowers
        NGrassField(k, 16000, r, (x, z) => SEd(x, z, ell.X + 0.05f, ell.Y + 0.05f) > 1 && !wet(x, z) && new Vector2((x - sc.X) / 1.3f, (z - sc.Z) / 1.4f).Length() > 1,
            (x, z) => (SEd(x, z, ell.X + 0.25f, ell.Y + 0.2f) < 1 ? 0.16f : 0.34f + 0.12f * W3Fbm(x * 0.6f, z * 0.6f)) * (z > 3.6f ? 0.6f : 1f));
        for (int i = 0, tries = 0; i < 700 && tries < 9000; tries++)
        {
            float x = Rf(r, -7, 7), z = Rf(r, -6, 5); if (SEd(x, z, ell.X + 0.2f, ell.Y + 0.15f) < 1 || wet(x, z)) continue;
            if (w3Patch(x, z) < 0.5f) continue;
            k.Flower[(int)(W3H(x * 3, z * 3) * 2.99f)].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.04f, 0.06f)), new Vector3(x, Rf(r, 0.16f, 0.3f), z))); i++;
        }
        // short trampled grass round the table, a beaten path to the stones, the court's edge flowering
        NGrassField(k, 4000, r, (x, z) => SEd(x, z, ell.X + 0.05f, ell.Y + 0.05f) < 1 && (MathF.Abs(x) > 3.85f || MathF.Abs(z) > 2.62f), (x, z) => 0.08f, 4.6f, -3.4f, 3.4f);
        CRibbon(CWind(new Vector2(-4.3f, -0.6f), new Vector2(sc.X + 1.0f, sc.Z + 0.1f), 0.1f, 5), 0.5f, LG + 0.008f, CPathMat("#7a6a4a"));
        CRibbon(CWind(new Vector2(-1.0f, 3.3f), new Vector2(-2.2f, 6.5f), 0.25f, 6), 0.45f, LG + 0.008f, CPathMat("#7a6a4a"));
        NEdge(k, ell, r, 240, 0.12f, 0.45f, 0f, 0.43f, 0.24f);
        NCommit(k, grp, "#5a8a34", "#44702c", grassRoot: "#22380e", grassTip: "#9cba4c", rock: "#8a857a", wind: 1.1f);
        NBeast(grp, new Vector3(-4.75f, 0, 2.15f), 0.3f, 0.85f, 1, r);
        NBeast(grp, new Vector3(0.6f, 0, -3.75f), 1.6f, 0.8f, 1, r);
        // life and wind
        foreach (var (x, z, c) in new[] { (-3.8f, 3.0f, "#f0d020"), (2.0f, -3.9f, "#f0f0f0"), (4.6f, 0.4f, "#e07020"), (-4.6f, -3.0f, "#8070f0") }) NButterfly(grp, new Vector3(x, 0, z), Hx(c), r, 1.0f);
        XBirds(grp, new Vector3(0.5f, 2.2f, -4.0f), 2, 0.6f, Hx("#6a5a46"), r, 0.55f, false, 4);
        NLeafFall(new Color(1f, 1f, 0.95f, 0.8f), 70, LG + 0.2f, LG + 1.6f, new Vector2(7f, 5f), 0.025f, new Vector3(0.5f, 0.05f, 0.15f), 0f);
        CLand(3, "#56782e", 3, "#6a8838", ell, 7, "#6a5a3a");
    }

    static float w3Patch(float x, float z) => W3Fbm(x * 0.5f + 3, z * 0.5f);

    // ---------------------------------------------------------------- Mountain

    /// The summit pass: the table on a saddle of gravel and lichen-crusted slabs high above a sea of cloud; on your
    /// left the peak itself, a jagged massif streaked with snow, spindrift blowing off its top; boulders and snow
    /// patches round the court, a stone cairn, a dark tarn in a hollow, tough tufts of grass; eagles wheel, the cloud
    /// sea turns slowly below, snow flurries blow across.
    void CMountain(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        Vector2 Rim(float a) => LRim(a, 6.4f, 6.0f, 4.75f, 4.3f, 31);
        LIsle(Rim, 6f, "#7e7a72", "#5e5a54", "#c8d4e8", 27, 0.5f, Hx("#5a6438"));
        var k = new NK();
        // the peak: a massif of faceted rock masses, tallest at its heart, snow on its ledges
        var pk = new Vector3(-5.1f, 0, -1.7f);
        var peak = new List<Transform3D>();
        foreach (var (o, s) in new[] { (new Vector3(0, 0, 0), new Vector3(1.7f, 3.0f, 1.5f)), (new Vector3(0.6f, 0, 0.8f), new Vector3(1.2f, 2.0f, 1.1f)), (new Vector3(-0.3f, 0, -0.9f), new Vector3(1.5f, 2.5f, 1.3f)), (new Vector3(0.8f, 0, -0.6f), new Vector3(1.0f, 1.4f, 0.9f)), (new Vector3(0.3f, 0, 1.65f), new Vector3(1.1f, 1.2f, 1.0f)), (new Vector3(1.05f, 0, 0.25f), new Vector3(0.8f, 0.8f, 0.8f)), (new Vector3(-0.1f, 0, 2.4f), new Vector3(0.9f, 0.7f, 0.8f)), (new Vector3(0.5f, 0, -1.75f), new Vector3(1.0f, 1.1f, 0.9f)), (new Vector3(-0.5f, 0, 0.9f), new Vector3(1.0f, 2.3f, 1.0f)) })
            peak.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Forward, Rf(r, -0.1f, 0.1f)) * Basis.FromScale(s * 0.85f), pk + o * 0.8f + Vector3.Up * s.Y * 0.85f * 0.46f));
        // scree fanning out from the peak's foot
        for (int i = 0; i < 70; i++) { float a = Rf(r, -1.2f, 1.2f), d = Rf(r, 1.1f, 2.4f); var q = pk + new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d * 1.3f); if (SEd(q.X, q.Z, ell.X + 0.1f, ell.Y + 0.1f) < 1) continue; float sz = Rf(r, 0.05f, 0.16f) * (2.6f - d) * 0.8f; k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.4f, sz * 0.6f, sz)), q + Vector3.Up * sz * 0.1f)); }
        W3Many(grp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.5f, Height = 1, RadialSegments = 9, Rings = 10 }, Shade(NRockShader, ("base", Hx("#5e5a56")), ("snow", 1f), ("snow_line", LG + 0.7f), ("jag", 0.32f)), peak);
        W3Particles(2, new Color(1f, 1f, 1f, 0.45f), 60, 2.5f, 0.9f, 0.08f, LG + 2.6f, LG + 2.9f, 0, new Vector3(1, 0.2f, 0.3f), new Vector2(pk.X, pk.Z), new Vector2(0.3f, 0.3f));   // spindrift
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-5, -3, -5), new Vector3(10, 8, 10));
        // boulders round the court, snow lying on them; the cairn; the tarn and its stones
        for (int i = 0, tries = 0; i < 46 && tries < 900; tries++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 0.75f, 0.98f);
            if (SEd(q.X, q.Y, ell.X + 0.25f, ell.Y + 0.2f) < 1 || new Vector2(q.X - pk.X, q.Y - pk.Z).Length() < 1.7f) continue;
            float s = Rf(r, 0.15f, 0.6f) * (q.Y > 3.8f ? 0.5f : 1); k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.8f, s)), new Vector3(q.X, s * 0.2f, q.Y))); i++;
        }
        var cn = new Vector3(4.75f, 0, -2.3f);
        for (int i = 0; i < 7; i++) { float s = 0.34f - i * 0.04f; k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s, 0.1f, s * 0.85f)), cn + new Vector3(Rf(r, -0.02f, 0.02f), 0.05f + i * 0.085f, Rf(r, -0.02f, 0.02f)))); }
        var tc = new Vector3(4.65f, 0, 2.85f);
        DAdd(grp, new PlaneMesh { Size = new Vector2(1.8f, 1.4f) }, Shade(NWaterShader, ("deep", Hx("#0c1a26")), ("shallow", Hx("#3a5262")), ("ctr", new Vector2(tc.X, tc.Z)), ("rad", new Vector2(0.75f, 0.52f))), false).Position = tc + Vector3.Up * 0.012f;
        for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; float s = Rf(r, 0.06f, 0.16f); k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.6f, s)), tc + new Vector3(MathF.Cos(a) * 0.78f, 0.02f, MathF.Sin(a) * 0.55f))); }
        // alpine flowers: edelweiss and gentian in the turf
        for (int i = 0; i < 260; i++) { float x = Rf(r, -6, 6), z = Rf(r, -4.5f, 4.2f); if (SEd(x, z, ell.X + 0.15f, ell.Y + 0.1f) < 1 || W3Fbm(x * 0.8f + 11, z * 0.8f) < 0.5f) continue; k.Flower[r.NextDouble() < 0.5 ? 0 : 2].Add(new Transform3D(Basis.FromScale(new Vector3(0.035f, 0.02f, 0.035f)), new Vector3(x, 0.05f, z))); }
        NEdge(k, ell, r, 200, 0.5f, 0.35f, 0f, 0.15f, 0.12f);
        var insM = LInside(Rim);
        NGrassField(k, 4500, r, (x, z) => SEd(x, z, ell.X + 0.1f, ell.Y + 0.1f) > 1 && insM(x, z) > 0.3f && W3Fbm(x * 0.8f + 11, z * 0.8f) > 0.47f && new Vector2((x - tc.X) / 0.8f, (z - tc.Z) / 0.6f).Length() > 1, (x, z) => 0.12f);
        foreach (var (x, z) in new[] { (-3.2f, -4.5f), (6.0f, -2.6f), (6.2f, 0.4f) }) NPine(k, new Vector3(x, 0, z), Rf(r, 0.8f, 1.1f), r, 0.12f);
        NCommit(k, grp, "#5a7a3a", "#4a6a30", "#24402c", rock: "#6a6660", grassRoot: "#3a3a1a", grassTip: "#b0aa60", wind: 1.6f, snow: 0.8f, rockSnowLine: LG + 0.25f);
        // cloud sea, eagles, snow flurries
        NClouds(grp, Rim, r, "#f4f6fa", "#8a96b0", 900, -2.6f, -0.7f, 140);
        NBeast(grp, new Vector3(-4.15f, 0, -3.4f), 0.4f, 0.8f, 2, r);
        NBeast(grp, new Vector3(-3.9f, 0, 1.6f), 2.3f, 0.75f, 2, r);
        XBirds(grp, new Vector3(-2.9f, 3.0f, -3.4f), 2, 1.1f, Hx("#4a3624"), r, 1.5f, false, 2);
        XBirds(grp, new Vector3(3.1f, 2.2f, -0.4f), 1, 1.8f, Hx("#4a3624"), r, 1.4f, false, 2);   // a wide loop, not turning on the spot
        W3Particles(2, new Color(1f, 1f, 1f, 0.6f), 160, 5f, 1.4f, 0.025f, LG, LG + 2.5f, 0, new Vector3(1, -0.2f, 0.2f), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(27, "#7e7a72", 27, "#8a857c", ell, 14, "#7a7670", false, 0.5f, Hx("#5a6438"));
    }

    // ---------------------------------------------------------------- Gaia Power

    /// The world tree: on your left the trunk of a colossal ancient tree rises out of sight, its buttress roots
    /// sweeping out across the ground right round the court, earth-power running green along them; the forest
    /// beneath it is fern and moss and glowing mushrooms; shafts of green-gold light fall through its canopy; spores
    /// rise glowing, leaves drift down, fireflies wander.
    void CGaia(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new NK();
        var tb = new Vector3(-6.5f, 0, -0.7f);
        // the colossal trunk (its own mesh: deep furrows, a big flare) and its roots
        var trunk = new NK();
        NTube(trunk, DBez(tb, tb + new Vector3(0.1f, 2f, 0.05f), tb + new Vector3(-0.2f, 4f, 0), tb + new Vector3(-0.4f, 7f, -0.1f), 16), t => 0.85f * (1 - t * 0.3f) + 0.4f * MathF.Pow(1 - t, 8), 32);
        var gaiaBark = Shade(NBarkShader, ("col", Hx("#5a4636")), ("moss", Hx("#4a6a28")), ("moss_amt", 0.22f), ("furrow", 20f), ("glow", 0.35f));
        DAdd(grp, trunk.Bark.Commit(), gaiaBark);
        var roots = new NK();
        foreach (var (a, len, bend) in new[] { (0.15f, 4.4f, 0.35f), (0.6f, 5.2f, 0.45f), (1.05f, 4.3f, 0.3f), (-0.35f, 4.6f, -0.4f), (-0.8f, 5.0f, -0.45f), (1.45f, 3.0f, 0.25f), (-1.35f, 2.8f, -0.25f), (0.38f, 2.6f, 0.15f), (-0.1f, 2.9f, -0.15f), (1.9f, 1.9f, 0.2f), (-1.8f, 1.9f, -0.2f) })
        {
            float ph = Rf(r, 0, 6), R0 = len > 4 ? 0.26f : 0.17f;
            Vector3 At(float t, float a0, float bend0, float from, float to, float rr, float y0)
            {
                float ang = a0 + bend0 * t * 0.9f + MathF.Sin(t * 5 + ph) * 0.07f;
                var dir = new Vector3(MathF.Cos(ang), 0, MathF.Sin(ang));
                float y = t < 0.14f ? Mathf.Lerp(y0, rr * 0.3f, t / 0.14f) : rr * (0.25f + 0.5f * MathF.Sin(t * 11 + ph));
                return tb + dir * Mathf.Lerp(from, to, t) + Vector3.Up * y;
            }
            var pts = new List<Vector3>();
            for (int i2 = 0; i2 <= 48; i2++) { float t = i2 / 48f; pts.Add(At(t, a, bend, 0.95f, len, R0 * MathF.Pow(1 - t, 1.2f) + 0.025f, 0.6f)); }
            NTube(roots, pts, t => R0 * MathF.Pow(1 - t, 1.2f) + 0.025f, 14);
            if (len > 4)   // a side root branching off, smaller, the same way
            {
                var st = pts[18]; float sa = a + bend * 0.4f + (bend > 0 ? 0.5f : -0.5f);
                var sp2 = new List<Vector3>();
                for (int i2 = 0; i2 <= 24; i2++) { float t = i2 / 24f; var dir = new Vector3(MathF.Cos(sa + MathF.Sin(t * 4 + ph) * 0.1f), 0, MathF.Sin(sa + MathF.Sin(t * 4 + ph) * 0.1f)); float rr = 0.08f * (1 - t) + 0.015f; sp2.Add(new Vector3(st.X, 0, st.Z) + dir * t * 1.5f + Vector3.Up * (t < 0.1f ? st.Y * (1 - t * 10) + rr * 0.3f * t * 10 : rr * (0.2f + 0.5f * MathF.Sin(t * 9 + ph)))); }
                NTube(roots, sp2, t => 0.08f * (1 - t) + 0.015f, 10);
            }
        }
        DAdd(grp, roots.Bark.Commit(), gaiaBark);
        // the forest under it
        for (int i = 0, tries = 0; i < 26 && tries < 700; tries++)
        {
            float x = Rf(r, -4.5f, 7.5f), z = Rf(r, -6.5f, 3.6f);
            if (SEd(x, z, ell.X + 0.6f, ell.Y + 0.5f) < 1 || (z > 3.1f && MathF.Abs(x) < 4.5f)) continue;
            NOak(k, new Vector3(x, 0, z), Rf(r, 1.4f, 2.2f), r); i++;
        }
        CForestFloor(k, r, ell, tb, 110, 1.2f);
        for (float a = -Mathf.Pi; a < Mathf.Pi; a += 0.32f)
        {
            var q = SE(a + Rf(r, -0.08f, 0.08f), ell.X + Rf(r, 0.8f, 1.3f), ell.Y + Rf(r, 0.6f, 1.0f));
            if (q.X < -4.3f || (q.Y > 3.2f && MathF.Abs(q.X) < 4.3f)) continue;
            NOak(k, new Vector3(q.X, 0, q.Y), q.Y > 3.2f ? Rf(r, 1.0f, 1.3f) : Rf(r, 1.6f, 2.2f), r);
        }
        // the spring among the roots: clear water welling up, ringed with mossy stones
        var spc = new Vector3(-4.75f, 0, 2.4f);
        DAdd(grp, new PlaneMesh { Size = new Vector2(1.4f, 1.1f) }, Shade(NWaterShader, ("deep", Hx("#0e3a30")), ("shallow", Hx("#3a8a70")), ("ctr", new Vector2(spc.X, spc.Z)), ("rad", new Vector2(0.6f, 0.45f))), false).Position = spc + Vector3.Up * 0.014f;
        for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; float sz = Rf(r, 0.07f, 0.15f); k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.4f, sz * 0.7f, sz)), spc + new Vector3(MathF.Cos(a) * 0.62f, 0.02f, MathF.Sin(a) * 0.47f))); }
        DLight(spc + Vector3.Up * 0.3f, Hx("#60ffd0"), 0.6f, 2f, true);
        NEdge(k, ell, r, 240, 0.2f, 0.35f, 0.35f, 0.1f, 0.2f);
        for (int i = 0; i < 14; i++) { float a = Rf(r, -1.2f, 1.2f); var q = tb + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * Rf(r, 1.3f, 3.5f); NMushrooms(k, q, r, 4); }
        NCommit(k, grp, "#3e7a2c", "#2e6224", "#24402a", "#3e3226", "#5a5a50", "#3a6020", "#4a8a2e", leafGlow: 0.25f, cap: "#70ffb0", capGlow: 1.8f, grassRoot: "#1a300e", grassTip: "#5a9a30", wind: 0.5f);
        NBeast(grp, new Vector3(4.85f, 0, 1.4f), -2.4f, 0.9f, 0, r);
        foreach (var (x, z, c) in new[] { (-3.9f, 3.0f, "#80ffc0"), (4.4f, -2.6f, "#e8f0a0") }) NButterfly(grp, new Vector3(x, 0, z), Hx(c), r);
        // light and life
        foreach (var (x, z, yaw, ph) in new[] { (-4.1f, -2.6f, 0.4f, 0f), (-4.3f, 1.6f, 0.2f, 2.2f), (4.3f, -2.0f, -0.4f, 1.1f), (2.0f, -3.7f, 0.1f, 3.3f) }) LCurtain(grp, new Vector3(x, 0, z), yaw, ph);
        W3Particles(0, new Color(0.5f, 1f, 0.55f, 0.8f), 160, 6f, 0.18f, 0.04f, LG, LG + 0.3f, 0, Vector3.Up, new Vector2(-3.5f, 0), new Vector2(3f, 4f));   // spores rising from the roots
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        W3Particles(2, new Color(0.85f, 1f, 0.4f, 0.9f), 50, 4f, 0.15f, 0.035f, LG + 0.2f, LG + 1.4f, 0, Vector3.Up, Vector2.Zero, new Vector2(6.5f, 4.5f));   // fireflies
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        NLeafFall(Hx("#6a9a34"), 60, LG + 0.4f, LG + 3f, new Vector2(6.5f, 4.5f));
        DLight(new Vector3(-4.5f, 0.6f, -0.5f), Hx("#60ff90"), 0.8f, 4f, true);
        CLand(26, "#3a3020", 26, "#4a3c28", ell, 7, "#4a3a26");
    }

    // ---------------------------------------------------------------- Jurassic World

    /// Mottled reptile skin: darker saddles down the back, pale belly, wrinkles.
    const string NSkinShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.4, 0.42, 0.3);
uniform vec3 dark : source_color = vec3(0.2, 0.22, 0.16);
uniform vec3 belly : source_color = vec3(0.7, 0.66, 0.5);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  vec3 c = col * (0.8 + 0.3 * w3fbm(wp.xz * 6.0 + wp.y * 4.0));
  c = mix(c, dark, smoothstep(0.5, 0.65, w3fbm(wp.xz * 3.0 + wp.y * 2.0)) * smoothstep(-0.2, 0.6, wn.y));
  c = mix(c, belly, smoothstep(-0.2, -0.7, wn.y));
  c *= 0.85 + 0.2 * w3n(wp.xz * 60.0 + wp.y * 50.0);
  ALBEDO = c; ROUGHNESS = 0.65; SPECULAR = 0.35;
}";

    /// A long-necked sauropod standing at p, browsing: body, pillar legs, a long neck that swings slowly, a small head
    /// that dips and lifts, a long tail sweeping.
    void NSauropod(Node3D grp, Vector3 p, float yaw, float s)
    {
        var root = new Node3D { Position = p, Rotation = new Vector3(0, yaw, 0), Scale = Vector3.One * s }; grp.AddChild(root);
        var skin = Shade(NSkinShader);
        DAdd(root, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 28, Rings = 16 }, skin).Transform = new Transform3D(Basis.FromScale(new Vector3(1.15f, 0.95f, 1.95f)), new Vector3(0, 1.05f, 0));
        foreach (var (x, z) in new[] { (-0.28f, -0.55f), (0.28f, -0.55f), (-0.3f, 0.55f), (0.3f, 0.55f) })
        {
            DAdd(root, DTube(new List<Vector3> { new(x, 1.05f, z), new(x * 1.1f, 0.6f, z + 0.03f), new(x * 1.1f, 0.05f, z) }, t => 0.17f - t * 0.04f, 14), skin);
            DAdd(root, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.17f, Height = 0.08f, RadialSegments = 14 }, W3M(Hx("#2a2a20"), 0.8f)).Position = new Vector3(x * 1.1f, 0.04f, z);
        }
        var neck = new Node3D { Position = new Vector3(0, 1.3f, -0.8f) }; root.AddChild(neck);
        var np = DBez(Vector3.Zero, new Vector3(0, 0.5f, -0.4f), new Vector3(0, 1.4f, -0.6f), new Vector3(0, 1.9f, -0.95f), 22);
        DAdd(neck, DTube(np, t => 0.3f * (1 - t * 0.72f), 14), skin);
        var head = new Node3D { Position = np[^1] }; neck.AddChild(head);
        DAdd(head, new CapsuleMesh { Radius = 0.1f, Height = 0.36f }, skin).Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2 + 0.4f), new Vector3(0, -0.02f, -0.12f));
        foreach (int sd in new[] { -1, 1 }) DAdd(head, new SphereMesh { Radius = 0.018f, Height = 0.036f }, W3M(Hx("#100c08"), 0.2f), false).Position = new Vector3(sd * 0.08f, 0.03f, -0.08f);
        DSwing(neck, new Vector3(6, 14, 0), 9f);
        DSwing(head, new Vector3(22, 0, 0), 4.5f, 1f);
        var tail = new Node3D { Position = new Vector3(0, 1.05f, 0.85f) }; root.AddChild(tail);
        DAdd(tail, DTube(DBez(Vector3.Zero, new Vector3(0, 0, 0.6f), new Vector3(0.1f, -0.5f, 1.4f), new Vector3(0.3f, -0.85f, 2.4f), 22), t => 0.34f * (1 - t * 0.95f), 12), skin);
        DSwing(tail, new Vector3(0, 12, 0), 6f, 0.5f);
    }

    /// A pterosaur gliding in circles: a slim body, a long beak and crest, membrane wings that flap now and then.
    void NPteros(Node3D grp, Vector3 c, int n, float rad, Random r)
    {
        var skin = Plain((StandardMaterial3D)W3MNow(Hx("#5a4a3a"), 0.6f, 0, null, 1, false));
        var memb = (StandardMaterial3D)W3MNow(new Color(0.55f, 0.38f, 0.28f, 0.92f), 0.6f, 0, null, 1, true); memb.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        for (int i = 0; i < n; i++)
        {
            var piv = new Node3D { Position = c + Vector3.Up * Rf(r, -0.3f, 0.3f), RotationDegrees = new Vector3(0, i * 360f / n, 0) }; grp.AddChild(piv);
            var b = new Node3D { Position = new Vector3(rad * Rf(r, 0.8f, 1.2f), 0, 0), RotationDegrees = new Vector3(0, 0, 18) }; piv.AddChild(b);
            var hide = Shade(NSkinShader, ("col", Hx("#6a5240")), ("dark", Hx("#3a2a1e")), ("belly", Hx("#b09a7a")));
            DAdd(b, DTube(DBez(new Vector3(0, 0, 0.16f), new Vector3(0, 0.01f, 0.05f), new Vector3(0, 0.02f, -0.08f), new Vector3(0, 0.04f, -0.15f), 12), t => 0.022f + 0.025f * MathF.Sin(MathF.PI * t), 12), hide, false);
            DAdd(b, DTube(DBez(new Vector3(0, 0.04f, -0.15f), new Vector3(0, 0.05f, -0.2f), new Vector3(0, 0.045f, -0.26f), new Vector3(0, 0.03f, -0.3f), 8), t => 0.022f * (1 - t * 0.4f), 10), hide, false);   // the head
            DAdd(b, new CylinderMesh { TopRadius = 0, BottomRadius = 0.025f, Height = 0.26f }, skin, false).Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(0, 0.02f, -0.27f));   // beak
            DAdd(b, new CylinderMesh { TopRadius = 0, BottomRadius = 0.02f, Height = 0.16f }, skin, false).Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2 + 0.5f), new Vector3(0, 0.07f, -0.1f));   // crest
            foreach (int sd in new[] { -1, 1 })
            {
                var sh = new Node3D { Position = new Vector3(sd * 0.03f, 0.01f, -0.05f) }; b.AddChild(sh);
                var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
                Vector3 A = Vector3.Zero, B = new(sd * 0.32f, 0.02f, 0.04f), C = new(sd * 0.62f, 0, 0.12f), D = new(0, 0, 0.22f);
                foreach (var v in new[] { A, B, D, B, C, D }) { st.SetNormal(Vector3.Up); st.SetUV(new Vector2(v.X * sd / 0.62f, v.Z / 0.22f)); st.AddVertex(v); }
                DAdd(sh, st.Commit(), Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + "\nvoid fragment() { vec2 q = UV; float vein = smoothstep(0.02, 0.0, abs(fract(q.x * 7.0 + q.y * 1.5) - 0.5) - 0.47); vec3 c = vec3(0.5, 0.34, 0.24) * (0.8 + 0.25 * w3n(q * 20.0)); c = mix(c, vec3(0.28, 0.18, 0.12), vein * 0.7); ALBEDO = c; ROUGHNESS = 0.55; BACKLIGHT = vec3(0.6, 0.35, 0.2); }"), false);
                DAdd(sh, DTube(new List<Vector3> { A, B, C }, t => 0.012f * (1 - t * 0.6f), 6), hide, false);   // the arm and the long wing finger
                var f = Twn(sh).SetLoops().SetTrans(Tween.TransitionType.Sine); f.TweenInterval(Rf(r, 1, 3));
                for (int j = 0; j < 2; j++) { f.TweenProperty(sh, "rotation:z", sd * 0.6f, 0.35); f.TweenProperty(sh, "rotation:z", -sd * 0.3f, 0.4); }
                f.TweenProperty(sh, "rotation:z", 0f, 0.3);
            }
            var circ = Twn(piv).SetLoops(); circ.TweenProperty(piv, "rotation:y", piv.Rotation.Y + Mathf.Tau, Rf(r, 16, 22));
        }
    }

    /// A tree fern or cycad: a scaly trunk, a crown of long fronds arching out (cycads: stiff and short).
    static void NTreeFern(NK k, Vector3 p, float h, Random r, bool cycad = false)
    {
        var top = p + Vector3.Up * h + new Vector3(Rf(r, -0.1f, 0.1f), 0, Rf(r, -0.1f, 0.1f));
        NTube(k, DBez(p, p + Vector3.Up * h * 0.4f, top - Vector3.Up * h * 0.3f, top, 8), t => (cycad ? 0.12f : 0.07f) * (1.2f - t * 0.4f), 9);
        int n = cycad ? 12 : 10;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n + Rf(r, -0.2f, 0.2f), L = cycad ? Rf(r, 0.5f, 0.7f) : Rf(r, 0.9f, 1.3f);
            k.Frond.Add(new Transform3D(new Basis(Vector3.Up, a) * new Basis(Vector3.Right, -(cycad ? Rf(r, 0.6f, 1.0f) : Rf(r, 0.15f, 0.45f))) * Basis.FromScale(new Vector3(L * 0.32f, L, L)), top));
        }
    }

    /// Jurassic World: the table in a clearing in a steaming prehistoric jungle; on your left a long-necked sauropod
    /// browses the tree ferns, neck swinging, tail sweeping; tree ferns, cycads and horsetails crowd the court;
    /// behind on the right a cliff drops a waterfall into a lake thick with reeds, mist rising from it; pterosaurs
    /// wheel overhead, dragonflies dart over the water.
    void CJurassic(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        var k = new NK();
        var sp = new Vector3(-4.6f, 0, -0.7f);
        NSauropod(grp, sp, Mathf.Pi * 0.1f, 0.82f);
        // the lake, its cliff and waterfall
        var lc = new Vector3(5.15f, 0, 2.3f);
        DAdd(grp, new PlaneMesh { Size = new Vector2(2.4f, 2.2f) }, Shade(NWaterShader, ("deep", Hx("#16302c")), ("shallow", Hx("#4a6a50")), ("ctr", new Vector2(lc.X, lc.Z)), ("rad", new Vector2(1.0f, 0.95f))), false).Position = lc + Vector3.Up * 0.012f;
        var cliff = new List<Transform3D>();
        for (int i = 0; i < 7; i++) { float z = 0.6f + i * 0.55f; float hh = Rf(r, 1.3f, 2.0f) * (i == 3 ? 1.15f : 1); cliff.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.85f, hh, 0.8f)), new Vector3(6.55f + W3H(i, 4) * 0.25f, hh * 0.4f, z))); }
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 14 }, Shade(NRockShader, ("base", Hx("#8a6e52")), ("moss", Hx("#3a5a22")), ("moss_amt", 0.9f), ("jag", 0.4f)), cliff);
        var fallM = Shade("shader_type spatial;\nrender_mode cull_disabled, blend_mix, depth_draw_never;\n" + W3Noise + "\nvoid fragment() { float e = abs(UV.x - 0.5) * 2.0; float s = w3fbm(vec2(UV.x * 7.0, UV.y * 5.0 - TIME * 2.5)); ALBEDO = vec3(0.85, 0.92, 0.95) * (0.75 + 0.35 * s); ALPHA = smoothstep(1.0, 0.6, e) * (0.55 + 0.45 * s) * smoothstep(0.0, 0.1, UV.y); ROUGHNESS = 0.2; }");
        var fall = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.45f, 1.5f) }, MaterialOverride = fallM, Position = new Vector3(6.15f, LG + 0.7f, 2.25f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        fall.RotationDegrees = new Vector3(-12, -90, 0); fall.Visible = false; After(1.8, () => { if (IsInstanceValid(fall)) fall.Visible = true; });
        W3Particles(2, new Color(1f, 1f, 1f, 0.35f), 60, 2.2f, 0.5f, 0.16f, LG + 0.02f, LG + 0.15f, 0, Vector3.Up, new Vector2(5.95f, 2.25f), new Vector2(0.15f, 0.3f));   // spray
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-4, -2, -4), new Vector3(8, 6, 8));
        W3Particles(2, new Color(0.9f, 0.95f, 0.95f, 0.1f), 40, 7f, 0.1f, 0.3f, LG + 0.05f, LG + 0.4f, 0, Vector3.Up, new Vector2(lc.X, lc.Z), new Vector2(1.2f, 0.9f));   // mist off the lake
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-4, -2, -4), new Vector3(8, 6, 8));
        // reeds and horsetails round the water
        for (int i = 0; i < 40; i++) { float a = Rf(r, 0, Mathf.Tau); var q = lc + new Vector3(MathF.Cos(a) * 1.4f, 0, MathF.Sin(a) * 1.1f) * Rf(r, 0.9f, 1.1f); if (q.X > 5.9f) continue; for (int j = 0; j < 6; j++) k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.8f, Rf(r, 0.35f, 0.6f), 1)), q + new Vector3(Rf(r, -0.08f, 0.08f), 0, Rf(r, -0.08f, 0.08f)))); }
        // tree ferns, cycads, ferns round the court
        for (int i = 0, tries = 0; i < 50 && tries < 1400; tries++)
        {
            float x = Rf(r, -7.5f, 7.5f), z = Rf(r, -6.5f, 3.9f);
            if (SEd(x, z, ell.X + 0.35f, ell.Y + 0.3f) < 1 || new Vector2(x - sp.X, z - sp.Z).Length() < 1.6f || new Vector2((x - lc.X) / 1.6f, (z - lc.Z) / 1.3f).Length() < 1) continue;
            if (z > 3.2f && MathF.Abs(x) < 4.5f) continue;
            NTreeFern(k, new Vector3(x, 0, z), r.NextDouble() < 0.3 ? Rf(r, 0.3f, 0.5f) : Rf(r, 1.0f, 1.9f), r, r.NextDouble() < 0.3); i++;
        }
        NTreeFern(k, sp + new Vector3(0.6f, 0, -2.4f), 2.0f, r);
        CForestFloor(k, r, ell, lc, 120, 1.4f);
        // a nest of eggs in a ring of twigs at the jungle's edge
        var nc = new Vector3(-3.6f, 0, 3.45f);
        for (int i = 0; i < 14; i++) { float a0 = i * Mathf.Tau / 14, a1 = a0 + 0.9f; NTube(k, new List<Vector3> { nc + new Vector3(MathF.Cos(a0) * 0.24f, 0.04f + (i % 3) * 0.02f, MathF.Sin(a0) * 0.2f), nc + new Vector3(MathF.Cos(a1) * 0.25f, 0.05f, MathF.Sin(a1) * 0.21f) }, t => 0.018f, 5); }
        for (int i = 0; i < 5; i++) { float a = i * 1.26f; k.Egg.Add(new Transform3D(new Basis(Vector3.Forward, Rf(r, -0.4f, 0.4f)) * Basis.FromScale(new Vector3(0.09f, 0.12f, 0.09f)), nc + new Vector3(MathF.Cos(a) * 0.09f, 0.06f, MathF.Sin(a) * 0.07f))); }
        // bones of something that did not make it, half sunk
        for (int i = 0; i < 8; i++) NTube(k, DBez(new Vector3(3.2f + i * 0.1f, 0.02f, 3.6f), new Vector3(3.2f + i * 0.1f, 0.14f, 3.7f), new Vector3(3.25f + i * 0.1f, 0.16f, 3.85f), new Vector3(3.3f + i * 0.1f, 0.02f, 3.95f), 6), t => 0.014f, 5);
        NEdge(k, ell, r, 240, 0.2f, 0.3f, 0.45f, 0.05f, 0.22f);
        NGrassField(k, 2500, r, (x, z) => SEd(x, z, ell.X + 0.1f, ell.Y + 0.1f) > 1 && new Vector2((x - lc.X) / 1.4f, (z - lc.Z) / 1.1f).Length() > 1, (x, z) => 0.18f);
        NCommit(k, grp, "#4a7a2a", "#3a6824", fern: "#4a8a2c", bark: "#5a4632", rock: "#7a6a52", moss: "#3a5a22", grassRoot: "#24360e", grassTip: "#8aaa40", wind: 0.6f);
        // dragonflies over the water
        var dm = (StandardMaterial3D)W3MNow(new Color(0.7f, 0.85f, 1f, 0.6f), 0.2f, 0.3f, null, 1, true); dm.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        for (int i = 0; i < 4; i++)
        {
            var d = new Node3D { Position = lc + new Vector3(Rf(r, -0.8f, 0.8f), 0.35f, Rf(r, -0.6f, 0.6f)) }; grp.AddChild(d);
            DAdd(d, new CapsuleMesh { Radius = 0.008f, Height = 0.1f }, W3M(Hx("#2a7a8a"), 0.3f, 0.5f), false).RotationDegrees = new Vector3(90, 0, 0);
            DAdd(d, new BoxMesh { Size = new Vector3(0.14f, 0.002f, 0.025f) }, dm, false).Position = new Vector3(0, 0.005f, -0.01f);
            DAdd(d, new BoxMesh { Size = new Vector3(0.12f, 0.002f, 0.022f) }, dm, false).Position = new Vector3(0, 0.005f, 0.015f);
            var tw = Twn(d).SetLoops().SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            for (int j = 0; j < 6; j++) { tw.TweenProperty(d, "position", lc + new Vector3(Rf(r, -1.1f, 1.1f), Rf(r, 0.2f, 0.5f), Rf(r, -0.8f, 0.8f)), 0.35); tw.TweenInterval(Rf(r, 0.4f, 1.2f)); }
        }
        NPteros(grp, new Vector3(-0.5f, 2.6f, -3.2f), 3, 1.8f, r);
        NLeafFall(Hx("#7a9a3a"), 30, LG + 0.4f, LG + 2.6f, new Vector2(6.5f, 4.5f));
        W3Particles(2, new Color(1f, 0.95f, 0.7f, 0.35f), 80, 6f, 0.06f, 0.02f, LG + 0.2f, LG + 1.8f, 0, Vector3.Up, Vector2.Zero, new Vector2(6f, 4f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(26, "#4a4228", 26, "#584e30", ell, 7, "#5a4c30");
    }

    // ---------------------------------------------------------------- Rising Air Current

    /// The wind's summit: the table on a wind-scoured limestone tableland far above the clouds; on your left a
    /// wind-carved spire and a great natural arch; wind-bent pines clinging to the edge, grass streaming flat; clouds
    /// stream past below and level with the rim; a hawk soars close, riding the updraft, others far off; streaks of
    /// wind, feathers and leaves lifted spiralling; pennants snap on their poles.
    void CRisingAir(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.4f, 3.25f);
        Vector2 Rim(float a) => LRim(a, 6.6f, 5.6f, 4.7f, 4.25f, 41);
        LIsle(Rim, 7f, "#b8b0a0", "#a49c8c", "#d8e4f4", 27, 0f, Hx("#7a8a4a"));
        var k = new NK();
        // the arch and the spire
        var ac = new Vector3(-5.05f, 0, -2.55f);   // the arch stands across the far left corner, its opening toward you
        var lime = Shade(NRockShader, ("base", Hx("#b4aa94")), ("moss", Hx("#7a8a4a")), ("moss_amt", 0.35f), ("jag", 0.28f));
        var span = new NK();
        var archPts = new List<Vector3>();
        for (int i = 0; i <= 40; i++) { float t = i / 40f, a = t * Mathf.Pi; archPts.Add(ac + new Vector3(-MathF.Cos(a) * 0.9f, MathF.Sin(a) * 1.6f - 0.1f, -0.12f * MathF.Sin(a) + 0.05f * MathF.Sin(t * 9))); }
        NTube(span, archPts, t => 0.42f - 0.14f * MathF.Sin(t * Mathf.Pi) + 0.06f * MathF.Sin(t * 23), 16);
        var spire = new Vector3(-4.95f, 0, 1.55f);
        NTube(span, DBez(spire, spire + new Vector3(0.05f, 1.0f, 0), spire + new Vector3(-0.1f, 2.0f, 0.05f), spire + new Vector3(-0.05f, 2.9f, 0), 30), t => 0.6f * (1 - t * 0.8f) + 0.08f * MathF.Sin(t * 19), 16);
        DAdd(grp, span.Bark.Commit(), lime);
        var arch = new List<Transform3D>();
        foreach (var (o, sz) in new[] { (new Vector3(-1.0f, 0, 0.1f), 0.55f), (new Vector3(1.0f, 0, 0.05f), 0.5f), (new Vector3(0.3f, 0, 4.6f), 0.45f), (new Vector3(-0.3f, 0, 3.7f), 0.35f) })
            arch.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.5f, sz, sz * 1.3f)), ac + o + Vector3.Up * sz * 0.2f));
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 20, Rings = 14 }, lime, arch);
        // rocks, wind-bent pines at the edge, streaming grass
        for (int i = 0, tries = 0; i < 36 && tries < 900; tries++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r, 0.78f, 0.98f);
            if (SEd(q.X, q.Y, ell.X + 0.25f, ell.Y + 0.2f) < 1 || q.X < -4.4f && q.Y < 2.3f) continue;
            float s = Rf(r, 0.12f, 0.42f) * (q.Y > 3.6f ? 0.5f : 1); k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.7f, s)), new Vector3(q.X, s * 0.15f, q.Y))); i++;
        }
        foreach (var (x, z, h) in new[] { (5.4f, -2.8f, 1.2f), (5.9f, 0.2f, 1.0f), (-3.0f, -4.3f, 1.1f), (2.2f, -4.4f, 0.9f), (-4.6f, 2.9f, 0.8f) }) NPine(k, new Vector3(x, 0, z), h, r, 0.35f);
        var insR = LInside(Rim);
        NGrassField(k, 5000, r, (x, z) => SEd(x, z, ell.X + 0.1f, ell.Y + 0.1f) > 1 && insR(x, z) > 0.15f && W3Fbm(x * 0.7f + 4, z * 0.7f) > 0.42f && !(x < -4.2f && z < 2.2f), (x, z) => 0.2f);
        // pennants on poles
        foreach (var (x, z, c) in new[] { (4.85f, -1.4f, "#c83a2a"), (4.85f, 2.2f, "#e8e4d8"), (-1.8f, -3.45f, "#3a6ab0"), (1.9f, -3.45f, "#e0b030") }) XBanner(grp, new Vector3(x, 0, z), 0.95f, 0.05f, Hx(c), r);
        // a line of small flags strung between the far poles and down the right side, each snapping in the wind
        foreach (var (a, b) in new[] { (new Vector3(-1.8f, 0.9f, -3.45f), new Vector3(1.9f, 0.9f, -3.45f)), (new Vector3(4.85f, 0.9f, -1.4f), new Vector3(4.85f, 0.9f, 2.2f)) })
        {
            var line = new List<Vector3>(); for (int i = 0; i <= 16; i++) { float t = i / 16f; line.Add(a.Lerp(b, t) + Vector3.Down * 0.22f * 4 * t * (1 - t)); }
            DAdd(grp, DTube(line, t => 0.005f, 4), W3M(Hx("#3a3026"), 0.8f), false);
            string[] pal = { "#c83a2a", "#e0b030", "#3a6ab0", "#e8e4d8", "#3a8a4a" };
            for (int i = 1; i < 16; i++)
            {
                var fl = new Node3D { Position = line[i] }; grp.AddChild(fl);
                var d = (line[i + 1] - line[i - 1]).Normalized();
                fl.Basis = Basis.LookingAt(d.Cross(Vector3.Up).Normalized(), Vector3.Up);
                var fm = Plain((StandardMaterial3D)W3MNow(Hx(pal[i % 5]), 0.8f, 0, null, 1, false));
                var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
                foreach (var v in new[] { new Vector3(-0.07f, 0, 0), new Vector3(0.07f, 0, 0), new Vector3(0, -0.13f, 0.0f) }) { st.SetNormal(Vector3.Back); st.AddVertex(v); }
                DAdd(fl, st.Commit(), fm, false);
                var tw = Twn(fl).SetLoops(); float ph = Rf(r, 0.12f, 0.22f);
                tw.TweenProperty(fl, "rotation:x", 0.9f, ph); tw.TweenProperty(fl, "rotation:x", 0.3f, ph);
            }
        }
        // a hawk's nest high on the spire, a cairn of stones with feathers stuck in it
        for (int i = 0; i < 10; i++) { float a0 = i * Mathf.Tau / 10; NTube(k, new List<Vector3> { spire + new Vector3(MathF.Cos(a0) * 0.18f, 2.55f, MathF.Sin(a0) * 0.16f), spire + new Vector3(MathF.Cos(a0 + 1f) * 0.2f, 2.58f, MathF.Sin(a0 + 1f) * 0.18f) }, t => 0.02f, 5); }
        var cn = new Vector3(3.4f, 0, 3.6f);
        for (int i = 0; i < 6; i++) { float sz = 0.22f - i * 0.03f; k.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz, 0.07f, sz * 0.85f)), cn + Vector3.Up * (0.035f + i * 0.06f))); }
        NEdge(k, ell, r, 220, 0.45f, 0.5f, 0f, 0.05f, 0.18f);
        NCommit(k, grp, "#5a7a3a", "#4a6a30", "#2a4a34", rock: "#b4ac9a", moss: "#7a8a4a", grassRoot: "#4a5a24", grassTip: "#c8d070", wind: 2.4f);
        // clouds streaming past, the hawks, the wind
        NClouds(grp, Rim, r, "#ffffff", "#8a98b8", 900, -3.0f, -1.0f, 70, true);
        XBirds(grp, new Vector3(-3.0f, 2.4f, -0.2f), 1, 1.9f, Hx("#6a4a2c"), r, 2.3f, false, 3);   // a wide loop over the far side, not turning on the spot
        XBirds(grp, new Vector3(2.5f, 2.8f, -3.3f), 2, 1.2f, Hx("#5a4028"), r, 1.3f, false, 3);
        W3Particles(2, new Color(1f, 1f, 1f, 0.35f), 90, 1.6f, 4.5f, 0.02f, LG + 0.1f, LG + 2.4f, 4f, new Vector3(1, 0.05f, 0.15f), Vector2.Zero, new Vector2(7f, 5f));   // wind streaks
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        NLeafFall(Hx("#d8d0b8"), 40, LG + 0.1f, LG + 0.6f, new Vector2(6.5f, 4.5f), 0.05f, new Vector3(0.9f, 0f, 0.2f), 0.35f);   // feathers and leaves lifted on the updraft
        CLand(27, "#b8b0a0", 27, "#c4bcac", ell, 14, "#aaa496", false, 0f, Hx("#7a8a4a"));
    }

    void NatureRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "724  Forest · built", new (string, Func<Task>)[] { ("A · an old-wood glade: oaks and firs, a moss-grown outcrop with an ancient oak on your left, ferns, sunbeams", () => CityShow("Forest", CForest, "forest")) });
        add(G, "725  Sogen · built", new (string, Func<Task>)[] { ("A · the grass sea: tall grass running in waves, a ring of standing stones on your left, a stream, wildflowers", () => CityShow("Sogen", CSogen, "meadow")) });
        add(G, "726  Mountain · built", new (string, Func<Task>)[] { ("A · the summit pass: the snowy peak on your left, boulders, a cairn, a tarn, eagles over a sea of cloud", () => CityShow("Mountain", CMountain, "alpine")) });
        add(G, "727  Gaia Power · built", new (string, Func<Task>)[] { ("A · the world tree: its trunk on your left, roots glowing with earth-power round the court, spores, sunbeams", () => CityShow("Gaia Power", CGaia, "gaia")) });
        add(G, "728  Jurassic World · built", new (string, Func<Task>)[] { ("A · a prehistoric jungle: a sauropod browsing on your left, tree ferns, a waterfall into a misty lake, pterosaurs", () => CityShow("Jurassic World", CJurassic, "jungle")) });
        add(G, "729  Rising Air Current · built", new (string, Func<Task>)[] { ("A · the wind's summit: a limestone arch and spire on your left, clouds streaming past, a hawk on the updraft", () => CityShow("Rising Air Current", CRisingAir, "sky")) });
    }
}
