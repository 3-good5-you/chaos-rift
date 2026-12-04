namespace PoC.Engine;

// 3.0 expansion, test groups 24-28: protection, Fusion helpers, continuous locks, Tribute Summon, Graveyard triggers.
public static partial class Scripts
{
    /// "Negate any Spell effects that target [what], and if you do, destroy that Spell Card."
    static Flow SpellBreaker(Ctx x, Ev e, Func<Card, bool> guarded) =>
        e.Kind == EvKind.Activated && e.Link is { } l && l.Card.Data.IsSpell && l.Player == x.Opp && Up(x) && l.X.T.Any(t => t.Loc == Loc.Monster && t.FaceUp && guarded(t)) ? x.D.Negate(l) : Flow.Done;

    /// "During your Draw Phase, instead of conducting your normal draw: You can add [a card] from your Deck to your hand."
    static async Flow DrawInstead(Ctx x, Ev e, Func<Card, bool> f, string what)
    {
        if (e.Kind != EvKind.DrawPhase || e.Player != x.Me || !Up(x) || !x.My.Deck.Any(f) || x.D.TurnFlags.Contains($"skipdraw{x.Me}") || !await x.Ask($"{x.Self.Name}: add {what} from your Deck instead of drawing?")) return;
        x.D.TurnFlags.Add($"skipdraw{x.Me}");
        await x.Search(f, $"Add {what} to your hand");
    }

    /// After a Chain of 3+ Links with no repeated names resolves (Lightning Punisher, Iris).
    static async Flow AfterBigChain(Ctx x, Ev e, Func<Ctx, Flow> run)
    {
        if (e.Kind == EvKind.Activated && e.Link is { } l)
        {
            x.Self.Vars["chainn"] = x.D.Chain.Count;
            if (x.D.Chain.Count(c => c.Card.Name == l.Card.Name) > 1) x.Self.Vars["chaindup"] = 1;
        }
        if (e.Kind == EvKind.Resolved && e.Link?.Number == 1)
        {
            bool ok = x.Self.Var("chainn") >= 3 && x.Self.Var("chaindup") == 0 && Up(x);
            x.Self.Vars["chainn"] = 0; x.Self.Vars["chaindup"] = 0;
            if (ok) await run(x);
        }
    }

    static void CardsPX09(CardDb db)
    {
        // ---------------------------------------------------------------- 24 protection / negate on target
        S("Freed the Matchless General").On = async (x, e) =>
        {
            await SpellBreaker(x, e, t => t == x.Self);
            await DrawInstead(x, e, c => c.Data.IsMonster && c.Data.Race == "Warrior" && c.Data.Level <= 4, "a Level 4 or lower Warrior");
        };
        S("Frontier Wiseman").On = (x, e) => SpellBreaker(x, e, t => t.Controller == x.Me && x.IsRace(t, "Warrior"));
        {
            var s = S("Spirit Reaper");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Resolved && e.Link is { } l && l.X.T.Contains(x.Self) && Up(x)) await x.D.Destroy(x.Self, x.Self);
                if (DirectHit(x, e) && x.Their.Hand.Count > 0) await x.D.Discard(x.Opp, new[] { x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)] }, x.Self, random: true);
            };
        }
        S("Chaos Command Magician").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false } l && l.Card.Data.IsMonster && l.X.T.Count == 1 && l.X.T[0] == x.Self && Up(x)) await x.D.Negate(l, destroy: false);
        };
        {
            var s = S("The Agent of Force - Mars");
            s.Forbid = (x, q, c) => q == Q.AffectedBySpell && c == x.Self;
            s.Stats = (x, c, st) => { if (c == x.Self && x.D.CountActive("The Sanctuary in the Sky", x.Me) > 0 && x.My.Lp > x.Their.Lp) st.Add(x.My.Lp - x.Their.Lp, x.My.Lp - x.Their.Lp); };
        }
        {
            var s = S("The Unhappy Girl");
            bool on(Ctx x) => Up(x) && !x.Self.Defense;
            s.On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self || e.Other == x.Self) && (e.Card == x.Self ? e.Other : e.Card) is { } foe) x.D.Flags[$"unhappy{x.Self.Uid}:{foe.Uid}"] = 1; };
            s.Forbid = (x, q, c) => c != null && on(x) && (q == Q.DestroyByBattle && c == x.Self
                || q is Q.Attack or Q.ChangePos && x.D.Flags.GetValueOrDefault($"unhappy{x.Self.Uid}:{c.Uid}") == 1);
        }
        {
            var s = S("Super-Electromagnetic Voltech Dragon");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute)
                    foreach (var b in new[] { "Batteryman D", "Batteryman C", "Batteryman AA" }) if (x.D.LastTributes.Any(t => t.Name == b)) x.Self.Vars[b] = 1;
                if (e.Kind == EvKind.Activated && e.Link is { } l && !l.Card.Data.IsMonster && l.X.T.Count == 1 && l.X.T[0] == x.Self && Up(x) && x.Self.Var("Batteryman D") == 1) await x.D.Negate(l, destroy: false);
            };
            s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self && x.Self.Var("Batteryman C") == 1;
            s.Stats = (x, c, st) => { if (c == x.Self && x.Self.Var("Batteryman AA") == 1) st.Add(1000, 0); };
        }
        {
            var s = S("Phantom Beast Thunder-Pegasus");
            s.AddFx(f =>
            {
                f.Label = "Banish: protect a Phantom Beast"; f.FromGrave = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.InGrave() && x.Ev is { Kind: EvKind.AttackDeclared } e && e.Player == x.Opp && x.MyMonsters().Any(m => m.FaceUp && (NameOf(m) == "Gazelle the King of Mythical Beasts" || NameOf(m).Contains("Phantom Beast")));
                f.Cost = async x => await x.D.Banish(x.Self, x.Self);
                f.Run = async x =>
                {
                    if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && (NameOf(m) == "Gazelle the King of Mythical Beasts" || NameOf(m).Contains("Phantom Beast"))), "Protect which monster?") is not { } m) return;
                    x.D.BattleFlags.Add($"nodamage{x.Me}");
                    int turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.DestroyByBattle && c == m);
                };
            });
            s.Note = "The protected monster is safe from battle destruction for the rest of the turn; the damage you take in this battle is 0.";
        }
        {
            var s = S("Gellenduo");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) => { if (e.Kind == EvKind.Damage && e.Player == x.Me && e.Amount > 0 && Up(x)) await x.D.Destroy(x.Self, x.Self); };
            s.TributeWeight = (x, t, forCard) => t == x.Self && forCard.Data.Attribute == "LIGHT" && forCard.Data.Race == "Fairy" ? 2 : 1;
        }
        S("Abyssal Kingshark").DestroyInstead = async (x, battle) =>
        {
            if (battle || !Hopt(x) || x.D.Chain.Any(l => l.Card == x.D.Destroyer && l.X.T.Contains(x.Self))) return false;
            UseHopt(x);
            return true;
        };
        {
            var s = S("Flint Lock");
            static Card? MyFlint(Ctx x) => x.D.EquipsOf(x.Self).FirstOrDefault(e => e.Name == "Flint");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self && MyFlint(x) != null;
            s.AddFx(f =>
            {
                f.Label = "Equip a Flint to this card"; f.OncePerTurn = true;
                f.Can = x => Up(x) && MyFlint(x) == null && x.AllSpells().Any(c => c.Name == "Flint");
                f.Run = async x => { if (await x.Pick(x.AllSpells().Where(c => c.Name == "Flint"), "Equip which Flint?") is { } fl && Up(x)) await x.D.Equip(fl, x.Self); };
            });
            s.AddFx(f =>
            {
                f.Label = "Move its Flint to another monster";
                f.Can = x => Up(x) && MyFlint(x) != null && x.D.Phase is Phase.Main1 or Phase.Main2 && x.D.FaceUpMonsters.Any(m => m != x.Self);
                f.Run = async x => { if (MyFlint(x) is { } fl && await x.Pick(x.D.FaceUpMonsters.Where(m => m != x.Self), "Equip the Flint to which monster?") is { } t) await x.D.Equip(fl, t); };
            });
            s.Note = "It is not yet unaffected by Flint's own effect while Flint is on it.";
        }
        {
            var s = S("Substitoad");
            static bool Frog(Card c) => NameOf(c).Contains("Frog") && NameOf(c) != "Frog the Jam";
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c != null && Up(x) && c.Loc == Loc.Monster && c.FaceUp && Frog(c);
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any() && x.My.Deck.Any(c => c.Data.IsMonster && Frog(c));
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me), "Tribute which monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && Frog(c)), "Special Summon which Frog?"); x.D.Shuffle(x.Me); };
        }
        {
            var s = S("The Lady in Wight");
            s.Forbid = (x, q, c) => Up(x) && c != null && c != x.Self && c.Loc == Loc.Monster && c.FaceUp && c.Data.Race == "Zombie" && c.Data.Level <= 3   /* printed Type/Level: live ones would ask this rule again (recursion) */
                && q is Q.DestroyByBattle or Q.AffectedBySpell or Q.AffectedByTrap;
            s.Note = "Its name in the Graveyard (\"Skull Servant\") is not applied yet.";
        }
        {
            var s = S("Dark General Freed");
            s.SummonOk = (x, by, k) => false;
            s.On = async (x, e) =>
            {
                await SpellBreaker(x, e, t => t.Controller == x.Me && x.IsAttr(t, "DARK"));
                await DrawInstead(x, e, c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Level == 4, "a Level 4 DARK monster");
            };
        }
        S("Sonic Chick").Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self && new[] { x.D.Attacker, x.D.AttackTarget }.FirstOrDefault(m => m != null && m != x.Self) is { } o && x.Atk(o) >= 1900;

        // ---------------------------------------------------------------- 25 Fusion helpers (Hex-Sealed Fusion)
        foreach (var (name, attr) in new[] { ("The Earth - Hex-Sealed Fusion", "EARTH"), ("The Light - Hex-Sealed Fusion", "LIGHT"), ("The Dark - Hex-Sealed Fusion", "DARK") })
        {
            var s = S(name);
            s.Substitute = true;
            List<string> Mats(Card f) => System.Text.RegularExpressions.Regex.Matches(f.Data.Desc.Split('\n')[0], "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
            // the other materials on your field (this card stands in for one of them)
            List<Card>? Cover(Ctx x, Card f)
            {
                var need = Mats(f); if (need.Count < 2) return null;
                for (int skip = 0; skip < need.Count; skip++)
                {
                    var used = new List<Card>(); bool ok = true;
                    for (int i = 0; i < need.Count && ok; i++)
                    {
                        if (i == skip) continue;
                        var m = x.MyMonsters().FirstOrDefault(m => m.FaceUp && m != x.Self && !used.Contains(m) && NameOf(m) == need[i]);
                        if (m == null) ok = false; else used.Add(m);
                    }
                    if (ok) return used;
                }
                return null;
            }
            IEnumerable<Card> Fusions(Ctx x) => x.My.Extra.Where(f => f.Data.IsFusion && f.Data.Attribute == attr && Cover(x, f) != null && x.D.CanSpecialSummon(f, x.Me, SummonKind.Fusion, x.Self, ignoreZones: true));
            s.Can = x => Up(x) && Fusions(x).Any();
            s.Cost = async x =>
            {
                if (await x.Pick(Fusions(x), $"Special Summon which {attr} Fusion Monster?") is not { } f) return;
                x.N = f.Uid;
                foreach (var m in Cover(x, f)!) await x.D.Tribute(m, x.Self);
                await x.D.Tribute(x.Self, x.Self);
            };
            s.Run = async x => { var f = x.D.CardByUid(x.N); if (f.Loc == Loc.Extra) await x.D.SpecialSummon(f, x.Me, await x.D.ChoosePosition(x.Me, f), kind: SummonKind.Fusion, by: x.Self); };
        }

        // ---------------------------------------------------------------- 26 continuous locks
        S("Invader of Darkness").Forbid = (x, q, c) => q == Q.Activate && Up(x) && c != null && c.Controller == x.Opp && c.Data.IsSpell && c.Data.Is("Quick-Play");
        S("Protector of the Sanctuary").Forbid = (x, q, c) => q == Q.Draw && Up(x) && x.D.QueryPlayer == x.Opp;
        S("Horus' Servant").Forbid = (x, q, c) => q == Q.Target && Up(x) && c != null && c.Controller == x.Me && c.FaceUp && NameOf(c).StartsWith("Horus the Black Flame Dragon") && x.D.Targeter?.Controller == x.Opp;
        S("Hieracosphinx").Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && c != null && c.Controller == x.Me && !c.FaceUp && c.Defense;
        S("Mechanical Hound").Forbid = (x, q, c) => q == Q.Activate && Up(x) && x.My.Hand.Count == 0 && c != null && c.Controller == x.Opp && c.Data.IsSpell;
        S("Batteryman D").Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && c != null && c.Controller == x.Me && c.FaceUp && x.IsRace(c, "Thunder") && NameOf(c) != "Batteryman D";
        {
            var s = S("Harpie's Pet Baby Dragon");
            int H(Ctx x) => x.MyMonsters().Count(m => m.FaceUp && m != x.Self && NameOf(m).Contains("Harpie"));
            s.Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && H(x) >= 1 && c != null && c != x.Self && c.Controller == x.Me && NameOf(c).Contains("Harpie");
            s.Base = (x, c, st) => { if (c == x.Self && H(x) >= 2) { st.BaseAtk *= 2; st.BaseDef *= 2; } };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && H(x) >= 3 && x.Targetable(x.Their.FieldCards).Any();
            s.Cost = async x => await x.Target(x.Their.FieldCards, "Destroy which card?");
            s.Run = async x => { if (H(x) >= 3 && x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        S("Lightning Punisher").On = (x, e) => AfterBigChain(x, e, async x => { if (await x.Pick(x.Their.FieldCards, "Lightning Punisher: destroy which card?") is { } t) await x.D.Destroy(t, x.Self); });
        S("Iris, the Earth Mother").On = (x, e) => AfterBigChain(x, e, x => x.D.Draw(x.Me, 1));
        {
            var s = S("Vanity's Ruler");
            s.SummonOk = (x, by, k) => false;
            s.Forbid = (x, q, c) => q == Q.SpecialSummon && Up(x) && (c?.Controller ?? x.D.QueryPlayer) == x.Opp;
        }
        {
            var s = S("The Wicked Avatar");
            s.SummonOk = (x, by, k) => false;
            s.TributesNeeded = x => 3;
            s.Base = (x, c, st) => { if (c == x.Self) { int top = x.D.FaceUpMonsters.Where(m => m != x.Self).Select(m => x.Atk(m)).DefaultIfEmpty(0).Max(); st.BaseAtk = st.BaseDef = top + 100; } };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute))
                { int opp = x.Opp, until = x.D.Turn + 3; x.D.Linger(until, (q, c, p) => q == Q.Activate && c != null && !c.Data.IsMonster && c.Controller == opp); }
            };
        }
        foreach (var (name, spells) in new[] { ("Sage of Silence", true), ("Sage of Stillness", false) })
            S(name).On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other?.Owner == x.Opp)
                { int opp = x.Opp, next = x.D.Turn + 1; x.D.Linger(next, (q, c, p) => q == Q.Activate && x.D.Turn == next && c != null && c.Controller == opp && (spells ? c.Data.IsSpell : c.Data.IsTrap)); }
            };
        GeminiCard("Ancient Gear Knight").Forbid = LocksDuringAttack;
        {
            var s = S("Grinder Golem");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.D.FreeMonsterZones(x.Me) >= 2 && x.D.FreeMonsterZones(x.Opp) >= 1;
            s.Proc = async x =>
            {
                for (int i = 0; i < 2; i++) await x.D.SpecialSummon(x.D.MakeToken("Grinder Token", x.Me, 0, 0, "DARK", "Fiend", 1), x.Me, false, by: x.Self);
                await x.D.SpecialSummon(x.Self, x.Opp, false, by: x.Self);
                x.My.NormalSummoned = true;
            };
        }
        S("Belial - Marquis of Darkness").Forbid = (x, q, c) => Up(x) && c != null && c != x.Self && c.Controller == x.Me && c.Loc == Loc.Monster && c.FaceUp
            && (q == Q.BeAttacked || q == Q.Target && x.D.Targeter is { } t && t.Controller == x.Opp && !t.Data.IsMonster);
        {
            var s = S("Tualatin");
            s.AddFx(f =>
            {
                f.Label = "Special Summon (all your monsters fell)"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.Self.Loc == Loc.Hand && x.D.TurnPlayer == x.Opp && x.D.Phase == Phase.Battle && x.D.Flags.GetValueOrDefault($"tual{x.Me}") >= 2
                    && x.D.Flags.GetValueOrDefault($"tualdead{x.Me}") >= x.D.Flags.GetValueOrDefault($"tual{x.Me}") && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
                f.Run = async x =>
                {
                    if (x.Self.Loc != Loc.Hand || !await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) return;
                    var attrs = new[] { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" };
                    int a = await x.D.ChooseText(x.Me, "Tualatin: choose an Attribute", attrs, x.Self);
                    x.Self.Vars["tualattr"] = a + 1;
                    await x.D.Destroy(x.D.FaceUpMonsters.Where(m => x.IsAttr(m, attrs[a])).ToList(), x.Self);
                };
            });
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleStart && e.Player == x.Opp) { x.D.Flags[$"tual{x.Me}"] = x.MyMonsters().Count(); x.D.Flags[$"tualdead{x.Me}"] = 0; }
                if (e.Kind == EvKind.Destroyed && e.Battle && e.Card?.Owner == x.Me && x.D.Phase == Phase.Battle) x.D.Flags[$"tualdead{x.Me}"] = x.D.Flags.GetValueOrDefault($"tualdead{x.Me}") + 1;
            };
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SpecialSummon && Up(x) && x.Self.Var("tualattr") > 0 && c != null && c.Controller == x.Opp
                && (c.Loc == Loc.Hand ? c.Data.Attribute : x.D.Attr(c)) == new[] { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" }[x.Self.Var("tualattr") - 1];
        }

        // ---------------------------------------------------------------- 27 Tribute Summon
        {
            var s = S("Behemoth the King of All Animals");
            s.TributesNeeded = x => 1;
            s.TributeAny = (x, t) => true; s.TributeMax = 2;
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute) return;
                int n = x.D.LastTributes.Count;
                if (n == 1) { x.Self.Vars["baseatk"] = 2001; x.Self.Vars["baseatkturn"] = int.MaxValue; x.D.Seq++; }
                var l = x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Beast").ToList();
                if (l.Count > 0 && n > 0) foreach (var c in await x.PickN(l, 0, Math.Min(n, l.Count), $"Return up to {n} Beasts from your GY to your hand")) await x.D.ToHand(c, x.Self);
            };
            s.Note = "Summoned with 1 Tribute (its original ATK becomes 2000) or 2 (you are asked for a second Tribute).";
        }
        S("Raiza the Storm Monarch").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && await x.Pick(x.Targetable(x.D.FieldCards.Where(c => c != x.Self)), "Raiza: put which card on top of its Deck?") is { } t) await x.D.ToDeck(t, top: true);
        };
        S("Tongue Twister").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute) x.D.Flags[$"twister{x.Self.Uid}"] = 1;
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Monster && x.D.Flags.GetValueOrDefault($"twister{x.Self.Uid}") == 1)
            { x.D.Flags.Remove($"twister{x.Self.Uid}"); await x.D.Draw(x.Me, 2); await x.D.Banish(x.Self, x.Self); }
        };
        S("Caius the Shadow Monarch").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute) return;
            if (await x.Pick(x.Targetable(x.D.FieldCards.Where(c => c != x.Self)), "Caius: banish which card?") is not { } t) return;
            bool dark = t.Loc == Loc.Monster && t.FaceUp && x.IsAttr(t, "DARK");
            await x.D.Banish(t, x.Self);
            if (t.Loc == Loc.Banished && dark) await x.D.Damage(x.Opp, 1000, x.Self);
        };
        {
            var s = S("Angel O7");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute) x.Self.Vars["o7"] = 1; };
            s.Forbid = (x, q, c) => q == Q.Activate && Up(x) && x.Self.Var("o7") == 1 && c != null && c.Data.IsMonster;
        }

        // ---------------------------------------------------------------- 28 Graveyard triggers
        {
            var s = S("Guardian Tryce");
            static bool Sword(Ctx x) => x.My.Spells.Any(c => c != null && c.FaceUp && c.Name == "Twin Swords of Flashing Light - Tryce");
            s.NormalSummonOk = Sword;
            s.SummonOk = (x, by, k) => Sword(x);
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.FirstOrDefault() is { } t) x.D.Flags[$"tryce{x.Self.Uid}"] = t.Uid + 1;
                if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave && x.D.Flags.GetValueOrDefault($"tryce{x.Self.Uid}") is > 0 and var u && x.D.CardByUid(u - 1) is { Loc: Loc.Grave } m)
                { x.D.Flags.Remove($"tryce{x.Self.Uid}"); await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self); }
            };
        }
        S("The Thing in the Crater").On = async (x, e) =>
        {
            if (e.Is(EvKind.Destroyed, x.Self) && e.From == Loc.Monster && x.Self.Loc == Loc.Grave && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Race == "Pyro"))
                await SummonPick(x, x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Race == "Pyro"), "Special Summon a Pyro from your hand? (optional)", optional: true);
        };
        S("Manticore of Darkness").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self) x.D.Flags[$"manti{x.Self.Uid}"] = x.D.Turn;
            if (e.Kind != EvKind.EndPhase || !x.InGrave() || x.D.Flags.GetValueOrDefault($"manti{x.Self.Uid}") != x.D.Turn || x.D.FreeMonsterZones(x.Me) == 0) return;
            static bool Kind(Card c) => c.Data.IsMonster && c.Data.Race is "Beast" or "Beast-Warrior" or "Winged Beast";
            var l = x.My.Hand.Where(Kind).Concat(x.MyMonsters().Where(m => m.FaceUp && Kind(m))).ToList();
            if (l.Count == 0 || await x.Pick(l, "Manticore of Darkness: send which monster to the GY to revive it? (optional)", optional: true) is not { } c) return;
            x.D.Flags.Remove($"manti{x.Self.Uid}");
            await x.D.ToGrave(c, x.Self);
            if (x.InGrave()) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
        };
        S("Granadora").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self)) await x.D.Gain(x.Me, 1000, x.Self);
            if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave) await x.D.Damage(x.Me, 2000, x.Self);
        };
        S("Sacred Phoenix of Nephthys").On = async (x, e) =>
        {
            if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && x.Self.Loc == Loc.Grave) x.D.Flags[$"phoenix{x.Self.Uid}"] = x.D.Turn;
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.InGrave() && x.D.Flags.GetValueOrDefault($"phoenix{x.Self.Uid}") is > 0 and var t && t < x.D.Turn && x.D.FreeMonsterZones(x.Me) > 0)
            {
                x.D.Flags.Remove($"phoenix{x.Self.Uid}");
                if (await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) await x.D.Destroy(x.AllSpells().ToList(), x.Self);
            }
        };
        S("Banisher of the Radiance").Allow = (x, q, c) => q == Q.BanishAny && Up(x) && c != null;
        {
            var s = S("Lich Lord, King of the Underworld");
            s.TributeOk = (x, t) => x.IsAttr(t, "DARK") || t.Data.Attribute == "DARK";
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && x.D.Flags.GetValueOrDefault($"tributed{x.Self.Uid}") == x.D.Turn && x.D.Chain.Count > 0) await x.D.ToHand(x.Self, x.Self);
            };
        }
        {
            var s = S("Light and Darkness Dragon");
            s.SummonOk = (x, by, k) => false;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { } l && l.Card != x.Self && Up(x) && x.Self.Var("ldchain") != x.D.Flags.GetValueOrDefault("chainid") + 1)
                {
                    x.Self.Vars["ldchain"] = x.D.Flags.GetValueOrDefault("chainid") + 1;
                    Gain(x.D, x.Self, -500, -500);
                    await x.D.Negate(l, destroy: false);
                }
                if (e.Kind == EvKind.Resolved && e.Link?.Number == 1) x.D.Flags["chainid"] = x.D.Flags.GetValueOrDefault("chainid") + 1;
                if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave)
                {
                    var t = x.My.Grave.Any(c => c.Data.IsMonster && c != x.Self) ? await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c != x.Self)), "Light and Darkness Dragon: Special Summon which monster?") : null;
                    await x.D.Destroy(x.My.FieldCards.ToList(), x.Self);
                    if (t != null && t.Loc == Loc.Grave) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self);
                }
            };
            s.Note = "It counts as LIGHT only (its extra DARK Attribute is not applied yet).";
        }
        {
            var s = S("Doomsday Horror");
            s.Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = st.BaseDef = 300 * x.D.Players.Sum(p => p.Banished.Count(b => b.Data.IsMonster && b.Data.Attribute == "DARK")); };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave)
                    foreach (var c in x.D.Players.SelectMany(p => p.Banished).Where(b => b.Data.IsMonster && b.Data.Attribute == "DARK").ToList()) await x.D.ToGrave(c, x.Self);
            };
        }
        S("Deepsea Macrotrema").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Monster) foreach (var m in x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "WATER"))) x.D.Boost(m, 500);
        };
    }
}
