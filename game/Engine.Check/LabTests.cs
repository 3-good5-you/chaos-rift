using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// `labtest [filter]`: card-lab cards checked against their official text and rulings on stacked decks
/// (what the user would otherwise click through in the card lab). A pass = the card behaves as its text says
/// in the tested cases, not every interaction.
static class LabTests
{
    const string Neo = "Neo the Magic Swordsman";   // 1700/1000 Level 4 vanilla
    const string Elf = "Mystical Elf";              // 800/2000, the Sc filler

    static Card Put(Sc s, int p, string name, bool set = false)
    {
        var pl = s.D.P(p);
        var c = pl.Deck.Concat(pl.Hand).Concat(pl.Extra).First(x => x.Name == name);
        s.D.Place(c, p, Loc.Monster);
        c.FaceUp = !set; c.Defense = set;
        return c;
    }

    static Card Gy(Sc s, int p, string name)
    {
        var pl = s.D.P(p);
        var c = pl.Deck.Concat(pl.Hand).First(x => x.Name == name);
        pl.Deck.Remove(c); pl.Hand.Remove(c); c.Loc = Loc.Grave; pl.Grave.Add(c);
        return c;
    }

    /// Pass response windows until one offers `card`, then activate it.
    static Sc Until(Sc s, string card)
    {
        while (s.Has(Ask.Respond) && !s.D.Pending!.Options.Any(o => o.Card?.Name == card)) s.Pass();
        return s.Respond(card);
    }

    static bool Offers(Sc s, string card) => s.D.Pending?.Options.Any(o => o.Card?.Name == card) == true;

    public static int Run(string filter)
    {
        int ok = 0, total = 0, fails = 0;
        void Check(bool good, string what) { if (!good) { fails++; Console.WriteLine("  FAIL " + what); } }
        void T(string card, Action<Action<bool, string>> a)
        {
            if (!card.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
            total++;
            int before = fails;
            try { a(Check); }
            catch (Exception e) { fails++; Console.WriteLine($"  FAIL {card}: {e.InnerException?.Message ?? e.Message}"); }
            if (fails == before) ok++;
            Console.WriteLine($"{(fails == before ? "PASS" : "FAIL")} {card}");
        }
        string[] none = Array.Empty<string>();

        // 2.5.1 playtest: MST chained to Call of the Haunted destroyed it, yet the monster came back and stayed.
        T("Call Of The Haunted: destroyed in the chain, it summons nothing", check =>
        {
            var s = new Sc(new[] { "Mystical Space Typhoon", Elf, Elf, Elf, Elf, Elf }, new[] { "Call Of The Haunted", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var neo = Gy(s, 1, Elf);
            s.EndTurn();
            s.Do(Act.SetSpell, "Call Of The Haunted").EndTurn();
            s.Do(Act.Summon, Elf); s.AttackPos();
            Until(s, "Call Of The Haunted");
            check(Offers(s, "Mystical Space Typhoon"), "MST not offered in response");
            s.Respond("Mystical Space Typhoon");
            while (s.D.Pending is { Kind: Ask.Pick } pp && pp.Player == 0) s.Pick("Call Of The Haunted");
            s.PassAll();
            while (s.D.Pending is { Kind: Ask.Pick } q && q.Player == 1) s.Pick(Elf);
            check(neo.Loc == Loc.Grave, $"monster left the GY without Call of the Haunted (at {neo.Loc})");
        });

        // 2.5.1 playtest: Cyber Shadow Gardna took the attacker's ATK as DEF and DEF as ATK.
        T("Cyber Shadow Gardna: copies the attacker's ATK as ATK and DEF as DEF", check =>
        {
            var s = new Sc(new[] { Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Cyber Shadow Gardna", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var neo = Put(s, 0, Neo);
            s.EndTurn();
            s.Do(Act.SetSpell, "Cyber Shadow Gardna").EndTurn();
            var g = s.D.P(1).FieldCards.First(c => c.Name == "Cyber Shadow Gardna");
            s.Do(Act.Set, Elf);
            Until(s, "Cyber Shadow Gardna");
            while (s.D.Pending is { Kind: Ask.Position } ps) s.D.Submit(new Command(ps.Player, new[] { 1 }));
            s.PassAll();
            check(g.Loc == Loc.Monster, $"Gardna not summoned (at {g.Loc})");
            s.Do(Act.ToBattle, null);
            string seen = "";
            s.D.OnEvent += e => { if (e.Kind == EvKind.DamageCalc) seen = $"{s.D.Atk(g)}/{s.D.Def(g)}"; };
            s.Do(Act.Attack, Neo, "Cyber Shadow Gardna").PassAll();
            check(seen == "1700/1000", $"Gardna {seen} in damage calculation, want 1700/1000");
        });

        // 2026-12-05 playtest: Holding Arms kept its link to a target that went to the GY; back on the field it was locked again.
        T("Holding Arms: the lock ends when its target leaves the field", check =>
        {
            var s = new Sc(new[] { "Holding Arms", "Fissure", Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var neo = Put(s, 1, Neo); s.EndTurn().EndTurn();
            s.Do(Act.Summon, "Holding Arms");
            while (!s.Has(Ask.Pick) && s.Has(Ask.Respond)) s.Pass();
            if (s.Has(Ask.Position)) s.D.Submit(new Command(s.D.Pending!.Player, new[] { 0 }));
            while (!s.Has(Ask.Pick) && s.Has(Ask.Respond)) s.Pass();
            s.PickUid(neo.Uid).PassAll();
            check(s.D.Forbidden(Q.Attack, neo) && s.D.TiedTo(neo).Count == 1, "Neo locked + thread while held");
            s.Do(Act.Activate, "Fissure").PassAll();
            check(neo.Loc == Loc.Grave, $"Neo destroyed (at {neo.Loc})");
            s.D.P(1).Grave.Remove(neo); s.D.Place(neo, 1, Loc.Monster); neo.FaceUp = true; neo.Defense = false;   // back from the GY
            check(!s.D.Forbidden(Q.Attack, neo), "returned Neo is free to attack");
            check(s.D.TiedTo(neo).Count == 0, "no thread to the returned Neo");
        });

        // 2.5.1 audit (2026-12-06): the Holding Arms bug in every Tie() card. A monster that left the field (bounced,
        // Fusion back to the Extra Deck) and came back was still the target: the card leaving later took the new monster with it.
        foreach (var (card, monster) in new[] { ("Soul Resurrection", false), ("Future Fusion", false), ("Common Soul", false), ("Gladiator Beast Darius", true), ("Raging Eria", true) })
        T($"{card}: a returned monster is no longer its target", check =>
        {
            var s = new Sc(new[] { card, Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var pl = s.D.P(0); var self = pl.Deck.Concat(pl.Hand).First(c => c.Name == card);
            s.D.Place(self, 0, monster ? Loc.Monster : Loc.Spell); self.FaceUp = true;
            var m = Put(s, 0, Elf);
            s.D.Flags[$"tie{self.Uid}"] = m.Uid + 1;   // what the card's Tie() leaves
            check(s.D.TiedTo(m).Contains(self), "linked at start");
            s.D.ToHand(m).GetAwaiter().GetResult();
            check(self.OnField && m.Loc == Loc.Hand, $"{card} stays when its monster is bounced");
            s.D.Place(m, 0, Loc.Monster); m.FaceUp = true;   // Summoned again: a new card
            check(s.D.TiedTo(m).Count == 0, "no link to the returned monster");
            s.D.Destroy(new[] { self }).GetAwaiter().GetResult();
            check(!self.OnField && m.Loc == Loc.Monster, $"returned monster stays when {card} leaves (at {m.Loc})");
        });
        // 2026-12-12 (user: "Future Fusion seems broken"): the CPU showed Cyber End Dragon with 1 Cyber Dragon left in its Deck,
        // sent that 1 and still got Cyber End Dragon. Only a Fusion whose listed materials are all in the Deck can be shown.
        T("Future Fusion: shows only a Fusion its Deck can send every material for", check =>
        {
            var deck = new[] { "Future Fusion", Elf, Elf, Elf, Elf }.Concat(Enumerable.Repeat(Elf, 8)).Concat(new[] { "Cyber Dragon", "Cyber Dragon" }).ToArray();
            var s = new Sc(deck, new[] { Elf }, classic: false, extra0: new[] { "Cyber End Dragon", "Cyber Twin Dragon" });
            s.Do(Act.Activate, "Future Fusion").PassAll(); s.EndTurn(); s.EndTurn();
            var names = s.D.Pending?.Options.Select(o => o.Card?.Name).ToList() ?? new();
            check(!names.Contains("Cyber End Dragon"), $"Cyber End Dragon (3 materials, 2 in Deck) not offered: {s.D.Pending}");
            check(names.Contains("Cyber Twin Dragon"), $"Cyber Twin Dragon offered: {s.D.Pending}");
            if (!names.Contains("Cyber Twin Dragon")) return;
            s.Pick("Cyber Twin Dragon");
            for (int g = 0; g < 4 && s.D.Pending is { Kind: Ask.Pick } p && p.Options.Any(o => o.Card?.Name == "Cyber Dragon"); g++) s.Pick("Cyber Dragon");
            check(s.D.P(0).Grave.Count(c => c.Name == "Cyber Dragon") == 2, $"both Cyber Dragons sent ({s.D.P(0).Grave.Count(c => c.Name == "Cyber Dragon")})");
            s.EndTurn(); s.EndTurn();
            for (int g = 0; g < 3 && s.D.Pending is { Kind: Ask.Pick or Ask.Position }; g++) s.D.Submit(new Command(0, new[] { 0 }));
            check(s.Mon(0, "Cyber Twin Dragon") != null, $"Cyber Twin Dragon Summoned at the 2nd Standby: {s.D.Pending}");
        });
        T("Future Fusion: nothing to show when the Deck can't make any Fusion", check =>
        {
            var deck = new[] { "Future Fusion", Elf, Elf, Elf, Elf }.Concat(Enumerable.Repeat(Elf, 8)).Concat(new[] { "Cyber Dragon" }).ToArray();
            var s = new Sc(deck, new[] { Elf }, classic: false, extra0: new[] { "Cyber End Dragon", "Cyber Twin Dragon" });
            s.Do(Act.Activate, "Future Fusion").PassAll(); s.EndTurn(); s.EndTurn();
            check(s.D.Pending?.Options.Any(o => o.Card?.Data.IsFusion == true) != true, $"no Fusion offered: {s.D.Pending}");
            s.EndTurn(); s.EndTurn();
            check(s.D.P(0).MonstersOnField.All(c => !c.Data.IsFusion), "no Fusion Summoned at the 2nd Standby");
        });
        // Reviewer 2026-12-06: a Crystal Beast placed as a Continuous Spell is moved before its LeftField: the link must last until then
        foreach (var card in new[] { "Miniaturize", "Shattered Axe" })
        T($"{card}: its Crystal Beast target placed as a Spell still takes it away", check =>
        {
            var s = new Sc(new[] { card, "Fissure", Elf, Elf, Elf, Elf }, new[] { "Crystal Beast Amethyst Cat", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var pl = s.D.P(0); var self = pl.Deck.Concat(pl.Hand).First(c => c.Name == card);
            s.D.Place(self, 0, Loc.Spell); self.FaceUp = true;
            var cat = Put(s, 1, "Crystal Beast Amethyst Cat");
            s.D.Flags[$"tie{self.Uid}"] = cat.Uid + 1;
            s.EndTurn().EndTurn().Do(Act.Activate, "Fissure").PassAll();
            check(s.Has(Ask.YesNo), $"asked to place the Cat as a Spell (pending {s.D.Pending?.Kind})");
            if (s.Has(Ask.YesNo)) s.Yes().PassAll();
            check(cat.Loc == Loc.Spell && !self.OnField, $"Cat in the Spell Zone ({cat.Loc}), {card} gone ({self.Loc})");
        });
        T("Common Soul: the selected monster back on the field gains no ATK", check =>
        {
            var s = new Sc(new[] { "Common Soul", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var pl = s.D.P(0); var cs = pl.Deck.Concat(pl.Hand).First(c => c.Name == "Common Soul");
            s.D.Place(cs, 0, Loc.Spell); cs.FaceUp = true;
            var n = Put(s, 0, Elf); var t = Put(s, 1, Neo);
            s.D.Flags[$"tie{cs.Uid}"] = n.Uid + 1; s.D.Flags[$"soul{cs.Uid}"] = t.Uid + 1;   // what the card's effect leaves
            check(s.D.Atk(t) == 2500, $"selected Neo gains the Elf's 800 (ATK {s.D.Atk(t)})");
            s.D.ToHand(t).GetAwaiter().GetResult();
            s.D.Place(t, 1, Loc.Monster); t.FaceUp = true;
            check(s.D.Atk(t) == 1700, $"returned Neo is a new card (ATK {s.D.Atk(t)})");
        });
        T("Shattered Axe: a returned monster no longer loses ATK", check =>
        {
            var s = new Sc(new[] { "Shattered Axe", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var neo = Put(s, 1, Neo); s.Do(Act.SetSpell, "Shattered Axe").EndTurn().EndTurn();   // a Continuous Trap
            s.Do(Act.Activate, "Shattered Axe");
            while (!s.Has(Ask.Pick) && s.Has(Ask.Respond)) s.Pass();
            if (s.Has(Ask.Pick)) s.PickUid(neo.Uid);
            s.PassAll().EndTurn().EndTurn();
            check(s.D.Atk(neo) == 1200, $"Neo loses 500 in your Standby Phase (ATK {s.D.Atk(neo)})");
            s.D.ToHand(neo).GetAwaiter().GetResult();
            s.D.Place(neo, 1, Loc.Monster); neo.FaceUp = true;
            s.EndTurn().EndTurn();
            check(s.D.Atk(neo) == 1700, $"returned Neo keeps its ATK (ATK {s.D.Atk(neo)})");
        });
        T("Iron Cage: a monster that left the GY and came back is not its monster", check =>
        {
            var s = new Sc(new[] { "Iron Cage", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var elf = Put(s, 0, Elf); s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Iron Cage");
            while (!s.Has(Ask.Pick) && s.Has(Ask.Respond)) s.Pass();
            if (s.Has(Ask.Pick)) s.PickUid(elf.Uid);
            s.PassAll().EndTurn().EndTurn();
            check(elf.Loc == Loc.Grave && s.Has(Ask.YesNo), $"Standby offers the caged Elf back (pending {s.D.Pending?.Kind})");
            if (s.Has(Ask.YesNo)) s.No();
            s.D.ToHand(elf).GetAwaiter().GetResult(); s.D.ToGrave(elf).GetAwaiter().GetResult();   // GY -> hand -> GY: a new card
            s.PassAll().EndTurn().EndTurn();
            check(!s.Has(Ask.YesNo), "no offer for the Elf that came back to the GY");
        });
        // An Equip Spell's "if the equipped monster is destroyed and this card is sent to the GY": an Equip destroyed
        // on its own (MST) kept its link, and fired from the GY when that monster was destroyed later.
        foreach (var (equip, mon, battle) in new[] { ("Flint", Elf, false), ("Grief Tablet", Elf, false), ("Glass Slippers", Elf, false),
            ("Cyclone Boomerang", "Elemental HERO Wildheart", false), ("Dragon Nails", "Kuriboh", true), ("Ribbon of Rebirth", Elf, true) })
        T($"{equip}: destroyed on its own, no effect when its monster dies later", check =>
        {
            var s = new Sc(new[] { equip, mon, Elf, Elf, Elf, Elf }, new[] { Neo, "Fissure", Elf, Elf, Elf, Elf }, classic: false);
            var m = Put(s, 0, mon); Put(s, 1, Neo);
            var p1 = s.D.P(1); var set = p1.Deck.Concat(p1.Hand).First(c => c.Name == "Fissure"); s.D.Place(set, 1, Loc.Spell);
            var pl = s.D.P(0); var e = pl.Deck.Concat(pl.Hand).First(c => c.Name == equip);
            s.D.Place(e, 0, Loc.Spell); e.FaceUp = true; s.D.Equip(e, m).GetAwaiter().GetResult();
            check(s.D.Flags.GetValueOrDefault($"tie{e.Uid}") == m.Uid + 1, "linked when equipped");
            s.D.Destroy(new[] { e }).GetAwaiter().GetResult();
            check(e.Loc == Loc.Grave && m.Loc == Loc.Monster, "Equip alone in the GY");
            check(!s.D.Flags.ContainsKey($"tie{e.Uid}"), "link ended with the Equip");
            var pending = s.D.Pending; int lp = p1.Lp, field = s.D.FieldCards.Count();
            var f = s.D.Destroy(new[] { m }, null, battle);
            check(f.IsCompleted && s.D.Pending == pending, $"no prompt from the GY (pending {s.D.Pending?.Kind}: {s.D.Pending?.Text})");
            check(e.Loc == Loc.Grave && p1.Lp == lp && s.D.FieldCards.Count() == field - 1, "nothing else happened");
            if (f.IsCompleted && equip == "Ribbon of Rebirth") { s.EndTurn(); check(m.Loc == Loc.Grave && !s.Has(Ask.Position), $"Elf not revived (at {m.Loc}, pending {s.D.Pending?.Kind})"); }
            if (equip == "Glass Slippers") return;   // no Prinzessin in the card pool: the link check above is all
            // control: still equipped when its monster dies, the effect runs
            var c2 = new Sc(new[] { equip, mon, Elf, Elf, Elf, Elf }, new[] { Neo, "Fissure", Elf, Elf, Elf, Elf }, classic: false);
            var m2 = Put(c2, 0, mon); Put(c2, 1, Neo);
            var q1 = c2.D.P(1); var set2 = q1.Deck.Concat(q1.Hand).First(c => c.Name == "Fissure"); c2.D.Place(set2, 1, Loc.Spell);
            var e2 = c2.D.P(0).Deck.Concat(c2.D.P(0).Hand).First(c => c.Name == equip);
            c2.D.Place(e2, 0, Loc.Spell); e2.FaceUp = true; c2.D.Equip(e2, m2).GetAwaiter().GetResult();
            var f2 = c2.D.Destroy(new[] { m2 }, null, battle);
            bool fired = equip switch
            {
                "Cyclone Boomerang" => set2.Loc == Loc.Grave,
                "Ribbon of Rebirth" => c2.EndTurn().Has(Ask.Position),
                _ => !f2.IsCompleted,
            };
            check(e2.Loc == Loc.Grave && fired, $"control: equipped when the monster died, {equip} still works (pending {c2.D.Pending?.Kind})");
        });

        // 2026-12-05 playtest: Fissure took the leftmost of two tied monsters in Classic; Hammer Shot asked with one candidate.
        T("Fissure: a tie for lowest ATK is your choice (Classic too)", check =>
        {
            var s = new Sc(new[] { "Fissure", Elf, Elf, Elf, Elf, Elf }, new[] { Elf, Elf, Neo, Elf, Elf, Elf }, classic: true);
            Put(s, 1, Elf); var e2 = Put(s, 1, Elf); Put(s, 1, Neo); s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Fissure").PassAll();
            check(s.Has(Ask.Pick) && s.D.Pending!.Options.Count(o => o.Card != null) == 2, $"asked to pick between the 2 Elves (pending {s.D.Pending?.Kind})");
            if (s.Has(Ask.Pick)) s.PickUid(e2.Uid).PassAll();
            check(e2.Loc == Loc.Grave && s.D.P(1).Monsters.Count(m => m != null) == 2, "picked Elf destroyed, the rest stay");
            check(CardDb.Shared.Named("Fissure").Desc.Contains("if tied"), "text says your choice if tied");
        });
        T("Hammer Shot: one highest-ATK monster is destroyed without asking", check =>
        {
            var s = new Sc(new[] { "Hammer Shot", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var neo = Put(s, 1, Neo); var elf = Put(s, 0, Elf); elf.Defense = false; s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Hammer Shot").PassAll();
            check(!s.Has(Ask.Pick), "no pick prompt");
            check(neo.Loc == Loc.Grave && elf.Loc == Loc.Monster, "Neo destroyed");
        });

        // 2026-12-05 playtest: Nobleman of Crossout destroyed the monster to the GY and banished it after, so
        // "sent to the GY" effects (Sangan) ran. "Destroy ... and banish it" never touches the GY.
        bool WentToGy(Sc s, Card c) => s.D.LeftFieldLog.Any(l => l.c == c && l.to == Loc.Grave);
        T("Nobleman of Crossout: set Sangan banished straight, no search", check =>
        {
            var s = new Sc(new[] { "Nobleman of Crossout", Elf, Elf, Elf, Elf, Elf }, new[] { "Sangan", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var sg = Put(s, 1, "Sangan", set: true); s.EndTurn().EndTurn();
            int deck = s.D.P(1).Deck.Count;
            s.Do(Act.Activate, "Nobleman of Crossout").PickUid(sg.Uid).PassAll();
            check(sg.Loc == Loc.Banished, $"Sangan banished (at {sg.Loc})");
            check(!WentToGy(s, sg), "Sangan never went to the GY");
            check(s.Has(Ask.Main) && s.D.P(1).Deck.Count == deck, $"no Sangan search (pending {s.D.Pending?.Kind})");
        });
        T("Nobleman of Crossout: Flip monster banishes its copies from both Decks", check =>
        {
            var s = new Sc(new[] { "Nobleman of Crossout", Elf, Elf, Elf, Elf, Elf, Elf, "Man-Eater Bug" }, new[] { "Man-Eater Bug", Elf, Elf, Elf, Elf, Elf, Elf, "Man-Eater Bug", "Man-Eater Bug" }, classic: false);
            var bug = Put(s, 1, "Man-Eater Bug", set: true); s.EndTurn().EndTurn();
            check(s.D.P(0).Deck.Any(c => c.Name == bug.Name) && s.D.P(1).Deck.Any(c => c.Name == bug.Name), "copies start in both Decks");
            s.Do(Act.Activate, "Nobleman of Crossout").PickUid(bug.Uid).PassAll();
            check(bug.Loc == Loc.Banished && !WentToGy(s, bug), "target banished straight");
            check(!s.D.P(0).Deck.Concat(s.D.P(1).Deck).Any(c => c.Name == "Man-Eater Bug"), "copies left in a Deck");
        });
        // Reviewer 2026-12-05: the Flip clause only knew the core cards' Flip monsters (Night Assailant copies stayed).
        T("Nobleman of Crossout: pool Flip monster (Night Assailant) banishes its copies", check =>
        {
            var s = new Sc(new[] { "Nobleman of Crossout", Elf, Elf, Elf, Elf, Elf, Elf, "Night Assailant" }, new[] { "Night Assailant", Elf, Elf, Elf, Elf, Elf, Elf, "Night Assailant", "Night Assailant" }, classic: false);
            var na = Put(s, 1, "Night Assailant", set: true); s.EndTurn().EndTurn();
            check(s.D.P(0).Deck.Any(c => c.Name == na.Name) && s.D.P(1).Deck.Any(c => c.Name == na.Name), "copies start in both Decks");
            s.Do(Act.Activate, "Nobleman of Crossout").PickUid(na.Uid).PassAll();
            check(na.Loc == Loc.Banished, "target banished");
            check(!s.D.P(0).Deck.Concat(s.D.P(1).Deck).Any(c => c.Name == "Night Assailant"), "copies left in a Deck");
        });
        T("IsFlip: every core Flip-effect card counts", check =>
        {
            var db = CardDb.Shared;
            var miss = db.Effects.Where(e => e.Value.Trig.StartsWith("flip") && db.ByKonami.TryGetValue(e.Key, out var l) && l.Any(d => !d.IsFlip))
                .Select(e => db.ByKonami[e.Key][0].Name).ToList();
            check(miss.Count == 0, "not IsFlip: " + string.Join(", ", miss));
        });
        T("Nobleman of Extermination: set card banished straight", check =>
        {
            var s = new Sc(new[] { "Nobleman of Extermination", Elf, Elf, Elf, Elf, Elf }, new[] { "Mystical Space Typhoon", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var pl = s.D.P(1); var mst = pl.Deck.Concat(pl.Hand).First(c => c.Name == "Mystical Space Typhoon");
            s.D.Place(mst, 1, Loc.Spell); mst.FaceUp = false; s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Nobleman of Extermination").PickUid(mst.Uid).PassAll();
            check(mst.Loc == Loc.Banished && !WentToGy(s, mst), $"MST banished straight (at {mst.Loc})");
        });

        // 2026-12-05 playtest: Kay'est equipped to a monster left the Equip Spells already on it in place
        // (UDE ruling: "When you equip Kay'est to a monster equipped with other Equip Spell Cards, those cards are destroyed.")
        T("Rod of Silence - Kay'est: destroys Axe of Despair already on the monster", check =>
        {
            var s = new Sc(new[] { "Axe of Despair", "Rod of Silence - Kay'est", "Dark Magician", Elf, Elf, Elf }, new[] { Elf, Elf, Elf, Elf, Elf, Elf }, classic: false);
            var dm = Put(s, 0, "Dark Magician"); s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Axe of Despair").PickUid(dm.Uid).PassAll();
            check(s.D.Atk(dm) == 3500, $"Axe applied first (ATK {s.D.Atk(dm)})");
            s.Do(Act.Activate, "Rod of Silence - Kay'est").PickUid(dm.Uid).PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Axe of Despair"), "Axe of Despair destroyed");
            check(s.D.Atk(dm) == 2500 && s.D.Def(dm) == 2600, $"DM back to 2500 ATK, 2100+500 DEF (got {s.D.Atk(dm)}/{s.D.Def(dm)})");
            check(s.D.EquipsOf(dm).Select(c => c.Name).SequenceEqual(new[] { "Rod of Silence - Kay'est" }), "Kay'est stays equipped");
        });
        T("Rod of Silence - Kay'est: destroys Snatch Steal, the monster goes home", check =>
        {
            var s = new Sc(new[] { "Snatch Steal", "Rod of Silence - Kay'est", Elf, Elf, Elf, Elf }, new[] { "Dark Magician", Elf, Elf, Elf, Elf, Elf }, classic: false);
            var dm = Put(s, 1, "Dark Magician"); s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Snatch Steal").PickUid(dm.Uid).PassAll();
            check(dm.Controller == 0, "stolen first");
            s.Do(Act.Activate, "Rod of Silence - Kay'est").PickUid(dm.Uid).PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Snatch Steal"), "Snatch Steal destroyed");
            check(dm.Controller == 1, "Dark Magician back with its owner");
        });

        // 2026-12-05: a lock still activating (its link on the chain) negated the cards chained to it
        foreach (var (lockCard, answer) in new[] { ("Royal Decree", "Dust Tornado"), ("Imperial Order", "Mystical Space Typhoon") })
        T($"{lockCard}: {answer} chained to its activation resolves", check =>
        {
            var s = new Sc(new[] { lockCard, Elf, Elf, Elf, Elf, Elf }, new[] { answer, Elf, Elf, Elf, Elf, Elf }, classic: false);
            s.Do(Act.SetSpell, lockCard).EndTurn();
            s.Do(Act.SetSpell, answer).EndTurn();
            s.Do(Act.Activate, lockCard).Respond(answer).Pick(lockCard).PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == lockCard), $"{lockCard} not destroyed (still {s.D.P(0).FieldCards.FirstOrDefault(c => c.Name == lockCard)?.Loc})");
            check(s.D.P(1).Grave.Any(c => c.Name == answer), $"{answer} not in GY");
        });

        // 2026-12-05: lingering "negate ... this turn" rules (Metal Detector, Mystic Probe...) were never read by Duel.Negated
        T("Metal Detector: chained to Imperial Order, Order is negated", check =>
        {
            var s = new Sc(new[] { "Imperial Order", Elf, Elf, Elf, Elf, Elf }, new[] { "Metal Detector", Elf, Elf, Elf, Elf, Elf }, classic: false);
            s.Do(Act.SetSpell, "Imperial Order").EndTurn();
            s.Do(Act.SetSpell, "Metal Detector").EndTurn();
            s.Do(Act.Activate, "Imperial Order").Respond("Metal Detector").PassAll();
            check(s.D.P(0).Grave.Any(c => c.Name == "Imperial Order"), "Imperial Order stayed: its activation was not negated");
        });

        // its "cannot be negated" Linger rule listed Q.Negate, which negated the Fusion once those rules were read
        T("Vehicroid Connection Zone: its Fusion keeps its effects", check =>
        {
            var s = new Sc(new[] { "Vehicroid Connection Zone", "Steamroid", "Drillroid", "Submarineroid", Elf, Elf }, new[] { Elf, Elf, Elf, Elf, Elf, Elf }, classic: false, extra0: new[] { "Super Vehicroid Jumbo Drill" });
            s.Do(Act.Activate, "Vehicroid Connection Zone");
            for (int i = 0; i < 20 && s.D.Pending is { Player: 0 } p && p.Kind != Ask.Main; i++)
                if (p.Kind == Ask.Respond) s.Pass(); else s.D.Submit(new Command(0, Enumerable.Range(0, Math.Max(1, p.Min)).ToArray()));
            var drill = s.D.P(0).MonstersOnField.FirstOrDefault(c => c.Name == "Super Vehicroid Jumbo Drill");
            check(drill != null, "Super Vehicroid Jumbo Drill was not Fusion Summoned: the test missed its case");
            check(drill == null || !s.D.Negated(drill), "the Fusion is negated");
        });

        // ...and a negated lock no longer negates (Sources(false) never asked whether the source itself was negated)
        T("Metal Detector: a face-up Imperial Order it negates stops negating Spells", check =>
        {
            var s = new Sc(new[] { "Imperial Order", "Call Of The Haunted", "Pot of Greed", Elf, Elf, Elf }, new[] { "Metal Detector", Elf, Elf, Elf, Elf, Elf }, classic: false);
            Gy(s, 0, Elf);
            s.Do(Act.SetSpell, "Imperial Order").Do(Act.SetSpell, "Call Of The Haunted").EndTurn();
            s.Do(Act.SetSpell, "Metal Detector").EndTurn();
            s.Do(Act.Activate, "Imperial Order").PassAll();
            check(s.D.P(0).FieldCards.Any(c => c.Name == "Imperial Order" && c.FaceUp), "Imperial Order did not resolve");
            s.Do(Act.Activate, "Call Of The Haunted").Respond("Metal Detector").PassAll();
            while (s.D.Pending is { Kind: Ask.Pick }) s.Pick(Elf);
            check(s.D.P(1).Grave.Any(c => c.Name == "Metal Detector"), "Metal Detector did not resolve");
            int hand = s.D.P(0).Hand.Count;
            s.Do(Act.Activate, "Pot of Greed").PassAll();
            check(s.D.P(0).Hand.Count == hand + 1, $"Pot of Greed drew {s.D.P(0).Hand.Count - hand + 1}: negated by a negated Imperial Order");
        });

        T("Gravekeeper's Servant", c =>
        {
            // 2026-12-04 report: destroyed, it kept milling the attacker's Deck from the GY
            foreach (bool inGy in new[] { false, true })
            {
                var s = new Sc(new[] { "Gravekeeper's Servant", Elf, Elf, Elf, Elf, Elf }, new[] { Neo, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, classic: false);
                Put(s, 1, Neo);
                var sv = inGy ? Gy(s, 0, "Gravekeeper's Servant") : Put(s, 0, "Gravekeeper's Servant");
                if (!inGy) { s.D.Place(sv, 0, Loc.Spell); sv.FaceUp = true; }
                s.EndTurn();
                int deck = s.D.P(1).Deck.Count;
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, null).PassAll();
                int milled = deck - s.D.P(1).Deck.Count;
                c(milled == (inGy ? 0 : 1), $"{(inGy ? "in GY" : "on field")}: milled {milled}");
            }
        });
        T("Robbin' Goblin", c =>
        {
            // 2026-12-04 report: destroyed, it kept making the opponent discard from the GY (GY cards are face-up)
            foreach (bool inGy in new[] { false, true })
            {
                var s = new Sc(new[] { Elf, Elf, Elf, Elf, Elf, Elf }, new[] { "Robbin' Goblin", Neo, Elf, Elf, Elf, Elf, Elf, Elf }, classic: false);
                Put(s, 1, Neo);
                var g = inGy ? Gy(s, 1, "Robbin' Goblin") : Put(s, 1, "Robbin' Goblin");
                if (inGy) g.FaceUp = true; else { s.D.Place(g, 1, Loc.Spell); g.FaceUp = true; }
                s.EndTurn();
                int hand = s.D.P(0).Hand.Count;
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, null).PassAll();
                int lost = hand - s.D.P(0).Hand.Count;
                c(lost == (inGy ? 0 : 1), $"{(inGy ? "in GY" : "on field")}: discarded {lost}");
            }
        });
        T("Card in GY stays quiet", c =>
        {
            // 2026-12-04: the GY gets every event (for "sent to the GY" effects), so a continuous Spell/Trap's
            // reaction must check it is on the field (Gravekeeper's Servant, Toll, Kotodama kept working from the GY).
            // Cards whose text works from the GY are listed, and cards that only keep bookkeeping there (Darkblaze Dragon:
            // "came from the GY"; Man Beast of Ares: chain size; Tualatin: destroyed count for its hand effect).
            // A new hit is either a bug or belongs here. Fusion monsters (Extra Deck) are not covered.
            var gyText = new HashSet<string> { "Destiny HERO - Departed", "Malice Ascendant", "Marie the Fallen One", "Samsara Lotus",
                "Sinister Serpent", "Treeborn Frog", "Volcanic Counter", "Magical Blast",
                "Darkblaze Dragon", "Man Beast of Ares", "Tualatin" };
            var db = CardDb.Shared;
            foreach (var name in db.ByName.Keys.OrderBy(n => n))
            {
                var d = db.ByName[name][0];
                if (gyText.Contains(name) || Scripts.Get(d)?.On is not { } on) continue;
                Sc s;
                // a board that wakes most reactions: a Level 2 Dragon on each side just Flip Summoned, a Spell in each hand
                const string Pd = "Petit Dragon", Pot = "Pot of Greed";
                try { s = new Sc(new[] { Pd, Pot, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { name, Pd, Pot, Elf, Elf, Elf, Elf, Elf }, classic: false); } catch { continue; }
                Card me; try { me = Gy(s, 1, name); } catch (InvalidOperationException) { continue; }   // Extra Deck monsters
                me.FaceUp = true;   // 2026-12-04: the engine turns GY cards face-up; a face-down probe hid FaceUp-only checks (Robbin' Goblin)
                var a = Put(s, 0, Pd); var b = Put(s, 1, Pd);
                foreach (var m in new[] { a, b }) { m.Summoned = SummonKind.Flip; m.SummonTurn = s.D.Turn; }
                // 2026-12-04 (Robbin' Goblin slipped through): also a face-up Spell on the field as the event card, chain
                // links, a big Amount, and every turn player / phase a reaction may gate on
                var spell = s.D.P(0).Deck.Concat(s.D.P(0).Hand).First(x => x.Name == Pot);
                s.D.Place(spell, 0, Loc.Spell); spell.FaceUp = true;
                var evs = new List<Ev>();
                foreach (int p in new[] { 0, 1 })
                {
                    var m = p == 0 ? a : b; var o = p == 0 ? b : a;
                    foreach (var k in Enum.GetValues<EvKind>().Where(k => k != EvKind.Resolved))   // Resolved goes only to the field and hand monsters (Duel.Turn.cs, chain resolve), never the GY
                    {
                        evs.Add(new Ev { Kind = k, Card = m, Other = o, Player = p, Amount = 1, From = Loc.Monster, Arg = (int)SummonKind.Flip, Battle = true });
                        evs.Add(new Ev { Kind = k, Card = m, Other = null, Player = p, Amount = 1, From = Loc.Monster, Arg = (int)SummonKind.Normal });
                        evs.Add(new Ev { Kind = k, Card = o, Other = m, Player = p, Amount = 1, From = Loc.Monster, Arg = (int)SummonKind.Normal, Battle = true });   // the other side's card hit player p (battle damage)
                        evs.Add(new Ev { Kind = k, Card = m, Other = o, Player = p, Amount = 3000, From = Loc.Hand, Arg = (int)SummonKind.Special, Cards = new List<Card> { m, o } });
                        evs.Add(new Ev { Kind = k, Card = spell, Other = null, Player = p, Amount = 1, From = Loc.Hand,
                            Link = new Link { Card = spell, S = Scripts.Get(spell.Data)!, Player = p, X = s.D.X(spell, null), Number = 1, IsCardActivation = true, FromHand = true } });
                    }
                }
                string Snap() => $"{s.D.Seq}|{s.D.TurnPlayer}{s.D.Phase}|" + string.Join("|", new[] { 0, 1 }.Select(i => { var pl = s.D.P(i); return $"{pl.Lp},{pl.Hand.Count},{pl.Grave.Count},{pl.Deck.Count},{pl.Banished.Count}"; }))
                    + $"|{string.Join(",", s.D.FieldCards.Select(x => $"{x.Uid}{x.Loc}{x.FaceUp}{x.Defense}{x.Controller}[{string.Join(",", x.Vars.OrderBy(v => v.Key))}]"))}"
                    + $"|{string.Join(",", s.D.TurnFlags.OrderBy(x => x))}|{string.Join(",", s.D.Flags.OrderBy(x => x.Key))}|{string.Join(",", s.D.BattleFlags.OrderBy(x => x))}";
                var hits = new List<string>();
                foreach (var (tp, ph) in new[] { (1, Phase.Main1), (0, Phase.Main1), (0, Phase.Standby), (1, Phase.Standby), (0, Phase.Battle), (1, Phase.Battle), (0, Phase.End), (1, Phase.End) })
                {
                    s.D.TurnPlayer = tp; s.D.Phase = ph;
                    foreach (var e in evs)
                    {
                        var before = Snap();
                        try
                        {
                            var f = on(s.D.X(me, e), e);
                            if (!f.IsCompleted || Snap() != before) hits.Add($"{e.Kind}/p{e.Player}/tp{tp}{ph}");
                        }
                        catch (Exception ex) { hits.Add($"{e.Kind}/p{e.Player}!{ex.GetType().Name}"); }
                        if (me.Loc != Loc.Grave) break;
                    }
                    if (me.Loc != Loc.Grave) break;
                }
                c(hits.Count == 0, $"{name} acts from the GY: {string.Join(" ", hits.Distinct())}");
            }
        });

        T("Holding Arms", c =>
        {
            // 2026-12-03 playtest: its target showed no link thread (TiedTo only read Spellbinding Circle / Call of the Haunted style links)
            var s = new Sc(new[] { "Holding Arms" }, new[] { Neo }, classic: false);
            var neo = Put(s, 1, Neo);
            s.Do(Act.Summon, "Holding Arms").AttackPos();
            while (s.Has(Ask.Pick)) s.Pick(Neo);
            s.PassAll();
            var arms = s.Mon(0, "Holding Arms")!;
            c(s.D.TiedTo(neo).Contains(arms) && s.D.TiedTo(arms).Contains(neo), "linked both ways");
        });
        T("Slate Warrior", c =>
        {
            // set, attacked and destroyed by Summoned Skull: revived by Call of the Haunted it is back to 1900/400
            var s = new Sc(new[] { "Call Of The Haunted", "Slate Warrior" }, new[] { "Luster Dragon" }, classic: false);
            var sw = Put(s, 0, "Slate Warrior", set: true);
            s.Do(Act.SetSpell, "Call Of The Haunted").EndTurn();
            s.Do(Act.Summon, "Luster Dragon").AttackPos().PassAll();
            Console.WriteLine($"    turn {s.D.Turn} tp {s.D.TurnPlayer} {s.D.Pending}");
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Luster Dragon", "Slate Warrior").PassAll();
            c(sw.Loc == Loc.Grave, $"destroyed ({sw.Loc})");
            s.EndTurn();
            s.Do(Act.Activate, "Call Of The Haunted");
            while (s.Has(Ask.Pick)) s.Pick("Slate Warrior");
            s.PassAll();
            c(sw.Loc == Loc.Monster && s.D.Atk(sw) == 1900 && s.D.Def(sw) == 400, $"revived {sw.Loc} {s.D.Atk(sw)}/{s.D.Def(sw)}");
        });
        T("Call Of The Haunted", c =>
        {
            // 2026-12-03 playtest: a Ritual Monster never Ritual Summoned is not offered (its Summoning condition)
            var s0 = new Sc(new[] { "Call Of The Haunted", "Black Luster Soldier" }, new[] { Elf }, classic: false);
            Gy(s0, 0, "Black Luster Soldier"); Gy(s0, 0, Elf);
            s0.Do(Act.SetSpell, "Call Of The Haunted").EndTurn().EndTurn();
            s0.Do(Act.Activate, "Call Of The Haunted");
            while (s0.Has(Ask.Respond)) s0.Pass();
            c(s0.Has(Ask.Pick) && !Offers(s0, "Black Luster Soldier") && Offers(s0, Elf), $"pick list: {s0.D.Pending}");
            // 2026-12-03 playtest: revived in answer to an attack, the attack is replayed: called off, the attacker may attack again

            var s = new Sc(new[] { "Call Of The Haunted", Neo }, new[] { "Luster Dragon", "Celtic Guardian" }, classic: false);
            Gy(s, 0, Elf); var neo = Put(s, 0, Neo);
            s.Do(Act.SetSpell, "Call Of The Haunted").EndTurn();
            s.Do(Act.Summon, "Luster Dragon").AttackPos().PassAll();
            var ld = s.Mon(1, "Luster Dragon")!;
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Luster Dragon", Neo);
            Until(s, "Call Of The Haunted");
            while (s.Has(Ask.Pick)) s.Pick(Elf);
            while (s.D.Pending is { Kind: Ask.Position }) s.AttackPos();
            s.PassAll();
            c(neo.Loc == Loc.Monster && s.D.P(0).Lp == 8000, $"attack called off (Neo {neo.Loc}, LP {s.D.P(0).Lp})");
            c(s.Has(Ask.Battle) && s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card == ld), "Luster Dragon may attack again");
        });
        T("Bottomless Trap Hole", c =>
        {
            var s = new Sc(new[] { Neo }, new[] { "Bottomless Trap Hole" }, classic: false);
            s.EndTurn().Do(Act.SetSpell, "Bottomless Trap Hole").EndTurn();
            s.Do(Act.Summon, Neo);
            Until(s, "Bottomless Trap Hole").PassAll();
            c(s.D.P(0).Banished.Any(x => x.Name == Neo), "1700 ATK summon destroyed and banished");
            var s2 = new Sc(new[] { Elf }, new[] { "Bottomless Trap Hole" }, classic: false);
            s2.EndTurn().Do(Act.SetSpell, "Bottomless Trap Hole").EndTurn().Do(Act.Summon, Elf);
            bool offered = false;
            while (s2.Has(Ask.Respond)) { offered |= Offers(s2, "Bottomless Trap Hole"); s2.Pass(); }
            c(!offered, "not offered on an 800 ATK summon");
        });

        T("Kunai with Chain", c =>
        {
            // user playtest 2026-11-14: the attacker went to Defense Position but its attack still went through
            var s = new Sc(new[] { Neo }, new[] { "Kunai with Chain" }, classic: false);
            s.EndTurn().Do(Act.SetSpell, "Kunai with Chain").EndTurn();
            s.Do(Act.Summon, Neo).PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo);
            Until(s, "Kunai with Chain").Opt("Change the attacker to Defense Position").PassAll();
            var neo = s.D.P(0).Monsters.First(x => x?.Name == Neo)!;
            c(neo.Defense, "the attacker is in Defense Position");
            c(s.D.P(1).Lp == 8000, $"the attack stops: no damage (LP {s.D.P(1).Lp})");
            // a monster allowed to attack from Defense keeps attacking (Total Defense Shogun, 2550 ATK)
            var g = new Sc(new[] { "Total Defense Shogun" }, none, classic: false);
            var shogun = Put(g, 0, "Total Defense Shogun"); shogun.Defense = true;
            g.EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Total Defense Shogun").PassAll();
            c(g.D.P(1).Lp == 8000 - shogun.Data.Atk, $"Total Defense Shogun's attack from Defense lands (LP {g.D.P(1).Lp})");
        });

        T("Treeborn Frog", c =>
        {
            var frog = new Sc(new[] { "Treeborn Frog" }, none, classic: false);
            Gy(frog, 0, "Treeborn Frog");
            frog.EndTurn().EndTurn();
            if (frog.Has(Ask.YesNo)) frog.Yes();
            frog.PassAll().AttackPos().PassAll();
            c(frog.D.P(0).MonstersOnField.Any(x => x.Name == "Treeborn Frog"), "revives in the Standby Phase with no Spells/Traps");

            var f2 = new Sc(new[] { "Treeborn Frog", "Mystical Space Typhoon" }, none, classic: false);
            Gy(f2, 0, "Treeborn Frog");
            f2.Do(Act.SetSpell, "Mystical Space Typhoon").EndTurn().EndTurn();
            c(!f2.Has(Ask.YesNo) && !f2.D.P(0).MonstersOnField.Any(), "no revival while you control a Set Spell");
            // A face-down Treeborn Frog you control doesn't stop it (script counts face-up only): ruling question, asked the user.
        });

        T("Marshmallon", c =>
        {
            var s = new Sc(new[] { Neo }, new[] { "Marshmallon" }, classic: false);
            s.EndTurn();
            Put(s, 1, "Marshmallon", set: true);
            s.EndTurn();
            s.Do(Act.Summon, Neo).PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Marshmallon").PassAll();
            while (s.Has(Ask.YesNo)) s.Yes();
            s.PassAll();
            c(s.D.P(1).MonstersOnField.Any(x => x.Name == "Marshmallon"), "not destroyed by battle");
            c(s.D.P(0).Lp == 7000, $"attacker took 1000 for attacking it face-down (LP {s.D.P(0).Lp})");
            s.EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Marshmallon").PassAll();
            c(s.D.P(0).Lp == 7000, $"no 1000 when attacked face-up (LP {s.D.P(0).Lp})");
        });

        T("Exploder Dragon", c =>
        {
            var s = new Sc(new[] { "Exploder Dragon" }, new[] { Neo }, classic: false);
            Put(s, 0, "Exploder Dragon"); Put(s, 1, Neo);
            s.EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Exploder Dragon", Neo).PassAll();
            c(s.D.P(0).Lp == 8000, $"no battle damage to its controller when it attacks (LP {s.D.P(0).Lp})");
            c(s.D.P(1).Grave.Any(x => x.Name == Neo) && s.D.P(0).Grave.Any(x => x.Name == "Exploder Dragon"), "both destroyed");
            var s2 = new Sc(new[] { "Exploder Dragon" }, new[] { Neo }, classic: false);
            Put(s2, 0, "Exploder Dragon"); Put(s2, 1, Neo);
            s2.EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Exploder Dragon").PassAll();
            c(s2.D.P(0).Lp == 7300 && s2.D.P(1).Grave.Any(x => x.Name == Neo), $"attacked: damage taken normally, attacker destroyed (LP {s2.D.P(0).Lp})");
        });

        T("Card Trooper", c =>
        {
            var s = new Sc(new[] { "Card Trooper" }, new[] { Neo }, classic: false);
            var t = Put(s, 0, "Card Trooper"); var neo = Put(s, 1, Neo);
            s.EndTurn().EndTurn();
            int deck = s.D.P(0).Deck.Count;
            s.Do(Act.Activate, "Card Trooper").Opt("3").PassAll();
            c(s.D.Atk(t) == 1900 && s.D.P(0).Deck.Count == deck - 3, $"3 milled, ATK {s.D.Atk(t)}");
            s.EndTurn();
            c(s.D.Atk(t) == 400, $"back to 400 next turn (ATK {s.D.Atk(t)})");
            int hand = s.D.P(0).Hand.Count;
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Card Trooper").PassAll();
            c(s.D.P(0).Hand.Count == hand + 1, "destroyed: draws 1");
        });

        T("Dandylion", c =>
        {
            var s = new Sc(new[] { "Dandylion" }, new[] { Neo }, classic: false);
            Put(s, 0, "Dandylion"); Put(s, 1, Neo);
            s.EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Dandylion").PassAll();
            var toks = s.D.P(0).MonstersOnField.Where(x => x.Name == "Fluff Token").ToList();
            c(toks.Count == 2 && toks.All(x => x.Defense), $"2 Fluff Tokens in Defense ({toks.Count})");
        });

        T("Fiber Jar", c =>
        {
            var s = new Sc(new[] { "Fiber Jar" }, new[] { Neo }, classic: false, extra0: new[] { "Flame Swordsman" });
            Put(s, 0, "Flame Swordsman");
            s.Do(Act.Set, "Fiber Jar").EndTurn();
            s.Do(Act.Summon, Neo).PassAll().EndTurn();
            s.Do(Act.FlipSummon, "Fiber Jar").PassAll();
            while (s.Has(Ask.YesNo)) s.Yes();
            s.PassAll();
            var p0 = s.D.P(0); var p1 = s.D.P(1);
            c(p0.Hand.Count == 5 && p1.Hand.Count == 5, $"both draw 5 ({p0.Hand.Count}/{p1.Hand.Count})");
            c(!p0.FieldCards.Any() && !p1.FieldCards.Any() && p0.Grave.Count == 0 && p1.Grave.Count == 0, "field and GYs empty");
            c(p0.Extra.Any(x => x.Name == "Flame Swordsman"), "Fusion Monster goes back to the Fusion Deck");
            c(p0.Deck.Count + p0.Hand.Count == 40 && p1.Deck.Count + p1.Hand.Count == 40, $"Main Decks whole again ({p0.Deck.Count + p0.Hand.Count}/{p1.Deck.Count + p1.Hand.Count})");
        });

        T("Creature Swap", c =>
        {
            var s = new Sc(new[] { "Creature Swap", Neo }, none, classic: false);
            var mine = Put(s, 0, Neo); var theirs = Put(s, 1, Elf);
            s.EndTurn().EndTurn().Do(Act.Activate, "Creature Swap").PassAll();
            while (s.Has(Ask.Pick)) s.D.Submit(new Command(s.D.Pending!.Player, new[] { 0 }));
            s.PassAll();
            c(mine.Controller == 1 && theirs.Controller == 0, "control switched");
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.ChangePos && o.Card == theirs), "can't change position this turn");
        });

        T("Brain Control", c =>
        {
            var s = new Sc(new[] { "Brain Control" }, new[] { Neo }, classic: false, extra0: new[] { "Flame Swordsman" });
            var neo = Put(s, 1, Neo);
            s.EndTurn().EndTurn().Do(Act.Activate, "Brain Control").Pick(Neo).PassAll();
            c(neo.Controller == 0 && s.D.P(0).Lp == 7200, $"control taken for 800 LP (LP {s.D.P(0).Lp})");
            s.EndTurn();
            c(neo.Controller == 1, "returned in the End Phase");
            var s2 = new Sc(new[] { "Brain Control" }, none, classic: false, extra0: new[] { "Flame Swordsman" });
            var fs = Put(s2, 0, "Flame Swordsman"); s2.D.Place(fs, 1, Loc.Monster);
            c(!s2.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card?.Name == "Brain Control"), "can't target a Fusion Monster");
        });

        T("Dimensional Fissure", c =>
        {
            var s = new Sc(new[] { "Dimensional Fissure" }, new[] { Neo }, classic: false);
            s.Do(Act.Activate, "Dimensional Fissure").PassAll();
            Put(s, 0, Elf); Put(s, 1, Neo);
            s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, Elf).PassAll();
            c(s.D.P(0).Banished.Any(x => x.Name == Elf) && !s.D.P(0).Grave.Any(x => x.Name == Elf), "destroyed monster banished instead");
        });

        T("Electromagnetic Turtle", c =>
        {
            var turtle = new Sc(new[] { "Electromagnetic Turtle" }, new[] { Neo }, classic: false);
            Gy(turtle, 0, "Electromagnetic Turtle");
            Put(turtle, 1, Neo);
            turtle.EndTurn();
            turtle.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "direct");
            Until(turtle, "Electromagnetic Turtle").PassAll();
            c(turtle.D.P(0).Lp == 8000 && turtle.D.P(0).Banished.Any(x => x.Name == "Electromagnetic Turtle"), $"attack stopped, Turtle banished (LP {turtle.D.P(0).Lp})");
            c(turtle.D.Phase != Phase.Battle, $"Battle Phase over (phase {turtle.D.Phase})");
        });

        T("Ojama Trio", c =>
        {
            var s = new Sc(new[] { "Ojama Trio", Neo }, none, classic: false);
            Put(s, 0, Neo);
            s.Do(Act.SetSpell, "Ojama Trio").EndTurn().EndTurn().Do(Act.Activate, "Ojama Trio").PassAll();
            var toks = s.D.P(1).MonstersOnField.Where(x => x.Name == "Ojama Token").ToList();
            c(toks.Count == 3 && toks.All(t => t.Defense), $"3 Ojama Tokens in Defense on the opponent's field ({toks.Count})");
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Ojama Token").PassAll();
            c(s.D.P(1).Lp == 7700, $"destroyed token: its controller takes 300 (LP {s.D.P(1).Lp})");
        });

        T("Granmarg the Rock Monarch", c =>
        {
            var s = new Sc(new[] { "Granmarg the Rock Monarch" }, new[] { "Mystical Space Typhoon" }, classic: false);
            Put(s, 0, Elf);
            s.EndTurn().Do(Act.SetSpell, "Mystical Space Typhoon").EndTurn();
            s.Do(Act.Summon, "Granmarg the Rock Monarch").Pick(Elf);
            while (!s.D.P(1).Grave.Any(x => x.Name == "Mystical Space Typhoon") && (s.Has(Ask.Pick) || s.Has(Ask.Respond) || s.Has(Ask.Position) || s.Has(Ask.YesNo)))
            {
                if (s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card?.Name == "Mystical Space Typhoon")) s.Pick("Mystical Space Typhoon");
                else if (s.Has(Ask.Position)) s.AttackPos();
                else if (s.Has(Ask.YesNo)) s.Yes();
                else s.Pass();
            }
            c(s.D.P(1).Grave.Any(x => x.Name == "Mystical Space Typhoon"), "Tribute Summon destroys the Set card");
        });

        T("Breaker the Magical Warrior", c =>
        {
            var s = new Sc(new[] { "Breaker the Magical Warrior" }, new[] { "Mystical Space Typhoon" }, classic: false);
            s.EndTurn().Do(Act.SetSpell, "Mystical Space Typhoon").EndTurn();
            s.Do(Act.Summon, "Breaker the Magical Warrior").PassAll();
            var b = s.Mon(0, "Breaker the Magical Warrior")!;
            c(s.D.Atk(b) == 1900, $"Normal Summoned: counter, 1900 ATK ({s.D.Atk(b)})");
            s.Do(Act.Activate, "Breaker the Magical Warrior").Pick("Mystical Space Typhoon").PassAll();
            c(s.D.Atk(b) == 1600 && s.D.P(1).Grave.Any(x => x.Name == "Mystical Space Typhoon"), $"counter removed, Set card destroyed ({s.D.Atk(b)})");
        });

        T("Emergency Provisions", c =>
        {
            var s = new Sc(new[] { "Emergency Provisions", "Mystical Space Typhoon", "Mystical Space Typhoon" }, none, classic: false);
            s.Do(Act.SetSpell, "Mystical Space Typhoon").PassAll().Do(Act.SetSpell, "Mystical Space Typhoon").PassAll();
            s.Do(Act.Activate, "Emergency Provisions").Pick("Mystical Space Typhoon", "Mystical Space Typhoon").PassAll();
            c(s.D.P(0).Lp == 10000, $"2 sent: +2000 (LP {s.D.P(0).Lp})");
        });

        T("Card of Sanctity", c =>
        {
            var s = new Sc(new[] { "Card of Sanctity", "Mystical Space Typhoon", Neo }, none, classic: false);
            Put(s, 0, Neo);
            s.EndTurn().EndTurn();
            int hand = s.D.P(0).Hand.Count;
            s.Do(Act.Activate, "Card of Sanctity").PassAll();
            c(s.D.P(0).Hand.Count == 2 && !s.D.P(0).MonstersOnField.Any() && s.D.P(0).Banished.Count == hand, $"hand+field banished, hand now 2 ({s.D.P(0).Hand.Count}, banished {s.D.P(0).Banished.Count})");
            var s2 = new Sc(new[] { "Card of Sanctity" }, none, classic: false);
            c(!s2.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card?.Name == "Card of Sanctity"), "needs at least 1 card on the field (min. 1 from each)");
        });

        T("Cyber Dragon", c =>
        {
            var s = new Sc(new[] { "Cyber Dragon" }, new[] { Neo }, classic: false);
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == "Cyber Dragon"), "no Special Summon with an empty field");
            Put(s, 1, Neo);
            c(s.D.MainOptions(0, true).Any(o => o.Act == Act.Special && o.Card?.Name == "Cyber Dragon"), "Special Summon when only the opponent has a monster");
            Put(s, 0, Elf);
            c(!s.D.MainOptions(0, true).Any(o => o.Act == Act.Special && o.Card?.Name == "Cyber Dragon"), "not while you control a monster");
        });

        T("Power Bond", c =>
        {
            var s = new Sc(new[] { "Power Bond", "Cyber Dragon", "Cyber Dragon" }, none, classic: false, extra0: new[] { "Cyber Twin Dragon" });
            s.Do(Act.Activate, "Power Bond").PassAll();
            while (s.Has(Ask.Pick)) s.Pick(s.D.Pending!.Options[0].Card!.Name);
            s.AttackPos().PassAll();
            var ctd = s.Mon(0, "Cyber Twin Dragon");
            c(ctd != null && s.D.Atk(ctd) == 5600, $"Cyber Twin Dragon at 5600 ATK ({(ctd == null ? "none" : s.D.Atk(ctd))})");
            s.EndTurn();
            c(s.D.P(0).Lp == 8000 - 2800, $"End Phase: 2800 damage (LP {s.D.P(0).Lp})");
        });

        T("Instant Fusion", c =>
        {
            var s = new Sc(new[] { "Instant Fusion", "Instant Fusion" }, none, classic: false, extra0: new[] { "Flame Swordsman" });
            s.Do(Act.Activate, "Instant Fusion").PassAll();
            while (s.Has(Ask.Pick)) s.Pick("Flame Swordsman");
            s.AttackPos().PassAll();
            c(s.Mon(0, "Flame Swordsman") != null && s.D.P(0).Lp == 7000, $"Level 5 Fusion summoned for 1000 LP (LP {s.D.P(0).Lp})");
            c(!s.D.MainOptions(0, true).Any(o => o.Act == Act.Activate && o.Card?.Name == "Instant Fusion"), "only 1 Instant Fusion per turn");
            s.EndTurn();
            c(s.Mon(0, "Flame Swordsman") == null, "destroyed in the End Phase");
        });

        T("Mind Control", c =>
        {
            var s = new Sc(new[] { "Mind Control", "Summoned Skull" }, new[] { Neo }, classic: false);
            var neo = Put(s, 1, Neo, set: true);
            s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Mind Control").Pick(Neo).PassAll();
            c(neo.Controller == 0, "control of a face-down monster taken");
            c(!s.D.MainOptions(0, true).Any(o => o.Act == Act.Summon && o.Card?.Name == "Summoned Skull"), "can't be Tributed");
            s.EndTurn();
            c(neo.Controller == 1, "returned in the End Phase");
            var s2 = new Sc(new[] { "Mind Control" }, new[] { Neo }, classic: false);
            var up = Put(s2, 1, Neo);
            s2.EndTurn().EndTurn().Do(Act.Activate, "Mind Control").Pick(Neo).PassAll();
            c(!s2.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "can't attack (no Battle Phase offered: it is the only monster)");
        });

        T("Nightmare Wheel", c =>
        {
            // destroyed by an effect
            var s = new Sc(new[] { "Nightmare Wheel", "Raigeki" }, new[] { Elf }, classic: false);
            s.Do(Act.SetSpell, "Nightmare Wheel");
            s.EndTurn(); Put(s, 1, Elf); s.EndTurn();
            s.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll();
            c(s.D.P(0).SpellsOnField.Any(x => x.Name == "Nightmare Wheel"), "stays on the field after resolving");
            s.Do(Act.Activate, "Raigeki").PassAll();
            c(s.D.P(0).Grave.Any(x => x.Name == "Nightmare Wheel"), $"destroyed when its target is destroyed by an effect (field: {string.Join(", ", s.D.P(0).SpellsOnField.Select(x => x.Name))})");
            // destroyed by battle
            var b = new Sc(new[] { "Nightmare Wheel", "Summoned Skull" }, new[] { Elf }, classic: false);
            b.Do(Act.SetSpell, "Nightmare Wheel");
            b.EndTurn(); Put(b, 1, Elf, set: false); b.EndTurn();
            Put(b, 0, "Summoned Skull"); b.D.RefreshPrompt();
            b.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll();
            b.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Summoned Skull", Elf).PassAll();
            c(b.D.P(0).Grave.Any(x => x.Name == "Nightmare Wheel"), $"destroyed when its target is destroyed by battle (field: {string.Join(", ", b.D.P(0).SpellsOnField.Select(x => x.Name))})");
            // returned to the hand, classic rules too
            foreach (var classic in new[] { false, true })
            {
                var h = new Sc(new[] { "Nightmare Wheel", "Compulsory Evacuation Device" }, new[] { Elf }, classic: classic);
                h.Do(Act.SetSpell, "Nightmare Wheel").Do(Act.SetSpell, "Compulsory Evacuation Device");
                h.EndTurn(); Put(h, 1, Elf); h.EndTurn();
                h.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll();
                h.Do(Act.Activate, "Compulsory Evacuation Device").Pick(Elf).PassAll();
                c(h.D.P(0).Grave.Any(x => x.Name == "Nightmare Wheel"), $"classic={classic}: destroyed when its target returns to the hand (field: {string.Join(", ", h.D.P(0).SpellsOnField.Select(x => x.Name))})");
            }
            // tributed by its controller
            var t = new Sc(new[] { "Nightmare Wheel" }, new[] { Elf, "Summoned Skull" }, classic: false);
            t.Do(Act.SetSpell, "Nightmare Wheel");
            t.EndTurn(); Put(t, 1, Elf); t.EndTurn();
            t.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll();
            t.EndTurn(); t.D.RefreshPrompt();
            t.Do(Act.Summon, "Summoned Skull");
            while (t.Has(Ask.Pick)) t.Pick(Elf);
            t.AttackPos().PassAll();
            c(t.D.P(0).Grave.Any(x => x.Name == "Nightmare Wheel"), $"destroyed when its target is Tributed (field: {string.Join(", ", t.D.P(0).SpellsOnField.Select(x => x.Name))}; P1 mon: {string.Join(", ", t.D.P(1).MonstersOnField.Select(x => x.Name))})");
            // player 1 owns the Wheel
            var o = new Sc(new[] { Elf, "Dark Hole" }, new[] { "Nightmare Wheel" }, classic: false);
            Put(o, 0, Elf); o.EndTurn();
            o.Do(Act.SetSpell, "Nightmare Wheel"); o.EndTurn(); o.EndTurn();
            o.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll();
            c(o.D.P(1).SpellsOnField.Any(x => x.Name == "Nightmare Wheel" && x.FaceUp), $"P1's Wheel active ({o.D.Pending})");
            o.EndTurn();
            o.Do(Act.Activate, "Dark Hole").PassAll();
            c(o.D.P(1).Grave.Any(x => x.Name == "Nightmare Wheel"), $"P1's Wheel destroyed with its target (field: {string.Join(", ", o.D.P(1).SpellsOnField.Select(x => x.Name))})");
            // Wheel already on my monster, then the rival's Torrential Tribute on my next summon
            var w = new Sc(new[] { Elf, Elf }, new[] { "Nightmare Wheel", "Torrential Tribute" }, classic: false);
            Put(w, 0, Elf); w.EndTurn();
            w.Do(Act.SetSpell, "Nightmare Wheel").Do(Act.SetSpell, "Torrential Tribute"); w.EndTurn(); w.EndTurn();
            w.Do(Act.Activate, "Nightmare Wheel").Pick(Elf).PassAll(); w.EndTurn();
            w.Do(Act.Summon, Elf).AttackPos(); Until(w, "Torrential Tribute").PassAll();
            c(w.D.P(1).Grave.Any(x => x.Name == "Nightmare Wheel"), "destroyed when Torrential Tribute destroys its target");
            // playtest 2026-11-29 (Marik): Wheel chain link 1 on my summon, Torrential Tribute link 2 - the target is gone before the Wheel resolves
            var q = new Sc(new[] { Elf }, new[] { "Nightmare Wheel", "Torrential Tribute" }, classic: false);
            q.EndTurn();
            q.Do(Act.SetSpell, "Nightmare Wheel").Do(Act.SetSpell, "Torrential Tribute"); q.EndTurn();
            q.Do(Act.Summon, Elf).AttackPos(); Until(q, "Nightmare Wheel").Pick(Elf); Until(q, "Torrential Tribute").PassAll();
            c(q.D.P(1).Grave.Any(x => x.Name == "Nightmare Wheel"), $"no target left when it resolves: it does not stay on the field (field: {string.Join(", ", q.D.P(1).SpellsOnField.Select(x => x.Name))})");
        });

        // Cards that bind one target and go with it: the target bounced in a chain before they resolve.
        T("Bind cards, target gone", c =>
        {
            foreach (var (card, mon, mine) in new[] { ("Nightmare Wheel", Elf, false), ("Spellbinding Circle", Elf, false), ("Shadow Spell", Elf, false),
                ("Rare Metalmorph", "Mechanicalchaser", false), ("Battle-Scarred", "Archfiend Soldier", true) })
            {
                var s = new Sc(new[] { card, mon }, new[] { mon, "Compulsory Evacuation Device" }, classic: false);
                s.Do(Act.SetSpell, card); s.EndTurn();
                s.Do(Act.SetSpell, "Compulsory Evacuation Device"); s.EndTurn();
                Put(s, mine ? 0 : 1, mon); s.D.RefreshPrompt();
                s.Do(Act.Activate, card).Pick(mon);
                Until(s, "Compulsory Evacuation Device").Pick(mon).PassAll();
                var b = s.D.P(0).Grave.Concat(s.D.P(0).SpellsOnField).First(x => x.Name == card);
                c(b.Loc == Loc.Grave, $"{card}: leaves the field when its target is gone before it resolves (at {b.Loc})");
            }
            // still works when the target stays
            foreach (var (card, mon, mine) in new[] { ("Spellbinding Circle", Elf, false), ("Shadow Spell", Elf, false), ("Rare Metalmorph", "Mechanicalchaser", false), ("Battle-Scarred", "Archfiend Soldier", true) })
            {
                var s = new Sc(new[] { card, mon }, new[] { mon }, classic: false);
                s.Do(Act.SetSpell, card); s.EndTurn(); s.EndTurn();
                Put(s, mine ? 0 : 1, mon); s.D.RefreshPrompt();
                s.Do(Act.Activate, card).Pick(mon).PassAll();
                c(s.D.P(0).SpellsOnField.Any(x => x.Name == card && x.FaceUp), $"{card}: stays with a target");
            }
            // Mask of Dispel: the face-up Spell it targets destroyed in the chain
            var m = new Sc(new[] { "Mask of Dispel" }, new[] { "Mystical Space Typhoon", "Messenger of Peace" }, classic: false);
            m.Do(Act.SetSpell, "Mask of Dispel"); m.EndTurn();
            m.Do(Act.Activate, "Messenger of Peace").PassAll().Do(Act.SetSpell, "Mystical Space Typhoon"); m.EndTurn();
            m.Do(Act.Activate, "Mask of Dispel").Pick("Messenger of Peace");
            Until(m, "Mystical Space Typhoon").Pick("Messenger of Peace").PassAll();
            var md = m.D.P(0).Grave.Concat(m.D.P(0).SpellsOnField).First(x => x.Name == "Mask of Dispel");
            c(md.Loc == Loc.Grave, $"Mask of Dispel: leaves the field when its Spell is gone before it resolves (at {md.Loc})");
        });

        T("Soul Charge", c =>
        {
            var s = new Sc(new[] { "Soul Charge", "Soul Charge" }, none, classic: false);
            Gy(s, 0, Elf); Gy(s, 0, Elf);
            s.EndTurn().EndTurn();
            s.Do(Act.Activate, "Soul Charge");
            while (s.Has(Ask.Pick)) s.D.Submit(new Command(0, Enumerable.Range(0, s.D.Pending!.Options.Count(o => o.Card != null)).ToArray()));
            while (s.Has(Ask.Position) || s.Has(Ask.Respond)) { s.AttackPos(); s.PassAll(); }
            c(s.D.P(0).MonstersOnField.Count() == 2 && s.D.P(0).Lp == 6000, $"2 revived, 2000 LP lost (LP {s.D.P(0).Lp})");
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.ToBattle), "no Battle Phase this turn");
            var s2 = new Sc(new[] { "Soul Charge", Neo }, none, classic: false);
            Gy(s2, 0, Elf);
            Put(s2, 0, Neo);
            s2.EndTurn().EndTurn().Do(Act.ToBattle).PassAll().Do(Act.ToMain2).PassAll();
            c(!s2.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Soul Charge"), "can't be activated in Main Phase 2 (ruling)");
        });

        T("Rope of Life", c =>
        {
            var s = new Sc(new[] { "Rope of Life", Elf, Elf }, new[] { Neo }, classic: false);
            var elf = Put(s, 0, Elf); elf.Defense = false;
            s.Do(Act.SetSpell, "Rope of Life").PassAll();
            Put(s, 1, Neo);
            s.EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, Elf);
            Until(s, "Rope of Life");
            while (s.Has(Ask.Pick)) s.Pick(Elf);
            s.PassAll().AttackPos().PassAll();
            c(elf.Loc == Loc.Monster && s.D.Atk(elf) == 1600 && s.D.P(0).Hand.Count == 0, $"revived at 1600 ATK, whole hand discarded (ATK {s.D.Atk(elf)}, hand {s.D.P(0).Hand.Count})");
        });

        T("Hallowed Life Barrier", c =>
        {
            var s = new Sc(new[] { "Hallowed Life Barrier", Elf, "Power Bond", "Cyber Dragon", "Cyber Dragon" }, new[] { Neo }, classic: false, extra0: new[] { "Cyber Twin Dragon" });
            s.Do(Act.SetSpell, "Hallowed Life Barrier").PassAll().EndTurn();
            Put(s, 1, Neo);
            s.EndTurn();
            // Own turn: Barrier, then Power Bond; its End Phase damage comes from your own card, so it still applies.
            s.Do(Act.Activate, "Hallowed Life Barrier");
            while (s.Has(Ask.Pick)) s.Pick(Elf);
            s.PassAll().Do(Act.Activate, "Power Bond").PassAll();
            while (s.Has(Ask.Pick)) s.Pick(s.D.Pending!.Options[0].Card!.Name);
            s.AttackPos().PassAll().EndTurn();
            c(s.D.P(0).Lp == 8000 - 2800, $"Power Bond's damage (your own card) still applies (LP {s.D.P(0).Lp})");
            var s2 = new Sc(new[] { "Hallowed Life Barrier", Elf }, new[] { Neo }, classic: false);
            s2.Do(Act.SetSpell, "Hallowed Life Barrier").PassAll();
            Put(s2, 1, Neo);
            s2.EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "direct");
            Until(s2, "Hallowed Life Barrier");
            while (s2.Has(Ask.Pick)) s2.Pick(Elf);
            s2.PassAll();
            c(s2.D.P(0).Lp == 8000, $"no damage from the opponent's attack (LP {s2.D.P(0).Lp})");
        });

        T("Necro Gardna", c =>
        {
            var s = new Sc(new[] { "Necro Gardna" }, new[] { Neo }, classic: false);
            Gy(s, 0, "Necro Gardna");
            Put(s, 1, Neo);
            s.EndTurn().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "direct");
            Until(s, "Necro Gardna").PassAll();
            c(s.D.P(0).Lp == 8000 && s.D.P(0).Banished.Any(x => x.Name == "Necro Gardna"), $"attack negated (LP {s.D.P(0).Lp})");
        });

        T("Magical Scientist", c =>
        {
            var s = new Sc(new[] { "Magical Scientist" }, none, classic: false, extra0: new[] { "Flame Swordsman" });
            Put(s, 0, "Magical Scientist");
            s.EndTurn().EndTurn().Do(Act.Activate, "Magical Scientist").PassAll();
            while (s.Has(Ask.Pick)) s.Pick("Flame Swordsman");
            s.AttackPos().PassAll();
            var fs = s.Mon(0, "Flame Swordsman");
            c(fs != null && s.D.P(0).Lp == 7000, $"Fusion summoned for 1000 LP (LP {s.D.P(0).Lp})");
            s.Do(Act.ToBattle).PassAll();
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Attack && o.Card == fs && o.Target == null), "can't attack directly");
            s.EndTurn();
            c(fs!.Loc == Loc.Extra, $"returned to the Fusion Deck at end of turn ({fs.Loc})");
        });

        T("Rescue Cat", c =>
        {
            var s = new Sc(new[] { Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf, "Rescue Cat", "Silver Fang", "Silver Fang" }, none, classic: false);
            var cat = Put(s, 0, "Rescue Cat");
            s.EndTurn().EndTurn().Do(Act.Activate, "Rescue Cat").PassAll();
            while (s.Has(Ask.Pick)) s.D.Submit(new Command(0, new[] { 0, 1 }));
            while (s.Has(Ask.Position) || s.Has(Ask.Respond)) { s.AttackPos(); s.PassAll(); }
            c(s.D.P(0).MonstersOnField.Count(x => x.Name == "Silver Fang") == 2 && cat.Loc == Loc.Grave, "2 Level 3 Beasts from the Deck");
            s.EndTurn();
            c(s.D.P(0).Grave.Count(x => x.Name == "Silver Fang") == 2, "destroyed in the End Phase");
        });

        // ---- family: Amazoness / Ancient Gear / Arcana Force (cards the user flagged WRONG)

        T("Amazoness Call", c =>
        {
            var s = new Sc(new[] { "Amazoness Paladin", Neo, "Amazoness Call", Elf }, new[] { Elf, Elf }, classic: false);
            Gy(s, 0, "Amazoness Call");
            var pal = Put(s, 0, "Amazoness Paladin"); var neo = Put(s, 0, Neo);
            Put(s, 1, Elf).Defense = false; Put(s, 1, Elf).Defense = false;
            s.EndTurn().EndTurn().Do(Act.Activate, "Amazoness Call");
            while (s.Has(Ask.Pick)) s.Pick("Amazoness Paladin");
            s.PassAll().Do(Act.Summon, Elf).AttackPos().PassAll().Do(Act.ToBattle).PassAll();
            var o = s.D.Pending!.Options;
            c(o.Count(x => x.Act == Act.Attack && x.Card == pal) == 2, $"Paladin can attack each opponent monster ({o.Count(x => x.Act == Act.Attack && x.Card == pal)})");
            c(!o.Any(x => x.Act == Act.Attack && x.Card != pal), "no other monster can attack, including one Summoned after: " + string.Join(",", o.Where(x => x.Act == Act.Attack && x.Card != pal).Select(x => x.Card!.Name).Distinct()));
        });

        T("Ultimate Ancient Gear Golem", c =>
        {
            var s = new Sc(new[] { "Dark Hole", "Ancient Gear Golem" }, none, classic: false, extra0: new[] { "Ultimate Ancient Gear Golem" });
            var agg = Gy(s, 0, "Ancient Gear Golem");
            Put(s, 0, "Ultimate Ancient Gear Golem");
            s.EndTurn().EndTurn().Do(Act.Activate, "Dark Hole").PassAll();
            bool asked = s.Has(Ask.YesNo) && s.D.Pending!.Text.Contains("Ancient Gear Golem");
            c(asked, $"asked to Special Summon Ancient Gear Golem when destroyed ({s.D.Pending})");
            if (asked) { s.Yes(); while (s.Has(Ask.Pick)) s.Pick("Ancient Gear Golem"); s.AttackPos().PassAll(); }
            c(agg.Loc == Loc.Monster, "Ancient Gear Golem revived ignoring its conditions");
        });

        T("Arcana Force EX - The Dark Ruler", c =>
        {
            var ruler = new Sc(new[] { "Dark Hole", "Mystical Space Typhoon", "Arcana Force EX - The Dark Ruler" }, new[] { "Mystical Space Typhoon" }, classic: false);
            var r = Put(ruler, 0, "Arcana Force EX - The Dark Ruler"); r.Vars["arcana"] = 2;   // Tails
            ruler.Do(Act.SetSpell, "Mystical Space Typhoon").PassAll().EndTurn().Do(Act.SetSpell, "Mystical Space Typhoon").PassAll().EndTurn();
            ruler.Do(Act.Activate, "Dark Hole").PassAll();
            while (ruler.Has(Ask.YesNo)) ruler.Yes();
            ruler.PassAll();
            c(r.Loc == Loc.Grave, "destroyed by Dark Hole");
            c(!ruler.D.P(0).SpellsOnField.Any() && !ruler.D.P(1).SpellsOnField.Any(), $"Tails: destroyed -> all cards on the field destroyed ({string.Join(",", ruler.D.FieldCards)})");
        });

        T("Arcana Force EX - The Light Ruler", c =>
        {
            var s = new Sc(new[] { "Arcana Force EX - The Light Ruler" }, new[] { "Mind Control" }, classic: false);
            var r = Put(s, 0, "Arcana Force EX - The Light Ruler"); r.Vars["arcana"] = 2;   // Tails
            s.EndTurn().Do(Act.Activate, "Mind Control").Pick("Arcana Force EX - The Light Ruler").PassAll();
            while (s.Has(Ask.YesNo)) s.Yes();
            s.PassAll();
            c(r.Controller == 0 && s.D.Atk(r) == 3000 && s.D.P(1).Grave.Any(x => x.Name == "Mind Control"), $"Tails: targeted -> loses 1000, Mind Control negated and destroyed (ctrl {r.Controller}, ATK {s.D.Atk(r)})");
        });

        // ---- family: Cyber Dragon / Cyber Angel

        T("Cybernetic Hidden Technology", c =>
        {
            var s = new Sc(new[] { "Cybernetic Hidden Technology", "Cyber Dragon" }, new[] { Neo }, classic: false);
            var cd = Put(s, 0, "Cyber Dragon");
            s.Do(Act.SetSpell, "Cybernetic Hidden Technology").PassAll();
            Put(s, 1, Neo);
            s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Cyber Dragon");
            Until(s, "Cybernetic Hidden Technology");                       // flips the Continuous Trap face-up
            s.Respond("Cybernetic Hidden Technology");                      // chain its effect onto it
            while (s.Has(Ask.Pick)) s.Pick("Cyber Dragon");
            s.PassAll();
            c(s.D.P(1).Grave.Any(x => x.Name == Neo) && cd.Loc == Loc.Grave, $"Cyber Dragon sent, attacker destroyed (Neo {s.D.P(1).MonstersOnField.Any()}, CD {cd.Loc})");
        });

        T("Cyber Angel Benten", c =>
        {
            var s = new Sc(new[] { "Machine Angel Ritual", "Cyber Angel Dakini", "Cyber Angel Benten", "Cyber Petit Angel", Elf, "Cyber Angel Idaten", Elf, "Cyber Petit Angel" }, none, classic: false);
            s.Do(Act.Activate, "Machine Angel Ritual").PassAll();
            while (s.Has(Ask.Pick) && s.D.Pending!.Options.Any(o => o.Card?.Name == "Cyber Angel Dakini")) s.Pick("Cyber Angel Dakini");
            while (s.Has(Ask.Pick) && s.D.Pending!.Text.StartsWith("Tribute")) s.Pick(s.D.Pending.Options.Any(o => o.Card?.Name == "Cyber Angel Benten") ? "Cyber Angel Benten" : "Cyber Petit Angel");
            bool asked = false;
            for (int i = 0; i < 12 && s.D.Pending is { Kind: not Ask.Main } p; i++)
            {
                if (p.Kind == Ask.YesNo) { asked |= p.Text.Contains("LIGHT Fairy"); s.Yes(); }
                else if (p.Kind == Ask.Pick) s.D.Submit(new Command(p.Player, new[] { 0 }));
                else if (p.Kind == Ask.Position) s.AttackPos();
                else s.Pass();
            }
            c(asked, "Tributed from the hand for a Ritual Summon: offers the LIGHT Fairy search");
        });

        T("The First Sarcophagus", c =>
        {
            var s = new Sc(new[] { "The First Sarcophagus", "The Second Sarcophagus" }, new[] { "Mystical Space Typhoon" }, classic: false);
            var second = s.D.P(0).Hand.Concat(s.D.P(0).Deck).First(x => x.Name == "The Second Sarcophagus");
            s.Do(Act.SetSpell, "The First Sarcophagus").PassAll().EndTurn().EndTurn();
            s.Do(Act.Activate, "The First Sarcophagus").PassAll().EndTurn().EndTurn();   // P1's End Phase: Second is placed
            c(second.Loc == Loc.Spell && second.FaceUp, $"Second Sarcophagus placed in your opponent's End Phase ({second.Loc})");
            s.EndTurn();
            s.Do(Act.Activate, "Mystical Space Typhoon").Pick("The Second Sarcophagus").PassAll();
            c(s.D.P(0).Grave.Any(x => x.Name == "The First Sarcophagus"), "one Sarcophagus removed: the others go to the GY");
        });

        T("Union Attack", c =>
        {
            var s = new Sc(new[] { "Union Attack", Neo, Neo }, new[] { Elf }, classic: false);
            var a = Put(s, 0, Neo); var b = Put(s, 0, Neo);
            Put(s, 1, Elf).Defense = false;
            s.EndTurn().EndTurn().Do(Act.Activate, "Union Attack").Pick(Neo).PassAll().Do(Act.ToBattle).PassAll();
            var hit = s.D.Pending!.Options.FirstOrDefault(o => o.Act == Act.Attack && o.Target?.Name == Elf)?.Card;
            c(hit != null && s.D.Atk(hit) == 3400, $"target gains the other monster's ATK in the Battle Phase ({(hit == null ? "-" : s.D.Atk(hit))})");
            c(!s.D.Pending.Options.Any(o => o.Act == Act.Attack && o.Card != hit), "the other Attack Position monster can't attack");
            s.Do(Act.Attack, hit!.Name, Elf).PassAll();
            c(s.D.P(1).Lp == 8000 && s.D.P(1).Grave.Any(x => x.Name == Elf), $"no battle damage to the opponent (LP {s.D.P(1).Lp})");
        });

        // ---- 2026-11-01 overnight pass (activation audit + lab questions)

        // ---- 2026-11-02: staple cards the random-board sweep never saw activatable
        void Offered(Action<bool, string> c, Sc s, string card, string why) =>
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == card), $"{card} offered: {why} ({string.Join(", ", s.D.Pending.Options.Take(12))})");
        const string Avian = "Elemental HERO Avian", Burst = "Elemental HERO Burstinatrix", Wingman = "Elemental HERO Flame Wingman";
        T("Power Bond", c =>
        {
            var s = new Sc(new[] { "Power Bond", "Cyber Dragon", "Cyber Dragon" }, none, classic: false, extra0: new[] { "Cyber Twin Dragon" });
            Offered(c, s, "Power Bond", "2 Cyber Dragon in hand, Cyber Twin Dragon in the Extra Deck");
        });
        T("Level Up!", c =>
        {
            var s = new Sc(new[] { "Level Up!", Elf, Elf, Elf, Elf, "Armed Dragon LV3", "Armed Dragon LV5" }, none, classic: false);
            Put(s, 0, "Armed Dragon LV3"); s.D.RefreshPrompt();
            Offered(c, s, "Level Up!", "face-up Armed Dragon LV3, LV5 in the Deck");
        });
        T("Super Polymerization", c =>
        {
            var s = new Sc(new[] { "Super Polymerization", Elf, Elf, Elf, Elf, Avian, Burst }, none, classic: false, extra0: new[] { Wingman });
            Put(s, 0, Avian); Put(s, 0, Burst); s.D.RefreshPrompt();
            Offered(c, s, "Super Polymerization", "Avian + Burstinatrix on the field, a card to discard, Flame Wingman in the Extra Deck");
        });
        T("Miracle Fusion", c =>
        {
            var s = new Sc(new[] { "Miracle Fusion", Elf, Elf, Elf, Elf, Avian, Burst }, none, classic: false, extra0: new[] { Wingman });
            Put(s, 0, Avian); Gy(s, 0, Burst); s.D.RefreshPrompt();
            Offered(c, s, "Miracle Fusion", "Avian on the field + Burstinatrix in the GY, Flame Wingman in the Extra Deck");
        });
        T("Double Fusion", c =>
        {
            var s = new Sc(new[] { "Double Fusion", Avian, Burst }, none, classic: false, extra0: new[] { Wingman });
            Offered(c, s, "Double Fusion", "Avian + Burstinatrix in hand, Flame Wingman in the Extra Deck");
        });
        T("Des Croaking", c =>
        {
            var s = new Sc(new[] { "Des Croaking", Elf, Elf, Elf, Elf, "Des Frog", "Des Frog", "Des Frog" }, new[] { Elf }, classic: false);
            Put(s, 0, "Des Frog"); Put(s, 0, "Des Frog"); Put(s, 0, "Des Frog"); s.D.RefreshPrompt();
            Offered(c, s, "Des Croaking", "3 face-up Des Frog");
        });

        T("King of the Swamp", c =>
        {
            var s = new Sc(new[] { "King of the Swamp", Elf, Elf, Elf, Elf, Elf, "Polymerization" }, none, classic: false);
            Offered(c, s, "King of the Swamp", "in hand, Polymerization in the Deck");
        });
        T("Fenrir", c =>
        {
            var water = CardDb.Shared.ByIdx.Values.First(d => d.IsMonster && !d.IsFusion && d.Attribute == "WATER" && d.PackMask != 0).Name;
            var s = new Sc(new[] { "Fenrir", Elf, Elf, Elf, Elf, water, water }, none, classic: false);
            Gy(s, 0, water); Gy(s, 0, water); s.D.RefreshPrompt();
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == "Fenrir"), $"Special Summon offered with 2 WATER ({water}) in the GY ({string.Join(", ", s.D.Pending.Options.Take(12))})");
        });
        T("Exploder Dragon", c =>
        {
            var s = new Sc(new[] { "Exploder Dragon" }, new[] { "Battle Ox" }, classic: false);
            Put(s, 0, "Exploder Dragon");
            s.EndTurn(); Put(s, 1, "Battle Ox"); s.EndTurn();
            s.PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Exploder Dragon", "Battle Ox").PassAll();
            c(s.D.P(1).Grave.Any(x => x.Name == "Battle Ox") && s.D.P(0).Grave.Any(x => x.Name == "Exploder Dragon"), "destroyed by battle, takes the attacker with it");
        });
        T("Reflect Bounder", c =>
        {
            var s = new Sc(new[] { "Reflect Bounder" }, new[] { "Battle Ox" }, classic: false);
            Put(s, 0, "Reflect Bounder");
            s.EndTurn(); Put(s, 1, "Battle Ox"); s.D.RefreshPrompt();
            s.PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Battle Ox", "Reflect Bounder").PassAll();
            c(s.D.P(1).Lp == 8000 - 1700, $"the attacker's controller takes its ATK (LP {s.D.P(1).Lp})");
        });
        T("Marshmallon", c =>
        {
            var s = new Sc(new[] { "Marshmallon" }, new[] { "Battle Ox" }, classic: false);
            Put(s, 0, "Marshmallon", set: true);
            s.EndTurn(); Put(s, 1, "Battle Ox"); s.D.RefreshPrompt();
            s.PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Battle Ox", "Marshmallon").PassAll();
            c(s.D.P(1).Lp == 7000 && s.Mon(0, "Marshmallon") != null, $"set Marshmallon attacked: 1000 to the attacker, not destroyed (LP {s.D.P(1).Lp})");
        });

        T("Over Destiny", c =>
        {
            var s = new Sc(new[] { "Over Destiny", Elf, Elf, Elf, Elf, "Destiny HERO - Dogma", "Destiny HERO - Doom Lord" }, none, classic: false);
            Gy(s, 0, "Destiny HERO - Dogma");
            s.D.RefreshPrompt();
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Over Destiny"), $"offered with Dogma (Level 8) in the GY and Doom Lord (Level 3) in the Deck ({string.Join(", ", s.D.Pending.Options)})");
        });

        T("Spellbinding Circle", c =>
        {
            var s = new Sc(new[] { "Spellbinding Circle" }, new[] { Elf }, classic: false);
            s.Do(Act.SetSpell, "Spellbinding Circle");
            s.EndTurn();
            Put(s, 1, Elf, set: true);
            s.EndTurn();
            c(!s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Spellbinding Circle"), "not activatable with only a face-down monster to bind");
            s.D.P(1).MonstersOnField.First().FaceUp = true;
            s.D.RefreshPrompt();
            c(s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Spellbinding Circle"), "activatable on a face-up monster");
        });

        T("Armed Dragon LV3", c =>
        {
            var s = new Sc(new[] { "Armed Dragon LV3", "Armed Dragon LV5" }, none, classic: false);
            Put(s, 0, "Armed Dragon LV3");
            s.EndTurn().EndTurn();
            c(s.D.Pending is { Kind: Ask.YesNo } p && p.Text.Contains("LV5"), $"asked in your Standby Phase ({s.D.Pending})");
            if (s.D.Pending?.Kind != Ask.YesNo) return;
            s.Yes();
            if (s.D.Pending is { Kind: Ask.Pick }) s.Pick("Armed Dragon LV5");
            s.AttackPos().PassAll();
            c(s.Mon(0, "Armed Dragon LV5") != null && s.D.P(0).Grave.Any(x => x.Name == "Armed Dragon LV3"), "LV3 sent, LV5 Special Summoned");
        });

        T("Armed Dragon LV5", c =>
        {
            var s = new Sc(new[] { "Armed Dragon LV5", "Armed Dragon LV7" }, new[] { Elf }, classic: false);
            Put(s, 0, "Armed Dragon LV5");
            s.EndTurn();
            Put(s, 1, Elf);
            s.EndTurn();
            s.PassAll();
            if (s.D.Pending?.Kind == Ask.Main) s.Do(Act.ToBattle);
            s.PassAll().Do(Act.Attack, "Armed Dragon LV5", Elf).PassAll();
            c(s.D.P(1).Grave.Any(x => x.Name == Elf), "LV5 destroyed Mystical Elf by battle");
            s.PassAll(); if (s.D.Pending?.Kind == Ask.Battle) s.Do(Act.ToMain2); s.PassAll().Do(Act.EndTurn); s.PassAll();
            c(s.D.Pending is { Kind: Ask.YesNo } p && p.Text.Contains("LV7"), $"asked in your End Phase ({s.D.Pending})");
            if (s.D.Pending?.Kind != Ask.YesNo) return;
            s.Yes();
            if (s.D.Pending is { Kind: Ask.Pick }) s.Pick("Armed Dragon LV7");
            s.AttackPos().PassAll();
            c(s.Mon(0, "Armed Dragon LV7") != null, "LV7 Special Summoned");
        });

        T("Armed Dragon LV7", c =>
        {
            var s = new Sc(new[] { "Armed Dragon LV7", Neo }, new[] { Elf }, classic: false);
            Put(s, 0, "Armed Dragon LV7");
            s.EndTurn();
            Put(s, 1, Elf, set: true);
            s.EndTurn();
            s.Do(Act.Activate, "Armed Dragon LV7").Pick(Neo).PassAll();
            c(s.D.P(1).Grave.Any(x => x.Name == Elf), "face-down 800 ATK monster destroyed by sending a 1700 ATK monster");
            var s2 = new Sc(new[] { "Armed Dragon LV7", Neo }, none, classic: false);
            Put(s2, 0, "Armed Dragon LV7");
            s2.EndTurn().EndTurn();
            c(!s2.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == "Armed Dragon LV7"), "not offered when the opponent controls no monsters");
        });

        T("Gaia Plate the Earth Giant", c =>
        {
            var s = new Sc(new[] { "Gaia Plate the Earth Giant", "Giant Soldier of Stone", "Giant Soldier of Stone" }, new[] { "Labyrinth Wall" }, classic: false);
            Put(s, 0, "Gaia Plate the Earth Giant");
            Gy(s, 0, "Giant Soldier of Stone"); Gy(s, 0, "Giant Soldier of Stone");
            s.EndTurn();
            var wall = Put(s, 1, "Labyrinth Wall"); wall.Defense = true;
            s.EndTurn();
            while (s.Has(Ask.YesNo) || s.Has(Ask.Pick)) { if (s.Has(Ask.YesNo)) s.Yes(); else s.Pick(s.D.Pending!.Options[0].Card!.Name); }
            s.PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Gaia Plate the Earth Giant", "Labyrinth Wall").PassAll();
            c(s.D.P(1).Grave.Any(x => x.Name == "Labyrinth Wall"), "3000 DEF halved to 1500 in damage calculation: destroyed by 2800");
        });

        T("Toon Kingdom", c =>
        {
            var s = new Sc(new[] { "Toon Alligator", "Toon Kingdom" }, new[] { Neo }, classic: false);
            var k = s.D.P(0).Hand.First(x => x.Name == "Toon Kingdom");
            s.D.P(0).Hand.Remove(k); s.D.Place(k, 0, Loc.Field); k.FaceUp = true;
            var t = Put(s, 0, "Toon Alligator"); t.Defense = false;
            Put(s, 1, Neo);
            s.EndTurn();
            int ban = s.D.P(0).Banished.Count;
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "Toon Alligator").PassAll();
            while (s.Has(Ask.YesNo)) s.Yes();
            s.PassAll();
            c(s.Mon(0, "Toon Alligator") != null && s.D.P(0).Banished.Count == ban + 1, "top card banished instead of the Toon being destroyed");
        });

        T("Darkbishop Archfiend", c =>
        {
            var s = new Sc(new[] { "Darkbishop Archfiend" }, none, classic: false);
            Put(s, 0, "Darkbishop Archfiend");
            s.D.P(0).Lp = 300;
            s.EndTurn().EndTurn();
            c(s.D.P(0).Grave.Any(x => x.Name == "Darkbishop Archfiend") && s.D.P(0).Lp == 300, $"can't pay 500 at 300 LP: destroyed (LP {s.D.P(0).Lp})");
            var s2 = new Sc(new[] { "Darkbishop Archfiend" }, none, classic: false);
            Put(s2, 0, "Darkbishop Archfiend");
            s2.EndTurn().EndTurn();
            c(s2.D.P(0).Lp == 7500 && s2.Mon(0, "Darkbishop Archfiend") != null, $"pays 500 otherwise (LP {s2.D.P(0).Lp})");
        });

        T("Gravekeeper's Watcher", c =>
        {
            c(Scripts.DiscardsOnResolve("Your opponent discards 1 random card."), "a resolving discard counts");
            c(!Scripts.DiscardsOnResolve("Discard 1 card; destroy 1 monster."), "a discard cost doesn't");
            c(!Scripts.DiscardsOnResolve("If this card is discarded to the GY: draw 1 card."), "a 'when discarded' trigger doesn't");
        });

        T("Ordeal of a Traveler", c =>
        {
            // Continuous Trap flipped in answer to the attack: it applies to that same attack (playtest 2026-11-28)
            var s = new Sc(new[] { "Ordeal of a Traveler" }, new[] { Neo }, classic: false);
            s.Do(Act.SetSpell, "Ordeal of a Traveler").EndTurn();
            s.Do(Act.Summon, Neo).AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, Neo, "direct");
            Until(s, "Ordeal of a Traveler");
            while (s.Has(Ask.Respond)) s.Pass();
            var p = s.D.Pending;
            c(p is { Kind: Ask.Choose, Player: 1 } && p.Text.StartsWith("Ordeal"), $"the attack it was flipped against asks the attacker to call (got {p})");
            s.Opt("Spell");   // hand is all Mystical Elf: wrong call
            while (s.Has(Ask.Respond)) s.Pass();
            c(s.D.P(1).Hand.Any(x => x.Name == Neo) && s.D.P(0).Lp == 8000, $"wrong call returns the attacker (LP {s.D.P(0).Lp})");
        });

        T("Infernal Dragon", c =>
        {
            // Attacks resets after the Battle Phase, so the End Phase check needs its own mark (playtest 2026-11-28)
            var s = new Sc(new[] { Neo }, new[] { "Infernal Dragon" }, classic: false);
            s.EndTurn();
            s.Do(Act.Summon, "Infernal Dragon").AttackPos().PassAll().EndTurn();
            c(s.Mon(1, "Infernal Dragon") != null, "stays when it did not attack");
            s.EndTurn();
            s.Do(Act.ToBattle).PassAll().Do(Act.Attack, "Infernal Dragon", "direct").PassAll().EndTurn();
            c(s.Mon(1, "Infernal Dragon") == null && s.D.P(1).Grave.Any(x => x.Name == "Infernal Dragon"), "destroyed in the End Phase after it attacked");
        });

        T("Ring of Destruction", c =>
        {
            // both at 0 LP at once is a draw, not a loss for whoever took the damage first (playtest 2026-11-29)
            var s = new Sc(new[] { "Ring of Destruction" }, new[] { Neo }, classic: false);
            s.Do(Act.SetSpell, "Ring of Destruction").EndTurn();
            s.D.P(0).Lp = 1000; s.D.P(1).Lp = 1000;
            s.Do(Act.Summon, Neo).AttackPos();
            s.Respond("Ring of Destruction").Pick(Neo);
            while (!s.D.Over && s.D.Pending is { Kind: Ask.Respond }) s.Pass();
            c(s.D.Over && s.D.Winner == -1, $"draw (over {s.D.Over}, winner {s.D.Winner}, {s.D.EndReason})");
        });

        T("Dragon Capture Jar", c =>
        {
            // in the hand it does nothing (playtest 2026-11-29: it turned a Summoned Dragon to Defense from the hand)
            var s = new Sc(new[] { "Dragon Capture Jar" }, new[] { "Luster Dragon" }, classic: false);
            s.EndTurn().Do(Act.Summon, "Luster Dragon").AttackPos().PassAll();
            c(s.Mon(1, "Luster Dragon") is { Attack: true }, "Dragon stays in Attack Position");
        });

        // ---- 3.0 expansion, Coin / dice (game/labs/01-coin-dice.bat)

        T("Fire Darts", c =>
        {
            static void EmptyHand(Player p) { foreach (var h in p.Hand.ToList()) { p.Hand.Remove(h); h.Loc = Loc.Deck; p.Deck.Add(h); } }
            // holding cards: never offered
            var s = new Sc(new[] { Neo }, new[] { "Fire Darts" }, classic: false);
            s.EndTurn().Do(Act.SetSpell, "Fire Darts").EndTurn().Do(Act.Summon, Neo);
            bool offered = false;
            while (s.Has(Ask.Respond)) { offered |= Offers(s, "Fire Darts"); s.Pass(); }
            c(!offered, "not offered while its controller holds cards");
            // empty hand: 3 dice x 100 = 300-1800 damage
            var s2 = new Sc(new[] { Neo }, new[] { "Fire Darts" }, classic: false);
            s2.EndTurn().Do(Act.SetSpell, "Fire Darts").EndTurn();
            EmptyHand(s2.D.P(1));
            s2.Do(Act.Summon, Neo);
            Until(s2, "Fire Darts").PassAll();
            int lp = s2.D.P(0).Lp;
            c(lp is >= 6200 and <= 7700, $"3 dice x 100 damage (LP {lp})");
        });

        T("Dice Try!", c =>
        {
            // the opponent's die card is negated and destroyed: Graceful Dice gives no ATK
            var s = new Sc(new[] { Neo, "Graceful Dice" }, new[] { "Dice Try!" }, classic: false);
            s.EndTurn().Do(Act.SetSpell, "Dice Try!").EndTurn();
            s.Do(Act.Summon, Neo).PassAll().Do(Act.Activate, "Graceful Dice");
            Until(s, "Dice Try!").PassAll();
            c(s.D.P(0).Grave.Any(x => x.Name == "Graceful Dice"), "Graceful Dice destroyed");
            c(s.Mon(0, Neo) is { } n && s.D.Atk(n) == 1700, "no ATK gained");
            // a card that rolls no die: not offered (Pot of Greed)
            var s2 = new Sc(new[] { "Pot of Greed" }, new[] { "Dice Try!" }, classic: false);
            s2.EndTurn().Do(Act.SetSpell, "Dice Try!").EndTurn().Do(Act.Activate, "Pot of Greed");
            bool offered = false;
            while (s2.Has(Ask.Respond)) { offered |= Offers(s2, "Dice Try!"); s2.Pass(); }
            c(!offered, "not offered on Pot of Greed");
        });

        T("Dice Re-Roll", c =>
        {
            // activated earlier this turn: the next die (Graceful Dice) is rolled twice (two Die events)
            var s = new Sc(new[] { Neo, "Dice Re-Roll", "Graceful Dice" }, new[] { Elf }, classic: false);
            s.Do(Act.SetSpell, "Dice Re-Roll").EndTurn().EndTurn().Do(Act.Summon, Neo).PassAll().Do(Act.Activate, "Dice Re-Roll").PassAll();
            int dice = 0; s.D.OnEvent += e => { if (e.Kind == EvKind.Die) dice++; };
            s.Do(Act.Activate, "Graceful Dice").PassAll();
            c(dice == 2, $"die rolled again ({dice} rolls)");
            // chained to the die card itself: still re-rolls it
            var s2 = new Sc(new[] { Neo, "Dice Re-Roll", "Graceful Dice" }, new[] { Elf }, classic: false);
            s2.Do(Act.SetSpell, "Dice Re-Roll").EndTurn().EndTurn().Do(Act.Summon, Neo).PassAll();
            int d2 = 0; s2.D.OnEvent += e => { if (e.Kind == EvKind.Die) d2++; };
            s2.Do(Act.Activate, "Graceful Dice"); Until(s2, "Dice Re-Roll").PassAll();
            c(d2 == 2, $"chained: die rolled again ({d2} rolls)");
        });

        T("Prepare to Strike Back", c =>
        {
            // Luster Dragon (1900) attacks face-up DEF Neo (1000). One call is right, the other wrong (same seed):
            // right = Neo to Attack, 1900 vs 1700 = 200 battle damage; wrong = 900 (1900 - 1000) and Neo just dies.
            var lps = new List<int>();
            foreach (var call in new[] { "Heads", "Tails" })
            {
                var s = new Sc(new[] { "Prepare to Strike Back", Neo }, new[] { "Luster Dragon" }, classic: false);
                s.Do(Act.SetSpell, "Prepare to Strike Back");
                var n = Put(s, 0, Neo); n.Defense = true;
                s.EndTurn().EndTurn().Do(Act.Activate, "Prepare to Strike Back").EndTurn();
                s.Do(Act.Summon, "Luster Dragon").AttackPos().PassAll().Do(Act.ToBattle).PassAll().Do(Act.Attack, "Luster Dragon", Neo);
                while (s.D.Pending is { Kind: Ask.Respond }) s.Pass();
                s.Opt(call).PassAll();
                lps.Add(s.D.P(0).Lp);
            }
            lps.Sort();
            c(lps.SequenceEqual(new[] { 7100, 7800 }), $"LP after right / wrong call: {string.Join(", ", lps)} (want 7800 and 7100)");
        });

        T("Level Conversion Lab", c =>
        {
            // a roll of 2-6 sets the shown monster's Level for this turn only; a 1 sends it to the GY
            var s = new Sc(new[] { "Level Conversion Lab", "Summoned Skull" }, new[] { Elf }, classic: false);
            s.Do(Act.SetSpell, "Level Conversion Lab").EndTurn().EndTurn();
            var skull = s.D.P(0).Hand.First(x => x.Name == "Summoned Skull");
            s.Do(Act.Activate, "Level Conversion Lab");
            while (s.D.Pending is { Kind: Ask.Pick } pk) s.D.Submit(new Command(pk.Player, new[] { pk.Options.FindIndex(o => o.Card == skull) is >= 0 and var k ? k : 0 }));
            s.PassAll();
            int lv = s.D.Level(skull);
            c(skull.Loc == Loc.Grave || (lv is >= 2 and <= 6 && skull.Loc == Loc.Hand), $"Level {lv}, in {skull.Loc}");
        });

        T("Different Dimension Dragon", c =>
        {
            // 2026-12-03 review: Sakuretsu Armor (targets the attacker) left it alive. Only untargeted Spell/Trap destruction misses it.
            const string Ddd = "Different Dimension Dragon";
            bool Alive(Sc s) => s.D.P(0).MonstersOnField.Any(x => x.Name == Ddd);
            // attack traps: Sakuretsu Armor targets, Mirror Force does not
            foreach (var (trap, dies) in new[] { ("Sakuretsu Armor", true), ("Mirror Force", false) })
            {
                var s = new Sc(new[] { Ddd }, new[] { trap }, classic: false);
                Put(s, 0, Ddd);
                s.EndTurn().Do(Act.SetSpell, trap).EndTurn();
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Ddd, "direct");
                Until(s, trap).PassAll();
                c(s.D.P(1).Grave.Any(x => x.Name == trap) && Alive(s) != dies, $"{trap}: {(dies ? "destroyed" : "survives")} (on field: {Alive(s)})");
            }
            // the opponent's Spells/Traps on its own turn: Ring of Destruction targets; Raigeki and Fissure do not
            foreach (var (card, dies) in new[] { ("Ring of Destruction", true), ("Raigeki", false), ("Fissure", false) })
            {
                var s = new Sc(new[] { Ddd }, new[] { card }, classic: false);
                Put(s, 0, Ddd);
                s.EndTurn();
                if (card == "Ring of Destruction") { s.Do(Act.SetSpell, card).EndTurn().EndTurn(); s.Do(Act.Activate, card).Pick(Ddd).PassAll(); }
                else { s.Do(Act.Activate, card); while (s.Has(Ask.Pick)) s.Pick(Ddd); s.PassAll(); }
                c(s.D.P(1).Grave.Any(x => x.Name == card) && Alive(s) != dies, $"{card}: {(dies ? "destroyed" : "survives")} (on field: {Alive(s)}, resolved: {s.D.P(1).Grave.Any(x => x.Name == card)})");
            }
            // the CPU reads it the same way: Sakuretsu Armor on its attack, never Mirror Force (Classic never fires Sakuretsu
            // on a lone direct attack, any attacker; Seer would Mirror Force a normal 1200 attacker here)
            foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            foreach (var (trap, use) in new[] { ("Sakuretsu Armor", true), ("Mirror Force", false) })
            {
                if (brain == Brain.Classic && use) continue;
                // a real Tribute Summon: Seer only sees boards reached by real actions
                var s = new Sc(new[] { Ddd, Elf, Elf, Elf, Elf, Elf }, new[] { trap, Elf, Elf, Elf, Elf, Elf }, classic: false);
                s.Do(Act.Summon, Elf).PassAll().EndTurn().Do(Act.SetSpell, trap).EndTurn();
                s.Do(Act.Summon, Ddd).Pick(Elf).PassAll();
                s.Do(Act.ToBattle).PassAll().Do(Act.Attack, Ddd, "direct");
                var ai = brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain);
                var pick = s.D.Pending!.Options[ai.Decide(s.D).Picks[0]];
                c((pick.Card?.Name == trap) == use, $"CPU {brain} vs {trap}: {pick}");
            }
        });



        T("Orgoth the Relentless", c =>
        {
            // 2026-12-04 report: random red ATK. The boost's "until the end of your opponent's turn" undo still ran after
            // Orgoth had left the field, so it came back from the GY at 2500 minus the roll.
            const string Org = "Orgoth the Relentless";
            foreach (bool leaves in new[] { false, true })
            {
                var s = new Sc(new[] { Org, "Monster Reborn", Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, classic: false);
                var o = Put(s, 0, Org); s.EndTurn().EndTurn();
                s.Do(Act.Activate, Org).PassAll();
                c(s.D.Atk(o) > 2500, $"roll raised ATK ({s.D.Atk(o)})");
                s.EndTurn();
                if (leaves) s.D.MoveTo(o, Loc.Grave).GetAwaiter();
                s.EndTurn();
                if (leaves) { s.Do(Act.Activate, "Monster Reborn"); while (s.Has(Ask.Pick)) s.Pick(Org); while (s.Has(Ask.Position)) s.D.Submit(new Command(s.D.Pending!.Player, new[] { 0 })); s.PassAll(); }
                c(o.Loc == Loc.Monster && s.D.Atk(o) == 2500 && s.D.Def(o) == 2450, $"{(leaves ? "revived" : "stayed")}: back to 2500/2450 after the opponent's turn ({s.D.Atk(o)}/{s.D.Def(o)})");
            }
        });
        T("Gravity Bind", c =>
        {
            // 2026-12-04 user: a Level 4 lowered to Level 3 may attack (its current Level counts, not the printed one)
            foreach (int mod in new[] { 0, -1 })
            {
                var s = new Sc(new[] { Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Gravity Bind", Elf, Elf, Elf, Elf, Elf }, classic: false);
                var n = Put(s, 0, Neo);
                var g = Put(s, 1, "Gravity Bind"); s.D.Place(g, 1, Loc.Spell); g.FaceUp = true;
                n.Vars["modlevel"] = mod;
                c(s.D.Forbidden(Q.Attack, n) == (mod == 0), $"Level {s.D.Level(n)}: attack forbidden {s.D.Forbidden(Q.Attack, n)}");
            }
        });
        T("Kunai with Chain", c =>
        {
            // 2026-12-04 report: Kunai with Chain, then Magic Cylinder chained on the same lone attacker. One answer per attack.
            foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            {
                var s = new Sc(new[] { Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Kunai with Chain", "Magic Cylinder", Elf, Elf, Elf, Elf }, classic: false);
                s.Do(Act.Summon, Neo).PassAll().EndTurn();
                s.Do(Act.SetSpell, "Kunai with Chain").Do(Act.SetSpell, "Magic Cylinder").EndTurn();
                s.Do(Act.ToBattle).PassAll();
                c(s.SeerBlind() == null, "board replays for Seer");
                s.Do(Act.Attack, Neo, "direct");
                s.CpuPlays(brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain));
                int used = s.D.P(1).Grave.Count(x => x.Name is "Kunai with Chain" or "Magic Cylinder");
                c(used == 1, $"{brain}: {used} answer(s) to one attack [{string.Join(",", s.D.P(1).Grave.Select(x => x.Name))}]");
            }
            // 2026-12-05 review: Kunai (first in zone order) used up the attack's one answer, so Mirror Force stayed down
            // with two attackers coming. The card that also destroys goes first.
            foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var s = new Sc(new[] { Neo, Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Kunai with Chain", "Mirror Force", Elf, Elf, Elf, Elf }, classic: false);
                s.Do(Act.Summon, Neo).PassAll().EndTurn();
                s.Do(Act.SetSpell, "Kunai with Chain").Do(Act.SetSpell, "Mirror Force").EndTurn();
                s.Do(Act.Summon, Neo).PassAll().EndTurn().EndTurn();
                s.Do(Act.ToBattle).PassAll();
                s.Do(Act.Attack, Neo, "direct");
                s.CpuPlays(brain == Brain.Seer ? Ai.ForLevel(1, seed, 7) : new Ai(1, seed, brain));
                c(s.D.P(1).Grave.Any(x => x.Name == "Mirror Force") && s.D.P(0).MonstersOnField.Count() == 0,
                    $"{brain} {seed}: Mirror Force on two attackers [{string.Join(",", s.D.P(1).Grave.Select(x => x.Name))}], left {s.D.P(0).MonstersOnField.Count()}");
            }
        });
        T("Rod of Silence - Kay'est: CPU never clears its own Equip Spell", c =>
        {
            // 2026-12-05: Kay'est now destroys the other Equip Spells on its monster: the CPU's target pick must skip
            // a monster carrying its own Axe while another one is there
            foreach (var brain in new[] { Brain.Classic, Brain.Plus })
            {
                var s = new Sc(new[] { Elf, Elf, Elf, Elf, Elf, Elf }, new[] { "Rod of Silence - Kay'est", "Dark Magician", "Axe of Despair", "Mystical Elf", Elf, Elf }, classic: false);
                var dm = Put(s, 1, "Dark Magician");
                var axe = s.D.P(1).Hand.First(x => x.Name == "Axe of Despair");
                s.D.Place(axe, 1, Loc.Spell); axe.FaceUp = true; s.D.Equip(axe, dm).GetAwaiter().GetResult();
                Put(s, 1, "Mystical Elf");
                s.EndTurn();
                s.Do(Act.Activate, "Rod of Silence - Kay'est");
                var p = s.D.Pending!;
                c(p.Kind == Ask.Pick && p.Options.Any(o => o.Card == dm), $"{brain}: target prompt offers Dark Magician");
                var pick = p.Options[new Ai(1, 1, brain).Decide(s.D).Picks[0]].Card;
                c(pick?.Name == "Mystical Elf", $"{brain}: Kay'est aimed at {pick?.Name}, not the Axe-equipped Dark Magician");
            }
        });
        T("Yami", c =>
        {
            // 2026-12-04 report: the CPU replaced its face-up Field Spell with another copy of the same one
            foreach (var brain in new[] { Brain.Classic, Brain.Plus, Brain.Seer })
            {
                var s = new Sc(new[] { Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { "Yami", "Yami", "Ryu-Kishin Powered", Elf, Elf, Elf, Elf, Elf }, classic: false);
                s.EndTurn(); s.CpuPlays(brain == Brain.Seer ? Ai.ForLevel(1, 1, 7) : new Ai(1, 1, brain));
                s.EndTurn(); s.CpuPlays(brain == Brain.Seer ? Ai.ForLevel(1, 2, 7) : new Ai(1, 2, brain));
                c(s.D.P(1).FieldZone?.Name == "Yami" && s.D.P(1).Grave.All(x => x.Name != "Yami"), $"{brain}: Yami up, none in the GY [{string.Join(",", s.D.P(1).Grave.Select(x => x.Name))}]");
            }
        });
        T("Soul Exchange", c =>
        {
            // 2026-12-04 sweep: Kaiba held Soul Exchange + Thunder Dragon (1 Tribute) on an empty field turn after turn
            var s = new Sc(new[] { Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Soul Exchange", "Thunder Dragon", "Thunder Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon" }, classic: false);
            s.Do(Act.Summon, Neo).PassAll().EndTurn();
            s.CpuPlays(new Ai(1, 1, Brain.Plus));
            c(s.D.P(1).MonstersOnField.Any(m => m.Name == "Thunder Dragon") && s.D.P(0).MonstersOnField.Count() == 0, $"CPU: [{string.Join(",", s.D.P(1).MonstersOnField.Select(m => m.Name))}] vs [{string.Join(",", s.D.P(0).MonstersOnField.Select(m => m.Name))}]");
            // 2026-12-05 review: not for a monster it can't Normal Summon (a Ritual: Hungry Burger)
            var r = new Sc(new[] { Neo, Elf, Elf, Elf, Elf, Elf }, new[] { "Soul Exchange", "Hungry Burger", "Hungry Burger", "Hungry Burger", "Hungry Burger", "Hungry Burger" }, classic: false);
            r.Do(Act.Summon, Neo).PassAll().EndTurn();
            r.CpuPlays(new Ai(1, 1, Brain.Plus));
            c(r.D.P(1).Grave.All(x => x.Name != "Soul Exchange"), $"Ritual in hand: Soul Exchange kept [{string.Join(",", r.D.P(1).Grave.Select(x => x.Name))}]");
        });

        T("Castle Walls", c =>
        {
            // 2026-12-04 report: the CPU used Castle Walls on its own Attack Position monster. +DEF only helps a Defense
            // Position monster: that is the target, and with none the card is not worth activating.
            foreach (bool wall in new[] { true, false })
            {
                var s = new Sc(new[] { Elf, Elf, Elf, Elf, Elf, Elf, Elf, Elf }, new[] { "Castle Walls", Neo, "Kuriboh", Elf, Elf, Elf, Elf, Elf }, classic: false);
                s.EndTurn().Do(Act.SetSpell, "Castle Walls").EndTurn();
                Put(s, 1, Neo);
                if (wall) { var k = Put(s, 1, "Kuriboh"); k.FaceUp = true; k.Defense = true; }
                s.EndTurn();
                var ai = new Ai(1, 1, Brain.Plus);
                if (!wall)
                {
                    var m = s.D.Pending!;
                    int pick = ai.Decide(s.D).Picks[0];
                    c(m.Options[pick].Card?.Name != "Castle Walls", $"no Defense monster: not activated ({m.Options[pick]})");
                    continue;
                }
                s.Do(Act.Activate, "Castle Walls");
                var pr = s.D.Pending!;
                c(pr.Kind == Ask.Pick && pr.Options[ai.Decide(s.D).Picks[0]].Card?.Name == "Kuriboh", $"target: {(pr.Kind == Ask.Pick ? pr.Options[ai.Decide(s.D).Picks[0]].Card?.Name : pr.Kind.ToString())}");
            }
        });
        Console.WriteLine($"labtest: {ok}/{total} cards pass");
        return fails == 0 ? 0 : 1;
    }
}
