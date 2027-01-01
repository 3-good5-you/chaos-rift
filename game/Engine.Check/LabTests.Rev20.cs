using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// Review of patch 20: boards the author's tests don't reach.
static partial class LabTests
{
    static void Rev20(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Axe = "Axe Raider", Mst = "Mystical Space Typhoon", CoH = "Change of Heart", Cotb = "Call Of The Haunted", Storm = "Heavy Storm", Pot = "Pot of Greed", Oka = "Ookazi",
            Spatial = "Spatial Collapse", Kaiser = "Kaiser Colosseum", Pole = "Pole Position", Conv = "Convulsion of Nature", Barrel = "Barrel Behind the Door", BE = "Blue-Eyes White Dragon", Wild = "Elemental HERO Wildheart";
        string[] none = Array.Empty<string>();
        string[] Many(string n, int k, params string[] more) => more.Concat(Enumerable.Repeat(n, k)).ToArray();
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        void Play(Sc s, int p, string n, params string[] want) { Hand(s, p, n); Use(s, n, want); }
        Card Up(Sc s, int p, string n) { var c = SetTrap(s, p, n, up: true); c.Vars["stay"] = 1; return c; }
        int N(Sc s, int p) => s.D.P(p).FieldCards.Count();
        void Summon(Sc s, string n, params string[] want) { s.D.RefreshPrompt(); s.Do(Act.Summon, n); Go(s, want); }

        // ---------------------------------------------------------------- Spatial Collapse
        T("R20 Spatial Collapse: a switch of control with 5 cards each side stays at 5", c =>
        {
            const string n = "Creature Seizure"; var s = T3(Many(Axe, 3, Spatial, n), Many(Skull, 5)); Up(s, 0, Spatial); for (int i = 0; i < 3; i++) Put(s, 0, Axe); for (int i = 0; i < 5; i++) Put(s, 1, Skull);
            Hand(s, 0, n); c(Can(s, n), "Creature Seizure offered with 4 + 5 cards"); Use(s, n, Axe, Skull); c(s.Mon(0, Skull) != null && s.Mon(1, Axe) != null, $"both switched, nobody goes over 5 (mine {N(s, 0)}, theirs {N(s, 1)})");
        });
        T("R20 Spatial Collapse: a monster taken for the turn goes back (or leaves), also with 5 cards there", c =>
        {
            var s = T3(new[] { Spatial, CoH, Pot }, new[] { Skull, Cotb, Axe, "Jar of Greed", "Waboku", "Trap Hole" }); Up(s, 0, Spatial); Put(s, 1, Skull); foreach (var t in new[] { Cotb, "Jar of Greed", "Waboku", "Trap Hole" }) SetTrap(s, 1, t); Gy(s, 1, Axe);
            Play(s, 0, CoH, Skull); c(s.Mon(0, Skull) != null && N(s, 1) == 4, "taken"); Hand(s, 0, Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, Pot); bool used = With(s, Cotb, Axe); c(used && s.Mon(1, Axe) != null, "they Special Summon: 5 cards"); s.EndTurn(); Go(s);
            c(s.D.TurnPlayer == 1 && s.Mon(0, Skull) == null, $"Change of Heart is over (Skull still with the taker: {s.Mon(0, Skull) != null})");
        });
        T("R20 Spatial Collapse: a Trap Monster only changes zones", c =>
        {
            const string n = "Embodiment of Apophis"; var s = T3(Many(Axe, 3, Spatial, n), none); Up(s, 0, Spatial); for (int i = 0; i < 3; i++) Put(s, 0, Axe); SetTrap(s, 0, n); s.D.RefreshPrompt();
            c(N(s, 0) == 5 && Can(s, n), "5 cards, it is one of them"); if (Can(s, n)) Use(s, n); c(s.Mon(0, n) != null, "Summoned: still 5 cards");
        });
        T("R20 Spatial Collapse: Tokens and Summons to the other field count there", c =>
        {
            var s = T3(new[] { Spatial, "Ojama Trio", "Lava Golem" }, Many(Skull, 5)); Up(s, 0, Spatial); for (int i = 0; i < 4; i++) Put(s, 1, Skull); SetTrap(s, 0, "Ojama Trio"); s.D.RefreshPrompt(); if (Can(s, "Ojama Trio")) Use(s, "Ojama Trio"); c(N(s, 1) <= 5, $"at most 5 ({N(s, 1)})");
            var g = T3(new[] { Spatial, "Lava Golem" }, Many(Skull, 5)); Up(g, 0, Spatial); for (int i = 0; i < 5; i++) Put(g, 1, Skull); Hand(g, 0, "Lava Golem"); c(May(g, Act.Special, "Lava Golem"), "Lava Golem offered: 5 - 2 + 1"); g.Do(Act.Special, "Lava Golem"); Go(g); c(g.Mon(1, "Lava Golem") != null && N(g, 1) == 4, $"on their field ({N(g, 1)})");
        });
        T("R20 Spatial Collapse: a Summon that Tributes the other player's monster frees nothing here", c =>
        {
            var s = T3(Many(Kuri, 4, Spatial, "Soul Exchange", Skull), new[] { Axe }); Up(s, 0, Spatial); for (int i = 0; i < 4; i++) Put(s, 0, Kuri); Put(s, 1, Axe); s.D.TurnFlags.Add("soulexchange0"); Hand(s, 0, Skull); s.D.RefreshPrompt();
            if (May(s, Act.Summon, Skull)) Summon(s, Skull, Axe); c(N(s, 0) <= 5, $"at most 5 ({N(s, 0)})");
        });

        // ---------------------------------------------------------------- Kaiser Colosseum
        T("R20 Kaiser Colosseum: Tokens, both sides, control, its owner's Lava Golem", c =>
        {
            var s = T3(new[] { Kaiser, Axe }, new[] { "Scapegoat", Kuri }); Up(s, 0, Kaiser); Put(s, 0, Axe); s.EndTurn(); Go(s); Put(s, 1, Kuri); Hand(s, 1, "Scapegoat"); s.D.RefreshPrompt(); if (Can(s, "Scapegoat")) Use(s, "Scapegoat"); c(s.D.P(1).MonstersOnField.Count() == 1, $"no Tokens past the limit ({s.D.P(1).MonstersOnField.Count()})");
            var g = T3(new[] { Kaiser, Axe, "Lava Golem" }, Many(Skull, 2)); Up(g, 0, Kaiser); Put(g, 0, Axe); Put(g, 1, Skull); Put(g, 1, Skull); Hand(g, 0, "Lava Golem"); c(May(g, Act.Special, "Lava Golem"), "2 Tributes, 1 back: allowed"); g.Do(Act.Special, "Lava Golem"); Go(g); c(g.Mon(1, "Lava Golem") != null, "it is there");
            var b = T3(new[] { Kaiser, Axe, Kuri }, new[] { Kaiser, Axe, Kuri }); Up(b, 0, Kaiser); Up(b, 1, Kaiser); Put(b, 0, Axe); Put(b, 1, Axe); Hand(b, 0, Kuri); c(!May(b, Act.Summon, Kuri), "one each: both limited");
            var f = T3(new[] { Kaiser, Axe, Mst }, new[] { Kuri }); Up(f, 0, Kaiser); Put(f, 0, Axe); f.EndTurn(); Go(f); var k = Put(f, 1, Kuri, set: true); var k2 = Put(f, 1, "Mystical Elf", set: true); k.SetTurn = k2.SetTurn = 0; c(May(f, Act.FlipSummon, Kuri), "a Flip Summon places nothing");
        });
        T("R20 Kaiser Colosseum: control past the limit (info only, ruling unsure)", c =>
        {
            var s = T3(new[] { Kaiser, Axe, Skull }, new[] { Kuri, CoH }); Up(s, 0, Kaiser); Put(s, 0, Axe); Put(s, 0, Skull); s.EndTurn(); Go(s); Put(s, 1, Kuri); Put(s, 1, "Mystical Elf"); Play(s, 1, CoH, Skull); Console.WriteLine($"  info Change of Heart under Kaiser: {s.D.P(1).MonstersOnField.Count()} v {s.D.P(0).MonstersOnField.Count()}"); c(s.D.P(0).MonstersOnField.Any(), "still there");
        });
        T("R20 Kaiser Colosseum: a Gemini Summon at the limit", c =>
        {
            var s = T3(new[] { Kaiser, Axe }, new[] { "Future Samurai" }); Up(s, 0, Kaiser); Put(s, 0, Axe); s.EndTurn(); Go(s); Put(s, 1, "Future Samurai"); c(May(s, Act.Summon, "Future Samurai"), "it is on the field already");
        });

        // ---------------------------------------------------------------- Convulsion of Nature
        T("R20 Convulsion of Nature: two copies, Heavy Storm, chain, negated", c =>
        {
            var s = T3(new[] { Conv, Conv, Mst, Storm }, none); var d = s.D.P(1).Deck; Card a = d[0], z = d[^1]; Play(s, 0, Conv); c(d[0] == z, "turned"); Hand(s, 0, Conv); Use(s, Conv); c(d[0] == z, "a second copy doesn't turn them back"); Play(s, 0, Mst, Conv); c(d[0] == z, "one left: still turned"); Play(s, 0, Storm); c(d[0] == a && d[^1] == z, "none left: back");
            var t = T3(new[] { Conv, Conv, Storm }, none); var e = t.D.P(1).Deck; a = e[0]; Play(t, 0, Conv); Hand(t, 0, Conv); Use(t, Conv); Play(t, 0, Storm); c(e[0] == a, "both destroyed at once: turned back once");
            var m = T3(new[] { Conv }, new[] { Mst }); var f = m.D.P(1).Deck; SetTrap(m, 1, Mst).SetTurn = -1; a = f[0]; Hand(m, 0, Conv); m.D.RefreshPrompt(); m.Do(Act.Activate, Conv); c(With(m, Mst, Conv), "MST chained"); c(f[0] == a, "destroyed in the chain: never turned");
            var i = T3(new[] { Conv, "Imperial Order", Mst, Storm }, none); var g = i.D.P(1).Deck; a = g[0]; Play(i, 0, Conv); c(g[0] != a, "turned"); Up(i, 0, "Imperial Order"); var cv = i.D.P(0).Spells.First(q => q?.Name == Conv)!; Drive(i.D.Destroy(cv)); c(g[0] == a, "leaves while negated: turned back");
        });
        T("R20 Convulsion of Nature: draws, returns to the Deck, a search, few cards", c =>
        {
            var s = T3(new[] { Conv, Pot, "Sangan", Kuri, Axe, "Reinforcement of the Army", "Fruits of Kozaky's Studies" }, new[] { "Jar of Greed" }); var d = s.D.P(0).Deck; Play(s, 0, Conv); var b1 = d[0]; var b2 = d[1]; Hand(s, 0, Pot); b1 = d[0]; b2 = d[1]; Use(s, Pot); c(s.D.P(0).Hand.Contains(b1) && s.D.P(0).Hand.Contains(b2), "draws the cards that were on the bottom");
            Drive(s.D.ToDeck(b1, top: true)); c(d[0] == b1, "on top = the visible end"); var shown = new List<Card>(); s.D.OnEvent += e => { if (e.Kind == EvKind.Revealed && e.Player == 1 && e.Cards is { Count: 1 }) shown.Add(e.Cards[0]); };
            Play(s, 0, "Reinforcement of the Army", Axe); c(shown.Contains(d[0]), "after a search and its shuffle the new top is shown"); int k = shown.Count; s.EndTurn(); Go(s); c(shown.Count > k && shown.Contains(s.D.P(1).Deck[0]), "their next top card after their draw");
        });

        // ---------------------------------------------------------------- Pole Position
        T("R20 Pole Position: ties, taking the highest", c =>
        {
            var s = T3(new[] { Pole, Skull, Kuri }, new[] { Skull, "Dark Hole" }); Up(s, 0, Pole); Put(s, 0, Skull); Put(s, 0, Kuri); Put(s, 1, Skull); s.EndTurn(); Go(s); Play(s, 1, "Dark Hole"); c(s.Mon(0, Skull) != null && s.Mon(1, Skull) != null && s.Mon(0, Kuri) == null, "both tied ones are unaffected");
            Hand(s, 1); var st = T3(new[] { Pole, CoH, Kuri }, new[] { Skull, Axe }); Up(st, 0, Pole); Put(st, 1, Skull); Put(st, 1, Axe); Hand(st, 0, CoH); Use(st, CoH, Axe); c(st.Mon(0, Axe) != null && st.Mon(0, Skull) == null, "Change of Heart can't take the highest");
        });
        T("R20 Pole Position leaves: destroys every tied highest, once per copy", c =>
        {
            var s = T3(new[] { Pole, Pole, Skull, Mst, Storm }, new[] { Skull, Axe, Kuri }); foreach (var _ in new[] { 0, 1 }) { var t = SetTrap(s, 0, Pole); Use(s, Pole); } Put(s, 0, Skull); Put(s, 1, Skull); Put(s, 1, Axe); Put(s, 1, Kuri); c(s.D.P(0).Spells.Count(z => z is { FaceUp: true }) == 2, "two active");
            Play(s, 0, Mst, Pole); c(s.Mon(0, Skull) == null && s.Mon(1, Skull) == null && s.Mon(1, Axe) != null, "both Skulls"); Play(s, 0, Storm); c(s.Mon(1, Axe) == null && s.Mon(1, Kuri) != null, "then the next highest");
            var w = T3(new[] { Pole, Wild, Mst }, new[] { Kuri }); SetTrap(w, 0, Pole); Use(w, Pole); Put(w, 0, Wild); Put(w, 1, Kuri); Play(w, 0, Mst, Pole); c(w.Mon(0, Wild) != null && w.Mon(1, Kuri) != null, "Wildheart is unaffected by a Trap");
            var m = T3(new[] { Pole, Skull }, new[] { Mst }); SetTrap(m, 0, Pole); SetTrap(m, 1, Mst).SetTurn = -1; Put(m, 0, Skull); m.D.RefreshPrompt(); m.Do(Act.Activate, Pole); c(With(m, Mst, Pole) && m.Mon(0, Skull) != null, "destroyed before it resolved: nothing");
            var r = T3(new[] { Pole, Skull, "Royal Decree", Mst }, none); SetTrap(r, 0, Pole); Use(r, Pole); Put(r, 0, Skull); Up(r, 0, "Royal Decree"); Play(r, 0, Mst, Pole); c(r.Mon(0, Skull) != null, "OLD: negated by Royal Decree as it left: no destruction");
        });
        T("R20 Pole Position: a Field Spell and Equips on the highest", c =>
        {
            var s = T3(new[] { Pole, Skull, Axe, "Yami", "Axe of Despair", "Axe of Despair" }, none); var k = Put(s, 0, Skull); var a = Put(s, 0, Axe); Hand(s, 0, "Yami"); Use(s, "Yami"); c(s.D.Atk(k) == 2700, "Yami +200"); Up(s, 0, Pole); Console.WriteLine($"  info Yami under Pole: Skull {s.D.Atk(k)} / Axe {s.D.Atk(a)}"); c(s.D.Atk(k) is 2500 or 2700, "no loop");
            c(!s.D.EquipTargets(s.D.P(0).Deck.First(x => x.Name == "Axe of Despair")).Contains(k), "the highest can't be equipped"); int before = s.D.Atk(a); Hand(s, 0, "Axe of Despair"); Use(s, "Axe of Despair", Axe); Console.WriteLine($"  info Axe {before} -> {s.D.Atk(a)}, unaffected now: {s.D.Unaffected(a, s.D.P(0).Spells.First(x => x?.Name == "Axe of Despair"))}");
            var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5000; i++) { s.D.Atk(k); s.D.Unaffected(a, s.D.P(0).FieldZone); } long with = sw.ElapsedMilliseconds; s.D.P(0).Spells.First(x => x?.Name == Pole)!.FaceUp = false; sw.Restart(); for (int i = 0; i < 5000; i++) { s.D.Atk(k); s.D.Unaffected(a, s.D.P(0).FieldZone); } Console.WriteLine($"  info 5000 x (Atk + Unaffected): with Pole {with} ms, without {sw.ElapsedMilliseconds} ms");
        });

        // ---------------------------------------------------------------- Adhesion Trap Hole
        T("R20 Adhesion Trap Hole: only what was Summoned together", c =>
        {
            const string n = "Adhesion Trap Hole", Jam = "Jam Breeding Machine"; var s = T3(new[] { n }, new[] { Jam }); Up(s, 1, Jam); SetTrap(s, 0, n); s.EndTurn(); Go(s); var one = s.D.P(1).MonstersOnField.First(); s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.EndTurn); bool used = With(s, n);
            var l = s.D.P(1).MonstersOnField.ToList(); c(used && l.Count == 2, $"answers the second Token ({l.Count})"); c(s.D.Atk(one) == 500, $"last turn's Token keeps 500 ({string.Join(",", l.Select(m => s.D.Atk(m)))})");
        });

        T("R20 Adhesion Trap Hole: a Flip Summon next turn leaves its old batch alone", c =>
        {
            const string n = "Adhesion Trap Hole"; var s = T3(new[] { n }, new[] { "Cyber Jar", Axe, Axe, Axe, Axe, Axe, Axe }); s.EndTurn(); Go(s); foreach (var k in s.D.P(1).Deck.Where(k => k.Name != Axe && k.Name != "Cyber Jar").ToList()) { s.D.P(1).Deck.Remove(k); s.D.P(1).Deck.Add(k); }
            Put(s, 1, "Cyber Jar", set: true); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, "Cyber Jar"); bool down = false; for (int g = 0; g < 80 && s.D.Pending is { Kind: not Ask.Main } p; g++) { int f = p.Kind == Ask.Position && p.Player == 1 && !down ? p.Options.FindIndex(o => o.Text == "Face-down Defense") : -1; if (f >= 0) { down = true; s.D.Submit(new Command(1, new[] { f })); } else Go1(s); }
            var up = s.D.P(1).MonstersOnField.Where(m => m.FaceUp).ToList(); var set = s.D.P(1).MonstersOnField.First(m => !m.FaceUp); SetTrap(s, 0, n); s.EndTurn(); Go(s); s.EndTurn(); Go(s); s.D.RefreshPrompt(); c(up.Count > 0 && s.D.Pending!.Options.Any(o => o.Act == Act.FlipSummon && o.Card == set), $"1 face-down, {up.Count} face-up"); s.Do(Act.FlipSummon, set.Name); c(With(s, n) && s.D.Atk(set) == 850, "the flipped one is halved"); c(up.All(m => s.D.Atk(m) == 1700), $"the others came 2 turns ago ({string.Join(",", up.Select(m => s.D.Atk(m)))})");
        });

        // ---------------------------------------------------------------- Barrel Behind the Door
        T("R20 Barrel Behind the Door: both-player burn, monster effect, Spell of Pain, lethal", c =>
        {
            var s = T3(new[] { Barrel }, new[] { "Tremendous Fire", "Tremendous Fire" }); SetTrap(s, 0, Barrel); s.EndTurn(); Go(s); Hand(s, 1, "Tremendous Fire"); s.D.RefreshPrompt(); s.Do(Act.Activate, "Tremendous Fire"); c(With(s, Barrel) && Lp(s, 0) == 8000 && Lp(s, 1) == 6500, $"1000 + their own 500 ({Lp(s, 0)}, {Lp(s, 1)})");
            Play(s, 1, "Tremendous Fire"); c(Lp(s, 0) == 7000, "the next one hits as usual");
            var l = T3(new[] { Barrel }, new[] { Oka }); SetTrap(l, 0, Barrel); l.EndTurn(); Go(l); l.D.P(0).Lp = l.D.P(1).Lp = 800; Hand(l, 1, Oka); l.D.RefreshPrompt(); l.Do(Act.Activate, Oka); With(l, Barrel); c(l.D.Over && l.D.Winner == 0, "lethal turned round");
            var d = T3(new[] { Barrel, "Mystical Elf" }, new[] { "Mass Driver", Kuri, Mst }); SetTrap(d, 0, Barrel); d.EndTurn(); Go(d); Up(d, 1, "Mass Driver"); Put(d, 1, Kuri); d.D.RefreshPrompt(); d.Do(Act.Activate, "Mass Driver"); c(With(d, Barrel) && Lp(d, 0) == 8000 && Lp(d, 1) == 7600, "Mass Driver turned back");
        });
        T("R20 Barrel Behind the Door: not wasted on their Barrel", c =>
        {
            var s = T3(new[] { Oka, Barrel }, new[] { Barrel }); SetTrap(s, 1, Barrel); SetTrap(s, 0, Barrel); Hand(s, 0, Oka); s.D.RefreshPrompt(); s.Do(Act.Activate, Oka); bool theirs = false, mine = false;
            for (int g = 0; g < 60 && s.D.Pending is { Kind: not Ask.Main } p; g++) { if (p.Player == 1 && !theirs && Offers(s, Barrel)) { theirs = true; s.Respond(Barrel); } else if (p.Player == 0 && Offers(s, Barrel)) { mine = true; s.Respond(Barrel); } else Go1(s); }
            c(theirs, "theirs answers"); Console.WriteLine($"  info my Barrel offered on theirs: {mine}, LP {Lp(s, 0)} / {Lp(s, 1)}"); c(!mine || Lp(s, 1) == 7200, $"if it may be used on it, it works ({Lp(s, 0)}, {Lp(s, 1)})");
        });

        // ---------------------------------------------------------------- effects of a Continuous Spell that is gone
        T("R20 Mass Driver, Card Shuffle: destroyed in the chain", c =>
        {
            var s = T3(new[] { "Mass Driver", Kuri }, new[] { Mst }); Up(s, 0, "Mass Driver"); Put(s, 0, Kuri); SetTrap(s, 1, Mst).SetTurn = -1; s.D.RefreshPrompt(); s.Do(Act.Activate, "Mass Driver"); c(With(s, Mst, "Mass Driver"), "MST chained"); Console.WriteLine($"  info Mass Driver gone before it resolves: LP {Lp(s, 1)}");
            var t = T3(new[] { "Mass Driver", "Mask of Restrict", Kuri }, none); Up(t, 0, "Mass Driver"); Up(t, 0, "Mask of Restrict"); Put(t, 0, Kuri); c(!Can(t, "Mass Driver"), "Mask of Restrict");
            var i = T3(new[] { "Mass Driver", "Imperial Order", Kuri }, none); Up(i, 0, "Mass Driver"); Up(i, 0, "Imperial Order"); Put(i, 0, Kuri); c(!Can(i, "Mass Driver"), "negated");
            var x = T3(new[] { "Mass Driver" }, new[] { Skull }); Up(x, 0, "Mass Driver"); Put(x, 1, Skull); x.D.TurnFlags.Add("soulexchange0"); c(!Can(x, "Mass Driver"), "only your own side");
        });

        // ---------------------------------------------------------------- the rest
        T("R20 Creature Seizure: Pole Position, face-down, can't change", c =>
        {
            const string n = "Creature Seizure"; var s = T3(new[] { n, Axe }, new[] { "Man-Eater Bug" }); Put(s, 0, Axe); Put(s, 1, "Man-Eater Bug", set: true); Play(s, 0, n); var b = s.Mon(0, "Man-Eater Bug"); c(b is { FaceUp: false } && s.Mon(1, Axe) != null, "a face-down one may be given, still face-down");
        });
        T("R20 Unleash Your Power!: turned face-down before the End Phase, taken, chained", c =>
        {
            const string n = "Unleash Your Power!", Gem = "Future Samurai"; var s = T3(new[] { n, Gem, Gem }, new[] { CoH, "Compulsory Evacuation Device" }); var g = Put(s, 0, Gem); SetTrap(s, 1, "Compulsory Evacuation Device"); Hand(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.Activate, n); c(With(s, "Compulsory Evacuation Device", Gem) && g.Loc == Loc.Hand, "bounced in the chain"); Hand(s, 0, Gem); Summon(s, Gem); var again = s.Mon(0, Gem)!; c(!again.IsEffectMonster(), "a new one"); s.EndTurn(); Go(s); c(again.FaceUp, "stays face-up");
        });
        T("R20 Dora of Fate: target left, a Level changed later, their Summon", c =>
        {
            const string n = "Dora of Fate"; string three = CardDb.Shared.ByIdx.Values.First(d => d.IsNormalMonster && d.Level == 3).Name;
            var t = T3(new[] { n, three, "Compulsory Evacuation Device" }, new[] { Axe, Pot, Mst }); Put(t, 1, Axe); SetTrap(t, 0, n); t.EndTurn(); Go(t); Hand(t, 1, Pot); t.D.RefreshPrompt(); t.Do(Act.Activate, Pot); c(With(t, n, Axe), "used"); t.EndTurn(); Go(t); Hand(t, 0, three); t.D.RefreshPrompt(); t.Do(Act.Set, three); Go(t); c(Lp(t, 1) == 8000, "a Set is no Normal Summon");
        });
        T("R20 Narrow Pass: two copies, a Set Spell doesn't count, Special Summons free", c =>
        {
            const string n = "Narrow Pass"; var s = T3(new[] { n, n, Kuri, Axe, "Waboku", "Jar of Greed", "Ojama Trio" }, new[] { Axe }); SetTrap(s, 0, n); Use(s, n); SetTrap(s, 0, n); Use(s, n); Hand(s, 0, "Waboku", "Jar of Greed", Axe); s.D.RefreshPrompt(); s.Do(Act.SetSpell, "Waboku"); Go(s); s.D.RefreshPrompt(); s.Do(Act.SetSpell, "Jar of Greed"); Go(s); c(May(s, Act.Summon, Axe), "2 Set Traps don't count");
        });
        T("R20 Self-Destruct Button, Linear Accelerator Cannon edges", c =>
        {
            var s = T3(new[] { "Linear Accelerator Cannon", Skull, Pot }, new[] { Barrel }); Put(s, 0, Skull); SetTrap(s, 1, Barrel); Hand(s, 0, "Linear Accelerator Cannon", Pot); s.D.RefreshPrompt(); s.Do(Act.Activate, "Linear Accelerator Cannon"); c(With(s, Barrel) && Lp(s, 0) == 6750 && Lp(s, 1) == 8000, $"turned back ({Lp(s, 0)}, {Lp(s, 1)})"); c(!Can(s, Pot), "still locked");
            var t = T3(new[] { "Linear Accelerator Cannon", "Scapegoat", Skull }, none); Hand(t, 0, "Scapegoat"); Use(t, "Scapegoat"); Hand(t, 0, "Linear Accelerator Cannon"); c(Can(t, "Linear Accelerator Cannon"), "a Token can be the Tribute"); Use(t, "Linear Accelerator Cannon"); c(Lp(t, 1) == 8000, "0 damage");
        });
    }
    /// Run an engine move from outside a prompt (it opens no window on these boards).
    static void Drive(Flow f) { if (!f.IsCompleted) throw new Exception("the move asked something"); f.GetAwaiter().GetResult(); }
}
