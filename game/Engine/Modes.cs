namespace PoC.Engine;

/// The duel modes of the DUEL tab (2026-11-08). Regular = rival + single duel or match (the original game).
public enum GameMode { Regular, Gauntlet, Chaos, Challenges, Pack, Limited, Legend, RivalDecks }

public static class Modes
{
    public sealed record Info(GameMode Mode, string Name, string Line, string Reward, bool Ready);

    public static readonly Info[] All =
    {
        new(GameMode.Regular, "REGULAR", "Choose a rival. A single duel or a best-of-three match.", "Cards and DP by the rival's level", true),
        new(GameMode.RivalDecks, "RIVAL DECKS", "Play with a rival's own deck. You don't need to own its cards.", "Cards and DP by the rival's level", true),
        new(GameMode.Gauntlet, "GAUNTLET", "Sixteen rivals in a row, easiest first. Your LP carries over.", "Up to 6,000 DP + 12 cards", true),
        new(GameMode.Pack, "PACK DUEL", "Open packs from two rival decks and draft your own.", "Keep 1 of 3 cards from your deck (2 of 6 for a match)", true),
        new(GameMode.Limited, "LIMITED DUEL", "Today's rule decides what your deck may hold.", "Normal rewards + 150 DP", true),
        new(GameMode.Legend, "LEGEND", "A rival at full strength with their strongest deck.", "600 DP + 3 cards (2 new)", true),
        new(GameMode.Chaos, "CHAOS DUEL", "Every third turn the rift sets a new rule for both players.", "Normal rewards + 200 DP", true),
        new(GameMode.Challenges, "CHALLENGES", "A set board: solve it in 1 to 3 turns with the cards you are given.", "150 to 500 DP for each one solved", true),
    };

    public static Info Of(GameMode m) => All.First(i => i.Mode == m);

    // ---------------------------------------------------------------- Legend

    /// The rival at the top level with their strongest remake deck; on a rare day (1 in 12, per rival, the same all
    /// day so every screen agrees) an Egyptian God deck instead.
    public static OpponentPick Legend(string rival, DateTime? day = null)
    {
        var d = day ?? DateTime.Today;
        int roll = d.Year * 400 + d.DayOfYear + rival.Sum(ch => ch) * 7;
        return new(rival, roll % 12 == 0 ? Progression.OwnGod(rival) ?? Progression.GodDecks[roll / 12 % Progression.GodDecks.Length] : Progression.LadderDecks(rival, 7) is var top && top.Count > 0 ? top[roll % top.Count] : $"{rival}/x_lv7", 7);
    }
    /// Who can be faced in Legend: rivals with a level-7 deck (2026-11-16: all 21 duelists).
    public static bool HasLegend(string rival) => Progression.HasLadder(rival) && Progression.LadderLevel(rival, 7) == 7;
    public static readonly (int Dp, int Cards, int New) LegendPrize = (600, 3, 2);

    // ---------------------------------------------------------------- Limited Duel

    public sealed record Rule(string Name, string Text, Func<CardData, bool> Allowed, int Lp);

    public static readonly Rule[] LimitedRules =
    {
        new("NORMAL MONSTERS ONLY", "Your monsters must be Normal monsters. Spells and traps are free.", c => !c.IsMonster || c.IsNormalMonster || c.IsFusion, 8000),
        new("NO TRAPS", "Monsters and spells only. Both players start at 6000 LP.", c => !c.IsTrap, 6000),
        new("LEVEL 4 AND BELOW", "No monster above level 4. No tributes, no fusions.", c => !c.IsMonster || (c.Level <= 4 && !c.IsFusion), 8000),
        new("SPEED DUEL", "Both players start at 4000 LP. Anything goes.", _ => true, 4000),
        new("ONE OF EACH", "Every card at most once. Both players start at 8000 LP.", _ => true, 8000),
    };

    /// The rule of the day (same for everyone on a given date).
    public static Rule Today(DateTime day) => LimitedRules[day.DayOfYear % LimitedRules.Length];
    /// Copies a Limited deck may hold of a card under `rule`.
    public static int MaxCopies(Rule rule) => rule.Name == "ONE OF EACH" ? 1 : DeckRules.MaxCopies;
    /// Whether these cards (a Main and Fusion Deck) keep to `rule`.
    public static bool Fits(Rule rule, IEnumerable<int> deck)
    {
        var cards = deck.Select(CardDb.Shared.Get).ToList();
        return cards.All(rule.Allowed) && cards.GroupBy(c => c.Name).All(g => g.Count() <= MaxCopies(rule));
    }
}

/// A Gauntlet run: rivals in a row (easiest first), one deck, your LP carries from duel to duel. Since 2026-11-16 it
/// is floors drawn from the tournament roster (3.0: sixteen, a tower; eight before): the run pays once, when it ends, the prize of the
/// highest floor you beat (Pays; not added up). A run saved with eight floors finishes with the prizes it started with.
public sealed class Gauntlet
{
    public readonly OpponentPick[] Order;
    public int Index, Lp = 8000;
    public bool Lost;
    /// A duel is under way: still set when the run is opened again = the game was closed in the middle of it, which loses
    /// it, or closing the game would undo every bad duel (user 2026-12-27). Between duels is fine. The tournament has it too.
    public bool Open;
    /// Rock-paper-scissors for the next duel, kept so that closing the game can't replay it: 0 = not played, 1 = you won and
    /// may choose, 2 = you go first, 3 = the rival does. Gone once the duel begins.
    public int Call;
    /// The same rivals again: a run given up on its first floor (else giving up would draw a better line-up).
    public Gauntlet Same() => new(Order);
    public readonly List<int> Left = new();   // your LP after each floor beaten; shorter than Index in a run saved before 3.0
    public Gauntlet(IEnumerable<OpponentPick> picks) => Order = picks.OrderBy(p => p.Level).ToArray();
    public OpponentPick? Current => Lost || Index >= Order.Length ? null : Order[Index];
    public bool Cleared => !Lost && Index >= Order.Length;
    public bool Over => Lost || Cleared;

    /// Your duel ended with `lpLeft` (when you won).
    public void Record(bool won, int lpLeft)
    {
        if (!won) { Lost = true; return; }
        Index++;
        Lp = Math.Max(1, lpLeft);
        Left.Add(Lp);
    }

    /// The prize for beating floor i+1 (the whole prize, not added to the floors below).
    public static readonly (int Dp, int Cards)[] Floors = { (100, 0), (150, 1), (200, 1), (300, 1), (400, 2), (550, 2), (700, 2), (900, 3),
        (1150, 3), (1450, 4), (1800, 5), (2250, 6), (2800, 7), (3500, 8), (4500, 10), (6000, 12) };   // 3.0: per duel a clear pays what the eight floors did
    static readonly (int Dp, int Cards)[] Eight = { (150, 0), (250, 1), (400, 1), (600, 2), (900, 2), (1300, 3), (2000, 4), (3000, 6) };   // up to 2.8, for runs saved then
    /// What each floor of this run pays.
    public (int Dp, int Cards)[] Pays => Order.Length <= Eight.Length ? Eight : Floors;
    /// Profile.Stats: the most floors you ever beat in a run.
    public const string Best = "gauntlet_best";
    /// What the run pays if it ends now: the prize of the highest floor beaten.
    public (int Dp, int Cards) Prize => Index == 0 ? (0, 0) : Pays[Math.Min(Index, Pays.Length) - 1];

    /// Sixteen duelists from `roster`, spread from the easiest to the hardest (ties shuffled by `rng`), each with their
    /// tournament deck.
    public static Gauntlet Climb(IEnumerable<Duelist> roster, Rng rng)
    {
        var all = roster.Select(d => (d, k: rng.Int(1000))).OrderBy(x => x.d.Level).ThenBy(x => x.k).Select(x => x.d).ToList();
        int n = Math.Min(Floors.Length, all.Count);
        var pick = Enumerable.Range(0, n).Select(i => all[n <= 1 ? 0 : (int)Math.Round(i * (all.Count - 1) / (double)(n - 1))]).Distinct().ToList();
        return new Gauntlet(pick.Select(d => new OpponentPick(d.Key, d.Deck, d.Level)));
    }
}
