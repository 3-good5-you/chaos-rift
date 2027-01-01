using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The diorama kit for Field Spell worlds (2026-11-23, after Umi + Mountain were locked): everything sits inside the
/// field's outer edge (W3Frame's opening), between the basin floor (-1.15) and just under the cards (-0.06).
/// Ground: one shader with 9 landforms (GroundKind) whose height is mirrored on the CPU (GroundH) so props stand on it.
/// Water / swamp reuse the locked sea shader; lava, mist, props (MultiMesh), particles and lights are helpers here.
/// A world's parts rise together: shader "rise" uniforms (W3Rise) and nodes that grow from the floor (W3Grow).
public partial class DuelField
{
    const float W3Floor = -1.15f, W3Top = -0.06f;
    readonly List<ShaderMaterial> w3Rise = new();
    readonly List<Node3D> w3Grow = new();
    readonly List<GpuParticles3D> w3Fx = new();

    enum GroundKind { Mountains, Hills, Plains, Canyon, Volcano, Dunes, Flat, Spikes, Island, Crater }   // Crater: low inside a box, walls rising toward the opening edge

    sealed record GroundSpec(GroundKind Kind, float Floor, float Amp, float Freq, float Seed, Color Low, Color Mid, Color High, Color Cliff,
        float Snow = 0, Color? Glow = null, float GlowAmt = 0, float Grass = 0, float Cracks = 0, Vector2 Center = default, float Radius = 1.5f);

    // ---------------------------------------------------------------- noise, mirrored from W3Noise (GLSL) for the CPU

    static float W3Fr(float x) => x - MathF.Floor(x);
    static float W3H(float x, float y)
    {
        float qx = W3Fr(x * 0.1031f), qy = W3Fr(y * 0.1031f), qz = qx;
        float d = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
        qx += d; qy += d; qz += d;
        return W3Fr((qx + qy) * qz);
    }
    static float W3N(float x, float y)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), fx = x - ix, fy = y - iy;
        float ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
        float a = W3H(ix, iy), b = W3H(ix + 1, iy), c = W3H(ix, iy + 1), d = W3H(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
    }
    static float W3Fbm(float x, float y)
    {
        float v = 0, a = 0.5f;
        for (int i = 0; i < 6; i++) { v += a * W3N(x, y); (x, y) = (1.6f * x - 1.2f * y, 1.2f * x + 1.6f * y); a *= 0.5f; }
        return v;
    }
    static float W3Ridge(float x, float y)
    {
        float v = 0, a = 0.55f, w = 1;
        for (int i = 0; i < 7; i++) { float n = 1 - MathF.Abs(W3N(x, y) * 2 - 1); n *= n; v += a * n * w; w = Mathf.Clamp(n * 1.6f, 0, 1); (x, y) = (1.7f * x - 1.1f * y, 1.1f * x + 1.7f * y); a *= 0.5f; }
        return v;
    }
    static float W3Box(float px, float py, float bx, float by)
    {
        float qx = MathF.Abs(px) - bx, qy = MathF.Abs(py) - by;
        return new Vector2(MathF.Max(qx, 0), MathF.Max(qy, 0)).Length() + MathF.Min(MathF.Max(qx, qy), 0);
    }
    static float W3S(float e0, float e1, float x) { float t = Mathf.Clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); }

    /// The ground's height at (x, z) world, the same as the shader's gh().
    static float GroundH(GroundSpec g, float x, float z)
    {
        float qx = x * g.Freq + g.Seed, qy = z * g.Freq + g.Seed * 0.7f;
        float h = g.Kind switch
        {
            GroundKind.Mountains => g.Floor + W3Ridge(qx * 0.9f + 3, qy * 0.9f + 3) * g.Amp,
            GroundKind.Hills => g.Floor + W3Fbm(qx, qy) * g.Amp,
            GroundKind.Plains => g.Floor + W3Fbm(qx * 0.6f, qy * 0.6f) * g.Amp * 0.35f + W3S(-0.8f, -2.2f, z) * g.Amp * W3Fbm(qx * 1.5f + 5, qy * 1.5f + 5),
            GroundKind.Canyon => g.Floor + g.Amp * W3S(0.8f, 1.1f, MathF.Abs(x * 0.6f + 0.15f * MathF.Sin(z * 1.3f))) * (0.82f + 0.18f * W3Fbm(qx * 2, qy * 2)) + W3Fbm(qx * 3, qy * 3) * 0.06f,
            GroundKind.Volcano => g.Floor + Volcano(g, x, z) + W3Fbm(qx, qy) * g.Amp * 0.12f,
            GroundKind.Dunes => g.Floor + g.Amp * (0.5f + 0.5f * MathF.Sin(qx * 2.2f + W3Fbm(qx * 0.7f, qy * 0.7f) * 4)) * 0.55f + W3Fbm(qx, qy) * g.Amp * 0.3f,
            GroundKind.Flat => g.Floor + W3Fbm(qx * 3, qy * 3) * g.Amp * 0.1f,
            GroundKind.Spikes => g.Floor + MathF.Pow(W3Ridge(qx * 1.6f, qy * 1.6f), 2) * g.Amp,
            GroundKind.Crater => g.Floor + g.Amp * W3S(-0.4f, 0.5f, W3Box(x - g.Center.X, z - g.Center.Y, g.Radius, g.Radius * 0.6f)) * (0.75f + 0.25f * W3Fbm(qx, qy)),
            _ => g.Floor + g.Amp * W3S(0.4f, -0.6f, W3Box(x - g.Center.X, z - g.Center.Y, g.Radius, g.Radius * 0.6f)) * (0.8f + 0.2f * W3Fbm(qx, qy)),
        };
        float od = W3Box(x, z, OpenHX - OpenR, OpenHZ - OpenR) - OpenR;
        h = Mathf.Lerp(h, -0.12f, W3S(-0.18f, 0, od));
        return MathF.Min(h, -0.1f);
    }

    static float Volcano(GroundSpec g, float x, float z)
    {
        float d = new Vector2(x - g.Center.X, z - g.Center.Y).Length();
        return g.Amp * MathF.Pow(MathF.Max(0, 1 - d / g.Radius), 1.2f) - g.Amp * 0.28f * W3S(g.Radius * 0.2f, 0, d);
    }

    // ---------------------------------------------------------------- ground

    const string W3GroundBody = @"
uniform float rise = 0.0;
uniform int kind = 1;
uniform float floor_y = -1.15;
uniform float amp = 0.6;
uniform float freq = 0.5;
uniform float seed = 0.0;
uniform vec2 center = vec2(0.0);
uniform float radius = 1.5;
uniform vec3 c_low : source_color;
uniform vec3 c_mid : source_color;
uniform vec3 c_high : source_color;
uniform vec3 c_cliff : source_color;
uniform float snow = 0.0;
uniform vec3 glow : source_color = vec3(1.0, 0.4, 0.1);
uniform float glow_amt = 0.0;
uniform float grass = 0.0;
uniform float cracks = 0.0;
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;
varying vec3 wpos;
varying vec3 wn;
float sst(float a, float b, float x) { return smoothstep(a, b, x); }
float volcano(vec2 p) { float d = length(p - center); return amp * pow(max(0.0, 1.0 - d / radius), 1.2) - amp * 0.28 * smoothstep(radius * 0.2, 0.0, d); }
float gh(vec2 p) {
  vec2 q = vec2(p.x * freq + seed, p.y * freq + seed * 0.7);
  float h;
  if (kind == 0) h = floor_y + w3ridge(q * 0.9 + 3.0) * amp;
  else if (kind == 1) h = floor_y + w3fbm(q) * amp;
  else if (kind == 2) h = floor_y + w3fbm(q * 0.6) * amp * 0.35 + sst(-0.8, -2.2, p.y) * amp * w3fbm(q * 1.5 + 5.0);
  else if (kind == 3) h = floor_y + amp * sst(0.8, 1.1, abs(p.x * 0.6 + 0.15 * sin(p.y * 1.3))) * (0.82 + 0.18 * w3fbm(q * 2.0)) + w3fbm(q * 3.0) * 0.06;
  else if (kind == 4) h = floor_y + volcano(p) + w3fbm(q) * amp * 0.12;
  else if (kind == 5) h = floor_y + amp * (0.5 + 0.5 * sin(q.x * 2.2 + w3fbm(q * 0.7) * 4.0)) * 0.55 + w3fbm(q) * amp * 0.3;
  else if (kind == 6) h = floor_y + w3fbm(q * 3.0) * amp * 0.1;
  else if (kind == 7) h = floor_y + pow(w3ridge(q * 1.6), 2.0) * amp;
  else if (kind == 9) h = floor_y + amp * sst(-0.4, 0.5, w3box(p - center, vec2(radius, radius * 0.6))) * (0.75 + 0.25 * w3fbm(q));
  else h = floor_y + amp * sst(0.4, -0.6, w3box(p - center, vec2(radius, radius * 0.6))) * (0.8 + 0.2 * w3fbm(q));
  float od = w3box(p, open_half - open_r) - open_r;
  h = mix(h, -0.12, sst(-0.18, 0.0, od));
  return min(h, -0.1);
}
void vertex() {
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float e = 0.03;
  float h0 = gh(w.xz), hx = gh(w.xz + vec2(e, 0.0)), hz = gh(w.xz + vec2(0.0, e));
  float y = mix(floor_y, h0, rise);
  VERTEX.y = y;
  vec3 n = normalize(vec3(h0 - hx, e, h0 - hz));
  NORMAL = normalize(mix(vec3(0.0, 1.0, 0.0), n, rise));
  wpos = vec3(w.x, y, w.z); wn = NORMAL;
}
void fragment() {
  if (w3box(wpos.xz, open_half - open_r) - open_r > 0.0) discard;
  float slope = 1.0 - wn.y;
  float t = clamp((wpos.y - floor_y) / max(amp, 0.05), 0.0, 1.0);
  float detail = w3fbm(wpos.xz * 9.0) * 0.7 + w3fbm(wpos.xz * 30.0) * 0.3;
  vec3 c = mix(c_low, c_mid, sst(0.15, 0.5, t + (detail - 0.5) * 0.2));
  c = mix(c, c_high, sst(0.55, 0.9, t + (detail - 0.5) * 0.2));
  float strata = w3n(vec2(wpos.y * 30.0, wpos.x * 0.5));
  c = mix(c, c_cliff * (0.75 + 0.4 * strata), sst(0.25, 0.5, slope));
  c *= 0.78 + 0.4 * detail;
  if (grass > 0.0) {   // wind running through the grass
    float wv = sin(wpos.x * 2.6 + wpos.z * 1.2 - TIME * 1.6 + w3fbm(wpos.xz * 1.5) * 4.0);
    c *= 1.0 + grass * (0.12 * wv + 0.2 * (w3n(wpos.xz * vec2(90.0, 20.0)) - 0.5));
  }
  if (cracks > 0.0) c *= 1.0 - cracks * pow(1.0 - abs(w3fbm(wpos.xz * 2.2) * 2.0 - 1.0), 18.0) * 0.85;
  float sn = snow * sst(0.62, 0.72, t + detail * 0.15 - slope * 0.35);
  c = mix(c, vec3(0.92, 0.94, 0.98) * (0.85 + 0.15 * detail), sn);
  ALBEDO = c;
  ROUGHNESS = mix(0.95, 0.6, sn);
  SPECULAR = 0.2;
  float g = pow(1.0 - abs(w3fbm(wpos.xz * 1.6 + vec2(TIME * 0.03, 0.0)) * 2.0 - 1.0), 14.0) * (1.0 - t * 0.6);
  EMISSION = glow * glow_amt * (g * 1.3 + 0.04 * (1.0 - t)) * rise;
}";

    static readonly string W3GroundShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + W3GroundBody;

    void W3Ground(GroundSpec g)
    {
        var m = Shade(W3GroundShader, ("kind", (int)g.Kind), ("floor_y", g.Floor), ("amp", g.Amp), ("freq", g.Freq), ("seed", g.Seed),
            ("center", g.Center), ("radius", g.Radius), ("c_low", g.Low), ("c_mid", g.Mid), ("c_high", g.High), ("c_cliff", g.Cliff), ("snow", g.Snow),
            ("glow", g.Glow ?? Colors.Black), ("glow_amt", g.GlowAmt), ("grass", g.Grass), ("cracks", g.Cracks),
            ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR));
        var q = W3Plane(new Vector2(OpenHX * 2 + 0.1f, OpenHZ * 2 + 0.1f), 300, Vector3.Zero, m);
        q.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        w3Rise.Add(m);
    }

    // ---------------------------------------------------------------- water, lava, mist

    /// A water surface at `y` in the opening (the locked sea shader). amp / storm / colours set the mood.
    ShaderMaterial W3Water(float y, float amp, Color deep, Color shallow, Color skyTop, Color skyLow, float storm = 0, float nscale = 1.6f, Color? sun = null)
    {
        var m = Shade(W3WaterShader, ("storm", storm), ("deep", deep), ("shallow", shallow), ("sky_top", skyTop), ("sky_low", skyLow), ("sun_col", sun ?? new Color(1f, 0.92f, 0.75f)),
            ("amp", amp), ("nscale", nscale), ("cut", 1f), ("zones", new Vector2[28]), ("zone_count", 0), ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR));
        W3Plane(new Vector2(OpenHX * 2 + 0.3f, OpenHZ * 2 + 0.3f), 260, new Vector3(0, y, 0), m);
        w3Rise.Add(m);
        return m;
    }

    const string W3LavaBody = @"
uniform float rise = 0.0;
uniform vec3 hot : source_color = vec3(1.0, 0.55, 0.1);
uniform vec3 crust : source_color = vec3(0.12, 0.04, 0.02);
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; VERTEX.y += (w3n(wpos.xz * 3.0 + TIME * 0.2) - 0.5) * 0.02 * rise; }
void fragment() {
  if (w3box(wpos.xz, open_half - open_r) - open_r > 0.0) discard;
  vec2 p = wpos.xz * 1.3 + vec2(TIME * 0.05, TIME * 0.03);
  float f = w3fbm(p + w3fbm(p * 1.7 - TIME * 0.04) * 1.5);
  float k = smoothstep(0.32, 0.5, f);
  ALBEDO = mix(hot, crust, k);
  EMISSION = hot * (1.0 - k) * 1.1 * rise + hot * 0.04;
  ROUGHNESS = 0.7;
}";
    static readonly string W3LavaShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + W3LavaBody;

    void W3LavaPool(float y, Color hot, Color crust)
    {
        var m = Shade(W3LavaShader, ("hot", hot), ("crust", crust), ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR));
        W3Plane(new Vector2(OpenHX * 2, OpenHZ * 2), 120, new Vector3(0, y, 0), m);
        w3Rise.Add(m);
    }

    const string W3MistBody = @"
uniform float rise = 0.0;
uniform float cover = 0.5;
uniform float alpha = 0.85;
uniform float speed = 1.0;
uniform float scale = 0.5;
uniform vec3 lit : source_color = vec3(0.97, 0.97, 1.0);
uniform vec3 shade : source_color = vec3(0.6, 0.66, 0.76);
uniform float glow = 0.0;
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float od = w3box(wpos.xz, open_half - open_r) - open_r;
  if (od > 0.0) discard;
  vec2 p = wpos.xz * scale + vec2(TIME * 0.03, TIME * 0.012) * speed;
  float n = w3fbm(p) * 0.7 + w3fbm(p * 3.1 + 5.0 - TIME * 0.02 * speed) * 0.3;
  float m = smoothstep(cover, cover + 0.22, n);
  float l = smoothstep(cover, cover + 0.45, w3fbm(p - vec2(0.03, 0.03)) * 0.7 + w3fbm(p * 3.1 + 5.0) * 0.3);
  ALBEDO = mix(shade, lit, l) * (1.0 + glow * 2.0);
  ALPHA = m * rise * alpha * 0.55 * smoothstep(0.0, -0.25, od) * (0.55 + 0.45 * l);
}";
    static readonly string W3MistShader = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n" + W3Noise + W3MistBody;

    void W3Mist(float y, Color lit, Color shade, float cover = 0.5f, float alpha = 0.85f, float scale = 0.5f, float speed = 1f, float glow = 0)
    {
        var m = Shade(W3MistShader, ("lit", lit), ("shade", shade), ("cover", cover), ("alpha", alpha), ("scale", scale), ("speed", speed), ("glow", glow),
            ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR));
        W3Ramp(W3Plane(new Vector2(OpenHX * 2, OpenHZ * 2), 2, new Vector3(0, y, 0), m), y);
        w3Rise.Add(m);
    }

    // ---------------------------------------------------------------- props

    static Material W3M(Color c, float rough = 0.8f, float metal = 0, Color? emit = null, float emitE = 1, bool alpha = false)
    {
        if (stub != null && (emit == null || alpha)) return StubMaterial(() => W3MNow(c, rough, metal, emit, emitE, alpha));   // made only if a part that moves wears it
        return W3MNow(c, rough, metal, emit, emitE, alpha);
    }
    static Material W3MNow(Color c, float rough, float metal, Color? emit, float emitE, bool alpha)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = c, Roughness = rough, Metallic = metal, EmissionEnabled = emit != null, Emission = emit ?? Colors.Black, EmissionEnergyMultiplier = emitE,
            Transparency = alpha ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        };
        return emit != null && !alpha ? Plain(m) : m;   // the glowing kind is nowhere prepared (WarmMaterials has the other), Plain is for every world
    }

    /// A node that grows up from the floor with the world (its own origin on the floor).
    Node3D W3Group(Vector3 at)
    {
        var g = Tmp(new Node3D { Position = at }, world);
        g.Scale = new Vector3(1, 0.001f, 1);
        w3Grow.Add(g);
        return g;
    }

    MeshInstance3D W3Prop(Node3D parent, Mesh mesh, Material mat, Vector3 pos, Vector3? rot = null, Vector3? scale = null, bool shadow = true)
    {
        var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos, RotationDegrees = rot ?? Vector3.Zero, Scale = scale ?? Vector3.One,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(m);
        return m;
    }

    /// Many copies of one mesh (MultiMesh) at the given transforms (positions relative to the group's floor origin).
    void W3Many(Node3D parent, Mesh mesh, Material mat, IList<Transform3D> xf, bool shadow = true)
    {
        if (mat == stubMat) { for (int i = 0, n = phoneGpu && xf.Count >= 100 && w3Grow.Contains(parent) && shadow ? 2 : 1; i < n; i++) parent.AddChild(new Node3D()); return; }   // in the picture: only its place in the tree
        float radius = 0; bool cover = false;
        // Drifting clouds stay live in a baked world: 1.1 million triangles in Rising Air Current, each corner moved by noise. A quarter does for soft heaps.
        if (parts != null && xf.Count >= 100 && mesh is SphereMesh { RadialSegments: > 16 } fine) mesh = new SphereMesh { Radius = fine.Radius, Height = fine.Height, RadialSegments = 12, Rings = 6 };
        void Add(Mesh m, IList<Transform3D> at, GeometryInstance3D.ShadowCastingSetting cast, bool sight = false)
        {
            var n = new MultiMeshInstance3D { MaterialOverride = mat, CastShadow = cast };
            void Fill()
            {
                if (at == xf && sight) at = InSight(radius, xf, parent.Position, cover);
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = m, InstanceCount = at.Count };
                var all = new float[at.Count * 12]; int o = 0;   // in one go: a call for each of 16,000 blades of grass took longer than the rest of its world
                foreach (var t in at) { var (x, y, z, p) = (t.Basis.X, t.Basis.Y, t.Basis.Z, t.Origin); all[o++] = x.X; all[o++] = y.X; all[o++] = z.X; all[o++] = p.X; all[o++] = x.Y; all[o++] = y.Y; all[o++] = z.Y; all[o++] = p.Y; all[o++] = x.Z; all[o++] = y.Z; all[o++] = z.Z; all[o++] = p.Z; }
                if (all.Length > 0) mm.Buffer = all;
                n.Multimesh = mm;
            }
            if (stub != null) stubFill.Add((n, Fill)); else Fill();
            parent.AddChild(n);
        }
        var on = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        // Phones: a forest was 5,000 leaf balls of 520 triangles, 2.7 million a frame and again for the shadows, a third of the
        // frame on a Galaxy A54, with 93 % of them off its screen (2026-12-25). What is off the screen or behind the other
        // balls only casts its shadow, and balls cast it from a coarser one. A group that moves on its own keeps everything.
        if (!phoneGpu || xf.Count < 100 || !w3Grow.Contains(parent)) { Add(mesh, xf, on); return; }
        var ball = mesh as SphereMesh; var box = mesh.GetAabb(); radius = ball?.Radius ?? Mathf.Max(box.Position.Length(), box.End.Length());
        cover = ball != null && mat is ShaderMaterial { Shader: { } sh } && !sh.Code.Contains("ALPHA");
        Add(mesh, xf, GeometryInstance3D.ShadowCastingSetting.Off, true);
        if (shadow) Add(ball is { RadialSegments: > 10 } ? new SphereMesh { Radius = ball.Radius, Height = ball.Height, RadialSegments = 10, Rings = 5 } : mesh, xf, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
    }

    /// The things the duel's camera can see (it never moves), of balls also only those no others `cover`. Drawn as discs on a small grid: 0.6 of the size when a ball
    /// hides others, 1.4 of it when asked for, as their shaders dent and sway them.
    List<Transform3D> InSight(float radius, IList<Transform3D> xf, Vector3 at, bool cover)
    {
        if (OS.GetCmdlineUserArgs().Contains("--bake")) return xf.ToList();   // the picture reaches past the screen
        const int H = 360; int W = (int)(H * Mathf.Max(2.3f, (parts != null ? seen.Aspect : GetViewport().GetVisibleRect().Size.Aspect()) * 1.05f)); var far = new float[W * H]; Array.Fill(far, float.MaxValue);
        var eye = (parts != null ? seen.Eye : cam.GetCameraTransform()).AffineInverse(); float k = H / 2f / Mathf.Tan(Mathf.DegToRad(parts != null ? seen.Fov : cam.Fov) / 2);
        bool Disc(in Transform3D t, float grow, bool hide)
        {
            var c = eye * (at + t.Origin); float d = -c.Z; var s = t.Basis.Scale.Abs();
            float r = radius * grow * (hide ? Mathf.Min(s.X, Mathf.Min(s.Y, s.Z)) : Mathf.Max(s.X, Mathf.Max(s.Y, s.Z)));
            if (d < 0.1f) return true;
            float x = W / 2f + c.X * k / d, y = H / 2f - c.Y * k / d, pr = r * k / d;
            if (x + pr < 0 || x - pr >= W || y + pr < 0 || y - pr >= H) return false;   // off the screen, as most of a forest is on a phone
            int y0 = Math.Max(0, (int)MathF.Ceiling(y - pr)), y1 = Math.Min(H - 1, (int)(y + pr));
            for (int j = y0; j <= y1; j++)
            {
                float h = MathF.Sqrt(Math.Max(0, pr * pr - (j - y) * (j - y)));
                for (int i = Math.Max(0, (int)MathF.Ceiling(x - h)), i1 = Math.Min(W - 1, (int)(x + h)); i <= i1; i++)
                    if (hide) far[j * W + i] = Math.Min(far[j * W + i], d); else if (far[j * W + i] >= d - r) return true;
            }
            return !hide && pr < 1;   // smaller than the grid can tell
        }
        if (cover) foreach (var t in xf) Disc(t, 0.6f, true);
        return xf.Where(t => Disc(t, 1.4f, false)).ToList();
    }

    /// Random points in the opening (inset), optionally only where `keep` says.
    static List<Vector2> W3Points(Random r, int n, float inset = 0.3f, Func<float, float, bool>? keep = null)
    {
        var l = new List<Vector2>();
        for (int tries = 0; l.Count < n && tries < n * 40; tries++)
        {
            float x = (float)(r.NextDouble() * 2 - 1) * (OpenHX - inset), z = (float)(r.NextDouble() * 2 - 1) * (OpenHZ - inset);
            if (keep == null || keep(x, z)) l.Add(new Vector2(x, z));
        }
        return l;
    }

    /// Trees on the ground: kind 0 pine (cone layers), 1 round (sphere crown), 2 dead (bare branches), 3 palm.
    void W3Trees(GroundSpec g, Random r, int n, int kind, Color crown, Color trunk, float size = 1f, Func<float, float, bool>? keep = null, float inset = 0.3f)
    {
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var pts = W3Points(r, n, inset, keep);
        var crowns = new List<Transform3D>(); var trunks = new List<Transform3D>(); var crowns2 = new List<Transform3D>();
        foreach (var p in pts)
        {
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            float s = size * (0.75f + (float)r.NextDouble() * 0.5f);
            float th = (kind == 3 ? 0.32f : 0.12f) * s;
            if (y + th + 0.3f * s > W3Top - W3Floor) continue;
            var b = new Basis(Vector3.Up, (float)r.NextDouble() * 6.28f);
            trunks.Add(new Transform3D(b.Scaled(new Vector3(s, s, s)), new Vector3(p.X, y + th / 2, p.Y)));
            if (kind == 0) { crowns.Add(new Transform3D(b.Scaled(new Vector3(s, s, s)), new Vector3(p.X, y + th + 0.12f * s, p.Y))); crowns2.Add(new Transform3D(b.Scaled(new Vector3(s * 0.75f, s * 0.8f, s * 0.75f)), new Vector3(p.X, y + th + 0.24f * s, p.Y))); }
            else if (kind == 1) crowns.Add(new Transform3D(b.Scaled(new Vector3(s, s * 0.85f, s)), new Vector3(p.X, y + th + 0.1f * s, p.Y)));
            else if (kind == 3) crowns.Add(new Transform3D(b.Scaled(new Vector3(s, s * 0.35f, s)), new Vector3(p.X, y + th + 0.02f * s, p.Y)));
            else { crowns.Add(new Transform3D((b * new Basis(Vector3.Forward, 0.6f)).Scaled(new Vector3(s, s, s)), new Vector3(p.X, y + th, p.Y))); crowns2.Add(new Transform3D((b * new Basis(Vector3.Forward, -0.7f)).Scaled(new Vector3(s, s, s)), new Vector3(p.X, y + th * 0.8f, p.Y))); }
        }
        var trunkMat = W3M(trunk, 0.9f);
        var crownMat = W3M(crown, 0.85f);
        W3Many(grp, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.02f, Height = kind == 3 ? 0.32f : 0.12f, RadialSegments = 6, Rings = 1 }, trunkMat, trunks);
        switch (kind)
        {
            case 0:
                W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.09f, Height = 0.2f, RadialSegments = 7, Rings = 1 }, crownMat, crowns);
                W3Many(grp, new CylinderMesh { TopRadius = 0, BottomRadius = 0.08f, Height = 0.18f, RadialSegments = 7, Rings = 1 }, crownMat, crowns2);
                break;
            case 1: W3Many(grp, new SphereMesh { Radius = 0.1f, Height = 0.18f, RadialSegments = 8, Rings = 5 }, crownMat, crowns); break;
            case 3: W3Many(grp, new SphereMesh { Radius = 0.12f, Height = 0.1f, RadialSegments = 7, Rings = 3 }, crownMat, crowns); break;
            default:
                var branch = new CylinderMesh { TopRadius = 0.003f, BottomRadius = 0.01f, Height = 0.16f, RadialSegments = 5, Rings = 1 };
                W3Many(grp, branch, trunkMat, crowns); W3Many(grp, branch, trunkMat, crowns2); break;
        }
    }

    /// Rocks scattered on the ground.
    void W3Rocks(GroundSpec g, Random r, int n, Color c, float size = 1f, Func<float, float, bool>? keep = null)
    {
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var xf = new List<Transform3D>();
        foreach (var p in W3Points(r, n, 0.3f, keep))
        {
            float s = size * (0.04f + (float)r.NextDouble() * 0.08f);
            float y = GroundH(g, p.X, p.Y) - W3Floor;
            xf.Add(new Transform3D(new Basis(new Vector3((float)r.NextDouble(), 1, (float)r.NextDouble()).Normalized(), (float)r.NextDouble() * 6).Scaled(new Vector3(s * 1.3f, s * 0.8f, s)), new Vector3(p.X, y + s * 0.2f, p.Y)));
        }
        W3Many(grp, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 6, Rings = 4 }, W3M(c, 0.95f), xf);
    }

    /// A deep flat layer tilts up toward the far end (the far rows would hide behind the field's far edge otherwise).
    bool w3NoRamp;   // worlds with props standing on their floor layer (the ramp would bury them)
    void W3Ramp(MeshInstance3D q, float y)
    {
        if (y > -0.6f || w3NoRamp) return;
        float rise = MathF.Min(0.9f, -0.35f - y);
        q.Rotation = new Vector3(MathF.Atan(rise / (OpenHZ * 2)), 0, 0);   // the near edge stays at y, the far edge comes up
        q.Position += new Vector3(0, rise / 2, 0);
    }

    /// A light inside the basin, for the world's own mood (no shadows).
    void W3Light(Color c, float energy, Vector3 at, float range)
    {
        var l = Tmp(new OmniLight3D { LightColor = c, LightEnergy = 0, OmniRange = range, Position = at, ShadowEnabled = false }, world);
        Twn(this).TweenProperty(l, "light_energy", energy, 2.4).SetDelay(0.4);
    }

    /// Particles in the opening: 0 embers rising, 1 falling (ash / snow / rain via speed), 2 drifting motes (fireflies,
    /// sparkles, spores), 3 bubbles rising. `streak` stretches them along their motion (rain, wind).
    void W3Particles(int kind, Color c, int amount, float lifetime, float speed, float size, float y0 = -0.9f, float y1 = -0.2f, float streak = 0, Vector3? dir = null, Vector2? at = null, Vector2? ext = null)
    {
        var pm = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(ext?.X ?? OpenHX - 0.3f, (y1 - y0) / 2, ext?.Y ?? OpenHZ - 0.3f),
            Direction = dir ?? (kind == 1 ? Vector3.Down : Vector3.Up), Spread = kind == 2 ? 180 : 12, InitialVelocityMin = speed * 0.6f, InitialVelocityMax = speed,
            Gravity = Vector3.Zero, ScaleMin = 0.6f, ScaleMax = 1.2f, Color = c,
            TurbulenceEnabled = kind == 2, TurbulenceNoiseStrength = 0.6f, TurbulenceNoiseScale = 2f,
        };
        var fade = new Gradient(); fade.SetColor(0, new Color(1, 1, 1, 0)); fade.AddPoint(0.2f, Colors.White); fade.AddPoint(0.8f, Colors.White); fade.SetColor(fade.GetPointCount() - 1, new Color(1, 1, 1, 0));
        pm.ColorRamp = new GradientTexture1D { Gradient = fade };
        var draw = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, DisableFog = true,
            VertexColorUseAsAlbedo = true, BillboardMode = streak > 0 ? BaseMaterial3D.BillboardModeEnum.Particles : BaseMaterial3D.BillboardModeEnum.Enabled,
            AlbedoTexture = W3Dot(), BillboardKeepScale = true,
        };
        if (streak > 0) { draw.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles; pm.ParticleFlagAlignY = true; }
        var p = Tmp(new GpuParticles3D
        {
            Amount = amount, Lifetime = lifetime, ProcessMaterial = pm, Position = new Vector3(at?.X ?? 0, (y0 + y1) / 2, at?.Y ?? 0), Emitting = false, Preprocess = lifetime,
            DrawPass1 = new QuadMesh { Size = new Vector2(size, size * (1 + streak)), Material = draw }, VisibilityAabb = new Aabb(new Vector3(-5, -3, -4), new Vector3(10, 6, 8)),
        }, world);
        w3Fx.Add(p);
    }

    static ImageTexture? w3dot;
    static ImageTexture W3Dot()
    {
        if (w3dot != null) return w3dot;
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = new Vector2(x - 15.5f, y - 15.5f).Length() / 16f; float a = Mathf.Clamp(1 - d, 0, 1); a *= a; img.SetPixel(x, y, new Color(1, 1, 1, a)); }
        return w3dot = ImageTexture.CreateFromImage(img);
    }

    /// A flat shader layer in the opening (seals, vortices, webs, star floors, light floors): `body` writes ALBEDO
    /// and ALPHA from `p` (world xz) and `od` (distance to the opening's edge, < 0 inside).
    void W3Layer(float y, string body, bool add = false, params (string, Variant)[] u)
    {
        string code = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never" + (add ? ", blend_add, fog_disabled" : "") + ";\n" + W3Noise +
            string.Concat(u.Select(x => x.Item2.VariantType == Variant.Type.Color ? $"uniform vec3 {x.Item1} : source_color;\n" : $"uniform float {x.Item1};\n")) +
            "uniform float rise = 0.0;\nuniform vec2 open_half = vec2(3.46, 2.26);\nuniform float open_r = 0.28;\nvarying vec3 wpos;\nvoid vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\n" +
            "void fragment() {\n  vec2 p = wpos.xz; float od = w3box(p, open_half - open_r) - open_r;\n  if (od > 0.0) discard;\n" + body + "\n  ALPHA *= rise;\n}";
        var all = u.Concat(new (string, Variant)[] { ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR) }).ToArray();
        var m = Shade(code, all);
        W3Ramp(W3Plane(new Vector2(OpenHX * 2, OpenHZ * 2), 2, new Vector3(0, y, 0), m), y);
        w3Rise.Add(m);
    }

    /// A crystal spike (six-sided, glowing) standing at `at` (group-relative), leaning by `lean` degrees.
    void W3Crystal(Node3D grp, Vector3 at, Color c, float h, float w = 0.06f, Vector3? lean = null, float glow = 1.2f)
    {
        var m = W3M(c * 0.6f, 0.15f, 0.1f, c, glow);
        W3Prop(grp, new CylinderMesh { TopRadius = 0, BottomRadius = w, Height = h, RadialSegments = 6, Rings = 1 }, m, at + new Vector3(0, h / 2, 0), lean);
    }

    /// A curved claw / spire: segments tapering and bending toward `bend` as they rise.
    void W3Claw(Node3D grp, Vector3 at, Vector2 bend, float h, float w, Material mat, int segs = 5)
    {
        var p = at; var dir = Vector3.Up; float seg = h / segs;
        for (int i = 0; i < segs; i++)
        {
            float k = i / (float)segs;
            float r0 = w * (1 - k), r1 = w * (1 - (i + 1f) / segs) + 0.002f;
            var basis = new Basis(new Quaternion(Vector3.Up, dir.Normalized()));
            W3Prop(grp, new CylinderMesh { TopRadius = r1, BottomRadius = r0, Height = seg * 1.05f, RadialSegments = 7, Rings = 1 }, mat, p + dir * seg / 2, null).Basis = basis;
            p += dir * seg;
            dir = (dir + new Vector3(bend.X, 0, bend.Y) * 0.35f).Normalized();
        }
    }

    /// A chain of links from a to b (group-relative).
    void W3Chain(Node3D grp, Vector3 a, Vector3 b, float link, Material mat)
    {
        var d = b - a; int n = Math.Max(2, (int)(d.Length() / (link * 1.5f)));
        var fwd = d.Normalized();
        var xf = new List<Transform3D>();
        for (int i = 0; i < n; i++)
        {
            var basis = new Basis(new Quaternion(Vector3.Up, fwd)) * new Basis(Vector3.Up, i % 2 == 0 ? 0 : Mathf.Pi / 2) * new Basis(Vector3.Right, Mathf.Pi / 2);
            xf.Add(new Transform3D(basis.Scaled(new Vector3(1, 1.6f, 1)), a + d * (i + 0.5f) / n));
        }
        W3Many(grp, new TorusMesh { InnerRadius = link * 0.32f, OuterRadius = link * 0.5f, Rings = 12, RingSegments = 6 }, mat, xf);
    }

    /// Light shafts falling into the basin (additive slanted quads).
    void W3Shafts(Random r, int n, Color c, float strength = 0.25f)
    {
        var grp = W3Group(new Vector3(0, W3Floor, 0));
        var mat = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
uniform vec3 col : source_color;
uniform float strength = 0.25;
void fragment() { float e = smoothstep(0.0, 0.35, UV.x) * smoothstep(1.0, 0.65, UV.x); ALBEDO = col * e * strength * (0.6 + 0.4 * UV.y) * (0.8 + 0.2 * sin(TIME * 0.7 + UV.x * 6.0)); }", ("col", c), ("strength", strength));
        for (int i = 0; i < n; i++)
        {
            var at = new Vector3((float)(r.NextDouble() * 2 - 1) * (OpenHX - 0.8f), 0.55f, (float)(r.NextDouble() * 2 - 1) * (OpenHZ - 0.8f));
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.35f + (float)r.NextDouble() * 0.4f, 1.1f) }, mat, at, new Vector3(-12, (float)r.NextDouble() * 180, 18), null, false);
        }
    }
}
