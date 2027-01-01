using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Player options and profile (name + picture). Kept in the save file (Session.Save).
public static class Settings
{
    public static readonly (string Name, double Pace)[] Speeds = { ("NORMAL", 1.1), ("FAST", 0.85), ("FASTER", 0.65) };   // 2026-12-24: the old FAST is NORMAL (1.4 felt slow), the others a step up with it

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
    public static string News = "";   // the update whose WHAT'S NEW pages were shown last (MainMenu.News.cs)
    public static string PlayerName = "Player";
    public static string LastAddress = "";   // LAN: the host you joined last
    public const int NameMax = 14;

    /// Profile pictures (user 2026-12-31: no monsters): every duelist, then a few emblems cut from Spell and Trap Cards. Saved as
    /// 100 + place in the list; the monster pictures of before were 0-23 and fall back to the first.
    static readonly string[] Emblems = { "Monster Reborn", "Swords of Revealing Light", "Magic Cylinder", "Polymerization", "Book of Moon", "Toon World", "The Seal of Orichalcos" };
    public const int FirstPicture = 100;
    public static int Picture = FirstPicture;

    static Duelist? PictureDuelist(int i) => i - FirstPicture is >= 0 and var k && k < Tournament.Everyone.Length ? Tournament.Everyone[k] : null;
    static CardData? PictureEmblem(int i) => i - FirstPicture - Tournament.Everyone.Length is >= 0 and var k && k < Emblems.Length && CardDb.Shared.ByName.TryGetValue(Emblems[k], out var l) ? l[0] : null;

    /// The available pictures (a 3.0 duelist or card is left out of a build without them).
    public static IEnumerable<int> PictureChoices => Enumerable.Range(FirstPicture, Tournament.Everyone.Length + Emblems.Length)
        .Where(i => PictureDuelist(i) is { } d ? Tournament.Roster.Contains(d) && RivalPanels.HasPortrait(RivalPanels.Of(d)) : PictureEmblem(i) != null);
    public static string PictureName(int i) => PictureDuelist(i)?.Name ?? PictureEmblem(i)?.Name ?? "";
    public static Texture2D? PictureOf(int i) => PictureDuelist(i) is { } d ? RivalPanels.Badge(RivalPanels.Of(d)) : PictureEmblem(i) is { } c ? CardArt.Picture(c) : null;

    public static Texture2D? Avatar => PictureOf(Picture);

    public static double Pace => Speeds[Speed].Pace;

    /// The options as the save file holds them.
    public static SaveData.Options Saved
    {
        get => new() { Name = PlayerName, Picture = Picture, Music = Music, Sound = Sound, Speed = Speed, Responses = Responses, Haptics = Haptics, Quality = Quality, FrameRate = FrameRate, ShowFps = ShowFps, FieldWorlds = FieldWorlds, Fullscreen = Fullscreen, News = News, BanList = DeckRules.LimitGame, Lang = Lang.Code, LastAddress = LastAddress };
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
            News = value.News ?? "";
        }
    }

    /// dev: `--nomusic`, a trailer recording (publish/trailer-3.0/record.py): sounds only, a 1920x1080 window whatever the screen, full 3D quality.
    public static readonly bool Filming = OS.GetCmdlineUserArgs().Contains("--nomusic");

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
        Volume("Music", Filming ? 0 : Music);
        Volume("Sound", Sound);
        if (window && !Filming && !OS.GetCmdlineUserArgs().Contains("--phone"))   // --phone: the phone-shaped preview window (TouchInput.cs)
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
