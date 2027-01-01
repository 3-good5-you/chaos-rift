namespace PoC.Engine;

// Card movement and LP primitives. Every state change that scripts can cause goes through here.
public sealed partial class Duel
{
    void Detach(Card c)
    {
        var p = P(c.Controller);
        var o = P(c.Owner);
        switch (c.Loc)
        {
            case Loc.Deck: if (!o.Deck.Remove(c)) P(1 - c.Owner).Deck.Remove(c); break;
            case Loc.Hand: if (!p.Hand.Remove(c)) { Players[0].Hand.Remove(c); Players[1].Hand.Remove(c); } break;
            case Loc.Grave: if (!o.Grave.Remove(c)) P(1 - c.Owner).Grave.Remove(c); break;
            case Loc.Banished: if (!o.Banished.Remove(c)) P(1 - c.Owner).Banished.Remove(c); break;
            case Loc.Extra: o.Extra.Remove(c); break;
            case Loc.Monster: if (p.Monsters[c.Zone] == c) p.Monsters[c.Zone] = null; break;
            case Loc.Spell: if (p.Spells[c.Zone] == c) p.Spells[c.Zone] = null; break;
            case Loc.Field: if (p.FieldZone == c) p.FieldZone = null; break;
        }
        c.Loc = Loc.None;
        c.Zone = -1;
    }

    /// Move a card. Handles leaving-the-field cleanup, tokens, Fusion monsters returning to the
    /// Fusion Deck and grave-to-banish replacement. Raises LeftField / ToGrave / ToHand.
    Card? fated;   // Destroy already asked whether it is unaffected, before the first card of the group left
    public async Flow MoveTo(Card c, Loc dest, bool top = true, Card? by = null, bool battle = false)
    {
        if (fated != c && paying == 0 && Shrugs(c, by)) return;   // an "unaffected by Traps" monster stays put (costs still work)
        if (c.Loc == Loc.Grave && by != null && (paying == 0 || dest == Loc.Banished) && NecroLocked(c.Owner)) return;   // Necrovalley: GY cards stay put
        fated = null;
        if (dest == Loc.Banished && Unbanishable(c)) return;
        var asked = dest;
        var from = c.Loc;
        bool wasOnField = c.OnField;
        int controllerBefore = c.Controller, levelBefore = c.Loc == Loc.Monster ? Level(c) : 0;
        bool faceUpBefore = c.FaceUp;
        var varsBefore = wasOnField ? new Dictionary<string, int>(c.Vars) : null;
        if (wasOnField && c.FaceUp && Negated(c)) varsBefore!["negated"] = 1;   // its effect was off when it left (Royal Decree): X.WasVar
        var equips = wasOnField && c.Loc == Loc.Monster ? EquipsOf(c).ToList() : new();
        var banisher = by;   // a card that banishes instead (Macro Cosmos), not the one that destroyed it
        if (dest == Loc.Grave && ((wasOnField && Allowed(Q.Banish, c)) || Allowed(Q.BanishAny, c))) { dest = Loc.Banished; banisher = allower; }
        if (wasOnField && c.FaceUp && c.Loc == Loc.Monster && S(c)?.LeaveToBanish == true && !Negated(c)) dest = Loc.Banished;   // Dark Magician of Chaos
        if (wasOnField && c.Loc == Loc.Monster && c.Var("leavebanish") == 1) dest = Loc.Banished;   // Living Fossil: "banish it when it leaves the field"
        if (dest == Loc.Grave && S(c)?.GraveToBanish is { } gb && gb(X(c), c.Loc, battle, paying == 0 && by != null)) dest = Loc.Banished;
        if (dest == Loc.Banished && asked != dest && Unbanishable(c)) dest = asked;
        if (c.Data.IsFusion && dest is Loc.Deck or Loc.Hand) dest = Loc.Extra;
        if (dest == Loc.Hand && c.Loc == Loc.Monster && c.Data.IsMonster && !c.IsToken && !Unbanishable(c) && Forbidden(Q.FieldToHand, c)) dest = Loc.Banished;   // Degenerate Circuit
        Detach(c);
        if (wasOnField) { c.ResetFieldState(); c.Controller = c.Owner; }
        if (from == Loc.Hand) { c.Vars.Remove("voltanis"); c.Vars.Remove("vandal"); c.Vars.Remove("lvset"); c.Vars.Remove("lvdown"); }   // Level Conversion Lab, Cost Down: that Level was for the card in the hand (kept when Summoned from it)
        if (from == Loc.Grave) { c.Vars.Remove("fusionmat"); c.Vars.Remove("freetribute"); c.Vars.Remove("fox"); }   // left the GY: no longer "used as Fusion Material", a fresh copy
        if (dest is Loc.Deck or Loc.Hand or Loc.Extra) Flags.Remove($"proper{c.Uid}");   // a new proper Summon is needed
        if (dest == Loc.Grave) c.Vars["gyturn"] = Turn;
        if (from is Loc.Grave or Loc.Deck or Loc.Hand || dest is Loc.Deck or Loc.Hand or Loc.Extra) Flags.Remove($"neg{c.Uid}");
        if (wasOnField) LeftFieldLog.Add((c, controllerBefore, levelBefore, dest, Turn, faceUpBefore, varsBefore!));
        if (dest is Loc.Deck or Loc.Hand or Loc.Extra) c.FaceUp = false;
        if (dest is Loc.Grave or Loc.Banished) c.FaceUp = true;
        if (c.IsToken && dest != Loc.Monster) { c.Loc = Loc.None; }
        else
        {
            var o = P(c.Owner);
            c.Loc = dest;
            switch (dest)
            {
                case Loc.Deck: if (top) o.Deck.Insert(0, c); else o.Deck.Add(c); break;
                case Loc.Hand: o.Hand.Add(c); break;
                case Loc.Grave: o.Grave.Add(c); break;
                case Loc.Banished: o.Banished.Add(c); break;
                case Loc.Extra: o.Extra.Add(c); break;
                default: throw new ArgumentException("Use Place() for field zones");
            }
        }
        if (wasOnField)
        {
            await Raise(new Ev { Kind = EvKind.LeftField, Card = c, From = from, Other = by, Battle = battle, Player = c.Owner });
            foreach (var e in equips) if (e.OnField) await MoveTo(e, Loc.Grave);
        }
        if (c.Loc == Loc.Grave && by != null && by.Controller != c.Owner) Flags[$"sentbyopp{c.Uid}"] = Turn;
        if (c.Loc == Loc.Grave) await Raise(new Ev { Kind = EvKind.ToGrave, Card = c, From = from, Other = by, Battle = battle, Player = c.Owner, Group = sending != 0 ? sending : SentTogether() });
        if (c.Loc == Loc.Hand && from != Loc.Deck) await Raise(new Ev { Kind = EvKind.ToHand, Card = c, From = from, Other = by, Player = c.Owner });
        if (c.Loc == Loc.Banished) { c.Vars["banishturn"] = Turn; await Raise(new Ev { Kind = EvKind.Banished, Card = c, From = from, Other = banisher, Player = c.Owner, Cost = paying > 0 }); }
        CheckWin();
    }

    /// Put a card into a field zone of `player`. zone -1 = first free.
    public bool Place(Card c, int player, Loc loc, int zone = -1)
    {
        if (c.Loc == Loc.Grave && loc != Loc.Monster && NecroLocked(c.Owner)) return false;   // Necrovalley: not Set, placed or equipped from the GY (Summons ask for themselves)
        var p = P(player);
        Flags.Remove($"tributed{c.Uid}");   // back on the field: that Tribute is over
        if (loc == Loc.Field)
        {
            if (p.FieldZone != null) return false;
            Detach(c);
            p.FieldZone = c; c.Loc = Loc.Field; c.Zone = 0; c.Controller = player;
            return true;
        }
        var arr = loc == Loc.Monster ? p.Monsters : p.Spells;
        if (zone < 0) zone = Array.IndexOf(arr, null);
        if (zone < 0 || arr[zone] != null) return false;
        if (loc == Loc.Spell && c.Loc != Loc.Spell && p.FreeSpellZones == 0) return false;
        // Blocked zones: Monster Zones in bits 0-4 (Ground Collapse), Spell & Trap Zones in bits 8-12 (Seismic Shockwave).
        int sh = loc == Loc.Monster ? 0 : 8;
        if (Flags.TryGetValue($"blocked{player}", out var mask) && (mask & (1 << (zone + sh))) != 0)
        {
            zone = Enumerable.Range(0, 5).FirstOrDefault(z => arr[z] == null && (mask & (1 << (z + sh))) == 0, -1);
            if (zone < 0) return false;
        }
        if (!c.OnField) Flags.Remove(c.NegKey);   // "negated" was for the card it was before (set after it went back to the Deck)
        if (!c.OnField) Untie(c);   // from off the field only: a Crystal Beast moved to the Spell Zone raises LeftField after this
        Detach(c);
        arr[zone] = c; c.Loc = loc; c.Zone = zone; c.Controller = player;
        return true;
    }

    /// 2.5.1 audit (2026-12-06): a card arriving on the field is a new card, so no Tie() link (tie{uid} flag) points at it or
    /// out of it any more. A monster that left and came back was still the target of the card left on the field (Soul
    /// Resurrection, Future Fusion, Shattered Axe...). Links are made after the arrival, never before it.
    void Untie(Card c)
    {
        foreach (var k in Flags.Where(f => f.Key.StartsWith("tie") && (f.Value == c.Uid + 1 || f.Key == $"tie{c.Uid}")).Select(f => f.Key).ToList()) Flags.Remove(k);
    }

    /// Free zones of its controller's that a card on the field keeps from being used: Phantom Dragon ("blocks": how many were free
    /// to be taken as it came), Mystical Cards of Light.
    public int Holds(Card c) => c is not { FaceUp: true } ? 0
        : c.Loc == Loc.Spell ? c.Name == "Mystical Cards of Light" && !Negated(c) ? 1 : 0
        : c.Loc == Loc.Monster && S(c)?.BlocksOwnZones is > 0 and var n && !Negated(c) ? c.Vars.TryGetValue("blocks", out var had) ? had : n : 0;

    /// Free Spell & Trap Zones that can't be used: Seismic Shockwave's, and one per Mystical Cards of Light.
    internal int LockedSpellZones(int player)
    {
        var l = P(player).Spells;
        int n = 0, mask = Flags.GetValueOrDefault($"blocked{player}") >> 8;
        for (int z = 0; z < l.Length; z++)
            if (l[z] is not { } c) n += mask >> z & 1;
            else n += Holds(c);
        return n;
    }

    public int FreeMonsterZones(int player)
    {
        var p = P(player);
        Flags.TryGetValue($"blocked{player}", out var mask);
        int free = Enumerable.Range(0, 5).Count(z => p.Monsters[z] == null && (mask & (1 << z)) == 0);
        // ponytail: counted, not marked: which 2 zones Phantom Dragon takes makes no difference but for the look.
        // "blocks": how many were free to be taken as it came (2026-12-22: beside 3 monsters it also took the zone one of them left).
        foreach (var m in p.Monsters) if (free > 0 && m != null) free = Math.Max(0, free - Holds(m));
        return free;
    }

    public IEnumerable<Card> EquipsOf(Card m) => FieldCards.Where(e => e.EquippedTo == m);

    // ---- destruction

    public Flow Destroy(Card c, Card? by = null) => Destroy(new[] { c }, by);
    public Card? Destroyer;
    /// While a DestroyInstead is asked: all that would be destroyed at the same time (none of them can take another's place).
    public IReadOnlyList<Card> Together = Array.Empty<Card>();
    int groups;
    /// Cards destroyed at the same time share this number while their Destroyed events run: "each time a monster(s) is destroyed" counts once.
    public int DestroyGroup;
    public Card? Targeter;    // the card choosing targets right now ("cannot be targeted by monster effects")
    int sending;              // cards on their way to the GY together (destroyed, discarded, Tributed for one Summon): Ev.Group
    int payGroup;
    /// Milled, fused or paid together: one cost, or one resolving effect, sends its cards at the same time.
    int SentTogether() => paying > 0 ? payGroup : resolving > 0 && Resolving is { } l ? l.SentGroup != 0 ? l.SentGroup : l.SentGroup = ++groups : ++groups;
    internal int paying;      // inside a Cost delegate: discards there are costs, not "by a card effect"

    /// "While face-up on the field, this card cannot be banished" (Miracle Jurassic Egg).
    public bool Unbanishable(Card c) => c.Loc == Loc.Monster && c.FaceUp && Forbidden(Q.Banish, c);
    /// Cards in this player's GY can't be moved by effects or banished (Gravekeeper's Chief: not its controller's GY).
    public bool NecroLocked(int owner) => Necrovalley() && !TurnFlags.Contains("necroexempt") && !P(owner).MonstersOnField.Any(m => m.FaceUp && m.Name == "Gravekeeper's Chief" && !Negated(m));
    /// ...any of these: an effect that would also do something else is negated as a whole (Pot of Avarice draws nothing).
    public bool NecroLocked(IEnumerable<Card> cards) => cards.Any(c => c.Loc == Loc.Grave && NecroLocked(c.Owner));
    public bool Necrovalley() => Sources().Any(s => s.c.Name == "Necrovalley" && s.c.Loc == Loc.Field);

    /// The card whose effect is being checked by Unaffected (Q.AffectedByMonster / AffectedBySpell scripts read it).
    public Card? Affecting;
    /// Unaffected by this card's effect (Trap effects: Q.AffectedByTrap; Spell effects: Q.AffectedBySpell).
    public bool Unaffected(Card c, Card? by) => by != null && by != c && c.Loc == Loc.Monster && (Affecting = by) != null
        && ((by.Data.IsTrap && Forbidden(Q.AffectedByTrap, c)) || (by.Data.IsMonster && by.AsMonster == null && Forbidden(Q.AffectedByMonster, c)) || (by.Data.IsSpell && !by.IsSpellLike && Forbidden(Q.AffectedBySpell, c) && (c.Data.Modern || S(c)?.Forbid?.Invoke(X(c), Q.AffectedBySpell, c) != true)));   // PoC cards with an immunity of their own keep their original handling   // the card whose effect is destroying (for Q.DestroyByEffect: "cannot be destroyed by Spell effects")

    readonly HashSet<Card> shrugged = new();   // told about it once per chain link
    /// Unaffected, asked where the resolving effect would act on `c`: the field then says so (EvKind.Unaffected).
    internal bool Shrugs(Card c, Card? by)
    {
        if (!Unaffected(c, by)) return false;
        if (IsResolving && paying == 0 && Resolving?.Card == by && shrugged.Add(c)) OnEvent?.Invoke(new Ev { Kind = EvKind.Unaffected, Card = c, Other = by, Player = c.Controller });
        return true;
    }

    /// The targets unaffected by `by`, with all an effect could change on them (some effects still work on them: Rush Recklessly).
    List<(Card Card, int Stint, int Atk, int Def, bool Up, bool Defense, int Side, int Equips)> Untouched(IEnumerable<Card> targets, Card by)
    {
        var was = Affecting;   // Unaffected writes it; a duel no one watches never comes here and must stay the same
        var l = targets.Where(t => t.Loc == Loc.Monster && Unaffected(t, by)).Select(t => (t, t.Stint, Atk(t), Def(t), t.FaceUp, t.Defense, t.Controller, EquipsOf(t).Count())).ToList();
        Affecting = was;
        return l;
    }

    /// Something could save it when it would be destroyed.
    bool MaySave(Card c) => c.Counters("guard") > 0 || S(c)?.DestroyInstead != null || P(c.Controller).Grave.Append(P(c.Controller).FieldZone).Any(g => g != null && S(g)?.GraveSave != null);

    async Flow<bool> GraveSave(Card c, bool battle)
    {
        foreach (var g in P(c.Controller).Grave.ToList())
            if (S(g)?.GraveSave is { } f && await f(X(g), c, battle)) return true;
        // ...or a face-up Field Spell that saves it (Toon Kingdom: banish the top card of the Deck instead).
        if (P(c.Controller).FieldZone is { FaceUp: true } fz && !Negated(fz) && S(fz)?.GraveSave is { } ff && await ff(X(fz), c, battle)) return true;
        return false;
    }

    /// These cards leave the field together (Giant Trunade): remember now which are negated.
    public void MarkNegated(IEnumerable<Card> l) { foreach (var c in l.Where(c => c.OnField && c.FaceUp && Negated(c)).ToList()) c.Vars["negated"] = 1; }

    int grouping;   // inside a Destroy, or a battle's two losers
    readonly List<Func<Flow>> groupGone = new();
    /// Run once everything being destroyed together has left the field: an effect that needs those zones, or those cards in the GY
    /// (2026-12-23: Spear Cretin in a Dark Hole, the opponent's field still counted as full).
    /// `c`, `e`: held back, it runs outside c's own reaction, so it says itself that c's effect ran (the glow, 2026-12-27).
    public Flow WhenGroupGone(Func<Flow> run, Card? c = null, Ev? e = null)
    {
        groupGone.Add(c == null || e == null || grouping == 0 ? run : async () => { int before = Seq; await run(); if (Seq != before) OnTriggered?.Invoke(c, before, e); });
        return GroupGone();
    }
    async Flow GroupGone()
    {
        while (grouping == 0 && groupGone.Count > 0) { var run = groupGone[0]; groupGone.RemoveAt(0); await run(); }
    }

    public async Flow Destroy(IEnumerable<Card> list, Card? by = null, bool battle = false, bool banish = false, Loc to = Loc.Grave)   // banish / to: "destroy and banish", "place it on top of the Deck instead of sending it to the GY" - never touches the GY
    {
        var l = list.Where(c => c.OnField && (battle || !Dying.Contains(c) || MaySave(c))).Distinct().ToList();   // one dying beside it is destroyed by the battle, not by its effect; not one the battle may leave alive (Gyroid)
        // destroyed together: what was negated when they were destroyed, not after Royal Decree went first
        var negated = l.Count > 1 ? l.Where(c => c.FaceUp && Negated(c)).ToList() : null;
        int group = battle ? -BattleNo : ++groups;
        // ...and what was protected, also by a card that goes in the same group (The Lady in Wight and Skull Servant)
        Destroyer = by;
        var kept = battle ? new() : l.Where(c => Shrugs(c, by) || Forbidden(Q.DestroyByEffect, c)).ToHashSet();
        Destroyer = null;
        var leaving = Leaving;
        if (!battle) Leaving = l.Except(kept).ToList();
        grouping++;
        try {
        foreach (var c in l)
        {
            if (!c.OnField || kept.Contains(c)) continue;
            // Guard Counter: "if that card would ever be destroyed, remove 1 Guard Counter from it instead".
            if (c.Counters("guard") > 0) { c.Vars["ctr:guard"] = c.Counters("guard") - 1; Seq++; continue; }
            Destroyer = by;   // "would be destroyed by an opponent's card / an effect that does not target it" ask for it
            var before = Together; Together = l;
            bool saved = S(c)?.DestroyInstead is { } inst && c.FaceUp && !Negated(c) && await inst(X(c), battle);
            Destroyer = null; Together = before;
            if (saved) continue;
            // A GY card banished instead (Machine Angel Ritual): "if a LIGHT monster you control would be destroyed".
            if (await GraveSave(c, battle)) continue;
            // An equip destroyed instead (Armored Cybern): "if the equipped monster would be destroyed by a card effect".
            if (!battle && c.Loc == Loc.Monster && EquipsOf(c).FirstOrDefault(e => !l.Contains(e) && e.FaceUp && !Negated(e) && S(e)?.EffectShield?.Invoke(X(e), c) == true) is { } sub)
            { await Destroy(sub, by); continue; }
            if (!battle && c.Data.IsTrap && c.Loc == Loc.Spell && TurnFlags.Contains($"faketrap{c.Controller}")
                && !(Classic && c.FaceUp && c.Data.Is("Normal")) && c.Name != "Fake Trap") continue;
            var loc = c.Loc;
            Flags[$"destroyed{c.Uid}"] = Turn;
            // Crystal Beasts: destroyed face-up in a Monster Zone, it may stay as a Continuous Spell instead of going to the GY.
            if (loc == Loc.Monster && c.FaceUp && S(c)?.ToSpellZone?.Invoke(X(c)) == true && P(c.Controller).FreeSpellZones > 0
                && await YesNo(c.Controller, $"Place {c.Name} in your Spell & Trap Zone as a Continuous Spell?", c))
            {
                int ctl = c.Controller; var worn = EquipsOf(c).ToList();   // they lose their monster (2026-12-23: they stayed on the field)
                c.ResetFieldState();
                Place(c, ctl, Loc.Spell);
                c.FaceUp = true; c.Vars["asspell"] = 1;
                await Raise(new Ev { Kind = EvKind.Placed, Card = c, Player = ctl });
                await Raise(new Ev { Kind = EvKind.LeftField, Card = c, From = loc, Other = by, Battle = battle, Player = c.Owner });
                foreach (var e in worn) if (e.OnField) await MoveTo(e, Loc.Grave);
                DestroyGroup = group;
                await Raise(new Ev { Kind = EvKind.Destroyed, Card = c, Other = by, Battle = battle, From = loc, Player = c.Owner });
                continue;
            }
            if (negated?.Contains(c) == true) c.Vars["negated"] = 1;
            if (battle && muted.Contains(c)) Flags[$"neg{c.Uid}"] = 1;
            fated = c; sending = group;
            await MoveTo(c, banish && !Unbanishable(c) ? Loc.Banished : to, by: by, battle: battle);
            sending = 0;
            DestroyGroup = group;
            await Raise(new Ev { Kind = EvKind.Destroyed, Card = c, Other = by, Battle = battle, From = loc, Player = c.Owner });
        }
        } finally { Leaving = leaving; grouping--; }
        await GroupGone();
    }

    /// Put a card into `player`'s hand without changing its owner (Graverobber).
    public void TakeToHand(Card c, int player)
    {
        Detach(c);
        c.Loc = Loc.Hand; c.Controller = player; c.FaceUp = false;
        P(player).Hand.Add(c);
    }

    public async Flow ToGrave(Card c, Card? by = null) => await MoveTo(c, Loc.Grave, by: by);
    public async Flow Banish(Card c, Card? by = null) { if (c.Loc != Loc.Banished) await MoveTo(c, Loc.Banished, by: by); }
    /// A card searched from the Deck to the hand is shown to the opponent (Sangan, Witch of the Black Forest...).
    public async Flow ToHand(Card c, Card? by = null)
    {
        bool searched = c.Loc == Loc.Deck;
        if (searched && Forbidden(Q.Search, c)) return;   // Deck Lockdown: no adding from the Deck except by drawing
        await MoveTo(c, Loc.Hand, by: by);
        if (searched && c.Loc == Loc.Hand) { Reveal(1 - c.Owner, c); await Added(c, by); }
    }
    /// A card went from its Deck to the hand by an effect that isn't a draw (Drastic Drop Off waits for it).
    public async Flow Added(Card c, Card? by) { if (Answered(EvKind.Searched)) await Raise(new Ev { Kind = EvKind.Searched, Card = c, Other = by, Player = c.Owner }); }

    public async Flow ToDeck(Card c, bool top = true, bool shuffle = false, Card? by = null)
    {
        if (c.Loc == Loc.Grave && paying == 0 && NecroLocked(c.Owner)) return;   // Necrovalley, before Transmigration Break would banish it
        if (c.Loc == Loc.Grave && Forbidden(Q.GraveToDeck, c)) { await Banish(c); return; }   // Transmigration Break: banished instead
        await MoveTo(c, Loc.Deck, top, by);
        if (shuffle) Shuffle(c.Owner);
    }

    /// Mix this player's face-down monsters among the zones they are in (Wandering Mummy). None leaves the field, so nothing reacts.
    public void Rearrange(int player)
    {
        var l = P(player).MonstersOnField.Where(m => !m.FaceUp).ToList();
        if (l.Count < 2) return;
        var zones = l.Select(m => m.Zone).ToList();
        Rng.Shuffle(zones);
        for (int i = 0; i < l.Count; i++) { P(player).Monsters[zones[i]] = l[i]; l[i].Zone = zones[i]; }
        Seq++;
        OnEvent?.Invoke(new Ev { Kind = EvKind.Shuffled, Player = player, Cards = l });
    }

    public void Shuffle(int player) { Rng.Shuffle(P(player).Deck); OnEvent?.Invoke(new Ev { Kind = EvKind.Shuffled, Player = player }); }

    /// Test hook (Engine.Check log replay): swap a copy of `name` from the Deck into the hand,
    /// putting a hand card that is not `name` back in its place. Not reachable from commands.
    /// `cost` ranks hand cards to give up (lowest first; negative = keep).
    internal bool ConjureToHand(int player, string name, Func<Card, int> cost)
    {
        var p = P(player);
        if (p.Hand.Any(c => c.Name == name)) return true;
        int di = p.Deck.FindIndex(c => c.Name == name);
        var victim = p.Hand.Where(c => cost(c) >= 0).OrderBy(cost).FirstOrDefault();
        if (di < 0 || victim == null) return false;
        int hi = p.Hand.IndexOf(victim);
        var (d, h) = (p.Deck[di], p.Hand[hi]);
        p.Deck[di] = h; h.Loc = Loc.Deck;
        p.Hand[hi] = d; d.Loc = Loc.Hand; d.Controller = player;
        return true;
    }

    public readonly List<Card> Discarding = new();   // on their way out together: the Discarded event follows once all are in the GY (Night Assailant)

    public async Flow Discard(int player, IEnumerable<Card> list, Card? by = null, bool random = false)
    {
        var l = list.ToList();
        Discarding.AddRange(l);
        int g = ++groups;
        foreach (var c in l) { Flags[$"discarded{c.Uid}"] = Turn; sending = g; await MoveTo(c, Loc.Grave, by: by); sending = 0; }   // Super Rejuvenation counts these
        Discarding.RemoveAll(l.Contains);
        if (l.Count > 0) await Raise(new Ev { Kind = EvKind.Discarded, Player = player, Cards = l, Amount = l.Count, Other = by, Arg = random ? 1 : 0, Cost = paying > 0 });   // Arg 1: picked at random
    }

    public async Flow DiscardRandom(int player, int n, Card? by = null)
    {
        var h = P(player).Hand;
        var l = new List<Card>();
        for (int i = 0; i < n && h.Count > l.Count; i++)
        {
            var rest = h.Except(l).ToList();
            l.Add(rest[Rng.Int(rest.Count)]);
        }
        await Discard(player, l, by, random: true);
    }

    // ---- draw / LP

    /// The Drew event's Arg: 1 = the normal draw, 2 = another draw in that player's own Draw Phase, 0 = any other.
    public async Flow Draw(int player, int n, bool drawPhase = false)
    {
        if (!drawPhase && Forbidden(Q.Draw, null, player)) return;   // Protector of the Sanctuary
        var p = P(player);
        var drawn = new List<Card>();
        for (int i = 0; i < n; i++)
        {
            if (p.Deck.Count == 0) throw new DuelOver(1 - player, "deck out");
            var c = p.Deck[0];
            Detach(c);
            c.Loc = Loc.Hand;
            c.Controller = player;
            p.Hand.Add(c);
            drawn.Add(c);
        }
        CheckWin();
        if (n > 0) await Raise(new Ev { Kind = EvKind.Drew, Player = player, Amount = n, Arg = drawPhase ? 1 : Turn > 0 && Phase == Phase.Draw && player == TurnPlayer ? 2 : 0, Cards = drawn });
    }

    /// "Skip your next (n) Draw Phases": the next ones are the same for every such card, so they don't add up.
    public void SkipDraw(int player, int n = 1) { Flags[$"skipdraw{player}"] = Math.Max(Flags.GetValueOrDefault($"skipdraw{player}"), n); Seq++; }

    public Link? PainLink; public int PainPlayer;
    public Link? AbsorbLink; public int AbsorbPlayer;
    bool asGain, asDamage;   // turned into LP gain / into damage already: each only once (Prime Material Dragon beside Darklord Nurse Reficule)
    public async Flow Damage(int player, int amount, Card? src = null, bool battle = false)
    {
        if (amount <= 0) return;
        if (Forbidden(Q.TakeDamage, src, player)) return;
        if (!battle && Forbidden(Q.TakeEffectDamage, null, player)) return;
        if (!battle && AbsorbLink != null && IsResolving && Resolving == AbsorbLink && player == AbsorbPlayer) { await Gain(player, amount, src); return; }   // Energy-Absorbing Monolith
        if (!battle && PainLink != null && Resolving == PainLink && player == PainPlayer) player = 1 - player;   // Spell of Pain
        if (TurnFlags.Contains($"rainbowlife{player}")) { await Gain(player, amount, src); return; }   // Rainbow Life
        if (!battle && !asGain && Allowed(Q.DamageIsGain, null, player)) { asGain = true; try { await Gain(player, amount, src); } finally { asGain = false; } return; }
        asGain = asDamage = false;
        P(player).Lp = Math.Max(0, P(player).Lp - amount); // LP stops at 0 (the original kept it unsigned)
        await Raise(new Ev { Kind = EvKind.Damage, Player = player, Amount = amount, Battle = battle, Other = src });
    }

    /// Both players take `amount` at the same time: a double 0 LP is a draw, not a loss for whoever was hit first.
    public async Flow DamageBoth(int first, int amount, Card? src = null)
    {
        holdWin++;
        try { await Damage(first, amount, src); await Damage(1 - first, amount, src); }
        finally { holdWin--; }
        CheckWin();
    }

    public async Flow Gain(int player, int amount, Card? src = null)
    {
        if (amount <= 0) return;
        if (!asDamage && Allowed(Q.GainIsDamage, null, player)) { asDamage = true; try { await Damage(player, amount, src); } finally { asDamage = false; } return; }
        asGain = asDamage = false;
        P(player).Lp += amount;
        await Raise(new Ev { Kind = EvKind.Gain, Player = player, Amount = amount, Other = src });
    }

    /// Paying LP as a cost (not damage: never prevented).
    public void Pay(int player, int amount, Card? src = null)
    {
        if (paying > 0 && src != null && src.Data.IsSpell && CountActive("Spell Economics", player) > 0) return;   // Spell Economics: no LP costs for Spells
        Seq++;
        Flags[$"paid{player}:{Turn}"] = Flags.GetValueOrDefault($"paid{player}:{Turn}") + amount;   // Life Absorbing Machine
        P(player).Lp = Math.Max(0, P(player).Lp - amount);
        OnEvent?.Invoke(new Ev { Kind = EvKind.Damage, Player = player, Amount = amount, Arg = 1 });
        foreach (var (sc, s) in Sources().ToList()) s.Paid?.Invoke(X(sc), player, amount, src);   // Battle-Scarred
        CheckWin();
    }

    /// "Lose LP" / "LP become": neither damage nor a payment.
    public void LoseLp(int player, int amount)
    {
        Seq++;
        P(player).Lp = Math.Max(0, P(player).Lp - amount);
        OnEvent?.Invoke(new Ev { Kind = EvKind.Damage, Player = player, Amount = amount, Arg = 1 });
        CheckWin();
    }

    /// Send the top `n` cards of a Deck to the GY at the same time (Ev.Group); returns those that got there (Macro Cosmos: none).
    public async Flow<List<Card>> Mill(int player, int n, Card by)
    {
        var there = new List<Card>();
        int g = paying > 0 || resolving > 0 ? 0 : ++groups;
        flipping++;   // nobody responds between the cards (to Wulf's Summon): the window opens after the last one
        try
        {
            foreach (var c in P(player).Deck.Take(n).ToList())
            {
                c.Vars.Remove("gyturn");
                sending = g; await ToGrave(c, by); sending = 0;
                if (c.Var("gyturn") == Turn) there.Add(c);
            }
        }
        finally { flipping--; }
        await OpenQueued();
        return there;
    }

    /// Self-Destruct Button: both LP become 0 at once (a draw).
    public void BothToZero()
    {
        holdWin++;
        try { foreach (var p in Players) LoseLp(p.Index, p.Lp); } finally { holdWin--; }
        CheckWin();
    }

    // ---- summons / positions / control

    /// `kind`/`by`: how and by which card (Summoning conditions of official cards); `ignore`: "ignoring its Summoning conditions".
    /// `player` = whose field it goes to; `summoner` = who Special Summons it, when that is the other player (Ojama Trio, Lava
    /// Golem): "cannot Special Summon" locks the summoner.
    public bool CanSpecialSummon(Card c, int player, SummonKind kind = SummonKind.Special, Card? by = null, bool ignore = false, bool ignoreZones = false, int summoner = -1) =>
        (ignoreZones || FreeMonsterZones(player) > 0) && !SummonForbidden(c, player, by, summoner < 0 ? player : summoner) && SummonConditionOk(c, kind, by, ignore, summoner < 0 ? player : summoner)
        && !(kind == SummonKind.Fusion && CountActive("Non-Fusion Area") > 0) && (ignore || ReviveTributes(c, summoner < 0 ? player : summoner)?.Any() != false);

    bool SummonForbidden(Card c, int player, Card? by, int summoner)
    {
        QueryBy = by;
        try { return Forbidden(Q.SpecialSummon, c, summoner, player); } finally { QueryBy = null; }
    }
    /// The card whose effect would Special Summon, while Q.SpecialSummon is asked (null: none, or not known).
    public Card? QueryBy;

    /// "This card cannot be Special Summoned from the GY, unless you Tribute 1 Dragon monster" (Tyrant Dragon): what the player Summoning it
    /// could Tribute; null when it asks for nothing.
    internal IEnumerable<Card>? ReviveTributes(Card c, int summoner) => c.Loc == Loc.Grave && S(c)?.ReviveTribute is { } ok ? Tributable(summoner).Where(m => ok(X(c), m)) : null;

    /// Official Summoning conditions. "Must be Fusion Summoned" / "Must be Special Summoned with X" monsters: only that way;
    /// once properly Summoned, an effect that ignores Summoning conditions may bring them back (not Monster Reborn).
    /// Ritual Monsters and "Cannot be Normal Summoned/Set. Must first be / can only be Special Summoned by ..." monsters
    /// (Gate Guardian, Dark Necrofear, Spirit of Flames): from the GY or banished only once properly Summoned
    /// (2026-11-29 summons check: Monster Reborn revived a discarded Black Luster Soldier or Gate Guardian).
    /// A Ritual Summon is itself the proper Summon, also from the GY (cards that Ritual Summon from the GY).
    static readonly Dictionary<CardData, bool> proper = new();
    public static bool NeedsProper(CardData d)
    {
        lock (proper)
        {
            if (proper.TryGetValue(d, out var v)) return v;
            var t = d.Desc.ToLowerInvariant();   // the engine follows Desc; PoC text: "This card can only be Special Summoned by ..."
            // "by offering": Perfectly Ultimate Great Moth and Dark Sage are worded their own way (2026-12-24: Pinch Hopper brought the Moth from the hand).
            return proper[d] = d.IsMonster && !d.IsFusion && (d.IsRitual || t.Contains("can only be special summoned") || t.Contains("by offering") || t.Contains("cannot be normal summoned") && !t.Contains("special summoned by a card effect")   // Wulf: any card effect may, from the GY too
                && (t.Contains("must first be special summoned") || t.Contains("can only be special summoned") || t.Contains("must be special summoned")));
        }
    }

    bool SummonConditionOk(Card c, SummonKind kind, Card? by, bool ignore, int summoner)
    {
        // One never properly Summoned stays in the GY even for "ignoring its Summoning conditions" (Illusion Gate, 2026-12-24: not only Ritual Monsters).
        // Not for the card its own text names as the way: Knight's Title brings Dark Magician Knight "from your hand, Deck or Graveyard" (2026-12-24;
        // in quotation marks: "Yubel" is not "Yubel - Terror Incarnate").
        if ((!ignore || c.Data.IsRitual || c.Loc == Loc.Grave) && kind != SummonKind.Ritual && c.Loc is Loc.Grave or Loc.Banished && by != c && NeedsProper(c.Data) && !Flags.ContainsKey($"proper{c.Uid}")
            && !(by != null && c.Data.Desc.Contains($"\"{by.Name}\""))) return false;
        // A Ritual Monster in the hand or Deck: only by a Ritual Summon (2026-12-22: any "Special Summon from your hand" effect could bring it).
        if (!ignore && kind != SummonKind.Ritual && c.Data.IsRitual && c.Loc is Loc.Hand or Loc.Deck && by != c) return false;
        var s = S(c);
        // "Must be Special Summoned (from your hand) by...": from the hand or Deck only by itself or a card its text names (Doom Shaman brought Desert Twister).
        if (!ignore && by != null && by != c && s?.SummonOk == null && kind == SummonKind.Special && c.Loc is Loc.Hand or Loc.Deck && NeedsProper(c.Data)
            && !c.Data.Desc.Contains(by.Name) && !c.Data.Desc.Contains("by a card effect")) return false;
        if (s == null || (!s.MustFusion && s.SummonOk == null)) return true;
        // Ignoring Summoning conditions: from the hand, Deck or Extra Deck; from the GY / banished only once properly Summoned,
        // unless it could be Normal Summoned ("Cannot be Special Summoned" monsters like Ancient Gear Golem).
        if (ignore) return c.Loc is Loc.Hand or Loc.Deck or Loc.Extra || Flags.ContainsKey($"proper{c.Uid}")
            || (!s.MustFusion && !s.NoNormalSummon && !c.Data.IsFusion && !c.Data.IsRitual);
        if (s.MustFusion) return kind == SummonKind.Fusion && c.Loc == Loc.Extra;
        var x = X(c); x.By = summoner;   // "unless you control X": you = who Summons it, not whose GY it lies in (2026-12-24: Monster Reborn on the rival's Guardian)
        return s.SummonOk!(x, by, kind);
    }

    /// Monsters one effect Special Summons share it ("each time a monster(s) is Special Summoned": once).
    public int SummonBatch;
    int batchTurn; Card? batchBy; Link? batchLink;
    bool BatchGoesOn(Card? by) => by != null && batchTurn == Turn && by == batchBy && batchLink == (resolving > 0 ? Resolving : null);

    public async Flow<bool> SpecialSummon(Card c, int player, bool defense = false, bool faceUp = true, SummonKind kind = SummonKind.Special, Card? by = null, bool ignore = false, CardData? asMonster = null, int summoner = -1, bool negated = false)
    {
        if (summoner < 0) summoner = player;
        if (!CanSpecialSummon(c, player, kind, by, ignore, summoner: summoner)) return false;
        if (!ignore && ReviveTributes(c, summoner) is { } dues)
        {
            if (await PickOne(summoner, dues.ToList(), $"Tribute for {c.Name} (0/1)", c) is not { } due) return false;
            flipping++;   // nobody responds between the Tribute and the Summon
            try { await Tribute(due); } finally { flipping--; }
            if (due.Loc == Loc.Monster || c.Loc != Loc.Grave || !CanSpecialSummon(c, player, kind, by, ignore: true, summoner: summoner)) return false;
        }
        if (!ignore && (S(c) is { } sc && (sc.MustFusion || sc.SummonOk != null) || NeedsProper(c.Data) && (c.Loc is not (Loc.Grave or Loc.Banished) || kind == SummonKind.Ritual))) Flags[$"proper{c.Uid}"] = 1;
        if (!BatchGoesOn(by)) { SummonBatch++; batchTurn = Turn; batchBy = by; batchLink = resolving > 0 ? Resolving : null; }
        TurnFlags.Add($"ss{summoner}");   // "you cannot Special Summon during the turn you activate this"
        var from = c.Loc;
        if (from is Loc.Monster or Loc.Spell) c.ResetFieldState();
        if (!faceUp && !MaySet(summoner)) (faceUp, defense) = (true, false);   // Searchlightman (Cyber Jar ruling): face-up Attack Position instead
        if (!Place(c, player, Loc.Monster)) return false;
        c.FaceUp = faceUp;
        c.Defense = defense || !faceUp;
        c.Summoned = kind;
        c.SummonTurn = Turn;
        c.SetTurn = faceUp ? -1 : Turn;
        c.Vars["from"] = (int)from; c.Vars["batch"] = SummonBatch;
        if (asMonster != null) c.AsMonster = asMonster;   // a Trap Monster
        c.SummonedBy = by?.Name ?? "";
        if (negated) Flags[c.NegKey] = 1;   // "its effects are negated" (Darius): also those it has when Summoned
        var late = proc == c ? held : null;
        if (late != null) { held = null; proc = null; }
        await Raise(new Ev { Kind = faceUp ? EvKind.Summoned : EvKind.Set, Card = c, Arg = (int)kind, Player = player, From = from, Other = by, Summoner = summoner, Own = paying > 0 && resolving == 0, ByLink = resolving > 0 && by != null && by == Resolving?.Card });
        if (late != null) foreach (var e in late) await RaiseCore(e, replay: true);
        return true;
    }

    /// Official token cards (YGOPRODeck passcodes). A token's picture is cards/hd/-<passcode>.jpg: its Idx is the negative
    /// passcode, clear of every real card's. Several pictures: each new token of that name takes the next (Scapegoat's
    /// 4 sheep, Ojama Trio). Tokens with no official card (Dark Creator, Doppelganger, Homunculus) show Doomsday Token.
    static readonly Dictionary<string, int[]> TokenArt = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Army Ant Token"] = new[] { 22493812 },
        ["Block Token"] = new[] { 48115278 },
        ["Clone Token"] = new[] { 86871615 },
        ["Cloudian Token"] = new[] { 56597273 },
        ["Doomsday Token"] = new[] { 46173680, 46173681 },
        ["Double Dude Token"] = new[] { 28355719 },
        ["Evil Token"] = new[] { 75524093 },
        ["Fluff Token"] = new[] { 15341822, 15341823 },
        ["Grinder Token"] = new[] { 75732623 },
        ["Insect Monster Token"] = new[] { 91512836 },
        ["Kuriboh Token"] = new[] { 40703223 },
        ["Lamb Token"] = new[] { 60764582, 60764583 },
        ["Lekunga Token"] = new[] { 62543394 },
        ["Metabo Token"] = new[] { 49808197 },
        ["Metal Fiend Token"] = new[] { 24874631 },
        ["Mirage Token"] = new[] { 63442605 },
        ["Moon Token"] = new[] { 97452818 },
        ["Ojama Token"] = new[] { 14470846, 14470847, 29843092, 29843093, 29843094 },
        ["Option Token"] = new[] { 93130022 },
        ["Phantasm Token"] = new[] { 69890968 },
        ["Phantasmal Martyr Token"] = new[] { 93224849 },
        ["Poisonous Snake Token"] = new[] { 86801872 },
        ["Regenerating Rose Token"] = new[] { 31986289 },
        ["Sheep Token"] = new[] { 73915052, 73915053, 73915054, 73915055 },
        ["Sinister Seed Token"] = new[] { 60406592 },
        ["Skyblaster Token"] = new[] { 12958920 },
        ["Slime Token"] = new[] { 21770261 },
        ["Synthetic Seraphim Token"] = new[] { 16946850 },
        ["Thunder Option Token"] = new[] { 14089429 },
        ["Tricky Token"] = new[] { 75622825 },
        ["Wicked Plant Token"] = new[] { 12965762 },
        ["Wicked Token"] = new[] { 65810490 },
        ["Wild Fire Token"] = new[] { 68815402 },
    };

    public Card MakeToken(string name, int player, int atk, int def, string attr = "EARTH", string race = "Beast", int level = 1)
    {
        var arts = TokenArt.TryGetValue(name, out var a) ? a : TokenArt["Doomsday Token"];
        int k = cards.Count(c => c.IsToken && c.Data.Name == name) % arts.Length;
        // The 4 tokens in the PoC database (Insect Monster, Kuriboh, Sheep, Slime) keep their entry for the first picture.
        var db = Db.ByName.TryGetValue(name, out var l) ? l[0] : null;
        var d = db != null && k == 0 ? db : new CardData { Name = name, Kind = Kind.Monster, Frame = "Normal", Atk = atk, Def = def, Attribute = attr, Race = race, Level = level, Desc = db?.Desc ?? "", TcgDesc = db?.TcgDesc, Idx = -arts[k] };
        var c = NewCard(d, player);
        c.IsToken = true;
        return c;
    }

    /// `rule`: the player changes it (not a card effect).
    public async Flow ChangePosition(Card c, bool defense, bool? faceUp = null, bool flipEffect = true, Card? by = null, bool rule = false)
    {
        if (c.Loc != Loc.Monster || Shrugs(c, by) || !rule && defense && StaysInAttack(c)) return;
        if (c.Defense == defense && (faceUp ?? c.FaceUp) == c.FaceUp) return;   // already so: nothing changes, nothing to tell (2026-12-31: Final Attack Orders turned monsters twice)
        bool wasDown = !c.FaceUp, wasAttack = c.FaceUp && !c.Defense;
        c.Defense = defense;
        if (faceUp.HasValue) c.FaceUp = faceUp.Value;
        if (wasDown && c.FaceUp) c.Vars["turnedup"] = 1;
        await Raise(new Ev { Kind = EvKind.PositionChanged, Card = c, Player = c.Controller, Arg = defense && wasAttack ? 1 : wasDown && c.FaceUp && !flipEffect ? 2 : 0 });   // 1: from Attack to Defense Position, 2: turned face-up without a Flipped event
        if (wasDown && c.FaceUp && flipEffect) await Flipped(c);
    }

    /// Turn a face-down monster face-up (by attack or effect). Triggers its flip effect.
    public async Flow Flip(Card c, bool triggerFlip = true)
    {
        if (c.Loc != Loc.Monster || c.FaceUp) return;
        c.FaceUp = true;
        c.Vars["turnedup"] = 1;
        if (triggerFlip) await Flipped(c);
        else await Raise(new Ev { Kind = EvKind.PositionChanged, Card = c, Player = c.Controller, Arg = 2 });
    }

    /// `stale`: it left the field since it was turned face-up (destroyed in that battle, maybe back already): its Flip effect
    /// still resolves, but the card there now is a new one that was never flipped (Ev.Arg 1).
    internal async Flow Flipped(Card c, bool stale = false)
    {
        if (!stale) c.Vars["flipped"] = c.Vars["turnedup"] = 1;
        await Raise(new Ev { Kind = EvKind.Flipped, Card = c, Player = c.Controller, Arg = stale ? 1 : 0 });
    }

    /// Searchlightman: "your opponent cannot Set (or flip face-down) any cards". Asked by every effect that Sets.
    public bool MaySet(int player) => !TurnFlags.Contains($"noset{player}");

    /// What a monster loses when it is turned face-down: its Gemini Summon, the changes its own effect made to it, the effects of "if Summoned this way".
    static readonly string[] WhileFaceUp = { "gb", "gemini", "raptinus", "valk", "yolk", "yolkdue", "flame", "knospe", "exa", "graywing", "alttribute", "freesummon", "tributes", "dezard", "inv_s", "inv_t", "o7", "Green Gadget", "Red Gadget", "Yellow Gadget",
        // every ATK / DEF / Level change made to it (2026-12-22)
        "modatk", "moddef", "modlevel", "baseatkturn", "basedefturn", "setatkturn", "swapturn", "swapped", "hunt", "homattr", "disk", "steps", "rose",
        "halved", "maju", "megarock", "copyatk", "disc", "karate", "satatk", "exc", "lordbuff", "behemoth", "cuatk",
        // a borrowed effect (2026-12-31); the borrowed name goes in TurnDown
        "copyidx", "copyturn" };

    /// "It cannot be changed to Defense Position by a card effect" (Raging Cloudian).
    static bool StaysInAttack(Card c) => c.Var("stayattack") == 1 && c.FaceUp && !c.Defense;
    /// A card turned face-down loses its counters.
    static void DropCounters(Card c) { foreach (var k in c.Vars.Keys.Where(k => k.StartsWith("ctr:")).ToList()) c.Vars.Remove(k); }

    public void TurnDown(Card c) { DropCounters(c); c.FaceUp = false; c.Defense = true; c.TempName = null; foreach (var k in WhileFaceUp) c.Vars.Remove(k); foreach (var k in c.Vars.Keys.Where(k => k.StartsWith("undrained")).ToList()) c.Vars.Remove(k); c.TempAtk = c.TempDef = 0; c.Vars["wasdown"] = 1; c.Inc("downs"); }

    /// Turned face-down on the field: the Equip Cards on it go to the GY (2026-12-22: they stayed on).
    internal async Flow Down(Card c)
    {
        TurnDown(c);
        foreach (var e in EquipsOf(c).ToList()) await MoveTo(e, Loc.Grave);
    }

    public async Flow SetFaceDown(Card c, Card by)
    {
        if (!MaySet(by.Controller) || Shrugs(c, by) || c.Loc == Loc.Monster && StaysInAttack(c)) return;
        if (c.Loc == Loc.Monster) await Down(c);
        else if (c.OnField) { DropCounters(c); c.FaceUp = false; }
        await Raise(new Ev { Kind = EvKind.PositionChanged, Card = c, Player = c.Controller });
    }

    /// Control goes back, or is exchanged one for one: Spatial Collapse's limit doesn't hold it.
    public bool Returning;
    public Card? AsIfGone;   // asked as if this Tribute were gone already: your own Amazoness Tiger, Tributed to take theirs (X.TributesToTake)
    public bool MayChangeControl(Card c, bool back = false) { Returning = back; try { return !Forbidden(Q.ChangeControl, c); } finally { Returning = false; } }

    public async Flow<bool> TakeControl(Card c, int player, bool back = false)
    {
        if (c.Loc != Loc.Monster || c.Controller == player || !MayChangeControl(c, back)) return false;
        if (FreeMonsterZones(player) == 0) return false;
        var old = c.Controller;
        var zone = Array.IndexOf(P(player).Monsters, null);
        P(old).Monsters[c.Zone] = null;
        P(player).Monsters[zone] = c;
        c.Zone = zone;
        c.Controller = player;
        await Raise(new Ev { Kind = EvKind.ControlChanged, Card = c, Player = player, Arg = old });
        return true;
    }

    int borrows;   // order of the temporary takes in force (the latest one wins)

    /// Take control of `c` for as long as `src`'s effect lasts; end it with GiveBack(c, src). Each take in force is kept
    /// on the monster ("ctl:<src uid>" = order*2 + taker; "ctlbase" = controller+1 before the first one) and goes with
    /// it when it leaves the field (ResetFieldState clears Vars).
    public async Flow<bool> Borrow(Card c, int taker, Card src)
    {
        int from = c.Controller;
        if (Shrugs(c, src)) return false;
        if (!await TakeControl(c, taker)) return false;
        if (!c.Vars.Keys.Any(k => k.StartsWith("ctl:"))) c.Vars["ctlbase"] = from + 1;
        c.Vars[$"ctl:{src.Uid}"] = ++borrows * 2 + taker;
        return true;
    }

    /// End `src`'s take on `c`: control goes to the latest other take still in force, else to whoever controlled it
    /// before the first take, not to its owner (2026-12-17 player report: you revive their monster, they Change of Heart
    /// it, it must come back to you; review: Snatch Steal + Change of Heart overlapping, Enemy Controller taking it back).
    /// Nothing if that take is gone (the monster left the field in between: a new card, Monster Reborn's control stays).
    public async Flow GiveBack(Card c, Card src)
    {
        if (c.Loc != Loc.Monster || !c.Vars.Remove($"ctl:{src.Uid}")) return;
        var rest = c.Vars.Where(k => k.Key.StartsWith("ctl:")).ToList();
        int to = rest.Count > 0 ? rest.MaxBy(k => k.Value).Value & 1 : c.Var("ctlbase") - 1;
        if (rest.Count == 0) c.Vars.Remove("ctlbase");
        // no free zone to go back to: it is sent to the GY (2026-12-22: it stayed with the taker for good)
        if (to is 0 or 1 && c.Controller != to && !await TakeControl(c, to, back: true) && FreeMonsterZones(to) == 0) await ToGrave(c);
    }

    public async Flow Equip(Card equip, Card target)
    {
        if (target.Loc != Loc.Monster || !target.FaceUp) { await MoveTo(equip, Loc.Grave); return; }
        if (!equip.OnField)
        {
            if (Resolving is { IsCardActivation: true } r && r.Card == equip) { equip.Vars.Remove("stay"); return; }   // destroyed in the chain (Kunai with Chain, Metalmorph): it does not come back to equip
            if (!Place(equip, equip.Controller, Loc.Spell)) { await MoveTo(equip, Loc.Grave); return; }
        }
        foreach (var e in EquipsOf(equip).ToList()) await MoveTo(e, Loc.Grave);   // a monster that becomes an Equip loses its own
        equip.FaceUp = true;
        equip.EquippedTo = target;
        await Raise(new Ev { Kind = EvKind.Equipped, Card = equip, Other = target, Player = equip.Controller });
    }

    public void UntilEndOfTurn(Action undo) => endOfTurn.Add(undo);
    public void Boost(Card c, int atk, int def = 0) { c.TempAtk += atk; c.TempDef += def; Seq++; }

    /// Show cards to a player (presentation only; the engine already knows everything).
    public void Reveal(int player, params Card[] cs) => Reveal(player, (IEnumerable<Card>)cs);
    public void Reveal(int player, IEnumerable<Card> cs) => OnEvent?.Invoke(new Ev { Kind = EvKind.Revealed, Player = player, Cards = cs.ToList() });

    public bool Coin() => Rng.Coin();

    /// Toss n coins for an effect (no call); returns the number of heads. Raises a Coin event for the field.
    public async Flow<int> TossCoins(int player, int n, Card? src) => System.Numerics.BitOperations.PopCount((uint)await Toss(player, n, src));

    /// The coins (bit i: coin i is Heads) as they stay, after a Second Coin Toss. `call`: 1 Heads, 0 Tails, -1 not called.
    async Flow<int> Toss(int player, int n, Card? src, int call = -1)
    {
        while (true)
        {
            int mask = 0;
            for (int i = 0; i < n; i++) if (Coin()) mask |= 1 << i;
            for (int i = 0; i < n; i++) CoinLog.Add((src, (mask & (1 << i)) != 0));
            Seq++;
            OnEvent?.Invoke(new Ev { Kind = EvKind.Coin, Player = player, Other = src, Amount = n, Arg = mask, Call = call });
            if (!await TossAgain(player, n, mask)) return mask;
        }
    }

    /// Second Coin Toss: "When a coin toss is performed, you can choose to redo the coin toss", all its coins, once per turn. Rulings: no
    /// Chain Link, asked before the effect goes on with the result, only for the player who tossed, and two copies are still once.
    /// Keeping comes first, so the rule brains never throw a good toss away; the look-ahead weighs both.
    async Flow<bool> TossAgain(int player, int n, int mask)
    {
        if (TurnFlags.Contains($"secondcoin{player}") || P(player).SpellsOnField.FirstOrDefault(c => c.FaceUp && c.Name == "Second Coin Toss" && !Negated(c)) is not { } again) return false;
        string text = n > 1 ? $"{again.Name}: {System.Numerics.BitOperations.PopCount((uint)mask)} of {n} coins are Heads. Toss them all again?"
            : mask == 1 ? $"{again.Name}: the coin is Heads. Toss it again?" : $"{again.Name}: the coin is Tails. Toss it again?";
        if (await ChooseText(player, text, new[] { "Keep the result", "Toss again" }, again) != 1) return false;
        TurnFlags.Add($"secondcoin{player}");
        return true;
    }

    /// "Toss a coin and call it": the player calls Heads or Tails, then the coin is tossed. True = called right.
    public async Flow<bool> CallCoin(int player, Card? src)
    {
        var lucky = await LuckyCall(src);
        int call = await ChooseText(player, $"{src?.Name ?? "Coin toss"}: call it", new[] { "Heads", "Tails" }, src);
        bool heads = await Toss(player, 1, src, call == 0 ? 1 : 0) == 1;
        LuckyHit(lucky, heads);
        return heads == (call == 0);
    }

    /// One coin tossed by a monster's effect, no call: true = Heads.
    public async Flow<bool> TossCoin(int player, Card? src)
    {
        var lucky = await LuckyCall(src);
        bool heads = await TossCoins(player, 1, src) == 1;
        LuckyHit(lucky, heads);
        return heads;
    }

    // Lucky Chance: "Once per Chain, if a monster effect is activated that tosses a coin once: call it. If your call matches,
    // draw 1 card immediately after that effect resolves." Asked here, at the toss, so it covers chain links, Summon triggers
    // (Arcana Force) and battle triggers (Kryuel) alike. Two copies on one side: only one applies;
    // one on each side: each player calls for their own.
    internal readonly bool[] LuckyUsed = new bool[2];
    readonly bool[] luckyWon = new bool[2];
    int luckyDepth = -1;   // depth: the raiseDepth of the effect that tossed; it has resolved when that depth is reached again

    /// Each player's call (0 Heads, 1 Tails), or -1 without a Lucky Chance.
    async Flow<int[]> LuckyCall(Card? src)
    {
        var calls = new[] { -1, -1 };
        if (src?.Data.IsMonster != true) return calls;
        foreach (var p in new[] { TurnPlayer, 1 - TurnPlayer })
        {
            if (LuckyUsed[p] || P(p).SpellsOnField.FirstOrDefault(c => c.FaceUp && c.Name == "Lucky Chance" && !Negated(c)) is not { } lc) continue;
            LuckyUsed[p] = resolving > 0;
            calls[p] = await ChooseText(p, "Lucky Chance: call it", new[] { "Heads", "Tails" }, lc);
        }
        return calls;
    }

    void LuckyHit(int[] calls, bool heads)
    {
        for (int p = 0; p < 2; p++) if (calls[p] == (heads ? 0 : 1)) { luckyWon[p] = true; luckyDepth = raiseDepth; }
    }

    async Flow LuckyDraw()
    {
        if (luckyDepth != raiseDepth) return;
        luckyDepth = -1;
        foreach (var p in new[] { TurnPlayer, 1 - TurnPlayer }) if (luckyWon[p]) { luckyWon[p] = false; await Draw(p, 1); }
    }

    /// Every coin tossed this duel, in order.
    public readonly List<(Card? src, bool heads)> CoinLog = new();

    Card? rerollSrc; int rerollSeq = -1;   // Dice Re-Roll: the effect whose dice are being rolled again

    /// Roll a six-sided die for an effect; returns 1-6. Raises a Die event for the field.
    public int Die(int player, Card? src)
    {
        int r = Rng.Die(), again = 0;
        // Dice Re-Roll: the next effect that rolls this turn rolls again, once: all its dice (ruling: Roulette Barrel rolls
        // both again). Dice of one effect follow each other with nothing in between, so Seq hasn't moved.
        bool re = rerollSeq == Seq && rerollSrc == src;
        foreach (var p in new[] { 0, 1 })
            if (!re && Flags.GetValueOrDefault($"reroll{p}") == Turn) { Flags.Remove($"reroll{p}"); re = true; }
        if (re) { OnEvent?.Invoke(new Ev { Kind = EvKind.Die, Player = player, Other = src, Amount = r }); r = Rng.Die(); again = 1; }
        Seq++;
        if (re) (rerollSrc, rerollSeq) = (src, Seq);
        OnEvent?.Invoke(new Ev { Kind = EvKind.Die, Player = player, Other = src, Amount = r, Arg = again });
        return r;
    }
}
