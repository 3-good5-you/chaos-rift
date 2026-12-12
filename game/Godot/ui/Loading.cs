using Godot;

namespace PoC.Game.UI;

/// Startup: a plain near-black screen (the same black the boot splash and the menu intro use) while the main menu
/// loads on a thread; the menu then plays the Chaos Rift intro itself (MainMenu.Intro).
public partial class Loading : Control
{
    const string Menu = "res://ui/MainMenu.tscn";
    static PackedScene? duel;

    bool started;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { AnchorRight = 1, AnchorBottom = 1, Color = new Color(0.008f, 0.008f, 0.012f) });
        if (!Updater.HasContent) { ContentBuild(); return; }   // Android first start: the art and audio first
        Begin();
    }

    void Begin()
    {
        started = true;
        Updater.LoadPatch();   // the content pack (Android) and a small update's resources, before the menu loads anything
        ResourceLoader.LoadThreadedRequest(Menu);
        PhoneBuild();   // the gold line (PC too: a cold shader cache kept the PC black for a long while, 2026-12-12)
    }

    public override void _Process(double delta)
    {
        if (!started) return;
        bool warm = MenuBase.WarmShaders(40);   // the duel's shaders, compiled now instead of mid-duel
        if (bar != null) PhoneTick(delta);
        if (hold) return;   // dev: --hold keeps the loading screen up for a shot

        if (!warm || ResourceLoader.LoadThreadedGetStatus(Menu) != ResourceLoader.ThreadLoadStatus.Loaded) return;
        // phone: the duel field's script and statics load here, not on PLAY (~250 ms on a PC, seconds on a phone:
        // phone test 2026-12-10, a 5 s wait between PLAY and rock-paper-scissors). Held so it stays cached.
        if (TouchInput.Phone && duel == null)
        {
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(DuelField).TypeHandle);
            duel = GD.Load<PackedScene>("res://ui/field/DuelField.tscn");
            return;
        }
        SetProcess(false);
        GetTree().ChangeSceneToPacked((PackedScene)ResourceLoader.LoadThreadedGet(Menu));
    }
}
