namespace PoC.Engine;

// 3.0 expansion, test groups 15-19: Six Samurai, LV monsters, Spell Counters, other counters, Gemini.
public static partial class Scripts
{
    static bool SixSam(Card c) => c.In("Six Samurai");
    static bool OtherSamurai(Ctx x) => x.MyMonsters().Any(m => m != x.Self && m.FaceUp && SixSam(m) && NameOf(m) != NameOf(x.Self));

    /// "If this card would be destroyed, you can destroy another face-up Six Samurai monster you control instead."
    static void SamuraiShield(Script s, bool anySamurai = false)
    {
        s.DestroyInstead = async (x, battle) =>
        {
            var l = x.MyMonsters().Where(m => m != x.Self && m.FaceUp && SixSam(m)).ToList();
            if (l.Count == 0 || !await x.Ask($"Destroy another Six Samurai instead of {x.Self.Name}?")) return false;
            if (await x.Pick(l, "Destroy which Six Samurai instead?") is not { } t) return false;
            await x.D.Destroy(t, x.Self);
            return true;
        };
    }

    /// LV monsters: during your Standby Phase, send this face-up card to the GY to Special Summon `next` from hand or Deck
    /// (not the turn it was Summoned / flipped, when `notFresh`).
    static void LvStandby(Script s, string next, Func<Ctx, bool>? when = null, bool notFresh = false, bool ignore = false)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind != EvKind.Standby || e.Player != x.Me || !Up(x) || (when != null && !when(x)) || (notFresh && x.Self.SummonTurn == x.D.Turn)) return;
            var l = x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == next).ToList();
            if (l.Count == 0 || !await x.Ask($"Send {x.Self.Name} to the GY to Special Summon {next}?")) return;
            await x.D.ToGrave(x.Self, x.Self);
            await SummonPick(x, l, $"Special Summon {next}", ignore: ignore);
            x.D.Shuffle(x.Me);
        };
    }

    static bool HoldsSpell(Card c) => c.OnField && c.FaceUp && c.Data.Desc.Contains("Spell Counter", StringComparison.OrdinalIgnoreCase);
    static int MySpellCounters(Ctx x) => x.My.FieldCards.Sum(c => c.Counters("spell"));
    /// Remove n Spell Counters from your side of the field (from the cards you pick).
    static async Flow RemoveSpellCounters(Ctx x, int n)
    {
        while (n > 0)
        {
            var l = x.My.FieldCards.Where(c => c.Counters("spell") > 0).ToList();
            if (l.Count == 0) return;
            var c = l.Count == 1 ? l[0] : await x.Pick(l, $"Remove a Spell Counter from which card? ({n} left)");
            if (c == null) return;
            AddCounter(x, c, -1, "spell"); n--;
        }
    }
    static void SpellCountersMax(Script s, int per, int max)
    {
        var on = s.On;
        s.On = async (x, e) =>
        {
            if (on != null) await on(x, e);
            if (e.Kind == EvKind.Resolved && Up(x) && e.Link is { IsCardActivation: true } l && l.Card.Data.IsSpell) AddCounter(x, x.Self, Math.Min(per, max - x.Self.Counters("spell")), "spell");
        };
    }

    /// Cloudian: battle-proof, destroyed in face-up Defense; Normal Summoned: 1 Fog Counter per Cloudian on the field.
    static Script NewCloudian(string name, bool battleProof = true)
    {
        var s = S(name);
        s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, x.AllMonsters().Count(m => m.FaceUp && NameOf(m).Contains("Cloudian")), "fog"); };
        Cloudian(s, battleProof);
        return s;
    }

    static void CardsPX07(CardDb db)
    {
        // ---------------------------------------------------------------- 15 Six Samurai
        Spell("Shien's Spy", async x => { if (x.T0 is { Loc: Loc.Monster } t && t.Controller == x.Me && await x.D.TakeControl(t, x.Opp)) x.D.Later(x.D.Turn, Phase.End, async () => { if (t.Valid() && t.Controller != t.Owner) await x.D.TakeControl(t, t.Owner); }); },
            x => x.Targetable(x.MyMonsters().FaceUp()).Any() && x.D.FreeMonsterZones(x.Opp) > 0, async x => await x.Target(x.MyMonsters().FaceUp(), "Give which monster to your opponent?"));
        S("Tenkabito Shien").Forbid = (x, q, c) => q == Q.AffectedByTrap && c == x.Self;
        {
            var s = S("Grandmaster of the Six Samurai");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Any(m => m.FaceUp && SixSam(m)) && !x.MyMonsters().Any(m => NameOf(m) == "Grandmaster of the Six Samurai");
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.NormalSummonOk = x => !x.MyMonsters().Any(m => NameOf(m) == "Grandmaster of the Six Samurai");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.Other?.Controller == x.Opp && e.From == Loc.Monster && x.Self.Owner == x.Me)
                    if (await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))), "Add which Six Samurai from your GY to your hand?") is { } c) await x.D.ToHand(c, x.Self);
            };
        }
        {
            var s = S("The Six Samurai - Irou");
            s.On = async (x, e) => { if (e.Kind == EvKind.DamageStart && e.Card == x.Self && e.Other is { FaceUp: false, Defense: true } t && Up(x) && OtherSamurai(x)) await x.D.Destroy(t, x.Self); };
            SamuraiShield(s);
        }
        {
            var s = EquipStat("Legendary Ebon Steed", 0, (x, m) => SixSam(m));
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(200, 200); };
            s.BattleShield = (x, m) => m == x.Self.EquippedTo;
            s.EffectShield = (x, m) => m == x.Self.EquippedTo;
        }
        OnBattleDeath("Shien's Footsoldier", async x =>
        {
            var l = x.My.Deck.Where(c => c.Data.IsMonster && SixSam(c) && c.Data.Level <= 3).ToList();
            if (l.Count > 0 && await x.Ask("Shien's Footsoldier: Special Summon a Level 3 or lower Six Samurai from your Deck?")) { await SummonPick(x, l, "Special Summon which Six Samurai?"); x.D.Shuffle(x.Me); }
        });
        Spell("Return of the Six Samurai", async x =>
        {
            if (x.T0 is not { Loc: Loc.Grave } t || !await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self)) return;
            x.D.Later(x.D.Turn, Phase.End, async () => { if (t.Loc == Loc.Monster) await x.D.Destroy(t, x.Self); });
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))).Any(),
        async x => await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)), "Special Summon which Six Samurai?"));
        foreach (var (name, faceUp) in new[] { ("The Six Samurai - Yaichi", false), ("The Six Samurai - Kamon", true) })
        {
            var s = S(name);
            s.OncePerTurn = true;
            IEnumerable<Card> T(Ctx x) => x.AllSpells().Where(c => c.FaceUp == faceUp && c != x.Self);
            s.Can = x => Up(x) && OtherSamurai(x) && x.Targetable(T(x)).Any();
            s.Cost = async x => { x.Self.Vars["noatk"] = x.D.Turn; await x.Target(T(x), "Destroy which Spell/Trap?"); };
            s.Run = async x => { if (OtherSamurai(x) && x.T0 is { } t && t.Loc is Loc.Spell or Loc.Field) await x.D.Destroy(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
            SamuraiShield(s);
        }
        {
            var s = S("Shien's Castle of Mist");
            s.CalcAtk = (x, c, vs, atk) => vs != null && x.D.Attacker == c && x.D.AttackTarget == vs && SixSam(vs) && x.Self.Loc == Loc.Field ? atk - 500 : atk;
        }
        S("Swift Samurai Storm!").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterDamage && x.Self.OnField && x.Self.FaceUp && x.Self.Var("storm") != x.D.Turn
                && new[] { e.Card, e.Other }.Any(m => m != null && m.Controller == x.Me && SixSam(m)))
            { x.Self.Vars["storm"] = x.D.Turn; foreach (var m in x.MyMonsters().Where(m => m.FaceUp && SixSam(m))) x.D.Boost(m, 300); }
        };
        {
            var s = S("Great Shogun Shien");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Count(m => m.FaceUp && SixSam(m)) >= 2;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && l.Player == x.Opp && !l.Card.Data.IsMonster && Up(x)) x.D.Flags[$"shien{x.Opp}"] = x.D.Turn; };
            s.Forbid = (x, q, c) => q == Q.Activate && Up(x) && c != null && c.Controller == x.Opp && !c.Data.IsMonster && c.Loc != Loc.Monster && x.D.Flags.GetValueOrDefault($"shien{x.Opp}") == x.D.Turn;
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Yariza");
            s.Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && OtherSamurai(x);
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Nisashi");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && OtherSamurai(x);
            SamuraiShield(s);
        }
        {
            var s = S("The Six Samurai - Zanji");
            s.On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && e.Card == x.Self && e.Other is { Loc: Loc.Monster } t && Up(x) && OtherSamurai(x)) await x.D.Destroy(t, x.Self); };
            SamuraiShield(s);
        }
        Spell("Breakthrough!", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => SixSam(m)), "Select which Six Samurai?") is not { } sel) return;
            int me = x.Me, turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == sel && e.Other?.Owner != me)
                    d.LingerAllow(turn, (q, c, p) => q == Q.DirectAttack && c != null && c.Controller == me && (SixSam(c) || NameOf(c) == "Great Shogun Shien"));
            });
        }, x => x.MyMonsters().Any(m => SixSam(m)));
        Spell("Backs to the Wall", async x =>
        {
            x.D.Pay(x.Me, x.My.Lp - 100, x.Self);
            while (x.D.FreeMonsterZones(x.Me) > 0)
            {
                var have = x.MyMonsters().Select(m => NameOf(m)).ToHashSet();
                var l = x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c) && !have.Contains(c.Name) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)).GroupBy(c => c.Name).Select(g => g.First()).ToList();
                if (l.Count == 0 || await x.Pick(l, "Special Summon which Six Samurai?") is not { } c) break;
                await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            }
        }, x => x.My.Lp > 100 && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Grave.Any(c => c.Data.IsMonster && SixSam(c)));
        {
            var s = S("Enishi, Shien's Chancellor");
            s.NoNormalSummon = true;   // "must be Special Summoned by ...": the engine's proper-Summon rule (Duel.NeedsProper) handles revives
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Count(c => c.Data.IsMonster && SixSam(c)) >= 2;
            s.Proc = async x =>
            {
                foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)), 2, 2, "Banish 2 Six Samurai from your GY")) await x.D.Banish(c, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Targetable(x.D.FaceUpMonsters).Any();
            s.Cost = async x => { x.Self.Vars["noatk"] = x.D.Turn; await x.Target(x.D.FaceUpMonsters, "Destroy which face-up monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
        }
        Spell("Double-Edged Sword Technique", async x =>
        {
            var up = new List<Card>();
            foreach (var t in x.T.Where(t => t.Loc == Loc.Grave).Take(x.D.FreeMonsterZones(x.Me))) if (await x.D.SpecialSummon(t, x.Me, false, by: x.Self)) up.Add(t);
            int me = x.Me;
            x.D.Later(x.D.Turn, Phase.End, async () =>
            {
                var on = up.Where(m => m.Loc == Loc.Monster).ToList();
                int dmg = on.Sum(m => x.Atk(m));
                await x.D.Destroy(on, x.Self);
                if (dmg > 0) await x.D.Damage(me, dmg, x.Self);
            });
        }, x => x.D.FreeMonsterZones(x.Me) >= 2 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c))).Count() >= 2,
        async x => await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && SixSam(c)), "Special Summon which 2 Six Samurai?", 2));
        S("Swiftstrike Armor").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Drew || e.Player != x.Me || e.Arg != 1 || !x.Self.OnField || !x.Self.FaceUp) return;
            foreach (var c in (e.Cards ?? new()).Where(c => c.Loc == Loc.Hand && c.Data.IsMonster && SixSam(c)).ToList())
                if (x.D.FreeMonsterZones(x.Me) > 0 && await x.Ask($"Swiftstrike Armor: reveal {c.Name} and Special Summon it?")) { x.D.Reveal(x.Opp, c); await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); }
        };
        {
            var s = Union("Spirit of the Six Samurai", (x, m) => SixSam(m));
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo && x.Self.Var("union") == 1) st.Add(500, 500); };
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self.EquippedTo && x.Self.Var("union") == 1 && e.Other?.Owner == x.Opp) await x.D.Draw(x.Me, 1); };
        }
        Spell("Cunning of the Six Samurai", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => x.MyMonsters().Any(m => m.FaceUp && SixSam(m)) && x.Targetable(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster && SixSam(c))).Any(),
            async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && SixSam(m)), "Send which Six Samurai to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
                await x.Target(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster && SixSam(c) && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Special Summon which Six Samurai?");
            });
        {
            var s = S("Six Samurai United");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Summoned && (SummonKind)e.Arg != SummonKind.Flip && e.Card is { } m && SixSam(m) && x.Self.OnField && x.Self.FaceUp && x.Self.Counters("bushido") < 2 && x.Self.Var("bushseq") != x.D.Seq)
                { x.Self.Vars["bushseq"] = x.D.Seq + 1; AddCounter(x, x.Self, 1, "bushido"); }
            };
            s.IgnCan = x => x.Self.Counters("bushido") > 0;
            s.IgnRun = async x => { int n = x.Self.Counters("bushido"); await x.D.ToGrave(x.Self, x.Self); await x.D.Draw(x.Me, n); };
        }

        // ---------------------------------------------------------------- 16 LV monsters
        {
            var s = S("Mystic Swordsman LV4");
            s.NoNormalSummon = false; s.NormalSummonOk = x => false;
            LevelUp(s, "Mystic Swordsman LV6");
            StartDamageKill(s, faceDown: true);
            s.Note = "It can be Set (its Normal Summon is blocked, its Set is not).";
        }
        {
            var s = Flip("Dark Mimic LV1", x => x.D.Draw(x.Me, 1));
            LvStandby(s, "Dark Mimic LV3");
        }
        S("Dark Mimic LV3").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self)) x.D.Flags[$"mimic{x.Self.Uid}"] = x.Self.SummonedBy == "Dark Mimic LV1" ? 1 : 0;
            if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc == Loc.Grave) await x.D.Draw(x.Me, x.D.Flags.GetValueOrDefault($"mimic{x.Self.Uid}") == 1 ? 2 : 1);
        };
        {
            var s = S("Ultimate Insect LV1");
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self;
            LvStandby(s, "Ultimate Insect LV3", notFresh: true);
        }
        foreach (var (name, next, by, minus, def) in new[] { ("Ultimate Insect LV3", "Ultimate Insect LV5", "Ultimate Insect LV1", 300, false), ("Ultimate Insect LV5", "Ultimate Insect LV7", "Ultimate Insect LV3", 500, false), ("Ultimate Insect LV7", "", "Ultimate Insect LV5", 700, true) })
        {
            var s = S(name);
            s.Stats = (x, c, st) => { if (Up(x) && x.Self.SummonedBy == by && c.Controller == x.Opp) st.Add(-minus, def ? -minus : 0); };
            if (next.Length > 0) LvStandby(s, next, notFresh: true);
        }
        {
            var s = S("Mystic Swordsman LV6");
            s.NormalSummonOk = x => false;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.DamageStart || e.Card != x.Self || e.Other is not { FaceUp: false, Defense: true } t || !Up(x)) return;
                if (await x.Ask("Mystic Swordsman LV6: put the destroyed monster on top of your opponent's Deck instead of the GY?")) await x.D.ToDeck(t, top: true);
                else await x.D.Destroy(t, x.Self);
            };
        }
        {
            var s = S("Silent Magician LV4");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters("spell"), 0); };
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Drew && e.Player == x.Opp && Up(x) && x.Self.Counters("spell") < 5) { AddCounter(x, x.Self, 1, "spell"); if (x.Self.Counters("spell") == 5) x.Self.Vars["five"] = x.D.Turn; }
            };
            LvStandby(s, "Silent Magician LV8", when: x => x.Self.Counters("spell") >= 5 && x.Self.Var("five") < x.D.Turn, ignore: false);
        }
        {
            var s = S("Silent Magician LV8");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by?.Name == "Silent Magician LV4";
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self && x.D.Targeter?.Controller == x.Opp;
        }
        // Allure Queen: equip 1 opponent's monster (Level limit) to this card; it takes the battle destruction instead.
        Script Allure(string name, int maxLv, string? needBy, string? next)
        {
            var s = S(name);
            static Card? Held(Ctx x) => x.D.EquipsOf(x.Self).FirstOrDefault(e => e.Var("allure") == x.Self.Uid + 1);
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.Phase is Phase.Main1 or Phase.Main2 && (needBy == null || x.Self.SummonedBy == needBy) && Held(x) == null && x.My.FreeSpellZones > 0 && x.OppMonsters().Any(m => x.D.Level(m) <= maxLv);
            s.Run = async x =>
            {
                if (await x.Pick(x.OppMonsters().Where(m => x.D.Level(m) <= maxLv), "Equip which monster to this card?") is not { } t || !Up(x) || !x.D.Place(t, x.Me, Loc.Spell)) return;
                t.FaceUp = true; t.Vars["allure"] = x.Self.Uid + 1;
                await x.D.Equip(t, x.Self);
            };
            s.DestroyInstead = async (x, battle) => { if (!battle || Held(x) is not { } e) return false; await x.D.Destroy(e, x.Self); return true; };
            if (next != null) LvStandby(s, next, when: x => Held(x) != null);
            return s;
        }
        Allure("Allure Queen LV3", 3, null, "Allure Queen LV5");
        Allure("Allure Queen LV5", 5, "Allure Queen LV3", "Allure Queen LV7");
        Allure("Allure Queen LV7", 99, "Allure Queen LV5", null);
        // Dark Lucius: monsters it destroys by battle are negated (LV8: banished too).
        foreach (var (name, need, next) in new[] { ("Dark Lucius LV4", (string?)null, "Dark Lucius LV6"), ("Dark Lucius LV6", "Dark Lucius LV4", "Dark Lucius LV8"), ("Dark Lucius LV8", "Dark Lucius LV6", (string?)null) })
        {
            var s = S(name);
            bool on(Ctx x) => need == null || x.Self.SummonedBy == need;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && on(x) && e.Other is { } v && v.Owner == x.Opp)
                {
                    x.D.Flags[$"neg{v.Uid}"] = 1;
                    x.Self.Vars["lucius"] = x.D.Turn;
                    if (name.EndsWith("LV8") && v.Loc == Loc.Grave) await x.D.Banish(v, x.Self);
                }
            };
            if (next != null) LvStandby(s, next, when: x => x.Self.Var("lucius") > 0 && x.Self.Var("lucius") < x.D.Turn);
        }

        // ---------------------------------------------------------------- 17 Spell Counters
        {
            var s = S("Apprentice Magician");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && x.Targetable(x.D.FieldCards.Where(HoldsSpell)).Any())
                    if (await x.Pick(x.Targetable(x.D.FieldCards.Where(HoldsSpell)), "Place a Spell Counter on which card?") is { } t) AddCounter(x, t, 1, "spell");
                if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc == Loc.Grave && x.My.Deck.Any(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level <= 2)
                    && await x.Ask("Apprentice Magician: Special Summon a Level 2 or lower Spellcaster face-down?"))
                {
                    var c = await x.Pick(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level <= 2), "Which Spellcaster?");
                    if (c != null) await x.D.SpecialSummon(c, x.Me, true, faceUp: false, by: x.Self);
                    x.D.Shuffle(x.Me);
                }
            };
        }
        {
            var s = Spell("Pitch-Black Power Stone", async x => { x.Self.Vars["stay"] = 1; AddCounter(x, x.Self, 3, "spell"); });
            s.IgnCan = x => x.D.TurnPlayer == x.Me && Hopt(x) && x.Self.Counters("spell") > 0 && x.Targetable(x.D.FieldCards.Where(c => c != x.Self && HoldsSpell(c))).Any();
            s.IgnRun = async x =>
            {
                UseHopt(x);
                if (await x.Pick(x.Targetable(x.D.FieldCards.Where(c => c != x.Self && HoldsSpell(c))), "Move a Spell Counter to which card?") is not { } t) return;
                AddCounter(x, x.Self, -1, "spell"); AddCounter(x, t, 1, "spell");
                if (x.Self.Counters("spell") == 0) await x.D.Destroy(x.Self, x.Self);
            };
        }
        Spell("Mega Ton Magical Cannon", async x => await x.D.Destroy(x.Their.FieldCards.ToList(), x.Self), x => MySpellCounters(x) >= 10, async x => await RemoveSpellCounters(x, 10));
        {
            var s = S("Magical Marionette");
            SpellCountersMax(s, 1, 99);
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(200 * x.Self.Counters("spell"), 0); };
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 2 && x.Targetable(x.AllMonsters()).Any();
            s.Cost = async x => { AddCounter(x, x.Self, -2, "spell"); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        Spell("Exhausting Spell", async x => { foreach (var c in x.D.FieldCards.Where(c => c.Counters("spell") > 0)) AddCounter(x, c, -c.Counters("spell"), "spell"); }, x => x.D.FieldCards.Any(c => c.Counters("spell") > 0));
        {
            var s = S("Skilled White Magician");
            SpellCounters(s);
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 3 && !x.D.Forbidden(Q.Tribute, x.Self) && x.My.Hand.Concat(x.My.Deck).Concat(x.My.Grave).Any(c => c.Name == "Buster Blader" && x.D.CanSpecialSummon(c, x.Me, by: x.Self, ignoreZones: true));
            s.Cost = async x => await x.D.Tribute(x.Self, x.Self);
            s.Run = async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Concat(x.My.Grave).Where(c => c.Name == "Buster Blader"), "Special Summon Buster Blader"); x.D.Shuffle(x.Me); };
        }
        Flip("Magical Plant Mandragola", async x => { foreach (var c in x.D.FieldCards.Where(HoldsSpell)) AddCounter(x, c, 1, "spell"); });
        {
            var s = S("Armor Exe");
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.SummonTurn == x.D.Turn;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Standby || !Up(x)) return;
                if (MySpellCounters(x) > 0 && await x.Ask("Armor Exe: remove 1 Spell Counter from your side of the field (or it is destroyed)?")) await RemoveSpellCounters(x, 1);
                else await x.D.Destroy(x.Self, x.Self);
            };
        }
        Spell("Miracle Restoring", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => MySpellCounters(x) >= 2 && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Name is "Dark Magician" or "Buster Blader")).Any(),
            async x => { await RemoveSpellCounters(x, 2); await x.Target(x.My.Grave.Where(c => c.Name is "Dark Magician" or "Buster Blader"), "Special Summon which monster?"); });
        Spell("Anti-Spell", async x => await x.D.Negate(x.Ev!.Link!),
            x => x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Data.IsSpell && MySpellCounters(x) >= 2, async x => await RemoveSpellCounters(x, 2));
        {
            var s = S("Legendary Flame Lord");
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && l.Card.Data.IsSpell && Up(x)) AddCounter(x, x.Self, 1, "spell"); };
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 3;
            s.Cost = async x => AddCounter(x, x.Self, -3, "spell");
            s.Run = async x => await x.D.Destroy(x.AllMonsters().Where(m => m != x.Self).ToList(), x.Self);
        }
        S("Tower of Babel").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Resolved || !x.Self.OnField || !x.Self.FaceUp || e.Link is not { IsCardActivation: true } l || !l.Card.Data.IsSpell) return;
            AddCounter(x, x.Self, 1, "spell");
            if (x.Self.Counters("spell") >= 4) { await x.D.Destroy(x.Self, x.Self); if (x.Self.Loc != Loc.Spell) await x.D.Damage(l.Player, 3000, x.Self); }
        };
        {
            var s = S("Blast Magician");
            SpellCountersMax(s, 1, 99);
            s.Can = x => Up(x) && x.Self.Counters("spell") > 0 && x.Targetable(x.D.FaceUpMonsters.Where(m => x.Atk(m) <= 700 * x.Self.Counters("spell"))).Any();
            s.Cost = async x =>
            {
                int max = x.Self.Counters("spell");
                int n = 1 + await x.D.ChooseText(x.Me, "Remove how many Spell Counters?", Enumerable.Range(1, max).Select(i => $"{i} (ATK {700 * i} or less)").ToList(), x.Self);
                AddCounter(x, x.Self, -n, "spell");
                await x.Target(x.D.FaceUpMonsters.Where(m => x.Atk(m) <= 700 * n), "Destroy which monster?");
            };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Mythical Beast Cerberus");
            SpellCountersMax(s, 1, 99);
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters("spell"), 0); };
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self || e.Other == x.Self)) x.Self.Vars["fought"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && x.Self.Var("fought") == x.D.Turn && Up(x)) AddCounter(x, x.Self, -x.Self.Counters("spell"), "spell");
            };
        }
        {
            var s = S("Dark Red Enchanter");
            SpellCountersMax(s, 1, 99);
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, 2, "spell"); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.Self.Counters("spell"), 0); };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Self.Counters("spell") >= 2 && x.Their.Hand.Count > 0;
            s.Cost = async x => AddCounter(x, x.Self, -2, "spell");
            s.Run = async x => { if (x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
        }
        {
            var s = S("Magical Exemplar");
            SpellCountersMax(s, 2, 99);
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Self.Counters("spell") > 0 && x.My.Hand.Concat(x.My.Grave).Any(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level <= x.Self.Counters("spell"));
            s.Cost = async x =>
            {
                var lvs = x.My.Hand.Concat(x.My.Grave).Where(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level <= x.Self.Counters("spell")).Select(c => c.Data.Level).Distinct().OrderBy(l => l).ToList();
                x.N = lvs[await x.D.ChooseText(x.Me, "Remove how many Spell Counters?", lvs.Select(l => l.ToString()).ToList(), x.Self)];
                AddCounter(x, x.Self, -x.N, "spell");
            };
            s.Run = async x => await SummonPick(x, x.My.Hand.Concat(x.My.Grave).Where(c => c.Data.IsMonster && c.Data.Race == "Spellcaster" && c.Data.Level == x.N), $"Special Summon a Level {x.N} Spellcaster");
        }
        {
            var s = GeminiCard("Dark Valkyria");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.Self.Counters("spell"), 0); };
            s.AddFx(f =>
            {
                f.Label = "Place a Spell Counter";
                f.Can = x => GeminiOn(x) && x.Self.Var("valk") == 0;
                f.Run = async x => { x.Self.Vars["valk"] = 1; AddCounter(x, x.Self, 1, "spell"); };
            });
            s.AddFx(f =>
            {
                f.Label = "Remove a Spell Counter: destroy";
                f.Can = x => GeminiOn(x) && x.Self.Counters("spell") > 0 && x.Targetable(x.AllMonsters()).Any();
                f.Cost = async x => { AddCounter(x, x.Self, -1, "spell"); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
                f.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
            });
        }

        // ---------------------------------------------------------------- 18 other counters
        foreach (var (name, n, coin) in new[] { ("B.E.S. Big Core", 3, false), ("B.E.S. Covered Core", 2, true) })
        {
            var s = S(name);
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, n);
                if (e.Kind != EvKind.AfterDamage || (e.Card != x.Self && e.Other != x.Self) || !Up(x)) return;
                if (x.Self.Counters() == 0) { await x.D.Destroy(x.Self, x.Self); return; }
                if (!coin || !await x.D.CallCoin(x.Me, x.Self)) AddCounter(x, x.Self, -1);
            };
        }
        {
            var s = S("Miracle Jurassic Egg");
            s.Forbid = (x, q, c) => q == Q.Banish && c == x.Self && Up(x);
            s.On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.Card is { } d && d.Owner == x.Me && d.Data.IsMonster && d.Data.Race == "Dinosaur" && Up(x)) AddCounter(x, x.Self, 2); };
            s.Can = x => Up(x) && x.My.Deck.Any(c => c.Data.IsMonster && c.Data.Race == "Dinosaur" && c.Data.Level <= x.Self.Counters());
            s.Cost = async x => { x.N = x.Self.Counters(); await x.D.Tribute(x.Self, x.Self); };
            s.Run = async x => { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Dinosaur" && c.Data.Level <= x.N), "Special Summon which Dinosaur?"); x.D.Shuffle(x.Me); };
        }
        Spell("Ambush Fangs", async x =>
        {
            x.D.AttackNegated = true; x.D.TurnFlags.Add("endbattle");
            if (x.Ev?.Card is { Loc: Loc.Monster } a) AddCounter(x, a, 1, "venom");
        }, x => x.Ev is { Kind: EvKind.AttackDeclared, Other: { } t } e && e.Player == x.Opp && t.Controller == x.Me && t.FaceUp && t.In("Venom"));
        Spell("Fog Control", async x => { if (await x.Pick(x.D.FaceUpMonsters, "Place 3 Fog Counters on which monster?") is { } t) AddCounter(x, t, 3, "fog"); },
            x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m).Contains("Cloudian")),
            async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Cloudian")), "Tribute which Cloudian?") is { } c) await x.D.Tribute(c, x.Self); });
        {
            var s = NewCloudian("Cloudian - Altus");
            s.Can = x => Up(x) && x.D.FieldCards.Sum(c => c.Counters("fog")) >= 3 && x.Their.Hand.Count > 0;
            s.Cost = async x => { for (int i = 0; i < 3; i++) if (await x.Pick(x.D.FieldCards.Where(c => c.Counters("fog") > 0), "Remove a Fog Counter from which card?") is { } c) AddCounter(x, c, -1, "fog"); };
            s.Run = async x => { if (x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
        }
        {
            var s = NewCloudian("Cloudian - Acid Cloud");
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 2 && x.AllSpells().Any();
            s.Cost = async x => AddCounter(x, x.Self, -2, "fog");
            s.Run = async x => { if (await x.Pick(x.AllSpells(), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = NewCloudian("Cloudian - Cirrostratus");
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 2 && x.AllMonsters().Any();
            s.Cost = async x => AddCounter(x, x.Self, -2, "fog");
            s.Run = async x => { if (await x.Pick(x.AllMonsters(), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = NewCloudian("Cloudian - Turbulence");
            IEnumerable<Card> Balls(Ctx x) => x.My.Deck.Concat(x.My.Grave).Concat(x.Their.Grave).Where(c => c.Name == "Cloudian - Smoke Ball" && x.D.CanSpecialSummon(c, x.Me, by: x.Self));
            s.Can = x => Up(x) && x.Self.Counters("fog") >= 1 && x.D.FreeMonsterZones(x.Me) > 0 && Balls(x).Any();
            s.Cost = async x => AddCounter(x, x.Self, -1, "fog");
            s.Run = async x => { await SummonPick(x, Balls(x), "Special Summon which Cloudian - Smoke Ball?"); x.D.Shuffle(x.Me); };
        }
        S("Cloudian Squall").On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp) foreach (var m in x.D.FaceUpMonsters) AddCounter(x, m, 1, "fog"); };
        {
            var s = S("Des Mosquito");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && (SummonKind)e.Arg != SummonKind.Flip) AddCounter(x, x.Self, 2); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.Self.Counters(), 0); };
            s.DestroyInstead = async (x, battle) => { if (!battle || x.Self.Counters() == 0) return false; AddCounter(x, x.Self, -1); return true; };
        }
        {
            var s = S("Metal Shooter");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) AddCounter(x, x.Self, 2); };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(800 * x.Self.Counters(), 0); };
            s.DestroyInstead = async (x, battle) => { if (battle || x.Self.Counters() == 0) return false; AddCounter(x, x.Self, -1); return true; };
        }
        {
            var s = S("Cloudian - Storm Dragon");
            Cloudian(s);
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Any(c => c.Data.IsMonster && NameOf(c).Contains("Cloudian"));
            s.Proc = async x =>
            {
                if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && NameOf(c).Contains("Cloudian")), "Banish which Cloudian from your GY?") is not { } c) return;
                await x.D.Banish(c, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, false, by: x.Self);
            };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.AllMonsters().Any();
            s.Run = async x => { if (await x.Pick(x.AllMonsters(), "Place a Fog Counter on which monster?") is { } t) AddCounter(x, t, 1, "fog"); };
        }
        Spell("Raging Cloudian", async x =>
        {
            if (x.Ev?.Card is not { Loc: Loc.Grave } c || !await x.D.SpecialSummon(c, x.Me, false, by: x.Self)) return;
            AddCounter(x, c, 1, "fog");
            int u = c.Uid;
            x.D.Linger(int.MaxValue, (q, cc, p) => q == Q.ChangePos && cc?.Uid == u && cc.Loc == Loc.Monster && x.D.Destroyer != null);
        }, x => x.Ev is { Kind: EvKind.Destroyed, Card: { } m } e && m.Owner == x.Me && NameOf(m).Contains("Cloudian") && e.Other == m && m.Loc == Loc.Grave && x.D.FreeMonsterZones(x.Me) > 0);

        // ---------------------------------------------------------------- 19 Gemini
        {
            var s = S("Toon Gemini Elf");
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true); };
            s.Note = "Its Toon rules (Toon World, attacking the turn it is Summoned) are the engine's Toon rules.";
        }
        {
            var s = S("Gemini Summoner");
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.EndPhase || e.Player != x.Opp || !Up(x) || !Hopt(x) || x.My.Lp <= 500) return;
                var hand = x.My.Hand.Where(c => Get(c.Data)?.Gemini == true && c.Data.Level <= 4).ToList();
                var field = x.MyMonsters().Where(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0).ToList();
                if (hand.Count + field.Count == 0 || !await x.Ask("Gemini Summoner: pay 500 LP to Normal Summon a Gemini monster?")) return;
                UseHopt(x);
                x.D.Pay(x.Me, 500, x.Self);
                var c = await x.Pick(hand.Concat(field), "Normal Summon which Gemini monster?");
                if (c == null) return;
                if (c.Loc == Loc.Monster) { c.Vars["gemini"] = 1; x.D.Flags[$"geminion{c.Uid}"] = 1; x.D.Seq++; }
                else if (x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), kind: SummonKind.Normal, by: x.Self, ignore: true);
            };
            s.DestroyInstead = async (x, battle) => { if (!battle || x.Self.Var("gsave") == x.D.Turn) return false; x.Self.Vars["gsave"] = x.D.Turn; return true; };
            s.Note = "Its Normal Summon from the hand during the opponent's End Phase is played as a Summon to the field (no Tributes).";
        }
        {
            var s = GeminiCard("Blazewing Butterfly");
            s.Can = x => GeminiOn(x) && x.Targetable(x.My.Grave.Where(c => Get(c.Data)?.Gemini == true && c.Name != "Blazewing Butterfly")).Any();
            s.Cost = async x => { await x.D.Tribute(x.Self, x.Self); await x.Target(x.My.Grave.Where(c => Get(c.Data)?.Gemini == true && c.Name != "Blazewing Butterfly"), "Special Summon which Gemini?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t && await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self)) { t.Vars["gemini"] = 1; x.D.Flags[$"geminion{t.Uid}"] = 1; } };
        }
        {
            var s = S("Superalloy Beast Raptinus");
            s.Materials = new() { Cond("Gemini Monster", c => Get(c.Data)?.Gemini == true), Cond("Gemini Monster", c => Get(c.Data)?.Gemini == true) };
            s.On = async (x, e) => { if (Up(x)) foreach (var m in x.AllMonsters().Where(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0)) { m.Vars["gemini"] = 1; m.Vars["raptinus"] = 1; } };
            s.Note = "While it is face-up, every Gemini on the field gets its effect (they keep it after Raptinus leaves until they leave the field).";
        }
        GeminiCard("Gemini Lancer").Allow = (x, q, c) => q == Q.Piercing && c == x.Self;
    }
}
