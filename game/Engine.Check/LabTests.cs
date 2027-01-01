using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// `labtest [filter]`: card-lab cards checked against their official text and rulings on stacked decks
/// (what the user would otherwise click through in the card lab). A pass = the card behaves as its text says
/// in the tested cases, not every interaction.
static partial class LabTests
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
        // LAB_PART=i/n: every n-th test, to run the shards side by side (like AUDIT_PART)
        var part = (Environment.GetEnvironmentVariable("LAB_PART") ?? "0/1").Split('/').Select(int.Parse).ToArray();
        int shard = part[0], shards = part[1], seen = 0;
        int ok = 0, total = 0, fails = 0;
        void Check(bool good, string what) { if (!good) { fails++; Console.WriteLine("  FAIL " + what); } }
        void T(string card, Action<Action<bool, string>> a)
        {
            if (!card.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
            if (shards > 1 && seen++ % shards != shard) return;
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
            // Cards whose text works from the GY are listed, and cards that only keep bookkeeping there
            // (Man Beast of Ares: chain size; Tualatin: destroyed count for its hand effect).
            // A new hit is either a bug or belongs here. Fusion monsters (Extra Deck) are not covered.
            var gyText = new HashSet<string> { "Destiny HERO - Departed", "Malice Ascendant", "Marie the Fallen One", "Samsara Lotus",
                "Sinister Serpent", "Treeborn Frog", "Volcanic Counter", "Magical Blast",
                "Man Beast of Ares", "Tualatin" };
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
        // It ignored Summoning conditions, though its text doesn't say so (2026-12-24).
        T("Magical Scientist: not a \"Must be Fusion Summoned\" monster", c =>
        {
            const string n = "Magical Scientist";
            Sc With(params string[] extra) { var s = new Sc(new[] { n }, none, classic: false, extra0: extra); Put(s, 0, n); s.EndTurn().EndTurn(); s.D.RefreshPrompt(); return s; }
            c(!Acts(With("Elemental HERO Flame Wingman"), n), "nothing it may summon: not offered");
            var t = With("Elemental HERO Flame Wingman", "Flame Swordsman"); t.Do(Act.Activate, n).PassAll();
            c(t.Has(Ask.Pick) ? !Offers(t, "Elemental HERO Flame Wingman") && Offers(t, "Flame Swordsman") : t.Mon(0, "Flame Swordsman") != null, "only Flame Swordsman to pick");
        });

        // 2026-12-24 playtest: Pinch Hopper brought Perfectly Ultimate Great Moth from the hand (its PoC text is worded
        // "is summoned by offering", which the Summoning-condition rule didn't know).
        const string Pug = "Perfectly Ultimate Great Moth", Petit = "Petit Moth", Cocoon = "Cocoon of Evolution";
        foreach (var (moth, may) in new[] { ("Larvae Moth", false), ("Great Moth", false), (Pug, false), ("Basic Insect", true) })
            T($"Summon conditions: Pinch Hopper and {moth}", c =>
            {
                var s = new Sc(new[] { "Pinch Hopper", moth }, new[] { "Raigeki" }, classic: false);
                s.Do(Act.Summon, "Pinch Hopper").EndTurn();
                s.Do(Act.Activate, "Raigeki"); Go(s, moth);
                c(InGy(s, 0, "Pinch Hopper"), "the Hopper was destroyed");
                c((s.Mon(0, moth) != null) == may, $"{moth} on the field: {s.Mon(0, moth) != null}");
            });
        T("Summon conditions: Perfectly Ultimate Great Moth by its own way, then revived", c =>
        {
            foreach (var from in new[] { Loc.Hand, Loc.Deck })
            {
                var s = T3(new[] { Petit, Cocoon, Pug, "Monster Reborn", "Raigeki" }, none);
                Put(s, 0, Petit); if (from == Loc.Hand) Hand(s, 0, Cocoon, Pug); else Hand(s, 0, Cocoon);
                Use(s, Cocoon, Petit);
                for (int i = 0; i < 5; i++) Until(s, 0);
                s.D.RefreshPrompt(); c(!s.D.Pending!.Options.Any(o => o.Act == Act.Special && o.Card?.Name == Pug), $"{from}: not on the 5th turn");
                Until(s, 0); s.D.RefreshPrompt(); s.Do(Act.Special, Pug); Go(s);
                c(s.Mon(0, Pug) != null && InGy(s, 0, Petit), $"{from}: summoned on the 6th turn");
                var m = s.Mon(0, Pug)!; s.D.P(0).Monsters[Array.IndexOf(s.D.P(0).Monsters, m)] = null; m.Loc = Loc.Grave; s.D.P(0).Grave.Add(m);
                Hand(s, 0, "Monster Reborn"); Use(s, "Monster Reborn", Pug); c(s.Mon(0, Pug) != null, $"{from}: once properly Summoned, Monster Reborn may");
            }
            var t = T3(new[] { Pug, "Monster Reborn" }, none); Gy(t, 0, Pug); Hand(t, 0, "Monster Reborn"); t.D.RefreshPrompt(); c(!Acts(t, "Monster Reborn"), "never Summoned: not from the GY");
        });
        // "...unless you control X": the player who Summons it, not the one whose GY it lies in.
        T("Summon conditions: Guardian Grarl from either GY", c =>
        {
            const string G = "Guardian Grarl", Axe = "Gravity Axe - Grarl";
            foreach (int owner in new[] { 0, 1 }) foreach (int holder in new[] { -1, 0, 1 })
            {
                var s = T3(new[] { G, "Monster Reborn", Axe }, new[] { G, Axe });
                Gy(s, owner, G); if (holder >= 0) SetTrap(s, holder, Axe, up: true);
                Hand(s, 0, "Monster Reborn"); s.D.RefreshPrompt();
                c(Acts(s, "Monster Reborn") == (holder == 0), $"player {owner}'s Guardian, Axe with {holder}: offered {Acts(s, "Monster Reborn")}");
            }
        });
        // "...a monster that can be Normal Summoned/Set": a Toon with Toon World up is one; one that may not be Special Summoned ends
        // the dig and goes to the GY (Monster Gate ruling: Mare Mare), or to its owner's hand (Conscription).
        T("Summon conditions: Monster Gate, Tribute Doll, Quick Summon and Conscription", c =>
        {
            const string Mer = "Toon Mermaid", Gate = "Monster Gate", Con = "Conscription", Asura = "Asura Priest", Ryu = "Manga Ryu-Ran", World = "Toon World", Doll = "Tribute Doll", Quick = "Quick Summon";
            foreach (bool world in new[] { true, false })
            {
                var g = T3(new[] { Gate, Mer, "Kuriboh", World, Neo }, none); if (world) SetTrap(g, 0, World, up: true); Put(g, 0, "Kuriboh"); Hand(g, 0, Gate); OnTop(g, 0, Mer, Neo); Use(g, Gate, "Kuriboh");
                c((g.Mon(0, Mer) != null) == world && InGy(g, 0, Mer) == !world && g.Mon(0, Neo) == null, $"Monster Gate, Toon World {world}: Mermaid on the field {g.Mon(0, Mer) != null}, in the GY {InGy(g, 0, Mer)}, next one {g.Mon(0, Neo) != null}");
                var d = T3(new[] { Doll, Ryu, "Kuriboh", World }, none); if (world) SetTrap(d, 0, World, up: true); Put(d, 0, "Kuriboh"); Hand(d, 0, Doll, Ryu); d.D.RefreshPrompt(); c(Acts(d, Doll) == world, $"Tribute Doll, Toon World {world}: offered {Acts(d, Doll)}");
                var v = T3(new[] { Con, World }, new[] { Mer }); if (world) SetTrap(v, 0, World, up: true); SetTrap(v, 0, Con); OnTop(v, 1, Mer); Use(v, Con);
                c((v.Mon(0, Mer) != null) == world && v.D.P(1).Hand.Any(x => x.Name == Mer) == !world, $"Conscription, Toon World {world}: on my field {v.Mon(0, Mer) != null}, in their hand {v.D.P(1).Hand.Any(x => x.Name == Mer)}");
            }
            var a = T3(new[] { Gate, Asura, "Kuriboh", Neo }, none); Put(a, 0, "Kuriboh"); Hand(a, 0, Gate); OnTop(a, 0, Asura, Neo); Use(a, Gate, "Kuriboh"); c(InGy(a, 0, Asura) && a.Mon(0, Neo) == null, "Monster Gate: Asura Priest ends the dig, in the GY");
            foreach (var (n, may) in new[] { (Ryu, true), ("Gate Guardian", false) })
            {
                var q = T3(new[] { Quick, n }, none); Gy(q, 0, Quick); Gy(q, 0, n); foreach (var x in q.D.P(0).Deck.Where(x => x.Data.IsMonster && x.Data.Level >= 5).ToList()) q.D.Banish(x);
                q.D.RefreshPrompt(); c(Acts(q, Quick) == may, $"Quick Summon and {n}: offered {Acts(q, Quick)}");
            }
        });
        // "Cannot be Normal Summoned" with an exception still can be Normal Summoned/Set (review 2026-12-24): Set only, "while you control
        // a monster", "unless you have an Archfiend", "except by Tributing 3 monsters".
        T("Summon conditions: monsters with a limited Normal Summon count as Normal Summonable", c =>
        {
            const string Gate = "Monster Gate", Quick = "Quick Summon", Con = "Conscription";
            foreach (var n in new[] { "Mystic Swordsman LV4", "Cave Dragon", "Terrorking Archfiend" })
            {
                var g = T3(new[] { Gate, n, "Kuriboh", Neo }, none); Put(g, 0, "Kuriboh"); Hand(g, 0, Gate); OnTop(g, 0, n, Neo); Use(g, Gate, "Kuriboh"); c(g.Mon(0, n) != null && g.Mon(0, Neo) == null, $"Monster Gate: {n} on the field {g.Mon(0, n) != null}");
                var k = T3(new[] { Con }, new[] { n, Neo }); SetTrap(k, 0, Con); OnTop(k, 1, n); Use(k, Con); c(k.Mon(0, n) != null, $"Conscription: {n} on my field {k.Mon(0, n) != null}");
            }
            var w = T3(new[] { Gate, "The Wicked Avatar", "Kuriboh", Neo }, none); Put(w, 0, "Kuriboh"); Hand(w, 0, Gate); OnTop(w, 0, "The Wicked Avatar", Neo); Use(w, Gate, "Kuriboh"); c(InGy(w, 0, "The Wicked Avatar") && w.Mon(0, Neo) == null, "Monster Gate: The Wicked Avatar ends the dig, in the GY");
            foreach (var (n, can) in new[] { ("Mystic Swordsman LV4", true), ("Mystic Swordsman LV6", true), ("Cave Dragon", true), ("Terrorking Archfiend", true), ("The Wicked Avatar", true), ("Rare Metal Dragon", false), ("Orichalcos Shunoros", false), ("Gate Guardian", false), ("Asura Priest", true), ("Armed Dragon LV7", false), ("Archlord Zerato", false) })
                c(Scripts.CanNormalSummonData(CardDb.Shared.Named(n)) == can, $"{n}: can be Normal Summoned/Set {can}");
        });
        T("Summon conditions: Last Turn takes any monster that can be Normal Summoned", c =>
        {
            var s = T3(new[] { "Last Turn", Neo }, new[] { "Dark Ruler Ha Des", "Gate Guardian", "Asura Priest" }); Put(s, 0, Neo); SetTrap(s, 0, "Last Turn"); Hand(s, 1); s.D.P(0).Lp = 1000;
            s.D.RefreshPrompt(); s.Do(Act.EndTurn); for (int g = 0; g < 40 && !Acts(s, "Last Turn"); g++) { if (s.Has(Ask.Respond)) s.Pass(); else if (s.Has(Ask.Main)) s.Do(Act.EndTurn); else break; }
            c(Acts(s, "Last Turn"), "BOARD: Last Turn offered"); s.Do(Act.Activate, "Last Turn"); while (s.Has(Ask.Respond) || s.D.Pending is { Kind: Ask.Pick, Player: 0 }) { if (s.Has(Ask.Pick)) s.Pick(Neo); else s.Pass(); }
            c(Offers(s, "Dark Ruler Ha Des") && !Offers(s, "Gate Guardian") && !Offers(s, "Asura Priest"), $"the rival's choice: Ha Des {Offers(s, "Dark Ruler Ha Des")}, Gate Guardian {Offers(s, "Gate Guardian")}, Asura Priest {Offers(s, "Asura Priest")}");
        });
        T("Summon conditions: Jam Breeding Machine and a Flip Summon", c =>
        {
            foreach (int up in new[] { 0, 1 }) { var s = T3(new[] { "Jam Breeding Machine", Neo }, new[] { "Jam Breeding Machine" }); SetTrap(s, up, "Jam Breeding Machine", up: true); Put(s, 0, Neo, set: true); s.D.RefreshPrompt(); c(s.D.Pending!.Options.Any(o => o.Act == Act.FlipSummon) == (up == 1), $"the Machine with player {up}"); }
        });
        // An effect that ignores Summoning conditions brings one back only if it was properly Summoned before.
        foreach (var n in new[] { Pug, "Great Moth", "Gate Guardian", "Dark Necrofear" })
            T($"Summon conditions: Illusion Gate and {n}", c =>
            {
                foreach (bool was in new[] { false, true })
                {
                    var s = T3(new[] { "Illusion Gate" }, new[] { n, "Kuriboh" }); var m = Gy(s, 1, n); Put(s, 1, "Kuriboh"); if (was) s.D.Flags[$"proper{m.Uid}"] = 1;
                    Hand(s, 0, "Illusion Gate"); Use(s, "Illusion Gate", n); c((s.Mon(0, n) != null) == was, $"properly Summoned {was}: on my field {s.Mon(0, n) != null}");
                }
            });
        // "You can only control 1" and Jam Breeding Machine look at who Summons / whose field, not at the GY's owner.
        foreach (var (holder, card) in new[] { ("Amazoness Tiger", "Amazoness Tiger"), ("Gravekeeper's Chief", "Gravekeeper's Chief"), ("Jam Breeding Machine", Neo) })
            T($"Summon conditions: Monster Reborn under {holder}", c =>
            {
                foreach (int up in new[] { 0, 1 }) foreach (int gy in new[] { 0, 1 })
                {
                    var s = T3(new[] { "Monster Reborn", holder, card }, new[] { holder, card });
                    if (holder == "Jam Breeding Machine") SetTrap(s, up, holder, up: true); else Put(s, up, holder);
                    Gy(s, gy, card); Hand(s, 0, "Monster Reborn"); s.D.RefreshPrompt();
                    c(Acts(s, "Monster Reborn") == (up == 1), $"{holder} with player {up}, {card} in player {gy}'s GY: offered {Acts(s, "Monster Reborn")}");
                }
            });
        T("Summon conditions: Dimension Fusion, Distortion and Explosion with nothing they may bring", c =>
        {
            foreach (var (n, may) in new[] { (Pug, false), ("Gate Guardian", false), ("Toon Mermaid", false), (Neo, true) })
                foreach (var spell in new[] { "Dimension Fusion", "Dimension Distortion", "Dimension Explosion" })
                {
                    var s = new Sc(new[] { spell, n }, new[] { n }, classic: false, extra0: new[] { "Flame Swordsman" }); Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s);
                    if (spell == "Dimension Explosion") { Put(s, 0, "Flame Swordsman"); s.D.Banish(s.D.P(1).Deck.Concat(s.D.P(1).Hand).First(x => x.Name == n)); }
                    s.D.Banish(s.D.P(0).Deck.Concat(s.D.P(0).Hand).First(x => x.Name == n)); Hand(s, 0, spell); s.D.RefreshPrompt();
                    c(Acts(s, spell) == may, $"{spell} with only {n} banished: offered {Acts(s, spell)}");
                }
        });
        // "If Toon World on the field is destroyed, destroy this card" (2026-12-24): Toon Kingdom counts, returned to the hand doesn't,
        // nor does a Set copy; Toon Ancient Gear Golem's text doesn't say it.
        const string Golem = "Toon Ancient Gear Golem";
        foreach (var toon in new[] { "Manga Ryu-Ran", "Toon Mermaid", "Toon Summoned Skull", "Blue-Eyes Toon Dragon", "Toon Dark Magician Girl", "Toon Masked Sorcerer", "Toon Gemini Elf", "Toon Goblin Attack Force", "Toon Cannon Soldier", Golem })
            T($"Toon World destroyed: {toon}", c =>
            {
                foreach (var world in new[] { "Toon World", "Toon Kingdom" }) foreach (int side in new[] { 0, 1 }) foreach (var how in new[] { "Mystical Space Typhoon", "Giant Trunade", "Set copy" })
                {
                    if (world == "Toon Kingdom" && how == "Set copy") continue;
                    var with = how == "Set copy" ? "Mystical Space Typhoon" : how; bool dies = how == "Mystical Space Typhoon" && toon != Golem;
                    var s = T3(new[] { toon, world, with }, new[] { world }); var m = Put(s, 0, toon); var w = SetTrap(s, side, world, up: how != "Set copy"); Hand(s, 0, with); Use(s, with, world);
                    c(!w.OnField, $"BOARD: {world} left the field"); c((m.Loc == Loc.Grave) == dies, $"player {side}'s {world}, {how}: at {m.Loc}");
                }
            });
        T("Toon World destroyed: a face-down Toon stays", c =>
        {
            var s = T3(new[] { "Toon Mermaid", "Toon World", "Mystical Space Typhoon" }, none); var m = Put(s, 0, "Toon Mermaid", set: true); SetTrap(s, 0, "Toon World", up: true); Hand(s, 0, "Mystical Space Typhoon"); Use(s, "Mystical Space Typhoon", "Toon World");
            c(m.Loc == Loc.Monster, $"at {m.Loc}");
        });
        T("Toon World destroyed: several Toons, banished instead, replaced, and the CPU keeps its own", c =>
        {
            const string Mer = "Toon Mermaid", Elf2 = "Toon Gemini Elf", King = "Toon Kingdom", World = "Toon World", Storm = "Heavy Storm", Mst = "Mystical Space Typhoon";
            Sc Mk(params string[] more) { var s = T3(new[] { Mer, Elf2, King, King, World }.Concat(more).ToArray(), none); Put(s, 0, Mer); Put(s, 0, Elf2); return s; }
            bool Both(Sc s) => s.Mon(0, Mer) == null && s.Mon(0, Elf2) == null;
            var a = Mk(Storm); SetTrap(a, 0, World, up: true); SetTrap(a, 0, King, up: true); Hand(a, 0, Storm); Use(a, Storm); c(Both(a) && a.D.P(0).Grave.Count == 5, $"Heavy Storm on both: GY {a.D.P(0).Grave.Count}");
            var m = Mk(Mst, "Macro Cosmos"); SetTrap(m, 0, "Macro Cosmos", up: true); SetTrap(m, 0, King, up: true); Hand(m, 0, Mst); Use(m, Mst, King); c(Both(m) && m.D.P(0).Banished.Any(x => x.Name == King), "destroyed and banished (Macro Cosmos)");
            var u = Mk("Umi"); SetTrap(u, 0, King, up: true); Hand(u, 0, "Umi"); Use(u, "Umi"); c(Both(u), "a new Field Spell destroys Toon Kingdom");
            foreach (var brain in new[] { Brain.Classic, Brain.Plus }) foreach (ulong seed in new ulong[] { 1, 20 })
            {
                var s = T3(none, new[] { Mer, King, King }); SetTrap(s, 1, King, up: true); Put(s, 1, Mer); Hand(s, 1, King); s.EndTurn(); Go(s); s.D.RefreshPrompt();
                bool may = s.D.TurnPlayer == 1 && Acts(s, King); s.CpuPlays(new Ai(1, seed, brain));
                c(may && s.Mon(1, Mer) != null && s.D.P(1).Hand.Any(x => x.Name == King), $"CPU {brain} {seed}: could replace it {may}, Mermaid still there {s.Mon(1, Mer) != null}");
            }
        });
        // The CPU's own removal took its Toons along (review 2026-12-24): its Toon World / Kingdom under Heavy Storm or a new Field Spell,
        // the player's Kingdom hit by its Mystical Space Typhoon. It still plays them when that is the better trade.
        T("Toon World destroyed: the CPU doesn't sink its own Toons", c =>
        {
            const string Mer = "Toon Mermaid", Elf2 = "Toon Gemini Elf", King = "Toon Kingdom", World = "Toon World", Storm = "Heavy Storm", Mst = "Mystical Space Typhoon", Wab = "Waboku", Skull = "Toon Summoned Skull";
            foreach (var brain in new[] { Brain.Classic, Brain.Plus }) foreach (var (card, own, toons, my, myToon, plays) in new (string, string?, string[], string[], string?, bool)[] {
                (Storm, King, new[] { Mer, Elf2 }, new[] { Wab }, null, false), (Storm, King, new[] { Mer, Elf2 }, new[] { Wab, Wab, Wab }, null, false), (Storm, World, new[] { Mer, Elf2 }, new[] { Wab }, null, false),
                (Mst, World, new[] { Mer, Elf2 }, new[] { King }, null, false), ("Umi", King, new[] { Mer, Elf2 }, none, null, false), ("Umi", World, new[] { Mer, Elf2 }, new[] { King }, null, false), ("Burning Land", King, new[] { Mer, Elf2 }, none, null, false),
                (Storm, King, none, new[] { Wab }, null, true), (Storm, King, new[] { "Toon Ancient Gear Golem" }, new[] { Wab }, null, true), (Storm, King, new[] { "Toon Masked Sorcerer" }, new[] { Wab, Wab, Wab, Wab, Wab }, null, true),
                (Mst, World, new[] { Mer, Elf2 }, new[] { King, Wab }, null, true), (Mst, World, new[] { Mer }, new[] { King }, Skull, true), (Mst, World, none, new[] { King }, null, true) })
            {
                var s = T3(my.Concat(myToon is { } mt ? new[] { mt } : none).ToArray(), toons.Append(card).Concat(own is { } o ? new[] { o } : none).ToArray());
                foreach (var m in my) SetTrap(s, 0, m, up: m == King); if (myToon != null) Put(s, 0, myToon); if (own != null) SetTrap(s, 1, own, up: true);
                s.EndTurn(); Go(s); foreach (var t in toons) Put(s, 1, t); Hand(s, 1, card); s.D.RefreshPrompt();
                bool may = s.D.TurnPlayer == 1 && Acts(s, card), used = false; int lost = 0;
                s.D.OnEvent += e => { if (e.Kind == EvKind.Activated && e.Player == 1 && e.Card!.Name == card) used = true; if (e.Kind == EvKind.Destroyed && e.Player == 1 && toons.Contains(e.Card!.Name)) lost++; };
                s.CpuPlays(new Ai(1, 20, brain));
                bool pays = my.Length >= 5 || myToon != null;
                c(may && (used == plays || brain == Brain.Classic && !used && card is "Umi" or "Burning Land") && (pays || lost == 0), $"{brain}, {card}, own {own} + {string.Join("/", toons)}, player {string.Join("/", my)} {myToon}: could {may}, played {used}, Toons lost {lost}");
            }
        });
        T("Tornado Wall goes with A Legendary Ocean too (always treated as Umi)", c =>
        {
            const string Wall = "Tornado Wall", Mst = "Mystical Space Typhoon";
            foreach (var umi in new[] { "Umi", "A Legendary Ocean" }) foreach (bool up in new[] { true, false })
            {
                var s = T3(new[] { Wall, umi, Mst }, none); var w = SetTrap(s, 0, Wall, up: up); SetTrap(s, 0, umi, up: true); Hand(s, 0, Mst); Use(s, Mst, umi);
                c(w.OnField == !up, $"{umi} destroyed, Tornado Wall {(up ? "face-up" : "Set")}: at {w.Loc}");
            }
        });
        // "This card cannot be summoned unless Toon World is on the field": effects too.
        foreach (var toon in new[] { "Manga Ryu-Ran", "Toon Mermaid", "Toon Summoned Skull", "Blue-Eyes Toon Dragon" })
            T($"Summon conditions: {toon} needs Toon World for effects too", c =>
            {
                foreach (int owner in new[] { 0, 1 }) foreach (var world in new[] { "", "mine", "theirs" })
                {
                    var s = T3(new[] { toon, "Monster Reborn", "Toon World" }, new[] { toon, "Toon World" });
                    Gy(s, owner, toon); if (world != "") SetTrap(s, world == "mine" ? 0 : 1, "Toon World", up: true);
                    Hand(s, 0, "Monster Reborn"); s.D.RefreshPrompt();
                    c(Acts(s, "Monster Reborn") == (world == "mine"), $"Monster Reborn on player {owner}'s, Toon World: {(world == "" ? "none" : world)}: offered {Acts(s, "Monster Reborn")}");
                    if (world == "mine") { Use(s, "Monster Reborn", toon); c(s.Mon(0, toon) != null, "summoned"); }
                }
            });

        // ---- 2026-12-24, second round: what a card's own text names, "only 1", Jam Breeding Machine, a Toon World that doesn't count.
        bool May(Sc s, Act a, string n) { s.D.RefreshPrompt(); return s.D.Pending!.Options.Any(o => o.Act == a && o.Card?.Name == n); }
        int Up1(Sc s, int p, string n) => s.D.P(p).MonstersOnField.Count(m => m.Name == n && m.FaceUp);
        // "Must be Special Summoned with X", X: "from your hand, Deck or GY": X is the proper way, also for one never Summoned before
        // (Bonding - H2O takes a Water Dragon that was discarded).
        foreach (var (by, monster, field, hand, grave) in new (string, string, string[], string[], string[])[] {
            ("Knight's Title", "Dark Magician Knight", new[] { "Dark Magician" }, none, none), ("Bonding - H2O", "Water Dragon", new[] { "Hydrogeddon", "Hydrogeddon", "Oxygeddon" }, none, none),
            ("Photon Generator Unit", "Cyber Laser Dragon", new[] { "Cyber Dragon", "Cyber Dragon" }, none, none), ("Legend of Heart", "Legendary Knight Timaeus", new[] { "Queen's Knight" }, none, new[] { "The Eye of Timaeus" }),
            ("Royal Straight", "Royal Straight Slasher", none, new[] { "Queen's Knight", "King's Knight", "Jack's Knight" }, none) })
            T($"Named way: {by} brings {monster} from the GY", c =>
            {
                var s = T3(field.Concat(hand).Concat(grave).Concat(new[] { by, monster, "Monster Reborn" }).ToArray(), new[] { "Illusion Gate", "Kuriboh" }); Put(s, 1, "Kuriboh");   // the Knight destroys 1 card
                foreach (var f in field) Put(s, 0, f); foreach (var g in grave) Gy(s, 0, g); var m = Gy(s, 0, monster);
                Hand(s, 0, hand.Append("Monster Reborn").ToArray()); c(!Can(s, "Monster Reborn") || !Offers(Use(s, "Monster Reborn"), monster) && m.Loc == Loc.Grave, "Monster Reborn may not");
                Hand(s, 0, hand.Append(by).ToArray()); c(Can(s, by), $"{by} offered"); if (!Can(s, by)) return;
                Use(s, by, field.Concat(hand).Concat(grave).Append(monster).Append("Kuriboh").ToArray()); c(m.Loc == Loc.Monster && m.FaceUp, $"{monster} at {m.Loc}");
                s.D.ToGrave(m).GetAwaiter().GetResult(); var gate = s.D.P(1).Deck.Concat(s.D.P(1).Hand).First(x => x.Name == "Illusion Gate");
                c(m.Loc == Loc.Grave && s.D.CanSpecialSummon(m, 1, by: gate, ignore: true), "then properly Summoned: Illusion Gate may bring it back");
            });
        T("Named way: Yubel and Yubel - Terror Incarnate bring the next one from the GY", c =>
        {
            foreach (var (from, to) in new[] { ("Yubel", "Yubel - Terror Incarnate"), ("Yubel - Terror Incarnate", "Yubel - The Ultimate Nightmare") })
            {
                var s = T3(new[] { from, to, "Raigeki" }, new[] { "Raigeki" }); var m = Gy(s, 0, to); Until(s, 1); Put(s, 0, from); Hand(s, 1, "Raigeki"); Use(s, "Raigeki", to);
                c(InGy(s, 0, from) && m.Loc == Loc.Monster, $"{to} at {m.Loc}");
            }
            var y = T3(new[] { "Yubel", "Yubel - The Ultimate Nightmare" }, new[] { "Raigeki" }); var n = Gy(y, 0, "Yubel - The Ultimate Nightmare"); Until(y, 1); var yy = Put(y, 0, "Yubel"); Hand(y, 1, "Raigeki"); Use(y, "Raigeki"); c(yy.Loc == Loc.Grave && n.Loc == Loc.Grave, "Yubel doesn't bring the Ultimate Nightmare");
        });
        T("Named way: Summoned by it from the Deck, properly Summoned (Winged Kuriboh LV10, Fushioh Richie, Princess Pikeru)", c =>
        {
            foreach (var monster in new[] { "Winged Kuriboh LV10", "Fushioh Richie", "Princess Pikeru" })
            {
                const string Wings = "Transcendent Wings", Dez = "Great Dezard", Pik = "White Magician Pikeru", Trial = "Trial of the Princesses";
                var s = T3(new[] { Wings, "Winged Kuriboh", Neo, Neo, Dez, Pik, Trial, monster, "Monster Reborn" }, new[] { "Illusion Gate" });
                if (monster == "Winged Kuriboh LV10") { Put(s, 0, "Winged Kuriboh"); Hand(s, 0, Wings, Neo, Neo); Use(s, Wings); }
                else if (monster == "Fushioh Richie") { Put(s, 0, Dez).Vars["dezard"] = 2; Use(s, Dez); }
                else { var p = Put(s, 0, Pik); var t = SetTrap(s, 0, Trial, up: true); t.EquippedTo = p; t.Vars["trial"] = s.D.Turn; Use(s, Trial); }
                var m = s.Mon(0, monster); c(m != null, $"BOARD: {monster} Summoned"); if (m == null) continue;
                s.D.ToGrave(m).GetAwaiter().GetResult(); var gate = s.D.P(1).Deck.Concat(s.D.P(1).Hand).First(x => x.Name == "Illusion Gate");
                c(s.D.CanSpecialSummon(m, 1, by: gate, ignore: true), $"{monster}: Illusion Gate may bring it back");
                bool may = s.D.CanSpecialSummon(m, 0, by: s.D.P(0).Deck.Concat(s.D.P(0).Hand).First(x => x.Name == "Monster Reborn")); c(may == (monster == "Fushioh Richie"), $"{monster}: Monster Reborn may {may}");
            }
        });
        // "You can only control 1": face-up ones. A second may be Set, but not Summoned, Flip Summoned or taken; one that turns up all the
        // same is destroyed (Upper Deck rulings for Amazoness Tiger; Skill Drain ruling for Gravekeeper's Chief).
        const string CoH = "Change of Heart", Swap = "Creature Swap", Drain = "Skill Drain", Swords = "Swords of Revealing Light", Tornado = "Dust Tornado", Mst0 = "Mystical Space Typhoon";
        foreach (var n in new[] { "Amazoness Tiger", "Gravekeeper's Chief", "Guardian of Order", "Grandmaster of the Six Samurai" })
        {
            Sc Two(params string[] more) => T3(new[] { n, n, n, Elf, Elf, "Kuriboh", CoH, Swap, Drain, Tornado }.Concat(more).ToArray(), new[] { n, n, "Kuriboh", Swap, Swords, Tornado });
            T($"Only 1 {n}: control changes", c =>
            {
                var a = Two(); Put(a, 0, n); Put(a, 1, n); Hand(a, 0, CoH); c(!Can(a, CoH), "I have one, they have only one: Change of Heart not offered");
                Put(a, 1, "Kuriboh"); c(Can(a, CoH), "with another monster it is"); if (Can(a, CoH)) { a.Do(Act.Activate, CoH); while (a.Has(Ask.Respond)) a.Pass(); c(!a.Has(Ask.Pick) || !Offers(a, n), "...on that one only"); Go(a, "Kuriboh"); c(a.Mon(0, "Kuriboh") != null && Up1(a, 0, n) == 1, "Kuriboh taken"); }
                var b = Two(); Put(b, 0, n, set: true); Put(b, 1, n); Hand(b, 0, CoH); c(Can(b, CoH), "mine face-down: theirs may be taken"); if (Can(b, CoH)) { Use(b, CoH, n); c(Up1(b, 0, n) == 1 && b.D.P(0).MonstersOnField.Count() == 2, "taken"); c(!May(b, Act.FlipSummon, n), "then mine can't be Flip Summoned"); }
                var d = Two(); Put(d, 0, n); Put(d, 1, n, set: true); Hand(d, 0, CoH); c(Can(d, CoH), "their face-down one may be taken"); if (Can(d, CoH)) { Use(d, CoH, n); c(d.D.P(0).MonstersOnField.Count() == 2 && Up1(d, 0, n) == 1, "it stays face-down"); c(!May(d, Act.FlipSummon, n), "no Flip Summon"); }
                var e = Two(); Put(e, 0, n); Put(e, 1, n); Hand(e, 0, Swap); Use(e, Swap, n, n); c(Up1(e, 0, n) == 1 && Up1(e, 1, n) == 1, "Creature Swap, one for the other: both stay");
                var f = Two(); var mine = Put(f, 0, n); var theirs = Put(f, 1, n); Put(f, 1, "Kuriboh"); Hand(f, 0, Swap); Use(f, Swap, n, "Kuriboh"); c(mine.Loc == Loc.Grave && theirs.Loc == Loc.Monster && f.Mon(0, "Kuriboh") != null, $"Creature Swap for Kuriboh: mine is destroyed (at {mine.Loc})");
                var g = Two(); var taken = Put(g, 1, n); Hand(g, 0, CoH); Use(g, CoH, n); c(Up1(g, 0, n) == 1, "BOARD: taken"); var second = Put(g, 1, n); g.EndTurn(); Go(g); c(taken.Loc == Loc.Grave && second.Loc == Loc.Monster, $"control goes back beside a new one: it is destroyed (at {taken.Loc}, the other at {second.Loc})");
            });
            T($"Only 1 {n}: a second one Set, flipped", c =>
            {
                foreach (bool up in new[] { true, false })
                {
                    var s = Two(); Put(s, 0, n, set: !up); Put(s, 0, Elf); Put(s, 0, Elf); Hand(s, 0, n);
                    c(May(s, Act.Set, n), $"mine face-up {up}: a second may be Set"); c(May(s, Act.Summon, n) == !up, $"mine face-up {up}: Normal Summon {May(s, Act.Summon, n)}");
                }
                var a = Two(); var first = Put(a, 0, n); var set = Put(a, 0, n, set: true); c(!May(a, Act.FlipSummon, n), "the Set one can't be Flip Summoned");
                var b = Two(); first = Put(b, 0, n); set = Put(b, 0, n, set: true); Until(b, 1); Hand(b, 1, Swords); Use(b, Swords); c(set.Loc == Loc.Grave && first.Loc == Loc.Monster, $"turned face-up by Swords of Revealing Light: destroyed (at {set.Loc}, the first at {first.Loc})");
                var d = Two(); first = Put(d, 0, n); set = Put(d, 0, n, set: true); Until(d, 1); Put(d, 1, "Kuriboh"); ToBattle(d); d.D.RefreshPrompt();
                var p = d.D.Pending!; bool duringCalc = false; d.D.OnEvent += e => { if (e.Kind == EvKind.DamageCalc) duringCalc = set.OnField && set.FaceUp; };
                int i = p.Options.FindIndex(o => o.Act == Act.Attack && o.Target == set); c(i >= 0, "BOARD: the Set one can be attacked"); if (i < 0) return;
                d.D.Submit(new Command(p.Player, new[] { i })); Go(d); c(duringCalc && set.Loc == Loc.Grave && first.Loc == Loc.Monster, $"flipped by an attack: destroyed after damage calculation ({duringCalc}, at {set.Loc}, the first at {first.Loc})");
            });
            T($"Only 1 {n}: Skill Drain", c =>
            {
                var s = Two("Monster Reborn", Mst0); Put(s, 0, n); Gy(s, 0, n); SetTrap(s, 0, Drain, up: true); Hand(s, 0, "Monster Reborn"); c(Can(s, "Monster Reborn"), "their effects negated: a second may come"); if (!Can(s, "Monster Reborn")) return;
                Use(s, "Monster Reborn", n); c(Up1(s, 0, n) == 2, "BOARD: two side by side"); Hand(s, 0, Mst0); Use(s, Mst0, Drain, n); c(Up1(s, 0, n) == 1, $"Skill Drain gone: one is destroyed ({Up1(s, 0, n)} left)");
            });
        }
        T("Only 1 Dragon Ice on the field: flipped by an attack", c =>
        {
            const string D = "Dragon Ice"; var s = T3(new[] { D, Elf }, new[] { D, "Kuriboh" }); var set = Put(s, 0, D, set: true); Until(s, 1); var other = Put(s, 1, D); Put(s, 1, "Kuriboh"); Hit(s, "Kuriboh", D);
            c(set.Loc == Loc.Grave && other.Loc == Loc.Monster, $"the flipped one is destroyed (at {set.Loc}, theirs at {other.Loc})");
        });
        // Skill Drain leaves, two copies: the CPU gives up its weaker one; Dragon Ice (1 on the whole field): the turn player chooses, the CPU takes the rival's.
        T("Only 1: the CPU destroys the right copy", c =>
        {
            foreach (var n in new[] { "Amazoness Tiger", "Gravekeeper's Chief", "Dragon Ice" }) foreach (var b in new[] { Brain.Classic, Brain.Plus, Brain.Seer }) foreach (int strong in new[] { 0, 1 })
            {
                var s = T3(new[] { Mst0 }, new[] { n, n, Drain, Mst0 }); bool ice = n == "Dragon Ice"; if (ice) s = T3(new[] { n }, new[] { n, Drain, Mst0 });
                Until(s, 1); var x = Put(s, ice ? 0 : 1, n); var y = Put(s, 1, n); (strong == 0 ? x : y).Vars["modatk"] = 1000; SetTrap(s, 1, Drain, up: true); Hand(s, 1, Mst0); s.D.RefreshPrompt(); s.Do(Act.Activate, Mst0);
                for (int g = 0; g < 9 && !(s.Has(Ask.Pick) && s.D.Pending!.Text.Contains("can only")); g++) { if (s.Has(Ask.Pick)) Go1(s); else if (s.Has(Ask.Respond)) s.Pass(); else break; }
                c(s.Has(Ask.Pick) && s.D.Pending!.Player == 1, $"BOARD: {n}: player 1 is asked"); if (!s.Has(Ask.Pick)) continue;
                s.D.Submit(new Ai(1, 1, b).Decide(s.D)); Go(s); var gone = ice || strong == 1 ? x : y; c(gone.Loc == Loc.Grave && (gone == x ? y : x).Loc == Loc.Monster, $"{n}, {b}, the stronger one is number {strong}: destroyed number {(x.Loc == Loc.Grave ? 0 : 1)}");
            }
        });
        // The cards that take control don't offer a monster they can't take: a second "only 1", Blindly Loyal Goblin.
        T("Only 1 Amazoness Tiger: every card that takes control, giving back, exchanges", c =>
        {
            const string Ti = "Amazoness Tiger", Kuri = "Kuriboh", Goblin = "Blindly Loyal Goblin";
            foreach (var (card, answers) in new[] { ("Change of Heart", false), ("Mind Control", false), ("Brain Control", false), ("Snatch Steal", false), ("Enemy Controller", true) })
                foreach (var bad in new[] { Ti, Goblin })
                {
                    var s = T3(new[] { Ti, card, Elf }, new[] { bad, Kuri }); Put(s, 0, Ti); Put(s, 1, bad); Hand(s, 0, card);
                    c(Can(s, card) == answers, $"{card}, only {bad}: offered {Can(s, card)}");
                    if (answers)
                    {   // my own Tiger Tributed, theirs may be taken; the Goblin never
                        Use(s, card, "Tribute 1 monster to take control of one", bad); c((s.Mon(0, Ti)?.Owner == 1) == (bad == Ti) && s.Mon(0, Ti) != null, $"{card} for {bad}: my monster is owned by {s.Mon(0, Ti)?.Owner}");
                        var k = T3(new[] { Ti, card, Elf }, new[] { bad }); Put(k, 0, Elf); Put(k, 0, Ti); Put(k, 1, bad); Hand(k, 0, card); Use(k, card, "Tribute 1 monster to take control of one", Elf, bad); c(k.Mon(0, Elf) != null, $"{card} for {bad}: Mystical Elf is no Tribute, it would free nothing"); continue;
                    }
                    Put(s, 1, Kuri); c(Can(s, card), $"{card}: Kuriboh"); if (Can(s, card)) { Use(s, card, bad, Kuri); c(s.Mon(0, Kuri) != null && s.Mon(1, bad) != null, $"{card}: takes Kuriboh"); }
                }
            foreach (var flip in new[] { "Brain Jacker", "Rafflesia Seduction", "Jowls of Dark Demise" })
            {
                var s = T3(new[] { Ti, flip }, new[] { Ti, Kuri }); Put(s, 0, Ti); var jack = Put(s, 0, flip, set: true); Put(s, 1, Ti); s.D.RefreshPrompt(); s.Do(Act.FlipSummon, flip); Go(s, Ti); c(jack.Loc == Loc.Monster, $"{flip}, only their Tiger: stays (at {jack.Loc})");
                var k = T3(new[] { Ti, flip }, new[] { Ti, Kuri }); Put(k, 0, Ti); Put(k, 0, flip, set: true); Put(k, 1, Ti); Put(k, 1, Kuri); k.D.RefreshPrompt(); k.Do(Act.FlipSummon, flip); Go(k, Ti, Kuri); c(k.Mon(0, Kuri) != null, $"{flip}: takes Kuriboh");
            }
            {
                var s = T3(new[] { Ti, "Mystic Box", Elf }, new[] { Ti, Kuri }); Put(s, 0, Ti); Put(s, 0, Elf); Put(s, 1, Ti); Put(s, 1, Kuri); Hand(s, 0, "Mystic Box"); Use(s, "Mystic Box", Kuri, Ti, Elf); c(s.Mon(1, Elf) != null, "Mystic Box: gives the Elf, they have a Tiger");
                var n = T3(new[] { Ti, "Dark Necrofear" }, new[] { Ti, Kuri, "Raigeki" }); Until(n, 1); Put(n, 0, Ti); Put(n, 1, Ti); Put(n, 1, Kuri); var fear = Put(n, 0, "Dark Necrofear"); n.D.Destroy(fear, n.D.P(1).Deck.First(q => q.Name == "Raigeki")).GetAwaiter(); n.EndTurn(); Go(n, Ti, Kuri); c(fear.Loc == Loc.Spell && n.Mon(0, Kuri) != null, $"Dark Necrofear: possesses Kuriboh (at {fear.Loc})");
                var j = T3(new[] { "Cyber Jar", Ti, Ti, Kuri, Kuri, Kuri }, none); var jar = Put(j, 0, "Cyber Jar", set: true); var top = j.D.P(0).Deck; foreach (var q in top.Where(q => q.Name == Kuri).Concat(top.Where(q => q.Name == Ti)).ToList()) { top.Remove(q); top.Insert(0, q); } j.D.RefreshPrompt(); j.Do(Act.FlipSummon, "Cyber Jar"); Go(j); c(Up1(j, 0, Ti) == 1 && j.D.P(0).Hand.Any(q => q.Name == Ti), $"Cyber Jar: the second Tiger goes to the hand (field {string.Join(", ", j.D.P(0).MonstersOnField.Select(q => q.Name + (q.FaceUp ? "" : " Set")))}; hand {string.Join(", ", j.D.P(0).Hand.Select(q => q.Name))}; jar at {jar.Loc})");
            }
            foreach (var back in new[] { "Owner's Seal", "Remove Brainwashing" })
            {
                var s = T3(new[] { Ti, Ti }, new[] { back }); var gone = Put(s, 0, Ti); s.D.TakeControl(gone, 1).GetAwaiter(); var mine = Put(s, 0, Ti); Until(s, 1); Hand(s, 1, back); if (back[0] == 'O') Use(s, back); else { SetTrap(s, 1, back); Until(s, 0); Until(s, 1); Use(s, back); }
                c(gone.Loc == Loc.Grave && mine.Loc == Loc.Monster, $"{back}: it goes back to me and is destroyed (at {gone.Loc}, controller {gone.Controller}; the other at {mine.Loc})");
            }
            foreach (var spy in new[] { "Grandmaster of the Six Samurai" })
            {
                var s = T3(new[] { spy, "Shien's Spy" }, new[] { spy }); Put(s, 0, spy); Put(s, 1, spy); Hand(s, 0, "Shien's Spy"); c(!Can(s, "Shien's Spy"), "Shien's Spy: they have one already, not offered");
            }
        });
        // End Phase: the attacker goes home also beside a second "only 1" Summoned in Main Phase 2 (that one, the newcomer, is destroyed), and with every zone full.
        T("Mirror Gate: control goes back in the End Phase", c =>
        {
            const string Gate = "Mirror Gate", Hero = "Elemental HERO Avian", Ti = "Amazoness Tiger", Kuri = "Kuriboh";
            foreach (var (foe, more, full) in new[] { (Neo, "", false), (Ti, Ti, false), (Neo, "", true) })
            {
                var s = T3(new[] { Gate, Hero, Kuri, Kuri, Kuri, Kuri }, new[] { foe, Ti, Ti, Kuri, Kuri, Kuri, Kuri }); var h = Put(s, 0, Hero); h.Vars["modatk"] = 2000; h.Vars["moddef"] = 2000; SetTrap(s, 0, Gate); Until(s, 1); var f = Put(s, 1, foe); f.Vars["modatk"] = 1000;
                if (full) for (int i = 0; i < 4; i++) { Put(s, 0, Kuri); Put(s, 1, Kuri); }
                Card? second = null; int turn = s.D.Turn; bool both = false; s.D.OnEvent += e => { if (e.Kind == EvKind.DamageCalc) { both = f.Controller == 0 && h.Controller == 1; f.Vars["modatk"] = 1500 - s.D.Atk(f) + f.Var("modatk"); h.Vars["modatk"] = 1500 - s.D.Atk(h) + h.Var("modatk"); } };
                s.D.S(h); s.D.Linger(turn, (q, k, p) => q == Q.DestroyByBattle && (k == f || k == h));
                s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, foe, Hero); for (int g = 0; g < 9 && s.Has(Ask.Respond) && !Offers(s, Gate); g++) s.Pass(); c(Offers(s, Gate), "BOARD: Mirror Gate"); if (!Offers(s, Gate)) continue;
                s.Respond(Gate); Go(s); c(both, "BOARD: swapped");
                if (more != "") { Go(s); s.D.RefreshPrompt(); if (s.D.Pending!.Options.Any(o => o.Act == Act.ToMain2)) { s.Do(Act.ToMain2); Go(s); } second = Put(s, 1, more); }
                s.EndTurn(); Go(s); c(h.Controller == 0 && h.Loc == Loc.Monster, $"{foe}, full {full}: my HERO is back"); c(more == "" ? f.Controller == 1 && f.Loc == Loc.Monster : f.Loc == Loc.Grave && second!.Loc == Loc.Monster, $"{foe}, full {full}: the attacker at {f.Loc}, controller {f.Controller}");
            }
        });
        T("Mirror Gate: both monsters change sides or neither", c =>
        {
            const string Gate = "Mirror Gate", Hero = "Elemental HERO Avian";
            foreach (var (foe, swaps) in new[] { (Neo, true), ("Blindly Loyal Goblin", false) })
            {
                var s = T3(new[] { Gate, Hero }, new[] { foe }); var h = Put(s, 0, Hero); SetTrap(s, 0, Gate); Until(s, 1); var f = Put(s, 1, foe);
                s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s); s.Do(Act.Attack, foe, Hero); for (int g = 0; g < 9 && s.Has(Ask.Respond) && !Offers(s, Gate); g++) s.Pass(); c(Offers(s, Gate) == swaps, $"{foe} attacks: Mirror Gate offered {Offers(s, Gate)}"); if (!Offers(s, Gate)) continue;
                int during = -1; s.D.OnEvent += e => { if (e.Kind == EvKind.DamageCalc) during = h.Controller * 2 + f.Controller; }; s.Respond(Gate); Go(s);
                c(during == 2, $"{foe}: controllers in the battle {during}");
            }
        });
        // Jam Breeding Machine: "you cannot Summon (including Flip Summon and Special Summon) any other monster" than its Slime Token. Setting
        // is no Summon; Scapegoat can't be activated (Upper Deck rulings).
        T("Jam Breeding Machine: only Slime Tokens, Setting allowed", c =>
        {
            const string Jam = "Jam Breeding Machine", Goat = "Scapegoat", Trio = "Ojama Trio";
            foreach (int side in new[] { 0, 1 })
            {
                var s = T3(new[] { Jam, Goat, Trio, Neo }, new[] { Jam }); SetTrap(s, side, Jam, up: true); SetTrap(s, 0, Trio); Hand(s, 0, Goat, Neo); bool free = side == 1;
                c(Can(s, Goat) == free, $"player {side}'s Machine: Scapegoat offered {Can(s, Goat)}"); c(Can(s, Trio) == free, $"player {side}'s Machine: my Ojama Trio offered {Can(s, Trio)}");
                c(May(s, Act.Set, Neo), $"player {side}'s Machine: Set"); c(May(s, Act.Summon, Neo) == free, $"player {side}'s Machine: Normal Summon");
                if (free) { Use(s, Trio); c(s.D.P(1).MonstersOnField.Count(m => m.IsToken) == 3, "my Ojama Trio on the side of its controller: I Summon them"); }
            }
            foreach (bool on in new[] { true, false })
            {
                var l = T3(new[] { "Lekunga", "Oxygeddon", "Hydrogeddon", "Water Dragon", Jam }, none); Put(l, 0, "Lekunga"); Gy(l, 0, "Hydrogeddon"); Gy(l, 0, "Water Dragon"); if (on) SetTrap(l, 0, Jam, up: true); c(Can(l, "Lekunga") == !on, $"Lekunga pays for its token, Machine {on}: offered {Can(l, "Lekunga")}");
                var i = T3(new[] { "Spirit Illusion", Elf, Jam }, none); var e = Put(i, 0, Elf); var si = SetTrap(i, 0, "Spirit Illusion", up: true); si.EquippedTo = e; if (on) SetTrap(i, 0, Jam, up: true); c(Can(i, "Spirit Illusion") == !on, $"Spirit Illusion's token, Machine {on}: offered {Can(i, "Spirit Illusion")}");
                foreach (var seed in new[] { "Sinister Seeds", "Regenerating Rose" })
                {
                    var r = T3(new[] { "Sinister Seeds", "Regenerating Rose", "Kuriboh", Jam }, new[] { "Blue-Eyes White Dragon" }); if (seed[0] == 'S') SetTrap(r, 0, seed); var v = Put(r, 0, seed[0] == 'S' ? "Kuriboh" : seed); if (on) SetTrap(r, 0, Jam, up: true); Until(r, 1); Put(r, 1, "Blue-Eyes White Dragon"); r.D.RefreshPrompt(); r.Do(Act.ToBattle); Go(r); r.Do(Act.Attack, "Blue-Eyes White Dragon", v.Name);
                    bool asked = false; for (int g = 0; g < 30 && !r.Has(Ask.Battle) && !r.Has(Ask.Main); g++) { asked |= seed[0] == 'S' ? Offers(r, seed) : r.D.Pending!.Text.Contains(seed + " Token"); if (r.Has(Ask.Respond)) r.Pass(); else Go1(r); }
                    c(v.Loc == Loc.Grave && asked == !on, $"{seed}, Machine {on}: offered {asked}");
                }
            }
            var t = T3(new[] { Jam, Goat, Mst0 }, new[] { Goat }); SetTrap(t, 0, Jam, up: true); Until(t, 0); c(t.D.P(0).MonstersOnField.Count(m => m.Name == "Slime Token" && m.Attack) == 1, "its own Slime Token comes");
            Hand(t, 0, Goat, Mst0); Use(t, Mst0, Jam); c(Can(t, Goat), "the Machine gone: Scapegoat again");
        });
        // When does a card count as "Toon World"? The card itself also while its effects are negated (OCG: Imperial Order, Mystic Probe); Toon
        // Kingdom only while its effect applies: not negated, nor before its activation has resolved.
        T("Toon World negated or not yet resolved: Summons and destruction agree", c =>
        {
            const string Mer = "Toon Mermaid", World = "Toon World", King = "Toon Kingdom", Order = "Imperial Order", Mst = "Mystical Space Typhoon", Jam = "Magic Jammer";
            foreach (var (w, order, counts) in new[] { (World, false, true), (World, true, true), (King, false, true), (King, true, false) })
            {
                var s = T3(new[] { Mer, Mer, w }, new[] { Order, Tornado }); var on = Put(s, 0, Mer); var tw = SetTrap(s, 0, w, up: true); if (order) SetTrap(s, 1, Order, up: true); SetTrap(s, 1, Tornado); Hand(s, 0, Mer);
                c(May(s, Act.Summon, Mer) == counts, $"{w}, Imperial Order {order}: Toon Mermaid can be Summoned {May(s, Act.Summon, Mer)}");
                s.D.Destroy(tw).GetAwaiter(); Go(s); c(!tw.OnField && on.Loc == (counts ? Loc.Grave : Loc.Monster), $"{w}, Imperial Order {order}: destroyed, the Mermaid at {on.Loc}");
            }
            foreach (var (w, answer, dies) in new[] { (King, Mst, false), (World, Mst, true), (King, Jam, false), (World, Jam, false) })
            {
                var s = T3(new[] { Mer, w }, new[] { Mst, Jam, Neo }); var on = Put(s, 0, Mer); SetTrap(s, 1, answer); if (answer == Jam) Hand(s, 1, Neo); Hand(s, 0, w); var tw = s.D.P(0).Hand[0];
                s.D.RefreshPrompt(); s.Do(Act.Activate, w); for (int g = 0; g < 9 && s.Has(Ask.Respond) && !Offers(s, answer); g++) s.Pass(); c(Offers(s, answer), $"BOARD: {answer} answers {w}"); if (!Offers(s, answer)) continue;
                s.Respond(answer); Go(s, w); c(!tw.OnField && on.Loc == (dies ? Loc.Grave : Loc.Monster), $"{answer} chained to {w}: the Mermaid at {on.Loc}");
            }
            foreach (var (w, order) in new[] { (World, false), (King, false) }) { var s = T3(new[] { "Shadow Toon", w }, new[] { Neo }); SetTrap(s, 0, w, up: true); Put(s, 1, Neo); Hand(s, 0, "Shadow Toon"); c(Can(s, "Shadow Toon"), $"Shadow Toon with {w}"); }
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
        T("Gravity Bind and its kind stop the attack they answer", c =>
        {
            // 2026-12-26 user: activated on a declared attack, Gravity Bind let that attack through
            const string Bind = "Gravity Bind", Wall = "Wall of Revealing Light", Tribe = "The Regulation of Tribe", Loge = "Loge's Flame", Roar = "Threatening Roar", Tornado = "Dust Tornado", Valk = "Valkyrie Brunhilde";
            // attacker, card, option to name, does the attack stop
            foreach (var (foe, card, say, stops) in new[] { (Neo, Bind, "", true), ("Kuriboh", Bind, "", false), ("Elemental HERO Wildheart", Bind, "", false), (Neo, Wall, "2000", true), (Neo, Wall, "1000", false),
                (Neo, Tribe, "Spellcaster", true), (Neo, Tribe, "Dragon", false), (Neo, Loge, "", true), (Neo, Roar, "", false),
                (Neo, "Nightmare Wheel", "", true) })
            {
                var s = T3(new[] { foe }, new[] { card, Valk }); var a = Put(s, 0, foe); SetTrap(s, 1, card).SetTurn = -1; if (card == Loge) Put(s, 1, Valk);
                ToBattle(s); bool hit = false, used = false; s.D.OnEvent += e => hit |= e.Kind == EvKind.DamageCalc;
                s.Do(Act.Attack, foe, card == Loge ? Valk : "direct");
                for (int g = 0; g < 60 && s.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
                    if (!used && p.Kind == Ask.Respond && Offers(s, card)) { used = true; s.Respond(card); }
                    else if (p.Kind == Ask.Respond) s.Pass(); else s.D.Submit(new Command(p.Player, new[] { Math.Max(0, p.Options.FindIndex(o => o.Text == say)) }));
                c(used, $"BOARD: {card} answers {foe}"); c(hit != stops, $"{card} {say} on {foe}: attack {(hit ? "went on" : "stopped")}");
                c(a.Attacks == 1, $"{card}: the attack is used up ({a.Attacks})");
            }
            // destroyed in its own chain: it never applies
            var d = T3(new[] { Neo, Tornado }, new[] { Bind }); Put(d, 0, Neo); SetTrap(d, 0, Tornado).SetTurn = -1; SetTrap(d, 1, Bind).SetTurn = -1; ToBattle(d); int was = Lp(d, 1);
            d.Do(Act.Attack, Neo, "direct"); bool b = false, t = false;
            for (int g = 0; g < 60 && d.D.Pending is { Kind: not (Ask.Main or Ask.Battle) } p; g++)
                if (!b && p.Player == 1 && Offers(d, Bind)) { b = true; d.Respond(Bind); } else if (b && !t && p.Player == 0 && p.Kind == Ask.Respond && Offers(d, Tornado)) { t = true; d.Respond(Tornado); }
                else if (p.Kind == Ask.Respond) d.Pass(); else d.D.Submit(new Command(p.Player, new[] { Math.Max(0, p.Options.FindIndex(o => o.Card?.Name == Bind)) }));
            c(b && t, "BOARD: Dust Tornado chained to Gravity Bind"); c(Lp(d, 1) < was, "Gravity Bind destroyed in its chain: the attack goes on");
        });
        T("Hero Ring on the monster under attack: a replay", c =>
        {
            // 2026-12-26: OCG ruling (Yugipedia), the attacker may pick again; one under 1900 ATK goes on
            foreach (var (foe, replay) in new[] { ("Summoned Skull", true), ("Axe Raider", false) })
            {
                var s = T3(new[] { foe }, new[] { "Hero Ring", "Celtic Guardian", "Kuriboh" }); var a = Put(s, 0, foe); Put(s, 1, "Celtic Guardian"); Put(s, 1, "Kuriboh"); SetTrap(s, 1, "Hero Ring").SetTurn = -1;
                ToBattle(s); bool hit = false; s.D.OnEvent += e => hit |= e.Kind == EvKind.DamageCalc;
                s.Do(Act.Attack, foe, "Celtic Guardian"); c(With(s, "Hero Ring", "Celtic Guardian"), $"BOARD: Hero Ring answers {foe}");
                c(hit != replay, $"{foe}: attack {(hit ? "went on" : "called off")}");
                if (replay) c(a.Attacks == 0 && !CanStrike(s, foe, "Celtic Guardian") && CanStrike(s, foe, "Kuriboh"), "it may attack again, not the equipped monster");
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
        Patch1(T);
        RivalDeckCards(T); AttackChains(T);
        Patch2(T);
        Patch3(T);
        Patch4(T);
        Patch4Review(T);
        Patch5(T); Patch5b(T);
        Patch6(T);
        Patch6Review(T);
        Patch7(T); Patch7b(T);
        Patch8(T);
        Rev8(T);
        Patch9(T); Rev9(T);
        Patch10(T); Rev10(T); Patch11(T); Rev11(T); Patch12(T); Rev12(T); Patch13(T); Rev13(T); Patch14(T); Rev14(T); Patch15(T); Rev15(T); Patch16(T); Rev16(T); Patch17(T); Rev17(T); Patch18(T); Rev18(T); Patch19(T); Rev19(T); Patch20(T); Rev20(T); Patch21(T); Rev21(T); Unaffected(T); CpuUse(T); Costs(T); Both(T); Missing(T); Copies(T);
        Console.WriteLine($"labtest: {ok}/{total} cards pass");
        return fails == 0 ? 0 : 1;
    }
}
