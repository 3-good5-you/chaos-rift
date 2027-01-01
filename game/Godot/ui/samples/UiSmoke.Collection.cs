using Godot;
using PoC.Engine;
using Cosmetic = PoC.Engine.Shop.Cosmetic;

namespace PoC.Game.UI;

/// `--collection [--part=cards|items|speed] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless; each run its own APPDATA): the
/// COLLECTION with real presses through the viewport: search, filters, sort, pages, buying a card, not enough DP, all three, a long text, buying
/// and equipping a card back, a playmat and a frame, a prize that can't be bought. `speed`: what a page, a pick and a tab cost.
public partial class UiSmoke
{
    static List<string> Staged() => new[] { "curtain_day.jpg", "curtain_night.jpg", "curtain_phone_day.jpg", "curtain_phone_night.jpg", "curtain_lamp.webp", "curtain_frame.webp", "curtain_red.webp", "signs.webp" }.Where(f => ResourceLoader.HasCached("res://assets/regular/" + f)).ToList();

    /// Your cards: every third one once, a few NEW, 5,000 DP, the free cosmetics and one more of each kind.
    static void SomeCards()
    {
        var p = Session.Profile; var all = CardDb.Shared.ByIdx.Values.Where(d => d.PackMask != 0 && CardDb.Shared.Canon(d.Idx) == d.Idx).OrderBy(d => d.Name).ToList();
        p.Owned.Clear(); p.Fresh.Clear(); p.Seen.Clear(); for (int i = 0; i < all.Count; i += 3) p.Owned[all[i].Idx] = 1;
        p.Fresh.Add(all[3].Idx); p.Dp = 5000;
        p.Mats.Clear(); p.Backs.Clear(); p.Frames.Clear(); p.Mats.Add("tide"); p.Backs.Add("06_water"); p.Frames.Add("water"); p.Mat = Shop.DefaultMat; p.Back = Shop.DefaultBack; p.Frame = Shop.DefaultFrame;
    }

    async Task StageRun()
    {
        Shape(); string part = Demo.Arg("part") ?? "";
        await Go("res://ui/MainMenu.tscn"); await Wait(1); Lan.Close(); Session.ClearMode(); SomeCards();
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        if (part == "speed") { await StageSpeed(); return; }
        await Go("res://ui/CardList.tscn"); await Wait(0.8);
        Check(Staged().Count(f => f.EndsWith(".jpg")) == 2 && Staged().All(f => !f.EndsWith(".jpg") || f.Contains("phone") == TouchInput.Phone) && Shrined().All(f => f == "signs.webp"), $"only this place's pictures are in memory ({string.Join(" ", Staged())})");
        if (part is "" or "cards") await StageCards();
        if (part is "" or "items") await StageItems();
        // the back pennant, in the corner every back button has
        var at = Clickables().Last(c => c.Name == "Back").GetGlobalRect(); Check(at.HasPoint(new Vector2(TouchInput.Phone ? 82 : 70, TouchInput.Phone ? 56 : 82)), $"the way back is where it always is ({at})");
        await Press(at.GetCenter()); await Until(() => Scene is MainMenu); await Wait(1.5); Check(Scene is MainMenu, "and leads back"); Check(Staged().Count == 0, $"every painting is let go ({string.Join(" ", Staged())})");
    }

    /// One notch down, let go again (else the next press goes to what the wheel was over).
    void Roll(Vector2 at) { Mouse(at, true, MouseButton.WheelDown); Mouse(at, false, MouseButton.WheelDown); }

    void StageLook(string what) { Texts(what, 4); if (!Sheet()) Taps(what, TouchInput.Phone ? 0.6f : 0.638f, TouchInput.Phone ? 0.555f : 0.612f); }
    string StageTail => (TouchInput.Phone ? OS.GetCmdlineUserArgs().Contains("--wide") ? "_tablet" : "_phone" : "") + "_" + Lang.Code;
    bool Told(string s) => Labels().Any(l => !l.IsQueuedForDeletion() && l.IsVisibleInTree() && l.Text == s);
    Control? Buy() => Clickables().LastOrDefault(c => !c.IsQueuedForDeletion() && c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Split("  ·  ")[0] == (TouchInput.Phone ? Lang.Tr("BUY") : "BUY")));
    string Dp() => ((Label)Get(Scene, "dp")!).Text;
    async Task BuyIt(bool sure = true)
    {
        await Press(Buy()!.GetGlobalRect().GetCenter()); if (!TouchInput.Phone) return;
        Check(Sheet() && Find("CANCEL") != null, "a phone asks first"); Texts("the question", 2); await Shot("co_question" + StageTail);
        await Press(At(sure ? "BUY" : "CANCEL")); Check(!Sheet(), "and closes the question"); await Wait(0.3);
    }

    async Task StageCards()
    {
        bool ph = TouchInput.Phone; var p = Session.Profile; var all = (List<CardData>)Get(Scene, "cards")!;
        object G() => Get(Scene, ph ? "grid" : "browser")!;
        CardData? Sel() => (CardData?)Get(G(), "Selected");
        int Count() => ph ? ((List<CardData>)Get(G(), "list")!).Count : ((RiftMenu.CardBrowser)G()).Count;
        List<(CardData D, Control Card, Control Hit)> Tiles()
        {
            var t = Get(G(), "tiles")!; var l = ph ? ((Dictionary<Control, List<(CardData, Control, Control)>>)t).Values.SelectMany(x => x) : (IEnumerable<(CardData, Control, Control)>)t;
            var view = new Rect2(0, ph ? 212 : 0, GetViewport().GetVisibleRect().Size.X, GetViewport().GetVisibleRect().Size.Y * (ph ? 0.89f : 1)); return l.Where(x => IsInstanceValid(x.Item3) && view.Encloses(x.Item3.GetGlobalRect())).Select(x => (x.Item1, x.Item2, x.Item3)).ToList();
        }
        string Yours() => Lang.F("{0:N0} CARDS", Count()) + "  ·  " + Lang.F("{0:N0} OWNED", ((IEnumerable<CardData>)Get(G(), "list")!).Count(c => p.Count(c.Idx) > 0));
        Check(all.Count == all.Distinct().Count() && Count() == all.Count && Told(Yours()), $"every card is there: {Yours()}"); Check(Dp() == Lang.F("{0:N0} DP", 5000), $"the DP: {Dp()}");
        StageLook("cards"); await Shot("co_cards" + StageTail);
        Check(Tiles().Count(t => p.Count(t.D.Idx) == 0) > 3 && Tiles().All(t => t.Card.GetChildren().OfType<TextureRect>().Last().Material != null == (p.Count(t.D.Idx) == 0)), "the ones you don't own are dull, yours are not");
        Check(Tiles().All(t => t.Card.HasMeta("ring") == (t.D == Sel())), "only the picked one has the ring");
        // picking: the list stays, the card hangs in the frame
        var other = Tiles().First(t => t.D != Sel() && p.Count(t.D.Idx) == 0 && Shop.Price(t.D) * 3 < 4000); var node = other.Card;
        await Press(other.Hit.GetGlobalRect().GetCenter()); Check(Sel() == other.D && (Told(other.D.Name.ToUpperInvariant()) || Told(Lang.Tr(other.D.Name.ToUpperInvariant()))) && IsInstanceValid(node) && node.HasMeta("ring"), $"a press picks {other.D.Name}"); StageLook("picked, not owned"); await Shot("co_not_owned" + StageTail);
        // buying: one copy per press, three at most
        int dp = p.Dp, price = Shop.Price(other.D), yours = p.Owned.Count(x => x.Value > 0);
        if (ph) { await BuyIt(false); Check(p.Dp == dp && p.Count(other.D.Idx) == 0, "CANCEL buys nothing"); await Press(Buy()!.GetGlobalRect().GetCenter()); Call("OnBack"); await Wait(0.3); Check(Scene is CardList && !Sheet() && p.Dp == dp, "back closes the question too"); }
        for (int n = 1; n <= 3; n++)
        {
            Check(Told(Lang.F("{0:N0} DP", price)) || ph && Buy() != null, $"its price: {price}");
            await BuyIt(); Check(p.Count(other.D.Idx) == n && p.Dp == dp - n * price && Dp() == Lang.F("{0:N0} DP", p.Dp) && Told(Lang.F("You own {0} of 3", n)), $"BUY: {n} of 3, {Dp()} left"); if (n == 1) { Check(Told(Yours()) && p.Owned.Count(x => x.Value > 0) == yours + 1, $"the count: {Yours()}"); await Shot("co_bought" + StageTail); }
            Check(Tiles().Where(t => t.D == other.D).All(t => t.Card.GetChildren().OfType<TextureRect>().Last().Material == null), "it isn't dull any more"); await Wait(1.3);
        }
        Check(Told(Lang.Tr("YOU HAVE ALL THREE")) || Told("YOU HAVE ALL THREE"), "YOU HAVE ALL THREE"); Check(Buy() == null && !Shop.Buy(p, other.D), "and no BUY"); StageLook("all three"); await Shot("co_all_three" + StageTail);
        // not enough DP
        p.Dp = 40; var dear = Tiles().First(t => p.Count(t.D.Idx) == 0); await Press(dear.Hit.GetGlobalRect().GetCenter());
        Check(Labels().Any(l => l.IsVisibleInTree() && (l.Text.Contains("NOT ENOUGH DP") || l.Text.Contains(Lang.Tr("NOT ENOUGH DP")))) && Buy() == null && !Shop.Buy(p, dear.D) && p.Dp == 40, "NOT ENOUGH DP, no BUY"); StageLook("not enough"); await Shot("co_not_enough" + StageTail); p.Dp = 5000;
        // NEW goes when you look at it
        var fresh = CardDb.Shared.Get(p.Fresh.FirstOrDefault(-1) is var f and >= 0 ? f : all[0].Idx); Do(Scene, ph ? "PDetail" : "Detail", fresh); await Wait(0.2); Check(!p.Fresh.Contains(fresh.Idx), "NEW goes once you look at the card");
        if (ph) await StagePhone(G, Count, Sel, all); else await StageSearch(Sel, Tiles, all);
    }

    async Task StageSearch(Func<CardData?> sel, Func<List<(CardData D, Control Card, Control Hit)>> tiles, List<CardData> all)
    {
        var b = (RiftMenu.CardBrowser)Get(Scene, "browser")!; var view = GetViewport().GetVisibleRect().Size;
        Vector2 Start(string w) => Clickables().First(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr(w)))).GetGlobalRect().GetCenter();
        await Press(At("SPELL")); Check(b.Q.Kind == Kind.Spell && b.Count == all.Count(c => c.Kind == Kind.Spell), $"SPELL ({b.Count})");
        await Press(Start("FILTERS")); StageLook("spell filters"); await Press(At(Lang.Tr("Equip").ToUpperInvariant())); Check(b.Q.Frame == "Equip" && b.Count > 0, $"EQUIP ({b.Count})");
        await Press(At("MONSTER")); await Press(Clickables().First(c => c.TooltipText == "LIGHT").GetGlobalRect().GetCenter()); await Press(At(Lang.Tr("Normal").ToUpperInvariant())); Check(b.Q is { Attribute: "LIGHT", Frame: "Normal" } && b.Count > 0, $"LIGHT, NORMAL ({b.Count})");
        await Press(Clickables().First(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr("TYPE") + ":"))).GetGlobalRect().GetCenter()); await Shot("co_types" + StageTail);
        await Press(Labels().Last(l => l.Text == Lang.Tr("Dragon")).GetGlobalRect().GetCenter()); Check(b.Q.Race == "Dragon" && b.Count > 0, $"Dragon ({b.Count})"); StageLook("3 filters"); await Shot("co_filters" + StageTail);
        await Press(At("CLEAR FILTERS")); Check(b.Q.Extra == 0, "CLEAR FILTERS"); await Press(Start("FILTERS")); await Press(At("ALL")); Check(b.Count == all.Count, "ALL");
        var box = Scene.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(e => !e.IsQueuedForDeletion()); await Press(box.GetGlobalRect().GetCenter());
        foreach (char ch in "kuri") GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = ch, Keycode = (Key)char.ToUpperInvariant(ch) }, true);
        await Wait(0.3); Check(b.Q.Text == "kuri" && b.Count is > 0 and < 60, $"typing searches ({b.Count})"); await Shot("co_search" + StageTail); box.Text = ""; box.EmitSignal(LineEdit.SignalName.TextChanged, ""); await Wait(0.2); Check(b.Count == all.Count, "emptied: all again");
        // sort: NAME, PRICE, ATK, DEF, LEVEL
        List<CardData> L() => (List<CardData>)Get(b, "list")!; Vector2 Sort() => Clickables().First(c => c.TooltipText == "Sort").GetGlobalRect().GetCenter(); bool Falls(Func<CardData, int> of) => L().Zip(L().Skip(1)).All(x => of(x.First) >= of(x.Second));
        await Press(Sort()); Check(b.Sort == 1 && Falls(Shop.Price), $"by PRICE: {L()[0].Name}, {Shop.Price(L()[0])}"); StageLook("by price");
        await Press(Sort()); Check(b.Sort == 2 && Falls(c => c.IsMonster ? c.Atk : -1), "by ATK"); await Press(Sort()); Check(Falls(c => c.IsMonster ? c.Def : -1), "by DEF"); await Press(Sort()); Check(Falls(c => c.IsMonster ? c.Level : -1), "by LEVEL"); await Press(Sort()); Check(b.Sort == 0, "by NAME again");
        // pages: the flags and the wheel; on the first page the left one rests
        Vector2 Flag(int dir) => new(118 + 505 * view.X / 1920 + dir * 88, 1140 * view.Y / 1200);
        await Press(Flag(-1)); Check(b.Page == 0, "no page before the first"); await Press(Flag(1)); Check(b.Page == 1, "the flag turns the page"); await Press(Flag(-1)); Check(b.Page == 0, "and back");
        var on = new Vector2(view.X * 0.2f, view.Y * 0.5f); Move(on); Roll(on); await Wait(0.3); Check(b.Page == 1, "the wheel turns the page"); StageLook("page 2");
        // a long text: the wheel over the picked card scrolls it, over another one it turns the page
        while (!tiles().Any(t => Lang.Desc(t.D).Length > 480) && b.Page < 60) { b.Page++; b.BuildGrid(); }
        await Wait(0.2); var far = tiles().First(t => Lang.Desc(t.D).Length > 480); await Press(far.Hit.GetGlobalRect().GetCenter()); await Wait(0.4); StageLook("long text"); await Shot("co_long" + StageTail);
        var r = (ScrollContainer)Get(Scene, "reader")!; int page = b.Page; at(); Roll(far.Hit.GetGlobalRect().GetCenter()); await Wait(0.2); Check(r.ScrollVertical > 0 && b.Page == page, $"the wheel over the picked card reads on ({r.ScrollVertical}; over {((CardData?)Get(Scene, "over"))?.Name}, picked {sel()?.Name}, {GetViewport().GuiGetHoveredControl()?.GetPath()})");
        var hung = new Vector2(view.X - 370 * Math.Max(view.X / 1920, view.Y / 1200), view.Y * 0.3f); int was = r.ScrollVertical; Move(hung); Roll(hung); await Wait(0.2); Check(r.ScrollVertical > was || r.ScrollVertical + r.Size.Y >= r.GetVScrollBar().MaxValue - 1, $"and over the big one ({was} to {r.ScrollVertical})");
        var third = tiles().First(t => t.D != far.D).Hit.GetGlobalRect().GetCenter(); Move(third); await Wait(0.6); Roll(third); await Wait(0.3); Check(b.Page == page + 1, "over another card it turns the page");
        void at() => Move(far.Hit.GetGlobalRect().GetCenter());
    }

    async Task StagePhone(Func<object> grid, Func<int> count, Func<CardData?> sel, List<CardData> all)
    {
        var sc = (ScrollContainer)Get(grid(), "Scroll")!; sc.ScrollVertical = 2400; await Wait(0.3); StageLook("scrolled"); await Shot("co_scrolled" + StageTail);
        await Press(Clickables().First(c => c.GetChildren().Count > 0 && HasText(c, "FILTERS")).GetGlobalRect().GetCenter()); Check(Sheet(), "FILTERS opens the sheet"); Texts("filter sheet", 4); await Shot("co_filters" + StageTail);
        await Press(At("TRAP")); await Wait(0.2); var show = Clickables().Last(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == Lang.F("SHOW {0:N0} CARDS", all.Count(x => x.IsTrap)))); await Press(show.GetGlobalRect().GetCenter()); await Wait(0.4);
        Check(!Sheet() && count() == all.Count(x => x.IsTrap) && Told($"{Lang.Tr("FILTERS")}  1"), $"TRAP ({count()})"); StageLook("traps");
        var long_ = all.Where(c => c.IsTrap).MaxBy(c => Lang.Desc(c).Length)!; Do(Scene, "PDetail", long_); await Wait(0.4); var r = (ScrollContainer)Get(Scene, "reader")!; Check(r.GetVScrollBar().MaxValue > r.Size.Y, "a long text scrolls, the letters stay"); await Shot("co_long" + StageTail);
    }

    async Task StageItems()
    {
        bool ph = TouchInput.Phone; var p = Session.Profile;
        foreach (var (kind, word) in new[] { (Cosmetic.Back, ph ? "BACKS" : "CARD BACKS"), (Cosmetic.Mat, ph ? "MATS" : "PLAYMATS"), (Cosmetic.Frame, "FRAMES") })
        {
            p.Dp = 9000; await Press(At(word)); await Wait(0.8); string k = kind.ToString(); int Mine() => Shop.All(kind).Count(i => Shop.Owns(p, i));
            Check(Told(Lang.F("OWNED {0} / {1}", 2, Shop.All(kind).Length)) && Told("EQUIPPED") && Dp() == Lang.F("{0:N0} DP", 9000), $"{word}: 2 are yours, one is equipped"); StageLook(word); await Shot("co_" + k + StageTail);
            async Task Pick(Shop.Item it)
            {
                string name = Lang.Cosmetic(it.Name).ToUpperInvariant();
                for (int i = 0; i < 12; i++)
                {
                    var l = Labels().FirstOrDefault(x => !x.IsQueuedForDeletion() && x.Text == name && x.GetGlobalRect().GetCenter().X < GetViewport().GetVisibleRect().Size.X * 0.56f);
                    if (l != null)
                    {
                        if (ph) { for (Node? n = l; n != null; n = n.GetParent()) if (n is ScrollContainer s) { s.ScrollVertical += (int)(l.GetGlobalRect().Position.Y - 480); break; } await Wait(0.2); }
                        await Press(l.GetGlobalRect().GetCenter() - new Vector2(0, 70)); await Wait(0.5); return;
                    }
                    var at = new Vector2(400, 500); Move(at); Roll(at); await Wait(0.25);
                }
                Check(false, $"found {name}");
            }
            // yours: EQUIP
            var mine = Shop.All(kind).First(i => i.Price > 0 && Shop.Owns(p, i)); await Pick(mine); Check(Find("EQUIP") != null && Buy() == null, $"{mine.Name} is yours: EQUIP"); await Press(At("EQUIP")); await Wait(0.6); Check(Shop.Equipped(p, kind) == mine.Key && Find("EQUIP") == null, "equipped");
            // for sale: BUY, then EQUIP
            var want = Shop.All(kind).Where(i => Shop.Sold(i) && !Shop.Owns(p, i)).OrderBy(i => i.Price).Skip(1).First(); await Pick(want); StageLook("for sale"); int dp = p.Dp;
            if (ph) { await BuyIt(false); Check(p.Dp == dp && !Shop.Owns(p, want), "CANCEL buys nothing"); }
            await BuyIt(); await Wait(0.6); Check(Shop.Owns(p, want) && p.Dp == dp - want.Price && Dp() == Lang.F("{0:N0} DP", p.Dp) && Mine() == 3 && Told(Lang.F("OWNED {0} / {1}", 3, Shop.All(kind).Length)), $"bought {want.Name}: {Dp()} left"); Check(Find("EQUIP") != null && Shop.Equipped(p, kind) == mine.Key, "not equipped by itself"); await Wait(1.3); StageLook("bought");
            await Press(At("EQUIP")); await Wait(0.6); Check(Shop.Equipped(p, kind) == want.Key, $"{want.Name} equipped");
            // not enough
            p.Dp = 10; var dear = Shop.All(kind).Where(i => Shop.Sold(i) && !Shop.Owns(p, i)).OrderBy(i => i.Price).First(); await Pick(dear); Check(Buy() == null && Labels().Any(l => l.IsVisibleInTree() && l.Text.Contains(ph ? Lang.Tr("NOT ENOUGH DP") : "NOT ENOUGH DP")) && !Shop.Buy(p, dear), $"{dear.Name}: NOT ENOUGH DP"); StageLook("not enough"); p.Dp = 99999;
            // a prize
            var prize = Shop.All(kind).Last(i => !Shop.Sold(i) && i.Price != 0 && !Shop.Owns(p, i)); await Pick(prize); Check(Buy() == null && Find("EQUIP") == null && Told(Lang.Tr(Shop.EarnedBy(prize)!.Name)) && !Shop.Buy(p, prize) && !Shop.Equip(p, prize) && !Shop.Owns(p, prize), $"{prize.Name} can't be bought, it names {Shop.EarnedBy(prize)!.Name}"); StageLook("a prize"); await Shot("co_prize_" + k + StageTail);
        }
        await Press(At("CARDS")); await Wait(0.8); Check(Get(Scene, "tab") as string == "cards" && Clickables().Any(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith("FILTERS") || l.Text.StartsWith(Lang.Tr("FILTERS")))), "back to CARDS");
    }

    /// Runs on the screen before this one too (its methods had the same names).
    async Task StageSpeed()
    {
        bool ph = TouchInput.Phone; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        await Go("res://ui/CardList.tscn"); await Wait(2.5); GD.Print($"SPEED collection open: textures {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576:0} MB"); var all = ((List<CardData>)Get(Scene, "cards")!).Where(c => Session.Profile.Count(c.Idx) > 0).Take(60).ToList();
        if (ph) { var sc = (ScrollContainer)Get(Get(Scene, "grid")!, "Scroll")!; await Measure("collection, swipe", 150, i => sc.ScrollVertical += 90); sc.ScrollVertical = 0; await Wait(0.5); }
        else await Measure("collection, page turned", 40, _ => Do(Get(Scene, "browser")!, "Turn", 1));
        await Measure("collection, another card picked", 40, i => { if (ph) { Do(Scene, "PDetail", all[i]); return; } var b = Get(Scene, "browser")!; if (b.GetType().GetField("Yours") == null) { b.GetType().GetField("Selected")!.SetValue(b, all[i]); Do(Scene, "Detail", all[i]); Do(b, "BuildGrid"); } else Do(Scene, "Detail", all[i]); });
        foreach (var to in new[] { "backs", "mats", "frames", "cards" })   // each from the one before, the first time not counted (its pictures are read)
        {
            string from = to == "cards" ? "backs" : "cards"; void Turn(string k) { if (ph) { Scene.GetType().GetField("tab", AnyOf)!.SetValue(Scene, k); Do(Scene, "PhoneBuild"); } else Do(Scene, "Show", k); }
            Turn(to); await Wait(0.6); Turn(from); await Wait(0.4);
            await Measure($"collection, tab {to} (every other one, {from})", 24, i => Turn(i % 2 == 0 ? to : from));
        }
    }
}
