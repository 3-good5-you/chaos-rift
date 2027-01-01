using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// A LAN duel in progress (Engine/LanLink.cs): the link, your seat (host 0, guest 1), the opponent's profile and
/// deck, and the setup the host dealt. Lives across scenes: lobby → coin toss → field → lobby (rematch).
public static class Lan
{
    public sealed record Peer(string Name, int Pic, string Mat, string Back, string Frame, string List, string Build);

    public static LanLink? Link;
    public static bool On => Link != null;
    public static int Seat => Link?.IsHost == false ? 1 : 0;
    public static Peer? Them;
    public static int[] TheirMain = Array.Empty<int>(), TheirExtra = Array.Empty<int>();
    public static ulong Seed;
    public static int First;                 // engine seat that goes first
    public static int LastDp;                // DP the last LAN duel paid (DuelField)
    public static int LastWinner = -2;       // last LAN duel, 0 you / 1 them / -1 draw / -2 none

    /// The duel type, picked by the host (2026-11-19): one duel, best of three, Chaos, today's Limited rule, or a
    /// Pack draft (both draft from the same two rival decks, each against the AI, then duel with what they drafted).
    public enum Kind { Duel, Chaos, Limited, Pack, Duplicate, RivalDecks }   // sent by number: add at the end

    /// The LAN mode list (LanModes screen, 2026-11-19): name, rule line.
    /// SINGLE DUEL and MATCH merged into DUEL (2026-11-30): best of three is a lobby toggle for every type.
    public static readonly (Kind Kind, string Name, string Line)[] Kinds =
    {
        (Kind.Duel, "DUEL", "A duel with your own decks. The host can make it best of three in the lobby."),
        (Kind.RivalDecks, "RIVAL DECKS", "You both choose a rival's deck and play with it. You don't need to own its cards."),
        (Kind.Chaos, "CHAOS DUEL", "Every third turn the rift sets a new rule for both players."),
        (Kind.Limited, "LIMITED DUEL", "Today's rule decides what your deck may hold."),
        (Kind.Pack, "PACK DUEL", "You both draft a deck from the same two rival decks, then duel with it."),
        (Kind.Duplicate, "DUPLICATE DECK", "A random rival and one of their decks, the same for both players. Best of three."),
    };
    public static string KindName => Kinds.First(k => k.Kind == Mode).Name;
    public static Kind Mode;
    public static int RuleIndex;             // Limited: the host's rule of the day
    public static ulong DraftSeed;           // Pack: the same packs on both PCs
    public static Deck? PackDeck;            // Pack: what you drafted
    public static Deck? RivalDeck;           // Rival Decks: the one you chose (kept for the next duel)
    public static Deck? LimitedDeck;         // Limited: the one you picked, saved or built for the rule; Session.Playing stays yours
    public static bool TheyReady;            // their deck is here; kept while you are on the draft / deck choice screen
    public static Draft? Draft;              // Pack: the draft in progress (kept while you look at the lobby)
    public static int Wins, Losses;          // Match / Duplicate score
    public static string DupKey = "";        // Duplicate: the deck the host dealt for this match
    /// Best of three: the host's lobby toggle (2026-11-30); Duplicate Deck is always a match, one deck for all its duels.
    public static bool Bo3;
    public static bool BestOf3 => Bo3 || Mode == Kind.Duplicate;
    /// Between the duels of a match (a new match starts at 0 – 0).
    public static bool MidMatch => BestOf3 && Wins + Losses > 0 && !MatchOver;
    /// Where a finished LAN duel goes: mid-match with your own deck, the Side Deck screen (as a solo match); else the lobby.
    public static string AfterDuel => MidMatch && Mode is Kind.Duel or Kind.Chaos or Kind.Limited or Kind.RivalDecks ? "res://ui/SideDeck.tscn" : "res://ui/LanLobby.tscn";

    /// Rivals with a 7-level ladder of decks.
    public static PoC.Game.UI.RivalPanels.Rival[] Rivals => Session.Roster.Where(r => CardDb.Shared.RemasteredDeckNames().Contains($"{r.File}/x_lv1")).ToArray();
    public static Deck FromKey(string key, string name) { var (m, e) = CardDb.Shared.Deck(key); return new Deck(name, m, e); }
    /// Duplicate (the host's roll): a random rival, then one of that rival's level decks.
    public static string RollDup(Rng rng)
    {
        var rival = Rivals[rng.Int(Rivals.Length)].File;
        var keys = Enumerable.Range(1, 7).SelectMany(l => Progression.LadderDecks(rival, l)).ToList();
        return keys[rng.Int(keys.Count)];
    }
    public static string DeckTitle(string key) => $"{Lang.Tr(Session.Roster.FirstOrDefault(r => r.File == key.Split('/')[0])?.Name.ToUpperInvariant() ?? key)}  ·  {Lang.Tr("LEVEL")} {key[^1]}";
    public static bool MatchOver => Wins >= 2 || Losses >= 2;
    public static Modes.Rule Rule => Modes.LimitedRules[RuleIndex % Modes.LimitedRules.Length];

    /// A duel ended: who won (0 you / 1 them / -1 draw), counted for a match.
    public static void Record(int w)
    {
        LastWinner = w;
        if (BestOf3 && w == 0) Wins++;
        if (BestOf3 && w == 1) Losses++;
    }

    /// The host's duel type arrived (or the host changed it): a new match, a new draft.
    public static void SetMode(Kind k, int rule, ulong seed, bool bo3)
    {
        if (k != Mode || seed != DraftSeed) { PackDeck = null; Draft = null; }
        DupKey = "";
        Session.MatchDeck = null;
        (Mode, RuleIndex, DraftSeed, Bo3, Wins, Losses) = (k, rule, seed, bo3, 0, 0);
    }

    /// READY: your deck goes to the opponent (Duplicate: nothing to send, the host deals it).
    public static void SendDeck()
    {
        var mine = Mode == Kind.Duplicate ? new Deck("") : MyDeck!;
        Link!.Send(new LanLink.Msg { T = "deck", Main = mine.Main.ToArray(), Extra = mine.Extra.ToArray() });
    }

    /// Host, both ready: deal the seed and the coin (Duplicate: one deck per match) and send them.
    public static void Deal()
    {
        Seed = Session.Rng.Next();
        First = Session.Rng.Int(2);
        if (Mode == Kind.Duplicate && (DupKey == "" || MatchOver)) DupKey = RollDup(Session.Rng);
        Link!.Send(new LanLink.Msg { T = "setup", Seed = Seed, First = First, Deck = DupKey });
    }

    /// The duel is on: the duel type's rules on the field (no rewards: LAN duels pay nothing). The caller opens the field.
    public static void Begin()
    {
        if (MatchOver) Wins = Losses = 0;   // a new match
        if (OS.GetCmdlineUserArgs().Contains("--autoplay")) GD.Print($"lan: duel starts at {Wins}-{Losses}");   // dev: match tests
        TheyReady = false;
        Link!.TheySurrendered = false;      // last duel's surrender must not end this one
        Session.Mode = Mode switch { Kind.Chaos => GameMode.Chaos, Kind.Limited => GameMode.Limited, Kind.Pack => GameMode.Pack, _ => GameMode.Regular };
        Session.Rule = Mode == Kind.Limited ? Rule : null;
        Session.Run = null; Session.Puzzle = null; Session.ModeDeck = null;   // MatchDeck: SetMode / a deck pick / match over clear it
        Session.RpsCall = true;   // who goes first: rock-paper-scissors on the field (DuelField.CallFirst)
    }

    public static LanLink.Msg ModeMsg() => new() { T = "mode", Mode = (int)Mode, Rule = RuleIndex, Seed = DraftSeed, Bo3 = Bo3 };

    /// Decks you may bring under the duel type (Limited: only cards the rule allows, at most its copies).
    public static bool Allowed(Deck d) => Keeps(d.Main.Concat(d.Extra));
    /// A Main and Fusion Deck, yours or the one that arrived, keep to today's rule (any other duel type has none).
    public static bool Keeps(IEnumerable<int> cards) => Mode != Kind.Limited || Modes.Fits(Rule, cards);
    /// Why a link was dropped outside the lobby, which says it once.
    public static string Parting = "";
    public const string Broke = "Your opponent's deck breaks today's rule.";

    /// The deck you are taking into this duel.
    public static Deck? MyDeck => Mode switch
    {
        Kind.Pack => PackDeck,
        Kind.RivalDecks => Session.MatchDeck ?? RivalDeck,
        Kind.Limited => Session.MatchDeck ?? LimitedDeck,
        Kind.Duplicate => DupKey != "" ? FromKey(DupKey, "DUPLICATE") : null,
        _ => Session.MatchDeck ?? Session.Playing,   // mid-match: the side-decked copy
    };
    /// Your side is set: a deck in hand, or (Duplicate) nothing to pick.
    public static bool HaveDeck => Mode == Kind.Duplicate || MyDeck != null;

    public static string Name => Settings.PlayerName.ToUpperInvariant();
    public static string TheirName => Them?.Name.ToUpperInvariant() ?? "OPPONENT";
    public static Texture2D? TheirAvatar => Them != null && Settings.PictureChoices.Contains(Them.Pic) && Settings.PictureOf(Them.Pic) is { } t ? t : null;

    /// The opponent's icon frame (classic before they greet).
    public static string TheirFrame => Them?.Frame ?? Shop.DefaultFrame;

    public static LanLink.Msg Hello() => new()
    {
        T = "hello", Name = Settings.PlayerName, Pic = Settings.Picture, Mat = Session.Profile.Mat, Back = Session.Profile.Back, Frame = Session.Profile.Frame,
        List = DeckRules.LimitGame, Build = MyBuild,
    };

    /// Game version + engine data fingerprint: equal on every OS's export of the same release.
    static string MyBuild => $"{Updater.Current}/{LanLink.Build}";

    public static void Greet(LanLink.Msg m) => Them = new Peer(m.Name ?? "Opponent", m.Pic, m.Mat ?? Shop.DefaultMat, m.Back ?? Shop.DefaultBack, m.Frame ?? Shop.DefaultFrame, m.List ?? "joey", m.Build ?? "");

    /// Same engine build and card data, or the two duels could drift apart.
    public static bool SameBuild => Them?.Build == MyBuild;

    /// The host's ban list rules the duel.
    public static string List => Link?.IsHost == false && Them != null ? Them.List : DeckRules.LimitGame;

    public static PoC.Engine.DuelSetup Setup(Deck mine)
    {
        if (Mode == Kind.Duplicate) { var dup = FromKey(DupKey, "DUPLICATE"); (TheirMain, TheirExtra) = (dup.Main.ToArray(), dup.Extra.ToArray()); mine = dup; }
        var s = new PoC.Engine.DuelSetup { Seed = Seed, FirstPlayer = First, Classic = Session.Classic };
        s.Main[Seat].AddRange(mine.Main); s.Extra[Seat].AddRange(mine.Extra);
        s.Main[1 - Seat].AddRange(TheirMain); s.Extra[1 - Seat].AddRange(TheirExtra);
        s.Chaos = Mode == Kind.Chaos;
        if (Mode == Kind.Limited) s.StartingLp = Rule.Lp;
        return s;
    }

    /// The opponent's deck as sent: real card ids, 40-80 main cards, Fusions only in the Fusion Deck.
    public static bool Sane(int[] main, int[] extra) =>
        main.Length is >= 40 and <= 80 && extra.Length <= 15 && main.All(CardDb.Shared.ByIdx.ContainsKey) && extra.All(i => CardDb.Shared.ByIdx.TryGetValue(i, out var d) && d.IsFusion);

    public static void Close()
    {
        Link?.Dispose();
        Link = null; Them = null; LastWinner = -2;
        Wins = Losses = 0; PackDeck = null; Draft = null; DupKey = ""; TheyReady = false;
    }
}
