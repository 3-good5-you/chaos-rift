using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Options SAVE FILE > SYNC (2026-11-30): a folder that Dropbox, OneDrive, Google Drive or a NAS share keeps in step
/// between PCs. Every save also goes there as ChaosRift.crsave (the signed EXPORT format).
/// This PC remembers in user://sync.json (never synced: the path differs per PC) the folder, the folder file it last
/// wrote or took (Raw) and its own progress at that moment (Mine). A different folder file was written by another PC:
/// the main menu (each visit) takes it if this PC hasn't played since, else asks which to keep. Saving never overwrites a folder
/// file from another PC that this one hasn't seen yet.
public static class SaveSync
{
    public const string FileName = "ChaosRift.crsave";

    sealed class Local { public string Folder = "", Raw = "", Mine = ""; }
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    static string LocalPath => ProjectSettings.GlobalizePath("user://sync.json");
    static Local? cfg;
    static Local Cfg
    {
        get
        {
            if (cfg != null) return cfg;
            try { cfg = File.Exists(LocalPath) ? JsonSerializer.Deserialize<Local>(File.ReadAllText(LocalPath), Json) : null; }
            catch (Exception e) when (e is IOException or JsonException) { }
            return cfg ??= new Local();
        }
    }
    static void Store() { try { File.WriteAllText(LocalPath, JsonSerializer.Serialize(Cfg, Json)); } catch (IOException e) { GD.PushWarning($"sync: {e.Message}"); } }

    public static string Folder => Cfg.Folder;
    public static bool On => Cfg.Folder != "";
    static string FilePath => Path.Combine(Cfg.Folder, FileName);
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    /// Start syncing with `folder` (Options). The main menu's check then sorts out a save already there.
    public static void Use(string folder) { cfg = new Local { Folder = folder }; Store(); }
    public static void Off() { cfg = new Local(); Store(); }

    /// After every save (Session.Save): copy the progress to the folder, unless nothing changed since the last copy,
    /// or another PC wrote there since (the next start-up offers that one). A missing folder (NAS off) is skipped quietly.
    public static void Push(SaveData.State s)
    {
        if (!On) return;
        try
        {
            var json = SaveData.ToJson(s);
            if (Hash(json) == Cfg.Mine) return;
            if (File.Exists(FilePath) && Hash(File.ReadAllText(FilePath)) != Cfg.Raw) return;
            var packed = SaveData.Pack(json);
            File.WriteAllText(FilePath + ".tmp", packed);
            File.Move(FilePath + ".tmp", FilePath, overwrite: true);
            (Cfg.Raw, Cfg.Mine) = (Hash(packed), Hash(json));
            Store();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"sync: {e.Message}"); }
    }

    /// A folder save this PC hasn't seen. Theirs = null: it can't be loaded (a newer game version, or changed by hand).
    /// Both = this PC has played since its last sync too, so the player picks.
    public sealed record Offer(SaveData.State? Theirs, DateTime When, bool Both, string Raw);

    public static Offer? Pending(SaveData.State mine)
    {
        if (!On) return null;
        try
        {
            if (!File.Exists(FilePath)) { Push(mine); return null; }
            var text = File.ReadAllText(FilePath);
            var raw = Hash(text);
            if (raw == Cfg.Raw) return null;
            SaveData.State? theirs;
            try { theirs = SaveData.Import(FilePath); }
            catch (Exception e) when (e is IOException or InvalidDataException or JsonException) { theirs = null; }
            return new Offer(theirs, File.GetLastWriteTime(FilePath), Hash(SaveData.ToJson(mine)) != Cfg.Mine, raw);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"sync: {e.Message}"); return null; }
    }

    /// "Name: 1,234 DP, 500 cards, 6 decks." (IMPORT and the sync prompts).
    public static string Sum(SaveData.State s) => Lang.F("{0}: {1} DP, {2} cards, {3} decks.", s.Options.Name, s.Profile.Dp, s.Profile.Owned.Values.Sum(), s.Decks.Count);

    /// Each main menu visit (before it builds): a newer folder save is taken at once when this PC hasn't played since
    /// (Took, the menu says so); when both PCs played, or it can't be loaded, it waits in AtStart for the menu to ask.
    public static Offer? AtStart;
    public static bool Took;
    public static void Check(SaveData.State mine)
    {
        var o = Pending(mine);
        if (o is { Theirs: not null, Both: false }) { Take(o); Took = true; }
        else AtStart = o;
    }

    /// Load the folder save (replaces this PC's progress; Session.Use keeps the old one as save.json.bak).
    public static void Take(Offer o)
    {
        (Cfg.Raw, Cfg.Mine) = (o.Raw, Hash(SaveData.ToJson(o.Theirs!)));
        Store();
        Session.Use(o.Theirs!);
    }

    /// Keep this PC's progress: the folder save is copied to user://sync-replaced.crsave, then overwritten.
    public static void Keep(Offer o)
    {
        try { File.Copy(FilePath, ProjectSettings.GlobalizePath("user://sync-replaced.crsave"), overwrite: true); } catch (IOException) { }
        (Cfg.Raw, Cfg.Mine) = (o.Raw, "");
        Store();
        Session.Save();
    }
}
