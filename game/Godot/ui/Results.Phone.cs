using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The room for the prize cards on every painted result, PC and phone alike.
public partial class Results
{
    Rect2 cardsArea;   // where the prize cards go (every painted result too)

    /// The prize cards in the light side's card room (`n` > cards: dim backs still to win).
    void PDeal(double start, int n = -1)
    {
        if (n < 0) n = cards.Count;
        const float gap = 24;
        float ch = Math.Min(cardsArea.Size.Y, ((cardsArea.Size.X + gap) / Math.Max(1, n) - gap) / 0.686f);
        Deal(this, n, cardsArea.GetCenter(), ch, gap, start);
    }
}
