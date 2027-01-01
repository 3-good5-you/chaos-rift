using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 5: every card of the groups "Burn / LP" and "Draw / search" against its text, plus the rules they
/// share with other cards: skipped Draw Phases, "each time a Spell Card is activated", losing LP, locked Spell & Trap Zones.
static partial class LabTests
{
    static int HandN(Sc s, int p) => s.D.P(p).Hand.Count;
    static int DeckN(Sc s, int p) => s.D.P(p).Deck.Count;
    static void TrimDeck(Sc s, int p, int n) { var d = s.D.P(p).Deck; d.RemoveRange(n, d.Count - n); s.D.RefreshPrompt(); }
    static void OnTop(Sc s, int p, params string[] names)
    {
        var d = s.D.P(p).Deck;
        foreach (var n in names.Reverse()) { var c = d.First(k => k.Name == n); d.Remove(c); d.Insert(0, c); }
    }
    /// Is `card` offered to activate now?
    static bool Can(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
    static void Step(Sc s) { var p = s.D.Pending!; if (p.Kind == Ask.Pick && p.Min > 1) s.D.Submit(new Command(p.Player, Enumerable.Range(0, p.Min).ToArray())); else Go1(s); }
    static bool CanRespond(Sc s, string card) => s.Has(Ask.Respond) && Offers(s, card);
    /// Activate `first`, then chain the others in this order (each player's own window), and let it all resolve.
    static Sc Chain(Sc s, string first, params string[] rest)
    {
        s.D.RefreshPrompt(); s.Do(Act.Activate, first);
        foreach (var r in rest)
        {
            for (int g = 0; g < 20 && !CanRespond(s, r); g++) Step(s);
            s.Respond(r);
        }
        return Go(s);
    }
    static bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(c => c.Name == n);
    static bool Holds(Sc s, int p, string n) => s.D.P(p).Hand.Any(c => c.Name == n);

    static void Patch5(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Pot = "Pot of Greed", Jam = "Magic Jammer", Hinotama = "Hinotama", Macro = "Macro Cosmos",
            Decree = "Royal Decree", Cards = "Mystical Cards of Light", Lock = "Deck Lockdown", Sanct = "Protector of the Sanctuary", BE = "Blue-Eyes White Dragon", Order = "Imperial Order";
        string[] none = Array.Empty<string>();

        // ------------------------------------------------------------------ 08 burn / LP

        T("P5 Dark Room of Nightmare", c =>
        {
            const string R = "Dark Room of Nightmare";
            var s = T3(new[] { R, R, Hinotama, Hinotama, Skull }, new[] { Hinotama }); SetTrap(s, 0, R, true); Hand(s, 0, Hinotama, Hinotama); Use(s, Hinotama); c(Lp(s, 1) == 8000 - 500 - 300, $"+300: {Lp(s, 1)}");
            SetTrap(s, 0, R, true); Use(s, Hinotama); c(Lp(s, 1) == 7200 - 500 - 600, $"two copies, once each: {Lp(s, 1)}");
            Put(s, 0, Skull); Direct(s, Skull); c(Lp(s, 1) == 6100 - 2500, $"battle damage: nothing more ({Lp(s, 1)})");
            Until(s, 1); Hand(s, 1, Hinotama); Use(s, Hinotama); c(Lp(s, 0) == 7500, "your own damage: nothing");
        });
        T("P5 Secret Barrel", c =>
        {
            var s = T3(new[] { "Secret Barrel" }, new[] { Neo, Mst, Kuri }); SetTrap(s, 0, "Secret Barrel"); Hand(s, 1); c(!Can(s, "Secret Barrel"), "they have no cards");
            Put(s, 1, Neo); SetTrap(s, 1, Mst); Hand(s, 1, Kuri); Use(s, "Secret Barrel"); c(Lp(s, 1) == 7400, $"3 cards: {Lp(s, 1)}");
        });
        T("P5 Wave-Motion Cannon", c =>
        {
            const string W = "Wave-Motion Cannon";
            var s = T3(new[] { W, Decree }, new[] { Order, Mst }); Hand(s, 0, W); Use(s, W); c(!Can(s, W), "no Standby Phase has passed");
            Until(s, 1); c(!Acts(s, W), "not in their turn"); Until(s, 0); Until(s, 0); Use(s, W); c(Lp(s, 1) == 6000 && InGy(s, 0, W), $"2 of your Standby Phases: {Lp(s, 1)}");
            var u = T3(new[] { W, "Jar of Greed" }, new[] { Mst }); SetTrap(u, 0, "Jar of Greed"); Hand(u, 0, W); Use(u, W); Until(u, 0); Until(u, 0); SetTrap(u, 1, Mst); u.D.RefreshPrompt(); u.Do(Act.Activate, W); c(u.Has(Ask.Respond) && Offers(u, Mst), "its effect starts a chain"); Go(u); c(Lp(u, 1) == 6000, $"sent as the cost: {Lp(u, 1)}");
            var v = T3(new[] { W }, new[] { Order }); Hand(v, 0, W); Use(v, W); SetTrap(v, 1, Order, true); v.EndTurn(); Go(v); v.EndTurn(); Go(v); var o = v.D.P(1).Spells.FirstOrDefault(k => k?.Name == Order); if (o != null) v.D.Destroy(o).GetAwaiter(); Until(v, 0); Use(v, W); c(Lp(v, 1) == 6000 - 700, $"a Standby Phase under Imperial Order counts too: {Lp(v, 1)}");
        });
        T("P5 Poison of the Old Man", c =>
        {
            const string P = "Poison of the Old Man";
            var s = T3(new[] { P, P }, new[] { Mst }); Hand(s, 0, P, P); Use(s, P, "Gain 1200 LP"); c(Lp(s, 0) == 9200 && Lp(s, 1) == 8000, "gain"); Use(s, P, "Inflict 800 damage"); c(Lp(s, 0) == 9200 && Lp(s, 1) == 7200, "damage");
            var u = T3(new[] { P }, new[] { Mst }); Hand(u, 0, P); SetTrap(u, 1, Mst); u.D.RefreshPrompt(); u.Do(Act.Activate, P); c(u.Has(Ask.Choose), $"chosen at activation, before a response ({u.D.Pending})"); u.Opt("Inflict 800 damage"); Go(u); c(Lp(u, 1) == 7200, "and applied");
        });
        T("P5 Blast Held by a Tribute", c =>
        {
            const string B = "Blast Held by a Tribute";
            Sc Duel(SummonKind k, string trap = B) { var s = T3(new[] { B }, new[] { Skull, Neo, Elf }); SetTrap(s, 0, B); s.EndTurn(); Go(s); Put(s, 1, Skull).Summoned = k; Put(s, 1, Neo); Def(Put(s, 1, Elf)); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, "direct"); return s; }
            var a = Duel(SummonKind.Tribute); c(With(a, B), "offered"); c(a.Mon(1, Skull) == null && a.Mon(1, Neo) == null && a.Mon(1, Elf) != null && Lp(a, 1) == 7000 && Lp(a, 0) == 8000, $"Attack Position ones go, 1000 once: {Lp(a, 1)}");
            var b = Duel(SummonKind.Special); c(!With(b, B), "not for a Special Summoned attacker");
        });
        T("P5 Fuhma Shuriken", c =>
        {
            const string F = "Fuhma Shuriken", N = "Armed Ninja";
            var s = T3(new[] { F, N, Neo }, new[] { Mst }); var n = Put(s, 0, N); Put(s, 0, Neo); Hand(s, 0, F); s.D.RefreshPrompt(); int before = s.D.Atk(n); s.Do(Act.Activate, F); c(!s.Has(Ask.Pick) || s.D.Pending!.Options.All(o => o.Card?.Name == N), "only a Ninja"); Go(s); c(s.D.Atk(n) == before + 700, "+700");
            SetTrap(s, 1, Mst); Until(s, 1); Use(s, Mst, F); c(Lp(s, 1) == 7300 && Lp(s, 0) == 8000, $"700 to the opponent: {Lp(s, 1)}");
            var u = T3(new[] { F, N }, none); Hand(u, 0, F); c(!Can(u, F), "no Ninja: not offered");
        });
        T("P5 Spell Absorption", c =>
        {
            const string A = "Spell Absorption";
            var s = T3(new[] { A, Pot }, new[] { Jam, Kuri, Pot, Mst }); Hand(s, 0, A, Pot); Use(s, A); c(Lp(s, 0) == 8000, $"not for its own activation: {Lp(s, 0)}"); Use(s, Pot); c(Lp(s, 0) == 8500, $"a Spell: {Lp(s, 0)}");
            Until(s, 1); Hand(s, 1, Pot); Use(s, Pot); c(Lp(s, 0) == 9000, "the opponent's too");
            var u = T3(new[] { A, Pot }, new[] { Jam, Kuri }); SetTrap(u, 0, A, true); Hand(u, 0, Pot); SetTrap(u, 1, Jam); Hand(u, 1, Kuri); Chain(u, Pot, Jam); c(Lp(u, 0) == 8000, $"its activation was negated: {Lp(u, 0)}");
            var v = T3(new[] { A }, new[] { "Reload" }); Hand(v, 0, A); SetTrap(v, 1, "Reload"); Hand(v, 1, Elf); Chain(v, A, "Reload"); c(Lp(v, 0) == 8000 && InGy(v, 1, "Reload"), $"a Spell chained to its own activation: {Lp(v, 0)}");
            // only the EFFECT negated: the Spell was still activated
            var w = T3(new[] { A, "Offerings to the Doomed" }, new[] { "Freed the Matchless General" }); SetTrap(w, 0, A, true); Hand(w, 0, "Offerings to the Doomed"); var f = Put(w, 1, "Freed the Matchless General"); Use(w, "Offerings to the Doomed", "Freed the Matchless General"); c(f.Loc == Loc.Monster && Lp(w, 0) == 8500, $"its effect negated by Freed: still 500 ({Lp(w, 0)})");
            var y = T3(new[] { A, Pot }, new[] { "Dark Balter the Terrible" }); SetTrap(y, 0, A, true); Hand(y, 0, Pot); y.D.Linger(int.MaxValue, (q, k, p) => q == Q.Negate && k?.Name == Pot); Use(y, Pot); c(HandN(y, 0) == 0 && Lp(y, 0) == 8500, $"a Spell with its effect off: still 500 ({HandN(y, 0)}, {Lp(y, 0)})");
        });
        T("P5 Spell Counter siblings", c =>
        {
            foreach (var (n, up) in new[] { ("Royal Magical Library", true), ("Tower of Babel", false) })
            {
                int Ctr(Sc s) => s.D.FieldCards.First(k => k.Name == n).Vars.Where(k => k.Key.StartsWith("ctr:")).Sum(k => k.Value);
                var s = T3(new[] { n, Pot }, new[] { Jam, Kuri }); if (up) Put(s, 0, n); else SetTrap(s, 0, n, true); Hand(s, 0, Pot); SetTrap(s, 1, Jam); Hand(s, 1, Kuri); Chain(s, Pot, Jam); c(Ctr(s) == 0, $"{n}: negated activation, {Ctr(s)} counters");
                var u = T3(new[] { n, Pot }, none); if (up) Put(u, 0, n); else SetTrap(u, 0, n, true); Hand(u, 0, Pot); Use(u, Pot); c(Ctr(u) == 1, $"{n}: 1 counter ({Ctr(u)})");
            }
            var d = T3(new[] { "Curse of Darkness", Pot }, new[] { Jam, Kuri }); SetTrap(d, 0, "Curse of Darkness", true); Hand(d, 0, Pot); SetTrap(d, 1, Jam); Hand(d, 1, Kuri); Chain(d, Pot, Jam); c(Lp(d, 0) == 8000, $"Curse of Darkness: negated activation ({Lp(d, 0)})");
            var e = T3(new[] { "Chain Burst", Jam, Kuri }, none); var cb = SetTrap(e, 0, "Chain Burst"); Use(e, "Chain Burst"); c(Lp(e, 0) == 8000, "Chain Burst: not for itself");
            var g = T3(new[] { "Bountiful Artemis", Jam, Kuri }, new[] { Pot }); Put(g, 0, "Bountiful Artemis"); SetTrap(g, 0, Jam); Hand(g, 0, Kuri); Until(g, 1); Hand(g, 1, Pot); Hand(g, 0, Kuri); Chain(g, Pot, Jam); c(HandN(g, 0) == 1, $"Bountiful Artemis draws for a Counter Trap: {HandN(g, 0)}");
        });
        T("P5 Poison Fangs", c =>
        {
            const string F = "Poison Fangs", Beast = "Silver Fang";
            var s = T3(new[] { F, Beast, Neo }, new[] { Beast }); SetTrap(s, 0, F, true); var b = Put(s, 0, Beast); Put(s, 0, Neo); int atk = s.D.Atk(b); Direct(s, Beast); c(Lp(s, 1) == 8000 - atk - 500, $"a Beast: {Lp(s, 1)}"); int lp = Lp(s, 1); Direct(s, Neo); c(Lp(s, 1) == lp - 1700, "not another Type");
            var u = T3(new[] { F }, new[] { Beast }); SetTrap(u, 0, F, true); u.EndTurn(); Go(u); Put(u, 1, Beast); Direct(u, Beast); c(Lp(u, 0) == 8000 - atk && Lp(u, 1) == 8000, $"damage to you: nothing ({Lp(u, 0)})");
        });
        T("P5 D.D. Dynamite", c =>
        {
            var s = T3(new[] { "D.D. Dynamite", Neo }, new[] { Neo, Kuri }); SetTrap(s, 0, "D.D. Dynamite"); s.D.Banish(Gy(s, 0, Neo)).GetAwaiter(); c(!Can(s, "D.D. Dynamite"), "nothing of theirs banished"); s.D.Banish(Gy(s, 1, Neo)).GetAwaiter(); s.D.Banish(Gy(s, 1, Kuri)).GetAwaiter(); Use(s, "D.D. Dynamite"); c(Lp(s, 1) == 7400, $"{Lp(s, 1)}");
        });
        T("P5 Token Feastevil", c =>
        {
            const string F = "Token Feastevil";
            var s = T3(new[] { "Scapegoat", F }, new[] { F }); SetTrap(s, 1, F); SetTrap(s, 0, "Scapegoat"); c(!Can(s, F), "not without a Token Summon"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Scapegoat"); c(With(s, F), "offered"); c(!s.D.AllMonsters.Any() && Lp(s, 0) == 8000 - 1200 && Lp(s, 1) == 8000, $"4 Tokens: {Lp(s, 0)}");
            var u = T3(new[] { "Scapegoat", F, F }, none); SetTrap(u, 0, "Scapegoat"); SetTrap(u, 0, F); SetTrap(u, 0, F); u.D.RefreshPrompt(); u.Do(Act.Activate, "Scapegoat"); int used = 0; for (int g = 0; g < 40 && !u.Has(Ask.Main); g++) if (u.Has(Ask.Respond) && u.D.Chain.Count == 0 && Offers(u, F)) { used++; u.Respond(F); } else Go1(u);
            c(used == 1, $"no Token left: the second one is not offered ({used})");
        });
        T("P5 Kozaky's Self-Destruct Button", c =>
        {
            const string K = "Kozaky's Self-Destruct Button";
            var s = T3(new[] { K, Mst, "Heavy Storm" }, new[] { Mst }); SetTrap(s, 0, K); Hand(s, 0, "Heavy Storm"); Use(s, "Heavy Storm"); c(Lp(s, 0) == 7000 && Lp(s, 1) == 8000, $"you destroyed it: {Lp(s, 0)}");
            var u = T3(new[] { K }, new[] { Mst }); SetTrap(u, 0, K); u.EndTurn(); Go(u); Hand(u, 1, Mst); Use(u, Mst, K); c(Lp(u, 1) == 7000, $"they did: {Lp(u, 1)}");
        });
        T("P5 Magical Explosion", c =>
        {
            const string M = "Magical Explosion";
            var s = T3(new[] { M, Pot, Mst, Neo }, none); SetTrap(s, 0, M); Gy(s, 0, Neo); c(!Can(s, M), "no Spell in the GY"); Gy(s, 0, Pot); Gy(s, 0, Mst); Hand(s, 0, Elf); c(!Can(s, M), "a card in the hand"); Hand(s, 0); Use(s, M); c(Lp(s, 1) == 7600, $"{Lp(s, 1)}");
        });
        T("P5 Full Salvo", c =>
        {
            const string F = "Full Salvo";
            var s = T3(new[] { F, Neo, Kuri, Macro }, none); SetTrap(s, 0, F); Hand(s, 0); c(!Can(s, F), "an empty hand"); Hand(s, 0, Neo, Kuri); Use(s, F); c(Lp(s, 1) == 7600 && HandN(s, 0) == 0 && InGy(s, 0, Neo), $"{Lp(s, 1)}");
            var u = T3(new[] { F, Neo, Kuri, Macro }, none); SetTrap(u, 0, F); SetTrap(u, 0, Macro, true); Hand(u, 0, Neo, Kuri); if (Can(u, F)) Use(u, F); c(Lp(u, 1) == 8000 && HandN(u, 0) == 0, $"Macro Cosmos: banished, not sent to the GY ({Lp(u, 1)})");
        });
        T("P5 Royal Writ of Taxation", c =>
        {
            const string R = "Royal Writ of Taxation";
            Sc Duel(string card)
            {
                var s = T3(new[] { R, "Jar of Greed" }, new[] { card, card, Kuri }); SetTrap(s, 0, R); Hand(s, 1, card); OnTop(s, 1, card); c(!Can(s, R), "not in your own turn");
                s.D.RefreshPrompt(); s.Do(Act.EndTurn); for (int g = 0; g < 40 && !Offers(s, R); g++) Go1(s); s.Respond(R); Go(s); c(s.D.TurnPlayer == 1 && s.D.Phase == Phase.Main1, "used in their Standby Phase"); return s;
            }
            var a = Duel(Neo); Until(a, 0); c(Lp(a, 0) == 8000 && Lp(a, 1) == 8000, "not settled yet"); Until(a, 1); c(Lp(a, 1) == 7000 && Lp(a, 0) == 8000, $"never used: {Lp(a, 1)}");
            var b = Duel(Neo); b.D.RefreshPrompt(); b.Do(Act.Summon, Neo); Go(b); Until(b, 0); Until(b, 1); c(Lp(b, 0) == 7000 && Lp(b, 1) == 8000, $"Normal Summoned: {Lp(b, 0)}");
            var d = Duel(Neo); d.D.RefreshPrompt(); d.Do(Act.Set, Neo); Go(d); Until(d, 0); Until(d, 1); c(Lp(d, 1) == 7000, "a Set is no Normal Summon here");
            var e = Duel(Mst); Until(e, 0); foreach (var k in e.D.P(1).Hand.Where(k => k.Name == Mst).Take(1).ToList()) e.D.Place(k, 1, Loc.Spell); SetTrap(e, 0, "Jar of Greed"); e.D.RefreshPrompt(); bool used = false;
            e.Do(Act.EndTurn); for (int g = 0; g < 60 && !(e.Has(Ask.Main) && e.D.TurnPlayer == 1); g++) if (!used && e.D.TurnPlayer == 0 && e.D.Phase == Phase.End && e.Has(Ask.Respond) && Offers(e, Mst)) { used = true; e.Respond(Mst); } else Go1(e);
            c(used && Lp(e, 0) == 7000 && Lp(e, 1) == 8000, $"activated in your End Phase: {Lp(e, 0)} / {Lp(e, 1)} ({used})");
        });
        T("P5 Chain Detonation, Chain Healing", c =>
        {
            foreach (var (n, dmg) in new[] { ("Chain Detonation", true), ("Chain Healing", false) })
            {
                bool Paid(Sc s) => dmg ? Lp(s, 1) == 7500 && Lp(s, 0) == 8000 : Lp(s, 0) == 8500 && Lp(s, 1) == 8000;
                var s = T3(new[] { n }, none); var k = SetTrap(s, 0, n); Use(s, n); c(Paid(s) && k.Loc == Loc.Grave, $"{n} as Link 1: {k.Loc}");
                s = T3(new[] { n, "Reload", "Reload", "Reload", "Jar of Greed", "Jar of Greed", "Jar of Greed" }, none); k = SetTrap(s, 0, n); SetTrap(s, 0, "Jar of Greed"); Chain(s, "Jar of Greed", n); c(Paid(s) && k.Loc == Loc.Deck, $"{n} as Link 2: {k.Loc}");
                s = T3(new[] { n, "Jar of Greed", "Jar of Greed", "Jar of Greed" }, none); k = SetTrap(s, 0, n); for (int i = 0; i < 3; i++) SetTrap(s, 0, "Jar of Greed"); Chain(s, "Jar of Greed", "Jar of Greed", "Jar of Greed", n); c(Paid(s) && k.Loc == Loc.Hand, $"{n} as Link 4: {k.Loc}");
                s = T3(new[] { n, "Jar of Greed" }, new[] { Mst }); k = SetTrap(s, 0, n); SetTrap(s, 0, "Jar of Greed"); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, "Jar of Greed"); for (int g = 0; g < 20 && !Offers(s, n); g++) Go1(s); s.Respond(n); for (int g = 0; g < 20 && !Offers(s, Mst); g++) Go1(s); s.Respond(Mst); Go(s, n); c(Paid(s) && k.Loc == Loc.Grave, $"{n} destroyed in the chain stays in the GY: {k.Loc}");
            }
        });
        T("P5 Chain Strike, Accumulated Fortune", c =>
        {
            const string S = "Chain Strike", F = "Accumulated Fortune", J = "Jar of Greed";
            var s = T3(new[] { S, J }, none); SetTrap(s, 0, S); SetTrap(s, 0, J); c(!Can(s, S), "not as Link 1"); Chain(s, J, S); c(Lp(s, 1) == 7200, $"Link 2: {Lp(s, 1)}");
            var u = T3(new[] { S, J, J }, none); SetTrap(u, 0, S); SetTrap(u, 0, J); SetTrap(u, 0, J); u.D.RefreshPrompt(); u.Do(Act.Activate, J); for (int g = 0; g < 20 && !Offers(u, J); g++) Go1(u); u.Respond(J); bool off = false; for (int g = 0; g < 20 && !u.Has(Ask.Main); g++) { off |= u.D.Chain.Count == 2 && Offers(u, S); Go1(u); } c(!off, "two cards with the same name in the chain");
            var f = T3(new[] { F, J, "Dust Tornado" }, new[] { Mst }); SetTrap(f, 0, J); SetTrap(f, 0, "Dust Tornado"); SetTrap(f, 0, F); SetTrap(f, 1, Mst); f.D.RefreshPrompt(); f.Do(Act.Activate, J); bool early = false;
            foreach (var next in new[] { Mst, "Dust Tornado", F }) { for (int g = 0; g < 20 && !CanRespond(f, next); g++) { early |= f.D.Chain.Count < 3 && CanRespond(f, F); Step(f); } early |= next != F && CanRespond(f, F); f.Respond(next); }
            Go(f); c(!early && HandN(f, 0) == 3, $"Accumulated Fortune: only as Link 4, draws 2 ({HandN(f, 0)}, {early})");
        });
        T("P5 Aegis of Gaia", c =>
        {
            const string A = "Aegis of Gaia";
            var s = T3(new[] { A }, new[] { Mst }); SetTrap(s, 0, A); Use(s, A); c(Lp(s, 0) == 11000 && s.D.P(0).SpellsOnField.Any(), "gain, stays"); s.EndTurn(); Go(s); Hand(s, 1, Mst); Use(s, Mst, A); c(Lp(s, 0) == 8000, "3000 damage");
            var u = T3(new[] { A }, new[] { Mst }); SetTrap(u, 0, A); SetTrap(u, 1, Mst); u.D.RefreshPrompt(); u.Do(Act.Activate, A); for (int g = 0; g < 20 && !Offers(u, Mst); g++) Go1(u); u.Respond(Mst); Go(u, A); c(Lp(u, 0) == 5000, $"destroyed before it resolved: no LP gained ({Lp(u, 0)})");
        });
        T("P5 Destructive Draw", c =>
        {
            const string D = "Destructive Draw";
            var s = T3(new[] { D, D, "Reckless Greed" }, none); SetTrap(s, 0, D, true); s.EndTurn(); c(Lp(s, 0) == 7300 && Lp(s, 1) == 8000, $"700 in your End Phase: {Lp(s, 0)}"); Go(s); c(HandN(s, 1) == 2, $"their Draw Phase: 1 more ({HandN(s, 1)})"); Hand(s, 1); Hand(s, 0, Elf); Until(s, 0); c(HandN(s, 0) == 2, $"a card in the hand: only the normal draw ({HandN(s, 0)})");
            var t = T3(new[] { D, D }, none); SetTrap(t, 0, D, true); SetTrap(t, 0, D, true); t.EndTurn(); Go(t); c(HandN(t, 1) == 3, $"two copies: 2 more ({HandN(t, 1)})");
            var u = T3(new[] { D }, new[] { "Reckless Greed" }); SetTrap(u, 0, D, true); u.D.Flags["skipdraw1"] = 1; u.EndTurn(); Go(u); c(HandN(u, 1) == 0, $"a skipped Draw Phase: no draw ({HandN(u, 1)})");
            var v = T3(new[] { D }, none); SetTrap(v, 0, D, true); v.D.P(0).Lp = 500; v.D.RefreshPrompt(); v.Do(Act.EndTurn); Go(v); c(v.D.Winner == 1, "less than 700: 0 LP");
            var w = T3(new[] { D, "Life Absorbing Machine" }, none); SetTrap(w, 0, D, true); SetTrap(w, 0, "Life Absorbing Machine", true); Until(w, 0); c(Lp(w, 0) == 7300, $"LP lost, not paid: Life Absorbing Machine gives none ({Lp(w, 0)})");
        });
        T("P5 Venom Burn, Updraft", c =>
        {
            var s = T3(new[] { "Venom Burn", Neo }, new[] { Neo, Kuri, "My Body as a Shield" }); SetTrap(s, 0, "Venom Burn"); c(!Can(s, "Venom Burn"), "no counters"); var n = Put(s, 1, Neo); n.Vars["ctr:venom"] = 2; var k = Put(s, 1, Kuri); k.Vars["ctr:venom"] = 1; SetTrap(s, 1, "My Body as a Shield"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Venom Burn"); c(s.Has(Ask.Pick), $"selected at activation ({s.D.Pending})"); Go(s, Neo); c(Lp(s, 1) == 6600 && n.Counters("venom") == 0 && k.Counters("venom") == 1, $"2 counters: {Lp(s, 1)}");
            var u = T3(new[] { "Updraft", Neo }, new[] { Neo }); SetTrap(u, 0, "Updraft"); c(!Can(u, "Updraft"), "no Fog Counters"); var a = Put(u, 0, Neo); var b = Put(u, 1, Neo); a.Vars["ctr:fog"] = 2; b.Vars["ctr:fog"] = 3; Use(u, "Updraft"); c(Lp(u, 1) == 6500 && a.Counters("fog") + b.Counters("fog") == 0, $"5 counters of both fields: {Lp(u, 1)}");
        });

        // ------------------------------------------------------------------ 09 draw / search

        T("P5 Reckless Greed and skipped Draw Phases", c =>
        {
            const string R = "Reckless Greed";
            var s = T3(new[] { R, R }, none); SetTrap(s, 0, R); SetTrap(s, 0, R); Use(s, R); Use(s, R); c(HandN(s, 0) == 4, "2 each"); Until(s, 0); c(HandN(s, 0) == 4, "1st skipped"); Until(s, 0); c(HandN(s, 0) == 4, "2nd skipped"); Until(s, 0); c(HandN(s, 0) == 5, $"both skipped the same two ({HandN(s, 0)})");
            var u = T3(new[] { R, "Offerings to the Doomed" }, new[] { Neo }); SetTrap(u, 0, R); Hand(u, 0, "Offerings to the Doomed"); Put(u, 1, Neo); Use(u, R); Use(u, "Offerings to the Doomed", Neo); int h = HandN(u, 0); Until(u, 0); Until(u, 0); c(HandN(u, 0) == h, $"Offerings to the Doomed doesn't shorten it ({HandN(u, 0)})");
            var v = T3(new[] { R }, none); SetTrap(v, 0, R); TrimDeck(v, 0, 1); c(!Can(v, R), "1 card in the Deck");
            var w = T3(new[] { "Cyber Archfiend", R }, none); Put(w, 0, "Cyber Archfiend"); w.D.Flags["skipdraw0"] = 1; Until(w, 0); c(HandN(w, 0) == 0, $"Cyber Archfiend: no draw in a skipped Draw Phase ({HandN(w, 0)})");
            var x = T3(new[] { "Hino-Kagu-Tsuchi", R }, new[] { Neo, Kuri }); Put(x, 0, "Hino-Kagu-Tsuchi"); Direct(x, "Hino-Kagu-Tsuchi"); Hand(x, 1, Neo, Kuri); x.D.Flags["skipdraw1"] = 1; Until(x, 1); c(HandN(x, 1) == 2, $"Hino-Kagu-Tsuchi waits for a Draw Phase that is not skipped ({HandN(x, 1)})"); Until(x, 1); c(HandN(x, 1) == 1, $"then discards before the draw ({HandN(x, 1)})");
        });
        T("P5 Gather Your Mind", c =>
        {
            const string G = "Gather Your Mind";
            var s = T3(new[] { G, G, G }, new[] { Jam, Kuri }); Hand(s, 0, G); Use(s, G); c(HandN(s, 0) == 1 && Holds(s, 0, G), "added"); c(!Can(s, G), "once per turn"); Until(s, 0); c(Can(s, G), "next turn again");
            var u = T3(new[] { G, G, G }, new[] { Jam, Kuri }); Hand(u, 0, G, G); SetTrap(u, 1, Jam); Hand(u, 1, Kuri); Chain(u, G, Jam); c(!Can(u, G), "a negated one was used too");
            var v = T3(new[] { G, G, G }, new[] { Lock }); Hand(v, 0, G); SetTrap(v, 1, Lock, true); c(!Can(v, G), "Deck Lockdown"); var w = T3(new[] { G }, none); Hand(w, 0, G); c(!Can(w, G), "no other copy in the Deck");
        });
        T("P5 Jar Robber", c =>
        {
            var s = T3(new[] { Pot, "Graceful Charity" }, new[] { "Jar Robber" }); SetTrap(s, 1, "Jar Robber"); Hand(s, 0, Pot); int h = HandN(s, 1); Chain(s, Pot, "Jar Robber"); c(HandN(s, 0) == 0 && HandN(s, 1) == h + 1 && InGy(s, 0, Pot), $"negated, 1 card for them ({HandN(s, 0)}, {HandN(s, 1)})");
            var u = T3(new[] { "Graceful Charity" }, new[] { "Jar Robber" }); SetTrap(u, 1, "Jar Robber"); Hand(u, 0, "Graceful Charity"); u.D.RefreshPrompt(); u.Do(Act.Activate, "Graceful Charity"); c(!(u.Has(Ask.Respond) && Offers(u, "Jar Robber")), "only for Pot of Greed");
        });
        T("P5 Dragged Down into the Grave", c =>
        {
            const string D = "Dragged Down into the Grave";
            var s = T3(new[] { D, Neo, Kuri }, new[] { Skull, Pot }); Hand(s, 0, D, Neo, Kuri); Hand(s, 1, Skull, Pot); Use(s, D, Pot, Kuri); c(InGy(s, 1, Pot) && InGy(s, 0, Kuri) && HandN(s, 0) == 2 && HandN(s, 1) == 2, $"1 each, 1 drawn each ({HandN(s, 0)}, {HandN(s, 1)})");
            var u = T3(new[] { D, Neo }, new[] { Skull }); Hand(u, 0, D, Neo); c(!Can(u, D), "they have no hand"); Hand(u, 1, Skull); c(Can(u, D), "both have one"); Hand(u, 0, D); c(!Can(u, D), "you have no other card");
        });
        T("P5 Precious Cards from Beyond", c =>
        {
            const string P = "Precious Cards from Beyond";
            var s = T3(new[] { P, BE, Neo, Kuri, Skull }, none); SetTrap(s, 0, P, true); Put(s, 0, Neo); Put(s, 0, Kuri); Hand(s, 0, BE); s.D.RefreshPrompt(); s.Do(Act.Summon, BE); Go(s, Neo, Kuri); c(s.Mon(0, BE) != null && HandN(s, 0) == 2, $"2 Tributes: {HandN(s, 0)}");
            var u = T3(new[] { P, Skull, Neo }, none); SetTrap(u, 0, P, true); Put(u, 0, Neo); Hand(u, 0, Skull); u.D.RefreshPrompt(); u.Do(Act.Summon, Skull); Go(u); c(u.Mon(0, Skull) != null && HandN(u, 0) == 0, "1 Tribute: nothing");
        });
        T("P5 7", c =>
        {
            var s = T3(new[] { "7", "7", "7", Pot }, none); SetTrap(s, 0, "7", true); SetTrap(s, 0, "7", true); c(HandN(s, 0) == 0, "two do nothing"); Hand(s, 0, "7"); Use(s, "7"); c(HandN(s, 0) == 3 && s.D.P(0).Grave.Count(k => k.Name == "7") == 3 && Lp(s, 0) == 8000 + 2100, $"3 cards, all three destroyed, 700 each: {HandN(s, 0)}, {Lp(s, 0)}");
            var u = T3(new[] { "7", "7", "7" }, new[] { Mst }); SetTrap(u, 0, "7", true); SetTrap(u, 0, "7", true); Hand(u, 0, "7"); SetTrap(u, 1, Mst); u.D.RefreshPrompt(); u.Do(Act.Activate, "7"); bool can = false; for (int g = 0; g < 10 && !u.Has(Ask.Main); g++) if (u.Has(Ask.Respond) && Offers(u, Mst)) { can = true; u.Respond(Mst); Go(u, "7"); break; } else Go1(u);
            c(can && HandN(u, 0) == 0 && Lp(u, 0) == 8700, $"one destroyed in response to the third: no draw ({HandN(u, 0)}, {Lp(u, 0)})");
        });
        T("P5 Heavy Slump", c =>
        {
            const string H = "Heavy Slump";
            var s = T3(new[] { H }, Enumerable.Repeat(Neo, 8).ToArray()); SetTrap(s, 0, H); Hand(s, 1, Enumerable.Repeat(Neo, 7).ToArray()); c(!Can(s, H), "7 cards"); Hand(s, 1, Enumerable.Repeat(Neo, 8).ToArray()); int all = HandN(s, 1) + DeckN(s, 1); Use(s, H); c(HandN(s, 1) == 2 && DeckN(s, 1) == all - 2, $"{HandN(s, 1)}");
        });
        T("P5 Lighten the Load", c =>
        {
            const string L = "Lighten the Load";
            var s = T3(new[] { L, BE, BE, Skull }, new[] { Mst }); SetTrap(s, 0, L, true); Hand(s, 0, Skull); c(!Can(s, L), "Level 6"); Hand(s, 0, BE, BE); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, L); c(s.Has(Ask.Respond) && Offers(s, Mst), $"it starts a chain ({s.D.Pending})"); Go(s); c(HandN(s, 0) == 2, "1 back, 1 drawn"); c(!Can(s, L), "once per turn"); Until(s, 1); c(!Acts(s, L), "not in their turn");
        });
        T("P5 Spiral Spear Strike", c =>
        {
            const string S = "Spiral Spear Strike", G = "Gaia the Dragon Champion", K = "Gaia The Fierce Knight";
            var s = new Sc(new[] { S, K }, new[] { Neo, Skull }, classic: false, extra0: new[] { G }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1); SetTrap(s, 0, S, true); Put(s, 0, G); Put(s, 0, K); Def(Put(s, 1, Neo)); Def(Put(s, 1, Elf)); s.D.RefreshPrompt();
            Hit(s, K, Neo); c(Lp(s, 1) == 8000 - 1300 && HandN(s, 0) == 0, $"Knight: piercing, no draw ({Lp(s, 1)})"); Hit(s, G, Elf); c(Lp(s, 1) == 6700 - 600 && HandN(s, 0) == 1 && s.D.P(0).Grave.Count > 0, $"Champion: piercing, draw 2, discard 1 ({Lp(s, 1)}, {HandN(s, 0)})");
            var u = new Sc(new[] { S }, new[] { Neo }, classic: false, extra0: new[] { G }); Go(u); u.EndTurn(); Go(u); SetTrap(u, 0, S, true); Def(Put(u, 0, G)).TempDef = 3000; Put(u, 1, Neo); Hand(u, 0); u.D.RefreshPrompt(); Hit(u, Neo, G); c(Lp(u, 1) < 8000 && HandN(u, 0) == 0, $"attacked in Defense Position: no draw ({Lp(u, 1)}, {HandN(u, 0)})");
        });
        T("P5 Generation Shift", c =>
        {
            const string G = "Generation Shift";
            var s = T3(new[] { G, Neo, Neo, Kuri }, new[] { Lock }); SetTrap(s, 0, G); Put(s, 0, Kuri); c(!Can(s, G), "no other copy in the Deck"); Put(s, 0, Neo); s.D.RefreshPrompt(); s.Do(Act.Activate, G); c(!(s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card?.Name == Kuri)), "only one with a copy"); Go(s, Neo); c(s.Mon(0, Neo) == null && Holds(s, 0, Neo), "destroyed, added");
            var u = T3(new[] { G, Neo, Neo }, none); SetTrap(u, 0, G); Put(u, 0, Neo); u.D.Linger(int.MaxValue, (q, k, p) => q == Q.DestroyByEffect); Use(u, G); c(u.Mon(0, Neo) != null && !Holds(u, 0, Neo), "not destroyed: nothing added");
            var v = T3(new[] { G, Neo, Neo }, new[] { Lock }); SetTrap(v, 0, G); Put(v, 0, Neo); SetTrap(v, 1, Lock, true); c(!Can(v, G), "Deck Lockdown");
        });
        T("P5 Supercharge", c =>
        {
            const string S = "Supercharge", R = "Cycroid";
            Sc Duel(string other, bool set, int deck = 20) { var s = T3(new[] { S, R, Neo }, new[] { Skull }); SetTrap(s, 0, S); Put(s, 0, R).FaceUp = !set; if (other != "") Put(s, 0, other); s.EndTurn(); Go(s); Put(s, 1, Skull); TrimDeck(s, 0, deck); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, Skull, R); return s; }
            var a = Duel("", false); int h = HandN(a, 0); c(With(a, S) && HandN(a, 0) == h + 2, "only roids: draw 2"); c(!With(Duel(Neo, false), S), "another monster"); c(!With(Duel("", true), S), "a face-down monster"); c(!With(Duel("", false, 1), S), "1 card in the Deck");
        });
        T("P5 Card Trader", c =>
        {
            const string K = "Card Trader";
            var s = T3(new[] { K, Neo }, none); SetTrap(s, 0, K, true); Hand(s, 0, Neo); s.EndTurn(); Go(s); int deck = DeckN(s, 0); s.D.RefreshPrompt(); s.Do(Act.EndTurn); while (!s.Has(Ask.Pick)) Go1(s); s.Pick(Neo); Go(s); c(HandN(s, 0) == 2 && DeckN(s, 0) == deck - 1, $"1 back, 1 drawn ({HandN(s, 0)}, {DeckN(s, 0) - deck})");
            var u = T3(new[] { K, Neo }, new[] { Sanct }); SetTrap(u, 0, K, true); Put(u, 1, Sanct); Hand(u, 0, Neo); bool asked = false; u.EndTurn(); Go(u); u.D.RefreshPrompt(); u.Do(Act.EndTurn); for (int g = 0; g < 20 && !u.Has(Ask.Main); g++) { asked |= u.Has(Ask.Pick); Go1(u); } c(!asked, "you can't draw: not offered");
        });
        T("P5 Lucky Iron Axe", c =>
        {
            const string A = "Lucky Iron Axe";
            var s = T3(new[] { A, Neo, Mst }, new[] { Mst }); var n = Put(s, 0, Neo); Hand(s, 0, A); Use(s, A, Neo); c(s.D.Atk(n) == 2200, "+500"); s.EndTurn(); Go(s); Hand(s, 1, Mst); int h = HandN(s, 0); Use(s, Mst, A); c(HandN(s, 0) == h + 1, "destroyed by them: draw 1");
            var u = T3(new[] { A, Neo, Mst }, none); Put(u, 0, Neo); Hand(u, 0, A, Mst); Use(u, A, Neo); Use(u, Mst, A); c(HandN(u, 0) == 0, "by you: nothing");
            foreach (var d in CardDb.Shared.ByName.Values.SelectMany(l => l).Where(d => d.IsSpell && d.Is("Equip") && Scripts.Get(d)?.Implemented == true)) c(Scripts.Get(d) is { EquipOk: not null } or { Cost: not null } or { Run: not null }, $"{d.Name}: has a monster to equip");
            var v = T3(new[] { A, Neo }, new[] { Mst }); SetTrap(v, 0, A); v.EndTurn(); Go(v); Hand(v, 1, Mst); Hand(v, 0); Use(v, Mst, A); c(HandN(v, 0) == 0, $"destroyed while Set: nothing ({HandN(v, 0)})");
        });
        T("P5 Legacy of Yata-Garasu", c =>
        {
            const string L = "Legacy of Yata-Garasu", Two = "Draw 2 cards (your opponent has a Spirit)";
            foreach (var sp in new[] { "Yata-Garasu", "Asura Priest", "Susa Soldier", "Fushi No Tori", "Yamata Dragon" })
            { var s = T3(new[] { L }, new[] { sp }); SetTrap(s, 0, L); Put(s, 1, sp); Use(s, L, Two); c(HandN(s, 0) == 2, $"{sp} is a Spirit: {HandN(s, 0)}"); }
            var u = T3(new[] { L, "Yata-Garasu" }, new[] { Skull }); SetTrap(u, 0, L); Put(u, 1, Skull); Put(u, 0, "Yata-Garasu"); Use(u, L, Two); c(HandN(u, 0) == 1, "no Spirit of theirs: 1");
            var v = T3(new[] { L }, new[] { "Yata-Garasu", Mst }); SetTrap(v, 0, L); SetTrap(v, 1, Mst); Put(v, 1, "Yata-Garasu"); v.D.RefreshPrompt(); v.Do(Act.Activate, L); c(v.Has(Ask.Choose), $"chosen at activation ({v.D.Pending})");
        });
        T("P5 Summoner's Art, Common Charity, Allure of Darkness", c =>
        {
            const string S = "Summoner's Art", Ch = "Common Charity", Al = "Allure of Darkness";
            var s = T3(new[] { S, BE, "Swift Gaia the Fierce Knight" }, new[] { Lock }); Hand(s, 0, S); s.D.RefreshPrompt(); Use(s, S); c(Holds(s, 0, BE), "a Level 8 Normal Monster"); var u = T3(new[] { S, BE }, new[] { Lock }); Hand(u, 0, S); SetTrap(u, 1, Lock, true); c(!Can(u, S), "Deck Lockdown"); var v = T3(new[] { S, "Swift Gaia the Fierce Knight" }, none); Hand(v, 0, S); c(!Can(v, S), "an Effect Monster or Level 4 is no match");
            var a = T3(new[] { Ch, Kuri, Skull, Pot }, none); SetTrap(a, 0, Ch); OnTop(a, 0, Skull, Kuri); Use(a, Ch); c(a.D.P(0).Banished.Any(k => k.Name == Skull) && HandN(a, 0) == 1, "Common Charity: a Normal Monster banished");
            var b = T3(new[] { Ch, Kuri, Mst, Pot }, none); SetTrap(b, 0, Ch); Hand(b, 0, Pot); OnTop(b, 0, Kuri, Mst); Use(b, Ch); c(HandN(b, 0) == 0 && b.D.P(0).Grave.Count == 4 && b.D.P(0).Banished.Count == 0, "none: the whole hand to the GY");
            var d = T3(new[] { Al, Kuri, Neo }, none); Hand(d, 0, Al, Neo); OnTop(d, 0, Kuri, Elf); Use(d, Al); c(d.D.P(0).Banished.Single().Name == Kuri && HandN(d, 0) == 2, "Allure: a DARK one banished"); var e = T3(new[] { Al, Neo }, none); Hand(e, 0, Al, Neo); Use(e, Al); c(HandN(e, 0) == 0 && e.D.P(0).Banished.Count == 0, "Allure: none");
            foreach (var n in new[] { Ch, Al }) { var w = T3(new[] { n }, new[] { Sanct }); SetTrap(w, 0, n); TrimDeck(w, 0, 1); c(!Can(w, n), $"{n}: 1 card in the Deck"); w = T3(new[] { n }, new[] { Sanct }); SetTrap(w, 0, n); Put(w, 1, Sanct); c(!Can(w, n), $"{n}: Protector of the Sanctuary"); }
        });
        T("P5 Trade-In, Golden Bamboo Sword", c =>
        {
            const string Ti = "Trade-In", Go2 = "Golden Bamboo Sword", Br = "Broken Bamboo Sword";
            var s = T3(new[] { Ti, BE, "Red-Eyes B. Dragon" }, none); Hand(s, 0, Ti, "Red-Eyes B. Dragon"); c(!Can(s, Ti), "Level 7"); Hand(s, 0, Ti, BE); Use(s, Ti); c(InGy(s, 0, BE) && HandN(s, 0) == 2, "discard, draw 2"); var t = T3(new[] { Ti, BE }, none); Hand(t, 0, Ti, BE); TrimDeck(t, 0, 1); c(!Can(t, Ti), "1 card in the Deck");
            var u = T3(new[] { Go2, Br, Neo }, new[] { Br, Neo }); Hand(u, 0, Go2); var n = Put(u, 1, Neo); u.D.Equip(SetTrap(u, 1, Br, true), n).GetAwaiter(); c(!Can(u, Go2), "theirs doesn't count"); var m = Put(u, 0, Neo); u.D.Equip(SetTrap(u, 0, Br, true), m).GetAwaiter(); Use(u, Go2); c(HandN(u, 0) == 2, "draw 2");
        });
        T("P5 Veil of Darkness", c =>
        {
            const string V = "Veil of Darkness";
            Sc Duel(params string[] top) { var s = T3(new[] { V, Kuri, Skull, Pot, Macro }, none); SetTrap(s, 0, V, true); s.EndTurn(); Go(s); Hand(s, 0); OnTop(s, 0, top); s.D.RefreshPrompt(); s.Do(Act.EndTurn); return s; }
            var a = Duel(Kuri, Skull, Pot); for (int g = 0; g < 40 && !a.Has(Ask.Main); g++) { if (a.Has(Ask.Pick)) a.Pick(a.D.Pending!.Options[0].Card!.Name); else Go1(a); } c(InGy(a, 0, Kuri) && InGy(a, 0, Skull) && Holds(a, 0, Pot) && HandN(a, 0) == 1, $"the extra draw in the Draw Phase counts again ({string.Join(",", a.D.P(0).Hand.Select(k => k.Name))})");
            var b = Duel(Pot, Kuri); bool asked = false; for (int g = 0; g < 40 && !b.Has(Ask.Main); g++) { asked |= b.Has(Ask.Pick); Go1(b); } c(!asked && Holds(b, 0, Pot), "not a DARK monster");
            var d = Duel(Kuri, Pot); SetTrap(d, 0, Macro, true); for (int g = 0; g < 40 && !d.Has(Ask.Main); g++) { if (d.Has(Ask.Pick)) d.Pick(Kuri); else Go1(d); } c(!Holds(d, 0, Pot), "Macro Cosmos: not sent to the GY, no draw");
            var h = T3(new[] { "Heart of the Underdog", Neo, Pot }, none); SetTrap(h, 0, "Heart of the Underdog", true); h.EndTurn(); Go(h); Hand(h, 0); OnTop(h, 0, Neo, Elf, Pot); h.EndTurn(); Go(h); c(HandN(h, 0) == 3 && Holds(h, 0, Pot), $"Heart of the Underdog: each Normal Monster drawn gives 1 more ({HandN(h, 0)})");
        });
        T("P5 The Beginning of the End", c =>
        {
            const string B = "The Beginning of the End";
            var dark = Enumerable.Repeat(Kuri, 7).ToArray();
            Sc Duel(int n, params string[] theirs) { var s = T3(dark.Append(B).ToArray(), theirs); for (int i = 0; i < n; i++) Gy(s, 0, Kuri); Hand(s, 0, B); return s; }
            c(!Can(Duel(6), B), "6 DARK monsters"); var a = Duel(7); Use(a, B); c(HandN(a, 0) == 3 && a.D.P(0).Banished.Count == 5 && a.D.P(0).Grave.Count(k => k.Name == Kuri) == 2, "5 banished, 3 drawn");
            var b = Duel(7, Jam, Kuri); SetTrap(b, 1, Jam); Hand(b, 1, Kuri); Chain(b, B, Jam); c(b.D.P(0).Banished.Count == 5 && HandN(b, 0) == 0, $"banishing is the cost ({b.D.P(0).Banished.Count})"); var d = Duel(7); TrimDeck(d, 0, 2); c(!Can(d, B), "2 cards in the Deck"); var e = Duel(7, "Necrovalley"); SetTrap(e, 1, "Necrovalley", true); c(!Can(e, B), "Necrovalley");
        });
        T("P5 Dark Spirit Art - Greed", c =>
        {
            const string G = "Dark Spirit Art - Greed";
            var s = T3(new[] { G, Kuri, Neo }, new[] { Pot }); SetTrap(s, 0, G); c(!Can(s, G), "no DARK monster"); Put(s, 0, Kuri); Use(s, G); c(HandN(s, 0) == 2 && InGy(s, 0, Kuri), "draw 2"); var u = T3(new[] { G, Kuri }, new[] { Pot }); SetTrap(u, 0, G); Put(u, 0, Kuri); Hand(u, 1, Pot); Use(u, G); c(HandN(u, 0) == 0 && Holds(u, 1, Pot), "a Spell revealed: no draw, it stays in the hand");
            var v = T3(new[] { G, Kuri }, new[] { Neo }); SetTrap(v, 0, G); Put(v, 0, Kuri, set: true); Hand(v, 1, Neo); c(Can(v, G), "a face-down DARK monster"); Use(v, G); c(HandN(v, 0) == 2, "no Spell to reveal"); var w = T3(new[] { G, Kuri }, none); SetTrap(w, 0, G); Put(w, 0, Kuri); NoTribute(w); c(!Can(w, G), "no Tributes");
            foreach (var (n, m) in new[] { ("Spiritual Earth Art - Kurogane", "Giant Soldier of Stone"), ("Spiritual Wind Art - Miyabi", "Girochin Kuwagata"), ("Spiritual Fire Art - Kurenai", "Darkfire Soldier #1") }) { var x = T3(new[] { n, m, m }, new[] { Neo }); SetTrap(x, 0, n); Put(x, 1, Neo); Gy(x, 0, m); Put(x, 0, m, set: true); c(Can(x, n), $"{n}: a face-down monster"); }
        });
        T("P5 Mystical Cards of Light", c =>
        {
            var s = T3(new[] { Cards, Cards, Mst, Pot, Neo }, none); SetTrap(s, 0, Cards, true); int draws = 0; Until(s, 0); c(HandN(s, 0) == 1, $"alone: the normal draw ({HandN(s, 0)})"); SetTrap(s, 0, Cards, true); s.EndTurn(); Go(s); s.D.OnEvent += e => { if (e.Kind == EvKind.Drew && e.Player == 0) draws++; }; int h = HandN(s, 0); s.EndTurn(); Go(s); c(HandN(s, 0) == h + 2 && draws == 1, $"with another: 2 cards in one draw ({HandN(s, 0) - h}, {draws})"); c(s.D.P(0).FreeSpellZones == 1, $"3 empty zones, 2 locked: {s.D.P(0).FreeSpellZones}");
            var u = T3(new[] { Cards, "Jar of Greed", "Jar of Greed", "Jar of Greed", "Jar of Greed" }, none); SetTrap(u, 0, Cards, true); for (int i = 0; i < 3; i++) SetTrap(u, 0, "Jar of Greed"); Hand(u, 0, "Jar of Greed"); u.D.RefreshPrompt(); c(!u.D.Pending!.Options.Any(o => o.Act == Act.SetSpell), "the 5th zone can't be used"); u.D.P(0).Spells.First(k => k?.Name == Cards)!.FaceUp = false; u.D.RefreshPrompt(); c(u.D.Pending!.Options.Any(o => o.Act == Act.SetSpell), "free again without its effect");
            var v = T3(new[] { Cards, Cards }, none); SetTrap(v, 0, Cards, true); SetTrap(v, 0, Cards, true); v.D.Flags["skipdraw0"] = 1; Until(v, 0); c(HandN(v, 0) == 0, $"a skipped Draw Phase ({HandN(v, 0)})");
            var w = T3(new[] { "Mystical Cards of Light", Pot }, new[] { "Seismic Shockwave" }); w.D.Flags["blocked0"] = 0x1F << 8; Hand(w, 0, Pot); c(!Can(w, Pot), "Seismic Shockwave: blocked Spell & Trap Zones are not free");
        });
        T("P5 Protector of the Sanctuary, Appropriate", c =>
        {
            var s = T3(new[] { Cards, "Destructive Draw", Pot }, new[] { Sanct }); Put(s, 1, Sanct); SetTrap(s, 0, "Destructive Draw", true); Hand(s, 0); Until(s, 0); c(HandN(s, 0) == 2, $"draws in the Draw Phase are allowed ({HandN(s, 0)})"); Hand(s, 0, Pot); Use(s, Pot); c(HandN(s, 0) == 0, "not in the Main Phase");
            var u = T3(new[] { "Appropriate" }, new[] { "Destructive Draw", Pot }); SetTrap(u, 0, "Appropriate", true); SetTrap(u, 1, "Destructive Draw", true); Hand(u, 0); u.EndTurn(); Go(u); c(HandN(u, 0) == 0, $"Appropriate: not for draws in their Draw Phase ({HandN(u, 0)})"); Hand(u, 1, Pot); Use(u, Pot); c(HandN(u, 0) == 2, "but for Pot of Greed");
        });
        T("P5 lost LP are not paid, Penalty Game!, Pyramid Energy", c =>
        {
            const string M = "Life Absorbing Machine";
            var s = T3(new[] { M, "The Immortal of Thunder" }, none); SetTrap(s, 0, M, true); FlipIt(s, "The Immortal of Thunder"); s.D.Destroy(s.Mon(0, "The Immortal of Thunder")!).GetAwaiter(); int lp = Lp(s, 0); c(lp == 6000, $"+3000 -5000: {lp}"); Until(s, 0); c(Lp(s, 0) == 6000, $"not paid ({Lp(s, 0)})");
            var u = T3(new[] { "Penalty Game!" }, new[] { Neo, Kuri, Skull, Pot }); SetTrap(u, 0, "Penalty Game!"); Hand(u, 1, Neo, Kuri, Skull, Pot); u.D.RefreshPrompt(); u.Do(Act.Activate, "Penalty Game!"); c(u.Has(Ask.Choose) && u.D.Chain.Count == 0, $"Penalty Game!: chosen at activation ({u.D.Pending})"); Go(u); Until(u, 1); c(HandN(u, 1) == 4, $"no draw ({HandN(u, 1)})");
            var v = T3(new[] { "Pyramid Energy", Neo }, new[] { Mst }); SetTrap(v, 0, "Pyramid Energy"); SetTrap(v, 1, Mst); var n = Put(v, 0, Neo); v.D.RefreshPrompt(); v.Do(Act.Activate, "Pyramid Energy"); c(v.Has(Ask.Choose) && v.D.Chain.Count == 0, "Pyramid Energy: chosen at activation"); Go(v, "+500 DEF"); c(v.D.Atk(n) == 1700 && v.D.Def(n) == 1500, "+500 DEF");
        });
    }
}
