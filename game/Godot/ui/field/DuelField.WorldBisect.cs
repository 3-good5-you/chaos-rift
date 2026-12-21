using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PoC.Game.UI;

/// Test builds only (2026-12-21, "Umi halves the FPS on phones"): APK feature `world_bisect` (or `--worldbisect` on
/// PC) puts Umi up at duel start, then hides one part of the world at a time and logs FPS and GPU / CPU render ms for
/// each step (`[bisect] …` lines, logcat on a phone). Release builds never carry the feature.
public partial class DuelField
{
    static bool bisectRunning;
    static bool BisectOn => OS.HasFeature("world_bisect") || OS.GetCmdlineUserArgs().Contains("--worldbisect");

    async void WorldBisect()
    {
        // logcat gets nothing from a release APK: the lines also go to Download/chaosrift_perf/ (adb pull, no root)
        // (or, if Downloads is refused, the app's own external folder Android/data/<package>/files, adb-readable too)
        var dirs = OS.HasFeature("android")
            ? new[] { System.IO.Path.Combine(OS.GetSystemDir(OS.SystemDir.Downloads), "chaosrift_perf"), "/storage/emulated/0/Android/data/org.chaosrift.game/files" }
            : new[] { ProjectSettings.GlobalizePath("user://") };
        string fname = $"bisect_{System.DateTime.Now:yyyyMMdd_HHmmss}.txt"; int di = 0;
        void Log(string line)
        {
            GD.Print(line);
            for (; di < dirs.Length; di++)
                try { System.IO.Directory.CreateDirectory(dirs[di]); System.IO.File.AppendAllText(System.IO.Path.Combine(dirs[di], fname), line + "\n"); return; }
                catch (System.Exception e) { GD.PrintErr($"bisect: {dirs[di]}: {e.Message}"); }
        }
        bisectRunning = true;
        var vp = GetViewport(); var rid = vp.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        async Task Sec(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
        async Task Step(string name)
        {
            await Sec(2);   // settle
            var frame = new List<double>(); var gpu = new List<double>(); var cpu = new List<double>();
            ulong last = Time.GetTicksUsec(), end = last + 5_000_000;
            while (Time.GetTicksUsec() < end)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec(); frame.Add((now - last) / 1000.0); last = now;
                gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid)); cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid));
            }
            static double Q(List<double> v, double q) { var s = v.OrderBy(x => x).ToList(); return s[(int)((s.Count - 1) * q)]; }
            Log($"[bisect] {name,-14} fps {frame.Count / 5.0,5:0.0}  frame med {Q(frame, .5),5:0.0} p90 {Q(frame, .9),5:0.0} ms  gpu med {Q(gpu, .5),5:0.0} p90 {Q(gpu, .9),5:0.0} ms  cpu med {Q(cpu, .5),5:0.0} ms");
        }
        Log($"[bisect] start: {OS.GetModelName()} {RenderingServer.GetVideoAdapterName()} window {GetWindow().Size} scale {vp.Scaling3DScale:0.00} msaa {vp.Msaa3D} maxfps {Godot.Engine.MaxFps}");
        await Sec(4);   // the duel's own start
        await Step("table");
        var (build, mood) = FieldWorlds()["Umi"];
        await FieldWorldOn("Umi", build, mood, 0);
        await Sec(2);
        await Step("umi full");
        if (fwUp?.Root is not { } root) { Log("[bisect] no world up"); return; }
        var all = new List<Node>(); void Walk(Node n) { foreach (var c in n.GetChildren()) { all.Add(c); Walk(c); } } Walk(root);
        var parts = new (string Name, List<Node3D> Nodes)[]
        {
            ("no sea", all.OfType<MeshInstance3D>().Where(m => m.Mesh is PlaneMesh { Size.X: 70 }).Cast<Node3D>().ToList()),
            ("no particles", all.Where(n => n is GpuParticles3D or CpuParticles3D).Cast<Node3D>().ToList()),
            ("no multimesh", all.OfType<MultiMeshInstance3D>().Cast<Node3D>().ToList()),
            ("no meshes", all.OfType<MeshInstance3D>().Where(m => m.Mesh is not PlaneMesh { Size.X: 70 }).Cast<Node3D>().ToList()),
            ("no lights", all.OfType<Light3D>().Cast<Node3D>().ToList()),
            ("world hidden", root.GetChildren().OfType<Node3D>().ToList()),
        };
        foreach (var (name, nodes) in parts)
        {
            var on = nodes.Where(n => n.Visible).ToList();
            Log($"[bisect] {name}: {on.Count} nodes");
            foreach (var n in on) n.Visible = false;
            await Step(name);
            foreach (var n in on) n.Visible = true;
        }
        // each plain mesh alone (the 6 "meshes" held the whole 27 ms on the S23, 2026-12-21)
        int mi = 0;
        foreach (var m in all.OfType<MeshInstance3D>().Where(m => m.Visible && m.Mesh is not PlaneMesh { Size.X: 70 }).ToList())
        {
            var code = (m.MaterialOverride as ShaderMaterial)?.Shader?.Code ?? m.MaterialOverride?.GetType().Name ?? "-";
            int verts = m.Mesh is ArrayMesh am && am.GetSurfaceCount() > 0 ? am.SurfaceGetArrayLen(0) : -1;
            Log($"[bisect] mesh {mi}: {m.Mesh?.GetType().Name} aabb {m.GetAabb().Size} at {m.GlobalPosition} verts {verts} surf {m.Mesh?.GetSurfaceCount()} shadow {m.CastShadow} shader {code.Length} ch: {code.Replace('\n', ' ')[..System.Math.Min(160, code.Length)]}");
            m.Visible = false; await Step($"no mesh {mi}"); m.Visible = true; mi++;
        }
        if (world.GetChildren().OfType<DirectionalLight3D>().FirstOrDefault() is { } sun)
        { bool s = sun.ShadowEnabled; sun.ShadowEnabled = false; await Step("no sun shadow"); sun.ShadowEnabled = s; }
        var msaa = vp.Msaa3D; vp.Msaa3D = Viewport.Msaa.Disabled; await Step("no msaa"); vp.Msaa3D = msaa;
        if (world.GetChildren().OfType<WorldEnvironment>().FirstOrDefault()?.Environment is { } env)
        { bool g = env.GlowEnabled; env.GlowEnabled = false; await Step("no glow"); env.GlowEnabled = g; }
        await Step("umi again");
        Log("[bisect] done");
        bisectRunning = false;   // from here your own Field Spells' worlds work again; every 5 s a [play] line
        while (IsInstanceValid(this) && IsInsideTree())
        {
            ulong t0 = Time.GetTicksUsec(); int n = 0; double g = 0;
            while (Time.GetTicksUsec() - t0 < 5_000_000) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); n++; g = System.Math.Max(g, RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid)); }
            Log($"[play] world {fwUp?.Card ?? "-",-22} fps {n / 5.0,5:0.0}  gpu max {g,5:0.0} ms  thinking {thinking}");
        }
    }
}
