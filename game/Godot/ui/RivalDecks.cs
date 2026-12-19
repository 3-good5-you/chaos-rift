using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// RIVAL DECKS (user 2026-12-19): duel with a rival's own pre-made deck. Step 1 YOUR DECK: a duelist and one of their
/// decks, cover and name only. Step 2 YOUR RIVAL: who you face, SINGLE DUEL or MATCH. The rival plays at your average
/// rival level (as RANDOM RIVAL does) with a deck you don't see or choose. The deck is for this duel only: its cards
/// aren't unlocked. Wins pay cards and DP as a regular duel at that level; the rival's own level doesn't move. PC and
/// phone share the screen. LAN (Lan.Kind.RivalDecks): step 1 only, USE THIS DECK goes back to the lobby.
/// Dev: `--step=2`, `--you=<deck key>`, `--foe=<rival>`, `--go` (press START DUEL).
public partial class RivalDecks : RiftMenu
{
    static string mine = "", foe = "";   // the deck key and the rival, kept for CONTINUE after a duel
    string shown = "";                   // whose decks step 1 shows
    int step;
    bool leaving;
    public static bool ForLan;           // set by the LAN lobby just before it opens this screen
    bool lan;
    Control page = null!;
    ScrollContainer scroll = null!;

    static IReadOnlyList<CardDb.RivalDeck> All => Db.RivalDecks;
    static CardDb.RivalDeck Mine => All.FirstOrDefault(d => d.Key == mine) ?? All[0];
    static bool Ph => TouchInput.Phone;

    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() { if (step == 1) Go(0); else Transition.Go(this, lan ? "res://ui/LanLobby.tscn" : "res://ui/DuelModes.tscn"); }

    protected override void Build()
    {
        Demo.Ensure();
        (lan, ForLan) = (ForLan, false);
        if (!lan)
        {
            Session.ClearMode();
            Session.Tour = null;
            Session.Mode = GameMode.RivalDecks;
        }
        if (Demo.Arg("you") is { Length: > 0 } y) mine = y;
        if (Demo.Arg("foe") is { Length: > 0 } f) foe = f;
        mine = Mine.Key;
        if (Session.Roster.All(r => r.File != foe)) foe = "kaiba";
        shown = Mine.Rival;
        step = Demo.Arg("step") == "2" ? 1 : 0;
        Rift(0.5f, 0.45f);
        Redo();
        if (OS.GetCmdlineUserArgs().Contains("--go")) GetTree().CreateTimer(1.5).Timeout += Start;
    }

    void Go(int s) { step = s; UiSound(false); Redo(); }

    void Redo(int keep = 0)
    {
        page?.QueueFree();
        page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.SetMeta("dark", true);
        AddChild(page);
        BackChip(page, new Vector2(M, 24), step == 0 ? "YOUR DECK" : "YOUR RIVAL", true);
        Grid(step == 0 ? shown : foe, keep);
        float x = CrackX(H * 0.1f) + (Ph ? 40 : 60), w = W - M - x;
        if (step == 0) Decks(x, w); else Foe(x, w);
    }

    /// The duelists, as on the rival screen; a swipe (or the wheel) shows the rest where they don't all fit.
    void Grid(string on, int keep)
    {
        int cols = Ph ? 4 : 6;
        const float gap = 14;
        // the rift leans left going down: the grid ends clear of it at the bottom, and of your deck's line under it
        float lw = CrackX(H) - M - 40, top = Ph ? 120 : 138, under = step == 1 && !Ph ? 140 : 0, room = H - top - under;
        float cw = (lw - 12 - (cols - 1) * gap) / cols, ch = cw * 1.35f;
        int rows = (Session.Roster.Length + cols - 1) / cols;
        var content = TouchScroll(page, new Rect2(M - 6, top, lw, room), out scroll);
        content.CustomMinimumSize = new Vector2(lw, 12 + rows * (ch + gap));
        float at = 0;
        for (int i = 0; i < Session.Roster.Length; i++)
        {
            var r = Session.Roster[i];
            var c = new Control { Position = new Vector2(6 + i % cols * (cw + gap), 6 + i / cols * (ch + gap)), Size = new Vector2(cw, ch) };
            content.AddChild(c);
            Pic(c, RivalPanels.Bust(r), Vector2.Zero, c.Size).Material = Kit.RoundedMat(cw / ch, 0.05f);
            int rad = (int)(cw * 0.05f);
            Plate(c, new Rect2(0, ch - 36, cw, 36), new StyleBoxFlat { BgColor = new Color(0.04f, 0.04f, 0.05f, 0.82f), CornerRadiusBottomLeft = rad, CornerRadiusBottomRight = rad, AntiAliasing = true });
            Fit(c, r.Name.ToUpperInvariant(), Title, 15, 13, Silver, new Rect2(4, ch - 36, cw - 8, 34));
            if (r.File == on) { at = c.Position.Y; Plate(c, new Rect2(-4, -4, cw + 8, ch + 8), Box(new Color(0, 0, 0, 0), GoldC, 4, rad + 3)); }
            Click(c, () =>
            {
                if (leaving) return;
                if (step == 1) foe = r.File;
                else if (shown != r.File) { shown = r.File; mine = All.First(d => d.Rival == shown).Key; }
                UiSound(false);
                Redo(scroll.ScrollVertical + 1);
            });
        }
        // a tap keeps the list where it was; a new step brings the picked one into view
        int to = keep > 0 ? keep - 1 : at + ch > room ? (int)(at - 40) : 0;
        var sc = scroll;
        Callable.From(() => { if (IsInstanceValid(sc)) sc.ScrollVertical = to; }).CallDeferred();
    }

    /// Step 1, dark side: the duelist's decks (up to nine, two rows), cover and name, nothing else.
    void Decks(float x, float w)
    {
        float top = Ph ? 112 : 160, foot = H - M - (Ph ? CH : 76), names = Ph ? 62 : 70;
        Name(shown, x, w);
        var ds = All.Where(d => d.Rival == shown).ToList();
        const int per = 5;
        float rowH = Math.Min((foot - 16 - top) / 2, 440), cell = w / per, cw = Math.Min(cell - (Ph ? 24 : 32), (rowH - names - 18) / 1.458f), ch = cw * 1.458f;
        rowH = Math.Min(rowH, ch + names + 60);
        for (int i = 0; i < ds.Count; i++)
        {
            var d = ds[i];
            bool on = d.Key == mine;
            var root = new Control { Position = new Vector2(x + i % per * cell, top + i / per * rowH), Size = new Vector2(cell, ch + names) };
            page.AddChild(root);
            var p = new Vector2((cell - cw) / 2 - 4, on ? -6 : 0);
            for (int b = 2; b >= 1; b--)
            {
                var back = Pic(root, UI.Cosmetics.Back(P.Back, 256), p + new Vector2(b * cw * 0.05f, -b * cw * 0.04f), new Vector2(cw, ch));
                back.PivotOffset = new Vector2(cw, ch) / 2; back.Rotation = b * 0.04f;
            }
            Card(root, Db.Get(d.Cover), p + new Vector2(cw, ch) / 2, ch, -0.02f, 0.7f);
            if (on) { var ring = Plate(root, new Rect2(p - new Vector2(6, 6), new Vector2(cw + 12, ch + 12)), Box(new Color(0, 0, 0, 0), GoldC, 4, 10)); ring.PivotOffset = ring.Size / 2; ring.Rotation = -0.02f; }
            // up to three lines, smaller if a long word needs it
            string t = Lang.Tr(d.Name.ToUpperInvariant());
            int fs = Ph ? 13 : 17;
            var box = new Vector2(cell - 8, names - 10);
            while (fs > 9 && (t.Split(' ').Max(s => BodyBold.GetStringSize(s, HorizontalAlignment.Left, -1, Z(fs)).X) > box.X
                || BodyBold.GetMultilineStringSize(t, HorizontalAlignment.Center, box.X, Z(fs)).Y > box.Y + 8)) fs--;
            var l = Put(root, t, BodyBold, fs, on ? GoldLight : Silver, new Vector2(4, ch + 12), box, HorizontalAlignment.Center);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.AddThemeConstantOverride("line_spacing", -3); l.Size = box;   // again: it had grown to one line
            Click(root, () => { if (leaving) return; mine = d.Key; UiSound(false); Redo(scroll.ScrollVertical + 1); });
        }
        PButton(page, new Rect2(x, foot, w, H - M - foot), lan ? "USE THIS DECK" : "NEXT", false, lan ? UseForLan : () => Go(1), main: true);
    }

    void Name(string rival, float x, float w) =>
        Fit(page, Session.Roster.First(r => r.File == rival).Name.ToUpperInvariant(), Title, Ph ? 38 : 46, 24, Silver, new Rect2(x, 30, w, 64)).HorizontalAlignment = HorizontalAlignment.Left;

    /// Step 2, dark side: the rival, the level they play at, SINGLE DUEL or MATCH, START DUEL.
    void Foe(float x, float w)
    {
        int lv = Session.RandomLevel;
        Name(foe, x, w);
        var tier = new OpponentPick("", "", lv).Tier;
        Put(page, $"{Lang.Tr(tier)}  ·  {Lang.Tr("LEVEL")} {lv}", Title, 20, Session.TierColor(lv), new Vector2(x, 98));
        Put(page, "YOUR AVERAGE LEVEL", Title, 14, Mist, new Vector2(x, Ph ? 134 : 130));
        float bh = Ph ? CH : 76, start = H - M - bh, seg = start - 16 - bh, bottom = seg - 18;
        var tex = RivalPanels.Portrait(Session.Roster.First(r => r.File == foe));
        float ph = bottom - (Ph ? 110 : 150), pw = ph * tex.GetWidth() / tex.GetHeight(), room = Ph ? w * 0.6f : w;
        if (pw > room) { ph *= room / pw; pw = room; }
        // phone: beside the words, not under them
        Pic(page, tex, new Vector2(Ph ? x + w - pw : x + (w - pw) / 2, bottom - ph), new Vector2(pw, ph));
        Hair(page, new Vector2(x, bottom), w, GoldC with { A = 0.5f });
        Seg(page, new Rect2(x, seg, w, bh), new PRow("", new[] { "SINGLE DUEL", "MATCH" }, () => Session.Match ? 1 : 0, k => Session.Match = k == 1), false);
        PButton(page, new Rect2(x, start, w, bh), "START DUEL", false, Start, main: true);
        // the deck you picked stays in sight
        var my = Mine;
        float cx = Ph ? x : M, cy = Ph ? bottom - 150 : H - 130, ch = Ph ? 130 : 108, cw = ch * 0.686f;
        Card(page, Db.Get(my.Cover), new Vector2(cx + cw / 2 + 2, cy + ch / 2), ch, -0.03f, 0.6f);
        float tx = cx + cw + 22, tw = Ph ? w * 0.4f - cw - 22 : 620;
        Put(page, "YOU PLAY", Title, 14, Ph ? GoldLight : GoldDeep, new Vector2(tx, cy + (Ph ? 6 : 22)));
        var n = Put(page, my.Name.ToUpperInvariant(), BodyBold, Ph ? 15 : 22, Ph ? Silver : Ink, new Vector2(tx, cy + (Ph ? 36 : 50)), new Vector2(tw, Ph ? 94 : 34));
        if (Ph) n.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        n.ClipText = true; n.Size = new Vector2(tw, Ph ? 94 : 34);
    }

    /// The rival's deck as one you can play, side deck included, under the same copy limits the CPU's decks follow.
    public static Deck Borrow(CardDb.RivalDeck d)
    {
        var (main, extra) = Db.Deck(d.Key);
        var deck = new Deck(d.Name, DeckRules.ForCpu(main), extra) { Cover = d.Cover };
        deck.Side.AddRange(Db.DeckSide(d.Key));
        return deck;
    }

    void UseForLan()
    {
        if (leaving) return;
        leaving = true;
        Lan.RivalDeck = Borrow(Mine);
        Session.MatchDeck = null;
        Transition.Go(this, "res://ui/LanLobby.tscn");
    }

    void Start()
    {
        if (leaving) return;
        leaving = true;
        var deck = Borrow(Mine);
        Session.ModeDeck = deck;
        Session.Selected = Array.FindIndex(Session.Roster, r => r.File == foe);
        Session.ModePick = Progression.Pick(foe, Session.Profile, Session.Rng, Session.RandomLevel);
        Session.MatchWins = Session.MatchLosses = 0;
        Session.MatchDeck = Session.Match ? deck.Copy() : null;
        (Session.RivalDeck, Session.RivalSeen) = (null, new CpuSide.Seen());
        Session.RpsCall = true;
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }
}
