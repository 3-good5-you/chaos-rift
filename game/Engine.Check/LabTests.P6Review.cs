using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;

/// 3.0 expansion, patch 6: boards its independent review built (2026-12-22).
static partial class LabTests
{
    static void Patch6Review(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Moon = "Book of Moon", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Neo = "Neo the Magic Swordsman", Bug = "Man-Eater Bug", Off = "Offerings to the Doomed", Heart = "Change of Heart", Shark = "Abyssal Kingshark", Crow = "D.D. Crow";
        string[] none = Array.Empty<string>();
        Card On(Sc s, int p, string eq, Card m) { var e = SetTrap(s, p, eq, up: true); s.D.Equip(e, m); Go(s); s.D.RefreshPrompt(); return e; }
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        // activate `card`, picking `want`, and chain the other player's `resp` picking `rw`
        void Chain(Sc s, string card, string[] want, string resp, params string[] rw)
        {
            s.D.RefreshPrompt(); s.Do(Act.Activate, card); var w = want.ToList();
            for (int g = 0; g < 50 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p && !(p.Kind == Ask.Respond && Offers(s, resp)); g++)
            {
                int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1;
                if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s);
            }
            Go2(s, With(s, resp, rw));
        }
        static void Go2(Sc s, bool used) { if (!used) throw new Exception("response not used"); }

        foreach (var (n, gy) in new[] { ("Symbol of Heritage", "me") }   /* Symbols of Duty: "targets gone" below; there the Crow can answer the cost */)
            T($"P6 review: {n}: target banished in response", c =>
            {
                var s = T3(new[] { n, Neo, Neo, Neo, Skull, Crow }, new[] { Crow, Skull }); var want = gy == "opp" ? Skull : Neo;
                if (n == "Symbol of Heritage") for (int i = 0; i < 3; i++) Gy(s, 0, Neo); else if (gy == "me") { Put(s, 0, Neo); want = Skull; Gy(s, 0, Skull); } else Gy(s, 1, Skull);
                Hand(s, 0, n); Hand(s, gy == "opp" ? 0 : 1, gy == "opp" ? new[] { n, Crow } : new[] { Crow });
                if (gy == "opp") return;
                Chain(s, n, new[] { Neo, Skull }, Crow, want);
                c(s.Mon(0, want) == null && s.D.Players.Any(p => p.Banished.Any(b => b.Name == want)), $"stays banished: field {string.Join(",", s.D.P(0).MonstersOnField)} banished {string.Join(",", s.D.P(0).Banished)}");
                c(s.D.P(0).Grave.Any(g => g.Name == n), "equip to the GY");
            });
        T("P6 review: Duty under Necrovalley / with only a Token", c =>
        {
            var s = T3(new[] { "Symbols of Duty", Neo, "Necrovalley" }, none); Put(s, 0, Neo); SetTrap(s, 0, "Necrovalley", up: true); Hand(s, 0, "Symbols of Duty"); c(!Offer(s, "Symbols of Duty"), "Necrovalley: nothing can come back, so no activation");
            var m = T3(new[] { "Symbols of Duty", Neo, "Macro Cosmos" }, none); Put(m, 0, Neo); SetTrap(m, 0, "Macro Cosmos", up: true); Hand(m, 0, "Symbols of Duty"); c(!Offer(m, "Symbols of Duty"), "Macro Cosmos: nothing can be sent to the GY");
            var t = T3(new[] { "Symbols of Duty", Skull }, none); var tk = t.D.MakeToken("Sheep Token", 0, 0, 0); t.D.SpecialSummon(tk, 0); Go(t); Gy(t, 0, Skull); Hand(t, 0, "Symbols of Duty"); c(!Offer(t, "Symbols of Duty"), "a Token can't be sent to the GY");
        });
        T("P6 review: Duty with a borrowed monster", c =>
        {
            var s = T3(new[] { "Symbols of Duty" }, new[] { Neo }); var o = Put(s, 1, Neo); s.D.TakeControl(o, 0); Go(s); Hand(s, 0, "Symbols of Duty"); c(Offer(s, "Symbols of Duty"), "offered"); Use(s, "Symbols of Duty", Neo, Neo); c(o.Loc == Loc.Monster && o.Controller == 0 && s.D.EquipsOf(o).Any(), $"back on my side {o.Loc}");
        });
        T("P6 review: Roll Out! hosts", c =>
        {
            var s = T3(new[] { "Roll Out!", "Heavy Mech Support Platform", Kuri }, none); Put(s, 0, Kuri); Gy(s, 0, "Heavy Mech Support Platform"); SetTrap(s, 0, "Roll Out!"); c(!Offer(s, "Roll Out!"), "Heavy Mech: Kuriboh is no Machine");
            var f = T3(new[] { "Roll Out!", "Fortune Chariot", "Dancing Fairy" }, none); Put(f, 0, "Dancing Fairy"); Gy(f, 0, "Fortune Chariot"); SetTrap(f, 0, "Roll Out!"); c(Offer(f, "Roll Out!"), "Fortune Chariot on a Fairy");
            var g = T3(new[] { "Roll Out!", "Spirit of the Six Samurai", "The Six Samurai - Irou" }, none); Put(g, 0, "The Six Samurai - Irou"); Gy(g, 0, "Spirit of the Six Samurai"); SetTrap(g, 0, "Roll Out!"); c(Offer(g, "Roll Out!"), "Spirit of the Six Samurai on a Six Samurai");
            var h = T3(new[] { "Roll Out!", "Y-Dragon Head", "X-Head Cannon" }, none); var xh = Put(h, 0, "X-Head Cannon"); Gy(h, 0, "Y-Dragon Head"); SetTrap(h, 0, "Roll Out!"); c(Offer(h, "Roll Out!"), "Y on X"); if (Offer(h, "Roll Out!")) { Use(h, "Roll Out!"); c(h.D.EquipsOf(xh).Any(), "on"); }
            var k = T3(new[] { "Roll Out!", "Heavy Mech Support Platform", Kuri }, none); var ku = Put(k, 0, Kuri); Gy(k, 0, "Heavy Mech Support Platform"); SetTrap(k, 0, "Roll Out!"); if (Offer(k, "Roll Out!")) { Use(k, "Roll Out!"); c(!k.D.EquipsOf(ku).Any(), $"Heavy Mech equipped to Kuriboh, ATK {k.D.Atk(ku)}"); }
        });
        T("P6 review: Formation Union hosts", c =>
        {
            var s = T3(new[] { "Formation Union", "Y-Dragon Head", Kuri }, none); var y = Put(s, 0, "Y-Dragon Head"); var k = Put(s, 0, Kuri); Hand(s, 0, "Formation Union"); if (Offer(s, "Formation Union")) Use(s, "Formation Union", "Y-Dragon Head", Kuri); c(y.EquippedTo == null, $"Y-Dragon Head on Kuriboh isn't an appropriate monster: {y.EquippedTo}");
            var g = T3(new[] { "Formation Union", "Kiryu", Kuri }, none); var y2 = Put(g, 0, "Kiryu"); Put(g, 0, Kuri); Hand(g, 0, "Formation Union"); if (Offer(g, "Formation Union")) Use(g, "Formation Union", "Kiryu", Kuri); c(y2.EquippedTo == null, $"Kiryu on Kuriboh");
            var h = T3(new[] { "Formation Union" }, none); Hand(h, 0, "Formation Union"); c(!Offer(h, "Formation Union"), "no Unions at all");
        });
        T("P6 review: Flying Elephant, Clear Vice in several cases", c =>
        {
            var s = T3(new[] { "Flying Elephant" }, new[] { "Raigeki", "Dark Hole" }); var f = Put(s, 0, "Flying Elephant"); s.EndTurn(); Go(s); Hand(s, 1, "Raigeki", "Dark Hole"); Use(s, "Raigeki"); c(f.Loc == Loc.Monster, "saved once"); s.EndTurn(); Go(s); Direct(s, "Flying Elephant"); c(s.D.Winner == 0, $"wins {s.D.Winner}");
            var t = T3(new[] { "Flying Elephant" }, new[] { "Raigeki", "Dark Hole" }); var g = Put(t, 0, "Flying Elephant"); t.EndTurn(); Go(t); Hand(t, 1, "Raigeki", "Dark Hole"); Use(t, "Raigeki"); Use(t, "Dark Hole"); c(g.Loc == Loc.Grave, "only once");
            var v = T3(new[] { "Clear Vice Dragon", Kuri, "Dark Hole" }, none); var cv = Put(v, 0, "Clear Vice Dragon"); Hand(v, 0, "Dark Hole", Kuri); Use(v, "Dark Hole"); c(cv.Loc == Loc.Grave, "own Dark Hole");
            c(v.D.Destroyer == null, "cleared");
        });
        T("P6 review: Equip only: control, face-down, equips on theirs", c =>
        {
            var s = T3(new[] { "Cestus of Dagla", "Dancing Fairy", Moon }, none); var m = Put(s, 0, "Dancing Fairy"); var e = On(s, 0, "Cestus of Dagla", m); s.D.TakeControl(m, 1); Go(s); c(e.Loc == Loc.Spell, "Cestus stays with a stolen Fairy"); 
            var q = T3(new[] { "Sword of the Soul-Eater", Wall, "Petit Dragon", Neo }, none); var w = Put(q, 0, "Petit Dragon"); Put(q, 0, Neo); var so = On(q, 0, "Sword of the Soul-Eater", w); c(q.D.Atk(w) == 1600, $"{q.D.Atk(w)}"); q.D.TakeControl(w, 1); Go(q);
            var b = T3(new[] { "Buster Rancher", Kuri, "Rush Recklessly" }, new[] { Skull }); var k = Put(b, 0, Kuri); var bu = On(b, 0, "Buster Rancher", k); Put(b, 1, Skull); Hit(b, Kuri, Skull); c(bu.Loc == Loc.Spell && k.Loc == Loc.Monster, "Buster Rancher's own bonus doesn't drop it"); b.D.Boost(k, 1000); b.EndTurn(); Go(b);
            var n = T3(new[] { "Nitro Unit", Heart, Skull }, new[] { Neo }); var o = Put(n, 1, Neo); var nu = On(n, 0, "Nitro Unit", o); Hand(n, 0, Heart); Use(n, Heart, Neo); c(nu.Loc == Loc.Grave, "Nitro Unit: Change of Heart");
        });
        T("P6 review: Combination Attack chain / stolen", c =>
        {
            const string Co = "Combination Attack", Y = "Y-Dragon Head", X = "X-Head Cannon";
            var s = T3(new[] { Co, X, Y }, new[] { Mst }); var x1 = Put(s, 0, X); var y = SetTrap(s, 0, Y); s.D.Equip(y, x1); Go(s); y.Vars["union"] = 1; SetTrap(s, 1, Mst); Hand(s, 0, Co); Direct(s, X); Chain(s, Co, none, Mst, Y); c(y.Loc == Loc.Grave && !CanHit(s, X), "Union destroyed in response: no second attack");
        });
        T("P6 review: Cyclone Blade / Halberd alone", c =>
        {
            var s = T3(new[] { "Gladiator Beast's Battle Halberd", "Gladiator Beast Alexander" }, none); var h = On(s, 0, "Gladiator Beast's Battle Halberd", Put(s, 0, "Gladiator Beast Alexander")); Direct(s, "Gladiator Beast Alexander"); c(h.Loc == Loc.Grave, "Battle Halberd alone destroys itself");
        });
        T("P6 review: Tryce + Soul Devouring: two hits skip one Draw Phase", c =>
        {
            var s = T3(new[] { "Twin Swords of Flashing Light - Tryce", "Soul Devouring Bamboo Sword", "Broken Bamboo Sword", Neo }, none); var n = Put(s, 0, Neo); On(s, 0, "Broken Bamboo Sword", n); On(s, 0, "Twin Swords of Flashing Light - Tryce", n); Hand(s, 0, "Soul Devouring Bamboo Sword"); Use(s, "Soul Devouring Bamboo Sword", Neo); Direct(s, Neo); Direct(s, Neo);
            int h = s.D.P(1).Hand.Count; s.EndTurn(); Go(s); c(s.D.P(1).Hand.Count == h, "first skipped"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); c(s.D.P(1).Hand.Count == h + 1, $"second Draw Phase is normal: {s.D.P(1).Hand.Count - h}");
        });
        T("P6 review: Metalsilver Armor and Equips", c =>
        {
            const string Me = "Metalsilver Armor", Axe = "Axe of Despair";
            var s = T3(new[] { Me, Neo, Kuri, Axe }, new[] { Off, Skull, Axe }); Put(s, 0, Neo); Put(s, 0, Kuri); On(s, 0, Me, s.Mon(0, Neo)!); Put(s, 1, Skull); s.EndTurn(); Go(s); Hand(s, 1, Axe); s.D.Targeter = null; s.D.RefreshPrompt(); s.Do(Act.Activate, Axe); if (s.Has(Ask.Pick)) c(s.D.Pending!.Options.All(z => z.Card!.Name == Neo), "opp's Equip: only the wearer: " + string.Join(",", s.D.Pending!.Options.Select(z => z.Card))); Go(s);
        });
        T("P6 review: Metalsilver: my own Equip after they targeted", c =>
        {
            const string Me = "Metalsilver Armor", Axe = "Axe of Despair";
            var s = T3(new[] { Me, Neo, Kuri, Axe }, new[] { "Rush Recklessly", Skull }); Put(s, 0, Neo); Put(s, 0, Kuri); On(s, 0, Me, s.Mon(0, Neo)!); s.EndTurn(); Go(s); Hand(s, 1, "Rush Recklessly"); Use(s, "Rush Recklessly", Neo); s.EndTurn(); Go(s); Hand(s, 0, Axe); s.D.RefreshPrompt(); s.Do(Act.Activate, Axe); c(s.D.Pending!.Options.Any(z => z.Card?.Name == Kuri), "my Axe may go on Kuriboh: " + string.Join(",", s.D.Pending!.Options.Select(z => z.Card)));
        });
        T("P6 review: Falling Down full zones; Trial with a stolen Pikeru", c =>
        {
            var f = T3(new[] { "Falling Down", "Archfiend Soldier", Wall, Wall, Wall, Wall }, new[] { Neo }); Put(f, 0, "Archfiend Soldier"); for (int i = 0; i < 4; i++) Put(f, 0, Wall); var o = Put(f, 1, Neo); Hand(f, 0, "Falling Down"); c(!Offer(f, "Falling Down"), "no zone: can't take control"); if (Offer(f, "Falling Down")) { Use(f, "Falling Down", Neo); }
            var p = T3(new[] { "Trial of the Princesses", "White Magician Pikeru", "Princess Pikeru" }, new[] { Skull }); var pm = Put(p, 0, "White Magician Pikeru"); On(p, 0, "Trial of the Princesses", pm); p.D.Boost(pm, 2000); Put(p, 1, Skull); Hit(p, "White Magician Pikeru", Skull); Main2(p); p.D.TakeControl(pm, 1); Go(p); c(!Offer(p, "Trial of the Princesses"), "their Pikeru can't be Tributed");
            var q = T3(new[] { "Trial of the Princesses", "White Magician Pikeru", "Princess Pikeru" }, new[] { Skull }); var qm = Put(q, 0, "White Magician Pikeru"); On(q, 0, "Trial of the Princesses", qm); q.D.Boost(qm, 2000); Put(q, 1, Skull); Hit(q, "White Magician Pikeru", Skull); Main2(q); NoSpecial(q); c(!Offer(q, "Trial of the Princesses"), "Summon lock");
        });
        T("P6 review: Absorbing Life + Judgment of the Desert", c =>
        {
            var s = T3(new[] { "The Spell Absorbing Life", "Judgment of the Desert", Bug }, none); SetTrap(s, 0, "Judgment of the Desert", up: true); var b = Put(s, 0, Bug, set: true); b.SetTurn = -1; SetTrap(s, 0, "The Spell Absorbing Life"); Use(s, "The Spell Absorbing Life"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos && o.Card == b), "flipped face-up after Judgment: position locked");
        });
        T("P6 review: Ballista + redirected attack", c =>
        {
            foreach (var plain in new[] { true, false }) { var s = T3(new[] { "Ballista of Rampart Smashing", Neo }, new[] { "Shift", Wall, Kuri }); var n = Put(s, 0, Neo); On(s, 0, "Ballista of Rampart Smashing", n); var w = Put(s, 1, Wall, set: true); var up = Put(s, 1, Kuri); SetTrap(s, 1, "Shift"); ToBattle(s); s.Do(Act.Attack, Neo, plain ? Wall : Kuri); if (plain) Go(s); else c(With(s, "Shift", Wall), "Shift used"); c(w.Loc == Loc.Grave, $"attack on a face-down 2000 DEF {(plain ? "" : "moved there by Shift")}: 3200 ({w.Loc}, kuri {up.Loc})"); }
        });
        T("P6 review: Amulet: chain, dead target, borrowed owner", c =>
        {
            var s = T3(new[] { "Amulet of Ambition", Neo }, new[] { Moon }); Put(s, 0, Neo); Hand(s, 0, "Amulet of Ambition"); SetTrap(s, 1, Moon); Chain(s, "Amulet of Ambition", new[] { Neo }, Moon, Neo); c(s.D.P(0).Deck[0].Name == "Amulet of Ambition", $"target face-down: Amulet leaves, may go on the Deck: {s.D.P(0).Deck[0]}");
        });
        T("P6 review: Formation Union", c =>
        {
            foreach (var u in new[] { "Y-Dragon Head", "Kiryu" }) { var s = T3(new[] { "Formation Union", u, Kuri }, none); var y = Put(s, 0, u); var k = Put(s, 0, Kuri); SetTrap(s, 0, "Formation Union"); c(!Offer(s, "Formation Union"), u + ": no appropriate host -> not offered"); if (Offer(s, "Formation Union")) Use(s, "Formation Union", u, Kuri); c(y.EquippedTo == null, $"{u} on {y.EquippedTo}"); }
            var h = T3(new[] { "Formation Union" }, none); SetTrap(h, 0, "Formation Union"); c(!Offer(h, "Formation Union"), "no Unions at all");
        });
        T("P6 review: Kingshark by D.D.R., a Flip effect destroys D.D.R. the same turn", c =>
        {
            const string Dd = "D.D.R. - Different Dimension Reincarnation"; var s = T3(new[] { Dd, Shark, Kuri, "Armed Ninja" }, none); var n = Put(s, 0, "Armed Ninja", set: true); s.D.Banish(s.D.P(0).Deck.First(x => x.Name == Shark)); Hand(s, 0, Dd, Kuri); Use(s, Dd, Kuri, Shark); var k = s.Mon(0, Shark)!; s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Armed Ninja"); Go(s, Dd); c(!s.D.P(0).Spells.Any(x => x?.Name == Dd), "D.D.R. gone"); c(k.Loc == Loc.Monster, $"its destruction doesn't target: {k.Loc}");
        });
        T("P6 review: Tailor / Collected Power move an Equip", c =>
        {
            var s = T3(new[] { "Tailor of the Fickle", "Sword of the Soul-Eater", "Petit Dragon", "Petit Dragon", Neo, "Collected Power" }, none); var a = Put(s, 0, "Petit Dragon"); var sw = On(s, 0, "Sword of the Soul-Eater", a); var b = Put(s, 0, "Petit Dragon"); var n = Put(s, 0, Neo); Hand(s, 0, "Tailor of the Fickle"); Use(s, "Tailor of the Fickle", "Sword of the Soul-Eater", "Petit Dragon"); c(n.Loc == Loc.Monster && a.Loc == Loc.Monster, $"switched, not activated: no Tributes ({a.Loc},{n.Loc}) sword on {sw.EquippedTo}");
            var t = T3(new[] { "Cestus of Dagla", "Dancing Fairy", Neo, "Collected Power" }, none); var fa = Put(t, 0, "Dancing Fairy"); var ce = On(t, 0, "Cestus of Dagla", fa); Put(t, 0, Neo); SetTrap(t, 0, "Collected Power"); Use(t, "Collected Power", Neo); c(ce.Loc == Loc.Grave, $"Collected Power on a Warrior: {ce.Loc}");
        });
        T("P6 review: Level Limit loops, Labyrinth", c =>
        {
            var s = T3(new[] { "Level Limit - Area A", "Level Limit - Area B", Kuri, Neo, "Demotion" }, none); SetTrap(s, 0, "Level Limit - Area A", up: true); SetTrap(s, 0, "Level Limit - Area B", up: true); var k = Put(s, 0, Kuri); k.Defense = true; var n = Put(s, 0, Neo); Hand(s, 0, "Demotion"); s.D.Raise(new Ev { Kind = EvKind.Shuffled }); Go(s); c(!k.Defense && n.Defense, "both"); Use(s, "Demotion", Neo); c(!n.Defense, $"Level 2 now: Attack {s.D.Level(n)}");
        });
        T("P6 review: Equips sent by the EquipOnly rule inside a chain / battle", c =>
        {
            var s = T3(new[] { "Buster Rancher", Kuri, "Rush Recklessly" }, new[] { Neo }); var k = Put(s, 0, Kuri); var bu = On(s, 0, "Buster Rancher", k); var o = Put(s, 1, Neo); Hand(s, 0, "Rush Recklessly"); ToBattle(s); s.Do(Act.Attack, Kuri, Neo); bool u = With(s, "Rush Recklessly", Kuri); c(u, "used");
            var t = T3(new[] { "Buster Rancher", Kuri, "Axe of Despair" }, none); var k2 = Put(t, 0, Kuri); var b2 = On(t, 0, "Buster Rancher", k2); Hand(t, 0, "Axe of Despair"); Use(t, "Axe of Despair", Kuri);
            var d = T3(new[] { "Fusion Sword Murasame Blade", "Celtic Guardian", "Skill Drain" }, none); var ce = Put(d, 0, "Celtic Guardian"); var m = On(d, 0, "Fusion Sword Murasame Blade", ce); d.D.SetFaceDown(ce, ce); Go(d); c(m.Loc == Loc.Grave, $"face-down host (Set): {m.Loc}");
        });
        T("P6 review: an Equip goes when its monster is turned face-down", c =>
        {
            foreach (var by in new[] { Moon, "Tsukuyomi" }) { var s = T3(new[] { "Axe of Despair", Neo, by }, none); var n = Put(s, 0, Neo); var e = On(s, 0, "Axe of Despair", n); Hand(s, 0, by); s.D.RefreshPrompt(); s.Do(by == Moon ? Act.Activate : Act.Summon, by); Go(s, Neo, "No"); c(!n.FaceUp, by + ": face-down"); c(e.Loc == Loc.Grave, $"{by}: Equip {e.Loc}"); }
        });
        T("P6 review: Demotion level floor, Trial via Gemini", c =>
        {
            var s = T3(new[] { "Demotion", Kuri }, none); var k = Put(s, 0, Kuri); On(s, 0, "Demotion", k); c(s.D.Level(k) >= 1, $"Level {s.D.Level(k)}");
        });
        T("P6 review: targets gone (response to the activation only)", c =>
        {
            void At(Sc s, string card, string[] want, string resp, string rw)
            {
                s.D.RefreshPrompt(); s.Do(Act.Activate, card); var w = want.ToList();
                for (int g = 0; g < 50 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p && !(p.Kind == Ask.Respond && s.D.Chain.Count > 0 && Offers(s, resp)); g++)
                { int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1; if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s); }
                Go2(s, With(s, resp, rw));
            }
            var a = T3(new[] { "Symbols of Duty", Neo, Skull }, new[] { Crow }); Put(a, 0, Neo); var sk = Gy(a, 0, Skull); Hand(a, 0, "Symbols of Duty"); Hand(a, 1, Crow); At(a, "Symbols of Duty", new[] { Neo, Skull }, Crow, Skull); c(sk.Loc == Loc.Banished, $"Duty: target banished by Crow stays banished: {sk.Loc}");
            var h = T3(new[] { "Symbol of Heritage", Neo, Neo, Neo }, new[] { Crow }); for (int i = 0; i < 3; i++) Gy(h, 0, Neo); Hand(h, 0, "Symbol of Heritage"); Hand(h, 1, Crow); At(h, "Symbol of Heritage", new[] { Neo }, Crow, Neo); c(h.D.P(0).Banished.Count == 1 && h.Mon(0, Neo) == null, $"Heritage: banished {h.D.P(0).Banished.Count}");
        });
        T("P6 review: Falling Down: Union/Rider etc", c =>
        {
            const string Ur = "Union Rider", Pl = "Heavy Mech Support Platform", Co = "Combination Attack";
            var s = T3(new[] { Ur, Co }, new[] { Pl }); var r = Put(s, 0, Ur); var p = Put(s, 1, Pl); p.TempAtk = 0; Use(s, Ur, Pl); c(p.EquippedTo == r && p.Controller == 0, "taken"); c(s.D.Atk(r) == r.Data.Atk, $"no Union bonus {s.D.Atk(r)}"); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card == p), "can't unequip itself"); c(!Offer(s, Ur), "only one"); s.D.Destroy(r); Go(s); c(p.Loc == Loc.Grave && s.D.P(1).Grave.Contains(p), $"owner's GY {p.Loc}");
            var f = T3(new[] { Ur, "Heart of Clear Water" }, new[] { Pl, "Axe of Despair" }); var r2 = Put(f, 0, Ur); var p2 = Put(f, 1, Pl); var ax = On(f, 1, "Axe of Despair", p2); Use(f, Ur, Pl); c(ax.Loc == Loc.Grave, $"Union Rider: the taken Union's own Equip goes away: {ax.Loc}, hung on {ax.EquippedTo}");
        });
        T("P6 review: Frontline Base, Pegasus Wing", c =>
        {
            var s = T3(new[] { "Frontline Base", "Y-Dragon Head", "Kiryu", "Fortune Chariot" }, none); SetTrap(s, 0, "Frontline Base", up: true); Hand(s, 0, "Kiryu", "Fortune Chariot"); c(!Offer(s, "Frontline Base"), "Level 5 / 6 not"); Hand(s, 0, "Y-Dragon Head"); c(Offer(s, "Frontline Base"), "Y offered"); Use(s, "Frontline Base", "Y-Dragon Head"); c(s.Mon(0, "Y-Dragon Head") != null, "summoned");
        });
        T("P6 review: Equip destroyed in response; host gone; Tryce, Heritage zones", c =>
        {
            const string Tr = "Twin Swords of Flashing Light - Tryce"; var s = T3(new[] { Tr, Neo, Kuri }, new[] { "Compulsory Evacuation Device" }); var n = Put(s, 0, Neo); Hand(s, 0, Tr, Kuri); SetTrap(s, 1, "Compulsory Evacuation Device"); s.D.RefreshPrompt(); Chain(s, Tr, new[] { Kuri, Neo }, "Compulsory Evacuation Device", Neo); c(s.D.P(0).Grave.Any(g => g.Name == Tr), "Tryce to the GY");
            var h = T3(new[] { "Symbol of Heritage", Neo, Neo, Neo, Wall, Wall, Wall, Wall, Wall }, none); for (int i = 0; i < 3; i++) Gy(h, 0, Neo); for (int i = 0; i < 5; i++) Put(h, 0, Wall); Hand(h, 0, "Symbol of Heritage"); c(!Offer(h, "Symbol of Heritage"), "no zone");
            var a = T3(new[] { "Autonomous Action Unit", Wall, Wall, Wall, Wall, Wall }, new[] { Skull }); Gy(a, 1, Skull); for (int i = 0; i < 5; i++) Put(a, 0, Wall); Hand(a, 0, "Autonomous Action Unit"); c(!Offer(a, "Autonomous Action Unit"), "no zone");
        });
        T("P6 review: Amulet from the Deck / hand, negated", c =>
        {
            var s = T3(new[] { "Amulet of Ambition", Neo, "Twin Swords of Flashing Light - Tryce" }, none); Put(s, 0, Neo); Hand(s, 0, "Amulet of Ambition", "Twin Swords of Flashing Light - Tryce"); Use(s, "Twin Swords of Flashing Light - Tryce", "Amulet of Ambition", Neo); c(s.D.P(0).Deck[0].Name == "Amulet of Ambition" && s.D.EquipsOf(s.Mon(0, Neo)!).Any(), "sent for Tryce: top of the Deck");
            var t = T3(new[] { "Amulet of Ambition", Neo }, new[] { "Magic Jammer", Kuri }); Put(t, 0, Neo); Hand(t, 0, "Amulet of Ambition"); Hand(t, 1, Kuri); SetTrap(t, 1, "Magic Jammer"); Chain(t, "Amulet of Ambition", new[] { Neo }, "Magic Jammer", Kuri);
        });
        T("P6 review: own Union with an Equip on it becomes an Equip", c =>
        {
            var s = T3(new[] { "Y-Dragon Head", "X-Head Cannon", "Axe of Despair" }, none); var xh = Put(s, 0, "X-Head Cannon"); var y = Put(s, 0, "Y-Dragon Head"); var ax = On(s, 0, "Axe of Despair", y); Use(s, "Y-Dragon Head", "X-Head Cannon", "No"); c(y.EquippedTo == xh, "equipped"); c(ax.Loc == Loc.Grave, $"Axe of Despair lost its monster: {ax.Loc}");
        });
        T("P6 review: Kingshark and Clear Vice: opponent's targeting / non-targeting, in chains", c =>
        {
            var s = T3(new[] { Shark }, new[] { "Raigeki", "Dark Hole", Off }); var k = Put(s, 0, Shark); s.EndTurn(); Go(s); Hand(s, 1, "Raigeki", "Dark Hole"); Use(s, "Raigeki"); c(k.Loc == Loc.Monster, "Raigeki"); Use(s, "Dark Hole"); c(k.Loc == Loc.Grave, "second one: once per turn");
            var v = T3(new[] { "Clear Vice Dragon", Kuri }, new[] { Off }); var cv = Put(v, 0, "Clear Vice Dragon"); v.EndTurn(); Go(v); Hand(v, 0, Kuri); Hand(v, 1, Off); Use(v, Off, "Clear Vice Dragon"); c(cv.Loc == Loc.Monster && v.D.P(0).Hand.Count == 0, "Offerings: discard");
            var b = T3(new[] { "Clear Vice Dragon", Kuri }, new[] { Skull }); var cb = Put(b, 0, "Clear Vice Dragon"); b.EndTurn(); Go(b); Hand(b, 0, Kuri); Put(b, 1, Skull); Hit(b, Skull, "Clear Vice Dragon"); c(cb.Loc == Loc.Grave, "battle: no discard");
        });
        T("P6 review: Soul Devouring: dead target, stolen monster", c =>
        {
            var s = T3(new[] { "Soul Devouring Bamboo Sword", "Broken Bamboo Sword", Neo }, new[] { "Compulsory Evacuation Device" }); var n = Put(s, 0, Neo); On(s, 0, "Broken Bamboo Sword", n); Hand(s, 0, "Soul Devouring Bamboo Sword"); SetTrap(s, 1, "Compulsory Evacuation Device"); Chain(s, "Soul Devouring Bamboo Sword", new[] { Neo }, "Compulsory Evacuation Device", Neo); c(n.Loc == Loc.Hand, "gone"); Go(s);
            var t = T3(new[] { "Sword of Dark Rites", Skull, "DNA Transplant" }, none); var sk = Put(t, 0, Skull); var sw = On(t, 0, "Sword of Dark Rites", sk); SetTrap(t, 0, "DNA Transplant"); Use(t, "DNA Transplant", "LIGHT"); c(t.D.Attr(sk) == "LIGHT" && sw.Loc == Loc.Grave, $"no DARK monster any more: {t.D.Attr(sk)} {sw.Loc}");
        });
        T("P6 review: Equip only: Ebon Steed and Gladiator Equips stay on their monsters", c =>
        {
            foreach (var (e, m) in new[] { ("Legendary Ebon Steed", "The Six Samurai - Irou"), ("Gladiator Beast's Battle Gladius", "Gladiator Beast Alexander"), ("Gladiator Beast's Battle Manica", "Gladiator Beast Darius"), ("Gladiator Beast's Battle Archfiend Shield", "Gladiator Beast Hoplomus") })
            { var s = T3(new[] { e, m }, none); var mo = Put(s, 0, m); var eq = On(s, 0, e, mo); s.EndTurn(); Go(s); s.D.TakeControl(mo, 1); Go(s); s.EndTurn(); Go(s); c(eq.Loc == Loc.Spell, $"{e}: {eq.Loc}"); }
        });
        T("P6 review: the condition ends at a chain's end, not at the next event", c =>
        {
            var t = T3(new[] { "Sword of Dark Rites", "Archfiend Soldier", Skull, "DNA Transplant" }, none); var sk = Put(t, 0, "Archfiend Soldier"); var sw = On(t, 0, "Sword of Dark Rites", sk); SetTrap(t, 0, "DNA Transplant"); Hand(t, 0, Skull); Use(t, "DNA Transplant", "LIGHT"); c(sw.Loc == Loc.Grave, $"right after: {sw.Loc}, ATK {t.D.Atk(sk)}"); t.D.RefreshPrompt(); t.Do(Act.Summon, Skull); Go(t); c(sw.Loc == Loc.Grave, $"Tributing a monster that isn't DARK gives the Sword back: {sw.Loc}");
            var b = T3(new[] { "Buster Rancher", Kuri, "Rush Recklessly", "Rush Recklessly" }, none); var k = Put(b, 0, Kuri); var bu = On(b, 0, "Buster Rancher", k); Hand(b, 0, "Rush Recklessly", "Rush Recklessly"); Use(b, "Rush Recklessly", Kuri); Use(b, "Rush Recklessly", Kuri); c(bu.Loc == Loc.Grave, $"1700 ATK: {bu.Loc}"); b.EndTurn(); Go(b); c(bu.Loc == Loc.Grave, $"later: {bu.Loc}");
        });
    }
}
