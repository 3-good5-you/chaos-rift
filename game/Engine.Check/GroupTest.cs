using PoC.Engine;

namespace PoC.Check;

/// `grouptest <group>`: everything automatic for one 3.0 test group (game/CARD_TEST_PLAN.md) before the user plays it
/// in its lab (game/labs). For each wired card: the bot-duel smoke run (crashes, code that never ran), its hand-written
/// LabTests, and probes for the bug classes already reported on similar cards (Engine TestGroups): Normal Summon /
/// revive against the text, a Trap offered from the hand, a card offered with nothing to target.
static class GroupTest
{
    public static int Run(string arg)
    {
        var db = CardDb.Shared;
        if (arg.StartsWith("probe:"))   // the probes on any card: grouptest "probe:Monster Reborn"
        {
            Scripts.Get(db.Named("Pot of Greed"));
            var pd = db.Named(arg[6..]);
            Console.WriteLine($"{pd.Name}: fromhand={pd.IsTrap && OfferedFromHand(pd)} notarget={OfferedOnEmptyBoard(pd)} summons=[{string.Join("; ", pd.IsMonster && !pd.IsFusion ? Sweep.SummonNotes(pd) ?? new() : new())}]");
            return 0;
        }
        var group = TestGroups.FromSlug(arg) ?? throw new ArgumentException($"no test group \"{arg}\". Groups: {string.Join(", ", TestGroups.Watch.Keys.Select(TestGroups.Slug))}");
        Scripts.Get(db.Named("Pot of Greed"));   // scripts registered
        var cards = db.ByIdx.Values.Where(d => d.TestGroup == group && !d.TestLocked).OrderBy(d => d.TestDay).ThenBy(d => d.Name).ToList();
        var wired = cards.Where(Scripts.IsWired).ToList();
        var watch = TestGroups.For(group);
        Console.WriteLine($"group {group}: {cards.Count} cards, {wired.Count} wired, {cards.Count - wired.Count} not yet");
        Console.WriteLine($"watching for: {string.Join(", ", watch)}");
        int flags = 0, crashes = 0;
        var unreached = new List<string>(); var untested = new List<string>();
        void Flag(CardData d, string bug, string what) { flags++; Console.WriteLine($"  FLAG {d.Name} [{bug}]: {what}"); }

        foreach (var d in wired)
        {
            Console.WriteLine($"-- {d.Name} (day {d.TestDay}{(d.Twin.Length > 0 ? $", twin of {d.Twin}" : "")})");
            if (d.IsMonster && !d.IsFusion && SummonNotes(d) is var notes)
            {
                if (notes == null) crashes++;
                else foreach (var n in notes.Where(n => !(n.Contains("revive") && Duel.NeedsProper(d)) && !Lower(d.Desc).Contains("cannot be summoned unless") && !Lower(d.Desc).Contains("the tribute must be") && !Lower(d.Desc).Contains("the tributes must be"))) Flag(d, n.Contains("revive") ? "REVIVE" : "NORMALSUMMON", n);   // needs a proper Summon first: the engine's rule (official ruling, checked 2026-11-29)
            }
            try
            {
                if (d.IsTrap && OfferedFromHand(d)) Flag(d, "FROMHAND", "a Trap offered for activation from the hand");
                // Only cards that target the opponent's side: "1 card on the field" may target the card itself (Snipe Hunter).
                // Not only "target": a one-shot Spell/Trap that destroys / banishes the opponent's cards needs one too (Smashing Ground).
                if (!d.IsFusion && Lower(d.Desc) is var t && !(d.IsTrap && d.Is("Continuous")) && (t.Contains("target") && (t.Contains("opponent controls") || t.Contains("opponent's")) || !d.IsMonster && !d.Is("Continuous") && !d.Is("Field") && !d.Is("Equip") && t.Contains("opponent controls") && System.Text.RegularExpressions.Regex.IsMatch(t, "destroy|banish|return|change|control of")) && !t.Contains("face-down defense position. when") && OfferedOnEmptyBoard(d)) Flag(d, "NOTARGET", "offered with nothing on the field or in either Graveyard to affect");
            }
            catch (Exception e) { crashes++; Console.WriteLine($"  CRASH {d.Name} probe: {e.GetBaseException().Message}"); }
            if (PoolCheck.Run(d.Name) != 0) crashes++;
            if (Scripts.Hits.GetValueOrDefault(d.Name) == 0) unreached.Add(d.Name);
            if (Audit.Run(d.Name, exact: true, noopFails: true) != 0) flags++;   // NOOP, FROMHAND in every window, LPCOST, ONCEPER, CRASH
            var outW = Console.Out; var lab = new StringWriter(); Console.SetOut(lab);
            int labRc = LabTests.Run(d.Name);
            Console.SetOut(outW); Console.Write(lab);
            if (labRc != 0) flags++;
            if (lab.ToString().Contains("labtest: 0/0")) untested.Add(d.Name);
        }
        Console.WriteLine($"grouptest {group}: {wired.Count} wired cards checked, {flags} flagged, {crashes} crashes");
        // What this run did NOT check (2026-12-03 tool review): a green line here is not "the card works".
        Console.WriteLine($"  code never ran in bot duels ({unreached.Count}): {string.Join(", ", unreached)}");
        Console.WriteLine($"  no LabTests ({untested.Count}/{wired.Count}): effect never checked against its text");
        var probed = new[] { "NOTARGET", "FROMHAND", "NORMALSUMMON", "REVIVE", "LPCOST", "ONCEPER", "BANISH" };
        Console.WriteLine($"  not probed here (build boards / card lab): {string.Join(", ", watch.Where(w => !probed.Contains(w)))}");
        if (cards.Count > wired.Count) Console.WriteLine($"not wired yet: {string.Join(", ", cards.Except(wired).Select(d => d.Name))}");
        return flags + crashes == 0 ? 0 : 1;
    }

    static List<string>? SummonNotes(CardData d) => Sweep.SummonNotes(d);

    static string Lower(string s) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), @"\s+", " ");

    /// Your Main Phase 1, the card in your hand, empty fields and Graveyards (Mystical Elf fills the Decks).
    static (Duel x, Card card) Bare(CardData d)
    {
        var db = CardDb.Shared;
        var elf = db.Named("Mystical Elf").Idx;
        var s = new DuelSetup { Seed = 11, Classic = false, Shuffle = false };
        s.Main[0].AddRange(new[] { d.Idx }.Concat(Enumerable.Repeat(elf, 39)));
        s.Main[1].AddRange(Enumerable.Repeat(elf, 40));
        var x = new Duel(s);
        return (x, x.P(0).Hand.First(c => c.Data.Idx == d.Idx));
    }

    static bool Offers(Duel x, Card card) => x.MainOptions(0, true).Any(o => o.Card == card && o.Act is Act.Activate or Act.Special);

    /// FROMHAND: a Trap in your hand with the rival's monsters out must never be offered.
    static bool OfferedFromHand(CardData d)
    {
        var (x, card) = Bare(d);
        foreach (var f in x.P(1).Hand.Take(2).ToList()) { x.Place(f, 1, Loc.Monster); f.FaceUp = true; }
        return Offers(x, card);
    }

    /// NOTARGET: a card whose text targets must not be offered when nothing anywhere can be targeted
    /// (a Spell from the hand; a Trap Set on an earlier turn; a monster face-up on its own).
    static bool OfferedOnEmptyBoard(CardData d)
    {
        var (x, card) = Bare(d);
        if (d.IsMonster) { x.Place(card, 0, Loc.Monster); card.FaceUp = true; card.SummonTurn = -5; }
        if (d.IsTrap) { x.Place(card, 0, Loc.Spell); card.FaceUp = false; card.SetTurn = -5; }
        return Offers(x, card);
    }

    /// `cpucheck <group|all> [seeds]`: every wired 3.0 card played by the real CPU on both sides (the sandbox's rival), in
    /// duels built around it. Prints each card before its duels (flushed), so a hard crash names its card.
    public static int Cpu(string arg, int seeds)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        var group = arg == "all" ? null : TestGroups.FromSlug(arg) ?? throw new ArgumentException($"no test group {arg}");
        var only = Environment.GetEnvironmentVariable("CPU_ONLY");
        var cards = db.ByIdx.Values.Where(d => d.TestGroup.Length > 0 && !d.TestLocked && (only == null || only.Split('|').Contains(d.Name)) && (group == null || d.TestGroup == group) && Scripts.IsWired(d)).OrderBy(d => d.TestDay).ThenBy(d => d.Name).ToList();
        if (Environment.GetEnvironmentVariable("CPU_PART")?.Split('/') is { Length: 2 } part) cards = cards.Where((_, i) => i % int.Parse(part[1]) == int.Parse(part[0])).ToList();
        var fillers = db.ByIdx.Values.Where(c => c.IsNormalMonster && c.Level <= 4 && c.Atk is >= 1000 and <= 1800 && !c.Modern).Take(20).ToList();
        int bad = 0, wasted = 0; var unused = new List<string>();
        foreach (var d in cards)
        {
            Console.WriteLine($"cpu: {d.Name}"); Console.Out.Flush();
            var offers = new Dictionary<string, (int Seen, int Took)>();   // per kind of play: how often it was on offer, how often the CPU took it
            int used = 0;   // activations of the card (a card the CPU never plays is not checked by this run)
            var named = System.Text.RegularExpressions.Regex.Matches(d.Desc, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct()
                .Where(n => db.ByName.ContainsKey(n)).Select(n => db.ByName[n][0]).Where(c => c.Name != d.Name).ToList();
            for (int seed = 1; seed <= seeds; seed++)
            {
                var s = new DuelSetup { Seed = (ulong)(seed * 104729 + d.Idx), FirstPlayer = seed % 2, Classic = false };
                for (int p = 0; p < 2; p++)
                {
                    var main = new List<int>();
                    if (!d.IsFusion) main.AddRange(Enumerable.Repeat(d.Idx, 3));
                    foreach (var n in named.Where(n => !n.IsFusion).Take(8)) main.AddRange(Enumerable.Repeat(n.Idx, 2));
                    for (int i = 0; main.Count < 40; i++) main.Add(fillers[(i + seed + p) % fillers.Count].Idx);
                    s.Main[p].AddRange(main);
                    s.Extra[p].AddRange(named.Where(n => n.IsFusion).Select(f => f.Idx).Concat(d.IsFusion ? new[] { d.Idx } : Array.Empty<int>()).Distinct());
                }
                // CPU_TURNS=n: only the first n turns, with the card in the opening hand and a Deck that fits it (cards its text
                // quotes, monsters of the Type and Attribute it names, common Spells/Traps). The slow brains can then be asked about every card.
                int turns = int.Parse(Environment.GetEnvironmentVariable("CPU_TURNS") ?? "0");
                if (turns > 0)
                {
                    s.Shuffle = false;
                    var rng = new Random(seed * 7919 + d.Idx);
                    var quoted = System.Text.RegularExpressions.Regex.Matches(d.Desc, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
                    bool Fits(CardData c) => c.Name != d.Name && !c.IsFusion && !c.IsRitual && !c.Is("Token") && Scripts.IsWired(c)
                        && (quoted.Any(q => c.Name.Contains(q)) || c.IsMonster && c.Level <= 4 && (d.Desc.Contains(c.Race) || d.Desc.Contains(c.Attribute)));
                    var fit = db.ByIdx.Values.Where(Fits).OrderBy(c => c.Idx).ToList();
                    var common = new[] { "Mystical Space Typhoon", "Sakuretsu Armor", "Fissure", "Pot of Greed", "Trap Hole", "Monster Reborn", "Book of Moon", "Magician of Faith", "Summoned Skull", "Man-Eater Bug" }.Select(n => db.Named(n)).ToList();
                    for (int p = 0; p < 2; p++)
                    {
                        var rest = fit.OrderBy(_ => rng.Next()).Take(12).Concat(common).Concat(fillers.OrderBy(_ => rng.Next()).Take(14)).Select(c => c.Idx)
                            .Concat(named.Where(n => !n.IsFusion).Take(3).Select(n => n.Idx)).OrderBy(_ => rng.Next()).ToList();
                        var top = new List<int>(); if (!d.IsFusion) top.Add(d.Idx);
                        top.AddRange(named.Where(n => !n.IsFusion).Take(3).Select(n => n.Idx));
                        s.Main[p].Clear(); s.Main[p].AddRange(top.Concat(rest)); while (s.Main[p].Count < 40) s.Main[p].Add(fillers[s.Main[p].Count % fillers.Count].Idx);
                    }
                }
                int step = 0; Duel? x = null;
                try
                {
                    x = new Duel(s);
                    var spec = Environment.GetEnvironmentVariable("CPU_SPEC") ?? "J2";   // "Plus" = the rules alone, fast: a first pass over every card
                    Ai Make(int p, ulong sd) => spec == "Plus" ? new Ai(p, sd, Brain.Plus) : League.MakeAi(spec, p, sd);
                    var ais = new[] { Make(0, (ulong)seed * 7), Make(1, (ulong)seed * 13) };
                    bool trace = Environment.GetEnvironmentVariable("CPU_TRACE") == "1";
                    // CPUMISUSE: an activation of the card that resolved and changed nothing (removal with nothing to
                    // hit, a Trap into an immune monster). Same board fingerprint as audit's NOOP.
                    var before = new Dictionary<Card, string>();
                    x.OnEvent += e =>
                    {
                        if (e.Link?.Card is not { } c || c.Data != d) return;
                        if (e.Kind == EvKind.Activated && (d.Is("Continuous") || d.Is("Field") || d.Is("Equip")) && !d.IsMonster) { used++; return; }
                        if (e.Kind == EvKind.Activated) { used++; before[c] = Audit.Fp(x, c, d); }
                        else if (e.Kind == EvKind.Resolved && before.Remove(c, out var b) && b == Audit.Fp(x, c, d))
                        { wasted++; Console.WriteLine($"  WASTED {d.Name} seed {seed} turn {x.Turn} {x.Phase}: P{c.Controller} activated it, nothing changed"); }
                    };
                    for (; !x.Over && step < 1500 && (turns == 0 || x.Turn <= turns); step++) { var pd = x.Pending!; var cmd = ais[pd.Player].Decide(x);
                        if (pd.Kind is Ask.Main or Ask.Respond or Ask.Battle)
                            foreach (var g in pd.Options.Select((o, k) => (o, k)).Where(t => t.o.Card?.Data == d && t.o.Act != Act.Attack).GroupBy(t => t.o.Act + (t.o.Card!.OnField ? "" : "/" + t.o.Card.Loc)))
                            { var (seen, took) = offers.GetValueOrDefault(g.Key); offers[g.Key] = (seen + 1, took + (g.Any(t => cmd.Picks.Contains(t.k)) ? 1 : 0)); }
                        if (trace) { Console.WriteLine($"  t{x.Turn} {x.Phase} {pd} -> {string.Join(",", cmd.Picks)}"); Console.Out.Flush(); } x.Submit(cmd); }
                    if (!x.Over && step >= 1500) { bad++; Console.WriteLine($"  STALL {d.Name} seed {seed} turn {x.Turn} {x.Pending}"); }
                }
                catch (Exception e) { bad++; var b = e.GetBaseException(); Console.WriteLine($"  CRASH {d.Name} seed {seed} step {step} turn {x?.Turn} {x?.Phase}: {b.Message}"); Console.WriteLine("    " + string.Join(" | ", (b.StackTrace ?? "").Split(Environment.NewLine).Take(5).Select(l => l.Trim()))); }
            }
            Console.WriteLine($"  used {used} time(s); offers {string.Join(" ", offers.OrderBy(o => o.Key).Select(o => $"{o.Key}={o.Value.Took}/{o.Value.Seen}"))}");
            if (offers.Count == 0) Console.WriteLine($"  NOTOFFERED {d.Name}"); else foreach (var o in offers.Where(o => o.Value.Took == 0 && o.Value.Seen >= 3)) Console.WriteLine($"  IGNORED {d.Name}: {o.Key} on offer {o.Value.Seen} times, never taken");
            if (used == 0) unused.Add(d.Name);
        }
        if (unused.Count > 0) Console.WriteLine($"  never activated by the CPU ({unused.Count}): {string.Join(", ", unused)}");
        // WASTED is listed, not failed: a chain can legally leave nothing to do; read the lines.
        Console.WriteLine($"cpucheck: {cards.Count} cards, {bad} problems, {wasted} wasted activations");
        return bad == 0 ? 0 : 1;
    }
}
