namespace PoC.Engine;

// 3.0 expansion, test groups 41-44 (Gladiator Beasts, Lightsworn, A-Counters, face-up Deck) and the last
// Coin/dice cards (Dice Re-Roll, Lucky Chance) and Mutant Mindmaster.
public static partial class Scripts
{
    static bool Gb(Card c) => c.In("Gladiator Beast");
    /// "If this card was Special Summoned by the effect of a Gladiator Beast monster" (Test Tiger's summons count too).
    static bool GbOn(Ctx x) => x.D.Flags.GetValueOrDefault($"gb{x.Self.Uid}") == 1 && x.Self.Loc == Loc.Monster;

    /// Every Gladiator Beast: remember whether it came by a Gladiator Beast effect, and whether it battled this turn.
    static Script Gladiator(string name)
    {
        var s = S(name);
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self)) x.D.Flags[$"gb{x.Self.Uid}"] = (x.Self.SummonedBy.Contains("Gladiator Beast") || x.D.Flags.GetValueOrDefault("gbtreat") == 1) && IsSpecial(e) ? 1 : 0;
            if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self || e.Other == x.Self)) x.Self.Vars["fought"] = x.D.Turn;
            if (on != null) await on(x, e);
        };
        return s;
    }

    /// Tag out: at the end of the Battle Phase, if it battled: shuffle it into the Deck (Extra Deck for a Fusion) and
    /// Special Summon `n` Gladiator Beasts from the Deck (not `except`).
    static void TagOut(Script s, int n = 1, string? except = null, bool must = false, Func<Ctx, bool>? when = null)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind != EvKind.BattleEnd || !Up(x) || x.Self.Var("fought") != x.D.Turn || (when != null && !when(x))) return;
            string skip = except ?? x.Self.Name;
            var pool = x.My.Deck.Where(c => c.Data.IsMonster && Gb(c) && c.Name != skip).ToList();
            if (!must && (pool.Count == 0 || !await x.Ask($"{x.Self.Name}: shuffle it into the Deck to Special Summon {(n == 1 ? "a Gladiator Beast" : $"{n} Gladiator Beasts")}?"))) return;
            x.Self.Vars["fought"] = 0;
            if (x.Self.Data.IsFusion) await x.D.MoveTo(x.Self, Loc.Extra, by: x.Self); else await x.D.ToDeck(x.Self, top: true, shuffle: true);
            for (int i = 0; i < n && x.D.FreeMonsterZones(x.Me) > 0; i++)
                await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && Gb(c) && c.Name != skip), "Special Summon which Gladiator Beast?");
            x.D.Shuffle(x.Me);
        };
    }

    /// Gladiator Beast contact Fusion: shuffle the listed monsters you control into the Deck.
    static void GbContact(Script s, string key, int others)
    {
        s.SummonOk = (x, by, k) => by == x.Self && x.Self.Loc == Loc.Extra;
        s.ProcFromDeck = true;
        s.ProcCan = x => x.Self.Loc == Loc.Extra && x.MyMonsters().Any(m => NameOf(m) == key) && x.MyMonsters().Count(m => Gb(m) && NameOf(m) != key) >= others;
        s.Proc = async x =>
        {
            var k = x.MyMonsters().First(m => NameOf(m) == key);
            var rest = await x.PickN(x.MyMonsters().Where(m => Gb(m) && m != k), others, others, $"Shuffle {others} Gladiator Beast(s) into the Deck");
            foreach (var m in rest.Prepend(k)) await x.D.ToDeck(m, top: true);
            x.D.Shuffle(x.Me);
            await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
        };
    }

    /// A Gladiator Beast Equip: back to the hand when its monster is shuffled into your Deck.
    static Script GbEquip(string name, int atk = 0)
    {
        var s = EquipStat(name, atk, (x, m) => Gb(m));
        s.On = async (x, e) =>
        {
            if (e.Is(EvKind.Equipped, x.Self)) Tie(x, e.Other!);
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && TiedMonster(x) is { Loc: Loc.Deck or Loc.Extra })
            { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.ToHand(x.Self, x.Self); }
        };
        return s;
    }

    static bool Lightsworn(Card c) => c.In("Lightsworn") || c.Name == "Judgment Dragon";
    /// Send the top n of your Deck to the GY "by the effect of a Lightsworn monster" (Light Spiral, Garoth watch this).
    static async Flow LsMill(Ctx x, int n)
    {
        var l = x.My.Deck.Take(n).ToList();
        foreach (var c in l) await x.D.ToGrave(c, x.Self);
        if (l.Count > 0) await x.D.Raise(new Ev { Kind = EvKind.Milled, Player = x.Me, Cards = l, Other = x.Self });
    }
    static void LsEndMill(Script s, int n, bool once = true)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x) && (!once || Hopt(x, "mill"))) { if (once) UseHopt(x, "mill"); await LsMill(x, n); }
        };
    }
    static bool LsMilled(Ev e) => e.Kind == EvKind.Milled && e.Other != null;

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
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.Targetable(x.AllSpells().Where(c => !c.FaceUp)).Any() && await x.Pick(x.Targetable(x.AllSpells().Where(c => !c.FaceUp)), "Destroy which Set Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
                if (e.Kind == EvKind.BattleEnd && e.Player == x.Me && Up(x) && x.Self.Var("fought") == x.D.Turn)
                {
                    x.Self.Vars["fought"] = 0;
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
        }, x => x.My.Hand.Count(c => c != x.Self && Gb(c)) >= 2);
        {
            var s = Gladiator("Gladiator Beast Alexander");
            s.SummonOk = (x, by, k) => by?.Name == "Gladiator Beast Dimacari";
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self && x.Self.Summoned != SummonKind.Normal && x.Self.Summoned != SummonKind.Tribute;
            TagOut(s);
        }
        GbEquip("Gladiator Beast's Battle Gladius", 300);
        {
            var s = Gladiator("Gladiator Beast Torax");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.BattleEnd && Up(x) && GbOn(x) && x.Self.Var("fought") == x.D.Turn && await x.Ask("Gladiator Beast Torax: return it to the Deck to draw 1 card?"))
                { x.Self.Vars["fought"] = 0; await x.D.ToDeck(x.Self, top: true, shuffle: true); await x.D.Draw(x.Me, 1); }
            };
        }
        {
            var s = GbEquip("Gladiator Beast's Battle Halberd");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.AfterDamage && e.Card == x.Self.EquippedTo && x.AllSpells().Any(c => c != x.Self) && await x.Pick(x.AllSpells().Where(c => c != x.Self), "Battle Halberd: destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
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
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.From == Loc.Deck && x.Self.Loc == Loc.Field && x.Self.FaceUp) AddCounter(x, x.Self, 1); };
            s.Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && Gb(c)) st.Add(100 * x.Self.Counters(), 100 * x.Self.Counters()); };
            s.DestroyInstead = async (x, battle) =>
            {
                var l = x.My.Hand.Where(c => c.Name == "Colosseum - Cage of the Gladiator Beasts").ToList();
                if (battle || l.Count == 0 || !await x.Ask("Discard a Colosseum to keep this one?")) return false;
                await x.D.Discard(x.Me, new[] { l[0] }, x.Self); return true;
            };
        }
        Spell("Gladiator's Return", async x => { foreach (var c in x.T.Where(c => c.Loc == Loc.Grave)) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); await x.D.Draw(x.Me, 1); },
            x => x.Targetable(x.My.Grave.Where(Gb)).Count() >= 3, async x => await x.Target(x.My.Grave.Where(Gb), "Shuffle which 3 Gladiator Beast cards into the Deck?", 3));
        {
            var s = Gladiator("Gladiator Beast Hoplomus");
            s.Base = (x, c, st) => { if (c == x.Self && GbOn(x)) st.BaseDef = 2400; };
            TagOut(s);
        }
        {
            var s = Gladiator("Gladiator Beast Spartacus");
            s.SummonOk = (x, by, k) => by?.Name == "Gladiator Beast Hoplomus";
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Is(EvKind.Summoned, x.Self)) await x.Search(c => c.Data.IsSpell && c.Data.Is("Equip") && Gb(c), "Add a Gladiator Beast Equip Spell", optional: true); };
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
            s.Can = x => Up(x) && x.MyMonsters().Any(m => m.FaceUp && Gb(m)) && x.My.Deck.Any(c => c.Data.IsMonster && Gb(c));
            s.Cost = async x => { await TributeSelf(x); await x.Target(x.MyMonsters().Where(m => m.FaceUp && Gb(m)), "Shuffle which Gladiator Beast into the Deck?"); };
            s.Run = async x =>
            {
                if (x.T0 is not { Loc: Loc.Monster } t) return;
                if (t.Data.IsFusion) await x.D.MoveTo(t, Loc.Extra, by: x.Self); else await x.D.ToDeck(t, top: true, shuffle: true);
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
            var s = GbEquip("Gladiator Beast's Battle Archfiend Shield");
            s.BattleShield = (x, m) => m == x.Self.EquippedTo;
            s.EffectShield = (x, m) => m == x.Self.EquippedTo;
        }
        static bool MySpecialGb(Ctx x) => x.Ev is { } e && IsSpecial(e) && e.Card is { } m && m.Controller == x.Me && Gb(m);
        Spell("Double Tag Team", async x => await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4), "Special Summon a Level 4 or lower Gladiator Beast"),
            x => MySpecialGb(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Concat(x.My.Deck).Any(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4));
        Spell("Gladiator Proving Ground", x => x.Search(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4, "Add a Level 4 or lower Gladiator Beast"), x => x.My.Deck.Any(c => c.Data.IsMonster && Gb(c) && c.Data.Level <= 4));
        {
            var s = Gladiator("Gladiator Beast Darius");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Is(EvKind.Summoned, x.Self) && GbOn(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && Gb(c))).Any()
                    && await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && Gb(c))), "Darius: Special Summon which Gladiator Beast from your GY? (optional)", optional: true) is { } g
                    && await x.D.SpecialSummon(g, x.Me, await x.D.ChoosePosition(x.Me, g), by: x.Self))
                { x.D.Flags[$"neg{g.Uid}"] = 1; Tie(x, g); }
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
                if (e.Is(EvKind.Summoned, x.Self) && x.Targetable(x.D.FieldCards.Where(c => c != x.Self)).Any())
                    await x.D.Destroy(await x.PickN(x.Targetable(x.D.FieldCards.Where(c => c != x.Self)), 0, 2, "Gyzarus: destroy up to 2 cards"), x.Self);
            };
            TagOut(s, 2, except: "Gladiator Beast Bestiari");
        }
        Spell("Gladiator Lash", async x => { if (x.Their.Hand.Count > 0 && await x.D.PickOne(x.Opp, x.Their.Hand, "Gladiator Lash: discard 1 card", x.Self) is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self); },
            x => MySpecialGb(x) && x.Their.Hand.Count > 0);

        // ---------------------------------------------------------------- 42 Lightsworn
        Spell("Solar Recharge", async x => { await x.D.Draw(x.Me, 2); foreach (var c in x.My.Deck.Take(2).ToList()) await x.D.ToGrave(c, x.Self); },
            x => x.My.Hand.Any(c => c.Data.IsMonster && Lightsworn(c)), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && Lightsworn(c)), 1, 1, "Discard 1 Lightsworn monster"), x.Self));
        {
            var s = ReviveBind("Glorious Illusion", x => x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c) && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), 1, "Special Summon which Lightsworn monster?", attack: true);
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Kind == EvKind.EndPhase && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp) foreach (var c in x.My.Deck.Take(2).ToList()) await x.D.ToGrave(c, x.Self); };
        }
        {
            var s = S("Judgment Dragon");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c)).Select(c => c.Name).Distinct().Count() >= 4;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.Can = x => Up(x) && x.My.Lp > 1000 && x.D.FieldCards.Any(c => c != x.Self);
            s.Cost = async x => x.D.Pay(x.Me, 1000, x.Self);
            s.Run = async x => await x.D.Destroy(x.D.FieldCards.Where(c => c != x.Self).ToList(), x.Self);
            LsEndMill(s, 4);
        }
        S("Celestia, Lightsworn Angel").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute || !x.D.LastTributes.Any(Lightsworn) || !await x.Ask("Celestia: send the top 4 cards of your Deck to the GY to destroy up to 2 opponent's cards?")) return;
            await LsMill(x, 4);
            await x.D.Destroy(await x.PickN(x.Targetable(x.Their.FieldCards), 0, 2, "Destroy up to 2 opponent's cards"), x.Self);
        };
        Spell("Light Spiral", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (LsMilled(e) && e.Player == x.Me && Lightsworn(e.Other!) && x.Self.OnField && x.Self.FaceUp) foreach (var c in x.Their.Deck.Take(1).ToList()) await x.D.Banish(c, x.Self);
        };
        {
            var s = S("Ehren, Lightsworn Monk");
            s.On = async (x, e) => { if (e.Kind == EvKind.DamageCalc && e.Card == x.Self && e.Other is { Loc: Loc.Monster, Defense: true } t) { await x.D.ToDeck(t, top: true, shuffle: true); x.D.BattleFlags.Add("nodamagecalc"); } };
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
                x.Self.Vars["nochangepos"] = x.D.Turn + 2;
                await x.D.ChangePosition(x.Self, true);
                if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self);
            };
            LsEndMill(s, 3);
        }
        S("Garoth, Lightsworn Warrior").On = async (x, e) =>
        {
            if (!LsMilled(e) || e.Player != x.Me || !Up(x) || e.Other is not { } src || !Lightsworn(src) || src.Name == "Garoth, Lightsworn Warrior" || src.Controller != x.Me) return;
            var l = x.My.Deck.Take(2).ToList();
            foreach (var c in l) await x.D.ToGrave(c, x.Self);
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
            s.On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.From == Loc.Deck && x.Self.Loc == Loc.Field && x.Self.FaceUp && x.Self.Var("shineseq") != x.D.Seq) { x.Self.Vars["shineseq"] = x.D.Seq; AddCounter(x, x.Self, 1, "shine"); } };
            s.Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && Lightsworn(c)) st.Add(100 * x.Self.Counters("shine"), 0); };
            s.DestroyInstead = async (x, battle) => { if (battle || x.Self.Counters("shine") < 2) return false; AddCounter(x, x.Self, -2, "shine"); return true; };
        }
        {
            var s = S("Lumina, Lightsworn Summoner");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c) && c.Data.Level <= 4)).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && Lightsworn(c) && c.Data.Level <= 4), "Special Summon which Lightsworn?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); };
            LsEndMill(s, 3);
        }
        Flip("Ryko, Lightsworn Hunter", async x =>
        {
            if (x.D.FieldCards.Any() && await x.Pick(x.D.FieldCards, "Ryko: destroy 1 card? (optional)", optional: true) is { } t) await x.D.Destroy(t, x.Self);
            await LsMill(x, 3);
        });
        Spell("Vanquishing Light", async x => { if (x.Ev!.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self); },
            x => x.Ev is { Kind: EvKind.Summoned } e && e.Card!.Valid() && x.D.Tributable(x.Me).Any(m => Lightsworn(m)),
            async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => Lightsworn(m)), "Tribute which Lightsworn?") is { } t) await x.D.Tribute(t, x.Self); }).Note = "A negated Summon is played as destroying the monster right after it.";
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
        S("Alien Warrior").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterCalc && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { } k) x.D.Flags[$"lastkiller{x.Self.Uid}"] = k.Uid + 1;
            if (DiedInBattle(x, e) && x.D.Flags.GetValueOrDefault($"lastkiller{x.Self.Uid}") is > 0 and var u && x.D.CardByUid(u - 1) is { Loc: Loc.Monster } m) AddCounter(x, m, 2, "a");
        };
        {
            var s = Spell("Brainwashing Beam", async x =>
            {
                if (x.T0 is not { Loc: Loc.Monster } t || !await x.D.TakeControl(t, x.Me)) { await Unbound(x); return; }
                x.Self.Vars["stay"] = 1; Tie(x, t);
            }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(WithA(x.OppMonsters())).Any(), async x => await x.Target(WithA(x.OppMonsters()), "Take control of which monster?"));
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || TiedMonster(x) is not { } m) return;
                if (m.Loc != Loc.Monster || m.Controller != x.Me) { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.Destroy(x.Self, x.Self); return; }
                if (e.Kind == EvKind.EndPhase && e.Player == x.Me) { AddCounter(x, m, -1, "a"); if (m.Counters("a") == 0) await x.D.Destroy(x.Self, x.Self); }
            };
            s.Note = "When the beam leaves, the monster stays with you (control returns only by the usual rules).";
        }
        S("Alien Hunter").On = async (x, e) => { if (Killed(x, e) && x.D.Flags.GetValueOrDefault($"hadA{e.Other!.Uid}") == 1 && x.D.Attacker == x.Self) StrikeAgain(x); if (e.Kind == EvKind.DamageCalc && (e.Card == x.Self ? e.Other : null) is { } t) x.D.Flags[$"hadA{t.Uid}"] = t.Counters("a") > 0 ? 1 : 0; };
        {
            var s = S("Alien Mother");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.DamageCalc && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { } t) x.D.Flags[$"hadA{t.Uid}"] = t.Counters("a") > 0 ? 1 : 0;
                if (KilledToGy(x, e) && x.D.Flags.GetValueOrDefault($"hadA{e.Other!.Uid}") == 1) x.D.Flags[$"mother{x.Self.Uid}:{e.Other.Uid}"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && Up(x))
                    foreach (var c in x.Their.Grave.Where(c => x.D.Flags.GetValueOrDefault($"mother{x.Self.Uid}:{c.Uid}") == x.D.Turn).ToList())
                        if (x.D.FreeMonsterZones(x.Me) > 0 && await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self)) { int i = 0; while (x.D.Flags.ContainsKey($"mkid{x.Self.Uid}:{i}")) i++; x.D.Flags[$"mkid{x.Self.Uid}:{i}"] = c.Uid + 1; }
                if (e.Is(EvKind.LeftField, x.Self))
                    for (int i = 0; x.D.Flags.TryGetValue($"mkid{x.Self.Uid}:{i}", out var u); i++) { x.D.Flags.Remove($"mkid{x.Self.Uid}:{i}"); if (x.D.CardByUid(u - 1) is { Loc: Loc.Monster } k) await x.D.Destroy(k, x.Self); }
            };
        }
        {
            var s = S("Cosmic Horror Gangi'el");
            s.TributesNeeded = x => x.MyMonsters().Any(m => m.Owner == x.Opp) ? 1 : 2;
            s.TributeOk = (x, t) => !x.MyMonsters().Any(m => m.Owner == x.Opp) || t.Owner == x.Opp;
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.OppMonsters().Any();
            s.Run = async x => { if (await x.Pick(x.OppMonsters(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a"); };
        }
        {
            var s = Flip("Alien Grey", async x => { x.Self.Vars["flipped"] = 1; if (await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a"); });
            var flip = s.On!;
            s.On = async (x, e) => { await flip(x, e); if (DiedInBattle(x, e) && x.D.Flags.GetValueOrDefault($"greyflip{x.Self.Uid}") == 1) await x.D.Draw(x.Me, 1); if (e.Is(EvKind.Flipped, x.Self)) x.D.Flags[$"greyflip{x.Self.Uid}"] = 1; };
        }
        {
            var s = S("Alien Skull");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.OppMonsters().Any(m => m.FaceUp && x.D.Level(m) <= 3) && !x.My.NormalSummoned;
            s.Proc = async x =>
            {
                if (await x.Pick(x.OppMonsters().Where(m => m.FaceUp && x.D.Level(m) <= 3), "Tribute which opponent's monster?") is not { } t) return;
                await x.D.Tribute(t, x.Self);
                if (await x.D.SpecialSummon(x.Self, x.Opp, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) AddCounter(x, x.Self, 1, "a");
                x.My.NormalSummoned = true;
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
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && (NameOf(m).Contains("Alien") || m.Data.Archetype == "Alien")), "Destroy which Alien?") is not { } a) return;
            int n = x.D.Level(a);
            await x.D.Destroy(a, x.Self);
            for (int i = 0; i < n && x.OppMonsters().Any(m => m.FaceUp); i++) if (await x.Pick(x.OppMonsters().FaceUp(), $"Place an A-Counter ({i + 1}/{n}) on which monster?") is { } t) AddCounter(x, t, 1, "a");
        }, x => x.MyMonsters().Any(m => m.FaceUp && (NameOf(m).Contains("Alien") || m.Data.Archetype == "Alien")));
        {
            var s = Spell("Mass Hypnosis", async x =>
            {
                foreach (var t in x.T.Where(t => t.Loc == Loc.Monster)) await x.D.TakeControl(t, x.Me);
                x.Self.Vars["stay"] = 1;
                x.D.Later(x.D.Turn, Phase.End, async () => { if (x.Self.OnField) await x.D.Destroy(x.Self, x.Self); });
            }, x => x.MyMonsters().Any(m => NameOf(m).Contains("Alien")) && x.Targetable(WithA(x.OppMonsters())).Any(),
            async x => { var l = x.Targetable(WithA(x.OppMonsters())).ToList(); x.T.AddRange(await x.PickN(l, 1, Math.Min(3, Math.Min(l.Count, x.D.FreeMonsterZones(x.Me))), "Take control of up to 3 monsters with A-Counters")); });
        }
        Spell("\"A\" Cell Breeding Device", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp && x.OppMonsters().Any(m => m.FaceUp) && await x.Pick(x.OppMonsters().FaceUp(), "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a");
        };
        {
            var s = Spell("\"A\" Cell Incubator", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && x.D.Flags.GetValueOrDefault($"incub{x.Self.Uid}") is > 0 and var n)
                    for (int i = 0; i < n && x.D.FaceUpMonsters.Any(); i++) if (await x.Pick(x.D.FaceUpMonsters, "Place an A-Counter on which monster?") is { } t) AddCounter(x, t, 1, "a");
                if (x.Self.OnField) x.D.Flags[$"incub{x.Self.Uid}"] = x.Self.Counters("a");
            };
            s.Note = "It gains its A-Counters only from cards that remove A-Counters through it (Alien Telepath etc. don't report to it yet).";
        }
        {
            var s = GeminiCard("Alien Hypno");
            s.Can = x => GeminiOn(x) && x.D.Phase is Phase.Main1 or Phase.Main2 && x.D.FreeMonsterZones(x.Me) > 0 && WithA(x.OppMonsters()).Any();
            s.Run = async x => { if (await x.Pick(WithA(x.OppMonsters()), "Take control of which monster?") is { } t && await x.D.TakeControl(t, x.Me)) { int i = 0; while (x.D.Flags.ContainsKey($"hyp{x.Self.Uid}:{i}")) i++; x.D.Flags[$"hyp{x.Self.Uid}:{i}"] = t.Uid + 1; } };
            s.On = async (x, e) =>
            {
                var held = new List<Card>();
                for (int i = 0; x.D.Flags.TryGetValue($"hyp{x.Self.Uid}:{i}", out var u); i++) held.Add(x.D.CardByUid(u - 1));
                if (e.Is(EvKind.LeftField, x.Self)) { foreach (var m in held.Where(m => m.Loc == Loc.Monster && m.Controller != m.Owner)) await x.D.TakeControl(m, m.Owner); for (int i = 0; i < held.Count; i++) x.D.Flags.Remove($"hyp{x.Self.Uid}:{i}"); return; }
                if (e.Kind == EvKind.EndPhase && e.Player == x.Me && GeminiOn(x))
                    foreach (var m in held.Where(m => m.Loc == Loc.Monster && m.Controller == x.Me)) { AddCounter(x, m, -1, "a"); if (m.Counters("a") == 0) await x.D.Destroy(m, x.Self); }
            };
        }
        Spell("Detonator Circle \"A\"", async x =>
        {
            if (await x.Pick(WithA(x.D.FaceUpMonsters), "Destroy which monster with an A-Counter?") is not { } t) return;
            await x.D.Destroy(t, x.Self);
            await x.D.Damage(x.Me, 1000, x.Self); await x.D.Damage(x.Opp, 1000, x.Self);
        }, x => WithA(x.D.FaceUpMonsters).Any());
        Spell("Interdimensional Warp", async x =>
        {
            var mine = await x.Pick(x.MyMonsters(), "Give which of your monsters?");
            var theirs = await x.Pick(WithA(x.OppMonsters()), "Take which monster with an A-Counter?");
            if (mine == null || theirs == null) return;
            await x.D.TakeControl(mine, x.Opp); await x.D.TakeControl(theirs, x.Me);
        }, x => x.MyMonsters().Any() && WithA(x.OppMonsters()).Any());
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
        Spell("Convulsion of Nature", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (x.Self.OnField && x.Self.FaceUp && x.Self.Var("convul") != x.D.Seq)
            { x.Self.Vars["convul"] = x.D.Seq; foreach (var p in x.D.Players) if (p.Deck.Count > 0) { x.D.Reveal(0, p.Deck[0]); x.D.Reveal(1, p.Deck[0]); } }
        };
        S("Convulsion of Nature").Note = "Each Deck's top card is shown to both players whenever it changes (the Deck is not drawn upside down on screen yet).";
        {
            var s = Spell("Pole Position", async x => { x.Self.Vars["stay"] = 1; x.D.Flags[$"pole{x.Self.Uid}"] = 1; });
            static IEnumerable<Card> Top(Ctx x) { var up = x.D.FaceUpMonsters.ToList(); if (up.Count == 0) return up; int max = up.Max(m => x.Atk(m)); return up.Where(m => x.Atk(m) == max); }
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && x.Self.OnField && x.Self.FaceUp && c != null && c.Loc == Loc.Monster && c.FaceUp && x.D.FaceUpMonsters.All(m => m == c || m.Data.Atk <= c.Data.Atk);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self) && x.D.Flags.GetValueOrDefault($"pole{x.Self.Uid}") == 1) { x.D.Flags.Remove($"pole{x.Self.Uid}"); await x.D.Destroy(Top(x).ToList(), x.Self); }
            };
            s.Note = "The monster it protects is the one with the highest printed ATK (live ATK would ask this rule again).";
        }

        // ---------------------------------------------------------------- the last Coin / dice cards + Mutant Mindmaster
        Spell("Dice Re-Roll", async x => { x.D.Flags[$"reroll{x.Me}"] = x.D.Turn; x.D.Flags[$"rerollturn{x.Me}"] = x.D.Turn; },
            x => x.D.Flags.GetValueOrDefault($"rerollturn{x.Me}") != x.D.Turn).Note = "Activate it BEFORE the roll: the next die rolled this turn (by either player) is rolled again automatically, once, and the second cup reads DICE RE-ROLL. A die already rolled stays as it is. With several dice (Fire Darts) only the first is rolled again.";
        {
            var s = Spell("Lucky Chance", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || !x.Self.FaceUp) return;
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false } l && l.Card.Data.IsMonster && System.Text.RegularExpressions.Regex.IsMatch(l.Card.Data.Desc, @"toss a coin(?! [23] times| twice)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                    && x.Self.Var("luckychain") != x.D.Flags.GetValueOrDefault("chainid") + 1)
                {
                    x.Self.Vars["luckychain"] = x.D.Flags.GetValueOrDefault("chainid") + 1;
                    x.Self.Vars["luckycall"] = 1 + await x.D.ChooseText(x.Me, "Lucky Chance: call it", new[] { "Heads", "Tails" }, x.Self);
                    x.Self.Vars["luckylink"] = l.Card.Uid + 1; x.Self.Vars["luckycoins"] = x.D.CoinLog.Count;
                }
                if (e.Kind == EvKind.Resolved && e.Link?.Card.Uid + 1 == x.Self.Var("luckylink") && x.Self.Var("luckycall") > 0)
                {
                    bool won = x.D.CoinLog.Skip(x.Self.Var("luckycoins")).FirstOrDefault() is var (_, heads) && heads == (x.Self.Var("luckycall") == 1);
                    x.Self.Vars["luckycall"] = 0;
                    if (won && x.D.CoinLog.Count > x.Self.Var("luckycoins")) await x.D.Draw(x.Me, 1);
                }
                if (e.Kind == EvKind.Resolved && e.Link?.Number == 1) x.D.Flags["chainid"] = x.D.Flags.GetValueOrDefault("chainid") + 1;
            };
        }
        S("Mutant Mindmaster").On = async (x, e) =>
        {
            if (e.Kind != EvKind.AttackDeclared || e.Card != x.Self || !x.OppMonsters().Any(m => m.FaceUp && !m.Defense) || x.D.FreeMonsterZones(x.Me) == 0) return;
            if (await x.Pick(x.OppMonsters().Where(m => m.FaceUp && !m.Defense), "Mutant Mindmaster: take control of which monster to attack with? (optional)", optional: true) is not { } t) return;
            if (!await x.D.TakeControl(t, x.Me)) return;
            var target = x.D.AttackTarget;
            x.D.AttackNegated = true;
            int turn = x.D.Turn; var d = x.D;
            d.Linger(turn, (q, c, p) => q == Q.DirectAttack && c == t);
            if (target != null && target.Valid()) { t.Vars["mmtarget"] = target.Uid + 1; }
            d.Watch(turn, async ev => { if (ev.Kind == EvKind.BattleEnd && t.Valid() && t.Controller != t.Owner) await d.TakeControl(t, t.Owner); });
        };
        S("Mutant Mindmaster").Note = "Its attack is replaced: it stops, and the stolen monster can attack in its place this Battle Phase (not directly); it goes back at the end of the Battle Phase.";
    }
}
