using PoC.Engine;

namespace PoC.Check;

// Assert-based engine checks. Run: dotnet run --project Engine.Check [-- duels N]
static class Program
{
    static int failures;

    static void Check(bool ok, string what)
    {
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static int Main(string[] args)
    {
        Ai.Threads = int.Parse(Environment.GetEnvironmentVariable("AI_THREADS") ?? "1");   // checks and leagues play many duels at once
        if (Environment.GetEnvironmentVariable("AI_PROBE") == "1") Ai.Probe = new();   // PLAN_AI_SEER_PERF.md T0.1
        if (args.Length >= 2 && args[0] == "seergolden") return Golden.Run(args);
        if (Environment.GetEnvironmentVariable("JUDGE_LOG") == "1") Ai.Overruled = m => { lock (Console.Out) Console.WriteLine("  " + m); };
        if (args.Length == 2 && args[0] == "one")
        {
            // Determinism probe: play one random duel and print its fingerprint.
            int i = int.Parse(args[1]);
            var setup = Bots.RandomSetup(new Rng((ulong)(1000 + i)), chaos: i % 2 == 1);
            var d = new Duel(setup);
            var bot = new Rng((ulong)(9000 + i));
            int steps = 0;
            while (!d.Over && steps++ < 4000) d.Submit(Bots.Decide(d, bot));
            Console.WriteLine($"{d.Log.Count} {d.Turn} {d.Winner} {d.StateHash().GetHashCode() ^ 0} {string.Join("", d.Log.Take(400)).Length}");
            Console.WriteLine(d.StateHash());
            return 0;
        }
        if (args.Length >= 1 && args[0] == "scenarios") { RemasteredChecks(); OpeningDrawCheck(); ScHelpers.SelfCheck(Check); Scenarios.Run(Check); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }
        if (args.Length >= 1 && args[0] == "rivaldecks") { RemasteredChecks(); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }   // the deck checks alone (tools/rival_decks)
        if (args.Length >= 1 && args[0] == "release")   // the build without the 3.0 cards (Boot.cs): no 3.0 deck, no newcomer, every old deck whole
        {
            CardDb.WithExpansion = false; var rdb = CardDb.Shared; var rk = rdb.RemasteredDeckNames();
            Check(rdb.ByIdx.Keys.All(i => i < 6000), "release: no 3.0 card");
            Check(Tournament.Roster.Length == 21 && !Tournament.Roster.Any(d => Tournament.Newcomer(d.Key)), $"release: 21 duelists ({Tournament.Roster.Length})");
            Check(rk.All(k => !k.Contains("/x_b_lv") && !k.Contains("/x_c_lv")) && Enumerable.Range(1, 7).All(l => Progression.LadderDecks("rex", l).Count == 1), "release: one deck per level");
            Check(rk.All(k => rdb.Deck(k).Main.Count >= 40 && rdb.Deck(k).Main.All(rdb.ByIdx.ContainsKey)), "release: every deck is complete");
            Check(Progression.LadderLevel("mai", 1) == 2 && Progression.LadderLevel("mai", 3) == 4 && Progression.LadderLevel("mai", 5) == 6 && Progression.LadderLevel("rex", 3) == 3, "release: a missing level uses the nearest deck");
            Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1;
        }
        if (args.Length >= 1 && args[0] == "godduels") return GodDuels.Run(args.Length > 1 ? int.Parse(args[1]) : 50, args.Contains("seer"));
        if (args.Length >= 1 && args[0] == "puzzles") { PuzzleChecks(); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }
        if (args.Length >= 1 && args[0] == "copies") return Solve.Copies(args.Length > 1 ? int.Parse(args[1]) : 200);
        if (args.Length >= 1 && args[0] == "rival") return Solve.Rival(args.Length > 1 ? args[1] : "", args.Length > 2 ? int.Parse(args[2]) : 6);
        if (args.Length >= 1 && args[0] == "solve") return Solve.Run(args.Skip(1).FirstOrDefault(a => a != "nocache" && !a.Contains('=')) ?? "", !args.Contains("nocache"), int.Parse(args.FirstOrDefault(a => a.StartsWith("s="))?[2..] ?? "45"), int.Parse(args.FirstOrDefault(a => a.StartsWith("lp="))?[3..] ?? "0"));
        if (args.Length >= 1 && args[0] == "ctxtargets") { CtxTargetChecks(); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }
        if (args.Length >= 1 && args[0] == "menus") { MenuChecks(); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }
        if (args.Length >= 1 && args[0] == "draft") { DraftChecks(args.Length > 1 ? int.Parse(args[1]) : 300); Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED"); return failures == 0 ? 0 : 1; }
        if (args.Length >= 2 && args[0] == "cpucheck") return GroupTest.Cpu(args[1], args.Length > 2 ? int.Parse(args[2]) : 2);
        if (args.Length >= 2 && args[0] == "grouptest") return GroupTest.Run(args[1]);   // one 3.0 test group (game/labs)
        if (args.Length >= 1 && args[0] == "labtest") return LabTests.Run(args.Length > 1 ? args[1] : "");
        if (args.Length >= 1 && args[0] == "audit") return Audit.Run(args.Length > 1 ? args[1] : "");
        if (args.Length >= 1 && args[0] == "summons") return Sweep.Summons(args.Length > 1 ? args[1] : "");
        if (args.Length >= 1 && args[0] == "proper") { foreach (var d in CardDb.Shared.ByIdx.Values.Where(Duel.NeedsProper).GroupBy(c => c.Name).Select(g => g.First()).OrderBy(c => c.Name)) Console.WriteLine($"{d.Name} | {(d.IsRitual ? "RITUAL" : "")} | {System.Text.RegularExpressions.Regex.Replace(d.Desc, @"s+", " ")}"); return 0; }
        if (args.Length >= 1 && args[0] == "sweep") return Sweep.Run(args.Length > 1 ? int.Parse(args[1]) : 20, args.Length > 2 ? args[2] : "J2");
        if (args.Length >= 1 && args[0] == "mix") return Mix.Run(args.Length > 1 ? int.Parse(args[1]) : 2000, args.Length > 2 ? int.Parse(args[2]) : 0);
        if (args.Length >= 1 && args[0] == "poolcheck") return PoolCheck.Run(args.Length > 1 ? args[1] : "");
        if (args.Length >= 1 && args[0] == "families")
        {
            var lab = CardDb.Shared.ByIdx.Values.Where(d => d.Modern && !d.IsNormalMonster && Scripts.IsWired(d) && Scripts.Get(d) is { Sure: false }).GroupBy(d => d.Name).Select(g => g.First()).ToList();
            foreach (var g in lab.GroupBy(Families.Of).OrderBy(g => g.Key == "" ? "~" : g.Key))
                Console.WriteLine($"{(g.Key == "" ? "(none)" : g.Key)} [{g.Count()}]: {string.Join(", ", g.Select(d => d.Name).OrderBy(n => n).Take(args.Length > 1 || g.Key == "" ? 9999 : 12))}");
            return 0;
        }
        if (args.Length >= 1 && args[0] == "league")
        {
            League.Run(Enum.Parse<Brain>(args[1]), Enum.Parse<Brain>(args[2]), args.Length > 3 ? int.Parse(args[3]) : 300);
            return 0;
        }
        if (args.Length >= 2 && args[0] == "pool")
        {
            // Every playable card (one printing per name): normal, or an effect the engine scripts. For deck building.
            var pdb = CardDb.Shared;
            var rows = pdb.ByIdx.Values.Where(c => pdb.Canon(c.Idx) == c.Idx).GroupBy(c => c.Name).Select(g => g.First())
                .Where(c => !pdb.Effects.ContainsKey(c.KonamiId) || Scripts.Get(c) is { Implemented: true })
                .OrderBy(c => c.Kind).ThenBy(c => c.Name)
                .Select(c => string.Join((char)9, c.Name, DeckRules.Limit(c, "joey"), c.Kind, c.Frame, c.Level, c.Atk, c.Def, c.Attribute, c.Race, pdb.Effects.TryGetValue(c.KonamiId, out var e) ? e.Does.Replace((char)10, (char)32) : "")).ToList();
            File.WriteAllLines(args[1], rows);
            Console.WriteLine($"{rows.Count()} playable cards -> {args[1]}");
            return 0;
        }
        if (args.Length >= 1 && args[0] == "trainloop") { League.TrainLoop(double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture)); return 0; }
        if (args.Length >= 1 && args[0] == "train") { League.Train(int.Parse(args[1]), args.Length > 2 ? args[2] : "Plus"); return 0; }
        if (args.Length >= 1 && args[0] == "levels") { League.Levels(args[1], args[2], args.Length > 3 ? int.Parse(args[3]) : 200); return 0; }
        if (args.Length >= 1 && args[0] == "decks") { League.Decks(args.Length > 1 ? int.Parse(args[1]) : 100, args.Length > 2 ? Enum.Parse<Brain>(args[2]) : Brain.Classic, args.Length > 3 ? args[3] : ""); return 0; }
        if (args.Length >= 3 && args[0] == "valuevs") { League.ValueVs(args[1], int.Parse(args[2])); return 0; }
        if (args.Length >= 1 && args[0] == "cards") { League.Cards(args.Length > 1 ? int.Parse(args[1]) : 3000, args.Length > 2 ? args[2] : "Plus"); return 0; }
        if (args.Length >= 1 && args[0] == "targetsides") { League.TargetSides(int.Parse(args[1]), args.Length > 2 ? args[2] : "Plus"); return 0; }
        if (args.Length >= 1 && args[0] == "selfhits") { League.SelfHits(int.Parse(args[1]), args.Length > 2 ? args[2] : "J2"); return 0; }
        if (args.Length >= 1 && args[0] == "rivals") { League.Rivals(args.Length > 1 ? int.Parse(args[1]) : 200, args.Length > 2 ? args[2] : "Plus"); return 0; }
        if (args.Length >= 1 && args[0] == "ladder") { League.Ladder(args.Length > 1 ? int.Parse(args[1]) : 300); return 0; }
        if (args.Length >= 1 && args[0] == "sidetest") { League.SideTest(args.Length > 1 ? int.Parse(args[1]) : 600); return 0; }
        if (args.Length >= 1 && args[0] == "battleab") { League.BattleAb(args.Length > 1 ? int.Parse(args[1]) : 400, args.Contains("seer"), args.Skip(2).FirstOrDefault(x => x != "seer") ?? ""); return 0; }
        if (args.Length >= 1 && args[0] == "battlehabits") { League.BattleHabits(args.Length > 1 ? int.Parse(args[1]) : 40, args.Length > 2 ? int.Parse(args[2]) : 0, args.Length > 3 ? args[3] : "", args.Length > 4 ? args[4] : ""); return 0; }
        if (args.Length >= 1 && args[0] == "passive") { League.Passive(args.Length > 1 ? int.Parse(args[1]) : 40, args.Length > 2 ? args[2] : null); return 0; }
        if (args.Length >= 1 && args[0] == "idle") { League.Idle(args.Length > 1 ? int.Parse(args[1]) : 400, args.Length > 2 ? args[2] : "Plus"); return 0; }
        if (args.Length >= 1 && args[0] == "seerbench") { League.SeerBench(); return 0; }
        if (args.Length >= 1 && args[0] == "bench") { League.Bench(); return 0; }
        if (args.Length >= 1 && args[0] == "replays")
        {
            ReplayChecks(args.Length > 1 ? int.Parse(args[1]) : 40);
            Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
            return failures == 0 ? 0 : 1;
        }
        if (args.Length >= 1 && args[0] == "lockstep")
        {
            LockstepChecks(args.Length > 1 ? int.Parse(args[1]) : 200);
            Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
            return failures == 0 ? 0 : 1;
        }
        if (args.Length >= 1 && args[0] == "ai")
        {
            AiDuels(args.Length > 1 ? int.Parse(args[1]) : 200);
            Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
            return failures == 0 ? 0 : 1;
        }
        var db = CardDb.Shared;
        int pc = db.ByIdx.Values.Count(d => d.Idx < 2000);   // the Gods (1108-1110) are PoC cards given modern text
        Check(pc == 1114, $"1114 PoC cards loaded (got {pc}), plus {db.ByIdx.Count - pc} anime-pool cards");
        Check(db.Effects.Count == 464, $"464 effects loaded (got {db.Effects.Count})");
        Check(db.Fusions.Count > 50 && db.Rituals.Count > 0, "fusion/ritual tables loaded");
        var bewd = db.Named("Blue-Eyes White Dragon");
        Check(bewd.Atk == 3000 && bewd.Def == 2500 && bewd.Level == 8, "BEWD stats");

        ProgressionChecks();
        RewardChecks();
        DeckChecks();
        SaveChecks();
        FlowChecks();
        RuleChecks();
        RedealChecks();
        BrainChecks();
        RemasteredChecks();
        TournamentChecks();
        DiceChecks();
        CtxTargetChecks();
        OpeningDrawCheck();
        Scenarios.Run(Check);
        {
            var gods = GodDuels.Play(3, seer: false, seed: 9, fail: m => Console.WriteLine("FAIL god duel " + m));
            Check(gods.Values.All(s => s.Errors == 0), $"God decks: CPU duels run clean ({gods.Values.Sum(s => s.Errors)} errors)");
            Check(gods.Values.Sum(s => s.Count.Where(c => c.Key.StartsWith("on field:")).Sum(c => c.Value)) > 0, "God decks: the CPU summons its Gods");
        }
        int n = args.Length > 1 && args[0] == "duels" ? int.Parse(args[1]) : 300;
        RandomDuels(n);
        AiDuels(n / 3);
        LockstepChecks(n / 10);
        LogReplay.Run(Check);

        var missing = Scripts.Missing();
        Check(missing.Count == 0, $"every effects.json card has a script ({missing.Count} missing: {string.Join(", ", missing.Select(m => m.Name))})");
        var never = db.Effects.Values.Select(e => db.ByKonami.TryGetValue(e.KonamiId, out var l) ? l[0].Name : e.Name).Distinct()
            .Where(nm => Scripts.Hits.GetValueOrDefault(nm) == 0 && Scripts.Get(db.Named(nm)) is { Marker: false } sc && (sc.Run != null || sc.On != null || sc.Proc != null || sc.IgnRun != null))
            .OrderBy(nm => nm).ToList();
        Console.WriteLine($"Script code exercised in random duels: {db.Effects.Count - never.Count}/{db.Effects.Count}; never ran: {never.Count}");
        if (args.Contains("coverage")) foreach (var nm in never) Console.WriteLine("  never ran: " + nm);

        Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
        return failures == 0 ? 0 : 1;
    }

    /// 2026-11-20 playtest: a Crush Card in an opening hand sent player 0's opening ATK 1500+ monsters to the GY.
    static void OpeningDrawCheck()
    {
        var db0 = CardDb.Shared;
        var cs = new DuelSetup { Seed = 5, Shuffle = false, FirstPlayer = 1 };
        cs.Main[0].AddRange(Enumerable.Repeat(db0.Named("Blue-Eyes White Dragon").Idx, 40));
        cs.Main[1].AddRange(Enumerable.Repeat(db0.Named("Crush Card").Idx, 3).Concat(Enumerable.Repeat(db0.Named("Mystical Elf").Idx, 37)));
        var cd = new Duel(cs);
        Check(cd.P(0).Hand.Count == 5 && cd.P(0).Grave.Count == 0, $"Crush Card in the opening hand leaves the opening draw alone (hand {cd.P(0).Hand.Count}, GY {cd.P(0).Grave.Count})");
    }

    /// Ctx.T, the targets chosen at activation, is made on first use (PLAN_AI_SEER_PERF.md T-CtxTargets: ~89 million Ctx per
    /// look-ahead workload, almost none read it). Pins the lazy list: none at creation, one list on first read, the same list
    /// after, edits visible through T and T0, the collection initializer the AI uses, and a real targeting card end to end.
    static void CtxTargetChecks()
    {
        var lazy = typeof(Ctx).GetField("t", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        bool Unmade(Ctx x) => lazy != null && lazy.GetValue(x) == null;
        var d = new Duel(Bots.RandomSetup(new Rng(5), chaos: false));
        var card = d.P(0).Deck[0];
        var x = new Ctx { D = d, Self = card };
        Check(Unmade(x), "Ctx.T: a new Ctx holds no target list until T is read");
        Check(Unmade(d.X(card)), "Ctx.T: Duel.X builds its Ctx without a target list");
        var t1 = x.T;
        Check(t1 != null && t1.Count == 0 && !Unmade(x), "Ctx.T: the first read makes an empty list");
        Check(ReferenceEquals(t1, x.T) && ReferenceEquals(x.T, x.T), "Ctx.T: every later read returns the same list");
        Check(x.T0 == null, "Ctx.T: T0 is null while no target is chosen");
        x.T.Add(card);
        Check(x.T.Count == 1 && x.T[0] == card && x.T0 == card && ReferenceEquals(t1, x.T), "Ctx.T: a target added through T stays visible through T and T0");
        var y = d.X(card);
        Check(y.T.Count == 0 && !ReferenceEquals(y.T, x.T), "Ctx.T: each Ctx has its own list");
        var init = new Ctx { T = { card } };   // Ai.cs: new Ctx { T = { m } }
        Check(init.T.Count == 1 && init.T0 == card, "Ctx.T: the collection initializer fills the list");
        // A real targeting card keeps its target in its chain link's Ctx from activation to resolution.
        var s = new Scenarios.Sc(new[] { "Change of Heart" }, new[] { "Neo the Magic Swordsman" });
        s.EndTurn();
        s.Do(Act.Summon).PassAll().EndTurn();
        var seen = new List<string>();   // the link's targets each time an event names Change of Heart's chain link
        s.D.OnEvent += e => { if (e.Link is { Card.Name: "Change of Heart" } l) seen.Add(string.Join(",", l.X.T.Select(c => c.Name))); };
        s.Do(Act.Activate, "Change of Heart").Pick("Neo the Magic Swordsman").PassAll();
        Check(seen.Count > 0 && seen.All(v => v == "Neo the Magic Swordsman"), $"Ctx.T: Change of Heart's chain link holds its chosen target ({string.Join(" | ", seen)})");
        Check(s.Mon(0, "Neo the Magic Swordsman") != null, "Ctx.T: Change of Heart resolves on the target in its Ctx");
    }

    /// Die rolls: 1-6, every face shows up, and each roll raises a Die event carrying the result and source.
    static void DiceChecks()
    {
        var d = new Duel(Bots.RandomSetup(new Rng(77), chaos: false));
        var evs = new List<Ev>();
        d.OnEvent += e => { if (e.Kind == EvKind.Die) evs.Add(e); };
        var src = d.P(0).Deck[0];
        var rolls = Enumerable.Range(0, 300).Select(_ => d.Die(0, src)).ToList();
        Check(rolls.All(r => r is >= 1 and <= 6) && rolls.Distinct().Count() == 6, "dice: results 1-6, all faces");
        Check(evs.Count == 300 && evs.Select(e => e.Amount).SequenceEqual(rolls) && evs.All(e => e.Player == 0 && e.Other == src), "dice: one Die event per roll with result and source");
    }

    /// Menu Lab build (2026-11-16): the 16-floor gauntlet pays the top floor's prize; achievements claim once and
    /// survive a save round trip; an old save tells its done achievements quietly.
    static void MenuChecks()
    {
        var g = Gauntlet.Climb(Tournament.Roster, new Rng(9));
        Check(g.Order.Length == 16 && g.Order.Select(o => o.Rival).Distinct().Count() == 16 && g.Pays.Length == 16, "gauntlet: sixteen different rivals");
        Check(g.Order.Zip(g.Order.Skip(1)).All(x => x.First.Level <= x.Second.Level), "gauntlet: easiest first");
        Check(g.Order.All(o => CardDb.Shared.Deck(o.DeckKey).Main.Count >= 40), "gauntlet: every floor's deck exists");
        Check(g.Prize == (0, 0), "gauntlet: nothing before floor 1");
        g.Record(true, 7000); g.Record(true, 6000); g.Record(true, 5000);
        Check(g.Prize == (200, 1), "gauntlet: beat 3 = 200 DP + 1 card");
        g.Record(true, 4000); g.Record(true, 3000);
        Check(g.Prize == (400, 2) && g.Left.SequenceEqual(new[] { 7000, 6000, 5000, 4000, 3000 }), "gauntlet: beat 5 = 400 DP + 2 cards, the LP left after each");
        g.Record(false, 0);
        Check(g.Over && g.Prize == (400, 2), "gauntlet: losing keeps the highest floor's prize");
        var mixes = Enumerable.Range(1, 40).Select(i => Gauntlet.Climb(Tournament.Roster, new Rng((ulong)i)).Order.Select(o => o.Rival).ToArray()).ToList();
        Check(mixes.SelectMany(m => m).Distinct().Count() == Tournament.Roster.Length && mixes.Select(m => string.Join(",", m)).Distinct().Count() == 40, "gauntlet: a new mix every run, everyone turns up");
        Check(Gauntlet.Floors.Zip(Gauntlet.Floors.Skip(1)).All(x => x.First.Dp < x.Second.Dp && x.First.Cards <= x.Second.Cards), "gauntlet: every floor pays more");
        for (int i = 0; i < 16; i++) Beat(i);
        void Beat(int beaten) { var r = Gauntlet.Climb(Tournament.Roster, new Rng(5)); for (int k = 0; k <= beaten; k++) r.Record(true, 8000 - 400 * k); if (r.Prize != Gauntlet.Floors[beaten] || r.Cleared != (beaten == 15)) Check(false, $"gauntlet: {beaten + 1} floors beaten pay {r.Prize}"); }
        var p = new Profile();
        var first = Achievements.All.First(a => a.Id == "first_blood");
        Check(!Achievements.Done(first, p, 0) && !Achievements.Claim(first, p, 0), "achievement: not claimable before it's done");
        Achievements.Bump(p, "wins");
        var told = Achievements.TellNew(p, 0);
        Check(told.Any(a => a.Id == "first_blood") && Achievements.TellNew(p, 0).Count == 0, "achievement: told once");
        int dp = p.Dp;
        Check(Achievements.Claim(first, p, 0) && p.Dp == dp + first.Dp && !Achievements.Claim(first, p, 0), "achievement: claimed once, DP paid");
        Achievements.Bump(p, "untouched");
        var unt = Achievements.All.First(a => a.Id == "untouched");
        Check(Achievements.Claim(unt, p, 0) && p.Frames.Contains(unt.Key), "achievement: the cosmetic prize is owned");
        Check(Achievements.All.All(a => a.Kind == Achievements.Prize.Dp || (a.Kind == Achievements.Prize.Back ? Shop.Backs : a.Kind == Achievements.Prize.Mat ? Shop.Mats : Shop.Frames).Any(i => i.Key == a.Key)), "achievement: every prize is a real cosmetic");
        Check(Achievements.All.All(a => CardDb.Shared.ByName.ContainsKey(a.Card)), "achievement: every medal card exists");
        var s = new SaveData.State(); s.Profile.Stats["wins"] = 3; s.Profile.Claimed.Add("first_blood"); s.Profile.Told.Add("first_blood");
        var back = SaveData.FromJson(SaveData.ToJson(s)).Profile;
        Check(back.Stats["wins"] == 3 && back.Claimed.Contains("first_blood") && back.Told.Contains("first_blood"), "achievement: save round trip");
        var old = System.Text.Json.Nodes.JsonNode.Parse(SaveData.ToJson(s))!;
        old["Profile"]!.AsObject().Remove("Told");
        var o2 = SaveData.FromJson(old.ToJsonString()).Profile;
        Check(o2.Told.Contains("first_blood") && o2.Told.Contains("duelist") == false, "achievement: an old save tells done ones quietly");
        // Gauntlet run saved mid-climb (2.6.5): same floors, floor and LP come back; a finished run isn't saved.
        var gs = new SaveData.State(); var run = gs.Profile.Gauntlet = Gauntlet.Climb(Tournament.Roster, new Rng(7)); run.Record(true, 5100); run.Record(true, 2300);
        var gb = SaveData.FromJson(SaveData.ToJson(gs)).Profile.Gauntlet;
        Check(gb is { Index: 2, Lp: 2300 } && gb.Order.SequenceEqual(run.Order) && gb.Left.SequenceEqual(new[] { 5100, 2300 }), "gauntlet: an unfinished run survives the save");
        // a run of eight floors saved before 3.0: carries on with its own floors and prizes
        var g8 = new SaveData.State(); g8.Profile.Gauntlet = new Gauntlet(run.Order.Take(8)) { Index = 5, Lp = 1234 };
        var j8 = System.Text.Json.Nodes.JsonNode.Parse(SaveData.ToJson(g8))!; j8["Profile"]!["Gauntlet"]!.AsObject().Remove("Left");
        var b8 = SaveData.FromJson(j8.ToJsonString()).Profile.Gauntlet;
        Check(b8 is { Index: 5, Lp: 1234 } && b8.Left.Count == 0 && b8.Order.Length == 8 && b8.Prize == (900, 2), "gauntlet: an eight-floor run from before keeps its prizes");
        Check(SaveData.FromJson(SaveData.ToJson(s)).Profile.Gauntlet == null, "gauntlet: no run, none loaded");
        run.Open = true; Check(SaveData.FromJson(SaveData.ToJson(gs)).Profile.Gauntlet is { Open: true }, "gauntlet: a duel under way is remembered");
        run.Record(false, 0);
        Check(SaveData.FromJson(SaveData.ToJson(gs)).Profile.Gauntlet == null, "gauntlet: a lost run isn't saved");
        var bad = System.Text.Json.Nodes.JsonNode.Parse(SaveData.ToJson(new SaveData.State { Profile = { Gauntlet = Gauntlet.Climb(Tournament.Roster, new Rng(7)) } }))!;
        bad["Profile"]!["Gauntlet"]!["Decks"]![0] = "nobody/x_lv9";
        Check(SaveData.FromJson(bad.ToJsonString()).Profile.Gauntlet == null, "gauntlet: a run with an unknown deck is dropped");
        TourSaveChecks();
    }

    /// A tournament left in the middle (3.0) comes back the same: bracket, God decks, the match's score and side-decked decks,
    /// and the other matches still to be played; a finished one isn't saved, a changed one is dropped without the rest of the save.
    static void TourSaveChecks()
    {
        var run = Gauntlet.Climb(Tournament.Roster, new Rng(7));
        static Tournament? Again(Tournament t) => SaveData.FromJson(SaveData.ToJson(new SaveData.State { Profile = { Tour = t } })).Profile.Tour;
        static bool Same(Deck a, Deck b) => a.Name == b.Name && a.Main.SequenceEqual(b.Main) && a.Extra.SequenceEqual(b.Extra) && a.Side.SequenceEqual(b.Side);
        var seed = Enumerable.Range(1, 200).First(i => new Tournament(new Rng((ulong)i)).Gods.Count > 0);   // one with a God deck in it
        var t = new Tournament(new Rng((ulong)seed));
        Check(Again(t) is { Round: 0, Now: null } n && n.Seats.SequenceEqual(t.Seats) && t.Seats.Skip(1).All(k => n.Seat(k) == t.Seat(k)), "tournament: a new one survives the save, God decks too");
        t.PlayOthers(); t.Record(true);
        var (main, extra) = CardDb.Shared.Deck("yugi/x_lv6");
        var mine = new Deck("Mine", main, extra); mine.Side.AddRange(main.Take(3));
        t.Now = new Tournament.Match { Wins = 1, Losses = 1, YouFirst = true, Mine = mine, Theirs = new Deck("kaiba/x_lv6", main.Reverse<int>(), extra), Seen = new CpuSide.Seen { Traps = 4, Duels = 2 } };
        var b = Again(t);
        Check(b is { Round: 1, YouOut: false, Now: { Wins: 1, Losses: 1, YouFirst: true, Over: false, Seen: { Traps: 4, Duels: 2 } } } && b.Foe == t.Foe && b.Log.SequenceEqual(t.Log)
            && Same(b.Now.Mine, mine) && Same(b.Now.Theirs!, t.Now.Theirs!), "tournament: left at 1 - 1 in the semifinal, back at 1 - 1 with both decks");
        t.Open = true; Check(Again(t) is { Open: true }, "tournament: a duel under way is remembered"); t.Open = false;
        t.PlayOthers(); t.Record(true); b!.PlayOthers(); b.Record(true);
        Check(b.Now == null && b.Winners.SelectMany(w => w).SequenceEqual(t.Winners.SelectMany(w => w)) && b.Log.SequenceEqual(t.Log), "tournament: the others' matches come out the same after a restart");
        var text = SaveData.ToJson(new SaveData.State { Profile = { Tour = t, Dp = 777 } });
        void Bad(string what, Action<System.Text.Json.Nodes.JsonNode> harm)
        {
            var j = System.Text.Json.Nodes.JsonNode.Parse(text)!; harm(j["Profile"]!["Tour"]!);
            var p = SaveData.FromJson(j.ToJsonString()).Profile; Check(p.Tour == null && p.Dp == 777, "tournament: " + what + " is dropped, the rest of the save stays");
        }
        Bad("one with an unknown duelist", j => j["Seats"]![3] = "nobody");
        Bad("one with an unknown God deck", j => j["Gods"]![t.Seats[1]] = "god/none");
        Bad("one with a winner who didn't play", j => j["Winners"]![1]![1] = "you");
        Bad("one without its winners", j => j["Winners"] = null);
        t.Now = new Tournament.Match { Wins = 1, Mine = mine };
        var gone = System.Text.Json.Nodes.JsonNode.Parse(SaveData.ToJson(new SaveData.State { Profile = { Tour = t } }))!; gone["Profile"]!["Tour"]!["Match"]!["Mine"]!["Main"]![0] = 999999;
        Check(SaveData.FromJson(gone.ToJsonString()).Profile.Tour is { Round: 2, Now: null }, "tournament: a match with an unknown card starts over, the bracket stays");
        t.Record(true); Check(t.Place == 0 && Again(t) == null, "tournament: a finished one isn't saved");
        // leaving never deals better: a draft comes back pick for pick, RANDOM's rival and rock-paper-scissors too
        for (int i = 1; i <= 12; i++)
        {
            var d = Draft.Random(new Rng((ulong)i));
            for (int r = 0; ; r++)
            {
                var ds = new SaveData.State { Profile = { Draft = d, Rolled = new OpponentPick("kaiba", "kaiba/x_lv6", 6), Gauntlet = new Gauntlet(run.Order) { Call = 3 } } }; var bp = SaveData.FromJson(SaveData.ToJson(ds)).Profile;
                if (bp.Draft is not { } e || e.Round != d.Round || !e.Cards(0).SequenceEqual(d.Cards(0)) || !e.Cards(1).SequenceEqual(d.Cards(1)) || !d.Done && !d.Bonus && !e.Pack(0).SequenceEqual(d.Pack(0)) || bp.Rolled != ds.Profile.Rolled || bp.Gauntlet!.Call != 3) Check(false, $"draft {i}, round {r}: comes back the same");
                if (d.Done) break;
                if (d.Bonus) d.PickKit(d.AutoKit(0), d.AutoKit(1)); else d.Pick(d.Auto(0), d.Auto(1));
            }
        }
        var gd = System.Text.Json.Nodes.JsonNode.Parse(SaveData.ToJson(new SaveData.State { Profile = { Draft = Draft.Random(new Rng(3)), Rolled = new OpponentPick("kaiba", "kaiba/x_lv6", 6) } }))!; gd["Profile"]!["Draft"]!["A"] = "nobody/x"; gd["Profile"]!["Rolled"]!["Deck"] = "nobody/x";
        Check(SaveData.FromJson(gd.ToJsonString()).Profile is { Draft: null, Rolled: null }, "a draft or a rolled rival with an unknown deck is dropped");
        var o = new Tournament(new Rng(6)); o.PlayOthers(); o.Record(false); Check(Again(o) == null, "tournament: once you're out it isn't saved");
    }

    /// The hand-built EXPERT decks: 40 cards, legal under the 2004 list, every Fusion has its materials, effects scripted.
    /// Tournament mode: every roster deck exists, a bracket runs to a champion whether you win or lose, prizes draw.
    static void TournamentChecks()
    {
        var db = CardDb.Shared;
        Check(Tournament.Roster.All(d => db.RemasteredDeckNames().Contains(d.Deck)) && Tournament.Roster.All(d => db.ByName.ContainsKey(d.Card)), "tournament: every duelist's deck and signature card exist");
        foreach (bool win in new[] { true, false })
        {
            var t = new Tournament(new Rng(win ? 5u : 6u));
            Check(t.Seats.Length == 8 && t.Seats[0] == Tournament.You && t.Seats.Distinct().Count() == 8, "tournament: 8 distinct seats, you first");
            int rounds = 0;
            while (t.Foe is { } foe && rounds++ < 3) { t.PlayOthers(); t.Record(win); }
            Check(t.Round == 3 && t.Champion != null && (t.Champion == Tournament.You) == win, $"tournament ({(win ? "win all" : "lose first")}): a champion ({t.Champion}), rounds {rounds}");
            Check(t.Log.Count == 7, $"tournament: 7 matches logged ({t.Log.Count})");
        }
        var p = new Profile();
        { // game modes
          var g = new Gauntlet(new[] { new OpponentPick("kaiba", "k", 6), new OpponentPick("joey", "j", 2) });
          Check(g.Current!.Rival == "joey", "gauntlet starts with the easiest rival");
          g.Record(true, 3100); Check(g.Lp == 3100 && g.Current!.Rival == "kaiba", "gauntlet carries LP to the next rival");
          g.Record(true, 500); Check(g.Cleared && g.Over, "gauntlet cleared");
          var ds = new DuelSetup { Lp = new[] { 2500, 8000 } }; var m = Bots.RandomSetup(new Rng(5), false); m.Lp = new[] { 2500, 8000 };
          var gd = new Duel(m); Check(gd.P(0).Lp == 2500 && gd.P(1).Lp == 8000, "per-player starting LP");
          { // Chaos Duel: rules appear on turn 3 and the duel still plays out; the same seed gives the same duel
            var rules = new HashSet<int>(); int done = 0;
            for (int k = 0; k < 6; k++)
            {
                var cs = Bots.RandomSetup(new Rng((ulong)(70 + k)), false); cs.Chaos = true;
                var cd = new Duel(cs); var bot = new Rng((ulong)(90 + k)); int steps = 0;
                while (!cd.Over && steps++ < 4000) { if (cd.Turn >= 3) rules.Add(cd.ChaosRule); cd.Submit(Bots.Decide(cd, bot)); }
                if (cd.Over) done++;
            }
            Check(done == 6 && rules.Count >= 2 && !rules.Contains(-1), $"chaos duels finish with rules in force ({string.Join(",", rules)})");
            var c1 = Bots.RandomSetup(new Rng(71), false); c1.Chaos = true; var c2 = Bots.RandomSetup(new Rng(71), false); c2.Chaos = true;
            var d1 = new Duel(c1); var d2 = new Duel(c2); var b1 = new Rng(5); var b2 = new Rng(5);
            for (int k = 0; k < 400 && !d1.Over; k++) { d1.Submit(Bots.Decide(d1, b1)); d2.Submit(Bots.Decide(d2, b2)); }
            Check(d1.StateHash() == d2.StateHash(), "chaos duels are deterministic (LAN-safe)"); }
          { // RIVAL DECKS: every rival deck has a name of its own, a cover that is in it, and a legal size
            var rd = CardDb.Shared.RivalDecks;
            var keys = CardDb.Shared.RemasteredDeckNames().Where(k => k.Contains("/x_") && !k.StartsWith("god/") && !k.EndsWith("/x_starter")).ToHashSet();
            Check(rd.Select(d => d.Key).ToHashSet().SetEquals(keys) && rd.Count == keys.Count, $"RIVAL DECKS lists every rival deck ({rd.Count} of {keys.Count})");
            Check(rd.Select(d => d.Name).Distinct().Count() == rd.Count, "RIVAL DECKS: no two decks share a name");
            foreach (var d in rd)
            {
                var (rm, rx) = CardDb.Shared.Deck(d.Key);
                Check(rm.Count is >= DeckRules.MinMain and <= DeckRules.MaxMain && rm.Concat(rx).Contains(d.Cover), $"RIVAL DECKS {d.Key}: {rm.Count} cards, cover in the deck");
            }
            Check(Tournament.Roster.All(t => rd.Any(d => d.Rival == t.Key)), "RIVAL DECKS: every duelist has decks"); }
          PuzzleChecks();
          Check(Modes.LimitedRules.All(r => r.Lp > 0) && Modes.Today(new DateTime(2026, 11, 8)) != null, "limited rule of the day"); }
        { var t1 = new Tournament(new Rng(7)); t1.PlayOthers(); t1.Record(false); Check(t1.Place == 3, "out in the quarterfinal = place 3");
          var t2 = new Tournament(new Rng(7)); for (int r = 0; r < 3; r++) { t2.PlayOthers(); t2.Record(true); } Check(t2.Place == 0 && Tournament.Ladder[0].Dp > Tournament.Ladder[1].Dp, "winning it all = champion, pays the most");
          var t3 = new Tournament(new Rng(7)); t3.PlayOthers(); t3.Record(true); Check(t3.Place == null, "still in after a win"); t3.PlayOthers(); t3.Record(false); Check(t3.Place == 2, "out in the semifinal = place 2"); }
        var got = Rewards.Roll(p, "tournament", Tournament.PrizePool(Tournament.Get("pegasus")), 5, true, new Rng(3), 2);
        Check(got.Count == 5 && got.All(g => g.New), "tournament: final prize draws 5 new cards");
    }

    static readonly HashSet<string> CoreCards = new() { "Proto-Cyber Dragon", "Unshaven Angler", "Maiden of the Aqua", "Gyroid", "The Sanctuary in the Sky",
        "Kaiser Sea Horse", "Double Coston", "Flame Ruler", "Canyon", "Abyssal Kingshark", "Amazoness Swords Woman", "Mermaid Knight", "Ritual Raven" };   // 2026-12-23: each has a lab test
    // a rule written on the card's script (two Tributes in one, no Traps on its Summon...) is an effect too, activated or not
    static bool HasRule(Script s) => s.GetType().GetFields().Any(f => f.Name != "Sure" && f.GetValue(s) is Delegate or true);

    static void RemasteredChecks()
    {
        var db = CardDb.Shared;
        var all = new Profile();
        foreach (var c in db.ByIdx.Values) all.Owned[c.Idx] = 3;
        { // 2026-12-05: tokens show their official card (Idx = -passcode, cards/hd/-<passcode>.jpg)
          var td = new Duel(Bots.RandomSetup(new Rng(5), chaos: false));
          var sheep = Enumerable.Range(0, 4).Select(_ => td.MakeToken("Sheep Token", 0, 0, 0).Data.Idx).ToList();
          var odd = td.MakeToken("Homunculus Token", 0, 800, 800).Data.Idx;
          var hd = Path.Combine(AppContext.BaseDirectory, "../../../../Godot/cards/hd");
          Check(sheep.Distinct().Count() == 4 && sheep[0] == db.Named("Sheep Token").Idx && sheep.Skip(1).All(i => i < 0) && odd == -46173680, $"tokens: 4 sheep pictures, Doomsday stand-in ({string.Join(",", sheep)} / {odd})");
          Check(!Directory.Exists(hd) || td.Cards.Where(c => c.IsToken).All(c => File.Exists($"{hd}/{c.Data.Idx}.jpg")), "tokens: every token picture is in cards/hd"); }
        var keys = db.RemasteredDeckNames().ToList();
        Check(new[] { "yugi", "kaiba", "joey", "jaden" }.All(r => Enumerable.Range(1, 7).All(l => keys.Contains($"{r}/x_lv{l}"))) && keys.Contains("yugi/x_exodia_insta") && keys.Contains("yugi/x_exodia_gy"), "rival decks: one per rival per level 1-7, plus Yugi's Exodia decks");
        // 2026-12-31: at least one deck at every level, three at most: fewer, but each with a plan (`release` checks a build without the 3.0 cards)
        var thin = Tournament.Roster.SelectMany(d => Enumerable.Range(1, 7).Where(l => Progression.LadderDecks(d.Key, l).Count is < 1 or > 3).Select(l => $"{d.Key} {l}")).ToList();
        Check(Tournament.Roster.Length == 33 && thin.Count == 0, $"33 duelists: 1 to 3 decks per level ({string.Join(", ", thin)})");
        { var q = new Profile(); q.Of("rex").Level = 5; var rr = new Rng(6); string last = ""; bool twice = false; var met = new HashSet<string>();
          for (int i = 0; i < 60; i++) { q.Of("rex").Level = 5; q.Of("rex").Streak = 0; var k = Progression.Next("rex", q, rr).DeckKey; if (k.EndsWith("_lv5")) { twice |= k == last; met.Add(k); } last = k; Progression.Record(q, "rex", i % 2 == 0); }
          Check(met.Count == 3 && !twice, $"a rival rotates the level's three decks, never the same twice in a row ({string.Join(",", met)})"); }
        { var q = new Profile(); var all33 = Tournament.Roster.Select(d => d.Key).ToList(); foreach (var k in all33) if (!Tournament.Newcomer(k)) q.Of(k).Level = 6;
          int before = Progression.RandomLevel(q, all33); foreach (var k in all33.Where(Tournament.Newcomer)) q.Of(k).Streak = 1; int after = Progression.RandomLevel(q, all33);
          Check(before == 6 && after == 5, $"RANDOM rival: a newcomer counts once dueled ({before} -> {after})"); }
        Check(Tournament.Roster.All(d => Modes.HasLegend(d.Key)) && (Modes.Legend("rex", new DateTime(2026, 11, 17)).DeckKey is var lg && (Progression.LadderDecks("rex", 7).Contains(lg) || Progression.GodDecks.Contains(lg))), "Legend: everyone with a level-7 deck");
        { var q = new Profile(); q.Of("marik").Level = 7; var rr = new Rng(4); var gods = Enumerable.Range(0, 2000).Select(_ => Progression.Pick("marik", q, rr).DeckKey).Where(k => k.Contains("god")).Distinct().ToList();
          Check(gods.SequenceEqual(new[] { "marik/x_god" }) && Progression.OwnGod("bakura") == "bakura/x_god" && Progression.OwnGod("rex") == null, $"Marik and Bakura bring their own God deck ({string.Join(",", gods)})"); }
        // 2026-12-04: one streak rule for every rival, nothing from the collection. A level moves at most one step per
        // duel, so the tier never skips HARD; the same results give the same levels at 0% and 100% collection.
        foreach (var rv in Tournament.Roster.Select(d => d.Key).Concat(new[] { "yugi", "kaiba", "joey", "jaden" }).Distinct())
        { var rr = new Rng(11); var res = Enumerable.Range(0, 120).Select(_ => rr.Int(4) != 0).ToList(); string bad = "";
          var lv = new[] { 0, 100 }.Select(col => { var q = new Profile { CollectionPercent = col }; var seen = new List<int>(); var pr = new Rng(3);
              foreach (var w in res) { var pk = Progression.Pick(rv, q, pr); if (seen.Count > 0 && Math.Abs(pk.Level - seen[^1]) > 1) bad = $"{seen[^1]}->{pk.Level}"; seen.Add(pk.Level); Progression.Record(q, rv, w); Progression.Progress(q, rv, w, 1); }
              return seen; }).ToList();
          Check(bad == "" && lv[0].SequenceEqual(lv[1]) && lv[0].Max() > 1, $"{rv}: one level at a time, collection ignored, climbs ({bad})"); }
        { var q = new Profile(); q.Of("mai").Level = 5; var mp = Progression.Pick("mai", q, new Rng(2));
          Check(mp.Tier == "HARD" && (Progression.LadderDecks("mai", 5).Contains(mp.DeckKey) || mp.DeckKey.Contains("god")), $"mai at level 5: HARD, a level-5 deck ({mp.Tier} {mp.DeckKey})"); }
        { var q = new Profile(); q.Of("rex").Level = 5; var rp = Progression.Pick("rex", q, new Rng(1));
          Check(Progression.LadderDecks("rex", 5).Contains(rp.DeckKey) || Progression.GodDecks.Contains(rp.DeckKey), $"rex at level 5 brings his level-5 deck ({rp.DeckKey})");
          for (int i = 0; i < 16; i++) Progression.Progress(q, "rex", true, 1);
          Check(q.Of("rex").Level == 6, $"rex climbs the ladder ({q.Of("rex").Level})"); }
        foreach (var k in keys)
        {
            var (main, extra) = db.Deck(k);
            var deck = new Deck(k, main, extra);
            Check(main.Count is >= 40 and <= 60, $"{k}: 40 to 60 cards (got {main.Count})");
            Check(DeckRules.Problem(deck, all, "joey") is null, $"{k}: legal under 2004 ({DeckRules.Problem(deck, all, "joey")})");
            Check(DeckRules.FusionsMissingMaterials(deck).All(f => f.Modern) || main.Any(i => db.Get(i).Name is "Metamorphosis" or "Instant Fusion" or "Cyber-Stein"), $"{k}: Fusion materials in the deck");   // CPU decks: the original fusion table only (newer Fusions are prompted in the deck builder)
            var unscripted = main.Select(db.Get).Where(c => db.Effects.ContainsKey(c.KonamiId) && Scripts.Get(c) is not { Implemented: true }).Select(c => c.Name).Distinct().ToList();
            Check(unscripted.Count == 0, $"{k}: every effect scripted ({string.Join(", ", unscripted)})");
            // A card with an effect but no script at all is a blank (2026-11-16: Shadow Spell sat in Kaiba's decks, never able to activate).
            // Rituals and the few cards the engine core plays by name (Duel.cs: Proto-Cyber Dragon, Unshaven Angler...) have no script of their own.
            var blank = main.Concat(db.DeckSide(k)).Select(db.Get).Where(c => !c.IsNormalMonster && !c.Is("Ritual") && !CoreCards.Contains(c.Name)
                && !(Scripts.Get(c) is { } sc && (sc.Implemented || sc.TreatedAs != null || HasRule(sc)))).Select(c => c.Name).Distinct().ToList();
            Check(blank.Count == 0, $"{k}: no blank effect cards ({string.Join(", ", blank)})");
            deck.Side.AddRange(db.DeckSide(k));
            Check(deck.Side.Count is > 0 and <= 15 && DeckRules.Problem(deck, all, "joey") is null, $"{k}: side deck legal ({DeckRules.Problem(deck, all, "joey")})");
            // The 2003 list forbids the Gods themselves (blank cards then); the CPU keeps its decks as-is under 2003 (ForCpu).
            if (k.StartsWith("god/") || k.EndsWith("/x_god"))
            {
                var noGods = new Deck(k, main.Where(i => db.Get(i).Race != "Divine-Beast"), extra);
                noGods.Side.AddRange(deck.Side);
                string? why = DeckRules.Problem(noGods, all, "kaiba");
                Check(why is null || why.Contains("more card"), $"{k}: legal under 2003 apart from the Gods ({why})");
                var over = deck.Main.Concat(deck.Side).Distinct().Select(db.Get).Where(c => new[] { "joey", "kaiba" }.Any(l => deck.CopiesNamed(c.Name) > DeckRules.Limit(c, l) && !(l == "kaiba" && c.Race == "Divine-Beast")))
                    .Select(c => $"{c.Name} x{deck.CopiesNamed(c.Name)} (2004 {DeckRules.Limit(c, "joey")}, 2003 {DeckRules.Limit(c, "kaiba")})").Distinct().ToList();
                Check(over.Count == 0 && DeckRules.ForCpu(main, "joey").SequenceEqual(main), $"{k}: within both limit lists ({string.Join("; ", over)})");
            }
        }
        // CPU decks under the ban list: 2004 makes them legal (same size), 2003 leaves them as the originals were.
        int fixedDecks = 0;
        foreach (var k in db.DeckNames())
        {
            var (m, _) = db.Deck(k);
            var legal = DeckRules.ForCpu(m, "joey");
            var d4 = new Deck(k, legal);
            var any = new Profile(); foreach (var i in legal) any.Owned[i] = 3;
            if (!legal.SequenceEqual(m)) fixedDecks++;
            Check(legal.Count == m.Count && (DeckRules.Problem(d4, any, "joey") is not { } x || x.Contains("more card")), $"{k}: legal under 2004 after ForCpu ({DeckRules.Problem(d4, any, "joey")})");
            Check(DeckRules.ForCpu(m, "kaiba").SequenceEqual(m), $"{k}: unchanged under 2003");
        }
        Console.WriteLine($"CPU decks changed for the 2004 list: {fixedDecks}");
        // CPU side-decking: against a trap-heavy deck with no big monsters, backrow removal comes in for anti-big cards,
        // and the Dark Magician engine never moves.
        var (ym, ye) = db.Deck("yugi/x_lv7");
        var yd = new Deck("y", ym, ye); yd.Side.AddRange(db.DeckSide("yugi/x_lv7"));
        var traps = new CpuSide.Seen { Traps = 8, Spells = 3, Big = 0, Monsters = 5, Duels = 1 };
        var sw = CpuSide.Swap(yd, traps);
        Check(sw.Count is > 0 and <= CpuSide.MaxSwaps && yd.Main.Count == 40 && sw.All(x => x.In.Name is "Mystical Space Typhoon" or "Dust Tornado" or "Heavy Storm" or "Royal Decree"),
            $"CPU side: trap-heavy opponent -> backrow removal in ({string.Join(", ", sw.Select(x => x.Out.Name + "->" + x.In.Name))})");
        Check(yd.Main.Count(i => db.Get(i).Name == "Dark Magician") == 3, "CPU side: engine cards stay");
        Check(CpuSide.Swap(new Deck("n", ym, ye) { }, new CpuSide.Seen()).Count == 0, "CPU side: nothing seen, nothing swapped");
    }

    /// LAN lockstep over real loopback sockets: each "PC" builds its duel from the decks and setup it received,
    /// its AI answers its own prompts and sends them, the other copy replays them; the hashes must agree after
    /// every command, through to the same winner.
    static void LockstepChecks(int n)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        var hosting = LanLink.Host(cts.Token, 47890);
        using var guest = LanLink.Join("127.0.0.1", cts.Token, 47890).GetAwaiter().GetResult();
        using var host = hosting.GetAwaiter().GetResult();
        var links = new[] { host, guest };
        LanLink.Msg Read(LanLink l) => l.Read(cts.Token).GetAwaiter().GetResult() ?? throw new InvalidOperationException("link closed");
        int synced = 0, commands = 0;
        for (int i = 0; i < n; i++)
        {
            var s = Bots.RandomSetup(new Rng((ulong)(7700 + i)), chaos: i % 2 == 1);
            host.Send(new LanLink.Msg { T = "deck", Main = s.Main[0].ToArray(), Extra = s.Extra[0].ToArray() });
            guest.Send(new LanLink.Msg { T = "deck", Main = s.Main[1].ToArray(), Extra = s.Extra[1].ToArray() });
            host.Send(new LanLink.Msg { T = "setup", Seed = s.Seed, First = s.FirstPlayer });
            var (hd, gd) = (Read(guest), Read(host));
            var st = Read(guest);
            DuelSetup Make(int[] m0, int[] e0, int[] m1, int[] e1, ulong seed, int first)
            {
                var x = new DuelSetup { Seed = seed, FirstPlayer = first };
                x.Main[0].AddRange(m0); x.Extra[0].AddRange(e0); x.Main[1].AddRange(m1); x.Extra[1].AddRange(e1);
                return x;
            }
            var copies = new[]
            {
                new Duel(Make(s.Main[0].ToArray(), s.Extra[0].ToArray(), gd.Main!, gd.Extra!, s.Seed, s.FirstPlayer)),
                new Duel(Make(hd.Main!, hd.Extra!, s.Main[1].ToArray(), s.Extra[1].ToArray(), st.Seed, st.First)),
            };
            var ais = new[] { new Ai(0, (ulong)i * 2 + 1), new Ai(1, (ulong)i * 2 + 2) };
            bool ok = copies[0].Hash() == copies[1].Hash();
            for (int k = 0; ok && !copies[0].Over && k < 4000; k++)
            {
                int p = copies[0].Pending!.Player;
                var cmd = ais[p].Decide(copies[p]);
                copies[p].Submit(cmd);
                links[p].Send(new LanLink.Msg { T = "cmd", P = cmd.Player, Picks = cmd.Picks });
                var m = Read(links[1 - p]);
                copies[1 - p].Submit(new Command(m.P, m.Picks ?? Array.Empty<int>()));
                ok = copies[0].Hash() == copies[1].Hash();
                commands++;
            }
            ok &= copies[0].Winner == copies[1].Winner;
            Check(ok, $"lockstep {i}: both copies stay identical (turn {copies[0].Turn})");
            if (ok) synced++;
        }
        Console.WriteLine($"Lockstep: {synced}/{n} duels identical on both ends over TCP, {commands} commands sent");
    }

    /// Replays: a bot duel (some cut short like a surrender) saved to disk, loaded back and re-run reaches the same state.
    static void ReplayChecks(int n)
    {
        var dir = Path.Combine(Path.GetTempPath(), "chaosrift_replay_check");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        for (int i = 0; i < n; i++)
        {
            var d = new Duel(Bots.RandomSetup(new Rng((ulong)(9100 + i)), chaos: i % 3 == 0));
            var ais = new[] { new Ai(0, (ulong)i + 5), new Ai(1, (ulong)i + 9) };
            int stop = i % 4 == 3 ? 60 : 4000;   // every 4th quits early
            for (int k = 0; !d.Over && k < stop; k++) d.Submit(ais[d.Pending!.Player].Decide(d));
            var r = Replay.Of(d, 0, d.Over ? d.Winner : 1, d.Over ? d.EndReason : "Surrender");
            r.You = "A"; r.Them = $"B{i}";
            var back = Replay.Load(r.Save(dir));
            Check(back != null && back.Log.Count == d.Log.Count && back.Plays(), $"replay {i}: saves, loads and replays ({d.Log.Count} commands)");
        }
        Check(Replay.List(dir).Count == n, "replay list sees every file");
        var bad = Replay.Load(Replay.List(dir)[0].Path)!;
        bad.Log.RemoveAt(bad.Log.Count / 2);
        Check(!bad.Plays(), "a broken replay is caught, not thrown");
        Directory.Delete(dir, true);
    }

    /// Your copy of the CPU's board value: a finished duel moves it a little, a CPU card use is recorded, and both
    /// survive save + load. A save made before CPU learning starts from the shipped model.
    static void BrainChecks()
    {
        var s = new SaveData.State();
        var p = s.Profile;
        var before = (double[])p.Brain.W.Clone();
        var d = new Duel(Bots.RandomSetup(new Rng(8300)));
        var ais = new[] { new Ai(0, 1, Brain.Plus), new Ai(1, 2, Brain.Plus) };
        for (int k = 0; k < 4000 && !d.Over; k++) d.Submit(ais[d.Pending!.Player].Decide(d));
        p.Brain = p.Brain.LearnFrom(d);
        p.Brain.Used("Mirror Force", 2500);
        double moved = p.Brain.W.Zip(before, (a, b) => Math.Abs(a - b)).Max();
        Check(d.Over && moved > 0 && moved < 0.3, $"brain: one duel nudges the weights (max change {moved:0.0000})");
        var json = SaveData.ToJson(s);
        var r = SaveData.FromJson(json).Profile;
        Check(r.Brain.W.SequenceEqual(Value.Trained.W) && r.Brain.Uses["Mirror Force"][1] == p.Brain.Uses["Mirror Force"][1], "brain: card payoffs saved and loaded, weights stay the shipped ones");
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        node["Profile"]!.AsObject().Remove("Brain");
        var fresh = SaveData.FromJson(node.ToJsonString()).Profile;
        Check(fresh.Brain.W.SequenceEqual(Value.Trained.W), "brain: a save from before CPU learning starts from the shipped model");
        var gone = System.Text.Json.Nodes.JsonNode.Parse(json)!;   // Wicked Canon (3053) was taken out of the game
        gone["Profile"]!["Owned"]!["3053"] = 2;
        Check(!SaveData.FromJson(gone.ToJsonString()).Profile.Owned.ContainsKey(3053), "save: copies of a removed card are dropped, the save still loads");
    }

    /// Seer's re-deal: hidden cards move, nothing visible does, every card stays in exactly one place, play goes on.
    static void RedealChecks()
    {
        var db = CardDb.Shared;
        int moved = 0, ok = 0;
        for (int i = 0; i < 40; i++)
        {
            var rng = new Rng((ulong)(8100 + i));
            var setup = Bots.RandomSetup(rng);
            var d = new Duel(setup);
            var ais = new[] { new Ai(0, 1), new Ai(1, 2) };
            int stop = 10 + rng.Int(60);
            for (int k = 0; k < stop && !d.Over; k++) d.Submit(ais[d.Pending!.Player].Decide(d));
            if (d.Over) continue;
            var sim = d.Replay();
            string Visible(Duel x, int v) => string.Join(";", x.Cards.Where(c => c.Controller == v && c.Loc is Loc.Hand || c.FaceUp && c.OnField || c.Loc is Loc.Grave or Loc.Banished)
                .Select(c => $"{c.Uid}{c.Loc}{c.Zone}"));
            var before = Visible(sim, 1);
            var oppHidden = string.Join(",", sim.P(0).Hand.Concat(sim.P(0).Deck).Select(c => c.Uid));
            sim.Redeal(1, (ulong)i);
            bool places = sim.Cards.All(c => c.IsToken || c.Loc switch
            {
                Loc.Deck => sim.P(c.Owner).Deck.Count(x => x == c) == 1,
                Loc.Hand => sim.Players.Sum(p => p.Hand.Count(x => x == c)) == 1,
                Loc.Monster => sim.P(c.Controller).Monsters[c.Zone] == c,
                Loc.Spell => sim.P(c.Controller).Spells[c.Zone] == c,
                _ => true,
            });
            bool counts = sim.P(0).Hand.Count == d.P(0).Hand.Count && sim.P(0).Deck.Count == d.P(0).Deck.Count;
            Check(places && counts && Visible(sim, 1) == before, $"redeal {i}: cards stay in one place, counts and visible cards unchanged");
            if (string.Join(",", sim.P(0).Hand.Concat(sim.P(0).Deck).Select(c => c.Uid)) != oppHidden) moved++;
            try
            {
                var bots = new[] { new Ai(0, 3, Brain.Plus), new Ai(1, 4, Brain.Plus) };
                for (int k = 0; k < 300 && !sim.Over; k++) sim.Submit(bots[sim.Pending!.Player].Decide(sim));
                ok++;
            }
            catch (Exception e) { Check(false, $"redeal {i}: play continues ({e.InnerException?.Message ?? e.Message})"); }
        }
        Check(moved > 0, "redeal changes the hidden cards");
        Console.WriteLine($"Redeal: {ok} re-dealt duels played on, hidden cards changed in {moved}");
    }

    static void RewardChecks()
    {
        var rng = new Rng(5);
        Check(Rewards.Pool("yugi").Count == 155 && Rewards.Pool("kaiba").Count == 315 && Rewards.Pool("joey").Count == 350, "reward pool sizes 155/315/350");
        var p = new Profile();
        var r = Rewards.Roll(p, "yugi", 3, true, rng);
        Check(r.Count == 3 && r.Select(x => x.Card.Idx).Distinct().Count() == 3 && r.All(x => x.New && p.Count(x.Card.Idx) == 1 && (x.Card.PackMask & 1) != 0), "match reward: 3 distinct new yugi-pool cards");
        // 3-copy rule: with only two cards under 3 copies, single rewards always land on them.
        var pool = Rewards.Pool("kaiba");
        foreach (var d in pool) p.Owned[d.Idx] = 3;
        p.Owned[pool[7].Idx] = 1; p.Owned[pool[9].Idx] = 2;
        for (int i = 0; i < 50 && p.Count(pool[9].Idx) < 3; i++)
        {
            var one = Rewards.Roll(p, "kaiba", 1, false, rng)[0].Card.Idx;
            Check(one == pool[7].Idx || one == pool[9].Idx, "3-copy rule: reward only from cards owned < 3");
            if (p.Count(pool[7].Idx) >= 3 && p.Count(pool[9].Idx) >= 3) break;
        }
        foreach (var d in pool) p.Owned[d.Idx] = 255;
        Check(p.Count(Rewards.Roll(p, "kaiba", 1, false, rng)[0].Card.Idx) == 255, "owned count caps at 255 (all at 3+ falls back to the full pool)");
        // New first: with half the Yugi pool owned twice, a single reward is new far more often than the 50% of a uniform draw.
        var half = new Profile();
        var yp = Rewards.Pool("yugi");
        for (int i = 0; i < yp.Count; i += 2) half.Owned[yp[i].Idx] = 2;
        int fresh = 0;
        for (int i = 0; i < 400; i++)
        {
            var got = Rewards.Roll(half, "yugi", 1, false, rng)[0];
            if (got.New) { fresh++; half.Owned.Remove(got.Card.Idx); } else half.Owned[got.Card.Idx] = 2;
            half.DryRuns = 0;
        }
        Check(fresh > 400 * 85 / 100, $"new-first draw: a new card {fresh}/400 times with half the pool owned");
        // Pity: everything owned once but one card; after PityAfter dry rewards the next one is that card.
        var dry = new Profile();
        foreach (var d in yp) dry.Owned[d.Idx] = 1;
        dry.Owned.Remove(yp[5].Idx);
        dry.DryRuns = Rewards.PityAfter;
        var pity = Rewards.Roll(dry, "yugi", 1, false, rng)[0];
        Check(pity.New && pity.Card.Idx == yp[5].Idx && dry.DryRuns == 0, "pity: the reward after a dry run holds the one card still missing");
        // Difficulty-scaled rewards: EXPERT gives 3 (1 new) per duel and 6 (2 new) per match, even late in the collection.
        Check(Rewards.For(1, false) == (1, 0) && Rewards.For(4, false) == (2, 0) && Rewards.For(5, true) == (5, 0) && Rewards.For(7, false) == (3, 1) && Rewards.For(6, true) == (6, 2), "reward table by level");
        var late = new Profile();
        foreach (var d in yp) late.Owned[d.Idx] = 2;
        foreach (var d in yp.Take(10)) late.Owned.Remove(d.Idx);
        var ex = Rewards.Roll(late, "yugi", 6, true, rng, 2);
        Check(ex.Count == 6 && ex.Count(x => x.New) >= 2 && ex.Select(x => x.Card.Idx).Distinct().Count() == 6, "EXPERT match: 6 distinct cards, at least 2 new");
        var j = new Profile();
        for (int i = 0; i < 300; i++)
        {
            bool bonusBefore = j.JoeyBonus;
            var got = Rewards.Roll(j, "joey", i % 2 == 0 ? 1 : 3, i % 2 == 1, rng);
            Check(j.JoeyGauge is >= 0 and <= 19, "joey gauge stays 0..19");
            if (j.JoeyBonus && !bonusBefore) Check(j.JoeyGauge == 0 && !got.Any(x => x.New), "joey bonus only on a draw with no new card");
        }
    }

    static void SaveChecks()
    {
        var db = CardDb.Shared;
        var s = new SaveData.State();
        var p = s.Profile;
        var deck = DeckRules.GrantStarter(p, 2);
        var bewd = db.ByKonami[db.Named("Blue-Eyes White Dragon").KonamiId];
        foreach (var c in bewd) p.Owned[c.Idx] = 2;   // both printings
        p.Fresh.Add(bewd[^1].Idx);
        p.CollectionPercent = 37; p.CarriedOver = true; p.JoeyGauge = 12; p.JoeyBonus = true; p.DryRuns = 3;
        Progression.Record(p, "joey", true); Progression.Record(p, "kaiba", false); Progression.Record(p, "kaiba", false);
        p.Of("joey").Level = 4;
        deck.Cover = deck.Main[3];
        deck.Side.Add(bewd[^1].Idx);
        s.Decks.Add(new Deck("Empty")); s.Decks.Add(deck); s.Playing = 1;
        s.Options = new SaveData.Options { Name = "Seto", Picture = 5, Music = 0.25f, Sound = 0, Speed = 2, Fullscreen = false, BanList = "kaiba" };

        var json = SaveData.ToJson(s);
        var r = SaveData.FromJson(json);
        Check(SaveData.ToJson(r) == json, "save round-trips unchanged");
        Check(r.Profile.Owned.Count == p.Owned.Count && p.Owned.All(kv => r.Profile.Count(kv.Key) == kv.Value), "save: owned copies");
        Check(r.Profile.Fresh.SetEquals(p.Fresh) && r.Profile.JoeyGauge == 12 && r.Profile.JoeyBonus && r.Profile.CarriedOver && r.Profile.CollectionPercent == 37 && r.Profile.DryRuns == 3, "save: profile fields");
        {   // the rolled rival difficulty is kept (save + export) until a duel against that rival is recorded (2026-11-29)
            var pp = new Profile(); pp.CollectionPercent = 90; var rr = new Rng(5);
            var first = Progression.Next("kaiba", pp, rr);
            bool same = Enumerable.Range(0, 30).All(_ => Progression.Next("kaiba", pp, rr) == first);
            var ps = SaveData.FromJson(SaveData.ToJson(new SaveData.State { Profile = pp })).Profile;
            Check(same && Progression.Next("kaiba", ps, new Rng(99)) == first, $"save: the shown rival pick stays put and round-trips ({first})");
            Progression.Record(pp, "kaiba", true);
            Check(pp.Of("kaiba").PickDeck == null, "save: a recorded duel clears that rival's pick");
        }
        var old = System.Text.RegularExpressions.Regex.Replace(json, @",\s*""DryRuns"": \d+", "");
        Check(!old.Contains("DryRuns") && SaveData.FromJson(old).Profile.DryRuns == 0, "save: a file from before DryRuns still loads");
        // Shop: DP, seen cards, bought cosmetics, what's equipped; a file from before the shop loads the defaults.
        var sp = new SaveData.State();
        sp.Profile.Dp = 5000; sp.Profile.Seen.Add(bewd[0].Idx);
        Check(Shop.Buy(sp.Profile, Shop.Mats.First(m => m.Key == "magma")) && Shop.Equip(sp.Profile, Shop.Mats.First(m => m.Key == "magma")), "shop: buy + equip a mat");
        Check(!Shop.Equip(sp.Profile, Shop.Backs.First(b => b.Key == "07_fire")), "shop: can't equip a back you don't own");
        { int was = sp.Profile.Dp; sp.Profile.Dp = 99999; var prizes = Shop.Mats.Concat(Shop.Backs).Concat(Shop.Frames).Where(i => Shop.EarnedBy(i) != null).ToList();
          Check(prizes.Count > 0 && prizes.All(i => !Shop.Sold(i) && !Shop.Buy(sp.Profile, i)), $"shop: achievement prizes are never sold ({prizes.Count})"); sp.Profile.Dp = was; }
        { var claimedP = new Profile(); claimedP.Claimed.Add("duelist"); Shop.Tidy(claimedP); Check(claimedP.Backs.Contains("ach_duelist"), "shop: an achievement claimed earlier gives its new prize");
          var cups = new[] { "obsidian", "ivory", "eclipse", "crimson" }.Select(k => Shop.EarnedBy(Shop.Mats.First(m => m.Key == k))).ToList();
          Check(cups.All(a => a != null && a.Group == "MODES") && cups.Select(a => a!.Goal).SequenceEqual(new[] { 3, 5, 10, 20 }), "shop: the 4 tournament mats come from 3 / 5 / 10 / 20 tournament wins");
          var champ = new Profile(); champ.Stats["champion"] = 5; Check(Achievements.All.Count(a => a.Id.StartsWith("cups_") && Achievements.Done(a, champ, 0)) == 2, "achievements: 5 tournament wins = 2 cup mats ready"); }
        sp.Profile.Frames.Add("fire"); sp.Profile.Frame = "fire";
        Check(Shop.Buy(sp.Profile, bewd[0]) && sp.Profile.Count(bewd[0].Idx) == 1 && sp.Profile.Dp == 5000 - 3000 - Shop.Price(bewd[0]), "shop: buy a seen card");
        sp.Profile.Dp += 10000;
        Check(Shop.Buy(sp.Profile, db.Named("Dark Magician")), "shop: unseen cards are for sale too");
        var sr = SaveData.FromJson(SaveData.ToJson(sp)).Profile;
        Check(sr.Dp == sp.Profile.Dp && sr.Seen.SetEquals(sp.Profile.Seen) && sr.Mats.Contains("magma") && sr.Mat == "magma" && sr.Back == Shop.DefaultBack && sr.Frame == "fire" && sr.Frames.Contains("fire"), "save: shop fields");
        var preShop = System.Text.RegularExpressions.Regex.Replace(json, @",\s*""(Dp|Seen|Mats|Backs|Frames|Mat|Back|Frame)"": (\[[^\]]*\]|""[^""]*""|\d+)", "");
        Check(!preShop.Contains("\"Mats\"") && SaveData.FromJson(preShop).Profile is { Dp: 0, Mat: Shop.DefaultMat, Back: Shop.DefaultBack, Frame: Shop.DefaultFrame } q && q.Seen.Count == 0, "save: a file from before the shop still loads");
        Check(r.Profile.Of("kaiba") is { LastWon: false, Streak: 2 } && r.Profile.Of("joey").Level == 4, "save: rival records");
        Check(r.Decks.Count == 2 && r.Decks[1].SameAs(deck) && r.Decks[1].Extra.SequenceEqual(deck.Extra) && r.Playing == 1, "save: decks + selected deck");
        Check(r.Options is { Name: "Seto", Picture: 5, Speed: 2, Fullscreen: false, BanList: "kaiba" } && r.Options.Music == 0.25f, "save: options");

        var dir = Path.Combine(Path.GetTempPath(), "poc_save_check");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "save.json");
        foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        Check(SaveData.Read(path, out bool broken) == null && !broken, "save: missing file = new player");
        SaveData.Write(path, s);
        Check(SaveData.Read(path, out broken) is { } back && !broken && SaveData.ToJson(back) == json && !File.Exists(path + ".tmp"), "save: write + read file");
        File.WriteAllText(path, json[..(json.Length / 2)]);
        Check(SaveData.Read(path, out broken) == null && broken && Bad() == 1, "save: broken file kept as .bad-<time>, starts fresh");
        File.WriteAllText(path, json.Replace("\"Version\": 1", "\"Version\": 9"));
        Check(SaveData.Read(path, out broken) == null && broken && Bad() == 2, "save: unknown version rejected (kept too, the first .bad not overwritten)");

        // Signed + scrambled (2026-11-18): unreadable on disk, a hand edit is refused, the last good save takes over.
        foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        File.WriteAllText(path, json);   // a 2.0 save (plain JSON) still loads...
        Check(SaveData.Read(path, out broken) is { } old2 && !broken && SaveData.ToJson(old2) == json, "save: an old readable save still loads");
        SaveData.Write(path, s);         // ...and is signed from its next save on, the old one kept as .bak
        var packed = File.ReadAllText(path);
        Check(packed.StartsWith("CHAOSRIFT-SAVE-1:") && !packed.Contains("Owned") && !packed.Contains("Seto") && File.Exists(path + ".bak"), "save: written scrambled, nothing readable, previous save kept as .bak");
        Check(SaveData.Import(path) is { } imp && SaveData.ToJson(imp) == json, "save: an exported save imports back the same");
        int body = packed.IndexOf(':') + 10;
        var flipped = packed[..body] + (packed[body] == 'A' ? 'B' : 'A') + packed[(body + 1)..];
        bool refused; try { SaveData.Import(WriteTo("edited.json", flipped)); refused = false; } catch (SaveData.Changed) { refused = true; }
        Check(refused, "save: one changed character = 'changed outside the game'");
        var plainDp = json.Replace($"\"Dp\": {s.Profile.Dp}", "\"Dp\": 999999");
        try { SaveData.Import(WriteTo("plain.json", plainDp)); refused = false; } catch (InvalidDataException) { refused = true; }
        Check(refused, "save: a readable (hand-made) file can't be imported");
        SaveData.Write(path, s);
        File.WriteAllText(path, flipped);
        Check(SaveData.Read(path, out broken) is { } bak && broken && SaveData.ToJson(bak) == json && Bad() > 0, "save: an edited save falls back to the last good one (.bak)");
        // 2026-12-17 audit: a damaged save.json must not be rotated over the good .bak by the next save.
        foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        SaveData.Write(path, s); SaveData.Write(path, s);
        File.WriteAllText(path, packed[..(packed.Length / 2)]);   // torn by something outside the game
        SaveData.Write(path, s);
        Check(SaveData.Read(path + ".bak", out broken) is { } keptBak && !broken && SaveData.ToJson(keptBak) == json, "save: a damaged save.json doesn't overwrite the good .bak");
        // a save another program holds (antivirus, sync tool): nothing loaded, the caller is told not to write over it
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(SaveData.Read(path, out broken, out bool locked) == null && locked && !broken && Bad() == 0, "save: a locked save is reported locked, not broken");
        Check(SaveData.Read(path, out broken, out bool unlocked) is { } again && !broken && !unlocked && SaveData.ToJson(again) == json, "save: once free it loads");
        int Bad() => Directory.GetFiles(dir, "save.json.bad-*").Length;
        string WriteTo(string name, string text) { var p = Path.Combine(dir, name); File.WriteAllText(p, text); return p; }
    }

    static void DeckChecks()
    {
        var db = CardDb.Shared;
        for (int k = 0; k < DeckRules.Starters.Length; k++)
        {
            var p = new Profile();
            var d = DeckRules.GrantStarter(p, k);
            Check(DeckRules.IsLegal(d, p), $"starter {DeckRules.Starters[k].Name} is legal with only its own cards");
            Check(d.Main.Count >= DeckRules.MinMain && d.Main.All(i => DeckRules.Limit(db.Get(i)) > 0), "starter keeps 40+ cards without forbidden ones");
            var m = db.Get(d.Main[0]);
            DeckRules.Remove(d, m);
            Check(DeckRules.Add(d, m, p) && !DeckRules.Add(d, m, p), "can't add more copies than owned"); // starter owns exactly its deck
            while (d.Main.Count >= DeckRules.MinMain) d.Main.RemoveAt(0);
            Check(!DeckRules.IsLegal(d, p), "39-card main deck is illegal");
        }
        var q = new Profile();
        var bewd = db.Named("Blue-Eyes White Dragon");
        q.Owned[bewd.Idx] = 5;
        var e = new Deck("x");
        int n = 0; while (DeckRules.Add(e, bewd, q)) n++;
        Check(n == 3, "max 3 copies even when owning 5");
        Check(db.ByIdx.Values.All(c => DeckRules.Limit(c) > 0 && DeckRules.Limit(c, "kaiba") > 0), "nothing is forbidden");
        var once = new Deck("once"); var raigeki = db.Named("Raigeki"); q.Owned[raigeki.Idx] = 3;
        int rn = 0; while (DeckRules.Add(once, raigeki, q)) rn++;
        Check(rn == 1, $"a once-forbidden card is limited to 1 (Raigeki x{rn})");
        var fusion = db.ByIdx.Values.First(c => c.IsFusion && DeckRules.Limit(c) == 3);
        q.Owned[fusion.Idx] = 1;
        Check(DeckRules.Add(e, fusion, q) && e.Extra.Contains(fusion.Idx) && !e.Main.Contains(fusion.Idx), "fusion monsters go to the Fusion Deck");

        // Alternate-art printings share the 3-copy limit.
        var alts = db.ByName["Blue-Eyes White Dragon"];
        var r = new Profile(); var a = new Deck("alt");
        foreach (var c in alts) r.Owned[c.Idx] = 2;
        int added = 0; foreach (var c in alts) { while (DeckRules.Add(a, c, r)) added++; }
        Check(alts.Count == 2 && added == 3, "both Blue-Eyes printings together max 3");

        // Fusion materials: Thousand Dragon = Baby Dragon + Time Wizard (+ Polymerization).
        var td = db.Named("Thousand Dragon");
        Check(string.Join(",", DeckRules.Materials(td).Select(c => c.Name)) == "Baby Dragon,Time Wizard,Polymerization", "Thousand Dragon materials");
        Check(DeckRules.Materials(db.Named("Blue-Eyes Ultimate Dragon")).Count(c => c.Name == "Blue-Eyes White Dragon") == 3, "Ultimate Dragon takes three Blue-Eyes");
        var f = new Deck("f"); var fp = new Profile();
        foreach (var c in DeckRules.Materials(td).Append(td)) fp.Owned[c.Idx] = 1;
        DeckRules.Add(f, td, fp);
        Check(DeckRules.FusionsMissingMaterials(f).Count == 1, "fusion without materials is flagged");
        // Quick-add for other dependent cards: Ritual monster <-> Ritual Spell, named cards in the text.
        Check(DeckRules.Needs(db.Named("Black Luster Soldier")).Any(c => c.Name == "Black Luster Ritual"), "Ritual monster needs its Ritual Spell");
        Check(DeckRules.Needs(db.Named("Black Luster Ritual")).Any(c => c.Name == "Black Luster Soldier"), "Ritual Spell needs its monster");
        Check(DeckRules.Needs(db.Named("Dark Magician Knight")).Any(c => c.Name == "Knight's Title"), "Dark Magician Knight needs Knight's Title");
        // Side Deck: max 15, shares the copy limit; main deck max 80.
        var sp = new Profile(); var sd = new Deck("s");
        foreach (var c in db.ByIdx.Values.Where(c => !c.IsFusion && DeckRules.Limit(c) == 3).Take(40)) sp.Owned[c.Idx] = 3;
        foreach (var i in sp.Owned.Keys.ToList()) for (int k = 0; k < 3; k++) DeckRules.Add(sd, db.Get(i), sp);
        Check(sd.Main.Count == DeckRules.MaxMain, "main deck stops at 80");
        var one = db.Get(sp.Owned.Keys.First());
        Check(!DeckRules.Add(sd, one, sp, side: true), "side copies count toward the 3-copy limit");
        DeckRules.Remove(sd, one);
        Check(DeckRules.Add(sd, one, sp, side: true) && sd.Side.Count == 1, "card goes to the Side Deck");
        Check(DeckRules.Move(sd, one, toSide: false) && sd.Side.Count == 0 && sd.Main.Count == 80, "move from side back to main");
        DeckRules.Remove(sd, one); DeckRules.Add(sd, one, sp, side: true);
        var outCard = db.Get(sd.Main[0]);
        Check(DeckRules.Swap(sd, outCard, one) && sd.Main.Count == 79 && sd.Side.Count == 1 && sd.Side[0] == outCard.Idx && sd.Main.Contains(one.Idx), "side swap is one-for-one");
        Check(!DeckRules.Swap(sd, db.Get(sd.Main[0]), td), "a Fusion only swaps with a Fusion");
        Check(DeckRules.AddMaterials(f, td, fp).Count == 0 && DeckRules.FusionsMissingMaterials(f).Count == 0 && f.Main.Count == 3, "materials added from the collection");

        // Fusion Deck holds as many as you like (no 3-card cap); copies of one Fusion still max 3.
        var fx = new Deck("fx"); var fxp = new Profile();
        var fusions = db.ByIdx.Values.Where(c => c.IsFusion && DeckRules.Limit(c) == 3 && db.Canon(c.Idx) == c.Idx).GroupBy(c => c.Name).Select(g => g.First()).Take(12).ToList();
        foreach (var c in fusions) { fxp.Owned[c.Idx] = 3; DeckRules.Add(fx, c, fxp); }
        Check(fx.Extra.Count == fusions.Count && fusions.Count == 12, "Fusion Deck takes 12 different Fusions");

        // Deck files: .ydc and .ydk round-trip; the shipped original deck.ydc files read back as the starter decks.
        var sd2 = DeckRules.GrantStarter(new Profile(), 1); sd2.Extra.AddRange(fusions.Select(c => c.Idx)); sd2.Side.Add(sd2.Main[0]);
        bool Same(Deck x, Deck y) => x.Main.Order().SequenceEqual(y.Main.Order()) && x.Extra.Order().SequenceEqual(y.Extra.Order()) && x.Side.Order().SequenceEqual(y.Side.Order());
        var (ydc, u1) = DeckFile.Read(DeckFile.ToYdc(sd2), "a");
        var (ydk, u2) = DeckFile.Read(System.Text.Encoding.UTF8.GetBytes(DeckFile.ToYdk(sd2)), "b");
        Check(u1 == 0 && Same(ydc, sd2), ".ydc export/import round-trips");
        Check(u2 == 0 && Same(ydk, sd2), ".ydk export/import round-trips");
        foreach (var (folder, key) in new[] { ("YUGI THE DESTINY", "yugi/deck_y"), ("KAIBA THE REVENGE", "kaiba/deck_k"), ("JOEY THE PASSION", "joey/deck_j") })
        {
            var path = Path.Combine(AppContext.BaseDirectory, "../../../../../Yu-Gi-Oh! Power of Chaos " + folder, "deck.ydc");
            if (!File.Exists(path)) continue;
            var (orig, u3) = DeckFile.Read(File.ReadAllBytes(path), folder);
            var (m, x) = db.Deck(key);
            Check(u3 == 0 && orig.Main.Count + orig.Extra.Count == m.Count + x.Count, $"original {folder} deck.ydc imports ({orig.Main.Count}+{orig.Extra.Count}, want {m.Count}+{x.Count})");
        }
    }

    /// Every Challenge is solvable by its known line (the rival answering with the AI), and doing nothing loses.
    static readonly Dictionary<string, string[]> Solutions = new()
    {
        ["c01"] = new[] { "Activate Shrink", "Pick Summoned Skull", "Activate Hinotama", "Battle", "Attack Summoned Skull", "Attack Celtic Guardian", "Attack Gemini Elf" },
        ["c02"] = new[] { "Activate Megamorph", "Pick Gemini Elf", "Activate Axe of Despair", "Pick Gemini Elf", "Activate Catapult Turtle", "Pick Gemini Elf" },
        ["c03"] = new[] { "Summon Jinzo", "Pick Celtic Guardian", "Battle", "Attack Jinzo>Gemini Elf", "Attack Battle Ox" },
        ["c04"] = new[] { "Activate Premature Burial", "Pick Blue-Eyes White Dragon", "Activate Megamorph", "Pick Blue-Eyes White Dragon", "Battle", "Attack Blue-Eyes White Dragon", "Attack Gemini Elf", "Attack Celtic Guardian" },
        ["c05"] = new[] { "Activate Shield & Sword", "Battle", "Attack Big Shield Gardna>Blue-Eyes White Dragon", "Attack Mystical Elf", "Attack Celtic Guardian" },
        ["c06"] = new[] { "Activate Scapegoat", "Activate United We Stand", "Pick Celtic Guardian", "Activate Axe of Despair", "Pick Celtic Guardian", "Battle", "Attack Celtic Guardian>Battle Ox" },
        ["c07"] = new[] { "Activate Change of Heart", "Pick Gemini Elf", "Activate Ookazi", "Activate Cannon Soldier", "Pick Gemini Elf", "Activate Cannon Soldier", "Pick Celtic Guardian", "Activate Cannon Soldier", "Pick Cannon Soldier" },
        ["c08"] = new[] { "Activate Change of Heart", "Pick Blue-Eyes White Dragon", "Activate Megamorph", "Pick Blue-Eyes White Dragon", "Activate Catapult Turtle", "Pick Blue-Eyes White Dragon" },
        // more than one turn: "End" ends your turn, "Attack X>*" = X attacks whatever it can (the first target, or directly)
        ["m01"] = new[] { "Activate Scapegoat", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Cannon Soldier", "End", "Activate Ookazi" },
        ["m02"] = new[] { "Activate Monster Reborn", "Pick Blue-Eyes White Dragon", "Activate Catapult Turtle", "Pick Blue-Eyes White Dragon", "End", "Activate Premature Burial", "Pick Blue-Eyes White Dragon", "Activate Catapult Turtle", "Pick Blue-Eyes White Dragon" },
        ["m03"] = new[] { "Activate Swords of Revealing Light", "Summon Battle Ox", "End", "Summon Summoned Skull", "Pick Battle Ox", "Activate Axe of Despair", "Pick Summoned Skull", "Battle", "Attack Summoned Skull>Blue-Eyes White Dragon", "End", "Summon Gemini Elf", "Battle", "Attack Summoned Skull>*", "Attack Gemini Elf>*" },
    };

    /// The tempting lines: each must lose against at least one answer of the rival.
    static readonly Dictionary<string, string[]> Fails = new()
    {
        ["c01"] = new[] { "Activate Hinotama", "Battle", "Attack Summoned Skull", "Attack Gemini Elf", "Attack Celtic Guardian" },
        ["c02"] = new[] { "Activate Axe of Despair", "Pick Gemini Elf", "Activate Catapult Turtle", "Pick Gemini Elf" },
        ["c03"] = new[] { "Activate Ookazi", "Battle", "Attack Battle Ox>Gemini Elf", "Attack Celtic Guardian" },
        ["c04"] = new[] { "Activate Monster Reborn", "Pick Blue-Eyes White Dragon", "Activate Megamorph", "Pick Blue-Eyes White Dragon", "Battle", "Attack Blue-Eyes White Dragon", "Attack Gemini Elf", "Attack Celtic Guardian" },
        ["c05"] = new[] { "Activate Shield & Sword", "Battle", "Attack Mystical Elf>Blue-Eyes White Dragon", "Attack Big Shield Gardna>Blue-Eyes White Dragon", "Attack Celtic Guardian" },
        ["c06"] = new[] { "Activate United We Stand", "Pick Celtic Guardian", "Activate Axe of Despair", "Pick Celtic Guardian", "Battle", "Attack Celtic Guardian>Battle Ox" },
        ["c07"] = new[] { "Activate Ookazi", "Activate Cannon Soldier", "Pick Celtic Guardian", "Activate Cannon Soldier", "Pick Cannon Soldier" },
        ["c08"] = new[] { "Activate Change of Heart", "Pick Blue-Eyes White Dragon", "Battle", "Attack Blue-Eyes White Dragon" },
        ["m01"] = new[] { "Activate Scapegoat", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "Activate Cannon Soldier", "Pick Sheep Token", "End", "Activate Ookazi", "Activate Cannon Soldier", "Pick Cannon Soldier" },
        ["m02"] = new[] { "Activate Monster Reborn", "Pick Blue-Eyes White Dragon", "End", "Activate Catapult Turtle", "Pick Blue-Eyes White Dragon" },
        ["m03"] = new[] { "Activate Swords of Revealing Light", "Summon Battle Ox", "End", "Activate Axe of Despair", "Pick Battle Ox", "Battle", "Attack Battle Ox>Blue-Eyes White Dragon", "End", "Summon Gemini Elf", "Battle", "Attack Battle Ox>*", "Attack Gemini Elf>*" },
    };

    /// Play `steps` on puzzle z; the rival answers by `path` (index per decision with a real choice, 0 past its end).
    static (bool Won, List<int> Counts, string? Stuck) PlayPuzzle(Puzzles.Puzzle z, string[] steps, List<int> path)
    {
        var d = new Duel(Puzzles.Setup(z));
        var q = new Queue<string>(steps); var counts = new List<int>(); string? stuck = null;
        for (int guard = 0; !d.Over && guard < 400; guard++)
        {
            var p = d.Pending!;
            if (p.Player == 1)
            {
                if (p.Kind == Ask.Pick && p.Min > 1) { d.Submit(new Command(1, Enumerable.Range(0, p.Min).ToArray())); continue; }
                if (p.Options.Count <= 1) { d.Submit(new Command(1, new[] { 0 })); continue; }
                int k = counts.Count; counts.Add(p.Options.Count);
                d.Submit(new Command(1, new[] { k < path.Count ? path[k] : 0 }));
                continue;
            }
            int pick = -1;
            if (q.Count > 0)
            {
                var st = q.Peek(); var sp = st.Split(' ', 2); var (verb, rest) = (sp[0], sp.Length > 1 ? sp[1] : "");
                var (card, target) = rest.Contains('>') ? (rest.Split('>')[0], rest.Split('>')[1]) : (rest, (string?)null);
                pick = verb switch
                {
                    "Summon" => p.Kind == Ask.Main ? p.Options.FindIndex(o => o.Act == Act.Summon && o.Card?.Name == card) : -1,
                    "Activate" => p.Kind is Ask.Main or Ask.Battle or Ask.Respond ? p.Options.FindIndex(o => o.Act == Act.Activate && o.Card?.Name == card) : -1,
                    "Battle" => p.Kind == Ask.Main ? p.Options.FindIndex(o => o.Act == Act.ToBattle) : -1,
                    "Attack" => p.Kind == Ask.Battle ? p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == card && (target == "*" || (target == null ? o.Target == null : o.Target?.Name == target))) : -1,
                    "End" => p.Kind is Ask.Main or Ask.Battle ? p.Options.FindIndex(o => o.Act == Act.EndTurn) : -1,
                    "Pick" => p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card?.Name == card) : -1,
                    _ => -1,
                };
            }
            if (pick < 0 && q.Count > 0 && q.Peek() == "End" && p.Options.FindIndex(o => o.Act == Act.ToMain2) is >= 0 and var m2) { d.Submit(new Command(0, new[] { m2 })); continue; }   // the Battle Phase ends through Main Phase 2
            if (pick >= 0) { q.Dequeue(); d.Submit(new Command(0, new[] { pick })); continue; }
            if (p.Kind is Ask.Main or Ask.Battle && q.Count > 0) { stuck = $"'{q.Peek()}' at {p}"; break; }
            int i = p.Kind switch { Ask.Respond => p.Options.FindIndex(o => o.Act == Act.Pass), Ask.Main or Ask.Battle => p.Options.FindIndex(o => o.Act == Act.EndTurn), _ => 0 };
            d.Submit(new Command(0, p.Kind == Ask.Pick ? Enumerable.Range(0, Math.Max(1, p.Min)).ToArray() : new[] { Math.Max(0, i) }));
        }
        return (d.Over && d.Winner == 0, counts, stuck);
    }

    /// Every way the rival can answer `steps`: (runs, runs you won, first stuck message).
    static (int Runs, int Wins, string? Stuck) AllAnswers(Puzzles.Puzzle z, string[] steps)
    {
        var path = new List<int>(); int runs = 0, wins = 0; string? stuck = null;
        while (runs < 20000)
        {
            var (won, counts, st) = PlayPuzzle(z, steps, path);
            runs++; if (won) wins++; stuck ??= st;
            var full = Enumerable.Range(0, counts.Count).Select(k => k < path.Count ? path[k] : 0).ToList();
            int i = full.Count - 1;
            while (i >= 0 && full[i] + 1 >= counts[i]) i--;
            if (i < 0) break;
            path = full.Take(i).Append(full[i] + 1).ToList();
        }
        return (runs, wins, stuck);
    }

    /// Pack Duel drafts (Engine/Draft.cs) over many seeds, both sides on AUTO: packs of 8 (or close), no card twice
    /// in a pack, kits of equal size, every card dealt ends in exactly one deck, same seed = same draft.
    static void DraftChecks(int n)
    {
        var db = CardDb.Shared;
        int shortPacks = 0, noKits = 0;
        var sizes = new List<int>();
        for (int i = 0; i < n; i++)
        {
            var rng = new Rng((ulong)(500 + i));
            var d = Draft.Random(rng);
            string tag = $"draft {i} {d.Source[0]} + {d.Source[1]}";
            var all = d.Packs.SelectMany(x => x).ToList();
            Check(all.Count == Draft.PackCount, tag + ": 10 packs");
            foreach (var p in all)
            {
                Check(p.Count <= 8, tag + ": pack over 8");
                if (p.Count < 8) shortPacks++;
                Check(p.GroupBy(s => db.Get(s.Card).Name).All(g => g.Count() == 1), tag + ": a card twice in one pack: " + string.Join(", ", p.Select(s => db.Get(s.Card).Name)));
            }
            Check(d.Kits.Select(k => k.Count).Distinct().Count() <= 1, tag + ": kits of different sizes");
            if (d.Kits.Count == 0) noKits++;
            while (!d.Done)
            {
                if (d.Bonus) d.PickKit(d.AutoKit(0), d.AutoKit(1));
                else d.Pick(d.Auto(0), d.Auto(1));
            }
            int dealt = all.Sum(p => p.Count);
            Check(d.Kept[0].Count + d.Kept[1].Count + d.Got[0].Count + d.Got[1].Count == dealt, tag + ": cards lost or doubled");
            for (int p = 0; p < 2; p++)
            {
                var deck = d.Deck(p, "PACK DECK");
                sizes.Add(deck.Main.Count);
                Check(deck.Main.Count >= 36, tag + $": player {p} main deck only {deck.Main.Count}");
                var drafted = d.Kept[p].Concat(d.Got[p]).GroupBy(s => db.Get(s.Card).Name).ToDictionary(g => g.Key, g => g.Count());
                foreach (var g in deck.Main.Concat(deck.Extra).GroupBy(i => db.Get(i).Name))
                    Check(g.Count() <= Math.Max(2, drafted.GetValueOrDefault(g.Key)), tag + $": player {p} has {g.Count()} {g.Key} (kit over the cap)");
            }
        }
        var a = new Draft("yugi/x_lv3", "kaiba/x_lv3", 42);
        var b = new Draft("yugi/x_lv3", "kaiba/x_lv3", 42);
        Check(a.Packs.SelectMany(x => x).SelectMany(x => x).SequenceEqual(b.Packs.SelectMany(x => x).SelectMany(x => x)), "draft: same seed, same packs");
        Console.WriteLine($"{n} drafts: main deck {sizes.Min()}-{sizes.Max()} (avg {sizes.Average():0.0}), short packs {shortPacks}, no bonus pack {noKits}");
        // one sample to eyeball
        var s = new Draft("yugi/x_lv1", "joey/x_lv2", 7);
        Console.WriteLine($"sample {s.Source[0]} + {s.Source[1]}");
        for (int r = 0; r < Draft.Rounds; r++) Console.WriteLine($"  you r{r + 1}: " + string.Join(" | ", s.Packs[0][r].Select(x => (x.Src == 0 ? "A " : "B ") + db.Get(x.Card).Name)));
        foreach (var k in s.Kits) Console.WriteLine("  kit: " + string.Join(" + ", k.Select(i => db.Get(i).Name)));
    }

    /// A puzzle is its setup + log: a copy made at any point of a random game (undo, saved replays, the CPU's look-ahead)
    /// is the same duel, also after the setup went through JSON.
    static void BoardReplays(Puzzles.Puzzle z)
    {
        var json = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        var saved = System.Text.Json.JsonSerializer.Deserialize<DuelSetup>(System.Text.Json.JsonSerializer.Serialize(Puzzles.Setup(z), json), json)!;
        int bad = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var d = new Duel(Puzzles.Setup(z)); var bot = new Rng((ulong)(700 + seed));
            string At(Duel x) => x.StateHash() + x.Pending;
            var seen = new List<string> { At(d) };
            while (!d.Over && d.Log.Count < 300) { d.Submit(Bots.Decide(d, bot)); seen.Add(At(d)); if (At(d.Replay()) != seen[^1]) bad++; }
            for (int k = 0; k < seen.Count; k++) if (At(d.Replay(k)) != seen[k]) bad++;
            if (At(new Duel(saved, d.Log)) != seen[^1]) bad++;
        }
        Check(bad == 0, $"{z.Id}: setup + log rebuild the puzzle at every step ({bad} wrong)");
    }

    /// SURVIVE and CLEAR: met and missed.
    static void AimChecks()
    {
        Puzzles.Puzzle Z(Puzzles.Aim aim, Puzzles.On[] theirs, int lp) => new("t", "T", "", 8000, new[] { "Raigeki" }, Array.Empty<Puzzles.On>(), theirs, YourLp: lp, Aim: aim);
        var skull = new Puzzles.On("Summoned Skull"); var trap = new Puzzles.On("Mirror Force", Set: true);
        (int Winner, string Reason, int Turn) End(Puzzles.Puzzle z, bool raigeki)
        {
            var d = new Duel(Puzzles.Setup(z));
            if (raigeki) d.Submit(new Command(0, new[] { d.Pending!.Options.FindIndex(o => o.Act == Act.Activate) }));
            for (int k = 0; k < 200 && !d.Over; k++)
            {
                var p = d.Pending!;
                int i = p.Player == 1 ? p.Options.FindIndex(o => o.Act is Act.Attack or Act.ToBattle) : -1;
                if (i < 0) i = p.Options.FindIndex(o => o.Act is Act.EndTurn or Act.Pass);
                d.Submit(new Command(p.Player, new[] { Math.Max(0, i) }));
            }
            return (d.Winner, d.EndReason, d.Turn);
        }
        var s1 = End(Z(Puzzles.Aim.Survive, new[] { skull }, 2600), false); Check(s1 is (0, "Survived", 4), $"SURVIVE: alive after the rival's turn wins ({s1})");
        var s2 = End(Z(Puzzles.Aim.Survive, new[] { skull }, 2500), false); Check(s2.Winner == 1 && s2.Turn == 4, $"SURVIVE: LP 0 on the rival's turn loses ({s2})");
        var c1 = End(Z(Puzzles.Aim.Clear, new[] { skull }, 8000), true); Check(c1 is (0, "Field cleared", 3), $"CLEAR: an empty field wins ({c1})");
        var c2 = End(Z(Puzzles.Aim.Clear, new[] { skull }, 8000), false); Check(c2 is (1, "Puzzle not solved", 3), $"CLEAR: a monster left loses ({c2})");
        var c3 = End(Z(Puzzles.Aim.Clear, new[] { skull, trap }, 8000), true); Check(c3.Winner == 1, $"CLEAR: a Set card left loses ({c3})");
    }

    static void PuzzleChecks()
    {
        Check(Puzzles.All.Select(z => z.Id).Distinct().Count() == Puzzles.All.Length && Solutions.Keys.All(k => Puzzles.Get(k) != null && Fails.ContainsKey(k)), "every scripted puzzle has a solution and a tempting wrong line");
        _ = new Duel(Puzzles.Setup(Puzzles.All[0]));   // card scripts loaded before the threads start
        void Check(bool ok, string what) { lock (Solutions) Program.Check(ok, what); }
        Parallel.ForEach(Puzzles.All, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, z =>
        {
            var d = new Duel(Puzzles.Setup(z));
            Check(d.Turn == 3 && d.Pending is { Player: 0, Kind: Ask.Main } && d.P(1).Lp == z.TheirLp && d.P(0).Lp == z.YourLp && d.P(0).Hand.Count == z.Hand.Length, $"{z.Id} board laid");
            var (er, ew, _) = AllAnswers(z, Array.Empty<string>());
            Check(ew == 0, $"{z.Id}: ending the turn loses");
            BoardReplays(z);
            if (!Solutions.ContainsKey(z.Id)) return;   // proven by the solver below
            var (runs, wins, stuck) = AllAnswers(z, Solutions[z.Id]);
            Check(runs < 20000, $"{z.Id}: every rival answer walked ({runs} lines)");
            if (z.Turns > 1) Console.WriteLine($"puzzle {z.Id} ({z.Turns} turns): solution won {wins} of {runs} rival lines");
            Check(stuck == null && wins == runs, $"{z.Id} {z.Name}: the solution wins against every answer ({wins}/{runs}{(stuck != null ? ", stuck " + stuck : "")})");
            var (fr, fw, fs) = AllAnswers(z, Fails[z.Id]);
            Check(fw < fr, $"{z.Id}: the tempting line loses to some answer ({fw}/{fr} won{(fs != null ? ", stuck " + fs : "")})");
        });
        AimChecks();
        Solve.Prove(Puzzles.All.Where(z => !Solutions.ContainsKey(z.Id)), (ok, what) => Check(ok, what));
        Solve.SelfCheck((ok, what) => Check(ok, what));
    }

    static void ProgressionChecks()
    {
        var decks = CardDb.Shared.DeckNames().Concat(CardDb.Shared.RemasteredDeckNames()).ToHashSet();
        int expertDecks = 0, godDecks = 0;
        var rng = new Rng(77);
        var levels = new HashSet<int>();
        for (int i = 0; i < 3000; i++)
        {
            var prof = new Profile { CollectionPercent = rng.Int(101), CarriedOver = rng.Int(2) == 0 };
            foreach (var r in new[] { "yugi", "kaiba", "joey", "jaden" })
            {
                var rec = prof.Of(r);
                rec.LastWon = rng.Int(2) == 0; rec.Streak = rng.Int(8); rec.Level = 1 + rng.Int(7);
                var pick = Progression.Pick(r, prof, rng);
                levels.Add(pick.Level);
                if (!decks.Contains(pick.DeckKey)) { Check(false, $"progression picked unknown deck {pick.DeckKey}"); return; }
                if (Progression.LadderDecks(r, pick.Level).Contains(pick.DeckKey) || (r == "yugi" && pick.DeckKey.StartsWith("yugi/x_exodia") && pick.Level is 1 or 2)) expertDecks++;
                else if (Progression.GodDecks.Contains(pick.DeckKey) && pick.Level >= 5) godDecks++;
            }
        }
        Check(expertDecks + godDecks == 4 * 3000, "every pick brings the rival's deck for its level (Yugi: or an Exodia deck at EASY; HARD+: rarely a God deck)");
        Check(godDecks > 0 && godDecks < 4 * 3000 / 25, $"God decks are rare ({godDecks} of {4 * 3000} picks)");
        var hard = new Profile { CollectionPercent = 30 }; hard.Of("joey").Level = 6;
        var godRolls = Enumerable.Range(0, 4000).Select(_ => Progression.Pick("joey", hard, rng).DeckKey).Where(Progression.GodDecks.Contains).ToList();
        Check(godRolls.Count is > 120 and < 300 && Progression.GodDecks.All(godRolls.Contains), $"HARD+: about 1 duel in {Progression.GodOdds} brings a God deck, each of the four ({godRolls.Count}/4000)");
        Check(new Profile().Of("joey").Level == 1 && Enumerable.Range(0, 2000).All(_ => !Progression.GodDecks.Contains(Progression.Pick("joey", new Profile(), rng).DeckKey)), "EASY: never a God deck");
        var legendDays = Enumerable.Range(0, 366).Select(k => new DateTime(2026, 1, 1).AddDays(k)).ToList();
        int legendGods = legendDays.Count(day => Progression.GodDecks.Contains(Modes.Legend("kaiba", day).DeckKey));
        Check(legendGods is > 10 and < 60 && legendDays.All(day => Modes.Legend("kaiba", day) == Modes.Legend("kaiba", day)), $"Legend: a God deck on a rare day, the same all day ({legendGods}/366)");
        Check(levels.SetEquals(Enumerable.Range(1, 7)), $"difficulty levels 1..7 all reachable ({string.Join(",", levels.OrderBy(x => x))})");
        // User 2026-12-04: perfect matches in a row per tier step, harder as you climb: 6 / 7 / 8 / 9 (single duels
        // twice as many); a 2-1 win counts half.
        int Lv(Profile q, string r) => q.Of(r).Level;
        void Single(Profile q, string r, bool w) { Progression.Record(q, r, w); Progression.Progress(q, r, w, Progression.Halves(false, true)); }
        void MatchRes(Profile q, string r, bool w, bool perfect) => Progression.Progress(q, r, w, Progression.Halves(true, perfect));
        foreach (var r in new[] { "yugi", "kaiba", "joey", "mai" })
        {
            foreach (var (from, to, matches) in new[] { (1, 3, 6), (3, 5, 7), (5, 6, 8), (6, 7, 9) })
            {
                var q = new Profile(); q.Of(r).Level = from; int m = 0, d = 0;
                while (Lv(q, r) < to && m < 50) { MatchRes(q, r, true, true); m++; }
                var q2 = new Profile(); q2.Of(r).Level = from;
                while (Lv(q2, r) < to && d < 100) { Single(q2, r, true); d++; }
                Check(m == matches && d == 2 * matches, $"{r}: {new OpponentPick(r, "", from).Tier} -> {new OpponentPick(r, "", to).Tier} takes {matches} perfect matches / {2 * matches} single wins (got {m} / {d})");
            }
            var q3 = new Profile(); q3.Of(r).Level = 5;
            for (int i = 0; i < 7; i++) MatchRes(q3, r, true, true);
            MatchRes(q3, r, true, false);
            Check(Lv(q3, r) == 5, $"{r}: a 2-1 win counts half (7 perfect + one 2-1 at HARD: level {Lv(q3, r)})");
            MatchRes(q3, r, true, false);
            Check(Lv(q3, r) == 6, $"{r}: ...and a second 2-1 completes it (level {Lv(q3, r)})");
            // a loss takes its points away (+5, lose 1-2 -> 4), the 2nd loss in a row double, the 3rd
            // in a row drops a level; a win in between starts the loss count again.
            var rr = q3.Of(r); rr.Points = 5;
            MatchRes(q3, r, false, false);
            Check(rr is { Level: 6, Points: 4 }, $"{r}: +5 then a 1-2 loss -> 4 (L{rr.Level} {rr.Points})");
            MatchRes(q3, r, false, false);
            Check(rr is { Level: 6, Points: 2 }, $"{r}: a 2nd loss in a row costs double -> 2 (L{rr.Level} {rr.Points})");
            MatchRes(q3, r, true, false); MatchRes(q3, r, false, false); MatchRes(q3, r, false, false);
            Check(rr is { Level: 6, Points: 0 }, $"{r}: a win resets the loss count (L{rr.Level} {rr.Points})");
            MatchRes(q3, r, false, true);
            Check(rr is { Level: 5, Points: 0 }, $"{r}: 3 losses in a row -> one level down at 0 (L{rr.Level} {rr.Points})");
            // below 0 = back a level, at that level's full bar minus the rest (level 3 on 1, lose 0-2 -> level 2 on 6-1).
            var q5 = new Profile(); var r5 = q5.Of(r); r5.Level = 3; r5.Points = 1;
            MatchRes(q5, r, false, true);
            Check(r5 is { Level: 2, Points: 5 }, $"{r}: below 0 -> a level down at full bar minus the rest (L{r5.Level} {r5.Points})");
            MatchRes(q5, r, false, true);
            Check(r5 is { Level: 2, Points: 1 }, $"{r}: ...then the 2nd loss in a row takes double there (L{r5.Level} {r5.Points})");
            Check(rr.Losses == 0, $"{r}: the loss count starts over after a drop ({rr.Losses})");
            var q4 = new Profile(); for (int i = 0; i < 9; i++) Single(q4, r, false);
            Check(q4.Of(r) is { Level: 1, Points: 0 }, $"{r}: level 1 is the floor ({q4.Of(r).Level} {q4.Of(r).Points})");
        }
        { var q = new Profile(); for (int i = 0; i < 7; i++) Single(q, "kaiba", true);
          Check(q.Of("kaiba") is { Streak: 7, LastWon: true, Level: 2 }, $"a level change keeps the duel streak (Beat Kaiba 7 in a row): streak {q.Of("kaiba").Streak}, level {q.Of("kaiba").Level}"); }
    }
    static string OwnGodKey(string r) => Progression.OwnGod(r) ?? "";

    static void FlowChecks()
    {
        // A duel with no decisions still reaches its first prompt and is reproducible.
        var setup = Bots.RandomSetup(new Rng(7));
        var d1 = new Duel(setup);
        var d2 = new Duel(setup);
        Check(d1.Pending != null && d1.StateHash() == d2.StateHash(), "same seed -> same opening state");
        Check(d1.P(0).Hand.Count == 6 && d1.P(1).Hand.Count == 5, "opening hands 5 + first player's turn-1 draw");
    }

    static void RuleChecks()
    {
        // Scripted mini-duel: decks of a single 1600-ATK normal monster vs. 1200.
        var a = CardDb.Shared.Named("Neo the Magic Swordsman").Idx;      // 1700
        var b = CardDb.Shared.Named("Mystical Elf").Idx;                  // 800/2000
        var setup = new DuelSetup { Seed = 3 };
        setup.Main[0].AddRange(Enumerable.Repeat(a, 40));
        setup.Main[1].AddRange(Enumerable.Repeat(b, 40));
        var d = new Duel(setup);
        // P0: summon Neo, end turn.
        Do(d, Act.Summon); Do(d, Act.EndTurn);
        Check(d.P(0).Monsters.Count(m => m != null) == 1, "Neo summoned");
        // P1: set Mystical Elf, end.
        Do(d, Act.Set); Do(d, Act.EndTurn);
        // P0: attack the set Elf: 1700 vs 2000 DEF -> 300 damage to P0, Elf flipped face-up.
        Do(d, Act.ToBattle); Do(d, Act.Attack);
        Check(d.P(0).Lp == 7700, $"attack into higher DEF deals 300 to attacker (LP {d.P(0).Lp})");
        var elf = d.P(1).MonstersOnField.Single();
        Check(elf.FaceUp, "face-down defender flipped by the attack");
        Check(!d.BattleOptions(0).Any(o => o.Act == Act.Attack), "one attack per monster");
        Do(d, Act.ToMain2); Do(d, Act.EndTurn);
        // P1: change Elf to attack and summon another, attack Neo: 800 vs 1700 -> 900 to P1.
        Do(d, Act.ChangePos);
        Do(d, Act.ToBattle);
        Do(d, Act.Attack);
        Check(d.P(1).Lp == 7100 && d.P(1).Grave.Count == 1, $"weaker attacker destroyed, 900 damage (LP {d.P(1).Lp})");
    }

    static void Do(Duel d, Act act)
    {
        var p = d.Pending!;
        int i = p.Options.FindIndex(o => o.Act == act);
        if (i < 0) throw new Exception($"No {act} in {p}");
        d.Submit(new Command(p.Player, new[] { i }));
        // Auto-pass any response windows the scripted test does not care about.
        while (d.Pending is { Kind: Ask.Respond } r) d.Submit(new Command(r.Player, new[] { r.Options.Count - 1 }));
    }

    /// The CPU AI (player 1) against the random bot and against itself: every duel must finish, and the AI
    /// should beat the random bot most of the time.
    static void AiDuels(int n)
    {
        int aiWins = 0, done = 0, mirrorDone = 0;
        for (int i = 0; i < n; i++)
        {
            foreach (bool mirror in new[] { false, true })
            {
                var rng = new Rng((ulong)(5000 + i));
                var setup = Bots.RandomSetup(rng);
                Duel? d = null;
                try
                {
                    d = new Duel(setup);
                    var cpu = new Ai(1, (ulong)i);
                    var other = new Ai(0, (ulong)i + 77);
                    var bot = new Rng((ulong)(7000 + i));
                    int steps = 0;
                    while (!d.Over && steps++ < 4000)
                        d.Submit(d.Pending!.Player == 1 ? cpu.Decide(d) : mirror ? other.Decide(d) : Bots.Decide(d, bot));
                    Check(d.Over, $"AI duel {i}{(mirror ? " (AI vs AI)" : "")} finished within 4000 decisions (turn {d.Turn})");
                    if (!d.Over) continue;
                    if (mirror) mirrorDone++;
                    else { done++; if (d.Winner == 1) aiWins++; }
                }
                catch (Exception e)
                {
                    failures++;
                    Console.WriteLine($"FAIL AI duel {i}{(mirror ? " (AI vs AI)" : "")} turn {d?.Turn}: {e.InnerException?.Message ?? e.Message}");
                    Console.WriteLine(e.InnerException?.StackTrace ?? e.StackTrace);
                }
            }
        }
        Console.WriteLine($"AI duels: vs random bot {done}/{n} finished, AI won {aiWins}; AI vs AI {mirrorDone}/{n} finished");
        Check(done == 0 || aiWins * 10 >= done * 7, $"AI beats the random bot at least 70% of the time ({aiWins}/{done})");
    }

    static void RandomDuels(int n)
    {
        int done = 0, totalCmds = 0, errors = 0;
        var wins = new int[3];
        for (int i = 0; i < n; i++)
        {
            var rng = new Rng((ulong)(1000 + i));
            var setup = Bots.RandomSetup(rng, chaos: i % 2 == 1);
            Duel? d = null;
            try
            {
                d = new Duel(setup);
                var bot = new Rng((ulong)(9000 + i));
                int steps = 0;
                while (!d.Over && steps++ < 4000) d.Submit(Bots.Decide(d, bot));
                Check(d.Over, $"duel {i} finished within 4000 decisions (turn {d.Turn})");
                Invariants(d, i);
                if (i % 25 == 0)
                {
                    var r = d.Replay();
                    Check(r.StateHash() == d.StateHash(), $"duel {i} replays to the same state");
                }
                wins[d.Winner + 1]++;
                totalCmds += d.Log.Count;
                done++;
            }
            catch (Exception e)
            {
                errors++;
                failures++;
                Console.WriteLine($"FAIL duel {i} (seed {setup.Seed}) turn {d?.Turn}: {e.InnerException?.Message ?? e.Message}");
                if (errors <= 3) Console.WriteLine(e.InnerException?.StackTrace ?? e.StackTrace);
            }
        }
        Console.WriteLine($"Random duels: {done}/{n} completed, avg {(done > 0 ? totalCmds / done : 0)} commands, P0 {wins[1]} P1 {wins[2]} draw {wins[0]}");
    }

    static void Invariants(Duel d, int i)
    {
        foreach (var p in d.Players)
        {
            var own = d.Cards.Where(c => c.Owner == p.Index && !c.IsToken).ToList();
            var placed = d.Players.SelectMany(q => q.Deck.Concat(q.Hand).Concat(q.Grave).Concat(q.Banished).Concat(q.Extra).Concat(q.FieldCards)).Where(c => c.Owner == p.Index && !c.IsToken).ToList();
            var dup = placed.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => $"{g.Key} at {g.Key.Loc}");
            var lost = own.Except(placed).Select(c => $"{c} at {c.Loc}");
            Check(placed.Count == own.Count && placed.Distinct().Count() == own.Count, $"duel {i}: P{p.Index} cards conserved ({placed.Count}/{own.Count}) dup [{string.Join(", ", dup)}] lost [{string.Join(", ", lost)}]");
        }
        foreach (var c in d.Cards.Where(c => c.OnField))
            Check(c.Loc != Loc.Monster || d.P(c.Controller).Monsters[c.Zone] == c, $"duel {i}: {c} zone consistent");
    }
}
