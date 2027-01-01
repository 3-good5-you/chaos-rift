using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

public abstract partial class RiftMenu
{
    /// Card search state: name/text query, kind, attribute, category (Normal / Effect / Fusion ... or a spell's
    /// Continuous, Equip ...) and monster type. Kept deliberately small (user 2026-11-08: no level, keep it clean).
    public sealed class CardQuery
    {
        public string Text = "";
        public Kind? Kind;
        public string? Attribute, Frame, Race;
        public int Extra => (Attribute != null ? 1 : 0) + (Frame != null ? 1 : 0) + (Race != null ? 1 : 0);
        public bool Match(CardData d) =>
            TextHit(d, Text) && (Kind == null || d.Kind == Kind) && (Attribute == null || d.Attribute == Attribute) && (Frame == null || d.Frame == Frame) && (Race == null || d.Race == Race);
        /// Search by name or card text (player feedback 2.2: "cards that negate spells"): the whole query as written, or
        /// else every word of it somewhere in the name / text, any order, a plural's s dropped, filler words skipped.
        /// ponytail: plain word match, no synonyms ("cancel" won't find "negate"); a keyword index if that's wanted.
        public static bool TextHit(CardData d, string q)
        {
            if (q.Length == 0) return true;
            var hay = d.Name + "\n" + Lang.Tr(d.Name) + "\n" + d.Desc + "\n" + Lang.Desc(d);
            if (hay.Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
            var words = q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Filler.Contains(w.ToLowerInvariant())).ToList();
            return words.Count > 0 && words.All(w => hay.Contains(w.Length > 3 && w.EndsWith('s') ? w[..^1] : w, StringComparison.OrdinalIgnoreCase));
        }
        static readonly HashSet<string> Filler = new() { "a", "an", "the", "that", "which", "who", "card", "cards", "can", "to", "of", "with", "find", "show", "me", "i", "want" };

        public static string[] Frames(Kind? k) => k switch
        {
            PoC.Engine.Kind.Monster => new[] { "Normal", "Effect", "Fusion", "Ritual" },
            PoC.Engine.Kind.Spell => new[] { "Normal", "Continuous", "Equip", "Field", "Quick-Play", "Ritual" },
            PoC.Engine.Kind.Trap => new[] { "Normal", "Continuous", "Counter" },
            _ => new[] { "Normal", "Effect", "Fusion", "Ritual" },
        };
        public static readonly string[] Attrs = { "DARK", "LIGHT", "EARTH", "WATER", "FIRE", "WIND" };
        public static readonly string[] Races = Filters.Races;
    }

    /// Filter bar + paged card grid. One row: search · ALL / MONSTER / SPELL / TRAP · FILTERS (n) · sort. FILTERS opens
    /// one panel: attribute orbs, category words, monster type words. The mouse wheel / ‹ › turn pages.
    public sealed class CardBrowser
    {
        readonly RiftMenu m;
        readonly Rect2 area;
        readonly float tileW;
        readonly Func<List<CardData>> source;
        readonly string[] sorts;
        public readonly CardQuery Q = new();
        public int Sort, Page;
        public Action<CardData>? Picked, Hovered, Right;
        public Action? Unhovered;
        /// Asked before the wheel turns the page: true = it was for something else (Deck Builder: a long card text).
        public Func<int, bool>? Wheel;
        /// Marks behind a card (Deck Builder: copies in the deck): (card, its picture, whether it is on screen already).
        public Action<CardData, Control, bool>? Behind;
        /// Extra decoration per tile (price, owned diamonds, NEW ...): (tile root, card, tile size).
        public Action<Control, CardData, Vector2>? Decorate;
        /// A line at the right end of the count line (Collection: OWNED n / m).
        public string? Note;
        public CardData? Selected;
        /// Cards drawn faded (e.g. not owned).
        public Func<CardData, bool>? Faded;
        /// Deck Builder: Monster > Spell > Trap before any sort, and clicks on release so tiles can be dragged.
        public bool GroupKinds, ReleaseClick;
        /// Deck Builder: search, kinds and FILTERS on one stone plate lying here, the count, the pages and the sort at `Foot` (their middle); the
        /// cards `Cols` across, `Gap` apart. A click there changes marks only (Marks), nothing is rebuilt.
        public Rect2? Plate; public float Foot; public int Cols = 6; public float Gap = 14;
        /// On the stage: which cards are yours, for "3,369 CARDS  ·  1,366 OWNED".
        public Func<CardData, bool>? Yours;
        bool Stone => Plate != null;
        public Control Grid => grid;
        Action<int, int> setPage = (_, _) => { };
        bool open;
        public bool FiltersOpen { set => open = value; }
        Control bar = null!, grid = null!;
        List<CardData> list = new();
        Label count = null!;

        public CardBrowser(RiftMenu menu, Rect2 area, float tileW, Func<List<CardData>> source, string[]? sorts = null)
        {
            m = menu; this.area = area; this.tileW = tileW; this.source = source;
            this.sorts = sorts ?? new[] { "NAME", "ATK", "DEF", "LEVEL" };
            bar = new Control { Position = area.Position, Size = new Vector2(area.Size.X, 10), MouseFilter = MouseFilterEnum.Ignore };
            grid = new Control { MouseFilter = MouseFilterEnum.Stop };
            m.AddChild(bar); m.AddChild(grid);
            grid.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true } mb && mb.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp) { int dir = mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1; if (Wheel?.Invoke(dir) != true) Turn(dir); }
            };
        }

        // OrderBy is stable: sorting by kind last keeps the chosen order inside each kind
        IEnumerable<CardData> Sorted(IEnumerable<CardData> l) => GroupKinds ? ByChoice(l).OrderBy(c => c.Kind).ThenBy(c => c.IsFusion) : ByChoice(l);

        IEnumerable<CardData> ByChoice(IEnumerable<CardData> l) => sorts[Sort] switch
        {
            "ATK" => l.OrderByDescending(c => c.IsMonster ? c.Atk : -1).ThenBy(c => c.Name),
            "DEF" => l.OrderByDescending(c => c.IsMonster ? c.Def : -1).ThenBy(c => c.Name),
            "LEVEL" => l.OrderByDescending(c => c.IsMonster ? c.Level : -1).ThenBy(c => c.Name),
            "PRICE" => l.OrderByDescending(Shop.Price).ThenBy(c => c.Name),
            "NAME" => l.OrderBy(c => c.Name),
            _ => l,   // the source's own order (e.g. the shop's newest first)
        };

        public void Refresh(bool keepPage = false)
        {
            list = Sorted(source().Where(Q.Match)).ToList();
            if (!keepPage) Page = 0;
            BuildBar();
            BuildGrid();
        }

        int PerPage(out int cols, out float th, out float gy)
        {
            if (Stone)
            {
                cols = Cols; th = TileW * 1.458f; gy = 18;
                int most = Math.Max(1, (int)((grid.Size.Y + gy) / (th + gy)));
                if (most > 1) gy = Math.Min(44, (grid.Size.Y - most * th) / (most - 1));
                return cols * most;
            }
            float gx = tileW * 0.16f; th = tileW * 1.458f; gy = th * 0.14f + (Decorate != null ? 18 : 0);
            cols = Math.Max(1, (int)((area.Size.X + gx) / (tileW + gx)));
            int rows = Math.Max(1, (int)((grid.Size.Y + gy) / (th + gy)));
            return cols * rows;
        }

        void Turn(int d)
        {
            int pages = Math.Max(1, (list.Count + PerPage(out _, out _, out _) - 1) / PerPage(out _, out _, out _));
            int np = Math.Clamp(Page + d, 0, pages - 1);
            if (np == Page) return;
            Page = np; BuildGrid();
        }

        /// Stone: `Cols` cards share the area's width.
        float TileW => Stone ? (area.Size.X + Gap) / Cols - Gap : tileW;

        void BuildBar()
        {
            foreach (var c in bar.GetChildren()) c.QueueFree();
            if (Stone) { StoneBar(); return; }
            bool dark = !m.OnLight(area.Position);
            var ink = dark ? Silver : RiftMenu.Ink; var dim = ink * new Color(1, 1, 1, 0.5f); var gold = dark ? GoldLight : GoldDeep;
            Label sort = null!;
            float x = 0, y = 48;
            {
                // search
                Put(bar, "⌕", Body, 24, dim, new Vector2(0, -3));
                var search = new LineEdit { Text = Q.Text, Position = new Vector2(28, -6), Size = new Vector2(170, 40), Flat = true, PlaceholderText = "SEARCH", ClearButtonEnabled = true };
                search.AddThemeFontOverride("font", Body); search.AddThemeFontSizeOverride("font_size", 20);
                search.AddThemeColorOverride("font_color", ink); search.AddThemeColorOverride("font_placeholder_color", dim); search.AddThemeColorOverride("caret_color", ink);
                search.TextChanged += t => { Q.Text = t.Trim(); list = Sorted(source().Where(Q.Match)).ToList(); Page = 0; BuildGrid(); count.Text = Lang.F("{0:N0} CARDS", list.Count); };
                bar.AddChild(search);
                Hair(bar, new Vector2(0, 32), 200, ink * new Color(1, 1, 1, 0.3f));
                x = 236;
                var kinds = new (string, Kind?)[] { ("ALL", null), ("MONSTER", PoC.Engine.Kind.Monster), ("SPELL", PoC.Engine.Kind.Spell), ("TRAP", PoC.Engine.Kind.Trap) };
                // longer translated words: the kind row shrinks until it is no wider than the English one, so FILTERS
                // stays on this side of the rift
                float Row(Func<string, string> tr, int size) => kinds.Sum(kv => Title.GetStringSize(tr(kv.Item1), HorizontalAlignment.Left, -1, Z(size)).X + 24);
                int ks = 17;
                while (ks > 12 && Row(Lang.Tr, ks) > Row(s => s, 17) + 8) ks--;
                foreach (var (label, k) in kinds)
                {
                    var kk = k;
                    x += m.Word(bar, label, new Vector2(x, 2), ks, Q.Kind == k, () => { Q.Kind = kk; if (kk != PoC.Engine.Kind.Monster) { Q.Attribute = null; Q.Race = null; } Q.Frame = null; Refresh(); }).W + 24;
                }
                var ft = Put(bar, Lang.Tr("FILTERS") + (open ? " ▴" : " ▾") + (Q.Extra > 0 ? $"  {Q.Extra}" : ""), Title, 16, gold, new Vector2(x + 6, 3));
                Click(ft, () => { open = !open; BuildBar(); BuildGrid(); });
                x += 6 + Title.GetStringSize(Lang.Tr(ft.Text), HorizontalAlignment.Left, -1, Z(16)).X + 26;
                sort = Put(bar, Lang.Tr(sorts[Sort]) + " ▾", Title, 16, dim, new Vector2(x, 3));
                sort.TooltipText = "Sort";
                Click(sort, () => { Sort = (Sort + 1) % sorts.Length; Refresh(); });
            }
            x = 0;
            if (open)
            {
                Hair(bar, new Vector2(0, y), area.Size.X, GoldC with { A = 0.45f });
                y += 18;
                if (Q.Kind is null or PoC.Engine.Kind.Monster)
                {
                    for (int i = 0; i < CardQuery.Attrs.Length; i++)
                    {
                        string at = CardQuery.Attrs[i];
                        var o = new Control { Position = new Vector2(i * 42, y - 2), Size = new Vector2(34, 34), TooltipText = at };
                        o.Draw += () => Kit.Orb(o, o.Size / 2, 15, at, Q.Attribute == null || Q.Attribute == at ? 1f : 0.28f);
                        bar.AddChild(o);
                        Click(o, () => { Q.Attribute = Q.Attribute == at ? null : at; Q.Kind ??= PoC.Engine.Kind.Monster; Refresh(); });
                    }
                    x = 6 * 42 + 30;
                }
                else x = 0;
                foreach (var f in CardQuery.Frames(Q.Kind))
                {
                    var ff = f;
                    x += m.Word(bar, Lang.Tr(f).ToUpperInvariant(), new Vector2(x, y + 4), 15, Q.Frame == f, () => { Q.Frame = Q.Frame == ff ? null : ff; Refresh(); }).W + 20;
                }
                y += 46;
                if (Q.Kind is null or PoC.Engine.Kind.Monster)
                {
                    // a small capsule so it reads as a drop-down (Menu Lab pick 2026-11-16)
                    string label = Lang.Tr("TYPE") + ":  " + Lang.Tr(Q.Race ?? "ANY").ToUpperInvariant() + "   ▾";
                    float lw = Title.GetStringSize(label, HorizontalAlignment.Left, -1, Z(14)).X + 36;
                    var cap = new Panel { Position = new Vector2(0, y - 4), Size = new Vector2(lw, 36) };
                    cap.AddThemeStyleboxOverride("panel", Box(Q.Race != null ? (dark ? GoldC : RiftMenu.Ink) : new Color(0, 0, 0, 0), dark ? Silver * new Color(1, 1, 1, 0.4f) : RiftMenu.Ink * new Color(1, 1, 1, 0.35f), Q.Race != null ? 0 : 1.5f, 99));
                    bar.AddChild(cap);
                    var tl = Put(cap, label, Title, 14, Q.Race != null ? (dark ? RiftMenu.Ink : GoldLight) : ink, new Vector2(0, Z(14) * 0.12f), cap.Size, HorizontalAlignment.Center);
                    tl.VerticalAlignment = VerticalAlignment.Center;
                    float ty = y;
                    Click(cap, () => TypePopup(new Vector2(0, ty + 46)));
                    y += 46;
                }
                Hair(bar, new Vector2(0, y), area.Size.X, GoldC with { A = 0.45f });
                y += 10;
            }
            CountLine(sort, y, dim, gold);
            grid.Position = new Vector2(area.Position.X, area.Position.Y + y + 40);
            grid.Size = new Vector2(area.Size.X, area.End.Y - grid.Position.Y - 44);
            // big rift arrows on the grid's edges, the page counter centred under it (user 2026-11-20)
            setPage = EdgePager();
        }

        Action<int, int> EdgePager()
        {
            // level with the page counter, at the grid's two edges (user 2026-11-17); Arabic letters sit lower in the line
            float cy = area.Size.Y - 16 + (Lang.Code == "ar" ? 2 : -4);   // the right arrow is the next page in every language
            const float w = 24, h = 56;
            Control Arrow(int dir, float cx)
            {
                var c = new Control { Position = new Vector2(cx - w / 2, cy - h / 2), Size = new Vector2(w, h), PivotOffset = new Vector2(w, h) / 2, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
                bool hov = false;
                c.Draw += () => DrawEdgeArrow(c, dir, w, h, hov);
                bar.AddChild(c);
                Click(c, () => Turn(dir), on => { hov = on; c.QueueRedraw(); Ink_.Only(m, c).TweenProperty(c, "scale", on ? new Vector2(1.08f, 1.08f) : Vector2.One, 0.14); });
                return c;
            }
            var left = Arrow(-1, w / 2); var right = Arrow(1, GridW - w / 2);
            var (prev, next) = (left, right);
            var text = Put(bar, "", Title, 17, RiftMenu.Ink, new Vector2(0, area.Size.Y - 28), new Vector2(GridW, 24), HorizontalAlignment.Center);
            return (page, pages) =>
            {
                left.Visible = right.Visible = text.Visible = pages > 1;
                text.Text = Lang.F("PAGE {0} / {1}", page + 1, pages);
                prev.Modulate = new Color(1, 1, 1, page > 0 ? 1 : 0.2f); next.Modulate = new Color(1, 1, 1, page < pages - 1 ? 1 : 0.2f);
            };
        }

        void CountLine(Label sort, float y, Color dim, Color gold)
        {
            count = Put(bar, Lang.F("{0:N0} CARDS", list.Count), Thin, 15, dim, new Vector2(0, y + 4));
            if (Q.Extra > 0)
            {
                // CLEAR sits on the count line, never among the filter words
                var cl = Put(bar, "CLEAR FILTERS", Title, 14, gold, new Vector2(Thin.GetStringSize(Lang.Tr(count.Text), HorizontalAlignment.Left, -1, Z(15)).X + 30, y + 4));
                Click(cl, () => { Q.Attribute = Q.Frame = Q.Race = null; Refresh(); });
            }
            if (Note != null) Put(bar, Note, Thin, 15, dim, new Vector2(0, y + 4), new Vector2(GridW, 24), HorizontalAlignment.Right);
            float sortEnd = sort.Position.X + Title.GetStringSize(sort.Text, HorizontalAlignment.Left, -1, Z(16)).X;
            if (sortEnd > area.Size.X)   // longer translated words: same, left of the pager, and of the note
            {
                float sw = sortEnd - sort.Position.X, x = area.Size.X - 290 - sw;
                if (Note != null) x = Math.Min(x, GridW - Thin.GetStringSize(Lang.Tr(Note), HorizontalAlignment.Left, -1, Z(15)).X - 30 - sw);
                sort.Position = new Vector2(x, y + 3);
            }
        }

        /// Width the grid's columns really use (the bar lines up with it).
        float GridW { get { float gx = tileW * 0.16f; int cols = Math.Max(1, (int)((area.Size.X + gx) / (tileW + gx))); return cols * (tileW + gx) - gx; } }

        /// Deck Builder's bar, cut from the tablet's stone (user 2026-12-26): search as long as it can be, ALL / MONSTER / SPELL / TRAP, FILTERS; its
        /// panel hangs under it over the cards' width. Under the cards, on the step: how many, the pages, the sort.
        void StoneBar()
        {
            var p = Plate!.Value; float h = p.Size.Y, pad = h * 0.21f, kh = h - 2 * pad;
            bar.Position = Vector2.Zero;
            var kinds = new (string, Kind?)[] { ("ALL", null), ("MONSTER", PoC.Engine.Kind.Monster), ("SPELL", PoC.Engine.Kind.Spell), ("TRAP", PoC.Engine.Kind.Trap) };
            void Pick(Kind? k) { Q.Kind = k; if (k != null && k != PoC.Engine.Kind.Monster) { Q.Attribute = null; Q.Race = null; } Q.Frame = null; Refresh(); }
            // the right end first: its words take what they need, the search gets the rest
            float x0 = m.theatre ? p.Position.X + p.Size.X * 0.337f : area.Position.X + 24, fx = p.End.X - (m.theatre ? 196 : 176);
            if (m.theatre) m.Ticket(bar, p, x0 - 22 - p.Position.X, fx - 10 - p.Position.X); else m.StonePlate(bar, p);
            m.StoneWords(bar, kinds.Select(k => (k.Item1, Q.Kind == k.Item2, (Action)(() => Pick(k.Item2)))).ToArray(), x0, p.Position.Y + pad, fx - 14 - x0, kh, 16);
            if (!m.theatre) { Groove(bar, x0 - 10, p.Position.Y + h * 0.24f, h * 0.52f); Groove(bar, fx - 8, p.Position.Y + h * 0.24f, h * 0.52f); }
            m.StoneChoice(bar, m.theatre ? new Rect2(fx + 8, p.Position.Y + pad, 162, kh) : new Rect2(fx, p.Position.Y + pad, 164, kh), Lang.Tr("FILTERS") + (Q.Extra > 0 ? $"  {Q.Extra}" : m.theatre ? "" : open ? "  ▴" : "  ▾"), open || Q.Extra > 0, () => { open = !open; BuildBar(); BuildGrid(); }, 16);
            float sx = p.Position.X + (m.theatre ? 48 : 32);
            Lens(bar, new Vector2(sx, p.GetCenter().Y - 2), 1);
            var search = new LineEdit { Text = Q.Text, Position = new Vector2(sx + 20, p.Position.Y + 8), Size = new Vector2(x0 - (m.theatre ? 38 : 24) - sx - 20, h - 16), Flat = true, PlaceholderText = "SEARCH", ClearButtonEnabled = true };
            search.AddThemeFontOverride("font", Body); search.AddThemeFontSizeOverride("font_size", 20);
            search.AddThemeColorOverride("font_color", RiftMenu.Ink); search.AddThemeColorOverride("font_placeholder_color", StoneInk * new Color(1, 1, 1, 0.6f)); search.AddThemeColorOverride("caret_color", RiftMenu.Ink);
            search.AddThemeColorOverride("clear_button_color", StoneInk);
            Bare(search, false);
            bar.AddChild(search);

            float top = area.Position.Y;
            if (open)
            {
                bool mon = Q.Kind is null or PoC.Engine.Kind.Monster; float x = area.Position.X - (m.theatre ? 0 : 4), w = area.Size.X + (m.theatre ? 0 : 8), y = p.End.Y + 10, rh = 40, ph = 26 + (mon ? 66 : 0) + rh + 26;
                m.StonePlate(bar, new Rect2(x, y, w, ph));
                y += 26; if (m.theatre) { x += 14; w -= 28; }   // inside the ticket's line
                void Clear(float cw) { if (Q.Extra > 0) m.StoneChoice(bar, new Rect2(x + w - 22 - cw, y + (mon ? 5 : 0), cw, rh), "CLEAR FILTERS", false, () => { Q.Attribute = Q.Frame = Q.Race = null; Refresh(); }, 15, m.theatre ? Wine : StoneGold); }
                float end = x + w - 24;   // the words' line: the kinds of monster and the type share it (user 2026-12-26)
                if (mon)
                {
                    for (int i = 0; i < CardQuery.Attrs.Length; i++) { string at = CardQuery.Attrs[i]; m.Sign(bar, new Vector2(x + 52 + i * 66, y + 25), 23, at, Q.Attribute == at, Q.Attribute != null && Q.Attribute != at, () => { Q.Attribute = Q.Attribute == at ? null : at; Q.Kind ??= PoC.Engine.Kind.Monster; Refresh(); }); }
                    Clear(200);
                    y += 66;
                    const float tw = 226; float px = end - tw, py = y;
                    string type = Lang.Tr("TYPE") + ":  " + Lang.Tr(Q.Race ?? "ANY").ToUpperInvariant() + "  ▾"; int tn = 16;
                    while (tn > 11 && BodyBold.GetStringSize(type, HorizontalAlignment.Left, -1, tn).X > tw - 20) tn--;
                    var tc = m.StoneChoice(bar, new Rect2(px, y, tw, rh), type, Q.Race != null, () => TypePopup(new Vector2(px + tw - 514, py + rh + 8)), tn, null, BodyBold);
                    if (Q.Race == null) { var rim = Plate2(tc, new Rect2(Vector2.Zero, tc.Size)); tc.MoveChild(rim, 0); }
                    Groove(bar, px - 14, y + 5, rh - 10);
                    end = px - 22;
                }
                else { Clear(136); end -= 146; }
                m.StoneWords(bar, CardQuery.Frames(Q.Kind).Select(f => (Lang.Tr(f).ToUpperInvariant(), Q.Frame == f, (Action)(() => { Q.Frame = Q.Frame == f ? null : f; Refresh(); }))).ToArray(), x + 22, y, end - x - 22, rh, 16, plain: true);
                top = p.End.Y + 10 + ph + 18;
            }
            grid.Position = new Vector2(area.Position.X, top); grid.Size = new Vector2(area.Size.X, area.End.Y - top);

            // the step
            float third = area.Size.X / 3;
            count = Exact(bar, Told(source(), true), Title, 16, StoneInk, new Rect2(area.Position.X, Foot - 20, third - 20 + (m.theatre ? 60 : 0), 40), HorizontalAlignment.Left);
            count.Text = Told(list);   // sized for the most it will say
            string word = Lang.Tr("SORT:") + " " + Lang.Tr(sorts[Sort]) + " ▾";
            if (Title.GetStringSize(word, HorizontalAlignment.Left, -1, 16).X > third - 20) word = Lang.Tr(sorts[Sort]) + " ▾";
            var sort = Exact(bar, word, Title, 16, StoneGold, new Rect2(area.End.X - third + 12, Foot - 20, third - 12, 40), HorizontalAlignment.Right);
            sort.TooltipText = "Sort";
            Click(sort, () => { Sort = (Sort + 1) % sorts.Length; Refresh(); }, h => sort.AddThemeColorOverride("font_color", h ? RiftMenu.Ink : StoneGold));
            var mid = new Vector2(area.GetCenter().X, Foot);
            setPage = m.StonePager(bar, mid, Turn);
            search.TextChanged += t => { Q.Text = t.Trim(); list = Sorted(source().Where(Q.Match)).ToList(); Page = 0; BuildGrid(); count.Text = Told(list); };
        }
        string Told(List<CardData> l, bool most = false) => Lang.F("{0:N0} CARDS", l.Count) + (Yours == null ? "" : "  ·  " + Lang.F("{0:N0} OWNED", most ? l.Count : l.Count(Yours)));
        /// A card was bought: the marks and the count again.
        public void Recount() { Marks(); count.Text = Told(list); }
        static Panel Plate2(Control host, Rect2 r) => RiftMenu.Plate(host, r, Box(new Color(0.79f, 0.64f, 0.41f, 0.22f), new Color(0.54f, 0.4f, 0.22f), 1.4f, 7));

        /// The monster types under the TYPE capsule (Menu Lab pick 2026-11-16): a soft rounded sheet with a notch, "Any
        /// type" across the top, two columns, the chosen type ticked; the grid behind fades. Picking one closes it.
        void TypePopup(Vector2 at)
        {
            bool dark = !m.OnLight(area.Position);
            var ink = dark ? Silver : RiftMenu.Ink; var gold = dark ? GoldLight : GoldDeep; var paper = Stone ? new Color(0.985f, 0.955f, 0.88f) : dark ? new Color(0.07f, 0.07f, 0.09f, 0.98f) : Colors.White;
            var catcher = new Control { Size = m.GetViewportRect().Size, MouseFilter = MouseFilterEnum.Stop };
            m.AddChild(catcher);
            catcher.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) catcher.QueueFree(); };
            catcher.AddChild(new ColorRect { Position = grid.Position, Size = grid.Size, Color = dark ? new Color(0.02f, 0.02f, 0.03f, 0.6f) : m.theatre ? new Color(0.97f, 0.92f, 0.82f, 0.55f) : new Color(0.97f, 0.97f, 0.96f, 0.6f), MouseFilter = MouseFilterEnum.Ignore });
            var pop = new Control { Position = bar.Position + at };
            catcher.AddChild(pop);
            var races = CardQuery.Races;
            var pool = source().Where(c => c.IsMonster).ToList();
            const float cw = 250, rh = 40;
            int rows = (races.Length + 1) / 2;
            float pw = 2 * cw + 28, ph = rows * rh + 100;
            var sheet = new Panel { Position = new Vector2(-14, 0), Size = new Vector2(pw, ph), MouseFilter = MouseFilterEnum.Stop };
            if (Stone) { sheet.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); m.StonePlate(sheet, new Rect2(Vector2.Zero, sheet.Size)); }
            else sheet.AddThemeStyleboxOverride("panel", Box(paper, dark ? new Color(1, 1, 1, 0.1f) : new Color(0, 0, 0, 0.07f), 1, 18, 34, new Color(0.05f, 0.05f, 0.1f, dark ? 0.5f : 0.25f), new Vector2(0, 12)));
            pop.AddChild(sheet);
            if (!Stone) pop.AddChild(new Polygon2D { Polygon = new[] { new Vector2(30, 1), new Vector2(42, -11), new Vector2(54, 1) }, Color = paper });
            Put(pop, "MONSTER TYPE", Thin, 13, ink * new Color(1, 1, 1, 0.6f), new Vector2(10, 18));
            var close = Put(pop, "✕", Body, 18, ink * new Color(1, 1, 1, 0.6f), new Vector2(pw - 60, 12), new Vector2(36, 28), HorizontalAlignment.Center);
            close.MouseFilter = MouseFilterEnum.Stop;
            Click(close, () => catcher.QueueFree());
            void Row(Rect2 r, string text, string? race, int count)
            {
                bool on = race == Q.Race;
                var hl = new Panel { Position = r.Position, Size = r.Size };
                var off = Box(on ? GoldC with { A = 0.2f } : new Color(0, 0, 0, 0), default, 0, 10);
                hl.AddThemeStyleboxOverride("panel", off);
                pop.AddChild(hl);
                var l = Put(hl, Lang.Tr(text), Body, 17, on ? gold : ink, new Vector2(14, 0), new Vector2(r.Size.X - 70, r.Size.Y));
                l.VerticalAlignment = VerticalAlignment.Center;
                var n = Put(hl, count.ToString(), Body, 15, ink * new Color(1, 1, 1, 0.5f), Vector2.Zero, new Vector2(r.Size.X - (on ? 40 : 14), r.Size.Y), HorizontalAlignment.Right);
                n.VerticalAlignment = VerticalAlignment.Center;
                if (on) { var t = Put(hl, "✓", Body, 17, gold, new Vector2(r.Size.X - 34, 0), new Vector2(28, r.Size.Y), HorizontalAlignment.Center); t.VerticalAlignment = VerticalAlignment.Center; }
                Click(hl, () => { catcher.QueueFree(); Q.Race = race; if (race != null) Q.Kind ??= PoC.Engine.Kind.Monster; Refresh(); },
                    h => { if (!on) hl.AddThemeStyleboxOverride("panel", h ? Box(dark ? new Color(1, 1, 1, 0.06f) : new Color(0, 0, 0, 0.05f), default, 0, 10) : off); });
            }
            Row(new Rect2(0, 48, 2 * cw, rh - 4), "Any type", null, pool.Count);
            Hair(pop, new Vector2(4, 48 + rh + 2), 2 * cw - 8, ink * new Color(1, 1, 1, 0.08f), 1);
            for (int i = 0; i < races.Length; i++)
                Row(new Rect2(i / rows * cw, 52 + rh + i % rows * rh, cw - 8, rh - 4), races[i], races[i], pool.Count(c => c.Race == races[i]));
        }

        public void BuildGrid()
        {
            foreach (var c in grid.GetChildren()) c.QueueFree();
            int per = PerPage(out int cols, out float th, out float gy);
            float gx = Stone ? Gap : tileW * 0.16f, tileW_ = TileW;
            tiles.Clear();
            int pages = Math.Max(1, (list.Count + per - 1) / per);
            Page = Math.Clamp(Page, 0, pages - 1);
            setPage(Page, pages);
            var slice = list.Skip(Page * per).Take(per).ToList();
            if (m.theatre) Hang(grid, slice.Select((_, i) => new Rect2(i % cols * (tileW_ + gx), i / cols * (th + gy), tileW_, th)).ToArray());
            for (int i = 0; i < slice.Count; i++)
            {
                var d = slice[i];
                var at = new Vector2(i % cols * (tileW_ + gx), i / cols * (th + gy));
                var card = m.Card(grid, d, at + new Vector2(tileW_, th) / 2, th, 0, m.theatre ? 0 : d == Selected ? 1.3f : 0.5f, late: true);
                var hit = new Control { Position = at, Size = new Vector2(tileW_, th) };
                grid.AddChild(hit);
                tiles.Add((d, card, hit)); Mark(d, card, hit); Behind?.Invoke(d, card, false);
                if (d == Selected && !Stone) { card.Scale = new Vector2(1.07f, 1.07f); Pip(grid, at + new Vector2(tileW_ / 2, th + 12), 8); }
                Click(hit, () => { if (Stone) { Picked?.Invoke(d); return; } Selected = d; Picked?.Invoke(d); BuildGrid(); }, h =>
                {
                    if (!IsInstanceValid(card)) return;   // the grid was rebuilt under the mouse
                    if (Stone || d != Selected) Ink_.Only(m, card).TweenProperty(card, "scale", h ? new Vector2(1.05f, 1.05f) : Vector2.One, 0.12);
                    if (h) Hovered?.Invoke(d); else Unhovered?.Invoke();
                }, Right == null ? null : () => Right(d), ReleaseClick);
            }
            if (slice.Count == 0) Put(grid, "NO CARDS MATCH", Title, 22, m.InkAt(grid.Position + new Vector2(10, 10)) * new Color(1, 1, 1, 0.5f), new Vector2(0, 40));
        }

        readonly List<(CardData D, Control Card, Control Hit)> tiles = new();
        void Mark(CardData d, Control card, Control hit)
        {
            Decorate?.Invoke(hit, d, hit.Size);
            if (m.theatre) Dull(card, Faded?.Invoke(d) == true); else Pale(card, Faded?.Invoke(d) == true, Behind != null);
        }
        public Vector2 PlaceOf(CardData d) => tiles.FirstOrDefault(t => t.D == d).Hit?.GlobalPosition ?? default;
        /// The marks on the cards shown (copies in the deck, pale when no more fit) again, the cards themselves stay.
        public void Marks()
        {
            foreach (var (d, card, hit) in tiles)
            {
                foreach (var c in hit.GetChildren()) { hit.RemoveChild(c); c.QueueFree(); }
                Mark(d, card, hit); Behind?.Invoke(d, card, true);
            }
        }

        public int Count => list.Count;
    }
}
