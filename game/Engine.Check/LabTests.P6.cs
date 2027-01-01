using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 6: every card of the groups "Equip Spells" and "Position change" against its text, plus "Equip only to ..."
/// as a lasting condition.
static partial class LabTests
{
    static void Patch6(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Moon = "Book of Moon", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Neo = "Neo the Magic Swordsman", Fairy = "Dancing Fairy",
            Bug = "Man-Eater Bug", Off = "Offerings to the Doomed", Heart = "Change of Heart", Dna = "DNA Surgery", War = "Celtic Guardian", Shark = "Abyssal Kingshark";
        string[] none = Array.Empty<string>();
        void Is(Action<bool, string> c, Sc s, Card m, int atk, int def, string what) => c(Stat(s, m, atk, def), $"{what}: {m.Name} {s.D.Atk(m)}/{s.D.Def(m)}, want {atk}/{def}");
        Card On(Sc s, int p, string eq, Card m) { var e = SetTrap(s, p, eq, up: true); s.D.Equip(e, m); Go(s); s.D.RefreshPrompt(); return e; }
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(x => x.Name == n);

        T("P6 equips: who may wear them, and what they add", c =>
        {
            foreach (var (eq, good, bad, atk) in new[] { ("Cestus of Dagla", Fairy, Neo, 500), ("Fusion Sword Murasame Blade", War, Fairy, 800), ("Sword of Dark Rites", Skull, Neo, 400), ("Amulet of Ambition", Neo, Kuri, 0), ("Cyclone Blade", "Destiny HERO - Doom Lord", Neo, 0),
                ("Buster Rancher", Kuri, Neo, 0), ("Trial of the Princesses", "White Magician Pikeru", Neo, 800), ("Legendary Black Belt", "Monk Fighter", Neo, 0), ("Broken Bamboo Sword", Neo, "", 0), ("Shooting Star Bow - Ceal", Neo, "", -1000), ("Synchro Boost", Neo, "", 500), ("Demotion", Neo, "", 0) })
            {
                var s = T3(new[] { eq, good, bad == "" ? Pot : bad }, none); if (bad != "") { Put(s, 0, bad); Hand(s, 0, eq); c(!Offer(s, eq), $"{eq} not on {bad}"); } else Hand(s, 0, eq); var m = Put(s, 0, good); int a = s.D.Atk(m); c(Offer(s, eq), $"{eq} on {good}"); if (!Acts(s, eq)) continue; Use(s, eq, good); c(s.D.EquipsOf(m).Any(e => e.Name == eq), eq + " equipped"); c(s.D.Atk(m) == Math.Max(0, a + atk), $"{eq}: {s.D.Atk(m)}, want {a + atk}");
                if (eq == "Synchro Boost") c(s.D.Level(m) == 5, "Level +1"); if (eq == "Demotion") c(s.D.Level(m) == 2, "Level -2");
            }
        });
        T("P6 \"Equip only to\" has to stay true", c =>
        {
            foreach (var (eq, mon) in new[] { ("Cestus of Dagla", Fairy), ("Fusion Sword Murasame Blade", War) })
            {
                var s = T3(new[] { eq, mon, Dna }, none); var m = Put(s, 0, mon); var e = On(s, 0, eq, m); c(e.Loc == Loc.Spell, eq + " on it"); var d = SetTrap(s, 0, Dna); s.D.RefreshPrompt(); s.Do(Act.Activate, Dna); Go(s); s.EndTurn(); Go(s); c(e.Loc == Loc.Grave, $"{eq}: destroyed when the Type changes ({s.D.Race(m)})");
            }
            var a = T3(new[] { "Amulet of Ambition", "Goggle Golem", Pot }, none); var g = Put(a, 0, "Goggle Golem"); var am = On(a, 0, "Amulet of Ambition", g); c(am.Loc == Loc.Spell, "a Gemini monster is a Normal Monster"); a.D.RefreshPrompt(); a.Do(Act.Summon, "Goggle Golem"); Go(a); c(am.Loc != Loc.Spell, "Gemini Summoned: an Effect Monster");
            var n = T3(new[] { "Nitro Unit" }, new[] { Neo }); var o = Put(n, 1, Neo); var nu = On(n, 0, "Nitro Unit", o); c(nu.Loc == Loc.Spell, "Nitro Unit on theirs"); n.D.TakeControl(o, 0); Go(n); c(nu.Loc == Loc.Grave, "not once you control it");
            var f = T3(new[] { "Falling Down", "Vilepawn Archfiend" }, new[] { Neo }); Put(f, 0, "Vilepawn Archfiend"); var t = Put(f, 1, Neo); Hand(f, 0, "Falling Down"); Use(f, "Falling Down", Neo); c(t.Controller == 0 && f.D.EquipsOf(t).Any(), "Falling Down stays on the monster it took");
            var k = T3(new[] { "Shooting Star Bow - Ceal", Neo }, none); var kn = Put(k, 0, Neo); var kb = On(k, 0, "Shooting Star Bow - Ceal", kn); k.D.TakeControl(kn, 1); Go(k); c(kb.Loc == Loc.Spell, "no condition: stays");
        });
        T("P6 Amulet of Ambition, Buster Rancher, Ballista of Rampart Smashing", c =>
        {
            const string Am = "Amulet of Ambition", Bu = "Buster Rancher", Ba = "Ballista of Rampart Smashing";
            var s = T3(new[] { Am, Neo }, new[] { Skull }); var m = Put(s, 0, Neo); var e = On(s, 0, Am, m); Put(s, 1, Skull); Hit(s, Neo, Skull); c(m.Loc == Loc.Monster && Lp(s, 1) == 7800, $"2 Levels higher: +1000 for the calculation ({Lp(s, 1)})"); c(s.D.Atk(m) == 1700, "then back");
            var u = T3(new[] { Am, Neo, Mst }, none); var um = Put(u, 0, Neo); var ue = On(u, 0, Am, um); Hand(u, 0, Mst); Use(u, Mst, Am); c(ue.Loc == Loc.Deck && u.D.P(0).Deck[0] == ue, $"back on top of the Deck: {ue.Loc}");
            var h = T3(new[] { Am, "Dust Tornado", Off, Neo, Neo }, none); Hand(h, 0, Am); var he = h.D.P(0).Hand.First(x => x.Name == Am); h.D.Discard(0, new[] { he }, null!); c(he.Loc == Loc.Grave || he.Loc == Loc.Deck, "sent from the hand");
            var b = T3(new[] { Bu, Kuri }, new[] { Skull }); var k = Put(b, 0, Kuri); On(b, 0, Bu, k); Put(b, 1, Skull); Hit(b, Kuri, Skull); c(Lp(b, 1) == 7700, $"300 + 2500 against 2500: {Lp(b, 1)}");
            var b2 = T3(new[] { Bu, Kuri }, new[] { Neo }); var k2 = Put(b2, 0, Kuri); On(b2, 0, Bu, k2); Put(b2, 1, Neo); Hit(b2, Kuri, Neo); c(k2.Loc == Loc.Grave, "not against 1700");
            var r = T3(new[] { Ba, Neo }, new[] { Wall, Wall }); var n = Put(r, 0, Neo); On(r, 0, Ba, n); var w = Put(r, 1, Wall, set: true); Hit(r, Neo, Wall); c(w.Loc == Loc.Grave, "face-down 2000 DEF: 3200");
            var r2 = T3(new[] { Ba, Neo, "Twin Swords of Flashing Light - Tryce" }, new[] { Wall, Wall }); var n2 = Put(r2, 0, Neo); On(r2, 0, Ba, n2); On(r2, 0, "Twin Swords of Flashing Light - Tryce", n2); var w1 = Put(r2, 1, Wall, set: true); Hit(r2, Neo, Wall); c(w1.Loc == Loc.Grave, "first attack, face-down"); var w2 = Put(r2, 1, Wall); w2.Defense = true; Hit(r2, Neo, Wall); c(w2.Loc == Loc.Monster, "second attack, face-up: no bonus");
        });
        T("P6 Autonomous Action Unit, D.D.R., Symbols of Duty, Symbol of Heritage", c =>
        {
            const string Au = "Autonomous Action Unit", Dd = "D.D.R. - Different Dimension Reincarnation", Du = "Symbols of Duty", He = "Symbol of Heritage";
            var a = T3(new[] { Au, Mst }, new[] { Skull }); Hand(a, 0, Au, Mst); c(!Offer(a, Au), "their GY is empty"); Gy(a, 1, Skull); Use(a, Au, Skull); var m = a.Mon(0, Skull); c(m is { Defense: false } && Lp(a, 0) == 6500 && a.D.EquipsOf(m).Any(), $"on your side in Attack Position: {Lp(a, 0)}"); Use(a, Mst, Au); c(a.D.P(1).Grave.Any(x => x.Name == Skull), "MST: destroyed too");
            var d = T3(new[] { Dd, Skull, Kuri, Mst }, none); d.D.Banish(d.D.P(0).Deck.First(x => x.Name == Skull)); Hand(d, 0, Dd); c(!Offer(d, Dd), "no card to discard"); Hand(d, 0, Dd, Kuri); Use(d, Dd, Kuri, Skull); var dm = d.Mon(0, Skull); c(dm is { Defense: false } && d.D.P(0).Grave.Any(x => x.Name == Kuri), "discard, Special Summon"); d.D.Destroy(d.D.P(0).Spells.First(x => x?.Name == Dd)!); Go(d); c(dm!.Loc == Loc.Grave, "leaves: monster destroyed");
            var s = T3(new[] { Du, Neo, Neo, Neo, Neo, Neo }, new[] { Skull }); for (int i = 0; i < 5; i++) Put(s, 0, Neo); Gy(s, 1, Skull); Hand(s, 0, Du); c(Offer(s, Du), "5 monsters: the one sent frees a zone"); if (Acts(s, Du)) { Use(s, Du, Neo, Skull); c(s.Mon(0, Skull) != null && s.D.P(0).MonstersOnField.Count() == 5, "their monster on your side"); }
            var s2 = T3(new[] { Du, Neo }, none); var self = Put(s2, 0, Neo); Hand(s2, 0, Du); c(Offer(s2, Du), "both GYs empty: the one sent can be the target"); if (Acts(s2, Du)) { Use(s2, Du, Neo, Neo); c(self.Loc == Loc.Monster && s2.D.EquipsOf(self).Any(), "back with the Equip"); }
            var s3 = T3(new[] { Du, Kuri }, new[] { Skull }); Put(s3, 0, Kuri); Gy(s3, 1, Skull); Hand(s3, 0, Du); c(!Offer(s3, Du), "no Normal Monster to send");
            var h = T3(new[] { He, Neo, Neo, Neo, Mst, Mst }, none); Gy(h, 0, Neo); Gy(h, 0, Neo); Hand(h, 0, He); c(!Offer(h, He), "2 of a name"); Gy(h, 0, Neo); Use(h, He, Neo); var hm = h.Mon(0, Neo); c(hm != null && h.D.EquipsOf(hm).Any(), "3: one comes back"); h.D.ToHand(h.D.EquipsOf(hm!).First(), null); Go(h); c(hm!.Loc == Loc.Monster, "returned to the hand: not destroyed"); Hand(h, 0, Mst);
            var hx = T3(new[] { He, Neo, Neo, Neo }, new[] { "D.D. Crow" }); for (int i = 0; i < 3; i++) Gy(hx, 0, Neo); Hand(hx, 0, He); Hand(hx, 1, "D.D. Crow"); int targeted = 0; hx.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Card!.Name == He) targeted = e.Link!.X.T.Count; }; Use(hx, He, Neo); c(targeted == 1, "selected when it is activated");
        });
        T("P6 Cestus of Dagla, Cyclone Blade, Legendary Black Belt, Nitro Unit, Shooting Star Bow, Tryce", c =>
        {
            const string Ce = "Cestus of Dagla", Cy = "Cyclone Blade", Be = "Legendary Black Belt", Ni = "Nitro Unit", Bow = "Shooting Star Bow - Ceal", Tr = "Twin Swords of Flashing Light - Tryce", Doom = "Destiny HERO - Doom Lord";
            var a = T3(new[] { Ce, Fairy }, none); On(a, 0, Ce, Put(a, 0, Fairy)); Direct(a, Fairy); c(Lp(a, 0) == 10200 && Lp(a, 1) == 5800, $"gains the 2200: {Lp(a, 0)}");
            var b = T3(new[] { Cy, Doom }, new[] { Mst }); On(b, 0, Cy, Put(b, 0, Doom)); var t = SetTrap(b, 1, Mst); Direct(b, Doom, Mst); c(t.Loc == Loc.Grave, "attacked: 1 Spell/Trap destroyed");
            var b2 = T3(new[] { Cy, Doom }, none); var cy = On(b2, 0, Cy, Put(b2, 0, Doom)); Direct(b2, Doom); c(cy.Loc == Loc.Grave, "only itself there: it has to target itself");
            var b3 = T3(new[] { Cy, Doom }, new[] { Skull, Mst }); On(b3, 0, Cy, Put(b3, 0, Doom)); var t3 = SetTrap(b3, 1, Mst); Put(b3, 1, Skull); b3.EndTurn(); Go(b3); t3 = b3.D.P(1).Spells.First(x => x != null)!; Hit(b3, Skull, Doom); c(t3.Loc == Loc.Spell, "attacked by a monster: nothing");
            var d = T3(new[] { Be, "Monk Fighter" }, new[] { Kuri }); On(d, 0, Be, Put(d, 0, "Monk Fighter")); Put(d, 1, Kuri); Hit(d, "Monk Fighter", Kuri); c(Lp(d, 1) == 8000 - 1000 - 200, $"DEF 200 more: {Lp(d, 1)}");
            var e = T3(new[] { Ni, Skull }, new[] { Neo }); Put(e, 0, Skull); On(e, 0, Ni, Put(e, 1, Neo)); Hit(e, Skull, Neo); c(Lp(e, 1) == 8000 - 800 - 1700, $"its 1700 ATK: {Lp(e, 1)}");
            var e2 = T3(new[] { Ni, Off }, new[] { Neo }); On(e2, 0, Ni, Put(e2, 1, Neo)); Hand(e2, 0, Off); Use(e2, Off, Neo); c(Lp(e2, 1) == 8000, "not by an effect");
            var f = T3(new[] { Bow, Neo }, new[] { Skull }); On(f, 0, Bow, Put(f, 0, Neo)); Put(f, 1, Skull); c(CanDirect(f, Neo), "past their monster"); Direct(f, Neo); c(Lp(f, 1) == 7300, $"700: {Lp(f, 1)}");
            var g = T3(new[] { Tr, Neo, "Night Assailant", Bug }, none); var gm = Put(g, 0, Neo); Hand(g, 0, Tr); c(!Offer(g, Tr), "no card to send"); Hand(g, 0, Tr, "Night Assailant"); int disc = 0; g.D.OnEvent += ev => { if (ev.Kind == EvKind.Discarded) disc++; }; Use(g, Tr, "Night Assailant", Neo); c(g.D.P(0).Grave.Any(x => x.Name == "Night Assailant") && disc == 0, $"sent to the GY, not discarded ({disc})"); c(g.D.Atk(gm) == 1200, $"{g.D.Atk(gm)}"); Direct(g, Neo); Direct(g, Neo); c(Lp(g, 1) == 5600 && !CanHit(g, Neo), $"2 attacks: {Lp(g, 1)}");
        });
        T("P6 Combination Attack, Falling Down, Flint Missile", c =>
        {
            const string Co = "Combination Attack", Fa = "Falling Down", Fm = "Flint Missile", Y = "Y-Dragon Head", X = "X-Head Cannon", Arch = "Archfiend Soldier";
            var s = T3(new[] { Co, X, Y }, none); var x1 = Put(s, 0, X); var y = Put(s, 0, Y); s.D.RefreshPrompt(); if (Acts(s, Y)) Use(s, Y, X); c(y.EquippedTo == x1, "Union equipped"); Hand(s, 0, Co); c(!Offer(s, Co), "Main Phase: no"); Direct(s, X); s.D.RefreshPrompt(); c(Offers(s, Co), "after the attack"); if (Offers(s, Co)) { s.Do(Act.Activate, Co); Go(s); c(y.Loc == Loc.Monster && CanHit(s, X) && CanHit(s, Y), "the Union is back, both may attack"); }
            var r = T3(new[] { Co, "Relinquished", Neo }, none); var re = Put(r, 0, Neo); var fake = Put(r, 0, "Relinquished"); fake.ResetFieldState(); r.D.Place(fake, 0, Loc.Spell); fake.FaceUp = true; fake.EquippedTo = re; Hand(r, 0, Co); Direct(r, Neo); r.D.RefreshPrompt(); c(!Offers(r, Co), "a monster that is no Union");
            var f = T3(new[] { Fa, Arch, Off }, new[] { Neo }); var ar = Put(f, 0, Arch); var n = Put(f, 1, Neo); Hand(f, 0, Fa); Use(f, Fa, Neo); c(n.Controller == 0, "taken"); f.EndTurn(); Go(f); c(Lp(f, 0) == 7200, $"800 in their Standby Phase: {Lp(f, 0)}"); f.EndTurn(); Go(f); c(Lp(f, 0) == 7200, $"not in yours: {Lp(f, 0)}, {n.Controller}"); f.D.Destroy(ar); Go(f); c(n.Controller == 1 && !f.D.P(0).SpellsOnField().Any(), "no Archfiend: destroyed, monster back");
            var m = T3(new[] { Fm, "Flint" }, new[] { Neo, Skull }); var o = Put(m, 1, Neo); Put(m, 1, Skull); Hand(m, 0, Fm); c(!Offer(m, Fm), "nothing wears Flint"); var fl = SetTrap(m, 0, "Flint", up: true); fl.EquippedTo = o; m.D.RefreshPrompt(); Use(m, Fm, Neo, Skull); c(o.Loc == Loc.Grave && !m.D.P(0).Grave.Any(z => z.Name == Fm) && m.D.P(0).Deck.Any(z => z.Name == Fm), "destroyed, Missile back in the Deck");
        });
        T("P6 Fusion Sword Murasame Blade, Heart of Clear Water, Metalsilver Armor, Smoke Grenade, Phalanx Pike", c =>
        {
            const string Mu = "Fusion Sword Murasame Blade", Hw = "Heart of Clear Water", Me = "Metalsilver Armor", Sm = "Smoke Grenade of the Thief", Pi = "Phalanx Pike";
            var a = T3(new[] { Mu, War, Mst }, none); var e = On(a, 0, Mu, Put(a, 0, War)); Hand(a, 0, Mst); Use(a, Mst, Mu); c(e.Loc == Loc.Spell, "MST does nothing"); a.D.Destroy(a.Mon(0, War)!); Go(a); c(e.Loc == Loc.Grave, "goes with its monster");
            var h = T3(new[] { Hw, Kuri, Off, "Raigeki" }, new[] { Skull }); var k = Put(h, 0, Kuri); var hw = On(h, 0, Hw, k); Hand(h, 0, Off); Use(h, Off, Kuri); c(k.Loc == Loc.Monster, "not by a card that targets it"); Put(h, 1, Skull); Hit(h, Kuri, Skull); c(k.Loc == Loc.Monster && Lp(h, 0) == 5800, $"not in battle, damage counts: {Lp(h, 0)}"); h.D.Boost(k, 1000); h.D.RefreshPrompt(); h.EndTurn(); Go(h); c(hw.Loc == Loc.Grave, "1300 ATK: the Heart is destroyed");
            var h2 = T3(new[] { Hw, Kuri }, new[] { "Dark Hole" }); var k2 = Put(h2, 0, Kuri); On(h2, 0, Hw, k2); h2.EndTurn(); Go(h2); Hand(h2, 1, "Dark Hole"); Use(h2, "Dark Hole"); c(k2.Loc == Loc.Grave, "Dark Hole doesn't target");
            var m = T3(new[] { Me, Neo, Kuri }, new[] { Off, Skull }); var n = Put(m, 0, Neo); var ku = Put(m, 0, Kuri); On(m, 0, Me, n); m.EndTurn(); Go(m); Hand(m, 1, Off); m.D.RefreshPrompt(); m.Do(Act.Activate, Off); if (m.Has(Ask.Pick)) c(m.D.Pending!.Options.All(z => z.Card == n), "only the monster that wears it"); Go(m); c(n.Loc == Loc.Grave && ku.Loc == Loc.Monster, "Offerings had to take it");
            var g = T3(new[] { Sm, Neo, Mst, Off }, new[] { Pot, Skull }); On(g, 0, Sm, Put(g, 0, Neo)); Hand(g, 1, Pot, Skull); Hand(g, 0, Mst); Use(g, Mst, Sm, Pot); c(!InHand(g, 1, Pot) && InHand(g, 1, Skull), "you choose the discard"); var g2 = T3(new[] { Sm, Neo, Off }, new[] { Pot }); On(g2, 0, Sm, Put(g2, 0, Neo)); Hand(g2, 1, Pot); Hand(g2, 0, Off); Use(g2, Off, Neo); c(InHand(g2, 1, Pot), "its monster destroyed: no effect");
            var p = T3(new[] { Pi, Neo, Neo, Neo }, new[] { Neo }); var pn = Put(p, 0, Neo); On(p, 0, Pi, pn); Is(c, p, pn, 1700, 1000, "none in a GY"); Gy(p, 0, Neo); Gy(p, 1, Neo); Is(c, p, pn, 3500, 1000, "1 in each GY");
        });
        T("P6 Ribbon of Rebirth, Sword of Dark Rites, Sword of the Soul-Eater, Soul Devouring Bamboo Sword, Trial of the Princesses", c =>
        {
            const string Ri = "Ribbon of Rebirth", Da = "Sword of Dark Rites", So = "Sword of the Soul-Eater", De = "Soul Devouring Bamboo Sword", Br = "Broken Bamboo Sword", Tr = "Trial of the Princesses", Pk = "White Magician Pikeru";
            var a = T3(new[] { Ri, Skull }, new[] { Neo }); Put(a, 0, Skull); var n = Put(a, 1, Neo); On(a, 0, Ri, n); Hit(a, Skull, Neo); c(n.Loc == Loc.Grave, "destroyed by battle"); a.EndTurn(); Go(a); c(n.Loc == Loc.Monster && n.Controller == 0, "End Phase: on your side");
            var a2 = T3(new[] { Ri, Off }, new[] { Neo }); var n2 = Put(a2, 1, Neo); On(a2, 0, Ri, n2); Hand(a2, 0, Off); Use(a2, Off, Neo); a2.EndTurn(); Go(a2); c(n2.Loc == Loc.Grave, "not by an effect");
            var b = T3(new[] { Da, "Archfiend Soldier", Skull, Off }, none); var df = Put(b, 0, "Archfiend Soldier"); On(b, 0, Da, df); Hand(b, 0, Skull); b.D.RefreshPrompt(); b.Do(Act.Summon, Skull); Go(b); c(InHand(b, 0, Da), "Tributed: back to the hand"); var b2 = T3(new[] { Da, Skull, Off }, none); On(b2, 0, Da, Put(b2, 0, Skull)); Hand(b2, 0, Off); Use(b2, Off, Skull); c(!InHand(b2, 0, Da), "destroyed: not");
            var d = T3(new[] { So, Wall, Neo, Skull, Kuri, "Scapegoat" }, new[] { Wall }); var w = Put(d, 0, Wall); Put(d, 0, Neo); Put(d, 0, Skull); var ku = Put(d, 0, Kuri); Put(d, 1, Wall); Hand(d, 0, So); Use(d, So, Wall); Is(c, d, w, 3300, 2000, "2 Normal Monsters"); c(ku.Loc == Loc.Monster && d.Mon(0, Neo) == null && d.Mon(0, Skull) == null && d.D.EquipsOf(w).Any(), "only Normal Monsters Tributed");
            var f = T3(new[] { De, Br, Neo }, none); var fn = Put(f, 0, Neo); Hand(f, 0, De); c(!Offer(f, De), "no Bamboo Sword"); On(f, 0, Br, fn); Use(f, De, Neo); var de = f.D.P(0).Spells.First(x => x?.Name == De)!; Direct(f, Neo); int hand = f.D.P(1).Hand.Count; f.EndTurn(); Go(f); c(f.D.P(1).Hand.Count == hand, "they skip the draw"); f.EndTurn(); Go(f); c(de.Loc == Loc.Spell, "first Standby Phase"); int h2 = f.D.P(1).Hand.Count; f.EndTurn(); Go(f); c(f.D.P(1).Hand.Count == h2 + 1, "one Draw Phase only"); f.EndTurn(); Go(f); c(de.Loc == Loc.Grave, "second Standby Phase: destroyed");
            var p = T3(new[] { Tr, Pk, "Princess Pikeru" }, new[] { Skull, Kuri }); var pm = Put(p, 0, Pk); On(p, 0, Tr, pm); p.D.Boost(pm, 2000); var sk = Put(p, 1, Skull); c(!Offer(p, Tr), "nothing destroyed yet"); Hit(p, Pk, Skull); c(sk.Loc == Loc.Grave, "Level 6 destroyed"); Main2(p); c(Acts(p, Tr), "Main Phase 2: offered"); if (Acts(p, Tr)) { Use(p, Tr); c(p.Mon(0, "Princess Pikeru") != null && pm.Loc == Loc.Grave && !p.D.P(0).SpellsOnField().Any(), "Princess Pikeru"); }
        });
        T("P6 Abyssal Kingshark, Union Monsters whose text doesn't say so", c =>
        {
            var s = T3(new[] { Off, "Dark Hole", Shark }, none); var k = Put(s, 0, Shark); Hand(s, 0, "Dark Hole", Off); Use(s, "Dark Hole"); c(k.Loc == Loc.Monster, "saved from an effect that doesn't target it"); var s2 = T3(new[] { Off, Shark }, none); var k2 = Put(s2, 0, Shark); Hand(s2, 0, Off); Use(s2, Off, Shark); c(k2.Loc == Loc.Grave, "not from one that does");
            var v = T3(new[] { "Clear Vice Dragon", Pot }, new[] { "Raigeki" }); var cv = Put(v, 0, "Clear Vice Dragon"); v.EndTurn(); Go(v); Hand(v, 0, Pot); Hand(v, 1, "Raigeki"); Use(v, "Raigeki"); c(cv.Loc == Loc.Monster && v.D.P(0).Hand.Count == 0, "Clear Vice Dragon: a discard instead of their Raigeki");
            var r = T3(new[] { "Union Rider" }, new[] { "Y-Dragon Head" }); var ri = Put(r, 0, "Union Rider"); var y = Put(r, 1, "Y-Dragon Head"); c(Offer(r, "Union Rider"), "Union Rider takes Y-Dragon Head"); if (Acts(r, "Union Rider")) { Use(r, "Union Rider", "Y-Dragon Head"); c(y.EquippedTo == ri, "equipped"); }
        });
        T("P6 Canyon, Strike Slash", c =>
        {
            var s = T3(new[] { Neo, "Canyon" }, new[] { Wall }); SetTrap(s, 0, "Canyon", up: true); Put(s, 0, Neo); var w = Put(s, 1, Wall); w.Defense = true; Hit(s, Neo, Wall); c(Lp(s, 0) == 7400, $"300 doubled: {Lp(s, 0)}"); w.Defense = false;
            var t = T3(new[] { Kuri, "Canyon" }, new[] { Wall }); SetTrap(t, 0, "Canyon", up: true); Put(t, 0, Kuri); Put(t, 1, Wall); Hit(t, Kuri, Wall); c(Lp(t, 0) == 7000, $"Attack Position: {Lp(t, 0)}");
            var u = T3(new[] { Neo, "Strike Slash" }, new[] { Wall }); var n = Put(u, 0, Neo); var uw = Put(u, 1, Wall); uw.Defense = true; SetTrap(u, 0, "Strike Slash"); ToBattle(u); u.Do(Act.Attack, Neo); c(With(u, "Strike Slash"), "on your attack"); c(uw.Loc == Loc.Grave && Lp(u, 1) == 7600, $"2400 pierces 2000: {Lp(u, 1)}"); c(u.D.Atk(n) == 2400, "until the End Phase"); u.EndTurn(); Go(u); c(u.D.Atk(n) == 1700, "over");
        });
        T("P6 Desert Sunlight, The Spell Absorbing Life, Ready for Intercepting", c =>
        {
            const string Su = "Desert Sunlight", Ab = "The Spell Absorbing Life", Rd = "Ready for Intercepting";
            var s = T3(new[] { Su, Neo, Bug }, new[] { Skull, Kuri }); var n = Put(s, 0, Neo); var b = Put(s, 0, Bug, set: true); var o = Put(s, 1, Skull); SetTrap(s, 0, Su); s.D.RefreshPrompt(); Use(s, Su, Skull); c(n.Defense && b is { FaceUp: true, Defense: true }, "yours to face-up Defense Position"); c(!o.Defense, "not theirs"); c(o.Loc == Loc.Grave, "the Flip effect works");
            var a = T3(new[] { Ab, Bug, Neo, Kuri }, new[] { Skull, Bug }); var ab = Put(a, 0, Bug, set: true); var th = Put(a, 1, Bug, set: true); var ne = Put(a, 0, Neo); SetTrap(a, 0, Ab); Use(a, Ab); c(ab is { FaceUp: true, Defense: true } && th is { FaceUp: true, Defense: true }, "face-up, still in Defense Position"); c(ne.Loc == Loc.Monster && Lp(a, 0) == 8800, $"no Flip effects, 400 for each of 2 Effect Monsters: {Lp(a, 0)}");
            var r = T3(new[] { Rd, Neo }, new[] { Wall }); var rn = Put(r, 0, Neo); Put(r, 1, Wall); SetTrap(r, 0, Rd); Use(r, Rd, Neo); c(rn is { FaceUp: false, Defense: true }, "face-down"); var r2 = T3(new[] { Rd }, new[] { Wall }); Put(r2, 1, Wall); SetTrap(r2, 0, Rd); c(!Offer(r2, Rd), "a Rock can't be chosen");
        });
        T("P6 Judgment of the Desert, Labyrinth of Nightmare, Level Limit - Area A and B", c =>
        {
            const string Ju = "Judgment of the Desert", La = "Labyrinth of Nightmare", A = "Level Limit - Area A", B2 = "Level Limit - Area B";
            bool Turnable(Sc s, string n) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos && o.Card?.Name == n); }
            var s = T3(new[] { Ju, Kuri, Neo }, none); SetTrap(s, 0, Ju, up: true); var k = Put(s, 0, Kuri, set: true); k.SetTurn = -1; Put(s, 0, Neo); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Kuri); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); c(!Turnable(s, Kuri) && Turnable(s, Neo), "the flipped one is stuck, the other isn't"); s.D.ChangePosition(k, true); c(k.Defense, "an effect still can"); s.D.Destroy(s.D.P(0).Spells.First(x => x?.Name == Ju)!); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); c(Turnable(s, Kuri), "free when the Trap is gone");
            var l = T3(new[] { La, Neo }, new[] { Skull }); SetTrap(l, 0, La, up: true); var n = Put(l, 0, Neo); var o = Put(l, 1, Skull); l.EndTurn(); Go(l); c(n.Defense && !o.Defense, "your End Phase: yours"); l.EndTurn(); Go(l); c(n.Defense && o.Defense, "their End Phase: theirs");
            var a = T3(new[] { A, Kuri, Neo }, none); var ak = Put(a, 0, Kuri); ak.Defense = true; var an = Put(a, 0, Neo); an.Defense = true; SetTrap(a, 0, A); Use(a, A); c(!ak.Defense && an.Defense, "Level 3 or lower to Attack Position");
            var b = T3(new[] { B2, Kuri, Neo, "Demotion" }, new[] { Skull }); var bk = Put(b, 0, Kuri); var bn = Put(b, 0, Neo); var bs = Put(b, 1, Skull); Hand(b, 0, B2); Use(b, B2); c(!bk.Defense && bn.Defense && bs.Defense, "Level 4 or higher to Defense Position, both sides");
        });
        T("P6 Senri Eye, Shifting Shadows", c =>
        {
            const string Se = "Senri Eye", Sh = "Shifting Shadows";
            var s = T3(new[] { Se }, none); SetTrap(s, 0, Se, up: true); var seen = new List<(int p, int n)>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed) seen.Add((e.Player, e.Cards!.Count)); }; s.EndTurn(); Go(s); c(seen.Count == 0 && Lp(s, 0) == 8000, "not in their Standby Phase"); var top = s.D.P(1).Deck[0]; s.EndTurn(); Go(s); c(Lp(s, 0) == 7900 && seen.Count == 1 && seen[0] == (0, 1) && s.D.P(1).Deck[0] == top, $"100 LP, only you see 1 card: {Lp(s, 0)}");
            var t = T3(new[] { Sh, Bug, Kuri, Neo }, none); SetTrap(t, 0, Sh, up: true); Put(t, 0, Bug, set: true); c(!Offer(t, Sh), "1 face-down monster"); Put(t, 0, Kuri, set: true); var up = Put(t, 0, Neo); int z = up.Zone; c(Offer(t, Sh), "2"); Use(t, Sh); c(Lp(t, 0) == 7700 && up.Zone == z && t.D.P(0).MonstersOnField.Count(m => !m.FaceUp) == 2, "300 LP, the face-up one stays"); c(!Offer(t, Sh), "once per turn");
        });
    }
}
static class P6Ext { public static IEnumerable<Card> SpellsOnField(this Player p) => p.Spells.Where(c => c != null)!; }
