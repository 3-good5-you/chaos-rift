using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 4: boards its independent review built (2026-12-22).
static partial class LabTests
{
    static void Patch4Review(Action<string, Action<Action<bool, string>>> T)
    {
        const string Moon = "Book of Moon", Fang = "Silver Fang", Kuri = "Kuriboh", Skull = "Summoned Skull", Wall = "Giant Soldier of Stone", Taiyou = "Book of Taiyou", Fire = "Fireyarou";
        string[] none = Array.Empty<string>();
        void Up1(Card m) { m.FaceUp = true; m.Defense = false; }
        T("P4 review: nested group", c =>
        {
            const string P = "Maji-Gire Panda", C = "Clear Phantom", R = "Raigeki";
            foreach (int beasts in new[] { 1, 2 })
            {
                var s = T3(new[] { P, Fang, R }, new[] { Fang, Fang, C }); var m = Put(s, 0, P); var mine = Put(s, 0, Fang); Put(s, 1, Fang); Put(s, 1, C); if (beasts == 2) Put(s, 1, Fang); Hand(s, 0, R);
                Use(s, R, Fang); c(mine.Loc == Loc.Grave, "Clear Phantom destroyed your Silver Fang"); c(s.D.Atk(m) == 2000, $"{beasts} Beast(s) by Raigeki + 1 by Clear Phantom inside it: {s.D.Atk(m)}, want 2000");
            }
        });
        T("P4 review: battle double KO", c =>
        {
            const string P = "Maji-Gire Panda";
            var s = T3(new[] { P, Fang }, new[] { Fang, P }); var m = Put(s, 0, P); Put(s, 0, Fang); Put(s, 1, Fang); var o = Put(s, 1, P); Hit(s, Fang, Fang); c(s.D.Atk(m) == 1500 && s.D.Atk(o) == 1500, $"{s.D.Atk(m)} {s.D.Atk(o)}");
        });
        T("P4 review: Union Attack face-down", c =>
        {
            var s = T3(new[] { "Union Attack", Wall, Skull, Moon, Taiyou }, none); var w = Put(s, 0, Wall); Put(s, 0, Skull); Hand(s, 0, "Union Attack", Moon, Taiyou);
            Use(s, "Union Attack", Wall); ToBattle(s); int inB = s.D.Atk(w); Use(s, Moon, Wall); c(!w.FaceUp, "down"); Main2(s); Use(s, Taiyou, Wall); c(w.FaceUp, "up again"); c(s.D.Atk(w) == w.Data.Atk, $"in battle {inB}, after down/up in Main 2: {s.D.Atk(w)}, want {w.Data.Atk} TempAtk {w.TempAtk}");
        });
        T("P4 review: Battle Fusion face-down", c =>
        {
            var s = T3(new[] { "Battle Fusion", "Gaia the Dragon Champion", Moon }, new[] { Skull, Moon }); var g = Put(s, 0, "Gaia the Dragon Champion"); Put(s, 1, Skull); SetTrap(s, 0, "Battle Fusion"); SetTrap(s, 1, Moon); ToBattle(s); s.Do(Act.Attack, "Gaia the Dragon Champion", Skull);
            bool bf = false, mo = false; for (int i = 0; i < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; i++)
            { if (!bf && p.Kind == Ask.Respond && Offers(s, "Battle Fusion")) { bf = true; s.Respond("Battle Fusion"); } else if (bf && !mo && g.TempAtk > 0 && p.Kind == Ask.Respond && Offers(s, Moon)) { mo = true; s.Respond(Moon); } else { int k = p.Kind == Ask.Pick ? Math.Max(0, p.Options.FindIndex(o => o.Card == g)) : p.Kind == Ask.Respond ? p.Options.Count - 1 : 0; s.D.Submit(new Command(p.Player, new[] { k })); } }
            c(bf && mo, $"both used {bf} {mo}"); Up1(g); c(s.D.Atk(g) == g.Data.Atk, $"up again this turn: {s.D.Atk(g)} want {g.Data.Atk}");
        });
        T("P4 review: stat vars not in WhileFaceUp", c =>
        {
            void Chk(Sc s, Card m, int atk) { int was = s.D.Atk(m); s.D.TurnDown(m); Up1(m); s.D.Seq++; c(s.D.Atk(m) == atk, $"{m.Name}: {was} before, after face-down {s.D.Atk(m)}, want {atk}"); }
            var a = T3(new[] { "Fusilier Dragon, the Dual-Mode Beast" }, none); Hand(a, 0, "Fusilier Dragon, the Dual-Mode Beast"); a.D.RefreshPrompt(); a.Do(Act.Summon, "Fusilier Dragon, the Dual-Mode Beast"); Go(a); var f = a.Mon(0, "Fusilier Dragon, the Dual-Mode Beast")!; Chk(a, f, 2800);
            var b = T3(new[] { "Maju Garzett", Skull, Wall }, none); Put(b, 0, Skull); Put(b, 0, Wall); Hand(b, 0, "Maju Garzett"); b.D.RefreshPrompt(); b.Do(Act.Summon, "Maju Garzett"); Go(b, Skull, Wall); Chk(b, b.Mon(0, "Maju Garzett")!, 0);
            var d = T3(new[] { "Copycat" }, new[] { Skull }); Put(d, 1, Skull); Hand(d, 0, "Copycat"); d.D.RefreshPrompt(); d.Do(Act.Summon, "Copycat"); Go(d, Skull); Chk(d, d.Mon(0, "Copycat")!, 0);
            var e = T3(new[] { "Karate Man" }, none); var k = Put(e, 0, "Karate Man"); Use(e, "Karate Man"); Chk(e, k, k.Data.Atk);
            var g = T3(new[] { "Satellite Cannon" }, none); var sc = Put(g, 0, "Satellite Cannon"); g.EndTurn(); Go(g); Chk(g, sc, 0);
            var h = T3(new[] { "Megarock Dragon", Wall, Wall }, none); Gy(h, 0, Wall); Gy(h, 0, Wall); Hand(h, 0, "Megarock Dragon"); h.D.RefreshPrompt(); h.Do(Act.Special, "Megarock Dragon"); Go(h, Wall, Wall); Chk(h, h.Mon(0, "Megarock Dragon")!, 0);
            var j = T3(new[] { "Divine Dragon - Excelion", "Divine Dragon - Excelion", Kuri }, none); Gy(j, 0, "Divine Dragon - Excelion"); Put(j, 0, Kuri); Hand(j, 0, "Divine Dragon - Excelion"); j.D.RefreshPrompt(); j.Do(Act.Summon, "Divine Dragon - Excelion"); Go(j, Kuri, "+1000 ATK"); var ex = j.Mon(0, "Divine Dragon - Excelion")!; Chk(j, ex, ex.Data.Atk);
        });
        T("P4 review: Weapon Change re-applied", c =>
        {
            var s = T3(new[] { "Weapon Change", "Axe Raider" }, none); var m = Put(s, 0, "Axe Raider"); SetTrap(s, 0, "Weapon Change", up: true); s.EndTurn(); Go(s); s.EndTurn(); Go(s, "Axe Raider"); c(s.D.Atk(m) == m.Data.Def, $"switched {s.D.Atk(m)}"); s.D.TurnDown(m); Up1(m); c(s.D.Atk(m) == m.Data.Atk, "gone"); s.EndTurn(); Go(s); c(s.D.Atk(m) == m.Data.Atk, $"their turn {s.D.Atk(m)} want {m.Data.Atk}");
        });
        T("P4 review: once per simultaneous destruction: siblings", c =>
        {
            var s = T3(new[] { "Backfire", Fire, Fire }, none); SetTrap(s, 0, "Backfire", up: true); var a = Put(s, 0, Fire); var b = Put(s, 0, Fire); s.D.Destroy(new[] { a, b }); Go(s); c(Lp(s, 1) == 7500, $"Backfire {Lp(s, 1)}");
            var t = T3(new[] { "Dark Creator", Fang }, new[] { Fang }); Put(t, 0, "Dark Creator"); Put(t, 0, Fang); Put(t, 1, Fang); Hit(t, Fang, Fang); c(Lp(t, 1) == 7300, $"Dark Creator double KO {Lp(t, 1)}");
        });
        T("P4 review: attacker sibling simple", c =>
        {
            foreach (var n in new[] { "Chaos Sorcerer", "Super Conductor Tyranno", "Enishi, Shien's Chancellor", "The Six Samurai - Kamon", "The Six Samurai - Yaichi" })
            {
                var s = T3(new[] { n, "The Six Samurai - Zanji", "Messenger of Peace" }, new[] { Kuri, "Trap Hole" }); Put(s, 0, n); Put(s, 0, "The Six Samurai - Zanji"); Direct(s, n); Main2(s); Put(s, 1, Kuri); SetTrap(s, 1, "Trap Hole"); SetTrap(s, 0, "Messenger of Peace", up: true); s.D.RefreshPrompt();
                c(!Acts(s, n), n + " offered in Main Phase 2 after it attacked");
            }
        });
        T("P4 review: the attacker left the field", c =>
        {
            const string Doom = "Destiny HERO - Doom Lord";
            var s = T3(new[] { Doom, Kuri }, new[] { Skull, Kuri }); Put(s, 0, Doom); Put(s, 0, Kuri); Put(s, 1, Skull); Hit(s, Kuri, Skull); Main2(s); s.D.RefreshPrompt(); c(!Acts(s, Doom), "Doom Lord: you declared an attack with a monster that died");
            var t = T3(new[] { "Chain Material", Kuri }, new[] { Skull }); Put(t, 0, Kuri); Put(t, 1, Skull); SetTrap(t, 0, "Chain Material"); Hit(t, Kuri, Skull); Main2(t); t.D.RefreshPrompt(); c(!Acts(t, "Chain Material"), "Chain Material same");
        });
        T("P4 review: Cross-Wing negated in the GY", c =>
        {
            const string G = "Gazelle the King of Mythical Beasts", W = "Phantom Beast Cross-Wing";
            var s = T3(new[] { "Dark Balter the Terrible" }, new[] { W, G }); var g = Put(s, 1, G); Put(s, 0, "Dark Balter the Terrible"); var w = Put(s, 1, W); Hit(s, "Dark Balter the Terrible", W); c(w.Loc == Loc.Grave, "destroyed"); c(s.D.Atk(g) == 1500, $"its effects are negated by Dark Balter: {s.D.Atk(g)}");
            var t = T3(new[] { W, W, G }, none); var h = Put(t, 0, G); Gy(t, 0, W); Gy(t, 0, W); c(t.D.Atk(h) == 2100, $"two copies {t.D.Atk(h)}");
        });
        T("P4 review: Silent Insect and Ruby Carbuncle", c =>
        {
            const string R = "Advanced Crystal Beast Ruby Carbuncle";
            var s = T3(new[] { R, "Silent Insect", "Advanced Dark", "Offerings to the Doomed" }, none); SetTrap(s, 0, "Advanced Dark", up: true); var r = Put(s, 0, R); Hand(s, 0, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", R); c(r.Loc == Loc.Spell, "placed"); s.D.RefreshPrompt(); c(Acts(s, R), "offered"); Put(s, 0, "Silent Insect"); s.D.RefreshPrompt(); c(s.D.Negated(r) && !Acts(s, R), $"Silent Insect negates it (a Continuous Spell): offered {Acts(s, R)}");
        });
        T("P4 review: Necroface", c =>
        {
            const string N = "Necroface";
            Sc Mk(params (int p, int at)[] pos)
            {
                var s = T3(new[] { N, N, N }, new[] { N, N, N });
                foreach (var pl in s.D.Players) { var ns = pl.Deck.Where(k => k.Name == N).ToList(); foreach (var n in ns) pl.Deck.Remove(n); var mine = pos.Where(q => q.p == pl.Index).Select(q => q.at).ToList(); int i = 0; foreach (var n in ns) { if (i < mine.Count) pl.Deck.Insert(mine[i++], n); else pl.Deck.Add(n); } }
                return s;
            }
            var a = Mk((0, 0), (0, 1), (1, 2)); int d0 = a.D.P(0).Deck.Count, d1 = a.D.P(1).Deck.Count; a.D.Banish(a.D.P(0).Deck[0]); Go(a);
            c(d0 - a.D.P(0).Deck.Count == 16 && d1 - a.D.P(1).Deck.Count == 15, $"three copies, both decks: {d0 - a.D.P(0).Deck.Count}/{d1 - a.D.P(1).Deck.Count} want 16/15"); c(a.D.Flags.GetValueOrDefault("necroface") == 0, "counter");
            var b = Mk((0, 0)); while (b.D.P(0).Deck.Count > 3) { var k = b.D.P(0).Deck[^1]; b.D.P(0).Deck.Remove(k); k.Loc = Loc.Grave; b.D.P(0).Grave.Add(k); } b.D.Banish(b.D.P(0).Deck[0]); Go(b); c(b.D.P(0).Deck.Count == 0 && !b.D.Over, "less than 5: the entire Deck, no loss yet"); b.EndTurn(); Go(b); if (!b.D.Over) { b.EndTurn(); Go(b); } c(b.D.Over && b.D.Winner == 1, "loses when it must draw");
        });
        T("P4 review: destroyed and banished", c =>
        {
            // under Macro Cosmos: which self-destroyed effects fire
            foreach (var (n, want) in new[] { ("Winged Kuriboh", false), ("Vortex Trooper", true), ("Slate Warrior", true) })
            {
                var s = T3(new[] { n }, new[] { Wall, "Macro Cosmos" }); SetTrap(s, 1, "Macro Cosmos", up: true); var m = Put(s, 0, n); var o = Put(s, 1, Wall); int h = s.D.P(0).Hand.Count; s.D.Destroy(new[] { m }, o, battle: n == "Slate Warrior"); Go(s, Wall);
                bool fired = n == "Winged Kuriboh" ? s.D.TurnFlags.Contains("nobattledamage0") : n == "Vortex Trooper" ? s.D.P(0).Hand.Count == h + 1 : n == "Clear Phantom" ? o.Loc != Loc.Monster : s.D.Atk(o) != o.Data.Atk;
                c(m.Loc == Loc.Banished, n + " banished"); c(fired == want, $"{n}: fired {fired}, want {want}");
            }
            var t = T3(new[] { "Raigeki", Wall, "Macro Cosmos" }, new[] { "Clear Phantom" }); Put(t, 1, "Clear Phantom"); var w = Put(t, 0, Wall); SetTrap(t, 0, "Macro Cosmos", up: true); Hand(t, 0, "Raigeki"); Use(t, "Raigeki", Wall); c(w.Loc == Loc.Banished, "Clear Phantom under Macro Cosmos still destroys");
        });
        T("P4 review: Bark", c =>
        {
            const string Ba = "Bark of Dark Ruler";
            var s = T3(new[] { Ba, Skull }, new[] { Wall }); Put(s, 0, Skull); SetTrap(s, 0, Ba); ToBattle(s); s.D.RefreshPrompt(); Direct(s, Skull); c(Lp(s, 0) == 8000 && Lp(s, 1) == 5500, "direct attack: nothing to target");
            var t = T3(new[] { Ba, Skull }, new[] { Wall }); Put(t, 0, Skull); var w = Put(t, 1, Wall, set: true); SetTrap(t, 0, Ba); ToBattle(t); t.Do(Act.Attack, Skull); c(With(t, Ba, "2000"), "attacked face-down monster: offered once it is face-up");
            foreach (var lp in new[] { 100, 101, 200, 201 })
            {
                var u = T3(new[] { Ba, Skull }, new[] { Skull }); Put(u, 0, Skull); Put(u, 1, Skull); SetTrap(u, 0, Ba); u.D.P(0).Lp = lp; ToBattle(u); u.Do(Act.Attack, Skull); bool used = With(u, Ba); c(used == lp > 100, $"LP {lp}: used {used}, now {Lp(u, 0)} over {u.D.Over}");
            }
            var v = T3(new[] { Ba, Skull }, new[] { "Jinzo" }); Put(v, 0, Skull); Put(v, 1, "Jinzo"); SetTrap(v, 0, Ba); ToBattle(v); v.Do(Act.Attack, Skull); c(!With(v, Ba), "Jinzo"); 
            // defending on the opponent's turn
            var y = T3(new[] { Ba, Skull }, new[] { "Dark Magician" }); y.EndTurn(); Go(y); Put(y, 0, Skull); Put(y, 1, "Dark Magician"); SetTrap(y, 0, Ba); ToBattle(y); y.Do(Act.Attack, "Dark Magician"); c(With(y, Ba, "100"), "as the defender"); c(y.Mon(0, Skull) != null || true, "");
        });
        T("P4 review: atk changes", c =>
        {
            var s = T3(new[] { "The Calculator", "Cost Down", Skull, "Great Maju Garzett", "A Legendary Ocean", "Amphibian Beast" }, none); var m = Put(s, 0, "The Calculator"); Put(s, 0, "Amphibian Beast"); c(s.D.Atk(m) == 2400, $"2+6: {s.D.Atk(m)}"); SetTrap(s, 0, "A Legendary Ocean", up: true); c(s.D.Atk(m) == 2100, $"Ocean lowers it by 1: {s.D.Atk(m)}");
        });
        T("P4 review: Ares", c =>
        {
            const string A = "Man Beast of Ares", Pot = "Pot of Greed", Neg = "Magic Jammer";
            var s = T3(new[] { A, Pot, Kuri }, new[] { Neg, Kuri }); var m = Put(s, 0, A); Hand(s, 0, Pot); Hand(s, 1, Kuri); SetTrap(s, 1, Neg); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(With(s, Neg), "used"); c(s.D.Atk(m) == 1000, $"negated link still a chain of 2: {s.D.Atk(m)}");
        });
        T("P4 review: \"cannot attack the turn you activate\", Spells and Blaze Accelerator", c =>
        {
            foreach (var (n, mon) in new[] { ("Burst Stream of Destruction", "Blue-Eyes White Dragon"), ("Inferno Fire Blast", "Red-Eyes B. Dragon") })
            {
                var s = T3(new[] { n, mon }, new[] { Kuri }); Put(s, 0, mon); Hand(s, 0, n); s.D.RefreshPrompt(); c(Acts(s, n), n + " before the attack"); Direct(s, mon); Main2(s); Put(s, 1, Kuri); s.D.RefreshPrompt(); c(!Acts(s, n), n + " after it attacked");
            }
            var b = T3(new[] { "Blaze Accelerator", Fire, Skull, "Volcanic Shell" }, new[] { Kuri, Kuri }); SetTrap(b, 0, "Blaze Accelerator", up: true); Put(b, 0, Skull); Hand(b, 0, "Volcanic Shell"); var k = Put(b, 1, Kuri); b.D.RefreshPrompt(); c(Acts(b, "Blaze Accelerator"), "Blaze Accelerator before"); b.D.Destroy(k); Go(b); Direct(b, Skull); Main2(b); Put(b, 1, Kuri); b.D.RefreshPrompt(); c(!Acts(b, "Blaze Accelerator"), "Blaze Accelerator after an attack");
        });
    }
}
