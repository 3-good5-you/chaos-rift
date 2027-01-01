namespace PoC.Engine;

// 3.0 expansion, test groups 41-44 (Gladiator Beasts, Lightsworn, A-Counters, face-up Deck) and the last
// Coin/dice cards (Dice Re-Roll, Lucky Chance) and Mutant Mindmaster.
public static partial class Scripts
{
    static bool Gb(Card c) => c.In("Gladiator Beast");
    /// "If this card was Special Summoned by the effect of a Gladiator Beast monster" (Test Tiger's summons count too).
    static bool GbOn(Ctx x) => x.Self.Var("gb") == 1 && x.Self.Loc == Loc.Monster;

    /// Every Gladiator Beast: remember whether it came by a Gladiator Beast effect.
    static Script Gladiator(string name)
    {
        var s = S(name);
        s.Track = (x, e) => { if (e.Is(EvKind.Summoned, x.Self)) x.Self.Vars["gb"] = (x.Self.SummonedBy.Contains("Gladiator Beast") || x.D.Flags.GetValueOrDefault("gbtreat") == 1) && IsSpecial(e) ? 1 : 0; };
        return s;
    }

    /// Tag out: at the end of the Battle Phase, if it battled: shuffle it into the Deck (Extra Deck for a Fusion) and
    /// Special Summon `n` Gladiator Beasts from the Deck (not `except`).
    /// `must`: it stays and has no choice (Secutor); `battled`: "if this card battled", an attack that was negated is no battle.
    static void TagOut(Script s, int n = 1, string? except = null, bool must = false, Func<Ctx, bool>? when = null, bool battled = false)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind != EvKind.BattleEnd || !Up(x) || !x.D.Fought(x.Self, battled) || (when != null && !when(x))) return;
            string skip = except ?? x.Self.Name;
            if (x.Summonable(x.My.Deck.Where(c => c.Data.IsMonster && Gb(c) && c.Name != skip)).Count() < n || x.D.FreeMonsterZones(x.Me) + (must ? 0 : 1) < n) return;
            if (!must && (!await x.Ask($"{x.Self.Name}: shuffle it into the Deck to Special Summon {(n == 1 ? "a Gladiator Beast" : $"{n} Gladiator Beasts")}?"))) return;
            x.By = x.Me;   // a stolen one goes to its owner's Deck: it is still your effect
            if (!must) await x.D.ToDeck(x.Self, top: true, shuffle: true);
            for (int i = 0; i < n && x.D.FreeMonsterZones(x.Me) > 0; i++)
                await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && Gb(c) && c.Name != skip), "Special Summon which Gladiator Beast?");
            x.D.Shuffle(x.Me);
        };
    }

    /// Gladiator Beast contact Fusion: shuffle the listed monsters you control into the Deck.
    static void GbContact(Script s, string key, int others)
    {
        s.SummonOk = (x, by, k) => by == x.Self && x.Self.Loc == Loc.Extra || x.Self.Loc is Loc.Grave or Loc.Banished && x.D.Flags.ContainsKey($"proper{x.Self.Uid}");   // "must first be": then other cards may bring it back
        s.ProcFromDeck = true;
        s.ProcCan = x => x.Self.Loc == Loc.Extra && x.MyMonsters().Any(m => NameOf(m) == key) && x.MyMonsters().Count(Gb) > others;
        s.ProcFrees = true; s.Proc = async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => NameOf(m) == key), $"Shuffle which {key} into the Deck?") is not { } k) return;
            var rest = await x.PickN(x.MyMonsters().Where(m => Gb(m) && m != k), others, others, $"Shuffle {others} Gladiator Beast(s) into the Deck");
            foreach (var m in rest.Prepend(k)) await x.D.ToDeck(m, top: true);
            x.D.Shuffle(x.Me);
            await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
        };
    }

    /// A Gladiator Beast Equip: back to the hand when its monster is shuffled into your Deck.
    static Script GbEquip(string name, int atk = 0, bool ownDeck = false)
    {
        var s = EquipStat(name, atk, (x, m) => Gb(m));
        s.On = async (x, e) =>
        {
            if (e.Is(EvKind.Equipped, x.Self)) Tie(x, e.Other!);
            if (e.Is(EvKind.ToGrave, x.Self) && e.From == Loc.Spell && TiedMonster(x) is { Loc: Loc.Deck or Loc.Extra } m && (!ownDeck || m.Owner == x.Me) && x.D.LeftFieldLog.LastOrDefault(l => l.c == m).controller == x.Me)
            { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.ToHand(x.Self, x.Self); }
        };
        return s;
    }

    static bool Lightsworn(Card c) => c.In("Lightsworn");   // not Judgment Dragon
    /// Send the top n of your Deck to the GY "by the effect of a Lightsworn monster" (Light Spiral, Garoth watch this).
    static async Flow<List<Card>> LsMill(Ctx x, int n)
    {
        var l = await x.D.Mill(x.Me, n, x.Self);
        if (l.Count > 0) await x.D.Raise(new Ev { Kind = EvKind.Milled, Player = x.Me, Cards = l, Other = x.Self });
        return l;
    }
    static void LsEndMill(Script s, int n, bool once = true)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x) && (!once || Opt(x, "mill"))) { if (once) UseOpt(x, "mill"); await LsMill(x, n); }
        };
    }
    static bool LsMilled(Ev e) => e.Kind == EvKind.Milled && e.Other != null;

    [ThreadStatic] static bool poling;   // Pole Position
    static void CardsPX15(CardDb db)
    {
        // ---------------------------------------------------------------- 41 Gladiator Beasts
        foreach (var (name, traps) in new[] { ("Disarm", false), ("Parry", true) })
            Spell(name, async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.IsCardActivation && (traps ? l.Card.Data.IsTrap : l.Card.Data.IsSpell) && l.Card != x.Self) && x.My.Hand.Any(c => Gb(c)),
                async x => { if (await x.Pick(x.My.Hand.Where(Gb), "Return which Gladiator Beast card to the Deck?") is { } c) { await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); } });
        {
            var s = Gladiator("Gladiator Beast Octavius");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.Targetable(x.AllSpells().Where(c => !c.FaceUp && c.Loc == Loc.Spell)).Any() && await x.Pick(x.Targetable(x.AllSpells().Where(c => !c.FaceUp && c.Loc == Loc.Spell)), "Destroy which Set Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
                if (e.Kind == EvKind.BattleEnd && e.Player == x.Me && Up(x) && x.D.Fought(x.Self))
                {
                    if (x.My.Hand.Count > 0 && await x.D.ChooseText(x.Me, "Gladiator Beast Octavius", new[] { "Discard 1 card", "Shuffle it into the Deck" }, x.Self) == 0) await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
                    else await x.D.ToDeck(x.Self, top: true, shuffle: true);
                }
            };
        }
        Spell("Defensive Tactics", async x =>
        {
            int me = x.Me, turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q == Q.DestroyByBattle && c != null && c.Controller == me);
            x.D.TurnFlags.Add($"nobattledamage{me}");
            x.Self.Vars["stay"] = 1;
            await x.D.ToDeck(x.Self, top: false);
        }, x => x.MyMonsters().Any(m => m.FaceUp && Gb(m)));
        {
            var s = Gladiator("Gladiator Beast Heraklinos");
            s.Materials = new() { Named("Gladiator Beast Laquari"), Cond("Gladiator Beast", Gb), Cond("Gladiator Beast", Gb) };
            GbContact(s, "Gladiator Beast Laquari", 2);
            s.AddFx(f =>
            {
                f.Label = "Discard 1: negate a Spell/Trap"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && !l.Card.Data.IsMonster;
                f.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
                f.Run = async x => { if (Up(x)) await x.D.Negate(x.Ev!.Link!); };
            });
        }
        Spell("Gladiator Beast's Respite", async x =>
        {
            foreach (var c in await x.PickN(x.My.Hand.Where(c => c != x.Self && Gb(c)), 2, 2, "Shuffle 2 Gladiator Beast cards into the Deck")) await x.D.ToDeck(c, top: true);
            x.D.Shuffle(x.Me); await x.D.Draw(x.Me, 3);
        }, x => x.My.Hand.Count(c => c != x.Self && Gb(c)) >= 2 && x.My.Deck.Count >= 1 && !x.D.Forbidden(Q.Draw, null, x.Me));
        {
            var s = Gladiator("Gladiator Beast Alexander");
            s.SummonOk = (x, by, k) => by?.Name == "Gladiator Beast Dimacari";
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self && x.Self.Summoned == SummonKind.Special;
            TagOut(s);
        }
        GbEquip("Gladiator Beast's Battle Gladius", 300);
        {
            var s = Gladiator("Gladiator Beast Torax");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.BattleEnd && Up(x) && GbOn(x) && x.D.Fought(x.Self) && !x.D.Forbidden(Q.Draw, null, x.Me) && await x.Ask("Gladiator Beast Torax: return it to the Deck to draw 1 card?"))
                { x.By = x.Me; await x.D.ToDeck(x.Self, top: true, shuffle: true); await x.D.Draw(x.Me, 1); }
            };
        }
        {
            var s = GbEquip("Gladiator Beast's Battle Halberd");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.AfterDamage && e.Card == x.Self.EquippedTo && await x.Pick(x.AllSpells(), "Battle Halberd: destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
            };
        }
        {
            var s = Gladiator("Gladiator Beast Bestiari");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.Targetable(x.AllSpells()).Any() && await x.Pick(x.Targetable(x.AllSpells()), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
            };
            TagOut(s);
        }
        {
            var s = S("Colosseum - Cage of the Gladiator Beasts");
            s.On = async (x, e) => { if (e.From == Loc.Deck && (e.Kind == EvKind.Summoned || e.Kind == EvKind.Set && e.Summoner >= 0) && x.Self.Loc == Loc.Field && x.Self.FaceUp && x.Self.Var("cage") != x.D.SummonBatch) { x.Self.Vars["cage"] = x.D.SummonBatch; AddCounter(x, x.Self, 1); } };
            s.Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && Gb(c)) st.Add(100 * x.Self.Counters(), 100 * x.Self.Counters()); };
            s.DestroyInstead = async (x, battle) =>
            {
                var l = x.My.Hand.Where(c => c.Name == "Colosseum - Cage of the Gladiator Beasts").ToList();
                if (battle || l.Count == 0 || !await x.Ask("Discard a Colosseum to keep this one?")) return false;
                await x.D.Discard(x.Me, new[] { l[0] }, x.Self); return true;
            };
        }
        Spell("Gladiator's Return", async x => { if (x.T.Count(c => c.Loc == Loc.Grave) < 3 || x.D.NecroLocked(x.Me)) return; foreach (var c in x.T) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); await x.D.Draw(x.Me, 1); },
            x => !x.D.NecroLocked(x.Me) && !x.D.Forbidden(Q.Draw, null, x.Me) && x.Targetable(x.My.Grave.Where(Gb)).Count() >= 3, async x => await x.Target(x.My.Grave.Where(Gb), "Shuffle which 3 Gladiator Beast cards into the Deck?", 3));
        {
            var s = Gladiator("Gladiator Beast Hoplomus");
            s.Base = (x, c, st) => { if (c == x.Self && GbOn(x)) st.BaseDef = 2400; };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Spartacus");
            s.SummonOk = (x, by, k) => by?.Name == "Gladiator Beast Hoplomus";
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Is(EvKind.Summoned, x.Self)) await x.Search(c => c.Data.IsSpell && c.Data.Is("Equip") && Gb(c), "Add a Gladiator Beast Equip Spell"); };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Murmillo");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.Targetable(x.D.FaceUpMonsters).Any() && await x.Pick(x.Targetable(x.D.FaceUpMonsters), "Destroy which face-up monster?") is { } t) await x.D.Destroy(t, x.Self);
            };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Dimacari");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && GbOn(x);
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Laquari");
            s.Base = (x, c, st) => { if (c == x.Self && GbOn(x)) st.BaseAtk = 2100; };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Secutor");
            TagOut(s, 2, must: true, when: GbOn);
        }
        {
            var s = Gladiator("Gladiator Beast Gaiodiaz");
            s.Materials = new() { Named("Gladiator Beast Spartacus"), Cond("Gladiator Beast", Gb) };
            GbContact(s, "Gladiator Beast Spartacus", 1);
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { Loc: Loc.Grave } v) await x.D.Damage(x.Opp, Math.Max(0, v.Data.Def), x.Self); };
            TagOut(s, 2, except: "Gladiator Beast Spartacus");
        }
        OnBattleDeath("Test Ape", async x =>
        {
            var l = x.My.Deck.Where(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4).ToList();
            if (l.Count > 0) { await SummonPick(x, l, "Special Summon a Level 4 or lower Gladiator Beast? (optional)", optional: true); x.D.Shuffle(x.Me); }
        });
        {
            var s = S("Test Tiger");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Any(m => m.FaceUp && Gb(m));
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.Can = x => Up(x) && x.MayTribute() && x.Targetable(x.MyMonsters().Where(m => m.FaceUp && Gb(m))).ToList() is { Count: > 0 } l && x.Summonable(x.My.Deck.Concat(l.Where(m => !m.Data.IsFusion && m.Owner == x.Me)).Where(c => c.Data.IsMonster && Gb(c))).Any();
            s.Cost = async x => { await TributeSelf(x); await x.Target(x.MyMonsters().Where(m => m.FaceUp && Gb(m)), "Shuffle which Gladiator Beast into the Deck?"); };
            s.Run = async x =>
            {
                if (x.T0 is not { Loc: Loc.Monster, FaceUp: true } t) return;
                await x.D.MoveTo(t, Loc.Deck, by: x.Self); x.D.Shuffle(t.Owner);
                if (t.OnField) return;   // unaffected
                x.D.Flags["gbtreat"] = 1;
                try { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && Gb(c)), "Special Summon which Gladiator Beast?"); } finally { x.D.Flags["gbtreat"] = 0; }
                x.D.Shuffle(x.Me);
            };
        }
        {
            var s = GbEquip("Gladiator Beast's Battle Manica");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self.EquippedTo;
        }
        {
            var s = GbEquip("Gladiator Beast's Battle Archfiend Shield", ownDeck: true);
            s.BattleShield = (x, m) => m == x.Self.EquippedTo;
            s.EffectShield = (x, m) => m == x.Self.EquippedTo;
        }
        static bool MySpecialGb(Ctx x) => x.Ev is { Kind: EvKind.Summoned } e && IsSpecial(e) && e.Card is { } m && e.Summoner == x.Me && Gb(m);
        static IEnumerable<Card> Partners(Ctx x) => x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4));
        Spell("Double Tag Team", async x => { await SummonPick(x, Partners(x), "Special Summon a Level 4 or lower Gladiator Beast"); x.D.Shuffle(x.Me); },
            x => MySpecialGb(x) && x.D.FreeMonsterZones(x.Me) > 0 && Partners(x).Any());
        Spell("Gladiator Proving Ground", x => x.Search(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4, "Add a Level 4 or lower Gladiator Beast"), x => CanAdd(x, c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4));
        {
            var s = Gladiator("Gladiator Beast Darius");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && Gb(c)))).Any()
                    && await x.Pick(x.Targetable(x.Summonable(x.My.Grave.Where(c => c.Data.IsMonster && Gb(c)))), "Darius: Special Summon which Gladiator Beast from your GY? (optional)", optional: true) is { } g
                    && await x.D.SpecialSummon(g, x.Me, await x.D.ChoosePosition(x.Me, g), by: x.Self, negated: true))
                    Tie(x, g);
                if (e.Is(EvKind.LeftField, x.Self) && TiedMonster(x) is { Loc: Loc.Monster } m) { x.D.Flags.Remove($"tie{x.Self.Uid}"); x.D.Flags.Remove($"neg{m.Uid}"); await x.D.ToDeck(m, top: true, shuffle: true); }
            };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Gyzarus");
            s.Materials = new() { Named("Gladiator Beast Bestiari"), Cond("Gladiator Beast", Gb) };
            GbContact(s, "Gladiator Beast Bestiari", 1);
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && x.Targetable(x.D.FieldCards).Any())
                    await x.D.Destroy(await x.PickN(x.Targetable(x.D.FieldCards), 0, 2, "Gyzarus: destroy up to 2 cards"), x.Self);
            };
            TagOut(s, 2, except: "Gladiator Beast Bestiari", battled: true);
        }
        Spell("Gladiator Lash", async x => { if (x.Their.Hand.Count > 0 && await x.D.PickOne(x.Opp, x.Their.Hand, "Gladiator Lash: discard 1 card", x.Self) is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self); },
            x => MySpecialGb(x) && x.Their.Hand.Count > 0);

        // ---------------------------------------------------------------- 42 Lightsworn
        Spell("Solar Recharge", async x => { await x.D.Draw(x.Me, 2); await x.D.Mill(x.Me, 2, x.Self); },
            x => CanDraw(x, 2) && x.My.Deck.Count >= 4 && x.My.Hand.Any(c => c.Data.IsMonster && Lightsworn(c)), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && Lightsworn(c)), 1, 1, "Discard 1 Lightsworn monster"), x.Self));
        {
            var s = ReviveBind("Glorious Illusion", x => x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c) && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), 1, "Special Summon which Lightsworn monster?", attack: true);
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Kind == EvKind.EndPhase && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp) await x.D.Mill(x.Me, 2, x.Self); };
        }
        {
            var s = S("Judgment Dragon");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self && x.Self.Loc == Loc.Hand;   // "must be", not "must first be": nothing brings it back
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c)).Select(c => c.Name).Distinct().Count() >= 4;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.Can = x => Up(x) && x.My.Lp > 1000 && x.D.FieldCards.Any(c => c != x.Self);
            s.Cost = async x => x.D.Pay(x.Me, 1000, x.Self);
            s.Run = async x => await x.D.Destroy(x.D.FieldCards.Where(c => c != x.Self).ToList(), x.Self);
            LsEndMill(s, 4);
        }
        S("Celestia, Lightsworn Angel").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute || !x.D.LastTributes.Any(Lightsworn) || x.My.Deck.Count < 4 || !x.My.Deck.Take(4).All(x.MaySend) || !x.Targetable(x.Their.FieldCards).Any() || !await x.Ask("Celestia: send the top 4 cards of your Deck to the GY to destroy up to 2 opponent's cards?")) return;
            await x.D.Mill(x.Me, 4, x.Self);   // a cost: not "by the effect of" a Lightsworn monster
            await x.D.Destroy(await x.PickN(x.Targetable(x.Their.FieldCards), 0, 2, "Destroy up to 2 opponent's cards"), x.Self);
        };
        Spell("Light Spiral", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (LsMilled(e) && e.Player == x.Me && Lightsworn(e.Other!) && x.Self.OnField && x.Self.FaceUp) foreach (var c in x.Their.Deck.Take(1).ToList()) await x.D.Banish(c, x.Self);
        };
        {
            var s = S("Ehren, Lightsworn Monk");
            s.On = async (x, e) => { if (e.Kind == EvKind.DamageCalc && e.Card == x.Self && e.Other is { Loc: Loc.Monster, Defense: true } t) { await x.D.MoveTo(t, Loc.Deck, by: x.Self); x.D.Shuffle(t.Owner); } };   // gone: the battle ends there
            LsEndMill(s, 3);
        }
        {
            var s = S("Aurkus, Lightsworn Druid");
            s.Forbid = (x, q, c) => q == Q.Target && Up(x) && c != null && c.Data.IsMonster && Lightsworn(c);
            LsEndMill(s, 2, once: false);
        }
        {
            var s = S("Jain, Lightsworn Paladin");
            s.CalcAtk = (x, c, vs, atk) => c == x.Self && vs != null && x.D.Attacker == x.Self ? atk + 300 : atk;
            LsEndMill(s, 2);
        }
        {
            var s = S("Lyla, Lightsworn Sorceress");
            s.Can = x => Up(x) && !x.Self.Defense && x.Targetable(x.Spells(x.Opp)).Any();
            s.Cost = async x => await x.Target(x.Spells(x.Opp), "Destroy which Spell/Trap?");
            s.Run = async x =>
            {
                if (!Up(x) || x.Self.Defense) return;
                await x.D.ChangePosition(x.Self, true, by: x.Self);
                x.Self.Vars["nochangepos"] = x.D.Turn + 2;
                if (x.Self.Defense && x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self);
            };
            LsEndMill(s, 3);
        }
        S("Garoth, Lightsworn Warrior").On = async (x, e) =>
        {
            if (!LsMilled(e) || e.Player != x.Me || !Up(x) || e.Other is not { } src || !Lightsworn(src) || src.Name == "Garoth, Lightsworn Warrior" || src.Controller != x.Me) return;
            var l = await LsMill(x, 2);
            int n = l.Count(c => c.Data.IsMonster && Lightsworn(c));
            if (n > 0) await x.D.Draw(x.Me, n);
        };
        {
            var s = S("Gragonith, Lightsworn Dragon");
            s.Stats = (x, c, st) => { if (c == x.Self) { int n = 300 * x.My.Grave.Where(g => g.Data.IsMonster && Lightsworn(g)).Select(g => g.Name).Distinct().Count(); st.Add(n, n); } };
            Piercer(s);
            LsEndMill(s, 3, once: false);
        }
        {
            var s = S("Realm of Light");
            s.On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.From == Loc.Deck && e.Player == x.Me && x.Self.Loc == Loc.Field && x.Self.FaceUp && x.Self.Var("shinegroup") != e.Group) { x.Self.Vars["shinegroup"] = e.Group; AddCounter(x, x.Self, 1, "shine"); } };
            s.Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && Lightsworn(c)) st.Add(100 * x.Self.Counters("shine"), 0); };
            s.DestroyInstead = async (x, battle) => { if (battle || x.Self.Counters("shine") < 2) return false; AddCounter(x, x.Self, -2, "shine"); return true; };
        }
        {
            var s = S("Lumina, Lightsworn Summoner");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.FreeMonsterZones(x.Me) > 0 && Discards(x).Any();
            static IEnumerable<Card> Called(Ctx x, IEnumerable<Card> l) => x.Targetable(x.Summonable(l.Where(c => c.Data.IsMonster && Lightsworn(c) && c.Data.Level <= 4)));
            // The target is chosen after the discard: it may be the discarded card
            static IEnumerable<Card> Discards(Ctx x) => Called(x, x.My.Grave).Any() ? x.My.Hand : Called(x, x.My.Hand).Where(x.MaySend);
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(Discards(x), 1, 1, "Discard 1 card"), x.Self); await x.Target(Called(x, x.My.Grave), "Special Summon which Lightsworn?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); };
            LsEndMill(s, 3);
        }
        Flip("Ryko, Lightsworn Hunter", async x =>
        {
            if (x.D.FieldCards.Any() && await x.Pick(x.D.FieldCards, "Ryko: destroy 1 card? (optional)", optional: true) is { } t) await x.D.Destroy(t, x.Self);
            await LsMill(x, 3);
        });
        Spell("Vanquishing Light", async x => { if (x.Ev!.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self); },
            x => x.Ev is { Kind: EvKind.Summoned } e && e.Card!.Valid() && (e.IsNormalOrFlip() || IsSpecial(e) && e.Own) && x.MyTributes().Any(m => m != e.Card && Lightsworn(m)),
            async x => { if (await x.Pick(x.MyTributes().Where(m => m != x.Ev!.Card && Lightsworn(m)), "Tribute which Lightsworn?") is { } t) await x.D.Tribute(t, x.Self); }).Note = "A negated Summon is played as destroying the monster right after it.";
        {
            var s = S("Wulf, Lightsworn Beast");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by != null && by != x.Self || by == x.Self && x.D.Flags.GetValueOrDefault($"wulf{x.Self.Uid}") == 1;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Deck && x.D.FreeMonsterZones(x.Me) > 0)
                { x.D.Flags[$"wulf{x.Self.Uid}"] = 1; await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); x.D.Flags.Remove($"wulf{x.Self.Uid}"); }
            };
        }

        // ---------------------------------------------------------------- 43 A-Counters
        static IEnumerable<Card> WithA(IEnumerable<Card> l) => l.Where(m => m.Counters("a") > 0);
        static IEnumerable<Card> Takeable(Ctx x) => WithA(x.OppMonsters()).Where(m => !x.D.Forbidden(Q.ChangeControl, m));
        static IEnumerable<Card> Aliens(Ctx x) => x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Alien"));
        /// Monsters this card took control of (Duel.Borrow), and giving them back when it leaves the field.
        static List<Card> Taken(Ctx x) => x.AllMonsters().Where(m => m.Var($"ctl:{x.Self.Uid}") > 0).ToList();
        static async Flow GiveAllBack(Ctx x) { foreach (var m in Taken(x)) await x.D.GiveBack(m, x.Self); }
        S("Alien Warrior").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterCalc && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { } k) x.D.Flags[$"lastkiller{x.Self.Uid}"] = k.Uid + 1;
            if (DiedInBattle(x, e) && x.D.Flags.GetValueOrDefault($"lastkiller{x.Self.Uid}") is > 0 and var u && x.D.CardByUid(u - 1) is { Loc: Loc.Monster } m) AddCounter(x, m, 2, "a");
        };
        {
            var s = Spell("Brainwashing Beam", async x =>
            {
                if (x.T0 is not { Loc: Loc.Monster } t || !await x.D.Borrow(t, x.Me, x.Self)) { await Unbound(x); return; }
                x.Self.Vars["stay"] = 1; Tie(x, t);
            }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(Takeable(x)).Any(), async x => await x.Target(Takeable(x), "Take control of which monster?"));
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self)) { await GiveAllBack(x); return; }
                if (!x.Self.OnField || TiedMonster(x) is not { } m) return;
                if (e.Kind == EvKind.EndPhase && e.Player == x.Me && m.Loc == Loc.Monster && m.Controller == x.Me) AddCounter(x, m, -1, "a");
                if (m.Loc != Loc.Monster || m.Counters("a") == 0) await x.D.Destroy(x.Self, x.Self);
            };
            s.Note = "When the beam leaves, control of the monster returns.";
        }
        S("Alien Hunter").On = async (x, e) => { if (Killed(x, e) && x.D.Flags.GetValueOrDefault($"hadA{e.Other!.Uid}") == 1 && x.D.Attacker == x.Self) StrikeAgain(x); if (e.Kind == EvKind.DamageCalc && (e.Card == x.Self ? e.Other : null) is { } t) x.D.Flags[$"hadA{t.Uid}"] = t.Counters("a") > 0 ? 1 : 0; };
        {
            var s = S("Alien Mother");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.DamageCalc && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { } t) x.D.Flags[$"hadA{t.Uid}"] = t.Counters("a") > 0 ? 1 : 0;
                if (KilledToGy(x, e) && x.D.Flags.GetValueOrDefault($"hadA{e.Other!.Uid}") == 1) x.D.Flags[$"mother{x.Self.Uid}.{x.Self.Stint}:{e.Other.Uid}"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && Up(x))
                    foreach (var c in x.D.Players.SelectMany(p => p.Grave).Where(c => x.D.Flags.GetValueOrDefault($"mother{x.Self.Uid}.{x.Self.Stint}:{c.Uid}") == x.D.Turn).ToList())
                        if (x.D.FreeMonsterZones(x.Me) > 0 && await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self) && c.Loc == Loc.Monster) c.Vars["mother"] = x.Self.Uid + 1;
                if (e.Is(EvKind.LeftField, x.Self))
                {
                    var kids = x.AllMonsters().Where(m => m.Var("mother") == x.Self.Uid + 1).ToList();
                    foreach (var k in kids) k.Vars.Remove("mother");
                    if (x.WasVar("negated") == 0) await x.D.Destroy(kids, x.Self);
                }
            };
        }
        {
            var s = S("Cosmic Horror Gangi'el");
            s.WeightSummonOnly = true;
            s.TributeWeightFor = (x, t) => t.Owner == x.Opp && t.Controller == x.Me ? 2 : 1;   // one monster the opponent owns is enough, or any 2
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.OppMonsters().Any(m => m.FaceUp);
            s.Run = async x => { if (await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a"); };
        }
        {
            var s = Flip("Alien Grey", async x => { if (await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a"); });
            var flip = s.On!;
            s.On = async (x, e) => { await flip(x, e); if (DiedInBattle(x, e) && x.WasVar("turnedup") == 1) await x.D.Draw(x.Me, 1); };
        }
        {
            var s = S("Alien Skull");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.OppMonsters().Any(m => x.MayTribute(m) && m.FaceUp && x.D.Level(m) <= 3) && !x.My.NormalSummoned && x.D.CanSpecialSummon(x.Self, x.Opp, by: x.Self, ignoreZones: true, summoner: x.Me);
            s.ProcFrees = true; s.Proc = async x =>
            {
                if (await x.Pick(x.OppMonsters().Where(m => x.MayTribute(m) && m.FaceUp && x.D.Level(m) <= 3), "Tribute which opponent's monster?") is not { } t) return;
                await x.D.Tribute(t, x.Self);
                int me = x.Me;
                x.D.Linger(x.D.Turn, (q, c, p) => q is Q.NormalSummon or Q.SetMonster && X.By(me, c, p));   // an extra Normal Summon neither
                if (await x.D.SpecialSummon(x.Self, x.Opp, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self, summoner: x.Me)) AddCounter(x, x.Self, 1, "a");
            };
        }
        Spell("Corruption Cell \"A\"", async x => { if (await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a"); }, x => x.OppMonsters().Any(m => m.FaceUp));
        S("Alien Mars").Forbid = (x, q, c) => q == Q.Negate && Up(x) && c != null && c != x.Self && c.Loc == Loc.Monster && c.Counters("a") > 0 && NameOf(c) != "Alien Mars";
        {
            var s = S("Alien Psychic");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute, SummonKind.Flip) && Up(x) && !x.Self.Defense) await x.D.ChangePosition(x.Self, true); };
            s.Forbid = (x, q, c) => q == Q.Attack && Up(x) && c != null && c.Counters("a") > 0;
        }
        Spell("\"A\" Cell Scatter Burst", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } a) return;
            int n = x.D.Level(a), stay = a.Stint;
            await x.D.Destroy(a, x.Self);
            if (a.Stint == stay) return;   // it wasn't destroyed
            for (int i = 0; i < n && x.OppMonsters().Any(m => m.FaceUp); i++) if (await x.Pick(x.OppMonsters().FaceUp(), $"Place an A-Counter ({i + 1}/{n}) on which monster?") is { } t) AddCounter(x, t, 1, "a");
        }, x => x.Targetable(Aliens(x)).Any() && x.OppMonsters().Any(m => m.FaceUp), async x => await x.Target(Aliens(x), "Destroy which of your Aliens?"));
        {
            var s = Spell("Mass Hypnosis", async x =>
            {
                foreach (var t in x.T.Where(t => t.Loc == Loc.Monster)) await x.D.Borrow(t, x.Me, x.Self);
                int stay = x.Self.Stint;
                x.D.Later(x.D.Turn, Phase.End, async () => { if (x.Self.OnField && x.Self.Stint == stay) await x.D.Destroy(x.Self, x.Self); });
            }, x => Aliens(x).Any() && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(Takeable(x)).Any(),
            async x => { var l = x.Targetable(Takeable(x)).ToList(); x.T.AddRange(await x.PickN(l, 1, Math.Min(3, Math.Min(l.Count, x.D.FreeMonsterZones(x.Me))), "Take control of up to 3 monsters with A-Counters")); });
            s.On = async (x, e) => { if (e.Is(EvKind.LeftField, x.Self)) await GiveAllBack(x); };
        }
        Spell("\"A\" Cell Breeding Device", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp && x.OppMonsters().Any(m => m.FaceUp) && await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a");
        };
        {
            var s = Spell("\"A\" Cell Incubator", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && x.WasVar("negated") == 0 && x.Was().faceUp && x.WasVar("ctr:a") is > 0 and var n)
                    for (int i = 0; i < n && x.D.FaceUpMonsters.Any(); i++) if (await x.Pick(x.D.FaceUpMonsters, "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a");
            };
            s.Note = "It gets its A-Counters in AddCounter, each time a card removes some (as a cost too).";
        }
        {
            var s = GeminiCard("Alien Hypno");
            s.Can = x => GeminiOn(x) && x.D.Phase is Phase.Main1 or Phase.Main2 && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(Takeable(x)).Any();
            s.Cost = async x => await x.Target(Takeable(x), "Take control of which monster?");
            s.Run = async x => { if (GeminiOn(x) && x.T0 is { Loc: Loc.Monster } t) await x.D.Borrow(t, x.Me, x.Self); };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self)) { await GiveAllBack(x); return; }
                if (!GeminiOn(x)) return;
                var held = Taken(x).Where(m => m.Controller == x.Me).ToList();
                if (e.Kind == EvKind.EndPhase && e.Player == x.Me) foreach (var m in held) AddCounter(x, m, -1, "a");
                await x.D.Destroy(held.Where(m => m.Counters("a") == 0).ToList(), x.Self);
            };
        }
        Spell("Detonator Circle \"A\"", async x =>
        {
            if (await x.Pick(WithA(x.D.FaceUpMonsters), "Destroy which monster with an A-Counter?") is not { } t) return;
            int stay = t.Stint;
            await x.D.Destroy(t, x.Self);
            if (t.Stint != stay) await x.D.DamageBoth(x.Me, 1000, x.Self);
        }, x => WithA(x.D.FaceUpMonsters).Any());
        Spell("Interdimensional Warp", async x =>
        {
            if (x.T.Count == 2 && x.MyMonsters().Contains(x.T[0]) && x.OppMonsters().Contains(x.T[1])) await SwapControl(x, x.T[0], x.T[1]);
        }, x => x.Targetable(Givable(x)).Any() && x.Targetable(Takeable(x)).Any(),
        async x => { await x.Target(Givable(x), "Give which of your monsters?"); await x.Target(Takeable(x), "Take which monster with an A-Counter?"); });
        static IEnumerable<Card> Givable(Ctx x) => x.MyMonsters().Where(m => !x.D.Forbidden(Q.ChangeControl, m));
        {
            var s = S("Alien Telepath");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && WithA(x.OppMonsters()).Any() && x.AllSpells().Any();
            s.Cost = async x => { if (await x.Pick(WithA(x.OppMonsters()), "Remove an A-Counter from which monster?") is { } t) AddCounter(x, t, -1, "a"); };
            s.Run = async x => { if (await x.Pick(x.AllSpells(), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        Spell("Cell Explosion Virus", async x => await x.D.Destroy(x.OppMonsters().Where(m => m.Attack).ToList(), x.Self),
            x => x.Ev is { Kind: EvKind.AttackDeclared, Card: { } a } e && e.Player == x.Opp && a.Counters("a") > 0);

        // ---------------------------------------------------------------- 44 face-up Deck / odd rules
        static bool Turned(Ctx x) => x.AllSpells().Any(c => c != x.Self && c.FaceUp && c.Name == "Convulsion of Nature" && c.Var("stay") == 1);   // by another copy
        static void TurnOver(Ctx x)
        {
            if (!Turned(x)) { foreach (var p in x.D.Players) p.Deck.Reverse(); if (!x.D.Flags.Remove("decksturned")) x.D.Flags["decksturned"] = 1; }   // the flag: the field draws them face-up
            x.D.Seq++;
        }
        Spell("Convulsion of Nature", async x => { TurnOver(x); x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Is(EvKind.LeftField, x.Self) && x.WasVar("stay") == 1) { TurnOver(x); return; }
            if (x.Self.OnField && x.Self.FaceUp && x.Self.Var("stay") == 1)
                foreach (var p in x.D.Players)
                    if (p.Deck.Count > 0 && x.Self.Var($"convul{p.Index}") != p.Deck[0].Uid + 1)
                    { x.Self.Vars[$"convul{p.Index}"] = p.Deck[0].Uid + 1; x.D.Reveal(0, p.Deck[0]); x.D.Reveal(1, p.Deck[0]); }
        };
        S("Convulsion of Nature").Note = "Each Deck's top card is shown to both players whenever it changes.";
        {
            var s = Spell("Pole Position", async x => { x.Self.Vars["stay"] = 1; x.D.Flags[$"pole{x.Self.Uid}"] = 1; });
            // Asked again while the ATKs are being counted (an Equip Spell asks whether it may change them): no, so that ends
            static bool Highest(Ctx x, Card c) { if (poling) return false; poling = true; try { return Shielded(x).Contains(c); } finally { poling = false; } }
            // The highest once Spells stop counting for it. An Equip / Field Spell can put it there only while it counts: highest, then not,
            // then again (an illegal play, or Pole Position is destroyed, by the rulings). Here it then protects no monster until that ends.
            static List<Card> Shielded(Ctx x)
            {
                var up = x.D.FaceUpMonsters.Select(m => (m, all: x.D.AtkWith(m, true), bare: x.D.AtkWith(m, false))).ToList();
                List<Card> Best(Func<(Card m, int all, int bare), int> atk) { int max = up.Count == 0 ? 0 : up.Max(atk); return up.Where(u => atk(u) == max).Select(u => u.m).ToList(); }
                var now = Best(u => u.bare);
                for (int i = 0; i <= up.Count; i++) { var next = Best(u => now.Contains(u.m) ? u.bare : u.all); if (next.SequenceEqual(now)) return now; now = next; }
                return new();
            }
            static IEnumerable<Card> Top(Ctx x) { var up = x.D.FaceUpMonsters.ToList(); if (up.Count == 0) return up; int max = up.Max(m => x.Atk(m)); return up.Where(m => x.Atk(m) == max); }
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && x.Self.OnField && x.Self.FaceUp && c != null && c.Loc == Loc.Monster && c.FaceUp && Highest(x, c);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self) && x.D.Flags.GetValueOrDefault($"pole{x.Self.Uid}") == 1) { x.D.Flags.Remove($"pole{x.Self.Uid}"); if (x.WasVar("negated") == 0) await x.D.Destroy(Top(x).ToList(), x.Self); }
            };
        }

        // ---------------------------------------------------------------- the last Coin / dice cards + Mutant Mindmaster
        Spell("Dice Re-Roll", async x => { x.D.Flags[$"reroll{x.Me}"] = x.D.Turn; x.D.Flags[$"rerollturn{x.Me}"] = x.D.Turn; },
            x => x.D.Flags.GetValueOrDefault($"rerollturn{x.Me}") != x.D.Turn).Note = "Activate it BEFORE the roll: the next die rolled this turn (by either player) is rolled again automatically, once, and the second cup reads DICE RE-ROLL. A die already rolled stays as it is. With several dice in one effect (Fire Darts, Roulette Barrel) all of them are rolled again.";
        Spell("Lucky Chance", async x => { x.Self.Vars["stay"] = 1; x.D.LuckyUsed[x.Me] = true; });   // sits out the chain it was activated in; its call and draw: Duel.LuckyCall / LuckyDraw, at the coin toss
        static IEnumerable<Card> Take(Ctx x) => x.OppMonsters().Where(m => m.FaceUp && !m.Defense && !x.D.Forbidden(Q.ChangeControl, m) && !x.D.Unaffected(m, x.Self));
        S("Mutant Mindmaster").On = async (x, e) =>
        {
            if (e.Kind != EvKind.AttackDeclared || e.Card != x.Self || !Take(x).Any() || x.D.FreeMonsterZones(x.Me) == 0) return;
            if (await x.Pick(Take(x), "Mutant Mindmaster: take control of which monster to attack with? (optional)", optional: true) is not { } t) return;
            if (!await x.D.Borrow(t, x.Me, x.Self)) return;
            int turn = x.D.Turn; var d = x.D;
            d.Linger(turn, (q, c, p) => q == Q.DirectAttack && c == t);
            d.Watch(turn, async ev => { if (ev.Kind == EvKind.BattleEnd && t.Valid()) await d.GiveBack(t, x.Self); });
            // "attack with it instead of this monster": it takes over this attack, on a monster (never directly)
            if (d.Forbidden(Q.Attack, t) || t.Var("noattack") >= turn || await x.Pick(d.AttackTargets(t), $"{t.Name} attacks which monster?") is not { } target) { t.Attacks++; d.AttackNegated = true; return; }
            d.TakeOverAttack(t, target);
            (e.Card, e.Other) = (t, target);   // the answers to this attack see the new attacker
        };
        S("Mutant Mindmaster").Note = "The stolen monster takes over the attack, on a monster you choose (none left: no attack); it goes back at the end of the Battle Phase.";
    }
}
