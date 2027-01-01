using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The city kit (2026-11-27, lab row 700): built worlds with the detail of the user's reference paintings, no AI art.
/// The table stands as a raised stone square; the town is built round it at street level (CG), real geometry:
/// terraced houses on lots (masonry, quoins, framed windows lit or dark, sills, lintels, string courses, cornices),
/// gable / hip / mansard / flat roofs of slates with dormers, chimneys and pots, gothic pinnacles, shopfronts with
/// awnings, lamps that light the wet cobbles, and a clock tower whose hands turn. Pilot: Clock Tower Prison at night.
/// All walls share one shader (window layout from UV2 + CUSTOM0), all roofs another; props are MultiMeshes.
public partial class DuelField
{
    float CG = -1.2f;                             // street level round the table (per town)
    const float CPX = MatW / 2 + 0.35f, CPZ = MatD / 2 + 0.35f, CPTop = -0.2f;   // the raised square the table stands on
    const float CZoneY = -0.08f;   // the zone slabs inside the opened table (CGrounds / CLand); the zone marks drop to it (FieldWorldOn)
    const float CFh = 0.3f, CGh = CFh * 1.3f;     // floor height, ground floor height

    // ---------------------------------------------------------------- mesh building

    /// One merged mesh: quads/triangles with UV (metres), UV2 (window layout), COLOR (tint), CUSTOM0 (seed, style,
    /// lit, floors) and CUSTOM1.x (the wall's length, for the corner stones).
    sealed class CMesh
    {
        public readonly SurfaceTool St = new();
        public Color Tint = Colors.White, Info;
        public Vector2 Lay = new(0.2f, CFh);
        public float Len;
        readonly bool bare;
        /// `bare`: position, normal and UV only, for shaders that read just the UV (rivers, paths, lava). With more beside it in
        /// the mesh the shader is compiled again, and WarmLooks prepares it for this (2026-12-25).
        public CMesh(bool bare = false)
        {
            this.bare = bare;
            St.Begin(Mesh.PrimitiveType.Triangles);
            if (bare) return;
            St.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
            St.SetCustomFormat(1, SurfaceTool.CustomFormat.RgbaFloat);
        }
        // a baked world's: the corners are only noted, the mesh is made if a part that moves is drawn with it
        readonly List<(Vector3 P, Vector2 Uv, Vector3 N, Vector2 Lay, Color Tint, Color Info, float Len)>? held = stub != null ? new() : null;
        public Mesh Now() { if (held != null) { foreach (var (p, uv, nr, lay, tint, info, len) in held) { (Lay, Tint, Info, Len) = (lay, tint, info, len); Put(p, uv, nr); } held.Clear(); } return St.Commit(); }
        /// Puts the mesh into `n`.
        public MeshInstance3D On(MeshInstance3D n)
        {
            if (held == null) { n.Mesh = St.Commit(); return n; }
            stubFill.Add((n, () => n.Mesh = Now()));
            return n;
        }
        void V(Vector3 p, Vector2 uv, Vector3 n) { if (held != null) held.Add((p, uv, n, Lay, Tint, Info, Len)); else Put(p, uv, n); }
        void Put(Vector3 p, Vector2 uv, Vector3 n) { St.SetNormal(n); St.SetUV(uv); if (!bare) { St.SetUV2(Lay); St.SetColor(Tint); St.SetCustom(0, Info); St.SetCustom(1, new Color(Len, 0, 0, 0)); } St.AddVertex(p); }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 n)
        {
            if ((b - a).Cross(c - a).Dot(n) > 0) { (b, c) = (c, b); (ub, uc) = (uc, ub); }   // Godot: clockwise is the front
            V(a, ua, n); V(b, ub, n); V(c, uc, n);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 n)
        { Tri(a, b, c, ua, ub, uc, n); Tri(a, c, d, ua, uc, ud, n); }
        /// A quad with a normal per side (a, d share na; b, c share nb): smooth cylinders.
        public void QuadSmooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 na, Vector3 nb)
        {
            var n = (na + nb).Normalized();
            if ((b - a).Cross(c - a).Dot(n) > 0) { V(a, ua, na); V(c, uc, nb); V(b, ub, nb); V(a, ua, na); V(d, ud, na); V(c, uc, nb); }
            else { V(a, ua, na); V(b, ub, nb); V(c, uc, nb); V(a, ua, na); V(c, uc, nb); V(d, ud, na); }
        }
        /// A planar quad whose normal is worked out, pointing the `hint` way.
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 hint)
        { var n = (b - a).Cross(d - a).Normalized(); if (n.Dot(hint) < 0) n = -n; Quad(a, b, c, d, ua, ub, uc, ud, n); }
        public void TriF(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 hint)
        { var n = (b - a).Cross(c - a).Normalized(); if (n.Dot(hint) < 0) n = -n; Tri(a, b, c, ua, ub, uc, n); }
    }

    /// Everything one town is made of, merged per material.
    sealed class CCity
    {
        public readonly CMesh Walls = new(), Roofs = new();
        public readonly List<Transform3D> Trim = new(), Dark = new(), Pin = new(), DarkPin = new(), Glow = new(), Pots = new(), Posts = new(), Wood = new();
        public readonly List<Transform3D>[] Awn = { new(), new(), new() }, Ring = { new(), new(), new() };
        public readonly List<Transform3D> Grass = new(), Flower = new(), Solar = new(), Rail = new();
        public readonly List<(Transform3D, Color)> Fin = new();
        public readonly List<(Vector3 C, float Hw)> Tops = new();   // skyscraper roofs (centre on the roof, half-size): searchlights stand on them
        public readonly List<Transform3D> Red = new(), Band = new(), Leaf = new(), Leaf2 = new(), Trunk = new(), Pool = new(), Tube = new(), Dome = new();
        public readonly List<Vector3> Lights = new();
        public Random R = null!;
        // the town's look: wall and roof colours, how many gothic / brick / modern houses, roof mix (gable, mansard, hip, flat)
        public string[] WallPal = { "#5a6178", "#4e5366", "#6a6272", "#5d5b68", "#6e6866", "#535b6e", "#625a5c" };
        public string[] RoofPal = { "#2e3446", "#363c52", "#3e3949", "#2a3040", "#333847" };
        public float Brick, Modern;
        public float[] RoofMix = { 0.38f, 0.3f, 0.14f, 0.18f };
        public bool Future;
        public float Gothic = 0.6f, LitScale = 1f;
        public bool Day, Toon, Gilded;
        public Color DiceColor = new(0.82f, 0.55f, 0.55f);
        public Color? ColStone, LitCol;
        public string? TrimColor;
        public int RoofKind;
        public readonly List<Transform3D> Picket = new(), WoodB = new(), Swirl1 = new(), Swirl2 = new(), Curl = new(), CoverG = new(), GlowO = new(), Bark = new(), TrimCyl = new(), GoldPin = new(), Rock = new(), Col = new(), Dice = new(), GlowG = new(), Cover = new();
        public readonly List<(Transform3D, Color)> LeafC = new();
        public readonly List<(Vector3, Color)> LightsC = new();
        public readonly List<(Transform3D, Color)> ToonBox = new(), ToonPrism = new(), ToonCyl = new(), ToonCone = new(), ToonBall = new();
        public readonly List<Transform3D> Face = new();
    }

    static Transform3D CBox(Vector3 c, Vector3 size) => new(Basis.Identity.Scaled(size), c);

    /// A wall a→b (left→right seen from outside, n), from y0 to y1; UV = (along the wall, height above vbase).
    static void CWall(CMesh m, Vector3 a, Vector3 b, float y0, float y1, Vector3 n, float vbase = 0)
    {
        float L = new Vector2(b.X - a.X, b.Z - a.Z).Length();
        m.Len = L;
        m.Quad(new(a.X, y0, a.Z), new(b.X, y0, b.Z), new(b.X, y1, b.Z), new(a.X, y1, a.Z),
            new(0, y0 - vbase), new(L, y0 - vbase), new(L, y1 - vbase), new(0, y1 - vbase), n);
    }

    /// Side s of a footprint: 0 south (+z), 1 north, 2 east (+x), 3 west; returns its left / right corners and normal.
    static (Vector3 A, Vector3 B, Vector3 N) CSide(float x0, float z0, float x1, float z1, int s) => s switch
    {
        0 => (new(x0, 0, z1), new(x1, 0, z1), Vector3.Back),
        1 => (new(x1, 0, z0), new(x0, 0, z0), Vector3.Forward),
        2 => (new(x1, 0, z1), new(x1, 0, z0), Vector3.Right),
        _ => (new(x0, 0, z0), new(x0, 0, z1), Vector3.Left),
    };

    /// A plain box of masonry (chimney stacks, tower stages, the square's walls): walls only, no windows.
    static void CBlock(CMesh m, float x0, float z0, float x1, float z1, float y0, float y1, Color tint, float seed, int style, float vbase = 0, float floors = 0, float lit = 0, float bay = 0.2f, float fh = CFh)
    {
        m.Tint = tint;
        for (int s = 0; s < 4; s++)
        {
            var (a, b, n) = CSide(x0, z0, x1, z1, s);
            float L = (b - a).Length();
            m.Lay = new(L / MathF.Max(1, MathF.Round(L / bay)), fh);
            m.Info = new Color(seed + s * 11, style, lit, floors);
            CWall(m, a, b, y0, y1, n, vbase);
        }
    }

    // ---------------------------------------------------------------- shaders

    /// Walls: ashlar / brick / rusticated masonry, corner stones, rain streaks and grime, and the windows laid out
    /// by bay and floor: a stone surround, a frame, glazing bars, the glass set back in its reveal; lit rooms glow
    /// warm with curtains at the sides, dark ones reflect. Ground floor: windows, doors with a lit fanlight, or a
    /// shopfront. Style: 0 plain, 1 gothic (pointed arches), 3 brick, 4 rusticated; +10 = shopfront.
    const string CWallBody = @"
uniform vec3 lit_col : source_color = vec3(1.0, 0.7, 0.36);
uniform vec3 glass_col : source_color = vec3(0.035, 0.05, 0.085);
uniform vec3 frame_col : source_color = vec3(0.62, 0.6, 0.58);
uniform float gild = 0.0;
varying vec4 info;
varying vec2 lay;
varying vec3 tint;
varying float wlen;
void vertex() { info = CUSTOM0; lay = UV2; tint = COLOR.rgb; wlen = CUSTOM1.x; }
// a window's signed distance (metres, < 0 inside): q from its bottom centre, width s, total height h, pointed top
float wsd(vec2 q, float s, float h, float arch) {
  if (arch > 1.5) { float yr = h - s * 0.5; if (q.y > yr) return length(q - vec2(0.0, yr)) - s * 0.5; return w3box(q - vec2(0.0, yr * 0.5), vec2(s * 0.5, yr * 0.5)); }
  float y0 = h - arch * 0.866 * s;
  if (arch > 0.5 && q.y > y0) return max(length(q - vec2(s * 0.5, y0)) - s, length(q - vec2(-s * 0.5, y0)) - s);
  return w3box(q - vec2(0.0, y0 * 0.5), vec2(s * 0.5, y0 * 0.5));
}
void fragment() {
  vec2 uv = UV;
  float seed = info.x, sty = info.y, litp = info.z, floors = info.w;
  float shop = step(9.5, sty); sty = mod(sty, 10.0);
  float bay = lay.x, fh = lay.y, gh = fh * 1.3;
  vec3 c; float rough = 0.85; float spec = 0.35; vec3 em = vec3(0.0);
  // ---- masonry
  if (sty > 8.5) {
    c = vec3(0.95, 0.91, 0.8) * (0.86 + 0.14 * step(0.5, fract(uv.y / 0.011))) * (0.95 + 0.05 * w3n(uv * 80.0));
  } else if (sty > 7.5) {
    c = tint * (0.92 + 0.1 * smoothstep(0.0, 1.5, uv.y)) * (0.97 + 0.04 * w3n(uv * 30.0 + seed));
  } else if (sty > 4.5) {
    // modern: smooth panels with seams (5 limestone office, 6 glass curtain wall, 7 white enamel of the future)
    vec2 pf = vec2(fract(uv.x / bay), fract(uv.y / fh));
    float seam = smoothstep(0.0, 0.0035, min(min(pf.x, 1.0 - pf.x) * bay, min(pf.y, 1.0 - pf.y) * fh));
    c = tint * (0.9 + 0.16 * w3h(vec2(floor(uv.x / bay), floor(uv.y / fh)) + seed)) * mix(0.72, 1.0, seam);
    if (sty > 6.5) c *= 0.97 + 0.06 * w3n(uv * 20.0);
  } else if (sty > 2.5 && sty < 3.5) {
    float bh = 0.013; float row = floor(uv.y / bh); float u = uv.x / 0.028 + mod(row, 2.0) * 0.5;
    vec2 bc = vec2(floor(u), row); vec2 bf = vec2(fract(u), fract(uv.y / bh));
    float m = smoothstep(0.0, 0.1, min(bf.x, 1.0 - bf.x)) * smoothstep(0.0, 0.16, min(bf.y, 1.0 - bf.y));
    c = tint * (0.72 + 0.5 * w3h(bc + seed)) * mix(0.45, 1.0, m);
  } else {
    float rus = step(3.5, sty);
    float bh = mix(0.034, 0.075, rus), bl = mix(0.085, 0.2, rus);
    float row = floor(uv.y / bh); float u = uv.x / bl + w3h(vec2(row, seed)) * 0.9;
    vec2 bc = vec2(floor(u), row); vec2 bf = vec2(fract(u), fract(uv.y / bh));
    vec2 e = min(bf, 1.0 - bf) * vec2(bl, bh);
    float m = smoothstep(0.0, mix(0.0035, 0.014, rus), min(e.x, e.y));
    c = tint * (0.8 + 0.34 * w3h(bc + seed)) * mix(0.42, 1.0, m);
    // corner stones: long and short blocks in turn, a lighter stone
    float qrow = floor(uv.y / 0.06);
    float qw = mix(0.07, 0.045, mod(qrow, 2.0));
    float ed = min(uv.x, wlen - uv.x);
    if (wlen > 0.2 && ed < qw && rus < 0.5) {
      vec2 qf = vec2(ed / qw, fract(uv.y / 0.06));
      float qm = smoothstep(0.0, 0.08, min(qf.y, 1.0 - qf.y)) * smoothstep(1.0, 0.9, qf.x);
      c = tint * 1.28 * (0.85 + 0.25 * w3h(vec2(qrow, seed + 5.0))) * mix(0.5, 1.0, qm);
    }
  }
  float clean = step(6.5, sty);
  c *= mix(0.78 + 0.36 * w3fbm(uv * 4.0 + seed), 1.0, clean);
  c *= mix(0.84 + 0.26 * w3n(vec2(uv.x * 34.0, uv.y * 1.3 + seed)), 1.0, clean);      // rain streaks
  c *= mix(mix(0.5, 1.0, smoothstep(0.0, 0.28, uv.y)), 1.0, clean);                    // grime at the foot
  // ---- modern windows: tall office windows between piers, a glass curtain wall, or ribbon windows
  if (sty > 4.5 && sty < 7.5 && floors > 0.5) {
    float bi = floor(uv.x / bay), fi = floor(uv.y / fh);
    vec2 f = vec2(fract(uv.x / bay), fract(uv.y / fh));
    vec2 lo = sty < 5.5 ? vec2(0.22, 0.13) : sty < 6.5 ? vec2(0.03, 0.08) : vec2(0.015, 0.36);
    vec2 hi = sty < 5.5 ? vec2(0.78, 0.87) : sty < 6.5 ? vec2(0.97, 0.94) : vec2(0.985, 0.8);
    vec2 e = min(f - lo, hi - f) * vec2(bay, fh);
    if (sty > 5.5 && sty < 6.5) c = tint * 0.35 * (0.9 + 0.2 * w3h(vec2(fi, seed)));   // the curtain wall's dark spandrels
    bool office = sty < 6.5;
    float mech = office && fi > 4.0 && mod(fi, 13.0) == 12.0 ? 1.0 : 0.0;                 // a plant floor: louvres, no windows
    float pier = office && wlen > 0.3 && min(uv.x, wlen - uv.x) < bay * 0.7 ? 1.0 : 0.0;   // solid piers at the corners
    if (mech > 0.5) { c = tint * 0.45 * (0.75 + 0.25 * step(0.5, fract(f.y * 7.0))); rough = 0.6; }
    if (pier > 0.5 && sty > 5.5) c = tint * 0.55;
    if (fi < floors && min(e.x, e.y) > 0.0 && mech < 0.5 && pier < 0.5) {
      // offices light up by floor (a lit floor has most of its windows on), a few late workers on dark floors
      float fl = w3h(vec2(fi, seed + 11.0)), wh_ = w3h(vec2(bi * 1.3 + fi * 7.7, seed));
      float on = office ? (fl < litp * 1.25 ? step(0.2, wh_) : step(0.94, wh_)) : step(w3h(vec2(floor(bi / 3.0), fi + seed)), litp);
      vec3 gl = sty > 5.5 && sty < 6.5 ? mix(glass_col, tint * 0.5, 0.5) : glass_col;
      vec3 lc = mix(lit_col, vec3(0.86, 0.93, 1.0), step(0.55, w3h(vec2(seed, 1.0))) * 0.75);   // warm or cool offices per building
      if (on > 0.5) {
        vec3 room = lc * (0.7 + 0.55 * w3h(vec2(bi, fi + seed + 3.0))) * (0.85 + 0.3 * w3h(vec2(fi, seed + 5.0)));
        if (sty < 5.5) room *= 0.72 + 0.28 * step(0.45, fract(f.y * 9.0));   // blinds
        c = room * 0.22; em = room * 1.7;
      } else {
        c = mix(gl, gl * 3.5 + vec3(0.03, 0.04, 0.06), f.y) + vec3(0.06, 0.08, 0.1) * step(0.92, w3h(vec2(bi, fi + 4.0)));
        rough = 0.05; spec = 0.95;
      }
      if (min(e.x, e.y) < 0.0035 || (sty > 6.5 && abs(fract(uv.x / (bay / 3.0)) - 0.5) * bay / 3.0 < 0.002)) { c = frame_col * 0.5; em = vec3(0.0); rough = 0.4; spec = 0.5; }
    }
  }
  // ---- windows
  if (sty < 4.5 && floors > 0.5) {
    float bi = floor(uv.x / bay), fu = fract(uv.x / bay);
    float fi = uv.y < gh ? 0.0 : 1.0 + floor((uv.y - gh) / fh);
    if (fi < floors) {
      float base = fi < 0.5 ? 0.0 : gh + (fi - 1.0) * fh;
      float shopw = step(fi, 0.5) * shop;
      float isdoor = step(fi, 0.5) * (1.0 - shop) * step(w3h(vec2(bi, seed)), 0.28);
      float arch = sty > 0.5 && sty < 1.5 ? 1.0 : sty > 1.5 && sty < 2.5 ? 2.0 : 0.0;
      float ww = min(bay * 0.46, 0.1), y0 = fh * 0.2, wh = fh * 0.58;
      if (fi < 0.5) { y0 = gh * 0.25; wh = gh * 0.5; }
      if (shopw > 0.5) { ww = bay * 0.74; y0 = gh * 0.12; wh = gh * 0.62; arch = 0.0; }
      if (isdoor > 0.5) { ww = 0.078; y0 = 0.0; wh = gh * 0.8; arch = 1.0; }
      vec2 q = vec2((fu - 0.5) * bay, uv.y - base - y0);
      float d = wsd(q, ww, wh, arch);
      float fw = shopw > 0.5 ? 0.012 : 0.0075;
      float on = step(w3h(vec2(bi * 1.7 + fi * 13.1, seed)), litp);
      if (shopw > 0.5) on = step(w3h(vec2(bi, seed + 9.0)), 0.8);
      if (d > 0.0 && d < 0.011 && shopw < 0.5) c = tint * 1.3 * (0.9 + 0.15 * w3n(q * 300.0));   // the dressed stone surround
      else if (d <= 0.0) {
        vec3 fc = shopw > 0.5 ? mix(vec3(0.1, 0.16, 0.13), vec3(0.28, 0.08, 0.06), step(0.5, w3h(vec2(bi, seed + 2.0)))) : frame_col * (0.6 + 0.6 * tint);
        if (d > -fw) { c = fc * (0.75 + 0.25 * smoothstep(-fw, 0.0, d)); rough = 0.55; }
        else if (isdoor > 0.5) {
          float yf = wh - 0.866 * ww;
          float plank = smoothstep(0.0, 0.0015, abs(fract(q.x / 0.02) - 0.5) * 0.02 - 0.001);
          c = vec3(0.17, 0.1, 0.07) * (0.7 + 0.35 * w3n(q * vec2(80.0, 6.0) + seed)) * mix(0.55, 1.0, plank);
          if (q.y > yf) { float g = step(0.003, abs(q.x)); c = mix(vec3(0.05), lit_col * 0.35, g); em = lit_col * 1.6 * g * on; }
          rough = 0.7;
        } else {
          // glazing bars
          float bars = shopw > 0.5 ? step(abs(fract(q.x / 0.06) - 0.5) * 0.06, 0.0028) + step(abs(q.y - wh * 0.78), 0.003)
                                   : step(abs(q.x), 0.0028) + step(abs(q.y - wh * (arch > 0.5 ? 0.45 : 0.62)), 0.0028);
          float reveal = smoothstep(-fw - 0.014, -fw, d) * (0.5 + 0.5 * step(wh * 0.5, q.y));   // the reveal's shadow, deeper at the top
          if (on > 0.5) {
            float warm = w3h(vec2(bi + 3.0, fi + seed));
            vec3 room = lit_col * mix(vec3(1.0), vec3(1.15, 0.85, 0.6), warm) * (0.55 + 0.6 * q.y / wh);
            float cur = smoothstep(ww * 0.5 - fw - 0.022, ww * 0.5 - fw - 0.006, abs(q.x)) * step(0.5, w3h(vec2(bi, fi + seed + 4.0)));
            vec3 curc = mix(vec3(0.55, 0.12, 0.08), vec3(0.2, 0.35, 0.18), w3h(vec2(fi, seed))) * (0.7 + 0.3 * sin(q.x * 900.0));
            room = mix(room, curc * lit_col, cur * 0.85);
            room *= 1.0 - 0.8 * reveal;
            c = room * 0.25; em = room * (shopw > 0.5 ? 2.6 : 2.0);
          } else {
            vec3 refl = mix(glass_col, glass_col * 3.5 + vec3(0.02, 0.03, 0.05), smoothstep(0.0, wh, q.y + (w3n(q * 40.0 + seed) - 0.5) * 0.04));
            c = refl * (1.0 - 0.6 * reveal); rough = 0.06; spec = 0.9;
          }
          if (arch > 1.5 && on < 0.5) { c = vec3(0.035, 0.03, 0.025); rough = 0.95; spec = 0.05; }   // a ruined arch: open, dark inside
          else if (bars > 0.5) { c = fc * 0.7; em *= 0.08; rough = 0.6; spec = 0.35; }
        }
      }
    }
  }
  // ---- toon walls: windows with thick outlines and shutters, round-topped doors, a face on the front
  if (sty > 7.5 && sty < 8.5) {
    float ol = step(min(uv.x, wlen - uv.x), 0.008) * step(0.2, wlen) + step(uv.y, 0.012);
    float Hh = gh + (floors - 1.0) * fh;
    float fz = 0.0;
    if (shop > 0.5 && floors > 1.5) {
      vec2 fc = vec2(uv.x - wlen * 0.5, uv.y - Hh * 0.6);
      float er = clamp(wlen * 0.07, 0.03, 0.055);
      fz = step(abs(fc.x), er * 3.4) * step(-er * 3.2, fc.y) * step(fc.y, er * 1.8);
      if (fz > 0.5) {
        for (int s2 = -1; s2 <= 1; s2 += 2) {
          vec2 e = fc - vec2(float(s2) * er * 1.5, 0.0);
          float dd = length(e * vec2(1.0, 0.8)) - er;
          if (dd < 0.0) { c = vec3(1.0); if (dd > -0.006) c = vec3(0.06); if (length(e - vec2(float(s2) * er * 0.15, -er * 0.15)) < er * 0.45) c = vec3(0.05); if (length(e - vec2(float(s2) * er * 0.15 + er * 0.12, er * 0.04)) < er * 0.13) c = vec3(1.0); }
          if (length(fc - vec2(float(s2) * er * 2.6, -er * 1.35)) < er * 0.55) c = mix(c, vec3(1.0, 0.45, 0.45), 0.55);
        }
        vec2 m = fc + vec2(0.0, er * 1.3);
        float rr = er * 1.6;
        if (abs(length(m - vec2(0.0, rr)) - rr) < 0.006 && m.y < rr * 0.45 && abs(m.x) < rr * 0.9) c = vec3(0.06);
      }
    }
    if (fz < 0.5 && floors > 0.5) {
      float bi = floor(uv.x / bay), fu = fract(uv.x / bay);
      float fi = uv.y < gh ? 0.0 : 1.0 + floor((uv.y - gh) / fh);
      if (fi < floors) {
        float base = fi < 0.5 ? 0.0 : gh + (fi - 1.0) * fh;
        float door = step(fi, 0.5) * step(w3h(vec2(bi, seed)), 0.3);
        float ww = min(bay * 0.42, 0.085), y0 = fi < 0.5 ? gh * 0.25 : fh * 0.2, wh = fi < 0.5 ? gh * 0.5 : fh * 0.55;
        if (door > 0.5) { ww = 0.08; y0 = 0.0; wh = gh * 0.75; }
        vec2 q = vec2((fu - 0.5) * bay, uv.y - base - y0);
        float rd = door > 0.5 ? ww * 0.5 : 0.018;
        float d = w3box(q - vec2(0.0, wh * 0.5), vec2(ww * 0.5, wh * 0.5) - rd) - rd;
        float sh = abs(abs(q.x) - (ww * 0.5 + 0.02)) - 0.017;
        if (door < 0.5 && sh < 0.0 && q.y > 0.0 && q.y < wh) {
          float hc = w3h(vec2(seed, 3.0));
          vec3 shc = hc < 0.33 ? vec3(0.2, 0.62, 0.35) : hc < 0.66 ? vec3(0.85, 0.3, 0.3) : vec3(0.25, 0.55, 0.85);
          c = shc * (0.9 + 0.15 * step(0.5, fract(q.y / 0.02)));
          if (sh > -0.004 || q.y < 0.004 || q.y > wh - 0.004) c = vec3(0.06);
        }
        if (d < 0.0) {
          if (door > 0.5) { c = vec3(0.55, 0.3, 0.15) * (0.85 + 0.2 * step(0.5, fract(q.x / 0.02))); if (length(q - vec2(0.022, wh * 0.45)) < 0.008) c = vec3(0.95, 0.8, 0.2); }
          else {
            c = mix(vec3(0.55, 0.8, 0.95), vec3(0.85, 0.95, 1.0), q.y / wh);
            if (abs(q.x + q.y * 0.6 - wh * 0.2) < 0.008) c = vec3(1.0);
            if (abs(q.x) < 0.004 || abs(q.y - wh * 0.5) < 0.004) c = vec3(1.0);
          }
          if (d > -0.007) c = vec3(0.06);
        }
      }
    }
    if (ol > 0.5) c = vec3(0.06);
    rough = 0.6; spec = 0.2; em = vec3(0.0);
  }
  if (gild > 0.0 && rough > 0.2) { c = mix(c, c * vec3(1.3, 1.05, 0.5) + vec3(0.1, 0.06, 0.0), gild); spec = mix(spec, 1.0, gild); rough = mix(rough, 0.22, gild); em += c * 0.02 * gild; }
  ALBEDO = c; EMISSION = em; ROUGHNESS = rough; SPECULAR = spec;
}";
    static readonly string CWallShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CWallBody;

    /// Roofs: rows of slates, each its own shade, overlapping (the row above casts a line of shadow), older patches,
    /// moss, and wet streaks; kind 1 fish-scale slates (gothic spires), 2 flat leads.
    const string CRoofBody = @"
uniform vec3 moss : source_color = vec3(0.2, 0.25, 0.19);
uniform float gild = 0.0;
varying vec4 info;
varying vec3 tint;
void vertex() { info = CUSTOM0; tint = COLOR.rgb; }
void fragment() {
  vec2 uv = UV; float seed = info.x, kind = info.y;
  vec3 c; float rough;
  if (kind > 3.5) {   // worn stone slabs: joints, chipped edges, pits, each slab its own shade
    vec2 q = uv / vec2(0.34, 0.27); float row = floor(q.y); q.x += w3h(vec2(row, seed)) * 0.7;
    vec2 cc = floor(q); vec2 f = fract(q); vec2 e = min(f, 1.0 - f) * vec2(0.34, 0.27);
    float j = smoothstep(0.0, 0.009, min(e.x, e.y) + (w3n(uv * 60.0 + seed) - 0.5) * 0.008);
    c = tint * (0.76 + 0.32 * w3h(cc + seed)) * (0.85 + 0.25 * w3fbm(uv * 9.0 + seed));
    c *= mix(0.42, 1.0, j);
    c *= 1.0 - step(0.9, w3n(uv * 140.0 + seed)) * 0.3;
    rough = 0.9;
  } else if (kind > 2.5) {   // toon shingles: big, bright, bold outlines
    float th = 0.05, tw = 0.07;
    float row = floor(uv.y / th); float u = uv.x / tw + mod(row, 2.0) * 0.5;
    vec2 tc = vec2(floor(u), row); vec2 tf = vec2(fract(u), fract(uv.y / th));
    c = tint * (0.85 + 0.2 * w3h(tc + seed)) * (0.82 + 0.3 * tf.y);
    if (tf.y < 0.12 || min(tf.x, 1.0 - tf.x) < 0.035) c = tint * 0.3;
    rough = 0.55;
  } else if (kind < 1.5) {
    float th = kind > 0.5 ? 0.02 : 0.026, tw = kind > 0.5 ? 0.022 : 0.032;
    float row = floor(uv.y / th); float u = uv.x / tw + mod(row, 2.0) * 0.5;
    vec2 tc = vec2(floor(u), row); vec2 tf = vec2(fract(u), fract(uv.y / th));
    float h = w3h(tc + seed);
    c = tint * (0.7 + 0.55 * h);
    float under = smoothstep(0.0, 0.32, tf.y);
    if (kind > 0.5) under = smoothstep(0.0, 0.18, length(vec2(tf.x - 0.5, (tf.y - 0.05) * 0.8)) - 0.0) * smoothstep(0.0, 0.3, tf.y + 0.15);
    c *= mix(0.35, 1.0, under);
    c *= mix(0.6, 1.0, smoothstep(0.0, 0.06, min(tf.x, 1.0 - tf.x)));
    c *= 0.82 + 0.34 * w3n(tc * 0.25 + seed);
    rough = mix(0.28, 0.75, w3fbm(uv * vec2(3.0, 9.0) + seed));
  } else {
    float seam = smoothstep(0.0, 0.004, abs(fract(uv.x / 0.24) - 0.5) * 0.24 - 0.003);
    c = tint * (0.7 + 0.35 * w3fbm(uv * 7.0 + seed)) * mix(0.6, 1.0, seam);
    rough = mix(0.2, 0.7, w3fbm(uv * 2.0 + seed + 3.0));
  }
  float m = smoothstep(0.6, 0.8, w3fbm(uv * 3.0 + seed * 1.3));
  c = mix(c, moss * (0.8 + 0.4 * w3n(uv * 60.0)), m * 0.45 * (step(kind, 2.5) + step(3.5, kind)));
  float sp = 0.55;
  if (gild > 0.0) { c = c * vec3(1.35, 1.1, 0.55) + vec3(0.12, 0.08, 0.0) * gild; rough = mix(rough, 0.2, gild); sp = 1.0; }
  ALBEDO = c; ROUGHNESS = rough; SPECULAR = sp; EMISSION = c * 0.02 * gild;
}";
    static readonly string CRoofShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CRoofBody;

    /// The ground: street setts in rows (mode 0) or the square inside the table, rings of setts round its centre
    /// with polished slabs under the card zones (mode 1). Rain puddles mirror the lamps.
    const string CStreetBody = @"
vec3 cvor(vec2 p) {
  vec2 i = floor(p), f = fract(p); float md = 9.0, md2 = 9.0; vec2 id = vec2(0.0);
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
    vec2 g = vec2(float(x), float(y)); vec2 o = vec2(w3h(i + g), w3h(i + g + 5.3));
    float d = length(g + o - f);
    if (d < md) { md2 = md; md = d; id = i + g; } else if (d < md2) md2 = d;
  }
  return vec3(md2 - md, id);
}
float zseg(vec2 p, vec2 a, vec2 b) { vec2 pa = p - a, ba = b - a; return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0)); }
float zarc(vec2 p, vec2 c, float r, float a0, float a1) { vec2 q = p - c; float a = atan(q.y, q.x); if (a < a0) a += 6.2832; if (a >= a0 && a <= a1) return abs(length(q) - r); return min(length(q - c * 0.0 - r * vec2(cos(a0), sin(a0))), length(q - r * vec2(cos(a1), sin(a1)))); }
float zsign(float k, vec2 p) {
  float d = 9.0;
  if (k < 0.5) { d = min(zarc(p, vec2(-0.22, 0.35), 0.22, 0.0, 3.4), zarc(p, vec2(0.22, 0.35), 0.22, -0.26, 3.14)); d = min(d, zseg(p, vec2(0.0, 0.35), vec2(0.0, -0.7))); }   // Aries
  else if (k < 1.5) { d = min(abs(length(p - vec2(0.0, -0.25)) - 0.33), zarc(p, vec2(0.0, 0.55), 0.42, 3.4, 6.0)); }   // Taurus
  else if (k < 2.5) { d = min(min(zseg(p, vec2(-0.25, -0.55), vec2(-0.25, 0.55)), zseg(p, vec2(0.25, -0.55), vec2(0.25, 0.55))), min(zarc(p, vec2(0.0, 1.1), 0.62, 4.3, 5.1), zarc(p, vec2(0.0, -1.1), 0.62, 1.15, 1.98))); }   // Gemini
  else if (k < 3.5) { d = min(abs(length(p - vec2(-0.3, 0.22)) - 0.13), abs(length(p - vec2(0.3, -0.22)) - 0.13)); d = min(d, min(zarc(p, vec2(0.05, 0.22), 0.36, 0.2, 3.14), zarc(p, vec2(-0.05, -0.22), 0.36, 3.34, 6.28))); }   // Cancer
  else if (k < 4.5) { d = min(abs(length(p - vec2(-0.32, -0.3)) - 0.17), zarc(p, vec2(0.02, 0.2), 0.32, -0.3, 3.3)); d = min(d, zarc(p, vec2(0.45, -0.25), 0.18, 3.14, 6.0)); }   // Leo
  else if (k < 5.5) { for (int i = 0; i < 3; i++) { float x0 = -0.5 + float(i) * 0.3; d = min(d, zseg(p, vec2(x0, -0.55), vec2(x0, 0.25))); if (i < 2) d = min(d, zarc(p, vec2(x0 + 0.15, 0.25), 0.15, 0.0, 3.14)); } d = min(d, abs(length(p - vec2(0.3, -0.3)) - 0.2)); }   // Virgo
  else if (k < 6.5) { d = min(zseg(p, vec2(-0.6, -0.5), vec2(0.6, -0.5)), min(zseg(p, vec2(-0.6, -0.15), vec2(-0.3, -0.15)), zseg(p, vec2(0.3, -0.15), vec2(0.6, -0.15)))); d = min(d, zarc(p, vec2(0.0, 0.05), 0.32, -0.6, 3.74)); }   // Libra
  else if (k < 7.5) { for (int i = 0; i < 3; i++) { float x0 = -0.55 + float(i) * 0.3; d = min(d, zseg(p, vec2(x0, -0.5), vec2(x0, 0.25))); if (i < 2) d = min(d, zarc(p, vec2(x0 + 0.15, 0.25), 0.15, 0.0, 3.14)); } d = min(d, min(zseg(p, vec2(0.05, -0.5), vec2(0.4, -0.2)), min(zseg(p, vec2(0.4, -0.2), vec2(0.22, -0.2)), zseg(p, vec2(0.4, -0.2), vec2(0.4, -0.38))))); }   // Scorpio
  else if (k < 8.5) { d = min(zseg(p, vec2(-0.5, -0.6), vec2(0.5, 0.6)), min(zseg(p, vec2(0.5, 0.6), vec2(0.1, 0.6)), zseg(p, vec2(0.5, 0.6), vec2(0.5, 0.2)))); d = min(d, zseg(p, vec2(-0.35, 0.05), vec2(0.05, -0.35))); }   // Sagittarius
  else if (k < 9.5) { d = min(zseg(p, vec2(-0.55, 0.5), vec2(-0.25, -0.4)), zseg(p, vec2(-0.25, -0.4), vec2(0.0, 0.5))); d = min(d, min(zseg(p, vec2(0.0, 0.5), vec2(0.1, -0.3)), abs(length(p - vec2(0.3, -0.35)) - 0.2))); }   // Capricorn
  else if (k < 10.5) { for (int j = 0; j < 2; j++) { float y = float(j) * 0.4 - 0.2; for (int i = 0; i < 4; i++) { float x0 = -0.6 + float(i) * 0.3; d = min(d, zseg(p, vec2(x0, y), vec2(x0 + 0.15, y + 0.18))); d = min(d, zseg(p, vec2(x0 + 0.15, y + 0.18), vec2(x0 + 0.3, y))); } } }   // Aquarius
  else { d = min(zarc(p, vec2(-0.75, 0.0), 0.55, -1.0, 1.0), zarc(p, vec2(0.75, 0.0), 0.55, 2.14, 4.14)); d = min(d, zseg(p, vec2(-0.3, 0.0), vec2(0.3, 0.0))); }   // Pisces
  return d;
}
uniform int mode = 0;
uniform vec3 stone : source_color = vec3(0.3, 0.31, 0.36);
uniform vec2 open_half = vec2(3.46, 2.26);
uniform float open_r = 0.28;
uniform vec2 zones[28];
uniform int zone_count = 0;
uniform float wet_amt = 0.0;
uniform bool is_plaza = false;
uniform float grid_glow = 0.0;
uniform vec3 glow_col : source_color = vec3(1.0, 0.3, 0.1);
uniform vec2 ell = vec2(0.0);
varying vec3 wpos;
void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wpos.xz;
  float od = w3box(p, open_half - open_r) - open_r;
  if (is_plaza && od > 0.0) discard;
  float se = 0.0;
  if (ell.x > 0.0) { vec2 q = abs(p / ell); se = pow(pow(q.x, 4.0) + pow(q.y, 4.0), 0.25) + (w3fbm(p * 1.4 + 6.0) - 0.5) * 0.1; if (se > 1.0) discard; }
  vec3 c; float edge = 1.0; vec2 cell = vec2(0.0); bool custom = false; vec3 em = vec3(0.0);
  if (mode == 0) {
    float rh = 0.045, rw = 0.065; float row = floor(p.y / rh); float u = p.x / rw + w3h(vec2(row, 3.0)) * 7.0;
    cell = vec2(floor(u), row); vec2 f = vec2(fract(u), fract(p.y / rh));
    vec2 e = min(f, 1.0 - f) * vec2(rw, rh);
    edge = smoothstep(0.0, 0.009, min(e.x, e.y));
  } else if (mode == 3) {   // grass: mottled, blades, dry patches, a few flowers
    custom = true;
    float g1 = w3fbm(p * 1.3), g2 = w3n(p * 70.0), g3 = w3n(p * 230.0);
    c = stone * (0.72 + 0.5 * g1) * (0.85 + 0.25 * g2) * (0.9 + 0.2 * g3);
    c = mix(c, stone * vec3(1.3, 1.15, 0.65), smoothstep(0.6, 0.8, w3fbm(p * 0.6 + 9.0)) * 0.5);
    float fl = step(0.985, w3h(floor(p * 60.0))) * step(0.55, w3fbm(p * 0.8 + 3.0));
    c = mix(c, w3h(floor(p * 60.0) + 1.0) < 0.5 ? vec3(1.0, 0.95, 0.88) : vec3(0.95, 0.75, 0.3), fl);
  } else if (mode == 4) {   // flagstones: irregular slabs, grass in the joints, cracks, moss
    custom = true;
    vec2 q = p / 0.22; float row = floor(q.y); q.x += w3h(vec2(row, 7.0)) * 0.8 + mod(row, 2.0) * 0.5;
    cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f) * 0.22;
    edge = smoothstep(0.0, 0.01, min(e2.x, e2.y) + (w3n(p * 40.0) - 0.5) * 0.008);
    c = stone * (0.78 + 0.35 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 6.0));
    c = mix(stone * vec3(0.5, 0.68, 0.38), c, edge);
    c *= 1.0 - smoothstep(0.012, 0.0, abs(w3fbm(p * 3.0 + cell) - 0.5) * 0.3) * 0.4 * step(0.6, w3h(cell + 3.0));
    c = mix(c, vec3(0.34, 0.44, 0.22), smoothstep(0.55, 0.75, w3fbm(p * 1.1 + 5.0)) * 0.5);
  } else if (mode == 5) {   // red velvet: the pile catching the light, a neon grid
    custom = true;
    float pile = w3fbm(p * 18.0) * 0.6 + w3n(p * 260.0) * 0.4;
    c = stone * (0.62 + 0.6 * pile) * (0.85 + 0.3 * w3fbm(p * 0.7));
    if (grid_glow > 0.0) { vec2 gq = abs(fract(p / 0.6) - 0.5) * 0.6; float ln = smoothstep(0.012, 0.0, min(gq.x, gq.y)); em += vec3(1.0, 0.12, 0.1) * ln * grid_glow; c = mix(c, vec3(0.6, 0.05, 0.05), ln); }
  } else if (mode == 6) {   // a page of the storybook: paper, printed lines, the gutter's shadow
    custom = true;
    c = stone * (0.86 + 0.18 * w3fbm(p * 3.0)) * (0.95 + 0.08 * w3n(p * 300.0));
    vec2 tq = vec2(p.x / 0.028, p.y / 0.075);
    float band = step(abs(fract(tq.y) - 0.5), 0.07);
    float letter = step(0.3, w3h(vec2(floor(tq.x), floor(tq.y)))) * step(0.12, w3h(vec2(floor(tq.x / 5.0), floor(tq.y) + 7.0)));
    c = mix(c, vec3(0.25, 0.2, 0.15), band * letter * 0.28);
    c *= 1.0 - smoothstep(0.35, 0.0, abs(p.x)) * 0.25;
  } else if (mode == 10) {   // cartoon grass: flat, tufts, flowers
    custom = true;
    c = stone * (0.97 + 0.06 * step(0.55, w3fbm(p * 0.35)));
    vec2 g = p * 3.2; vec2 cid = floor(g); vec2 f = fract(g) - 0.5 - (vec2(w3h(cid), w3h(cid + 3.0)) - 0.5) * 0.6;
    float tuft = step(abs(f.x + f.y * 0.5) , 0.022) * step(abs(f.y), 0.07) + step(abs(f.x - f.y * 0.5), 0.022) * step(abs(f.y), 0.07);
    c = mix(c, stone * 0.7, clamp(tuft, 0.0, 1.0) * step(0.45, w3h(cid + 7.0)));
    float fl = step(length(f + vec2(0.22, 0.12)), 0.05) * step(0.86, w3h(cid + 11.0));
    c = mix(c, w3h(cid + 2.0) < 0.5 ? vec3(1.0) : vec3(1.0, 0.85, 0.25), fl);
  } else if (mode == 7) {   // sandy dirt: pebbles, scuffs
    custom = true;
    c = stone * (0.8 + 0.3 * w3fbm(p * 2.0)) * (0.9 + 0.15 * w3n(p * 90.0));
    c = mix(c, stone * 0.68, step(0.93, w3h(floor(p * 45.0))) * 0.6);
    c *= 1.0 - smoothstep(0.55, 0.75, w3fbm(p * 0.8 + 2.0)) * 0.15;
  } else if (mode == 8) {   // a comic burst: rays from the centre, yellow and lime, halftone dots
    custom = true;
    float a = atan(p.y, p.x) + TIME * 0.03; float ray = step(0.5, fract(a / 6.2832 * 28.0));
    float rr = length(p);
    c = mix(vec3(0.5, 0.7, 0.18), vec3(0.85, 0.76, 0.26), ray) * (1.0 - smoothstep(4.0, 16.0, rr) * 0.3);
    vec2 hp = fract(p * 8.0) - 0.5;
    c *= 1.0 - step(length(hp), 0.2 * smoothstep(3.0, 11.0, rr)) * 0.18;
    em = c * 0.04;
  } else if (mode == 9) {   // a dark floor of plates with glowing green circuit lines
    custom = true;
    float g = 0.5; cell = floor(p / g); vec2 f = fract(p / g); vec2 e2 = min(f, 1.0 - f) * g;
    edge = smoothstep(0.0, 0.006, min(e2.x, e2.y));
    c = stone * (0.8 + 0.3 * w3h(cell)) * mix(0.4, 1.0, edge);
    vec2 tq = p / 0.25; vec2 tc = floor(tq); vec2 tf = fract(tq);
    float h1 = w3h(tc + 3.0), tr = 0.0;
    if (h1 < 0.3) tr = smoothstep(0.04, 0.0, abs(tf.y - 0.5)); else if (h1 < 0.55) tr = smoothstep(0.04, 0.0, abs(tf.x - 0.5));
    float pulse = 0.5 + 0.5 * sin(TIME * 2.0 - (tc.x + tc.y) * 0.6);
    em += vec3(0.2, 1.0, 0.45) * tr * (0.35 + 0.65 * pulse) * grid_glow;
    c = mix(c, vec3(0.08, 0.3, 0.15), tr * 0.6);
  } else if (mode == 11) {   // polished marble: big slabs in courses, grey veins, hairline joints
    custom = true;
    vec2 q = p / 0.5; float row = floor(q.y); q.x += mod(row, 2.0) * 0.5;
    cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f) * 0.5;
    edge = smoothstep(0.0, 0.004, min(e2.x, e2.y));
    float vein = smoothstep(0.03, 0.0, abs(w3fbm(p * 1.3 + cell * 3.1) - 0.5)) * 0.5 + smoothstep(0.012, 0.0, abs(w3fbm(p * 3.7 + cell) - 0.5)) * 0.35;
    c = stone * (0.94 + 0.09 * w3h(cell)) * (0.95 + 0.06 * w3fbm(p * 5.0));
    c = mix(c, stone * vec3(0.6, 0.61, 0.67), vein);
    c *= mix(0.7, 1.0, edge);
    if (ell.x > 0.0) {   // a gold inlay band near the plaza's rim
      vec2 qq = abs(p / ell); float sc = pow(pow(qq.x, 4.0) + pow(qq.y, 4.0), 0.25);
      float gb = smoothstep(0.004, 0.0, abs(sc - 0.93) - 0.006) + smoothstep(0.003, 0.0, abs(sc - 0.955) - 0.002);
      c = mix(c, vec3(0.86, 0.66, 0.3), clamp(gb, 0.0, 1.0)); em += vec3(0.2, 0.14, 0.04) * gb;
    }
  } else if (mode == 12) {   // a crystal floor: hexagonal plates, each its own facet, shimmering with thin-film colour, bright seams
    custom = true;
    vec2 hp = p / 0.42; const vec2 hs = vec2(1.0, 1.7320508);
    vec4 hc = floor(vec4(hp, hp - vec2(0.5, 1.0)) / hs.xyxy) + 0.5;
    vec4 hh = vec4(hp - hc.xy * hs, hp - (hc.zw + 0.5) * hs);
    bool first = dot(hh.xy, hh.xy) < dot(hh.zw, hh.zw);
    vec2 hl = first ? hh.xy : hh.zw; cell = first ? hc.xy : hc.zw + 0.5;
    vec2 ha = abs(hl); float hd = 0.5 - max(dot(ha, hs * 0.5), ha.x);
    edge = smoothstep(0.0, 0.025, hd);
    float fr = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.5);
    float tilt = w3h(cell) * 6.2832;
    vec3 irid = 0.5 + 0.5 * cos(6.2832 * (vec3(0.0, 0.33, 0.67) + w3fbm(p * 0.35 + cell * 0.2) * 1.6 + fr + dot(hl, vec2(cos(tilt), sin(tilt))) * 0.6));
    c = stone * (0.8 + 0.22 * w3h(cell + 4.0)) * (0.9 + 0.15 * dot(hl, vec2(cos(tilt), sin(tilt))));
    c = mix(c, irid * vec3(0.9, 0.9, 1.0), 0.14);
    c *= 0.82 + 0.3 * smoothstep(0.0, 0.25, hd) * w3h(cell + 9.0);   // each plate tilted its own way catches the light differently
    c += vec3(0.08) * smoothstep(0.012, 0.0, abs(w3fbm(p * 2.5 + cell) - 0.5)) ;   // an inner fracture glint
    em += vec3(0.95, 0.9, 1.0) * smoothstep(0.015, 0.0, hd) * 0.35;
    c = mix(vec3(0.95, 0.93, 1.0), c, edge);
  } else if (mode == 13) {   // the gold hall's floor: cream marble, a band of the zodiac in dark marble and gold, gold rings, a chequer beyond
    custom = true;
    vec2 qe = abs(p / vec2(4.4, 3.2)); float sc = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25);
    float ang = atan(p.y, p.x) / 6.2832 + 0.5;
    vec3 gold = vec3(0.92, 0.7, 0.32), brown = vec3(0.3, 0.15, 0.07);
    float vein = smoothstep(0.03, 0.0, abs(w3fbm(p * 1.2) - 0.5)) + smoothstep(0.01, 0.0, abs(w3fbm(p * 3.1 + 2.0) - 0.5)) * 0.5;
    c = stone * (0.88 + 0.16 * w3fbm(p * 4.0));
    c = mix(c, stone * vec3(0.7, 0.55, 0.4), vein * 0.5);
    float lines = 0.0;
    if (sc > 1.07 && sc < 1.2) {
      c = brown * (0.75 + 0.35 * w3fbm(p * 3.0)) + vec3(0.1, 0.05, 0.0) * vein;
      float f = fract(ang * 24.0), sec = floor(ang * 24.0);
      lines += step(min(f, 1.0 - f), 0.006);
      vec2 g = vec2((f - 0.5) * 2.0, (sc - 1.135) / 0.05);
      float gl = 0.0;
      if (mod(sec, 2.0) > 0.5) { float st = length(g) * (0.6 + 0.4 * cos(atan(g.y, g.x) * 4.0)); gl = step(st, 0.16); }
      else gl = step(zsign(mod(floor(sec / 2.0), 12.0), g), 0.075);
      lines += clamp(gl, 0.0, 1.0);
    } else if (sc >= 1.245) {
      vec2 r45 = mat2(vec2(0.7071, 0.7071), vec2(-0.7071, 0.7071)) * p;
      vec2 dq = floor(r45 / 0.42); vec2 df = fract(r45 / 0.42);
      float chk = mod(dq.x + dq.y, 2.0);
      c = mix(c, brown * (0.85 + 0.3 * w3fbm(p * 3.0)), chk);
      lines += step(min(min(df.x, 1.0 - df.x), min(df.y, 1.0 - df.y)), 0.012) * 0.7;
    }
    lines += step(abs(sc - 1.065), 0.005) + step(abs(sc - 1.205), 0.005) + step(abs(sc - 1.226), 0.008) + step(abs(sc - 0.97), 0.004);
    lines = clamp(lines, 0.0, 1.0);
    c = mix(c, gold * (0.85 + 0.2 * w3n(p * 40.0)), lines); em += gold * lines * 0.12;
  } else if (mode == 14) {   // dark rock: broken plates, cracks, a glow seeping from the deepest of them
    custom = true;
    float n1 = w3fbm(p * 0.9);
    float k1 = abs(w3fbm(p * 1.6 + 3.0) - 0.5), k2 = abs(w3fbm(p * 4.2 + 9.0) - 0.5);
    c = stone * (0.68 + 0.55 * n1) * (0.82 + 0.3 * w3n(p * 30.0)) * (0.9 + 0.15 * w3n(p * 140.0));
    c *= 1.0 - (smoothstep(0.03, 0.0, k1) * 0.7 + smoothstep(0.012, 0.0, k2) * 0.45);
    em += glow_col * smoothstep(0.012, 0.0, k1) * grid_glow * (0.6 + 0.4 * sin(TIME * 1.3 + p.x));
  } else if (mode == 15) {   // an old deck: planks in rows, grain, dark gaps, wet rot and moss toward the ends
    custom = true;
    float pw = 0.17; float row = floor(p.y / pw); float u = p.x / 1.3 + w3h(vec2(row, 2.0));
    cell = vec2(floor(u), row); vec2 f = vec2(fract(u), fract(p.y / pw));
    float gap = smoothstep(0.0, 0.07, min(f.y, 1.0 - f.y)) * smoothstep(0.0, 0.012, min(f.x, 1.0 - f.x));
    float grain = 0.82 + 0.22 * w3n(vec2(p.x * 2.5 + cell.y * 7.0, p.y * 70.0)) + 0.08 * sin(p.x * 36.0 + w3n(p * 4.0) * 7.0);
    c = stone * (0.65 + 0.45 * w3h(cell)) * grain * mix(0.18, 1.0, gap);
    float nail = step(length(vec2((min(f.x, 1.0 - f.x)) * 1.3 - 0.04, (f.y - 0.5) * pw)), 0.007);
    c = mix(c, vec3(0.12, 0.1, 0.08), nail);
    c = mix(c, vec3(0.16, 0.2, 0.09), smoothstep(0.58, 0.75, w3fbm(p * 1.3 + 4.0)) * 0.6);
    c *= 0.8 + 0.25 * w3fbm(p * 0.7);
  } else if (mode == 16) {   // obsidian: irregular glassy slabs, bevelled, magenta light in the joints, claw scores
    custom = true;
    vec3 v = cvor(p / 0.42); cell = v.yz;
    edge = smoothstep(0.0, 0.07, v.x);
    c = stone * (0.55 + 0.55 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 5.0 + cell));
    c += vec3(0.06, 0.04, 0.07) * smoothstep(0.14, 0.06, v.x) * edge;                       // the bevel catching light
    c *= mix(0.15, 1.0, edge);
    em += glow_col * smoothstep(0.04, 0.0, v.x) * grid_glow * (0.6 + 0.4 * sin(TIME * 1.5 + cell.x * 1.7 + cell.y));
    if (w3h(cell + 9.0) < 0.18) {   // three claw scores across the slab
      float ang = w3h(cell + 3.0) * 3.1416; vec2 dir = vec2(cos(ang), sin(ang)); vec2 q = p - (cell + 0.5) * 0.42;
      float along = dot(q, dir), across = dot(q, vec2(-dir.y, dir.x));
      float sc = 0.0; for (int k = -1; k <= 1; k++) sc += smoothstep(0.008, 0.0, abs(across - float(k) * 0.04)) * step(abs(along), 0.12);
      c *= 1.0 - sc * 0.6; em += glow_col * sc * 0.25 * grid_glow;
    }
  } else if (mode == 17) {   // basalt hexes, mortar seeping heat, iron grates over the lava below
    custom = true;
    vec2 hp = p / 0.3; const vec2 hs = vec2(1.0, 1.7320508);
    vec4 hc = floor(vec4(hp, hp - vec2(0.5, 1.0)) / hs.xyxy) + 0.5;
    vec4 hh = vec4(hp - hc.xy * hs, hp - (hc.zw + 0.5) * hs);
    bool first = dot(hh.xy, hh.xy) < dot(hh.zw, hh.zw);
    vec2 hl = first ? hh.xy : hh.zw; cell = first ? hc.xy : hc.zw + 0.5;
    vec2 ha = abs(hl); float hd = 0.5 - max(dot(ha, hs * 0.5), ha.x);
    edge = smoothstep(0.0, 0.05, hd);
    c = stone * (0.6 + 0.5 * w3h(cell)) * (0.8 + 0.3 * w3n(p * 40.0)) * mix(0.2, 1.0, edge);
    c *= 0.9 + 0.2 * smoothstep(0.3, 0.05, hd);
    em += vec3(1.0, 0.35, 0.05) * smoothstep(0.02, 0.0, hd) * grid_glow * 0.2 * step(0.55, w3h(cell + 2.0));
    if (w3h(cell + 4.0) < 0.035 && !is_plaza) {
      float bars = step(0.5, fract((hl.x + hl.y) * 9.0)) * step(0.12, hd);
      vec3 lava = mix(vec3(1.0, 0.45, 0.05), vec3(1.0, 0.85, 0.3), w3fbm(p * 3.0 + vec2(TIME * 0.3, 0.0)));
      c = mix(vec3(0.05), vec3(0.12, 0.1, 0.09), bars); em += lava * (1.0 - bars) * step(0.1, hd) * 0.9;
    }
  } else if (mode == 18) {   // old cobbles, worn round, dirt between, dead leaves blown over them
    custom = true;
    vec3 v = cvor(p / 0.16); cell = v.yz;
    edge = smoothstep(0.0, 0.18, v.x);
    c = stone * (0.65 + 0.4 * w3h(cell)) * (0.8 + 0.3 * w3n(p * 50.0)) * mix(0.35, 1.0, edge);
    c = mix(stone * vec3(0.55, 0.5, 0.45) * 0.6, c, smoothstep(0.0, 0.05, v.x));
    vec2 lg = p * 6.0; vec2 lc = floor(lg); vec2 lf = fract(lg) - 0.5;
    if (w3h(lc + 2.0) < 0.22) {
      float la = w3h(lc) * 6.2832; vec2 lq = mat2(vec2(cos(la), sin(la)), vec2(-sin(la), cos(la))) * (lf - (vec2(w3h(lc + 7.0), w3h(lc + 8.0)) - 0.5) * 0.4);
      float leaf = smoothstep(0.02, 0.0, length(lq * vec2(1.0, 2.2)) - 0.16);
      vec3 lcol = mix(vec3(0.35, 0.22, 0.1), vec3(0.5, 0.36, 0.16), w3h(lc + 1.0));
      lcol *= 1.0 - smoothstep(0.012, 0.0, abs(lq.y)) * 0.4;
      c = mix(c, lcol, leaf);
    }
  } else if (mode == 19) {   // a cathedral floor: black and blood-red marble in squares, veined, brass lines, quatrefoils
    custom = true;
    vec2 q = p / 0.5; cell = floor(q); vec2 f = fract(q);
    float chk = mod(cell.x + cell.y, 2.0);
    vec3 base = mix(vec3(0.05, 0.04, 0.05), vec3(0.17, 0.03, 0.035), chk);
    float vein = smoothstep(0.03, 0.0, abs(w3fbm(p * 1.6 + cell * 2.0) - 0.5));
    c = base * (0.8 + 0.4 * w3fbm(p * 4.0)) + vec3(0.25, 0.22, 0.22) * vein * 0.4;
    vec2 e2 = min(f, 1.0 - f); float line = smoothstep(0.012, 0.0, min(e2.x, e2.y));
    vec2 cq = (f - 0.0); vec2 cr = min(cq, 1.0 - cq) * 0.5;
    float qf = 0.0; vec2 k = abs(fract(q + 0.5) - 0.5);
    for (int i = 0; i < 4; i++) { float a = float(i) * 1.5708; qf += smoothstep(0.012, 0.0, abs(length(k - 0.09 * vec2(cos(a), sin(a))) - 0.09)); }
    float brass = clamp(line + qf * step(max(k.x, k.y), 0.2), 0.0, 1.0);
    c = mix(c, vec3(0.62, 0.42, 0.2), brass); em += vec3(0.4, 0.05, 0.02) * brass * grid_glow;
  } else if (mode == 20) {   // cave earth: pebbles, grit, threads of silk laid over it
    custom = true;
    c = stone * (0.75 + 0.35 * w3fbm(p * 2.0)) * (0.85 + 0.2 * w3n(p * 80.0));
    vec3 v = cvor(p / 0.06); float peb = step(0.82, w3h(v.yz)) * smoothstep(0.0, 0.1, v.x);
    c = mix(c, stone * 1.5 * (0.7 + 0.5 * w3h(v.yz + 1.0)), peb);
    float silk = 0.0;
    for (int i = 0; i < 3; i++) { float a = float(i) * 1.05 + w3fbm(p * 0.3) * 2.0; vec2 d = vec2(cos(a), sin(a)); silk += smoothstep(0.006, 0.0, abs(fract(dot(p, d) * 3.0 + w3fbm(p * 0.7 + float(i)) * 3.0) - 0.5) * 0.33) * step(0.55, w3fbm(p * 0.8 + float(i) * 4.0)); }
    c = mix(c, vec3(0.85, 0.85, 0.9), clamp(silk, 0.0, 1.0) * 0.6);
  } else if (mode == 21) {   // black glass: deep, mirror-smooth, rainbow light crawling through it
    custom = true;
    vec3 v = cvor(p / 0.9); cell = v.yz;
    edge = smoothstep(0.0, 0.03, v.x);
    c = stone * (0.6 + 0.4 * w3h(cell)) * mix(0.3, 1.0, edge);
    float ca = w3fbm(p * 0.7 + vec2(TIME * 0.05, -TIME * 0.03));
    float caus = pow(abs(sin(ca * 22.0)), 10.0) * smoothstep(0.35, 0.7, w3fbm(p * 0.4 + TIME * 0.02));
    vec3 hue = 0.5 + 0.5 * cos(6.2832 * (vec3(0.0, 0.33, 0.67) + p.x * 0.08 + p.y * 0.05 + TIME * 0.05));
    em += hue * caus * 0.1 * step(0.6, w3fbm(p * 0.25 + 3.0)) + vec3(0.6, 0.5, 1.0) * smoothstep(0.02, 0.0, v.x) * 0.08;
  } else if (mode == 22) {   // sun-baked mud: polygons curling at their edges, deep cracks, dust
    custom = true;
    vec3 v = cvor(p / 0.32); cell = v.yz;
    float crack = smoothstep(0.0, 0.05, v.x);
    c = stone * (0.82 + 0.25 * w3h(cell)) * (0.85 + 0.2 * w3fbm(p * 6.0 + cell));
    c *= 1.0 + 0.18 * smoothstep(0.16, 0.05, v.x) * crack;                       // the curled lip catches the sun
    c = mix(stone * 0.22, c, crack); edge = crack;
    c = mix(c, stone * 1.15, smoothstep(0.6, 0.8, w3fbm(p * 0.8 + 3.0)) * 0.3);   // drifted dust
  } else if (mode == 23) {   // wind-rippled sand, old paving showing through
    custom = true;
    float rip = sin(dot(p, vec2(0.8, 0.6)) * 22.0 + w3fbm(p * 1.5) * 6.0);
    c = stone * (0.9 + 0.06 * rip) * (0.9 + 0.15 * w3fbm(p * 2.0)) * (0.95 + 0.08 * w3n(p * 120.0));
    float slabZone = smoothstep(0.52, 0.6, w3fbm(p * 0.35 + 7.0));
    vec2 q = p / vec2(0.55, 0.38); float row = floor(q.y); q.x += mod(row, 2.0) * 0.5; vec2 f = fract(q); cell = vec2(floor(q.x), row);
    vec2 e2 = min(f, 1.0 - f) * vec2(0.55, 0.38); float j = smoothstep(0.0, 0.012, min(e2.x, e2.y));
    vec3 slab = stone * vec3(0.86, 0.8, 0.74) * (0.75 + 0.3 * w3h(cell)) * (0.85 + 0.2 * w3fbm(p * 6.0 + cell)) * mix(0.55, 1.0, j);
    float cover = smoothstep(0.45, 0.65, w3fbm(p * 1.4 + 2.0) + rip * 0.05);
    c = mix(c, slab, slabZone * step(0.3, w3h(cell + 4.0)) * (1.0 - cover) * 0.85);
  } else if (mode == 24) {   // sandstone flags in courses, worn, a band of carved glyphs round the court
    custom = true;
    vec2 q = p / vec2(0.62, 0.42); float row = floor(q.y); q.x += mod(row, 2.0) * 0.5; vec2 f = fract(q); cell = vec2(floor(q.x), row);
    vec2 e2 = min(f, 1.0 - f) * vec2(0.62, 0.42); edge = smoothstep(0.0, 0.01, min(e2.x, e2.y));
    c = stone * (0.78 + 0.3 * w3h(cell)) * (0.85 + 0.2 * w3fbm(p * 5.0 + cell)) * mix(0.4, 1.0, edge);
    c *= 1.0 - step(0.75, w3h(cell + 2.0)) * smoothstep(0.02, 0.0, abs(w3fbm(p * 3.0 + cell) - 0.5)) * 0.4;
    if (ell.x > 0.0) {
      vec2 qe = abs(p / ell); float sc = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25);
      if (sc > 0.87 && sc < 0.95) {
        float ang = atan(p.y, p.x) / 6.2832 + 0.5; float gf = fract(ang * 90.0); float gy = (sc - 0.91) / 0.04;
        float gk = w3h(vec2(floor(ang * 90.0), 1.0)); vec2 g = vec2((gf - 0.5) * 1.6, gy);
        float gk2 = w3h(vec2(floor(ang * 90.0), 2.0)), gk3 = w3h(vec2(floor(ang * 90.0), 3.0));
        float sg = gk < 0.5 ? 1.0 : -1.0;
        float dd = zseg(g, vec2(0.0, -0.7), vec2(0.0, 0.7));
        if (gk2 > 0.25) dd = min(dd, zseg(g, vec2(0.0, 0.55), vec2(0.42 * sg, 0.15 + gk3 * 0.2)));
        if (gk3 > 0.35) dd = min(dd, zseg(g, vec2(0.0, -0.05), vec2(-0.42 * sg, -0.45 + gk2 * 0.3)));
        if (gk > 0.7) dd = min(dd, zseg(g, vec2(0.0, 0.05), vec2(0.4 * sg, 0.45)));
        if (gk2 < 0.18) dd = min(dd, abs(length(g - vec2(0.0, 0.3)) - 0.2));
        if (gk3 < 0.12) dd = length(g) - 0.1;
        float gl = smoothstep(0.1, 0.05, dd);
        c *= 1.0 - clamp(gl, 0.0, 1.0) * 0.55;
        em += glow_col * clamp(gl, 0.0, 1.0) * grid_glow * (0.6 + 0.4 * sin(TIME * 1.5 + ang * 40.0));
        c *= 1.0 - (step(abs(sc - 0.87), 0.004) + step(abs(sc - 0.95), 0.004)) * 0.5;
      }
    }
  } else if (mode == 25) {   // cooled lava: ropy pahoehoe folds in lobes, glassy crests, some lobes split and glowing, ash
    custom = true;
    vec3 v = cvor(p / 0.9); cell = v.yz;
    float lobe = smoothstep(0.0, 0.08, v.x);
    float ang2 = w3h(cell) * 6.2832; vec2 dd = vec2(cos(ang2), sin(ang2));
    float rope = 0.5 + 0.5 * sin(dot(p, dd) * 9.0 + w3fbm(p * 1.3 + cell) * 5.0);
    c = stone * (0.55 + 0.5 * rope) * (0.8 + 0.3 * w3h(cell + 1.0)) * (0.85 + 0.25 * w3n(p * 60.0));
    c += vec3(0.05, 0.04, 0.06) * pow(rope, 6.0);
    c *= mix(0.35, 1.0, lobe);
    c = mix(c, vec3(0.24, 0.22, 0.21), smoothstep(0.55, 0.75, w3fbm(p * 0.6 + 11.0)) * 0.55 * (1.0 - rope * 0.5));
    float fis = smoothstep(0.035, 0.0, v.x) * step(0.82, w3h(cell + 7.0));
    em += glow_col * fis * grid_glow * (0.6 + 0.4 * sin(TIME * 1.3 + cell.x * 2.1 + cell.y));
    edge = lobe;
  } else if (mode == 26) {   // forest floor: dark soil, fallen leaves lying every which way in drifts, moss cushions, twigs
    custom = true;
    c = stone * (0.7 + 0.35 * w3fbm(p * 3.0)) * (0.88 + 0.18 * w3n(p * 90.0));
    float drift = smoothstep(0.3, 0.6, w3fbm(p * 0.8 + 4.0));
    for (int L = 0; L < 2; L++) {
      vec2 lg = p * (16.0 + float(L) * 7.0) + float(L) * 3.7; vec2 lc = floor(lg); vec2 lf = fract(lg) - 0.5;
      if (w3h(lc + 2.0 + float(L)) < 0.55 * drift + 0.1) {
        float la = w3h(lc) * 6.2832; vec2 lq = mat2(vec2(cos(la), sin(la)), vec2(-sin(la), cos(la))) * (lf - (vec2(w3h(lc + 7.0), w3h(lc + 8.0)) - 0.5) * 0.4);
        float leaf = smoothstep(0.03, 0.0, length(lq * vec2(1.0, 2.0)) - 0.2);
        vec3 lcol = mix(vec3(0.42, 0.28, 0.13), vec3(0.6, 0.45, 0.2), w3h(lc + 1.0)); lcol = mix(lcol, vec3(0.3, 0.22, 0.12), step(0.75, w3h(lc + 4.0)));
        lcol *= (1.0 - smoothstep(0.012, 0.0, abs(lq.y)) * 0.35) * (0.85 + 0.25 * w3n(lq * 30.0));
        c = mix(c * (1.0 - leaf * 0.25), lcol, leaf * 0.95);
      }
    }
    float moss = smoothstep(0.56, 0.68, w3fbm(p * 1.3 + 1.0));
    c = mix(c, vec3(0.2, 0.34, 0.1) * (0.55 + 0.6 * w3n(p * 120.0)) * (0.8 + 0.3 * w3fbm(p * 9.0)), moss);
    float tw = smoothstep(0.004, 0.0, abs(fract(dot(p, vec2(0.7, 0.7)) * 3.0 + w3fbm(p * 2.0) * 2.0) - 0.5) / 3.0) * step(0.78, w3fbm(p * 1.7 + 8.0));
    c *= 1.0 - tw * 0.45;
  } else if (mode == 27) {   // alpine ground: gravel, bedrock slabs breaking through, tundra turf (glow_col) and lichen, old snow (grid_glow) in hollows
    custom = true;
    vec3 v = cvor(p / 0.035); cell = v.yz;
    c = stone * (0.6 + 0.5 * w3h(v.yz)) * mix(0.55, 1.0, smoothstep(0.0, 0.2, v.x));
    vec3 sv = cvor(p / 0.6); float slab = smoothstep(0.5, 0.62, w3fbm(p * 0.5 + 3.0));
    vec3 sc = stone * 1.12 * (0.75 + 0.3 * w3h(sv.yz)) * (0.85 + 0.2 * w3fbm(p * 6.0)) * mix(0.4, 1.0, smoothstep(0.0, 0.04, sv.x));
    c = mix(c, sc, slab);
    c = mix(c, glow_col * (0.7 + 0.5 * w3n(p * 60.0)), smoothstep(0.5, 0.65, w3fbm(p * 0.8 + 11.0)) * (1.0 - slab));
    c = mix(c, vec3(0.66, 0.68, 0.5), step(0.8, w3fbm(p * 5.0 + 2.0)) * slab * 0.35);
    c = mix(c, vec3(0.9, 0.92, 0.96) * (0.92 + 0.08 * w3n(p * 30.0)), smoothstep(0.6, 0.7, w3fbm(p * 0.45 + 20.0)) * grid_glow);
  } else if (mode == 28) {   // a wave-washed rock shelf: dark slabs, weed in the cracks, barnacles, little pools
    custom = true;
    vec3 v = cvor(p / 0.55); cell = v.yz;
    edge = smoothstep(0.0, 0.05, v.x);
    c = stone * (0.6 + 0.45 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 6.0 + cell)) * mix(0.3, 1.0, edge);
    c = mix(c, vec3(0.1, 0.13, 0.07) * (0.7 + 0.5 * w3n(p * 70.0)), smoothstep(0.045, 0.0, v.x) * 0.7 * step(0.4, w3fbm(p * 1.4 + cell)));
    c = mix(c, vec3(0.62, 0.6, 0.55), step(0.93, w3n(p * 55.0)) * step(0.55, w3fbm(p * 2.0 + 3.0)) * 0.55);
    c = mix(c, stone * 0.35 + vec3(0.02, 0.05, 0.06), smoothstep(0.62, 0.66, w3fbm(p * 0.9 + 9.0)));
  } else if (mode == 29) {   // sand: ripples, shell grit, darker damp patches; caustics (grid_glow, glow_col) under water
    custom = true;
    float rip = sin(dot(p, vec2(0.6, 0.8)) * 18.0 + w3fbm(p * 1.3) * 5.0);
    c = stone * (0.9 + 0.07 * rip) * (0.9 + 0.12 * w3fbm(p * 2.5)) * (0.94 + 0.08 * w3n(p * 140.0));
    c = mix(c, vec3(0.95, 0.92, 0.86), step(0.93, w3n(p * 90.0)) * 0.7);
    c = mix(c, stone * 0.72, smoothstep(0.6, 0.75, w3fbm(p * 0.5 + 5.0)) * 0.45);
    vec3 cv = cvor(p * 1.6 + vec2(TIME * 0.12, TIME * 0.08) + w3fbm(p * 0.8 + TIME * 0.05) * 1.5);
    em += glow_col * smoothstep(0.045, 0.0, cv.x) * grid_glow;
  } else if (mode == 30) {   // a sunken plaza: great worn flags, algae, drifted sand; caustics
    custom = true;
    vec2 q = p / 0.6; cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f); edge = smoothstep(0.0, 0.03, min(e2.x, e2.y));
    c = stone * (0.75 + 0.3 * w3h(cell)) * (0.85 + 0.2 * w3fbm(p * 5.0 + cell)) * mix(0.45, 1.0, edge);
    c = mix(c, vec3(0.22, 0.32, 0.18) * (0.7 + 0.5 * w3n(p * 60.0)), smoothstep(0.55, 0.7, w3fbm(p * 1.1 + 2.0)) * 0.7);
    c = mix(c, vec3(0.62, 0.62, 0.52), smoothstep(0.6, 0.75, w3fbm(p * 0.6 + 7.0)) * 0.6);
    vec3 cv = cvor(p * 1.6 + vec2(TIME * 0.12, TIME * 0.08) + w3fbm(p * 0.8 + TIME * 0.05) * 1.5);
    em += glow_col * smoothstep(0.045, 0.0, cv.x) * grid_glow;
  } else if (mode == 31) {   // moon dust: craters of every size with raised rims, pebbles, crystal glints
    custom = true;
    c = stone * (0.78 + 0.32 * w3fbm(p * 1.3)) * (0.9 + 0.12 * w3n(p * 120.0));
    for (int k = 0; k < 3; k++) {
      float fk = float(k); float sc = k == 0 ? 0.55 : k == 1 ? 1.6 : 4.5;
      vec2 q = p * sc; vec2 ci = floor(q); vec2 f = fract(q) - 0.5;
      vec2 o = (vec2(w3h(ci + fk * 7.0), w3h(ci + 3.1 + fk)) - 0.5) * 0.45;
      float rr = 0.16 + 0.2 * w3h(ci + 9.0); vec2 d2 = (f - o) / rr; float d = length(d2);
      float on = step(0.45, w3h(ci + 13.0 + fk));
      float bowl = smoothstep(1.0, 0.75, d); float rim = smoothstep(0.3, 0.0, abs(d - 1.05));
      c *= mix(1.0, 0.68 + 0.25 * d + d2.x * 0.18, on * bowl);
      c *= 1.0 + rim * on * 0.28 * (0.6 - d2.x * 0.4);
    }
    c = mix(c, stone * 0.6, step(0.93, w3h(floor(p * 40.0))) * 0.5);
    em += glow_col * step(0.996, w3h(floor(p * 55.0) + 3.0)) * grid_glow * (0.4 + 0.6 * sin(TIME * 2.0 + p.x * 9.0 + p.y * 5.0));
  } else if (mode == 32) {   // dark dressed stone in squares, the joints inlaid with neon (glow_col), pulses running along
    custom = true;
    vec2 g = p / 0.5; cell = floor(g); vec2 f = fract(g); vec2 dl = min(f, 1.0 - f); float dmin = min(dl.x, dl.y);
    edge = smoothstep(0.0, 0.05, dmin);
    c = stone * (0.7 + 0.35 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 5.0 + cell)) * mix(0.55, 1.0, edge);
    c *= 1.0 - smoothstep(0.6, 0.8, w3fbm(p * 1.4 + cell * 0.3)) * 0.25;
    c = mix(c, stone * 1.35, step(0.9, w3n(p * 70.0)) * 0.3);
    float ln = smoothstep(0.022, 0.0, dmin);
    float px = smoothstep(0.9, 1.0, fract(g.x * 0.1 - TIME * 0.3 + w3h(vec2(floor(g.y + 0.5), 1.0)) * 4.0)) * step(dl.y, 0.05);
    float pz = smoothstep(0.9, 1.0, fract(g.y * 0.1 + TIME * 0.25 + w3h(vec2(floor(g.x + 0.5), 2.0)) * 4.0)) * step(dl.x, 0.05);
    c = mix(c, glow_col * 0.25, ln * 0.8);
    em += glow_col * ln * (0.3 + 1.8 * max(px, pz)) * grid_glow;
  } else if (mode == 33) {   // black basalt flags in courses, joints and veins burning (glow_col)
    custom = true;
    vec2 q = p / 0.5; float row = floor(q.y); q.x += mod(row, 2.0) * 0.5 + w3h(vec2(row, 2.0)) * 0.3;
    cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f); edge = smoothstep(0.0, 0.03, min(e2.x, e2.y));
    c = stone * (0.7 + 0.35 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 4.0 + cell)) * mix(0.35, 1.0, edge);
    float vein = smoothstep(0.014, 0.0, abs(w3fbm(p * 1.4 + 3.0) - 0.5)) * step(0.55, w3fbm(p * 0.6));
    float joint = (1.0 - edge) * step(0.62, w3h(cell + 4.0));
    c = mix(c, glow_col * 0.35, vein * 0.6);
    em += glow_col * (vein * 0.8 + joint * 0.35) * grid_glow * (0.65 + 0.35 * sin(TIME * 1.5 + w3h(cell) * 6.0));
  } else if (mode == 34) {   // a dark moor: grass, heather, bare rock; plasma (glow_col) crawling in the cracks
    custom = true;
    c = stone * (0.62 + 0.55 * w3fbm(p * 1.1)) * (0.85 + 0.25 * w3n(p * 60.0));
    c = mix(c, vec3(0.3, 0.18, 0.34) * (0.8 + 0.4 * w3n(p * 90.0)), smoothstep(0.52, 0.7, w3fbm(p * 0.9 + 4.0)) * 0.7);
    c = mix(c, vec3(0.25, 0.24, 0.27) * (0.8 + 0.4 * w3n(p * 30.0)), smoothstep(0.62, 0.72, w3fbm(p * 0.5 + 8.0)) * 0.8);
    float crack = smoothstep(0.008, 0.0, abs(w3fbm(p * 0.9 + 1.0) - 0.5));
    em += glow_col * crack * grid_glow * smoothstep(0.6, 0.8, w3n(p * 0.35 + vec2(TIME * 0.15, -TIME * 0.1)));
  } else if (mode == 35) {   // white-hot stone in big slabs, red and black lines of light racing across it
    custom = true;
    vec2 q = p / 0.9; cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f); edge = smoothstep(0.0, 0.02, min(e2.x, e2.y));
    c = stone * (0.86 + 0.14 * w3h(cell)) * (0.92 + 0.1 * w3fbm(p * 3.0 + cell)) * mix(0.72, 1.0, edge);
    vec2 d = normalize(vec2(1.0, 0.12)); vec2 nr = vec2(-d.y, d.x);
    float across = dot(p, nr), along = dot(p, d);
    float lane = floor(across / 0.11); float lf = fract(across / 0.11);
    float h = w3h(vec2(lane, 3.0));
    float w = 0.15 + 0.75 * w3h(vec2(lane, 5.0));
    float seg = smoothstep(0.5, 0.56, fract(along * 0.06 * (0.6 + h) - TIME * (0.5 + 1.4 * h) + h * 7.0));
    float line = smoothstep(w * 0.5 + 0.03, w * 0.5, abs(lf - 0.5)) * seg * step(0.5, h);
    bool red = w3h(vec2(lane, 9.0)) < 0.55;
    vec3 lc = red ? vec3(0.72, 0.03, 0.03) : vec3(0.025, 0.02, 0.025);
    c = mix(c, lc, line * 0.95);
    em += glow_col * 0.08 * grid_glow * (1.0 - line) + (red ? vec3(0.6, 0.02, 0.01) : vec3(0.0)) * line * 0.5 * grid_glow;
  } else if (mode == 37) {   // polished white marble slabs, grey veins, gold inlay lines (a grid every 3 slabs, two bands near the court edge); plain under the cards
    custom = true;
    float sz = 0.6; vec2 q = p / sz; cell = floor(q); vec2 f = fract(q); vec2 e2 = min(f, 1.0 - f) * sz; edge = smoothstep(0.0, 0.008, min(e2.x, e2.y));
    float vein = smoothstep(0.03, 0.0, abs(w3fbm(p * 1.3 + cell * 3.1) - 0.5)) * 0.3 + smoothstep(0.012, 0.0, abs(w3fbm(p * 3.0 + 9.0 + cell) - 0.5)) * 0.22;
    c = stone * (0.9 + 0.1 * w3h(cell)) * (1.0 - vein) * mix(0.82, 1.0, edge);
    float gl = 0.0;
    if (!is_plaza) {
      vec2 g = abs(fract(p / (sz * 3.0) + 0.5) - 0.5) * sz * 3.0; gl = smoothstep(0.014, 0.006, min(g.x, g.y));
      if (ell.x > 0.0) { vec2 qe = abs(p / ell); float sc = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25); gl = max(gl, smoothstep(0.012, 0.004, abs(sc - 0.925) * ell.y)); gl = max(gl, smoothstep(0.008, 0.002, abs(sc - 0.955) * ell.y)); }
    }
    c = mix(c, vec3(0.86, 0.66, 0.3) * (0.85 + 0.3 * w3n(p * 60.0)), gl); em += vec3(0.5, 0.36, 0.1) * gl * grid_glow;
  } else if (mode == 38) {   // packed ochre dust: blown in streaks out from the centre (wingbeats), hairline cracks in patches, pebbles, three-toed tracks; plain under the cards
    custom = true;
    c = stone * (0.86 + 0.24 * w3fbm(p * 1.5));
    float rr = length(p), ang = atan(p.y, p.x);
    c *= 1.0 + (w3fbm(vec2(ang * 22.0, rr * 0.5)) - 0.5) * 0.4 * smoothstep(2.5, 4.6, rr);
    vec3 v = cvor(p / 0.42); float crack = smoothstep(0.0, 0.03, v.x);
    float pm = smoothstep(0.6, 0.72, w3fbm(p * 0.45 + 7.0)) * (is_plaza ? 0.3 : 1.0);
    c = mix(c, c * mix(0.5, 1.03, crack), pm); edge = mix(1.0, crack, pm);
    vec2 pc = floor(p / 0.1); vec2 pf = fract(p / 0.1) - 0.5;
    if (w3h(pc) > 0.88) { float d = length(pf - (vec2(w3h(pc + 3.1), w3h(pc + 5.7)) - 0.5) * 0.5); c = mix(c, vec3(0.62, 0.55, 0.48) * (0.7 + 0.5 * w3h(pc + 1.0)), smoothstep(0.17, 0.1, d)); c *= 1.0 - smoothstep(0.24, 0.17, length(pf - (vec2(w3h(pc + 3.1), w3h(pc + 5.7)) - 0.5) * 0.5 - vec2(0.05, -0.05))) * 0.15; }
    if (!is_plaza) {
      vec2 tc = floor(p / 0.36);
      if (w3h(tc + 11.0) > 0.78) {
        vec2 tf = (fract(p / 0.36) - 0.5) * 0.36; float ta = w3h(tc + 2.0) * 6.2832;
        vec2 q = vec2(cos(ta) * tf.x + sin(ta) * tf.y, -sin(ta) * tf.x + cos(ta) * tf.y);
        float tr = 0.0;
        for (int i = -1; i <= 1; i++) { vec2 d = vec2(sin(float(i) * 0.55), cos(float(i) * 0.55)); float t = clamp(dot(q, d), 0.0, 0.055); tr = max(tr, smoothstep(0.007, 0.003, length(q - d * t))); }
        tr = max(tr, smoothstep(0.007, 0.003, length(q - vec2(0.0, -clamp(-q.y, 0.0, 0.022)))));
        c *= 1.0 - tr * 0.4;
      }
    }
  } else if (mode == 39) {   // arena floor: big worn plates, sand drifted over them, hairline cracks, teal light (glow_col) breathing in some joints and cracks; plain under the cards
    custom = true;
    vec3 v = cvor(p / 0.72); cell = v.yz;
    edge = smoothstep(0.0, 0.045, v.x);
    c = stone * (0.72 + 0.3 * w3h(cell)) * (0.84 + 0.26 * w3fbm(p * 5.0 + cell)) * mix(0.42, 1.0, edge);
    float cr = smoothstep(0.012, 0.0, abs(w3fbm(p * 1.7 + cell * 1.3) - 0.5)) * step(0.35, w3h(cell + 4.0));
    c *= 1.0 - cr * 0.5;
    c = mix(c, c * 1.15, step(0.93, w3n(p * 60.0)) * 0.4);
    float sm = smoothstep(0.42, 0.72, w3fbm(p * 0.55 + 2.0)) + smoothstep(0.08, 0.0, v.x) * 0.35;
    sm = clamp(sm, 0.0, 1.0) * (is_plaza ? 0.35 : 1.0);
    c = mix(c, vec3(0.58, 0.45, 0.31) * (0.88 + 0.22 * w3n(p * 40.0)) * (0.9 + 0.2 * w3fbm(p * 3.0)), sm * 0.85);
    float outside = 0.0;
    { vec2 qe = abs(p / (ell.x > 0.0 ? ell : vec2(4.35, 3.15))); outside = step(1.12, pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25)); }
    c *= 1.0 - outside * 0.25;
    if (!is_plaza && outside < 0.5) {
      float ln = max(smoothstep(0.022, 0.0, v.x) * step(0.72, w3h(cell + 7.0)), cr * step(0.82, w3h(cell + 3.0)));
      ln *= 1.0 - smoothstep(0.35, 0.7, sm);
      float pulse = 0.55 + 0.45 * sin(TIME * 1.3 + w3h(cell) * 6.2832);
      c = mix(c, glow_col * 0.3, ln * 0.6);
      em += glow_col * ln * pulse * 0.9 * grid_glow;
    }
  } else if (mode == 40) {   // slickrock: pale sandstone swirled with cross-bedding, broken into big slabs, cracks, grit; quiet under the cards
    custom = true;
    vec3 v = cvor(p / 0.95 + (vec2(w3n(p * 3.0), w3n(p * 3.0 + 7.0)) - 0.5) * 0.08); cell = v.yz; edge = smoothstep(0.0, 0.02, v.x);
    float wv = w3fbm(p * 0.35 + 3.0) * 4.0;
    float bands = sin((p.x * 0.6 + p.y * 1.1) * 2.2 + wv * 2.5 + w3fbm(p * 1.2) * 3.0);
    c = mix(stone, stone * vec3(1.0, 0.74, 0.62), smoothstep(0.3, 0.9, bands) * 0.7);
    c = mix(c, stone * vec3(0.94, 0.84, 0.68), smoothstep(0.2, -0.6, bands) * 0.4);
    c *= (0.9 + 0.12 * w3h(cell)) * (0.9 + 0.15 * w3fbm(p * 6.0 + cell)) * mix(is_plaza ? 0.88 : 0.74, 1.0, edge);
    c *= 1.0 - smoothstep(0.012, 0.0, abs(w3fbm(p * 2.2 + cell) - 0.5)) * 0.35 * step(0.4, w3h(cell + 2.0));
    c = mix(c, c * 0.7, step(0.95, w3n(p * 55.0)) * 0.5);
  } else if (mode == 41) {   // acid-eaten flagstones: big slabs, pits, hairline cracks, violet acid (glow_col) in some joints and cracks with green scum on their lips, rain rings; quiet under the cards
    custom = true;
    vec3 v = cvor(p / 0.62); cell = v.yz;
    edge = smoothstep(0.0, 0.035, v.x);
    c = stone * (0.75 + 0.3 * w3h(cell)) * (0.85 + 0.25 * w3fbm(p * 5.0 + cell)) * mix(0.35, 1.0, edge);
    float cr = smoothstep(0.012, 0.0, abs(w3fbm(p * 1.9 + cell * 1.3) - 0.5)) * step(0.3, w3h(cell + 4.0));
    c *= 1.0 - cr * 0.5;
    vec2 g = p * 14.0; vec2 gi = floor(g), gf = fract(g) - 0.5;
    float pit = smoothstep(0.2, 0.12, length(gf - (vec2(w3h(gi), w3h(gi + 3.0)) - 0.5) * 0.4)) * step(0.55, w3h(gi + 1.0)) * smoothstep(0.5, 0.7, w3fbm(p * 1.1 + 3.0)) * (is_plaza ? 0.3 : 1.0);
    c *= 1.0 - pit * 0.6;
    if (!is_plaza) {
      float on = step(0.78, w3h(cell + 7.0)) * smoothstep(0.45, 0.6, w3fbm(p * 0.5 + 9.0));
      float ln = max(smoothstep(0.022, 0.0, v.x) * on, cr * step(0.85, w3h(cell + 3.0)));
      float lip = smoothstep(0.08, 0.025, v.x) * on * (1.0 - ln) * step(0.4, w3n(p * 9.0));
      float flow = 0.6 + 0.4 * sin(TIME * 2.0 + (p.x + p.y) * 6.0 + w3h(cell) * 6.2832);
      c = mix(c, vec3(0.42, 0.5, 0.12) * (0.8 + 0.4 * w3n(p * 50.0)), lip * 0.55);
      c = mix(c, glow_col * 0.25, ln * 0.7);
      em += glow_col * ln * flow * 0.6 * grid_glow;
    }
    vec2 rg = p * 4.0; vec2 ri = floor(rg); vec2 rf = fract(rg) - 0.5 - (vec2(w3h(ri + 5.0), w3h(ri + 6.0)) - 0.5) * 0.5;
    float ph = fract(TIME * 0.9 + w3h(ri + 8.0));
    c += vec3(0.5, 0.42, 0.7) * smoothstep(0.02, 0.0, abs(length(rf) - ph * 0.3)) * (1.0 - ph) * 0.3;
  } else if (mode == 42) {   // rune court: big square slabs of dark slate, red (vertical) and blue (horizontal) light in every other joint, diamonds where lit joints cross, a band of glyphs round the court (ell); slabs only under the cards
    custom = true;
    float S = 0.9; vec2 g = p / S + 0.5; cell = floor(g); vec2 f = fract(g);
    vec2 e2 = min(f, 1.0 - f) * S;
    edge = smoothstep(0.0, 0.018, min(e2.x, e2.y));
    c = stone * (0.8 + 0.25 * w3h(cell)) * (0.84 + 0.26 * w3fbm(p * 4.0 + cell)) * mix(0.4, 1.0, edge);
    c *= 1.0 - smoothstep(0.01, 0.0, abs(w3fbm(p * 2.0 + cell) - 0.5)) * 0.35 * step(0.5, w3h(cell + 3.0));
    c = mix(c, c * 1.2, step(0.94, w3n(p * 70.0)) * 0.3);
    if (!is_plaza) {
      vec2 u = (fract(p / S) - 0.5) * S; vec2 jn = floor(p / S);
      float lx = step(0.5, mod(jn.x, 2.0)), lz = step(0.5, mod(jn.y, 2.0));
      float vx = smoothstep(0.016, 0.0, abs(u.x)) * lx, hz = smoothstep(0.016, 0.0, abs(u.y)) * lz;
      float dm = smoothstep(0.012, 0.0, abs(abs(u.x) + abs(u.y) - 0.13)) * lx * lz;
      float run = 0.7 + 0.3 * sin(TIME * 1.6 - length(p) * 2.0);
      vec3 red = vec3(1.0, 0.25, 0.2), blue = glow_col;
      float band = 0.0, glyph = 0.0;
      if (ell.x > 0.0) {
        vec2 qe = abs(p / ell); float s0 = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25);
        band = smoothstep(0.006, 0.0, abs(s0 - 0.9)) + smoothstep(0.006, 0.0, abs(s0 - 0.965));
        float ang = atan(p.y, p.x); float ca = fract(ang / 6.2832 * 64.0) - 0.5;
        vec2 gq = vec2(ca * 0.42, (s0 - 0.9325) * 4.0);
        glyph = smoothstep(0.012, 0.0, abs(abs(gq.x) + abs(gq.y) * 0.8 - 0.06)) * step(abs(s0 - 0.9325), 0.03);
      }
      vec3 lc = red * vx + blue * (hz + dm) + blue * band + mix(red, blue, step(0.5, w3h(floor(vec2(atan(p.y, p.x) * 10.0, 0.0))))) * glyph;
      float a = clamp(vx + hz + dm + band + glyph, 0.0, 1.0);
      c = mix(c, lc * 0.3, a * 0.7);
      em += lc * run * 1.1 * grid_glow;
    }
  } else if (mode == 43) {   // vortex platform: worn grey-violet stone in big irregular slabs, moss in the cracks, a gold spiral groove (glow_col, faint) wound out from the centre; slabs only under the cards
    custom = true;
    vec3 v = cvor(p / 0.8); cell = v.yz; edge = smoothstep(0.0, 0.025, v.x);
    c = stone * (0.8 + 0.25 * w3h(cell)) * (0.82 + 0.28 * w3fbm(p * 4.0 + cell)) * mix(0.45, 1.0, edge);
    c *= 1.0 - smoothstep(0.01, 0.0, abs(w3fbm(p * 2.2 + cell) - 0.5)) * 0.3 * step(0.45, w3h(cell + 3.0));
    c = mix(c, vec3(0.3, 0.36, 0.16) * (0.7 + 0.5 * w3n(p * 40.0)), smoothstep(0.035, 0.0, v.x) * step(0.5, w3n(p * 6.0)) * 0.6);
    if (!is_plaza) {
      vec2 q = p * vec2(1.0, 1.35); float rr = length(q), aa = atan(q.y, q.x);
      float d = abs(fract((rr - aa / 6.2832 * 0.6) / 0.6) - 0.5) * 0.6;
      float gr = smoothstep(0.016, 0.005, d) * smoothstep(0.2, 0.6, rr);
      c = mix(c, vec3(0.62, 0.46, 0.2), gr * 0.8);
      em += glow_col * gr * 0.35 * grid_glow * (0.55 + 0.45 * sin(TIME * 1.8 - rr * 3.0));
    }
  } else if (mode == 44) {   // asteroid regolith: dark slate-blue rock dusted with grit that glints (glow_col), cracks, small craters with pale rims, violet lichen in patches; quiet under the cards
    custom = true;
    vec3 v = cvor(p / 1.1); cell = v.yz; edge = smoothstep(0.0, 0.03, v.x);
    c = stone * (0.78 + 0.3 * w3h(cell)) * (0.75 + 0.4 * w3fbm(p * 3.0 + cell)) * mix(0.4, 1.0, edge);
    c *= 0.86 + 0.2 * w3n(p * 60.0);
    c *= 1.0 - smoothstep(0.012, 0.0, abs(w3fbm(p * 2.0 + cell) - 0.5)) * 0.4 * step(0.45, w3h(cell + 3.0));
    vec2 g = p * 1.4; vec2 gi = floor(g); vec2 gf = fract(g) - 0.5 - (vec2(w3h(gi), w3h(gi + 3.0)) - 0.5) * 0.4;
    float cr = 0.12 + 0.2 * w3h(gi + 5.0), d = length(gf);
    float on = step(0.55, w3h(gi + 9.0)) * (is_plaza ? 0.0 : 1.0);
    c *= 1.0 - on * smoothstep(cr, cr * 0.4, d) * 0.4;
    c = mix(c, c * 1.25 + 0.015, on * smoothstep(0.03, 0.0, abs(d - cr)) * 0.35);
    vec2 sc = floor(p * 70.0); float sp = step(0.996, w3h(sc));
    em += glow_col * sp * (0.5 + 0.5 * sin(TIME * 3.0 + w3h(sc + 1.0) * 40.0)) * 0.35 * grid_glow;
    if (!is_plaza) c = mix(c, vec3(0.26, 0.2, 0.3) * (0.7 + 0.5 * w3n(p * 30.0)), smoothstep(0.66, 0.8, w3fbm(p * 1.3 + 4.0)) * 0.3);
  } else if (mode == 45) {   // marsh: wet moss and mud, tussock mottling, standing puddles with the grey sky in them and rain rings
    custom = true;
    float g1 = w3fbm(p * 1.2), g2 = w3n(p * 60.0), g3 = w3n(p * 210.0);
    float m = smoothstep(0.38, 0.62, w3fbm(p * 0.7 + 2.0));
    c = mix(vec3(0.22, 0.18, 0.12) * (0.75 + 0.45 * g2), stone * (0.7 + 0.5 * g1) * (0.82 + 0.3 * g2) * (0.9 + 0.2 * g3), m);
    c = mix(c, stone * vec3(1.35, 1.25, 0.7), smoothstep(0.62, 0.8, w3fbm(p * 0.5 + 9.0)) * 0.35);
    float pud = smoothstep(0.64, 0.67, w3fbm(p * 0.9 + 11.0) + (w3n(p * 12.0) - 0.5) * 0.04) * (is_plaza ? 0.0 : 1.0);
    vec2 rg = p * 5.0; vec2 ri = floor(rg); vec2 rf = fract(rg) - 0.5; float ph = fract(TIME * 0.9 + w3h(ri));
    float ring = smoothstep(0.04, 0.0, abs(length(rf) - ph * 0.4)) * (1.0 - ph) * step(0.6, w3h(ri + 2.0));
    c = mix(c, vec3(0.17, 0.2, 0.2) + ring * 0.12, pud * 0.85);
    edge = 1.0 - pud;
  } else if (mode == 36) {   // raked gravel: fine grit, rake grooves following the court's edge (straight where no ell), faint under the cards
    custom = true;
    float g = w3n(p * 140.0) * 0.6 + w3n(p * 55.0 + 3.0) * 0.4;
    c = stone * (0.76 + 0.34 * g) * (0.9 + 0.16 * w3fbm(p * 1.8));
    float t = p.y;
    if (ell.x > 0.0) { vec2 qe = abs(p / ell); t = pow(pow(qe.x, 4.0) + pow(qe.y, 4.0), 0.25) * ell.y; }
    float groove = 0.5 + 0.5 * sin(t * 6.2832 / 0.075 + (w3n(p * 2.5) - 0.5) * 0.8);
    float amt = is_plaza ? 0.3 : 1.0;
    c *= 1.0 - amt * 0.3 * smoothstep(0.55, 1.0, groove);
    c *= 1.0 + amt * 0.14 * smoothstep(0.45, 0.0, groove);
    c = mix(c, stone * 0.55, step(0.985, w3h(floor(p * 26.0))) * 0.7);
  } else if (mode == 2) {
    float g = 0.45; cell = floor(p / g); vec2 f = fract(p / g);
    vec2 e = min(f, 1.0 - f) * g;
    edge = smoothstep(0.0, 0.006, min(e.x, e.y));
  } else {
    vec2 q = p * vec2(1.0, 1.45); float r = length(q); float a = atan(q.y, q.x);
    float rh = 0.085; float ring = floor(r / rh); float circ = max(r, 0.08) * 6.2832; float n = max(floor(circ / 0.11), 6.0);
    float u = (a / 6.2832 + 0.5) * n + w3h(vec2(ring, 1.0)) * 3.0;
    cell = vec2(floor(u), ring); vec2 f = vec2(fract(u), fract(r / rh));
    vec2 e = min(f, 1.0 - f) * vec2(circ / n, rh);
    edge = smoothstep(0.0, 0.011, min(e.x, e.y));
  }
  if (!custom) c = stone * (0.74 + 0.45 * w3h(cell)) * mix(0.32, 1.0, edge);
  c *= 0.82 + 0.34 * w3fbm(p * 2.2);
  float wet = smoothstep(0.52 - wet_amt * 0.2, 0.66 - wet_amt * 0.2, w3fbm(p * 0.8 + 4.0));
  float rough = mix(mix(0.8, 0.45, edge), 0.04, wet);
  c *= 1.0 - wet * 0.4;
  if (mode == 3 || mode == 5 || mode == 6 || mode == 7 || mode == 8 || mode == 10) rough = 0.92;
  if (mode == 9) rough = mix(0.5, 0.25, edge);
  if (mode == 11) rough = mix(0.5, 0.14, edge);
  if (mode == 12) rough = mix(0.3, 0.05, edge);
  if (mode == 13) rough = 0.12;
  if (mode == 14) rough = 0.8;
  if (mode == 15) rough = 0.85;
  if (mode == 16 || mode == 19) rough = mix(0.5, 0.12, edge);
  if (mode == 17 || mode == 18 || mode == 20) rough = 0.85;
  if (mode == 21) rough = 0.04;
  if (mode >= 22 && mode <= 24) rough = 0.92;
  if (mode == 25) rough = 0.6;
  if (mode == 26 || mode == 27) rough = 0.9;
  if (mode == 28) rough = 0.35;
  if (mode == 29 || mode == 30) rough = 0.85;
  if (mode == 31 || mode == 34) rough = 0.94;
  if (mode == 35) rough = mix(0.5, 0.3, edge);
  if (mode == 32) rough = mix(0.75, 0.4, edge);
  if (mode == 33) rough = mix(0.6, 0.25, edge);
  if (mode == 36) rough = 0.95;
  if (mode == 40) rough = 0.9;
  if (mode == 41) rough = mix(0.34, 0.1, edge);
  if (mode == 42) rough = mix(0.5, 0.22, edge);
  if (mode == 43) rough = mix(0.8, 0.55, edge);
  if (mode == 44) rough = 0.85;
  if (mode == 45) rough = mix(0.06, 0.82, edge);
  if (mode == 38) rough = 0.96;
  if (mode == 37) rough = mix(0.4, 0.16, edge);
  if (is_plaza) {
    // the zones: polished dark slabs, a thin brass line round each
    for (int i = 0; i < 28; i++) {
      if (i >= zone_count) break;
      // brass line = the zone frame's own outline (DuelField.cs FrameShader: rbox 0.36 x 0.495, corners 0.05); the slab 0.012 past it
      float d = w3box(p - zones[i], vec2(0.31, 0.445)) - 0.05 - 0.012;
      if (d < 0.0) { c = stone * 0.42 * (0.9 + 0.2 * w3fbm(p * 6.0 + float(i))); rough = 0.18; }
      float line = smoothstep(0.006, 0.0, abs(d + 0.012));
      c = mix(c, vec3(0.62, 0.48, 0.24), line); rough = mix(rough, 0.3, line);
    }
    c *= mix(1.0, 0.7, smoothstep(-0.5, 0.0, od));   // shade under the rim
    if (mode == 2) { float ring = smoothstep(0.02, 0.0, abs(length(p * vec2(1.0, 1.3)) - 1.55) - 0.02); c = mix(c, vec3(0.8, 0.62, 0.15), ring * 0.55); }
  }
  if (ell.x > 0.0) c *= mix(1.0, 0.8, smoothstep(0.86, 1.0, se));
  ALBEDO = c; ROUGHNESS = rough; SPECULAR = 0.6; EMISSION = em;
}";
    static readonly string CStreetShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CStreetBody;

    /// Leaves: each clump lumpy (its surface pushed out by noise), speckled with single leaves, lighter on top and
    /// darker inside, each clump its own shade of green; `flowers` sprinkles pink and yellow blossoms.
    const string CLeafBody = @"
uniform vec3 leaf : source_color = vec3(0.3, 0.6, 0.25);
uniform float flowers = 0.0;
uniform float lump = 1.0;   // 0 for flat beds (grass): no pushing out, or a box shears apart
varying vec3 wpos;
varying vec3 tintv;
void vertex() {
  vec3 org = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
  vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float n = w3n(w.xz * 260.0 + w.y * 190.0) * 0.6 + w3n(w.xy * 90.0 + org.z * 50.0) * 0.4;
  VERTEX += NORMAL * (n - 0.45) * 0.32 * lump;
  wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float h = w3h(org.xz * 37.0);
  tintv = mix(vec3(1.0), h < 0.5 ? vec3(1.15, 1.1, 0.75) : vec3(0.8, 0.95, 1.05), abs(h - 0.5) * 1.2);
}
void fragment() {
  float sp = w3n(wpos.xz * 900.0 + wpos.y * 700.0);
  float sp2 = w3n(wpos.xy * 520.0 + 3.0);
  vec3 c = leaf * tintv * (0.6 + 0.55 * sp) * (0.85 + 0.3 * sp2);
  vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
  c *= 0.7 + 0.45 * clamp(wn.y, 0.0, 1.0);
  if (flowers > 1.5) {   // roses: red blooms, petals curling round a dark heart
    vec3 g = wpos * 20.0; vec3 cid = floor(g); vec3 f = fract(g) - 0.5;
    float rr = length(f);
    if (rr < 0.4 && w3h(cid.xz + cid.y * 7.0) < 0.75) c = vec3(0.72, 0.04, 0.08) * (0.55 + 0.5 * abs(sin(rr * 38.0 + atan(f.z, f.x) * 2.0))) * (0.7 + 0.5 * smoothstep(0.36, 0.0, rr));
  } else if (flowers > 0.5) {
    float b = step(0.8, w3n(wpos.xz * 1400.0 + wpos.y * 900.0));
    c = mix(c, w3h(floor(wpos.xz * 300.0)) < 0.5 ? vec3(0.95, 0.45, 0.65) : vec3(1.0, 0.85, 0.3), b);
  }
  ALBEDO = c; ROUGHNESS = 0.85; SPECULAR = 0.25;
  BACKLIGHT = leaf * 0.35;
}";
    static readonly string CLeafShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CLeafBody;

    /// A clock face: warm glowing glass, minute ticks, hour bars, two rings.
    const string CClockShader = @"shader_type spatial;
render_mode cull_back;
void fragment() {
  vec2 q = UV * 2.0 - 1.0; q.y = -q.y; float r = length(q);
  if (r > 1.0) discard;
  float a = atan(q.x, q.y);
  float tick = step(abs(fract(a / 6.2832 * 60.0 + 0.5) - 0.5), 0.09) * step(0.82, r) * step(r, 0.88);
  float hour = step(abs(fract(a / 6.2832 * 12.0 + 0.5) - 0.5), 0.05) * step(0.64, r) * step(r, 0.88);
  float rings = step(0.9, r) + step(abs(r - 0.6), 0.012) + step(r, 0.06);
  float ink = clamp(tick + hour + rings, 0.0, 1.0);
  vec3 glass = vec3(0.98, 0.86, 0.58) * (0.85 + 0.15 * (1.0 - r));
  ALBEDO = mix(glass * 0.4, vec3(0.06, 0.05, 0.04), ink);
  EMISSION = glass * 0.75 * (1.0 - ink);
  ROUGHNESS = 0.4;
}";

    // ---------------------------------------------------------------- houses

    /// One house on a lot: walls, sills and lintels, string courses, cornice, roof (0 gable, 1 hip, 2 mansard, 3 flat),
    /// chimneys, dormers; `blank` = bit per side (1 << side) that touches a neighbour (no windows there).
    void CHouse(CCity k, float x0, float z0, float x1, float z1, int floors, int style, int roof, bool ridgeX, Color wc, Color rc, int blank, bool shop, int front)
    {
        var r = k.R;
        float H = CGh + (floors - 1) * CFh;
        float seed = Rf(r, 0, 90), lit = Rf(r, 0.35f, 0.7f) * k.LitScale;
        float top = roof == 3 ? H + 0.07f : H;
        var W = k.Walls; W.Tint = wc;
        for (int s = 0; s < 4; s++)
        {
            var (a, b, n) = CSide(x0, z0, x1, z1, s);
            bool bl = (blank >> s & 1) != 0;
            float L = (b - a).Length();
            float bay = L / MathF.Max(1, MathF.Round(L / (style == 1 ? 0.21f : 0.19f)));
            bool sh = shop && s == front;
            W.Lay = new(bay, CFh); W.Info = new Color(seed + s * 11, style + (sh ? 10 : 0), lit, bl ? 0 : floors);
            CWall(W, a, b, 0, top, n);
            if (!bl && style < 5) CWindowsTrim(k, a, b, n, bay, floors, style, sh, seed + s * 11);
        }
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0;
        k.Trim.Add(CBox(new(cx, 0.03f, cz), new(w + 0.022f, 0.06f, d + 0.022f)));   // plinth
        for (int f = 1; f < floors; f++) k.Trim.Add(CBox(new(cx, CGh + (f - 1) * CFh, cz), new(w + 0.016f, 0.012f, d + 0.016f)));   // string courses
        if (roof != 3)
        {
            k.Trim.Add(CBox(new(cx, H - 0.014f, cz), new(w + 0.036f, 0.028f, d + 0.036f)));   // cornice
            k.Trim.Add(CBox(new(cx, H + 0.004f, cz), new(w + 0.056f, 0.012f, d + 0.056f)));
        }
        // roof, mapped from (along the ridge, up, across) to the world
        float Lr = ridgeX ? w : d, Sr = ridgeX ? d : w;
        Vector3 U = ridgeX ? Vector3.Right : Vector3.Back, Wd = ridgeX ? Vector3.Back : Vector3.Right;
        Vector3 P(float u, float y, float ww) => ridgeX ? new(x0 + u, y, z0 + ww) : new(x0 + ww, y, z0 + u);
        float pitch = style == 1 ? 1.7f : 0.95f;
        float ridgeTop = H;
        switch (roof)
        {
            case 0: ridgeTop = CGable(k, P, U, Wd, Lr, Sr, H, pitch, rc, wc, seed, style); break;
            case 1: ridgeTop = CHip(k, P, U, Wd, 0, 0, Lr, Sr, H, pitch * 0.9f, 0.025f, rc, seed, k.RoofKind); break;
            case 2:
            {
                const float mi = 0.07f, mh = 0.24f;
                var m = k.Roofs; m.Tint = rc; m.Info = new Color(seed, k.RoofKind, 0, 0);
                float sl = new Vector2(mi + 0.015f, mh).Length();
                // the steep lower slopes, all four sides
                m.Face(P(-0.015f, H, Sr + 0.015f), P(Lr + 0.015f, H, Sr + 0.015f), P(Lr - mi, H + mh, Sr - mi), P(mi, H + mh, Sr - mi), new(0, 0), new(Lr, 0), new(Lr, sl), new(0, sl), Wd + Vector3.Up * 0.3f);
                m.Face(P(Lr + 0.015f, H, -0.015f), P(-0.015f, H, -0.015f), P(mi, H + mh, mi), P(Lr - mi, H + mh, mi), new(0, 0), new(Lr, 0), new(Lr, sl), new(0, sl), -Wd + Vector3.Up * 0.3f);
                m.Face(P(-0.015f, H, -0.015f), P(-0.015f, H, Sr + 0.015f), P(mi, H + mh, Sr - mi), P(mi, H + mh, mi), new(0, 0), new(Sr, 0), new(Sr, sl), new(0, sl), -U + Vector3.Up * 0.3f);
                m.Face(P(Lr + 0.015f, H, Sr + 0.015f), P(Lr + 0.015f, H, -0.015f), P(Lr - mi, H + mh, mi), P(Lr - mi, H + mh, Sr - mi), new(0, 0), new(Sr, 0), new(Sr, sl), new(0, sl), U + Vector3.Up * 0.3f);
                ridgeTop = CHip(k, P, U, Wd, mi, mi, Lr - 2 * mi, Sr - 2 * mi, H + mh, 0.4f, 0.012f, rc, seed, k.RoofKind);
                k.Dark.Add(CBox(P(Lr / 2, H + mh, Sr / 2), U * (Lr - 2 * mi + 0.02f) + Vector3.Up * 0.012f + Wd * (Sr - 2 * mi + 0.02f)));   // the curb between the two pitches (lead)
                // dormers in the steep slope, front and back
                foreach (int sd in new[] { 1, -1 })
                {
                    int nd = (int)(Lr / 0.24f);
                    for (int i = 0; i < nd; i++)
                    {
                        if (r.NextDouble() < 0.2) continue;
                        float uc = (i + 0.5f) * Lr / nd;
                        float wf = sd > 0 ? Sr + 0.005f : -0.005f;
                        CDormer(k, P(uc, H + 0.035f, wf), Wd * sd, U, 0.085f, 0.13f, 0.12f, wc, rc, style, seed + i * 3 + sd);
                    }
                }
                break;
            }
            default:
            {
                var m = k.Roofs; m.Tint = rc * 0.8f; m.Info = new Color(seed, 2, 0, 0);
                m.Quad(new(x0, H, z1), new(x1, H, z1), new(x1, H, z0), new(x0, H, z0), new(0, 0), new(w, 0), new(w, d), new(0, d), Vector3.Up);
                // the parapet's inside and its coping
                W.Tint = wc; W.Info = new Color(seed, style, 0, 0);
                for (int s = 0; s < 4; s++) { var (a, b, n) = CSide(x0 + 0.015f, z0 + 0.015f, x1 - 0.015f, z1 - 0.015f, s); CWall(W, b, a, H, H + 0.07f, -n); }
                k.Trim.Add(CBox(new(cx, H + 0.077f, z1), new(w + 0.03f, 0.014f, 0.045f))); k.Trim.Add(CBox(new(cx, H + 0.077f, z0), new(w + 0.03f, 0.014f, 0.045f)));
                k.Trim.Add(CBox(new(x1, H + 0.077f, cz), new(0.045f, 0.014f, d + 0.03f))); k.Trim.Add(CBox(new(x0, H + 0.077f, cz), new(0.045f, 0.014f, d + 0.03f)));
                CRoofTop(k, x0, z0, x1, z1, H);
                break;
            }
        }
        if (style == 1 && roof != 3)   // gothic: pinnacles on the corners
            foreach (var (px, pz) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
            {
                k.Trim.Add(CBox(new(px, H + 0.04f, pz), new(0.05f, 0.08f, 0.05f)));
                k.Pin.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4).Scaled(new Vector3(0.05f, 0.2f, 0.05f)), new(px, H + 0.18f, pz)));
            }
        if (roof != 3)   // chimney stacks
        {
            int nc = 1 + (r.NextDouble() < 0.5 ? 1 : 0);
            for (int i = 0; i < nc; i++)
            {
                float uc = Rf(r, 0.12f, 0.88f) * Lr, wc2 = Sr / 2 + Rf(r, -0.06f, 0.06f);
                var c = P(uc, 0, wc2);
                float hw = 0.04f, hd = 0.03f, yt = ridgeTop + Rf(r, 0.06f, 0.14f);
                float ex = ridgeX ? hw : hd, ez = ridgeX ? hd : hw;
                CBlock(k.Walls, c.X - ex, c.Z - ez, c.X + ex, c.Z + ez, H - 0.05f, yt, Hx("#5e3f38"), seed + 40 + i, 3);
                k.Trim.Add(CBox(new(c.X, yt + 0.008f, c.Z), new(ex * 2 + 0.018f, 0.016f, ez * 2 + 0.018f)));
                int np = r.Next(1, 4);
                for (int p = 0; p < np; p++)
                {
                    float o = (p - (np - 1) / 2f) * 0.024f;
                    var pc = new Vector3(c.X + (ridgeX ? o : 0), yt + 0.034f, c.Z + (ridgeX ? 0 : o));
                    k.Pots.Add(CBox(pc, new(0.016f, 0.04f, 0.016f)));
                }
            }
        }
    }

    /// Sills under the windows, lintels over them (plain style), the awnings over a shopfront.
    void CWindowsTrim(CCity k, Vector3 a, Vector3 b, Vector3 n, float bay, int floors, int style, bool shop, float seed)
    {
        var t = (b - a).Normalized();
        float L = (b - a).Length();
        int nb = (int)MathF.Round(L / bay);
        Vector3 Sz(float along, float up, float outw) => (t * along).Abs() + Vector3.Up * up + (n * outw).Abs();
        float ww = MathF.Min(bay * 0.46f, 0.1f);
        for (int i = 0; i < nb; i++)
        {
            var p = a + t * ((i + 0.5f) * bay);
            for (int f = 0; f < floors; f++)
            {
                float y0, wh;
                if (f == 0)
                {
                    if (shop)
                    {
                        if (W3H(i, seed + 5) < 0.65f)   // a canvas awning over the shop window
                        {
                            float ang = 0.5f, dep = 0.085f;
                            var nv = (n * MathF.Cos(ang) - Vector3.Up * MathF.Sin(ang)).Normalized();
                            var yv = nv.Cross(t).Normalized();
                            var bas = new Basis(t * bay * 0.8f, yv * 0.005f, nv * dep);
                            k.Awn[(int)(W3H(i + 7, seed) * 2.99f)].Add(new Transform3D(bas, p + Vector3.Up * (CGh * 0.86f) + nv * (dep / 2)));
                        }
                        k.Dark.Add(CBox(p + Vector3.Up * (CGh * 0.9f) + n * 0.006f, Sz(bay * 0.9f, 0.05f, 0.012f)));   // the shop's fascia board
                        continue;
                    }
                    if (W3H(i, seed) < 0.28f)   // a door: a step at its foot
                    {
                        k.Trim.Add(CBox(p + Vector3.Up * 0.008f + n * 0.02f, Sz(0.11f, 0.016f, 0.04f)));
                        continue;
                    }
                    y0 = CGh * 0.25f; wh = CGh * 0.5f;
                }
                else { y0 = CGh + (f - 1) * CFh + CFh * 0.2f; wh = CFh * 0.58f; }
                k.Trim.Add(CBox(p + Vector3.Up * (y0 - 0.006f) + n * 0.011f, Sz(ww + 0.026f, 0.012f, 0.024f)));   // sill
                if (style == 0) k.Trim.Add(CBox(p + Vector3.Up * (y0 + wh + 0.017f) + n * 0.006f, Sz(ww + 0.03f, 0.016f, 0.014f)));   // lintel (gothic: the stone surround is the hood)
            }
        }
    }

    /// A gable roof (ridge along U): two slopes of slates with an overhang, masonry gable ends, a ridge of lead.
    float CGable(CCity k, Func<float, float, float, Vector3> P, Vector3 U, Vector3 Wd, float L, float S, float H, float pitch, Color rc, Color wc, float seed, int style)
    {
        const float o = 0.03f;
        float R = S / 2 * pitch, ye = H - o * pitch;
        var m = k.Roofs; m.Tint = rc; m.Info = new Color(seed, k.RoofKind, 0, 0);
        float sl = new Vector2(S / 2 + o, R + o * pitch).Length();
        m.Face(P(-o, ye, S + o), P(L + o, ye, S + o), P(L + o, H + R, S / 2), P(-o, H + R, S / 2), new(0, 0), new(L + 2 * o, 0), new(L + 2 * o, sl), new(0, sl), Wd + Vector3.Up);
        m.Face(P(L + o, ye, -o), P(-o, ye, -o), P(-o, H + R, S / 2), P(L + o, H + R, S / 2), new(0, 0), new(L + 2 * o, 0), new(L + 2 * o, sl), new(0, sl), -Wd + Vector3.Up);
        // the undersides of the overhang at the gable ends (verge boards)
        var w = k.Walls; w.Tint = wc; w.Info = new Color(seed + 3, style, 0, 0); w.Len = 0;
        w.TriF(P(0, H, 0), P(0, H, S), P(0, H + R, S / 2), new(0, H), new(S, H), new(S / 2, H + R), -U);
        w.TriF(P(L, H, S), P(L, H, 0), P(L, H + R, S / 2), new(0, H), new(S, H), new(S / 2, H + R), U);
        k.Dark.Add(CBox(P(L / 2, H + R + 0.004f, S / 2), (U * (L + 2 * o)).Abs() + Vector3.Up * 0.014f + (Wd * 0.026f).Abs()));
        // gothic: steep gables carry a finial at each end
        if (style == 1) foreach (float u in new[] { -0.005f, L + 0.005f }) k.Pin.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4).Scaled(new Vector3(0.03f, 0.12f, 0.03f)), P(u, H + R + 0.05f, S / 2)));
        // dormers on the front slope, sometimes the back too
        var r = k.R;
        if (S > 0.4f)
            foreach (int sd in new[] { 1, -1 })
            {
                if (r.NextDouble() < 0.35) continue;
                int nd = Math.Max(1, (int)(L / 0.32f));
                for (int i = 0; i < nd; i++)
                {
                    if (r.NextDouble() < 0.3) continue;
                    float uc = (i + 0.5f) * L / nd, back = 0.09f;
                    float wf = sd > 0 ? S - back : back;
                    CDormer(k, P(uc, H + back * pitch, wf), Wd * sd, U, 0.09f, 0.11f, 0.11f / pitch + 0.08f, wc, rc, style, seed + i * 5 + sd);
                }
            }
        return H + R;
    }

    /// A hip roof on the rectangle (u0, w0, L, S) at height H: two trapezoids and two end triangles of slates.
    float CHip(CCity k, Func<float, float, float, Vector3> P, Vector3 U, Vector3 Wd, float u0, float w0, float L, float S, float H, float pitch, float o, Color rc, float seed, int kind)
    {
        float R = S / 2 * pitch, ye = H - o * pitch;
        float h = MathF.Min(S / 2, L / 2);
        float r0 = u0 + h, r1 = u0 + L - h, y1 = H + h * pitch;
        var m = k.Roofs; m.Tint = rc; m.Info = new Color(seed, kind, 0, 0);
        float sl = new Vector2(S / 2 + o, R + o * pitch).Length();
        var e = new[] { P(u0 - o, ye, w0 - o), P(u0 + L + o, ye, w0 - o), P(u0 + L + o, ye, w0 + S + o), P(u0 - o, ye, w0 + S + o) };
        Vector3 A = P(r0, y1, w0 + S / 2), B = P(r1, y1, w0 + S / 2);
        m.Face(e[3], e[2], B, A, new(0, 0), new(L + 2 * o, 0), new(L / 2 + h, sl), new(L / 2 - h, sl), Wd + Vector3.Up);
        m.Face(e[1], e[0], A, B, new(0, 0), new(L + 2 * o, 0), new(L / 2 + h, sl), new(L / 2 - h, sl), -Wd + Vector3.Up);
        m.TriF(e[0], e[3], A, new(0, 0), new(S + 2 * o, 0), new(S / 2 + o, sl), -U + Vector3.Up);
        m.TriF(e[2], e[1], B, new(0, 0), new(S + 2 * o, 0), new(S / 2 + o, sl), U + Vector3.Up);
        if (r1 > r0) k.Dark.Add(CBox((A + B) / 2 + Vector3.Up * 0.004f, (U * (r1 - r0 + 0.02f)).Abs() + Vector3.Up * 0.012f + (Wd * 0.022f).Abs()));
        return y1;
    }

    /// A pyramid roof (spires): `sides` faces of slates from a square/octagon of half-size `hw` at y0 up to y1.
    void CSpire(CCity k, Vector3 c, float hw, float y0, float y1, int sides, Color rc, float seed, int kind)
    {
        var m = k.Roofs; m.Tint = rc; m.Info = new Color(seed, kind, 0, 0);
        var apex = new Vector3(c.X, y1, c.Z);
        float rad = sides == 4 ? hw * MathF.Sqrt(2) : hw / MathF.Cos(Mathf.Pi / sides);
        float off = sides == 4 ? Mathf.Pi / 4 : Mathf.Pi / sides;
        for (int i = 0; i < sides; i++)
        {
            float a0 = off + i * Mathf.Tau / sides, a1 = off + (i + 1) * Mathf.Tau / sides;
            var p0 = new Vector3(c.X + MathF.Cos(a0) * rad, y0, c.Z + MathF.Sin(a0) * rad);
            var p1 = new Vector3(c.X + MathF.Cos(a1) * rad, y0, c.Z + MathF.Sin(a1) * rad);
            float bw = (p1 - p0).Length(), sl = ((p0 + p1) / 2 - apex).Length();
            var mid = (p0 + p1) / 2 - new Vector3(c.X, y0, c.Z);
            m.TriF(p0, p1, apex, new(0, 0), new(bw, 0), new(bw / 2, sl), mid + Vector3.Up * 0.2f);
        }
    }

    /// A dormer: its windowed front at F (bottom centre) facing `n`, cheeks back into the roof, a little gable roof.
    void CDormer(CCity k, Vector3 F, Vector3 n, Vector3 side, float dw, float dh, float depth, Color wc, Color rc, int style, float seed)
    {
        var W = k.Walls; W.Tint = wc * 0.95f;
        Vector3 l = F - side * dw / 2, rr = F + side * dw / 2;
        W.Lay = new(dw, dh / 1.3f); W.Info = new Color(seed, style == 1 ? 1 : style == 8 ? 8 : 0, 0.55f * k.LitScale, 1);
        CWall(W, l, rr, F.Y, F.Y + dh, n, F.Y);
        W.Info = new Color(seed + 1, 0, 0, 0); W.Len = 0;
        var up = Vector3.Up * dh;
        W.Face(l, l - n * depth, l - n * depth + up, l + up, new(0, 0), new(depth, 0), new(depth, dh), new(0, dh), -side);
        W.Face(rr - n * depth, rr, rr + up, rr - n * depth + up, new(0, 0), new(depth, 0), new(depth, dh), new(0, dh), side);
        float rh = dw / 2 * (style == 1 ? 1.6f : 0.9f), ov = 0.012f;
        var ridgeF = F + up + Vector3.Up * rh + n * ov; var ridgeB = ridgeF - n * (depth + ov);
        var el = l - side * ov + up + n * ov; var er = rr + side * ov + up + n * ov;
        var m = k.Roofs; m.Tint = rc; m.Info = new Color(seed, k.RoofKind, 0, 0);
        float sl = new Vector2(dw / 2 + ov, rh).Length();
        m.Face(el, el - n * (depth + ov), ridgeB, ridgeF, new(0, 0), new(depth, 0), new(depth, sl), new(0, sl), -side + Vector3.Up);
        m.Face(er - n * (depth + ov), er, ridgeF, ridgeB, new(0, 0), new(depth, 0), new(depth, sl), new(0, sl), side + Vector3.Up);
        W.TriF(l + up, rr + up, F + up + Vector3.Up * rh, new(0, 0), new(dw, 0), new(dw / 2, rh), n);
        k.Trim.Add(CBox(F + n * 0.008f, (side * (dw * 0.6f)).Abs() + Vector3.Up * 0.01f + (n * 0.02f).Abs()));
    }

    /// A flat roof's clutter: a water tank on legs, glowing skylights, vents.
    void CRoofTop(CCity k, float x0, float z0, float x1, float z1, float H)
    {
        var r = k.R;
        float w = x1 - x0, d = z1 - z0;
        if (k.Future)   // a roof garden: a white planter and trees
        {
            k.Trim.Add(CBox(new((x0 + x1) / 2, H + 0.025f, (z0 + z1) / 2), new(w * 0.72f, 0.05f, d * 0.72f)));
            k.Grass.Add(CBox(new((x0 + x1) / 2, H + 0.051f, (z0 + z1) / 2), new(w * 0.66f, 0.004f, d * 0.66f)));
            for (int i = 0; i < 6; i++) CTree(k, new Vector3(Rf(r, x0 + w * 0.2f, x1 - w * 0.2f), H + 0.05f, Rf(r, z0 + d * 0.2f, z1 - d * 0.2f)), Rf(r, 0.6f, 0.9f));
            return;
        }
        if (r.NextDouble() < 0.4)
        {
            var c = new Vector3(Rf(r, x0 + 0.12f, x1 - 0.12f), H, Rf(r, z0 + 0.12f, z1 - 0.12f));
            foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) k.Dark.Add(CBox(c + new Vector3(lx * 0.045f, 0.035f, lz * 0.045f), new(0.008f, 0.07f, 0.008f)));
            k.Wood.Add(CBox(c + new Vector3(0, 0.13f, 0), new(0.12f, 0.12f, 0.12f)));
            k.DarkPin.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(0.13f, 0.06f, 0.13f)), c + new Vector3(0, 0.22f, 0)));
        }
        int ns = r.Next(0, 3);
        for (int i = 0; i < ns; i++)
        {
            var c = new Vector3(Rf(r, x0 + 0.1f, x1 - 0.1f), H + 0.012f, Rf(r, z0 + 0.1f, z1 - 0.1f));
            k.Dark.Add(CBox(c, new(0.12f, 0.022f, 0.09f)));
            k.Glow.Add(CBox(c + Vector3.Up * 0.008f, new(0.1f, 0.012f, 0.07f)));
        }
        for (int i = 0; i < 2; i++) k.Dark.Add(CBox(new(Rf(r, x0 + 0.06f, x1 - 0.06f), H + 0.025f, Rf(r, z0 + 0.06f, z1 - 0.06f)), new(0.04f, 0.05f, 0.04f)));
    }

    /// A building of the future: 2-3 tiers stepping back from the street, each step a terrace with a planter of
    /// shrubs and flowers behind a glass railing; coloured fins on the front, a white canopy over the entrance, solar
    /// panels or a roof garden on top.
    void CTerrace(CCity k, float x0, float z0, float x1, float z1, int floors, Color wc, int front, int blank)
    {
        var r = k.R;
        float seed = Rf(r, 0, 90);
        int tiers = floors >= 3 ? (r.NextDouble() < 0.5 ? 3 : 2) : 2;
        string[] acc = { "#f4c838", "#3ab0e0", "#e85a4a", "#6cc07a", "#f08a34" };
        var accent = Hx(acc[r.Next(acc.Length)]);
        var (fa, fb, fn) = CSide(x0, z0, x1, z1, front);
        var tdir = (fb - fa).Normalized();
        float y = 0;
        int left = floors;
        for (int t = 0; t < tiers; t++)
        {
            int nf = t == tiers - 1 ? left : Math.Max(1, floors / tiers);
            left -= nf;
            float th = nf * CFh;
            var W = k.Walls; W.Tint = t % 2 == 1 ? wc.Lerp(Colors.White, 0.5f) : wc;
            for (int s = 0; s < 4; s++)
            {
                var (a, b, n) = CSide(x0, z0, x1, z1, s);
                float L = (b - a).Length();
                W.Lay = new(L / MathF.Max(1, MathF.Round(L / 0.2f)), CFh);
                W.Info = new Color(seed + s * 11 + t * 3, 7, 0.15f, (blank >> s & 1) != 0 && t == 0 ? 0 : nf);
                CWall(W, a, b, y, y + th, n, y);
            }
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0;
            k.Trim.Add(CBox(new(cx, y + th, cz), new(w + 0.03f, 0.025f, d + 0.03f)));   // the white slab edge of each step
            // coloured fins up the front
            var (a2, b2, n2) = CSide(x0, z0, x1, z1, front);
            float Lf = (b2 - a2).Length();
            for (float u = 0.1f; u < Lf - 0.05f; u += 0.2f)
            {
                var c = a2 + tdir * u + n2 * 0.02f + Vector3.Up * (y + th / 2);
                k.Fin.Add((new Transform3D(Basis.Identity.Scaled((tdir * 0.012f).Abs() + Vector3.Up * (th - 0.02f) + (n2 * 0.04f).Abs()), c), accent));
            }
            if (t == 0)   // a white canopy over the entrance
                k.Trim.Add(CBox(a2 + tdir * (Lf / 2) + n2 * 0.06f + Vector3.Up * (CFh * 0.82f), (tdir * (Lf * 0.5f)).Abs() + Vector3.Up * 0.012f + (n2 * 0.12f).Abs()));
            y += th;
            if (t < tiers - 1)
            {
                // step back from the street: the strip left is a terrace (planter, shrubs, a glass railing)
                const float step = 0.13f;
                var edgeMid = a2 + tdir * (Lf / 2) + Vector3.Up * y;
                k.Trim.Add(CBox(edgeMid - n2 * 0.03f + Vector3.Up * 0.02f, (tdir * (Lf - 0.04f)).Abs() + Vector3.Up * 0.04f + (n2 * 0.04f).Abs()));
                for (float u = 0.05f; u < Lf - 0.03f; u += 0.045f)
                {
                    var at = a2 + tdir * u - n2 * 0.03f + Vector3.Up * (y + 0.05f);
                    if (W3H(u * 31, seed) < 0.25f) k.Flower.Add(CBox(at, Vector3.One * 0.03f)); else (W3H(u * 17, seed) < 0.5f ? k.Leaf : k.Leaf2).Add(CBox(at, new Vector3(0.036f, 0.028f, 0.036f)));
                }
                k.Rail.Add(CBox(edgeMid + n2 * 0.005f + Vector3.Up * 0.035f, (tdir * (Lf - 0.02f)).Abs() + Vector3.Up * 0.07f + (n2 * 0.004f).Abs()));
                switch (front) { case 0: z1 -= step; break; case 1: z0 += step; break; case 2: x1 -= step; break; default: x0 += step; break; }
                (fa, fb, fn) = CSide(x0, z0, x1, z1, front);
            }
        }
        // the roof: solar panels in rows, or a garden
        float rw = x1 - x0, rd = z1 - z0;
        k.Trim.Add(CBox(new((x0 + x1) / 2, y + 0.01f, (z0 + z1) / 2), new(rw, 0.02f, rd)));
        if (r.NextDouble() < 0.35)
        {
            for (float px = x0 + 0.08f; px < x1 - 0.06f; px += 0.11f)
                for (float pz = z0 + 0.08f; pz < z1 - 0.06f; pz += 0.09f)
                    k.Solar.Add(new Transform3D(new Basis(Vector3.Right, -0.35f).Scaled(new Vector3(0.09f, 0.006f, 0.065f)), new(px, y + 0.05f, pz)));
        }
        else
        {
            k.Grass.Add(CBox(new((x0 + x1) / 2, y + 0.022f, (z0 + z1) / 2), new(rw * 0.8f, 0.004f, rd * 0.8f)));
            for (int i = 0; i < 9; i++) CTree(k, new Vector3(Rf(r, x0 + rw * 0.15f, x1 - rw * 0.2f), y + 0.02f, Rf(r, z0 + rd * 0.15f, z1 - rd * 0.15f)), Rf(r, 0.6f, 0.85f), r.Next(0, 3));
        }
    }

    /// A row of terraced houses on lots along a street. alongX: lots split along x, depth b0..b1 in z; `front` = the
    /// street side (0 south, 1 north, 2 east, 3 west). `maxTop` keeps the near rows low (they must not hide the table).
    void CRow(CCity k, float a0, float a1, float b0, float b1, bool alongX, int front, int fmin, int fmax, float gothic, float maxTop = 99)
    {
        var r = k.R;
        var lots = new List<(float, float)>();
        for (float a = a0; a1 - a > 0.3f;)
        {
            float w = Rf(r, 0.48f, 0.9f);
            if (a1 - (a + w) < 0.4f) w = a1 - a;
            lots.Add((a, a + w)); a += w;
        }
        string[] walls = k.WallPal, roofs = k.RoofPal;
        for (int i = 0; i < lots.Count; i++)
        {
            var (u0, u1) = lots[i];
            float j = Rf(r, 0, 0.16f);
            float bb0 = b0, bb1 = b1;
            if (front == 0 || front == 2) bb0 += j; else bb1 -= j;   // the back of the lot varies, the street front is straight
            float x0 = alongX ? u0 : bb0, x1 = alongX ? u1 : bb1, z0 = alongX ? bb0 : u0, z1 = alongX ? bb1 : u1;
            int blank = 0;
            if (alongX) { if (i > 0) blank |= 8; if (i < lots.Count - 1) blank |= 4; }
            else { if (i > 0) blank |= 2; if (i < lots.Count - 1) blank |= 1; }
            int style = k.Toon ? 8 : r.NextDouble() < gothic ? 1 : r.NextDouble() < k.Brick ? 3 : r.NextDouble() < k.Modern ? (k.Future ? 7 : 5) : 0;
            double rr = r.NextDouble();
            var mx = k.RoofMix;
            int roof = style == 1 ? (rr < 0.7 ? 0 : 1) : style >= 5 && style < 8 ? 3 : rr < mx[0] ? 0 : rr < mx[0] + mx[1] ? 2 : rr < mx[0] + mx[1] + mx[2] ? 1 : 3;
            bool ridgeX = alongX;
            if (style == 1 && r.NextDouble() < 0.35) ridgeX = !alongX;   // a gable end to the street
            int floors = r.Next(fmin, fmax + 1);
            float span = ridgeX ? z1 - z0 : x1 - x0;
            float rise = roof switch { 0 => span / 2 * (style == 1 ? 1.7f : 0.95f), 1 => span / 2 * 0.85f, 2 => 0.24f + span / 2 * 0.4f, _ => 0.1f };
            while (floors > 2 && CG + CGh + (floors - 1) * CFh + rise > maxTop) floors--;
            var wc = Hx(walls[r.Next(walls.Length)]); if (style == 1) wc = wc.Darkened(0.12f);
            if (k.Future) CTerrace(k, x0, z0, x1, z1, floors + 1, wc, front, blank);
            else CHouse(k, x0, z0, x1, z1, floors, style, roof, ridgeX, wc, Hx(roofs[r.Next(roofs.Length)]), blank, r.NextDouble() < 0.55, front);
        }
    }

    /// The clock tower: a buttressed shaft with lancet windows, the clock stage with four faces (hands turning),
    /// a pinnacled cornice, an open belfry, and a fish-scale spire with its finial.
    void CClockTower(CCity k, Node3D grp, float x, float z, float S = 1f, bool clock = true)
    {
        float h = 0.44f * S, fh = CFh * S;
        var stone = Hx("#4c4c60"); var roofc = Hx("#2c3346");
        var W = k.Walls; W.Tint = stone;
        float y1 = fh * 1.3f + 2 * fh;
        for (int s = 0; s < 4; s++)
        {
            var (a, b, n) = CSide(x - h, z - h, x + h, z + h, s);
            W.Lay = new(0.22f * S, fh); W.Info = new Color(300 + s * 11 + x, 1, 0.5f, 3);
            CWall(W, a, b, 0, y1, n);
        }
        foreach (var (cx, cz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })   // corner buttresses, stepped
        {
            k.Trim.Add(CBox(new(x + cx * h, 0.4f * S, z + cz * h), new Vector3(0.1f, 0.8f, 0.1f) * S));
            k.Trim.Add(CBox(new(x + cx * h, 1.05f * S, z + cz * h), new Vector3(0.075f, 0.5f, 0.075f) * S));
        }
        k.Trim.Add(CBox(new(x, y1, z), new(2 * h + 0.04f * S, 0.03f * S, 2 * h + 0.04f * S)));
        float c0 = y1, c1 = y1 + 0.55f * S, hc = h - 0.03f * S;
        CBlock(k.Walls, x - hc, z - hc, x + hc, z + hc, c0, c1, stone, 320 + x, 1, c0, clock ? 0 : 1, 0.6f, 0.2f * S);
        // the faces and their hands
        var face = Shade(CClockShader);
        var handM = W3M(Hx("#15131a"), 0.5f, 0.6f);
        var ringM = W3M(Hx("#8a7a58"), 0.4f, 0.7f);
        float fy = (c0 + c1) / 2;
        foreach (var (n, rot) in new[] { (Vector3.Back, 0f), (Vector3.Right, 90f), (Vector3.Forward, 180f), (Vector3.Left, 270f) })
        {
            if (!clock) break;
            var at = new Vector3(x, fy, z) + n * (hc + 0.004f);
            W3Prop(grp, new QuadMesh { Size = new Vector2(0.42f, 0.42f) * S }, face, at, new Vector3(0, rot, 0), null, false);
            W3Prop(grp, new TorusMesh { InnerRadius = 0.2f * S, OuterRadius = 0.225f * S, Rings = 32, RingSegments = 8 }, ringM, at, new Vector3(90, rot, 0));
            var piv = new Node3D { Position = at + n * 0.006f, RotationDegrees = new Vector3(0, rot, 0) };
            grp.AddChild(piv);
            foreach (var (len, wd, secs) in new[] { (0.11f * S, 0.014f * S, 60f), (0.165f * S, 0.009f * S, 8f) })
            {
                var hp = new Node3D(); piv.AddChild(hp);
                W3Prop(hp, new BoxMesh { Size = new Vector3(wd, len, 0.006f) }, handM, new Vector3(0, len / 2 - 0.02f * S, 0), null, null, false);
                hp.Rotation = new Vector3(0, 0, -(float)(new Random((int)(secs * 7 + x * 10)).NextDouble() * Mathf.Tau));
                Twn(hp).SetLoops().TweenProperty(hp, "rotation:z", -Mathf.Tau, secs).AsRelative();
            }
            k.Lights.Add(new Vector3(x, fy, z) + n * (hc + 0.25f * S));
        }
        k.Trim.Add(CBox(new(x, c1 - 0.015f * S, z), new(2 * hc + 0.05f * S, 0.03f * S, 2 * hc + 0.05f * S)));
        k.Trim.Add(CBox(new(x, c1 + 0.008f * S, z), new(2 * hc + 0.08f * S, 0.016f * S, 2 * hc + 0.08f * S)));
        foreach (var (cx, cz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            k.Trim.Add(CBox(new(x + cx * hc, c1 + 0.07f * S, z + cz * hc), new Vector3(0.07f, 0.14f, 0.07f) * S));
            k.Pin.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4).Scaled(new Vector3(0.07f, 0.34f, 0.07f) * S), new(x + cx * hc, c1 + 0.31f * S, z + cz * hc)));
        }
        // belfry: open lancets (lit from inside)
        float b0 = c1, b1 = c1 + 0.42f * S, hb = 0.3f * S;
        for (int s = 0; s < 4; s++)
        {
            var (a, b, n) = CSide(x - hb, z - hb, x + hb, z + hb, s);
            W.Tint = stone; W.Lay = new(0.3f * S, 0.42f * S / 1.3f); W.Info = new Color(340 + s * 11 + x, 1, 1f, 1);
            CWall(W, a, b, b0, b1, n, b0);
        }
        k.Trim.Add(CBox(new(x, b1, z), new(2 * hb + 0.05f * S, 0.025f * S, 2 * hb + 0.05f * S)));
        CSpire(k, new Vector3(x, 0, z), hb + 0.02f * S, b1 + 0.01f * S, b1 + 1.35f * S, 8, roofc, 360 + x, 1);
        k.DarkPin.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(0.025f, 0.22f, 0.025f) * S), new(x, b1 + 1.45f * S, z)));
    }

    /// A street lamp: iron post with a base, a lantern that glows, a little roof on it.
    static void CLamp(CCity k, Vector3 p, float hgt = 0.44f)
    {
        k.Posts.Add(CBox(p + Vector3.Up * (hgt / 2), new(0.012f, hgt, 0.012f)));
        k.Dark.Add(CBox(p + Vector3.Up * 0.02f, new(0.03f, 0.04f, 0.03f)));
        k.Glow.Add(CBox(p + Vector3.Up * (hgt + 0.03f), new(0.032f, 0.05f, 0.032f)));
        k.DarkPin.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4).Scaled(new Vector3(0.05f, 0.03f, 0.05f)), p + Vector3.Up * (hgt + 0.07f)));
        k.Lights.Add(p + Vector3.Up * (hgt + 0.03f));
    }

    // ---------------------------------------------------------------- the town

    /// The raised square the table stands on (its walls in `style`, windows when `floors` > 0), steps down at your side.
    void CSquare(CCity k, Color tint, int style, bool steps = true, float floors = 0, float lit = 0, float fh = CFh)
    {
        float top = CPTop - CG;
        CBlock(k.Walls, -CPX, -CPZ, CPX, CPZ, 0, top, tint, 500, style, 0, floors, lit, style >= 5 ? 0.085f : 0.2f, fh);
        k.Trim.Add(CBox(new(0, top - 0.02f, 0), new(2 * CPX + 0.06f, 0.04f, 2 * CPZ + 0.06f)));
        if (steps)
            for (int i = 0; i < 6; i++)
            {
                float sh = top * (i + 1) / 7f;
                k.Trim.Add(CBox(new(0, sh / 2, CPZ + 0.36f - i * 0.06f), new(1.5f - i * 0.04f, sh, 0.06f)));
            }
    }

    /// The street round it all, the square's top round the table, and the square inside the table (the card zones
    /// on polished slabs). plazaMode 1 = rings of setts, 2 = concrete with a helipad ring.
    void CGrounds(string street, string top, string plaza, float wet, int plazaMode = 1, int streetMode = 0, int topMode = -1, float grid = 0)
    {
        Ground(new PlaneMesh { Size = new Vector2(44, 34) }, new Vector3(0, CG, -3), ("mode", streetMode), ("stone", Hx(street)), ("wet_amt", wet), ("grid_glow", grid));
        Ground(new PlaneMesh { Size = new Vector2(2 * CPX, 2 * CPZ) }, new Vector3(0, CPTop + 0.001f, 0), ("mode", topMode < 0 ? streetMode : topMode), ("stone", Hx(top)), ("wet_amt", wet));
        var zones = new List<Vector2>();
        foreach (int sd in new[] { 0, 1 })
        {
            for (int i = 0; i < 5; i++) foreach (var l in new[] { Loc.Monster, Loc.Spell }) { var z = ZonePos(l, i, sd); zones.Add(new Vector2(z.X, z.Z)); }
            foreach (var l in new[] { Loc.Field, Loc.Grave, Loc.Deck, Loc.Extra }) { var z = ZonePos(l, 0, sd); zones.Add(new Vector2(z.X, z.Z)); }
        }
        Ground(new PlaneMesh { Size = new Vector2(OpenHX * 2 + 0.1f, OpenHZ * 2 + 0.1f) }, new Vector3(0, CZoneY, 0), ("mode", plazaMode), ("is_plaza", true), ("grid_glow", plazaMode == 5 ? grid : 0f), ("stone", Hx(plaza)), ("wet_amt", wet), ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR), ("zones", zones.ToArray()), ("zone_count", zones.Count));
    }

    /// Rows of houses round the square, a ring street between, lamps. Landmarks go where the camera sees them stand
    /// tall: `left` (your left, near the far side), `right` (half-way down the right side, clear of the rival's panel),
    /// `back` (behind the table: only its top shows). A null landmark = houses there. `second` = the rows behind.
    void CRing(CCity k, Action<float, float>? left, Action<float, float>? right, Action<float, float>? back, int fmin = 3, int fmax = 5, bool second = true, bool lamps = true)
    {
        const float st = 0.6f, near = 1.0f;
        float sx = CPX + st, sz0 = -(CPZ + st), sz1 = CPZ + st, g = k.Gothic;
        CRow(k, -8.6f, -sx, sz0 - 1.05f, sz0, true, 0, fmin + 1, fmax, g);
        if (back != null) { CRow(k, -sx + 0.62f, -0.6f, sz0 - 1.05f, sz0, true, 0, fmin + 1, fmax, g); CRow(k, 0.6f, sx - 0.62f, sz0 - 1.05f, sz0, true, 0, fmin + 1, fmax, g); back(0, sz0 - 0.5f); }
        else CRow(k, -sx + 0.62f, sx - 0.62f, sz0 - 1.05f, sz0, true, 0, fmin + 1, fmax, g);
        CRow(k, sx, 8.6f, sz0 - 1.05f, sz0, true, 0, fmin + 1, fmax, g);
        if (second) CRow(k, -8.6f, 8.6f, sz0 - 2.4f, sz0 - 1.35f, true, 0, fmin + 1, fmax + 1, g * 0.66f);
        foreach (int sd in new[] { -1, 1 })
        {
            float xa = sd > 0 ? sx : -sx - 1.1f, xb = sd > 0 ? sx + 1.1f : -sx;
            int fr = sd > 0 ? 3 : 2;
            if (sd < 0 && left != null) { CRow(k, sz0 + 0.62f, -1.62f, xa, xb, false, fr, fmin, fmax, g * 0.6f); left(-sx - 0.68f, -0.9f); CRow(k, 0.2f, sz1 - 0.62f, xa, xb, false, fr, fmin, fmax, g * 0.6f); }
            else if (sd > 0 && right != null) { CRow(k, sz0 + 0.62f, -0.2f, xa, xb, false, fr, fmin, fmax, g * 0.6f); CRow(k, 0.2f, 1.08f, xa, xb, false, fr, fmin, fmax, g * 0.6f); right(sx + 0.52f, 1.6f); CRow(k, 2.12f, sz1 - 0.62f, xa, xb, false, fr, fmin, fmax, g * 0.6f); }
            else { CRow(k, sz0 + 0.62f, -0.2f, xa, xb, false, fr, fmin, fmax, g * 0.6f); CRow(k, 0.2f, sz1 - 0.62f, xa, xb, false, fr, fmin, fmax, g * 0.6f); }
            float xc = sd > 0 ? sx + 1.4f : -sx - 2.7f, xd = sd > 0 ? sx + 2.7f : -sx - 1.4f;
            if (second) CRow(k, sz0, sz1, xc, xd, false, fr, fmin, fmax, g * 0.5f);
        }
        CRow(k, -8.6f, -sx, sz1, sz1 + 1.05f, true, 1, fmin, fmax - 1, g * 0.5f, near);
        CRow(k, -sx + 0.62f, -0.4f, sz1, sz1 + 1.05f, true, 1, fmin, fmax - 1, g * 0.5f, near);
        CRow(k, 0.4f, sx - 0.62f, sz1, sz1 + 1.05f, true, 1, fmin, fmax - 1, g * 0.5f, near);
        CRow(k, sx, 8.6f, sz1, sz1 + 1.05f, true, 1, fmin, fmax - 1, g * 0.5f, near);
        if (second) CRow(k, -8.6f, 8.6f, sz1 + 1.35f, sz1 + 2.4f, true, 1, fmin, fmax - 1, g * 0.33f, near + 0.4f);
        if (!lamps) return;
        float top = CPTop - CG;
        for (float x = -CPX + 0.1f; x <= CPX; x += (2 * CPX - 0.2f) / 6)
            foreach (float z in new[] { -CPZ + 0.06f, CPZ - 0.06f })
                if (!(z > 0 && MathF.Abs(x) < 0.8f)) CLamp(k, new Vector3(x, top, z), 0.36f);
        foreach (float x in new[] { -CPX + 0.06f, CPX - 0.06f }) CLamp(k, new Vector3(x, top, 0), 0.36f);
        for (float x = -7.6f; x < 7.7f; x += 1.3f) { CLamp(k, new Vector3(x, 0, sz0 + 0.1f)); CLamp(k, new Vector3(x + 0.6f, 0, sz1 - 0.1f)); }
        for (float z = -2.4f; z < 2.5f; z += 1.2f) { CLamp(k, new Vector3(sx - 0.1f, 0, z)); CLamp(k, new Vector3(-sx + 0.1f, 0, z)); }
    }

    /// Clock Tower Prison: a gothic old town at night; clock towers on three sides of the square, the grand one on
    /// your left (picked 2026-11-27).
    void CClockTown(Random r)
    {
        CG = -1.2f;
        var k = new CCity { R = r, Gothic = 0.6f };
        var grp = W3Group(new Vector3(0, CG, 0));
        CSquare(k, Hx("#4a4b58"), 4);
        CRing(k, (x, z) => CClockTower(k, grp, x, z, 1.5f), (x, z) => CClockTower(k, grp, x, z, 1.1f), (x, z) => CClockTower(k, grp, x, z));
        CCommit(k, grp, Hx("#ffb860"));
        CGrounds("#4a4c58", "#555765", "#5c5e6c", 0);
    }

    /// Dark City: an old city of brownstone and brick under rain, the square's setts shining wet, a church spire on
    /// your left.
    void CDarkCity(Random r)
    {
        CG = -1.2f;
        var k = new CCity
        {
            R = r, Gothic = 0.12f, Brick = 0.3f, RoofMix = new[] { 0.2f, 0.45f, 0.1f, 0.25f },
            WallPal = new[] { "#7a6652", "#6e5a48", "#84705a", "#5e4c40", "#8a7a66", "#6a5444", "#75624f" },
            RoofPal = new[] { "#2e2a2a", "#3a3434", "#33302e", "#2a2c30", "#3a3230" },
        };
        var grp = W3Group(new Vector3(0, CG, 0));
        CSquare(k, Hx("#5a4e44"), 4);
        CRing(k, (x, z) => CClockTower(k, grp, x, z, 1.35f, false), null, null);
        CCommit(k, grp, Hx("#ffc070"));
        CGrounds("#4a4642", "#57524c", "#5e5852", 1f);
        W3Particles(1, new Color(0.72f, 0.78f, 0.95f, 0.4f), 2200, 0.75f, 5.5f, 0.011f, CG, 2.6f, 16f, null, new Vector2(0, -0.8f), new Vector2(8.5f, 6f));
        w3Fx[^1].VisibilityAabb = new Aabb(new Vector3(-10, -5, -8), new Vector3(20, 10, 16));
    }

    /// Skyscraper: the table on the roof of a tower in a night city of skyscrapers (art deco stone and glass), red
    /// beacons, searchlights sweeping, the streets far below.
    void CSkyscraper(Random r)
    {
        CG = -6f;
        var k = new CCity { R = r };
        var grp = W3Group(new Vector3(0, CG, 0));
        float top = CPTop - CG;
        CSquare(k, Hx("#6a6660"), 5, false, top / 0.16f + 1, 0.45f, 0.16f);
        // the roof round the table: a parapet, air-conditioning plant at the corners, red beacons on masts
        k.Trim.Add(CBox(new(0, top + 0.04f, CPZ), new(2 * CPX + 0.04f, 0.08f, 0.04f))); k.Trim.Add(CBox(new(0, top + 0.04f, -CPZ), new(2 * CPX + 0.04f, 0.08f, 0.04f)));
        k.Trim.Add(CBox(new(CPX, top + 0.04f, 0), new(0.04f, 0.08f, 2 * CPZ))); k.Trim.Add(CBox(new(-CPX, top + 0.04f, 0), new(0.04f, 0.08f, 2 * CPZ)));
        foreach (var (cx, cz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var c = new Vector3(cx * (CPX - 0.2f), top, cz * (CPZ - 0.18f));
            k.Trim.Add(CBox(c + new Vector3(0, 0.05f, 0), new(0.26f, 0.1f, 0.2f)));
            foreach (int f in new[] { -1, 1 }) k.Dark.Add(CBox(c + new Vector3(f * 0.06f, 0.102f, 0), new(0.09f, 0.006f, 0.09f)));
            k.Posts.Add(CBox(c + new Vector3(cx * 0.12f, 0.2f, cz * 0.1f), new(0.01f, 0.4f, 0.01f)));
            k.Red.Add(CBox(c + new Vector3(cx * 0.12f, 0.41f, cz * 0.1f), new(0.025f, 0.025f, 0.025f)));
            k.Lights.Add(c + new Vector3(-cx * 0.4f, 0.5f, -cz * 0.3f));
        }
        // the searchlights' towers: slim ones in the gap beside the table's tower, roofs just under the table's level
        var spots = new[] { (-4.72f, -1.6f, 0f), (4.72f, -2.0f, 1.7f), (-4.72f, 1.6f, 3.1f), (4.72f, 1.2f, 4.4f) };
        var lampTops = new List<Vector3>();
        foreach (var (x, z, _) in spots)
        {
            float H = Rf(r, -0.22f, -0.05f) - CG;
            CSky(k, x - 0.3f, z - 0.3f, x + 0.3f, z + 0.3f, H, 5, Hx("#6e6a66"));
            lampTops.Add(new Vector3(x, H, z));
        }
        // the towers round it, on a grid of blocks with streets between
        string[] stone = { "#8a8478", "#6e6a66", "#7a7064", "#5c5f68", "#857a6a" }, glass = { "#3a5a7a", "#2e4a66", "#4a6a80", "#3a4a5e" };
        for (float gx = -9.6f; gx < 9.7f; gx += 1.5f)
            for (float gz = -10.5f; gz < 7.2f; gz += 1.5f)
            {
                float w = Rf(r, 1.0f, 1.2f), d = Rf(r, 1.0f, 1.2f), x = gx + Rf(r, -0.06f, 0.06f), z = gz + Rf(r, -0.06f, 0.06f);
                if (MathF.Abs(x) < CPX + 0.7f + w / 2 && MathF.Abs(z) < CPZ + 0.7f + d / 2) continue;
                float yt;
                if (z - d / 2 > CPZ) yt = MathF.Min(Rf(r, -2.6f, 1.4f), 2.62f * (z - d / 2 - 2.45f) - 0.6f);   // your side: never over the table
                else if (z + d / 2 < -CPZ) yt = Rf(r, -1.5f, 3.0f);
                else yt = Rf(r, -2.2f, 2.6f);
                if (yt - CG < 1.2f) yt = CG + 1.2f;
                bool gl = r.NextDouble() < 0.3;
                CSky(k, x - w / 2, z - d / 2, x + w / 2, z + d / 2, yt - CG, gl ? 6 : 5, Hx(gl ? glass[r.Next(glass.Length)] : stone[r.Next(stone.Length)]));
            }
        var beams = new List<(Vector3, float)>();
        // each searchlight stands on its tower's roof, on a plinth
        for (int i = 0; i < spots.Length; i++)
        {
            var c = lampTops[i];
            k.Dark.Add(CBox(c + new Vector3(0, 0.04f, 0), new(0.22f, 0.04f, 0.22f)));
            beams.Add((c + new Vector3(0, CG + 0.15f, 0), spots[i].Item3));
        }
        CCommit(k, grp, Hx("#ffe0b0"));
        CGrounds("#141519", "#55565c", "#62646a", 0.3f, 2);
        foreach (var (at, ph) in beams) CBeam(at, ph);

    }

    /// Skyscraper 2 - Hero City: a bright future city by day: white squares, round towers in yellow, orange, pink and
    /// blue glass, glass domes, glass tubes between the towers, terraces of trees; the Hero tower on your left.
    void CHeroCity(Random r)
    {
        CG = -1.2f;
        var k = new CCity
        {
            R = r, Future = true, Modern = 1f, LitScale = 0.2f, Gothic = 0, RoofMix = new[] { 0f, 0f, 0f, 1f },
            WallPal = new[] { "#eef0f0", "#e6eaee", "#f3e8cc", "#dfeaf3", "#f4d870", "#9cd0ee", "#f2b48a" }, RoofPal = new[] { "#c8ccd0", "#bcc2c8" },
        };
        var grp = W3Group(new Vector3(0, CG, 0));
        CSquare(k, Hx("#e2e4e8"), 7);
        const float st = 0.6f;
        float sx = CPX + st, sz0 = -(CPZ + st), sz1 = CPZ + st;
        string[] col = { "#f4c838", "#f08a34", "#e8709c", "#5ab4e6", "#6cc07a", "#f4c838", "#f08a34" };
        var towers = new List<(Vector3 C, float R, float H)>();
        void T(float x, float z, float rad, float yt, string c, int crown) { float H = yt - CG; CCylTower(k, x, z, rad, H, Hx(c), crown); towers.Add((new Vector3(x, 0, z), rad, H)); }
        CRing(k, (x, z) => T(x, z, 0.62f, 3.6f, "#f4f6f4", 3), (x, z) => T(x, z, 0.46f, 2.6f, "#f4c838", 0), (x, z) => T(x, z, 0.5f, 2.0f, "#5ab4e6", 0), 2, 3, false, false);
        int ci = 0;
        foreach (float z in new[] { -3.6f, -1.3f, 1.1f, 3.4f })
            foreach (int sd in new[] { -1, 1 })
            { ci++; T(sd * (sx + 2.05f), z, Rf(r, 0.38f, 0.55f), z > 2.6f ? 0.9f : Rf(r, 1.6f, 3.4f), col[ci % col.Length], ci % 3); }
        foreach (float x in new[] { -6.8f, -4.4f, -2.0f, 2.0f, 4.4f, 6.8f })
        {
            ci++; T(x, sz0 - 1.9f, Rf(r, 0.4f, 0.55f), Rf(r, 1.8f, 3.6f), col[ci % col.Length], ci % 3);
            ci++; T(x, sz1 + 1.9f, Rf(r, 0.36f, 0.5f), 1.0f, col[ci % col.Length], 1);
        }
        // glass tubes between neighbouring towers, at a height both reach
        for (int i = 0; i < towers.Count; i++)
            for (int j = i + 1; j < towers.Count; j++)
            {
                var (a, ra, ha) = towers[i]; var (b, rb, hb) = towers[j];
                float dist = (b - a).Length();
                if (dist > 2.7f || dist < 1.0f || r.NextDouble() < 0.35) continue;
                float y = MathF.Min(ha, hb) * Rf(r, 0.45f, 0.75f);
                var dir = (b - a).Normalized();
                CTube(k, a + dir * (ra - 0.02f) + Vector3.Up * y, b - dir * (rb - 0.02f) + Vector3.Up * y);
            }
        // trees along the street round the square
        for (float x = -CPX; x <= CPX; x += 0.5f) { CTree(k, new Vector3(x, 0, sz0 + 0.14f), Rf(r, 1.1f, 1.4f)); CTree(k, new Vector3(x + 0.25f, 0, sz1 - 0.14f), Rf(r, 1.1f, 1.4f)); }
        for (float z = -CPZ + 0.2f; z <= CPZ; z += 0.5f) { CTree(k, new Vector3(sx - 0.14f, 0, z), Rf(r, 1.1f, 1.4f)); CTree(k, new Vector3(-sx + 0.14f, 0, z), Rf(r, 1.1f, 1.4f)); }
        CCommit(k, grp, Hx("#e8f4ff"));
        CGrounds("#b4bac4", "#c8ced6", "#8a94a2", -1f);
    }

    /// A skyscraper: stone (5, art deco, warm offices) or glass (6), in 1-3 setback tiers with cornices; on top a
    /// flat roof with plant and tanks, sometimes an antenna with a red beacon or a stepped crown.
    void CSky(CCity k, float x0, float z0, float x1, float z1, float H, int style, Color tint)
    {
        var r = k.R;
        float seed = Rf(r, 0, 90), lit = Rf(r, 0.22f, 0.55f);
        int tiers = H > 3.5f ? r.Next(1, 4) : 1;
        float y = 0, wfh = Rf(r, 0.14f, 0.19f), wbay = style == 6 ? Rf(r, 0.09f, 0.14f) : Rf(r, 0.065f, 0.11f);
        for (int t = 0; t < tiers; t++)
        {
            float th = t == tiers - 1 ? H - y : MathF.Round((H - y) * Rf(r, 0.55f, 0.78f) / CFh) * CFh;
            CBlock(k.Walls, x0, z0, x1, z1, y, y + th, tint, seed + t * 5, style, y, th / wfh + 1, lit, wbay, wfh);
            float w = x1 - x0, d = z1 - z0;
            k.Trim.Add(CBox(new((x0 + x1) / 2, y + th, (z0 + z1) / 2), new(w + 0.035f, 0.035f, d + 0.035f)));
            y += th;
            if (t < tiers - 1) { float i = Rf(r, 0.08f, 0.16f); x0 += i; x1 -= i; z0 += i; z1 -= i; }
        }
        var m = k.Roofs; m.Tint = Hx("#4a4c52"); m.Info = new Color(seed, 2, 0, 0);
        m.Quad(new(x0, H + 0.018f, z1), new(x1, H + 0.018f, z1), new(x1, H + 0.018f, z0), new(x0, H + 0.018f, z0), new(0, 0), new(x1 - x0, 0), new(x1 - x0, z1 - z0), new(0, z1 - z0), Vector3.Up);
        CRoofTop(k, x0, z0, x1, z1, H + 0.018f);
        var c = new Vector3((x0 + x1) / 2, H, (z0 + z1) / 2);
        k.Tops.Add((c, MathF.Min(x1 - x0, z1 - z0) / 2));
        double q = r.NextDouble();
        if (q < 0.35)   // an antenna with a red beacon
        {
            float ah = Rf(r, 0.35f, 0.8f);
            k.Posts.Add(CBox(c + Vector3.Up * (ah / 2), new(0.016f, ah, 0.016f)));
            k.Red.Add(CBox(c + Vector3.Up * ah, new(0.03f, 0.03f, 0.03f)));
        }
        else if (q < 0.55 && style == 5)   // a stepped art deco crown
        {
            float w = x1 - x0, d = z1 - z0;
            for (int i = 1; i <= 3; i++) k.Trim.Add(CBox(c + Vector3.Up * (0.06f * i - 0.02f), new(w * (1 - 0.22f * i), 0.06f, d * (1 - 0.22f * i))));
            k.DarkPin.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4).Scaled(new Vector3(0.08f, 0.45f, 0.08f)), c + Vector3.Up * 0.4f));
        }
        else foreach (var (cx, cz) in new[] { (x0, z0), (x1, z1) }) k.Red.Add(CBox(new(cx, H + 0.05f, cz), new(0.02f, 0.02f, 0.02f)));
    }

    /// A round tower of the future: white-enamel or coloured walls with ribbon windows, white bands every few floors,
    /// a planter of shrubs round its foot; crown 0 glass dome, 1 roof garden, 2 a narrower drum with a dome, 3 the
    /// Hero tower (three coloured rings, a dome and a spire).
    void CCylTower(CCity k, float x, float z, float rad, float H, Color tint, int crown)
    {
        var r = k.R;
        float seed = Rf(r, 0, 90);
        var W = k.Walls; W.Tint = tint;
        float circ = Mathf.Tau * rad;
        W.Lay = new(circ / MathF.Round(circ / 0.2f), CFh); W.Info = new Color(seed, 7, 0.12f, H / CFh + 1);
        CCyl(W, x, z, rad, 0, H, 32);
        for (float y = CFh * 3; y < H - 0.1f; y += CFh * 3) k.Band.Add(CBox(new(x, y, z), new(2 * rad + 0.04f, 0.024f, 2 * rad + 0.04f)));
        k.Band.Add(CBox(new(x, H, z), new(2 * rad + 0.06f, 0.04f, 2 * rad + 0.06f)));
        k.Band.Add(CBox(new(x, 0.045f, z), new(2 * rad + 0.26f, 0.09f, 2 * rad + 0.26f)));   // planter
        int ns = (int)(Mathf.Tau * (rad + 0.08f) / 0.06f);
        for (int i = 0; i < ns; i++)
        {
            float a = i * Mathf.Tau / ns; float sr = Rf(r, 0.026f, 0.04f);
            var at = new Vector3(x + MathF.Cos(a) * (rad + 0.075f), 0.09f + sr * 0.4f, z + MathF.Sin(a) * (rad + 0.075f));
            if (i % 5 == 0) k.Flower.Add(CBox(at, Vector3.One * sr * 1.6f)); else (i % 2 == 0 ? k.Leaf : k.Leaf2).Add(CBox(at, new Vector3(sr * 2, sr * 1.5f, sr * 2)));
        }
        float top = H;
        if (crown == 2)
        {
            float r2 = rad * 0.65f, h2 = 0.35f;
            W.Info = new Color(seed + 9, 7, 0.12f, h2 / CFh + 1);
            CCyl(W, x, z, r2, H, H + h2, 24, H);
            k.Band.Add(CBox(new(x, H + h2, z), new(2 * r2 + 0.04f, 0.03f, 2 * r2 + 0.04f)));
            top = H + h2; rad = r2;
        }
        if (crown == 1)
            for (int i = 0; i < 9; i++) { float a = Rf(r, 0, Mathf.Tau), d = Rf(r, 0, rad * 0.75f); CTree(k, new Vector3(x + MathF.Cos(a) * d, top + 0.02f, z + MathF.Sin(a) * d), Rf(r, 0.6f, 0.9f)); }
        else k.Dome.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(rad * 0.92f, rad * 0.7f, rad * 0.92f)), new(x, top + 0.02f, z)));
        if (crown == 3)
        {
            foreach (var (y, c) in new[] { (H * 0.35f, 0), (H * 0.55f, 1), (H * 0.75f, 2) })
                k.Ring[c].Add(CBox(new(x, y, z), new(2 * rad + 0.14f, 0.05f, 2 * rad + 0.14f)));
            k.Posts.Add(CBox(new(x, top + rad * 0.7f + 0.3f, z), new(0.02f, 0.6f, 0.02f)));
            k.Red.Add(CBox(new(x, top + rad * 0.7f + 0.62f, z), new(0.035f, 0.035f, 0.035f)));
        }
    }

    /// A cylinder of wall (smooth normals): UV = (round the wall, height above vbase).
    static void CCyl(CMesh m, float x, float z, float rad, float y0, float y1, int segs, float vbase = 0)
    {
        m.Len = 0;
        for (int i = 0; i < segs; i++)
        {
            float a0 = i * Mathf.Tau / segs, a1 = (i + 1) * Mathf.Tau / segs;
            var n0 = new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0)); var n1 = new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1));
            var p0 = new Vector3(x, 0, z) + n0 * rad; var p1 = new Vector3(x, 0, z) + n1 * rad;
            float u0 = a0 * rad, u1 = a1 * rad;
            m.QuadSmooth(new(p0.X, y0, p0.Z), new(p1.X, y0, p1.Z), new(p1.X, y1, p1.Z), new(p0.X, y1, p0.Z), new(u0, y0 - vbase), new(u1, y0 - vbase), new(u1, y1 - vbase), new(u0, y1 - vbase), n0, n1);
        }
    }

    /// A glass tube between two points, a white walkway inside.
    static void CTube(CCity k, Vector3 a, Vector3 b)
    {
        var d = b - a; float len = d.Length();
        var bas = new Basis(new Quaternion(Vector3.Up, d / len));
        k.Tube.Add(new Transform3D(bas * Basis.FromScale(new Vector3(0.13f, len, 0.13f)), (a + b) / 2));
        k.Band.Add(new Transform3D(bas * Basis.FromScale(new Vector3(0.09f, len, 0.02f)), (a + b) / 2 - Vector3.Up * 0.045f));
    }

    /// A tree: a trunk and five clumps of leaves (never one ball).
    static void CTree(CCity k, Vector3 p, float s, int kind = -1)
    {
        var r = k.R;
        if (kind < 0) kind = r.NextDouble() < 0.3 ? 1 : 0;
        string[] candyPal = { "#f07ab0", "#f0a030", "#a070e0", "#f0d040", "#60c8f0", "#58c050" };
        Color? candy = k.Toon ? Hx(candyPal[r.Next(candyPal.Length)]) : null;
        void L(int i, Transform3D tr) { if (candy is { } cc) k.LeafC.Add((tr, i % 2 == 0 ? cc : cc.Darkened(0.12f))); else (i % 2 == 0 ? k.Leaf : k.Leaf2).Add(tr); }
        if (kind == 1)   // a cypress: a slim trunk and a tall, narrow crown of stacked clumps
        {
            k.Trunk.Add(CLimb(p, p + Vector3.Up * 0.06f * s, 0.008f * s));
            for (int i = 0; i < 7; i++)
            {
                float y = (0.06f + i * 0.035f) * s, w = (0.05f - MathF.Abs(i - 2.2f) * 0.007f) * s;
                L(i + 1, new Transform3D(Basis.Identity.Scaled(new Vector3(w, w * 1.5f, w)), p + new Vector3(Rf(r, -0.006f, 0.006f) * s, y, Rf(r, -0.006f, 0.006f) * s)));
            }
            return;
        }
        if (kind == 2)   // a flowering shrub
        {
            for (int i = 0; i < 4; i++) k.Flower.Add(CBox(p + new Vector3(Rf(r, -0.025f, 0.025f), Rf(r, 0.015f, 0.03f), Rf(r, -0.025f, 0.025f)) * s, Vector3.One * Rf(r, 0.03f, 0.045f) * s));
            return;
        }
        // a broadleaf tree: a tapering trunk forking into branches, each carrying clumps of leaves
        var top = p + new Vector3(Rf(r, -0.01f, 0.01f), 0.09f, Rf(r, -0.01f, 0.01f)) * s;
        k.Trunk.Add(CLimb(p, top, 0.011f * s));
        int nb = r.Next(3, 5);
        for (int b = 0; b < nb; b++)
        {
            float a = b * Mathf.Tau / nb + Rf(r, -0.4f, 0.4f);
            var end = top + new Vector3(MathF.Cos(a) * Rf(r, 0.035f, 0.055f), Rf(r, 0.04f, 0.07f), MathF.Sin(a) * Rf(r, 0.035f, 0.055f)) * s;
            k.Trunk.Add(CLimb(top, end, 0.006f * s));
            for (int c = 0; c < 3; c++)
            {
                float cr = Rf(r, 0.026f, 0.04f) * s;
                var o = end + new Vector3(Rf(r, -0.025f, 0.025f), Rf(r, -0.01f, 0.03f), Rf(r, -0.025f, 0.025f)) * s;
                L(b + c, CBox(o, new Vector3(cr * 2, cr * 1.7f, cr * 2)));
            }
        }
        L(0, CBox(top + Vector3.Up * 0.08f * s, Vector3.One * 0.075f * s));   // the crown's heart
    }

    /// A cylinder from a to b (trunks, branches).
    static Transform3D CLimb(Vector3 a, Vector3 b, float w)
    {
        var d = b - a; float len = d.Length();
        return new Transform3D(new Basis(new Quaternion(Vector3.Up, d / len)) * Basis.FromScale(new Vector3(w, len, w)), (a + b) / 2);
    }

    static ShaderMaterial HaloOf(ShaderMaterial m) { var h = (ShaderMaterial)m.Duplicate(); h.SetShaderParameter("col", new Color(0.35f, 0.4f, 0.5f)); return h; }

    /// A searchlight on a rooftop: a beam sweeping round the sky.
    void CBeam(Vector3 at, float phase)
    {
        var beamMat = Shade("shader_type spatial;\nrender_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float len = 3.2;
uniform vec3 col : source_color = vec3(0.82, 0.9, 1.0);
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float t = clamp(lp.y / len + 0.5, 0.0, 1.0);                       // 0 at the lamp, 1 at the far end
  float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
  float soft = pow(facing, 3.0);                                     // no hard edge: the light thins out to its sides
  float along = pow(1.0 - t, 1.6) * smoothstep(0.0, 0.05, t);        // brightest by the lamp, dying away
  float dust = 0.7 + 0.3 * w3fbm(vec2(lp.y * 3.0 - TIME * 0.5, atan(lp.x, lp.z) * 2.0 + TIME * 0.1));
  float flick = 0.94 + 0.06 * sin(TIME * 7.0 + lp.y);
  ALBEDO = col * 0.75 * soft * along * dust * flick;
}");
        var piv = Tmp(new Node3D { Position = at }, world);
        var beam = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.02f, Height = 3.2f, RadialSegments = 16, CapTop = false, CapBottom = false }, MaterialOverride = beamMat, Position = new Vector3(0, 1.6f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var tilt = new Node3D { RotationDegrees = new Vector3(-72, 0, 0) }; piv.AddChild(tilt); tilt.AddChild(beam);
        // a wider, fainter halo round the beam, and the lamp's own glow
        tilt.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.05f, Height = 3.2f, RadialSegments = 20, CapTop = false, CapBottom = false }, MaterialOverride = HaloOf(beamMat), Position = new Vector3(0, 1.6f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // the searchlight itself: a base and yoke that turn with it, the drum tilted along the beam, its lens glowing
        var iron = W3M(Hx("#3a3d46"), 0.35f, 0.75f); var brass = W3M(Hx("#a08c60"), 0.3f, 0.85f);
        var stand = new Node3D { Scale = Vector3.One * 1.7f }; piv.AddChild(stand);
        stand.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.065f, Height = 0.04f, RadialSegments = 16 }, MaterialOverride = iron, Position = new Vector3(0, -0.07f, 0) });
        foreach (int sd in new[] { -1, 1 })
            stand.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.08f, 0.02f) }, MaterialOverride = iron, Position = new Vector3(sd * 0.05f, -0.025f, 0) });
        var drum = new Node3D { Scale = Vector3.One * 1.7f }; tilt.AddChild(drum);
        drum.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.042f, BottomRadius = 0.034f, Height = 0.09f, RadialSegments = 20 }, MaterialOverride = iron });
        drum.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.04f, OuterRadius = 0.048f, Rings = 24, RingSegments = 8 }, MaterialOverride = brass, Position = new Vector3(0, 0.045f, 0) });
        drum.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.026f, BottomRadius = 0.034f, Height = 0.03f, RadialSegments = 12 }, MaterialOverride = iron, Position = new Vector3(0, -0.058f, 0) });   // the back cap
        drum.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 0.004f, RadialSegments = 24 }, MaterialOverride = W3M(Hx("#e8f0ff"), 0.1f, 0, Hx("#dfe9ff"), 3.5f), Position = new Vector3(0, 0.047f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });   // the lens
        var glowM = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
void fragment() { float d = length(UV - 0.5) * 2.0; ALBEDO = vec3(0.75, 0.84, 1.0) * pow(max(1.0 - d, 0.0), 2.5) * 0.9; }");
        drum.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.24f, 0.24f) }, MaterialOverride = glowM, Position = new Vector3(0, 0.06f, 0), RotationDegrees = new Vector3(-90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });   // a soft glow off the lens
        // the light spilling round the lens rim, seen from any side (a soft billboard, no hard disc)
        drum.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.2f, 0.2f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, DisableFog = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, AlbedoTexture = W3Dot(), AlbedoColor = new Color(0.7f, 0.8f, 1f, 0.7f) } }, Position = new Vector3(0, 0.07f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        piv.Visible = false; After(1.8, () => { if (IsInstanceValid(piv)) piv.Visible = true; });
        // it swings to and fro over the city on its own side, toward the far side and a little outward (never across the cards)
        float yaw = Mathf.RadToDeg(MathF.Atan2(-at.X, 0)), sw = 40;
        piv.RotationDegrees = new Vector3(0, yaw - sw, 0);
        var tw = Twn(piv).SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(piv, "rotation_degrees:y", yaw + sw, 4.0 + phase * 0.5); tw.TweenProperty(piv, "rotation_degrees:y", yaw - sw, 4.0 + phase * 0.5);
    }

    /// A cartoon look for a material: lighting in three flat steps (lit, shade, dark) with a crisp shadow edge, and a
    /// bold dark outline (an inverted hull grown in world units, so tiny and big parts get the same line).
    static Material Toonify(Material m, bool on)
    {
        if (!on || m == stubMat || m is ShaderMaterial { Shader: { } own } && SourceOf(own) == PlainCode) return m;   // what glows (W3M) stays as it is
        if (stubLater.TryGetValue(m, out var make)) return StubMaterial(() => Toonify(make(), true));
        ShaderMaterial t;
        if (m is ShaderMaterial sm)
        {
            string code = SourceOf(sm.Shader);
            if (!code.Contains("void light()")) code += ToonLight;
            t = new ShaderMaterial { Shader = ShaderOf(code) };
            foreach (var u in sm.Shader.GetShaderUniformList()) { var n = (string)((Godot.Collections.Dictionary)u)["name"]; t.SetShaderParameter(n, sm.GetShaderParameter(n)); }
        }
        else if (m is StandardMaterial3D std)
        {
            if (std.Transparency != BaseMaterial3D.TransparencyEnum.Disabled || std.EmissionEnabled) return m;
            t = new ShaderMaterial { Shader = ShaderOf("shader_type spatial;\nuniform vec3 col : source_color;\nvoid fragment() { ALBEDO = col; ROUGHNESS = 0.8; SPECULAR = 0.2; }\n" + ToonLight) };
            t.SetShaderParameter("col", std.AlbedoColor);
        }
        else return m;
        t.NextPass = toonLine ??= new ShaderMaterial { Shader = ShaderOf(@"shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
void vertex() {
  vec3 wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
  VERTEX += inverse(mat3(MODEL_MATRIX)) * wn * 0.028;
}
void fragment() { ALBEDO = vec3(0.09, 0.06, 0.08); }") };
        if (WorldTag != null) ShaderOf(SourceOf(toonLine.Shader));   // made once above: still on this world's warm list
        return t;
    }
    static ShaderMaterial? toonLine;
    /// Cartoon roof tiles: rows of round scallops in the roof's colour, a darker line under each row.
    const string CToonRoofShader = @"shader_type spatial;
uniform vec3 col : source_color;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float row = wp.y * 11.0;
  float x = (wp.x + wp.z) * 11.0 + floor(row) * 0.5;
  vec2 f = vec2(fract(x), fract(row));
  float sc = length((f - vec2(0.5, 1.0)) * vec2(1.0, 1.25));
  vec3 c = col * (0.9 + 0.12 * f.y);
  c = mix(c, col * 0.62, smoothstep(0.47, 0.5, sc) * smoothstep(0.58, 0.53, sc));
  ALBEDO = c; ROUGHNESS = 0.55; SPECULAR = 0.3;
}";
    const string ToonLight = @"
void light() {
  float d = dot(NORMAL, LIGHT) * smoothstep(0.35, 0.55, ATTENUATION);
  float c = d > 0.4 ? 1.0 : d > 0.0 ? 0.68 : 0.42;
  DIFFUSE_LIGHT += c * LIGHT_COLOR / 3.14159;
  float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
  DIFFUSE_LIGHT += step(0.55, rim) * 0.18 * LIGHT_COLOR / 3.14159;
}
";

    /// Turns the gathered town into meshes and MultiMeshes under the group, and its lights into the world.
    void CCommit(CCity k, Node3D grp, Color lampC)
    {
        var walls = Toonify(Shade(CWallShader, ("gild", k.Gilded ? 1f : 0f), ("lit_col", k.LitCol ?? new Color(1f, 0.7f, 0.36f))), k.Toon);
        var roofs = Toonify(Shade(CRoofShader, ("gild", k.Gilded ? 1f : 0f)), k.Toon);
        grp.AddChild(k.Walls.On(new MeshInstance3D { MaterialOverride = walls }));
        grp.AddChild(k.Roofs.On(new MeshInstance3D { MaterialOverride = roofs }));
        var box = new BoxMesh { Size = Vector3.One };
        var pyr = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 4, Rings = 1 };
        var cyl = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 10, Rings = 1 };
        var cylS = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 36, Rings = 1 };
        var tube = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 16, Rings = 1, CapTop = false, CapBottom = false };
        var ball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 10, Rings = 6 };
        var leafBall = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 18, Rings = 10 };
        var dome = new SphereMesh { Radius = 1, Height = 1, IsHemisphere = true, RadialSegments = 32, Rings = 12 };
        void Many(Mesh m, Material mat, List<Transform3D> l, bool sh = true) { if (l.Count > 0) W3Many(grp, m, Toonify(mat, k.Toon), l, sh); }
        var trimC = Hx(k.TrimColor ?? (k.Future ? "#f2f3f4" : "#7c7e8c"));
        Many(box, W3M(trimC, 0.75f), k.Trim);
        Many(cylS, W3M(trimC, 0.75f), k.TrimCyl);
        Many(pyr, W3M(Hx("#e8c060"), 0.25f, 0.9f), k.GoldPin);
        Many(leafBall, Shade(CLeafShader, ("leaf", Hx("#8a8678")), ("flowers", 0f)), k.Rock);
        Many(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 28, Rings = 1 }, k.ColStone is { } cs ? Shade(CColumnShader, ("stone", cs)) : Shade(CColumnShader), k.Col);
        Many(box, Shade(CDiceShader, ("stone", k.DiceColor)), k.Dice);
        Many(box, W3M(Hx("#0a2010"), 0.5f, 0, Hx("#40ff80"), 3f), k.GlowG, false);
        Many(box, W3M(Hx("#a8202a"), 0.6f), k.Cover);
        Many(box, W3M(Hx("#2a8a4a"), 0.45f), k.CoverG);
        Many(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1, RadialSegments = 20, Rings = 1 }, W3M(Hx("#f2ead6"), 0.85f), k.Curl);
        Many(box, W3M(Hx("#401808"), 0.5f, 0, Hx("#ff9a30"), 3.5f), k.GlowO, false);
        Many(cylS, W3M(Hx("#3a86c0"), 0.05f, 0.2f), k.Pool, false);
        Many(box, W3M(Hx("#8a5a34"), 0.8f), k.WoodB);
        Many(box, W3M(Hx("#fbf8f0"), 0.6f), k.Picket);
        var swirl = "shader_type spatial;\nvarying vec3 lp;\nvoid vertex() { lp = VERTEX; }\nuniform vec3 c1 : source_color;\nuniform vec3 c2 : source_color;\nvoid fragment() { float a = atan(lp.y, lp.x); float r = length(lp.xy); float s = step(0.5, fract(a / 6.2832 * 3.0 + r * 5.0)); vec3 c = mix(c1, c2, s); if (r > 0.46) c *= 0.55; ALBEDO = c; ROUGHNESS = 0.25; SPECULAR = 0.7; }";
        Many(ball, Shade(swirl, ("c1", Hx("#ff5a9a")), ("c2", Hx("#fff4f8"))), k.Swirl1);
        Many(ball, Shade(swirl, ("c1", Hx("#ffb020")), ("c2", Hx("#5ad0ff"))), k.Swirl2);
        Many(cyl, W3M(Hx("#4a3426"), 0.9f), k.Bark);
        var prism = new PrismMesh { Size = Vector3.One };
        var cone = new CylinderMesh { TopRadius = 0, BottomRadius = 0.5f, Height = 1, RadialSegments = 28, Rings = 2 };
        var tball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 22, Rings = 12 };
        void Grouped(Mesh m, List<(Transform3D, Color)> l, Func<Color, Material> mat) { foreach (var g in l.GroupBy(f => f.Item2)) Many(m, mat(g.Key), g.Select(f => f.Item1).ToList()); }
        Grouped(box, k.ToonBox, c => W3M(c, 0.7f));
        Grouped(cylS, k.ToonCyl, c => W3M(c, 0.7f));
        Grouped(tball, k.ToonBall, c => W3M(c, 0.6f));
        Grouped(prism, k.ToonPrism, c => Shade(CToonRoofShader, ("col", c)));
        Grouped(cone, k.ToonCone, c => Shade(CToonRoofShader, ("col", c)));
        if (k.Face.Count > 0) W3Many(grp, new QuadMesh { Size = Vector2.One }, Shade(CToonFaceShader), k.Face, false);
        foreach (var g in k.LeafC.GroupBy(f => f.Item2)) Many(leafBall, Shade(CLeafShader, ("leaf", g.Key), ("flowers", 0f)), g.Select(f => f.Item1).ToList());
        Many(box, W3M(Hx("#1e2026"), 0.45f, 0.5f), k.Dark);
        Many(pyr, W3M(Hx("#6c6e7c"), 0.7f), k.Pin);
        Many(pyr, W3M(Hx("#24262e"), 0.5f, 0.4f), k.DarkPin);
        Many(box, W3M(Hx("#2a1e14"), 0.5f, 0, lampC, 1.5f), k.Glow, false);
        Many(box, W3M(Hx("#300808"), 0.5f, 0, Hx("#ff2a1a"), 4f), k.Red, false);
        Many(cyl, W3M(Hx("#7a4634"), 0.85f), k.Pots);
        Many(cyl, W3M(Hx("#17181c"), 0.4f, 0.7f), k.Posts);
        Many(cyl, W3M(Hx("#4a382c"), 0.85f), k.Wood);
        Many(cylS, W3M(Hx("#f4f5f6"), 0.35f, 0.1f), k.Band);
        Many(leafBall, Shade(CLeafShader, ("leaf", Hx("#4f9a3e")), ("flowers", 0f)), k.Leaf);
        Many(leafBall, Shade(CLeafShader, ("leaf", Hx("#3a7a34")), ("flowers", 0f)), k.Leaf2);
        Many(leafBall, Shade(CLeafShader, ("leaf", Hx("#4a8a3a")), ("flowers", 1f)), k.Flower);
        Many(box, W3M(Hx("#30507e"), 0.15f, 0.5f), k.Solar);
        foreach (var g in k.Fin.GroupBy(f => f.Item2)) Many(box, W3M(g.Key, 0.35f, 0.1f), g.Select(f => f.Item1).ToList());
        Many(box, W3M(new Color(0.75f, 0.9f, 1f, 0.35f), 0.05f, 0.2f, null, 1, true), k.Rail, false);
        Many(cyl, W3M(Hx("#5a4636"), 0.9f), k.Trunk);
        Many(dome, W3M(new Color(0.55f, 0.85f, 0.95f, 0.55f), 0.05f, 0.3f, null, 1, true), k.Dome, false);
        Many(tube, W3M(new Color(0.6f, 0.88f, 0.98f, 0.4f), 0.05f, 0.3f, null, 1, true), k.Tube, false);
        string[] awn = k.Future ? new[] { "#f4c838", "#3ab0e0", "#e85a4a" } : new[] { "#7a2a24", "#2a5a3a", "#6a5a2a" };
        for (int i = 0; i < 3; i++) { Many(box, W3M(Hx(awn[i]), k.Future ? 0.4f : 0.9f), k.Awn[i]); Many(cylS, W3M(Hx(awn[i]), 0.3f, 0.2f), k.Ring[i]); }
        Many(box, Shade(CLeafShader, ("leaf", Hx("#4f7f36")), ("flowers", 0f), ("lump", 0f)), k.Grass);
        float cg = CG;
        After(1.8, () =>
        {
            foreach (var p in k.Lights)
            {
                if (!IsInstanceValid(world)) return;
                Tmp(new OmniLight3D { Position = p + new Vector3(0, cg, 0), LightColor = lampC, LightEnergy = k.Future || k.Day ? 0.18f : 0.7f, OmniRange = 1.0f, OmniAttenuation = 1.6f, ShadowEnabled = false }, world);
            }
            foreach (var (p, c) in k.LightsC)
                if (IsInstanceValid(world)) Tmp(new OmniLight3D { Position = p + new Vector3(0, cg, 0), LightColor = c, LightEnergy = 0.7f, OmniRange = 1.5f, OmniAttenuation = 1.4f, ShadowEnabled = false }, world);
        });
    }

    // ---------------------------------------------------------------- castles & ruins

    /// A round tower: masonry walls with windows (style), a corbelled ring, a cone roof of slates (fish-scale), a gold
    /// finial and a pennant; coneH 0 = a crenellated top instead.
    void CRoundTower(CCity k, float x, float z, float rad, float H, Color wall, Color roof, int style, float coneH, Color? flag = null, float baseY = 0)
    {
        var r = k.R;
        H += baseY;
        float seed = Rf(r, 0, 90);
        var W = k.Walls; W.Tint = wall;
        float circ = Mathf.Tau * rad;
        W.Lay = new(circ / MathF.Max(3, MathF.Round(circ / 0.22f)), CFh); W.Info = new Color(seed, style, 0.4f * k.LitScale, (H - baseY) / CFh - 1);
        CCyl(W, x, z, rad, baseY, H, 28, baseY);
        k.TrimCyl.Add(CBox(new(x, baseY + 0.03f, z), new(2 * rad + 0.04f, 0.06f, 2 * rad + 0.04f)));
        k.TrimCyl.Add(CBox(new(x, H - 0.03f, z), new(2 * rad + 0.08f, 0.06f, 2 * rad + 0.08f)));
        if (coneH > 0)
        {
            CSpire(k, new Vector3(x, 0, z), rad + 0.05f, H, H + coneH, 16, roof, seed, k.RoofKind == 3 ? 3 : 1);
            k.GoldPin.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(0.03f, 0.14f, 0.03f)), new(x, H + coneH + 0.05f, z)));
            if (flag is { } fc)
            {
                k.Posts.Add(CBox(new(x, H + coneH + 0.16f, z), new(0.008f, 0.22f, 0.008f)));
                k.Fin.Add((new Transform3D(new Basis(Vector3.Up, Rf(r, 0, Mathf.Tau)).Scaled(new Vector3(0.12f, 0.06f, 0.006f)), new(x + 0.06f, H + coneH + 0.23f, z)), fc));
            }
        }
        else
            for (int i = 0; i < 12; i++) if (i % 2 == 0)
                {
                    float a = i * Mathf.Tau / 12;
                    k.Trim.Add(new Transform3D(new Basis(Vector3.Up, -a).Scaled(new Vector3(0.07f, 0.08f, 0.07f)), new(x + MathF.Cos(a) * rad, H + 0.04f, z + MathF.Sin(a) * rad)));
                }
    }

    /// A castle keep: a tall round donjon ringed by four turrets, all with cone roofs and pennants.
    void CKeep(CCity k, float x, float z, float S, Color wall, Color roof, int style, Color flag, float baseY = 0)
    {
        CRoundTower(k, x, z, 0.42f * S, 1.9f * S, wall, roof, style, 0.95f * S, flag, baseY);
        foreach (var (dx, dz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            CRoundTower(k, x + dx * 0.42f * S, z + dz * 0.42f * S, 0.17f * S, 1.35f * S, wall, roof, style, 0.55f * S, flag, baseY);
    }

    /// Crenellations along the square's edge (merlons every 0.24).
    static void CBattlements(CCity k, float top)
    {
        for (float x = -CPX; x <= CPX + 0.01f; x += 0.24f) foreach (float z in new[] { -CPZ, CPZ }) if (!(z > 0 && MathF.Abs(x) < 0.85f)) k.Trim.Add(CBox(new(x, top + 0.04f, z), new(0.12f, 0.08f, 0.06f)));
        for (float z = -CPZ + 0.24f; z < CPZ; z += 0.24f) foreach (float x in new[] { -CPX, CPX }) k.Trim.Add(CBox(new(x, top + 0.04f, z), new(0.06f, 0.08f, 0.12f)));
    }

    /// A layer of cloud (soft, sunlit on its tops, drifting).
    void CClouds(float y, float alpha, float cover, float scale)
    {
        var m = Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;\n" + W3Noise + @"
uniform float alpha = 0.9;
uniform float cover = 0.32;
uniform float scale = 1.0;
uniform vec3 lit : source_color = vec3(1.0, 0.96, 0.86);
uniform vec3 shade : source_color = vec3(0.74, 0.72, 0.8);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  vec2 p = wp.xz * 0.32 * scale + vec2(TIME * 0.018, TIME * 0.007);
  float n = w3fbm(p) * 0.65 + w3fbm(p * 2.7 + 3.0) * 0.35;
  float l = w3fbm(p - 0.07) * 0.65 + w3fbm(p * 2.7 + 2.93) * 0.35;
  ALBEDO = mix(shade, lit, clamp(0.55 + (n - l) * 7.0, 0.0, 1.0));
  ALPHA = smoothstep(cover, cover + 0.3, n) * alpha;
}", ("alpha", alpha), ("cover", cover), ("scale", scale));
        var q = Tmp(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(44, 34) }, MaterialOverride = m, Position = new Vector3(0, y, -3), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        q.Visible = false; After(1.0, () => { if (IsInstanceValid(q)) q.Visible = true; });
    }

    /// A clipped hedge: a row of leaf clumps, flat-topped.
    static void CHedge(CCity k, Vector3 p, float len, bool alongX)
    {
        var r = k.R;
        for (float u = -len / 2; u <= len / 2; u += 0.035f)
            (r.NextDouble() < 0.5 ? k.Leaf : k.Leaf2).Add(CBox(p + (alongX ? new Vector3(u, 0.045f, 0) : new Vector3(0, 0.045f, u)), new Vector3(0.06f, 0.075f, 0.06f)));
    }

    /// A column: base, fluted shaft, capital (or broken off short, a drum fallen beside it).
    static void CColumn(CCity k, Vector3 p, float h, float rad, bool broken)
    {
        var r = k.R;
        // the base: a square plinth, two round mouldings (torus, scotia, torus)
        k.Trim.Add(CBox(p + Vector3.Up * 0.03f, new(rad * 2.9f, 0.06f, rad * 2.9f)));
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.075f, new(rad * 2.55f, 0.03f, rad * 2.55f)));
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.1f, new(rad * 2.2f, 0.02f, rad * 2.2f)));
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.12f, new(rad * 2.35f, 0.022f, rad * 2.35f)));
        float y0 = 0.13f;
        float sh = broken ? h * Rf(r, 0.25f, 0.6f) : h;
        k.Col.Add(CBox(p + Vector3.Up * (y0 + sh / 2), new(rad * 2, sh, rad * 2)));
        if (!broken)
        {
            float t = y0 + sh;
            // the Ionic capital: an astragal ring, the echinus, the scrolls either side, the abacus slab on top
            k.TrimCyl.Add(CBox(p + Vector3.Up * (t + 0.01f), new(rad * 2.2f, 0.02f, rad * 2.2f)));
            k.TrimCyl.Add(CBox(p + Vector3.Up * (t + 0.045f), new(rad * 2.6f, 0.05f, rad * 2.6f)));
            k.Trim.Add(CBox(p + Vector3.Up * (t + 0.08f), new(rad * 3.4f, 0.03f, rad * 1.9f)));
            foreach (int sd in new[] { -1, 1 })
            {
                k.TrimCyl.Add(new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(rad * 0.9f, rad * 1.9f, rad * 0.9f)), p + new Vector3(sd * rad * 1.45f, t + 0.04f, 0)));
                k.Dark.Add(new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2) * Basis.FromScale(new Vector3(rad * 0.35f, rad * 1.95f, rad * 0.35f)), p + new Vector3(sd * rad * 1.45f, t + 0.04f, 0)));   // the scroll's eye
            }
            k.Trim.Add(CBox(p + Vector3.Up * (t + 0.115f), new(rad * 3.0f, 0.04f, rad * 3.0f)));
        }
        else
        {
            // a broken top: a few chunks lying round, one drum fallen beside it
            float a = Rf(r, 0, Mathf.Tau), l = Rf(r, 0.15f, 0.35f);
            var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            k.Col.Add(new Transform3D(new Basis(new Quaternion(Vector3.Up, d)) * Basis.FromScale(new Vector3(rad * 2, l, rad * 2)), p + d * (rad * 2 + l / 2 + 0.05f) + Vector3.Up * rad));
            for (int i = 0; i < 3; i++) k.Trim.Add(new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), 1, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 3)) * Basis.FromScale(Vector3.One * Rf(r, 0.04f, 0.07f)), p + new Vector3(Rf(r, -0.25f, 0.25f), 0.03f, Rf(r, -0.25f, 0.25f))));
        }
    }

    /// A heap of fallen stones.
    static void CRubble(CCity k, Vector3 p)
    {
        var r = k.R;
        for (int i = 0; i < 5; i++)
        {
            float s = Rf(r, 0.05f, 0.13f);
            k.Trim.Add(new Transform3D(new Basis(new Vector3(Rf(r, -1, 1), 1, Rf(r, -1, 1)).Normalized(), Rf(r, 0, 3)).Scaled(new Vector3(s * 1.4f, s, s)), p + new Vector3(Rf(r, -0.15f, 0.15f), s * 0.4f, Rf(r, -0.15f, 0.15f))));
        }
        k.Rock.Add(CBox(p + new Vector3(Rf(r, -0.1f, 0.1f), 0.03f, Rf(r, -0.1f, 0.1f)), new Vector3(0.14f, 0.08f, 0.12f)));
    }

    /// A spiky bare cartoon tree: a crooked trunk forking twice into sharp twigs.
    static void CBareTree(CCity k, Vector3 p, float s)
    {
        var r = k.R;
        var top = p + new Vector3(Rf(r, -0.03f, 0.03f), 0.3f, Rf(r, -0.03f, 0.03f)) * s;
        k.Bark.Add(CLimb(p, top, 0.03f * s));
        for (int b = 0; b < 4; b++)
        {
            float a = b * Mathf.Tau / 4 + Rf(r, -0.5f, 0.5f);
            var e1 = top + new Vector3(MathF.Cos(a) * 0.14f, Rf(r, 0.1f, 0.18f), MathF.Sin(a) * 0.14f) * s;
            k.Bark.Add(CLimb(top - Vector3.Up * 0.05f * s, e1, 0.016f * s));
            for (int c = 0; c < 2; c++)
            {
                float a2 = a + Rf(r, -0.8f, 0.8f);
                var e2 = e1 + new Vector3(MathF.Cos(a2) * 0.09f, Rf(r, 0.05f, 0.12f), MathF.Sin(a2) * 0.09f) * s;
                k.Bark.Add(CLimb(e1, e2, 0.008f * s));
            }
        }
    }

    /// One die (size s) standing at p, `level` dice up; a random face up, a little turned.
    static void CDie(CCity k, Vector3 p, float s, int level)
    {
        var r = k.R;
        var b = Basis.FromEuler(new Vector3(r.Next(4) * Mathf.Pi / 2, r.Next(4) * Mathf.Pi / 2, r.Next(4) * Mathf.Pi / 2));
        b = new Basis(Vector3.Up, Rf(r, -0.12f, 0.12f)) * b;
        k.Dice.Add(new Transform3D(b.Scaled(Vector3.One * s), p + Vector3.Up * (s / 2 + level * s)));
    }

    /// Giant dice: speckled red stone, rounded edges falling into shadow, black pips with a lip (1-6, opposite faces
    /// summing to 7).
    const string CDiceBody = @"
uniform vec3 stone : source_color = vec3(0.82, 0.55, 0.55);
varying vec3 lp;
varying vec3 ln;
varying vec3 wp;
void vertex() { lp = VERTEX; ln = NORMAL; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
float pip(vec2 f, int n) {
  float d = 9.0, o = 0.26;
  if (n == 1 || n == 3 || n == 5) d = min(d, length(f));
  if (n >= 2) { d = min(d, length(f - vec2(o, o))); d = min(d, length(f + vec2(o, o))); }
  if (n >= 4) { d = min(d, length(f - vec2(o, -o))); d = min(d, length(f + vec2(o, -o))); }
  if (n == 6) { d = min(d, length(f - vec2(o, 0.0))); d = min(d, length(f + vec2(o, 0.0))); }
  return d;
}
void fragment() {
  vec3 a = abs(ln); int n; vec2 f;
  if (a.y > a.x && a.y > a.z) { f = lp.xz; n = ln.y > 0.0 ? 1 : 6; }
  else if (a.x > a.z) { f = lp.zy; n = ln.x > 0.0 ? 3 : 4; }
  else { f = lp.xy; n = ln.z > 0.0 ? 2 : 5; }
  float e = max(abs(f.x), abs(f.y));
  float g = w3n(wp.xz * 60.0 + wp.y * 40.0) * 0.5 + w3n(wp.xy * 160.0 + wp.z * 50.0) * 0.5;
  vec3 c = stone * (0.72 + 0.4 * g) * (0.85 + 0.25 * w3fbm(wp.xz * 2.0 + wp.y));
  c = mix(c, vec3(0.2, 0.1, 0.1), step(0.86, w3n(wp.xz * 220.0 + wp.y * 180.0)) * 0.6);   // dark grains
  c *= 1.0 - smoothstep(0.4, 0.5, e) * 0.6;
  float d = pip(f, n), pr = 0.072;
  if (d < pr) c = vec3(0.05, 0.02, 0.03) * (0.5 + 0.5 * smoothstep(0.0, pr, d));
  else c *= 1.0 - smoothstep(pr + 0.025, pr, d) * 0.45;
  ALBEDO = c; ROUGHNESS = 0.5; SPECULAR = 0.45;
}";
    static readonly string CDiceShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CDiceBody;

    /// A fluted column: twenty flutes catching the light, weathered, mossy at the foot.
    const string CColumnBody = @"
uniform vec3 stone : source_color = vec3(0.72, 0.66, 0.52);
varying vec3 lp;
varying vec3 wp;
void vertex() { lp = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float a = atan(lp.z, lp.x);
  float s10 = sin(a * 10.0);
  float fl = pow(abs(s10), 0.45);                                    // the ridge between two flutes catches the light
  float side = 0.5 + 0.5 * sin(a * 10.0 + 1.3);                       // one wall of each groove lit, the other in shade
  vec3 c = stone * (0.5 + 0.55 * fl) * (0.8 + 0.3 * side) * (0.8 + 0.3 * w3fbm(wp.xz * 6.0 + wp.y * 4.0));
  c *= 0.9 + 0.12 * w3n(vec2(a * 3.0, wp.y * 30.0));
  float jd = abs(fract(wp.y / 0.36 + 0.5) - 0.5) * 0.36;              // the joints between the drums
  c *= mix(0.5, 1.0, smoothstep(0.0, 0.006, jd));
  c *= 1.0 - step(0.8, w3n(vec2(a * 4.0, wp.y * 14.0))) * 0.25;       // chips
  c *= mix(0.75, 1.0, smoothstep(-0.5, 0.1, lp.y));                   // grime at the foot
  float moss = smoothstep(0.1, -0.4, lp.y) * smoothstep(0.45, 0.7, w3fbm(wp.xz * 9.0 + wp.y * 6.0));
  c = mix(c, vec3(0.3, 0.4, 0.2), moss * 0.6);
  ALBEDO = c; ROUGHNESS = 0.85; SPECULAR = 0.3;
}";
    static readonly string CColumnShader = "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise + CColumnBody;

    // ---------------------------------------------------------------- landscapes (take 3, after the reference paintings)
    // The table is a low dais on open ground, its plaza a clearing joined to the land round it: paths lead in, rivers,
    // gardens, woods and buildings fill the land to every edge. One concept per card (references 13-23).

    const float LG = -0.3f;   // ground level

    /// A rounded-square "ellipse" (superellipse, power 4): the plazas and the rings round them.
    static Vector2 SE(float a, float rx, float rz) { float c = MathF.Cos(a), s = MathF.Sin(a); return new(rx * MathF.Sign(c) * MathF.Sqrt(MathF.Abs(c)), rz * MathF.Sign(s) * MathF.Sqrt(MathF.Abs(s))); }
    static float SEd(float x, float z, float rx, float rz) => MathF.Pow(MathF.Pow(MathF.Abs(x / rx), 4) + MathF.Pow(MathF.Abs(z / rz), 4), 0.25f);
    static float AD(float a, float c) => MathF.Abs(Mathf.Wrap(a - c, -Mathf.Pi, Mathf.Pi));

    /// The land: one ground to every edge, the plaza round the table (an uneven rounded square, its own paving), the
    /// square inside the table (the card zones).
    void CLand(int gMode, string g, int pMode, string pl, Vector2 ell, int tMode, string t, bool ground = true, float glow = 0, Color? glowCol = null)
    {
        if (ground) Ground(new PlaneMesh { Size = new Vector2(44, 34) }, new Vector3(0, LG, -3), ("mode", gMode), ("stone", Hx(g)), ("wet_amt", -1f), ("grid_glow", glow), ("glow_col", glowCol ?? new Color(1, 0.3f, 0.1f)));
        Ground(new PlaneMesh { Size = ell * 2.3f }, new Vector3(0, LG + 0.006f, 0), ("mode", pMode), ("stone", Hx(pl)), ("wet_amt", -1f), ("ell", ell), ("grid_glow", glow), ("glow_col", glowCol ?? new Color(1, 0.3f, 0.1f)));
        var zones = new List<Vector2>();
        foreach (int sd in new[] { 0, 1 })
        {
            for (int i = 0; i < 5; i++) foreach (var l in new[] { Loc.Monster, Loc.Spell }) { var z = ZonePos(l, i, sd); zones.Add(new Vector2(z.X, z.Z)); }
            foreach (var l in new[] { Loc.Field, Loc.Grave, Loc.Deck, Loc.Extra }) { var z = ZonePos(l, 0, sd); zones.Add(new Vector2(z.X, z.Z)); }
        }
        Ground(new PlaneMesh { Size = new Vector2(OpenHX * 2 + 0.1f, OpenHZ * 2 + 0.1f) }, new Vector3(0, CZoneY, 0), ("mode", tMode), ("is_plaza", true), ("stone", Hx(t)), ("wet_amt", -1f), ("open_half", new Vector2(OpenHX, OpenHZ)), ("open_r", OpenR), ("zones", zones.ToArray()), ("zone_count", zones.Count));
    }

    /// A ribbon on the ground along a centre line (paths, rivers): UV.x across 0..1, UV.y along in metres.
    void CRibbon(IList<Vector2> pts, float w, float y, Material mat, bool closed = false)
    {
        var m = new CMesh(bare: true);
        int n = pts.Count; float along = 0;
        var L = new List<Vector3>(); var R = new List<Vector3>(); var A = new List<float>();
        for (int i = 0; i < n; i++)
        {
            var prev = pts[closed ? (i - 1 + n) % n : Math.Max(i - 1, 0)]; var next = pts[closed ? (i + 1) % n : Math.Min(i + 1, n - 1)];
            var d = (next - prev).Normalized(); var o = new Vector2(-d.Y, d.X) * w / 2;
            if (i > 0) along += (pts[i] - pts[i - 1]).Length();
            L.Add(new Vector3(pts[i].X + o.X, y, pts[i].Y + o.Y)); R.Add(new Vector3(pts[i].X - o.X, y, pts[i].Y - o.Y)); A.Add(along);
        }
        int segs = closed ? n : n - 1;
        for (int i = 0; i < segs; i++)
        {
            int j = (i + 1) % n; float aj = j == 0 ? along + (pts[0] - pts[n - 1]).Length() : A[j];
            m.Quad(L[i], L[j], R[j], R[i], new(0, A[i]), new(0, aj), new(1, aj), new(1, A[i]), Vector3.Up);
        }
        Tmp(m.On(new MeshInstance3D { MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }), world);
    }

    /// A winding line from a to b (paths), `wig` sideways.
    static List<Vector2> CWind(Vector2 a, Vector2 b, float wig, float seed)
    {
        var l = new List<Vector2>(); var d = b - a; var n = new Vector2(-d.Y, d.X).Normalized();
        int k = Math.Max(8, (int)(d.Length() / 0.2f));
        for (int i = 0; i <= k; i++) { float t = i / (float)k; l.Add(a + d * t + n * MathF.Sin(t * 5.1f + seed) * wig * MathF.Sin(t * Mathf.Pi)); }
        return l;
    }

    ShaderMaterial CPathMat(string col) => Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  if (e > 0.84 + (w3fbm(wp.xz * 3.0) - 0.5) * 0.3) discard;
  vec3 c = col * (0.82 + 0.28 * w3fbm(wp.xz * 7.0)) * (0.92 + 0.12 * w3n(wp.xz * 120.0));
  c = mix(c, col * 0.7, step(0.9, w3h(floor(wp.xz * 40.0))) * 0.6);
  c *= mix(1.0, 0.86, smoothstep(0.5, 0.84, e));
  ALBEDO = c; ROUGHNESS = 0.95;
}", ("col", Hx(col)));

    ShaderMaterial CRiverMat(string deep, string shallow) => Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 deep : source_color;
uniform vec3 shallow : source_color;
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  float f = UV.y * 1.5 - TIME * 0.5;
  float n = w3fbm(vec2(UV.x * 3.0, f));
  vec3 c = mix(deep, shallow, smoothstep(0.3, 1.0, e) * 0.8 + (n - 0.5) * 0.4);
  float foam = smoothstep(0.8, 0.97, e + (w3n(vec2(UV.x * 14.0, f * 3.0)) - 0.5) * 0.25);
  foam += step(0.84, w3n(vec2(UV.x * 24.0, f * 5.0))) * 0.35 * (1.0 - e);
  c = mix(c, vec3(0.92, 0.96, 1.0), clamp(foam, 0.0, 1.0) * 0.8);
  ALBEDO = c; ROUGHNESS = 0.06; SPECULAR = 0.9;
}", ("deep", Hx(deep)), ("shallow", Hx(shallow)));

    /// A solid block along the ring between angles a0..a1, from the ground up to h (amphitheatre seats, walls).
    void CWedge(CCity k, float a0, float a1, Vector2 rIn, Vector2 rOut, float h, Color tint, bool endA, bool endB, int style = 4, Vector2? lay = null, float floors = 0, int top = 2, bool nosing = false)
    {
        Vector3 P(float a, Vector2 rr, float y) { var q = SE(a, rr.X, rr.Y); return new(q.X, y, q.Y); }
        var W = k.Walls; W.Tint = tint; W.Info = new Color(Rf(k.R, 0, 90), style, 0, floors); W.Len = 0;
        if (lay is { } ly) W.Lay = ly;
        var mid = (P(a0, rIn, 0) + P(a1, rOut, 0)) / 2; var outw = new Vector3(mid.X, 0, mid.Z);
        float L = (P(a1, rIn, 0) - P(a0, rIn, 0)).Length(), Lo = (P(a1, rOut, 0) - P(a0, rOut, 0)).Length();
        W.Face(P(a0, rIn, 0), P(a1, rIn, 0), P(a1, rIn, h), P(a0, rIn, h), new(0, 0), new(L, 0), new(L, h), new(0, h), -outw);
        W.Face(P(a0, rOut, 0), P(a1, rOut, 0), P(a1, rOut, h), P(a0, rOut, h), new(0, 0), new(Lo, 0), new(Lo, h), new(0, h), outw);
        var t = P(a1, rIn, 0) - P(a0, rIn, 0);
        float D = (P(a0, rOut, 0) - P(a0, rIn, 0)).Length();
        if (endA) W.Face(P(a0, rIn, 0), P(a0, rOut, 0), P(a0, rOut, h), P(a0, rIn, h), new(0, 0), new(D, 0), new(D, h), new(0, h), -t);
        if (endB) W.Face(P(a1, rIn, 0), P(a1, rOut, 0), P(a1, rOut, h), P(a1, rIn, h), new(0, 0), new(D, 0), new(D, h), new(0, h), t);
        if (nosing)   // the seat's front edge: a rounded lip that throws a line of shadow on the riser
        {
            var e0 = P(a0, rIn, h); var e1 = P(a1, rIn, h); var dd = e1 - e0;
            k.Trim.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-dd.Z, dd.X)) * Basis.FromScale(new Vector3(dd.Length() + 0.01f, 0.035f, 0.06f)), (e0 + e1) / 2 - outw.Normalized() * 0.01f + Vector3.Up * 0.005f));
        }
        var R = k.Roofs; R.Tint = tint * 1.05f; R.Info = new Color(Rf(k.R, 0, 90), top, 0, 0);
        R.Face(P(a0, rIn, h), P(a1, rIn, h), P(a1, rOut, h), P(a0, rOut, h), new(0, 0), new(L, 0), new(Lo, D), new(0, D), Vector3.Up);
    }

    /// A crenellated curtain wall along the ring from a0 to a1.
    void CWallRing(CCity k, Vector2 rr, float a0, float a1, float h, float th, Color tint, int style = 0, float floors = 0)
    {
        int n = (int)((a1 - a0) / 0.05f);
        for (int i = 0; i < n; i++)
        {
            float aa = a0 + (a1 - a0) * i / n, ab = a0 + (a1 - a0) * (i + 1) / n;
            CWedge(k, aa, ab, rr - Vector2.One * th / 2, rr + Vector2.One * th / 2, h, tint, i == 0, i == n - 1, style, floors > 0 ? new Vector2(0.26f, h / 1.3f) : null, floors);
            var m = SE((aa + ab) / 2, rr.X, rr.Y); var t = SE(ab, rr.X, rr.Y) - SE(aa, rr.X, rr.Y);
            if (i % 2 == 0) k.Trim.Add(new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-t.Y, t.X)) * Basis.FromScale(new Vector3(MathF.Min(t.Length(), 0.14f), 0.09f, th + 0.03f)), new(m.X, h + 0.045f, m.Y)));
        }
    }

    /// A bush: a few leaf clumps of different sizes.
    static void CBush(CCity k, Vector3 p, float s)
    {
        var r = k.R; int n = r.Next(3, 7);
        for (int i = 0; i < n; i++)
        {
            float cr = Rf(r, 0.05f, 0.11f) * s;
            (r.NextDouble() < 0.5 ? k.Leaf : k.Leaf2).Add(CBox(p + new Vector3(Rf(r, -0.12f, 0.12f) * s, cr * 0.6f, Rf(r, -0.1f, 0.1f) * s), new Vector3(cr * 2, cr * 1.6f, cr * 2)));
        }
    }

    /// Fills the land: n things where `free` says, made by `put`.
    static void CScatter(CCity k, int n, Func<float, float, bool> free, Action<Vector3> put, float xr = 10.5f, float z0 = -9.5f, float z1 = 7.5f)
    {
        for (int i = 0, tries = 0; i < n && tries < n * 40; tries++)
        {
            float x = Rf(k.R, -xr, xr), z = Rf(k.R, z0, z1);
            if (!free(x, z)) continue;
            put(new Vector3(x, 0, z)); i++;
        }
    }

    /// A fountain: a round basin of water, a pedestal, an upper bowl.
    static void CFountain(CCity k, Vector3 p, float rad)
    {
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.06f, new(rad * 2, 0.12f, rad * 2)));
        k.Pool.Add(CBox(p + Vector3.Up * 0.125f, new(rad * 1.8f, 0.01f, rad * 1.8f)));
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.25f, new(0.08f, 0.5f, 0.08f)));
        k.TrimCyl.Add(CBox(p + Vector3.Up * 0.45f, new(rad * 0.8f, 0.05f, rad * 0.8f)));
        k.Pool.Add(CBox(p + Vector3.Up * 0.48f, new(rad * 0.7f, 0.01f, rad * 0.7f)));
    }

    /// A stone bridge along x from x0 to x1 at z: arcaded sides, a deck, parapets.
    static void CBridge(CCity k, float x0, float x1, float z, float w, float h, Color tint, int arches)
    {
        var W = k.Walls; W.Tint = tint;
        float L = x1 - x0;
        W.Lay = new(L / arches, h / 1.3f); W.Info = new Color(Rf(k.R, 0, 90), 2, 0, 1);
        CWall(W, new(x0, 0, z + w / 2), new(x1, 0, z + w / 2), 0, h, Vector3.Back);
        CWall(W, new(x1, 0, z - w / 2), new(x0, 0, z - w / 2), 0, h, Vector3.Forward);
        k.Trim.Add(CBox(new((x0 + x1) / 2, h + 0.02f, z), new(L, 0.04f, w + 0.04f)));
        foreach (int sd in new[] { -1, 1 }) k.Trim.Add(CBox(new((x0 + x1) / 2, h + 0.08f, z + sd * (w / 2)), new(L, 0.1f, 0.035f)));
    }

    // ---------------------------------------------------------------- Golden Castle of Stromberg (refs 18, 20)

    /// The courtyard of a golden castle: gold flagstones round the table, a crenellated curtain wall with blue-roofed
    /// towers round three sides, the palace and its great keep on your left, a gothic wing behind; outside, a river
    /// with a stone bridge on the right, formal gardens with hedges and fountains in front, woods all round.
    void CGoldenCastle(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Day = true, LitScale = 0.15f, TrimColor = "#e2c47a" };
        var grp = W3Group(new Vector3(0, CG, 0));
        var gold = Hx("#d2a852"); var gold2 = Hx("#c09444"); var blue = Hx("#2c4c9c"); var red = Hx("#c83030");
        var ell = new Vector2(4.35f, 3.15f); var wr = new Vector2(4.7f, 3.5f);
        const float gap = 0.42f;
        float a0 = Mathf.Pi / 2 + gap, a1 = Mathf.Pi / 2 + Mathf.Tau - gap;
        CWallRing(k, wr, a0, a1, 0.62f, 0.24f, gold2, 1, 1);
        // the wall's inner face: a string course, banners hanging between the towers, gold lanterns on brackets
        for (int i = 0; i < 60; i++)
        {
            float a = Mathf.Lerp(a0, a1, (i + 0.5f) / 60f);
            var q = SE(a, wr.X - 0.13f, wr.Y - 0.13f); var t = SE(a + 0.01f, wr.X, wr.Y) - SE(a - 0.01f, wr.X, wr.Y);
            float yaw = MathF.Atan2(-t.Y, t.X);
            k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.5f, 0.03f, 0.03f)), new(q.X, 0.42f, q.Y)));
            if (i % 3 == 1) k.Fin.Add((new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.14f, 0.3f, 0.01f)), new(q.X, 0.24f, q.Y)), i % 2 == 0 ? red : blue));
            if (i % 3 == 1) k.GoldPin.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(0.12f, 0.03f, 0.03f)), new(q.X, 0.4f, q.Y)));
        }
        // round the courtyard: clipped cone topiaries in gold planters, gold lamp posts
        for (int i = 0; i < 16; i++)
        {
            float a = -Mathf.Pi + Mathf.Tau * (i + 0.5f) / 16;
            if (AD(a, Mathf.Pi / 2) < 0.5f) continue;
            var q = SE(a, ell.X + 0.15f, ell.Y + 0.15f);
            if (i % 2 == 0)
            {
                k.Trim.Add(CBox(new(q.X, 0.06f, q.Y), new(0.18f, 0.12f, 0.18f)));
                for (int l = 0; l < 4; l++) k.Leaf2.Add(CBox(new(q.X, 0.16f + l * 0.09f, q.Y), Vector3.One * (0.16f - l * 0.035f)));
            }
            else
            {
                k.Posts.Add(CBox(new(q.X, 0.25f, q.Y), new(0.02f, 0.5f, 0.02f)));
                k.GoldPin.Add(CBox(new(q.X, 0.52f, q.Y), new(0.07f, 0.09f, 0.07f)));
                k.LightsC.Add((new Vector3(q.X, 0.55f, q.Y), Hx("#ffd080")));
            }
        }
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / 10f);
            var q = SE(a, wr.X, wr.Y);
            bool gate = i == 0 || i == 10;
            if (AD(a, Mathf.Pi) < 0.3f) continue;   // the palace stands there
            CRoundTower(k, q.X, q.Y, gate ? 0.36f : 0.28f, gate ? 1.15f : 0.95f, gold, blue, 1, gate ? 0.75f : 0.6f, r.NextDouble() < 0.5 ? blue : red);
        }
        // the palace on your left, its keep behind it, spired towers beside
        CHouse(k, -6.9f, -2.3f, -4.95f, 0.5f, 4, 1, 0, false, gold, blue, 0, false, 2);
        for (float z = -2.3f; z <= 0.5f; z += 0.35f) k.GoldPin.Add(new Transform3D(Basis.FromScale(new Vector3(0.05f, 0.18f, 0.05f)), new(-5.93f, 1.29f + 0.98f * 0.95f + 0.08f, z)));
        CKeep(k, -6.5f, -3.0f, 1.3f, gold, blue, 1, red);
        CRoundTower(k, -5.0f, 1.0f, 0.3f, 1.7f, gold, blue, 1, 0.8f, blue);
        CRoundTower(k, -5.0f, -2.6f, 0.3f, 1.9f, gold, blue, 1, 0.85f, red);
        CRoundTower(k, -7.2f, 0.9f, 0.26f, 1.4f, gold2, blue, 1, 0.7f, red);
        // a broad stair from the courtyard to the palace
        
        // the gothic wing behind the courtyard, a tall spire in its middle
        CHouse(k, -3.6f, -5.2f, 3.6f, -3.95f, 4, 1, 0, true, gold, blue, 0, false, 0);
        CRoundTower(k, 0, -4.2f, 0.42f, 2.4f, gold, blue, 1, 1.1f, blue);
        // the river on the right, its rocky banks, the bridge from the right gate
        var riv = new List<Vector2>(); for (float z = -10; z <= 8.5f; z += 0.25f) riv.Add(new(6.3f + MathF.Sin(z * 0.5f) * 0.45f, z));
        CRibbon(riv, 1.2f, LG + 0.012f, CRiverMat("#1c5486", "#4a9ec6"));
        for (int i = 0; i < riv.Count; i++) foreach (int sd in new[] { -1, 1 }) if (r.NextDouble() < 0.6) k.Rock.Add(CBox(new(riv[i].X + sd * Rf(r, 0.58f, 0.7f), 0.03f, riv[i].Y + Rf(r, -0.1f, 0.1f)), new Vector3(Rf(r, 0.1f, 0.22f), Rf(r, 0.07f, 0.14f), Rf(r, 0.1f, 0.2f))));
        CBridge(k, 4.85f, 7.7f, 0.2f, 0.42f, 0.34f, gold2, 3);
        // the gardens in front: a path from the gate, hedged parterres with flower beds, two fountains
        CRibbon(CWind(new(0, 3.3f), new(0.2f, 9f), 0.15f, 1), 1.3f, LG + 0.01f, CPathMat("#d8c08a"));
        foreach (int sd in new[] { -1, 1 })
        {
            float xa = sd * 1.1f, xb = sd * 4.4f;
            float lo = MathF.Min(xa, xb), hi = MathF.Max(xa, xb);
            for (float x = lo; x <= hi; x += 0.08f) { CHedge(k, new Vector3(x, 0, 4.1f), 0.05f, true); CHedge(k, new Vector3(x, 0, 6.3f), 0.05f, true); }
            foreach (float x in new[] { lo, hi, (lo + hi) / 2 }) for (float z = 4.1f; z <= 6.3f; z += 0.08f) CHedge(k, new Vector3(x, 0, z), 0.05f, false);
            for (float x = lo + 0.25f; x < hi - 0.15f; x += 0.2f) for (float z = 4.3f; z < 6.15f; z += 0.2f)
                    if (MathF.Abs(x - (lo + hi) / 2) > 0.18f && new Vector2(x - sd * 2.75f, z - 5.2f).Length() > 0.6f) k.Flower.Add(CBox(new(x, 0.025f, z), new(0.13f, 0.05f, 0.13f)));
            CFountain(k, new Vector3(sd * 2.75f, 0, 5.2f), 0.42f);
        }
        // woods round everything
        bool Free(float x, float z) => SEd(x, z, wr.X + 0.55f, wr.Y + 0.55f) > 1 && MathF.Abs(x - (6.3f + MathF.Sin(z * 0.5f) * 0.45f)) > 0.85f && !(z > 3.8f && z < 6.6f && MathF.Abs(x) < 4.7f) && !(MathF.Abs(x) < 0.9f && z > 3.2f) && !(x < -4.7f && x > -7.7f && z > -4.1f && z < 1.4f) && !(z < -3.7f && MathF.Abs(x) < 3.9f);
        CScatter(k, 260, Free, p => { if (r.NextDouble() < 0.8) CTree(k, p, Rf(r, 1.5f, 2.3f), r.NextDouble() < 0.35 ? 1 : 0); else CBush(k, p, 1.3f); });
        CCommit(k, grp, Hx("#ffe0a0"));
        CLand(3, "#6e8c3a", 4, "#caa860", ell, 4, "#bf9e58");
    }

    // ---------------------------------------------------------------- Ancient City - Rainbow Ruins (refs 13, 14)

    /// A Roman theatre gone to ruin in the hills: the table sits on its worn flagstone floor; five rows of stone seats
    /// rise round it from the ground, broken away in places and overgrown, stair aisles cut through them, the
    /// fragments of an arcade round the top; three tall columns stand on the left of the floor; beyond, the ruined
    /// city among olive trees and cypresses: standing arches, fallen columns, low walls, dirt paths; a rainbow over
    /// the ruins on the right.
    void CRuins(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Day = true, LitScale = 0, TrimColor = "#bba985" };
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f);
        string[] sand = { "#b6a27c", "#a8946c", "#bfad88", "#9e8a64" };
        const int rows = 5, segs = 150; const float dep = 0.27f, rise = 0.12f, in0 = 0.1f;
        float A(int j) => -Mathf.Pi + Mathf.Tau * j / segs;
        bool Gap(float a) => AD(a, Mathf.Pi / 2) < 0.36f || AD(a, 0) < 0.05f || AD(a, Mathf.Pi) < 0.05f || AD(a, -Mathf.Pi / 2) < 0.05f;
        var H = new float[rows, segs];
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < segs; j++)
            {
                float a = A(j) + Mathf.Pi / segs;
                float n = W3Fbm(a * 2.3f + 4, 1.7f);
                H[i, j] = Gap(a) || (i >= 2 && n < 0.3f + (i - 2) * 0.07f) ? 0 : rise * (i + 1);
            }
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < segs; j++)
            {
                float a = A(j) + Mathf.Pi / segs;
                var rIn = ell + Vector2.One * (in0 + i * dep); var rOut = rIn + Vector2.One * dep;
                if (H[i, j] > 0)
                {
                    bool ea = H[i, (j - 1 + segs) % segs] != H[i, j], eb = H[i, (j + 1) % segs] != H[i, j];
                    CWedge(k, A(j), A(j + 1), rIn, rOut, H[i, j] - (W3H(i, j) < 0.12f ? 0.04f : 0), Hx(sand[(int)(W3H(j, i) * 3.99f)]), ea, eb, 4, null, 0, 4, true);
                    if (W3H(i * 7, j * 3) < 0.04f) CBush(k, new Vector3(SE(a, rIn.X + dep / 2, rIn.Y + dep / 2).X, H[i, j], SE(a, rIn.X + dep / 2, rIn.Y + dep / 2).Y), 0.6f);
                }
                else if (!Gap(a) && W3H(i * 5, j) < 0.25f)
                {
                    var q = SE(a, rIn.X + dep / 2, rIn.Y + dep / 2);
                    if (W3H(i, j * 3) < 0.5f) CBush(k, new Vector3(q.X, 0, q.Y), 1.0f); else CRubble(k, new Vector3(q.X, 0, q.Y));
                }
            }
        // stairs down the aisles
        foreach (float c in new[] { 0f, Mathf.Pi, -Mathf.Pi / 2 })
            for (int i = 0; i < rows; i++)
            {
                var q = SE(c, ell.X + in0 + (i + 0.5f) * dep, ell.Y + in0 + (i + 0.5f) * dep);
                bool alongX = MathF.Abs(MathF.Cos(c)) > 0.5f;
                foreach (float hh in new[] { rise * (i + 0.5f), rise * (i + 1f) })   // two steps per row
                {
                    float off = hh == rise * (i + 1f) ? dep * 0.25f : -dep * 0.25f;
                    var qq = SE(c, ell.X + in0 + (i + 0.5f) * dep + off, ell.Y + in0 + (i + 0.5f) * dep + off);
                    k.Trim.Add(CBox(new(qq.X, hh / 2, qq.Y), alongX ? new(dep / 2, hh, 0.22f) : new(0.22f, hh, dep / 2)));
                }
            }
        // the arcade round the top, standing in fragments
        var ra = ell + Vector2.One * (in0 + rows * dep + 0.08f);
        for (int j = 0; j < segs; j += 2)
        {
            float a = A(j) + Mathf.Pi / segs;
            if (Gap(a) || W3Fbm(a * 1.6f, 9) < 0.5f) continue;
            CWedge(k, A(j), A(j + 2), ra, ra + Vector2.One * 0.16f, 0.9f - W3H(j, 3) * 0.3f, Hx("#a8946c"), true, true, 2, new Vector2(0.36f, 0.9f / 1.3f), 1);
        }
        // three tall columns on the left of the floor (the card's landmark), one broken
        foreach (var (a, br) in new[] { (Mathf.Pi - 0.34f, false), (Mathf.Pi + 0.02f, false), (Mathf.Pi + 0.36f, true) })
        {
            var q = SE(a, ell.X * 0.97f, ell.Y * 0.97f);
            CColumn(k, new Vector3(q.X, 0, q.Y), 2.5f, 0.12f, br);
        }
        // paths out through the gaps
        var path = CPathMat("#bba67e");
        CRibbon(CWind(new(0, ell.Y + 0.2f), new(0.5f, 9f), 0.3f, 2), 0.9f, LG + 0.01f, path);
        CRibbon(CWind(new(-ell.X - 1.4f, 0), new(-11f, 0.8f), 0.3f, 3), 0.7f, LG + 0.01f, path);
        CRibbon(CWind(new(ell.X + 1.4f, 0), new(11f, -0.6f), 0.3f, 4), 0.7f, LG + 0.01f, path);
        CRibbon(CWind(new(0, -ell.Y - 1.4f), new(-0.6f, -10f), 0.3f, 5), 0.7f, LG + 0.01f, path);
        // the ruined city: arches, fallen and standing columns, low walls, olives and cypresses, bushes
        var ro = ell + Vector2.One * (in0 + rows * dep + 0.5f);
        bool Free(float x, float z) => SEd(x, z, ro.X, ro.Y) > 1 && MathF.Abs(x) > 0.6f && MathF.Abs(z) > 0.45f;
        CScatter(k, 9, Free, p => CArchF(k, p, r.NextDouble() < 0.5, Hx(sand[r.Next(4)])));
        CScatter(k, 26, Free, p => CColumn(k, p, Rf(r, 0.8f, 1.8f), 0.09f, r.NextDouble() < 0.7));
        CScatter(k, 22, Free, p => { float w = Rf(r, 0.4f, 1.1f); bool ax = r.NextDouble() < 0.5; CBlock(k.Walls, p.X, p.Z, p.X + (ax ? w : 0.16f), p.Z + (ax ? 0.16f : w), 0, Rf(r, 0.12f, 0.5f), Hx(sand[r.Next(4)]), Rf(r, 0, 90), 4); });
        CScatter(k, 30, Free, p => CRubble(k, p));
        CScatter(k, 110, Free, p => CTree(k, p, Rf(r, 1.4f, 2.2f), r.NextDouble() < 0.4 ? 1 : 0));
        CScatter(k, 170, Free, p => CBush(k, p, Rf(r, 0.9f, 1.6f)));
        CCommit(k, grp, Hx("#ffe0a0"));
        CLand(3, "#7d8d3e", 4, "#bca67e", ell, 4, "#ae9870");
        // the rainbow, upright and facing you over the right side
        var rainbow = Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never, shadows_disabled;
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  float rr = length(lp.xz);
  float t = clamp((rr - 3.0) / 0.45, 0.0, 1.0);
  vec3 h = clamp(abs(fract(t * 0.85 + vec3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
  ALBEDO = h * 0.8 * smoothstep(0.0, 0.18, t) * smoothstep(1.0, 0.82, t);
}");
        var rb = Tmp(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 3.0f, OuterRadius = 3.45f, Rings = 72, RingSegments = 6 }, MaterialOverride = rainbow, Position = new Vector3(4.6f, LG - 0.9f, -1.2f), RotationDegrees = new Vector3(0, 0, 50), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        rb.Visible = false; After(2.2, () => { if (IsInstanceValid(rb)) rb.Visible = true; });
    }

    /// A standing arch: two piers and its voussoirs (the top ones fallen sometimes).
    void CArchF(CCity k, Vector3 c, bool alongX, Color tint)
    {
        var r = k.R; float span = 0.6f, ph = 0.6f, pw = 0.18f;
        foreach (int sd in new[] { -1, 1 })
        {
            var p = c + (alongX ? new Vector3(sd * (span / 2 + pw / 2), 0, 0) : new Vector3(0, 0, sd * (span / 2 + pw / 2)));
            CBlock(k.Walls, p.X - pw / 2, p.Z - pw / 2, p.X + pw / 2, p.Z + pw / 2, 0, ph, tint, Rf(r, 0, 90), 4);
        }
        float rad = span / 2 + pw / 2;
        for (int i = 0; i <= 8; i++)
        {
            if (i > 5 && r.NextDouble() < 0.5) continue;
            float a = Mathf.Pi * i / 8f;
            var o = alongX ? new Vector3(MathF.Cos(a) * rad, ph + MathF.Sin(a) * rad, 0) : new Vector3(0, ph + MathF.Sin(a) * rad, MathF.Cos(a) * rad);
            var b = alongX ? new Basis(Vector3.Back, a) * Basis.FromScale(new Vector3(0.2f, 0.15f, pw)) : new Basis(Vector3.Right, -a) * Basis.FromScale(new Vector3(pw, 0.15f, 0.2f));
            k.Trim.Add(new Transform3D(b, c + o));
        }
    }

    // ---------------------------------------------------------------- Toon Kingdom (refs 21-23)

    /// Toon Kingdom (refs 22, 23): a cartoon village round a lawn. Everything is cartoon-shaped, not a real village
    /// with a filter: chunky wonky cottages with tall candy-coloured roofs and crooked chimneys, a big face on every
    /// front (window eyes, a door mouth, rosy cheeks) looking at you, puffy ball trees, toadstools, lollipops, a
    /// smiling toon castle on your left, a river with wooden bridges; flat cel shading and ink outlines on it all.
    void CToonKingdom(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, Toon = true, Day = true, LitScale = 0, TrimColor = "#fffaf0" };
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.35f, 3.15f);
        var path = CToonPathMat("#f4dc9c");
        var ring = new List<Vector2>(); for (int i = 0; i < 140; i++) ring.Add(SE(i * Mathf.Tau / 140, ell.X + 0.32f, ell.Y + 0.32f));
        CRibbon(ring, 0.62f, LG + 0.01f, path, true);
        CRibbon(CWind(new(0, ell.Y + 0.5f), new(0.4f, 9f), 0.4f, 1), 0.6f, LG + 0.011f, path);
        CRibbon(CWind(new(-ell.X - 0.5f, 1.3f), new(-11f, 2.0f), 0.4f, 2), 0.55f, LG + 0.011f, path);
        CRibbon(CWind(new(ell.X + 0.5f, -0.6f), new(11f, -1.2f), 0.4f, 3), 0.55f, LG + 0.011f, path);
        CRibbon(CWind(new(1.2f, -ell.Y - 0.5f), new(0.5f, -10f), 0.4f, 4), 0.55f, LG + 0.011f, path);
        string[] walls = { "#fff3c4", "#ffd6cc", "#d6eeff", "#e4fbc8", "#ffe2b0", "#f1dcff", "#fffbe8" };
        string[] roofs = { "#f2403a", "#2f6cf0", "#ffaa18", "#9a46f0", "#22c060", "#f0508e", "#18b8d8" };
        var houses = new List<Vector2>();
        for (float a = -Mathf.Pi; a < Mathf.Pi; a += 0.3f)
        {
            float aa = a + Rf(r, -0.05f, 0.05f);
            if (AD(aa, Mathf.Pi / 2) < 0.2f || AD(aa, Mathf.Pi - 0.05f) < 0.5f || AD(aa, -0.1f) < 0.16f || AD(aa, -Mathf.Pi / 2 + 0.25f) < 0.16f) continue;
            var q = SE(aa, ell.X + 1.1f + Rf(r, 0, 0.3f), ell.Y + 1.0f + Rf(r, 0, 0.25f));
            if (q.Y > 3.3f) continue;
            CToonHouse(k, new Vector3(q.X, 0, q.Y), Hx(walls[r.Next(walls.Length)]), Hx(roofs[r.Next(roofs.Length)]), q.Y > 2.6f);
            houses.Add(q);
        }
        CToonCastle(k, new Vector3(-6.3f, 0, -0.6f));
        // the river on the right, wooden bridges where the paths cross it
        var riv = new List<Vector2>(); for (float z = -10; z <= 8.5f; z += 0.25f) riv.Add(new(7.6f + MathF.Sin(z * 0.6f) * 0.5f, z));
        CRibbon(riv, 0.95f, LG + 0.013f, CToonRiverMat());
        foreach (var z in new[] { -1.2f, 4.5f })
        {
            float x = 7.6f + MathF.Sin(z * 0.6f) * 0.5f;
            for (int i = -3; i <= 3; i++) k.ToonBox.Add((new Transform3D(Basis.FromScale(new Vector3(0.16f, 0.06f, 0.55f)), new(x + i * 0.17f, 0.14f - MathF.Abs(i) * 0.03f, z)), Hx(i % 2 == 0 ? "#b07440" : "#c4864e")));
            foreach (int sd in new[] { -1, 1 }) for (int i = -3; i <= 3; i++) k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.04f, 0.2f, 0.04f)), new(x + i * 0.17f, 0.24f - MathF.Abs(i) * 0.03f, z + sd * 0.26f)), Hx("#8a5430")));
        }
        CFountain(k, new Vector3(-2.7f, 0, 4.9f), 0.4f);
        // puffy trees, toadstools, lollipops, bushes in every gap
        bool Free(float x, float z)
        {
            if (SEd(x, z, ell.X + 0.72f, ell.Y + 0.72f) < 1) return false;
            if (MathF.Abs(x - (7.6f + MathF.Sin(z * 0.6f) * 0.5f)) < 0.72f) return false;
            if (x < -5.2f && x > -7.6f && z > -1.9f && z < 0.8f) return false;
            foreach (var h in houses) if ((h - new Vector2(x, z)).Length() < 0.72f) return false;
            return true;
        }
        string[] puffs = { "#ff7ab8", "#ffa63a", "#b07aff", "#ffd84a", "#6cd0ff", "#4cc84a", "#6ee0b0", "#4cc84a", "#3cb84a" };
        CScatter(k, 240, Free, p =>
        {
            double q = r.NextDouble();
            if (p.Z > 3.9f) { if (q < 0.4) CToonShroom(k, p, Rf(r, 0.7f, 1.0f)); else if (q < 0.6) CLolly(k, p, 0.7f); else CToonBush(k, p, Hx(puffs[r.Next(puffs.Length)])); return; }   // in front of you: low things
            if (q < 0.5) CToonTree(k, p, Rf(r, 0.9f, 1.3f), Hx(puffs[r.Next(puffs.Length)]));
            else if (q < 0.65) CLolly(k, p, Rf(r, 0.8f, 1.2f));
            else if (q < 0.8) CToonShroom(k, p, Rf(r, 0.7f, 1.2f));
            else CToonBush(k, p, Hx(puffs[5 + r.Next(4)]));
        }, 9f, -7f, 7f);
        CCommit(k, grp, Hx("#ffe8b0"));
        CLand(10, "#58c43a", 10, "#78d652", ell, 10, "#64c044");
    }

    /// A cartoon cottage at p: a chunky body leaning a little, a tall gable roof with an overhang, a crooked chimney,
    /// flower boxes, a round attic window, and its face on the front (toward you).
    static void CToonHouse(CCity k, Vector3 p, Color wall, Color roof, bool low)
    {
        var r = k.R;
        float w = Rf(r, 0.78f, 0.98f), d = Rf(r, 0.6f, 0.75f), h = low ? Rf(r, 0.55f, 0.65f) : Rf(r, 0.7f, 0.92f), rh = Rf(r, 0.48f, 0.72f);
        var B = new Basis(Vector3.Back, Rf(r, -0.05f, 0.05f));
        Transform3D T(Vector3 off, Vector3 size, Basis? extra = null) => new(B * (extra ?? Basis.Identity) * Basis.FromScale(size), p + B * off);
        if (r.NextDouble() < 0.28)   // a round cottage with a witch-hat roof
        {
            k.ToonCyl.Add((T(new(0, h / 2, 0), new(w, h, w)), wall));
            k.ToonCyl.Add((T(new(0, 0.04f, 0), new(w + 0.04f, 0.08f, w + 0.04f)), wall.Darkened(0.25f)));
            k.ToonCone.Add((T(new(0, h + rh * 0.6f, 0), new(w * 1.3f, rh * 1.25f, w * 1.3f), new Basis(Vector3.Back, Rf(r, -0.12f, 0.12f))), roof));
            k.Face.Add(T(new(0, h * 0.46f, w / 2 + 0.006f), new(w * 0.72f, h * 0.86f, 1)));
            return;
        }
        k.ToonBox.Add((T(new(0, h / 2, 0), new(w, h, d)), wall));
        k.ToonBox.Add((T(new(0, 0.04f, 0), new(w + 0.03f, 0.08f, d + 0.03f)), wall.Darkened(0.25f)));
        k.ToonPrism.Add((T(new(0, h + rh / 2 - 0.02f, 0), new(w * 1.22f, rh, d * 1.18f)), roof));
        k.ToonBall.Add((T(new(0, h + rh * 0.3f, d * 0.6f), new(0.14f, 0.14f, 0.04f)), Hx("#fffbe8")));   // the round attic window
        k.ToonBall.Add((T(new(0, h + rh * 0.3f, d * 0.6f + 0.012f), new(0.09f, 0.09f, 0.03f)), Hx("#7cc8f0")));
        float cx = Rf(r, -0.25f, 0.25f) * w;
        k.ToonBox.Add((T(new(cx, h + rh * 0.62f, -d * 0.1f), new(0.11f, 0.34f, 0.11f), new Basis(Vector3.Back, Rf(r, -0.25f, 0.25f))), Hx("#c85a3a")));
        k.ToonBox.Add((T(new(cx, h + rh * 0.62f + 0.18f, -d * 0.1f), new(0.14f, 0.05f, 0.14f), new Basis(Vector3.Back, Rf(r, -0.25f, 0.25f))), Hx("#5a3a30")));
        foreach (int sd in new[] { -1, 1 })   // flower beds either side of the door
            for (int i = 0; i < 3; i++) k.ToonBall.Add((T(new(sd * w * (0.2f + i * 0.09f), 0.05f, d / 2 + 0.08f), Vector3.One * 0.08f), Hx(i == 1 ? "#ffd84a" : i == 0 ? "#ff5a8a" : "#b07aff")));
        k.Face.Add(T(new(0, h * 0.47f, d / 2 + 0.006f), new(w * 0.9f, h * 0.88f, 1)));
    }

    /// The toon castle: a keep with a big smiling face (its gate the mouth), battlements, four round towers with red
    /// witch-hat roofs and pennants, a tall middle tower.
    static void CToonCastle(CCity k, Vector3 c)
    {
        var white = Hx("#f8f4ea"); var red = Hx("#f2403a"); var gold = Hx("#ffd84a"); var blue = Hx("#2f6cf0");
        k.ToonBox.Add((new Transform3D(Basis.FromScale(new Vector3(1.3f, 1.2f, 1.0f)), c + new Vector3(0, 0.6f, 0)), white));
        k.Face.Add(new Transform3D(Basis.FromScale(new Vector3(1.15f, 1.05f, 1)), c + new Vector3(0, 0.55f, 0.506f)));
        for (int i = 0; i < 6; i++) foreach (float z in new[] { -0.45f, 0.45f }) k.ToonBox.Add((new Transform3D(Basis.FromScale(new Vector3(0.14f, 0.16f, 0.12f)), c + new Vector3(-0.55f + i * 0.22f, 1.28f, z)), white));
        foreach (var (dx, dz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var tp = c + new Vector3(dx * 0.68f, 0, dz * 0.52f);
            float th = dz < 0 ? 1.75f : 1.5f;
            k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.48f, th, 0.48f)), tp + Vector3.Up * th / 2), white));
            k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.56f, 0.1f, 0.56f)), tp + Vector3.Up * (th + 0.03f)), white));
            k.ToonCone.Add((new Transform3D(Basis.FromScale(new Vector3(0.62f, 0.75f, 0.62f)), tp + Vector3.Up * (th + 0.45f)), red));
            k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.02f, 0.3f, 0.02f)), tp + Vector3.Up * (th + 0.95f)), Hx("#6a4a30")));
            k.ToonBox.Add((new Transform3D(Basis.FromScale(new Vector3(0.2f, 0.12f, 0.02f)), tp + new Vector3(0.1f, th + 1.03f, 0)), dx < 0 ? gold : blue));
            k.ToonBall.Add((new Transform3D(Basis.FromScale(new Vector3(0.14f, 0.2f, 0.04f)), tp + new Vector3(0, th * 0.6f, 0.245f)), Hx("#7cc8f0")));
        }
        k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.5f, 1.0f, 0.5f)), c + new Vector3(0, 1.7f, -0.15f)), white));
        k.ToonCone.Add((new Transform3D(Basis.FromScale(new Vector3(0.66f, 0.9f, 0.66f)), c + new Vector3(0, 2.62f, -0.15f)), red));
        k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.02f, 0.4f, 0.02f)), c + new Vector3(0, 3.2f, -0.15f)), Hx("#6a4a30")));
        k.ToonBox.Add((new Transform3D(Basis.FromScale(new Vector3(0.3f, 0.16f, 0.02f)), c + new Vector3(0.15f, 3.3f, -0.15f)), red));
    }

    /// A puffy cartoon tree: a short trunk and three or four overlapping balls.
    static void CToonTree(CCity k, Vector3 p, float s, Color col)
    {
        var r = k.R;
        k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.07f, 0.32f, 0.07f) * s), p + Vector3.Up * 0.16f * s), Hx("#9a6236")));
        int n = r.Next(3, 5);
        for (int i = 0; i < n; i++)
        {
            float rad = Rf(r, 0.17f, 0.24f) * s;
            var o = new Vector3(Rf(r, -0.12f, 0.12f), Rf(r, 0.38f, 0.55f), Rf(r, -0.1f, 0.1f)) * s;
            k.ToonBall.Add((new Transform3D(Basis.FromScale(Vector3.One * rad * 2), p + o), i == 0 ? col : i % 2 == 0 ? col.Lightened(0.12f) : col.Darkened(0.1f)));
        }
    }

    static void CToonBush(CCity k, Vector3 p, Color col)
    {
        var r = k.R;
        for (int i = 0; i < 3; i++) k.ToonBall.Add((new Transform3D(Basis.FromScale(new Vector3(1f, 0.8f, 1f) * Rf(r, 0.16f, 0.24f)), p + new Vector3(Rf(r, -0.1f, 0.1f), 0.07f, Rf(r, -0.08f, 0.08f))), i == 1 ? col.Lightened(0.1f) : col));
    }

    /// A toadstool: a white stem, a red cap with white spots.
    static void CToonShroom(CCity k, Vector3 p, float s)
    {
        var r = k.R;
        k.ToonCyl.Add((new Transform3D(Basis.FromScale(new Vector3(0.08f, 0.16f, 0.08f) * s), p + Vector3.Up * 0.08f * s), Hx("#fff6e4")));
        var cap = p + Vector3.Up * 0.17f * s;
        k.ToonBall.Add((new Transform3D(Basis.FromScale(new Vector3(0.28f, 0.16f, 0.28f) * s), cap), Hx(r.NextDouble() < 0.7 ? "#f2403a" : "#ffaa18")));
        for (int i = 0; i < 4; i++) { float a = i * Mathf.Tau / 4 + Rf(r, 0, 1); k.ToonBall.Add((new Transform3D(Basis.FromScale(Vector3.One * 0.045f * s), cap + new Vector3(MathF.Cos(a) * 0.08f, 0.055f, MathF.Sin(a) * 0.08f) * s), Hx("#ffffff"))); }
    }

    /// The face on a cottage's front: two big window eyes (white, ink outline, pupils with a shine, brows), a smiling
    /// mouth over a round-topped door, rosy cheeks. Drawn flat, ink-outlined, the wall shows round it.
    const string CToonFaceShader = @"shader_type spatial;
render_mode unshaded, cull_disabled;
void fragment() {
  vec2 p = UV * 2.0 - 1.0; p.y = -p.y;
  float hit = 0.0; vec3 c = vec3(0.0);
  for (int i = 0; i < 2; i++) {
    float s = i == 0 ? -1.0 : 1.0;
    vec2 e = (p - vec2(s * 0.4, 0.28)) / vec2(0.26, 0.3);
    float d = length(e);
    if (d < 1.0) { hit = 1.0; c = d > 0.84 ? vec3(0.1, 0.07, 0.09) : vec3(1.0); }
    vec2 pp = (p - vec2(s * 0.4 + 0.05, 0.22)) / vec2(0.11, 0.13);
    if (d < 0.84 && length(pp) < 1.0) c = vec3(0.08, 0.06, 0.1);
    if (d < 0.84 && length((p - vec2(s * 0.4 + 0.08, 0.27)) / 0.04) < 1.0) c = vec3(1.0);
    float by = 0.66 + 0.04 * (1.0 - pow((p.x - s * 0.4) / 0.24, 2.0));
    if (abs(p.x - s * 0.4) < 0.22 && abs(p.y - by - s * (p.x - s * 0.4) * 0.15) < 0.035) { hit = 1.0; c = vec3(0.1, 0.07, 0.09); }
    if (length((p - vec2(s * 0.7, -0.08)) / vec2(0.14, 0.09)) < 1.0) { hit = 1.0; c = vec3(1.0, 0.55, 0.6); }
  }
  // the mouth: a wide smile
  float mx = p.x / 0.42;
  float my = -0.12 - 0.16 * (1.0 - mx * mx);
  if (abs(mx) < 1.0 && abs(p.y - my) < 0.04) { hit = 1.0; c = vec3(0.1, 0.07, 0.09); }
  // the door under it: round-topped, wooden, ink outline, a gold knob
  vec2 dq = p - vec2(0.0, -0.72);
  float dd = dq.y > 0.0 ? length(dq / vec2(0.2, 0.3)) : abs(dq.x) / 0.2;
  if (p.y > -1.0 && dd < 1.0) { hit = 1.0; c = dd > 0.82 ? vec3(0.1, 0.07, 0.09) : vec3(0.62, 0.36, 0.18) * (0.9 + 0.1 * step(0.5, fract(p.x * 12.0))); if (length(p - vec2(0.1, -0.78)) < 0.035) c = vec3(1.0, 0.82, 0.2); }
  if (hit < 0.5) discard;
  ALBEDO = c;
}";

    ShaderMaterial CToonPathMat(string col) => Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
uniform vec3 col : source_color;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  if (e > 0.9) discard;
  vec3 c = col;
  c = mix(c, col * 0.82, step(0.94, w3h(floor(wp.xz * 9.0))));     // a few pebbles
  if (e > 0.8) c = vec3(0.45, 0.32, 0.18);                          // the ink edge
  ALBEDO = c; ROUGHNESS = 0.9;
}", ("col", Hx(col)));

    ShaderMaterial CToonRiverMat() => Shade("shader_type spatial;\nrender_mode cull_disabled;\n" + W3Noise + @"
void fragment() {
  float e = abs(UV.x - 0.5) * 2.0;
  if (e > 0.94) discard;
  vec3 c = vec3(0.24, 0.62, 0.98);
  float f = UV.y * 3.0 - TIME * 0.8;
  float wave = abs(fract(f + sin(UV.x * 18.0) * 0.15) - 0.5);
  c = mix(c, vec3(1.0), step(wave, 0.04) * step(0.25, abs(UV.x - 0.5)) * step(abs(UV.x - 0.5), 0.38));   // little white wave marks
  if (e > 0.84) c = vec3(0.12, 0.3, 0.6);                                                               // the ink edge
  ALBEDO = c; ROUGHNESS = 0.2; SPECULAR = 0.6;
}");

    /// A giant lollipop: a white stick, a striped swirl.
    static void CLolly(CCity k, Vector3 p, float s)
    {
        k.Trim.Add(CBox(p + Vector3.Up * 0.2f * s, new Vector3(0.025f, 0.4f, 0.025f) * s));
        (k.R.NextDouble() < 0.5 ? k.Swirl1 : k.Swirl2).Add(new Transform3D(new Basis(Vector3.Right, -0.5f) * Basis.FromScale(new Vector3(0.32f, 0.32f, 0.07f) * s), p + Vector3.Up * 0.5f * s));
    }

    // ---------------------------------------------------------------- Dice Dungeon (refs 16, 17)

    /// An arena of giant dice: the table on dark crimson velvet, three rings of granite dice stepping up round it
    /// (one, two, three high), stairs cut through them, green runes glowing round the inner ring's foot; beyond, a
    /// maze of dice walls on the velvet floor.
    void CDiceDungeon(Random r)
    {
        CG = LG;
        var k = new CCity { R = r, TrimColor = "#3c2c2e", DiceColor = Hx("#a88c86") };
        var grp = W3Group(new Vector3(0, CG, 0));
        var ell = new Vector2(4.3f, 3.1f);
        const float ds = 0.46f;
        bool Stair(float a) => AD(a, Mathf.Pi / 2) < 0.2f || AD(a, -Mathf.Pi / 2) < 0.1f || AD(a, 0) < 0.1f || AD(a, Mathf.Pi) < 0.1f;
        var rr2 = Vector2.Zero;
        for (int ring = 0; ring < 3; ring++)
        {
            var rr = ell + Vector2.One * (0.32f + ring * (ds + 0.05f)); rr2 = rr;
            float acc = 1e9f; var prev = SE(-Mathf.Pi, rr.X, rr.Y);
            for (int s = 1; s <= 4000; s++)
            {
                float a = -Mathf.Pi + Mathf.Tau * s / 4000;
                var q = SE(a, rr.X, rr.Y);
                acc += (q - prev).Length(); prev = q;
                if (acc < ds + 0.04f) continue;
                acc = 0;
                var t = SE(a + 0.01f, rr.X, rr.Y) - SE(a - 0.01f, rr.X, rr.Y);
                float yaw = MathF.Atan2(-t.Y, t.X);
                if (Stair(a))
                {
                    float h = ring * ds + ds * 0.5f;
                    k.Trim.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(ds + 0.04f, h, ds)), new(q.X, h / 2, q.Y)));
                    continue;
                }
                for (int lv = 0; lv <= ring; lv++) CDieAt(k, new Vector3(q.X, ds / 2 + lv * ds, q.Y), ds, yaw);
                if (ring == 0)
                {
                    var n = new Vector2(t.Y, -t.X).Normalized(); if (n.Dot(-q) < 0) n = -n;
                    for (int g = 0; g < 3; g++)
                    {
                        float u = (g - 1) * 0.12f, y = Rf(r, 0.06f, 0.15f), len = Rf(r, 0.04f, 0.1f);
                        var tn = t.Normalized();
                        var pp = new Vector3(q.X + n.X * (ds / 2 + 0.006f) + tn.X * u, y, q.Y + n.Y * (ds / 2 + 0.006f) + tn.Y * u);
                        k.GlowG.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(r.NextDouble() < 0.5 ? new Vector3(len, 0.014f, 0.008f) : new Vector3(0.014f, len, 0.008f)), pp));
                    }
                }
            }
        }
        // the maze of dice walls beyond
        for (int gx = -22; gx <= 22; gx++)
            for (int gz = -20; gz <= 16; gz++)
            {
                float x = gx * 0.5f, z = gz * 0.5f;
                if (SEd(x, z, rr2.X + 0.8f, rr2.Y + 0.8f) < 1) continue;
                if (!((gx % 3 == 0 || gz % 3 == 0) && W3H(gx * 3.1f, gz * 1.7f) < 0.6f)) continue;
                CDieAt(k, new Vector3(x, ds / 2, z), ds, 0);
                if (W3H(gx, gz) < 0.3f) CDieAt(k, new Vector3(x, ds * 1.5f, z), ds, 0);
            }
        foreach (var a in new[] { 0f, Mathf.Pi, Mathf.Pi / 2, -Mathf.Pi / 2 }) { var q = SE(a, ell.X + 0.3f, ell.Y + 0.3f); k.LightsC.Add((new Vector3(q.X, 0.25f, q.Y), Hx("#40c070"))); }
        CCommit(k, grp, Hx("#ffd0a0"));
        CLand(5, "#3c0e12", 5, "#54141a", ell, 5, "#521419");
    }

    /// A die standing at p, turned to yaw, a random face up.
    static void CDieAt(CCity k, Vector3 p, float s, float yaw)
    {
        var r = k.R;
        var b = new Basis(Vector3.Up, yaw + Rf(r, -0.05f, 0.05f)) * Basis.FromEuler(new Vector3(r.Next(4) * Mathf.Pi / 2, r.Next(4) * Mathf.Pi / 2, r.Next(4) * Mathf.Pi / 2)) * Basis.FromScale(Vector3.One * s);
        k.Dice.Add(new Transform3D(b, p));
    }

    // ---------------------------------------------------------------- the lab

    void CityRows(Action<string, string, (string, Func<Task>)[]> add)
    {
        const string G = "FIELD SPELL WORLDS · BUILT IN 3D (NO PAINTING)";
        add(G, "700  Clock Tower Prison · built town", new (string, Func<Task>)[] { ("A · gothic old town at night, clock towers round the square, the grand one on your left", () => CityShow("Clock Tower Prison", CClockTown)) });
        add(G, "701  Dark City · built town", new (string, Func<Task>)[] { ("A · brownstone and brick city in the rain, wet setts, a church spire on your left", () => CityShow("Dark City", CDarkCity, "rain")) });
        add(G, "702  Skyscraper · built town", new (string, Func<Task>)[] { ("A · the table on a skyscraper roof at night, towers, red beacons, searchlights", () => CityShow("Skyscraper", CSkyscraper)) });
        add(G, "703  Skyscraper 2 - Hero City · built town", new (string, Func<Task>)[] { ("A · bright future city by day, round towers, domes, glass tubes, trees", () => CityShow("Skyscraper 2 - Hero City", CHeroCity, "day")) });
        add(G, "704  Golden Castle of Stromberg · built", new (string, Func<Task>)[] { ("A · a golden courtyard: curtain wall and blue-roofed towers, palace on your left, river and bridge, gardens", () => CityShow("Golden Castle of Stromberg", CGoldenCastle, "day")) });
        add(G, "705  Ancient City - Rainbow Ruins · built", new (string, Func<Task>)[] { ("A · a ruined Roman theatre in the hills: seats round the floor, three columns, ruined city, rainbow", () => CityShow("Ancient City - Rainbow Ruins", CRuins, "warm")) });
        add(G, "706  Toon Kingdom · built", new (string, Func<Task>)[] { ("A · cartoon village: chunky faced cottages, smiling castle, puffy trees, toadstools, inked paths", () => CityShow("Toon Kingdom", CToonKingdom, "toon")) });
        add(G, "707  Dice Dungeon · built", new (string, Func<Task>)[] { ("A · an arena of giant dice stepping up round dark velvet, green runes, a dice maze beyond", () => CityShow("Dice Dungeon", CDiceDungeon, "dungeon")) });
        LightRows(add, G);
        DarkRows(add, G);
        DesertRows(add, G);
        NatureRows(add, G);
        WaterRows(add, G);
        MysticRows(add, G);
        ExpansionRows(add, G);
    }

    /// The Field Spell to your Field Zone, the mat breaks into tiles, the town rises round the table. Night: moonlight,
    /// no low fog, dim ambient. Day: a warm sun and a bright sky light. The depths' haze is hidden.
    /// The screen as it was, laid over the new world and breaking away in tiles from `org` outward (the mat's shatter
    /// reveal, over the whole view): each tile glows at its edges, then goes, showing the world behind it.
    ShaderMaterial CShatter(Texture2D still, Vector3 org)
    {
        var vs = GetViewport().GetVisibleRect().Size;
        var o = cam.UnprojectPosition(org) / vs;
        var m = Shade(@"shader_type canvas_item;
uniform float reveal = 0.0;
uniform vec2 org = vec2(0.25, 0.6);
uniform vec2 grid = vec2(26.0, 16.0);
uniform vec3 rim : source_color = vec3(1.0, 0.78, 0.4);
uniform sampler2D still : filter_linear;
float h(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
void fragment() {
  vec2 g = UV * grid; vec2 c = floor(g); vec2 f = fract(g);
  float k = reveal * 1.75 - h(c + 0.37) - length(c + 0.5 - org * grid) * 0.022;
  if (k > 0.0) discard;
  float glow = smoothstep(-0.06, 0.0, k) * step(0.001, reveal);
  float crack = smoothstep(0.06, 0.0, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y))) * smoothstep(-0.3, -0.05, k);
  vec4 col = texture(still, UV);
  col.rgb = mix(col.rgb, rim, glow * 0.25) + rim * (glow * 0.3 + crack * 0.7);
  COLOR = col;
}", ("org", o), ("grid", new Vector2(26, 26 * H / W)), ("still", still));
        var rect = new ColorRect { Size = new Vector2(W, H), Material = m, MouseFilter = Control.MouseFilterEnum.Ignore };
        Tmp(rect, hud); hud.MoveChild(rect, 0);
        m.SetMeta("rect", rect);
        // the picture of the whole screen goes with it (10 MB on a phone), not whenever .NET next collects: +11 MB a world
        rect.TreeExiting += () => { m.SetShaderParameter("still", default(Variant)); if (still is Texture2Drd copy) { var rid = copy.TextureRdRid; copy.TextureRdRid = default; RenderingServer.GetRenderingDevice().FreeRid(rid); } still.Dispose(); };
        return m;
    }

    async Task CityShow(string card, Action<Random> build, string mood = "night")
    {
        if (worldPick != null) { worldPick.Add((card, build, mood)); return; }   // FieldWorlds() reading the rows
        try
        {
            R3Note($"{card} · built town");
            var v = Of(0, card);
            Place(v, HandOf(0, 0, 1, true));
            await Wait(0.35);
            Move(v, FieldSt(0), 0, 0.45f, 0.6f);
            Cue("flip_st");
            await Wait(0.6);
            await FieldWorldOn(card, build, mood, 0);
            await Wait(14.0);
        }
        finally { await FieldWorldOff(); }
    }

    // ---------------------------------------------------------------- real duels

    /// The built world standing round the table: its nodes (Tmp into `world` lands under Root while it is up) and what
    /// to put back (lighting, the mat's material, the hidden slabs and depths).
    sealed class FieldWorldUp { public Node3D Root = null!; public bool Baked, Built; public int Frame, Seed; public string Card = ""; public int Side; public ulong Born; public readonly List<Node3D> Hidden = new(); public readonly List<Action> Restore = new(); }
    FieldWorldUp? fwUp;
    bool recordWorlds;
    string? showWorld;
    List<(string Card, Action<Random> Build, string Mood)>? worldPick;
    Dictionary<string, (Action<Random> Build, string Mood)>? fieldWorlds;

    /// Every locked world by card name, read from the lab rows themselves (CityShow records instead of playing).
    Dictionary<string, (Action<Random> Build, string Mood)> FieldWorlds()
    {
        if (fieldWorlds != null) return fieldWorlds;
        worldPick = new();
        try { CityRows((_, _, vs) => { foreach (var (_, run) in vs) _ = run(); }); }
        finally { fieldWorlds = worldPick.GroupBy(w => w.Card).ToDictionary(g => g.Key, g => (g.First().Build, g.First().Mood)); worldPick = null; }
        return fieldWorlds;
    }

    /// Real and LAN duels: once the chain is closed, the face-up Field Spell's world stands round the table (Play).
    /// Visual only, so LAN lockstep is untouched.
    async Task FieldWorldSync()
    {
        if (fxLab || bisectRunning) return;   // the lab plays its own worlds; the bisect holds Umi up
        var f = Settings.FieldWorlds ? views.Values.FirstOrDefault(v => v.S is { Loc: Loc.Field, Up: true } && FieldWorlds().ContainsKey(v.Card.Name)) : null;   // OFF (Options): the plain table
        worldSoon = f != null && WorldFirst(f.Card.Name) ? f.Card.Name : views.Values.FirstOrDefault(v => v.S is { Loc: Loc.Hand } && WorldFirst(v.Card.Name))?.Card.Name;   // prepared next (WarmLooks)
        var about = views.Values.Where(v => v.S is { Loc: Loc.Hand } or { Loc: Loc.Field }).Select(v => v.Card.Name).ToHashSet(); BakedAhead(about);
        if (f?.Card.Name == fwUp?.Card) return;
        // Not prepared yet (played seconds into the first duel after an install): the duel goes on, and the world comes at one
        // of the next steps. Waiting here was a still picture for 11 s on a PC (2026-12-24). Its own shaders only, and they go
        // first: until 2026-12-24 it waited for every world of both decks, and Umi came two turns late or not at all.
        if (f != null && !Settings.Filming && worldSoon == f.Card.Name) return;
        if (f != null) await BakedReady(f.Card.Name);   // before anything stands still
        var shatter = await FieldWorldOff(snap: true);   // the old world's last frame over the screen: it breaks away, not vanishes
        if (f == null)
        {
            if (shatter == null) return;
            ShatterAway(shatter);   // destroyed / sent away: the tiles go, showing the bare table
        }
        else
        {
            var (build, mood) = FieldWorlds()[f.Card.Name];
            await FieldWorldOn(f.Card.Name, build, mood, f.S.Side, shatter);   // replaced: the old world tiles away into the new one
        }
        await Wait(1.9);   // the shatter plays out before the duel goes on
    }

    /// A still of the screen goes up, the world is built behind it in full, and the still breaks into tiles from
    /// `side`'s Field Zone outward. Everything heavy (lighting swap, the build, first-draw shader compiles and mesh
    /// uploads) happens behind the still, so the hitch on slow GPUs is a held frame, not a jump in the shatter.
    async Task FieldWorldOn(string card, Action<Random> build, string mood, int side, ShaderMaterial? shatter = null)
    {
        bool baked = await BakedReady(card);
        // A baked world's few shaders are through (FieldWorldSync asked). What the workers do now is for other cards: waiting
        // for that, here and once more behind the still, was most of the 2-3 s a phone stood still (Galaxy A54, 2026-12-25).
        if (!baked || WorldFirst(card)) { if (!await Compiled()) return; }   // its shaders, if WarmLooks isn't through yet: the table stays alive meanwhile
        var up = new FieldWorldUp { Card = card, Side = side, Born = Time.GetTicksMsec() };
        worldRest = Time.GetTicksMsec() + 20000;   // to its first picture, below
        WorldTag = card;   // editor: shaders made from here to FieldWorldOff go on this world's warm list (MenuBase)
        ulong t0 = Time.GetTicksMsec();
        var hidden = up.Hidden; var restore = up.Restore;
        void Hide(Node3D? n) { if (n != null && n.Visible) { n.Visible = false; hidden.Add(n); } }
        if (!baked) { w3Rise.Clear(); w3Grow.Clear(); w3Fx.Clear(); }   // a worker may be filling them for the next one (PartsOf)
        var org = ZonePos(Loc.Field, 0, side);
        {
            shatter ??= CShatter(await Snap(), org);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);   // the still is on screen
            // Nothing of the table is drawn behind it until all is compiled: one new thing drawn meanwhile waits for the
            // whole world's pipelines (28 s for Umi in a first duel on a PC, 2026-12-24)
            var table = world; table.Visible = false; TableShow(false);
            if (world.GetChildren().OfType<WorldEnvironment>().FirstOrDefault()?.Environment is { } env)
            {
                bool fog = env.FogEnabled; float amb = env.AmbientLightEnergy; var ambC = env.AmbientLightColor;
                var (ac, ae) = mood switch { "day" => ("#c4d2e8", 0.45f), "warm" => ("#b8a890", 0.3f), "golden" => ("#b8b4c0", 0.3f), "toon" => ("#d0d0c8", 0.35f), "rain" => ("#4a4450", 0.2f), "dungeon" => ("#5a3a40", 0.42f), "heaven" => ("#d0c4b4", 0.24f), "crystal" => ("#c8c0e8", 0.4f), "gold" => ("#c8a878", 0.32f), "abyss" => ("#4a3050", 0.3f), "hell" => ("#5a3020", 0.34f), "gloom" => ("#5a5070", 0.34f), "blood" => ("#5a2024", 0.34f), "cave" => ("#4a3a50", 0.3f), "swamp" => ("#3a4a30", 0.32f), "gem" => ("#3a3050", 0.3f), "desert" => ("#b89a78", 0.3f), "tomb" => ("#3a4060", 0.26f), "volcano" => ("#3a3030", 0.24f), "storm" => ("#5a6070", 0.34f), "forest" => ("#7a9070", 0.3f), "meadow" => ("#a8bcd8", 0.42f), "alpine" => ("#b0c0dc", 0.42f), "gaia" => ("#5a8060", 0.28f), "jungle" => ("#8a9a70", 0.32f), "sky" => ("#bccce8", 0.46f), "sea" => ("#9ab0c8", 0.42f), "lagoon" => ("#b0d0e0", 0.45f), "deep" => ("#3a6a8a", 0.55f), "space" => ("#6a6088", 0.3f), "plasma" => ("#5a4a80", 0.3f), "gate" => ("#5a4a7a", 0.32f), "seal" => ("#3a5a44", 0.26f), "spark" => ("#d8d0d0", 0.35f), "mist" => ("#5c4c7c", 0.32f), "radiant" => ("#c8c0b8", 0.34f), "hunt" => ("#b8a088", 0.26f), "arena" => ("#7a6c9c", 0.26f), "canyon" => ("#b8b4c8", 0.32f), "acid" => ("#5a4878", 0.3f), "array" => ("#4a5a8a", 0.3f), "vortex" => ("#5a6478", 0.32f), "nebula" => ("#4a6a60", 0.3f), "marsh" => ("#6a7a7a", 0.36f), _ => ("#3a4670", 0.22f) };
                env.FogEnabled = false; env.AmbientLightEnergy = ae; env.AmbientLightColor = Hx(ac);
                restore.Add(() => { env.FogEnabled = fog; env.AmbientLightEnergy = amb; env.AmbientLightColor = ambC; });
            }
            if (world.GetChildren().OfType<DirectionalLight3D>().FirstOrDefault() is { } sun)
            {
                var (c, e) = (sun.LightColor, sun.LightEnergy);
                var (sc, se) = mood switch { "day" => ("#fff1d8", 1.0f), "warm" => ("#ffe0b0", 0.85f), "golden" => ("#fff0d8", 0.8f), "toon" => ("#fff4e0", 0.75f), "rain" => ("#8090b8", 0.2f), "dungeon" => ("#ffe2d2", 0.75f), "heaven" => ("#ffe8c8", 0.66f), "crystal" => ("#fff4ff", 0.85f), "gold" => ("#ffe2b0", 0.7f), "abyss" => ("#e0b0c8", 0.5f), "hell" => ("#ffb070", 0.7f), "gloom" => ("#c8c0d8", 0.55f), "blood" => ("#ffa090", 0.55f), "cave" => ("#e8d0ff", 0.55f), "swamp" => ("#c8d0a0", 0.55f), "gem" => ("#d8c8ff", 0.55f), "desert" => ("#ffd8a8", 0.78f), "tomb" => ("#9ab0e0", 0.35f), "volcano" => ("#ffd2b8", 0.45f), "storm" => ("#c8d0e0", 0.5f), "forest" => ("#fff0c8", 0.85f), "meadow" => ("#fff4dc", 0.95f), "alpine" => ("#fff8f0", 0.95f), "gaia" => ("#f0ffd0", 0.65f), "jungle" => ("#ffe8b8", 0.85f), "sky" => ("#ffffff", 0.95f), "sea" => ("#fff4e4", 0.95f), "lagoon" => ("#fff8e8", 1.0f), "deep" => ("#a0d8ff", 0.55f), "space" => ("#f0ecff", 0.75f), "plasma" => ("#c8b8ff", 0.45f), "gate" => ("#e0d0ff", 0.5f), "seal" => ("#b8e8c8", 0.35f), "spark" => ("#fff8f0", 0.7f), "mist" => ("#c4b4ff", 0.5f), "radiant" => ("#ffecd0", 0.8f), "hunt" => ("#ffcc90", 0.72f), "arena" => ("#ffd0a8", 0.55f), "canyon" => ("#fff0d8", 0.72f), "acid" => ("#c0a4f0", 0.5f), "array" => ("#ffd4a8", 0.55f), "vortex" => ("#ffe0c0", 0.62f), "nebula" => ("#f0f8d8", 0.6f), "marsh" => ("#dfe6e0", 0.5f), _ => ("#8ea4e8", 0.32f) };
                sun.LightColor = Hx(sc); sun.LightEnergy = se;
                restore.Add(() => { sun.LightColor = c; sun.LightEnergy = e; });
            }
            // the table's rim lights still tint the world, but no longer mirror in its polished floor: over the rival's middle
            // back-row zone that was a white spot hiding a Set card (Realm of Light, trailer test 2026-12-23)
            foreach (var l in world.GetChildren().OfType<OmniLight3D>())
            {
                float spec = l.LightSpecular; l.LightSpecular = 0;
                restore.Add(() => { if (IsInstanceValid(l)) l.LightSpecular = spec; });
            }
            // the scene's own depths (haze, the far floor at -4.2, the big floor and rune plates) would cover the streets
            foreach (var n in world.GetChildren().OfType<Node3D>().Where(n => n.Visible && (n is GpuParticles3D || n is MeshInstance3D { Mesh: PlaneMesh { Size.X: >= 80 } } || n is MeshInstance3D { Mesh: QuadMesh { Size.X: >= 15 } })))
                Hide(n);
            up.Root = new Node3D();
            world.AddChild(up.Root);
            fwUp = up;   // from here Tmp(.., world) builds under up.Root
            var mask = W3Frame(-0.08f, 1, org, Hide, restore);
            // the mat's top is cut away: the zone frames, labels and marks go down onto the zone slabs, or seen at the
            // camera's angle they float 0.08 over the slabs' brass lines and every zone shows two outlines (player report 2.3)
            foreach (var n in zoneMarks)
            {
                var at = n.Position;
                n.Position = at + new Vector3(0, CZoneY, 0);
                restore.Add(() => { if (IsInstanceValid(n)) n.Position = at; });
            }
            mask.SetShaderParameter("reveal", 1f);
            up.Frame = up.Root.GetChildCount(); up.Seed = OS.GetCmdlineUserArgs().Contains("--bake") ? (int)(Fnv(card) & 0x7fff) : card.GetHashCode() & 0x7fff;
            var (grow, fx) = (w3Grow, w3Fx); if (baked) (grow, fx) = BakedOn(BakedOf(card)!); else build(new Random(up.Seed));
            if (fwUp != up) return;
            up.Built = true; GetViewport().Scaling3DScale = Scale3D;
            ulong tb = Time.GetTicksMsec();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);   // Godot queues them as this frame is drawn
            bool here = baked ? IsInstanceValid(this) && IsInsideTree() : await Compiled();
            await groundPaint;   // phones: behind the still too
            if (IsInstanceValid(table)) table.Visible = true;
            if (!here || fwUp != up) return;
            foreach (var g in grow) if (IsInstanceValid(g)) g.Scale = Vector3.One;
            foreach (var p in fx) if (IsInstanceValid(p)) p.Emitting = true;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);   // the world draws once, hidden
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            // logged in release too (logcat): where a slow world went, on the device that was slow (Umi, S23 2.6.5 test)
            GD.Print($"fieldworld {card} (side {side}): still+build {tb - t0} ms, first draw {Time.GetTicksMsec() - tb} ms");
            worldRest = Time.GetTicksMsec() + 2000;   // the tiles fall smoothly
            ShatterAway(shatter);
        }
    }

    async Task<Texture2D> Snap(bool pixels = false)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        // copied on the graphics chip: reading a whole screen back to send it out again held the frame
        if (!pixels && RenderingServer.GetRenderingDevice() is { } rd && RenderingServer.TextureGetRdTexture(GetViewport().GetTexture().GetRid()) is { IsValid: true } from)
        {
            var f = rd.TextureGetFormat(from);
            var to = rd.TextureCreate(new RDTextureFormat { Width = f.Width, Height = f.Height, Format = f.Format, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyToBit }, new RDTextureView());
            if (to.IsValid && rd.TextureCopy(from, to, Vector3.Zero, Vector3.Zero, new Vector3(f.Width, f.Height, 1), 0, 0, 0, 0) == Error.Ok) return new Texture2Drd { TextureRdRid = to };
            if (to.IsValid) rd.FreeRid(to);
        }
        using var img = GetViewport().GetTexture().GetImage();
        return ImageTexture.CreateFromImage(img);
    }

    /// The still on screen breaks into tiles (1.8 s), then its rect goes.
    void ShatterAway(ShaderMaterial shatter)
    {
        R3Tween(shatter, "reveal", 0, 1, 1.8, Tween.TransitionType.Sine);
        Sfx("SE_FIELD_MAT032_PHASE4_P");
        After(1.9, () =>
        {
            if (IsInstanceValid(shatter.GetMeta("rect").AsGodotObject())) ((Node)shatter.GetMeta("rect").AsGodotObject()).QueueFree();
        });
    }

    /// The world goes and the table comes back as it was.
    /// Editor (--recordworlds): builds every world once so each one's shaders land on its warm list, then quits.
    async void RecordWorlds()
    {
        foreach (var (card, (build, mood)) in FieldWorlds()) { await FieldWorldOn(card, build, mood, 0); await FieldWorldOff(); }
        GD.Print($"[recordworlds] {FieldWorlds().Count} worlds");
        GetTree().Quit();
    }

    /// `snap`: the world's last frame goes up over the screen (CShatter, not yet breaking) before the world is taken
    /// down, and its material is returned for ShatterAway / the next FieldWorldOn.
    async Task<ShaderMaterial?> FieldWorldOff(bool snap = false)
    {
        if (fwUp is not { } up) return null;
        // kits add some lamps up to 2.2 s after the build (After): they must still land under up.Root
        while (Time.GetTicksMsec() - up.Born < 2500 && IsInstanceValid(up.Root)) await Wait(0.1);
        if (fwUp != up) return null;
        Texture2D? still = snap ? await Snap() : null;
        if (fwUp != up) return null;
        var shatter = still == null ? null : CShatter(still, ZonePos(Loc.Field, 0, up.Side));   // up before the world goes
        fwUp = null; WorldTag = null; GetViewport().Scaling3DScale = Scale3D;
        foreach (var r in up.Restore) r();
        foreach (var n in up.Hidden) if (IsInstanceValid(n)) n.Visible = true;
        TableShow(true);
        if (IsInstanceValid(up.Root)) up.Root.QueueFree();
        return shatter;
    }
}
