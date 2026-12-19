using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// DUEL tab (2026-11-08): the duel modes as a list in the light; the focused one's rule and reward in the dark.
/// REGULAR opens rival select; PACK DUEL and LIMITED DUEL open a deck builder with the mode's rule applied (that deck
/// is for this duel only: not saved, not exported); GAUNTLET goes to setup with the four rivals in order; LEGEND opens
/// rival select for a full-strength rival. Modes not built yet show "COMING NEXT".
public partial class DuelModes : RiftMenu
{
    readonly List<Label> names = new();
    Label title = null!, line = null!, reward = null!, extra = null!;
    ColorRect? pip;

    protected override string? MusicPath => Md("solo_gate");
    /// The engine's modes plus the two that left the main menu on 2026-11-17 (TOURNAMENT, LAN DUEL), switched by name.
    static readonly Modes.Info[] Items = Modes.All.Concat(new Modes.Info[]
    {
        new(GameMode.Regular, "TOURNAMENT", "Eight duelists, one bracket, best of three. Lose once and you are out.", "Champion: 1,500 DP + 3 cards", true),
        new(GameMode.Regular, "LAN DUEL", "Duel a friend on the same network, or over Hamachi.", "Just you and a friend", true),
    }).ToArray();
    protected override int ItemCount => Items.Length;
    protected override void OnBack() => Transition.Go(this, "res://ui/MainMenu.tscn");

    protected override void Build()
    {
        Demo.Ensure();
        Session.ClearMode();   // a tournament in progress is kept: TOURNAMENT reopens its bracket
        DeckBuilder.Temp = null;
        if (Session.Picks.Length != Session.Roster.Length) Session.RollPicks();
        if (TouchInput.Phone) { PhoneBuild(); return; }   // DuelModes.Phone.cs
        Rift(0.5f, 0.44f);
        Back();
        Put(this, "DUEL", Title, 40, Ink, new Vector2(80, 58));
        Hair(this, new Vector2(82, 108), 100, GoldC);
        float y = H * (TouchInput.Phone ? 0.15f : 0.2f);
        for (int i = 0; i < Items.Length; i++)
        {
            var m = Items[i];
            var l = Put(this, m.Name, Title, 40, Ink * new Color(1, 1, 1, m.Ready ? 0.6f : 0.25f), new Vector2(130, y), new Vector2(620, 60));
            l.PivotOffset = new Vector2(0, 30);
            Hook(l, i);
            l.MouseDefaultCursorShape = m.Ready ? CursorShape.PointingHand : CursorShape.Arrow;
            names.Add(l);
            y += Math.Min(92, H * 0.78f / Items.Length);
        }
        float x = W * 0.58f, w = W - x - 80;
        title = Put(this, "", Title, 60, Silver, new Vector2(x, H * 0.28f), new Vector2(w, 80));
        line = Put(this, "", Body, 26, Mist, new Vector2(x, H * 0.28f + 100), new Vector2(w, 80));
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        extra = Put(this, "", Title, 20, Silver, new Vector2(x, H * 0.28f + 200), new Vector2(w, 60));
        extra.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        reward = Put(this, "", Title, 20, GoldLight, new Vector2(x, H * 0.28f + 290), new Vector2(w, 30));
        SetFocus(0);
    }

    /// Today's rule for LIMITED, the floors line for GAUNTLET; nothing for the rest.
    static string Extra(Modes.Info m) => m.Mode switch
    {
        GameMode.Limited => Lang.Tr("TODAY:  ") + Lang.Tr(Modes.Today(DateTime.Today).Name) + "\n" + Lang.Duel(Modes.Today(DateTime.Today).Text),
        // a run you left waits: say so, with where you stand (2.6.5)
        GameMode.Gauntlet => Session.Profile.Gauntlet is { Over: false } g
            ? Lang.Tr("CONTINUE") + "  ·  " + Lang.F("Floor {0} of {1}   ·   your LP {2:N0}", g.Index + 1, g.Order.Length, g.Lp)
            : Lang.Tr("8 FLOORS  ·  EVERY FLOOR PAYS MORE"),
        _ => "",
    };

    protected override void OnFocus(int old, int now)
    {
        if (now < 0 || now >= names.Count) return;   // a hover that lands while the list is still being built
        for (int i = 0; i < names.Count; i++)
        {
            bool on = i == now, ready = Items[i].Ready;
            names[i].AddThemeColorOverride("font_color", on ? (ready ? GoldDeep : Graphite) : Ink * new Color(1, 1, 1, ready ? 0.6f : 0.25f));
            Ink_.Only(this, names[i]).TweenProperty(names[i], "scale", on ? new Vector2(1.18f, 1.18f) : Vector2.One, 0.18);
        }
        pip ??= Pip(this, Vector2.Zero, 12);
        pip.Position = names[now].Position + new Vector2(-34, 24);
        var m = Items[now];
        title.Text = m.Name;
        line.Text = m.Line;
        extra.Text = Extra(m);
        extra.AddThemeFontOverride("font", m.Mode == GameMode.Limited ? Body : Title);
        extra.AddThemeFontSizeOverride("font_size", m.Mode == GameMode.Limited ? 22 : 20);
        reward.Text = m.Ready ? Lang.Tr(m.Reward).ToUpperInvariant() : "COMING NEXT";
        reward.AddThemeColorOverride("font_color", m.Ready ? GoldLight : Mist);
        reward.Position = new Vector2(reward.Position.X, H * 0.28f + (extra.Text.Length > 0 ? 300 : 200));
    }

    protected override void OnChoose(int i)
    {
        var m = Items[i];
        if (!m.Ready) return;
        if (m.Name == "TOURNAMENT") { Transition.Go(this, "res://ui/Tournament.tscn"); return; }
        Session.Tour = null;
        if (m.Name == "LAN DUEL") { Transition.Go(this, "res://ui/LanModes.tscn"); return; }
        Session.Mode = m.Mode;
        switch (m.Mode)
        {
            case GameMode.Challenges:
                Transition.Go(this, "res://ui/ChallengeSelect.tscn"); break;
            case GameMode.Regular:
            case GameMode.Legend:
            case GameMode.Chaos:
                Transition.Go(this, "res://ui/RivalSelect.tscn"); break;
            case GameMode.RivalDecks:
                Transition.Go(this, "res://ui/RivalDecks.tscn"); break;
            case GameMode.Gauntlet:
                // A run you left (quit, crash) carries on from its floor and LP; a new one is saved from the start (2.6.5).
                Session.Run = Session.Profile.Gauntlet is { Over: false } left ? left : Session.Profile.Gauntlet = Gauntlet.Climb(Tournament.Roster, Session.Rng);
                Session.Save();
                Session.Match = false;
                Transition.Go(this, "res://ui/Gauntlet.tscn"); break;
            case GameMode.Limited:
            {
                var rule = Session.Rule = Modes.Today(DateTime.Today);
                // your own cards that the rule allows, at most as many copies as the rule allows
                var pool = new Profile();
                foreach (var (idx, n) in Session.Profile.Owned)
                    if (n > 0 && rule.Allowed(Db.Get(idx))) pool.Owned[idx] = Math.Min(n, Modes.MaxCopies(rule));
                DeckBuilder.Temp = new DeckBuilder.TempBuild("LIMITED DECK", rule.Name, pool, "res://ui/RivalSelect.tscn");
                Transition.Go(this, "res://ui/DeckBuilder.tscn"); break;
            }
            case GameMode.Pack:
                Transition.Go(this, "res://ui/PackDraft.tscn"); break;
        }
    }
}
