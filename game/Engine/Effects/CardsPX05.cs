namespace PoC.Engine;

// 3.0 expansion, test groups 10, 11, 13, 14: Equip Spells, Field Spells, destroy Spell/Trap, position change.
public static partial class Scripts
{
    /// An Equip Spell that Special Summons a monster and equips it; when the Spell leaves the field the monster is destroyed
    /// (Autonomous Action Unit, Symbols of Duty, D.D.R., Symbol of Heritage).
    internal static Script ReviveEquip(string name, Func<Ctx, IEnumerable<Card>> from, string text, Func<Ctx, bool>? can = null, Func<Ctx, Flow>? cost = null, bool attackOnly = false, bool onDestroyOnly = false, Loc at = Loc.Grave)
    {
        var s = Spell(name, async x =>
        {
            var t = x.T0 ?? await x.Pick(from(x), text);
            if (t == null || t.Loc != at || !await x.D.SpecialSummon(t, x.Me, attackOnly ? false : await x.D.ChoosePosition(x.Me, t), by: x.Self)) return;
            x.Self.Vars["stay"] = 1;
            Tie(x, t);
            await x.D.Equip(x.Self, t);
        }, x => from(x).Any() && (can?.Invoke(x) ?? x.D.FreeMonsterZones(x.Me) > 0), cost);
        s.On = async (x, e) =>
        {
            bool gone = onDestroyOnly ? e.Is(EvKind.Destroyed, x.Self) : e.Is(EvKind.LeftField, x.Self);
            if (gone && TiedMonster(x) is { Loc: Loc.Monster } m) { x.D.Flags.Remove($"tie{x.Self.Uid}"); if (x.WasVar("negated") == 0) await x.D.Destroy(m, x.Self); }
        };
        return s;
    }

    static Script EquipStat(string name, int atk, Func<Ctx, Card, bool>? ok = null)
    {
        var s = S(name);
        s.EquipOk = ok ?? ((x, m) => true);
        s.EquipOnly = ok != null;
        if (atk != 0) s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(atk, 0); };
        return s;
    }

    /// The Union Monster `m` is equipped with (not any monster card used as an Equip).
    static Card? UnionOn(Ctx x, Card m) => x.D.EquipsOf(m).FirstOrDefault(c => c.IsUnion());

    static void CardsPX05(CardDb db)
    {
        // ---------------------------------------------------------------- 10 Equip Spells
        {
            var s = EquipStat("Heart of Clear Water", 0);
            s.Forbid = (x, q, c) => c != null && c == x.Self.EquippedTo && (q == Q.DestroyByBattle
                || q == Q.DestroyByEffect && x.D.DestroyerTargets(c));
            s.On = async (x, e) => { if (x.Self.EquippedTo is { } m && x.Self.OnField && x.Atk(m) >= 1300) await x.D.Destroy(x.Self, x.Self); };
        }
        {
            var s = EquipStat("Fusion Sword Murasame Blade", 800, (x, m) => x.IsRace(m, "Warrior"));
            s.Forbid = (x, q, c) => q == Q.DestroyByEffect && c == x.Self && x.Self.EquippedTo != null;
        }
        {
            var s = EquipStat("Smoke Grenade of the Thief", 0);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Equipped, x.Self)) x.Self.Vars["eq"] = 1;
                if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.From == Loc.Spell && x.WasVar("eq") == 1 && x.Their.Hand.Count > 0)
                {
                    x.D.Reveal(x.Me, x.Their.Hand);
                    if (await x.Pick(x.Their.Hand, "Discard which card from your opponent's hand?") is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
                }
            };
        }
        {
            var s = EquipStat("Buster Rancher", 0, (x, m) => x.Atk(m) <= 1000);
            s.CalcAtk = (x, c, vs, atk) => c == x.Self.EquippedTo && vs != null && (vs.Defense ? x.Def(vs) >= 2500 : x.Atk(vs) >= 2500) ? atk + 2500 : atk;
        }
        ReviveEquip("Autonomous Action Unit", x => x.Targetable(x.Their.Grave.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), "Special Summon which monster from your opponent's GY?",
            can: x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Lp > 1500, cost: async x => { x.D.Pay(x.Me, 1500, x.Self); await x.Target(x.Their.Grave.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Target which monster in your opponent's GY?"); }, attackOnly: true);
        EquipStat("Metalsilver Armor", 0).Forbid = (x, q, c) => q == Q.Target && c != null && x.Self.EquippedTo is { } m && m.Controller == x.Me && c != m
            && c.Loc == Loc.Monster && x.D.Targeter?.Controller == x.Opp;
        EquipStat("Demotion", 0).LevelMod = (x, c) => c == x.Self.EquippedTo ? -2 : 0;
        Spell("Combination Attack", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } m) return;
            var u = UnionOn(x, m);
            if (u == null || x.D.FreeMonsterZones(x.Me) == 0) return;
            u.EquippedTo = null;
            if (await x.D.SpecialSummon(u, x.Me, await x.D.ChoosePosition(x.Me, u), by: x.Self) && m.Attacks > 0) m.Attacks--;
        }, x => x.D.Phase == Phase.Battle && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.MyMonsters().Where(m => m.Attacks > 0 && UnionOn(x, m) is { } u && x.MaySummon(u))).Any(),
        async x => await x.Target(x.MyMonsters().Where(m => m.Attacks > 0 && UnionOn(x, m) is { } u && x.MaySummon(u)), "Which monster's Union comes off?"));
        {
            var s = EquipStat("Twin Swords of Flashing Light - Tryce", -500);
            s.Can = x => x.My.Hand.Any(c => c != x.Self && x.MaySend(c)) && x.D.EquipTargets(x.Self).Any();
            s.Cost = async x =>
            {
                foreach (var h in await x.PickN(x.My.Hand.Where(c => c != x.Self && x.MaySend(c)), 1, 1, "Send 1 card from your hand to the GY")) await x.D.ToGrave(h, x.Self);
                if (await x.Pick(x.D.EquipTargets(x.Self), "Equip to which monster?") is { } t) x.T.Add(t);
            };
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self.EquippedTo;
        }
        {
            var s = EquipStat("Cestus of Dagla", 500, (x, m) => x.IsRace(m, "Fairy"));
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDamage && e.Card == x.Self.EquippedTo && e.Player == x.Opp && e.Amount > 0) await x.D.Gain(x.Me, e.Amount, x.Self); };
        }
        EquipStat("Shooting Star Bow - Ceal", -1000).Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self.EquippedTo;
        {
            var s = EquipStat("Falling Down", 0, (x, m) => m.Controller == x.Opp && x.D.MayChangeControl(m) && x.D.FreeMonsterZones(x.Me) > 0);
            s.EquipOnly = false;   // it changes sides
            s.Run = async x =>
            {
                if (x.T0 is not { } t || !t.Valid() || t.Controller != x.Opp) return;
                await x.D.Equip(x.Self, t);
                if (x.Self.EquippedTo != t) return;   // no Archfiend: it was destroyed at once
                Tie(x, t);
                await x.D.Borrow(t, x.Me, x.Self);
            };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self) && TiedMonster(x) is { } m) { x.D.Flags.Remove($"tie{x.Self.Uid}"); if (m.Valid()) await x.D.GiveBack(m, x.Self); return; }
                if (!x.Self.OnField || x.Self.EquippedTo == null) return;
                if (!x.D.FieldCards.Any(c => c.Controller == x.Me && c.FaceUp && c.In("Archfiend"))) { await x.D.Destroy(x.Self, x.Self); return; }
                if (e.Kind == EvKind.Standby && e.Player == x.Opp) await x.D.Damage(x.Me, 800, x.Self);
            };
        }
        {
            var s = EquipStat("Sword of the Soul-Eater", 0, (x, m) => m.Controller == x.Me && m.IsNormal() && x.D.Level(m) <= 3);
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(1000 * x.Self.Var("soul"), 0); };
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Equipped, x.Self) || e.Other is not { } m || x.Self.Var("fed") == 1) return;
                x.Self.Vars["fed"] = 1;   // "when you activate this card": not when it is moved
                var l = x.MyTributes().Where(c => c != m && c.FaceUp && c.IsNormal() && !c.IsToken).ToList();
                foreach (var c in l) await x.D.Tribute(c, x.Self);
                x.Self.Vars["soul"] = l.Count;
            };
        }
        {
            var s = EquipStat("Ballista of Rampart Smashing", 0);
            s.On = async (x, e) => { if (e.Kind == EvKind.DamageStart) x.Self.Vars["ballista"] = e.Card == x.Self.EquippedTo && e.Other is { FaceUp: false } t ? t.Uid + 1 : 0; };
            s.CalcAtk = (x, c, vs, atk) => c == x.Self.EquippedTo && x.D.Attacker == c && vs != null && x.Self.Var("ballista") == vs.Uid + 1 && vs.Defense ? atk + 1500 : atk;
        }
        {
            var s = EquipStat("Nitro Unit", 0, (x, m) => m.Controller == x.Opp);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Equipped, x.Self)) Tie(x, e.Other!);
                if (e.Kind == EvKind.DamageCalc && x.Self.EquippedTo is { } m) x.Self.Vars["nitro"] = x.Atk(m);
                if (e.Kind == EvKind.Destroyed && e.Battle && e.Card == TiedMonster(x) && e.Card!.Loc == Loc.Grave) { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.Damage(x.Opp, x.WasVar("nitro"), x.Self); }
            };
        }
        EquipStat("Legendary Black Belt", 0, (x, m) => NameOf(m) is "Chu-Ske the Mouse Fighter" or "Monk Fighter" or "Master Monk").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self.EquippedTo && e.Other is { } v && x.BeatTheirs(e) && v.Loc == Loc.Grave) await x.D.Damage(x.Opp, v.Data.Def, x.Self);
        };
        {
            static IEnumerable<Card> Trio(Ctx x) => x.My.Grave.Where(c => c.Data.IsMonster).GroupBy(c => c.Name).Where(g => g.Count() >= 3).SelectMany(g => g).Where(c => x.D.CanSpecialSummon(c, x.Me, by: x.Self));
            ReviveEquip("Symbol of Heritage", Trio, "", cost: async x => await x.Target(Trio(x), "Special Summon which monster (3 of its name are in your GY)?"), onDestroyOnly: true);
        }
        {
            var s = EquipStat("Trial of the Princesses", 800, (x, m) => NameOf(m) is "White Magician Pikeru" or "Ebon Magician Curran");
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self.EquippedTo && e.Other is { } v && v.Data.Level >= 5) x.Self.Vars["trial"] = x.D.Turn; };
            static string Princess(Card m) => NameOf(m) == "White Magician Pikeru" ? "Princess Pikeru" : "Princess Curran";
            s.IgnCan = x => x.Self.Var("trial") == x.D.Turn && x.Self.EquippedTo is { } m && m.Controller == x.Me && x.MayTribute(m) && x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == Princess(m))).Any();
            s.IgnRun = async x =>
            {
                if (x.Self.EquippedTo is not { } m) return;
                string p = Princess(m);
                await x.D.Tribute(m); await x.D.ToGrave(x.Self, x.Self);
                if (await x.Pick(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == p), $"Special Summon {p}") is { } c)
                { bool deck = c.Loc == Loc.Deck; await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); if (deck) x.D.Shuffle(x.Me); }
            };
        }
        EquipStat("Cyclone Blade", 0, (x, m) => NameOf(m).Contains("Destiny HERO")).On = async (x, e) =>
        {
            if (e.Kind == EvKind.AfterDamage && e.Card == x.Self.EquippedTo && x.Targetable(x.AllSpells()).Any())
                if (await x.Pick(x.Targetable(x.AllSpells()), "Cyclone Blade: destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
        };
        {
            var s = EquipStat("Sword of Dark Rites", 400, (x, m) => x.IsAttr(m, "DARK"));
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Equipped, x.Self)) Tie(x, e.Other!);
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && TiedMonster(x) is { } m && x.D.Flags.GetValueOrDefault($"tributed{m.Uid}") == x.D.Turn && m.Loc == Loc.Grave)
                { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.ToHand(x.Self, x.Self); }
            };
        }
        EquipStat("Broken Bamboo Sword", 0);
        {
            var s = EquipStat("Amulet of Ambition", 0, (x, m) => m.IsNormal());
            s.CalcAtk = (x, c, vs, atk) => c == x.Self.EquippedTo && vs != null && x.D.Level(vs) > x.D.Level(c) ? atk + 500 * (x.D.Level(vs) - x.D.Level(c)) : atk;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && await x.Ask("Amulet of Ambition: place it on top of your Deck?"))
                { await x.D.ToDeck(x.Self, top: true); }
            };
        }
        EquipStat("Phalanx Pike", 0).Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(900 * x.D.Players.Sum(p => p.Grave.Count(g => g.Name == c.Name)), 0); };
        Spell("Flint Missile", async x =>
        {
            if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self);
            if (await x.Ask("Flint Missile: return it to your Deck instead of the GY?")) { await x.D.ToDeck(x.Self, top: true); x.D.Shuffle(x.Me); }
        }, x => x.Targetable(x.AllMonsters().Where(m => x.D.FieldCards.Any(c => c.EquippedTo == m && c.Name == "Flint"))).Any(),
        async x => await x.Target(x.AllMonsters().Where(m => x.D.FieldCards.Any(c => c.EquippedTo == m && c.Name == "Flint")), "Destroy which monster equipped with Flint?"));
        static bool Sendable(Card m) => m.FaceUp && m.IsNormal() && !m.IsToken;
        ReviveEquip("Symbols of Duty", x => x.Targetable(x.Summonable(x.D.Players.SelectMany(p => p.Grave).Concat(x.MyMonsters().Where(m => Sendable(m) && !x.D.Necrovalley() && !x.D.Allowed(Q.Banish, m) && !x.D.Allowed(Q.BanishAny, m))).Where(c => c.Data.IsMonster))),   // the one it sends can come back itself
            "Special Summon which monster?",
            can: x => x.MyMonsters().Any(m => Sendable(m) && x.MaySend(m)),
            cost: async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => Sendable(m) && x.MaySend(m)), "Send which Normal Monster to the GY?") is { } n) await x.D.ToGrave(n, x.Self);
                await x.Target(x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Target which monster in a GY?");
            });
        {
            static IEnumerable<Card> Bamboo(Ctx x) => x.Targetable(x.D.FaceUpMonsters.Where(m => x.D.EquipsOf(m).Any(c => c.Name.Contains("Bamboo Sword"))));
            var s = Spell("Soul Devouring Bamboo Sword", async x => { if (x.T0 is { } m && m.Valid() && x.D.EquipsOf(m).Any(c => c.Name.Contains("Bamboo Sword"))) Tie(x, m); await Flow.Done; },
                x => Bamboo(x).Any(), async x => await x.Target(Bamboo(x), "Select which monster equipped with a Bamboo Sword?"));
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || !x.Self.FaceUp) return;
                if (e.Kind == EvKind.BattleDamage && e.Card == TiedMonster(x) && e.Player == 1 - e.Card!.Controller && x.D.FieldCards.Any(c => c.EquippedTo == e.Card && c.Name.Contains("Bamboo Sword")))
                    x.D.SkipDraw(e.Player);
                if (e.Kind == EvKind.Standby && e.Player == x.Me) { x.Self.Vars["sb"] = x.Self.Var("sb") + 1; if (x.Self.Var("sb") >= 2) await x.D.Destroy(x.Self, x.Self); }
            };
        }
        ReviveEquip("D.D.R. - Different Dimension Reincarnation", x => x.Targetable(x.My.Banished.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self))), "Special Summon which banished monster?",
            can: x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(c => c != x.Self),
            cost: async x =>
            {
                await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self);
                await x.Target(x.My.Banished.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), "Target which banished monster?");
            }, attackOnly: true, at: Loc.Banished);
        {
            var s = EquipStat("Ribbon of Rebirth", 0);
            s.On = async (x, e) =>
            {
                UntieAlone(x, e);
                if (e.Is(EvKind.Equipped, x.Self)) Tie(x, e.Other!);
                if (e.Kind == EvKind.Destroyed && e.Battle && e.Card == TiedMonster(x) && e.Card!.Loc == Loc.Grave) x.Self.Vars["ribbon"] = x.D.Turn;
                if (e.Kind == EvKind.EndPhase && x.Self.Var("ribbon") == x.D.Turn && TiedMonster(x) is { Loc: Loc.Grave } m && x.D.FreeMonsterZones(x.Me) > 0)
                { x.Self.Vars["ribbon"] = 0; x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self); }
            };
        }
        {
            var s = EquipStat("Synchro Boost", 500);
            s.LevelMod = (x, c) => c == x.Self.EquippedTo ? 1 : 0;
        }

        // ---------------------------------------------------------------- 11 Field Spells
        {
            var s = Spell("Field Barrier", async x => { }, x => !x.My.Spells.Any(c => c != null && c != x.Self && c.FaceUp && c.Name == "Field Barrier"));
            s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && c != null && c.Data.IsSpell && c.Data.Is("Field") && (q == Q.DestroyByEffect && c.Loc == Loc.Field || q == Q.Activate && !(c.Loc == Loc.Field && c.FaceUp));
        }

        // ---------------------------------------------------------------- 13 destroy Spell/Trap
        Spell("Timidity", async x => { int until = x.D.Turn + 1; x.D.Linger(until, (q, c, p) => q == Q.DestroyByEffect && c != null && c.Loc is Loc.Spell or Loc.Field && !c.FaceUp); });
        Spell("Dark Magic Attack", async x => await x.D.Destroy(x.Spells(x.Opp).ToList(), x.Self), x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Dark Magician") && x.Spells(x.Opp).Any());
        Spell("Order to Smash", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } t || !x.MayTribute(t)) return;
            await x.D.Tribute(t, x.Self);
            await x.D.Destroy(await x.PickN(x.Spells(x.Opp), 0, 2, "Destroy up to 2 Spells/Traps"), x.Self);
        }, x => x.Targetable(x.MyTributes().Where(m => m.FaceUp && m.IsNormal() && !m.IsToken && x.D.Level(m) <= 2)).Any(),
        async x => await x.Target(x.MyTributes().Where(m => m.FaceUp && m.IsNormal() && !m.IsToken && x.D.Level(m) <= 2), "Tribute which Normal Monster?"));
        // a Trap Monster that "is also still a Trap Card" counts
        static IEnumerable<Card> UpTraps(Ctx x) => x.D.FieldCards.Where(c => c.FaceUp && c.Data.IsTrap && c.Data.Is("Continuous") && (c.Loc != Loc.Monster || c.Data.Desc.Contains("still a Trap", StringComparison.OrdinalIgnoreCase)));
        Spell("Malice Dispersion", async x => await x.D.Destroy(UpTraps(x).ToList(), x.Self),
            x => UpTraps(x).Any() && x.My.Hand.Any(c => c != x.Self), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Spell Purification", async x => await x.D.Destroy(x.AllSpells().Where(c => c.IsContinuousSpell()).ToList(), x.Self),
            x => x.AllSpells().Any(c => c.IsContinuousSpell()) && x.My.Hand.Any(c => c != x.Self), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Orbital Bombardment", async x => { if (await x.Pick(x.AllSpells().Where(c => c != x.Self), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); },
            x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m).Contains("Alien") && x.MaySend(m)) && x.AllSpells().Any(c => c != x.Self),
            async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Alien") && x.MaySend(m)), "Send which Alien to the GY?") is { } a) await x.D.ToGrave(a, x.Self); });
        Spell("Mystical Wind Typhoon", async x => { if (await x.Pick(x.AllSpells().Where(c => c != x.Self), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); },
            x => x.D.Chain.Count >= 2 && !HasSameNameInChain(x) && x.AllSpells().Any(c => c != x.Self));
        Spell("Straight Flush", async x => await x.D.Destroy(x.Their.Spells.Where(c => c != null).Cast<Card>().ToList(), x.Self), x => x.Their.Spells.All(c => c != null));
        Spell("Tornado", async x => { if (await x.Pick(x.Their.Spells.Where(c => c != null).Cast<Card>(), "Destroy which card?") is { } t) await x.D.Destroy(t, x.Self); }, x => x.Their.Spells.Count(c => c != null) >= 3);
        {
            var s = S("Sanguine Swamp");
            s.Forbid = (x, q, c) => q == Q.Activate && x.Self.OnField && x.Self.FaceUp && c != null && c.Loc is Loc.Spell or Loc.Field && !c.FaceUp && !x.D.Chain.Any(l => l.Card == x.Self);   // not before it resolves
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || !x.Self.FaceUp) return;
                if (x.My.Spells.Any(c => c != null && c != x.Self) || x.My.FieldZone != null) { await x.D.Destroy(x.Self, x.Self); return; }
                if (e.Kind == EvKind.Standby && e.Player == x.Me) { x.Self.Vars["sw"] = x.Self.Var("sw") + 1; if (x.Self.Var("sw") >= 2) await x.D.Destroy(x.Self, x.Self); }
            };
        }

        // ---------------------------------------------------------------- 14 position change
        Spell("Ready for Intercepting", async x => { if (x.T0 is { } t && t.Valid() && t.FaceUp) await x.D.SetFaceDown(t, x.Self); },
            x => x.D.MaySet(x.Me) && x.Targetable(x.D.FaceUpMonsters.Where(m => !m.IsToken && (x.IsRace(m, "Warrior") || x.IsRace(m, "Spellcaster")))).Any(),
            async x => await x.Target(x.D.FaceUpMonsters.Where(m => !m.IsToken && (x.IsRace(m, "Warrior") || x.IsRace(m, "Spellcaster"))), "Set which Warrior or Spellcaster face-down?"));
        Spell("The Spell Absorbing Life", async x =>
        {
            foreach (var m in x.AllMonsters().Where(m => !m.FaceUp).ToList()) await x.D.ChangePosition(m, true, true, flipEffect: false, by: x.Self);
            await x.D.Gain(x.Me, 400 * x.AllMonsters().Count(m => m.FaceUp && m.IsEffectMonster()), x.Self);
        });
        S("Senri Eye").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp && x.My.Lp > 100 && x.Their.Deck.Count > 0 && await x.Ask("Senri Eye: pay 100 LP to look at the top card of your opponent's Deck?"))
            { x.D.Pay(x.Me, 100, x.Self); x.D.Reveal(x.Me, x.Their.Deck[0]); }
        };
        Spell("Desert Sunlight", async x => { foreach (var m in x.MyMonsters().ToList()) if (!m.FaceUp || !m.Defense) await x.D.ChangePosition(m, true, true, by: x.Self); }, x => x.MyMonsters().Any(m => !m.FaceUp || !m.Defense));
        S("Labyrinth of Nightmare").On = async (x, e) =>
        {
            if (e.Kind == EvKind.EndPhase && x.Self.OnField && x.Self.FaceUp && Opt(x))
            { UseOpt(x); foreach (var m in x.D.P(e.Player).MonstersOnField.Where(m => m.FaceUp).ToList()) await x.D.ChangePosition(m, !m.Defense, by: x.Self); }
        };
        S("Level Limit - Area B").On = async (x, e) =>
        {
            if (!x.Self.OnField || !x.Self.FaceUp) return;
            foreach (var m in x.AllMonsters().Where(m => m.FaceUp && !m.Defense && x.D.Level(m) >= 4).ToList()) await x.D.ChangePosition(m, true, by: x.Self);
        };
        S("Level Limit - Area A").On = async (x, e) =>
        {
            if (!x.Self.OnField || !x.Self.FaceUp) return;
            foreach (var m in x.AllMonsters().Where(m => m.FaceUp && m.Defense && x.D.Level(m) <= 3).ToList()) await x.D.ChangePosition(m, false, by: x.Self);
        };
        {
            var s = S("Judgment of the Desert");
            s.On = async (x, e) => { if ((e.Kind == EvKind.Flipped || e.Kind == EvKind.PositionChanged && e.Arg == 2) && x.Self.OnField && x.Self.FaceUp && e.Card is { } m) m.Vars["desert"] = 1; };
            s.Forbid = (x, q, c) => q == Q.ChangePos && x.Self.OnField && x.Self.FaceUp && c != null && c.Var("desert") == 1;
        }
        {
            var s = S("Shifting Shadows");
            s.IgnCan = x => Opt(x) && x.My.Lp > 300 && x.MyMonsters().Count(m => !m.FaceUp) >= 2;
            s.IgnRun = async x =>
            {
                UseOpt(x); x.D.Pay(x.Me, 300, x.Self);
                var downs = x.MyMonsters().Where(m => !m.FaceUp).ToList();
                var zones = downs.Select(m => m.Zone).ToList();
                foreach (var m in downs) x.My.Monsters[m.Zone] = null;
                for (int i = zones.Count - 1; i > 0; i--) { int j = x.D.Rng.Int(i + 1); (zones[i], zones[j]) = (zones[j], zones[i]); }
                for (int i = 0; i < downs.Count; i++) { downs[i].Zone = zones[i]; x.My.Monsters[zones[i]] = downs[i]; }
                x.D.Seq++;
            };
            s.Note = "The face-down monsters are shuffled among their zones (you don't pick the new order).";
        }
        S("Canyon").BattleDamage = (x, src, to, dmg) => x.D.Attacker is { } a && to == a.Controller && x.D.AttackTarget is { Defense: true } t && x.IsRace(t, "Rock") ? dmg * 2 : dmg;
        Spell("Strike Slash", async x =>
        {
            if (x.Ev?.Card is not { } a || !a.Valid() || x.Spares(a)) return;
            x.Boost(a, 700);
            int turn = x.D.Turn;
            x.D.LingerAllow(turn, (q, c, p) => q == Q.Piercing && c == a);
        }, x => x.Ev is { Kind: EvKind.AttackDeclared, Card: { } a } && a.Controller == x.Me);
    }
}
