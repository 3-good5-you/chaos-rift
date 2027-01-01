using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// State shared between menu screens: the player profile and the opponent picks for this visit.
public static class Session
{
    public static Profile Profile = new();
    public static readonly Rng Rng = new((ulong)DateTime.Now.Ticks);

    public static OpponentPick[] Picks = Array.Empty<OpponentPick>();
    public static int Selected = -1;
    public static bool Match;            // false = single duel, true = match (best of 3)
    public static Tournament? Tour;      // a tournament in progress (Tournament screen); its duels use the current foe
    public static GameMode Mode;         // the DUEL tab's mode (Engine/Modes.cs)
    public static Gauntlet? Run;         // a Gauntlet in progress
    public static Modes.Rule? Rule;      // a Limited Duel's rule
    public static Deck? ModeDeck;        // a deck built for this mode only (Pack / Limited): never saved, never exported
    public static Puzzles.Puzzle? Puzzle;   // a Challenge being played
    public static int LastLp;            // your LP when the last duel ended (a Gauntlet carries it on)

    /// Back to a plain duel: no mode state left over.
    public static Draft? Draft;          // Pack Duel: the finished draft, kept for a rematch
    public static void ClearMode() { Mode = GameMode.Regular; Run = null; Rule = null; ModeDeck = null; Puzzle = null; Draft = null; }

    /// Everyone you can pick for a regular duel (Menu Lab pick 2026-11-16: all 21 tournament duelists). The four
    /// original rivals come first, so their indexes match RivalPanels.All; the rest follow in roster order. Everyone
    /// with ladder decks (rival/x_lvN, 2026-11-16) climbs Joey's ladder; anyone without brings their tournament deck.
    public static RivalPanels.Rival[] Roster => roster ??= RivalPanels.All
        .Concat(Tournament.Roster.Where(d => RivalPanels.All.All(r => r.File != d.Key)).Select(RivalPanels.Of)).ToArray();
    static RivalPanels.Rival[]? roster;

    /// Who you are dueling: the tournament foe, or the rival picked on the rival select screen.
    public static RivalPanels.Rival Rival => Tour?.Foe is { } f ? RivalPanels.Of(f)
        : Floor is { } g ? RivalPanels.Of(Tournament.Get(g.Rival)) : Roster[Selected < 0 ? 0 : Selected];
    /// The Gauntlet rival being played, or just played: a won duel is in the run at once (GauntletResult), so until Results
    /// has shown it the run's Current is already the next one (it was named, and credited in the achievements, up to 2.7.1).
    static OpponentPick? Floor => Run is not { } r ? null : RunRecorded ? r.Order[r.Lost ? r.Index : r.Index - 1] : r.Current;
    /// Their deck and CPU level.
    public static OpponentPick Pick => Tour?.Foe is { } f ? new OpponentPick(f.Key, f.Deck, f.Level)
        : Floor is { } g ? g
        : Mode == GameMode.Legend ? Modes.Legend(Roster[Selected < 0 ? 0 : Selected].File)
        : Mode is GameMode.Pack or GameMode.RivalDecks && ModePick != null ? ModePick
        : Picks[Selected < 0 ? 0 : Selected];
    public static OpponentPick? ModePick;   // Pack Draft / RIVAL DECKS: this duel's opponent (rival picks stay as they are)
    public static int MatchWins, MatchLosses;   // running score of the current match

    /// The duel that just ended, for the results screen. Winner: 0 you, 1 rival, -1 draw.
    public sealed record DuelResult(int Winner, string Reason);
    public static DuelResult? LastDuel;
    public static Replay? LastReplay;    // the duel that just ended, until SAVE REPLAY or the next duel
    public static Replay? Watch;         // the replay the field is playing back (Replays screen)
    public static string ReplayDir => ProjectSettings.GlobalizePath("user://replays");
    public static int LastDp;            // Duelist Points the last duel paid (Results shows them)
    public static bool Classic = true;   // PoC quirks on (the default; no toggle in the UI)

    public static readonly List<Deck> Decks = new();
    public static Deck? Playing;          // the deck chosen in DuelSetup
    public static Deck? MatchDeck;        // a match plays a copy of Playing; side-decking changes only the copy
    public static bool MatchOver => MatchWins >= 2 || MatchLosses >= 2;
    public static string Borrowed = "";   // RIVAL DECKS: whose deck you play with (an achievement counts them)
    public static Deck? RivalDeck;        // in a match: the rival's deck after its side-decking (null = as listed)
    public static CpuSide.Seen RivalSeen = new();   // what you revealed so far this match

    /// Between the duels of a match the rival sides against what you revealed (Engine/CpuSide.cs).
    public static void RivalSides(Duel d)
    {
        if (RivalDeck == null)
        {
            var key = Pick.DeckKey;
            var (main, extra) = CardDb.Shared.Deck(key);
            RivalDeck = new Deck(key, main, extra);
            RivalDeck.Side.AddRange(CardDb.Shared.DeckSide(key));
        }
        CpuSide.Observe(RivalSeen, d, 0);
        CpuSide.Swap(RivalDeck, RivalSeen);
        if (Tour?.Now is { } m) { m.Theirs = RivalDeck; Save(); }
    }

    /// A tournament duel's result goes into the save the moment it is known, like a Gauntlet floor's (GauntletResult):
    /// closing the game then can't bring a lost duel back. A draw (-1) is played again. FinishDuel counts it for the screens.
    public static void MatchResult(int winner, bool quit = false)
    {
        if (Tour is not { Foe: not null } t || !Match || MatchDeck == null) return;
        t.Open = false;
        t.Now = Standing(winner); t.Now.Quit = quit;
        Save();
    }
    static Tournament.Match Standing(int winner) => new()
    {
        Wins = MatchWins + (winner == 0 ? 1 : 0), Losses = MatchLosses + (winner == 1 ? 1 : 0), YouFirst = winner < 0 ? YouFirst : winner == 1,
        Mine = MatchDeck!, Theirs = RivalDeck, Seen = RivalSeen,
    };

    /// A Gauntlet or tournament duel starts to play: noted in the save before the first card is seen, so closing the game
    /// in the middle of it is known afterwards (Unfinished). A tournament match keeps its decks and who begins from here on.
    public static void DuelBegins()
    {
        if (Run is { Over: false } r) (r.Open, r.Call) = (true, 0);
        else if (Tour is { Foe: not null } t && Match && MatchDeck != null) { t.Now = Standing(-1); (t.Open, t.Call) = (true, 0); }
        else return;
        Save();
    }

    /// Back in a run or tournament (Run / Tour set) whose last duel was never finished: the game was closed in the middle of
    /// it, so it is lost, saved at once. `Notice` tells the player on the next screen. Returns Results when that ended a
    /// Gauntlet run; a tournament match it decided is found by ResumeMatch.
    public static string? Unfinished()
    {
        const string lost = "The game was closed during your duel, so it counts as a loss.";
        if (Run is { Over: false, Open: true })
        {
            Notice = lost;
            GauntletResult(false, 0, quit: true);
            (LastDuel, LastDp, LastLp, LastReplay) = (new DuelResult(1, ""), 0, 0, null);
            return "res://ui/Results.tscn";
        }
        if (Run == null && Tour is { Foe: not null, Open: true } t)
        {
            t.Open = false;
            if (t.Now is { } m) { Notice = lost; m.Losses++; m.YouFirst = m.Quit = true; }
            Save();
        }
        return null;
    }
    public const string GaveUpFirst = "You left your duel in the first round: no prize, and the same rivals wait for you.";

    /// Rock-paper-scissors before a Gauntlet floor or a tournament round, as it was decided (Gauntlet.Call); 0 in every other duel.
    public static int Call => Run is { Over: false } r ? r.Call : Run == null && Tour is { Foe: not null } t ? t.Call : 0;
    public static void Called(int call)
    {
        if (Run is { Over: false } r) r.Call = call;
        else if (Run == null && Tour is { Foe: not null } t) t.Call = call;
        else return;
        Save();
    }

    public static string? Notice;   // told once by the next Gauntlet, Tournament or Results screen (RiftMenu.AfterBuild)

    /// The match the saved tournament was left in is the current one again, for the Side Deck screen; one that was already
    /// decided goes to Results, which moves the bracket on and pays. Returns the scene, null when no match was begun.
    public static string? ResumeMatch()
    {
        if (Tour?.Now is not { } m) return null;
        Match = true; (MatchWins, MatchLosses, YouFirst) = (m.Wins, m.Losses, m.YouFirst);
        (MatchDeck, RivalDeck, RivalSeen) = (m.Mine, m.Theirs, m.Seen);
        RpsCall = false; LastReplay = null;
        if (!m.Over) return "res://ui/SideDeck.tscn";
        LastDuel = new DuelResult(m.Wins >= 2 ? 0 : 1, ""); LastDp = 0;
        return "res://ui/Results.tscn";
    }

    /// Record a finished duel: streak / Joey level, the match score, and (in a match) the loser goes first
    /// next. True when the match goes on (side-decking before the next duel); false = results.
    /// Set when a Gauntlet duel's result is already in the run (GauntletResult); Results then only shows and pays it.
    public static bool RunRecorded;

    /// A Gauntlet duel's result goes into the run and the save the moment it is known (the duel is over, or SURRENDER
    /// was pressed), before the end animations and Results: closing the game then can't bring a lost floor back
    /// (user 2026-12-17: a surrender counts as a loss; a run left by a crash still carries on).
    /// `quit`: surrendered, or closed in the middle; on the first floor the same rivals wait then.
    public static void GauntletResult(bool won, int lp, bool quit = false)
    {
        if (Run is not { Over: false } r) return;
        r.Open = false; r.Call = 0;
        r.Record(won, lp);
        RunRecorded = true;
        Profile.Stats[Gauntlet.Best] = Math.Max(Profile.Stats.GetValueOrDefault(Gauntlet.Best), r.Index);
        if (r.Over) Profile.Gauntlet = quit && r.Index == 0 ? r.Same() : null;   // the prize is paid in Results; the saved run is gone either way
        if (r.Over && quit && r.Index == 0) Notice = GaveUpFirst;
        Save();
    }

    public static bool FinishDuel(int winner, string reason)
    {
        LastDuel = new DuelResult(winner, reason);
        if (!Match || MatchWins + (winner == 0 ? 1 : 0) >= 2 || MatchLosses + (winner == 1 ? 1 : 0) >= 2)
        {
            // played to its end: the next Pack Duel is a new draft. Giving up keeps it, or that would be the way to better packs.
            if (Mode == GameMode.Pack && reason != "Surrender") Profile.Draft = null;
            if (Tour == null && Run == null && Mode is GameMode.Regular or GameMode.Legend or GameMode.Chaos or GameMode.Limited && Profile.Rolled?.Rival == Roster[Math.Max(0, Selected)].File) Profile.Rolled = null;
        }
        if (Tour != null) LastDp = 0;   // tournament prizes are paid once, by finishing place, in Results
        else if (Run != null) LastDp = 0;   // the run pays once, when it ends (Results)
        else if (Puzzle is { } z) { LastDp = winner == 0 && Profile.Solved.Add(z.Id) ? z.Dp : 0; }   // paid the first time only   // the Gauntlet's prize comes in Results
        else if (Mode != GameMode.Regular)
            LastDp = Shop.Earn(Pick.Level, winner == 0) + (winner == 0 ? Mode switch { GameMode.Limited => 150, GameMode.Chaos => 200, _ => 0 } : 0);
        else
        {
            var rec = Profile.Of(Roster[Selected].File);
            string was = $"L{rec.Level} pts {rec.Points} streak {rec.Streak}";
            Progression.Record(Profile, Roster[Selected].File, winner == 0);
            if (!Match) Progression.Progress(Profile, Roster[Selected].File, winner == 0, Progression.Halves(false, true));
            LastDp = Shop.Earn(Picks.Length > Selected ? Picks[Selected].Level : 1, winner == 0);
            if (OS.GetCmdlineUserArgs().Contains("--autoplay"))   // dev: real-game flow tests read the ladder step here
                GD.Print($"ladder: {Roster[Selected].File} random={RandomOn} pick L{Pick.Level} winner {winner} ({reason}, lp {LastLp}) match={Match} | {was} -> L{rec.Level} pts {rec.Points} streak {rec.Streak} | dp +{LastDp}");
        }
        Profile.Dp += LastDp;
        if (winner == 0 && Puzzle == null) Count(reason);
        if (winner is 0 or 1 && Puzzle == null) Achievements.Run(Profile, winner == 0);
        if (Match && winner == 0 && MatchWins + 1 >= 2) { Achievements.Bump(Profile, "matches"); if (Mode == GameMode.Pack) Achievements.Bump(Profile, "pack"); }
        Save();
        if (!Match) return false;
        if (winner == 0) MatchWins++;
        else if (winner == 1) MatchLosses++;
        if (winner >= 0) YouFirst = winner == 1;
        // A rival match counts toward the level once, at its end: 2-0 a full step of the run, 2-1 half (user 2026-12-04).
        if (MatchOver && Tour == null && Run == null && Puzzle == null && Mode == GameMode.Regular)
        { bool won = MatchWins >= 2; Progression.Progress(Profile, Roster[Selected].File, won, Progression.Halves(true, won ? MatchLosses == 0 : MatchWins == 0)); Save(); }
        return !MatchOver;
    }
    /// The achievement counters a won duel moves (Engine/Achievements.cs).
    static void Count(string reason)
    {
        var p = Profile;
        Achievements.Bump(p, "wins");
        if (LastLp >= (Rule?.Lp ?? 8000)) Achievements.Bump(p, "untouched");
        if (LastLp > 0 && LastLp < 1000) Achievements.Bump(p, "comeback");
        if (reason == "Exodia") Achievements.Bump(p, "exodia");
        string who = Tour?.Foe?.Key ?? Floor?.Rival ?? Roster[Selected < 0 ? 0 : Selected].File;
        Achievements.Mark(p, "beat:" + who);
        if (Mode == GameMode.Legend) Achievements.Mark(p, "legend:" + who);
        if (Mode == GameMode.Chaos) Achievements.Bump(p, "chaos");
        if (Mode == GameMode.Limited) Achievements.Bump(p, "limited");
        if (Mode == GameMode.RivalDecks) { Achievements.Bump(p, "borrowed"); if (Borrowed != "") Achievements.Mark(p, "deckof:" + Borrowed); }
        if (Achievements.AnotherWay(reason)) Achievements.Bump(p, "another_way");
        if (who == "yugi" && Pick.Level >= 6) Achievements.Mark(p, "expert:yugi");
    }

    public static bool NeedsStarter => Profile.Owned.Count == 0;
    public static bool YouFirst;         // coin flip result -> DuelSetup.FirstPlayer
    public static bool RpsCall = Demo.Arg("rps") != "";          // the next duel opens with rock-paper-scissors for who goes first (DuelField.CallFirst)

    /// RANDOM RIVAL (2.6): one of `pool` (roster indexes) at your average rival level (Progression.RandomLevel) for this
    /// duel only; RandomOn makes the next rival screen roll the real picks back.
    public static bool RandomOn;
    public static int RandomLevel => Progression.RandomLevel(Profile, Roster.Select(r => r.File));
    public static int ChooseRandom(IReadOnlyList<int> pool)
    {
        // rolled once, kept until you duel them: going back and pressing NEXT again finds the same one (user 2026-12-27)
        int i = Profile.Rolled is { } k ? pool.FirstOrDefault(j => Roster[j].File == k.Rival, -1) : -1;
        if (i < 0)
        {
            i = pool[Rng.Int(pool.Count)];
            Profile.Rolled = Progression.HasLadder(Roster[i].File) ? Progression.Pick(Roster[i].File, Profile, Rng, RandomLevel) : null;
            Save();
        }
        if (Mode != GameMode.Legend && Profile.Rolled is { } pick) { Picks[i] = pick; RandomOn = true; }
        return i;
    }

    /// Roll each rival's opponent deck (auto difficulty), as the original did when a duel was set up.
    public static void RollPicks()
    {
        if (OS.GetCmdlineUserArgs().Contains("--demo"))
        {
            // Screenshot/demo data showing the range of levels.
            Picks = new[] { new OpponentPick("yugi", "yugi/cpu03", 4), new OpponentPick("kaiba", "kaiba/kaiba_kk", 6), new OpponentPick("joey", "joey/cpu_011", 2), new OpponentPick("jaden", "jaden/x_lv5", 5) }
                .Concat(Roster.Skip(4).Select(r => Tournament.Get(r.File)).Select(d => new OpponentPick(d.Key, d.Deck, d.Level))).ToArray();
            return;
        }
        Picks = Roster.Select(r => Progression.HasLadder(r.File) ? Progression.Next(r.File, Profile, Rng)
            : Tournament.Get(r.File) is var d ? new OpponentPick(d.Key, d.Deck, d.Level) : null!).ToArray();
        Save();   // new rolls are kept in the rival records: the same difficulty shows after a relaunch
    }

    // The save file (Engine/SaveData.cs) in user://. `-- --demo` neither loads nor saves; screenshot runs
    // (`--shot=`) load but never save, so fake duels and demo data can't touch the real save.
    // `-- --unlockall` (testing): its own save_test.json, started from a copy of the real save, with every card x3,
    // every cosmetic and plenty of DP. Decks built there are kept between test runs; the real save is never touched.
    static bool UnlockAll => OS.GetCmdlineUserArgs().Contains("--unlockall");
    static string SavePath => ProjectSettings.GlobalizePath(UnlockAll ? "user://save_test.json" : "user://save.json");
    static bool loaded, locked;
    static bool NoSave => Demo.On || OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--shot="));

    /// Load the save once, at startup. Missing = new player; unreadable = kept as save.json.bad, start fresh.
    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        if (Demo.On) { if (Demo.Arg("lang") is { Length: > 0 } dl) Lang.Set(dl); return; }
        var path = UnlockAll && !File.Exists(SavePath) ? ProjectSettings.GlobalizePath("user://save.json") : SavePath;
        var s = SaveData.Read(path, out bool broken, out locked);
        if (broken) GD.PushWarning($"Save file unreadable; kept as {path}.bad-<time>, loaded the last good one ({path}.bak) or started fresh.");
        // held by another program the whole time: play on, but never write over it (2026-12-17 audit)
        if (locked) GD.PushError($"Save file {path} couldn't be opened (another program holds it); progress this session won't be saved.");
        if (s != null)
        {
            Profile = s.Profile;
            Decks.Clear(); Decks.AddRange(s.Decks);
            Playing = s.Playing >= 0 ? Decks[s.Playing] : null;
            Settings.Saved = s.Options;
        }
        if (UnlockAll) Unlock();
        if (Demo.Arg("lang") is { Length: > 0 } lang) Lang.Set(lang);   // dev: `-- --lang=es` previews a language
    }

    static void Unlock()
    {
        foreach (var d in CardDb.Shared.ByIdx.Values) Profile.Owned[d.Idx] = Math.Max(Profile.Count(d.Idx), 3);
        foreach (var i in Shop.Mats.Concat(Shop.Backs).Concat(Shop.Frames))
            (i.Kind switch { Shop.Cosmetic.Mat => Profile.Mats, Shop.Cosmetic.Back => Profile.Backs, _ => Profile.Frames }).Add(i.Key);
        Profile.Dp = Math.Max(Profile.Dp, 999_999);
    }

    /// The shared-folder sync (SaveSync) runs for the real save only: not demos, screenshots or `--unlockall`.
    internal static bool Syncs => !NoSave && !UnlockAll;

    internal static SaveData.State Current => new() { Profile = Profile, Decks = Decks.ToList(), Playing = Playing == null ? -1 : Decks.IndexOf(Playing), Options = Settings.Saved };

    public static void Save()
    {
        if (NoSave || locked) return;
        try { SaveData.Write(SavePath, Current); }
        catch (Exception e) { GD.PushError($"Save failed: {e.Message}"); return; }
        if (Syncs) SaveSync.Push(Current);
    }

    /// Save, but only once the save was loaded: before that the profile is empty and must not be written over it.
    public static void SaveLoaded() { if (loaded) Save(); }

    /// Options EXPORT SAVE: your progress as a signed, scrambled file (the same format as the save) at `path`.
    /// Godot's FileAccess, not File: Android's file picker hands back a content:// address (2.6.3: "Could not find a part of the path").
    public static void Export(string path)
    {
        var text = SaveData.Pack(SaveData.ToJson(Current));
        using (var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write) ?? throw new IOException(Godot.FileAccess.GetOpenError().ToString()))
            if (!f.StoreString(text)) throw new IOException(f.GetError().ToString());
        // Read it back: 2.6.4 said EXPORTED on Android phones that ended up with no file.
        if (ReadPicked(path) != text) throw new IOException("The file didn't save. Try another folder.");
    }

    /// A picked save file's text (any path, or Android's content:// address); refuses anything too big for a save.
    public static string ReadPicked(string path)
    {
        using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read) ?? throw new IOException(Godot.FileAccess.GetOpenError().ToString());
        return f.GetLength() <= 8 << 20 ? f.GetAsText() : throw new InvalidDataException("too big for a save");
    }

    /// Options IMPORT SAVE, once the player confirmed: the imported progress replaces yours (yours stays as
    /// save.json.bak until the next save).
    public static void Use(SaveData.State s)
    {
        Profile = s.Profile;
        Decks.Clear(); Decks.AddRange(s.Decks);
        Playing = s.Playing >= 0 ? Decks[s.Playing] : null;
        MatchDeck = null; Tour = null; Run = null; Draft = null; Notice = null;   // the imported save's tournament, if it has one
        Picks = Array.Empty<OpponentPick>();   // the imported rivals' picks (or new rolls) on the next rival screen
        Settings.Saved = s.Options;
        if (UnlockAll) Unlock();
        Save();
    }

    /// Options RESET PROGRESS (2.6): a new player with the same settings; the main menu then asks for a starter deck.
    /// The old save stays beside it as save.before-reset.json. Sync goes off first, so the fresh start doesn't reach the
    /// shared folder and the other PCs.
    public static void Reset()
    {
        if (!NoSave && File.Exists(SavePath)) File.Copy(SavePath, Path.ChangeExtension(SavePath, ".before-reset.json"), true);
        if (Syncs && SaveSync.On) SaveSync.Off();
        Use(new SaveData.State { Options = Settings.Saved });
    }

    public static Color TierColor(int level) => level switch
    {
        <= 2 => new Color(0.4f, 0.88f, 0.5f),
        <= 4 => new Color(0.4f, 0.72f, 1f),
        5 => new Color(1f, 0.62f, 0.22f),
        _ => new Color(1f, 0.28f, 0.32f),
    };

}
