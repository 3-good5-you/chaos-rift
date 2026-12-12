using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN DUEL, step 1 (2026-11-19, user: a list like the DUEL tab, then the join / host screen): the LAN duel types as a
/// list in the light, the focused one's rule and card in the dark. Choosing one opens the lobby (LanLobby) for it; a
/// guest who joins a host takes the host's type.
public partial class LanModes : RiftMenu
{
    readonly List<Label> names = new();
    Label title = null!, line = null!;
    Control art = null!;
    ColorRect? pip;

    protected override string? MusicPath => Md("solo_gate");
    protected override int ItemCount => Lan.Kinds.Length;
    protected override void OnBack() => Transition.Go(this, "res://ui/DuelModes.tscn");

    protected override void Build()
    {
        Demo.Ensure();
        if (TouchInput.Phone) { PhoneBuild(); return; }   // LanModes.Phone.cs
        Rift(0.5f, 0.44f);
        Back("MODES");
        Put(this, "LAN DUEL", Title, 40, Ink, new Vector2(80, 58));
        Hair(this, new Vector2(82, 108), 140, GoldC);
        float y = H * 0.17f;
        for (int i = 0; i < Lan.Kinds.Length; i++)
        {
            var l = Put(this, Lan.Kinds[i].Name, Title, 36, Ink * new Color(1, 1, 1, 0.6f), new Vector2(130, y), new Vector2(620, 56));
            l.PivotOffset = new Vector2(0, 28);
            Hook(l, i);
            l.MouseDefaultCursorShape = CursorShape.PointingHand;
            names.Add(l);
            y += 84;
        }
        float x = W * 0.58f, w = W - x - 80;
        art = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(art);
        title = Put(this, "", Title, 54, Silver, new Vector2(x, H * 0.5f), new Vector2(w, 72));
        // rule and today's Limited rule in one wrapping label, so long (Arabic) lines push down instead of overlapping
        line = Put(this, "", Body, 24, Mist, new Vector2(x, H * 0.5f + 86), new Vector2(w, H * 0.5f - 130));
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        SetFocus(Math.Max(0, Array.FindIndex(Lan.Kinds, k => k.Kind == Lan.Mode)));
    }

    protected override void OnFocus(int old, int now)
    {
        if (now < 0 || now >= names.Count) return;
        for (int i = 0; i < names.Count; i++)
        {
            bool on = i == now;
            names[i].AddThemeColorOverride("font_color", on ? GoldDeep : Ink * new Color(1, 1, 1, 0.6f));
            Ink_.Only(this, names[i]).TweenProperty(names[i], "scale", on ? new Vector2(1.15f, 1.15f) : Vector2.One, 0.18);
        }
        pip ??= Pip(this, Vector2.Zero, 12);
        pip.Position = names[now].Position + new Vector2(-34, 22);
        var k = Lan.Kinds[now];
        title.Text = k.Name;
        var rule = PoC.Engine.Modes.Today(DateTime.Today);
        line.Text = Lang.Tr(k.Line) + (k.Kind == Lan.Kind.Limited ? "\n\n" + Lang.Tr("TODAY:  ") + Lang.Tr(rule.Name) + "\n" + Lang.Duel(rule.Text) : "");
        foreach (var c in art.GetChildren()) c.QueueFree();
        if (Db.ByName.TryGetValue(k.Art, out var cards)) Card(art, cards[0], new Vector2(W * 0.58f + 120, H * 0.29f), H * 0.3f, -0.04f, 1.2f);
    }

    protected override void OnChoose(int i)
    {
        var k = Lan.Kinds[i].Kind;
        var today = PoC.Engine.Modes.Today(DateTime.Today);
        Lan.SetMode(k, Array.IndexOf(PoC.Engine.Modes.LimitedRules, today), k == Lan.Kind.Pack ? Session.Rng.Next() : 0, Lan.Bo3);
        Transition.Go(this, "res://ui/LanLobby.tscn");
    }
}
