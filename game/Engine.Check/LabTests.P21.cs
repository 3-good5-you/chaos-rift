using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 21: the 45 cards of the groups "Gladiator Beasts" and "Lightsworn + mill" against their text.
static partial class LabTests
{
    static void Patch21(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Elf = "Mystical Elf", Valley = "Necrovalley", Macro = "Macro Cosmos", Drain = "Skill Drain", Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Pot = "Pot of Greed", Waboku = "Waboku",
            GB = "Gladiator Beast ", Laq = GB + "Laquari", Hop = GB + "Hoplomus", Dim = GB + "Dimacari", Bes = GB + "Bestiari", Mur = GB + "Murmillo", Dar = GB + "Darius", Sec = GB + "Secutor", Spa = GB + "Spartacus", Alex = GB + "Alexander", Tor = GB + "Torax", Oct = GB + "Octavius",
            Gyz = GB + "Gyzarus", Gai = GB + "Gaiodiaz", Her = GB + "Heraklinos", Tiger = "Test Tiger", Gladius = "Gladiator Beast's Battle Gladius", NA = "Negate Attack",
            Jain = "Jain, Lightsworn Paladin", Lyla = "Lyla, Lightsworn Sorceress", Lumina = "Lumina, Lightsworn Summoner", Garoth = "Garoth, Lightsworn Warrior", Ryko = "Ryko, Lightsworn Hunter", Wulf = "Wulf, Lightsworn Beast", JD = "Judgment Dragon", Celestia = "Celestia, Lightsworn Angel", Ehren = "Ehren, Lightsworn Monk", Aurkus = "Aurkus, Lightsworn Druid", Grag = "Gragonith, Lightsworn Dragon";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        bool InDeck(Sc s, int p, string n) => s.D.P(p).Deck.Any(k => k.Name == n);
        int Count(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        int GyN(Sc s, int p) => s.D.P(p).Grave.Count;
        bool MaySs(Sc s, string n) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == n); }
        void Ss(Sc s, string n, params string[] want) { s.D.RefreshPrompt(); s.Do(Act.Special, n); Go(s, want); }
        void Top(Sc s, int p, params string[] n) { var d = s.D.P(p).Deck; var l = new List<Card>(); foreach (var k in n) { var z = d.First(y => y.Name == k && !l.Contains(y)); l.Add(z); } foreach (var z in l) d.Remove(z); d.InsertRange(0, l); }
        void EndBattle(Sc s, params string[] want) { s.D.RefreshPrompt(); if (s.Has(Ask.Battle)) s.Do(s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2) ? Act.ToMain2 : Act.EndTurn); Go(s, want); }
        // `from` attacks and tags out into `to`
        Sc Tag(string from, string to, string[]? mine = null, string[]? theirs = null, Action<Sc>? prep = null, params string[] want)
        {
            var s = T3(new[] { from, to }.Concat(mine ?? none).ToArray(), new[] { Kuri }.Concat(theirs ?? none).ToArray()); Put(s, 0, from); Def(Put(s, 1, Kuri)); prep?.Invoke(s); Hit(s, from, Kuri); EndBattle(s, want.Prepend(to).ToArray()); return s;
        }

        // ------------------------------------------------------------------ Gladiator Beasts

        T("P21 tag out: who, when, into what", c =>
        {
            var s = Tag(Hop, Laq); c(Count(s, 0, Laq) == 1 && Count(s, 0, Hop) == 0 && InDeck(s, 0, Hop), "Hoplomus out, Laquari in"); c(s.D.Atk(s.Mon(0, Laq)!) == 2100, "by a Gladiator Beast: 2100");
            var n = T3(new[] { Laq, Hop }, new[] { Kuri }); Put(n, 0, Laq); ToBattle(n); EndBattle(n, Hop); c(Count(n, 0, Laq) == 1, "it didn't attack"); c(n.D.Atk(n.Mon(0, Laq)!) == 1800, "not by a Gladiator Beast");
            var a = T3(new[] { Laq, Hop }, new[] { Axe }); Def(Put(a, 0, Hop)); a.EndTurn(); Go(a); Put(a, 1, Axe); Hit(a, Axe, Hop); EndBattle(a, Laq); c(Count(a, 0, Laq) == 1, "it was attacked, in their turn too");
            var g = T3(new[] { Laq, Hop }, new[] { Kuri, NA }); Put(g, 0, Laq); Put(g, 1, Kuri); SetTrap(g, 1, NA); ToBattle(g); g.Do(Act.Attack, Laq, Kuri); With(g, NA); EndBattle(g, Hop); Go(g, Hop); c(Count(g, 0, Hop) == 1, "its attack was negated: it attacked");
            var o = T3(new[] { Laq, Laq }, new[] { Kuri }); Put(o, 0, Laq); Def(Put(o, 1, Kuri)); Hit(o, Laq, Kuri); EndBattle(o); c(Count(o, 0, Laq) == 1 && InDeck(o, 0, Laq), "none but another Laquari: it stays");
            var u = T3(new[] { Laq, Alex, Spa }, new[] { Kuri }); Put(u, 0, Laq); Def(Put(u, 1, Kuri)); Hit(u, Laq, Kuri); EndBattle(u); c(Count(u, 0, Laq) == 1, "only ones it can't bring: it stays");
        });
        T("P21 tag out: once per Battle Phase fought", c =>
        {
            const string n = "Weather Report"; var s = T3(new[] { Laq, Hop }, new[] { Kuri }); s.D.Flags["twobattles0"] = 1; Put(s, 0, Laq); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); int asked = 0; for (int g = 0; g < 200 && s.D.Phase != Phase.Main2 && !s.D.Over; g++) { var p = s.D.Pending!; if (p.Kind == Ask.Battle) s.Do(p.Options.Any(o => o.Act == Act.ToMain2) ? Act.ToMain2 : Act.EndTurn); else if (p.Kind == Ask.YesNo) { asked++; s.D.Submit(new Command(p.Player, new[] { 1 })); } else Go1(s); } c(asked == 1, $"asked in the Battle Phase it fought in only ({asked}) {n.Length > 0}");
        });
        T("P21 Gladiator Beast Alexander, Spartacus", c =>
        {
            var s = Tag(Dim, Alex, theirs: new[] { "Dark Hole" }); c(Count(s, 0, Alex) == 1, "by Dimacari"); s.EndTurn(); Go(s); Hand(s, 1, "Dark Hole"); Use(s, "Dark Hole"); c(Count(s, 0, Alex) == 1, "unaffected by Spells");
            var l = T3(new[] { Alex, Dim }, none); Gy(l, 0, Alex); Hand(l, 0); c(!l.D.CanSpecialSummon(l.D.P(0).Grave[0], 0), "nothing else brings it");
            var n = T3(new[] { Alex, Kuri }, new[] { "Dark Hole" }); Put(n, 0, Kuri); Hand(n, 0, Alex); n.D.RefreshPrompt(); n.Do(Act.Summon, Alex); Go(n); n.EndTurn(); Go(n); Hand(n, 1, "Dark Hole"); Use(n, "Dark Hole"); c(Count(n, 0, Alex) == 0, "Tribute Summoned: affected");
            var p = Tag(Hop, Spa, new[] { Gladius }); c(Count(p, 0, Spa) == 1 && InHand(p, 0, Gladius), "by Hoplomus, adds a Gladiator Beast Equip Spell"); var w = Tag(Laq, Spa); c(Count(w, 0, Spa) == 0, "not by Laquari");
        });
        T("P21 Bestiari, Murmillo, Octavius: destroy", c =>
        {
            var s = Tag(Laq, Bes, null, new[] { Jar, Drain }, z => SetTrap(z, 1, Jar), Jar); c(InGy(s, 1, Jar), "Bestiari: a Spell/Trap"); var m = Tag(Laq, Mur, null, new[] { Skull }, z => Def(Put(z, 1, Skull)), Skull); c(InGy(m, 1, Skull), "Murmillo: a face-up monster");
            var o = Tag(Laq, Oct, null, new[] { Jar, "Yami" }, z => { SetTrap(z, 1, Jar); SetTrap(z, 1, "Yami"); }, "Yami"); c(InGy(o, 1, Jar) && !InGy(o, 1, "Yami"), "Octavius: a Set card in the Spell & Trap Zone, no Set Field Spell");
            var n = T3(new[] { Bes }, new[] { Jar }); SetTrap(n, 1, Jar); Hand(n, 0, Bes); n.D.RefreshPrompt(); n.Do(Act.Summon, Bes); Go(n); c(!InGy(n, 1, Jar), "not when Normal Summoned");
        });
        T("P21 Octavius: discard or shuffle", c =>
        {
            var s = T3(new[] { Oct, Pot }, new[] { Kuri }); Put(s, 0, Oct); Def(Put(s, 1, Kuri)); Hand(s, 0, Pot); Hit(s, Oct, Kuri); EndBattle(s, "Discard 1 card"); c(InGy(s, 0, Pot) && Count(s, 0, Oct) == 1, "discard 1"); var t = T3(new[] { Oct }, new[] { Kuri }); Put(t, 0, Oct); Def(Put(t, 1, Kuri)); Hit(t, Oct, Kuri); EndBattle(t); c(InDeck(t, 0, Oct), "nothing to discard: into the Deck");
        });
        T("P21 Darius", c =>
        {
            var s = Tag(Laq, Dar, new[] { Dim }, new[] { Mst }, z => Gy(z, 0, Dim), Dim); var d = s.Mon(0, Dim); c(d != null && s.D.Negated(d), "brings one back, negated"); if (d != null) { s.D.MoveTo(s.Mon(0, Dar)!, Loc.Grave); c(d.Loc == Loc.Deck, $"shuffled when Darius leaves ({d.Loc})"); }
            var x = Tag(Laq, Dar, new[] { Alex }, null, z => Gy(z, 0, Alex), Alex); c(Count(x, 0, Alex) == 0, "not Alexander"); var v = Tag(Laq, Dar, new[] { Dim, Valley }, null, z => { Gy(z, 0, Dim); Up(z, 0, Valley); }, Dim); c(Count(v, 0, Dim) == 0, "Necrovalley");
        });
        T("P21 Dimacari, Hoplomus, Torax", c =>
        {
            var s = Tag(Laq, Dim, null, new[] { Elf, Elf }); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Def(Put(s, 1, Elf)); Hit(s, Dim, Elf); s.D.RefreshPrompt(); c(CanHit(s, Dim), "attacks twice"); var h = Tag(Laq, Hop); c(h.D.Def(h.Mon(0, Hop)!) == 2400, "original DEF 2400"); var n = T3(new[] { Hop }, none); Put(n, 0, Hop); c(n.D.Def(n.Mon(0, Hop)!) == 2100, "else 2100");
            var t = Tag(Laq, Tor); t.EndTurn(); Go(t); t.EndTurn(); Go(t); Hand(t, 0); Def(Put(t, 1, Elf)); Hit(t, Tor, Elf); EndBattle(t); c(InDeck(t, 0, Tor) | InHand(t, 0, Tor) && HandN(t, 0) == 1, $"Torax returns, draws 1 ({HandN(t, 0)})");
        });
        T("P21 Secutor", c =>
        {
            var s = Tag(Laq, Sec, new[] { Hop, Dim }); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Def(Put(s, 1, Elf)); Hit(s, Sec, Elf); EndBattle(s, Hop, Dim); c(Count(s, 0, Sec) == 1 && Count(s, 0, Hop) == 1 && Count(s, 0, Dim) == 1, "brings 2 and stays");
            var n = T3(new[] { Sec, Hop, Dim }, new[] { Kuri }); Put(n, 0, Sec); Def(Put(n, 1, Kuri)); Hit(n, Sec, Kuri); EndBattle(n); c(Count(n, 0, Hop) == 0, "only when Summoned by a Gladiator Beast");
            var f = Tag(Laq, Sec, new[] { Hop, Dim, Kuri, Kuri, Kuri }); f.EndTurn(); Go(f); f.EndTurn(); Go(f); for (int i = 0; i < 3; i++) Put(f, 0, Kuri); Def(Put(f, 1, Elf)); Hit(f, Sec, Elf); EndBattle(f); c(Count(f, 0, Hop) + Count(f, 0, Dim) == 0, "1 free zone: not 2, so none");
        });
        T("P21 Gyzarus", c =>
        {
            var s = T3(new[] { Gyz, Bes, Laq, Hop, Dim, "Monster Reborn" }, new[] { Axe, Skull, Kuri, "Dark Hole" }); Put(s, 0, Bes); c(!MaySs(s, Gyz), "needs 2"); Put(s, 0, Laq); Put(s, 1, Axe); Put(s, 1, Skull); Ss(s, Gyz, Axe, Skull); c(Count(s, 0, Gyz) == 1 && InDeck(s, 0, Bes) && InDeck(s, 0, Laq), "both into the Deck"); c(InGy(s, 1, Axe) && InGy(s, 1, Skull), "destroys 2");
            Def(Put(s, 1, Kuri)); Hit(s, Gyz, Kuri); EndBattle(s, Hop, Dim); c(s.D.P(0).Extra.Any(z => z.Name == Gyz) && Count(s, 0, Hop) == 1 && Count(s, 0, Dim) == 1, "tags out into 2, back to the Extra Deck");
            var t = T3(new[] { Gyz, Bes, Bes }, none); Put(t, 0, Bes); Put(t, 0, Bes); c(MaySs(t, Gyz), "a second Bestiari is the other Gladiator Beast");
            var r = T3(new[] { Gyz, Bes, Laq, "Monster Reborn" }, none); Put(r, 0, Bes); Put(r, 0, Laq); Ss(r, Gyz); r.D.MoveTo(r.Mon(0, Gyz)!, Loc.Grave); Hand(r, 0, "Monster Reborn"); c(Can(r, "Monster Reborn"), "once properly Summoned it can come back");
        });
        T("P21 Gaiodiaz", c =>
        {
            var s = T3(new[] { Gai, Spa, Laq, Hop, Dim }, new[] { Elf, Axe }); Put(s, 0, Spa); Put(s, 0, Laq); Ss(s, Gai); c(Count(s, 0, Gai) == 1, "Summoned"); Def(Put(s, 1, Elf)); Hit(s, Gai, Elf); c(Lp(s, 1) == 6000, $"the DEF as damage ({Lp(s, 1)})"); EndBattle(s, Hop, Dim); c(Count(s, 0, Hop) == 1 && Count(s, 0, Dim) == 1, "2 come");
        });
        T("P21 Heraklinos", c =>
        {
            var s = T3(new[] { Her, Laq, Laq, Hop, Kuri }, new[] { Pot }); Put(s, 0, Laq); Put(s, 0, Laq); c(!MaySs(s, Her), "2 aren't enough"); Put(s, 0, Hop); Ss(s, Her); c(Count(s, 0, Her) == 1 && !s.D.P(0).MonstersOnField.Any(m => m.Name != Her), "3 into the Deck, a second Laquari counts"); s.EndTurn(); Go(s); Hand(s, 0, Kuri); Hand(s, 1, Pot); int h = 0; s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(With(s, Her, Kuri) && HandN(s, 1) == h && InGy(s, 0, Kuri) && InGy(s, 1, Pot), "discard 1: negated and destroyed");
        });
        T("P21 Colosseum - Cage of the Gladiator Beasts", c =>
        {
            const string n = "Colosseum - Cage of the Gladiator Beasts"; var s = T3(new[] { n, n, Laq, Hop, Dim }, new[] { Mst, Kuri }); Up(s, 0, n); Put(s, 0, Laq); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); EndBattle(s, Hop); c(s.D.Atk(s.Mon(0, Hop)!) == 800 && s.D.Def(s.Mon(0, Hop)!) == 2500, "1 counter: +100/+100"); Hand(s, 0, n); s.EndTurn(); Go(s); Hand(s, 1, Mst); Use(s, Mst, n); c(s.D.P(0).FieldZone?.Name == n && InGy(s, 0, n), "discards a copy instead");
            var two = Tag(Laq, Sec, new[] { Hop, Dim, n }); two.EndTurn(); Go(two); two.EndTurn(); Go(two); var f = Up(two, 0, n); Def(Put(two, 1, Elf)); Hit(two, Sec, Elf); EndBattle(two, Hop, Dim); c(f.Counters() == 1, $"2 at the same time: 1 counter ({f.Counters()})");
        });
        T("P21 Gladiator Beast Equip Spells", c =>
        {
            var s = T3(new[] { Gladius, Laq, Hop, Axe }, new[] { Kuri }); Put(s, 0, Axe); Hand(s, 0, Gladius); c(!Can(s, Gladius), "Gladiator Beasts only"); var l = Put(s, 0, Laq); Use(s, Gladius, Laq); c(s.D.Atk(l) == 2100, "Gladius +300"); Def(Put(s, 1, Kuri)); Hit(s, Laq, Kuri); EndBattle(s, Hop); c(InHand(s, 0, Gladius), "back to the hand with the tag out");
            var m = T3(new[] { Gladius, Laq, Pot }, new[] { Mst }); var q = Put(m, 0, Laq); Hand(m, 0, Gladius); Use(m, Gladius, Laq); m.D.MoveTo(m.D.P(0).Spells.First(z => z?.Name == Gladius)!, Loc.Grave); c(InGy(m, 0, Gladius), "sent alone: stays"); m.D.MoveTo(q, Loc.Deck); var g = m.D.P(0).Grave.First(z => z.Name == Gladius); m.D.MoveTo(g, Loc.Hand); m.D.MoveTo(g, Loc.Grave); c(g.Loc == Loc.Grave, "discarded later: stays");
            const string Man = "Gladiator Beast's Battle Manica", Sh = "Gladiator Beast's Battle Archfiend Shield", Hal = "Gladiator Beast's Battle Halberd";
            var k = T3(new[] { Man, Mur }, new[] { Skull }); Put(k, 0, Mur); Hand(k, 0, Man); Use(k, Man, Mur); k.EndTurn(); Go(k); Put(k, 1, Skull); Hit(k, Skull, Mur); c(Count(k, 0, Mur) == 1 && Lp(k, 0) == 6300, "Manica: no destruction, the damage counts");
            var b = T3(new[] { Sh, Mur }, new[] { Skull, "Dark Hole" }); Put(b, 0, Mur); Hand(b, 0, Sh); Use(b, Sh, Mur); b.EndTurn(); Go(b); Hand(b, 1, "Dark Hole"); Use(b, "Dark Hole"); c(Count(b, 0, Mur) == 1 && InGy(b, 0, Sh), "Shield: destroyed instead");
            var h = T3(new[] { Hal, Laq }, new[] { Kuri, Jar }); Put(h, 0, Laq); Hand(h, 0, Hal); Use(h, Hal, Laq); SetTrap(h, 1, Jar); Def(Put(h, 1, Kuri)); Hit(h, Laq, Kuri, Jar); c(InGy(h, 1, Jar), "Halberd: a Spell/Trap after its attack");
        });
        T("P21 Defensive Tactics", c =>
        {
            const string n = "Defensive Tactics"; var s = T3(new[] { n, Mur, Kuri }, new[] { Skull }); SetTrap(s, 0, n); c(!Can(s, n), "no Gladiator Beast"); Put(s, 0, Mur); s.EndTurn(); Go(s); Put(s, 1, Skull); ToBattle(s); s.Do(Act.Attack, Skull, Mur); c(With(s, n), "used"); c(Count(s, 0, Mur) == 1 && Lp(s, 0) == 8000, "no destruction, no damage"); c(s.D.P(0).Deck[^1].Name == n, "to the bottom of the Deck");
        });
        T("P21 Disarm, Parry", c =>
        {
            var s = T3(new[] { "Disarm", Laq }, new[] { Pot }); SetTrap(s, 0, "Disarm"); s.EndTurn(); Go(s); Hand(s, 0, Laq); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(With(s, "Disarm") && HandN(s, 1) == 0 && InDeck(s, 0, Laq), "Spell negated");
            var t = T3(new[] { "Parry", "Disarm", Laq }, new[] { Jar }); SetTrap(t, 0, "Parry"); SetTrap(t, 1, Jar); t.EndTurn(); Go(t); Hand(t, 0, Laq); Hand(t, 1); t.D.RefreshPrompt(); t.Do(Act.Activate, Jar); c(With(t, "Parry") && HandN(t, 1) == 0 && InDeck(t, 0, Laq), $"Trap negated ({HandN(t, 1)})");
        });
        T("P21 Double Tag Team, Gladiator Lash", c =>
        {
            const string D = "Double Tag Team", L = "Gladiator Lash"; Sc N(string trap) { var s = T3(new[] { trap, Laq, Hop, Dim }, new[] { Kuri, Pot }); SetTrap(s, 0, trap); Put(s, 0, Laq); Def(Put(s, 1, Kuri)); Hand(s, 1, Pot); Hit(s, Laq, Kuri); s.D.RefreshPrompt(); s.Do(Act.ToMain2); return s; }
            var a = N(D); c(With(a, D, Hop, Dim) && a.D.P(0).MonstersOnField.Count() == 2, "one more"); var b = N(L); c(With(b, L, Hop) && InGy(b, 1, Pot), "they discard 1"); var e = T3(new[] { D, Laq, Hop }, none); SetTrap(e, 0, D); Hand(e, 0, Laq); e.D.RefreshPrompt(); e.Do(Act.Summon, Laq); c(!With(e, D), "not for a Normal Summon");
        });
        T("P21 Gladiator Proving Ground, Respite, Return", c =>
        {
            const string P = "Gladiator Proving Ground", R = "Gladiator Beast's Respite", X = "Gladiator's Return"; var s = T3(new[] { P, Laq, Oct }, none); Hand(s, 0, P); Use(s, P, Oct, Laq); c(InHand(s, 0, Laq) && !InHand(s, 0, Oct), "Level 4 or lower");
            var r = T3(new[] { R, Laq, Gladius }, none); Hand(r, 0, R, Laq); c(!Can(r, R), "needs 2"); Hand(r, 0, R, Laq, Gladius); Use(r, R); c(HandN(r, 0) == 3, "2 back, 3 drawn");
            var x = T3(new[] { X, Laq, Hop, Dim, Valley }, none); Gy(x, 0, Laq); Gy(x, 0, Hop); Hand(x, 0, X); c(!Can(x, X), "needs 3"); Gy(x, 0, Dim); Use(x, X); c(HandN(x, 0) == 1 && GyN(x, 0) == 1, "3 back, 1 drawn"); var v = T3(new[] { X, Laq, Hop, Dim, Valley }, none); Gy(v, 0, Laq); Gy(v, 0, Hop); Gy(v, 0, Dim); Up(v, 0, Valley); Hand(v, 0, X); c(!Can(v, X), "Necrovalley");
        });
        T("P21 Test Ape, Test Tiger", c =>
        {
            const string A = "Test Ape"; var s = T3(new[] { A, Laq, Oct }, new[] { Skull }); Put(s, 0, A); s.EndTurn(); Go(s); Put(s, 1, Skull); Hit(s, Skull, A, Laq); c(Count(s, 0, Laq) == 1 && s.D.Atk(s.Mon(0, Laq)!) == 1800, "a Level 4 or lower, not by a Gladiator Beast");
            var t = T3(new[] { Tiger, Laq, Bes }, new[] { Jar }); Hand(t, 0, Tiger); c(!MaySs(t, Tiger), "no Gladiator Beast"); Put(t, 0, Laq); SetTrap(t, 1, Jar); Ss(t, Tiger); c(Count(t, 0, Tiger) == 1, "from the hand"); Use(t, Tiger, Laq, Bes, Jar); c(Count(t, 0, Bes) == 1 && InDeck(t, 0, Laq) && InGy(t, 1, Jar) && InGy(t, 0, Tiger), "swaps, counts as by a Gladiator Beast");
            var o = T3(new[] { Tiger, Laq }, none); Put(o, 0, Laq); Put(o, 0, Tiger); Use(o, Tiger, Laq); c(Count(o, 0, Laq) == 1 && o.D.Atk(o.Mon(0, Laq)!) == 2100, "the same one may come back");
        });

        // ------------------------------------------------------------------ Lightsworn

        T("P21 End Phase mills", c =>
        {
            foreach (var (n, k) in new[] { (Jain, 2), (Ehren, 3), (Aurkus, 2), (Lyla, 3), (Lumina, 3), (Grag, 3), (JD, 4) }) { var s = T3(new[] { n }, none); Put(s, 0, n); s.EndTurn(); Go(s); c(GyN(s, 0) == k, $"{n}: {GyN(s, 0)}"); s.EndTurn(); Go(s); c(GyN(s, 0) == k, $"{n}: only your End Phase"); }
        });
        T("P21 Aurkus, Lightsworn Druid", c => { const string Comp = "Compulsory Evacuation Device"; var s = T3(new[] { Aurkus, Jain }, new[] { Comp, Axe }); Put(s, 0, Aurkus); Put(s, 0, Jain); SetTrap(s, 1, Comp); s.EndTurn(); Go(s); c(!Can(s, Comp), "no Lightsworn monster can be targeted"); Put(s, 1, Axe); c(Can(s, Comp), "others can"); });
        T("P21 Celestia, Lightsworn Angel", c =>
        {
            Sc N(string tribute, params string[] extra) { var s = T3(new[] { Celestia, tribute, Garoth }.Concat(extra).ToArray(), new[] { Axe, Skull }); Put(s, 0, tribute); Put(s, 1, Axe); Put(s, 1, Skull); foreach (var e in extra) if (e == Macro) Up(s, 0, Macro); else Put(s, 0, e); Hand(s, 0, Celestia); s.D.RefreshPrompt(); s.Do(Act.Summon, Celestia); Go(s, tribute, Axe, Skull); return s; }
            var a = N(Jain); c(InGy(a, 1, Axe) && InGy(a, 1, Skull) && GyN(a, 0) == 5, "4 cards, destroys 2"); var b = N(Kuri); c(!InGy(b, 1, Axe) && GyN(b, 0) == 1, "not with another Tribute"); var m = N(Jain, Macro); c(!InGy(m, 1, Axe), "Macro Cosmos: the cost can't be paid"); var g = T3(new[] { Celestia, Jain, Garoth }, new[] { Axe }); Put(g, 0, Jain); Put(g, 0, Garoth); Put(g, 1, Axe); Hand(g, 0, Celestia); g.D.RefreshPrompt(); g.Do(Act.Summon, Celestia); Go(g, Jain, Axe); c(GyN(g, 0) == 5, $"a cost doesn't set off Garoth ({GyN(g, 0)})");
        });
        T("P21 Ehren, Lightsworn Monk", c =>
        {
            var s = T3(new[] { Ehren }, new[] { Elf }); Put(s, 0, Ehren); var e = Def(Put(s, 1, Elf)); Hit(s, Ehren, Elf); c(e.Loc == Loc.Deck && Lp(s, 0) == 8000, "shuffled before damage calculation"); var f = T3(new[] { Ehren }, new[] { "Man-Eater Bug" }); Put(f, 0, Ehren); Put(f, 1, "Man-Eater Bug", set: true); Hit(f, Ehren, "Man-Eater Bug"); c(Count(f, 0, Ehren) == 1 && InDeck(f, 1, "Man-Eater Bug"), "no Flip effect"); var a = T3(new[] { Ehren }, new[] { Kuri }); Put(a, 0, Ehren); Put(a, 1, Kuri); Hit(a, Ehren, Kuri); c(InGy(a, 1, Kuri), "Attack Position: a normal battle");
        });
        T("P21 Garoth, Lightsworn Warrior", c =>
        {
            var s = T3(new[] { Garoth, Jain, Lyla, Ehren }, none); Put(s, 0, Garoth); Put(s, 0, Jain); Hand(s, 0); Top(s, 0, Elf, Elf, Lyla, Ehren); s.EndTurn(); Go(s); c(GyN(s, 0) == 4 && HandN(s, 0) == 2, $"2 more, draws 2 ({GyN(s, 0)}, {HandN(s, 0)})"); var m = T3(new[] { Garoth, Jain, Lyla, Macro }, none); Up(m, 0, Macro); Put(m, 0, Garoth); Put(m, 0, Jain); Hand(m, 0); Top(m, 0, Elf, Elf, Lyla, Elf); m.EndTurn(); Go(m); c(m.D.P(0).Banished.Count == 2 && HandN(m, 0) == 0, $"Macro Cosmos: nothing was sent to the GY ({m.D.P(0).Banished.Count})");
        });
        T("P21 Glorious Illusion", c => { const string n = "Glorious Illusion"; var s = T3(new[] { n, Jain, Axe }, new[] { Mst }); Gy(s, 0, Axe); SetTrap(s, 0, n); c(!Can(s, n), "Lightsworn only"); Gy(s, 0, Jain); Use(s, n, Jain); c(Count(s, 0, Jain) == 1 && !s.Mon(0, Jain)!.Defense, "Attack Position"); s.EndTurn(); Go(s); c(GyN(s, 0) == 1 + 4, $"2 for each ({GyN(s, 0)})"); Hand(s, 1, Mst); Use(s, Mst, n); c(Count(s, 0, Jain) == 0, "gone with it"); });
        T("P21 Gragonith, Jain", c =>
        {
            var s = T3(new[] { Grag, Jain, Jain, Lyla, JD }, new[] { Kuri }); var g = Put(s, 0, Grag); Gy(s, 0, Jain); Gy(s, 0, Jain); Gy(s, 0, Lyla); Gy(s, 0, JD); c(s.D.Atk(g) == 2600, $"2 different names, Judgment Dragon isn't one ({s.D.Atk(g)})"); Def(Put(s, 1, Kuri)); Hit(s, Grag, Kuri); c(Lp(s, 1) == 8000 - 2400, "piercing"); var j = T3(new[] { Jain }, new[] { Skull }); Put(j, 0, Jain); var k = Put(j, 1, Skull); k.Defense = false; k.TempAtk = -500; Hit(j, Jain, Skull); c(InGy(j, 1, Skull) && Lp(j, 1) == 7900, "2100 against 2000");
        });
        T("P21 Judgment Dragon", c =>
        {
            var s = T3(new[] { JD, Jain, Lyla, Lumina, Ehren, Kuri, "Monster Reborn" }, new[] { Axe, Jar }); Hand(s, 0, JD); foreach (var n in new[] { Jain, Lyla, Lumina }) Gy(s, 0, n); c(!MaySs(s, JD), "3 names"); Gy(s, 0, Ehren); Ss(s, JD); c(Count(s, 0, JD) == 1, "4 names"); Put(s, 0, Kuri); Put(s, 1, Axe); SetTrap(s, 1, Jar); Use(s, JD); c(Lp(s, 0) == 7000 && s.D.FieldCards.Count() == 1, "1000 LP: all others"); s.D.MoveTo(s.Mon(0, JD)!, Loc.Grave); Hand(s, 0, "Monster Reborn"); Use(s, "Monster Reborn", JD); c(Count(s, 0, JD) == 0, "never another way");
        });
        T("P21 Light Spiral", c =>
        {
            const string n = "Light Spiral"; var s = T3(new[] { n, Jain, Garoth }, none); Up(s, 0, n).Vars["stay"] = 1; Put(s, 0, Jain); s.EndTurn(); Go(s); c(s.D.P(1).Banished.Count == 1, "1 for each time"); var g = T3(new[] { n, Jain, Garoth }, none); Up(g, 0, n); Put(g, 0, Jain); Put(g, 0, Garoth); g.EndTurn(); Go(g); c(g.D.P(1).Banished.Count == 2, $"Garoth's mill too ({g.D.P(1).Banished.Count})");
        });
        T("P21 Lumina, Lightsworn Summoner", c =>
        {
            var s = T3(new[] { Lumina, Jain, Kuri, Celestia }, none); Put(s, 0, Lumina); Hand(s, 0, Kuri); c(!Can(s, Lumina), "nobody to Summon"); Hand(s, 0, Kuri, Jain); Use(s, Lumina, Jain); c(Count(s, 0, Jain) == 1 && InHand(s, 0, Kuri), "the discarded monster itself"); c(!Can(s, Lumina), "once per turn"); var h = T3(new[] { Lumina, Celestia, Kuri }, none); Put(h, 0, Lumina); Gy(h, 0, Celestia); Hand(h, 0, Kuri); c(!Can(h, Lumina), "Level 4 or lower"); var m = T3(new[] { Lumina, Jain, Macro }, none); Put(m, 0, Lumina); Up(m, 0, Macro); Hand(m, 0, Jain); c(!Can(m, Lumina), "Macro Cosmos: it won't be in the GY");
        });
        T("P21 Lyla, Lightsworn Sorceress", c => { var s = T3(new[] { Lyla }, new[] { Jar }); var l = Put(s, 0, Lyla); SetTrap(s, 1, Jar); Use(s, Lyla, Jar); c(InGy(s, 1, Jar) && l.Defense, "destroyed, in Defense"); c(!Can(s, Lyla), "not from Defense"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos), "stuck your next turn"); s.EndTurn(); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos), "then free"); });
        T("P21 Realm of Light", c =>
        {
            const string n = "Realm of Light"; var s = T3(new[] { n, Jain, JD }, new[] { Mst, Jain }); var r = Up(s, 0, n); var j = Put(s, 0, Jain); var d = Put(s, 0, JD); s.EndTurn(); Go(s); c(r.Counters("shine") == 2, $"1 each time, not each card ({r.Counters("shine")})"); c(s.D.Atk(j) == 2000 && s.D.Atk(d) == 3000, "+100 each, Judgment Dragon isn't a Lightsworn"); Put(s, 1, Jain); s.EndTurn(); Go(s); c(r.Counters("shine") == 2, "their Deck doesn't count"); s.EndTurn(); Go(s); Hand(s, 1, Mst); int k = r.Counters("shine"); Use(s, Mst, n); c(r.Loc == Loc.Field && r.Counters("shine") == k - 2, "2 counters instead");
        });
        T("P21 Ryko, Lightsworn Hunter", c => { var s = T3(new[] { Ryko, Wulf }, new[] { Axe }); Put(s, 1, Axe); Top(s, 0, Elf, Wulf, Elf); FlipIt(s, Ryko, Axe); c(InGy(s, 1, Axe) && Count(s, 0, Wulf) == 1 && GyN(s, 0) == 2, "destroys 1, sends 3, Wulf comes"); });
        T("P21 Solar Recharge", c => { const string n = "Solar Recharge"; var s = T3(new[] { n, Jain, JD, Kuri }, none); Hand(s, 0, n, JD, Kuri); c(!Can(s, n), "Judgment Dragon isn't a Lightsworn monster"); Hand(s, 0, n, Jain); Use(s, n); c(HandN(s, 0) == 2 && GyN(s, 0) == 4, "2 drawn, 2 sent"); });
        T("P21 Vanquishing Light", c =>
        {
            const string n = "Vanquishing Light"; var s = T3(new[] { n, Jain, Kuri }, new[] { Axe, "Monster Reborn", Skull, "Cyber Dragon" }); SetTrap(s, 0, n); Put(s, 0, Jain); s.EndTurn(); Go(s); Hand(s, 1, Axe); s.D.RefreshPrompt(); s.Do(Act.Summon, Axe); c(With(s, n) && InGy(s, 1, Axe) && Count(s, 0, Jain) == 0, "Tribute: destroyed"); var r = T3(new[] { n, Jain }, new[] { "Monster Reborn", Skull }); SetTrap(r, 0, n); Put(r, 0, Jain); r.EndTurn(); Go(r); Gy(r, 1, Skull); Hand(r, 1, "Monster Reborn"); r.D.RefreshPrompt(); r.Do(Act.Activate, "Monster Reborn"); c(!With(r, n), "not a Summon by a card effect");
        });
        T("P21 Wulf, Lightsworn Beast", c => { var s = T3(new[] { Wulf, Jain, "Monster Reborn", Valley }, none); Hand(s, 0, Wulf); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act is Act.Summon or Act.Set && o.Card?.Name == Wulf), "no Normal Summon"); Hand(s, 0); Put(s, 0, Jain); Top(s, 0, Wulf, Elf); s.EndTurn(); Go(s); c(Count(s, 0, Wulf) == 1, "from the Deck to the GY: comes"); var h = T3(new[] { Wulf, "Monster Reborn" }, none); Gy(h, 0, Wulf); Hand(h, 0, "Monster Reborn"); Use(h, "Monster Reborn", Wulf); c(Count(h, 0, Wulf) == 1, "by a card effect"); });
    }
}
