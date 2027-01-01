using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// The results of any duel against a rival that is not a tournament round, a Gauntlet floor or a challenge (user's picks
/// 2026-12-26), PC and phone alike: the rival's place, you by day with what you won, them at night, beaten or smug. A match
/// that goes on shows the cards still to win as dim backs; a won Pack Duel lets you choose. Kit: RiftMenu.Places.cs.
/// Dev: `--case=win|loss|draw|match1|matchwin|matchloss|pack --rival=N`.
public partial class Results
{
    void PlaceResult()
    {
        bool ph = TouchInput.Phone;
        Rift(ph ? 0.62f : 0.66f, ph ? 0.58f : 0.6f);
        float u = ph ? 1 : H / 1200;
        string place = PlaceOf(rival.File);
        Land(place, place, 2).Material.Set("shader_parameter/shade", 0.4f);
        string mood = outcome switch { 1 => "_sad", 0 => "_happy", _ => "" };
        float side = CrackX(H * 0.5f) + 60;
        Appear(AtHome(this, rival, mood, ph ? (side + W - M) / 2 : W * 0.815f, H * (ph ? 0.88f : 0.86f), W * (ph ? 0.38f : 0.36f)), 0.2, new Vector2(200, 0));

        float x = ph ? M + 6 : 90, room = Math.Min(CrackX(0), CrackX(H)) - x - 40, y = ph ? 14 : 56 * u;
        void Line(string s, Font f, int size, int min, Color c, float h, double at)
        {
            var l = Edged(Fit(this, s, f, size, min, c, new Rect2(x, y, room, h)), Sheet);
            l.HorizontalAlignment = HorizontalAlignment.Left;
            Appear(l, at);
            y += h;
        }
        Line(Headline, Title, Big(ph ? 84 : 116), 40, Won ? new Color(0.66f, 0.44f, 0.07f) : new Color(0.23f, 0.25f, 0.31f), ph ? 96 : 140 * u, 0.1);
        string who = Lang.Tr(rival.Name.ToUpperInvariant()), sub = outcome switch { 1 => Lang.F("{0} DEFEATED", who), 0 => Lang.F("{0} WINS", who), _ => Lang.Tr("NO ONE WINS") };
        if (Session.Mode != GameMode.Regular) sub += "  ·  " + Lang.Tr(Modes.Of(Session.Mode).Name);
        Line(sub, Title, ph ? 17 : 24, 13, Bark, ph ? 30 : 40 * u, 0.4);
        Hair(this, new Vector2(x + 2, y + 6), ph ? 160 : 220, GoldC, 3);
        y += ph ? 14 : 26 * u;
        var stats = new List<string>();
        if (Session.LastDp > 0) stats.Add(Lang.F("+{0} DP", Session.LastDp));
        if (match) stats.Add(Lang.F("MATCH  {0} – {1}", scoreYou, scoreThem));
        Line(string.Join("   ·   ", stats), Title, ph ? 20 : 30, 13, Bark, ph ? 34 : 50 * u, 0.6);

        float bh = ph ? CH : 76, by = ph ? H - 24 - CH : H - bh - H * 0.05f, right = CrackX((y + by) / 2) - (ph ? 34 : 50);
        // the cards (a match not yet over: dim backs for those still to win), as large as the light side lets them
        float ah = Math.Min(by - y - (ph ? 26 : 46), ph ? 400 : 520 * u);
        cardsArea = new Rect2(x, (y + by - ah) / 2 + (ph ? 2 : 0), right - x, ah);
        int n = Math.Max(cards.Count, MatchOn ? prize : 0);
        if (cards.Count > 5) DealRows(this, new Rect2(x, y + 8, right - x, by - y - (ph ? 24 : 40)), ph ? 14 : 24, 0.8, 0.5);   // an expert's match: six, in two rows
        else if (n > 0) PDeal(0.8, n);
        else if (offer.Count > 0)
        {
            Control b = null!;
            float bw = Math.Min(ph ? 520 : 460, room);
            b = Solid(this, new Rect2(x, cardsArea.GetCenter().Y - bh / 2, bw, bh), "CHOOSE YOUR PRIZE", () => ChooseOffer(b), true);
            Appear(b, 0.8);
            if (OS.GetCmdlineUserArgs().Contains("--chooseprize")) GetTree().CreateTimer(1.0).Timeout += () => ChooseOffer(b);   // dev: the pick layer
        }
        else { y += ph ? 24 : 40 * u; Line(MatchOn ? Lang.F("WIN THE MATCH TO EARN {0} CARDS", prize) : "NO CARDS THIS TIME", Title, ph ? 20 : 26, 13, Bark, ph ? 34 : 44 * u, 0.8); }
        TourButtons(new Rect2(ph ? M : x, by, ph ? room - (Session.LastReplay != null ? CH + 16 : 0) : Items.Length == 1 ? 320 : Math.Min(Items.Length * 330 - 30, room - 100), bh), ph ? 16 : 30, Math.Min(3.0, Math.Max(1.4, RevealEnd - 0.3)));
    }
}
