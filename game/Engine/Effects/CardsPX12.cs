namespace PoC.Engine;

// 3.0 expansion, test groups 32-33: Tribute or send this card for an effect, other monster effects.
public static partial class Scripts
{
    /// "You can discard this card to the GY; add 1 <name> from your Deck to your hand."
    static Script DiscardSearch(string name, string find, bool grave = false)
    {
        var s = S(name);
        s.FromHand = true;
        IEnumerable<Card> Found(Ctx x) => x.My.Deck.Where(c => c.Name == find && !x.D.Forbidden(Q.Search, c)).Concat(grave && !x.D.NecroLocked(x.Me) ? x.My.Grave.Where(c => c.Name == find) : Enumerable.Empty<Card>());
        s.Can = x => x.Self.Loc == Loc.Hand && x.MaySend(x.Self) && Found(x).Any();
        s.Cost = async x => await x.D.Discard(x.Me, new[] { x.Self }, x.Self);
        s.Run = async x =>
        {
            if (await x.Pick(Found(x), $"Add {find} to your hand") is { } c)
            { bool deck = c.Loc == Loc.Deck; await x.D.ToHand(c, x.Self); if (deck) x.D.Shuffle(x.Me); }
        };
        return s;
    }

    /// "If <Field Spell> is not on the field, destroy this card."
    static void NeedsField(Script s, string field)
    {
        var on = s.On;
        s.On = async (x, e) => { if (on != null) await on(x, e); if (Up(x) && x.D.CountActive(field) == 0 && !x.D.FieldCards.Any(c => c.FaceUp && c.Name == field)) await x.D.Destroy(x.Self, x.Self); };
    }

    /// Cost: Tribute this card (a real Tribute, so "if this card is Tributed" effects see it).
    static Flow TributeSelf(Ctx x) => x.D.Tribute(x.Self, x.Self);

    static bool CounterResolved(Ctx x, Ev e) => CardResolved(x, e) is { } l && l.Card.Data.IsTrap && l.Card.Data.Is("Counter");
    static bool DiscardedByAnEffect(Ctx x, Ev e) => e.Kind == EvKind.Discarded && e.Cards?.Contains(x.Self) == true && !e.Cost && e.Other != null && x.Self.Loc == Loc.Grave;

    static void CardsPX12(CardDb db)
    {
        // ---------------------------------------------------------------- 32 Tribute or send this card
        {
            var s = S("Winged Minion");
            s.Can = x => Up(x) && x.MayTribute() && x.Targetable(x.D.FaceUpMonsters.Where(m => m != x.Self && x.IsRace(m, "Fiend"))).Any();
            s.Cost = async x => { await TributeSelf(x); await x.Target(x.D.FaceUpMonsters.Where(m => x.IsRace(m, "Fiend")), "+700 ATK/DEF to which Fiend?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster, FaceUp: true } t && !x.Spares(t)) Gain(x, t, 700, 700); };
        }
        S("Skull Knight 2").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Tribute && e.Card is { } m && e.Player == x.Me && x.IsRace(m, "Fiend") && x.D.LastTributes.Contains(x.Self) && x.D.FreeMonsterZones(x.Me) > 0)
            { await SummonPick(x, x.My.Deck.Where(c => c.Name is "Skull Knight 2" or "Skull Knight #2"), "Special Summon Skull Knight #2"); x.D.Shuffle(x.Me); }
        };
        {
            var s = S("Exiled Force");
            s.Can = x => Up(x) && x.MayTribute() && x.Targetable(x.AllMonsters().Where(m => m != x.Self)).Any();
            s.Cost = async x => { await TributeSelf(x); await x.Target(x.AllMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Throwstone Unit");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(w => x.IsRace(w, "Warrior") && x.D.FaceUpMonsters.Any(m => m != w && x.Def(m) <= x.Atk(x.Self)));
            s.Cost = async x => { x.N = x.Atk(x.Self); if (await x.Pick(x.D.Tributable(x.Me).Where(m => x.IsRace(m, "Warrior")), "Tribute which Warrior?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { if (await x.Pick(x.D.FaceUpMonsters.Where(m => x.Def(m) <= x.N), "Destroy which face-up monster?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Great Dezard");
            s.On = async (x, e) =>
            {
                if (Killed(x, e)) x.Self.Vars["dezard"] = x.Self.Var("dezard") + 1;
                if (e.Kind == EvKind.Activated && e.Link is { } l && !l.Card.Data.IsMonster && l.X.T.Contains(x.Self) && Up(x) && x.Self.Var("dezard") >= 1) await x.D.Negate(l);
            };
            s.Can = x => Up(x) && x.MayTribute() && x.Self.Var("dezard") >= 2 && x.D.Phase is Phase.Main1 or Phase.Main2 && x.Summonable(x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Fushioh Richie")).Any();
            s.Cost = TributeSelf;
            s.Run = async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Fushioh Richie"), "Special Summon Fushioh Richie"); x.D.Shuffle(x.Me); };
        }
        S("Moisture Creature").On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.Count >= 3) await x.D.Destroy(x.Spells(x.Opp).ToList(), x.Self); };
        S("Moisture Creature").TributeAny = (x, t) => true;
        S("Moisture Creature").TributeMax = 3;
        {
            var s = S("Gravekeeper's Cannonholder");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.In("Gravekeeper's") && NameOf(m) != "Gravekeeper's Cannonholder");
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.In("Gravekeeper's") && NameOf(m) != "Gravekeeper's Cannonholder"), "Tribute which Gravekeeper's?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 700, x.Self);
        }
        S("Zolga").On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.Contains(x.Self)) await x.D.Gain(x.Self.Owner, 2000, x.Self); };
        {
            var s = S("Mazera DeVille");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.D.CountActive("Pandemonium") > 0 && x.MyTributes().Any(m => m.FaceUp && NameOf(m) == "Warrior of Zera");
            s.ProcFrees = true; s.Proc = async x =>
            {
                if (await x.Pick(x.MyTributes().Where(m => m.FaceUp && NameOf(m) == "Warrior of Zera"), "Tribute Warrior of Zera") is not { } z) return;
                await x.D.Tribute(z, x.Self);
                if (!await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self)) return;
                if (x.D.CountActive("Pandemonium", x.Me) > 0) for (int i = 0; i < 3; i++) await RandomDiscard(x, x.Opp);
            };
        }
        {
            var s = S("Man-Thro' Tro'");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.IsNormal() && !m.IsToken);
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.IsNormal() && !m.IsToken), "Tribute which Normal Monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 800, x.Self);
        }
        {
            var s = S("3-Hump Lacooda");
            s.Can = x => Up(x) && x.MyTributes().Count(m => m.FaceUp && NameOf(m) == "3-Hump Lacooda") >= 3 && CanDraw(x, 3);
            s.Cost = async x => { foreach (var t in await x.PickN(x.MyTributes().Where(m => m.FaceUp && NameOf(m) == "3-Hump Lacooda"), 2, 2, "Tribute 2 3-Hump Lacooda")) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Draw(x.Me, 3);
        }
        {
            var s = S("The Agent of Judgment - Saturn");
            s.Can = x => Up(x) && x.MayTribute() && x.D.Phase == Phase.Main1 && x.My.Lp > x.Their.Lp && x.D.CountActive("The Sanctuary in the Sky", x.Me) > 0;
            s.Cost = async x => { x.D.TurnFlags.Add("nobattle"); await TributeSelf(x); };
            s.Run = async x => { if (x.D.CountActive("The Sanctuary in the Sky", x.Me) > 0 && x.My.Lp > x.Their.Lp) await x.D.Damage(x.Opp, x.My.Lp - x.Their.Lp, x.Self); };
        }
        {
            var s = S("Blue-Eyes Shining Dragon");
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m) == "Blue-Eyes Ultimate Dragon");
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Blue-Eyes Ultimate Dragon"), "Tribute Blue-Eyes Ultimate Dragon") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.My.Grave.Count(g => g.Data.IsMonster && g.Data.Race == "Dragon"), 0); };
            s.AddFx(f =>
            {
                f.Label = "Negate (it is targeted)"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.Ev is { Kind: EvKind.Activated, Link: { } l } && l.X.T.Contains(x.Self) && l.Card != x.Self;
                f.Run = async x => await x.D.Negate(x.Ev!.Link!, destroy: false);
            });
        }
        {
            var s = S("Sorcerer of Dark Magic");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Count(m => x.IsRace(m, "Spellcaster") && x.D.Level(m) >= 6) >= 2;
            s.ProcFrees = true; s.Proc = async x => { foreach (var t in await x.PickN(x.MyTributes().Where(m => x.IsRace(m, "Spellcaster") && x.D.Level(m) >= 6), 2, 2, "Tribute 2 Level 6+ Spellcasters")) await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
            s.AddFx(f =>
            {
                f.Label = "Negate a Trap"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Data.IsTrap;
                f.Run = async x => { if (Up(x)) await x.D.Negate(x.Ev!.Link!); };
            });
        }
        {
            var s = S("Black Dragon's Chick");
            s.Can = x => Up(x) && x.MaySend(x.Self) && x.Summonable(x.My.Hand.Where(c => c.Name == "Red-Eyes B. Dragon")).Any();
            s.Cost = async x => await x.D.ToGrave(x.Self, x.Self);
            s.Run = async x => await SummonPick(x, x.My.Hand.Where(c => c.Name == "Red-Eyes B. Dragon"), "Special Summon Red-Eyes B. Dragon");
        }
        {
            var s = S("The Creator Incarnate");
            s.Can = x => Up(x) && x.MayTribute() && x.Summonable(x.My.Hand.Where(c => c.Name == "The Creator")).Any();
            s.Cost = TributeSelf;
            s.Run = async x => await SummonPick(x, x.My.Hand.Where(c => c.Name == "The Creator"), "Special Summon The Creator");
        }
        {
            var s = S("Hand of Nephthys");
            s.Can = x => Up(x) && x.MayTribute() && x.D.Tributable(x.Me).Any(m => m != x.Self) && x.Summonable(x.My.Hand.Concat(x.My.Deck)).Any(c => c.Name == "Sacred Phoenix of Nephthys");
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m != x.Self), "Tribute 1 other monster") is { } t) await x.D.Tribute(t, x.Self); await TributeSelf(x); };
            s.Run = async x => { await SummonPick(x, x.My.Hand.Concat(x.My.Deck).Where(c => c.Name == "Sacred Phoenix of Nephthys"), "Special Summon Sacred Phoenix of Nephthys", ignore: true); x.D.Shuffle(x.Me); };
        }
        {
            var s = S("Ocean Dragon Lord - Neo-Daedalus");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m) == "Levia-Dragon - Daedalus");
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Levia-Dragon - Daedalus"), "Tribute Levia-Dragon - Daedalus") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.Can = x => Up(x) && x.My.FieldCards.Any(c => c.FaceUp && NameOf(c) == "Umi" && x.MaySend(c));
            s.Cost = async x => { if (x.My.FieldCards.FirstOrDefault(c => c.FaceUp && NameOf(c) == "Umi" && x.MaySend(c)) is { } u) await x.D.ToGrave(u, x.Self); };
            s.Run = async x => { x.D.MarkNegated(x.D.FieldCards.Where(c => c != x.Self)); foreach (var c in x.D.FieldCards.Where(c => c != x.Self).Concat(x.My.Hand).Concat(x.Their.Hand).ToList()) await x.D.ToGrave(c, x.Self); };
        }
        {
            var s = S("Dark Eradicator Warlock");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m) == "Dark Magician");
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Dark Magician"), "Tribute Dark Magician") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.On = async (x, e) => { if (CardResolved(x, e) is { } l && l.Card.Data.IsSpell && l.Card.Data.Is("Normal")) await x.D.Damage(x.Opp, 1000, x.Self); };
        }
        foreach (var (name, attr) in new[] { ("Blazing Hiita", "FIRE"), ("Avalanching Aussa", "EARTH"), ("Storming Wynn", "WIND"), ("Raging Eria", "WATER") })
        {
            var s = S(name);
            s.OncePerTurn = true;
            s.Can = x => Up(x) && AttrTributes(x, attr).Any(m => m != x.Self) && x.Summonable(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == attr)).Any();
            s.Cost = async x => { if (await x.Pick(AttrTributes(x, attr).Where(m => m != x.Self), $"Tribute which {attr} monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x =>
            {
                if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == attr && x.D.CanSpecialSummon(c, x.Me, by: x.Self)), $"Special Summon which {attr} monster?") is not { } c
                    || !await x.D.SpecialSummon(c, x.Me, await x.D.ChoosePosition(x.Me, c), by: x.Self)) return;
                if (x.Self.Loc == Loc.Monster) c.Vars["charmer"] = x.Self.Uid + 1;   // one each turn: all of them go with it
            };
            // "removed from your side of the field": it left, or the opponent took it
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.LeftField, x.Self) || e.Is(EvKind.ControlChanged, x.Self))
                    await x.D.Destroy(x.AllMonsters().Where(m => m.Var("charmer") == x.Self.Uid + 1).ToList(), x.Self);
            };
        }
        foreach (var (name, spells) in new[] { ("Herald of Purple Light", false), ("Herald of Green Light", true) })
            S(name).AddFx(f =>
            {
                f.Label = $"Negate a {(spells ? "Spell" : "Trap")}"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.Self.Loc == Loc.Hand && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Player == x.Opp && (spells ? l.Card.Data.IsSpell : l.Card.Data.IsTrap)
                    && x.MaySend(x.Self) && x.My.Hand.Any(c => c != x.Self && c.Data.IsMonster && c.Data.Race == "Fairy" && x.MaySend(c));
                f.Cost = async x => { var o = await x.Pick(x.My.Hand.Where(c => c != x.Self && c.Data.IsMonster && c.Data.Race == "Fairy"), "Send which Fairy from your hand to the GY?"); await x.D.ToGrave(x.Self, x.Self); if (o != null) await x.D.ToGrave(o, x.Self); };
                f.Run = async x => await x.D.Negate(x.Ev!.Link!);
            });
        S("Swift Birdman Joe").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.Any(t => t.Data.Attribute == "WIND"))
            {
                x.D.MarkNegated(x.AllSpells());
                foreach (var c in x.AllSpells().ToList()) await x.D.ToHand(c, x.Self);
            }
        };
        {
            var s = S("Exxod, Master of The Guard");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m).Contains("phinx"));
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m).Contains("phinx")), "Tribute which Sphinx?") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Flip && e.Card is { } m && x.IsAttr(m, "EARTH") && Up(x)) await x.D.Damage(x.Opp, 1000, x.Self); };
        }
        {
            var s = S("The Wicked Eraser");
            s.SummonOk = (x, by, k) => false;
            s.TributesNeeded = x => 3;
            s.Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = st.BaseDef = 1000 * x.Their.FieldCards.Count(); };
            s.On = async (x, e) => { if (e.Is(EvKind.Destroyed, x.Self) && x.Self.Loc == Loc.Grave) await x.D.Destroy(x.D.FieldCards.ToList(), x.Self); };
            s.Can = x => Up(x) && x.D.Phase is Phase.Main1 or Phase.Main2;
            s.Run = async x => { if (Up(x)) await x.D.Destroy(x.Self, x.Self); };
        }
        {
            var s = S("Ancient Gear Gadjiltron Chimera");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute) foreach (var g in new[] { "Green Gadget", "Red Gadget", "Yellow Gadget" }) if (x.D.LastTributes.Any(t => t.Name == g)) x.Self.Vars[g] = 1;
                if (DirectHit(x, e) && x.Self.Var("Red Gadget") == 1) await x.D.Damage(x.Opp, 500, x.Self);
                if (Killed(x, e) && x.Self.Var("Yellow Gadget") == 1) await x.D.Damage(x.Opp, 700, x.Self);
            };
            s.Stats = (x, c, st) => { if (c == x.Self && x.Self.Var("Green Gadget") == 1) st.Add(300, 0); };
        }
        {
            var s = S("Sky Scourge Invicil");
            s.SummonOk = (x, by, k) => false;
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute) return;
                if (x.D.LastTributes.Any(t => t.Data.Attribute == "LIGHT" && t.Data.Race == "Fairy")) x.Self.Vars["inv_s"] = 1;
                if (x.D.LastTributes.Any(t => t.Data.Attribute == "DARK" && t.Data.Race == "Fiend")) x.Self.Vars["inv_t"] = 1;
            };
            s.Forbid = (x, q, c) => q == Q.Negate && Up(x) && c != null && !c.Data.IsMonster && (c.Data.IsSpell && x.Self.Var("inv_s") == 1 || c.Data.IsTrap && x.Self.Var("inv_t") == 1);
        }
        {
            var s = S("Mei-Kou, Master of Barriers");
            s.Can = x => Up(x) && x.MayTribute() && x.Targetable(x.AllSpells().Where(c => c.IsContinuousSpell() || c.FaceUp && c.Data.Is("Continuous"))).Any();
            s.Cost = async x => { await TributeSelf(x); await x.Target(x.AllSpells().Where(c => c.IsContinuousSpell() || c.FaceUp && c.Data.Is("Continuous")), "Destroy which Continuous Spell/Trap?"); };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Dreadscythe Harvester");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m != x.Self && x.IsRace(m, "Insect"));
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m != x.Self && x.IsRace(m, "Insect")), "Tribute which Insect?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { if (Up(x)) x.Boost(x.Self, 500); };
        }
        {
            var s = S("Thousand-Eyes Jellyfish");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m) == "Ocean's Keeper");
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Ocean's Keeper"), "Tribute Ocean's Keeper") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.On = async (x, e) => { if (Up(x) && e.Kind is EvKind.Drew or EvKind.Summoned or EvKind.MainStart && x.Their.Hand.Count > 0 && x.Self.Var("eyes") != x.D.Seq) { x.Self.Vars["eyes"] = x.D.Seq; x.D.Reveal(x.Me, x.Their.Hand); } };
            s.Note = "The opponent's hand stays open on screen while its effect applies.";
        }
        {
            var s = S("Cranium Fish");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyTributes().Any(m => NameOf(m) == "Ocean's Keeper");
            s.ProcFrees = true; s.Proc = async x => { if (await x.Pick(x.MyTributes().Where(m => NameOf(m) == "Ocean's Keeper"), "Tribute Ocean's Keeper") is { } t) { await x.D.Tribute(t, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); } };
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "WATER" && x.MaySend(c)) && x.D.FieldCards.Any(c => !c.FaceUp);
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "WATER"), 1, 1, "Discard 1 WATER monster"), x.Self);
            s.Run = async x => { if (await x.Pick(x.D.FieldCards.Where(c => !c.FaceUp), "Destroy which face-down card?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Mormolith");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.FaceUp && x.IsAttr(m, "EARTH"));
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.FaceUp && x.IsAttr(m, "EARTH")), "Tribute which EARTH monster?") is { } t) { x.N = x.Atk(t); await x.D.Tribute(t, x.Self); } };
            s.Run = async x => await x.D.Destroy(x.D.FaceUpMonsters.Where(m => x.Def(m) <= x.N).ToList(), x.Self);
        }
        {
            var s = S("Lonefire Blossom");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.FaceUp && x.IsRace(m, "Plant")) && x.Summonable(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Plant")).Any();
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.FaceUp && x.IsRace(m, "Plant")), "Tribute which Plant?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { await SummonPick(x, x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Plant"), "Special Summon which Plant?"); x.D.Shuffle(x.Me); };
        }
        {
            var s = S("Cannon Soldier MK-2");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Count() >= 2;
            s.Cost = async x => { foreach (var t in await x.PickN(x.D.Tributable(x.Me), 2, 2, "Tribute 2 monsters")) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 1500, x.Self);
        }
        {
            var s = S("Shadowpriestess of Ohm");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.FaceUp && x.IsAttr(m, "DARK"));
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.FaceUp && x.IsAttr(m, "DARK")), "Tribute which DARK monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 800, x.Self);
        }
        {
            var s = S("Dark Nephthys");
            s.FromHand = true;
            s.Can = x => x.Self.Loc == Loc.Hand && CanBanishGrave(x) && !x.D.Necrovalley() && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "DARK") >= 3;
            s.Cost = async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), 2, 2, "Banish 2 DARK monsters from your GY")) await BanishFromGrave(x, c); };
            s.Run = async x => { if (x.Self.Loc == Loc.Hand) { await x.D.ToGrave(x.Self, x.Self); x.D.Flags[$"nephthys{x.Self.Uid}"] = x.D.Turn; } };
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Standby && e.Player == x.Me && x.InGrave() && x.D.Flags.GetValueOrDefault($"nephthys{x.Self.Uid}") is > 0 and var t && t < x.D.Turn)
                { x.D.Flags.Remove($"nephthys{x.Self.Uid}"); if (x.Self.Var("gyturn") == t && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self)) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); }
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg != (int)SummonKind.Normal && e.Arg != (int)SummonKind.Tribute && e.Arg != (int)SummonKind.Flip && x.Targetable(x.AllSpells()).Any())
                    if (await x.Pick(x.Targetable(x.AllSpells()), "Dark Nephthys: destroy which Spell/Trap?") is { } st) await x.D.Destroy(st, x.Self);
            };
        }
        {
            var s = S("Darklord Zerato");
            // 1 DARK monster is enough, or any 2
            s.TributeWeightFor = (x, t) => (t.FaceUp ? x.IsAttr(t, "DARK") : t.Data.Attribute == "DARK") && x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK").Select(c => c.Name).Distinct().Count() >= 4 ? 2 : 1;
            s.WeightSummonOnly = true;
            s.Can = x => Up(x) && x.OppMonsters().Any() && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && x.MaySend(c));
            s.Cost = async x => { if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Send which DARK monster to the GY?") is { } c) await x.D.ToGrave(c, x.Self); };
            s.Run = async x => { x.Self.Vars["zerato"] = x.D.Turn; await x.D.Destroy(x.OppMonsters().ToList(), x.Self); };
            s.On = async (x, e) => { if (e.Kind == EvKind.EndPhase && Up(x) && x.Self.Var("zerato") == x.D.Turn) await x.D.Destroy(x.Self, x.Self); };
        }
        S("Metabo Globster").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Tribute && e.Card is { } m && e.Player == x.Me && x.D.LastTributes.Contains(x.Self) && (x.IsAttr(m, "DARK") || m.Data.Attribute == "DARK") && x.D.FreeMonsterZones(x.Me) >= 3)
                for (int i = 0; i < 3; i++)
                { var tok = x.D.MakeToken("Metabo Token", x.Me, 0, 0, "DARK", "Fiend", 1); await x.D.SpecialSummon(tok, x.Me, true, by: x.Self); tok.Vars["notribute"] = 1; }
        };
        {
            var s = S("Golden Flying Fish");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m != x.Self && x.IsRace(m, "Fish")) && x.Targetable(x.D.FieldCards).Any();
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m != x.Self && x.IsRace(m, "Fish")), "Tribute which Fish?") is { } t) await x.D.Tribute(t, x.Self); await x.Target(x.D.FieldCards, "Destroy which card?"); };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.Destroy(t, x.Self); };
        }
        S("Samsara Kaiser").On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Tribute && e.Player == x.Me && x.D.LastTributes.Contains(x.Self) && x.InGrave()) await x.D.ToHand(x.Self, x.Self); };
        {
            var s = S("The Wicked Dreadroot");
            s.SummonOk = (x, by, k) => false;
            s.TributesNeeded = x => 3;
            s.HalvesOthers = true;
        }
        {
            var s = S("Simorgh, Bird of Ancestry");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute && x.D.LastTributes.Count > 0 && x.D.LastTributes.All(t => t.Data.Attribute == "WIND"))
                    foreach (var c in await x.PickN(x.Their.FieldCards, 0, 2, "Return up to 2 opponent's cards to the hand")) await x.D.ToHand(c, x.Self);
            };
        }
        {
            var s = S("Flame Spirit Ignis");
            s.Can = x => Up(x) && x.D.Tributable(x.Me).Any(m => m.FaceUp && x.IsAttr(m, "FIRE"));
            s.Cost = async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.FaceUp && x.IsAttr(m, "FIRE")), "Tribute which FIRE monster?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 100 * x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "FIRE"), x.Self);
        }
        {
            var s = S("Super-Ancient Dinobeast");
            static bool Dino(Ctx x, Card t) => x.IsRace(t, "Dinosaur") || t.Data.Race == "Dinosaur";
            s.TributeWeightFor = (x, t) => Dino(x, t) ? 2 : 1;   // 1 Dinosaur is enough, or any 2
            s.WeightSummonOnly = true;   // "in face-up Attack Position"
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Summoned && e.From == Loc.Grave && e.Card is { } m && m.Owner == x.Me && m.Data.Race == "Dinosaur" && Up(x) && !x.D.InDamageStep && await x.Ask("Super-Ancient Dinobeast: draw 1 card?")) await x.D.Draw(x.Me, 1);
            };
            s.Note = "With a Dinosaur on your field it is Summoned with 1 Dinosaur Tribute; otherwise with the usual 2.";
        }

        // ---------------------------------------------------------------- 33 other monster effects
        {
            var s = S("Woodland Sprite");
            s.Can = x => Up(x) && x.D.EquipsOf(x.Self).Any(x.MaySend);
            s.Cost = async x => { if (await x.Pick(x.D.EquipsOf(x.Self).Where(x.MaySend), "Send which Equip Card to the GY?") is { } c) await x.D.ToGrave(c, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 500, x.Self);
        }
        S("Patrician of Darkness").MovesAttack = true;
        S("Patrician of Darkness").On = async (x, e) =>
        {
            if (e.Kind != EvKind.AttackDeclared || e.Player != x.Opp || !Up(x) || !x.D.AttackStands || e.Other == null || e.Card is not { } a) return;
            var l = x.D.AttackTargets(a).Append(e.Other).Distinct().ToList();
            if (l.Count < 2 || await x.Pick(l, "Patrician of Darkness: which of your monsters is attacked?") is not { } t || t == e.Other) return;
            a.Vars.Remove($"hit{e.Other.Uid}"); a.Vars[$"hit{t.Uid}"] = x.D.Turn;
            e.Other = t; x.D.RedirectAttack(t);   // what answers the attack sees the chosen target
        };
        {
            var s = S("Tribe-Infecting Virus");
            s.Can = x => Up(x) && x.My.Hand.Count > 0;
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); x.N = await x.D.ChooseText(x.Me, "Declare a Type", HunterRaces, x.Self); };
            s.Run = async x => await x.D.Destroy(x.D.FaceUpMonsters.Where(m => x.D.Race(m) == HunterRaces[x.N]).ToList(), x.Self);
            s.DeclaresTheirs = true;
        }
        S("Goblin of Greed").Forbid = (x, q, c) => q == Q.Activate && Up(x) && c != null && (x.D.Activating ?? Get(c.Data))?.NoDiscard != true && DiscardsToActivate(c.Data);
        S("Blindly Loyal Goblin").Forbid = (x, q, c) => q == Q.ChangeControl && c == x.Self && Up(x);
        {
            var s = S("Guardian Ceal");
            OnlyWith(s, "Shooting Star Bow - Ceal");
            static IEnumerable<Card> Paid(Ctx x) => x.D.EquipsOf(x.Self).Where(c => c.Data.IsSpell && c.Controller == x.Me && x.MaySend(c));
            s.Can = x => Up(x) && Paid(x).Any() && x.Targetable(x.OppMonsters()).Any();
            s.Cost = async x => { if (await x.Pick(Paid(x), "Send which Equip Spell to the GY?") is { } c) await x.D.ToGrave(c, x.Self); await x.Target(x.OppMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        S("Gora Turtle of Illusion").On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { } l && !l.Card.Data.IsMonster && l.Player == x.Opp && l.X.T.Contains(x.Self) && Up(x)) await x.D.Negate(l, destroy: false, activation: false); };
        {
            var s = S("Avatar of The Pot");
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Name == "Pot of Greed" && x.MaySend(c)) && CanDraw(x, 3);
            s.Cost = async x => { if (x.My.Hand.FirstOrDefault(c => c.Name == "Pot of Greed") is { } p) await x.D.ToGrave(p, x.Self); };
            s.Run = async x => await x.D.Draw(x.Me, 3);
        }
        {
            var s = S("Homunculus the Alchemic Being");
            s.OncePerTurn = true;
            s.Can = x => Up(x);
            s.Run = async x => { x.Self.Vars["homattr"] = 1 + await x.D.ChooseText(x.Me, "Change its Attribute to", Attrs, x.Self); x.D.Seq++; };
            s.Base = (x, c, st) => { if (c == x.Self && x.Self.Var("homattr") > 0) st.Attr = Attrs[x.Self.Var("homattr") - 1]; };
        }
        S("Roc from the Valley of Haze").On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Hand && !x.D.NecroLocked(x.Me)) { await x.D.ToDeck(x.Self, top: true); x.D.Shuffle(x.Me); } };
        {
            var s = S("Abyss Soldier");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "WATER" && x.MaySend(c)) && x.Targetable(x.D.FieldCards).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "WATER" && x.MaySend(c)), 1, 1, "Discard 1 WATER monster"), x.Self); await x.Target(x.D.FieldCards, "Return which card to the hand?"); };
            s.Run = async x => { if (x.T0 is { OnField: true } t) await x.D.ToHand(t, x.Self); };
        }
        S("Flame Ruler").TributeWeight = (x, t, forCard) => t == x.Self && (forCard.Loc == Loc.Hand ? forCard.Data.Attribute : x.D.Attr(forCard)) == "FIRE" ? 2 : 1;
        S("Big-Tusked Mammoth").Forbid = (x, q, c) => q == Q.Attack && Up(x) && c != null && c.Controller == x.Opp && c.SummonTurn == x.D.Turn;
        S("Criosphinx").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToHand && e.From == Loc.Monster && Up(x) && e.Card is { } m && m.Data.IsMonster && x.D.P(m.Owner).Hand.Count > 0)
                if (await x.D.PickOne(m.Owner, x.D.P(m.Owner).Hand, "Criosphinx: send 1 card from your hand to the GY", x.Self) is { } c) await x.D.ToGrave(c, x.Self);
        };
        S("Des Wombat").Forbid = (x, q, c) => q == Q.TakeEffectDamage && Up(x) && x.D.QueryPlayer == x.Me;
        S("Rapid-Fire Magician").On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && l.Player == x.Me && l.Card.Data.IsSpell && l.Card.Data.Is("Normal") && Up(x)) await x.D.Damage(x.Opp, 400, x.Self); };
        S("Memory Crusher").On = async (x, e) => { if (DirectHit(x, e)) await x.D.Damage(x.Opp, 100 * x.Their.Extra.Count, x.Self); };
        S("Bountiful Artemis").On = async (x, e) => { if (CounterResolved(x, e)) await x.D.Draw(x.Me, 1); };
        S("Layard the Liberator").On = async (x, e) =>
        {
            var l = x.My.Banished.Where(c => c.FaceUp && c.Data.IsMonster && c.Data.Race == "Fairy").ToList();
            if (CounterResolved(x, e) && l.Count >= 2)
                foreach (var c in await x.PickN(l, 2, 2, "Add 2 banished Fairies to your hand")) await x.D.ToHand(c, x.Self);
        };
        S("Blast Asmodian").On = async (x, e) => { if (e.Kind == EvKind.Activated && e.Link is { IsCardActivation: true } l && !l.Card.Data.IsMonster && x.D.Chain.Count >= 2 && Up(x)) await x.D.Damage(x.Opp, 500, x.Self); };
        S("Queen's Bodyguard").Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && c != null && c.Controller == x.Me && NameOf(c).StartsWith("Allure Queen");
        {
            var s = S("Storm Shooter");
            s.OncePerTurn = true;
            static IEnumerable<Card> Col(Ctx x) => new[] { x.Their.Monsters[4 - x.Self.Zone], x.Their.Spells[4 - x.Self.Zone] }.Where(c => c != null).Cast<Card>();
            s.Can = x => Up(x) && (Beside(x).Any() || Col(x).Any());
            s.Run = async x =>
            {
                var opts = new List<string>(); if (Col(x).Any()) opts.Add("Return a card in its column"); if (Beside(x).Any()) opts.Add("Move to an adjacent zone");   // the useful one first: the CPU takes the first
                if (opts[await x.D.ChooseText(x.Me, "Storm Shooter", opts, x.Self)].StartsWith("Move"))
                {
                    var free = Beside(x).ToList();
                    int to = free.Count == 1 ? free[0] : free[await x.D.ChooseText(x.Me, "Move to which zone?", free.Select(z => z < x.Self.Zone ? "Left" : "Right").ToList(), x.Self)];
                    x.My.Monsters[x.Self.Zone] = null; x.My.Monsters[to] = x.Self; x.Self.Zone = to; x.D.Seq++;
                }
                else if (await x.Pick(Col(x), "Return which card to the hand?") is { } t) await x.D.ToHand(t, x.Self);
            };
        }
        S("Kahkki, Guerilla of Dark World").On = async (x, e) => { if (DiscardedByAnEffect(x, e) && x.Targetable(x.AllMonsters()).Any() && await x.Pick(x.Targetable(x.AllMonsters()), "Kahkki: destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); };
        S("Gren, Tactician of Dark World").On = async (x, e) => { if (DiscardedByAnEffect(x, e) && x.Targetable(x.AllSpells()).Any() && await x.Pick(x.Targetable(x.AllSpells()), "Gren: destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        {
            var s = S("D.D. Crow");
            s.FromHand = true; s.Speed = 2; s.AnyTurn = true;
            s.Can = x => x.Self.Loc == Loc.Hand && x.MaySend(x.Self) && CanBanishGrave(x, x.Opp) && x.Targetable(x.Their.Grave).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, new[] { x.Self }, x.Self); await x.Target(x.Their.Grave, "Banish which card from your opponent's GY?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.Banish(t, x.Self); };
        }
        S("Meltiel, Sage of the Sky").On = async (x, e) =>
        {
            if (!CounterResolved(x, e)) return;
            int lp = x.My.Lp; await x.D.Gain(x.Me, 1000, x.Self);
            if (x.My.Lp > lp && x.D.CountActive("The Sanctuary in the Sky") > 0 && await x.Pick(x.Their.FieldCards, "Meltiel: destroy which card?") is { } t) await x.D.Destroy(t, x.Self);
        };
        {
            var s = S("Magna-Slash Dragon");
            s.Can = x => Up(x) && x.My.Spells.Any(c => c != null && c.IsContinuousSpell() && x.MaySend(c)) && x.Spells(x.Opp).Any();
            s.Cost = async x => { if (await x.Pick(x.My.Spells.Where(c => c != null && c.IsContinuousSpell() && x.MaySend(c)).Cast<Card>(), "Send which Continuous Spell to the GY?") is { } c) await x.D.ToGrave(c, x.Self); };
            s.Run = async x => { if (await x.Pick(x.Spells(x.Opp), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = DiscardSearch("Harpie Queen", "Harpies' Hunting Ground");
            s.TreatedAs = "Harpie Lady"; s.TreatedInGrave = true;
        }
        {
            var s = DiscardSearch("Elemental HERO Captain Gold", "Skyscraper");
            NeedsField(s, "Skyscraper");
        }
        {
            var s = S("Seismic Crasher");
            s.Can = x => Up(x) && x.Self.Var("seis") != x.D.Turn * 3 + 2 && x.My.Spells.Any(c => c != null && (c.IsContinuousSpell() || c.FaceUp && c.Data.Is("Continuous")) && x.MaySend(c));
            s.Cost = async x =>
            {
                x.Self.Vars["seis"] = x.Self.Var("seis") / 3 == x.D.Turn && x.Self.Var("seis") % 3 == 1 ? x.D.Turn * 3 + 2 : x.D.Turn * 3 + 1;
                if (await x.Pick(x.My.Spells.Where(c => c != null && (c.IsContinuousSpell() || c.FaceUp && c.Data.Is("Continuous")) && x.MaySend(c)).Cast<Card>(), "Send which Continuous Spell/Trap to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
            };
            s.Run = async x => await x.D.Damage(x.Opp, 500, x.Self);
        }
        DiscardSearch("Gravekeeper's Commandant", "Necrovalley");
        DiscardSearch("Warrior of Atlantis", "A Legendary Ocean");
        NeedsField(DiscardSearch("Zeradias, Herald of Heaven", "The Sanctuary in the Sky"), "The Sanctuary in the Sky");
        NeedsField(DiscardSearch("Archfiend General", "Pandemonium"), "Pandemonium");
        {
            var s = S("Gravi-Crush Dragon");
            s.Can = x => Up(x) && x.My.Spells.Any(c => c != null && c.IsContinuousSpell() && x.MaySend(c)) && x.Targetable(x.OppMonsters()).Any();
            s.Cost = async x => { if (await x.Pick(x.My.Spells.Where(c => c != null && c.IsContinuousSpell() && x.MaySend(c)).Cast<Card>(), "Send which Continuous Spell to the GY?") is { } c) await x.D.ToGrave(c, x.Self); await x.Target(x.OppMonsters(), "Destroy which monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = GeminiCard("Elemental HERO Neos Alius");
            s.TreatedAs = "Elemental HERO Neos";
        }
        DiscardSearch("Neo Space Pathfinder", "Neo Space", grave: true);
        {
            var s = GeminiCard("King Pyron");
            s.OncePerTurn = true;
            s.Can = x => GeminiOn(x);
            s.Run = async x => await x.D.Damage(x.Opp, 1000, x.Self);
        }
        foreach (var (name, attr, normalOnly) in new[] { ("Dark Effigy", "DARK", true), ("Light Effigy", "LIGHT", true), ("Earth Effigy", "EARTH", true), ("Wind Effigy", "WIND", true) })
            S(name).TributeWeight = (x, t, forCard) => t == x.Self && forCard.IsNormal() == normalOnly && forCard.Data.Attribute == attr ? 2 : 1;
        {
            var s = S("Herald of Creation");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && !x.D.NecroLocked(x.Me) && x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Level >= 7)).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Level >= 7), "Add which Level 7+ monster to your hand?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.ToHand(t, x.Self); };
        }
        OnSummon("Royal Firestorm Guards", async x =>
        {
            var l = x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Pyro")).ToList();
            if (l.Count < 4 || x.D.NecroLocked(x.Me)) return;
            foreach (var c in await x.PickN(l, 4, 4, "Shuffle 4 Pyro monsters into your Deck")) await x.D.ToDeck(c, top: true);
            x.D.Shuffle(x.Me);
            await x.D.Draw(x.Me, 2);
        }, normalOnly: true);
        S("Darklord Nurse Reficule").Allow = (x, q, c) => q == Q.GainIsDamage && Up(x) && x.D.QueryPlayer == x.Opp;
        S("Obsidian Dragon").StopsOwn = (x, c, t) => t is { Loc: Loc.Monster, FaceUp: true } && t.Controller == x.Me && x.IsAttr(t, "DARK");
        S("Obsidian Dragon").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Activated && e.Link is { } l && !l.Card.Data.IsMonster && l.X.T.Count == 1 && l.X.T[0] is { } t && t.Controller == x.Me && t.FaceUp && t.Loc == Loc.Monster && x.IsAttr(t, "DARK") && Up(x)) await x.D.Negate(l, activation: false);
        };
        {
            var s = S("Prime Material Dragon");
            s.Allow = (x, q, c) => q == Q.DamageIsGain && Up(x);
            s.AddFx(f =>
            {
                f.Label = "Send 1 from hand: negate a destroying effect"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.My.Hand.Any(x.MaySend) && x.Ev is { Kind: EvKind.Activated, Link: { } l } && l.Card != x.Self && DestroysMonster(l) && x.AllMonsters().Any();
                f.Cost = async x => { if (await x.Pick(x.My.Hand.Where(x.MaySend), "Send which card from your hand to the GY?") is { } c) await x.D.ToGrave(c, x.Self); };
                f.Run = async x => await x.D.Negate(x.Ev!.Link!);
            });
        }
        S("Vengeful Shinobi").On = async (x, e) => { if (e.Kind == EvKind.AttackDeclared && e.Other == x.Self && Up(x) && !x.Self.Defense) await x.D.Draw(x.Me, 1); };
        {
            var s = GeminiCard("Future Samurai");
            s.OncePerTurn = true;
            s.Can = x => GeminiOn(x) && CanBanishGrave(x) && x.My.Grave.Any(c => c.Data.IsMonster) && x.Targetable(x.D.FaceUpMonsters).Any();
            s.Cost = async x => { if (await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster), "Banish which monster from your GY?") is { } c) await x.D.Banish(c, x.Self); await x.Target(x.D.FaceUpMonsters, "Destroy which face-up monster?"); };
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.Destroy(t, x.Self); };
        }
        S("Carrierroid").AddFx(f =>
        {
            f.Label = "Discard 1: negate"; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Ev is { Kind: EvKind.Activated, Link: { } l } && l.Player == x.Opp && l.X.T.Any(t => t.Controller == x.Me && t.Loc is Loc.Spell or Loc.Field) && Destroys(l);
            f.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
            f.Run = async x => await x.D.Negate(x.Ev!.Link!);
        });
        DiscardSearch("Hecatrice", "Valhalla, Hall of the Fallen");
    }
}
