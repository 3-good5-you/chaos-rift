namespace PoC.Engine;

/// Per-rival progress the original games kept (streak, Joey's level). Persisted by the game layer.
public sealed class RivalRecord
{
    public bool LastWon;        // last_result_kind == 1
    public int Streak;          // length of the current win/lose streak, in duels (achievements read it)
    public int Points;          // half-points toward the next level (0 up): wins add, losses take away (below 0 = a level down)
    public int Losses;          // results lost in a row: the 2nd costs double, the 3rd drops a level
    public int Level = 1;       // difficulty level (1..7): Progression.Progress moves it on winning / losing runs
    // The next duel's rolled deck + difficulty (2026-11-29): kept until you duel this rival, so the shown difficulty
    // doesn't change between screens or launches. Older saves: null (rolled on first look).
    public string? PickDeck;
    public int PickLevel;
    public string? LastDeck;    // the deck of the last duel: not the same one twice running (3.0). Not saved: a relaunch may repeat it
}

public sealed class Profile
{
    public int CollectionPercent;           // owned / obtainable * 100
    public bool CarriedOver;                // owns cards from an earlier game (Kaiba pool 1, Joey FUL decks)
    public readonly Dictionary<string, RivalRecord> Rivals = new();
    public readonly Dictionary<int, int> Owned = new();   // card idx -> copies owned (cap 255)
    public readonly HashSet<int> Fresh = new();           // NEW flag on rewarded cards
    public int JoeyGauge;                                  // Joey's bonus gauge, 0..19
    public bool JoeyBonus;                                 // set when the gauge overflowed on a draw with no new card
    public int DryRuns;                                    // rewards in a row with no new card (remake pity rule)
    public int Dp;                                         // Duelist Points (Shop.cs)
    public readonly HashSet<string> Starters = new();      // rivals whose starter deck you have (the one picked at the start)
    public readonly HashSet<string> Solved = new();        // Challenges solved (puzzle ids)
    public string LastChallenge = "";                      // the one played last: the map opens there
    public readonly Dictionary<string, int> Stats = new(); // achievement counters ("wins", "beat:kaiba", ...): Achievements.cs
    public readonly HashSet<string> Claimed = new();       // achievements paid out
    public readonly HashSet<string> Told = new();          // achievements whose unlock pop-up was shown
    public readonly HashSet<int> Seen = new();            // cards a rival revealed against you: the shop sells these
    public readonly HashSet<string> Mats = new(), Backs = new(), Frames = new();   // bought cosmetics (free ones not listed)
    public string Mat = Shop.DefaultMat, Back = Shop.DefaultBack, Frame = Shop.DefaultFrame;  // equipped
    public Gauntlet? Gauntlet;                             // the Gauntlet run you left unfinished: GAUNTLET carries on with it (2.6.5)
    public Draft? Draft;                                   // Pack Duel: your draft, until a duel (or match) with it is played to its end (3.0)
    public OpponentPick? Rolled;                           // RANDOM RIVAL: who was rolled, until you duel them (3.0)
    public Tournament? Tour;                               // the same for TOURNAMENT (3.0)
    Value? brain; public string BrainFrom = "";   // the CPU's board value as trained by your duels (Value.cs), and the shipped model it grew from
    /// Your copy of the CPU's board value. A new shipped model (retrained) replaces a copy grown from an older one.
    public Value Brain
    {
        get { if (brain == null || BrainFrom != Value.ShippedId) { brain = new Value(Value.Trained.W, Value.Trained.Uses); BrainFrom = Value.ShippedId; } return brain; }
        set => brain = value;
    }
    public int Count(int idx) => Owned.GetValueOrDefault(idx);
    public RivalRecord Of(string rival) => Rivals.TryGetValue(rival, out var r) ? r : Rivals[rival] = new RivalRecord();
}

/// The opponent deck a duel against a rival will use, and its difficulty on one 1..7 scale.
public sealed record OpponentPick(string Rival, string DeckKey, int Level)
{
    public string Tier => Level switch { <= 2 => "EASY", <= 4 => "NORMAL", 5 => "HARD", _ => "EXPERT" };
}

/// Automatic opponent choice. One rule for every rival (user 2026-12-04): winning means the rival is too easy, so it
/// climbs a level; losing brings it down. Nothing depends on your collection. Results count in half-points: a match
/// won 2-0 = 2, won 2-1 = 1, a single duel won = 1. Climbing gets harder as you go (user 2026-12-04), in perfect
/// matches per tier: EASY->NORMAL 6, NORMAL->HARD 7, HARD->EXPERT 8, EXPERT->level 7 9 (single duels: twice as many).
/// Losses: a loss takes its half-points away, the 2nd loss in a row takes double; going below 0 drops
/// a level, at that level's full bar minus the rest; the 3rd loss in a row drops one level and starts it at 0. The deck is the
/// rival's remake deck for that level (levels reflect card access and deck sophistication, the CPU brain is the same).
public static class Progression
{
    /// Half-points that move a rival up from each level (index = level): EASY and NORMAL span two levels, so
    /// their tier totals (12 / 14) are split over two steps.
    public static readonly int[] UpPoints = { 0, 6, 6, 7, 7, 16, 18 };
    /// Results lost in a row that move a rival down one level.
    public const int DropLosses = 3;
    /// Half-points of a result: a single duel 1, a match 2 when perfect (2-0 / 0-2), else 1.
    public static int Halves(bool match, bool perfect) => match && perfect ? 2 : 1;

    /// `level`: play at this level instead of the rival's own (RANDOM RIVAL).
    public static OpponentPick Pick(string rival, Profile p, Rng rng, int? level = null)
    {
        if (!HasLadder(rival)) throw new ArgumentException(rival);
        var pick = new OpponentPick(rival, "", Math.Clamp(level ?? p.Of(rival).Level, 1, 7));
        // Yugi's Exodia decks (v1.0), a third of the time at EASY (their measured strength vs the starter decks, 7-20%):
        // level 1 the Exodia Necross deck, level 2 the instant-win one.
        if (rival == "yugi" && pick.Level is 1 or 2 && rng.Int(3) == 0) return pick with { DeckKey = pick.Level == 1 ? "yugi/x_exodia_gy" : "yugi/x_exodia_insta" };
        // Rare God decks (2026-11-10): at HARD and EXPERT, 1 duel in 20 the rival brings an Egyptian God deck instead.
        if (pick.Level >= 5 && rng.Int(GodOdds) == 0) return pick with { DeckKey = GodDeck(rng, rival) };
        // The tier shown is the rival's own level; a missing deck level borrows the nearest deck (Mai, Alexis and
        // Odion have no level-5 deck: HARD plays their level-6 deck).
        var decks = LadderDecks(rival, LadderLevel(rival, pick.Level));
        if (decks.Count > 1 && p.Of(rival).LastDeck is { } last) decks.Remove(last);
        return pick with { DeckKey = decks[rng.Int(decks.Count)] };
    }

    /// RANDOM RIVAL (2.6): the level a random duel plays at = the average of your current level with every ladder rival
    /// in `rivals`, rounded up (user 2026-12-11: "the higher average"). Rivals never played count at level 1, except the
    /// 3.0 newcomers: they count once you dueled them (12 more at level 1 would pull an all-level-7 player down to 5).
    public static int RandomLevel(Profile p, IEnumerable<string> rivals)
    {
        bool Counts(string r) => !Tournament.Newcomer(r) || (p.Rivals.TryGetValue(r, out var rec) && rec.Streak > 0);
        var lv = rivals.Where(HasLadder).Where(Counts).Select(r => p.Rivals.TryGetValue(r, out var rec) ? Math.Clamp(rec.Level, 1, 7) : 1).ToList();
        return lv.Count == 0 ? 1 : (int)Math.Ceiling(lv.Average());
    }

    /// The rival's next opponent pick: the one rolled earlier (saved with the record) until a duel against them is
    /// recorded, then a new roll. Record clears it.
    public static OpponentPick Next(string rival, Profile p, Rng rng)
    {
        var r = p.Of(rival);
        if (r.PickDeck is { } k && (Decks.Contains(k) || CardDb.Shared.DeckNames().Contains(k)) && r.PickLevel is >= 1 and <= 7)
            return new OpponentPick(rival, k, r.PickLevel);
        var pick = Pick(rival, p, rng);
        (r.PickDeck, r.PickLevel) = (pick.DeckKey, pick.Level);
        return pick;
    }

    static HashSet<string>? decks;
    static HashSet<string> Decks => decks ??= CardDb.Shared.RemasteredDeckNames().ToHashSet();
    /// True when the rival has remake ladder decks (`rival/x_lvN`): the four rivals and the tournament duelists
    /// (every level; without the 3.0 cards Mai / Alexis / Odion have levels 2, 4, 6 and 7 only).
    public static bool HasLadder(string rival) => Enumerable.Range(1, 7).Any(l => Decks.Contains($"{rival}/x_lv{l}"));
    /// The rival's decks for exactly this level (3.0): `rival/x_lvN` and its alternates `rival/x_b_lvN`, `rival/x_c_lvN`.
    public static List<string> LadderDecks(string rival, int level) =>
        Decks.Where(k => k.StartsWith($"{rival}/x_") && k.EndsWith($"_lv{level}")).Order(StringComparer.Ordinal).ToList();
    /// The level of the rival's deck closest to `level` (a tie goes to the harder one).
    public static int LadderLevel(string rival, int level) =>
        Enumerable.Range(1, 7).Where(l => Decks.Contains($"{rival}/x_lv{l}")).OrderBy(l => Math.Abs(l - level)).ThenByDescending(l => l).First();

    /// The rare Egyptian God decks (remastered_decks.json god/x_*): one per God, and one with all three.
    public static readonly string[] GodDecks = { "god/x_obelisk", "god/x_slifer", "god/x_ra", "god/x_pantheon" };
    public const int GodOdds = 20;
    /// The rare God deck a rival brings: their own when they have one (Marik's Ra, Bakura's Slifer: rival/x_god), else
    /// one of the shared ones.
    public static string GodDeck(Rng rng, string rival = "") => OwnGod(rival) ?? GodDecks[rng.Int(GodDecks.Length)];
    public static string? OwnGod(string rival) => Decks.Contains($"{rival}/x_god") ? $"{rival}/x_god" : null;

    /// Record one duel against a rival (every duel, match rounds too): the duel streak, and a new pick next time.
    public static void Record(Profile p, string rival, bool won)
    {
        var r = p.Of(rival);
        if (r.LastWon == won && r.Streak > 0) r.Streak = Math.Min(255, r.Streak + 1); else r.Streak = 1;
        r.LastWon = won;
        r.LastDeck = r.PickDeck ?? r.LastDeck;   // a match's 2nd and 3rd duel: PickDeck is already cleared
        r.PickDeck = null;   // the next look at this rival rolls a new pick from the new level
    }

    /// Count a finished result (a single duel, or a whole match) toward the rival's level: `halves` from Halves.
    /// A win adds, a loss takes away (double on the 2nd loss in a row), the 3rd loss in a row drops a level.
    public static void Progress(Profile p, string rival, bool won, int halves)
    {
        var r = p.Of(rival);
        r.Level = Math.Clamp(r.Level, 1, 7);
        r.Points = Math.Max(0, r.Points);   // older saves can hold a negative run
        if (won) { r.Losses = 0; r.Points += halves; }
        else if (++r.Losses >= DropLosses) { r.Losses = 0; r.Points = 0; r.Level = Math.Max(1, r.Level - 1); }
        else
        {
            r.Points -= halves * r.Losses;   // 1st loss x1, 2nd in a row x2
            // Below 0: back a level, at that level's full bar minus what's left to take away.
            if (r.Points < 0) { if (r.Level > 1) { r.Level--; r.Points += UpPoints[r.Level]; } else r.Points = 0; }
        }
        // A spare half-point carries into the next level (a perfect match is 2: NORMAL's 7 per level would waste one).
        if (r.Level < 7 && r.Points >= UpPoints[r.Level]) { r.Points -= UpPoints[r.Level]; r.Level++; }
        r.Points = Math.Clamp(r.Points, 0, r.Level < 7 ? UpPoints[r.Level] : 0);
        r.Level = Math.Clamp(r.Level, 1, 7);
    }
}
