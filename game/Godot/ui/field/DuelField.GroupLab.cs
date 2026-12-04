using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--cardlab=<group>` (game/labs/NN-<group>.bat): one 3.0 test group's own lab (game/CARD_TEST_PLAN.md). Only that
/// group's cards, in plan-day order, each with its text, set, the in-game card it plays like (twin) and the bugs seen
/// before on similar cards (Engine TestGroups). Open one in the SANDBOX; NEXT CARD there goes straight to the next
/// card of the group. Picks per group: user://card_lab_<group>.json, readable in game/labs/picks/<group>.txt.
public partial class DuelField
{
    static string? labGroup;   // set by --cardlab=<group>; null = the whole card lab

    /// The group's cards to test, plan order (Normal Monsters are locked: nothing to test).
    static List<CardData> GroupCards(string group) => CardDb.Shared.ByIdx.Values
        .Where(d => d.TestGroup == group && !d.TestLocked)
        .OrderBy(d => d.TestDay).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();

    static string GroupRow(CardData d) => $"{d.Idx}  {d.Name}";

    void GroupLabEvents(string group)
    {
        void Add(string g, string name, params (string, Func<Task>)[] vars) => labEvents.Add((g, name, vars));
        var cards = GroupCards(group);
        int wired = cards.Count(Scripts.IsWired);
        var watch = TestGroups.For(group);

        string head = $"0  {group.ToUpperInvariant()}";
        labVerdicts[head] = Array.Empty<string>();
        Add("GROUP", head, ("Open the sandbox (empty board)", () => Launch("sandbox", head)));
        labShow[head] = () => InfoPage(group, new[]
        {
            ("THIS LAB", $"{cards.Count} cards, plan days {cards.Min(c => c.TestDay)}-{cards.Max(c => c.TestDay)}. {wired} have their effect in so far (the others say EFFECT NOT IN YET). Test as many as you like: OK drops a card off the list."),
            ("HOW", "Pick a card, read its text, open it in the SANDBOX (it starts in your hand, its family in your Deck). In the sandbox NEXT CARD opens the next one; BACK TO LAB comes here. Mark OK / WRONG / UNSURE and say what went wrong."),
            ("BUGS SEEN BEFORE ON CARDS LIKE THESE", string.Join("\n\n", watch.Select(w => "• " + TestGroups.Bugs[w]))),
        }, null);

        foreach (var d in cards)
        {
            string name = GroupRow(d);
            bool on = Scripts.IsWired(d);
            if (labPicks.TryGetValue(name, out var p) && p.Pick == 0) continue;   // OK: done
            // Every card can be opened, judged and commented on (user 11-30), wired or not; a card not wired yet
            // plays as its stats only, so its page says so.
            labVerdicts[name] = new[] { "OK", "WRONG", "UNSURE" };
            string g = on ? $"DAY {d.TestDay}" : $"DAY {d.TestDay} · EFFECT NOT IN YET";
            Add(g, name, ("Open in the SANDBOX with this card", () => Launch($"sandbox:{d.Name}", name)));
            var rows = new List<(string, string)> { ("CARD TEXT", d.Desc), ("BOOSTER", d.SetName) };   // not "SET": the UI translates that as the face-down Set
            if (d.Twin.Length > 0) rows.Add(("PLAYS LIKE", $"Same text as {d.Twin} (already in the game): check what differs."));
            if (!on) rows.Add(("STATUS", $"Its effect is not in the game yet (plan day {d.TestDay}): in the sandbox it plays as a card with no effect. You can still look at it and leave notes."));
            else if (Scripts.Get(d)?.Note is { } note) rows.Add(("HOW THE GAME PLAYS IT", note));
            rows.Add(("WATCH FOR", string.Join("\n", watch.Select(w => "• " + TestGroups.Bugs[w].Split(". ", 2)[0]))));
            var rel = Families.Related(d);
            if (rel.Count > 0) rows.Add(("WORKS WITH (one click in the sandbox panel)", string.Join(", ", rel.Take(14).Select(r => r.Name)) + (rel.Count > 14 ? $" +{rel.Count - 14} more" : "")));
            labShow[name] = () => InfoPage(d.Name, rows.ToArray(), d);
        }
    }

    /// In the sandbox of a group lab: NEXT CARD opens the group's next wired card (no trip back to the list).
    void GroupNextChip()
    {
        if (labGroup == null || scenario?.Split(':', 2) is not [_, var tested]) return;
        var next = GroupCards(labGroup).SkipWhile(d => d.Name != tested).Skip(1).FirstOrDefault();
        if (next == null) return;
        hud.AddChild(Chips.Make($"NEXT: {next.Name}", new Vector2(W - 196 - 12 - 200 - 12 - 300, 196), new Vector2(300, 46),
            () => { labLaunch = $"sandbox:{next.Name}"; labReturn = GroupRow(next); GetTree().ReloadCurrentScene(); }, 16));
    }
}
