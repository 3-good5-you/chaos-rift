using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Round 3 Lab rows 501-502 (2026-11-23): Field Spell worlds as real 3D, the pilot for Umi and Mountain (the user found
/// the 2D paintings from code too crude). Each sample: the Field Spell goes to your Field Zone, then its world rises.
/// Umi: U1 the sea inside the table's frame / U2 the table adrift on the open ocean / U3 the same in a storm.
/// Mountain: M1 the table on a summit over a cloud sea / M2 a miniature range inside the frame / M3 a plateau between
/// towering ridges. Water = Gerstner swells with fresnel, sky reflection, sun glints and foam; terrain = a lit,
/// shadowed heightfield (ridged noise) with rock, grass and snow by height and slope; clouds = a drifting layer.
public partial class DuelField
{
    void World3DRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        const string G = "3D FIELD SPELL PILOT · PICK ONE PER ROW";
        // 503: the reveal's sound, Master Duel field-transformation sounds (never used in this game before): shatter S1-S4, burn F1-F4
        var opts = new List<(string, Func<Task>)>();
        string[] sh = { "SE_FIELD_MAT032_PHASE4_P", "SE_FIELD_MAT016_PHASE2_P", "SE_FIELD_MAT038_PHASE2_P", "SE_FIELD_MAT048_PHASE2_P" };
        string[] bu = { "SE_FIELD_MAT001_PHASE4_P", "SE_FIELD_MAT005_PHASE3_P", "SE_FIELD_MAT020_PHASE2_P", "SE_FIELD_MAT008_PHASE3_P" };
        for (int i = 0; i < 4; i++) { var s1 = sh[i]; opts.Add(($"S{i + 1} · shatter + {s1[9..].Replace("_P", "").ToLowerInvariant()}", () => W3Demo("Mountain", 1, s1))); }
        for (int i = 0; i < 4; i++) { var s1 = bu[i]; opts.Add(($"F{i + 1} · burn + {s1[9..].Replace("_P", "").ToLowerInvariant()}", () => W3Demo("Mountain", 2, s1))); }
        add(G, "503  Reveal sound (shatter S1-S4 or burn F1-F4)", opts.ToArray());
        WorldRows(add);   // 601+: every other Field Spell's world, by category (DuelField.FxLab.Worlds.cs)
    }

    // ---------------------------------------------------------------- shared

    const string W3Noise = @"
float w3h(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float w3n(vec2 p) { vec2 i = floor(p), f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
  return mix(mix(w3h(i), w3h(i + vec2(1, 0)), u.x), mix(w3h(i + vec2(0, 1)), w3h(i + vec2(1, 1)), u.x), u.y); }
float w3fbm(vec2 p) { float v = 0.0, a = 0.5; for (int i = 0; i < 6; i++) { v += a * w3n(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p; a *= 0.5; } return v; }
float w3ridge(vec2 p) { float v = 0.0, a = 0.55, w = 1.0; for (int i = 0; i < 7; i++) { float n = 1.0 - abs(w3n(p) * 2.0 - 1.0); n = n * n; v += a * n * w; w = clamp(n * 1.6, 0.0, 1.0); p = mat2(vec2(1.7, 1.1), vec2(-1.1, 1.7)) * p; a *= 0.5; } return v; }
float w3box(vec2 p, vec2 b) { vec2 q = abs(p) - b; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }
";

    /// The mat slab (its shader paints the mat): hidden while the 3D world takes its place.
    MeshInstance3D? W3Mat() => world.GetChildren().OfType<MeshInstance3D>().FirstOrDefault(m => m.MaterialOverride is ShaderMaterial sm && sm.Shader?.Code.Contains("has_mat_them") == true);

    /// The mat and the slabs under it (the table), hidden for a world seen through the table.
    IEnumerable<MeshInstance3D> W3TableSlabs() => world.GetChildren().OfType<MeshInstance3D>()
        .Where(m => m.Mesh is ArrayMesh && Mathf.Abs(m.Position.X) < 0.01f && Mathf.Abs(m.Position.Z) < 0.01f && m.Position.Y is > -0.3f and < 0f).ToList();

    /// A rounded rect outline (counter-clockwise from +x), corner arcs of `seg` steps.
    static List<Vector2> W3Loop(float w, float d, float r, int seg = 10)
    {
        var pts = new List<Vector2>();
        var cs = new[] { new Vector2(w / 2 - r, d / 2 - r), new Vector2(-(w / 2 - r), d / 2 - r), new Vector2(-(w / 2 - r), -(d / 2 - r)), new Vector2(w / 2 - r, -(d / 2 - r)) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= seg; i++) { float a = (c + i / (float)seg) * Mathf.Pi / 2; pts.Add(cs[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
        return pts;
    }

    /// A band between two rounded loops: a flat ring at y (normal up), or a wall from y0 to y1 along one loop.
    static void W3Band(SurfaceTool st, List<Vector2> a, List<Vector2> b, float ya, float yb, Func<int, Vector3> normal)
    {
        for (int i = 0; i < a.Count; i++)
        {
            int j = (i + 1) % a.Count;
            Vector3 A0 = new(a[i].X, ya, a[i].Y), A1 = new(a[j].X, ya, a[j].Y), B0 = new(b[i].X, yb, b[i].Y), B1 = new(b[j].X, yb, b[j].Y);
            var n = normal(i);
            foreach (var v in new[] { A0, B0, A1, A1, B0, B1 }) { st.SetNormal(n); st.AddVertex(v); }
        }
    }

    // The opening in the table the world is seen through: inside the mat's own border (its gold double line stays).
    // the field's border = the mat's outer band and its OUTER line (the mat shader's line at rbox(p, size/2 - 0.12, 0.35) = -0.05);
    // the opening starts just inside it (the inner line goes with the mat)
    const float OpenHX = MatW / 2 - 0.19f, OpenHZ = MatD / 2 - 0.19f, OpenR = 0.28f;

    /// Reveal styles (row 503): how the mat gives way to the Field Spell's world.
    static readonly string[] W3RevealNames = { "A · iris: opens from the Field Zone", "B · shatter: the mat breaks into tiles", "C · burn: the mat burns away from the Field Zone", "D · sweep: a gold line wipes across" };

    /// The mat with a hole: its own shader, plus a cut inside the opening that grows with `reveal` in one of four
    /// styles, with a glowing edge where it is opening. Returns the masked copy (its parameters copied from the mat).
    ShaderMaterial W3MaskedMat(ShaderMaterial orig)
    {
        string code = orig.Shader.Code;
        code = code.Replace("void vertex() { lp = VERTEX; }", @"uniform float reveal = 0.0;
uniform int rstyle = 0;
uniform vec2 rorg = vec2(0.0);
uniform vec2 open_half = vec2(3.0, 2.0);
uniform float open_r = 0.3;
uniform vec3 rim_col : source_color = vec3(1.0, 0.78, 0.4);
void vertex() { lp = VERTEX; }");
        code = code.Replace("vec2 p = lp.xz;", @"vec2 p = lp.xz;
  float open_glow = 0.0;
  if (lp.y > 0.03 && rbox(p, open_half, open_r) < 0.0) {
    float k;
    if (rstyle == 0) k = reveal * 9.5 - length(p - rorg);
    else if (rstyle == 1) { vec2 c = floor(p * 2.4); k = reveal * 1.35 - h(c + 0.37) - length(c / 2.4 - rorg) * 0.03; }
    else if (rstyle == 2) k = reveal * 1.6 - (fbm(p * 0.9 + 3.0) * 0.7 + length(p - rorg) / 12.0);
    else k = reveal * 8.4 - (p.x - rorg.x);
    if (k > 0.0) discard;
    float w = rstyle == 1 ? 0.04 : (rstyle == 2 ? 0.05 : 0.35);
    open_glow = smoothstep(-w, 0.0, k) * step(0.001, reveal) * step(reveal, 0.999);
  }");
        code = code.Replace("  EMISSION = em * dk;", "  EMISSION = em * dk + rim_col * open_glow * 4.0;\n  ALBEDO = mix(ALBEDO, rim_col, open_glow * 0.6);");
        var m = new ShaderMaterial { Shader = ShaderOf(code) };   // cached + on the world's warm list
        foreach (var u in orig.Shader.GetShaderUniformList())
        {
            var name = (string)((Godot.Collections.Dictionary)u)["name"];
            m.SetShaderParameter(name, orig.GetShaderParameter(name));
        }
        m.SetShaderParameter("open_half", new Vector2(OpenHX, OpenHZ)); m.SetShaderParameter("open_r", OpenR);
        return m;
    }

    /// The table opened up: the mat keeps its border (masked copy of its shader), the slabs under it become rings with
    /// their own materials, and a dark wall runs from the mat down to the basin's floor. Returns the mask material.
    ShaderMaterial W3Frame(float basin, int rstyle, Vector3 org, Action<Node3D?> hide, List<Action> restore)
    {
        var mat = W3Mat()!;
        var origMat = (ShaderMaterial)mat.MaterialOverride;
        var mask = W3MaskedMat(origMat);
        mask.SetShaderParameter("rstyle", rstyle); mask.SetShaderParameter("rorg", new Vector2(org.X, org.Z));
        mat.MaterialOverride = mask;
        restore.Add(() => { if (IsInstanceValid(mat)) mat.MaterialOverride = origMat; });
        var open = W3Loop(OpenHX * 2, OpenHZ * 2, OpenR);
        Vector3 Out(List<Vector2> l, int i, float sgn) { var p = l[(i + 1) % l.Count] - l[(i + l.Count - 1) % l.Count]; return new Vector3(p.Y, 0, -p.X).Normalized() * sgn; }
        ArrayMesh Build(Action<SurfaceTool> f) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); f(st); return st.Commit(); }
        foreach (var s in W3TableSlabs().Where(s => s != mat))
        {
            // the same slab, as a ring round the opening
            var box = s.Mesh.GetAabb();
            float w = box.Size.X, d = box.Size.Z, top = s.Position.Y + box.End.Y, bot = s.Position.Y + box.Position.Y;
            var outer = W3Loop(w, d, MatCorner + (w - MatW) / 2);
            var m = s.MaterialOverride is BaseMaterial3D bm ? (BaseMaterial3D)bm.Duplicate() : null;
            if (m != null) m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            Tmp(new MeshInstance3D { Mesh = Build(st => { W3Band(st, open, outer, top, top, _ => Vector3.Up); W3Band(st, outer, outer, top, bot, i => Out(outer, i, 1)); W3Band(st, open, outer, bot, bot, _ => Vector3.Down); }),
                MaterialOverride = (Material?)m ?? s.MaterialOverride, CastShadow = s.CastShadow }, world);
            hide(s);
        }
        var wall = new StandardMaterial3D { AlbedoColor = Pm.Stone * 0.35f, Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Tmp(new MeshInstance3D { Mesh = Build(st => { W3Band(st, open, open, 0.0f, basin, i => Out(open, i, -1)); }), MaterialOverride = wall }, world);
        return mask;
    }

    MeshInstance3D W3Plane(Vector2 size, int subdiv, Vector3 at, ShaderMaterial m)
    {
        var q = Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = size, SubdivideWidth = subdiv, SubdivideDepth = (int)(subdiv * size.Y / size.X) }, MaterialOverride = m, Position = at,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        return q;
    }

    /// The Field Spell goes to your Field Zone, then the mat opens (reveal style) and the world rises in the opening.
    async Task W3Demo(string card, int rstyle, string? sound = null)
    {
        var hidden = new List<Node3D>();
        var restore = new List<Action>();
        void Hide(Node3D? n) { if (n != null && n.Visible) { n.Visible = false; hidden.Add(n); } }
        try
        {
            R3Note($"{card} · 3D inside the table's border · reveal {W3RevealNames[rstyle]}");
            var v = Of(0, card);
            Place(v, HandOf(0, 0, 1, true));
            await Wait(0.35);
            Move(v, FieldSt(0), 0, 0.45f, 0.6f);
            Cue("flip_st");
            await Wait(0.6);
            Cue("rays_spell");
            var mask = W3Frame(-1.15f, rstyle, ZonePos(Loc.Field, 0, 0), Hide, restore);
            var mats = card == "Umi" ? W3Sea(0, Hide) : W3Mountains(1, Hide);
            R3Tween(mask, "reveal", 0, 1, rstyle == 1 ? 1.4 : 1.9, Tween.TransitionType.Sine);
            if (sound != null) Sfx(sound);
            foreach (var m in mats) R3Tween(m, "rise", 0, 1, 2.6, Tween.TransitionType.Cubic);
            await Wait(10.0);
        }
        finally
        {
            foreach (var r in restore) r();
            foreach (var n in hidden) if (IsInstanceValid(n)) n.Visible = true;
        }
    }

    // ---------------------------------------------------------------- the sea

    const string W3WaterBody = @"
uniform float rise = 0.0;
uniform float amp = 1.0;
uniform float storm = 0.0;
uniform vec3 deep : source_color = vec3(0.01, 0.06, 0.16);
uniform vec3 shallow : source_color = vec3(0.04, 0.32, 0.45);
uniform vec3 sky_top : source_color = vec3(0.25, 0.45, 0.75);
uniform vec3 sky_low : source_color = vec3(0.75, 0.85, 0.92);
uniform vec3 sun_col : source_color = vec3(1.0, 0.92, 0.75);
uniform vec3 sun_dir = vec3(-0.45, 0.55, -0.7);
uniform vec2 zones[28];
uniform int zone_count = 0;
uniform float table_foam = 0.0;
uniform float nscale = 1.0;
uniform float clip_xz = 1.0;
uniform float cut = 0.0;
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;   // 1: only inside the table's rounded opening
varying vec3 wpos;
varying vec3 wnrm;
varying float crest;
void waves(vec2 p, float t, out vec3 d, out vec3 n, out float c) {
  d = vec3(0.0); n = vec3(0.0, 1.0, 0.0); c = 0.0;
  for (int i = 0; i < 7; i++) {
    float fi = float(i);
    float ang = -0.75 + (w3h(vec2(fi, 3.0)) - 0.5) * 1.3 + (fi < 2.0 ? 0.0 : 0.3);
    vec2 dir = vec2(cos(ang), sin(ang));
    float L = (fi < 2.0 ? 3.2 : 2.2 / (fi * 0.6)) * (1.0 + storm * 0.8);
    float k = 6.2832 / L;
    float A = L * 0.028 * amp * rise * (1.0 + storm * 0.4);
    float Q = 0.55 / (k * A * 7.0 + 0.001);
    float w = sqrt(9.8 * k) * 0.55;
    float f = k * dot(dir, p) - w * t + fi * 1.7;
    d.xz += Q * A * dir * cos(f);
    d.y += A * sin(f);
    n.xz -= dir * k * A * cos(f);
    n.y -= Q * k * A * sin(f);
    c += max(sin(f), 0.0) * A * k;
  }
}
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  vec3 d, n; float c;
  waves(w.xz, TIME, d, n, c);
  d.xz *= clip_xz;   // the sea inside the frame keeps its edge (no swell over the rim)
  VERTEX += d;
  wpos = w + d; wnrm = normalize(vec3(n.x * nscale, n.y, n.z * nscale)); crest = c / max(amp * rise, 0.05);
}
void fragment() {
  if (cut > 0.5 && w3box(wpos.xz, open_half - open_r) - open_r > 0.0) discard;
  vec3 N = normalize(wnrm + vec3(w3n(wpos.xz * 9.0 + TIME * 0.6) - 0.5, 0.0, w3n(wpos.xz * 9.0 - TIME * 0.5 + 7.0) - 0.5) * 0.12);
  vec3 V = normalize(CAMERA_POSITION_WORLD - wpos);
  vec3 L = normalize(sun_dir);
  float fres = 0.02 + 0.98 * pow(1.0 - max(dot(N, V), 0.0), 5.0);
  vec3 R = reflect(-V, N);
  float cl = smoothstep(0.45, 0.8, w3fbm(R.xz / max(R.y, 0.08) * 0.6 + TIME * 0.01));
  vec3 sky = mix(sky_low, sky_top, pow(clamp(R.y, 0.0, 1.0), 0.6));
  sky = mix(sky, mix(sky_low, vec3(1.0), 0.5) * (1.0 - storm * 0.5), cl * 0.6);
  float h = clamp(crest * 0.6, 0.0, 1.0);
  vec3 body = mix(deep, shallow, h * 0.8 + pow(max(dot(V, -L + N * 0.6), 0.0), 3.0) * 0.6 * h);
  vec3 col = mix(body, sky, clamp(fres * 1.6, 0.0, 1.0));
  col += sun_col * pow(max(dot(R, L), 0.0), 420.0) * 4.0 * (1.0 - storm * 0.7);
  col += sun_col * pow(max(dot(R, L), 0.0), 40.0) * 0.15 * (1.0 - storm * 0.7);
  float foam_n = w3fbm(wpos.xz * 4.0 + vec2(TIME * 0.15, -TIME * 0.1));
  float foam = smoothstep(1.05 - storm * 0.25, 1.35 - storm * 0.25, crest + (foam_n - 0.5) * 0.5) * smoothstep(0.42, 0.62, foam_n);
  float edge = table_foam * smoothstep(0.35, 0.0, w3box(wpos.xz, vec2(3.75, 2.55))) * smoothstep(0.5, 0.7, w3fbm(wpos.xz * 9.0 + TIME * 0.6)) * 0.7;
  col = mix(col, vec3(0.9, 0.95, 0.97) * (1.0 - storm * 0.25), clamp(foam + edge, 0.0, 1.0) * 0.9);
  // dark wells under the zones (only when the sea is the table)
  float well = 0.0;
  for (int i = 0; i < 28; i++) { if (i >= zone_count) break; well = max(well, smoothstep(0.06, -0.04, w3box(wpos.xz - zones[i], vec2(0.3, 0.44)))); }
  col = mix(col, col * 0.35, well * 0.7);
  ALBEDO = col;
}";

    static readonly string W3WaterShader = "shader_type spatial;\nrender_mode unshaded, cull_disabled;\n" + W3Noise + W3WaterBody;

    List<ShaderMaterial> W3Sea(int variant, Action<Node3D?> hide)
    {
        var mats = new List<ShaderMaterial>();
        bool storm = variant == 2;
        var m = Shade(W3WaterShader, ("storm", storm ? 1f : 0f));
        if (storm)
        {
            m.SetShaderParameter("deep", new Color(0.01f, 0.03f, 0.06f)); m.SetShaderParameter("shallow", new Color(0.05f, 0.18f, 0.22f));
            m.SetShaderParameter("sky_top", new Color(0.08f, 0.09f, 0.12f)); m.SetShaderParameter("sky_low", new Color(0.32f, 0.35f, 0.4f));
            m.SetShaderParameter("sun_col", new Color(0.7f, 0.75f, 0.85f));
        }
        if (variant == 0)
        {
            // the sea is the table: a basin under the rim, the storm palette (picked), the water cut to the opening
            m.SetShaderParameter("storm", 1f);
            m.SetShaderParameter("deep", new Color(0.01f, 0.035f, 0.07f)); m.SetShaderParameter("shallow", new Color(0.06f, 0.24f, 0.3f));
            m.SetShaderParameter("sky_top", new Color(0.1f, 0.12f, 0.16f)); m.SetShaderParameter("sky_low", new Color(0.4f, 0.44f, 0.5f));
            m.SetShaderParameter("sun_col", new Color(0.75f, 0.8f, 0.9f));
            var zones = new List<Vector2>();
            foreach (int sd in new[] { 0, 1 })
            {
                for (int i = 0; i < 5; i++) foreach (var l in new[] { Loc.Monster, Loc.Spell }) { var z = ZonePos(l, i, sd); zones.Add(new Vector2(z.X, z.Z)); }
                foreach (var l in new[] { Loc.Field, Loc.Grave, Loc.Deck, Loc.Extra }) { var z = ZonePos(l, 0, sd); zones.Add(new Vector2(z.X, z.Z)); }
            }
            m.SetShaderParameter("zones", zones.ToArray()); m.SetShaderParameter("zone_count", zones.Count);
            m.SetShaderParameter("amp", 0.42f); m.SetShaderParameter("nscale", 1.6f); m.SetShaderParameter("cut", 1f);
            W3Plane(new Vector2(OpenHX * 2 + 0.3f, OpenHZ * 2 + 0.3f), 300, new Vector3(0, -0.36f, 0), m);
        }
        else
        {
            // the open ocean all around, the table standing in it with foam at its edge
            m.SetShaderParameter("zones", new Vector2[28]); m.SetShaderParameter("table_foam", 1f);
            m.SetShaderParameter("amp", storm ? 1.0f : 0.8f);
            W3Plane(new Vector2(70, 50), 420, new Vector3(0, storm ? -1.0f : -0.55f, -8), m);
        }
        mats.Add(m);
        return mats;
    }

    /// A storm: now and then the world flashes white (the sky and the sea light up for a moment).
    async Task W3Lightning()
    {
        var r = new Random(3);
        var flash = Tmp(new ColorRect { Size = new Vector2(W, H), Color = new Color(0.85f, 0.9f, 1f, 0), MouseFilter = MouseFilterEnum.Ignore });
        for (int i = 0; i < 6 && IsInstanceValid(flash); i++)
        {
            await Wait(1.2 + r.NextDouble() * 1.6);
            if (!IsInstanceValid(flash)) return;
            var tw = flash.CreateTween();
            tw.TweenProperty(flash, "color:a", 0.35f, 0.05); tw.TweenProperty(flash, "color:a", 0.05f, 0.08);
            tw.TweenProperty(flash, "color:a", 0.25f, 0.05); tw.TweenProperty(flash, "color:a", 0f, 0.4);
        }
    }

    // ---------------------------------------------------------------- the mountains

    /// mode 0 summit (the table on a peak, everything falls away to valleys far below), 1 a miniature range inside the
    /// frame, 2 a plateau with ridges towering at both sides. Lit by the duel's sun (shadows), rock / grass / snow.
    const string W3TerrainBody = @"
uniform float rise = 0.0;
uniform float mode = 0.0;
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;
uniform vec3 rock : source_color = vec3(0.42, 0.33, 0.26);
uniform vec3 rock2 : source_color = vec3(0.3, 0.28, 0.27);
uniform vec3 grass : source_color = vec3(0.2, 0.3, 0.12);
uniform vec3 snow : source_color = vec3(0.92, 0.94, 0.98);
varying vec3 wpos;
varying vec3 wn;
float height(vec2 p) {
  float r = w3ridge(p * (mode > 0.5 && mode < 1.5 ? 0.9 : 0.16) + 3.0);
  float d = w3box(p, vec2(3.7, 2.5));                                          // distance from the table's edge
  if (mode < 0.5) {                                                             // summit: cliffs drop from the table's rim
    if (d < 0.25) return -1.2;                                                  // under the table
    float drop = smoothstep(0.25, 3.5, d);
    return mix(-0.3 - r * 0.2, -9.0 + r * 6.5, drop);
  } else if (mode < 1.5) {                                                      // inside the frame: a model range, seen through it
    float od = w3box(p, open_half - open_r) - open_r;                        // < 0 inside the opening
    float hgt = -1.12 + r * 1.0;
    return min(mix(hgt, -0.12, smoothstep(-0.18, 0.0, od)), -0.1);
  }
  float side = smoothstep(4.2, 6.5, abs(p.x)) * smoothstep(9.0, 3.0, abs(p.y + 1.0));   // ridges at both sides
  float plateau = smoothstep(0.0, 2.0, d);
  return mix(-0.25, -3.0 + r * 3.0, plateau) + side * (r * 6.5 + 1.5);
}
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float e = mode > 0.5 && mode < 1.5 ? 0.02 : 0.12;
  float h0 = height(w.xz);
  float hx = height(w.xz + vec2(e, 0.0)), hz = height(w.xz + vec2(0.0, e));
  float base = mode > 0.5 && mode < 1.5 ? -1.12 : -9.0;
  float y = mix(base, h0, rise);
  VERTEX.y = y;
  vec3 n = normalize(vec3(h0 - hx, e, h0 - hz));
  NORMAL = normalize(mix(vec3(0.0, 1.0, 0.0), n, rise));
  wpos = vec3(w.x, y, w.z); wn = NORMAL;
}
void fragment() {
  if (mode > 0.5 && mode < 1.5 && w3box(wpos.xz, open_half - open_r) - open_r > 0.0) discard;   // only inside the opening
  float slope = 1.0 - wn.y;
  float detail = w3fbm(wpos.xz * (mode > 0.5 && mode < 1.5 ? 14.0 : 5.0)) * 0.7 + w3fbm(wpos.xz * (mode > 0.5 && mode < 1.5 ? 40.0 : 16.0)) * 0.3;
  float strata = w3n(vec2(wpos.y * (mode > 0.5 && mode < 1.5 ? 40.0 : 6.0), wpos.x * 0.3));
  vec3 r = mix(rock2, rock, detail) * (0.75 + 0.35 * strata);
  float top = mode > 0.5 && mode < 1.5 ? (wpos.y + 1.12) / 1.0 : (mode < 0.5 ? (wpos.y + 9.0) / 8.5 : (wpos.y + 3.0) / 9.0);
  vec3 c = mix(grass * (0.8 + 0.4 * detail), r, smoothstep(0.12, 0.35, slope + (top - 0.25) * 0.8));
  float rimd = w3box(wpos.xz, vec2(3.7, 2.5));
  float sn = smoothstep(0.62, 0.72, top + detail * 0.15 - slope * 0.35) * (mode < 0.5 ? smoothstep(1.2, 3.0, rimd) : 1.0);
  c = mix(c, snow * (0.85 + 0.15 * detail), sn);
  ALBEDO = c;
  ROUGHNESS = mix(0.95, 0.6, sn);
  SPECULAR = 0.2;
}";

    static readonly string W3TerrainShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + W3TerrainBody;

    /// A layer of cloud: soft, drifting, lit from above, thinning at its holes.
    const string W3CloudBody = @"
uniform float rise = 0.0;
uniform float cover = 0.5;
uniform vec3 lit : source_color = vec3(0.97, 0.97, 1.0);
uniform vec3 shade : source_color = vec3(0.6, 0.66, 0.76);
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wpos.xz * 0.18 + vec2(TIME * 0.02, TIME * 0.008);
  float n = w3fbm(p) * 0.7 + w3fbm(p * 3.1 + 5.0) * 0.3;
  float m = smoothstep(cover, cover + 0.2, n);
  float l = smoothstep(cover, cover + 0.45, w3fbm(p - vec2(0.03, 0.03)) * 0.7 + w3fbm(p * 3.1 + 5.0) * 0.3);
  ALBEDO = mix(shade, lit, l);
  ALPHA = m * rise * 0.95 * smoothstep(0.0, 1.2, w3box(wpos.xz, vec2(3.7, 2.5)));
}";

    static readonly string W3CloudShader = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n" + W3Noise + W3CloudBody;

    List<ShaderMaterial> W3Mountains(int variant, Action<Node3D?> hide)
    {
        var mats = new List<ShaderMaterial>();
        var t = Shade(W3TerrainShader, ("mode", (float)variant));
        mats.Add(t);
        if (variant == 1)
        {
            var q = W3Plane(new Vector2(OpenHX * 2 + 0.1f, OpenHZ * 2 + 0.1f), 340, Vector3.Zero, t);
            q.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        }
        else
        {
            var q = W3Plane(new Vector2(80, 60), 360, new Vector3(0, 0, -10), t);
            q.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            var c = Shade(W3CloudShader, ("cover", variant == 0 ? 0.48f : 0.55f));
            W3Plane(new Vector2(80, 60), 4, new Vector3(0, variant == 0 ? -3.2f : -1.6f, -10), c);
            mats.Add(c);
        }
        return mats;
    }
}
