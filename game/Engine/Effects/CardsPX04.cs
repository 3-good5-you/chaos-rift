namespace PoC.Engine;

// 3.0 expansion, test groups 07-09: stat changes, burn / LP, draw / search (labs game/labs/07..09).
public static partial class Scripts
{
    /// "Its ATK becomes N until the end of this turn" (Duel.StatCore "setatk").
    internal static void SetAtkThisTurn(Ctx x, Card c, int atk) { if (x.Spares(c)) return; var d = x.D; c.Vars["setatk"] = atk + 1; c.Vars["setatkturn"] = d.Turn; d.Seq++; }

    /// Permanent ATK/DEF change while it stays on the field (cleared when it leaves).
    internal static void Gain(Ctx x, Card c, int atk, int def = 0) { if (!c.OnField || x.Spares(c)) return; var d = x.D; c.Vars["modatk"] = c.Var("modatk") + atk; c.Vars["moddef"] = c.Var("moddef") + def; d.Seq++; }

    /// "Each time a monster(s) is destroyed": once for all that are destroyed together.
    static bool NewGroup(Ctx x) { var k = $"group{x.D.DestroyGroup}"; if (x.Self.Var(k) == 1) return false; x.Self.Vars[k] = 1; return true; }

    /// "You cannot activate this card if multiple cards/effects with the same name are in that Chain": any name, not only its own.
    static bool HasSameNameInChain(Ctx x) => x.D.Chain.GroupBy(l => l.Card.Name).Any(g => g.Count() > 1);

    /// "Each time a Spell/Trap Card is activated, ... when/after it resolves": the link, if x.Self was already face-up when it
    /// was activated and that activation was not negated (a negated effect still counts).
    static Link? CardResolved(Ctx x, Ev e, bool saw = true) => e.Kind == EvKind.Resolved && e.Link is { IsCardActivation: true, ActivationNegated: false } l
        && x.Self.OnField && x.Self.FaceUp && (!saw || l.Saw.Contains(x.Self)) ? l : null;

    /// "Draw N cards" can be activated: enough cards in the Deck, and nothing stops the draw.
    static bool CanDraw(Ctx x, int n) => x.My.Deck.Count >= n && !x.D.Forbidden(Q.Draw, null, x.Me);

    /// "Add 1 [such a card] from your Deck to your hand" can be activated (Deck Lockdown).
    static bool CanAdd(Ctx x, Func<Card, bool> f) => x.My.Deck.Any(c => f(c) && !x.D.Forbidden(Q.Search, c));

    /// "Tribute 1 [Attribute] monster": a face-down one too.
    static IEnumerable<Card> AttrTributes(Ctx x, string attr) => x.MyTributes().Where(m => m.FaceUp ? x.IsAttr(m, attr) : m.Data.Attribute == attr);

    /// Chain Detonation / Chain Healing: as Chain Link 2-3 back into the Deck, 4+ back to the hand.
    static async Flow ChainReturn(Ctx x)
    {
        if (!x.Self.OnField) return;   // destroyed before it resolved
        int n = x.Link?.Number ?? 1;
        if (n >= 4) await x.D.ToHand(x.Self, x.Self);
        else if (n >= 2) { await x.D.ToDeck(x.Self, top: true, shuffle: true); }
    }

    /// "If this face-up card is removed from the field": by a card or a rule, not when its activation was negated.
    static bool LeftFaceUp(Ctx x, Ev e) => e.Is(EvKind.LeftField, x.Self) && e.From == Loc.Spell && x.Was().faceUp && x.WasVar("negated") == 0;

    static void CardsPX04(CardDb db)
    {
        // ---------------------------------------------------------------- 07 stat changes
        S("Arsenal Bug").Base = (x, c, st) => { if (c == x.Self && !x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Insect"))) { st.BaseAtk = 1000; st.BaseDef = 1000; } };
        {
            var s = S("Cobraman Sakuzy");
            FlipDown(s);
            s.Can = x => Up(x) && x.D.MaySet(x.Me);
            s.On = async (x, e) => { if (e.Is(EvKind.Flipped, x.Self)) x.D.Reveal(x.Me, x.Spells(x.Opp).Where(c => !c.FaceUp)); };
        }
        {
            var s = S("Great Maju Garzett");
            s.On = async (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Tribute || x.D.LastTributes.Count == 0) return;
                var t = x.D.LastTributes.Count == 1 ? x.D.LastTributes[0] : await x.Pick(x.D.LastTributes, "Double the original ATK of which Tributed monster?");
                if (t != null) { x.Self.Vars["baseatk"] = 2 * Math.Max(0, (t.AsMonster ?? t.Data).Atk) + 1; x.Self.Vars["baseatkturn"] = int.MaxValue; x.D.Seq++; }
            };
        }
        S("Gren Maju Da Eiza").Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = st.BaseDef = 400 * x.My.Banished.Count; };
        {
            var s = S("Ultimate Baseball Kid");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(1000 * x.D.FaceUpMonsters.Count(m => m != x.Self && x.IsAttr(m, "FIRE")), 0); };
            s.Can = x => Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsAttr(m, "FIRE") && x.MaySend(m));
            s.Cost = async x => { if (await x.Pick(x.MyMonsters().Where(m => m != x.Self && m.FaceUp && x.IsAttr(m, "FIRE")), "Send which FIRE monster to the GY?") is { } t) await x.D.ToGrave(t, x.Self); };
            s.Run = async x => await x.D.Damage(x.Opp, 500, x.Self);
        }
        {
            var s = S("Harpie Lady 1");
            s.TreatedAs = "Harpie Lady"; s.TreatedAlways = true;
            s.Stats = (x, c, st) => { if (st.IsAttr("WIND")) st.Add(300, 0); };
        }
        S("Maji-Gire Panda").On = async (x, e) => { if (e.Kind == EvKind.Destroyed && e.From == Loc.Monster && Up(x) && e.Card!.Data.Race == "Beast" && NewGroup(x)) Gain(x, x.Self, 500); };
        S("Firebird").On = async (x, e) => { if (e.Kind == EvKind.Destroyed && e.From == Loc.Monster && Up(x) && x.D.LastSide(e.Card) == x.Me && e.Card!.Data.Race == "Winged Beast" && NewGroup(x)) Gain(x, x.Self, 500); };
        S("Blade Rabbit").On = async (x, e) =>
        {
            if (e.Is(EvKind.PositionChanged, x.Self) && e.Arg == 1 && Up(x) && x.OppMonsters().Any())
                if (await x.Pick(x.OppMonsters(), "Blade Rabbit: destroy which monster?") is { } t) await x.D.Destroy(t, x.Self);
        };
        {
            var s = S("Element Valkyrie");
            s.Stats = (x, c, st) => { if (c == x.Self && x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "FIRE"))) st.Add(500, 0); };
            s.Forbid = (x, q, c) => q == Q.ChangeControl && c == x.Self && Up(x) && x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "WATER"));
        }
        {
            var s = S("Grave Ohja");
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => !m.FaceUp);
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Flip && e.Card?.Controller == x.Me && Up(x)) await x.D.Damage(x.Opp, 300, x.Self); };
        }
        S("Batteryman AA").Stats = (x, c, st) =>
        {
            if (c != x.Self) return;
            var aa = x.MyMonsters().Where(m => m.FaceUp && NameOf(m) == "Batteryman AA").ToList();
            if (aa.All(m => !m.Defense)) st.Add(1000 * aa.Count, 0); else if (aa.All(m => m.Defense)) st.Add(0, 1000 * aa.Count);
        };
        S("Lost Guardian").Base = (x, c, st) => { if (c == x.Self) st.BaseDef = 700 * x.My.Banished.Count(b => b.Data.IsMonster && b.Data.Race == "Rock"); };
        S("Batteryman C").Stats = (x, c, st) =>
        {
            if (c.Controller != x.Me || st.Race != "Machine") return;
            var cs = x.MyMonsters().Where(m => m.FaceUp && NameOf(m) == "Batteryman C").ToList();
            if (cs.All(m => !m.Defense)) st.Add(500, 0); else if (cs.All(m => m.Defense)) st.Add(0, 500);   // each Batteryman C adds its own 500
        };
        {
            var s = S("Cybernetic Magician");
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.Targetable(x.D.FaceUpMonsters).Any();
            s.Cost = async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self); await x.Target(x.D.FaceUpMonsters, "Target which face-up monster?"); };
            s.Run = async x => { if (x.T0 is { } t && t.Valid() && t.FaceUp) SetAtkThisTurn(x, t, 2000); };
        }
        S("Cybernetic Cyclopean").Stats = (x, c, st) => { if (c == x.Self && x.My.Hand.Count == 0) st.Add(1000, 0); };
        S("Giant Kozaky").On = async (x, e) =>
        {
            if (e.Is(EvKind.Destroyed, x.Self) && e.From == Loc.Monster && x.Was().faceUp) await x.D.Damage(x.Was().controller, 2500, x.Self);
            if (Up(x) && !x.D.FaceUpMonsters.Any(m => NameOf(m) == "Kozaky")) await x.D.Destroy(x.Self, x.Self);
        };
        S("Grass Phantom").Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.My.Grave.Count(g => g.Name == "Grass Phantom"), 0); };
        {
            var s = S("Silent Insect");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute, SummonKind.Flip) && Up(x) && !x.Self.Defense) await x.D.ChangePosition(x.Self, true); };
            s.Forbid = (x, q, c) => q == Q.Negate && c != null && Up(x) && (!c.Data.IsMonster && c.Data.Is("Continuous") || c.IsContinuousSpell());
        }
        S("Parasitic Ticky").Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = st.BaseDef = 500 * x.AllMonsters().Count(m => m.IsToken); };
        S("Beelze Frog").Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.My.Grave.Count(g => g.Name == "T.A.D.P.O.L.E."), 0); };
        S("Machine King Prototype").Stats = (x, c, st) => { if (c == x.Self) { int n = 100 * x.D.FaceUpMonsters.Count(m => m != x.Self && x.IsRace(m, "Machine")); st.Add(n, n); } };
        S("Man Beast of Ares").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Resolved && e.Link?.Number == 1 && x.D.ChainLength >= 2 && Up(x)) Gain(x, x.Self, 500);
        };
        {
            var s = S("Phantom Beast Cross-Wing");
            s.GraveStats = (x, c, st) => { if ((NameOf(c) == "Gazelle the King of Mythical Beasts" || NameOf(c).Contains("Phantom Beast"))) st.Add(300, 0); };
        }
        S("Boot-Up Soldier - Dread Dynamo").Stats = (x, c, st) => { if (c == x.Self && x.MyMonsters().Any(m => m.FaceUp && NameOf(m).Contains("Gadget"))) st.Add(2000, 0); };
        OnSummon("Prometheus, King of the Shadows", async x =>
        {
            var l = x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK").ToList();
            if (l.Count == 0) return;
            var pick = await x.PickN(l, 1, l.Count, "Banish 1 or more DARK monsters from your GY");
            foreach (var c in pick) await x.D.Banish(c, x.Self);
            if (Up(x)) x.Boost(x.Self, 400 * pick.Count);
        }, normalOnly: true);
        {
            var s = CrystalBeast("Crystal Beast Emerald Tortoise");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Targetable(x.MyMonsters().Where(m => x.AttackedThisTurn(m) && !m.Defense)).Any();
            s.Cost = async x => await x.Target(x.MyMonsters().Where(m => x.AttackedThisTurn(m) && !m.Defense), "Change which monster that attacked to Defense Position?");
            s.Run = async x => { if (x.T0 is { } t && t.Valid() && !t.Defense) await x.D.ChangePosition(t, true, by: x.Self); };
        }
        {
            var s = S("Plague Wolf");
            s.OncePerTurn = true;
            s.Can = x => Up(x);
            s.Cost = async x => { x.Self.Vars["plague"] = x.D.Turn; await Flow.Done; };
            s.Run = async x => { if (Up(x)) SetAtkThisTurn(x, x.Self, 2 * x.Self.Data.Atk); };
            s.On = async (x, e) => { if (e.Kind == EvKind.EndPhase && Up(x) && x.Self.Var("plague") == x.D.Turn) await x.D.Destroy(x.Self, x.Self); };
        }
        S("Dweller in the Depths").Stats = (x, c, st) => { if (c == x.Self) st.Add(300 * x.My.Spells.Count(z => z != null && z.IsContinuousSpell()), 0); };
        GeminiCard("Goggle Golem").Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = 2100; };
        GeminiCard("Dawnbreak Gardna").Base = (x, c, st) => { if (c == x.Self) st.BaseDef = 2300; };
        {
            var s = S("Necroface");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute))
                {
                    int n = 0;
                    foreach (var pl in x.D.Players)
                        foreach (var c in pl.Banished.ToList()) { await x.D.ToDeck(c, top: true); if (c.Loc == Loc.Deck) n++; }
                    x.D.Shuffle(0); x.D.Shuffle(1);
                    if (Up(x)) Gain(x, x.Self, 100 * n);
                }
                if (e.Kind == EvKind.Banished && e.Card == x.Self)
                {
                    // another Necroface among them waits until these 10 are banished, then takes the next 5 of each
                    int waiting = x.D.Flags["necroface"] = x.D.Flags.GetValueOrDefault("necroface") + 1;
                    if (waiting > 1) return;
                    for (; x.D.Flags["necroface"] > 0; x.D.Flags["necroface"]--)
                        foreach (var c in x.D.Players.SelectMany(pl => pl.Deck.Take(5)).ToList()) await x.D.Banish(c, x.Self);
                }
            };
        }
        S("The Calculator").Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = 300 * x.MyMonsters().Where(m => m.FaceUp).Sum(m => x.D.Level(m)); };
        {
            var s = S("Dark Crusader");
            s.Can = x => Up(x) && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && x.MaySend(c));
            s.Cost = async x => { if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && x.MaySend(c)), "Send which DARK monster from your hand to the GY?") is { } c) await x.D.ToGrave(c, x.Self); };
            s.Run = async x => { if (Up(x)) Gain(x, x.Self, 400); };
        }
        {
            var s = S("Imprisoned Queen Archfiend");
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.Standby || e.Player != x.Me) return;
                if (Up(x) && x.D.CountActive("Pandemonium") == 0) { if (x.My.Lp < 1000) await x.D.Destroy(x.Self); else x.D.Pay(x.Me, 1000, x.Self); }
                if (x.InGrave() && x.D.CountActive("Pandemonium") > 0)
                {
                    var l = x.Targetable(x.D.FaceUpMonsters.Where(m => x.D.Level(m) <= 4 && x.IsRace(m, "Fiend")));
                    if (await x.Pick(l, "Imprisoned Queen Archfiend: +1000 ATK to which Fiend? (optional)", optional: true) is { } t && x.D.CountActive("Pandemonium") > 0) x.Boost(t, 1000);
                }
            };
        }
        {
            var s = S("Sea Koala");
            s.OncePerTurn = true;
            bool beast(Ctx x) => x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Beast"));
            s.Can = x => Up(x) && beast(x) && x.Targetable(x.OppMonsters().FaceUp()).Any();
            s.Cost = async x => await x.Target(x.OppMonsters().FaceUp(), "Make which monster's ATK 0?");
            s.Run = async x => { if (beast(x) && x.T0 is { } t && t.Valid() && t.FaceUp) SetAtkThisTurn(x, t, 0); };
        }
        {
            var s = S("Dimensional Alchemist");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Deck.Count > 0;
            s.Run = async x => { if (x.My.Deck.FirstOrDefault() is { } c) await x.D.Banish(c, x.Self); if (Up(x)) x.Boost(x.Self, 500); };
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Destroyed, x.Self) && e.From == Loc.Monster && x.Self.Loc == Loc.Grave && x.Was().controller == x.Self.Owner && x.My.Banished.Any(c => c.Data.IsMonster))
                    if (await x.Pick(x.My.Banished.Where(c => c.Data.IsMonster), "Dimensional Alchemist: add a banished monster to your hand? (optional)", optional: true) is { } c) await x.D.ToHand(c, x.Self);
            };
        }
        {
            var s = S("Diskblade Rider");
            s.OncePerTurn = true;
            s.Stats = (x, c, st) => { if (c == x.Self && x.Self.Var("disk") >= x.D.Turn) st.Add(500, 0); };
            s.Can = x => Up(x) && x.Targetable(x.My.Grave.Where(c => c.Data.IsTrap && c.Data.Is("Normal"))).Any();
            s.Cost = async x => await x.Target(x.My.Grave.Where(c => c.Data.IsTrap && c.Data.Is("Normal")), "Banish which Normal Trap?");
            s.Run = async x => { if (x.T0 is { Loc: Loc.Grave } t) { await x.D.Banish(t, x.Self); if (Up(x)) { x.Self.Vars["disk"] = x.D.Turn + 1; x.D.Seq++; } } };
        }
        S("Maniacal Servant").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Standby || e.Player != x.Opp || !Up(x) || !Opt(x) || !x.My.Grave.Any(c => c.Data.IsMonster && c.Data.Attribute == "DARK")) return;
            var l = await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), 0, 99, "Maniacal Servant: banish DARK monsters from your GY (+500 DEF each)?");
            if (l.Count == 0) return;
            UseOpt(x);
            foreach (var c in l) await x.D.Banish(c, x.Self);
            if (Up(x)) x.Boost(x.Self, 0, 500 * l.Count);
        };
        S("Elemental HERO Heat").Stats = (x, c, st) => { if (c == x.Self) st.Add(200 * x.MyMonsters().Count(m => m.FaceUp && NameOf(m).Contains("Elemental HERO")), 0); };

        // ---------------------------------------------------------------- 08 burn / LP
        S("Dark Room of Nightmare").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Damage && e.Player == x.Opp && !e.Battle && e.Other?.Name != "Dark Room of Nightmare" && x.Self.OnField && x.Self.FaceUp) await x.D.Damage(x.Opp, 300, x.Self);
        };
        Spell("Secret Barrel", async x => await x.D.Damage(x.Opp, 200 * (x.Their.Hand.Count + x.Their.FieldCards.Count()), x.Self), x => x.Their.Hand.Count > 0 || x.Their.FieldCards.Any());
        {
            var s = S("Wave-Motion Cannon");
            // Counted from its activation on, also while its effect is negated.
            s.Cost = async x =>
            {
                var c = x.Self; int stay = c.Stint;
                x.D.Watch(int.MaxValue, async e => { if (e.Kind == EvKind.Standby && e.Player == c.Controller && c.OnField && c.FaceUp && c.Stint == stay) c.Inc("wave"); });
            };
            s.AddFx(f =>
            {
                f.Label = "Fire";
                f.Can = x => x.Self.Var("wave") > 0 && x.MaySend(x.Self);
                f.Cost = async x => { x.N = x.Self.Var("wave"); await x.D.ToGrave(x.Self, x.Self); };
                f.Run = async x => await x.D.Damage(1 - x.Link!.Player, 1000 * x.N, x.Self);
            });
            s.Note = "Its counter of your Standby Phases starts when it is activated (the number on the card).";
        }
        Spell("Poison of the Old Man", async x =>
        {
            if (x.N == 0) await x.D.Gain(x.Me, 1200, x.Self);
            else await x.D.Damage(x.Opp, 800, x.Self);
        }, null, async x => x.N = await x.D.ChooseText(x.Me, "Poison of the Old Man", new[] { "Gain 1200 LP", "Inflict 800 damage" }, x.Self));
        Spell("Blast Held by a Tribute", async x =>
        {
            var l = x.OppMonsters().Where(m => m.FaceUp && !m.Defense).ToList();
            int before = l.Count(m => m.Valid());
            await x.D.Destroy(l, x.Self);
            if (l.Any(m => m.Loc != Loc.Monster)) await x.D.Damage(x.Opp, 1000, x.Self);
        }, x => x.Ev is { Kind: EvKind.AttackDeclared, Card: { } a } && a.Controller == x.Opp && a.Summoned == SummonKind.Tribute);
        {
            var s = S("Fuhma Shuriken");
            s.EquipOk = (x, m) => NameOf(m).Contains("Ninja");
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(700, 0); };
            s.On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From is Loc.Spell) await x.D.Damage(x.Opp, 700, x.Self); };
        }
        S("Spell Absorption").On = async (x, e) =>
        {
            if (CardResolved(x, e) is { } l && l.Card.Data.IsSpell) await x.D.Gain(x.Me, 500, x.Self);
        };
        S("Poison Fangs").On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card is { } m && x.IsRace(m, "Beast") && x.Self.OnField && x.Self.FaceUp) await x.D.Damage(x.Opp, 500, x.Self);
        };
        Spell("D.D. Dynamite", async x => await x.D.Damage(x.Opp, 300 * x.Their.Banished.Count, x.Self), x => x.Their.Banished.Count > 0);
        Spell("Token Feastevil", async x =>
        {
            var l = x.AllMonsters().Where(m => m.IsToken).ToList();
            await x.D.Destroy(l, x.Self);
            int n = l.Count(m => m.Loc != Loc.Monster);
            if (n > 0) await x.D.Damage(x.Opp, 300 * n, x.Self);
        }, x => x.Ev is { Kind: EvKind.Summoned, Card: { IsToken: true } } e && e.Arg == (int)SummonKind.Special && x.AllMonsters().Any(m => m.IsToken));
        S("Kozaky's Self-Destruct Button").On = async (x, e) =>
        {
            if (e.Is(EvKind.Destroyed, x.Self) && e.From == Loc.Spell && !x.Was().faceUp) await x.D.Damage(e.Other?.Controller ?? x.Opp, 1000, x.Self);
        };
        Spell("Magical Explosion", async x => await x.D.Damage(x.Opp, 200 * x.My.Grave.Count(c => c.Data.IsSpell), x.Self), x => x.My.Hand.Count == 0 && x.My.Grave.Any(c => c.Data.IsSpell));
        Spell("Full Salvo", async x =>
        {
            var l = x.My.Hand.ToList();
            foreach (var c in l) await x.D.ToGrave(c, x.Self);
            await x.D.Damage(x.Opp, 200 * l.Count(c => c.Loc is not (Loc.Hand or Loc.Banished)), x.Self);   // Macro Cosmos: banished, not sent to the GY
        }, x => x.My.Hand.Any(c => c != x.Self));
        Spell("Royal Writ of Taxation", async x =>
        {
            if (x.Their.Hand.Count == 0) return;
            var c = x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)];
            x.D.Reveal(x.Me, c);
            string name = c.Name; int me = x.Me, opp = x.Opp; var d = x.D; var self = x.Self;
            bool used = false, over = false;
            d.Watch(int.MaxValue, async e =>
            {
                if (over) return;
                if ((e.Kind == EvKind.Summoned && e.Card?.Name == name && e.Card.Controller == opp && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute)
                    || (e.Kind == EvKind.Activated && e.Link?.Card.Name == name && e.Link.Player == opp)) used = true;
                // "by the end of your next turn": settled after everything else in that End Phase
                if (e.Kind == EvKind.EndPhase && e.Player == me) d.Later(d.Turn, Phase.End, async () => { over = true; await d.Damage(used ? me : opp, 1000, self); });
            });
        }, x => x.D.Phase == Phase.Standby && x.D.TurnPlayer == x.Opp && x.Their.Hand.Count > 0);
        Spell("Chain Detonation", async x => { await x.D.Damage(x.Opp, 500, x.Self); await ChainReturn(x); });
        Spell("Chain Strike", async x => await x.D.Damage(x.Opp, 400 * (x.Link?.Number ?? 1), x.Self), x => x.D.Chain.Count >= 1 && !HasSameNameInChain(x));
        Spell("Chain Healing", async x => { await x.D.Gain(x.Me, 500, x.Self); await ChainReturn(x); });
        {
            var s = Spell("Aegis of Gaia", async x => { if (!x.Self.OnField) return; x.Self.Vars["stay"] = 1; await x.D.Gain(x.Me, 3000, x.Self); });
            s.On = async (x, e) => { if (LeftFaceUp(x, e)) await x.D.Damage(x.Was().controller, 3000, x.Self); };
        }
        {
            var s = S("Destructive Draw");
            s.On = async (x, e) =>
            {
                if (LeftFaceUp(x, e)) { await x.D.Damage(x.Was().controller, 3000, x.Self); return; }
                if (!(x.Self.OnField && x.Self.FaceUp)) return;
                if (e.Kind == EvKind.DrawPhase && e.Arg == 0 && e.Amount == 0 && x.D.P(e.Player).Deck.Count > 1 /* the normal draw would lose the Duel */ && !x.D.TurnFlags.Contains($"skipdraw{e.Player}") && await x.D.YesNo(e.Player, "Destructive Draw: draw 1 more card this Draw Phase?", x.Self)) await x.D.Draw(e.Player, 1);
                if (e.Kind == EvKind.EndPhase && e.Player == x.Me) x.D.LoseLp(x.Me, 700);
            };
        }
        Spell("Venom Burn", async x =>
        {
            if (x.T0 is not { Loc: Loc.Monster } t || t.Counters("venom") == 0) return;
            int n = t.Counters("venom");
            AddCounter(x, t, -n, "venom");
            await x.D.Damage(x.Opp, 700 * n, x.Self);
        }, x => x.Targetable(x.AllMonsters().Where(m => m.Counters("venom") > 0)).Any(), async x => await x.Target(x.AllMonsters().Where(m => m.Counters("venom") > 0), "Remove the Venom Counters from which monster?"));
        Spell("Updraft", async x =>
        {
            int n = 0;
            foreach (var c in x.D.FieldCards.Where(c => c.Counters("fog") > 0)) { n += c.Counters("fog"); AddCounter(x, c, -c.Counters("fog"), "fog"); }
            await x.D.Damage(x.Opp, 300 * n, x.Self);
        }, x => x.D.FieldCards.Any(c => c.Counters("fog") > 0));

        // ---------------------------------------------------------------- 09 draw / search
        Spell("Reckless Greed", async x => { await x.D.Draw(x.Me, 2); x.D.SkipDraw(x.Me, 2); }, x => CanDraw(x, 2));
        Spell("Gather Your Mind", x => x.Search(c => c.Name == "Gather Your Mind", "Add Gather Your Mind to your hand"),
            x => Hopt(x) && CanAdd(x, c => c.Name == "Gather Your Mind"), async x => UseHopt(x));
        Spell("Jar Robber", async x => { await x.D.Negate(x.Ev!.Link!, destroy: false); await x.D.Draw(x.Me, 1); },
            x => x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Name == "Pot of Greed" && CanDraw(x, 1));
        Spell("Dragged Down into the Grave", async x =>
        {
            x.D.Reveal(x.Opp, x.My.Hand); x.D.Reveal(x.Me, x.Their.Hand);
            var a = x.Their.Hand.Count > 0 ? await x.D.PickOne(x.Me, x.Their.Hand, "Choose 1 card from your opponent's hand to discard", x.Self) : null;
            var b = x.My.Hand.Count > 0 ? await x.D.PickOne(x.Opp, x.My.Hand, "Choose 1 card from your opponent's hand to discard", x.Self) : null;
            if (a != null) await x.D.Discard(x.Opp, new[] { a }, x.Self);
            if (b != null) await x.D.Discard(x.Me, new[] { b }, x.Self);
            await x.D.Draw(x.Me, 1); await x.D.Draw(x.Opp, 1);
        }, x => x.Their.Hand.Count > 0 && x.My.Hand.Any(c => c != x.Self));
        S("Precious Cards from Beyond").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Tribute && e.Player == x.Me && x.D.LastTributes.Count >= 2 && x.Self.OnField && x.Self.FaceUp) await x.D.Draw(x.Me, 2);
        };
        S("7").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From is Loc.Spell) await x.D.Gain(x.Me, 700, x.Self);
            var sevens = x.My.Spells.Where(c => c != null && c.FaceUp && c.Name == "7" && !x.D.Negated(c)).Cast<Card>().ToList();
            // not while one of them is still being activated, and once (its own draw is an event too)
            if (x.Self.OnField && x.Self.FaceUp && sevens.Count >= 3 && sevens[0] == x.Self && x.Self.Var("sevens") == 0 && !x.D.Chain.Any(l => sevens.Contains(l.Card)))
            {
                x.Self.Vars["sevens"] = 1;
                await x.D.Draw(x.Me, 3);
                await x.D.Destroy(sevens, x.Self);
            }
        };
        Spell("Heavy Slump", async x =>
        {
            foreach (var c in x.Their.Hand.ToList()) await x.D.ToDeck(c, top: true);
            x.D.Shuffle(x.Opp);
            await x.D.Draw(x.Opp, 2);
        }, x => x.Their.Hand.Count >= 8);
        {
            var s = S("Lighten the Load");
            s.AddFx(f =>
            {
                f.Label = "Shuffle a Level 7+ monster, draw 1";
                f.Can = x => Opt(x) && x.My.Hand.Any(c => c.Data.IsMonster && x.D.Level(c) >= 7) && CanDraw(x, 0);
                f.Cost = async x => UseOpt(x);
                f.Run = async x =>
                {
                    if (await x.Pick(x.My.Hand.Where(c => c.Data.IsMonster && x.D.Level(c) >= 7), "Shuffle which Level 7+ monster into your Deck?") is not { } c) return;
                    await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); await x.D.Draw(x.Me, 1);
                };
            });
        }
        {
            var s = S("Spiral Spear Strike");
            static bool Gaia(Card c) => NameOf(c) is "Gaia The Fierce Knight" or "Swift Gaia the Fierce Knight" or "Gaia the Dragon Champion";
            s.Allow = (x, q, c) => q == Q.Piercing && c != null && c.Controller == x.Me && Gaia(c);
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card is { } m && m == x.D.Attacker && NameOf(m) == "Gaia the Dragon Champion" && x.D.AttackTarget is { Defense: true } && x.Self.OnField && x.Self.FaceUp)
                {
                    await x.D.Draw(x.Me, 2);
                    await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
                }
            };
        }
        static IEnumerable<Card> Shifts(Ctx x) => x.MyMonsters().FaceUp().Where(m => CanAdd(x, c => NameOf(c) == NameOf(m)));
        Spell("Generation Shift", async x =>
        {
            if (x.T0 is not { } t || !t.Valid() || !t.FaceUp) return;
            string name = NameOf(t);
            await x.D.Destroy(t, x.Self);
            if (t.Loc != Loc.Monster) await x.Search(c => NameOf(c) == name, $"Add {name} from your Deck to your hand");
        }, x => x.Targetable(Shifts(x)).Any(), async x => await x.Target(Shifts(x), "Destroy which of your monsters?"));
        Spell("Supercharge", async x => await x.D.Draw(x.Me, 2),
            x => AttackOnMe(x) && CanDraw(x, 2) && x.MyMonsters().Any() && x.MyMonsters().All(m => m.FaceUp && x.IsRace(m, "Machine") && NameOf(m).Contains("roid")));
        Spell("Accumulated Fortune", async x => await x.D.Draw(x.Me, 2), x => x.D.Chain.Count >= 3 && !HasSameNameInChain(x) && CanDraw(x, 2));
        S("Card Trader").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Standby || e.Player != x.Me || !x.Self.OnField || !x.Self.FaceUp || x.My.Hand.Count == 0 || !Opt(x) || !CanDraw(x, 0)) return;
            if (await x.Pick(x.My.Hand, "Card Trader: shuffle 1 card into your Deck and draw 1? (optional)", optional: true) is not { } c) return;
            UseOpt(x);
            await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); await x.D.Draw(x.Me, 1);
        };
        {
            var s = S("Lucky Iron Axe");
            s.EquipOk = (x, m) => true;
            s.Stats = (x, c, st) => { if (c == x.Self.EquippedTo) st.Add(500, 0); };
            s.On = async (x, e) => { if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.Other?.Controller == x.Opp && e.From == Loc.Spell && x.Was().faceUp && x.Was().controller == x.Me && x.Self.Loc == Loc.Grave) await x.D.Draw(x.Me, 1); };
        }
        Spell("Legacy of Yata-Garasu", async x => await x.D.Draw(x.Me, x.N), x => CanDraw(x, 1), async x =>
        {
            bool spirit = CanDraw(x, 2) && x.OppMonsters().Any(m => m.FaceUp && IsSpirit(m.Data));
            x.N = spirit && await x.D.ChooseText(x.Me, "Legacy of Yata-Garasu", new[] { "Draw 1 card", "Draw 2 cards (your opponent has a Spirit)" }, x.Self) == 1 ? 2 : 1;
        });
        Spell("Summoner's Art", x => x.Search(c => c.IsNormal() && c.Data.Level >= 5, "Add a Level 5+ Normal Monster to your hand"),
            x => CanAdd(x, c => c.IsNormal() && c.Data.Level >= 5));
        async Flow DrawThenBanish(Ctx x, Func<Card, bool> f, string what)
        {
            await x.D.Draw(x.Me, 2);
            var l = x.My.Hand.Where(f).ToList();
            if (l.Count > 0) { if (await x.Pick(l, $"Banish 1 {what} from your hand") is { } c) await x.D.Banish(c, x.Self); }
            else foreach (var c in x.My.Hand.ToList()) await x.D.ToGrave(c, x.Self);
        }
        Spell("Common Charity", x => DrawThenBanish(x, c => c.IsNormal(), "Normal Monster"), x => CanDraw(x, 2));
        Spell("Allure of Darkness", x => DrawThenBanish(x, c => c.Data.IsMonster && c.Data.Attribute == "DARK", "DARK monster"), x => CanDraw(x, 2));
        Spell("Trade-In", async x => await x.D.Draw(x.Me, 2), x => CanDraw(x, 2) && x.My.Hand.Any(c => c != x.Self && c.Data.IsMonster && x.D.Level(c) == 8),
            async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self && c.Data.IsMonster && x.D.Level(c) == 8), 1, 1, "Discard 1 Level 8 monster"), x.Self));
        S("Veil of Darkness").On = async (x, e) =>
        {
            if (e.Kind != EvKind.Drew || e.Player != x.Me || e.Arg == 0 || !x.Self.OnField || !x.Self.FaceUp) return;
            var drawn = e.Cards!.Where(c => c.Loc == Loc.Hand && c.Data.IsMonster && c.Data.Attribute == "DARK").ToList();
            if (drawn.Count == 0) return;
            var l = await x.PickN(drawn, 0, drawn.Count, "Veil of Darkness: reveal and send DARK monsters you drew to the GY?");
            if (l.Count == 0) return;
            x.D.Reveal(x.Opp, l);
            foreach (var c in l) await x.D.ToGrave(c, x.Self);
            if (l.Any(c => c.Loc is not (Loc.Hand or Loc.Banished)) && CanDraw(x, 1) && await x.Ask("Veil of Darkness: draw 1 card?")) await x.D.Draw(x.Me, 1);
        };
        Spell("The Beginning of the End", async x => await x.D.Draw(x.Me, 3),
            x => CanDraw(x, 3) && !x.D.Necrovalley() && x.My.Grave.Count(c => c.Data.IsMonster && c.Data.Attribute == "DARK") >= 7,
            async x => { foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), 5, 5, "Banish 5 DARK monsters from your GY")) await x.D.Banish(c, x.Self); });
        Spell("Dark Spirit Art - Greed", async x =>
        {
            var spells = x.Their.Hand.Where(c => c.Data.IsSpell).ToList();
            if (spells.Count > 0 && await x.D.YesNo(x.Opp, "Dark Spirit Art - Greed: reveal a Spell Card to negate its draw?", x.Self))
            {
                var c = await x.D.PickOne(x.Opp, spells, "Reveal which Spell Card?", x.Self);
                if (c != null) { x.D.Reveal(x.Me, c); return; }
            }
            await x.D.Draw(x.Me, 2);
        }, x => CanDraw(x, 2) && AttrTributes(x, "DARK").Any(),
        async x => { if (await x.Pick(AttrTributes(x, "DARK"), "Tribute which DARK monster?") is { } t) await x.D.Tribute(t, x.Self); });
        Spell("Golden Bamboo Sword", async x => await x.D.Draw(x.Me, 2), x => CanDraw(x, 2) && x.My.Spells.Any(c => c != null && c.FaceUp && c.Name.Contains("Bamboo Sword") && c.Data.Is("Equip")));
        {
            var s = S("Mystical Cards of Light");
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.DrawPhase || e.Player != x.Me || !x.Self.OnField || !x.Self.FaceUp || e.Arg != 0 || x.My.Deck.Count < 2 || x.D.TurnFlags.Contains($"skipdraw{x.Me}") || x.D.TurnFlags.Contains($"draw2{x.Me}")) return;
                if (!x.My.Spells.Any(c => c != null && c != x.Self && c.FaceUp && c.Name == "Mystical Cards of Light")) return;
                if (await x.Ask("Mystical Cards of Light: draw 2 cards instead of 1?")) x.D.TurnFlags.Add($"draw2{x.Me}");
            };
            s.Note = "It takes away 1 of your free Spell & Trap Zones: the last free one, shown on the field.";
        }
    }

    /// Spirit monsters: "Cannot be Special Summoned" + return to the hand in the End Phase.
    internal static bool IsSpirit(CardData d) => d.IsMonster && d.Desc.Contains("Cannot be Special Summoned", StringComparison.OrdinalIgnoreCase) && (d.Desc.Contains("End Phase of the turn", StringComparison.OrdinalIgnoreCase) || d.Desc.Contains("Once per turn, during the End Phase", StringComparison.OrdinalIgnoreCase) /* Tsukuyomi */) && d.Desc.Contains("return", StringComparison.OrdinalIgnoreCase);   // old print: "returns to the owner's hand" (Yata-Garasu)
}
