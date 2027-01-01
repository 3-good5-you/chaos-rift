using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Fixed duels that stop at one moment, for screenshots and manual checks (`--scenario=NAME`):
/// respondgy — the same after Kaiba's Dark Hole: both Graveyards hold cards (look at them from the chain prompt).
/// respond — Kaiba summons Gemini Elf into your set Trap Hole: the chain prompt.
/// bighand — 8 cards in your hand (three Pot of Greed): the hand layout at its widest.
/// slime   — Metal Reflect Slime summoned as a monster (add --point=Metal Reflect Slime): its card panel.
/// veil / veilcpu — your MST on Kaiba's White Veil (add --pick=White Veil) / his MST on yours: the leave-field 3000 LP.
/// aim     — two set Mirror Force + Dust Tornado; Kaiba's MST targets the second Mirror Force: the TARGET marker.
/// search  — Sangan is destroyed in battle: its deck search.
/// boost   — Feral Imp with Sword of Dark Destruction (ATK up, DEF down), Celtic Guardian with Axe of
///           Despair, Yami weakening Kaiba's Fairy; your Main Phase.
/// target  — boost, then Battle Phase: pick what Celtic Guardian attacks.
/// barrel  — Barrel Dragon on your field, Kaiba has a set monster: click it to toss its 3 coins.
/// timewizard — Time Wizard on your field: its effect asks you to call the coin.
/// dice    — Celtic Guardian on your field, Graceful Dice in hand: activate it to roll the dice cup.
/// mutual  — your Celtic Guardian attacks theirs (equal ATK): both destroyed.
/// mutualtrap — the same with a set Call Of The Haunted on their side (a window after the first destruction): response windows split the battle's steps.
/// exodia  — four pieces in hand; Kaiba ends his turn and your draw brings the fifth: the Exodia finish.
/// fusion  — Flame Manipulator and Masaki on your field, Polymerization activated: the Fusion plays live.
/// jar2    — Morphing Jar #2 flips beside Battle Ox: both dug-up Spirits show side by side, then go to the GY.
/// scout   — Kaiba attacks your set Hiro's Shadow Scout and draws 3 monsters: the revealed cards go back before his next move.
/// servant — Battle Ox attacks with Kaiba's Gravekeeper's Servant up: your top card is sent Deck -> GY.
/// robbin / robbingy — Battle Ox attacks directly with Robbin' Goblin face-up (Kaiba discards 1) or in your GY (no discard).
/// Test hooks: `--point=Card Name` moves the mouse onto that card, `--click=Card Name` clicks it once your
/// first prompt is up, `--chip=LABEL` presses the dialog button with that label when it appears.
public partial class DuelField
{
    string? scenario, pointName, clickName, chipName, dragName;
    // --chip=A|B presses A, then B at the next dialog that has it
    string? Chip => chipName?.Split('|')[0];
    void ChipDone() => chipName = chipName!.Contains('|') ? chipName[(chipName.IndexOf('|') + 1)..] : null;
    string[]? pickNames;
    Func<Opt, bool>? liveMove;   // a scenario's last move, made once the field is watching (Loop)

    static readonly string[] Filler = { "Mystical Elf", "Silver Fang", "Battle Ox", "Mystical Elf", "Silver Fang" };

    PoC.Engine.DuelSetup ScenarioSetup()
    {
        string[] you, them;
        var stage = StageFor(scenario);
        switch (scenario)
        {
            case "respondgy": you = new[] { "Mystical Elf", "Trap Hole", "Silver Fang", "Battle Ox", "Celtic Guardian" }; them = new[] { "Dark Hole", "Gemini Elf" }; break;   // 2026-12-04: both GYs open from the chain prompt
            case "respond": you = new[] { "Trap Hole", "Mystical Elf", "Silver Fang", "Battle Ox", "Celtic Guardian" }; them = new[] { "Gemini Elf" }; break;
            case "bighand": you = new[] { "Pot of Greed", "Pot of Greed", "Pot of Greed", "Mystical Elf", "Silver Fang", "Battle Ox", "Feral Imp", "Celtic Guardian", "Gemini Elf", "Dark Magician", "Kuriboh" }; them = new[] { "Mystical Elf" }; break;   // 2026-12-17: an 8-card hand (tablet layout)
            case "slime": you = new[] { "Metal Reflect Slime", "Mystical Elf", "Silver Fang", "Feral Imp", "Battle Ox" }; them = new[] { "Mystical Elf" }; break;   // 2026-12-17: the Trap as a monster in the card panel (--point=Metal Reflect Slime)
            case "veil": you = new[] { "Mystical Space Typhoon", "Mystical Elf", "Silver Fang", "Feral Imp", "Mystical Elf" }; them = new[] { "Celtic Guardian", "White Veil" }; break;   // 2026-12-17: your MST on Kaiba's White Veil (--pick=White Veil)
            case "veilcpu": you = new[] { "Gemini Elf", "White Veil", "Mystical Elf", "Silver Fang", "Feral Imp" }; them = new[] { "Mystical Space Typhoon" }; break;   // 2026-12-17: Kaiba's MST on your White Veil
            case "aim": you = new[] { "Mirror Force", "Mirror Force", "Dust Tornado", "Mystical Elf", "Silver Fang" }; them = new[] { "Mystical Space Typhoon" }; break;
            case "barrel": you = new[] { "Mystical Elf", "Silver Fang", "Barrel Dragon", "Battle Ox", "Celtic Guardian" }; them = new[] { "Gemini Elf" }; break;
            case "timewizard": you = new[] { "Time Wizard", "Mystical Elf", "Silver Fang", "Battle Ox", "Celtic Guardian" }; them = new[] { "Gemini Elf" }; break;
            case "dice": you = new[] { "Celtic Guardian", "Graceful Dice", "Mystical Elf", "Silver Fang", "Battle Ox" }; them = new[] { "Gemini Elf" }; break;
            case "scout": you = new[] { "Hiro's Shadow Scout", "Mystical Elf", "Silver Fang", "Feral Imp", "Battle Ox" }; them = new[] { "Gemini Elf", "Gemini Elf", "Battle Ox", "Silver Fang", "Feral Imp", "Battle Ox", "Silver Fang", "Mystical Elf", "Feral Imp", "Battle Ox" }; break;
            case "search": you = new[] { "Sangan", "Trap Hole", "Battle Ox", "Mystical Elf", "Feral Imp" }; them = new[] { "Gemini Elf" }; break;
            case "sangan": you = new[] { "Gemini Elf", "Battle Ox", "Mystical Elf", "Feral Imp", "Silver Fang" }; them = new[] { "Sangan", "Mystical Elf", "Battle Ox", "Silver Fang", "Feral Imp" }; break;   // Sangan dies in battle, live (its trigger)
            case "mutualtrap": you = new[] { "Celtic Guardian", "Mystical Elf", "Silver Fang", "Battle Ox", "Feral Imp" }; them = new[] { "Celtic Guardian", "Call Of The Haunted" }; break;
            case "mutual": you = new[] { "Celtic Guardian", "Mystical Elf", "Silver Fang", "Battle Ox", "Feral Imp" }; them = new[] { "Celtic Guardian" }; break;
            case "exodia": you = new[] { "Exodia the Forbidden One", "Left Arm of the Forbidden One", "Right Arm of the Forbidden One", "Left Leg of the Forbidden One", "Celtic Guardian", "Mystical Elf", "Right Leg of the Forbidden One" }; them = new[] { "Gemini Elf", "Battle Ox" }; break;
            case not null when scenario.StartsWith("sig:"): you = new[] { scenario[4..], "Battle Ox", "Silver Fang", "Mystical Elf", "Battle Ox" }; them = new[] { "Gemini Elf" }; break;
            case not null when scenario.StartsWith("reel:"): you = new[] { "Mystical Elf" }; them = new[] { "Mystical Elf" }; break;   // the trailer's scenes (DuelField.Trailer.cs)
            case "reborn": you = new[] { "Mystical Elf", "Dark Hole", "Monster Reborn", "Battle Ox", "Feral Imp" }; them = new[] { "Gemini Elf", "Battle Ox" }; break;
            case "fiberjar2": you = new[] { "Fiber Jar", "Bottomless Trap Hole", "Silver Fang", "Soul Release", "Mystical Elf", "Feral Imp", "Battle Ox" }; them = new[] { "Gemini Elf", "Battle Ox", "Gemini Elf", "Mystical Elf", "Silver Fang" }; break;
            case "fiberjar": you = new[] { "Fiber Jar", "Silver Fang", "Dark Hole", "Mystical Elf", "Battle Ox", "Feral Imp" }; them = new[] { "Gemini Elf", "Battle Ox" }; break;
            case "direct": you = new[] { "Battle Ox", "Mystical Elf", "Silver Fang", "Feral Imp", "Celtic Guardian" }; them = new[] { "Mystical Space Typhoon" }; break;   // D3: an empty rival field
            case "robbin" or "robbingy": you = new[] { "Robbin' Goblin", "Battle Ox", "Mystical Elf", "Silver Fang", "Feral Imp" }; them = scenario == "robbingy" ? new[] { "Mystical Space Typhoon" } : new[] { "Mystical Elf" }; break;   // 2026-12-04: Robbin' Goblin on the field vs in the GY
            case "servant": you = new[] { "Battle Ox", "Mystical Elf", "Silver Fang", "Feral Imp", "Celtic Guardian" }; them = new[] { "Gravekeeper's Servant" }; break;   // 2026-12-04: the milled card must fly Deck -> GY
            case "jar2": you = new[] { "Morphing Jar #2", "Jar of Greed", "Battle Ox" }.Concat(Enumerable.Repeat("Asura Priest", 37)).ToArray(); them = new[] { "Gemini Elf" }; break;   // 2026-12-31: dug-up Spirits go to the GY although your Set Jar of Greed asks for an answer
            case "fusion": you = new[] { "Flame Manipulator", "Masaki the Legendary Swordsman", "Polymerization", "Mystical Elf", "Silver Fang" }; them = new[] { "Gemini Elf" }; break;
            case not null when stage != null: you = stage.You; them = stage.Them; break;
            default: you = new[] { "Feral Imp", "Sword of Dark Destruction", "Yami", "Celtic Guardian", "Axe of Despair", "Mystical Elf" }; them = new[] { "Shining Abyss" }; break;
        }
        var db = CardDb.Shared;
        var s = new PoC.Engine.DuelSetup { Seed = 1, FirstPlayer = 0, Shuffle = false, Classic = true };
        List<int> Deck(string[] top) => top.Concat(Enumerable.Range(0, 40 - top.Length).Select(i => Filler[i % Filler.Length])).Select(n => db.Named(n).Idx).ToList();
        s.Main[0].AddRange(Deck(you));
        s.Main[1].AddRange(Deck(them));
        if (scenario == "fusion") s.Extra[0].Add(db.Named("Flame Swordsman").Idx);
        foreach (var x in stage?.Extra ?? Array.Empty<string>()) s.Extra[0].Add(db.Named(x).Idx);
        return s;
    }

    /// Answer prompts until one has an option matching f (passing response windows on the way), then take it.
    void Do(Func<Opt, bool> f)
    {
        while (true)
        {
            var p = D.Pending ?? throw new InvalidOperationException("scenario: the duel ended");
            int i = p.Options.FindIndex(o => f(o));
            if (i >= 0) { D.Submit(new Command(p.Player, new[] { i })); return; }
            if (p.Kind == Ask.Respond) { D.Submit(new Command(p.Player, new[] { p.Options.Count - 1 })); continue; }
            // A card's own question on the way (an End Phase effect, a hand-size discard): the plainest answer.
            if (p.Kind == Ask.Pick) { D.Submit(new Command(p.Player, Enumerable.Range(0, p.Min).ToArray())); continue; }
            if (p.Kind is Ask.YesNo or Ask.Choose or Ask.Position) { D.Submit(new Command(p.Player, new[] { p.Kind == Ask.YesNo ? 1 : 0 })); continue; }
            throw new InvalidOperationException($"scenario {scenario}: no matching option in {p}");
        }
    }

    static Func<Opt, bool> Is(Act a, string? card = null, string? target = null) =>
        o => o.Act == a && (card == null || o.Card?.Name == card) && (target == null || o.Target?.Name == target);

    void ScenarioPlay()
    {
        if (StageFor(scenario) is { } stage)
        {
            stage.Lay(this);
            Do(Is(Act.EndTurn));                       // your turn 1
            if (!stage.CpuLive) Do(Is(Act.EndTurn));   // the rival's turn 2, skipped: you start on turn 3
            if (scenario!.StartsWith("sandbox")) SandboxStart();
            if (stage.Then is { } then) { EmptyHands(); then(this); D.RefreshPrompt(); }
            return;
        }
        if (ReelChecking && DisplayServer.GetName() == "headless") Settings.FieldWorlds = false;   // no frames are drawn there, and a world waits for one
        if (scenario!.StartsWith("reel:")) { ReelPlay(scenario[5..]); return; }
        if (scenario!.StartsWith("sig:")) { SigScenario(scenario[4..]); return; }
        switch (scenario)
        {
            case "respondgy":   // Kaiba's Dark Hole fills both GYs, then Gemini Elf meets your Trap Hole: --click=Dark Hole opens his GY
                Do(Is(Act.Summon, "Mystical Elf")); Do(Is(Act.SetSpell, "Trap Hole")); Do(Is(Act.EndTurn));
                Do(Is(Act.Activate, "Dark Hole")); Do(Is(Act.Summon, "Gemini Elf"));
                break;
            case "respond":
                Do(Is(Act.SetSpell, "Trap Hole")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf"));               // stops at your chain prompt
                break;
            case "bighand":   // Pot of Greed three times on turn 1: 8 cards in your hand
                for (int k = 0; k < 3; k++) { Do(Is(Act.Activate, "Pot of Greed")); while (D.Pending is { Kind: Ask.Respond } br) D.Submit(new Command(br.Player, new[] { br.Options.Count - 1 })); }
                break;
            case "slime":   // Metal Reflect Slime summoned as a monster: its panel shows ATK/DEF and its text apart
                Do(Is(Act.SetSpell, "Metal Reflect Slime")); Do(Is(Act.EndTurn)); Do(Is(Act.EndTurn));
                Do(Is(Act.Activate, "Metal Reflect Slime"));
                while (D.Pending is { Kind: Ask.Pick or Ask.Respond or Ask.Position } sr) D.Submit(new Command(sr.Player, sr.Kind == Ask.Respond ? new[] { sr.Options.Count - 1 } : new[] { 0 }));
                break;
            case "veil":   // your MST on Kaiba's White Veil plays live (3000 LP when it leaves)
                Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Celtic Guardian")); Do(Is(Act.Activate, "White Veil"));
                while (D.Pending is { Kind: Ask.Pick or Ask.Respond or Ask.Position } vr) D.Submit(new Command(vr.Player, vr.Kind == Ask.Respond ? new[] { vr.Options.Count - 1 } : new[] { 0 }));
                Do(Is(Act.EndTurn));
                liveMove = Is(Act.Activate, "Mystical Space Typhoon");
                break;
            case "veilcpu":   // Kaiba's turn plays live (he should MST your White Veil)
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.Activate, "White Veil"));
                while (D.Pending is { Kind: Ask.Pick or Ask.Respond or Ask.Position } vc) D.Submit(new Command(vc.Player, vc.Kind == Ask.Respond ? new[] { vc.Options.Count - 1 } : new[] { 0 }));
                liveMove = Is(Act.EndTurn);
                break;
            case "aim":
                Do(Is(Act.SetSpell, "Mirror Force")); Do(Is(Act.SetSpell, "Mirror Force")); Do(Is(Act.SetSpell, "Dust Tornado")); Do(Is(Act.EndTurn));
                Do(Is(Act.Activate, "Mystical Space Typhoon"));
                if (D.Pending is { Kind: Ask.Pick } aimPick) D.Submit(new Command(aimPick.Player, new[] { aimPick.Options.FindLastIndex(o => o.Card?.Name == "Mirror Force") }));
                break;                                            // stops at your chain prompt: which Mirror Force is aimed at?
            case "barrel":
                Do(Is(Act.Summon, "Mystical Elf")); Do(Is(Act.EndTurn));
                Do(Is(Act.Set, "Gemini Elf")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Silver Fang")); Do(Is(Act.EndTurn));
                Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Barrel Dragon"));             // tributes the two monsters
                while (D.Pending is { Kind: Ask.Pick or Ask.Respond } r) D.Submit(new Command(r.Player, r.Kind == Ask.Pick ? Enumerable.Range(0, r.Min).ToArray() : new[] { r.Options.Count - 1 }));
                break;                                            // your Main Phase with Barrel Dragon out
            case "timewizard":
                Do(Is(Act.Summon, "Time Wizard")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.EndTurn));
                while (D.Pending is { Kind: Ask.Respond } r) D.Submit(new Command(r.Player, new[] { r.Options.Count - 1 }));
                break;
            case "dice":
                Do(Is(Act.Summon, "Celtic Guardian"));
                while (D.Pending is { Kind: Ask.Respond } r) D.Submit(new Command(r.Player, new[] { r.Options.Count - 1 }));
                break;                                            // your Main Phase: click Graceful Dice to roll
            case "mutual" or "mutualtrap":
                Do(Is(Act.Summon, "Celtic Guardian")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Celtic Guardian")); if (scenario == "mutualtrap") Do(Is(Act.SetSpell, "Call Of The Haunted")); Do(Is(Act.EndTurn));
                Do(Is(Act.ToBattle)); liveMove = Is(Act.Attack, "Celtic Guardian", "Celtic Guardian");   // the battle plays live
                break;
            case "exodia":
                Do(Is(Act.Summon, "Celtic Guardian")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf"));               // Kaiba plays on live; your next draw is the last piece
                break;
            case "jar2":   // your Morphing Jar #2 is Flip Summoned beside Battle Ox, live: 2 Spirits come up and go to the GY
                Do(Is(Act.Set, "Morphing Jar #2")); Do(Is(Act.SetSpell, "Jar of Greed")); Do(Is(Act.EndTurn)); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Battle Ox")); liveMove = Is(Act.FlipSummon, "Morphing Jar #2");
                break;
            case "fusion":
                Do(Is(Act.Summon, "Flame Manipulator")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Masaki the Legendary Swordsman"));
                Do(Is(Act.Activate, "Polymerization"));          // stops at the Fusion prompts: they and the summon play live
                break;
            case "direct":   // Battle Phase, Battle Ox ready, nothing on Kaiba's field: the DIRECT ATTACK tile (Android D3)
                Do(Is(Act.Summon, "Battle Ox")); Do(Is(Act.EndTurn)); Do(Is(Act.EndTurn)); Do(Is(Act.ToBattle));
                while (D.Pending is { Kind: Ask.Respond } rd) D.Submit(new Command(rd.Player, new[] { rd.Options.Count - 1 }));   // Kaiba passes
                break;
            case "robbin" or "robbingy":   // Battle Ox attacks directly: Kaiba discards 1 (robbin), nothing once Goblin is in the GY (robbingy)
                Do(Is(Act.SetSpell, "Robbin' Goblin")); Do(Is(Act.Summon, "Battle Ox")); Do(Is(Act.EndTurn));
                if (scenario == "robbingy") Do(Is(Act.Activate, "Mystical Space Typhoon"));
                Do(Is(Act.EndTurn));                                            // Kaiba's turn 2
                if (scenario == "robbin") Do(Is(Act.Activate, "Robbin' Goblin"));
                Do(Is(Act.ToBattle)); liveMove = Is(Act.Attack, "Battle Ox");     // the attack and any discard play live
                break;
            case "servant":   // Battle Ox attacks into Kaiba's Gravekeeper's Servant: your top card goes to the GY, live
                Do(Is(Act.Summon, "Battle Ox")); Do(Is(Act.EndTurn));
                Do(Is(Act.Activate, "Gravekeeper's Servant")); Do(Is(Act.EndTurn));
                Do(Is(Act.ToBattle)); liveMove = Is(Act.Attack, "Battle Ox");
                break;
            case "reborn":   // Monster Reborn's pick with both Graveyards in it: the YOURS / OPPONENT tags
                Do(Is(Act.Summon, "Mystical Elf")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.ToBattle)); Do(Is(Act.Attack, "Gemini Elf", "Mystical Elf")); Do(Is(Act.ToMain2)); Do(Is(Act.EndTurn));
                Do(Is(Act.Activate, "Dark Hole")); Do(Is(Act.Activate, "Monster Reborn"));   // stops at the pick
                break;
            case "fiberjar2":   // Fiber Jar with cards already in both Graveyards and banished (banished ones must stay put)
                Do(Is(Act.Set, "Fiber Jar")); Do(Is(Act.SetSpell, "Bottomless Trap Hole")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.Activate, "Bottomless Trap Hole")); Do(Is(Act.EndTurn));   // their Gemini Elf banished
                Do(Is(Act.Summon, "Silver Fang")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Battle Ox")); Do(Is(Act.ToBattle)); Do(Is(Act.Attack, "Battle Ox", "Silver Fang")); Do(Is(Act.ToMain2)); Do(Is(Act.EndTurn));   // Silver Fang to your GY
                Do(Is(Act.Activate, "Soul Release"));
                while (D.Pending is { Kind: not Ask.Main } sr) D.Submit(new Command(sr.Player, sr.Kind == Ask.Pick ? Enumerable.Range(0, Math.Max(1, sr.Min)).ToArray() : new[] { sr.Kind == Ask.Respond ? sr.Options.Count - 1 : 0 }));
                Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.ToBattle));
                liveMove = Is(Act.Attack, "Gemini Elf", "Fiber Jar");
                break;
            case "fiberjar":   // 2026-12-03 playtest: Fiber Jar's reset looked jumbled (hand -> GY -> hand -> Deck)
                Do(Is(Act.Set, "Fiber Jar")); Do(Is(Act.SetSpell, "Dark Hole")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Silver Fang")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Battle Ox")); Do(Is(Act.ToBattle)); Do(Is(Act.Attack, "Gemini Elf", "Silver Fang"));
                liveMove = Is(Act.Attack, "Battle Ox", "Fiber Jar");   // Silver Fang is in the GY; the flip plays live
                break;
            case "scout":
                Do(Is(Act.Set, "Hiro's Shadow Scout")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.EndTurn)); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.ToBattle));   // Kaiba attacks on by himself
                break;
            case "sangan":
                Do(Is(Act.EndTurn)); Do(Is(Act.Summon, "Sangan")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.ToBattle)); liveMove = Is(Act.Attack, "Gemini Elf", "Sangan");
                break;
            case "search":
                Do(Is(Act.Summon, "Sangan")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Gemini Elf")); Do(Is(Act.ToBattle)); Do(Is(Act.Attack, "Gemini Elf", "Sangan"));
                while (D.Pending is { Kind: Ask.Respond } r) D.Submit(new Command(r.Player, new[] { r.Options.Count - 1 }));
                break;                                            // stops at Sangan's search
            default:
                Do(Is(Act.Summon, "Feral Imp"));
                Do(Is(Act.Activate, "Sword of Dark Destruction"));
                Do(Is(Act.Activate, "Yami")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Shining Abyss")); Do(Is(Act.EndTurn));
                Do(Is(Act.Summon, "Celtic Guardian"));
                Do(Is(Act.Activate, "Axe of Despair"));
                if (D.Pending is { Kind: Ask.Pick } pk) D.Submit(new Command(0, new[] { pk.Options.FindIndex(o => o.Card?.Name == "Celtic Guardian") }));
                if (scenario == "target") Do(Is(Act.ToBattle));
                while (D.Pending is { Kind: Ask.Respond } r) D.Submit(new Command(r.Player, new[] { r.Options.Count - 1 }));
                break;
        }
    }

    /// Test hooks, run when a prompt of yours appears.
    void TestHooks()
    {
        // --drag=Card: picks that hand card up and holds it over your middle Monster Zone (D2 shots)
        if (dragName != null && ask?.Kind == Ask.Main)
        {
            var name = dragName!; dragName = null;
            After(1.0, () =>
            {
                bool drop = name.EndsWith('!');   // --drag=Card! also lets go there
                if (drop) name = name[..^1];
                if (views.Values.FirstOrDefault(v => v.Card.Name == name && v.S is { Loc: Loc.Hand, Side: 0 }) is not { } w) return;
                hovered = w.Card.Uid;
                if (TryBeginCardDrag()) GetViewport().WarpMouse(cam.UnprojectPosition(Grid3(new St(Loc.Monster, 2, 0, false, false, 0, 0, 0)) + new Vector3(0.3f, 0.35f, 0.25f)));
                if (drop) After(0.8, () =>
                {
                    EndCardDrag(); GetViewport().WarpMouse(new Vector2(W / 2, 40));   // the finger lifts off
                    // with --chip=LABEL: then presses that button of the dropped card's column
                    if (chipName is { } cn && dropUid >= 0 && TouchItems(dropUid)?.FirstOrDefault(i => i.Text.Contains(Chip!, StringComparison.OrdinalIgnoreCase)) is { Do: { } press }) { ChipDone(); After(0.8, press); }
                });
            });
        }
        // --pick=A,B: taps those cards in a pick prompt (tributes...)
        if (pickNames != null && ask?.Kind == Ask.Pick)
        {
            var names = pickNames; pickNames = null;
            After(1.0, () => { foreach (var n in names) TogglePick(ask!.Options.FindIndex(o => o.Card?.Name == n)); });
        }
        if (chipName != null && sheetLabels.FindIndex(l => l.Contains(Chip!, StringComparison.OrdinalIgnoreCase)) is int ci and >= 0)
        {
            var want = Chip!; ChipDone();
            // looked up again when pressed: a pick rebuilds its sheet (--pick taps first), so the first button is stale
            After(1.4, () => { if (sheetLabels.FindIndex(l => l.Contains(want, StringComparison.OrdinalIgnoreCase)) is int k and >= 0) sheetChips[k](); });
        }
        if (pointName != null)
        {
            var name = pointName; pointName = null;
            After(0.6, () =>
            {
                var v = name.StartsWith("deck:") ? PileTop(name[5] - '0', Loc.Deck)   // --point=deck:0 / deck:1
                    : views.Values.OrderBy(v => v.S.Side).FirstOrDefault(v => v.Card.Name == name && v.S.Loc is Loc.Hand or Loc.Monster or Loc.Spell or Loc.Field);   // yours first: the rival may hold one too
                if (v == null) return;
                var at = cam.UnprojectPosition(v.Root.GlobalPosition);
                GetViewport().WarpMouse(at);
                After(0.8, () => GetViewport().WarpMouse(at + Vector2.One));   // again: a warp before the window has focus is lost
            });
        }
        if (clickName != null)
        {
            var name = clickName; clickName = null;
            if (name == "duelmenu") { After(3.0, ToggleDuelMenu); return; }   // --click=duelmenu / emotes: those panels (Android D7 shots)
            if (name == "emotes") { After(3.0, EmWheelOpen); return; }
            if (name == "portrait") { After(3.0, () => Portrait(D.P(0).Hand[0])); return; }   // the activation cut-in (D8 shots)
            if (name == "phasemenu") { After(1.0, () => { if (phasePrompt != null) OpenMenu(phasePrompt); }); return; }   // --click=phasemenu: the right-click phase arc
            After(1.0, () =>
            {
                var v = views.Values.OrderBy(v => v.S.Side).FirstOrDefault(v => v.Card.Name == name && v.S.Loc is Loc.Hand or Loc.Monster or Loc.Spell or Loc.Field or Loc.Grave);
                if (v != null) { GetViewport().WarpMouse(cam.UnprojectPosition(v.Root.GlobalPosition)); CardLeft(v.Card.Uid); }
                // --chip with --click: a button of what the click opened (the attack band's ✕ / DIRECT ATTACK)
                if (chipName is { } cn && sheetLabels.FindIndex(l => l.Contains(Chip!, StringComparison.OrdinalIgnoreCase)) is int k and >= 0) { ChipDone(); After(1.0, sheetChips[k]); }
            });
        }
    }

    /// `--aicheck=N`: headless check of the CPU AI. N duels against the demo bot and N against itself, random
    /// decks.json decks; every duel must finish. Prints a summary and quits.
    void AiCheck(int n)
    {
        var db = CardDb.Shared;
        var decks = db.DeckNames().ToList();
        int done = 0, wins = 0, mirror = 0, errors = 0;
        for (int i = 0; i < n * 2; i++)
        {
            bool vsAi = i >= n;
            var r = new Rng((ulong)(5000 + i));
            var setup = new PoC.Engine.DuelSetup { Seed = r.Next(), FirstPlayer = r.Int(2) };
            for (int pl = 0; pl < 2; pl++) { var (m, e) = db.Deck(decks[r.Int(decks.Count)]); setup.Main[pl].AddRange(m); setup.Extra[pl].AddRange(e); }
            try
            {
                D = new Duel(setup);
                bot = new Rng((ulong)(7000 + i));
                var cpu = new Ai(1, (ulong)i);
                var other = new Ai(0, (ulong)i + 77);
                int steps = 0;
                while (!D.Over && steps++ < 4000) D.Submit(D.Pending!.Player == 1 ? cpu.Decide(D) : vsAi ? other.Decide(D) : Bot(D.Pending!));
                if (!D.Over) { errors++; GD.PrintErr($"aicheck: duel {i} did not finish (turn {D.Turn})"); continue; }
                if (vsAi) mirror++; else { done++; if (D.Winner == 1) wins++; }
            }
            catch (Exception e) { errors++; GD.PrintErr($"aicheck: duel {i} turn {D?.Turn}: {e.InnerException?.Message ?? e.Message}"); GD.PrintErr(e.InnerException?.StackTrace ?? e.StackTrace ?? ""); }
        }
        GD.Print($"aicheck: vs demo bot {done}/{n} finished, AI won {wins}; AI vs AI {mirror}/{n} finished; errors {errors}");
        GetTree().Quit(errors == 0 ? 0 : 1);
    }
}
