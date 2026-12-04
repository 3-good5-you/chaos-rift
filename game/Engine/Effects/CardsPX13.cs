namespace PoC.Engine;

// 3.0 expansion, test groups 34-36: negation (Counter Traps etc.), Special Summon Spells/Traps, Graveyard / banish.
public static partial class Scripts
{
    static bool IsSpecial(Ev e) => e.Kind == EvKind.Summoned && e.Arg is not ((int)SummonKind.Normal or (int)SummonKind.Tribute or (int)SummonKind.Flip);
    static bool BurnsMe(Ctx x, Link l) => l.Player == x.Opp && System.Text.RegularExpressions.Regex.IsMatch(l.Card.Data.Desc, @"inflict \d* ?damage|damage to your opponent|inflict damage", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static bool Destroys1ST(string desc) => System.Text.RegularExpressions.Regex.IsMatch(desc, @"destroy (1|one|that) (spell|trap|spell/trap|spell or trap)|target 1 (spell|trap|spell/trap|spell or trap)[^.]*; destroy", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static bool DestroysMonster(string desc) => System.Text.RegularExpressions.Regex.IsMatch(desc, @"destroy[^.]*monster|monster[^.]*; destroy", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static bool CanNormalSummonData(CardData d) => d.IsMonster && !d.IsFusion && !d.IsRitual && !(Get(d)?.NoNormalSummon ?? false) && !d.Desc.Contains("Cannot be Normal Summoned", StringComparison.OrdinalIgnoreCase);

    /// Talisman of Trap / Spell Sealing: needs a face-up Sealmaster Meisei; seals Traps (Spells); leaves with Meisei.
    static void Talisman(string name, bool traps)
    {
        var s = Spell(name, async x => { x.Self.Vars["stay"] = 1; }, x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Sealmaster Meisei"));
        bool Kind(Card c) => traps ? c.Data.IsTrap : c.Data.IsSpell;
        s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && c != null && c != x.Self && !c.Data.IsMonster && Kind(c) && (q == Q.Activate || q == Q.Negate && c.OnField && c.FaceUp);
        s.On = async (x, e) => { if (x.Self.OnField && x.Self.FaceUp && !x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Sealmaster Meisei")) await x.D.Destroy(x.Self, x.Self); };
    }

    /// Reclamation: chain to your own Spell (Trap); whenever that card goes to the GY, it returns to the hand.
    static void Reclamation(string name, bool spells)
    {
        Spell(name, async x =>
        {
            var c = x.Ev!.Link!.Card; var d = x.D;
            d.Watch(int.MaxValue, async e => { if (e.Kind == EvKind.ToGrave && e.Card == c && c.Loc == Loc.Grave) await d.ToHand(c, x.Self); });
        }, x => x.My.Hand.Any(c => c != x.Self) && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Player == x.Me && (spells ? l.Card.Data.IsSpell : l.Card.Data.IsTrap) && l.Card != x.Self,
        async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
    }

    static void CardsPX13(CardDb db)
    {
        // ---------------------------------------------------------------- 34 negation
        {
            var s = Spell("Royal Oppression", async x => { x.Self.Vars["stay"] = 1; });
            s.AddFx(f =>
            {
                f.Label = "Pay 800: negate the Special Summon"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.Self.OnField && x.Self.FaceUp && x.My.Lp > 800 && x.Ev is { } e && IsSpecial(e) && e.Card!.Valid();
                f.Cost = async x => x.D.Pay(x.Me, 800, x.Self);
                f.Run = async x => { if (x.Ev!.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self); };
            });
            s.Note = "Only its controller can use it (either player can, by its text). A negated Summon is played as destroying the monster.";
        }
        Spell("Tutan Mask", async x => await x.D.Negate(x.Ev!.Link!),
            x => AnyActivated(x, l => !l.Card.Data.IsMonster && l.IsCardActivation && l.X.T.Count == 1 && l.X.T[0] is { Loc: Loc.Monster } t && x.IsRace(t, "Zombie")));
        Spell("Curse of Royal", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => !l.Card.Data.IsMonster && l.IsCardActivation && Destroys1ST(l.Card.Data.Desc)));
        Spell("Trap of Board Eraser", async x =>
        {
            int me = x.Me, turn = x.D.Turn; var d = x.D; var l = x.Ev!.Link!;
            d.Flags[$"eraser{me}"] = 1;
            d.Linger(turn, (q, c, p) => q == Q.TakeEffectDamage && p == me && d.Flags.GetValueOrDefault($"eraser{me}") == 1);
            d.Watch(turn, async e => { if (e.Kind == EvKind.Resolved && e.Link == l) d.Flags[$"eraser{me}"] = 0; });
            if (x.Their.Hand.Count > 0 && await x.D.PickOne(x.Opp, x.Their.Hand, "Trap of Board Eraser: discard 1 card", x.Self) is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
        }, x => OppActivated(x, l => BurnsMe(x, l)));
        Spell("Spell Vanishing", async x =>
        {
            var l = x.Ev!.Link!; string name = l.Card.Name;
            await x.D.Negate(l);
            x.D.Reveal(x.Me, x.Their.Hand);
            foreach (var c in x.Their.Hand.Concat(x.Their.Deck).Where(c => c.Name == name).ToList()) await x.D.ToGrave(c, x.Self);
            x.D.Shuffle(x.Opp);
        }, x => OppActivated(x, l => l.Card.Data.IsSpell && l.IsCardActivation) && x.My.Hand.Count(c => c != x.Self) >= 2,
        async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 2, 2, "Discard 2 cards"), x.Self));
        Talisman("Talisman of Trap Sealing", true);
        Talisman("Talisman of Spell Sealing", false);
        Spell("Armor Break", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell && l.Card.Data.Is("Equip")));
        Spell("Triangle Ecstasy Spark", async x =>
        {
            foreach (var m in x.D.FaceUpMonsters.Where(m => NameOf(m) == "Harpie Lady Sisters")) SetAtkThisTurn(x.D, m, 2700);
            int opp = x.Opp, turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && c.Data.IsTrap && c.Controller == opp);
            foreach (var t in x.Spells(x.Opp).Where(c => c.FaceUp && c.Data.IsTrap)) x.D.Flags[$"neg{t.Uid}"] = 1;
        });
        Spell("Spell-Stopping Statute", async x => await x.D.Negate(x.Ev!.Link!), x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell && l.Card.Data.Is("Continuous")));
        Spell("Royal Surrender", async x => await x.D.Negate(x.Ev!.Link!), x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsTrap && l.Card.Data.Is("Continuous")));
        Spell("Goblin Out of the Frying Pan", async x =>
        {
            var l = x.Ev!.Link!;
            await x.D.Negate(l, destroy: false);
            if (l.Card.OnField) await x.D.ToHand(l.Card, x.Self);
        }, x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell) && x.My.Lp > 500, async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Forced Back", async x => { if (x.Ev!.Card!.Valid()) await x.D.ToHand(x.Ev.Card, x.Self); }, x => OppSummoned(x, special: false));
        Spell("Judgment of the Pharaoh", async x =>
        {
            var opts = new List<string>();
            if (x.My.Grave.Any(c => c.Name == "Yu-Jo Friendship")) opts.Add("Yu-Jo Friendship: no Summons or monster effects for your opponent");
            if (x.My.Grave.Any(c => c.Name == "Unity")) opts.Add("Unity: no Spells/Traps for your opponent");
            if (opts.Count == 0) return;
            int opp = x.Opp, turn = x.D.Turn;
            if (opts[await x.D.ChooseText(x.Me, "Judgment of the Pharaoh", opts, x.Self)].StartsWith("Yu-Jo"))
                x.D.Linger(turn, (q, c, p) => (c?.Controller ?? p) == opp && (q is Q.NormalSummon or Q.SetMonster or Q.FlipSummon or Q.SpecialSummon || q == Q.Activate && c != null && c.Data.IsMonster));
            else
            {
                x.D.Linger(turn, (q, c, p) => (c?.Controller ?? p) == opp && c != null && !c.Data.IsMonster && q is Q.Activate or Q.SetSpell);
                foreach (var t in x.Spells(x.Opp)) x.D.Flags[$"neg{t.Uid}"] = 1;
            }
        }, x => x.My.Grave.Any(c => c.Name is "Yu-Jo Friendship" or "Unity"), PayHalf);
        Spell("Vanity's Call", async x => { foreach (var l in x.D.Chain.Where(l => l.Card != x.Self).ToList()) await x.D.Negate(l); }, x => x.D.Chain.Count >= 3, PayHalf);
        Spell("Black Horn of Heaven", async x => { if (x.Ev!.Card!.Valid()) await x.D.Destroy(x.Ev.Card, x.Self); }, x => OppSummoned(x) && IsSpecial(x.Ev!));
        Spell("Pulling the Rug", async x => { var l = x.Ev!.Link!; await x.D.Negate(l, destroy: false); if (l.Card.Loc == Loc.Monster) await x.D.Destroy(l.Card, x.Self); },
            x => OppActivated(x, l => !l.IsCardActivation && l.Card.Data.IsMonster && l.Card.Data.Desc.Contains("Normal Summoned", StringComparison.OrdinalIgnoreCase)));
        Spell("Counter Counter", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.IsCardActivation && l.Card.Data.IsTrap && l.Card.Data.Is("Counter") && l.Card != x.Self));
        Spell("Dark Bribe", async x => { await x.D.Draw(x.Opp, 1); await x.D.Negate(x.Ev!.Link!); }, x => OppActivated(x, l => l.IsCardActivation && !l.Card.Data.IsMonster));
        foreach (var (name, attr) in new[] { ("Light-Imprisoning Mirror", "LIGHT"), ("Shadow-Imprisoning Mirror", "DARK") })
            Spell(name, async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false } l && l.Card.Data.IsMonster && l.Card.Loc is Loc.Monster or Loc.Grave && (l.Card.Loc == Loc.Monster ? x.IsAttr(l.Card, attr) : l.Card.Data.Attribute == attr)
                    && x.Self.OnField && x.Self.FaceUp) await x.D.Negate(l, destroy: false);
            };
        Spell("Energy-Absorbing Monolith", async x =>
        {
            int me = x.Me, turn = x.D.Turn; var d = x.D; var l = x.Ev!.Link!;
            d.Flags[$"monolith{me}"] = 1;
            d.Linger(turn, (q, c, p) => q == Q.TakeEffectDamage && p == me && d.Flags.GetValueOrDefault($"monolith{me}") == 1);
            d.Watch(turn, async e => { if (e.Kind == EvKind.Resolved && e.Link == l) d.Flags[$"monolith{me}"] = 0; });
        }, x => OppActivated(x, l => BurnsMe(x, l))).Note = "It negates the damage; the LP gain is not applied yet.";
        {
            var s = Spell("By Order of the Emperor", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: false } l && l.Card.Data.IsMonster && l.Card.Data.Desc.Contains("Normal Summoned", StringComparison.OrdinalIgnoreCase)
                    && x.Self.OnField && x.Self.FaceUp && await x.Ask($"By Order of the Emperor: negate {l.Card.Name}'s effect?"))
                { await x.D.Negate(l, destroy: false); await x.D.Draw(l.Player, 1); }
            };
        }
        {
            var s = Spell("Summon Limit", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Card is { } m && x.Self.OnField) x.D.Flags[$"sumlim{m.Controller}:{x.D.Turn}"] = x.D.Flags.GetValueOrDefault($"sumlim{m.Controller}:{x.D.Turn}") + 1; };
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SpecialSummon or Q.FlipSummon && x.Self.OnField && x.Self.FaceUp && x.D.Flags.GetValueOrDefault($"sumlim{c?.Controller ?? x.D.QueryPlayer}:{x.D.Turn}") >= 2;
        }
        Spell("Destruction Jammer", async x => await x.D.Negate(x.Ev!.Link!), x => AnyActivated(x, l => l.Card != x.Self && DestroysMonster(l.Card.Data.Desc)) && x.My.Hand.Any(c => c != x.Self),
            async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Scrap-Iron Scarecrow", async x =>
        {
            x.D.AttackNegated = true;
            x.Self.Vars["stay"] = 1;
            x.D.Later(x.D.Turn, Phase.End, async () => { });
            x.Self.FaceUp = false; x.Self.SetTurn = x.D.Turn; x.D.Seq++;
        }, AttackOnMe);

        // ---------------------------------------------------------------- 35 Special Summon Spells/Traps
        Spell("The Puppet Magic of Dark Ruler", async x =>
        {
            var ok = x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Fiend" && SubsetSum(x.MyMonsters().Select(m => x.D.Level(m)), c.Data.Level) && x.D.CanSpecialSummon(c, x.Me, by: x.Self, ignoreZones: true)).ToList();
            if (await x.Pick(ok, "Special Summon which Fiend?") is not { } f) return;
            foreach (var m in await PickLevels(x, x.MyMonsters().ToList(), f.Data.Level, $"Banish monsters with total Level {f.Data.Level}")) await x.D.Banish(m, x.Self);
            await x.D.SpecialSummon(f, x.Me, await x.D.ChoosePosition(x.Me, f), by: x.Self);
        }, x => x.My.Grave.Any(c => c.Data.IsMonster && c.Data.Race == "Fiend" && SubsetSum(x.MyMonsters().Select(m => x.D.Level(m)), c.Data.Level)));
        {
            var s = Spell("Array of Revealing Light", async x => x.Self.Vars["array"] = x.N + 1);
            s.Cost = async x => x.N = await x.D.ChooseText(x.Me, "Declare a Type", HunterRaces, x.Self);
            s.Forbid = (x, q, c) => q == Q.Attack && x.Self.Var("array") > 0 && x.Self.FaceUp && c != null && c.SummonTurn == x.D.Turn && x.D.Race(c) == HunterRaces[x.Self.Var("array") - 1];
        }
        Spell("Reasoning", async x =>
        {
            int lv = 1 + await x.D.ChooseText(x.Opp, "Reasoning: declare a Level", Enumerable.Range(1, 12).Select(i => i.ToString()).ToList(), x.Self);
            var dug = new List<Card>(); Card? hit = null;
            foreach (var c in x.My.Deck.ToList()) { dug.Add(c); if (CanNormalSummonData(c.Data)) { hit = c; break; } }
            x.D.Reveal(x.Opp, dug); x.D.Reveal(x.Me, dug);
            if (hit != null && hit.Data.Level != lv && x.D.FreeMonsterZones(x.Me) > 0) { dug.Remove(hit); await x.D.SpecialSummon(hit, x.Me, await x.D.ChoosePosition(x.Me, hit), by: x.Self); }
            foreach (var c in dug) await x.D.ToGrave(c, x.Self);
        });
        foreach (var (name, race) in new[] { ("Call of the Mummy", "Zombie"), ("Valhalla, Hall of the Fallen", "Fairy") })
        {
            var s = Spell(name, async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => Hopt(x) && !x.MyMonsters().Any() && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Race == race);
            s.IgnRun = async x => { UseHopt(x); if (!x.MyMonsters().Any()) await SummonPick(x, x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Race == race), $"Special Summon which {race}?"); };
        }
        Spell("Formation Union", async x =>
        {
            var unions = x.My.Spells.Where(c => c != null && c.Data.IsMonster && c.Var("union") == 1).Cast<Card>().ToList();
            var free = x.MyMonsters().Where(m => m.FaceUp && m.Data.Desc.Contains("Union")).ToList();
            var opts = new List<string>(); if (free.Count > 0 && x.My.FreeSpellZones > 0) opts.Add("Equip a Union Monster"); if (unions.Count > 0 && x.D.FreeMonsterZones(x.Me) > 0) opts.Add("Unequip a Union Monster");
            if (opts.Count == 0) return;
            if (opts[await x.D.ChooseText(x.Me, "Formation Union", opts, x.Self)].StartsWith("Equip"))
            {
                if (await x.Pick(free, "Equip which Union Monster?") is not { } u || await x.Pick(x.MyMonsters().Where(m => m != u && m.FaceUp), $"Equip {u.Name} to which monster?") is not { } host) return;
                u.ResetFieldState(); if (!x.D.Place(u, x.Me, Loc.Spell)) return;
                await x.D.Equip(u, host); u.Vars["union"] = 1;
            }
            else if (await x.Pick(unions, "Unequip which Union Monster?") is { } u2) await x.D.SpecialSummon(u2, x.Me, false, by: x.Self);
        });
        Spell("Stumbling", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && x.Self.OnField && x.Self.FaceUp && e.Card is { Loc: Loc.Monster, FaceUp: true, Defense: false } m) await x.D.ChangePosition(m, true);
        };
        Spell("Two-Man Cell Battle", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.EndPhase && x.Self.OnField && x.Self.FaceUp && x.D.FreeMonsterZones(e.Player) > 0 && x.D.P(e.Player).Hand.Any(c => c.Data.IsNormalMonster && c.Data.Level == 4)
                && await x.D.PickOne(e.Player, x.D.P(e.Player).Hand.Where(c => c.Data.IsNormalMonster && c.Data.Level == 4), "Two-Man Cell Battle: Special Summon a Level 4 Normal Monster? (optional)", x.Self, optional: true) is { } c)
                await x.D.SpecialSummon(c, e.Player, await x.D.ChoosePosition(e.Player, c), by: x.Self);
        };
        Spell("Battery Charger", async x => await SummonPick(x, x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman")), "Special Summon which Batteryman?"),
            x => x.My.Lp > 500 && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Grave.Any(c => c.Data.IsMonster && c.Name.Contains("Batteryman")), async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Conscription", async x =>
        {
            if (x.Their.Deck.FirstOrDefault() is not { } c) return;
            x.D.Reveal(x.Me, c); x.D.Reveal(x.Opp, c);
            if (CanNormalSummonData(c.Data) && x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            else await x.D.ToHand(c, x.Self);
        });
        Spell("The League of Uniform Nomenclature", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && x.D.Level(m) <= 2), "Select which Normal Monster?") is not { } m) return;
            foreach (var c in x.My.Deck.Where(c => c.Name == m.Name).ToList()) if (x.D.FreeMonsterZones(x.Me) > 0) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self);
            x.D.Shuffle(x.Me);
        }, x => x.MyMonsters().Any(m => m.FaceUp && m.Data.IsNormalMonster && x.D.Level(m) <= 2 && x.My.Deck.Any(c => c.Name == m.Name)));
        Spell("Gateway to Dark World", async x =>
        {
            if (x.T0 is { Loc: Loc.Grave } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self);
            int me = x.Me, turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q is Q.NormalSummon or Q.SpecialSummon && (c?.Controller ?? p) == me);
        }, x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Dark World"))).Any(),
        async x => await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Dark World")), "Special Summon which Dark World monster?"));
        Spell("Crop Circles", async x =>
        {
            var hit = x.My.Deck.Where(c => c.Data.IsMonster && c.Name.Contains("Alien") && c.Data.Level == x.N).ToList();
            if (hit.Count == 0 || !await SummonPick(x, hit, $"Special Summon a Level {x.N} Alien")) await x.D.Damage(x.Me, 2000, x.Self);
            x.D.Shuffle(x.Me);
        }, x => x.MyMonsters().Any(),
        async x => { var l = await x.PickN(x.MyMonsters(), 1, 5, "Send which monsters to the GY?"); x.N = l.Sum(m => x.D.Level(m)); foreach (var m in l) await x.D.ToGrave(m, x.Self); });
        Spell("Miraculous Rebirth", async x => await SummonPick(x, x.D.Players.SelectMany(p => p.Grave).Where(c => c.Data.IsMonster), "Special Summon which monster?"),
            x => x.D.Chain.Count >= 3 && !HasSameNameInChain(x) && x.D.FreeMonsterZones(x.Me) > 0);
        Spell("Dimensional Inversion", async x => { if (x.Ev?.Card is { Loc: Loc.Banished } c) await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self); },
            x => x.Ev is { Kind: EvKind.Banished, Card: { } c } e && c.Owner == x.Me && c.Data.IsMonster && e.Other?.Controller == x.Opp && x.D.FreeMonsterZones(x.Me) > 0);
        Spell("Ancient Rules", async x => await SummonPick(x, x.My.Hand.Where(c => c.Data.IsNormalMonster && c.Data.Level >= 5), "Special Summon which Normal Monster?"),
            x => x.D.FreeMonsterZones(x.Me) > 0 && x.My.Hand.Any(c => c.Data.IsNormalMonster && c.Data.Level >= 5));
        Spell("Crystal Promise", async x => { if (x.T0 is { Loc: Loc.Spell } t) await x.D.SpecialSummon(t, x.Me, await x.D.ChoosePosition(x.Me, t), by: x.Self); },
            x => x.D.FreeMonsterZones(x.Me) > 0 && x.Targetable(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>()).Any(),
            async x => await x.Target(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>(), "Special Summon which Crystal Beast?"));
        Spell("Crystal Abundance", async x =>
        {
            int theirs = x.Their.FieldCards.Count();
            foreach (var c in x.D.FieldCards.ToList()) await x.D.ToGrave(c, x.Self);
            for (int i = 0; i < theirs && x.D.FreeMonsterZones(x.Me) > 0; i++)
                if (!await SummonPick(x, x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast")), "Special Summon which Crystal Beast? (optional)", optional: true)) break;
        }, x => x.My.Spells.Count(c => c != null && c.In("Crystal Beast")) >= 4,
        async x => { foreach (var c in await x.PickN(x.My.Spells.Where(c => c != null && c.In("Crystal Beast")).Cast<Card>(), 4, 4, "Send 4 Crystal Beasts to the GY")) await x.D.ToGrave(c, x.Self); });
        {
            var s = Spell("Cocoon Rebirth", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.MyMonsters().Any(m => m.FaceUp && m.In("Chrysalis") && ChrysalisInto(m) is { } n && x.D.Players.Any(p => p.Grave.Any(c => c.Name == n)));
            s.IgnRun = async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && m.In("Chrysalis")), "Tribute which Chrysalis?") is not { } m || ChrysalisInto(m) is not { } n) return;
                await x.D.Tribute(m, x.Self);
                await SummonPick(x, x.D.Players.SelectMany(p => p.Grave).Where(c => c.Name == n), $"Special Summon {n}");
            };
        }
        Spell("Foolish Revival", async x => { if (await x.Pick(x.Their.Grave.Where(c => c.Data.IsMonster && x.D.CanSpecialSummon(c, x.Opp, by: x.Self)), "Special Summon which monster to your opponent's field?") is { } c) await x.D.SpecialSummon(c, x.Opp, true, by: x.Self); },
            x => x.D.FreeMonsterZones(x.Opp) > 0 && x.Their.Grave.Any(c => c.Data.IsMonster));
        Spell("Fires of Doomsday", async x =>
        {
            for (int i = 0; i < 2 && x.D.FreeMonsterZones(x.Me) > 0; i++) await x.D.SpecialSummon(x.D.MakeToken("Doomsday Token", x.Me, 0, 0, "DARK", "Fiend", 1), x.Me, true, by: x.Self);
            int me = x.Me, turn = x.D.Turn;
            x.D.Linger(turn, (q, c, p) => q is Q.NormalSummon or Q.SpecialSummon && (c?.Controller ?? p) == me);
        }, x => x.D.FreeMonsterZones(x.Me) >= 2);
        Spell("Dark World Grimoire", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Discarded && e.Player == x.Me && e.Other == null && x.D.Phase == Phase.End && x.Self.OnField && x.Self.FaceUp && x.D.FreeMonsterZones(x.Me) > 0
                && e.Cards!.Any(c => c.Data.IsMonster && c.Loc == Loc.Grave))
                await SummonPick(x, e.Cards!.Where(c => c.Data.IsMonster && c.Loc == Loc.Grave), "Dark World Grimoire: Special Summon a discarded monster? (optional)", optional: true);
        };
        Spell("All-Out Attacks", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (IsSpecial(e) && x.Self.OnField && x.Self.FaceUp && e.Card is { Loc: Loc.Monster } m && (m.Defense || !m.FaceUp)) await x.D.ChangePosition(m, false, true);
        };
        Spell("HERO's Bond", async x =>
        {
            for (int i = 0; i < 2 && x.D.FreeMonsterZones(x.Me) > 0; i++) await SummonPick(x, x.My.Hand.Where(c => c.Data.IsMonster && c.Name.Contains("Elemental HERO") && c.Data.Level <= 4), "Special Summon which Elemental HERO?");
        }, x => x.D.FaceUpMonsters.Any(m => NameOf(m).Contains("HERO")) && x.D.FreeMonsterZones(x.Me) >= 2 && x.My.Hand.Count(c => c.Data.IsMonster && c.Name.Contains("Elemental HERO") && c.Data.Level <= 4) >= 2);
        Spell("Rose Bud", async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Elemental HERO Poison Rose"), "Special Summon Elemental HERO Poison Rose"); x.D.Shuffle(x.Me); },
            x => x.MyMonsters().Any(m => NameOf(m) == "Elemental HERO Knospe") && x.My.Hand.Concat(x.My.Deck).Any(c => c.Name == "Elemental HERO Poison Rose"),
            async x => { if (await x.Pick(x.MyMonsters().Where(m => NameOf(m) == "Elemental HERO Knospe"), "Tribute Elemental HERO Knospe") is { } k) await x.D.Tribute(k, x.Self); });

        // ---------------------------------------------------------------- 36 Graveyard / banish
        Spell("Fengsheng Mirror", async x =>
        {
            x.D.Reveal(x.Me, x.Their.Hand);
            if (await x.Pick(x.Their.Hand.Where(c => IsSpirit(c.Data)), "Discard which Spirit monster?") is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
        }, x => x.Their.Hand.Count > 0);
        Spell("Disappear", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.Banish(t, x.Self); }, x => x.Targetable(x.Their.Grave).Any(), async x => await x.Target(x.Their.Grave, "Banish which card?"));
        Spell("Bubble Crash", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp })
            {
                var pl = x.D.P(p); int extra = pl.Hand.Count + pl.FieldCards.Count(c => c != x.Self) - 5;
                if (extra > 0) foreach (var c in await x.D.Pick(p, pl.Hand.Concat(pl.FieldCards.Where(c => c != x.Self)), extra, extra, $"Bubble Crash: send {extra} cards to the GY", x.Self)) await x.D.ToGrave(c, x.Self);
            }
        }, x => x.D.Players.Any(p => p.Hand.Count + p.FieldCards.Count(c => c != x.Self) >= 6));
        Spell("Hidden Spellbook", async x => { foreach (var c in x.T.Where(c => c.Loc == Loc.Grave)) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => x.D.TurnPlayer == x.Me && x.Targetable(x.My.Grave.Where(c => c.Data.IsSpell)).Count() >= 2, async x => await x.Target(x.My.Grave.Where(c => c.Data.IsSpell), "Shuffle which 2 Spells into your Deck?", 2));
        Spell("Ante", async x =>
        {
            var a = x.My.Hand.Count > 0 ? await x.Pick(x.My.Hand.Where(c => c != x.Self), "Ante: reveal which card?") : null;
            var b = x.Their.Hand.Count > 0 ? await x.D.PickOne(x.Opp, x.Their.Hand, "Ante: reveal which card?", x.Self) : null;
            if (a == null || b == null) return;
            x.D.Reveal(x.Opp, a); x.D.Reveal(x.Me, b);
            int la = a.Data.IsMonster ? a.Data.Level : 0, lb = b.Data.IsMonster ? b.Data.Level : 0;
            if (la == lb) return;
            var (lose, p) = la < lb ? (a, x.Me) : (b, x.Opp);
            await x.D.ToGrave(lose, x.Self); await x.D.Damage(p, 1000, x.Self);
        }, x => x.My.Hand.Any(c => c != x.Self) && x.Their.Hand.Count > 0);
        Spell("Arsenal Robber", async x =>
        {
            if (await x.D.PickOne(x.Opp, x.Their.Deck.Where(c => c.Data.IsSpell && c.Data.Is("Equip")), "Arsenal Robber: send 1 Equip Spell from your Deck to the GY", x.Self) is { } c) { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Opp); }
        }, x => x.Their.Deck.Any(c => c.Data.IsSpell && c.Data.Is("Equip")));
        Spell("Ray of Hope", async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT"), 2, 2, "Return 2 LIGHT monsters to your Deck")) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT") >= 2);
        Spell("Altar for Tribute", async x =>
        {
            if (await x.Pick(x.MyMonsters(), "Send which monster to the GY?") is not { } m) return;
            int atk = Math.Max(0, (m.AsMonster ?? m.Data).Atk);
            await x.D.ToGrave(m, x.Self);
            await x.D.Gain(x.Me, atk, x.Self);
        }, x => x.MyMonsters().Any());
        Spell("Blasting the Ruins", async x => await x.D.Damage(x.Opp, 3000, x.Self), x => x.My.Grave.Count >= 30);
        Spell("D.D. Borderline", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.MainStart && x.Self.OnField && x.Self.FaceUp && !x.My.Grave.Any(c => c.Data.IsSpell)) x.D.TurnFlags.Add("nobattle");
        };
        Spell("Soul Reversal", async x => { if (await x.Pick(x.My.Grave.Where(IsFlipMonster), "Return which Flip monster to the top of your Deck?") is { } c) await x.D.ToDeck(c, top: true); }, x => x.My.Grave.Any(IsFlipMonster));
        Spell("Blessings of the Nile", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Discarded && e.Player == x.Me && !e.Cost && e.Other?.Controller == x.Opp && x.Self.OnField && x.Self.FaceUp) await x.D.Gain(x.Me, 1000, x.Self);
        };
        Spell("Serial Spell", async x =>
        {
            var l = x.Ev!.Link!;
            if (l.S.Run != null) await l.S.Run(l.X);
        }, x => x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Player == x.Me && l.Card.Data.IsSpell && l.Card.Data.Is("Normal") && x.My.Hand.Any(c => c != x.Self),
        async x => await x.D.Discard(x.Me, x.My.Hand.Where(c => c != x.Self).ToList(), x.Self)).Note = "It resolves the chained Normal Spell's effect once more (with that Spell's own choices).";
        Spell("Good Goblin Housekeeping", async x =>
        {
            await x.D.Draw(x.Me, 1 + x.My.Grave.Count(c => c.Name == "Good Goblin Housekeeping"));
            if (await x.Pick(x.My.Hand, "Return which card to the bottom of your Deck?") is { } c) await x.D.ToDeck(c, top: false);
        });
        {
            var s = Spell("Grave Lure", async x =>
            {
                if (x.Their.Deck.FirstOrDefault() is not { } c) return;
                x.D.Reveal(x.Me, c); x.D.Reveal(x.Opp, c);
                x.D.Flags[$"lure{c.Uid}"] = 1;
                x.D.Shuffle(x.Opp);
                var d = x.D;
                d.Watch(int.MaxValue, async e => { if (e.Kind == EvKind.Drew && e.Cards?.Contains(c) == true && d.Flags.GetValueOrDefault($"lure{c.Uid}") == 1 && c.Loc == Loc.Hand) { d.Flags.Remove($"lure{c.Uid}"); await d.ToGrave(c, x.Self); } });
            }, x => x.Their.Deck.Count > 0);
        }
        Spell("Double Attack", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.D.Level(m) < x.N), "Which monster attacks twice this turn?") is { } m) { int turn = x.D.Turn; x.D.LingerAllow(turn, (q, c, p) => q == Q.DoubleAttack && c == m); }
        }, x => x.My.Hand.Any(c => c.Data.IsMonster && x.MyMonsters().Any(m => m.FaceUp && x.D.Level(m) < c.Data.Level)),
        async x => { if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && x.MyMonsters().Any(m => m.FaceUp && x.D.Level(m) < c.Data.Level)), "Discard which monster?") is { } c) { x.N = c.Data.Level; await x.D.Discard(x.Me, new[] { c }, x.Self); } });
        Spell("Simultaneous Loss", async x => { foreach (var p in x.D.Players) foreach (var c in p.Deck.Take(1).ToList()) await x.D.ToGrave(c, x.Self); });
        Spell("Next to be Lost", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.My.Deck.Any(c => c.Name == m.Name)), "Select which monster?") is not { } m) return;
            if (x.My.Deck.FirstOrDefault(c => c.Name == m.Name) is { } c) { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Me); }
        }, x => x.MyMonsters().Any(m => m.FaceUp && x.My.Deck.Any(c => c.Name == m.Name)));
        Spell("Success Probability 0%", async x =>
        {
            for (int i = 0; i < 2 && x.Their.Extra.Count > 0; i++) await x.D.ToGrave(x.Their.Extra[x.D.Rng.Int(x.Their.Extra.Count)], x.Self);
        }, x => x.Their.Extra.Count > 0);
        Spell("Crystal Blessing", async x =>
        {
            foreach (var c in x.T.Where(c => c.Loc == Loc.Grave))
                if (x.My.FreeSpellZones > 0 && x.D.Place(c, x.Me, Loc.Spell)) { c.FaceUp = true; x.D.Seq++; }
        }, x => x.My.FreeSpellZones > 0 && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast"))).Any(),
        async x => { var l = x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.In("Crystal Beast"))).ToList(); x.T.AddRange(await x.PickN(l, 1, Math.Min(2, l.Count), "Place which Crystal Beasts?")); });
        Spell("Hard-sellin' Zombie", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card?.Controller == x.Me && x.Self.OnField && x.Self.FaceUp && x.Their.Grave.Any()
                && await x.Pick(x.Their.Grave, "Return which card from your opponent's GY to the bottom of their Deck?") is { } c) await x.D.ToDeck(c, top: false);
        };
        Spell("Volcanic Recharge", async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Volcanic")), 1, 3, "Return up to 3 Volcanic monsters to your Deck")) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => x.My.Grave.Any(c => c.Data.IsMonster && c.Name.Contains("Volcanic")));
        Reclamation("Trap Reclamation", false);
        Reclamation("Spell Reclamation", true);
        {
            var s = Spell("Cry Havoc!", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.D.Phase is Phase.Main1 or Phase.Main2 && x.My.Grave.Any(c => c.Data.IsMonster) && x.My.Hand.Any(c => c.Data.IsNormalMonster);
            s.IgnRun = async x => { if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster), "Banish which monster from your GY?") is { } c) { await x.D.Banish(c, x.Self); x.My.ExtraSummons++; } };
            s.Note = "It gives you 1 more Normal Summon/Set this turn (meant for a Normal Monster; any monster can use it for now).";
        }
        Spell("Transmigration Break", async x => { x.Self.Vars["stay"] = 1; }).Forbid = (x, q, c) => q == Q.GraveToDeck && x.Self.OnField && x.Self.FaceUp;
        Spell("Quick Charger", async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && c.Data.Level <= 4), 2, 2, "Add 2 Batterymen to your hand")) await x.D.ToHand(c, x.Self); },
            x => x.My.Grave.Count(c => c.Data.IsMonster && c.Name.Contains("Batteryman") && c.Data.Level <= 4) >= 2);
    }
}
