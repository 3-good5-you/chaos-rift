using System.Text.RegularExpressions;

namespace PoC.Engine;

/// Multi-card plans the one-card rules miss (2026-11-16 card scan: Ojama Delta Hurricane!!, XYZ / VWXYZ, Harpie Lady
/// Phoenix Formation never or almost never played). Read from card text, so any deck with the pieces benefits.
public sealed partial class Ai
{
    /// The monster names a contact fusion ("You do not use Polymerization") is made of.
    static string[] ContactMaterials(Card f) =>
        f.Data.Desc.Contains("do not use \"Polymerization\"") ? Regex.Matches(f.Data.Desc.Split('\n')[0], "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray() : Array.Empty<string>();

    IEnumerable<string> FieldNames(Duel d) => Me(d).MonstersOnField.Where(m => m.FaceUp).Select(Scripts.NameOf);
    static string AsNamed(Card c) => Scripts.Get(c.Data) is { TreatedAs: { } a, TreatedAlways: true } ? a : c.Name;   // Cyber Harpie in hand is a Harpie Lady

    /// Contact fusions in our Extra Deck whose every material is on our field, in our hand, or is `extra`.
    IEnumerable<(Card fusion, string[] mats)> LiveContacts(Duel d, Card? extra = null)
    {
        var have = FieldNames(d).Concat(Me(d).Hand.Select(h => h.Name)).Append(extra?.Name ?? "").ToHashSet();
        foreach (var f in Me(d).Extra)
            if (ContactMaterials(f) is { Length: > 0 } mats && mats.All(have.Contains)) yield return (f, mats);
    }

    /// Summoning `c` brings a held plan one step closer: a contact fusion all of whose pieces we hold, Ojama Delta
    /// Hurricane!! with the three Ojamas at hand, Harpie Lady Phoenix Formation with three Harpies at hand.
    bool ComboPiece(Duel d, Card c)
    {
        var field = FieldNames(d).ToList();
        if (field.Contains(AsNamed(c))) return false;
        if (LiveContacts(d, c).Any(x => x.mats.Contains(c.Name))) return true;
        var hand = Me(d).Hand;
        var both = field.Concat(hand.Select(AsNamed)).ToList();
        if (hand.Any(h => h.Name == "Ojama Delta Hurricane!!") && c.Name is "Ojama Green" or "Ojama Yellow" or "Ojama Black"
            && new[] { "Ojama Green", "Ojama Yellow", "Ojama Black" }.All(both.Contains)) return true;
        if (hand.Any(h => h.Name == "Harpie Lady Phoenix Formation") && AsNamed(c) is "Harpie Lady" or "Harpie Lady Sisters"
            && both.Count(n => n is "Harpie Lady" or "Harpie Lady Sisters") >= 3) return true;
        return false;
    }

    bool HoldsDelta(Duel d) => Me(d).Hand.Any(h => h.Name == "Ojama Delta Hurricane!!")
        && new[] { "Ojama Green", "Ojama Yellow", "Ojama Black" }.All(n => FieldNames(d).Concat(Me(d).Hand.Select(h => h.Name)).Contains(n));

    /// A union monster (Y-Dragon Head) stays a monster while it is a piece of a contact fusion we can make.
    bool KeepForContact(Duel d, Card c) => LiveContacts(d).Any(x => x.mats.Contains(c.Name));

    /// Making contact fusion `f` would eat the pieces of a bigger one we can make instead (XY-Dragon Cannon when Z-Metal
    /// Tank is at hand for XYZ-Dragon Cannon).
    bool Spoils(Duel d, Card f)
    {
        var mats = ContactMaterials(f);
        return mats.Length > 0 && LiveContacts(d).Any(x => x.fusion.Name != f.Name && x.mats.Length > mats.Length && mats.All(x.mats.Contains));
    }

    /// Spells of the rivals' decks the one-card rules had no idea of (user 2026-12-31; over 19,000 measured duels the CPU held them, could
    /// play them and never did). Read from the text, so any card worded alike is played alike. Null = nothing known about this one.
    bool? PlanOk(Duel d, Card c, string t)
    {
        Player mine = Me(d), opp = Opp(d);
        var others = mine.Hand.Where(h => h != c).ToList();
        int Worth(Card m) => m.FaceUp ? Math.Max(d.Atk(m), d.Def(m)) : m.Controller == me ? Math.Max(m.Data.Atk, m.Data.Def) : SetGuess;
        // A weapon a Guardian in hand waits for: on any of our face-up monsters, with the Guardian's Tributes there beside the one that holds it
        if (c.Data.Is("Equip") && others.Where(h => h.Data.IsMonster && h.Data.Desc.Contains($"unless you control a face-up \"{c.Name}\"")).MaxBy(h => h.Data.Atk) is { } guard)
        {
            // ...and only if it is the one we would Summon, and the monster holding the weapon (our best face-up one) isn't the Tribute
            int need = d.TributesFor(guard), have = mine.MonstersOnField.Count();
            var holder = mine.MonstersOnField.Where(m => m.FaceUp).MaxBy(Worth);
            bool other = others.Any(h => h != guard && h.Data.IsMonster && h.Data.Atk > guard.Data.Atk && !h.Data.IsRitual && !h.Data.IsFusion && d.S(h) is not { NoNormalSummon: true } && d.TributesFor(h) <= have);
            return !Done("s") && holder != null && have > need && !other && !mine.MonstersOnField.OrderBy(TributeValue(d)).Take(need).Contains(holder);
        }
        // Creature Swap: each side gives a monster up, and theirs gives its weakest: ours has to be clearly worse
        if (t.Contains("switches control of those monsters"))
            return mine.MonstersOnField.Any() && opp.MonstersOnField.Any() && opp.MonstersOnField.Min(Worth) >= mine.MonstersOnField.Min(Worth) + 300;
        // A card out of their hand (The Forceful Sentry, Confiscation, Delinquent Duo): early, while there is a hand to take from
        // (its LP not when what they have on the field could take the rest)
        if (HandText(c))
            return opp.Hand.Count > 0 && (!t.Contains("pay ") || mine.Lp > 3000 && mine.Lp - 1000 > opp.MonstersOnField.Where(m => m.FaceUp).Sum(d.Atk));
        // Both draw and both discard (Dark World Dealings): with a card in hand that wants to be discarded
        if (t.Contains("each player") && t.Contains("discards") && t.Contains("draws")) return others.Any(WantsDiscard) || others.Count == 0;
        if (t.Contains("then discard 1 card") && t.Contains("set card on the field")) return opp.FieldCards.Any(f => !f.FaceUp) && others.Any(h => !IsExodia(h));   // Dark World Lightning
        // Their whole field turned face-down (Swords of Concealing Light): when it is stronger than ours
        if (t.Contains("change all monsters your opponent controls to face-down")) return OppBestAtk(d) >= MyBest(d) && OppBestAtk(d) > 0;
        // A small Pyro shot at one of theirs (the Blaze Accelerators): one we can't beat in battle; no attack that turn
        if (t.Contains("pyro") && t.Contains("from your hand") && t.Contains("destroy") && c.Data.Is("Continuous"))
            return others.Any(h => h.Data.IsMonster && h.Data.Race == "Pyro" && (h.Data.Atk <= 500 || t.Contains("500 damage"))) && opp.MonstersOnField.Any() && OppBestAtk(d) >= MyBest(d)
                && !(d.Phase == Phase.Main1 && d.Turn > 1 && mine.MonstersOnField.Any(m => m.FaceUp && !m.Defense && d.CanAttack(m) && opp.MonstersOnField.Any(f => Beats(d, d.Atk(m), f))));   // a fight to win first
        // Reptiles from the Deck to the GY (Snake Rain): for one that counts them
        if (t.Contains("reptile") && t.Contains("from your deck and send them to the graveyard"))
            return others.Count > 0 && mine.Hand.Concat(mine.MonstersOnField).Any(m => m.Data.IsMonster && m.Data.Desc.Contains("Reptile") && Has(m.Data.Desc.ToLowerInvariant(), "graveyard", "gy"));
        return null;
    }

    /// Not an Equip Card that does it when it is destroyed, nor one that needs a certain monster there (Fengsheng Mirror).
    static bool HandText(Card c) => c.Data.Is("Normal") && c.Data.IsSpell && c.Data.Desc.ToLowerInvariant() is var t && t.Contains("your opponent's hand") && Has(t, "discard", "return it to") && !Has(t, "your hand to", " if ");
    /// ...the Judge doesn't veto it: what is gone from a hand it can't see is nothing on the board it scores.
    bool TakesFromHand(Duel d, Card c) => HandText(c) && PlanOk(d, c, c.Data.Desc.ToLowerInvariant()) == true;

    /// "If this card is discarded to the Graveyard by a card effect": better in the GY than in the hand (the Dark World).
    static bool WantsDiscard(Card c) => c.Data.IsMonster && c.Data.Desc.StartsWith("If this card is discarded", StringComparison.OrdinalIgnoreCase);

    /// Shield & Sword: every face-up monster's ATK and DEF swap for the turn. Worth it when one of ours then beats
    /// everything they have, and didn't before (or now by far more).
    bool SwapWins(Duel d)
    {
        if (d.Phase != Phase.Main1 || d.Turn <= 1) return false;
        var mine = Me(d).MonstersOnField.Where(m => m.FaceUp && !m.Defense && d.CanAttack(m)).ToList();
        if (mine.Count == 0) return false;
        var theirs = Opp(d).MonstersOnField.ToList();
        int GuardAfter(Card t) => !t.FaceUp ? Guard(d, t) : t.Defense ? d.Atk(t) : d.Def(t);
        int before = mine.Max(d.Atk) - theirs.Select(t => Guard(d, t)).DefaultIfEmpty(0).Max();
        int after = mine.Max(d.Def) - theirs.Select(GuardAfter).DefaultIfEmpty(0).Max();
        return after > 0 && (before <= 0 || after >= before + 500);
    }
}
