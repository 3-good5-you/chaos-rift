using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Results on a phone (PLAN_ANDROID_SCREENS §3.17, round 1, one layout each). The split results: the headline sized to
/// the light side, the line and the numbers under it, the prize cards dealt as large as the light side lets them, the
/// way on as touch buttons along its foot (the last one gold); the rival stands on the dark side, SAVE REPLAY over it
/// top right. The podium, the road and the tiles keep their PC staging, sized for the 720-tall canvas, with the same
/// touch buttons (Results.cs, `ph`). Dev: the PC's `--case=... --rival=N --tour`.
public partial class Results
{
    Rect2 cardsArea;

    void PSplit()
    {
        Rift(0.62f, 0.58f);
        float lw = 0.58f * W - M - 30;
        int fs = 96;
        while (fs > 48 && Title.GetStringSize(Lang.Tr(Headline), HorizontalAlignment.Left, -1, Z(fs)).X > lw) fs -= 4;
        var head = T(this, Headline, Title, fs, new Vector2(M, 18), new Vector2(lw, fs * 1.3f));
        if (Won) head.Mat().P("lit", 1f);
        Appear(head, 0.1, new Vector2(-60, 0));
        string who = rival.Name.ToUpperInvariant();
        string sub = outcome switch { 1 => Lang.F("{0} DEFEATED", who), 0 => Lang.F("{0} WINS", who), _ => "NO ONE WINS" };
        if (Session.Mode != GameMode.Regular && Session.Tour == null) sub += "  ·  " + Modes.Of(Session.Mode).Name;
        if (Session.Tour is { } tour) sub += "  ·  " + Lang.Tr(tour.Place is int pl ? Tournament.PlaceNames[pl] : Tournament.RoundNames[Math.Min(2, tour.Round - 1)]);
        float y = 18 + fs * 1.3f;
        Appear(T(this, sub, Thin, 20, new Vector2(M + 4, y), new Vector2(lw, 28), HorizontalAlignment.Left, 0.8f), 0.4);
        y += Lang.Code == "ar" ? 46 : 40;   // Arabic sits lower in its line: the rule clear of it
        Hair(this, new Vector2(M + 6, y), 160, GoldC); Pip(this, new Vector2(M + 178, y + 1), 8);
        y += 14;
        // the numbers, one line
        var stats = new List<string>();
        if (Session.LastDp > 0) stats.Add(Lang.F("+{0} DP", Session.LastDp));
        if (match) stats.Add(Lang.F("MATCH  {0} – {1}", scoreYou, scoreThem));
        if (Session.Run is { } run && !run.Over) stats.Add(Lang.F("{0} LP CARRIED", run.Lp));
        if (Session.LastStarter is { } st) stats.Add(Lang.F("{0} UNLOCKED", st.Name.ToUpperInvariant()));
        float sx = M + 6;
        for (int i = 0; i < stats.Count; i++)
        {
            Appear(T(this, stats[i], Title, 22, new Vector2(sx, y), new Vector2(0, 32)), 0.6 + i * 0.12);
            sx += Title.GetStringSize(Lang.Tr(stats[i]), HorizontalAlignment.Left, -1, Z(22)).X + 40;
        }
        y += 48;
        // the cards, as large as the room between the numbers and the buttons
        cardsArea = new Rect2(M, y, lw, H - M - CH - 20 - y);
        int n = Math.Max(cards.Count, MatchOn ? prize : 0);
        if (n > 0) PDeal(0.8, n);
        else if (offer.Count > 0)
        {
            Control b = null!;
            b = PButton(this, new Rect2(M, cardsArea.GetCenter().Y - CH / 2, Math.Min(520, lw), CH), "CHOOSE YOUR PRIZE", true, () => ChooseOffer(b), main: true);

            Appear(b, 0.8);
            if (OS.GetCmdlineUserArgs().Contains("--chooseprize")) GetTree().CreateTimer(1.0).Timeout += () => ChooseOffer(b);   // dev: the pick layer

        }
        else Appear(T(this, MatchOn ? Lang.F("WIN THE MATCH TO EARN {0} CARDS", prize) : "NO CARDS THIS TIME", Thin, 22, new Vector2(M + 6, cardsArea.GetCenter().Y - 16), new Vector2(lw, 32), HorizontalAlignment.Left, 0.7f), 0.8);
        // the rival on the dark side: sad when you win, happy when you lose
        string mood = outcome switch { 1 => "_sad", 0 => "_happy", _ => "" };
        float x0 = CrackX(H * 0.5f) + 60;
        Standing(rival, mood, H * 0.92f, new Vector2((x0 + W - M) / 2, H + 10), 0.2);
        PSaveReplay(new Rect2(W - M - 250, 24, 250, CH), false);
        PButtons(new Rect2(M, H - M - CH, lw, CH), true);
    }

    /// The prize cards in the light side's card room (`n` > cards: dim backs still to win).
    void PDeal(double start, int n = -1)
    {
        if (n < 0) n = cards.Count;
        const float gap = 24;
        float ch = Math.Min(cardsArea.Size.Y, ((cardsArea.Size.X + gap) / Math.Max(1, n) - gap) / 0.686f);
        Deal(this, n, cardsArea.GetCenter(), ch, gap, start);
    }

    /// The way on as touch buttons side by side in `area`, the last one gold.
    void PButtons(Rect2 area, bool light, double? at2 = null)
    {
        var items = Items;
        const float gap = 16;
        float bw = (area.Size.X - (items.Length - 1) * gap) / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            int k = i;
            var b = PButton(this, new Rect2(area.Position + new Vector2(i * (bw + gap), 0), new Vector2(bw, area.Size.Y)), items[i].Label, light, () => Choose(k), main: i == items.Length - 1);
            Appear(b, at2 ?? Math.Min(3.0, Math.Max(1.4, RevealEnd - 0.3)));
            buttons.Add(b);
            targets.Add(items[i].Target);
        }
    }

    /// SAVE REPLAY as a touch button; saved: the words REPLAY SAVED in its place.
    void PSaveReplay(Rect2 r, bool light)
    {
        if (Session.LastReplay is not { } rp) return;
        Control b = null!;
        b = PButton(this, r, "SAVE REPLAY", light, () => NamePrompt("NAME THIS REPLAY", rp.Title, name =>
        {
            rp.Name = name;
            try { rp.Save(Session.ReplayDir); Session.LastReplay = null; b.Visible = false; Mid(this, "REPLAY SAVED", Title, 16, light ? Graphite : Mist, r); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr($"replay: {e.Message}"); }
        }));
        Appear(b, Math.Max(2.4, done));
    }
}
