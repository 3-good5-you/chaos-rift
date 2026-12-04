namespace PoC.Engine;

/// The 3.0 expansion test groups (game/CARD_TEST_PLAN.md) and the bugs already reported on similar cards, so each
/// group's lab page and its automatic checks (Engine.Check `grouptest <group>`) look for them again.
/// Bug sources: publish/itch/devlog-2.x patch notes, game/LAB_REPORT.md fixes F1-F46, game/NEXT_SESSION.md.
public static class TestGroups
{
    /// Bug classes seen before. Id -> what went wrong (with the cards it happened to).
    public static readonly Dictionary<string, string> Bugs = new()
    {
        ["NOTARGET"] = "Could be activated / paid for with nothing to affect (Armed Dragon LV7/LV10, Demise, Dimension Fusion, Earthquake, Malevolent Catastrophe, Owner's Seal, Special Hurricane, MST with no Spell/Trap). Needs a legal target before it is offered.",
        ["TRIBUTECOST"] = "A \"Tribute\" cost moved the card to the GY instead of Tributing it, so Tribute triggers never saw it (A-Team, Ancient Gear Cannon, Blockman, Chrysalis, Armed Dragon LV10).",
        ["TURNLOCK"] = "\"Cannot attack / activate this turn\" missed monsters Summoned after it resolved; it must lock the whole turn (Amazoness Call, Diffusion Wave-Motion, Feather Shot).",
        ["TARGETGONE"] = "Its target left before it resolved and the card stayed on the field doing nothing (Nightmare Wheel, Spellbinding Circle, Shadow Spell, Rare Metalmorph, Mask of Dispel).",
        ["BANISH"] = "\"Banish\" sent the card to the GY first, so GY effects still triggered (Bottomless Trap Hole, D.D. Crazy Beast, Banisher of the Light).",
        ["REVIVE"] = "A Ritual / \"must first be Special Summoned\" monster could be revived without a proper Summon (Gate Guardian, Dark Necrofear, BLS). Engine Check `summons` / `proper`.",
        ["NORMALSUMMON"] = "Could be Normal Summoned / Set when its text forbids it (or the other way round). Engine Check `summons`.",
        ["FROMHAND"] = "A Spell/Trap reacted from the hand (Dragon Capture Jar).",
        ["ONCEPER"] = "\"Once per turn / per battle\" could be used again (Injection Fairy Lily, Timaeus).",
        ["FLIPBANISH"] = "A Flip effect did not run when its monster was destroyed while banishing (Banisher of the Light, Macro Cosmos).",
        ["DAMAGESTEP"] = "Ran at the wrong step: \"start of the Damage Step\" ran at damage calculation (Armed Dragon LV10 White); damage-calculation boosts not shown on the card.",
        ["TRIBUTEDHAND"] = "\"If this card is Tributed / sent to the GY\" only fired from the field, not from the hand (Cyber Angel Benten / Idaten).",
        ["DAMAGESOURCE"] = "\"Damage from your opponent's cards\" also blocked or counted your own (Hallowed Life Barrier).",
        ["DISCARDCOST"] = "Reacted to any card mentioning \"discard\", costs included; only a discard on resolution counts (Gravekeeper's Watcher, Gemini Imps).",
        ["LPCOST"] = "Paid an LP cost it could not afford (to 0 LP) instead of following the rule (Darkbishop / Desrook / Infernalqueen Archfiend).",
        ["SEARCHSHOW"] = "A card added from the Deck to the hand was not shown to the opponent (Sangan, Witch of the Black Forest).",
        ["CPUMISUSE"] = "The CPU used it badly: boosts on your monsters, weakening its own, removal with nothing to hit, chaining a second removal onto a card already going, Setting a Spell it could activate now.",
        ["SUMMONEDONLY"] = "A \"Special Summoned\" condition also turned on for a Normal / Tribute Summon (Destiny HERO - Dreadmaster).",
        ["DIRECTATTACK"] = "A second / extra attack could go direct when the text says monsters only, or a direct attack stopped halfway (Tyrant Wing, Chimeratech Overdragon).",
        ["FUSIONREMEMBER"] = "Fusion material / sent cards not remembered, so the result got the wrong ATK (Future Fusion, Ultimate Ancient Gear Golem revive).",
        ["COUNTERS"] = "Named counters (Spell, A-Counter...) not shown on the card (UI U1).",
        ["COIN"] = "A kept coin result (Heads/Tails) is invisible (UI U2).",
        ["DECLARE"] = "\"Declare a card / Type / Attribute\" uses a plain text list (UI U4).",
        ["CHAINDOUBLE"] = "Effects that ask you to choose played their animation twice; chain links flashed twice.",
        ["SPELLSPEED"] = "Offered at the wrong time: Main Phase 2 when the ruling forbids it (Soul Charge), Quick Effect when the text has none (Hero's Rule 1).",
    };

    /// What to check in each group (the bug classes above that fit its cards). Every group also gets CPUMISUSE.
    public static readonly Dictionary<string, string[]> Watch = new()
    {
        ["Coin / dice"] = new[] { "COIN", "CHAINDOUBLE", "ONCEPER" },
        ["Flip effects"] = new[] { "FLIPBANISH", "NOTARGET", "SEARCHSHOW", "NORMALSUMMON" },
        ["Direct attack / attack twice / piercing"] = new[] { "DIRECTATTACK", "DAMAGESTEP", "ONCEPER" },
        ["Hand-discard by opponent triggers"] = new[] { "DISCARDCOST", "TRIBUTEDHAND" },
        ["Cannot be attacked / targeted"] = new[] { "TURNLOCK", "DAMAGESOURCE" },
        ["Summon triggers"] = new[] { "SUMMONEDONLY", "NOTARGET", "SEARCHSHOW" },
        ["Stat changes (ATK/DEF)"] = new[] { "DAMAGESTEP", "TARGETGONE", "CPUMISUSE" },
        ["Burn / LP"] = new[] { "DAMAGESOURCE", "LPCOST", "NOTARGET" },
        ["Draw / search"] = new[] { "SEARCHSHOW", "SPELLSPEED", "NOTARGET" },
        ["Equip Spells"] = new[] { "TARGETGONE", "CPUMISUSE", "DAMAGESTEP" },
        ["Destroy / remove monsters"] = new[] { "NOTARGET", "BANISH", "TARGETGONE", "FROMHAND" },
        ["Destroy Spell/Trap"] = new[] { "NOTARGET", "FROMHAND", "CHAINDOUBLE" },
        ["Field Spells"] = new[] { "DAMAGESTEP" },
        ["Position change"] = new[] { "NOTARGET", "TURNLOCK" },
        ["Six Samurai"] = new[] { "ONCEPER", "TRIBUTECOST", "NORMALSUMMON", "REVIVE" },
        ["LV monsters"] = new[] { "REVIVE", "NORMALSUMMON", "NOTARGET", "TRIBUTECOST" },
        ["Spell Counters"] = new[] { "COUNTERS", "ONCEPER" },
        ["Other counters"] = new[] { "COUNTERS", "ONCEPER" },
        ["Gemini"] = new[] { "NORMALSUMMON", "REVIVE", "SUMMONEDONLY" },
        ["Fusion monsters"] = new[] { "REVIVE", "FUSIONREMEMBER", "NORMALSUMMON" },
        ["Union"] = new[] { "TARGETGONE", "ONCEPER", "DAMAGESTEP" },
        ["Toon"] = new[] { "DIRECTATTACK", "NORMALSUMMON", "TARGETGONE" },
        ["Ritual"] = new[] { "REVIVE", "TRIBUTEDHAND", "TRIBUTECOST" },
        ["Protection / negate on target"] = new[] { "DAMAGESTEP", "CHAINDOUBLE" },
        ["Fusion helpers (substitutes, materials)"] = new[] { "FUSIONREMEMBER", "REVIVE" },
        ["Continuous locks (floodgates)"] = new[] { "TURNLOCK", "SPELLSPEED" },
        ["Tribute or send self for effect"] = new[] { "TRIBUTECOST", "NOTARGET", "TRIBUTEDHAND", "ONCEPER" },
        ["Battle-result effects"] = new[] { "DAMAGESTEP", "ONCEPER", "DIRECTATTACK", "BANISH" },
        ["Tribute-summon / Monarch-style"] = new[] { "SUMMONEDONLY", "NOTARGET", "TRIBUTECOST" },
        ["Graveyard triggers (sent to GY)"] = new[] { "BANISH", "TRIBUTEDHAND", "FLIPBANISH" },
        ["Summon conditions / Special Summon"] = new[] { "NORMALSUMMON", "REVIVE", "SUMMONEDONLY" },
        ["Phase triggers (Standby/End)"] = new[] { "LPCOST", "ONCEPER", "TARGETGONE" },
        ["Other monster effects"] = new[] { "NOTARGET", "ONCEPER", "SPELLSPEED" },
        ["Negate (Counter Traps etc.)"] = new[] { "SPELLSPEED", "CHAINDOUBLE", "FROMHAND", "LPCOST" },
        ["Special Summon spells/traps"] = new[] { "REVIVE", "NOTARGET", "TARGETGONE" },
        ["Graveyard / banish manipulation"] = new[] { "BANISH", "NOTARGET", "REVIVE" },
        ["Hand / discard"] = new[] { "DISCARDCOST", "SEARCHSHOW", "NOTARGET" },
        ["Attack / battle control"] = new[] { "TURNLOCK", "DAMAGESTEP", "TARGETGONE" },
        ["Other Spells/Traps"] = new[] { "NOTARGET", "FROMHAND", "SPELLSPEED" },
        ["Continuous Spell/Trap rules"] = new[] { "TURNLOCK", "TARGETGONE", "LPCOST" },
        ["Gladiator Beasts"] = new[] { "NORMALSUMMON", "SUMMONEDONLY", "REVIVE", "DAMAGESTEP" },
        ["Lightsworn + mill"] = new[] { "BANISH", "ONCEPER", "NOTARGET" },
        ["A-Counters (Alien)"] = new[] { "COUNTERS", "DAMAGESTEP" },
        ["Deck face-up / odd rules"] = new[] { "TURNLOCK" },
    };

    public static string[] For(string group) => (Watch.TryGetValue(group, out var w) ? w : Array.Empty<string>()).Append("CPUMISUSE").Distinct().ToArray();

    /// File-name form of a group ("Burn / LP" -> "burn-lp").
    public static string Slug(string group) => System.Text.RegularExpressions.Regex.Replace(group.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    public static string? FromSlug(string s) => Watch.Keys.FirstOrDefault(g => Slug(g) == s || g.Equals(s, StringComparison.OrdinalIgnoreCase));
}
