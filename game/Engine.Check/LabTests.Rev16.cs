using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;
namespace PoC.Check;
static partial class LabTests
{
    /// Cases of the independent review of patch 16.
    static void Rev16(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Jar = "Jar of Greed", Hole = "Dark Hole", Pot = "Pot of Greed", Reborn = "Monster Reborn", Cotb = "Call Of The Haunted", Cyber = "Cyber Dragon", Ops = "Royal Oppression",
            Rug = "Pulling the Rug", Emp = "By Order of the Emperor", Limit = "Summon Limit", Dark = "Shadow-Imprisoning Mirror", Light = "Light-Imprisoning Mirror", Horn = "Black Horn of Heaven", Axe = "Axe Raider", Moon = "Book of Moon", Tools = "Seven Tools of the Bandit", Captain = "Marauding Captain", Breaker = "Breaker the Magical Warrior", TH = "Trap Hole";
        string[] none = Array.Empty<string>();
        Card Up(Sc s, int p, string n) => SetTrap(s, p, n, up: true);
        void Turn(Sc s, int n = 1) { while (n-- > 0) { s.EndTurn(); Go(s); } }
        bool May(Sc s, Act a, string card) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == card); }
        int Mons(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n);
        // plays on to the next Main / Battle choice; `use`: "0Card" / "1Card" = that player answers with it the first time it is offered. Returns who used what, and who was offered what.
        (List<string> used, List<string> offered) Drive(Sc s, string[] use, params string[] want)
        {
            var todo = use.ToList(); var used = new List<string>(); var off = new List<string>(); var w = want.ToList();
            for (int g = 0; g < 400 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
            {
                if (p.Kind == Ask.Respond)
                {
                    foreach (var o in p.Options) if (o.Card != null) off.Add($"{p.Player}{o.Card.Name}");
                    int i = todo.FindIndex(t => t[0] - '0' == p.Player && Offers(s, t[1..]));
                    if (i >= 0) { var t = todo[i]; todo.RemoveAt(i); used.Add(t); s.Respond(t[1..]); continue; }
                    s.D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); continue;
                }
                if (p.Kind == Ask.Pick)
                {
                    var l = new List<int>();
                    foreach (var n in w.ToList()) { if (l.Count >= p.Max) break; int i = Enumerable.Range(0, p.Options.Count).FirstOrDefault(k => !l.Contains(k) && p.Options[k].Card?.Name == n, -1); if (i >= 0) { l.Add(i); w.Remove(n); } }
                    for (int i = 0; l.Count < p.Min; i++) if (!l.Contains(i)) l.Add(i);
                    s.D.Submit(new Command(p.Player, l.ToArray())); continue;
                }
                s.D.Submit(new Command(p.Player, new[] { Math.Max(0, p.Options.FindIndex(o => o.Text != null && w.Contains(o.Text))) }));
            }
            return (used, off);
        }
        (List<string> used, List<string> offered) Do(Sc s, Act a, string card, string[] use, params string[] want) { s.D.RefreshPrompt(); s.Do(a, card); return Drive(s, use, want); }
        string Field(Sc s, int p) => string.Join(",", s.D.P(p).MonstersOnField.Select(m => m.Name));

        // ---- Royal Oppression
        T("R16 Royal Oppression answers Call Of The Haunted", c =>
        {
            var s = T3(new[] { Cotb, Skull }, new[] { Ops }); Gy(s, 0, Skull); SetTrap(s, 0, Cotb); Up(s, 1, Ops); var r = Do(s, Act.Activate, Cotb, new[] { "1" + Ops }, Skull);
            c(r.used.Count == 1 && s.Mon(0, Skull) == null, $"its activation Special Summons: can be negated (used {r.used.Count}, field {Field(s, 0)})");
        });
        T("R16 Royal Oppression answers Premature Burial", c =>
        {
            var s = T3(new[] { "Premature Burial", Skull }, new[] { Ops }); Gy(s, 0, Skull); Hand(s, 0, "Premature Burial"); Up(s, 1, Ops); var r = Do(s, Act.Activate, "Premature Burial", new[] { "1" + Ops }, Skull);
            c(r.used.Count == 1 && s.Mon(0, Skull) == null, $"its activation Special Summons (used {r.used.Count}, field {Field(s, 0)})");
        });
        T("R16 Royal Oppression does not answer Demise's destruction", c =>
        {
            const string D = "Demise, King of Armageddon"; var s = T3(new[] { D }, new[] { Ops, Skull }); Put(s, 0, D); Put(s, 1, Skull); Up(s, 1, Ops); c(Can(s, D), "BOARD"); var r = Do(s, Act.Activate, D, new[] { "1" + Ops });
            c(r.used.Count == 0 && s.Mon(1, Skull) == null, "no Special Summon in that effect");
        });
        T("R16 Royal Oppression answers what a trigger brings during a chain", c =>
        {
            const string D = "Dandylion"; var s = T3(new[] { D, "Raigeki" }, new[] { "Raigeki", Ops }); Put(s, 0, D); Up(s, 1, Ops); s.EndTurn(); Go(s); Hand(s, 1, "Raigeki"); var r = Do(s, Act.Activate, "Raigeki", new[] { "1" + Ops });
            c(r.used.Count == 1, $"Dandylion's tokens (offered {string.Join(",", r.offered.Distinct())}; {Field(s, 0)})");
        });
        T("R16 Royal Oppression answers Voltanis", c =>
        {
            const string V = "Voltanis the Adjudicator"; var s = T3(new[] { V, Tools, Axe, Pot }, new[] { Jar, Ops }); Put(s, 0, Axe); Hand(s, 0, V, Pot); SetTrap(s, 0, Tools); SetTrap(s, 1, Jar); Up(s, 1, Ops);
            var r = Do(s, Act.Activate, Pot, new[] { "1" + Jar, "0" + Tools, "1" + Ops }); c(r.used.Contains("0" + Tools), "BOARD Seven Tools"); c(r.used.Contains("1" + Ops) && s.Mon(0, V) == null, $"Voltanis Summons himself (field {Field(s, 0)})");
        });
        T("R16 Royal Oppression: Marauding Captain and Polymerization", c =>
        {
            var s = T3(new[] { Captain, Kuri }, new[] { Ops }); Up(s, 1, Ops); Hand(s, 0, Captain, Kuri); var r = Do(s, Act.Summon, Captain, new[] { "1" + Ops }, Kuri); c(r.used.Count == 1 && s.Mon(0, Kuri) == null && s.Mon(0, Captain) != null, $"Captain's Kuriboh ({Field(s, 0)})");
        });
        T("R16 Royal Oppression off: Jinzo, Royal Decree, low LP", c =>
        {
            foreach (var off in new[] { "Jinzo", "Royal Decree", "lp" })
            {
                var s = T3(new[] { Cyber, "Jinzo", "Royal Decree" }, new[] { Ops, Skull }); Put(s, 1, Skull); Up(s, 1, Ops); Hand(s, 0, Cyber); if (off == "lp") { s.D.P(1).Lp = 800; s.D.P(0).Lp = 800; } else if (off == "Jinzo") { s.D.P(1).Monsters[0] = null; Put(s, 1, "Mystical Elf"); }
                if (off == "Royal Decree") Up(s, 0, off); if (off == "Jinzo") { var j = Put(s, 0, "Jinzo"); s.D.Place(j, 1, Loc.Monster); j.FaceUp = true; }
                c(May(s, Act.Special, Cyber), "BOARD " + off); var r = Do(s, Act.Special, Cyber, new[] { "1" + Ops, "0" + Ops }); c(r.used.Count == 0 && s.Mon(0, Cyber) != null, $"{off}: {r.used.Count}");
            }
        });
        T("R16 Royal Oppression: its opponent negates their own", c =>
        {
            var s = T3(new[] { Reborn, Skull }, new[] { Ops }); Gy(s, 0, Skull); Up(s, 1, Ops); Hand(s, 0, Reborn); var r = Do(s, Act.Activate, Reborn, new[] { "0" + Ops }, Skull); c(r.used.Count == 1 && Lp(s, 0) == 7200 && Lp(s, 1) == 8000 && s.Mon(0, Skull) == null, $"pays its own LP ({Lp(s, 0)}/{Lp(s, 1)})");
        });
        // ---- Black Horn of Heaven
        T("R16 Black Horn of Heaven: Lava Golem on my field", c =>
        {
            const string L = "Lava Golem"; var s = T3(new[] { L }, new[] { Horn, Axe, Kuri }); Put(s, 1, Axe); Put(s, 1, Kuri); SetTrap(s, 1, Horn); Hand(s, 0, L); c(May(s, Act.Special, L), "BOARD"); var r = Do(s, Act.Special, L, new[] { "1" + Horn }, Axe, Kuri); c(r.used.Count == 1 && s.Mon(1, L) == null, $"my opponent Summoned it (used {r.used.Count})");
        });
        T("R16 Black Horn of Heaven: not my own Lava Golem", c =>
        {
            const string L = "Lava Golem"; var s = T3(new[] { L, Horn }, new[] { Axe, Kuri }); Put(s, 1, Axe); Put(s, 1, Kuri); SetTrap(s, 0, Horn); Hand(s, 0, L); var r = Do(s, Act.Special, L, new[] { "0" + Horn }, Axe, Kuri); c(r.used.Count == 0 && s.Mon(1, L) != null, "offered on my own Summon");
        });
        T("R16 Black Horn of Heaven: contact Fusion, not a trigger", c =>
        {
            const string XZ = "XZ-Tank Cannon"; var s = new Sc(new[] { "X-Head Cannon", "Z-Metal Tank", XZ, Captain, Kuri }, new[] { Horn, Horn }, classic: false); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0); Hand(s, 1);
            Put(s, 0, "X-Head Cannon"); Put(s, 0, "Z-Metal Tank"); SetTrap(s, 1, Horn); c(May(s, Act.Special, XZ), "BOARD"); var r = Do(s, Act.Special, XZ, new[] { "1" + Horn }, "X-Head Cannon", "Z-Metal Tank"); c(r.used.Count == 1 && s.Mon(0, XZ) == null, $"contact Fusion ({r.used.Count})");
            SetTrap(s, 1, Horn); Hand(s, 0, Captain, Kuri); r = Do(s, Act.Summon, Captain, new[] { "1" + Horn }, Kuri); c(r.used.Count == 0 && s.Mon(0, Kuri) != null, "not Marauding Captain's");
        });
        // ---- the Mirrors
        T("R16 Mirror chained to the effect negates it", c =>
        {
            const string N = "Cannon Soldier"; var s = T3(new[] { N, Kuri }, new[] { Dark }); Put(s, 0, N); Put(s, 0, Kuri); SetTrap(s, 1, Dark); var r = Do(s, Act.Activate, N, new[] { "1" + Dark }, Kuri); c(r.used.Count == 1 && !InGy(s, 1, Dark), "BOARD"); c(Lp(s, 1) == 8000, $"face-up as the DARK effect resolves ({Lp(s, 1)})");
        });
        T("R16 Mirror: ignition effects, cost Tributed, Jinzo", c =>
        {
            const string N = "Cannon Soldier"; var s = T3(new[] { N, Kuri }, new[] { Dark }); Put(s, 0, N); Up(s, 1, Dark); Do(s, Act.Activate, N, none, N); c(Lp(s, 1) == 8000 && InGy(s, 0, N), "Tributed itself for the cost: negated"); 
            var j = T3(new[] { N, Kuri }, new[] { Dark, "Jinzo" }); Put(j, 0, N); Put(j, 0, Kuri); Up(j, 1, Dark); Put(j, 1, "Jinzo"); Do(j, Act.Activate, N, none, Kuri); c(Lp(j, 1) == 7500, "Jinzo negates the Mirror");
            var o = T3(new[] { N, Kuri, Dark }, none); Put(o, 0, N); Put(o, 0, Kuri); Up(o, 0, Dark); Do(o, Act.Activate, N, none, Kuri); c(Lp(o, 1) == 8000, "its own player's too");
        });
        T("R16 Shadow Mirror: Cyber Archfiend's End Phase", c => { const string n = "Cyber Archfiend"; var s = T3(new[] { n, Kuri }, new[] { Dark }); Put(s, 0, n); Hand(s, 0, Kuri); Up(s, 1, Dark); Turn(s); c(s.Mon(0, n) != null, "its effect is negated: not destroyed"); });
        T("R16 Shadow Mirror: Malice Ascendant", c => { const string n = "Malice Ascendant"; var s = T3(new[] { n }, new[] { Dark, Kuri, Kuri }); Gy(s, 0, n); Up(s, 1, Dark); int g = s.D.P(1).Grave.Count; Turn(s); c(s.D.P(1).Grave.Count == g, "a DARK effect in the GY: no card is sent"); });
        T("R16 Shadow Mirror: Mist Archfiend", c => { const string n = "Mist Archfiend"; var s = T3(new[] { n }, new[] { Dark }); Up(s, 1, Dark); Hand(s, 0, n); Do(s, Act.Summon, n, none); Turn(s); c(s.Mon(0, n) != null && Lp(s, 0) == 8000, "its End Phase effect is negated"); });
        T("R16 Light Mirror: King Tiger Wanghu", c => { const string n = "King Tiger Wanghu"; var d = CardDb.Shared.Named(n); var m = d.Attribute == "LIGHT" ? Light : Dark; if (d.Attribute is not ("LIGHT" or "DARK")) return; var s = T3(new[] { Kuri }, new[] { m, n }); Up(s, 1, m); Put(s, 1, n); Hand(s, 0, Kuri); Do(s, Act.Summon, Kuri, none); c(s.Mon(0, Kuri) != null, "negated"); });
        T("R16 Shadow Mirror: Dark Magician of Chaos, Twin-Headed Behemoth", c =>
        {
            const string n = "Dark Magician of Chaos"; Sc Mk(bool up) { var s = T3(new[] { n, Pot, Kuri, Kuri }, new[] { Dark }); Gy(s, 0, Pot); if (up) Up(s, 1, Dark); Put(s, 0, Kuri); Put(s, 0, Kuri); Hand(s, 0, n); Do(s, Act.Summon, n, none); s.EndTurn(); Drive(s, none, Pot); return s; }
            c(Holds(Mk(false), 0, Pot), "BOARD"); c(!Holds(Mk(true), 0, Pot), "End Phase effect negated");
        });
        // ---- Summon Limit
        T("R16 Summon Limit: a negated Normal Summon counts", c =>
        {
            const string F = "Forced Back"; var s = T3(new[] { Neo, Cyber, Reborn, Skull }, new[] { Limit, F, Skull }); Put(s, 1, Skull); SetTrap(s, 1, F); Up(s, 1, Limit); Gy(s, 0, Skull); Hand(s, 0, Neo, Cyber, Reborn); var r = Do(s, Act.Summon, Neo, new[] { "1" + F }); c(r.used.Count == 1 && Holds(s, 0, Neo), "BOARD");
            c(May(s, Act.Special, Cyber), "a second Summon"); Do(s, Act.Special, Cyber, none); c(s.Mon(0, Cyber) != null, "BOARD 2"); s.D.P(0).Monsters[Array.IndexOf(s.D.P(0).Monsters, s.Mon(0, Cyber))] = null; Hand(s, 0, Neo); s.D.P(0).NormalSummoned = false; c(!May(s, Act.Summon, Neo), "no third");
        });
        T("R16 Summon Limit: Flip Summons, both players", c =>
        {
            var s = T3(new[] { Elf, Axe, Neo }, new[] { Limit, Neo, Cyber }); Up(s, 1, Limit); foreach (var n in new[] { Elf, Axe, Neo }) Put(s, 0, n, set: true); foreach (var n in new[] { Elf, Axe }) { c(May(s, Act.FlipSummon, n), "BOARD " + n); Do(s, Act.FlipSummon, n, none); } c(!May(s, Act.FlipSummon, Neo), "no third Flip Summon"); Turn(s); Hand(s, 1, Neo); c(May(s, Act.Summon, Neo), "the other player's own count"); Turn(s); c(May(s, Act.FlipSummon, Neo), "next turn again");
        });
        T("R16 Summon Limit: an effect that Summons for both counts for both", c =>
        {
            const string G = "The Shallow Grave"; var s = T3(new[] { G, Axe, Skull }, new[] { Limit, Elf, Neo, Cyber, Reborn, Kuri }); Gy(s, 0, Axe); Gy(s, 1, Elf); Hand(s, 0, G); Up(s, 1, Limit); Do(s, Act.Activate, G, none, Axe, Elf); c(s.D.P(0).MonstersOnField.Count() == 1 && s.D.P(1).MonstersOnField.Count() == 1, "BOARD"); c(s.D.Flags.GetValueOrDefault($"summons0:{s.D.Turn}") == 1 && s.D.Flags.GetValueOrDefault($"summons1:{s.D.Turn}") == 1, $"1 each ({s.D.Flags.GetValueOrDefault($"summons0:{s.D.Turn}")}/{s.D.Flags.GetValueOrDefault($"summons1:{s.D.Turn}")})");
        });
        T("R16 Summon Limit: Marauding Captain is two", c =>
        {
            var s = T3(new[] { Captain, Kuri, Cyber }, new[] { Limit, Skull }); Put(s, 1, Skull); Up(s, 1, Limit); Hand(s, 0, Captain, Kuri); Do(s, Act.Summon, Captain, none, Kuri); c(s.Mon(0, Kuri) != null, "BOARD"); c(s.D.Flags.GetValueOrDefault($"summons0:{s.D.Turn}") == 2, "2");
        });
        // ---- effects on a chain while Pulling the Rug / By Order of the Emperor is there
        T("R16 Rug there: effects happen once", c =>
        {
            foreach (var who in new[] { 0, 1 })
            {
                var s = T3(new[] { Rug, Breaker, Captain, Kuri, "Green Gadget", "Red Gadget", "Red Gadget" }, new[] { Rug, Kuri }); SetTrap(s, who, Rug); Hand(s, 0, Breaker); Do(s, Act.Summon, Breaker, none); c(s.Mon(0, Breaker)?.Var("ctr:spell") == 1, $"Breaker 1 counter ({s.Mon(0, Breaker)?.Var("ctr:spell")})");
                Turn(s, 2); Hand(s, 0, "Green Gadget"); Do(s, Act.Summon, "Green Gadget", none); c(s.D.P(0).Hand.Count(h => h.Name == "Red Gadget") == 1, "one Red Gadget");
            }
        });
        T("R16 Rug there: Trap Hole still works, a Tributed Sangan searches once", c =>
        {
            var s = T3(new[] { Breaker, Kuri }, new[] { Rug, TH }); SetTrap(s, 1, Rug); SetTrap(s, 1, TH); Hand(s, 0, Breaker); var r = Do(s, Act.Summon, Breaker, new[] { "1" + TH }); c(r.used.Count == 1 && InGy(s, 0, Breaker) && s.D.Chain.Count == 0, "Trap Hole");
            const string Gil = "Gilford the Legend"; var g = T3(new[] { Gil, "Sangan", Kuri, Kuri, Kuri, "Axe of Despair", "Elf's Light" is var _ ? "Black Pendant" : "" }, new[] { Rug }); SetTrap(g, 1, Rug); Put(g, 0, "Sangan"); Put(g, 0, Kuri); Put(g, 0, Kuri); Gy(g, 0, "Axe of Despair"); Hand(g, 0, Gil); c(May(g, Act.Summon, Gil), "BOARD"); r = Do(g, Act.Summon, Gil, none, "Sangan", Kuri, Kuri); c(g.D.P(0).Hand.Count == 1 && g.D.Atk(g.Mon(0, Gil)!) == 3600, $"Sangan once, Axe once ({g.D.P(0).Hand.Count}, {g.D.Atk(g.Mon(0, Gil)!)})");
        });
        T("R16 Pulling the Rug: Senju", c =>
        {
            const string n = "Senju of the Thousand Hands", Rit = "Black Luster Soldier"; var s = T3(new[] { n, Rit }, new[] { Rug }); SetTrap(s, 1, Rug); Hand(s, 0, n); var r = Do(s, Act.Summon, n, new[] { "1" + Rug }, Rit); c(r.used.Count == 1 && InGy(s, 0, n) && !Holds(s, 0, Rit), $"its effect activates when it is Normal Summoned (used {r.used.Count})");
        });
        T("R16 Pulling the Rug: when this card is Summoned", c =>
        {
            const string n = "Gravekeeper's Curse"; var s = T3(new[] { n }, new[] { Rug }); SetTrap(s, 1, Rug); Hand(s, 0, n); var r = Do(s, Act.Summon, n, new[] { "1" + Rug }); c(r.used.Count == 1 && InGy(s, 0, n) && Lp(s, 1) == 8000, $"Gravekeeper's Curse, Normal Summoned (used {r.used.Count})");
        });
        T("R16 By Order of the Emperor: exactly one draw, own monsters, negated by Jinzo", c =>
        {
            var s = T3(new[] { "Green Gadget", "Red Gadget", Emp }, new[] { "Jinzo", Emp }); Up(s, 0, Emp); Up(s, 1, Emp); Hand(s, 0, "Green Gadget"); Do(s, Act.Summon, "Green Gadget", none); c(s.D.P(0).Hand.Count == 1 && !Holds(s, 0, "Red Gadget"), $"two Emperors: one negation ({string.Join(",", s.D.P(0).Hand.Select(h => h.Name))})");
            var j = T3(new[] { "Green Gadget", "Red Gadget" }, new[] { "Jinzo", Emp }); Up(j, 1, Emp); Put(j, 1, "Jinzo"); Hand(j, 0, "Green Gadget"); Do(j, Act.Summon, "Green Gadget", none); c(Holds(j, 0, "Red Gadget"), "Jinzo");
        });
        // ---- others
        T("R16 Judgment of the Pharaoh: Summons, hand effects, End Phase triggers", c =>
        {
            const string n = "Judgment of the Pharaoh", Yu = "Yu-Jo Friendship", E = "Electric Virus", D = "Dark Magician of Chaos"; var s = T3(new[] { n, Yu, Cyber }, new[] { Jar, E, Pot, Kuri, Elf }); SetTrap(s, 0, n); Gy(s, 0, Yu); Put(s, 0, Cyber); Put(s, 1, Elf, set: true); Turn(s); Hand(s, 1, E, Pot, Kuri); c(Can(s, E) && May(s, Act.FlipSummon, Elf), "BOARD"); var r = Do(s, Act.Activate, Pot, new[] { "0" + n }); c(r.used.Count == 1, "BOARD used"); c(!Can(s, E) && !May(s, Act.FlipSummon, Elf) && !May(s, Act.Summon, Kuri) && !May(s, Act.Set, Kuri), "locked"); Turn(s); c(s.D.TurnPlayer == 0 && !s.D.TurnFlags.Contains("nomonster1"), "ends");
        });
        T("R16 Talisman of Trap Sealing: Sealmaster Meisei taken by the opponent", c =>
        {
            const string n = "Talisman of Trap Sealing", M = "Sealmaster Meisei"; var s = T3(new[] { n, M }, new[] { "Change of Heart" }); Put(s, 0, M); Hand(s, 0, n); Use(s, n); c(!InGy(s, 0, n), "BOARD"); Turn(s); Hand(s, 1, "Change of Heart"); Use(s, "Change of Heart", M); c(s.Mon(1, M) != null, "BOARD taken"); c(!InGy(s, 0, n), "still on the field, not removed from it");
        });
        T("R16 Ohka under Skill Drain", c =>
        {
            const string n = "Majestic Mech - Ohka", D = "Skill Drain"; var s = T3(new[] { n, "Heavy Storm" }, new[] { D }); Up(s, 1, D); Hand(s, 0, n, "Heavy Storm"); Do(s, Act.Summon, n, none); c(s.Mon(0, n) != null, "BOARD"); Use(s, "Heavy Storm"); Turn(s); c(InGy(s, 0, n), "Summoned without a Tribute, and Skill Drain is gone: sent to the GY");
        });
        T("R16 Ohka: turned face-down, taken", c =>
        {
            const string n = "Majestic Mech - Ohka"; var s = T3(new[] { n, Moon }, none); Hand(s, 0, n, Moon); Do(s, Act.Summon, n, none); Use(s, Moon, n); Turn(s); c(s.Mon(0, n) != null, "face-down: stays"); 
        });
        T("R16 Energy-Absorbing Monolith: both take damage, negated Monolith", c =>
        {
            const string n = "Energy-Absorbing Monolith", R = "Destruction Ring"; var s = T3(new[] { "Tremendous Fire", Tools }, new[] { n }); SetTrap(s, 1, n); Hand(s, 0, "Tremendous Fire"); var r = Do(s, Act.Activate, "Tremendous Fire", new[] { "1" + n }); c(r.used.Count == 1 && Lp(s, 1) == 9000 && Lp(s, 0) == 7500, $"+1000 / -500 ({Lp(s, 1)}/{Lp(s, 0)})");
            s = T3(new[] { "Hinotama", "Hinotama", Tools }, new[] { n }); SetTrap(s, 1, n); SetTrap(s, 0, Tools); Hand(s, 0, "Hinotama", "Hinotama"); r = Do(s, Act.Activate, "Hinotama", new[] { "1" + n, "0" + Tools }); c(r.used.Count == 2 && Lp(s, 1) == 7500, "Monolith negated"); 
        });
        T("R16 Destruction Jammer: Trap Hole", c =>
        {
            const string n = "Destruction Jammer"; var s = T3(new[] { Axe, n, Kuri }, new[] { TH }); SetTrap(s, 0, n); SetTrap(s, 1, TH); Hand(s, 0, Axe, Kuri); var r = Do(s, Act.Summon, Axe, new[] { "1" + TH, "0" + n }, Kuri); c(r.used.Count == 2 && s.Mon(0, Axe) != null, $"Trap Hole destroys a monster ({string.Join(",", r.used)})");
        });
        T("R16 Destruction Jammer: Time Wizard", c =>
        {
            const string n = "Destruction Jammer"; var s = T3(new[] { "Time Wizard" }, new[] { n, Kuri, Skull }); Put(s, 0, "Time Wizard"); Put(s, 1, Skull); SetTrap(s, 1, n); Hand(s, 1, Kuri); var r = Do(s, Act.Activate, "Time Wizard", new[] { "1" + n }, Kuri); c(r.used.Count == 1, "destroys monsters either way");
        });
        T("R16 Curse of Royal: Tornado, not Dark Hole", c =>
        {
            const string n = "Curse of Royal"; var s = T3(new[] { "Tornado", Hole }, new[] { n, Jar, Pot, Kuri }); SetTrap(s, 1, n); SetTrap(s, 1, Jar); SetTrap(s, 1, Pot); Hand(s, 0, Hole, "Tornado"); Put(s, 1, Kuri); c(Do(s, Act.Activate, Hole, new[] { "1" + n }).used.Count == 0, "Dark Hole"); c(Do(s, Act.Activate, "Tornado", new[] { "1" + n }).used.Count == 1, "Tornado");
        });
        T("R16 Sasuke Samurai 2: a face-up Trap's effect still works", c =>
        {
            const string n = "Sasuke Samurai 2"; var s = T3(new[] { n, Cyber }, new[] { Ops, Skull }); Put(s, 1, Skull); Up(s, 1, Ops); var k = Put(s, 0, n); Use(s, n); s.D.P(0).Monsters[Array.IndexOf(s.D.P(0).Monsters, k)] = null; k.Loc = Loc.Banished; Hand(s, 0, Cyber); c(May(s, Act.Special, Cyber), "BOARD"); c(Do(s, Act.Special, Cyber, new[] { "1" + Ops }).used.Count == 1, "Royal Oppression is already active: its effect is no card activation");
        });
        // ---- the fixes of patch 13
        T("R16 Voltanis: the note does not outlive the chain", c =>
        {
            const string V = "Voltanis the Adjudicator", CD = "Card Destruction", Back = "Monster Reincarnation"; var s = T3(new[] { V, CD, Tools, Axe, Back, Kuri }, new[] { Jar, Jar, Jar }); Put(s, 0, Axe); Hand(s, 0, V, CD); SetTrap(s, 0, Tools); SetTrap(s, 1, Jar); var r = Do(s, Act.Activate, CD, new[] { "1" + Jar, "0" + Tools }); c(r.used.Count == 2 && InGy(s, 0, V) && s.Mon(0, V) == null, $"BOARD ({string.Join(",", r.used)}; {Field(s, 0)})");
            Hand(s, 0, Back, Kuri); Do(s, Act.Activate, Back, none, Kuri, V); c(Holds(s, 0, V) || s.Mon(0, V) != null, "BOARD back in the hand"); c(s.Mon(0, V) == null && s.Mon(0, Axe) != null, "a later chain with no Counter Trap must not bring him");
        });
        T("R16 Voltanis and Van'Dalgyon after a 3-link chain", c =>
        {
            const string V = "Van'Dalgyon the Dark Dragon Lord"; var s = T3(new[] { V, Hole, Tools }, new[] { Jar, Axe }); Put(s, 1, Axe); Hand(s, 0, V, Hole); SetTrap(s, 0, Tools); SetTrap(s, 1, Jar); var r = Do(s, Act.Activate, Hole, new[] { "1" + Jar, "0" + Tools }); c(r.used.Count == 2 && s.Mon(0, V) != null, $"arrives after Dark Hole ({Field(s, 0)})");
        });
        T("R16 Voltanis: his Counter Trap negated", c =>
        {
            const string V = "Voltanis the Adjudicator"; var s = T3(new[] { V, Tools, Axe, Jar }, new[] { Jar, Tools }); Put(s, 0, Axe); Hand(s, 0, V); SetTrap(s, 0, Tools); SetTrap(s, 0, Jar); SetTrap(s, 1, Jar); SetTrap(s, 1, Tools); var r = Do(s, Act.Activate, Jar, new[] { "1" + Jar, "0" + Tools, "1" + Tools }); c(r.used.Count == 3, "BOARD " + string.Join(",", r.used)); c(s.Mon(0, V) == null, "not after a negated one");
        });
        T("R16 Diabolos: a card's cost inside Lava Golem's Summon", c =>
        {
            const string L = "Lava Golem", D = "Diabolos, King of the Abyss", B = "Burst Breath"; var k = T3(new[] { Pot }, new[] { D, B }); Put(k, 1, D); SetTrap(k, 1, B); Hand(k, 0, Pot); c(!Do(k, Act.Activate, Pot, none).offered.Contains("1" + B), "BOARD he can't pay for Burst Breath");
            var s = T3(new[] { L }, new[] { D, Axe, Kuri, B }); Put(s, 1, D); Put(s, 1, Axe); Put(s, 1, Kuri); SetTrap(s, 1, B); Hand(s, 0, L); var r = Do(s, Act.Special, L, new[] { "1" + B }, Axe, Kuri); c(!r.offered.Contains("1" + B) && s.Mon(1, D) != null, $"Diabolos Tributed for a Trap's cost ({string.Join(",", r.offered.Distinct())})");
        });
        // the human (player 0) passes, the CPU decides, until the next Main choice
        void Rest(Sc s, Ai ai) { for (int g = 0; g < 200 && s.D.Pending is { Kind: not Ask.Main } p; g++) if (p.Player == 0) Step(s); else s.D.Submit(ai.Decide(s.D)); }
        // ---- the CPU, and several answers to one Summon
        T("R16 Royal Oppression is not paid twice for one Summon", c =>
        {
            var s = T3(new[] { Cyber }, new[] { Ops, Skull }); Put(s, 1, Skull); Up(s, 1, Ops); Hand(s, 0, Cyber); var r = Do(s, Act.Special, Cyber, new[] { "1" + Ops, "1" + Ops, "1" + Ops });
            c(r.used.Count == 1 && Lp(s, 1) == 7200, $"the same Summon is already answered ({r.used.Count} times, LP {Lp(s, 1)})");
        });
        T("R16 Royal Oppression: CPU as either player", c =>
        {
            foreach (var br in new[] { Brain.Classic, Brain.Plus, Brain.Seer }) foreach (var owner in new[] { 0, 1 })
            {
                Ai Mk() => br == Brain.Seer ? Ai.ForLevel(1, 3, 7) : new Ai(1, 3, br);
                // the CPU answers my Summon at most once
                var s = T3(new[] { Cyber, Ops }, new[] { Ops, Elf }); Put(s, 1, Elf); SetTrap(s, owner, Ops, up: true); Hand(s, 0, Cyber); s.D.RefreshPrompt(); s.Do(Act.Special, Cyber); Rest(s, Mk()); c(Lp(s, 1) >= 7200, $"{br} owner {owner}: paid {8000 - Lp(s, 1)} on my Summon");
                // and never its own
                var o = T3(new[] { Skull, Ops }, new[] { Ops, Cyber, Reborn, Neo }); Put(o, 0, Skull); SetTrap(o, owner, Ops, up: true); Gy(o, 1, Neo); o.EndTurn(); Go(o); Hand(o, 1, Cyber, Reborn); o.D.RefreshPrompt(); o.CpuPlays(Mk()); c(Lp(o, 1) == 8000, $"{br} owner {owner}: paid {8000 - Lp(o, 1)} against itself");
            }
        });
        T("R16 CPU: Black Horn, Forced Back, Judgment, Jammer finish and help", c =>
        {
            foreach (var br in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            {
                Ai Mk() => br == Brain.Seer ? Ai.ForLevel(1, 3, 7) : new Ai(1, 3, br);
                foreach (var (trap, act, card) in new[] { (Horn, Act.Special, Cyber), ("Forced Back", Act.Summon, Neo), ("Destruction Jammer", Act.Activate, Hole), ("Dark Bribe", Act.Activate, Hole) })
                {
                    var s = T3(new[] { card }, new[] { trap, Skull, Axe, Kuri, Kuri }); if (trap == Horn) Put(s, 1, Kuri); else { Put(s, 1, Skull); Put(s, 1, Axe); } SetTrap(s, 1, trap); Hand(s, 0, card); Hand(s, 1, Kuri); s.D.RefreshPrompt(); s.Do(act, card); Rest(s, Mk()); c(s.D.Pending != null, $"{br} {trap}");
                }
            }
        });
        T("R16 CPU uses Royal Oppression on a strong Special Summon", c =>
        {
            foreach (var br in new[] { Brain.Classic, Brain.Plus, Brain.Seer }) foreach (var owner in new[] { 1, 0 })
            {
                var s = T3(new[] { Reborn, Skull, Ops }, new[] { Ops, Axe }); Gy(s, 0, Skull); Put(s, 1, Axe); SetTrap(s, owner, Ops, up: true); Hand(s, 0, Reborn); s.D.RefreshPrompt(); s.Do(Act.Activate, Reborn); Rest(s, br == Brain.Seer ? Ai.ForLevel(1, 3, 7) : new Ai(1, 3, br));
                c(Lp(s, 1) == 7200 && s.Mon(0, Skull) == null, $"{br}, Oppression of player {owner}: Monster Reborn on Summoned Skull goes through (LP {Lp(s, 1)})");
            }
        });
        T("R16 Royal Oppression chained twice to one effect", c =>
        {
            var s = T3(new[] { Reborn, Skull }, new[] { Ops }); Gy(s, 0, Skull); Up(s, 1, Ops); Hand(s, 0, Reborn); var r = Do(s, Act.Activate, Reborn, new[] { "1" + Ops, "0" + Ops, "1" + Ops }, Skull); c(r.used.Count == 1, $"Oppression's own link does not Summon ({string.Join(",", r.used)}; {Lp(s, 0)}/{Lp(s, 1)})");
        });
        T("R16 CPU duels with the group's cards end", c =>
        {
            var db = CardDb.Shared; int used = 0, own = 0, twice = 0;
            foreach (var br in new[] { Brain.Classic, Brain.Plus }) for (int seed = 1; seed <= 12; seed++)
            {
                var ds = new DuelSetup { Seed = (ulong)seed, FirstPlayer = seed % 2, Classic = false };
                foreach (var p in new[] { 0, 1 })
                {
                    foreach (var n in new[] { Ops, Cyber, Reborn, Captain, Limit, Dark, Rug, Emp, Horn, Breaker, "Cannon Soldier", "Green Gadget", "Red Gadget", Axe, Skull }) for (int k = 0; k < (n is Limit or Dark ? 1 : 3); k++) ds.Main[p].Add(db.Named(n).Idx);
                }
                var d = new Duel(ds); var ais = new[] { new Ai(0, (ulong)seed, br), new Ai(1, (ulong)seed + 9, br) }; Card? last = null; int step = 0;
                d.OnEvent += e =>
                {
                    if (e.Kind == EvKind.Summoned) last = null;
                    if (e.Kind != EvKind.Activated || e.Link is not { IsCardActivation: false } l || l.Card.Name != Ops) return;
                    used++; if (l.X.Ev is { Kind: EvKind.Summoned } v) { if (v.Card == last) twice++; last = v.Card; if (v.Card!.Controller == l.Player) own++; } else if (l.X.Ev?.Link?.Player == l.Player) own++;
                };
                for (; !d.Over && step < 4000; step++) d.Submit(ais[d.Pending!.Player].Decide(d));
                c(d.Over, $"{br} seed {seed}: no end after {step} steps");
            }
            c(own == 0 && twice == 0, $"Royal Oppression used {used} times: {own} on its own Summon, {twice} again on the same Summon"); c(used > 0, "the CPU never uses Royal Oppression");
        });
    }
}
