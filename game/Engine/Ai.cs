using System.Text.Json;

namespace PoC.Engine;

/// The original CPU opponent (remake/data/ai.json, decoded from yugi_pc.exe), answering engine prompts.
/// A rule script with no look-ahead: each turn walks fixed stages (first-use cards, summon/effects/spells,
/// positions, battle if profitable, Main 2, set traps), responds with the first set trap whose approval rule
/// passes, and picks targets/tributes by fixed priorities.
public enum Brain { Classic, Plus, Seer }

public sealed partial class Ai
{
    readonly int me;
    public readonly Brain Brain;
    readonly Rng rng;
    int turn = -1;
    readonly HashSet<string> tried = new();   // actions taken this turn (stops ping-pong, e.g. position changes)

    static Lists? lists;
    sealed class Lists
    {
        public string[] First = Array.Empty<string>(), Spells = Array.Empty<string>(), Equips = Array.Empty<string>(),
            MonsterEffects = Array.Empty<string>(), HighValue = Array.Empty<string>(), Always = Array.Empty<string>();
    }

    public Ai(int player, ulong seed, Brain brain = Brain.Classic)
    {
        me = player;
        Brain = brain;
        rng = new Rng(seed);
        lists ??= Load();
    }

    static Lists Load()
    {
        using var s = typeof(Ai).Assembly.GetManifestResourceStream("ai.json") ?? throw new FileNotFoundException("ai.json");
        using var d = JsonDocument.Parse(s);
        var l = d.RootElement.GetProperty("lists");
        string[] Names(string prefix) => l.EnumerateObject().First(p => p.Name.StartsWith(prefix)).Value.EnumerateArray().Select(x => x.GetProperty("name").GetString()!).ToArray();
        return new Lists
        {
            First = Names("stage1_first_use"), Spells = Names("spell_activation_order"), Equips = Names("equip_order"),
            MonsterEffects = Names("monster_effects"), HighValue = Names("high_value"),
            Always = d.RootElement.GetProperty("responses").EnumerateObject().First(p => p.Name.StartsWith("approval_rules")).Value.GetProperty("always").EnumerateArray().Select(x => x.GetString()!).ToArray(),
        };
    }

    // ---------------------------------------------------------------- entry

    /// The look-ahead's time, shared by its stages (Seer search, combo lines, Judge) instead of each having its own, and
    /// a cap per turn: past it the rest of the turn is played by the rules (2026-12-17: late in a long duel the stages'
    /// budgets added up per decision and the decisions per turn, and a phone waited tens of seconds).
    public int DecisionBudgetMs = 2500, TurnBudgetMs = 6000;
    System.Diagnostics.Stopwatch decisionClock = new();
    long turnThinkMs;
    System.Diagnostics.Stopwatch Clock() => decisionClock;

    /// Diagnostics (AiProbe.cs): null = off. ProbeRoot marks the AI whose decisions are rows (not rollout AIs).
    public static AiProbe? Probe;
    public bool ProbeRoot;

    public Command Decide(Duel d)
    {
        var p = d.Pending ?? throw new InvalidOperationException("No prompt");
        var probe = ProbeRoot ? Probe : null;
        var snap = probe?.Begin() ?? default;
        try
        {
            if (d.Turn != turn) { turn = d.Turn; tried.Clear(); gains.Clear(); turnThinkMs = 0; }
            if (turnThinkMs >= TurnBudgetMs && (Brain == Brain.Seer || JudgeWorlds > 0)) return new Command(me, Rule(d, p));
            decisionClock.Restart();
            try { return DecideCore(d, p); }
            finally { turnThinkMs += decisionClock.ElapsedMilliseconds; }
        }
        finally { probe?.End(snap, d, p); }
    }

    Command DecideCore(Duel d, Prompt p)
    {
        // An open field is attacked (every brain; playtest 2026-11-09: the look-ahead talked itself out of free direct
        // attacks and the duel stalled). Once the rules have nothing left to play before battle, they decide.
        if ((Brain == Brain.Seer || JudgeWorlds > 0) && !Opp(d).MonstersOnField.Any() && (p.Kind == Ask.Battle || p.Kind == Ask.Main && d.Phase == Phase.Main1))
        {
            // Only asking: the rules' per-turn memory must not keep a play this look did not make (playtest 2026-11-12:
            // the summon / trap was marked done here, then never made - the CPU sat on its hand facing an empty field).
            var keep = tried.ToList();
            var open = Rule(d, p);
            if (p.Options[open[0]] is { Act: Act.ToBattle } or { Act: Act.Attack, Target: null } || p.Kind == Ask.Battle && p.Options[open[0]].Act == Act.Activate) return new Command(me, open);
            tried.Clear(); tried.UnionWith(keep);
        }
        if (Brain == Brain.Seer && Search(d, p) is int best && !SummonsExodia(p, best) && !ThrowsPieces(d, p, best)) return new Command(me, new[] { SetFlips(p, best) });
        if (JudgeWorlds > 0 && Judge(d, p) is int[] judged && !(judged.Length == 1 && (SummonsExodia(p, judged[0]) || ThrowsPieces(d, p, judged[0])))) return new Command(me, judged);
        return new Command(me, Rule(d, p));
    }

    /// The rule brain's answer (Classic / Classic+), no simulation.
    int[] Rule(Duel d, Prompt p)
    {
        int pick = p.Kind switch
        {
            Ask.Main => Main(d, p),
            Ask.Battle => Battle(d, p),
            Ask.Respond => Respond(d, p),
            Ask.Position => Position(d, p),
            Ask.YesNo => BadTrade(d, p) || !RetopPays(d, p) || IsRaPay(p) && !RaPays(d, Others(d, p.Source!)) || IsSphereSide(p) || !KeepPays(d, p) || p.Text.StartsWith("Tribute only") || p.Text.StartsWith("Tribute all your monsters") && !VoltanisPays(d) ? 1 : 0,   // Goryu for 1 Tribute is gone in the End Phase: a body for a body, keep the 2900 one
            Ask.Pick => -1,
            Ask.Choose when p.Source is { } decl && d.S(decl)?.DeclaresTheirs == true => Theirs(d, p),
            _ => 0,
        };
        if (p.Kind == Ask.Pick) return PickCards(d, p);
        if (pick < 0 || pick >= p.Options.Count) pick = p.Options.Count - 1;
        return new[] { SetFlips(p, pick) };
    }

    /// Guard rails on the look-ahead (playtest 2026-11-12). Its simulated worlds talked it out of plain good plays:
    /// it ended turns with a monster or a Trap still in hand, held a 2500 ATK monster back from monsters it beats,
    /// turned a 2600 DEF wall to its 100 ATK, and hid an attacker in Defense. The look-ahead may pick a different
    /// play, never "do nothing" over the rules' summon / set / attack, and never those two position changes.
    int Sane(Duel d, Prompt p, int pick, int rule)
    {
        if (pick == rule || pick < 0 || pick >= p.Options.Count) return pick;
        var o = p.Options[pick];
        // A Spell it could activate right now is not Set to be flipped a moment later (user 2026-11-29): only a Trap or a
        // Quick-Play is worth holding face-down.
        if (o is { Act: Act.SetSpell, Card: { } sp } && sp.Data.IsSpell && !sp.Data.Is("Quick-Play") && p.Options.Any(x => x.Act == Act.Activate && x.Card == sp)) return rule;
        // A card out of their hand is played before moving on: the look-ahead deals that hand anew, so it sees nothing gone (The Forceful Sentry, 2026-12-31)
        if (o.Act is Act.EndTurn or Act.ToMain2 or Act.ToBattle && p.Options[rule] is { Act: Act.Activate, Card: { } peek } && TakesFromHand(d, peek)) return rule;
        // No Tribute Summon that spends a monster as good as the one it brings (user 2026-11-29: Dark Magician Tributed
        // for Summoned Skull / Dark Magician Girl / another Dark Magician).
        if (o is { Act: Act.Summon or Act.Set, Card: { } big } && WastefulTribute(d, big)) return rule;
        if (o.Act is Act.EndTurn or Act.ToMain2)
        {
            if (p.Options[rule].Act is Act.Summon or Act.Set or Act.SetSpell or Act.Special or Act.FlipSummon or Act.Attack or Act.ToBattle) return rule;
            // Ending the turn instead of a card the rules would play is the look-ahead's call, but not when it also
            // throws away a Battle Phase the rules' count says pays (two 2500s left idle facing three Set cards).
            int toBattle = Find(p, x => x.Act == Act.ToBattle);
            if (p.Kind == Ask.Main && d.Phase == Phase.Main1 && toBattle >= 0
                && Score(d, Me(d).MonstersOnField.Where(m => m.FaceUp && !m.Defense && d.CanAttack(m)).Select(d.Atk).ToList()) > 0) return toBattle;
        }
        if (o is { Act: Act.ChangePos, Card: { FaceUp: true } c })
        {
            if (c.Defense && WantsDefense(d, d.Atk(c), d.Def(c))) return rule;
            if (!c.Defense && d.Phase == Phase.Main1 && d.Turn > 1 && d.CanAttack(c) && Opp(d).MonstersOnField.Any(t => Beats(d, d.Atk(c), t))) return rule;
        }
        return pick;
    }

    /// A Tribute Summon whose Tributes (the cheapest ones, as the tribute pick takes them) include a monster of the same
    /// or a higher Level, or one with as much ATK/DEF as the new monster brings, with no reason to spend it. Gods have their
    /// own rules (GodWorth). Reasons that make it fine: the Tribute is locked (can't attack, Spellbinding Circle and the like,
    /// effect negated), it has an effect of its own when it goes to the GY or is Tributed (Sangan, Witch), the new monster
    /// uses it (names it, "Tribute Summoned" effects: Dark Magician into Dark Magician Girl), or a vanilla becomes an effect.
    public bool WastefulTribute(Duel d, Card c)
    {
        if (c.Loc != Loc.Hand || IsGod(c)) return false;
        int need = d.TributesFor(c);
        if (need <= 0) return false;
        if (d.S(c)?.HitsOwnField == true && !Opp(d).FieldCards.Any()) return true;   // Caius / Raiza would only remove our own card, or themselves
        int stat = Math.Max(c.Data.Atk, c.Data.Def);
        string nd = c.Data.Desc.ToLowerInvariant();
        bool usesTribute = nd.Contains("tribute summon") || nd.Contains("tributed for") || nd.Contains("monsters tributed") || nd.Contains("monster tributed");
        int Stat(Card t) => t.FaceUp ? Math.Max(d.Atk(t), d.Def(t)) : Math.Max(t.Data.Atk, t.Data.Def);
        bool Reason(Card t)
        {
            if (usesTribute || c.Data.Desc.Contains($"\"{t.Name}\"")) return true;
            if (t.FaceUp && ((d.Forbidden(Q.Attack, t) || t.Var("noattack") >= d.Turn) && !d.Forbidden(Q.Attack, c)   // a field-wide lock (Gravity Bind) holds the new one too
                || d.Negated(t) && t.Data.IsEffect || d.FieldCards.Any(f => f.FaceUp && f.Controller != me && f.Var("target") == t.Uid + 1))) return true;
            string td = t.Data.Desc.ToLowerInvariant();
            if (td.Contains("this card is sent to the graveyard") || td.Contains("this card is sent to the gy") || td.Contains("this card is tributed")
                || td.Contains("this card is sent from the field to the")) return true;
            return c.Data.IsEffect && t.IsNormal();
        }
        return (Heavy(d, c) ?? d.SummonTributes(me, c).OrderBy(TributeValue(d)).Take(need))
            .Any(t => !t.IsToken && t.Controller == me && t.Owner == me && (d.Level(t) >= c.Data.Level || Stat(t) >= stat) && !Reason(t));
    }

    /// The Tributes to use for `c` when one of ours counts as 2 for it (a Dinosaur for Super-Ancient Dinobeast, Double
    /// Coston...): that one alone when it is enough. Null: every Tribute counts once, or they don't suffice.
    List<Card>? Heavy(Duel d, Card c)
    {
        int need = d.TributesFor(c);
        if (need < 2) return null;
        var pool = d.SummonTributes(me, c).Where(m => !IsGod(m)).OrderBy(TributeValue(d)).ToList();
        if (pool.All(m => d.TributeWeight(m, c) < 2)) return null;
        if (pool.FirstOrDefault(m => d.TributeWeight(m, c) >= need) is { } one) return new() { one };
        var l = new List<Card>();
        foreach (var m in pool.OrderByDescending(m => d.TributeWeight(m, c))) if (l.Sum(t => d.TributeWeight(t, c)) < need) l.Add(m);
        return l.Sum(t => d.TributeWeight(t, c)) >= need ? l : null;
    }

    static bool IsFlip(Card c) => c.Data.Desc.StartsWith("FLIP");
    /// Exodia pieces are a win condition in hand, never field material (every brain).
    static bool IsExodia(Card c) => Duel.Exodia.Contains(c.Name);

    /// Exodia is still on for this side: all five pieces in hand or deck (long-term plan, user 2026-11-16). An Exodia
    /// Necross deck wants the pieces in the Graveyard instead: no such plan there.
    static bool ExodiaLive(Player p) => Duel.Exodia.All(n => p.Hand.Any(c => c.Name == n) || p.Deck.Any(c => c.Name == n))
        && !p.Hand.Concat(p.Deck).Any(c => c.Name is "Exodia Necross" or "Contract with Exodia");
    /// The look-ahead brains see a 1000 ATK body; the pieces win in hand, so their Summons are vetoed (the rule brain decides).
    static bool SummonsExodia(Prompt p, int i) => p.Kind == Ask.Main && i >= 0 && i < p.Options.Count && p.Options[i] is { Act: Act.Summon or Act.Set, Card: { } c } && IsExodia(c);

    /// The Exodia plan is live: a card that throws the whole hand away (Morphing Jar's flip, Card Destruction) while a
    /// piece is in it, or mills the deck the missing pieces are in (Card Trooper), loses the plan for good. User 2026-12-11
    /// (Yugi's EASY Exodia deck): pieces went to the GY this way, then the CPU drew a dead plan until its deck ran out.
    /// Every brain; the look-ahead's worlds rarely reach the flip, and its board value can't see a piece in the GY.
    /// `later`: a FLIP monster Set now wipes the hand whenever it is flipped (an attack on it), pieces drawn by then or not.
    bool WipesPieces(Duel d, Card c, bool later = false) => !Legacy && (later || Me(d).Hand.Any(IsExodia)) && ExodiaLive(Me(d))
        && Has(c.Data.Desc.ToLowerInvariant(), "discard their entire hand", "discard your entire hand", "discards their entire hand", "discard all cards in", "send all cards in their hand", "shuffle their hand", "entire hand into");
    bool MillsPieces(Duel d, Card c) => !Legacy && ExodiaLive(Me(d)) && Has(c.Data.Desc.ToLowerInvariant(), "top of your deck to the gy", "top of your deck to the graveyard");   // random mills, not a picked card (Foolish Burial)
    /// A Main Phase answer that plays such a card: the monster Summoned / Set / Flipped, or the card's effect used.
    bool ThrowsPieces(Duel d, Prompt p, int i) => p.Kind == Ask.Main && i >= 0 && i < p.Options.Count && p.Options[i] switch
    {
        { Act: Act.Summon or Act.Set, Card: { } c } => WipesPieces(d, c, later: true),
        { Act: Act.FlipSummon, Card: { } c } => WipesPieces(d, c),
        { Act: Act.Activate, Card: { } c } => WipesPieces(d, c) || MillsPieces(d, c),
        _ => false,
    };

    /// A FLIP monster Normal Summoned face-up throws its effect away: Set it instead (every brain).
    static int SetFlips(Prompt p, int i)
    {
        if (p.Kind != Ask.Main || p.Options[i] is not { Act: Act.Summon, Card: { } c } || !IsFlip(c)) return i;
        int set = Find(p, o => o.Act == Act.Set && o.Card == c);
        return set >= 0 ? set : i;
    }

    // ---------------------------------------------------------------- helpers

    Player Me(Duel d) => d.P(me);
    Player Opp(Duel d) => d.P(1 - me);
    static int Find(Prompt p, Func<Opt, bool> f) => p.Options.FindIndex(o => f(o));
    int Take(Prompt p, int i, string key) { if (i >= 0) tried.Add(key); return i; }
    bool Done(string key) => tried.Contains(key);

    /// What the CPU believes a monster's guard is. Face-down DEF is underestimated early (original quirk).
    int Guard(Duel d, Card c)
    {
        if (!c.FaceUp)
        {
            // Classic+ doesn't look under the card: a Set monster is guessed at a typical Set DEF.
            if (Brain != Brain.Classic && !Legacy) return SetGuess;
            return d.Turn < 15 ? c.Data.Def * (d.Turn + 5) / 20 : c.Data.Def;
        }
        return c.Defense ? d.Def(c) : d.Atk(c);
    }

    /// `atk` gets that monster off the field in battle: more than its guard, and not a face-up Defense Position monster that
    /// battle can't destroy (user 2026-12-19: every attacker hit Marshmallon each turn, for nothing).
    bool Beats(Duel d, int atk, Card t) => atk > Guard(d, t) && !Walled(d, t);

    /// An attack (by `a`; null = anyone without piercing) into this monster changes nothing: it is face-up in Defense
    /// Position and battle can't destroy it. A Set one isn't known yet; in Attack Position it still takes the damage.
    bool Walled(Duel d, Card t, Card? a = null) => !OldBattle && t is { FaceUp: true, Defense: true } && (a == null || !d.Pierces(a)) && d.BattleProof(a, t)
        && !(a != null ? Removes(d, a, t) : Me(d).MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.CanAttack(m) && Removes(d, m, t)));

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> removal = new();
    /// The sentence by which a monster gets rid of what it battles with its own effect, not the battle (Drillroid, Neo-Spacian
    /// Grand Mole, D.D. Warrior Lady), lower case; "" = none.
    static string Removal(Card a) => removal.GetOrAdd(a.Name, _ => System.Text.RegularExpressions.Regex.Split(a.Data.Desc.ToLowerInvariant(), @"(?<=\.)\s")
        .FirstOrDefault(s => System.Text.RegularExpressions.Regex.IsMatch(s, @"\b(battles|battled|attacks|attacked)\b") && System.Text.RegularExpressions.Regex.IsMatch(s, @"\b(destroy|return|banish)\b")
            && System.Text.RegularExpressions.Regex.IsMatch(s, @"(that|the|opponent's) (opponent's )?monster") && !s.Contains("destroyed by battle")) ?? "");

    /// `a` gets the face-up `t` off the field by that effect, its conditions on `t` met: a Type ("a Fiend or Zombie-Type"), a
    /// Level ("Level 3 or lower"), a DEF ("DEF 2000 or more"). An effect the card only has beside others (The Six Samurai -
    /// Zanji: "You must control...") is not counted on.
    static bool Removes(Duel d, Card a, Card t)
    {
        if (Removal(a) is not { Length: > 0 } s || s.Contains("face-down") || Has(a.Data.Desc.ToLowerInvariant(), "control another", "must control") || d.Negated(a)) return false;
        int Num(string pattern) => System.Text.RegularExpressions.Regex.Match(s, pattern) is { Success: true } m ? int.Parse(m.Groups[1].Value) : -1;
        return (t.Defense || !s.Contains("defense position")) && (!s.Contains("-type") || s.Contains(d.Race(t).ToLowerInvariant()))
            && (Num(@"level (\d+) or lower") is var lv && (lv < 0 || d.Level(t) <= lv)) && d.Def(t) >= Num(@"def (\d+) or more")
            && !Immune(d, t, a, s.Contains("destroy"));
    }

    /// ...and before damage is dealt, so the battle itself costs nothing (Drillroid; not D.D. Warrior Lady).
    static bool RemovesFirst(Duel d, Card a, Card t) => Removes(d, a, t) && !Has(Removal(a), "after damage", "end of the damage step");

    /// What attacking a Set monster could cost: the DEF of a common wall, not SetGuess. The duel isn't staked on it,
    /// unless the attacks in sight win it this turn.
    const int SetWall = 2000;
    bool StakesDuel(Duel d, Card a, Card t) => !OldBattle && !t.FaceUp && SetWall - d.Atk(a) >= Me(d).Lp && !d.Allowed(Q.NoBattleDamageToController, a)
        && Score(d, Me(d).MonstersOnField.Where(m => m.FaceUp && !m.Defense && d.CanAttack(m)).Select(d.Atk).ToList()) / 10 < Opp(d).Lp;

    /// An attack the rules' ATK comparison likes and the Damage Step doesn't: a face-up Mirror Wall halves the attacker, or the
    /// damage comes back (Amazoness Swords Woman) and it is all the LP we have (2026-12-19 review).
    bool Backfires(Duel d, Card a, Card t)
    {
        if (OldBattle) return false;
        if (!t.FaceUp) return StakesDuel(d, a, t);
        if (RemovesFirst(d, a, t)) return false;
        var (atk, guard) = d.BattleNumbers(a, t);
        return atk <= guard && !Removes(d, a, t) || d.BattleLoss(a, t) >= Me(d).Lp - d.AttackPrice(a);
    }

    /// The LP an attack costs (Dark Elf 1000, a Toon 500, Toll 500 for anyone) are worth paying (user 2026-12-28: the CPU attacked
    /// with Dark Elf at any price, down to its last 1000 LP). Always when the attack wins the duel; never with the LP it needs to
    /// live, nor for less than it takes off them. `t` null = a direct attack.
    bool WorthPrice(Duel d, Card a, Card? t)
    {
        if (OldBattle || d.AttackPrice(a) is not (> 0 and var price)) return true;
        int left = Me(d).Lp - price, atk = d.Atk(a);
        if (left <= 0) return false;   // paid first: the duel is lost before the damage
        int guard = t == null ? 0 : Guard(d, t);
        if (t is { FaceUp: true }) (atk, guard) = d.BattleNumbers(a, t);
        int dmg = t == null || t is { FaceUp: true, Defense: false } || t.FaceUp && d.Pierces(a) ? Math.Max(0, atk - guard) : 0;
        if (dmg >= Opp(d).Lp) return true;
        if (left < 2 * price) return false;
        // what can hit back, once one of theirs gets over our weakest monster
        bool falls = t != null && !(t.FaceUp && d.BattleProof(a, t));
        var foes = Opp(d).MonstersOnField.Where(m => m.FaceUp && !(falls && m == t)).Select(d.Atk).ToList();
        if (foes.Any(f => f > Me(d).MonstersOnField.Min(m => Guard(d, m))) && foes.Sum() >= left) return false;
        // a monster gone is worth what the board score gives it (Eval)
        int body = falls ? 500 + (t!.FaceUp ? Math.Max(d.Atk(t), d.Def(t)) : SetGuess) / 2 : 0;
        return dmg + body > price;
    }

    /// The Type / Attribute most of the opponent's face-up monsters have (else those in their GY), of the ones offered.
    int Theirs(Duel d, Prompt p)
    {
        var l = Opp(d).MonstersOnField.Where(m => m.FaceUp).ToList();
        if (l.Count == 0) l = Opp(d).Grave.Where(c => c.Data.IsMonster).ToList();
        var mine = p.Source!.Data.Desc.Contains("destroy all", StringComparison.OrdinalIgnoreCase) ? Me(d).MonstersOnField.Where(m => m.FaceUp).ToList() : new();   // Tribe-Infecting Virus hits them too
        int Count(List<Card> of, string t) => of.Count(m => d.Race(m) == t || d.IsAttr(m, t));
        return Enumerable.Range(0, p.Options.Count).MaxBy(i => 10 * Count(l, p.Options[i].Text ?? "") - 9 * Count(mine, p.Options[i].Text ?? ""));
    }

    /// Voltanis for all our monsters: he and what he destroys are worth as many cards, or he is stronger than what was there.
    bool VoltanisPays(Duel d)
    {
        var mine = Me(d).MonstersOnField.ToList();
        int hit = Math.Min(mine.Count(m => m.FaceUp ? d.Race(m) == "Fairy" : m.Data.Race == "Fairy"), Opp(d).FieldCards.Count());
        return hit > 0 ? hit + 1 >= mine.Count : mine.Sum(m => m.FaceUp ? d.Atk(m) : m.Data.Atk) < 2800;
    }

    /// "Pay 700 LP to keep Imperial Order?", the rules' answer (user 2026-12-19: the CPU kept paying for cards that did
    /// nothing for it). An attack lock is kept while it holds back more of their ATK than of ours, or the attack that
    /// would end the duel. Anything else only while the LP are there: a quarter of them at most, and never down to
    /// where their best monster finishes it. The Judge plays both answers out and may still say otherwise.
    /// A Yes that only hurts us: a mill that leaves (almost) no Deck (Celestia), a Gladiator Beast swapped for one whose
    /// effect finds only our own cards (Murmillo, Bestiari).
    bool BadTrade(Duel d, Prompt p)
    {
        if (System.Text.RegularExpressions.Regex.Match(p.Text, @"send the top (\d+) cards of your Deck to the GY") is { Success: true } m) return Me(d).Deck.Count - int.Parse(m.Groups[1].Value) < 5;
        if (!p.Text.Contains("shuffle it into the Deck to Special Summon")) return false;
        bool Hurts(Card c) => c.Data.Desc.Contains("destroy that target") && (c.Data.Desc.Contains("Target 1 face-up monster") && !Opp(d).MonstersOnField.Any(o => o.FaceUp)
            || c.Data.Desc.Contains("Target 1 Spell/Trap") && !Opp(d).SpellsOnField.Any() && Me(d).SpellsOnField.Any());
        return Me(d).Deck.Where(c => c.In("Gladiator Beast") && c.Data.IsMonster && c.Name != p.Source?.Name).All(Hurts);
    }

    /// "Pay 500 LP / Tribute 1 monster to place it on top of your Deck?" (Malevolent Nuzzler, Horn of Light, Axe of Despair):
    /// it only swaps the next draw for this card. Worth LP we can spare for an ATK boost, or a body that is worth nothing
    /// (a Token, Sangan, a monster that goes back this turn), never a real monster. With no Deck left it is the draw that saves the duel.
    static bool IsRetop(Prompt p) => p.Kind == Ask.YesNo && p.Text.Contains(" to place ") && p.Text.EndsWith(" on top of your Deck?") && (p.Text.StartsWith("Pay ") || p.Text.StartsWith("Tribute 1 monster"));
    /// ...not Relinquished for its printed 0 ATK, nor a monster Snatch Steal holds for good (review 2026-12-27): what took a
    /// monster until the End Phase (Change of Heart) has left the field, what keeps it is still there.
    bool Spare(Duel d, Card c) => c.IsToken ? d.Atk(c) == 0 : c.Owner == me && c.Name is "Sangan" or "Witch of the Black Forest"
        || c.Owner != me && c.Vars.Keys.Where(k => k.StartsWith("ctl:")).ToList() is { Count: > 0 } held && held.All(k => d.CardByUid(int.Parse(k[4..])) is not { OnField: true });
    bool RetopPays(Duel d, Prompt p)
    {
        if (!IsRetop(p) || Me(d).Deck.Count == 0) return true;
        if (p.Text.StartsWith("Tribute")) return d.Tributable(me).MinBy(TributeValue(d)) is { } give && Spare(d, give);
        return Me(d).Lp >= 2000 && Me(d).Lp - 500 > OppBestAtk(d) && p.Source!.Data.Desc.Contains("increases its ATK") && Me(d).MonstersOnField.Concat(Me(d).Hand).Any(c => c.Data.IsMonster);
    }

    bool KeepPays(Duel d, Prompt p)
    {
        if (OldBattle || Legacy || !p.Text.Contains(" to keep ") || System.Text.RegularExpressions.Regex.Match(p.Text, @"^Pay (\d+) LP") is not { Success: true } m) return true;
        int pay = int.Parse(m.Groups[1].Value), lp = Me(d).Lp;
        if (p.Source is { } c && Has(c.Data.Desc.ToLowerInvariant(), "cannot attack", "cannot declare an attack"))
        {
            int Held(Player pl) => pl.MonstersOnField.Where(x => x.FaceUp && d.Forbidden(Q.Attack, x)).Sum(d.Atk);
            int theirs = Held(Opp(d)), ours = Held(Me(d));
            if (theirs >= lp || ExodiaLive(Me(d))) return true;
            return theirs == ours ? pay * 10 <= lp : theirs > ours;
        }
        // facing the attack that ends the duel, the card that blunts it (Mirror Wall, Fairy Box) or stands in its way (The
        // Duke of Demise) is worth whatever is left
        if (p.Source is { } g && lp > pay && Opp(d).MonstersOnField.Where(x => x.FaceUp && !x.Defense).Sum(d.Atk) >= lp
            && (g.Data.IsMonster ? g.Controller == me : Has(g.Data.Desc.ToLowerInvariant(), "attack") && Has(g.Data.Desc.ToLowerInvariant(), "half", "becomes 0", "decrease", "negate"))) return true;
        return pay * 4 <= lp && lp - pay > OppBestAtk(d);
    }

    bool HoldsOnlyOurs(Duel d, Prompt p)
    {
        if (!p.Text.Contains(" to keep ") || p.Source is not { } c || !Has(c.Data.Desc.ToLowerInvariant(), "cannot attack", "cannot declare an attack") || ExodiaLive(Me(d))) return false;
        bool Holds(Player pl) => pl.MonstersOnField.Any(x => x.FaceUp && d.Atk(x) > 0 && d.Forbidden(Q.Attack, x));
        return Holds(Me(d)) && !Holds(Opp(d));
    }

    const int SetGuess = 1200;   // Classic+: a Set monster's DEF, unseen (1000-1400 played alike in leagues; 1800 lost)
    int OppBestAtk(Duel d) => Opp(d).MonstersOnField.Where(c => c.FaceUp).Select(d.Atk).DefaultIfEmpty(0).Max();
    int MyBest(Duel d) => Me(d).MonstersOnField.Where(c => c.FaceUp).Select(c => Math.Max(d.Atk(c), d.Def(c))).DefaultIfEmpty(0).Max();

    /// The original board score: simulate the CPU's whole Battle Phase. Attackers in ascending ATK; each attacks
    /// directly when nothing is left, else the target it beats by the most (ties: higher DEF). Returns damage dealt
    /// plus 1 per destroyed monster (tie-break).
    int Score(Duel d, IEnumerable<int> attackers)
    {
        var targets = Opp(d).MonstersOnField.Select(c => (atk: c.FaceUp ? d.Atk(c) : 0, guard: Guard(d, c), def: !c.FaceUp || c.Defense, proof: c.Defense ? Walled(d, c) : !OldBattle && c.FaceUp && d.BattleProof(null, c))).ToList();
        int dmg = 0, kills = 0;
        foreach (var a in attackers.OrderBy(x => x))
        {
            if (targets.Count == 0) { dmg += a; continue; }
            var beaten = targets.Where(t => a > t.guard && !(t.proof && t.def)).OrderByDescending(t => a - t.guard).ThenByDescending(t => t.guard).ToList();
            if (beaten.Count == 0) continue;
            var best = beaten[0];
            if (!best.def) dmg += a - best.atk;
            if (best.proof) continue;   // it takes the damage and stays
            targets.Remove(best);
            kills++;
        }
        return dmg * 10 + kills;
    }

    /// The original position comparator: true = Defense.
    bool WantsDefense(Duel d, int atk, int def)
    {
        int oppBest = OppBestAtk(d);
        // Exodia plan: stall. Every monster that can wall goes to Defense while the pieces come.
        if (!Legacy && Brain != Brain.Classic && ExodiaLive(Me(d)) && Opp(d).MonstersOnField.Any() && def >= atk) return true;
        // A wall that is also the best attacker on the field goes hunting in Main Phase 1 (user 2026-11-16: walls
        // summoned in Defense left the player's weaker monsters alive to tribute up): it beats one of theirs now and
        // nothing of theirs beats it.
        if (!Legacy && Brain != Brain.Classic && d.Phase == Phase.Main1 && d.Turn > 1 && atk >= 1000 && oppBest < atk
            && Opp(d).MonstersOnField.Any(m => Beats(d, atk, m))) return false;
        // A wall (or a weak FLIP monster) left in Attack only feeds the opponent's next attack (every brain).
        if (def > atk && atk < 1500) return true;
        if (!Opp(d).MonstersOnField.Any()) return false;
        if (def > atk && def > 1500 && def >= MyBest(d)) return true;
        if (atk >= def && oppBest - atk >= 1000) return true;
        return false;
    }

    // "...each monster you control" is not a take-control card: drop the phrase before keyword checks (every brain;
    // United We Stand / Mage Power were equipped onto the opponent's monster).
    string? Does(Duel d, Card c) => d.Db.Effects.TryGetValue(c.Data.KonamiId, out var e) ? e.Does.ToLowerInvariant().Replace("you control", "").Replace("they control", "") : null;

    // ---------------------------------------------------------------- Main Phase

    /// The ATK a monster would have that counts what its own Summon banishes (Evil Dragon Ananta: 600 for each Reptile on our field and in our GY); 0 = not one of those.
    int BanishedBody(Duel d, Card c)
    {
        var t = c.Data.Desc;
        if (System.Text.RegularExpressions.Regex.Match(t, @"removing from play all (\w+)-Type monsters") is not { Success: true } type || System.Text.RegularExpressions.Regex.Match(t, @"number of monsters you removed x (\d+)") is not { Success: true } each) return 0;
        return int.Parse(each.Groups[1].Value) * Me(d).MonstersOnField.Where(m => m.FaceUp).Concat(Me(d).Grave).Count(m => m.Data.IsMonster && m.Data.Race == type.Groups[1].Value);
    }

    int Main(Duel d, Prompt p)
    {
        bool main1 = d.Phase == Phase.Main1;
        int i;
        // Stage 1: first-use cards (heal, burn, spell/trap removal) when their condition holds.
        foreach (var name in lists!.First)
        {
            i = Find(p, o => o.Act == Act.Activate && o.Card!.Name == name && !Done("a" + o.Card.Uid) && FirstUseOk(d, o.Card) && !OffSide(d, o.Card));
            if (i >= 0) return Take(p, i, "a" + p.Options[i].Card!.Uid);
        }
        // Classic+: draws and searches first, so the summon is chosen from the fuller hand.
        if (Brain != Brain.Classic && !Legacy)
        {
            i = Find(p, o => o.Act == Act.Activate && o.Card is { Loc: Loc.Hand } c && !c.Data.IsMonster && !c.Data.IsTrap && !Done("a" + c.Uid)
                && Fills(c) && PlusSpellOk(d, c) && !OffSide(d, c));
            if (i >= 0) return Take(p, i, "a" + p.Options[i].Card!.Uid);
        }
        // Polymerization with a Fusion its hand alone can make goes before the summon (2.5.1 playtest: the CPU Normal Summoned, then fused that
        // monster with one from hand; fusing two hand monsters first keeps the Normal Summon for another body). Its
        // materials then come from the hand first (PickOrder).
        if (Brain != Brain.Classic && !Legacy && !Done("s"))
        {
            var hand = Me(d).Hand.Where(h => h.Data.IsMonster).ToList();
            i = Find(p, o => o.Act == Act.Activate && o.Card is { Loc: Loc.Hand } c && c.Data.IsSpell && !Done("a" + c.Uid)
                && c.Name == "Polymerization" && !HoldsDelta(d) && !OffSide(d, c)
                && hand.Count >= 2 && d.FusionOptions(me, pool: hand, by: c).Any());
            if (i >= 0) return Take(p, i, "a" + p.Options[i].Card!.Uid);
        }
        // Removal that empties their field goes before the summon, so the summon is picked for the open field (user
        // 2026-12-06: the CPU set a monster first, then 1 vs 1 held Nobleman of Crossout all duel; every brain).
        i = Find(p, o => o.Act == Act.Activate && o.Card is { Loc: Loc.Hand } c && !c.Data.IsMonster && !c.Data.IsTrap && !Done("a" + c.Uid)
            && OpensAttack(d, c) && !OffSide(d, c));
        if (i >= 0) return Take(p, i, "a" + p.Options[i].Card!.Uid);
        // What a plan of its own speaks for (PlanOk) goes before the summon: a small Pyro is the Blaze Accelerator's shot, not a body;
        // the weapon has to be there before its Guardian; their hand is seen before we commit (2026-12-31).
        if (Brain != Brain.Classic && !Legacy)
        {
            i = Find(p, o => o.Act == Act.Activate && o.Card is { Loc: Loc.Hand or Loc.Spell } c && c.Data.IsSpell && !Done((c.Loc == Loc.Hand ? "a" : "f") + c.Uid) && !OffSide(d, c) && !SinksOurs(d, c)
                && !WipesPieces(d, c) && !MillsPieces(d, c) && PlanOk(d, c, c.Data.Desc.ToLowerInvariant()) == true);
            if (i >= 0) return Take(p, i, (p.Options[i].Card!.OnField ? "f" : "a") + p.Options[i].Card!.Uid);
        }
        // Stage 2: summon, monster effects, spells, then normal summon / set.
        i = SummonChoice(d, p);
        if (i >= 0) return Take(p, i, "s");
        i = GodEffect(d, p);
        if (i >= 0) return i;
        // Special Summon procedures (Spirit of Flames, Dark Necrofear, Gate Guardian...): the original held these in
        // hand forever (every brain).
        i = Find(p, o => o.Act == Act.Special && !Done("x" + o.Card!.Uid) && (o.Card.Data.Atk >= 1200 || BanishedBody(d, o.Card) >= 1800) && (Legacy || !Spoils(d, o.Card)));
        if (i >= 0) return Take(p, i, "x" + p.Options[i].Card!.Uid);
        foreach (var name in lists.MonsterEffects)
        {
            i = Find(p, o => o.Act == Act.Activate && o.Card!.OnField && o.Card.Name == name && !Done("e" + o.Card.Uid));
            if (i >= 0) return Take(p, i, "e" + p.Options[i].Card!.Uid);
        }
        // Classic+: every other monster effect is read from its text (2026-11-16 card audit: the expansion monsters
        // never used their effects, only the named list did).
        if (Brain != Brain.Classic && !Legacy)
        {
            i = Find(p, o => o.Act == Act.Activate && o.Card is { Data.IsMonster: true } c && !lists.MonsterEffects.Contains(c.Name) && !Done("e" + c.Uid) && MonsterFxOk(d, c));
            if (i >= 0) return Take(p, i, "e" + p.Options[i].Card!.Uid);
        }
        i = SpellChoice(d, p);
        if (i >= 0) return i;
        // Stage 3: positions and flips (Classic+: first switch everything to attack when that is lethal).
        if (Brain != Brain.Classic && main1 && (i = LethalPush(d, p)) >= 0) return i;
        i = PositionChoice(d, p);
        if (i >= 0) return i;
        // Stage 4: battle when the simulation finds a profit.
        if (main1)
        {
            int toBattle = Find(p, o => o.Act == Act.ToBattle);
            var attackers = Me(d).MonstersOnField.Where(c => c.FaceUp && !c.Defense).Select(d.Atk).ToList();
            if (toBattle >= 0 && attackers.Count > 0 && (Score(d, attackers) > 0 || PiercesWall(d))) return toBattle;
        }
        // Stage 6: set traps (and quick-play spells) before ending the turn.
        i = Find(p, o => o.Act == Act.SetSpell && (o.Card!.Data.IsTrap || o.Card.Data.Is("Quick-Play")) && !Done("t" + o.Card.Uid));
        if (i >= 0) return Take(p, i, "t" + p.Options[i].Card!.Uid);
        return Find(p, o => o.Act == Act.EndTurn);
    }

    bool FirstUseOk(Duel d, Card c)
    {
        if (SinksOurs(d, c)) return false;
        var does = Does(d, c) ?? "";
        int mine = Me(d).Lp, theirs = Opp(d).Lp;
        if (does.Contains("gain") || does.Contains("recover")) return mine < 8000 && mine <= theirs + 1000;
        if (does.Contains("damage")) return theirs < 1000 || mine >= theirs + 500;
        if (does.Contains("destroy")) return Opp(d).SpellsOnField.Any();
        return true;
    }

    int SummonChoice(Duel d, Prompt p)
    {
        if (Done("s")) return -1;
        var opp = Opp(d).MonstersOnField.ToList();
        int oppBest = OppBestAtk(d);
        var current = Me(d).MonstersOnField.Where(c => c.FaceUp && !c.Defense).Select(d.Atk).ToList();
        int baseScore = Score(d, current);
        // A summon / set the Judge vetoed for this card only (Ai.Judge.cs); the other position may still be fine.
        bool V(int k) => tried.Contains($"v{p.Options[k].Act}{p.Options[k].Card!.Uid}") || WipesPieces(d, p.Options[k].Card!, later: true);
        int P(int k, bool def) { int i = Pos(p, k, def); if (!V(i)) return i; int j = Pos(p, k, !def); return V(j) ? -1 : j; }
        // Tribute summons: score the board with the new monster replacing its tributes; keep the best.
        int best = -1, bestScore = int.MinValue;
        for (int k = 0; k < p.Options.Count; k++)
        {
            var o = p.Options[k];
            if (o.Act != Act.Summon || o.Card!.Data.Level < 5 || V(k) || WastefulTribute(d, o.Card)) continue;
            var heavy = Heavy(d, o.Card);
            int need = heavy?.Count ?? d.TributesFor(o.Card);   // the Gods take 3
            // a God on the field is never one of the Tributes (playtest 2026-11-12: Ra went to the GY for Sphere Mode / Summoned Skull)
            if (need > Me(d).MonstersOnField.Count(m => !IsGod(m)) + (d.TurnFlags.Contains($"soulexchange{me}") ? 1 : 0)) continue;
            var rest = (heavy != null ? Me(d).MonstersOnField.Except(heavy) : Me(d).MonstersOnField.OrderByDescending(TributeValue(d)).Take(Math.Max(0, Me(d).MonstersOnField.Count() - need)))
                .Where(c => c.FaceUp && !c.Defense).Select(d.Atk).ToList();
            int atk = SummonAtk(d, o.Card, rest);
            if (IsGod(o.Card) && GodWorth(d, o.Card, atk)) return k;
            var keep = rest.Append(atk).ToList();
            int sc = Score(d, keep) + opp.Count(m => Beats(d, atk, m));
            if (sc > bestScore) { bestScore = sc; best = k; }
        }
        if (best >= 0 && bestScore >= baseScore) return best;
        // A piece of a plan we hold (contact fusion, Ojama Delta Hurricane!!, Phoenix Formation) before the strongest stat.
        if (!Legacy)
        {
            int piece = Find(p, o => o.Act is Act.Summon && o.Card!.Data.Level <= 4 && !tried.Contains($"v{o.Act}{o.Card.Uid}") && ComboPiece(d, o.Card));
            if (piece >= 0) return Pos(p, piece, false);   // face-up: the plans count face-up monsters
        }
        // Flip monsters (set) when the opponent has monsters.
        if (opp.Count > 0)
        {
            int i = Find(p, o => o.Act == Act.Set && IsFlip(o.Card!) && !tried.Contains($"v{o.Act}{o.Card!.Uid}") && !WipesPieces(d, o.Card, later: true));
            if (i >= 0) return i;
        }
        // Highest relevant stat that at least matches the opponent's best, else any level 1-4.
        var cands = Enumerable.Range(0, p.Options.Count).Where(k => p.Options[k].Act is Act.Summon or Act.Set && p.Options[k].Card!.Data.Level <= 4 && !IsExodia(p.Options[k].Card!))
            // nothing of theirs on the field in Main Phase 1: the best attacker hits now, a wall deals nothing (user 2026-12-06:
            // Mystical Elf set after Nobleman of Crossout cleared their only monster; every brain)
            .OrderByDescending(k => !Legacy && opp.Count == 0 && d.Phase == Phase.Main1 && d.Turn > 1 ? p.Options[k].Card!.Data.Atk
                : Math.Max(p.Options[k].Card!.Data.Atk, p.Options[k].Card!.Data.Def)).ToList();
        foreach (var k in cands)
        {
            var c = p.Options[k].Card!;
            int stat = Math.Max(c.Data.Atk, c.Data.Def);
            if (stat < oppBest || P(k, WantsDefense(d, c.Data.Atk, c.Data.Def)) is not (>= 0 and var pk)) continue;
            return pk;
        }
        // Nothing matches their best: whatever we put down is attacked. One that lives through it or leaves something behind
        // is worth more than the biggest body that just dies (2026-12-23: Spirit Reaper, Howling Insect sat in hand).
        if (Brain != Brain.Classic && !Legacy && opp.Count > 0) cands = cands.OrderBy(k => Outlives(p.Options[k].Card!) ? 0 : 1).ToList();
        foreach (var k in cands)
        {
            var c = p.Options[k].Card!;
            if (P(k, WantsDefense(d, c.Data.Atk, c.Data.Def) || opp.Count > 0) is >= 0 and var pk) return pk;
        }
        return -1;
    }

    /// Stays through a battle, or brings something when it is destroyed by one / goes to the GY.
    static bool Outlives(Card c) => c.IsEffectMonster() && !Has(c.Data.Desc.ToLowerInvariant(), "face-up defense position, destroy", "while this card is in face-up attack position") && System.Text.RegularExpressions.Regex.IsMatch(c.Data.Desc.ToLowerInvariant(),
        @"(^|\. |this card )(cannot be|is not) destroyed (by|as a result of) battle(\.| \()|this card( on the field)? is (destroyed|sent)(?![^.:]* by (a|an opponent's) card effect)[^.]*(to (the|your) (gy|graveyard)|by battle)[^.]*(special summon|draw \d|add \d|destroy (the|that|1)|banish that)");

    // ---------------------------------------------------------------- Egyptian Gods (every brain)

    static bool IsGod(Card c) => c.Data.Race == "Divine-Beast";
    // ponytail: Sphere Mode always goes to the CPU's own side (its summon gate counts own monsters and plans Ra); weighing the opponent side is a later CPU task
    static bool IsSphereSide(Prompt p) => p.Kind == Ask.YesNo && p.Source?.Name == "The Winged Dragon of Ra - Sphere Mode" && p.Text.StartsWith("Tribute your opponent");
    static bool IsRaPay(Prompt p) => p.Kind == Ask.YesNo && p.Source?.Name == "The Winged Dragon of Ra" && p.Text.StartsWith("Pay");
    List<int> Others(Duel d, Card not) => Me(d).MonstersOnField.Where(m => m != not && m.FaceUp && !m.Defense).Select(d.Atk).ToList();

    /// The ATK a monster will have once Normal Summoned: printed ATK, except the Gods whose ATK is made on the field.
    int SummonAtk(Duel d, Card c, List<int> others) => c.Name switch
    {
        "Slifer the Sky Dragon" => 1000 * (Me(d).Hand.Count - 1),
        "The Winged Dragon of Ra" => RaPays(d, others) ? Me(d).Lp - 100 : 0,
        _ => c.Data.Atk,
    };

    /// Ra's "pay so you only have 100 LP": only for the kill this turn, or against an opponent with nothing left to
    /// answer it (no Spell/Trap set, at most one card in hand, nothing that stands up to Ra). At 100 LP any burn or
    /// direct hit ends the duel and Ra's own destroy effect (1000 LP) is gone, so a slow game is never worth it.
    bool RaPays(Duel d, List<int> others)
    {
        var opp = Opp(d);
        int pay = Me(d).Lp - 100;
        if (pay <= 0) return false;
        if (d.Phase == Phase.Main1 && d.Turn > 1 && Score(d, others.Append(pay)) / 10 >= opp.Lp) return true;
        return pay >= opp.Lp && opp.Hand.Count <= 1 && !opp.SpellsOnField.Any() && opp.MonstersOnField.All(m => Beats(d, pay, m));
    }

    /// A God is worth its 3 Tributes: Obelisk always; Slifer with a hand to fuel it; Ra when it pays for the kill or
    /// can start shooting monsters (1000 LP each); Sphere Mode when it can call Ra.
    bool GodWorth(Duel d, Card c, int atk) => c.Name switch
    {
        "Obelisk the Tormentor" => true,
        "Slifer the Sky Dragon" => atk >= Math.Max(2000, OppBestAtk(d)),
        "The Winged Dragon of Ra" => atk > 0 || Me(d).Lp >= 3000 && RaShot(d),
        "The Winged Dragon of Ra - Sphere Mode" => !Me(d).MonstersOnField.Any(IsGod) && Me(d).Hand.Concat(Me(d).Deck).Any(x => x.Name == "The Winged Dragon of Ra"),
        _ => false,
    };

    /// An opponent's monster worth 1000 LP of Ra's destroy effect.
    bool RaShot(Duel d) => Opp(d).MonstersOnField.Any(m => !m.FaceUp || Math.Max(d.Atk(m), d.Def(m)) >= 1000);

    /// The Gods' Main Phase effects: Obelisk's wipe when it opens lethal or takes 2+ monsters it can't beat (or 3+);
    /// Ra's destroy while LP stays above 2000; Sphere Mode always (it becomes a 4000 ATK Ra).
    int GodEffect(Duel d, Prompt p)
    {
        for (int i = 0; i < p.Options.Count; i++)
        {
            if (p.Options[i] is not { Act: Act.Activate, Card: { OnField: true } c } || !IsGod(c)) continue;
            string key = $"g{c.Uid}/{Me(d).Lp}";   // Ra may shoot again once its LP was paid
            if (Done(key)) continue;
            bool go = c.Name switch
            {
                "Obelisk the Tormentor" => ObeliskOk(d, c),
                "The Winged Dragon of Ra" => Me(d).Lp > 2000 && RaShot(d),
                "The Winged Dragon of Ra - Sphere Mode" => true,
                _ => false,
            };
            if (go) return Take(p, i, key);
        }
        return -1;
    }

    bool ObeliskOk(Duel d, Card ob)
    {
        var opp = Opp(d).MonstersOnField.ToList();
        if (opp.Count == 0) return false;
        int left = Me(d).MonstersOnField.Where(m => m != ob).OrderBy(TributeValue(d)).Skip(2)
            .Where(m => m.FaceUp && !m.Defense && d.CanAttack(m)).Sum(d.Atk);
        if (d.Phase == Phase.Main1 && d.Turn > 1 && left >= Opp(d).Lp) return true;   // the wipe opens a lethal attack
        return opp.Count >= 3 || opp.Count >= 2 && opp.Max(m => Guard(d, m)) >= d.Atk(ob);
    }

    /// Prefer Set (face-down Defense) over Summon for the same card when the comparator wants Defense.
    static int Pos(Prompt p, int k, bool defense)
    {
        var c = p.Options[k].Card;
        int i = Find(p, o => o.Card == c && o.Act == (defense ? Act.Set : Act.Summon));
        return i >= 0 ? i : k;
    }

    int SpellChoice(Duel d, Prompt p)
    {
        // Equips onto our monsters, in the original order.
        if (Me(d).MonstersOnField.Any(c => c.FaceUp))
            foreach (var name in lists!.Equips)
            {
                int i = Find(p, o => o.Act == Act.Activate && o.Card!.Name == name && !Done("a" + o.Card.Uid) && !OffSide(d, o.Card));
                if (i >= 0) return Take(p, i, "a" + p.Options[i].Card!.Uid);
            }
        foreach (var name in lists!.Spells)
        {
            int i = Find(p, o => o.Act == Act.Activate && o.Card!.Name == name && !o.Card.Data.IsMonster && !Done("a" + o.Card.Uid) && !OffSide(d, o.Card) && !SinksOurs(d, o.Card)
                && (Brain == Brain.Classic || Legacy || !PlusHolds(d, o.Card)));
            if (i >= 0 && !SkipRoll(d)) return Take(p, i, "a" + p.Options[i].Card!.Uid);
        }
        // ponytail: the original spell planner (0x576740) is not decoded; other spells use their effect text.
        for (int i = 0; i < p.Options.Count; i++)
        {
            var o = p.Options[i];
            if (o.Act != Act.Activate || o.Card!.Data.IsMonster || o.Card.Data.IsTrap || Done("a" + o.Card.Uid) || OffSide(d, o.Card) || SinksOurs(d, o.Card)) continue;
            if (Brain == Brain.Classic || Legacy ? GenericSpellOk(d, o.Card) : PlusSpellOk(d, o.Card))
            {
                Take(p, i, "a" + o.Card.Uid);
                if (o.Card.Name == "Double Summon") tried.Remove("s");   // the second Normal Summon it grants
                return i;
            }
        }
        return -1;
    }

    /// Classic+: most expansion cards have no effect summary, so the keyword rules above never fired them (E - Emergency
    /// Call, Double Summon, field spells, rituals sat in hand all duel, in the look-ahead's simulated turns too). Their
    /// own text and frame decide instead.
    bool PlusSpellOk(Duel d, Card c)
    {
        var txt = c.Data.Desc.ToLowerInvariant();
        Player mine = Me(d), opp = Opp(d);
        // Exodia plan: never throw the pieces in hand away (Card Destruction, Morphing Jar's kind), dig deeper.
        bool exodia = !Legacy && ExodiaLive(mine);
        if (WipesPieces(d, c) || MillsPieces(d, c)) return false;
        if (PlusHolds(d, c)) return false;
        if (!Legacy && PlanOk(d, c, txt) is { } plan) return plan;
        if (GenericSpellOk(d, c)) return true;
        if (c.Name == "Double Summon") return Done("s") && mine.Hand.Any(h => h != c && h.Data.IsMonster && h.Data.Level <= 4 && !IsExodia(h)) && mine.FreeMonsterZones > 0;
        if (txt.Contains("pay ") && mine.Lp <= 2000) return false;
        if (BurnsBody(txt)) return Burn(d, txt, c) >= opp.Lp;   // Linear Accelerator Cannon: a monster for burn only to win
        // Battle damage this turn makes them discard (The Secret of the Bandit): with the field open
        if (txt.Contains("battle damage to your opponent") && txt.Contains("this turn, your opponent discards"))
            return d.Phase == Phase.Main1 && d.Turn > 1 && opp.Hand.Any() && !opp.MonstersOnField.Any() && mine.MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.Atk(m) > 0 && d.CanAttack(m));
        // An Equip for their monster that burns them when it dies (Nitro Unit): when it is their only monster and we can beat it
        if (c.Data.Is("Equip") && txt.Contains("on your opponent's side of the field") && txt.Contains("inflict damage to your opponent"))
            return d.Phase == Phase.Main1 && d.Turn > 1 && opp.MonstersOnField.Count() == 1 && opp.MonstersOnField.First() is { FaceUp: true } bomb && mine.MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.CanAttack(m) && Beats(d, d.Atk(m), bomb) && !d.BattleProof(m, bomb));
        if (c.Name == "Megamorph") return mine.Lp > opp.Lp && opp.MonstersOnField.Any(m => m.FaceUp);   // the target picker aims it at their best: halved
        if (txt.Contains("take control")) return opp.MonstersOnField.Any(m => m.FaceUp) && mine.FreeMonsterZones > 0;
        if (c.Data.Is("Field")) return mine.FieldZone is not { FaceUp: true };
        if (c.Data.Is("Ritual")) return mine.FreeMonsterZones > 0;
        // Soul Exchange (2026-11-16 card scan: never played, the battle-skip rule below held it): when one of their
        // monsters makes up the last Tribute a big monster in hand needs, Battle Phase or not.
        if (c.Name == "Soul Exchange") return SoulExchangeOk(d);
        // Old cards the scan found never played (2026-11-16).
        if (c.Name == "Shield & Sword") return SwapWins(d);
        if (c.Name == "Mesmeric Control") return opp.MonstersOnField.Any(m => m.Defense);   // their walls stay walls next turn
        // Wipes of their side (Ojama Delta Hurricane!!, Harpie Lady Phoenix Formation: only offered once the pieces are out).
        if (Has(txt, "destroy all cards on your opponent's side", "destroy all cards your opponent controls")) return opp.FieldCards.Any();
        if (txt.Contains("monsters your opponent controls") && Has(txt, "destroy those targets", "destroy them")) return opp.MonstersOnField.Any();
        if (txt.Contains("destroy that target") && txt.Contains("spell/trap")) return opp.SpellsOnField.Any();   // Stamping Destruction
        // A card that stops our own attacks (not a token that "cannot attack": Fiend's Sanctuary).
        if (Has(txt, "skip your battle phase", "monsters you control cannot attack", "you cannot declare an attack", "you cannot conduct your battle")) return false;
        if (txt.Contains("add all cards in your hand to your deck"))   // Reload: a hand with no pieces, for an Exodia deck
            return exodia && !mine.Hand.Any(IsExodia) && mine.Hand.Count >= 2;
        if (txt.Contains("without tributing"))   // Big Evolution Pill: a big monster of the named Type waits in hand
            return mine.Hand.Any(h => h.Data.IsMonster && h.Data.Level >= 5 && !string.IsNullOrEmpty(h.Data.Race) && txt.Contains(h.Data.Race.ToLowerInvariant()));
        if (txt.Contains("destroy") && txt.Contains("defense position monster")) return opp.MonstersOnField.Any(m => m.Defense);   // Shield Crush
        if (Has(txt, "destroy spell/trap", "destroy 1 spell/trap", "spell/trap cards equal")) return opp.SpellsOnField.Any();      // R - Righteous Justice
        if (txt.Contains("banish all other cards")) return mine.Hand.Count <= 1 && mine.FieldCards.Count() <= 1;   // Card of Sanctity
        if (Has(txt, "add them to your hand", "to your hand", "to the hand") && !txt.Contains("add all cards in your hand")) return true;   // searches, recoveries
        if (Has(txt, "special summon", "fusion summon", "ritual summon")) return mine.FreeMonsterZones > 0;
        if (txt.Contains("from your deck to the gy")) return true;
        if (txt.Contains("draw") && !Has(txt, "each player", "your opponent draws", "add all cards")) return mine.Deck.Count > (exodia ? 2 : 5);
        // Pumps for one of ours: on an attacker this Main Phase 1.
        if (Has(txt, "gains", "gain ") && txt.Contains("atk") && !txt.Contains("opponent controls"))
            return d.Phase == Phase.Main1 && d.Turn > 1 && mine.MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.CanAttack(m));
        return c.Data.Is("Continuous") && !txt.Contains("opponent controls");
    }

    bool SoulExchangeOk(Duel d)
    {
        if (Done("s") || d.Phase != Phase.Main1 || !Opp(d).MonstersOnField.Any()) return false;
        int have = Me(d).MonstersOnField.Count(m => !IsGod(m));
        // one of theirs makes up the last Tribute: a Level 5-6 from an empty field too (user 2026-12-04: Kaiba held
        // Soul Exchange + Thunder Dragon with no monsters, turn after turn)
        // (a Ritual / Fusion or a "cannot be Normal Summoned" monster is no use for it: 2026-12-05 review, Hungry Burger)
        return Me(d).Hand.Any(h => h.Data.IsMonster && !h.Data.IsRitual && !h.Data.IsFusion && d.S(h) is not { NoNormalSummon: true }
            && d.TributesFor(h) is var need && need >= 1 && Math.Max(have, Heavy(d, h) is null ? 0 : need) < need && have + 1 >= need);
    }

    /// A monster's own effect (Main Phase, on the field, in hand or in the GY), judged from its text: the costs it asks
    /// for against what it does. Unknown kinds of effect are left alone.
    /// Classic+ spells kept in hand whichever list put them forward (2.5.2 review: the named spell list skipped these).
    bool PlusHolds(Duel d, Card c)
    {
        if (c.Name == "Polymerization" && HoldsDelta(d)) return true;   // the Ojamas are for Ojama Delta Hurricane!!, not Ojama King
        // Cybernetic Fusion Support only helps a Machine Fusion Summon this turn: a Fusion spell in hand and a Machine Fusion
        // Monster in the Extra Deck, or it is half the LP for nothing.
        if (c.Name == "Cybernetic Fusion Support")
            return !Me(d).Hand.Any(h => h != c && h.Data.IsSpell && (h.Name == "Polymerization" || h.Data.Desc.Contains("Fusion Summon", StringComparison.OrdinalIgnoreCase)) && h.Name != c.Name)
                || !Me(d).Extra.Any(e => e.Data.IsFusion && e.Data.Race == "Machine");
        return false;
    }

    bool MonsterFxOk(Duel d, Card c)
    {
        var t = c.Data.Desc.ToLowerInvariant();
        Player mine = Me(d), opp = Opp(d);
        int spare = mine.Hand.Count(h => h != c && !IsExodia(h));
        bool lethal = Has(t, "inflict 1000", "inflict 1,000") ? opp.Lp <= 1000 : Has(t, "inflict 500") && opp.Lp <= 500 || Burn(d, t, c) >= opp.Lp;
        if (WipesPieces(d, c) || MillsPieces(d, c)) return false;   // an Exodia plan's pieces
        // Costs first.
        if (Has(t, "discard 1 card", "discard 1 other card", "send 1 card from your hand") && spare == 0) return false;
        if (t.Contains("pay ") && mine.Lp <= 2000) return false;
        if (t.Contains("tribute this card") && !lethal) return false;   // Ancient Gear Cannon, Cyber Kirin: not as a Main Phase play
        if (Has(t, "tribute 1 monster", "tribute 1 other monster") || BurnsBody(t))
        {
            int fodder = mine.MonstersOnField.Where(m => m != c && !IsGod(m)).Select(m => Math.Max(d.Atk(m), d.Def(m))).DefaultIfEmpty(int.MaxValue).Min();
            if (fodder > 1000 && !lethal) return false;   // Super Conductor Tyranno: tokens and small monsters only
        }
        if (t.Contains("cannot declare an attack the turn") && d.Phase == Phase.Main1 && d.Turn > 1 && c.OnField && d.CanAttack(c)
            && opp.MonstersOnField.Any(m => Beats(d, d.Atk(c), m))) return false;   // it has a fight to win first
        // Then what it does.
        // Card Trooper before the draw rule: its "draw 1 card" is the on-destroyed part; the boost is only worth it with a
        // Battle Phase still to come (2.5.1 playtest: fired in Main Phase 2).
        // Same for any on-field "gains ATK ... until the end of this turn" (Guardian Eatos, Raviel read as "special summon"),
        // but not one that also does something lasting: Honest back to the hand, Knight of Twin Swords' summon from hand.
        if (c.OnField && t.Contains("gains") && t.Contains("atk") && t.Contains("until the end of this turn") && !t.Contains("return this") && !t.Contains("special summon 1 monster from your hand") && !(d.Phase == Phase.Main1 && d.Turn > 1 && d.CanAttack(c))) return false;
        if (t.Contains("gains 500 atk for each")) return c.OnField && d.Phase == Phase.Main1 && d.Turn > 1 && d.CanAttack(c) && mine.Deck.Count > 10;   // Card Trooper
        if (Has(t, "draw 1 card", "draw 2 cards", "excavate", "look at 1 face-down")) return true;   // Library, Diamond Dude, Patroid
        if (t.Contains("to your hand") && !t.Contains("return all")) return true;                     // searches (Destroyersaurus)
        if (t.Contains("damage to your opponent")) return true;                                       // burn (Dunker, Tyranno)
        if (t.Contains("destroy that target"))
            return Has(t, "spell/trap", "spell or trap") ? opp.SpellsOnField.Any() && !SinksOurs(d, c)
                : t.Contains("defense position monster") ? opp.MonstersOnField.Any(m => m.Defense) : opp.MonstersOnField.Any(m => m.FaceUp && !m.Defense);
        // Free every turn: hold one of theirs (Blizzard Dragon), bounce the card facing it (Storm Shooter)
        if (t.Contains("monster your opponent controls; it cannot") && t.Contains("declare an attack")) return opp.MonstersOnField.Where(m => m.FaceUp).MaxBy(d.Atk) is { } top && !d.Forbidden(Q.Attack, top);   // held already: a second one adds nothing
        if (t.Contains("same column as this card to its owner's hand")) return c.OnField && (opp.Monsters[4 - c.Zone] ?? opp.Spells[4 - c.Zone]) != null;
        if (Has(t, "equip that target to this card", "take control")) return opp.MonstersOnField.Any();
        if (t.Contains("take on the atk and def")) return opp.MonstersOnField.Any(m => m.FaceUp && d.Atk(m) > d.Atk(c));   // Relinquished: their best, face-up
        if (t.Contains("equip this card to that target")) return c.OnField && !KeepForContact(d, c);  // Union monsters (Y-Dragon Head), not while a contact fusion needs them
        if (t.Contains("change this card to face-down")) return d.Phase == Phase.Main2 && opp.MonstersOnField.Count() >= 2;   // Guardian Sphinx: flips next turn
        if (t.Contains("destroy all other cards on the field")) return opp.FieldCards.Count() > mine.FieldCards.Count(f => f != c);   // Judgment Dragon
        if (t.Contains("special summon")) return mine.FreeMonsterZones > 0;
        return false;
    }

    /// "Tribute 1 monster ... inflict damage" (Man-Thro' Tro', Shadowpriestess of Ohm, Linear Accelerator Cannon): a monster paid for burn.
    static bool BurnsBody(string t) => System.Text.RegularExpressions.Regex.IsMatch(t, @"tribut(e|ing) 1 [^.;]*monster[^.]*inflict [^.]*damage to your opponent");

    /// The damage such a text does right now: its number, or (half) the ATK of the weakest monster we would pay.
    int Burn(Duel d, string t, Card self)
    {
        if (!BurnsBody(t) || d.Forbidden(Q.TakeEffectDamage, null, 1 - me) || d.Allowed(Q.DamageIsGain, null, 1 - me)) return 0;   // Des Wombat, Prime Material Dragon
        var n = System.Text.RegularExpressions.Regex.Match(t, @"inflict (\d+)(,(\d+))? (points of )?damage to your opponent");
        var each = System.Text.RegularExpressions.Regex.Match(t, @"for each (\w+) monsters? in your graveyard");   // Flame Spirit Ignis
        int times = each.Success ? Me(d).Grave.Count(g => g.Data.IsMonster && g.Data.Attribute.ToLowerInvariant() == each.Groups[1].Value) : 1;
        if (n.Success) return times * int.Parse(n.Groups[1].Value + n.Groups[3].Value);
        // What we would pay: not the card itself (Castle Gate), nor one with no ATK to burn with; the weakest, as the pick takes it.
        int atk = Me(d).MonstersOnField.Where(m => m != self && !IsGod(m) && m.Data.Atk > 0).Select(m => m.Data.Atk).DefaultIfEmpty(0).Min();
        return t.Contains("equal to half that monster's") ? atk / 2 : t.Contains("equal to that monster's") ? atk : 0;
    }

    /// A spell that only adds cards to the hand (Pot of Greed, searches, recoveries).
    static bool Fills(Card c)
    {
        var t = c.Data.Desc.ToLowerInvariant();
        return c.Data.Is("Normal") && (t.Contains("draw") || t.Contains("to your hand")) && !Has(t, "discard", "each player", "banish all", "add all cards", "destroy", "special summon");
    }

    /// 1 in 8 "skip this activation", only while the opponent controls Magic Jammer.
    bool SkipRoll(Duel d) => Opp(d).SpellsOnField.Any(c => c.Name == "Magic Jammer") && rng.Int(8) == 0;

    /// A one-monster removal Spell on their last monster, when the attack it opens is one we could not make anyway: an
    /// attacker ready this turn (on the field, or a Normal Summon still to come that would go in Attack Position) and
    /// their monster face-down or too strong for it (user 2026-12-06). Its destroy clause must name a monster and not
    /// "all"/"your"/"both" (2026-12-06 review: MST / De-Spell / Nobleman of Extermination destroyed the CPU's own set
    /// card); no discard cost (Tribute to The Doomed threw away the attacker it was for); no attack lock on the field.
    bool OpensAttack(Duel d, Card c)
    {
        var does = Does(d, c) ?? TheirLoss(d, c);
        if (does == null || !System.Text.RegularExpressions.Regex.IsMatch(does, @"^destroy (1|the 1|that|the opponent's) ")) return false;
        var first = does.Split(';')[0];
        if (!first.Contains("monster") || Has(first, "all ", "your", "both") || c.Data.Desc.ToLowerInvariant().Contains("discard")) return false;
        Player mine = Me(d), opp = Opp(d);
        if (d.Phase != Phase.Main1 || d.Turn <= 1 || opp.MonstersOnField.Count() != 1) return false;
        if (mine.FieldCards.Concat(opp.FieldCards).Any(f => f.FaceUp && Has(f.Data.Desc.ToLowerInvariant(), "cannot attack", "cannot declare an attack"))) return false;
        var ready = mine.MonstersOnField.Where(m => m.FaceUp && !m.Defense && d.CanAttack(m)).Select(d.Atk).ToList();
        if (!Done("s") && mine.FreeMonsterZones > 0)
            ready.AddRange(mine.Hand.Where(h => h.Data.IsMonster && h.Data.Level <= 4 && h.Data.Atk > 0 && !IsExodia(h) && !WantsDefense(d, h.Data.Atk, h.Data.Def)).Select(h => h.Data.Atk));
        if (ready.Count == 0) return false;
        var them = opp.MonstersOnField.First();
        return !them.FaceUp || !Beats(d, ready.Max(), them);   // a face-up one we beat in battle needs no Spell
    }

    /// Only the original cards have an effect summary. A later Spell that destroys THEIR cards (Smashing Ground, Lightning Vortex,
    /// Burst Stream of Destruction, Dark Magic Attack) is read from its own text instead, so the rules for the original removal
    /// hold for it (2026-12-23: 330 rival decks ran Smashing Ground, the rules never played it). Null when it would destroy nothing.
    string? TheirLoss(Duel d, Card c)
    {
        if (!c.Data.IsSpell || !c.Data.Desc.Contains("your opponent controls")) return null;
        var t = c.Data.Desc.ToLowerInvariant();
        if (System.Text.RegularExpressions.Regex.Match(t, @"destroy (the 1|all) [^.;]*?(monsters?|spells and traps) your opponent controls") is not { Success: true } m) return null;
        if (m.Groups[2].Value.StartsWith("spell")) return t;
        var hit = Opp(d).MonstersOnField.Where(x => x.FaceUp || !m.Value.Contains("face-up")).ToList();
        if (t.Contains("highest def")) hit = hit.OrderByDescending(d.Def).Take(1).ToList();
        return hit.Any(x => !Immune(d, x, c, destroys: true)) ? t : null;
    }

    bool GenericSpellOk(Duel d, Card c)
    {
        var does = Does(d, c);
        // Future Fusion: the original planner has no entry for it, so Classic never played it (review 2026-12-12). Only this
        // kind (no cost, nothing to lose): OffSide already drops one with nothing it could make. Classic-only on purpose:
        // PlusSpellOk asks this first, and Plus has its own rules for Fusion Spells (a wider "Fusion Summon" match here made
        // Classic pay half its LP for Cybernetic Fusion Support and Plus skip its LP-cost hold).
        if (does == null && FutureFusion(c) && Brain == Brain.Classic) return Me(d).FreeMonsterZones > 0;
        does ??= TheirLoss(d, c);
        if (does == null) return false;
        var opp = Opp(d); var mine = Me(d);
        // Equip Spells outside the original list: boosts go on our face-up monster, weakeners on theirs (every brain).
        if (c.Data.Is("Equip") && !does.Contains("control"))
            return does.Contains("gain") ? mine.MonstersOnField.Any(m => m.FaceUp) : does.Contains("lose") || does.Contains("cannot") ? opp.MonstersOnField.Any(m => m.FaceUp) : false;
        if (does.Contains("destroy") && does.Contains("monster"))
            return opp.MonstersOnField.Count() > mine.MonstersOnField.Count() || OppBestAtk(d) > MyBest(d)
                // user 2026-12-06: one-monster removal on their last monster opens a direct attack this turn (the CPU
                // summoned first, then 1 vs 1 held Nobleman of Crossout all duel). Not when its destroy clause says "all"/"your"/
                // "both": that also hits our attacker or costs us.
                || OpensAttack(d, c);
        if (does.Contains("destroy")) return opp.SpellsOnField.Any();
        if (does.Contains("control")) return opp.MonstersOnField.Any();
        if (does.Contains("special summon")) return mine.FreeMonsterZones > 0;
        if (does.Contains("damage")) return true;
        return false;
    }

    /// Classic+: a Defense monster that could switch to attack turns this Battle Phase into lethal.
    int LethalPush(Duel d, Prompt p)
    {
        var now = Me(d).MonstersOnField.Where(c => c.FaceUp && !c.Defense).Select(d.Atk).ToList();
        var extra = p.Options.Where(o => o.Card != null && !Done("p" + o.Card.Uid) &&
            (o.Act == Act.FlipSummon && !WipesPieces(d, o.Card) || (o.Act == Act.ChangePos && o.Card.FaceUp && o.Card.Defense))).ToList();
        if (extra.Count == 0 || Score(d, now) / 10 >= Opp(d).Lp) return -1;
        var all = now.Concat(extra.Select(o => o.Card!.FaceUp ? d.Atk(o.Card) : o.Card.Data.Atk)).ToList();
        if (Score(d, all) / 10 < Opp(d).Lp) return -1;
        return Take(p, p.Options.IndexOf(extra[0]), "p" + extra[0].Card!.Uid);
    }

    int PositionChoice(Duel d, Prompt p)
    {
        for (int i = 0; i < p.Options.Count; i++)
        {
            var o = p.Options[i];
            var c = o.Card;
            if (c == null || Done("p" + c.Uid)) continue;
            if (o.Act == Act.ChangePos && c.FaceUp)
            {
                bool def = WantsDefense(d, d.Atk(c), d.Def(c));
                if (def != c.Defense) return Take(p, i, "p" + c.Uid);
            }
            if (o.Act == Act.FlipSummon && !WantsDefense(d, c.Data.Atk, c.Data.Def) && !WipesPieces(d, c)) return Take(p, i, "p" + c.Uid);
        }
        return -1;
    }

    // ---------------------------------------------------------------- Battle Phase

    /// A piercing attacker gets its damage through a wall battle can't destroy.
    bool PiercesWall(Duel d) => !OldBattle && Me(d).MonstersOnField.Any(a => a.FaceUp && !a.Defense && d.CanAttack(a) && d.Pierces(a)
        && Opp(d).MonstersOnField.Any(t => t is { FaceUp: true, Defense: true } && d.Atk(a) > d.Def(t) && d.BattleProof(a, t)));

    int Battle(Duel d, Prompt p)
    {
        // Attack executor: weakest attacker first; direct if possible, else the target it beats by the most.
        // A monster that raises its own ATK in the Battle Phase, for nothing, does so before anyone attacks (Speed Warrior).
        if (!OldBattle && Find(p, o => o.Act == Act.Activate && o.Card is { Loc: Loc.Monster, FaceUp: true } u && !Done("b" + u.Uid) && d.CanAttack(u)
            && u.Data.Desc.Contains("its ATK become double", StringComparison.OrdinalIgnoreCase)) is >= 0 and var boost) return Take(p, boost, "b" + p.Options[boost].Card!.Uid);
        // Attack executor: weakest attacker first; direct if possible, else the target it beats by the most.
        var attackers = p.Options.Where(o => o.Act == Act.Attack).Select(o => o.Card!).Distinct().OrderBy(d.Atk);
        foreach (var a in attackers)
        {
            int direct = Find(p, o => o.Act == Act.Attack && o.Card == a && o.Target == null);
            if (direct >= 0 && WorthPrice(d, a, null)) return direct;
            int atk = d.Atk(a); var good = new List<(int i, int margin, int guard)>();
            for (int i = 0; i < p.Options.Count; i++)
            {
                var o = p.Options[i];
                if (o.Act != Act.Attack || o.Card != a || o.Target == null) continue;
                int g = Guard(d, o.Target);
                if (atk > g && !Walled(d, o.Target, a)) good.Add((i, atk - g, g));
            }
            foreach (var (i, _, _) in good.OrderByDescending(x => x.margin).ThenByDescending(x => x.guard))
                if (!Backfires(d, a, p.Options[i].Target!) && WorthPrice(d, a, p.Options[i].Target)) return i;
        }
        // No way out of the Battle Phase while a monster must attack (Berserk Gorilla, Staunch Defender): attack with it.
        int end = Find(p, o => o.Act == Act.ToMain2);
        if (end >= 0) return end;
        var must = Enumerable.Range(0, p.Options.Count).Where(i => p.Options[i].Act == Act.Attack).ToList();   // into whatever costs least
        if (!OldBattle && must.Where(i => p.Options[i].Card!.Var("mustattack") == d.Turn).ToList() is { Count: > 0 } owing) must = owing;   // the one that has to, not a bystander
        return must.Count == 0 ? -1 : OldBattle ? must[0] : must.MinBy(i => p.Options[i].Target is { } t ? Math.Max(0, Guard(d, t) - d.Atk(p.Options[i].Card!)) : -1);
    }

    // ---------------------------------------------------------------- responses

    int Respond(Duel d, Prompt p)
    {
        // Hand trap path: Kuriboh when about to take battle damage.
        int kuri = Find(p, o => o.Card?.Name == "Kuriboh" && o.Card.Loc == Loc.Hand);
        if (kuri >= 0 && d.Attacker != null && d.Attacker.Controller != me) return kuri;
        // Classic+: the opponent's card is about to destroy Spells/Traps: what of ours can still go off, goes off now
        // (a Set card lost to Heavy Storm did nothing).
        if (Brain != Brain.Classic && !Legacy && SpellsThreatened(d))
        {
            int save = Find(p, o => o.Act == Act.Activate && o.Card is { OnField: true, FaceUp: false } && !Doubled(d, o) && !HelpsThem(o.Card));
            if (save >= 0) return save;
        }
        // Classic+: monster quick effects (Necro Gardna from the GY...) answer by the same text rules as traps.
        if (Brain != Brain.Classic && !Legacy)
        {
            int q = Find(p, o => o.Act == Act.Activate && o.Card is { Data.IsMonster: true } mc && mc.Name != "Kuriboh" && !Doubled(d, o) && Approve(d, mc));
            if (q >= 0) return q;
        }
        // Royal Oppression face-up on either side: 800 LP for a Special Summon worth stopping
        if (Find(p, o => o.Act == Act.Activate && o.Card is { Name: "Royal Oppression", FaceUp: true }) is >= 0 and var ro && Me(d).Lp >= 1600 && d.Window is { } sw
            && (sw.Kind == EvKind.Summoned ? sw.Card!.Controller != me && d.Atk(sw.Card) >= 1500
                : sw.Link is { } sl && sl.Player != me && sl.X.T.Where(t => t.Data.IsMonster).Select(t => t.Data.Atk).DefaultIfEmpty(9999).Max() >= 1500)) return ro;
        // First face-down Spell/Trap in zone order whose approval passes. A shield that only stops the attack (Kunai
        // with Chain, Negate Attack, Waboku) waits behind an approved one that also destroys or burns (Mirror Force,
        // Magic Cylinder): only one answers an attack (Shields), and the stop-only card used up the better answer
        // (2026-12-05 review: Kunai, then Mirror Force held back with one attacker left).
        int stopOnly = -1;
        foreach (var c in Me(d).Spells)
        {
            if (c == null || c.FaceUp) continue;
            int i = Find(p, o => o.Act == Act.Activate && o.Card == c);
            if (i < 0) continue;
            if (!c.Data.IsTrap && !c.Data.Is("Quick-Play")) continue;
            // A lock worth playing, but a Set card that destroys the monster can go now: that one instead, the lock stays
            // for later (user 2026-12-03: Mirror Force, not Spellbinding Circle, on the attack).
            if (IsLock(c) && KillFor(d, p) is >= 0 and var k && Approve(d, c)) return k;
            // A second copy of a card already on this chain hits the same thing twice (two Spellbinding Circles on one
            // monster): every brain.
            if (Doubled(d, p.Options[i])) continue;
            if (!Approve(d, c)) continue;
            if (Shield(c) && !Has(c.Data.Desc.ToLowerInvariant(), "destroy", "inflict direct damage", "damage to your opponent")) { if (stopOnly < 0) stopOnly = i; continue; }
            return i;
        }
        if (stopOnly >= 0) return stopOnly;
        return p.Options.Count - 1; // Pass
    }

    bool Approve(Duel d, Card c)
    {
        if (SinksOurs(d, c)) return false;
        if (lists!.Always.Contains(c.Name)) return true;
        if (c.Name == "Royal Oppression") return Me(d).Lp >= 3000 && !d.FieldCards.Any(f => f.FaceUp && f.Name == c.Name);
        var opp = Opp(d); var mine = Me(d);
        var attacker = d.Window?.Kind == EvKind.AttackDeclared ? d.Window.Card : d.Attacker;
        // gone already (Sakuretsu Armor took it): no attack is coming from it (2026-12-03: a Circle then bound the
        // player's other monster before it had attacked)
        if (attacker is { Loc: not Loc.Monster }) attacker = null;
        int incoming = attacker != null && attacker.Controller != me ? d.Atk(attacker) : 0;
        int oppMonsters = opp.MonstersOnField.Count(), myMonsters = mine.MonstersOnField.Count();
        // A Trap that destroys every monster on the field (Torrential Tribute, Justi-Break): only when the player loses
        // more than we do (2026-12-03 review: Torrential wiped the CPU's own La Jinn + Vorse Raider to kill one summoned
        // Gemini Elf). Every brain.
        if (c.Data.IsTrap && c.Data.Desc.ToLowerInvariant() is var wipe && wipe.Contains("destroy all monsters on the field"))
            return WipeFavours(d, c, wipe.Contains("except face-up attack position normal monsters") ? m => !(m.FaceUp && !m.Defense && m.IsNormal()) : _ => true);
        if (Brain != Brain.Classic && PlusApprove(d, c, incoming) is bool plus) return plus;
        switch (c.Name)
        {
            case "Two-Pronged Attack":
                return opp.MonstersOnField.Any(m => m.FaceUp && d.Atk(m) > MyBest(d));
            case "Spellbinding Circle":   // never a second circle on a monster one already binds (every brain)
                return incoming > 0 && attacker != null && !Bound(d, attacker)   // the best of the monsters still free to attack (not one already bound or spent)
                    && incoming >= opp.MonstersOnField.Where(m => m == attacker || d.CanAttack(m) && !Bound(d, m)).Select(d.Atk).DefaultIfEmpty(0).Max();
            case "Ring of Destruction":
                return opp.MonstersOnField.Any(m => m.FaceUp && d.Atk(m) > opp.Lp && d.Atk(m) < mine.Lp);
            case "Reinforcements":
                // only a face-up Attack Position target: the +500 can't reach a Set card, and ATK does nothing for a wall
                return d.AttackTarget is { FaceUp: true, Defense: false } t && t.Controller == me && attacker != null && d.Atk(attacker) - d.Atk(t) is > 0 and < 500;
            case "Snake Fang":   // -500 DEF on the wall our attacker can't get through, when that lets it through
                return d.Window?.Kind == EvKind.AttackDeclared && attacker is { } sf && sf.Controller == me && d.AttackTarget is { FaceUp: true, Defense: true } wall
                    && wall.Controller != me && d.Atk(sf) <= d.Def(wall) && d.Atk(sf) > d.Def(wall) - 500;
            case "Just Desserts":
                return 500 * oppMonsters >= opp.Lp || rng.Int(3) + 1 < oppMonsters;
            case "Magic Thorn":
                return mine.Hand.Any(h => h.Name is "Card Destruction" or "Delinquent Duo");
            case "Mirror Force" or "Waboku":
                return incoming > 0 && (incoming >= mine.Lp || (myMonsters == 0 && oppMonsters >= 2) || mine.Lp < opp.Lp);
            case "Gift of The Mystical Elf":
                return oppMonsters + myMonsters >= 3;
            case "Ceasefire":
                {
                    int Eff(Player pl) => pl.MonstersOnField.Count(m => m.IsEffectMonster());
                    return 500 * (Eff(opp) + Eff(mine)) >= opp.Lp || Eff(opp) - Eff(mine) >= 2;
                }
            case "Aqua Chorus":
                return mine.MonstersOnField.Where(m => m.FaceUp).GroupBy(m => m.Name).Any(g => g.Count() > 1);
            case "Magic Cylinder":
                return incoming > 0 && (incoming * 2 >= opp.Lp || incoming >= mine.Lp || oppMonsters == 1);
        }
        // The original never fires the other ~60 traps (Acid Trap Hole, Magic Jammer...): a set card that just sits
        // there. Every brain uses the Classic+ rule for those (user: the CPU must not hold cards for nothing).
        if (Brain == Brain.Classic) return PlusApprove(d, c, incoming) is true;
        // A negation is for a card that hurts, not the first Spell that comes by (2026-12-23: Goblin Out of the Frying Pan on
        // Upstart Goblin). New cards have no effect summary: their text tells.
        if (d.Window is { Kind: EvKind.Activated, Link: { IsCardActivation: true } nl } && nl.Player != me && c.Data.Desc.Contains("egate the activation"))
            return lists.HighValue.Contains(nl.Card.Name) || Has(Does(d, nl.Card) ?? nl.Card.Data.Desc.ToLowerInvariant(), "destroy", "control", "damage", "special summon", "banish", "remove from play", "negate", "discard", "fusion", "return all", " atk");
        // A trap no rule knows (new cards): fire it at the event it answers (Trap Hole on a summon), not never.
        if (d.WantsThisWindow(c) || Legacy) return d.WantsThisWindow(c);
        // Cards that may go off at any time (Threatening Roar, Hero Barrier, Embodiment of Apophis...) never "want" one
        // window more than another: their text names the moment.
        var txt = c.Data.Desc.ToLowerInvariant();
        if (Has(txt, "cannot declare an attack", "negate 1 attack", "negate the attack", "end the battle phase", "negate the next attack"))
            return incoming > 0 && d.Window?.Kind == EvKind.AttackDeclared && (d.AttackTarget is not { } tg ? incoming >= Math.Min(1000, mine.Lp) : incoming > Guard(d, tg));
        // A face-down flip stops the attack (Book of Moon): on an attacker that would win.
        if (txt.Contains("change that target to face-down"))
            return incoming > 0 && d.Window?.Kind == EvKind.AttackDeclared && (d.AttackTarget is not { } bt ? incoming >= Math.Min(1500, mine.Lp) : incoming > Guard(d, bt));
        // Shrink: halving their monster turns a lost fight into a won one.
        if (c.Name == "Shrink" && d.Window?.Kind == EvKind.AttackDeclared && d.Attacker is { } sa && d.AttackTarget is { FaceUp: true } st)
        {
            if (sa.Controller != me && st.Controller == me) return d.Atk(sa) >= Guard(d, st) && d.Atk(sa) / 2 < Guard(d, st);   // their attack on mine
            if (sa.Controller == me && !st.Defense) return d.Atk(sa) <= d.Atk(st) && d.Atk(sa) > d.Atk(st) / 2;               // mine on their Attack Position monster
            return false;
        }
        // Equip Traps for ours (Metalmorph): when one of ours fights.
        if (Has(txt, "equipped monster", "equipped with this card") && Has(txt, "atk +", "gains", "increases its atk"))
            return d.Window?.Kind == EvKind.AttackDeclared && (d.Attacker?.Controller == me || d.AttackTarget is { FaceUp: true } mt && mt.Controller == me);
        if (txt.Contains("special summon this card"))
            return txt.Contains("during your opponent's main phase")   // Cyber Shadow Gardna: a wall on their turn
                ? d.TurnPlayer != me && d.Phase == Phase.Main1 && mine.FreeMonsterZones > 0
                : d.TurnPlayer == me && d.Window?.Kind == EvKind.MainStart && mine.FreeMonsterZones > 0;
        if (txt.Contains("to your opponent's field"))   // Ojama Trio: fill their zones at the end of their turn
            return d.TurnPlayer != me && d.Window?.Kind == EvKind.EndPhase && opp.FreeMonsterZones >= 3;
        if (txt.Contains("special summon that target") && Has(txt, "in your gy", "in your graveyard"))   // Rite of Spirit
            return mine.FreeMonsterZones > 0 && (d.TurnPlayer != me ? d.Window?.Kind is EvKind.EndPhase or EvKind.AttackDeclared : d.Window?.Kind == EvKind.MainStart);
        if (txt.Contains("negate any monster effects your opponent activates"))   // Harpie's Feather Storm
            return d.Window is { Kind: EvKind.Activated, Link: { } fl } && fl.Player != me && fl.Card.Data.IsMonster;
        return false;
    }

    /// A wipe (`by`) of the monsters `hit` picks out is a good trade when the player loses more than we do: each monster
    /// it really removes counts its best stat plus CardWorth for the card itself, and the wipe card we spend counts as
    /// one more of ours. Not lost: monsters it can't destroy (Wildheart vs a Trap) and the player's monsters our chain
    /// already removes (Trap Hole below it). Any trade is good when it saves the duel: their attack this turn would
    /// finish us now and not after the wipe (2026-12-03 review).
    /// ponytail: stats only, one attacker at a time for lethal; Seer / Judge play the lines out when the board says otherwise.
    bool WipeFavours(Duel d, Card by, Func<Card, bool> hit)
    {
        Player mine = Me(d), opp = Opp(d);
        bool Lost(Card m) => hit(m) && !Immune(d, m, by, true) && !(m.Controller != me && Doomed(d, m));
        int Worth(Card m) => CardWorth + (m.FaceUp ? Math.Max(d.Atk(m), d.Def(m)) : m.Controller == me ? Math.Max(m.Data.Atk, m.Data.Def) : SetGuess);
        var theirs = opp.MonstersOnField.Where(Lost).ToList();
        var ours = mine.MonstersOnField.Where(Lost).ToList();
        if (theirs.Count == 0) return false;
        bool Lethal(IEnumerable<Card> attackers, List<Card> guards)
        {
            int floor = guards.Count == 0 ? 0 : guards.Where(g => g.FaceUp && !g.Defense).Select(d.Atk).DefaultIfEmpty(int.MaxValue).Min();
            return attackers.Any(a => a.FaceUp && !a.Defense && d.CanAttack(a) && d.Atk(a) - floor >= mine.Lp);
        }
        if (d.TurnPlayer != me && d.Phase <= Phase.Battle && Lethal(opp.MonstersOnField, mine.MonstersOnField.ToList())
            && !Lethal(opp.MonstersOnField.Except(theirs), mine.MonstersOnField.Except(ours).ToList())) return true;
        return theirs.Sum(Worth) > ours.Sum(Worth) + CardWorth;
    }

    /// This card would destroy a Spell that monsters die with ("If "Toon World" on the field is destroyed, destroy this card",
    /// either side's) and we lose more than they do: our own Toon Kingdom under Heavy Storm or a new Field Spell, theirs hit by
    /// Mystical Space Typhoon (review 2026-12-24). A rule default only: Seer / Judge still see the play.
    bool SinksOurs(Duel d, Card c)
    {
        if (!Me(d).MonstersOnField.Any(m => m.FaceUp && m.Data.Desc.Contains(" is destroyed, "))) return false;   // cheap way out: the look-ahead asks a lot
        var t = c.Data.Desc.ToLowerInvariant();
        bool field = c.Data.Is("Field") && c.Loc != Loc.Field || t.Contains("all field spell"), all = field || System.Text.RegularExpressions.Regex.IsMatch(t, "destroys? all (of )?(your opponent's )?spell");
        if (!all && !t.Contains("destroy")) return false;
        var hit = (all && !t.Contains("opponent's spell") ? d.FieldCards : Opp(d).SpellsOnField)
            .Where(f => f != c && (field ? f.Loc == Loc.Field : f.Loc is Loc.Spell or Loc.Field)).ToList();
        if (!all) hit = hit.All(f => Falls(d, f, me) > 0) ? hit.Take(1).ToList() : new();   // one target: PickOrder takes another card when there is one
        int Loss(int p) => CardWorth * hit.Count(f => f.Controller == p) + hit.Select(f => Falls(d, f, p)).DefaultIfEmpty(0).Max();
        return hit.Any(f => Falls(d, f, me) > 0) && Loss(me) >= Loss(1 - me);
    }

    /// What `p` loses in monsters that are destroyed with the face-up Spell `f`, by their texts.
    static int Falls(Duel d, Card f, int p) => !f.FaceUp ? 0 : d.P(p).MonstersOnField.Where(m => m.FaceUp
            && System.Text.RegularExpressions.Regex.Match(m.Data.Desc, "\"([^\"]+)\"(?: on the field)? is destroyed, (?:destroy this card|this card is also destroyed)") is { Success: true } tie && d.Called(f, tie.Groups[1].Value))
        .Sum(m => CardWorth + Math.Max(d.Atk(m), d.Def(m)));

    /// One card in ATK points: ai_value.json prices a monster at 0.08 and 1000 ATK at 0.12, so one monster ~ 700 ATK.
    const int CardWorth = 700;

    /// Classic+ trap rules: the original approves ~40 of the 101 traps and never fires the rest (Magic Jammer,
    /// Solemn Judgment, Crush Card...). Null = keep the original rule for this card.
    bool? PlusApprove(Duel d, Card c, int incoming)
    {
        var opp = Opp(d); var mine = Me(d);
        var w = d.Window;
        bool oppTurn = d.TurnPlayer != me;
        var link = w?.Kind == EvKind.Activated && w.Link?.Player != me ? w.Link : null;   // opponent's card on the chain
        var summoned = w?.Kind == EvKind.Summoned && w.Card?.Controller != me ? w.Card : null;
        bool bigSummon = summoned != null && d.Atk(summoned) >= Math.Max(1800, MyBest(d));
        bool strongCard = link != null && (lists!.HighValue.Contains(link.Card.Name) || Has(Does(d, link.Card), "destroy", "control", "damage"));
        int oppAttackers = opp.MonstersOnField.Count(m => m.FaceUp && !m.Defense);
        if (c.Data.IsMonster && Has(c.Data.Desc.ToLowerInvariant(), "when a spell/trap card is activated") && Has(c.Data.Desc.ToLowerInvariant(), "negate the activation")) return link != null && link.IsCardActivation && strongCard;   // Heraklinos
        switch (c.Name)
        {
            case "Magic Jammer" or "Magic Drain" or "Riryoku Field":
                return link != null && link.IsCardActivation && !link.Card.Data.IsTrap && strongCard;
            case "Solemn Judgment":
                return (link != null && link.IsCardActivation && strongCard) || (bigSummon && mine.Lp > 3000);
            case "Seven Tools of the Bandit":
                return link != null && link.IsCardActivation && link.Card.Data.IsTrap;
            case "Horn of Heaven":
                return bigSummon;
            case "Mirror Force":   // "beats my best" means nothing with no monsters: a lone small attacker isn't worth it
                return incoming > 0 && (oppAttackers >= 2 || MyBest(d) > 0 && incoming >= MyBest(d) || incoming >= mine.Lp);
            case "Magic Cylinder":
                return incoming > 0 && (incoming >= 1500 || incoming * 2 >= opp.Lp || incoming >= mine.Lp);
            case "Negate Attack" or "Kunai with Chain" or "Destruction Punch" or "Mask of Weakness" or "Dark Spirit of the Silent":
                return incoming > 0;
            case "Crush Card":
                return opp.MonstersOnField.Any(m => m.FaceUp && d.Atk(m) >= 1500);
            case "Acid Trap Hole":
                return opp.MonstersOnField.Any(m => !m.FaceUp);
            case "Dust Tornado":
                return opp.SpellsOnField.Any() && (w?.Kind == EvKind.EndPhase || opp.SpellsOnField.Any(s => s.FaceUp));
            case "Time Seal" or "Lightforce Sword":
                return oppTurn && w?.Kind == EvKind.EndPhase && opp.Hand.Count > 0;
            case "Windstorm of Etaqua":
                return oppTurn && w?.Kind == EvKind.BattleStart && opp.MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.Atk(m) > MyBest(d));
            case "Ring of Destruction" when !Legacy:   // the finisher, or a big attacker both sides can afford to take the damage of
                return opp.MonstersOnField.Any(m => m.FaceUp && d.Atk(m) >= opp.Lp && d.Atk(m) < mine.Lp)
                    || oppTurn && incoming >= Math.Max(1800, MyBest(d) + 1) && incoming < mine.Lp - 1000 && d.Atk(opp.MonstersOnField.Where(m => m.FaceUp).MaxBy(d.Atk)!) == incoming;
            case "Shadow Spell":   // -700 on their attacker turns a lost fight into a won one, or on their best at a direct attack
                if (d.Window?.Kind != EvKind.AttackDeclared || (d.Window.Card ?? d.Attacker) is not { } sh || sh.Controller == me
                    || d.Atk(sh) < opp.MonstersOnField.Where(m => m.FaceUp).Select(d.Atk).DefaultIfEmpty(0).Max()) return false;
                return d.AttackTarget is { } shT ? shT.Controller == me && (d.Atk(sh) >= Guard(d, shT) && d.Atk(sh) - 700 < Guard(d, shT) || incoming >= 1900) : incoming >= 1500;
            case "Chain Destruction":
                return summoned != null;
            case "Time Machine":
                return w?.Card?.Owner == me;
            case "Michizure" or "Shift" or "Fairy's Hand Mirror" or "Gust" or "Driving Snow" or "Gryphon Wing"
                or "White Hole" or "Anti Raigeki" or "Call of the Grave" or "Fake Trap":
                return true;   // only offered when their own trigger condition holds
        }
        return null;
    }

    static bool Has(string? s, params string[] w) => s != null && w.Any(s.Contains);

    /// A second copy of a card already on this chain, or a lock on an attacker one already holds.
    static readonly HashSet<string> Shields = new() { "Mirror Force", "Waboku", "Negate Attack", "Magic Cylinder", "Sakuretsu Armor", "Draining Shield", "Widespread Ruin", "Threatening Roar", "Hallowed Life Barrier",
        "Kunai with Chain" };   // its Defense Position switch ends the attack (Duel.Battle.cs): user 2026-12-04, Kunai then Magic Cylinder on one attacker

    /// One answer per attack (playtest 2026-11-12: Waboku and Mirror Force fired on the same attack). A second shield
    /// on a chain that already has one, or in a turn Waboku already covers, is kept for the next turn.
    /// Legacy keeps the named list only; otherwise any card whose text stops an attack counts (user 2026-11-16: Mirror
    /// Force then a chained Negate Attack, the second card does nothing).
    bool ShieldSpent(Duel d, Card c) => Shield(c)
        && (d.Chain.Any(l => l.Player == me && Shield(l.Card)) || d.TurnFlags.Contains($"nobattledamage{me}"));

    bool Shield(Card c) => Shields.Contains(c.Name) || !Legacy && c.Data.IsTrap && Has(c.Data.Desc.ToLowerInvariant(),
        "negate the attack", "negate 1 attack", "negate an attack", "end the battle phase", "destroy all attack position",
        "destroy the attacking monster", "take no battle damage", "battle damage you take", "battle damage becomes 0");

    /// A card that only answers an attack, fired before any attack (user 2026-11-16: Waboku at the start of the
    /// opponent's turn, then no attack came). Kept until an attack is declared, unless a card on the chain is about to
    /// destroy it anyway. "Cannot declare an attack" cards (Threatening Roar) are meant to go off before attacks.
    bool TooEarly(Duel d, Card c) => !Legacy && Shield(c) && d.TurnPlayer != me && d.Attacker == null
        && d.Window?.Kind != EvKind.AttackDeclared && !c.Data.Desc.ToLowerInvariant().Contains("cannot declare an attack") && !SpellsThreatened(d);

    /// All it does is good for the opponent (Gift Card, The Gift of Greed): better lost than used.
    static bool HelpsThem(Card c) => System.Text.RegularExpressions.Regex.IsMatch(c.Data.Desc, @"^Your opponent (gains|draws) [^.]*\.?$");

    /// The opponent's card on the chain is about to destroy Spells/Traps.
    bool SpellsThreatened(Duel d) => d.Window is { Kind: EvKind.Activated, Link: { } l } && l.Player != me
        && Has(l.Card.Data.Desc.ToLowerInvariant(), "destroy all spell", "destroy 1 spell", "destroy all spells", "destroy spell", "destroy all set", "spell/trap", "spell or trap");

    /// "Target 1 Spell/Trap on the field; destroy it" (Mystical Space Typhoon, Breaker...) with nothing of theirs to hit
    /// only destroys our own card (playtest 2026-11-20: the rival MST'd its own Legendary Sword). Every brain, look-ahead included.
    /// Their cards a link of ours already targets don't count (user 2.2 feedback 2026-11-29: Dust Tornado then a chained
    /// MST on the same lone set card, the second does nothing).
    bool NoFoeTarget(Duel d, Card c)
    {
        var t = (c.Data.TcgDesc ?? c.Data.Desc).ToLowerInvariant();
        return t.Contains("destroy") && !t.Contains("destroy all") && Has(t, "spell/trap on the field", "spell/trap card on the field", "spell or trap card on the field",
                "spell/trap your opponent controls", "spell/trap card your opponent controls", "spell or trap card your opponent controls")
            && !Opp(d).SpellsOnField.Any(s => s != c && !Doomed(d, s));
    }

    bool Doubled(Duel d, Opt o) => o.Act == Act.Activate && o.Card is { } c && (ShieldSpent(d, c) || TooEarly(d, c) || NoFoeTarget(d, c) || d.Chain.Any(l => l.Player == me && l.Card.Name == c.Name)
        || c.Name == "Spellbinding Circle" && ((d.Window?.Kind == EvKind.AttackDeclared ? d.Window.Card : d.Attacker) is { } a && Bound(d, a)
            // nothing but Defense Position monsters to bind: a wasted card (every brain, look-ahead included)
            || Opp(d).MonstersOnField.Where(m => m.FaceUp).All(m => m.Defense))
        || Wasted(d, c));

    /// A Spell/Trap card activation the field would negate as it resolves (user 2026-12-05: the CPU's own Royal Decree /
    /// Imperial Order, then the Traps / Spells it played next did nothing). Asks the engine's own resolve check about a
    /// face-up copy in its zone: the real card is never touched (Decide runs off the main thread in Godot). Every brain,
    /// look-ahead included. Follows the engine: a Trap chained to an activating Decree counts as negated there too.
    static bool SelfNegated(Duel d, Card c)
    {
        if (c.Data.IsMonster || c.Loc is not (Loc.Hand or Loc.Spell or Loc.Field) || c.FaceUp) return false;
        if (StopsOwn(d, c, null)) return true;   // Light and Darkness Dragon negates our own cards too
        var copy = new Card(c.Uid, c.Data, c.Owner) { Controller = c.Controller, Zone = c.Zone, TempName = c.TempName, FaceUp = true,
            Loc = c.Loc != Loc.Hand ? c.Loc : c.Data.Is("Field") ? Loc.Field : Loc.Spell };
        return d.Negated(copy);
    }

    /// Keeps a monster from attacking without removing it (Spellbinding Circle, Nightmare Wheel...; not Shadow Spell,
    /// whose text here only lowers ATK and fixes the position).
    static bool IsLock(Card c) => !c.Data.IsMonster && (c.Name == "Spellbinding Circle"
        || c.Data.Desc.Contains("cannot attack", StringComparison.OrdinalIgnoreCase) && c.Data.Desc.Contains("target", StringComparison.OrdinalIgnoreCase));

    /// `by` can't get rid of `m`: unaffected by it, or (a destroy card) `m` can't be destroyed by it. Asks the card rules
    /// as the engine would mid-destruction, then puts Duel.Affecting / Destroyer back (the AI must not change the duel).
    static bool Immune(Duel d, Card m, Card by, bool destroys)
    {
        var (aff, des, res) = (d.Affecting, d.Destroyer, d.Resolving);
        try
        {
            d.Destroyer = by;
            // 2026-12-03: as if `by` resolved now, targeting `m` when its text targets ("Target the attacking monster"), so
            // Different Dimension Dragon reads Sakuretsu Armor as able to destroy it and Mirror Force as not.
            d.Resolving = System.Text.RegularExpressions.Regex.IsMatch(by.Data.Desc, @"\btarget\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                ? new Link { Card = by, X = new Ctx { T = { m } } } : null;
            return d.Unaffected(m, by) || destroys && d.Forbidden(Q.DestroyByEffect, m);
        }
        finally { (d.Affecting, d.Destroyer, d.Resolving) = (aff, des, res); }
    }

    /// The rules' default only: a Set Trap / Quick-Play of ours that can go now and destroys or banishes the monster this
    /// window is about (Mirror Force, Sakuretsu Armor, Trap Hole...), and can really get rid of it (not one that can't be
    /// destroyed by effects or is unaffected by that card): the option index, or -1. Seer and the judge still weigh the
    /// lock against it by playing both out (user 2026-12-03: weigh outcomes, don't hard-code).
    int KillFor(Duel d, Prompt p)
    {
        var w = d.Window?.Kind is EvKind.Summoned or EvKind.AttackDeclared or EvKind.Flipped ? d.Window.Card : null;
        if (w is not { Loc: Loc.Monster } || w.Controller == me) return -1;
        return Find(p, o => o.Act == Act.Activate && o.Card is { OnField: true, FaceUp: false } k && !IsLock(k)
            && (k.Data.IsTrap || k.Data.Is("Quick-Play")) && FreeKill(k.Data.Desc.ToLowerInvariant())
            && !Immune(d, w, k, k.Data.Desc.Contains("destroy", StringComparison.OrdinalIgnoreCase)) && !Doubled(d, o));
    }

    /// Removes the opponent's monster and costs us nothing beyond the card (2026-12-03 review: the swap fired Ring of
    /// Destruction at 1800 LP and Destruction Ring on the CPU's own monster; Call Of The Haunted's "is destroyed" read as
    /// removal). Out: damage to both players, LP / discard costs, our own monsters or Graveyard, "all monsters on the
    /// field"; a "destroy all" only in the "opponent's Attack Position monsters" form (Mirror Force).
    static bool FreeKill(string txt) => Has(txt, "destroy", "banish", "remove from play") && txt.Contains("monster") && txt.Contains("opponent")
        && !Has(txt, "spell", "trap card", "both", "pay ", "discard", "you control", "your graveyard", "from your graveyard", "all monsters on the field")
        && (!txt.Contains(" all ") || MassAttackKill(txt));

    /// Only lowers the ATK of the opponent's monsters (Skull Dice, Mask of Weakness).
    static bool AtkDrop(string txt) => txt.Contains("atk") && Has(txt, "opponent", "attacking") && Has(txt, "lose", "decrease", "reduce", "subtract")
        && !Has(txt, "destroy", "banish", "return", "negate", "special summon", "equip", "damage");

    static bool MassAttackKill(string txt) => System.Text.RegularExpressions.Regex.IsMatch(txt, @"destroy all[^.]*(attack position[^.]*opponent|opponent[^.]*attack position)");

    /// Already dealt with by us: our lock holds it, or a card of ours on the chain targets it or destroys it as it
    /// resolves (Trap Hole on its summon, Sakuretsu Armor on its attack).
    bool Doomed(Duel d, Card m) => Bound(d, m) || d.Chain.Any(l => l.Player == me && !l.Negated
        && (l.X.T.Contains(m) || l.X.Ev?.Card == m && Has(l.Card.Data.Desc.ToLowerInvariant(), "destroy", "banish", "return")));

    /// A second answer to one monster (playtest 2026-11-20, again: Spellbinding Circle and then Trap Hole on the same
    /// monster): a lock with only doomed monsters to hold, or a one-monster removal of the doomed monster this window
    /// is about. Every brain, judge and look-ahead included.
    bool Wasted(Duel d, Card c)
    {
        if (OffSide(d, c)) return true;
        // our own card or Summon is no target for a negation (Disarm, Vanquishing Light)
        if (d.Window is { } own && (own.Kind == EvKind.Activated && own.Link?.Player == me && c.Data.Desc.ToLowerInvariant().Contains("negate the activation")
            || own.Kind == EvKind.Summoned && own.Summoner < 0 && own.Card?.Controller == me && c.Data.Desc.Contains("negate the Summon"))) return true;
        var opp = Opp(d).MonstersOnField.Where(m => m.FaceUp).ToList();
        if (IsLock(c))
            if (opp.Count > 0 && opp.All(m => Doomed(d, m))) return true;
        var txt = c.Data.Desc.ToLowerInvariant();
        // Mirror Force and its kin: every Attack Position monster it would hit is already ours (2026-12-03: Seer
        // chained Mirror Force onto its own Spellbinding Circle on a lone attacker).
        bool mass = MassAttackKill(txt);
        bool destroys = txt.Contains("destroy");   // "destroy ... and banish" still needs the destruction to land
        if (mass && Opp(d).MonstersOnField.Where(m => !m.Defense).ToList() is { Count: > 0 } hit && hit.All(m => Doomed(d, m) || Immune(d, m, c, destroys))) return true;
        // Chaining onto our own link, the window is that link's activation: judge the event the chain answers
        // (playtest 2026-12-03: Spellbinding Circle on the summon, then Trap Hole chained on the same monster).
        var ev = d.Window?.Kind == EvKind.Activated && d.Chain.Count > 0 ? d.Chain[0].X.Ev ?? d.Window : d.Window;
        // An ATK drop for an attacker it can't touch, or when it can touch none of their monsters (2026-12-23: Skull Dice into Elemental HERO Wildheart)
        if (AtkDrop(txt) && (ev is { Kind: EvKind.AttackDeclared, Card: { Loc: Loc.Monster } hitter } && hitter.Controller != me && Immune(d, hitter, c, false)
            || opp.Count > 0 && opp.All(m => Immune(d, m, c, false)))) return true;
        // A one-monster removal of the monster this window is about, when that one is already dealt with or the card
        // can't touch it (Elemental HERO Wildheart, unaffected by Traps, hit by Sakuretsu Armor: 2026-12-03 matrix).
        return ev?.Card is { } w && w.Controller != me && w.Loc == Loc.Monster && (Doomed(d, w) || FreeKill(txt) && Immune(d, w, c, destroys))
            && ev.Kind is EvKind.Summoned or EvKind.AttackDeclared or EvKind.Flipped
            && Has(txt, "destroy", "banish", "return") && !Has(txt, "all ");
    }

    /// A one-monster Spell/Trap whose only legal targets sit on the wrong side (user 2026-11-21: Reinforcements, then a
    /// targetsides run found Legendary Sword / Dark Energy / Salamandra on the player's monsters, Book of Moon, Nobleman
    /// of Crossout, Shrink and Ring of Destruction on the CPU's own). Boosts need a face-up monster of ours that fits
    /// the "A Warrior-Type / FIRE monster" line; harm needs one of theirs.
    static bool FutureFusion(Card c) => c.Data.Desc.Contains("Fusion Materials listed on it from your Main Deck", StringComparison.OrdinalIgnoreCase);

    bool OffSide(Duel d, Card c)
    {
        if (c.Data.IsMonster) return false;
        if (SelfNegated(d, c)) return true;
        // A plain burn or heal that the field turns round (Prime Material Dragon; Darklord Nurse Reficule, Bad Reaction to Simochi)
        if (!c.Data.IsMonster && System.Text.RegularExpressions.Regex.IsMatch(c.Data.Desc, @"^Inflicts? \d+[^.]*[Dd]amage to your opponent[^.]*\.?$") && d.Allowed(Q.DamageIsGain, null, 1 - me)) return true;
        if (!c.Data.IsMonster && System.Text.RegularExpressions.Regex.IsMatch(c.Data.Desc, @"^(Increases? your Life Points by|Gain) \d+[^.]*\.?$") && d.Allowed(Q.GainIsDamage, null, me)) return true;
        // the same Field Spell over our own face-up copy: it only sends the first one to the GY (user 2026-12-04, every brain)
        if (c.Data.Is("Field") && c.Loc != Loc.Field && Me(d).FieldZone is { FaceUp: true } fz && fz.Name == c.Name) return true;
        var t = c.Data.Desc.ToLowerInvariant();
        // Their field turned face-down while ours is the stronger one already (2026-12-31: Swords of Concealing Light on a lone Kuriboh)
        if (t.Contains("change all monsters your opponent controls to face-down") && c.Loc == Loc.Hand && OppBestAtk(d) < MyBest(d)) return true;
        // Turn after turn for nothing: Card Shuffle's 300 LP, Senet Switch's move
        if (c.FaceUp && c.OnField && c.Data.IsSpell && Has(t, "shuffle either your or your opponent's deck", "to an adjacent (horizontal) unoccupied monster")) return true;
        // Mass Driver: Tokens and small monsters only, unless it ends the Duel (like MonsterFxOk)
        if (c.Data.IsSpell && System.Text.RegularExpressions.Regex.Match(t, @"^tribute 1 monster [^.]*inflict (\d+)") is { Success: true } burn && Opp(d).Lp > int.Parse(burn.Groups[1].Value)
            && Me(d).MonstersOnField.Where(m => !IsGod(m)).Select(m => Math.Max(d.Atk(m), d.Def(m))).DefaultIfEmpty(int.MaxValue).Min() > 1000) return true;
        // "send the Fusion Materials listed on it from your Main Deck" (Future Fusion) with no Fusion whose materials are all
        // in the Deck: it shows nothing and sits in a zone all duel (review 2026-12-12: Plus/Seer played it with 0-1 Cyber Dragon).
        // A Fusion that sends all our other cards away on its Fusion Summon doesn't count: it sends this card too and is
        // destroyed with it (Chimeratech Overdragon, official ruling), taking our field along.
        if (FutureFusion(c) && !Me(d).Extra.Any(f => f.Data.IsFusion && !f.Data.Desc.Contains("send all other cards you control", StringComparison.OrdinalIgnoreCase)
                && d.Recipes(f).Any(r => d.Completable(r, 0, Me(d).Deck.ToList(), true)))) return true;
        var mine = Me(d).MonstersOnField.Where(m => m.FaceUp && BoostFits(d, c, m));
        if (c.Name is "Reinforcements" or "Castle Walls" or "Rush Recklessly" or "The Reliable Guardian"
            || Has(t,"equipped with this card increases", "equipped monster gains", "monster equipped with this card increases"))
        {
            var only = System.Text.RegularExpressions.Regex.Match(t, @"\ban? ([a-z]+)(?:-type)? monster equipped");
            return !mine.Any(m => !only.Success || only.Groups[1].Value is var k && (d.Race(m).Equals(k, StringComparison.OrdinalIgnoreCase) || d.Attr(m).Equals(k, StringComparison.OrdinalIgnoreCase)));
        }
        var theirs = Opp(d).MonstersOnField;
        if (c.Name == "Nobleman of Crossout") return !theirs.Any(m => !m.FaceUp);
        if (c.Name is "Book of Moon" or "Shrink" or "Ring of Destruction" or "Snake Fang") return !theirs.Any(m => m.FaceUp);
        return false;
    }

    /// One of our own face-up monsters negates this card of ours (Freed the Matchless General: a Spell that targets him).
    static bool StopsOwn(Duel d, Card src, Card? target) => d.P(src.Controller).MonstersOnField.Any(m => m.FaceUp && d.S(m)?.StopsOwn is { } f && !d.Negated(m) && f(d.X(m), src, target));

    /// A one-stat boost only helps a monster in the position that uses that stat: +DEF (Castle Walls, The Reliable
    /// Guardian) a Defense Position one, +ATK (Reinforcements, Rush Recklessly) an Attack Position one (user 2026-12-04:
    /// Castle Walls on the CPU's own Attack Position monster). Every other card fits any monster.
    static bool BoostFits(Duel d, Card src, Card m) => !StopsOwn(d, src, m) && src.Name switch
    {
        "Castle Walls" or "The Reliable Guardian" => m.Defense,
        "Reinforcements" or "Rush Recklessly" => !m.Defense,
        // 2026-12-05: Kay'est destroys the other Equip Spells on the monster: never on one carrying our own
        "Rod of Silence - Kay'est" => !d.EquipsOf(m).Any(e => e != src && e.Controller == src.Controller && e.Data.IsSpell && e.Data.Is("Equip")),
        _ => true,
    };

    /// A face-up lock (Spellbinding Circle, Invitation to a Dark Sleep...) already holds this monster.
    static bool Bound(Duel d, Card m) => d.FieldCards.Any(f => f.FaceUp && f.Var("target") == m.Uid + 1);

    // ---------------------------------------------------------------- picks and positions

    int Position(Duel d, Prompt p)
    {
        var c = p.Source ?? p.Options[0].Card;
        bool def = c != null && WantsDefense(d, c.Data.Atk, c.Data.Def);
        // "The ATK/DEF of this card become the ATK/DEF of the attacking monster" (Cyber Shadow Gardna): in Attack Position it
        // meets the attacker's ATK and trades; in Defense it gets the attacker's DEF and is destroyed (2.5.2 review).
        if (c != null && c.Data.Desc.Contains("become the ATK/DEF of the attacking monster", StringComparison.OrdinalIgnoreCase)) def = false;
        // "?" that its Materials or what it banished make big (UFOroid Fighter, Evil Dragon Ananta): the printed 0 sent it to Defense
        if (c != null && c.Data.Atk < 0 && Has(c.Data.Desc, "combined original ATK", "number of monsters you removed")) def = false;
        int i = Find(p, o => o.Arg == (def ? 1 : 0));
        return i >= 0 ? i : 0;
    }

    /// Tribute order: Sangan, Witch of the Black Forest, then lowest DEF + 2*ATK.
    /// A God is never Tribute fodder, and a monster on the field counts at the ATK / DEF it has there (playtest
    /// 2026-11-12: Ra's printed ATK is 0, so the CPU Tributed its 4000 ATK Ra for Summoned Skull).
    /// A monster taken from the opponent (Change of Heart, Brain Control, Snatch Steal) goes first, their strongest first:
    /// it costs us nothing and them their best card (user 2026-12-03). One whose own effect fires for its owner when it is
    /// sent to the GY / Tributed (their Sangan) goes after the other borrowed ones.
    Func<Card, int> TributeValue(Duel d) => c =>
    {
        int v = c.OnField && c.FaceUp ? Math.Max(c.Data.Def, d.Def(c)) + 2 * Math.Max(c.Data.Atk, d.Atk(c)) : c.Data.Def + 2 * c.Data.Atk;
        if (c.OnField && c.Owner != me && !c.IsToken)
        {
            string td = c.Data.Desc.ToLowerInvariant();
            bool helpsOwner = td.Contains("this card is sent to the graveyard") || td.Contains("this card is sent to the gy")
                || td.Contains("this card is tributed") || td.Contains("this card is sent from the field to the");
            return helpsOwner ? -50_000 - v : -100_000 - v;
        }
        return c.Name == "Sangan" ? -2 : c.Name == "Witch of the Black Forest" ? -1 : IsGod(c) ? 1_000_000 : v;
    };

    int[] PickCards(Duel d, Prompt p)
    {
        var (order, n) = PickOrder(d, p);
        return order.Take(n).ToArray();
    }

    /// Every option, most wanted first, and how many of them the rule takes.
    (List<int> order, int n) PickOrder(Duel d, Prompt p)
    {
        int n = Math.Max(p.Min, Math.Min(1, p.Max));
        string text = p.Text.ToLowerInvariant(), does = p.Source != null ? Does(d, p.Source) ?? "" : "";
        static bool Has(string s, params string[] w) => w.Any(s.Contains);
        // Costs (tributes, discards, materials) spend our least valuable cards; hostile effects hit the
        // opponent's best card; everything else (equips, boosts, searches, revives) goes to our best.
        bool cost = Has(text, "to swap" /* Creature Swap: the one we give up */, "tribute", "discard", "send", "material", "cost", "give which of your", "destroy which of your")
            || Has(text, "to the deck") && p.Options.All(o => o.Card is { Loc: Loc.Hand } h && h.Controller == me);   // Disarm, Parry, Respite
        bool hostile = !cost && p.Source?.Name == "Snake Fang" || !cost && (p.Source == null || !lists!.Equips.Contains(p.Source.Name))
            && (Has(text, "destroy", "return", "banish", "remove", "control", "take", "lose", "halve", "face-down defense", "change which monster's battle position") || Has(does, "destroy", "opponent", "control", "return"));
        int Value(Card c)
        {
            if (cost && text.Contains("tribute")) return TributeValue(d)(c);
            if (IsExodia(c) && c.Controller == me && !c.OnField) return 9000;   // never discarded for a cost
            // "unless you Tribute 1 Dragon" (Tyrant Dragon): a revival is worth what it leaves us with (2026-12-24)
            if (c.Loc == Loc.Grave && text.Contains("special summon") && d.ReviveTributes(c, me) is { } dues) return Math.Max(c.Data.Atk, c.Data.Def) - dues.Select(m => Math.Max(d.Atk(m), d.Def(m))).DefaultIfEmpty().Min();
            if (cost && c.Loc == Loc.Hand && c.Controller == me && c.Data.IsMonster)
            {
                // thrown away by an effect, not as a cost, the Dark World comes back: the first to go
                if (text.Contains("discard") && WantsDiscard(c) && p.Source != null && p.Source.Data.Desc.ToLowerInvariant() is var why && Has(why, "each player discards", "then each player", "then discard")) return -1;
                if (c.Data.Atk < 0) return 3500;   // "?" on the card is what its own effect makes of it (Evil Dragon Ananta), not nothing
            }
            if (c.Data.IsMonster) return c.OnField && c.FaceUp ? Math.Max(d.Atk(c), d.Def(c)) : Math.Max(c.Data.Atk, c.Data.Def);
            int hv = Array.IndexOf(lists!.HighValue, c.Name);
            return hv >= 0 ? 5000 - hv * 100 : c.FaceUp ? 1000 : 1500;
        }
        bool Preferred(Card c) => hostile ? c.Controller != me : c.Controller == me || !c.OnField;
        // Fusion Materials: a borrowed monster first (it goes back anyway), then the hand; our own field monster is a body
        // we keep (2.5.1 playtest).
        bool fusionMat = cost && text.Contains("fusion material");
        // Hostile picks: the attacking monster first (Spellbinding Circle on attack); a monster another copy of this card
        // already locks last.
        // A lock on a Defense Position monster stops nothing (playtest 2026-11-09: Spellbinding Circle on a wall).
        bool circle = p.Source?.Name == "Spellbinding Circle";
        // Our own picks in a fight (Reinforcements, Castle Walls...): the monster in the battle, not our best one.
        int Aim(Card c) => !hostile ? (!cost && p.Source != null && c.OnField && !BoostFits(d, p.Source, c) ? -1 : !cost && c.Controller == me && c.OnField && (c == d.AttackTarget || c == d.Attacker) ? 1 : 0) :circle && c.OnField && c.Defense ? -2 : c.Controller != me && c.OnField && (Doomed(d, c) || !c.Data.IsMonster && Falls(d, c, me) > Falls(d, c, 1 - me)) ? -1 : c == d.Attacker && c.Controller != me ? 1
            : c == d.AttackTarget && c.Controller != me && d.Attacker?.Controller == me ? 1   // the monster we attack (Snake Fang, Shrink)
            : p.Source != null && d.FieldCards.Any(f => f != p.Source && f.Name == p.Source.Name && f.Var("target") == c.Uid + 1) ? -1 : 0;
        var order = Enumerable.Range(0, p.Options.Count).OrderByDescending(i => Preferred(p.Options[i].Card!)).ThenByDescending(i => Aim(p.Options[i].Card!))
            .ThenBy(i => !fusionMat || p.Options[i].Card is not { OnField: true } fm ? 0 : fm.Owner != me ? -1 : 1);
        order = cost ? order.ThenBy(i => Value(p.Options[i].Card!)) : order.ThenByDescending(i => Value(p.Options[i].Card!));
        // "Up to N" hostile effects (Penguin Soldier, Kycoo...) take every opponent card they may, and none of ours
        // unless the pick is mandatory.
        // ponytail: never its own card; a stronger CPU would bounce its own monster to shake off a lock or a harmful
        // equip (Spellbinding Circle, Paralyzing Potion) when that is worth more than another bounce of yours.
        if (hostile) n = Math.Clamp(p.Options.Count(o => Preferred(o.Card!)), p.Min, p.Max);
        if (p.Min == 0 && text.Contains("special summon a") && text.Contains("to your opponent's field")) n = 0;   // Nimble Musasabi: no attackers for them
        var list = order.ToList();
        if (p.Source is { Loc: Loc.Hand } big && p.Text.StartsWith("Tribute for ") && Heavy(d, big) is { } heavy) list = list.OrderBy(i => heavy.Contains(p.Options[i].Card!) ? 0 : 1).ToList();
        // Soul Exchange: their best monster is the first Tribute (only one of theirs may go).
        if (cost && text.Contains("tribute") && d.TurnFlags.Contains($"soulexchange{me}")
            && list.Where(i => p.Options[i].Card!.Controller != me).OrderByDescending(i => Math.Max(d.Atk(p.Options[i].Card!), d.Def(p.Options[i].Card!))).FirstOrDefault(-1) is int theirs and >= 0)
        { list.Remove(theirs); list.Insert(0, theirs); }
        return (list, n);
    }
}
