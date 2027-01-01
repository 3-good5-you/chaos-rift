using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// `--cardlab=field-effects` (game/neweffects.bat): only the card effects added on 2026-12-23, Field Spells first. Each row is a
/// duel already set up for its card: what to do and what should happen stand beside the field. A row marked OK drops off.
/// `--fieldlabcheck`: plays each row's own instructions against every rival level and quits (exit 1 if one didn't work out).
public partial class DuelField
{
    const string FieldLab = "Field effects";   // labGroup for this lab: picks go to labs/picks/field-effects.txt

    /// One move of a row's instructions; Before must hold when it is made (what the moves so far should have done).
    sealed record LabMove(Func<Opt, bool> Pick, Func<Duel, bool>? Before = null);

    sealed record FieldTest(string Row, string Card, string Todo, string Expect, Action<DuelField> Board, LabMove[] Moves, Func<Duel, bool> Ok);

    static LabMove Mv(Act a, string? card = null, Func<Duel, bool>? before = null) => new(Is(a, card), before);
    static LabMove Card1(string name) => new(o => o.Act is not (Act.Activate or Act.Summon or Act.Attack) && o.Card?.Name == name);
    static LabMove Say(string text, Func<Duel, bool>? before = null) => new(o => o.Text == text, before);
    static bool CanNow(Duel d, Act a, string card) => d.Pending!.Options.Any(o => Is(a, card)(o));

    /// Cards straight onto the board. Places as in the sandbox; side 0 = you.
    void Lab(int side, string where, params string[] cards)
    {
        foreach (var n in cards) if (!SandboxPut(CardDb.Shared.Named(n), side, where)) throw new InvalidOperationException($"{scenario}: no room for {n}");
    }

    static readonly FieldTest[] FieldTests =
    {
        new("1  Clear World: hand revealed", "Clear World",
            "1. Activate Clear World.\n2. Attack Mystical Elf with Summoned Skull.",
            "1. The rival's hand turns face-up, because it controls a LIGHT monster.\n2. Once Mystical Elf is gone, the hand is hidden again.",
            f => { f.Lab(0, "HAND", "Clear World"); f.Lab(0, "ATTACK", "Summoned Skull"); f.Lab(1, "ATTACK", "Mystical Elf"); f.Lab(1, "HAND", "Kuriboh", "Pot of Greed", "Gemini Elf"); },
            new[] { Mv(Act.Activate, "Clear World"), Mv(Act.ToBattle, null, d => d.HandOpen(1) && !d.HandOpen(0)), Mv(Act.Attack, "Summoned Skull") },
            d => !d.HandOpen(1)),
        new("2  Clear World with Clear Wall", "Clear Wall",
            "Activate Clear Wall.",
            "The rival's hand turns face-up although it controls no LIGHT monster. Your own hand stays hidden.",
            f => { f.Lab(0, "HAND", "Clear Wall", "Kuriboh"); f.Lab(0, "FIELD ZONE", "Clear World"); f.Lab(0, "ATTACK", "Clear Vicious Knight"); f.Lab(1, "ATTACK", "Battle Ox"); f.Lab(1, "HAND", "Kuriboh", "Pot of Greed", "Gemini Elf"); },
            new[] { Mv(Act.Activate, "Clear Wall", d => !d.HandOpen(1)) },
            d => d.HandOpen(1) && !d.HandOpen(0)),
        new("3  Demise of the Land", "Demise of the Land",
            "1. End your turn. The rival plays Monster Reborn.\n2. Answer the Summon with Demise of the Land and pick a Field Spell.",
            "It comes from your Deck face-up and the rival's Forest is destroyed. Toon Kingdom banishes nothing here (official ruling).",
            f => { f.Lab(0, "SPELL/TRAP SET", "Demise of the Land"); f.Lab(0, "DEFENSE", "Mystical Elf"); f.Lab(0, "DECK TOP", "Yami", "Toon Kingdom"); f.Lab(1, "FIELD ZONE", "Forest"); f.Lab(1, "HAND", "Monster Reborn"); f.Lab(1, "GRAVEYARD", "Blue-Eyes White Dragon"); },
            new[] { Mv(Act.EndTurn), Mv(Act.Activate, "Demise of the Land"), Card1("Yami") },
            d => d.P(0).FieldZone is { Name: "Yami", FaceUp: true } && d.P(1).FieldZone == null),
        new("4  Last Resort", "Last Resort",
            "1. End your turn. Summoned Skull attacks.\n2. Answer the attack with Last Resort and pick Rainbow Ruins.",
            "Ancient City - Rainbow Ruins comes from your Deck face-up, the rival's Forest is destroyed, and the rival may draw 1 card.",
            f => { f.Lab(0, "SPELL/TRAP SET", "Last Resort"); f.Lab(0, "DECK TOP", "Ancient City - Rainbow Ruins"); f.Lab(1, "FIELD ZONE", "Forest"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.EndTurn), Mv(Act.Activate, "Last Resort"), Card1("Ancient City - Rainbow Ruins") },
            d => d.P(0).FieldZone is { Name: "Ancient City - Rainbow Ruins", FaceUp: true } && d.P(1).FieldZone == null),
        new("5  Skyscraper 2 - Hero City", "Skyscraper 2 - Hero City",
            "1. Attack Summoned Skull with Avian (he is destroyed).\n2. In Main Phase 2, activate Skyscraper 2.\n3. Click it on the field and use its effect.",
            "Activating it revives nobody. Its effect then brings Avian back. Burstinatrix can't be chosen: she wasn't destroyed by battle.",
            f => { f.Lab(0, "HAND", "Skyscraper 2 - Hero City"); f.Lab(0, "ATTACK", "Elemental HERO Avian"); f.Lab(0, "GRAVEYARD", "Elemental HERO Burstinatrix"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Elemental HERO Avian"), Mv(Act.ToMain2), Mv(Act.Activate, "Skyscraper 2 - Hero City", d => d.P(0).FieldZone == null),
                Mv(Act.Activate, "Skyscraper 2 - Hero City", d => d.P(0).FieldZone != null && d.P(0).MonstersOnField.Count() == 0) },
            d => d.P(0).MonstersOnField.Select(c => c.Name).SequenceEqual(new[] { "Elemental HERO Avian" })),
        new("6  Second Coin Toss", "Second Coin Toss",
            "1. Activate Cup of Ace. When the coin has landed, choose \"Toss again\".\n2. Activate the second Cup of Ace.",
            "1. The coin is tossed once more and only the new result counts.\n2. This time you aren't asked: once per turn.",
            f => { f.Lab(0, "HAND", "Cup of Ace", "Cup of Ace"); f.Lab(0, "SPELL/TRAP FACE-UP", "Second Coin Toss"); f.Lab(0, "DEFENSE", "Mystical Elf"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Cup of Ace"), Say("Toss again"), Mv(Act.Activate, "Cup of Ace", d => d.CoinLog.Count == 2) },
            d => d.CoinLog.Count == 3),
        new("7  Tyrant Dragon", "Tyrant Dragon",
            "Activate Monster Reborn and choose Tyrant Dragon.",
            "You must Tribute a Dragon for it: Luster Dragon or Curse of Dragon can be chosen, Summoned Skull can't.",
            f => { f.Lab(0, "HAND", "Monster Reborn"); f.Lab(0, "GRAVEYARD", "Tyrant Dragon"); f.Lab(0, "ATTACK", "Luster Dragon", "Curse of Dragon", "Summoned Skull"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Monster Reborn"), Card1("Tyrant Dragon"), new LabMove(o => o.Card?.Name == "Luster Dragon", d => !d.Pending!.Options.Any(o => o.Card?.Name == "Summoned Skull")) },
            d => d.P(0).MonstersOnField.Any(c => c.Name == "Tyrant Dragon") && d.P(0).Grave.Any(c => c.Name == "Luster Dragon")),
        new("8  Wandering Mummy", "Wandering Mummy",
            "Click Wandering Mummy and use its effect.",
            "It turns face-down. Then your face-down monsters gather in one pile, get shuffled, and go back to those zones in a random order.",
            f => { f.Lab(0, "ATTACK", "Wandering Mummy"); f.Lab(0, "SET MONSTER", "Giant Soldier of Stone", "Kuriboh", "Mystical Elf"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Wandering Mummy") },
            d => d.P(0).Monsters.Take(4).All(c => c is { FaceUp: false, Defense: true })),
        new("9  Yowie: Summoned alone", "Yowie",
            "1. Normal Summon Yowie and say Yes.\n2. Activate Monster Reborn.\n3. End your turn.",
            "2. After this one Special Summon you can't make another this turn.\n3. The rival's Draw Phase is skipped: it draws no card.",
            f => { f.Lab(0, "HAND", "Yowie", "Monster Reborn", "Premature Burial"); f.Lab(0, "GRAVEYARD", "Summoned Skull", "Battle Ox"); f.Lab(1, "SET MONSTER", "Mystical Elf"); f.Lab(1, "HAND", "Kuriboh"); },
            new[] { Mv(Act.Summon, "Yowie"), Say("Yes"), Mv(Act.Activate, "Monster Reborn", d => CanNow(d, Act.Activate, "Premature Burial")), Card1("Summoned Skull"),
                Mv(Act.EndTurn, null, d => !CanNow(d, Act.Activate, "Premature Burial")) },
            d => d.Turn == 4 && d.P(1).Hand.Count == 1),
        new("10  Yowie: with another monster", "Yowie",
            "Activate Dimension Fusion (Yowie and Summoned Skull are banished).",
            "Both are Special Summoned together, so Yowie does not offer its effect.",
            f => { f.Lab(0, "HAND", "Dimension Fusion"); f.Lab(0, "BANISHED", "Yowie", "Summoned Skull"); f.Lab(1, "SET MONSTER", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Dimension Fusion") },
            d => d.P(0).MonstersOnField.Count() == 2),
        new("11  Cloudian - Sheep Cloud", "Cloudian - Sheep Cloud",
            "1. Attack Battle Ox with Sheep Cloud (it is destroyed: 2 Cloudian Tokens).\n2. In Main Phase 2, Tribute Summon Cloudian - Nimbusman.",
            "The Tokens can be Tributed for Nimbusman, a \"Cloudian\". Summoned Skull in your hand can't be Summoned with them.",
            f => { f.Lab(0, "HAND", "Summoned Skull", "Cloudian - Nimbusman"); f.Lab(0, "ATTACK", "Cloudian - Sheep Cloud"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Cloudian - Sheep Cloud"), Mv(Act.ToMain2), Mv(Act.Summon, "Cloudian - Nimbusman", d => !CanNow(d, Act.Summon, "Summoned Skull") && d.P(0).MonstersOnField.Count() == 2) },
            d => d.P(0).MonstersOnField.Any(c => c.Name == "Cloudian - Nimbusman")),
    };

    static Stage? FieldStage(string key) => FieldTests.Concat(ComplexTests).FirstOrDefault(t => t.Row == key) is not { } t ? null
        : new Stage(t.Card, t.Todo, t.Expect, Hand("Mystical Elf"), Hand("Mystical Elf"), _ => { }, Then: t.Board);

    void FieldLabEvents()
    {
        foreach (var t in labGroup == ComplexLab ? ComplexTests : FieldTests)
        {
            if (labPicks.TryGetValue(t.Row, out var p) && p.Pick == 0) continue;   // OK: done
            var d = CardDb.Shared.Named(t.Card);
            labVerdicts[t.Row] = new[] { "OK", "WRONG", "UNSURE" };
            labEvents.Add((labGroup == ComplexLab ? int.Parse(t.Row.Split(' ')[0]) <= 5 ? "FIXED 2026-12-31" : "COMPLEX EFFECTS" : d.Is("Field") || t.Card is "Clear Wall" or "Demise of the Land" or "Last Resort" ? "FIELD SPELLS" : "OTHER EFFECTS", t.Row,
                new (string, Func<Task>)[] { ("Play this board", () => Launch($"new:{t.Row}", t.Row)) }));
            labShow[t.Row] = () => InfoPage(d.Name, new[] { ("DO THIS", t.Todo), ("SHOULD HAPPEN", t.Expect), ("CARD TEXT", d.Desc) }, d);
        }
    }

    void FieldLabCheck()
    {
        int bad = 0, n = 0;
        foreach (var t in FieldTests.Concat(ComplexTests))
            for (int level = 1; level <= 5; level++)
            {
                scenario = $"new:{t.Row}"; n++;
                var log = new List<string>();
                try
                {
                    D = new Duel(ScenarioSetup());
                    ScenarioPlay();
                    cpu = Ai.ForLevel(1, (ulong)n, level);
                    var moves = new Queue<LabMove>(t.Moves);
                    for (int g = 0; ; g++)
                    {
                        var p = D.Pending ?? throw new Exception("the duel ended");
                        if (moves.Count == 0 && p.Kind is Ask.Main or Ask.Battle) break;
                        if (g > 200) throw new Exception("never got there");
                        if (p.Player != 0) { var c = cpu.Decide(D); if (c.Picks.Length > 0) log.Add($"rival: {p.Options[c.Picks[0]]}"); D.Submit(c); continue; }
                        int i = moves.Count > 0 && (p.Kind != Ask.Respond || Worth(p)) ? p.Options.FindIndex(o => moves.Peek().Pick(o)) : -1;
                        if (i >= 0)
                        {
                            if (moves.Dequeue().Before is { } b && !b(D)) throw new Exception($"wrong before {p.Options[i]}");
                            log.Add($"you: {p.Options[i]}");
                            // a pick of several (Tributes): this one, then the first others
                            D.Submit(new Command(0, p.Kind == Ask.Pick ? Enumerable.Range(0, p.Options.Count).OrderBy(k => k == i ? 0 : 1).Take(Math.Max(1, p.Min)).ToArray() : new[] { i }));
                        }
                        else if (p.Kind is Ask.Main or Ask.Battle) throw new Exception($"not offered: {string.Join(", ", p.Options)}");
                        else D.Submit(new Command(0, p.Kind == Ask.Respond ? new[] { p.Options.FindIndex(o => o.Act == Act.Pass) } : p.Kind == Ask.Pick ? Enumerable.Range(0, Math.Max(p.Min, 0)).ToArray() : new[] { 0 }));
                    }
                    if (!t.Ok(D)) throw new Exception("the result is wrong");
                    if (level == 1) GD.Print($"fieldlabcheck: {t.Row}: {string.Join(" | ", log)}");
                }
                catch (Exception x) { bad++; GD.PrintErr($"fieldlabcheck: FAILED {t.Row}, level {level}: {x.GetBaseException().Message} || {string.Join(" | ", log)}"); }
            }
        GD.Print($"fieldlabcheck: {n - bad}/{n} played as described");
        GetTree().Quit(bad == 0 ? 0 : 1);
    }
}
