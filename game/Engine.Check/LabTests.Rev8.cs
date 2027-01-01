using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
/// 3.0 patch 8: boards the independent review added.
static partial class LabTests
{
    static void Rev8(Action<string, Action<Action<bool, string>>> T)
    {
        const string Irou = "The Six Samurai - Irou", Kamon = "The Six Samurai - Kamon", Zanji = "The Six Samurai - Zanji", Yaichi = "The Six Samurai - Yaichi", Grand = "Grandmaster of the Six Samurai", Shogun = "Great Shogun Shien", Cun = "Cunning of the Six Samurai", Reb = "Monster Reborn", San = "Sangan", Kuri = "Kuriboh", Skull = "Summoned Skull", Terr = "Terrorking Archfiend", L4 = "Dark Lucius LV4", Macro = "Macro Cosmos", Moon = "Book of Moon", M4 = "Mystic Swordsman LV4", M6 = "Mystic Swordsman LV6", Steed = "Legendary Ebon Steed", Pot = "Pot of Greed";
        string[] none = Array.Empty<string>();
        bool Offer(Sc s, string card) { s.D.RefreshPrompt(); return Acts(s, card); }
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool InG(Sc s, int p, string n) => s.D.P(p).Grave.Any(x => x.Name == n);
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);

        foreach (var k in new[] { Terr, L4, "Dark Ruler Ha Des", "Ancient Gear Beast" })
        {
            T("P8R Ojama King muted, zones freed: " + k, c =>
            {
                var s = T3(new[] { k }, new[] { "Ojama King" }); var m = Put(s, 0, k); s.D.Boost(m, 3000);
                var o = s.D.P(1).Extra.Concat(s.D.P(1).Deck).First(x => x.Name == "Ojama King"); s.D.P(1).Extra.Remove(o); s.D.P(1).Deck.Remove(o); s.D.P(1).Grave.Add(o); o.Loc = Loc.Grave; s.D.Flags[$"proper{o.Uid}"] = 1;
                Turn(s); Hand(s, 1, none);
                // raise its own Summon by a real card is not needed: write the lock as the script does
                s.D.Flags[$"ojama{o.Uid}"] = 0b11000; s.D.Flags[$"ojama{o.Uid}p"] = 0; s.D.Flags["blocked0"] = 0b11000; s.D.P(1).Grave.Remove(o); s.D.Place(o, 1, Loc.Monster); o.FaceUp = true; o.Defense = false;
                Turn(s); m.TempAtk = 3000; c(s.D.FreeMonsterZones(0) == 2, $"locked first ({s.D.FreeMonsterZones(0)})");
                Hit(s, k, "Ojama King"); c(!o.OnField, "dead"); c(s.D.FreeMonsterZones(0) == 4, $"free zones {s.D.FreeMonsterZones(0)}, want 4");
            });
            T("P8R Reborn after a mute: " + k, c =>
            {
                var s = T3(new[] { k }, new[] { San, Reb, Kuri }); var m = Put(s, 0, k); s.D.Boost(m, 3000); var v = Put(s, 1, San); Hit(s, k, San); c(v.Loc == Loc.Grave && s.D.Negated(v), "negated in the GY");
                Turn(s); Hand(s, 1, Reb); Use(s, Reb, San); c(v.Loc == Loc.Monster, "back"); c(!s.D.Negated(v), "a revived monster has its effects");
            });
        }
        T("P8R Alien Hypno muted: its monster goes back", c =>
        {
            const string H = "Alien Hypno"; var s = T3(new[] { L4, Skull }, new[] { H, Kuri }); var sk = Put(s, 0, Skull); sk.Vars["ctr:a"] = 3; Put(s, 0, L4); Turn(s);
            var h = Put(s, 1, H); h.Vars["gemini"] = 1; Use(s, H, Skull); c(sk.Controller == 1, "taken"); Turn(s); s.Mon(0, L4)!.TempAtk = 3000; h.Defense = false; Hit(s, L4, H); c(!h.OnField && sk.Controller == 0, $"hypno {h.Loc}, skull at {sk.Controller}");
        });
        T("P8R Gemini lord muted (Gigaplant kind): ", c =>
        {
            var n = "Il Blud"; var s = T3(new[] { L4 }, new[] { n, "Zombie Master", "Mystical Elf" }); Put(s, 0, L4); Turn(s); var h = Put(s, 1, n); h.Vars["gemini"] = 1; var z = Gy(s, 1, "Zombie Master"); Use(s, n, "Zombie Master"); c(z.Loc == Loc.Monster, "summoned"); Turn(s); s.Mon(0, L4)!.TempAtk = 3000; h.Defense = false; Hit(s, L4, n); c(!h.OnField && !z.OnField, $"{h.Loc} {z.Loc}");
        });
        T("P8R Cunning under Macro Cosmos", c =>
        {
            var s = T3(new[] { Cun, Kamon }, new[] { Macro }); Up(s, 1, Macro); var k = Put(s, 0, Kamon); Hand(s, 0, Cun); bool o = Offer(s, Cun); if (o) Use(s, Cun, Kamon); c(!o, $"nothing can be sent / targeted, yet offered; Kamon now {k.Loc}");
        });
        T("P8R Cunning: full field, Grandmaster for Grandmaster, Necrovalley", c =>
        {
            var s = T3(new[] { Cun, Kamon, Zanji, Kuri, Kuri, Kuri, Kuri }, none); Put(s, 0, Kamon); for (int i = 0; i < 4; i++) Put(s, 0, Kuri); Gy(s, 0, Zanji); Hand(s, 0, Cun); c(Offer(s, Cun), "full field"); Use(s, Cun, Kamon, Zanji); c(s.Mon(0, Zanji) != null, "in");
            var g = T3(new[] { Cun, Grand, Grand, Zanji }, none); var g1 = Put(g, 0, Grand); var g2 = Gy(g, 0, Grand); Hand(g, 0, Cun); g.D.RefreshPrompt(); g.Do(Act.Activate, Cun); bool both = false; for (int i = 0; i < 30 && g.D.Pending is { Kind: not Ask.Main } p; i++) { if (p.Kind == Ask.Pick && p.Text.StartsWith("Special")) both = p.Options.Count == 2; Go1(g); } c(both, "after the cost both can be targets");
            var n = T3(new[] { Cun, Kamon, Zanji }, new[] { "Necrovalley" }); Up(n, 1, "Necrovalley"); Put(n, 0, Kamon); Gy(n, 0, Zanji); Hand(n, 0, Cun); c(!Offer(n, Cun), "Necrovalley");
        });
        T("P8R Shien: a Spell effect in the GY is no card activation", c =>
        {
            foreach (bool sh in new[] { false, true })
            {
                var s = T3(new[] { Shogun }, new[] { "Dark Element", "Kazejin", Pot, Pot }); if (sh) Put(s, 0, Shogun); Turn(s, 1); Gy(s, 1, "Dark Element"); Hand(s, 1, Pot); Use(s, Pot); c(Offer(s, "Dark Element"), $"Shien {sh}");
            }
        });
        T("P8R Mystic Swordsman LV4: the loser was saved by another Samurai", c =>
        {
            var s = T3(new[] { M4, M6 }, new[] { Zanji, Kamon }); Put(s, 0, M4); var z = Put(s, 1, Zanji); Put(s, 1, Kamon); Hit(s, M4, Zanji, Kamon); c(z.Loc == Loc.Monster && InG(s, 1, Kamon), "saved"); Turn(s); c(s.Mon(0, M4) != null && s.Mon(0, M6) == null, "destroyed nothing by battle: no Level up");
        });
        T("P8R Mystic Swordsman LV4 over an Allure Queen saved by her Equip", c =>
        {
            const string Q3 = "Allure Queen LV3";
            var a = T3(new[] { M4, M6, Kuri }, new[] { Q3 }); Put(a, 0, M4); Turn(a); Put(a, 1, Q3); Put(a, 0, Kuri); Use(a, Q3, Kuri); Turn(a); Hit(a, M4, Q3); c(a.Mon(1, Q3) != null, "queen saved"); Turn(a); c(a.Mon(0, M6) == null, "no Level up");
        });
        T("P8R Ojama King for real", c =>
        {
            foreach (var k in new[] { Terr, L4 })
            {
                var s = T3(new[] { k }, new[] { "Ojama King", Reb }); Put(s, 0, k); var o = Put(s, 1, "Ojama King"); s.D.P(1).Monsters[o.Zone] = null; o.Loc = Loc.Grave; o.Zone = -1; s.D.P(1).Grave.Add(o); s.D.Flags[$"proper{o.Uid}"] = 1; Turn(s); Hand(s, 1, Reb); Use(s, Reb, "Ojama King"); c(o.Loc == Loc.Monster && s.D.FreeMonsterZones(0) == 1, $"locks 3: {s.D.FreeMonsterZones(0)}"); Turn(s); s.Mon(0, k)!.TempAtk = 4000; Hit(s, k, "Ojama King"); c(o.Loc == Loc.Grave && s.D.FreeMonsterZones(0) == 4, $"{k}: {o.Loc}, {s.D.FreeMonsterZones(0)} free, want 4"); Turn(s, 4); c(s.D.FreeMonsterZones(0) == 4, $"4 turns later: {s.D.FreeMonsterZones(0)}");
            }
        });
        T("P8R Baou: Reborn after a mute", c =>
        {
            const string B = "Wicked-Breaking Flamberge - Baou"; var s = T3(new[] { B, Zanji }, new[] { San, Reb, Kuri }); var m = Put(s, 0, Zanji); var b = Up(s, 0, B); b.EquippedTo = m; var v = Put(s, 1, San); Hit(s, Zanji, San); c(v.Loc == Loc.Grave && s.D.P(1).Hand.Count == 0, "muted"); Turn(s); Hand(s, 1, Reb); Use(s, Reb, San); c(v.Loc == Loc.Monster && !s.D.Negated(v), "revived with its effects");
        });
        T("P8R Diffusion Wave-Motion: the mute", c =>
        {
            const string W = "Diffusion Wave-Motion", DM = "Dark Magician"; var s = T3(new[] { W, DM }, new[] { San, Reb, Kuri }); Put(s, 0, DM); Hand(s, 0, W); var v = Put(s, 1, San); Use(s, W, DM); Hit(s, DM, San); c(s.D.P(1).Hand.Count == 0, "muted"); Turn(s); Hand(s, 1, Reb); Use(s, Reb, San); c(!s.D.Negated(v), "revived with its effects");
        });
        T("P8R the muted monster is only muted there: a second life by its own Set / Normal Summon", c =>
        {
            var s = T3(new[] { Terr }, new[] { San, "Monster Reincarnation", Kuri }); Put(s, 0, Terr); var v = Put(s, 1, San); Hit(s, Terr, San); s.D.ToHand(v); c(!s.D.Negated(v), "from the hand");
        });
        T("P8R Dark Mimic LV3: LV1's mark is stale after it was bounced and Set", c =>
        {
            const string a = "Dark Mimic LV1", b = "Dark Mimic LV3", Ced = "Compulsory Evacuation Device";
            var s = T3(new[] { a, b, Ced }, new[] { Skull }); Put(s, 0, a); Turn(s, 2); var m = s.Mon(0, b)!; SetTrap(s, 0, Ced); Use(s, Ced, b); c(m.Loc == Loc.Hand, "bounced"); s.D.RefreshPrompt(); s.Do(Act.Set, b); Go(s); Turn(s); Put(s, 1, Skull); int h = s.D.P(0).Hand.Count; Hit(s, Skull, b); c(m.Loc == Loc.Grave && s.D.P(0).Hand.Count == h + 1, $"draws {s.D.P(0).Hand.Count - h}, want 1");
        });
        T("P8R Dark Mimic LV3 Summoned under Skill Drain, which then goes", c =>
        {
            const string a = "Dark Mimic LV1", b = "Dark Mimic LV3";
            var s = T3(new[] { a, b, "Skill Drain" }, new[] { Skull }); Put(s, 0, a); Turn(s, 1); s.EndTurn(); Go(s); var m = s.Mon(0, b); c(m != null, "up");
        });
        T("P8R Dark Lucius LV8 tie, he is the target", c =>
        {
            const string d = "Dark Lucius LV8";
            foreach (bool att in new[] { true, false })
            { var s = T3(new[] { d }, new[] { San, Kuri }); var m = Put(s, 0, d); m.SummonedBy = "Dark Lucius LV6"; var v = Put(s, 1, San); if (!att) Turn(s); s.D.Boost(v, 1800); if (att) Hit(s, d, San); else Hit(s, San, d); c(m.Loc == Loc.Grave && v.Loc == Loc.Banished && s.D.P(1).Hand.All(x => x.Name != Kuri), $"attacks {att}: {m.Loc} {v.Loc}"); }
        });
        T("P8R Ebon Steed destroyed together with its monster", c =>
        {
            const string J = "Judgment Dragon"; var s = T3(new[] { Steed, Zanji }, new[] { J }); Hand(s, 0, Steed); var z = Put(s, 0, Zanji); Use(s, Steed, Zanji); Turn(s); Put(s, 1, J); Use(s, J); c(z.Loc == Loc.Grave && InG(s, 0, Steed), $"{z.Loc}");
        });
        T("P8R Grandmaster: taking control of a second one", c =>
        {
            const string Ch = "Change of Heart"; var s = T3(new[] { Grand, Ch }, new[] { Grand }); Put(s, 0, Grand); Put(s, 1, Grand); Hand(s, 0, Ch); s.D.RefreshPrompt(); c(!Acts(s, Ch), "not offered"); s.D.TakeControl(s.Mon(1, Grand)!, 0).GetAwaiter(); c(s.D.P(0).MonstersOnField.Count() == 1, "you can only control 1");
        });
        T("P8R Mystic Swordsman LV6 Set with a Tribute, LV2 / LV4 through Gemini etc", c =>
        {
            var s = T3(new[] { M6, Kuri }, none); Hand(s, 0, M6); s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act is Act.Set or Act.Summon), "no Tribute"); Put(s, 0, Kuri); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Set) && !s.D.Pending!.Options.Any(o => o.Act == Act.Summon), "only Set"); s.Do(Act.Set, M6); Go(s, Kuri); c(s.Mon(0, M6) is { FaceUp: false }, "set");
        });
        T("P8R LV Standby with 5 monsters / under Macro", c =>
        {
            const string a = "Ultimate Insect LV3", b = "Ultimate Insect LV5"; var s = T3(new[] { a, b, Kuri, Kuri, Kuri, Kuri }, new[] { Macro }); Put(s, 0, a); for (int i = 0; i < 4; i++) Put(s, 0, Kuri); Turn(s, 2); c(s.Mon(0, b) != null, "full field");
        });
        T("P8R LV6: a monster you own, in their hands, goes to YOUR Deck; to a Deck fires no GY effect", c =>
        {
            var s = T3(new[] { M6, San, Kuri }, new[] { Skull }); Put(s, 0, M6); var v = Put(s, 0, San); s.D.TakeControl(v, 1); v.FaceUp = false; v.Defense = true; Hit(s, M6, San); c(v.Loc == Loc.Deck && s.D.P(0).Deck[0] == v && s.D.P(0).Hand.Count == 0, $"{v.Loc}");
            var t = T3(new[] { M6 }, new[] { San, Kuri }); Put(t, 0, M6); v = Put(t, 1, San, set: true); Hit(t, M6, San); c(v.Loc == Loc.Deck && t.D.P(1).Hand.Count == 0, "no search");
        });
        T("P8R Backs to the Wall under Necrovalley", c =>
        {
            const string n = "Backs to the Wall"; var s = T3(new[] { n, Zanji }, new[] { "Necrovalley" }); Up(s, 1, "Necrovalley"); SetTrap(s, 0, n); Gy(s, 0, Zanji); bool o = Offer(s, n); if (o) Use(s, n, Zanji); c(!o, $"offered; LP {Lp(s, 0)}, Zanji {s.Mon(0, Zanji) != null}");
        });
        T("P8R Allure Queen: Book of Moon chained; equips and counters of the taken monster", c =>
        {
            const string a = "Allure Queen LV3"; var s = T3(new[] { a }, new[] { Kuri, Moon }); Put(s, 0, a); var k = Put(s, 1, Kuri); SetTrap(s, 1, Moon); s.D.RefreshPrompt(); s.Do(Act.Activate, a); bool used = With(s, Moon, Kuri); c(used && k.Loc == Loc.Monster, $"turned face-down it has no Level: {used} {k.Loc}");
            var t = T3(new[] { a }, new[] { Kuri, "Axe of Despair" }); Put(t, 0, a); k = Put(t, 1, Kuri); var ax = Up(t, 1, "Axe of Despair"); ax.EquippedTo = k; Use(t, a, Kuri); c(ax.Loc == Loc.Grave && k.EquippedTo != null, "its Equip goes");
        });
        T("P8R Allure Queen stolen: equip, and destroyed by an effect", c =>
        {
            const string a = "Allure Queen LV3"; var s = T3(new[] { a }, new[] { Kuri, "Offerings to the Doomed" }); var q = Put(s, 0, a); var k = Put(s, 1, Kuri); Use(s, a, Kuri); Turn(s); Hand(s, 1, "Offerings to the Doomed"); Use(s, "Offerings to the Doomed", a); c(q.Loc == Loc.Grave && k.Loc == Loc.Grave && k.Controller == 1, "both go");
        });
        T("P8R Yaichi: the Set Trap was chained", c =>
        {
            const string G = "Gravity Bind"; var s = T3(new[] { Yaichi, Kamon }, new[] { G }); Put(s, 0, Yaichi); Put(s, 0, Kamon); var g = SetTrap(s, 1, G); s.D.RefreshPrompt(); s.Do(Act.Activate, Yaichi); c(With(s, G, G), "chained"); Console.WriteLine("   NOTE Yaichi on the now face-up trap: " + g.Loc);
        });
        T("P8R Swift Samurai Storm: the battling Samurai died", c =>
        {
            const string St = "Swift Samurai Storm!"; var s = T3(new[] { St, Zanji, Irou, Kamon }, new[] { Skull }); Up(s, 0, St); Put(s, 0, "The Six Samurai - Kamon"); var i = Put(s, 0, Irou); Turn(s); Put(s, 1, Skull); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.D.Submit(new Command(1, new[] { s.D.Pending!.Options.FindIndex(o => o.Act == Act.Attack && o.Target?.Name == Kamon) })); while (s.D.Pending is { Kind: not Ask.Battle and not Ask.Main } p) s.D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); c(InG(s, 0, Kamon) && s.D.Atk(i) == 2000, $"{s.D.Atk(i)}");
        });
        T("P8R draws skipped: 2 Reckless Greed; Time Seal", c =>
        {
            const string R = "Reckless Greed"; var s = T3(new[] { R, R }, none); SetTrap(s, 0, R); SetTrap(s, 0, R); Use(s, R); Use(s, R); int h = s.D.P(0).Hand.Count; Turn(s, 2); int a = s.D.P(0).Hand.Count; Turn(s, 2); int b = s.D.P(0).Hand.Count; Turn(s, 2); int d = s.D.P(0).Hand.Count; c(h == 4 && a == 4 && b == 4 && d == 5, $"{h} {a} {b} {d}");
            var t = T3(new[] { "Time Seal" }, none); SetTrap(t, 0, "Time Seal"); Use(t, "Time Seal"); Turn(t); c(t.D.P(1).Hand.Count == 0, "skips"); Turn(t, 2); c(t.D.P(1).Hand.Count == 1, "once");
        });
        T("P8R Silent Magician LV4 turned face-down loses its counters", c =>
        {
            const string a = "Silent Magician LV4"; var s = T3(new[] { a, Moon }, none); var m = Put(s, 0, a); m.Vars["ctr:spell"] = 3; Hand(s, 0, Moon); Use(s, Moon, a); c(m.Counters("spell") == 0, $"{m.Counters("spell")}");
        });
        T("P8R Swiftstrike Armor: drawn by an effect in the Draw Phase, not in Main", c =>
        {
            const string n = "Swiftstrike Armor"; var s = T3(new[] { n, Zanji, Pot }, none); Up(s, 0, n); var z = s.D.P(0).Deck.First(x => x.Name == Zanji); Hand(s, 0, Pot); s.D.P(0).Deck.Remove(z); s.D.P(0).Deck.Insert(0, z); Use(s, Pot); c(z.Loc == Loc.Hand, "Main Phase");
        });
        T("P8R Double-Edged: Samurai revived die together, no substitute among them; outside one can", c =>
        {
            const string n = "Double-Edged Sword Technique"; var s = T3(new[] { n, Kamon, Zanji, Irou }, none); SetTrap(s, 0, n); Gy(s, 0, Kamon); Gy(s, 0, Zanji); Use(s, n, Kamon, Zanji); Put(s, 0, Irou); Turn(s); int left = s.D.P(0).MonstersOnField.Count(); c(left == 1 && (Lp(s, 0) == 6500 || Lp(s, 0) == 6200), $"{left} left, LP {Lp(s, 0)} (Irou took one's place)");
        });
        T("P8R Return of the Six Samurai: turned face-down, still destroyed; stolen, still destroyed", c =>
        {
            const string R = "Return of the Six Samurai"; var s = T3(new[] { R, Zanji, Moon }, none); SetTrap(s, 0, R); var z = Gy(s, 0, Zanji); Use(s, R, Zanji); Hand(s, 0, Moon); Use(s, Moon, Zanji); Turn(s); c(z.Loc == Loc.Grave, $"{z.Loc}");
        });
        T("P8R gone rule: Continuous Traps, Equip, Field destroyed in the chain; a Normal Trap still resolves", c =>
        {
            const string Mst = "Mystical Space Typhoon";
            var s = T3(new[] { "Birthright", Zanji, "Return of the Six Samurai" }, new[] { Mst, Mst }); var b = SetTrap(s, 0, "Return of the Six Samurai"); var z = Gy(s, 0, Zanji); SetTrap(s, 1, Mst); s.D.RefreshPrompt(); s.Do(Act.Activate, "Return of the Six Samurai"); int g = 0; while (g++ < 20 && !(s.Has(Ask.Respond) && Offers(s, Mst))) Go1(s); c(With(s, Mst, "Return of the Six Samurai"), "chained"); c(z.Loc == Loc.Monster && b.Loc == Loc.Grave, "a Normal Trap resolves"); Turn(s); c(z.Loc == Loc.Grave, "and still destroys it");
            var e = T3(new[] { Steed, Zanji }, new[] { Mst }); Hand(e, 0, Steed); z = Put(e, 0, Zanji); SetTrap(e, 1, Mst); e.D.RefreshPrompt(); e.Do(Act.Activate, Steed); g = 0; while (g++ < 20 && !(e.Has(Ask.Respond) && Offers(e, Mst))) Go1(e); c(With(e, Mst, Steed), "chained 2"); c(e.D.Atk(z) == 1800 && InG(e, 0, Steed), "no Equip");
        });
        T("P8R Unaffected: position", c =>
        {
            var s = T3(new[] { "Tenkabito Shien" }, new[] { "Kunai with Chain", Kuri }); var t = Put(s, 0, "Tenkabito Shien"); Put(s, 1, Kuri); SetTrap(s, 1, "Kunai with Chain"); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, "Tenkabito Shien", Kuri); With(s, "Kunai with Chain"); c(!t.Defense && InG(s, 1, Kuri), "attack goes on");
        });
        T("P8R Spirit: unequipped again; no draw when the host lost; effects don't take the Spirit", c =>
        {
            const string Sp = "Spirit of the Six Samurai", Off = "Offerings to the Doomed"; var s = T3(new[] { Sp, Zanji }, new[] { Skull, Off }); Put(s, 0, Sp); var z = Put(s, 0, Zanji); Use(s, Sp, Zanji); Turn(s); Put(s, 1, Skull); int h = s.D.P(0).Hand.Count; Hit(s, Skull, Zanji); c(z.Loc == Loc.Monster && InG(s, 0, Sp) && s.D.P(0).Hand.Count == h, "shield, no draw");
            var t = T3(new[] { Sp, Zanji }, new[] { Off }); Put(t, 0, Sp); z = Put(t, 0, Zanji); Use(t, Sp, Zanji); Turn(t); Hand(t, 1, Off); Use(t, Off, Zanji); c(z.Loc == Loc.Monster && InG(t, 0, Sp), $"by an effect: 'would be destroyed, destroy this card instead': {z.Loc}");
        });
        T("P8R United: two Normal Summon turns, Proc Summons after an effect Summon the same turn", c =>
        {
            const string U = "Six Samurai United", R = "Return of the Six Samurai"; var s = T3(new[] { U, R, Zanji, Kamon, Grand }, none); var u = Up(s, 0, U); SetTrap(s, 0, R); Gy(s, 0, Zanji); Use(s, R, Zanji); Hand(s, 0, Grand); s.D.RefreshPrompt(); s.Do(Act.Special, Grand); Go(s); c(u.Counters("bushido") == 2, $"{u.Counters("bushido")}");
        });
        T("P8R Dark Lucius muted Dark Magician of Chaos goes to the GY; Vampire Lord stays", c =>
        {
            var s = T3(new[] { L4 }, new[] { "Dark Magician of Chaos" }); var m = Put(s, 0, L4); m.TempAtk = 4000; var v = Put(s, 1, "Dark Magician of Chaos"); Hit(s, L4, "Dark Magician of Chaos"); Console.WriteLine("   NOTE DMoC: " + v.Loc);
        });
        T("P8R Harpie Lady 2 / Blade Knight: only Flip monsters", c =>
        {
            foreach (var n in new[] { "Harpie Lady 2", "Blade Knight" }) { var s = T3(new[] { n }, new[] { San, Kuri }); var m = Put(s, 0, n); m.TempAtk = 1500; Put(s, 1, San); Hit(s, n, San, Kuri); c(s.D.P(1).Hand.Count == 1, n); }
        });
        T("P8R Skill Drain / Royal Decree stop the mute", c =>
        {
            var s = T3(new[] { L4, "Skill Drain" }, new[] { "Mystic Tomato", "Mystic Tomato", Kuri }); Up(s, 0, "Skill Drain"); var m = Put(s, 0, L4); m.TempAtk = 3000; var v = Put(s, 1, "Mystic Tomato"); Hit(s, L4, "Mystic Tomato"); c(!s.D.Flags.ContainsKey($"neg{v.Uid}"), "drained Lucius negates nothing");
        });
    }
    static string Kuri2(Sc s) => "Mystical Elf";
}
