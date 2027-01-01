using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Pack Duel (PLAN_PACK_DUEL.md): the draft against the AI (Engine/Draft.cs), then ONE DUEL or BEST OF 3 with the
/// drafted decks. The draft lives in Session.Draft, so REMATCH from Results comes back here to the finished decks.
/// It takes place in the stone observatory (user's pick 2026-12-26, RiftMenu.Observatory.cs), PC and phone alike: the cards by
/// day, the one you touched (or point at) by night. Every round opens a pack of its own; on a PC the packs still to come stand on
/// the ledge. Once the draft is done it is done: no new one from here (user).
/// Screenshot args: --a=yugi/x_lv3 --b=kaiba/x_lv3 --seed=N --auto=N (5 = bonus, 6 = decks), --state=picked.
public partial class PackDraft : RiftMenu
{
    Draft d = null!;
    readonly HashSet<int> sel = new();
    int kit = -1, round = -1;
    CardData? shown;
    static bool first = true, pickedOnce;
    Control layer = null!, night = null!;
    Control? opening;

    static bool Ph => TouchInput.Phone;
    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() { if (lan) { Transition.Go(this, "res://ui/LanLobby.tscn"); return; } Session.ClearMode(); Transition.Go(this, "res://ui/DuelModes.tscn"); }

    /// LAN Pack duel (2026-11-19): the host's seed deals the same packs on both PCs; you draft your seat's side, the AI
    /// the other; your deck goes back to the lobby.
    static bool lan => Lan.On && Lan.Mode == Lan.Kind.Pack;
    static int S => lan ? Lan.Seat : 0;

    protected override void Build()
    {
        Demo.Ensure();
        if (!lan) Session.Mode = GameMode.Pack;
        var (top, bottom) = ObservatoryRift;
        Rift(top, bottom);
        ((CanvasItem)GetChild(GetChildCount() - 1)).Visible = false;   // its smoke is the dearest part of a menu
        bg = Observatory(this);
        if (lan) { d = Lan.Draft ??= Draft.Random(new Rng(Lan.DraftSeed)); Redraw(d.Round == 0); }
        else if ((Session.Draft ??= P.Draft) is { } kept) { d = kept; Redraw(false); }
        else NewDraft();
    }

    void NewDraft()
    {
        string seed = first ? Demo.Arg("seed") : "", a = first ? Demo.Arg("a") : "", b = first ? Demo.Arg("b") : "";
        int skip = first ? int.Parse(Demo.Arg("auto", "0")) : 0;   // --auto=N: both sides AUTO for N rounds (screenshots)
        first = false;
        var rng = new Rng(seed != "" ? ulong.Parse(seed) : Session.Rng.Next());
        d = Session.Draft = a != "" && b != "" ? new Draft(a, b, rng.Next()) : Draft.Random(rng);
        for (int r = 0; r < skip && !d.Done; r++)
        {
            if (d.Bonus) { d.PickKit(d.AutoKit(0), d.AutoKit(1)); continue; }
            d.Pick(d.Auto(0), d.Auto(1));
        }
        P.Draft = d; Session.Save();   // these packs, until a duel with them is played to its end: leaving can't deal better ones (user 2026-12-27)
        Redraw(true);
    }

    // ---------------------------------------------------------------- the page

    /// The light side the cards may use.
    float Left => Ph ? M + 4 : 84 * Sx;
    float Right => Ph ? CrackX(H) - 36 : CrackX(LedgeY) - 70 * Sx;
    float Foot => Ph ? H - 20 : LedgeY - 28 * Sy;

    void Redraw(bool open)
    {
        opening = null;
        if (layer != null) { RemoveChild(layer); layer.QueueFree(); }
        layer = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(layer);
        night = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        night.SetMeta("dark", true);
        layer.AddChild(night);
        if (round != d.Round) { shown = null; round = d.Round; }
        TopBack(layer, "PACK DRAFT");
        if (d.Done) Final(); else if (d.Bonus) BonusRound(open); else PackRound(open);
    }

    void Show(CardData c) { shown = c; ShowCard(night, c); }

    /// A tap area over a card or a row: touch shows what it is, a mouse shows it by pointing.
    Control Hit(Control host, Rect2 r, CardData c, Action tap)
    {
        var hit = new Control { Position = r.Position, Size = r.Size };
        host.AddChild(hit);
        Click(hit, () => { if (Ph) shown = c; tap(); }, Ph ? null : hv => { if (hv && opening == null) Show(c); });
        return hit;
    }

    /// The packs standing on the ledge: the one just opened lies torn, those still to come behind it. PC only: a phone has no room.
    Vector2 Slot(int i) => new((i == 0 ? 146 : 184 + 102 * i) * Sx, H - 84 * Sx);
    void Packs(bool open)
    {
        if (Ph) return;
        int last = d.Kits.Count > 0 ? Draft.Rounds : Draft.Rounds - 1;
        float[] lean = { -7, -2, 2, -1, 3, 0 };
        for (int k = d.Round; k <= last; k++)
        {
            int i = k - d.Round;
            var p = Pack(layer, k, Slot(i), 148 * Sx, i == 0, Mathf.DegToRad(lean[i]));
            p.Name = $"Pack{k}";
            if (i == 0 && open) { p.Modulate = new Color(1, 1, 1, 0); fresh = p; } else if (i == 0) fresh = null;
        }
    }
    Booster? fresh;   // the opened one, back on the ledge once its cards lie on the table

    void Opened()
    {
        opening = null;
        if (fresh != null && IsInstanceValid(fresh)) fresh.CreateTween().TweenProperty(fresh, "modulate:a", 1f, 0.25);
        if (shown != null) ShowCard(night, shown);
    }

    // ---------------------------------------------------------------- rounds 1-5

    void PackRound(bool open)
    {
        var pack = d.Pack(S);
        int need = Math.Min(Draft.Keep, pack.Count), left = pack.Count;
        if (!pickedOnce && Demo.Arg("state") == "picked") { pickedOnce = true; sel.UnionWith(d.Auto(S).Take(2)); }
        float x0 = Left, x1 = Right, y0 = Prompts(layer, Lang.F("SELECT {0} TO KEEP", need), Lang.F("ROUND {0} / {1}", d.Round + 1, Draft.Rounds), x0, x1, "PACK DRAFT");
        var at = Places(new Rect2(x0, y0, x1 - x0, Foot - y0), pack.Count, pack.Count <= 8 ? 4 : 5, Ph ? 14 : 22 * Sx, Ph ? 18 : 22 * Sy);
        Packs(open);
        shown ??= Db.Get(pack[0].Card);
        var cards = new List<Control>();
        for (int i = 0; i < pack.Count; i++)
        {
            int k = i;
            var c = Db.Get(pack[i].Card);
            bool on = sel.Contains(i);
            var r = on ? new Rect2(at[i].Position - new Vector2(0, 7), at[i].Size) : at[i];
            var card = Card(layer, c, r.GetCenter(), r.Size.Y, 0, 0.5f);
            cards.Add(card);
            if (!on && sel.Count == need) card.Modulate = Passed;
            if (on) Chosen(layer, r, card);
            // a tap keeps / un-keeps it; on a phone it shows it too, and with the pack full a tap on another card only shows it
            Hit(layer, at[i], c, () => { if (!Ph || sel.Contains(k) || sel.Count < need) Toggle(k, need); else { UiSound(false); Redraw(false); } });
        }
        ShowCard(night, open ? null : shown);
        if (open)
        {
            foreach (var c in cards) c.Modulate = new Color(1, 1, 1, 0);
            opening = OpenPack(layer, d.Round, Ph ? new Vector2(x1 / 2, H + 200) : Slot(0), Ph ? H * 0.3f : 148 * Sx, pack.Count, at, UI.Cosmetics.Back(P.Back, 512), i =>
            {
                var c = cards[i];
                if (!IsInstanceValid(c)) return;
                c.Modulate = Colors.White; c.Scale = new Vector2(0, 1);
                c.CreateTween().TweenProperty(c, "scale:x", 1f, 0.1);
                if (--left == 0) Opened();
            }, () => Redraw(false));
        }
        NightButtons(layer, ("AUTO", () => { sel.Clear(); sel.UnionWith(d.Auto(S)); Redraw(false); }), $"{Lang.Tr("LOCK IN")}  {Ltr($"{sel.Count}/{need}")}", () =>
        {
            if (sel.Count != need) { Flash(Lang.F("Keep {0} cards", need)); return; }
            if (S == 0) d.Pick(sel.ToArray(), d.Auto(1)); else d.Pick(d.Auto(0), sel.ToArray());
            if (!lan) Session.Save();
            sel.Clear();
            Redraw(true);
        });
    }

    void Toggle(int i, int need)
    {
        if (!sel.Remove(i))
        {
            if (sel.Count >= need) { Flash("Untick a card first"); return; }
            sel.Add(i);
        }
        UiSound(false);
        Redraw(false);
    }

    // ---------------------------------------------------------------- bonus pack

    void BonusRound(bool open)
    {
        float x0 = Left - 6, x1 = Right + 6, y0 = Prompts(layer, "BONUS PACK", "PICK ONE", Left, Right, "PACK DRAFT") - 6, foot = Foot + (Ph ? 8 : 14);
        int n = d.Kits.Count;
        float gap = 8, rh = Math.Min((foot - y0 - (n - 1) * gap) / n, Ph ? 190 : 260 * Sy), top = y0 + (foot - y0 - n * rh - (n - 1) * gap) / 2;
        Packs(open);
        shown ??= Db.Get(d.Kits[Math.Max(kit, 0)][0]);
        var rows = new List<Control>();
        for (int k = 0; k < n; k++)
        {
            int at = k;
            bool on = kit == k;
            var row = new Control { Position = new Vector2(x0, top + k * (rh + gap)), Size = new Vector2(x1 - x0, rh), MouseFilter = MouseFilterEnum.Ignore };
            layer.AddChild(row); rows.Add(row);
            Plate(row, new Rect2(Vector2.Zero, row.Size), on ? Box(new Color(0.99f, 0.965f, 0.91f, 0.93f), new Color(0.88f, 0.65f, 0.24f), 4, 14, 10, new Color(1, 0.76f, 0.24f, 0.55f)) : Box(new Color(0.99f, 0.965f, 0.91f, 0.66f), new Color(0.73f, 0.6f, 0.44f), 1.5f, 14));
            var main = Db.Get(d.Kits[k][0]);   // the Fusion or Ritual Monster leads its kit
            void Take() { kit = at; UiSound(false); Redraw(false); }
            Hit(row, new Rect2(Vector2.Zero, row.Size), main, Take);
            var adds = d.KitAdds(S, k, known: true);
            int m = d.Kits[k].Count;
            float pad = Ph ? 9 : 11, nw = Math.Max(Ph ? 140 : 250 * Sx, row.Size.X * 0.26f), h = rh - 2 * pad, w = Math.Min(h * 0.686f, (row.Size.X - nw - 3 * pad) / Math.Min(m, 5)), g = m < 2 ? 0 : Math.Min(Ph ? 9 : 12, (row.Size.X - nw - 3 * pad - m * w) / (m - 1));
            h = w / 0.686f;
            for (int j = 0; j < m; j++)
            {
                var c = Db.Get(d.Kits[k][j]);
                var r = new Rect2(pad + 2 + j * (w + g), (rh - h) / 2, w, h);
                var card = Card(row, c, r.GetCenter(), h, 0, on ? 1f : 0.6f);
                if (!adds[j])
                {
                    card.Modulate = new Color(1, 1, 1, 0.25f);
                    Edged(Exact(row, "HAVE 2", BodyBold, Ph ? 17 : 19, GoldDeep, new Rect2(r.Position.X, r.GetCenter().Y - 16, j < m - 1 ? w + Math.Min(g, 0) : w, 32)), Sheet, 6);   // on the part the next card leaves free
                }
                Hit(row, r, c, Take);
            }
            float nx = pad + 2 + (m - 1) * (w + g) + w + pad, room = row.Size.X - nx - pad;
            TagWords(row, main.Name.ToUpperInvariant(), new Rect2(nx, rh / 2 - rh * 0.34f, room, rh * 0.42f), Ph ? 20 : 25);
            Exact(row, main.IsFusion ? "FUSION" : "RITUAL", Title, Ph ? 16 : 18, GoldDeep, new Rect2(nx, rh / 2 + rh * 0.12f, room, 28));
        }
        ShowCard(night, open ? null : shown);
        if (open)
        {
            foreach (var r in rows) r.Modulate = new Color(1, 1, 1, 0);
            opening = OpenPack(layer, Draft.Rounds, Ph ? new Vector2(x1 / 2, H + 200) : Slot(0), Ph ? H * 0.3f : 148 * Sx, d.Kits[0].Count, System.Array.Empty<Rect2>(), UI.Cosmetics.Back(P.Back, 512), i =>
            {
                if (i != 0) return;
                for (int k = 0; k < rows.Count; k++) if (IsInstanceValid(rows[k])) rows[k].CreateTween().TweenProperty(rows[k], "modulate:a", 1f, 0.3).SetDelay(k * 0.08);
                Opened();
            }, () => Redraw(false));
        }
        NightButtons(layer, ("AUTO", () => { kit = d.AutoKit(S); shown = Db.Get(d.Kits[kit][0]); Redraw(false); }), "LOCK IN", () =>
        {
            if (kit < 0) { Flash("Pick a kit"); return; }
            if (S == 0) d.PickKit(kit, d.AutoKit(1)); else d.PickKit(d.AutoKit(0), kit);
            if (!lan) Session.Save();
            Redraw(false);
        });
    }

    // ---------------------------------------------------------------- the decks

    void Final()
    {
        var me = d.Deck(S, "PACK DECK");
        float x0 = Left, x1 = Right, y0 = Prompts(layer, "YOUR DECK", Lang.F("{0} CARDS", me.Main.Count + me.Extra.Count), x0, x1, "PACK DRAFT");
        var mine = me.Main.Concat(me.Extra).ToList();
        foreach (var s in d.Got[S]) mine.Remove(s.Card);   // received cards stay face down until you draw them
        var cards = mine.Select(Db.Get).OrderBy(c => c.IsFusion ? 3 : c.IsMonster ? 0 : c.IsSpell ? 1 : 2).ThenByDescending(c => c.Level).ThenBy(c => c.Name).ToList();
        var back = UI.Cosmetics.Back(P.Back, 256);
        int down = d.Got[S].Count;
        shown ??= cards.FirstOrDefault();
        void Back(Control host, Rect2 r) => Pic(host, back, r.Position, r.Size).Name = "Down";
        if (Ph)
        {
            // a grid to swipe: yours, then the received ones
            const int cols = 7; const float g = 9;
            float lw = x1 - x0, w = (lw - 10 - (cols - 1) * g) / cols, h = w / 0.686f;
            var content = TouchScroll(layer, new Rect2(x0 - 4, y0 - 6, lw + 8, H - y0 + 6), out _, d);
            Rect2 Cell(int i) => new(8 + i % cols * (w + g), 8 + i / cols * (h + g), w, h);
            for (int i = 0; i < cards.Count; i++) { var c = cards[i]; Card(content, c, Cell(i).GetCenter(), h, 0, 0.4f); Hit(content, Cell(i), c, () => { UiSound(false); Show(c); }); }
            for (int i = 0; i < down; i++) Back(content, Cell(cards.Count + i));
            content.CustomMinimumSize = new Vector2(lw + 8, (cards.Count + down + cols - 1) / cols * (h + g) + 34);
        }
        else
        {
            // your own cards in three rows, the received ones in one overlapped row under them
            int cols = Math.Max(9, (cards.Count + 2) / 3);
            float g = 10 * Sx, gy = 12 * Sy, gap = 20 * Sy, h = Math.Min((x1 - x0 - (cols - 1) * g) / cols / 0.686f, (Foot - y0 - 2 * gy - gap) / 4), w = h * 0.686f;
            float used = cols * w + (cols - 1) * g, at = x0 + (x1 - x0 - used) / 2;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; var r = new Rect2(at + i % cols * (w + g), y0 + i / cols * (h + gy), w, h);
                Card(layer, c, r.GetCenter(), h, 0, 0.5f); Hit(layer, r, c, () => { });
            }
            for (int i = 0; i < down; i++) Back(layer, new Rect2(at + i * (used - w) / Math.Max(1, down - 1), y0 + 3 * h + 2 * gy + gap, w, h));
        }
        ShowCard(night, shown);
        if (lan) { NightButtons(layer, null, "USE THIS DECK", () => { Lan.PackDeck = me; Transition.Go(this, "res://ui/LanLobby.tscn"); }); return; }
        NightButtons(layer, ("ONE DUEL", () => Play(false)), "BEST OF 3", () => Play(true));
    }

    void Play(bool match)
    {
        var held = d.Kept[1].Concat(d.Got[1]).ToList();
        int src = held.Count(s => s.Src == 0) >= held.Count(s => s.Src == 1) ? 0 : 1;
        var key = d.Source[src];
        var who = Tournament.Roster.FirstOrDefault(t => t.Deck == key)?.Key ?? key.Split('/')[0];
        int ri = Math.Max(0, Array.FindIndex(Session.Roster, r => r.File == who));
        int level = Draft.Tier(key) switch { "EASY" => 2, "NORMAL" => 4, "HARD" => 5, _ => 6 };
        Session.Mode = GameMode.Pack;
        Session.ModeDeck = d.Deck(0, "PACK DECK");
        Session.Match = match;
        Session.MatchWins = Session.MatchLosses = 0;
        Session.MatchDeck = match ? Session.ModeDeck.Copy() : null;
        Session.ModePick = new OpponentPick(who, key, level);
        Session.Selected = ri;
        (Session.RivalDeck, Session.RivalSeen) = (d.Deck(1, "RIVAL DRAFT"), new CpuSide.Seen());
        Session.Save();
        Session.RpsCall = true;
        Transition.Go(this, "res://ui/field/DuelField.tscn");
    }
}
