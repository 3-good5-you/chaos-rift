using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 17.
    static void Rev17(Action<string, Action<Action<bool, string>>> T)
    {
        const string Axe = "Axe Raider", Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Hole = "Dark Hole", Reborn = "Monster Reborn", BE = "Blue-Eyes White Dragon",
            Ookazi = "Ookazi", Remedy = "Dian Keto the Cure Master", Simochi = "Bad Reaction to Simochi", Prime = "Prime Material Dragon", Nurse = "Darklord Nurse Reficule", Valley = "Necrovalley", Chief = "Gravekeeper's Chief", Drain = "Skill Drain",
            Pat = "Patrician of Darkness", Moon = "Book of Moon", CoH = "Change of Heart", Rain = "Rainbow Life", Wall = "Giant Soldier of Stone";
        string[] none = Array.Empty<string>();
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        Card Up1(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        bool May(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        // the prompts of `player`'s picks for `source`, answered with the wanted names; every other window passed
        List<string> Asked(Sc s, Action go, int player, params string[] want)
        {
            var l = new List<string>(); var w = want.ToList(); go();
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
            {
                if (p.Kind != Ask.Pick) { Go1(s); continue; }
                if (p.Player == player) l.Add(string.Join(",", p.Options.Select(o => o.Card?.Name)));
                int i = p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)); if (i >= 0) w.Remove(p.Options[i].Card!.Name);
                s.D.Submit(new Command(p.Player, i >= 0 ? new[] { i } : Enumerable.Range(0, p.Min).ToArray()));
            }
            return l;
        }
        void Strike(Sc s, string a, string t) { ToBattle(s); s.D.RefreshPrompt(); s.Do(Act.Attack, a, t); }

        // ------------------------------------------------------------------ damage <-> gain
        T("R17 Prime with Simochi / Nurse: each effect once", c =>
        {
            foreach (var (n, up) in new[] { (Simochi, true), (Nurse, false) })
            {
                Sc B1(string spell) { var s = T3(new[] { Prime, Remedy, Kuri }, new[] { n, Ookazi, Kuri }); Put(s, 0, Prime); if (up) Up1(s, 1, n); else Put(s, 1, n); if (spell == Ookazi) { RTurn(s); Hand(s, 1, Ookazi); } else Hand(s, 0, Remedy); Use(s, spell); return s; }
                c(Lp(B1(Ookazi), 0) == 7200, $"{n}: burn on me: gain, then damage"); c(Lp(B1(Remedy), 0) == 9000, $"{n}: my heal: damage, then gain");
                var o = T3(new[] { Prime, Ookazi }, new[] { n, Remedy }); Put(o, 0, Prime); if (up) Up1(o, 1, n); else Put(o, 1, n); Hand(o, 0, Ookazi); Use(o, Ookazi); c(Lp(o, 1) == 8800, $"{n}: its own side only gains from Prime");
            }
        });
        T("R17 Prime: both players' damage, lethal, events, repeated", c =>
        {
            var s = T3(new[] { Prime, "Tremendous Fire", Ookazi }, none); Put(s, 0, Prime); Hand(s, 0, "Tremendous Fire"); Use(s, "Tremendous Fire"); c(Lp(s, 1) == 9000 && Lp(s, 0) == 8500, $"Tremendous Fire ({Lp(s, 0)}/{Lp(s, 1)})");
            Hand(s, 0, Ookazi); Use(s, Ookazi); c(Lp(s, 1) == 9800, "the next one too");
            var l = T3(new[] { Prime, Ookazi }, none); Put(l, 0, Prime); l.D.P(1).Lp = 500; Hand(l, 0, Ookazi); Use(l, Ookazi); c(!l.D.Over && Lp(l, 1) == 1300, "no lethal burn");
            var f = T3(new[] { Prime, "Fire Princess" }, new[] { Ookazi }); Put(f, 0, Prime); Put(f, 0, "Fire Princess"); RTurn(f); Hand(f, 1, Ookazi); Use(f, Ookazi); c(Lp(f, 0) == 8800 && Lp(f, 1) == 8500, $"Fire Princess answers the gain, her damage is a gain as well ({Lp(f, 0)}/{Lp(f, 1)})");
        });
        T("R17 Prime with Des Wombat, Spell of Pain, Monolith, Rainbow Life", c =>
        {
            var w = T3(new[] { Prime, "Des Wombat" }, new[] { Ookazi }); Put(w, 0, Prime); Put(w, 0, "Des Wombat"); RTurn(w); Hand(w, 1, Ookazi); Use(w, Ookazi); c(Lp(w, 0) is 8000 or 8800, "Des Wombat: never damage");
            foreach (var (n, me, op) in new[] { ("Spell of Pain", 8000, 8800), ("Energy-Absorbing Monolith", 8800, 8000) })
            { var s = T3(new[] { Prime, n }, new[] { Ookazi }); Put(s, 0, Prime); SetTrap(s, 0, n); RTurn(s); Hand(s, 1, Ookazi); s.D.RefreshPrompt(); s.Do(Act.Activate, Ookazi); c(With(s, n), n + " used"); c(Lp(s, 0) == me && Lp(s, 1) == op, $"{n} ({Lp(s, 0)}/{Lp(s, 1)})"); }
            var r = T3(new[] { Prime, Rain, Kuri }, new[] { Skull }); Put(r, 0, Prime); Put(r, 0, Kuri); SetTrap(r, 0, Rain); RTurn(r); Put(r, 1, Skull); Hand(r, 0, Elf); Strike(r, Skull, Kuri); With(r, Rain); c(Lp(r, 0) == 10200, $"Rainbow Life ({Lp(r, 0)})");
        });
        // base: each of these recursed without end (the process dies), so they stand alone
        T("R17 Rainbow Life against Simochi", c =>
        {
            var r = T3(new[] { Rain, Kuri }, new[] { Skull, Simochi }); Put(r, 0, Kuri); SetTrap(r, 0, Rain); Up1(r, 1, Simochi); RTurn(r); Put(r, 1, Skull); Hand(r, 0, Elf); Strike(r, Skull, Kuri); With(r, Rain); c(Lp(r, 0) is 10200 or 5800, $"ends ({Lp(r, 0)})");
        });
        T("R17 Monolith against Simochi", c =>
        {
            var s = T3(new[] { "Energy-Absorbing Monolith" }, new[] { Ookazi, Simochi }); SetTrap(s, 0, "Energy-Absorbing Monolith"); Up1(s, 1, Simochi); RTurn(s); Hand(s, 1, Ookazi); s.D.RefreshPrompt(); s.Do(Act.Activate, Ookazi); With(s, "Energy-Absorbing Monolith"); c(Lp(s, 0) is 7200 or 8800, "ends");
        });
        T("R17 Prime negates what destroys monsters, nothing else", c =>
        {
            foreach (var (n, yes) in new[] { ("Raigeki", true), ("Fissure", true), ("Shield Crush", true), ("Smashing Ground", true), ("Nobleman of Crossout", true), ("Lightning Vortex", true), ("Tribute to The Doomed", true), ("Hammer Shot", true), ("Heavy Storm", false), ("Ookazi", false), (Moon, false), ("Scapegoat", false), (Reborn, false), ("Premature Burial", false), ("Swords of Revealing Light", false), ("Brain Control", false), ("Graceful Charity", false), ("Snatch Steal", false), ("Axe of Despair", false), ("Messenger of Peace", false) })
            {
                var s = T3(new[] { Prime, Kuri, Wall, Wall, Jar }, new[] { n, Axe, Kuri, Skull }); Put(s, 0, Prime); Def(Put(s, 0, Wall)); Put(s, 0, Wall, set: true); SetTrap(s, 0, Jar); RTurn(s); Put(s, 1, Axe); Gy(s, 1, Skull); Hand(s, 0, Kuri); Hand(s, 1, n, Kuri); s.D.RefreshPrompt(); if (!Acts(s, n)) { c(false, "BOARD " + n); continue; }
                s.Do(Act.Activate, n); bool got = false; for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Player == 0 && p.Kind == Ask.Respond && Offers(s, Prime)) got = true; if (p.Kind == Ask.Respond) Go1(s); else Go1Pick(s, Prime); }
                c(got == yes, $"{n}: {(yes ? "" : "not ")}negatable");
            }
        });
        T("R17 Prime: negates an effect monster, its controller's hand, not face-down", c =>
        {
            Sc E(bool set, bool stolen) { var s = T3(new[] { Prime, Kuri }, new[] { "Exiled Force", Axe, Prime }); var p = stolen ? s.D.P(1).Deck.First(k => k.Name == Prime) : s.D.P(0).Deck.First(k => k.Name == Prime); s.D.Place(p, 0, Loc.Monster); p.FaceUp = !set; p.Defense = set; RTurn(s); Put(s, 1, "Exiled Force"); Hand(s, 0, Kuri); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Activate, "Exiled Force"); bool used = With(s, Prime, Prime, Kuri); c(used == !set, "used"); return s; }
            c(E(false, false).Mon(0, Prime) != null, "saved"); c(E(true, false).Mon(0, Prime) == null, "face-down: can't"); var t = E(false, true); c(t.Mon(0, Prime) != null && InGy(t, 0, Kuri), "a stolen one works for its controller");
        });

        // ------------------------------------------------------------------ Patrician of Darkness
        T("R17 Patrician: what answers the attack sees the chosen target", c =>
        {
            var s = T3(new[] { Pat, Kuri, "Mirror Force" }, new[] { Skull, Axe }); Put(s, 0, Pat); Put(s, 0, Kuri); SetTrap(s, 0, "Mirror Force"); RTurn(s); Put(s, 1, Skull); Put(s, 1, Axe); Strike(s, Skull, Kuri); With(s, "Mirror Force", Pat); c(s.D.P(1).MonstersOnField.Count() == 0, "Mirror Force");
            var m = T3(new[] { Pat, Kuri, "Magic Cylinder" }, new[] { Skull }); Put(m, 0, Pat); Put(m, 0, Kuri); SetTrap(m, 0, "Magic Cylinder"); RTurn(m); Put(m, 1, Skull); Strike(m, Skull, Pat); With(m, "Magic Cylinder", Kuri); c(Lp(m, 1) == 5500 && m.Mon(0, Kuri) != null, "Magic Cylinder");
        });
        T("R17 Patrician: Vengeful Shinobi, whichever stands first", c =>
        {
            foreach (bool first in new[] { true, false }) foreach (bool to in new[] { true, false })
            {
                const string V = "Vengeful Shinobi"; var s = T3(new[] { Pat, V, Wall }, new[] { Skull }); if (first) Put(s, 0, V); Put(s, 0, Pat); if (!first) Put(s, 0, V); Put(s, 0, Wall); RTurn(s); Put(s, 1, Skull); Hand(s, 0); Strike(s, Skull, to ? Wall : V); Go(s, to ? V : Wall);
                c(HandN(s, 0) == (to ? 1 : 0), $"Shinobi {(first ? "before" : "after")} Patrician, moved {(to ? "to" : "away from")} it: {HandN(s, 0)} drawn");
            }
        });
        T("R17 Patrician: attack each monster once", c =>
        {
            var s = T3(new[] { Pat, Kuri, Axe }, new[] { BE }); Put(s, 0, Pat); Put(s, 0, Kuri); Put(s, 0, Axe); RTurn(s); var b = Put(s, 1, BE); b.Vars["attackeach"] = s.D.Turn; Strike(s, BE, Kuri); Go(s, Axe); c(s.Mon(0, Axe) == null && s.Mon(0, Kuri) != null, "BOARD Axe attacked"); s.D.RefreshPrompt();
            c(CanStrike(s, BE, Kuri) && CanStrike(s, BE, Pat), "Kuriboh wasn't attacked: still may be");
            var asked = Asked(s, () => s.Do(Act.Attack, BE, Kuri), 0, Kuri); c(s.Mon(0, Kuri) == null, "attacked now"); s.D.RefreshPrompt(); c(CanStrike(s, BE, Pat), "then Patrician");
        });
        T("R17 Patrician: replay after the move leaves both targets open", c =>
        {
            const string Cotb = "Call Of The Haunted"; var s = T3(new[] { Pat, Kuri, Axe, Cotb, Skull }, new[] { BE }); Put(s, 0, Pat); Put(s, 0, Kuri); Put(s, 0, Axe); Gy(s, 0, Skull); SetTrap(s, 0, Cotb); RTurn(s); var b = Put(s, 1, BE); b.Vars["attackeach"] = s.D.Turn; Strike(s, BE, Kuri); c(With(s, Cotb, Axe, Skull), "BOARD used"); s.D.RefreshPrompt();
            c(s.Mon(0, Axe) != null && s.Mon(0, Kuri) != null, "BOARD replay: nobody attacked"); c(CanStrike(s, BE, Kuri), "Kuriboh"); c(CanStrike(s, BE, Axe), "Axe Raider, the chosen one, was never attacked: still may be");
        });
        T("R17 Patrician: who chooses, what is offered", c =>
        {
            var s = T3(new[] { Pat, Kuri, Wall }, new[] { Skull }); Put(s, 0, Pat); Put(s, 0, Kuri); Put(s, 0, Wall, set: true); RTurn(s); Put(s, 1, Skull); var l = Asked(s, () => Strike(s, Skull, Kuri), 0, Wall); c(l.Count == 1 && l[0].Split(',').Length == 3 && l[0].Contains(Wall), "all three, a face-down one too: " + string.Join("|", l)); c(s.Mon(0, Kuri) != null && Lp(s, 0) == 8000, "the Set one is attacked");
            var t = T3(new[] { Skull }, new[] { Pat, Kuri }); var p = t.D.P(1).Deck.First(k => k.Name == Pat); t.D.Place(p, 0, Loc.Monster); p.FaceUp = true; Put(t, 0, Skull); Put(t, 1, Kuri); Put(t, 1, "Mystical Elf"); var k = Asked(t, () => Strike(t, Skull, Kuri), 1, "Mystical Elf"); c(k.Count == 0 && t.Mon(1, Kuri) == null, "stolen: not its owner's choice");
            var f = T3(new[] { Pat, Kuri }, new[] { Skull }); Put(f, 0, Pat, set: true); Put(f, 0, Kuri); RTurn(f); Put(f, 1, Skull); c(Asked(f, () => Strike(f, Skull, Kuri), 0).Count == 0, "face-down: no");
            var o = T3(new[] { Pat, "Marauding Captain", Kuri }, new[] { Skull }); Put(o, 0, Pat); Put(o, 0, "Marauding Captain"); Put(o, 0, Kuri); RTurn(o); Put(o, 1, Skull); var q = Asked(o, () => Strike(o, Skull, Kuri), 0, Pat); c(o.Mon(0, Kuri) != null, "moved off Kuriboh");
            var d = T3(new[] { Pat, Kuri }, new[] { "Jinzo #7" }); Put(d, 0, Pat); Put(d, 0, Kuri); RTurn(d); Put(d, 1, "Jinzo #7"); Direct(d, "Jinzo #7"); c(Lp(d, 0) == 7500, "a direct attack stays one");
        });

        // ------------------------------------------------------------------ Neos Alius, Harpie Queen
        T("R17 Neos Alius counts as Neos only as a Gemini", c =>
        {
            const string A = "Elemental HERO Neos Alius", FN = "Elemental HERO Flare Neos", Sc_ = "Neo-Spacian Flare Scarab";
            Sc N(bool gem) { var s = new Sc(new[] { A, Sc_, "Neos Force", "Skyscraper", Moon }, none, classic: false, extra0: new[] { FN }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Put(s, 0, A); Put(s, 0, Sc_); s.D.RefreshPrompt(); if (gem) Gemini(s, A); return s; }
            bool Fus(Sc s) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Card?.Name == FN); }
            var a = N(false); c(!Fus(a), "not before"); Hand(a, 0, "Neos Force"); c(!May(a, "Neos Force"), "Neos Force: not before"); var b = N(true); c(Fus(b), "Contact Fusion as Neos"); Hand(b, 0, "Neos Force"); c(May(b, "Neos Force"), "Neos Force");
            Hand(b, 0, Moon); Use(b, Moon, A); b.Mon(0, A)!.FaceUp = true; c(!Fus(b), "flipped face-down and up again: Normal Monster");
            foreach (bool g in new[] { false, true }) { var k = N(g); Up1(k, 0, "Skyscraper"); c(k.Mon(0, A)!.In("Elemental HERO"), "an Elemental HERO either way"); }
            var dr = T3(new[] { A, "Harpie Queen" }, new[] { Drain }); Put(dr, 0, A); Gemini(dr, A); Up1(dr, 1, Drain);
        });
        T("R17 Harpie Queen triggers Harpies' Hunting Ground", c =>
        {
            const string H = "Harpies' Hunting Ground"; var s = T3(new[] { "Harpie Queen", H }, new[] { Jar }); Up1(s, 0, H); SetTrap(s, 1, Jar); Hand(s, 0, "Harpie Queen"); s.D.RefreshPrompt(); s.Do(Act.Summon, "Harpie Queen"); Go(s, Jar); c(InGy(s, 1, Jar), "a Harpie Lady was Summoned");
        });

        // ------------------------------------------------------------------ Goblin of Greed
        T("R17 Goblin of Greed leaves effects without a discard alone", c =>
        {
            const string G = "Goblin of Greed", Coel = "Superancient Deepsea King Coelacanth", CN = "Clockwork Night", DR = "Dragonroid";
            var a = T3(new[] { G, CN, Kuri }, none); Put(a, 0, G); Hand(a, 0, CN, Kuri); c(May(a, CN), "Clockwork Night itself (its discard belongs to the GY effect)");
            var d = T3(new[] { G, DR }, none); Put(d, 0, G); Gy(d, 0, DR); c(May(d, DR), "Dragonroid's GY effect");
            var k = T3(new[] { G, Coel, "7 Colored Fish", Kuri }, new[] { "Offerings to the Doomed" }); Put(k, 0, G); Put(k, 0, Coel); Put(k, 0, "7 Colored Fish"); RTurn(k); Hand(k, 1, "Offerings to the Doomed"); k.D.RefreshPrompt(); k.Do(Act.Activate, "Offerings to the Doomed"); c(With(k, Coel, Coel, "7 Colored Fish"), "Coelacanth's negate Tributes a Fish");
        });
        T("R17 Goblin of Greed: the card can still be Summoned and Set", c =>
        {
            const string G = "Goblin of Greed"; var s = T3(new[] { "Harpie Queen", "Lightning Vortex", "The Tricky", Kuri }, new[] { G }); Put(s, 1, G); Hand(s, 0, "Harpie Queen", "Lightning Vortex", "The Tricky", Kuri); s.D.RefreshPrompt(); var o = s.D.Pending!.Options;
            c(o.Any(k => k.Act == Act.Summon && k.Card?.Name == "Harpie Queen"), "Summon"); c(o.Any(k => k.Card?.Name == "The Tricky" && k.Act == Act.Special), "The Tricky's Summon is no effect"); c(!Acts(s, "Harpie Queen"), "its search is blocked"); c(o.Any(k => k.Act == Act.SetSpell && k.Card?.Name == "Lightning Vortex"), "Set");
        });
        T("R17 Goblin of Greed: The Dragon's Bead", c =>
        {
            foreach (bool gob in new[] { false, true })
            {
                var s = T3(new[] { "Goblin of Greed", "The Dragon's Bead", Kuri, "Luster Dragon" }, new[] { "Sakuretsu Armor", Axe }); if (gob) Put(s, 0, "Goblin of Greed"); Put(s, 0, "Luster Dragon"); Put(s, 1, Axe); Up1(s, 0, "The Dragon's Bead"); SetTrap(s, 1, "Sakuretsu Armor"); Hand(s, 0, Kuri); Strike(s, "Luster Dragon", Axe); bool asked = false, used = false;
                for (int g = 0; g < 30 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { asked |= p.Text.Contains("The Dragon's Bead"); if (!used && Offers(s, "Sakuretsu Armor") && p.Kind == Ask.Respond) { used = true; s.Respond("Sakuretsu Armor"); } else Go1(s); }
                c(used, "BOARD"); c(asked == !gob, $"Goblin {gob}: asked to discard {asked}");
            }
        });

        // ------------------------------------------------------------------ Necrovalley with the Chief, owner and controller
        T("R17 Necrovalley with Gravekeeper's Chief", c =>
        {
            const string Her = "Herald of Creation", Roc = "Roc from the Valley of Haze", RG = "Royal Firestorm Guards", FS = "Future Samurai";
            var h = T3(new[] { Her, Chief, Valley, Kuri, BE }, none); Put(h, 0, Her); Put(h, 0, Chief); Up1(h, 0, Valley); Hand(h, 0, Kuri); Gy(h, 0, BE); Use(h, Her, Kuri, BE); c(InHand(h, 0, BE), "Herald works");
            var f = T3(new[] { FS, Chief, Valley, Kuri }, new[] { Axe }); Put(f, 0, FS); Put(f, 0, Chief); Up1(f, 0, Valley); Put(f, 1, Axe); Gy(f, 0, Kuri); Gemini(f, FS); Use(f, FS, Kuri, Axe); c(f.Mon(1, Axe) == null && f.D.P(0).Banished.Count == 1, "Future Samurai works");
            var r = T3(new[] { Roc, Chief, Valley, "Lightning Vortex" }, new[] { Axe }); Put(r, 0, Chief); Up1(r, 0, Valley); Put(r, 1, Axe); Hand(r, 0, "Lightning Vortex", Roc); Use(r, "Lightning Vortex", Roc); c(!InGy(r, 0, Roc), "Roc returns");
            var g = T3(Enumerable.Repeat(RG, 5).Append(Chief).Append(Valley).ToArray(), none); Put(g, 0, Chief); Up1(g, 0, Valley); for (int i = 0; i < 4; i++) Gy(g, 0, RG); Hand(g, 0, RG); g.D.RefreshPrompt(); g.Do(Act.Summon, RG); Go(g); c(HandN(g, 0) == 2 && g.D.P(0).Grave.Count == 0, "Royal Firestorm Guards work");
            foreach (int who in new[] { 0, 1 }) { var d = T3(new[] { "D.D. Crow", Chief, Valley }, new[] { Chief, Kuri }); Put(d, who, Chief); Up1(d, 0, Valley); Gy(d, 1, Kuri); Hand(d, 0, "D.D. Crow"); c(May(d, "D.D. Crow") == (who == 1), $"D.D. Crow: the Chief of player {who}"); }
            var p = T3(new[] { "Neo Space Pathfinder", "Neo Space", Chief, Valley }, none); Put(p, 0, Chief); Up1(p, 0, Valley); Gy(p, 0, "Neo Space"); Hand(p, 0, "Neo Space Pathfinder"); c(May(p, "Neo Space Pathfinder"), "Pathfinder");
        });
        T("R17 Criosphinx: the owner sends, not the controller; the returned card alone; two copies", c =>
        {
            const string C = "Criosphinx", Comp = "Compulsory Evacuation Device"; var s = T3(new[] { C, CoH, Comp, Kuri }, new[] { Axe, Skull }); Put(s, 0, C); Put(s, 1, Axe); Hand(s, 0, CoH, Kuri); Hand(s, 1, Skull); SetTrap(s, 0, Comp); Use(s, CoH, Axe); c(s.Mon(0, Axe) != null, "BOARD stolen"); Use(s, Comp, Axe, Skull); c(InGy(s, 1, Skull) && InHand(s, 1, Axe) && InHand(s, 0, Kuri), "its owner sent 1");
            var e = T3(new[] { C, Comp }, new[] { Axe }); Put(e, 0, C); Put(e, 1, Axe); SetTrap(e, 0, Comp); Use(e, Comp, Axe); c(InGy(e, 1, Axe), "the returned card itself, if it is the only one");
            var two = T3(new[] { C, C, Comp }, new[] { Axe, Skull, Kuri }); Put(two, 0, C); Put(two, 0, C); Put(two, 1, Axe); Hand(two, 1, Skull, Kuri); SetTrap(two, 0, Comp); Use(two, Comp, Axe, Skull, Kuri); c(two.D.P(1).Grave.Count == 2, "two Criosphinxes: 2");
        });
        T("R17 Layard sees Fairies really banished", c =>
        {
            var s = T3(new[] { "Layard the Liberator", "Shining Angel", "Shining Angel", "Soul Release", "Magic Jammer", Kuri }, new[] { "Pot of Greed" }); Put(s, 0, "Layard the Liberator"); Gy(s, 0, "Shining Angel"); Gy(s, 0, "Shining Angel"); Hand(s, 0, "Soul Release"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Soul Release");
            for (int g = 0; g < 40 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Kind == Ask.Pick) s.D.Submit(new Command(p.Player, Enumerable.Range(0, Math.Min(p.Max, p.Options.Count)).ToArray())); else Go1(s);
            c(s.D.P(0).Banished.Count == 2, $"BOARD banished {s.D.P(0).Banished.Count}"); SetTrap(s, 0, "Magic Jammer"); Hand(s, 0, Kuri); RTurn(s); Hand(s, 1, "Pot of Greed"); Hand(s, 0, Kuri); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); c(Offers(s, "Magic Jammer"), "BOARD Jammer"); s.Respond("Magic Jammer"); Go(s, Kuri, "Shining Angel", "Shining Angel"); c(s.D.P(0).Hand.Count(k => k.Name == "Shining Angel") == 2, "both added");
        });
        T("R17 Artemis, Meltiel, Layard: Skill Drain, and the opponent's Counter Trap", c =>
        {
            foreach (var drain in new[] { false, true })
            {
                var s = T3(new[] { "Bountiful Artemis", "Meltiel, Sage of the Sky", "Pot of Greed", Drain }, new[] { "Magic Jammer", Kuri }); Put(s, 0, "Bountiful Artemis"); Put(s, 0, "Meltiel, Sage of the Sky"); if (drain) Up1(s, 0, Drain); SetTrap(s, 1, "Magic Jammer"); Hand(s, 1, Kuri); Hand(s, 0, "Pot of Greed"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pot of Greed"); c(With(s, "Magic Jammer", Kuri), "BOARD");
                c(HandN(s, 0) == (drain ? 0 : 1) && Lp(s, 0) == (drain ? 8000 : 9000), $"drain {drain}: {HandN(s, 0)} / {Lp(s, 0)}");
            }
        });

        // ------------------------------------------------------------------ Gora, Obsidian, Carrierroid
        T("R17 Gora Turtle: an Equip and a Continuous Trap stay without effect", c =>
        {
            const string G = "Gora Turtle of Illusion"; var s = T3(new[] { G }, new[] { "Snatch Steal", "Black Pendant" }); var m = Put(s, 0, G); RTurn(s); Hand(s, 1, "Snatch Steal"); Use(s, "Snatch Steal", G); c(m.Controller == 0, "Snatch Steal: no control"); RTurn(s, 2); c(m.Controller == 0, "nor later");
            Hand(s, 1, "Black Pendant"); if (May(s, "Black Pendant")) Use(s, "Black Pendant", G); c(s.D.Atk(m) == 1200, $"Black Pendant: ATK {s.D.Atk(m)}");
            var t = T3(new[] { G }, new[] { "Spellbinding Circle", Axe }); var g = Put(t, 0, G); Put(t, 1, Axe).Defense = true; SetTrap(t, 1, "Spellbinding Circle"); Strike(t, G, Axe); With(t, "Spellbinding Circle", G); RTurn(t, 2); c(CanHit(t, G), "Spellbinding Circle doesn't hold it");
            var d = T3(new[] { G }, new[] { "Tribute to The Doomed", Kuri }); Put(d, 0, G); RTurn(d); Hand(d, 1, "Tribute to The Doomed", Kuri); Use(d, "Tribute to The Doomed", Kuri, G); c(d.Mon(0, G) != null, "Tribute to The Doomed (old script)");
        });
        T("R17 Obsidian Dragon: stolen DARK monster, two targets, face-down, itself", c =>
        {
            const string O = "Obsidian Dragon", Off = "Offerings to the Doomed";
            var s = T3(new[] { O }, new[] { Skull, Off }); Put(s, 0, O); var k = s.D.P(1).Deck.First(z => z.Name == Skull); s.D.Place(k, 0, Loc.Monster); k.FaceUp = true; RTurn(s); Hand(s, 1, Off); Use(s, Off, Skull); c(s.Mon(0, Skull) != null && InGy(s, 1, Off), "a stolen one is one you control");
            var i = T3(new[] { O }, new[] { Off }); Put(i, 0, O); RTurn(i); Hand(i, 1, Off); Use(i, Off, O); c(i.Mon(0, O) != null, "itself");
            var d = T3(new[] { O, Skull }, new[] { "Shield Crush" }); Put(d, 0, O); Put(d, 0, Skull, set: true); RTurn(d); Hand(d, 1, "Shield Crush"); Use(d, "Shield Crush", Skull); c(d.Mon(0, Skull) == null, "a face-down one isn't covered");
            var e = T3(new[] { O, "Axe of Despair" }, none); Put(e, 0, O); Hand(e, 0, "Axe of Despair"); Use(e, "Axe of Despair", O, "No"); c(InGy(e, 0, "Axe of Despair") && e.D.Atk(e.Mon(0, O)!) == 800, "the text doesn't spare your own Equip");
        });
        T("R17 Carrierroid: answers and doesn't", c =>
        {
            const string C = "Carrierroid"; Sc B3(string n, bool field = false) { var s = T3(new[] { C, Kuri, Jar, Valley, Axe }, new[] { n, Kuri, "Chiron the Mage", Mst }); Put(s, 0, C); Put(s, 0, Axe); if (field) Up1(s, 0, Valley); else SetTrap(s, 0, Jar); Hand(s, 0, Kuri); RTurn(s); return s; }
            bool Ans(Sc s, string n, params string[] want) { s.D.RefreshPrompt(); if (!Acts(s, n)) throw new Exception("BOARD " + n); s.Do(Act.Activate, n); return With(s, C, want.Append(Kuri).ToArray()); }
            var a = B3("Nobleman of Extermination"); Hand(a, 1, "Nobleman of Extermination"); c(Ans(a, "Nobleman of Extermination", Jar), "Nobleman of Extermination");
            var f = B3(Mst, true); Hand(f, 1, Mst); c(Ans(f, Mst, Valley) && f.D.P(0).FieldZone != null, "the Field Spell");
            var h = B3("Heavy Storm"); Hand(h, 1, "Heavy Storm"); c(!Ans(h, "Heavy Storm"), "Heavy Storm targets nothing");
            var m = B3("Chiron the Mage"); Put(m, 1, "Chiron the Mage"); Hand(m, 1, Mst); c(Ans(m, "Chiron the Mage", Mst, Jar) && m.Mon(1, "Chiron the Mage") == null, "Chiron the Mage: negated, destroyed");
            var o = B3("Offerings to the Doomed"); Hand(o, 1, "Offerings to the Doomed"); c(!Ans(o, "Offerings to the Doomed", Axe), "a monster is not a Spell/Trap");
        });

        // ------------------------------------------------------------------ the rest
        T("R17 Big-Tusked Mammoth: Flip Summon, Special Summon, Skill Drain, own side", c =>
        {
            const string M = "Big-Tusked Mammoth"; var s = T3(new[] { M }, new[] { Axe, Skull, Reborn }); Put(s, 0, M); RTurn(s); Put(s, 1, Axe, set: true); Gy(s, 1, Skull); Hand(s, 1, Reborn); Use(s, Reborn, Skull); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Axe); Go(s); c(!CanHit(s, Axe) && !CanHit(s, Skull), "neither"); RTurn(s, 2); c(CanHit(s, Skull), "next turn");
            var o = T3(new[] { M, Axe }, new[] { Drain }); Put(o, 0, M); Hand(o, 0, Axe); o.D.RefreshPrompt(); o.Do(Act.Summon, Axe); Go(o); c(CanDirect(o, Axe), "its own side may");
            var d = T3(new[] { M }, new[] { Axe, Drain }); Put(d, 0, M); Up1(d, 1, Drain); RTurn(d); Hand(d, 1, Axe); d.D.RefreshPrompt(); d.Do(Act.Summon, Axe); Go(d); c(CanHit(d, Axe), "Skill Drain");
        });
        T("R17 Homunculus: leaves and comes back, stolen", c =>
        {
            const string H = "Homunculus the Alchemic Being"; var s = T3(new[] { H, Reborn, Hole }, new[] { CoH }); var m = Put(s, 0, H); Use(s, H, "DARK"); c(s.D.Attr(m) == "DARK", "DARK"); RTurn(s); Hand(s, 1, CoH); Use(s, CoH, H); c(m.Controller == 1 && s.D.Attr(m) == "DARK", "stolen: stays DARK"); Use(s, H, "WATER"); c(s.D.Attr(m) == "WATER", "its controller changes it"); RTurn(s); Hand(s, 0, Hole, Reborn); Use(s, Hole); c(s.D.Attr(m) == "LIGHT" , "GY"); Use(s, Reborn, H); c(s.D.Attr(m) == "LIGHT", "back");
        });
        T("R17 Storm Shooter: both effects, once, blocked", c =>
        {
            const string S = "Storm Shooter"; var s = T3(new[] { S, Kuri, Wall }, new[] { Axe, Jar, Skull }); var m = Put(s, 0, S); int z = m.Zone; Use(s, S, "Move to an adjacent zone"); c(m.Zone != z && Math.Abs(m.Zone - z) == 1 && s.D.P(0).Monsters[m.Zone] == m && s.D.P(0).Monsters[z] == null, "moved"); c(!May(s, S), "once per turn");
            var t = T3(new[] { S }, new[] { Axe, Skull, Jar }); var k = Put(t, 0, S); var a = Put(t, 1, Axe); t.D.P(1).Monsters[a.Zone] = null; a.Zone = 4 - k.Zone; t.D.P(1).Monsters[a.Zone] = a; Use(t, S, "Return a card in its column"); c(InHand(t, 1, Axe), "returned the monster across"); 
            var n = T3(new[] { S, Kuri, Wall }, none); var q = Put(n, 0, S); Put(n, 0, Kuri); Put(n, 0, Wall); foreach (var x in new[] { "Mystical Elf", "Mystical Elf" }) Put(n, 0, x); c(!May(n, S), "full zones, empty column: nothing to do");
        });
        T("R17 The hand costs under Banisher of the Light / Dimensional Fissure", c =>
        {
            const string DF = "Dimensional Fissure"; var s = T3(new[] { "Hecatrice", "Valhalla, Hall of the Fallen", DF, "Abyss Soldier", "Warrior of Atlantis" }, new[] { Axe }); Up1(s, 0, DF); Put(s, 0, "Abyss Soldier"); Put(s, 1, Axe); Hand(s, 0, "Hecatrice", "Warrior of Atlantis"); c(!May(s, "Hecatrice"), "a monster is banished instead"); c(!May(s, "Abyss Soldier"), "Abyss Soldier");
            var g = T3(new[] { "Gravi-Crush Dragon", "Messenger of Peace", DF }, new[] { Axe }); Put(g, 0, "Gravi-Crush Dragon"); Up1(g, 0, "Messenger of Peace"); Up1(g, 0, DF); Put(g, 1, Axe); c(May(g, "Gravi-Crush Dragon"), "a Spell still goes to the GY");
            var a = T3(new[] { "Avatar of The Pot", "Pot of Greed", DF }, none); Put(a, 0, "Avatar of The Pot"); Up1(a, 0, DF); Hand(a, 0, "Pot of Greed"); c(May(a, "Avatar of The Pot"), "Pot of Greed too");
        });
        T("R17 Kahkki and Gren discarded by the opponent; own card if it is the only one", c =>
        {
            var s = T3(new[] { "Kahkki, Guerilla of Dark World" }, new[] { "Delinquent Duo", Axe, Skull }); Hand(s, 0, "Kahkki, Guerilla of Dark World"); RTurn(s); Put(s, 1, Axe); Hand(s, 0, "Kahkki, Guerilla of Dark World"); Hand(s, 1, "Delinquent Duo"); var l = Asked(s, () => { s.D.RefreshPrompt(); s.Do(Act.Activate, "Delinquent Duo"); }, 0, Axe); c(s.Mon(1, Axe) == null && l.Count > 0, "its owner chooses");
            var g = T3(new[] { "Gren, Tactician of Dark World", "Graceful Charity", Kuri, "Messenger of Peace" }, none); Up1(g, 0, "Messenger of Peace"); Hand(g, 0, "Graceful Charity", "Gren, Tactician of Dark World", Kuri); Use(g, "Graceful Charity", "Gren, Tactician of Dark World", Kuri); c(InGy(g, 0, "Messenger of Peace"), "it isn't optional");
        });
        T("R17 Memory Crusher, Blast Asmodian, Rapid-Fire Magician beside Prime", c =>
        {
            var s = T3(new[] { "Rapid-Fire Magician", "Pot of Greed", Prime }, none); Put(s, 0, "Rapid-Fire Magician"); Put(s, 0, Prime); Hand(s, 0, "Pot of Greed"); Use(s, "Pot of Greed"); c(Lp(s, 1) == 8400, "a gain for the opponent");
            var a = T3(new[] { "Blast Asmodian" }, new[] { "Pot of Greed", Jar, Mst }); Put(a, 0, "Blast Asmodian"); RTurn(a); SetTrap(a, 1, Jar); Hand(a, 1, "Pot of Greed"); a.D.RefreshPrompt(); a.Do(Act.Activate, "Pot of Greed"); c(With(a, Jar), "BOARD"); c(Lp(a, 1) == 7500, "a chain of the opponent's own cards");
            var m = new Sc(new[] { "Memory Crusher" }, none, classic: false, extra1: new[] { "Elemental HERO Flare Neos", "Dark Paladin" }); Go(m); m.EndTurn(); Go(m); m.EndTurn(); Go(m); Put(m, 0, "Memory Crusher"); Direct(m, "Memory Crusher"); c(Lp(m, 1) == 6800, $"100 for each of 2 ({Lp(m, 1)})");
        });
        T("R17 Effigies: the Normal Monsters they count twice for", c =>
        {
            var s = T3(new[] { "Dark Effigy", "Dark Magician", "Simorgh, Bird of Ancestry", "Wind Effigy" }, none); Put(s, 0, "Wind Effigy"); Hand(s, 0, "Simorgh, Bird of Ancestry"); c(RMay(s, Act.Summon, "Simorgh, Bird of Ancestry"), "Simorgh, Bird of Ancestry is a Normal Monster in the hand");
            var e = T3(new[] { "Earth Effigy", "Gaia The Fierce Knight" }, none); Put(e, 0, "Earth Effigy"); Hand(e, 0, "Gaia The Fierce Knight"); c(RMay(e, Act.Summon, "Gaia The Fierce Knight"), "Earth Effigy: EARTH Normal Monster");
        });

        // ------------------------------------------------------------------ the CPU
        T("R17 CPU: The Hunter with 7 Weapons names what it will fight", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                const string n = "The Hunter with 7 Weapons"; var s = T3(new[] { Axe }, new[] { n, Axe, Axe, "Marauding Captain" }); Put(s, 0, Axe); RTurn(s); Put(s, 1, Axe); Put(s, 1, "Marauding Captain"); Hand(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); var ai = new Ai(1, 1, b); string? said = null;
                for (int g = 0; g < 20 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) { var r = ai.Decide(s.D); if (p.Kind == Ask.Choose) said = p.Options[r.Picks[0]].Text; s.D.Submit(r); } else Go1(s);
                c(said == "Warrior", $"{b}: the opponent has a Warrior ({said})");
            }
        });
        T("R17 CPU: Disciple of the Forbidden Spell names their Attribute", c =>
        {
            const string n = "Disciple of the Forbidden Spell"; var s = T3(new[] { Skull }, new[] { n, n, Skull, Kuri }); Put(s, 0, Skull); RTurn(s); Put(s, 1, Skull); Put(s, 1, Kuri); Gy(s, 1, n); Hand(s, 1, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); var ai = new Ai(1, 1, Brain.Plus); string? said = null;
            for (int g = 0; g < 20 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) { var r = ai.Decide(s.D); if (p.Kind == Ask.Choose) said = p.Options[r.Picks[0]].Text; s.D.Submit(r); } else Go1(s);
            c(said == "DARK", $"their monster is DARK ({said})");
        });
        T("R17 CPU: Tribe-Infecting Virus", c =>
        {
            const string n = "Tribe-Infecting Virus";
            foreach (var b in new[] { Brain.Classic, Brain.Plus })
            {
                var s = T3(new[] { Axe, Skull }, new[] { n, Kuri, Kuri, Kuri, Kuri }); RTurn(s); Put(s, 1, n); Hand(s, 1, Kuri, Kuri, Kuri, Kuri); s.D.RefreshPrompt(); int used = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) used++; }; s.CpuPlays(new Ai(1, 1, b)); c(used == 0, $"{b}: empty field: no discard ({used})");
                var g = T3(new[] { Axe, Skull }, new[] { n, Kuri, Kuri, Kuri, Kuri }); RTurn(g); Put(g, 0, Skull, set: true); Gy(g, 0, Axe); Put(g, 1, n); Hand(g, 1, Kuri, Kuri, Kuri, Kuri); g.D.RefreshPrompt(); int u2 = 0; g.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) u2++; }; g.CpuPlays(new Ai(1, 1, b)); c(u2 == 0, $"{b}: only a Set monster: no discard ({u2})");
                var t = T3(new[] { Axe, Skull }, new[] { n, Kuri, Kuri, Kuri, Kuri }); RTurn(t); Put(t, 0, Skull); Put(t, 0, Axe); Put(t, 1, n); Hand(t, 1, Kuri, Kuri, Kuri, Kuri); t.D.RefreshPrompt(); int u3 = 0; t.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) u3++; }; t.CpuPlays(new Ai(1, 1, b)); c(u3 <= 2, $"{b}: two Types: at most 2 uses ({u3})");
                var a = T3(new[] { Axe }, new[] { n, "Abyss Soldier", "Abyss Soldier", Kuri }); RTurn(a); Put(a, 0, "Mystical Elf"); Put(a, 1, n); Put(a, 1, "Abyss Soldier"); Hand(a, 1, Kuri); a.D.RefreshPrompt(); a.CpuPlays(new Ai(1, 1, b)); c(a.Mon(1, "Abyss Soldier") != null, $"{b}: not its own side");
            }
        });
        T("R17 CPU: burns under Prime, heals under Nurse, rule brains", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus }) foreach (int who in new[] { 0, 1 })
            {
                var s = T3(new[] { Prime }, new[] { Ookazi, Prime, Skull }); RTurn(s); Put(s, who, Prime); Hand(s, 1, Ookazi); s.D.RefreshPrompt(); s.CpuPlays(new Ai(1, 1, b)); c(Lp(s, 0) <= 8000, $"{b}: Ookazi heals the opponent (Prime of {who}: {Lp(s, 0)})");
            }
            foreach (var b in new[] { Brain.Classic, Brain.Plus }) { var s = T3(new[] { Nurse, Skull }, new[] { Remedy }); RTurn(s); Put(s, 0, Nurse); s.D.P(1).Lp = 1000; Hand(s, 1, Remedy); s.D.RefreshPrompt(); s.CpuPlays(new Ai(1, 1, b)); c(!s.D.Over, $"{b}: heals itself to death"); }
        });
        T("R17 CPU Seer: heals under Nurse (played board)", c =>
        {
            // hands by the Deck's order: 5 cards each, no shuffle
            foreach (ulong seed in new ulong[] { 1, 2 })
            {
                var s = B(new[] { Nurse, Kuri, Kuri, Wall, Wall, Wall }, new[] { Remedy, Hole }, 11); Go(s); s.D.RefreshPrompt(); if (!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Nurse)) { c(false, "BOARD"); continue; } s.Do(Act.Summon, Nurse); Go(s); s.EndTurn(); Go(s);
                c(s.D.TurnPlayer == 1 && InHand(s, 1, Remedy), "BOARD hand"); c(s.SeerBlind() == null, "BOARD blind " + s.SeerBlind()); int lp = Lp(s, 1); bool healed = false; s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == Remedy) healed = true; }; s.CpuPlays(Ai.ForLevel(1, seed, 5)); c(!healed, $"seed {seed}: paid 1000 LP for nothing");
            }
        });
        // boards built by real plays, so the look-ahead sees them. Hands = the first 5 cards of each Deck, then 1 a turn.
        int Uses(Sc s, string n, Action play) { int k = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card?.Name == n) k++; }; play(); return k; }
        void Sum(Sc s, string n, params string[] want) { s.D.RefreshPrompt(); if (!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == n)) throw new Exception("BOARD Summon " + n); s.Do(Act.Summon, n); Go(s, want); }
        T("R17 CPU Seer: Tribe-Infecting Virus", c =>
        {
            const string n = "Tribe-Infecting Virus"; foreach (ulong seed in new ulong[] { 1, 2 })
            {
                var s = B(new[] { BE, Axe, Axe, Wall, Wall, Wall }, new[] { n, "Messenger of Peace", "Messenger of Peace", Kuri, Kuri, Kuri }); Go(s); Sum(s, Axe); s.EndTurn(); Go(s); Sum(s, n); c(s.SeerBlind() == null, "BOARD"); int u = Uses(s, n, () => s.CpuPlays(Ai.ForLevel(1, seed, 5))); c(u <= 1, $"seed {seed}: one Warrior, {u} discards");
                var e = B(new[] { BE, Wall, Wall, Wall, Wall, Wall }, new[] { n, Kuri, Kuri, Kuri, Kuri, Kuri }); Go(e); e.EndTurn(); Go(e); Sum(e, n); int v = Uses(e, n, () => e.CpuPlays(Ai.ForLevel(1, seed, 5))); c(v == 0, $"seed {seed}: empty field, {v} discards");
            }
        });
        T("R17 CPU Seer: Ookazi into Prime, Zeradias without the Sanctuary", c =>
        {
            foreach (ulong seed in new ulong[] { 1, 2 })
            {
                var s = B(new[] { Kuri, Prime, Kuri, Wall, Wall, Wall, Wall, Wall }, new[] { Ookazi, Wall, BE, BE, BE, Elf, Elf, Elf }); Go(s); Sum(s, Kuri); s.EndTurn(); Go(s); Sum(s, Wall); s.EndTurn(); Go(s); Sum(s, Prime, Kuri); s.EndTurn(); Go(s); c(InHand(s, 1, Ookazi) && s.Mon(0, Prime) != null && s.SeerBlind() == null, "BOARD"); c(Uses(s, Ookazi, () => s.CpuPlays(Ai.ForLevel(1, seed, 5))) == 0, $"seed {seed}: Ookazi heals the opponent ({Lp(s, 0)}, {HandN(s, 1)} left in hand)");
                foreach (var (n, _) in new[] { ("Zeradias, Herald of Heaven", 0), ("Elemental HERO Captain Gold", 0), ("Archfiend General", 0) })
                { var z = B(new[] { BE, BE, BE, BE, BE, BE }, new[] { n, BE, BE, BE, BE, BE, BE }); Go(z); z.EndTurn(); Go(z); bool up = false; z.D.OnEvent += e => { if (e.Kind == EvKind.Summoned && e.Card?.Name == n) up = true; }; z.CpuPlays(Ai.ForLevel(1, seed, 5)); c(!up, $"seed {seed}: {n} Summoned to be destroyed"); }
            }
        });
        T("R17 CPU Seer: Prime's negate against Dark Hole", c =>
        {
            foreach (ulong seed in new ulong[] { 1, 2 })
            {
                var s = B(new[] { Hole, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { Kuri, Prime, Kuri, Elf, Elf, Elf, Elf, Elf }); Go(s); s.EndTurn(); Go(s); Sum(s, Kuri); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Sum(s, Prime, Kuri); s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(s.SeerBlind() == null, "BOARD"); s.Do(Act.Activate, Hole); c(s.D.Pending is { Player: 1, Kind: Ask.Respond } && Offers(s, Prime), "BOARD offered"); var ai = Ai.ForLevel(1, seed, 5);
                for (int g = 0; g < 30 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 1) s.D.Submit(ai.Decide(s.D)); else Go1(s); c(s.Mon(1, Prime) != null, $"seed {seed}: Prime let itself be destroyed with a hand of Elves");
            }
        });
        T("R17 CPU Seer: Patrician's pick, the Hunter's Type (played boards)", c =>
        {
            void Next(Sc s) { s.EndTurn(); Go(s); }
            foreach (ulong seed in new ulong[] { 1, 2 })
            {
                var ai = Ai.ForLevel(1, seed, 5); void Fin(Sc s, Action<Prompt, Command>? see = null) { for (int g = 0; g < 40 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) if (p.Player == 1) { var r = ai.Decide(s.D); see?.Invoke(p, r); s.D.Submit(r); } else Go1(s); }
                var s = B(new[] { Axe, Elf, Elf, Elf, Elf, Elf }, new[] { Kuri, Kuri, Pat, Elf, Elf, Elf }); Go(s); Next(s); Sum(s, Kuri); Next(s); Next(s); Sum(s, Pat, Kuri); Next(s); Sum(s, Axe); Next(s); Sum(s, Kuri); Next(s); ToBattle(s); c(s.SeerBlind() == null, "BOARD"); s.D.RefreshPrompt(); s.Do(Act.Attack, Axe, Kuri); Fin(s); c(s.Mon(0, Axe) == null && s.Mon(1, Kuri) != null, $"seed {seed}: Patrician (2000) doesn't take the 1700 attack on Kuriboh");
                const string H = "The Hunter with 7 Weapons"; var h = B(new[] { Axe, Elf, Elf, Elf, Elf, Elf }, new[] { Axe, Axe, H, Elf, Elf, Elf }); Go(h); Sum(h, Axe); Next(h); Sum(h, Axe); Next(h); Next(h); Sum(h, Axe); Next(h); Next(h); h.D.RefreshPrompt(); c(h.SeerBlind() == null, "BOARD"); h.Do(Act.Summon, H); string? said = null; Fin(h, (p, r) => { if (p.Kind == Ask.Choose) said = p.Options[r.Picks[0]].Text; }); c(said == "Warrior", $"seed {seed}: the Hunter names {said}, they have a Warrior");
            }
        });
        T("R17 CPU: its own Equip on Obsidian Dragon", c =>
        {
            foreach (var b in new[] { Brain.Classic, Brain.Plus }) { const string O = "Obsidian Dragon", E = "Axe of Despair"; var s = T3(new[] { Axe }, new[] { O, E }); RTurn(s); Put(s, 1, O); Hand(s, 1, E); c(Uses(s, E, () => { s.D.RefreshPrompt(); s.CpuPlays(new Ai(1, 1, b)); }) == 0, $"{b}: Obsidian Dragon destroys it"); }
        });
        T("R17 CPU: whole duels with the 51 cards end", c =>
        {
            var names = new[] { "Abyss Soldier", "Earth Effigy", "Flame Ruler", "Gravekeeper's Commandant", "Hecatrice", "Neo Space Pathfinder", "Warrior of Atlantis", "Wind Effigy", "Archfiend General", "Avatar of The Pot", "Big-Tusked Mammoth", "Blast Asmodian", "Blindly Loyal Goblin", "Bountiful Artemis", "Carrierroid", "Criosphinx", "D.D. Crow", "Dark Effigy", Nurse, "Des Wombat", "Elemental HERO Captain Gold", "Elemental HERO Neos Alius", "Future Samurai", "Goblin of Greed", "Gora Turtle of Illusion", "Gravi-Crush Dragon", "Gren, Tactician of Dark World", "Guardian Ceal", "Harpie Queen", "Herald of Creation", "Homunculus the Alchemic Being", "Kahkki, Guerilla of Dark World", "King Pyron", "Layard the Liberator", "Light Effigy", "Magna-Slash Dragon", "Meltiel, Sage of the Sky", "Memory Crusher", "Obsidian Dragon", Pat, Prime, "Queen's Bodyguard", "Rapid-Fire Magician", "Roc from the Valley of Haze", "Royal Firestorm Guards", "Seismic Crasher", "Storm Shooter", "Tribe-Infecting Virus", "Vengeful Shinobi", "Woodland Sprite", "Zeradias, Herald of Heaven" };
            var help = new[] { Ookazi, Remedy, Hole, Mst, "Lightning Vortex", "Messenger of Peace", "Axe of Despair", "Magic Jammer", Simochi, "Pot of Greed", Jar, "Tremendous Fire" };
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var r = new Random((int)seed); string[] Dk() => names.OrderBy(_ => r.Next()).Take(28).Concat(help).ToArray(); var s = B(Dk(), Dk(), seed); var ai = new[] { new Ai(0, seed, seed % 2 == 0 ? Brain.Plus : Brain.Classic), new Ai(1, seed + 9, Brain.Plus) }; int n = 0;
                for (; n < 6000 && !s.D.Over; n++) s.D.Submit(ai[s.D.Pending!.Player].Decide(s.D)); c(s.D.Over, $"seed {seed}: still playing after {n} answers, turn {s.D.Turn}");
            }
        });
    }
    static void Go1Pick(Sc s, string want) { var p = s.D.Pending!; int i = p.Options.FindIndex(o => o.Card?.Name == want); s.D.Submit(new Command(p.Player, p.Kind == Ask.Pick && p.Min != 1 ? Enumerable.Range(0, p.Min).ToArray() : new[] { Math.Max(0, i) })); }
}
