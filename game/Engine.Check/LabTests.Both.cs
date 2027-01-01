using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 2026-12-23 report: Spear Cretin did nothing. "After this card is flipped, when it is sent to the GY" when the attack that flips it
/// also destroys it, and every "each player ..." revive / search / banish card with something to work on for one player only.
static partial class LabTests
{
    static void Both(Action<string, Action<Action<bool, string>>> T)
    {
        const string Cretin = "Spear Cretin", Skull = "Summoned Skull", Kuri = "Kuriboh", Thunder = "The Immortal of Thunder", Axe = "Axe Raider";
        string[] sides = { "nobody", "owner", "opponent", "both" };
        bool Mine(string w) => w is "owner" or "both"; bool Theirs(string w) => w is "opponent" or "both";
        string Field(Sc s, int p) => string.Join(",", s.D.P(p).MonstersOnField.Select(m => m.Name + (m.FaceUp ? "" : "(set)")));

        foreach (var how in new[] { "flipped and destroyed by an attack", "Flip Summoned, then destroyed", "flipped by Ceasefire, then destroyed" })
            T($"Both Spear Cretin {how}", c =>
            {
                foreach (int own in new[] { 0, 1 }) foreach (var w in sides)
                {
                    var cards = new[] { Cretin, Skull, Neo, "Ceasefire", "Dark Hole" };
                    var s = T3(cards, cards);
                    int turn = how.StartsWith("Flip S") ? own : 1 - own;
                    if (s.D.TurnPlayer != turn) { Until(s, turn); foreach (var p in s.D.Players) { Hand(s, p.Index); foreach (var g in p.Grave.ToList()) { p.Grave.Remove(g); g.Loc = Loc.Deck; p.Deck.Add(g); } } }
                    Put(s, own, Cretin, set: true);
                    if (Mine(w)) Gy(s, own, Skull); if (Theirs(w)) Gy(s, 1 - own, Skull);
                    s.D.RefreshPrompt();
                    if (how.StartsWith("flipped and")) { Put(s, 1 - own, Neo); Hit(s, Neo, Cretin, Skull, Cretin, Skull); }
                    else
                    {
                        if (how.StartsWith("Flip S")) { s.Do(Act.FlipSummon, Cretin); Go(s); } else { SetTrap(s, turn, "Ceasefire"); Use(s, "Ceasefire"); }
                        Hand(s, turn, "Dark Hole"); Use(s, "Dark Hole", Skull, Mine(w) ? Skull : Cretin, Skull);
                    }
                    c(s.Mon(own, Mine(w) ? Skull : Cretin) != null, $"P{own}, monsters in the GY of {w}: its owner has {Field(s, own)}");
                    c((s.Mon(1 - own, Skull) != null) == Theirs(w), $"P{own}, monsters in the GY of {w}: the other player has {Field(s, 1 - own)}");
                }
            });
        T("Both Spear Cretin: not flipped, or no longer that card", c =>
        {
            var s = T3(new[] { Cretin, Skull }, new[] { Skull }); var cr = Put(s, 0, Cretin, set: true); Gy(s, 0, Skull); Gy(s, 1, Skull); s.D.RefreshPrompt();
            s.D.Destroy(cr).GetAwaiter(); Go(s, Skull, Skull); c(Field(s, 0) == "" && Field(s, 1) == "", $"destroyed face-down: nothing ({Field(s, 0)} | {Field(s, 1)})");
            var h = T3(new[] { Cretin, Skull }, new[] { Skull }); var ch = FlipIt(h, Cretin); Gy(h, 0, Skull); Gy(h, 1, Skull);
            h.D.ToHand(ch).GetAwaiter(); Go(h); h.D.Discard(0, new[] { ch }).GetAwaiter(); Go(h, Skull, Skull); c(ch.Loc == Loc.Grave && Field(h, 0) == "" && Field(h, 1) == "", $"flipped, back to the hand, discarded: nothing ({Field(h, 0)} | {Field(h, 1)})");
            // killed by an attack while Set, brought back by itself: a new card, not flipped
            var b = T3(new[] { Neo, Skull }, new[] { Cretin }); var cb = Put(b, 1, Cretin, set: true); Put(b, 0, Neo); b.D.RefreshPrompt(); Hit(b, Neo, Cretin, Cretin, "Face-down Defense"); c(cb.Loc == Loc.Monster && !cb.FaceUp, $"back Set ({Field(b, 1)})");
            Gy(b, 0, Skull); b.D.Destroy(cb).GetAwaiter(); Go(b, Skull, Cretin); c(cb.Loc == Loc.Grave && b.Mon(0, Skull) == null, $"destroyed face-down again: nothing ({Field(b, 0)} | {Field(b, 1)})");
        });
        T("Both The Immortal of Thunder: +3000, then -5000", c =>
        {
            foreach (int lp in new[] { 8000, 4000, 1500 })
            {
                var s = T3(new[] { Neo }, new[] { Thunder }); Put(s, 1, Thunder, set: true); Put(s, 0, Neo); s.D.P(1).Lp = lp; s.D.RefreshPrompt(); Hit(s, Neo, Thunder);
                c(Lp(s, 1) == Math.Max(0, lp - 2000), $"flipped and destroyed by the same attack at {lp} LP: {Lp(s, 1)}"); c(s.D.Over == (lp <= 2000), $"over at {lp}: {s.D.Over}");
            }
            var u = T3(new[] { Thunder }, new[] { Kuri }); var t = FlipIt(u, Thunder); u.D.ToHand(t).GetAwaiter(); Go(u); c(Lp(u, 0) == 11000, $"back to the hand: only +3000 ({Lp(u, 0)})"); u.D.Discard(0, new[] { t }).GetAwaiter(); Go(u); c(Lp(u, 0) == 11000, $"discarded later: no loss ({Lp(u, 0)})");
        });
        T("Both The Shallow Grave: one GY, and one that can't be Summoned", c =>
        {
            const string G = "The Shallow Grave", Ritual = "Black Luster Soldier";
            var s = T3(new[] { G, Skull }, new[] { Skull }); Hand(s, 0, G); Gy(s, 0, Skull); Use(s, G, Skull); c(s.Mon(0, Skull) is { FaceUp: false } && Field(s, 1) == "", $"only yours: {Field(s, 0)} | {Field(s, 1)}");
            var r = T3(new[] { G, Ritual }, new[] { Skull }); Hand(r, 0, G); Gy(r, 0, Ritual); Gy(r, 1, Skull); c(!Can(r, G), "only a Ritual Monster never Ritual Summoned in yours: not offered");
        });

        T("Both flipped: the review's boards (2026-12-23)", c =>
        {
            const string Hole = "Dark Hole", Drill = "Drillroid", Sasuke = "Ninja Grandmaster Sasuke", Beetle = "Bombardment Beetle", Bug = "Man-Eater Bug";
            var f = T3(new[] { Cretin, Hole, Skull }, new[] { Skull }); FlipIt(f, Cretin); for (int i = 0; i < 5; i++) Put(f, 1, "Mystical Elf"); Gy(f, 0, Skull); Gy(f, 1, Skull); Hand(f, 0, Hole); Use(f, Hole, Skull, Skull);
            c(f.Mon(0, Skull) != null && f.Mon(1, Skull) != null, $"Dark Hole, their field was full: {Field(f, 0)} | {Field(f, 1)}");
            var g = T3(new[] { Cretin, Hole, Skull }, new[] { Skull }); FlipIt(g, Cretin); Put(g, 0, Skull); Put(g, 1, Skull); Hand(g, 0, Hole); Use(g, Hole, Skull, Skull);
            c(g.Mon(0, Skull) != null && g.Mon(1, Skull) != null, $"monsters destroyed beside it can be picked: {Field(g, 0)} | {Field(g, 1)}");
            foreach (var n in new[] { Thunder, Bug, Cretin })
            {
                var s = T3(new[] { Drill, Skull }, new[] { n, Skull }); Put(s, 0, Drill); Put(s, 1, n, set: true); Gy(s, 0, Skull); Gy(s, 1, Skull); int flips = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Flipped) flips++; };
                Hit(s, Drill, n, n == Bug ? Drill : Skull, Skull); c(flips == 1, $"Drillroid on a Set {n}: Flip effect {flips}x");
                if (n == Thunder) c(Lp(s, 1) == 6000, $"+3000 -5000: {Lp(s, 1)}"); if (n == Bug) c(s.Mon(0, Drill) == null, "Man-Eater Bug destroys Drillroid"); if (n == Cretin) c(s.Mon(0, Skull) != null && s.Mon(1, Skull) != null, "both revive");
            }
            var t = T3(new[] { Neo, Sasuke }, new[] { Thunder, Kuri }); Put(t, 0, Neo); Put(t, 0, Sasuke); var th = Put(t, 1, Thunder, set: true); Put(t, 1, Kuri, set: true); t.D.Flip(th).GetAwaiter(); Go(t); th.Defense = true; int lp = Lp(t, 1);
            Hit(t, Neo, Kuri); Hit(t, Sasuke, Thunder); c(lp == 11000 && Lp(t, 1) == 6000, $"a Set monster attacked before it: {lp} -> {Lp(t, 1)}");
            foreach (var n in new[] { Thunder, Cretin })
            {
                var s = T3(new[] { Beetle, Skull }, new[] { n, Skull }); var k = Put(s, 1, n, set: true); Gy(s, 0, Skull); Gy(s, 1, Skull); FlipIt(s, Beetle, n, Skull, Skull);
                c(k.Loc == Loc.Grave && Lp(s, 1) == 8000 && s.Mon(0, Skull) == null && s.Mon(1, Skull) == null, $"Bombardment Beetle on {n}, no effect: {k.Loc} {Lp(s, 1)} {Field(s, 0)} | {Field(s, 1)}");
            }
            // a battle where both fall: the attacker is in the GY too when they choose
            var b = T3(new[] { Cretin, Kuri }, new[] { Cretin }); foreach (int p in new[] { 0, 1 }) { var k = Put(b, p, Cretin); k.Vars["turnedup"] = 1; } b.D.RefreshPrompt(); Hit(b, Cretin, Cretin, Cretin, Cretin);
            c(b.D.P(0).MonstersOnField.Count() == 1 && b.D.P(1).MonstersOnField.Count() == 1, $"two Cretins in a tie: {Field(b, 0)} | {Field(b, 1)}");
        });

        // ---- the other cards that work on both players, with something for one of them only: that one still gets it
        void Row(string card, string what, string[] stock, Action<Sc, int> give, Action<Sc> run, Func<Sc, int, bool> got) => T($"Both {card}", c =>
        {
            foreach (var w in new[] { "owner", "opponent", "both" })
            {
                var s = T3(stock.Prepend(card).ToArray(), stock);
                if (Mine(w)) give(s, 0); if (Theirs(w)) give(s, 1);
                s.D.RefreshPrompt();
                try { run(s); } catch (Exception e) { c(false, $"{w}: {e.Message}"); continue; }
                c(got(s, 0) == Mine(w), $"{what} for {w}: you {got(s, 0)}"); c(got(s, 1) == Theirs(w), $"{what} for {w}: the opponent {got(s, 1)}");
            }
        });
        void Out(Sc s, int p, string n) { var k = Gy(s, p, n); s.D.P(p).Grave.Remove(k); k.Loc = Loc.Banished; k.FaceUp = true; s.D.P(p).Banished.Add(k); }
        void InHand(Sc s, int p, string n) { var k = s.D.P(p).Deck.First(x => x.Name == n); s.D.P(p).Deck.Remove(k); k.Loc = Loc.Hand; s.D.P(p).Hand.Add(k); }
        void Play(Sc s, string n) { InHand(s, 0, n); Use(s, n, Skull, Skull); }
        bool Up(Sc s, int p, string n) => s.Mon(p, n) != null;
        Row("Dimension Fusion", "banished", new[] { Skull }, (s, p) => Out(s, p, Skull), s => Play(s, "Dimension Fusion"), (s, p) => Up(s, p, Skull));
        Row("Dimension Jar", "a monster to banish", new[] { Skull }, (s, p) => Gy(s, p, Skull), s => FlipIt(s, "Dimension Jar", Skull, Skull), (s, p) => s.D.P(p).Banished.Any(k => k.Name == Skull));
        Row("Familiar Knight", "a Level 4 in the hand", new[] { Axe, Neo }, (s, p) => InHand(s, p, Axe), s =>
        {
            Put(s, 0, "Familiar Knight"); Put(s, 1, Neo); s.EndTurn(); Go(s);
            foreach (var pl in s.D.Players) foreach (var k in pl.Hand.Where(k => k.Name != Axe).ToList()) { pl.Hand.Remove(k); k.Loc = Loc.Deck; pl.Deck.Add(k); }
            Hit(s, Neo, "Familiar Knight", Axe, Axe);
        }, (s, p) => Up(s, p, Axe));
        Row("Battle of Sleeping Spirits", "destroyed by battle", new[] { Kuri, Neo }, (s, p) => { var k = Gy(s, p, Kuri); s.D.Flags[$"battledead{p}_{k.Uid}"] = s.D.Turn; }, s => { InHand(s, 0, "Battle of Sleeping Spirits"); Use(s, "Battle of Sleeping Spirits", Kuri, Kuri); }, (s, p) => Up(s, p, Kuri));
        Row("Soul Demolition", "a monster in the GY", new[] { Skull, Kuri }, (s, p) => Gy(s, p, Skull), s => { SetTrap(s, 0, "Soul Demolition", up: true); Put(s, 0, Kuri); Use(s, "Soul Demolition", Skull, Skull); }, (s, p) => s.D.P(p).Banished.Any(k => k.Name == Skull));
        T("Both The Grave of Enkindling: their GY empty", c =>
        {
            const string G = "The Grave of Enkindling";
            var s = T3(new[] { Neo, Kuri }, new[] { G, Kuri }); SetTrap(s, 1, G); Put(s, 1, Kuri); Put(s, 0, Neo); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Neo, Kuri);
            Until(s, G); Go(s, Kuri); c(s.Mon(1, Kuri) is { Defense: true } && s.D.P(0).MonstersOnField.Count() == 1, $"only the player with a monster: {Field(s, 1)} | {Field(s, 0)}");
        });
        T("Both Triggered Summon, Magician's Circle: one player has the monster", c =>
        {
            const string Tr = "Triggered Summon", Ci = "Magician's Circle", Magi = "Dark Magician Girl";
            foreach (int who in new[] { 0, 1 })
            {
                var s = T3(new[] { Tr, Axe }, new[] { "Monster Reborn", Skull, Axe }); Until(s, 1); Hand(s, 0); Hand(s, 1, "Monster Reborn"); InHand(s, who, Axe); SetTrap(s, 0, Tr); Gy(s, 1, Skull); s.D.RefreshPrompt();
                s.Do(Act.Activate, "Monster Reborn"); for (int i = 0; i < 9 && !Offers(s, Tr); i++) { if (s.Has(Ask.Respond)) s.Pass(); else if (s.Has(Ask.Pick)) s.Pick(Skull); else s.AttackPos(); }
                s.Respond(Tr); Go(s, Axe); c(Up(s, who, Axe) && !Up(s, 1 - who, Axe), $"Triggered Summon, P{who} has it: {Field(s, 0)} | {Field(s, 1)}");
            }
            var m = T3(new[] { Ci, Magi }, new[] { Neo }); SetTrap(m, 0, Ci); foreach (var k in m.D.P(1).Deck.Where(k => k.Data.Race == "Spellcaster").ToList()) { m.D.P(1).Deck.Remove(k); k.Loc = Loc.Banished; m.D.P(1).Banished.Add(k); }
            Put(m, 0, "Mystical Elf"); m.D.RefreshPrompt(); m.Do(Act.ToBattle); Go(m); m.Do(Act.Attack, "Mystical Elf"); Until(m, Ci); Go(m, Magi); c(m.D.P(0).MonstersOnField.Count() == 2 && !m.D.P(1).MonstersOnField.Any(), $"Magician's Circle: {Field(m, 0)} | {Field(m, 1)}");
        });
    }
}
