using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Effects drawn for the first time compiled their graphics pipelines on the spot: 30-110 ms for a destroyed card, half a
/// second for the first coin toss after an install (2026-12-23). A mesh that is in the scene, even hidden, has its
/// pipelines compiled on worker threads instead, so one hidden mesh per effect material goes in before the duel starts.
public partial class DuelField
{
    // Kept for the whole session: Godot drops a StandardMaterial3D's shader, pipelines and all, with its last user.
    static readonly List<Material> fxWarm = new();
    static readonly HashSet<Viewport.Msaa> fxDone = new();   // the anti-aliasing steps they are all prepared for
    static readonly HashSet<Shader> fxSeen = new();   // prepared for one of them at least: most of the wait is behind them
    static bool warming;
    /// The 2D effects are being drawn for the first time: nothing 3D is prepared beside them (MenuBase).
    internal static bool FlatFirst { get; private set; }

    static readonly string[] FxPictures = new[] { "burst", "cardimp", "chevron", "crack", "flash", "glare", "lensflare", "longstar", "magic", "rays", "shards", "smoke", "softring", "spikering", "star4", "streak", "thinring", "zonesq" }
        .Select(n => $"res://assets/vfx/md/{n}.png").Concat(new[] { "res://assets/vfx/sword.png", "res://assets/vfx/shield.png", "res://assets/coin/puzzle.png", "res://assets/coin/eye.png" }).ToArray();

    // The effects' standard materials (layout: 0 plain quad, 1 card, 2 loose piece) and their particles.
    static List<(int Layout, Material M, bool Shadow)>? fxSolid;
    static List<(StandardMaterial3D M, ParticleProcessMaterial P)>? fxSparks;

    /// Makes them, on the loading screen.
    public static void WarmMaterials() { while (WarmMaterial()) { } }

    static IEnumerator<int>? materials;
    /// One of them per call; false: all are there. Godot writes a material's shader when it is first asked for: all in one
    /// frame held the loading screen still for 1.8 s on a Galaxy A54 (2026-12-25).
    public static bool WarmMaterial() => (materials ??= MaterialSteps().GetEnumerator()).MoveNext();

    static IEnumerable<int> MaterialSteps()
    {
        fxSolid = new(); int done = 0;
        IEnumerable<int> Made() { for (; done < fxSolid.Count; done++) { fxSolid[done].Item2.GetRid(); yield return done; } }
        // Decal / Mote / Smoke
        fxSolid.Add((0, Additive(SoftDot, Colors.White), false));
        fxSolid.Add((0, Additive(SoftDot, Colors.White, billboard: true), false));
        var through = Additive(SoftDot, Colors.White); through.NoDepthTest = true; fxSolid.Add((0, through, false));   // a streak seen through the cards (Equip)
        fxSolid.Add((0, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoTexture = SoftDot, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, DisableReceiveShadows = true }, false));
        foreach (int k in Made()) yield return k;
        // CrackOn, the heated copy of a card, its shards (CrackBreak / Shatter3D)
        var crack = Additive(SoftDot, Colors.White); crack.TextureRepeat = false;
        fxSolid.Add((1, crack, false));
        var hot = new StandardMaterial3D { AlbedoTexture = SoftDot, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Roughness = 0.5f, DisableFog = true, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, EmissionEnabled = true };
        fxSolid.Add((1, hot, true));
        var shard = (StandardMaterial3D)hot.Duplicate();
        shard.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; shard.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        fxSolid.Add((2, shard, false));
        // a card in the hand (unlit) and on the table (lit): its back; its face is `hot` and MakeView's
        foreach (var mode in new[] { BaseMaterial3D.ShadingModeEnum.Unshaded, BaseMaterial3D.ShadingModeEnum.PerPixel })
            foreach (bool glow in new[] { false, true })
                fxSolid.Add((1, new StandardMaterial3D { AlbedoTexture = SoftDot, ShadingMode = mode, Roughness = 0.5f, DisableFog = true, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, EmissionEnabled = glow }, true));
        // Coins and DiceCup
        fxSolid.Add((0, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, true));
        fxSolid.Add((0, new StandardMaterial3D { Roughness = 0.3f, Metallic = 0.8f }, true));
        foreach (int k in Made()) yield return k;
        // Burst, Shards, Disintegrate's embers
        var shards = Additive(SoftDot, Colors.White); shards.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles; shards.VertexColorUseAsAlbedo = true;
        ParticleProcessMaterial Drift(bool turbulent) => new() { TurbulenceEnabled = turbulent, ColorRamp = new GradientTexture1D { Gradient = new Gradient() } };
        fxSparks = new() { (Glowing(1), Drift(false)), (shards, Drift(false)), (Glowing(1), Drift(true)) };
        // The eight kinds of particles in the Field Spells' worlds (W3Particles, NSpray, NLeafFall ...): the baked ones have little
        // else to compile, and these were compiled behind the still, or as the tiles fell.
        if (phoneGpu)
        {
            StandardMaterial3D Speck(bool lit, bool add, bool along) => new()
            {
                ShadingMode = lit ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, DisableFog = add,
                VertexColorUseAsAlbedo = true, BillboardMode = along ? BaseMaterial3D.BillboardModeEnum.Particles : BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, AlbedoTexture = W3Dot(),
            };
            ParticleProcessMaterial Go(bool box, bool turbulent, bool align, bool fades = true, bool grows = false) => new()
            {
                EmissionShape = box ? ParticleProcessMaterial.EmissionShapeEnum.Box : ParticleProcessMaterial.EmissionShapeEnum.Sphere, TurbulenceEnabled = turbulent, ParticleFlagAlignY = align,
                ColorRamp = fades ? new GradientTexture1D { Gradient = new Gradient() } : null, ScaleCurve = grows ? new CurveTexture { Curve = new Curve() } : null,
            };
            fxSparks.AddRange(new[] { (Speck(false, true, false), Go(true, false, false)), (Speck(false, true, false), Go(true, true, false)), (Speck(false, true, true), Go(true, false, true)), (Speck(false, true, true), Go(true, true, true)),
                (Speck(false, false, false), Go(false, false, false)), (Speck(false, false, false), Go(false, false, false, fades: false)), (Speck(false, false, false), Go(false, false, false, grows: true)), (Speck(true, false, true), Go(true, true, false)) });
        }
        // Godot writes and compiles their shaders only when something asks for the material: here, not 0.3 s into rock-paper-scissors
        foreach (var (m, p) in fxSparks) { m.GetRid(); yield return 0; p.GetRid(); yield return 0; }
    }

    static void PrepareCode(Type t)
    {
        const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (var m in t.GetMethods(own))
            if (!m.IsAbstract && !m.ContainsGenericParameters)
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { }   // it compiles when it runs, as before
        foreach (var n in t.GetNestedTypes(own)) PrepareCode(n);   // lambdas and async methods live in these
    }

    /// The effects' own tiny 3D view with the duel's render settings (a pipeline is made per setting): the duel's view behind
    /// the call screen cost a full-size table every frame. Not under 64: the glow has no picture small enough, 13 errors a frame.
    static SubViewport HiddenView(SubViewport.UpdateMode mode, Viewport.Msaa aa, Node parent)
    {
        AheadFor(aa);   // the table did this as it opened: all that the menus had prepared by then was compiled again in the duel, 1.5 s for each lit one (2026-12-25)
        var view = new SubViewport { Size = new Vector2I(64, 64), OwnWorld3D = true, Msaa3D = aa, RenderTargetUpdateMode = mode };
        view.AddChild(new Camera3D { Position = new Vector3(0, 0, 3), Environment = new() { GlowEnabled = !(TouchInput.Phone && Rung >= 1), FogEnabled = true, FogHeightDensity = 0.12f, AmbientLightSource = Godot.Environment.AmbientSource.Color } });
        view.AddChild(new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMaxDistance = 25 });
        view.AddChild(new OmniLight3D { Position = new Vector3(0, 0, 2) });
        parent.AddChild(view);
        return view;
    }

    /// Waits, frame by frame, until Godot's workers have compiled all they were given; false: the duel was left meanwhile.
    /// Something new drawn before that holds its frame until the whole queue is done: 18 s as the field opened and 9 s at a
    /// Field Spell, on a PC whose graphics driver had none of it yet (2026-12-24).
    async Task<bool> Compiled() { await Workers(); return IsInstanceValid(this) && IsInsideTree(); }

    static async Task Workers()
    {
        var tree = (SceneTree)Godot.Engine.GetMainLoop();
        // Through once each of its threads has been free: a task that signs in and holds its thread 2 ms, as many as there are threads
        int threads = OS.GetProcessorCount(); var free = new System.Collections.Concurrent.ConcurrentDictionary<ulong, bool>();
        var signIn = Callable.From(() => { free[OS.GetThreadCallerId()] = true; System.Threading.Thread.Sleep(2); });
        for (ulong t0 = Time.GetTicksMsec(); free.Count < threads && Time.GetTicksMsec() - t0 < 60000;)
            foreach (long task in Enumerable.Range(0, threads).Select(_ => WorkerThreadPool.AddTask(signIn, highPriority: true)).ToArray())
            {
                while (!WorkerThreadPool.IsTaskCompleted(task)) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                WorkerThreadPool.WaitForTaskCompletion(task);   // Godot forgets the task
            }
    }

    static SubViewport? looks;
    static Mesh? kitQuad;   // the vertex data of a town's walls and roofs (CMesh)
    static Mesh KitQuad() { var m = new CMesh(); m.Quad(Vector3.Zero, Vector3.Right, new(1, 1, 0), Vector3.Up, Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down, Vector3.Back); return m.St.Commit(); }
    static Viewport.Msaa looksAA;   // the anti-aliasing the worlds were prepared for
    static bool looksBusy;
    static string? worldSoon;   // a Field Spell in play or in a hand whose world isn't prepared yet
    protected override bool WorldNow => worldSoon != null;
    static bool fxWaits;      // WarmFx stands aside for it
    static ulong worldRest;   // until then (ms) nothing new is prepared: that world is about to appear, and its first frame would wait behind it
    /// The same for the worlds of the Field Spells in the two decks, long before one is played: from the duel setup screen
    /// on, your own deck's in the menus already (MenuBase._Process).
    /// One shader at a time and not beside the effects: two, or both together, kept every thread busy on a first run, and a
    /// new effect in the duel then waited 3.5 s for one. The effects go first, for the table's own anti-aliasing too
    /// (cheap by then; without it Mystical Space Typhoon waited 2-3 s behind a world), then worlds, worldSoon before the others.
    /// worldSoon itself goes before the card effects still to come: behind them Umi was 12 s later still (Galaxy A54, 2026-12-24).
    public static async void WarmLooks()
    {
        if (worldSoon != null && !WorldFirst(worldSoon)) { worldSoon = null; worldRest = Time.GetTicksMsec() + 4000; }
        if (NextAA() != null && !(fxWaits && worldSoon != null) || FxHolding || looksBusy) return;
        if (looksAA != TableAA) { looksAA = TableAA; WorldLooksAgain(); looks?.QueueFree(); looks = null; }
        if (NextWorldLook() is not { } look) return;
        var (sh, aa) = (look.Made!, looksAA);
        looksBusy = true;
        await Workers();   // the shader itself, just made: asked for its pipelines sooner, the frame waits for it (0.15 s)
        looks ??= HiddenView(SubViewport.UpdateMode.Once, aa, ((SceneTree)Godot.Engine.GetMainLoop()).Root);
        var mesh = new MeshInstance3D { Mesh = sh.Code.Contains("CUSTOM0") ? kitQuad ??= KitQuad() : new QuadMesh(), MaterialOverride = new ShaderMaterial { Shader = sh }, Visible = false, CastShadow = sh.Code.Contains("shadows_disabled") || sh.Code.Contains("blend_add") ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On };
        looks.AddChild(mesh);
        looks.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;   // Godot starts on it as that frame is drawn
        await mesh.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Workers();
        mesh.QueueFree();   // the shader keeps its pipelines; Godot would redo every mesh still here when the anti-aliasing changes
        looksBusy = false;
        look.Ready = aa == TableAA;
    }

    /// Runs beside whatever is on screen, from the loading screen on: begun with the first duel, on a first run half the
    /// effects weren't ready when they were played (2026-12-24).
    public static async Task WarmFx()
    {
        if (warming) return;
        warming = true;
        while (NextAA() is { } aa) await WarmFx(aa);
        warming = false;
        if (Screen is not DuelField && worldLooks.Count == 0 && (Session.Playing ?? Session.Decks.FirstOrDefault()) is { } mine) WarmWorlds(mine.Main.Select(i => CardDb.Shared.Get(i).Name));
    }

    /// Effects or worlds are still being prepared.
    internal static bool Preparing => NextAA() != null || NextWorldLook() != null || WorldsLeft > 0;
    static Viewport.Msaa? NextAA() => fxDone.Contains(TableAA) ? null : TableAA;

    /// How much of the effects is through, 0..1 (the loading screen's bar).
    internal static float FxDone { get; private set; }

    static async Task WarmFx(Viewport.Msaa aa)
    {
        var tree = (SceneTree)Godot.Engine.GetMainLoop();
        foreach (var p in FxPictures) if (!TexReady(p)) ResourceLoader.LoadThreadedRequest(p);

        var hidden = HiddenView(SubViewport.UpdateMode.Always, aa, tree.Root);
        var todo = new Queue<(Func<Node3D> Make, bool Shared)>();
        ulong calm = 0;
        async Task<bool> Next()   // false: another step is wanted now
        {
            // A frame that hung is followed by a rest; none of it while something must run smoothly. The frame only, never the
            // wait for the workers: resting three times that long made it a minute instead of 20 s (2026-12-24).
            ulong from = Time.GetTicksUsec();
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!Loading.Preparing && Time.GetTicksUsec() - from is > 100000 and var took) calm = Time.GetTicksUsec() + took * 3;
            while (FxHolding || Time.GetTicksUsec() < calm) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (NextAA() == aa) return true;
            hidden.QueueFree(); FlatFirst = false;
            return false;
        }
        // Made only when its turn comes: Godot compiles a mesh's pipelines as soon as it exists, in the scene or not. All 35 made at once held
        // the first tap on DUEL for 8 s on a Galaxy S9, behind them on the workers (2026-12-28).
        void Add(Mesh mesh, Material m, bool shadow = false, bool shared = true)
        {
            fxWarm.Add(m);
            todo.Enqueue((() => new MeshInstance3D { Mesh = mesh, MaterialOverride = m, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }, shared));
        }
        // 2D has no background compile: a few pixels each, drawn once, in the hidden view too (in the corner of the screen
        // they flickered over the first turns, 2026-12-24). Anti-aliasing is 3D only: once is enough for them.
        // Before anything 3D: they compile as they are drawn, and beside 3D ones that frame waited behind those on the workers
        // (0.78 s, 5 s into the menu, Galaxy A54, 2026-12-25). The screens' own transition is one of them.
        var flat = fxDone.Count == 0 ? WarmedShaders("shader_type canvas_item") : new();
        if (flat.Count > 0)
        {
            FlatFirst = true;
            var pixels = new Control { MouseFilter = MouseFilterEnum.Ignore };
            hidden.AddChild(pixels);
            foreach (var m in flat.OrderByDescending(s => s.Code.Contains("old_tex")).Select(s => (Material)new ShaderMaterial { Shader = s }).Prepend(AddMat))   // the way to the next screen first
            {
                var px = new TextureRect { Texture = SoftDot, Size = Vector2.One * 2, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Material = m, MouseFilter = MouseFilterEnum.Ignore };
                pixels.AddChild(px);
                if (!await Next()) return;
                px.QueueFree();
            }
            FlatFirst = false;
        }
        for (int i = 0; i < 12 || WarmLeft > 0; i++) if (!await Next()) return;   // the table's own first frames come first: both at once froze rock-paper-scissors; then what the menus had no time for (MenuBase)
        // The three vertex layouts the effects use: Godot's own shapes, the rounded card, and loose pieces of a card.
        var quad = new QuadMesh();
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var uv in new[] { Vector2.Zero, Vector2.Right, Vector2.Down }) { st.SetNormal(Vector3.Up); st.SetUV(uv); st.AddVertex(new Vector3(uv.X, 0, uv.Y)); }
        var piece = st.Commit();
        WarmMaterials();
        if (!await Next()) return;
        foreach (var (layout, m, shadow) in fxSolid!) Add(layout switch { 0 => quad, 1 => CardQuad, _ => piece }, m, shadow);
        foreach (var (m, pm) in fxSparks!) todo.Enqueue((() => new GpuParticles3D { Amount = 1, ProcessMaterial = pm, DrawPass1 = new QuadMesh { Material = m }, Emitting = true }, true));
        Add(CardQuad, Shade(DissolveShader)); Add(quad, Shade(CoinFace), true); Add(quad, Shade(DieShader), true);
        Add(quad, Shade(SheetCode)); Add(quad, Shade(CylLacCode), true);   // solid too: Mystical Space Typhoon's torn card waited 3.8 s behind a Field Spell's world
        // every effect any duel may need (the startup list; what only one card uses comes with the decks, WarmLooks); made one by one, all at once took 0.2 s
        var rest = new Queue<Shader>(WarmedShaders("shader_type spatial").Except(worldLooks.Select(l => l.Made!)).OrderBy(fxSeen.Contains));
        if (!await Next()) return;
        await Workers();
        int all = todo.Count + rest.Count;
        while (todo.Count > 0 || rest.Count > 0)
        {
            FxDone = 1 - (todo.Count + rest.Count) / (float)all;
            if (!todo.Any(t => t.Shared))   // the table's own and what any card may play are through: a Field Spell in play or in a hand goes before the rest
            {
                bool on = true;
                for (fxWaits = true; on && worldSoon != null;) on = await Next();
                fxWaits = false;
                if (!on) return;
            }
            for (int i = 0; i < 2 && rest.TryDequeue(out var sh); i++) Add(quad, new ShaderMaterial { Shader = sh }, !sh.Code.Contains("shadows_disabled") && !sh.Code.Contains("blend_add"), shared: false);
            var now = new List<Node3D>();
            for (int i = 0, most = todo.Any(t => t.Shared) ? 1 : 3; i < most && todo.TryDequeue(out var t); i++) { var n = t.Make(); n.Visible = false; hidden.AddChild(n); now.Add(n); }
            if (!await Next()) return;
            await Workers();   // a short queue: whatever the duel draws meanwhile waits behind all of it
            // Solid materials (and particles) still compile a pass when first drawn: the shared ones are drawn once, now. Never
            // the card effects: many fill the whole screen whatever their size (RPS froze for seconds). Then the mesh goes: all
            // hundred were prepared again at once when a duel opened with another anti-aliasing, a 1.4 s frame.
            foreach (var n in now.OfType<MeshInstance3D>()) if (n.MaterialOverride is ShaderMaterial { Shader: { } s }) fxSeen.Add(s);
            foreach (var n in now) { if (n is GpuParticles3D) { n.Visible = true; if (!await Next()) return; } n.QueueFree(); }
        }

        // The C# of an effect is compiled when it first runs too (~50 ms at the first Spell): done ahead on a quiet worker
        // (PC only: unmeasured on phones)
        if (!OS.HasFeature("mobile") && fxDone.Count == 0) new System.Threading.Thread(() => { foreach (var t in new[] { typeof(DuelField), typeof(MenuBase), typeof(Chips), typeof(LabText), typeof(RivalPanels), typeof(Lang), typeof(CardArt) }) PrepareCode(t); }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        foreach (var p in FxPictures)
        {
            while (ResourceLoader.LoadThreadedGetStatus(p) == ResourceLoader.ThreadLoadStatus.InProgress) if (!await Next()) return;
            if (ResourceLoader.LoadThreadedGetStatus(p) == ResourceLoader.ThreadLoadStatus.Loaded) TexKeep(p, (Texture2D)ResourceLoader.LoadThreadedGet(p));
        }
        for (int i = 0; i < 30; i++) if (!await Next()) return;
        hidden.QueueFree();
        fxDone.Add(aa);
    }
}
