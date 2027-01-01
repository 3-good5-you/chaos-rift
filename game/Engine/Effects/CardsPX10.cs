namespace PoC.Engine;

// 3.0 expansion, test group 29: battle-result effects (lab game/labs/29-battle-result-effects.bat).
public static partial class Scripts
{
    static bool Killed(Ctx x, Ev e) => e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { } v && x.BeatTheirs(e);
    /// Its ATK with an original ATK of 200 (Cat's Ear Tribe); The Wicked Dreadroot halves the result.
    static int From200(Ctx x, Card c)
    {
        var st = x.D.StatOf(c);
        int half = x.D.FaceUpMonsters.Count(m => m != c && Get(m.Data)?.HalvesOthers == true && !x.D.Negated(m));
        return Math.Max(0, 200 + ((st.BaseAtk + st.Atk) << half) - st.BaseAtk) >> half;
    }
    static bool KilledToGy(Ctx x, Ev e) => Killed(x, e) && e.Other!.Loc == Loc.Grave;
    static bool DiedInBattle(Ctx x, Ev e) => e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc == Loc.Grave;
    static bool HitOpp(Ctx x, Ev e) => e.Kind == EvKind.BattleDamage && e.Card == x.Self && e.Player == x.Opp && e.Amount > 0;
    /// Still there once this battle's dead are gone: what a Gemini Summon or its own Summon gave it is lost in the GY.
    static bool Outlives(Ctx x) => Up(x) && !x.D.Dying.Contains(x.Self);
    /// "When your opponent Special Summons a monster (except during the Damage Step)": who Summons it counts, not whose field it goes to (Lava Golem).
    static bool OppSpecials(Ctx x) => !x.D.InDamageStep && x.Ev is { Kind: EvKind.Summoned } e && e.Summoner == x.Opp;
    static Flow RandomDiscard(Ctx x, int p, int n = 1)
    {
        var (left, hit) = (x.D.P(p).Hand.ToList(), new List<Card>());
        for (; n > 0 && left.Count > 0; n--) { var c = left[x.D.Rng.Int(left.Count)]; left.Remove(c); hit.Add(c); }
        return hit.Count == 0 ? Flow.Done : x.D.Discard(p, hit, x.Self, random: true);
    }
    static void Piercer(Script s) => s.Allow = (x, q, c) => q == Q.Piercing && c == x.Self;
    /// "If this card attacks, it is changed to Defense Position at the end of the Battle Phase, and its battle position cannot be changed until the end of your next turn."
    static void TiredAfterAttack(Script s, Func<Ctx, bool>? on = null)
    {
        var prev = s.On;
        s.On = async (x, e) =>
        {
            if (prev != null) await prev(x, e);
            if (on != null && !on(x)) return;
            if (e.Kind == EvKind.AttackDeclared && e.Card == x.Self) x.Self.Vars["attacked"] = x.D.Turn;
            if (e.Kind == EvKind.BattleEnd && Up(x) && x.Self.Var("attacked") == x.D.Turn) { if (!x.Self.Defense) await x.D.ChangePosition(x.Self, true); x.Self.Vars["nochangepos"] = x.D.Turn + 2; }
        };
    }
    /// Victory Viper's Option Token (also by Power Capsule): always the Viper's numbers, and it goes when the Viper isn't face-up on the field any more.
    static bool MayOption(Ctx x) => x.D.FreeMonsterZones(x.Me) > 0 && x.MaySummon("LIGHT", "Machine", 4);
    static async Flow OptionToken(Ctx x, Card viper)
    {
        var tok = x.D.MakeToken("Option Token", x.Me, x.Atk(viper), x.Def(viper), x.D.Attr(viper), x.D.Race(viper), x.D.Level(viper));
        if (await x.D.SpecialSummon(tok, x.Me, await x.D.ChoosePosition(x.Me, tok), by: x.Self) && viper.Loc == Loc.Monster) Tie(x.D.X(tok), viper);
        var d = x.D; d.Watch(int.MaxValue, async ev => { if (tok.Loc == Loc.Monster && !(viper.Loc == Loc.Monster && viper.FaceUp)) await d.ToGrave(tok); });
    }
    static void StrikeAgain(Ctx x) { if (x.Self.Var("again") != x.D.Turn) { x.Self.Vars["again"] = x.D.Turn; x.Self.Attacks--; } }

    static readonly string[] HunterRaces = { "Aqua", "Beast", "Beast-Warrior", "Dinosaur", "Divine-Beast", "Dragon", "Fairy", "Fiend", "Fish", "Insect", "Machine", "Plant", "Psychic", "Pyro", "Reptile", "Rock", "Sea Serpent", "Spellcaster", "Thunder", "Warrior", "Winged Beast", "Zombie" };
    static readonly string[] Attrs = { "LIGHT", "DARK", "WATER", "FIRE", "EARTH", "WIND" };

    static void CardsPX10(CardDb db)
    {
        {
            var s = S("Lesser Fiend");
            s.AlsoIn = new[] { "Archfiend" };
            s.BattleBanish = (x, m) => true;
        }
        {
            var s = S("The Hunter with 7 Weapons");
            s.On = async (x, e) => { if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute)) x.Self.Vars["hunt"] = 1 + await x.D.ChooseText(x.Me, "Declare a Type", HunterRaces, x.Self); };
            s.CalcAtk = (x, c, vs, atk) => c == x.Self && vs != null && x.Self.Var("hunt") > 0 && x.D.Race(vs) == HunterRaces[x.Self.Var("hunt") - 1] ? atk + 1000 : atk;
            s.DeclaresTheirs = true;
        }
        {
            var s = S("Dark Ruler Ha Des");
            s.BattleNegate = (x, w, d) => w.Controller == x.Me && x.IsRace(w, "Fiend") && Up(x);
            s.Note = "It can't be Special Summoned from the GY (its Summon from the GY is refused).";
            s.SummonOk = (x, by, k) => x.Self.Loc != Loc.Grave;
        }
        OnSummon("Ryu-Kishin Clown", async x => { if (await x.Pick(x.Targetable(x.D.FaceUpMonsters), "Change which monster's battle position?") is { } t) await x.D.ChangePosition(t, !t.Defense, by: x.Self); });
        S("Twin-Headed Wolf").BattleNegate = (x, w, d) => w == x.Self && IsFlipMonster(d) && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Fiend"));
        {
            var s = SpiritLike("Fushi No Tori");
            var on = s.On;
            s.On = async (x, e) => { if (on != null) await on(x, e); if (HitOpp(x, e)) await x.D.Gain(x.Me, e.Amount, x.Self); };
        }
        S("Winged Sage Falcos").On = async (x, e) =>
        {
            // also one that attacked it: every Attack Position monster that is destroyed was face-up
            if (KilledToGy(x, e) && e.Other!.Owner == x.Opp && x.D.Flags.GetValueOrDefault($"lastdef{e.Other.Uid}") == 0 && !x.D.NecroLocked(x.Opp) && await x.Ask("Winged Sage Falcos: put the destroyed monster on top of its Deck?")) await x.D.ToDeck(e.Other!, top: true);
        };
        OnBattleDeath("Birdface", x => x.Search(c => NameOf(c) == "Harpie Lady" || c.Name == "Harpie Lady", "Add a Harpie Lady to your hand? (optional)", optional: true));
        {
            var s = S("Royal Keeper");
            FlipDown(s);
            s.On = async (x, e) => { if (e.Is(EvKind.Flipped, x.Self) && e.Arg == 0) x.Boost(x.Self, 300, 300); };
        }
        S("Gravekeeper's Vassal").EffectDamage = true;
        S("Dark Scorpion Burglars").On = async (x, e) =>
        {
            if (HitOpp(x, e) && x.Their.Deck.Any(c => c.Data.IsSpell) && await x.D.PickOne(x.Opp, x.Their.Deck.Where(c => c.Data.IsSpell), "Send 1 Spell Card from your Deck to the GY", x.Self) is { } c)
            { await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Opp); }
        };
        S("Mystical Knight of Jackal").On = async (x, e) => { if (KilledToGy(x, e) && e.Other!.Owner == x.Opp && !x.D.NecroLocked(x.Opp) && await x.Ask("Mystical Knight of Jackal: return it to the top of your opponent's Deck?")) await x.D.ToDeck(e.Other!, top: true); };
        S("Yomi Ship").On = async (x, e) => { if (DiedInBattle(x, e) && e.Other is { Loc: Loc.Monster } k) await x.D.Destroy(k, x.Self); };
        S("Helping Robo for Combat").On = async (x, e) =>
        {
            if (!Killed(x, e) || x.D.Forbidden(Q.Draw, null, x.Me)) return;
            await x.D.Draw(x.Me, 1);
            if (await x.Pick(x.My.Hand, "Return which card to the bottom of your Deck?") is { } c) await x.D.ToDeck(c, top: false);
        };
        S("Dark Scorpion - Cliff the Trap Remover").On = async (x, e) =>
        {
            if (!HitOpp(x, e)) return;
            var prey = x.Targetable(x.AllSpells()).ToList();
            var opts = new List<string> { "Nothing" };
            if (x.Their.Deck.Count >= 2) opts.Insert(0, "Mill the top 2 of their Deck");
            if (prey.Count > 0) opts.Insert(prey.Any(c => c.Controller == x.Opp) ? 0 : 1, "Destroy 1 Spell/Trap");   // the CPU takes the first
            var k = opts[await x.D.ChooseText(x.Me, "Cliff the Trap Remover", opts, x.Self)];
            if (k.StartsWith("Destroy") && await x.Pick(prey, "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self);
            if (k.StartsWith("Mill")) foreach (var c in x.Their.Deck.Take(2).ToList()) await x.D.ToGrave(c, x.Self);
        };
        S("Great Phantom Thief").On = async (x, e) =>
        {
            if (!HitOpp(x, e) || x.Their.Hand.Count == 0) return;
            string n = (await DeclareName(x, "Great Phantom Thief: declare 1 card name")).Name;
            x.D.Reveal(x.Me, x.Their.Hand);
            await x.D.Discard(x.Opp, x.Their.Hand.Where(c => c.Name == n || NameOf(c) == n).ToList(), x.Self);
        };
        foreach (var n in new[] { "Amazoness Fighter", "Monk Fighter" }) S(n).Allow = (x, q, c) => q == Q.NoBattleDamageToController && c == x.Self;
        // the ORIGINAL ATK becomes 200: what was added to it stays (nothing changes on an ATK that "becomes X")
        S("Cat's Ear Tribe").CalcAtk = (x, c, vs, atk) => vs == x.Self && c.Controller == x.Opp && x.D.TurnPlayer == x.Opp && c.Var("setatkturn") != x.D.Turn ? atk - x.Atk(c) + From200(x, c) : atk;
        OnBattleDeath("Pixie Knight", async x =>
        {
            if (!x.D.NecroLocked(x.Me) && x.My.Grave.Any(c => c.Data.IsSpell) && await x.D.PickOne(x.Opp, x.My.Grave.Where(c => c.Data.IsSpell), "Pixie Knight: put which Spell from their GY on top of their Deck?", x.Self) is { } c) await x.D.ToDeck(c, top: true);
        });
        S("Decayed Commander").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute) && x.My.Hand.Any(c => c.Name == "Zombie Tiger"))
                await SummonPick(x, x.My.Hand.Where(c => c.Name == "Zombie Tiger"), "Special Summon Zombie Tiger? (optional)", optional: true);
            if (DirectHit(x, e)) await RandomDiscard(x, x.Opp);
        };
        foreach (var n in new[] { "Thousand Needles", "Two Thousand Needles" })
            S(n).On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && e.Other == x.Self && x.Self.Defense && e.Card is { Loc: Loc.Monster } a && x.Def(x.Self) > x.Atk(a)) await x.D.Destroy(a, x.Self); };
        {
            var s = S("Guardian Baou");
            OnlyWith(s, "Wicked-Breaking Flamberge - Baou");
            s.On = async (x, e) => { if (KilledToGy(x, e)) Gain(x, x.Self, 1000); };
            s.BattleNegate = (x, w, d) => w == x.Self;
        }
        S("Getsu Fuhma").On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { Loc: Loc.Monster } f && f.FaceUp && (x.IsRace(f, "Fiend") || x.IsRace(f, "Zombie"))) await x.D.Destroy(f, x.Self); };
        // "Must first be Special Summoned by banishing 1 <attr/type> monster from your GY"
        Script BanishProc(string name, Func<Card, bool> f, string what, int n = 1)
        {
            var s = S(name);
            s.NoNormalSummon = true;
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.My.Grave.Count(c => c.Data.IsMonster && f(c)) >= n && CanBanishGrave(x);
            s.Proc = async x =>
            {
                foreach (var c in await x.PickN(x.My.Grave.Where(c => c.Data.IsMonster && f(c)), n, n, $"Banish {n} {what} from your GY")) await x.D.Banish(c, x.Self);
                await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self);
            };
            return s;
        }
        BanishProc("Inferno", c => c.Data.Attribute == "FIRE", "FIRE monster").On = async (x, e) => { if (KilledToGy(x, e)) await x.D.Damage(x.Opp, 1500, x.Self); };
        S("Sasuke Samurai 3").On = async (x, e) => { if (HitOpp(x, e) && x.Their.Hand.Count < 7) await x.D.Draw(x.Opp, 7 - x.Their.Hand.Count); };
        BanishProc("Gigantes", c => c.Data.Attribute == "EARTH", "EARTH monster").On = async (x, e) => { if (DiedInBattle(x, e)) await x.D.Destroy(x.AllSpells().ToList(), x.Self); };
        {
            var s = BanishProc("Silpheed", c => c.Data.Attribute == "WIND", "WIND monster");
            s.SummonOk = (x, by, k) => by == x.Self;
            s.On = async (x, e) => { if (DiedInBattle(x, e)) await RandomDiscard(x, x.Opp); };
        }
        S("Legendary Jujitsu Master").On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && x.Self.Defense && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { Loc: Loc.Monster } f) await x.D.ToDeck(f, top: true, by: x.Self); };
        S("Aswan Apparition").On = async (x, e) =>
        {
            if (HitOpp(x, e) && !x.D.NecroLocked(x.Me) && x.My.Grave.Any(c => c.Data.IsTrap) && await x.Pick(x.My.Grave.Where(c => c.Data.IsTrap), "Return a Trap from your GY to the top of your Deck? (optional)", optional: true) is { } c) await x.D.ToDeck(c, top: true);
        };
        S("Grave Protector").BattleToDeck = true;
        S("Needle Burrower").On = async (x, e) => { if (KilledToGy(x, e)) await x.D.Damage(x.Opp, 500 * e.Other!.Data.Level, x.Self); };
        S("Piranha Army").BattleDamage = (x, src, to, dmg) => src == x.Self && to == x.Opp && x.D.AttackTarget == null ? dmg * 2 : dmg;
        S("Absorbing Kid from the Sky").On = async (x, e) => { if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { Loc: Loc.Grave } v) await x.D.Gain(x.Me, 300 * v.Data.Level, x.Self); };
        foreach (var (name, useDef) in new[] { ("Andro Sphinx", false), ("Sphinx Teleia", true) })
        {
            var s = S(name);
            s.ProcCan = x => x.Self.Loc == Loc.Hand && x.D.CountActive("Pyramid of Light") > 0 && x.My.Lp > 500;
            s.Proc = async x => { x.D.Pay(x.Me, 500, x.Self); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
            s.SummonOk = (x, by, k) => x.Self.Loc != Loc.Grave;
            s.Forbid = (x, q, c) => q == Q.Attack && c == x.Self && x.Self.SummonTurn == x.D.Turn && x.Self.Summoned != SummonKind.Flip;
            s.On = async (x, e) =>
            {
                if (Killed(x, e) && x.D.Flags.GetValueOrDefault($"lastdef{e.Other!.Uid}") == 1) await x.D.Damage(x.Opp, Math.Max(0, useDef ? e.Other!.Data.Def : e.Other!.Data.Atk) / 2, x.Self);
            };
        }
        OnBattleDeath("Howling Insect", async x =>
        {
            var l = x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Insect" && c.Data.Atk <= 1500).ToList();
            if (l.Count > 0) { await SummonPick(x, l, "Special Summon an Insect with 1500 or less ATK? (optional)", optional: true); x.D.Shuffle(x.Me); }
        });
        S("Penumbral Soldier Lady").CalcAtk = (x, c, vs, atk) => c == x.Self && vs != null && x.IsAttr(vs, "LIGHT") ? atk + 1000 : atk;
        {
            var s = S("Element Soldier");
            s.Forbid = (x, q, c) => q == Q.ChangeControl && c == x.Self && Up(x) && x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "WATER"));
            s.BattleNegate = (x, w, d) => w == x.Self && d.Data.IsEffect && x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "EARTH"));
        }
        {
            // "After damage calculation": both go from the field, it never reaches the GY (so Skill Drain stops it, Macro Cosmos and Necrovalley don't)
            var s = S("D.D. Assailant");
            s.GraveToBanish = (x, from, battle, eff) => battle && from == Loc.Monster && !x.D.Negated(x.Self);
            s.BattleBanish = (x, m) => x.D.BothFall && !x.D.Unaffected(m, x.Self);
            s.On = async (x, e) => { if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.WasVar("negated") == 0 && e.Other is { Loc: Loc.Monster or Loc.Grave } k) await x.D.Banish(k, x.Self); };
        }
        S("Luminous Soldier").CalcAtk = (x, c, vs, atk) => c == x.Self && vs != null && x.IsAttr(vs, "DARK") ? atk + 500 : atk;
        {
            var s = S("Fox Fire");
            s.On = async (x, e) =>
            {
                if (DiedInBattle(x, e) && !(x.D.AttackTarget == x.Self && x.D.SetAtDamage)) x.Self.Vars["fox"] = x.D.Turn;   // a Var: gone once it has been back on the field
                if (e.Kind == EvKind.EndPhase && x.InGrave() && x.Self.Var("fox") == x.D.Turn && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self))
                { x.Self.Vars.Remove("fox"); await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); }
            };
            s.NoTributeSummon = true;
        }
        {
            var s = S("Harpie Lady 2");
            s.TreatedAs = "Harpie Lady"; s.TreatedAlways = true;
            s.BattleNegate = (x, w, d) => w == x.Self && IsFlipMonster(d);
        }
        S("Kangaroo Champ").On = async (x, e) => { if (e.Kind == EvKind.AfterCalc && (e.Card == x.Self ? e.Other : e.Other == x.Self ? e.Card : null) is { Loc: Loc.Monster, Defense: false } f) await x.D.ChangePosition(f, true, by: x.Self); };
        OnBattleDeath("Hyena", async x =>
        {
            while (x.D.FreeMonsterZones(x.Me) > 0 && x.My.Deck.Any(c => c.Name == "Hyena"))
                if (!await SummonPick(x, x.My.Deck.Where(c => c.Name == "Hyena"), "Special Summon a Hyena? (pick none to stop)", optional: true)) break;
            x.D.Shuffle(x.Me);
        });
        S("Mecha-Dog Marron").On = async (x, e) =>
        {
            if (!e.Is(EvKind.Destroyed, x.Self) || x.Self.Loc != Loc.Grave || e.From != Loc.Monster) return;
            if (e.Battle) await x.D.DamageBoth(x.Me, 1000, x.Self);
            else await x.D.Damage(x.Opp, 1000, x.Self);
        };
        S("Element Doom").BattleNegate = (x, w, d) => w == x.Self && d.Data.IsEffect && x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "EARTH"));
        S("Element Doom").On = async (x, e) =>
        {
            if (!Killed(x, e)) return;
            if (x.D.FaceUpMonsters.Any(m => x.IsAttr(m, "WIND")) && x.D.Attacker == x.Self) StrikeAgain(x);
        };
        S("Millennium Scorpion").On = async (x, e) => { if (KilledToGy(x, e)) Gain(x, x.Self, 500); };
        TiredAfterAttack(S("Goblin Elite Attack Force"));
        S("Poison Draw Frog").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Monster && x.D.LeftFieldLog.LastOrDefault(l => l.c == x.Self).faceUp
                && !(e.Battle && x.D.AttackTarget == x.Self && x.D.SetAtDamage) && CanDraw(x, 1) && await x.Ask("Poison Draw Frog: draw 1 card?")) await x.D.Draw(x.Me, 1);
        };
        S("Nanobreaker").On = async (x, e) => { if (e.Kind == EvKind.DamageStart && e.Card == x.Self && e.Other is { FaceUp: true } t && x.D.Level(t) <= 3) await x.D.Destroy(t, x.Self); };
        S("Brron, Mad King of Dark World").On = async (x, e) =>
        {
            if (HitOpp(x, e) && x.My.Hand.Count > 0 && await x.Pick(x.My.Hand, "Brron: discard 1 card? (optional)", optional: true) is { } c) await x.D.Discard(x.Me, new[] { c }, x.Self);
        };
        S("Chain Thrasher").ExtraAttacks = x => x.My.Grave.Count(c => c.Name == "Chain Thrasher");
        {
            var s = BanishProc("Doom Dozer", c => c.Data.Race == "Insect", "Insect monsters", 2);
            s.SummonOk = (x, by, k) => by == x.Self;
            s.On = async (x, e) => { if (HitOpp(x, e)) foreach (var c in x.Their.Deck.Take(1).ToList()) await x.D.ToGrave(c, x.Self); };
        }
        {
            var s = S("Disciple of the Forbidden Spell"); s.DeclaresTheirs = true;
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self))
                {
                    int n = x.My.Grave.Count(c => c.Name == "Disciple of the Forbidden Spell"), mask = 0;
                    for (int i = 0; i < Math.Min(n, 6); i++)
                    {
                        var left = Attrs.Where((a, k) => (mask & (1 << k)) == 0).ToList();
                        mask |= 1 << Array.IndexOf(Attrs, left[await x.D.ChooseText(x.Me, $"Declare an Attribute ({i + 1}/{n})", left, x.Self)]);
                    }
                    x.Self.Vars["disc"] = mask;
                }
                if (e.Kind == EvKind.DamageStart && e.Card == x.Self && e.Other is { } t && Attrs.Where((a, k) => (x.Self.Var("disc") & (1 << k)) != 0).Any(a => t.FaceUp ? x.D.IsAttr(t, a) : t.Data.Attribute == a)) await x.D.Destroy(t, x.Self);
            };
        }
        foreach (var n in new[] { "Saber Beetle", "Bitelon", "Phantom Beast Wild-Horn" }) Piercer(S(n));
        S("Sand Moth").On = async (x, e) =>
        {
            if (e.Kind == EvKind.Destroyed && e.Card == x.Self && !e.Battle && e.From == Loc.Monster && x.Self.Loc == Loc.Grave && !x.D.LeftFieldLog.LastOrDefault(l => l.c == x.Self).faceUp && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self))
            {
                bool def = await x.D.ChoosePosition(x.Me, x.Self);
                x.Self.Vars["swapped"] = 1;   // before it lands: the Summon already sees 2000 ATK
                if (!await x.D.SpecialSummon(x.Self, x.Me, def, by: x.Self)) x.Self.Vars.Remove("swapped");
            }
        };
        OnBattleDeath("Gokipon", x => x.Search(c => c.Data.IsMonster && c.Data.Race == "Insect" && c.Data.Atk <= 1500, "Add an Insect with 1500 or less ATK? (optional)", optional: true));
        {
            var s = S("Divine Dragon - Excelion");
            s.On = async (x, e) =>
            {
                if (e.Is(EvKind.Summoned, x.Self) && e.Summoned(SummonKind.Normal, SummonKind.Tribute))
                {
                    int n = Math.Min(3, x.My.Grave.Count(c => c.Name == "Divine Dragon - Excelion")), mask = 0;
                    var all = new[] { "+1000 ATK", "Attack again after destroying", "Burn the destroyed monster's ATK" };
                    for (int i = 0; i < n; i++) { var left = Enumerable.Range(0, 3).Where(k => (mask & (1 << k)) == 0).ToList(); mask |= 1 << left[await x.D.ChooseText(x.Me, "Excelion gains", left.Select(k => all[k]).ToList(), x.Self)]; }
                    x.Self.Vars["exc"] = mask;
                }
                if (Killed(x, e) && (x.Self.Var("exc") & 2) != 0 && x.D.Attacker == x.Self) StrikeAgain(x);
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { Loc: Loc.Grave } v && (x.Self.Var("exc") & 4) != 0 && Outlives(x)) await x.D.Damage(x.Opp, Math.Max(0, v.Data.Atk), x.Self);
            };
            s.Stats = (x, c, st) => { if (c == x.Self && (x.Self.Var("exc") & 1) != 0) st.Add(1000, 0); };
        }
        S("Chainsaw Insect").On = async (x, e) => { if (e.Kind == EvKind.AfterDamage && (e.Card == x.Self || e.Other == x.Self)) await x.D.Draw(x.Opp, 1); };
        S("Majestic Mech - Senku").On = async (x, e) =>
        {
            if (DirectHit(x, e)) await x.D.Draw(x.Me, 1);
            if (e.Kind == EvKind.EndPhase && Up(x) && x.Self.SummonTurn == x.D.Turn) await x.D.ToGrave(x.Self, x.Self);
        };
        S("Royal Knight").On = async (x, e) => { if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { Loc: Loc.Grave } v) await x.D.Gain(x.Me, Math.Max(0, v.Data.Def), x.Self); };
        {
            var s = byName!["Option Token"] = new Script { Name = "Option Token" };   // a Token has no card entry
            s.StatsOf = x => TiedMonster(x) is { Loc: Loc.Monster, FaceUp: true } v ? v : null;
        }
        S("Victory Viper XX03").On = async (x, e) =>
        {
            if (!Killed(x, e)) return;
            var opts = new List<string>();   // destroyed in the same battle: no ATK, no Token
            if (Outlives(x)) opts.Add("Gain 400 ATK");
            if (x.Targetable(x.AllSpells().Where(c => c.FaceUp)).Any()) opts.Add("Destroy a face-up Spell/Trap");
            if (Outlives(x) && MayOption(x)) opts.Add("Special Summon an Option Token");
            if (opts.Count == 0) return;
            var k = opts[await x.D.ChooseText(x.Me, "Victory Viper XX03", opts, x.Self)];
            if (k.StartsWith("Gain")) Gain(x, x.Self, 400);
            else if (k.StartsWith("Destroy")) { if (await x.Pick(x.Targetable(x.AllSpells().Where(c => c.FaceUp)), "Destroy which Spell/Trap?") is { } t) await x.D.Destroy(t, x.Self); }
            else await OptionToken(x, x.Self);
        };
        S("Black Ptera").On = async (x, e) => { if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From is Loc.Monster or Loc.Spell && !e.Battle) await x.D.ToHand(x.Self, x.Self); };
        {
            var s = S("Rampaging Rhynos");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && Beside(x).Any();
            s.Run = async x =>
            {
                var free = Beside(x).ToList();
                if (!Up(x) || free.Count == 0) return;
                int to = free.Count == 1 ? free[0] : free[await x.D.ChooseText(x.Me, "Move to which zone?", free.Select(z => z < x.Self.Zone ? "Left" : "Right").ToList(), x.Self)];
                x.My.Monsters[x.Self.Zone] = null; x.My.Monsters[to] = x.Self; x.Self.Zone = to; x.D.Seq++;
            };
            s.CalcAtk = (x, c, vs, atk) => c == x.Self && x.D.Attacker == x.Self && vs != null && vs.Zone == 4 - x.Self.Zone ? atk + 500 : atk;
        }
        S("Stray Asmodian").On = async (x, e) => { if (DiedInBattle(x, e)) { await x.D.Gain(x.Me, 800, x.Self); await x.D.Gain(x.Opp, 800, x.Self); } };
        S("Brain Crusher").On = async (x, e) =>
        {
            if (KilledToGy(x, e)) x.Self.Vars[$"crush{x.Me}:{e.Other!.Uid}:{e.Other.Stint}"] = x.D.Turn;   // "while you controlled it"
            if (e.Kind != EvKind.EndPhase || !Up(x) || !Opt(x) || x.D.FreeMonsterZones(x.Me) == 0) return;
            var l = x.Targetable(x.D.Players.SelectMany(p => p.Grave).Where(c => x.Self.Var($"crush{x.Me}:{c.Uid}:{c.Stint}") == x.D.Turn && x.D.CanSpecialSummon(c, x.Me, by: x.Self))).ToList();
            if (l.Count > 0 && await x.Pick(l, "Brain Crusher: Special Summon which destroyed monster? (optional)", optional: true) is { } m) { UseOpt(x); await x.D.SpecialSummon(m, x.Me, await x.D.ChoosePosition(x.Me, m), by: x.Self); }
        };
        S("Masked Chopper").On = async (x, e) => { if (Killed(x, e)) await x.D.Damage(x.Opp, 2000, x.Self); };
        OnBattleDeath("Nova Summoner", async x =>
        {
            var l = x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT" && c.Data.Race == "Fairy" && c.Data.Atk <= 1500).ToList();
            if (x.D.CountActive("The Sanctuary in the Sky") > 0) l.AddRange(x.My.Deck.Where(c => c.Name == "Airknight Parshath"));
            if (l.Count > 0) { await SummonPick(x, l, "Special Summon from your Deck? (optional)", optional: true); x.D.Shuffle(x.Me); }
        });
        S("Radiant Jeral").On = async (x, e) =>
        {
            if (e.Kind == EvKind.ToGrave && e.Card == x.Self && !e.Battle && x.D.CountActive("The Sanctuary in the Sky") > 0) await x.D.Gain(x.Me, 1000, x.Self);
        };
        foreach (var (name, attr) in new[] { ("Firestorm Prominence", "FIRE"), ("Raging Earth", "EARTH"), ("Umbral Soul", "DARK"), ("Radiant Spirit", "LIGHT"), ("Silent Abyss", "WATER"), ("Destruction Cyclone", "WIND") })
            OnBattleDeath(name, async x => await x.D.Destroy(x.AllMonsters().Where(m => !m.FaceUp || !x.IsAttr(m, attr)).ToList(), x.Self));
        OnBattleDeath("Harvest Angel of Wisdom", async x =>
        {
            if (!x.D.NecroLocked(x.Me) && await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsTrap && c.Data.Is("Counter"))), "Add a Counter Trap from your GY to your hand? (optional)", optional: true) is { } c) await x.D.ToHand(c, x.Self);
        });
        S("Goe Goe the Gallant Ninja").On = async (x, e) => { if (HitOpp(x, e) && x.Their.Hand.Count >= 5) await x.D.DiscardRandom(x.Opp, 2, x.Self); };
        {
            var s = S("Phantom Beast Rock-Lizard");
            s.TributeWeightFor = (x, t) => NameOf(t) == "Gazelle the King of Mythical Beasts" || t.In("Phantom Beast") ? 2 : 1;   // one of them is enough, or any 2
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self) await x.D.Damage(x.Opp, 500, x.Self);
                if (e.Is(EvKind.Destroyed, x.Self) && !e.Battle && e.Other?.Controller == x.Opp && x.Self.Loc == Loc.Grave) await x.D.Damage(x.Opp, 2000, x.Self);
            };
        }
        S("Winged Rhynos").AddFx(f =>
        {
            f.Label = "Return to the hand"; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => Up(x) && !x.D.InDamageStep && x.Ev is { Kind: EvKind.Activated, Link: { IsCardActivation: true } l } && l.Card.Data.IsTrap;
            f.Run = async x => { if (Up(x)) await x.D.ToHand(x.Self, x.Self); };
        });
        S("Green Baboon, Defender of the Forest").AddFx(f =>
        {
            f.Label = "Pay 1000: Special Summon"; f.FromHand = true; f.FromGrave = true; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => x.Self.Loc is Loc.Hand or Loc.Grave && x.My.Lp > 1000 && !x.D.InDamageStep && x.Ev is { Kind: EvKind.Destroyed, Card: { } b } e && b.Loc == Loc.Grave && e.From == Loc.Monster && b.Data.Race == "Beast" && b != x.Self
                && x.D.LeftFieldLog.FindLast(l => l.c == b) is { faceUp: true } was && was.controller == x.Me
                && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
            f.Cost = async x => x.D.Pay(x.Me, 1000, x.Self);
            f.Run = async x => { if (x.Self.Loc is Loc.Hand or Loc.Grave) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
        });
        {
            var s = GeminiCard("Phantom Dragonray Bronto");
            s.Base = (x, c, st) => { if (c == x.Self) st.BaseAtk = 2300; };
            TiredAfterAttack(s, GeminiOn);
        }
        GeminiCard("Lucky Pied Piper").On = async (x, e) => { if (KilledToGy(x, e) && GeminiOn(x) && Outlives(x)) await x.D.Draw(x.Me, 1); };
        GeminiCard("Aquarian Alessa").On = async (x, e) => { if (KilledToGy(x, e) && GeminiOn(x) && Outlives(x)) await RandomDiscard(x, x.Opp); };
        S("Razor Lizard").On = async (x, e) =>
        {
            if (e.Kind == EvKind.DamageStart && e.Card == x.Self && e.Other is { FaceUp: false } t && x.MyMonsters().Any(m => m != x.Self && m.FaceUp && x.IsRace(m, "Reptile"))) await x.D.Destroy(t, x.Self);
        };
        {
            var s = S("Ocean's Keeper");
            Piercer(s);
            s.On = async (x, e) => { if (e.Is(EvKind.Destroyed, x.Self) && e.Battle) await x.Search(c => c.Name is "Thousand-Eyes Jellyfish" or "Cranium Fish", "Add Thousand-Eyes Jellyfish or Cranium Fish", optional: true); };
        }
        S("Fossil Tusker").On = async (x, e) => { if (KilledToGy(x, e)) await x.D.Damage(x.Opp, 400, x.Self); };
        S("Darkblaze Dragon").On = async (x, e) =>
        {
            if (e.Is(EvKind.Summoned, x.Self) && e.From == Loc.Grave)
            { x.Self.Vars["baseatk"] = 2 * x.Self.Data.Atk + 1; x.Self.Vars["baseatkturn"] = int.MaxValue; x.Self.Vars["basedef"] = 2 * x.Self.Data.Def + 1; x.Self.Vars["basedefturn"] = int.MaxValue; x.D.Seq++; }
            if (e.Kind == EvKind.BattleDestroyedMonster && e.Card == x.Self && e.Other is { Loc: Loc.Grave } v) await x.D.Damage(x.Opp, Math.Max(0, v.Data.Atk), x.Self);
        };
        S("Decoy Dragon").On = async (x, e) =>
        {
            if (e.Kind != EvKind.AttackDeclared || e.Other != x.Self || x.D.FreeMonsterZones(x.Me) == 0) return;
            var l = x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Race == "Dragon" && c.Data.Level >= 7 && x.D.CanSpecialSummon(c, x.Me, by: x.Self)));
            if (await x.Pick(l, "Decoy Dragon: Special Summon which Dragon?") is { } d && await x.D.SpecialSummon(d, x.Me, await x.D.ChoosePosition(x.Me, d), by: x.Self)) x.D.RedirectAttack(d);
        };
        GeminiCard("Infinity Dark").On = async (x, e) =>
        {
            if (e.Kind == EvKind.AttackDeclared && e.Card == x.Self && GeminiOn(x) && x.OppMonsters().Any(m => m.FaceUp) && await x.Pick(x.OppMonsters().FaceUp(), "Infinity Dark: change which monster's position? (optional)", optional: true) is { } t)
                await x.D.ChangePosition(t, !t.Defense, by: x.Self);
        };
        GeminiCard("Magical Reflect Slime").ReflectBattleDamage = true;
        {
            var s = S("Blizzard Dragon");
            s.OncePerTurn = true;
            s.Can = x => Up(x) && x.Targetable(x.OppMonsters()).Any();
            s.Cost = async x => await x.Target(x.OppMonsters(), "Freeze which monster?");
            s.Run = async x => { if (x.T0 is { Loc: Loc.Monster } t) { var stay = t.SameUp(); x.D.Linger(x.D.Turn + 1, (q, c, p) => q is Q.Attack or Q.ChangePos && c == t && stay()); } };
        }
        // "There can only be 1 on the field", on either side
        OnlyOne(S("Dragon Ice"), "Dragon Ice", field: true);
        S("Dragon Ice").AddFx(f =>
        {
            f.Label = "Discard 1: Special Summon"; f.FromHand = true; f.FromGrave = true; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => x.Self.Loc is Loc.Hand or Loc.Grave && OppSpecials(x)
                && x.My.Hand.Any(c => c != x.Self) && !x.D.FaceUpMonsters.Any(m => NameOf(m) == "Dragon Ice") && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
            f.Cost = async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self);
            f.Run = async x => { if (x.Self.Loc is Loc.Hand or Loc.Grave && !x.D.FaceUpMonsters.Any(m => NameOf(m) == "Dragon Ice")) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
        });
        S("Skreech").On = async (x, e) =>
        {
            if (e.Is(EvKind.Destroyed, x.Self) && e.Battle)
            { foreach (var c in await x.PickN(x.My.Deck.Where(c => c.Data.IsMonster && c.Data.Attribute == "WATER"), Math.Min(2, x.My.Deck.Count(c => c.Data.IsMonster && c.Data.Attribute == "WATER")), 2, "Send 2 WATER monsters from your Deck to the GY")) await x.D.ToGrave(c, x.Self); x.D.Shuffle(x.Me); }
        };
        {
            var s = S("Darknight Parshath");
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(100 * x.My.Grave.Count(g => g.Data.IsMonster && g.Data.Attribute == "DARK"), 0); };
            s.On = async (x, e) =>
            {
                if (Killed(x, e) && CanBanishGrave(x) && CanDraw(x, 1) && await x.Pick(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK"), "Banish a DARK monster to draw 1? (optional)", optional: true) is { } c)
                { await BanishFromGrave(x, c); await x.D.Draw(x.Me, 1); }
            };
        }
        S("Black Veloci").CalcAtk = (x, c, vs, atk) => c != x.Self || vs == null ? atk : x.D.Attacker == x.Self ? atk + 400 : atk - 400;
        {
            var s = BanishProc("Aztekipede, the Worm Warrior", c => c.Data.Race == "Insect", "Insect monster");
            s.SummonOk = (x, by, k) => by == x.Self;
            s.On = async (x, e) => { if (HitOpp(x, e)) foreach (var c in x.Their.Deck.Take(1).ToList()) await x.D.ToGrave(c, x.Self); };
        }
        S("Blue Thunder T-45").On = async (x, e) =>
        {
            if (Killed(x, e) && x.D.Dying.Contains(x.Self)) { x.Self.Vars["option"] = 1; return; }   // both fall: its own zone is free then
            if ((Killed(x, e) || e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.WasVar("option") == 1) && x.D.FreeMonsterZones(x.Me) > 0)
            { var tok = x.D.MakeToken("Thunder Option Token", x.Me, 1500, 1500, "LIGHT", "Machine", 4); await x.D.SpecialSummon(tok, x.Me, await x.D.ChoosePosition(x.Me, tok), by: x.Self); tok.Vars["notribute"] = 1; }
        };
        S("Cyber Dinosaur").AddFx(f =>
        {
            f.Label = "Special Summon"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
            f.Can = x => x.Self.Loc == Loc.Hand && OppSpecials(x) && x.Ev!.From == Loc.Hand && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
            f.Run = async x => { if (x.Self.Loc == Loc.Hand) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
        });
        S("Interplanetary Invader \"A\"").On = async (x, e) =>
        {
            // every monster that attacked it, on the attacker: gone once that one leaves the field
            if (e.Kind == EvKind.AttackDeclared && e.Other == x.Self && Up(x) && x.D.AttackerStays && !x.Self.Defense && e.Card is { } a) (a.Vars["invader"], a.Vars["invaderturn"]) = (x.Self.Uid + 1, x.D.Turn);
            if (e.Kind == EvKind.BattleEnd)
                foreach (var m in x.OppMonsters().Where(m => m.Var("invader") == x.Self.Uid + 1 && m.Var("invaderturn") == x.D.Turn).ToList()) await x.D.TakeControl(m, x.Me);
        };
        {
            var s = S("Phantom Dragon");
            s.AddFx(f =>
            {
                f.Label = "Special Summon"; f.FromHand = true; f.Speed = 2; f.AnyTurn = true;
                f.Can = x => x.Self.Loc == Loc.Hand && OppSpecials(x)
                    && x.D.CanSpecialSummon(x.Self, x.Me, by: x.Self);
                f.Run = async x => { if (x.Self.Loc == Loc.Hand) await x.D.SpecialSummon(x.Self, x.Me, await x.D.ChoosePosition(x.Me, x.Self), by: x.Self); };
            });
            s.BlocksOwnZones = 2;
            s.Track = (x, e) =>
            {
                if (!e.Is(EvKind.Summoned, x.Self) && !e.Is(EvKind.ControlChanged, x.Self)) return;
                x.Self.Vars["blocks"] = 0;
                x.Self.Vars["blocks"] = Math.Min(2, x.D.FreeMonsterZones(x.Self.Controller));
            };
        }
        {
            var s = S("Nimble Musasabi"); s.NoTributeSummon = true;
            s.On = async (x, e) =>
            {
                if (!DiedInBattle(x, e)) return;
                await x.D.Damage(x.Opp, 500, x.Self);
                for (int i = 0; i < 2; i++)
                {
                    if (await x.Pick(x.My.Deck.Where(c => c.Name == "Nimble Musasabi" && x.D.CanSpecialSummon(c, x.Opp, by: x.Self, summoner: x.Me)), "Special Summon a Nimble Musasabi to your opponent's field? (optional)", optional: true) is not { } c) break;
                    await x.D.SpecialSummon(c, x.Opp, false, by: x.Self, summoner: x.Me);
                }
                x.D.Shuffle(x.Me);
            };
        }
        S("Divine Knight Ishzark").BattleBanish = (x, m) => !x.D.Unaffected(m, x.Self);   // "after damage calculation": from the field, it never reaches the GY
        {
            var s = S("Goblin Recon Squad");
            s.On = async (x, e) =>
            {
                if (DirectHit(x, e) && x.Their.Hand.Count > 0 && await x.Ask("Goblin Recon Squad: look at 1 random card in your opponent's hand?"))
                {
                    var c = x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)];
                    x.D.Reveal(x.Me, c);
                    if (c.Data.IsSpell) await x.D.ToGrave(c, x.Self);
                }
            };
            TiredAfterAttack(s);
        }
        {
            var s = S("Elemental HERO Poison Rose");
            s.NoNormalSummon = true;
            s.SummonOk = (x, by, k) => by?.Name == "Rose Bud";
            s.Stats = (x, c, st) => { if (c == x.Self) st.Add(x.Self.Var("rose"), -x.Self.Var("rose")); };
            s.On = async (x, e) => { if (HitOpp(x, e)) x.Self.Vars["rose"] = x.Self.Var("rose") + 200; };
            s.Forbid = (x, q, c) => q == Q.BeAttacked && Up(x) && c != null && c.Controller == x.Me && !(c.FaceUp && NameOf(c) == "Elemental HERO Poison Rose");   // with two of them either may be attacked
        }
        S("Elemental HERO Voltic").On = async (x, e) =>
        {
            if (HitOpp(x, e) && x.D.FreeMonsterZones(x.Me) > 0)
                await SummonPick(x, x.Targetable(x.My.Banished.Where(c => c.Data.IsMonster && c.Name.Contains("Elemental HERO"))), "Special Summon a banished Elemental HERO? (optional)", optional: true);
        };
        {
            var s = S("Speed Warrior");
            s.Speed = 2;   // for the Battle Phase, but it answers nothing (2026-12-22: it could never be used)
            s.Can = x => Up(x) && x.Ev == null && x.D.Chain.Count == 0 && x.D.Phase == Phase.Battle && !x.D.InDamageStep && x.Self.SummonTurn == x.D.Turn && x.Self.Summoned is SummonKind.Normal or SummonKind.Tribute && x.Self.Var("speed") != x.D.Turn;
            s.Cost = x => { x.Self.Vars["speed"] = x.D.Turn; return Flow.Done; };
            s.Run = async x =>
            {
                if (!Up(x)) return;
                int atk = 2 * x.D.StatOf(x.Self).BaseAtk; var (d, c, same) = (x.D, x.Self, x.Self.SameUp());
                SetAtkThisTurn(x, c, atk);
                d.Watch(d.Turn, async ev => { if (ev.Kind == EvKind.BattleEnd && same() && c.Var("setatk") == atk + 1) { c.Vars.Remove("setatkturn"); d.Seq++; } });
            };
        }
        S("Voltic Kong").On = async (x, e) => { if (HitOpp(x, e)) foreach (var c in x.Their.Deck.Take(x.MyMonsters().Count(m => m.FaceUp && x.IsAttr(m, "LIGHT"))).ToList()) await x.D.ToGrave(c, x.Self); };
    }

    /// "Cannot be Special Summoned. Returns to the owner's hand during the End Phase of the turn it is Normal Summoned or flipped face-up."
    static Script SpiritLike(string name)
    {
        var s = S(name);
        s.SummonOk = (x, by, k) => false;
        s.On = async (x, e) =>
        {
            if (e.Is(EvKind.Flipped, x.Self) && e.Arg == 0) x.Self.Vars["flipturn"] = x.D.Turn;
            if (e.Kind == EvKind.EndPhase && Up(x) && ((x.Self.SummonTurn == x.D.Turn && x.Self.Summoned is SummonKind.Normal or SummonKind.Tribute) || x.Self.Var("flipturn") == x.D.Turn)) await x.D.ToHand(x.Self, x.Self);
        };
        return s;
    }
}
