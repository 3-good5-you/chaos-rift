using PoC.Engine;

namespace PoC.Game.UI;

/// `--cardlab=complex-effects` (game/complexlab.bat): the riskiest card effects of the 2026-12-31 list, the five fixed that day first.
/// Rows, picks and `--fieldlabcheck` work as in DuelField.FieldLab.cs.
public partial class DuelField
{
    const string ComplexLab = "Complex effects";   // picks go to labs/picks/complex-effects.txt

    const string Bird = "Neo-Spacian Air Hummingbird";
    static Card Find(Duel d, int side, string name) => d.Cards.Last(c => c.Name == name && c.Controller == side);
    static bool On(Duel d, int side, string name) => d.P(side).MonstersOnField.Any(c => c.Name == name);
    static int Full(Duel d) => d.Setup.StartingLp;

    /// A monster that plays as an Equip Card, already on `host`.
    void LabEquip(string name, string host, string? mark = null)
    {
        Lab(0, "SPELL/TRAP FACE-UP", name);
        var c = Find(D, 0, name); c.EquippedTo = Find(D, 0, host); if (mark != null) c.Vars[mark] = 1;
        D.Seq++;
    }

    static readonly FieldTest[] ComplexTests =
    {
        new("1  Phantom of Chaos", "Phantom of Chaos",
            "1. Use Phantom's effect and banish Air Hummingbird.\n2. Use Phantom again: it now has Air Hummingbird's effect.\n3. Attack directly.",
            "2. You gain 1000 LP (500 for each card in the rival's hand), once.\n3. The rival takes no battle damage.",
            f => { f.Lab(0, "ATTACK", "Phantom of Chaos"); f.Lab(0, "GRAVEYARD", Bird); f.Lab(1, "HAND", "Kuriboh", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Phantom of Chaos"), Mv(Act.Activate, "Phantom of Chaos", d => Scripts.NameOf(Find(d, 0, "Phantom of Chaos")) == Bird),
                Mv(Act.ToBattle, null, d => d.P(0).Lp == Full(d) + 1000 && !CanNow(d, Act.Activate, "Phantom of Chaos")), Mv(Act.Attack, "Phantom of Chaos") },
            d => d.P(1).Lp == Full(d)),
        new("2  Neo-Spacian Dark Panther", "Neo-Spacian Dark Panther",
            "1. Use Dark Panther's effect on Air Hummingbird.\n2. Use Dark Panther again.",
            "2. You gain 1000 LP, once. Its name goes back to normal in the End Phase.",
            f => { f.Lab(0, "ATTACK", "Neo-Spacian Dark Panther"); f.Lab(1, "ATTACK", Bird); f.Lab(1, "HAND", "Kuriboh", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Neo-Spacian Dark Panther"), Mv(Act.Activate, "Neo-Spacian Dark Panther") },
            d => d.P(0).Lp == Full(d) + 1000 && !CanNow(d, Act.Activate, "Neo-Spacian Dark Panther")),
        new("3  Elemental HERO Divine Neos", "Elemental HERO Divine Neos",
            "1. Use Divine Neos' effect and banish Air Hummingbird.\n2. Use Divine Neos again.",
            "1. It gains 500 ATK.\n2. You gain 1000 LP, once.",
            f => { f.Lab(0, "ATTACK", "Elemental HERO Divine Neos"); f.Lab(0, "GRAVEYARD", Bird); f.Lab(1, "HAND", "Kuriboh", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Elemental HERO Divine Neos"), Mv(Act.Activate, "Elemental HERO Divine Neos") },
            d => d.P(0).Lp == Full(d) + 1000 && !CanNow(d, Act.Activate, "Elemental HERO Divine Neos")),
        new("4  Slash Draw", "Slash Draw",
            "1. Activate Slash Draw and discard Kuriboh.\n2. Try the second Slash Draw.",
            "1. One card goes from your Deck to the GY, you draw and show 1 card, then 1 card goes back from the GY.\n2. It can't be activated: 1 per turn.",
            f => { f.Lab(0, "HAND", "Slash Draw", "Slash Draw", "Kuriboh"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Slash Draw"), Card1("Kuriboh") },
            d => d.P(0).Hand.Any(c => c.Name == "Slash Draw") && !CanNow(d, Act.Activate, "Slash Draw")),
        new("5  Timaeus the Knight of Destiny", "Timaeus the Knight of Destiny",
            "Attack Blue-Eyes Ultimate Dragon with Timaeus. He is destroyed (his own effect makes it a tie). Say Yes.",
            "3 Legendary Knights come: one from your hand, one from your Deck, one from your GY. It used to look in the GY only.",
            f =>
            {
                f.Lab(0, "ATTACK", "Timaeus the Knight of Destiny"); f.Lab(0, "HAND", "Legendary Knight Timaeus"); f.Lab(0, "DECK TOP", "Legendary Knight Critias"); f.Lab(0, "GRAVEYARD", "Legendary Knight Hermos");
                f.D.Flags[$"proper{Find(f.D, 0, "Legendary Knight Hermos").Uid}"] = 1;   // was Summoned properly before
                f.Lab(1, "ATTACK", "Blue-Eyes Ultimate Dragon");
            },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Timaeus the Knight of Destiny"), Say("Yes", d => !On(d, 0, "Timaeus the Knight of Destiny")) },
            d => d.P(0).MonstersOnField.Count(c => c.Name.StartsWith("Legendary Knight")) == 3),

        new("6  Legendary Knight Hermos", "Legendary Knight Hermos",
            "1. End your turn. Blue-Eyes attacks Hermos: say Yes and copy Marshmallon.\n2. Look at Hermos in your next turn.",
            "1. Hermos is called Marshmallon and isn't destroyed. You take the battle damage.\n2. It still is Marshmallon, until the End Phase of that turn.",
            f => { f.Lab(0, "ATTACK", "Legendary Knight Hermos"); f.Lab(0, "GRAVEYARD", "Marshmallon"); f.Lab(1, "ATTACK", "Blue-Eyes White Dragon"); },
            new[] { Mv(Act.EndTurn), Say("Yes"), Card1("Marshmallon"), Mv(Act.EndTurn, null, d => Scripts.NameOf(Find(d, 0, "Legendary Knight Hermos")) == "Marshmallon") },
            d => On(d, 0, "Legendary Knight Hermos") && Scripts.NameOf(Find(d, 0, "Legendary Knight Hermos")) != "Marshmallon"),
        new("7  Goddess Bow", "Goddess Bow",
            "Goddess Bow (its Spell isn't in the game yet) is already equipped to Battle Ox. Attack directly. The rival has two Sakuretsu Armor Set.",
            "If the rival uses one, it is negated, and Battle Ox could attack twice. The second Sakuretsu Armor works. The rival may also use neither, because it sees the Bow.",
            f => { f.Lab(0, "ATTACK", "Battle Ox"); f.LabEquip("Goddess Bow", "Battle Ox", "bow"); f.Lab(1, "SPELL/TRAP SET", "Sakuretsu Armor", "Sakuretsu Armor"); },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Battle Ox") },
            d => On(d, 0, "Battle Ox") ? d.P(1).Lp == Full(d) - 1700 : d.P(1).Grave.Count(c => c.Name == "Sakuretsu Armor") == 2),
        new("8  Time Magic Hammer", "Time Magic Hammer",
            "The Hammer (its Spell isn't in the game yet) is already equipped to Battle Ox.\n1. Attack Summoned Skull and roll the die.\n2. Play on for as many turns as the die shows.",
            "1. Summoned Skull is banished, Battle Ox survives.\n2. It comes back in the Standby Phase of that turn.",
            f => { f.Lab(0, "ATTACK", "Battle Ox"); f.LabEquip("Time Magic Hammer", "Battle Ox"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Battle Ox"), Say("Yes") },
            d => On(d, 0, "Battle Ox") && d.P(1).Banished.Any(c => c.Name == "Summoned Skull")),
        new("9  Diabound Kernel", "Diabound Kernel",
            "1. Use Diabound's effect on Battle Ox.\n2. End your turn.",
            "1. Battle Ox loses 1800 ATK this turn and Diabound is banished.\n2. Diabound comes back in the rival's Standby Phase.",
            f => { f.Lab(0, "ATTACK", "Diabound Kernel"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Diabound Kernel"), Mv(Act.EndTurn, null, d => !On(d, 0, "Diabound Kernel") && d.Atk(Find(d, 1, "Battle Ox")) == 0) },
            d => On(d, 0, "Diabound Kernel")),
        new("10  Mirror Force Dragon", "Mirror Force Dragon",
            "End your turn. Summoned Skull attacks Kuriboh: say Yes.",
            "Every card the rival controls is destroyed, the Set card too.",
            f => { f.Lab(0, "ATTACK", "Mirror Force Dragon", "Kuriboh"); f.Lab(1, "ATTACK", "Summoned Skull"); f.Lab(1, "SPELL/TRAP SET", "Seven Tools of the Bandit"); },
            new[] { Mv(Act.EndTurn), Say("Yes") },
            d => !On(d, 1, "Summoned Skull") && d.P(1).Grave.Any(c => c.Name == "Seven Tools of the Bandit")),
        new("11  Jetroid", "Jetroid",
            "End your turn. Summoned Skull attacks Jetroid: activate Mirror Force from your hand.",
            "Mirror Force is offered from your hand and destroys Summoned Skull.",
            f => { f.Lab(0, "ATTACK", "Jetroid"); f.Lab(0, "HAND", "Mirror Force"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.EndTurn), Mv(Act.Activate, "Mirror Force") },
            d => On(d, 0, "Jetroid") && !On(d, 1, "Summoned Skull")),
        new("12  Double Spell", "Double Spell",
            "Activate Double Spell, discard Pot of Greed, choose Raigeki in the rival's GY.",
            "Raigeki destroys the rival's monsters as if you had used it, then goes back to the rival's GY.",
            f => { f.Lab(0, "HAND", "Double Spell", "Pot of Greed"); f.Lab(1, "GRAVEYARD", "Raigeki"); f.Lab(1, "ATTACK", "Summoned Skull", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Double Spell") },
            d => !d.P(1).MonstersOnField.Any() && d.P(1).Grave.Any(c => c.Name == "Raigeki")),
        new("13  Cyber Valley: attacked", "Cyber Valley",
            "End your turn. The rival attacks Cyber Valley: say Yes.",
            "Cyber Valley is banished, you draw 1 card and the Battle Phase ends: the second monster can't attack.",
            f => { f.Lab(0, "ATTACK", "Cyber Valley"); f.Lab(1, "ATTACK", "Summoned Skull", "Battle Ox"); },
            new[] { Mv(Act.EndTurn), Say("Yes"), Mv(Act.EndTurn, null, d => d.P(0).Lp == Full(d) && d.P(0).Hand.Count == 2) },
            d => d.P(0).Banished.Any(c => c.Name == "Cyber Valley")),
        new("14  Cyber Valley: draw 2", "Cyber Valley",
            "Use Cyber Valley's effect with Kuriboh.",
            "Both are banished and you draw 2 cards.",
            f => { f.Lab(0, "ATTACK", "Cyber Valley", "Kuriboh"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Cyber Valley") },
            d => d.P(0).Banished.Count == 2 && d.P(0).Hand.Count == 2),
        new("15  Arcana Force XXI - The World", "Arcana Force XXI - The World",
            "The World stands with Heads. End your turn, say Yes and send Kuriboh and Battle Ox to the GY.",
            "The rival's whole turn is skipped: it is your turn again and it drew no card.",
            f => { f.Lab(0, "ATTACK", "Kuriboh", "Battle Ox", "Arcana Force XXI - The World"); Find(f.D, 0, "Arcana Force XXI - The World").Vars["arcana"] = 1; f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.EndTurn), Say("Yes") },
            d => d.TurnPlayer == 0 && On(d, 0, "Arcana Force XXI - The World") && d.P(1).Hand.Count == 0 && On(d, 1, "Summoned Skull")),
        new("16  Spell Canceller", "Spell Canceller",
            "Look at Battle Ox (it has Axe of Despair) and try to activate Pot of Greed.",
            "Battle Ox has only its own 1700 ATK, and Pot of Greed can't be activated.",
            f => { f.Lab(0, "ATTACK", "Spell Canceller", "Battle Ox"); f.LabEquip("Axe of Despair", "Battle Ox"); f.Lab(0, "HAND", "Pot of Greed"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.ToBattle, null, d => d.Atk(Find(d, 0, "Battle Ox")) == 1700 && !CanNow(d, Act.Activate, "Pot of Greed")) },
            _ => true),
        new("17  Final Attack Orders", "Final Attack Orders",
            "Activate Final Attack Orders, then try to change a battle position.",
            "Every face-up monster turns to Attack Position, each one once, and none can be changed.",
            f => { f.Lab(0, "SPELL/TRAP SET", "Final Attack Orders"); f.Lab(0, "DEFENSE", "Battle Ox"); f.Lab(1, "DEFENSE", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Final Attack Orders") },
            d => d.FaceUpMonsters.Count() == 2 && d.FaceUpMonsters.All(c => c.Attack) && !CanNow(d, Act.ChangePos, "Battle Ox")),
        new("18  Prohibition", "Prohibition",
            "Activate Prohibition, type \"pot of\" in the search box and declare Pot of Greed. Then try to use your Pot of Greed.",
            "Pot of Greed can be neither activated nor Set, by either player.",
            f => { f.Lab(0, "HAND", "Prohibition", "Pot of Greed"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Activate, "Prohibition"), Say("Pot of Greed") },
            d => !CanNow(d, Act.Activate, "Pot of Greed") && !CanNow(d, Act.SetSpell, "Pot of Greed")),
        new("19  Helpoemer", "Helpoemer",
            "End your turn. Summoned Skull destroys Helpoemer.",
            "At the end of the rival's Battle Phase it discards 1 random card, and again in each of its later Battle Phases while Helpoemer lies in your GY.",
            f => { f.Lab(0, "ATTACK", "Helpoemer"); f.Lab(1, "ATTACK", "Summoned Skull"); f.Lab(1, "HAND", "Blue-Eyes White Dragon", "Blue-Eyes White Dragon"); },
            new[] { Mv(Act.EndTurn), Mv(Act.EndTurn, null, d => d.P(1).Grave.Count == 1) },
            d => d.P(0).Grave.Any(c => c.Name == "Helpoemer")),
        new("20  Eucalyptus Mole: Summoned", "Eucalyptus Mole",
            "Normal Summon Eucalyptus Mole, say Yes and pick Silver Fang.",
            "Silver Fang comes from your Deck face-down in Defense Position, then the Mole turns to Defense Position.",
            f => { f.Lab(0, "HAND", "Eucalyptus Mole"); f.Lab(0, "DECK TOP", "Silver Fang"); f.Lab(1, "ATTACK", "Battle Ox"); },
            new[] { Mv(Act.Summon, "Eucalyptus Mole"), Say("Yes") },
            d => Find(d, 0, "Silver Fang") is { Loc: Loc.Monster, FaceUp: false } && Find(d, 0, "Eucalyptus Mole").Defense),
        new("21  Eucalyptus Mole: destroyed", "Eucalyptus Mole",
            "Attack Summoned Skull with Eucalyptus Mole, say Yes and pick Big Koala.",
            "Big Koala comes from your Deck. Until the end of the next turn it has 4700 ATK and Silver Fang 2000 (their DEF is added).",
            f => { f.Lab(0, "ATTACK", "Eucalyptus Mole", "Silver Fang"); f.Lab(0, "DECK TOP", "Big Koala"); f.Lab(1, "ATTACK", "Summoned Skull"); },
            new[] { Mv(Act.ToBattle), Mv(Act.Attack, "Eucalyptus Mole"), Say("Yes") },
            d => On(d, 0, "Big Koala") && d.Atk(Find(d, 0, "Big Koala")) == 4700 && d.Atk(Find(d, 0, "Silver Fang")) == 2000),
        new("22  Interdimensional Matter Transporter", "Interdimensional Matter Transporter",
            "1. Activate the Set Trap on Battle Ox.\n2. End your turn.",
            "1. Battle Ox is banished.\n2. It comes back in the End Phase.",
            f => { f.Lab(0, "SPELL/TRAP SET", "Interdimensional Matter Transporter"); f.Lab(0, "ATTACK", "Battle Ox"); f.Lab(1, "SET MONSTER", "Mystical Elf"); },
            new[] { Mv(Act.Activate, "Interdimensional Matter Transporter"), Mv(Act.EndTurn, null, d => d.P(0).Banished.Any(c => c.Name == "Battle Ox")) },
            d => On(d, 0, "Battle Ox")),
    };
}
