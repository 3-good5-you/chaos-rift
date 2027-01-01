using System.Diagnostics;
using System.Numerics;
using PoC.Engine;

namespace PoC.Check;

/// Challenge solver (PLAN_CHALLENGES.md §7): every play of yours against every answer of the rival, on real duels.
/// `solve [id]` prints for each puzzle: winnable or not, the openings that still win, how often random play wins
/// against the CPU and whether the CPU (Seer) solves it. `solve <id> nocache` searches without the cache, to check the cache itself.
/// `solve m04,m05 s=300 lp=100`: more time, their LP 100 higher (a puzzle set to the limit has no win then).
static class Solve
{
    sealed class Search
    {
        public readonly Puzzles.Puzzle Z; readonly double seconds; readonly bool cache, count;
        readonly Stopwatch sw = Stopwatch.StartNew(); readonly Dictionary<UInt128, bool> memo = new();
        public readonly Dictionary<string, bool> Firsts = new();   // each different board you can end your first turn on: does it still win?
        public long Nodes; public bool Cut;   // Cut: out of time or a pick too wide to list, so "no win" is not proven
        public Search(Puzzles.Puzzle z, double seconds, bool cache, bool count = false) { Z = z; this.seconds = seconds; this.cache = cache; this.count = count; }

        public Duel At(List<Command> path) { Nodes++; return new Duel(Puzzles.Setup(Z), path); }

        public List<int[]> Moves(Prompt p)
        {
            int n = p.Options.Count;
            if (p.Min <= 1 && p.Max <= 1) return Enumerable.Range(0, n).Select(i => new[] { i }).ToList();
            if (n > 12) { n = 12; Cut = true; }
            return Enumerable.Range(0, 1 << n).Where(m => BitOperations.PopCount((uint)m) is var b && b >= p.Min && b <= p.Max)
                .Select(m => Enumerable.Range(0, n).Where(i => (m >> i & 1) == 1).ToArray()).ToList();
        }

        /// Can you still force the win from here? The rival sees everything and picks its best answer.
        public bool Win(List<Command> path, Duel d)
        {
            if (d.Over) return d.Winner == 0;
            if (sw.Elapsed.TotalSeconds > seconds) { Cut = true; return false; }
            var p = d.Pending!;
            // only settled boards are cached: mid-effect, two different resolutions can show the same prompt
            UInt128? key = cache && p.Kind is Ask.Main or Ask.Battle ? Hash(Key(d)) : null;
            if (key is { } k0 && memo.TryGetValue(k0, out bool known)) return known;
            bool mine = p.Player == 0, res = !mine, first = count && mine && d.Turn == 3 && p.Kind is Ask.Main or Ask.Battle && Z.Turns > 1;
            foreach (var m in Moves(p))
            {
                path.Add(new Command(p.Player, m));
                bool w = Win(path, At(path));
                path.RemoveAt(path.Count - 1);
                if (first && p.Options[m[0]].Act == Act.EndTurn) { var b = Shape(d); Firsts[b] = Firsts.GetValueOrDefault(b) || w; }
                if (w == mine) { res = mine; if (!first) break; }   // the whole first turn is walked, to count its winning ends
            }
            if (key is { } k1 && !Cut) memo[k1] = res;
            return res;
        }
    }

    /// Everything that can change what happens next. StateHash alone is not enough: it leaves out equip targets, stats,
    /// counters and once-per-turn marks.
    static UInt128 Hash(string s) { var b = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(s)); return new(BitConverter.ToUInt64(b, 0), BitConverter.ToUInt64(b, 8)); }
    static string Key(Duel d) => d.StateHash() + d.Pending
        + string.Join(";", d.Cards.Select(c => $"{c.Uid}:{c.Controller}:{c.EquippedTo?.Uid}:{(c.OnField && c.Data.IsMonster ? $"{d.Atk(c)}/{d.Def(c)}" : "")}:{c.TempAtk}:{c.TempDef}:{c.Attacks}:{c.PositionChangedThisTurn}:{c.SetTurn}:{c.SummonTurn}:{string.Join(",", c.Vars.OrderBy(v => v.Key))}"))
        + d.P(0).NormalSummoned + d.P(1).NormalSummoned + string.Join(",", d.TurnFlags.Order()) + string.Join(",", d.Flags.OrderBy(f => f.Key));

    /// A board as a player sees it: names, positions, ATK and LP, whatever order it was built in.
    static string Shape(Duel d) => string.Join("|", new[] { 0, 1 }.Select(i => d.P(i).Lp + "/"
        + string.Join(",", d.P(i).Monsters.Where(c => c != null).Select(c => $"{c!.Name}{c.FaceUp}{c.Defense}{d.Atk(c)}").Order()) + "/"
        + string.Join(",", d.P(i).Spells.Where(c => c != null).Select(c => $"{c!.Name}{c.FaceUp}").Order()) + "/" + string.Join(",", d.P(i).Hand.Select(c => c.Name).Order())));

    public static int Run(string id, bool cache, double seconds = 45, int lp = 0)
    {
        var list = Puzzles.All.Where(z => id == "" || id.Split(',').Contains(z.Id)).Select(z => lp > 0 ? z with { TheirLp = z.TheirLp + lp } : z).ToList();
        if (list.Count == 0) { Console.WriteLine($"no puzzle '{id}'"); return 1; }
        Ai.Threads = 1;
        _ = new Duel(Puzzles.Setup(list[0]));   // builds the card scripts once, before the threads start
        int bad = 0;
        Parallel.ForEach(list, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, z =>
        {
            var line = One(z, cache, seconds, out bool ok);
            if (!ok) Interlocked.Increment(ref bad);
            lock (list) Console.WriteLine(line);
        });
        Console.WriteLine(bad == 0 ? "EVERY PUZZLE HAS A FORCED WIN" : $"{bad} PUZZLE(S) WITHOUT A PROVEN WIN");
        return bad == 0 ? 0 : 1;
    }

    /// Composed puzzles (no scripted line: the solution depends on what the rival does): a win can be forced.
    public static void Prove(IEnumerable<Puzzles.Puzzle> list, Action<bool, string> check)
    {
        _ = new Duel(Puzzles.Setup(Puzzles.All[0]));
        Parallel.ForEach(list, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, z =>
        {
            var s = new PuzzleMind(150) { Exact = true }; bool w = s.Win(new Duel(Puzzles.Setup(z)));   // every answer of the rival, no shortcuts
            lock (check) check(w, $"{z.Id} {z.Name}: a win can be forced{(s.Cut ? " (search ran out of time)" : "")}");
        });
    }

    /// The rival of a Challenge (PuzzleMind.Defend) against a board that can't be won: whoever plays your side never wins.
    public static int Rival(string id, int games)
    {
        Ai.Threads = 1; _ = new Duel(Puzzles.Setup(Puzzles.All[0])); int lost = 0; double worst = 0;
        var list = Puzzles.All.Where(z => z.Turns > 1 && (id == "" || z.Id == id)).ToList();
        int played = 0;
        Parallel.ForEach(list, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, z0 =>
        {
            var z = z0 with { TheirLp = z0.TheirLp + 100 }; var proof = new PuzzleMind(40);
            if (proof.Win(new Duel(Puzzles.Setup(z))) || proof.Cut) return;   // not at its limit, or not proven in time: says nothing about the rival
            for (int g = 0; g < games; g++)
            {
                var d = new Duel(Puzzles.Setup(z)); var rng = new Rng((ulong)g); var you = new Ai(0, (ulong)g, Brain.Plus); var m = new PuzzleMind();
                while (!d.Over)
                {
                    if (d.Pending!.Player == 0) { d.Submit(g % 2 == 0 ? you.Decide(d) : new Command(0, PuzzleMind.LooseMove(d, rng))); continue; }
                    var sw = Stopwatch.StartNew(); d.Submit(m.Defend(d)); lock (list) worst = Math.Max(worst, sw.Elapsed.TotalSeconds);
                }
                Interlocked.Increment(ref played);
                if (d.Winner == 0) { Interlocked.Increment(ref lost); Console.WriteLine($"{z.Id} game {g}: beaten at {z.TheirLp} LP"); }
            }
        });
        Console.WriteLine($"rival: {played} games on unwinnable boards, beaten {lost} times, slowest answer {worst:0.0}s"); return lost == 0 && played > 0 ? 0 : 1;
    }

    /// Duel.Copy against Duel.Replay: on random plays of every puzzle and of full duels, a copy taken at any prompt offers the
    /// same answers and reaches the same end as the original.
    public static int Copies(int games)
    {
        int bad = 0, taken = 0; Ai.Threads = 1; _ = new Duel(Puzzles.Setup(Puzzles.All[0]));
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, g =>
        {
            var rng = new Rng((ulong)g + 1); DuelSetup s;
            if (g % 2 == 0) s = Puzzles.Setup(Puzzles.All[g / 2 % Puzzles.All.Length]);
            else s = Bots.RandomSetup(rng);
            var d = new Duel(s); var ais = new[] { new Ai(0, (ulong)g, Brain.Plus), new Ai(1, (ulong)g + 9, Brain.Plus) };
            for (int k = 0; k < 500 && !d.Over; k++)
            {
                // a copy, and a copy of a copy a few moves on, both followed to the end of the original's next moves
                var a = d.Copy(); var b = d.Replay(); Interlocked.Increment(ref taken);
                foreach (var f in Uncopied(a, d)) missed.TryAdd(f, $"game {g} move {k}");
                string at = $"game {g} move {k}: {d.Pending}";
                for (int n = 0; n < 12 && !b.Over; n++)
                {
                    if (a.Over || a.Pending!.ToString() != b.Pending!.ToString() || a.StateHash() != b.StateHash()) { if (Interlocked.Increment(ref bad) <= 5) Console.WriteLine($"DIFFERS after {n} moves, {at}\n   copy   {a.Pending} {a.StateHash()}\n   replay {b.Pending} {b.StateHash()}"); return; }
                    var c = Bots.Decide(b, rng); if (n % 4 == 2) a = a.Copy(); a.Submit(c); b.Submit(c);
                }
                if (a.Over != b.Over || a.Winner != b.Winner) { Interlocked.Increment(ref bad); return; }
                for (int j = rng.Int(4); j >= 0 && !d.Over; j--) d.Submit(ais[d.Pending!.Player].Decide(d));
            }
        });
        foreach (var (f, where) in missed) Console.WriteLine($"NOT CARRIED OVER by Duel.Copy: {f}, {where}");
        Console.WriteLine($"copies: {taken} compared, {bad} different, {missed.Count} fields missed"); return bad == 0 && missed.IsEmpty && taken > games ? 0 : 1;
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> missed = new();
    // caches, where a copy came from, what a replay was told, and what is written anew before each question; Seq only ever counts on
    static readonly HashSet<string> Own = new() { "origin", "since", "wards", "graveStats", "replayKnown", "allower", "QueryPlayer", "QueryField", "Seq", "Affecting", "Targeter" };
    static readonly System.Reflection.FieldInfo[] Plainly = typeof(Duel).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
        .Where(f => !Own.Contains(f.Name) && Say(f.FieldType)).ToArray();
    static bool Say(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Card) || t == typeof(int[]) || t == typeof(bool[]) || t == typeof(HashSet<string>) || t == typeof(List<Card>) || t == typeof(HashSet<Card>)
        || t == typeof(Dictionary<string, int>) || Nullable.GetUnderlyingType(t) is { } u && Say(u);
    static string Show(object? v) => v switch
    {
        null => "", string s => s, Card c => "#" + c.Uid, HashSet<string> h => string.Join(",", h.Order()), IEnumerable<Card> l => string.Join(",", l.Select(c => c.Uid)),
        Dictionary<string, int> m => string.Join(",", m.Where(x => x.Value != 0).OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}")), System.Collections.IEnumerable e => string.Join(",", e.Cast<object>()), _ => v.ToString()!,
    };
    /// The plain fields of a duel that a copy has otherwise than the duel it was made from: state added later that Duel.Copy doesn't know of.
    static IEnumerable<string> Uncopied(Duel copy, Duel from) => Plainly.Where(f => Show(f.GetValue(copy)) != Show(f.GetValue(from))).Select(f => f.Name);

    /// The solver itself: a known win is found, an impossible one is not, and the cache changes nothing.
    public static void SelfCheck(Action<bool, string> check)
    {
        bool Wins(Puzzles.Puzzle z, bool cache) { var s = new Search(z, 60, cache); bool w = s.Win(new(), s.At(new())); check(!s.Cut, $"solver: {z.Id} searched to the end"); return w; }
        foreach (var id in new[] { "c03", "c08", "m02" })
        {
            var z = Puzzles.Get(id)!;
            check(Wins(z, true) && Wins(z, false), $"solver: {id} is a forced win, with and without the cache");
            foreach (bool exact in new[] { true, false })
                check(new PuzzleMind { Exact = exact }.Win(new Duel(Puzzles.Setup(z))) && !new PuzzleMind { Exact = exact }.Win(new Duel(Puzzles.Setup(z with { TheirLp = 20000 }))), $"PuzzleMind agrees on {id} (exact {exact})");
            if (z.Turns > 1) continue;   // proving "no" over two turns without the cache takes over a minute
            var hard = z with { TheirLp = 20000 };
            check(!Wins(hard, true) && !Wins(hard, false), $"solver: {id} against 20000 LP is not");
        }
    }

    static string One(Puzzles.Puzzle z, bool cache, double seconds, out bool ok)
    {
        var sw = Stopwatch.StartNew(); var s = new Search(z, seconds, cache, count: true);
        var root = s.At(new()); var moves = s.Moves(root.Pending!); var wins = new List<string>(); bool idle = false;
        foreach (var m in moves)
        {
            var path = new List<Command> { new(0, m) };
            if (!s.Win(path, s.At(path))) continue;
            var o = root.Pending!.Options[m[0]]; wins.Add(o.ToString()); idle |= o.Act == Act.EndTurn;
        }
        ok = wins.Count > 0;
        double t = sw.Elapsed.TotalSeconds;
        const int plays = 1000; int lucky = 0;
        for (int i = 0; i < plays; i++)
        {
            var d = new Duel(Puzzles.Setup(z)); var rng = new Rng((ulong)(i + 1)); var foe = new Ai(1, (ulong)(i + 1), Brain.Plus);
            for (int k = 0; k < 400 && !d.Over; k++) d.Submit(d.Pending!.Player == 0 ? Bots.Decide(d, rng) : foe.Decide(d));
            if (d.Winner == 0) lucky++;
        }
        const int tries = 3; int cpu = 0;
        for (int i = 0; i < tries; i++)
        {
            var d = new Duel(Puzzles.Setup(z)); var ais = new[] { Ai.ForLevel(0, (ulong)(i + 1), 7), Ai.ForLevel(1, (ulong)(i + 50), 7) };
            for (int k = 0; k < 400 && !d.Over; k++) d.Submit(ais[d.Pending!.Player].Decide(d));
            if (d.Winner == 0) cpu++;
        }
        return $"{z.Id} {z.Name}: {(ok ? "WIN" : s.Cut ? "NOT PROVEN (search cut)" : "NO WIN")}  openings {wins.Count}/{moves.Count}{(s.Cut ? " (search cut)" : "")}{(z.Turns > 1 ? $"  FIRST TURNS {s.Firsts.Values.Count(x => x)} of {s.Firsts.Count} win" : "")}  random {100.0 * lucky / plays:0.0}%  cpu {cpu}/{tries}  {s.Nodes} boards {t:0.0}s"
            + (idle && z.Turns > 1 ? "\n    WASTED TURN: ending the first turn at once still wins" : "") + $"\n    {string.Join(" | ", wins)}";
    }
}
