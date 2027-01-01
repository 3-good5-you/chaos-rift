using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--packdraft [--part=draft|many|prize] [--phone] [--wide] [--lang=es] [--shots=dir]` (works with --headless): the PACK DUEL's draft
/// in the observatory through the real classes: a pack opens and its cards lie where they belong, picking, the bonus pack, the
/// finished deck with the received cards face down and no new draft, the prize, and that no painting stays in memory.
/// `--packlan=host` and `--packlan=join` (two games, each its own APPDATA): a LAN Pack duel from the lobby to the field.
public partial class UiSmoke
{
    async Task Until(Func<bool> ok, int quarters = 80) { for (int i = 0; i < quarters && !ok(); i++) await Wait(0.25); }
    static readonly System.Reflection.BindingFlags Inner = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
    Control? Opening => typeof(PackDraft).GetField("opening", Inner)!.GetValue(Scene) as Control;
    Control? Lock(string word) => Clickables().LastOrDefault(c => c.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith(Lang.Tr(word)) || l.Text.StartsWith(word)));
    static List<string> Observatory() => new[] { "day.jpg", "night.jpg", "day_phone.jpg", "night_phone.jpg" }.Where(f => ResourceLoader.HasCached("res://assets/observatory/" + f)).ToList();
    List<Control> Packs() => Scene.FindChildren("Pack?", "Control", true, false).OfType<Control>().Where(c => !c.IsQueuedForDeletion() && c.IsVisibleInTree()).ToList();

    /// The card pictures on the light side (`backs` false: fronts). A card's picture is the only thing of its shape there.
    List<Rect2> CardsAt(bool backs = false)
    {
        var view = GetViewport().GetVisibleRect().Size; float crack = view.X * (TouchInput.Phone ? 0.566f : 0.649f);
        return Scene.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Where(t => t.IsVisibleInTree() && !t.IsQueuedForDeletion() && Math.Abs(t.Size.X / t.Size.Y - 0.686f) < 0.02f && t.GetGlobalRect().GetCenter().X < crack
            && t.Name.ToString().StartsWith("Down") == backs).Select(t => t.GetGlobalRect()).ToList();
    }

    /// Cards on the screen, left of the rift, none on another; at least `high`.
    void Lie(string what, List<Rect2> r, int n, float high, bool scrolls = false)
    {
        var view = GetViewport().GetVisibleRect().Size; bool ph = TouchInput.Phone;
        float Crack(float y) => view.X * Mathf.Lerp(ph ? 0.605f : 0.704f, ph ? 0.566f : 0.649f, y / view.Y) - view.X * 0.012f;
        var off = r.Where(c => c.Position.X < 0 || c.End.X > Crack(Math.Min(c.End.Y, view.Y)) || c.Position.Y < 0 || !scrolls && c.End.Y > view.Y).ToList();
        bool apart = !r.Where((a, i) => r.Skip(i + 1).Any(b => a.Grow(-2).Intersects(b.Grow(-2)))).Any();
        Check(r.Count == n && off.Count == 0 && apart && r.Min(c => c.Size.Y) >= high, $"{what}: {r.Count} of {n} cards by day, whole, none on another, {(r.Count > 0 ? r.Min(c => c.Size.Y) : 0):0} high (at least {high:0}){(off.Count > 0 ? " off: " + off[0] : "")}");
    }

    void Shape()
    {
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        if (DisplayServer.GetName() == "headless") { var root = GetTree().Root; root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore; root.ContentScaleSize = ph ? new Vector2I(wide ? 1152 : 1600, 720) : new Vector2I(1920, wide ? 1200 : 1080); }
    }

    async Task PacksRun()
    {
        Shape();
        bool ph = TouchInput.Phone, wide = OS.GetCmdlineUserArgs().Contains("--wide");
        string part = Demo.Arg("part"), tail = ph ? "_phone" : "";
        await Go("res://ui/DuelModes.tscn");
        GD.Print($"screen {GetViewport().GetVisibleRect().Size}, {Lang.Code}");
        float big = ph ? wide ? 170 : 255 : wide ? 370 : 320;   // today's sizes were 250 on both
        void New(ulong seed) { Session.ClearMode(); Session.Tour = null; Session.Mode = GameMode.Pack; Session.Draft = Draft.Random(new Rng(seed)); }

        if (part is "" or "draft")
        {
            Session.ClearMode();
            await Go("res://ui/PackDraft.tscn");
            var opening = Opening;
            Check(Session.Draft is { Round: 0 } && opening != null, "PACK DUEL: the first pack is being opened");
            for (int i = 0; i < 5; i++) { await Shot($"pd_0_opening{i}" + tail); await Wait(0.12); }
            await Until(() => Opening == null, 16); await Wait(0.4);
            Check(Opening == null && !IsInstanceValid(opening), "the opening ends by itself");
            Lie("round 1", CardsAt(), Session.Draft!.Pack(0).Count, big);
            Check(ph || Packs().Count == 6 && Packs().All(p => p.Modulate.A > 0.9f), $"the ledge: this pack and five to come ({Packs().Count})");
            Check(CardsAt(true).Count == 0 && Find("NEW DRAFT") == null, "no received card is shown");
            Texts("round 1", 4); await Shot("pd_1_round" + tail);
            // picking
            Control At(int k) { var r = CardsAt()[k].GetCenter(); return Clickables().Last(c => c.GetGlobalRect().HasPoint(r)); }
            string Says4(int n) => $"{n}/4";
            for (int k = 0; k < 4; k++) { Click(At(k)); await Wait(0.15); Check(Labels().Any(l => l.Text.Contains(Says4(k + 1))), $"{k + 1} cards kept: LOCK IN says so"); }
            Texts("four kept", 4); await Shot("pd_1_kept" + tail);
            Click(At(5)); await Wait(0.15);
            Check(Labels().Any(l => l.Text.Contains(Says4(4))), "a fifth card is not taken");
            Click(At(0)); await Wait(0.15); Check(Labels().Any(l => l.Text.Contains(Says4(3))), "a second tap gives a card back");
            Click(Lock("LOCK IN")!); await Wait(0.3); Check(Session.Draft!.Round == 0, "LOCK IN waits for four");
            var kept = Enumerable.Range(1, 3).Select(k => Session.Draft!.Pack(0)[k].Card).ToList(); var fifth = Session.Draft!.Pack(0)[6].Card;
            await Wait(1.6); Click(At(6)); await Wait(0.15); Click(Lock("LOCK IN")!); await Wait(0.2);
            Check(Session.Draft!.Round == 1 && Session.Draft!.Kept[0].Select(s => s.Card).Order().SequenceEqual(kept.Append(fifth).Order()), "LOCK IN keeps exactly those four");
            // a tap skips the opening; the wait for it never blocks
            Check(Opening != null, "the next pack opens"); Click(Opening!); await Wait(0.2);
            Check(Opening == null, "a tap skips it"); Lie("round 2, skipped", CardsAt(), Session.Draft!.Pack(0).Count, big);
            while (!Session.Draft!.Bonus && !Session.Draft.Done)
            {
                int r = Session.Draft.Round;
                await Until(() => Opening == null, 16); await Wait(0.3);
                Lie($"round {r + 1}", CardsAt(), Session.Draft.Pack(0).Count, big); Texts($"round {r + 1}", 4);
                Check(ph || Packs().Count == 6 - r, $"round {r + 1}: {Packs().Count} packs on the ledge");
                Click(Lock("AUTO")!); await Wait(0.2); Click(Lock("LOCK IN")!); await Wait(0.2);
            }
            if (Session.Draft.Bonus)
            {
                await Shot("pd_2_opening" + tail); await Until(() => Opening == null, 16); await Wait(0.8);
                Texts("bonus", 6); await Shot("pd_2_bonus" + tail);
                Click(Lock("LOCK IN")!); await Wait(0.2); Check(Session.Draft.Bonus, "the bonus pack waits for a pick"); await Wait(1.5);
                Click(Lock("AUTO")!); await Wait(0.3); Texts("bonus, picked", 6); await Shot("pd_2_picked" + tail);
                Click(Lock("LOCK IN")!); await Wait(0.5);
            }
            var d = Session.Draft; var deck = d.Deck(0, "x");
            Check(d.Done, "the draft is done");
            int all = deck.Main.Count + deck.Extra.Count, down = d.Got[0].Count;
            Check(CardsAt().Count == all - down && CardsAt(true).Count == down, $"your deck: {CardsAt().Count} open, {CardsAt(true).Count} received face down, {all} in all");
            Check(Find("NEW DRAFT") == null && Find("ONE DUEL") != null && Find("BEST OF 3") != null, "ONE DUEL and BEST OF 3, no new draft");
            Texts("deck", 5); await Shot("pd_3_deck" + tail);
            await Tap("BEST OF 3"); await Until(() => Scene is DuelField); await Wait(3);
            Check(Scene is DuelField && Session.Match && Session.ModeDeck is { Main.Count: >= 40 } && Session.RivalDeck?.Name == "RIVAL DRAFT", "BEST OF 3 starts a match with both drafted decks");
            Check(Observatory().Count == 0 && !ResourceLoader.HasCached("res://assets/observatory/pack_0.webp"), $"nothing painted stays for the duel ({string.Join(" ", Observatory())})");
            Session.MatchWins = 0; Session.Match = false;
            await Go("res://ui/PackDraft.tscn"); await Wait(0.5);
            Check(ReferenceEquals(Session.Draft, d) && d.Done && Find("BEST OF 3") != null && Opening == null, "REMATCH comes back to the finished deck");
        }

        if (part is "" or "many")
        {
            Godot.Engine.TimeScale = 4;   // nothing below depends on real time
            // many drafts: whatever kits and decks come, everything has its place
            int kits = 0, most = 0, wideKit = 0;
            for (ulong seed = 1; seed <= 24; seed++)
            {
                New(seed * 7919); var d = Session.Draft!;
                while (!d.Bonus && !d.Done) d.Pick(d.Auto(0), d.Auto(1));
                if (d.Bonus)
                {
                    await Go("res://ui/PackDraft.tscn"); if (Opening != null) Click(Opening); await Wait(0.2);
                    kits = Math.Max(kits, d.Kits.Count); wideKit = Math.Max(wideKit, d.Kits[0].Count);
                    Texts($"bonus {seed}", 4);
                    var r = CardsAt(); var view = GetViewport().GetVisibleRect().Size;
                    float crack = view.X * (ph ? 0.566f : 0.649f);
                    // no card under its kit's name, none past the rift
                    var names = Labels().Where(l => l.IsVisibleInTree() && l.Text is "FUSION" or "RITUAL").Select(l => l.GetGlobalRect()).ToList();
                    Check(r.Count == d.Kits.Sum(k => k.Count) && names.Count == d.Kits.Count && r.All(c => c.End.X < crack && c.End.Y <= view.Y && names.Where(n => n.Position.Y > c.Position.Y && n.Position.Y < c.End.Y).All(n => n.Position.X >= c.End.X - 1)), $"bonus {seed}: {d.Kits.Count} kits of {d.Kits[0].Count}, each beside its name");
                    d.PickKit(d.AutoKit(0), d.AutoKit(1));
                }
                await Go("res://ui/PackDraft.tscn");
                var deck = d.Deck(0, "x"); int open = deck.Main.Count + deck.Extra.Count - d.Got[0].Count; most = Math.Max(most, open);
                Lie($"deck {seed}", CardsAt(), open, ph ? wide ? 90 : 140 : wide ? 140 : 135, ph);
                Check(CardsAt(true).Count == d.Got[0].Count, $"deck {seed}: {d.Got[0].Count} received ones face down");
                Texts($"deck {seed}", 4);
            }
            GD.Print($"seen: up to {kits} kits, {wideKit} cards in a kit, {most} open cards");
        }

        if (part is "" or "prize")
        {
            Godot.Engine.TimeScale = 3;
            foreach (bool match in new[] { false, true })
            {
                Session.ClearMode(); Session.Tour = null; Session.Mode = GameMode.Pack; Session.RollPicks();
                var (pm, px) = CardDb.Shared.Deck(DeckRules.Starters[1].Key); Session.ModeDeck = new Deck("Pack Deck", pm, px); Session.Selected = 4;
                Session.Match = match; Session.MatchWins = match ? 1 : 0; Session.MatchLosses = 0;
                foreach (var k in pm.Take(12)) Session.Profile.Owned.Remove(k);   // the sandbox owns everything: some to be NOT OWNED
                Session.FinishDuel(0, "test"); Session.LastReplay = null;
                await Go("res://ui/Results.tscn"); await Wait(4);
                int n = match ? 6 : 3, keep = match ? 2 : 1, cards = Session.Profile.Owned.Values.Sum(); string what = match ? "best of 3" : "one duel";
                await Tap("CHOOSE YOUR PRIZE"); await Wait(0.6);
                Check(Observatory().Count == 2 && Find("MODES") == null, $"prize, {what}: in the observatory, the results hidden");
                Lie($"prize, {what}", CardsAt(), n, ph ? match ? wide ? 170 : 230 : wide ? 240 : 330 : match ? 290 : 420); Texts($"prize, {what}", 4);
                await Shot($"pd_4_prize_{n}" + tail);
                Click(Lock("KEEP")!); await Wait(0.2); Check(Session.Profile.Owned.Values.Sum() == cards, $"prize, {what}: KEEP waits for {keep}"); await Wait(1.6);
                for (int k = 0; k < keep; k++) { var at = CardsAt()[k * 2].GetCenter(); Click(Clickables().Last(c => c.GetGlobalRect().HasPoint(at))); await Wait(0.2); }
                Texts($"prize, {what}, picked", 4); await Shot($"pd_4_picked_{n}" + tail);
                Click(Lock("KEEP")!); await Wait(3.5);
                Check(Session.Profile.Owned.Values.Sum() == cards + keep && Find("MODES") != null && Observatory().Count == 0, $"prize, {what}: {Session.Profile.Owned.Values.Sum() - cards} of {keep} kept, back at the results, the paintings let go");
                await Shot($"pd_4_kept_{n}" + tail);
            }
        }
        Godot.Engine.TimeScale = 1; Session.ClearMode();
        await Go("res://ui/MainMenu.tscn"); await Wait(0.5);
        Check(Observatory().Count == 0, $"every painting is let go ({string.Join(" ", Observatory())})");
    }

    async Task PacksLan(bool host)
    {
        Shape();
        await Go("res://ui/LanModes.tscn");
        if (TouchInput.Phone) { Lan.SetMode(Lan.Kind.Pack, 0, 0, false); await Go("res://ui/LanLobby.tscn"); } else { await Tap("PACK DUEL"); await Wait(1); }
        Check(Scene is LanLobby && Lan.Mode == Lan.Kind.Pack, "LAN: PACK DUEL opens the lobby");
        if (host) Scene.Call("Host");
        else { await Wait(2); Scene.Call("Join", "127.0.0.1"); }
        await Until(() => Lan.On && Lan.Them != null && Find("DRAFT YOUR DECK") != null, 100);
        Check(Lan.On && Lan.DraftSeed != 0, "both are in the lobby, the host dealt the packs");
        await Tap("DRAFT YOUR DECK"); await Until(() => Scene is PackDraft); await Wait(0.5);
        Check(Scene is PackDraft && Lan.Draft is { Round: 0 } && Says("PACK DRAFT"), "the same draft, on the way back to the lobby");
        var d = Lan.Draft!; int seat = Lan.Seat;
        GD.Print($"LAN packs {string.Join("|", d.Packs.Select(p => string.Join(",", p[0].Select(s => s.Card))))}");
        while (!d.Done)
        {
            await Until(() => Opening == null, 16);
            if (!d.Bonus) Lie($"LAN round {d.Round + 1}", CardsAt(), d.Pack(seat).Count, 100);
            Click(Lock("AUTO")!); await Wait(0.2); Click(Lock("LOCK IN")!); await Wait(0.2);
        }
        await Wait(0.5); Texts("LAN deck", 4);
        Check(Find("USE THIS DECK") != null && Find("ONE DUEL") == null && Find("BEST OF 3") == null, "LAN: only USE THIS DECK");
        await Shot($"pd_5_lan_{(host ? "host" : "join")}");
        await Tap("USE THIS DECK"); await Until(() => Scene is LanLobby); await Wait(1);
        Check(Scene is LanLobby && Lan.PackDeck is { Main.Count: >= 40 } && Lan.On && Observatory().Count == 2, "back in the lobby, in the same observatory, with the drafted deck");
        var mine = Lan.PackDeck!;
        await Tap("READY"); await Until(() => Scene is DuelField, 100); await Wait(2);
        Check(Scene is DuelField, $"both READY: the duel starts (now {Scene?.Name})");
        GD.Print($"LAN mine {string.Join(",", mine.Main.Order())}"); GD.Print($"LAN theirs {string.Join(",", Lan.TheirMain.Order())}");
        await Wait(4);
    }
}
