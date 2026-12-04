namespace PoC.Engine;

// 3.0 expansion, test groups 03-06: direct attack / attack twice / piercing, hand-discard triggers,
// cannot be attacked / targeted, summon triggers (labs game/labs/03..06).
// Not here yet: Mutant Mindmaster (it attacks with the stolen monster instead: needs an attacker swap in the engine).
public static partial class Scripts
{
    /// Familiar-Possessed: Special Summon from the hand or Deck by sending its Charmer + 1 other face-up monster of the
    /// Attribute to the GY; piercing when Summoned that way.
    internal static void FamiliarPossessed(string name, string charmer, string attr)
    {
        var s = S(name);
        IEnumerable<Card> Ch(Ctx x) => x.MyMonsters().Where(m => m.FaceUp && NameOf(m) == charmer);
        s.ProcFromDeck = true;
        s.ProcCan = x => x.Self.Loc is Loc.Hand or Loc.Deck && Ch(x).Any() && x.MyMonsters().Count(m => m.FaceUp && x.IsAttr(m, attr)) >= 2;
        s.Proc = async x =>
        {
            var a = await x.Pick(Ch(x), $"Send {charmer} to the GY");
            var b = await x.Pick(x.MyMonsters().Where(m => m != a && m.FaceUp && x.IsAttr(m, attr)), $"Send 1 other face-up {attr} monster to the GY");
            if (a == null || b == null) return;
            bool deck = x.Self.Loc == Loc.Deck;
            await x.D.ToGrave(a, x.Self); await x.D.ToGrave(b, x.Self);
            await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            if (deck) x.D.Shuffle(x.Me);
        };
        s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self && x.Self.SummonedBy == x.Self.Name;
    }

    /// Discarded from the hand to the GY by an opponent's card effect.
    static bool DiscardedByOpp(Ctx x, Ev e) => e.Kind == EvKind.Discarded && e.Cards?.Contains(x.Self) == true && !e.Cost && e.Other?.Controller == x.Opp && x.Self.Loc == Loc.Grave;

    static bool DirectHit(Ctx x, Ev e) => e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && x.D.AttackTarget == null;

    static void CardsPX03(CardDb db)
    {
        // ---------------------------------------------------------------- 03 direct attack / attack twice / piercing
        {
            var s = S("Gray Wing");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && x.Self.Var("twice") == x.D.Turn;
            s.Can = x => x.D.Phase == Phase.Main1 && x.My.Hand.Count > 0 && x.Self.Var("twice") != x.D.Turn;
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
            s.Run = async x => { if (Up(x)) x.Self.Vars["twice"] = x.D.Turn; };
        }
        DirectAttacker("Nightmare Horse");
        DirectAttacker("Servant of Catabolism");
        {
            var s = DirectAttacker("Mucus Yolk");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(x.Self.Var("yolk"), 0); };
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp) x.Self.Vars["yolkdue"] = x.Self.Var("yolkdue") + 1000;
                if (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x) && x.Self.Var("yolkdue") > 0) { x.Self.Vars["yolk"] = x.Self.Var("yolk") + x.Self.Var("yolkdue"); x.Self.Vars["yolkdue"] = 0; x.D.Seq++; }
            };
        }
        {
            var s = S("Mataza the Zapper");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self;
            s.Forbid = (x, q, c) => q == Q.ChangeControl && c == x.Self && Up(x);
        }
        S("Amphibious Bugroth MK-3").Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && x.D.CountActive("Umi") > 0;
        S("Rocket Jumper").Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && x.OppMonsters().Any() && x.OppMonsters().All(m => m.Defense) && !x.Spells(x.Opp).Any();
        {
            var s = DirectAttacker("Raging Flame Sprite");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(x.Self.Var("flame"), 0); };
            s.On = async (x, e) => { if (DirectHit(x, e)) { x.Self.Vars["flame"] = x.Self.Var("flame") + 1000; x.D.Seq++; } };
        }
        S("Shadowslayer").Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && x.OppMonsters().Any() && x.OppMonsters().All(m => m.Defense);
        {
            var s = S("Master Monk");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by == x.Self;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Any(m => NameOf(m) == "Monk Fighter");
            s.Proc = async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => NameOf(m) == "Monk Fighter"), "Tribute which Monk Fighter?") is not { } t) return;
                await x.D.Tribute(t, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self;
        }
        {
            var s = S("Exarion Universe");
            s.Stats = (x, c, st) => { if (c == x.Self && x.Self.Var("exa") == x.D.Turn) st.Add(-400, 0); };
            s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self && x.Self.Var("exa") == x.D.Turn;
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.AttackDeclared && e.Card == x.Self && e.Other is { Defense: true } && x.Self.Var("exa") != x.D.Turn
                    && await x.Ask("Exarion Universe: lose 400 ATK to inflict piercing damage this turn?")) { x.Self.Vars["exa"] = x.D.Turn; x.D.Seq++; }
            };
        }
        FamiliarPossessed("Familiar-Possessed - Aussa", "Aussa the Earth Charmer", "EARTH");
        FamiliarPossessed("Familiar-Possessed - Wynn", "Wynn the Wind Charmer", "WIND");
        FamiliarPossessed("Familiar-Possessed - Eria", "Eria the Water Charmer", "WATER");
        {
            var s = S("Majestic Mech - Goryu");
            s.TributesNeeded = x => 1;
            s.NoSet = true;
            s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute) x.Self.Vars["goryu"] = 1;
                if (e.Kind == EvKind.EndPhase && Up(x) && x.Self.Var("goryu") == 1) await x.D.ToGrave(x.Self, x.Self);
            };
            s.Note = "Always Tribute Summoned with 1 Tribute (the 1-Tribute way), so it always goes to the GY in the End Phase.";
        }
        {
            var s = S("Sonic Shooter");
            s.Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && x.Their.Spells.All(z => z == null);
            s.BattleDamage = (x, src, to, dmg) => src == x.Self && to == x.Opp && x.D.AttackTarget == null ? x.Self.Data.Atk : dmg;
        }
        foreach (var n in new[] { "Combo Fighter", "Combo Master" })
        {
            var s = S(n);
            s.AlwaysActive = true;   // watches chains from the hand too
            s.On = async (x, e) => { if (e.Kind == EvKind.Activated && x.D.Chain.Count >= 2 && x.D.TurnPlayer == x.Me && x.D.Phase == Phase.Main1) x.D.Flags[$"combo{x.Me}"] = x.D.Turn; };
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && x.D.Flags.GetValueOrDefault($"combo{x.Me}") == x.D.Turn;
        }
        {
            var s = S("Alien Infiltrator");
            s.OncePerTurn = true;
            static IEnumerable<int> Free(Ctx x) => new[] { x.Self.Zone - 1, x.Self.Zone + 1 }.Where(z => z is >= 0 and <= 4 && x.My.Monsters[z] == null);
            s.Can = x => Up(x) && Free(x).Any();
            s.Run = async x =>
            {
                var free = Free(x).ToList();
                if (!Up(x) || free.Count == 0) return;
                int to = free.Count == 1 ? free[0] : free[await x.D.ChooseText(x.Me, "Move to which zone?", free.Select(z => z < x.Self.Zone ? "Left" : "Right").ToList(), x.Self)];
                x.My.Monsters[x.Self.Zone] = null; x.My.Monsters[to] = x.Self; x.Self.Zone = to; x.D.Seq++;
            };
            s.Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && x.Self.Zone >= 0 && x.Their.Monsters[4 - x.Self.Zone] == null && x.Their.Spells[4 - x.Self.Zone] == null;
            s.Note = "Its column is its own zone and the opponent's zones across from it (Monster and Spell & Trap).";
        }
        {
            var s = S("Ancient Gear Gadjiltron Dragon");
            s.Forbid = LocksDuringAttack;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute)
                    foreach (var g in new[] { "Green Gadget", "Red Gadget", "Yellow Gadget" })
                        if (x.D.LastTributes.Any(t => t.Name == g)) x.Self.Vars[g] = 1;
                if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && x.Self.Var("Red Gadget") == 1) await x.D.Damage(x.Opp, 400, x.Self);
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other?.Owner == x.Opp && x.Self.Var("Yellow Gadget") == 1) await x.D.Damage(x.Opp, 600, x.Self);
            };
            s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self && x.Self.Var("Green Gadget") == 1;
        }
        {
            var s = S("Neo-Parshath, the Sky Paladin");
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.MyMonsters().Any(m => NameOf(m) == "Airknight Parshath");
            s.Proc = async x =>
            {
                if (await x.Pick(x.MyMonsters().Where(m => NameOf(m) == "Airknight Parshath"), "Tribute which Airknight Parshath?") is not { } t) return;
                await x.D.Tribute(t, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self;
            s.Stats = (x, c, st) => { if (c == x.Self && x.D.CountActive("The Sanctuary in the Sky") > 0 && x.My.Lp > x.Their.Lp) st.Add(x.My.Lp - x.Their.Lp, x.My.Lp - x.Their.Lp); };
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp) await x.D.Draw(x.Me, 1); };
        }
        {
            var s = GeminiCard("Grasschopper");
            s.AttackEach = true;   // Duel.AttacksEach: a Gemini attacks each only once Gemini Summoned
        }
        {
            var s = GeminiCard("Chthonian Emperor Dragon");
            s.Allow = (x, q, c) => q == Q.DoubleAttack && c == x.Self && GeminiOn(x);
        }
        {
            var s = GeminiCard("Shadow Delver");
            s.OncePerTurn = true;
            s.Can = x => GeminiOn(x) && x.MyMonsters().Any(m => m.FaceUp && x.D.Level(m) <= 4 && x.IsAttr(m, "DARK"));
            s.Run = async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.D.Level(m) <= 4 && x.IsAttr(m, "DARK")), "Which DARK monster attacks directly this turn?") is { } t) t.Vars["direct"] = x.D.Turn; };
        }
        {
            var s = DirectAttacker("Goblin Black Ops");
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.AttackDeclared && e.Card == x.Self) x.Self.Vars["attacked"] = x.D.Turn;
                if (e.Kind == EvKind.BattleEnd && Up(x) && x.Self.Var("attacked") == x.D.Turn && !x.Self.Defense)
                { await x.D.ChangePosition(x.Self, true); x.Self.Vars["nochangepos"] = x.D.Turn + 2; }
            };
        }
        {
            var s = DirectAttacker("Unifrog");
            s.On = async (x, e) =>
            {
                if (!DirectHit(x, e) || !x.MyMonsters().Any(m => m.FaceUp && m != x.Self && NameOf(m).Contains("Frog") && NameOf(m) is not ("Frog the Jam" or "Unifrog"))) return;
                if (await x.Pick(x.Spells(x.Opp), "Unifrog: destroy 1 Spell/Trap? (optional)", optional: true) is { } t) await x.D.Destroy(t, x.Self);
            };
        }
        {
            var s = S("Elemental HERO Knospe");
            bool hero(Ctx x) => x.MyMonsters().Any(m => m != x.Self && m.FaceUp && NameOf(m).Contains("Elemental HERO"));
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(x.Self.Var("knospe"), -x.Self.Var("knospe")); };
            s.On = async (x, e) => { if (e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp) { x.Self.Vars["knospe"] = x.Self.Var("knospe") + 100; x.D.Seq++; } };
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && hero(x);
            s.Allow = (x, q, c) => q == Q.DirectAttack && c == x.Self && hero(x);
        }

        // ---------------------------------------------------------------- 04 discarded by the opponent
        S("Elephant Statue of Disaster").On = async (x, e) => { if (DiscardedByOpp(x, e)) await x.D.Damage(x.Opp, 2000, x.Self); };
        S("Elephant Statue of Blessing").On = async (x, e) => { if (DiscardedByOpp(x, e)) await x.D.Gain(x.Me, 2000, x.Self); };
        S("Regenerating Mummy").On = async (x, e) => { if (DiscardedByOpp(x, e)) await x.D.ToHand(x.Self, x.Self); };

        // ---------------------------------------------------------------- 05 cannot be attacked / targeted
        S("Gora Turtle").Forbid = (x, q, c) => q == Q.Attack && c != null && Up(x) && x.Atk(c) >= 1900;
        {
            var s = S("Soul-Absorbing Bone Tower");
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Zombie"));
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Summoned && e.Arg == (int)SummonKind.Special && Up(x) && e.Card is { } m && x.IsRace(m, "Zombie"))
                    foreach (var c in x.Their.Deck.Take(2).ToList()) await x.D.ToGrave(c, x.Self);
            };
        }
        {
            var s = S("Emissary of the Oasis");
            bool small(Ctx x, Card? m) => m != null && m.Data.IsNormalMonster && x.D.Level(m) <= 3;
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m.FaceUp && small(x, m));
            s.BattleDamage = (x, src, to, dmg) => Up(x) && to == x.Me && (small(x, x.D.Attacker) || small(x, x.D.AttackTarget)) ? 0 : dmg;
        }
        {
            var s = S("Solar Flare Dragon");
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Pyro"));
            s.On = async (x, e) => { if (e.Kind == EvKind.EndPhase && e.Player == x.Me && Up(x)) await x.D.Damage(x.Opp, 500, x.Self); };
        }
        {
            var s = S("Arcane Archer of the Forest");
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m.FaceUp && x.IsRace(m, "Plant"));
            s.Can = x => Up(x) && x.MyMonsters().Any(m => m.FaceUp && x.IsRace(m, "Plant")) && x.AllSpells().Any();
            s.Cost = async x => { if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.IsRace(m, "Plant")), "Tribute which Plant?") is { } t) await x.D.Tribute(t, x.Self); };
            s.Run = async x => { if (await x.Pick(x.AllSpells(), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); };
        }
        {
            var s = S("Harpie Lady 3");
            s.TreatedAs = "Harpie Lady"; s.TreatedAlways = true;
            s.On = async (x, e) =>
            {
                if (e.Kind != EvKind.AfterDamage || !Up(x)) return;
                var foe = e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null;
                if (foe == null || foe.Controller != x.Opp) return;
                int until = x.D.TurnPlayer == x.Opp ? x.D.Turn + 4 : x.D.Turn + 3;   // the opponent's next 2 turns
                x.D.Linger(until, (q, c, p) => q == Q.Attack && c == foe);
            };
        }
        S("Teva").On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Tribute) { int opp = x.Opp, turn = x.D.Turn; x.D.Linger(turn + 1, (q, c, p) => q == Q.Attack && c?.Controller == opp); } };
        {
            var s = S("Hunter Owl");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(500 * x.MyMonsters().Count(m => m.FaceUp && x.IsAttr(m, "WIND")), 0); };
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsAttr(m, "WIND"));
        }
        {
            var s = S("Freya, Spirit of Victory");
            s.Stats = (x, c, st) => { if (c.Controller == x.Me && st.Race == "Fairy") st.Add(400, 400); };
            s.Forbid = (x, q, c) => q == Q.BeAttacked && c == x.Self && Up(x) && x.MyMonsters().Any(m => m.FaceUp && NameOf(m) != "Freya, Spirit of Victory" && x.IsRace(m, "Fairy"));
        }
        {
            var s = S("Phantom Skyblaster");
            static IEnumerable<Card> Sky(Ctx x) => x.MyMonsters().Where(m => m.FaceUp && NameOf(m).Contains("Skyblaster"));
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute, SummonKind.Flip) && x.D.FreeMonsterZones(x.Me) > 0)
                {
                    int max = Math.Min(x.MyMonsters().Count(), x.D.FreeMonsterZones(x.Me));
                    int n = await x.D.ChooseText(x.Me, "Phantom Skyblaster: how many Skyblaster Tokens?", Enumerable.Range(0, max + 1).Select(i => i.ToString()).ToList(), x.Self);
                    for (int i = 0; i < n; i++) await x.D.SpecialSummon(x.D.MakeToken("Skyblaster Token", x.Me, 500, 500, "DARK", "Fiend", 4), x.Me, false, by: x.Self);
                }
                if (e.Kind == EvKind.Standby && e.Player == x.Me && Up(x) && Hopt(x) && Sky(x).Any() && await x.Ask($"Phantom Skyblaster: inflict {300 * Sky(x).Count()} damage (your Skyblasters can't attack this turn)?"))
                {
                    UseHopt(x);
                    int me = x.Me, turn = x.D.Turn;
                    await x.D.Damage(x.Opp, 300 * Sky(x).Count(), x.Self);
                    x.D.Linger(turn, (q, c, p) => q == Q.Attack && c?.Controller == me && NameOf(c).Contains("Skyblaster"));
                }
            };
        }
        {
            var s = S("Superancient Deepsea King Coelacanth");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.My.Hand.Count > 0 && x.D.FreeMonsterZones(x.Me) > 0 && x.My.Deck.Any(c => c.Data.IsMonster && c.Data.Race == "Fish" && c.Data.Level <= 4);
            s.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand, 1, 1, "Discard 1 card"), x.Self);
            s.Run = async x =>
            {
                foreach (var f in x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Fish" && c.Data.Level <= 4 && !c.Data.IsRitual).ToList())
                {
                    if (x.D.FreeMonsterZones(x.Me) == 0) break;
                    if (!await x.D.SpecialSummon(f, x.Me, false, by: x.Self)) continue;
                    x.D.Flags[$"neg{f.Uid}"] = 1;
                    var m = f; int turn = x.D.Turn;
                    x.D.Linger(int.MaxValue, (q, c, p) => q == Q.Attack && c == m && m.Loc == Loc.Monster);
                }
                x.D.Shuffle(x.Me);
            };
            s.AddFx(f =>
            {
                f.Label = "Negate (Tribute a Fish)"; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => Up(x) && x.Ev is { Kind: EvKind.Activated, Link: { } l } && l.X.T.Contains(x.Self) && x.MyMonsters().Any(m => m != x.Self && x.IsRace(m, "Fish"));
                f.Cost = async x => { if (await x.Pick(x.MyMonsters().Where(m => m != x.Self && x.IsRace(m, "Fish")), "Tribute which Fish?") is { } t) await x.D.Tribute(t, x.Self); };
                f.Run = async x => await x.D.Negate(x.Ev!.Link!);
            });
            s.Note = "The Fish it summons stay negated (in any location) and can't attack while on the field.";
        }

        // ---------------------------------------------------------------- 06 summon triggers
        OnSummon("Byser Shock", async x =>
        {
            foreach (var c in x.D.FieldCards.Where(c => !c.FaceUp && c != x.Self).ToList()) await x.D.ToHand(c, x.Self);
        });
        Script FlipSummoned(string name, Func<Ctx, Flow> run)
        {
            var s = S(name);
            FlipDown(s);
            s.On = (x, e) => e.Is(EvKind.Summoned, x.Self) && e.Arg == (int)SummonKind.Flip ? run(x) : Flow.Done;
            return s;
        }
        FlipSummoned("Des Lacooda", x => x.D.Draw(x.Me, 1));
        FlipSummoned("Swarm of Scarabs", async x => { if (await x.Pick(x.Targetable(x.OppMonsters()), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); });
        FlipSummoned("Stealth Bird", x => x.D.Damage(x.Opp, 1000, x.Self));
        FlipSummoned("Guardian Statue", async x => { if (await x.Pick(x.OppMonsters(), "Return which monster to the hand?") is { } t) await x.D.ToHand(t, x.Self); });
        FlipSummoned("Medusa Worm", async x => { if (await x.Pick(x.OppMonsters(), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); });
        {
            var s = FlipSummoned("Great Spirit", async x =>
            {
                if (await x.Pick(x.D.FaceUpMonsters.Where(m => x.IsAttr(m, "EARTH")), "Switch the original ATK and DEF of which EARTH monster? (optional)", optional: true) is { } t)
                { t.Vars["swapturn"] = x.D.Turn; x.D.Seq++; }
            });
            s.Can = x => Up(x) && x.D.Phase is Phase.Main1 or Phase.Main2;
            // the swap itself is the engine's "swapturn" (Duel.StatCore)
        }
        S("Chopman the Desperate Outlaw").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Summoned, x.Self) || e.Arg != (int)SummonKind.Flip) return;
            if (await x.Pick(x.My.Grave.Where(c => c.Data.IsSpell && c.Data.Is("Equip") && (Get(c.Data)?.EquipOk?.Invoke(x.D.X(c), x.Self) ?? true)), "Equip which Equip Spell from your GY? (optional)", optional: true) is { } eq && x.My.Spells.Any(z => z == null))
                await x.D.Equip(eq, x.Self);
        };
        foreach (var n in new[] { "Eagle Eye", "Invasion of Flames", "Creeping Doom Manta", "Tactical Espionage Expert" }) S(n).NoTrapsOnSummon = true;
        {
            var s = S("D.D. Guide");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) await x.D.TakeControl(x.Self, x.Opp);
                if (e.Kind == EvKind.EndPhase && Up(x) && x.My.Grave.Any())
                {
                    var c = await x.D.PickOne(x.Opp, x.My.Grave, "D.D. Guide: banish 1 card from its controller's Graveyard", x.Self);
                    if (c != null) await x.D.Banish(c, x.Self);
                }
            };
        }
        OnSummon("Volcanic Rocket", async x =>
        {
            if (await x.Pick(x.My.Deck.Concat(x.My.Grave).Where(c => c.Name.Contains("Blaze Accelerator")), "Add a Blaze Accelerator card to your hand? (optional)", optional: true) is { } c)
            { bool deck = c.Loc == Loc.Deck; await x.D.ToHand(c, x.Self); if (deck) x.D.Shuffle(x.Me); }
        });
        OnSummon("Armageddon Knight", async x =>
        {
            if (await x.Pick(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Send a DARK monster from your Deck to the GY? (optional)", optional: true) is { } c)
            { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Me); }
        });
    }
}
