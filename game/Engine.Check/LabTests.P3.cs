using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 3: every card of the groups "Cannot be attacked / targeted" and "Summon triggers" against its text,
/// plus three rules many cards shared: no Tribute while nothing can be Tributed, no Special Summon effect while you cannot
/// Special Summon, and a plain "once per turn" counts per copy.
static partial class LabTests
{
    static Sc NoTribute(Sc s) { s.D.Linger(int.MaxValue, (q, c, p) => q == Q.Tribute); s.D.RefreshPrompt(); return s; }
    static Sc NoSpecial(Sc s, int who = 0) { s.D.Linger(int.MaxValue, (q, c, p) => q == Q.SpecialSummon && p == who); s.D.RefreshPrompt(); return s; }
    /// `a` may attack `t` (their names) now.
    static bool CanStrike(Sc s, string a, string t) { ToBattle(s); s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card?.Name == a && o.Target?.Name == t); }
    /// Play on to the next Main / Battle choice, using `card` at the first window that offers it.
    static bool With(Sc s, string card, params string[] want)
    {
        bool used = false; var w = want.ToList();
        for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
        {
            if (!used && p.Kind == Ask.Respond && Offers(s, card)) { used = true; s.Respond(card); continue; }
            int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1;
            if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s);
        }
        return used;
    }

    static void Patch3(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Moon = "Book of Moon", Reborn = "Monster Reborn", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Hole = "Trap Hole";
        string[] none = Array.Empty<string>();

        // ------------------------------------------------------------------ 05 cannot be attacked / targeted

        foreach (var (n, friend, self) in new[] { ("Solar Flare Dragon", Fire, true), ("Hunter Owl", "Harpie's Brother", true), ("Freya, Spirit of Victory", "Dancing Fairy", true), ("Soul-Absorbing Bone Tower", "Armored Zombie", true),
            ("Emissary of the Oasis", Kuri, false), ("Arcane Archer of the Forest", "Queen of Autumn Leaves", false) })
            T($"P3 {n} can't be attacked", c =>
            {
                string f = n == "Emissary of the Oasis" ? "Skull Servant" : friend;
                var s = T3(new[] { n, f }, new[] { Skull }); Put(s, 0, n); Put(s, 1, Skull); s.EndTurn(); Go(s); c(CanStrike(s, Skull, n), "alone it can be attacked");
                var t = T3(new[] { n, f }, new[] { Skull }); Put(t, 0, n); var k = Put(t, 0, f); Put(t, 1, Skull); t.EndTurn(); Go(t); c(!CanStrike(t, Skull, n) && CanStrike(t, Skull, f), "safe behind the other");
                k.FaceUp = false; k.Defense = true; t.D.RefreshPrompt(); c(CanStrike(t, Skull, n), "a face-down one doesn't count");
            });
        T("P3 Solar Flare Dragon burn", c =>
        {
            const string n = "Solar Flare Dragon";
            var s = T3(new[] { n, n }, none); Put(s, 0, n); Put(s, 0, n); s.EndTurn(); Go(s); c(Lp(s, 1) == 7000, $"500 each: {Lp(s, 1)}"); s.EndTurn(); Go(s); c(Lp(s, 1) == 7000, "not in the opponent's End Phase");
        });
        T("P3 Gora Turtle", c =>
        {
            const string n = "Gora Turtle";
            var s = T3(new[] { n, Skull, Neo }, new[] { Skull, Neo }); var g = Put(s, 0, n); Put(s, 0, Skull); Put(s, 0, Neo); Put(s, 1, Skull); Put(s, 1, Neo);
            c(!CanHit(s, Skull) && CanHit(s, Neo), "both sides: 1900 or more can't attack"); s.EndTurn(); Go(s); c(!CanHit(s, Skull) && CanHit(s, Neo), "the opponent's too");
            g.FaceUp = false; s.D.RefreshPrompt(); c(CanHit(s, Skull), "face-down: free");
        });
        T("P3 Soul-Absorbing Bone Tower mill", c =>
        {
            const string n = "Soul-Absorbing Bone Tower";
            var s = T3(new[] { n, Reborn, "Armored Zombie", Reborn, Neo }, none); Put(s, 0, n); Gy(s, 0, "Armored Zombie"); Gy(s, 0, Neo); Hand(s, 0, Reborn, Reborn); int d = s.D.P(1).Deck.Count;
            Use(s, Reborn, "Armored Zombie"); c(s.D.P(1).Deck.Count == d - 2, $"mill {d - s.D.P(1).Deck.Count}"); Use(s, Reborn, Neo); c(s.D.P(1).Deck.Count == d - 2, "not for a Warrior");
            foreach (var kind in new[] { SummonKind.Fusion, SummonKind.Ritual, SummonKind.Normal })
            {
                var t = T3(new[] { n, "Armored Zombie" }, none); Put(t, 0, n); var z = t.D.P(0).Deck.First(k => k.Name == "Armored Zombie"); d = t.D.P(1).Deck.Count;
                t.D.SpecialSummon(z, 0, false, kind: kind); Go(t); c(t.D.P(1).Deck.Count == d - (kind == SummonKind.Normal ? 0 : 2), $"{kind}: {d - t.D.P(1).Deck.Count}");
            }
        });
        T("P3 Emissary of the Oasis damage", c =>
        {
            const string n = "Emissary of the Oasis";
            var s = T3(new[] { n, "Skull Servant", Neo }, new[] { Skull }); Put(s, 0, n); Put(s, 0, "Skull Servant"); Put(s, 0, Neo); Put(s, 1, Skull); s.EndTurn(); Go(s); Hit(s, Skull, "Skull Servant"); c(Lp(s, 0) == 8000, $"no damage {Lp(s, 0)}");
            Until(s, 1); Hit(s, Skull, Neo); c(Lp(s, 0) == 7200, $"Level 4: damage {Lp(s, 0)}");
        });
        T("P3 Arcane Archer of the Forest", c =>
        {
            const string n = "Arcane Archer of the Forest", Plant = "Queen of Autumn Leaves";
            var s = T3(new[] { n, Plant }, new[] { Pot, Mst }); Put(s, 0, n); s.D.RefreshPrompt(); SetTrap(s, 1, Pot); s.D.RefreshPrompt(); c(!Acts(s, n), "no Plant"); var p = Put(s, 0, Plant); s.D.RefreshPrompt();
            Use(s, n); c(p.Loc == Loc.Grave && s.D.P(1).Grave.Any(k => k.Name == Pot), "Tribute, destroy"); 
            var t = T3(new[] { n, Plant }, new[] { Pot }); Put(t, 0, n); Put(t, 0, Plant); t.D.RefreshPrompt(); c(!Acts(t, n), "nothing to destroy"); SetTrap(t, 1, Pot); NoTribute(t); c(!Acts(t, n), "nothing can be Tributed");
        });
        T("P3 Harpie Lady 3", c =>
        {
            const string n = "Harpie Lady 3";
            // it attacks and wins nothing: a wall it bounces off; it is destroyed; it is attacked
            var s = T3(new[] { n }, new[] { Wall }); Put(s, 0, n); Def(Put(s, 1, Wall)); Hit(s, n, Wall); s.EndTurn(); Go(s); var w = s.D.P(1).MonstersOnField.First(); w.Defense = false;
            c(!CanHit(s, Wall), "their 1st turn"); Until(s, 1); c(!CanHit(s, Wall), "their 2nd turn"); Until(s, 1); c(CanHit(s, Wall), "their 3rd turn: free");
            var t = T3(new[] { n }, new[] { Skull }); var h = Put(t, 0, n); Put(t, 1, Skull); Hit(t, n, Skull); c(h.Loc == Loc.Grave, "it lost"); t.EndTurn(); Go(t); c(!CanHit(t, Skull), "destroyed by the battle: still can't attack"); Until(t, 1); c(!CanHit(t, Skull), "2nd turn too"); Until(t, 1); c(CanHit(t, Skull), "free after");
            var u = T3(new[] { n }, new[] { Skull }); Put(u, 0, n); Put(u, 1, Skull); u.EndTurn(); Go(u); Hit(u, Skull, n); Until(u, 1); c(!CanHit(u, Skull), "attacked: 1st next turn"); Until(u, 1); c(!CanHit(u, Skull), "2nd"); Until(u, 1); c(CanHit(u, Skull), "free after");
            var v = T3(new[] { n }, new[] { Skull }); Put(v, 0, n); var sk = Put(v, 1, Skull); Hit(v, n, Skull); v.EndTurn(); Go(v); v.D.ToHand(sk, sk); Go(v); v.D.Place(sk, 1, Loc.Monster); sk.FaceUp = true; c(CanHit(v, Skull), "left the field: a new monster");
        });
        T("P3 Hunter Owl ATK", c =>
        {
            const string n = "Hunter Owl"; var s = T3(new[] { n, "Harpie's Brother" }, new[] { "Harpie's Brother" }); var o = Put(s, 0, n); c(s.D.Atk(o) == 1500, $"itself {s.D.Atk(o)}"); var b = Put(s, 0, "Harpie's Brother"); Put(s, 1, "Harpie's Brother"); c(s.D.Atk(o) == 2000, $"yours only {s.D.Atk(o)}"); b.FaceUp = false; c(s.D.Atk(o) == 1500, "face-down not counted");
        });
        T("P3 Freya, Spirit of Victory ATK", c =>
        {
            const string n = "Freya, Spirit of Victory"; var s = T3(new[] { n, n, "Dancing Fairy" }, new[] { "Dancing Fairy", Skull }); var f = Put(s, 0, n); var a = Put(s, 0, "Dancing Fairy"); var b = Put(s, 1, "Dancing Fairy");
            c(s.D.Atk(f) == 500 && s.D.Atk(a) == a.Data.Atk + 400 && s.D.Def(a) == a.Data.Def + 400 && s.D.Atk(b) == b.Data.Atk, "your Fairies +400"); f.FaceUp = false; c(s.D.Atk(a) == a.Data.Atk, "face-down: nothing");
            var t = T3(new[] { n, n }, new[] { Skull }); Put(t, 0, n); Put(t, 0, n); Put(t, 1, Skull); t.EndTurn(); Go(t); c(CanStrike(t, Skull, n), "two Freyas don't protect each other");
        });
        T("P3 Phantom Skyblaster", c =>
        {
            const string n = "Phantom Skyblaster", tok = "Skyblaster Token";
            var s = T3(new[] { n, Neo }, none); Put(s, 0, Neo); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, "2"); c(s.D.P(0).MonstersOnField.Count(m => m.Name == tok) == 2, "2 Tokens for 2 monsters");
            Until(s, 0); c(Lp(s, 1) == 7100, $"300 x3: {Lp(s, 1)}"); c(!CanHit(s, n) && !CanHit(s, tok) && CanHit(s, Neo), "Skyblasters can't attack this turn");
            var t = T3(new[] { n, n }, none); Put(t, 0, n); Put(t, 0, n); Until(t, 0); c(Lp(t, 1) == 8000 - 1200, $"each copy once per turn: {Lp(t, 1)}");
            var u = T3(new[] { n }, none); Hand(u, 0, n); NoSpecial(u); u.Do(Act.Summon, n); c(!u.D.Pending!.Options.Any(o => o.Text == "1"), "no Token question while you can't Special Summon"); Go(u);
            var f = T3(new[] { n }, none); FlipIt(f, n, "1"); c(f.D.P(0).MonstersOnField.Any(m => m.Name == tok), "Flip Summon too");
            var d = T3(new[] { n }, none); Hand(d, 0, n); d.D.RefreshPrompt(); d.Do(Act.Summon, n); while (d.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p) { if (p.Kind == Ask.Position) d.D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); else if (p.Kind == Ask.Choose) d.D.Submit(new Command(p.Player, new[] { 1 })); else Go1(d); } c(d.D.P(0).MonstersOnField.Any(m => m.Name == tok && m.Defense), "Tokens may be in Defense Position");
        });
        T("P3 Superancient Deepsea King Coelacanth", c =>
        {
            const string n = "Superancient Deepsea King Coelacanth", Cat = "Catapult Turtle";
            string[] fish = { "Tongyo", "7 Colored Fish", "Golden Flying Fish", "Great White", "Fortress Whale" };
            var d = T3(new[] { n, Kuri }.Concat(fish).ToArray(), none); Put(d, 0, n); Hand(d, 0, Kuri); d.D.RefreshPrompt(); Use(d, n);
            var got = d.D.P(0).MonstersOnField.Where(m => m.Name != n).ToList(); c(got.Count >= 3 && got.All(m => m.Data.Race == "Fish" && m.Data.Level <= 4 && d.D.Negated(m)), "every Level 4 or lower Fish, negated: " + string.Join(", ", got.Select(m => m.Name)));
            c(!CanHit(d, got[0].Name) && CanHit(d, n), "they can't attack, it can"); d.D.RefreshPrompt();
            // the player picks which ones when there are more than zones
            var z = T3(new[] { n, Kuri, Neo, Neo, Neo }.Concat(fish).ToArray(), none); Put(z, 0, n); foreach (var _ in new[] { 1, 2, 3 }) Put(z, 0, Neo); Hand(z, 0, Kuri); Use(z, n, Kuri, "Great White"); c(z.D.P(0).MonstersOnField.Any(m => m.Name == "Great White"), "you choose which when zones are short");
            // targeted by the opponent: Tribute another Fish, negate, destroy
            foreach (var who in new[] { 1, 0 })
            {
                var s = T3(new[] { n, "7 Colored Fish", Moon }, new[] { Moon }); var k = Put(s, 0, n); var o = Put(s, 0, "7 Colored Fish");
                if (who == 1) { s.EndTurn(); Go(s); } Hand(s, who, Moon); s.D.RefreshPrompt(); s.Do(Act.Activate, Moon); while (s.D.Pending is { Kind: Ask.Pick } q) s.D.Submit(new Command(q.Player, new[] { q.Options.FindIndex(o => o.Card?.Name == n) }));
                bool used = With(s, n); c(used && k.FaceUp && o.Loc == Loc.Grave && s.D.P(who).Grave.Any(g => g.Name == Moon), $"Book of Moon of player {who} negated: used {used}, face-up {k.FaceUp}, Fish {o.Loc}");
            }
            // both effects in one turn: the once per turn belongs to the first
            var b = T3(new[] { n, Kuri, Moon }.Concat(fish).ToArray(), none); var kb = Put(b, 0, n); Hand(b, 0, Kuri, Moon); Use(b, n, Kuri); b.D.RefreshPrompt(); b.Do(Act.Activate, Moon); while (b.D.Pending is { Kind: Ask.Pick } q2) b.D.Submit(new Command(q2.Player, new[] { q2.Options.FindIndex(o => o.Card?.Name == n) }));
            c(With(b, n) && kb.FaceUp, "negate after its Summon effect the same turn");
            var m = T3(new[] { n, "7 Colored Fish" }, new[] { Moon }); Put(m, 0, n); Put(m, 0, "7 Colored Fish"); m.EndTurn(); Go(m); Hand(m, 1, Moon); NoTribute(m); m.Do(Act.Activate, Moon); while (m.D.Pending is { Kind: Ask.Pick } q3) m.D.Submit(new Command(q3.Player, new[] { q3.Options.FindIndex(o => o.Card?.Name == n) }));
            c(!With(m, n), "not while nothing can be Tributed");
            // negated on the field only; free to attack once it left and came back
            var l = got[0]; d.D.ToHand(l, l); Go(d); d.D.Place(l, 0, Loc.Monster); l.FaceUp = true; l.SummonTurn = 0; c(CanHit(d, l.Name), "left the field: may attack again");
            var y = T3(new[] { n, Kuri }.Concat(fish).ToArray(), none); Put(y, 0, n); Hand(y, 0, Kuri); NoSpecial(y); c(!Acts(y, n), "not while you can't Special Summon");
        });
        T("P3 Teva", c =>
        {
            const string n = "Teva";
            var s = T3(new[] { n, Neo }, new[] { Skull }); Put(s, 0, Neo); Put(s, 1, Skull); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); c(s.D.P(0).MonstersOnField.Any(m => m.Name == n), "Tribute Summoned"); s.EndTurn(); Go(s); c(!CanHit(s, Skull), "their next turn"); Until(s, 1); c(CanHit(s, Skull), "only that turn");
            var t = T3(new[] { n, Reborn }, new[] { Skull }); Gy(t, 0, n); Put(t, 1, Skull); Hand(t, 0, Reborn); Use(t, Reborn, n); t.EndTurn(); Go(t); c(CanHit(t, Skull), "Special Summoned: nothing");
        });

        // ------------------------------------------------------------------ 06 summon triggers

        T("P3 Armageddon Knight", c =>
        {
            const string n = "Armageddon Knight";
            var s = T3(new[] { n, Kuri, Neo }, none); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, Kuri); c(s.D.P(0).Grave.Any(k => k.Name == Kuri), "Normal Summon");
            var t = T3(new[] { n, Kuri, Reborn }, none); Gy(t, 0, n); Hand(t, 0, Reborn); Use(t, Reborn, n, Kuri); c(t.D.P(0).Grave.Any(k => k.Name == Kuri), "Special Summon"); var f = T3(new[] { n, Kuri }, none); FlipIt(f, n, Kuri); c(f.D.P(0).Grave.Any(k => k.Name == Kuri), "Flip Summon");
        });
        T("P3 Byser Shock", c =>
        {
            const string n = "Byser Shock";
            var s = T3(new[] { n, Reborn, Pot, Neo }, new[] { Hole, Wall, Skull }); Gy(s, 0, n); var a = SetTrap(s, 0, Pot); var b = SetTrap(s, 1, Hole); var w = Put(s, 1, Wall, true); var k = Put(s, 1, Skull); Hand(s, 0, Reborn); Use(s, Reborn, n);
            c(a.Loc == Loc.Hand && b.Loc == Loc.Hand && w.Loc == Loc.Hand && k.Loc == Loc.Monster, "every Set card, both sides");
        });
        T("P3 Chopman the Desperate Outlaw", c =>
        {
            const string n = "Chopman the Desperate Outlaw", Axe = "Axe of Despair";
            var s = T3(new[] { n, Axe }, none); Gy(s, 0, Axe); var m = FlipIt(s, n, Axe); c(s.D.Atk(m) == 2100, $"equipped {s.D.Atk(m)}");
            var t = T3(new[] { n, Axe }, none); Gy(t, 0, Axe); Hand(t, 0, n); t.D.RefreshPrompt(); t.Do(Act.Summon, n); Go(t, Axe); c(t.D.P(0).Grave.Any(k => k.Name == Axe), "Flip Summon only");
        });
        foreach (var n in new[] { "Creeping Doom Manta", "Eagle Eye", "Invasion of Flames", "Tactical Espionage Expert" })
            T($"P3 {n}", c =>
            {
                var s = T3(new[] { n }, new[] { Hole }); SetTrap(s, 1, Hole); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); c(!With(s, Hole), "no Trap Hole");
                var f = T3(new[] { n }, new[] { Hole }); SetTrap(f, 1, Hole); var m = Put(f, 0, n, true); f.D.RefreshPrompt(); f.Do(Act.FlipSummon, n); c(With(f, Hole) && m.Loc == Loc.Grave, "Flip Summon: Trap Hole works");
            });
        T("P3 D.D. Guide", c =>
        {
            const string n = "D.D. Guide";
            var s = T3(new[] { n }, new[] { Kuri, Neo }); Gy(s, 1, Kuri); Gy(s, 1, Neo); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s); var g = s.D.P(1).MonstersOnField.FirstOrDefault(m => m.Name == n); c(g != null, "given to the opponent");
            s.EndTurn(); int asked = -1; for (int i = 0; i < 30 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; i++) { if (p.Kind == Ask.Pick && p.Options.Any(o => o.Card?.Name == Kuri)) asked = p.Player; Go1(s); }
            c(asked == 0 && s.D.P(1).Grave.Count == 1, $"the controller's opponent picks: {asked}, {s.D.P(1).Grave.Count}"); s.EndTurn(); Go(s); c(s.D.P(1).Grave.Count == 0, "each player's End Phase");
        });
        foreach (var (n, what) in new[] { ("Des Lacooda", "draw"), ("Stealth Bird", "burn"), ("Swarm of Scarabs", "kill"), ("Medusa Worm", "kill"), ("Guardian Statue", "hand"), ("Great Spirit", "swap") })
            T($"P3 {n}", c =>
            {
                var s = T3(new[] { n, Neo }, new[] { Skull }); var m = Put(s, 0, n, true); var k = Put(s, 1, Skull); int h = s.D.P(0).Hand.Count;
                s.D.RefreshPrompt(); c(!Acts(s, n), "face-down: no flip-down"); s.Do(Act.FlipSummon, n); Go(s, n == "Great Spirit" ? n : Skull);
                c(what switch { "draw" => s.D.P(0).Hand.Count == h + 1, "burn" => Lp(s, 1) == 7000, "kill" => k.Loc == Loc.Grave, "hand" => k.Loc == Loc.Hand, _ => s.D.Atk(m) == 1500 && s.D.Def(m) == 500 }, what);
                Use(s, n); c(!m.FaceUp && m.Defense, "flips itself face-down the same turn"); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.FlipSummon && o.Card == m), "not up again this turn");
                Until(s, 0); s.Do(Act.FlipSummon, n); Go(s, n); Use(s, n); c(!m.FaceUp, "again next turn");
                var t = T3(new[] { n, Reborn }, new[] { Skull }); Gy(t, 0, n); var q = Put(t, 1, Skull); Hand(t, 0, Reborn); Use(t, Reborn, n); c(q.Loc == Loc.Monster && Lp(t, 1) == 8000 && t.D.P(0).Hand.Count == 0, "Special Summon: nothing");
            });
        T("P3 Great Spirit end", c => { const string n = "Great Spirit"; var s = T3(new[] { n }, none); var m = FlipIt(s, n, n); c(s.D.Atk(m) == 1500, "swapped"); s.EndTurn(); Go(s); c(s.D.Atk(m) == 500, "until the end of the turn"); });
        T("P3 Volcanic Rocket", c =>
        {
            const string n = "Volcanic Rocket", b = "Blaze Accelerator";
            foreach (bool gy in new[] { false, true }) { var s = T3(new[] { n, b }, none); if (gy) Gy(s, 0, b); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, b); c(s.D.P(0).Hand.Any(k => k.Name == b), gy ? "from the GY" : "from the Deck"); }
        });

        // ------------------------------------------------------------------ rules shared with other cards

        T("P3 Tribute costs under Mask of Restrict", c =>
        {
            const string Mask = "Mask of Restrict";
            void Card(string n, string[] field, string[] hand, string[] deck, Action<Sc>? more = null, bool mon = false)
            {
                foreach (bool mask in new[] { false, true })
                {
                    var s = T3(field.Concat(hand).Concat(deck).Append(n).ToArray(), new[] { Mask, Skull, Pot });
                    foreach (var f in field) Put(s, 0, f); Put(s, 1, Skull); SetTrap(s, 1, Pot); more?.Invoke(s);
                    if (mon) { Put(s, 0, n); Hand(s, 0, hand); } else if (CardDb.Shared.Named(n).IsTrap) { SetTrap(s, 0, n); Hand(s, 0, hand); } else Hand(s, 0, hand.Append(n).ToArray());
                    if (mask) SetTrap(s, 1, Mask, true); s.D.RefreshPrompt();
                    c(Acts(s, n) != mask, $"{n}: {(mask ? "offered with" : "not offered without")} Mask of Restrict");
                }
            }
            Card("Exiled Force", none, none, none, mon: true); Card("Winged Minion", new[] { Kuri }, none, none, mon: true); Card("Blockman", none, none, none, mon: true); Card("Cyber Kirin", none, none, none, mon: true);
            Card("Ancient Gear Cannon", none, none, none, mon: true); Card("The Creator Incarnate", none, new[] { "The Creator" }, none, mon: true); Card("Rose Bud", new[] { "Elemental HERO Knospe" }, none, new[] { "Elemental HERO Poison Rose" });
            Card("Fog Control", new[] { "Cloudian - Acid Cloud" }, none, none); Card("Dark Spirit Art - Greed", new[] { Kuri }, none, none); Card("Deck Devastation Virus", new[] { Skull }, none, none); Card("Eradicator Epidemic Virus", new[] { Skull }, none, none);
            Card("Spiritual Earth Art - Kurogane", new[] { Earth }, none, new[] { Earth }, s => Gy(s, 0, Earth)); Card("Spiritual Fire Art - Kurenai", new[] { Fire }, none, none); Card("Spiritual Wind Art - Miyabi", new[] { Wind }, none, none);
            Card("Order to Charge", new[] { Neo }, none, none); Card("Order to Smash", new[] { "Skull Servant" }, none, none); Card("Crush Card", new[] { "Skull Servant" }, none, none); Card("Magical Dimension", new[] { "Dark Magician" }, new[] { "Dark Magician" }, new[] { "Dark Magician" });
            Card("Multiply", new[] { Kuri }, none, none); Card("Ninjitsu Art of Transformation", new[] { "Strike Ninja" }, none, new[] { "Gazelle the King of Mythical Beasts" });
        });
        T("P3 Special Summon effects while you can't Special Summon", c =>
        {
            void Card(string n, string[] field, string[] hand, string[] gy, string[] deck, bool mon = false)
            {
                foreach (bool stop in new[] { false, true })
                {
                    var s = T3(field.Concat(hand).Concat(gy).Concat(deck).Append(n).ToArray(), new[] { Skull }); foreach (var f in field) Put(s, 0, f); Put(s, 1, Skull); foreach (var g in gy) Gy(s, 0, g);
                    if (mon) { Put(s, 0, n); Hand(s, 0, hand); } else if (CardDb.Shared.Named(n).IsTrap) { SetTrap(s, 0, n); Hand(s, 0, hand); } else Hand(s, 0, hand.Append(n).ToArray());
                    if (stop) NoSpecial(s); s.D.RefreshPrompt(); c(Acts(s, n) != stop, $"{n}: {(stop ? "offered while you can't" : "not offered")}");
                }
            }
            Card("Battery Charger", none, none, new[] { "Batteryman AA" }, none); Card("Celestial Transformation", none, new[] { "Dancing Fairy" }, none, none); Card("Archfiend's Roar", none, none, new[] { "Shadowknight Archfiend" }, none);
            Card("Zombie Master", none, new[] { Kuri }, new[] { "Armored Zombie" }, none, true); Card("Black Dragon's Chick", none, new[] { "Red-Eyes B. Dragon" }, none, none, true); Card("Rescue Cat", none, none, none, new[] { "Gazelle the King of Mythical Beasts", "Silver Fang", "Silver Fang" }, true);
            Card("Reasoning", none, none, none, new[] { Neo }); Card("Return of the Six Samurai", none, none, new[] { "The Six Samurai - Yaichi" }, none); Card("Lumina, Lightsworn Summoner", none, new[] { Kuri }, new[] { "Lumina, Lightsworn Summoner" }, none, true);
        });
        T("P3 attacker that can't be targeted (Hate Buster, Security Orb, Scrap-Iron Scarecrow)", c =>
        {
            foreach (var n in new[] { "Hate Buster", "Security Orb", "Scrap-Iron Scarecrow" })
                foreach (bool safe in new[] { false, true })
                {
                    var s = T3(new[] { n, Kuri }, new[] { Skull }); Put(s, 0, Kuri); var k = Put(s, 1, Skull); SetTrap(s, 0, n); if (safe) s.D.Linger(int.MaxValue, (q, x, p) => q == Q.Target && x == k);
                    s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, Skull, Kuri); bool used = With(s, n); c(used != safe, $"{n} {(safe ? "offered" : "not offered")}");
                    if (!safe) c(n switch { "Hate Buster" => k.Loc == Loc.Grave && Lp(s, 1) == 8000 - 2500, "Security Orb" => k.Defense, _ => Lp(s, 0) == 8000 && k.Attack }, n + " works");
                }
        });
        T("P3 original Traps that target (Trap Hole, Magic Cylinder, Negate Attack) and Superancient Deepsea King Coelacanth", c =>
        {
            const string n = "Superancient Deepsea King Coelacanth";
            var s = T3(new[] { n, "7 Colored Fish", Neo, Neo }, new[] { Hole }); Put(s, 0, "7 Colored Fish"); Put(s, 0, Neo); Put(s, 0, Neo); Hand(s, 0, n); SetTrap(s, 1, Hole); s.D.RefreshPrompt();
            s.Do(Act.Summon, n); while (s.D.Pending is { Kind: Ask.Pick } p) s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Card?.Name == Neo), p.Options.FindLastIndex(o => o.Card?.Name == Neo) }));
            while (s.Has(Ask.Respond) && !Offers(s, Hole)) s.Pass(); s.Respond(Hole); bool used = With(s, n); c(used && s.D.P(0).MonstersOnField.Any(m => m.Name == n) && s.D.P(1).Grave.Any(g => g.Name == Hole), $"Trap Hole answered: {used}");
            foreach (var t in new[] { "Magic Cylinder", "Negate Attack" })
                foreach (bool safe in new[] { false, true })
                {
                    var u = T3(new[] { n, "7 Colored Fish" }, new[] { t, Kuri }); var k = Put(u, 0, n); Put(u, 0, "7 Colored Fish"); Put(u, 1, Kuri); SetTrap(u, 1, t); if (safe) u.D.Linger(int.MaxValue, (q, x, p) => q == Q.Target && x == k);
                    ToBattle(u); u.Do(Act.Attack, n, Kuri); while (u.Has(Ask.Respond) && !Offers(u, t)) u.Pass(); c(Offers(u, t) != safe, $"{t} {(safe ? "against an untargetable attacker" : "offered")}");
                    if (!safe) { u.Respond(t); bool ans = With(u, n); c(t == "Negate Attack" ? !ans : ans && Lp(u, 0) == 8000 && u.D.P(1).Grave.Any(g => g.Name == Kuri), $"{t}: a Counter Trap can't be answered by a monster, the other is and the attack goes on"); }
                }
        });
        // ---- the review's findings
        // the opponent's attacker `a` hits `t`; their Trap `n` is ours, answered by their `ans` on `aim`
        Sc Struck(string n, string a, string t, string? ans, params string[] more)
        {
            var s = T3(new[] { n, t }, new[] { a, ans ?? Kuri }.Concat(more).ToArray()); Put(s, 0, t); Put(s, 1, a); foreach (var m in more) Put(s, 1, m); SetTrap(s, 0, n); if (ans != null) SetTrap(s, 1, ans);
            s.EndTurn(); Go(s); ToBattle(s); s.Do(Act.Attack, a, t); while (s.Has(Ask.Respond) && !Offers(s, n)) s.Pass(); return s;
        }
        void Pick(Sc s, params string[] w) { int k = 0; while (s.D.Pending is { Kind: Ask.Pick } p) { int i = k < w.Length ? p.Options.FindIndex(o => o.Card?.Name == w[k]) : 0; k++; s.D.Submit(new Command(p.Player, new[] { Math.Max(0, i) })); } }
        T("P3 Hate Buster, Security Orb and Scrap-Iron Scarecrow answered", c =>
        {
            const string Comp = "Compulsory Evacuation Device";
            var s = Struck("Hate Buster", Neo, Skull, Comp); s.Respond("Hate Buster"); s.Respond(Comp); Pick(s, Neo); Go(s); c(Lp(s, 1) == 8000 && s.Mon(0, Skull) != null, $"Hate Buster, attacker bounced: LP {Lp(s, 1)}");
            s = Struck("Hate Buster", Neo, Skull, null); s.Respond("Hate Buster"); Go(s); c(Lp(s, 1) == 8000 - 1700 && s.Mon(0, Skull) == null, $"Hate Buster: LP {Lp(s, 1)}");
            s = Struck("Security Orb", Skull, Kuri, Moon); s.Respond("Security Orb"); s.Respond(Moon); Pick(s, Skull); Go(s); var a = s.D.P(1).MonstersOnField.First(); c(!a.FaceUp && a.Defense, $"Orb on a face-down monster: up {a.FaceUp} def {a.Defense}");
            s = Struck("Scrap-Iron Scarecrow", Skull, Kuri, Mst); s.Respond("Scrap-Iron Scarecrow"); s.Respond(Mst); Pick(s, "Scrap-Iron Scarecrow"); Go(s); var g = s.D.P(0).Grave.FirstOrDefault(k => k.Name == "Scrap-Iron Scarecrow"); c(g is { FaceUp: true }, "Scarecrow destroyed in its chain lies face-up in the GY");
        });
        T("P3 Magic-Arm Shield moves the attack", c =>
        {
            var s = Struck("Magic-Arm Shield", Skull, Kuri, null, "Giant Soldier of Stone"); s.Respond("Magic-Arm Shield"); Pick(s, "Giant Soldier of Stone"); Go(s);
            c(s.Mon(0, Kuri) != null && s.D.P(1).Grave.Any(g => g.Name == "Giant Soldier of Stone"), "the taken monster is hit, not Kuriboh"); c(!CanStrike(s, Skull, Kuri), "the attack is used up");
        });
        T("P3 Eagle Eye and the like: no Trap in a chain on their Normal Summon", c =>
        {
            foreach (var n in new[] { "Eagle Eye", "Invasion of Flames", "Creeping Doom Manta", "Tactical Espionage Expert" })
                foreach (bool drain in new[] { false, true })
                {
                    var s = T3(new[] { n }, new[] { Moon, "Jar of Greed", "Skill Drain" }); SetTrap(s, 1, Moon); SetTrap(s, 1, "Jar of Greed"); if (drain) SetTrap(s, 1, "Skill Drain", true); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Summon, n);
                    while (s.Has(Ask.Respond) && !Offers(s, Moon)) s.Pass(); c(Offers(s, "Jar of Greed") == drain, $"{n}, first window, negated {drain}"); s.Respond(Moon); Pick(s, n);
                    bool jar = false; for (int g = 0; g < 20 && s.Has(Ask.Respond) && s.D.Chain.Count > 0; g++) { jar |= Offers(s, "Jar of Greed"); s.Pass(); } c(jar == drain, $"{n}, Trap chained to Book of Moon: {jar}, negated {drain}");
                }
        });
        T("P3 Great Spirit twice and while nothing can be Set; Chopman with full zones", c =>
        {
            const string n = "Great Spirit", W = "Giant Soldier of Stone", Ch = "Chopman the Desperate Outlaw", Axe = "Axe of Despair", Pot = "Pot of Greed";
            var s = T3(new[] { n, n, W }, none); var w = Put(s, 0, W); Put(s, 0, n, true); Put(s, 0, n, true);
            foreach (int atk in new[] { 2000, 1300 }) { s.D.RefreshPrompt(); s.Do(Act.FlipSummon, n); Go(s, W); c(s.D.Atk(w) == atk, $"{s.D.Atk(w)}, want {atk}"); }
            var t = T3(new[] { n }, none); Put(t, 0, n); t.D.TurnFlags.Add("noset0"); t.D.RefreshPrompt(); c(!Acts(t, n), "can't be turned face-down now");
            var u = T3(new[] { Ch, Axe, Pot, Pot, Pot, Pot, Pot }, none); Gy(u, 0, Axe); for (int i = 0; i < 5; i++) SetTrap(u, 0, Pot); Put(u, 0, Ch, true); u.D.RefreshPrompt(); u.Do(Act.FlipSummon, Ch); while (u.Has(Ask.Respond)) u.Pass(); c(u.Has(Ask.Main), "no question without a free zone");
        });
        T("P3 Coelacanth's Fish back in the hand is a new card", c =>
        {
            const string n = "Superancient Deepsea King Coelacanth", F = "Golden Flying Fish";
            var s = T3(new[] { n, Kuri, F }, none); Put(s, 0, n); Hand(s, 0, Kuri); Use(s, n); var f = s.Mon(0, F)!; c(s.D.Negated(f), "negated when Summoned"); s.D.ToHand(f, f); Go(s); s.D.RefreshPrompt(); s.Do(Act.Summon, F); Go(s); c(!s.D.Negated(f), "Normal Summoned again");
        });
        T("P3 Ninjitsu: only a Ninja that leaves a target; Traps tied to a monster", c =>
        {
            const string n = "Ninjitsu Art of Transformation";
            var s = T3(new[] { n, "Strike Ninja", "Armed Ninja", "Big Koala" }, none); Put(s, 0, "Strike Ninja"); Put(s, 0, "Armed Ninja"); SetTrap(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n); if (s.D.Pending is { Kind: Ask.Pick } p) c(p.Options.All(o => o.Card?.Name != "Armed Ninja"), "Armed Ninja leaves nothing to Summon");
            Go(s, "Strike Ninja", "Big Koala"); c(s.Mon(0, "Big Koala") is { } k0, "Koala Summoned"); var trap = s.D.P(0).SpellsOnField.First(); s.D.Destroy(s.Mon(0, "Big Koala")!); Go(s); c(trap.Loc == Loc.Spell, "Ninjitsu stays when its monster goes");
            foreach (var (t, m, bounceStays) in new[] { ("Escape from the Dark Dimension", Skull, true), ("Release from Stone", "Giant Soldier of Stone", true), ("Birthright", Skull, false) })
                foreach (bool bounce in new[] { true, false })
                {
                    var u = T3(new[] { t, m }, none); if (t == "Birthright") Gy(u, 0, m); else u.D.Banish(u.D.P(0).Deck.First(x => x.Name == m)); var tr = SetTrap(u, 0, t); u.D.RefreshPrompt(); Use(u, t, m); var mon = u.Mon(0, m)!;
                    if (bounce) u.D.ToHand(mon, mon); else u.D.Destroy(mon); Go(u); c((tr.Loc == Loc.Spell) == (bounce && bounceStays), $"{t}, monster {(bounce ? "bounced" : "destroyed")}: Trap {tr.Loc}");
                }
        });
        T("P3 \"cannot be Tributed for a Tribute Summon\" still pays costs", c =>
        {
            const string Goat = "Scapegoat", Art = "Spiritual Earth Art - Kurogane", Gol = "Giant Soldier of Stone";
            var s = T3(new[] { Goat, Art, Gol, "Summoned Skull" }, none); Hand(s, 0, Goat); Use(s, Goat); Until(s, 0); Gy(s, 0, Gol); SetTrap(s, 0, Art); Hand(s, 0, Skull); s.D.RefreshPrompt();
            c(Acts(s, Art), "Kurogane with a Sheep Token"); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Skull), "no Tribute Summon with it");
            var m = T3(new[] { "Mist Archfiend", "Cannon Soldier" }, none); Hand(m, 0, "Mist Archfiend"); m.D.RefreshPrompt(); m.Do(Act.Summon, "Mist Archfiend"); Go(m); var mist = m.Mon(0, "Mist Archfiend")!; c(m.D.SummonTributes(0).Contains(mist), "Mist Archfiend has no Tribute limit"); m.EndTurn(); Go(m); c(mist.Loc == Loc.Grave && Lp(m, 0) == 7000, $"still pays for it in the End Phase: {mist.Loc} {Lp(m, 0)}");
            var r = T3(new[] { "Archfiend's Roar", "Vilepawn Archfiend", "Cannon Soldier" }, none); Gy(r, 0, "Vilepawn Archfiend"); Put(r, 0, "Cannon Soldier"); SetTrap(r, 0, "Archfiend's Roar"); Use(r, "Archfiend's Roar", "Vilepawn Archfiend"); var sk = r.Mon(0, "Vilepawn Archfiend"); c(sk != null && !r.D.Tributable(0).Contains(sk), "Archfiend's Roar: cannot be Tributed by anything");
        });
        T("P3 Reasoning, Question and Conscription under a partial Summon lock", c =>
        {
            foreach (var n in new[] { "Reasoning", "Question", "Conscription" })
                foreach (var m in new[] { "Shining Angel", Skull })
                {
                    var s = T3(new[] { n, m, m }, new[] { m }); foreach (var p in s.D.Players) foreach (var k in p.Deck.Where(x => x.Data.IsMonster && x.Name != m).ToList()) s.D.Banish(k); foreach (var k in s.D.P(1).Hand.Where(x => x.Name == m).ToList()) s.D.ToDeck(k); Gy(s, 0, m); if (n == "Conscription") SetTrap(s, 0, n); else Hand(s, 0, n);
                    s.D.Linger(int.MaxValue, (q, x, p) => q == Q.SpecialSummon && x != null && x.Data.Attribute != "LIGHT"); s.D.RefreshPrompt(); c(Acts(s, n) == (m != Skull || n == "Conscription"), $"{n}, only LIGHT may be Summoned, {m}: offered {Acts(s, n)}; their Deck {string.Join(",", s.D.P(1).Deck.Select(k => k.Name).Distinct())} {s.D.Pending}");
                }
        });
        T("P3 no cost paid for a Special Summon that can't happen", c =>
        {
            void No(string n, string[] deck, Action<Sc> board) { foreach (bool locked in new[] { false, true }) { var s = T3(deck.Prepend(n).ToArray(), new[] { Neo }); board(s); if (locked) NoSpecial(s); s.D.RefreshPrompt(); c(Acts(s, n) != locked, $"{n}, locked {locked}"); } }
            No("Release Restraint", new[] { "Gearfried the Iron Knight", "Gearfried the Swordmaster" }, s => { Put(s, 0, "Gearfried the Iron Knight"); Hand(s, 0, "Release Restraint"); });
            No("Sage's Stone", new[] { "Dark Magician Girl", "Dark Magician" }, s => { Put(s, 0, "Dark Magician Girl"); Hand(s, 0, "Sage's Stone"); });
            No("Carboneddon", new[] { "Luster Dragon" }, s => Gy(s, 0, "Carboneddon"));
            No("Valhalla, Hall of the Fallen", new[] { "Shining Angel" }, s => { Hand(s, 0, "Shining Angel"); SetTrap(s, 0, "Valhalla, Hall of the Fallen", true); });
            No("Metal Reflect Slime", none, s => SetTrap(s, 0, "Metal Reflect Slime"));
            No("The Agent of Creation - Venus", new[] { "Mystical Shine Ball" }, s => Put(s, 0, "The Agent of Creation - Venus"));
            No("Fulfillment of the Contract", new[] { "Black Luster Soldier" }, s => { Gy(s, 0, "Black Luster Soldier"); s.D.Flags[$"proper{s.D.P(0).Grave[0].Uid}"] = 1; Hand(s, 0, "Fulfillment of the Contract"); });
        });
        T("P3 once per turn per copy: Valhalla, Card Shuffle, Lightsworn mill, Kuribee; Kuriboh names", c =>
        {
            const string Sh = "Card Shuffle"; var s = T3(new[] { Sh, Sh }, none); SetTrap(s, 0, Sh, true); SetTrap(s, 0, Sh, true); s.D.RefreshPrompt(); Use(s, Sh); s.D.RefreshPrompt(); c(Acts(s, Sh), "second Card Shuffle"); Use(s, Sh); s.D.RefreshPrompt(); c(!Acts(s, Sh) && Lp(s, 0) == 7400, $"each once: LP {Lp(s, 0)}");
            const string Ly = "Lyla, Lightsworn Sorceress"; var l = T3(new[] { Ly, Ly }, none); Put(l, 0, Ly); Put(l, 0, Ly); int d = l.D.P(0).Deck.Count; l.EndTurn(); Go(l); c(d - l.D.P(0).Deck.Count == 6, $"two Lylas mill {d - l.D.P(0).Deck.Count}");
            foreach (var k in new[] { "Kuribah", "Kuribee", "Kuribeh", "Kuriboo" }) { var u = T3(new[] { k }, none); c(Put(u, 0, k).In("Kuriboh"), k + " is a Kuriboh card"); }
        });
        T("P3 a monster that left and came back is a new card (tied Traps, End Phase effects, negation)", c =>
        {
            foreach (var (t, m) in new[] { ("Escape from the Dark Dimension", "Kuriboh"), ("Release from Stone", "Giant Soldier of Stone"), ("Ninjitsu Art of Transformation", "Silver Fang") })
            {
                var u = T3(new[] { t, m, "Strike Ninja", Mst }, none); if (t[0] == 'N') Put(u, 0, "Strike Ninja"); else u.D.Banish(u.D.P(0).Deck.First(x => x.Name == m)); var tr = SetTrap(u, 0, t); u.D.RefreshPrompt(); Use(u, t, "Strike Ninja", m); var mon = u.Mon(0, m)!;
                u.D.ToHand(mon, mon); Go(u); u.D.RefreshPrompt(); u.Do(Act.Summon, m); Go(u); c(tr.Loc == Loc.Spell, t + " still there"); u.D.Destroy(tr); Go(u); c(mon.Loc == Loc.Monster, $"{t} gone: the new {m} stays, {mon.Loc}");
            }
            var r = T3(new[] { "Archfiend's Roar", "Vilepawn Archfiend" }, none); Gy(r, 0, "Vilepawn Archfiend"); SetTrap(r, 0, "Archfiend's Roar"); Use(r, "Archfiend's Roar", "Vilepawn Archfiend"); var v = r.Mon(0, "Vilepawn Archfiend")!; r.D.ToHand(v, v); Go(r); r.D.RefreshPrompt(); r.Do(Act.Summon, v.Name); Go(r); r.EndTurn(); Go(r); c(v.Loc == Loc.Monster, $"Archfiend's Roar, End Phase: {v.Loc}");
            var g = T3(new[] { Kuri }, none); var k = g.D.P(0).Deck.First(x => x.Name == Kuri); g.D.Flags[$"neg{k.Uid}"] = 1; g.D.ToHand(k, k); c(!g.D.Negated(k), "negated in the Deck, then in the hand");
        });
        T("P3 Tribute Summon limits: Soul Exchange, Gangi'el, Rock-Lizard, Musasabi, Fox Fire; Shield & Sword", c =>
        {
            bool Sum(Sc s, string n) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == n); }
            const string G = "Cosmic Horror Gangi'el", R = "Phantom Beast Rock-Lizard", Gaz = "Gazelle the King of Mythical Beasts";
            foreach (var n in new[] { "Fox Fire", "Nimble Musasabi" })
            {
                var f = T3(new[] { n, Skull }, none); var m = Put(f, 0, n); Hand(f, 0, Skull); c(!Sum(f, Skull), n + " no Tribute Summon"); c(f.D.Tributable(0).Contains(m), n + " pays costs"); m.FaceUp = false; c(Sum(f, Skull), n + " face-down has no effect");
            }
            var g = T3(new[] { G, Kuri, Neo }, new[] { "Fox Fire" }); Put(g, 0, Kuri); Put(g, 0, Neo); g.D.TakeControl(Put(g, 1, "Fox Fire"), 0); Hand(g, 0, G); c(Sum(g, G), "Gangi'el with 2 of yours"); 
            var h = T3(new[] { G }, new[] { Neo }); h.D.TakeControl(Put(h, 1, Neo), 0); Hand(h, 0, G); c(Sum(h, G), "Gangi'el with 1 the opponent owns");
            var r1 = T3(new[] { R, Kuri }, none); Put(r1, 0, Kuri); Hand(r1, 0, R); c(!Sum(r1, R), "Rock-Lizard with 1 Kuriboh"); var gz = T3(new[] { R, Gaz, Kuri }, none); Put(gz, 0, Kuri); Put(gz, 0, Gaz); Hand(gz, 0, R); c(Sum(gz, R), "with Gazelle");
            if (Sum(gz, R)) { gz.Do(Act.Summon, R); Pick(gz, Gaz); Go(gz); c(gz.Mon(0, R) != null && gz.Mon(0, Kuri) != null, "Gazelle alone pays"); }
            const string SS = "Shield & Sword"; var s = T3(new[] { SS, SS, Neo }, none); var w = Put(s, 0, Neo); foreach (int atk in new[] { 1000, 1700 }) { Hand(s, 0, SS); Use(s, SS); c(s.D.Atk(w) == atk, $"Shield & Sword {s.D.Atk(w)}, want {atk}"); }
            var q = T3(new[] { "Conscription" }, none); SetTrap(q, 0, "Conscription"); foreach (var x in q.D.P(1).Deck.Where(x => x.Data.IsMonster).Skip(1).ToList()) q.D.Banish(x); q.D.Banish(q.D.P(1).Deck.First(x => x.Data.IsMonster)); if (q.D.P(1).Deck.Count > 0) { q.D.RefreshPrompt(); c(Acts(q, "Conscription"), "Conscription, no monster in their Deck"); }
        });
        T("P3 Ninjitsu Art of Transformation", c =>
        {
            const string n = "Ninjitsu Art of Transformation", Gaz = "Gazelle the King of Mythical Beasts";
            var s = T3(new[] { n, "Strike Ninja", Gaz, Neo, Neo, Neo, Neo }, none); var g = s.D.P(0).Deck.First(k => k.Name == Gaz); Put(s, 0, "Strike Ninja"); for (int i = 0; i < 4; i++) Put(s, 0, Neo); var t = SetTrap(s, 0, n); s.D.RefreshPrompt();
            c(Acts(s, n), "a full field: the Tribute frees a zone"); Use(s, n, "Strike Ninja", Gaz); c(g.Loc == Loc.Monster, "Level 4 for a Level 4 Ninja"); s.D.Destroy(t); Go(s); c(g.Loc == Loc.Grave, "destroyed with it");
        });
        T("P3 plain once per turn counts per copy", c =>
        {
            var s = T3(new[] { "Card Trader", "Card Trader", Kuri, Neo, Pot }, none); SetTrap(s, 0, "Card Trader", true); SetTrap(s, 0, "Card Trader", true); Hand(s, 0, Kuri, Neo, Pot); int drew = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Drew && e.Player == 0) drew++; };
            s.EndTurn(); Go(s); s.EndTurn(); for (int i = 0; i < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; i++) { if (p.Kind == Ask.Pick) s.D.Submit(new Command(p.Player, new[] { 0 })); else Go1(s); } c(drew == 3, $"two Card Traders: draw + 2, got {drew}");
            var t = T3(new[] { "Volcanic Shell", "Volcanic Shell", "Volcanic Shell" }, none); Gy(t, 0, "Volcanic Shell"); Gy(t, 0, "Volcanic Shell"); Use(t, "Volcanic Shell"); t.D.RefreshPrompt(); c(!Acts(t, "Volcanic Shell"), "no third in the Deck"); c(Lp(t, 0) == 7500, "paid 500");
            var u = T3(new[] { "Lighten the Load", "Lighten the Load", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon" }, none); SetTrap(u, 0, "Lighten the Load", true); SetTrap(u, 0, "Lighten the Load", true); Hand(u, 0, "Blue-Eyes White Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon");
            Use(u, "Lighten the Load"); u.D.RefreshPrompt(); c(Acts(u, "Lighten the Load"), "the second copy"); Use(u, "Lighten the Load"); u.D.RefreshPrompt(); c(!Acts(u, "Lighten the Load"), "each once");
        });
        T("P3 lasting effects end when the monster leaves (Blizzard Dragon, Raging Cloudian)", c =>
        {
            const string n = "Blizzard Dragon";
            var s = T3(new[] { n }, new[] { Skull }); Put(s, 0, n); var k = Put(s, 1, Skull); Use(s, n, Skull); s.EndTurn(); Go(s); c(!CanHit(s, Skull), "frozen"); s.D.ToHand(k, k); Go(s); s.D.Place(k, 1, Loc.Monster); k.FaceUp = true; c(CanHit(s, Skull), "a new Summon is free");
        });
    }
}
