using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 11: every card of the groups "Protection / negate on target", "Continuous locks", "Tribute-summon /
/// Monarch-style" and "Graveyard triggers" against its text.
static partial class LabTests
{
    static void Patch11(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Moon = "Book of Moon", Reborn = "Monster Reborn",
            Axe = "Axe Raider", Hole = "Dark Hole", Jar = "Jar of Greed", Steroid = "Axe of Despair", Raigeki = "Raigeki", Reaper = "Man-Eater Bug", Wight = "Skull Servant", Drain = "Skill Drain", Macro = "Macro Cosmos";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        // Tribute Summon from the hand, the picks named
        Card Trib(Sc s, string card, params string[] want) { Hand(s, s.D.TurnPlayer, card); s.D.RefreshPrompt(); var c = s.D.P(s.D.TurnPlayer).Hand[0]; s.Do(Act.Summon, card); Go(s, want); return c; }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }

        // ------------------------------------------------------------------ Continuous locks
        T("P11 Ancient Gear Knight", c =>
        {
            const string n = "Ancient Gear Knight";
            foreach (bool on in new[] { false, true })
            { var s = T3(new[] { n }, new[] { Jar, Kuri }); Put(s, 0, n); if (on) Gemini(s, n); SetTrap(s, 1, Jar); ToBattle(s); s.D.RefreshPrompt(); s.D.Submit(new Command(0, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack) })); c(With(s, Jar) != on, $"Traps during its attack, Gemini Summoned {on}"); }
        });
        T("P11 Batteryman D", c =>
        {
            const string n = "Batteryman D", o = "Batteryman AA";
            var s = T3(new[] { Skull }, new[] { n, o, Axe }); Put(s, 0, Skull); Put(s, 1, n); Put(s, 1, o); Put(s, 1, Axe); c(!CanStrike(s, Skull, o) && CanStrike(s, Skull, n) && CanStrike(s, Skull, Axe), "only the other Thunder monsters are safe");
        });
        T("P11 Belial - Marquis of Darkness", c =>
        {
            const string n = "Belial - Marquis of Darkness";
            var s = T3(new[] { Skull, Off, Reaper }, new[] { n, Axe, Kuri }); Put(s, 0, Skull); Put(s, 1, n); Put(s, 1, Axe); Put(s, 1, Kuri, set: true); Hand(s, 0, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off);
            c(s.Has(Ask.Pick) && !Offers(s, Axe) && Offers(s, n), "Spells can only target Belial"); Go(s, Skull); c(!CanStrike(s, Skull, Axe), "nor attacks");
            var t = T3(new[] { Reaper }, new[] { n, Axe }); Put(t, 1, n); var a = Put(t, 1, Axe); FlipIt(t, Reaper, Axe); c(a.Loc == Loc.Grave, "monster effects may");
        });
        T("P11 Grinder Golem", c =>
        {
            const string n = "Grinder Golem";
            var s = T3(new[] { n, Kuri }, none); Hand(s, 0, n, Kuri); c(!May(s, Act.Summon, n) && !May(s, Act.Set, n), "no Normal Summon"); s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s);
            c(s.Mon(1, n) != null && s.D.P(0).MonstersOnField.Count(m => m.IsToken && !m.Defense) == 2 && !May(s, Act.Summon, Kuri), "2 Tokens, no Normal Summon after it");
            var t = T3(new[] { n, Kuri }, none); Hand(t, 0, n, Kuri); t.D.RefreshPrompt(); t.Do(Act.Summon, Kuri); Go(t); c(!May(t, Act.Special, n), "not after a Normal Summon");
        });
        T("P11 Harpie's Pet Baby Dragon", c =>
        {
            const string n = "Harpie's Pet Baby Dragon", H = "Harpie Lady 1", H2 = "Harpie Lady 2", H3 = "Harpie Lady 3";
            var s = T3(new[] { n, H, H2, H3 }, new[] { Skull, Axe }); var b = Put(s, 0, n); Put(s, 0, H); Put(s, 1, Axe); c(s.D.Atk(b) == 1200 + 300 && !Can(s, n), $"1 Harpie ({s.D.Atk(b)})");
            Put(s, 0, H2); c(s.D.Atk(b) == 2400 + 300 && s.D.Def(b) == 1200 && !Can(s, n), $"2: doubled ({s.D.Atk(b)})"); Put(s, 0, H3); Use(s, n, Axe); c(s.Mon(1, Axe) == null && !Can(s, n), "3: destroys 1 card, once per turn");
            Turn(s); Put(s, 1, Skull); c(!CanStrike(s, Skull, H) && CanStrike(s, Skull, n), "the other Harpies can't be attacked");
        });
        T("P11 Hieracosphinx", c =>
        {
            const string n = "Hieracosphinx"; var s = T3(new[] { Skull }, new[] { n, Kuri, Axe }); Put(s, 0, Skull); Put(s, 1, n); Put(s, 1, Kuri, set: true); Def(Put(s, 1, Axe)); c(!CanStrike(s, Skull, Kuri) && CanStrike(s, Skull, Axe), "face-down only");
        });
        T("P11 Horus' Servant", c =>
        {
            const string n = "Horus' Servant", h = "Horus the Black Flame Dragon LV4";
            var s = T3(new[] { Off, Reaper }, new[] { n, h }); Put(s, 1, n); Put(s, 1, h); Hand(s, 0, Off); s.D.RefreshPrompt(); s.Do(Act.Activate, Off); c(!Offers(s, h) || !s.Has(Ask.Pick), "no Spell target"); Go(s, n); c(s.Mon(1, h) != null && s.Mon(1, n) == null, "the Servant is");
            var t = T3(new[] { "Exiled Force" }, new[] { n, h }); Put(t, 1, n); Put(t, 1, h); Put(t, 0, "Exiled Force"); Use(t, "Exiled Force", h); c(t.Mon(1, h) != null && t.Mon(1, n) == null, "nor a monster effect's");
        });
        T("P11 Invader of Darkness, Mechanical Hound", c =>
        {
            const string i = "Invader of Darkness", h = "Mechanical Hound";
            var s = T3(new[] { Moon, Pot, Mst }, new[] { i }); Put(s, 1, i); Hand(s, 0, Moon, Pot); c(!Can(s, Moon) && Can(s, Pot), "Quick-Play Spells only"); SetTrap(s, 0, Mst); Up(s, 1, i == "" ? i : i.Length > 0 && s.D.P(1).Deck.Any(k => k.Name == Jar) ? Jar : s.D.P(1).Deck[0].Name); c(!Can(s, Mst), "Set ones too");
            var t = T3(new[] { Moon, Pot }, new[] { h, Kuri }); Put(t, 1, h); Hand(t, 0, Pot); c(!Can(t, Pot), "no hand: no Spells"); Hand(t, 1, Kuri); c(Can(t, Pot), "with a hand");
        });
        T("P11 Iris, the Earth Mother, Lightning Punisher", c =>
        {
            foreach (var (n, draw) in new[] { ("Iris, the Earth Mother", true), ("Lightning Punisher", false) })
                foreach (var (links, dup) in new[] { (3, false), (3, true), (2, false) })
                {
                    var s = T3(new[] { n, Off, Kuri }, new[] { Jar, Mst, "Dust Tornado", "Waboku", Axe, Jar, Wall }); Put(s, 0, n); Put(s, 1, Axe); Put(s, 1, Wall); SetTrap(s, 1, Jar); SetTrap(s, 1, "Waboku"); if (dup) SetTrap(s, 1, Jar);
                    Turn(s); Turn(s); Hand(s, 0, Off); int cards = s.D.P(1).FieldCards.Count(), hand = 0;
                    s.D.RefreshPrompt(); s.Do(Act.Activate, Off); if (s.Has(Ask.Pick)) s.D.Submit(new Command(0, new[] { s.D.Pending!.Options.FindIndex(o => o.Card?.Name == Axe) }));
                    int l = 1; for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
                    { var want = dup ? Jar : l == 1 ? Jar : "Waboku"; int k = p.Kind == Ask.Respond && l < links ? p.Options.FindIndex(o => o.Card?.Name == want) : -1; if (k >= 0) { l++; s.D.Submit(new Command(p.Player, new[] { k })); } else Go1(s); }
                    hand = HandN(s, 0); int left = s.D.P(1).FieldCards.Count(); bool did = draw ? hand == 1 : left == cards - 1 - (links - 1) - 1; c(l == links && did == (links == 3 && !dup), $"{n}: {links} links, same name {dup}: hand {hand}, field {cards} to {left}");
                }
        });
        T("P11 Protector of the Sanctuary", c =>
        {
            const string n = "Protector of the Sanctuary"; var s = T3(new[] { n, Pot }, new[] { Pot }); Put(s, 0, n); Hand(s, 0, Pot); Use(s, Pot); c(HandN(s, 0) == 2, "yours works"); Turn(s); int h = HandN(s, 1); c(h == 1, "their Draw Phase"); Hand(s, 1, Pot); if (Can(s, Pot)) Use(s, Pot); c(HandN(s, 1) <= 1 && s.D.P(1).Hand.All(k => k.Name == Pot), "no draw by effects");
        });
        T("P11 Sage of Silence, Sage of Stillness", c =>
        {
            foreach (var (n, spells) in new[] { ("Sage of Silence", true), ("Sage of Stillness", false) })
            {
                var s = T3(new[] { n }, new[] { Kuri, Pot, Jar }); Put(s, 0, n); Put(s, 1, Kuri); SetTrap(s, 1, Jar); Hit(s, n, Kuri); Turn(s); Hand(s, 1, Pot); c(Can(s, Pot) != spells && Can(s, Jar) == spells, $"{n}: their next turn");
                Turn(s, 2); Hand(s, 1, Pot); c(Can(s, Pot) && Can(s, Jar), $"{n}: only that turn");
            }
        });
        T("P11 The Wicked Avatar", c =>
        {
            const string n = "The Wicked Avatar";
            var s = T3(new[] { n, n, Axe, Axe, Axe, Reborn, Kuri }, new[] { Skull, Pot, Jar }); foreach (var _ in new int[2]) Put(s, 0, Axe); Hand(s, 0, n); c(!May(s, Act.Summon, n), "3 Tributes"); Put(s, 0, Axe); Put(s, 1, Skull); SetTrap(s, 1, Jar); var a = Trib(s, n, Axe, Axe, Axe);
            c(a.Loc == Loc.Monster && Stat(s, a, 2600, 2600), $"100 above the highest ({s.D.Atk(a)})"); Turn(s); Hand(s, 1, Pot); c(!Can(s, Pot) && !Can(s, Jar), "their 1st turn"); Turn(s, 2); Hand(s, 1, Pot); c(!Can(s, Pot), "their 2nd turn"); Turn(s, 2); Hand(s, 1, Pot); c(Can(s, Pot), "then free");
            var b = Put(s, 0, n); c(Stat(s, a, 2600, 2600) && Stat(s, b, 2600, 2600), "2 Avatars don't count each other");
            var t = T3(new[] { n, Reborn }, none); Gy(t, 0, n); Hand(t, 0, Reborn); c(!Can(t, Reborn), "no Special Summon");
        });
        T("P11 Tualatin", c =>
        {
            const string n = "Tualatin";
            foreach (int copies in new[] { 1, 2 })
            {
                var s = T3(new[] { n, n, Kuri, Kuri, Axe, Earth }, new[] { Skull, Skull, Skull, Axe, Kuri }); for (int i = 0; i < 2; i++) Put(s, 0, Kuri); Put(s, 0, Axe); Turn(s); for (int i = 0; i < 3; i++) Put(s, 1, Skull); Hand(s, 0, Enumerable.Repeat(n, copies).ToArray());
                ToBattle(s); void Atk(string t) { s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, t); }
                Atk(Kuri); c(!With(s, n), "1 of 3 fell"); Atk(Kuri); c(!With(s, n), $"2 of 3 fell ({copies} in hand)"); Atk(Axe);
                Until(s, n); Go(s, "DARK"); bool used = true; var m = s.Mon(0, n); c(used && m != null, "all fell"); if (m == null) return; c(s.D.P(1).MonstersOnField.All(k => k.Name != Skull) == (m.Var("tualattr") == 2), "the Attribute's monsters are destroyed");
                m.Vars["tualattr"] = 2; Hand(s, 1, Kuri, Axe); Main2(s); c(!May(s, Act.Summon, Kuri) && May(s, Act.Summon, Axe), "no Summon of that Attribute");
            }
        });
        T("P11 Vanity's Ruler", c =>
        {
            const string n = "Vanity's Ruler"; var s = T3(new[] { n, Reborn, Kuri }, new[] { Reborn, Kuri }); Put(s, 0, n); Gy(s, 0, Kuri); Gy(s, 1, Kuri); Hand(s, 0, Reborn); c(Can(s, Reborn), "you may"); Turn(s); Hand(s, 1, Reborn); c(!Can(s, Reborn), "they may not");
        });

        // ------------------------------------------------------------------ Protection / negate on target
        T("P11 Abyssal Kingshark", c =>
        {
            const string n = "Abyssal Kingshark"; var s = T3(new[] { Hole, Hole, Off }, new[] { n, n }); var k = Put(s, 1, n); Hand(s, 0, Hole, Hole); Use(s, Hole); c(k.Loc == Loc.Monster, "Dark Hole doesn't target"); Use(s, Hole); c(k.Loc == Loc.Grave, "once per turn");
            k = Put(s, 1, n); Hand(s, 0, Off); Use(s, Off, n); c(k.Loc == Loc.Grave, "a targeting effect");
        });
        T("P11 Chaos Command Magician", c =>
        {
            const string n = "Chaos Command Magician", f = "Exiled Force"; var s = T3(new[] { f, Off }, new[] { n }); Put(s, 0, f); var m = Put(s, 1, n); Use(s, f, n); c(m.Loc == Loc.Monster, "a monster effect"); Hand(s, 0, Off); Use(s, Off, n); c(m.Loc == Loc.Grave, "a Spell isn't");
        });
        T("P11 Freed the Matchless General, Frontier Wiseman, Dark General Freed: Spells", c =>
        {
            foreach (var (n, other, safe) in new[] { ("Freed the Matchless General", Axe, false), ("Frontier Wiseman", Axe, true), ("Dark General Freed", Skull, true) })
            {
                var s = T3(new[] { Off, Off, Raigeki }, new[] { n, other }); var g = Put(s, 1, n); var o = Put(s, 1, other); Hand(s, 0, Off, Off); Use(s, Off, other); c((o.Loc == Loc.Monster) == safe, $"{n}: {other} targeted"); Use(s, Off, n); c((g.Loc == Loc.Monster) == (n != "Frontier Wiseman"), $"{n}: itself targeted"); c(s.D.P(0).Grave.Count(k => k.Name == Off) == 2, "the Spell is destroyed");
                var t = T3(new[] { n, Steroid }, none); g = Put(t, 0, n); int a = t.D.Atk(g); Hand(t, 0, Steroid); Use(t, Steroid, n, "No"); if (n != "Frontier Wiseman") c(t.D.Atk(g) == a && InGy(t, 0, Steroid), $"{n}: your own Spells too");
            }
        });
        T("P11 Freed the Matchless General, Dark General Freed: Draw Phase", c =>
        {
            foreach (var (n, w) in new[] { ("Freed the Matchless General", Axe), ("Dark General Freed", "Dark Blade") })
            { var s = T3(new[] { n, w, Skull }, none); Put(s, 0, n); Turn(s); s.EndTurn(); Go(s, w); c(HandN(s, 0) == 1 && s.D.P(0).Hand[0].Name == w, $"{n}: 1 card, the monster ({string.Join(",", s.D.P(0).Hand.Select(h => h.Name))})"); }
            var r = T3(new[] { "Dark General Freed", Reborn }, none); Gy(r, 0, "Dark General Freed"); Hand(r, 0, Reborn); c(!Can(r, Reborn), "no Special Summon");
        });
        T("P11 Flint Lock", c =>
        {
            const string n = "Flint Lock", F = "Flint";
            var s = T3(new[] { n, F, F, Axe }, new[] { Skull }); var l = Put(s, 0, n); Put(s, 0, Axe); var k = Put(s, 1, Skull); Hand(s, 0, F); Use(s, F, Skull); c(s.D.Atk(k) == 2200, "Flint on Summoned Skull");
            Use(s, n, F); c(s.D.Atk(k) == 2500 && s.D.EquipsOf(l).Any() && s.D.Atk(l) == 1500 && May(s, Act.ChangePos, n), "moved to Flint Lock, which is unaffected"); Hand(s, 0, F); s.D.RefreshPrompt(); s.Do(Act.Activate, F); c(!Offers(s, n), "only 1 Flint"); Go(s, Axe);
            Use(s, n, Skull); c(s.D.Atk(k) == 2200 && !s.D.EquipsOf(l).Any(), "given to another monster"); c(!Can(s, n), "taking one is once per turn");
            var b = T3(new[] { n, F }, new[] { Skull }); l = Put(b, 0, n); Hand(b, 0, F); Use(b, F, n); Turn(b); Put(b, 1, Skull); Hit(b, Skull, n); c(l.Loc == Loc.Monster && Lp(b, 0) == 7000, "not destroyed by battle");
        });
        T("P11 Gellenduo", c =>
        {
            const string n = "Gellenduo", A = "Airknight Parshath", P = "Neo-Parshath, the Sky Paladin";
            var s = T3(new[] { n, P }, new[] { Skull, "Ookazi" }); var g = Put(s, 0, n); Hand(s, 0, P); c(May(s, Act.Summon, P), "2 Tributes for a LIGHT Fairy"); Def(g); Turn(s); Put(s, 1, Skull); Hit(s, Skull, n); c(g.Loc == Loc.Monster, "not by battle"); Main2(s); Hand(s, 1, "Ookazi"); Use(s, "Ookazi"); c(g.Loc == Loc.Grave, "damage destroys it");
            var t = T3(new[] { n, "Tri-Horned Dragon" }, none); Put(t, 0, n); Hand(t, 0, "Tri-Horned Dragon"); c(!May(t, Act.Summon, "Tri-Horned Dragon"), "1 for others");
        });
        T("P11 Phantom Beast Thunder-Pegasus", c =>
        {
            const string n = "Phantom Beast Thunder-Pegasus", G = "Gazelle the King of Mythical Beasts";
            var s = T3(new[] { n, G, Axe }, new[] { Skull, Skull }); Gy(s, 0, n); var g = Put(s, 0, G); Put(s, 0, Axe); Turn(s); Put(s, 1, Skull); Put(s, 1, Skull); ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Axe); c(!With(s, n), "Axe Raider attacked: no Battle Damage of a Phantom Beast");
            int lp = Lp(s, 0); s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, G); c(With(s, n) && g.Loc == Loc.Monster && Lp(s, 0) == lp && s.D.P(0).Banished.Any(k => k.Name == n), "saved, no damage");
            var t = T3(new[] { n, G }, new[] { Skull, Skull }); Gy(t, 0, n); g = Put(t, 0, G); Turn(t); Put(t, 1, Skull); Put(t, 1, Skull); ToBattle(t); t.D.RefreshPrompt(); t.Do(Act.Attack, Skull, G); With(t, n); t.D.RefreshPrompt(); t.Do(Act.Attack, Skull, G); Go(t); c(g.Loc == Loc.Grave, "that battle only");
        });
        T("P11 Sonic Chick", c =>
        {
            const string n = "Sonic Chick"; foreach (var (a, safe) in new[] { (Skull, true), (Axe, false) }) { var s = T3(new[] { a }, new[] { n }); Put(s, 0, a); var k = Def(Put(s, 1, n)); Hit(s, a, n); c((k.Loc == Loc.Monster) == safe, a); }
        });
        T("P11 Spirit Reaper", c =>
        {
            const string n = "Spirit Reaper"; var s = T3(new[] { n, Moon }, new[] { Skull, Kuri, Steroid }); var r = Put(s, 0, n); Hand(s, 1, Kuri); Direct(s, n); c(HandN(s, 1) == 0 && Lp(s, 1) == 7700, "random discard"); Turn(s); Put(s, 1, Skull); Hit(s, Skull, n); c(r.Loc == Loc.Monster, "not by battle"); Main2(s); Hand(s, 1, Steroid); Use(s, Steroid, n); c(r.Loc == Loc.Grave, "targeted: destroyed");
            var t = T3(new[] { n }, new[] { Hole, Moon }); r = Put(t, 0, n); Turn(t); Hand(t, 1, Moon); Use(t, Moon, n); c(r is { Loc: Loc.Monster, FaceUp: false }, "face-down now: not");
        });
        T("P11 Substitoad", c =>
        {
            const string n = "Substitoad", F = "Des Frog"; var s = T3(new[] { n, F, F, "Frog The Jam", Kuri }, new[] { Skull }); Put(s, 0, n); Put(s, 0, Kuri); Use(s, n, Kuri, F); c(s.Mon(0, F) != null && s.Mon(0, Kuri) == null, "a Frog from the Deck"); var f = s.Mon(0, F)!; Turn(s); Put(s, 1, Skull); Def(f); Hit(s, Skull, F); c(f.Loc == Loc.Monster, "Frogs not by battle");
            var t = T3(new[] { n, "Frog The Jam" }, none); Put(t, 0, n); c(!Can(t, n) || t.D.P(0).Deck.Any(k => k.Name.Contains("Frog") && k.Name != "Frog The Jam"), "never Frog The Jam"); c(!Can(NoTribute(s), n), "no Tribute possible");
        });
        T("P11 Super-Electromagnetic Voltech Dragon", c =>
        {
            const string n = "Super-Electromagnetic Voltech Dragon"; string[] bs = { "Batteryman D", "Batteryman C", "Batteryman AA", Axe };
            foreach (var b in bs)
            {
                var s = T3(new[] { n, b }, new[] { Kuri, Off }); Put(s, 0, b); var d = Trib(s, n, b); c(s.D.Atk(d) == (b == "Batteryman AA" ? 3400 : 2400) && s.D.Pierces(d) == (b == "Batteryman C"), $"{b}: ATK / piercing"); Turn(s); Hand(s, 1, Off); Use(s, Off, n); c((d.Loc == Loc.Monster) == (b == "Batteryman D"), $"{b}: Spell that targets it");
            }
        });
        T("P11 The Agent of Force - Mars", c =>
        {
            const string n = "The Agent of Force - Mars"; var s = T3(new[] { n, "The Sanctuary in the Sky" }, new[] { Hole, Skull }); var m = Put(s, 0, n); s.D.P(1).Lp = 5000; c(Stat(s, m, 0, 0), "no Sanctuary"); Up(s, 0, "The Sanctuary in the Sky"); c(Stat(s, m, 3000, 3000), "the difference"); s.D.P(1).Lp = 9000; c(Stat(s, m, 0, 0), "behind");
            Turn(s); Hand(s, 1, Hole); Use(s, Hole); c(m.Loc == Loc.Monster, "no Spell touches it");
        });
        T("P11 The Lady in Wight", c =>
        {
            const string n = "The Lady in Wight", K = "King of the Skull Servants"; var s = T3(new[] { n, n, Wight, K }, new[] { Hole, Skull }); var l = Put(s, 0, n); var w = Put(s, 0, Wight); Def(w); Turn(s); Put(s, 1, Skull); Hit(s, Skull, Wight); c(w.Loc == Loc.Monster, "not by battle"); Main2(s); Hand(s, 1, Hole); Use(s, Hole); c(w.Loc == Loc.Monster && l.Loc == Loc.Grave, "Dark Hole takes only the Lady");
            var k = Put(s, 0, K); c(s.D.Atk(k) == 1000 && Scripts.NameOf(l) == Wight, $"Skull Servant in the GY ({s.D.Atk(k)})"); c(Scripts.NameOf(Put(s, 0, n)) == n, "not on the field");
        });
        T("P11 The Unhappy Girl", c =>
        {
            const string n = "The Unhappy Girl"; var s = T3(new[] { n }, new[] { Skull, Axe }); var g = Put(s, 0, n); Turn(s); var k = Put(s, 1, Skull); Put(s, 1, Axe); Hit(s, Skull, n); c(g.Loc == Loc.Monster && Lp(s, 0) == 8000 - 2100, "damage, not destroyed"); Turn(s, 2); c(!CanHit(s, Skull) && CanHit(s, Axe), "it can't attack");
            Main2(s); c(!May(s, Act.ChangePos, Skull) && May(s, Act.ChangePos, Axe), "nor change position"); g.Defense = true; c(May(s, Act.ChangePos, Skull), "while she is in Attack Position");
        });

        // ------------------------------------------------------------------ Tribute Summon
        T("P11 Angel O7", c =>
        {
            const string n = "Angel O7", f = "Exiled Force", San = "Sangan";
            var s = T3(new[] { n, Axe, Kuri, Hole }, new[] { f, San, Reaper, "Breaker the Magical Warrior" }); Put(s, 0, Axe); Put(s, 0, Kuri); Trib(s, n, Axe, Kuri); var a = s.Mon(0, n)!; Turn(s); Put(s, 1, f); c(!Can(s, f), "no effect activated"); FlipIt1(s, Reaper); c(a.Loc == Loc.Monster, "no Flip effect");
            var g = Put(s, 1, San); int h = HandN(s, 1); Hit(s, San, n); c(g.Loc == Loc.Grave && HandN(s, 1) == h, "no Sangan");
            var t = T3(new[] { n }, new[] { f }); Put(t, 0, n); Turn(t); Put(t, 1, f); c(Can(t, f), "only if Tribute Summoned");
        });
        T("P11 Behemoth the King of All Animals", c =>
        {
            const string n = "Behemoth the King of All Animals", B1 = "Silver Fang", B2 = "Mammoth Graveyard";
            foreach (int k in new[] { 1, 2 })
            { var s = T3(new[] { n, Axe, Kuri, B1, B1, B1 }, none); Put(s, 0, Axe); Put(s, 0, Kuri); for (int i = 0; i < 3; i++) Gy(s, 0, B1); var b = k == 1 ? Trib(s, n, Axe, B1) : Trib(s, n, Axe, Kuri, B1, B1); int tr = s.D.LastTributes.Count; c(s.D.Atk(b) == (tr == 1 ? 2000 : 2700) && HandN(s, 0) <= tr, $"{tr} Tribute(s): {s.D.Atk(b)}, {HandN(s, 0)} Beasts"); }
            var t = T3(new[] { n, Axe }, none); Put(t, 0, Axe); Hand(t, 0, n); t.D.RefreshPrompt(); t.Do(Act.Set, n); Go(t); var m = t.Mon(0, n)!; Turn(t, 2); t.D.RefreshPrompt(); t.Do(Act.FlipSummon, n); Go(t); c(t.D.Atk(m) == 2000, $"Set with 1 Tribute ({t.D.Atk(m)})");
        });
        T("P11 Caius the Shadow Monarch, Raiza the Storm Monarch", c =>
        {
            const string C = "Caius the Shadow Monarch", R = "Raiza the Storm Monarch";
            foreach (var (t, dmg, set) in new[] { (Skull, 1000, false), (Skull, 1000, true), (Axe, 0, false) })
            { var s = T3(new[] { C, Kuri }, new[] { t }); Put(s, 0, Kuri); Put(s, 1, t, set); Trib(s, C, Kuri, t); c(s.D.P(1).Banished.Count == 1 && Lp(s, 1) == 8000 - dmg, $"banished {t}, face-down {set}: {Lp(s, 1)}"); }
            var r = T3(new[] { R, Kuri }, new[] { Skull }); Put(r, 0, Kuri); Put(r, 1, Skull); Trib(r, R, Kuri, Skull); c(r.D.P(1).Deck[0].Name == Skull, "on top of the Deck");
            var a = T3(new[] { R, Kuri }, none); Put(a, 0, Kuri); Trib(a, R, Kuri); c(a.Mon(0, R) == null && a.D.P(0).Deck[0].Name == R, "alone on the field: itself");
        });
        T("P11 Tongue Twister", c =>
        {
            const string n = "Tongue Twister"; var s = T3(new[] { n, Kuri, Off, Reborn }, none); Put(s, 0, Kuri); var t = Trib(s, n, Kuri); Hand(s, 0, Off); Use(s, Off, n); c(t.Loc == Loc.Banished && HandN(s, 0) == 2, "2 cards, banished");
            var b = T3(new[] { n, Off, Reborn }, none); t = Gy(b, 0, n); Hand(b, 0, Reborn, Off); Use(b, Reborn, n); Use(b, Off, n); c(t.Loc == Loc.Grave && HandN(b, 0) == 0, "not Tribute Summoned");
        });

        // ------------------------------------------------------------------ Graveyard triggers
        T("P11 Banisher of the Radiance", c =>
        {
            const string n = "Banisher of the Radiance"; var s = T3(new[] { n, Pot, Off, Axe }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull); Hand(s, 0, Pot); Use(s, Pot); c(s.D.P(0).Grave.Count == 0 && s.D.P(0).Banished.Count == 1, "Spells too"); Hand(s, 0, Off); Use(s, Off, Skull); c(s.D.P(1).Banished.Count == 1, "and the opponent's cards");
        });
        T("P11 Deepsea Macrotrema", c =>
        {
            const string n = "Deepsea Macrotrema", W = "Oyster Meister"; var s = T3(new[] { n, "7 Colored Fish", Axe, Off }, none); Put(s, 0, n); var w = Put(s, 0, "7 Colored Fish"); var a = Put(s, 0, Axe); Hand(s, 0, Off); Use(s, Off, n); c(s.D.Atk(w) == 2300 && s.D.Atk(a) == 1700, "WATER +500"); Turn(s); c(s.D.Atk(w) == 1800, "this turn");
        });
        T("P11 Doomsday Horror", c =>
        {
            const string n = "Doomsday Horror"; var s = T3(new[] { n, Kuri, Off, Axe }, new[] { Skull }); var h = Put(s, 0, n); void Ban(int p, string k) { var x = Gy(s, p, k); s.D.P(p).Grave.Remove(x); x.Loc = Loc.Banished; s.D.P(p).Banished.Add(x); s.D.Seq++; }
            Ban(0, Kuri); Ban(1, Skull); Ban(0, Axe); c(Stat(s, h, 600, 600), $"300 per DARK monster ({s.D.Atk(h)})"); Hand(s, 0, Off); Use(s, Off, n); c(InGy(s, 0, Kuri) && InGy(s, 1, Skull) && s.D.P(0).Banished.Count == 1, "back to the Graveyards");
        });
        T("P11 Granadora", c =>
        {
            const string n = "Granadora"; var s = T3(new[] { n, Off, Reborn }, none); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(Lp(s, 0) == 9000, "+1000"); Hand(s, 0, Off, Reborn); Use(s, Off, n); c(Lp(s, 0) == 7000, "-2000"); Use(s, Reborn, n); c(Lp(s, 0) == 8000, "Special Summon");
        });
        T("P11 Guardian Tryce", c =>
        {
            const string n = "Guardian Tryce", Sw = "Twin Swords of Flashing Light - Tryce"; var s = T3(new[] { n, Sw, Axe, Kuri, Off, Reborn, Off }, none); Put(s, 0, Axe); var k = Put(s, 0, Kuri); Hand(s, 0, n); c(!May(s, Act.Summon, n), "needs the Swords"); Hand(s, 0, Sw, Reborn); Use(s, Sw, Reborn, Axe); var g = Trib(s, n, Kuri); c(g.Loc == Loc.Monster, "Summoned");
            Hand(s, 0, Off); Use(s, Off, n); c(k.Loc == Loc.Monster && g.Loc == Loc.Grave, "the Tribute comes back"); s.D.P(0).Deck.Add(k); s.D.RefreshPrompt();
        });
        T("P11 Lich Lord, King of the Underworld", c =>
        {
            const string n = "Lich Lord, King of the Underworld"; var s = T3(new[] { n, Axe, Kuri, "Share the Pain" }, new[] { Skull }); Put(s, 0, Axe); Hand(s, 0, n); c(!May(s, Act.Summon, n), "not with EARTH"); Put(s, 0, Kuri); s.D.RefreshPrompt(); s.Do(Act.Summon, n); c(!Offers(s, Axe) || !s.Has(Ask.Pick), "only DARK"); Go(s, Kuri); var l = s.Mon(0, n)!;
            var t = T3(new[] { n }, new[] { "Share the Pain", Kuri }); l = Put(t, 0, n); Turn(t); Put(t, 1, Kuri); Hand(t, 1, "Share the Pain"); Use(t, "Share the Pain", Kuri, n); c(l.Loc == Loc.Hand, "Tributed by a card effect: back to the hand");
        });
        T("P11 Light and Darkness Dragon", c =>
        {
            const string n = "Light and Darkness Dragon"; var s = T3(new[] { n, Kuri, Axe, Pot }, new[] { Pot, Pot, Pot, Pot, Pot, Pot, "Messenger of Peace", Mst }); var d = Put(s, 0, n); c(s.D.IsAttr(d, "DARK") && s.D.IsAttr(d, "LIGHT"), "both Attributes"); Turn(s);
            for (int i = 1; i <= 5; i++) { Hand(s, 1, Pot); Use(s, Pot); c(s.D.Atk(d) == Math.Max(2800 - 500 * i, 2800 - 500 * 4) && HandN(s, 1) == (i <= 4 ? 0 : 2), $"activation {i}: {s.D.Atk(d)}/{s.D.Def(d)}, hand {HandN(s, 1)}"); }
            var m = T3(new[] { n }, new[] { "Messenger of Peace" }); Put(m, 0, n); Turn(m); Hand(m, 1, "Messenger of Peace"); Use(m, "Messenger of Peace"); c(InGy(m, 1, "Messenger of Peace"), "a negated Continuous Spell goes to the GY");
            var o = T3(new[] { n, Mst }, new[] { Pot, Jar }); d = Put(o, 0, n); SetTrap(o, 1, Jar); Turn(o); Hand(o, 1, Pot); o.D.RefreshPrompt(); o.Do(Act.Activate, Pot); With(o, Jar); c(o.D.Atk(d) == 2300 && HandN(o, 1) == 1, $"once per Chain ({o.D.Atk(d)}, {HandN(o, 1)})"); Hand(o, 1, none); 
            var g = T3(new[] { n, Kuri, Axe, Wall }, new[] { "Blue-Eyes White Dragon" }); d = Put(g, 0, n); var w = Put(g, 0, Wall); Gy(g, 0, Axe); Turn(g); Put(g, 1, "Blue-Eyes White Dragon"); Hit(g, "Blue-Eyes White Dragon", n, Axe); c(g.Mon(0, Axe) != null && w.Loc == Loc.Grave, "destroyed: your cards go, the monster comes");
        });
        T("P11 Manticore of Darkness", c =>
        {
            const string n = "Manticore of Darkness", B1 = "Silver Fang";
            var s = T3(new[] { n, B1, Off, Axe }, none); var m = Put(s, 0, n); Hand(s, 0, Off, B1); Use(s, Off, n); c(m.Loc == Loc.Grave, "in the GY"); s.EndTurn(); Go(s, B1); c(m.Loc == Loc.Monster && InGy(s, 0, B1), "revived in the End Phase");
            var f = T3(new[] { n, B1, Off, Axe, Axe, Axe, Kuri }, none); m = Put(f, 0, n); Hand(f, 0, Off); Use(f, Off, n); Put(f, 0, B1, set: true); foreach (var k in new[] { Axe, Axe, Axe, Kuri }) Put(f, 0, k); f.EndTurn(); Go(f, B1); c(m.Loc == Loc.Monster, "a full field: the Beast makes room");
            var v = T3(new[] { n, B1, Off }, new[] { "Vanity's Ruler" }); m = Put(v, 0, n); Put(v, 1, "Vanity's Ruler"); Hand(v, 0, Off, B1); Use(v, Off, n); v.EndTurn(); Go(v, B1); c(m.Loc == Loc.Grave && HandN(v, 0) == 1, "no Special Summon: nothing sent");
        });
        T("P11 Sacred Phoenix of Nephthys", c =>
        {
            const string n = "Sacred Phoenix of Nephthys"; var s = T3(new[] { n, Off, "Messenger of Peace" }, new[] { Jar, Skull }); var p = Put(s, 0, n); Hand(s, 0, Off); Use(s, Off, n); SetTrap(s, 1, Jar); Turn(s); c(p.Loc == Loc.Grave, "not in theirs"); s.EndTurn(); Go(s); c(p.Loc == Loc.Monster && s.D.P(1).SpellsOnField.Count() == 0, "your next Standby Phase, all Spells / Traps destroyed");
            var b = T3(new[] { n }, new[] { "Blue-Eyes White Dragon" }); p = Put(b, 0, n); Put(b, 1, "Blue-Eyes White Dragon"); Turn(b); Hit(b, "Blue-Eyes White Dragon", n); Main2(b); Turn(b); c(p.Loc == Loc.Grave, "not by battle");
            var v = T3(new[] { n, Off }, new[] { "Vanity's Ruler" }); p = Put(v, 0, n); var r = Put(v, 1, "Vanity's Ruler"); Hand(v, 0, Off); Use(v, Off, n); Turn(v, 2); c(p.Loc == Loc.Grave, "locked"); v.D.P(1).Monsters[r.Zone] = null; r.Loc = Loc.Banished; Turn(v, 2); c(p.Loc == Loc.Grave, "only the next Standby Phase");
        });
        T("P11 The Thing in the Crater", c =>
        {
            const string n = "The Thing in the Crater", P = "Darkfire Soldier #1"; var s = T3(new[] { n, P, Off, Axe }, none); Put(s, 0, n); Hand(s, 0, Off, P, Axe); s.D.RefreshPrompt(); Use(s, Off, n, P); c(s.Mon(0, P) != null && s.Mon(0, Axe) == null, "a Pyro from the hand");
        });
    }
    static Card FlipIt1(Sc s, string name) { var c = Put(s, s.D.TurnPlayer, name, set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, name); Go(s); return c; }
}
