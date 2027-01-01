using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--rivaldecks [--part=decks|rivals|lan|duel] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless): RIVAL DECKS in
/// Grandpa's shop through the real classes: every duelist's box and every one of their decks, every rival at the counter with
/// their place in the window, that every text fits, the lists and their painted shelves move together, LAN's one step, a
/// whole match with its pay (RivalDecksRun), and that no painting stays in memory.
public partial class UiSmoke
{
    async Task ShopRun()
    {
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = ph ? new Vector2I(wide ? 1152 : 1600, 720) : new Vector2I(1920, wide ? 1200 : 1080); }
        string part = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part="))?[7..] ?? "", tail = ph ? "_phone" : "";
        await Go("res://ui/MainMenu.tscn");
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        if (part is "" or "duel") await RivalDecksRun();
        Godot.Engine.TimeScale = 4;   // nothing below depends on real time
        async Task Until(Func<bool> ok) { for (int i = 0; i < 80 && !ok(); i++) await Wait(0.25); }
        var view = GetViewport().GetVisibleRect().Size;
        string[] files = { "shop/strip_day.jpg", "shop/strip_night.jpg", "shop/strip_night_phone.jpg", "shop/shelf.jpg", "shop/case.jpg", "shop/case_phone.jpg", "shop/counter.jpg", "shop/window.webp", "shop/window_phone.webp", "shop/boxes.webp", "shop/tags.webp" };
        List<string> Shop() => files.Where(f => ResourceLoader.HasCached("res://assets/" + f)).ToList();
        var views = Session.Roster.Select(r => RiftMenu.ViewOf(r.File)).Distinct().ToList();
        List<string> Views() => views.Where(v => ResourceLoader.HasCached($"res://assets/regular/{v}_night.jpg")).ToList();
        float Param(string n) => typeof(RiftMenu).GetField("bg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Scene) is ShaderMaterial m ? m.GetShaderParameter(n).AsSingle() : -1;
        List<ScrollContainer> Lists() => Scene.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(s => !s.IsQueuedForDeletion() && !s.GetParent().IsQueuedForDeletion()).ToList();
        Control? Inside(ScrollContainer s, string text) => Clickables().FirstOrDefault(c => s.IsAncestorOf(c) && (HasText(c, text) || HasText(c, Lang.Tr(text))));
        int Gold(ScrollContainer s) => s.FindChildren("*", "NinePatchRect", true, false).OfType<NinePatchRect>().Count(t => t.RegionRect.Position.Y == 96);
        // every tag's words stay on it, and no picked box covers a tag of the row above
        void Tags(string where)
        {
            var tags = Scene.FindChildren("*", "NinePatchRect", true, false).OfType<NinePatchRect>().Where(t => t.IsVisibleInTree() && !t.IsQueuedForDeletion()).ToList();
            var bad = tags.Where(t => { var l = t.GetParent().GetChildren().OfType<Label>().FirstOrDefault(l => l.GetGlobalRect().Intersects(t.GetGlobalRect().Grow(-8)));
                return l == null || !t.GetGlobalRect().Encloses(l.GetGlobalRect().GrowIndividual(-1, -4, -1, -4)) || l.AutowrapMode == TextServer.AutowrapMode.Off && l.GetThemeFont("font").GetStringSize(Lang.Tr(l.Text), HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X > l.Size.X + 1; }).ToList();
            Check(tags.Count > 10 && bad.Count == 0, $"{where}: {tags.Count} tags hold their words {string.Join(", ", bad.Select(t => t.GetParent().GetChildren().OfType<Label>().FirstOrDefault() is { } l ? $"{l.Text} {l.GetGlobalRect()} in {t.GetGlobalRect()} x{l.Scale.X:0.00} {l.GetLineCount()} lines" : "?"))}");
            var shelf = Lists()[0]; var rim = shelf.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Where(t => t.IsVisibleInTree() && t.GetIndex() == 0 && t.GetParent().GetChildCount() == 2 && t.GetParent().GetParent().GetParent() is Control g && shelf.IsAncestorOf(g)).Select(t => t.GetGlobalRect()).FirstOrDefault();
            Check(rim.Size.X > 0 && !tags.Any(t => shelf.IsAncestorOf(t) && t.GetGlobalRect().Grow(-8) is var g && g.End.Y < rim.GetCenter().Y && g.Intersects(rim)), $"{where}: the picked box covers no tag");
        }
        async Task Open(int step) { await Go("res://ui/RivalDecks.tscn"); await Wait(1); if (step == 2) { await Tap("NEXT"); await Wait(1.5); } }

        if (part is "" or "decks")
        {
            await Open(1);
            Check(Session.Roster.All(r => ResourceLoader.Exists($"res://assets/regular/{RiftMenu.ViewOf(r.File)}_night.jpg")) && !views.Contains("town"), $"the window has a view for everyone ({views.Count}), never the shop itself");
            int most = 0;
            foreach (var r in Session.Roster)
            {
                string who = r.Name.ToUpperInvariant();
                var ds = CardDb.Shared.RivalDecks.Where(d => d.Rival == r.File).ToList();
                if (Inside(Lists()[0], who) is not { } box) { Check(false, $"{who} has a deck box"); continue; }
                Click(box); await Wait(0.8);
                var shelf = Lists()[0]; var glass = Lists()[1];
                int tiles = Clickables().Count(c => glass.IsAncestorOf(c));
                Check(tiles == ds.Count && ds.All(d => Inside(glass, Lang.Tr(d.Name.ToUpperInvariant())) != null), $"{who}: {tiles} of {ds.Count} decks in the glass counter, each with its name");
                Check(Gold(shelf) == 1 && Gold(glass) == 1, $"{who}: one box and one deck picked");
                Check(!Labels().Any(l => l.IsVisibleInTree() && System.Text.RegularExpressions.Regex.IsMatch(l.Text, Lang.Tr("LEVEL") + @"\s*\d")), $"{who}: no level told");
                Tags(who);
                for (int at = 0; ; at += (int)glass.Size.Y / 2)   // the whole list, half a view at a time
                {
                    glass.ScrollVertical = at; await Wait(0.15);
                    Texts($"decks, {who} at {at}", 8);
                    if (at >= glass.GetVScrollBar().MaxValue - glass.Size.Y) break;
                }
                Check(Math.Abs(Param("glass_y") - glass.ScrollVertical) < 1.5f, $"{who}: the glass rows move with the decks ({Param("glass_y")} / {glass.ScrollVertical})");
                if (ds.Count > most) { most = ds.Count; var last = Clickables().Last(c => glass.IsAncestorOf(c)); int was = glass.ScrollVertical; Click(last); await Wait(0.2); Check(Gold(glass) == 1 && glass.ScrollVertical == was, $"{who}: picking the last deck keeps the list where it is"); }
                if (r.File is "yugi" or "kaiba" or "paradox") { glass.ScrollVertical = 0; await Wait(0.3); await Shot("rd_1_" + r.File + tail); }
            }
            var sh = Lists()[0];
            for (int at = 0; ; at += 150) { sh.ScrollVertical = at; await Wait(0.15); Texts($"shelf at {at}", 8); if (at >= sh.GetVScrollBar().MaxValue - sh.Size.Y) break; }
            Check(Math.Abs(Param("shelf_y") - sh.ScrollVertical) < 1.5f, $"the painted shelf moves with the boxes ({Param("shelf_y")} / {sh.ScrollVertical})");
            await Shot("rd_1_end" + tail);
        }
        if (part is "" or "rivals")
        {
            await Open(2);
            Check(Labels().Any(l => l.Text == "YOUR RIVAL") && Labels().Any(l => l.Text == "YOU PLAY"), "NEXT goes to the rival, your deck in sight");
            float Rim(TextureRect t) => t.Material is ShaderMaterial m && m.GetShaderParameter("rim").VariantType == Variant.Type.Float ? m.GetShaderParameter("rim").AsSingle() : 0;
            float ledge = view.Y * (ph ? 0.65f : 868f / 1200), crack = view.X * (ph ? 0.45f : 0.48f);
            foreach (var r in Session.Roster)
            {
                string who = r.Name.ToUpperInvariant();
                if (Inside(Lists()[0], who) is not { } box) { Check(false, $"{who} has a deck box"); continue; }
                Click(box); await Wait(1.6); await Until(() => Views().Count == 1);
                Texts("rival, " + who, 10);
                var man = Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().LastOrDefault(t => t.IsVisibleInTree() && Rim(t) > 0)?.GetGlobalRect() ?? default;
                Check(man.End.Y >= ledge + 8 && man.Position.Y >= view.Y * 0.03f && man.Position.X >= crack && man.End.X <= view.X * 1.04f && man.Size.X > view.X * 0.1f, $"{who} stands at the counter ({man}, ledge {ledge:0})");
                var title = Labels().Last(l => l.Text == who && !Lists()[0].IsAncestorOf(l)).GetGlobalRect();
                var f = RivalPanels.Face(r); var face = new Rect2(man.Position.X + f.X * man.Size.X, man.Position.Y + f.Y * man.Size.Y, f.Z * man.Size.X, f.Z * man.Size.X);
                Check(!title.Intersects(face), $"{who}: the name leaves the face free ({title} / {face})");
                Check(Views().SequenceEqual(new[] { RiftMenu.ViewOf(r.File) }), $"{who}: their place in the window, no other held ({string.Join(" ", Views())})");
                Check(Labels().Any(l => l.IsVisibleInTree() && l.Text.EndsWith($"{Lang.Tr("LEVEL")} {Session.RandomLevel}")), $"{who}: your average level");
                await Shot("rd_2_" + r.File + tail);
            }
            // the longest deck name on the counter
            var fld = typeof(RivalDecks).GetField("mine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            fld.SetValue(null, CardDb.Shared.RivalDecks.MaxBy(d => Lang.Tr(d.Name.ToUpperInvariant()).Length)!.Key);
            await Open(2); Texts("rival, the longest deck name", 10); await Shot("rd_2_longest" + tail);
            var back = Clickables().Where(c => c.GetGlobalRect().Position.Y < view.Y * 0.1f && c.GetGlobalRect().Position.X < view.X * 0.1f).Last();
            Click(back); await Wait(0.6); Check(Scene is RivalDecks && Lists().Count == 2, "back from the rival shows the decks again");
        }
        if (part is "" or "lan")
        {
            Lan.RivalDeck = null; RivalDecks.ForLan = true;
            await Open(1); Texts("LAN", 15); await Shot("rd_3_lan" + tail);
            Check(Find("USE THIS DECK") != null && Find("NEXT") == null, "LAN: one step, USE THIS DECK");
            Click(Inside(Lists()[0], "MAI")!); await Wait(0.4); Click(Inside(Lists()[1], Lang.Tr("HARPIE SISTERS"))!); await Wait(0.3);
            await Tap("USE THIS DECK"); await Until(() => Scene is LanLobby); await Wait(1);
            Check(Scene is LanLobby && Lan.RivalDeck is { Name: "Harpie Sisters", Main.Count: >= 40 }, "LAN: back in the lobby with the deck");
            Check(Shop().Count == 0, $"LAN: no painting of the shop stays ({string.Join(" ", Shop())})");
            Lan.RivalDeck = null;
        }
        if (part is "" or "duel")
        {
            await Open(2); await Tap("START DUEL"); await Until(() => Scene is DuelField); await Wait(8);
            Check(Scene is DuelField && Shop().Count == 0 && Views().Count == 0, $"nothing painted stays for the duel ({string.Join(" ", Shop().Concat(Views()))})");
        }
        await Go("res://ui/MainMenu.tscn"); await Wait(1);
        Check(Shop().Count == 0 && Views().Count == 0, $"every painting is let go ({string.Join(" ", Shop().Concat(Views()))})");
        Godot.Engine.TimeScale = 1;
    }
}
