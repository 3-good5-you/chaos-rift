using System.Text.RegularExpressions;
using PoC.Engine;

namespace PoC.Check;

/// `audit [filter]`: every official card's activations tried on two staged boards (bare: nothing to hit; rich: both
/// sides have monsters, Set cards and GY cards). Each offered option is played out with fixed answers and the board
/// is compared before resolution and after. Flags: NOOP (activated, resolved, changed nothing = a missing activation
/// requirement), CRASH, and cards with nothing offered on either board (fine for triggers; listed for review).
/// Probes added by the 2026-12-03 tool review (TEST_TOOLS_REVIEW.md), counted in the exit code with CRASH: FROMHAND (a
/// Trap with no hand rule offered from the hand in any window), LPCOST (offered with half its "Pay N LP" cost), ONCEPER
/// ("once per turn" / "only activate 1" card offered again the same turn after it resolved). BANISH? (a card it moved
/// went to the GY, then was banished) is listed for review only.
static class Audit
{
    const string Neo = "Neo the Magic Swordsman", Elf = "Mystical Elf", Pot = "Pot of Greed";

    enum Where { Hand, Field, Set, Grave }

    public static int Run(string filter, bool exact = false, bool noopFails = false)
    {
        var db = CardDb.Shared;
        var cards = db.ByIdx.Values.Where(d => (Old ? !d.Modern && Scripts.Get(d) != null : d.Modern && Scripts.IsWired(d)) && !d.IsNormalMonster
                && (exact ? d.Name == filter : d.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            .GroupBy(d => d.Name).Select(g => g.First()).OrderBy(d => d.Name).Where((_, i) => i % Parts == Part).ToList();
        int noop = 0, crash = 0, silent = 0, bad = 0;
        foreach (var d in cards)
        {
            var places = d.IsMonster ? (d.IsFusion ? new[] { Where.Field, Where.Grave } : new[] { Where.Hand, Where.Field, Where.Grave })
                : d.IsTrap ? new[] { Where.Set, Where.Grave, Where.Hand } : new[] { Where.Hand, Where.Grave, Where.Set };
            bool any = false;
            var notes = new List<string>();
            bool handTrap = d.IsTrap && Scripts.Get(d)?.HandTrap == null;   // a Trap with no hand rule: never offered from the hand
            // an activation cost, not an upkeep ("During each of your Standby Phases, pay 500 LP or destroy this card")
            var cost = Regex.Split(d.Desc, @"(?<=[.;:])\s").Where(s => !Regex.IsMatch(s, "Standby Phase|or destroy", RegexOptions.IgnoreCase))
                .Select(s => Regex.Match(s, @"[Pp]ay (\d+) (Life Points|LP)")).FirstOrDefault(m => m.Success) ?? Match.Empty;
            if (Rule == "" && cost.Success && !d.IsFusion && !d.Is("Continuous") && !d.Is("Field") && !d.Is("Equip"))   // those activate free; the effect pays
                foreach (bool rich in new[] { false, true })
                    try
                    {
                        int lp = int.Parse(cost.Groups[1].Value) / 2;
                        Duel Low() => Stage(d, d.IsTrap ? Where.Set : d.IsMonster ? Where.Field : Where.Hand, rich, 3, lp);
                        if (Windows(Low, d, 3).Any()) { bad++; notes.Add($"LPCOST offered with {lp} LP ({(rich ? "rich" : "bare")})"); }
                    }
                    catch (Exception) { }   // a staging crash is reported by the main loop
            foreach (var w in places)
                foreach (bool rich in new[] { false, true })
                    foreach (int turn in new[] { 3, 2 })   // 3: our Main Phase; 2: the opponent's turn (Pot of Greed, Summon, attacks)
                    {
                        if (w == Where.Set && d.IsSpell && !d.Is("Quick-Play")) continue;
                        Duel Mk() => Stage(d, w, rich, turn);
                        List<(int step, int opt, string label)> wins;
                        try { wins = Windows(Mk, d, turn).Take(8).ToList(); }
                        catch (Exception e) { notes.Add($"CRASH stage {w}/{(rich ? "rich" : "bare")}/t{turn}: {e.GetBaseException().Message}"); crash++; continue; }
                        if (w == Where.Hand && d.IsTrap && Rule != "") continue;
                        if (w == Where.Hand && d.IsTrap)
                        {
                            if (handTrap && wins.Count > 0) { bad++; notes.Add($"FROMHAND offered from the hand: {(rich ? "rich" : "bare")}/{(turn == 3 ? "main" : "opp turn")} {wins[0].label}"); }
                            continue;
                        }
                        foreach (var (step, opt, label) in wins)
                        {
                            any = true;
                            string tag = $"{w}/{(rich ? "rich" : "bare")}/{(turn == 3 ? "main" : "opp turn")} {label}";
                            try
                            {
                                var r = Rule == "summon" && SummonsUnlocked(Mk, d, turn, label) is { } sm ? sm : Try(Mk, d, turn, step, opt);
                                if (r == "NOOP") { notes.Add(r + " " + tag); noop++; }
                                else if (r != null) { notes.Add(r + " " + tag); if (!r.StartsWith("BANISH?")) bad++; }
                                else if (Debug) notes.Add("ok " + tag);
                            }
                            catch (Exception e)
                            {
                                crash++;
                                notes.Add($"CRASH {tag}: {e.GetBaseException().Message} @ {(e.GetBaseException().StackTrace ?? "").Split((char)10).FirstOrDefault()?.Trim()}");
                            }
                        }
                    }
            bool hasAct = Scripts.Get(d) is { } sc && (sc.Run != null || sc.Proc != null || sc.IgnRun != null) && sc.On == null;
            if (!any && hasAct) { silent++; notes.Add("NEVER OFFERED (has an activated effect, no trigger)"); }
            if (notes.Count > 0)
            {
                Console.WriteLine($"{d.Name}{(Scripts.Get(d)?.Sure == true ? " [sure]" : "")}");
                foreach (var n in notes.Distinct()) Console.WriteLine("  " + n);
            }
        }
        Console.WriteLine($"audit: {cards.Count} cards, NOOP {noop}, CRASH {crash}, never offered {silent}, probe flags {bad}");
        return crash + bad + (noopFails ? noop : 0) == 0 ? 0 : 1;
    }

    /// AUDIT_RULE: every board under a rule that forbids something, to find cards that do it anyway:
    /// tribute (Mask of Restrict), summon (you cannot Special Summon: NOOP = wasted), target (their cards can't be targeted), untargeted (the text targets, no target is chosen at activation; no board change).
    static readonly string Rule = Environment.GetEnvironmentVariable("AUDIT_RULE") ?? "";
    /// AUDIT_RULE=summon: a card that pays or loses something first is no NOOP, so play the same use without the rule too:
    /// it Summons there, yet it is offered under the rule. Cards that can also do something else are for you to judge.
    static bool unlocked;
    static string? SummonsUnlocked(Func<Duel> mk, CardData d, int turn, string label)
    {
        unlocked = true;
        try
        {
            var w = Windows(mk, d, turn).FirstOrDefault(k => k.Item3 == label);
            if (w.Item3 == null) return null;
            var x = mk(); var done = new HashSet<string>(); bool chained = false, resolved = false; string? hit = null;
            for (int i = 0; i < w.Item1; i++) x.Submit(Policy(x, x.Pending!, done));
            var self = x.Pending!.Options[w.Item2].Card!;
            x.OnEvent += e =>
            {
                if (e.Kind == EvKind.Activated && e.Link?.Card == self) chained = true;
                if (chained && !resolved && e.Kind == EvKind.Summoned && e.Player == 0 && (SummonKind)e.Arg is not (SummonKind.Normal or SummonKind.Tribute or SummonKind.Flip)) hit ??= $"SUMMONS {e.Card!.Name}";
                if (e.Kind == EvKind.Resolved && e.Link?.Card == self) resolved = true;
            };
            x.Submit(new Command(0, new[] { w.Item2 }));
            for (int i = 0; i < 400 && !Stop(x, turn, true) && !resolved; i++) x.Submit(Policy(x, x.Pending!, done));
            return hit;
        }
        finally { unlocked = false; }
    }
    /// Rule boards (2026-12-23, "combos"): AUDIT_RULE=<one of these> plays every card under a rule another card makes and
    /// watches its own effect resolve: BROKE = it did what the rule forbids. A flag is a question, not a verdict (house rulings,
    /// "ignoring", effects on a player). ward: the opponent's monsters are unaffected by it; warded: ours are; safe: nothing on
    /// the field is destroyed by effects; macro: cards go to the banished pile, not the GY; muted: its effect is negated once
    /// activated; necro: Necrovalley; nosummon: no Special Summons; nosearch: Deck Lockdown; loyal: control can't change;
    /// noburn: no effect damage; nodraw: no draws; gone: everything else left the field in response.
    static readonly string[] Boards = { "ward", "warded", "safe", "macro", "muted", "necro", "nosummon", "nosearch", "loyal", "noburn", "nodraw", "gone" };

    static void Rules(Duel x, CardData d)
    {
        bool Ward(Q q, Card? c, int side) => c != null && c.Controller == side && c.Loc == Loc.Monster && x.Affecting is { } by && by != c && by.Data == d && q is Q.AffectedBySpell or Q.AffectedByTrap or Q.AffectedByMonster;
        void Out(string name, Loc loc)
        {
            var c = x.P(1).Hand.Concat(x.P(1).Deck).First(k => k.Name == name); x.P(1).Hand.Remove(c); x.P(1).Deck.Remove(c);
            x.Place(c, 1, loc); c.FaceUp = true; c.Vars["stay"] = 1;
        }
        switch (Rule)
        {
            case "ward": x.Linger(int.MaxValue, (q, c, p) => Ward(q, c, 1)); break;
            case "warded": x.Linger(int.MaxValue, (q, c, p) => Ward(q, c, 0)); break;
            case "safe": x.Linger(int.MaxValue, (q, c, p) => q == Q.DestroyByEffect && x.Destroyer?.Data == d && c != x.Destroyer); break;
            case "macro": Out("Macro Cosmos", Loc.Spell); break;
            case "necro": Out("Necrovalley", Loc.Field); break;
            case "nosearch": Out("Deck Lockdown", Loc.Spell); break;
            case "nosummon": x.Linger(int.MaxValue, (q, c, p) => q == Q.SpecialSummon); break;
            case "loyal": x.Linger(int.MaxValue, (q, c, p) => q == Q.ChangeControl); break;
            case "noburn": x.Linger(int.MaxValue, (q, c, p) => q == Q.TakeEffectDamage); break;
            case "nodraw": x.Linger(int.MaxValue, (q, c, p) => q == Q.Draw); break;
        }
    }

    static void Watch(Duel x, Card self, CardData d, Action<string> broke)
    {
        bool on = false, over = false; string? mute = null;
        int side = Rule == "ward" ? 1 : 0;
        string One(Card c) => c.Loc != Loc.Monster ? $"left to {c.Loc}" : $"side{c.Controller} {(c.FaceUp ? "up" : "down")} {(c.Defense ? "DEF" : "ATK")} {x.Atk(c)}/{x.Def(c)} L{x.Level(c)} {x.Race(c)} {x.Attr(c)} neg{x.Negated(c)} noatk{x.Forbidden(Q.Attack, c)} nopos{x.Forbidden(Q.ChangePos, c)} {string.Join(",", c.Vars.Where(v => !v.Key.StartsWith("hopt")).OrderBy(v => v.Key).Select(v => v.Key + "=" + v.Value))}";
        var was = new List<(Card C, string S)>(); var gy = new List<Card>(); bool heard = false;
        if (Rule == "muted") x.Linger(int.MaxValue, (q, c, p) => on && q == Q.Negate && c == self);
        x.OnEvent += e =>
        {
            if (!on && e.Kind == EvKind.Activated && e.Link?.Card == self)
            {
                if (Rule is "ward" or "warded") was = x.P(side).MonstersOnField.Where(m => m != self).Select(m => (m, One(m))).ToList();
                if (Rule == "gone")
                    foreach (var c in x.P(0).MonstersOnField.Concat(x.P(1).MonstersOnField).Concat(x.P(0).SpellsOnField).Concat(x.P(1).SpellsOnField).Where(c => c != self).ToList())
                    {
                        var pl = x.P(c.Controller);
                        if (c.Loc == Loc.Monster) pl.Monsters[c.Zone] = null; else if (c.Loc == Loc.Spell) pl.Spells[c.Zone] = null; else pl.FieldZone = null;
                        c.Loc = Loc.Grave; c.FaceUp = true; c.Stint++; x.P(c.Owner).Grave.Add(c); x.Seq++;
                    }
                on = true;
                if (Rule == "muted") mute = Fp(x, self, d);
                if (Rule == "necro") gy = x.P(0).Grave.Concat(x.P(1).Grave).Where(c => c != self).ToList();
                return;
            }
            if (!over && Rule == "macro" && e.Kind == EvKind.Banished && e.Cost && e.From != Loc.Grave) broke($"BROKE paid by sending {e.Card!.Name} from {e.From}, which can't reach the GY");   // costs come before the activation
            if (!on || over) return;
            if (e.Kind == EvKind.Negated && e.Card == self) heard = true;
            if (e.Kind == EvKind.Resolved && e.Link?.Card == self)
            {
                over = true;
                foreach (var (c, s) in was) if (One(c) is var now && now != s) broke($"BROKE {c.Name}: {s} -> {now}");
                foreach (var c in gy) if (c.Loc != Loc.Grave) broke($"BROKE {c.Name} went from the GY to {c.Loc}");
                if (mute != null && !heard && self.OnField && self.FaceUp && Fp(x, self, d) != mute) broke("BROKE resolved although negated");
                return;
            }
            switch (Rule)
            {
                case "safe" when e.Kind == EvKind.Destroyed && !e.Battle && e.Card != self: broke($"BROKE destroyed {e.Card!.Name}"); break;
                case "macro" when e.Kind == EvKind.ToGrave && !e.Card!.IsToken: broke($"BROKE {e.Card!.Name} reached the GY from {e.From}"); break;
                case "necro" when e.From == Loc.Grave && e.Card != self && e.Kind is EvKind.Summoned or EvKind.ToHand or EvKind.Banished: broke($"BROKE {e.Card!.Name} left the GY ({e.Kind})"); break;
                case "nosummon" when e.Kind == EvKind.Summoned && (SummonKind)e.Arg is not (SummonKind.Normal or SummonKind.Tribute or SummonKind.Flip): broke($"BROKE summoned {e.Card!.Name}"); break;
                case "nosearch" when e.From == Loc.Deck && e.Kind is EvKind.ToHand or EvKind.Summoned: broke($"BROKE {e.Card!.Name} left the Deck ({e.Kind})"); break;
                case "loyal" when e.Kind == EvKind.ControlChanged: broke($"BROKE took {e.Card!.Name}"); break;
                case "noburn" when e.Kind == EvKind.Damage && !e.Battle && e.Amount > 0: broke($"BROKE {e.Amount} damage"); break;
                case "nodraw" when e.Kind == EvKind.Drew && e.Amount > 0 && e.Arg != 1: broke("BROKE drew"); break;
            }
        };
    }

    /// AUDIT_OLD=1: the original Power of Chaos cards instead of the newer ones.
    static readonly bool Old = Environment.GetEnvironmentVariable("AUDIT_OLD") == "1";
    /// AUDIT_PART=i/n: only every n-th card, to run n processes side by side.
    static readonly int[] Share = (Environment.GetEnvironmentVariable("AUDIT_PART") ?? "0/1").Split('/').Select(int.Parse).ToArray();
    static int Part => Share[0];
    static int Parts => Share[1];
    static bool Debug => Environment.GetEnvironmentVariable("AUDIT_DEBUG") == "1";
    static bool Stop(Duel x, int turn, bool after) => x.Over || x.Pending == null || (turn == 2 ? x.Turn > 2 : after && x.Pending is { Kind: Ask.Main, Player: 0 } && x.Chain.Count == 0);

    /// Every prompt where we may use the card: our Main Phase (turn 3, first prompt) or our response windows on their turn.
    static IEnumerable<(int, int, string)> Windows(Func<Duel> mk, CardData d, int turn)
    {
        var x = mk();
        var done = new HashSet<string>();
        for (int step = 0; step < 400 && !Stop(x, turn, step > 0); step++)
        {
            var p = x.Pending!;
            if (Debug && step == 0) Console.WriteLine($"    t{turn} G0[{string.Join(",", x.P(0).Grave.Select(c => c.Name))}] {p}");
            if (p.Player == 0 && (turn == 3 ? step == 0 && p.Kind == Ask.Main : p.Kind == Ask.Respond))
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Card?.Data == d && p.Options[i].Act is Act.Activate or Act.Special)
                        yield return (step, i, $"{p.Options[i].Act}{(p.Options[i].Text is { } t ? " " + t : "")}{(turn == 2 ? $" @ {x.Phase} '{p.Text}'" : "")}");
            if (turn == 3) yield break;
            x.Submit(Policy(x, p, done));
        }
    }

    /// Replay to the window, use the card, play on: null = fine, "NOOP" = it resolved and changed nothing.
    static string? Try(Func<Duel> mk, CardData d, int turn, int step, int opt)
    {
        var x = mk();
        var done = new HashSet<string>();
        for (int i = 0; i < step; i++) x.Submit(Policy(x, x.Pending!, done));
        var o = x.Pending!.Options[opt];
        var self = o.Card!;
        string? atChain = null, resolved = null;
        var toGy = new HashSet<Card>(); Card? viaGy = null;
        x.OnEvent += e =>
        {
            if (atChain != null && resolved == null && e.Kind == EvKind.ToGrave && e.Card is { } g && g != self) toGy.Add(g);
            if (atChain != null && resolved == null && e.Kind == EvKind.Banished && e.Card is { } b && toGy.Contains(b)) viaGy ??= b;
            if (e.Kind == EvKind.Activated && e.Link?.Card == self && atChain == null) atChain = Fp(x, self, d);
            if (e.Kind == EvKind.Resolved && e.Link?.Card == self && resolved == null) resolved = Fp(x, self, d);
        };
        string? broke = null;
        if (Rule != "")
        {
            string low = (Rule == "untargeted" ? d.TcgDesc ?? d.Desc : d.Desc).ToLowerInvariant();
            x.OnEvent += e =>
            {
                if (Rule == "tribute" && low.Contains("tribut") && e.Kind == EvKind.LeftField && e.From == Loc.Monster && atChain == null && resolved == null) broke ??= $"TRIBUTE {e.Card!.Name}";
                // the text targets, the script picks at resolution: "when targeted" cards and "can't be targeted" never see it
                if (Rule == "untargeted" && e.Kind == EvKind.Activated && e.Link?.Card == self && e.Link.X.T.Count == 0 && Regex.IsMatch(low, @"(^|[.;:,●)] ?|you can |then |to )target (1|2|3|up to|any|that|the|both|a )")) broke ??= $"UNTARGETED {opt}";
                if (Rule == "target" && e.Kind == EvKind.Activated && e.Link?.Card == self && e.Link.X.T.Any(t => t.OnField && t.Controller == 1)) broke ??= "TARGET chosen";
                if (Rule == "target" && System.Text.RegularExpressions.Regex.IsMatch(low, @"(^|[^o] |: )(you can )?target ") && resolved == null && atChain != null
                    && e.Kind is EvKind.LeftField or EvKind.ControlChanged or EvKind.PositionChanged && e.Card is { } hit && hit != self && hit.Owner == 1) broke ??= $"TARGET? {hit.Name} hit ({e.Kind})";
            };
        }
        if (Array.IndexOf(Boards, Rule) >= 0) Watch(x, self, d, s => broke ??= s);
        x.Submit(new Command(0, new[] { opt }));
        for (int i = 0; i < 400 && !Stop(x, turn, true) && resolved == null; i++) x.Submit(Policy(x, x.Pending!, done));
        if (Array.IndexOf(Boards, Rule) >= 0) { Sweep.Check(x, Rule, (what, where) => broke ??= $"STATE {what} {where}"); return broke; }
        if (broke != null) return broke;
        // Normal/Quick-Play Spells, Normal/Counter Traps, monster activated effects: resolving must change something.
        bool mustDo = o.Act == Act.Activate && (d.IsMonster || !(d.Is("Continuous") || d.Is("Field") || d.Is("Equip")));
        if (Debug) Console.WriteLine($"    {d.Name} t{turn} s{step} B {atChain} A {resolved}");
        if (mustDo && atChain != null && atChain == resolved) return "NOOP";
        var text = d.Desc.ToLowerInvariant();
        if (viaGy != null && text.Contains("banish") && !text.Contains("send")) return $"BANISH? {viaGy.Name} went to the GY before it was banished";
        // Once per turn: back at our Main Phase the same turn, the card must not be offered again ("once per turn" = this
        // copy; "only activate 1 "<name>" per turn" = any copy). Only for a card whose single effect is limited.
        bool copies = Regex.IsMatch(text, $"only (activate|use) 1 \"{Regex.Escape(d.Name.ToLowerInvariant())}\"( card)? per turn");
        bool once = Regex.Matches(text, "once per turn").Count == 1 && !Regex.IsMatch(text, @"\(quick effect\)|(from|in) (the|your) (gy|graveyard)|sent to the (gy|graveyard)|each of the following|during the end phase|replace this effect");   // a second effect is the limited one
        if (turn == 3 && resolved != null && (once || copies) && (d.IsMonster || !(d.Is("Continuous") || d.Is("Field") || d.Is("Equip"))))   // their card activation is not the effect
        {
            for (int i = 0; i < 400 && !Stop(x, turn, true); i++) x.Submit(Policy(x, x.Pending!, done));
            if (x.Pending is { Kind: Ask.Main, Player: 0 } m && x.Turn == 3 && m.Options.Any(o => (copies ? o.Card?.Data == d && o.Card.Loc != Loc.Grave : o.Card == self) && o.Act == Act.Activate))
                return "ONCEPER offered again the same turn";
        }
        // TARGETGONE: a Spell/Trap left on the field tied to one monster must not stay once that monster is destroyed.
        if (turn == 3 && resolved != null && !d.IsMonster && self.OnField && self.FaceUp)
        {
            for (int i = 0; i < 400 && !Stop(x, turn, true); i++) x.Submit(Policy(x, x.Pending!, done));
            var tied = x.TiedTo(self).Append(self.EquippedTo).OfType<Card>().Where(c => c.Loc == Loc.Monster).Distinct().ToList();
            if (tied.Count == 1 && x.Pending is { Kind: Ask.Main, Player: 0 } && x.Chain.Count == 0)
            {
                var f = x.Destroy(tied[0]);   // runs at once: no prompt on a plain destroy
                if (f.IsCompleted && tied[0].Loc != Loc.Monster && self.OnField)
                    return $"TARGETGONE stayed on the field after {tied[0].Name} was destroyed";
            }
        }
        return null;
    }

    /// The opponent's turn: Pot of Greed, Normal Summon Neo, attack with everything; then end. Everything else: Answer.
    static Command Policy(Duel x, Prompt p, HashSet<string> done)
    {
        if (p.Player == 1 && p.Kind == Ask.Main)
        {
            int i = p.Options.FindIndex(o => o.Act == Act.Activate && o.Card?.Name == Pot);
            if (i < 0 || done.Contains("pot")) i = p.Options.FindIndex(o => o.Act == Act.Summon && o.Card?.Name == Neo && !done.Contains("sum"));
            if (i < 0) i = p.Options.FindIndex(o => o.Act == Act.ToBattle && !done.Contains("bp"));
            if (i >= 0)
            {
                done.Add(p.Options[i].Act switch { Act.Activate => "pot", Act.Summon => "sum", _ => "bp" });
                return new Command(1, new[] { i });
            }
        }
        if (p.Player == 1 && p.Kind == Ask.Battle)
        {
            int i = p.Options.FindIndex(o => o.Act == Act.Attack && o.Target != null);
            if (i < 0) i = p.Options.FindIndex(o => o.Act == Act.Attack);
            if (i >= 0) return new Command(1, new[] { i });
        }
        if (p.Kind == Ask.Position) { int i = p.Options.FindIndex(o => o.Text == "Attack Position"); return new Command(p.Player, new[] { Math.Max(0, i) }); }
        return Answer(p);
    }

    /// Fixed answers: the opponent passes / takes the first option; we take the first legal picks and say yes.
    static Command Answer(Prompt p)
    {
        switch (p.Kind)
        {
            case Ask.Respond: return new Command(p.Player, new[] { p.Options.Count - 1 });
            case Ask.YesNo: { int y = p.Options.FindIndex(o => o.Text == "Yes"); return new Command(p.Player, new[] { p.Player == 0 && y >= 0 ? y : Math.Max(0, p.Options.FindIndex(o => o.Text == "No")) }); }
            case Ask.Pick:
            {
                int n = Math.Min(p.Options.Count, Math.Max(p.Min, p.Player == 0 ? Math.Min(1, p.Max) : p.Min));
                return new Command(p.Player, Enumerable.Range(0, n).ToArray());
            }
            case Ask.Main:
            {
                int e = p.Options.FindIndex(o => o.Act == Act.EndTurn);
                return new Command(p.Player, new[] { e >= 0 ? e : p.Options.Count - 1 });
            }
            case Ask.Battle:
            {
                int e = p.Options.FindIndex(o => o.Act is Act.ToMain2 or Act.EndTurn);
                return new Command(p.Player, new[] { e >= 0 ? e : p.Options.Count - 1 });
            }
            default: return new Command(p.Player, new[] { 0 });
        }
    }

    static Duel Stage(CardData d, Where w, bool rich, int turn, int lp = 0)
    {
        var db = CardDb.Shared;
        var named = Support(d);
        if (Debug && w == Where.Hand && rich) Console.WriteLine("  support: " + string.Join(", ", named.Select(n => $"{n.Name} ({n.Race})")));
        var fusions = db.ByIdx.Values.Where(f => f.IsFusion && (f.Desc.Contains('"' + d.Name + '"', StringComparison.OrdinalIgnoreCase)
            || Regex.Matches(d.Desc, "\"([^\"]+)\"").Any(m => m.Groups[1].Value == f.Name))).Take(4).ToList();
        var s = new DuelSetup { Seed = 5, Classic = false, Shuffle = false };
        // P0 hand: the card (unless it's a Fusion), Neo, Elf, Pot, one named card; then named cards and fillers in the Deck.
        var p0 = new List<int>();
        if (!d.IsFusion) p0.Add(d.Idx);
        p0.AddRange(new[] { Neo, Elf, Pot }.Select(n => db.Named(n).Idx));
        foreach (var n in named) p0.Add(n.Idx);
        p0.AddRange(new[] { Neo, Elf, Neo, Elf, Pot }.Select(n => db.Named(n).Idx));
        foreach (var n in named) p0.Add(n.Idx);
        foreach (var n in named) p0.Add(n.Idx);   // 3 of each: hand, field, GY / Deck
        if (!d.IsFusion) { p0.Add(d.Idx); p0.Add(d.Idx); }   // more copies in the Deck: cards that search / limit themselves
        while (p0.Count < 40) p0.Add(db.Named(p0.Count % 2 == 0 ? Neo : Elf).Idx);
        s.Main[0].AddRange(p0);
        if (Rule is "macro" or "necro" or "nosearch") s.Main[1].Add(db.Named(Rule == "macro" ? "Macro Cosmos" : Rule == "necro" ? "Necrovalley" : "Deck Lockdown").Idx);
        s.Main[1].AddRange(Enumerable.Range(0, 40).Select(i => db.Named(i % 3 == 2 ? Pot : i % 2 == 0 ? Neo : Elf).Idx));
        s.Extra[0].AddRange(fusions.Select(f => f.Idx).Append(d.IsFusion ? d.Idx : -1).Where(i => i >= 0).Distinct());
        var x = new Duel(s);
        var me = x.P(0); var them = x.P(1);
        Card From(Player pl, string name) => pl.Hand.Concat(pl.Deck).Concat(pl.Extra).First(c => c.Name == name);
        void ToGy(Player pl, Card c) { pl.Hand.Remove(c); pl.Deck.Remove(c); pl.Extra.Remove(c); c.Loc = Loc.Grave; pl.Grave.Add(c); }
        var self = d.IsFusion ? me.Extra.First(c => c.Data == d) : From(me, d.Name);
        switch (w)
        {
            case Where.Field: me.Hand.Remove(self); me.Extra.Remove(self); x.Place(self, 0, Loc.Monster); self.FaceUp = true; self.Defense = false; self.SummonTurn = 0; break;
            case Where.Set: me.Hand.Remove(self); x.Place(self, 0, Loc.Spell); self.FaceUp = false; self.SetTurn = 0; break;
            case Where.Grave: ToGy(me, self); break;
        }
        if (rich)
        {
            foreach (var (n, set) in new[] { (Neo, false), (Neo, false), (Elf, true) })
            { var c = them.Deck.First(c => c.Name == n); them.Deck.Remove(c); x.Place(c, 1, Loc.Monster); c.FaceUp = !set; c.Defense = set; c.SummonTurn = 0; }
            for (int i = 0; i < 2; i++) { var c = them.Deck.First(c => c.Name == Pot); them.Deck.Remove(c); x.Place(c, 1, Loc.Spell); c.FaceUp = false; c.SetTurn = 0; }
            foreach (var n in new[] { Neo, Elf, Pot }) ToGy(them, them.Deck.First(c => c.Name == n));
            // Our field: up to 2 supporting monsters face-up (else Neo), a face-down Elf, and named Field / Continuous Spells face-up.
            var mons = named.Where(n => n.IsMonster && !n.IsFusion).Select(n => n.Name).Take(2).ToList();
            while (mons.Count < 2) mons.Add(Neo);
            foreach (var n in mons) if (me.Deck.FirstOrDefault(c => c.Name == n) is { } c) { me.Deck.Remove(c); x.Place(c, 0, Loc.Monster); c.FaceUp = true; c.SummonTurn = 0; }
            { var c = me.Deck.First(c => c.Name == Elf); me.Deck.Remove(c); x.Place(c, 0, Loc.Monster); c.FaceUp = false; c.Defense = true; c.SummonTurn = 0; }
            foreach (var n in named.Where(n => n.IsSpell && (n.Is("Field") || n.Is("Continuous"))).Take(2))
                if (me.Deck.FirstOrDefault(c => c.Name == n.Name) is { } c) { me.Deck.Remove(c); if (x.Place(c, 0, n.Is("Field") ? Loc.Field : Loc.Spell)) c.FaceUp = true; else me.Deck.Add(c); }
            foreach (var n in new[] { Neo, Elf, Pot }) ToGy(me, me.Deck.First(c => c.Name == n));
            foreach (var n in named.Take(2)) if (me.Deck.FirstOrDefault(c => c.Name == n.Name) is { } c) ToGy(me, c);
        }
        if (Rule == "tribute") x.Linger(int.MaxValue, (q, c, p) => q == Q.Tribute);
        if (Rule == "summon" && !unlocked) x.Linger(int.MaxValue, (q, c, p) => q == Q.SpecialSummon && p == 0);
        if (Rule == "target") x.Linger(int.MaxValue, (q, c, p) => q == Q.Target && c != null && c.OnField && c.Controller == 1);
        Rules(x, d);
        if (lp > 0) me.Lp = lp;   // before the Main Phase builds its options
        // Pass to turn 2 (their Main Phase) or 3 (ours, our monsters can attack): options are then built from the staged board.
        for (int i = 0; i < 200 && !x.Over && x.Pending is { } p && !(p.Kind == Ask.Main && p.Player == (turn == 3 ? 0 : 1) && x.Turn == turn); i++)
            x.Submit(Answer(p));
        return x;
    }

    /// Cards that make it usable: the cards its text names, its family, and vanilla monsters of the Types/Attributes it mentions.
    internal static List<CardData> Support(CardData d)
    {
        var db = CardDb.Shared;
        var l = Regex.Matches(d.Desc, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct()
            .Where(n => db.ByName.ContainsKey(n)).Select(n => db.ByName[n][0]).ToList();
        l.AddRange(Families.Related(d).Where(r => r.Modern || r.IsMonster).Take(6));
        foreach (var race in new[] { "Beast-Warrior", "Winged Beast", "Sea Serpent", "Dragon", "Spellcaster", "Zombie", "Warrior", "Beast", "Fiend", "Fairy", "Insect", "Dinosaur", "Reptile", "Fish", "Aqua", "Pyro", "Thunder", "Rock", "Plant", "Machine" })
            if (Regex.IsMatch(d.Desc, race + "(-Type)? (monster|Fusion|Normal|Effect)"))
            {
                l.AddRange(db.ByIdx.Values.Where(c => c.IsNormalMonster && c.Race == race && c.Level <= 4 && !c.Modern).Take(1));
                l.AddRange(db.ByIdx.Values.Where(c => c.IsNormalMonster && c.Race == race && c.Level >= 5 && !c.Modern).Take(1));
                break;
            }
        foreach (var attr in new[] { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" })
            if (Regex.IsMatch(d.Desc, attr + " monster"))
                l.AddRange(db.ByIdx.Values.Where(c => c.IsNormalMonster && c.Attribute == attr && c.Level <= 4 && !c.Modern).Take(1));
        return l.Where(c => c.Name != d.Name && !c.IsFusion).GroupBy(c => c.Name).Select(g => g.First()).Take(8).ToList();
    }

    internal static string Fp(Duel x, Card self, CardData d)
    {
        var sb = new System.Text.StringBuilder();
        string C(Card c) => c == self && !d.IsMonster ? "" : $"{c.Name}:{(c.FaceUp ? 1 : 0)}{(c.Defense ? 1 : 0)}{x.Atk(c)}/{x.Def(c)}/{c.Controller}/{string.Join(",", c.Vars.Where(v => !v.Key.StartsWith("hopt")).Select(v => v.Key + "=" + v.Value))}";
        for (int p = 0; p < 2; p++)
        {
            var pl = x.P(p);
            sb.Append($"|{pl.Lp}|X{pl.ExtraSummons}|K{string.Join(",", pl.Deck.Select(c => c.Uid))}|H{string.Join(",", pl.Hand.Where(c => c != self).Select(c => c.Name).OrderBy(n => n))}|D{pl.Deck.Count}|E{pl.Extra.Count}");
            sb.Append($"|G{string.Join(",", pl.Grave.Where(c => c != self).Select(c => c.Name).OrderBy(n => n))}|B{string.Join(",", pl.Banished.Where(c => c != self).Select(c => c.Name))}");
            foreach (var c in pl.Monsters) sb.Append(c == null ? "|-" : "|" + C(c));
            foreach (var c in pl.Spells) sb.Append(c == null ? "|-" : "|" + C(c));
            sb.Append("|F" + (pl.FieldZone is { } f ? C(f) : "-"));
        }
        sb.Append("|T" + string.Join(",", x.TurnFlags.OrderBy(t => t)) + "|BF" + string.Join(",", x.BattleFlags.OrderBy(t => t)) + "|AN" + x.AttackNegated);
        sb.Append("|LV" + string.Join(",", x.P(0).Hand.Concat(x.P(1).Hand).Where(c => c.Data.IsMonster).Select(c => x.Level(c))));
        sb.Append($"|S{self.Loc}{self.EquippedTo?.Uid}:{string.Join(",", self.Vars.Where(v => !v.Key.StartsWith("hopt") && !v.Key.StartsWith("used")).Select(v => v.Key + "=" + v.Value))}|W{x.LingerCount}");
        sb.Append("|L" + string.Join(",", x.Flags.Where(f => !f.Key.StartsWith("hopt") && !f.Key.StartsWith("paid")).OrderBy(f => f.Key).Select(f => f.Key + "=" + f.Value)));
        return sb.ToString();
    }
}
