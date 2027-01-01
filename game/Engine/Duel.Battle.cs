namespace PoC.Engine;

// Battle Phase: attack declaration, response window, damage step.
public sealed partial class Duel
{
    async Flow BattlePhase(int round = 0, bool enter = true)
    {
        int tp = TurnPlayer;
        if (enter) {
        TurnFlags.Add($"bp{tp}");   // this turn's Battle Phase was conducted
        battleNo++;
        await Raise(new Ev { Kind = EvKind.BattleStart, Player = tp, Arg = round });   // round 1: Weather Report's second Battle Phase
        }
        while (Phase == Phase.Battle && !TurnFlags.Contains("endbattle") && !TurnFlags.Contains("toend"))
        {
            await OpenQueued();
            if (TurnFlags.Contains("endbattle") || TurnFlags.Contains("toend")) break;
            var opts = BattleOptions(tp);
            var o = await Choose(tp, Ask.Battle, opts, "Battle Phase");
            if (o.Act == Act.ToMain2) break;
            if (o.Act == Act.Attack) await DoAttack(o.Card!, o.Target);
            else if (o.Act == Act.Activate) await ActivateChain(o.Card!, tp, FxOf(o));
            // Battles an effect set up (Super Junior Confrontation): no attack declaration, they just happen.
            while (ForcedBattles.Count > 0 && Phase == Phase.Battle)
            {
                var (fa, ft) = ForcedBattles[0]; ForcedBattles.RemoveAt(0);
                if (fa.Loc == Loc.Monster && ft.Loc == Loc.Monster) await DoAttack(fa, ft, declared: false);
            }
        }
        TurnFlags.Remove("endbattle");
        await Raise(new Ev { Kind = EvKind.BattleEnd, Player = tp });
    }

    int battleNo;
    /// It attacked or was attacked (`battled`: and it came to a battle) in the latest Battle Phase, this stay on the field.
    public bool Fought(Card c, bool battled = false) => battleNo > 0 && c.Var(battled ? "battledbp" : "attackbp") == battleNo;

    public bool CanAttack(Card a)
    {
        if (a.Loc != Loc.Monster || !a.FaceUp || a.Controller != TurnPlayer) return false;
        if (Turn == 1) return false;   // the player who goes first can't attack on their first turn
        if (a.Defense && !Allowed(Q.AttackFromDefense, a)) return false;
        int max = Allowed(Q.DoubleAttack, a) ? 2 : 1;
        if (a.Var("maxatkturn") == Turn) max = Math.Max(max, a.Var("maxatk"));   // Feather Shot, Hero Heart
        if (S(a)?.ExtraAttacks is { } more && !Negated(a)) max += more(X(a));
        if (a.Var("twice") == 1) max = Math.Max(max, 2);   // Evil HERO Infernal Gainer
        if (AttacksEach(a)) max = Math.Max(max, a.Attacks + (AttackTargets(a).Any() ? 1 : 0));
        if (a.Attacks >= max) return false;
        if (a.Var("noattack") >= Turn) return false;
        if (CountActive("The Dark Door") > 0 && (P(a.Controller).MonstersOnField.Any(m => m != a && m.Attacks > 0)
            || TurnFlags.Any(f => f.StartsWith($"door{battleNo}:") && f != DoorKey(a)))) return false;
        return !Forbidden(Q.Attack, a);
    }

    /// The Dark Door: the monsters that attacked in this Battle Phase, noted while it is on the field. One that left still counts
    /// (2026-12-31), and back on the field it is another monster.
    string DoorKey(Card a) => $"door{battleNo}:{a.Uid}:{a.Stint}";
    bool NoteDoor(Card a) => FieldCards.Any(f => f.FaceUp && f.Name == "The Dark Door") && TurnFlags.Add(DoorKey(a));

    public List<Opt> BattleOptions(int tp)
    {
        var o = new List<Opt>();
        var opp = P(1 - tp);
        var must = MustAttack(tp);
        foreach (var a in P(tp).MonstersOnField.ToList())
        {
            if (!CanAttack(a)) continue;
            foreach (var t in AttackTargets(a)) o.Add(new Opt(Act.Attack, a, t));
            if (CanAttackDirectly(a) && must == null) o.Add(new Opt(Act.Attack, a, null));
        }
        foreach (var c in P(tp).Hand.Concat(P(tp).SpellsOnField).Concat(P(tp).MonstersOnField).ToList())
            if (CanActivate(c, tp)) o.Add(new Opt(Act.Activate, c));
        o.AddRange(FxOptions(tp));
        // Staunch Defender, Amazoness Archers: monsters that must attack this turn, if able.
        bool owed = o.Any(x => x.Act == Act.Attack && x.Card!.Var("mustattack") == Turn);
        if (!owed) o.Add(new Opt(Act.ToMain2));
        return o;
    }

    /// Staunch Defender's chosen monster (this turn, still face-up on the field), the only one tp's monsters may attack.
    Card? MustAttack(int tp) => Flags.GetValueOrDefault($"staunch{tp}") is > 0 and var u && Flags.GetValueOrDefault($"staunchturn{tp}") == Turn
        && cards[u - 1] is { Loc: Loc.Monster, FaceUp: true } c && c.Controller != tp ? c : null;

    /// Can attack each of the opponent's monsters once (Wildedge; Amazoness Call for a turn).
    bool AttacksEach(Card a) => (S(a)?.AttackEach == true && !Negated(a)) || a.Var("attackeach") == Turn;

    public readonly List<(Card a, Card t)> ForcedBattles = new();
    Card? tookOver;       // the target of an attack taken over (TakeOverAttack)
    int replayMons;       // the defender's monsters when this attack was declared: another number means a replay
    /// `t` attacks `target` in place of the declared attacker (Mutant Mindmaster).
    public void TakeOverAttack(Card t, Card target)
    {
        SetAttacker(t); AttackTarget = target; TargetWasSet = !target.FaceUp;
        t.Vars[$"hit{target.Uid}"] = Turn; tookOver = target;
        replayMons = P(1 - t.Controller).MonstersOnField.Count();
    }
    /// An effect moved the attack to `t` (Magic-Arm Shield): the monsters it moved don't make a replay.
    public void RedirectAttack(Card t) { AttackTarget = t; TargetWasSet = !t.FaceUp; replayMons = P(t.Controller).MonstersOnField.Count(); }
    /// The attack target can't be attacked by this monster any more (Hero Ring equipped to it): a replay before the Damage Step.
    public void ReplayAttack() => replayMons = -1;
    bool attackCounted;   // the current attack was declared, so a.Attacks already includes it
    public bool SetAtDamage;    // the attack target was face-down at the start of the Damage Step (Adhesive Explosive)
    public bool TargetWasSet;   // the attack target was face-down when the attack was declared (8-Claws Scorpion)
    public bool InDamageStep;   // UI: show the battling monsters' damage-calculation ATK/DEF (CalcAtk) on the field
    readonly List<Action> afterBattle = new();
    /// Undo at the end of this battle's Damage Step ("until the end of the Damage Step").
    public void UntilBattleEnds(Action undo) => afterBattle.Add(undo);

    public IEnumerable<Card> AttackTargets(Card a)
    {
        Querying = a;
        var mons = P(1 - a.Controller).MonstersOnField.Where(t => !Forbidden(Q.BeAttacked, t)).ToList();
        Querying = null;
        if (AttacksEach(a)) mons = mons.Where(t => a.Var($"hit{t.Uid}") != Turn).ToList();
        if (MustAttack(a.Controller) is { } forced) return mons.Contains(forced) ? new[] { forced } : Array.Empty<Card>();
        var must = mons.Where(t => Allowed(Q.MustBeAttacked, t)).ToList();
        return must.Count > 0 ? must : mons;
    }

    public bool CanAttackDirectly(Card a)
    {
        if (Forbidden(Q.DirectAttack, a) || a.Var("nodirect") == Turn) return false;
        if (AttacksEach(a) && a.Attacks > 0) return false;   // Wildedge: once it attacked a monster, no direct attack
        return !AttackTargets(a).Any() || Allowed(Q.DirectAttack, a) || a.Var("direct") == Turn;   // no monster it may attack (Legendary Fisherman alone with Umi): direct
    }

    public int BattleAtk(Card c) => Atk(c);   // Total Defense Shogun attacks from Defense with its ATK (card text)

    /// ATK during damage calculation: continuous "during damage calculation only" changes (Skyscraper, Rampart Blaster).
    public int CalcAtk(Card c, Card? vs, int atk)
    {
        foreach (var (sc, s) in Sources().ToList()) if (s.CalcAtk != null && s.CalcAtk(X(sc), c, vs, atk) is var now && now != atk && !Bars(c, sc)) atk = now;
        atk -= AlienDrain(c, vs);
        return Math.Max(0, atk);
    }

    public int CalcDef(Card c, Card? vs, int def)
    {
        foreach (var (sc, s) in Sources().ToList()) if (s.CalcDef != null && s.CalcDef(X(sc), c, vs, def) is var now && now != def && !Bars(c, sc)) def = now;
        def -= AlienDrain(c, vs);
        return Math.Max(0, def);
    }

    /// A-Counters: "If a monster with an A-Counter battles an Alien monster, it loses 300 ATK and DEF for each A-Counter during damage calculation only."
    int AlienDrain(Card c, Card? vs) => vs != null && c.Counters("a") > 0 && vs.FaceUp && (vs.Name.Contains("Alien") || vs.Data.Archetype == "Alien") ? 300 * c.Counters("a") : 0;

    /// An equip that takes the battle destruction instead of `c` (Bubble Blaster).
    Card? ShieldOf(Card c) => EquipsOf(c).FirstOrDefault(e => e.FaceUp && !Negated(e) && S(e)?.BattleShield?.Invoke(X(e), c) == true);

    async Flow DoAttack(Card a, Card? t, bool declared = true)
    {
        int tp = a.Controller;
        BattleNo++;
        SetAttacker(a); AttackTarget = t; AttackNegated = false; Flags.Remove("lastbdmg0"); Flags.Remove("lastbdmg1");
        if (declared) { a.Attacks++; a.Vars["atkturn"] = Turn; TurnFlags.Add($"attacked{tp}"); }
        bool firstAtDoor = declared && NoteDoor(a);
        attackCounted = declared; tookOver = null;
        if (t != null) a.Vars[$"hit{t.Uid}"] = Turn;
        TargetWasSet = t != null && !t.FaceUp;
        a.PositionChangedThisTurn = true;   // a monster that attacked can't change its battle position this turn
        Card? flipped = null; int flippedStay = 0, stay0 = a.Stint;
        try
        {
            replayMons = P(1 - tp).MonstersOnField.Count();
            if (declared) await Raise(new Ev { Kind = EvKind.AttackDeclared, Card = a, Other = t, Player = tp });
            // Replay (2026-12-03 playtest: Call of the Haunted in answer to an attack): the defender's monster count changed
            // before the Damage Step, so the attack is called off and the attacker may attack again (any target), or not.
            // An attacker that left and was revived (2026-12-31: Mirror Force, then Call of the Haunted) is a new monster: nothing to give
            // back, or it stood at -1 attacks and attacked twice.
            if (declared && !AttackNegated && AttackerStays && Attacker is { Loc: Loc.Monster, FaceUp: true } now && now.Controller == tp && (now == a || tookOver != null)
                && P(1 - tp).MonstersOnField.Count() != replayMons)
            {
                if (now == a) { a.Attacks--; if (firstAtDoor) TurnFlags.Remove(DoorKey(a)); }   // one that took over the attack isn't counted yet
                if ((now == a ? AttackTarget ?? t : tookOver) is { } hit) now.Vars.Remove($"hit{hit.Uid}");
                return;
            }
            if (declared && a.Stint == stay0) a.Vars["attackbp"] = battleNo;   // attacked or was attacked, also if the attack was negated
            if ((AttackTarget ?? t) is { Loc: Loc.Monster } struck) struck.Vars["attackbp"] = battleNo;
            if (!BattleValid(ref a, ref t)) return;

            // Damage step. A face-down defender is turned face-up; its flip effect resolves after damage
            // calculation, even if it was destroyed (recorded PoC duels: Man-Eater Bug, Hane-Hane).
            InDamageStep = true; SetAtDamage = false;   // not the last battle's
            var (t0, stint0) = (t, t?.Stint);
            await Raise(new Ev { Kind = EvKind.DamageStart, Card = a, Other = t, Player = tp });   // "at the start of the Damage Step" (Mystic Swordsman LV2)
            if (!BattleValid(ref a, ref t) || t != null && t == t0 && t.Stint != stint0) return;   // it left and came back (Sand Moth): no longer the monster attacked
            SetAtDamage = t != null && !t.FaceUp;
            if (t != null && !t.FaceUp)
            {
                await Flip(t, triggerFlip: false);
                flipped = t; flippedStay = t.Stint;
                if (!BattleValid(ref a, ref t)) goto turnedUp;   // 2026-12-23: the battle stops here, its Flip effect doesn't (Drillroid, Disc Fighter)
            }
            await Raise(new Ev { Kind = EvKind.DamageCalc, Card = a, Other = t, Player = tp });
            if (!BattleValid(ref a, ref t)) goto turnedUp;
            if (BattleFlags.Contains("nodamagecalc")) goto turnedUp;

            // Damage goes to each monster's controller (Mirror Gate swaps them mid-battle).
            int ca = a.Controller, ct = t?.Controller ?? 1 - ca;
            int atkA = CalcAtk(a, t, BattleAtk(a));
            Card? loser = null, loser2 = null;
            int dmgTo = -1, dmg = 0;
            if (t == null) { dmgTo = ct; dmg = atkA; }
            else if (!t.Defense)
            {
                int atkT = CalcAtk(t, a, Atk(t));
                if (atkA > atkT) { loser = t; dmgTo = ct; dmg = atkA - atkT; }
                else if (atkA < atkT) { loser = a; dmgTo = ca; dmg = atkT - atkA; }
                else if (atkA > 0) { loser = t; loser2 = a; }
            }
            else
            {
                int defT = CalcDef(t, a, Def(t));
                if (atkA > defT) { loser = t; if (Allowed(Q.Piercing, a) || a.Var("pierce") == Turn) { dmgTo = ct; dmg = atkA - defT; } }
                else if (atkA < defT) { dmgTo = ca; dmg = defT - atkA; }
            }
            // Hero Spirit: the shielded player's first battle this turn against an opponent's monster: no battle damage,
            // and the shielded player's monster isn't destroyed by it.
            int shielded = t == null ? (Flags.GetValueOrDefault($"battleshield{ct}") == Turn ? ct : -1)
                : new[] { ca, ct }.FirstOrDefault(p => Flags.GetValueOrDefault($"battleshield{p}") == Turn, -1);
            if (shielded >= 0)
            {
                Flags.Remove($"battleshield{shielded}");
                dmgTo = -1;
                if (loser2?.Controller == shielded) loser2 = null;
                if (loser?.Controller == shielded) (loser, loser2) = (loser2, null);
            }
            // Amazoness Swords Woman: the battle damage its controller would take goes to the opponent instead.
            if (dmgTo >= 0 && new[] { a, t }.Any(m => m != null && m.Controller == dmgTo && m.FaceUp && m.Loc == Loc.Monster && ((S(m)?.ReflectBattleDamage == true && !Negated(m)) || m.Var("reflectdmg") == 1))) dmgTo = 1 - dmgTo;
            // An equip destroyed instead of the loser (Bubble Blaster) may also stop its controller's battle damage.
            foreach (var l in new[] { loser, loser2 })
                if (l != null && ShieldOf(l) is { } sh && S(sh)!.ShieldNoDamage && l.Controller == dmgTo) dmgTo = -1;

            if (t != null && t.Var("hat") == 1) dmgTo = -1;
            int dmgFor = dmgTo;   // whose battle damage it was (decides the source monster)
            if (dmgTo >= 0 && BattleFlags.Contains($"reflect{dmgTo}")) dmgTo = 1 - dmgTo;   // Dimension Wall: the opponent takes it instead
            if (dmgTo >= 0 && dmg > 0)
            {
                bool zero = TurnFlags.Contains($"nobattledamage{dmgTo}") || BattleFlags.Contains($"nodamage{dmgTo}")
                    || (dmgTo == ca && (Allowed(Q.NoBattleDamageToController, a) || a.Var("nodmg") == 1)) || (t != null && dmgTo == ct && t.Var("nodmg") == 1)
                    || (dmgTo == ca && Allowed(Q.NoBattleDamageToController, a))
                    || (t != null && dmgTo == ct && Allowed(Q.NoBattleDamageToController, t));
                if (!zero)
                {
                    var src = dmgFor == ct ? a : t!;
                    foreach (var (sc, s) in Sources().ToList()) if (s.BattleDamage != null) dmg = Math.Max(0, s.BattleDamage(X(sc), src, dmgTo, dmg));
                    if (BattleFlags.Contains($"double{dmgTo}")) dmg *= 2;   // Cross Counter
                    if (src.Var("fixeddmgturn") == Turn && (t == null || src.Var("fixeddmg") == 0)) dmg = src.Var("fixeddmg");   // Dark Scorpion Combination: 400 on direct attacks; Union Attack: 0 on every battle
                    if (src.Var("halfdirect") == Turn && t == null) dmg /= 2;   // Pegasus Wing
                    if (dmgTo != src.Controller && src.Loc == Loc.Monster && S(src)?.EffectDamage == true && !Negated(src)) { await Damage(dmgTo, dmg, src); dmg = 0; }   // Gravekeeper's Vassal: not battle damage
                    int before = P(dmgTo).Lp;
                    await Damage(dmgTo, dmg, src, battle: true);
                    int dealt = before - P(dmgTo).Lp;
                    Flags[$"lastbdmg{dmgTo}"] = dealt; Flags[$"lastbdmgturn{dmgTo}"] = Turn;   // Sinister Seeds
                    if (dealt > 0) await Raise(new Ev { Kind = EvKind.BattleDamage, Card = src, Player = dmgTo, Amount = dealt, Other = src == a ? t : a });
                }
            }

            await Raise(new Ev { Kind = EvKind.AfterCalc, Card = a, Other = t, Player = tp });   // D.D. Warrior Lady
            var dead = new List<Card>();
            foreach (var l in new[] { loser, loser2 })
                if (l != null && l.Loc == Loc.Monster && !TurnFlags.Contains($"nobattledestroy{l.Controller}") && !Forbidden(Q.DestroyByBattle, l))
                {
                    if (ShieldOf(l) is { } sh) { await Destroy(sh, l); continue; }
                    dead.Add(l);
                }
            muted = dead.Where(d => (d == a ? t : a) is { } w && (w.Var("mutekills") == Turn || Sources().ToList().Any(q => q.s.BattleNegate?.Invoke(X(q.c), w, d) == true))).ToList();
            // asked before the first one leaves (Dark Lucius LV8 attacked in a tie)
            bool toDeck = Sources().ToList().Any(q => q.s.BattleToDeck);
            BothFall = dead.Count == 2;
            var banned = dead.Where(d => toDeck && S(d)?.GraveToBanish?.Invoke(X(d), Loc.Monster, true, false) == true || (d == a ? t : a) is { Loc: Loc.Monster, FaceUp: true } w && !Negated(w) && S(w)?.BattleBanish?.Invoke(X(w), d) == true).ToList();
            grouping++;
            foreach (var d in dead)
            {
                Dying = dead.SkipWhile(k => k != d).Skip(1).ToList();
                var winner = d == a ? t : a;
                Flags[$"lastdef{d.Uid}"] = d.Defense ? 1 : 0;
                var owner = d.Owner;
                int stay = d.Stint;
                await Destroy(new[] { d }, winner, battle: true, banish: banned.Contains(d), to: toDeck ? Loc.Deck : Loc.Grave);
                if (d.Loc == Loc.Deck) Shuffle(owner);
                if (d.Stint == stay) continue;   // saved (another card destroyed instead): nothing was destroyed by this battle
                Flags[$"battledead{owner}_{d.Uid}"] = Turn;
                if (winner != null) await Raise(new Ev { Kind = EvKind.BattleDestroyedMonster, Card = winner, Other = d, Player = winner.Controller, Battle = true });
            }
            grouping--; await GroupGone();
            foreach (var f in new[] { a, t }) if (f is { Loc: Loc.Monster }) f.Vars["attackbp"] = f.Vars["battledbp"] = battleNo;
            await Raise(new Ev { Kind = EvKind.AfterDamage, Card = a, Other = t, Player = tp });
        }
        finally
        {
            BothFall = false; Dying = Array.Empty<Card>(); muted.Clear(); Attacker = null; AttackTarget = null; InDamageStep = false; BattleFlags.Clear();
            foreach (var u in afterBattle.ToList()) u();
            afterBattle.Clear();
        }
        turnedUp:
        if (flipped != null) await Flipped(flipped, stale: flipped.Stint != flippedStay);
    }

    /// Would `t` survive losing a battle against `a` (Marshmallon; "by monsters with 1900 or more ATK" cards read the two
    /// battling monsters, so they are set for the question and put back)? `a` null = whoever attacks. Changes nothing.
    public bool BattleProof(Card? a, Card t)
    {
        var (wasA, wasT) = (Attacker, AttackTarget);
        (Attacker, AttackTarget) = (a, t);
        try { return TurnFlags.Contains($"nobattledestroy{t.Controller}") || Forbidden(Q.DestroyByBattle, t); }
        finally { (Attacker, AttackTarget) = (wasA, wasT); }
    }

    /// Both sides' numbers if `a` attacked the face-up `t` now, as the Damage Step counts them (a face-up Mirror Wall halves
    /// the attacker, Steamroid's +500). Changes nothing.
    public (int Atk, int Guard) BattleNumbers(Card a, Card t)
    {
        var (wasA, wasT) = (Attacker, AttackTarget);
        (Attacker, AttackTarget) = (a, t);   // what changes "when it attacks" reads them
        try { return (CalcAtk(a, t, BattleAtk(a)), t.Defense ? CalcDef(t, a, Def(t)) : CalcAtk(t, a, Atk(t))); }
        finally { (Attacker, AttackTarget) = (wasA, wasT); }
    }

    /// The battle damage `a`'s controller takes for attacking the face-up `t`, on the numbers in sight (0 = none):
    /// losing the battle, or winning it against a monster that turns the damage back (Amazoness Swords Woman).
    public int BattleLoss(Card a, Card t)
    {
        bool Reflects(Card m) => m.Var("reflectdmg") == 1 || S(m)?.ReflectBattleDamage == true && !Negated(m);
        if (Allowed(Q.NoBattleDamageToController, a) || a.Var("nodmg") == 1 || TurnFlags.Contains($"nobattledamage{a.Controller}")) return 0;
        var (atk, guard) = BattleNumbers(a, t);
        if (atk > guard) return Reflects(t) && (!t.Defense || Pierces(a)) ? atk - guard : 0;
        return Reflects(a) ? 0 : guard - atk;
    }

    /// The LP `a`'s controller pays to attack with it (Dark Elf, Toons, Toll); 0 = free.
    public int AttackPrice(Card a)
    {
        int sum = 0;
        foreach (var (sc, s) in Sources().ToList()) if (s.AttackPrice != null) sum += s.AttackPrice(X(sc), a);
        return sum;
    }

    /// Battle damage goes through a Defense Position monster.
    public bool Pierces(Card a) => Allowed(Q.Piercing, a) || a.Var("pierce") == Turn;

    /// A field-wide "cannot attack" card activated on this very attack (Gravity Bind, 2026-12-26 user) stops it. Only that card
    /// is asked: one that was already there, or a "cannot declare an attack" (Threatening Roar), doesn't call off a declared attack.
    bool LockedNow(Card a)
    {
        foreach (var (src, s) in new SourceWalk(this, true))
            if (src.Var("lockbattle") == BattleNo && s.Forbid?.Invoke(X(src), Q.Attack, a) == true && !PastLock(a, src, -1)) return true;
        return false;
    }

    /// The attack continues only while both monsters are still where they were.
    bool BattleValid(ref Card a, ref Card? t)
    {
        if (Attacker != null && Attacker != a && AttackerStays) { a = Attacker; a.Attacks++; a.Vars["atkturn"] = Turn; NoteDoor(a); } // Dark Spirit of the Silent
        // an attacker switched to Defense Position mid-attack (Kunai with Chain) stops attacking (user playtest 2026-11-14),
        // unless it may attack from Defense (Total Defense Shogun, Rampart Blaster): the same rule as declaring (CanAttack)
        if (!AttackStands || a.Loc != Loc.Monster || (a.Controller != TurnPlayer && !BattleFlags.Contains("swapped")) || !a.FaceUp
            || (a.Defense && !Allowed(Q.AttackFromDefense, a))) return false;
        // A lock put on the attacker mid-attack (Spellbinding Circle on the attack) stops this attack too, as the PoC CPU plays it.
        int lock_ = a.Uid + 1;
        if (FieldCards.Any(f => f.FaceUp && f.Var("target") == lock_) && Forbidden(Q.Attack, a)) return false;
        if (!InDamageStep && LockedNow(a)) return false;
        if (AttackTarget != t)
        {
            if (AttackTarget == null) BattleFlags.Add("madedirect");   // an effect made it a direct attack (Toon Defense, Roulette Spider): it goes through whatever they control
            t = AttackTarget; // redirected (Shift, Magic-Arm Shield, Ancient Lamp...)
        }
        if (t == null)
        {
            // This attack is already counted: "once it attacked, no direct attack" (Chimeratech Overdragon, Wildedge) means an earlier attack.
            if (attackCounted) a.Attacks--;
            try { return CanAttackDirectly(a) || BattleFlags.Contains("madedirect") || Flags.GetValueOrDefault("forceddirect") > 0; }
            finally { if (attackCounted) a.Attacks++; }
        }
        return t.Loc == Loc.Monster && (t.Controller != a.Controller || BattleFlags.Contains("redirectself"));
    }

    /// The monster about to leave beside the one being destroyed now (both destroyed by the battle): gone for every choice
    /// (2026-12-22: Kryuel and Newdoria could pick the monster dying beside them).
    public bool BothFall;   // this battle destroys both monsters (D.D. Assailant)
    public IReadOnlyList<Card> Dying = Array.Empty<Card>();
    List<Card> muted = new();   // the losers whose effects are negated as they are destroyed (Script.BattleNegate)

    public List<Card> BattleDestroyedThisTurn(int owner) =>
        P(owner).Grave.Where(c => Flags.GetValueOrDefault($"battledead{owner}_{c.Uid}") == Turn).ToList();
}
