using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 13.
    static void Rev13(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Aqua = "Aqua Spirit", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Hole = "Dark Hole", Reborn = "Monster Reborn";
        string[] none = Array.Empty<string>();
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        void FlipIt(Sc s, string n) { Put(s, 0, n, set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, n); Go(s); }

        // ---- a monster that must be Summoned its own way, met by effects that Summon from the Deck / hand without looking
        T("R13 Cyber Jar turns over Aqua Spirit", c =>
        {
            var s = T3(new[] { "Cyber Jar", Aqua }, none); OnTop(s, 0, Aqua); var a = s.D.P(0).Deck[0]; c(a.Name == Aqua, "BOARD"); FlipIt(s, "Cyber Jar");
            c(a.Loc == Loc.Hand, $"can't be Summoned: added to the hand ({a.Loc})");
        });
        T("R13 Morphing Jar #2 turns over Aqua Spirit", c =>
        {
            var s = T3(Enumerable.Repeat(Aqua, 39).Append("Morphing Jar #2").ToArray(), none); int gy = s.D.P(0).Grave.Count, dk = s.D.P(0).Deck.Count; FlipIt(s, "Morphing Jar #2");
            c(Mons(s, 0, Aqua) == 0, "not Summoned"); c(s.D.P(0).Grave.Count > gy, $"the excavated one goes to the GY ({s.D.P(0).Grave.Count})");
        });
        T("R13 Monster Gate passes over Aqua Spirit", c =>
        {
            var s = T3(new[] { "Monster Gate", Aqua, Axe, Kuri }, none); Put(s, 0, Kuri); Hand(s, 0, "Monster Gate"); OnTop(s, 0, Aqua, Axe); c(s.D.P(0).Deck[0].Name == Aqua && s.D.P(0).Deck[1].Name == Axe, "BOARD"); Use(s, "Monster Gate");
            c(s.Mon(0, Axe) != null && InGy(s, 0, Aqua), $"Axe Raider comes, Aqua Spirit to the GY (field {string.Join(",", s.D.P(0).MonstersOnField.Select(m => m.Name))}; Aqua in GY {InGy(s, 0, Aqua)})");
        });
        T("R13 UFO Turtle does not offer Inferno", c =>
        {
            var s = T3(new[] { "UFO Turtle", "Inferno", "UFO Turtle" }, new[] { "Blue-Eyes White Dragon" }); Put(s, 0, "UFO Turtle"); Put(s, 1, "Blue-Eyes White Dragon"); ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!;
            s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == "UFO Turtle") })); bool seen = false, reached = false;
            for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Battle or Ask.Main) } q; g++) { if (q.Kind == Ask.Pick && q.Options.Any(o => o.Card?.Name == "UFO Turtle" && o.Card.Loc == Loc.Deck)) { reached = true; seen |= q.Options.Any(o => o.Card?.Name == "Inferno"); } Go1(s); }
            c(reached, "BOARD asked"); c(!seen, "Inferno can't be Summoned that way: not offered");
        });
        T("R13 The Flute of Summoning Dragon does not offer Dark Armed Dragon", c =>
        {
            var s = T3(new[] { "The Flute of Summoning Dragon", "Lord of D.", "Dark Armed Dragon", "Luster Dragon" }, none); Put(s, 0, "Lord of D."); Hand(s, 0, "The Flute of Summoning Dragon", "Dark Armed Dragon", "Luster Dragon"); s.D.RefreshPrompt(); s.Do(Act.Activate, "The Flute of Summoning Dragon"); bool dad = false, ld = false;
            for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } q; g++) { if (q.Kind == Ask.Pick) { dad |= q.Options.Any(o => o.Card?.Name == "Dark Armed Dragon"); ld |= q.Options.Any(o => o.Card?.Name == "Luster Dragon"); } Go1(s); }
            c(ld, "BOARD asked"); c(!dad, "Dark Armed Dragon offered");
        });
        T("R13 legal bringers still bring", c =>
        {
            var h = T3(new[] { "Elegant Egotist", "Harpie Lady", "Harpie Lady Sisters" }, none); Put(h, 0, "Harpie Lady"); Hand(h, 0, "Elegant Egotist"); Use(h, "Elegant Egotist", "Harpie Lady Sisters"); c(h.Mon(0, "Harpie Lady Sisters") != null, "Elegant Egotist");
            var t = T3(new[] { "Transcendent Wings", "Winged Kuriboh", "Winged Kuriboh LV10", Kuri, Kuri }, none); Put(t, 0, "Winged Kuriboh"); Hand(t, 0, "Transcendent Wings", Kuri, Kuri); Use(t, "Transcendent Wings", "Winged Kuriboh LV10"); c(t.Mon(0, "Winged Kuriboh LV10") != null, "Transcendent Wings");
            foreach (var (lo, hi) in new[] { ("Armed Dragon LV5", "Armed Dragon LV7"), ("Horus the Black Flame Dragon LV6", "Horus the Black Flame Dragon LV8"), ("Silent Magician LV4", "Silent Magician LV8"), ("Silent Swordsman LV5", "Silent Swordsman LV7") })
            { var l = T3(new[] { "Level Up!", lo, hi }, none); Put(l, 0, lo); Hand(l, 0, "Level Up!"); Use(l, "Level Up!", hi); c(l.Mon(0, hi) != null, $"Level Up! {hi}"); }
        });

        // offered and paid although the only monster it could bring can't be Summoned that way
        T("R13 Tribute Doll: nothing it can Summon", c =>
        {
            const string DAD = "Dark Armed Dragon"; var t = T3(new[] { "Tribute Doll", Kuri, DAD }, none); Put(t, 0, Kuri); Hand(t, 0, "Tribute Doll", DAD); c(!Can(t, "Tribute Doll"), "Tribute Doll: Tributes for nothing");
        });
        T("R13 Chosen One: Aqua Spirit", c =>
        {
            var s = T3(new[] { "Chosen One", Aqua, Mst, Jar }, none); int bad = 0; for (ulong seed = 1; seed < 9; seed++) { s = T3(new[] { "Chosen One", Aqua, Mst, Jar }, none, seed); Hand(s, 0, "Chosen One", Aqua, Mst, Jar); if (!Can(s, "Chosen One")) continue; Use(s, "Chosen One", Aqua, Mst, Jar); if (HandN(s, 0) > 0 && !s.D.P(0).Hand.All(h => h.Data.IsMonster && s.Mon(0, Aqua) == null) || HandN(s, 0) == 1) bad++; }
            c(bad == 0, $"the chosen monster stays in the hand instead of going to the GY ({bad} of 8 seeds)");
        });

        // ---- Tributes
        T("R13 Diabolos: rule Tributes", c =>
        {
            const string D = "Diabolos, King of the Abyss"; var s = T3(new[] { "Lava Golem" }, new[] { D, Kuri }); Put(s, 1, D); Put(s, 1, Kuri); Hand(s, 0, "Lava Golem"); s.D.RefreshPrompt();
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == "Lava Golem"), "UNSURE: Lava Golem's own Summoning procedure is not a card effect");
            var x = T3(new[] { D, "Dark Magician" }, new[] { "Skill Drain" }); var d = Put(x, 0, D); SetTrap(x, 1, "Skill Drain", true); c(x.D.Tributable(0).Contains(d), "Skill Drain: may be Tributed for anything"); d.FaceUp = false; c(x.D.Tributable(0).Contains(d), "face-down too");
        });
        T("R13 Diabolos stolen, Soul Exchange, Sphere Mode", c =>
        {
            const string D = "Diabolos, King of the Abyss"; var s = T3(new[] { "Soul Exchange", Skull }, new[] { D }); Put(s, 1, D); Hand(s, 0, "Soul Exchange", Skull); Use(s, "Soul Exchange", D); c(RMay(s, Act.Summon, Skull), "Soul Exchange: Tribute Summon with Diabolos"); s.D.RefreshPrompt(); s.Do(Act.Summon, Skull); Go(s, D); c(s.Mon(0, Skull) != null && InGy(s, 1, D), "done");
            const string R = "The Winged Dragon of Ra - Sphere Mode"; var r = T3(new[] { R }, new[] { D, "The Immortal Bushi", Kuri }); Put(r, 1, D); Put(r, 1, Kuri); var b = Put(r, 1, "The Immortal Bushi"); Hand(r, 0, R); c(!RMay(r, Act.Summon, R), "Bushi not for a non-Warrior"); b.FaceUp = false; c(RMay(r, Act.Summon, R), "face-down Bushi, Diabolos: yes");
        });
        T("R13 The Immortal Bushi: Set, double Tribute, Ritual", c =>
        {
            const string B = "The Immortal Bushi"; var s = T3(new[] { B, Skull, "Gilford the Lightning", Kuri, Kuri }, none); Put(s, 0, B); Put(s, 0, Kuri); Put(s, 0, Kuri); Hand(s, 0, "Gilford the Lightning"); c(RMay(s, Act.Summon, "Gilford the Lightning"), "Gilford"); Hand(s, 0, Skull);
            var l = Rec(s, Act.Summon, Skull, B); c(s.Mon(0, B) != null && s.Mon(0, Skull) != null, "Bushi not taken for Skull");
        });
        T("R13 procedures: costs", c =>
        {
            // The Tricky discards a Dark World monster: a cost
            const string G = "Goldd, Wu-Lord of Dark World"; var s = T3(new[] { "The Tricky", G }, none); Hand(s, 0, "The Tricky", G); s.D.RefreshPrompt(); s.Do(Act.Special, "The Tricky"); Go(s, G); c(s.Mon(0, "The Tricky") != null && s.Mon(0, G) == null && InGy(s, 0, G), "Goldd for The Tricky stays");
            // after a Proc, costs are over: a later effect discard still counts
            var t = T3(new[] { "The Tricky", G, G, "Graceful Charity", Kuri }, none); Hand(t, 0, "The Tricky", Kuri); t.D.RefreshPrompt(); t.Do(Act.Special, "The Tricky"); Go(t, Kuri); Hand(t, 0, "Graceful Charity", G); Use(t, "Graceful Charity", G); c(t.Mon(0, G) != null, "then Graceful Charity: Goldd comes");
            // Lava Golem Tributes an unaffected monster
            var u = T3(new[] { "Lava Golem" }, new[] { "Dandylion", Skull }); Put(u, 1, "Dandylion"); Put(u, 1, Skull); Hand(u, 0, "Lava Golem"); u.D.RefreshPrompt(); u.Do(Act.Special, "Lava Golem"); Go(u); c(u.Mon(1, "Lava Golem") != null && Mons(u, 1, "Fluff Token") == 2, $"Lava Golem on their side, Dandylion's tokens");
        });

        // ---- the cards
        T("R13 Theinen: Vanity's Fiend, late offer", c =>
        {
            const string n = "Theinen the Great Sphinx", A = "Andro Sphinx", Te = "Sphinx Teleia"; var s = T3(new[] { n, A, Te, Hole }, new[] { "Vanity's Fiend", "Jowgen the Spiritualist" }); Put(s, 0, A); Put(s, 0, Te); Hand(s, 0, n, Hole);
            s.D.Linger(99, (q, x, p) => q == Q.SpecialSummon); int lp = Lp(s, 0); Use(s, Hole); c(s.Mon(0, n) == null && lp == Lp(s, 0), $"no Special Summon possible: no LP paid ({lp - Lp(s, 0)})");
            var o = T3(new[] { n, A, Te, Hole, Kuri }, none); Put(o, 0, A); Put(o, 0, Te); Hand(o, 0, Hole); var th = o.D.P(0).Deck.First(x => x.Name == n); o.D.P(0).Deck.Remove(th); th.Loc = Loc.Grave; o.D.P(0).Grave.Add(th); Use(o, Hole); c(o.Mon(0, n) == null, "BOARD in the GY");
            o.D.P(0).Grave.Remove(th); th.Loc = Loc.Hand; o.D.P(0).Hand.Add(th); RTurn(o, 2); c(o.Mon(0, n) == null, "drawn turns later: too late to Summon it");
        });
        T("R13 Theinen: destroyed separately by the same card's effects", c =>
        {
            const string n = "Theinen the Great Sphinx", A = "Andro Sphinx", Te = "Sphinx Teleia"; var s = T3(new[] { n, A, Te }, new[] { "Offerings to the Doomed", "Offerings to the Doomed" }); Put(s, 0, A); Put(s, 0, Te); Hand(s, 0, n); RTurn(s); Hand(s, 1, "Offerings to the Doomed", "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", A); Use(s, "Offerings to the Doomed", Te); c(InGy(s, 0, A) && InGy(s, 0, Te) && s.Mon(0, n) == null, "two effects: no");
        });
        T("R13 D.D. Scout Plane, D.D. Survivor: own turn, both, full field, once", c =>
        {
            const string P = "D.D. Scout Plane", V = "D.D. Survivor"; var s = T3(new[] { P, V, Hole, "Dimensional Fissure" }, new[] { P }); Put(s, 0, P); Put(s, 0, V); Put(s, 1, P); SetTrap(s, 0, "Dimensional Fissure", true); Hand(s, 0, Hole); Use(s, Hole); c(s.D.P(0).Banished.Count == 2 && s.D.P(1).Banished.Count == 1, "BOARD"); s.EndTurn(); Go(s);
            c(Mons(s, 0, P) == 1 && Mons(s, 0, V) == 1 && Mons(s, 1, P) == 1, "all three back"); RTurn(s, 2); c(Mons(s, 0, P) == 1, "stay");
            var f = T3(new[] { V, Hole, "Dimensional Fissure", Kuri, Kuri, Kuri, Kuri, Kuri }, none); Put(f, 0, V); SetTrap(f, 0, "Dimensional Fissure", true); Hand(f, 0, Hole); Use(f, Hole); for (int i = 0; i < 5; i++) Put(f, 0, Kuri); f.EndTurn(); Go(f); c(f.Mon(0, V) == null, "full field"); f.D.P(0).Monsters[0]!.Loc = Loc.Banished; f.D.P(0).Monsters[0] = null; RTurn(f, 2); c(f.Mon(0, V) == null, "not a turn later");
            var g = T3(new[] { P }, none); var b = Gy(g, 0, P); g.D.P(0).Grave.Remove(b); b.Loc = Loc.Banished; b.FaceUp = false; b.Vars["banishturn"] = g.D.Turn; g.D.P(0).Banished.Add(b); g.EndTurn(); Go(g); c(g.Mon(0, P) == null, "banished face-down: can't activate");
        });
        T("R13 Barrier Statue and a Trap Monster of its Attribute", c =>
        {
            const string Ap = "Embodiment of Apophis"; var s = T3(new[] { "Barrier Statue of the Drought", Ap, "Metal Reflect Slime" }, none); Put(s, 0, "Barrier Statue of the Drought"); SetTrap(s, 0, Ap); SetTrap(s, 0, "Metal Reflect Slime"); c(!Can(s, "Metal Reflect Slime"), "WATER no"); c(Can(s, Ap), "EARTH offered"); if (Can(s, Ap)) { Use(s, Ap); c(s.Mon(0, Ap) != null, "Embodiment of Apophis is EARTH"); }
        });
        T("R13 Witch Doctor of Sparta: together", c =>
        {
            const string W = "Witch Doctor of Sparta", G = "Giant Germ"; var s = T3(new[] { W, G, G, G }, new[] { "Blue-Eyes White Dragon" }); Put(s, 0, W); Put(s, 0, G); Put(s, 1, "Blue-Eyes White Dragon"); int lp = Lp(s, 1); Hit(s, G, "Blue-Eyes White Dragon"); c(Mons(s, 0, G) == 2, "BOARD 2 came"); c(lp - Lp(s, 1) == 1000, $"500 by Germ + 500 for the two together ({lp - Lp(s, 1)})");
        });
        T("R13 Dark Creator: the CPU", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                const string n = "The Dark Creator"; var s = T3(new[] { Kuri }, new[] { n, Kuri, Skull, "Dark Magician" }); RTurn(s); Put(s, 1, n); Gy(s, 1, Kuri); Gy(s, 1, Skull); s.D.RefreshPrompt(); s.Do(Act.Activate, n); var ai = new Ai(1, 1, b); for (int g = 0; g < 30 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(s.Mon(1, Skull) != null, $"{b}: banishes Kuriboh, brings Skull ({string.Join(",", s.D.P(1).MonstersOnField.Select(m => m.Name))})");
            }
        });
        T("R13 Stratos: only my own Spell on the field, the CPU", c =>
        {
            const string n = "Elemental HERO Stratos", Sp = "Elemental HERO Sparkman"; foreach (var b in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            {
                var s = T3(new[] { Kuri }, new[] { n, Sp, Sp, "Mirror Force" }); RTurn(s); Put(s, 1, Sp); SetTrap(s, 1, "Mirror Force"); Hand(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); var ai = b == Brain.Seer ? Ai.ForLevel(1, 1, 3) : new Ai(1, 1, b); for (int g = 0; g < 30 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s);
                c(!InGy(s, 1, "Mirror Force"), $"{b}: destroyed its own Mirror Force");
            }
        });
        T("R13 Voltanis: the CPU", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus }) foreach (bool fairy in new[] { false, true })
            {
                const string n = "Voltanis the Adjudicator", Jam = "Magic Jammer", BE = "Blue-Eyes White Dragon"; string mine = fairy ? "Shining Angel" : BE;
                var s = T3(new[] { "Pot of Greed", Skull, Axe }, new[] { n, Jam, mine, mine, mine, Kuri }); for (int i = 0; i < 3; i++) Put(s, 1, mine); SetTrap(s, 1, Jam); if (fairy) { Put(s, 0, Skull); Put(s, 0, Axe); } Hand(s, 1, n, Kuri); Hand(s, 0, "Pot of Greed"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); c(CanRespond(s, Jam), "BOARD"); s.Respond(Jam); var ai = new Ai(1, 1, b);
                bool asked = false; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { asked |= p.Kind == Ask.YesNo && p.Text.StartsWith("Tribute all"); if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
                c(asked, "BOARD asked"); if (fairy) c(s.Mon(1, n) != null && !s.D.P(0).FieldCards.Any(), $"{b}: 3 Shining Angels for Voltanis and 2 destroyed"); else c(Mons(s, 1, BE) == 3, $"{b}: Tributed 3 Blue-Eyes with nothing to destroy");
            }
        });
        T("R13 Voltanis: rules", c =>
        {
            const string n = "Voltanis the Adjudicator", Jam = "Magic Jammer", F = "Shining Angel";
            // Counter Trap whose activation is negated; opponent's Counter Trap; no monsters; Mask of Restrict
            bool Ask1(Action<Sc> board, bool theirs = false, string? then = null)
            {
                var s = T3(new[] { n, Jam, F, Kuri, "Mask of Restrict", "The Immortal Bushi", "Barrier Statue of the Abyss" }, new[] { "Pot of Greed", Kuri, "Seven Tools of the Bandit" }); RTurn(s); Hand(s, 0, n, Kuri); Hand(s, 1, "Pot of Greed", Kuri); SetTrap(s, 0, Jam); if (then != null) SetTrap(s, 1, then); board(s); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); for (int g = 0; g < 20 && !CanRespond(s, Jam); g++) Go1(s); s.Respond(Jam); bool asked = false;
                for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.YesNo && p.Text.StartsWith("Tribute all")) asked = true; int i = p.Options.FindIndex(o => o.Card?.Name == (then != null && p.Kind == Ask.Respond ? then : Kuri)); if (i >= 0 && p.Kind is Ask.Pick or Ask.Respond) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s); } return asked;
            }
            c(Ask1(s => Put(s, 0, F)), "plain"); c(!Ask1(s => { }), "no monsters"); c(!Ask1(s => { Put(s, 0, F); SetTrap(s, 0, "Mask of Restrict", true); }), "Mask of Restrict"); c(!Ask1(s => { Put(s, 0, F); Put(s, 0, "The Immortal Bushi"); }), "a monster that can't be Tributed"); c(!Ask1(s => Put(s, 0, F), then: "Seven Tools of the Bandit"), "my Counter Trap negated");
        });
        T("R13 Voltanis: Counter Trap in the middle of a chain", c =>
        {
            // Opponent: Dark Hole; I chain Jar of Greed; opponent chains Dark Bribe-like (Seven Tools on Jar); I Seven Tools theirs: after the chain Dark Hole has resolved.
            const string n = "Voltanis the Adjudicator", St = "Seven Tools of the Bandit", F = "Shining Angel"; var s = T3(new[] { n, Jar, St, F }, new[] { Hole, St }); Put(s, 0, F); SetTrap(s, 0, Jar); SetTrap(s, 0, St); SetTrap(s, 1, St); RTurn(s); Hand(s, 0, n); Hand(s, 1, Hole); s.D.RefreshPrompt(); s.Do(Act.Activate, Hole); var acts = new List<string>(); bool asked = false;
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) { asked |= p.Text.StartsWith("Tribute all"); string want = acts.Count == 0 ? Jar : St; int i = p.Kind == Ask.Respond && acts.Count < 3 && p.Player == (acts.Count == 1 ? 1 : 0) ? p.Options.FindIndex(o => o.Card?.Name == want) : -1; if (i >= 0) { acts.Add(want); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s); }
            c(acts.Count == 3, $"BOARD chain ({string.Join(",", acts)})"); c(!(asked && s.Mon(0, n) == null), $"Voltanis comes only after the whole chain: Dark Hole (Chain Link 1) must not hit it (GY {InGy(s, 0, n)}, Angel in GY {InGy(s, 0, F)}, field {s.D.P(0).MonstersOnField.Count()})");
        });
        T("R13 Voltanis: Tributed Dandylion", c =>
        {
            const string n = "Voltanis the Adjudicator", Jam = "Magic Jammer"; var s = T3(new[] { n, Jam, "Dandylion", Kuri, Axe }, new[] { "Pot of Greed" }); RTurn(s); Put(s, 0, "Dandylion"); Put(s, 0, Axe); SetTrap(s, 0, Jam); Hand(s, 0, n, Kuri); Hand(s, 1, "Pot of Greed"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); for (int g = 0; g < 20 && !CanRespond(s, Jam); g++) Go1(s); s.Respond(Jam); Go(s, Kuri); c(s.Mon(0, n) != null && Mons(s, 0, "Fluff Token") == 2, "Voltanis and 2 tokens");
        });
        T("R13 White-Horned Dragon, Goldd, Kuraz: the CPU takes theirs", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                void Play(Sc s, Action go) { s.D.RefreshPrompt(); go(); var ai = new Ai(1, 1, b); for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); }
                var w = T3(new[] { "Pot of Greed", Mst, "Change of Heart" }, new[] { "White-Horned Dragon", Kuri }); RTurn(w); foreach (var x in new[] { "Pot of Greed", Mst, "Change of Heart" }) Gy(w, 0, x); Put(w, 1, Kuri); Hand(w, 1, "White-Horned Dragon"); Play(w, () => w.Do(Act.Summon, "White-Horned Dragon")); c(w.D.P(0).Banished.Count == 3, $"{b}: White-Horned {w.D.P(0).Banished.Count}/3");
                var g2 = T3(new[] { "Delinquent Duo", Skull, Jar }, new[] { "Goldd, Wu-Lord of Dark World" }); Put(g2, 0, Skull); SetTrap(g2, 0, Jar); Hand(g2, 0, "Delinquent Duo"); Hand(g2, 1, "Goldd, Wu-Lord of Dark World"); Play(g2, () => g2.Do(Act.Activate, "Delinquent Duo")); c(g2.Mon(1, "Goldd, Wu-Lord of Dark World") != null && !g2.D.P(0).FieldCards.Any(), $"{b}: Goldd took 2");
            }
        });
        T("R13 Felgrand Dragon: Skill Drain, equipped as a Union-like card, no other monster", c =>
        {
            const string n = "Felgrand Dragon"; var s = T3(new[] { n, Reborn, Hole }, none); Put(s, 0, n); Hand(s, 0, Hole, Reborn); Use(s, Hole); Use(s, Reborn, n); c(s.Mon(0, n) is { } f && s.D.Atk(f) == 2800, "alone in the GY"); 
            var bn = T3(new[] { n, Hole, "Dimension Fusion", "Dimensional Fissure" }, none); Put(bn, 0, n); SetTrap(bn, 0, "Dimensional Fissure", true); Hand(bn, 0, Hole, "Dimension Fusion"); Use(bn, Hole); c(bn.D.P(0).Banished.Count == 1, "BOARD"); if (Can(bn, "Dimension Fusion")) Use(bn, "Dimension Fusion"); c(bn.Mon(0, n) == null, "not from the banished pile");
        });
        T("R13 Peten, Mezuki, Goldd, Fear under a Summon lock", c =>
        {
            const string P = "Peten the Dark Clown", Fear = "Fear from the Dark"; var s = T3(new[] { P, P, Hole }, none); Put(s, 0, P); s.D.Linger(99, (q, x, p) => q == Q.SpecialSummon); Hand(s, 0, Hole); Use(s, Hole); c(InGy(s, 0, P), "Peten not banished for nothing");
            var f = T3(new[] { Fear, Kuri }, new[] { "Card Destruction", Kuri }); RTurn(f); Hand(f, 0, Fear, Kuri); Hand(f, 1, "Card Destruction", Kuri); Use(f, "Card Destruction"); c(f.Mon(0, Fear) != null && HandN(f, 0) == 2 && InGy(f, 0, Kuri), $"Card Destruction: Fear from the Dark comes, both draw ({HandN(f, 0)})");
            var m = T3(new[] { Fear }, new[] { "Delinquent Duo", "Macro Cosmos" }); RTurn(m); Hand(m, 0, Fear); SetTrap(m, 1, "Macro Cosmos", true); Hand(m, 1, "Delinquent Duo"); Use(m, "Delinquent Duo"); c(m.Mon(0, Fear) == null && m.D.P(0).Banished.Count == 1, "Macro Cosmos: banished, stays");
        });
        T("R13 Dark Armed Dragon, Industrial Strength: destroy own only choice / chain", c =>
        {
            const string n = "Batteryman Industrial Strength", A = "Batteryman AA"; var s = T3(new[] { n, A, Jar }, new[] { Skull }); Put(s, 0, n); Gy(s, 0, A); c(!Can(s, n), "no Spell/Trap on the field"); SetTrap(s, 0, Jar); c(Can(s, n), "my own counts"); Use(s, n, n, Jar); c(InGy(s, 0, n) && InGy(s, 0, Jar), "may destroy itself");
        });
        T("R13 Dragonic Knight: my monster effect's target, chained, two targets", c =>
        {
            const string n = "Dragonic Knight"; var s = T3(new[] { n, Skull, Kuri }, new[] { "Exiled Force" }); Put(s, 0, Skull); Hand(s, 0, n); RTurn(s); Put(s, 1, "Exiled Force"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Exiled Force"); bool w = With(s, n); c(w && s.Mon(0, n) != null, "comes"); c(s.D.P(0).MonstersOnField.Count() == 1, "alone");
            var b = T3(new[] { n, Skull }, new[] { "Penguin Soldier" }); Put(b, 0, Skull); Hand(b, 0, n); RTurn(b); Put(b, 1, "Penguin Soldier", set: true); b.D.RefreshPrompt(); b.Do(Act.FlipSummon, "Penguin Soldier"); c(!With(b, n), "returns to the hand: not for it");
        });
        T("R13 King Tiger Wanghu, Athena with a face-down Summon", c =>
        {
            const string K = "King Tiger Wanghu"; var s = T3(new[] { K, "Giant Rat" }, new[] { "Nimble Momonga" }); Put(s, 0, K); Hand(s, 0, "Giant Rat"); s.D.RefreshPrompt(); s.Do(Act.Set, "Giant Rat"); Go(s); c(s.Mon(0, "Giant Rat") != null, "a Set monster stays");
            var t = T3(new[] { "Scapegoat", K }, none); Put(t, 0, K); SetTrap(t, 0, "Scapegoat"); Use(t, "Scapegoat"); c(Mons(t, 0, "Sheep Token") == 0, "4 Sheep Tokens destroyed");
            var a = T3(new[] { "Athena", "Shining Angel" }, new[] { "Skill Drain" }); Put(a, 0, "Athena"); SetTrap(a, 1, "Skill Drain", true); int lp = Lp(a, 1); Hand(a, 0, "Shining Angel"); a.D.RefreshPrompt(); a.Do(Act.Summon, "Shining Angel"); Go(a); c(lp == Lp(a, 1), "Skill Drain: no damage");
        });
        T("R13 Lich Lord and Diabolos: a face-down monster's Attribute", c =>
        {
            foreach (var n in new[] { "Lich Lord, King of the Underworld", "Diabolos, King of the Abyss" }) { var s = T3(new[] { n, Kuri, Kuri, "Mystical Elf" }, none); Put(s, 0, Kuri, set: true); Hand(s, 0, n); int need = s.D.TributesFor(s.D.P(0).Hand[0]); if (need > 1) Put(s, 0, Kuri, set: true); c(RMay(s, Act.Summon, n), $"{n}: face-down DARK"); c(RMay(s, Act.Set, n), $"{n}: Set"); }
        });
    }
}
