using System.Diagnostics;
using PoC.Engine;

namespace PoC.Check;

/// Brain-vs-brain league: random CPU-deck pairs, each played twice with seats swapped, so deck and seat luck
/// cancel. Run: dotnet run --project Engine.Check -c Release -- league Plus Classic 500
static class League
{
    public static int Worlds = int.Parse(Environment.GetEnvironmentVariable("SEER_WORLDS") ?? "6");
    public static void Run(Brain a, Brain b, int pairs) => _ =
        Run($"{a}", $"{b}", (seat, seed, x) => { var ai = new Ai(seat, seed, x ? b : a); ai.TimeBudgetMs = int.MaxValue; ai.Worlds = Worlds; return ai; }, pairs);

    /// CPU vs CPU by spec: a difficulty level ("3" = Ai.ForLevel, real time budgets) or a bare brain ("Classic",
    /// "Plus", "Seer"; no judge); a trailing "o" ("3o") = that CPU with the old fixed board score. LEAGUE_CHAOS=1: random effect-card decks (the whole card pool) instead of the
    /// CPU decks. Run: ... -- levels 3 Classic 200
    public static void Levels(string a, string b, int pairs)
    {
        if (Environment.GetEnvironmentVariable("JUDGE_LOG") == "1") Ai.Overruled = m => { lock (Console.Out) Console.WriteLine("  " + m); };
        _ = Run(a, b, (seat, seed, x) => Make(x ? b : a, seat, seed), pairs);
    }

    static readonly bool Chaos = Environment.GetEnvironmentVariable("LEAGUE_CHAOS") == "1";

    /// make(seat, seed, isB) builds one side's CPU.
    /// Returns a's win rate in percent.
    static double Run(string a, string b, Func<int, ulong, bool, Ai> make, int pairs, int? first = null)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));   // build shared tables before going parallel
        new Ai(0, 0);
        // LEAGUE_DECKS=remastered: the decks you face (rival ladders, tournament duelists) instead of the original CPU decks.
        var decks = (Environment.GetEnvironmentVariable("LEAGUE_DECKS") == "remastered" ? db.RemasteredDeckNames() : db.DeckNames()).ToList();
        int aWins = 0, bWins = 0, draws = 0, errors = 0;
        var thinks = new List<double>();
        var sw = Stopwatch.StartNew();
        int from = first ?? int.Parse(Environment.GetEnvironmentVariable("LEAGUE_FROM") ?? "0");
        Parallel.For(from, from + pairs, Cores, i =>
        {
            var rng = new Rng((ulong)(31000 + i));
            var setup = Chaos ? Bots.RandomSetup(rng, chaos: true) : new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            if (Chaos) setup.Classic = true;
            else
                for (int p = 0; p < 2; p++)
                {
                    var (main, extra) = db.Deck(decks[rng.Int(decks.Count)]);
                    setup.Main[p].AddRange(main); setup.Extra[p].AddRange(extra);
                }
            foreach (bool swap in new[] { false, true })
            {
                var ais = new[] { make(0, (ulong)i * 2 + 1, swap), make(1, (ulong)i * 2 + 2, !swap) };
                int aSeat = swap ? 1 : 0;
                try
                {
                    var d = new Duel(setup);
                    int steps = 0;
                    while (!d.Over && steps++ < 4000)
                    {
                        var ai = ais[d.Pending!.Player];
                        long t0 = Stopwatch.GetTimestamp();
                        var cmd = ai.Decide(d);
                        if (ai.Brain == Brain.Seer || ai.JudgeWorlds > 0)
                        {
                            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                            lock (thinks) { thinks.Add(ms); }
                            if (ms > 15000) Console.WriteLine($"slow {ms:0} ms: pair {i} swap {swap} log {d.Log.Count} {d.Pending}");
                        }
                        d.Submit(cmd);
                    }
                    if (!d.Over || d.Winner < 0) Interlocked.Increment(ref draws);
                    else if (d.Winner == aSeat) Interlocked.Increment(ref aWins);
                    else Interlocked.Increment(ref bWins);
                }
                catch (Exception e)
                {
                    if (Interlocked.Increment(ref errors) <= 3) Console.WriteLine($"error pair {i}: {e.InnerException?.Message ?? e.Message}");
                }
            }
        });
        int n = aWins + bWins;
        double rate = n == 0 ? 0 : 100.0 * aWins / n, margin = n == 0 ? 0 : 196 * Math.Sqrt(rate / 100 * (1 - rate / 100) / n);
        Console.WriteLine($"League {a} vs {b}: {a} won {aWins}, {b} won {bWins}, draws {draws}, errors {errors} " +
            $"-> {a} {rate:0.0}% ±{margin:0.0} ({sw.Elapsed.TotalSeconds:0}s)");
        if (thinks.Count > 0)
        {
            thinks.Sort();
            Console.WriteLine($"Seer/Judge decisions {thinks.Count}: median {thinks[thinks.Count / 2]:0} ms, 95% {thinks[thinks.Count * 95 / 100]:0} ms, max {thinks[^1]:0} ms (all cores busy)");
        }
        return rate;
    }

    /// Every CPU deck's strength: win rate against random other CPU decks (Classic brain on both sides, both seats),
    /// next to the difficulty level the original games give it. Run: ... -- decks 120
    public static void Decks(int perDeck, Brain brain = Brain.Classic, string prefix = "")
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var all = db.DeckNames().ToList();
        // prefix: "remastered" = the hand-built decks, "a,b,c" = those decks, else decks whose key starts with it.
        var keys = prefix == "remastered" ? db.RemasteredDeckNames().ToList()
            : prefix.Contains(',') ? prefix.Split(',').ToList() : all.Where(k => k.StartsWith(prefix)).ToList();
        var cache = all.Union(keys).ToDictionary(k => k, k => db.Deck(k));
        var wins = new int[keys.Count]; var games = new int[keys.Count];
        Parallel.For(0, keys.Count * perDeck, Cores, job =>
        {
            int k = job / perDeck, i = job % perDeck;
            var rng = new Rng((ulong)(job * 7919 + 11));
            string other;
            do other = all[rng.Int(all.Count)]; while (other == keys[k]);
            int seat = i % 2;
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            setup.Main[seat].AddRange(cache[keys[k]].Main); setup.Extra[seat].AddRange(cache[keys[k]].Extra);
            setup.Main[1 - seat].AddRange(cache[other].Main); setup.Extra[1 - seat].AddRange(cache[other].Extra);
            try
            {
                var d = new Duel(setup);
                // The rated deck gets `brain`; with Seer the opponents get Classic+ (Seer on both sides is too slow).
                var foe = brain == Brain.Seer ? Brain.Plus : brain;
                var ais = new[] { new Ai(0, rng.Next(), seat == 0 ? brain : foe), new Ai(1, rng.Next(), seat == 1 ? brain : foe) };
                foreach (var ai in ais) { ai.TimeBudgetMs = 400; ai.Worlds = Worlds; }   // capped like the game, so stall duels finish
                int steps = 0;
                while (!d.Over && steps++ < 1500) d.Submit(ais[d.Pending!.Player].Decide(d));
                if (d.Winner < 0) return;
                Interlocked.Increment(ref games[k]);
                if (d.Winner == seat) Interlocked.Increment(ref wins[k]);
            }
            catch (Exception) { }
        });
        foreach (var k in Enumerable.Range(0, keys.Count).OrderByDescending(k => (double)wins[k] / Math.Max(1, games[k])))
            Console.WriteLine($"{keys[k],-22} {100.0 * wins[k] / Math.Max(1, games[k]),5:0.0}%  ({games[k]} duels)  level {OriginalLevel(keys[k])}");
    }

    /// The level the original opponent choice gives a deck (Progression), "-" for decks it never picks.
    static string OriginalLevel(string key)
    {
        var name = key[(key.IndexOf('/') + 1)..];
        if (key.StartsWith("yugi/")) return name switch { "cpujj" => "1", "cpuj" => "2", "cpuk" => "5", "cpukk" => "6", _ => "4" };
        if (key.StartsWith("kaiba/"))
            return name switch { "kaiba_j" => "1", "kaiba_jj" => "2", "kaiba_k" or "yk_k" => "5", "kaiba_kk" or "yk_kk" => "6", "kaiba_kkk" or "yk_kkk" => "7", "deck_k" => "-", _ => "4" };
        if (name.StartsWith("cpu_"))
        {
            int n = int.Parse(name[4..]);
            // the decoded original table (Progression now uses a re-ordered one)
            var lv = new[] { new[] { 0, 1, 2, 3, 4 }, new[] { 3, 4, 10, 11, 12 }, new[] { 10, 11, 12, 13, 14 }, new[] { 13, 14, 15, 20, 21 },
                new[] { 20, 21, 22, 23, 24 }, new[] { 23, 24, 25, 26, 27 }, new[] { 25, 26, 27, 28, 29 } };
            return string.Join("/", Enumerable.Range(1, 7).Where(l => lv[l - 1].Contains(n)));
        }
        return "-";
    }

    /// CPU side-decking on vs off: the same best-of-3 matches (Classic+ both sides), CPU deck from those with a side
    /// list. Reports the CPU's win rate in duels 2-3 and in matches. Run: ... -- sidetest 600
    public static void SideTest(int matches)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var all = db.DeckNames().ToList();
        var sided = all.Concat(db.RemasteredDeckNames()).Where(k => db.DeckSide(k).Count > 0).ToList();
        var cache = all.Union(sided).ToDictionary(k => k, k => (deck: db.Deck(k), side: db.DeckSide(k)));
        var later = new int[2]; var laterN = new int[2]; var won = new int[2]; int swaps = 0;
        Parallel.For(0, matches, Cores, i =>
        {
            var rng = new Rng((ulong)(55000 + i));
            string cpuKey = sided[rng.Int(sided.Count)], youKey = all[rng.Int(all.Count)];
            ulong seed = rng.Next();
            for (int on = 0; on < 2; on++)
            {
                var r = new Rng(seed);
                var cpu = new Deck("cpu", cache[cpuKey].deck.Main, cache[cpuKey].deck.Extra);
                cpu.Side.AddRange(cache[cpuKey].side);
                var seen = new CpuSide.Seen();
                int cw = 0, yw = 0, first = r.Int(2);
                for (int g = 0; g < 3 && cw < 2 && yw < 2; g++)
                {
                    var setup = new DuelSetup { Seed = r.Next(), FirstPlayer = first };
                    setup.Main[0].AddRange(cache[youKey].deck.Main); setup.Extra[0].AddRange(cache[youKey].deck.Extra);
                    setup.Main[1].AddRange(cpu.Main); setup.Extra[1].AddRange(cpu.Extra);
                    int winner = -1;
                    try
                    {
                        var d = new Duel(setup);
                        var ais = new[] { new Ai(0, r.Next(), Brain.Plus), new Ai(1, r.Next(), Brain.Plus) };
                        int steps = 0;
                        while (!d.Over && steps++ < 4000) d.Submit(ais[d.Pending!.Player].Decide(d));
                        winner = d.Winner;
                        CpuSide.Observe(seen, d, 0);
                    }
                    catch (Exception) { }
                    if (g > 0 && winner >= 0) { Interlocked.Increment(ref laterN[on]); if (winner == 1) Interlocked.Increment(ref later[on]); }
                    if (winner == 1) cw++; else if (winner == 0) yw++;
                    if (winner >= 0) first = 1 - winner;   // loser goes first
                    if (on == 1) Interlocked.Add(ref swaps, CpuSide.Swap(cpu, seen).Count);
                }
                if (cw >= 2) Interlocked.Increment(ref won[on]);
            }
        });
        for (int on = 0; on < 2; on++)
            Console.WriteLine($"CPU siding {(on == 1 ? "on " : "off")}: duels 2-3 won {100.0 * later[on] / Math.Max(1, laterN[on]):0.0}% of {laterN[on]}, matches won {100.0 * won[on] / matches:0.0}%");
        Console.WriteLine($"swaps made: {swaps}");
    }

    /// How hard each of Joey's ladder decks is for a new player: CPU win rate against the two starter decks
    /// (you = Classic+, a stand-in for a human; Joey = the original brain; 2004 list applied). Run: ... -- ladder 300
    public static void Ladder(int perDeck)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var keys = db.DeckNames().Where(k => k.StartsWith("joey/cpu_")).ToList();
        var starters = DeckRules.Starters.Select(s => db.Deck(s.Key)).ToList();
        var wins = new int[keys.Count]; var games = new int[keys.Count];
        Parallel.For(0, keys.Count * perDeck, Cores, job =>
        {
            int k = job / perDeck, i = job % perDeck;
            var rng = new Rng((ulong)(job * 104729 + 3));
            var you = starters[i % 2];
            var (m, x) = db.Deck(keys[k]);
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = (i / 2) % 2 };
            setup.Main[0].AddRange(you.Main); setup.Extra[0].AddRange(you.Extra);
            setup.Main[1].AddRange(DeckRules.ForCpu(m, "joey")); setup.Extra[1].AddRange(x);
            try
            {
                var d = new Duel(setup);
                var ais = new[] { new Ai(0, rng.Next(), Brain.Plus), new Ai(1, rng.Next()) };
                int steps = 0;
                while (!d.Over && steps++ < 4000) d.Submit(ais[d.Pending!.Player].Decide(d));
                if (d.Winner < 0) return;
                Interlocked.Increment(ref games[k]);
                if (d.Winner == 1) Interlocked.Increment(ref wins[k]);
            }
            catch (Exception) { }
        });
        foreach (var k in Enumerable.Range(0, keys.Count).OrderBy(k => (double)wins[k] / Math.Max(1, games[k])))
            Console.WriteLine($"{keys[k],-16} beats a starter deck {100.0 * wins[k] / Math.Max(1, games[k]),5:0.0}%  ({games[k]})  original level {OriginalLevel(keys[k])}");
    }

    /// Rival deck ladder (remastered_decks.json, rival/x_lvN): each deck's win rate against the three starter decks,
    /// the same CPU on both sides (spec as in `levels`, default Classic+) so only the decks differ. Each rival's column
    /// should climb with the level. Run: ... -- rivals 200 [spec]
    /// Probe (2026-11-20 playtest: the rival MSTs its own card): CPU-vs-CPU duels on rival decks holding a
    /// Spell/Trap destroyer; prints every destroy of the user's own side by such a card, with the board.
    public static void SelfHits(int n, string spec)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var keys = db.RemasteredDeckNames().Where(k => db.Deck(k).Main.Any(i => db.Get(i).Name is "Mystical Space Typhoon" or "Spellbinding Circle")).ToList();
        Console.WriteLine($"{keys.Count} decks with MST");
        int uses = 0, self = 0, twice = 0;
        Parallel.For(0, n, Cores, job =>
        {
            var rng = new Rng((ulong)(job * 7919 + 3));
            var (m0, x0) = db.Deck(keys[job % keys.Count]); var (m1, x1) = db.Deck(keys[(job * 7 + 3) % keys.Count]);
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = job % 2 };
            setup.Main[0].AddRange(m0); setup.Extra[0].AddRange(x0); setup.Main[1].AddRange(m1); setup.Extra[1].AddRange(x1);
            var d = new Duel(setup);
            var log = new List<string>();
            d.OnEvent += e =>
            {
                if (e.Kind == EvKind.Activated && e.Link!.Card.Name == "Mystical Space Typhoon") Interlocked.Increment(ref uses);
                // LeftField comes before the circle's own reaction (OnEvent runs first), so the circle is still there.
                if (e.Kind == EvKind.LeftField && e.Card is { } lm && d.Resolving is { } kl && kl.Card is { } kb && kb.Name != "Spellbinding Circle" && kb.Controller != lm.Controller
                    && d.FieldCards.FirstOrDefault(f => f.Name == "Spellbinding Circle" && f.FaceUp && f.Controller == kb.Controller && f.Var("target") == lm.Uid + 1) is { } circ)
                {
                    Interlocked.Increment(ref twice);
                    lock (Console.Out) Console.WriteLine($"  TWICE {keys[job % keys.Count]} t{d.Turn} P{kb.Controller} {kb.Name} removed {lm.Name} already bound by its circle  last: {string.Join(" | ", log.TakeLast(4))}");
                }
                if (e.Kind == EvKind.Destroyed && e.Other is { } by && by.Name == "Mystical Space Typhoon" && e.Card!.Controller == by.Controller)
                {
                    Interlocked.Increment(ref self);
                    var opp = d.P(1 - by.Controller);
                    lock (Console.Out) Console.WriteLine($"  SELF {keys[job % keys.Count]} t{d.Turn} {d.Phase} tp={d.TurnPlayer} P{by.Controller} hit own {e.Card.Name} (faceup={e.Card.FaceUp}); chain=[{string.Join(", ", d.Chain.Select(l => $"P{l.Player}:{l.Card.Name}"))}] opp S/T=[{string.Join(", ", opp.SpellsOnField.Select(c => c.Name))}]  last: {string.Join(" | ", log.TakeLast(3))}");
                }
            };
            var ais = new[] { Make(spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };
            try { for (int steps = 0; !d.Over && steps < 4000; steps++) { var p = d.Pending!; var c = ais[p.Player].Decide(d); if (p.Kind is Ask.Main or Ask.Respond or Ask.Pick && c.Picks.Length > 0 && c.Picks[0] < p.Options.Count) { log.Add($"P{p.Player} {p.Kind} '{p.Text}' -> {p.Options[c.Picks[0]]}"); if (log.Count > 8) log.RemoveAt(0); } d.Submit(c); } }
            catch (Exception) { }
        });
        Console.WriteLine($"MST activations {uses}, own-side hits {self}; circle-held monsters also destroyed by its owner {twice}");
    }

    /// Which side each CPU card's target picks land on (user 2026-11-21: boosts on the player's monster). One line per
    /// card name: picks of the opponent's cards / of its own, and the card text, for a by-hand read.
    public static void TargetSides(int n, string spec)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var keys = db.RemasteredDeckNames().ToList();
        var tally = new System.Collections.Concurrent.ConcurrentDictionary<string, int[]>();
        Parallel.For(0, n, Cores, job =>
        {
            var rng = new Rng((ulong)(job * 7919 + 5));
            var (m0, x0) = db.Deck(keys[job % keys.Count]); var (m1, x1) = db.Deck(keys[(job * 7 + 3) % keys.Count]);
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = job % 2 };
            setup.Main[0].AddRange(m0); setup.Extra[0].AddRange(x0); setup.Main[1].AddRange(m1); setup.Extra[1].AddRange(x1);
            var d = new Duel(setup);
            var ais = new[] { Make(spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };
            try
            {
                for (int steps = 0; !d.Over && steps < 4000; steps++)
                {
                    var p = d.Pending!; var c = ais[p.Player].Decide(d);
                    if (p.Kind == Ask.Pick && p.Source is { } src && src.Controller == p.Player)
                        foreach (int i in c.Picks)
                            if (i >= 0 && i < p.Options.Count && p.Options[i].Card is { OnField: true, Data.IsMonster: true } t)
                            {
                                var row = tally.GetOrAdd($"{src.Name}\t{p.Text}", _ => new int[2]);
                                Interlocked.Increment(ref row[t.Controller == p.Player ? 1 : 0]);
                            }
                    d.Submit(c);
                }
            }
            catch (Exception) { }
        });
        foreach (var (k, v) in tally.OrderBy(k => k.Key))
        {
            var name = k.Split('\t')[0];
            var desc = db.Named(name).Desc.Replace('\n', ' ');
            Console.WriteLine($"{v[0],5} opp {v[1],5} own | {k} | {desc[..Math.Min(160, desc.Length)]}");
        }
    }

    public static void Rivals(int perDeck, string spec = "Plus")
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var keys = db.RemasteredDeckNames().Where(k => Environment.GetEnvironmentVariable("RIVALS") is not { } f || f.Split(',').Any(k.Contains)).ToList();   // RIVALS=mai/,rex/x_b
        var use = Environment.GetEnvironmentVariable("RIVALS_USE") == "1" ? new Dictionary<string, int>() : null;   // what the rival's deck actually did
        var starters = DeckRules.Starters.Select(s => db.Deck(s.Key)).ToList();
        var wins = new int[keys.Count]; var games = new int[keys.Count];
        // a duel that never ends would freeze the real game: name it while it runs (RIVALS_JOB=<number> replays only that one)
        int only = int.TryParse(Environment.GetEnvironmentVariable("RIVALS_JOB"), out int oj) ? oj : -1;
        var live = new System.Collections.Concurrent.ConcurrentDictionary<int, (DateTime Since, Duel D, int Step)>();
        using var dog = new Timer(_ => { foreach (var (j, x) in live) if ((DateTime.Now - x.Since).TotalSeconds > 30) Console.WriteLine($"  STUCK job {j}: {keys[j / perDeck]} duel {j % perDeck}, one decision takes {(DateTime.Now - x.Since).TotalSeconds:0} s: turn {x.D.Turn}, step {x.Step}, player {x.D.Pending?.Player} {x.D.Pending?.Kind}"); }, null, 15000, 15000);
        // RIVALS_CARDS=<file>: per deck and card, the duels in which the rival held it, could play it, and played it: a card
        // that is often playable and hardly ever played is one the CPU doesn't know how to use (2026-12-23)
        var cardsOut = Environment.GetEnvironmentVariable("RIVALS_CARDS");
        var plays = new Dictionary<(int, string), int[]>(); int crashes = 0;
        Parallel.For(0, keys.Count * perDeck, Cores, job =>
        {
            if (only >= 0 && job != only) return;
            int k = job / perDeck, i = job % perDeck;
            var rng = new Rng((ulong)(job * 104729 + 11));
            var you = starters[i % starters.Count];
            var (m, x) = db.Deck(keys[k]);
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = (i / 3) % 2 };
            setup.Main[0].AddRange(you.Main); setup.Extra[0].AddRange(you.Extra);
            setup.Main[1].AddRange(m); setup.Extra[1].AddRange(x);
            try
            {
                var d = new Duel(setup);
                if (only >= 0) { int n = 0; d.OnEvent += e => { if (n++ < 100000) File.AppendAllText("job.txt", $"{d.Turn} {e.Kind} {e.Card?.Name} {e.Arg} {e.Link?.Card.Name}\n"); }; }
                HashSet<string> held = new(), able = new(), played = new();
                if (cardsOut != null)
                    d.OnEvent += e =>
                    {
                        var c = e.Kind switch { EvKind.Summoned or EvKind.Set or EvKind.Flipped => e.Card, EvKind.Activated when e.Link?.Player == 1 => e.Link.Card, _ => null };
                        if (c?.Owner == 1) played.Add(c.Data.Name);
                    };
                if (use != null)
                    d.OnEvent += e =>
                    {
                        string? key = e.Kind switch { EvKind.Summoned when e.Card!.Owner == 1 => $"summon {(SummonKind)e.Arg} {e.Card.Name}", EvKind.Activated when e.Link!.Player == 1 => "use " + e.Link.Card.Name, _ => null };
                        if (key != null) lock (use) use[key] = use.GetValueOrDefault(key) + 1;
                    };
                var ais = new[] { Make(Environment.GetEnvironmentVariable("RIVALS_VS") ?? spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };   // RIVALS_VS: who plays the starter decks
                int steps = 0;
                for (; !d.Over && steps < 4000; steps++)
                {
                    live[job] = (DateTime.Now, d, steps);
                    if (cardsOut != null && d.Pending is { Player: 1 } q)
                    {
                        if (q.Kind == Ask.Main) foreach (var c in d.P(1).Hand) held.Add(c.Data.Name);
                        if (q.Kind is Ask.Main or Ask.Battle or Ask.Respond) foreach (var o in q.Options) if (o is { Act: Act.Summon or Act.FlipSummon or Act.Activate or Act.Special, Card: { Owner: 1 } c }) able.Add(c.Data.Name);
                    }
                    d.Submit(ais[d.Pending!.Player].Decide(d));
                }
                if (cardsOut != null) lock (plays)
                    foreach (var n in held.Union(able).Union(played))
                    {
                        var v = plays.TryGetValue((k, n), out var had) ? had : plays[(k, n)] = new int[3];
                        if (held.Contains(n)) v[0]++; if (able.Contains(n)) v[1]++; if (played.Contains(n)) v[2]++;
                    }
                if (steps > 600) Console.WriteLine($"  long duel: {keys[k]} vs starter {i % starters.Count}, {steps} decisions, turn {d.Turn}, over={d.Over}");
                if (use != null) lock (use) { use["turns"] = use.GetValueOrDefault("turns") + d.Turn; use[$"won{d.Winner}"] = use.GetValueOrDefault($"won{d.Winner}") + 1; }
                if (d.Winner < 0) return;
                Interlocked.Increment(ref games[k]);
                if (d.Winner == 1) Interlocked.Increment(ref wins[k]);
            }
            catch (Exception ex) { if (Interlocked.Increment(ref crashes) <= 5) { var e = ex.InnerException ?? ex; Console.WriteLine($"  CRASH job {job} {keys[k]}: {e.GetType().Name} {e.Message} {string.Join(" ", (e.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim()))}"); } }
            finally { live.TryRemove(job, out var _gone); }
        });
        // 3.0: several decks per level (x_lvN, x_b_lvN, x_c_lvN). One row per rival, the decks of a level side by side.
        if (crashes > 0) Console.WriteLine($"  CRASHES: {crashes}");
        if (cardsOut != null) File.WriteAllLines(cardsOut, plays.OrderBy(v => v.Key).Select(v => $"{keys[v.Key.Item1]}\t{v.Key.Item2}\t{string.Join('\t', v.Value)}"));
        double Rate(string key) { int k = keys.IndexOf(key); return 100.0 * wins[k] / Math.Max(1, games[k]); }
        static int LevelOf(string key) => key[^1] - '0';
        if (use != null) foreach (var (k, v) in use.OrderByDescending(kv => kv.Value)) Console.WriteLine($"    {v,5} {k}");
        Console.WriteLine("% wins vs the starter decks, by level");
        foreach (var g in keys.Where(k => k.Contains("/x_") && k.Contains("lv")).GroupBy(k => k.Split('/')[0]))
        {
            var lv = g.GroupBy(LevelOf).OrderBy(x => x.Key).Select(x => (Level: x.Key, Decks: x.Order(StringComparer.Ordinal).ToList(), Mean: x.Average(Rate))).ToList();
            Console.WriteLine($"  {g.Key,-9}" + string.Join(" | ", lv.Select(x => $"{x.Level}: " + string.Join(" ", x.Decks.Select(k => $"{Rate(k):0}")))));
            // 2026-12-04: a level must not be clearly easier than the one below it (5 points ~ 2 sigma at 600 duels a deck);
            // and the decks of one level play about as strong as each other.
            for (int i = 0; i + 1 < lv.Count; i++)
                if (lv[i].Mean > lv[i + 1].Mean + 5) Console.WriteLine($"  OUT OF ORDER {g.Key}: lv{lv[i].Level} {lv[i].Mean:0.0}% > lv{lv[i + 1].Level} {lv[i + 1].Mean:0.0}%");
            foreach (var x in lv) foreach (var k in x.Decks) if (Math.Abs(Rate(k) - x.Mean) > 15) Console.WriteLine($"  UNEVEN {k}: {Rate(k):0.0}% in a level of {x.Mean:0.0}%");
        }
        foreach (var k in keys.Where(k => !(k.Contains("/x_") && k.Contains("lv")))) Console.WriteLine($"  {k}: {Rate(k):0.0}%");
        if (Environment.GetEnvironmentVariable("RIVALS_OUT") is { } outFile) File.WriteAllLines(outFile, keys.Select((k, i) => $"{k}\t{wins[i]}\t{games[i]}"));
    }

    static readonly ParallelOptions Cores = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };   // more threads than cores starve on the CPU's shared locks

    public static Value Train(int duels, string spec = "Plus", bool write = true, int seedBase = 77000)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        _ = Value.Trained;
        // The original CPU decks plus the remake's (rival ladders, Jaden, Exodia, tournament duelists: the expansion cards).
        var decks = db.DeckNames().Concat(db.RemasteredDeckNames()).ToList();
        var fit = new List<(double[] f, double y)>[duels];
        var sw = Stopwatch.StartNew();
        // Card payoffs carry over at half weight, so rare cards keep what earlier runs saw.
        var uses = new Value(new double[Value.Names.Length], Value.Trained.Uses.ToDictionary(kv => kv.Key, kv => new[] { kv.Value[0] / 2, kv.Value[1] / 2 }));
        Ai.Used = uses.Used;
        var dealt = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>();
        var hits0 = new Dictionary<string, int>(Scripts.Hits);
        var live = new System.Collections.Concurrent.ConcurrentDictionary<int, (Stopwatch t, Duel? d)>();
        using var dog = new System.Threading.Timer(_ =>
        {
            foreach (var (n, (t, dd)) in live)
                if (t.Elapsed.TotalSeconds > 600) Console.WriteLine($"  STUCK? duel {n} {t.Elapsed.TotalMinutes:0}min turn {dd?.Turn} pending {dd?.Pending?.Kind}");
        }, null, 300_000, 300_000);
        Parallel.For(0, duels, Cores, i =>
        {
            var rng = new Rng((ulong)(seedBase + i));
            var setup = i % 2 == 1 ? Bots.RandomSetup(rng, chaos: true) : new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            setup.Classic = true;
            if (i % 2 == 0)
                for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            fit[i] = new();
            try
            {
                foreach (var x in setup.Main.Concat(setup.Extra).SelectMany(l => l)) dealt[db.ByIdx[x].Name] = 0;
                if (Environment.GetEnvironmentVariable("DEAL_ONLY") != null) return;
                var d = new Duel(setup);
                var ais = new[] { Make(spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };
                var t0 = Stopwatch.StartNew(); int k = 0; live[i] = (t0, d);
                for (; k < 4000 && !d.Over; k++) d.Submit(ais[d.Pending!.Player].Decide(d));
                if (t0.Elapsed.TotalSeconds > 120) Console.WriteLine($"  slow duel {i}: {k} decisions, {t0.Elapsed.TotalSeconds:0}s, over={d.Over}");
                fit[i] = Value.Positions(d);
            }
            catch (Exception) { }
            finally { live.TryRemove(i, out _); }
        });
        int ran; lock (Scripts.Hits) ran = Scripts.Hits.Count(kv => kv.Value > hits0.GetValueOrDefault(kv.Key));
        var names = db.ByIdx.Values.Select(c => c.Name).Distinct().ToList();
        Console.WriteLine($"Coverage: {names.Count} distinct cards in the db, {names.Count(n => Scripts.IsWired(db.Named(n)))} with effect code, {dealt.Count} dealt in these duels, {ran} had their effect code run");
        var train = fit.Where((_, i) => i % 10 != 0).SelectMany(x => x).ToList();
        var test = fit.Where((_, i) => i % 10 == 0).SelectMany(x => x).ToList();
        Ai.Used = null;
        var v = new Value(new double[Value.Names.Length], uses.Uses).Fit(train, stay: 1, steps: 15);
        double Acc(Value m) => test.Count(t => (t.f.Select((f, k) => f * m.W[k]).Sum() > 0) == (t.y > 0.5)) * 100.0 / Math.Max(1, test.Count);
        Console.WriteLine($"Trained on {train.Count} positions ({sw.Elapsed.TotalSeconds:0}s). Held-out winner called: learned {Acc(v):0.0}%, shipped {Acc(Value.Trained):0.0}%");
        for (int k = 0; k < Value.Names.Length; k++) Console.WriteLine($"  {Value.Names[k],-9} {v.W[k],8:0.000}");
        Console.WriteLine($"Card payoffs recorded for {v.Uses.Count} Spells/Traps; most valuable to hold:");
        foreach (var (k, u) in v.Uses.Where(kv => kv.Value[1] >= 5).OrderByDescending(kv => kv.Value[0] / kv.Value[1]).Take(12))
            Console.WriteLine($"  {k,-28} avg {u[0] / u[1],6:0}  ({u[1]} uses)");
        if (!write) return v;
        var outFile = Environment.GetEnvironmentVariable("TRAIN_OUT") ?? Path.Combine("Engine", "ai_value.json");
        File.WriteAllText(outFile, v.ToJson());
        Console.WriteLine($"wrote {outFile} (Engine/ai_value.json: rebuild to ship it)");
        return v;
    }

    /// Overnight training: rounds of `Train` (fresh duels each round, played by the current best model) until `hours`
    /// pass. A round's model replaces the best only if it wins a judge-2-worlds head-to-head (150 pairs, >= 51%); accepted
    /// models go to Engine/ai_value.json. Every round is logged to Engine/train_log.txt. Run: ... -- trainloop 6
    public static void TrainLoop(double hours, int duels = 1200)
    {
        string log = Path.Combine("Engine", "train_log.txt");
        void Log(string s) { Console.WriteLine(s); File.AppendAllText(log, $"{DateTime.Now:yyyy-MM-dd HH:mm} {s}{Environment.NewLine}"); }
        var end = DateTime.Now.AddHours(hours);
        if (OperatingSystem.IsWindows()) SetThreadExecutionState(0x80000001);   // ES_CONTINUOUS | ES_SYSTEM_REQUIRED: no idle sleep while training
        Log($"training loop start: {hours} h, {duels} duels a round");
        for (int round = 1; DateTime.Now < end; round++)
        {
            var sw = Stopwatch.StartNew();
            var cand = Train(duels, "J1", write: false, seedBase: 1_000_000 * round);
            var best = Value.Trained;
            double rate = Run($"round {round}", "best", (seat, seed, isB) => { var ai = Make("J2", seat, seed); ai.Board = isB ? best : cand; return ai; }, 150, 500_000 + 1000 * round);
            bool keep = rate >= 51;
            if (keep) { Value.Trained = cand; File.WriteAllText(Path.Combine("Engine", "ai_value.json"), cand.ToJson()); }
            var top = cand.Uses.Where(kv => kv.Value[1] >= 5).OrderByDescending(kv => kv.Value[0] / kv.Value[1]).Take(5).Select(kv => kv.Key);
            Log($"round {round}: new model vs best {rate:0.0}% -> {(keep ? "KEPT" : "dropped")} ({sw.Elapsed.TotalMinutes:0} min); weights {string.Join(" ", cand.W.Select(w => w.ToString("0.000")))}; top holds: {string.Join(", ", top)}");
        }
        Log("training loop done");
    }

    /// The shipped board value (embedded ai_value.json) against another model file, same judging CPU on both sides.
    /// Run: ... -- valuevs other.json 300
    public static void ValueVs(string file, int pairs)
    {
        var other = Value.FromJson(File.ReadAllText(file));
        var shipped = Value.Trained;
        _ = Run("shipped", Path.GetFileName(file), (seat, seed, isB) => { var ai = Make("J2", seat, seed); ai.Board = isB ? other : shipped; return ai; }, pairs, 900_000);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    public static Ai MakeAi(string spec, int seat, ulong seed) => Make(spec, seat, seed);
    static Ai Make(string spec, int seat, ulong seed)
    {
        // "7L" = the CPU before 2026-11-15; "7R" = its rules only (new search), "7P" = its search only (no pruning)
        bool noCombo = spec.EndsWith("N");   // "7N" = no combo look-ahead (Seer.Deep)
        if (noCombo) spec = spec[..^1];
        char tag = spec[^1];
        bool legacy = tag is 'L' or 'R', noPrune = tag is 'L' or 'P';
        if (legacy || noPrune) spec = spec[..^1];
        bool twice = spec.EndsWith("+");    // "7+" = twice the worlds and the time (what more cores buy in the game)
        if (twice) spec = spec[..^1];
        bool old = spec.EndsWith("o");
        var s = old ? spec[..^1] : spec;
        // "J2" = Classic+ with the judge on 2 worlds (cheap: training and deck tests); a number = Ai.ForLevel.
        var ai = s.StartsWith("J") ? new Ai(seat, seed, Brain.Plus) { JudgeWorlds = int.Parse(s[1..]) }
            : int.TryParse(s, out int lv) ? Ai.ForLevel(seat, seed, lv) : new Ai(seat, seed, Enum.Parse<Brain>(s));
        if (old) ai.Board = null;
        ai.Legacy = legacy; ai.NoPrune = noPrune; ai.Combo = !noCombo && tag != 'L';
        if (twice) { ai.Worlds *= 2; ai.JudgeWorlds *= 2; ai.TimeBudgetMs *= 2; ai.JudgeBudgetMs *= 2; }
        return ai;
    }

    public static int Level = int.Parse(Environment.GetEnvironmentVariable("SEER_LEVEL") ?? "7");

    /// Real-game thinking time of the CPU at a level (one duel at a time, default time budget).
    public static void SeerBench()
    {
        var db = CardDb.Shared;
        var decks = db.DeckNames().ToList();
        var rng = new Rng(99);
        var rows = new List<(double ms, int opts, int log, Ask kind)>();
        using var alloc = Environment.GetEnvironmentVariable("AI_ALLOC") == "1" ? new AllocProfile() : null;
        for (int g = 0; g < 25; g++)
        {
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            var d = new Duel(setup);
            var ais = new[] { new Ai(0, 1), Ai.ForLevel(1, 2, Level) };
            ais[1].ProbeRoot = true;
            int steps = 0;
            while (!d.Over && steps++ < 4000)
            {
                var pr = d.Pending!;
                long t0 = Stopwatch.GetTimestamp();
                var cmd = ais[pr.Player].Decide(d);
                if (pr.Player == 1 && pr.Kind is Ask.Main or Ask.Battle or Ask.Respond && pr.Options.Count > 1)
                    rows.Add((Stopwatch.GetElapsedTime(t0).TotalMilliseconds, pr.Options.Count, d.Log.Count, pr.Kind));
                d.Submit(cmd);
            }
        }
        rows.Sort((a, b) => a.ms.CompareTo(b.ms));
        Console.WriteLine($"searched {rows.Count}: median {rows[rows.Count / 2].ms:0} ms, 90% {rows[rows.Count * 9 / 10].ms:0}, max {rows[^1].ms:0}");
        foreach (var r in rows.TakeLast(6)) Console.WriteLine($"  {r.ms:0} ms  {r.kind} {r.opts} options, log {r.log}");
        if (Ai.Probe is { } probe) ProbeReport(probe);
        alloc?.Report();
    }

    /// AI_PROBE=1 (PLAN_AI_SEER_PERF.md T0.1): where a decision's time and memory go, by duel length (log commands).
    /// Only the searched decisions (Main/Battle/Respond, 2+ options) - the rows seerbench times.
    public static void ProbeReport(AiProbe pr)
    {
        var all = pr.Rows.Where(r => r.Kind is Ask.Main or Ask.Battle or Ask.Respond && r.Options > 1).ToList();
        Console.WriteLine($"probe: {pr.Rows.Count} decisions, {all.Count} searched; peak working set {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB, peak heap {pr.Rows.Max(r => r.Heap) >> 20} MB");
        Console.WriteLine("  bucket       n   med ms  90% ms  max ms | replay  rollout  eval (ms/decision, mean) | replays worlds opts deepJobs deepPre judgeW | MB/dec  gc0/dec gc1/dec gc2 total");
        foreach (var (name, lo, hi) in new[] { ("log 0-99", 0, 100), ("log 100-299", 100, 300), ("log 300+", 300, int.MaxValue), ("all", 0, int.MaxValue) })
        {
            var b = all.Where(r => r.Log >= lo && r.Log < hi).ToList();
            if (b.Count == 0) continue;
            var ms = b.Select(r => r.Ms).Order().ToList();
            Console.WriteLine($"  {name,-11} {b.Count,4} {ms[ms.Count / 2],8:0} {ms[ms.Count * 9 / 10],7:0} {ms[^1],7:0} | {b.Average(r => r.ReplayMs),6:0} {b.Average(r => r.RolloutMs),8:0} {b.Average(r => r.EvalMs),5:0.0}"
                + $"                       | {b.Average(r => r.Replays),7:0.0} {b.Average(r => r.Worlds),6:0.0} {b.Average(r => r.Distinct),4:0.0} {b.Average(r => r.DeepJobs),8:0.0} {b.Average(r => r.DeepPrefixes),7:0.0} {b.Average(r => r.JudgeWorlds),6:0.0}"
                + $" | {b.Average(r => r.Bytes) / 1048576.0,6:0.0} {b.Average(r => r.Gc0),7:0.00} {b.Average(r => r.Gc1),7:0.00} {b.Sum(r => r.Gc2),5}");
        }
        if (Environment.GetEnvironmentVariable("AI_PROBE_CSV") is { } csv) { File.Delete(csv); pr.AppendCsv(csv); Console.WriteLine("  rows -> " + csv); }
    }

    /// Is the game's CPU passive? It plays `duels` duels against the Classic rules and every turn it could attack an
    /// empty field is counted, with how many of those it let go by (playtest 2026-11-09: "never goes to battle").
    /// Run: ... -- passive 40 [brain.json]   (a brain file = the weights from a save, to compare with the shipped ones)
    public static void Passive(int duels, string? brainFile)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var board = brainFile != null ? Value.FromJson(File.ReadAllText(brainFile)) : Value.Trained;
        var decks = db.DeckNames().Concat(Environment.GetEnvironmentVariable("PASSIVE_ALL") == "1" ? db.RemasteredDeckNames() : Array.Empty<string>()).ToList();
        int setThenUsed = 0, wasteTributes = 0, tributeSummons = 0;   // user 2026-11-29: a Spell Set then activated the same turn; a Tribute as good as the new monster
        int open = 0, missed = 0, tributeSets = 0, wins = 0, turns = 0, unfinished = 0;
        // playtest 2026-11-12 habits: walls flipped to Attack, a winning attack not made, an attacker hidden in Defense,
        // a turn ended with a monster / Trap still playable
        int wallFlips = 0, beats = 0, beatsMissed = 0, hides = 0, idleMon = 0, idleTrap = 0, myTurns = 0;
        // PASSIVE_TRACE=1: one duel at a time, and each turn that let a free attack go is printed with what the CPU saw.
        bool trace = Environment.GetEnvironmentVariable("PASSIVE_TRACE") != null;
        var lines = new List<string>();
        if (trace) Ai.Overruled = l => lines.Add("      " + l);
        Parallel.For(0, duels, new ParallelOptions { MaxDegreeOfParallelism = trace ? 1 : Environment.ProcessorCount }, g =>
        {
            var rng = new Rng((ulong)(4200 + g));
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            var d = new Duel(setup);
            var cpu = Ai.ForLevel(1, rng.Next(), Level);
            cpu.Board = board; cpu.TimeBudgetMs = cpu.JudgeBudgetMs = int.MaxValue;
            var ais = new[] { new Ai(0, rng.Next()), cpu };
            int turn = -1; bool couldAttack = false, attacked = false, couldBeat = false;
            var setNow = new HashSet<Card>(); Card? summoning = null;
            void Close()
            {
                if (couldAttack) { Interlocked.Increment(ref open); if (!attacked) { Interlocked.Increment(ref missed); if (trace) { Console.WriteLine($"--- duel {g} turn {turn}: free attack not taken"); foreach (var l in lines) Console.WriteLine(l); } } }
                if (couldBeat) { Interlocked.Increment(ref beats); if (!attacked) { Interlocked.Increment(ref beatsMissed); if (trace) { Console.WriteLine($"--- duel {g} turn {turn}: winning attack not made"); foreach (var l in lines) Console.WriteLine(l); } } }
                couldAttack = attacked = couldBeat = false; lines.Clear();
            }
            int steps = 0;
            while (!d.Over && steps++ < 4000)
            {
                var pr = d.Pending!;
                if (d.Turn != turn) { Close(); turn = d.Turn; setNow.Clear(); }
                var cmd = ais[pr.Player].Decide(d);
                if (pr.Player == 1 && d.TurnPlayer == 1 && cmd.Picks.Length > 0)
                {
                    var o = pr.Options[cmd.Picks[0]];
                    if (trace) lines.Add($"  [{d.Phase}] {pr.Kind} LP {d.P(1).Lp}/{d.P(0).Lp} mine [{string.Join(", ", d.P(1).MonstersOnField.Select(m => $"{m.Name} {d.Atk(m)}/{d.Def(m)}{(m.Defense ? " DEF" : "")}{(m.FaceUp ? "" : " down")}"))}] sets {d.P(1).SpellsOnField.Count()} | theirs: sets {d.P(0).SpellsOnField.Count()} hand {d.P(0).Hand.Count} -> {o}   of [{string.Join(" | ", pr.Options)}]");
                    if (pr.Kind == Ask.Main && d.Phase == Phase.Main1 && pr.Options.Any(x => x.Act == Act.ToBattle) && !d.P(0).MonstersOnField.Any()
                        && d.P(1).MonstersOnField.Any(m => !m.Defense && d.CanAttack(m) && d.Atk(m) > 0)) couldAttack = true;
                    if (o.Act == Act.Attack) attacked = true;
                    bool Beats(Card m) => d.P(0).MonstersOnField.Any(t => t.FaceUp && d.Atk(m) > (t.Defense ? d.Def(t) : d.Atk(t)));
                    if (pr.Kind == Ask.Main && d.Phase == Phase.Main1 && pr.Options.Any(x => x.Act == Act.ToBattle)
                        && d.P(1).MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.CanAttack(m) && Beats(m))) couldBeat = true;
                    if (pr.Kind == Ask.Main && o.Act == Act.ChangePos && o.Card is { FaceUp: true } pc)
                    {
                        if (pc.Defense && d.Def(pc) > d.Atk(pc) && d.Atk(pc) < 1500 && !Beats(pc) && d.P(0).MonstersOnField.Any()) { Interlocked.Increment(ref wallFlips); if (trace) Console.WriteLine($"--- duel {g} turn {turn}: wall flipped to Attack: {pc.Name} {d.Atk(pc)}/{d.Def(pc)}"); }
                        if (!pc.Defense && d.Phase == Phase.Main1 && d.CanAttack(pc) && Beats(pc)) { Interlocked.Increment(ref hides); if (trace) Console.WriteLine($"--- duel {g} turn {turn}: attacker hidden in Defense: {pc.Name} {d.Atk(pc)}"); }
                    }
                    if (pr.Kind == Ask.Main && o.Act == Act.EndTurn)
                    {
                        Interlocked.Increment(ref myTurns);
                        var me1 = d.P(1);
                        if (pr.Options.Any(x => x.Act is Act.Summon or Act.Set && x.Card!.Data.Level <= 4 && !Duel.Exodia.Contains(x.Card.Name))) { Interlocked.Increment(ref idleMon); if (trace) { Console.WriteLine($"--- duel {g} turn {turn}: ended with a monster to play"); foreach (var l in lines) Console.WriteLine(l); } }
                        if (pr.Options.Any(x => x.Act == Act.SetSpell && x.Card!.Data.IsTrap)) Interlocked.Increment(ref idleTrap);
                    }
                    if (pr.Kind == Ask.Main && o.Act == Act.Set && o.Card!.Data.Level >= 5) Interlocked.Increment(ref tributeSets);
                    if (pr.Kind == Ask.Main && o is { Act: Act.SetSpell, Card: { } sc } && sc.Data.IsSpell && !sc.Data.Is("Quick-Play")) setNow.Add(sc);
                    if (pr.Kind == Ask.Main && o is { Act: Act.Activate, Card: { } ac } && setNow.Contains(ac)) { Interlocked.Increment(ref setThenUsed); if (trace) Console.WriteLine($"--- duel {g} turn {turn}: Set then activated {ac.Name}"); }
                    if (pr.Kind == Ask.Main && o.Act is Act.Summon or Act.Set) summoning = o.Card;
                    if (pr.Kind == Ask.Pick && pr.Text.StartsWith("Tribute") && summoning is { } big && pr.Text.Contains(big.Name))
                    {
                        Interlocked.Increment(ref tributeSummons);
                        int st = Math.Max(big.Data.Atk, big.Data.Def);
                        var waste = cmd.Picks.Select(i => pr.Options[i].Card!).Where(t => t.Controller == 1 && !t.IsToken && t.Name is not ("Sangan" or "Witch of the Black Forest")
                            && (d.Level(t) >= big.Data.Level || (t.FaceUp ? Math.Max(d.Atk(t), d.Def(t)) : Math.Max(t.Data.Atk, t.Data.Def)) >= st)).ToList();
                        if (waste.Count > 0) { Interlocked.Increment(ref wasteTributes); if (trace || Environment.GetEnvironmentVariable("PASSIVE_WASTE") == "1") Console.WriteLine($"--- duel {g} turn {turn}: Tributed {string.Join(", ", waste.Select(w => $"{w.Name} {d.Atk(w)}{(d.Forbidden(Q.Attack, w) || w.Var("noattack") >= d.Turn ? " [locked]" : "")}{(d.FieldCards.Any(f => f.FaceUp && f.Var("target") == w.Uid + 1) ? " [targeted]" : "")}{(d.Negated(w) ? " [negated]" : "")}"))} for {big.Name} {big.Data.Atk}"); }
                    }
                }
                d.Submit(cmd);
            }
            Close();
            Interlocked.Add(ref turns, d.Turn);
            if (!d.Over) Interlocked.Increment(ref unfinished); else if (d.Winner == 1) Interlocked.Increment(ref wins);
        });
        Console.WriteLine($"passive ({(brainFile == null ? "shipped" : Path.GetFileName(brainFile))}): {duels} duels, CPU won {wins}, unfinished {unfinished}, {turns / (double)duels:0.0} turns a duel; " +
            $"free attacks on an empty field {open}, not taken {missed}; tribute Sets {tributeSets}");
        Console.WriteLine($"habits: CPU turns {myTurns}; walls flipped to Attack {wallFlips}; turns with a winning attack {beats}, none made {beatsMissed}; attackers hidden in Defense {hides}; " +
            $"turns ended with a monster to play {idleMon}, with a Trap to set {idleTrap}");
        Console.WriteLine($"habits 2: Spells Set then activated the same turn {setThenUsed}; Tribute picks {tributeSummons}, spending a monster as good as the new one {wasteTributes}");
    }

    /// The game's CPU's battle and upkeep habits (user 2026-12-19): attacks that can do nothing (a Defense monster battle
    /// can't destroy: Marshmallon), attacks into a stronger face-up monster, and "Pay X to keep Y?" answers with the LP
    /// they were paid at. Remake rival decks against the Classic+ rules. Run: ... -- battlehabits 40
    /// [first seed] [their deck: key part or a card in it] [the CPU's deck, same]. Stops after HABIT_SECS (default 50).
    public static void BattleHabits(int duels, int first = 0, string foe = "", string mine = "")
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed")); new Ai(0, 0);
        var all = db.RemasteredDeckNames().Where(k => !k.StartsWith("tour/")).ToList();
        List<string> With(string t) => t == "" ? all : all.Where(k => k.Contains(t) || db.Deck(k).Main.Any(i => db.Get(i).Name.Contains(t))).ToList();
        var (theirs, ours) = (With(foe), With(mine));
        var clock = System.Diagnostics.Stopwatch.StartNew(); int secs = int.Parse(Environment.GetEnvironmentVariable("HABIT_SECS") ?? "50"), done = 0;
        int attacks = 0, futile = 0, losing = 0, paid = 0, refused = 0, wins = 0, lowPaid = 0; var lines = new List<string>();
        Parallel.For(0, duels, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, g =>
        {
            if (clock.Elapsed.TotalSeconds > secs) return;
            var rng = new Rng((ulong)(9100 + first + g));
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            string k0 = theirs[rng.Int(theirs.Count)], k1 = ours[rng.Int(ours.Count)];
            foreach (var (pl, k) in new[] { (0, k0), (1, k1) }) { var (mn, x) = db.Deck(k); setup.Main[pl].AddRange(mn); setup.Extra[pl].AddRange(x); }
            var d = new Duel(setup); var cpu = Ai.ForLevel(1, rng.Next(), Level); var ais = new[] { new Ai(0, rng.Next(), Brain.Plus), cpu };
            string why = ""; cpu.TurnBudgetMs = int.MaxValue; (string at, Card t, int lp, int uid)? wall = null;
            for (int steps = 0; !d.Over && steps < 3000 && clock.Elapsed.TotalSeconds < secs + 5; steps++)
            {
                var pr = d.Pending!; var cmd = ais[pr.Player].Decide(d);
                if (pr.Player == 1 && cmd.Picks.Length > 0 && pr.Options[cmd.Picks[0]] is var o)
                {
                    string at = $"duel {first + g} ({k1} v {k0}) t{d.Turn} LP {d.P(1).Lp}/{d.P(0).Lp}";
                    if (o is { Act: Act.Attack, Card: { } a })
                    {
                        Interlocked.Increment(ref attacks);
                        if (o.Target is { FaceUp: true } t)
                        {
                            int guard = t.Defense ? d.Def(t) : d.Atk(t), atk = d.Atk(a);
                            string board = $"{a.Name} {atk} -> {t.Name} {guard}{(t.Defense ? " DEF" : "")}; mine [{string.Join(", ", d.P(1).MonstersOnField.Select(m => $"{m.Name} {d.Atk(m)}"))}] theirs [{string.Join(", ", d.P(0).MonstersOnField.Select(m => $"{m.Name} {(m.Defense ? d.Def(m) + "d" : d.Atk(m))}"))}]";
                            if (atk < guard) { Interlocked.Increment(ref losing); why = "LOSING"; }
                            else if (t.Defense && d.BattleProof(a, t)) wall = ($"{at}: {board}", t, d.P(0).Lp, t.Uid);   // judged by what comes of it (Drillroid removes it)
                            if (why != "") lock (lines) lines.Add($"{why} {at}: {board} | options {string.Join(" / ", pr.Options.Take(8))}"); why = "";
                        }
                    }
                    else if (pr.Kind == Ask.YesNo && pr.Text.Contains(" to keep "))
                    {
                        bool yes = cmd.Picks[0] == 0; Interlocked.Increment(ref yes ? ref paid : ref refused);
                        if (yes && d.P(1).Lp <= 2000) Interlocked.Increment(ref lowPaid);
                        lock (lines) lines.Add($"UPKEEP {(yes ? "paid" : "refused")} {at}: {pr.Text} mine [{string.Join(", ", d.P(1).MonstersOnField.Select(m => $"{m.Name} {d.Atk(m)}"))}] theirs [{string.Join(", ", d.P(0).MonstersOnField.Select(m => $"{m.Name} {d.Atk(m)}"))}]");
                    }
                }
                d.Submit(cmd);
                if (wall is { } w && (d.Over || d.Pending!.Kind is Ask.Battle or Ask.Main))
                {
                    if (w.t.Loc == Loc.Monster && d.P(0).Lp >= w.lp) { Interlocked.Increment(ref futile); lock (lines) lines.Add("FUTILE " + w.at); }
                    wall = null;
                }
            }
            if (d.Over) Interlocked.Increment(ref done); if (d.Over && d.Winner == 1) Interlocked.Increment(ref wins);
        });
        foreach (var l in lines.Order()) Console.WriteLine(l.Length > 420 ? l[..420] : l);
        Console.WriteLine($"battlehabits: {done} duels finished, CPU won {wins}; attacks {attacks}, futile {futile}, into a stronger monster {losing}; upkeep paid {paid} (at 2000 LP or less {lowPaid}), refused {refused}");
    }

    /// The battle / upkeep rules of 2026-12-19 against the ones before (Ai.OldBattle): every pairing of rival decks is
    /// played twice with the seats' brains swapped. Run: ... -- battleab 400 [seer] [deck part or card]   (HABIT_SECS as above)
    public static void BattleAb(int pairs, bool seer, string with = "")
    {
        var db = CardDb.Shared; Scripts.Get(db.Named("Pot of Greed")); new Ai(0, 0);
        var all = db.RemasteredDeckNames().Where(k => !k.StartsWith("tour/")).ToList();
        var some = with == "" ? all : all.Where(k => k.Contains(with) || db.Deck(k).Main.Any(i => db.Get(i).Name.Contains(with))).ToList();
        var clock = System.Diagnostics.Stopwatch.StartNew(); int secs = int.Parse(Environment.GetEnvironmentVariable("HABIT_SECS") ?? "50");
        int win = 0, loss = 0, open = 0, turns = 0;
        Parallel.For(0, pairs, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, g =>
        {
            if (clock.Elapsed.TotalSeconds > secs) return;
            var res = new int[2]; int tn = 0;
            for (int swap = 0; swap < 2; swap++)
            {
                var rng = new Rng((ulong)(31000 + g));
                var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
                for (int pl = 0; pl < 2; pl++) { var (mn, x) = db.Deck(some[rng.Int(some.Count)]); setup.Main[pl].AddRange(mn); setup.Extra[pl].AddRange(x); }
                var d = new Duel(setup);
                var ais = new[] { 0, 1 }.Select(pl => { var a = seer ? Ai.ForLevel(pl, rng.Next(), 7) : new Ai(pl, rng.Next(), Brain.Plus); a.OldBattle = pl != swap; return a; }).ToArray();
                for (int steps = 0; !d.Over && steps < 4000 && clock.Elapsed.TotalSeconds < secs + 20; steps++) d.Submit(ais[d.Pending!.Player].Decide(d));
                res[swap] = !d.Over || d.Winner < 0 ? 0 : d.Winner == swap ? 1 : -1; tn += d.Turn;
            }
            foreach (int r in res) Interlocked.Increment(ref r > 0 ? ref win : ref r < 0 ? ref loss : ref open);
            Interlocked.Add(ref turns, tn);
        });
        int n = win + loss; double p = n == 0 ? 0 : win / (double)n;
        Console.WriteLine($"battleab ({(seer ? "game CPU" : "rules")}{(with == "" ? "" : ", decks with " + with)}): new won {win}, old won {loss}, unfinished/draw {open}: {p:P1} +-{(n == 0 ? 0 : 1.96 * Math.Sqrt(p * (1 - p) / n)):P1}, {turns / Math.Max(1.0, n + open):0.0} turns");
    }

    /// Which cards the rule brain (the look-ahead's rollout policy) sits on: at every turn it ends, each card it could
    /// still have activated or set, by name; and every response window it passed with a card it could have chained.
    /// Remastered decks (rivals, tournament duelists) both sides. Run: ... -- idle 400 [spec]
    public static void Idle(int duels, string spec = "Plus")
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var decks = db.RemasteredDeckNames().ToList();
        var ended = new Dictionary<string, int>(); var passed = new Dictionary<string, int>(); var used = new Dictionary<string, int>();
        void Add(Dictionary<string, int> m, string k) { lock (m) m[k] = m.GetValueOrDefault(k) + 1; }
        Parallel.For(0, duels, Cores, g =>
        {
            var rng = new Rng((ulong)(8800 + g));
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            try
            {
                var d = new Duel(setup);
                var ais = new[] { Make(spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };
                for (int k = 0; k < 4000 && !d.Over; k++)
                {
                    var pr = d.Pending!;
                    var cmd = ais[pr.Player].Decide(d);
                    var o = pr.Options[cmd.Picks[0]];
                    if (pr.Kind == Ask.Main && o.Act == Act.EndTurn)
                        foreach (var x in pr.Options.Where(x => x.Act is Act.Activate or Act.SetSpell && x.Card != null).DistinctBy(x => x.Card!.Uid))
                            Add(ended, $"{x.Act} {x.Card!.Name}");
                    if (pr.Kind == Ask.Respond)
                    {
                        if (o.Act == Act.Pass) foreach (var x in pr.Options.Where(x => x.Act == Act.Activate)) Add(passed, $"{x.Card!.Name} @{d.Window?.Kind}");
                        else Add(used, $"{o.Card?.Name} @{d.Window?.Kind}");
                    }
                    d.Submit(cmd);
                }
            }
            catch (Exception) { }
        });
        void Show(string t, Dictionary<string, int> m) { Console.WriteLine(t); foreach (var (k, v) in m.Where(kv => Environment.GetEnvironmentVariable("IDLE_GREP") is not { } g || kv.Key.Contains(g)).OrderByDescending(kv => kv.Value).Take(40)) Console.WriteLine($"  {v,6} {k}"); }
        Show("Turn ended with this still playable:", ended);
        Show("Response window passed with:", passed);
        Show("Chained:", used);
    }

    /// Per-card audit (2026-11-16: ~500 scripted cards never fired in training): random whole-pool decks, and for
    /// every card how often it was dealt, offered (an Activate option or a "use this effect?" question), taken, and
    /// how often its script ran. Writes a TSV (CARDS_OUT, default cards_audit.tsv). Run: ... -- cards 3000 [spec]
    public static void Cards(int duels, string spec = "Plus")
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var stat = new System.Collections.Concurrent.ConcurrentDictionary<string, int[]>();   // dealt, offered, taken
        void Add(string n, int k) { var a = stat.GetOrAdd(n, _ => new int[3]); Interlocked.Increment(ref a[k]); }
        var hits0 = new Dictionary<string, int>(Scripts.Hits);
        Parallel.For(0, duels, Cores, g =>
        {
            var rng = new Rng((ulong)(4400 + g));
            var setup = Bots.RandomSetup(rng, chaos: true);
            foreach (var x in setup.Main.Concat(setup.Extra).SelectMany(l => l)) Add(db.ByIdx[x].Name, 0);
            try
            {
                var d = new Duel(setup);
                var ais = new[] { Make(spec, 0, rng.Next()), Make(spec, 1, rng.Next()) };
                for (int k = 0; k < 4000 && !d.Over; k++)
                {
                    var pr = d.Pending!;
                    var cmd = ais[pr.Player].Decide(d);
                    if (pr.Kind is Ask.Main or Ask.Respond or Ask.Battle)
                    {
                        foreach (var n in pr.Options.Where(o => o.Act == Act.Activate && o.Card != null).Select(o => o.Card!.Name).Distinct()) Add(n, 1);
                        if (pr.Options[cmd.Picks[0]] is { Act: Act.Activate, Card: { } c }) Add(c.Name, 2);
                    }
                    else if (pr.Kind == Ask.YesNo && pr.Source != null)
                    {
                        Add(pr.Source.Name, 1);
                        if (pr.Options[cmd.Picks[0]].Text == "Yes") Add(pr.Source.Name, 2);
                    }
                    d.Submit(cmd);
                }
            }
            catch (Exception) { }
        });
        var path = Environment.GetEnvironmentVariable("CARDS_OUT") ?? "cards_audit.tsv";
        Dictionary<string, int> hits; lock (Scripts.Hits) hits = Scripts.Hits.ToDictionary(kv => kv.Key, kv => kv.Value - hits0.GetValueOrDefault(kv.Key));
        var byName = db.ByIdx.Values.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());   // tokens have no entry
        var rows = stat.Where(kv => byName.TryGetValue(kv.Key, out var cd) && Scripts.IsWired(cd))
            .Select(kv => (name: kv.Key, d: byName[kv.Key], a: kv.Value, ran: hits.GetValueOrDefault(kv.Key))).ToList();
        File.WriteAllLines(path, new[] { "name	kind	dealt	offered	taken	ran" }
            .Concat(rows.OrderBy(r => r.ran).ThenByDescending(r => r.a[0]).Select(r => $"{r.name}	{(r.d.IsMonster ? "Monster" : r.d.IsTrap ? "Trap" : "Spell")}	{r.a[0]}	{r.a[1]}	{r.a[2]}	{r.ran}")));
        int never = rows.Count(r => r.ran == 0);
        Console.WriteLine($"{rows.Count} scripted cards dealt; script never ran: {never} (offered but never taken: {rows.Count(r => r.ran == 0 && r.a[1] > 0 && r.a[2] == 0)}, never offered: {rows.Count(r => r.ran == 0 && r.a[1] == 0)}) -> {path}");
    }

    /// How long rebuilding a duel from its log takes (the cost of one look-ahead branch).
    public static void Bench()
    {
        var db = CardDb.Shared;
        var decks = db.DeckNames().ToList();
        var rng = new Rng(77);
        var times = new List<(int cmds, double ms)>();
        for (int i = 0; i < 20; i++)
        {
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = rng.Int(2) };
            for (int p = 0; p < 2; p++) { var (m, x) = db.Deck(decks[rng.Int(decks.Count)]); setup.Main[p].AddRange(m); setup.Extra[p].AddRange(x); }
            var d = new Duel(setup);
            var ais = new[] { new Ai(0, 1), new Ai(1, 2) };
            int steps = 0;
            while (!d.Over && steps++ < 4000) d.Submit(ais[d.Pending!.Player].Decide(d));
            d.Replay();
            var sw = Stopwatch.StartNew();
            for (int k = 0; k < 20; k++) d.Replay();
            times.Add((d.Log.Count, sw.Elapsed.TotalMilliseconds / 20));
        }
        Console.WriteLine($"Replay: avg {times.Average(t => t.cmds):0} commands, avg {times.Average(t => t.ms):0.00} ms, worst {times.Max(t => t.ms):0.00} ms");
    }
}
