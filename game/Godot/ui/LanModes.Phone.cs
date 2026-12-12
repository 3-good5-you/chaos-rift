using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN duel types on a phone (PLAN_ANDROID_SCREENS §3.16, round 1, one layout): the locked DUEL look. Light side:
/// back button + LAN DUEL, the five types as words on the rift (full-width tap bands); the picked one gold with a
/// diamond. Dark side: the type's card, name, rule (and today's Limited rule); gold NEXT opens the lobby. Tapping the
/// picked one again goes too. Dev: `--pick=N` (0-4).
public partial class LanModes
{
    int psel;
    Control page = null!;
    readonly List<Action> redraw = new();

    void PhoneBuild()
    {
        psel = int.TryParse(Demo.Arg("pick"), out var pk) ? Math.Clamp(pk, 0, Lan.Kinds.Length - 1) : Math.Max(0, Array.FindIndex(Lan.Kinds, k => k.Kind == Lan.Mode));
        Rift(0.5f, 0.44f);
        BackChip(this, new Vector2(M, 24), "LAN DUEL", true);
        page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        float lw = 0.44f * W - M - 30, y0 = 124, step = Math.Min(110, (H - y0 - 20) / Lan.Kinds.Length);
        // one size for every word, small enough that the picked one (1.12x) stays clear of the rift (Spanish)
        int fs = 36;
        while (fs > 24 && Lan.Kinds.Max(k => Title.GetStringSize(Lang.Tr(k.Name), HorizontalAlignment.Left, -1, Z(fs)).X) * 1.12f > lw - 60) fs--;
        var pip = Pip(this, Vector2.Zero, 12);
        for (int i = 0; i < Lan.Kinds.Length; i++)
        {
            int k = i;
            var band = new Control { Position = new Vector2(0, y0 + i * step), Size = new Vector2(lw + M + 20, step) };
            AddChild(band);
            var l = Put(band, Lan.Kinds[i].Name, Title, fs, Ink, new Vector2(M + 48, (step - Z(fs) * 1.3f) / 2), new Vector2(lw - 48, Z(fs) * 1.3f));
            l.PivotOffset = new Vector2(0, Z(fs) * 0.65f);
            redraw.Add(() =>
            {
                bool on = psel == k;
                l.AddThemeColorOverride("font_color", on ? GoldDeep : Ink * new Color(1, 1, 1, 0.6f));
                l.Scale = on ? new Vector2(1.12f, 1.12f) : Vector2.One;
                if (on) pip.Position = band.Position + new Vector2(M + 12, step / 2 - 14);
            });
            Click(band, () => { if (psel == k) { UiSound(true); OnChoose(k); return; } UiSound(false); PShow(k); });
        }
        PShow(psel);
    }

    void PShow(int k)
    {
        psel = k;
        foreach (var c in page.GetChildren()) c.QueueFree();
        foreach (var f in redraw) f();
        var t = Lan.Kinds[k];
        float x0 = CrackX(H * 0.5f) + 60, w = W - M - x0, y = 40;
        // the type's card beside its name, as on the PC list
        float ch = w < 560 ? 200 : 240, cw = ch * 0.686f;
        if (Db.ByName.TryGetValue(t.Art, out var cards)) Card(page, cards[0], new Vector2(x0 + cw / 2, y + ch / 2), ch, -0.03f, 1.1f, large: true);
        float tx = x0 + cw + 28, tw = W - M - tx;
        var name = Put(page, t.Name, Title, 36, Silver, new Vector2(tx, y + 8), new Vector2(tw, 0));
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bool two = Title.GetStringSize(Lang.Tr(t.Name), HorizontalAlignment.Left, -1, Z(36)).X > tw;   // the hairline right under the name
        Hair(page, new Vector2(tx + 2, y + (two ? 124 : 74)), 140, GoldC);
        var col = new VBoxContainer { Position = new Vector2(x0, y + ch + 24), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 10);
        page.AddChild(col);
        void Add(string s, Font f, int size, Color c)
        {
            var l = Put(col, s, f, size, c, Vector2.Zero);
            l.CustomMinimumSize = new Vector2(w, 0);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        Add(t.Line, Body, w < 560 ? 21 : 23, Silver);
        if (t.Kind == Lan.Kind.Limited)
        {
            var rule = PoC.Engine.Modes.Today(DateTime.Today);
            Add(Lang.Tr("TODAY:  ") + Lang.Tr(rule.Name), Title, 18, GoldLight);
            Add(Lang.Duel(rule.Text), Body, 19, Mist);
        }
        PButton(page, new Rect2(x0, H - M - CH, w, CH), "NEXT", false, () => OnChoose(k), main: true);
    }
}
