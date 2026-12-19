using System.Text;
using PoC.Engine;

namespace PoC.Check;

/// Golden decision harness (game/PLAN_AI_SEER_PERF.md T0.2): proves a performance change leaves every CPU decision as it was.
///   seergolden record <file> [duels=12] [maxTurn=0]   Seer vs Seer, every time budget lifted (int.MaxValue), so the
///                                                      work per decision is fixed by world counts and the picks repeat.
///   seergolden diff <a> <b>                            compare two records; exit 1 on any difference.
/// Each prompt of each duel is one row: the prompt (who, kind, text, min/max, source), every option in order by what it
/// is (act, card, target, arg, text - not just how many), the picks, the actions picked, the command, and two digests of
/// the duel right after the answer: StateHash, and a wider one (every card's state and vars, stats on the field, flags,
/// chain, lingering effects, logs, the next prompt).
/// Env: AI_THREADS (simulation threads, Program.cs), GOLDEN_PAR (duels at once, default 1),
/// GOLDEN_MUTATE=swap|nocombo (self-tests: must produce differences), AI_PROBE=1 (coverage totals: the probe never
/// changes a decision, and a record made with it on must equal one made with it off).
static class Golden
{
    public static int Run(string[] a)
    {
        if (a[1] == "record" && a.Length >= 3)
        {
            Record(a[2], a.Length > 3 ? int.Parse(a[3]) : 12, a.Length > 4 ? int.Parse(a[4]) : 0);
            return 0;
        }
        if (a[1] == "diff" && a.Length >= 4) return Diff(a[2], a[3]);
        Console.WriteLine("seergolden record <file> [duels] [maxTurn] | seergolden diff <a> <b>");
        return 2;
    }

    static readonly string[] Cols = { "duel", "step", "log", "player", "kind", "text", "minmax", "source", "options", "picks", "picked", "command", "statehash", "state" };

    static void Record(string file, int duels, int maxTurn)
    {
        var db = CardDb.Shared;
        var decks = db.DeckNames().ToList();
        var rng = new Rng(99);   // the seerbench deck and seed draw
        var setups = new List<DuelSetup>();
        for (int g = 0; g < duels; g++)
        {
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            setups.Add(setup);
        }
        string mutate = Environment.GetEnvironmentVariable("GOLDEN_MUTATE") ?? "";
        int par = int.Parse(Environment.GetEnvironmentVariable("GOLDEN_PAR") ?? "1");
        Ai.Used = null; Ai.Overruled = null;   // nothing shared between duels may learn while they run
        Scripts.Get(db.Named("Pot of Greed")); new Ai(0, 0);   // build the shared registries before duels start side by side (their lazy build isn't thread-safe)
        var outs = new string[duels];
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, duels, new ParallelOptions { MaxDegreeOfParallelism = par }, g =>
        {
            var sb = new StringBuilder();
            var d = new Duel(setups[g]);
            var ais = new Ai[2];
            for (int p = 0; p < 2; p++)
            {
                ais[p] = Ai.ForLevel(p, (ulong)(1000 * g + 17 * p + 3), 7);
                ais[p].TimeBudgetMs = ais[p].DecisionBudgetMs = ais[p].TurnBudgetMs = ais[p].JudgeBudgetMs = int.MaxValue;
                ais[p].ProbeRoot = true;
                if (mutate == "nocombo") ais[p].Combo = false;
            }
            bool swapped = false;
            for (int step = 0; !d.Over && step < 4000 && (maxTurn == 0 || d.Turn <= maxTurn); step++)
            {
                var pr = d.Pending!;
                int log = d.Log.Count;
                string opts = string.Join(" ; ", pr.Options.Select((o, i) => $"{i}:{OptId(o)}"));
                var cmd = ais[pr.Player].Decide(d);
                // Self-test: the same index now names another action (an option list reordered by a change); the
                // count, the indexes and the options as listed above all stay the same - only what was done differs.
                if (mutate == "swap" && !swapped && g == 0 && step >= 40 && cmd.Picks.Length == 1
                    && pr.Options.FindIndex(o => OptId(o) != OptId(pr.Options[cmd.Picks[0]])) is >= 0 and var j)
                {
                    (pr.Options[cmd.Picks[0]], pr.Options[j]) = (pr.Options[j], pr.Options[cmd.Picks[0]]);
                    swapped = true;
                    Console.WriteLine($"mutate: duel 0 step {step}: option {cmd.Picks[0]} swapped with {j}");
                }
                string picked = string.Join(" + ", cmd.Picks.Select(i => OptId(pr.Options[i])));
                d.Submit(cmd);
                sb.Append(string.Join("\t", g, step, log, pr.Player, pr.Kind, Clean(pr.Text), $"{pr.Min}-{pr.Max}{(pr.CancelOk ? "c" : "")}",
                    CardId(pr.Source), opts, string.Join(",", cmd.Picks), picked, cmd.ToString(), Fnv(d.StateHash()), Fnv(Wide(d)))).Append('\n');
            }
            sb.Append(string.Join("\t", g, "end", d.Log.Count, d.Winner, d.Turn, Clean(d.EndReason), "", "", "", "", "", "", Fnv(d.StateHash()), Fnv(Wide(d)))).Append('\n');
            outs[g] = sb.ToString();
            lock (Console.Out) Console.WriteLine($"duel {g}: {d.Log.Count} commands, turn {d.Turn}, winner {d.Winner}, {t0.Elapsed.TotalSeconds:0} s");
        });
        File.WriteAllText(file, string.Join("\t", Cols) + "\n" + string.Concat(outs));
        Console.WriteLine($"recorded {duels} duels -> {file} in {t0.Elapsed.TotalSeconds:0} s, cpu {System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds:0} s (AI threads {Ai.Threads}, duels at once {par}, mutate '{mutate}')");
        if (Ai.Probe is { } pr2)
            Console.WriteLine($"coverage: {pr2.Rows.Count} decisions, search worlds {pr2.Worlds}, deep worlds {pr2.DeepWorlds}, deep jobs {pr2.DeepJobs}, deep prefixes {pr2.DeepPrefixes}, judge worlds {pr2.JudgeWorlds}, judge candidates {pr2.JudgeCands}, replays {pr2.Replays}");
    }

    static string Clean(string? s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ');

    static string CardId(Card? c) => c == null ? "-" : $"{c.Name}#{c.Uid}@{c.Loc}{c.Zone}c{c.Controller}{(c.FaceUp ? "u" : "d")}{(c.Defense ? "D" : "A")}";

    /// What an option is, in order of the list: its action, card and target (with where they are), arg and text.
    static string OptId(Opt o) => $"{o.Act}|{CardId(o.Card)}|{CardId(o.Target)}|{o.Arg}|{Clean(o.Text)}";

    static string Fnv(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char ch in s) h = (h ^ ch) * 1099511628211UL;
        return h.ToString("x16");
    }

    /// More of the duel than StateHash: each card's per-stay state and script vars, ATK/DEF on the field, both players'
    /// counters and Extra Decks, the duel's flags, chain, lingering effects, logs and the prompt it waits on.
    static string Wide(Duel d)
    {
        var sb = new StringBuilder(d.StateHash());
        sb.Append($"|seq{d.Seq} b{d.BattleNo} w{d.Winner} {d.EndReason} log{d.Log.Count} ling{d.LingerCount} chain[{string.Join(",", d.Chain.Select(l => $"{l}/{l.Negated}/{l.NegatedBy?.Number}/{l.Speed}/{l.FromHand}/{l.IsCardActivation}/t{string.Join(".", l.X.T.Select(t => t.Uid))}"))}]");
        sb.Append($" att{d.Attacker?.Uid} tgt{d.AttackTarget?.Uid} neg{d.AttackNegated} win{d.Window} cb{d.ChainBase}");
        sb.Append(" F[" + string.Join(",", d.Flags.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value)) + "]");
        sb.Append(" TF[" + string.Join(",", d.TurnFlags.Order(StringComparer.Ordinal)) + "] BF[" + string.Join(",", d.BattleFlags.Order(StringComparer.Ordinal)) + "]");
        sb.Append($" lf{d.LeftFieldLog.Count} sl{d.SummonLog.Count} tt{d.TurnsTaken[0]},{d.TurnsTaken[1]}");
        foreach (var p in d.Players) sb.Append($" P{p.Index}:{p.Lp},{p.NormalSummoned},{p.ExtraSummons},X[{string.Join(",", p.Extra.Select(c => c.Uid))}]");
        foreach (var c in d.Cards)
        {
            sb.Append($" {c.Uid}:{c.Loc}{c.Zone}c{c.Controller}{(c.FaceUp ? "u" : "d")}{(c.Defense ? "D" : "A")}{c.Summoned}{c.SummonTurn},{c.SetTurn},{c.PositionChangedThisTurn},{c.Attacks}");
            sb.Append($",{c.EquippedTo?.Uid},{c.TempAtk},{c.TempDef},{c.SummonedBy},{c.TempName},{c.Stint},{c.AsMonster?.Name},{c.IsToken}");
            if (c.Vars.Count > 0) sb.Append("{" + string.Join(",", c.Vars.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value)) + "}");
            if (c.Loc == Loc.Monster) sb.Append($"={d.Atk(c)}/{d.Def(c)}");
        }
        if (d.Pending is { } q) sb.Append($" pend P{q.Player} {q.Kind} {q.Text} {q.Min}-{q.Max} [{string.Join(";", q.Options.Select(OptId))}]");
        return sb.ToString();
    }

    static int Diff(string fa, string fb)
    {
        var a = File.ReadAllLines(fa).Skip(1).Select(l => l.Split('\t')).GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.ToList());
        var b = File.ReadAllLines(fb).Skip(1).Select(l => l.Split('\t')).GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.ToList());
        var both = a.Keys.Intersect(b.Keys).OrderBy(int.Parse).ToList();
        int rows = 0, bad = 0;
        // a duel in only one record is a difference too (review 2026-12-17: a record missing a duel passed)
        foreach (var g in a.Keys.Except(b.Keys).Concat(b.Keys.Except(a.Keys))) { bad++; Console.WriteLine($"DIFF duel {g}: only in {(a.ContainsKey(g) ? "a" : "b")}"); }
        foreach (var g in both)
        {
            var (ra, rb) = (a[g], b[g]);
            for (int i = 0; i < Math.Max(ra.Count, rb.Count); i++)
            {
                rows++;
                if (i >= ra.Count || i >= rb.Count) { bad++; Console.WriteLine($"DIFF duel {g}: one record ends at row {i} ({ra.Count} vs {rb.Count} rows)"); break; }
                var cols = Enumerable.Range(0, Cols.Length).Where(k => k >= ra[i].Length || k >= rb[i].Length || ra[i][k] != rb[i][k]).ToList();
                if (cols.Count == 0) continue;
                bad++;
                Console.WriteLine($"DIFF duel {g} step {ra[i][1]} (log {ra[i][2]}): differs in {string.Join(", ", cols.Select(k => Cols[k]))}");
                foreach (int k in cols.Where(k => k is 8 or 9 or 10 or 11)) Console.WriteLine($"   {Cols[k]}:\n     a: {Get(ra[i], k)}\n     b: {Get(rb[i], k)}");
                break;   // past the first difference the rest of that duel follows from it
            }
        }
        Console.WriteLine($"{both.Count} duels in both ({a.Count} / {b.Count}), {rows} rows compared: {(bad == 0 ? "IDENTICAL" : bad + " duel(s) differ")}"
            + (a.Count != b.Count ? "  (records cover different duels: compare records of the same size, or trim one first)" : ""));
        return bad == 0 && both.Count > 0 ? 0 : 1;
        static string Get(string[] r, int k) => k < r.Length ? r[k] : "(missing)";
    }
}
