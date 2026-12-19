using System.Diagnostics;

namespace PoC.Engine;

/// Optional CPU timing and memory counters (game/PLAN_AI_SEER_PERF.md, T0.1). Off unless a tool sets Ai.Probe
/// (Engine.Check AI_PROBE=1, the game's --ai-probe). Diagnostics only: no AI or engine code reads it, so it can't
/// change a decision. Totals are shared by the simulation threads (Interlocked); a row is one top-level decision
/// (the AI with ProbeRoot set), never a rollout's own decisions.
public sealed class AiProbe
{
    public long Replays, ReplayTicks, Rollouts, RolloutTicks, RolloutSteps, Evals, EvalTicks;
    public long Worlds, Options, DeepWorlds, DeepJobs, DeepPrefixes, JudgeWorlds, JudgeCands;

    public sealed record Row(int Log, Ask Kind, int Options, double Ms, long Replays, double ReplayMs, double RolloutMs,
        double EvalMs, long Worlds, long Distinct, long DeepWorlds, long DeepJobs, long DeepPrefixes, long JudgeWorlds,
        long JudgeCands, long Bytes, int Gc0, int Gc1, int Gc2, long Heap, double FrameMaxMs, int Frames33, int Frames50);
    public readonly List<Row> Rows = new();
    int flushed;

    static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
    public static long Now() => Stopwatch.GetTimestamp();

    public void Replay(long t0) { Interlocked.Increment(ref Replays); Interlocked.Add(ref ReplayTicks, Now() - t0); }
    public void Rollout(long t0, int steps) { Interlocked.Increment(ref Rollouts); Interlocked.Add(ref RolloutTicks, Now() - t0); Interlocked.Add(ref RolloutSteps, steps); }
    public void Eval(long t0) { Interlocked.Increment(ref Evals); Interlocked.Add(ref EvalTicks, Now() - t0); }
    public void Add(ref long counter, long n) => Interlocked.Add(ref counter, n);

    // ---- one top-level decision
    public readonly record struct Snap(long T, long Replays, long ReplayTicks, long RolloutTicks, long EvalTicks, long Worlds,
        long Options, long DeepWorlds, long DeepJobs, long DeepPrefixes, long JudgeWorlds, long JudgeCands, long Bytes, int G0, int G1, int G2);
    double frameMax; int f33, f50;

    public Snap Begin()
    {
        lock (this) { frameMax = 0; f33 = f50 = 0; }
        return new(Now(), Interlocked.Read(ref Replays), Interlocked.Read(ref ReplayTicks), Interlocked.Read(ref RolloutTicks),
            Interlocked.Read(ref EvalTicks), Interlocked.Read(ref Worlds), Interlocked.Read(ref Options), Interlocked.Read(ref DeepWorlds),
            Interlocked.Read(ref DeepJobs), Interlocked.Read(ref DeepPrefixes), Interlocked.Read(ref JudgeWorlds), Interlocked.Read(ref JudgeCands),
            GC.GetTotalAllocatedBytes(false), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
    }

    public void End(Snap s, Duel d, Prompt p)
    {
        long heap = Math.Max(GC.GetTotalMemory(false), GC.GetGCMemoryInfo().HeapSizeBytes);
        lock (this)
            Rows.Add(new Row(d.Log.Count, p.Kind, p.Options.Count, Ms(Now() - s.T), Replays - s.Replays, Ms(ReplayTicks - s.ReplayTicks),
                Ms(RolloutTicks - s.RolloutTicks), Ms(EvalTicks - s.EvalTicks), Worlds - s.Worlds, Options - s.Options, DeepWorlds - s.DeepWorlds,
                DeepJobs - s.DeepJobs, DeepPrefixes - s.DeepPrefixes, JudgeWorlds - s.JudgeWorlds, JudgeCands - s.JudgeCands,
                GC.GetTotalAllocatedBytes(false) - s.Bytes, GC.CollectionCount(0) - s.G0, GC.CollectionCount(1) - s.G1, GC.CollectionCount(2) - s.G2,
                heap, frameMax, f33, f50));
    }

    /// The game's main thread, each frame while the CPU thinks (frame time during a decision).
    public void Frame(double ms) { lock (this) { if (ms > frameMax) frameMax = ms; if (ms > 33) f33++; if (ms > 50) f50++; } }

    public const string CsvHeader = "log,kind,options,ms,replays,replay_ms,rollout_ms,eval_ms,worlds,distinct,deep_worlds,deep_jobs,deep_prefixes,judge_worlds,judge_cands,bytes,gc0,gc1,gc2,heap,frame_max_ms,frames33,frames50";
    static string Csv(Row r) => string.Join(",", r.Log, r.Kind, r.Options, r.Ms.ToString("0.0"), r.Replays, r.ReplayMs.ToString("0.0"), r.RolloutMs.ToString("0.0"),
        r.EvalMs.ToString("0.0"), r.Worlds, r.Distinct, r.DeepWorlds, r.DeepJobs, r.DeepPrefixes, r.JudgeWorlds, r.JudgeCands, r.Bytes, r.Gc0, r.Gc1, r.Gc2, r.Heap,
        r.FrameMaxMs.ToString("0.0"), r.Frames33, r.Frames50);

    /// Append the rows not written yet (the game: after each CPU decision, on the main thread). A file that can't be
    /// written (open in another program, disk full) is skipped and tried again next time: diagnostics must never stop
    /// the duel (review 2026-12-17: an IOException here reached the duel loop's catch-all and ended the loop).
    public void AppendCsv(string path)
    {
        List<Row> rows;
        int upTo;
        lock (this) { rows = Rows.Skip(flushed).ToList(); upTo = Rows.Count; }
        if (rows.Count == 0) return;
        try
        {
            bool head = !File.Exists(path) || new FileInfo(path).Length == 0;
            File.AppendAllLines(path, (head ? new[] { CsvHeader } : Array.Empty<string>()).Concat(rows.Select(Csv)));
            lock (this) flushed = upTo;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
