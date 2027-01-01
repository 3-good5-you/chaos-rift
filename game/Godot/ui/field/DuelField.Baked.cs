using Godot;

namespace PoC.Game.UI;

/// Field Spell worlds as phones draw them (all 48, 2026-12-25). The camera never moves and almost all of a world
/// stands still, yet phones worked out its stone, leaves, light and shadows anew every frame: Umi 109 ms on a Galaxy A54.
/// Here a PC draws the world once (`Bake`) into two pictures, colour and distance. A phone shows them with one full-screen
/// quad and draws only what moves (particles, light shafts, animals, the sea) and the cards. The distance picture goes into the depth
/// buffer, so cards, effects and the mat's border still pass in front of and behind the world. None of the still parts'
/// shaders are ever prepared there.
public partial class DuelField
{
    const string BakeDir = "res://assets/baked/";
    const float BakeNear = 4f, BakeFar = 36f;   // metres from the camera the distance picture can hold

    internal sealed class BakedWorld
    {
        public string File = ""; public float Tan, Aspect; public int Seed;
        public readonly HashSet<string> Live = new(), Codes = new();   // parts that move (their place in the tree), and their shaders
        Task<(ImageTexture Colour, ImageTexture Depth, Vector2 Size)>? load;
        public bool Pulses;   // the distance picture's blue: how much each point's light rises and falls
        public Task<BakedParts?>? Parts;
        public bool Shown;   // on the table now: its pictures go when it does
        /// Its two pictures, read on a worker and sent to the graphics chip from the main thread, one a frame: 19 MB of graphics
        /// memory while the card is about. Never make a texture on a .NET worker: that froze a Galaxy A54 under constant
        /// garbage collections (2026-12-27); its other trouble with them is mended in the engine (tools/android_engine_patch.py).
        public Task<(ImageTexture Colour, ImageTexture Depth, Vector2 Size)> Load() => load ??= Send();
        async Task<(ImageTexture Colour, ImageTexture Depth, Vector2 Size)> Send()
        {
            var (c, d) = await Task.Run(() =>
            {
                var c = new Image(); c.LoadWebpFromBuffer(Godot.FileAccess.GetFileAsBytes(BakeDir + File + ".colour.bake"));
                if (c.GetFormat() != Image.Format.Rgba8) c.Convert(Image.Format.Rgba8);
                var d = new Image(); d.LoadWebpFromBuffer(Godot.FileAccess.GetFileAsBytes(BakeDir + File + ".depth.bake")); d.Convert(Pulses ? Image.Format.Rgba8 : Image.Format.Rg8);
                return (c, d);
            });
            using (c) using (d)
            {
                var tree = (SceneTree)Godot.Engine.GetMainLoop();
                var colour = ImageTexture.CreateFromImage(c);
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                var depth = ImageTexture.CreateFromImage(d);
                return (colour, depth, (Vector2)c.GetSize());
            }
        }
        /// Main thread. Freed now, not when .NET next collects.
        public void Forget()
        {
            if (!Shown && Parts is { IsCompleted: true } ps) { Parts = null; if (ps.Result is { } p) { foreach (var t in p.Tweens) if (t.IsValid()) t.Kill(); p.Root.Free(); } }
            if (Shown || load is not { IsCompleted: true } l) return;   // still being read: at the next look
            load = null;
            if (l.IsCompletedSuccessfully) { l.Result.Colour.Dispose(); l.Result.Depth.Dispose(); }
        }
        public bool Keeps(string code) => Codes.Contains(CodeKey(code));
    }

    static readonly bool bakedOn = phoneGpu && !OS.GetCmdlineUserArgs().Contains("--bake");
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, BakedWorld?> bakedWorlds = new();
    static string BakeName(string card) => new(card.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

    static ulong Fnv(string s) { ulong h = 14695981039346656037; foreach (char ch in s) { h ^= ch; h *= 1099511628211; } return h; }
    static string CodeKey(string code) => Fnv(code.Replace("\r\n", "\n")).ToString("x16");

    /// This card's baked world; null: none, it is built and drawn live. Any thread.
    internal static BakedWorld? BakedOf(string card) => !bakedOn ? null : bakedWorlds.GetOrAdd(card, c =>
    {
        string file = BakeName(c), info = BakeDir + file + ".info.bake";
        if (!Godot.FileAccess.FileExists(info)) return null;
        var b = new BakedWorld { File = file }; var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var line in Godot.FileAccess.GetFileAsString(info).Split('\n', StringSplitOptions.RemoveEmptyEntries))
            switch (line.Trim().Split(' '))
            {
                case ["view", var t, var a, var s]: b.Tan = float.Parse(t, inv); b.Aspect = float.Parse(a, inv); b.Seed = int.Parse(s); break;
                case ["pulse"]: b.Pulses = true; break;
                case ["live", var p]: b.Live.Add(p); break;
                case ["code", var k]: b.Codes.Add(k); break;
            }
        return b;
    });

    /// The pictures of the Field Spells in play or in a hand are made ready, the others' go. The parts that move only once all of
    /// their shaders are prepared, one by one (WarmLooks): built sooner, as the first hand was dealt, they asked for all of them at
    /// once, and the duel stood still for 0.9 to 1.1 s three times (Galaxy A54, 2026-12-27).
    void BakedAhead(HashSet<string> about)
    {
        W3Dot();   // the worlds' particles share it: made here, not on the worker that builds them (PartsOf)
        foreach (var c in about) if (BakedOf(c) is { } b) { _ = b.Load(); _ = seaNoise ??= Task.Run(SeaNoise); if (!b.Shown && !WorldPending(c) && FieldWorlds().TryGetValue(c, out var w)) _ = PartsOf(b, w.Build); }   // the one on the table needs no second set
        foreach (var (c, b) in bakedWorlds) if (b != null && !about.Contains(c)) b.Forget();
    }

    /// The duel is left: all of them go.
    static void BakedGone() { foreach (var b in bakedWorlds.Values) if (b != null) { b.Shown = false; b.Forget(); } while (tweens.TryDequeue(out var t)) t.Kill(); }

    /// Everything of a baked world that can be had while the table is still alive. False: this card's world is drawn live.
    async Task<bool> BakedReady(string card)
    {
        if (BakedOf(card) is not { } b || !BakeFits(b)) return false;
        await Task.WhenAll(b.Load(), seaNoise ??= Task.Run(SeaNoise), PartsOf(b, FieldWorlds()[card].Build));
        return true;
    }

    /// The picture covers this screen (wider or squarer ones than it was baked for draw the world live).
    bool BakeFits(BakedWorld b) => BakeScale(b) is var k && k.X <= 1.001f && k.Y <= 1.001f;
    Vector2 BakeScale(BakedWorld b)
    {
        float t = Mathf.Tan(Mathf.DegToRad(cam.Fov) / 2), a = GetViewport().GetVisibleRect().Size.Aspect();
        return new Vector2(t * a / (b.Tan * b.Aspect), t / b.Tan);
    }

    // ---------------------------------------------------------------- showing one

    [ThreadStatic] static BakedWorld? stub;   // set while a baked world's builder runs: what is in the picture gets no shader (Shade, Ground, W3Many)
    static readonly ShaderMaterial stubMat = new();
    // Copies and big meshes are only filled, and plain materials only made, for the parts that are kept: nine tenths of the
    // builder's time went into things thrown away at once.
    static readonly List<(Node3D Of, Action Fill)> stubFill = new();
    static readonly Dictionary<Material, Func<Material>> stubLater = new();
    static Material StubMaterial(Func<Material> make) { var m = new ShaderMaterial(); stubLater[m] = make; return m; }

    internal const string BackdropCode = @"shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_always;
uniform sampler2D colour : filter_linear, repeat_disable;
uniform sampler2D dist : filter_nearest, repeat_disable;
global uniform float table_dim;
uniform vec2 half_view = vec2(0.46, 0.19);   // the picture's, at distance 1
uniform mat4 to_home;                        // from the world to the camera the picture was drawn from
uniform mat4 from_home;
uniform float court = -0.07;
uniform vec2 texel = vec2(0.0004, 0.0009);
varying vec3 at_home;
void vertex() {
  // Summons and hits shake the camera, some lean it in: the picture stays with the table then, not with the screen. Each
  // corner's sight line meets the court, and that point is looked up as the resting camera saw it (linear, so exact between corners).
  vec2 ndc = VERTEX.xy * 2.0; POSITION = vec4(ndc, 1.0, 1.0);
  vec3 eye = INV_VIEW_MATRIX[3].xyz, ray = (INV_VIEW_MATRIX * vec4(ndc.x / PROJECTION_MATRIX[0][0], ndc.y / PROJECTION_MATRIX[1][1], -1.0, 0.0)).xyz;
  at_home = (to_home * vec4(eye * ray.y + ray * (court - eye.y), ray.y)).xyz;
}
void fragment() {
  vec2 uv = vec2(at_home.x, -at_home.y) / (-at_home.z * half_view) * 0.5 + 0.5;
  float sway = texture(colour, uv).a;
  vec2 w = vec2(sin(TIME * 1.1 + uv.x * 23.0 + uv.y * 9.0), 0.6 * sin(TIME * 1.7 + uv.y * 31.0 - uv.x * 7.0));
  vec3 c = texture(colour, uv + w * texel * sway * 2.0).rgb, z = texture(dist, uv).rgb, hot = max(c - 0.95, vec3(0.0));
  c = (c * c * 2.0 + hot * hot * 1600.0) * (1.0 + z.b * sin(TIME * 1.5 + uv.x * 25.0 + uv.y * 17.0));   // lamps and lava are brighter than 1; runes and cracks that pulse in place
  ALBEDO = c * (1.0 - table_dim * 0.85);   // big moments darken the table (SetDark)
  float d = 4.0 + 32.0 * (z.r * 65280.0 + z.g * 255.0) / 65535.0;
  vec4 clip = PROJECTION_MATRIX * (VIEW_MATRIX * (from_home * vec4(at_home * ((d + 0.015) / -at_home.z), 1.0)));   // where that point lies for the camera as it is now, or a shake hides the cards
  DEPTH = clip.z / clip.w;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
  DEPTH = DEPTH * 0.5 + 0.5;   // OpenGL's depth runs from -1
  ALBEDO = pow(ALBEDO, vec3(1.0 / 2.2));   // and it shows colours as they are written, not as light
#endif
}
//phone";

    /// The cards' shadows on the picture: a clear sheet over the court that only turns dark where the sun is blocked.
    internal const string CatcherCode = @"shader_type spatial;
render_mode blend_mix, depth_draw_never, specular_disabled, ambient_light_disabled, fog_disabled, cull_back;
uniform float dark = 0.6;
void fragment() { ALBEDO = vec3(0.0); ROUGHNESS = 1.0; ALPHA = 1.0; }
void light() { if (LIGHT_IS_DIRECTIONAL) ALPHA = dark * (1.0 - ATTENUATION); }
//phone";

    const string SeaMark = "float sfbm(vec2 p)";
    static bool IsSea(string code) => code.Contains(SeaMark);

    // Drifting mist: the four octaves of noise it is made of come out of the same ready-made picture with one read.
    static readonly System.Text.RegularExpressions.Regex Fbm = new(@"(\n)float w3fbm\(vec2 p\) \{[^\n]*\}(?=\n)");
    static string Mode(string code) => System.Text.RegularExpressions.Regex.Match(code, @"const int mode = (\d+);").Groups[1].Value;
    /// A flat ground whose glow wanders (caustics, circuits, cracks), with rain rings or racing lines: only that, as a layer over the picture.
    internal static string GroundLayer(string code)
    {
        string mode = Mode(code), one = OneLook(code[..^GroundMark.Length]);
        const string end = "  ALBEDO = c; ROUGHNESS = rough; SPECULAR = 0.6; EMISSION = em;";
        if (!one.Contains(end)) GD.PushError("GroundLayer: the shader's text changed");
        string put = mode switch
        {
            "35" => "  ALBEDO = lc * lum + (red ? vec3(0.6, 0.02, 0.01) : vec3(0.0)) * 0.5 * grid_glow; ALPHA = line * 0.95;",
            "41" => "  ALBEDO = em + ringc * lum;", "45" => "  ALBEDO = vec3(ring * 0.12 * pud * 0.85) * lum;", _ => "  ALBEDO = em;",
        };
        return Fbm.Replace(one.Replace("render_mode cull_back;", $"render_mode unshaded, {(mode == "35" ? "blend_mix" : "blend_add")}, depth_draw_never, shadows_disabled, fog_disabled, cull_back;")
            .Replace("varying vec3 wpos;", "uniform vec3 lum = vec3(0.6);\nglobal uniform float table_dim;\nvarying vec3 wpos;")
            .Replace("if (d < 0.0) { c = stone", "if (d < 0.0) { " + (mode == "35" ? "line = 0.0; " : mode == "41" ? "ringc = vec3(0.0); " : "") + "c = stone")   // the card zones are plain slabs
            // the look's own names end with its braces, the last line is outside them
            .Replace("    c += vec3(0.5, 0.42, 0.7) * smoothstep(0.02, 0.0, abs(length(rf) - ph * 0.3)) * (1.0 - ph) * 0.3;", "    ringc = vec3(0.5, 0.42, 0.7) * smoothstep(0.02, 0.0, abs(length(rf) - ph * 0.3)) * (1.0 - ph) * 0.3;")
            .Replace("    float ring = smoothstep(0.04, 0.0, abs(length(rf) - ph * 0.4))", "    ring = smoothstep(0.04, 0.0, abs(length(rf) - ph * 0.4))").Replace("    float pud = ", "    pud = ")
            .Replace("    float line = smoothstep(w * 0.5", "    line = smoothstep(w * 0.5").Replace("    bool red = ", "    red = ").Replace("    vec3 lc = red", "    lc = red")
            .Replace("vec3 em = vec3(0.0);", "vec3 em = vec3(0.0);" + (mode switch { "35" => " float line = 0.0; bool red = false; vec3 lc = vec3(0.0);", "41" => " vec3 ringc = vec3(0.0);", "45" => " float ring = 0.0, pud = 0.0;", _ => "" }))
            .Replace(end, put + " ALBEDO *= 1.0 - table_dim * 0.85;"), mode is "29" or "30" ? FbmReady : "$0", 1) + PhoneMark;   // cracks and patches lie where the picture has them
    }
    /// The same ground for the picture: without what the layer draws.
    static string GroundStill(string code) => (Mode(code) switch
    {
        "35" => code.Replace("float seg = smoothstep(", "float seg = 0.0 * smoothstep("), "41" or "45" => code.Replace("float ph = fract(TIME * 0.9", "float ph = 1.0 + 0.0 * fract(TIME * 0.9"), _ => code,
    }).Replace("EMISSION = em;", Mode(code) == "35" ? "EMISSION = em;" : "EMISSION = vec3(0.0);") + "//phone";

    const string FbmReady = "$1uniform sampler2D ready : filter_linear_mipmap, repeat_enable;\nfloat w3fbm(vec2 p) { return texture(ready, p / 16.0).r; }";
    /// The sea keeps its swells; its foam and ripples come from one ready-made picture and its light is worked out by hand
    /// (two lamps, the sun, the sky's mirror), not by the engine's full lighting.
    static string BakedCode(string code)
    {
        if (code.EndsWith(GroundMark)) return GroundLayer(code);
        // Drifting mist only. Vortexes, nebulas, lava and rivers keep the noise they were made with: other noise put their colours
        // elsewhere (Otherworld) and saved nothing that could be measured (48 worlds, PC, 2026-12-25).
        if (!IsSea(code)) return !code.Contains("blend_mix") ? code : Fbm.Replace(code, FbmReady, 1) is var c && c != code ? c + PhoneMark : code;
        int f = code.LastIndexOf("void fragment()");
        return code[..f].Replace("render_mode cull_disabled;", "render_mode cull_disabled, unshaded, shadows_disabled, fog_disabled;").Replace("render_mode cull_disabled, blend_mix,", "render_mode unshaded, shadows_disabled, fog_disabled, cull_disabled, blend_mix,")
            .Replace("  wp = w + disp;\n", "  wp = w + disp; vn = NORMAL;\n  rim = vec3(0.0); for (int i = 0; i < 2; i++) { vec3 to = lamp_at[i].xyz - wp; float d = length(to); float o = d / lamp_at[i].w; o = max(1.0 - o * o * o * o, 0.0); rim += lamp_col[i] * o * o / max(d, 0.1) * max(dot(vn, to / d), 0.0); }\n")
            .Replace("varying float crest;", "global uniform float table_dim;\nuniform sampler2D ready : filter_linear_mipmap, repeat_enable;\nuniform vec4 lamp_at[2];\nuniform vec3 lamp_col[2];\nuniform vec3 amb;\nuniform vec3 sun;\nuniform vec3 sun_dir;\nuniform vec3 sky;\nvarying vec3 vn; varying vec3 rim;\nvarying float crest;") + @"void fragment() {
  vec2 p = wp.xz;
  float n = texture(ready, (p * 1.5 + vec2(TIME * 0.2, TIME * 0.1)) / 16.0).r;
  float sd = sdv;
  float ring = fract(TIME * 0.25);
  float shoreF = smoothstep(0.3, 0.0, sd + (n - 0.5) * 0.35) * (0.55 + 0.45 * sin(TIME * 1.3 - sd * 6.0)) + smoothstep(0.12, 0.0, abs(sd - 0.45 - 0.25 * ring) + (n - 0.5) * 0.2) * 0.6 * sin(3.1416 * ring);
  float crestF = smoothstep(0.45, 0.85, crest + (n - 0.5) * 0.5) * smoothstep(0.06, 0.2, amp);
  float reefF = reef > 0.0 ? smoothstep(0.4, 0.0, abs(sd - reef) + (n - 0.5) * 0.35) * (0.55 + 0.45 * sin(TIME * 0.9 - p.x * 0.5)) : 0.0;
  float streak = texture(ready, (p * vec2(3.0, 1.2) + n * 2.0 + TIME * 0.05) / 16.0).r;
  float foam = smoothstep(0.35, 0.75, clamp((crestF + shoreF + reefF) * foam_amt, 0.0, 1.0) * (0.35 + 0.8 * streak));
  vec3 c = mix(shallow, deep, smoothstep(0.0, 3.0, sd));
  c *= 0.6 + 0.55 * smoothstep(-0.9, 0.9, crest);
  c += shallow * 0.35 * smoothstep(0.3, 0.95, crest);
  c = mix(c, foamc, foam);
  vec2 rp = texture(ready, (p * 6.0 + vec2(TIME * 0.4, -TIME * 0.3)) / 16.0).gb - 0.5;
  vec3 wn = normalize(vn + vec3(rp.x, 0.0, -rp.y) * 0.5);
  vec3 see = normalize(CAMERA_POSITION_WORLD - wp);
  float fres = 0.056 + 0.944 * pow(1.0 - max(dot(wn, see), 0.0), 5.0);
  float glint = pow(max(dot(wn, normalize(see + sun_dir)), 0.0), 7000.0) * 5.0;
  float mirror = smoothstep(0.38, 0.68, texture(ready, wn.xz * 0.3).r);   // the sky's clouds, bent by the ripples
  ALBEDO = c * (amb + sun * max(dot(wn, sun_dir), 0.0) + rim) + (sky * fres * (0.5 + 2.2 * mirror) + sun * glint) * (1.0 - foam);
  ALBEDO *= 1.0 - table_dim * 0.85;
" + (code.Contains("ALPHA =") ? "  ALPHA = max(mix(1.0 - clear, 0.97, smoothstep(0.2, 3.5, sd)), foam);\n" : "") + "}" + PhoneMark;
    }

    /// Every shader a phone needs for this card's world, from the texts on its warm list.
    internal static IEnumerable<string> BakedLooks(BakedWorld b, string code) => b.Keeps(code) ? new[] { BakedCode(code) } : Array.Empty<string>();

    static Task<Image>? seaNoise; static ImageTexture? seaReady;
    /// Foam and ripple noise that repeats every 16 units: r = four octaves, g and b = one octave, apart.
    static ImageTexture SeaReady() => seaReady ??= ImageTexture.CreateFromImage((seaNoise ??= Task.Run(SeaNoise)).Result);   // main thread
    static Image SeaNoise()
    {
        const int S = 512; var px = new byte[S * S * 4];
        static float N(float x, float y, int wrap, int seed)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float H(int a, int b) => W3H(((a % wrap) + wrap) % wrap + seed, ((b % wrap) + wrap) % wrap + seed * 1.7f);
            return Mathf.Lerp(Mathf.Lerp(H(ix, iy), H(ix + 1, iy), fx), Mathf.Lerp(H(ix, iy + 1), H(ix + 1, iy + 1), fx), fy);
        }
        Parallel.For(0, S, y =>
        {
            for (int x = 0; x < S; x++)
            {
                float u = x * 16f / S, v = y * 16f / S, f = 0, a = 0.5f; int o = (y * S + x) * 4;
                for (int i = 0; i < 4; i++) { f += a * N(u * (1 << i), v * (1 << i), 16 << i, 11 + 40 * i); a *= 0.5f; }
                px[o] = (byte)(f * 255); px[o + 1] = (byte)(N(u, v, 16, 3) * 255); px[o + 2] = (byte)(N(u, v, 16, 70) * 255); px[o + 3] = 255;
            }
        });
        var img = Image.CreateFromData(S, S, false, Image.Format.Rgba8, px); img.GenerateMipmaps();
        return img;
    }

    static Vector3 Lin(Color c, float e) { var l = c.SrgbToLinear(); return new Vector3(l.R, l.G, l.B) * e; }

    /// The parts of a baked world that stay live, built by its own builder and not yet in the scene.
    internal sealed class BakedParts
    {
        public readonly Node3D Root = new() { Name = "Live" };
        public readonly List<(double, Action)> Later = new(); public readonly List<Tween> Tweens = new();
        public List<Node3D> Grow = new(); public List<GpuParticles3D> Fx = new();
    }
    [ThreadStatic] static BakedParts? parts;   // on the worker that builds them: Tmp, After, Twn and InSight look here
    (Transform3D Eye, float Fov, float Aspect) seen;   // the resting camera, for that worker
    static readonly object partsGate = new();
    const int FrameParts = 2;   // what the table's own opened frame puts before a world's parts (W3Frame): their paths count from there

    // Only the main thread may make a tween. Some are kept ready, paused; the worker asks for more and _Process brings them.
    static readonly System.Collections.Concurrent.ConcurrentQueue<Tween> tweens = new(); static volatile bool tweensWanted;
    void TweensAhead() { if (!tweensWanted) return; tweensWanted = false; for (int i = 0; i < 24; i++) { var t = GetTree().CreateTween(); t.Pause(); tweens.Enqueue(t); } }
    /// n.CreateTween(), also while a world is built on a worker.
    static Tween Twn(Node n)
    {
        if (parts == null) return n.CreateTween();
        Tween? t; for (int i = 0; !tweens.TryDequeue(out t); i++) { if (i > 5000) throw new TimeoutException("no tweens"); tweensWanted = true; System.Threading.Thread.Sleep(2); }
        t.BindNode(n); parts.Tweens.Add(t); return t;
    }

    /// Builds this world's live parts on a worker, once until they are used: its builder places every stone and blade of the
    /// whole world to get at them, 10-300 ms on a PC, and all of that was behind the still (2026-12-25).
    Task PartsOf(BakedWorld b, Action<Random> build)
    {
        if (b.Parts != null) return b.Parts;
        var rest = cam.GetCameraTransform(); rest.Origin += camHome - cam.Position; seen = (rest, cam.Fov, GetViewport().GetVisibleRect().Size.Aspect());
        return b.Parts = Task.Run(() =>
        {
            lock (partsGate)
            {
                var was = System.Threading.Thread.CurrentThread.Priority; var p = new BakedParts();
                System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.BelowNormal; GodotThread.SetThreadSafetyChecksEnabled(false);   // none of these nodes is in the scene
                try
                {
                    w3Rise.Clear(); w3Grow.Clear(); w3Fx.Clear(); stubFill.Clear(); stubLater.Clear();
                    parts = p; stub = b; build(new Random(b.Seed)); stub = null;
                    bool Keep(Node n, string path)
                    {
                        bool any = b.Live.Contains(path) || n is Light3D; if (any && n is GeometryInstance3D g && g.MaterialOverride == stubMat) GD.PushError($"baked world {b.File}: part {path} moves and has no shader (bake it again)");
                        int i = 0; foreach (var c in n.GetChildren()) { if (Keep(c, path + "/" + i++)) any = true; else { n.RemoveChild(c); c.Free(); } }
                        return any;
                    }
                    int at = FrameParts; foreach (var n in p.Root.GetChildren()) if (!Keep(n, at++.ToString())) { p.Root.RemoveChild(n); n.Free(); }
                    foreach (var (n, fill) in stubFill) if (IsInstanceValid(n) && p.Root.IsAncestorOf(n)) fill();
                    var made = new Dictionary<Material, Material>();
                    foreach (var g in p.Root.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>())
                        if (g.MaterialOverride is { } later && stubLater.TryGetValue(later, out var make)) g.MaterialOverride = made.TryGetValue(later, out var had) ? had : made[later] = make();
                    p.Grow = w3Grow.Where(IsInstanceValid).ToList(); p.Fx = w3Fx.Where(IsInstanceValid).ToList();
                    return p;
                }
                catch (Exception e) { GD.PushError($"baked world {b.File}: {e}"); p.Root.Free(); return null; }   // its picture alone
                finally { parts = null; stub = null; stubFill.Clear(); stubLater.Clear(); GodotThread.SetThreadSafetyChecksEnabled(true); System.Threading.Thread.CurrentThread.Priority = was; }
            }
        });
    }

    /// Puts a baked world up: its picture, the sheet that takes the cards' shadows, and its live parts.
    (List<Node3D>, List<GpuParticles3D>) BakedOn(BakedWorld b)
    {
        var up = fwUp!; int frame = up.Root.GetChildCount();
        up.Baked = true; if (frame != FrameParts) GD.PushError($"BakedOn: {frame} frame parts, not {FrameParts}: bake all worlds again");
        var p = b.Parts?.Result; b.Parts = null;
        if (p != null)
        {
            up.Root.AddChild(p.Root);
            foreach (var t in p.Tweens) if (t.IsValid()) t.Play();
            foreach (var (s, a) in p.Later) After(s, a);
        }
        SeaLight(up.Root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Select(x => x.MaterialOverride).OfType<ShaderMaterial>().Where(m => m.Shader?.Code.Contains("uniform sampler2D ready") == true));
        var (amb, day, toSun) = WorldLight();
        var (ct, dt, size) = b.Load().Result; b.Shown = true;   // there already (BakedReady)
        var rest = cam.GetCameraTransform(); rest.Origin += camHome - cam.Position;   // where it rests, should it be shaking now
        var show = MenuBase.Mat(BackdropCode, ("colour", ct), ("dist", dt), ("half_view", new Vector2(b.Tan * b.Aspect, b.Tan)), ("to_home", new Projection(rest.AffineInverse())), ("from_home", new Projection(rest)), ("court", CZoneY), ("texel", Vector2.One / size)); show.RenderPriority = -10;
        Tmp(new MeshInstance3D { Name = "Backdrop", Mesh = new QuadMesh(), MaterialOverride = show, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-50, -50, -50), new Vector3(100, 100, 100)) }, world);
        up.Restore.Add(() => { show.SetShaderParameter("colour", default(Variant)); show.SetShaderParameter("dist", default(Variant)); b.Shown = false; });
        float Lum(Vector3 v) => v.Dot(new Vector3(0.21f, 0.72f, 0.07f)); float lit = Lum(day) * toSun.Y;
        if (RenderingServer.GetRenderingDevice() != null)   // OpenGL can't make a light() see-through: the sheet was black (old Adreno phones, Loading)
            Tmp(new MeshInstance3D { Name = "Shadows", Mesh = new PlaneMesh { Size = new Vector2(OpenHX * 2, OpenHZ * 2) }, Position = new Vector3(0, CZoneY + 0.002f, 0), MaterialOverride = MenuBase.Mat(CatcherCode, ("dark", lit / (lit + Lum(amb)))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, world);
        return (p?.Grow ?? new(), p?.Fx ?? new());
    }
    (Vector3 Amb, Vector3 Day, Vector3 ToSun) WorldLight()
    {
        var env = world.GetChildren().OfType<WorldEnvironment>().First().Environment; var sun = world.GetChildren().OfType<DirectionalLight3D>().First();
        return (Lin(env.AmbientLightColor, env.AmbientLightEnergy), Lin(sun.LightColor, sun.LightEnergy), sun.GlobalBasis.Z.Normalized());
    }
    void SeaLight(IEnumerable<ShaderMaterial> seas)
    {
        var (amb, day, toSun) = WorldLight(); var lamps = world.GetChildren().OfType<OmniLight3D>().Take(2).ToArray();
        foreach (var m in seas)
        {
            m.SetShaderParameter("ready", SeaReady()); m.SetShaderParameter("lum", amb + day * Math.Max(0, toSun.Y)); m.SetShaderParameter("amb", amb); m.SetShaderParameter("sun", day); m.SetShaderParameter("sun_dir", toSun); m.SetShaderParameter("sky", bakeSky);
            m.SetShaderParameter("lamp_at", lamps.Select(l => new Vector4(l.GlobalPosition.X, l.GlobalPosition.Y, l.GlobalPosition.Z, l.OmniRange)).ToArray());
            m.SetShaderParameter("lamp_col", lamps.Select(l => Lin(l.LightColor, l.LightEnergy)).ToArray());
        }
    }
    static Vector3 bakeSky = new(0.05f, 0.11f, 0.15f);

    // ---------------------------------------------------------------- baking one (PC, `--bake`)

    static readonly System.Text.RegularExpressions.Regex Function = new(@"\b(?:void|float|vec[234]) (\w+)\([^)]*\)\s*\{");
    static readonly System.Text.RegularExpressions.Regex Pulse = new(@"[\d.]+ [+-] [\d.]+ \* sin\([^;\n]*TIME[^;\n]*");
    // flags, wings, kelp, swamp water, fish: their corners move further than the picture's sway can
    static readonly string[] FarMovers = { "sin(UV.x * 7.0 - TIME * 4.5 + seed)", "sin(TIME * 0.9 + ph + UV.y * 3.0) * 0.35", "sin(TIME * 11.0 + ph", "* 0.12 * flutter", "sin(UV.y * 6.0 - TIME * 3.2 + seed)", "sin(TIME * 1.6 + seed + UV.y * 3.0)", "float a1 = w.x * 1.1 + w.z * 0.3 + TIME" };
    /// What a shader does with time: 0 nothing, or its corners sway a little (in the picture), 1 its light rises and falls in
    /// place (in the picture too), 2 it flows (live).
    internal static int Moves(string code)
    {
        if (FarMovers.Any(code.Contains)) return 2;
        string c = OneLook(code); int f = c.IndexOf("void fragment()"); if (f < 0) return 0;
        string before = c[..f]; c = c[f..]; bool sways = before.Contains("TIME");
        foreach (System.Text.RegularExpressions.Match m in Function.Matches(before))   // what it calls counts, the wind of vertex() doesn't
        {
            int depth = 1, i = m.Index + m.Length; for (; i < before.Length && depth > 0; i++) depth += before[i] == '{' ? 1 : before[i] == '}' ? -1 : 0;
            if (m.Groups[1].Value != "vertex" && before[m.Index..i].Contains("TIME") && c.Contains(m.Groups[1].Value + "(")) return 2;
        }
        if (!c.Contains("TIME")) return 0;
        return Pulse.Replace(c, "").Contains("TIME") || code.Contains("blend_") ? 2 : sways ? 0 : 1;
    }
    /// The part of the screen a box covers.
    Rect2 ScreenBox(Aabb box)
    {
        var r = new Rect2(cam.UnprojectPosition(box.Position), Vector2.Zero);
        for (int i = 0; i < 8; i++) if (!cam.IsPositionBehind(box.GetEndpoint(i))) r = r.Expand(cam.UnprojectPosition(box.GetEndpoint(i)));
        return r;
    }

    /// Draws the world that is up into its two pictures from the phone's camera: a 1080-line screen 2.4 wide, and a tenth more in
    /// height, for when the camera shakes.
    public async Task Bake(string dir)
    {
        var up = fwUp!; const int H = 1188, W = 2592, X = 2; float tan = Mathf.Tan(Mathf.DegToRad(cam.Fov) / 2) * 1.1f; var inv = System.Globalization.CultureInfo.InvariantCulture;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
        // what moves by itself, what light shines through, and particles stay live
        var parts = new List<(string Path, Node3D N)>();
        void Walk(Node n, string path) { if (n is Node3D d) parts.Add((path, d)); int i = 0; foreach (var c in n.GetChildren()) Walk(c, path + "/" + i++); }
        int at = 0; foreach (var n in up.Root.GetChildren()) { if (at >= up.Frame) Walk(n, at.ToString()); at++; }
        var was = parts.Select(p => p.N.GlobalTransform).ToList(); var moved = new HashSet<Node3D>();
        for (int s = 0; s < 12; s++) { await Wait(0.5); for (int i = 0; i < parts.Count; i++) if (!parts[i].N.GlobalTransform.IsEqualApprox(was[i])) moved.Add(parts[i].N); }
        static string Code(Node3D n) => n.HasMeta("code") ? n.GetMeta("code").AsString() : (n as GeometryInstance3D)?.MaterialOverride is ShaderMaterial { Shader: { } s } ? SourceOf(s) : "";
        // Its colours move (water, lava, mist, beams): live. Only its corners do (leaves in the wind): in the picture, which sways
        // there. A glow or a glass that stands still goes into the picture too, unless it hangs in front of the table's middle.
        var court = ScreenBox(new Aabb(new Vector3(-OpenHX, CZoneY, -OpenHZ), new Vector3(OpenHX * 2, 0.3f, OpenHZ * 2)));
        bool Before(Node3D n) => ScreenBox(n.GlobalTransform * ((GeometryInstance3D)n).GetAabb()).Intersects(court);
        var live = parts.Where(p => p.N is GeometryInstance3D && (p.N is GpuParticles3D || moved.Contains(p.N) || Code(p.N) is var c && (IsSea(c) || Moves(c) == 2 || (c.Contains("blend_add") || c.Contains("blend_mix")) && Before(p.N)))).ToList();
        var sea = live.Where(p => p.N is MeshInstance3D or MultiMeshInstance3D && Code(p.N) is var c && c != "" && !c.EndsWith(GroundMark) && !c.Contains("blend_") && !c.Contains("ALPHA =")).Select(p => p.N).ToList();   // solid: the picture has a hole where nothing lies under it

        // only the world itself: no cards, no mat, none of its border
        foreach (var n in world.GetChildren().OfType<Node3D>().Where(n => n != up.Root && n is not (Light3D or Camera3D))) n.Visible = false;
        for (int i = 0; i < up.Frame; i++) ((Node3D)up.Root.GetChild(i)).Visible = false;
        foreach (var (_, n) in live)
            if (Code(n) is var c && c.EndsWith(GroundMark)) { var m = (ShaderMaterial)((GeometryInstance3D)n).MaterialOverride; var s = new ShaderMaterial { Shader = ShaderOf(GroundStill(c)) }; foreach (var u in m.Shader.GetShaderUniformList()) { var k = u.AsGodotDictionary()["name"].AsString(); if (k != "noise_cells" && m.GetShaderParameter(k) is { VariantType: not Variant.Type.Nil } v) s.SetShaderParameter(k, v); } n.SetMeta("code", c); ((GeometryInstance3D)n).MaterialOverride = s; }
            else n.Visible = false;

        var env = (Godot.Environment)world.GetChildren().OfType<WorldEnvironment>().First().Environment.Duplicate();
        env.GlowEnabled = false; env.TonemapMode = Godot.Environment.ToneMapper.Linear; env.TonemapExposure = 1;
        SubViewport View(int k, Viewport.Msaa aa)
        {
            var v = new SubViewport { Size = new Vector2I(W * k, H * k), World3D = GetViewport().FindWorld3D(), UseHdr2D = true, Msaa3D = aa, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(v); v.AddChild(new Camera3D { Fov = Mathf.RadToDeg(2 * Mathf.Atan(tan)), HOffset = cam.HOffset, VOffset = cam.VOffset, Near = cam.Near, Far = cam.Far, Environment = env });
            v.GetChild<Camera3D>(0).GlobalTransform = cam.GlobalTransform; v.GetChild<Camera3D>(0).Current = true;
            return v;
        }
        static Half[] Px(Image img) { img.Convert(Image.Format.Rgbah); return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(img.GetData()).ToArray(); }
        var big = View(X, Viewport.Msaa.Msaa4X);
        async Task<Half[]> Shot() { await Frames(3); var img = big.GetTexture().GetImage(); img.Resize(W, H, Image.Interpolation.Bilinear); return Px(img); }

        // how far each point sways: what changes from moment to moment, spread a little
        var pulsing = parts.Where(p => p.N is GeometryInstance3D && !live.Any(l => l.N == p.N) && Moves(Code(p.N)) == 1).Select(p => (GeometryInstance3D)p.N).ToHashSet();
        var moments = new List<Half[]>(); for (int i = 0; i < (pulsing.Count > 0 ? 7 : 4); i++) { moments.Add(await Shot()); await Wait(0.6); }
        var pulse = new float[W * H]; bool pulses = false;
        if (pulsing.Count > 0)
        {
            // which points belong to what pulses: everything else black, once
            Material Flat(string c) => new ShaderMaterial { Shader = new Shader { Code = $"shader_type spatial;\nrender_mode unshaded, cull_disabled;\nvoid fragment() {{ ALBEDO = vec3({c}); }}" } };
            var (white, black) = (Flat("1.0"), Flat("0.0")); var put = new List<(GeometryInstance3D G, Material Was, bool On)>();
            foreach (var g in up.Root.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()) { put.Add((g, g.MaterialOverride, g.Visible)); if (Code(g).Contains("blend_") || Code(g) == "" && g is not (MeshInstance3D or MultiMeshInstance3D)) g.Visible = false; g.MaterialOverride = pulsing.Contains(g) ? white : black; }
            var of = await Shot(); foreach (var (g, m, on) in put) { g.MaterialOverride = m; g.Visible = on; }
            Parallel.For(0, W * H, i =>
            {
                if ((float)of[i * 4] < 0.5f) return;
                float lo = float.MaxValue, hi = 0; foreach (var m in moments) { float l = 0.21f * (float)m[i * 4] + 0.72f * (float)m[i * 4 + 1] + 0.07f * (float)m[i * 4 + 2]; lo = MathF.Min(lo, l); hi = MathF.Max(hi, l); }
                float a = (hi - lo) / MathF.Max(hi + lo, 1e-4f); if (a < 0.04f || hi < 0.01f) return;
                pulse[i] = a; pulses = true;
            });
        }
        var sway = new float[W * H];
        Parallel.For(0, W * H, i => { float d = 0; for (int m = 1; m < moments.Count; m++) for (int c = 0; c < 3; c++) d = MathF.Max(d, MathF.Abs(MathF.Sqrt(MathF.Max(0, (float)moments[m][i * 4 + c])) - MathF.Sqrt(MathF.Max(0, (float)moments[0][i * 4 + c])))); sway[i] = d > 0.03f && pulse[i] == 0 ? 1 : 0; });
        float[] Blur(float[] a, int r, bool across) { var o = new float[a.Length]; Parallel.For(0, across ? H : W, l => { int n = across ? W : H; float sum = 0; int I(int k) => across ? l * W + k : k * W + l; for (int k = -r; k < n; k++) { if (k + r < n) sum += a[I(k + r)]; if (k - r - 1 >= 0) sum -= a[I(k - r - 1)]; if (k >= 0) o[I(k)] = sum / (2 * r + 1); } }); return o; }
        sway = Blur(Blur(sway, 7, true), 7, false); sway = Blur(Blur(sway, 5, true), 5, false);

        var col = await Shot();
        if (pulses) Parallel.For(0, W * H, i => { if (pulse[i] > 0) for (int c = 0; c < 3; c++) { float sum = 0; foreach (var m in moments) sum += (float)m[i * 4 + c]; col[i * 4 + c] = (Half)(sum / moments.Count); } });
        big.QueueFree();

        var small = View(1, Viewport.Msaa.Disabled);
        small.GetChild(0).AddChild(new MeshInstance3D { Mesh = new QuadMesh(), CustomAabb = new Aabb(new Vector3(-50, -50, -50), new Vector3(100, 100, 100)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new ShaderMaterial { RenderPriority = 127, Shader = new Shader { Code = @"shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_mix;
uniform sampler2D deep : hint_depth_texture, filter_nearest;
void vertex() { POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0); }
void fragment() { vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(deep, SCREEN_UV).r, 1.0); float d = clamp((-v.z / v.w - 4.0) / 32.0, 0.0, 1.0) * 1024.0; ALBEDO = vec3(floor(d) / 1024.0, fract(d), 0.0); ALPHA = 1.0; }" } } });
        // in two parts: the view keeps 11 bits of a number, a centimetre at this distance
        async Task<float[]> Far() { await Frames(6); using var img = small.GetTexture().GetImage(); var px = Px(img); var d = new float[W * H]; Parallel.For(0, W * H, i => d[i] = (float)px[i * 4] + (float)px[i * 4 + 1] / 1024); return d; }
        var dist = await Far();
        // Lily pads lie a centimetre above water that stays live, and the picture is shown 1.5 cm further off than it was: what
        // lies that close over moving water is put 3 cm nearer.
        var flows = sea.Where(n => !moved.Contains(n)).ToHashSet();
        if (flows.Count > 0)
        {
            var on = new List<(GeometryInstance3D G, bool Was)>();
            foreach (var g in up.Root.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()) { on.Add((g, g.Visible)); g.Visible = flows.Contains(g); }
            var water = await Far();
            foreach (var (g, was2) in on) g.Visible = was2;
            Parallel.For(0, W * H, i => { float w = water[i], d = dist[i]; if (w < 0.995f && d <= w && w - d < 0.06f / 32) dist[i] = d - 0.03f / 32; });
        }
        small.QueueFree();

        // where live sea will show, the picture has nothing: the shore's colour runs on past its edge, or the void would rim it
        if (sea.Count > 0)
        {
            bool There(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && dist[y * W + x] < 0.995f;
            bool Inside(int x, int y) => There(x, y) && There(x - 1, y) && There(x + 1, y) && There(x, y - 1) && There(x, y + 1);
            var from = (Half[])col.Clone();
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    if (Inside(x, y)) continue;
                    var sum = Vector3.Zero; float n = 0;
                    for (int j = -3; j <= 3; j++) for (int i = -3; i <= 3; i++) if (Inside(x + i, y + j)) { float w = 1f / (i * i + j * j); int k = ((y + j) * W + x + i) * 4; sum += new Vector3((float)from[k], (float)from[k + 1], (float)from[k + 2]) * w; n += w; }
                    if (n > 0) { sum /= n; int k = (y * W + x) * 4; col[k] = (Half)sum.X; col[k + 1] = (Half)sum.Y; col[k + 2] = (Half)sum.Z; }
                }
            });
        }

        var (c8, d8) = (new byte[W * H * 4], new byte[W * H * 3]); float over = 0;
        Parallel.For(0, W * H, i =>
        {
            for (int c = 0; c < 3; c++) { float v = (float)col[i * 4 + c]; if (v > 6) over = 1; c8[i * 4 + c] = (byte)(Math.Clamp(v <= 1.805f ? MathF.Sqrt(Math.Max(0, v) / 2) : (1520 + MathF.Sqrt(1520f * 1520 - 1602 * (1444 - v))) / 1602, 0, 1) * 255 + 0.5f); }
            c8[i * 4 + 3] = (byte)(Math.Clamp(sway[i], 0, 1) * 254 + 1);   // never 0: WebP drops the colour under a clear pixel
            int z = (int)(Math.Clamp(dist[i], 0, 1) * 65535); d8[i * 3] = (byte)(z >> 8); d8[i * 3 + 1] = (byte)z; d8[i * 3 + 2] = (byte)(pulse[i] * 255 + 0.5f);
        });
        string file = BakeName(up.Card); System.IO.Directory.CreateDirectory(dir);
        using (var img = Image.CreateFromData(W, H, false, Image.Format.Rgba8, c8)) { System.IO.File.WriteAllBytes($"{dir}/{file}.colour.bake", img.SaveWebpToBuffer(false, 0.98f)); }
        using (var img = Image.CreateFromData(W, H, false, Image.Format.Rgb8, d8)) System.IO.File.WriteAllBytes($"{dir}/{file}.depth.bake", img.SaveWebpToBuffer(false));
        var codes = live.Select(p => Code(p.N)).Concat(Enumerable.Range(0, up.Frame).Select(i => Code((Node3D)up.Root.GetChild(i)))).Append(Code(W3Mat()!)).Where(c => c != "").Distinct().Select(CodeKey);
        System.IO.File.WriteAllText($"{dir}/{file}.info.bake", string.Create(inv, $"view {tan} {(float)W / H} {up.Seed}\n") + (pulses ? "pulse\n" : "") + string.Concat(live.Select(p => $"live {p.Path}\n")) + string.Concat(codes.Select(c => $"code {c}\n")));
        GD.Print($"kept {up.Card} | " + string.Join(" | ", live.GroupBy(p => (p.N is GpuParticles3D ? "particles" : moved.Contains(p.N) ? "moved" : "flows") + " " + (Code(p.N) is { Length: > 0 } k ? CodeKey(k)[..6] : "-")).Select(g => $"{g.Count()} {g.Key}")));
        GD.Print($"baked {up.Card}: {parts.Count} parts, {live.Count} live ({moved.Count} move, {sea.Count} sea), brighter than the picture holds: {over > 0}, sways {sway.Count(s => s > 0.5f) * 100 / sway.Length} %, pulses {pulse.Count(s => s > 0) * 100.0 / pulse.Length:0.0} %");
    }
}
