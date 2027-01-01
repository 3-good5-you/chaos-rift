using System.Text.RegularExpressions;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Card pictures: HD scans (`res://cards/hd/<idx>.jpg`, 813x1185 from YGOPRODeck) everywhere; Small is a 400px copy
/// (`res://cards/small/`) for the field, hand and grids. The 200x290 game BMPs (remake/, dev only) when no scan exists.
// ponytail: the scans are kept as plain files (importer "keep": no 1,100-texture import step) and ship inside the
// game's pack, so builds read them the same way the editor does. Not in git (game/Godot/cards/ is ignored).
public static class CardArt
{
    const string Cards = "res://cards";
    static readonly string Remake = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../../remake";   // dev machines only
    static bool Exists(string p) => p.StartsWith("res://") ? Godot.FileAccess.FileExists(p) : File.Exists(p);
    static Dictionary<int, string>? files;
    static Texture2D? back;

    public static Texture2D Back => back ??= GD.Load<Texture2D>("res://assets/title/card_back.bmp");

    static string Hd(CardData d) => Scan("hd", d.Idx);

    /// The Android content pack (pck_shrink.py) carries the scans as .webp; PC builds and older packs as .jpg.
    static string Scan(string dir, int idx) => Exists($"{Cards}/{dir}/{idx}.webp") ? $"{Cards}/{dir}/{idx}.webp" : $"{Cards}/{dir}/{idx}.jpg";

    public static Texture2D Small(CardData d) => SmallPath(d) is { } p ? Load(p) ?? Back : Back;

    static string? SmallPath(CardData d)
    {
        if (Exists(Hd(d))) return SmallOf(d);
        if (files == null) Index();
        return files!.TryGetValue(d.Idx, out var f) ? f : null;
    }

    // Grids (Card List, Deck Builder) ask for hundreds of pictures while scrolling: the files are decoded on worker
    // threads and turned into textures on the main thread a few milliseconds' worth per frame (Late), so scrolling stays smooth.

    /// `wanted`: asked on the worker before it decodes; a list flicked past a card no longer needs its picture.
    public static void SmallAsync(CardData d, Action<Texture2D> done, Func<bool>? wanted = null) => Async(d, false, done, wanted);

    /// The small picture if it is already in memory (or being made for a screen that is opening), else null.
    public static Texture2D? SmallReady(CardData d) => Late.Opening ? Small(d) : SmallPath(d) is not { } p ? Back : Look(p, out var t, true) ? t : null;

    /// The full scan off the main thread: decoding one 813x1185 JPG + mipmaps took ~20 ms, a hitch on every card shown.
    public static void LargeAsync(CardData d, Action<Texture2D> done, Func<bool>? wanted = null) => Async(d, true, done, wanted);

    static void Async(CardData d, bool large, Action<Texture2D> done, Func<bool>? wanted = null)
    {
        if (files == null) Index();   // built once, here on the main thread, before workers read it
        var p = large && Exists(Hd(d)) ? Hd(d) : SmallPath(d);
        if (p == null) { done(Back); return; }
        if (Look(p, out var hit, wanted != null)) { done(hit ?? Back); return; }
        Late.Make(() => Read(p), img =>
        {
            if (img == null) { done(Back); return; }
            if (!Look(p, out var t, wanted != null) || t == null) t = Keep(p, ImageTexture.CreateFromImage(img), wanted != null);   // else decoded twice (two requests in flight): the kept texture wins
            img.Dispose();
            done(t!);
        }, wanted);
    }

    static Image Read(string path) { var img = Image.LoadFromFile(path); img.GenerateMipmaps(); return img; }

    public static Texture2D Large(CardData d) => Load(Hd(d)) ?? Small(d);

    /// The 400px copy (decoding 1000 full scans for a grid would be slow and heavy); the full scan if there is none.
    static string SmallOf(CardData d) => Scan("small", d.Idx) is var s && Exists(s) ? s : Hd(d);

    /// The picture window of the card (square crop), for deck covers and profile pictures. A real texture
    /// (not an atlas) so shaders that round it see 0..1 UVs.
    /// `small`: cut from the 400px copy, for a medal or a thumb.
    public static Texture2D Picture(CardData d, bool small = false)
    {
        if ((Exists(Hd(d)) ? Hd(d) : SmallPath(d)) is not { } path || !Exists(path)) return Back;
        if (small &= Exists(Hd(d))) path = SmallOf(d);
        return Shared((small ? "crop400:" : "crop:") + d.Idx, () =>
        {
            using var t = Image.LoadFromFile(path);
            float w = t.GetWidth(), h = t.GetHeight();
            // HD scans carry a wider border than the 200x290 game pictures.
            var r = w >= 400 ? new Rect2(w * 0.08f, h * 0.155f, w * 0.845f, w * 0.845f) : new Rect2(w * 0.13f, h * 0.2f, w * 0.74f, w * 0.74f);
            var img = t.GetRegion(new Rect2I((Vector2I)r.Position, (Vector2I)r.Size));
            img.GenerateMipmaps();
            return img;
        });
    }

    /// A plain picture file (importer "keep"); null if there is none.
    public static Texture2D? Load(string path) => Look(path, out var t) ? t : Exists(path) ? Shared(path, () => Read(path)) : Keep(path, null);

    // Every picture is an uncompressed texture (an HD scan with mipmaps is ~5 MB): cards, their crops, card backs, playmats
    // and frames all live here. Kept forever, a phone ran out of memory after 1-2 duels (Reno 14, 2.6.4: +170 MB per duel in
    // a PC soak). Over budget, the pictures nothing has shown or asked for in `Grace` ms go, the longest unused first;
    // what is on screen never does (2.6.4 test build dropped that too, and the phone hitched).
    // They are disposed, not only forgotten: a forgotten texture stays in memory until a full .NET collection, which a phone
    // did not reach (Galaxy A54, 2026-12-24: 2.6 GB after looking at 100 cards; then 1.5 GB freed in one frame, a 2 s freeze).
    // So a picture held longer than Grace needs the engine to hold it too: a node, a material, a Godot array (DuelField.backs).
    sealed class Kept { public Texture2D? Tex; public long Size; public ulong Idle; public bool Passing; }   // Idle: since when nothing shows it (0 = shown or just asked for). Passing: only lists asked for it
    static readonly Dictionary<string, Kept> cache = new();
    static readonly long Budget = (OS.HasFeature("mobile") ? 160L : 600L) << 20;
    const ulong Grace = 4000;
    // Phone menus keep what is on screen and about one screenful more (2026-12-26: 142 of 159 MB were cards scrolled away). A duel and
    // the preparing before it (rock-paper-scissors: the duel scene too) keep the whole budget: both decks' pictures wait there unseen.
    const long Spare = 16L << 20; const ulong PassingGrace = 800;
    static bool Browsing => OS.HasFeature("mobile") && ((SceneTree)Godot.Engine.GetMainLoop()).CurrentScene is MenuBase and not DuelField;
    static ulong swept;

    static bool Look(string key, out Texture2D? t, bool passing = false)
    {
        t = null;
        if (!cache.TryGetValue(key, out var k)) return false;
        k.Idle = 0; k.Passing &= passing; t = k.Tex;
        return true;
    }

    /// The picture kept under `key`; `make` makes it the first time (Late.Texture).
    public static Texture2D Shared(string key, Func<Image> make) => Look(key, out var t) ? t! : Keep(key, Late.Texture(make))!;

    static Texture2D? Keep(string key, Texture2D? t, bool passing = false)
    {
        if (swept == 0) { swept = 1; ((SceneTree)Godot.Engine.GetMainLoop()).ProcessFrame += Sweep; }
        cache[key] = new Kept { Tex = t, Passing = passing };
        return t;
    }

    /// Ten times a second, a few pictures at a time: many freed in one frame is a hitch of its own.
    static void Sweep()
    {
        ulong now = Time.GetTicksMsec();
        if (now - swept < 100) return;
        swept = now;
        long total = 0, unseen = 0;
        foreach (var k in cache.Values)
        {
            if (k.Tex == null) continue;
            if (k.Size == 0) k.Size = (long)k.Tex.GetWidth() * k.Tex.GetHeight() * 4 * 4 / 3;   // 0 while a worker still makes it
            total += k.Size;
            if (k.Tex.GetReferenceCount() > 1) k.Idle = 0; else if (k.Idle == 0) k.Idle = now;   // 1 = only this list
            if (k.Idle > 0) unseen += k.Size;
        }
        long over = Math.Max(total - Budget, Browsing ? unseen - Spare : 0);
        if (over <= 0) return;
        foreach (var (key, k) in cache.Where(c => c.Value is { Size: > 0, Idle: > 0 } k && now - k.Idle >= (k.Passing ? PassingGrace : Grace)).OrderBy(c => c.Value.Idle).Take(12).ToList())
        {
            cache.Remove(key); k.Tex!.Dispose();
            if ((over -= k.Size) <= 0) break;
        }
    }

    static void Index()
    {
        files = new();
        var head = new Regex(@"^//\s*(\d{4}):\[");
        foreach (var game in new[] { "yugi", "kaiba", "joey" })
        {
            var dir = $"{Remake}/extracted/{game}/card";
            if (!Directory.Exists(dir)) continue;
            var have = Directory.GetFiles(dir).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var lines = File.ReadAllLines($"{dir}/list_card.txt");
            for (int i = 0; i + 1 < lines.Length; i++)
            {
                var m = head.Match(lines[i]);
                if (!m.Success) continue;
                int idx = int.Parse(m.Groups[1].Value);
                var f = lines[i + 1].Trim();
                if (!files.ContainsKey(idx) && have.Contains(f) && !f.Equals("card_ura.bmp", StringComparison.OrdinalIgnoreCase)) files[idx] = $"{dir}/{f}";
            }
        }
    }
}
