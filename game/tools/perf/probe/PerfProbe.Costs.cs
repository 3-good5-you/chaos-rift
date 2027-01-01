using Godot;

namespace PoC.Game.UI;

/// `--only=costs` (phones: feature `costs_run`): what each part of the duel picture costs on this graphics chip. One part off at a time,
/// the full picture measured again beside each, nothing holding the frame rate (a chip that may wait slows its clock, and its numbers
/// stop comparing: Galaxy A54, 2026-12-25). `--snap` saves a picture of each. PC: `--rendering-method mobile --phone --phonegpu --phonesize=2220x1080`.
public partial class PerfProbe
{
    async Task Costs()
    {
        Session.ClearMode(); Session.Tour = null; Session.Match = false; Session.RpsCall = false; Session.Playing ??= Session.Decks[0];
        DuelField.ProbeLab("vfxlab"); if (!await Go("field/DuelField", "Costs: opening the table") || GetTree().CurrentScene is not DuelField f) return;
        bool phone = OS.HasFeature("mobile"), snap = OS.GetCmdlineUserArgs().Contains("--snap"); double secs = phone ? 3 : 0.7;
        await Sec(5); f.ProbeTable(); await Sec(phone ? 10 : 2);
        var vp = GetViewport(); var rid = vp.GetViewportRid(); int fps0 = Godot.Engine.MaxFps; var vsync0 = DisplayServer.WindowGetVsyncMode();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Godot.Engine.MaxFps = 0;
        if (!phone) { RenderingServer.DirectionalShadowAtlasSetSize(2048, true); RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.Hard); }   // the phones' defaults
        async Task<(double Frame, double Gpu)> Look(double s)
        {
            await Sec(phone ? 1.5 : 0.4); var g = new List<double>(); var fr = new List<double>(); ulong was = Time.GetTicksUsec(), end = was + (ulong)(s * 1e6);
            while (was < end) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); ulong t = Time.GetTicksUsec(); fr.Add((t - was) / 1000.0); was = t; g.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid) + f.TableMs); }
            g.Sort(); fr.Sort(); return (fr[fr.Count / 2], g[g.Count / 2]);
        }
        foreach (var on in new[] { "", "Umi" })
        {
            string at = on == "" ? "table" : on;
            if (on != "") { f.ProbeWarm(on); for (int i = 0; i < 600 && !DuelField.ProbeWarmed(on); i++) await Sec(0.1); await f.ProbeUp(on); }
            Part($"Costs: {at}"); Log($"PERF costs {at} | {RenderingServer.GetVideoAdapterName()} window={GetWindow().Size} scale={vp.Scaling3DScale:0.00} msaa={vp.Msaa3D} {f.ProbeCount()}");
            var some = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--parts="))?[8..].Split(',') ?? (phone ? new[] { "nothing", "edges", "shadow", "all 3D", "side lights", "cards", "table", "FULL", "2D" } : null);   // phones: 3 minutes
            foreach (var (name, off, back) in f.ProbeParts().Where(x => some == null || some.Any(x.Item1.Contains)))
            {
                var full = await Look(secs); off(); var less = await Look(secs);
                if (snap) vp.GetTexture().GetImage().SavePng($"user://costs_{at}_{string.Concat(name.Where(char.IsLetterOrDigit))}.png");
                back(); Log($"PERF cost {at,-6} {name,-26} full={N(full.Frame)}/{full.Gpu:0.00} without={N(less.Frame)}/{less.Gpu:0.00} saves={full.Gpu - less.Gpu:0.00}");
            }
        }
        DisplayServer.WindowSetVsyncMode(vsync0); Godot.Engine.MaxFps = fps0; PartEnd();
    }
}

public partial class DuelField
{
    public static void ProbeLab(string what) => labLaunch = what;
    public void ProbeWarm(string card) => WarmWorlds(new[] { card });
    public static bool ProbeWarmed(string card) => !WorldPending(card);
    public async Task ProbeUp(string card) { await FieldWorldOff(snap: false); BakedAhead(new() { card }); var (b, m) = FieldWorlds()[card]; await FieldWorldOn(card, b, m, 0); await Wait(3); }
    /// The lab's panel away, six monsters and four Spells on the table.
    public void ProbeTable()
    {
        LabClear(); labScroll.Visible = labBox.Visible = false;
        var all = views.Values.OrderBy(v => v.Card.Uid).DistinctBy(v => v.Card.Name).ToList(); int k = 0;
        foreach (var v in all.Where(v => v.Card.Data.IsMonster).Take(6)) { Place(v, Mon(v, 1 + k % 3, k / 3)); k++; }
        k = 0; foreach (var v in all.Where(v => !v.Card.Data.IsMonster).Take(4)) { Place(v, SpellZ(1 + 2 * (k % 2), k / 2, false)); k++; }
    }
    public string ProbeCount() => $"draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} cards={views.Count}";

    public List<(string, Action, Action)> ProbeParts()
    {
        var l = new List<(string, Action, Action)>(); var vp = GetViewport(); var env = world.GetChildren().OfType<WorldEnvironment>().First().Environment; var sun = world.GetChildren().OfType<DirectionalLight3D>().First();
        IEnumerable<Node3D> With(string code) => world.GetChildren().OfType<MeshInstance3D>().Where(m => (m.MaterialOverride as ShaderMaterial)?.Shader.Code.Contains(code) == true);
        void Hide(string name, IEnumerable<Node3D> nodes) { var on = nodes.Where(n => n.Visible).ToList(); if (on.Count > 0) l.Add(($"{name} ({on.Count})", () => on.ForEach(n => n.Visible = false), () => on.ForEach(n => n.Visible = true))); }
        var aa = vp.Msaa3D; bool glow = env.GlowEnabled; float sc = vp.Scaling3DScale; var sm = sun.DirectionalShadowMode;
        l.Add(("nothing changed", () => { }, () => { }));
        l.Add(("glow", () => env.GlowEnabled = false, () => env.GlowEnabled = glow));
        l.Add(("edges: none", () => vp.Msaa3D = Viewport.Msaa.Disabled, () => vp.Msaa3D = aa));
        l.Add(("sun's shadow", () => sun.ShadowEnabled = false, () => sun.ShadowEnabled = true));
        l.Add(("3D at 77 %", () => vp.Scaling3DScale = 0.77f, () => vp.Scaling3DScale = sc));
        l.Add(("3D at 60 %", () => vp.Scaling3DScale = 0.6f, () => vp.Scaling3DScale = sc));
        l.Add(("fog", () => env.FogEnabled = false, () => env.FogEnabled = true));
        l.Add(("sky", () => env.BackgroundMode = Godot.Environment.BGMode.Color, () => env.BackgroundMode = Godot.Environment.BGMode.Sky));
        Hide("side lights", world.GetChildren().OfType<OmniLight3D>());
        Hide("depths", With("vec3 world(int k")); Hide("haze", With("glow2.rgb, glow.rgb, smoothstep(0.47")); Hide("backdrop", With("uniform vec2 half_view"));
        Hide("mat", With("Engraved seal")); Hide("zone outlines", With("corner * 1.4")); Hide("zone names", world.GetChildren().OfType<Label3D>());
        Hide("cards", views.Values.Select(v => v.Root)); if (fwUp != null) Hide("world, moving parts", new[] { fwUp.Root });
        l.Add(("glow + edges", () => { env.GlowEnabled = false; vp.Msaa3D = Viewport.Msaa.Disabled; }, () => { env.GlowEnabled = glow; vp.Msaa3D = aa; }));
        l.Add(("glow + edges + shadow", () => { env.GlowEnabled = false; vp.Msaa3D = Viewport.Msaa.Disabled; sun.ShadowEnabled = false; }, () => { env.GlowEnabled = glow; vp.Msaa3D = aa; sun.ShadowEnabled = true; }));
        void Light(string name, float size, bool fxaa, bool one) => l.Add((name, () => { env.GlowEnabled = false; vp.Msaa3D = Viewport.Msaa.Disabled; if (one) sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal; vp.Scaling3DScale = size; if (fxaa) vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa; },
            () => { env.GlowEnabled = glow; vp.Msaa3D = aa; sun.DirectionalShadowMode = sm; vp.Scaling3DScale = sc; vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled; }));
        Light("LIGHT 100", 1, false, true); Light("LIGHT 77", 0.77f, false, true); Light("LIGHT 60", 0.6f, false, true);
        l.Add(("FULL", () => { env.GlowEnabled = true; vp.Msaa3D = Viewport.Msaa.Msaa4X; sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits; vp.Scaling3DScale = 1; }, () => { env.GlowEnabled = glow; vp.Msaa3D = aa; sun.DirectionalShadowMode = sm; vp.Scaling3DScale = sc; }));
        if (tableView != null && tableSplit)
        {
            l.Add(("table in the one picture", () => TableShow(false), () => TableShow(true)));
            var te = tableCam!.Environment;
            l.Add(("tview no sky light", () => te.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, () => te.ReflectedLightSource = Godot.Environment.ReflectionSource.Bg));
            l.Add(("tview the table's own surroundings", () => { tableCam.Environment = null; }, () => tableCam.Environment = te));
            l.Add(("table picture without edges", () => tableView.Msaa3D = Viewport.Msaa.Disabled, () => tableView.Msaa3D = TableAA));
            void Size(string name, float lines, bool half) { var was = (tableLines, tableHalf); l.Add((name, () => (tableLines, tableHalf) = (lines, half), () => (tableLines, tableHalf) = was)); }   // back to what the game had: until perf21 every duel after this ran at 830 lines
            Size("table 540 lines, every frame", 540, false); Size("table 830 lines, every other", 830, true); Size("table 830 lines, every frame", 830, false);
        }
        l.Add(("reflections of the sky", () => env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, () => env.ReflectedLightSource = Godot.Environment.ReflectionSource.Bg));
        Hide("depths and haze", With("vec3 world(int k").Concat(With("glow2.rgb, glow.rgb, smoothstep(0.47")));
        foreach (var (name, mode) in new[] { ("mat: no shine", "specular_disabled"), ("mat: no shadows on it", "shadows_disabled"), ("mat: no fog", "fog_disabled"), ("mat: unlit", "unshaded") })
            if (With("Engraved seal").FirstOrDefault() is MeshInstance3D { MaterialOverride: ShaderMaterial m })
            {
                var was = m.Shader; var other = new Shader { Code = was.Code.Replace("shader_type spatial;", $"shader_type spatial;\nrender_mode {mode};") };
                if (was.Code.Contains("uniform sampler2D vein_map")) other.SetDefaultTextureParameter("vein_map", was.GetDefaultTextureParameter("vein_map"));
                l.Add((name, () => m.Shader = other, () => m.Shader = was));
            }
        l.Add(("all 3D", () => vp.Disable3D = true, () => vp.Disable3D = false));
        var ui = GetChildren().OfType<CanvasItem>().Where(c => c.Visible).ToList(); var layers = GetChildren().OfType<CanvasLayer>().Where(c => c.Visible).ToList();
        l.Add(($"2D interface ({ui.Count}+{layers.Count})", () => { ui.ForEach(c => c.Visible = false); layers.ForEach(c => c.Visible = false); }, () => { ui.ForEach(c => c.Visible = true); layers.ForEach(c => c.Visible = true); }));
        return l;
    }
}
