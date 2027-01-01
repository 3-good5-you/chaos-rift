using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

// `-- --film`: the trailer's screens move by themselves (publish/trailer-3.0/record.py). Never on in the game.
static class Film
{
    public static bool On => OS.GetCmdlineUserArgs().Contains("--film");

    /// `--hand=exodia`: all five pieces in your opening hand.
    public static void Hand(PoC.Engine.DuelSetup setup, int me)
    {
        if (Demo.Arg("hand") != "exodia") return;
        setup.Shuffle = false;
        setup.Main[me].InsertRange(0, Duel.Exodia.Select(n => CardDb.Shared.Named(n).Idx));
    }

    /// Runs `step` 0, 1, 2... every `gap` seconds from `at`, `count` times. A tween of the screen's own: it ends when the screen does.
    public static void Run(Node n, double at, double gap, int count, Action<int> step)
    {
        var tw = n.CreateTween();
        tw.TweenInterval(at);
        for (int i = 0; i < count; i++) { int k = i; tw.TweenCallback(Callable.From(() => step(k))); tw.TweenInterval(gap); }
    }
}

/// `--cue=1.2:move:50:40,1.6:click:50:40,2:key:Down,2.5:wheel:20:50:-3,3:go:Gauntlet`: a hand that uses the screens for the trailer. Times are movie seconds,
/// places percent of the screen. It runs on the tree's frames, so one take can go through several screens. Started by TouchInput, films only (--nomusic).
static class FilmHand
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    /// A recording takes the keyboard when its window opens: back to the window you were in (record.py passes it).
    public static void GiveBackFocus()
    {
        if (OS.GetName() == "Windows" && long.TryParse(OS.GetEnvironment("FILM_FOCUS"), out var w) && w != 0) SetForegroundWindow((IntPtr)w);
    }

    static bool on;
    static readonly Queue<(double At, string[] Do)> cues = new();
    static double t; static Vector2 at = new(-50, -50);

    public static void Start()
    {
        if (on || Demo.Arg("cue") is not { Length: > 0 } all || Godot.Engine.GetMainLoop() is not SceneTree tree) return;
        on = true;
        foreach (var c in all.Split(',')) { var w = c.Split(':'); cues.Enqueue((Num(w[0]), w[1..])); }
        tree.ProcessFrame += () => Step(tree);
    }
    static double Num(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    static void Step(SceneTree tree)
    {
        t += tree.Root.GetProcessDeltaTime();
        while (cues.Count > 0 && cues.Peek().At <= t)
        {
            var w = cues.Dequeue().Do; var vp = tree.Root; var size = vp.GetVisibleRect().Size;
            if (w.Length > 2) at = new Vector2((float)Num(w[1]), (float)Num(w[2])) / 100 * size;
            void Mouse(MouseButton b, bool down) => vp.PushInput(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down && b == MouseButton.Left ? MouseButtonMask.Left : 0 }, true);
            if (w.Length > 2) vp.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
            switch (w[0])
            {
                case "click": Mouse(MouseButton.Left, true); Mouse(MouseButton.Left, false); break;
                case "wheel": for (int i = 0, n = (int)Num(w[3]); i < Math.Abs(n); i++) { Mouse(n > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true); Mouse(n > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, false); } break;
                case "key": foreach (var down in new[] { true, false }) vp.PushInput(new InputEventKey { Keycode = Enum.Parse<Key>(w[1]), PhysicalKeycode = Enum.Parse<Key>(w[1]), Pressed = down }, true); break;
                case "go": Transition.Go(tree.CurrentScene, $"res://ui/{w[1]}.tscn"); break;
            }
        }
    }
}

public partial class CardList
{
    static readonly string[] Stars = { "Dark Magician", "Blue-Eyes White Dragon", "Red-Eyes B. Dragon", "Dark Magician Girl", "Judgment Dragon", "Elemental HERO Neos", "Exodia the Forbidden One", "Jinzo", "Dark Armed Dragon", "Cyber Dragon", "Summoned Skull", "Great Shogun Shien" };

    void FilmCards()
    {
        Achievements.Quiet(P, Session.Decks.Count);
        Detail(Db.Named(Stars[0]));
        Film.Run(this, 1, 0.5, 15, i => { browser!.Page = 7 * (i + 1); browser.BuildGrid(); Detail(Db.Named(Stars[(i + 1) % Stars.Length])); });
    }

    void FilmItems(List<Shop.Item> all, Shop.Cosmetic kind)
    {
        Achievements.Quiet(P, Session.Decks.Count);
        // dearest first: the picture ones before the plain colours
        var best = all.OrderByDescending(it => it.Price < 0 ? 3400 : it.Price).ToList();
        Preview(best[0], kind);
        Film.Run(this, 1, 0.5, 15, i => { Preview(best[(i + 1) % best.Count], kind); });
    }
}

public partial class DeckBuilder
{
    /// The deck fills up, a card at a time.
    void FilmDeck()
    {
        var all = deck.Main.ToList();
        deck.Main.Clear(); Changed();
        Film.Run(this, 1, 0.06, all.Count, i => { deck.Main.Add(all[i]); Changed(); if (i % 6 == 0) ShowCard(Db.ByIdx[all[i]]); });
    }
}
