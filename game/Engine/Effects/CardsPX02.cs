namespace PoC.Engine;

// 3.0 expansion, test group "Flip effects" (lab game/labs/02-flip-effects.bat).
public static partial class Scripts
{
    /// Take control of `t` until the End Phase of this turn (Change of Heart's way).
    internal static async Flow BorrowUntilEnd(Ctx x, Card t)
    {
        if (await x.D.TakeControl(t, x.Me))
            x.D.Later(x.D.Turn, Phase.End, async () => { if (t.Valid() && t.Controller == x.Me) await x.D.TakeControl(t, t.Owner); });
    }

    /// FLIP: take control of 1 monster of an Attribute while this card stays face-up (Eria / Hiita / Aussa / Wynn).
    internal static void Charmer(string name, string attr, bool faceUpOnly)
    {
        var s = Flip(name, async x =>
        {
            var l = x.OppMonsters().Where(m => (!faceUpOnly || m.FaceUp) && x.IsAttr(m, attr));
            var t = await x.Pick(faceUpOnly ? x.Targetable(l) : l, $"Take control of which {attr} monster?");
            if (t != null && await x.D.TakeControl(t, x.Me)) Tie(x, t);
        });
        var flip = s.On!;
        s.On = async (x, e) =>
        {
            await flip(x, e);
            if (TiedMonster(x) is { Loc: Loc.Monster } t && t.Controller == x.Me && !(x.Self.Loc == Loc.Monster && x.Self.FaceUp))
            { x.D.Flags.Remove($"tie{x.Self.Uid}"); await x.D.TakeControl(t, t.Owner); }
        };
    }

    /// Put a card of the Deck on top of it.
    internal static void ToTop(Player p, Card c) { p.Deck.Remove(c); p.Deck.Insert(0, c); }

    static bool IsFlipMonster(Card c) => c.Data.IsMonster && c.Data.Desc.Contains("FLIP:", StringComparison.Ordinal);

    static void CardsPX02(CardDb db)
    {
        Flip("Dragon Manipulator", async x =>
        {
            if (await x.Pick(x.OppMonsters().FaceUp().Where(m => x.IsRace(m, "Dragon")), "Take control of which Dragon?") is { } t) await BorrowUntilEnd(x, t);
        });

        Flip("Mysterious Guard", async x =>
        {
            bool warrior() => x.MyMonsters().FaceUp().Any(m => x.IsRace(m, "Warrior"));
            var first = await x.Pick(x.Targetable(x.D.FaceUpMonsters), "Return which monster to the top of the Deck?");
            if (first == null) return;
            Card? second = warrior() ? await x.Pick(x.Targetable(x.D.FaceUpMonsters.Where(m => m != first)), "Also return 1 monster to the hand?", optional: true) : null;
            if (first.Valid()) await x.D.ToDeck(first, top: true);
            if (second != null && second.Valid() && warrior()) await x.D.ToHand(second, x.Self);
        });

        Flip("Cobra Jar", async x =>
        {
            if (x.D.FreeMonsterZones(x.Me) == 0) return;
            var tok = x.D.MakeToken("Poisonous Snake Token", x.Me, 1200, 1200, "EARTH", "Reptile", 3);
            await x.D.SpecialSummon(tok, x.Me, await x.D.ChoosePosition(x.Me, tok), by: x.Self);
            int me = x.Me;
            x.D.Watch(int.MaxValue, async e => { if (e.Is(EvKind.Destroyed, tok) && e.Battle) await x.D.Damage(1 - me, 500, tok); });
        });

        Flip("Poison Mummy", async x => await x.D.Damage(x.Opp, 500, x.Self));

        // A card of a kind to the top of the Deck; with Necrovalley out, to the hand instead if you like.
        async Flow TopOrHand(Ctx x, Func<Card, bool> f, string what)
        {
            if (await x.Pick(x.My.Deck.Where(f), $"Choose 1 {what} from your Deck") is not { } c) return;
            if (x.D.CountActive("Necrovalley") > 0 && await x.Ask($"Necrovalley is out: add {c.Name} to your hand instead?")) { await x.D.ToHand(c, x.Self); x.D.Shuffle(x.Me); }
            else { x.D.Shuffle(x.Me); ToTop(x.My, c); }
        }
        Flip("A Cat of Ill Omen", x => TopOrHand(x, c => c.Data.IsTrap, "Trap"));
        Flip("An Owl of Luck", x => TopOrHand(x, c => c.Data.IsSpell && c.Data.Is("Field"), "Field Spell"));

        Flip("Jowls of Dark Demise", async x =>
        {
            if (await x.Pick(x.OppMonsters(), "Take control of which monster?") is not { } t) return;
            await BorrowUntilEnd(x, t);
            int turn = x.D.Turn;
            x.D.LingerAllow(turn, (q, c, p) => q == Q.DirectAttack && c == t);
        });

        Flip("Gravekeeper's Spy", x => x.Recruit(c => c.In("Gravekeeper's") && c.Data.Atk <= 1500, "Special Summon a Gravekeeper's with 1500 or less ATK"));

        Flip("Dimension Jar", async x =>
        {
            foreach (var p in new[] { x.Me, x.Opp })
            {
                var l = x.D.P(1 - p).Grave.Where(c => c.Data.IsMonster).ToList();
                if (l.Count == 0) continue;
                foreach (var c in await x.D.Pick(p, l, 0, 3, "Dimension Jar: banish up to 3 monsters from your opponent's Graveyard", x.Self)) await x.D.Banish(c, x.Self);
            }
        });

        Flip("Dark Cat with White Tail", async x =>
        {
            var theirs = x.OppMonsters().ToList();
            var take = theirs.Count <= 2 ? theirs : await x.PickN(theirs, 2, 2, "Return which 2 opponent's monsters to the hand?");
            var mine = x.MyMonsters().ToList();
            var own = mine.Count == 0 ? null : await x.Pick(mine, "Return which of your monsters to the hand?");
            foreach (var c in take.Concat(own != null ? new[] { own } : Array.Empty<Card>()).ToList()) if (c.Valid()) await x.D.ToHand(c, x.Self);
        });

        {
            var not = new[] { "Celtic Guardian", "Winged Dragon, Guardian of the Fortress #1", "Winged Dragon, Guardian of the Fortress #2", "Guardian of the Labyrinth", "The Reliable Guardian" };
            Flip("Arsenal Summoner", x => x.Search(c => c.Name.Contains("Guardian") && !not.Contains(c.Name), "Add a Guardian card to your hand", optional: true));
        }
        Flip("Iron Blacksmith Kotetsu", x => x.Search(c => c.Data.IsSpell && c.Data.Is("Equip"), "Add an Equip Spell to your hand", optional: true));

        Flip("Gale Lizard", async x => { if (await x.Pick(x.Targetable(x.OppMonsters()), "Return which monster to the hand?") is { } t) await x.D.ToHand(t, x.Self); });

        Flip("Crimson Ninja", async x =>
        {
            var l = x.Targetable(x.AllSpells().Where(c => c.Loc == Loc.Spell && (!c.FaceUp || c.Data.IsTrap)));
            if (await x.Pick(l, "Target which Trap (or Set card)?") is not { } t) return;
            if (!t.FaceUp) x.D.Reveal(x.Me, t);
            if (t.Data.IsTrap && t.Loc == Loc.Spell) await x.D.Destroy(t, x.Self);
        });

        Flip("Witch Doctor of Chaos", async x =>
        {
            if (await x.Pick(x.My.Grave.Concat(x.Their.Grave).Where(c => c.Data.IsMonster), "Banish which monster from a Graveyard?") is { } c) await x.D.Banish(c, x.Self);
        });

        {
            var s = Flip("Night Assailant", async x => { if (await x.Pick(x.Targetable(x.OppMonsters()), "Destroy which monster?") is { } t) await x.D.Destroy(t, x.Self); });
            var flip = s.On!;
            s.On = async (x, e) =>
            {
                await flip(x, e);
                if (e.Kind == EvKind.ToGrave && e.Card == x.Self && e.From == Loc.Hand)
                {
                    var l = x.Targetable(x.My.Grave.Where(c => IsFlipMonster(c) && c.Name != "Night Assailant"));
                    if (await x.Pick(l, "Night Assailant: return which Flip monster to your hand?", optional: true) is { } c) await x.D.ToHand(c, x.Self);
                }
            };
        }

        Flip("Sonic Jammer", async x => { int opp = x.Opp, turn = x.D.Turn; x.D.Linger(turn + 1, (q, c, p) => q == Q.Activate && c != null && c.Data.IsSpell && c.Controller == opp); });

        Flip("Desertapir", async x =>
        {
            if (await x.Pick(x.D.FaceUpMonsters.Where(m => m.Name != "Desertapir" && !m.IsToken), "Flip which monster face-down?") is { } t) await x.D.SetFaceDown(t);
        });

        Flip("Hade-Hane", async x => { foreach (var c in await x.PickN(x.AllMonsters(), 0, 3, "Return up to 3 monsters to the hand")) if (c.Valid()) await x.D.ToHand(c, x.Self); });

        Flip("Nobleman-Eater Bug", async x =>
        {
            var all = x.AllMonsters().ToList();
            var hit = all.Count <= 2 ? all : await x.PickN(all, 2, 2, "Destroy which 2 monsters?");
            await x.D.Destroy(hit, x.Self);
        });

        Flip("Rafflesia Seduction", async x => { if (await x.Pick(x.OppMonsters().FaceUp(), "Take control of which monster?") is { } t) await BorrowUntilEnd(x, t); });

        Charmer("Wynn the Wind Charmer", "WIND", false);
        Charmer("Aussa the Earth Charmer", "EARTH", false);
        Charmer("Hiita the Fire Charmer", "FIRE", true);

        Flip("White Ninja", async x => { if (await x.Pick(x.Targetable(x.AllMonsters().Where(m => m.Defense)), "Destroy which Defense Position monster?") is { } t) await x.D.Destroy(t, x.Self); });

        Flip("Guard Dog", async x => { int opp = x.Opp, turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.SpecialSummon && (c?.Controller ?? p) == opp); });
        Flip("Searchlightman", async x => { int opp = x.Opp, turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q is Q.SetMonster or Q.SetSpell && (c?.Controller ?? p) == opp); });
        Flip("Whirlwind Weasel", async x => { int opp = x.Opp, turn = x.D.Turn; x.D.Linger(turn, (q, c, p) => q == Q.Activate && c != null && !c.Data.IsMonster && c.Controller == opp); });

        Flip("Crystal Seer", async x =>
        {
            var top = x.My.Deck.Take(2).ToList();
            if (top.Count == 0) return;
            x.D.Reveal(x.Me, top);
            var keep = top.Count == 1 ? top[0] : await x.Pick(top, "Add which card to your hand? (the other goes to the bottom)");
            if (keep == null) return;
            await x.D.ToHand(keep, x.Self);
            foreach (var c in top.Where(c => c != keep)) { x.My.Deck.Remove(c); x.My.Deck.Add(c); }
        });

        Flip("Gravitic Orb", async x => { foreach (var m in x.OppMonsters().FaceUp().ToList()) await x.D.ChangePosition(m, !m.Defense); });

        Flip("Phantom Cricket", async x => { if (await x.Pick(x.AllMonsters().Where(m => !m.FaceUp), "Return which face-down monster to the top of its owner's Deck?") is { } t) await x.D.ToDeck(t, top: true); });

        Flip("Magnetic Mosquito", async x => await x.D.Destroy(x.D.FaceUpMonsters.Where(m => x.IsRace(m, "Machine")).ToList(), x.Self));

        {
            var s = Flip("Batteryman Micro-Cell", async x =>
            {
                x.Self.Vars["flipped"] = 1;
                await x.Recruit(c => c.Name.Contains("Batteryman") && c.Name != "Batteryman Micro-Cell" && c.Data.Level <= 4, "Special Summon a Level 4 or lower Batteryman");
            });
            var flip = s.On!;
            s.On = async (x, e) =>
            {
                await flip(x, e);
                if (e.Is(EvKind.Destroyed, x.Self) && e.Battle && x.Self.Loc == Loc.Grave && x.Self.Var("flipped") == 1) await x.D.Draw(x.Me, 1);
            };
        }

        Flip("DUCKER Mobile Cannon", async x =>
        {
            if (await x.Pick(x.Targetable(x.My.Grave.Where(c => c.Data.IsMonster && c.Data.Level == 4)), "Add which Level 4 monster to your hand?") is { } c) await x.D.ToHand(c, x.Self);
        });
    }
}
