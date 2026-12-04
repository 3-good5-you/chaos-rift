namespace PoC.Engine;

// 3.0 expansion, test groups 20-23: Fusion Monsters, Union, Toon, Ritual.
public static partial class Scripts
{
    static void RitualMonster(string name, string spell) => S(name).SummonOk = (x, by, k) => k == SummonKind.Ritual && by?.Name == spell;

    static void CardsPX08(CardDb db)
    {
        // ---------------------------------------------------------------- 20 Fusion Monsters
        {
            var s = S("Ryu Senshi");
            s.AddFx(f =>
            {
                f.Label = "Pay 1000: negate a Normal Trap"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.My.Lp > 1000 && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Data.IsTrap && l.Card.Data.Is("Normal");
                f.Cost = async x => x.D.Pay(x.Me, 1000, x.Self);
                f.Run = async x => { if (Up(x)) await x.D.Negate(x.Ev!.Link!, destroy: false); };
            });
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { } l && l.Card.Data.IsSpell && l.X.T.Contains(x.Self) && Up(x)) await x.D.Negate(l); };
        }
        {
            var s = S("Dark Balter the Terrible");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && l.Card.Data.IsSpell && l.Card.Data.Is("Normal") && Up(x) && x.My.Lp > 1000
                    && await x.Ask($"Dark Balter: pay 1000 LP to negate {l.Card.Name}?")) { x.D.Pay(x.Me, 1000, x.Self); await x.D.Negate(l, destroy: false); }
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { } v && v.Data.IsEffect) x.D.Flags[$"neg{v.Uid}"] = 1;
            };
        }
        {
            var s = S("Super Robolady");
            s.CalcAtk = (x, c, o, atk) => c == x.Self && o == null && x.D.Attacker == x.Self ? atk + 1000 : atk;
            s.Can = x => Up(x) && x.Self.SummonTurn != x.D.Turn && x.My.Extra.Any(c => c.Name == "Super Roboyarou");
            s.Run = async x =>
            {
                if (!Up(x)) return;
                await x.D.MoveTo(x.Self, Loc.Extra, by: x.Self);
                if (x.My.Extra.FirstOrDefault(c => c.Name == "Super Roboyarou") is { } r) await x.D.SpecialSummon(r, x.Me, await x.D.ChoosePosition(x.Me, r), by: x.Self, ignore: true);
            };
        }
        {
            var s = S("Fiend Skull Dragon");
            s.AlsoIn = new[] { "Archfiend" };
            s.Forbid = (x, q, c) => q == Q.Negate && Up(x) && c != null && c.Loc == Loc.Monster && c.FaceUp && IsFlipMonster(c);
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { } l && l.Card.Data.IsTrap && l.X.T.Contains(x.Self) && Up(x)) await x.D.Negate(l); };
        }
        {
            var s = DirectAttacker("Reaper on the Nightmare");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { } l && l.X.T.Contains(x.Self) && Up(x)) await x.D.Destroy(x.Self, x.Self);
                if (DirectHit(x, e) && x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true);
            };
        }
        foreach (var (name, a, b, spells) in new[] { ("YZ-Tank Dragon", "Y-Dragon Head", "Z-Metal Tank", false), ("XZ-Tank Cannon", "X-Head Cannon", "Z-Metal Tank", true) })
        {
            var s = S(name);
            BanishContact(s, a, b);
            IEnumerable<Card> T(Ctx x) => spells ? x.Spells(x.Opp).Where(c => !c.FaceUp && c.Loc == Loc.Spell) : x.OppMonsters().Where(m => !m.FaceUp);
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Targetable(T(x)).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(T(x), "Destroy which face-down card?"); };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        S("Sanwitch");   // a plain Fusion: its materials are read from its text
        S("Dark Blade the Dragon Knight").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && x.Their.Grave.Any(c => c.Data.IsMonster))
                foreach (var c in await x.PickN(x.Their.Grave.Where(c => c.Data.IsMonster), 0, 3, "Banish up to 3 monsters from your opponent's GY")) await x.D.Banish(c, x.Self);
        };
        {
            var s = S("Gatling Dragon");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.AllMonsters().Any();
            s.Run = async x =>
            {
                int h = x.D.TossCoins(x.Me, 3, x.Self);
                var l = x.AllMonsters().ToList();
                if (h > 0 && l.Count > 0) await x.D.Destroy(l.Count <= h ? l : await x.PickN(l, h, h, $"Destroy {h} monsters"), x.Self);
            };
        }
        {
            var s = S("Elemental HERO Terra Firma");
            s.MustFusion = true;
            s.Can = x => Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && NameOf(m).Contains("Elemental HERO"));
            s.Cost = async x => { if (await x.Pick(x.MyMonsters().Where(m => m != x.Self && m.FaceUp && NameOf(m).Contains("Elemental HERO")), "Tribute which Elemental HERO?") is { } t) { x.N = x.Atk(t); await x.D.Tribute(t, x.Self); } };
            s.Run = async x => { if (Up(x)) x.D.Boost(x.Self, x.N); };
        }
        {
            var s = S("Elemental HERO Inferno");
            s.MustFusion = true;
            s.CalcAtk = (x, c, vs, atk) => c == x.Self && vs != null && x.IsAttr(vs, "WATER") ? atk + 1000 : atk;
        }

        // ---------------------------------------------------------------- 21 Union
        {
            var s = S("Union Rider");
            static bool UnionCard(Card c) => c.Data.IsMonster && c.Data.Desc.Contains("Union");
            s.Can = x => Up(x) && !x.D.EquipsOf(x.Self).Any(e => e.Var("rider") == 1) && x.My.FreeSpellZones > 0 && x.OppMonsters().Any(m => m.FaceUp && UnionCard(m));
            s.Run = async x =>
            {
                if (await x.Pick(x.OppMonsters().Where(m => m.FaceUp && UnionCard(m)), "Take which Union Monster?") is not { } t || !Up(x) || !x.D.Place(t, x.Me, Loc.Spell)) return;
                t.FaceUp = true; t.Vars["rider"] = 1;
                await x.D.Equip(t, x.Self);
            };
            s.Note = "The Union it takes sits in your Spell & Trap Zone as its Equip Card and can't unequip itself.";
        }
        {
            var s = Union("Koitsu", (x, m) => NameOf(m) == "Aitsu");
            s.Stats = (x, c, st) => { if (x.Self.Var("union") == 1 && c == x.Self.EquippedTo) st.Add(3000, 0); };
            s.Allow = (x, q, c) => q == Q.Piercing && x.Self.Var("union") == 1 && c != null && c == x.Self.EquippedTo;
        }
        foreach (var (name, host, faceUp) in new[] { ("Burning Beast", "Freezing Beast", true), ("Freezing Beast", "Burning Beast", false) })
        {
            var s = Union(name, (x, m) => NameOf(m) == host);
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDamage && x.Self.Var("union") == 1 && e.Card == x.Self.EquippedTo && e.Player == x.Opp)
                    if (await x.Pick(x.AllSpells().Where(c => c.FaceUp == faceUp && c != x.Self), $"{name}: destroy which {(faceUp ? "face-up" : "face-down")} Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
            };
        }
        Union("Des Dendle", (x, m) => NameOf(m) == "Vampiric Orchis").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDestroyedMonster && x.Self.Var("union") == 1 && e.Card == x.Self.EquippedTo && e.Other?.Owner == x.Opp && x.D.FreeMonsterZones(x.Me) > 0)
                await x.D.SpecialSummon(x.D.MakeToken("Wicked Plant Token", x.Me, 800, 800, "EARTH", "Plant", 1), x.Me, false, by: x.Self);
        };
        {
            var s = Union("Zombie Tiger", (x, m) => NameOf(m) == "Decayed Commander");
            s.Stats = (x, c, st) => { if (x.Self.Var("union") == 1 && c == x.Self.EquippedTo) st.Add(500, 500); };
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && x.Self.Var("union") == 1 && e.Card == x.Self.EquippedTo && e.Other?.Owner == x.Opp && x.Their.Hand.Count > 0)
                    await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true);
            };
        }
        {
            var s = Flip("Brain Jacker", async x =>
            {
                if (x.My.FreeSpellZones == 0 || await x.Pick(x.OppMonsters(), "Brain Jacker: equip to which opponent's monster?") is not { } t) return;
                x.Self.ResetFieldState();
                if (!x.D.Place(x.Self, x.Me, Loc.Spell)) return;
                x.Self.FaceUp = true; x.Self.Vars["jack"] = 1;
                await x.D.Equip(x.Self, t);
                x.D.Flags[$"jack{x.Self.Uid}"] = t.Uid + 1;
                await x.D.TakeControl(t, x.Me);
            });
            var flip = s.On!;
            s.On = async (x, e) =>
            {
                await flip(x, e);
                if (e.Kind == EvKind.Standby && e.Player == x.Opp && x.Self.Loc == Loc.Spell && x.Self.Var("jack") == 1) await x.D.Gain(x.Opp, 500, x.Self);
                if (e.Is(EvKind.LeftField, x.Self) && x.D.Flags.GetValueOrDefault($"jack{x.Self.Uid}") is > 0 and var u)
                {
                    x.D.Flags.Remove($"jack{x.Self.Uid}");
                    var m = x.D.CardByUid(u - 1);
                    if (m.Valid() && m.Controller != m.Owner) await x.D.TakeControl(m, m.Owner);
                }
            };
        }
        {
            var s = Union("Protective Soul Ailin", (x, m) => NameOf(m) == "Indomitable Fighter Lei Lei");
            s.AddFx(f =>
            {
                f.Label = "Change the equipped monster's position"; f.InSpellZone = true;
                f.Can = x => x.Self.Var("union") == 1 && x.Self.EquippedTo is { FaceUp: true } && Hopt(x, "pos");
                f.Cost = async x => UseHopt(x, "pos");
                f.Run = async x => { if (x.Self.EquippedTo is { Loc: Loc.Monster } m) await x.D.ChangePosition(m, !m.Defense); };
            });
        }
        Union("Doitsu", (x, m) => NameOf(m) == "Soitsu").Stats = (x, c, st) => { if (x.Self.Var("union") == 1 && c == x.Self.EquippedTo) st.Add(2500, 0); };
        S("Adhesive Explosive").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AttackDeclared && e.Other == x.Self && !x.Self.FaceUp) x.Self.Vars["adh"] = x.D.Turn;
            if (e.Kind == EvKind.DamageCalc && e.Other == x.Self && x.Self.Var("adh") == x.D.Turn && e.Card is { Loc: Loc.Monster } a && x.My.FreeSpellZones > 0)
            {
                x.Self.ResetFieldState();
                if (!x.D.Place(x.Self, x.Me, Loc.Spell)) return;
                x.Self.FaceUp = true;
                await x.D.Equip(x.Self, a);
                x.D.Flags[$"adh{x.Self.Uid}"] = x.D.Turn;
            }
            if (e.Kind == EvKind.Standby && e.Player == x.Opp && x.Self.Loc == Loc.Spell && x.D.Flags.GetValueOrDefault($"adh{x.Self.Uid}") is > 0 and var t && t < x.D.Turn && x.Self.EquippedTo is { } m)
            { x.D.Flags.Remove($"adh{x.Self.Uid}"); await x.D.Destroy(m, x.Self); }
        };

        // ---------------------------------------------------------------- 22 Toon
        {
            var s = S("Toon Goblin Attack Force");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.AttackDeclared && e.Card == x.Self) x.Self.Vars["attacked"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && Up(x) && x.Self.Var("attacked") == x.D.Turn && !x.Self.Defense) { await x.D.ChangePosition(x.Self, true); x.Self.Vars["nochangepos"] = x.D.Turn + 2; }
            };
            ModernToon(s, false);
        }
        {
            var s = S("Toon Cannon Soldier");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any();
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me), "Tribute which monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 500, x.Self);
            ModernToon(s, false);
        }
        ModernToon(S("Toon Gemini Elf"), false);
        S("Toon Defense").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AttackDeclared && e.Player == x.Opp && x.Self.OnField && x.Self.FaceUp && e.Other is { } t && t.Controller == x.Me && t.FaceUp && IsToon(t) && x.D.Level(t) <= 4
                && await x.Ask("Toon Defense: make it a direct attack instead?")) x.D.AttackTarget = null;
        };

        // ---------------------------------------------------------------- 23 Ritual
        Spell("Contract with the Abyss", async x => await RitualSummon(x, m => m.Data.Attribute == "DARK", exact: true), x => RitualTargets(x, m => m.Data.Attribute == "DARK", true).Any());
        Spell("Incandescent Ordeal", async x => await RitualSummon(x, m => m.Name == "Legendary Flame Lord", exact: false), x => RitualTargets(x, m => m.Name == "Legendary Flame Lord", false).Any());
        RitualMonster("Legendary Flame Lord", "Incandescent Ordeal");
        {
            RitualMonster("Dark Master - Zorc", "Contract with the Dark Master");
            var s = S("Dark Master - Zorc");
            s.OncePerTurn = true;
            s.Can = x => Up(x);
            s.Run = async x =>
            {
                int r = x.D.Die(x.Me, x.Self);
                if (r <= 2) await x.D.Destroy(x.OppMonsters().ToList(), x.Self);
                else if (r <= 5) { if (await x.Pick(x.OppMonsters(), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); }
                else await x.D.Destroy(x.MyMonsters().ToList(), x.Self);
            };
        }
        Spell("Contract with the Dark Master", async x => await RitualSummon(x, m => m.Name == "Dark Master - Zorc", exact: false), x => RitualTargets(x, m => m.Name == "Dark Master - Zorc", false).Any());
        Spell("Earth Chant", async x => await RitualSummon(x, m => m.Data.Attribute == "EARTH", exact: true), x => RitualTargets(x, m => m.Data.Attribute == "EARTH", true).Any());
        {
            RitualMonster("Reshef the Dark Being", "Final Ritual of the Ancients");
            var s = S("Reshef the Dark Being");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsSpell) && x.OppMonsters().Any() && x.D.FreeMonsterZones(x.Me) > 0;
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsSpell), 1, 1, "Discard 1 Spell Card"), x.Self);
            s.Run = async x => { if (await x.Pick(x.OppMonsters(), "Take control of which monster?") is { } t) await BorrowUntilEnd(x, t); };
        }
        {
            RitualMonster("Elemental Mistress Doriado", "Doriado's Blessing");
            S("Elemental Mistress Doriado").Note = "Its extra Attributes (WIND, WATER, FIRE, EARTH) are not applied yet: it counts as LIGHT only.";
        }
        Spell("Doriado's Blessing", async x => await RitualSummon(x, m => m.Name == "Elemental Mistress Doriado", exact: false), x => RitualTargets(x, m => m.Name == "Elemental Mistress Doriado", false).Any());
        Spell("Final Ritual of the Ancients", async x => await RitualSummon(x, m => m.Name == "Reshef the Dark Being", exact: false), x => RitualTargets(x, m => m.Name == "Reshef the Dark Being", false).Any());
        Spell("Spiritual Earth Art - Kurogane", async x =>
        {
            await SummonPick(x, x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "EARTH" && c.Data.Level <= 4 && c.Uid != x.N), "Special Summon which EARTH monster?");
        }, x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "EARTH")),
        async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "EARTH")), "Tribute which EARTH monster?") is { } t) { x.N = t.Uid; await x.D.Tribute(t, x.Self); } });
        Spell("Spiritual Wind Art - Miyabi", async x => { if (x.T0 is { OnField: true } t) await x.D.ToDeck(t, top: false); },
            x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "WIND")) && x.Targetable(x.Their.FieldCards).Any(),
            async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "WIND")), "Tribute which WIND monster?") is { } t) await x.D.Tribute(t, x.Self); await x.Target(x.Their.FieldCards, "Put which card on the bottom of the Deck?"); });
        Spell("Spiritual Fire Art - Kurenai", async x => await x.D.Damage(x.Opp, x.N, x.Self),
            x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "FIRE")),
            async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "FIRE")), "Tribute which FIRE monster?") is { } t) { x.N = Math.Max(0, t.Data.Atk); await x.D.Tribute(t, x.Self); } });
        S("Samsara").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && x.Self.OnField && x.Self.FaceUp && e.Card is { } c && c.Data.IsMonster && x.D.Flags.GetValueOrDefault($"tributed{c.Uid}") == x.D.Turn
                && x.D.Chain.LastOrDefault()?.Card.Data is { IsSpell: true } sp && sp.Is("Ritual")) { await x.D.ToDeck(c, top: true); x.D.Shuffle(c.Owner); }
        };
        S("Ruin, Queen of Oblivion").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && x.D.Attacker == x.Self && e.Other?.Owner == x.Opp && Up(x) && x.Self.Var("ruin") != x.D.Turn && await x.Ask("Ruin: attack again?"))
            { x.Self.Vars["ruin"] = x.D.Turn; x.Self.Attacks--; }
        };
        Spell("Ritual Foregone", async x =>
        {
            x.D.Flags[$"foregone{x.Me}"] = x.D.Turn;
            if (await x.Pick(x.My.Hand.Where(c => c.Data.IsRitual), "Special Summon which Ritual Monster?") is not { } m || !await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self, ignore: true)) return;
            int turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q == Q.Attack && c == m);
            x.D.Later(turn, Phase.End, async () => { if (m.Loc == Loc.Monster) await x.D.Destroy(m, x.Self); });
        }, x => x.My.Lp > 1000 && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(c => c.Data.IsRitual) && x.D.Flags.GetValueOrDefault($"foregone{x.Me}") != x.D.Turn, async x => x.D.Pay(x.Me, 1000, x.Self));
        Spell("Advanced Ritual Art", async x =>
        {
            var normals = x.My.Deck.Where(c => c.Data.IsNormalMonster).ToList();
            var ok = x.My.Hand.Where(m => m.Data.IsRitual && x.D.CanSpecialSummon(m, x.Me, SummonKind.Ritual, x.Self) && SubsetSum(normals.Select(c => c.Data.Level), x.D.Level(m))).ToList();
            if (await x.Pick(ok, "Ritual Summon which monster?") is not { } m) return;
            var used = await PickLevels(x, normals, x.D.Level(m), $"Send Normal Monsters from your Deck for {m.Name}");
            foreach (var c in used) await x.D.ToGrave(c, x.Self);
            x.D.Shuffle(x.Me);
            await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), kind: SummonKind.Ritual, by: x.Self);
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(m => m.Data.IsRitual && SubsetSum(x.My.Deck.Where(c => c.Data.IsNormalMonster).Select(c => c.Data.Level), x.D.Level(m))));
        Spell("Ritual Sealing", async x => { if (await x.Pick(x.D.FaceUpMonsters.Where(m => m.Data.IsRitual), "Destroy which Ritual Monster?") is { } t) await x.D.Destroy(t, x.Self); },
            x => x.D.FaceUpMonsters.Any(m => m.Data.IsRitual));
        {
            var cu = db.ByIdx.Values.FirstOrDefault(c => c.Name.Contains("Chulainn the Awakened"))?.Name;
            if (cu != null)
            {
                RitualMonster(cu, "Emblem of the Awakening");
                var s = S(cu);
                s.OncePerTurn = true;
                s.Can = x => Up(x) && x.My.Grave.Any(c => c.Data.IsNormalMonster);
                s.Run = async x =>
                {
                    if (await x.Pick(x.My.Grave.Where(c => c.Data.IsNormalMonster), "Banish which Normal Monster?") is not { } c) return;
                    await x.D.Banish(c, x.Self);
                    if (Up(x)) { x.Self.Vars["cuatk"] = x.Self.Var("cuatk") + Math.Max(0, c.Data.Atk); x.Self.Vars["cuuntil"] = x.D.Turn + 2; x.D.Seq++; }
                };
                s.Stats = (x, c, st) => { if (c == x.Self && x.Self.Var("cuuntil") >= x.D.Turn) st.Add(x.Self.Var("cuatk"), 0); };
                s.On = async (x, e) => { if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.Var("cuuntil") == x.D.Turn) { x.Self.Vars["cuatk"] = 0; x.D.Seq++; } };
                Spell("Emblem of the Awakening", async x => await RitualSummon(x, m => m.Name == cu, exact: false), x => RitualTargets(x, m => m.Name == cu, false).Any());
            }
        }
        Spell("Black Magic Ritual", async x => await RitualSummon(x, m => m.Name == "Magician of Black Chaos", exact: false), x => RitualTargets(x, m => m.Name == "Magician of Black Chaos", false).Any());
        S("Ritual Raven").Note = "As the entire Tribute: offered when you Ritual Summon a DARK Ritual Monster with it in your hand or on your field.";
    }
}
