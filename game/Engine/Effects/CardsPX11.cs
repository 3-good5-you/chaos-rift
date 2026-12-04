namespace PoC.Engine;

// 3.0 expansion, test groups 30-31: summon conditions / Special Summon, Standby / End Phase triggers.
public static partial class Scripts
{
    /// "Must be Special Summoned (from your hand) by banishing <these> from your GY" (each group: how many, which).
    internal static Script GraveProc(string name, bool onlyWay, params (int n, Func<Card, bool> f, string what)[] need)
    {
        var s = S(name);
        s.NoNormalSummon = true;
        if (onlyWay) s.SummonOk = (x, by, k) => by == x.Self;
        bool Can(Ctx x)
        {
            var used = new HashSet<Card>();
            foreach (var (n, f, _) in need) { var l = x.My.Grave.Where(c => c.Data.IsMonster && f(c) && !used.Contains(c)).Take(n).ToList(); if (l.Count < n) return false; foreach (var c in l) used.Add(c); }
            return true;
        }
        s.ProcCan = x => x.Self.Loc == Loc.Hand && Can(x);
        s.Proc = async x =>
        {
            var used = new List<Card>();
            foreach (var (n, f, what) in need) used.AddRange(await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && f(c) && !used.Contains(c)), n, n, $"Banish {n} {what} from your GY"));
            foreach (var c in used) await x.D.Banish(c, x.Self);
            await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
        };
        return s;
    }

    /// "You can discard this card to the GY, then target 1 <kind> monster your opponent controls; take control of it until the End Phase."
    static void HandThief(string name, Func<Ctx, Card, bool> ok)
    {
        var s = S(name);
        s.FromHand = true;
        s.Can = x => x.Self.Loc == Loc.Hand && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.OppMonsters().FaceUp().Where(m => ok(x, m))).Any();
        s.Cost = async x => { await x.D.Discard(x.Me, new[] { x.Self }, x.Self); await x.Target(x.OppMonsters().FaceUp().Where(m => ok(x, m)), "Take control of which monster?"); };
        s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t && t.Controller == x.Opp) await BorrowUntilEnd(x, t); };
    }

    /// Doom Shaman / Il Blud: once per turn Special Summon a <kind> from your hand or either GY; when this leaves, they are destroyed.
    static Script SummonerGemini(string name, string race, bool deckNo = true)
    {
        var s = GeminiCard(name);
        s.OncePerTurn = true;
        IEnumerable<Card> From(Ctx x) => x.My.Hand.Concat(x.My.Grave).Concat(x.Their.Grave).Where(c => c.Data.IsMonster && c.Data.Race == race && x.D.CanSpecialSummon(c, x.Me, by: x.Self));
        s.Can = x => GeminiOn(x) && x.D.FreeMonsterZones(x.Me) > 0 && From(x).Any();
        s.Run = async x =>
        {
            if (await x.Pick(From(x), $"Special Summon which {race}?") is not { } c || !await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self)) return;
            int i = 0; while (x.D.Flags.ContainsKey($"sg{x.Self.Uid}:{i}")) i++;
            x.D.Flags[$"sg{x.Self.Uid}:{i}"] = c.Uid + 1;
        };
        s.On = async (x, e) =>
        {
            if (!e.Is(EvKind.LeftField, x.Self)) return;
            var l = new List<Card>();
            for (int i = 0; x.D.Flags.TryGetValue($"sg{x.Self.Uid}:{i}", out var u); i++) { x.D.Flags.Remove($"sg{x.Self.Uid}:{i}"); var m = x.D.CardByUid(u - 1); if (m.Loc == Loc.Monster && m.Data.Race == race) l.Add(m); }
            await x.D.Destroy(l, x.Self);
        };
        return s;
    }

    static void CardsPX11(CardDb db)
    {
        // ---------------------------------------------------------------- 30 summon conditions / Special Summon
        S("King Tiger Wanghu").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && (SummonKind)e.Arg != SummonKind.Flip && Up(x) && e.Card is { Loc: Loc.Monster, FaceUp: true } m && x.Atk(m) <= 1400) await x.D.Destroy(m, x.Self);
        };
        {
            var s = SpiritLike("Dark Dust Spirit");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if ((e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) || e.Is(EvKind.Flipped, x.Self)) await x.D.Destroy(x.D.FaceUpMonsters.Where(m => m != x.Self).ToList(), x.Self);
            };
        }
        OnSummon("Vampiric Orchis", async x => { if (x.My.Hand.Any(c => c.Name == "Des Dendle")) await SummonPick(x, x.My.Hand.Where(c => c.Name == "Des Dendle"), "Special Summon Des Dendle? (optional)", optional: true); }, normalOnly: true);
        {
            var s = SpiritLike("Tsukuyomi");
            var on = s.On;
            s.On = async (x, e) =>
            {
                if (on != null) await on(x, e);
                if (((e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) || e.Is(EvKind.Flipped, x.Self)) && x.Targetable(x.D.FaceUpMonsters.Where(m => !m.IsToken)).Any())
                    if (await x.Pick(x.Targetable(x.D.FaceUpMonsters.Where(m => !m.IsToken)), "Tsukuyomi: set which monster face-down?") is { } t) await x.D.SetFaceDown(t);
            };
        }
        S("Fear from the Dark").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From is Loc.Hand or Loc.Deck && e.Other?.Controller == x.Opp && x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            if (e.Kind == EvKind.Discarded && e.Cards?.Contains(x.Self) == true && !e.Cost && e.Other?.Controller == x.Opp && x.Self.Loc == Loc.Grave && x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
        };
        {
            var s = GraveProc("Chaos Sorcerer", false, (1, c => c.Data.Attribute == "LIGHT", "LIGHT monster"), (1, c => c.Data.Attribute == "DARK", "DARK monster"));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Targetable(x.D.FaceUpMonsters).Any();
            s.Cost = async x => { x.Self.Vars["noatk"] = x.D.Turn; await x.Target(x.D.FaceUpMonsters, "Banish which face-up monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Banish(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
        }
        S("Sacred Crane").On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg != (int)SummonKind.Normal && e.Arg != (int)SummonKind.Tribute && e.Arg != (int)SummonKind.Flip) await x.D.Draw(x.Me, 1); };
        OnSummon("Don Turtle", async x =>
        {
            while (x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(c => c.Name == "Don Turtle"))
                if (!await SummonPick(x, x.My.Hand.Where(c => c.Name == "Don Turtle"), "Special Summon a Don Turtle? (pick none to stop)", optional: true)) break;
        }, normalOnly: true, includeFlip: true);
        {
            var s = S("The Agent of Creation - Venus");
            s.Can = x => Up(x) && x.My.Lp > 500 && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Concat(x.My.Deck).Any(c => c.Name == "Mystical Shine Ball");
            s.Cost = async x => x.D.Pay(x.Me, 500, x.Self);
            s.Run = async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Mystical Shine Ball"), "Special Summon Mystical Shine Ball"); x.D.Shuffle(x.Me); };
        }
        {
            var s = S("Theinen the Great Sphinx");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Destroyed && e.Card is { } c && c.Owner == x.Me && c.Name is "Andro Sphinx" or "Sphinx Teleia" && e.From == Loc.Monster) x.D.Flags[$"sphinx{c.Name}{x.Me}"] = x.D.Seq;
                if (x.Self.Loc is Loc.Hand or Loc.Deck && x.D.Flags.GetValueOrDefault($"sphinxAndro Sphinx{x.Me}") is var a && a > 0 && a == x.D.Flags.GetValueOrDefault($"sphinxSphinx Teleia{x.Me}")
                    && x.My.Lp > 500 && x.D.FreeMonsterZones(x.Me) > 0 && x.D.Flags.GetValueOrDefault($"theinen{x.Me}") != a)
                {
                    x.D.Flags[$"theinen{x.Me}"] = a;
                    if (await x.Ask("Both Sphinxes fell together: pay 500 LP to Special Summon Theinen the Great Sphinx?")) { x.D.Pay(x.Me, 500, x.Self); bool deck = x.Self.Loc == Loc.Deck; await x.D.SpecialSummon(x.Self, x.Me, false, by: x.Self); if (deck) x.D.Shuffle(x.Me); }
                }
                if (e.Is(EvKind.Summoned, x.Self) && x.My.Lp > 500 && await x.Ask("Theinen: pay 500 LP for +3000 ATK this turn?")) { x.D.Pay(x.Me, 500, x.Self); x.D.Boost(x.Self, 3000); }
            };
            s.AlwaysActive = true;
            s.Note = "Its Summon is offered right after both Sphinxes are destroyed together (it reacts from the hand; from the Deck when it can).";
        }
        S("Peten the Dark Clown").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Concat(x.My.Deck).Any(c => c.Name == "Peten the Dark Clown") && await x.Ask("Banish Peten the Dark Clown to Special Summon another from your hand or Deck?"))
            { await x.D.Banish(x.Self, x.Self); await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Peten the Dark Clown"), "Special Summon which Peten?"); x.D.Shuffle(x.Me); }
        };
        S("D.D. Survivor").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Banished && e.Card == x.Self && e.From == Loc.Monster && x.D.Flags.GetValueOrDefault($"ddsup{x.Self.Uid}") == 1) x.D.Flags[$"dds{x.Self.Uid}"] = x.D.Turn;
            if (x.Self.Loc == Loc.Monster) x.D.Flags[$"ddsup{x.Self.Uid}"] = x.Self.FaceUp && x.Self.Controller == x.Self.Owner ? 1 : 0;
            if (e.Kind == EvKind.EndPhase && x.Self.Loc == Loc.Banished && x.D.Flags.GetValueOrDefault($"dds{x.Self.Uid}") == x.D.Turn && x.D.FreeMonsterZones(x.Self.Owner) > 0)
            { x.D.Flags.Remove($"dds{x.Self.Uid}"); await x.D.SpecialSummon(x.Self, x.Self.Owner, await x.D.ChoosePosition(x.Self.Owner, x.Self), by: x.Self); }
        };
        {
            var s = S("D.D.M. - Different Dimension Master");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsSpell) && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Banished.Any(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Me, by: x.Self));
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsSpell), 1, 1, "Discard 1 Spell Card"), x.Self);
            s.Run = async x => await SummonPick(x, x.My.Banished.Where(c => c.Data.IsMonster), "Special Summon which banished monster?");
        }
        S("Sillva, Warlord of Dark World").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Discarded || e.Cards?.Contains(x.Self) != true || e.Cost || x.Self.Loc != Loc.Grave || e.Other == null || x.D.FreeMonsterZones(x.Me) == 0) return;
            if (!await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) return;
            if (e.Other.Controller == x.Opp && x.Their.Hand.Count > 0)
                foreach (var c in await x.D.Pick(x.Opp, x.Their.Hand, Math.Min(2, x.Their.Hand.Count), Math.Min(2, x.Their.Hand.Count), "Return 2 cards from your hand to the bottom of your Deck", x.Self)) await x.D.ToDeck(c, top: false);
        };
        S("Goldd, Wu-Lord of Dark World").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Discarded || e.Cards?.Contains(x.Self) != true || e.Cost || x.Self.Loc != Loc.Grave || e.Other?.Controller != x.Opp || x.D.FreeMonsterZones(x.Me) == 0) return;
            if (!await x.Ask("Goldd: Special Summon it from the GY (and destroy up to 2 opponent's cards)?")) return;
            var t = await x.PickN(x.Targetable(x.Their.FieldCards), 0, 2, "Target up to 2 cards your opponent controls");
            if (await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) await x.D.Destroy(t.Where(c => c.OnField).ToList(), x.Self);
        };
        {
            var s = S("Anteatereatingant");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.SpellsOnField.Count() >= 2;
            s.Proc = async x => { foreach (var c in await x.PickN(x.My.SpellsOnField, 2, 2, "Send 2 Spell/Trap Cards you control to the GY")) await x.D.ToGrave(c, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
            s.Can = x => Up(x) && x.Spells(x.Opp).Any();
            s.Run = async x => { x.Self.Vars["noatk"] = x.D.Turn; if (await x.Pick(x.Spells(x.Opp), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
        }
        foreach (var (name, heal) in new[] { ("Princess Pikeru", true), ("Princess Curran", false) })
        {
            var s = S(name);
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by?.Name == "Trial of the Princesses";
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Standby || e.Player != x.Me || !Up(x)) return;
                if (heal) await x.D.Gain(x.Me, 800 * x.MyMonsters().Count(), x.Self); else await x.D.Damage(x.Opp, 600 * x.OppMonsters().Count(), x.Self);
            };
        }
        S("Voltanis the Adjudicator").AddFx(f =>
        {
            f.Label = "Tribute all: Special Summon"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => x.Self.Loc == Loc.Hand && x.Ev is { Kind: EvKind.Resolved, Link: { } l } && l.Player == x.Me && l.Card.Data.IsTrap && l.Card.Data.Is("Counter") && x.MyMonsters().Any() && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self, ignoreZones: true);
            f.Cost = async x => { x.N = x.MyMonsters().Count(m => m.FaceUp && x.IsRace(m, "Fairy")); foreach (var m in x.MyMonsters().ToList()) await x.D.Tribute(m, x.Self); };
            f.Run = async x =>
            {
                if (x.Self.Loc != Loc.Hand || !await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) return;
                if (x.N > 0) await x.D.Destroy(await x.PickN(x.Their.FieldCards, 0, x.N, $"Destroy up to {x.N} opponent's cards"), x.Self);
            };
        });
        foreach (var (name, attr) in new[] { ("Barrier Statue of the Heavens", "LIGHT"), ("Barrier Statue of the Stormwinds", "WIND"), ("Barrier Statue of the Torrent", "WATER"), ("Barrier Statue of the Drought", "EARTH"), ("Barrier Statue of the Inferno", "FIRE"), ("Barrier Statue of the Abyss", "DARK") })
            S(name).Forbid = (x, q, c) => q == Q.SpecialSummon && Up(x) && c != null && (c.Loc == Loc.Monster ? x.D.Attr(c) : (c.AsMonster ?? c.Data).Attribute) != attr;
        {
            var s = OnSummon("Flame Ogre", x => x.D.Draw(x.Me, 1), normalOnly: true);
            s.SummonOk = (x, by, k) => false;
        }
        {
            var s = S("Vanity's Fiend");
            s.SummonOk = (x, by, k) => false;
            s.Forbid = (x, q, c) => q == Q.SpecialSummon && Up(x);
        }
        S("White-Horned Dragon").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg == (int)SummonKind.Flip || !x.Their.Grave.Any(c => c.Data.IsSpell)) return;
            var l = await x.PickN(x.Targetable(x.Their.Grave.Where(c => c.Data.IsSpell)), 0, 5, "Banish up to 5 Spells from your opponent's GY");
            foreach (var c in l) await x.D.Banish(c, x.Self);
            if (Up(x)) Gain(x.D, x.Self, 300 * l.Count(c => c.Loc == Loc.Banished));
        };
        S("Elemental HERO Stratos").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg == (int)SummonKind.Flip) return;
            int heroes = x.MyMonsters().Count(m => m != x.Self && m.FaceUp && NameOf(m).Contains("HERO"));
            int k = await x.D.ChooseText(x.Me, "Elemental HERO Stratos", new[] { $"Destroy up to {heroes} Spells/Traps", "Add a HERO from your Deck", "Nothing" }, x.Self);
            if (k == 0 && heroes > 0) await x.D.Destroy(await x.PickN(x.AllSpells(), 0, heroes, "Destroy which Spells/Traps?"), x.Self);
            if (k == 1) await x.Search(c => c.Data.IsMonster && c.Name.Contains("HERO"), "Add which HERO?", optional: true);
        };
        {
            var s = GraveProc("Sky Scourge Norleras", true, (1, c => c.Data.Attribute == "LIGHT" && c.Data.Race == "Fairy", "LIGHT Fairy"), (3, c => c.Data.Attribute == "DARK" && c.Data.Race == "Fiend", "DARK Fiends"));
            s.Can = x => Up(x) && x.My.Lp > 1000;
            s.Cost = async x => x.D.Pay(x.Me, 1000, x.Self);
            s.Run = async x =>
            {
                foreach (var c in x.D.FieldCards.Concat(x.My.Hand).Concat(x.Their.Hand).ToList()) await x.D.ToGrave(c, x.Self);
                await x.D.Draw(x.Me, 1);
            };
        }
        {
            var s = GraveProc("Sky Scourge Enrise", true, (3, c => c.Data.Attribute == "LIGHT" && c.Data.Race == "Fairy", "LIGHT Fairies"), (1, c => c.Data.Attribute == "DARK" && c.Data.Race == "Fiend", "DARK Fiend"));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.FaceUpMonsters.Any();
            s.Run = async x => { x.Self.Vars["noatk"] = x.D.Turn; if (await x.Pick(x.D.FaceUpMonsters, "Banish which face-up monster?") is { } t) await x.D.Banish(t, x.Self); };
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.Var("noatk") == x.D.Turn;
        }
        {
            var s = S("Diabolos, King of the Abyss");
            s.SummonOk = (x, by, k) => false;
            s.TributeOk = (x, t) => x.IsAttr(t, "DARK") || t.Data.Attribute == "DARK";
            s.Forbid = (x, q, c) => q == Q.Tribute && c == x.Self && Up(x) && x.D.Chain.Count > 0;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.DrawPhase || e.Player != x.Opp || !Up(x) || x.Their.Deck.Count == 0) return;
                var top = x.Their.Deck[0];
                x.D.Reveal(x.Me, top);
                if (await x.D.ChooseText(x.Me, $"Diabolos: {top.Name} stays on top, or goes to the bottom?", new[] { "Top", "Bottom" }, x.Self) == 1) { x.Their.Deck.RemoveAt(0); x.Their.Deck.Add(top); }
            };
        }
        SummonerGemini("Il Blud", "Zombie");
        SummonerGemini("Doom Shaman", "Fiend");
        {
            var s = GraveProc("Desert Twister", false, (2, c => c.Data.Attribute == "WIND", "WIND monsters"), (1, c => c.Data.Attribute == "EARTH", "EARTH monster"));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Targetable(x.AllSpells()).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.AllSpells(), "Destroy which Spell/Trap?"); };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = GraveProc("Frost and Flame Dragon", true, (1, c => c.Data.Attribute == "FIRE", "FIRE monster"), (2, c => c.Data.Attribute == "WATER", "WATER monsters"));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Targetable(x.AllMonsters()).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Felgrand Dragon");
            s.SummonOk = (x, by, k) => x.Self.Loc == Loc.Grave && x.D.Flags.GetValueOrDefault($"felfield{x.Self.Uid}") == 1;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self) x.D.Flags[$"felfield{x.Self.Uid}"] = e.From == Loc.Monster ? 1 : 0;
                if (e.Is(EvKind.Summoned, x.Self) && x.My.Grave.Any(c => c.Data.IsMonster) && await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster)), "Felgrand Dragon: gain ATK from which monster's Level?") is { } t)
                    Gain(x.D, x.Self, 200 * t.Data.Level);
            };
        }
        S("Witch Doctor of Sparta").On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.From == Loc.Deck && Up(x) && x.Self.Var("sparta") != x.D.Seq) { x.Self.Vars["sparta"] = x.D.Seq; await x.D.Damage(x.Opp, 500, x.Self); } };
        {
            var s = S("Dark Grepher");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Hand.Any(c => c != x.Self && c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Level >= 5);
            s.Proc = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self && c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Level >= 5), 1, 1, "Discard a Level 5+ DARK monster"), x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK") && x.My.Deck.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK");
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), 1, 1, "Discard 1 DARK monster"), x.Self);
            s.Run = async x => { if (await x.Pick(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Send which DARK monster from your Deck to the GY?") is { } c) { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Me); } };
        }
        S("Field-Commander Rahz").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg == (int)SummonKind.Flip) return;
            if (await x.Pick(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Warrior" && c.Data.Level <= 4 && c.Name != "Field-Commander Rahz"), "Put which Warrior on top of your Deck?") is { } c) { x.D.Shuffle(x.Me); ToTop(x.My, c); }
        };
        {
            var s = GeminiCard("Gigaplant");
            s.OncePerTurn = true;
            IEnumerable<Card> From(Ctx x) => x.My.Hand.Concat(x.My.Grave).Where(c => c.Data.IsMonster && c.Data.Race is "Insect" or "Plant" && x.D.CanSpecialSummon(c, x.Me, by: x.Self));
            s.Can = x => GeminiOn(x) && x.D.FreeMonsterZones(x.Me) > 0 && From(x).Any();
            s.Run = async x => await SummonPick(x, From(x), "Special Summon which Insect or Plant?");
        }
        {
            var s = S("The Immortal Bushi");
            s.Forbid = (x, q, c) => q == Q.Tribute && c == x.Self && Up(x) && x.D.Chain.Count > 0;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Standby && e.Player == x.Me && x.InGrave() && !x.MyMonsters().Any() && x.My.Grave.Where(c => c.Data.IsMonster).All(c => c.Data.Race == "Warrior") && await x.Ask("The Immortal Bushi: Special Summon it from the GY?"))
                    await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            s.Note = "It can't be Tributed by card effects; any Tribute Summon may still use it (the Warrior-only part is not applied).";
        }
        S("Dark Horus").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Resolved && e.Link is { IsCardActivation: true } l && l.Card.Data.IsSpell && x.D.TurnPlayer == x.Opp && x.D.Phase is Phase.Main1 or Phase.Main2 && Up(x) && Hopt(x) && x.D.FreeMonsterZones(x.Me) > 0
                && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Level == 4)).Any()
                && await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Level == 4)), "Dark Horus: Special Summon which DARK monster? (optional)", optional: true) is { } c)
            { UseHopt(x); await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); }
        };
        {
            var s = S("The Dark Creator");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && !x.MyMonsters().Any() && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "DARK") >= 5;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "DARK") >= 2;
            s.Cost = async x =>
            {
                if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Banish which DARK monster?") is { } b) await x.D.Banish(b, x.Self);
                await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Special Summon which DARK monster?");
            };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); };
        }
        {
            var s = S("Dark Armed Dragon");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "DARK") == 3;
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.Can = x => Up(x) && x.My.Grave.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK") && x.Targetable(x.D.FieldCards).Any();
            s.Cost = async x =>
            {
                if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Banish which DARK monster?") is { } b) await x.D.Banish(b, x.Self);
                await x.Target(x.D.FieldCards, "Destroy which card?");
            };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Guardian of Order");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Count(m => m.FaceUp && x.IsAttr(m, "LIGHT")) >= 2 && !x.MyMonsters().Any(m => NameOf(m) == "Guardian of Order");
            s.Proc = async x => await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            s.NormalSummonOk = x => !x.MyMonsters().Any(m => NameOf(m) == "Guardian of Order");
        }
        {
            var s = OnSummon("Batteryman Charger", async x =>
            {
                var l = x.My.Hand.Concat(x.My.Deck).Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && c.Name != "Batteryman Charger").ToList();
                if (l.Count > 0) { await SummonPick(x, l, "Special Summon a Batteryman? (optional)", optional: true); x.D.Shuffle(x.Me); }
            }, normalOnly: true);
            s.Stats = (x, c, st) => { if (c == x.Self) { int n = 300 * x.MyMonsters().Count(m => m.FaceUp && x.IsRace(m, "Thunder")); st.Add(n, n); } };
        }
        {
            var s = GraveProc("Batteryman Industrial Strength", true, (2, c => c.Name.Contains("Batteryman"), "Batteryman monsters"));
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Grave.Any(c => c.Data.IsMonster && c.Data.Race == "Thunder") && x.AllMonsters().Any() && x.AllSpells().Any();
            s.Cost = async x => { if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Thunder"), "Banish which Thunder monster?") is { } b) await x.D.Banish(b, x.Self); };
            s.Run = async x =>
            {
                var m = await x.Pick(x.AllMonsters(), "Destroy which monster?");
                var st = await x.Pick(x.AllSpells(), "Destroy which Spell/Trap?");
                await x.D.Destroy(new[] { m, st }.Where(c => c != null).Cast<Card>().ToList(), x.Self);
            };
        }
        {
            var s = S("Kuraz the Light Monarch");
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.SummonTurn == x.D.Turn;
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) || e.Arg == (int)SummonKind.Flip) return;
                var l = await x.PickN(x.Targetable(x.D.FieldCards.Where(c => c != x.Self)), 0, 2, "Kuraz: destroy up to 2 cards");
                var owners = l.Select(c => c.Controller).ToList();
                await x.D.Destroy(l, x.Self);
                foreach (var p in new[] { x.Me, x.Opp })
                {
                    int n = l.Where((c, i) => owners[i] == p && c.Loc != Loc.Monster && c.Loc != Loc.Spell).Count();
                    if (n > 0 && await x.D.YesNo(p, $"Kuraz: draw {n} card(s)?", x.Self)) await x.D.Draw(p, n);
                }
            };
        }
        {
            var s = S("Mezuki");
            s.FromGrave = true;
            s.Can = x => x.InGrave() && x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c != x.Self && c.Data.IsMonster && c.Data.Race == "Zombie")).Any();
            s.Cost = async x => { await x.D.Banish(x.Self, x.Self); await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Zombie"), "Special Summon which Zombie?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); };
        }
        {
            var s = S("Evil Dragon Ananta");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Concat(x.My.Grave).Any(c => c.Data.IsMonster && (c.Loc == Loc.Monster ? x.IsRace(c, "Reptile") : c.Data.Race == "Reptile"));
            s.Proc = async x =>
            {
                var l = x.MyMonsters().Where(c => x.IsRace(c, "Reptile")).Concat(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Reptile")).ToList();
                foreach (var c in l) await x.D.Banish(c, x.Self);
                if (await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) x.Self.Vars["ananta"] = l.Count;
            };
            s.Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = st.BaseDef = 600 * x.Self.Var("ananta"); };
            s.On = async (x, e) => { if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x) && await x.Pick(x.D.FieldCards, "Evil Dragon Ananta: destroy which card?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Athena");
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Card is { } m && m != x.Self && Up(x) && x.IsRace(m, "Fairy")) await x.D.Damage(x.Opp, 600, x.Self); };
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Fairy")) && x.My.Grave.Any(c => c.Data.IsMonster && c.Data.Race == "Fairy" && c.Name != "Athena");
            s.Cost = async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => m != x.Self && m.FaceUp && x.IsRace(m, "Fairy")), "Send which Fairy to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
                await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Fairy" && c.Name != "Athena"), "Special Summon which Fairy?");
            };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); };
        }
        S("Dragonic Knight").AddFx(f =>
        {
            f.Label = "Special Summon (send the targeted cards)"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => x.Self.Loc == Loc.Hand && x.Ev is { Kind: EvKind.Activated, Link: { } l } && l.Player == x.Opp && l.Card.Data.IsMonster && l.X.T.Any(t => t.Controller == x.Me && t.OnField)
                && l.Card.Data.Desc.Contains("destroy", StringComparison.OrdinalIgnoreCase) && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self, ignoreZones: true);
            f.Cost = async x => { foreach (var t in x.Ev!.Link!.X.T.Where(t => t.Controller == x.Me && t.OnField).ToList()) await x.D.ToGrave(t, x.Self); };
            f.Run = async x => { if (x.Self.Loc == Loc.Hand) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
        });

        // ---------------------------------------------------------------- 31 Standby / End Phase triggers
        {
            var s = S("A Man with Wdjat");
            async Flow Peek(Ctx x) { if (await x.Pick(x.Spells(x.Opp).Where(c => !c.FaceUp).Concat(x.OppMonsters().Where(m => !m.FaceUp)), "Look at which Set card?") is { } c) x.D.Reveal(x.Me, c); }
            s.On = async (x, e) =>
            {
                if ((e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) || (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x))) await Peek(x);
            };
        }
        {
            var s = S("Sasuke Samurai 2");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.Phase is Phase.Main1 or Phase.Main2 && x.My.Lp > 800;
            s.Cost = async x => x.D.Pay(x.Me, 800, x.Self);
            s.Run = async x => { int turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && !c.Data.IsMonster); };
        }
        S("Coach Goblin").On = async (x, e) =>
        {
            if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x) && Hopt(x) && x.My.Hand.Any(c => c.Data.IsNormalMonster)
                && await x.Pick(x.My.Hand.Where(c => c.Data.IsNormalMonster), "Coach Goblin: put a Normal Monster on the bottom of your Deck to draw 1? (optional)", optional: true) is { } c)
            { UseHopt(x); await x.D.ToDeck(c, top: false); await x.D.Draw(x.Me, 1); }
        };
        S("Cyber Archfiend").On = async (x, e) =>
        {
            if (e.Kind == EvKind.DrawPhase && e.Player == x.Me && Up(x) && x.My.Hand.Count == 0) await x.D.Draw(x.Me, 1);
            if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x) && x.My.Hand.Count > 0) await x.D.Destroy(x.Self, x.Self);
        };
        S("Malice Ascendant").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Opp && x.InGrave() && x.My.Grave.First(c => c.Name == "Malice Ascendant") == x.Self)
                foreach (var c in x.Their.Deck.Take(x.My.Grave.Count(c => c.Name == "Malice Ascendant")).ToList()) await x.D.ToGrave(c, x.Self);
        };
        foreach (var (name, dmg) in new[] { ("Majestic Mech - Ohka", 0), ("Mist Archfiend", 1000) })
        {
            var s = S(name);
            s.TributesNeeded = x => 0;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Normal) x.Self.Vars["notribute"] = 1;
                if (e.Kind == EvKind.EndPhase && Up(x) && x.Self.Var("notribute") == 1)
                {
                    if (dmg > 0) { await x.D.Destroy(x.Self, x.Self); if (x.Self.Loc != Loc.Monster) await x.D.Damage(x.Me, dmg, x.Self); }
                    else await x.D.ToGrave(x.Self, x.Self);
                }
            };
            s.Note = "Always Normal Summoned without Tributes (its no-Tribute way), so its End Phase effect always applies.";
        }
        S("Flying Saucer Muusik'i").On = (x, e) => DrawInstead(x, e, c => c.Name.Contains("Alien"), "an Alien card");
        HandThief("Electric Virus", (x, m) => x.IsRace(m, "Machine") || x.IsRace(m, "Dragon"));
        HandThief("Puppet Plant", (x, m) => x.IsRace(m, "Warrior") || x.IsRace(m, "Spellcaster"));
        HandThief("Marionette Mite", (x, m) => x.IsRace(m, "Fiend") || x.IsRace(m, "Zombie"));
        S("Golden Ladybug").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.Loc == Loc.Hand && Hopt(x) && await x.Ask("Golden Ladybug: reveal it to gain 500 LP?"))
            { UseHopt(x); x.D.Reveal(x.Opp, x.Self); await x.D.Gain(x.Me, 500, x.Self); }
        };
        S("Elemental HERO Woodsman").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x) && x.My.Deck.Concat(x.My.Grave).Any(c => c.Name == "Polymerization")
                && await x.Pick(x.My.Deck.Concat(x.My.Grave).Where(c => c.Name == "Polymerization"), "Add Polymerization to your hand? (optional)", optional: true) is { } c)
            { bool deck = c.Loc == Loc.Deck; await x.D.ToHand(c, x.Self); if (deck) x.D.Shuffle(x.Me); }
        };
        S("Elemental HERO Lady Heat").On = async (x, e) => { if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x)) await x.D.Damage(x.Opp, 200 * x.MyMonsters().Count(m => m.FaceUp && NameOf(m).Contains("Elemental HERO")), x.Self); };
        S("Elemental HERO Ocean").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x) && x.Targetable(x.MyMonsters().Concat(x.My.Grave).Where(c => c.Data.IsMonster && NameOf(c).Contains("HERO"))).Any()
                && await x.Pick(x.Targetable(x.MyMonsters().Concat(x.My.Grave).Where(c => c.Data.IsMonster && NameOf(c).Contains("HERO"))), "Return which HERO to your hand? (optional)", optional: true) is { } c) await x.D.ToHand(c, x.Self);
        };
    }
}
