namespace PoC.Engine;

// 3.0 expansion, test groups 37-40: hand / discard, attack / battle control, other Spells/Traps, continuous rules.
public static partial class Scripts
{
    static async Flow ShuffleHandDraw(Ctx x, int p)
    {
        var pl = x.D.P(p); int n = pl.Hand.Count;
        foreach (var c in pl.Hand.ToList()) await x.D.ToDeck(c, top: true);
        x.D.Shuffle(p);
        if (n > 0) await x.D.Draw(p, n);
    }

    static async Flow ArrangeTop3(Ctx x)
    {
        var top = x.My.Deck.Take(3).ToList();
        if (top.Count < 2) return;
        x.D.Reveal(x.Me, top);
        var order = new List<Card>();
        while (top.Count > 0) { var c = top.Count == 1 ? top[0] : await x.Pick(top, $"Which card goes {(order.Count == 0 ? "on top" : "next")}?"); if (c == null) break; order.Add(c); top.Remove(c); }
        order.AddRange(top);
        foreach (var c in order) x.My.Deck.Remove(c);
        x.My.Deck.InsertRange(0, order);
    }

    static void CardsPX14(CardDb db)
    {
        string[] names = db.ByIdx.Values.Select(c => c.Name).Where(n => n.Length > 0).Distinct().OrderBy(n => n).ToArray();

        // ---------------------------------------------------------------- 37 hand / discard
        Spell("Ominous Fortunetelling", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind != EvKind.Standby || e.Player != x.Me || !x.Self.OnField || !x.Self.FaceUp || x.Their.Hand.Count == 0 || !Hopt(x) || !await x.Ask("Ominous Fortunetelling: call a random card's type?")) return;
            UseHopt(x);
            int call = await x.D.ChooseText(x.Me, "Call its type", new[] { "Monster", "Spell", "Trap" }, x.Self);
            if (x.Their.Hand.Count == 0) return;
            var c = x.Their.Hand[x.D.Rng.Int(x.Their.Hand.Count)];   // drawn after the call, like Ordeal of a Traveler (2026-12-17 review: the CPU saw it)
            x.D.Reveal(x.Me, c);
            if ((c.Data.IsMonster ? 0 : c.Data.IsSpell ? 1 : 2) == call) await x.D.Damage(x.Opp, 700, x.Self);
        };
        Spell("The Secret of the Bandit", async x =>
        {
            if (await x.Pick(x.D.FaceUpMonsters, "Select which monster?") is not { } m) return;
            int opp = x.Opp, turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e => { if (e.Kind == EvKind.BattleDamage && e.Card == m && e.Player == opp && d.P(opp).Hand.Count > 0) await d.Discard(opp, new[] { d.P(opp).Hand[d.Rng.Int(d.P(opp).Hand.Count)] }, x.Self, random: true); });
        }, x => x.D.Phase == Phase.Main1 && x.D.FaceUpMonsters.Any());
        {
            var s = Spell("Pharaoh's Treasure", async x =>
            {
                x.Self.Vars["stay"] = 1;
                await x.D.ToDeck(x.Self, top: true, shuffle: true);
                x.D.Flags[$"pharaoh{x.Self.Uid}"] = 1;
            });
            s.On = async (x, e) =>
            {
                if (e.Kind == EvKind.Drew && e.Cards?.Contains(x.Self) == true && x.D.Flags.GetValueOrDefault($"pharaoh{x.Self.Uid}") == 1)
                {
                    x.D.Flags.Remove($"pharaoh{x.Self.Uid}");
                    x.D.Reveal(x.Opp, x.Self);
                    await x.D.ToGrave(x.Self, x.Self);
                    if (await x.Pick(x.Targetable(x.My.Grave.Where(c => c != x.Self)), "Pharaoh's Treasure: add which card from your GY to your hand?") is { } c) await x.D.ToHand(c, x.Self);
                }
            };
        }
        Spell("Curse of Aging", async x => { foreach (var m in x.OppMonsters().FaceUp()) x.D.Boost(m, -500, -500); },
            x => x.My.Hand.Any(c => c != x.Self), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Disturbance Strategy", x => ShuffleHandDraw(x, x.Opp), x => x.Their.Hand.Count > 0);
        Spell("Trap Dustshoot", async x =>
        {
            x.D.Reveal(x.Me, x.Their.Hand);
            if (await x.Pick(x.Their.Hand.Where(c => c.Data.IsMonster), "Return which Monster Card to the Deck?") is { } c) { await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Opp); }
        }, x => x.Their.Hand.Count >= 4);
        Spell("Fiend's Hand Mirror", async x =>
        {
            var l = x.Ev!.Link!; var old = l.X.T[0];
            if (await x.Pick(x.AllSpells().Where(c => c != old && c != l.Card), "Move the target to which Spell/Trap?") is { } t) { l.X.T.Clear(); l.X.T.Add(t); }
        }, x => OppActivated(x, l => l.Card.Data.IsSpell && l.X.T.Count == 1 && l.X.T[0].Loc is Loc.Spell or Loc.Field) && x.AllSpells().Count() >= 3);
        Spell("Light of Judgment", async x =>
        {
            if (await x.D.ChooseText(x.Me, "Light of Judgment", new[] { "Look at their hand and discard 1", "Send 1 card they control to the GY" }, x.Self) == 0)
            {
                x.D.Reveal(x.Me, x.Their.Hand);
                if (await x.Pick(x.Their.Hand, "Discard which card?") is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
            }
            else if (await x.Pick(x.Their.FieldCards, "Send which card to the GY?") is { } c) await x.D.ToGrave(c, x.Self);
        }, x => x.D.CountActive("The Sanctuary in the Sky") > 0 && x.My.Hand.Any(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT"),
        async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c.Data.IsMonster && c.Data.Attribute == "LIGHT"), 1, 1, "Discard 1 LIGHT monster"), x.Self));
        Spell("Mind Wipe", x => ShuffleHandDraw(x, x.Opp), x => x.Their.Hand.Count is > 0 and <= 3);
        Spell("Mind Crush", async x =>
        {
            string n = names[x.N];
            var hits = x.Their.Hand.Where(c => c.Name == n).ToList();
            x.D.Reveal(x.Me, x.Their.Hand);
            if (hits.Count > 0) await x.D.Discard(x.Opp, hits, x.Self);
            else await RandomDiscard(x, x.Me);
        }).Cost = async x => x.N = await x.D.ChooseText(x.Me, "Mind Crush: declare a card name", names, x.Self);
        Spell("Back to Square One", async x => { if (x.T0 is { Loc: Loc.Monster } t) await x.D.ToDeck(t, top: true); },
            x => x.My.Hand.Any(c => c != x.Self) && x.Targetable(x.AllMonsters()).Any(),
            async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self); await x.Target(x.AllMonsters(), "Put which monster on top of the Deck?"); });
        Spell("Mind Haxorz", async x => { x.D.Reveal(x.Me, x.Their.Hand.Concat(x.Their.FieldCards.Where(c => !c.FaceUp))); }, x => x.My.Lp > 500, async x => x.D.Pay(x.Me, 500, x.Self));
        Spell("Phoenix Wing Wind Blast", async x => { if (x.T0 is { OnField: true } t) await x.D.ToDeck(t, top: true); },
            x => x.My.Hand.Any(c => c != x.Self) && x.Targetable(x.Their.FieldCards).Any(),
            async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self); await x.Target(x.Their.FieldCards, "Put which card on top of the Deck?"); });
        Spell("Forced Ceasefire", async x => { int turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && c.Data.IsTrap); },
            x => x.My.Hand.Any(c => c != x.Self), async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self));
        Spell("Pikeru's Second Sight", async x =>
        {
            int opp = x.Opp, me = x.Me, until = x.D.TurnPlayer == x.Opp ? x.D.Turn + 2 : x.D.Turn + 3; var d = x.D;
            d.Watch(until, async e => { if (e.Kind == EvKind.Drew && e.Player == opp && e.Cards != null) d.Reveal(me, e.Cards); });
        });
        Spell("Pot of Generosity", async x => { foreach (var c in await x.PickN(x.My.Hand.Where(c => c != x.Self), 2, 2, "Return 2 cards to your Deck")) await x.D.ToDeck(c, top: true); x.D.Shuffle(x.Me); },
            x => x.My.Hand.Count(c => c != x.Self) >= 2);
        Spell("Rising Energy", async x => { if (x.T0 is { Loc: Loc.Monster, FaceUp: true } t) x.D.Boost(t, 1500); },
            x => x.My.Hand.Any(c => c != x.Self) && x.Targetable(x.D.FaceUpMonsters).Any(),
            async x => { await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 1, 1, "Discard 1 card"), x.Self); await x.Target(x.D.FaceUpMonsters, "+1500 ATK to which monster?"); });
        Spell("Dark Deal", async x =>
        {
            var l = x.Ev!.Link!;
            l.S = new Script { Name = l.Card.Name, KonamiId = l.Card.Data.KonamiId, Run = async y => { var opp = 1 - y.Self.Controller; if (y.D.P(opp).Hand.Count > 0) await y.D.Discard(opp, new[] { y.D.P(opp).Hand[y.D.Rng.Int(y.D.P(opp).Hand.Count)] }, y.Self, random: true); } };
        }, x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell && l.Card.Data.Is("Normal")) && x.My.Lp > 1000, async x => x.D.Pay(x.Me, 1000, x.Self));
        Spell("Yu-Jo Friendship", async x =>
        {
            bool unity = x.My.Hand.Any(c => c.Name == "Unity") && await x.Ask("Show Unity so your opponent must accept?");
            if (unity) x.D.Reveal(x.Opp, x.My.Hand.First(c => c.Name == "Unity"));
            if (!unity && !await x.D.YesNo(x.Opp, "Yu-Jo Friendship: accept the handshake (both LP become half the total)?", x.Self)) return;
            int half = (x.My.Lp + x.Their.Lp) / 2;
            int dm = x.My.Lp - half, dt = x.Their.Lp - half;
            if (dm > 0) x.D.Pay(x.Me, dm, x.Self); else if (dm < 0) await x.D.Gain(x.Me, -dm, x.Self);
            if (dt > 0) x.D.Pay(x.Opp, dt, x.Self); else if (dt < 0) await x.D.Gain(x.Opp, -dt, x.Self);
        });
        {
            var s = Spell("Degenerate Circuit", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || !x.Self.FaceUp) return;
                if (e.Kind == EvKind.Standby && e.Player == x.Me) { if (x.My.Lp < 500) await x.D.Destroy(x.Self, x.Self); else x.D.Pay(x.Me, 500, x.Self); }
                if (e.Kind == EvKind.ToHand && e.From == Loc.Monster && e.Card is { Loc: Loc.Hand } m && m.Data.IsMonster) await x.D.Banish(m, x.Self);
            };
            s.Note = "A monster returned to the hand is banished right after it gets there.";
        }
        Spell("Terrible Deal", async x => await RandomDiscard(x, x.Opp), x => OppActivated(x, l => l.IsCardActivation && l.Card.Data.IsSpell) && x.My.Lp > 1000, async x => x.D.Pay(x.Me, 1000, x.Self));
        Spell("Recurring Nightmare", async x => { foreach (var c in x.T.Where(c => c.Loc == Loc.Grave)) await x.D.ToHand(c, x.Self); },
            x => x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Def == 0)).Count() >= 2,
            async x => await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Def == 0), "Add which 2 DARK monsters?", 2));
        Spell("Introduction to Gallantry", async x => await RandomDiscard(x, x.Opp), x => x.Their.Hand.Count >= 5);
        Spell("Hard-sellin' Goblin", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card?.Controller == x.Me && x.Self.OnField && x.Self.FaceUp && x.Their.Spells.Any(c => c != null)
                && await x.Pick(x.Their.Spells.Where(c => c != null).Cast<Card>(), "Return which Spell/Trap to the hand?") is { } c) await x.D.ToHand(c, x.Self);
        };
        Spell("Secrets of the Gallant", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.Data.IsNormalMonster), "Select which Normal Monster?") is not { } m) return;
            int opp = x.Opp, turn = x.D.Turn; var d = x.D;
            d.Watch(turn, async e => { if (e.Kind == EvKind.BattleDamage && e.Card == m && e.Player == opp) for (int i = 0; i < 2 && d.P(opp).Hand.Count > 0; i++) await d.Discard(opp, new[] { d.P(opp).Hand[d.Rng.Int(d.P(opp).Hand.Count)] }, x.Self, random: true); });
        }, x => x.MyMonsters().Any(m => m.Data.IsNormalMonster));
        Spell("Super Double Summon", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0), "Gemini Summon which monster?") is not { } m) return;
            m.Vars["gemini"] = 1; x.D.Flags[$"geminion{m.Uid}"] = 1; x.D.Seq++;
            x.D.Later(x.D.Turn, Phase.End, async () => { if (m.Loc == Loc.Monster) await x.D.ToHand(m, x.Self); });
        }, x => x.MyMonsters().Any(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0));
        Spell("Hand Destruction", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp })
            { var pl = x.D.P(p); var l = pl.Hand.Where(c => c != x.Self).ToList(); if (l.Count > 0) foreach (var c in await x.D.Pick(p, l, Math.Min(2, l.Count), Math.Min(2, l.Count), "Send 2 cards from your hand to the GY", x.Self)) await x.D.ToGrave(c, x.Self); }
            await x.D.Draw(x.Me, 2); await x.D.Draw(x.Opp, 2);
        }, x => x.My.Hand.Count(c => c != x.Self) >= 2 && x.Their.Hand.Count >= 2);
        Spell("Drastic Drop Off", async x =>
        {
            var l = (x.Ev!.Cards ?? (x.Ev.Card != null ? new() { x.Ev.Card } : new())).Where(c => c.Loc == Loc.Hand).ToList();
            if (l.Count > 0 && await x.D.PickOne(x.Opp, l, "Drastic Drop Off: discard 1 of the cards you added", x.Self) is { } c) await x.D.Discard(x.Opp, new[] { c }, x.Self);
        }, x => x.Ev is { Kind: EvKind.Drew or EvKind.ToHand } e && (e.Player == x.Opp || e.Card?.Owner == x.Opp) && (e.Kind == EvKind.Drew || e.From == Loc.Deck));
        Spell("Fine", async x => await x.D.Discard(x.Me, await x.PickN(x.My.Hand.Where(c => c != x.Self), 2, 2, "Discard 2 cards"), x.Self), x => x.My.Hand.Count(c => c != x.Self) >= 2);
        Spell("Dark Eruption", async x => { if (x.T0 is { Loc: Loc.Grave } t) await x.D.ToHand(t, x.Self); },
            x => x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Atk <= 1500)).Any(),
            async x => await x.Target(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Attribute == "DARK" && c.Data.Atk <= 1500), "Add which DARK monster?"));

        // ---------------------------------------------------------------- 38 attack / battle control
        Spell("A Feint Plan", async x => { int turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.BeAttacked && c != null && !c.FaceUp); });
        Spell("Bark of Dark Ruler", async x =>
        {
            var foe = x.D.Attacker is { } a && a.Controller == x.Opp ? a : x.D.AttackTarget;
            if (foe == null || foe.Loc != Loc.Monster) return;
            int max = (x.My.Lp - 1) / 100;
            if (max <= 0) return;
            var steps = Enumerable.Range(1, Math.Min(max, 40)).Select(i => i * 100).ToList();
            int pay = steps[await x.D.ChooseText(x.Me, "Pay how much LP?", steps.Select(v => v.ToString()).ToList(), x.Self)];
            x.D.Pay(x.Me, pay, x.Self);
            x.D.Boost(foe, -pay, -pay);
        }, x => x.D.InDamageStep && new[] { x.D.Attacker, x.D.AttackTarget }.Any(m => m != null && m.Controller == x.Me && x.IsRace(m, "Fiend")) && x.My.Lp > 100);
        Spell("Banner of Courage", async x => { x.Self.Vars["stay"] = 1; }).Stats = (x, c, st) => { if (c.Controller == x.Me && x.D.TurnPlayer == x.Me && x.D.Phase == Phase.Battle && x.Self.OnField && x.Self.FaceUp) st.Add(200, 0); };
        Spell("Secret Pass to the Treasures", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && x.Atk(m) <= 1000), "Which monster attacks directly this turn?") is { } m) m.Vars["direct"] = x.D.Turn;
        }, x => x.MyMonsters().Any(m => m.FaceUp && x.Atk(m) <= 1000));
        Spell("Thunder of Ruler", async x => x.D.TurnFlags.Add("nobattle"), x => x.D.Phase == Phase.Standby && x.D.TurnPlayer == x.Opp);
        Spell("Frozen Soul", async x =>
        {
            int opp = x.Opp; var d = x.D; int from = d.Turn;
            d.Watch(from + 2, async e => { if (e.Kind == EvKind.MainStart && d.TurnPlayer == opp && d.Flags.GetValueOrDefault($"frozen{opp}") == 0) { d.Flags[$"frozen{opp}"] = 1; d.TurnFlags.Add("nobattle"); } });
            d.Flags[$"frozen{opp}"] = 0;
        }, x => x.Their.Lp - x.My.Lp >= 2000);
        Spell("Checkmate", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && NameOf(m) == "Terrorking Archfiend"), "Which Terrorking Archfiend attacks directly?") is { } m) m.Vars["direct"] = x.D.Turn;
        }, x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Terrorking Archfiend") && x.D.Tributable(x.Me).Any(m => m.In("Archfiend")),
        async x => { if (await x.Pick(x.D.Tributable(x.Me).Where(m => m.In("Archfiend")), "Tribute which Archfiend?") is { } t) await x.D.Tribute(t, x.Self); });
        Spell("Robbin' Zombie", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.BattleDamage && e.Player == x.Opp && e.Card?.Controller == x.Me && x.Self.OnField && x.Self.FaceUp) foreach (var c in x.Their.Deck.Take(1).ToList()) await x.D.ToGrave(c, x.Self);
        };
        Spell("Delta Attacker", async x =>
        {
            var g = x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && !m.IsToken).GroupBy(m => m.Name).First(g => g.Count() >= 3);
            foreach (var m in g) m.Vars["direct"] = x.D.Turn;
        }, x => x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster && !m.IsToken).GroupBy(m => m.Name).Any(g => g.Count() >= 3));
        {
            var s = Spell("Wall of Revealing Light", async x => { x.Self.Vars["stay"] = 1; x.Self.Vars["wall"] = x.N; });
            s.Cost = async x =>
            {
                int max = (x.My.Lp - 1) / 1000;
                var steps = Enumerable.Range(1, Math.Max(1, max)).Select(i => i * 1000).ToList();
                x.N = steps[await x.D.ChooseText(x.Me, "Pay how much LP?", steps.Select(v => v.ToString()).ToList(), x.Self)];
                x.D.Pay(x.Me, x.N, x.Self);
            };
            s.Can = x => x.My.Lp > 1000;
            s.Forbid = (x, q, c) => q == Q.Attack && x.Self.OnField && x.Self.FaceUp && c != null && c.Controller == x.Opp && x.Atk(c) <= x.Self.Var("wall");
        }
        Spell("Absolute End", async x =>
        {
            int turn = x.D.Turn, opp = x.Opp;
            x.D.LingerAllow(turn, (q, c, p) => q == Q.DirectAttack && c != null && c.Controller == opp);
            var d = x.D;
            d.Watch(turn, async e => { if (e.Kind == EvKind.AttackDeclared && e.Card?.Controller == opp && e.Other != null) d.AttackTarget = null; });
        }, x => x.D.TurnPlayer == x.Opp);
        Spell("Astral Barrier", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.AttackDeclared && e.Player == x.Opp && e.Other is { } t && t.Controller == x.Me && x.Self.OnField && x.Self.FaceUp && await x.Ask("Astral Barrier: make it a direct attack?")) x.D.AttackTarget = null;
        };
        Spell("Covering Fire", async x =>
        {
            if (x.D.AttackTarget is not { } d || await x.Pick(x.MyMonsters().Where(m => m != d && m.FaceUp), "Add which monster's ATK?") is not { } t) return;
            x.D.Boost(d, x.Atk(t));
            var dd = x.D; int turn = dd.Turn;
            dd.Watch(turn, async e => { if (e.Kind == EvKind.AfterDamage && e.Other == d && d.Loc == Loc.Monster) dd.Boost(d, -x.Atk(t)); });
        }, x => x.D.InDamageStep && x.D.Attacker?.Controller == x.Opp && x.D.AttackTarget is { } d && d.Controller == x.Me && x.MyMonsters().Any(m => m != d && m.FaceUp));
        Spell("Dimension Wall", async x => x.D.BattleFlags.Add($"reflect{x.Me}"), AttackOnMe);
        Spell("Flashbang", async x => { x.D.TurnFlags.Add("toend"); x.D.TurnFlags.Add("endbattle"); },
            x => x.Ev is { Kind: EvKind.AfterDamage, Card: { } a, Other: null } && a.Controller == x.Opp);
        S("Otherworld - The \"A\" Zone").CalcAtk = (x, c, vs, atk) => vs != null && c.Controller == x.Opp && vs.Controller == x.Me && NameOf(vs).Contains("Alien") && x.Self.Loc == Loc.Field ? atk - 300 : atk;
        S("Otherworld - The \"A\" Zone").CalcDef = (x, c, vs, def) => vs != null && c.Controller == x.Opp && vs.Controller == x.Me && NameOf(vs).Contains("Alien") && x.Self.Loc == Loc.Field ? def - 300 : def;
        Spell("An Unfortunate Report", async x =>
        {
            int opp = x.Opp; var d = x.D;
            d.Watch(d.Turn + 2, async e => { if (e.Kind == EvKind.BattleEnd && d.TurnPlayer == opp && d.Flags.GetValueOrDefault($"report{opp}") == 0) { d.Flags[$"report{opp}"] = 1; foreach (var m in d.P(opp).MonstersOnField) m.Attacks = 0; } });
            d.Flags[$"report{opp}"] = 0;
        }).Note = "Played as: after their next Battle Phase, their monsters can attack again (a second round of attacks).";
        Spell("Terra Firma Gravity", async x =>
        {
            int opp = x.Opp, turn = x.D.Turn; var d = x.D;
            d.Linger(turn, (q, c, p) => q == Q.BeAttacked && c != null && c.Controller != opp && NameOf(c) != "Elemental HERO Terra Firma" && d.Attacker is { } a && d.Level(a) <= 4
                && d.P(1 - opp).MonstersOnField.Any(m => m.FaceUp && NameOf(m) == "Elemental HERO Terra Firma"));
        }, x => x.D.TurnPlayer == x.Opp && x.D.Phase == Phase.Battle && x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Elemental HERO Terra Firma"));

        // ---------------------------------------------------------------- 39 other Spells/Traps
        Spell("Pyramid Energy", async x =>
        {
            bool atk = await x.D.ChooseText(x.Me, "Pyramid Energy", new[] { "+200 ATK", "+500 DEF" }, x.Self) == 0;
            foreach (var m in x.MyMonsters().FaceUp()) x.D.Boost(m, atk ? 200 : 0, atk ? 0 : 500);
        });
        Spell("Barrel Behind the Door", async x =>
        {
            int me = x.Me, turn = x.D.Turn; var d = x.D; var l = x.Ev!.Link!;
            d.Flags[$"barrel{me}"] = 1;
            d.Linger(turn, (q, c, p) => q == Q.TakeEffectDamage && p == me && d.Flags.GetValueOrDefault($"barrel{me}") == 1);
            d.Watch(turn, async e => { if (e.Kind == EvKind.Resolved && e.Link == l) d.Flags[$"barrel{me}"] = 0; });
        }, x => OppActivated(x, l => BurnsMe(x, l))).Note = "Your damage is negated; sending it back to the opponent is not applied yet.";
        Spell("D. Tribe", async x => { foreach (var m in x.MyMonsters()) m.Vars["dtribe"] = x.D.Turn; x.D.Seq++; });
        S("D. Tribe").AlwaysActive = true;
        S("D. Tribe").Base = (x, c, st) => { if (c.Var("dtribe") == x.D.Turn) st.Race = "Dragon"; };
        {
            var s = Spell("Narrow Pass", async x => { x.Self.Vars["stay"] = 1; foreach (var p in new[] { 0, 1 }) x.D.Flags[$"narrow{x.Self.Uid}:{p}"] = 0; },
                x => x.MyMonsters().Count() <= 2 && x.OppMonsters().Count() <= 2);
            s.On = async (x, e) => { if (e.Kind == EvKind.Summoned && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute && x.Self.OnField && e.Card is { } m) x.D.Flags[$"narrow{x.Self.Uid}:{m.Controller}"] = x.D.Flags.GetValueOrDefault($"narrow{x.Self.Uid}:{m.Controller}") + 1; };
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SetMonster && x.Self.OnField && x.Self.FaceUp && x.D.Flags.GetValueOrDefault($"narrow{x.Self.Uid}:{c?.Controller ?? x.D.QueryPlayer}") >= 2;
        }
        Spell("Dark Snake Syndrome", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind != EvKind.Standby || e.Player != x.Me || !x.Self.OnField || !x.Self.FaceUp) return;
            int dmg = 200 << Math.Min(x.Self.Var("snake"), 12);
            x.Self.Vars["snake"] = x.Self.Var("snake") + 1;
            await x.D.Damage(x.Me, dmg, x.Self); await x.D.Damage(x.Opp, dmg, x.Self);
        };
        {
            var s = Spell("Card Shuffle", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.D.TurnPlayer == x.Me && Hopt(x) && x.My.Lp > 300;
            s.IgnRun = async x => { UseHopt(x); x.D.Pay(x.Me, 300, x.Self); x.D.Shuffle(await x.D.ChooseText(x.Me, "Shuffle which Deck?", new[] { "Yours", "Your opponent's" }, x.Self) == 0 ? x.Me : x.Opp); };
        }
        Spell("Remove Brainwashing", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (x.Self.OnField && x.Self.FaceUp) foreach (var m in x.AllMonsters().Where(m => m.Controller != m.Owner).ToList()) await x.D.TakeControl(m, m.Owner);
        };
        Spell("Adhesion Trap Hole", async x =>
        {
            if (x.Ev?.Card is not { Loc: Loc.Monster } m) return;
            m.Vars["baseatk"] = Math.Max(0, (m.AsMonster ?? m.Data).Atk) / 2 + 1; m.Vars["baseatkturn"] = int.MaxValue; x.D.Seq++;
        }, x => OppSummoned(x) && x.Ev!.Card!.FaceUp);
        Spell("Spellbook Organization", ArrangeTop3, x => x.My.Deck.Count >= 2);
        Spell("Fruits of Kozaky's Studies", ArrangeTop3, x => x.My.Deck.Count >= 2);
        {
            var s = Spell("Mass Driver", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.D.Tributable(x.Me).Any();
            s.IgnRun = async x => { if (await x.Pick(x.D.Tributable(x.Me), "Tribute which monster?") is { } t) { await x.D.Tribute(t, x.Self); await x.D.Damage(x.Opp, 400, x.Self); } };
        }
        Spell("Final Countdown", async x =>
        {
            int me = x.Me, end = x.D.Turn + 19; var d = x.D;
            d.Later(end, Phase.End, async () => { throw new DuelOver(me, "Final Countdown"); });
        }, x => x.My.Lp > 2000, async x => x.D.Pay(x.Me, 2000, x.Self));
        Spell("Non-Spellcasting Area", async x => { x.Self.Vars["stay"] = 1; }).Forbid = (x, q, c) => q == Q.AffectedBySpell && x.Self.OnField && x.Self.FaceUp && c != null && c.Loc == Loc.Monster && c.FaceUp && !c.Data.IsEffect && x.D.Targeter != x.Self;
        {
            var s = Spell("Spatial Collapse", async x => { x.Self.Vars["stay"] = 1; }, x => x.My.FieldCards.Count() <= 5 && x.Their.FieldCards.Count() <= 5);
            s.Forbid = (x, q, c) => x.Self.OnField && x.Self.FaceUp && q is Q.NormalSummon or Q.SetMonster or Q.SpecialSummon or Q.SetSpell or Q.Activate && c != null && c.Loc is Loc.Hand or Loc.Deck or Loc.Grave or Loc.Extra
                && x.D.P(c.Controller).FieldCards.Count() >= 5;
        }
        {
            var s = Spell("DNA Transplant", async x => { x.Self.Vars["stay"] = 1; x.Self.Vars["dna"] = x.N + 1; });
            s.Cost = async x => x.N = await x.D.ChooseText(x.Me, "Declare an Attribute", Attrs, x.Self);
            s.Base = (x, c, st) => { if (x.Self.OnField && x.Self.FaceUp && x.Self.Var("dna") > 0 && c.Loc == Loc.Monster && c.FaceUp) st.Attr = Attrs[x.Self.Var("dna") - 1]; };
        }
        Spell("Jade Insect Whistle", async x =>
        {
            if (await x.D.PickOne(x.Opp, x.Their.Deck.Where(c => c.Data.IsMonster && c.Data.Race == "Insect"), "Jade Insect Whistle: put which Insect on top of your Deck?", x.Self) is { } c) { x.D.Shuffle(x.Opp); ToTop(x.Their, c); }
        }, x => x.Their.Deck.Any(c => c.Data.IsMonster && c.Data.Race == "Insect"));
        Spell("Curse of Darkness", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Resolved && e.Link is { IsCardActivation: true } l && l.Card.Data.IsSpell && x.Self.OnField && x.Self.FaceUp) await x.D.Damage(l.Player, 1000, x.Self);
        };
        Spell("Yellow Luster Shield", async x => { x.Self.Vars["stay"] = 1; }).Stats = (x, c, st) => { if (c.Controller == x.Me && x.Self.OnField && x.Self.FaceUp) st.Add(0, 300); };
        Spell("Dora of Fate", async x =>
        {
            if (await x.Pick(x.OppMonsters().FaceUp(), "Select which opponent's monster?") is not { } m) return;
            int lv = x.D.Level(m), me = x.Me, next = x.D.Turn + 1; var d = x.D;
            d.Watch(next, async e => { if (e.Kind == EvKind.Summoned && d.Turn == next && e.Card?.Controller == me && (SummonKind)e.Arg is SummonKind.Normal or SummonKind.Tribute && d.Level(e.Card) == lv - 1) await d.Damage(1 - me, 500 * lv, x.Self); });
        }, x => x.D.TurnPlayer == x.Opp && x.OppMonsters().Any(m => m.FaceUp));
        Spell("Solar Ray", async x => await x.D.Damage(x.Opp, 600 * x.MyMonsters().Count(m => m.FaceUp && x.IsAttr(m, "LIGHT")), x.Self), x => x.MyMonsters().Any(m => m.FaceUp && x.IsAttr(m, "LIGHT")));
        Spell("Goblin Thief", async x => { await x.D.Damage(x.Opp, 500, x.Self); await x.D.Gain(x.Me, 500, x.Self); });
        {
            var s = Spell("Greed", async x => { x.Self.Vars["stay"] = 1; });
            s.On = async (x, e) =>
            {
                if (!x.Self.OnField || !x.Self.FaceUp) return;
                if (e.Kind == EvKind.Drew && e.Arg != 1) x.D.Flags[$"greed{e.Player}:{x.D.Turn}"] = x.D.Flags.GetValueOrDefault($"greed{e.Player}:{x.D.Turn}") + e.Amount;
                if (e.Kind == EvKind.EndPhase) foreach (var p in new[] { 0, 1 }) if (x.D.Flags.GetValueOrDefault($"greed{p}:{x.D.Turn}") is > 0 and var n) { x.D.Flags.Remove($"greed{p}:{x.D.Turn}"); await x.D.Damage(p, 500 * n, x.Self); }
            };
        }
        Spell("Life Equalizer", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp }) { int d = x.D.P(p).Lp - 3000; if (d > 0) x.D.Pay(p, d, x.Self); else if (d < 0) await x.D.Gain(p, -d, x.Self); }
        }, x => Math.Abs(x.My.Lp - x.Their.Lp) >= 8000);
        Spell("Unity", async x =>
        {
            if (await x.Pick(x.MyMonsters(), "Select which monster?") is not { } m) return;
            int sum = x.MyMonsters().Where(c => c.FaceUp).Sum(c => Math.Max(0, (c.AsMonster ?? c.Data).Def));
            m.Vars["basedef"] = sum + 1; m.Vars["basedefturn"] = x.D.Turn; x.D.Seq++;
        }, x => x.MyMonsters().Any());
        Spell("Power Capsule", async x =>
        {
            if (await x.Pick(x.MyMonsters().Where(m => m.FaceUp && NameOf(m) == "Victory Viper XX03"), "Select which Victory Viper XX03?") is not { } v) return;
            var opts = new List<string> { "It gains 400 ATK" };
            if (x.Targetable(x.AllSpells().Where(c => c.FaceUp && c != x.Self)).Any()) opts.Add("Destroy a face-up Spell/Trap");
            if (x.D.FreeMonsterZones(x.Me) > 0) opts.Add("Special Summon an Option Token");
            var k = opts[await x.D.ChooseText(x.Me, "Power Capsule", opts, x.Self)];
            if (k.StartsWith("It")) Gain(x.D, v, 400);
            else if (k.StartsWith("Destroy")) { if (await x.Pick(x.Targetable(x.AllSpells().Where(c => c.FaceUp && c != x.Self)), "Destroy which?") is { } t) await x.D.Destroy(t, x.Self); }
            else
            {
                var tok = x.D.MakeToken("Option Token", x.Me, x.Atk(v), x.Def(v), x.D.Attr(v), x.D.Race(v), x.D.Level(v));
                await x.D.SpecialSummon(tok, x.Me, false, by: x.Self);
                x.D.Watch(int.MaxValue, async ev => { if (ev.Kind == EvKind.LeftField && ev.Card == v && tok.Loc == Loc.Monster) await x.D.Destroy(tok, x.Self); });
            }
        }, x => x.MyMonsters().Any(m => m.FaceUp && NameOf(m) == "Victory Viper XX03"));
        Spell("Counter Cleaner", async x => { foreach (var c in x.D.FieldCards) foreach (var k in c.Vars.Keys.Where(k => k.StartsWith("ctr:")).ToList()) c.Vars[k] = 0; x.D.Seq++; }, x => x.My.Lp > 500, async x => x.D.Pay(x.Me, 500, x.Self));
        {
            var s = Spell("Senet Switch", async x => { x.Self.Vars["stay"] = 1; });
            s.IgnCan = x => x.D.Phase is Phase.Main1 or Phase.Main2 && Hopt(x) && x.MyMonsters().Any(m => new[] { m.Zone - 1, m.Zone + 1 }.Any(z => z is >= 0 and <= 4 && x.My.Monsters[z] == null));
            s.IgnRun = async x =>
            {
                UseHopt(x);
                if (await x.Pick(x.MyMonsters().Where(m => new[] { m.Zone - 1, m.Zone + 1 }.Any(z => z is >= 0 and <= 4 && x.My.Monsters[z] == null)), "Move which monster?") is not { } m) return;
                var free = new[] { m.Zone - 1, m.Zone + 1 }.Where(z => z is >= 0 and <= 4 && x.My.Monsters[z] == null).ToList();
                int to = free.Count == 1 ? free[0] : free[await x.D.ChooseText(x.Me, "Move to which zone?", free.Select(z => z < m.Zone ? "Left" : "Right").ToList(), x.Self)];
                x.My.Monsters[m.Zone] = null; x.My.Monsters[to] = m; m.Zone = to; x.D.Seq++;
            };
        }
        Spell("The Transmigration Prophecy", async x => { foreach (var c in x.T.Where(c => c.Loc == Loc.Grave)) { await x.D.ToDeck(c, top: true); x.D.Shuffle(c.Owner); } },
            x => x.Targetable(x.D.Players.SelectMany(p => p.Grave)).Count() >= 2, async x => await x.Target(x.D.Players.SelectMany(p => p.Grave), "Shuffle which 2 cards into the Deck?", 2));
        Spell("Gem Flash Energy", async x => { x.Self.Vars["stay"] = 1; }).On = async (x, e) =>
        {
            if (e.Kind == EvKind.Standby && e.Player == x.Me && x.Self.OnField && x.Self.FaceUp) await x.D.Damage(x.Opp, 300 * x.AllSpells().Count(c => c.FaceUp && c.Data.IsSpell && c.Data.Is("Continuous")), x.Self);
        };
        Spell("Gift Card", async x => await x.D.Gain(x.Opp, 3000, x.Self));
        Spell("Creature Seizure", async x =>
        {
            var a = await x.Pick(x.MyMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster), "Give which of your Normal Monsters?");
            var b = await x.D.PickOne(x.Opp, x.OppMonsters().Where(m => m.FaceUp && m.Data.IsNormalMonster), "Creature Seizure: give which of your Normal Monsters?", x.Self);
            if (a != null) await x.D.TakeControl(a, x.Opp);
            if (b != null) await x.D.TakeControl(b, x.Me);
        }, x => x.MyMonsters().Any(m => m.FaceUp && m.Data.IsNormalMonster) && x.OppMonsters().Any(m => m.FaceUp && m.Data.IsNormalMonster));
        Spell("Shield Spear", async x => { if (x.T0 is { Loc: Loc.Monster, FaceUp: true } t) x.D.Boost(t, 400, 400); },
            x => x.Targetable(x.D.FaceUpMonsters).Any(), async x => await x.Target(x.D.FaceUpMonsters, "Which monster gains 400 ATK/DEF?"));
        Spell("The Gift of Greed", async x => await x.D.Draw(x.Opp, 2));
        Spell("Unleash Your Power!", async x =>
        {
            var l = x.MyMonsters().Where(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0).ToList();
            foreach (var m in l) { m.Vars["gemini"] = 1; x.D.Flags[$"geminion{m.Uid}"] = 1; }
            x.D.Seq++;
            x.D.Later(x.D.Turn, Phase.End, async () => { foreach (var m in l.Where(m => m.Loc == Loc.Monster && m.FaceUp)) await x.D.SetFaceDown(m); });
        }, x => x.MyMonsters().Any(m => m.FaceUp && Get(m.Data)?.Gemini == true && m.Var("gemini") == 0));
        S("Acidic Downpour").Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && st.Attr == "EARTH") st.Add(-500, 400); };
        S("Wetlands").Stats = (x, c, st) => { if (x.Self.Loc == Loc.Field && x.Self.FaceUp && st.Attr == "WATER" && st.Race == "Aqua" && st.Level <= 2) st.Add(1200, 0); };
        Spell("Level Tuning", async x => { foreach (var m in x.MyMonsters().FaceUp()) { m.Vars["lvdown"] = 1; m.Vars["lvdownturn"] = x.D.Turn; } x.D.Seq++; }, x => x.MyMonsters().Any(m => m.FaceUp));

        // ---------------------------------------------------------------- 40 continuous rules
        {
            var s = Spell("Kaiser Colosseum", async x => { x.Self.Vars["stay"] = 1; });
            s.Forbid = (x, q, c) => q is Q.NormalSummon or Q.SetMonster or Q.SpecialSummon or Q.FlipSummon && x.Self.OnField && x.Self.FaceUp && c != null && c.Controller == x.Opp && c.Loc != Loc.Monster
                && x.MyMonsters().Any() && x.OppMonsters().Count() >= x.MyMonsters().Count();
        }
        Spell("Self-Destruct Button", async x => { x.D.Pay(x.Me, x.My.Lp, x.Self); x.D.Pay(x.Opp, x.Their.Lp, x.Self); }, x => x.Their.Lp - x.My.Lp >= 7000).Note = "Both players reach 0 LP: the duel is a draw.";
        {
            var s = Spell("Xing Zhen Hu", async x => { x.Self.Vars["stay"] = 1; Bind(x, x.T); },
                x => x.Targetable(x.AllSpells().Where(c => !c.FaceUp && c != x.Self)).Count() >= 2, async x => await x.Target(x.AllSpells().Where(c => !c.FaceUp && c != x.Self), "Select which 2 Set cards?", 2));
            s.Forbid = (x, q, c) => q == Q.Activate && x.Self.OnField && x.Self.FaceUp && c != null && Bound(x).Contains(c);
        }
        Spell("Linear Accelerator Cannon", async x =>
        {
            await x.D.Damage(x.Opp, x.N / 2, x.Self);
            int me = x.Me, turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && c.Data.IsSpell && c.Controller == me);
        }, x => x.D.Tributable(x.Me).Any(),
        async x => { if (await x.Pick(x.D.Tributable(x.Me), "Tribute which monster?") is { } t) { x.N = Math.Max(0, (t.AsMonster ?? t.Data).Atk); await x.D.Tribute(t, x.Self); } });
        Spell("Chain Summoning", async x => { x.My.ExtraSummons = Math.Max(x.My.ExtraSummons, 2); }, x => x.D.Chain.Count >= 2 && !HasSameNameInChain(x));
    }
}
