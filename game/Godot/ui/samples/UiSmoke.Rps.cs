using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--rps [--part=first|second|rivalfirst|rivalsecond|draws] [--phone] [--wide] [--lang=es] [--rival=N] [--shots=dir]` (works with --headless; each run
/// its own APPDATA): ROCK PAPER SCISSORS with real presses, a duel for each way it can end: a draw, then you win and go first; you win and go
/// second; the rival wins and goes first, or second; five draws. Texts, the centre line, and who the duel really starts with.
public partial class UiSmoke
{
    async Task RpsRun()
    {
        Shape(); await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close();
        bool ph = TouchInput.Phone; var view = GetViewport().GetVisibleRect().Size; string part = Demo.Arg("part"); GD.Print($"screen {view}, {Lang.Code}");
        var rig = (Queue<int>)typeof(DuelField).GetField("rigged", Inner | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        // the rival's signs, then what it takes; your signs; your pick (0 first, 1 second); who starts
        foreach (var (name, rival, you, pick, first) in new[] {
            ("first", new[] { 1, 0 }, new[] { 1, 1 }, 0, true), ("second", new[] { 1 }, new[] { 2 }, 1, false),
            ("rivalfirst", new[] { 0, 0 }, new[] { 2 }, -1, false), ("rivalsecond", new[] { 2, 1 }, new[] { 1 }, -1, true), ("draws", new[] { 0, 1, 2, 0, 1 }, new[] { 0, 1, 2, 0, 1 }, 0, true) })
        {
            if (part != "" && part != name) continue;
            Session.ClearMode(); Session.Tour = null; Session.RollPicks(); Session.Selected = int.TryParse(Demo.Arg("rival"), out int rv) ? rv : 1; Session.Match = false; Session.MatchDeck = null; Session.Watch = null; Session.Playing ??= Session.Decks.FirstOrDefault();
            rig.Clear(); foreach (int k in rival) rig.Enqueue(k);
            Session.YouFirst = !first; Session.RpsCall = true; string tail = $"_{name}{(ph ? "_phone" : "")}_{Lang.Code}"; int shot = 0;
            ulong t0 = Time.GetTicksMsec(); GetTree().ChangeSceneToFile("res://ui/field/DuelField.tscn"); await Until(() => Scene is DuelField && Medals().Count == 3); GD.Print($"open after {Time.GetTicksMsec() - t0} ms");
            async Task Look(string what)
            {
                Texts($"{name}, {what}", 1, Sheet_());
                foreach (var l in Seen()) if (!RpsNamed(l)) Check(Math.Abs(l.GetGlobalRect().GetCenter().X - view.X / 2) < 1.5f, $"{name}, {what}: '{l.Text}' on the centre line");
                await Shot($"rps_{++shot}_{what}{tail}");
            }
            for (int r = 0; r < you.Length; r++)
            {
                await Until(() => Medals().Count == 3); await Wait(0.8); var m = Medals();
                Check(Math.Abs(m[1].X - view.X / 2) < 1 && Math.Abs(m[0].X + m[2].X - view.X) < 1 && m.All(p => p.Y > view.Y / 2), $"{name}: three medals round the middle");
                if (r == 0)
                {
                    GetViewport().PushInput(new InputEventMouseMotion { Position = m[you[r]], GlobalPosition = m[you[r]] }, true); await Wait(0.3); await Look("choose");
                }
                await Press(m[you[r]]); await Wait(0.75); if (r == 0) await Shot($"rps_{++shot}_meet{tail}");
                await Wait(0.9); if (r == 0 || r == you.Length - 1) await Look(you[r] == rival[r] ? "draw" : "result");
            }
            if (pick >= 0)
            {
                await Until(() => Told("GO FIRST")); await Wait(0.5); var at = new Vector2(view.X * 0.3f, view.Y * (pick == 0 ? 0.8f : 0.2f));
                GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true); await Wait(0.4); await Look("pick"); await Press(at);
            }
            else { await Until(() => Labels().Any(l => l.Text.EndsWith("..."))); await Wait(0.8); await Look("wait"); }
            await Until(() => Told(first ? "YOU GO FIRST" : "YOU GO SECOND")); await Wait(0.75); await Look("flood");
            for (int i = 0; i < 400 && Gap() < 0.08f; i++) await Wait(0.02);
            Check(Gap() > 0, $"{name}: the crack opens onto the field"); await Shot($"rps_{++shot}_crack{tail}");
            await Wait(4); Check(Session.YouFirst == first, $"{name}: you go {(first ? "first" : "second")}");
            var duel = (Duel)typeof(DuelField).GetField("D", Inner | System.Reflection.BindingFlags.Public)!.GetValue(Scene)!; Check(duel != null && duel.P(0).Hand.Count >= 5, $"{name}: the hands are dealt"); Check(rig.Count == 0, $"{name}: the rival drew what was asked");
            await Shot($"rps_{++shot}_field{tail}");
        }
        // the call's sheet, and how far its two halves have moved apart
        Control Sheet_() => Scene.GetChildren().OfType<Control>().First(c => c.ZIndex == 100);
        float Gap() => Scene.GetChildren().OfType<Control>().FirstOrDefault(c => c.ZIndex == 100) is { } sheet ? ((ShaderMaterial)sheet.GetChild<ColorRect>(0).Material).GetShaderParameter("gap").AsSingle() : 0;
        List<Label> Seen() => Labels().Where(l => { float a = 1; for (Node? n = l; n is CanvasItem ci; n = n.GetParent()) a *= ci.Modulate.A; return a > 0.05f && l.IsVisibleInTree(); }).ToList();
        bool RpsNamed(Label l) => new[] { "ROCK", "PAPER", "SCISSORS" }.Any(s => l.Text == Lang.Tr(s));
        bool Told(string s) => Seen().Any(l => l.Text == s || l.Text == Lang.Tr(s));
        async Task Until(Func<bool> ok) { for (int i = 0; i < 300 && !ok(); i++) await Wait(0.05); }
    }
    List<Vector2> Medals() => Scene.FindChildren("*", "Control", true, false).OfType<Control>().Where(c => c.MouseDefaultCursorShape == Control.CursorShape.PointingHand && c.MouseFilter == Control.MouseFilterEnum.Stop && c.GetChildCount() == 2 && c.GetChildren().All(x => x is TextureRect) && c.IsVisibleInTree())
            .Select(c => c.GetGlobalTransform() * (c.Size / 2)).OrderBy(p => p.X).ToList();

    /// `--rpslan=host` and `--rpslan=join` (two games at once, each its own APPDATA): a draw, then the host wins and goes second.
    async Task RpsLan(bool host)
    {
        await LanPair(host);
        foreach (int sign in host ? new[] { 0, 1 } : new[] { 0, 0 })
        {
            await Until(() => Medals().Count == 3, 60); await Wait(host ? 1.5 : 0.8); await Press(Medals()[sign]); await Wait(0.2);
            if (!host) Check(Labels().Any(l => l.Text == Lang.F("{0} IS CHOOSING", Lan.TheirName)), "the first to choose waits for the other, by name");
            await Wait(2.6);
        }
        if (host) { await Until(() => Labels().Any(l => l.Text == Lang.Tr("GO SECOND")), 40); await Wait(1); Texts("host picks", 1, Scene.GetChildren().OfType<Control>().First(c => c.ZIndex == 100)); await Press(new Vector2(300, 100)); }
        await Until(() => Labels().Any(l => l.Text == Lang.Tr(host ? "YOU GO SECOND" : "YOU GO FIRST")), 60); Check(Labels().Any(l => l.Text == Lang.Tr(host ? "YOU GO SECOND" : "YOU GO FIRST")), "both are told the same order");
        await Wait(7); Check(Session.YouFirst != host && Lan.First == (host ? 1 - Lan.Seat : Lan.Seat), $"and duel in it (you first: {Session.YouFirst})"); await Wait(2);
    }
}
