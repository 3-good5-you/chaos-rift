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
    static readonly Dictionary<string, Texture2D?> cache = new();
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
    // threads and turned into textures on the main thread a few milliseconds' worth per frame, so scrolling stays smooth.
    static readonly System.Collections.Concurrent.ConcurrentQueue<(string path, Image? img, Action<Texture2D> done)> decoded = new();
    static bool pumping;

    public static void SmallAsync(CardData d, Action<Texture2D> done) => Async(d, false, done);

    /// The full scan off the main thread: decoding one 813x1185 JPG + mipmaps took ~20 ms, a hitch on every card shown.
    public static void LargeAsync(CardData d, Action<Texture2D> done) => Async(d, true, done);

    static void Async(CardData d, bool large, Action<Texture2D> done)
    {
        if (files == null) Index();   // built once, here on the main thread, before workers read it
        var p = large && Exists(Hd(d)) ? Hd(d) : SmallPath(d);
        if (p == null) { done(Back); return; }
        if (cache.TryGetValue(p, out var hit)) { done(hit ?? Back); return; }
        if (!pumping) { pumping = true; ((SceneTree)Godot.Engine.GetMainLoop()).ProcessFrame += Pump; }
        Task.Run(() =>
        {
            Image? img = null;
            try { img = Image.LoadFromFile(p); img.GenerateMipmaps(); }
            catch (Exception) { img = null; }
            decoded.Enqueue((p, img, done));
        });
    }

    static void Pump()
    {
        ulong start = Time.GetTicksUsec();
        while (Time.GetTicksUsec() - start < 4000 && decoded.TryDequeue(out var job))
        {
            if (job.img == null) { job.done(Back); continue; }
            if (!cache.TryGetValue(job.path, out var t) || t == null) t = Keep(job.path, job.img);
            else job.img.Dispose();   // decoded twice (two requests in flight): the cached texture wins, this copy goes
            job.done(t);
        }
    }

    public static Texture2D Large(CardData d) => Load(Hd(d)) ?? Small(d);

    /// The 400px copy (decoding 1000 full scans for a grid would be slow and heavy); the full scan if there is none.
    static string SmallOf(CardData d) => Scan("small", d.Idx) is var s && Exists(s) ? s : Hd(d);

    static readonly Dictionary<int, Texture2D> pictures = new();

    /// The picture window of the card (square crop), for deck covers and profile pictures. A real texture
    /// (not an atlas) so shaders that round it see 0..1 UVs.
    public static Texture2D Picture(CardData d)
    {
        if (pictures.TryGetValue(d.Idx, out var cached)) return cached;
        var t = Large(d);
        float w = t.GetWidth(), h = t.GetHeight();
        // HD scans carry a wider border than the 200x290 game pictures.
        var r = w > 400 ? new Rect2(w * 0.08f, h * 0.155f, w * 0.845f, w * 0.845f) : new Rect2(w * 0.13f, h * 0.2f, w * 0.74f, w * 0.74f);
        var img = t.GetImage().GetRegion(new Rect2I((Vector2I)r.Position, (Vector2I)r.Size));
        img.GenerateMipmaps();
        return pictures[d.Idx] = ImageTexture.CreateFromImage(img);
    }

    static Texture2D? Load(string path)
    {
        if (cache.TryGetValue(path, out var t)) return t;
        if (!Exists(path)) return cache[path] = null;
        var img = Image.LoadFromFile(path);
        img.GenerateMipmaps();
        return Keep(path, img);
    }

    // Every picture is an uncompressed texture (an HD scan with mipmaps is ~5 MB). Kept forever, a phone ran out of
    // memory after 1-2 duels (Reno 14, 2.6.4: +170 MB of textures per duel in a PC soak). Over budget, the cache lets go
    // of the pictures nothing shows any more (its own reference is their last one); pictures on screen are never
    // dropped. The first cut dropped everything, on-screen cards too: they decoded again on the main thread and the
    // phone hitched (2.6.4 test build).
    static readonly long Budget = (OS.HasFeature("mobile") ? 160L : 600L) << 20;
    static long bytes;

    static long Size(Texture2D t) => (long)t.GetWidth() * t.GetHeight() * 4 * 4 / 3;

    static Texture2D Keep(string path, Image img)
    {
        var t = ImageTexture.CreateFromImage(img);
        img.Dispose();   // the pixels are in the texture: the decoded copy (an HD scan with mipmaps ~5 MB) goes now, not at a .NET GC
        bytes += Size(t);
        if (bytes > Budget) Trim();
        return cache[path] = t;
    }

    static void Trim()
    {
        foreach (var (k, t) in cache.ToList())
            if (t != null && t.GetReferenceCount() <= 1) { cache.Remove(k); bytes -= Size(t); }
        foreach (var (k, t) in pictures.ToList())
            if (t.GetReferenceCount() <= 1) pictures.Remove(k);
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
