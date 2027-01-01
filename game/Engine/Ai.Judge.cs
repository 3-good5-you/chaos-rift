using System.Diagnostics;

namespace PoC.Engine;

/// Judge: the rule brains know cards by name lists and by words in their text, so every card outside the lists is
/// a guess (a "destroy" spell fired into its own board, a revive aimed at the wrong monster, a trap never set off).
/// Before committing, the CPU plays its candidate answers out on re-dealt copies of the duel (Replay + Redeal: no
/// peeking) until the dust settles, and scores each board with Eval. The engine runs the real card scripts, so every
/// card in the pool is judged by what it actually does. The rule pick stays the default; another answer replaces it
/// only when it scores clearly better.
public sealed partial class Ai
{
    public int JudgeWorlds;            // re-dealt worlds per judged decision; 0 = rules only (Classic, simulations)
    public int JudgeBudgetMs = 900;    // safety cap per decision (a world cut short is dropped whole)
    const double JudgeMargin = 150;    // LP-equivalent an answer must win by to replace the rule pick
    readonly Dictionary<string, double> gains = new();   // card plays judged this turn, by option @ board
    public static Action<string>? Overruled;
    public static Action<Exception>? SimError;   // checks: an engine error inside a simulated world (the CPU shrugs it off)
    public static Action<string, double>? Used;     // a Spell/Trap the CPU used and what the judge saw it gain (Value.Uses)

    /// Report a chosen activation's gain, adding back the hold value the card gave up (so the record is the payoff).
    void Report(Opt o, double gain)
    {
        if (o is { Act: Act.Activate, Card: { } c } && !c.Data.IsMonster && !double.IsNaN(gain) && gain > double.MinValue)
            Used?.Invoke(c.Name, gain + (Board?.Hold(c) ?? 0));
    }           // diagnostics: a judged answer that replaced the rule pick

    int[]? Judge(Duel d, Prompt p)
    {
        switch (p.Kind)
        {
            case Ask.Main: return JudgeMain(d, p);
            // Ra's LP payment pays off in the Battle Phase, past what a judged world plays out: the rule decides.
            case Ask.YesNo when IsRaPay(p): return Rule(d, p);
            // Goryu for 1 Tribute leaves in the End Phase, also past where those worlds stop.
            case Ask.YesNo when p.Text.StartsWith("Tribute only"): return Rule(d, p);
            // The card put back on the Deck is drawn next turn, past those worlds too.
            case Ask.YesNo when IsRetop(p): return Rule(d, p);
            // An upkeep ("Pay 100 LP to keep Messenger of Peace?") is felt in the Battle Phases to come, past the next Main
            // prompt a judged world stops at: those worlds play on through the opponent's next turn, so a lock that holds
            // back the CPU's own attackers is weighed against the attacks it stops (user 2026-12-11: Yugi kept paying while
            // his Dark Magician could not attack).
            // A lock that holds back nobody but our own attackers: the worlds' guess at monsters still to come kept it paid for.
            case Ask.YesNo when !OldBattle && HoldsOnlyOurs(d, p): return Rule(d, p);
            case Ask.YesNo when p.Text.Contains(" to keep "):
                // The kept card is scored by what it did in those turns and the attacks it still stops, not by the flat
                // worth the board value gives any face-up Continuous card (that outweighed a monster and 500 LP won by
                // dropping it; Value.Threat sees the locks for this look only).
                return Best(d, p, Rule(d, p), Enumerable.Range(0, p.Options.Count).Select(i => new[] { i }), d.Turn + (d.TurnPlayer == me ? 2 : 1), p.Source?.Uid ?? -1);
            case Ask.Battle or Ask.Respond or Ask.YesNo or Ask.Choose:
                return Best(d, p, Rule(d, p), Enumerable.Range(0, p.Options.Count).Where(i => !Doubled(d, p.Options[i])).Select(i => new[] { i }));
            // Tributes are the cheapest monsters, in the rules' order: the worlds' noise once picked a Dark Magician over a
            // weaker monster (user 2026-11-29).
            case Ask.Pick when p.Text.StartsWith("Tribute"):
                return Rule(d, p);
            case Ask.Pick:
                var (order, n) = PickOrder(d, p);
                var pick = order.Take(n).ToArray();
                // A hostile pick the rules aimed at their cards stays on their cards: the worlds' noise once swapped in
                // our own Mirror Wall for their set Sakuretsu Armor (playtest 2026-11-20, MST).
                bool Theirs(int[] s) => s.All(i => p.Options[i].Card is not { OnField: true } c || c.Controller != me);
                var alts = PickSets(p, order, n);
                if (pick.Length > 0 && Theirs(pick) && pick.Any(i => p.Options[i].Card is { OnField: true })) alts = alts.Where(Theirs);
                // An Exodia piece the rules kept out of a discard stays out: one piece in hand scores little in the worlds'
                // board value, so their noise threw it away (Graceful Charity, user 2026-12-11).
                bool Spares(int[] s) => s.All(i => p.Options[i].Card is not { } c || !IsExodia(c) || c.Controller != me || c.OnField);
                if (!Legacy && ExodiaLive(Me(d)) && Spares(pick)) alts = alts.Where(Spares);
                return Best(d, p, pick, alts);
            default: return null;
        }
    }

    /// Main Phase: every card play (activation, Special Summon procedure, Normal Summon or Set, position change) is
    /// scored against doing nothing. The learned board value (Value.cs) prices positions: a low-ATK monster in Attack
    /// Position shows up as the opponent's damage next turn. The best play that pays is made; a play the rules chose that hurts is
    /// dropped and the rules asked again.
    int[] JudgeMain(Duel d, Prompt p)
    {
        var before = tried.ToList();
        int rule = Rule(d, p)[0];
        var plays = new List<int>();
        var seen = new HashSet<string>();
        for (int i = 0; i < p.Options.Count; i++)
            if (IsPlay(p.Options[i]) && !(p.Options[i].Card is { } nc && p.Options[i].Act == Act.Activate && (NoFoeTarget(d, nc) || OffSide(d, nc))) && seen.Add(Key(d, p.Options[i]))) plays.Add(i);
        if (plays.Count == 0) return new[] { rule };
        string board = "@" + d.StateHash();
        var todo = plays.Where(i => !gains.ContainsKey(Key(d, p.Options[i]) + board)).ToList();
        if (todo.Count > 0)
        {
            var sc = Play(d, todo.Select(i => (int[]?)new[] { i }).Prepend(null).ToList());
            if (sc == null || double.IsNaN(sc[0])) return new[] { rule };
            for (int k = 0; k < todo.Count; k++) gains[Key(d, p.Options[todo[k]]) + board] = sc[k + 1] - sc[0];
        }
        double Gain(int i) => gains.TryGetValue(Key(d, p.Options[i]) + board, out var g) && !double.IsNaN(g) ? g : double.MinValue;
        int best = plays.MaxBy(Gain);
        if (Sane(d, p, best, rule) == best && Gain(best) > JudgeMargin && (!IsPlay(p.Options[rule]) || Gain(best) > Gain(rule) + JudgeMargin))
        {
            tried.Clear(); tried.UnionWith(before);
            // Without the learned value the score can't see next turn's attacks: the summon takes the rules' position.
            if (Board == null && p.Options[best] is { Act: Act.Summon, Card: { } mon } && !IsExodia(mon)) best = SetFlips(p, Pos(p, best, WantsDefense(d, mon.Data.Atk, mon.Data.Def)));
            Mark(p.Options[best]);
            Overruled?.Invoke($"Main play {p.Options[best]} +{Gain(best):0} over {p.Options[rule]}");
            Report(p.Options[best], Gain(best));
            return new[] { best };
        }
        // A God the rules chose to summon stays summoned: three Tributes look like a loss until it swings.
        // A vetoed summon / set rules out that card in that position only, not every summon this turn; and when the
        // vetoes leave no play at all, the rules' summon / set stands (the guard rail in Sane: never "do nothing" over
        // it). User 2026-12-04: rivals ended turns with 5 cards in hand, nothing summoned or set; one noisy world's
        // verdict on one monster had blocked every other summon (`tried.Add("s")`).
        // A veto is for a play that hurts the board, not one that pays less than the card's usual payoff: the card's own
        // hold value is added back (Pot of Greed's +1 card scored below its hold value, so it sat in hand all duel:
        // user 2026-12-04). The hold value still steers which play the Judge prefers above.
        double Raw(int i) => Gain(i) + (p.Options[i] is { Act: Act.Activate, Card: { } hc } && (hc.Loc == Loc.Hand || !hc.FaceUp) ? Board?.Hold(hc) ?? 0 : 0);
        int first = rule; var preVeto = tried.ToList();
        for (int guard = 0; IsPlay(p.Options[rule]) && Raw(rule) < -JudgeMargin && !(p.Options[rule] is { Act: Act.Summon, Card: { } g } && IsGod(g))
            && !(p.Options[rule] is { Act: Act.Activate, Card: { } peek } && TakesFromHand(d, peek)) && guard < 20; guard++)
        {
            int uid = p.Options[rule].Card!.Uid;
            Overruled?.Invoke($"Main veto {p.Options[rule]} {Gain(rule):0}");
            if (p.Options[rule].Act is Act.Summon or Act.Set)
            {
                // Rule() marked the Normal Summon spent ("s") when it chose this one: open it again for the other monsters.
                // A Flip monster's Summon comes back as its Set (SetFlips), so both go (2026-12-05 review).
                tried.Remove("s"); tried.Add($"v{p.Options[rule].Act}{uid}");
                if (IsFlip(p.Options[rule].Card!)) { tried.Add($"v{Act.Summon}{uid}"); tried.Add($"v{Act.Set}{uid}"); }
                rule = Rule(d, p)[0]; continue;
            }
            if (p.Options[rule].Act is Act.ChangePos or Act.FlipSummon) { tried.Add("p" + uid); rule = Rule(d, p)[0]; continue; }
            tried.UnionWith(new[] { "a" + uid, "e" + uid, "x" + uid });
            rule = Rule(d, p)[0];
        }
        // every summon / set vetoed: the least bad of them by the Judge's own score, still not "do nothing"
        if (rule != first && !IsPlay(p.Options[rule]) && p.Options[first].Act is Act.Summon or Act.Set)
        {
            tried.Clear(); tried.UnionWith(preVeto);
            rule = plays.Where(i => p.Options[i].Act is Act.Summon or Act.Set && !(p.Options[i].Card is { } sm && WastefulTribute(d, sm))).DefaultIfEmpty(first).MaxBy(Gain);
            Mark(p.Options[rule]);
        }
        if (IsPlay(p.Options[rule])) Report(p.Options[rule], Gain(rule));
        return new[] { rule };
    }

    static bool IsPlay(Opt o) => o.Act is Act.Activate or Act.Special or Act.Summon or Act.Set or Act.ChangePos or Act.FlipSummon;

    /// Pick answers worth trying besides the rule's: each other card swapped in for the rule's last choice, the
    /// rule order at the smallest and largest allowed size, and the order reversed (the other side's cards).
    static IEnumerable<int[]> PickSets(Prompt p, List<int> order, int n)
    {
        var head = order.Take(n - 1);
        foreach (int x in order.Skip(n).Take(8)) yield return head.Append(x).ToArray();
        if (p.Min < n) yield return order.Take(p.Min).ToArray();
        if (p.Max > n) yield return order.Take(p.Max).ToArray();
        if (n > 1) yield return Enumerable.Reverse(order).Take(n).ToArray();
    }

    /// Simulate the rule answer and the alternatives; the best average replaces the rule answer only by JudgeMargin.
    int[] Best(Duel d, Prompt p, int[] rule, IEnumerable<int[]> alts, int horizon = 0, int upkeep = -1)
    {
        string SetKey(int[] s) => string.Join(";", s.Select(i => Key(d, p.Options[i])).Order());
        var cands = new List<int[]> { rule };
        var seen = new HashSet<string> { SetKey(rule) };
        foreach (var a in alts) if (seen.Add(SetKey(a))) cands.Add(a);
        if (cands.Count < 2) return rule;
        Probe?.Add(ref Probe.JudgeCands, cands.Count);
        var sc = Play(d, cands.Select(c => (int[]?)c).ToList(), horizon, upkeep);
        if (sc == null || double.IsNaN(sc[0])) return rule;
        int best = 0;
        for (int i = 1; i < cands.Count; i++) {
            // an upkeep is asked every turn: a small price never beat the margin, so the rules' answer stood for good
            double bar = p.Kind == Ask.Battle ? Bar(d, p.Options[cands[i][0]], JudgeMargin) : upkeep >= 0 && !OldBattle ? 0 : JudgeMargin;
            if (sc[i] > sc[0] + bar && (best == 0 || sc[i] > sc[best]) && !(p.Kind == Ask.Battle && DeadLoss(d, p, cands[i][0]))) best = i;
        }
        if (best > 0) Overruled?.Invoke($"{p.Kind} '{p.Text}' {Show(cands[best])} {sc[best] - sc[0]:+0} over {Show(rule)}");
        string Show(int[] s) => "[" + string.Join(", ", s.Select(i => p.Options[i])) + "]";
        int pass = cands.FindIndex(c => c.Length == 1 && p.Options[c[0]].Act == Act.Pass);
        if (p.Kind == Ask.Respond && pass >= 0 && cands[best].Length == 1) Report(p.Options[cands[best][0]], sc[best] - sc[pass]);
        return cands[best];
    }

    /// Average Eval per candidate answer over re-dealt worlds (the same worlds for each: common random numbers).
    /// A null candidate leaves the board as it is. NaN = that answer broke the engine.
    double[]? Play(Duel d, List<int[]?> cands, int horizon = 0, int upkeep = -1)
    {
        var sum = new double[cands.Count];
        var bad = new bool[cands.Count];
        var clock = Clock();
        int worlds = 0;
        int budget = Math.Min(horizon > 0 ? TimeBudgetMs : JudgeBudgetMs, DecisionBudgetMs);   // a long look gets the Seer's time
        for (int w = 0; w < JudgeWorlds && clock.ElapsedMilliseconds <= budget; w++)
        {
            ulong seed = rng.Next();
            var s = new double[cands.Count];
            bool cut = false;
            Parallel.For(0, cands.Count, Par, i =>
            {
                try
                {
                    long t = Probe != null ? AiProbe.Now() : 0;
                    var sim = d.Replay();
                    Probe?.Replay(t);
                    sim.Redeal(me, seed);
                    if (cands[i] is { } c) { sim.Submit(new Command(me, c)); if (!Settle(sim, seed, clock, horizon, budget)) { cut = true; return; } }
                    t = Probe != null ? AiProbe.Now() : 0;
                    s[i] = Eval(sim, locks: upkeep >= 0) - (upkeep >= 0 && Board != null && sim.CardByUid(upkeep) is { OnField: true, FaceUp: true } ? Board.ContPoints : 0);
                    Probe?.Eval(t);
                }
                catch (Exception e) { bad[i] = true; Overruled?.Invoke($"simulation failed: {e.InnerException?.Message ?? e.Message}"); SimError?.Invoke(e); }
            });
            if (cut) break;   // a world cut short by the budget is dropped whole
            worlds++;
            Probe?.Add(ref Probe.JudgeWorlds, 1);
            for (int i = 0; i < s.Length; i++) sum[i] += s[i];
        }
        return worlds == 0 ? null : sum.Select((v, i) => bad[i] ? double.NaN : v / worlds).ToArray();
    }

    /// Play on (Classic+ both sides) until someone is back at an open Main/Battle prompt or the turn ends; with a
    /// horizon, on until that turn starts. False = the budget ran out first.
    bool Settle(Duel sim, ulong seed, Stopwatch clock, int horizon = 0, int budget = 0)
    {
        if (budget == 0) budget = JudgeBudgetMs;
        var ais = new Ai[2];
        ais[me] = new Ai(me, seed ^ 0x51, Brain.Plus).CopyTurn(this);
        ais[1 - me] = new Ai(1 - me, seed ^ 0xA7, Brain.Plus) { Legacy = Legacy, OldBattle = OldBattle };
        int t = sim.Turn;
        long t0 = Probe != null ? AiProbe.Now() : 0;
        int steps = 0;
        for (; !sim.Over && (horizon > 0 ? sim.Turn < horizon && steps < 600 : sim.Turn == t && sim.Pending!.Kind is not (Ask.Main or Ask.Battle) && steps < 300); steps++)
        {
            if ((steps & 15) == 15 && clock.ElapsedMilliseconds > budget) return false;
            sim.Submit(ais[sim.Pending.Player].Decide(sim));
        }
        Probe?.Rollout(t0, steps);
        return true;
    }

    /// Options that can't differ in outcome (two copies of one card in hand) share a key.
    static string Key(Duel d, Opt o) => $"{o.Act}|{o.Card?.Name}|{o.Card?.Loc}|{o.Card?.Controller}|{o.Card?.FaceUp}|{o.Card?.Defense}|{(o.Card is { OnField: true } c ? d.Atk(c) : 0)}" +
        $"|{o.Target?.Name}|{o.Target?.Controller}|{(o.Target is { OnField: true } t ? d.Atk(t) : 0)}|{o.Target?.FaceUp}|{o.Arg}|{o.Text}";

    /// Record a chosen Main Phase answer the way the rules would have (stops ping-pong).
    void Mark(Opt o)
    {
        if (o.Card is not { } c) return;
        tried.Add(o.Act switch
        {
            Act.Summon or Act.Set => "s",
            Act.ChangePos or Act.FlipSummon => "p" + c.Uid,
            Act.SetSpell => "t" + c.Uid,
            Act.Special => "x" + c.Uid,
            _ => "a" + c.Uid,
        });
    }
}
