using Godot;

namespace PoC.Game.UI;

/// Pictures a menu screen needs while it opens (2026-12-23: up to 63 of them, read, cut and scaled one after another in one
/// frame, froze the game for up to 0.6 s on a PC). While `Opening`, the texture is handed out empty and worker threads make
/// the pictures side by side; Transition keeps the old screen up until none is missing. Otherwise they are made on the spot.
public static class Late
{
    public static bool Opening;   // MenuBase, round a menu's Build (main thread)
    static int left;              // main thread

    /// Runs `build` with its pictures made on workers: each appears when it is ready.
    public static void While(Action build) { bool was = Opening; Opening = true; try { build(); } finally { Opening = was; } }

    public static bool Busy => left > 0;

    // Every picture made on a worker, a few at a time: on a phone a deck's 60 pictures (2026-12-24, rock-paper-scissors) or
    // the 41 card backs decoding on every core at once left nothing for the drawing.
    static readonly System.Threading.SemaphoreSlim workers = new(OS.HasFeature("mobile") ? Math.Clamp(System.Environment.ProcessorCount / 2 - 1, 1, 3) : System.Environment.ProcessorCount);
    static readonly System.Collections.Concurrent.ConcurrentQueue<(Image? img, Action<Image?> use, Func<bool>? wanted)> made = new();
    // Decoded pictures waiting for the main thread. Without a limit a slow phone fell ever further behind while the card list was
    // scrolled: 400 MB on a Galaxy A05s (killed by Android, 2026-12-26), 5.5 GB on a PC slowed down to its speed.
    static readonly System.Threading.SemaphoreSlim room = new(8);
    static bool pumping;

    /// `make` on a worker, then `use` on the main thread, a few pictures a frame (null: it could not be made). `wanted`:
    /// asked on the worker first and again before `use`; false = the picture is dropped.
    public static void Make(Func<Image> make, Action<Image?> use, Func<bool>? wanted = null)
    {
        if (!pumping) { pumping = true; ((SceneTree)Godot.Engine.GetMainLoop()).ProcessFrame += Pump; }
        Task.Run(async () =>
        {
            Image? img = null;
            await room.WaitAsync();   // given back by Pump, or here when there is nothing to send
            await workers.WaitAsync();
            try
            {
                if (wanted?.Invoke() == false) { room.Release(); return; }
                img = make();
                if (img.GetFormat() == Image.Format.Rgb8) img.Convert(Image.Format.Rgba8);   // the upload would convert it, on the main thread
            }
            catch (Exception e) { GD.PushError($"picture: {e.Message}"); }
            finally { workers.Release(); }
            made.Enqueue((img, use, wanted));
        });
    }

    static void Pump()
    {
        ulong start = Time.GetTicksUsec(); long sent = 0;   // 4 MB: one full card scan, or three small ones
        while (sent < 4 << 20 && Time.GetTicksUsec() - start < 4000 && made.TryDequeue(out var j))
        {
            room.Release();
            if (j.wanted?.Invoke() == false) { j.img?.Dispose(); continue; }   // scrolled away meanwhile
            if (j.img != null) sent += (long)j.img.GetWidth() * j.img.GetHeight() * 4 * 4 / 3;
            j.use(j.img);
        }
    }

    /// `make` runs on a worker while Opening: files, images and GD.Load only, none of our caches.
    public static ImageTexture Texture(Func<Image> make)
    {
        var t = new ImageTexture();
        void Fill(Image? img) { if (img == null) return; if (GodotObject.IsInstanceValid(t)) t.SetImage(img); img.Dispose(); }   // the pixels are in the texture: the decoded copy goes now, not at a .NET GC
        if (!Opening) { Fill(make()); return t; }
        left++;
        Make(make, img => { left--; Fill(img); });
        return t;
    }
}
