using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN lobby on a phone (PLAN_ANDROID_SCREENS §3.16, round 1, one layout). The PC lobby's states and network code
/// unchanged; only where things sit. Light side: back button (LEAVE once connected), SAVE REPLAY after a duel;
/// DUEL TYPE as a SINGLE DUEL / MATCH switch + one line; YOUR DECK as a swipe strip of deck cases (tap = play it), or
/// the drafted / dealt deck. Dark side, by state: the duelists heard on your Wi-Fi as tap rows + "type an address"
/// (the row rises above the phone keyboard) + gold HOST DUEL; WAITING FOR A DUELIST + your addresses + CANCEL; you VS
/// them, who is ready, gold READY. Dev: `--lanheard` (two made-up duelists), `--lanvs` (a made-up opponent),
/// `--lanvsready` (both ready), plus the PC's `--lan=host`, `--lanmode=N`, `--lanbo3`.
public partial class LanLobby
{
    Control chip = null!, addrRow = null!;
    float addrY;
    float LW => 0.55f * W - M - 30;
    float PX0 => CrackX(H * 0.5f) + 60;
    float PW => W - M - PX0;
    float PBy => H - M - CH;

    /// Back button, SAVE REPLAY, the note line (the PC chrome's phone twin).
    void PChrome()
    {
        Rift(0.6f, 0.55f);
        chip = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(chip);
        youReady = new Label { Visible = false };   // placed under your face once connected (PThem)
        kinds = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right.SetMeta("dark", true);
        AddChild(kinds); AddChild(decks); AddChild(right);
        // the last word (left, replay saved, version differs…): over the main button, wrapping upwards
        note = Put(this, "", Body, 18, Mist, new Vector2(PX0, PBy - 76), new Vector2(PW, 64));
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.VerticalAlignment = VerticalAlignment.Bottom;
        if (Session.LastReplay is { } rep)
        {
            Control save = null!;
            save = PButton(this, new Rect2(M + LW - 250, 24, 250, CH), "SAVE REPLAY", true, () =>
            {
                try { rep.Save(Session.ReplayDir); Session.LastReplay = null; save.Visible = false; Note("Replay saved. Watch it from REPLAYS on the main menu."); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("Couldn't save the replay."); GD.PrintErr(e.Message); }
            });
        }
    }

    /// The main button at the foot of the dark side, and the back button's word.
    void PGo(string text)
    {
        foreach (var c in chip.GetChildren()) c.QueueFree();
        BackChip(chip, new Vector2(M, 24), mode == Mode.Vs ? "LEAVE" : "LAN DUEL", true);
        go?.QueueFree();
        go = PButton(this, new Rect2(PX0, PBy, PW, CH), text, false, Go, main: text is "HOST DUEL" or "READY");
    }

    /// 1 DUEL TYPE: the switch (the host picks, before anyone is ready) and one line.
    void PKinds()
    {
        foreach (var c in kinds.GetChildren()) c.QueueFree();
        float x = M, w = LW;
        Put(kinds, "DUEL TYPE", Title, 16, Graphite, new Vector2(x + 4, 124));
        bool can = Lan.Mode != Lan.Kind.Duplicate && !IsGuest && !ready && !Lan.MidMatch;
        Seg(kinds, new Rect2(x, 152, w, CH), new PRow("", new[] { "SINGLE DUEL", "MATCH" }, () => Lan.BestOf3 ? 1 : 0, k =>
        {
            if (!can) { Flash(IsGuest ? "SET BY THE HOST" : "LOCKED"); return; }
            Lan.SetMode(Lan.Mode, Lan.RuleIndex, Lan.DraftSeed, k == 1);
            if (mode == Mode.Vs) Lan.Link?.Send(Lan.ModeMsg());
            Callable.From(PKinds).CallDeferred();   // Seg repaints itself; the line under it changes
        }), true);
        string line = Lang.Tr(Lan.KindName);
        if (Lan.Mode == Lan.Kind.Limited) line += "  ·  " + Lang.Tr(Lan.Rule.Name);
        if (Lan.MidMatch && mode == Mode.Vs) line += "  ·  " + Lang.F("MATCH  {0} – {1}", Lan.Wins, Lan.Losses);
        if (IsGuest) line += "  ·  " + Lang.Tr("SET BY THE HOST");
        Fit(kinds, line, BodyBold, 18, 15, GoldDeep, new Rect2(x + 180, 120, w - 184, 28)).HorizontalAlignment = HorizontalAlignment.Right;   // beside the heading
    }

    /// 2 YOUR DECK: your playable decks as a swipe strip, or the drafted / dealt deck.
    void PDecks()
    {
        foreach (var c in decks.GetChildren()) c.QueueFree();
        youReady.Visible = ready;
        float x = M, w = LW, top = 262, bottom = H - 14;
        Put(decks, "YOUR DECK", Title, 16, Graphite, new Vector2(x + 4, top));
        float y = top + 34, ch = Math.Min(H * 0.375f, bottom - y - 56), cw = ch * 0.686f;
        Label Text(string s, float at)
        {
            var l = Put(decks, s, Body, 20, Graphite, new Vector2(x + 4, at), new Vector2(w - 8, 0));
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return l;
        }
        // one deck shown on its own (Pack: your draft; Duplicate: the deck dealt for the match)
        void One(Deck d, string title, string sub)
        {
            if (d.CoverCard() >= 0) Card(decks, Db.Get(d.CoverCard()), new Vector2(x + cw / 2 + 6, y + 8 + ch / 2), ch, -0.02f, 1.2f, large: true);
            float tx = x + cw + 34, tw = w - (tx - x);
            Fit(decks, title, Title, 24, 15, GoldDeep, new Rect2(tx, y + 20, tw, 36)).HorizontalAlignment = HorizontalAlignment.Left;
            var l = Put(decks, sub, Body, 18, Graphite, new Vector2(tx, y + 62), new Vector2(tw, 0));
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        if (Lan.Mode == Lan.Kind.Pack)
        {
            if (Lan.PackDeck is { } pd) One(pd, pd.Name, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", pd.Main.Count));
            else Text(mode == Mode.Vs ? "Draft your deck first." : "Connect, then draft your deck.", y + 6);
            if (mode == Mode.Vs && heardMode && !ready)
            {
                float bx = Lan.PackDeck == null ? x : x + cw + 34;
                PButton(decks, new Rect2(bx, Lan.PackDeck == null ? y + 60 : y + ch - CH, Math.Min(360, x + w - bx), CH), Lan.PackDeck == null ? "DRAFT YOUR DECK" : "BACK TO THE DRAFT", true,
                    () => Transition.Go(this, "res://ui/PackDraft.tscn"), main: Lan.PackDeck == null);
            }
            return;
        }
        if (Lan.Mode == Lan.Kind.RivalDecks)
        {
            var rd = Lan.MyDeck;
            if (rd != null) One(rd, rd.Name.ToUpperInvariant(), Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", rd.Main.Count));
            else Text("Choose which rival's deck you play with.", y + 6);
            if (CanChoose)
            {
                float bx = rd == null ? x : x + cw + 34;
                PButton(decks, new Rect2(bx, rd == null ? y + 60 : y + ch - CH, Math.Min(360, x + w - bx), CH), rd == null ? "CHOOSE YOUR DECK" : "CHANGE DECK", true, ChooseRivalDeck, main: rd == null);
            }
            return;
        }
        if (Lan.Mode == Lan.Kind.Duplicate)
        {
            if (Lan.DupKey != "" && !Lan.MatchOver) { var d = Lan.FromKey(Lan.DupKey, ""); One(d, Lan.DeckTitle(Lan.DupKey), Lang.Tr("THIS MATCH") + "\n" + Lang.F("{0} CARDS   ·   THE SAME FOR BOTH", d.Main.Count)); }
            else Text("Nothing to pick: the host's game deals a random rival and one of their decks, the same for both of you, for the whole match.", y + 6);
            return;
        }
        playable = Session.Decks.Where(d => DeckRules.IsLegal(d, Session.Profile) && Lan.Allowed(d)).ToList();
        if (Session.Playing == null || !playable.Contains(Session.Playing)) Session.Playing = playable.FirstOrDefault();
        if (playable.Count == 0)
        {
            Text(Lan.Mode == Lan.Kind.Limited ? "None of your decks fits today's rule. Build one in the Deck Builder." : "No deck is ready to play. Build one in the Deck Builder.", y + 6);
            return;
        }
        y += 16;   // the stacked backs rise above the cover: clear of the heading
        ch -= 16; cw = ch * 0.686f;
        Fit(decks, Lang.F(playable.Count == 1 ? "{0} DECK" : "{0} DECKS", playable.Count), Title, 15, 15, Graphite, new Rect2(x + w - 200, top, 196, 26)).HorizontalAlignment = HorizontalAlignment.Right;
        DeckStrip(decks, x, w, y, bottom, ch, playable, Session.Playing, ready, d => { Session.Playing = d; Session.MatchDeck = null; Decks(); });
    }

    /// Not connected: the duelists heard on your Wi-Fi, a typed address, HOST DUEL.
    void PFind()
    {
        float x0 = PX0, w = PW;
        Put(right, "ON YOUR WI-FI", Title, 16, Mist, new Vector2(x0, 40));
        status = Put(right, "", Title, 22, Mist * new Color(1, 1, 1, 0.7f), new Vector2(x0, 84));
        blips.Position = new Vector2(x0, 76);
        right.AddChild(blips);
        // type an address: rises above the phone keyboard while you type (_Process)
        addrY = PBy - 84 - CH;
        addrRow = new Control { Position = new Vector2(x0, addrY), Size = new Vector2(w, CH), MouseFilter = MouseFilterEnum.Ignore };
        right.AddChild(addrRow);
        Put(addrRow, "OR TYPE AN ADDRESS", Title, 15, Mist, new Vector2(4, -30));
        float jw = 150, fw = w - jw - 12;
        var cap = new Control { Size = new Vector2(fw, CH), MouseFilter = MouseFilterEnum.Ignore };
        addrRow.AddChild(cap);
        cap.Draw += () => cap.DrawStyleBox(Box(new Color(0, 0, 0, 0.45f), Silver with { A = 0.28f }, 1.5f, (int)(CH / 2)), new Rect2(Vector2.Zero, cap.Size));
        address = new LineEdit { PlaceholderText = "192.168.1.20", Text = Settings.LastAddress, Position = new Vector2(30, 8), Size = new Vector2(fw - 50, CH - 16), Flat = true,
            VirtualKeyboardEnabled = true, VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Url };
        address.AddThemeFontOverride("font", Body); address.AddThemeFontSizeOverride("font_size", Z(24));
        address.AddThemeColorOverride("font_color", Silver); address.AddThemeColorOverride("caret_color", Silver);
        address.AddThemeColorOverride("font_placeholder_color", Mist * new Color(1, 1, 1, 0.4f));
        address.TextSubmitted += t => { address.ReleaseFocus(); Join(t); };
        cap.AddChild(address);
        PButton(addrRow, new Rect2(fw + 12, 0, jw, CH), "JOIN", false, () => { address.ReleaseFocus(); Join(address.Text); });
    }

    /// The duelists heard: one tap row each (name, their duel type · address); the type you picked in gold.
    void PBlips()
    {
        foreach (var c in blips.GetChildren()) c.QueueFree();
        float w = PW, rh = CH + 8;
        int room = Math.Max(1, (int)((addrY - 40 - 76) / (rh + 10))), i = 0;
        foreach (var (addr, (name, kind, _)) in heard.OrderBy(h => h.Key).Take(room))
        {
            var row = new Control { Position = new Vector2(0, i * (rh + 10)), Size = new Vector2(w, rh) };
            blips.AddChild(row);
            bool hov = false;
            row.Draw += () => row.DrawStyleBox(Box(hov ? GoldC with { A = 0.25f } : new Color(0, 0, 0, 0.45f), Silver with { A = 0.28f }, 1.5f, (int)(rh / 2)), new Rect2(Vector2.Zero, row.Size));
            Fit(row, name.ToUpperInvariant(), Title, 24, 15, Silver, new Rect2(30, 8, w - 60, 38)).HorizontalAlignment = HorizontalAlignment.Left;
            string type = Lan.Kinds.FirstOrDefault(k => (int)k.Kind == kind).Name ?? "";
            Fit(row, Lang.Tr(type) + "   ·   " + Ltr(addr), Body, 16, 15, kind == (int)Lan.Mode ? GoldLight : Mist, new Rect2(30, 48, w - 60, 26)).HorizontalAlignment = HorizontalAlignment.Left;
            var target = addr;
            Click(row, () => { UiSound(true); Join(target); }, h => { hov = h; row.QueueRedraw(); });
            i++;
        }
        if (mode == Mode.Find) status.Text = i == 0 ? "SEARCHING…" : "";
    }

    /// Hosting: who can see you and the addresses they can type.
    void PHosting()
    {
        float x0 = PX0, w = PW, y = 40;
        Fit(right, "WAITING FOR A DUELIST", Title, 34, 18, Silver, new Rect2(x0, y, w, 52)).HorizontalAlignment = HorizontalAlignment.Left;
        Hair(right, new Vector2(x0 + 2, y + 64), 140, GoldC);
        var col = new VBoxContainer { Position = new Vector2(x0, y + 88), Size = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 10);
        right.AddChild(col);
        var l = Put(col, "They will see your name in their list, or can type", Body, 20, Mist, Vector2.Zero);
        l.CustomMinimumSize = new Vector2(w, 0); l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var a in LocalAddresses().Take(3)) Put(col, Ltr(a), Title, 26, GoldLight, Vector2.Zero);
    }

    /// Connected: you VS them, who is ready, their address.
    void PThem()
    {
        float x0 = PX0, w = PW, y = 40, half = w / 2, cx = x0 + half;
        if (Lan.Them == null) { status = Put(right, "CONNECTING…", Title, 30, Mist, new Vector2(x0, H * 0.3f)); return; }
        Put(right, "YOUR OPPONENT", Title, 16, Mist, new Vector2(x0, y));
        float d = w < 520 ? 160 : 200, fy = y + 48;
        var me = Cosmetics.Framed(Avatar, P.Frame, d);
        me.Position = new Vector2(x0 + half / 2 - d / 2, fy);
        right.AddChild(me);
        var them = Cosmetics.Framed(Lan.TheirAvatar, Lan.TheirFrame, d);
        them.Position = new Vector2(x0 + half + half / 2 - d / 2, fy);
        right.AddChild(them);
        Mid(right, "VS", Title, 30, Silver, new Rect2(cx - 40, fy + d / 2 - 24, 80, 48));
        Fit(right, Lan.Name, Title, 20, 15, Silver, new Rect2(x0, fy + d + 12, half, 30));
        Fit(right, Lan.TheirName, Title, 20, 15, Silver, new Rect2(x0 + half, fy + d + 12, half, 30));
        youReady = Mid(right, "READY", BodyBold, 17, GoldLight, new Rect2(x0, fy + d + 44, half, 26));
        youReady.Visible = ready;
        status = Mid(right, "", BodyBold, 17, Mist, new Rect2(x0 + half, fy + d + 44, half, 26));
        Fit(right, Ltr(Lan.Link?.Peer ?? ""), Body, 16, 15, Mist, new Rect2(x0 + half, fy + d + 72, half, 24));
        TheirStatus();
    }

    /// The address row sits above the phone keyboard while you type in it.
    void PKeyboard()
    {
        if (!IsInstanceValid(addrRow) || !IsInstanceValid(address)) return;
        float kb = address.HasFocus() ? DisplayServer.VirtualKeyboardGetHeight() * H / Math.Max(1, DisplayServer.WindowGetSize().Y) : 0;
        addrRow.Position = addrRow.Position with { Y = kb > 0 ? Math.Min(addrY, H - kb - CH - 16) : addrY };
    }

    /// Dev states for screenshots (nothing is sent: there is no link).
    void PDemo()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--lanheard"))
        {
            heard["192.168.1.24"] = ("Mokuba", (int)Lan.Kind.Duel, 1e9);
            heard["192.168.1.31"] = ("Rex Raptor", (int)Lan.Kind.Chaos, 1e9);
        }
        if (args.Contains("--fakedecks") && Session.Decks.FirstOrDefault() is { } d0)
        {
            var covers = d0.Main.Distinct().Where(i => Db.Get(i).IsMonster).Skip(1).ToList();
            var names = new[] { "Blue-Eyes Fury", "Spellcaster Circle", "Zombie Night", "Toon World", "Insect Swarm" };
            for (int i = 0; i < names.Length; i++) Session.Decks.Add(new Deck(names[i], d0.Main, d0.Extra) { Cover = covers.Count > 0 ? covers[i * 3 % covers.Count] : -1 });
            Decks();
        }
        if (args.Contains("--lanvs") || args.Contains("--lanvsready"))
        {
            Lan.Them = new Lan.Peer("Mokuba", Settings.PictureChoices.Skip(3).FirstOrDefault(), Shop.DefaultMat, Shop.DefaultBack, Shop.DefaultFrame, "joey", "");
            mode = Mode.Vs; heardMode = true;
            ShowThem(); Kinds(); SetGo("READY");
            if (args.Contains("--lanvsready")) { ready = theyReady = true; SetGo("NOT READY"); Kinds(); Decks(); TheirStatus(); }
        }
    }
}
