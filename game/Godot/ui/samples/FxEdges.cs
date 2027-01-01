using Godot;
using System.Reflection;

namespace PoC.Game.UI;

/// dev (user 2026-12-31: "vfx still show light with sharp edges, like Change of Heart and Magic Cylinder"): draws every effect shader of
/// DuelField (the `...Fx` constants) on its square at eleven moments and measures the light left right at the border, where the square
/// ends: anything there is seen as a straight edge. `res://ui/samples/FxEdges.tscn -- [--only=Ring] [--shots=dir]` (needs a window;
/// `--position 9000,9000` keeps it off the screen). Shapes that are meant to fill their square are named in Whole.
public partial class FxEdges : Node
{
    /// Drawn on something with edges of its own (a card, a cylinder, a beam between two points): the border is the shape's.
    static readonly HashSet<string> Whole = new() { "TideFx", "MirrorFx", "RibbonFx", "VoidDiscFx", "YinYangFx" };   // the water's halves meet; glass; a mesh strip; round discs with a rim
    const int N = 200; const float Pad = 1.2f; const int In = 12;   // an edge = more than 0.03 at the border and over 45% of what is there 12 pixels further in (a soft end is a quarter of it)

    public override async void _Ready()
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        string? Arg(string k) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k))?[k.Length..];
        string C(string n) => (string)typeof(DuelField).GetField(n, any)!.GetValue(null)!;
        string Soft(string frag) => (string)typeof(DuelField).GetMethod("Soft", any)!.Invoke(null, new object[] { frag })!;
        if (OS.GetCmdlineUserArgs().Contains("--warm"))   // editor, after a change to Soft: the list of shaders made while loading gets the texts the quads use now
        {
            const string file = "res://assets/shader_warm.txt", sep = "\n//----warm----\n"; int turned = 0;
            var list = Godot.FileAccess.GetFileAsString(file).Replace("\r\n", "\n").Split(sep).Where(e => e.Trim() != "").ToList(); var mesh = new[] { "SolidWingFx", "PillarFx", "RibbonFx", "LightFeatherFx" }.Select(C).Select(x => x.Replace("\r\n", "\n")).ToHashSet();   // also on meshes, as they are
            foreach (var head in new[] { C("FxAdd"), C("FxMix") }.Select(x => x.Replace("\r\n", "\n")))
                foreach (var e in list.Where(e => e.StartsWith(head)).ToList())
                {
                    string frag = e[head.Length..], now = Soft(frag); if (frag.Contains("edge_ =") || frag.Contains("length(UV * 2.0 - 1.0));\n}") || now == frag) continue;
                    if (!mesh.Contains(frag)) list.Remove(e); if (!list.Contains(head + now)) list.Add(head + now); turned++;
                }
            using var w = Godot.FileAccess.Open(file, Godot.FileAccess.ModeFlags.Write); w.StoreString(string.Concat(list.Select(e => e + sep))); GD.Print($"warm list: {turned} turned, {list.Count} in all"); GetTree().Quit(); return;
        }
        var noise = (Texture2D)typeof(DuelField).GetProperty("FxNoise", any)!.GetValue(null)!;
        var vp = new SubViewport { Size = new Vector2I(N, N), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(vp);
        vp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black } });
        vp.AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = Pad, Position = new Vector3(0, 0, 2), Current = true });
        var quad = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One } }; vp.AddChild(quad);
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // the noise picture is made on a thread
        int bad = 0, n = 0;
        foreach (var f in typeof(DuelField).GetFields(any).Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Fx")).OrderBy(f => f.Name))
        {
            string frag = (string)f.GetRawConstantValue()!;
            if (!frag.Contains("void fragment") || frag.Contains("shader_type") || Arg("--only=") is { } o && !f.Name.Contains(o)) continue;
            var m = new ShaderMaterial { Shader = new Shader { Code = C("FxAdd") + Soft(frag) } };
            m.SetShaderParameter("col", Colors.White); m.SetShaderParameter("col2", Colors.White); m.SetShaderParameter("noise", noise); m.SetShaderParameter("seed", 2.7f);
            quad.MaterialOverride = m; float worst = 0, at = 0, most = 0; string side = "";
            for (int k = 0; k <= 10; k++)
            {
                m.SetShaderParameter("t", k / 10f);
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var img = vp.GetTexture().GetImage(); int a = (int)MathF.Ceiling(N * (1 - 1 / Pad) / 2) + 1, b = N - 1 - a;
                float Lum(int x, int y) { var c = img.GetPixel(x, y); return Math.Max(c.R, Math.Max(c.G, c.B)); }
                for (int i = a; i <= b; i++)
                {
                    float Near(Func<int, float> row) { float w = 0; for (int j = Math.Max(a, i - 2 * In); j <= Math.Min(b, i + 2 * In); j += 3) w = Math.Max(w, row(j)); return w; }   // a bolt or a ring crosses the border at a slant
                    foreach (var (v, w, s) in new[] { (Lum(i, a), Near(j => Lum(j, a + In)), "top"), (Lum(i, b), Near(j => Lum(j, b - In)), "bottom"), (Lum(a, i), Near(j => Lum(a + In, j)), "left"), (Lum(b, i), Near(j => Lum(b - In, j)), "right") })
                        if (v > 0.03f && v > 0.45f * w && v > worst) (worst, at, side) = (v, k / 10f, s);
                    for (int j = a; j <= b; j += 4) most = Math.Max(most, Lum(i, j));
                }
                if (Arg("--shots=") is { } d && k % 2 == 0) img.SavePng($"{d}/{f.Name}_{k}.png");
            }
            n++; bool edge = worst > 0 && !Whole.Contains(f.Name); if (edge) bad++;
            GD.Print($"{(edge ? "EDGE" : Whole.Contains(f.Name) ? "whole" : "ok  ")} {f.Name,-18} border {worst:0.000} ({side} at t {at:0.0}), brightest {most:0.00}");
        }
        GD.Print(bad == 0 ? $"fxedges: {n} shaders, ALL SOFT" : $"fxedges: {bad} of {n} end in a straight edge");
        GetTree().Quit(bad == 0 ? 0 : 1);
    }
}
