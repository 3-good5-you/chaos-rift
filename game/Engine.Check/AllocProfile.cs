using System.Collections.Concurrent;
using System.Diagnostics.Tracing;

namespace PoC.Check;

/// AI_ALLOC=1 (PLAN_AI_SEER_PERF.md T0.3): which types the run allocates, from the runtime's own sampled
/// GCAllocationTick events (one per ~100 KB allocated, attributed to the type that crossed it). No call stacks
/// (that needs dotnet-trace), but closure / state-machine type names show their method. Slows the run: never time with it.
sealed class AllocProfile : EventListener
{
    readonly ConcurrentDictionary<string, long> bytes = new();

    protected override void OnEventSourceCreated(EventSource s)
    {
        if (s.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(s, EventLevel.Verbose, (EventKeywords)0x1);   // GC keyword
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName?.StartsWith("GCAllocationTick") != true || e.PayloadNames == null) return;
        int ti = e.PayloadNames.IndexOf("TypeName"), ai = e.PayloadNames.IndexOf("AllocationAmount64");
        if (ti < 0 || ai < 0) return;
        long amount = Convert.ToInt64(e.Payload![ai]);
        bytes.AddOrUpdate(e.Payload[ti] as string ?? "?", amount, (_, v) => v + amount);
    }

    public void Report(int top = 30)
    {
        long all = bytes.Values.Sum();
        Console.WriteLine($"alloc profile (sampled): {all >> 20} MB");
        foreach (var (t, b) in bytes.OrderByDescending(kv => kv.Value).Take(top).Select(kv => (kv.Key, kv.Value)))
            Console.WriteLine($"  {100.0 * b / all,5:0.0}%  {b >> 20,6} MB  {t}");
    }
}
