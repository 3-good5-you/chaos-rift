using Godot;

namespace PoC.Game.UI;

/// 3.0 EXPANSION Field Spell worlds (2026-12-11, lab rows 738+). Same rules as the earlier sets: each its own idea
/// from its card and its reference paintings (game/Godot/assets/New folder/<card>), the landmark on your left, a plain
/// field under the cards, detail packed round the table, something always moving.
public partial class DuelField
{
    // ---------------------------------------------------------------- Japanese castle kit

    /// One Japanese-castle batch: keep and house walls (lit shoji windows), fitted stone, gable fronts, tile roofs (one
    /// surface per roof), ridge tubes, and props merged per material.
    sealed class JK
    {
        public readonly SurfaceTool Keep = new(), Town = new(), Stone = new(), Gable = new();
        public int TownN;
        public readonly ArrayMesh Roof = new();
        public readonly NK Ridge = new();
        public readonly List<Transform3D> SBox = new(), SCyl6 = new(), SRoof6 = new(), Glow = new(), Wood = new(), Gold = new(), GoldBall = new(), Wall = new(), Cap = new(), Dark = new(), Door = new();
        public JK() { foreach (var s in new[] { Keep, Town, Stone, Gable }) s.Begin(Mesh.PrimitiveType.Triangles); }
    }

    /// Fitted granite (ishigaki) or plain carved stone (`block` 0), mapped from the world so any box or slope gets it:
    /// irregular courses, dark joints, gold lichen and moss on the tops and in the joints.
    const string JStoneShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 base : source_color = vec3(0.36, 0.34, 0.4);
uniform float block = 1.0;
varying vec3 wp; varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz); }
void fragment() {
  bool top = wn.y > 0.7;
  vec2 uv = top ? wp.xz : (abs(wn.x) > abs(wn.z) ? wp.zy : wp.xy);
  vec2 w = uv + (vec2(w3n(uv * 6.0), w3n(uv * 6.0 + 9.0)) - 0.5) * 0.035 * block;
  vec2 sz = vec2(0.16, 0.085);
  float row = floor(w.y / sz.y); vec2 q = vec2(w.x / (sz.x * (0.75 + 0.5 * w3h(vec2(row, 1.0)))) + w3h(vec2(row, 2.0)) * 5.0, w.y / sz.y);
  vec2 cell = floor(q); vec2 f = fract(q);
  float j = smoothstep(0.0, 0.07, min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y)));
  float k = block > 0.5 ? 1.0 : 0.0;
  vec3 c = base * mix(1.0, (0.72 + 0.4 * w3h(cell)), k) * (0.82 + 0.3 * w3fbm(uv * 9.0 + cell * k)) * mix(1.0, mix(0.3, 1.0, j), k);
  c *= 0.9 + 0.15 * w3n(uv * 80.0);
  float lich = smoothstep(0.6, 0.78, w3fbm(uv * 4.0 + 3.0)) * (top ? 1.0 : 0.5) + (1.0 - j) * k * smoothstep(0.5, 0.7, w3n(uv * 20.0)) * 0.6;
  c = mix(c, vec3(0.5, 0.42, 0.16) * (0.7 + 0.5 * w3n(uv * 50.0)), clamp(lich, 0.0, 1.0) * 0.55);
  ALBEDO = c; ROUGHNESS = 0.85; SPECULAR = 0.35;
}";

    /// Keep / house walls: dark vertical boards below, plaster above (from `plas_from`), posts between bays, shoji
    /// windows with lattice, many lit warm and flickering a little. UV = metres along / up the storey, UV2 = (length, height).
    const string JKeepShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 plas : source_color = vec3(0.48, 0.46, 0.53);
uniform vec3 wood : source_color = vec3(0.09, 0.075, 0.085);
uniform float plas_from = 0.62;
uniform float lit_amt = 0.6;
uniform float bay = 0.2;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float H = UV2.y, L = UV2.x; float y = UV.y / H;
  float n = max(1.0, floor(L / bay)); float cu = UV.x / L * n; float cx = fract(cu); float id = floor(cu);
  vec3 wd = wood * (0.8 + 0.35 * w3n(vec2(UV.x * 70.0, UV.y * 3.0))) * (0.86 + 0.14 * step(0.5, fract(UV.x / 0.045)));
  vec3 pl = plas * (0.84 + 0.2 * w3fbm(UV * 7.0 + wp.xz)) * (1.0 - 0.22 * smoothstep(0.55, 0.85, w3fbm(vec2(UV.x * 12.0 + wp.x, UV.y * 1.4))));
  vec3 c = mix(wd, pl, step(plas_from, y));
  c = mix(c, wood * 0.7, (1.0 - step(0.035, abs(cx - 0.0))) + step(0.965, cx));
  c = mix(c, wood * 0.6, step(abs(y - plas_from), 0.025) + step(y, 0.05));
  float wx = abs(cx - 0.5), wy = y;
  float win = step(wx, 0.27) * step(0.24, wy) * step(wy, min(plas_from - 0.06, 0.7));
  float lit = step(1.0 - lit_amt, w3h(vec2(id + floor(wp.x * 3.0 + wp.z * 7.0), floor(wp.y * 4.0))));
  vec3 em = vec3(0.0);
  if (win > 0.5) {
    vec2 g = vec2((cx - 0.23) / 0.54 * 3.0, (wy - 0.24) / (min(plas_from - 0.06, 0.7) - 0.24) * 4.0);
    float lat = max(step(0.9, fract(g.x)), step(0.9, fract(g.y)));
    vec3 paper = lit > 0.5 ? vec3(1.0, 0.72, 0.4) : vec3(0.12, 0.1, 0.14);
    c = mix(paper * (0.85 + 0.15 * w3n(g * 4.0)), wood * 0.5, lat);
    em = lit > 0.5 ? vec3(1.0, 0.62, 0.3) * (1.0 - lat) * 1.5 * (0.88 + 0.12 * sin(TIME * 3.0 + id * 7.0 + wp.y * 9.0)) : vec3(0.0);
  }
  float frame = step(wx, 0.31) * step(0.2, wy) * step(wy, min(plas_from - 0.02, 0.74)) * (1.0 - win);
  c = mix(c, wood * 1.3, frame);
  ALBEDO = c; ROUGHNESS = 0.8; EMISSION = em;
}";

    /// Kawara tiles: round tile rows running down the slope, courses, a row of end discs along the eave with a gold
    /// edge, a cool sheen in the moonlight. UV.x metres across the slope, UV.y metres up from the eave (vscale for
    /// unit meshes; UV.x is scaled by the instance's length).
    const string JTileShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 tile : source_color = vec3(0.13, 0.13, 0.19);
uniform float vscale = 1.0;
uniform float gold = 1.0;
varying vec2 m; varying vec3 wp;
void vertex() { m = vec2(UV.x * length(MODEL_MATRIX[0].xyz), UV.y * vscale); wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float rr = fract(m.x / 0.06); float cyl = sqrt(max(0.0, 1.0 - pow((rr - 0.5) * 2.0, 2.0)));
  float course = fract(m.y / 0.05);
  vec3 c = tile * (0.45 + 0.6 * cyl) * (0.82 + 0.3 * w3fbm(vec2(m.x * 3.0, m.y * 6.0) + wp.xz)) * (1.0 - 0.18 * smoothstep(0.75, 1.0, course));
  float disc = smoothstep(0.019, 0.015, length(vec2((rr - 0.5) * 0.06, m.y - 0.02))) * step(m.y, 0.04);
  c = mix(c, tile * 1.8 + vec3(0.04), disc);
  c = mix(c, vec3(0.45, 0.4, 0.2) * (0.7 + 0.4 * w3n(wp.xz * 40.0)), smoothstep(0.62, 0.8, w3fbm(wp.xz * 3.0 + m.y)) * 0.25);
  float edge = step(m.y, 0.006) * gold;
  c = mix(c, vec3(0.78, 0.6, 0.26), edge);
  ALBEDO = c; ROUGHNESS = mix(0.38, 0.3, edge); SPECULAR = 0.6; METALLIC = edge * 0.7;
}";

    /// Enclosure walls: grey plaster streaked by rain, dark timber posts and a rail along the foot.
    const string JPlasterShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 plas : source_color = vec3(0.5, 0.48, 0.56);
uniform float foot = 0.0;
varying vec3 wp; varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz); }
void fragment() {
  vec2 uv = wn.y > 0.7 ? wp.xz : (abs(wn.x) > abs(wn.z) ? wp.zy : wp.xy);
  vec3 c = plas * (0.82 + 0.22 * w3fbm(uv * 6.0));
  c *= 1.0 - 0.28 * smoothstep(0.5, 0.8, w3fbm(vec2(uv.x * 14.0, uv.y * 1.5)));
  c *= 1.0 - 0.3 * smoothstep(0.04, 0.0, wp.y - foot) ;
  vec3 timber = vec3(0.08, 0.065, 0.07) * (0.8 + 0.3 * w3n(uv * vec2(4.0, 60.0)));
  float post = step(fract(uv.x / 0.62), 0.045) * step(wn.y, 0.7);
  float rail = step(wp.y - foot, 0.035) * step(wn.y, 0.7);
  c = mix(c, timber, clamp(post + rail, 0.0, 1.0));
  ALBEDO = c; ROUGHNESS = 0.9;
}";

    /// A gable front (chidori-hafu): white plaster triangle with a gold barge-board border and a gold crest.
    const string JGableShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
void fragment() {
  float x = UV.x, y = UV.y;
  float d = 1.0 - y - 2.0 * abs(x);
  vec3 c = vec3(0.62, 0.6, 0.66) * (0.85 + 0.2 * w3fbm(UV * 9.0));
  c = mix(c, vec3(0.1, 0.08, 0.09), step(abs(fract(y * 5.0) - 0.5), 0.04) * step(0.12, d));
  float crest = step(abs(length(vec2(x, y - 0.38) * vec2(1.0, 1.6)) - 0.07), 0.02);
  float g = clamp(step(d, 0.1) + crest, 0.0, 1.0);
  c = mix(c, vec3(0.8, 0.62, 0.26), g);
  ALBEDO = c; ROUGHNESS = mix(0.85, 0.3, g); METALLIC = g * 0.7;
}";

    /// A quad by Godot's winding rule (CMesh), with UV and UV2.
    static void JQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector2 uv2, Vector3 hint)
    {
        var n = (b - a).Cross(d - a).Normalized(); if (n.Dot(hint) < 0) n = -n;
        void V(Vector3 p, Vector2 u) { st.SetNormal(n); st.SetUV(u); st.SetUV2(uv2); st.AddVertex(p); }
        void T(Vector3 p, Vector3 q, Vector3 s, Vector2 up, Vector2 uq, Vector2 us) { if ((q - p).Cross(s - p).Dot(n) > 0) { (q, s) = (s, q); (uq, us) = (us, uq); } V(p, up); V(q, uq); V(s, us); }
        T(a, b, c, ua, ub, uc); T(a, c, d, ua, uc, ud);
    }

    /// The four walls of a storey or house round c, half-sizes hx/hz, from y0 to y1.
    static void JWalls(SurfaceTool st, Vector3 c, float hx, float hz, float y0, float y1)
    {
        float H = y1 - y0;
        void F(Vector3 a, Vector3 b, Vector3 n) { float L = (b - a).Length(); JQuad(st, c + a + Vector3.Up * y0, c + b + Vector3.Up * y0, c + b + Vector3.Up * y1, c + a + Vector3.Up * y1, new(0, 0), new(L, 0), new(L, H), new(0, H), new(L, H), n); }
        F(new(hx, 0, -hz), new(hx, 0, hz), Vector3.Right); F(new(-hx, 0, hz), new(-hx, 0, -hz), Vector3.Left);
        F(new(hx, 0, hz), new(-hx, 0, hz), Vector3.Back); F(new(-hx, 0, -hz), new(hx, 0, -hz), Vector3.Forward);
    }

    /// A battered stone base (musha-gaeshi): sides curving in steeply towards the top, half-sizes at the top hx/hz.
    static void JBatter(SurfaceTool st, Vector3 c, float hx, float hz, float h, float batter)
    {
        const int rows = 7;
        Vector3 P(int k, float sx, float sz) { float t = k / (float)rows, off = batter * (1 - t) * (1 - t); return c + new Vector3(sx * (hx + off), h * t, sz * (hz + off)); }
        for (int k = 0; k < rows; k++)
            foreach (var (s0, s1, n) in new[] { ((1f, -1f), (1f, 1f), Vector3.Right), ((1f, 1f), (-1f, 1f), Vector3.Back), ((-1f, 1f), (-1f, -1f), Vector3.Left), ((-1f, -1f), (1f, -1f), Vector3.Forward) })
                JQuad(st, P(k, s0.Item1, s0.Item2), P(k, s1.Item1, s1.Item2), P(k + 1, s1.Item1, s1.Item2), P(k + 1, s0.Item1, s0.Item2), Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, n + Vector3.Up * 0.3f);
        JQuad(st, P(rows, -1, -1), P(rows, 1, -1), P(rows, 1, 1), P(rows, -1, 1), Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector3.Up);
    }

    /// A flared tile roof from an eave rectangle (half-sizes ohx/ohz at ye, corners lifted) up to an inner rectangle
    /// (ihx/ihz at yi; one of them 0 makes a ridge): concave like a Japanese roof, smooth, the hips marked with ridge
    /// tubes and gold tips on the upturned corners. Points are relative to c.
    static void JSkirt(JK j, Vector3 c, float ohx, float ohz, float ye, float ihx, float ihz, float yi, float lift)
    {
        const int m = 10, N = 4 * m, rows = 6;
        Vector2 L(float hx, float hz, int i) { i %= N; int side = i / m; float f = (i % m) / (float)m; Vector2[] cs = { new(-hx, -hz), new(hx, -hz), new(hx, hz), new(-hx, hz) }; return cs[side].Lerp(cs[(side + 1) % 4], f); }
        float Prox(int i) { float f = (i % m) / (float)m; return MathF.Pow(1 - MathF.Min(f, 1 - f) * 2, 6); }
        Vector3 P(int i, float s)
        {
            var o = L(ohx, ohz, i); var n = L(ihx, ihz, i); float pr = Prox(i);
            var xz = o.Lerp(n, s) + o.Normalized() * lift * 0.6f * pr * (1 - s);
            return c + new Vector3(xz.X, ye + (yi - ye) * MathF.Pow(s, 1.5f) + lift * pr * (1 - s) * (1 - s), xz.Y);
        }
        var per = new float[N + 1]; for (int i = 1; i <= N; i++) per[i] = per[i - 1] + (L(ohx, ohz, i) - L(ohx, ohz, i - 1)).Length();
        float sl = new Vector2(MathF.Max(ohx - ihx, ohz - ihz), yi - ye).Length();
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void T(Vector3 a, Vector3 b, Vector3 cc, Vector2 ua, Vector2 ub, Vector2 uc) { if ((b - a).Cross(cc - a).Y > 0) { (b, cc) = (cc, b); (ub, uc) = (uc, ub); } st.SetUV(ua); st.AddVertex(a); st.SetUV(ub); st.AddVertex(b); st.SetUV(uc); st.AddVertex(cc); }
        for (int i = 0; i < N; i++)
            for (int k = 0; k < rows; k++)
            {
                float s0 = k / (float)rows, s1 = (k + 1) / (float)rows;
                Vector2 ua = new(per[i], s0 * sl), ub = new(per[i + 1], s0 * sl), uc = new(per[i + 1], s1 * sl), ud = new(per[i], s1 * sl);
                T(P(i, s0), P(i + 1, s0), P(i + 1, s1), ua, ub, uc); T(P(i, s0), P(i + 1, s1), P(i, s1), ua, uc, ud);
            }
        st.Index(); st.GenerateNormals(); st.Commit(j.Roof);
        for (int q = 0; q < 4; q++)
        {
            int i = q * m;
            NTube(j.Ridge, new List<Vector3> { P(i, 0) + Vector3.Up * 0.012f, P(i, 0.35f) + Vector3.Up * 0.014f, P(i, 0.7f) + Vector3.Up * 0.014f, P(i, 1) + Vector3.Up * 0.012f }, t => 0.016f, 6);
            j.GoldBall.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.035f), P(i, 0) + Vector3.Up * 0.02f));
        }
    }

    /// A gable front standing on a roof at b, facing n (horizontal), w wide, h tall, its two little roofs running back
    /// `depth` into the main roof.
    static void JGable(JK j, Vector3 b, Vector3 n, Vector3 sd, float w, float h, float depth)
    {
        Vector3 A = b - sd * w / 2, B = b + sd * w / 2, T = b + Vector3.Up * h;
        var st = j.Gable;
        var nn = n;
        void V(Vector3 p, Vector2 u) { st.SetNormal(nn); st.SetUV(u); st.SetUV2(Vector2.Zero); st.AddVertex(p); }
        if ((B - A).Cross(T - A).Dot(nn) > 0) { V(A, new(-0.5f, 0)); V(T, new(0, 1)); V(B, new(0.5f, 0)); } else { V(A, new(-0.5f, 0)); V(B, new(0.5f, 0)); V(T, new(0, 1)); }
        var rs = new SurfaceTool(); rs.Begin(Mesh.PrimitiveType.Triangles);
        float slope = (T - A).Length() + 0.05f;
        foreach (var E in new[] { A, B })
        {
            var e2 = E + n * 0.06f - Vector3.Up * 0.03f + (E - b).Normalized() * 0.04f; var t2 = T + n * 0.06f + Vector3.Up * 0.015f;
            var e3 = E - n * depth + Vector3.Up * h * 0.45f; var t3 = T - n * depth + Vector3.Up * 0.02f;
            JQuad(rs, e2, e3, t3, t2, new(0, 0), new(depth, 0), new(depth, slope), new(0, slope), Vector2.Zero, Vector3.Up + (E - b).Normalized());
        }
        rs.Commit(j.Roof);
        NTube(j.Ridge, new List<Vector3> { T + n * 0.07f + Vector3.Up * 0.02f, T - n * depth * 0.5f + Vector3.Up * 0.025f, T - n * depth + Vector3.Up * 0.03f }, t => 0.016f, 6);
        j.GoldBall.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.04f), T + n * 0.07f + Vector3.Up * 0.03f));
    }

    /// A castle tower: battered stone base, `n` storeys stepping in, a flared roof skirt between each, gable fronts,
    /// a hip-and-ridge top roof with gold shachihoko on the ridge ends. Faces +X (the court). Returns the ridge top.
    Vector3 JTower(JK j, Node3D grp, Vector3 c, float hx, float hz, float baseH, int n, float sh, bool gables)
    {
        JBatter(j.Stone, c, hx + 0.06f, hz + 0.06f, baseH, 0.26f * baseH / 0.7f);
        float y = baseH, ov = 0.15f + hx * 0.06f, rise = 0.09f;
        float shrink = 0.13f;
        for (int i = 0; i < n; i++)
        {
            float f = 1 - shrink * i, hxi = hx * f, hzi = hz * f, H = sh * (i == 0 ? 1.15f : 1);
            JWalls(j.Keep, c, hxi, hzi, y, y + H);
            float ye = y + H;
            if (i < n - 1)
            {
                float f2 = 1 - shrink * (i + 1);
                JSkirt(j, c, hxi + ov, hzi + ov, ye - 0.02f, hx * f2, hz * f2, ye + rise, 0.07f);
                if (gables && (i == 0 || i == 2))
                {
                    float s = 0.42f; float gx = Mathf.Lerp(hxi + ov, hx * f2, s), gy = ye - 0.02f + rise * MathF.Pow(s, 1.5f);
                    JGable(j, c + new Vector3(gx, gy, 0), Vector3.Right, Vector3.Back, hzi * 0.95f, 0.2f, 0.25f);
                }
                if (gables && i == 1)
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float s = 0.42f; float gz = Mathf.Lerp(hzi + ov, hz * f2, s), gy = ye - 0.02f + rise * MathF.Pow(s, 1.5f);
                        JGable(j, c + new Vector3(0, gy, sd * gz), new Vector3(0, 0, sd), Vector3.Right, hxi * 0.8f, 0.17f, 0.22f);
                    }
                y = ye + rise;
            }
            else
            {
                float rl = hzi * 0.6f, top = ye + 0.3f;
                JSkirt(j, c, hxi + ov, hzi + ov, ye - 0.02f, 0, rl, top, 0.08f);
                if (gables) JGable(j, c + new Vector3(hxi * 0.42f + ov * 0.3f, ye + 0.08f, 0), Vector3.Right, Vector3.Back, hzi * 0.9f, 0.2f, 0.2f);
                j.Dark.Add(CBox(c + new Vector3(0, top + 0.02f, 0), new Vector3(0.06f, 0.05f, rl * 2 + 0.06f)));
                if (gables)
                    foreach (int sd in new[] { -1, 1 })   // the shachihoko: gold carp standing on their heads, tails curled up
                    {
                        var b = c + new Vector3(0, top + 0.04f, sd * (rl + 0.01f));
                        var gold = W3M(Hx("#d8a840"), 0.25f, 0.85f, Hx("#a07020"), 0.25f);
                        DAdd(grp, DTube(DBez(b, b + new Vector3(0, 0.06f, sd * 0.03f), b + new Vector3(0, 0.12f, -sd * 0.02f), b + new Vector3(0, 0.15f, -sd * 0.07f), 12), t => 0.028f * MathF.Sin(MathF.PI * MathF.Min(1, 0.15f + t)) + 0.004f, 8), gold);
                        foreach (int fs in new[] { -1, 1 }) DAdd(grp, new BoxMesh(), gold).Transform = new Transform3D(new Basis(Vector3.Right, fs * 0.6f) * Basis.FromScale(new Vector3(0.008f, 0.05f, 0.035f)), b + new Vector3(fs * 0.012f, 0.17f, -sd * 0.08f));
                    }
                return c + Vector3.Up * top;
            }
        }
        return c;
    }

    /// A house of the castle town: plaster and dark boards, a tile roof with its ridge along the longer side.
    static void JHouse(JK j, Vector3 c, float hx, float hz, int floors, float sh = 0.26f)
    {
        float y = 0;
        for (int i = 0; i < floors; i++)
        {
            float f = i == 0 ? 1 : 0.86f;
            JWalls(j.Town, c, hx * f, hz * f, y, y + sh); j.TownN++;
            y += sh;
            bool last = i == floors - 1; float ov = 0.1f;
            if (last) { bool alongX = hx > hz; JSkirt(j, c, hx * f + ov, hz * f + ov, y - 0.01f, alongX ? hx * f * 0.6f : 0, alongX ? 0 : hz * f * 0.6f, y + MathF.Min(hx, hz) * 0.75f, 0.04f); }
            else { JSkirt(j, c, hx + ov, hz + ov, y - 0.01f, hx * 0.86f, hz * 0.86f, y + 0.06f, 0.03f); y += 0.06f; }
        }
    }

    /// A stone lantern (toro): hexagonal foot, post, platform, the fire box with its glowing paper, a flared roof
    /// and a jewel on top. Lit ones get a light.
    void JLantern(JK j, Vector3 p, float s, bool lit, float yaw = 0)
    {
        var rot = new Basis(Vector3.Up, yaw);
        Transform3D X(float y, Vector3 sz) => new(rot * Basis.FromScale(sz * s), p + Vector3.Up * y * s);
        j.SCyl6.Add(X(0.025f, new(0.2f, 0.05f, 0.2f)));
        j.SCyl6.Add(X(0.06f, new(0.14f, 0.03f, 0.14f)));
        j.SCyl6.Add(X(0.16f, new(0.07f, 0.17f, 0.07f)));
        j.SCyl6.Add(X(0.26f, new(0.17f, 0.035f, 0.17f)));
        for (int i = 0; i < 4; i++) { float a = yaw + i * Mathf.Pi / 2 + Mathf.Pi / 4; j.SBox.Add(new Transform3D(rot * Basis.FromScale(new Vector3(0.022f, 0.1f, 0.022f) * s), p + new Vector3(MathF.Cos(a) * 0.055f, 0.33f, MathF.Sin(a) * 0.055f) * s)); }
        j.Glow.Add(X(0.33f, new(0.085f, 0.085f, 0.085f)));
        j.SRoof6.Add(X(0.41f, new(0.27f, 0.07f, 0.27f)));
        j.SCyl6.Add(X(0.455f, new(0.04f, 0.03f, 0.04f)));
        j.SBox.Add(X(0.49f, new(0.035f, 0.045f, 0.035f)));
        if (lit) DLight(p + Vector3.Up * 0.33f * s, Hx("#ffb860"), 0.55f, 1.6f * s);
    }

    /// A tall nobori banner on an L-shaped pole: dark cloth with the six-circle crest of the Six Samurai, flapping.
    void JNobori(Node3D grp, Vector3 p, float h, float yaw, Color cloth, float seed)
    {
        var wood = W3M(Hx("#1c1614"), 0.7f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.016f, Height = h, RadialSegments = 6 }, wood).Position = p + Vector3.Up * h / 2;
        var piv = new Node3D { Position = p + Vector3.Up * (h - 0.04f), Rotation = new Vector3(0, yaw, 0) }; grp.AddChild(piv);
        DAdd(piv, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.008f, Height = 0.2f, RadialSegments = 5 }, wood).Transform = new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2), new Vector3(0.1f, 0, 0));
        var m = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 cloth : source_color;
uniform float seed = 0.0;
void vertex() {
  float w = UV.x;
  VERTEX.z += (sin(UV.y * 6.0 - TIME * 3.2 + seed) * 0.022 + sin(UV.y * 11.0 - TIME * 5.0 + seed) * 0.008) * (0.3 + w);
}
void fragment() {
  vec3 c = cloth * (0.75 + 0.35 * w3fbm(UV * vec2(4.0, 18.0) + seed)) * (0.9 + 0.1 * sin(UV.y * 400.0));
  vec2 q = (UV - vec2(0.5, 0.22)) * vec2(1.0, 3.4) * 1.0;
  float ring = step(abs(length(q) - 0.36), 0.04);
  float dots = 0.0;
  for (int i = 0; i < 6; i++) { float a = float(i) * 1.0472; dots += step(length(q - vec2(cos(a), sin(a)) * 0.2), 0.07); }
  dots += step(length(q), 0.07);
  float mon = clamp(ring + dots, 0.0, 1.0);
  c = mix(c, vec3(0.86, 0.84, 0.8), mon);
  float hem = step(UV.y, 0.03) + step(0.97, UV.y) + step(UV.x, 0.06);
  c = mix(c, cloth * 0.5, clamp(hem, 0.0, 1.0));
  ALBEDO = c; ROUGHNESS = 0.9; BACKLIGHT = cloth * 0.4;
}", ("cloth", cloth), ("seed", seed));
        var q = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(0.18f, h * 0.62f), SubdivideWidth = 3, SubdivideDepth = 16, Orientation = PlaneMesh.OrientationEnum.Z }, MaterialOverride = m, Position = new Vector3(0.1f, -h * 0.31f - 0.01f, 0) };
        piv.AddChild(q);
    }

    /// A gnarled, leafless tree with a twisting trunk, limbs kinking out and drooping, many twigs; the ends of its
    /// middle branches go into `perch` (crows sit there).
    static void JGnarl(NK k, Vector3 p, float h, Random r, Vector3 lean, List<Vector3> perch)
    {
        var top = p + Vector3.Up * h * 0.52f + lean * h * 0.4f;
        var tw = new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)) * h * 0.12f;
        NTube(k, DBez(p, p + Vector3.Up * h * 0.22f + tw, top - Vector3.Up * h * 0.16f - tw, top, 14), t => h * (0.07f * (1 - t * 0.55f) + 0.06f * MathF.Pow(1 - t, 8)), 10);
        for (int i = 0; i < 5; i++) { float a = i * 1.26f + Rf(r, -0.3f, 0.3f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); NTube(k, DBez(p + Vector3.Up * h * 0.05f, p + d * h * 0.07f + Vector3.Up * h * 0.02f, p + d * h * 0.13f, p + d * h * 0.19f - Vector3.Up * 0.02f, 6), t => h * 0.028f * (1 - t) + 0.005f, 6); }
        void Br(Vector3 s, Vector3 dir, float len, float rad, int depth)
        {
            var side = dir.Cross(Vector3.Up).Normalized();
            var c1 = s + dir * len * 0.35f + side * Rf(r, -0.25f, 0.25f) * len + Vector3.Up * len * Rf(r, 0.05f, 0.25f);
            var c2 = s + dir * len * 0.7f + side * Rf(r, -0.2f, 0.2f) * len + Vector3.Up * len * Rf(r, -0.12f, 0.12f);
            var e = s + dir * len + Vector3.Up * len * Rf(r, -0.15f, 0.1f);
            var pts = DBez(s, c1, c2, e, depth > 1 ? 9 : 6);
            NTube(k, pts, t => rad * (1 - t * 0.6f) + 0.0018f, depth > 1 ? 7 : 4);
            if (depth == 1) perch.Add(pts[pts.Count / 2]);
            if (depth == 0) return;
            int nc = depth == 3 ? 3 : 2;
            for (int c = 0; c < nc; c++)
            {
                var nd = dir.Rotated(Vector3.Up, Rf(r, -0.9f, 0.9f)) + Vector3.Up * Rf(r, -0.2f, 0.35f);
                Br(pts[r.Next(pts.Count / 3, pts.Count)], nd.Normalized(), len * Rf(r, 0.45f, 0.65f), rad * 0.55f, depth - 1);
            }
        }
        int nl = 5;
        for (int b = 0; b < nl; b++)
        {
            float a = b * Mathf.Tau / nl + Rf(r, -0.4f, 0.4f);
            var d = (new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) + lean * 0.8f + Vector3.Up * Rf(r, 0.15f, 0.45f)).Normalized();
            Br(top - Vector3.Up * Rf(r, 0, 0.12f) * h, d, h * Rf(r, 0.36f, 0.52f), h * 0.034f, 3);
        }
    }

    /// A Japanese black pine: a leaning, bending trunk, near-level branches carrying flat pads of needles.
    static void JPine(NK k, Vector3 p, float h, Random r)
    {
        var lean = new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized() * h * Rf(r, 0.15f, 0.35f);
        var tr = DBez(p, p + Vector3.Up * h * 0.35f + lean * 0.6f, p + Vector3.Up * h * 0.7f - lean * 0.2f, p + Vector3.Up * h + lean * 0.4f, 12);
        NTube(k, tr, t => h * 0.045f * (1 - t * 0.7f) + 0.006f, 8);
        int nb = 5 + r.Next(3);
        for (int b = 0; b < nb; b++)
        {
            float t = 0.42f + 0.55f * b / nb; var s = tr[(int)(t * (tr.Count - 1))];
            float a = Rf(r, 0, Mathf.Tau); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            float len = h * 0.36f * (1.15f - t * 0.6f);
            var e = s + d * len + Vector3.Up * h * 0.04f;
            NTube(k, DBez(s, s + d * len * 0.3f + Vector3.Up * 0.02f, e - d * len * 0.3f - Vector3.Up * 0.02f, e, 6), u => h * 0.014f * (1 - u * 0.6f) + 0.003f, 5);
            for (int i = 0; i < 5; i++)
            {
                var o = new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)) * len * 0.28f;
                (i % 2 == 0 ? k.Leaf : k.Leaf2).Add(NBall(e + o + Vector3.Up * Rf(r, 0, 0.03f) * h, len * 0.28f, h * 0.035f, len * 0.24f, Rf(r, 0, 6)));
            }
        }
        k.Leaf.Add(NBall(tr[^1] + Vector3.Up * 0.02f, h * 0.12f, h * 0.045f, h * 0.11f));
    }

    // ---------------------------------------------------------------- Shien's Castle of Mist

    /// The Six Samurai's castle on its mountain, night, in violet mist (refs: New folder/shien 1-3): the table on a
    /// raked gravel court, a plastered wall with stone footing and a tile cap round it; on your left the five-storey
    /// keep on its battered stone base, a stair and lanterns down to the court; the gate at the front-right corner
    /// with banners, the moat outside it and an arched wooden bridge; gnarled black trees with gold lichen, crows
    /// perched in them and on the walls and wheeling over the keep; the castle town's roofs and pines beyond; mist
    /// drifting over everything outside the wall.
    void CShienCastle(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var j = new JK(); var nk = new NK();
        var ell = new Vector2(4.35f, 3.15f); var wr = new Vector2(4.75f, 3.5f);
        const float gateA = 1.0f;
        var keepC = new Vector3(-5.0f, 0, -1.35f);
        // the wall: stone footing, plaster, tile cap; open for the keep and the gate
        bool KeepGap(Vector2 q) => q.X < -4.0f && q.Y > -2.35f && q.Y < -0.35f;
        int nW = 150;
        for (int i = 0; i < nW; i++)
        {
            float a0 = -Mathf.Pi + Mathf.Tau * i / nW, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / nW, am = (a0 + a1) / 2;
            var q0 = SE(a0, wr.X, wr.Y); var q1 = SE(a1, wr.X, wr.Y); var qm = (q0 + q1) / 2;
            if (KeepGap(qm) || AD(am, gateA) < 0.11f) continue;
            var t = q1 - q0; float len = t.Length() + 0.02f; var rot = new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X));
            var at = new Vector3(qm.X, 0, qm.Y);
            j.SBox.Add(new Transform3D(rot * Basis.FromScale(new Vector3(len, 0.22f, 0.26f)), at + Vector3.Up * 0.11f));
            j.Wall.Add(new Transform3D(rot * Basis.FromScale(new Vector3(len, 0.24f, 0.2f)), at + Vector3.Up * 0.34f));
            j.Cap.Add(new Transform3D(rot * Basis.FromScale(new Vector3(len, 0.08f, 0.34f)), at + Vector3.Up * 0.46f));
            j.Dark.Add(new Transform3D(rot * Basis.FromScale(new Vector3(len, 0.03f, 0.04f)), at + Vector3.Up * 0.545f));
        }
        // stone curb round the gravel
        for (int i = 0; i < 180; i++)
        {
            float a0 = -Mathf.Pi + Mathf.Tau * i / 180, a1 = a0 + Mathf.Tau / 180;
            var q0 = SE(a0, ell.X + 0.04f, ell.Y + 0.04f); var q1 = SE(a1, ell.X + 0.04f, ell.Y + 0.04f); var t = q1 - q0;
            j.SBox.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X)) * Basis.FromScale(new Vector3(t.Length() + 0.01f, 0.045f, 0.1f)), new Vector3((q0.X + q1.X) / 2, 0.012f, (q0.Y + q1.Y) / 2)));
        }
        // the keep on your left, its stair and lanterns down to the court
        JTower(j, grp, keepC, 0.55f, 0.5f, 0.5f, 4, 0.25f, true);
        for (int i = 0; i < 4; i++)
        {
            float hgt = 0.125f * (i + 1);
            j.SBox.Add(CBox(new Vector3(-3.9f - 0.085f * i - (i == 3 ? 0.05f : 0), hgt / 2, keepC.Z), new Vector3(0.085f + (i == 3 ? 0.1f : 0), hgt, 0.36f)));
        }
        foreach (int sd in new[] { -1, 1 }) j.SBox.Add(new Transform3D(new Basis(Vector3.Forward, -0.9f) * Basis.FromScale(new Vector3(0.5f, 0.06f, 0.06f)), new Vector3(-4.04f, 0.26f, keepC.Z + sd * 0.21f)));
        JLantern(j, new Vector3(-4.02f, 0, keepC.Z + 0.46f), 0.85f, true); JLantern(j, new Vector3(-4.02f, 0, keepC.Z - 0.46f), 0.85f, true);
        DLight(keepC + new Vector3(0.8f, 1.1f, 0), Hx("#ffa860"), 0.6f, 1.6f);
        // the gate at the front-right corner, its banners and lanterns; the moat and the arched bridge beyond it
        var gq = SE(gateA, wr.X, wr.Y); var gn = new Vector2(gq.X / (wr.X * wr.X), gq.Y / (wr.Y * wr.Y)).Normalized() * 0.6f + new Vector2(MathF.Cos(gateA), MathF.Sin(gateA)) * 0.4f; gn = gn.Normalized();
        var outV = new Vector3(gn.X, 0, gn.Y); var side = outV.Cross(Vector3.Up);
        var G = new Transform3D(new Basis(outV, Vector3.Up, side), new Vector3(gq.X, 0, gq.Y));
        var gNode = new Node3D { Transform = G }; grp.AddChild(gNode);
        var gj = new JK();
        foreach (int sd in new[] { -1, 1 })
        {
            gj.Wood.Add(CBox(new Vector3(0, 0.33f, sd * 0.36f), new Vector3(0.08f, 0.66f, 0.08f)));
            gj.Wood.Add(CBox(new Vector3(-0.26f, 0.3f, sd * 0.36f), new Vector3(0.05f, 0.6f, 0.05f)));
            gj.Wood.Add(CBox(new Vector3(-0.13f, 0.08f, sd * 0.36f), new Vector3(0.3f, 0.04f, 0.04f)));
            gj.Door.Add(CBox(new Vector3(0.01f, 0.27f, sd * 0.165f), new Vector3(0.035f, 0.52f, 0.31f)));
            for (int a = 0; a < 3; a++) for (int b = 0; b < 4; b++) gj.GoldBall.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.016f), new Vector3(0.032f, 0.1f + b * 0.12f, sd * (0.06f + a * 0.1f))));
            gj.SBox.Add(CBox(new Vector3(0, 0.11f, sd * 0.56f), new Vector3(0.28f, 0.22f, 0.32f)));
        }
        gj.Wood.Add(CBox(new Vector3(0, 0.62f, 0), new Vector3(0.09f, 0.06f, 0.86f)));
        gj.Wood.Add(CBox(new Vector3(-0.13f, 0.66f, 0), new Vector3(0.36f, 0.04f, 0.8f)));
        JSkirt(gj, new Vector3(-0.12f, 0, 0), 0.36f, 0.6f, 0.67f, 0, 0.46f, 0.88f, 0.05f);
        gj.Dark.Add(CBox(new Vector3(-0.12f, 0.9f, 0), new Vector3(0.05f, 0.045f, 0.98f)));
        for (int i = 0; i < 3; i++) gj.SBox.Add(CBox(new Vector3(0.22f + i * 0.09f, 0.02f - i * 0.005f, 0), new Vector3(0.09f, 0.04f, 0.7f - i * 0.04f)));
        JCommit(gj, gNode);
        foreach (int sd in new[] { -1, 1 })
        {
            var bp = G * new Vector3(-0.45f, 0, sd * 0.62f);
            JLantern(j, bp, 0.95f, true);
            JNobori(grp, G * new Vector3(0.12f, 0, sd * 0.78f), 0.95f, Mathf.Pi / 2 + (sd < 0 ? 0.3f : -0.3f), Hx("#1c2048"), sd * 2.1f);
        }
        // more banners along the wall inside: the back and the right
        foreach (float a in new[] { -2.05f, -1.35f, -0.75f, -0.15f, 1.25f, 2.0f })
        {
            var q = SE(a, wr.X - 0.2f, wr.Y - 0.2f);
            JNobori(grp, new Vector3(q.X, 0, q.Y), 0.9f, Rf(r, 0, 6), Hx(a < 0 ? "#1c2048" : "#3a1828"), a * 3);
        }
        // lanterns round the court
        foreach (float a in new[] { -2.5f, -1.95f, -1.2f, -0.55f, 0.15f, 1.15f, 1.75f, 2.35f })
        {
            var q = SE(a, ell.X + 0.15f, ell.Y + 0.14f);
            JLantern(j, new Vector3(q.X, 0, q.Y), 0.85f, a < -0.4f || a > 1.0f, a);
        }
        // the moat round the right and the front, stone edged, and the bridge from the gate
        var moat = new List<Vector2>(); for (float a = -1.25f; a <= 2.62f; a += 0.03f) moat.Add(SE(a, wr.X + 0.62f, wr.Y + 0.62f));
        CRibbon(moat, 0.8f, LG + 0.01f, Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  if (e > 0.96) discard;
  vec2 p = wp.xz;
  float rip = w3fbm(p * 3.0 + vec2(TIME * 0.08, TIME * 0.05)) - w3fbm(p * 3.0 - vec2(TIME * 0.06, -TIME * 0.04));
  vec3 c = mix(vec3(0.05, 0.04, 0.09), vec3(0.16, 0.12, 0.24), smoothstep(0.4, 1.0, e) * 0.6 + rip * 0.4);
  float glint = smoothstep(0.82, 0.95, w3n(p * vec2(9.0, 30.0) + vec2(0.0, TIME * 0.3))) * (0.6 + 0.4 * sin(TIME * 2.0 + p.x * 3.0));
  c += vec3(1.0, 0.7, 0.4) * glint * 0.06;
  c *= mix(1.0, 0.6, smoothstep(0.7, 0.96, e));
  NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(rip * 0.08, 0.0, rip * 0.06, 0.0)).xyz);
  ALBEDO = c; ROUGHNESS = 0.22; SPECULAR = 0.6;
}"));
        foreach (float off in new[] { 0.22f, 1.03f })
            for (int i = 0; i < moat.Count - 1; i += 1)
            {
                float a0 = -1.25f + i * 0.03f; var q0 = SE(a0, wr.X + off, wr.Y + off); var q1 = SE(a0 + 0.03f, wr.X + off, wr.Y + off); var t = q1 - q0;
                if (off < 1 && AD(a0, gateA) < 0.09f) continue;
                j.SBox.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X)) * Basis.FromScale(new Vector3(t.Length() + 0.02f, 0.07f, 0.12f)), new Vector3((q0.X + q1.X) / 2, 0.0f, (q0.Y + q1.Y) / 2)));
            }
        {
            var bj = new JK(); var bn = new Node3D { Transform = G }; grp.AddChild(bn);
            float x0 = 0.18f, x1 = 1.12f;
            Vector3 Arc(float x, float zz, float up) { float t = (x - x0) / (x1 - x0); return new Vector3(x, 0.05f + 0.14f * MathF.Sin(MathF.PI * t) + up, zz); }
            for (float x = x0; x <= x1 + 0.001f; x += 0.055f)
            {
                var a = Arc(x, 0, 0); var b2 = Arc(x + 0.05f, 0, 0); float pitch = MathF.Atan2(b2.Y - a.Y, 0.05f);
                bj.Wood.Add(new Transform3D(new Basis(Vector3.Back, pitch) * Basis.FromScale(new Vector3(0.05f, 0.025f, 0.5f)), a + new Vector3(0.025f, 0, 0)));
            }
            foreach (int sd in new[] { -1, 1 })
            {
                var rail = new List<Vector3>(); for (float x = x0; x <= x1 + 0.001f; x += 0.05f) rail.Add(Arc(x, sd * 0.24f, 0.13f));
                DAdd(bn, DTube(rail, t => 0.011f, 6), W3M(Hx("#3a2018"), 0.7f));
                for (float x = x0; x <= x1 + 0.001f; x += 0.24f) { var pp = Arc(x, sd * 0.24f, 0); bj.Wood.Add(CBox(pp + Vector3.Up * 0.075f, new Vector3(0.025f, 0.15f, 0.025f))); }
                foreach (float x in new[] { x0, x1 }) { var pp = Arc(x, sd * 0.24f, 0.16f); bj.GoldBall.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.035f), pp)); }
                for (float x = x0 + 0.3f; x < x1 - 0.2f; x += 0.5f) { var pp = Arc(x, sd * 0.24f, 0); bj.Wood.Add(CBox(new Vector3(pp.X, pp.Y / 2 - 0.05f, sd * 0.2f), new Vector3(0.04f, pp.Y + 0.1f, 0.04f))); }
            }
            JCommit(bj, bn);
            foreach (int sd in new[] { -1, 1 }) JLantern(j, G * new Vector3(x1 + 0.2f, 0, sd * 0.34f), 0.7f, sd > 0);
        }
        // gnarled black trees with gold lichen; crows in them
        var perch = new List<Vector3>();
        JGnarl(nk, new Vector3(-5.75f, 0, 2.35f), 2.1f, r, new Vector3(0.45f, 0, -0.15f), perch);
        int p1 = perch.Count;
        JGnarl(nk, new Vector3(5.25f, 0, -2.4f), 1.5f, r, new Vector3(-0.3f, 0, 0.2f), perch);
        int p2 = perch.Count;
        JGnarl(nk, new Vector3(-5.5f, 0, -3.05f), 1.6f, r, new Vector3(0.35f, 0, 0.2f), perch);
        JGnarl(nk, new Vector3(-1.2f, 0, -3.95f), 1.2f, r, new Vector3(0, 0, 0.2f), perch);
        var raven = Hx("#141218");
        void Crow(Vector3 at, float yaw, float s = 0.55f) { var n = new Node3D { Position = at + Vector3.Up * 0.085f * s, RotationDegrees = new Vector3(0, yaw, 0) }; grp.AddChild(n); XBird(n, raven, s, false, r); }
        foreach (int pi in new[] { 1, 4, 7, 10, 13 }) if (pi < p1) Crow(perch[pi], Rf(r, -180, 180));
        foreach (int pi in new[] { 2, 6 }) if (p1 + pi < p2) Crow(perch[p1 + pi], Rf(r, -180, 180));
        foreach (int pi in new[] { 3, 9 }) if (p2 + pi < perch.Count) Crow(perch[p2 + pi], Rf(r, -180, 180));
        foreach (float a in new[] { -1.75f, -0.4f, 1.55f }) { var q = SE(a, wr.X, wr.Y); Crow(new Vector3(q.X, 0.56f, q.Y), Rf(r, -180, 180)); }
        Crow(G * new Vector3(-0.12f, 0.93f, 0.3f), Rf(r, -180, 180));
        XBirds(grp, new Vector3(-3.7f, 1.9f, -1.1f), 3, 0.85f, raven, r, 0.6f);
        XBirds(grp, new Vector3(1.8f, 1.8f, -2.7f), 3, 0.8f, raven, r, 0.58f);
        // pines just outside the wall
        foreach (var (x, z, h) in new[] { (-4.6f, -3.75f, 1.1f), (4.5f, -3.6f, 1.0f), (-1.6f, -4.1f, 1.1f), (1.4f, -4.15f, 1.0f), (5.6f, -1.3f, 1.2f), (5.9f, 1.4f, 1.0f), (-5.9f, 0.6f, 1.3f), (-6.2f, -2.6f, 1.4f), (-4.6f, 4.5f, 0.9f), (5.3f, 3.6f, 0.9f) })
            if (SEd(x, z, wr.X, wr.Y) > 1.08f) JPine(nk, new Vector3(x, 0, z), h, r);
        // rocks, tufts at the wall foot; rock outcrops at the moat's ends and beyond
        NEdge(nk, ell * 1.03f, r, 120, 0.55f, 0.45f, 0, 0, 0.12f);
        foreach (var e in new[] { SE(-1.25f, wr.X + 0.62f, wr.Y + 0.62f), SE(2.62f, wr.X + 0.62f, wr.Y + 0.62f) })
            for (int i = 0; i < 9; i++) { float sz = Rf(r, 0.08f, 0.24f); nk.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.3f, sz * 0.8f, sz)), new Vector3(e.X + Rf(r, -0.6f, 0.6f), sz * 0.15f, e.Y + Rf(r, -0.5f, 0.5f)))); }
        for (int i = 0; i < 70; i++)
        {
            float x = Rf(r, -9.5f, 9.5f), z = Rf(r, -8.5f, 7.5f);
            if (SEd(x, z, wr.X + 1.15f, wr.Y + 1.15f) < 1) continue;
            float sz = Rf(r, 0.15f, 0.55f); nk.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.4f, sz * Rf(r, 0.5f, 1.1f), sz)), new Vector3(x, sz * 0.1f, z)));
        }
        JCommit(j, grp, true);
        NCommit(nk, grp, "#1a2c24", "#22362a", bark: "#1c171c", rock: "#3e3a46", moss: "#463a20", grassRoot: "#1a1c18", grassTip: "#4a5038", wind: 0.6f);
        // the mist: low and drifting beyond the wall, a thinner higher layer further out; the court stays clear
        foreach (var (y, alpha, cover, inner) in new[] { (LG + 0.12f, 0.62f, 0.34f, 1.08f), (LG + 0.55f, 0.4f, 0.46f, 1.4f), (LG + 1.3f, 0.3f, 0.52f, 1.75f) })
            DSurface(y, "render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;", @"
uniform vec3 col : source_color;
uniform float alpha = 0.5;
uniform float cover = 0.4;
uniform float inner = 1.1;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.32;
  float n = w3fbm(p + vec2(TIME * 0.045, TIME * 0.018)) * 0.6 + w3fbm(p * 2.3 - vec2(TIME * 0.035, -TIME * 0.025)) * 0.4;
  vec2 q = abs(wp.xz / vec2(4.95, 3.7)); float sd = pow(pow(q.x, 4.0) + pow(q.y, 4.0), 0.25);
  float mask = smoothstep(inner, inner + 0.3, sd + (n - 0.5) * 0.25);
  ALBEDO = col * (0.75 + 0.45 * n); ALPHA = smoothstep(cover, cover + 0.35, n) * alpha * mask;
}", 0, ("col", Hx("#6a52a0")), ("alpha", alpha), ("cover", cover), ("inner", inner));
        NLeafFall(Hx("#2a2026"), 26, LG + 0.4f, LG + 2.0f, new Vector2(6.5f, 4.5f), 0.04f, new Vector3(0.4f, 0f, 0.15f), -0.2f);
        CLand(27, "#4a4654", 36, "#6e6a7c", ell, 36, "#605c6c", true, 0, Hx("#2c3426"));
    }

    /// Commits a JK batch under `parent`.
    void JCommit(JK j, Node3D parent, bool meshes = false)
    {
        var stoneM = Shade(JStoneShader, ("base", Hx("#5a5664")));
        var carved = Shade(JStoneShader, ("base", Hx("#5e5a66")), ("block", 0f));
        if (meshes && j.Stone.Commit() is { } sm && sm.GetSurfaceCount() > 0) DAdd(parent, sm, stoneM);
        if (meshes && j.Keep.Commit() is { } km && km.GetSurfaceCount() > 0) DAdd(parent, km, Shade(JKeepShader, ("plas", Hx("#6e6a7c")), ("plas_from", 0.62f), ("lit_amt", 0.55f)));
        if (meshes && j.TownN > 0 && j.Town.Commit() is { } tm && tm.GetSurfaceCount() > 0) DAdd(parent, tm, Shade(JKeepShader, ("plas", Hx("#7a7488")), ("plas_from", 0.34f), ("lit_amt", 0.4f), ("bay", 0.22f)));
        if (meshes && j.Gable.Commit() is { } gm && gm.GetSurfaceCount() > 0) DAdd(parent, gm, Shade(JGableShader));
        var tile = Shade(JTileShader, ("tile", Hx("#22222e")));
        if (j.Roof.GetSurfaceCount() > 0) DAdd(parent, j.Roof, tile);
        if (j.Ridge.BarkN > 0) DAdd(parent, j.Ridge.Bark.Commit(), W3M(Hx("#2a2a34"), 0.45f));
        var box = new BoxMesh();
        if (j.SBox.Count > 0) W3Many(parent, box, stoneM, j.SBox);
        if (j.SCyl6.Count > 0) W3Many(parent, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, carved, j.SCyl6);
        if (j.SRoof6.Count > 0) W3Many(parent, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, carved, j.SRoof6);
        if (j.Glow.Count > 0) W3Many(parent, box, W3M(Hx("#ffcc88"), 0.6f, 0, Hx("#ffa850"), 2.2f), j.Glow, false);
        if (j.Wood.Count > 0) W3Many(parent, box, W3M(Hx("#2a1c18"), 0.75f), j.Wood);
        if (j.Door.Count > 0) W3Many(parent, box, Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec3 c = vec3(0.14, 0.09, 0.08) * (0.8 + 0.3 * w3n(vec2(lp.z * 40.0, lp.y * 3.0))); c *= 0.85 + 0.15 * step(0.5, fract(lp.z * 7.0)); c = mix(c, vec3(0.06, 0.05, 0.05), step(abs(fract(lp.y * 3.0) - 0.5), 0.05)); ALBEDO = c; ROUGHNESS = 0.75; }"), j.Door);
        if (j.GoldBall.Count > 0) W3Many(parent, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, W3M(Hx("#d0a040"), 0.3f, 0.85f, Hx("#7a5010"), 0.3f), j.GoldBall, false);
        if (j.Wall.Count > 0) W3Many(parent, box, Shade(JPlasterShader, ("foot", CG + 0.22f)), j.Wall);
        if (j.Cap.Count > 0) W3Many(parent, JCapMesh(), Shade(JTileShader, ("tile", Hx("#22222e")), ("vscale", 0.19f), ("gold", 0f)), j.Cap);
        if (j.Dark.Count > 0) W3Many(parent, box, W3M(Hx("#24242e"), 0.5f), j.Dark);
    }

    static ArrayMesh? jCap;
    /// A unit wall cap: two tiled slopes from eaves at z = ±0.5 up to a ridge at y = 1, along X (UV.y 0 at the eave).
    static ArrayMesh JCapMesh()
    {
        if (jCap != null) return jCap;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int sd in new[] { -1, 1 })
            JQuad(st, new(-0.5f, 0, sd * 0.5f), new(0.5f, 0, sd * 0.5f), new(0.5f, 1, 0), new(-0.5f, 1, 0), new(0, 0), new(1, 0), new(1, 1), new(0, 1), Vector2.Zero, new Vector3(0, 1, sd));
        foreach (int sx in new[] { -1, 1 })
        {
            var n = new Vector3(sx, 0, 0);
            st.SetNormal(n); st.SetUV(Vector2.Zero); st.SetUV2(Vector2.Zero); st.AddVertex(new(sx * 0.5f, 0, -0.5f));
            st.SetNormal(n); st.SetUV(Vector2.Zero); st.SetUV2(Vector2.Zero); st.AddVertex(sx > 0 ? new(sx * 0.5f, 1, 0) : new(sx * 0.5f, 0, 0.5f));
            st.SetNormal(n); st.SetUV(Vector2.Zero); st.SetUV2(Vector2.Zero); st.AddVertex(sx > 0 ? new(sx * 0.5f, 0, 0.5f) : new(sx * 0.5f, 1, 0));
        }
        return jCap = st.Commit();
    }

    // ---------------------------------------------------------------- Realm of Light

    /// Ivory masonry for round towers and drums (local cylinder coords): blocks, gold bands each storey, lancet windows
    /// of blue glass in gold frames, and (mouth_y > 0) the great arched opening the waterfall pours from.
    const string RIvoryShader = "shader_type spatial;\n" + W3Noise + @"
uniform float rad = 0.78;
uniform float hgt = 3.4;
uniform float band = 0.5;
uniform float win_every = 0.34;
uniform float mouth_ang = 0.0;
uniform float mouth_y = -1.0;
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float ang = atan(lp.z, lp.x); float s = ang * rad; float y = lp.y + hgt * 0.5;
  float row = floor(y / 0.085); vec2 q = vec2(s / 0.14 + w3h(vec2(row, 1.0)) * 3.0, y / 0.085); vec2 cell = floor(q); vec2 f = fract(q);
  float j = smoothstep(0.0, 0.06, min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y)));
  vec3 c = vec3(0.93, 0.89, 0.8) * (0.9 + 0.1 * w3h(cell)) * (0.9 + 0.12 * w3fbm(vec2(s, y) * 6.0)) * mix(0.82, 1.0, j);
  float yb = mod(y, band);
  float gold = step(yb, 0.03) + step(abs(yb - 0.05), 0.006);
  float wn = floor(s / win_every); float wx = (fract(s / win_every) - 0.5) * win_every;
  float hw = 0.045, hh = band * 0.2;
  vec2 wq = vec2(wx, yb - band * 0.5);
  float inside = clamp(step(abs(wq.x), hw) * step(abs(wq.y), hh) + step(length(vec2(wq.x, wq.y - hh)), hw), 0.0, 1.0);
  float frame = clamp(step(abs(wq.x), hw + 0.014) * step(abs(wq.y), hh + 0.014) + step(length(vec2(wq.x, wq.y - hh)), hw + 0.014), 0.0, 1.0) * (1.0 - inside);
  if (y > band * 0.9) {
    c = mix(c, vec3(0.86, 0.66, 0.3), frame);
    vec3 glass = vec3(0.16, 0.28, 0.46) * (0.7 + 0.5 * w3n(vec2(wn, row))) + vec3(0.25) * smoothstep(0.012, 0.0, abs(wq.x + wq.y * 0.4 - 0.01));
    c = mix(c, glass, inside);
  } else { frame = 0.0; inside = 0.0; }
  if (mouth_y > 0.0) {
    float da = abs(atan(sin(ang - mouth_ang), cos(ang - mouth_ang))) * rad;
    vec2 m = vec2(da, y - mouth_y);
    float arch = clamp(step(m.x, 0.16) * step(-0.2, m.y) * step(m.y, 0.12) + step(length(vec2(m.x, m.y - 0.12)), 0.16), 0.0, 1.0);
    float arm = clamp(step(m.x, 0.21) * step(-0.24, m.y) * step(m.y, 0.12) + step(length(vec2(m.x, m.y - 0.12)), 0.21), 0.0, 1.0);
    c = mix(c, vec3(0.86, 0.66, 0.3), arm * (1.0 - arch));
    c = mix(c, vec3(0.08, 0.12, 0.16), arch);
    gold *= 1.0 - arm; frame = max(frame, arm * (1.0 - arch));
  }
  gold = clamp(gold, 0.0, 1.0);
  c = mix(c, vec3(0.88, 0.68, 0.3) * (0.85 + 0.3 * w3n(vec2(s, y) * 80.0)), gold);
  float met = clamp(gold + frame, 0.0, 1.0);
  ALBEDO = c; ROUGHNESS = mix(0.55, 0.25, met); METALLIC = met * 0.6; SPECULAR = 0.5;
}";

    /// Clear bright water: shallow teal, caustic lines, sparkles; flowing along UV.y on ribbons, drifting on planes.
    const string RWaterShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 deep : source_color = vec3(0.1, 0.45, 0.55);
uniform vec3 shallow : source_color = vec3(0.5, 0.86, 0.88);
uniform bool ribbon = false;
uniform float flow = 0.3;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz;
  vec2 fl = ribbon ? vec2(UV.x * 0.3, UV.y - TIME * flow) : p + vec2(TIME * 0.03, TIME * 0.02);
  float n1 = w3fbm(fl * 3.0), n2 = w3fbm(fl * 3.0 + vec2(4.0, TIME * 0.12));
  float caus = pow(1.0 - abs(sin((n1 + n2) * 16.0)), 10.0);
  vec3 c = mix(deep, shallow, 0.5 + (n1 - 0.5) * 1.2) + vec3(0.6, 0.95, 0.95) * caus * 0.35;
  float e = ribbon ? abs(UV.x - 0.5) * 2.0 : 0.0;
  c = mix(c, shallow * 1.1, smoothstep(0.7, 1.0, e) * 0.5);
  c += vec3(1.0) * step(0.986, w3n(p * 70.0 + TIME * 0.6)) * 0.6;
  NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4((n1 - 0.5) * 0.15, 0.0, (n2 - 0.5) * 0.15, 0.0)).xyz);
  ALBEDO = c; ROUGHNESS = 0.08; SPECULAR = 0.7; EMISSION = c * 0.08;
}";

    /// Falling water: streaks racing down, white where it churns, frayed edges.
    const string RFallShader = "shader_type spatial;\nrender_mode cull_disabled, depth_draw_never;\n" + W3Noise + @"
void fragment() {
  float st = w3fbm(vec2(UV.x * 10.0, UV.y * 5.0 - TIME * 3.5));
  float st2 = w3n(vec2(UV.x * 30.0, UV.y * 14.0 - TIME * 6.0));
  float e = abs(UV.x - 0.5) * 2.0;
  vec3 c = mix(vec3(0.55, 0.82, 0.9), vec3(0.97, 1.0, 1.0), smoothstep(0.35, 0.75, st * 0.7 + st2 * 0.4) + UV.y * 0.3);
  float a = (0.65 + 0.35 * st) * smoothstep(1.0, 0.7, e + (st2 - 0.5) * 0.3) * smoothstep(0.0, 0.04, UV.y);
  ALBEDO = c; ALPHA = clamp(a, 0.0, 1.0); EMISSION = c * 0.25; ROUGHNESS = 0.1;
}";

    /// A glazed blue dome: scale tiles, gold ribs, a gold band at its foot.
    const string RDomeShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 blue : source_color = vec3(0.18, 0.36, 0.7);
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float ang = atan(lp.z, lp.x); float el = asin(clamp(lp.y / max(length(lp), 0.001), 0.0, 1.0));
  vec2 tq = vec2(ang * 7.0, el * 9.0); vec2 f = fract(tq); vec2 id = floor(tq);
  vec3 c = blue * (0.72 + 0.32 * w3h(id)) * (0.75 + 0.35 * (1.0 - length(f - vec2(0.5, 0.0))));
  float fr = fract(ang / 6.2832 * 12.0);
  float g = step(min(fr, 1.0 - fr), 0.035 + el * 0.04) + step(el, 0.07);
  g = clamp(g, 0.0, 1.0);
  c = mix(c, vec3(0.88, 0.68, 0.3), g);
  ALBEDO = c; ROUGHNESS = mix(0.18, 0.3, g); METALLIC = g * 0.7; SPECULAR = 0.7;
}";

    /// A hanging banner: deep blue with a gold eight-pointed star and gold fringe, swaying from its top.
    void RBanner(Node3D grp, Vector3 top, float yaw, float w, float h, float seed)
    {
        var m = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float seed = 0.0;
void vertex() { VERTEX.z += sin(TIME * 1.6 + seed + UV.y * 3.0) * 0.025 * UV.y * UV.y; }
void fragment() {
  vec3 c = vec3(0.12, 0.2, 0.5) * (0.8 + 0.3 * w3fbm(UV * vec2(5.0, 12.0) + seed));
  vec2 q = (UV - vec2(0.5, 0.42)) * vec2(1.0, 2.4);
  float a = atan(q.y, q.x); float r = length(q);
  float star = step(r, 0.12 + 0.16 * pow(abs(cos(a * 4.0)), 6.0)) + step(abs(r - 0.33), 0.02);
  float g = clamp(star, 0.0, 1.0) + step(UV.x, 0.06) + step(0.94, UV.x) + step(0.92, UV.y) * step(0.5, fract(UV.x * 10.0));
  c = mix(c, vec3(0.86, 0.66, 0.3), clamp(g, 0.0, 1.0));
  if (UV.y > 0.96) discard;
  ALBEDO = c; ROUGHNESS = 0.8; METALLIC = clamp(g, 0.0, 1.0) * 0.4; BACKLIGHT = vec3(0.2);
}", ("seed", seed));
        var piv = new Node3D { Position = top, Rotation = new Vector3(0, yaw, 0) }; grp.AddChild(piv);
        piv.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(w, h), SubdivideWidth = 2, SubdivideDepth = 10, Orientation = PlaneMesh.OrientationEnum.Z }, MaterialOverride = m, Position = new Vector3(0, -h / 2, 0) });
    }

    /// A round ivory tower: plinth, masonry body with gold bands and windows, a balcony with balusters at each band,
    /// planters of white flowers on the court side, a cornice and a dome (blue glaze or gold) on top.
    void RTower(CCity k, LX x, NK nk, Node3D grp, Vector3 c, float R, float H, float band, float mouthAng, float mouthY, bool blueDome, float faceAng, Random r)
    {
        var body = new CylinderMesh { TopRadius = R * 0.97f, BottomRadius = R, Height = H, RadialSegments = 48, Rings = 8 };
        DAdd(grp, body, Shade(RIvoryShader, ("rad", R), ("hgt", H), ("band", band), ("win_every", MathF.Max(0.22f, R * 0.42f)), ("mouth_ang", mouthAng), ("mouth_y", mouthY))).Position = c + Vector3.Up * H / 2;
        k.TrimCyl.Add(CBox(c + Vector3.Up * 0.05f, new(2 * R + 0.3f, 0.1f, 2 * R + 0.3f)));
        k.TrimCyl.Add(CBox(c + Vector3.Up * 0.13f, new(2 * R + 0.16f, 0.07f, 2 * R + 0.16f)));
        for (float y = band; y < H - 0.1f; y += band)
        {
            float lr = R + 0.1f;
            k.TrimCyl.Add(CBox(c + Vector3.Up * (y + 0.01f), new(2 * lr, 0.035f, 2 * lr)));
            x.GoldCyl.Add(CBox(c + Vector3.Up * (y - 0.012f), new(2 * lr + 0.01f, 0.012f, 2 * lr + 0.01f)));
            int nb = (int)(Mathf.Tau * lr / 0.045f);
            for (int i = 0; i < nb; i++)
            {
                float a = i * Mathf.Tau / nb;
                if (mouthY > 0 && MathF.Abs(y - mouthY) < band * 0.6f && AD(a, mouthAng) < 0.3f) continue;
                var p = c + new Vector3(MathF.Cos(a) * (lr - 0.03f), y + 0.08f, MathF.Sin(a) * (lr - 0.03f));
                k.TrimCyl.Add(CBox(p, new(0.016f, 0.1f, 0.016f)));
                if (i % 2 == 0) k.Trim.Add(new Transform3D(new Basis(Vector3.Up, -a) * Basis.FromScale(new Vector3(0.02f, 0.02f, Mathf.Tau * lr / nb * 2.1f)), p + Vector3.Up * 0.055f));
            }
            foreach (float da in new[] { -0.7f, 0.7f })
            {
                float a = faceAng + da + Rf(r, -0.15f, 0.15f);
                if (mouthY > 0 && MathF.Abs(y - mouthY) < band && AD(a, mouthAng) < 0.5f) continue;
                var p = c + new Vector3(MathF.Cos(a) * (R + 0.05f), y + 0.03f, MathF.Sin(a) * (R + 0.05f));
                RPlanter(k, x, nk, p, 0.5f, r);
            }
        }
        k.TrimCyl.Add(CBox(c + Vector3.Up * (H + 0.04f), new(2 * R + 0.12f, 0.08f, 2 * R + 0.12f)));
        x.GoldCyl.Add(CBox(c + Vector3.Up * (H + 0.09f), new(2 * R + 0.14f, 0.02f, 2 * R + 0.14f)));
        var dt = new Transform3D(Basis.FromScale(new Vector3(R * 0.92f, R * 0.85f, R * 0.92f)), c + Vector3.Up * (H + 0.1f));
        if (blueDome) DAdd(grp, new SphereMesh { Radius = 1, Height = 1, IsHemisphere = true, RadialSegments = 32, Rings = 12 }, Shade(RDomeShader)).Transform = dt;
        else x.GoldDome.Add(dt);
        x.GoldCone.Add(CBox(c + Vector3.Up * (H + 0.1f + R * 0.85f + 0.08f), new(0.06f, 0.18f, 0.06f)));
        x.GoldBall.Add(CBox(c + Vector3.Up * (H + 0.1f + R * 0.85f + 0.19f), Vector3.One * 0.045f));
    }

    /// A stone planter brimming with leaves and white flowers, gold-rimmed.
    static void RPlanter(CCity k, LX x, NK nk, Vector3 p, float s, Random r)
    {
        k.Trim.Add(CBox(p + Vector3.Up * 0.07f * s, new Vector3(0.22f, 0.14f, 0.22f) * s));
        x.Gold.Add(CBox(p + Vector3.Up * 0.14f * s, new Vector3(0.235f, 0.015f, 0.235f) * s));
        NClumps(nk, p + Vector3.Up * 0.2f * s, 0.11f * s, 6, r);
        for (int i = 0; i < 9; i++) nk.Flower[0].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.025f, 0.04f) * s * 1.6f), p + new Vector3(Rf(r, -0.12f, 0.12f) * s, Rf(r, 0.22f, 0.3f) * s, Rf(r, -0.12f, 0.12f) * s)));
    }

    /// A cypress: a short trunk under a tall, narrow flame of dark foliage.
    static void RCypress(NK nk, Vector3 p, float h, Random r)
    {
        NTube(nk, new List<Vector3> { p, p + Vector3.Up * h * 0.5f, p + Vector3.Up * h * 0.95f }, t => h * 0.025f * (1 - t) + 0.005f, 6);
        for (float t = 0.08f; t < 1; t += 0.07f)
        {
            float rr = h * 0.1f * MathF.Pow(MathF.Sin(MathF.PI * (0.12f + 0.88f * t)), 0.7f) * (1 - t * 0.3f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + t * 9f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * rr * 0.45f;
                (i % 2 == 0 ? nk.Leaf : nk.Leaf2).Add(NBall(p + Vector3.Up * h * (0.12f + t * 0.85f) + o, rr * 0.75f, rr * 1.1f, rr * 0.75f, Rf(r, 0, 6)));
            }
        }
    }

    /// The Lightsworn's shining city (refs: New folder/realm_of_light 1-3): the table on a court of polished white
    /// marble inlaid with gold; on your left a great round ivory tower, a waterfall pouring from an arch high on its
    /// side into a basin at its foot; the water runs off in a gold-edged channel round the court, under a little
    /// bridge on the right, past a reflecting pool with jets in front; a curved colonnade hung with blue star banners
    /// closes the far side; domed pavilions, a slim belltower, cypresses and white flowers round about; shafts of
    /// morning light, doves wheeling, motes of gold drifting.
    void CRealmOfLight(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var k = new CCity { R = r, TrimColor = "#ece4d4" }; var x = new LX(); var nk = new NK();
        var ell = new Vector2(4.35f, 3.15f);
        // the great tower on your left, its waterfall and basin
        var T = new Vector3(-5.35f, 0, -1.55f); var B = new Vector3(-4.42f, 0, -0.72f);
        var dir = new Vector3(B.X - T.X, 0, B.Z - T.Z).Normalized(); float mAng = MathF.Atan2(dir.Z, dir.X);
        float R = 0.78f, mouthY = 2.25f;
        RTower(k, x, nk, grp, T, R, 3.5f, 0.5f, mAng, mouthY, false, mAng, r);
        var M = T + dir * (R + 0.02f) + Vector3.Up * (mouthY - 0.15f); var sd = dir.Cross(Vector3.Up);
        float drop = M.Y - 0.15f, reach = new Vector2(B.X - M.X, B.Z - M.Z).Length();
        var fall = XSheet((u, v) => M + sd * (u - 0.5f) * (0.28f + 0.14f * v) + dir * (0.06f + reach * MathF.Sqrt(v)) - Vector3.Up * drop * v, 8, 24);
        DAdd(grp, fall, Shade(RFallShader), false);
        k.TrimCyl.Add(CBox(B + Vector3.Up * 0.075f, new(0.88f, 0.15f, 0.88f)));
        x.GoldCyl.Add(CBox(B + Vector3.Up * 0.152f, new(0.9f, 0.012f, 0.9f)));
        DAdd(grp, new CylinderMesh { TopRadius = 0.39f, BottomRadius = 0.39f, Height = 0.01f, RadialSegments = 32 }, Shade(RWaterShader), false).Position = B + Vector3.Up * 0.155f;
        W3Particles(2, new Color(1, 1, 1, 0.55f), 70, 1.0f, 0.7f, 0.035f, LG + 0.15f, LG + 0.45f, 0, Vector3.Up, new Vector2(B.X, B.Z), new Vector2(0.14f, 0.14f));
        // the channel round the court: gold-edged marble kerbs, a slab bridge in front, an arched bridge on the right
        var ch = new Vector2(ell.X + 0.33f, ell.Y + 0.3f);
        var pts = new List<Vector2>(); for (float a = -1.0f; a <= 3.38f; a += 0.025f) pts.Add(SE(a, ch.X, ch.Y));
        CRibbon(pts, 0.3f, LG + 0.012f, Shade(RWaterShader, ("ribbon", true), ("flow", 0.35f)));
        foreach (float off in new[] { -0.19f, 0.19f })
            for (float a = -1.0f; a < 3.38f; a += 0.025f)
            {
                var q0 = SE(a, ch.X + off, ch.Y + off); var q1 = SE(a + 0.025f, ch.X + off, ch.Y + off); var t = q1 - q0; float yaw = MathF.Atan2(-t.Y, t.X); var mm = (q0 + q1) / 2;
                k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(t.Length() + 0.01f, 0.06f, 0.08f)), new(mm.X, 0.03f, mm.Y)));
                if (off < 0) x.Gold.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(t.Length() + 0.01f, 0.01f, 0.02f)), new(mm.X, 0.064f, mm.Y)));
            }
        var fq = SE(Mathf.Pi / 2, ch.X, ch.Y);
        k.Trim.Add(CBox(new Vector3(0, 0.035f, fq.Y), new Vector3(0.8f, 0.05f, 0.5f)));
        foreach (int s in new[] { -1, 1 }) x.Gold.Add(CBox(new Vector3(s * 0.4f, 0.065f, fq.Y), new Vector3(0.02f, 0.012f, 0.5f)));
        {
            float ba = 0.25f; var bq = SE(ba, ch.X, ch.Y); var bn = new Vector2(bq.X / (ch.X * ch.X), bq.Y / (ch.Y * ch.Y)).Normalized();
            var o3 = new Vector3(bn.X, 0, bn.Y); var s3 = o3.Cross(Vector3.Up);
            for (float u = -0.36f; u <= 0.36f; u += 0.04f)
            {
                float hY = 0.03f + 0.1f * MathF.Cos(u / 0.36f * MathF.PI / 2);
                k.Trim.Add(new Transform3D(new Basis(o3, Vector3.Up, s3) * Basis.FromScale(new Vector3(0.05f, 0.04f, 0.34f)), new Vector3(bq.X, hY, bq.Y) + o3 * u));
                if (MathF.Abs(u) > 0.3f || MathF.Abs(u) < 0.03f) foreach (int s in new[] { -1, 1 }) { var pp = new Vector3(bq.X, hY, bq.Y) + o3 * u + s3 * s * 0.16f; k.Trim.Add(CBox(pp + Vector3.Up * 0.06f, new(0.04f, 0.12f, 0.04f))); x.GoldBall.Add(CBox(pp + Vector3.Up * 0.14f, Vector3.One * 0.04f)); }
                else foreach (int s in new[] { -1, 1 }) k.TrimCyl.Add(CBox(new Vector3(bq.X, hY, bq.Y) + o3 * u + s3 * s * 0.16f + Vector3.Up * 0.05f, new(0.015f, 0.09f, 0.015f)));
            }
        }
        // the reflecting pool in front, three jets
        foreach (var (cx, cz, sx, sz) in new[] { (0f, 3.95f, 3.5f, 0.07f), (0f, 4.75f, 3.5f, 0.07f), (-1.72f, 4.35f, 0.07f, 0.87f), (1.72f, 4.35f, 0.07f, 0.87f) })
            k.Trim.Add(CBox(new Vector3(cx, 0.04f, cz), new Vector3(sx, 0.08f, sz)));
        Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(3.4f, 0.75f) }, MaterialOverride = Shade(RWaterShader), Position = new Vector3(0, LG + 0.05f, 4.35f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        foreach (float jx in new[] { -1.1f, 0f, 1.1f })
        {
            x.GoldCone.Add(CBox(new Vector3(jx, 0.09f, 4.35f), new(0.05f, 0.08f, 0.05f)));
            W3Particles(2, new Color(1, 1, 1, 0.5f), 30, 0.8f, 0.6f, 0.025f, LG + 0.12f, LG + 0.4f, 0, Vector3.Up, new Vector2(jx, 4.35f), new Vector2(0.04f, 0.04f));
        }
        // the balustrade at the court's edge, gold finials, open at the steps, the basin and the bridges
        var bp = SE(0.25f, ell.X + 0.1f, ell.Y + 0.1f);
        LBalustrade(k, ell + new Vector2(0.1f, 0.1f), q => q.Y < -2.25f || (MathF.Abs(q.X) < 0.45f && q.Y > 0) || (q - new Vector2(B.X, B.Z)).Length() < 0.62f || (q - bp).Length() < 0.25f, 0.13f, 0.55f, p => x.GoldBall.Add(CBox(p + Vector3.Up * 0.03f, Vector3.One * 0.045f)));
        // the colonnade closing the far side: stylobate, Ionic columns, entablature with a gold band, star banners
        var cr = new Vector2(ell.X + 0.55f, ell.Y + 0.5f);
        var cols = new List<Vector3>();
        { float acc = 0; var prev = SE(-2.7f, cr.X, cr.Y); cols.Add(new(prev.X, 0, prev.Y)); for (float a = -2.7f; a <= -0.44f; a += 0.004f) { var q = SE(a, cr.X, cr.Y); acc += (q - prev).Length(); prev = q; if (acc >= 0.42f) { acc = 0; cols.Add(new(q.X, 0, q.Y)); } } }
        float colH = 0.62f, top = 0.08f + 0.13f + colH + 0.135f;
        for (int i = 0; i < cols.Count; i++)
        {
            CColumn(k, cols[i] + Vector3.Up * 0.08f, colH, 0.045f, false);
            if (i == cols.Count - 1) break;
            var a = cols[i]; var b = cols[i + 1]; var d = b - a; float yaw = MathF.Atan2(-d.Z, d.X); var mid = (a + b) / 2;
            var rot = new Basis(Vector3.Up, yaw);
            k.Trim.Add(new Transform3D(rot * Basis.FromScale(new Vector3(d.Length() + 0.18f, 0.08f, 0.42f)), mid + Vector3.Up * 0.04f));
            k.Trim.Add(new Transform3D(rot * Basis.FromScale(new Vector3(d.Length() + 0.02f, 0.1f, 0.16f)), mid + Vector3.Up * (top + 0.05f)));
            k.Trim.Add(new Transform3D(rot * Basis.FromScale(new Vector3(d.Length() + 0.04f, 0.04f, 0.2f)), mid + Vector3.Up * (top + 0.12f)));
            x.Gold.Add(new Transform3D(rot * Basis.FromScale(new Vector3(d.Length() + 0.02f, 0.018f, 0.165f)), mid + Vector3.Up * (top + 0.07f)));
            if (i % 2 == 1) RBanner(grp, mid + Vector3.Up * (top - 0.02f), -yaw, 0.15f, 0.42f, i * 1.7f);
            else RPlanter(k, x, nk, mid + Vector3.Up * 0.08f, 0.55f, r);
        }
        for (int i = 0; i < cols.Count; i += 2) { var q = cols[i]; var o = new Vector3(q.X, 0, q.Z).Normalized(); RCypress(nk, q + o * 0.45f, Rf(r, 1.0f, 1.4f), r); }
        // pavilions with blue domes at the front corners, a belltower on the right, cypresses and planters round about
        foreach (var pc in new[] { new Vector3(-5.25f, 0, 2.75f), new Vector3(5.2f, 0, 2.8f) })
            RTower(k, x, nk, grp, pc, 0.45f, 0.62f, 0.31f, 0, -1, true, pc.X < 0 ? 0 : Mathf.Pi, r);
        RTower(k, x, nk, grp, new Vector3(5.5f, 0, -1.5f), 0.3f, 2.3f, 0.46f, 0, -1, true, Mathf.Pi, r);
        foreach (var (cx, cz, h) in new[] { (-5.05f, 0.45f, 1.2f), (-5.3f, 1.45f, 1.05f), (5.2f, 0.4f, 1.1f), (5.35f, -2.7f, 1.2f), (-4.1f, -3.9f, 1.3f), (3.9f, -3.85f, 1.2f), (-3.0f, 4.1f, 0.7f), (3.0f, 4.1f, 0.7f) })
            RCypress(nk, new Vector3(cx, 0, cz), h, r);
        foreach (var (cx, cz) in new[] { (-4.85f, 0.95f), (-4.9f, 1.95f), (5.0f, 1.5f), (5.05f, -0.5f), (-2.2f, 4.05f), (2.2f, 4.05f), (-4.8f, -2.75f) })
            RPlanter(k, x, nk, new Vector3(cx, 0, cz), 0.85f, r);
        // flower beds in front, flowering shrubs along the channel's outer kerb
        foreach (float bx in new[] { -2.9f, 2.9f })
        {
            for (float u = -0.7f; u <= 0.7f; u += 0.07f) foreach (float vz in new[] { 4.0f, 4.7f }) nk.Leaf2.Add(NBall(new Vector3(bx + u, 0.04f, vz), 0.045f, 0.04f, 0.045f));
            for (float v = 4.0f; v <= 4.7f; v += 0.07f) foreach (float ux in new[] { -0.7f, 0.7f }) nk.Leaf2.Add(NBall(new Vector3(bx + ux, 0.04f, v), 0.045f, 0.04f, 0.045f));
            for (int i = 0; i < 70; i++) { var fp = new Vector3(bx + Rf(r, -0.62f, 0.62f), 0, Rf(r, 4.07f, 4.63f)); nk.Leaf.Add(NBall(fp + Vector3.Up * 0.03f, 0.05f, 0.03f, 0.05f)); nk.Flower[i % 3 == 0 ? 1 : 0].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.03f, 0.045f)), fp + Vector3.Up * Rf(r, 0.06f, 0.09f))); }
        }
        for (float a = -1.0f; a < 3.38f; a += 0.07f)
        {
            var q = SE(a, ch.X + 0.42f, ch.Y + 0.4f);
            if ((MathF.Abs(q.X) < 0.6f && q.Y > 0) || (q.Y > 3.7f && MathF.Abs(q.X) < 3.8f) || AD(a, 0.25f) < 0.12f || (new Vector2(q.X, q.Y) - new Vector2(T.X, T.Z)).Length() < 1.1f || r.NextDouble() < 0.3) continue;
            var p0 = new Vector3(q.X, 0, q.Y); NClumps(nk, p0 + Vector3.Up * 0.07f, 0.08f, 5, r);
            for (int i = 0; i < 6; i++) nk.Flower[0].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.03f, 0.045f)), p0 + new Vector3(Rf(r, -0.08f, 0.08f), Rf(r, 0.1f, 0.16f), Rf(r, -0.08f, 0.08f))));
        }
        // shafts of morning light, doves, motes of gold
        var shaft = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float seed = 0.0;
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  float a = smoothstep(1.0, 0.2, e) * smoothstep(0.0, 0.35, UV.y) * smoothstep(1.0, 0.6, UV.y);
  a *= 0.75 + 0.25 * w3fbm(vec2(UV.x * 3.0 + seed, UV.y * 2.0 - TIME * 0.08));
  a *= 0.8 + 0.2 * sin(TIME * 0.4 + seed);
  ALBEDO = vec3(1.0, 0.92, 0.7) * a * 0.16;
}");
        foreach (var (sx, sz, ph) in new[] { (-4.9f, 0.6f, 0f), (-2.2f, -3.7f, 1.3f), (1.6f, -3.8f, 2.4f), (4.95f, -0.6f, 3.1f), (5.1f, 2.0f, 4.2f) })
        {
            var q = Tmp(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.9f, 4.6f) }, MaterialOverride = (Material)shaft.Duplicate(), Position = new Vector3(sx, LG + 2.1f, sz), RotationDegrees = new Vector3(0, sx < 0 ? 35 : -35, sx < 0 ? -20 : 20), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
            ((ShaderMaterial)q.MaterialOverride).SetShaderParameter("seed", ph);
        }
        XBirds(grp, new Vector3(-3.4f, 1.7f, -1.5f), 3, 0.85f, Colors.White, r, 0.5f, false, 5);
        XBirds(grp, new Vector3(2.4f, 1.6f, -2.6f), 3, 0.8f, Colors.White, r, 0.48f, false, 5);
        W3Particles(2, new Color(1f, 0.88f, 0.55f, 0.55f), 90, 6f, 0.12f, 0.018f, LG + 0.2f, LG + 2.2f, 0, Vector3.Up, Vector2.Zero, new Vector2(6f, 4.5f));
        // commit
        var ivory = W3M(Hx("#ece4d4"), 0.6f);
        var box = new BoxMesh();
        if (k.Trim.Count > 0) W3Many(grp, box, ivory, k.Trim);
        if (k.TrimCyl.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 32, Rings = 1 }, ivory, k.TrimCyl);
        if (k.Col.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 28, Rings = 1 }, Shade(CColumnShader, ("stone", Hx("#f0e9dc"))), k.Col);
        if (k.Dark.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 12, Rings = 1 }, W3M(Hx("#c8a050"), 0.3f, 0.7f), k.Dark);
        LCommit(x, grp);
        NCommit(nk, grp, "#2e4e2c", "#3a5e32", bark: "#5a4a3a", rock: "#d8d0c0", moss: "#7a8a4a", wind: 0.5f);
        CLand(4, "#d8d2c6", 37, "#f2ede4", ell, 37, "#e6e0d4", true, 0.25f, Hx("#ffd080"));
    }

    // ---------------------------------------------------------------- Harpies' Hunting Ground

    /// Bedded sandstone blocks (unit boxes, subdivided): eroded by a world-space wobble so shared corners stay shut,
    /// red and ochre beds with shadowed ledges between, vertical joints, sand on the tops, white streaks under the nests.
    const string HBlockShader = "shader_type spatial;\n" + W3Noise + @"
uniform float guano = 0.0;
varying vec3 wp; varying vec3 lp;
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  vec3 o = vec3(w3fbm(w.xz * 3.2 + w.y * 2.0), w3fbm(w.zy * 3.2 + 4.0) * 0.4, w3fbm(w.xy * 3.2 + 9.0)) - vec3(0.5, 0.2, 0.5);
  w += o * 0.17 + (vec3(w3n(w.xz * 9.0), 0.0, w3n(w.zy * 9.0 + 2.0)) - vec3(0.5, 0.0, 0.5)) * 0.035;
  lp = VERTEX;
  VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
  wp = w;
}
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  float b = wp.y * 7.0 + w3fbm(wp.xz * 2.4) * 2.6;
  float bed = fract(b), k = floor(b);
  vec3 c = mix(vec3(0.42, 0.17, 0.1), vec3(0.64, 0.34, 0.19), w3h(vec2(k, 3.0)));
  c *= 0.8 + 0.3 * w3fbm(vec2(wp.x + wp.z, wp.y) * vec2(6.0, 30.0));
  c *= 1.0 - smoothstep(0.1, 0.0, bed) * 0.5;
  c *= 1.0 + smoothstep(0.85, 1.0, bed) * 0.12;
  float jt = smoothstep(0.47, 0.5, abs(fract((wp.x * 0.8 + wp.z * 1.1) * 0.9 + w3h(vec2(k, 7.0))) - 0.5)) * step(0.5, w3h(vec2(k, 9.0)));
  c *= 1.0 - jt * 0.5;
  float top = smoothstep(0.6, 0.9, wn.y);
  c = mix(c, mix(c, vec3(0.62, 0.38, 0.24), 0.35) * (0.75 + 0.35 * w3fbm(wp.xz * 9.0)), top);
  float st = smoothstep(0.6, 0.85, w3n(vec2((wp.x + wp.z) * 16.0, 1.0))) * smoothstep(-0.3, 0.5, lp.y) * (1.0 - top) * guano;
  c = mix(c, vec3(0.92, 0.9, 0.84), st * 0.8);
  ALBEDO = c; ROUGHNESS = 0.9;
}";

    /// A green harpy feather on a plane (length along UV.y): quill, a vane split here and there, barbs, a teal sheen;
    /// `flutter` lets it curl in the air.
    const string HFeatherShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float flutter = 0.0;
void vertex() { VERTEX.y += sin(TIME * 7.0 + UV.y * 5.0) * 0.12 * flutter * UV.y; }
void fragment() {
  float y = UV.y, x = abs(UV.x - 0.5);
  float w = y < 0.16 ? 0.0 : 0.46 * pow(sin(3.14159 * (y - 0.16) / 0.84), 0.6);
  bool rach = x < 0.03;
  float split = step(fract((y - x * 0.7) * 9.0 + w3h(vec2(floor(UV.x * 2.0), 3.0))), 0.07) * step(0.4, x / max(w, 0.001));
  if (!rach && (x > w || split > 0.5)) discard;
  float barb = 0.75 + 0.25 * sin((y - x * 0.9) * 140.0);
  vec3 c = mix(vec3(0.03, 0.36, 0.22), vec3(0.1, 0.62, 0.52), smoothstep(0.3, 1.0, y)) * barb;
  c *= 1.0 - smoothstep(0.6, 1.0, x / max(w, 0.001)) * 0.35;
  if (rach) c = vec3(0.8, 0.78, 0.62);
  ALBEDO = c; ROUGHNESS = 0.42; SPECULAR = 0.6;
}";

    /// Mauve standing stone with lichen, three claw gouges raked down its face (+z) by something big.
    const string HClawStoneShader = "shader_type spatial;\n" + W3Noise + @"
uniform float seed = 0.0;
varying vec3 lp; varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; VERTEX += NORMAL * (w3fbm(VERTEX.xy * 5.0 + VERTEX.z * 3.0 + seed) - 0.5) * 0.08; }
void fragment() {
  vec3 c = vec3(0.4, 0.33, 0.35) * (0.75 + 0.35 * w3fbm(lp.xy * 9.0 + lp.z * 4.0 + seed));
  c = mix(c, vec3(0.62, 0.64, 0.36), smoothstep(0.62, 0.72, w3fbm(wp.xz * 6.0 + wp.y * 5.0 + seed)) * 0.7);
  c *= 1.0 - smoothstep(0.03, 0.0, abs(w3fbm(lp.xy * 4.0 + seed) - 0.5)) * 0.4;
  if (lp.z > 0.1) {
    vec2 q = vec2(lp.x * 0.88 + lp.y * 0.47, -lp.x * 0.47 + lp.y * 0.88);
    float g = 0.0;
    for (int i = -1; i <= 1; i++) { float d = abs(q.x - float(i) * 0.13 - q.y * 0.05); float len = 1.0 - smoothstep(0.18, 0.28, abs(q.y)); g = max(g, smoothstep(0.035, 0.01, d) * len); }
    c = mix(c, vec3(0.14, 0.1, 0.1), g * 0.85);
  }
  ALBEDO = c; ROUGHNESS = 0.88;
}";

    /// A stick from a to b, radius rad (a unit cylinder's transform).
    static Transform3D HStick(Vector3 a, Vector3 b, float rad)
    {
        var d = b - a; var y = d.Normalized();
        var x = MathF.Abs(y.Y) > 0.95f ? Vector3.Right : y.Cross(Vector3.Up).Normalized(); var z = x.Cross(y);
        return new Transform3D(new Basis(x * rad * 2, d, z * rad * 2), (a + b) / 2);
    }

    /// A great nest at c: sticks laid round the rim in layers and poking out, a dark hollow, green feathers stuck in.
    static void HNest(NK k, List<Transform3D> fe, List<Transform3D> bowl, Vector3 c, float rad, Random r)
    {
        bowl.Add(new Transform3D(Basis.FromScale(new Vector3(rad * 1.7f, rad * 0.35f, rad * 1.7f)), c + Vector3.Up * rad * 0.12f));
        for (int i = 0; i < 80; i++)
        {
            float a = Rf(r, 0, Mathf.Tau), L = Rf(r, 0.5f, 1.1f) * rad * 1.3f, rr = rad * Rf(r, 0.72f, 1.08f);
            var m = c + new Vector3(MathF.Cos(a) * rr, rad * (0.08f + Rf(r, 0, 0.32f)), MathF.Sin(a) * rr);
            var tan = new Vector3(-MathF.Sin(a), Rf(r, -0.25f, 0.25f), MathF.Cos(a)).Normalized();
            var o = new Vector3(MathF.Cos(a), Rf(r, -0.1f, 0.2f), MathF.Sin(a)) * Rf(r, -0.1f, 0.35f) * L;
            NTube(k, DBez(m - tan * L / 2 + o, m - tan * L / 6, m + tan * L / 6, m + tan * L / 2 - o * 0.4f, 5), t => rad * 0.03f * (1 - t * 0.5f) + 0.002f, 4);
        }
        for (int i = 0; i < 7; i++) fe.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6.3f)) * new Basis(Vector3.Right, Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(0.06f, 1, 0.18f) * rad * 3), c + new Vector3(Rf(r, -0.4f, 0.4f) * rad, rad * 0.25f, Rf(r, -0.4f, 0.4f) * rad)));
        for (int i = 0; i < 12; i++)
        {
            float a = Rf(r, 0, Mathf.Tau), s = Rf(r, 0.8f, 1.3f);
            var p = c + new Vector3(MathF.Cos(a) * rad * 0.85f, rad * 0.35f, MathF.Sin(a) * rad * 0.85f);
            fe.Add(new Transform3D(new Basis(Vector3.Up, -a + Mathf.Pi / 2 + Rf(r, -0.5f, 0.5f)) * new Basis(Vector3.Right, -Rf(r, 0.2f, 0.9f)) * Basis.FromScale(new Vector3(0.07f, 1, 0.22f) * s), p));
        }
    }

    /// The harpies' hunting ground (refs: New folder/harpies 7-9): a wind-scoured clearing of ochre dust in late sun,
    /// the dust blown out in streaks by wingbeats and printed with three-toed tracks; on your left a terraced crag of
    /// bedded sandstone, great stick nests stuffed with green feathers on its ledges, perches lashed above, a ladder,
    /// bones at its foot; claw-scored standing stones, a dead tree with a hawk on it, golden grass and sage round about;
    /// feathers tumbling past on the wind, dust blowing, hawks circling, and now and then the shadow of something
    /// big sweeping across in front.
    void CHarpiesHunt(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f);
        var nk = new NK(); var fe = new List<Transform3D>(); var bowl = new List<Transform3D>(); var bone = new List<Transform3D>(); var knob = new List<Transform3D>();
        // the crag: three terraces of blocks stepping up toward the far left
        var blocks = new List<Transform3D>(); var high = new List<Transform3D>();
        void Blk(float x, float z, float w, float d, float h, float yaw, float y0 = 0, bool tall = false) => (tall ? high : blocks).Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(w, h, d)), new Vector3(x, y0 + h / 2, z)));
        Blk(-4.98f, 0.65f, 0.8f, 1.2f, 0.36f, 0.1f); Blk(-5.08f, 1.6f, 0.7f, 0.7f, 0.24f, -0.2f); Blk(-4.95f, -0.3f, 0.78f, 0.8f, 0.55f, 0.05f);
        Blk(-5.2f, -1.05f, 1.0f, 1.1f, 1.0f, 0.15f, 0, true); Blk(-4.88f, -1.85f, 0.7f, 0.7f, 0.8f, -0.1f, 0, true);
        Blk(-5.55f, -1.45f, 0.85f, 0.95f, 1.55f, 0.1f, 0, true); Blk(-5.35f, -2.55f, 0.95f, 0.85f, 1.25f, 0.3f, 0, true);
        Blk(-5.6f, -1.5f, 0.6f, 0.6f, 0.22f, 0.4f, 1.55f, true); Blk(-5.0f, -0.25f, 0.5f, 0.5f, 0.16f, 0.5f, 0.55f);
        foreach (var (x, z, s) in new[] { (-4.6f, 1.25f, 0.3f), (-4.55f, -1.35f, 0.26f), (-4.7f, 2.2f, 0.22f), (-4.5f, 0.05f, 0.18f) })
            Blk(x, z, s, s * 1.1f, s * 0.7f, Rf(r, 0, 3));
        var box = new BoxMesh { Size = Vector3.One, SubdivideWidth = 5, SubdivideHeight = 5, SubdivideDepth = 5 };
        W3Many(grp, box, Shade(HBlockShader), blocks);
        W3Many(grp, box, Shade(HBlockShader, ("guano", 0.6f)), high);
        foreach (var (x, y, z) in new[] { (-4.95f, 0.36f, 0.9f), (-5.1f, 0.24f, 1.7f), (-4.85f, 0.55f, -0.5f), (-4.75f, 0.8f, -1.95f), (-5.05f, 1.0f, -0.6f) })
        { NClumps(nk, new Vector3(x, y + 0.05f, z), 0.08f, 5, r); for (int j = 0; j < 7; j++) nk.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(0.8f, Rf(r, 0.1f, 0.18f), 1)), new Vector3(x + Rf(r, -0.12f, 0.12f), y, z + Rf(r, -0.12f, 0.12f)))); }
        for (int i = 0; i < 26; i++) { var q = new Vector3(Rf(r, -4.55f, -4.3f), 0, Rf(r, -2.9f, 2.1f)); float s = Rf(r, 0.05f, 0.14f); nk.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s, s * 0.7f, s * 1.2f)), q + Vector3.Up * s * 0.2f)); }
        // nests on the ledges, eggs in the top one
        HNest(nk, fe, bowl, new Vector3(-5.55f, 1.77f, -1.4f), 0.36f, r);
        HNest(nk, fe, bowl, new Vector3(-4.88f, 1.0f, -0.85f), 0.26f, r);
        HNest(nk, fe, bowl, new Vector3(-5.3f, 1.25f, -2.55f), 0.3f, r);
        // perches lashed on the top, a ladder up the middle terrace
        foreach (var (a, b, rd) in new[] { (new Vector3(-5.15f, 1.5f, -1.95f), new Vector3(-5.12f, 2.25f, -1.95f), 0.022f), (new Vector3(-5.35f, 2.15f, -1.95f), new Vector3(-4.85f, 2.2f, -1.92f), 0.016f),
                                            (new Vector3(-4.62f, 0.95f, -1.15f), new Vector3(-4.6f, 1.4f, -1.15f), 0.016f), (new Vector3(-4.72f, 1.34f, -1.15f), new Vector3(-4.45f, 1.36f, -1.12f), 0.012f) })
            nk.Wood.Add(HStick(a, b, rd));
        {
            Vector3 l0 = new(-4.32f, 0, -1.62f), l1 = new(-4.55f, 0.82f, -1.62f), sd = new(0, 0, 0.09f);
            nk.Wood.Add(HStick(l0 - sd, l1 - sd, 0.011f)); nk.Wood.Add(HStick(l0 + sd, l1 + sd, 0.011f));
            for (float t = 0.1f; t < 0.95f; t += 0.14f) { var m = l0.Lerp(l1, t); nk.Wood.Add(HStick(m - sd, m + sd, 0.008f)); }
        }
        // bones at the crag's foot
        foreach (var (a, b) in new[] { (new Vector3(-4.55f, 0.02f, 1.85f), new Vector3(-4.15f, 0.03f, 2.15f)), (new Vector3(-4.48f, 0.03f, 2.1f), new Vector3(-4.3f, 0.06f, 1.8f)), (new Vector3(-4.45f, 0.02f, -2.1f), new Vector3(-4.2f, 0.02f, -2.35f)) })
        {
            bone.Add(HStick(a, b, 0.02f));
            foreach (var e in new[] { a, b }) foreach (int s in new[] { -1, 1 }) { var side = (b - a).Cross(Vector3.Up).Normalized() * 0.018f * s; knob.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.045f), e + side)); }
        }
        // claw-scored standing stones and boulders
        var stoneM = Shade(HClawStoneShader);
        foreach (var (x, z, h, w, yaw) in new[] { (5.0f, 1.45f, 1.0f, 0.3f, -0.6f), (-4.72f, 2.75f, 0.8f, 0.28f, 0.5f), (3.95f, -3.75f, 0.9f, 0.28f, 0.1f), (-2.3f, -3.9f, 0.7f, 0.25f, -0.1f), (4.75f, 3.3f, 0.32f, 0.42f, -0.4f), (5.2f, -2.6f, 0.36f, 0.4f, 0.3f) })
        {
            var m = DAdd(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 14 }, (Material)stoneM.Duplicate());
            m.Transform = new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(w, h * 1.15f, w * 0.8f)), new Vector3(x, h * 0.45f, z));
            ((ShaderMaterial)m.MaterialOverride).SetShaderParameter("seed", x * 3.1f + z);
        }
        // dead trees, a hawk on one
        var perch = new List<Vector3>();
        JGnarl(nk, new Vector3(4.95f, 0, -1.3f), 1.55f, r, new Vector3(-0.4f, 0, 0.2f), perch);
        var perch2 = new List<Vector3>();
        JGnarl(nk, new Vector3(-4.85f, 0, 3.55f), 0.9f, r, new Vector3(0.5f, 0, -0.2f), perch2);
        if (perch.Count > 0) { var hp = perch.OrderByDescending(p => p.Y).First(); var n = new Node3D { Position = hp + Vector3.Up * 0.06f, RotationDegrees = new Vector3(0, 200, 0) }; grp.AddChild(n); XBird(n, Hx("#6a4a2c"), 0.6f, false, r, false, 3); }
        // golden grass, sage, small rocks round the clearing, burrows
        NGrassField(nk, 6000, r, (x, z) => SEd(x, z, ell.X, ell.Y) > 1.06f && !(x < -4.4f && z < 1.9f && z > -3.1f), (x, z) => 0.14f + 0.16f * MathF.Min(1, (SEd(x, z, ell.X, ell.Y) - 1) * 3), 7.2f, -5.2f, 5.2f);
        NEdge(nk, ell, r, 70, 0.5f, 0.5f, 0, 0, 0.16f);
        for (int i = 0; i < 26; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + Rf(r, 0.35f, 1.3f), ell.Y + Rf(r, 0.3f, 1.1f));
            if (q.X < -4.4f && q.Y < 1.9f && q.Y > -3.1f) continue;
            NClumps(nk, new Vector3(q.X, 0.05f, q.Y), Rf(r, 0.08f, 0.14f), 6, r);
        }
        foreach (var (x, z) in new[] { (-2.6f, -3.6f), (3.0f, -3.55f), (4.75f, 2.3f), (-3.6f, 3.75f) })
        {
            bowl.Add(new Transform3D(Basis.FromScale(new Vector3(0.12f, 0.02f, 0.1f)), new Vector3(x, 0.012f, z)));
            nk.Rock.Add(new Transform3D(Basis.FromScale(new Vector3(0.26f, 0.05f, 0.22f)), new Vector3(x + 0.02f, 0.0f, z + 0.03f)));
        }
        // feathers lying about
        for (int i = 0; i < 40; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + Rf(r, 0.05f, 1.2f), ell.Y + Rf(r, 0.05f, 1.0f));
            fe.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6.3f)) * new Basis(Vector3.Right, Rf(r, -0.1f, 0.1f)) * Basis.FromScale(new Vector3(0.05f, 1, 0.16f) * Rf(r, 0.8f, 1.2f)), new Vector3(q.X, 0.008f, q.Y)));
        }
        var featherMesh = new PlaneMesh { Size = Vector2.One, SubdivideDepth = 4 };
        W3Many(grp, featherMesh, Shade(HFeatherShader), fe, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 8 }, Shade(NLeafShader, ("leaf", Hx("#5a4024")), ("leaf_b", Hx("#3a2818")), ("glow", 0f)), bowl, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 8 }, W3M(Hx("#e4dac2"), 0.7f), bone);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, W3M(Hx("#e4dac2"), 0.7f), knob);
        NCommit(nk, grp, "#7d8a5e", "#66744c", bark: "#5c4834", rock: "#8a6248", moss: "#7a6a3a", grassRoot: "#9a7234", grassTip: "#f2d488", wind: 1.4f);
        // feathers tumbling past on the wind
        for (int i = 0; i < 6; i++)
        {
            var m = DAdd(grp, featherMesh, Shade(HFeatherShader, ("flutter", 1f)), false);
            m.Scale = new Vector3(0.06f, 1, 0.18f);
            float z = i % 2 == 0 ? Rf(r, 3.5f, 4.1f) : Rf(r, -3.95f, -3.55f), y = Rf(r, 0.3f, 0.7f);
            var a = new Vector3(-6.5f, y, z); var b = new Vector3(6.5f, 0.06f, z + Rf(r, -0.4f, 0.4f));
            var tw = m.CreateTween().SetLoops(); tw.TweenInterval(i * 2.3);
            tw.TweenProperty(m, "position", b, Rf(r, 8f, 11f)).From(a).SetTrans(Tween.TransitionType.Sine);
            tw.Parallel().TweenProperty(m, "rotation", new Vector3(Mathf.Tau * 2, Mathf.Tau * 3, Mathf.Tau), 9.0).From(Vector3.Zero);
        }
        // the shadow of something big sweeping across in front of you
        {
            var piv = new Node3D(); grp.AddChild(piv);
            var sh = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void fragment() {
  vec2 q = (UV - 0.5) * 2.0;
  float ax = abs(q.x);
  float wing = smoothstep(0.08, -0.04, abs(q.y + 0.3 * pow(ax, 1.4) - 0.05) - 0.2 * (1.0 - ax * ax)) * step(ax, 0.98);
  float body = smoothstep(1.0, 0.8, length(q / vec2(0.1, 0.5)));
  float tail = smoothstep(0.03, -0.02, abs(q.x) - 0.04 - (q.y - 0.3) * 0.15) * step(0.3, q.y) * step(q.y, 0.75);
  float a = clamp(wing + body + tail, 0.0, 1.0);
  ALBEDO = vec3(0.1, 0.06, 0.04); ALPHA = a * 0.28;
}");
            piv.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.6f, 0.9f) }, MaterialOverride = sh, RotationDegrees = new Vector3(-90, 90, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            piv.Position = new Vector3(8, 0.03f, 4.0f);
            var tw = piv.CreateTween().SetLoops(); tw.TweenInterval(5.0);
            tw.TweenProperty(piv, "position", new Vector3(-8, 0.03f, 3.6f), 3.2).From(new Vector3(8, 0.03f, 4.1f));
            tw.TweenInterval(9.0);
        }
        XBirds(grp, new Vector3(-4.2f, 2.3f, -2.4f), 2, 0.8f, Hx("#5a3e24"), r, 1.0f, false, 3);
        XBirds(grp, new Vector3(3.6f, 2.0f, -2.9f), 1, 1.0f, Hx("#6a4a2c"), r, 1.1f, false, 3);
        W3Particles(2, new Color(0.88f, 0.7f, 0.46f, 0.45f), 200, 4f, 1.1f, 0.03f, LG, LG + 0.5f, 0, new Vector3(1, 0.05f, 0.15f), Vector2.Zero, new Vector2(7f, 5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        CLand(38, "#b0926a", 38, "#bc9e74", ell, 38, "#a88a62", true);
    }

    // ---------------------------------------------------------------- Colosseum - Cage of the Gladiator Beasts

    /// Crystal shards: pale ice-blue, glassy, lit from within and breathing.
    const string KCrystalShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 col : source_color = vec3(0.3, 0.7, 1.0);
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float fr = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
  float in_ = 0.6 + 0.4 * w3fbm(lp.xy * 6.0 + vec2(0.0, TIME * 0.2));
  float pulse = 0.7 + 0.3 * sin(TIME * 1.3);
  ALBEDO = mix(col * 0.45, vec3(0.8, 0.95, 1.0), fr * 0.6);
  EMISSION = col * (0.5 + fr * 1.4) * in_ * pulse;
  ROUGHNESS = 0.06; METALLIC = 0.1; SPECULAR = 0.9;
}";

    /// A round arch ring standing in the plane of `side` and up, its springing at yBase, w wide.
    void KArch(Node3D grp, Material m, Vector3 c, Vector3 side, float w, float yBase, float tr = 0.04f)
    {
        var pts = new List<Vector3>(); float rr = w / 2;
        for (int i = 0; i <= 16; i++) { float t = Mathf.Pi * i / 16; pts.Add(c + side * MathF.Cos(t) * rr + Vector3.Up * (yBase + MathF.Sin(t) * rr)); }
        DAdd(grp, DTube(pts, _ => tr, 8), m);
    }

    /// The colosseum (refs: New folder/colosseum 10-12): the table on the arena floor, great plates half drowned in
    /// sand with teal light breathing in their joints; round it the arena wall of coursed stone with barred beast pens,
    /// iron rings and chains, pilasters hung with banners, braziers burning on posts, tiers of seating rising behind;
    /// on your left the ruined gatehouse, a barred gate under two broken arcades, and before it the crystal altar with
    /// its gold crest; fallen column drums, rubble, chains, a toppled rack of spears and shields in the sand.
    void CColosseum(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f); var R = new Vector2(4.8f, 3.6f);
        List<Transform3D> stone = new(), capL = new(), dark = new(), iron = new(), gold = new(), seam = new(), drum = new(), wood = new(), rubble = new(), crystal = new(), bronze = new();
        var ironM = W3M(Hx("#2a2624"), 0.55f, 0.6f);
        var archM = Shade(JStoneShader, ("base", Hx("#8a8088")), ("block", 1f));
        Transform3D Box(Vector3 c, Vector3 s, float yaw = 0) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(s), c);
        bool Gate(Vector2 q) => q.X < -4.2f && q.Y > -2.85f && q.Y < 0.05f;
        // the arena wall: coursed stone, a coping, beast pens with bars, rings and chains, pilasters and banners; low and broken in front
        {
            int N = 220; float acc = 0.55f; int pen = 0;
            for (int i = 0; i < N; i++)
            {
                float a0 = -Mathf.Pi + Mathf.Tau * i / N, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / N;
                var q0 = SE(a0, R.X, R.Y); var q1 = SE(a1, R.X, R.Y); var m = (q0 + q1) / 2; var t = q1 - q0; float L = t.Length();
                float yaw = MathF.Atan2(-t.Y, t.X); var n2 = new Vector2(m.X / (R.X * R.X), m.Y / (R.Y * R.Y)).Normalized();
                var M = new Vector3(m.X, 0, m.Y); var n = new Vector3(n2.X, 0, n2.Y); var tg = new Vector3(t.X, 0, t.Y) / L;
                if (Gate(m)) continue;
                float front = Mathf.Clamp((m.Y - 1.6f) / 1.2f, 0, 1), h = Mathf.Lerp(0.62f, 0.28f, front);
                if (front > 0.5f) { h *= Rf(r, 0.55f, 1.1f); if (r.NextDouble() < 0.1) { rubble.Add(Box(M + n * 0.1f + Vector3.Up * 0.04f, Vector3.One * Rf(r, 0.06f, 0.12f), Rf(r, 0, 3))); continue; } }
                stone.Add(Box(M + n * 0.11f + Vector3.Up * h / 2, new Vector3(L + 0.012f, h, 0.22f), yaw));
                if (front < 0.5f) capL.Add(Box(M + n * 0.1f + Vector3.Up * (h + 0.025f), new Vector3(L + 0.012f, 0.05f, 0.28f), yaw));
                if (front < 0.2f && r.NextDouble() < 0.06) seam.Add(Box(M - n * 0.003f + Vector3.Up * h * 0.45f, new Vector3(0.012f, h * 0.75f, 0.006f), yaw));
                acc += L;
                if (front < 0.25f && acc >= 1.1f)
                {
                    acc = 0; pen++;
                    var f = M - n * 0.02f;
                    dark.Add(Box(M - n * 0.006f + Vector3.Up * 0.18f, new Vector3(0.36f, 0.36f, 0.012f), yaw));
                    DAdd(grp, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 0.012f, RadialSegments = 20 }, W3M(Hx("#120e12"), 0.9f)).Transform = new Transform3D(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.Pi / 2), M - n * 0.007f + Vector3.Up * 0.36f);
                    foreach (int s in new[] { -1, 1 }) stone.Add(Box(f + tg * s * 0.21f + Vector3.Up * 0.18f, new Vector3(0.06f, 0.36f, 0.06f), yaw));
                    KArch(grp, archM, f, tg, 0.42f, 0.36f, 0.035f);
                    for (int b = -3; b <= 3; b++) { float dz = b * 0.05f; float hb = 0.36f + MathF.Sqrt(MathF.Max(0, 0.18f * 0.18f - dz * dz)); iron.Add(Box(M - n * 0.025f + tg * dz + Vector3.Up * hb / 2, new Vector3(0.012f, hb, 0.012f), yaw)); }
                    foreach (float yb in new[] { 0.12f, 0.3f }) iron.Add(Box(M - n * 0.026f + Vector3.Up * yb, new Vector3(0.38f, 0.014f, 0.012f), yaw));
                    // a pilaster with a gold cap and a banner, or an iron ring with its chain, half way to the next pen
                    var pp = M - tg * 0.55f;
                    if (pen % 2 == 0)
                    {
                        stone.Add(Box(pp - n * 0.03f + Vector3.Up * (h + 0.1f) / 2, new Vector3(0.12f, h + 0.1f, 0.1f), yaw));
                        gold.Add(Box(pp - n * 0.03f + Vector3.Up * (h + 0.11f), new Vector3(0.14f, 0.025f, 0.12f), yaw));
                        RBanner(grp, pp - n * 0.085f + Vector3.Up * (h - 0.02f), yaw, 0.13f, 0.4f, pen * 1.3f);
                    }
                    else
                    {
                        var ring = pp - n * 0.02f + Vector3.Up * 0.44f;
                        DAdd(grp, new TorusMesh { InnerRadius = 0.035f, OuterRadius = 0.05f, Rings = 16, RingSegments = 6 }, ironM).Transform = new Transform3D(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.Pi / 2), ring);
                        XChainPath(grp, new[] { ring - Vector3.Up * 0.05f, pp - n * 0.12f + Vector3.Up * 0.1f, pp - n * 0.3f + tg * 0.1f + Vector3.Up * 0.015f, pp - n * 0.32f + tg * 0.35f + Vector3.Up * 0.015f }, ironM, 0.55f);
                    }
                }
            }
            // tiers of seats behind, at the back and sides
            for (int k = 1; k <= 3; k++)
                for (int i = 0; i < 180; i++)
                {
                    float a0 = -Mathf.Pi + Mathf.Tau * i / 180, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / 180;
                    float off = 0.22f + 0.28f * (k - 1);
                    var q0 = SE(a0, R.X + off, R.Y + off); var q1 = SE(a1, R.X + off, R.Y + off); var m = (q0 + q1) / 2; var t = q1 - q0;
                    if (m.Y > 1.4f || (m.X < -4.0f && m.Y > -3.3f && m.Y < 0.5f)) continue;
                    var n2 = new Vector2(m.X / (R.X * R.X), m.Y / (R.Y * R.Y)).Normalized(); var M = new Vector3(m.X + n2.X * 0.14f, 0, m.Y + n2.Y * 0.14f);
                    float h = 0.62f + 0.2f * k; if (r.NextDouble() < 0.07) { h -= 0.15f; rubble.Add(Box(M + Vector3.Up * (h + 0.04f), Vector3.One * Rf(r, 0.06f, 0.11f), Rf(r, 0, 3))); }
                    stone.Add(Box(M + Vector3.Up * h / 2, new Vector3(t.Length() + 0.012f, h, 0.28f), MathF.Atan2(-t.Y, t.X)));
                }
        }
        // the gatehouse on your left: a barred gate under two arcades, its top broken away
        float fx = -4.95f;
        stone.Add(Box(new Vector3(fx - 0.5f, 0.55f, -1.4f), new Vector3(1.0f, 1.1f, 2.85f)));
        stone.Add(Box(new Vector3(fx - 0.55f, 1.5f, -1.4f), new Vector3(0.9f, 0.8f, 2.6f)));
        for (float z = -2.62f; z <= -0.16f; z += 0.17f)
        {
            float h = Rf(r, 0, 0.4f) * (MathF.Abs(z + 1.4f) < 0.7f ? 1 : 0.55f);
            if (h > 0.05f) stone.Add(Box(new Vector3(fx - 0.55f + Rf(r, -0.1f, 0.1f), 1.9f + h / 2, z), new Vector3(0.8f, h, 0.16f)));
            if (r.NextDouble() < 0.4) rubble.Add(Box(new Vector3(fx - Rf(r, 0.2f, 0.8f), 1.92f, z), Vector3.One * Rf(r, 0.06f, 0.12f), Rf(r, 0, 3)));
        }
        void Opening(float faceX, float zc, float w, float hgt)
        {
            dark.Add(Box(new Vector3(faceX + 0.006f, hgt / 2, zc), new Vector3(0.012f, hgt, w)));
            DAdd(grp, new CylinderMesh { TopRadius = w / 2, BottomRadius = w / 2, Height = 0.012f, RadialSegments = 24 }, W3M(Hx("#120e12"), 0.9f)).Transform = new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2), new Vector3(faceX + 0.006f, hgt, zc));
            foreach (int s in new[] { -1, 1 }) stone.Add(Box(new Vector3(faceX + 0.03f, hgt / 2, zc + s * (w / 2 + 0.035f)), new Vector3(0.07f, hgt, 0.07f)));
            KArch(grp, archM, new Vector3(faceX + 0.03f, 0, zc), Vector3.Back, w + 0.07f, hgt, 0.04f);
        }
        Opening(fx, -1.4f, 0.62f, 0.55f); Opening(fx, -2.3f, 0.38f, 0.42f); Opening(fx, -0.5f, 0.38f, 0.42f);
        for (float dz = -0.27f; dz <= 0.28f; dz += 0.068f) { float hb = 0.55f + MathF.Sqrt(MathF.Max(0, 0.31f * 0.31f - dz * dz)); iron.Add(Box(new Vector3(fx + 0.018f, hb / 2, -1.4f + dz), new Vector3(0.016f, hb, 0.016f))); }
        foreach (float yb in new[] { 0.12f, 0.32f, 0.52f, 0.7f }) iron.Add(Box(new Vector3(fx + 0.02f, yb, -1.4f), new Vector3(0.016f, 0.02f, 0.6f)));
        foreach (float z in new[] { -2.7f, -1.85f, -0.95f, -0.1f }) { stone.Add(Box(new Vector3(fx + 0.05f, 0.55f, z), new Vector3(0.1f, 1.1f, 0.12f))); gold.Add(Box(new Vector3(fx + 0.05f, 1.06f, z), new Vector3(0.12f, 0.02f, 0.14f))); }
        stone.Add(Box(new Vector3(fx + 0.06f, 1.14f, -1.4f), new Vector3(0.14f, 0.08f, 2.8f))); gold.Add(Box(new Vector3(fx + 0.135f, 1.14f, -1.4f), new Vector3(0.01f, 0.02f, 2.8f)));
        foreach (float zc in new[] { -2.3f, -1.75f, -1.05f, -0.5f }) Opening(fx - 0.1f, zc, 0.3f, 1.42f - 0.0f);
        foreach (var (z, s) in new[] { (-1.85f, 1f), (-0.95f, 2f) }) RBanner(grp, new Vector3(fx + 0.11f, 1.05f, z), Mathf.Pi / 2, 0.15f, 0.48f, s);
        // the crystal altar before it, a gold crest on a post
        var A = new Vector3(-4.62f, 0, -0.38f);
        stone.Add(Box(A + Vector3.Up * 0.03f, new Vector3(0.52f, 0.06f, 0.52f))); stone.Add(Box(A + Vector3.Up * 0.09f, new Vector3(0.42f, 0.06f, 0.42f))); stone.Add(Box(A + Vector3.Up * 0.19f, new Vector3(0.3f, 0.14f, 0.3f)));
        gold.Add(Box(A + Vector3.Up * 0.265f, new Vector3(0.32f, 0.015f, 0.32f)));
        for (int i = 0; i < 11; i++)
        {
            float a = Rf(r, 0, Mathf.Tau), d = i == 0 ? 0 : Rf(r, 0.04f, 0.13f), hh = i == 0 ? 0.5f : Rf(r, 0.16f, 0.36f), tilt = d * 3.5f;
            var dir = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            crystal.Add(new Transform3D(new Basis(dir.Cross(Vector3.Up).Normalized(), -tilt) * Basis.FromScale(new Vector3(hh * 0.32f, hh, hh * 0.32f)), A + dir * d + Vector3.Up * (0.27f + hh * 0.45f)));
        }
        gold.Add(Box(A + new Vector3(-0.1f, 0.5f, 0), new Vector3(0.025f, 0.5f, 0.025f)));
        DAdd(grp, new TorusMesh { InnerRadius = 0.06f, OuterRadius = 0.08f, Rings = 24, RingSegments = 8 }, W3M(Hx("#e2bc68"), 0.28f, 0.7f)).Transform = new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2), A + new Vector3(-0.1f, 0.78f, 0));
        gold.Add(Box(A + new Vector3(-0.1f, 0.78f, 0), new Vector3(0.03f, 0.03f, 0.18f))); gold.Add(Box(A + new Vector3(-0.1f, 0.78f, 0), new Vector3(0.03f, 0.18f, 0.03f)));
        DLight(A + Vector3.Up * 0.5f + Vector3.Right * 0.2f, Hx("#7ad8ff"), 1.3f, 2.2f, true);
        // braziers on posts round the wall
        foreach (float a in new[] { 2.35f, 0.8f, 0.3f, -0.55f, -1.57f, -2.5f })
        {
            var q = SE(a, R.X - 0.1f, R.Y - 0.1f); var P = new Vector3(q.X, 0, q.Y); float ph = q.Y > 1.6f ? 0.45f : 0.78f;
            stone.Add(Box(P + Vector3.Up * ph / 2, new Vector3(0.14f, ph, 0.14f))); gold.Add(Box(P + Vector3.Up * (ph + 0.01f), new Vector3(0.16f, 0.02f, 0.16f)));
            DAdd(grp, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.06f, Height = 0.08f, RadialSegments = 12 }, ironM).Position = P + Vector3.Up * (ph + 0.06f);
            DFire(P + Vector3.Up * (ph + 0.07f), 0.24f, Hx("#ff8a2a"));   // DFire lifts the quad itself: p is the flame's foot, in the basket
            DLight(P + Vector3.Up * (ph + 0.25f), Hx("#ffa050"), 0.55f, 1.2f);
            W3Particles(0, new Color(1f, 0.7f, 0.3f, 0.9f), 10, 1.2f, 0.45f, 0.014f, LG + ph + 0.12f, LG + ph + 0.2f, 0, Vector3.Up, new Vector2(q.X, q.Y), new Vector2(0.03f, 0.03f));
        }
        // in the sand round the floor: fallen column drums, broken stumps, rubble, chains, a toppled rack, shields and spears
        for (int i = 0; i < 14; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + 0.24f, ell.Y + 0.24f); if (Gate(q) || (q - new Vector2(A.X, A.Z)).Length() < 0.5f) continue;
            var t3 = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)).Rotated(Vector3.Up, Rf(r, -0.5f, 0.5f)); float L = Rf(r, 0.25f, 0.5f), rd = Rf(r, 0.065f, 0.09f);
            var c3 = new Vector3(q.X, rd, q.Y);
            if (r.NextDouble() < 0.3) drum.Add(HStick(new Vector3(q.X, 0, q.Y), new Vector3(q.X, Rf(r, 0.2f, 0.4f), q.Y), rd));
            else drum.Add(HStick(c3 - t3 * L / 2, c3 + t3 * L / 2, rd));
            for (int j = 0; j < 4; j++) rubble.Add(Box(c3 + new Vector3(Rf(r, -0.2f, 0.2f), -rd + 0.02f, Rf(r, -0.2f, 0.2f)), Vector3.One * Rf(r, 0.03f, 0.07f), Rf(r, 0, 3)));
        }
        for (int i = 0; i < 6; i++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + 0.18f, ell.Y + 0.18f); if (Gate(q)) continue;
            var t3 = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)); var c3 = new Vector3(q.X, 0.012f, q.Y);
            XChainPath(grp, new[] { c3 - t3 * 0.3f, c3 + new Vector3(Rf(r, -0.06f, 0.06f), 0, Rf(r, -0.06f, 0.06f)), c3 + t3 * 0.3f }, ironM, 0.5f);
        }
        {
            var q = SE(-0.62f, ell.X + 0.22f, ell.Y + 0.22f); var c3 = new Vector3(q.X, 0, q.Y); var t3 = new Vector3(MathF.Sin(0.62f), 0, MathF.Cos(0.62f));
            for (int s = -2; s <= 2; s++) wood.Add(HStick(c3 + t3 * s * 0.08f, c3 + t3 * s * 0.08f + new Vector3(0.12f, 0.32f, -0.1f), 0.008f));
            wood.Add(HStick(c3 - t3 * 0.2f + Vector3.Up * 0.12f, c3 + t3 * 0.2f + Vector3.Up * 0.12f, 0.012f));
            foreach (var (dx, dz) in new[] { (0.25f, 0.2f), (-0.15f, 0.35f) }) { bronze.Add(new Transform3D(new Basis(Vector3.Right, Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(0.18f, 0.012f, 0.18f)), c3 + new Vector3(dx, 0.01f, dz))); gold.Add(Box(c3 + new Vector3(dx, 0.022f, dz), new Vector3(0.04f, 0.02f, 0.04f))); }
        }
        for (int i = 0; i < 5; i++) { var q = SE(Rf(r, -Mathf.Pi, Mathf.Pi), ell.X + 0.2f, ell.Y + 0.2f); if (Gate(q)) continue; var c3 = new Vector3(q.X, 0.012f, q.Y); float a = Rf(r, 0, 6); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); wood.Add(HStick(c3 - d * 0.28f, c3 + d * 0.28f, 0.007f)); iron.Add(Box(c3 + d * 0.3f, new Vector3(0.02f, 0.01f, 0.05f), -a)); }
        // commit
        var box = new BoxMesh { Size = Vector3.One };
        W3Many(grp, box, Shade(JStoneShader, ("base", Hx("#7e7480")), ("block", 1f)), stone);
        W3Many(grp, box, Shade(JStoneShader, ("base", Hx("#948a90")), ("block", 0f)), capL);
        W3Many(grp, box, Shade(JStoneShader, ("base", Hx("#7a6e70")), ("block", 0f)), rubble);
        W3Many(grp, box, W3M(Hx("#120e12"), 0.9f), dark, false);
        W3Many(grp, box, ironM, iron);
        W3Many(grp, box, W3M(Hx("#e2bc68"), 0.28f, 0.7f, Hx("#3a2808"), 0.6f), gold);
        if (seam.Count > 0) W3Many(grp, box, W3M(Hx("#103a38"), 0.5f, 0, Hx("#40e8d8"), 2.5f), seam, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 24, Rings = 1 }, Shade(CColumnShader, ("stone", Hx("#a89c98"))), drum);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, W3M(Hx("#5a4230"), 0.85f), wood);
        if (bronze.Count > 0) W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20 }, W3M(Hx("#8a5a2a"), 0.4f, 0.7f), bronze);
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, Shade(KCrystalShader), crystal, false);
        W3Particles(2, new Color(1f, 0.9f, 0.7f, 0.35f), 80, 6f, 0.1f, 0.016f, LG + 0.3f, LG + 2.0f, 0, Vector3.Up, Vector2.Zero, new Vector2(5.5f, 4f));
        CLand(39, "#6e6460", 39, "#7a6e68", ell, 39, "#6a605c", true, 1f, Hx("#40e8d8"));
    }

    // ---------------------------------------------------------------- Canyon

    /// Canyon walls (and the butte, `jag` > 0 pushing a cylinder's sides in and out): beds of cream, tan, rose and rust
    /// by height under the rim, ledges, vertical joints, varnish streaks, sand on the ledges, haze in the depths.
    const string KCliffShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform float jag = 0.0;
uniform float top_y = -0.3;
uniform float depth = 3.2;
varying vec3 wp;
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float n = w3fbm(vec2(w.x * 1.7 + w.z * 1.3, w.y * 2.5));
  if (jag > 0.0) VERTEX.xz *= 1.0 + (n - 0.5) * jag; else VERTEX += NORMAL * (n - 0.5) * 0.16;
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  float t = clamp((top_y - wp.y) / depth, 0.0, 1.0);
  float along = wp.x * 0.8 + wp.z * 0.6;
  float warp = w3fbm(vec2(along * 0.8, wp.y * 0.5)) * 0.6;
  float b = (top_y + 0.35 - wp.y) * 3.0 + warp;
  float k = floor(b), f = fract(b), h = w3h(vec2(k, 1.0));
  vec3 c = h < 0.25 ? vec3(0.8, 0.68, 0.5) : h < 0.5 ? vec3(0.74, 0.54, 0.36) : h < 0.7 ? vec3(0.7, 0.44, 0.36) : h < 0.88 ? vec3(0.62, 0.33, 0.22) : vec3(0.52, 0.25, 0.18);
  c *= 0.8 + 0.32 * w3fbm(vec2(along * 6.0, wp.y * 22.0));
  c *= mix(0.6, 1.0, smoothstep(0.0, 0.08, f));
  float jt = smoothstep(0.46, 0.5, abs(fract(along * 2.4 + w3h(vec2(k, 5.0))) - 0.5));
  c *= 1.0 - jt * 0.45;
  c *= 1.0 - smoothstep(0.55, 0.85, w3n(vec2(along * 9.0, 1.0))) * smoothstep(0.0, 0.5, t) * 0.3;
  c = mix(c, vec3(0.8, 0.66, 0.48) * (0.85 + 0.2 * w3n(wp.xz * 30.0)), smoothstep(0.65, 0.9, wn.y) * 0.4);
  c = mix(c, vec3(0.5, 0.52, 0.66), smoothstep(0.5, 1.0, t) * 0.25);
  ALBEDO = c; ROUGHNESS = 0.9; SPECULAR = 0.25;
}";

    /// A smooth line through control points (Catmull-Rom), its edge made ragged along its normal (n = (-dz, dx)).
    static List<Vector2> KPath(Vector2[] cp, int per, float jag, float seed)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < cp.Length - 1; i++)
        {
            Vector2 p0 = cp[Math.Max(i - 1, 0)], p1 = cp[i], p2 = cp[i + 1], p3 = cp[Math.Min(i + 2, cp.Length - 1)];
            float len = (p2 - p1).Length(); int m = Math.Max(2, (int)(len * per));
            for (int s = 0; s < m; s++) { float t = s / (float)m; o.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)); }
        }
        o.Add(cp[^1]);
        var r = new List<Vector2>();
        for (int i = 0; i < o.Count; i++) { var n = KN(o, i); r.Add(o[i] + n * ((W3Fbm(o[i].X * 1.3f + seed, o[i].Y * 1.3f) - 0.5f) * jag + (W3N(o[i].X * 5, o[i].Y * 5 + seed) - 0.5f) * jag * 0.25f)); }
        return r;
    }
    static Vector2 KN(List<Vector2> o, int i) { var t = o[Math.Min(i + 1, o.Count - 1)] - o[Math.Max(i - 1, 0)]; return new Vector2(-t.Y, t.X).Normalized(); }

    /// A cliff down from a rim line: near-vertical faces with ledges stepping out (sign +1 along the normal, -1 against).
    static ArrayMesh KWall(List<Vector2> pts, float depth, float sign)
    {
        int nu = pts.Count - 1, nv = 40;
        var ns = new Vector2[pts.Count]; for (int i = 0; i < pts.Count; i++) ns[i] = KN(pts, i);
        return XSheet((u, v) =>
        {
            int i = (int)MathF.Round(u * nu); float k = MathF.Floor(v * 4.5f), f = v * 4.5f - k;
            float off = 0.15f * (k + Mathf.SmoothStep(0.8f, 1f, f)) * sign;
            return new Vector3(pts[i].X + ns[i].X * off, -depth * v, pts[i].Y + ns[i].Y * off);
        }, nu, nv);
    }

    static bool KIn(List<Vector2> poly, Vector2 q)
    {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if ((poly[i].Y > q.Y) != (poly[j].Y > q.Y) && q.X < (poly[j].X - poly[i].X) * (q.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) c = !c;
        return c;
    }

    /// A juniper: a short twisted trunk, two or three crooked limbs, dense dark tufts at their ends.
    static void KJuniper(NK k, Vector3 p, float h, Random r)
    {
        var lean = new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized() * h * 0.3f;
        var tr = DBez(p, p + Vector3.Up * h * 0.25f + lean * 0.8f, p + Vector3.Up * h * 0.45f - lean * 0.3f, p + Vector3.Up * h * 0.6f + lean, 10);
        NTube(k, tr, t => h * 0.06f * (1 - t * 0.6f) + 0.006f, 7);
        int nb = 2 + r.Next(2);
        for (int b = 0; b < nb; b++)
        {
            var s = tr[r.Next(tr.Count / 2, tr.Count)]; float a = Rf(r, 0, Mathf.Tau); var d = new Vector3(MathF.Cos(a), Rf(r, 0.3f, 0.8f), MathF.Sin(a)).Normalized();
            var e = s + d * h * Rf(r, 0.3f, 0.45f);
            NTube(k, DBez(s, s + d * h * 0.15f + Vector3.Up * 0.02f, e - Vector3.Up * h * 0.05f, e, 6), t => h * 0.025f * (1 - t * 0.6f) + 0.003f, 5);
            NClumps(k, e + Vector3.Up * h * 0.05f, h * 0.17f, 5, r);
        }
        NClumps(k, tr[^1] + Vector3.Up * h * 0.08f, h * 0.2f, 6, r);
    }

    /// The canyon (refs: New folder/canyon 13-15): the table out on a shelf of pale slickrock at the rim, sheer layered
    /// cliffs dropping away on the right and behind to a turquoise river far below, the far walls of the gorge across;
    /// on your left a tall layered butte rising out of the depths, a rope bridge to it; junipers, boulders and a cairn
    /// on the land at your left, rain pools on the rock; hawks wheeling below the rim, haze drifting in the gorge.
    void CCanyon(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f); const float D = 2.4f;
        var rim = KPath(new Vector2[] { new(3.0f, 9f), new(3.5f, 5.2f), new(4.35f, 3.4f), new(4.85f, 2.0f), new(4.95f, 0f), new(4.9f, -2.2f), new(4.55f, -3.6f), new(3.0f, -4.0f), new(0f, -3.95f),
                                        new(-2.8f, -4.0f), new(-3.9f, -3.6f), new(-4.45f, -2.6f), new(-4.5f, -1.5f), new(-4.75f, -0.75f), new(-5.6f, -0.5f), new(-7.2f, -0.6f), new(-12f, -0.8f) }, 9, 0.3f, 1.3f);
        var far = KPath(new Vector2[] { new(7.3f, 9f), new(7.6f, 4f), new(7.9f, 1f), new(7.9f, -2f), new(7.4f, -4.8f), new(5.2f, -6.8f), new(0f, -7.1f), new(-4.4f, -7.0f), new(-7.6f, -5.6f), new(-8.6f, -3.6f), new(-9.0f, -2.6f), new(-12f, -2.9f) }, 6, 0.4f, 4.1f);
        var cliffM = Shade(KCliffShader, ("top_y", LG), ("depth", D));
        DAdd(grp, KWall(rim, D, 1), cliffM);
        DAdd(grp, KWall(far, D, -1), cliffM);
        // the shelf's top and the far tableland: slickrock, cullable both ways
        var topM = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + CStreetBody, ("mode", 40), ("stone", Hx("#dcc6a2")), ("wet_amt", -1f));
        {
            var poly = new List<Vector2>(rim) { new(-12f, 10f), new(3.0f, 10f) };
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var c = new Vector3(-3f, 0, 4f);
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; foreach (var v in new[] { c, new Vector3(b.X, 0, b.Y), new Vector3(a.X, 0, a.Y) }) { st.SetNormal(Vector3.Up); st.AddVertex(v); } }
            DAdd(grp, st.Commit(), topM);
            var ft = new SurfaceTool(); ft.Begin(Mesh.PrimitiveType.Triangles);
            for (int i = 0; i < far.Count - 1; i++)
            {
                var n0 = KN(far, i) * 14; var n1 = KN(far, i + 1) * 14;
                Vector3 a = new(far[i].X, 0, far[i].Y), b = new(far[i + 1].X, 0, far[i + 1].Y), a2 = a + new Vector3(n0.X, 0, n0.Y), b2 = b + new Vector3(n1.X, 0, n1.Y);
                foreach (var v in new[] { a, b2, b, a, a2, b2 }) { ft.SetNormal(Vector3.Up); ft.AddVertex(v); }
            }
            DAdd(grp, ft.Commit(), topM);
        }
        // broken cap blocks along both rims
        var caps = new List<Transform3D>();
        foreach (var (line, sg) in new[] { (rim, 1f), (far, -1f) })
        {
            float acc = 0;
            for (int i = 1; i < line.Count; i++)
            {
                acc += (line[i] - line[i - 1]).Length(); if (acc < Rf(r, 0.35f, 0.6f)) continue; acc = 0;
                var n = KN(line, i) * sg; var t = line[i] - line[i - 1]; float s = Rf(r, 0.14f, 0.3f), h = Rf(r, 0.04f, 0.1f); bool fallen = r.NextDouble() < 0.25;
                var q = line[i] + n * Rf(r, -0.02f, 0.08f) + (fallen ? n * 0.12f : Vector2.Zero);
                caps.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X) + Rf(r, -0.2f, 0.2f)) * Basis.FromScale(new Vector3(s, h, s * Rf(r, 0.6f, 1f))), new Vector3(q.X, h / 2 - (fallen ? 0.06f : 0.02f), q.Y)));
            }
        }
        // the gorge floor, the river, haze
        Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(44, 34) }, MaterialOverride = Shade(CStreetShader, ("mode", 7), ("stone", Hx("#8a7462")), ("wet_amt", -1f)), Position = new Vector3(0, LG - D, -3) }, world);
        var river = KPath(new Vector2[] { new(5.9f, 9f), new(6.3f, 4.5f), new(6.6f, 1.5f), new(6.7f, -1.5f), new(6.3f, -4.7f), new(4f, -5.6f), new(0f, -5.7f), new(-4f, -5.5f), new(-6.3f, -4.6f), new(-7.1f, -2.8f), new(-8f, -1.9f), new(-12f, -2.0f) }, 6, 0.2f, 7f);
        CRibbon(river, 0.42f, LG - D + 0.02f, Shade(RWaterShader, ("ribbon", true), ("flow", 0.6f), ("deep", Hx("#1a7a8a")), ("shallow", Hx("#6ad0d0"))));
        var haze = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float seed = 0.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() { float n = w3fbm(wp.xz * 0.35 + vec2(TIME * 0.03, seed)); ALBEDO = vec3(0.72, 0.76, 0.9); ALPHA = smoothstep(0.45, 0.8, n) * 0.1; }");
        foreach (var (y, s) in new[] { (-1.4f, 0f), (-2.4f, 3f) })
        {
            var hm = (ShaderMaterial)haze.Duplicate(); hm.SetShaderParameter("seed", s);
            Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(44, 34) }, MaterialOverride = hm, Position = new Vector3(0, LG + y, -3), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        }
        // the butte on your left, the rope bridge to it
        var B = new Vector3(-5.6f, 0, -2.05f);
        foreach (var (y0, y1, rd) in new[] { (-D, -1.8f, 1.0f), (-1.8f, -0.6f, 0.88f), (-0.6f, 0.4f, 0.8f), (0.4f, 1.1f, 0.72f), (1.1f, 1.55f, 0.64f), (1.55f, 1.63f, 0.68f) })
            DAdd(grp, new CylinderMesh { TopRadius = rd * 0.97f, BottomRadius = rd, Height = y1 - y0, RadialSegments = 32, Rings = 8 }, Shade(KCliffShader, ("top_y", LG), ("depth", D), ("jag", 0.45f))).Position = B + Vector3.Up * (y0 + y1) / 2;
        var nk = new NK(); var planks = new List<Transform3D>();
        nk.Rock.AddRange(caps);
        {
            Vector3 a = new(-4.4f, 0.02f, -1.95f), b = new(-4.96f, 0.02f, -1.95f);
            for (int i = 0; i <= 7; i++) { float t = i / 7f; var p = a.Lerp(b, t) - Vector3.Up * MathF.Sin(t * MathF.PI) * 0.05f; planks.Add(new Transform3D(new Basis(Vector3.Right, 0) * Basis.FromScale(new Vector3(0.06f, 0.015f, 0.26f)), p)); }
            foreach (int s in new[] { -1, 1 })
            {
                var o = new Vector3(0, 0, s * 0.14f);
                foreach (var e in new[] { a, b }) nk.Wood.Add(HStick(e + o - Vector3.Up * 0.02f, e + o + Vector3.Up * 0.2f, 0.012f));
                DAdd(grp, DTube(DBez(a + o + Vector3.Up * 0.18f, a.Lerp(b, 0.33f) + o + Vector3.Up * 0.12f, a.Lerp(b, 0.66f) + o + Vector3.Up * 0.12f, b + o + Vector3.Up * 0.18f, 10), _ => 0.006f, 5), W3M(Hx("#8a7050"), 0.9f));
            }
        }
        W3Many(grp, new BoxMesh { Size = Vector3.One }, W3M(Hx("#6a5038"), 0.85f), planks);
        KJuniper(nk, B + new Vector3(0.15f, 1.63f, 0.1f), 0.45f, r); KJuniper(nk, B + new Vector3(-0.25f, 1.63f, -0.2f), 0.35f, r);
        // the land at your left: boulders, junipers, a cairn, dry grass; junipers and pools along the rim
        foreach (var (x, z, s) in new[] { (-5.6f, 1.2f, 0.55f), (-6.0f, 2.6f, 0.7f), (-5.0f, 4.2f, 0.5f), (-4.9f, 0.4f, 0.35f), (-2.6f, 4.5f, 0.3f), (-6.4f, 4.0f, 0.6f) })
            nk.Rock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s, s * 0.6f, s * 0.8f)), new Vector3(x, s * 0.2f, z)));
        foreach (var (x, z, h) in new[] { (-5.1f, 2.0f, 0.9f), (-4.8f, 3.6f, 0.75f), (-3.1f, 4.3f, 0.5f), (4.5f, -1.2f, 0.45f), (2.3f, -3.65f, 0.4f), (-1.6f, -3.7f, 0.42f), (3.9f, 2.9f, 0.5f), (-4.0f, -3.2f, 0.4f) })
            KJuniper(nk, new Vector3(x, 0, z), h, r);
        for (int i = 0; i < 6; i++) nk.Rock.Add(new Transform3D(new Basis(Vector3.Up, i * 1.1f) * Basis.FromScale(new Vector3(0.16f - i * 0.018f, 0.06f, 0.13f - i * 0.015f)), new Vector3(-3.7f, 0.03f + i * 0.055f, 4.05f)));
        var inner = new List<Vector2>(); for (int i = 0; i < rim.Count; i++) inner.Add(rim[i] - KN(rim, i) * 0.15f);
        inner.Add(new(-12f, 10f)); inner.Add(new(3.0f, 10f));
        for (int i = 0, tries = 0; i < 55 && tries < 3000; tries++)
        {
            var q = new Vector2(Rf(r, -7.5f, 5.2f), Rf(r, -4.0f, 5.2f));
            if (SEd(q.X, q.Y, ell.X, ell.Y) < 1.04f || !KIn(inner, q)) continue;
            for (int j = 0; j < 7; j++) nk.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.35f, 0.35f)) * Basis.FromScale(new Vector3(0.7f, Rf(r, 0.12f, 0.22f), 1)), new Vector3(q.X + Rf(r, -0.05f, 0.05f), 0, q.Y + Rf(r, -0.05f, 0.05f))));
            i++;
        }
        foreach (var (x, z, sx, sz) in new[] { (-3.0f, -3.45f, 0.5f, 0.28f), (1.3f, -3.55f, 0.38f, 0.22f), (4.55f, -2.3f, 0.22f, 0.4f), (-4.1f, 2.2f, 0.3f, 0.45f) })
            DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.004f, RadialSegments = 24 }, Shade(RWaterShader, ("deep", Hx("#3a4a78")), ("shallow", Hx("#8a9cc4"))), false).Transform = new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(sx * 0.8f, 1, sz * 0.8f)), new Vector3(x, 0.004f, z));
        NCommit(nk, grp, "#4e5e3a", "#3e5034", bark: "#6a5a48", rock: "#c8b090", moss: "#8a8a5a", grassRoot: "#8a7040", grassTip: "#e0c888", wind: 1.2f);
        // hawks wheeling below the rim, one high by the butte; dust on the wind
        XBirds(grp, new Vector3(6.2f, -0.8f, 1.6f), 2, 0.8f, Hx("#3a2c22"), r, 0.9f, false, 3);
        XBirds(grp, new Vector3(-4.3f, 2.0f, -3.0f), 1, 1.0f, Hx("#4a3624"), r, 1.0f, false, 3);
        W3Particles(2, new Color(0.9f, 0.8f, 0.62f, 0.35f), 120, 4f, 1.0f, 0.025f, LG, LG + 0.4f, 0, new Vector3(1, 0.05f, -0.2f), Vector2.Zero, new Vector2(6f, 4.5f));
        CLand(40, "#dcc6a2", 40, "#dcc6a2", ell, 40, "#d4bc98", false);
    }

    // ---------------------------------------------------------------- Acidic Downpour

    /// Acid-eaten stone, mapped from the world: coursed blocks (`block` 1) or plain rock, honeycomb pits eaten in
    /// patches with violet light deep in some, green-yellow scum in the joints, violet acid running down the faces
    /// (`drip`), `vein` glowing in seams (the golem's green), `lump` swelling round meshes into rock.
    const string AStoneShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 base : source_color = vec3(0.4, 0.38, 0.44);
uniform float block = 1.0;
uniform float lump = 0.0;
uniform float pits = 1.0;
uniform float drip = 1.0;
uniform vec3 glow : source_color = vec3(0.72, 0.22, 1.0);
uniform vec3 scum : source_color = vec3(0.52, 0.58, 0.16);
uniform vec3 vein : source_color = vec3(0.2, 1.0, 0.5);
uniform float vein_amt = 0.0;
uniform float facet = 0.0;
varying vec3 wp; varying vec3 wn;
void vertex() {
  if (lump > 0.0) {
    vec2 sd = MODEL_MATRIX[3].xz * 2.3;
    float n = w3fbm(VERTEX.xz * 2.0 + VERTEX.y * 1.5 + sd) * 0.65 + w3fbm(VERTEX.xy * 3.3 - VERTEX.z * 1.1 + sd.yx) * 0.35;
    VERTEX += NORMAL * (mix(n, floor(n * 5.0) / 5.0, 0.6) - 0.5) * lump;
  }
  wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
void fragment() {
  if (facet > 0.5) {
    vec3 vn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
    vec3 fn = normalize(cross(dFdx(wp), dFdy(wp))); if (dot(fn, vn) < 0.0) fn = -fn;
    NORMAL = normalize((VIEW_MATRIX * vec4(fn, 0.0)).xyz);
  }
  vec3 nw = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  bool top = nw.y > 0.7;
  vec2 uv = top ? wp.xz : (abs(nw.x) > abs(nw.z) ? wp.zy : wp.xy);
  vec2 w = uv + (vec2(w3n(uv * 6.0), w3n(uv * 6.0 + 9.0)) - 0.5) * 0.03;
  vec2 sz = vec2(0.18, 0.09);
  float row = floor(w.y / sz.y); vec2 q = vec2(w.x / (sz.x * (0.75 + 0.5 * w3h(vec2(row, 1.0)))) + w3h(vec2(row, 2.0)) * 5.0, w.y / sz.y);
  vec2 cell = floor(q), f = fract(q);
  float j = smoothstep(0.0, 0.07, min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y)));
  float k = block;
  vec3 c = base * mix(1.0, 0.75 + 0.4 * w3h(cell), k) * (0.78 + 0.34 * w3fbm(uv * 9.0 + cell * k)) * mix(1.0, mix(0.35, 1.0, j), k);
  c *= 0.88 + 0.16 * w3n(uv * 80.0);
  vec2 g = uv * 16.0; vec2 gi = floor(g), gf = fract(g) - 0.5;
  vec2 o = (vec2(w3h(gi), w3h(gi + 3.1)) - 0.5) * 0.4;
  float rr = 0.16 + 0.22 * w3h(gi + 7.0), dd = length(gf - o);
  float on = step(0.3, w3h(gi + 1.7)) * smoothstep(0.42, 0.62, w3fbm(uv * 1.6 + 5.0)) * pits;
  float hole = smoothstep(rr, rr - 0.07, dd) * on;
  float rim = smoothstep(rr + 0.08, rr, dd) * (1.0 - hole) * on;
  c *= 1.0 + rim * 0.3;
  c = mix(c, vec3(0.03, 0.02, 0.04), hole * 0.92);
  vec3 em = glow * hole * smoothstep(rr * 0.8, 0.0, dd) * 0.35 * step(0.6, w3h(gi + 9.0));
  float sc = clamp(smoothstep(0.56, 0.74, w3fbm(uv * 3.0 + 11.0)) + (1.0 - j) * k * 0.5 * smoothstep(0.5, 0.7, w3n(uv * 14.0)), 0.0, 1.0);
  c = mix(c, scum * (0.7 + 0.5 * w3n(uv * 40.0)), sc * 0.6);
  if (!top && drip > 0.0) {
    float cn = w3n(vec2(uv.x * 22.0, 1.0));
    float s = smoothstep(0.7, 0.8, cn) * smoothstep(0.35, 0.7, w3n(vec2(uv.x * 22.0, uv.y * 1.5 + 3.0)));
    float flow = 0.5 + 0.5 * sin(uv.y * 40.0 + TIME * 4.0 + cn * 30.0);
    c = mix(c, glow * 0.3, s * 0.6 * drip);
    em += glow * s * (0.2 + 0.35 * flow) * drip;
  }
  if (vein_amt > 0.0) {
    float vn = smoothstep(0.03, 0.0, abs(w3fbm(uv * 2.2 + 17.0) - 0.5)) * smoothstep(0.45, 0.6, w3fbm(uv * 1.3 + 2.0));
    float pulse = 0.7 + 0.3 * sin(TIME * 1.7 + uv.x * 3.0);
    c = mix(c, vein * 0.3, vn * vein_amt); em += vein * vn * vein_amt * 0.9 * pulse;
  }
  ALBEDO = c; EMISSION = em; ROUGHNESS = mix(0.62, 0.3, sc); SPECULAR = 0.45;
}";

    /// An acid pool on a flat disc (CylinderMesh r 0.5, any scale): swirling violet glow, bubbles swelling and
    /// popping, a ragged lip of green scum.
    const string APoolShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 deep : source_color = vec3(0.1, 0.02, 0.18);
uniform vec3 bright : source_color = vec3(0.55, 0.16, 0.8);
uniform vec3 lip : source_color = vec3(0.3, 0.36, 0.07);
uniform vec3 bub : source_color = vec3(0.7, 0.45, 0.9);
varying vec3 lp; varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float rd = length(lp.xz) * 2.0 + (w3fbm(wp.xz * 4.0) - 0.5) * 0.35;
  if (rd > 1.0) discard;
  float sw = w3fbm(wp.xz * 3.0 + vec2(TIME * 0.08, -TIME * 0.05));
  vec3 c = mix(deep, bright, sw);
  vec2 g = wp.xz * 9.0; vec2 gi = floor(g), gf = fract(g) - 0.5;
  float ph = fract(TIME * 0.35 + w3h(gi));
  float bb = smoothstep(0.03, 0.0, abs(length(gf) - (0.1 + 0.25 * ph))) * step(0.55, w3h(gi + 2.0)) * (1.0 - ph);
  c += bub * bb * 0.5;
  float sc = smoothstep(0.74, 0.95, rd);
  vec3 em = c * 0.42 * (1.0 - sc);
  c = mix(c * 0.25, lip * (0.7 + 0.5 * w3n(wp.xz * 40.0)), sc * 0.9);
  ALBEDO = c; EMISSION = em; ROUGHNESS = mix(0.06, 0.7, sc); SPECULAR = mix(0.9, 0.3, sc);
}";

    /// Acidic Downpour (refs: New folder/acidic 16-18): a ruined quarry court in violet acid rain. The table stands on
    /// pitted flagstones, acid glowing in the joints, rings of rain on the slabs. On your left the card's rock golem,
    /// slumped on its hands and melting: drips running off it, green light in its seams, a pool at its feet, steam
    /// pouring up. Round the court broken walls eaten to honeycomb, a rusted spiked fence, stumps and fallen columns,
    /// bubbling pools with scummed lips, dead black trees; a holed mine cart on its rails at your near left.
    void CAcidic(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f); var R = new Vector2(4.85f, 3.6f);
        List<Transform3D> wall = new(), cap = new(), rubble = new(), drum = new(), rust = new(), golem = new(), teeth = new(), slump = new(), wood = new();
        Transform3D Box(Vector3 c, Vector3 s, float yaw = 0) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(s), c);
        var G = new Vector3(-5.05f, 0, -2.1f);
        bool Near(Vector2 q, Vector2 c, float d) => (q - c).Length() < d;
        bool Golem(Vector2 q) => q.X < -4.1f && q.Y > -3.4f && q.Y < -0.2f;
        // the court's broken wall: honeycombed blocks, pillars with caps; low and gap-toothed in front; a rusted fence on the far half
        {
            int N = 200; float acc = 0; Vector3? lastPier = null;
            for (int i = 0; i < N; i++)
            {
                float a0 = -Mathf.Pi + Mathf.Tau * i / N, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / N;
                var q0 = SE(a0, R.X, R.Y); var q1 = SE(a1, R.X, R.Y); var m = (q0 + q1) / 2; var t = q1 - q0; float L = t.Length();
                float yaw = MathF.Atan2(-t.Y, t.X); var M = new Vector3(m.X, 0, m.Y);
                if (Golem(m)) { lastPier = null; continue; }
                float front = Mathf.Clamp((m.Y - 1.4f) / 1.2f, 0, 1);
                float n = W3Fbm(a0 * 2.2f, 3.1f);
                float h = Mathf.Lerp(0.5f, 0.16f, front) * (0.4f + 1.2f * n);
                if (n < 0.36f) { if (r.NextDouble() < 0.35) rubble.Add(Box(M + Vector3.Up * 0.03f, Vector3.One * Rf(r, 0.05f, 0.11f), Rf(r, 0, 3))); lastPier = null; continue; }
                wall.Add(Box(M + Vector3.Up * h / 2, new Vector3(L + 0.012f, h, 0.2f), yaw));
                acc += L;
                if (acc > 0.95f)
                {
                    acc = 0; float ph = h + Rf(r, 0.14f, 0.3f) * (1 - front * 0.6f);
                    wall.Add(Box(M + Vector3.Up * ph / 2, new Vector3(0.24f, ph, 0.26f), yaw));
                    if (r.NextDouble() < 0.7) cap.Add(Box(M + Vector3.Up * (ph + 0.03f), new Vector3(0.3f, 0.06f, 0.32f), yaw + Rf(r, -0.15f, 0.15f)));
                    else rubble.Add(Box(M + new Vector3(Rf(r, -0.2f, 0.2f), 0.04f, Rf(r, -0.2f, 0.2f)), new Vector3(0.28f, 0.06f, 0.3f), Rf(r, 0, 3)));
                    // the fence between this pier and the last, along the wall top, behind the table and up the sides
                    if (lastPier is { } P0 && front < 0.1f && r.NextDouble() < 0.8)
                    {
                        var P1 = M; var d = P1 - P0; float len = d.Length(); var dn = d / len; float top = Mathf.Min(h, 0.3f) + 0.02f;
                        foreach (float yb in new[] { top + 0.05f, top + 0.26f }) rust.Add(HStick(P0 + Vector3.Up * yb + dn * 0.12f, P1 + Vector3.Up * yb - dn * 0.12f, 0.008f));
                        int nb = (int)(len / 0.07f); float sag = Rf(r, 0, 1) < 0.3f ? Rf(r, 0.05f, 0.14f) : 0;
                        for (int b = 1; b < nb; b++)
                        {
                            if (r.NextDouble() < 0.1) continue;   // eaten through
                            var bp = P0 + dn * (len * b / nb); float bh = 0.32f - sag * MathF.Sin(MathF.PI * b / nb) * 2;
                            rust.Add(HStick(bp + Vector3.Up * top, bp + Vector3.Up * (top + bh), 0.007f));
                            rust.Add(new Transform3D(Basis.FromScale(new Vector3(0.02f, 0.045f, 0.02f)), bp + Vector3.Up * (top + bh + 0.02f)));
                        }
                    }
                    lastPier = M;
                }
            }
        }
        // the golem: slumped forward on its fists, head hung low toward you, melting into a pool
        {
            var Rot = new Basis(Vector3.Up, -0.75f);
            Vector3 P(float x, float y, float z) => G + Rot * new Vector3(x, y, z);
            Transform3D Blob(Vector3 c, Vector3 s, float yaw = 0, float roll = 0) => new(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, roll) * Basis.FromScale(s), c);
            void Ch(Vector3 c, float sz, float sq = 1f) => golem.Add(new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), Rf(r, -1, 1), Rf(r, -1, 1)).Normalized(), Rf(r, 0, 3)) * Basis.FromScale(new Vector3(sz * Rf(r, 0.9f, 1.2f), sz * sq * Rf(r, 0.8f, 1.1f), sz * Rf(r, 0.85f, 1.15f))), c));
            void Limb(Vector3 a, Vector3 b, float sz, int n) { for (int i = 0; i < n; i++) Ch(a.Lerp(b, (i + 0.5f) / n), sz * (1 - 0.15f * i / n)); }
            // half-kneeling, turned toward you and the table: one fist planted, the other arm melted to a stump
            Ch(P(-0.1f, 0.5f, 0f), 0.62f, 0.8f);                                  // hips
            Ch(P(0f, 0.92f, -0.18f), 0.62f); Ch(P(0f, 0.92f, 0.18f), 0.6f);       // belly
            Ch(P(0.03f, 1.33f, -0.26f), 0.6f); Ch(P(0.03f, 1.33f, 0.26f), 0.62f); // chest
            Ch(P(-0.15f, 1.4f, 0f), 0.55f);                                       // back
            Ch(P(-0.02f, 1.62f, -0.45f), 0.42f); Ch(P(-0.02f, 1.64f, 0.47f), 0.44f);   // shoulders
            golem.Add(new Transform3D(Rot * new Basis(Vector3.Back, -0.25f) * Basis.FromScale(new Vector3(0.44f, 0.4f, 0.42f)), P(0.18f, 1.74f, 0f)));   // head
            golem.Add(new Transform3D(Rot * new Basis(Vector3.Back, -0.1f) * Basis.FromScale(new Vector3(0.24f, 0.12f, 0.46f)), P(0.3f, 1.88f, 0f)));  // brow
            golem.Add(new Transform3D(Rot * Basis.FromScale(new Vector3(0.24f, 0.13f, 0.32f)), P(0.3f, 1.56f, 0f)));                                 // jaw
            Limb(P(0.05f, 1.5f, 0.58f), P(0.36f, 0.88f, 0.76f), 0.3f, 3);          // planted arm
            Limb(P(0.38f, 0.84f, 0.76f), P(0.62f, 0.2f, 0.76f), 0.26f, 3);
            Ch(P(0.68f, 0.12f, 0.76f), 0.38f, 0.6f);                               // fist on the ground
            for (int f = 0; f < 3; f++) Ch(P(0.88f, 0.05f, 0.76f + (f - 1) * 0.1f), 0.12f, 0.7f);
            Limb(P(0.03f, 1.48f, -0.6f), P(0.16f, 0.98f, -0.74f), 0.27f, 2);      // the melted arm, ending in a dripping stump
            Ch(P(0.2f, 0.85f, -0.76f), 0.18f, 1.4f);
            Limb(P(-0.08f, 0.45f, -0.3f), P(0.42f, 0.18f, -0.32f), 0.32f, 2);     // kneeling leg: knee on the ground
            Limb(P(0.38f, 0.1f, -0.35f), P(-0.45f, 0.08f, -0.38f), 0.22f, 3);
            Limb(P(-0.08f, 0.5f, 0.3f), P(0.36f, 0.52f, 0.36f), 0.3f, 2);        // raised knee
            Limb(P(0.38f, 0.5f, 0.38f), P(0.4f, 0.06f, 0.4f), 0.24f, 2);
            for (int i = 0; i < 7; i++) teeth.Add(new Transform3D(Rot * new Basis(Vector3.Up, Rf(r, -0.2f, 0.2f)) * Basis.FromScale(new Vector3(0.03f, 0.04f, 0.028f)), P(0.43f, 1.6f, -0.12f + i * 0.04f)));
            // slumped melt round its base and lumps fallen off it
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.Tau / 10 + Rf(r, -0.2f, 0.2f), d = Rf(r, 0.55f, 0.85f);
                slump.Add(Blob(G + new Vector3(MathF.Cos(a) * d, 0.03f, MathF.Sin(a) * d * 0.8f), new Vector3(Rf(r, 0.3f, 0.55f), Rf(r, 0.06f, 0.14f), Rf(r, 0.25f, 0.45f)), a));
            }
            for (int i = 0; i < 5; i++) slump.Add(Blob(G + new Vector3(Rf(r, 0.2f, 1.2f), 0.04f, Rf(r, -0.4f, 1.0f)), Vector3.One * Rf(r, 0.1f, 0.22f), Rf(r, 0, 3)));
            var pool = DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.004f, RadialSegments = 40 }, Shade(APoolShader), false);
            pool.Transform = new Transform3D(new Basis(Vector3.Up, 0.2f) * Basis.FromScale(new Vector3(2.0f, 1, 1.7f)), G + new Vector3(0.45f, 0.006f, 0.3f));
            DLight(G + new Vector3(1.2f, 0.5f, 0), Hx("#b04aff"), 1.4f, 2.4f, true);
            DLight(G + new Vector3(0.6f, 1.3f, 0.3f), Hx("#4aff8a"), 0.25f, 1.4f, true);
            foreach (var (dx, dy, dz, n) in new[] { (0.1f, 1.9f, 0.1f, 40), (0.5f, 1.2f, -0.2f, 30), (0.9f, 0.1f, 0.8f, 20), (0.6f, 0.1f, -0.3f, 20), (-0.2f, 1.4f, -0.4f, 25) })
                W3Particles(0, new Color(0.78f, 0.6f, 1f, 0.16f), n, 3.2f, 0.28f, 0.22f, LG + dy, LG + dy + 0.1f, 0, Vector3.Up, new Vector2(G.X + dx, G.Z + dz), new Vector2(0.3f, 0.3f));
        }
        // acid pools round the court, steam off them, a violet glow
        var pools = new[] { (-3.6f, 3.55f, 0.9f, 0.5f), (4.6f, 2.5f, 0.7f, 1.1f), (3.2f, -3.75f, 1.0f, 0.45f), (-2.0f, -3.8f, 0.7f, 0.4f), (5.4f, -1.6f, 0.6f, 0.9f), (-4.7f, 1.6f, 0.5f, 0.8f) };
        foreach (var (x, z, sx, sz) in pools)
        {
            DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.004f, RadialSegments = 32 }, Shade(APoolShader), false).Transform = new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(sx, 1, sz)), new Vector3(x, 0.005f, z));
            for (int i = 0; i < 6; i++) { float a = Rf(r, 0, Mathf.Tau); slump.Add(new Transform3D(new Basis(Vector3.Up, a) * Basis.FromScale(new Vector3(Rf(r, 0.08f, 0.18f), Rf(r, 0.04f, 0.1f), Rf(r, 0.06f, 0.14f))), new Vector3(x + MathF.Cos(a) * sx * 0.48f, 0.02f, z + MathF.Sin(a) * sz * 0.48f))); }
            W3Particles(0, new Color(0.75f, 0.55f, 1f, 0.12f), 14, 3f, 0.22f, 0.2f, LG + 0.02f, LG + 0.08f, 0, Vector3.Up, new Vector2(x, z), new Vector2(sx * 0.3f, sz * 0.3f));
            DLight(new Vector3(x, 0.25f, z), Hx("#a040ff"), 0.5f, 1.1f);
        }
        // fallen columns and stumps, eaten through; rubble
        for (int i = 0, tries = 0; i < 11 && tries < 200; tries++)
        {
            float a = Rf(r, -Mathf.Pi, Mathf.Pi); var q = SE(a, ell.X + 0.28f, ell.Y + 0.25f);
            if (Golem(q) || pools.Any(p => Near(q, new Vector2(p.Item1, p.Item2), 0.6f))) continue;
            float rd = Rf(r, 0.07f, 0.1f);
            if (r.NextDouble() < 0.35 && q.Y < 1.5f) drum.Add(HStick(new Vector3(q.X, 0, q.Y), new Vector3(q.X, Rf(r, 0.25f, 0.55f), q.Y), rd));
            else { var t3 = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)).Rotated(Vector3.Up, Rf(r, -0.6f, 0.6f)); float L = Rf(r, 0.3f, 0.6f); var c3 = new Vector3(q.X, rd, q.Y); drum.Add(HStick(c3 - t3 * L / 2, c3 + t3 * L / 2, rd)); }
            for (int j = 0; j < 5; j++) rubble.Add(Box(new Vector3(q.X + Rf(r, -0.25f, 0.25f), 0.025f, q.Y + Rf(r, -0.25f, 0.25f)), Vector3.One * Rf(r, 0.03f, 0.07f), Rf(r, 0, 3)));
            i++;
        }
        // in the band round the table: rubble heaps, spilled blocks, small acid puddles, a few wall stubs
        for (int i = 0, tries = 0; i < 26 && tries < 3000; tries++)
        {
            var q = new Vector2(Rf(r, -R.X, R.X), Rf(r, -R.Y, R.Y));
            float se = SEd(q.X, q.Y, ell.X, ell.Y);
            if (se < 0.93f || SEd(q.X, q.Y, R.X - 0.2f, R.Y - 0.2f) > 1f || Golem(q) || pools.Any(p => Near(q, new Vector2(p.Item1, p.Item2), 0.55f))) continue;
            var c3 = new Vector3(q.X, 0, q.Y); int kind = r.Next(4);
            if (kind == 0) { DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.004f, RadialSegments = 24 }, Shade(APoolShader), false).Transform = new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(Rf(r, 0.2f, 0.4f), 1, Rf(r, 0.15f, 0.3f))), c3 + Vector3.Up * 0.005f); }
            else if (kind == 1 && q.Y < 1.8f) { float h = Rf(r, 0.15f, 0.35f); wall.Add(Box(c3 + Vector3.Up * h / 2, new Vector3(Rf(r, 0.25f, 0.5f), h, 0.16f), Rf(r, 0, 3))); }
            for (int j = 0; j < 6; j++) { float sz = Rf(r, 0.03f, 0.09f); rubble.Add(Box(c3 + new Vector3(Rf(r, -0.2f, 0.2f), sz * 0.4f, Rf(r, -0.2f, 0.2f)), Vector3.One * sz, Rf(r, 0, 3))); }
            i++;
        }
        // beyond the wall: broken arcade behind, boulders, dead trees
        var nk = new NK(); var perch = new List<Vector3>();
        var archM = Shade(AStoneShader, ("base", Hx("#6a6274")), ("block", 1f), ("drip", 0.6f));
        foreach (float x in new[] { -2.4f, -1.2f, 0f, 1.2f })
        {
            if (x == -1.2f) { rubble.Add(Box(new Vector3(x, 0.05f, -4.45f), new Vector3(0.3f, 0.1f, 0.3f), 0.4f)); continue; }
            foreach (int s in new[] { -1, 1 }) wall.Add(Box(new Vector3(x + s * 0.4f, 0.42f, -4.45f), new Vector3(0.16f, 0.84f, 0.2f)));
            KArch(grp, archM, new Vector3(x, 0, -4.45f), Vector3.Right, 0.8f, 0.84f, 0.07f);
        }
        foreach (var (x, z, h) in new[] { (-5.3f, 2.9f, 0.9f), (5.5f, 0.6f, 0.8f), (-3.2f, -4.3f, 0.7f), (2.6f, -4.4f, 0.75f), (5.2f, 3.3f, 0.6f), (-5.6f, 0.4f, 0.7f) })
            JGnarl(nk, new Vector3(x, 0, z), h, r, new Vector3(Rf(r, -0.3f, 0.3f), 0, Rf(r, -0.3f, 0.3f)), perch);
        for (int i = 0, tries = 0; i < 40 && tries < 2000; tries++)
        {
            var q = new Vector2(Rf(r, -7.5f, 6.5f), Rf(r, -5.2f, 5.0f));
            float sd = SEd(q.X, q.Y, R.X + 0.3f, R.Y + 0.3f);
            if (sd < 1f || Golem(q) || (q.Y > 3.6f && q.X > -3)) continue;
            float s = Rf(r, 0.15f, 0.5f) * Mathf.Clamp(sd - 0.9f, 0.3f, 1.2f);
            slump.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.3f, s * 0.7f, s)), new Vector3(q.X, s * 0.15f, q.Y)));
            i++;
        }
        // the mine cart on its rails at your near left, holed and rusting, half full of dissolving ore
        {
            var C = new Vector3(-4.35f, 0, 3.75f); var dir = new Vector3(1, 0, -0.35f).Normalized(); var side = dir.Cross(Vector3.Up);
            for (float s = -1.4f; s <= 1.0f; s += 0.11f) wood.Add(Box(C + dir * s + Vector3.Up * 0.01f, new Vector3(0.05f, 0.02f, 0.3f), MathF.Atan2(-dir.Z, dir.X)));
            foreach (int sd in new[] { -1, 1 }) rust.Add(HStick(C - dir * 1.45f + side * sd * 0.1f + Vector3.Up * 0.03f, C + dir * 1.05f + side * sd * 0.1f + Vector3.Up * 0.03f, 0.01f));
            float yaw = MathF.Atan2(-dir.Z, dir.X); var cc = C + dir * 0.1f;
            rust.Add(Box(cc + Vector3.Up * 0.09f, new Vector3(0.36f, 0.02f, 0.24f), yaw));
            foreach (int sd in new[] { -1, 1 })
            {
                rust.Add(Box(cc + side * sd * 0.13f + Vector3.Up * 0.17f, new Vector3(0.4f, 0.16f, 0.015f), yaw));
                rust.Add(Box(cc + dir * sd * 0.19f + Vector3.Up * 0.17f, new Vector3(0.015f, 0.16f, 0.26f), yaw));
                foreach (int e in new[] { -1, 1 }) DAdd(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.02f, RadialSegments = 14 }, W3M(Hx("#3a2418"), 0.6f, 0.5f)).Transform = new Transform3D(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.Pi / 2), cc + dir * e * 0.12f + side * sd * 0.1f + Vector3.Up * 0.05f);
            }
            for (int i = 0; i < 7; i++) slump.Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.06f, 0.1f)), cc + new Vector3(Rf(r, -0.1f, 0.1f), 0.24f, Rf(r, -0.06f, 0.06f))));
        }
        // commit
        var box = new BoxMesh { Size = Vector3.One }; var chunk = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 9, Rings = 5 };
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#56505e")), ("block", 1f), ("drip", 0.45f)), wall);
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#5e5868")), ("block", 0f), ("drip", 0.5f)), cap);
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#504a58")), ("block", 0f), ("drip", 0f)), rubble);
        W3Many(grp, chunk, Shade(AStoneShader, ("base", Hx("#5a5660")), ("block", 0f), ("lump", 0.32f), ("facet", 1f), ("drip", 0.6f), ("vein_amt", 1f)), golem);
        W3Many(grp, chunk, Shade(AStoneShader, ("base", Hx("#4a4650")), ("block", 0f), ("lump", 0.3f), ("facet", 1f), ("drip", 0.3f)), slump);
        W3Many(grp, box, W3M(Hx("#d8d4c8"), 0.5f), teeth);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20, Rings = 1 }, Shade(AStoneShader, ("base", Hx("#6a6472")), ("block", 0f)), drum);
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#6a3a22")), ("block", 0f), ("pits", 0.5f), ("scum", Hx("#a05a2a")), ("drip", 0f)), rust);
        W3Many(grp, box, W3M(Hx("#2e221c"), 0.9f), wood);
        NCommit(nk, grp, "#3a3a2a", "#3a3a2a", bark: "#1e1a1e", moss: "#4a5a1a");
        // violet rain, steam drifting
        W3Particles(1, new Color(0.78f, 0.55f, 1f, 0.45f), 2200, 0.75f, 5.5f, 0.011f, CG, 2.6f, 16f, new Vector3(0.12f, -1, 0.05f), new Vector2(0, -0.8f), new Vector2(8.5f, 6f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
        W3Particles(2, new Color(0.7f, 0.55f, 0.95f, 0.1f), 60, 6f, 0.15f, 0.5f, LG + 0.1f, LG + 0.6f, 0, new Vector3(1, 0.1f, 0), Vector2.Zero, new Vector2(6f, 4.5f));
        CLand(41, "#4e4858", 41, "#5c5666", ell, 41, "#4e4858", true, 1f, Hx("#b04aff"));
    }

    // ---------------------------------------------------------------- Array of Revealing Light

    /// Carved slate with inlaid glyphs: coursed blocks (`block` 1) or plain dressed stone, and on the sides a grid of
    /// panels, some (`glyphs`) carrying a cut sign (diamond, eye, rod) that glows `rune` and breathes.
    const string ARuneShader = "shader_type spatial;\n" + W3Noise + @"
uniform vec3 base : source_color = vec3(0.22, 0.24, 0.3);
uniform vec3 rune : source_color = vec3(0.3, 0.6, 1.0);
uniform float glyphs = 0.3;
uniform float block = 1.0;
varying vec3 wp; varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz); }
void fragment() {
  bool top = wn.y > 0.7;
  vec2 uv = top ? wp.xz : (abs(wn.x) > abs(wn.z) ? wp.zy : wp.xy);
  vec2 sz = vec2(0.2, 0.1);
  float row = floor(uv.y / sz.y); vec2 q = vec2(uv.x / (sz.x * (0.8 + 0.4 * w3h(vec2(row, 1.0)))) + w3h(vec2(row, 2.0)) * 5.0, uv.y / sz.y);
  vec2 cell = floor(q), f = fract(q);
  float j = smoothstep(0.0, 0.06, min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y)));
  vec3 c = base * mix(1.0, 0.8 + 0.35 * w3h(cell), block) * (0.84 + 0.26 * w3fbm(uv * 8.0 + cell * block)) * mix(1.0, mix(0.4, 1.0, j), block);
  c *= 0.9 + 0.14 * w3n(uv * 90.0);
  c = mix(c, vec3(0.3, 0.36, 0.22) * (0.7 + 0.4 * w3n(uv * 30.0)), smoothstep(0.66, 0.8, w3fbm(uv * 3.0 + 4.0)) * (top ? 0.5 : 0.25));
  vec3 em = vec3(0.0);
  if (!top && glyphs > 0.0) {
    vec2 gs = vec2(0.16, 0.22); vec2 gc = floor(uv / gs); vec2 gq = (fract(uv / gs) - 0.5) * gs; vec2 a = abs(gq);
    if (w3h(gc + 11.0) < glyphs) {
      float k = w3h(gc + 12.0), d;
      if (k < 0.34) d = min(abs(a.x + a.y * 0.6 - 0.045), length(gq) - 0.008);
      else if (k < 0.67) d = min(abs(length(gq * vec2(1.0, 2.0)) - 0.05), length(gq) - 0.013);
      else d = min(max(a.x, a.y - 0.075), max(abs(gq.y - 0.03), a.x - 0.038));
      float ln = smoothstep(0.007, 0.002, d);
      float pulse = 0.65 + 0.35 * sin(TIME * 1.4 + w3h(gc + 13.0) * 6.2832);
      c = mix(c * (1.0 - ln * 0.5), rune * 0.4, ln * 0.6); em += rune * ln * 1.6 * pulse;
    }
  }
  ALBEDO = c; EMISSION = em; ROUGHNESS = 0.6; SPECULAR = 0.45;
}";

    /// A weapon rack on two posts: spears and a club leaning on the rail, a round shield at its foot.
    void ARack(List<Transform3D> wood, List<Transform3D> iron, List<Transform3D> bronze, Vector3 c, float yaw, Random r)
    {
        var t = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw)); var n = t.Cross(Vector3.Up);
        foreach (int s in new[] { -1, 1 }) wood.Add(HStick(c + t * s * 0.22f, c + t * s * 0.22f + Vector3.Up * 0.34f, 0.014f));
        foreach (float y in new[] { 0.1f, 0.3f }) wood.Add(HStick(c - t * 0.24f + Vector3.Up * y, c + t * 0.24f + Vector3.Up * y, 0.01f));
        for (int i = 0; i < 6; i++)
        {
            var foot = c + t * (-0.18f + i * 0.072f) + n * 0.06f; var top = foot + Vector3.Up * Rf(r, 0.5f, 0.6f) - n * 0.08f;
            wood.Add(HStick(foot, top, i == 2 ? 0.016f : 0.006f));
            if (i != 2) iron.Add(new Transform3D(Basis.FromScale(new Vector3(0.016f, 0.06f, 0.016f)), top + Vector3.Up * 0.03f));
        }
        bronze.Add(new Transform3D(new Basis(t, 0.25f) * new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.2f, 0.014f, 0.2f)) * new Basis(Vector3.Up, 0), c + n * 0.16f + Vector3.Up * 0.1f));
    }

    /// Array of Revealing Light (refs: New folder/array 19-21; built from 20): an open-air rune court on a hilltop at
    /// dusk. The table stands on big slabs of dark slate with red and blue light running in their joints in squares and
    /// diamonds, a band of glyphs round the court. A carved parapet rings it, eight pedestals holding blue crystal orbs,
    /// stone lanterns lit warm between them, blue banners on poles. On your left the stepped obelisk, glyphs climbing
    /// it, a ring of blue light turning over its tip; weapon racks of spears and clubs at its foot (the card's
    /// warriors). Beyond the parapet grass, rocks and dark pines.
    void CArray(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f); var R = new Vector2(4.5f, 3.3f);
        List<Transform3D> wall = new(), cap = new(), trim = new(), wood = new(), iron = new(), bronze = new(), orb = new(), bench = new();
        Transform3D Box(Vector3 c, Vector3 s, float yaw = 0) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(s), c);
        var O = new Vector3(-5.2f, 0, -1.45f);
        bool Obel(Vector2 q) => q.X < -4.2f && q.Y > -2.6f && q.Y < -0.3f;
        var j = new JK(); var nk = new NK();
        // the parapet: carved blocks with a coping, posts with glyphs, low along your side
        var orbAt = new List<Vector2>();
        {
            int N = 180; float acc = 0;
            for (int i = 0; i < N; i++)
            {
                float a0 = -Mathf.Pi + Mathf.Tau * i / N, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / N;
                var q0 = SE(a0, R.X, R.Y); var q1 = SE(a1, R.X, R.Y); var m = (q0 + q1) / 2; var t = q1 - q0; float L = t.Length();
                float yaw = MathF.Atan2(-t.Y, t.X); var M = new Vector3(m.X, 0, m.Y);
                if (Obel(m)) continue;
                float front = Mathf.Clamp((m.Y - 1.5f) / 1.2f, 0, 1), h = Mathf.Lerp(0.3f, 0.1f, front);
                wall.Add(Box(M + Vector3.Up * h / 2, new Vector3(L + 0.01f, h, 0.18f), yaw));
                cap.Add(Box(M + Vector3.Up * (h + 0.02f), new Vector3(L + 0.01f, 0.04f, 0.24f), yaw));
                acc += L;
                if (acc > 0.75f) { acc = 0; wall.Add(Box(M + Vector3.Up * (h + 0.08f) / 2, new Vector3(0.16f, h + 0.08f, 0.24f), yaw)); cap.Add(Box(M + Vector3.Up * (h + 0.1f), new Vector3(0.2f, 0.04f, 0.28f), yaw)); }
            }
            // eight orb pedestals: the corners, two behind, one each side
            foreach (float a in new[] { -2.36f, -1.9f, -1.24f, -0.79f, 0f, 0.79f, 2.36f, -Mathf.Pi + 0.55f })
            {
                var q = SE(a, R.X, R.Y); if (Obel(q)) continue; orbAt.Add(q);
                var P = new Vector3(q.X, 0, q.Y); float front = Mathf.Clamp((q.Y - 1.5f) / 1.2f, 0, 1), ph = Mathf.Lerp(0.55f, 0.3f, front);
                wall.Add(Box(P + Vector3.Up * 0.05f, new Vector3(0.5f, 0.1f, 0.5f), a)); wall.Add(Box(P + Vector3.Up * (0.1f + (ph - 0.1f) / 2), new Vector3(0.32f, ph - 0.1f, 0.32f), a));
                cap.Add(Box(P + Vector3.Up * (ph + 0.025f), new Vector3(0.4f, 0.05f, 0.4f), a));
                trim.Add(Box(P + Vector3.Up * (ph + 0.052f), new Vector3(0.3f, 0.01f, 0.3f), a));
                bronze.Add(new Transform3D(Basis.FromScale(new Vector3(0.28f, 0.03f, 0.28f)), P + Vector3.Up * (ph + 0.07f)));
                orb.Add(new Transform3D(new Basis(Vector3.Up, a), P + Vector3.Up * (ph + 0.2f)) * new Transform3D(Basis.FromScale(Vector3.One * 0.26f), Vector3.Zero));
                DLight(P + Vector3.Up * (ph + 0.35f), Hx("#5aa0ff"), 0.9f, 1.6f, true);
            }
            // stone lanterns on the parapet between the orbs, and banners outside
            foreach (float a in new[] { -2.1f, -1.57f, -1.0f, -0.4f, 0.4f, 1.15f, 1.98f, 2.75f })
            {
                var q = SE(a, R.X + 0.05f, R.Y + 0.05f); if (Obel(q)) continue;
                JLantern(j, new Vector3(q.X, q.Y > 1.5f ? 0.14f : 0.34f, q.Y), q.Y > 1.5f ? 0.6f : 0.75f, true, a);
            }
            foreach (float a in new[] { -2.6f, -1.4f, -0.6f, 0.55f })
            {
                var q = SE(a, R.X + 0.45f, R.Y + 0.4f); var P = new Vector3(q.X, 0, q.Y);
                wood.Add(HStick(P, P + Vector3.Up * 1.25f, 0.02f)); wood.Add(HStick(P + new Vector3(-0.16f, 1.2f, 0), P + new Vector3(0.16f, 1.2f, 0), 0.012f));
                bronze.Add(new Transform3D(Basis.FromScale(new Vector3(0.04f, 0.06f, 0.04f)), P + Vector3.Up * 1.28f));
                RBanner(grp, P + new Vector3(0, 1.19f, 0.03f), 0, 0.28f, 0.8f, a * 3);
            }
        }
        // the obelisk on your left: three stepped tiers and a stair down to the court, a tapering shaft cut with glyphs,
        // a ring of blue light turning over its tip
        var obelM = Shade(ARuneShader, ("base", Hx("#3a3e4c")), ("glyphs", 0.55f), ("block", 0f));
        foreach (var (y0, y1, hx, hz) in new[] { (0f, 0.14f, 1.15f, 1.25f), (0.14f, 0.28f, 0.92f, 1.0f), (0.28f, 0.42f, 0.7f, 0.76f) })
        {
            wall.Add(Box(O + Vector3.Up * (y0 + y1) / 2, new Vector3(hx * 2, y1 - y0, hz * 2)));
        }
        for (int s = 0; s < 3; s++) cap.Add(Box(O + new Vector3(1.15f + 0.12f - s * 0.12f + 0.06f, 0.07f + s * 0.14f, 0), new Vector3(0.24f, 0.14f, 0.7f)));
        foreach (int sd in new[] { -1, 1 }) wall.Add(Box(O + new Vector3(1.22f, 0.24f, sd * 0.42f), new Vector3(0.3f, 0.48f, 0.12f)));
        DAdd(grp, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.4f, Height = 1.6f, RadialSegments = 4, Rings = 1 }, obelM).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), O + Vector3.Up * (0.42f + 0.8f));
        DAdd(grp, new CylinderMesh { TopRadius = 0f, BottomRadius = 0.21f, Height = 0.32f, RadialSegments = 4, Rings = 1 }, Shade(ARuneShader, ("base", Hx("#8a7a50")), ("glyphs", 0f), ("block", 0f))).Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4), O + Vector3.Up * (2.02f + 0.16f));
        {
            var piv = new Node3D { Position = O + Vector3.Up * 2.4f }; grp.AddChild(piv);
            var ringM = W3M(Hx("#6ab0ff"), 0.3f, 0, Hx("#4a90ff"), 2.6f);
            piv.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.36f, OuterRadius = 0.4f, Rings = 48, RingSegments = 8 }, MaterialOverride = ringM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, RotationDegrees = new Vector3(12, 0, 0) });
            piv.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.25f, OuterRadius = 0.27f, Rings = 40, RingSegments = 6 }, MaterialOverride = ringM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = Vector3.Up * 0.12f, RotationDegrees = new Vector3(-10, 0, 8) });
            var tw = piv.CreateTween().SetLoops(); tw.TweenProperty(piv, "rotation:y", Mathf.Tau, 9.0).From(0f);
            var bob = piv.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); bob.TweenProperty(piv, "position:y", 2.5f, 2.2); bob.TweenProperty(piv, "position:y", 2.4f, 2.2);
            DLight(O + Vector3.Up * 2.1f, Hx("#5a9aff"), 1.6f, 3.2f, true);
            W3Particles(2, new Color(0.5f, 0.75f, 1f, 0.8f), 40, 4f, 0.12f, 0.025f, LG + 1.9f, LG + 2.7f, 0, Vector3.Up, new Vector2(O.X, O.Z), new Vector2(0.45f, 0.45f));
        }
        foreach (var (x, z) in new[] { (O.X + 0.4f, O.Z - 0.9f), (O.X + 0.45f, O.Z + 0.95f) })
            JLantern(j, new Vector3(x, 0.42f, z), 0.7f, true, 0);
        // weapon racks and benches round the court's edge, outside the play
        ARack(wood, iron, bronze, new Vector3(-4.3f, 0, -3.1f), 0.5f, r);
        ARack(wood, iron, bronze, new Vector3(-4.55f, 0, 0.35f), -1.4f, r);
        ARack(wood, iron, bronze, new Vector3(3.4f, 0, -3.55f), 0.1f, r);
        foreach (var (x, z, yaw) in new[] { (-1.6f, -3.62f, 0f), (1.5f, -3.62f, 0f), (4.55f, -1.4f, 1.45f), (-4.62f, 1.15f, 1.5f) })
        {
            bench.Add(Box(new Vector3(x, 0.15f, z), new Vector3(0.62f, 0.05f, 0.18f), yaw));
            foreach (int s in new[] { -1, 1 }) bench.Add(Box(new Vector3(x, 0.065f, z) + new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw)) * s * 0.24f, new Vector3(0.08f, 0.13f, 0.16f), yaw));
        }
        // beyond: pines, rocks, grass and flowers, a few lone rune stones
        foreach (var (x, z, h) in new[] { (-5.4f, 0.9f, 1.2f), (-5.6f, 2.1f, 1.4f), (-5.1f, 3.3f, 1.0f), (-5.9f, -3.2f, 1.5f), (-4.5f, -4.0f, 1.2f), (-2.9f, -4.15f, 1.0f), (-0.4f, -4.2f, 1.1f), (2.2f, -4.15f, 1.0f), (4.3f, -3.95f, 1.3f), (5.35f, -2.7f, 1.2f), (5.4f, 1.9f, 1.2f), (5.0f, 3.5f, 1.0f), (-3.6f, 4.25f, 0.8f), (5.7f, -0.3f, 1.3f), (-6.3f, -0.8f, 1.5f), (-1.6f, -4.6f, 1.4f), (3.3f, -4.6f, 1.5f), (6.2f, 0.9f, 1.4f) })
            NPine(nk, new Vector3(x, 0, z), h, r, Rf(r, -0.05f, 0.05f));
        var rstone = new List<Transform3D>();
        foreach (var (x, z) in new[] { (-5.2f, -3.6f), (5.2f, -3.3f), (5.25f, 0.9f), (-5.1f, 2.2f), (1.0f, -4.1f) })
            rstone.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * new Basis(Vector3.Back, Rf(r, -0.1f, 0.1f)) * Basis.FromScale(new Vector3(0.2f, 0.5f, 0.14f)), new Vector3(x, 0.24f, z)));
        for (int i = 0, tries = 0; i < 300 && tries < 8000; tries++)
        {
            var q = new Vector2(Rf(r, -6.8f, 6.5f), Rf(r, -4.9f, 4.8f));
            if (SEd(q.X, q.Y, R.X + 0.15f, R.Y + 0.15f) < 1f || (q - new Vector2(O.X, O.Z)).Length() < 1.3f) continue;
            double c = r.NextDouble();
            if (c < 0.12) { float s = Rf(r, 0.1f, 0.3f); nk.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s * 1.4f, s * 0.7f, s)), new Vector3(q.X, s * 0.15f, q.Y))); }
            else if (c < 0.85) for (int k = 0; k < 7; k++) nk.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(0.8f, Rf(r, 0.1f, 0.22f), 1)), new Vector3(q.X + Rf(r, -0.06f, 0.06f), 0, q.Y + Rf(r, -0.06f, 0.06f))));
            else { int fk = r.Next(3); for (int k = 0; k < 3; k++) nk.Flower[fk].Add(new Transform3D(Basis.FromScale(Vector3.One * Rf(r, 0.025f, 0.04f)), new Vector3(q.X + Rf(r, -0.06f, 0.06f), Rf(r, 0.06f, 0.12f), q.Y + Rf(r, -0.06f, 0.06f)))); }
            i++;
        }
        // commit
        var box = new BoxMesh { Size = Vector3.One };
        W3Many(grp, box, Shade(ARuneShader, ("base", Hx("#3e4250")), ("glyphs", 0.22f)), wall);
        W3Many(grp, box, Shade(ARuneShader, ("base", Hx("#4c505e")), ("glyphs", 0f), ("block", 0f)), cap);
        W3Many(grp, box, W3M(Hx("#b08a48"), 0.35f, 0.75f, Hx("#3a2808"), 0.4f), trim);
        W3Many(grp, box, Shade(ARuneShader, ("base", Hx("#46424a")), ("glyphs", 0f), ("block", 0f)), bench);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, W3M(Hx("#4a3424"), 0.8f), wood);
        W3Many(grp, new CylinderMesh { TopRadius = 0f, BottomRadius = 0.5f, Height = 1, RadialSegments = 4 }, W3M(Hx("#8a8c94"), 0.3f, 0.85f), iron);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20 }, W3M(Hx("#9a6a32"), 0.35f, 0.8f), bronze);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 }, Shade(KCrystalShader, ("col", Hx("#3a8aff"))), orb, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 7, Rings = 5 }, Shade(ARuneShader, ("base", Hx("#4a4c56")), ("glyphs", 0.9f), ("block", 0f), ("rune", Hx("#ff4a3a"))), rstone);
        JCommit(j, grp);
        NCommit(nk, grp, "#2a4a30", "#24402c", needle: "#2e5a3c", bark: "#3a2e28", rock: "#5a5e66", moss: "#3a5a2a", grassRoot: "#1e3014", grassTip: "#6a8a48", wind: 0.8f);
        W3Particles(2, new Color(0.6f, 0.8f, 1f, 0.5f), 60, 6f, 0.08f, 0.02f, LG + 0.1f, LG + 1.2f, 0, Vector3.Up, Vector2.Zero, new Vector2(4.5f, 3.4f));
        CLand(3, "#34482c", 42, "#3a404e", ell, 42, "#363c4a", true, 1f, Hx("#4a9aff"));
    }

    // ---------------------------------------------------------------- Centrifugal Field

    /// The vortex far below: log-spiral streaks of teal, green, orange and violet turning round the eye, dark between.
    const string VVortexShader = "shader_type spatial;\nrender_mode unshaded, cull_disabled, shadows_disabled;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
vec3 vpal(float h) {
  vec3 a = vec3(0.0, 0.42, 0.46), b = vec3(0.04, 0.46, 0.2), c = vec3(0.85, 0.36, 0.05), d = vec3(0.34, 0.1, 0.6);
  h = fract(h) * 4.0; float f = smoothstep(0.0, 1.0, fract(h));
  return h < 1.0 ? mix(a, b, f) : h < 2.0 ? mix(b, c, f) : h < 3.0 ? mix(c, d, f) : mix(d, a, f);
}
float cn(float ang, float f, vec2 o) { return w3fbm(vec2(cos(ang), sin(ang)) * f + o); }   // noise round a circle: wraps with the angle
void fragment() {
  vec2 p = wp.xz - vec2(0.0, -0.5);
  float r = length(p) + 0.001; float a = atan(p.y, p.x);
  float sp = a + log(r + 0.3) * 2.4;
  float s1 = sp - TIME * 0.2, s2 = sp - TIME * 0.45;
  float n = cn(s1, 0.5, vec2(r * 0.7 - TIME * 0.08, 0.0));
  float st = cn(s1, 2.8, vec2(r * 3.0, 3.0));
  float fine = cn(s2, 7.0, vec2(r * 7.0, 9.0));
  float b = smoothstep(0.42, 0.82, st) * (0.35 + 0.75 * n);
  b += smoothstep(0.6, 0.85, fine) * 0.45 * n;
  vec3 col = vpal(s1 / 6.2832 * 2.0 + n * 0.5);
  vec3 c = mix(vec3(0.01, 0.015, 0.03), col, clamp(b, 0.0, 1.0)) + col * smoothstep(0.85, 1.2, b) * 0.6;
  ALBEDO = c * (0.3 + 0.75 * smoothstep(0.5, 4.5, r));
}";

    /// A flat bronze band (a squared torus): edge grooves, rivets, and glyph slots glowing orange along it.
    const string VRingShader = "shader_type spatial;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float a = atan(lp.z, lp.x); float u = a / 6.2832 * 48.0; float y = lp.y;
  vec3 c = vec3(0.62, 0.4, 0.18) * (0.75 + 0.35 * w3fbm(vec2(u * 0.6, y * 30.0)));
  float edge = smoothstep(0.004, 0.0, abs(abs(y) - 0.032));
  c *= 1.0 - edge * 0.5;
  vec2 f = vec2(fract(u) - 0.5, y);
  float slot = step(abs(f.x), 0.22) * step(abs(f.y), 0.012) * step(0.72, w3h(vec2(floor(u), 2.0)));
  float rivet = smoothstep(0.006, 0.003, length(vec2(f.x * 0.11, abs(y) - 0.045)));
  c = mix(c, vec3(0.9, 0.7, 0.4), rivet);
  float pulse = 0.6 + 0.4 * sin(TIME * 3.0 + floor(u) * 0.7);
  ALBEDO = mix(c, vec3(0.3, 0.1, 0.02), slot); EMISSION = vec3(1.0, 0.45, 0.1) * slot * 1.4 * pulse;
  METALLIC = 0.85 * (1.0 - slot); ROUGHNESS = 0.38;
}";

    /// The core: churning fire in a ball.
    const string VCoreShader = "shader_type spatial;\nrender_mode unshaded;\n" + W3Noise + @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float n = w3fbm(lp.xy * 6.0 + vec2(TIME * 0.8, -TIME * 0.5) + lp.z * 4.0);
  float fr = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.5);
  ALBEDO = mix(vec3(1.0, 0.85, 0.4), vec3(1.0, 0.35, 0.05), n + fr * 0.6) * (1.6 - fr * 0.5);
}";

    /// The platform's side and the rock under it: a band of masonry down from the rim, then jagged rock tapering
    /// away below. `rad(a)` gives the rim at angle a (round the centre c).
    static ArrayMesh VSkirt(Vector3 c, Func<float, Vector2> rim, float band, float depth, float tip, float seed)
    {
        return XSheet((u, v) =>
        {
            float a = u * Mathf.Tau; var q = rim(a);
            if (v < 0.2f) return c + new Vector3(q.X, -band * v / 0.2f, q.Y);
            float t = (v - 0.2f) / 0.8f; float s = Mathf.Lerp(1f, tip, MathF.Pow(t, 0.7f)) * (1 + (W3Fbm(u * 18 + seed, v * 5) - 0.5f) * 0.45f * t);
            return c + new Vector3(q.X * s, -band - t * depth, q.Y * s);
        }, 160, 24);
    }

    /// Centrifugal Field (refs: New folder/centrifugal 22-24; built from 22): the table on a great round platform of
    /// worn stone hanging in a whirling vortex of colour, a gold spiral cut in the stone round it. A low rim with a teal
    /// light band, carved pylons leaning outward with fire in their slots. On your left, on its own dais joined to the
    /// platform, the gyroscope: three bronze bands turning on three axes round a core of fire, sparks streaming off it.
    /// Broken rock and masonry orbit the platform at every height; embers ride up out of the vortex.
    void CCentrifugal(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var R = new Vector2(4.65f, 3.45f);
        List<Transform3D> wall = new(), cap = new(), bronze = new(), slot = new(), teal = new();
        Transform3D Box(Vector3 c, Vector3 s, float yaw = 0) => new(new Basis(Vector3.Up, yaw) * Basis.FromScale(s), c);
        var D = new Vector3(-5.05f, 0, -1.05f); const float DR = 1.0f;
        bool Dais(Vector2 q) => (q - new Vector2(D.X, D.Z)).Length() < DR + 0.15f;
        // the vortex far below
        Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(60, 48) }, MaterialOverride = Shade(VVortexShader), Position = new Vector3(0, LG - 3.4f, -2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        // the platform's side and the rock beneath it; the dais the same, smaller
        var skirtM = Shade(AStoneShader.Replace("shader_type spatial;\n", "shader_type spatial;\nrender_mode cull_disabled;\n"), ("base", Hx("#5a5462")), ("block", 1f), ("drip", 0f), ("pits", 0.35f), ("glow", Hx("#ff7a20")), ("scum", Hx("#4a5a24")));
        DAdd(grp, VSkirt(Vector3.Zero, a => SE(a, R.X + 0.05f, R.Y + 0.05f), 0.45f, 2.6f, 0.3f, 1f), skirtM);
        DAdd(grp, VSkirt(D, a => new Vector2(MathF.Cos(a), MathF.Sin(a)) * DR, 0.4f, 1.6f, 0.25f, 5f), skirtM);
        DAdd(grp, new CylinderMesh { TopRadius = DR, BottomRadius = DR, Height = 0.02f, RadialSegments = 48 }, Shade(CStreetShader, ("mode", 43), ("stone", Hx("#5e5a66")), ("wet_amt", -1f), ("glow_col", Hx("#ffb050")), ("grid_glow", 1f))).Position = D + Vector3.Up * -0.004f;
        // the rim: low coping blocks, bronze trim, a teal light band on the inner edge; pylons leaning out
        {
            int N = 200; float acc = 0.4f;
            for (int i = 0; i < N; i++)
            {
                float a0 = -Mathf.Pi + Mathf.Tau * i / N, a1 = -Mathf.Pi + Mathf.Tau * (i + 1) / N;
                var q0 = SE(a0, R.X, R.Y); var q1 = SE(a1, R.X, R.Y); var m = (q0 + q1) / 2; var t = q1 - q0; float L = t.Length();
                float yaw = MathF.Atan2(-t.Y, t.X); var M = new Vector3(m.X, 0, m.Y);
                var n2 = new Vector2(m.X / (R.X * R.X), m.Y / (R.Y * R.Y)).Normalized(); var n = new Vector3(n2.X, 0, n2.Y);
                if (Dais(m)) continue;
                cap.Add(Box(M + Vector3.Up * 0.05f, new Vector3(L + 0.01f, 0.1f, 0.26f), yaw));
                bronze.Add(Box(M + n * 0.13f + Vector3.Up * 0.05f, new Vector3(L + 0.01f, 0.07f, 0.012f), yaw));
                teal.Add(Box(M - n * 0.135f + Vector3.Up * 0.012f, new Vector3(L + 0.01f, 0.012f, 0.03f), yaw));
                acc += L;
                if (acc > 0.6f) { acc = 0; bronze.Add(Box(M + Vector3.Up * 0.1f, new Vector3(0.08f, 0.02f, 0.28f), yaw)); }
            }
            foreach (float a in new[] { -2.5f, -1.95f, -1.15f, -0.6f, 0.05f, 0.85f, 2.3f })
            {
                var q = SE(a, R.X - 0.05f, R.Y - 0.05f); if (Dais(q)) continue;
                var n2 = new Vector2(q.X / (R.X * R.X), q.Y / (R.Y * R.Y)).Normalized(); var n = new Vector3(n2.X, 0, n2.Y);
                float h = q.Y > 1.6f ? 0.45f : Rf(r, 1.0f, 1.35f); var B = new Vector3(q.X, 0, q.Y);
                var tilt = new Basis(n.Cross(Vector3.Up).Normalized(), -0.22f); float yaw = MathF.Atan2(-n.X, -n.Z);
                Transform3D P(Vector3 o, Vector3 s) => new(tilt * new Basis(Vector3.Up, yaw) * Basis.FromScale(s), B + tilt * o);
                wall.Add(P(Vector3.Up * h / 2, new Vector3(0.26f, h, 0.22f)));
                wall.Add(P(Vector3.Up * 0.06f, new Vector3(0.38f, 0.12f, 0.34f)));
                cap.Add(P(Vector3.Up * (h + 0.05f), new Vector3(0.32f, 0.1f, 0.28f)));
                bronze.Add(P(Vector3.Up * (h * 0.85f), new Vector3(0.28f, 0.03f, 0.24f)));
                slot.Add(P(Vector3.Up * h * 0.5f + new Vector3(0, 0, 0) - n * 0.0f + (tilt.Inverse() * -n) * 0.112f, new Vector3(0.05f, h * 0.55f, 0.01f)));
                DLight(B - n * 0.3f + Vector3.Up * h * 0.5f, Hx("#ff8a30"), 0.5f, 1.2f);
            }
        }
        // the gyroscope on its dais: a drum, two bronze arms, three bands turning round a core of fire
        var G = D + Vector3.Up * 1.25f;
        DAdd(grp, new CylinderMesh { TopRadius = 0.66f, BottomRadius = 0.72f, Height = 0.16f, RadialSegments = 8 }, Shade(AStoneShader, ("base", Hx("#5a5462")), ("block", 1f), ("drip", 0f), ("pits", 0f))).Position = D + Vector3.Up * 0.08f;
        DAdd(grp, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.5f, Height = 0.3f, RadialSegments = 32 }, Shade(AStoneShader, ("base", Hx("#5e5868")), ("block", 1f), ("drip", 0f), ("pits", 0f))).Position = D + Vector3.Up * 0.31f;
        var bronzeM = W3M(Hx("#9a6a30"), 0.35f, 0.85f, Hx("#2a1406"), 0.3f);
        DAdd(grp, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.09f, Height = G.Y - 0.46f - 0.2f, RadialSegments = 12 }, bronzeM).Position = D + Vector3.Up * (0.46f + (G.Y - 0.46f - 0.2f) / 2);
        DAdd(grp, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.04f, Height = 0.1f, RadialSegments = 16 }, bronzeM).Position = G - Vector3.Up * 0.2f;
        DAdd(grp, new TorusMesh { InnerRadius = 0.4f, OuterRadius = 0.46f, Rings = 40, RingSegments = 8 }, bronzeM).Position = D + Vector3.Up * 0.47f;
        var ringM = Shade(VRingShader);
        foreach (var (rad, axis, period, tilt) in new[] { (1.0f, Vector3.Right, 11.0, new Vector3(0, 0.5f, 0)), (0.8f, Vector3.Back, 7.0, new Vector3(0.7f, 0, 0)), (0.6f, Vector3.Up, 5.0, new Vector3(0.3f, 0.4f, 1.1f)) })
        {
            var piv = new Node3D { Position = G, Rotation = tilt }; grp.AddChild(piv);
            piv.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = rad - 0.05f, OuterRadius = rad, Rings = 64, RingSegments = 4 }, MaterialOverride = ringM, Scale = new Vector3(1, 3.6f, 1), RotationDegrees = new Vector3(90, 0, 0) });
            var tw = piv.CreateTween().SetLoops(); tw.TweenMethod(Callable.From<float>(k => piv.Basis = Basis.FromEuler(tilt) * new Basis(axis, k)), 0f, Mathf.Tau, period);
        }
        DAdd(grp, new SphereMesh { Radius = 0.27f, Height = 0.54f, RadialSegments = 24, Rings = 12 }, Shade(VCoreShader), false).Position = G;
        DLight(G, Hx("#ff8a30"), 2.6f, 3.6f, true);
        W3Particles(2, new Color(1f, 0.6f, 0.2f, 0.9f), 90, 1.6f, 0.9f, 0.022f, LG + G.Y - 0.3f, LG + G.Y + 0.3f, 0, null, new Vector2(G.X, G.Z), new Vector2(0.35f, 0.35f));
        // rock and masonry orbiting the platform at every height
        {
            int n = 70; var rocks = new (float rx, float rz, float y, float ph, float sp, float s, Vector3 ax)[n];
            for (int i = 0; i < n; i++)
            {
                float k = Rf(r, 0, 1);
                rocks[i] = (Rf(r, 5.2f, 7.8f), 0, Rf(r, -2.6f, 0.5f), Rf(r, 0, Mathf.Tau), Rf(r, 0.6f, 1.4f), Rf(r, 0.2f, 0.6f) * (0.6f + k), new Vector3(Rf(r, -1, 1), Rf(r, -1, 1), Rf(r, -1, 1)).Normalized());
                rocks[i].rz = rocks[i].rx * 0.76f;
            }
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 5 }, InstanceCount = n };
            var mi = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Shade(AStoneShader, ("base", Hx("#5a5460")), ("block", 0f), ("lump", 0.3f), ("facet", 1f), ("drip", 0f), ("pits", 0.4f), ("glow", Hx("#ff7a20")), ("scum", Hx("#5a6a2a"))) };
            grp.AddChild(mi);
            void Place(float k)
            {
                for (int i = 0; i < n; i++)
                {
                    var o = rocks[i]; float a = o.ph - k * o.sp;
                    var p = new Vector3(MathF.Cos(a) * o.rx, o.y, MathF.Sin(a) * o.rz - 0.4f);
                    if (p.Z > 3.4f) p.Y = MathF.Min(p.Y, -0.9f);
                    mm.SetInstanceTransform(i, new Transform3D(new Basis(o.ax, k * 3 * o.sp + o.ph) * Basis.FromScale(new Vector3(o.s * 1.3f, o.s, o.s * 1.1f)), p));
                }
            }
            Place(0);
            var tw = mi.CreateTween().SetLoops(); tw.TweenMethod(Callable.From<float>(Place), 0f, Mathf.Tau, 60.0);
        }
        // commit
        var box = new BoxMesh { Size = Vector3.One };
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#5a5462")), ("block", 1f), ("drip", 0f), ("pits", 0.3f), ("glow", Hx("#ff7a20")), ("scum", Hx("#4a5a24"))), wall);
        W3Many(grp, box, Shade(AStoneShader, ("base", Hx("#6a6470")), ("block", 0f), ("drip", 0f), ("pits", 0.2f), ("glow", Hx("#ff7a20")), ("scum", Hx("#4a5a24"))), cap);
        W3Many(grp, box, W3M(Hx("#9a6a30"), 0.35f, 0.85f, Hx("#2a1406"), 0.3f), bronze);
        W3Many(grp, box, W3M(Hx("#ff8a30"), 0.5f, 0, Hx("#ff7a20"), 3f), slot, false);
        W3Many(grp, box, W3M(Hx("#40e0d0"), 0.4f, 0, Hx("#30e8d8"), 2.4f), teal, false);
        // embers riding up out of the vortex round the platform
        W3Particles(0, new Color(1f, 0.55f, 0.15f, 0.9f), 140, 4f, 0.5f, 0.022f, LG - 2.5f, LG - 0.5f, 0, new Vector3(0.3f, 1, 0.1f), Vector2.Zero, new Vector2(7.5f, 5.5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -6, -8), new Vector3(20, 12, 16));
        CLand(43, "#5e5a66", 43, "#5e5a66", R, 43, "#56525e", false, 1f, Hx("#ffb050"));
    }

    // ---------------------------------------------------------------- Otherworld - The "A" Zone

    /// The nebula far below: folds of green, teal and gold gas with violet in the voids, drifting slowly; stars
    /// twinkling through it.
    const string ONebulaShader = "shader_type spatial;\nrender_mode unshaded, cull_disabled, shadows_disabled;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.12 + vec2(TIME * 0.004, 0.0);
  float n1 = w3fbm(p + w3fbm(p * 2.0 + TIME * 0.01) * 1.5);
  float n2 = w3fbm(p * 2.5 + vec2(7.0, TIME * 0.006));
  float n3 = w3fbm(p * 6.0 + 3.0);
  vec3 c = vec3(0.01, 0.022, 0.03);
  c = mix(c, vec3(0.02, 0.2, 0.2), smoothstep(0.35, 0.7, n1));
  c = mix(c, vec3(0.1, 0.5, 0.16), smoothstep(0.52, 0.8, n1) * 0.9);
  c = mix(c, vec3(0.9, 0.62, 0.1), smoothstep(0.55, 0.8, n2) * smoothstep(0.45, 0.7, n1) * 0.9);
  c = mix(c, vec3(0.16, 0.06, 0.24), smoothstep(0.66, 0.82, n3) * (1.0 - smoothstep(0.4, 0.6, n1)) * 0.5);
  c *= (0.45 + 0.5 * n3) * (0.35 + 0.65 * smoothstep(0.3, 0.75, n1));
  vec2 sg = wp.xz * 3.0; vec2 si = floor(sg); vec2 sf = fract(sg) - 0.5;
  float st = step(0.92, w3h(si)) * smoothstep(0.09, 0.0, length(sf - (vec2(w3h(si + 1.0), w3h(si + 2.0)) - 0.5) * 0.6));
  st *= 0.45 + 0.55 * sin(TIME * 2.0 + w3h(si + 4.0) * 30.0);
  ALBEDO = c * 0.8 + vec3(1.0, 0.97, 0.85) * st * 1.1;
}";

    /// Alien membrane stretched between fins: cells with dark walls, teal light breathing in them.
    const string OMembraneShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 q = vec2(UV.x * 7.0, UV.y * 3.0);
  vec2 i = floor(q); vec2 f = fract(q); float md = 9.0, md2 = 9.0;
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 g = vec2(float(x), float(y)); vec2 o = vec2(w3h(i + g), w3h(i + g + 5.3)); float d = length(g + o - f); if (d < md) { md2 = md; md = d; } else if (d < md2) md2 = d; }
  float wall = smoothstep(0.12, 0.02, md2 - md);
  float pulse = 0.65 + 0.35 * sin(TIME * 1.5 + UV.x * 6.0 + UV.y * 3.0);
  vec3 c = mix(vec3(0.03, 0.2, 0.18), vec3(0.05, 0.06, 0.05), wall);
  ALBEDO = c; EMISSION = vec3(0.15, 0.95, 0.75) * (1.0 - wall) * 0.28 * pulse * (0.4 + 0.6 * UV.y) * (0.5 + 0.5 * (1.0 - md));
  ROUGHNESS = 0.3; BACKLIGHT = vec3(0.2, 0.6, 0.5);
}";

    /// The alien ship's tractor beam: a soft yellow cone fading toward its foot.
    const string OBeamShader = "shader_type spatial;\nrender_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
void fragment() {
  float t = UV.y; float edge = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.0);
  float rip = 0.75 + 0.25 * sin(t * 30.0 - TIME * 6.0);
  ALBEDO = vec3(1.0, 0.88, 0.4); ALPHA = (1.0 - t) * (1.0 - edge) * 0.35 * rip;
}";

    /// Otherworld - The "A" Zone (refs: New folder/otherworld 25-27; built from 25 + 27): the table in the crater of a
    /// jagged asteroid drifting through a green-gold nebula. Dark regolith with glittering grit and small craters, big
    /// craters round the edge, clusters of teal and gold crystals, pitted alien pods glowing in their holes, tube
    /// growths with lit mouths, pools of luminous green. On your left the alien shell: ribbed fins arching up with teal
    /// membranes glowing between them, pods hanging. Rocks and small islets drift slowly past below; the card's alien
    /// ship crosses with its yellow beam.
    void COtherworld(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f);
        var L = new Vector3(-5.45f, 0, -1.55f); float La = MathF.Atan2(L.Z, L.X);
        Vector2 Rim(float a)
        {
            float da = Mathf.Wrap(a - La, -Mathf.Pi, Mathf.Pi);
            float k = 1 + (W3Fbm(MathF.Cos(a) * 2.2f + 3, MathF.Sin(a) * 2.2f) - 0.5f) * 0.32f + 0.22f * MathF.Exp(-da * da / 0.12f);
            return SE(a, 4.9f, 3.85f) * k;
        }
        bool Left(Vector2 q) => (q - new Vector2(L.X, L.Z)).Length() < 1.25f;
        Vector2 Band(Random r2, float lo, float hi)   // a point between the court's edge and the asteroid's rim
        {
            for (int t = 0; t < 200; t++) { float a = Rf(r2, -Mathf.Pi, Mathf.Pi); var q = Rim(a) * Rf(r2, lo, hi); if (SEd(q.X, q.Y, ell.X, ell.Y) > 1.05f && !Left(q)) return q; }
            return Rim(0) * 0.95f;
        }
        // the nebula below
        Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(64, 52) }, MaterialOverride = Shade(ONebulaShader), Position = new Vector3(0, LG - 4.5f, -2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        // the asteroid: its top (a fan to the jagged rim) and the rock under it
        var topM = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + CStreetBody, ("mode", 44), ("stone", Hx("#363a48")), ("wet_amt", -1f), ("glow_col", Hx("#7affd8")), ("grid_glow", 1f));
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = 160;
            for (int i = 0; i < n; i++)
            {
                var a = Rim(Mathf.Tau * i / n); var b = Rim(Mathf.Tau * (i + 1) / n);
                foreach (var v in new[] { Vector3.Zero, new Vector3(a.X, 0, a.Y), new Vector3(b.X, 0, b.Y) }) { st.SetNormal(Vector3.Up); st.AddVertex(v); }
            }
            DAdd(grp, st.Commit(), topM);
        }
        var rockM = Shade(AStoneShader.Replace("shader_type spatial;\n", "shader_type spatial;\nrender_mode cull_disabled;\n"), ("base", Hx("#3e4250")), ("block", 0f), ("drip", 0f), ("pits", 0.7f), ("glow", Hx("#3affc0")), ("scum", Hx("#5a3a6a")));
        DAdd(grp, VSkirt(Vector3.Zero, a => Rim(a) * 1.01f, 0.35f, 3.0f, 0.2f, 2f), rockM);
        var chunkMesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 5 };
        List<Transform3D> rocks = new(), teal = new(), gold = new(), pods = new(), tubes = new(), mouths = new(), floor = new();
        Transform3D Chunk(Vector3 p, float s, float sq = 0.7f) => new(new Basis(new Vector3(Rf(r, -1, 1), Rf(r, -1, 1), Rf(r, -1, 1)).Normalized(), Rf(r, 0, 3)) * Basis.FromScale(new Vector3(s * Rf(r, 0.9f, 1.3f), s * sq, s * Rf(r, 0.8f, 1.1f))), p);
        // jagged boulders along the rim, smaller inward
        for (int i = 0; i < 120; i++)
        {
            float a = Mathf.Tau * i / 120 + Rf(r, -0.02f, 0.02f); var q = Rim(a) * Rf(r, 0.93f, 1.0f); if (Left(q) && r.NextDouble() < 0.6) continue;
            float front = Mathf.Clamp((q.Y - 2.5f) / 1.2f, 0, 1);
            rocks.Add(Chunk(new Vector3(q.X, 0.04f, q.Y), Rf(r, 0.15f, 0.42f) * (1 - front * 0.5f), Rf(r, 0.45f, 0.9f)));
        }
        for (int i = 0; i < 150; i++) { var q = Band(r, 0.7f, 0.97f); rocks.Add(Chunk(new Vector3(q.X, 0.02f, q.Y), Rf(r, 0.04f, 0.15f))); }
        // big craters: a ring of broken rim, a dark floor
        foreach (var (x, z, rad) in new[] { (-3.95f, 3.0f, 0.42f), (4.3f, -2.75f, 0.5f), (3.75f, 3.15f, 0.36f), (-2.6f, -3.55f, 0.4f), (1.2f, -3.75f, 0.3f) })
        {
            floor.Add(new Transform3D(Basis.FromScale(new Vector3(rad * 2, 0.01f, rad * 1.8f)), new Vector3(x, 0.003f, z)));
            for (int k = 0; k < 11; k++) { float a = k * Mathf.Tau / 11 + Rf(r, -0.15f, 0.15f); rocks.Add(Chunk(new Vector3(x + MathF.Cos(a) * rad, 0.02f, z + MathF.Sin(a) * rad * 0.9f), Rf(r, 0.1f, 0.2f) * (rad / 0.4f), 0.45f)); }
        }
        // crystal clusters, teal and gold
        void Cluster(List<Transform3D> into, Vector3 c, float s, int n)
        {
            s *= 1.4f;
            for (int i = 0; i < n; i++)
            {
                float a = Rf(r, 0, Mathf.Tau), d = i == 0 ? 0 : Rf(r, 0.03f, 0.12f) * s / 0.4f, hh = (i == 0 ? 1f : Rf(r, 0.4f, 0.8f)) * s, tilt = d * 2.5f / (s / 0.4f) + Rf(r, 0, 0.15f);
                var dir = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                into.Add(new Transform3D(new Basis(dir.Cross(Vector3.Up).Normalized(), -tilt) * Basis.FromScale(new Vector3(hh * 0.3f, hh, hh * 0.3f)), c + dir * d + Vector3.Up * hh * 0.42f));
            }
            rocks.Add(Chunk(c + Vector3.Up * 0.02f, s * 0.45f, 0.5f));
        }
        for (int i = 0; i < 28; i++) { var q = Band(r, 0.76f, 0.97f); float front = Mathf.Clamp((q.Y - 2.6f) / 1.0f, 0, 1); bool g = i % 3 == 0; Cluster(g ? gold : teal, new Vector3(q.X, 0, q.Y), Rf(r, 0.28f, 0.55f) * (1 - front * 0.45f), 6 + r.Next(5)); if (i % 4 == 0) DLight(new Vector3(q.X, 0.35f, q.Y), g ? Hx("#ffc850") : Hx("#40ffc8"), 0.55f, 1.3f); }
        // pitted pods glowing in their holes, and tube growths with lit mouths
        for (int i = 0; i < 16; i++) { var q = Band(r, 0.74f, 0.95f); float s = Rf(r, 0.16f, 0.32f); pods.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(s * 1.3f, s * 0.75f, s)), new Vector3(q.X, s * 0.25f, q.Y))); }
        for (int i = 0; i < 9; i++)
        {
            var q = Band(r, 0.78f, 0.96f); if (q.Y > 2.6f) continue;
            for (int k = 0; k < 5; k++)
            {
                var p = new Vector3(q.X + Rf(r, -0.14f, 0.14f), 0, q.Y + Rf(r, -0.14f, 0.14f)); float h = Rf(r, 0.15f, 0.42f), rd = Rf(r, 0.035f, 0.06f);
                tubes.Add(new Transform3D(Basis.FromScale(new Vector3(rd * 2, h, rd * 2)), p + Vector3.Up * h / 2));
                mouths.Add(new Transform3D(Basis.FromScale(new Vector3(rd * 1.6f, 0.012f, rd * 1.6f)), p + Vector3.Up * (h + 0.002f)));
            }
        }
        // pools of luminous green
        var poolM = Shade(APoolShader, ("deep", Hx("#03180f")), ("bright", Hx("#1ea870")), ("lip", Hx("#5a4a1e")), ("bub", Hx("#a8ffd8")));
        foreach (var (x, z, sx, sz) in new[] { (-4.6f, 1.75f, 0.7f, 0.55f), (4.65f, 1.0f, 0.55f, 0.8f), (2.6f, -3.55f, 0.75f, 0.42f), (-1.4f, 3.75f, 0.6f, 0.36f) })
        {
            DAdd(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.004f, RadialSegments = 32 }, poolM, false).Transform = new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 3)) * Basis.FromScale(new Vector3(sx, 1, sz)), new Vector3(x, 0.006f, z));
            DLight(new Vector3(x, 0.3f, z), Hx("#40ff9a"), 0.45f, 1.1f);
        }
        // the alien shell on your left: ribbed fins arching up and in, teal membranes between them, pods hanging
        {
            var finM = Shade(AStoneShader, ("base", Hx("#3a3e46")), ("block", 0f), ("drip", 0f), ("pits", 1f), ("glow", Hx("#3affc0")), ("scum", Hx("#4a5a3a")));
            var curves = new List<List<Vector3>>();
            int nf = 6;
            for (int i = 0; i < nf; i++)
            {
                float a = La + Mathf.Pi - 1.9f + i * 0.76f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                float h = 2.1f - MathF.Abs(i - 2.5f) * 0.28f;
                var b = L + o * 0.95f; var tip = L + o * 0.62f + Vector3.Up * h - new Vector3(MathF.Cos(La), 0, MathF.Sin(La)) * 0.35f;
                var cv = DBez(b, b + o * 0.25f + Vector3.Up * h * 0.45f, tip + o * 0.35f - Vector3.Up * h * 0.1f, tip, 18);
                curves.Add(cv);
                DAdd(grp, DTube(cv, t => 0.13f * (1 - t * 0.85f) + 0.012f, 10), finM);
                for (int k = 0; k < 3; k++) rocks.Add(Chunk(b + o * Rf(r, -0.05f, 0.15f) + Vector3.Up * 0.05f, Rf(r, 0.12f, 0.22f), 0.6f));
            }
            var memM = Shade(OMembraneShader);
            for (int i = 0; i < nf - 1; i++)
            {
                var A = curves[i]; var B = curves[i + 1];
                DAdd(grp, XSheet((u, v) => { int k = (int)MathF.Round(u * 12); return A[k].Lerp(B[k], v) - Vector3.Up * MathF.Sin(v * MathF.PI) * 0.05f; }, 12, 6), memM, false);
            }
            var podM = W3M(Hx("#1a6a5a"), 0.3f, 0, Hx("#40ffd0"), 2.0f);
            for (int i = 0; i < nf; i += 2)
            {
                var top = curves[i][12]; var bot = top - Vector3.Up * Rf(r, 0.3f, 0.5f) + (L - top).Normalized() * 0.1f;
                DAdd(grp, DTube(new List<Vector3> { top, top.Lerp(bot, 0.5f) + Vector3.Right * 0.02f, bot }, _ => 0.006f, 5), W3M(Hx("#2a3a30"), 0.7f));
                DAdd(grp, new SphereMesh { Radius = 0.075f, Height = 0.17f, RadialSegments = 12, Rings = 6 }, podM, false).Position = bot - Vector3.Up * 0.07f;
            }
            DLight(L + Vector3.Up * 0.9f, Hx("#40ffc8"), 0.8f, 2.6f, true);
            W3Particles(2, new Color(0.5f, 1f, 0.8f, 0.7f), 40, 5f, 0.1f, 0.022f, LG + 0.2f, LG + 2.0f, 0, Vector3.Up, new Vector2(L.X, L.Z), new Vector2(0.7f, 0.7f));
        }
        // rocks and small islets drifting slowly past below
        {
            int n = 46; var d = new (float x0, float y, float z, float sp, float s, Vector3 ax)[n];
            for (int i = 0; i < n; i++) d[i] = (Rf(r, -9, 9), Rf(r, -3.6f, 0.2f), Rf(r, -6f, 5.5f), Rf(r, 0.12f, 0.35f), Rf(r, 0.12f, 0.5f), new Vector3(Rf(r, -1, 1), Rf(r, -1, 1), Rf(r, -1, 1)).Normalized());
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = chunkMesh, InstanceCount = n };
            var mi = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Shade(AStoneShader, ("base", Hx("#3e4250")), ("block", 0f), ("lump", 0.3f), ("facet", 1f), ("drip", 0f), ("pits", 0.5f), ("glow", Hx("#3affc0")), ("scum", Hx("#5a3a6a"))) };
            grp.AddChild(mi);
            void Drift(float t)
            {
                for (int i = 0; i < n; i++)
                {
                    var o = d[i]; float x = Mathf.Wrap(o.x0 + t * o.sp, -9f, 9f); float y = o.y;
                    if (SEd(x, o.z, 5.6f, 4.5f) < 1f) y = MathF.Min(y, -1.1f);
                    if (o.z > 3.6f) y = MathF.Min(y, -1.0f);
                    mm.SetInstanceTransform(i, new Transform3D(new Basis(o.ax, t * o.sp * 1.5f) * Basis.FromScale(new Vector3(o.s * 1.3f, o.s, o.s * 1.1f)), new Vector3(x, y, o.z)));
                }
            }
            Drift(0);
            var tw = mi.CreateTween().SetLoops(); tw.TweenMethod(Callable.From<float>(Drift), 0f, 400f, 400.0);
            foreach (var (x, y, z, s) in new[] { (-6.7f, -0.7f, 2.6f, 0.55f), (6.4f, -0.9f, -3.0f, 0.5f), (6.6f, -1.2f, 2.2f, 0.4f) })
            {
                var isl = new Node3D { Position = new Vector3(x, y, z) }; grp.AddChild(isl);
                isl.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = s, BottomRadius = 0.05f, Height = s * 1.6f, RadialSegments = 9, Rings = 3 }, MaterialOverride = rockM, Position = Vector3.Down * s * 0.8f });
                isl.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = s * 0.95f, BottomRadius = s * 0.95f, Height = 0.02f, RadialSegments = 9 }, MaterialOverride = topM });
                for (int k = 0; k < 5; k++) { float a = Rf(r, 0, Mathf.Tau), hh = Rf(r, 0.12f, 0.3f); isl.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, MaterialOverride = Shade(KCrystalShader, ("col", Hx(k % 2 == 0 ? "#30e8b0" : "#ffc040"))), Transform = new Transform3D(new Basis(Vector3.Forward, Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(hh * 0.3f, hh, hh * 0.3f)), new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * Rf(r, 0, s * 0.5f) + Vector3.Up * hh * 0.42f) }); }
                var bob = isl.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); bob.TweenProperty(isl, "position:y", y + 0.15f, Rf(r, 2.5f, 3.5f)); bob.TweenProperty(isl, "position:y", y, Rf(r, 2.5f, 3.5f));
            }
        }
        // the alien ship crossing below on the right, its yellow beam reaching down into the nebula
        {
            var ship = new Node3D(); grp.AddChild(ship);
            var hull = W3M(Hx("#6a6478"), 0.3f, 0.8f);
            ship.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.4f, Height = 0.12f, RadialSegments = 24 }, MaterialOverride = hull });
            ship.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.2f, Height = 0.08f, RadialSegments = 24 }, MaterialOverride = hull, Position = Vector3.Down * 0.1f });
            ship.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.12f, Height = 0.18f, RadialSegments = 16, Rings = 8 }, MaterialOverride = W3M(Hx("#c86a20"), 0.2f, 0.3f, Hx("#ff8a30"), 1.2f), Position = Vector3.Up * 0.08f });
            ship.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.38f, OuterRadius = 0.42f, Rings = 32, RingSegments = 6 }, MaterialOverride = W3M(Hx("#ffd070"), 0.4f, 0, Hx("#ffc040"), 2f), Position = Vector3.Down * 0.04f });
            ship.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.7f, Height = 2.2f, RadialSegments = 24, Rings = 1 }, MaterialOverride = Shade(OBeamShader), Position = Vector3.Down * 1.25f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var a = new Vector3(6.3f, -0.9f, -5.5f); var b = new Vector3(6.1f, -1.1f, 5.5f);
            ship.Position = a;
            var tw = ship.CreateTween().SetLoops(); tw.TweenInterval(3.0);
            tw.TweenProperty(ship, "position", b, 16.0).From(a).SetTrans(Tween.TransitionType.Sine);
            tw.TweenInterval(8.0);
            var spin = ship.CreateTween().SetLoops(); spin.TweenProperty(ship, "rotation:y", Mathf.Tau, 4.0).From(0f);
        }
        // commit
        W3Many(grp, chunkMesh, Shade(AStoneShader, ("base", Hx("#42465a")), ("block", 0f), ("lump", 0.3f), ("facet", 1f), ("drip", 0f), ("pits", 0.5f), ("glow", Hx("#3affc0")), ("scum", Hx("#5a3a6a"))), rocks);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20 }, W3M(Hx("#14161e"), 0.95f), floor, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, Shade(KCrystalShader, ("col", Hx("#30e8b0"))), teal, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 6 }, Shade(KCrystalShader, ("col", Hx("#ffb830"))), gold, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 16, Rings = 10 }, Shade(AStoneShader, ("base", Hx("#5a5a34")), ("block", 0f), ("lump", 0.05f), ("drip", 0f), ("pits", 1.6f), ("glow", Hx("#40ffd0")), ("scum", Hx("#6a5a2a"))), pods);
        W3Many(grp, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.5f, Height = 1, RadialSegments = 10 }, Shade(AStoneShader, ("base", Hx("#7a6230")), ("block", 0f), ("drip", 0f), ("pits", 0.4f), ("glow", Hx("#ffc040"))), tubes);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 10 }, W3M(Hx("#ffd060"), 0.5f, 0, Hx("#ffc040"), 2.4f), mouths, false);
        W3Particles(2, new Color(0.7f, 1f, 0.85f, 0.6f), 120, 6f, 0.12f, 0.018f, LG - 0.5f, LG + 1.5f, 0, Vector3.Up, Vector2.Zero, new Vector2(7f, 5.5f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -6, -8), new Vector3(20, 12, 16));
        CLand(44, "#363a48", 44, "#363a48", ell, 44, "#3a3e4c", false, 1f, Hx("#7affd8"));
    }

    // ---------------------------------------------------------------- Wetlands

    /// Marsh water: dark and still, the grey sky in it (brighter at a glancing angle), rain rings spreading, duckweed
    /// and mud toward the banks (UV.x 0 centre, 1 bank); never over the court.
    const string WMarshShader = "shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec2 ell = vec2(4.35, 3.15);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
float rings(vec2 p, float s, float sp) {
  vec2 g = p * s; vec2 i = floor(g); vec2 f = fract(g) - 0.5 - (vec2(w3h(i), w3h(i + 3.0)) - 0.5) * 0.5;
  float ph = fract(TIME * sp + w3h(i + 7.0));
  return smoothstep(0.04, 0.0, abs(length(f) - ph * 0.4)) * (1.0 - ph) * (1.0 - ph) * step(0.6, w3h(i + 1.0));
}
void fragment() {
  if (pow(pow(abs(wp.x / ell.x), 4.0) + pow(abs(wp.z / ell.y), 4.0), 0.25) < 1.03) discard;
  float n = w3fbm(wp.xz * 0.8 + vec2(TIME * 0.01, 0.0));
  vec3 c = mix(vec3(0.05, 0.07, 0.06), vec3(0.1, 0.13, 0.12), n);
  float fr = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
  c = mix(c, vec3(0.36, 0.41, 0.44), 0.1 + 0.35 * fr);
  float rg = rings(wp.xz, 7.0, 1.1) + rings(wp.xz + 0.37, 11.0, 1.5);
  c += vec3(0.5, 0.55, 0.58) * rg * 0.18;
  float bank = smoothstep(0.7, 1.0, UV.x + (w3fbm(wp.xz * 3.0) - 0.5) * 0.3);
  float weed = smoothstep(0.55, 0.75, w3fbm(wp.xz * 2.2 + 3.0)) * smoothstep(0.4, 0.9, UV.x) * step(0.5, w3n(wp.xz * 45.0) + 0.3);
  c = mix(c, vec3(0.3, 0.42, 0.12) * (0.7 + 0.5 * w3n(wp.xz * 60.0)), weed * 0.8);
  c = mix(c, vec3(0.2, 0.17, 0.11) * (0.8 + 0.3 * w3n(wp.xz * 30.0)), bank * 0.85);
  NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(dFdx(rg) * 4.0, 0.0, dFdy(rg) * 4.0, 0.0)).xyz * 0.2);
  ALBEDO = c; ROUGHNESS = mix(0.05, 0.8, max(bank, weed)); SPECULAR = mix(0.8, 0.3, bank);
}";

    /// A lily pad: a disc with its notch, veins radiating, a paler rim.
    const string WPadShader = "shader_type spatial;\n" + W3Noise + @"
varying vec3 lp; varying vec3 org;
void vertex() { lp = VERTEX; org = MODEL_MATRIX[3].xyz; }
void fragment() {
  float a = atan(lp.z, lp.x), rr = length(lp.xz) * 2.0;
  if (abs(a) < 0.22 * (1.0 - rr * 0.5) && lp.y > -0.4) discard;
  vec3 c = mix(vec3(0.16, 0.3, 0.1), vec3(0.28, 0.42, 0.14), w3h(floor(org.xz * 13.0)));
  c *= 0.85 + 0.2 * smoothstep(0.03, 0.0, abs(fract(a * 2.5) - 0.5) - 0.45);
  c = mix(c, c * 1.25 + vec3(0.04, 0.02, 0.0), smoothstep(0.85, 1.0, rr));
  ALBEDO = c; ROUGHNESS = 0.35; SPECULAR = 0.6;
}";

    /// Wetlands (refs: New folder/wetlands 28-30, built from 28 + 30 and the card's rain): the table on a mossy rise in a
    /// marsh under rain. Muddy moss with puddles round the court, dark still pools all round reflecting the grey sky,
    /// rain rings spreading on them, lily pads with white flowers, reeds and cattails at the banks, mossy boulders, tall
    /// marsh grass bowing in the wind like the card. On your left the great weeping willow on its own island, roots
    /// gripping the bank, its curtains swaying; behind on the right a plank boardwalk on posts crosses the water, a
    /// rowboat tied to it. Mist drifts low over the water.
    void CWetlands(Random r)
    {
        CG = LG;
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f);
        var k = new NK();
        var W = new Vector3(-5.35f, 0, -1.45f);
        // the pools
        var ponds = new (float x, float z, float rx, float rz, float s)[] { (-5.7f, -1.2f, 2.3f, 2.6f, 1f), (-4.9f, 3.3f, 1.4f, 0.95f, 2f), (3.4f, 3.95f, 2.0f, 0.75f, 3f), (6.0f, 0.3f, 1.2f, 3.2f, 4f), (0.9f, -4.7f, 3.2f, 1.0f, 5f), (-2.0f, -4.3f, 1.2f, 0.7f, 6f) };
        float K(float s, float a) => 1 + (W3Fbm(MathF.Cos(a) * 1.7f + s * 3.1f, MathF.Sin(a) * 1.7f + s) - 0.5f) * 0.6f;
        float IslD(float x, float z) => new Vector2((x - W.X) / 1.05f, (z - W.Z) / 0.95f).Length();
        bool Wet(float x, float z, float m = 1f)
        {
            if (IslD(x, z) < 1f || SEd(x, z, ell.X, ell.Y) < 1.03f) return false;
            foreach (var o in ponds) { float dx = (x - o.x) / o.rx, dz = (z - o.z) / o.rz; if (MathF.Sqrt(dx * dx + dz * dz) < K(o.s, MathF.Atan2(dz, dx)) * m) return true; }
            return false;
        }
        var waterM = Shade(WMarshShader, ("ell", ell));
        foreach (var o in ponds)
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int n = 72;
            Vector3 Rp(int i) { float a = Mathf.Tau * i / n, kk = K(o.s, a); return new Vector3(o.x + MathF.Cos(a) * o.rx * kk, 0, o.z + MathF.Sin(a) * o.rz * kk); }
            for (int i = 0; i < n; i++)
            {
                st.SetNormal(Vector3.Up); st.SetUV(Vector2.Zero); st.AddVertex(new Vector3(o.x, 0, o.z));
                st.SetNormal(Vector3.Up); st.SetUV(Vector2.Right); st.AddVertex(Rp(i));
                st.SetNormal(Vector3.Up); st.SetUV(Vector2.Right); st.AddVertex(Rp(i + 1));
            }
            DAdd(grp, st.Commit(), waterM, false).Position = Vector3.Up * 0.012f;
        }
        Vector2 Bank(float m0, float m1)   // a point near a bank: wet at m1, dry at m0 (or the reverse)
        {
            for (int t = 0; t < 300; t++) { float x = Rf(r, -7.5f, 7.5f), z = Rf(r, -6, 5.2f); if (Wet(x, z, m1) && !Wet(x, z, m0)) return new Vector2(x, z); }
            return new Vector2(7, -5);
        }
        // the willow on its island
        DAdd(grp, new SphereMesh { Radius = 1, Height = 0.5f, IsHemisphere = true, RadialSegments = 40, Rings = 8 }, Shade(CStreetShader, ("mode", 45), ("stone", Hx("#4e6a2a")), ("wet_amt", -1f))).Transform = new Transform3D(Basis.FromScale(new Vector3(1.12f, 0.28f, 1.02f)), W + Vector3.Down * 0.02f);
        var strands = new List<Transform3D>();
        {
            var top = W + new Vector3(0.25f, 1.05f, 0.1f);
            NTube(k, DBez(W, W + new Vector3(-0.05f, 0.4f, 0), top - new Vector3(0.15f, 0.3f, 0), top, 14), t => 0.2f * (1 - t * 0.45f) + 0.12f * MathF.Pow(1 - t, 5), 12);
            for (int i = 0; i < 7; i++)   // roots gripping the bank
            {
                float a = i * Mathf.Tau / 7 + Rf(r, -0.3f, 0.3f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                NTube(k, DBez(W + Vector3.Up * 0.25f, W + d * 0.25f + Vector3.Up * 0.12f, W + d * 0.55f + Vector3.Up * 0.02f, W + d * Rf(r, 0.7f, 0.95f) - Vector3.Up * 0.04f, 8), t => 0.075f * (1 - t * 0.8f) + 0.01f, 7);
            }
            // a fallen limb into the water like the ref
            NTube(k, DBez(W + new Vector3(0.2f, 0.35f, 0.15f), W + new Vector3(0.7f, 0.25f, 0.45f), W + new Vector3(1.2f, 0.06f, 0.55f), W + new Vector3(1.6f, 0.0f, 0.65f), 10), t => 0.09f * (1 - t * 0.6f), 9);
            // limbs arching up and out, each forking into whips that droop at their ends; the strands hang from all of
            // them (no leaf clumps: from above a willow is its branches and the curtains falling off them)
            var arcs = new List<List<Vector3>>();
            for (int b = 0; b < 8; b++)
            {
                float a = b * Mathf.Tau / 8 + Rf(r, -0.25f, 0.25f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                var st0 = top + Vector3.Up * Rf(r, -0.1f, 0.15f);
                var end = st0 + d * Rf(r, 0.6f, 0.85f) + Vector3.Up * Rf(r, 0.5f, 0.8f);
                var limb = DBez(st0, st0 + d * 0.2f + Vector3.Up * 0.35f, end - d * 0.15f, end, 9);
                NTube(k, limb, t => 0.075f * (1 - t * 0.75f) + 0.008f, 8);
                arcs.Add(limb);
                for (int c = 0; c < 3; c++)
                {
                    var d2 = d.Rotated(Vector3.Up, Rf(r, -0.8f, 0.8f)); var s0 = limb[Math.Min(8, 5 + c)];
                    var e2 = s0 + d2 * Rf(r, 0.45f, 0.75f) + Vector3.Down * Rf(r, 0.05f, 0.3f);
                    var whip = DBez(s0, s0 + d2 * 0.2f + Vector3.Up * 0.2f, e2 + Vector3.Up * 0.12f, e2, 8);
                    NTube(k, whip, t => 0.02f * (1 - t * 0.7f) + 0.004f, 5);
                    arcs.Add(whip);
                }
            }
            // the curtains
            for (int i = 0; i < 9000; i++)
            {
                var arc = arcs[r.Next(arcs.Count)]; float t = Rf(r, 0.35f, 1f); int ii = Math.Min(arc.Count - 2, (int)(t * (arc.Count - 1)));
                var p = arc[ii].Lerp(arc[ii + 1], Rf(r, 0, 1)) + new Vector3(Rf(r, -0.06f, 0.06f), Rf(r, -0.03f, 0.03f), Rf(r, -0.06f, 0.06f));
                float L = Rf(r, 0.5f, 1.3f) * (1 - Mathf.Clamp((p.Z - 1.0f) * 0.4f, 0, 0.5f)); L = MathF.Min(L, p.Y - 0.12f);
                strands.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Mathf.Pi + Rf(r, -0.12f, 0.12f)) * Basis.FromScale(new Vector3(Rf(r, 0.35f, 0.6f), L, 0.25f)), p));
            }
            for (int i = 0; i < 40; i++) { float a = Rf(r, 0, Mathf.Tau); var q = new Vector3(W.X + MathF.Cos(a) * Rf(r, 0.3f, 1.0f), 0, W.Z + MathF.Sin(a) * Rf(r, 0.3f, 0.9f)); for (int j = 0; j < 6; j++) k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.3f, 0.3f)) * Basis.FromScale(new Vector3(0.9f, Rf(r, 0.12f, 0.28f), 1)), q + new Vector3(Rf(r, -0.05f, 0.05f), 0.05f, Rf(r, -0.05f, 0.05f)))); }
        }
        // reeds and cattails at the banks, lily pads and flowers on the water
        var stalks = new List<Transform3D>(); var heads2 = new List<Transform3D>(); var pads = new List<Transform3D>(); var lilies = new List<Transform3D>(); var hearts = new List<Transform3D>();
        for (int i = 0; i < 90; i++)
        {
            var q = Bank(0.82f, 1.05f); float front = q.Y > 3.4f ? 0.55f : 1f;
            for (int j = 0; j < 16; j++) k.Grass.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * new Basis(Vector3.Right, Rf(r, -0.25f, 0.25f)) * Basis.FromScale(new Vector3(Rf(r, 0.9f, 1.4f), Rf(r, 0.3f, 0.62f) * front, 1)), new Vector3(q.X + Rf(r, -0.14f, 0.14f), 0, q.Y + Rf(r, -0.14f, 0.14f))));
            if (i % 2 == 0)
                for (int j = 0; j < 3; j++)
                {
                    var p = new Vector3(q.X + Rf(r, -0.12f, 0.12f), 0, q.Y + Rf(r, -0.12f, 0.12f)); float h = Rf(r, 0.42f, 0.7f) * front; var tilt = new Basis(new Vector3(Rf(r, -1, 1), 0, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 0.12f));
                    stalks.Add(new Transform3D(tilt * Basis.FromScale(new Vector3(0.012f, h, 0.012f)), p + tilt * (Vector3.Up * h / 2)));
                    heads2.Add(new Transform3D(tilt * Basis.FromScale(new Vector3(0.034f, 0.13f * front + 0.03f, 0.034f)), p + tilt * (Vector3.Up * (h * 0.82f))));
                }
        }
        for (int i = 0; i < 26; i++)
        {
            var q = Bank(0.4f, 0.85f);
            for (int j = 0; j < 7; j++)
            {
                var p = new Vector3(q.X + Rf(r, -0.3f, 0.3f), 0.016f, q.Y + Rf(r, -0.25f, 0.25f)); if (!Wet(p.X, p.Z, 0.9f)) continue; float s = Rf(r, 0.13f, 0.24f);
                pads.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(s, 0.004f, s)), p));
                if (r.NextDouble() < 0.22) { lilies.Add(new Transform3D(Basis.FromScale(new Vector3(0.075f, 0.04f, 0.075f)), p + Vector3.Up * 0.02f)); hearts.Add(new Transform3D(Basis.FromScale(Vector3.One * 0.025f), p + Vector3.Up * 0.04f)); }
            }
        }
        // mossy boulders, half in the water or on the banks
        foreach (var (x, z, s) in new[] { (-3.9f, 3.65f, 0.55f), (-6.3f, 1.9f, 0.7f), (5.0f, 2.85f, 0.5f), (4.9f, -3.4f, 0.6f), (-2.9f, -4.0f, 0.45f), (2.4f, 3.95f, 0.35f), (-7.0f, -3.4f, 0.8f), (6.8f, 3.4f, 0.6f) })
        {
            float sz = z > 3.4f ? s * 0.6f : s;
            k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(new Vector3(sz * 1.3f, sz * 0.75f, sz)), new Vector3(x, sz * 0.15f, z)));
            for (int j = 0; j < 3; j++) k.MossRock.Add(new Transform3D(new Basis(Vector3.Up, Rf(r, 0, 6)) * Basis.FromScale(Vector3.One * sz * Rf(r, 0.25f, 0.4f)), new Vector3(x + Rf(r, -0.5f, 0.5f) * sz, 0.02f, z + Rf(r, -0.4f, 0.4f) * sz)));
        }
        // the boardwalk behind on the right, on posts over the water, and the rowboat tied to it
        {
            var path = new List<Vector3> { new(1.6f, 0, -3.85f), new(3.6f, 0, -3.95f), new(5.3f, 0, -3.1f), new(6.4f, 0, -1.6f), new(7.2f, 0, 0.6f), new(7.6f, 0, 2.8f) };
            var planks = new List<Transform3D>(); var posts = new List<Transform3D>();
            for (int s = 0; s < path.Count - 1; s++)
            {
                var a = path[s]; var b = path[s + 1]; var d = (b - a); float len = d.Length(); d /= len; var side = d.Cross(Vector3.Up);
                float yaw = MathF.Atan2(-d.Z, d.X);
                for (float t = 0; t < len; t += 0.13f)
                {
                    var p = a + d * t + Vector3.Up * (0.13f + Rf(r, -0.008f, 0.008f));
                    planks.Add(new Transform3D(new Basis(Vector3.Up, yaw + Rf(r, -0.04f, 0.04f)) * new Basis(Vector3.Right, Rf(r, -0.03f, 0.03f)) * Basis.FromScale(new Vector3(0.115f, 0.025f, 0.52f * Rf(r, 0.93f, 1.05f))), p));
                }
                for (float t = 0; t < len; t += 0.7f) foreach (int sd in new[] { -1, 1 })
                    {
                        var p = a + d * t + side * sd * 0.3f; float h = sd > 0 || t % 1.4f < 0.7f ? 0.36f : 0.22f;
                        posts.Add(new Transform3D(new Basis(Vector3.Forward, Rf(r, -0.05f, 0.05f)) * Basis.FromScale(new Vector3(0.05f, h + 0.1f, 0.05f)), p + Vector3.Up * (h / 2 - 0.05f)));
                    }
            }
            var woodM = Shade("shader_type spatial;\n" + W3Noise + "\nvarying vec3 wp; varying vec3 org; void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; org = MODEL_MATRIX[3].xyz; }\nvoid fragment() { float h = w3h(floor(org.xz * 9.0)); vec3 c = mix(vec3(0.42, 0.34, 0.24), vec3(0.3, 0.26, 0.2), h) * (0.8 + 0.3 * w3n(vec2(dot(wp.xz, vec2(0.7, 0.7)) * 3.0, wp.y * 80.0 + wp.x * 40.0))); c = mix(c, vec3(0.28, 0.36, 0.14), smoothstep(0.62, 0.8, w3fbm(wp.xz * 4.0 + h * 5.0)) * 0.6); ALBEDO = c; ROUGHNESS = 0.8; }");
            W3Many(grp, new BoxMesh(), woodM, planks);
            W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 8 }, woodM, posts);
            // rowboat
            var boat = new Node3D { Position = new Vector3(6.85f, 0.03f, -0.2f), Rotation = new Vector3(0, 0.15f, 0) }; grp.AddChild(boat);
            float Lb = 1.15f, Wb = 0.24f, Db = 0.16f;
            var hull = XSheet((u, v) => { float wu = Wb * MathF.Pow(MathF.Sin(MathF.PI * Mathf.Clamp(u * 0.92f + 0.04f, 0, 1)), 0.55f), th = (v - 0.5f) * MathF.PI; return new Vector3(wu * MathF.Sin(th), Db - Db * MathF.Cos(th) * (0.55f + 0.45f * MathF.Sin(MathF.PI * u)) + MathF.Pow(2 * u - 1, 4) * 0.08f, (u - 0.5f) * Lb); }, 20, 10);
            boat.AddChild(new MeshInstance3D { Mesh = hull, MaterialOverride = Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + "\nvarying vec3 lp; void vertex() { lp = VERTEX; }\nvoid fragment() { vec3 c = vec3(0.4, 0.31, 0.2) * (0.8 + 0.3 * w3n(vec2(lp.z * 4.0, lp.y * 90.0))); c *= 1.0 - smoothstep(0.012, 0.0, abs(fract(lp.y * 22.0) - 0.5) - 0.45) * 0.35; if (!FRONT_FACING) c *= 0.6; ALBEDO = c; ROUGHNESS = 0.8; }") });
            foreach (float z in new[] { -0.22f, 0.18f }) boat.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Wb * 1.7f, 0.02f, 0.1f) }, MaterialOverride = woodM, Position = new Vector3(0, Db * 0.85f, z) });
            var bob = boat.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine); bob.TweenProperty(boat, "rotation", new Vector3(0.02f, 0.2f, 0.03f), 2.6); bob.TweenProperty(boat, "rotation", new Vector3(-0.015f, 0.12f, -0.02f), 2.8);
        }
        // trees beyond: a second willow far right, alders at the back
        foreach (var (x, z, h) in new[] { (-1.6f, -6.4f, 2.0f), (3.4f, -6.2f, 1.9f), (7.6f, -4.4f, 1.7f), (-7.6f, 1.2f, 1.5f) }) NOak(k, new Vector3(x, 0, z), h, r, 1.1f);
        // marsh grass, tall and bowing in the wind like the card; short and trampled round the court
        NGrassField(k, 15000, r, (x, z) => SEd(x, z, ell.X + 0.05f, ell.Y + 0.05f) > 1 && !Wet(x, z) && IslD(x, z) > 1.05f,
            (x, z) => (SEd(x, z, ell.X + 0.3f, ell.Y + 0.25f) < 1 ? 0.14f : 0.3f + 0.16f * W3Fbm(x * 0.6f, z * 0.6f)) * (z > 3.5f ? 0.55f : 1f));
        NGrassField(k, 3000, r, (x, z) => SEd(x, z, ell.X + 0.05f, ell.Y + 0.05f) < 1 && (MathF.Abs(x) > 3.85f || MathF.Abs(z) > 2.62f), (x, z) => 0.07f, 4.6f, -3.4f, 3.4f);
        NEdge(k, ell, r, 200, 0.15f, 0.6f, 0.05f, 0.2f, 0.2f, 0);
        NCommit(k, grp, "#9ab848", "#80a03a", grassRoot: "#1e3010", grassTip: "#86a84a", rock: "#7a7868", moss: "#56742a", bark: "#4a4234", wind: 1.3f);
        W3Many(grp, NBladeMesh(), Shade(NGrassShader, ("root", Hx("#56782a")), ("tip", Hx("#b8c860")), ("dry_amt", 0f), ("wind", 0.35f), ("shadows", 0f)), strands, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 5 }, W3M(Hx("#5a6a30"), 0.8f), stalks, false);
        W3Many(grp, new CapsuleMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 3 }, W3M(Hx("#5a3a1e"), 0.9f), heads2, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 18 }, Shade(WPadShader), pads, false);
        W3Many(grp, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.15f, Height = 1, RadialSegments = 8 }, W3M(Hx("#f2eee4"), 0.5f), lilies, false);
        W3Many(grp, new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 8, Rings = 4 }, W3M(Hx("#f0c830"), 0.5f), hearts, false);
        // rain, mist low over the water, a heron over the far pools
        W3Particles(1, new Color(0.75f, 0.8f, 0.85f, 0.35f), 900, 0.9f, 7f, 0.012f, LG + 0.1f, LG + 5f, 18, new Vector3(0.12f, -1, 0.05f), Vector2.Zero, new Vector2(8f, 6f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -6, -8), new Vector3(20, 12, 16));
        foreach (var (x, z, ex, ez) in new[] { (-5.6f, -1.0f, 1.8f, 2.0f), (0.9f, -4.7f, 2.6f, 0.6f), (6.0f, 0.3f, 0.8f, 2.6f), (-4.9f, 3.3f, 1.0f, 0.6f) })
        {
            W3Particles(2, new Color(0.55f, 0.6f, 0.6f, 0.07f), 26, 9f, 0.08f, 1.1f, LG + 0.05f, LG + 0.35f, 0, Vector3.Right, new Vector2(x, z), new Vector2(ex, ez));
            w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-6, -3, -6), new Vector3(12, 6, 12));
        }
        XBirds(grp, new Vector3(1.5f, 1.8f, -4.8f), 1, 0.9f, Hx("#8a8a86"), r, 0.8f, false, 4);
        CLand(45, "#4e6428", 45, "#5a6e30", ell, 45, "#526630");
    }

    /// The expansion Field Spells with built worlds (the lab deals them to you).
    static readonly string[] ExpansionFields = { "Shien's Castle of Mist", "Realm of Light", "Harpies' Hunting Ground", "Colosseum - Cage of the Gladiator Beasts", "Canyon", "Acidic Downpour", "Array of Revealing Light", "Centrifugal Field", "Otherworld - The \"A\" Zone", "Wetlands" };

    void ExpansionRows(Action<string, string, (string, Func<Task>)[]> add, string G)
    {
        add(G, "738  Shien's Castle of Mist · built", new (string, Func<Task>)[] { ("A · the Six Samurai's castle at night in violet mist: the keep on your left, a raked gravel court, walls, gate, moat and bridge, crows", () => CityShow("Shien's Castle of Mist", CShienCastle, "mist")) });
        add(G, "739  Realm of Light · built", new (string, Func<Task>)[] { ("A · the Lightsworn city by morning: a great ivory tower and its waterfall on your left, white marble and gold, water channels, a colonnade, domes, doves", () => CityShow("Realm of Light", CRealmOfLight, "radiant")) });
        add(G, "740  Harpies' Hunting Ground · built", new (string, Func<Task>)[] { ("A · the hunting ground in late sun: a terraced sandstone crag with stick nests on your left, claw-scored stones, golden grass, feathers on the wind, hawks, a passing shadow", () => CityShow("Harpies' Hunting Ground", CHarpiesHunt, "hunt")) });
        add(G, "741  Colosseum - Cage of the Gladiator Beasts · built", new (string, Func<Task>)[] { ("A · the arena at dusk: sand-drowned plates with teal light in the joints, beast pens, braziers, the ruined gatehouse and crystal altar on your left", () => CityShow("Colosseum - Cage of the Gladiator Beasts", CColosseum, "arena")) });
        add(G, "742  Canyon · built", new (string, Func<Task>)[] { ("A · the rim: a slickrock shelf over a deep layered gorge, a turquoise river far below, a butte and rope bridge on your left, junipers, hawks below the rim", () => CityShow("Canyon", CCanyon, "canyon")) });
        add(G, "743  Acidic Downpour · built", new (string, Func<Task>)[] { ("A · a ruined court in violet acid rain: the card's rock golem melting on your left, honeycombed walls, a rusted fence, bubbling pools, steam, dead trees, a mine cart", () => CityShow("Acidic Downpour", CAcidic, "acid")) });
        add(G, "744  Array of Revealing Light · built", new (string, Func<Task>)[] { ("A · a hilltop rune court at dusk: red and blue light in the slab joints, the stepped obelisk and its turning light ring on your left, orb pedestals, lanterns, banners, weapon racks, pines", () => CityShow("Array of Revealing Light", CArray, "array")) });
        add(G, "745  Centrifugal Field · built", new (string, Func<Task>)[] { ("A · a stone platform hanging in a rainbow vortex: a gold spiral round the table, the bronze gyroscope and its core of fire on your left, pylons with fire in their slots, rocks orbiting", () => CityShow("Centrifugal Field", CCentrifugal, "vortex")) });
        add(G, "746  Otherworld - The \"A\" Zone · built", new (string, Func<Task>)[] { ("A · a jagged asteroid in a green-gold nebula: craters, teal and gold crystals, alien pods and tubes, green pools, the alien shell with glowing membranes on your left, drifting rocks and islets, the alien ship and its beam", () => CityShow("Otherworld - The \"A\" Zone", COtherworld, "nebula")) });
        add(G, "747  Wetlands · built", new (string, Func<Task>)[] { ("A · a marsh in the rain: mossy rise with puddles round the table, dark pools with rain rings, lily pads, reeds and cattails, mossy boulders, tall grass in the wind, the weeping willow on its island on your left, boardwalk and rowboat behind on the right, mist on the water", () => CityShow("Wetlands", CWetlands, "marsh")) });
    }
}
