using PoC.Engine;
using Sc = PoC.Check.Scenarios.Sc;

namespace PoC.Check;

/// 2026-12-23: a cost that can't be paid stops the activation. "Banish ... from your GY" under Necrovalley, "send ... to the GY" under
/// Macro Cosmos. Each row is asked twice: without the lock (it must be offered, or the row proves nothing) and with it.
static partial class LabTests
{
    static void Costs(Action<string, Action<Action<bool, string>>> T)
    {
        const string Skull = "Summoned Skull", Kuri = "Kuriboh", Elf = "Mystical Elf", Valley = "Necrovalley", Macro = "Macro Cosmos";
        void Row(string card, string lockCard, string[] mine, string[] theirs, Action<Sc> board, bool respond = false)
            => T($"Cost: {card} under {lockCard}", c =>
            {
                foreach (bool locked in new[] { false, true })
                {
                    var s = T3(mine.Prepend(card).Append(lockCard).ToArray(), theirs.Append(Kuri).ToArray());
                    if (locked) SetTrap(s, 0, lockCard, up: true);
                    board(s); s.D.RefreshPrompt();
                    bool on = s.D.Pending!.Options.Any(o => o.Act == Act.Activate && o.Card?.Name == card);
                    c(on == !locked, locked ? "offered though its cost can't be paid" : $"never offered on this board, the row proves nothing: {string.Join(", ", s.D.Pending.Options)}");
                }
            });
        void Gr(Sc s, params string[] n) { foreach (var k in n) Gy(s, 0, k); }

        Row("Strike Ninja", Valley, new[] { Skull, Kuri }, new string[0], s => { Put(s, 0, "Strike Ninja"); Gr(s, Skull, Kuri); });
        Row("Lekunga", Valley, new[] { "Mother Grizzly", "7 Colored Fish" }, new string[0], s => { Put(s, 0, "Lekunga"); Gr(s, "Mother Grizzly", "7 Colored Fish"); });
        Row("White Knight Lord", Valley, new[] { Skull, Kuri, Elf }, new string[0], s => { Hand(s, 0, "White Knight Lord"); Gr(s, Skull, Kuri, Elf); });
        Row("Survival Instinct", Valley, new[] { "Uraby" }, new string[0], s => { SetTrap(s, 0, "Survival Instinct"); Gr(s, "Uraby"); });
        Row("Armed Dragon LV5", Macro, new[] { Skull }, new[] { Elf }, s => { Put(s, 0, "Armed Dragon LV5"); Put(s, 1, Elf); Hand(s, 0, Skull); });
        Row("Rescue Cat", Macro, new[] { "Kuriboh", "Nimble Momonga", "Nimble Momonga" }, new string[0], s => Put(s, 0, "Rescue Cat"));
        Row("Spell Reproduction", Macro, new[] { "Pot of Greed", "Fissure", "Dark Hole" }, new string[0], s => { Hand(s, 0, "Spell Reproduction", "Fissure", "Dark Hole"); Gr(s, "Pot of Greed"); });
        Row("Zombie Master", Macro, new[] { Skull, "Skull Servant" }, new string[0], s => { Put(s, 0, "Zombie Master"); Hand(s, 0, Skull); Gr(s, "Skull Servant"); });
        Row("Elemental HERO Tempest", Macro, new[] { Skull }, new string[0], s => { Put(s, 0, "Elemental HERO Tempest"); Put(s, 0, Skull); });
        Row("Advanced Crystal Beast Cobalt Eagle", Macro, new[] { "Advanced Dark" }, new string[0], s => Hand(s, 0, "Advanced Crystal Beast Cobalt Eagle"));
        Row("Wave-Motion Cannon", Macro, new string[0], new string[0], s => { var w = SetTrap(s, 0, "Wave-Motion Cannon", up: true); w.Vars["wave"] = 1; });
        Row("Rock Bombardment", Macro, new[] { "Giant Soldier of Stone" }, new string[0], s => SetTrap(s, 0, "Rock Bombardment"));
        Row("Cross Porter", Macro, new[] { "Neo-Spacian Aqua Dolphin" }, new string[0], s => { Put(s, 0, "Cross Porter"); Hand(s, 0, "Neo-Spacian Aqua Dolphin"); });
        Row("Gift of the Martyr", Macro, new[] { Skull, "Axe Raider" }, new string[0], s => { Put(s, 0, Skull); Put(s, 0, "Axe Raider"); Hand(s, 0, "Gift of the Martyr"); });
        Row("Dark Crusader", Macro, new[] { Skull }, new string[0], s => { Put(s, 0, "Dark Crusader"); Hand(s, 0, Skull); });
        Row("Royal Straight", Macro, new[] { "Queen's Knight", "King's Knight", "Jack's Knight", "Royal Straight Slasher" }, new string[0], s => Hand(s, 0, "Royal Straight", "Queen's Knight", "King's Knight", "Jack's Knight"));
        // an effect is not a cost: it still happens, and the card is banished
        T("Cost: The Empress's Tails effect banishes a card under Macro Cosmos", c =>
        {
            var s = T3(new[] { "Arcana Force III - The Empress", Kuri, Skull, Macro }, new[] { "Vorse Raider" }); var e = Put(s, 0, "Arcana Force III - The Empress"); e.Vars["arcana"] = 2; SetTrap(s, 0, Macro, up: true);
            Hand(s, 0, Kuri, Skull); s.EndTurn(); Go(s); Hand(s, 1, "Vorse Raider"); s.D.RefreshPrompt(); s.Do(Act.Summon, "Vorse Raider"); Go(s);
            c(s.D.P(0).Banished.Count == 1 && s.D.P(0).Hand.Count == 1, $"banished {s.D.P(0).Banished.Count}, hand {s.D.P(0).Hand.Count}");
        });
        // the pick offers only what can pay: with a monster and a Spell in hand, the Spell goes
        T("Cost: Tryce is paid with the Spell under Dimensional Fissure", c =>
        {
            var s = T3(new[] { "Twin Swords of Flashing Light - Tryce", Kuri, "Pot of Greed", "Axe Raider", "Dimensional Fissure" }, new[] { Skull }); Put(s, 0, "Axe Raider"); SetTrap(s, 0, "Dimensional Fissure", up: true);
            Hand(s, 0, "Twin Swords of Flashing Light - Tryce", Kuri, "Pot of Greed"); s.D.RefreshPrompt(); Use(s, "Twin Swords of Flashing Light - Tryce", Kuri, "Axe Raider");
            c(s.D.P(0).Banished.Count == 0 && s.D.P(0).Grave.Any(g => g.Name == "Pot of Greed"), $"banished {string.Join(",", s.D.P(0).Banished.Select(b => b.Name))}");
        });
        T("Cost: Machine Angel Ritual can't save a monster under Necrovalley or against Kycoo", c =>
        {
            foreach (var l in new[] { "", Valley, "Kycoo the Ghost Destroyer" })
            {
                var s = T3(new[] { "Machine Angel Ritual", "Shining Angel", Valley }, new[] { "Raigeki", "Kycoo the Ghost Destroyer" }); Gy(s, 0, "Machine Angel Ritual"); Put(s, 0, "Shining Angel");
                if (l == Valley) SetTrap(s, 0, l, up: true); else if (l != "") Put(s, 1, l);
                s.EndTurn(); Go(s); Hand(s, 1, "Raigeki"); s.D.RefreshPrompt(); Use(s, "Raigeki");
                c((s.Mon(0, "Shining Angel") != null) == (l == ""), $"{(l == "" ? "no lock" : l)}: Shining Angel {(s.Mon(0, "Shining Angel") != null ? "saved" : "destroyed")}");
            }
        });
        T("Cost: Electromagnetic Turtle under Necrovalley", c =>
        {
            foreach (bool locked in new[] { false, true })
            {
                var s = T3(new[] { "Electromagnetic Turtle", Valley }, new[] { Skull }); if (locked) SetTrap(s, 0, Valley, up: true); Gr(s, "Electromagnetic Turtle"); Put(s, 1, Skull);
                s.EndTurn(); Go(s); s.D.RefreshPrompt(); s.Do(Act.ToBattle);
                bool seen = false; for (int g = 0; g < 12 && s.D.Pending is { Player: 0, Kind: Ask.Respond }; g++) { seen |= Offers(s, "Electromagnetic Turtle"); s.Pass(); }
                c(seen == !locked, locked ? "offered under Necrovalley" : "never offered without it");
            }
        });
        T("Cost: Armed Dragon LV3 stays under Macro Cosmos", c =>
        {
            foreach (bool locked in new[] { false, true })
            {
                var s = T3(new[] { "Armed Dragon LV3", "Armed Dragon LV5", Macro }, new[] { Kuri }); if (locked) SetTrap(s, 0, Macro, up: true); Put(s, 0, "Armed Dragon LV3"); s.D.RefreshPrompt();
                s.EndTurn(); Go(s); s.EndTurn(); Go(s);
                c((s.Mon(0, "Armed Dragon LV5") != null) == !locked, locked ? "levelled up without paying" : "never levels up on this board");
            }
        });
    }
}
