using Godot;

namespace PoC.Game.UI;

/// The Field Spell worlds' flat grounds (CGrounds, CLand). Their shader works out setts, slabs, cracks and noise for every pixel
/// of every frame, and what comes out never changes: three such grounds were most of Umi's 109 ms a frame on a Galaxy A54
/// (2026-12-25). Phones paint each of them once, into a picture laid out exactly as the duel's camera sees it (it never moves),
/// one texel a pixel; after that the ground is one read. Only a glow that moves is still worked out live.
public partial class DuelField
{
    const string GroundMark = "\n//flat ground";   // its text differs from the same look on steps, crates and hills, which phones draw as ever
    internal const string PhoneMark = "\n//phone";           // made here from another shader's text: not for the lists (MenuBase.Record)
    // 3D, though it only fills a picture: Godot compiles 2D shaders in the frame that first draws them, 0.2-0.5 s each
    const string PaintHead = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;\n";
    // the view stores what it is given as sRGB, read back as it lies there
    const string GroundLight = "vec3 lit(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }\n";
    const string GroundRead = "uniform sampler2D painted : filter_linear, repeat_disable;\nuniform mat3 to_paint;\nvarying vec3 at_paint;\n";

    /// What a phone draws a flat ground with: the shader that paints it once, and the one that shows it. Null: the look's colour
    /// itself moves or turns with the light, it stays as it is. The picture holds the colour, the roughness beside it and, where
    /// a glow stands still, that too (`Parts` 3).
    internal static (string Paint, string Show, int Parts)? GroundCodes(string code)
    {
        if (!code.EndsWith(GroundMark) || OS.GetCmdlineUserArgs().Contains("--bake")) return null;
        string one = OneLook(code[..^GroundMark.Length]);
        const string head = "void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }\nvoid fragment() {\n  vec2 p = wpos.xz;", plaza = "  if (is_plaza && od > 0.0) discard;", round = " if (se > 1.0) discard;",
            tail = "\n  if (!custom) c = stone", light = "  ALBEDO = c; ROUGHNESS = rough; SPECULAR = 0.6; EMISSION = em;\n}";
        int at = one.IndexOf(head), look = one.IndexOf("\n  {", Math.Max(at, 0)), end = one.IndexOf(tail);
        if (at < 0 || look < 0 || end < look || !one.Contains(plaza) || !one.Contains(round) || !one.EndsWith(light)) { GD.PushError("Ground: the shader's text changed, phones draw it live"); return null; }
        string mode = System.Text.RegularExpressions.Regex.Match(one, @"const int mode = (\d+);").Groups[1].Value, mine = one[look..end];
        if (mode is "8" or "35" or "41" or "45" ||   // rays, racing streaks, rain rings
             mine.Contains("NORMAL")) return null;
        bool dark = one.Contains("const float grid_glow = 0.0;");
        var glows = mine.Split('\n').Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\bem \+?=") && !(dark && l.Contains("grid_glow"))).ToList();
        bool live = glows.Count > 0 && mine.Contains("TIME"); int parts = glows.Count > 0 && !live ? 3 : 2;

        // Square roots: 8 bits then hold the dark colours too; the grain keeps what is left of the steps from showing.
        string paint = PaintHead + one[one.IndexOf(W3Noise.Replace("\r\n", "\n"))..]
            .Replace("varying vec3 wpos;\n", "uniform mat3 from_paint;\n")
            .Replace(head, $"void vertex() {{ POSITION = vec4(VERTEX.x * 2.0, VERTEX.y * -2.0, 0.5, 1.0); }}\nvoid fragment() {{\n  float part = floor(UV.x * {parts}.0); vec3 on = from_paint * vec3(fract(UV.x * {parts}.0), UV.y, 1.0); vec2 p = on.xy / on.z;")
            .Replace(plaza, "").Replace(round, "")
            .Replace(light, "  vec3 put = sqrt(clamp((part < 0.5 ? c : em) * 0.5, 0.0, 1.0)); if (part == 1.0) put = vec3(rough);\n  ALBEDO = put + (w3h(FRAGCOORD.xy) - 0.5) / 255.0 * step(0.001, put.r + put.g + put.b);\n}") + PhoneMark;

        string vertex = "void vertex() { wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; at_paint = to_paint * vec3(wpos.xz, 1.0); }\nvoid fragment() {\n  vec2 p = wpos.xz;";
        string Part(int i) => $"lit(texture(painted, uv + vec2({i}.0 / {parts}.0, 0.0)).rgb)";
        string read = $"  vec2 uv = at_paint.xy / at_paint.z; uv.x = clamp(uv.x, 0.001, 0.999) / {parts}.0; vec3 g = {Part(0)};\n  ALBEDO = g * g * 2.0; ROUGHNESS = {Part(1)}.r; SPECULAR = 0.6;";
        if (live) return (paint, one[..at].Replace("varying vec3 wpos;\n", "varying vec3 wpos;\n" + GroundRead + GroundLight) + vertex + one[(at + head.Length)..end] + "\n" + read + " EMISSION = em;\n}" + PhoneMark, parts);
        // one for every world and all three grounds (`shape` 0 all of it, 1 the square in the table, 2 the plaza): each takes ~1 s to prepare on a phone
        return (paint, "shader_type spatial;\nrender_mode cull_back;\n" + W3Noise.Replace("\r\n", "\n") + "uniform vec2 open_half = vec2(3.46, 2.26);\nuniform float open_r = 0.28;\nuniform vec2 ell_size = vec2(1.0);\nuniform int shape = 0;\nvarying vec3 wpos;\n" + GroundRead + GroundLight + vertex + "\n"
            + "  if (shape == 1 && w3box(p, open_half - open_r) - open_r > 0.0) discard;\n"
            + "  if (shape == 2) { vec2 q = abs(p / ell_size); if (pow(pow(q.x, 4.0) + pow(q.y, 4.0), 0.25) + (w3fbm(p * 1.4 + 6.0) - 0.5) * 0.1 > 1.0) discard; }\n"
            + read + (parts == 3 ? $" vec3 e = {Part(2)}; EMISSION = e * e * 2.0;" : "") + "\n}" + PhoneMark, parts);
    }

    static Task groundPaint = Task.CompletedTask;

    /// A flat ground (`mesh` level, at `at` in the world) in one of the street shader's looks.
    MeshInstance3D Ground(Mesh mesh, Vector3 at, params (string, Variant)[] u)
    {
        string code = CStreetShader + GroundMark;
        if (!u.Any(x => x.Item1 == "grid_glow" && (float)x.Item2 != 0)) code = code.Replace("\nuniform float grid_glow = 0.0;", "\nconst float grid_glow = 0.0;").Replace("\r\nuniform float grid_glow = 0.0;", "\nconst float grid_glow = 0.0;");
        if (stub is { } b)   // in the picture; what moves on it (a glow, rain rings) lies over it as a layer of its own
            return Tmp(b.Keeps(ShadeCode(code, u).Replace("\r\n", "\n")) ? new MeshInstance3D { Mesh = mesh, Position = at, MaterialOverride = Shade(code, u), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } : new MeshInstance3D { MaterialOverride = stubMat }, world);
        var m = Tmp(new MeshInstance3D { Mesh = mesh, Position = at }, world);
        // phones: the text alone, without making the shader they don't draw with
        if (!phoneGpu || RenderingServer.GetRenderingDevice() == null || GroundCodes(ShadeCode(code, u).Replace("\r\n", "\n")) is not { } g) { m.MaterialOverride = Shade(code, u); return m; }

        var paint = new ShaderMaterial { Shader = ShaderOf(g.Paint) }; var show = new ShaderMaterial { Shader = ShaderOf(g.Show) };
        foreach (var (k, v) in u)
        {
            if (k is "mode" or "is_plaza") continue;
            paint.SetShaderParameter(k, v);
            show.SetShaderParameter(k == "ell" ? "ell_size" : k, v);
        }
        show.SetShaderParameter("shape", u.Any(x => x.Item1 == "is_plaza") ? 1 : u.Any(x => x.Item1 == "ell") ? 2 : 0);
        m.MaterialOverride = show; m.Visible = false;   // for the frame or two until it is painted
        Rid kept = default; var rd = RenderingServer.GetRenderingDevice(); var screen = GetViewport(); float y = at.Y + mesh.GetAabb().GetCenter().Y; var box = mesh.GetAabb();
        async void Paint()
        {
            Vector2 size = (Vector2I)((Vector2)(screen is Window w ? w.Size : ((SubViewport)screen).Size) * screen.Scaling3DScale);   // the pixels the 3D is drawn in
            var see = cam.GetCameraProjection() * new Projection(cam.GetCameraTransform().AffineInverse());
            Vector4 X = see.X, Z = see.Z, O = see.Y * y + see.W;   // a point (x, z) of the ground on the screen = X * x + Z * z + O
            Vector2 lo = size, hi = Vector2.Zero;
            foreach (var (x, z) in new[] { (box.Position.X, box.Position.Z), (box.End.X, box.Position.Z), (box.Position.X, box.End.Z), (box.End.X, box.End.Z) })
            {
                var c = X * (at.X + x) + Z * (at.Z + z) + O;
                if (c.W < 0.1f) { lo = Vector2.Zero; hi = size; break; }
                var px = new Vector2(c.X / c.W * 0.5f + 0.5f, 0.5f - c.Y / c.W * 0.5f) * size; lo = lo.Min(px); hi = hi.Max(px);
            }
            lo = (lo.Floor() - Vector2.One * 2).Clamp(Vector2.Zero, size - Vector2.One * 8); hi = (hi.Ceil() + Vector2.One * 2).Clamp(lo + Vector2.One * 8, size);
            var of = hi - lo;
            Vector3 Col(Vector4 c) => new((0.5f * size.X * c.X + (0.5f * size.X - lo.X) * c.W) / of.X, (-0.5f * size.Y * c.Y + (0.5f * size.Y - lo.Y) * c.W) / of.Y, c.W);
            var to = new Basis(Col(X), Col(Z), Col(O));
            paint.SetShaderParameter("from_paint", to.Inverse());
            // the 3D view's own buffers are ten times its picture: one ground after the other, and the view goes again
            var mine = new TaskCompletionSource(); var before = groundPaint; groundPaint = mine.Task;
            await before;
            try
            {
                if (!IsInstanceValid(m) || !m.IsInsideTree()) return;
                var view = new SubViewport { Size = new Vector2I((int)of.X * g.Parts, (int)of.Y), OwnWorld3D = true, Msaa3D = TableAA, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
                view.AddChild(new Camera3D { Position = new Vector3(0, 0, 3), Environment = new() });
                view.AddChild(new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                m.AddChild(view);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (IsInstanceValid(m) && m.IsInsideTree())
                {
                    var from = RenderingServer.TextureGetRdTexture(view.GetTexture().GetRid()); var f = rd.TextureGetFormat(from);
                    var to2 = rd.TextureCreate(new RDTextureFormat { Width = f.Width, Height = f.Height, Format = f.Format, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyToBit }, new RDTextureView());
                    rd.TextureCopy(from, to2, Vector3.Zero, Vector3.Zero, new Vector3(f.Width, f.Height, 1), 0, 0, 0, 0);
                    show.SetShaderParameter("painted", new Texture2Drd { TextureRdRid = to2 }); show.SetShaderParameter("to_paint", to);
                    if (kept.IsValid) rd.FreeRid(kept);
                    kept = to2; m.Visible = true; view.QueueFree();
                }
            }
            finally { mine.SetResult(); }
        }
        Paint();
        screen.SizeChanged += Paint; m.TreeExiting += () => { screen.SizeChanged -= Paint; show.SetShaderParameter("painted", default(Variant)); if (kept.IsValid) rd.FreeRid(kept); kept = default; };
        return m;
    }
}
