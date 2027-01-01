namespace PoC.Engine;

// 3.0 expansion, test groups 24-28: protection, Fusion helpers, continuous locks, Tribute Summon, Graveyard triggers.
public static partial class Scripts
{
    /// "Negate any Spell effects that target [what], and if you do, destroy that Spell Card."
    static Flow SpellBreaker(Ctx x, Ev e, Func<Card, bool> guarded) =>
        e.Kind == EvKind.Activated && e.Link is { } l && l.Card.Data.IsSpell && Up(x) && l.X.T.Any(t => t.Loc == Loc.Monster && t.FaceUp && guarded(t)) ? x.D.Negate(l, activation: false) : Flow.Done;

    /// "During your Draw Phase, instead of conducting your normal draw: You can add [a card] from your Deck to your hand."
    static async Flow DrawInstead(Ctx x, Ev e, Func<Card, bool> f, string what)
    {
        if (e.Kind != EvKind.DrawPhase || e.Arg != 0 || e.Player != x.Me || !Up(x) || !x.My.Deck.Any(f) || x.D.TurnFlags.Contains($"skipdraw{x.Me}") || !await x.Ask($"{x.Self.Name}: add {what} from your Deck instead of drawing?")) return;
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
        static void Stops(string name, Func<Ctx, Card, bool> guarded) => S(name).StopsOwn = (x, c, t) => t != null && c.Data.IsSpell && guarded(x, t);
        Stops("Freed the Matchless General", (x, t) => t == x.Self);
        Stops("Frontier Wiseman", (x, t) => t.Controller == x.Me && x.IsRace(t, "Warrior"));
        Stops("Dark General Freed", (x, t) => t.Controller == x.Me && x.IsAttr(t, "DARK"));
        S("Raiza the Storm Monarch").HitsOwnField = S("Caius the Shadow Monarch").HitsOwnField = true;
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
            // only the attacked monster has Battle Damage to make 0
            static bool Beast(Ctx x, Card m) => m.Controller == x.Me && m.FaceUp && (NameOf(m) == "Gazelle the King of Mythical Beasts" || NameOf(m).Contains("Phantom Beast"));
            s.AddFx(f =>
            {
                f.Label = "Banish: protect a Phantom Beast"; f.FromGrave = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.InGrave() && CanBanishGrave(x) && !x.D.Necrovalley() && x.Ev is { Kind: EvKind.AttackDeclared } e && e.Player == x.Opp && x.D.AttackTarget is { } t && Beast(x, t);
                f.Cost = async x => await x.D.Banish(x.Self, x.Self);
                f.Run = async x =>
                {
                    if (x.D.AttackTarget is not { } m || !Beast(x, m)) return;
                    x.D.BattleFlags.Add($"nodamage{x.Me}");
                    m.Vars["pegasus"] = 1; x.D.UntilBattleEnds(() => m.Vars.Remove("pegasus"));
                    x.D.Linger(x.D.Turn, (q, c, p) => q == Q.DestroyByBattle && c == m && m.Var("pegasus") == 1);
                };
            });
        }
        {
            var s = S("Gellenduo");
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self;
            s.On = async (x, e) => { if (e.Kind == EvKind.Damage && e.Player == x.Me && e.Amount > 0 && Up(x)) await x.D.Destroy(x.Self, x.Self); };
            s.TributeWeight = (x, t, forCard) => t == x.Self && forCard.Data.Attribute == "LIGHT" && forCard.Data.Race == "Fairy" ? 2 : 1;
        }
        S("Abyssal Kingshark").DestroyInstead = async (x, battle) =>
        {
            if (battle || !Opt(x) || x.D.DestroyerTargets(x.Self)) return false;
            UseOpt(x);
            return true;
        };
        {
            var s = S("Flint Lock");
            static Card? MyFlint(Ctx x) => x.D.EquipsOf(x.Self).FirstOrDefault(e => e.Name == "Flint");
            static IEnumerable<Card> Flints(Ctx x) => x.AllSpells().Where(c => c.FaceUp && c.Name == "Flint");
            static IEnumerable<Card> Hosts(Ctx x, Card fl) => x.D.EquipTargets(fl).Where(m => m != x.Self);
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c == x.Self && MyFlint(x) != null;
            s.AddFx(f =>
            {
                f.Label = "Equip a Flint to this card"; f.OncePerTurn = true;
                f.Can = x => Up(x) && MyFlint(x) == null && x.Targetable(Flints(x)).Any();
                f.Cost = async x => await x.Target(Flints(x), "Equip which Flint?");
                f.Run = async x => { if (x.T0 is { Loc: Loc.Spell, FaceUp: true } fl && Up(x) && MyFlint(x) == null) await x.D.Equip(fl, x.Self); };
            });
            s.AddFx(f =>
            {
                f.Label = "Move its Flint to another monster";
                f.Can = x => Up(x) && MyFlint(x) != null && x.D.Phase is Phase.Main1 or Phase.Main2 && Hosts(x, MyFlint(x)!).Any();
                f.Cost = async x => await x.Target(Hosts(x, MyFlint(x)!), "Equip the Flint to which monster?");
                f.Run = async x => { if (MyFlint(x) is { } fl && x.T0 is { } t && Hosts(x, fl).Contains(t)) await x.D.Equip(fl, t); };
            });
        }
        {
            var s = S("Substitoad");
            static bool Frog(Card c) => NameOf(c).Contains("Frog") && NameOf(c) != "Frog The Jam";
            s.Forbid = (x, q, c) => q == Q.DestroyByBattle && c != null && Up(x) && c.Loc == Loc.Monster && c.FaceUp && Frog(c);
            s.Can = x => Up(x) && x.MyTributes().Any() && x.Summonable(x.My.Deck.Where(c => c.Data.IsMonster && Frog(c))).Any();
            s.Cost = async x => { if (await x.Pick(x.MyTributes(), "Tribute which monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && Frog(c)), "Special Summon which Frog?"); x.D.Shuffle(x.Me); };
        }
        {
            var s = S("The Lady in Wight");
            s.Forbid = (x, q, c) => Up(x) && c != null && c != x.Self && c.Loc == Loc.Monster && c.FaceUp && c.Data.Race == "Zombie" && c.Data.Level <= 3   /* printed Type/Level: live ones would ask this rule again (recursion) */
                && q is Q.DestroyByBattle or Q.AffectedBySpell or Q.AffectedByTrap;
            s.TreatedAs = "Skull Servant"; s.TreatedInGrave = s.TreatedOnlyInGrave = true;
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
            // What else its recipe needs, this card standing in for one named material (any 1).
            static IEnumerable<List<Mat>> Rest(Ctx x, Card f) => x.D.Recipes(f).SelectMany(r => Enumerable.Range(0, r.Count).Where(i => r[i].Name != null || r[i].Ok(x.Self))
                .Select(i => r.Where((_, k) => k != i).ToList()));
            static List<Card> Pool(Ctx x) => x.MyTributes().Where(m => m != x.Self).ToList();
            // Not a Fusion Summon: "must be Fusion Summoned" monsters can't come this way.
            IEnumerable<Card> Fusions(Ctx x) => x.Summonable(x.My.Extra.Where(f => f.Data.IsFusion && f.Data.Attribute == attr && Rest(x, f).Any(r => x.D.Completable(r, 0, Pool(x), true))));
            s.Can = x => Up(x) && x.MayTribute() && Fusions(x).Any();
            s.Cost = async x =>
            {
                if (await x.Pick(Fusions(x), $"Special Summon which {attr} Fusion Monster?") is not { } f) return;
                x.N = f.Uid;
                var ways = Rest(x, f).Where(r => x.D.Completable(r, 0, Pool(x), true)).ToList();
                var used = new List<Card>();
                while (ways.Count > 0 && ways.All(w => w.Count > 0))
                {
                    if (await x.Pick(Pool(x).Except(used).Where(m => Left(m).Any()), $"Tribute for {f.Name}") is not { } t) break;
                    ways = Left(t).ToList(); used.Add(t);
                }
                foreach (var m in used) await x.D.Tribute(m, x.Self);
                await x.D.Tribute(x.Self, x.Self);
                // the recipes still open once `m` is Tributed for one of their materials
                IEnumerable<List<Mat>> Left(Card m) => ways.SelectMany(w => Enumerable.Range(0, w.Count).Where(i => w[i].Ok(m)).Select(i => w.Where((_, k) => k != i).ToList()))
                    .Where(w => x.D.Completable(w, 0, Pool(x).Except(used).Where(o => o != m).ToList(), true));
            };
            s.Run = async x => { var f = x.D.CardByUid(x.N); if (f.Loc == Loc.Extra) await x.D.SpecialSummon(f, x.Me, await x.D.ChoosePosition(x.Me, f), by: x.Self); };
        }

        // ---------------------------------------------------------------- 26 continuous locks
        S("Invader of Darkness").Forbid = (x, q, c) => q == Q.Activate && Up(x) && c != null && c.Controller == x.Opp && c.Data.IsSpell && c.Data.Is("Quick-Play");
        S("Protector of the Sanctuary").Forbid = (x, q, c) => q == Q.Draw && x.D.Phase != Phase.Draw && Up(x) && x.D.QueryPlayer == x.Opp;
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
            s.Forbid = (x, q, c) => q == Q.SpecialSummon && Up(x) && X.By(x.Opp, c, x.D.QueryPlayer);
        }
        {
            var s = S("The Wicked Avatar");
            s.SummonOk = (x, by, k) => false;
            s.TributesNeeded = x => 3;
            s.StatsLast = true;
            s.Base = (x, c, st) => { if (c == x.Self) { int top = x.D.FaceUpMonsters.Where(m => m.Name != "The Wicked Avatar").Select(m => x.Atk(m)).DefaultIfEmpty(0).Max(); st.BaseAtk = st.BaseDef = top + 100; } };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute))
                { int opp = x.Opp, until = x.D.Turn + 3; x.D.Linger(until, (q, c, p) => q == Q.Activate && c != null && !c.Data.IsMonster && c.Controller == opp); }
            };
        }
        foreach (var (name, spells) in new[] { ("Sage of Silence", true), ("Sage of Stillness", false) })
            S(name).On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && x.BeatTheirs(e))
                { int opp = x.Opp, next = x.D.Turn + 1; x.D.Linger(next, (q, c, p) => q == Q.Activate && x.D.Turn == next && c != null && c.Controller == opp && (spells ? c.Data.IsSpell : c.Data.IsTrap)); }
            };
        GeminiCard("Ancient Gear Knight").Forbid = LocksDuringAttack;
        {
            var s = S("Grinder Golem");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && !x.My.NormalSummoned && x.D.FreeMonsterZones(x.Me) >= 2 && x.D.FreeMonsterZones(x.Opp) >= 1;
            s.Proc = async x =>
            {
                for (int i = 0; i < 2; i++) await x.D.SpecialSummon(x.D.MakeToken("Grinder Token", x.Me, 0, 0, "DARK", "Fiend", 1), x.Me, false, by: x.Self);
                x.My.NormalSummoned = true;   // before it changes sides: x.Me is then the opponent
                await x.D.SpecialSummon(x.Self, x.Opp, false, by: x.Self, summoner: x.Me);
            };
        }
        S("Belial - Marquis of Darkness").Forbid = (x, q, c) => Up(x) && c != null && c != x.Self && c.Controller == x.Me && c.Loc == Loc.Monster && c.FaceUp
            && (q == Q.BeAttacked || q == Q.Target && x.D.Targeter is { } t && t.Controller == x.Opp && !t.Data.IsMonster);
        {
            var s = S("Tualatin");
            // Yours at the start of this Battle Phase, destroyed by battle and in the GY now.
            static bool Fell(Ctx x, Card c) => c.Loc == Loc.Grave && x.D.Flags.GetValueOrDefault($"tual{x.Me}:{c.Uid}") == x.D.Turn && x.D.Flags.GetValueOrDefault($"tualdead:{c.Uid}") == x.D.Turn;
            s.AddFx(f =>
            {
                f.Label = "Special Summon (all your monsters fell)"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.Self.Loc == Loc.Hand && x.D.TurnPlayer == x.Opp && x.D.Phase == Phase.Battle && x.Ev is { Kind: EvKind.Destroyed, Battle: true, Card: { } last } && Fell(x, last)
                    && x.D.Flags.GetValueOrDefault($"tual{x.Me}") is >= 2 and var n && x.D.Players.SelectMany(p => p.Grave).Count(c => Fell(x, c)) == n && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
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
                if (e.Kind == EvKind.BattleStart && e.Player == x.Opp) { foreach (var k in x.D.Flags.Keys.Where(k => k.StartsWith($"tual{x.Me}:")).ToList()) x.D.Flags.Remove(k); x.D.Flags[$"tual{x.Me}"] = x.MyMonsters().Count(); foreach (var m in x.MyMonsters()) x.D.Flags[$"tual{x.Me}:{m.Uid}"] = x.D.Turn; }
                if (e.Kind == EvKind.Destroyed && e.Battle) x.D.Flags[$"tualdead:{e.Card!.Uid}"] = x.D.Turn;
            };
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SpecialSummon && Up(x) && x.Self.Var("tualattr") > 0 && c != null && X.By(x.Opp, c, x.D.QueryPlayer)
                && new[] { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" }[x.Self.Var("tualattr") - 1] is var a && (c.Loc == Loc.Monster ? x.IsAttr(c, a) : c.Data.Attribute == a);
        }

        // ---------------------------------------------------------------- 27 Tribute Summon
        {
            var s = S("Behemoth the King of All Animals");
            s.TributesNeeded = x => 1;
            s.TributeAny = (x, t) => true; s.TributeMax = 2;
            s.Base = (x, c, st) => { if (c == x.Self && c.Var("tributes") == 1) st.BaseAtk = 2000; };   // Set with 1 Tribute too
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute) return;
                int n = x.D.LastTributes.Count;
                var l = x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Beast").ToList();
                if (l.Count > 0 && n > 0) foreach (var c in await x.PickN(l, 0, Math.Min(n, l.Count), $"Return up to {n} Beasts from your GY to your hand")) await x.D.ToHand(c, x.Self);
            };
            s.Note = "Summoned with 1 Tribute (its original ATK becomes 2000) or 2 (you are asked for a second Tribute).";
        }
        // "Target 1 card on the field": the Monarch itself only when it is the only card there
        static IEnumerable<Card> Others(Ctx x) => x.D.FieldCards.Any(c => c != x.Self) ? x.D.FieldCards.Where(c => c != x.Self) : x.D.FieldCards;
        S("Raiza the Storm Monarch").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && await x.Pick(x.Targetable(Others(x)), "Raiza: put which card on top of its Deck?") is { } t) await x.D.ToDeck(t, top: true);
        };
        S("Tongue Twister").Track = (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg != (int)SummonKind.Flip) x.D.Flags[$"twister{x.Self.Uid}"] = e.Arg == (int)SummonKind.Tribute ? 1 : 0; };
        S("Tongue Twister").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Monster && x.D.Flags.GetValueOrDefault($"twister{x.Self.Uid}") == 1)
            { x.D.Flags.Remove($"twister{x.Self.Uid}"); await x.D.Draw(x.Me, 2); await x.D.Banish(x.Self, x.Self); }
        };
        S("Caius the Shadow Monarch").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute) return;
            if (await x.Pick(x.Targetable(Others(x)), "Caius: banish which card?") is not { } t) return;
            bool dark = t.Loc == Loc.Monster && t.FaceUp ? x.IsAttr(t, "DARK") : t.Data.Attribute == "DARK";   // a face-down one is looked at once banished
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
            OnlyWith(s, "Twin Swords of Flashing Light - Tryce");
            s.Track = (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg != (int)SummonKind.Flip) x.D.Flags[$"tryce{x.Self.Uid}"] = e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.FirstOrDefault() is { } t ? t.Uid + 1 : 0; };
            s.On = async (x, e) =>
            {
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
            if (e.Kind != EvKind.EndPhase || !x.InGrave() || x.D.Flags.GetValueOrDefault($"manti{x.Self.Uid}") != x.D.Turn || !x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self, ignoreZones: true)) return;
            static bool Kind(Card c) => c.Data.IsMonster && c.Data.Race is "Beast" or "Beast-Warrior" or "Winged Beast";
            bool room = x.D.FreeMonsterZones(x.Me) > 0;
            var l = x.My.Hand.Where(c => room && Kind(c)).Concat(x.MyMonsters().Where(m => Kind(m) && !m.IsToken)).Where(c => !x.D.Allowed(Q.BanishAny, c) && !(c.OnField && x.D.Allowed(Q.Banish, c))).ToList();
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
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.InGrave() && x.D.Flags.GetValueOrDefault($"phoenix{x.Self.Uid}") is > 0 and var t && t < x.D.Turn)
            {
                x.D.Flags.Remove($"phoenix{x.Self.Uid}");   // "your next Standby Phase": this one or none
                if (x.Self.Var("gyturn") != t || !x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self)) return;   // it left the GY in between
                if (await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) await x.D.Destroy(x.AllSpells().ToList(), x.Self);
            }
        };
        S("Banisher of the Radiance").Allow = (x, q, c) => q == Q.BanishAny && Up(x) && c != null;
        {
            var s = S("Lich Lord, King of the Underworld");
            s.TributeOk = (x, t) => t.FaceUp ? x.IsAttr(t, "DARK") : t.Data.Attribute == "DARK";
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && x.D.Flags.GetValueOrDefault($"tributed{x.Self.Uid}") == x.D.Turn && x.D.Resolving != null) await x.D.ToHand(x.Self, x.Self);
            };
        }
        {
            var s = S("Light and Darkness Dragon");
            s.SummonOk = (x, by, k) => false;
            s.AlsoAttrs = new[] { "DARK" };
            s.StopsOwn = (x, c, t) => x.Self.Var("ldchain") == 0 && x.Atk(x.Self) >= 500 && x.Def(x.Self) >= 500;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && x.D.Chain.Count == 1) x.Self.Vars.Remove("ldchain");   // a new Chain
                if (e.Kind == EvKind.Activated && e.Link is { } l && l.Card != x.Self && Up(x) && x.Self.Var("ldchain") == 0 && x.Atk(x.Self) >= 500 && x.Def(x.Self) >= 500)
                {
                    x.Self.Vars["ldchain"] = 1;
                    Gain(x, x.Self, -500, -500);
                    await x.D.Negate(l, destroy: false, activation: true);
                }
                if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave)
                {
                    var t = x.My.Grave.Any(c => c.Data.IsMonster && c != x.Self) ? await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c != x.Self)), "Light and Darkness Dragon: Special Summon which monster?") : null;
                    await x.D.Destroy(x.My.FieldCards.ToList(), x.Self);
                    if (t != null && t.Loc == Loc.Grave) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self);
                }
            };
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
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Monster) foreach (var m in x.MyMonsters().Where(m => m.FaceUp && x.IsAttr(m, "WATER"))) x.Boost(m, 500);
        };
    }
}
