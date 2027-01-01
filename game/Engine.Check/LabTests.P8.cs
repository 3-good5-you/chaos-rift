using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 3.0 expansion, patch 8: every card of the groups "Six Samurai" and "LV monsters" against its text.
static partial class LabTests
{
    static void Patch8(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Mst = "Mystical Space Typhoon", Wall = "Giant Soldier of Stone", Pot = "Pot of Greed", Neo = "Neo the Magic Swordsman", Off = "Offerings to the Doomed", Moon = "Book of Moon", Hole = "Dark Hole", Grav = "Gravity Bind", Pin = "Messenger of Peace", Crow = "D.D. Crow", Bug = "Man-Eater Bug",
            Irou = "The Six Samurai - Irou", Kamon = "The Six Samurai - Kamon", Nisashi = "The Six Samurai - Nisashi", Yaichi = "The Six Samurai - Yaichi", Yariza = "The Six Samurai - Yariza", Zanji = "The Six Samurai - Zanji",
            Grand = "Grandmaster of the Six Samurai", Shogun = "Great Shogun Shien", Enishi = "Enishi, Shien's Chancellor", United = "Six Samurai United", Ret = "Return of the Six Samurai";
        string[] none = Array.Empty<string>();
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        bool CanSs(Sc s, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == card); }
        bool InGy(Sc s, int p, string n) => s.D.P(p).Grave.Any(x => x.Name == n);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        bool Chain(Sc s, string card, string[] want, string resp, params string[] rw)
        {
            s.D.RefreshPrompt(); s.Do(Act.Activate, card); var w = want.ToList();
            for (int g = 0; g < 50 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p && !(p.Kind == Ask.Respond && s.D.Chain.Count > 0 && Offers(s, resp)); g++)
            { int i = p.Kind == Ask.Pick ? p.Options.FindIndex(o => o.Card != null && w.Contains(o.Card.Name)) : -1; if (i >= 0) { w.Remove(p.Options[i].Card!.Name); s.D.Submit(new Command(p.Player, new[] { i })); } else Go1(s); }
            return With(s, resp, rw);
        }

        T("P8 Backs to the Wall", c =>
        {
            const string n = "Backs to the Wall";
            var s = T3(new[] { n, Irou, Irou, Kamon, Zanji }, none); SetTrap(s, 0, n); Put(s, 0, Irou); Gy(s, 0, Irou); c(!Offer(s, n), "only one you already control"); Gy(s, 0, Kamon); Gy(s, 0, Zanji); Use(s, n, Kamon, Zanji); c(s.D.P(0).MonstersOnField.Count() == 3 && Lp(s, 0) == 100 && InGy(s, 0, Irou), "all with different names");
            var t = T3(new[] { n, Kamon }, new[] { Crow }); SetTrap(t, 0, n); Gy(t, 0, Kamon); Hand(t, 1, Crow); c(Chain(t, n, none, Crow, Kamon) && Lp(t, 0) == 100, $"the LP are a cost ({Lp(t, 0)})");
            var l = NoSpecial(T3(new[] { n, Kamon }, none)); SetTrap(l, 0, n); Gy(l, 0, Kamon); c(!Offer(l, n), "not when you can't Special Summon");
        });
        T("P8 Breakthrough!", c =>
        {
            const string n = "Breakthrough!";
            var s = T3(new[] { n, Zanji, Kamon, Shogun }, new[] { Kuri, Wall }); SetTrap(s, 0, n); var z = Put(s, 0, Zanji, set: true); c(!Offer(s, n), "a face-down one"); z.FaceUp = true; z.Defense = false; Put(s, 0, Kamon); Put(s, 0, Shogun); Put(s, 1, Kuri); Put(s, 1, Wall).Defense = true; Use(s, n, Zanji); c(!CanDirect(s, Kamon), "not yet"); Hit(s, Zanji, Kuri); c(CanDirect(s, Kamon) && CanDirect(s, Shogun), "after it destroyed a monster");
            var t = T3(new[] { n, Zanji, Kamon }, new[] { Kuri, Moon }); SetTrap(t, 0, n); Put(t, 0, Zanji); Put(t, 0, Kamon); SetTrap(t, 1, Moon); t.D.RefreshPrompt(); t.Do(Act.Activate, n); c(t.Has(Ask.Pick) && t.D.Chain.Count == 0 || t.D.Pending!.Kind != Ask.Respond, "selected when activated");
        });
        T("P8 Cunning of the Six Samurai", c =>
        {
            const string n = "Cunning of the Six Samurai";
            var s = T3(new[] { n, Kamon }, new[] { Zanji }); Hand(s, 0, n); Gy(s, 1, Zanji); c(!Offer(s, n), "no Six Samurai to send"); Put(s, 0, Kamon); Use(s, n, Kamon, Zanji); c(s.Mon(0, Zanji) != null && InGy(s, 0, Kamon), "from their GY");
            var t = T3(new[] { n, Kamon }, none); Hand(t, 0, n); Put(t, 0, Kamon); c(Offer(t, n), "the one sent can be the target"); Use(t, n, Kamon, Kamon); c(t.Mon(0, Kamon) != null, "it comes back");
            var u = NoSpecial(T3(new[] { n, Kamon, Zanji }, none)); Hand(u, 0, n); Put(u, 0, Kamon); Gy(u, 0, Zanji); c(!Offer(u, n), "not when you can't Special Summon");
        });
        T("P8 Double-Edged Sword Technique, Return of the Six Samurai", c =>
        {
            const string n = "Double-Edged Sword Technique";
            var s = T3(new[] { n, Kamon, Zanji }, none); SetTrap(s, 0, n); Gy(s, 0, Kamon); c(!Offer(s, n), "1"); Gy(s, 0, Zanji); Use(s, n, Kamon, Zanji); var on = s.D.P(0).MonstersOnField.ToList(); c(on.Count == 2 && on.All(x => !x.Defense), "2 in Attack Position"); s.EndTurn(); while (s.D.Pending is { Kind: Ask.YesNo } p) s.D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); Go(s); c(!s.D.P(0).MonstersOnField.Any() && Lp(s, 0) == 8000 - 3300, $"{Lp(s, 0)}");
            var t = T3(new[] { n, Kamon, Zanji }, none); SetTrap(t, 0, n); Gy(t, 0, Kamon); Gy(t, 0, Zanji); Use(t, n, Kamon, Zanji); var k = t.Mon(0, Kamon)!; t.D.Linger(int.MaxValue, (q, x, p) => q == Q.DestroyByEffect && x == k); Turn(t); c(k.Loc == Loc.Monster && Lp(t, 0) == 8000 - 1800, $"only what was destroyed: {Lp(t, 0)}");
            var e = T3(new[] { n, Kamon, Enishi, Zanji }, none); SetTrap(e, 0, n); Gy(e, 0, Kamon); Gy(e, 0, Enishi); c(!Offer(e, n), "Enishi was never Summoned properly");
            var r = T3(new[] { Ret, Zanji }, none); SetTrap(r, 0, Ret); c(!Offer(r, Ret), "empty GY"); Gy(r, 0, Zanji); Use(r, Ret, Zanji); c(r.Mon(0, Zanji) != null, "back"); Turn(r); c(InGy(r, 0, Zanji), "destroyed in the End Phase");
        });
        T("P8 Enishi, Grandmaster, Great Shogun Shien: their own Summons", c =>
        {
            var s = T3(new[] { Enishi, Kamon, Zanji }, new[] { Skull }); Hand(s, 0, Enishi); Gy(s, 0, Kamon); c(!CanSs(s, Enishi), "1 in the GY"); Gy(s, 0, Zanji); c(CanSs(s, Enishi), "2"); s.Do(Act.Special, Enishi); Go(s, Kamon, Zanji); c(s.Mon(0, Enishi) != null && s.D.P(0).Banished.Count == 2, "banished"); var o = Put(s, 1, Skull); Use(s, Enishi, Skull); c(o.Loc == Loc.Grave && !CanHit(s, Enishi), "destroys, can't attack");
            var g = T3(new[] { Grand, Grand, Kamon, Ret }, none); Hand(g, 0, Grand); c(!CanSs(g, Grand), "no Six Samurai"); Put(g, 0, Kamon); c(CanSs(g, Grand), "with one"); g.Do(Act.Special, Grand); Go(g); Gy(g, 0, Grand); SetTrap(g, 0, Ret); c(!Offer(g, Ret), "only 1: not from the GY either");
            var h = T3(new[] { Shogun, Kamon, Zanji }, none); Hand(h, 0, Shogun); Put(h, 0, Kamon); c(!CanSs(h, Shogun), "1"); Put(h, 0, Zanji); c(CanSs(h, Shogun), "2");
        });
        T("P8 Grandmaster destroyed", c =>
        {
            var s = T3(new[] { Grand, Kamon, Off }, new[] { Off, Skull }); Put(s, 0, Grand); Gy(s, 0, Kamon); Turn(s); Hand(s, 1, Off); Use(s, Off, Grand, Kamon); c(s.D.P(0).Hand.Any(x => x.Name == Kamon), "by their effect: 1 back");
            var t = T3(new[] { Grand, Kamon, Off }, none); Put(t, 0, Grand); Gy(t, 0, Kamon); Hand(t, 0, Off); Use(t, Off, Grand, Kamon); c(InGy(t, 0, Kamon), "not by your own");
            var u = T3(new[] { Grand, Kamon }, new[] { Skull }); Put(u, 0, Grand); Gy(u, 0, Kamon); Turn(u); Put(u, 1, Skull); Hit(u, Skull, Grand); c(InGy(u, 0, Kamon) && InGy(u, 0, Grand), "not by battle");
        });
        T("P8 Great Shogun Shien", c =>
        {
            var s = T3(new[] { Shogun, Kamon }, new[] { Mst, Pot, Pot, "Wave-Motion Cannon", Off }); var sh = Put(s, 0, Shogun); var k = Put(s, 0, Kamon); Turn(s, 1); Hand(s, 1, "Wave-Motion Cannon"); Use(s, "Wave-Motion Cannon"); Turn(s, 2); Hand(s, 1, Pot, Mst); c(Offer(s, Pot), "the first"); Use(s, Pot); c(!Offer(s, Mst), "no second one"); c(Offer(s, "Wave-Motion Cannon"), "the effect of a face-up card isn't activating a card");
            var t = T3(new[] { Shogun, Kamon }, new[] { Off, Pot }); sh = Put(t, 0, Shogun); k = Put(t, 0, Kamon); Turn(t); Hand(t, 1, Off); Use(t, Off, Shogun, Kamon); c(sh.Loc == Loc.Monster && k.Loc == Loc.Grave, "a Six Samurai destroyed instead");
        });
        T("P8 Legendary Ebon Steed, Spirit of the Six Samurai", c =>
        {
            const string Eb = "Legendary Ebon Steed", Sp = "Spirit of the Six Samurai";
            var s = T3(new[] { Eb, Zanji, Neo }, new[] { Skull, Off }); Hand(s, 0, Eb); Put(s, 0, Neo); c(!Offer(s, Eb), "no Six Samurai"); var z = Put(s, 0, Zanji); Use(s, Eb, Zanji); c(s.D.Atk(z) == 2000 && s.D.Def(z) == 1500, "+200"); Turn(s); Put(s, 1, Skull); Hit(s, Skull, Zanji); c(z.Loc == Loc.Monster && InGy(s, 0, Eb), "the Steed goes instead");
            var t = T3(new[] { Sp, Zanji }, new[] { Kuri, Kuri }); Put(t, 0, Sp); var tz = Put(t, 0, Zanji); Use(t, Sp, Zanji); c(t.D.Atk(tz) == 2300, $"+500 ({t.D.Atk(tz)})"); Put(t, 1, Kuri); int h = t.D.P(0).Hand.Count; Hit(t, Zanji, Kuri); c(t.D.P(0).Hand.Count == h + 1, "draws 1");
        });
        T("P8 Shien's Castle of Mist, Swift Samurai Storm!", c =>
        {
            const string Ca = "Shien's Castle of Mist", St = "Swift Samurai Storm!";
            var s = T3(new[] { Ca, Zanji, Neo }, new[] { Skull }); Up(s, 0, Ca); var z = Put(s, 0, Zanji); Turn(s); var o = Put(s, 1, Skull); Hit(s, Skull, Zanji); c(z.Loc == Loc.Grave && Lp(s, 0) == 7800 && s.D.Atk(o) == 2500, $"2000 against 1800 ({Lp(s, 0)}), only then");
            var t = T3(new[] { St, Zanji, Kamon, Neo }, new[] { Kuri, Kuri }); Up(t, 0, St); var tz = Put(t, 0, Zanji); var tk = Put(t, 0, Kamon); var tn = Put(t, 0, Neo); Put(t, 1, Kuri); Put(t, 1, Kuri); Hit(t, Zanji, Kuri); c(t.D.Atk(tz) == 2100 && t.D.Atk(tk) == 1800 && t.D.Atk(tn) == 1700, "+300"); Hit(t, Kamon, Kuri); c(t.D.Atk(tk) == 1800, "the first battle only"); Turn(t); c(t.D.Atk(tk) == 1500, "until the end of the turn");
        });
        T("P8 Shien's Footsoldier, Shien's Spy, Tenkabito Shien", c =>
        {
            const string Fo = "Shien's Footsoldier", Sp = "Shien's Spy", Te = "Tenkabito Shien";
            var s = T3(new[] { Fo, Kamon, Zanji }, new[] { Skull }); Put(s, 0, Fo); Turn(s); Put(s, 1, Skull); Hit(s, Skull, Fo, Kamon); c(s.Mon(0, Kamon) != null, "Level 3 or lower from the Deck");
            var t = T3(new[] { Sp, Neo }, none); Hand(t, 0, Sp); var n = Put(t, 0, Neo, set: true); c(!Offer(t, Sp), "face-down"); n.FaceUp = true; Use(t, Sp, Neo); c(n.Controller == 1, "given"); Turn(t); c(n is { Controller: 0, Loc: Loc.Monster }, "back in the End Phase");
            var u = T3(new[] { Te }, new[] { "Torrential Tribute", "Trap Hole", Skull }); Hand(u, 0, Te); SetTrap(u, 1, "Torrential Tribute"); u.D.RefreshPrompt(); u.Do(Act.Summon, Te); With(u, "Torrential Tribute"); c(u.Mon(0, Te) != null, "unaffected by Traps");
        });
        T("P8 Six Samurai United", c =>
        {
            var s = T3(new[] { United, Kamon, Zanji, Irou, Ret, Pot, Kuri }, none); var u = Up(s, 0, United); c(!Offer(s, United), "no counter"); Hand(s, 0, Kamon); s.D.RefreshPrompt(); s.Do(Act.Summon, Kamon); Go(s); c(u.Counters("bushido") == 1, "Normal Summon"); Gy(s, 0, Zanji); SetTrap(s, 0, Ret); Use(s, Ret, Zanji); c(u.Counters("bushido") == 2, "Special Summon"); Hand(s, 0, none); Use(s, United); c(s.D.P(0).Hand.Count == 2 && u.Loc == Loc.Grave, "2 cards");
            var t = T3(new[] { United, "Double-Edged Sword Technique", Kamon, Zanji }, none); var tu = Up(t, 0, United); Gy(t, 0, Kamon); Gy(t, 0, Zanji); SetTrap(t, 0, "Double-Edged Sword Technique"); Use(t, "Double-Edged Sword Technique", Kamon, Zanji); c(tu.Counters("bushido") == 1, $"two at the same time: 1 ({tu.Counters("bushido")})");
            var m = T3(new[] { United, Kamon, Zanji, Grav }, new[] { Mst }); var mu = Up(m, 0, United); SetTrap(m, 0, Grav); Hand(m, 0, Kamon); m.D.RefreshPrompt(); m.Do(Act.Summon, Kamon); Go(m); Hand(m, 0, none); SetTrap(m, 1, "Mystical Space Typhoon"); m.D.RefreshPrompt(); m.Do(Act.Activate, United); bool seen = false; for (int g = 0; g < 20 && m.D.Pending is { Kind: not (Ask.Main or Ask.Battle) }; g++) { seen |= m.D.Chain.Count > 0; Go1(m); } c(seen && m.D.P(0).Hand.Count == 1, "starts a Chain");
        });
        T("P8 Swiftstrike Armor", c =>
        {
            const string n = "Swiftstrike Armor";
            foreach (bool sam in new[] { true, false }) { var s = T3(new[] { n, Zanji, Neo }, none); Up(s, 0, n); Turn(s); var d = s.D.P(0).Deck; var top = d.First(x => x.Name == (sam ? Zanji : Neo)); d.Remove(top); d.Insert(0, top); Turn(s); c((top.Loc == Loc.Monster) == sam, $"{top.Name}: {top.Loc}"); }
        });
        T("P8 The Six Samurai - Irou, Zanji", c =>
        {
            foreach (bool two in new[] { true, false })
            {
                var s = T3(new[] { Irou, Kamon, Irou }, new[] { "Labyrinth Wall" }); Put(s, 0, Irou); if (two) Put(s, 0, Kamon); var w = Put(s, 1, "Labyrinth Wall", set: true); Hit(s, Irou, "Labyrinth Wall"); c((w.Loc == Loc.Grave) == two && (Lp(s, 0) == 8000) == two, $"Irou, another name: {two}");
                var z = T3(new[] { Zanji, Kamon }, new[] { "Labyrinth Wall" }); Put(z, 0, Zanji); if (two) Put(z, 0, Kamon); w = Put(z, 1, "Labyrinth Wall"); w.Defense = true; Hit(z, Zanji, "Labyrinth Wall"); c((w.Loc == Loc.Grave) == two && Lp(z, 0) == 8000 - 1200, $"Zanji after damage: {two}");
            }
            var d = T3(new[] { Zanji, Kamon }, new[] { Skull }); var dz = Put(d, 0, Zanji); var dk = Put(d, 0, Kamon); Turn(d); Put(d, 1, Skull); Hit(d, Skull, Zanji, Kamon); c(dz.Loc == Loc.Monster && dk.Loc == Loc.Grave && d.Mon(1, Skull) != null, $"Kamon destroyed instead; Zanji didn't attack: {dz.Loc} {dk.Loc} {d.Mon(1, Skull) != null}");
        });
        T("P8 The Six Samurai - Kamon, Yaichi, Nisashi, Yariza", c =>
        {
            var s = T3(new[] { Kamon, Yaichi }, new[] { Grav, Mst }); Put(s, 0, Kamon); var a = Up(s, 1, Grav); var b = SetTrap(s, 1, Mst); c(!Offer(s, Kamon), "alone"); Put(s, 0, Yaichi); Use(s, Kamon, Grav); c(a.Loc == Loc.Grave && !Offer(s, Kamon), "face-up, once"); Use(s, Yaichi, Mst); c(b.Loc == Loc.Grave && !CanHit(s, Kamon) && !CanHit(s, Yaichi), "Set; neither can attack");
            var n = T3(new[] { Nisashi, Kamon }, none); Put(n, 0, Nisashi); Direct(n, Nisashi); c(!CanHit(n, Nisashi), "alone: once"); var m = T3(new[] { Nisashi, Kamon }, none); Put(m, 0, Nisashi); Put(m, 0, Kamon); Direct(m, Nisashi); c(CanHit(m, Nisashi), "twice"); Direct(m, Nisashi); c(!CanHit(m, Nisashi), "not three times");
            var y = T3(new[] { Yariza, Kamon }, new[] { Wall }); Put(y, 0, Yariza); Put(y, 1, Wall); c(!CanDirect(y, Yariza), "alone"); Put(y, 0, Kamon); c(CanDirect(y, Yariza), "direct");
        });

        // ------------------------------------------------------------------ LV monsters
        foreach (var (a, b) in new[] { ("Dark Mimic LV1", "Dark Mimic LV3"), ("Ultimate Insect LV1", "Ultimate Insect LV3"), ("Ultimate Insect LV3", "Ultimate Insect LV5"), ("Ultimate Insect LV5", "Ultimate Insect LV7") })
            T($"P8 {a}: next Level", c =>
            {
                var s = T3(new[] { a, b }, none); Put(s, 0, a); Turn(s); c(s.Mon(0, a) != null, "not in theirs"); Turn(s); c(s.Mon(0, b) != null && InGy(s, 0, a), "your Standby Phase");
                var l = NoSpecial(T3(new[] { a, b }, none)); Put(l, 0, a); Turn(l, 2); c(l.Mon(0, a) != null, "not sent when nothing can be Summoned");
            });
        T("P8 Dark Mimic LV1 and LV3: draws", c =>
        {
            const string a = "Dark Mimic LV1", b = "Dark Mimic LV3";
            var f = T3(new[] { a }, none); Put(f, 0, a, set: true); f.D.RefreshPrompt(); f.Do(Act.FlipSummon, a); Go(f); c(f.D.P(0).Hand.Count == 1, "FLIP");
            foreach (bool up in new[] { true, false }) { var s = T3(new[] { a, b }, new[] { Skull }); if (up) { Put(s, 0, a); Turn(s, 2); } else Put(s, 0, b); s.Mon(0, b)!.Defense = false; Turn(s); Put(s, 1, Skull); int h = s.D.P(0).Hand.Count; Hit(s, Skull, b); c(s.D.P(0).Hand.Count == h + (up ? 2 : 1), $"by LV1's effect {up}: {s.D.P(0).Hand.Count - h}"); }
        });
        T("P8 Ultimate Insect: stats, Spells", c =>
        {
            var s = T3(new[] { "Ultimate Insect LV1", "Ultimate Insect LV3", "Ultimate Insect LV5", "Ultimate Insect LV7", Moon }, new[] { Skull, Off, Hole }); var i = Put(s, 0, "Ultimate Insect LV1"); var o = Put(s, 1, Skull); Hand(s, 0, Moon); s.D.RefreshPrompt(); s.Do(Act.Activate, Moon); c(!s.Has(Ask.Pick) || s.D.Pending!.Options.All(x => x.Card != i), "Spells don't reach it"); Go(s, Skull); o.FaceUp = true; o.Defense = false; Turn(s); Hand(s, 1, none); Turn(s); c(s.D.Atk(o) == 2200, $"LV3 -300 ({s.D.Atk(o)})"); Turn(s, 2); c(s.D.Atk(o) == 2000, $"LV5 -500 ({s.D.Atk(o)})"); Turn(s, 2); c(s.D.Atk(o) == 1800 && s.D.Def(o) == 500, "LV7 -700 both");
            var t = T3(new[] { "Ultimate Insect LV3" }, new[] { Skull }); Put(t, 0, "Ultimate Insect LV3"); o = Put(t, 1, Skull); c(t.D.Atk(o) == 2500, "not when Summoned another way");
        });
        T("P8 Mystic Swordsman LV4, LV6", c =>
        {
            const string a = "Mystic Swordsman LV4", b = "Mystic Swordsman LV6";
            var s = T3(new[] { a, b }, new[] { "Labyrinth Wall", Kuri }); Hand(s, 0, a); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Summon) && s.D.Pending.Options.Any(o => o.Act == Act.Set && o.Card?.Name == a), "can only be Set: " + string.Join(" ", s.D.Pending.Options.Select(o => o.Act + ":" + o.Card?.Name))); Hand(s, 0, none); Put(s, 0, a); var w = Put(s, 1, "Labyrinth Wall", set: true); Hit(s, a, "Labyrinth Wall"); c(w.Loc == Loc.Grave && Lp(s, 0) == 8000, "destroyed before damage"); Turn(s); c(s.Mon(0, a) != null, "that wasn't by battle");
            var t = T3(new[] { a, b }, new[] { Kuri }); Put(t, 0, a); Put(t, 1, Kuri); Hit(t, a, Kuri); Turn(t); c(t.Mon(0, b) != null, "Levels up in the End Phase");
            var l = NoSpecial(T3(new[] { a, b }, new[] { Kuri })); Put(l, 0, a); Put(l, 1, Kuri); Hit(l, a, Kuri); Turn(l); c(l.Mon(0, a) != null, "not sent for nothing");
            var x = T3(new[] { b }, new[] { "Labyrinth Wall", Pot }); Put(x, 0, b); w = Put(x, 1, "Labyrinth Wall", set: true); Hit(x, b, "Labyrinth Wall"); c(w.Loc == Loc.Deck && x.D.P(1).Deck[0] == w, "on top of the Deck");
            var y = T3(new[] { b }, new[] { "Labyrinth Wall", Pot }); Put(y, 0, b); w = Put(y, 1, "Labyrinth Wall", set: true); y.D.Linger(int.MaxValue, (q, k, p) => q == Q.DestroyByEffect && k == w); Hit(y, b, "Labyrinth Wall"); c(w.Loc == Loc.Monster, "can't be destroyed: stays");
        });
        T("P8 Silent Magician LV4, LV8", c =>
        {
            const string a = "Silent Magician LV4", b = "Silent Magician LV8";
            var s = T3(new[] { a, b }, new[] { Pot, Hole, Skull }); var m = Put(s, 0, a); Turn(s); c(m.Counters("spell") == 1 && s.D.Atk(m) == 1500, "their draw"); Hand(s, 1, Pot); Use(s, Pot); c(m.Counters("spell") == 2, "2 cards at once: 1 counter");
            for (int i = 0; i < 6 && m.Counters("spell") < 5; i++) Turn(s, 1); c(m.Counters("spell") == 5, "5"); Turn(s, 1); var e = s.Mon(0, b); c(e != null, "your next Standby Phase"); Turn(s); Hand(s, 1, Hole); Use(s, Hole); c(e!.Loc == Loc.Monster, "unaffected by their Spells");
            var t = T3(new[] { a, b }, none); m = Put(t, 0, a); Turn(t); m.Vars["ctr:spell"] = 4; Turn(t, 2); c(m.Counters("spell") == 5, "5"); t.EndTurn(); for (int g = 0; g < 60 && t.D.Pending is { } p && (p.Kind is not (Ask.Main or Ask.Battle)); g++) { if (p.Kind == Ask.YesNo) t.D.Submit(new Command(p.Player, new[] { p.Options.FindIndex(o => o.Text is "No" or "NO" or "no") is var no && no >= 0 ? no : 1 })); else Go1(t); } c(t.Mon(0, a) != null, "declined"); Turn(t, 2); c(t.Mon(0, a) != null && t.Mon(0, b) == null, "only in your next turn");
        });
        T("P8 Allure Queen", c =>
        {
            const string a = "Allure Queen LV3", b = "Allure Queen LV5", d = "Allure Queen LV7";
            var s = T3(new[] { a, b, d }, new[] { Kuri, Neo, Skull }); Put(s, 0, a); var big = Put(s, 1, Skull); c(!Offer(s, a), "Level 6"); var k = Put(s, 1, Kuri); Use(s, a, Kuri); c(k.EquippedTo == s.Mon(0, a) && !Offer(s, a), "equipped, only one"); Turn(s); s.D.Boost(big, 0); s.Mon(0, a)!.Defense = false; Hit(s, Skull, a); c(s.Mon(0, a) != null && k.Loc == Loc.Grave, "the equipped monster is destroyed instead"); Turn(s); c(s.Mon(0, a) != null, "nothing equipped: no Level up");
            var t = T3(new[] { a, b, d }, new[] { Kuri, Neo, Skull }); Put(t, 0, a); Put(t, 1, Kuri); Use(t, a, Kuri); Turn(t, 2); c(t.Mon(0, b) != null, "LV5"); Put(t, 1, Neo); c(Offer(t, b), "Level 5 or lower"); Use(t, b, Neo); Turn(t, 2); c(t.Mon(0, d) != null, "LV7"); Put(t, 1, Skull, set: true); Use(t, d, Skull); c(t.D.P(1).MonstersOnField.Count() == 0, "any monster");
            var u = T3(new[] { b }, new[] { Neo }); Put(u, 0, b); Put(u, 1, Neo); c(!Offer(u, b), "not when Summoned another way");
            var v = T3(new[] { a }, new[] { Kuri, "Compulsory Evacuation Device", Kuri }); Put(v, 0, a); Put(v, 1, Kuri); Put(v, 1, Kuri); SetTrap(v, 1, "Compulsory Evacuation Device"); c(Chain(v, a, new[] { Kuri }, "Compulsory Evacuation Device", Kuri), "chained"); c(v.D.P(0).Spells.All(x => x == null) && v.D.P(1).MonstersOnField.Count() == 1, "the selected one is gone: no other");
        });
        T("P8 Dark Lucius", c =>
        {
            const string a = "Dark Lucius LV4", b = "Dark Lucius LV6", d = "Dark Lucius LV8", San = "Sangan";
            var s = T3(new[] { a, b, d }, new[] { Kuri, San, Bug, Kuri }); var l = Put(s, 0, a); s.D.Boost(l, 500); Put(s, 1, San); Hit(s, a, San); c(s.D.P(1).Hand.Count == 0, "Sangan negated"); Turn(s); c(s.Mon(0, a) != null, "not in theirs"); Turn(s); c(s.Mon(0, b) != null, "LV6");
            Put(s, 1, Bug); s.Mon(1, Bug)!.Defense = false; Hit(s, b, Bug); Turn(s, 2); var e = s.Mon(0, d); c(e != null, "LV8"); Put(s, 1, Kuri); Hit(s, d, Kuri); c(s.D.P(1).Banished.Any(x => x.Name == Kuri), "banishes");
            var t = T3(new[] { a, b, d }, new[] { Kuri, Neo, San }); Put(t, 0, a); Put(t, 1, Kuri); Hit(t, a, Kuri); Turn(t, 2); c(t.Mon(0, b) != null, "LV6"); Put(t, 1, Neo); t.D.Boost(t.Mon(0, b)!, 500); Hit(t, b, Neo); Turn(t, 2); c(t.Mon(0, b) != null, "a Normal Monster has no effect to negate");
            var u = T3(new[] { b, d }, new[] { San }); Put(u, 0, b); Put(u, 1, San); Hit(u, b, San); c(u.D.P(1).Hand.Count > 0, "LV6 Summoned another way negates nothing"); Turn(u, 2); c(u.Mon(0, b) != null, "no Level up");
        });
        T("P8 negate the effects of monsters destroyed by battle (GY effects too)", c =>
        {
            const string San = "Sangan";
            foreach (var (n, friend) in new[] { ("Ancient Gear Beast", ""), ("Terrorking Archfiend", ""), ("Dark Balter the Terrible", ""), ("Dark Ruler Ha Des", ""), ("Guardian Baou", ""), ("Element Soldier", Wall), ("Element Doom", Wall), ("Element Saurus", Wall) })
            {
                var s = T3(friend == "" ? new[] { n } : new[] { n, friend }, new[] { San, Kuri }); var m = Put(s, 0, n); s.D.Boost(m, 1500); if (friend != "") Put(s, 0, friend); Put(s, 1, San); Hit(s, n, San); c(InGy(s, 1, San) && s.D.P(1).Hand.Count == 0, n);
                if (friend != "") { var t = T3(new[] { n }, new[] { San, Kuri }); m = Put(t, 0, n); t.D.Boost(m, 1500); Put(t, 1, San); if (n != "Element Soldier" && t.D.Attr(m) != "EARTH") { Hit(t, n, San, Kuri); c(t.D.P(1).Hand.Count == 1, n + ": not without EARTH"); } }
            }
            var o = T3(new[] { Neo }, new[] { San, Kuri }); o.D.Boost(Put(o, 0, Neo), 500); Put(o, 1, San); Hit(o, Neo, San, Kuri); c(o.D.P(1).Hand.Count == 1, "Sangan works otherwise");
            foreach (var (n, friend) in new[] { ("Harpie Lady 2", ""), ("Blade Knight", ""), ("Twin-Headed Wolf", Skull) })
            { var s = T3(friend == "" ? new[] { n } : new[] { n, friend }, new[] { Bug }); var m = Put(s, 0, n); if (friend != "") Put(s, 0, friend); Put(s, 1, Bug, set: true); Hit(s, n, Bug); c(m.Loc == Loc.Monster && InGy(s, 1, Bug), n + ": Flip effect"); }
            var h = T3(new[] { "Dark Ruler Ha Des", "Ancient Gear Beast" }, new[] { Zanji, Kamon }); var hd = Put(h, 0, "Dark Ruler Ha Des"); var hz = Put(h, 1, Zanji); Put(h, 1, Kamon); Hit(h, "Dark Ruler Ha Des", Zanji, Kamon); c(hz.Loc == Loc.Monster && h.Mon(1, Kamon) == null && !h.D.Negated(hz), "a monster that wasn't destroyed keeps its effects");
        });
        T("P8 Six Samurai: destroyed together", c =>
        {
            var s = T3(new[] { Zanji, Kamon, Hole, Irou }, none); var z = Put(s, 0, Zanji); var k = Put(s, 0, Kamon); Hand(s, 0, Hole); Use(s, Hole); c(z.Loc == Loc.Grave && k.Loc == Loc.Grave, "Dark Hole: neither can take the other's place");
            var g = T3(new[] { Shogun, Kamon }, new[] { Hole }); var sh = Put(g, 0, Shogun); Put(g, 0, Kamon); Turn(g); Hand(g, 1, Hole); Use(g, Hole); c(sh.Loc == Loc.Grave, "Shien neither");
        });
        T("P8 Guardian of Order: only one", c =>
        {
            const string g = "Guardian of Order", Reb = "Monster Reborn";
            var s = T3(new[] { g, g, Reb }, none); Put(s, 0, g); Gy(s, 0, g); Hand(s, 0, Reb); c(!Offer(s, Reb), "not from the GY either");
        });
    }
}
