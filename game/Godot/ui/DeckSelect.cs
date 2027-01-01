using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// YOUR DECKS, between the main menu and the Deck Builder: the hall of the stone tablets (user's pick 2026-12-26, RiftMenu.Shrine.cs).
/// By day your decks as cases (cover card on two card backs), twelve to a page, NEW DECK and IMPORT on the step under them. The deck you
/// point at stands in the night's tablet: cover, name (click to rename), counts, what keeps it from being played; COPY / EXPORT / DELETE.
/// Clicking a deck opens the Deck Builder. No USE button: the duel setup asks.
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
        Rift(0.575f, 0.535f);
        slab = new Rect2(1480 * Sx - 284 * Sy, 86 * Sy, 568 * Sy, 970 * Sy);
        Shrine(slab);
        Tablet(this, slab, true);
        TopBack(this, "YOUR DECKS");
        list = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        detail.SetMeta("dark", true);
        AddChild(list); AddChild(detail);
        Refresh();
    }

    Rect2 slab;   // the tablet
    const string Formats = ".ydc (the original game)  ·  .ydk (YGOPro / EDOPro)";

    void Refresh()
    {
        if (TouchInput.Phone) { PhoneBuild(); return; }
        foreach (var c in list.GetChildren()) c.QueueFree();
        var decks = Session.Decks;
        if (decks.Count == 0) { None(new Rect2(100 * Sx, 0, CrackX(H * 0.5f) - 150 * Sx, H), H * 0.42f, 78 * Sy, 58 * Sy, 28); Detail(); return; }
        const int cols = 4, rows = 3;
        float ch = 213 * Sy, cw = ch * 0.686f, stepX = 226 * Sx, stepY = 294 * Sy, x0 = 116 * Sx;
        // pointing at another deck draws those two again, not the whole page
        var cases = new Dictionary<Deck, Action>();
        Paged(list, new Rect2(x0, 168 * Sy, stepX * cols, stepY * rows), decks.Count, cols, rows, new Vector2(stepX, stepY), (i, host, at) =>
        {
            var d = decks[i];
            var box = new Control { MouseFilter = MouseFilterEnum.Ignore };
            host.AddChild(box);
            void Draw()
            {
                if (!IsInstanceValid(box)) return;
                foreach (var c in box.GetChildren()) { box.RemoveChild(c); c.QueueFree(); }
                bool on = d == sel;
                DeckStack(box, d, at, ch, on);
                float nw = stepX - 18 * Sx;
                var l = Put(box, d.Name.ToUpperInvariant(), Title, 15, on ? new Color(0.45f, 0.26f, 0) : StoneInk, at + new Vector2(cw / 2 - nw / 2, ch + 14), new Vector2(nw, 46), HorizontalAlignment.Center);
                for (int n = Z(15); n > 12 && Title.GetMultilineStringSize(l.Text, HorizontalAlignment.Center, nw, n).Y > 2.3f * Title.GetHeight(n); n--) l.AddThemeFontSizeOverride("font_size", n - 1);
                Edged(Lines(l, nw, 46), Sheet, 6);
                if (d == Session.Playing) Tag(box, "IN USE", at + new Vector2(cw - 12, 0), GoldC, Ink, 11);
            }
            Draw(); cases[d] = Draw;
            var hit = new Control { Position = at - new Vector2(10, 10), Size = new Vector2(cw + 30, ch + 60 * Sy) };
            host.AddChild(hit);
            Click(hit, () => { sel = d; Edit(); }, h => { if (!h || sel == d) return; var was = sel; sel = d; if (was != null) cases.GetValueOrDefault(was)?.Invoke(); Draw(); Detail(); });
        }, default, pager: turn => StonePager(list, new Vector2(CrackX(H) - 40 * Sx - 130, 1130 * Sy), turn));
        var (y, bh) = (1102 * Sy, 56 * Sy);
        Solid(list, new Rect2(x0, y, 220 * Sx, bh), "NEW DECK", NewDeck, false);
        Solid(list, new Rect2(x0 + 236 * Sx, y, 200 * Sx, bh), "IMPORT", Import, false).TooltipText = Formats;
        Detail();
    }

    /// Nothing yet: what to do, and the two ways to do it.
    void None(Rect2 r, float y, float big, float small, int size)
    {
        float mid = r.GetCenter().X, w = Math.Min(r.Size.X, 760);
        Edged(Exact(list, "Build your first deck, or bring one in from another game.", Body, size, StoneInk, new Rect2(mid - w / 2, y, w, size * 1.6f)), Sheet, 6);
        Edged(Exact(list, Formats, Body, size * 0.76f, new Color(0.36f, 0.28f, 0.19f), new Rect2(mid - w / 2, y + size * 1.7f, w, size * 1.3f)), Sheet, 6);
        y += size * 3.6f;
        Solid(list, new Rect2(mid - 170, y, 340, big), "NEW DECK", NewDeck, true);
        Solid(list, new Rect2(mid - 130, y + big + 18, 260, small), "IMPORT", Import, false);
    }

    static string Counts(Deck d) => Lang.F("Main {0}  ·  Side {1}  ·  Fusion {2}", d.Main.Count, d.Side.Count, d.Extra.Count);
    static string Kinds(Deck d)
    {
        var main = d.Main.Select(Db.Get).ToList();
        return Lang.F("Monsters {0}  ·  Spells {1}  ·  Traps {2}", main.Count(c => c.IsMonster), main.Count(c => c.IsSpell), main.Count(c => c.IsTrap));
    }

    /// The name, a field to click. Written down as you type.
    void Name(Rect2 r, int size, HorizontalAlignment a)
    {
        var d = sel!;
        var name = NameField(detail, d.Name, r, size, a);
        name.TextChanged += t => { if (t.Trim().Length > 0) { d.Name = t.Trim(); Session.Save(); } };
        name.FocusExited += () => Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) Refresh(); }).CallDeferred();
    }

    void Detail()
    {
        foreach (var c in detail.GetChildren()) c.QueueFree();
        float mid = slab.GetCenter().X, w = slab.Size.X - 80 * Sy;
        if (sel == null) { NightText(detail, "NO DECKS YET", Title, 38 * Sy, NightGold, new Rect2(mid - w / 2, H * 0.44f, w, 60 * Sy)); return; }
        var d = sel;
        float ch = 574 * Sy, y = 148 * Sy;
        DeckStack(detail, d, new Vector2(mid - ch * 0.343f - 16 * Sy, y), ch, false, large: true);
        y += ch + 26 * Sy;
        Name(new Rect2(mid - w / 2, y, w, 69 * Sy), (int)(42 * Sy), HorizontalAlignment.Center);
        Hair(detail, new Vector2(mid - 56, y + 68 * Sy), 112, GoldC);
        y += 80 * Sy;
        NightText(detail, Counts(d), Body, 25 * Sy, Night1, new Rect2(mid - w / 2, y, w, 38 * Sy));
        NightText(detail, Kinds(d), Body, 21 * Sy, Night2, new Rect2(mid - w / 2, y + 40 * Sy, w, 34 * Sy));
        // no ban list choice any more (user 2026-11-17): only what keeps the deck from being played
        if (DeckRules.Problem(d, P) is { } why) NightText(detail, Lang.Duel(why), Body, 23 * Sy, NightRed, new Rect2(mid - w / 2, y + 80 * Sy, w, 36 * Sy));
        // no EDIT / USE / RENAME (user 2026-11-29): click the deck to edit, duel setup picks it, the name is editable
        float bw = 182 * Sx, bx = mid - bw * 1.5f - 16;
        foreach (var (s2, act) in new (string, Action)[] { ("COPY", CopyDeck), ("EXPORT", Export), ("DELETE", Delete) }) { Solid(detail, new Rect2(bx, 1102 * Sy, bw, 56 * Sy), s2, act, false); bx += bw + 16; }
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
