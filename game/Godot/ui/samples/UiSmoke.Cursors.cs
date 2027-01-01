using System.Reflection;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--cursors`: the mouse pointer (Cursors.cs). In real duels, at every question: a card with the no-entry pointer must do
/// nothing when clicked, one with the clickable pointer must do something. With `--shots=` the three pictures are saved.
public partial class UiSmoke
{
    async Task CursorsRun()
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var set = ((Input.CursorShape Shape, string Svg)[])typeof(Cursors).GetField("Set", F)!.GetValue(null)!;
        foreach (var (shape, svg) in set)
            foreach (float k in new[] { 1f, 2f })
            {
                var img = new Image();
                Check(img.LoadSvgFromString(svg, k) == Error.Ok && img.GetWidth() == (int)(32 * k) && img.GetPixel(img.GetWidth() / 3, img.GetWidth() / 3).A > 0.9f, $"{shape} draws at {32 * k} px");
                if (shots != null) img.SavePng($"{shots}/{shape}_{32 * k}.png");
            }

        bool window = DisplayServer.GetName() != "headless";
        var vp = GetViewport();
        async Task<Input.CursorShape> At(Vector2 p) { vp.PushInput(new InputEventMouseMotion { Position = p, GlobalPosition = p }, true); await Wait(0.1); return (Input.CursorShape)(int)DisplayServer.CursorGetShape(); }
        await Go("res://ui/DuelModes.tscn"); await Wait(1);
        var item = Find("CHALLENGES")!;
        Check(item.MouseDefaultCursorShape == Control.CursorShape.PointingHand, "a mode is clickable");
        if (window)
        {
            Check(await At(item.GetGlobalRect().GetCenter()) == Input.CursorShape.PointingHand, "over a mode the pointer changes");
            Check(await At(new Vector2(4, 4)) == Input.CursorShape.Arrow, "off it the arrow is back");
        }

        var rng = new Random(5);
        int no = 0, yes = 0, target = 0, picks = 0, wrong = 0;
        foreach (var z in Puzzles.All.Skip(8).Take(4))
        {
            Session.Puzzle = z; Session.Mode = GameMode.Challenges;
            await Go("res://ui/field/DuelField.tscn");
            var duel = (DuelField)Scene;
            T Get<T>(string n) => (T)typeof(DuelField).GetField(n, F)!.GetValue(duel)!;
            object? Call(string n, params object[] a) => typeof(DuelField).GetMethod(n, F)!.Invoke(duel, a);
            string State() => $"{Get<TaskCompletionSource<Command>?>("answer")?.Task.IsCompleted} {Get<int>("attacker")} {string.Join(",", Get<List<int>>("picked"))} {Get<Panel?>("sheet")?.GetInstanceId()}";
            for (int step = 0; step < 150 && IsInstanceValid(duel) && Scene == duel && !(Get<Duel>("D")?.Over ?? false); step++)
            {
                await Wait(0.15);
                if (!IsInstanceValid(duel) || Scene != duel) break;
                if (Get<Prompt?>("ask") is not { } p || Get<TaskCompletionSource<Command>?>("answer") is not { Task.IsCompleted: false }) continue;
                var uids = ((System.Collections.IDictionary)typeof(DuelField).GetField("views", F)!.GetValue(duel)!).Keys.Cast<int>().ToList();
                var shape = uids.ToDictionary(u => u, u => (Input.CursorShape)Call("CardCursor", u)!);
                foreach (var u in uids.Where(u => shape[u] != Input.CursorShape.PointingHand))
                {
                    var was = State(); Call("CardLeft", u);
                    if (State() != was) { wrong++; GD.Print($"  {p.Kind}: {shape[u]} but the click did something: {was} -> {State()}"); }
                    if (shape[u] == Input.CursorShape.Forbidden) { no++; if (p.Kind == Ask.Pick) picks++; if (Get<int>("attacker") >= 0) target++; }
                }
                var can = uids.Where(u => shape[u] == Input.CursorShape.PointingHand).ToList();
                var chips = Get<List<System.Action>>("sheetChips");
                if (can.Count > 0 && rng.Next(3) != 0)
                {
                    var was = State(); Call("CardLeft", can[rng.Next(can.Count)]); yes++;
                    if (State() == was) { wrong++; GD.Print($"  {p.Kind}: clickable but nothing happened"); }
                }
                else if (chips.Count > 0) chips[rng.Next(chips.Count)]();
                else if (p.Kind is Ask.Main or Ask.Battle) Call("PhaseLeft");
            }
            Session.Puzzle = null;
        }
        Check(wrong == 0, $"the pointer over a card tells what a click does ({no} can't, of them {target} attack targets and {picks} picks; {yes} clicked)");
        Check(no > 50 && yes > 20 && target > 0 && picks > 0, "every kind of case came up");
    }
}
