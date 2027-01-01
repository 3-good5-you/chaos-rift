using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 10.
    static void Rev10(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Wall = "Giant Soldier of Stone", Sam = "Samsara", Reborn = "Monster Reborn", Moon = "Book of Moon", Lancer = "Gemini Lancer", Butter = "Blazewing Butterfly", Rap = "Superalloy Beast Raptinus", Off = "Offerings to the Doomed", Dor = "Elemental Mistress Doriado", Zorc = "Dark Master - Zorc", K = "Contract with the Dark Master", R = "Ritual Raven", DM = "Dark Magician", Drain = "Skill Drain", BE = "Blue-Eyes White Dragon";
        string[] none = Array.Empty<string>();
        bool IsA(Duel d, Card m, string a) => d.IsAttr(m, a);
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        Card Big(Sc s, int p, string n)
        {
            var c = s.D.P(p).Extra.Concat(s.D.P(p).Deck).Concat(s.D.P(p).Hand).First(k => k.Name == n);
            s.D.Place(c, p, Loc.Monster); c.FaceUp = true; c.Defense = false; c.SummonTurn = s.D.Turn - 2; s.D.Flags[$"proper{c.Uid}"] = 1; s.D.RefreshPrompt(); return c;
        }
        void Add(Sc s, int p, string n) { var pl = s.D.P(p); var c = pl.Deck.First(k => k.Name == n); pl.Deck.Remove(c); c.Loc = Loc.Hand; pl.Hand.Add(c); }

        T("R10 01 Samsara with base Ritual Spell", c =>
        {
            foreach (var (sp, m) in new[] { ("Black Luster Ritual", "Black Luster Soldier"), ("Black Magic Ritual", "Magician of Black Chaos") })
            {
                var s = T3(new[] { Sam, sp, m, Skull, DM }, none); Up(s, 0, Sam); Hand(s, 0, sp, m, Skull, DM); Use(s, sp, m, Skull, DM);
                c(s.Mon(0, m) != null, sp + " reached"); c(!InGy(s, 0, Skull) && !InGy(s, 0, DM) && s.D.P(0).Deck.Any(x => x.Name == Skull), $"{sp}: tributes to the Deck (gy {string.Join(",", s.D.P(0).Grave.Select(g => g.Name))})");
            }
        });
        T("R10 02 Raptinus + Blazewing", c =>
        {
            var s = T3(new[] { Rap, Butter, Lancer, Kuri }, new[] { Off, Skull }); Big(s, 0, Rap); Put(s, 0, Butter); Put(s, 0, Kuri); s.D.RefreshPrompt(); Gy(s, 0, Lancer);
            var b = s.Mon(0, Butter)!; b.Vars["gemini"] = 1; Use(s, Butter, Lancer); var l = s.Mon(0, Lancer); c(l != null && l.IsEffectMonster(), "reached");
            Turn(s); Hand(s, 1, Off); Use(s, Off, Rap); c(s.Mon(0, Rap) == null, "Raptinus gone"); c(l != null && l.IsEffectMonster() && s.D.Pierces(l), "Butterfly's target keeps its effect after Raptinus leaves");
        });
        T("R10 03 Doriado attributes everywhere", c =>
        {
            var s = T3(new[] { Dor, "A Legendary Ocean" }, none); var m = Big(s, 0, Dor); Up(s, 0, "A Legendary Ocean"); c(s.D.Atk(m) == 1400, $"ALO +200 ({s.D.Atk(m)})"); c(s.D.Level(m) == 2, $"ALO level-1 ({s.D.Level(m)})");
            var e = T3(new[] { Dor, "Elemental Burst", "Elemental Absorber" }, new[] { Skull }); m = Big(e, 0, Dor); Put(e, 1, Skull);
            var a = T3(new[] { Dor }, new[] { "Elemental Absorber" }); m = Big(a, 0, Dor); var ab = Up(a, 1, "Elemental Absorber"); ab.Vars["absorb"] = 0; for (int i = 1; i <= 6; i++) { ab.Vars["absorb"] = i; c(a.D.Forbidden(Q.Attack, m) == (i > 2), $"Elemental Absorber {i}"); }
            var d = T3(new[] { Dor, Drain }, none); m = Big(d, 0, Dor); Up(d, 0, Drain); c(!IsA(d.D, m, "WATER") && IsA(d.D, m, "LIGHT"), "Skill Drain: LIGHT only");
            var h = T3(new[] { Dor }, none); m = h.D.P(0).Deck.First(x => x.Name == Dor); c(!IsA(h.D, m, "WATER"), "not in the Deck"); m = Big(h, 0, Dor); m.FaceUp = false; c(!IsA(h.D, m, "WATER"), "not face-down");
            var b = T3(new[] { Dor, "Elemental Burst", "Girochin Kuwagata", "Darkfire Soldier #1", Axe }, new[] { Skull }); Big(b, 0, Dor); Put(b, 0, "Girochin Kuwagata"); Put(b, 0, "Darkfire Soldier #1"); Put(b, 0, Axe); Put(b, 1, Skull); SetTrap(b, 0, "Elemental Burst"); c(Can(b, "Elemental Burst"), "Elemental Burst: Doriado as WATER");
        });
        T("R10 04 made direct", c =>
        {
            const string n = "Toon Defense", e = "Toon Gemini Elf";
            var s = T3(new[] { n, n, e, Wall, Kuri }, new[] { Skull }); Up(s, 0, n); Put(s, 0, e); Put(s, 0, Wall); Turn(s); Put(s, 1, Skull); Hit(s, Skull, e); c(Lp(s, 0) == 5500, $"with another monster ({Lp(s, 0)})"); c(!CanHit(s, Skull), "the attack is spent");
            var t = T3(new[] { n, e, Wall }, new[] { Skull }); Up(t, 0, n); Put(t, 0, e); Turn(t); var sk = Put(t, 1, Skull); t.D.Linger(int.MaxValue, (q, x, p) => q == Q.DirectAttack && x == sk); Hit(t, Skull, e); 
            foreach (var card in new[] { "Astral Barrier" }) { var a = T3(new[] { card, Axe, Wall }, new[] { Skull }); Up(a, 0, card); Put(a, 0, Axe); Put(a, 0, Wall); Turn(a); Put(a, 1, Skull); Hit(a, Skull, Axe); c(Lp(a, 0) == 5500 && a.Mon(0, Axe) != null, $"{card} ({Lp(a, 0)})"); }
            bool saw2 = false; for (ulong seed = 1; seed < 40 && !saw2; seed++) { var r = T3(new[] { "Roulette Spider", Axe, Wall }, new[] { Skull }, seed); var d = new List<int>(); Dice(r, d); SetTrap(r, 0, "Roulette Spider"); Put(r, 0, Axe); Put(r, 0, Wall); Turn(r); Put(r, 1, Skull); ToBattle(r); r.Do(Act.Attack, Skull, Axe); With(r, "Roulette Spider"); if (d.Count > 0 && d[0] == 2) { saw2 = true; c(Lp(r, 0) == 5500, $"Roulette 2 ({Lp(r, 0)})"); } }
            c(saw2, "Roulette 2 reached");
            var dp = T3(new[] { "Doble Passe", Axe, Wall }, new[] { Skull }); SetTrap(dp, 0, "Doble Passe"); Put(dp, 0, Axe); Put(dp, 0, Wall); Turn(dp); Put(dp, 1, Skull); ToBattle(dp); dp.Do(Act.Attack, Skull, Axe); With(dp, "Doble Passe"); c(Lp(dp, 0) == 5500 && Lp(dp, 1) == 6300, $"Doble Passe {Lp(dp, 0)}/{Lp(dp, 1)}");
            // the next attack this turn is normal again
            var z = T3(new[] { n, e, Wall }, new[] { Skull, Skull }); Up(z, 0, n); Put(z, 0, e); Put(z, 0, Wall); Turn(z); Put(z, 1, Skull); Hit(z, Skull, e); Put(z, 1, Skull); z.D.RefreshPrompt(); c(!z.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Target == null), "no direct attack left over");
        });
        T("R10 05 Gemini Summoner", c =>
        {
            const string n = "Gemini Summoner", G = "Gigaplant", UO = "Ultimate Offering";
            var s = T3(new[] { n, Lancer, Lancer, Lancer }, none); Put(s, 0, n); Hand(s, 0, Lancer, Lancer); Turn(s, 2); c(s.Mon(0, Lancer) != null, "summoned"); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.Summon && o.Card!.Loc == Loc.Hand), "own Normal Summon still there next turn");
            var u = T3(new[] { n, Lancer, Lancer, Kuri }, none); Put(u, 0, n); Hand(u, 0, Kuri, Lancer); u.D.RefreshPrompt(); u.Do(Act.Summon, Kuri); Go(u); Turn(u, 2); c(u.Mon(0, Lancer) != null && Lp(u, 0) == 7500, $"after a used Normal Summon ({Lp(u, 0)})");
            var o1 = T3(new[] { n, Lancer, UO, Kuri }, none); Put(o1, 0, n); Up(o1, 0, UO); Hand(o1, 0, Lancer); Turn(o1); o1.EndTurn(); Go(o1); c(Lp(o1, 0) == 7500, "no Ultimate Offering fee");
            var f = T3(new[] { n, Lancer, Kuri, Kuri, Kuri, Kuri }, none); Put(f, 0, n); for (int i = 0; i < 4; i++) Put(f, 0, Kuri); Hand(f, 0, Lancer); Turn(f, 2); c(Lp(f, 0) == 8000 && HandN(f, 0) >= 1, $"full zones: no payment ({Lp(f, 0)})");
            var g = T3(new[] { n, G, Kuri, "Sangan" }, new[] { "Trap Hole" }); Put(g, 0, n); Put(g, 0, "Sangan"); Hand(g, 0, G); SetTrap(g, 1, "Trap Hole"); Turn(g); g.EndTurn(); With(g, "Trap Hole", G, "Sangan"); c(InGy(g, 1, "Trap Hole") && InGy(g, 0, G), "Trap Hole answers it");
            var d = T3(new[] { n, Lancer }, new[] { Drain }); Put(d, 0, n); Hand(d, 0, Lancer); Up(d, 1, Drain); Turn(d, 2); c(d.Mon(0, Lancer) == null && Lp(d, 0) == 8000, "Skill Drain");
        });
        T("R10 06 Hex-Sealed", c =>
        {
            const string D = "The Dark - Hex-Sealed Fusion", L = "The Light - Hex-Sealed Fusion", U = "Blue-Eyes Ultimate Dragon", DD = "Dark Magician Girl the Dragon Knight";
            var s = T3(new[] { D, "Sangan", "Sanwitch", Kuri, Kuri, Kuri }, none); Put(s, 0, D); Put(s, 0, "Sangan"); for (int i = 0; i < 3; i++) Put(s, 0, Kuri); c(Can(s, D), "full zones"); Use(s, D, "Sanwitch"); c(s.Mon(0, "Sanwitch") != null, "full zones: arrives");
            var u = T3(new[] { L, U, BE, BE }, none); Put(u, 0, L); Put(u, 0, BE); c(!Can(u, L), "Ultimate with one BEWD"); Put(u, 0, BE); c(Can(u, L), "Ultimate with two"); if (Can(u, L)) { Use(u, L, U); c(u.Mon(0, U) != null && u.D.P(0).Grave.Count == 3, $"3 tributes ({u.D.P(0).Grave.Count})"); }
            var m = T3(new[] { D, DD, "Dark Magician Girl", "Luster Dragon" }, none); Put(m, 0, D); Put(m, 0, "Luster Dragon"); c(!Can(m, D), "must be Fusion Summoned");
            var r = T3(new[] { D, "Sangan", "Sanwitch" }, none); Put(r, 0, D); Put(r, 0, "Sangan"); NoTribute(r); c(!Can(r, D), "nothing may be Tributed");
            var o = T3(new[] { D, "Sanwitch", "Sangan" }, new[] { "Sangan" }); Put(o, 0, D); Put(o, 1, "Sangan"); c(!Can(o, D), "their monster is no material");
            var nf = T3(new[] { D, "Sangan", "Sanwitch", "Non-Fusion Area" }, none); Put(nf, 0, D); Put(nf, 0, "Sangan"); Up(nf, 0, "Non-Fusion Area"); 
        });
        T("R10 07 Ritual full zones / Raven", c =>
        {
            var s = T3(new[] { K, Zorc, R, R, Kuri, Kuri, Kuri, Kuri }, none); Hand(s, 0, K, Zorc, R); Put(s, 0, R); for (int i = 0; i < 4; i++) Put(s, 0, Kuri); c(Can(s, K), "full zones, one Raven in the hand, one on the field: legal with the field one"); if (Can(s, K)) { Use(s, K, Zorc, R); c(s.Mon(0, Zorc) != null, "and it arrives"); }
            var f = T3(new[] { K, Zorc, R, Kuri, Kuri, Kuri, Kuri }, none); Hand(f, 0, K, Zorc); Put(f, 0, R); for (int i = 0; i < 4; i++) Put(f, 0, Kuri); c(Can(f, K), "Raven on a full field"); Use(f, K, Zorc); c(f.Mon(0, Zorc) != null, "arrives");
            const string A = "Contract with the Abyss";
            var e = T3(new[] { A, Zorc, Skull, "Luster Dragon", Axe, Wall, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(e, 0, A, Zorc, "Luster Dragon", Axe); for (int i = 0; i < 5; i++) Put(e, 0, Kuri); c(Can(e, A), "exact 8 = 1x4+4 with a Kuriboh"); Use(e, A, Zorc, Kuri, "Luster Dragon", Kuri, Kuri, Kuri); c(e.Mon(0, Zorc) != null, "arrives");
            var x = T3(new[] { A, Zorc, "Luster Dragon", Axe, Wall, Wall, Wall, Wall, Wall }, none); Hand(x, 0, A, Zorc, "Luster Dragon", Axe); for (int i = 0; i < 5; i++) Put(x, 0, Wall); c(!Can(x, A), "4+4 in hand, only 3s on the full field: 3s can't make 8 with 4s"); 
            var se = T3(new[] { K, Zorc, "Soul Exchange", Kuri, Kuri, Kuri, Kuri, Kuri }, new[] { BE }); Hand(se, 0, K, Zorc); for (int i = 0; i < 5; i++) Put(se, 0, Kuri); Put(se, 1, BE); se.D.TurnFlags.Add("soulexchange0"); Use(se, K, Zorc, BE); c(se.Mon(0, Zorc) != null, "Soul Exchange with full zones: one of mine too");
        });
        T("R10 08 Chaos Form full zones", c =>
        {
            const string F = "Chaos Form", M = "Magician of Black Chaos";
            var s = T3(new[] { F, M, DM, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(s, 0, F, M); Gy(s, 0, DM); c(Can(s, F) == false, $"DM L7 alone"); for (int i = 0; i < 5; i++) Put(s, 0, Kuri); c(Can(s, F), "7+1 from a full field"); Use(s, F, M); c(s.Mon(0, M) != null && s.D.P(0).Banished.Any(b => b.Name == DM), "arrives, DM banished");
            var z = T3(new[] { F, M, BE, Kuri, Kuri, Kuri, Kuri, Kuri }, none); Hand(z, 0, F, M); Gy(z, 0, BE); for (int i = 0; i < 5; i++) Put(z, 0, Kuri); c(!Can(z, F), "BEWD L8 exactly, full field: no room");
        });
        T("R10 09 Ritual revival and other summons", c =>
        {
            foreach (var (sp, m) in new[] { (K, Zorc), ("Shinato's Ark", "Shinato, King of a Higher Plane"), ("Final Ritual of the Ancients", "Reshef the Dark Being") })
            {
                var s = T3(new[] { sp, m, Skull, DM, Reborn }, new[] { Reborn, Off }); Hand(s, 0, sp, m, Skull, DM); Use(s, sp, m, Skull, DM); c(s.Mon(0, m) != null, "in"); Turn(s); Hand(s, 1, Off, Reborn); Use(s, Off, m); c(InGy(s, 0, m), "in GY"); Use(s, Reborn, m); c(s.Mon(1, m) != null, $"{m}: the opponent revives it");
            }
            var v = T3(new[] { "Valhalla, Hall of the Fallen", "Shinato, King of a Higher Plane", "Ruin, Queen of Oblivion" }, none); Up(v, 0, "Valhalla, Hall of the Fallen"); Hand(v, 0, "Ruin, Queen of Oblivion"); c(!Can(v, "Valhalla, Hall of the Fallen"), "Valhalla can't bring Ruin");
            var f = T3(new[] { "Ritual Foregone", Zorc, Reborn }, none); Hand(f, 0, "Ritual Foregone", Zorc); Use(f, "Ritual Foregone", Zorc); Turn(f, 2); Hand(f, 0, Reborn); c(InGy(f, 0, Zorc) && !Can(f, Reborn), "Foregone is no proper Summon");
        });
        T("R10 10 Union Rider and equips", c =>
        {
            const string n = "Union Rider", b = "Burning Beast", AD = "Axe of Despair";
            var s = T3(new[] { n }, new[] { b, AD, Off }); var rd = Put(s, 0, n); var u = Put(s, 1, b); Turn(s); Hand(s, 1, AD); Use(s, AD, b); Turn(s); var ax = s.D.P(1).Spells.FirstOrDefault(x => x?.Name == AD); c(ax?.EquippedTo == u, "axe on"); Use(s, n, b); c(u.Loc == Loc.Spell, "taken"); c(ax!.Loc == Loc.Grave, $"its Equip Card goes to the GY (is {ax.Loc}, on {ax.EquippedTo?.Name} {ax.EquippedTo?.Loc})");
            Turn(s); Hand(s, 1, Off); Use(s, Off, n); c(u.Loc == Loc.Grave && s.D.P(1).Grave.Contains(u), "Rider gone: the Union to its owner's GY");
            var h = T3(new[] { b, "Freezing Beast", AD }, none); u = Put(h, 0, b); Put(h, 0, "Freezing Beast"); Hand(h, 0, AD); Use(h, AD, b); Use(h, b, "Freezing Beast", "No"); ax = h.D.P(0).Spells.FirstOrDefault(x => x?.Name == AD); c(u.Loc == Loc.Spell && ax == null, "a Union that equips itself drops its own Equip Card");
        });
        T("R10 11 Brain Jacker / Adhesive edge", c =>
        {
            const string n = "Brain Jacker", A = "Adhesive Explosive";
            var s = T3(new[] { n, Kuri, Kuri, Kuri, Kuri }, new[] { Skull }); for (int i = 0; i < 4; i++) Put(s, 0, Kuri); var sk = Put(s, 1, Skull); FlipIt(s, n, Skull); c(sk.Controller == 0, "full field: its own zone frees up");
            var w = T3(new[] { n }, new[] { Kuri }); var j = Put(w, 0, n, set: true); Turn(w); var ku = Put(w, 1, Kuri); Hit(w, Kuri, n, Kuri); c(j.Loc == Loc.Spell && ku.Controller == 0, "survives the attack: takes the attacker");
            var d = T3(new[] { n }, new[] { Skull, Drain }); sk = Put(d, 1, Skull); Up(d, 1, Drain); j = FlipIt(d, n, Skull); c(j.Loc == Loc.Monster && sk.Controller == 1, "Skill Drain");
            var a = T3(new[] { A, Kuri }, new[] { Skull, Skull }); Put(a, 0, Kuri); var ad = Put(a, 0, A, set: true); Turn(a); sk = Put(a, 1, Skull); Hit(a, Skull, Kuri); ad.FaceUp = true; Put(a, 1, Skull); a.D.RefreshPrompt(); a.Do(Act.Attack, Skull, A); Go(a); c(ad.Loc == Loc.Grave, "face-up second battle");
            var v = T3(new[] { A, "Mystical Space Typhoon" }, new[] { Skull }); ad = Put(v, 0, A, set: true); Turn(v); sk = Put(v, 1, Skull); Hit(v, Skull, A); Turn(v); Hand(v, 0, "Mystical Space Typhoon"); Use(v, "Mystical Space Typhoon", A); Turn(v); c(sk.Loc == Loc.Monster, "Explosive removed first: nothing");
        });
        T("R10 12 Raptinus timing", c =>
        {
            var s = T3(new[] { Rap, Lancer, Lancer, Drain }, new[] { Lancer, Moon }); var r = Big(s, 0, Rap); Put(s, 0, Lancer); Hand(s, 0, Lancer); s.D.RefreshPrompt(); s.Do(Act.Summon, Lancer); Go(s); c(s.D.AllMonsters.Where(m => m.Name == Lancer).All(m => m.IsEffectMonster()), "all on");
            Turn(s); Put(s, 1, Lancer); Hand(s, 1, Moon); Use(s, Moon, Rap); c(s.D.AllMonsters.Where(m => m.Name == Lancer).All(m => !m.IsEffectMonster()), "Book of Moon: at once");
            Turn(s); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, Rap); Go(s); c(s.D.AllMonsters.Where(m => m.Name == Lancer).All(m => m.IsEffectMonster()), "back up: on again");
            var d = T3(new[] { Rap, Lancer }, new[] { "Raigeki" }); Big(d, 0, Rap); var l = Put(d, 0, Lancer); d.D.RefreshPrompt(); 
            // Gemini Summoned one stays after a Book of Moon on itself
            var g = T3(new[] { Rap, Lancer, Moon }, none); Big(g, 0, Rap); l = Put(g, 0, Lancer); Hand(g, 0, Moon); Use(g, Moon, Lancer); c(!l.FaceUp && l.Var("raptinus") == 0, "face-down: lost"); Turn(g, 2); g.D.RefreshPrompt(); g.Do(Act.FlipSummon, Lancer); Go(g); c(l.IsEffectMonster(), "face-up again");
        });
        T("R10 13 Reaper on the Nightmare", c =>
        {
            const string n = "Reaper on the Nightmare", MJ = "Magic Jammer";
            foreach (var card in new[] { n, "Spirit Reaper" })
            {
                var s = T3(card == n ? new[] { card, MJ, Kuri } : new[] { card, MJ, Kuri }, new[] { "Rush Recklessly", "Axe of Despair", "Snatch Steal" }); var r = Big(s, 0, card); SetTrap(s, 0, MJ); Hand(s, 0, Kuri); Turn(s); Hand(s, 1, "Rush Recklessly"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Rush Recklessly"); bool used = With(s, MJ, card); 
                var q = T3(new[] { card }, new[] { "Axe of Despair", "Snatch Steal" }); r = Big(q, 0, card); Turn(q); Hand(q, 1, "Snatch Steal"); Use(q, "Snatch Steal", card); c(r.Loc == Loc.Grave, $"{card}: Snatch Steal ({r.Loc}, {r.Controller})");
            }
        });
        T("R10 14 Fusion substitutes", c =>
        {
            const string P = "Polymerization", G = "Goddess with the Third Eye", T2 = "Cyber Twin Dragon", CD = "Cyber Dragon";
            var s = T3(new[] { P, G, "Sangan", "Sanwitch", BE, BE, "Blue-Eyes Ultimate Dragon" }, none); Hand(s, 0, P, G, BE, BE); Use(s, P, "Blue-Eyes Ultimate Dragon"); c(s.Mon(0, "Blue-Eyes Ultimate Dragon") != null, "a substitute still works elsewhere");
            var t = T3(new[] { "Power Bond", CD, G, T2 }, none); Hand(t, 0, "Power Bond", CD, G); c(!Can(t, "Power Bond"), "Power Bond, Twin with a substitute");
        });
        T("R10 15 Cu Chulainn, Kurogane, Foregone, Dark Blade", c =>
        {
            const string Cu = "Cú Chulainn the Awakened", Ku = "Spiritual Earth Art - Kurogane", DB = "Dark Blade the Dragon Knight";
            var s = T3(new[] { Cu, Axe, Axe }, none); var m = Big(s, 0, Cu); Gy(s, 0, Axe); Use(s, Cu, Axe); Turn(s, 2); Gy(s, 0, Axe); Use(s, Cu, Axe); c(s.D.Atk(m) == 2200, $"next turn again ({s.D.Atk(m)})");
            var k = T3(new[] { Ku, Wall, Axe, Kuri, Kuri, Kuri, Kuri }, none); SetTrap(k, 0, Ku); Put(k, 0, Wall); for (int i = 0; i < 4; i++) Put(k, 0, Kuri); Gy(k, 0, Axe); c(Can(k, Ku), "Kurogane with full zones"); Use(k, Ku, Wall, Axe); c(k.Mon(0, Axe) != null, "arrives");
            var d = T3(new[] { DB }, new[] { Axe, "Kycoo the Ghost Destroyer" }); Big(d, 0, DB); Put(d, 1, "Kycoo the Ghost Destroyer"); Gy(d, 1, Axe); Hit(d, DB, "Kycoo the Ghost Destroyer", Axe); c(d.D.P(1).Banished.Count == 0, "Kycoo stops it");
        });
        T("R10 16 Samsara details", c =>
        {
            var s = T3(new[] { K, Zorc, "Sanwitch", "Advanced Ritual Art", "Luster Dragon", Axe, Kuri, Kuri, Kuri }, new[] { Sam }); Up(s, 1, Sam); var f = Big(s, 0, "Sanwitch"); Hand(s, 0, K, Zorc, "Luster Dragon"); Use(s, K, Zorc, "Sanwitch", "Luster Dragon"); c(s.Mon(0, Zorc) != null && f.Loc == Loc.Extra, $"a Fusion Tribute -> Extra Deck, their Samsara ({f.Loc})");
            var a = T3(new[] { Sam, "Advanced Ritual Art", Zorc, "Luster Dragon", Axe }, none); Up(a, 0, Sam); Hand(a, 0, "Advanced Ritual Art", Zorc); Use(a, "Advanced Ritual Art", Zorc); c(a.D.P(0).Grave.Count(x => x.Data.IsMonster) >= 1, "Advanced Ritual Art's are sent, not Tributed");
        });
        T("R10 17 Fiend Skull", c =>
        {
            const string n = "Fiend Skull Dragon", Bug = "Man-Eater Bug";
            var s = T3(new[] { n, "Penguin Soldier", Axe }, new[] { Bug, Drain }); var f = Big(s, 0, n); Put(s, 0, Axe); Up(s, 1, Drain); Put(s, 1, Bug, set: true); Hit(s, Axe, Bug, n); 
            var t = T3(new[] { n, Axe }, new[] { Bug, Moon }); f = Big(t, 0, n); f.FaceUp = false; f.Defense = true; Put(t, 0, Axe); Put(t, 1, Bug, set: true); Hit(t, Axe, Bug, n); c(f.Loc == Loc.Grave, "face-down Skull negates nothing");
        });
        T("R10 18 Absolute End, two Toon Defense", c =>
        {
            var s = T3(new[] { "Absolute End", Axe, Wall }, new[] { Skull, Kuri }); SetTrap(s, 0, "Absolute End"); Put(s, 0, Axe); Put(s, 0, Wall); Turn(s); Put(s, 1, Skull); Put(s, 1, Kuri); s.D.RefreshPrompt(); s.Do(Act.ToBattle); bool u = With(s, "Absolute End"); c(u, "Absolute End used");
            if (u) { s.D.RefreshPrompt(); s.Do(Act.Attack, Skull, Axe); Go(s); c(Lp(s, 0) == 5500 && s.Mon(0, Axe) != null, $"direct {Lp(s, 0)}"); s.D.RefreshPrompt(); s.Do(Act.Attack, Kuri, Axe); Go(s); c(Lp(s, 0) == 5200, $"second attacker {Lp(s, 0)}"); }
            var t = T3(new[] { "Toon Defense", "Toon Defense", "Toon Gemini Elf", Wall }, new[] { Skull }); Up(t, 0, "Toon Defense"); Up(t, 0, "Toon Defense"); Put(t, 0, "Toon Gemini Elf"); Put(t, 0, Wall); Turn(t); Put(t, 1, Skull); ToBattle(t); t.Do(Act.Attack, Skull, "Toon Gemini Elf"); int asks = 0; for (int g = 0; g < 60 && t.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++) { if (p.Kind != Ask.Respond && p.Kind != Ask.Pick) asks++; Go1(t); } 
        });
        T("R10 20 Raptinus: natural Butterfly", c =>
        {
            var s = T3(new[] { Rap, Butter, Lancer }, new[] { Off }); Gy(s, 0, Lancer); Big(s, 0, Rap); Hand(s, 0, Butter); s.D.RefreshPrompt(); s.Do(Act.Summon, Butter); Go(s); c(Can(s, Butter), "Raptinus gives Butterfly its effect"); Use(s, Butter, Lancer); var l = s.Mon(0, Lancer)!; Turn(s); Hand(s, 1, Off); Use(s, Off, Rap); c(l.IsEffectMonster(), "it keeps the effect Butterfly gave");
        });
        T("R10 21 Illusion Gate, never Ritual Summoned", c =>
        {
            foreach (var m in new[] { "Shinato, King of a Higher Plane", Zorc, "Reshef the Dark Being", Dor, "Black Luster Soldier" })
            { var s = T3(new[] { "Illusion Gate" }, new[] { m, Kuri }); Gy(s, 1, m); Put(s, 1, Kuri); Hand(s, 0, "Illusion Gate"); if (!Can(s, "Illusion Gate")) { c(false, "not offered"); return; } Use(s, "Illusion Gate", m); c(s.Mon(0, m) == null, $"{m} comes from the GY though never properly Summoned"); }
        });
    }
}
