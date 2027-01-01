using System.Diagnostics;
using System.Reflection;
using Godot;

namespace PoC.Game.UI;

/// Phone test builds only: tools/perf/build_test.py puts it into a build tree, it is never part of the game. Logs why a frame was slow, to the Android log (tag godot) and to
/// Download/chaosrift_perf/ (the S23 showed nothing in its log from a release build, 2026-12-21):
///   PERF shader  every shader made: name, warmed ahead or on first use (then who asked for it), milliseconds
///   PERF slow    every frame over 33 ms: game / draw / wait time, shaders made, graphics pipelines compiled and what was
///                drawn for the first time, garbage collections, GPU time, and the last thing that happened in the duel
///   PERF sec     each second: frame rate, worst frame, GPU time, memory
///   PERF part    one test step (a screen, an effect, a Field Spell): frame times, shaders, memory before and after, heat
///   PERF scene / open / mem / cpu   start-up and screen times, memory on the way, each CPU decision
/// Feature `self_play` (or `--selfplay`): PerfProbe.Tour.cs drives the game by itself. Read with game/tools/perf/selfplay_report.py.
public partial class PerfProbe : Node
{
    static readonly RenderingServer.RenderingInfo[] Pipes =
    {
        RenderingServer.RenderingInfo.PipelineCompilationsCanvas, RenderingServer.RenderingInfo.PipelineCompilationsMesh,
        RenderingServer.RenderingInfo.PipelineCompilationsSurface, RenderingServer.RenderingInfo.PipelineCompilationsDraw,
        RenderingServer.RenderingInfo.PipelineCompilationsSpecialization,
    };
    static readonly string[] PipeNames = { "2d", "mesh", "surface", "draw", "background" };
    static readonly object gate = new();
    static StreamWriter? file;
    static string lastNote = ""; static ulong lastNoteAt;
    static readonly List<string> made = new(); static double madeMs;
    static readonly Dictionary<ulong, string> shaderNames = new();
    static Task<Dictionary<string, string>>? constNames;

    ulong t0, tPre, tPost, tAfter, secStart; int frames, slow; double worst, gpuSum, gpuMax, waitSum;
    readonly ulong[] pipes = new ulong[5]; int gc0, gc2; Rid view;
    readonly HashSet<string> drawn = new();

    static double Ms(ulong a, ulong b) => b > a ? (b - a) / 1000.0 : 0;

    // ---------------------------------------------------------------- the test's steps

    record struct Memo(long Ram, long Heap, long Video, long Texture, long Nodes, long Objects, long Free);
    string part = ""; ulong partAt; readonly List<float> partMs = new(); double partGpu, partGpuMax; Memo mem0;
    double sumGame, sumDraw, sumAfter, sumWait, sumLost, sumGpuOver;   // the step's time by where it went; what its frames took beyond 60 a second; the graphics chip's share beyond that
    int partGc0, partGc2; long partAlloc; readonly ulong[] partPipes = new ulong[5];
    static int shadersMade, shadersLate; static double shadersMs; int madeAt, lateAt; double msAt;

    /// Kilobytes of one line of a /proc file, in MB; -1 where there is none (Windows).
    static long Proc(string path, string key)
    {
        try { foreach (var l in File.ReadLines(path)) if (l.StartsWith(key)) return long.Parse(l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]) >> 10; } catch (Exception) { }
        return -1;
    }

    static Memo Mem()
    {
        long rss = Proc("/proc/self/status", "VmRSS:"), swap = Proc("/proc/self/status", "VmSwap:");   // a phone squeezes idle memory into swap: it still counts
        return new(rss < 0 ? System.Environment.WorkingSet >> 20 : rss + Math.Max(0, swap), GC.GetTotalMemory(false) >> 20, (long)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) >> 20,
            (long)Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) >> 20, (long)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), (long)Performance.GetMonitor(Performance.Monitor.ObjectCount), Proc("/proc/meminfo", "MemAvailable:"));
    }

    /// Android's own thermal state (0 none ... 3 severe: the phone slows itself down), how close it is to that (1 = there), and the fastest core's clock.
    static GodotObject? power; static bool noPower;
    static string Heat()
    {
        if (!OS.HasFeature("android")) return "";
        string s = "";
        if (!noPower)
            try
            {
                power ??= Godot.Engine.GetSingleton("AndroidRuntime").Call("getApplicationContext").AsGodotObject().Call("getSystemService", "power").AsGodotObject();
                s = $" heat={power.Call("getCurrentThermalStatus")} headroom={power.Call("getThermalHeadroom", 0).AsDouble().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
            }
            catch (Exception e) { noPower = true; Log($"PERF no heat reading: {e.Message}"); }
        long mhz = 0;
        for (int i = 0; i < System.Environment.ProcessorCount; i++) try { mhz = Math.Max(mhz, long.Parse(File.ReadAllText($"/sys/devices/system/cpu/cpu{i}/cpufreq/scaling_cur_freq")) / 1000); } catch (Exception) { }
        return s + $" mhz={mhz}";
    }


    static string N(double v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    /// The next step of the test begins; the one before it is summed up in one line.
    void Part(string name)
    {
        PartEnd();
        part = name; partMs.Clear(); partGpu = partGpuMax = sumGame = sumDraw = sumAfter = sumWait = sumLost = sumGpuOver = 0; mem0 = Mem();
        (partGc0, partGc2, partAlloc) = (GC.CollectionCount(0), GC.CollectionCount(2), GC.GetTotalAllocatedBytes());
        (madeAt, lateAt, msAt) = (shadersMade, shadersLate, shadersMs);
        pipes.CopyTo(partPipes, 0);
        Log($"PERF part-start {name}");   // a crash or a kill leaves this as the last word
        lock (gate) file?.Flush();
        lastNote = "the start of " + name; lastNoteAt = partAt = Time.GetTicksUsec();
    }

    void PartEnd()
    {
        if (part == "") return;
        partMs.Sort();
        float P(double q) => partMs.Count == 0 ? 0 : partMs[Math.Min(partMs.Count - 1, (int)(q * partMs.Count))];
        int Over(float ms) => partMs.Count(x => x > ms);
        var m = Mem(); double secs = Ms(partAt, Time.GetTicksUsec()) / 1000;
        ulong front = 0; for (int i = 0; i < 4; i++) front += pipes[i] - partPipes[i];
        Log($"PERF part {part} | secs={N(secs)} frames={partMs.Count} fps={N(partMs.Count / Math.Max(0.001, secs))} p50={N(P(0.5))} p95={N(P(0.95))} p99={N(P(0.99))} worst={N(P(1))} over33={Over(33.4f)} over50={Over(50)} over100={Over(100)}"
            + $" gpu={N(partGpu / Math.Max(1, partMs.Count))} gpumax={N(partGpuMax)} shaders={shadersMade - madeAt} late={shadersLate - lateAt} shaderms={N(shadersMs - msAt)} pipes={front} pipesbg={pipes[4] - partPipes[4]}"
            + $" gc0={GC.CollectionCount(0) - partGc0} gc2={GC.CollectionCount(2) - partGc2} alloc={(GC.GetTotalAllocatedBytes() - partAlloc) >> 20}"
            + $" ram={m.Ram} dram={m.Ram - mem0.Ram} heap={m.Heap} dheap={m.Heap - mem0.Heap} video={m.Video} dvideo={m.Video - mem0.Video} texture={m.Texture} nodes={m.Nodes} dnodes={m.Nodes - mem0.Nodes} objects={m.Objects} dobjects={m.Objects - mem0.Objects} free={m.Free}"
            + $" tgame={N(sumGame)} tdraw={N(sumDraw)} tafter={N(sumAfter)} twait={N(sumWait)} tlost={N(sumLost)} tgpuover={N(sumGpuOver)}{Heat()}");
        part = "";
    }

    void MemLine(string at) { var m = Mem(); Log($"PERF mem {at} | ram={m.Ram} heap={m.Heap} video={m.Video} texture={m.Texture} nodes={m.Nodes} objects={m.Objects} free={m.Free} {CardArt.Store()}"); }

    TimeSpan pauseWas, cpuWas;
    static TimeSpan CpuNow() { if (OS.HasFeature("mobile")) return default; using var p = System.Diagnostics.Process.GetCurrentProcess(); return p.TotalProcessorTime; }   // what every thread of the game used
    static TimeSpan PauseNow() => OS.HasFeature("mobile") ? default : GC.GetTotalPauseDuration();   // the phone's .NET does not measure it
    /// What one full garbage collection costs here (only where it cannot hide a leak: at the start and at the very end).
    void GcCost(string at) { long heap = GC.GetTotalMemory(false) >> 20; ulong t = Time.GetTicksUsec(); GC.Collect(); Log($"PERF gc {at} | ms={N(Ms(t, Time.GetTicksUsec()))} heap={heap}"); }
    static int cpuRows;
    /// After each CPU decision: how long it thought and what that did to the frames meanwhile (Engine/AiProbe.cs).
    public static void Cpu(PoC.Engine.Duel d)
    {
        if (PoC.Engine.Ai.Probe?.Rows is not { } r || r.Count <= cpuRows) return;
        cpuRows = r.Count; var x = r[^1];
        Log($"PERF cpu ms={N(x.Ms)} kind={x.Kind} options={x.Options} worlds={x.Worlds + x.DeepWorlds} framemax={N(x.FrameMaxMs)} over33={x.Frames33} over50={x.Frames50} alloc={x.Bytes >> 20} gc2={x.Gc2} turn={d.Turn} log={d.Log.Count}");
    }

    static int Unprepared;   // shaders made at their first use
    static readonly System.DateTime born = Born();
    static System.DateTime Born() { try { return Process.GetCurrentProcess().StartTime; } catch (Exception) { return System.DateTime.Now; } }
    static double SinceStart => (System.DateTime.Now - born).TotalMilliseconds;
    ulong sceneId, justAt; string justMade = ""; int heatTick;

    public static void Log(string line)
    {
        GD.Print(line);
        lock (gate) file?.WriteLine($"{Time.GetTicksMsec()} {line}");
    }

    /// Something the player would notice happened (a duel step, a screen change): slow frames after it name it.
    public static void Note(string what) { lastNote = what; lastNoteAt = Time.GetTicksUsec(); Log("PERF note " + what); }

    static string Named(string code)
    {
        if (constNames is { IsCompletedSuccessfully: true } c && c.Result.TryGetValue(code.Replace("\r\n", "\n"), out var n)) return n;
        return $"{(code.Contains("canvas_item") ? "2d" : code.Contains("shader_type sky") ? "sky" : code.Contains("shader_type particles") ? "particles" : "3d")}#{Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(code)))[..8]}/{code.Length}";
    }

    /// MenuBase made a shader: `why` is "warm" (ahead of time) or "first use" (the frame waited for it).
    public static void Shader(Shader sh, string code, string why, ulong start)
    { if (why == "first use") { Unprepared++; }
        double ms = Ms(start, Time.GetTicksUsec());
        string name = Named(code);
        shaderNames[sh.GetInstanceId()] = name;
        string by = why == "warm" ? "" : " by " + string.Join(" < ", new StackTrace(2, false).GetFrames().Select(f => f.GetMethod()).Where(m => m?.DeclaringType != null && m.Name is not ("ShaderOf" or "Mat" or "Shade" or "MoveNext" or "Start"))
            .Take(3).Select(m => m!.Name));
        made.Add($"{name} {ms:0.0} ms {why}"); madeMs += ms;
        shadersMade++; shadersMs += ms; if (why != "warm") shadersLate++;
        Log($"PERF shader {name} {ms:0.0} ms {why}{by}");
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        constNames = Task.Run(() =>
        {
            var d = new Dictionary<string, string>();
            foreach (var t in typeof(PerfProbe).Assembly.GetTypes())
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if (f.IsLiteral && f.FieldType == typeof(string) && f.GetRawConstantValue() is string s && s.Contains("shader_type")) d.TryAdd(s.Replace("\r\n", "\n"), f.Name);
            return d;
        });
        string name = $"perf_{System.DateTime.Now:yyyyMMdd_HHmmss}.txt";
        foreach (var dir in OS.HasFeature("android") ? new[] { OS.GetSystemDir(OS.SystemDir.Downloads) + "/chaosrift_perf", "/storage/emulated/0/Android/data/org.chaosrift.game.perf/files" } : new[] { ProjectSettings.GlobalizePath("user://") })
            try { Directory.CreateDirectory(dir); file = new StreamWriter($"{dir}/{name}"); file.WriteLine("0 PERF log"); file.Flush(); GD.Print($"PERF file {dir}/{name}"); break; }
            catch (Exception e) { file = null; GD.Print($"PERF no file in {dir}: {e.Message}"); }
        view = GetTree().Root.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(view, true);
        Log($"PERF start {OS.GetModelName()} android={OS.GetVersion()} cores={System.Environment.ProcessorCount} gpu={RenderingServer.GetVideoAdapterName()} {RenderingServer.GetVideoAdapterApiVersion()} screen={DisplayServer.ScreenGetSize()} {DisplayServer.ScreenGetRefreshRate():0} Hz args={string.Join(' ', OS.GetCmdlineUserArgs())}");
        long Size(string dir) { try { return new DirectoryInfo(ProjectSettings.GlobalizePath(dir)).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) >> 10; } catch (Exception) { return 0; } }
        Log($"PERF launch probe up {SinceStart:0} ms after the app started | ram total={Proc("/proc/meminfo", "MemTotal:")} | saved from earlier launches: shaders {Size("user://shader_cache")} KB, graphics pipelines {Size("user://vulkan")} KB (0 = first launch){Heat()}");
        Part("Cold start");
        t0 = secStart = Time.GetTicksUsec();
        GetTree().ProcessFrame += Frame;   // connected first, so it runs before anything that waits for a frame
        var after = Callable.From(() => { tAfter = Time.GetTicksUsec(); });
        // code that waited for the drawn frame (a Field Spell world is built there) runs inside FramePostDraw, in the order it asked:
        // asking last, just before each frame is drawn, tells when all of it is done
        RenderingServer.FramePreDraw += () => { tPre = Time.GetTicksUsec(); RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, after, (uint)ConnectFlags.OneShot); };
        RenderingServer.FramePostDraw += () => tPost = Time.GetTicksUsec();
        if (OS.HasFeature("self_play") || OS.GetCmdlineUserArgs().Contains("--selfplay")) { Watchdog(); Tour(); }
    }

    static bool Flag(Node s, string f) => typeof(DuelField).GetField(f, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(s) is true;

    string Where()
    {
        if (GetTree().CurrentScene is not { } s) return "between screens";
        string n = s.GetType().Name;
        if (s is DuelField) n += Flag(s, "opening") ? "/field opening" : Flag(s, "choosing") ? "/RPS waiting" : Flag(s, "calling") ? "/RPS playing" : "/duel";
        return Transition.Busy ? n + " (sliding)" : n;
    }

    /// Start of a frame: judges the one that just ended.
    void Frame()
    {
        ulong now = Time.GetTicksUsec(); double ms = Ms(t0, now); beat = now;
        bool drew = tPre >= t0 && tPost >= tPre;   // a frame can go by without drawing
        double game = drew ? Ms(t0, tPre) : ms, draw = drew ? Ms(tPre, tPost) : 0, after = drew ? Ms(tPost, tAfter) : 0, wait = drew ? Ms(Math.Max(tPost, tAfter), now) : 0;
        double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(view) + ((GetTree().CurrentScene as DuelField)?.TableMs ?? 0);
        frames++; worst = Math.Max(worst, ms); gpuSum += gpu; gpuMax = Math.Max(gpuMax, gpu); waitSum += wait;
        partMs.Add((float)ms); sumGame += game; sumDraw += draw; sumAfter += after; sumWait += wait; sumLost += Math.Max(0, ms - 17); sumGpuOver += Math.Max(0, Math.Min(ms, gpu) - 17); partGpu += gpu; partGpuMax = Math.Max(partGpuMax, gpu);
        if (GetTree().CurrentScene is { } cs && cs.GetInstanceId() != sceneId) { sceneId = cs.GetInstanceId(); Log($"PERF scene {cs.GetType().Name} on screen {SinceStart:0} ms after the app started"); }
        int g0 = GC.CollectionCount(0), g2 = GC.CollectionCount(2);
        string pipe = ""; bool any = false;
        for (int i = 0; i < 5; i++) { ulong v = RenderingServer.GetRenderingInfo(Pipes[i]); if (v != pipes[i]) { pipe += $" {PipeNames[i]}+{v - pipes[i]}"; any |= i < 4; } pipes[i] = v; }
        if (pipe.Contains(" draw+")) Log($"PERF unprepared{pipe} | {ms:0} ms at {Where()}");   // compiled as it was drawn: harmless here, seconds on an old phone
        if (ms > 33.4)
        {
            slow++;
            string fresh = "";
            if (any) { var l = new List<string>(); Fresh(GetTree().Root, l); if (l.Count > 0) fresh = $" first drawn: {string.Join(", ", l.Take(12))}{(l.Count > 12 ? $" and {l.Count - 12} more" : "")}"; }
            Log($"PERF slow {ms:0} ms (game {game:0} draw {draw:0} after {after:0} wait {wait:0} gpu {gpu:0}) at {Where()}  gcpause={(PauseNow() - pauseWas).TotalMilliseconds:0} cores={(CpuNow() - cpuWas).TotalMilliseconds / ms:0.0}"
                + (made.Count > 0 ? $" | shaders made {made.Count}, {madeMs:0} ms: {string.Join(", ", made.Take(6))}" : "")
                + (made.Count == 0 && draw > 15 && now - justAt < 700_000 ? $" | finishing shaders made just before: {justMade}" : "")
                + (pipe != "" ? $" | pipelines{pipe}{fresh}" : "") + (g0 != gc0 ? $" | garbage {g0 - gc0}/{g2 - gc2}" : "")
                + (lastNote != "" ? $" | {Ms(lastNoteAt, now):0} ms after {lastNote}" : ""));
        }
        pauseWas = PauseNow(); cpuWas = CpuNow();
        if (made.Count > 0) { justMade = string.Join(", ", made.Take(4)); justAt = now; }
        (gc0, gc2) = (g0, g2); made.Clear(); madeMs = 0;
        if (now - secStart >= 1_000_000)
        {
            Log($"PERF sec fps={frames * 1e6 / (now - secStart):0} worst={worst:0} slow={slow} gpu={gpuSum / frames:0.0}/{gpuMax:0.0} idle={waitSum / frames:0.0} at {Where()} mem={Mem().Ram} heap={GC.GetTotalMemory(false) >> 20} video={(ulong)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) >> 20}");
            if (++heatTick % 10 == 0 && Heat() is { Length: > 0 } h) Log($"PERF heat{h} free={Proc("/proc/meminfo", "MemAvailable:")}");
            lock (gate) file?.Flush();
            secStart = now; frames = slow = 0; worst = gpuSum = gpuMax = waitSum = 0;
        }
        t0 = Time.GetTicksUsec();   // the logging itself is not charged to the next frame
    }

    /// What is on screen now and wasn't when this last looked: the suspects for the pipelines just compiled.
    void Fresh(Node n, List<string> to)
    {
        if (n is CanvasItem ci) { if (!ci.Visible) return; Seen(ci.Material, to); }
        else if (n is Node3D { Visible: false }) return;
        if (n is GeometryInstance3D g)
        {
            Seen(g.MaterialOverride, to); Seen(g.MaterialOverlay, to);
            if (g.MaterialOverride == null)
            {
                if (g is MeshInstance3D { Mesh: not null } m) for (int i = 0; i < m.GetSurfaceOverrideMaterialCount(); i++) Seen(m.GetActiveMaterial(i), to);
                if (g is MultiMeshInstance3D { Multimesh.Mesh: { } mm }) for (int i = 0; i < mm.GetSurfaceCount(); i++) Seen(mm.SurfaceGetMaterial(i), to);
            }
            if (g is GpuParticles3D p) { Seen(p.ProcessMaterial, to); if (p.DrawPass1 is { } d && d.GetSurfaceCount() > 0) Seen(d.SurfaceGetMaterial(0), to); }
        }
        for (int i = 0, c = n.GetChildCount(); i < c; i++) Fresh(n.GetChild(i), to);
    }

    void Seen(Material? m, List<string> to)
    {
        string? name = m switch
        {
            ShaderMaterial { Shader: { } sh } => shaderNames.TryGetValue(sh.GetInstanceId(), out var s) ? s : shaderNames[sh.GetInstanceId()] = Named(sh.Code),
            StandardMaterial3D st => $"Standard({st.ShadingMode},{st.Transparency},{st.BlendMode},{st.BillboardMode},{st.CullMode})",
            _ => m?.GetClass(),
        };
        if (name != null && drawn.Add(name)) to.Add(name);
    }
}
