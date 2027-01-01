using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 19: the 48 cards of the groups "Hand / discard" and "Attack / battle control" against their text,
/// and the older cards whose window never opened.
static partial class LabTests
{
    static void Patch19(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Hole = "Dark Hole", Macro = "Macro Cosmos", Valley = "Necrovalley", BE = "Blue-Eyes White Dragon", Elf = "Mystical Elf",
            Mst = "Mystical Space Typhoon", Jar = "Jar of Greed", Pot = "Pot of Greed", Off = "Offerings to the Doomed", Lust = "Luster Dragon", King = "Terrorking Archfiend", Terra = "Elemental HERO Terra Firma", Gem = "Future Samurai", Sanct = "The Sanctuary in the Sky";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool InHand(Sc s, int p, string n) => s.D.P(p).Hand.Any(k => k.Name == n);
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(k => k.Name == n);
        int H(Sc s, int p) => s.D.P(p).Hand.Count;
        void Attack(Sc s, string a, string? t) { ToBattle(s); s.D.RefreshPrompt(); var p = s.D.Pending!; s.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Act == Act.Attack && o.Card?.Name == a && o.Target?.Name == t) })); }
        bool CanEnd(Sc s) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act is Act.ToMain2 or Act.EndTurn); }
        bool HasBattle(Sc s) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle); }
        List<Card> Seen(Sc s, int by) { var l = new List<Card>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Player == by && e.Cards != null) l.AddRange(e.Cards); }; return l; }

        // ------------------------------------------------------------------ Hand / discard

        foreach (var (n, field) in new[] { ("Back to Square One", true), ("Phoenix Wing Wind Blast", false) })
            T("P19 " + n, c =>
            {
                var s = T3(new[] { n, Kuri }, new[] { Skull }); Put(s, 1, Skull); Hand(s, 0, Kuri); SetTrap(s, 0, n); Use(s, n, Kuri, Skull); c(s.D.P(1).Deck[0].Name == Skull && InGy(s, 0, Kuri), "on top of the Deck");
                var e = T3(new[] { n, Kuri }, new[] { Skull }); Put(e, 1, Skull); SetTrap(e, 0, n); c(!Can(e, n), "nothing to discard");
                var w = T3(new[] { n, Kuri }, new[] { "Elemental HERO Wildheart" }); Put(w, 1, "Elemental HERO Wildheart"); Hand(w, 0, Kuri); SetTrap(w, 0, n); c(Can(w, n) == field, "Wildheart is unaffected by the Trap only");
                var o = T3(new[] { n, Kuri }, new[] { Pot }); Hand(o, 0, Kuri); SetTrap(o, 0, n); SetTrap(o, 1, Pot); c(Can(o, n) == !field, "Spells/Traps too: only the Wind Blast");
            });
        T("P19 Curse of Aging", c =>
        {
            const string n = "Curse of Aging"; var s = T3(new[] { n, Kuri, Axe }, new[] { Skull }); var m = Put(s, 1, Skull); var a = Put(s, 0, Axe); Hand(s, 0, Kuri); SetTrap(s, 0, n); Use(s, n);
            c(s.D.Atk(m) == 2000 && s.D.Def(m) == 700 && s.D.Atk(a) == 1700, "-500/-500, theirs only"); Turn(s); c(s.D.Atk(m) == 2500, "until the end of the turn");
            var e = T3(new[] { n, Kuri }, new[] { Skull }); Hand(e, 0, Kuri); SetTrap(e, 0, n); c(!Can(e, n), "no monster to weaken"); Put(e, 1, Skull, set: true); c(!Can(e, n), "only a face-down one");
        });
        foreach (var n in new[] { "Dark Deal", "Terrible Deal" })
            T("P19 " + n, c =>
            {
                bool deal = n == "Dark Deal"; var s = T3(new[] { n, Axe }, new[] { Pot, Kuri, Skull }); SetTrap(s, 0, n); Turn(s); Hand(s, 0, Axe); Hand(s, 1, Pot, Kuri); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(With(s, n), "used"); c(Lp(s, 0) == 7000 && InGy(s, deal ? 0 : 1, deal ? Axe : Kuri), "1000 LP; Dark Deal: \"your opponent\" is seen from the Spell's player"); c(H(s, 1) == (deal ? 1 : 2), "Dark Deal: no draw");
                var l = T3(new[] { n }, new[] { Pot, Kuri }); SetTrap(l, 0, n); Turn(l); l.D.P(0).Lp = 1000; Hand(l, 1, Pot, Kuri); l.D.RefreshPrompt(); l.Do(Act.Activate, Pot); c(!With(l, n), "can't pay the last 1000");
            });
        T("P19 Terrible Deal needs a hand to discard from", c => { const string n = "Terrible Deal"; var s = T3(new[] { n }, new[] { Pot }); SetTrap(s, 0, n); Turn(s); Hand(s, 1, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(!With(s, n), "their hand is empty"); });
        foreach (var (n, ok, bad, k) in new[] { ("Dark Eruption", Kuri, Skull, 1), ("Recurring Nightmare", "Sangan", Skull, 2) })
            T("P19 " + n, c =>
            {
                var db = CardDb.Shared; string pick = db.ByIdx.Values.OrderBy(d => d.KonamiId).First(d => d.IsMonster && d.Attribute == "DARK" && !d.IsFusion && (k == 2 ? d.Def == 0 && d.Level <= 8 && Scripts.Get(d) != null : d.Name == ok)).Name;
                var s = T3(Enumerable.Repeat(pick, k).Append(n).Append(bad).ToArray(), none); for (int i = 0; i < k; i++) Gy(s, 0, pick); Gy(s, 0, bad); Hand(s, 0, n); Use(s, n); c(s.D.P(0).Hand.Count(h => h.Name == pick) == k && InGy(s, 0, bad), $"{k} x {pick}");
                var v = T3(Enumerable.Repeat(pick, k).Append(n).Append(Valley).ToArray(), none); for (int i = 0; i < k; i++) Gy(v, 0, pick); Up(v, 0, Valley); Hand(v, 0, n); c(!Can(v, n), "Necrovalley");
                var e = T3(new[] { n, bad }, none); Gy(e, 0, bad); Hand(e, 0, n); c(!Can(e, n), "not " + bad);
            });
        T("P19 Degenerate Circuit", c =>
        {
            const string n = "Degenerate Circuit", Ret = "Compulsory Evacuation Device"; var s = T3(new[] { n, Ret }, new[] { Skull }); Up(s, 0, n); Put(s, 1, Skull); SetTrap(s, 0, Ret); int back = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.ToHand) back++; }; Use(s, Ret, Skull);
            c(s.D.P(1).Banished.Any(b => b.Name == Skull) && back == 0, $"banished instead, never in the hand ({back})"); Turn(s, 2); c(Lp(s, 0) == 7500, "500 each of your Standby Phases");
            var g = T3(new[] { n, Ret }, new[] { Skull }); SetTrap(g, 0, Ret); Put(g, 1, Skull); Use(g, Ret, Skull); c(InHand(g, 1, Skull), "without it: to the hand");
            var q = T3(new[] { n, "Dark Eruption", Kuri }, none); Up(q, 0, n); Gy(q, 0, Kuri); Hand(q, 0, "Dark Eruption"); Use(q, "Dark Eruption"); c(InHand(q, 0, Kuri), "from the GY: still to the hand");
            var u = T3(new[] { "Yata-Garasu", n }, none); Up(u, 0, n); Hand(u, 0, "Yata-Garasu"); u.D.RefreshPrompt(); u.Do(Act.Summon, "Yata-Garasu"); Go(u); Turn(u); c(u.D.P(0).Banished.Any(b => b.Name == "Yata-Garasu"), "a Spirit too");
        });
        foreach (var n in new[] { "Disturbance Strategy", "Mind Wipe" })
            T("P19 " + n, c =>
            {
                var s = T3(new[] { n }, new[] { Skull, Kuri }); Hand(s, 1, Skull, Kuri); if (n == "Mind Wipe") Hand(s, 0, n); else SetTrap(s, 0, n); int drew = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Drew && e.Player == 1) drew += e.Amount; }; Use(s, n); c(H(s, 1) == 2 && drew == 2, "2 back, 2 drawn");
                var f = T3(new[] { n }, new[] { Skull, Kuri, Axe, Pot }); Hand(f, 1, Skull, Kuri, Axe, Pot); if (n == "Mind Wipe") Hand(f, 0, n); else SetTrap(f, 0, n); c(Can(f, n) == (n != "Mind Wipe"), "Mind Wipe: 3 or less"); Hand(f, 1); c(!Can(f, n), "empty hand");
            });
        T("P19 Drastic Drop Off", c =>
        {
            const string n = "Drastic Drop Off"; var s = T3(new[] { n }, new[] { Pot, Kuri, Skull, "Reinforcement of the Army", Axe }); SetTrap(s, 0, n); Turn(s); Hand(s, 1, Pot, Kuri); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); c(With(s, n), "after a draw"); c(InHand(s, 1, Kuri) && H(s, 1) == 2, "one of the 2 drawn cards, not Kuriboh");
            var r = T3(new[] { n }, new[] { "Reinforcement of the Army", Axe, Kuri }); SetTrap(r, 0, n); Turn(r); Hand(r, 1, "Reinforcement of the Army", Kuri); r.D.RefreshPrompt(); r.Do(Act.Activate, "Reinforcement of the Army"); c(With(r, n, Axe), "after a search"); c(InGy(r, 1, Axe) && InHand(r, 1, Kuri), "the searched card");
            var g = T3(new[] { n }, new[] { "Dark Eruption", Kuri }); SetTrap(g, 0, n); Turn(g); Gy(g, 1, Kuri); Hand(g, 1, "Dark Eruption"); g.D.RefreshPrompt(); g.Do(Act.Activate, "Dark Eruption"); c(!With(g, n), "not from the GY");
            var o = T3(new[] { n, "Reinforcement of the Army", Axe }, none); SetTrap(o, 0, n); Hand(o, 0, "Reinforcement of the Army"); o.D.RefreshPrompt(); o.Do(Act.Activate, "Reinforcement of the Army"); c(!With(o, n), "not your own search");
        });
        T("P19 Fiend's Hand Mirror", c =>
        {
            const string n = "Fiend's Hand Mirror"; var s = T3(new[] { n, Jar, Pot }, new[] { Mst, Macro }); SetTrap(s, 0, n); SetTrap(s, 0, Jar); SetTrap(s, 0, Pot); Up(s, 1, Macro); Turn(s); Hand(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, Mst); c(With(s, n, Jar, Macro), "used"); c(s.D.P(0).Spells.Any(k => k?.Name == Jar) && !s.D.P(1).Spells.Any(k => k?.Name == Macro), "moved to Macro Cosmos");
            const string Deto = "Twister"; var w = T3(new[] { n, Jar, Pot }, new[] { Deto, Macro }); SetTrap(w, 0, n); SetTrap(w, 0, Jar); Up(w, 1, Macro); Up(w, 0, Pot); w.D.P(0).Spells.First(k => k?.Name == Pot)!.FaceUp = false; Turn(w); Hand(w, 1, Deto); w.D.RefreshPrompt(); if (Can(w, Deto)) { w.Do(Act.Activate, Deto); c(!With(w, n, Macro), "Twister: no other face-up card is a correct target"); }
            var a = T3(new[] { n, Jar }, new[] { Mst }); SetTrap(a, 0, n); SetTrap(a, 0, Jar); Turn(a); Hand(a, 1, Mst); a.D.RefreshPrompt(); a.Do(Act.Activate, Mst); c(!With(a, n, Jar), "only itself left");
        });
        T("P19 Fine", c => { var s = T3(new[] { "Fine", Kuri, Axe, Skull }, none); SetTrap(s, 0, "Fine"); Hand(s, 0, Kuri, Axe, Skull); s.D.RefreshPrompt(); s.Do(Act.Activate, "Fine"); Go(s, Kuri, Axe); c(InGy(s, 0, Kuri) && InGy(s, 0, Axe) && InHand(s, 0, Skull), "2 discarded"); Hand(s, 0, Skull); c(!Can(s, "Fine"), "needs 2"); });
        T("P19 Forced Ceasefire", c =>
        {
            const string n = "Forced Ceasefire", Cont = "Royal Oppression"; var s = T3(new[] { n, Kuri, Jar, Cont, "Cyber Dragon" }, new[] { Skull }); Hand(s, 0, Kuri); SetTrap(s, 0, n); SetTrap(s, 0, Jar); c(Can(s, Jar), "before"); Use(s, n); c(!Can(s, Jar), "no Trap Card"); Turn(s); Turn(s); c(Can(s, Jar), "until the end of the turn");
            var u = T3(new[] { n, Kuri, Cont, "Cyber Dragon" }, new[] { Skull }); Hand(u, 0, Kuri); SetTrap(u, 0, n); Up(u, 0, Cont); Use(u, n); Hand(u, 0, "Cyber Dragon"); Put(u, 1, Skull); u.D.RefreshPrompt(); u.Do(Act.Special, "Cyber Dragon"); c(With(u, Cont), "the effect of a face-up Trap still works");
        });
        T("P19 Hand Destruction", c =>
        {
            const string n = "Hand Destruction"; var s = T3(new[] { n, Kuri, Axe }, new[] { Skull, Pot }); Hand(s, 0, n, Kuri, Axe); Hand(s, 1, Skull, Pot); Use(s, n); c(H(s, 0) == 2 && H(s, 1) == 2 && s.D.P(0).Grave.Count == 3 && s.D.P(1).Grave.Count == 2, "2 sent, 2 drawn each");
            var o = T3(new[] { n, Kuri, Axe }, new[] { Skull }); Hand(o, 0, n, Kuri, Axe); Hand(o, 1, Skull); c(!Can(o, n), "they need 2");
            var d = T3(new[] { n, Kuri, Axe }, new[] { Skull, Pot }); Hand(d, 0, n, Kuri, Axe); Hand(d, 1, Skull, Pot); foreach (var k in d.D.P(0).Deck.Skip(1).ToList()) { d.D.P(0).Deck.Remove(k); k.Loc = Loc.Grave; d.D.P(0).Grave.Add(k); } c(!Can(d, n), "1 card left in the Deck");
        });
        T("P19 Hard-sellin' Goblin and Robbin' Zombie", c =>
        {
            var s = T3(new[] { "Hard-sellin' Goblin", "Robbin' Zombie", Axe }, new[] { Jar, Macro }); Up(s, 0, "Hard-sellin' Goblin"); Up(s, 0, "Robbin' Zombie"); Put(s, 0, Axe); SetTrap(s, 1, Jar); int deck = s.D.P(1).Deck.Count; Direct(s, Axe, Jar); c(InHand(s, 1, Jar), "Jar of Greed back"); c(s.D.P(1).Deck.Count == deck - 1 && s.D.P(1).Grave.Count == 1, "top card to the GY");
            var o = T3(new[] { "Robbin' Zombie", "Hard-sellin' Goblin" }, new[] { Axe, Jar }); Up(o, 0, "Robbin' Zombie"); Up(o, 0, "Hard-sellin' Goblin"); Turn(o); Put(o, 1, Axe); SetTrap(o, 1, Jar); int d2 = o.D.P(1).Deck.Count; Direct(o, Axe); c(o.D.P(1).Deck.Count == d2 && !InHand(o, 1, Jar), "not for their damage");
        });
        T("P19 Introduction to Gallantry", c => { const string n = "Introduction to Gallantry"; var s = T3(new[] { n }, new[] { Kuri, Axe, Skull, Pot, Jar }); SetTrap(s, 0, n); Hand(s, 1, Kuri, Axe, Skull, Pot); c(!Can(s, n), "4 cards"); Hand(s, 1, Kuri, Axe, Skull, Pot, Jar); Use(s, n); c(H(s, 1) == 4, "one gone"); });
        T("P19 Light of Judgment", c =>
        {
            const string n = "Light of Judgment", A = "Look at their hand and discard 1", B = "Send 1 card they control to the GY"; Sc N(bool hand, bool field, params string[] more) { var s = T3(new[] { n, Elf, Sanct, Macro, Kuri }, new[] { Skull, Axe }); Up(s, 0, Sanct); foreach (var m in more) Up(s, 0, m); SetTrap(s, 0, n); Hand(s, 0, Elf, Kuri); if (hand) Hand(s, 1, Skull); if (field) Put(s, 1, Axe); return s; }
            var s = N(true, true); Use(s, n, A, Skull); c(InGy(s, 1, Skull) && InGy(s, 0, Elf), "the hand"); var f = N(true, true); Use(f, n, B, Axe); c(InGy(f, 1, Axe) && InHand(f, 1, Skull), "the field");
            var o = N(false, true); Use(o, n, A); c(InGy(o, 1, Axe), "no hand: only the field is offered"); var h = N(true, false); Use(h, n, B); c(InGy(h, 1, Skull), "no field: only the hand"); c(!Can(N(false, false), n), "neither"); c(!Can(N(true, true, Macro), n), "Macro Cosmos: the discard can't reach the GY");
        });
        T("P19 Mind Crush", c =>
        {
            const string n = "Mind Crush"; foreach (bool hit in new[] { true, false }) { var s = T3(new[] { n, Axe }, new[] { Kuri, Kuri, Skull }); Hand(s, 0, Axe); Hand(s, 1, hit ? new[] { Kuri, Kuri, Skull } : new[] { Skull }); SetTrap(s, 0, n); Use(s, n, Kuri); c(hit ? s.D.P(1).Grave.Count(k => k.Name == Kuri) == 2 && InHand(s, 0, Axe) : InGy(s, 0, Axe) && InHand(s, 1, Skull), $"declared right: {hit}"); }
        });
        T("P19 Mind Haxorz", c => { const string n = "Mind Haxorz"; var s = T3(new[] { n }, new[] { Skull, Jar, Kuri, Axe }); Hand(s, 1, Skull); SetTrap(s, 1, Jar); Put(s, 1, Kuri, set: true); Put(s, 1, Axe); Hand(s, 0); SetTrap(s, 0, n); var l = Seen(s, 0); Use(s, n); c(Lp(s, 0) == 7500 && l.Count == 3 && l.All(k => k.Name != Axe), $"hand + 2 Set cards ({l.Count})"); });
        T("P19 Ominous Fortunetelling", c =>
        {
            const string n = "Ominous Fortunetelling"; foreach (string call in new[] { "Monster", "Spell" }) { var s = T3(new[] { n }, new[] { Skull }); Up(s, 0, n); s.EndTurn(); Go(s); Hand(s, 1, Skull); s.Do(Act.EndTurn); Go(s, call); c(Lp(s, 1) == (call == "Monster" ? 7300 : 8000), $"{call}: {Lp(s, 1)}"); }
        });
        T("P19 Pharaoh's Treasure", c =>
        {
            const string n = "Pharaoh's Treasure"; void Top(Sc s) { var d = s.D.P(0).Deck; var k = d.First(z => z.Name == n); d.Remove(k); d.Insert(0, k); }
            var s = T3(new[] { n, Skull, Kuri }, none); SetTrap(s, 0, n); Gy(s, 0, Skull); Use(s, n); c(s.D.P(0).Deck.Any(k => k.Name == n) && !InGy(s, 0, n), "in the Deck"); s.EndTurn(); Go(s, Skull); Top(s); s.EndTurn(); Go(s, Skull); c(InGy(s, 0, n) && InHand(s, 0, Skull), "drawn: to the GY, Summoned Skull back");
            var v = T3(new[] { n, Skull, Valley }, none); SetTrap(v, 0, n); Gy(v, 0, Skull); Use(v, n); Up(v, 0, Valley); v.EndTurn(); Go(v); Top(v); v.EndTurn(); Go(v, Skull); c(!InHand(v, 0, Skull), "Necrovalley");
            var o = T3(new[] { n, Skull }, none); Gy(o, 0, Skull); Hand(o, 0, n); Turn(o, 2); c(!InHand(o, 0, Skull), "a normal copy does nothing");
        });
        T("P19 Pikeru's Second Sight", c => { const string n = "Pikeru's Second Sight"; var s = T3(new[] { n }, none); SetTrap(s, 0, n); Use(s, n); var l = Seen(s, 0); Turn(s, 1); c(l.Count == 1, $"their first draw ({l.Count})"); Turn(s, 2); c(l.Count == 2, $"their second ({l.Count})"); Turn(s, 2); c(l.Count == 2, $"no third ({l.Count})"); });
        T("P19 Pot of Generosity", c => { const string n = "Pot of Generosity"; var s = T3(new[] { n, Kuri, Axe, Skull }, none); Hand(s, 0, n, Kuri, Axe, Skull); Use(s, n, Kuri, Axe); c(H(s, 0) == 1 && InHand(s, 0, Skull) && s.D.P(0).Deck.Any(k => k.Name == Kuri), "2 back"); var o = T3(new[] { n, Kuri }, none); Hand(o, 0, n, Kuri); c(!Can(o, n), "needs 2 others"); });
        T("P19 Rising Energy", c => { const string n = "Rising Energy"; var s = T3(new[] { n, Kuri, Axe }, none); var m = Put(s, 0, Axe); Hand(s, 0, Kuri); SetTrap(s, 0, n); Use(s, n, Kuri, Axe); c(s.D.Atk(m) == 3200, "+1500"); Turn(s); c(s.D.Atk(m) == 1700, "until the End Phase"); });
        T("P19 Secrets of the Gallant", c =>
        {
            const string n = "Secrets of the Gallant"; var s = T3(new[] { n, Axe, Kuri }, new[] { Skull, Pot, Jar }); Put(s, 0, Axe); Put(s, 0, Kuri); SetTrap(s, 0, n); Hand(s, 1, Skull, Pot, Jar); int ev = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Discarded && e.Player == 1) ev++; }; Use(s, n, Axe); Direct(s, Axe); c(H(s, 1) == 1 && ev == 1, $"2 at once ({ev})");
            var e2 = T3(new[] { n, Kuri }, none); Put(e2, 0, Kuri); SetTrap(e2, 0, n); c(!Can(e2, n), "a Normal Monster");
            var t = T3(new[] { n, Axe }, new[] { Skull, Off }); Put(t, 0, Axe); SetTrap(t, 0, n); t.D.RefreshPrompt(); t.Do(Act.Activate, n); var p = t.D.Pending; c(p?.Kind == Ask.Pick || t.D.Chain.Count == 1 && t.D.Chain[0].X.T.Any(k => k.Name == Axe), "selected at activation");
        });
        T("P19 Super Double Summon", c =>
        {
            const string n = "Super Double Summon"; var s = T3(new[] { n, Gem, Axe }, none); var g = Put(s, 0, Gem); Hand(s, 0, n, Axe); int sum = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Summoned && e.Card == g) sum++; }; Use(s, n, Gem); c(g.Var("gemini") == 1 && sum == 1, $"a real Normal Summon ({sum})"); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card?.Name == Axe), "the turn's own Normal Summon stays"); s.Do(Act.EndTurn); Go(s); c(InHand(s, 0, Gem), "back in the End Phase");
            c(!Can(s, n), "gone"); var o = T3(new[] { n, Axe }, none); Put(o, 0, Axe); Hand(o, 0, n); c(!Can(o, n), "no Gemini");
        });
        T("P19 The Secret of the Bandit", c =>
        {
            const string n = "The Secret of the Bandit"; var s = T3(new[] { n, Axe }, new[] { Skull, Pot }); Put(s, 0, Axe); Hand(s, 0, n); Hand(s, 1, Skull, Pot); Use(s, n, Axe); Direct(s, Axe); c(H(s, 1) == 1, "one random card");
            var m = T3(new[] { n, Axe }, none); Put(m, 0, Axe); Hand(m, 0, n); ToBattle(m); Main2(m); c(!Can(m, n), "Main Phase 1 only"); var e = T3(new[] { n }, none); Hand(e, 0, n); c(!Can(e, n), "no monster");
        });
        T("P19 Trap Dustshoot", c => { const string n = "Trap Dustshoot"; var s = T3(new[] { n }, new[] { Kuri, Axe, Pot, Jar }); SetTrap(s, 0, n); Hand(s, 1, Kuri, Axe, Pot); c(!Can(s, n), "3 cards"); Hand(s, 1, Kuri, Axe, Pot, Jar); Use(s, n, Axe); c(H(s, 1) == 3 && s.D.P(1).Deck.Any(k => k.Name == Axe), "back into the Deck"); });
        T("P19 Yu-Jo Friendship", c =>
        {
            const string n = "Yu-Jo Friendship"; var s = T3(new[] { n, "Unity" }, none); s.D.P(0).Lp = 2000; Hand(s, 0, n, "Unity"); Use(s, n); c(Lp(s, 0) == 5000 && Lp(s, 1) == 5000, "half of 10000 each");
            var r = T3(new[] { n }, none); r.D.P(0).Lp = 2000; Hand(r, 0, n); r.D.RefreshPrompt(); r.Do(Act.Activate, n); for (int g = 0; g < 30 && r.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Kind == Ask.YesNo && p.Player == 1) r.D.Submit(new Command(1, new[] { 1 })); else Go1(r); } c(Lp(r, 0) == 2000, "refused");
        });

        // ------------------------------------------------------------------ Attack / battle control

        T("P19 A Feint Plan", c =>
        {
            const string n = "A Feint Plan"; var s = T3(new[] { n }, new[] { Skull }); SetTrap(s, 0, n); s.D.RefreshPrompt(); var h = T3(new[] { n, Axe, "Jinzo #7" }, new[] { Skull, Kuri }); Put(h, 0, Axe); Put(h, 0, "Jinzo #7"); Put(h, 1, Skull, set: true); SetTrap(h, 0, n); Use(h, n);
            c(!CanHit(h, Axe), "neither the Set monster nor past it"); c(CanDirect(h, "Jinzo #7"), "a direct attacker may"); Put(h, 1, Kuri); c(CanStrike(h, Axe, Kuri), "a face-up one may be attacked");
            var e = T3(new[] { n, Axe }, none); Put(e, 0, Axe); SetTrap(e, 0, n); Use(e, n); c(CanDirect(e, Axe), "an empty field: direct");
        });
        T("P19 Absolute End", c =>
        {
            const string n = "Absolute End"; var s = T3(new[] { n, Elf }, new[] { Axe, Skull }); SetTrap(s, 0, n); Put(s, 0, Elf); c(!Can(s, n), "not in your own turn"); Turn(s); Put(s, 1, Axe); Put(s, 1, Skull); Attack(s, Axe, Elf); c(With(s, n), "used on the attack"); c(Lp(s, 0) == 6300, $"that attack is direct ({Lp(s, 0)})"); s.D.RefreshPrompt(); Direct(s, Skull); c(Lp(s, 0) == 3800 && s.Mon(0, Elf) != null, "so is the next");
        });
        T("P19 An Unfortunate Report", c =>
        {
            const string n = "An Unfortunate Report"; var s = T3(new[] { n }, new[] { Axe }); SetTrap(s, 0, n); Use(s, n); Turn(s); Put(s, 1, Axe); int starts = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.BattleStart) starts++; }; Direct(s, Axe); Main2(s); if (HasBattle(s)) ToBattle(s); s.D.RefreshPrompt(); if (CanDirect(s, Axe)) Direct(s, Axe); c(Lp(s, 0) == 8000 - 3400 && starts == 2, $"two Battle Phases ({starts}, {Lp(s, 0)})");
        });
        T("P19 Astral Barrier", c => { const string n = "Astral Barrier"; var s = T3(new[] { n, Kuri }, new[] { Axe }); Up(s, 0, n); Put(s, 0, Kuri); Turn(s); Put(s, 1, Axe); Hit(s, Axe, Kuri); c(s.Mon(0, Kuri) != null && Lp(s, 0) == 6300, "direct instead"); });
        T("P19 Banner of Courage", c => { const string n = "Banner of Courage"; var s = T3(new[] { n, Axe }, new[] { Skull }); Up(s, 0, n); var a = Put(s, 0, Axe); var k = Put(s, 1, Skull); c(s.D.Atk(a) == 1700, "Main Phase"); ToBattle(s); c(s.D.Atk(a) == 1900 && s.D.Atk(k) == 2500, "Battle Phase"); Turn(s); ToBattle(s); c(s.D.Atk(a) == 1700, "not in theirs"); });
        T("P19 Bark of Dark Ruler", c =>
        {
            const string n = "Bark of Dark Ruler"; var s = T3(new[] { n, Skull }, new[] { BE }); Put(s, 0, Skull); Put(s, 1, BE); SetTrap(s, 0, n); Attack(s, Skull, BE); c(With2(s, n, "600"), "used"); c(s.Mon(1, BE) == null && s.Mon(0, Skull) != null && Lp(s, 0) == 7400 && Lp(s, 1) == 7900, $"600 for 600 ({Lp(s, 0)}, {Lp(s, 1)})");
            var w = T3(new[] { n, Axe }, new[] { BE }); Put(w, 0, Axe); Put(w, 1, BE); SetTrap(w, 0, n); Attack(w, Axe, BE); c(!With2(w, n, "600"), "a Warrior battles");
        });
        T("P19 Checkmate", c =>
        {
            const string n = "Checkmate", Soldier = "Archfiend Soldier"; var s = T3(new[] { n, King, Soldier }, new[] { BE }); Put(s, 0, King); Put(s, 1, BE); Hand(s, 0, n); c(!Can(s, n), "not the only Terrorking"); Put(s, 0, Soldier); Use(s, n, Soldier); c(CanDirect(s, King) && InGy(s, 0, Soldier), "direct");
            var t = T3(new[] { n, King, King }, new[] { BE }); Put(t, 0, King); Put(t, 0, King); Put(t, 1, BE); Hand(t, 0, n); Use(t, n); c(CanDirect(t, King), "one of two may be Tributed");
        });
        T("P19 Covering Fire", c =>
        {
            const string n = "Covering Fire"; var s = T3(new[] { n, Axe, Skull }, new[] { BE }); var a = Put(s, 0, Axe); var k = Put(s, 0, Skull); SetTrap(s, 0, n); Turn(s); Put(s, 1, BE); int atk = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.AfterCalc) atk = s.D.Atk(a); }; Attack(s, BE, Axe); c(With(s, n, Skull), "used"); c(s.Mon(1, BE) == null && Lp(s, 1) == 6800, $"4200 against 3000 ({Lp(s, 1)})"); c(s.D.Atk(a) == 1700 && s.D.Atk(k) == 2500, $"only for the Damage Step ({s.D.Atk(a)})");
            var o = T3(new[] { n, Axe }, new[] { BE }); Put(o, 0, Axe); SetTrap(o, 0, n); Turn(o); Put(o, 1, BE); Attack(o, BE, Axe); c(!With(o, n), "no other monster");
        });
        T("P19 Delta Attacker", c =>
        {
            const string n = "Delta Attacker"; var s = T3(new[] { n, Axe, Axe, Axe }, new[] { BE, Off }); Put(s, 0, Axe); Put(s, 0, Axe); Hand(s, 0, n); Put(s, 1, BE); c(!Can(s, n), "2"); Put(s, 0, Axe); Use(s, n); c(CanDirect(s, Axe), "3: direct"); Direct(s, Axe); Direct(s, Axe); Direct(s, Axe); c(Lp(s, 1) == 2900, "all three");
            const string Ring = "Compulsory Evacuation Device"; var q = T3(new[] { n, Axe, Axe, Axe }, new[] { BE, Ring }); for (int i = 0; i < 3; i++) Put(q, 0, Axe); Put(q, 1, BE); SetTrap(q, 1, Ring); Hand(q, 0, n); q.D.RefreshPrompt(); q.Do(Act.Activate, n); c(With(q, Ring, Axe), "one is returned in response"); c(!CanDirect(q, Axe), "no crash, no direct attack");
        });
        T("P19 Dimension Wall", c => { const string n = "Dimension Wall"; var s = T3(new[] { n }, new[] { Skull }); SetTrap(s, 0, n); Turn(s); Put(s, 1, Skull); Attack(s, Skull, null); c(With(s, n), "used"); c(Lp(s, 0) == 8000 && Lp(s, 1) == 5500, "they take it"); });
        T("P19 Flashbang", c =>
        {
            const string n = "Flashbang"; var s = T3(new[] { n }, new[] { Skull, Axe }); SetTrap(s, 0, n); Turn(s); Put(s, 1, Skull); Put(s, 1, Axe); Attack(s, Skull, null); c(With(s, n), "after the direct attack"); c(Lp(s, 0) == 5500 && s.D.TurnPlayer == 0, $"their turn is over ({Lp(s, 0)}, player {s.D.TurnPlayer})");
            var m = T3(new[] { n, Elf }, new[] { Skull }); SetTrap(m, 0, n); Put(m, 0, Elf); Turn(m); Put(m, 1, Skull); Attack(m, Skull, Elf); c(!With(m, n), "not for an attack on a monster");
        });
        T("P19 Frozen Soul", c =>
        {
            const string n = "Frozen Soul"; var s = T3(new[] { n }, new[] { Axe }); SetTrap(s, 0, n); s.D.P(0).Lp = 6001; c(!Can(s, n), "1999 lower"); s.D.P(0).Lp = 6000; Use(s, n); Turn(s); Put(s, 1, Axe); c(!HasBattle(s), "their next Battle Phase"); Turn(s, 2); c(HasBattle(s), "only that one");
            var t = T3(new[] { n }, new[] { Axe, Pot }); SetTrap(t, 0, n); Turn(t); t.D.P(0).Lp = 5000; Put(t, 1, Axe); Hand(t, 1, Pot); t.D.RefreshPrompt(); t.Do(Act.Activate, Pot); c(With(t, n), "in their Main Phase 1"); c(!HasBattle(t), "this turn's is the next one"); Turn(t, 2); c(HasBattle(t), "and no second one");
        });
        T("P19 Otherworld - The \"A\" Zone", c =>
        {
            const string n = "Otherworld - The \"A\" Zone", A = "Alien Warrior"; var s = T3(new[] { n, A }, new[] { Skull }); Up(s, 0, n); var a = Put(s, 0, A); var d = CardDb.Shared.Named(A)!; Put(s, 1, Skull); Hit(s, A, Skull); c(Lp(s, 0) == 8000 - (2200 - d.Atk), $"2500 - 300 ({Lp(s, 0)})");
        });
        T("P19 Secret Pass to the Treasures", c =>
        {
            const string n = "Secret Pass to the Treasures"; var s = T3(new[] { n, Kuri, Axe }, new[] { BE, "Rush Recklessly" }); Put(s, 0, Kuri); Put(s, 0, Axe); Put(s, 1, BE); Hand(s, 0, n); Use(s, n, Kuri); c(CanDirect(s, Kuri) && !CanDirect(s, Axe), "Kuriboh only"); var e = T3(new[] { n, Axe }, none); Put(e, 0, Axe); Hand(e, 0, n); c(!Can(e, n), "1700 is too much");
            var t = T3(new[] { n, Kuri }, new[] { BE }); Put(t, 0, Kuri); Hand(t, 0, n); t.D.RefreshPrompt(); t.Do(Act.Activate, n); c(t.D.Pending?.Kind == Ask.Pick || t.D.Chain.Count == 1 && t.D.Chain[0].X.T.Count == 1, "selected at activation");
        });
        T("P19 Terra Firma Gravity", c =>
        {
            const string n = "Terra Firma Gravity"; Sc N(bool terra) { var s = new Sc(new[] { n, Kuri }, new[] { Axe, Skull, "Jinzo #7", Mst }, classic: false, extra0: new[] { Terra }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); foreach (var p in s.D.Players) Hand(s, p.Index); SetTrap(s, 0, n); Put(s, 0, Kuri); if (terra) { var t = s.D.P(0).Extra.First(); s.D.P(0).Extra.Remove(t); s.D.Place(t, 0, Loc.Monster); t.FaceUp = true; } Turn(s); foreach (var m in new[] { Axe, Skull, "Jinzo #7" }) Put(s, 1, m); return s; }
            var s = N(true); Attack(s, Skull, Kuri); c(With(s, n), "used"); c(!CanStrike(s, Axe, Kuri) && CanStrike(s, Axe, Terra), "Level 4: only Terra Firma"); c(!CanDirect(s, "Jinzo #7"), "nor directly"); c(!CanEnd(s), "it must attack");
            var o = N(false); Attack(o, Skull, Kuri); c(!With(o, n), "needs Terra Firma");
        });
        T("P19 Thunder of Ruler", c => { const string n = "Thunder of Ruler"; var s = T3(new[] { n }, new[] { Axe }); SetTrap(s, 0, n); c(!Can(s, n), "not now"); s.Do(Act.EndTurn); c(With(s, n), "in their Standby Phase"); Put(s, 1, Axe); c(!HasBattle(s), "no Battle Phase"); });
        T("P19 Wall of Revealing Light", c => { const string n = "Wall of Revealing Light"; var s = T3(new[] { n }, new[] { Axe, Skull }); SetTrap(s, 0, n); Use(s, n, "2000"); c(Lp(s, 0) == 6000, "paid 2000"); Turn(s); Put(s, 1, Axe); Put(s, 1, Skull); c(!CanHit(s, Axe) && CanHit(s, Skull), "1700 can't, 2500 can"); });

        // ------------------------------------------------------------------ older cards whose event opened no window
        T("P19 Tragedy", c =>
        {
            const string n = "Tragedy", Stop = "Stop Defense", Eno = "Enemy Controller"; _ = Stop; var s = T3(new[] { n, Eno }, new[] { Skull, Axe }); SetTrap(s, 0, n); Put(s, 1, Skull); Def(Put(s, 1, Axe)); Hand(s, 0, Eno); s.D.RefreshPrompt(); s.Do(Act.Activate, Eno); c(With(s, n, Skull), "their monster changed to Defense Position"); c(!s.D.P(1).MonstersOnField.Any(), "all their Defense Position monsters");
            var m = T3(new[] { n }, new[] { Skull }); SetTrap(m, 0, n); Turn(m); var k = Put(m, 1, Skull); k.Vars.Remove("summonturn"); m.D.RefreshPrompt(); var p = m.D.Pending!; int i = p.Options.FindIndex(o => o.Act == Act.ChangePos && o.Card == k); if (i >= 0) { m.D.Submit(new Command(p.Player, new[] { i })); c(With(m, n), "a manual change"); c(m.Mon(1, Skull) == null, "destroyed"); }
        });
        T("P19 Inferno Tempest", c =>
        {
            const string n = "Inferno Tempest"; var s = T3(new[] { n, Kuri }, new[] { BE, Skull }); SetTrap(s, 0, n); Gy(s, 0, Kuri); Turn(s); Put(s, 1, BE); Attack(s, BE, null); c(With(s, n), "after 3000 Battle Damage"); c(!s.D.Players.Any(q => q.Deck.Concat(q.Grave).Any(k => k.Data.IsMonster)), "no monster left in a Deck or GY");
            var l = T3(new[] { n }, new[] { Skull }); SetTrap(l, 0, n); Turn(l); Put(l, 1, Skull); Attack(l, Skull, null); c(!With(l, n), "2500 isn't enough");
        });
        T("P19 Thunder Ball", c =>
        {
            const string n = "Thunder Ball"; var s = T3(new[] { n, Axe }, new[] { Kuri }); Put(s, 0, Axe); Put(s, 1, Kuri); Hand(s, 0, n); Attack(s, Axe, Kuri); c(With(s, n), "at the end of the Damage Step"); c(s.Mon(0, n) != null, "Special Summoned");
            var o = T3(new[] { Axe }, new[] { n, Kuri }); Put(o, 0, Axe); Put(o, 1, Kuri); Hand(o, 1, n); Attack(o, Axe, Kuri); c(With(o, n) && o.Mon(1, n) != null, "in either player's turn");
        });
    }

    /// With, for a card that asks for a text option.
    static bool With2(Sc s, string card, string text)
    {
        bool used = false;
        for (int g = 0; g < 200 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
        {
            if (!used && p.Kind == Ask.Respond && Offers(s, card)) { used = true; s.Respond(card); continue; }
            int i = p.Options.FindIndex(o => o.Text == text);
            if (i >= 0) s.D.Submit(new Command(p.Player, new[] { i })); else Go1(s);
        }
        return used;
    }
}
