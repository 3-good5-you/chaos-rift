using Godot;

namespace PoC.Game.UI;

/// Startup: near-black (the same black the boot splash and the menu intro use) with the logo (Loading.Phone.cs) while
/// the main menu loads on a thread; the menu then plays the Chaos Rift intro itself (MainMenu.Intro).
public partial class Loading : Control
{
    const string Menu = "res://ui/MainMenu.tscn";
    const string Duel = "res://ui/field/DuelField.tscn";
    static PackedScene? duel;

    bool started, madeMaterials;
    // First start after an install, a game update or a system update: the 3D shaders and effects are compiled here too, not behind the
    // menus and the first duel, where it stuttered for minutes (Galaxy S23, 2026-12-31). The note lies in Godot's shader cache, so it
    // goes when that goes. A new graphics driver without a system update isn't noticed: then it is prepared in the menus, as before.
    const string Note = "user://shader_cache/prepared.txt";
    const double Longest = 120;   // seconds; whatever is left then follows in the menus, and the next start goes on with it
    static string Setup => $"{Updater.Current}|{RenderingServer.GetVideoAdapterName()} {RenderingServer.GetVideoAdapterApiVersion()}|{OS.GetVersion()}";
    /// The loading screen is preparing everything: nothing else runs, so no rests between two shaders.
    public static bool Preparing { get; private set; }
    double prepared; int solid; Task? rehearsal;
    long drain = -1;   // a task in Godot's own worker queue, behind all the shaders; -2: they are through

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        // The first Vulkan drivers for Adreno 6xx phones refuse every lit 3D shader ("the number of ubo/ssbo exceeds limit"): no table, no
        // cards, only sound (Pixel 3 with Android 9, driver 1.1.66, 2026-12-28). The game starts again in OpenGL, which draws all of it.
        // Never a second time: OpenGL has no RenderingDevice, and a start that asked for it in vain still has the word behind the
        // "--" (the engine keeps its own arguments to itself).
        if (OS.HasFeature("android") && RenderingServer.GetRenderingDevice() != null && OldAdreno(RenderingServer.GetVideoAdapterName(), RenderingServer.GetVideoAdapterApiVersion())
            && !OS.GetCmdlineUserArgs().Contains("gl_compatibility") && OS.CreateInstance(new[] { "--rendering-method", "gl_compatibility", "--rendering-driver", "opengl3", "--", "gl_compatibility" }) != -1) { GetTree().CreateTimer(8).Timeout += Open; return; }   // still here after 8 s: on as it was
        Open();
    }

    void Open()
    {
        AddChild(new ColorRect { AnchorRight = 1, AnchorBottom = 1, Color = new Color(0.008f, 0.008f, 0.012f) });
        if (!Updater.HasContent || devContent != null) { ContentBuild(); return; }   // Android first start: the art and audio first
        Begin();
    }

    static bool OldAdreno(string chip, string api) => chip.Contains("Adreno") && System.Version.TryParse(api, out var v) && v < new System.Version(1, 1, 100);

    void Begin()
    {
        started = true;
        Updater.LoadPatch();   // the content pack (Android) and a small update's resources, before the menu loads anything
        ResourceLoader.LoadThreadedRequest(Menu);
        Preparing = !hold && RenderingServer.GetRenderingDevice() != null && (!Godot.FileAccess.FileExists(Note) || Godot.FileAccess.GetFileAsString(Note) != Setup);   // OpenGL compiles as it draws, never ahead
        PhoneBuild();   // PC too: a cold shader cache kept the PC black for a long while, 2026-12-12
    }

    public override void _Process(double delta)
    {
        if (cRift != null) ContentTick(delta);
        if (!started) return;
        bool warm = MenuBase.WarmShaders(40, flat: true);   // compiled now instead of mid-duel; the 3D ones follow in the menus (MenuBase)
        if (bar != null) PhoneTick(delta);
        if (leaving || slow > 0) return;
        if (hold) return;   // dev: --hold keeps the loading screen up for a shot

        // The shaders go on compiling on Godot's workers after WarmShaders. The effects' materials then waited for all of them
        // in one frame: the screen stood still for 2.4 s on a PC (2026-12-24). It keeps moving until the queue is through.
        if (!warm) return;
        if (drain == -1) drain = WorkerThreadPool.AddTask(Callable.From(() => { }), highPriority: true);
        if (drain >= 0)
        {
            if (!WorkerThreadPool.IsTaskCompleted(drain)) return;
            WorkerThreadPool.WaitForTaskCompletion(drain);   // Godot forgets the task
            drain = -2;
            return;
        }
        // one thing a frame from here on: the bar keeps moving (2026-12-25)
        if (!madeMaterials)
        {
            if (DuelField.WarmMaterial()) return;
            madeMaterials = true; solid = Math.Max(1, MenuBase.WarmLeft); _ = DuelField.WarmFx();   // goes on in the menus, unless this is a first start
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(DuelField).TypeHandle);
            ResourceLoader.LoadThreadedRequest(Duel);
            return;
        }
        if (Preparing)
        {
            MenuBase.PrepareStep(); prepared += delta;
            bool all = MenuBase.Prepared && (rehearsal ??= DuelField.Rehearse(this)).IsCompleted;
            if (!all && (prepared < Longest || rehearsal is { IsCompleted: false })) return;
            Preparing = false;
            GD.Print($"[first start] {(all ? "all prepared" : "not finished")} after {prepared:0.0} s more on the loading screen, {Time.GetTicksMsec() / 1000.0:0.0} s after the start");
            if (all) { DirAccess.MakeDirRecursiveAbsolute(Note.GetBaseDir()); using var f = Godot.FileAccess.Open(Note, Godot.FileAccess.ModeFlags.Write); f?.StoreString(Setup); }
        }
        if (!RiftMenu.Painted(Menu)) return;   // its sky, read beside it: the intro starts without a hitch
        if (ResourceLoader.LoadThreadedGetStatus(Menu) != ResourceLoader.ThreadLoadStatus.Loaded) return;
        // the duel field's script and statics load here, not on PLAY (~250 ms on a PC, seconds on a phone:
        // phone test 2026-12-10, a 5 s wait between PLAY and rock-paper-scissors). Held so it stays cached.
        if (duel == null)
        {
            var st = ResourceLoader.LoadThreadedGetStatus(Duel);
            if (st == ResourceLoader.ThreadLoadStatus.InProgress) return;
            duel = st == ResourceLoader.ThreadLoadStatus.Loaded ? (PackedScene)ResourceLoader.LoadThreadedGet(Duel) : GD.Load<PackedScene>(Duel);
            return;
        }
        var menu = (PackedScene)ResourceLoader.LoadThreadedGet(Menu);
        Leave(() =>
        {
            // not ChangeSceneToPacked: it leaves one empty (grey) frame between the two, seen as a flash under the logo
            SetProcess(false);
            var (tree, next) = (GetTree(), menu.Instantiate());
            tree.Root.AddChild(next);
            tree.CurrentScene = next;
            QueueFree();
        });
    }
}
