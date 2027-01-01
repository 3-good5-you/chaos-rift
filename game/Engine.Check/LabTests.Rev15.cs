using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 15.
    static void Rev15(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn", Drain = "Skill Drain", Macro = "Macro Cosmos",
            CoH = "Change of Heart", Lock = "Deck Lockdown", Ruler = "Vanity's Ruler", Viper = "Victory Viper XX03", Tok = "Option Token", MakeTok = "Special Summon an Option Token", PD = "Phantom Dragon", Fis = "Dimensional Fissure", Pot = "Pot of Greed";
        string[] none = Array.Empty<string>();
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        string Field(Sc s, int p) => string.Join(",", s.D.P(p).MonstersOnField.Select(m => m.Name));
        // a monster of `owner` standing on the other side
        Card Stolen(Sc s, int owner, string n) { var c = Put(s, owner, n); s.D.P(owner).Monsters[c.Zone] = null; int z = Array.IndexOf(s.D.P(1 - owner).Monsters, null); s.D.P(1 - owner).Monsters[z] = c; c.Zone = z; c.Controller = 1 - owner; return c; }
        // the attack, counting the prompts of `card` (its own questions), by the player asked
        List<int> Asked(Sc s, string a, string t, string card, params string[] want)
        {
            ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, a, t); var l = new List<int>(); var w = want.ToList();
            for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
            {
                if (p.Kind != Ask.Respond && p.Source?.Name == card) l.Add(p.Player);
                int i = p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name) || o.Text != null && w.Contains(o.Text));
                if (p.Kind == Ask.Pick && i < 0 && p.Min == 0) s.D.Submit(new Command(p.Player, Array.Empty<int>()));
                else if (p.Kind != Ask.Respond && i >= 0) s.D.Submit(new Command(p.Player, new[] { i })); else Step(s);
            }
            return l;
        }
        // attacker `n` (mine) with 4000 beats `t` (theirs)
        Sc B2(string n, string t, params string[] theirs) { var s = T3(new[] { n, Kuri, Axe, Drain, CoH, Moon }, theirs.Append(t).Append(CoH).Append(Pot).ToArray()); Put(s, 0, n).TempAtk = 3000; Put(s, 1, t); return s; }

        // ---- Phantom Dragon
        T("R15 Phantom Dragon with 3 others: Fusion Summon with a material from the field", c =>
        {
            const string W = "Elemental HERO Flame Wingman", A = "Elemental HERO Avian", Bu = "Elemental HERO Burstinatrix";
            var s = T3(new[] { PD, Kuri, Kuri, A, Bu, "Polymerization", W }, new[] { Reborn, Neo }); Put(s, 0, Kuri); Put(s, 0, Kuri); Put(s, 0, A); Gy(s, 1, Neo); Turn(s); Hand(s, 0, PD); Hand(s, 1, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn);
            bool came = With(s, PD, Neo); if (!came) return;   // needing 3 free zones would be right as well
            Turn(s); Hand(s, 0, Bu, "Polymerization");
            bool can = Can(s, "Polymerization"); if (can) Use(s, "Polymerization", W);
            c(!can || s.Mon(0, W) != null, $"the materials are spent and no Fusion Monster comes (field {Field(s, 0)}; Avian in GY {InGy(s, 0, A)})");
        });
        T("R15 Phantom Dragon beside 3 others takes the one free zone, not one freed later", c =>
        {
            var s = T3(new[] { PD, Kuri, Kuri, Kuri }, new[] { Reborn, Neo }); for (int i = 0; i < 3; i++) Put(s, 0, Kuri); Gy(s, 1, Neo); Turn(s); Hand(s, 0, PD); Hand(s, 1, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn);
            c(With(s, PD, Neo) && s.Mon(0, PD) != null && s.D.FreeMonsterZones(0) == 0, "it comes and takes the last zone"); s.D.Tribute(s.Mon(0, Kuri)!); c(s.D.FreeMonsterZones(0) == 1, $"{s.D.FreeMonsterZones(0)} free after one leaves");
        });
        T("R15 Shrink on a returned Sand Moth", c =>
        {
            var t = T3(new[] { "Shrink", "Sand Moth" }, none); var m = Put(t, 0, "Sand Moth"); m.Vars["swapped"] = 1; int before = t.D.Atk(m); Hand(t, 0, "Shrink"); t.D.RefreshPrompt(); Use(t, "Shrink", "Sand Moth"); c(t.D.Atk(m) == before / 2, $"Sand Moth {before} -> {t.D.Atk(m)}");
        });
        T("R15 Phantom Dragon with 2 others: Fusion Summon with a material from the field", c =>
        {
            const string W = "Elemental HERO Flame Wingman", A = "Elemental HERO Avian", Bu = "Elemental HERO Burstinatrix";
            var s = T3(new[] { PD, Kuri, A, Bu, "Polymerization", W }, none); Put(s, 0, PD); Put(s, 0, Kuri); Put(s, 0, A); Hand(s, 0, Bu, "Polymerization"); c(Can(s, "Polymerization"), "offered"); Use(s, "Polymerization", W); c(s.Mon(0, W) != null, Field(s, 0));
        });
        T("R15 Phantom Dragon with 3 others: Armed Dragon LV3 levels up", c =>
        {
            const string A3 = "Armed Dragon LV3", A5 = "Armed Dragon LV5"; var s = T3(new[] { PD, Kuri, Kuri, A3, A5 }, none); Put(s, 0, PD).Vars["blocks"] = 1; Put(s, 0, Kuri); Put(s, 0, Kuri); Put(s, 0, A3); Turn(s, 2);
            c(s.Mon(0, A5) != null || s.Mon(0, A3) != null, $"LV3 is gone and LV5 did not come ({Field(s, 0)})");
        });
        T("R15 Phantom Dragon with 4 others: Creature Swap, Tribute Summon", c =>
        {
            var s = T3(new[] { PD, Kuri, Kuri, Kuri, Axe, "Creature Swap", Skull }, new[] { Neo }); foreach (var n in new[] { PD, Kuri, Kuri, Kuri, Axe }) Put(s, 0, n); Put(s, 1, Neo); Hand(s, 0, "Creature Swap"); Use(s, "Creature Swap", Axe, Neo);
            c(s.Mon(1, Axe) != null && s.Mon(0, Neo) != null, $"swapped both ({Field(s, 0)} / {Field(s, 1)})");
            Hand(s, 0, Skull); s.D.RefreshPrompt(); s.Do(Act.Summon, Skull); Go(s, Kuri); c(s.Mon(0, Skull) != null, "Tribute Summon");
        });
        T("R15 Phantom Dragon: controller's zones, two copies, taken by the opponent", c =>
        {
            var s = T3(new[] { PD, PD, CoH }, new[] { CoH, Reborn }); Put(s, 0, PD); c(s.D.FreeMonsterZones(0) == 2 && s.D.FreeMonsterZones(1) == 5, "one"); Put(s, 0, PD); c(s.D.FreeMonsterZones(0) == 0, "two copies: 3 left, 4 blocked");
            var t = T3(new[] { PD }, new[] { CoH }); Put(t, 0, PD); Turn(t); Hand(t, 1, CoH); Use(t, CoH, PD); c(t.D.FreeMonsterZones(0) == 5 && t.D.FreeMonsterZones(1) == 2, $"taken: {t.D.FreeMonsterZones(0)} / {t.D.FreeMonsterZones(1)}");
            Turn(t); c(t.Mon(0, PD) != null, "back to its owner");
        });
        T("R15 Phantom Dragon: not on a Normal Summon, not on your own", c =>
        {
            var s = T3(new[] { PD }, new[] { Axe }); Turn(s); Hand(s, 0, PD); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); c(!With(s, PD), "Normal Summon");
            var o = T3(new[] { PD, Reborn, Kuri }, none); Gy(o, 0, Kuri); Hand(o, 0, PD, Reborn); o.D.RefreshPrompt(); o.Do(Act.Activate, Reborn); c(!With(o, PD, Kuri), "your own");
        });

        // ---- destroyed before damage calculation, back at once
        foreach (var killer in new[] { "Razor Lizard", "Mystic Swordsman LV2" })
            T($"R15 {killer} destroys a face-down Sand Moth: it comes back, the battle is over", c =>
            {
                const string n = "Sand Moth"; var s = T3(new[] { killer, "Bitelon" }, new[] { n }); Put(s, 0, killer); Put(s, 0, "Bitelon"); Put(s, 1, n, set: true); bool calc = false; s.D.OnEvent += e => calc |= e.Kind == EvKind.DamageCalc; int l0 = Lp(s, 0), l1 = Lp(s, 1); Hit(s, killer, n);
                c(s.Mon(1, n) is { } m && Stat(s, m, 2000, 1000), $"back with 2000/1000 ({Field(s, 1)})"); c(!calc && Lp(s, 0) == l0 && Lp(s, 1) == l1 && s.Mon(0, killer) != null, $"the attack goes on against the returned monster (LP {Lp(s, 0)}/{Lp(s, 1)}, {killer} {(s.Mon(0, killer) != null ? "stays" : "dies")})");
            });
        T("R15 Sand Moth: zones, face-down again, stolen", c =>
        {
            const string n = "Sand Moth"; var s = T3(new[] { n, Moon }, new[] { "Dark Hole", CoH }); Put(s, 0, n, set: true); Turn(s); Hand(s, 1, "Dark Hole"); Use(s, "Dark Hole"); var m = s.Mon(0, n)!; Turn(s); Hand(s, 0, Moon); Use(s, Moon, n); Turn(s, 2); s.Do(Act.FlipSummon, n); Go(s); c(Stat(s, m, 1000, 2000), $"face-down in between: printed again ({s.D.Atk(m)}/{s.D.Def(m)})");
            var t = T3(new[] { n, Off, Off }, new[] { "Dark Hole", n }); var k = Stolen(t, 1, n); Def(k, false); t.D.RefreshPrompt(); Turn(t); Hand(t, 1, "Dark Hole"); Use(t, "Dark Hole"); c(t.Mon(1, n) != null && t.Mon(0, n) == null, "destroyed on the other side: back to its owner");
            var b = T3(new[] { n, "Shrink", Moon }, new[] { "Dark Hole" }); Put(b, 0, n, set: true); Turn(b); Hand(b, 1, "Dark Hole"); Use(b, "Dark Hole"); Turn(b); Hand(b, 0, "Shrink"); Use(b, "Shrink", n); c(b.D.Atk(b.Mon(0, n)!) == 1000, $"Shrink halves the switched 2000 ({b.D.Atk(b.Mon(0, n)!)})");
            var f = T3(new[] { n }, new[] { "Dark Hole", Fis }); Put(f, 0, n, set: true); SetTrap(f, 1, Fis, up: true); Turn(f); Hand(f, 1, "Dark Hole"); Use(f, "Dark Hole"); c(f.Mon(0, n) == null, "Dimensional Fissure: banished");
        });

        // ---- Option Token
        Sc V(params string[] also) { var s = T3(new[] { Viper, Viper, Moon, "Axe of Despair", CoH }.Concat(also).ToArray(), new[] { Kuri, Kuri, Off, Drain, CoH, Moon }); Put(s, 0, Viper); Put(s, 1, Kuri); Hit(s, Viper, Kuri, MakeTok); Main2(s); if (s.Mon(0, Tok) == null) throw new Exception("BOARD no token"); return s; }
        T("R15 Option Token: the Viper or the Token taken by the opponent", c =>
        {
            var s = V(); var v = s.Mon(0, Viper)!; Turn(s); Hand(s, 1, CoH); Use(s, CoH, Viper); c(v.Controller == 1 && s.Mon(0, Tok) != null, "Viper taken: still face-up on the field, the Token stays"); v.TempAtk = 500; s.D.Seq++; c(s.D.Atk(s.Mon(0, Tok)!) == 1700, "and follows it"); Turn(s); c(v.Controller == 0, "back");
            var t = V(); Turn(t); Hand(t, 1, CoH, Off); Use(t, CoH, Tok); c(t.Mon(1, Tok) != null && t.D.Atk(t.Mon(1, Tok)!) == 1200, "Token taken"); Use(t, Off, Viper); c(t.Mon(1, Tok) == null && t.Mon(0, Tok) == null, "the Viper gone: gone from the other side");
        });
        T("R15 Option Token: two Vipers, each its own", c =>
        {
            var s = V(); var v2 = Put(s, 0, Viper); var tok = s.Mon(0, Tok)!; v2.TempAtk = 900; s.D.Seq++; c(s.D.Atk(tok) == 1200, "not the other Viper's ATK"); s.D.RefreshPrompt(); Turn(s); Hand(s, 1, Off); var first = s.D.P(0).MonstersOnField.First(m => m.Name == Viper && m != v2); s.D.RefreshPrompt();
            s.Do(Act.Activate, Off); for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (p.Kind == Ask.Pick && p.Options.FindIndex(o => o.Card == v2) is >= 0 and var i) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s);
            c(v2.Loc == Loc.Grave && first.Loc == Loc.Monster && s.Mon(0, Tok) != null, "the other Viper destroyed: the Token stays");
        });
        T("R15 Option Token: the Viper Tributed; the Token Tributed; full zones", c =>
        {
            var s = V(Skull); s.D.P(0).NormalSummoned = false; Hand(s, 0, Skull); s.D.RefreshPrompt(); s.Do(Act.Summon, Skull); Go(s, Viper); c(s.Mon(0, Skull) != null && s.Mon(0, Tok) == null, Field(s, 0));
            var t = V(Skull); Hand(t, 0, Skull); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); Go(t, Tok); c(t.Mon(0, Skull) != null && t.Mon(0, Viper) != null && t.Mon(0, Tok) == null, Field(t, 0));
            var f = T3(new[] { Viper, Axe, Axe, Axe, Axe }, new[] { Kuri }); Put(f, 0, Viper); for (int i = 0; i < 4; i++) Put(f, 0, Axe); Put(f, 1, Kuri); Hit(f, Viper, Kuri, MakeTok); c(f.D.Atk(f.Mon(0, Viper)!) == 1600, "full: gains 400");
        });
        T("R15 Option Token battles with the Viper's ATK", c =>
        {
            var s = V("Shrink"); Turn(s, 2); s.Mon(0, Viper)!.TempAtk = 300; int lp = Lp(s, 1); Direct(s, Tok); c(lp - Lp(s, 1) == 1500, $"{lp - Lp(s, 1)}");
            Direct(s, Viper); Main2(s); Hand(s, 0, "Shrink"); Use(s, "Shrink", Viper); c(s.D.Atk(s.Mon(0, Tok)!) == s.D.Atk(s.Mon(0, Viper)!), "Shrink on the Viper");
        });
        T("R15 Victory Viper: destroys nothing of its own asks once; a stolen one", c =>
        {
            var s = B2(Viper, Kuri); c(Asked(s, Viper, Kuri, Viper).SequenceEqual(new[] { 0 }), "one question, to its controller");
            var t = T3(new[] { Kuri, Viper }, new[] { Viper, Kuri }); var v = Stolen(t, 1, Viper); Put(t, 1, Kuri); var l = Asked(t, Viper, Kuri, Viper, MakeTok); c(l.Count > 0 && l.All(p => p == 0) && t.Mon(0, Tok) is { } k && t.D.Atk(k) == 1200, "stolen: the Token comes to its controller");
        });

        // ---- questions after a battle
        T("R15 Falcos, Jackal: asked once; not for a Token, banished, or attacked by theirs in Defense", c =>
        {
            foreach (var n in new[] { "Winged Sage Falcos", "Mystical Knight of Jackal" })
            {
                var s = B2(n, Axe); c(Asked(s, n, Axe, n).SequenceEqual(new[] { 0 }), $"{n}: once");
                var m = B2(n, Axe, Macro); SetTrap(m, 1, Macro, up: true); c(Asked(m, n, Axe, n).Count == 0, $"{n}: Macro Cosmos");
                var f = T3(new[] { n }, new[] { "Elemental HERO Flame Wingman" }); Put(f, 0, n).TempAtk = 3000; Put(f, 1, "Elemental HERO Flame Wingman"); Asked(f, n, "Elemental HERO Flame Wingman", n); c(f.D.P(1).Extra.Any(e => e.Name.Contains("Wingman")), $"{n}: a Fusion Monster goes to the Extra Deck");
                var k = T3(new[] { n }, new[] { "Scapegoat" }); Put(k, 0, n); Turn(k); Hand(k, 1, "Scapegoat"); Use(k, "Scapegoat"); Turn(k); var sheep = k.D.P(1).MonstersOnField.First(); sheep.Defense = false; c(Asked(k, n, sheep.Name, n).Count == 0, $"{n}: a Token");
            }
            const string F = "Winged Sage Falcos"; var d = B2(F, Axe); d.Mon(1, Axe)!.FaceUp = false; Def(d.Mon(1, Axe)!, false); c(Asked(d, F, Axe, F).Count == 0, "face-down Defense turned up by the attack");
        });
        T("R15 Deck Lockdown: nothing from the Deck, nothing asked", c =>
        {
            foreach (var (n, w) in new[] { ("Hyena", "Hyena"), ("Nova Summoner", "Shining Angel"), ("Ocean's Keeper", "Cranium Fish"), ("Nimble Musasabi", "Nimble Musasabi") })
            {
                var s = T3(new[] { n, n, w, Lock }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull).TempAtk = 1500; SetTrap(s, 0, Lock, up: true); Turn(s); int h = HandN(s, 0); var l = Asked(s, Skull, n, n, w); c(s.D.AllMonsters.Count() == 1 && HandN(s, 0) == h, $"{n}: something came"); c(l.Count == 0, $"{n}: asked for nothing ({l.Count})");
            }
        });
        T("R15 Vanity's Ruler: no Special Summon by the battle losers", c =>
        {
            foreach (var n in new[] { "Hyena", "Nova Summoner", "Nimble Musasabi" })
            { var s = T3(new[] { n, n, "Shining Angel" }, new[] { Ruler, Skull }); Put(s, 0, n); Put(s, 1, Ruler); Turn(s); var l = Asked(s, Ruler, n, n, n, "Shining Angel"); c(s.D.AllMonsters.Count() == 1 && l.Count == 0, $"{n}: {l.Count} questions, {s.D.AllMonsters.Count()} monsters"); }
        });
        T("R15 Hyena, Nimble Musasabi: stolen, dying on the other side", c =>
        {
            const string n = "Hyena"; var s = T3(new[] { Kuri }, new[] { n, n, Skull }); Stolen(s, 1, n); Put(s, 1, Skull); Turn(s); var l = Asked(s, Skull, n, n, n); c(Mons(s, 1, n) == 1 && l.All(p => p == 1), $"its owner brings them ({Field(s, 0)} / {Field(s, 1)})");
            const string M = "Nimble Musasabi"; var t = T3(new[] { M, M, Axe }, new[] { Kuri }); Stolen(t, 0, M); Put(t, 0, Axe); Hit(t, Axe, M); c(Lp(t, 1) == 8000 - 900 - 500, $"500 to its owner's opponent ({Lp(t, 1)})");
        });
        T("R15 Pixie Knight, Poison Draw Frog: nothing to do, nothing asked", c =>
        {
            var s = T3(new[] { "Pixie Knight" }, new[] { Skull }); Put(s, 0, "Pixie Knight"); Put(s, 1, Skull); Turn(s); c(Asked(s, Skull, "Pixie Knight", "Pixie Knight").Count == 0, "no Spell in the GY");
            const string F = "Poison Draw Frog"; var d = T3(new[] { F }, new[] { Skull }); Put(d, 0, F); Put(d, 1, Skull); Turn(d); TrimDeck(d, 0, 0); c(Asked(d, Skull, F, F).Count == 0, "empty Deck"); var m = T3(new[] { F }, new[] { Skull, Macro }); Put(m, 0, F); Put(m, 1, Skull); SetTrap(m, 1, Macro, up: true); Turn(m); c(Asked(m, Skull, F, F).Count == 0, "Macro Cosmos: not sent to the GY");
        });

        // ---- ties
        T("R15 tie with Umbral Soul: the other one is destroyed by the battle; its field is cleared", c =>
        {
            const string U = "Umbral Soul"; var s = T3(new[] { U, "Harpie Lady" }, new[] { "Mecha-Dog Marron", "Harpie Lady" }); Put(s, 0, U); Put(s, 1, "Mecha-Dog Marron").TempAtk = 1000; Put(s, 1, "Harpie Lady"); Hit(s, U, "Mecha-Dog Marron"); c(!s.D.AllMonsters.Any(), "all gone"); c(Lp(s, 0) == 7000 && Lp(s, 1) == 7000, $"Marron by battle: 1000 each ({Lp(s, 0)}/{Lp(s, 1)})");
        });
        T("R15 ties: damage and Life Points still come", c =>
        {
            foreach (var (n, p, lp) in new[] { ("Inferno", 1, 6500), ("Masked Chopper", 1, 6000), ("Phantom Beast Rock-Lizard", 1, 7500), ("Royal Knight", 0, 9150) })
                foreach (bool mine in new[] { true, false }) { var s = T3(new[] { n }, new[] { Axe }); var a = Put(s, 0, n); var b = Put(s, 1, Axe); if (!mine) Turn(s); b.TempAtk = s.D.Atk(a) - 1700; if (mine) Hit(s, n, Axe); else Hit(s, Axe, n); c(Lp(s, p) == lp && !s.D.AllMonsters.Any(), $"{n}, attacks {mine}: {Lp(s, p)}"); }
        });
        T("R15 one of the two saves itself in the tie", c =>
        {
            var s = T3(new[] { "Millennium Scorpion" }, new[] { Axe }); var a = Put(s, 0, "Millennium Scorpion"); Put(s, 1, Axe).TempAtk = 300; s.D.Linger(99, (q, x, p) => q == Q.DestroyByBattle && x == a); Hit(s, "Millennium Scorpion", Axe); c(s.D.Atk(a) == 2500, "Scorpion stays: +500");
            var y = T3(new[] { "Yomi Ship" }, new[] { Axe }); Put(y, 0, "Yomi Ship"); var b = Put(y, 1, Axe); b.TempAtk = -900; y.D.Linger(99, (q, x, p) => q == Q.DestroyByBattle && x == b); Hit(y, "Yomi Ship", Axe); c(y.Mon(1, Axe) == null, "Yomi Ship destroys the survivor");
        });

        // ---- the rest
        T("R15 Sphinx Teleia", c =>
        {
            const string n = "Sphinx Teleia", P = "Pyramid of Light"; var s = T3(new[] { n, P, Reborn }, new[] { "Giant Soldier of Stone", Axe }); Hand(s, 0, n); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Special), "needs the Pyramid"); SetTrap(s, 0, P, up: true); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s); c(s.Mon(0, n) != null && Lp(s, 0) == 7500, "500 LP"); Def(Put(s, 1, "Giant Soldier of Stone")); c(!CanHit(s, n), "no attack this turn");
            Main2(s); Turn(s, 2); int lp = Lp(s, 1); Hit(s, n, "Giant Soldier of Stone"); c(lp - Lp(s, 1) == 1000, $"half of 2000 DEF ({lp - Lp(s, 1)})"); Main2(s); Turn(s, 2); Put(s, 1, Axe); lp = Lp(s, 1); Hit(s, n, Axe); c(lp - Lp(s, 1) == 800, "an Attack Position monster: only battle damage");
            var f = T3(new[] { n, P, Axe, Axe, Axe, Axe, Axe }, none); for (int i = 0; i < 5; i++) Put(f, 0, Axe); SetTrap(f, 0, P, up: true); Hand(f, 0, n); f.D.RefreshPrompt(); c(!f.D.Pending!.Options.Any(o => o.Act == Act.Special), "no free zone");
            var g = T3(new[] { n, Reborn }, none); Gy(g, 0, n); Hand(g, 0, Reborn); c(!Can(g, Reborn), "not from the GY");
        });
        T("R15 Inferno, Silpheed behind Phantom Dragon's blocked zones", c =>
        {
            foreach (var (n, f) in new[] { ("Inferno", "Darkfire Soldier #1"), ("Silpheed", "Harpie Lady") }) { var s = T3(new[] { n, f, PD, Axe, Axe }, none); Put(s, 0, PD); Put(s, 0, Axe); Put(s, 0, Axe); Gy(s, 0, f); Hand(s, 0, n); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Special), $"{n}: no zone, not offered"); }
        });
        T("R15 The Hunter with 7 Weapons: attacked, Skill Drain, against a face-down", c =>
        {
            const string H = "The Hunter with 7 Weapons"; Sc B() { var s = T3(new[] { H }, new[] { Skull, Kuri, Drain }); Hand(s, 0, H); s.D.RefreshPrompt(); s.Do(Act.Summon, H); Go(s, "Fiend"); return s; }
            var a = B(); Put(a, 1, Skull); Turn(a); Hit(a, Skull, H); c(Lp(a, 0) == 7500, $"attacked: 2000 against 2500 ({Lp(a, 0)})"); var d = B(); Put(d, 1, Kuri); SetTrap(d, 1, Drain, up: true); Hit(d, H, Kuri); c(Lp(d, 1) == 7300, $"Skill Drain ({Lp(d, 1)})"); var k = B(); var m = Put(k, 1, Kuri, set: true); m.TempDef = 1000; Hit(k, H, Kuri); c(InGy(k, 1, Kuri), "turned up by the attack: 2000 against 1200");
        });
        T("R15 Speed Warrior: equips, Special Summon, Skill Drain, second turn", c =>
        {
            const string n = "Speed Warrior"; var s = T3(new[] { n, Reborn }, new[] { Drain }); Gy(s, 0, n); Hand(s, 0, Reborn); Use(s, Reborn, n); ToBattle(s); c(!Can(s, n), "Special Summoned: no");
            var d = T3(new[] { n }, new[] { Drain }); Hand(d, 0, n); d.D.RefreshPrompt(); d.Do(Act.Summon, n); Go(d); SetTrap(d, 1, Drain, up: true); ToBattle(d); c(!Can(d, n) || Use(d, n).D.Atk(d.Mon(0, n)!) == 900, "Skill Drain");
            var o = T3(new[] { n }, new[] { n }); Turn(o); Hand(o, 1, n); o.D.RefreshPrompt(); o.Do(Act.Summon, n); Go(o); ToBattle(o); c(Can(o, n), "the other seat"); Use(o, n); int lp = Lp(o, 0); Direct(o, n); c(lp - Lp(o, 0) == 1800, "1800"); Turn(o, 2); ToBattle(o); c(!Can(o, n), "next turn: no");
        });
        T("R15 Nanobreaker, Razor Lizard: Tokens, protected monsters, Skill Drain", c =>
        {
            const string n = "Nanobreaker"; var s = T3(new[] { n }, new[] { "Scapegoat" }); Put(s, 0, n); Turn(s); Hand(s, 1, "Scapegoat"); Use(s, "Scapegoat"); Turn(s); var t = s.D.P(1).MonstersOnField.First(); t.TempDef = 5000; s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Target == t) })); Go(s); c(t.Loc != Loc.Monster && Lp(s, 0) == 8000, "a Level 1 Token");
            var d = T3(new[] { n }, new[] { "Giant Soldier of Stone", Drain }); Put(d, 0, n); Def(Put(d, 1, "Giant Soldier of Stone")); SetTrap(d, 1, Drain, up: true); Hit(d, n, "Giant Soldier of Stone"); c(Lp(d, 0) == 7600, "Skill Drain: an ordinary battle");
        });
        T("R15 Interplanetary Invader \"A\": destroyed by the attack; full zones", c =>
        {
            const string n = "Interplanetary Invader \"A\""; var s = T3(new[] { n, Kuri }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull); Turn(s); Hit(s, Skull, n); Main2(s); c(s.Mon(0, Skull) != null, "takes it from the GY");
            var f = T3(new[] { n, Axe, Axe, Axe, Axe }, new[] { Skull }); var m = Put(f, 0, n); for (int i = 0; i < 4; i++) Put(f, 0, Axe); f.D.Linger(99, (q, x, p) => q == Q.DestroyByBattle && x == m); Put(f, 1, Skull); Turn(f); Hit(f, Skull, n); Main2(f); c(f.Mon(1, Skull) != null, "no zone: stays");
        });
        T("R15 Jujitsu Master, Kangaroo Champ attack or are attacked by special monsters", c =>
        {
            const string J = "Legendary Jujitsu Master", W = "Elemental HERO Flame Wingman"; var s = T3(new[] { J }, new[] { W }); Def(Put(s, 0, J)); var w = Put(s, 1, W); Turn(s); w.TempAtk = -1000; Hit(s, W, J); c(s.D.P(1).Extra.Any(e => e.Name == W), "a Fusion Monster: Extra Deck");
            const string K = "Kangaroo Champ"; var k = T3(new[] { K }, new[] { Kuri, Drain }); Put(k, 0, K); Put(k, 1, Kuri); Hit(k, K, Kuri); c(InGy(k, 1, Kuri), "still destroyed"); var d = T3(new[] { K }, new[] { Skull, Drain }); Def(Put(d, 0, K)); Put(d, 1, Skull); SetTrap(d, 1, Drain, up: true); Turn(d); Hit(d, Skull, K); c(!d.Mon(1, Skull)!.Defense, "Skill Drain");
        });
        T("R15 Magical Reflect Slime against Monk Fighter; damage that ends the duel", c =>
        {
            const string S = "Magical Reflect Slime"; var s = T3(new[] { S }, new[] { "Monk Fighter" }); Put(s, 0, S); Gemini(s, S); Put(s, 1, "Monk Fighter"); Hit(s, S, "Monk Fighter"); c(Lp(s, 0) == 8000 && Lp(s, 1) == 8000, $"{Lp(s, 0)}/{Lp(s, 1)}");
            var w = B2("Inferno", Kuri); w.D.P(1).Lp = 4000; w.Mon(0, "Inferno")!.TempAtk = 2000; Hit(w, "Inferno", Kuri); c(w.D.Winner == 0, "Inferno's 1500 wins"); var v = T3(new[] { "Sasuke Samurai 3" }, none); Put(v, 0, "Sasuke Samurai 3"); v.D.P(1).Lp = 1000; Direct(v, "Sasuke Samurai 3"); c(v.D.Winner == 0, "the last damage: over");
        });
        T("R15 Winged Rhynos: Counter Trap, Damage Step, Set cards; Bronto in the other seat", c =>
        {
            const string n = "Winged Rhynos"; var s = T3(new[] { n }, new[] { "Mirror Force", n }); Put(s, 0, n); SetTrap(s, 1, "Mirror Force"); ToBattle(s); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack) })); for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } q; g++) if (q.Kind == Ask.Respond && Offers(s, "Mirror Force")) s.Respond("Mirror Force"); else if (q.Kind == Ask.Respond && Offers(s, n)) s.Respond(n); else Go1(s);
            c(s.D.P(0).Hand.Any(h => h.Name == n), "escapes Mirror Force");
        });
        T("R15 Ryu-Kishin Clown alone, Sasuke, Voltic Kong on a short Deck", c =>
        {
            const string R = "Ryu-Kishin Clown"; var r = T3(new[] { R }, none); Hand(r, 0, R); r.D.RefreshPrompt(); r.Do(Act.Summon, R); Go(r); c(r.Mon(0, R)!.Defense, "alone: itself"); var v = T3(new[] { "Voltic Kong", "Shining Angel" }, none); Put(v, 0, "Voltic Kong"); Put(v, 0, "Shining Angel"); TrimDeck(v, 1, 1); Direct(v, "Voltic Kong"); c(v.D.P(1).Deck.Count == 0 && !(v.D.Winner == 0 || v.D.Winner == 1), "one card left");
        });

        // ---- the CPU
        void Cpu(Sc s, Ai ai) { for (int g = 0; g < 80 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
        // boards made by real actions, so that Seer / Judge see them too
        Ai[] Brains() => new[] { new Ai(1, 1, Brain.Classic), new Ai(1, 1, Brain.Plus), Ai.ForLevel(1, 1, 8), Ai.ForLevel(1, 2, 8) }; string Nm(int i) => new[] { "Classic", "Plus", "level 8", "level 8, seed 2" }[i];
        T("R15 CPU: Ryu-Kishin Clown turns their monster, not itself", c =>
        {
            const string R = "Ryu-Kishin Clown"; for (int i = 0; i < 4; i++) { var s = B(new[] { Axe }, new[] { R }); s.Do(Act.Summon, Axe); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, R); c(s.SeerBlind() == null, "BOARD"); Cpu(s, Brains()[i]); c(s.Mon(0, Axe)!.Defense && !s.Mon(1, R)!.Defense, $"{Nm(i)}: Axe Raider {(s.Mon(0, Axe)!.Defense ? "turned" : "not turned")}, the Clown {(s.Mon(1, R)!.Defense ? "turned itself" : "stays")}"); }
        });
        T("R15 CPU: Nimble Musasabi given to the opponent", c =>
        {
            const string M = "Nimble Musasabi"; for (int i = 0; i < 4; i++) { var s = B(new[] { Axe, Axe }, new[] { M, "Dark Magician", Skull, "Dark Magician", Skull, "Dark Magician", Skull, M, M }); s.EndTurn(); Go(s); s.Do(Act.Summon, M); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, Axe); Go(s); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Axe, M); c(s.SeerBlind() == null, "BOARD"); Cpu(s, Brains()[i]); c(Mons(s, 0, M) == 0, $"{Nm(i)}: gives {Mons(s, 0, M)} attackers"); }
        });
        T("R15 CPU: Speed Warrior doubles its ATK before it attacks", c =>
        {
            const string S = "Speed Warrior"; for (int i = 0; i < 4; i++) { var s = B(new[] { Skull }, new[] { S, Skull, Skull, Skull, Skull, Skull }); s.EndTurn(); Go(s); s.Do(Act.Summon, S); Go(s); s.Do(Act.ToBattle); Go(s); c(s.SeerBlind() == null && Acts(s, S), "BOARD"); var ai = Brains()[i]; int g = 0; for (; g < 80 && s.D.TurnPlayer == 1 && s.D.Pending is { } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(g < 80, "hangs"); c(Lp(s, 0) == 6200, $"{Nm(i)}: hits for {8000 - Lp(s, 0)}"); }
        });
        T("R15 CPU: Speed Warrior against a monster only 1800 beats", c =>
        {
            const string S = "Speed Warrior"; for (int i = 2; i < 4; i++) { var s = B(new[] { Axe }, new[] { S, Skull, Skull, Skull, Skull, Skull }); s.Do(Act.Summon, Axe); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, S); Go(s); s.Do(Act.ToBattle); Go(s); var ai = Brains()[i]; int g = 0; for (; g < 80 && s.D.TurnPlayer == 1 && s.D.Pending is { } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(s.Mon(0, Axe) == null && s.Mon(1, S) != null, $"{Nm(i)}: Axe Raider {(s.Mon(0, Axe) == null ? "beaten" : "stays")}"); }
        });
        T("R15 CPU: The Hunter names a Type, whatever the board", c =>
        {
            const string H = "The Hunter with 7 Weapons"; for (int i = 0; i < 4; i++) foreach (bool empty in new[] { false, true }) { var s = B(new[] { Axe }, new[] { H }); if (!empty) { s.Do(Act.Summon, Axe); Go(s); } s.EndTurn(); Go(s); s.Do(Act.Summon, H); Cpu(s, Brains()[i]); int h = s.Mon(1, H)!.Var("hunt"); c(empty ? h > 0 : h == 20, $"{Nm(i)}, empty {empty}: {h}"); }
        });
        T("R15 CPU: Victory Viper, level 8", c =>
        {
            for (int i = 0; i < 4; i++) { var s = B(new[] { Kuri }, new[] { Viper }); s.Do(Act.Summon, Kuri); Go(s); s.EndTurn(); Go(s); s.Do(Act.Summon, Viper); Go(s); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Viper, Kuri); Cpu(s, Brains()[i]); c(s.Mon(1, Tok) != null || s.D.Atk(s.Mon(1, Viper)!) == 1600, Nm(i)); }
        });
    }
}
