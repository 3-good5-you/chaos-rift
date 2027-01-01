namespace PoC.Engine;

/// Achievements (Menu Lab pick 2026-11-16): goals with progress; a finished one is claimed for DP and, for most, a
/// cosmetic from the shop list (card back, playmat, icon frame). Progress comes from Profile.Stats (counters the game
/// bumps when a duel ends) or from what the profile already holds (collection, decks, puzzles).
public static class Achievements
{
    public enum Prize { Dp, Back, Mat, Frame }

    public sealed record Def(string Id, string Group, string Name, string Desc, int Goal, int Dp, string Card, Prize Kind, string Key, Func<Profile, int, int> Have);

    public static readonly string[] Groups = { "DUELS", "RIVALS", "COLLECTION", "MODES", "CHALLENGES" };

    static int S(Profile p, string k) => p.Stats.GetValueOrDefault(k);
    static int Keys(Profile p, string prefix) => p.Stats.Keys.Count(k => k.StartsWith(prefix));
    static int Races(Profile p, string race) => p.Owned.Count(kv => kv.Value > 0 && CardDb.Shared.ByIdx.TryGetValue(kv.Key, out var c) && c.IsMonster && c.Race == race);
    static int Copies(Profile p, string name) => CardDb.Shared.ByName.TryGetValue(name, out var l) ? p.Count(CardDb.Shared.Canon(l[0].Idx)) : 0;

    static int Newcomers(Profile p) => Tournament.Everyone.Count(d => Tournament.Newcomer(d.Key) && S(p, "beat:" + d.Key) > 0);
    static int Experts(Profile p) => p.Rivals.Values.Count(r => r.Level >= 6);
    /// Different cards you own whose data passes `ok` (a card's other printings count once).
    static int Cards(Profile p, Func<CardData, bool> ok) => p.Owned.Where(kv => kv.Value > 0 && CardDb.Shared.ByIdx.TryGetValue(kv.Key, out var c) && ok(c)).Select(kv => CardDb.Shared.ByIdx[kv.Key].Name).Distinct().Count();
    /// Wins by something else than Life Points or Exodia (Duel.Win's reasons).
    public static bool AnotherWay(string reason) => reason is not ("LP reached 0" or "both players reached 0 LP" or "Exodia" or "Surrender" or "");

    /// `Have(profile, decks)`: decks = how many decks you have built.
    public static readonly Def[] All =
    {
        new("first_blood", "DUELS", "FIRST BLOOD", "Win your first duel", 1, 100, "Celtic Guardian", Prize.Dp, "", (p, _) => S(p, "wins")),
        new("duelist", "DUELS", "DUELIST", "Win 25 duels", 25, 200, "Dark Magician", Prize.Back, "ach_duelist", (p, _) => S(p, "wins")),
        new("veteran", "DUELS", "VETERAN", "Win 100 duels", 100, 500, "Buster Blader", Prize.Mat, "ach_veteran", (p, _) => S(p, "wins")),
        new("untouched", "DUELS", "UNTOUCHED", "Win a duel without losing any LP", 1, 300, "Mirror Force", Prize.Frame, "ach_untouched", (p, _) => S(p, "untouched")),
        new("comeback", "DUELS", "COMEBACK", "Win a duel with under 1,000 LP left", 1, 300, "Monster Reborn", Prize.Frame, "ach_comeback", (p, _) => S(p, "comeback")),
        new("forbidden", "DUELS", "FORBIDDEN ONE", "Win by gathering Exodia", 1, 500, "Exodia the Forbidden One", Prize.Back, "ach_forbidden", (p, _) => S(p, "exodia")),
        new("matches", "DUELS", "MATCH MAKER", "Win 10 matches", 10, 400, "Summoned Skull", Prize.Frame, "ach_matches", (p, _) => S(p, "matches")),
        // 3.0 (user 2026-12-31): goals for the new rivals, cards, modes and the challenge map
        new("streak", "DUELS", "ON FIRE", "Win 10 duels in a row", 10, 500, "Blazing Inpachi", Prize.Frame, "ach_streak", (p, _) => S(p, "best_run")),
        new("another_way", "DUELS", "ANOTHER WAY", "Win without Exodia and without taking all their LP", 1, 500, "Destiny Board", Prize.Dp, "", (p, _) => S(p, "another_way")),
        new("king", "RIVALS", "KING OF GAMES", "Beat Yugi at EXPERT", 1, 300, "Dark Magician Girl", Prize.Back, "ach_king", (p, _) => S(p, "expert:yugi")),
        new("all_comers", "RIVALS", "ALL COMERS", "Beat every rival once", Tournament.Roster.Length, 800, "Thousand-Eyes Restrict", Prize.Mat, "ach_all_comers", (p, _) => Keys(p, "beat:")),
        new("grudge", "RIVALS", "GRUDGE", "Beat Kaiba 7 times in a row", 7, 300, "Blue-Eyes White Dragon", Prize.Back, "ach_grudge", (p, _) => p.Rivals.TryGetValue("kaiba", out var r) && r.LastWon ? r.Streak : 0),
        new("new_faces", "RIVALS", "NEW FACES", "Beat the 12 rivals who joined in 3.0", 12, 800, "Rainbow Dragon", Prize.Back, "ach_new_faces", (p, _) => Newcomers(p)),
        new("experts", "RIVALS", "TOP OF THE CLASS", "Bring 10 rivals to EXPERT", 10, 1000, "Ancient Gear Golem", Prize.Frame, "ach_experts", (p, _) => Experts(p)),
        new("half_way", "COLLECTION", "HALF WAY", "Own half of all cards", 50, 500, "Pot of Greed", Prize.Mat, "ach_half_way", (p, _) => p.CollectionPercent),
        new("dragon_hoard", "COLLECTION", "DRAGON HOARD", "Own 30 different Dragons", 30, 300, "Red-Eyes B. Dragon", Prize.Back, "ach_dragon_hoard", (p, _) => Races(p, "Dragon")),
        new("triple_white", "COLLECTION", "TRIPLE WHITE", "Own 3 Blue-Eyes White Dragon", 3, 300, "Blue-Eyes White Dragon", Prize.Mat, "ach_triple_white", (p, _) => Copies(p, "Blue-Eyes White Dragon")),
        new("decksmith", "COLLECTION", "DECKSMITH", "Build 10 decks", 10, 200, "Card Destruction", Prize.Frame, "ach_decksmith", (_, d) => d),
        new("new_horizons", "COLLECTION", "NEW HORIZONS", "Own 200 of the cards new in 3.0", 200, 800, "Judgment Dragon", Prize.Frame, "ach_new_horizons", (p, _) => Cards(p, c => c.Idx is >= 6000)),
        new("hall_of_heroes", "COLLECTION", "HALL OF HEROES", "Own 20 different HERO monsters", 20, 400, "Elemental HERO Neos", Prize.Dp, "", (p, _) => Cards(p, c => c.IsMonster && c.Name.Contains("HERO"))),
        new("three_gods", "COLLECTION", "THREE GODS", "Own all three Egyptian Gods", 3, 1000, "The Winged Dragon of Ra", Prize.Dp, "", (p, _) => Cards(p, c => c.Name is "Obelisk the Tormentor" or "Slifer the Sky Dragon" or "The Winged Dragon of Ra")),
        new("champion", "MODES", "CHAMPION", "Win a tournament", 1, 1000, "Gate Guardian", Prize.Mat, "ach_champion", (p, _) => S(p, "champion")),
        // 2026-11-17: the 4 tournament playmats moved here from the champion's podium (a win no longer gives one)
        new("cups_3", "MODES", "CUP REGULAR", "Win 3 tournaments", 3, 600, "Gaia the Dragon Champion", Prize.Mat, "obsidian", (p, _) => S(p, "champion")),
        new("cups_5", "MODES", "CUP HUNTER", "Win 5 tournaments", 5, 800, "Red-Eyes Black Metal Dragon", Prize.Mat, "ivory", (p, _) => S(p, "champion")),
        new("cups_10", "MODES", "GRAND CHAMPION", "Win 10 tournaments", 10, 1200, "Dark Paladin", Prize.Mat, "eclipse", (p, _) => S(p, "champion")),
        new("cups_20", "MODES", "LEGEND OF THE CUP", "Win 20 tournaments", 20, 2000, "Blue-Eyes Ultimate Dragon", Prize.Mat, "crimson", (p, _) => S(p, "champion")),
        new("gauntlet", "MODES", "RUN THE GAUNTLET", "Clear a gauntlet", 1, 500, "Black Luster Soldier", Prize.Back, "ach_gauntlet", (p, _) => S(p, "gauntlet")),
        new("half_the_sky", "MODES", "HALF THE SKY", "Beat 8 floors in one gauntlet", 8, 400, "Airknight Parshath", Prize.Dp, "", (p, _) => S(p, Gauntlet.Best)),
        new("legend", "MODES", "LEGEND SLAYER", "Win LEGEND against 4 rivals", 4, 600, "Dark Magician", Prize.Frame, "ach_legend", (p, _) => Keys(p, "legend:")),
        new("legends", "MODES", "AMONG LEGENDS", "Win LEGEND against 12 rivals", 12, 1200, "Dark Magician of Chaos", Prize.Back, "ach_legends", (p, _) => Keys(p, "legend:")),
        new("sealed", "MODES", "SEALED", "Win a pack duel match", 1, 300, "Monster Reborn", Prize.Dp, "", (p, _) => S(p, "pack")),
        new("drafter", "MODES", "MASTER DRAFTER", "Win 5 pack duel matches", 5, 600, "Card of Sanctity", Prize.Frame, "ach_drafter", (p, _) => S(p, "pack")),
        new("top_marks", "MODES", "TOP MARKS", "Win 10 limited duels", 10, 500, "Graceful Charity", Prize.Dp, "", (p, _) => S(p, "limited")),
        new("borrowed", "MODES", "BORROWED POWER", "Win 10 duels in RIVAL DECKS", 10, 400, "Change of Heart", Prize.Back, "ach_borrowed", (p, _) => S(p, "borrowed")),
        new("many_hands", "MODES", "IN THEIR SHOES", "Win with the decks of 10 different duelists", 10, 800, "Elemental HERO Prisma", Prize.Dp, "", (p, _) => Keys(p, "deckof:")),
        new("chaos", "MODES", "CHAOS RIDER", "Win 5 chaos duels", 5, 300, "Chaos Emperor Dragon - Envoy of the End", Prize.Back, "ach_chaos", (p, _) => S(p, "chaos")),
        new("puzzler", "CHALLENGES", "PUZZLER", "Solve a challenge", 1, 200, "Swords of Revealing Light", Prize.Dp, "", (p, _) => p.Solved.Count),
        new("puzzle_master", "CHALLENGES", "PUZZLE MASTER", "Solve the first 11 challenges", Puzzles.FirstCount, 800, "Jinzo", Prize.Frame, "ach_puzzle_master", (p, _) => Puzzles.FirstSolved(p.Solved)),
        new("on_the_road", "CHALLENGES", "ON THE ROAD", "Solve 35 challenges", 35, 800, "Celtic Guardian", Prize.Dp, "", (p, _) => Solved(p)),
        new("whole_map", "CHALLENGES", "END OF THE ROAD", "Solve every challenge", Puzzles.All.Length, 2500, "Black Luster Soldier - Envoy of the Beginning", Prize.Back, "ach_whole_map", (p, _) => Solved(p)),
    };
    static int Solved(Profile p) => Puzzles.All.Count(z => p.Solved.Contains(z.Id));

    /// A won or lost duel moves the run of wins; the longest one is kept (challenges don't count).
    public static void Run(Profile p, bool won)
    {
        p.Stats["run"] = won ? S(p, "run") + 1 : 0;
        p.Stats["best_run"] = Math.Max(S(p, "best_run"), S(p, "run"));
    }

    public static int Progress(Def a, Profile p, int decks) => Math.Clamp(a.Have(p, decks), 0, a.Goal);
    public static bool Done(Def a, Profile p, int decks) => a.Have(p, decks) >= a.Goal;
    public static bool Claimed(Def a, Profile p) => p.Claimed.Contains(a.Id);
    public static bool Ready(Def a, Profile p, int decks) => Done(a, p, decks) && !Claimed(a, p);

    /// Pay a finished achievement: its DP and its cosmetic (kept as owned; already owned = DP only). False if not ready.
    public static bool Claim(Def a, Profile p, int decks)
    {
        if (!Ready(a, p, decks)) return false;
        p.Claimed.Add(a.Id);
        p.Dp += a.Dp;
        switch (a.Kind)
        {
            case Prize.Back: p.Backs.Add(a.Key); break;
            case Prize.Mat: p.Mats.Add(a.Key); break;
            case Prize.Frame: p.Frames.Add(a.Key); break;
        }
        return true;
    }

    /// Finished ones the player hasn't been told about yet (the unlock pop-up); marks them told.
    public static List<Def> TellNew(Profile p, int decks)
    {
        var fresh = All.Where(a => Done(a, p, decks) && !p.Told.Contains(a.Id)).ToList();
        foreach (var a in fresh) p.Told.Add(a.Id);
        return fresh;
    }

    /// A save from before achievements: what is already done is told quietly (still to claim), so the first launch
    /// doesn't fire a stack of pop-ups.
    public static void Quiet(Profile p, int decks) { foreach (var a in All) if (Done(a, p, decks)) p.Told.Add(a.Id); }

    public static void Bump(Profile p, string key, int by = 1) => p.Stats[key] = S(p, key) + by;
    public static void Mark(Profile p, string key) => p.Stats[key] = 1;
}
