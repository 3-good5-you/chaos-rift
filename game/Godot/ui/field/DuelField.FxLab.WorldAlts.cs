using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Field Spell worlds, variants B and C (2026-11-23: the user picks one of three per card). Each variant is its own
/// take on the card: another scene, composition or time of day, not the same scene recoloured. Builders live in
/// DuelField.FxLab.WorldsB1/B2/B3.cs; this file holds the list and the extra kit pieces they share.
public partial class DuelField
{
    const float WStage = -0.6f;   // a shallower floor for worlds standing on a flat layer (deeper layers tilt; props would sink)

    static (string, Action<Random>)[] V(string b, Action<Random> fb, string c, Action<Random> fc) => new[] { (b, fb), (c, fc) };

    Dictionary<string, (string Look, Action<Random> Build)[]>? worldAlts;

    Dictionary<string, (string Look, Action<Random> Build)[]> WorldAlts() => worldAlts ??= new()
    {
        // water
        ["Umiiruka"] = V("a coral lagoon seen from above: turquoise shallows, coral, a palm islet, a fish shoal circling", WUmiB,
                         "sea stacks at sunset: dark rock pillars in a violet-orange sea, gulls circling", WUmiC),
        ["A Legendary Ocean"] = V("a sunken domed temple with glowing runes in a swaying kelp forest", WOceanB,
                                  "the deep abyss: glowing jellyfish, anemones, marine snow, a whale gliding over", WOceanC),
        // nature
        ["Sogen"] = V("a savanna at golden hour: tall swaying grass, flat-topped acacias, a rock outcrop", WSogenB,
                      "a meadow with a winding stream, a little bridge, wildflower patches, butterflies", WSogenC),
        ["Forest"] = V("an autumn forest: red, orange and gold trees, falling leaves", WForestB,
                       "an ancient forest at night: giant trunks, ferns, glowing blue mushrooms", WForestC),
        ["Gaia Power"] = V("green mountains split open by a great glowing earth crystal, veins of light", WGaiaB,
                           "a jungle plateau with three waterfalls into a pool", WGaiaC),
        ["Jurassic World"] = V("a prehistoric swamp: a long-necked dinosaur wading among tree ferns", WJurassicB,
                               "a volcano erupting at night, lava channels, pterosaurs circling", WJurassicC),
        ["Rising Air Current"] = V("a tornado over a storm plain, debris whirling round it", WAirB,
                                   "snowy peaks above a sea of cloud, eagles gliding", WAirC),
        // desert & fire
        ["Wasteland"] = V("a bone desert at dusk: a giant ribcage and skull half buried, dead trees", WWasteB,
                          "a white salt flat cracked in plates, a red rock arch, dust devils", WWasteC),
        ["Necrovalley"] = V("a tomb carved in the canyon's far wall: columns, a dark door, two sphinxes, torches", WNecroB,
                            "the desert at night: three great pyramids on the dunes under the moon", WNecroC),
        ["Mausoleum of the Emperor"] = V("inside the hall: rows of pillars and sarcophagi, braziers, the golden emperor", WMausB,
                                         "the tomb complex from above: a step pyramid in a walled court, obelisks", WMausC),
        ["Molten Destruction"] = V("a lava river running through a canyon of basalt columns", WMoltenB,
                                   "inside the crater: a ring of black cliffs round a lava lake, a fire fountain", WMoltenC),
        ["Mound of the Bound Creator"] = V("a colossal seated statue chained to four pillars, eyes burning, storm", WMoundB,
                                           "floating rocks chained round a pulsing red core in a dark void", WMoundC),
        // dark
        ["Yami"] = V("a black forest of dead trees, red eyes watching, a crimson moon", WYamiB,
                     "a bottomless void of floating rock shards, violet lightning between them", WYamiC),
        ["Pandemonium"] = V("a demon city: gothic spires on both sides of a lava gorge, arched bridges, green fire", WPandB,
                            "a hall of the bone throne: skulls piled high, rows of green flames", WPandC),
        ["Fallen Paradise"] = V("a ruined garden: broken white statues, a dry fountain, thorny vines", WFallenB,
                                "a lone tree of glowing red apples on an islet in a black lake of stars", WFallenC),
        ["Dark Sanctuary"] = V("a graveyard at night: tombstones, crosses, a crypt, ghost lights drifting", WSanctB,
                               "a dark cathedral: rows of columns and arches, crimson stained-glass light on the floor", WSanctC),
        ["Spider Web"] = V("webs strung between dead trees, egg sacs, a giant spider waiting at the centre", WWebB,
                           "a spider's cave: stalagmites, cocoons hanging on threads, green glow", WWebC),
        ["Venom Swamp"] = V("a mangrove at night: arching roots, glowing poison mushrooms, violet mist", WVenomB,
                            "a giant serpent's coils breaking the green swamp, its head raised", WVenomC),
        ["Advanced Dark"] = V("a great dark crystal under rainbow aurora curtains", WAdvB,
                              "seven pillars in a ring on a black mirror, a floating gem of each colour", WAdvC),
        // light & sky
        ["The Sanctuary in the Sky"] = V("the golden gates of heaven at the top of a white stairway, rays behind", WSkyB,
                                         "a sky archipelago: floating islands with towers, bridges and waterfalls", WSkyC),
        ["Chorus of Sanctuary"] = V("a cathedral of light: white arcades, a great rose window glowing", WChorusB,
                                    "a rose hedge labyrinth round a fountain, a golden halo above", WChorusC),
        ["Luminous Spark"] = V("a dark storm plain struck again and again by white lightning", WSparkB,
                               "a burst of light: a star sun throwing rays, prism shards floating", WSparkC),
        ["Light Barrier"] = V("the Arcana wheel of fortune turning under a giant spinning coin", WBarrierB,
                              "a dome of light hexes shielding a little white shrine", WBarrierC),
        ["Clear World"] = V("a frozen lake with glass trees, snow falling", WClearB,
                            "a hall of prisms splitting light into rainbow beams", WClearC),
        // city
        ["Dark City"] = V("the rooftops up close: water tanks, antennas, neon signs, rain", WDarkCityB,
                          "a river city at night: a stone bridge, street lamps on both banks, fog", WDarkCityC),
        ["Skyscraper"] = V("great glass towers catching the sunset", WSkyscraperB,
                           "an avenue between towers at night, car light trails racing", WSkyscraperC),
        ["Skyscraper 2 - Hero City"] = V("the hero city at night: the H tower, a light ring highway, domes", WHeroB,
                                         "a city of round towers linked by skybridges, flying cars looping", WHeroC),
        ["Clock Tower Prison"] = V("the prison yard: high walls, guard towers with searchlights, the clock gatehouse", WClockB,
                                   "inside the clockwork: giant turning gears and a swinging pendulum", WClockC),
        // ruins & castles
        ["Ancient City - Rainbow Ruins"] = V("ruins rising from a turquoise lagoon under a rainbow", WRuinsB,
                                             "night ruins: seven glowing gems on pedestals, their beams meeting above", WRuinsC),
        ["Golden Castle of Stromberg"] = V("the castle on a mesa at sunset, a moat and drawbridge", WCastleB,
                                           "the castle in a snowy mountain bowl at night, windows lit, snow falling", WCastleC),
        ["Toon Kingdom"] = V("a pop-up paper town folding up from the page", WToonB,
                             "a candy toon land: mushroom houses, lollipop trees, a smiling sun", WToonC),
        ["Dice Dungeon"] = V("the dice board: glowing path squares, unfolded dice, pieces, a die tumbling", WDiceB,
                             "a stone labyrinth lit by torches, a glowing die turning on the altar", WDiceC),
        // mystic & space
        ["Neo Space"] = V("a ringed gas giant and a turning asteroid belt", WNeoB,
                          "an alien crater world, the Earth hanging huge above it", WNeoC),
        ["Mystic Plasma Zone"] = V("ball lightning floating over a cracked crystal floor, arcing to the ground", WPlasmaB,
                                   "a plasma reactor: tesla coils arcing to each other round a plasma core", WPlasmaC),
        ["Fusion Gate"] = V("two vortices, red and blue, spiralling into one", WFusionB,
                            "a great standing ring portal swirling, energy flowing in", WFusionC),
        ["The Seal of Orichalcos"] = V("the seal inside a ring of standing stones, green fire on each", WSealB,
                                       "the seal cracked into the earth, green light from the cracks, rocks lifting", WSealC),
    };

    // ---------------------------------------------------------------- kit pieces for B/C

    static float Rf(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    static Basis WAlign(Vector3 d)
    {
        var n = d.Normalized(); float k = n.Dot(Vector3.Up);
        if (k > 0.9999f) return Basis.Identity;
        if (k < -0.9999f) return new Basis(Vector3.Right, Mathf.Pi);
        return new Basis(new Quaternion(Vector3.Up, n));
    }

    /// A rod from a to b (group-relative).
    MeshInstance3D WRod(Node3D g, Vector3 a, Vector3 b, float r, Material m, bool shadow = true, int seg = 6, float rTop = -1)
    {
        var d = b - a;
        var mi = W3Prop(g, new CylinderMesh { TopRadius = rTop < 0 ? r : rTop, BottomRadius = r, Height = Math.Max(0.001f, d.Length()), RadialSegments = seg, Rings = 1 }, m, (a + b) / 2, null, null, shadow);
        mi.Basis = WAlign(d);
        return mi;
    }

    /// A half-ring arch standing on two feet, `yaw` degrees round Y (0 = spanning along X).
    void WArch(Node3D g, Vector3 c, float rad, float th, Material m, float yaw = 0, int n = 10)
    {
        var b = new Basis(Vector3.Up, Mathf.DegToRad(yaw));
        Vector3 P(int i) { float a = Mathf.Pi * i / n; return c + b * new Vector3(MathF.Cos(a) * rad, MathF.Sin(a) * rad, 0); }
        for (int i = 0; i < n; i++) WRod(g, P(i), P(i + 1), th, m, true, 6);
    }

    /// A jagged bolt from a to b.
    Node3D WBolt(Node3D g, Vector3 a, Vector3 b, int segs, float jit, Material m, Random r, float w = 0.008f)
    {
        var n = new Node3D(); g.AddChild(n);
        var p = a;
        for (int k = 1; k <= segs; k++)
        {
            var q = a.Lerp(b, k / (float)segs);
            if (k < segs) q += new Vector3(Rf(r, -jit, jit), Rf(r, -jit, jit) * 0.4f, Rf(r, -jit, jit));
            WRod(n, p, q, w, m, false, 4);
            p = q;
        }
        return n;
    }

    static void WSpin(Node3D n, string axis, float secs) =>
        n.CreateTween().SetLoops().TweenProperty(n, "rotation:" + axis, Mathf.Tau * MathF.Sign(secs), MathF.Abs(secs)).AsRelative();

    static void WBob(Node3D n, float amp, float secs)
    {
        float y = n.Position.Y;
        var tw = n.CreateTween().SetLoops();
        tw.TweenProperty(n, "position:y", y + amp, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(n, "position:y", y, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    static void WSwing(Node3D n, string prop, float a, float b, float secs)
    {
        var tw = n.CreateTween().SetLoops();
        tw.TweenProperty(n, prop, b, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(n, prop, a, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    static void WFlicker(Node3D n, float on, float off)
    {
        n.Visible = false;
        var tw = n.CreateTween().SetLoops();
        tw.TweenInterval(off);
        tw.TweenCallback(Callable.From(() => n.Visible = true));
        tw.TweenInterval(on);
        tw.TweenCallback(Callable.From(() => n.Visible = false));
    }

    static void WBreathe(Node3D n, float k, float secs)
    {
        var tw = n.CreateTween().SetLoops();
        tw.TweenProperty(n, "scale", Vector3.One * k, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(n, "scale", Vector3.One, secs / 2).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    /// A child pivot of `g` at `at` (for things that turn or orbit).
    static Node3D WPivot(Node3D g, Vector3 at) { var p = new Node3D { Position = at }; g.AddChild(p); return p; }

    /// Additive light quad material (beams, rays, curtains): bright at the top, or at the bottom with `up`.
    ShaderMaterial WGlowMat(Color c, float k = 0.4f, bool up = false) => Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
uniform vec3 col : source_color;
uniform float k = 0.4;
uniform float up = 0.0;
void fragment() { float e = smoothstep(0.0, 0.3, UV.x) * smoothstep(1.0, 0.7, UV.x); float v = mix(1.0 - UV.y, UV.y, up); ALBEDO = col * e * k * v * (0.85 + 0.15 * sin(TIME * 1.3 + UV.x * 5.0)); }",
        ("col", c), ("k", k), ("up", up ? 1f : 0f));

    /// A falling sheet of water on a quad.
    ShaderMaterial WFallMat(Color c) => Shade("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n" + W3Noise + @"
uniform vec3 col : source_color;
void fragment() {
  float f = w3fbm(vec2(UV.x * 9.0, UV.y * 2.5 - TIME * 1.6));
  float e = smoothstep(0.0, 0.18, UV.x) * smoothstep(1.0, 0.82, UV.x);
  ALBEDO = mix(col, vec3(1.0), smoothstep(0.45, 0.75, f));
  ALPHA = e * (0.55 + 0.4 * f);
}", ("col", c));

    /// Swaying blades (kelp, tall grass) for MultiMesh: the top moves most.
    ShaderMaterial WSwayMat(Color low, Color top, float amp) => Shade(@"shader_type spatial;
render_mode cull_disabled;
uniform vec3 low : source_color;
uniform vec3 top : source_color;
uniform float amp = 0.1;
varying float k;
void vertex() {
  vec3 o = MODEL_MATRIX[3].xyz;
  k = clamp(VERTEX.y + 0.5, 0.0, 1.0);
  float ph = o.x * 2.7 + o.z * 1.9;
  VERTEX.x += sin(TIME * 1.1 + ph + k * 2.0) * amp * k * k;
  VERTEX.z += cos(TIME * 0.8 + ph) * amp * 0.4 * k * k;
}
void fragment() { ALBEDO = mix(low, top, k); ROUGHNESS = 0.8; }", ("low", low), ("top", top), ("amp", amp));

    /// A radial web on a quad.
    ShaderMaterial WWebMat(Color c, float a = 0.8f) => Shade(@"shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform vec3 col : source_color;
uniform float a = 0.8;
void fragment() {
  vec2 q = UV - 0.5; float rr = length(q) * 2.0, an = atan(q.y, q.x);
  float spokes = smoothstep(0.025, 0.0, abs(sin(an * 6.0)) * rr);
  float rings = smoothstep(0.03, 0.0, abs(fract(rr * 6.0 + sin(an * 6.0) * 0.05) - 0.5) * 0.25);
  ALBEDO = col;
  ALPHA = clamp(spokes + rings, 0.0, 1.0) * smoothstep(1.0, 0.85, rr) * a;
}", ("col", c), ("a", a));

    /// A swirling disc on a quad (portals, vortices seen face on).
    ShaderMaterial WSwirlMat(Color a, Color b, float speed = 0.4f) => Shade(@"shader_type spatial;
render_mode unshaded, blend_add, fog_disabled, cull_disabled, depth_draw_never;
uniform vec3 ca : source_color;
uniform vec3 cb : source_color;
uniform float speed = 0.4;
void fragment() {
  vec2 q = (UV - 0.5) * 2.0; float rr = length(q);
  if (rr > 1.0) discard;
  float an = atan(q.y, q.x);
  float sw = fract(an / 6.2832 * 3.0 + log(rr + 0.05) * 1.2 - TIME * speed);
  float arm = smoothstep(0.42, 0.0, abs(sw - 0.5));
  ALBEDO = (mix(ca, cb, arm) * (0.35 + 0.65 * arm) + vec3(1.0) * smoothstep(0.32, 0.0, rr)) * smoothstep(1.0, 0.8, rr) * 1.2;
}", ("ca", a), ("cb", b), ("speed", speed));

    const string WPlanetCode = @"
varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() {
  vec2 q = vec2(atan(lp.z, lp.x) + TIME * 0.05, lp.y * 3.0);
  float land = smoothstep(0.5, 0.56, w3fbm(q * 2.0));
  float cloud = smoothstep(0.55, 0.75, w3fbm(q * 3.0 + vec2(TIME * 0.08, 0.0)));
  vec3 c = mix(vec3(0.05, 0.22, 0.55), vec3(0.2, 0.5, 0.2), land);
  ALBEDO = mix(c, vec3(1.0), cloud * 0.8);
  ROUGHNESS = 0.6;
  EMISSION = vec3(0.2, 0.5, 1.0) * pow(1.0 - abs(dot(NORMAL, VIEW)), 3.0) * 1.5;
}";

    /// A palm: a curved trunk and drooping fronds.
    void WPalm(Node3D g, Vector3 at, float h, Vector2 lean, Material trunk, Material leaf, Random r)
    {
        var p = at; var dir = Vector3.Up;
        for (int i = 0; i < 4; i++)
        {
            var q = p + dir * (h / 4);
            WRod(g, p, q, 0.016f, trunk, true, 6, 0.012f);
            p = q; dir = (dir + new Vector3(lean.X, 0, lean.Y) * 0.25f).Normalized();
        }
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * Mathf.Tau + Rf(r, 0, 0.4f);
            var tip = p + new Vector3(MathF.Cos(a) * h * 0.42f, -h * 0.12f, MathF.Sin(a) * h * 0.42f);
            var mid = p + new Vector3(MathF.Cos(a) * h * 0.22f, h * 0.04f, MathF.Sin(a) * h * 0.22f);
            WRod(g, p, mid, 0.022f, leaf, true, 4, 0.016f);
            WRod(g, mid, tip, 0.016f, leaf, true, 4, 0.003f);
        }
    }

    /// Pairs of glowing eyes.
    void WEyes(Node3D g, IEnumerable<Vector3> at, Material m, float size = 0.016f, float gap = 0.045f)
    {
        var xf = new List<Transform3D>();
        foreach (var c in at)
        {
            xf.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1.4f, 0.8f, 1) * size), c));
            xf.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(1.4f, 0.8f, 1) * size), c + new Vector3(gap, 0, 0)));
        }
        W3Many(g, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 4 }, m, xf, false);
    }

    /// A turning gear at `at`, lying flat (axis Y); `rotDeg` stands it up.
    Node3D WGear(Node3D g, Vector3 at, float rad, int teeth, float th, Material m, Vector3 rotDeg, float secs)
    {
        var holder = WPivot(g, at); holder.RotationDegrees = rotDeg;
        var gear = WPivot(holder, Vector3.Zero);
        W3Prop(gear, new CylinderMesh { TopRadius = rad, BottomRadius = rad, Height = th, RadialSegments = Math.Max(16, teeth * 2) }, m, Vector3.Zero);
        W3Prop(gear, new CylinderMesh { TopRadius = rad * 0.25f, BottomRadius = rad * 0.25f, Height = th * 1.6f, RadialSegments = 12 }, m, Vector3.Zero);
        var xf = new List<Transform3D>();
        for (int i = 0; i < teeth; i++)
        {
            float a = i / (float)teeth * Mathf.Tau;
            xf.Add(new Transform3D(new Basis(Vector3.Up, -a).Scaled(new Vector3(rad * 0.22f, th, rad * 0.16f)), new Vector3(MathF.Cos(a) * rad * 1.06f, 0, MathF.Sin(a) * rad * 1.06f)));
        }
        W3Many(gear, new BoxMesh { Size = Vector3.One }, m, xf);
        WSpin(gear, "y", secs);
        return holder;
    }
}
