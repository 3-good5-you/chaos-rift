using System.Reflection;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--attacktap --scenario=target --phone --touchonly` (works with --headless; its own APPDATA): real finger taps on an attack target a Field
/// Spell affects (Yami on Shining Abyss). A tap must hit it whether the finger lifts frames later or within the same slow frame
/// (2026-12-27 Android report: with a Field Spell out, taps on the target sometimes did nothing). `--canvas=1600x720 | 1280x720 | 1152x720`: the screen.
public partial class UiSmoke
{
    async Task AttackTapRun()
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        if (Demo.Arg("canvas").Split('x') is [var cw, var ch]) { var r = GetTree().Root; r.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; r.ContentScaleSize = new Vector2I(int.Parse(cw), int.Parse(ch)); }
        foreach (double held in new[] { 0.15, 0.0, 0.6 })
        {
            await Go("res://ui/field/DuelField.tscn");
            var duel = (DuelField)Scene;
            T Get<T>(string n) => (T)typeof(DuelField).GetField(n, F)!.GetValue(duel)!;
            object? Call(string n, params object[] a) => typeof(DuelField).GetMethod(n, F)!.Invoke(duel, a);
            for (int i = 0; i < 200 && Get<Prompt?>("ask")?.Kind != Ask.Battle; i++) await Wait(0.1);
            await Wait(1);
            var p = Get<Prompt?>("ask")!;
            var o = p.Options.First(x => x.Act == Act.Attack && x.Target != null);
            var views = (System.Collections.IDictionary)typeof(DuelField).GetField("views", F)!.GetValue(duel)!;
            Vector2 At(Card c) { var v = views[c.Uid]!; var root = (Node3D)(v.GetType().GetField("Root")?.GetValue(v) ?? v.GetType().GetProperty("Root")!.GetValue(v))!; return Get<Camera3D>("cam").UnprojectPosition(root.GlobalPosition); }
            async Task Finger(Vector2 at, double hold)
            {
                at = GetTree().Root.GetFinalTransform() * at;
                Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Pressed = true, Position = at });
                if (hold > 0) await Wait(hold);
                Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Pressed = false, Position = at });
                await Wait(0.3);
            }
            await Finger(At(o.Card!), 0.15);
            Check(Get<int>("hovered") == o.Card!.Uid, $"a tap picks the attacker {o.Card.Name}");
            Call("BeginAttack", o.Card.Uid); await Wait(0.4);
            var done = Get<TaskCompletionSource<Command>>("answer");
            if (held == 0.6) { await UnderFinger(duel, o.Card!, o.Target!, At, F); continue; }
            await Finger(At(o.Target!), held);
            Check(done.Task.IsCompleted && p.Options[done.Task.Result.Picks[0]] == o, $"finger down {held} s on {o.Target!.Name}: attacked (attacker still waiting: {Get<int>("attacker") >= 0})");
        }
    }

    /// `--passtap --scenario=respond --phone --touchonly` (headless too, `--canvas=` as above): in a chain prompt a tap on the glowing
    /// card on the table, or a finger already down when the window opens, must not activate it; PASS is a card as big as theirs, on screen, and passes.
    async Task PassTapRun()
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        if (Demo.Arg("canvas").Split('x') is [var cw, var ch]) { var r = GetTree().Root; r.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; r.ContentScaleSize = new Vector2I(int.Parse(cw), int.Parse(ch)); }
        await Go("res://ui/field/DuelField.tscn");
        var duel = (DuelField)Scene;
        T Get<T>(string n) => (T)typeof(DuelField).GetField(n, F)!.GetValue(duel)!;
        void Finger(bool down, Vector2 at) => Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Pressed = down, Position = GetTree().Root.GetFinalTransform() * at });
        async Task TapAt(Vector2 at) { Finger(true, at); await Wait(0.15); Finger(false, at); await Wait(0.3); }
        for (int i = 0; i < 200 && Get<Prompt?>("ask")?.Kind != Ask.Respond; i++) await Wait(0.1);
        await Wait(1);
        var p = Get<Prompt?>("ask")!;
        var done = Get<TaskCompletionSource<Command>>("answer");
        var trap = p.Options.First(o => o.Act != Act.Pass).Card!;
        var v = Get<System.Collections.IDictionary>("views")[trap.Uid]!;
        var root = (Node3D)(v.GetType().GetField("Root")?.GetValue(v) ?? v.GetType().GetProperty("Root")!.GetValue(v))!;
        var on = Get<Camera3D>("cam").UnprojectPosition(root.GlobalPosition);
        var sheet = Get<Panel>("sheet");
        sheet.Position = new Vector2(on.X > sheet.Size.X + 60 ? on.X - sheet.Size.X - 60 : on.X + 60, 10);   // dragged aside: the card is free to tap
        await TapAt(on);
        Check(Get<int>("hovered") == trap.Uid && !done.Task.IsCompleted, $"a tap on {trap.Name} on the table reads it, doesn't activate it");

        var screen = GetViewport().GetVisibleRect();
        Finger(true, new Vector2(5, 300)); await Wait(0.1);   // a finger down while the window opens
        typeof(DuelField).GetMethod("RespondTiles", F)!.Invoke(duel, new object[] { p }); await Wait(0.3);
        sheet = Get<Panel>("sheet");
        var cell = sheet.GetChildren().OfType<Panel>().First();
        var pass = sheet.GetChildren().OfType<Panel>().Last();
        var card = cell.GetGlobalRect(); var area = pass.GetGlobalRect();
        Finger(false, card.GetCenter()); await Wait(0.3);
        Check(!done.Task.IsCompleted, "a finger down before the window opened activates nothing");
        Check(screen.Encloses(sheet.GetGlobalRect()) && area.Size == card.Size && area.Position.X - card.End.X >= 24 && area.Position.Y == card.Position.Y, $"PASS card {area.Size}, {area.Position.X - card.End.X} clear of the card, window {sheet.GetGlobalRect()} on {screen.Size}");
        await TapAt(new Vector2(area.Position.X + 12, area.End.Y - 8));
        Check(done.Task.IsCompleted && p.Options[done.Task.Result.Picks[0]].Act == Act.Pass, "a tap in PASS's corner passes");
    }

    /// What slides in under a finger still on a card must not take its tap: the action tiles (lifting the finger played one) and the
    /// card info drawer when its text scrolls (it swallowed the tap).
    async Task UnderFinger(DuelField duel, Card mine, Card target, Func<Card, Vector2> At, BindingFlags F)
    {
        T Get<T>(string n) => (T)typeof(DuelField).GetField(n, F)!.GetValue(duel)!;
        object? Call(string n, params object[] a) => typeof(DuelField).GetMethod(n, F)!.Invoke(duel, a);
        void Finger(bool down, Vector2 at) => Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Pressed = down, Position = GetTree().Root.GetFinalTransform() * at });
        void Lay(Card c, Loc loc, int zone)
        {
            var v = Get<System.Collections.IDictionary>("views")[c.Uid]!;
            var root = (Node3D)(v.GetType().GetField("Root")?.GetValue(v) ?? v.GetType().GetProperty("Root")!.GetValue(v))!;
            root.Position = (Vector3)Call("Grid3", new DuelField.St(loc, zone, 0, true, false, 0, 0, 0))! with { Y = root.Position.Y };
        }
        async Task Away() { Finger(true, new Vector2(5, 300)); await Wait(0.05); Finger(false, new Vector2(5, 300)); await Wait(0.3); }
        Call("CancelAttack");
        var l = (System.Collections.IList)Get<System.Collections.IDictionary>("acts")[mine.Uid]!; var one = l[0];
        int covered = 0, played = 0, second = 0;
        for (int n = 2; n <= 3; n++)
        {
            while (l.Count < n) l.Add(one);
            for (int z = 0; z < 5; z++)
            {
                await Away(); Lay(mine, Loc.Monster, z);
                var at = At(mine);
                Finger(true, at); await Wait(0.3);
                if (Get<Control?>("touchBar") is not { } bar || !bar.GetGlobalRect().HasPoint(at)) { Finger(false, at); await Wait(0.1); continue; }
                covered++;
                Finger(false, at); await Wait(0.1);
                if (Get<int>("attacker") >= 0 || Get<Control?>("touchBar") == null) { played++; Call("CancelAttack"); continue; }
                var tile = Get<Control>("touchBar").GetGlobalRect().Position + new Vector2(30, 60);   // the next tap on a tile plays it
                Finger(true, tile); await Wait(0.1); Finger(false, tile); await Wait(0.1);
                if (Get<int>("attacker") >= 0) second++;
                Call("CancelAttack");
            }
        }
        Check(played == 0 && second == covered && covered > 0, $"tiles that open under the finger: {covered} spots, {played} played by lifting it, {second} by the next tap");

        await Away(); Call("BeginAttack", mine.Uid); await Wait(0.3);
        foreach (var y in Get<Duel>("D").Cards.Where(k => k.Loc == Loc.Field)) Lay(y, Loc.Spell, 4);   // Yami makes room
        Lay(target, Loc.Field, 0);
        var to = At(target);
        var done = Get<TaskCompletionSource<Command>>("answer");
        if (to.X > Get<Panel>("detail").Size.X) { GD.Print("  the card info never reaches a card on a screen this wide"); return; }
        foreach (bool old in new[] { true, false })   // first as if the info had been open before: it keeps the tap
        {
            await Away();
            Finger(true, to); await Wait(0.5);
            var info = Get<Panel>("detail"); var rich = Get<RichTextLabel>("detailRich");
            info.Size = info.Size with { Y = 690 }; rich.Position = new Vector2(20, 200); rich.Size = new Vector2(340, 460); rich.ScrollActive = true; rich.MouseFilter = Control.MouseFilterEnum.Stop;   // as for a long text (Dragonroid)
            if (old) typeof(DuelField).GetField("infoTouch", F)!.SetValue(duel, -1);
            bool under = rich.GetGlobalRect().HasPoint(to);
            Finger(false, to); await Wait(0.3);
            Check(under && done.Task.IsCompleted != old, old ? "a tap on card info that was open before stays with it" : "a target the scrolling card info slid over: attacked");
        }
    }
}
