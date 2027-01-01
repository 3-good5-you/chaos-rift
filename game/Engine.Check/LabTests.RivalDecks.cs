using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// Cards of the 3.0 rival decks the engine core plays without a script, where no other test covers them (2026-12-23).
static partial class LabTests
{
    static void RivalDeckCards(Action<string, Action<Action<bool, string>>> T)
    {
        T("RD Mermaid Knight", c =>
        {
            const string n = "Mermaid Knight"; var s = T3(new[] { n, "Umi" }, new[] { "Kuriboh", "Kuriboh" }); SetTrap(s, 0, "Umi", up: true); Put(s, 0, n); s.D.RefreshPrompt(); s.Do(Act.ToBattle); Go(s);
            for (int i = 0; i < 2; i++) { s.Do(Act.Attack, n, "direct"); Go(s); }
            c(Lp(s, 1) == 8000 - 2 * s.D.Atk(s.D.P(0).MonstersOnField.First()), $"two attacks with Umi ({Lp(s, 1)})");
        });
        T("RD Fusions made of a kind of monster, or of three", c =>
        {
            foreach (var (f, mats) in new[] { ("UFOroid Fighter", new[] { "UFOroid", "Goblin Attack Force" }), ("Ultimate Ancient Gear Golem", new[] { "Ancient Gear Golem", "Ancient Gear Soldier", "Ancient Gear Knight" }), ("Ojama Knight", new[] { "Ojama Green", "Ojama Yellow" }),
                ("Aqua Dragon", new[] { "Fairy Dragon", "Amazon of the Seas", "Zone Eater" }), ("Man-eating Black Shark", new[] { "Sea Kamen", "Gruesome Goo", "Amazon of the Seas" }) })
            {
                var hand = mats.Prepend("Polymerization").ToArray(); var s = new Sc(hand, Array.Empty<string>(), classic: false, extra0: new[] { f });
                Go(s); s.EndTurn(); Go(s); s.EndTurn(); Go(s); Hand(s, 0, hand); Use(s, "Polymerization", mats.Prepend(f).ToArray());
                c(s.Mon(0, f) is { } made && mats.All(m => InGy(s, 0, m)) && (f != "UFOroid Fighter" || s.D.Atk(made) == 1200 + 2300), $"{f}: on the field {s.Mon(0, f) != null}, ATK {(s.Mon(0, f) is { } k ? s.D.Atk(k) : 0)}, GY {string.Join(",", s.D.P(0).Grave.Select(g => g.Name))}");
            }
            // every Fusion Monster of a rival's deck can be made some way
            var no = CardDb.Shared.RemasteredDeckNames().SelectMany(k => CardDb.Shared.Deck(k).Extra.Select(i => (k, d: CardDb.Shared.ByIdx[i]))).Where(x => x.d.IsFusion && x.d.Desc.StartsWith('"')).DistinctBy(x => x.d.Name)
                .Where(x => { var s = new Sc(new[] { "Kuriboh" }, Array.Empty<string>(), classic: false, extra0: new[] { x.d.Name }); var e = s.D.P(0).Extra[0]; return !s.D.Recipes(e).Any() && Scripts.Get(e.Data)?.ProcCan == null; }).Select(x => $"{x.k}: {x.d.Name}").ToList();
            c(no.Count == 0, $"no way to make: {string.Join("; ", no)}");
        });
        // Morphing Jar #2 sent the picked-up cards away one by one while still digging: Sword of Deep-Seated went back on
        // top and was dug up again without end, and the game froze.
        T("RD Morphing Jar #2 digs up Sword of Deep-Seated once", c =>
        {
            const string sword = "Sword of Deep-Seated"; var s = T3(Enumerable.Repeat(sword, 39).Append("Morphing Jar #2").ToArray(), new[] { "Kuriboh", "Kuriboh" }); int n = 0;
            s.D.OnEvent += e => { if (e.Kind == EvKind.ToGrave && e.Card!.Name == sword && ++n > 200) throw new Exception("digs without end"); };
            FlipIt(s, "Morphing Jar #2");
            c(n is > 0 and < 40 && s.D.P(0).Deck.Count(x => x.Name == sword) + s.D.P(0).Hand.Count(x => x.Name == sword) == 39, $"each Sword sent once and back in the Deck ({n} sent)");
        });
    }
}
