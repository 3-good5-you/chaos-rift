using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Player options and profile (name + picture). Kept in the save file (Session.Save).
public static class Settings
{
    public static readonly (string Name, double Pace)[] Speeds = { ("NORMAL", 1.4), ("FAST", 1.1), ("FASTER", 0.85) };

    public static float Music = 0.8f, Sound = 0.9f;   // 0..1
    public static int Speed;                         // index into Speeds
    /// Response windows in a duel: 0 ON = ask at every one you can answer, 1 AUTO = only when it matters (DuelField.Worth),
    /// 2 OFF = never ask (2026-11-21). Changed in Options or by the tab on your profile in a duel.
    public static readonly string[] ResponseModes = { "ON", "AUTO", "OFF" };
    public static int Responses = 1;
    /// Phone vibration (Android D8, 2026-12-10): 0 OFF, 1 LOW, 2 HIGH.
    public static readonly string[] HapticModes = { "OFF", "LOW", "HIGH" };
    public static int Haptics = 1;
    /// Phone graphics (Android D9): QUALITY picks a fixed rung of the duel's perf ladder (AUTO steps down by itself),
    /// FRAME RATE caps the duel at 30 or 60, the FPS counter shows what the phone manages.
    public static readonly string[] QualityModes = { "AUTO", "BATTERY", "BALANCED", "BEST" };
    public static readonly string[] FrameRates = { "30", "60" };
    public static int Quality, FrameRate = 1;
    public static bool ShowFps;
    public static bool FieldWorlds = true;   // OFF: a Field Spell keeps the plain table (slow phones, 2026-12-21)
    static ulong buzzedAt;

    /// One vibration of about `ms` (LOW: shorter and softer). Touch only; one at a time (stacked sounds buzz once);
    /// only within 1.5 s of your own touch unless `always` (the rival's moves buzzed on their own: phone test 2026-12-10).
    public static void Buzz(int ms, bool always = false)
    {
        if (ms <= 0 || Haptics == 0 || !TouchInput.On) return;
        if (!always && Time.GetTicksMsec() / 1000.0 - TouchInput.LastTouch > 1.5) return;
        ulong now = Time.GetTicksMsec();
        if (now - buzzedAt < 70) return;
        buzzedAt = now;
        Input.VibrateHandheld(Haptics == 2 ? ms : Math.Max(8, ms * 6 / 10), Haptics == 2 ? 1f : 0.45f);
    }
    public static bool Fullscreen = true;
    public static string PlayerName = "Player";
    public static string LastAddress = "";   // LAN: the host you joined last
    public const int NameMax = 14;

    /// Profile pictures: the picture window of iconic cards.
    public static readonly string[] Pictures =
    {
        "Dark Magician", "Blue-Eyes White Dragon", "Red-Eyes B. Dragon", "Kuriboh", "Dark Magician Girl", "Summoned Skull",
        "Time Wizard", "Baby Dragon", "Celtic Guardian", "Gaia The Fierce Knight", "Harpie Lady", "Jinzo",
        "Exodia the Forbidden One", "Buster Blader", "Flame Swordsman", "Curse of Dragon", "Gearfried the Iron Knight", "Gemini Elf",
        "Axe Raider", "Mystical Elf", "Witty Phantom", "La Jinn the Mystical Genie of the Lamp", "Thousand Dragon", "Alligator's Sword",
    };
    public static int Picture = 3;                    // index into Pictures (Kuriboh)

    public static CardData? PictureCard(int i) =>
        CardDb.Shared.ByName.TryGetValue(Pictures[i], out var l) ? l.OrderByDescending(c => c.PackMask != 0).First() : null; // the collectable printing

    /// The available pictures (names missing from the card data are skipped).
    public static IEnumerable<int> PictureChoices => Enumerable.Range(0, Pictures.Length).Where(i => PictureCard(i) != null);

    public static Texture2D? Avatar => PictureCard(Picture) is { } c ? CardArt.Picture(c) : null;

    public static double Pace => Speeds[Speed].Pace;

    /// The options as the save file holds them.
    public static SaveData.Options Saved
    {
        get => new() { Name = PlayerName, Picture = Picture, Music = Music, Sound = Sound, Speed = Speed, Responses = Responses, Haptics = Haptics, Quality = Quality, FrameRate = FrameRate, ShowFps = ShowFps, FieldWorlds = FieldWorlds, Fullscreen = Fullscreen, BanList = DeckRules.LimitGame, Lang = Lang.Code, LastAddress = LastAddress };
        set
        {
            var n = value.Name.Trim();
            PlayerName = n.Length > 0 ? n[..Math.Min(n.Length, NameMax)] : "Player";
            Picture = PictureChoices.Contains(value.Picture) ? value.Picture : Picture;
            Music = Math.Clamp(value.Music, 0, 1); Sound = Math.Clamp(value.Sound, 0, 1);
            Speed = Math.Clamp(value.Speed, 0, Speeds.Length - 1);
            Responses = Math.Clamp(value.Responses, 0, ResponseModes.Length - 1);
            Haptics = Math.Clamp(value.Haptics, 0, HapticModes.Length - 1);
            Quality = Math.Clamp(value.Quality, 0, QualityModes.Length - 1);
            FrameRate = Math.Clamp(value.FrameRate, 0, FrameRates.Length - 1);
            ShowFps = value.ShowFps;
            FieldWorlds = value.FieldWorlds;
            Fullscreen = value.Fullscreen;
            Lang.Set(value.Lang ?? "en");   // older saves: null → English
            LastAddress = value.LastAddress ?? "";
        }
    }

    static bool ready;

    /// Audio buses "Music" and "Sound" (created once), their volumes, and the window mode.
    public static void Apply(bool window = true)
    {
        if (!ready)
        {
            ready = true;
            foreach (var bus in new[] { "Music", "Sound" })
            {
                AudioServer.AddBus();
                int i = AudioServer.BusCount - 1;
                AudioServer.SetBusName(i, bus);
                AudioServer.SetBusSend(i, "Master");
            }
        }
        Volume("Music", Music);
        Volume("Sound", Sound);
        if (window && !OS.GetCmdlineUserArgs().Contains("--phone"))   // --phone: the phone-shaped preview window (TouchInput.cs)
        {
            var want = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
            if (DisplayServer.WindowGetMode() != want)
            {
                DisplayServer.WindowSetMode(want);
                if (!Fullscreen)   // the game boots fullscreen, so windowed comes back at 1920x1080: on a 1080p screen that still fills it
                {
                    var screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
                    var size = (Vector2I)((Vector2)screen.Size * 0.8f);
                    DisplayServer.WindowSetSize(size);
                    DisplayServer.WindowSetPosition(screen.Position + (screen.Size - size) / 2);
                }
            }
        }
    }

    static void Volume(string bus, float v)
    {
        int i = AudioServer.GetBusIndex(bus);
        AudioServer.SetBusMute(i, v <= 0.001f);
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(v * v * v));   // ears hear in dB: cube curve, 1% ≈ -120 dB, 50% ≈ -18 dB
    }
}
