using Godot;
using PoC.Engine;
using Cosmetic = PoC.Engine.Shop.Cosmetic;

namespace PoC.Game.UI;

/// COLLECTION (2026-11-17: the Card List and the Shop in one screen; 2026-12-26: a theatre stage, RiftMenu.Stage.cs). Tabs as pennants on the
/// beam: CARDS / CARD BACKS / PLAYMATS / FRAMES. CARDS: every card you own or can buy (search, kinds, FILTERS, sort incl. PRICE; not owned = dull),
/// the picked one in a gold frame at night with its text, how many you own and BUY. The others: yours first, the picked one large: EQUIP if yours,
/// BUY if not, a prize says which achievement gives it. DP top right. `-- --demo [--tab=cards|backs|mats|frames] [--state=filters]`
public partial class CardList : RiftMenu
{
    static readonly (string Key, string Label)[] Tabs = { ("cards", "CARDS"), ("backs", "CARD BACKS"), ("mats", "PLAYMATS"), ("frames", "FRAMES") };
    string tab = "cards";
    Control page = null!;
    CardBrowser? browser;
    Control? detail;
    Label dp = null!;
    List<CardData> cards = new();

    protected override void OnBack()
    {
        if (CloseSheet != null) { CloseSheet(); return; }
        Transition.Go(this, "res://ui/MainMenu.tscn");
    }

    protected override void Build()
    {
        Demo.Ensure();
        // the shop sells every collectable card (Shop.ForSale) plus what you own
        cards = Db.ByIdx.Values.Where(d => (d.PackMask != 0 || P.Seen.Contains(d.Idx) || P.Count(d.Idx) > 0) && Db.Canon(d.Idx) == d.Idx && d.Name.Length > 0 && !d.Name.EndsWith("Token"))
            .OrderBy(d => d.Kind).ThenBy(d => d.IsFusion).ThenBy(d => d.Name).ToList();
        if (TouchInput.Phone) { PhoneBuild(); return; }
        Rift(0.638f, 0.612f);
        Curtain();
        float s = Math.Min(1, Sy);
        Pic(this, StageLamp, new Vector2(C - 128 * s, Beam), new Vector2(256, 150) * s);
        TopBack(this);
        int on = Math.Max(0, Array.FindIndex(Tabs, x => x.Key == Demo.Arg("tab", "cards")));
        openTab = Pennants(this, Tabs.Select(x => x.Label).ToArray(), on, HeadX, 234 * Sx, 24.6f * Sx, 104 * s, 19, i => Show(Tabs[i].Key));
        dp = NightText(this, "", Title, 30, NightGold, new Rect2(W - 58 * Sx - 260, 82 * Sy - 22, 260, 44), HorizontalAlignment.Right);
        page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(page);
        Show(Tabs[on].Key);
    }

    Action<int> openTab = null!;
    /// The middle of the night side: the lamp, the frame, the words and BUY hang there (the painting's light too).
    float C => W - 370 * Math.Max(Sx, Sy);
    float Wide => 1010 * Sx;   // the light side's width, from HeadX on

    void Show(string t)
    {
        tab = t; openTab(Array.FindIndex(Tabs, x => x.Key == t));
        foreach (var c in page.GetChildren()) c.QueueFree();
        browser = null; detail = null; reader = null; over = null;
        Money();
        if (t == "cards") Cards(); else Late.While(() => Cosmetics(t switch { "backs" => Cosmetic.Back, "mats" => Cosmetic.Mat, _ => Cosmetic.Frame }));   // 40 pictures cut to size one by one froze the tab for 2 s
    }

    void Money() => dp.Text = Lang.F("{0:N0} DP", P.Dp);

    void Bought()
    {
        Session.Save();
        UiSound(true);
        Money();
        // over the picture that hangs there, for a moment
        var at = TouchInput.Phone ? new Rect2(X0, H * 0.4f, W - M - X0, 60) : new Rect2(C - 260 * Sx, 380 * Sy, 520 * Sx, 60);
        var l = NightText(this, "BOUGHT", Title, 40, NightGold, at); l.ZIndex = 41;
        var tw = l.CreateTween(); tw.TweenProperty(l, "position:y", l.Position.Y - 36, 1.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out); tw.Parallel().TweenProperty(l, "modulate:a", 0f, 0.5).SetDelay(0.7); tw.TweenCallback(Callable.From(l.QueueFree));
    }

    // ---------------------------------------------------------------- cards

    void Cards()
    {
        browser = new CardBrowser(this, new Rect2(HeadX, 222 * Sy, Wide, 812 * Sy), 112, () => cards, new[] { "NAME", "PRICE", "ATK", "DEF", "LEVEL" })
        { Plate = new Rect2(HeadX, 134 * Sy, Wide, 58), Foot = 1140 * Sy, Cols = 7, Gap = 38 * Sx, Yours = d => P.Count(d.Idx) > 0 };
        // the browser adds itself to the screen; keep it inside the page so tab switches clear it
        foreach (var n in GetChildren().OfType<Control>().TakeLast(2).ToList()) n.Reparent(page);
        browser.Decorate = (hit, d, size) => { if (P.Fresh.Contains(d.Idx)) NewMark.Tag(hit, size, seen: () => { if (P.Fresh.Remove(d.Idx)) Session.Save(); }); };
        browser.Behind = (d, card, _) => RingCard(card, d == browser!.Selected);
        browser.Picked = d => { if (d == browser!.Selected) return; UiSound(false); Detail(d); };
        browser.Faded = d => P.Count(d.Idx) == 0;
        browser.Hovered = d => over = d; browser.Unhovered = () => over = null;
        browser.Wheel = dir => over != null && over == browser!.Selected && Read(dir);
        if (Demo.Arg("state") == "filters") { browser.Q.Kind = Kind.Monster; browser.Q.Attribute = "DARK"; browser.Q.Race = "Dragon"; browser.FiltersOpen = true; }
        browser.Refresh();
        Detail(cards.FirstOrDefault(c => P.Count(c.Idx) > 0 && browser.Q.Match(c)) ?? cards[0]);
        if (Film.On) FilmCards();
    }

    CardData? over;
    ScrollContainer? reader; ulong scrolled;
    /// The wheel over the picked card moves its text while there is more; at its end a pause later it turns the page again.
    bool Read(int dir)
    {
        if (reader is not { } r || !IsInstanceValid(r) || !Longer(r)) return false;
        int was = r.ScrollVertical; r.ScrollVertical += dir * 54; ulong now = Time.GetTicksMsec();
        if (r.ScrollVertical != was) { scrolled = now; return true; }
        return now - scrolled < 500;
    }

    /// The night side's box, new for every pick.
    Control Night()
    {
        detail?.QueueFree(); reader = null;
        detail = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        page.AddChild(detail);
        return detail;
    }
    Rect2 Line(float y, float h, float w = 600) => new(C - w / 2 * Sx, y * Sy, w * Sx, h);

    void Detail(CardData d)
    {
        var host = Night();
        if (P.Fresh.Remove(d.Idx)) Session.Save();
        if (browser != null) { browser.Selected = d; browser.Marks(); }
        float ch = 437 * Sy, cw = ch * 0.686f; var at = new Rect2(C - cw / 2, 166 * Sy, cw, ch);
        Gilded(host, at, Sy);
        var card = Card(host, d, at.GetCenter(), ch, 0, 0, large: true);
        card.MouseFilter = MouseFilterEnum.Stop;
        card.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } mb && mb.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp) Read(mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1); };
        NightText(host, d.Name.ToUpperInvariant(), Title, 33, NightGold, Line(642, 44));
        string type = d.IsMonster ? $"{Lang.Tr(d.Attribute)}  ·  {Lang.Tr(d.Race)}  ·  {Lang.Duel($"Level {d.Level}")}" : $"{Lang.Tr(d.Frame)} {Lang.Tr(d.Kind.ToString())}";
        NightText(host, type, Body, 21, Night2, Line(695, 28, 560));
        float y = 736;
        if (d.IsMonster) { NightText(host, $"{Lang.Tr("ATK")} {d.AtkText}    {Lang.Tr("DEF")} {d.DefText}", BodyBold, 24, Colors.White, Line(726, 32, 560)); y = 768; }
        reader = Reader(host, d, new Rect2(C - 275 * Sx, y * Sy, 550 * Sx, (976 - y) * Sy), 21, true);
        // buying, right here (was the Shop's CARDS tab): one BUY, one copy per press (user 2026-11-17: two buttons were confusing)
        int own = P.Count(d.Idx), price = Shop.Price(d); bool sold = d.PackMask != 0 || P.Seen.Contains(d.Idx);
        NightText(host, own > 0 ? Lang.F("You own {0} of 3", own) : Lang.Tr("You don't own this card yet"), Body, 21, Night1, Line(own >= 3 || !sold ? 1006 : 980, 26, 560));
        if (own >= 3) Closed(host, "YOU HAVE ALL THREE", NightGold);
        else if (!sold) Closed(host, "NOT SOLD", Night2);
        else Pay(host, price, () => { if (!Shop.Buy(P, d)) { Ask("Not enough DP."); return; } Bought(); browser!.Recount(); Detail(d); });
    }

    void Closed(Control host, string s, Color c) => NightText(host, s, Title, 25, c, Line(1112, 44));
    /// The price and BUY, or why not.
    void Pay(Control host, int price, Action buy)
    {
        bool poor = price > P.Dp;
        NightText(host, Lang.F("{0:N0} DP", price), Title, 36, poor ? NightRed : NightGold, Line(1006, 42));
        if (poor) Closed(host, "NOT ENOUGH DP", NightRed); else Solid(host, new Rect2(C - 150, 1134 * Sy - 37, 300, 74), "BUY", buy, true);
    }

    // ---------------------------------------------------------------- card backs / playmats / frames: equip or buy

    /// Yours first, then what is for sale by its price, prizes you haven't earned last.
    static List<Shop.Item> Sorted(Cosmetic kind) => Shop.All(kind).OrderByDescending(it => Shop.Owns(P, it)).ThenBy(it => !Shop.Owns(P, it) && !Shop.Sold(it)).ThenBy(it => it.Price).ToList();

    /// One of them with its name and price; a prize you haven't earned is grey, the equipped one has a gold tab at its foot.
    void Hung(Control host, Shop.Item it, Cosmetic kind, Vector2 at, Vector2 size, float cell, float text)
    {
        bool have = Shop.Owns(P, it), on = Shop.Equipped(P, kind) == it.Key, prize = !have && !Shop.Sold(it), frame = kind == Cosmetic.Frame; float y = at.Y + size.Y + 6;
        if (on)
        {
            float tw = Math.Min(size.X * 0.94f, 128), th = text * 1.7f; var tab = new Control { Position = at + new Vector2((size.X - tw) / 2, size.Y - 10 - (frame ? size.X * 0.03f : 0)), Size = new Vector2(tw, th + 10), MouseFilter = MouseFilterEnum.Ignore };
            host.AddChild(tab); tab.Draw += () => tab.DrawStyleBox(tabBox, new Rect2(Vector2.Zero, tab.Size)); Exact(tab, "EQUIPPED", BodyBold, text * 0.86f, new Color(0.14f, 0.09f, 0.02f), new Rect2(4, 9, tw - 8, th));
            y += th - 4;
        }
        if (frame) { var f = UI.Cosmetics.Framed(Avatar, it.Key, size.X); f.Position = at; if (prize) { ((CanvasItem)f.GetChild(1)).Material = Dulled(1, 0.5f); ((CanvasItem)f.GetChild(2)).Material = Dulled(); } host.AddChild(f); }
        else
        {
            Hang(host, new Rect2(at, size));
            var p = Pic(host, kind == Cosmetic.Mat ? UI.Cosmetics.MatPreview(it.Key) : UI.Cosmetics.Back(it.Key, 256), at, size);
            bool mat = kind == Cosmetic.Mat; if (prize) p.Material = Dulled(size.X / size.Y, mat ? 0.04f : 0); else if (mat) p.Material = Kit.RoundedMat(size.X / size.Y, 0.04f);
        }
        var r = new Rect2(at.X + size.X / 2 - cell / 2, y, cell, text * 1.45f);
        string name = Lang.Cosmetic(it.Name).ToUpperInvariant(); int least = TouchInput.Phone ? 14 : 11; Label l;
        if (BodyBold.GetStringSize(name, HorizontalAlignment.Left, -1, least).X <= cell) l = Exact(host, name, Tight, text, StageInk, r);
        else   // too long even at its smallest (Indonesian): two lines
        {
            float two = BodyBold.GetHeight(least) * 2; l = Lines(Kit.Put(host, name, BodyBold, least, StageInk, r.Position, new Vector2(cell, two), HorizontalAlignment.Center), cell, two); l.MouseFilter = MouseFilterEnum.Ignore;
            r.Position += new Vector2(0, two - text * 1.4f);
        }
        Edged(l, new Color(1, 0.98f, 0.93f, 0.8f), 5);
        if (!have) Edged(Exact(host, prize ? "PRIZE" : Lang.F("{0:N0} DP", it.Price), BodyBold, text, new Color(0.5f, 0.3f, 0.02f), new Rect2(r.Position + new Vector2(0, text * 1.4f), r.Size)), new Color(1, 0.98f, 0.93f, 0.8f), 5);
    }

    void Cosmetics(Cosmetic kind)
    {
        var all = Sorted(kind); bool mat = kind == Cosmetic.Mat, frame = kind == Cosmetic.Frame;
        var (cols, rows, tw, dy) = mat ? (3, 3, 300f, 300f) : frame ? (5, 3, 160f, 290f) : (6, 3, 124f, 296f);
        tw *= mat ? Math.Min(Sx, Sy) : Sy; float th = mat ? tw / UI.Cosmetics.MatAspect : frame ? tw : tw * 1.458f, dx = cols > 1 ? (Wide - tw) / (cols - 1) : 0;
        var pick = all.First(it => it.Key == Shop.Equipped(P, kind)); Panel? ring = null;
        void Light(Control host, Vector2 at) { if (ring != null && IsInstanceValid(ring)) { ring.GetParent()?.RemoveChild(ring); ring.QueueFree(); } ring = Ring(host, new Rect2(at, new Vector2(tw, th)), frame); host.MoveChild(ring, 0); }
        Paged(page, new Rect2(HeadX, 166 * Sy, Wide, 888 * Sy), all.Count, cols, rows, new Vector2(dx, dy * Sy), (i, host, at) =>
        {
            var it = all[i];
            Hung(host, it, kind, at, new Vector2(tw, th), Math.Min(dx - 2, tw + 60), 16);
            if (it == pick) Light(host, at);
            var hit = new Control { Position = at, Size = new Vector2(tw, th), TooltipText = Lang.Cosmetic(it.Name) };
            host.AddChild(hit);
            var pic = host.GetChildren().OfType<Control>().Last(c => c != hit && c is not Label); pic.PivotOffset = new Vector2(tw, th) / 2;
            Click(hit, () => { if (it == pick) return; UiSound(false); pick = it; Light(host, at); Late.While(() => Preview(it, kind)); }, h => { if (IsInstanceValid(pic)) pic.Scale = h ? new Vector2(1.04f, 1.04f) : Vector2.One; });   // the page may have been built again under the mouse
        }, default, pager: turn => StonePager(page, new Vector2(HeadX + Wide / 2, 1140 * Sy), turn));
        Exact(page, Lang.F("OWNED {0} / {1}", all.Count(it => Shop.Owns(P, it)), all.Count), Title, 16, StoneInk, new Rect2(HeadX, 1120 * Sy, Wide / 3, 40), HorizontalAlignment.Left);
        Preview(pick, kind);
        if (Film.On) FilmItems(all, kind);
    }

    /// The picked one large at `at`; a playmat hangs in the frame.
    void Large(Control host, Shop.Item it, Cosmetic kind, Rect2 at)
    {
        if (kind == Cosmetic.Frame) { var f = UI.Cosmetics.Framed(Avatar, it.Key, at.Size.X); f.Position = at.Position; host.AddChild(f); return; }
        bool mat = kind == Cosmetic.Mat;
        if (mat) Gilded(host, at, TouchInput.Phone ? 0.8f : Sy); else Shadow(host, at.Position, at.Size, 0.6f, new Color(0.02f, 0.02f, 0.1f), new Vector2(4, 10));
        var pic = Pic(host, mat ? UI.Cosmetics.MatPreview(it.Key) : UI.Cosmetics.Back(it.Key), at.Position, at.Size);
        if (!mat) pic.Material = UI.Cosmetics.RoundCard();
    }

    void Preview(Shop.Item it, Cosmetic kind)
    {
        var host = Night(); bool mat = kind == Cosmetic.Mat, have = Shop.Owns(P, it);
        float w = (mat ? 520 : kind == Cosmetic.Frame ? 430 : 390) * Sy, h = mat ? w / UI.Cosmetics.MatAspect : kind == Cosmetic.Frame ? w : w * 1.458f, y = (mat ? 262 : kind == Cosmetic.Frame ? 206 : 176) * Sy;
        Large(host, it, kind, new Rect2(C - w / 2, y, w, h));
        NightText(host, Lang.Cosmetic(it.Name).ToUpperInvariant(), Title, 36, NightGold, new Rect2(C - 290 * Sx, y + h + (mat ? 40 : 20) * Sy, 580 * Sx, 48));
        void Again() { Show(tab); Preview(it, kind); }
        if (Shop.Equipped(P, kind) == it.Key) NightText(host, "EQUIPPED", Title, 28, NightGold, Line(1110, 48));
        else if (have) Solid(host, new Rect2(C - 150, 1134 * Sy - 37, 300, 74), "EQUIP", () => { if (Shop.Equip(P, it)) { Session.Save(); Again(); } }, true);
        // prizes are earned, never sold: say where from
        else if (!Shop.Sold(it))
        {
            NightText(host, Shop.EarnedBy(it) != null ? "A prize, never for sale. Achievement:" : "A prize, never for sale.", Body, 21, Night1, Line(960, 28));
            NightText(host, Shop.EarnedBy(it) is { } a ? Lang.Tr(a.Name) : "WIN A TOURNAMENT TO EARN IT", Title, 30, NightGold, Line(992, 44));
        }
        else Pay(host, it.Price, () => { if (Shop.Buy(P, it)) { Bought(); Again(); } });
    }
}
