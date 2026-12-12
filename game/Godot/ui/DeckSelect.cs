using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Your Decks (Chaos Rift sample A, locked 2026-11-08): between the main menu and the Deck Builder. Your decks as
/// cases (cover card on two card backs) in the light, plus NEW DECK; IMPORT bottom left. The chosen deck opens up in
/// the dark: cover, name (click to rename), IN USE, Main / Side / Fusion counts, legality, COPY / EXPORT / DELETE.
/// Pointing at a deck shows it on the right; clicking it opens the Deck Builder. No USE button: the duel setup asks.
public partial class DeckSelect : RiftMenu
{
    static Deck? remembered;
    Deck? sel;
    Control list = null!, detail = null!;

    protected override void OnBack()
    {
        if (toast != null) { CloseToast(); return; }
        if (CloseSheet != null) { CloseSheet(); return; }
        Transition.Go(this, "res://ui/MainMenu.tscn");
    }

    protected override void Build()
    {
        Demo.Ensure();
        Session.Decks.RemoveAll(d => d != Session.Playing && d.Main.Count + d.Extra.Count + d.Side.Count == 0);   // left by an old bug (NEW DECK saved before any card)
        sel = remembered != null && Session.Decks.Contains(remembered) ? remembered : Session.Playing ?? Session.Decks.FirstOrDefault();
        if (TouchInput.Phone) { PhoneBuild(); return; }
        Rift(0.56f, 0.5f);
        Back();
        Heading("YOUR DECKS", new Vector2(80, 60), 46);
        list = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(list); AddChild(detail);
        var imp = Put(this, "IMPORT DECK FILE", Title, 18, GoldDeep, new Vector2(110, H - 96));
        Click(imp, Import, h => imp.AddThemeColorOverride("font_color", h ? Ink : GoldDeep));
        Put(this, ".ydc (the original game)  ·  .ydk (YGOPro / EDOPro)", Body, 16, Graphite, new Vector2(110, H - 62));
        Refresh();
    }

    void Refresh()
    {
        if (TouchInput.Phone) { PhoneBuild(); return; }
        foreach (var c in list.GetChildren()) c.QueueFree();
        var decks = Session.Decks;
        const float cw = 150, gx = 100, gy = 110;
        float ch = cw * 1.458f;
        int cols = 3, rows = Math.Max(1, (int)((H - 400 + gy) / (ch + gy)));
        Action redraw = () => { };
        redraw = Paged(list, new Rect2(110, 230, W * 0.46f, H - 380), decks.Count + 1, cols, rows, new Vector2(cw + gx, ch + gy), (i, host, at) =>
        {
            if (i == decks.Count)
            {
                var slot = new ColorRect { Position = at, Size = new Vector2(cw, ch), Color = Ink * new Color(1, 1, 1, 0.05f), Material = Kit.RoundedMat(cw / ch, 0.06f) };
                host.AddChild(slot);
                Put(host, "+", Title, 60, Graphite, at + new Vector2(0, ch / 2 - 46), new Vector2(cw, 70), HorizontalAlignment.Center);
                var nl = Put(host, "NEW DECK", Title, 16, Graphite, at + new Vector2(-30, ch + 18), new Vector2(cw + 60, 24), HorizontalAlignment.Center);
                Click(slot, NewDeck, h => nl.AddThemeColorOverride("font_color", h ? GoldDeep : Graphite));
                return;
            }
            var d = decks[i];
            bool on = d == sel;
            Case(host, d, at, cw, on);
            var l = Put(host, d.Name.ToUpperInvariant(), Title, 15, on ? GoldDeep : Ink, at + new Vector2(-30, ch + 18), new Vector2(cw + 60, 44), HorizontalAlignment.Center);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (on) Pip(host, at + new Vector2(cw / 2, ch + 70), 8);
            if (d == Session.Playing) Put(host, "IN USE", Title, 12, GoldDeep, at + new Vector2(0, -40), new Vector2(cw, 18), HorizontalAlignment.Center);
            var hit = new Control { Position = at - new Vector2(10, 10), Size = new Vector2(cw + 30, ch + 20) };
            host.AddChild(hit);
            Click(hit, () => { sel = d; Edit(); }, h => { if (h && sel != d) { sel = d; redraw(); Detail(); } });
        }, new Vector2(110, H - 140));
        Detail();
    }

    /// A deck case: the cover card standing on two fanned card backs.
    void Case(Control host, Deck d, Vector2 at, float w, bool on)
    {
        float h = w * 1.458f;
        for (int k = 2; k >= 1; k--)
        {
            var b = Pic(host, UI.Cosmetics.Back(P.Back, 256), at + new Vector2(k * 9, -k * 6), new Vector2(w, h));
            b.PivotOffset = new Vector2(w, h) / 2; b.Rotation = k * 0.04f; b.Modulate = new Color(1, 1, 1, 0.9f);
        }
        int cover = d.CoverCard();
        var c = cover >= 0 ? Card(host, Db.Get(cover), at + new Vector2(w, h) / 2, h, -0.02f, on ? 1.3f : 0.6f) : null;
        if (c != null && on) c.Scale = new Vector2(1.06f, 1.06f);
    }

    void Detail()
    {
        foreach (var c in detail.GetChildren()) c.QueueFree();
        if (sel == null) { Put(detail, "NO DECKS YET", Title, 30, Silver, new Vector2(W * 0.6f, H * 0.45f)); return; }
        var d = sel;
        float rx = W * 0.57f;
        int cover = d.CoverCard();
        if (cover >= 0) Card(detail, Db.Get(cover), new Vector2(rx + 150, H * 0.42f), 400, 0.04f, 1f, large: true);
        float tx = rx + 340, y = H * 0.42f - 200;   // level with the cover's top edge
        // the name is the rename field (user 2026-11-29: no RENAME button)
        var name = new LineEdit { Text = d.Name, Position = new Vector2(tx - 8, y - 6), Size = new Vector2(W - tx - 52, 62), Flat = true, MaxLength = 24, SelectAllOnFocus = true, TooltipText = "Click to rename" };
        name.AddThemeFontOverride("font", Title); name.AddThemeFontSizeOverride("font_size", 38);
        name.AddThemeColorOverride("font_color", Silver); name.AddThemeColorOverride("caret_color", Silver);
        name.TextChanged += t => { if (t.Trim().Length > 0) { d.Name = t.Trim(); Session.Save(); } };
        name.TextSubmitted += _ => name.ReleaseFocus();
        name.FocusExited += () => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) Refresh(); }).CallDeferred();
        detail.AddChild(name);
        if (d == Session.Playing) Put(detail, "IN USE", Title, 16, GoldLight, new Vector2(tx + 2, y + 56));
        var main = d.Main.Select(Db.Get).ToList();
        y += 104;
        foreach (var (k, v) in new[] { ("MAIN", $"{d.Main.Count}"), ("SIDE", $"{d.Side.Count}"), ("FUSION", $"{d.Extra.Count}"),
            ("MONSTER · SPELL · TRAP", $"{main.Count(c => c.IsMonster)} · {main.Count(c => c.IsSpell)} · {main.Count(c => c.IsTrap)}") })
        {
            Put(detail, k, Thin, 15, Mist, new Vector2(tx, y)); Put(detail, v, Title, 20, Silver, new Vector2(tx, y + 22)); y += 60;
        }
        // no ban list choice any more (user 2026-11-17): only what keeps the deck from being played
        var why = DeckRules.Problem(d, P);
        if (why != null) Put(detail, Lang.Duel(why), Body, 17, new Color(1f, 0.6f, 0.55f), new Vector2(tx, y), new Vector2(W - tx - 60, 24)).ClipText = true;

        // no EDIT / USE / RENAME (user 2026-11-29): click the deck to edit, duel setup picks it, the name is editable.
        // the rest sit in one row along the bottom, level with IMPORT on the left
        float bx = (rx + W - 60) / 2 - 230;
        foreach (var (s2, act) in new (string, Action)[] { ("COPY", CopyDeck), ("EXPORT", Export), ("DELETE", Delete) }) { Button(detail, s2, new Vector2(bx, H - 84), act, 19); bx += 230; }
    }

    // ---------------------------------------------------------------- actions

    void Edit()
    {
        remembered = sel;
        DeckBuilder.Editing = sel;
        DeckBuilder.Temp = null;
        Transition.Go(this, "res://ui/DeckBuilder.tscn");
    }

    void NewDeck()
    {
        // not in Session.Decks until the builder's SAVE: backing out leaves nothing behind
        remembered = sel;
        DeckBuilder.Editing = new Deck(UniqueName("New Deck"));
        DeckBuilder.Temp = null;
        Transition.Go(this, "res://ui/DeckBuilder.tscn");
    }

    void CopyDeck()
    {
        var c = sel!.Copy(UniqueName(sel.Name + " copy"));
        Session.Decks.Insert(Session.Decks.IndexOf(sel) + 1, c);
        Session.Save(); sel = c; Refresh();
    }

    string UniqueName(string n)
    {
        string s = n; int k = 2;
        while (Session.Decks.Any(d => d.Name == s)) s = $"{n} {k++}";
        return s;
    }

    void Delete()
    {
        var d = sel!;
        Ask(Lang.F("Delete {0}?", d.Name), ("DELETE", () =>
        {
            CloseToast();
            Session.Decks.Remove(d);
            if (Session.Playing == d) Session.Playing = Session.Decks.FirstOrDefault();
            Session.Save();
            sel = Session.Playing ?? Session.Decks.FirstOrDefault();
            Refresh();
        }), ("KEEP", CloseToast));
    }

    // ---------------------------------------------------------------- deck files

    static readonly string[] DeckFilters = { "*.ydc ; Power of Chaos deck", "*.ydk ; YGOPro / EDOPro deck" };

    FileDialog FileBox(FileDialog.FileModeEnum mode)
    {
        var fd = new FileDialog { FileMode = mode, Access = FileDialog.AccessEnum.Filesystem, Filters = DeckFilters, UseNativeDialog = true };
        fd.CurrentDir = OS.GetSystemDir(OS.SystemDir.Documents);
        fd.Canceled += fd.QueueFree;
        AddChild(fd);
        fd.PopupCentered(new Vector2I(900, 600));
        return fd;
    }

    void Import() => FileBox(FileDialog.FileModeEnum.OpenFile).FileSelected += path =>
    {
        var (d, unknown) = DeckFile.Read(System.IO.File.ReadAllBytes(path), System.IO.Path.GetFileNameWithoutExtension(path));
        if (d.Main.Count + d.Extra.Count + d.Side.Count == 0) { Ask("No cards in that file."); return; }
        d.Name = UniqueName(d.Name);
        Session.Decks.Add(d); Session.Save(); sel = d; Refresh();
        // Cards you don't own show in the deck's ban-list line until you get them.
        Ask(unknown > 0 ? Lang.F("Imported {0}. {1} card(s) in the file aren't in this game and were skipped.", d.Name, unknown) : Lang.F("Imported {0}.", d.Name));
    };

    void Export()
    {
        var d = sel!;
        var fd = FileBox(FileDialog.FileModeEnum.SaveFile);
        fd.CurrentFile = d.Name + ".ydc";
        fd.FileSelected += path =>
        {
            if (path.EndsWith(".ydk", StringComparison.OrdinalIgnoreCase)) System.IO.File.WriteAllText(path, DeckFile.ToYdk(d));
            else System.IO.File.WriteAllBytes(path, DeckFile.ToYdc(d));
            Flash("EXPORTED");
        };
    }
}
