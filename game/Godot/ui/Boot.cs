using System.Runtime.CompilerServices;
using PoC.Engine;

namespace PoC.Game.UI;

/// Runs once when the game's code loads, before any scene (the labs start straight in DuelField, not Loading).
static class Boot
{
    // The 3.0 cards: editor runs (labs, sandbox) only; exported builds (--export-release) are the released game without them.
    // No Godot API here: the module initializer runs before Godot's interop is up (OS.IsDebugBuild() crashed the release
    // exe at launch). The build configuration says it instead: DEBUG = editor runs and debug exports, not ExportRelease.
    [ModuleInitializer]
    internal static void Init()
    {
#if !DEBUG
        CardDb.WithExpansion = false;
#endif
    }
}
