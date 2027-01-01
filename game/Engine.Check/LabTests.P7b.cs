using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    // Found by the independent review of patch 7.
    static void Patch7b(Action<string, Action<Action<bool, string>>> T)
    {
        const string Neo = "Neo the Magic Swordsman", Mst = "Mystical Space Typhoon", Skull = "Summoned Skull", Kuri = "Kuriboh", Moon = "Book of Moon", Wall = "Giant Soldier of Stone";
        string[] none = Array.Empty<string>();
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(x => x.Name == n);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        bool Chain(Sc s, string card, string[] want, string resp, params string[] rw)
        {
            s.D.RefreshPrompt(); s.Do(Act.Activate, card); var w = want.ToList();
            for (int g = 0; g < 50 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p && !(p.Kind == Ask.Respond && s.D.Chain.Count > 0 && Offers(s, resp)); g++)
            { int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1; if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s); }
            return With(s, resp, rw);
        }
        void Top(Sc s, int p, string n) { var d = s.D.P(p).Deck; var k = d.First(x => x.Name == n); d.Remove(k); d.Insert(0, k); }
        void DrawNow(Sc s, int p, string n) { Top(s, p, n); s.D.Draw(p, 1); Go(s); }

        Sc Virus(string[] theirs, string[]? mine = null)
        { var s = T3(new[] { "Deck Devastation Virus", Skull }.Concat(mine ?? none).ToArray(), theirs); Put(s, 0, Skull); SetTrap(s, 0, "Deck Devastation Virus"); return s; }
        T("P7 virus: their 3rd turn yes, my turn after it no", c =>
        {
            var s = Virus(new[] { Kuri, Kuri, Kuri }); Use(s, "Deck Devastation Virus", Skull); int t0 = s.D.Turn;
            Turn(s, 5); DrawNow(s, 1, Kuri); c(!s.D.P(1).Hand.Any(h => h.Name == Kuri) && s.D.TurnPlayer == 1, $"control: T{s.D.Turn - t0} still destroyed");
            Turn(s, 1); DrawNow(s, 1, Kuri); c(s.D.P(1).Hand.Any(h => h.Name == Kuri), $"T{s.D.Turn - t0} (my turn, after their 3rd): kept");
        });
        T("P7 virus: the Virus card banished from the GY, draws still destroyed", c =>
        {
            var s = Virus(new[] { Kuri, Kuri, Kuri }); Use(s, "Deck Devastation Virus", Skull); Turn(s);
            s.D.Banish(s.D.P(0).Grave.First(x => x.Name == "Deck Devastation Virus")); DrawNow(s, 1, Kuri); c(!s.D.P(1).Hand.Any(h => h.Name == Kuri), "still destroyed");
        });
        T("P7 virus: a Trap Monster with 1500 or less ATK is a monster", c =>
        {
            var s = Virus(new[] { "Metal Reflect Slime" }); var sl = SetTrap(s, 1, "Metal Reflect Slime"); Turn(s); s.D.RefreshPrompt(); Use(s, "Metal Reflect Slime"); c(sl.Loc == Loc.Monster, $"slime is a monster ({sl.Loc})"); Turn(s); Use(s, "Deck Devastation Virus", Skull); c(sl.Loc != Loc.Monster, $"0 ATK monster destroyed: {sl.Loc}");
        });
        T("P7 MST chained: Birthright", c =>
        {
            var s = T3(new[] { "Birthright", Neo }, new[] { Mst }); Gy(s, 0, Neo); SetTrap(s, 0, "Birthright"); SetTrap(s, 1, Mst); c(Chain(s, "Birthright", new[] { Neo }, Mst, "Birthright"), "chained"); c(s.Mon(0, Neo) == null, "destroyed in the chain: summons nothing");
        });
        foreach (var (card, race) in new[] { ("Miraculous Descent", "Shining Angel"), ("Escape from the Dark Dimension", Skull), ("Release from Stone", Wall) })
            T("P7 MST chained: " + card, c =>
            {
                var s = T3(new[] { card, race }, new[] { Mst }); s.D.Banish(s.D.P(0).Deck.First(x => x.Name == race)); SetTrap(s, 0, card); SetTrap(s, 1, Mst); c(Chain(s, card, new[] { race }, Mst, card), "chained"); c(s.Mon(0, race) == null, "summons nothing");
            });
        T("P7 MST chained: Hysteric Party", c =>
        {
            var s = T3(new[] { "Hysteric Party", "Harpie Lady", Kuri }, new[] { Mst }); Gy(s, 0, "Harpie Lady"); SetTrap(s, 0, "Hysteric Party"); Hand(s, 0, Kuri); SetTrap(s, 1, Mst); c(Chain(s, "Hysteric Party", new[] { Kuri }, Mst, "Hysteric Party"), "chained"); c(s.Mon(0, "Harpie Lady") == null, "summons nothing");
        });
        T("P7 MST chained: Swords of Concealing Light", c =>
        {
            var s = T3(new[] { "Swords of Concealing Light" }, new[] { Mst, Neo }); var n = Put(s, 1, Neo); Hand(s, 0, "Swords of Concealing Light"); SetTrap(s, 1, Mst); c(Chain(s, "Swords of Concealing Light", none, Mst, "Swords of Concealing Light"), "chained"); c(n.FaceUp, "destroyed in the chain: nothing flipped");
        });
        T("P7 MST chained: Different Dimension Gate", c =>
        {
            var s = T3(new[] { "Different Dimension Gate", Neo }, new[] { Mst, Skull }); var a = Put(s, 0, Neo); var b = Put(s, 1, Skull); Hand(s, 0, "Different Dimension Gate"); SetTrap(s, 1, Mst); c(Chain(s, "Different Dimension Gate", new[] { Neo, Skull }, Mst, "Different Dimension Gate"), "chained"); c(a.Loc == Loc.Monster && b.Loc == Loc.Monster, $"nothing banished: {a.Loc} {b.Loc}");
        });
        T("P7 MST chained: Blast with Chain", c =>
        {
            var s = T3(new[] { "Blast with Chain", Neo }, new[] { Mst }); var a = Put(s, 0, Neo); var bl = SetTrap(s, 0, "Blast with Chain"); SetTrap(s, 1, Mst); c(Chain(s, "Blast with Chain", new[] { Neo }, Mst, "Blast with Chain"), "chained"); c(bl.Loc == Loc.Grave && s.D.Atk(a) == 1700, $"stays in the GY: {bl.Loc}, ATK {s.D.Atk(a)}");
        });
        T("P7 MST chained: Blasting Fuse", c =>
        {
            const string Fu = "Blasting Fuse"; var s = T3(new[] { Fu, Neo, Neo, Neo, Neo, Neo }, new[] { Skull, Skull, Skull, Skull, Skull, Mst, "Pot of Greed" }); var fu = SetTrap(s, 0, Fu); for (int i = 0; i < 5; i++) { Put(s, 0, Neo); Put(s, 1, Skull); }
            var o = SetTrap(s, 1, "Pot of Greed"); int z = fu.Zone; s.D.P(1).Spells[o.Zone] = null; s.D.P(1).Spells[4 - z] = o; o.Zone = 4 - z; SetTrap(s, 1, Mst);
            c(Chain(s, Fu, none, Mst, Fu), "chained"); c(s.D.P(0).MonstersOnField.Count() == 5, $"no crash; {s.D.P(0).MonstersOnField.Count()} monsters");
        });
        T("P7 After the Struggle: a monster unaffected by Spells survives", c =>
        {
            var s = T3(new[] { "After the Struggle", Neo }, new[] { "Horus the Black Flame Dragon LV6" }); Put(s, 0, Neo); var h = Put(s, 1, "Horus the Black Flame Dragon LV6"); Hand(s, 0, "After the Struggle"); Use(s, "After the Struggle"); Hit(s, Neo, h.Name); Main2(s); c(h.Loc == Loc.Monster, $"Horus LV6 unaffected: {h.Loc}");
        });
        T("P7 Kaminote Blow: the same", c =>
        {
            var s = T3(new[] { "Kaminote Blow", "Monk Fighter" }, new[] { "Horus the Black Flame Dragon LV6" }); Put(s, 0, "Monk Fighter"); var h = Put(s, 1, "Horus the Black Flame Dragon LV6"); Hand(s, 0, "Kaminote Blow"); Use(s, "Kaminote Blow"); Hit(s, "Monk Fighter", h.Name); Main2(s); c(h.Loc == Loc.Monster, $"unaffected: {h.Loc}");
        });
        T("P7 Kaminote Blow: a borrowed Monk Fighter that dies in the battle", c =>
        {
            var s = T3(new[] { "Kaminote Blow" }, new[] { "Monk Fighter", Skull }); var m = Put(s, 1, "Monk Fighter"); s.D.TakeControl(m, 0); var k = Put(s, 1, Skull); Hand(s, 0, "Kaminote Blow"); Use(s, "Kaminote Blow"); Hit(s, "Monk Fighter", Skull); Main2(s); c(m.Loc == Loc.Grave && k.Loc == Loc.Grave, $"foe destroyed: {k.Loc}");
        });
        T("P7 D.D. Trap Hole: a Set Spell/Trap is no monster", c =>
        {
            const string H = "D.D. Trap Hole"; var s = T3(new[] { H, Neo }, new[] { Mst }); var n = Put(s, 0, Neo); SetTrap(s, 0, H); Turn(s); Hand(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.SetSpell, Mst); bool of = s.Has(Ask.Respond) && Offers(s, H); c(!of, "not offered on a Set Spell"); if (of) { With(s, H, Neo); }
        });
        T("P7 Field Barrier: a Set Field Spell can't be activated", c =>
        {
            var s = T3(new[] { "Field Barrier", "Yami" }, none); var y = SetTrap(s, 0, "Yami"); Hand(s, 0, "Field Barrier"); c(Offer(s, "Yami"), "control: offered without Barrier"); Use(s, "Field Barrier"); c(!Offer(s, "Yami"), "Set Yami not offered under Field Barrier"); if (Offer(s, "Yami")) { Use(s, "Yami"); }
        });
        T("P7 Sanguine Swamp: a Set card may be chained to its activation", c =>
        {
            var s = T3(new[] { "Sanguine Swamp" }, new[] { Mst }); SetTrap(s, 0, "Sanguine Swamp"); SetTrap(s, 1, Mst); c(Chain(s, "Sanguine Swamp", none, Mst, "Sanguine Swamp"), "MST offered in response");
        });
        T("P7 Royal Decree up: Birthright's monster stays when it is destroyed", c =>
        {
            var s = T3(new[] { "Birthright", Neo, "Royal Decree", Mst }, none); Gy(s, 0, Neo); SetTrap(s, 0, "Birthright"); Use(s, "Birthright", Neo); var n = s.Mon(0, Neo); SetTrap(s, 0, "Royal Decree", up: true); Hand(s, 0, Mst); Use(s, Mst, "Birthright"); c(InGy(s, 0, "Birthright") && n!.Loc == Loc.Monster, $"negated when it left: {n?.Loc}");
            var h = T3(new[] { "Call Of The Haunted", Neo, "Royal Decree", Mst }, none); Gy(h, 0, Neo); SetTrap(h, 0, "Call Of The Haunted"); Use(h, "Call Of The Haunted", Neo); n = h.Mon(0, Neo); SetTrap(h, 0, "Royal Decree", up: true); Hand(h, 0, Mst); Use(h, Mst, "Call Of The Haunted"); c(n!.Loc == Loc.Monster, $"control, Call of the Haunted: {n.Loc}");
        });
        T("P7 Royal Decree up: Pyramid of Light, Blast with Chain", c =>
        {
            var s = T3(new[] { "Pyramid of Light", "Andro Sphinx", "Royal Decree", Mst }, none); SetTrap(s, 0, "Pyramid of Light"); Use(s, "Pyramid of Light"); var n = Put(s, 0, "Andro Sphinx"); SetTrap(s, 0, "Royal Decree", up: true); Hand(s, 0, Mst); Use(s, Mst, "Pyramid of Light"); c(n.Loc == Loc.Monster, $"negated Pyramid: Sphinx {n.Loc}");
            var b = T3(new[] { "Blast with Chain", Neo, "Royal Decree", Mst }, new[] { Skull }); Put(b, 0, Neo); var k = Put(b, 1, Skull); SetTrap(b, 0, "Blast with Chain"); Use(b, "Blast with Chain", Neo); SetTrap(b, 0, "Royal Decree", up: true); Hand(b, 0, Mst); Use(b, Mst, "Blast with Chain", Skull); c(k.Loc == Loc.Monster, $"negated Blast: Skull {k.Loc}");
        });
        T("P7 Cloak and Dagger: Lava Golem you Summoned to their side", c =>
        {
            var s = T3(new[] { "Cloak and Dagger", "Lava Golem" }, new[] { Kuri, Kuri }); SetTrap(s, 0, "Cloak and Dagger"); Use(s, "Cloak and Dagger", "Lava Golem"); Put(s, 1, Kuri); Put(s, 1, Kuri); Hand(s, 0, "Lava Golem"); s.D.RefreshPrompt(); s.Do(Act.Special, "Lava Golem"); Go(s, Kuri, Kuri); c(s.Mon(1, "Lava Golem") != null, "I Summoned it, not my opponent: stays");
        });
        T("P7 Cloak and Dagger: Lava Golem they Summon to my side", c =>
        {
            var s = T3(new[] { "Cloak and Dagger", Neo, Neo }, new[] { "Lava Golem" }); SetTrap(s, 0, "Cloak and Dagger"); Use(s, "Cloak and Dagger", "Lava Golem"); Put(s, 0, Neo); Put(s, 0, Neo); Turn(s); Hand(s, 1, "Lava Golem"); s.D.RefreshPrompt(); s.Do(Act.Special, "Lava Golem"); Go(s, Neo, Neo); c(s.Mon(0, "Lava Golem") == null && s.D.P(1).Banished.Count == 1, "my opponent Special Summoned it: removed");
        });
        T("P7 Shattered Axe / Decoy: target turned face-down in the chain / later", c =>
        {
            var s = T3(new[] { "Shattered Axe" }, new[] { Neo, Moon }); var n = Put(s, 1, Neo); var ax = SetTrap(s, 0, "Shattered Axe"); SetTrap(s, 1, Moon); c(Chain(s, "Shattered Axe", new[] { Neo }, Moon, Neo), "chained"); c(ax.Loc == Loc.Grave, $"no face-up target: {ax.Loc}"); Turn(s, 2); n.FaceUp = true; c(s.D.Atk(n) == 1700, $"ATK after a Standby Phase face-down: {s.D.Atk(n)}");
        });
        T("P7 Spirit's Invitation: selects = targets (Lord of D.)", c =>
        {
            var i = T3(new[] { "Spirit's Invitation", "Yata-Garasu" }, new[] { "Lord of D.", "Baby Dragon" }); SetTrap(i, 0, "Spirit's Invitation", up: true); Hand(i, 0, "Yata-Garasu"); i.D.RefreshPrompt(); i.Do(Act.Summon, "Yata-Garasu"); Go(i); Put(i, 1, "Lord of D."); var o = Put(i, 1, "Baby Dragon"); s2(i); c(o.Loc == Loc.Monster, $"untargetable Dragon: {o.Loc}");
            void s2(Sc q) { q.EndTurn(); Go(q, "Baby Dragon"); }
        });
        T("P7 Hysteric Party: Harpie Queen is Harpie Lady in the GY", c =>
        {
            var s = T3(new[] { "Hysteric Party", "Harpie Queen", Kuri }, none); Gy(s, 0, "Harpie Queen"); SetTrap(s, 0, "Hysteric Party"); Hand(s, 0, Kuri); c(Offer(s, "Hysteric Party"), "offered with Harpie Queen in the GY");
        });
        T("P7 Dust Barrier: their Level Limit - Area B", c =>
        {
            var s = T3(new[] { "Dust Barrier", Neo }, new[] { "Level Limit - Area B" }); var n = Put(s, 0, Neo); Hand(s, 0, "Dust Barrier"); Use(s, "Dust Barrier"); SetTrap(s, 1, "Level Limit - Area B", up: true); Turn(s); c(!n.Defense, $"unaffected: defense {n.Defense}");
        });
        T("P7 Different Dimension Gate: a target that came back and was banished again", c =>
        {
            const string G = "Different Dimension Gate"; var s = T3(new[] { G, Skull, "Escape from the Dark Dimension", Mst, "Dark Core", Kuri }, new[] { Neo }); var k = Put(s, 0, Skull); var n = Put(s, 1, Neo); Hand(s, 0, G); Use(s, G, Skull, Neo); SetTrap(s, 0, "Escape from the Dark Dimension"); Use(s, "Escape from the Dark Dimension", Skull); c(k.Loc == Loc.Monster, "back"); Hand(s, 0, "Dark Core", Kuri); Use(s, "Dark Core", Kuri, Skull); c(k.Loc == Loc.Banished, "banished by Dark Core"); Hand(s, 0, Mst); Use(s, Mst, G); c(n.Loc == Loc.Monster && k.Loc == Loc.Banished, $"only Neo returns: Skull {k.Loc}");
        });
        T("P7 Centrifugal Field: cards only named in the effect text", c =>
        {
            foreach (var (f, other) in new[] { ("Dark Flare Knight", "Mirage Knight"), ("Horned Saurus", "Horned Saurus"), ("Dyna Tank", "Dyna Tank"), ("The Duke of Demise", "The Duke of Demise"), ("Elemental HERO Clay Guardian", "Elemental HERO Clay Guardian"), ("Super Roboyarou", "Super Robolady") })
            {
                var s = new Sc(new[] { "Centrifugal Field", "Offerings to the Doomed", "Mirage Knight" }, none, classic: false, extra0: new[] { f, "Super Robolady" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1);
                SetTrap(s, 0, "Centrifugal Field", up: true); if (other == "Mirage Knight") { var mk = Gy(s, 0, other); s.D.Flags[$"proper{mk.Uid}"] = 1; } if (other == "Super Robolady") { var r = s.D.P(0).Extra.First(x => x.Name == other); s.D.MoveTo(r, Loc.Grave); s.D.Flags[$"proper{r.Uid}"] = 1; }
                var m = Put(s, 0, f); s.D.Flags[$"proper{m.Uid}"] = 1; Hand(s, 0, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", f); c(!s.D.P(0).MonstersOnField.Any(), $"{f}: Summoned {s.D.P(0).MonstersOnField.FirstOrDefault()?.Name}");
            }
        });
        T("P7 Malice Dispersion: a Trap Monster is still a face-up Continuous Trap", c =>
        {
            var s = T3(new[] { "Malice Dispersion", Kuri }, new[] { "Embodiment of Apophis" }); var a = SetTrap(s, 1, "Embodiment of Apophis"); Turn(s); Use(s, "Embodiment of Apophis"); c(a.Loc == Loc.Monster, "a monster"); Turn(s); Hand(s, 0, "Malice Dispersion", Kuri); c(Offer(s, "Malice Dispersion"), "offered"); if (Offer(s, "Malice Dispersion")) { Use(s, "Malice Dispersion", Kuri); c(a.Loc == Loc.Grave, "destroyed"); }
        });
        T("P7 Non-Spellcasting Area: Polymerization and Rituals with PoC Normal Monsters", c =>
        {
            var s = new Sc(new[] { "Non-Spellcasting Area", "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman" }, none, classic: false, extra0: new[] { "Flame Swordsman" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Put(s, 0, "Flame Manipulator"); Put(s, 0, "Masaki the Legendary Swordsman"); SetTrap(s, 0, "Non-Spellcasting Area", up: true); Hand(s, 0, "Polymerization"); Use(s, "Polymerization"); c(s.Mon(0, "Flame Swordsman") != null && s.D.P(0).MonstersOnField.Count() == 1, "Fusion Summon works");
            var r = T3(new[] { "Non-Spellcasting Area", "Raigeki", Moon }, new[] { Neo, Kuri }); var n = Put(r, 1, Neo); var k = Put(r, 1, Kuri); SetTrap(r, 0, "Non-Spellcasting Area", up: true); Hand(r, 0, "Raigeki"); Use(r, "Raigeki"); c(n.Loc == Loc.Monster && k.Loc == Loc.Grave, $"Raigeki: Neo {n.Loc}, Kuriboh {k.Loc}");
        });
        T("P7 virus: Crystal Beast as a Continuous Spell / Union as an Equip", c =>
        {
            var s = T3(new[] { "Deck Devastation Virus", Skull }, new[] { "Crystal Beast Ruby Carbuncle", "Pitch-Dark Dragon", "Dark Blade" }); var cb = SetTrap(s, 1, "Crystal Beast Ruby Carbuncle", up: true); cb.Vars["asspell"] = 1;
            var bl = Put(s, 1, "Dark Blade"); var u = Put(s, 1, "Pitch-Dark Dragon"); Turn(s); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pitch-Dark Dragon"); Go(s, "Dark Blade"); Turn(s);
            Put(s, 0, Skull); SetTrap(s, 0, "Deck Devastation Virus"); Use(s, "Deck Devastation Virus", Skull); c(cb.Loc == Loc.Spell, $"Crystal Beast (Continuous Spell): {cb.Loc}"); c(u.Loc == Loc.Spell, $"Union equip: {u.Loc}");
        });
        T("P7 Spirit's Invitation: Tsukuyomi", c =>
        {
            var i = T3(new[] { "Spirit's Invitation", "Tsukuyomi", Neo }, new[] { Skull }); SetTrap(i, 0, "Spirit's Invitation", up: true); Put(i, 0, Neo); Hand(i, 0, "Tsukuyomi"); i.D.RefreshPrompt(); i.Do(Act.Summon, "Tsukuyomi"); Go(i, Neo); var o = Put(i, 1, Skull); Turn(i); c(i.D.P(0).Hand.Any(x => x.Name == "Tsukuyomi"), "control: back in the hand"); c(o.Loc == Loc.Hand, $"returned: {o.Loc}");
        });
        T("P7 Ninjitsu Transformation: shuffle", c =>
        {
            const string N = "Ninjitsu Art of Transformation"; var s = T3(new[] { N, "Ninja Grandmaster Sasuke", "Milus Radiant", Neo, Skull, Wall, Kuri, Moon, Mst }, none); Put(s, 0, "Ninja Grandmaster Sasuke"); SetTrap(s, 0, N); var before = s.D.P(0).Deck.Where(x => x.Name != "Milus Radiant").Select(x => x.Uid).ToList(); int sh = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Shuffled) sh++; }; Use(s, N, "Ninja Grandmaster Sasuke", "Milus Radiant"); c(s.Mon(0, "Milus Radiant") != null, "summoned"); c(sh > 0, $"shuffled {sh}, same order {before.SequenceEqual(s.D.P(0).Deck.Select(x => x.Uid))}");
        });
        T("P7 Branch!: two Fusions destroyed together, either one's materials", c =>
        {
            var s = new Sc(new[] { "Branch!", "Polymerization", "Polymerization", "Elemental HERO Avian", "Elemental HERO Burstinatrix", "Flame Manipulator", "Masaki the Legendary Swordsman", "Needle Ceiling" }, new[] { Neo, Neo }, classic: false, extra0: new[] { "Elemental HERO Flame Wingman", "Flame Swordsman" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1);
            Hand(s, 0, "Polymerization", "Elemental HERO Avian", "Elemental HERO Burstinatrix"); Use(s, "Polymerization"); Hand(s, 0, "Polymerization", "Flame Manipulator", "Masaki the Legendary Swordsman"); Use(s, "Polymerization"); c(s.D.P(0).MonstersOnField.Count() == 2, "2 Fusions"); Put(s, 1, Neo); Put(s, 1, Neo); SetTrap(s, 0, "Branch!", up: true); SetTrap(s, 0, "Needle Ceiling"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Needle Ceiling");
            var seen = new List<string>(); for (int g = 0; g < 20 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.Pick) { seen.Add(string.Join("/", p.Options.Select(o => o.Card!.Name))); s.D.Submit(new Command(p.Player, Array.Empty<int>())); } else Go1(s); }
            Console.WriteLine("   offered: " + string.Join(" ; ", seen)); c(string.Join(" ", seen).Contains("Flame Manipulator") && string.Join(" ", seen).Contains("Avian"), "both sets reachable");
        });
        T("P7 Lone Wolf: their Lava-like monster effect that turns / weakens", c =>
        {
            var s = T3(new[] { "Lone Wolf", "Monk Fighter" }, new[] { "Dream Clown" }); var m = Put(s, 0, "Monk Fighter"); SetTrap(s, 0, "Lone Wolf"); Use(s, "Lone Wolf"); var d = Put(s, 1, "Dream Clown"); Turn(s); s.D.RefreshPrompt(); s.Do(Act.ChangePos, "Dream Clown"); Go(s, "Monk Fighter"); c(m.Loc == Loc.Monster, $"Dream Clown: {m.Loc}");
        });
        T("P7 MST chained: revive-Equips of patch 6", c =>
        {
            var s = T3(new[] { "Autonomous Action Unit" }, new[] { Neo, Mst }); Gy(s, 1, Neo); Hand(s, 0, "Autonomous Action Unit"); SetTrap(s, 1, Mst); c(Chain(s, "Autonomous Action Unit", new[] { Neo }, Mst, "Autonomous Action Unit"), "chained"); c(s.Mon(0, Neo) == null, $"AAU gone: Neo up {s.Mon(0, Neo) != null}, AAU back on field {s.D.P(0).Spells.Any(x => x != null)}");
            var r = T3(new[] { "D.D.R. - Different Dimension Reincarnation", Neo, Kuri }, new[] { Mst }); r.D.Banish(r.D.P(0).Deck.First(x => x.Name == Neo)); Hand(r, 0, "D.D.R. - Different Dimension Reincarnation", Kuri); SetTrap(r, 1, Mst); c(Chain(r, "D.D.R. - Different Dimension Reincarnation", new[] { Kuri, Neo }, Mst, "D.D.R. - Different Dimension Reincarnation"), "chained"); c(r.Mon(0, Neo) == null, $"DDR: Neo {r.Mon(0, Neo) != null}, back on field {r.D.P(0).Spells.Any(x => x != null)}");
        });
        T("P7 D.Down: a Union on a host turned face-down", c =>
        {
            var s = T3(new[] { "Pitch-Dark Dragon", "Dark Blade", Moon }, none); var h = Put(s, 0, "Dark Blade"); var u = Put(s, 0, "Pitch-Dark Dragon"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Pitch-Dark Dragon"); Go(s, "Dark Blade"); c(u.Loc == Loc.Spell, "on"); Hand(s, 0, Moon); Use(s, Moon, "Dark Blade"); c(u.Loc == Loc.Grave && !h.FaceUp, $"{u.Loc}");
        });
        T("P7 Silent Magician LV8 (theirs): Raigeki, Swords of Concealing Light; mine works", c =>
        {
            var s = T3(new[] { "Raigeki", "Swords of Concealing Light", Moon }, new[] { "Silent Magician LV8", Moon }); var m = Put(s, 1, "Silent Magician LV8"); Hand(s, 0, "Swords of Concealing Light"); Use(s, "Swords of Concealing Light"); c(m.FaceUp, "not turned"); Hand(s, 0, "Raigeki"); Use(s, "Raigeki"); c(m.Loc == Loc.Monster, "not destroyed"); Hand(s, 0, Moon); c(!Offer(s, Moon), "no target for mine"); Turn(s); Hand(s, 1, Moon); c(Offer(s, Moon), "their own Book works"); Use(s, Moon, m.Name); c(!m.FaceUp, "turned by its own side");
        });
        T("P7 MST chained to Traps that equip themselves: Metalmorph", c =>
        {
            foreach (var card in new[] { "Metalmorph" }) { var s = T3(new[] { card, Neo }, new[] { Mst }); var a = Put(s, 0, Neo); int atk = s.D.Atk(a); var b = SetTrap(s, 0, card); SetTrap(s, 1, Mst); c(Chain(s, card, new[] { Neo }, Mst, card), card + " chained"); c(b.Loc == Loc.Grave && s.D.Atk(a) == atk, $"{card}: stays in the GY: {b.Loc} {s.D.Atk(a)}"); }
        });
    }
}
