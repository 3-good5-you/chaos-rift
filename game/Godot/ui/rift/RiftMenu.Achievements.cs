using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// Achievement pieces shared by the Achievements screen and every Rift menu (the unlock pop-up). The pop-up is a small
/// pill at the top middle that shows one thing at a time (picked 2026-12-24): the medal and the name, then the prize.
public abstract partial class RiftMenu
{
    /// The prize's own name ("SPIRAL"), or the DP when that is all there is.
    protected static string PrizeTitle(Achievements.Def a) => a.Kind switch
    {
        Achievements.Prize.Back => Lang.Cosmetic(Shop.Backs.First(b => b.Key == a.Key).Name).ToUpperInvariant(),
        Achievements.Prize.Mat => Lang.Cosmetic(Shop.Mats.First(b => b.Key == a.Key).Name).ToUpperInvariant(),
        Achievements.Prize.Frame => Lang.Cosmetic(Shop.Frames.First(b => b.Key == a.Key).Name).ToUpperInvariant(),
        _ => Lang.F("{0:N0} DP", a.Dp),
    };

    protected static string PrizeName(Achievements.Def a) => PrizeTitle(a) + a.Kind switch
    {
        Achievements.Prize.Back => "  " + Lang.Tr("CARD BACK"),
        Achievements.Prize.Mat => "  " + Lang.Tr("PLAYMAT"),
        Achievements.Prize.Frame => "  " + Lang.Tr("ICON FRAME"),
        _ => "",
    };

    /// The prize drawn into a box of height `h` centred on `c`: a standing card back, a playmat, your picture in the
    /// frame, or a gold DP coin. `lit` false = washed out (not earned yet).
    protected void PrizeArt(Control host, Vector2 c, float h, Achievements.Def a, bool lit, bool shadow = true)
    {
        bool light = OnLight((host.IsInsideTree() ? host.GlobalPosition : host.Position) + c);
        var dim = lit ? Colors.White : new Color(0.62f, 0.62f, 0.66f, 0.85f);
        Color sh = light ? new Color(0.1f, 0.1f, 0.15f) : new Color(0.3f, 0.3f, 0.4f);
        switch (a.Kind)
        {
            case Achievements.Prize.Back:
            {
                var sz = new Vector2(h * 0.686f, h);
                if (shadow) Shadow(host, c - sz / 2, sz, light ? 0.3f : 0.5f, sh, new Vector2(0, h * 0.04f));
                { var bp = Pic(host, UI.Cosmetics.Back(a.Key, h > 200 ? 0 : 256), c - sz / 2, sz); bp.Modulate = dim; if (h > 200) bp.Material = UI.Cosmetics.RoundCard(); }
                break;
            }
            case Achievements.Prize.Mat:
            {
                var sz = new Vector2(h * 1.6f, h);
                if (shadow) Shadow(host, c - sz / 2, sz, light ? 0.3f : 0.5f, sh, new Vector2(0, h * 0.04f));
                var p = Pic(host, h > 100 ? UI.Cosmetics.MatPreview(a.Key) : UI.Cosmetics.MatSmall(a.Key), c - sz / 2, sz);
                p.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
                p.Material = Kit.RoundedMat(1.6f, 0.06f);
                p.Modulate = dim;
                break;
            }
            case Achievements.Prize.Frame:
            {
                var f = UI.Cosmetics.Framed(Avatar, a.Key, h);
                f.Position = c - new Vector2(h, h) / 2; f.Modulate = dim;
                host.AddChild(f);
                break;
            }
            default:
            {
                var r = new Rect2(c - new Vector2(h, h) * 0.4f, new Vector2(h, h) * 0.8f);
                Plate(host, r, Box(lit ? GoldC : GoldC with { A = 0.4f }, GoldLight, Math.Max(2, h * 0.03f), 999, shadow ? 12 : 0, new Color(0.3f, 0.2f, 0.05f, 0.3f), new Vector2(0, 4)));
                Fit(host, Lang.Tr("{0:N0} DP").Replace("{0:N0}", "").Trim(), Title, Math.Max(12, (int)(h * 0.22f)), 8, Ink, r.Grow(-r.Size.X * 0.08f));   // the short price word (DP / PD / نقطة): the full Arabic "DP" is too long for the coin
                break;
            }
        }
    }

    /// The achievement's medal: its card's art in a circle, a gold ring when done, washed out while locked.
    protected void Medal(Control host, Vector2 c, float d, Achievements.Def a, bool done)
    {
        var root = new Control { Position = c - new Vector2(d, d) / 2, Size = new Vector2(d, d), MouseFilter = MouseFilterEnum.Ignore };
        host.AddChild(root);
        bool light = OnLight((host.IsInsideTree() ? host.GlobalPosition : host.Position) + c);
        root.AddChild(new ColorRect { Size = root.Size, Color = done ? GoldC : (light ? Ink : Silver) * new Color(1, 1, 1, 0.2f), Material = Kit.RoundedMat(1, 0.5f), MouseFilter = MouseFilterEnum.Ignore });
        var art = Db.ByName.TryGetValue(a.Card, out var l) ? l[0] : Db.Named("Kuriboh");
        var p = Pic(root, CardArt.Picture(art), new Vector2(3, 3), root.Size - new Vector2(6, 6));
        p.Material = Kit.RoundedMat(1, 0.5f);
        if (!done) p.Modulate = new Color(0.5f, 0.5f, 0.55f, 0.6f);
    }

    /// After every Rift screen is built: achievements finished since the last look slide in.
    protected override void AfterBuild()
    {
        if (Demo.Arg("overlay") is { Length: > 0 } o) GetTree().CreateTimer(1.0).Timeout += () => DevOverlay(o);   // dev: an overlay on any screen
        if (Shooting || Demo.On) return;
        if (Session.Notice is { } notice && this is GauntletScreen or TournamentScreen or Results)
        {
            Session.Notice = null;
            GetTree().CreateTimer(0.8).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) Ask(notice, ("OK", CloseToast)); };
        }

        var fresh = Achievements.TellNew(P, Session.Decks.Count);
        if (fresh.Count == 0) return;
        Session.Save();
        Unlocked(fresh, PopupAt);
    }

    /// When the unlock pop-up slides in (a screen with its own reveal waits for it to finish).
    protected virtual double PopupAt => 0.6;

    /// The unlock pop-up. One achievement: its medal and name, then the pill turns to the prize. Several at once share
    /// the pill: their names one after another, counted (1/3). RECORDS on the main menu keeps a dot until they are claimed.
    internal Control Unlocked(List<Achievements.Def> fresh, double delay)
    {
        bool several = fresh.Count > 1;
        var s = TouchInput.Phone ? new Vector2(416, 98) : new Vector2(440, 92);
        var pill = new Control { Position = new Vector2(W / 2 - s.X / 2, -s.Y - 40), Size = s, ZIndex = 90, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        pill.SetMeta("dark", true);
        AddChild(pill);
        Plate(pill, new Rect2(Vector2.Zero, s), Box(new Color(0.06f, 0.06f, 0.08f, 0.97f), GoldC with { A = 0.6f }, 1.5f, (int)(s.Y / 2), 30, new Color(0, 0, 0, 0.45f), new Vector2(0, 10)));

        // One beat = a picture `pw` wide from x, and two lines beside it; hidden until its turn.
        var beats = new List<(Control Art, Control Text)>();
        void Beat(float x, float pw, string small, string big, string count, Action<Control> draw)
        {
            var art = new Control { Position = new Vector2(x + pw / 2, s.Y / 2), Scale = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };
            var text = new Control { Position = new Vector2(x + pw + 18, 0), Modulate = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore };
            pill.AddChild(art); pill.AddChild(text);
            draw(art);
            float cw = count == "" ? 0 : Title.GetStringSize(count, HorizontalAlignment.Left, -1, Z(16)).X + 6;
            float w = s.X - text.Position.X - 28 - (cw > 0 ? cw + 8 : 0);
            Fit(text, small, Thin, 12, 11, GoldLight, new Rect2(0, s.Y * 0.2f, w, 22)).HorizontalAlignment = HorizontalAlignment.Left;
            Fit(text, big, Title, 24, 14, Silver, new Rect2(0, s.Y * 0.45f, w, 32)).HorizontalAlignment = HorizontalAlignment.Left;
            if (count != "") Put(text, count, Title, 16, GoldLight, new Vector2(s.X - 28 - cw - text.Position.X, s.Y / 2 - 14), new Vector2(cw, 28), HorizontalAlignment.Right);
            beats.Add((art, text));
        }
        float d = s.Y - 16;
        for (int i = 0; i < fresh.Count; i++)
        {
            var a = fresh[i];
            Beat(8, d, "ACHIEVEMENT UNLOCKED", a.Name, several ? $"{i + 1}/{fresh.Count}" : "", h => Medal(h, Vector2.Zero, d, a, true));
        }
        if (!several)
        {
            var a = fresh[0];
            float shape = a.Kind switch { Achievements.Prize.Back => 0.686f, Achievements.Prize.Mat => 1.6f, Achievements.Prize.Frame => 1, _ => 0.8f };   // width per height, as PrizeArt draws it
            float high = Math.Min((s.Y - 30) * (a.Kind == Achievements.Prize.Frame ? 1.15f : 1), 104 / shape);
            Beat(30, high * shape, "YOUR PRIZE", PrizeTitle(a), "", h => PrizeArt(h, Vector2.Zero, high, a, true, false));
        }

        double hold = several ? 1.9 : 2.1;
        var tw = CreateTween();
        tw.TweenInterval(delay);
        tw.TweenCallback(Callable.From(() =>
        {
            var t = pill.CreateTween().SetParallel();
            t.TweenProperty(pill, "position:y", 40f, 0.42).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            t.TweenProperty(pill, "modulate:a", 1f, 0.25);
            for (int i = 0; i < beats.Count; i++)
            {
                double on = 0.26 + i * hold, off = on + hold - 0.14;
                t.TweenProperty(beats[i].Art, "scale:x", 1f, 0.3).SetDelay(on).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                t.TweenProperty(beats[i].Text, "modulate:a", 1f, 0.26).SetDelay(on + 0.06);
                if (i == beats.Count - 1) break;
                t.TweenProperty(beats[i].Art, "scale:x", 0f, 0.14).SetDelay(off);
                t.TweenProperty(beats[i].Text, "modulate:a", 0f, 0.14).SetDelay(off);
            }
            double end = 0.26 + beats.Count * hold + 0.3;
            t.TweenProperty(pill, "position:y", -s.Y - 40, 0.26).SetDelay(end).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            t.TweenProperty(pill, "modulate:a", 0f, 0.26).SetDelay(end);
            t.Chain().TweenCallback(Callable.From(pill.QueueFree));
        }));
        return pill;
    }
}
