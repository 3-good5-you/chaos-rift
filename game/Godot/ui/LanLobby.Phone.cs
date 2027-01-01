using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN lobby on a phone (PLAN_ANDROID_SCREENS §3.16, round 1, one layout). The PC lobby's states and network code
/// unchanged; only where things sit. Light side: back button + the duel type (LIMITED: today's rule on a board beside it), SAVE REPLAY after a duel;
/// DUEL TYPE as a SINGLE DUEL / MATCH switch + one line; YOUR DECK as a swipe strip of deck cases (tap = play it), or
/// the drafted / dealt deck. Dark side, by state: the duelists heard on your Wi-Fi as tap rows + "type an address"
/// (the row rises above the phone keyboard) + gold HOST DUEL; WAITING FOR A DUELIST + your addresses + CANCEL; your
/// opponent, ready or not, gold READY. Dev: `--lanheard` (two made-up duelists), `--lanvs` (a made-up opponent),
/// `--lanvsready` (both ready), plus the PC's `--lan=host`, `--lanmode=N`, `--lanbo3`.
public partial class LanLobby
{
    Control addrRow = null!;
    float addrY;
    float LW => 0.55f * W - M - 30;
    float PX0 => CrackX(H * 0.5f) + 60;
    float PW => W - M - PX0;
    float PBy => H - M - CH;

    /// Back button, SAVE REPLAY, the note line (the PC chrome's phone twin).
    void PChrome()
    {
        youReady = new Label { Visible = false };   // placed under your face once connected (PThem)
        kinds = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right.SetMeta("dark", true);
        AddChild(kinds); AddChild(decks); AddChild(right);
        // the last word (left, replay saved, version differs…): over the main button, wrapping upwards
        note = Edged(Put(this, "", Body, 18, Pale, new Vector2(PX0, PBy - 76), new Vector2(PW, 64)), Dusk, 7);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.VerticalAlignment = VerticalAlignment.Bottom;
        if (Session.LastReplay is { } rep)
        {
            Control save = null!;
            save = Solid(this, new Rect2(M + LW - 250, BackAt.Y, 250, CH), "SAVE REPLAY", () =>
            {
                try { rep.Save(Session.ReplayDir); Session.LastReplay = null; save.Visible = false; Note("Replay saved. Watch it from REPLAYS on the main menu."); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("Couldn't save the replay."); GD.PrintErr(e.Message); }
            }, false, 0.28f);
        }
    }

    /// The main button at the foot of the dark side.
    void PGo(string text)
    {
        go?.QueueFree();
        go = Solid(this, new Rect2(PX0, PBy, PW, CH), text, Go, text is "HOST DUEL" or "READY", 0.36f);
    }

    /// DUEL TYPE: the switch (the host picks, before anyone is ready) and one line.
    void PKinds()
    {
        foreach (var c in kinds.GetChildren()) c.QueueFree();
        float x = M, w = LW;
        Edged(Put(kinds, "DUEL TYPE", Title, 16, Graphite, new Vector2(x + 4, 124)), Sheet, 7);
        bool can = Lan.Mode != Lan.Kind.Duplicate && !IsGuest && !ready && !Lan.MidMatch;
        Seg(kinds, new Rect2(x, 152, w, CH), new PRow("", new[] { "SINGLE DUEL", "MATCH" }, () => Lan.BestOf3 ? 1 : 0, k =>
        {
            if (!can) { Flash(IsGuest ? "SET BY THE HOST" : "LOCKED"); return; }
            Lan.SetMode(Lan.Mode, Lan.RuleIndex, Lan.DraftSeed, k == 1);
            if (mode == Mode.Vs) Lan.Link?.Send(Lan.ModeMsg());
            Callable.From(PKinds).CallDeferred();   // Seg repaints itself; the line under it changes
        }), true);
        float head = Title.GetStringSize(Lang.Tr("DUEL TYPE"), HorizontalAlignment.Left, -1, Z(16)).X + 28;
        var more = new List<string>();
        if (NoTitle) more.Add(Lang.Tr(Lan.KindName));
        if (InHall && HallBoard == null) more.Add(Lang.Tr(Lan.Rule.Name));
        if (Lan.MidMatch && mode == Mode.Vs) more.Add(Lang.F("MATCH  {0} – {1}", Lan.Wins, Lan.Losses));
        if (IsGuest) more.Add(Lang.Tr("SET BY THE HOST"));
        while (more.Count > 1 && BodyBold.GetStringSize(string.Join("  ·  ", more), HorizontalAlignment.Left, -1, Z(15)).X > w - 4 - head) more.RemoveAt(0);   // a tablet: the score and who chose matter most
        if (more.Count > 0) Edged(Fit(kinds, string.Join("  ·  ", more), BodyBold, 18, 15, Brown, new Rect2(x + head, 120, w - 4 - head, 28)), Sheet, 7).HorizontalAlignment = HorizontalAlignment.Right;   // beside the heading
    }

    /// YOUR DECK: your playable decks as a swipe strip, or the drafted / dealt deck.
    void PDecks()
    {
        foreach (var c in decks.GetChildren()) c.QueueFree();
        youReady.Visible = ready;
        float x = M, w = LW, top = InHall ? 268 : 262, bottom = H - 14;
        Edged(Put(decks, InHall ? "YOUR DECKS THAT FIT" : "YOUR DECK", Title, 16, Graphite, new Vector2(x + 4, top)), Sheet, 7);
        float y = top + 34, ch = Math.Min(H * 0.375f, bottom - y - 56), cw = ch * 0.686f;
        void Text(string s, float at) => Told(decks, s, 21, new Rect2(x + 4, at, w - 8, 100));
        // one deck shown on its own (Pack: your draft; Duplicate: the deck dealt for the match)
        void One(Deck d, string title, string sub)
        {
            if (d.CoverCard() >= 0) Card(decks, Db.Get(d.CoverCard()), new Vector2(x + cw / 2 + 6, y + 8 + ch / 2), ch, -0.02f, 1.2f, large: true);
            float tx = x + cw + 34, tw = w - (tx - x);
            Edged(Fit(decks, title, Title, 24, 15, GoldDeep, new Rect2(tx, y + 20, tw, 36)), Sheet, 7).HorizontalAlignment = HorizontalAlignment.Left;
            Told(decks, sub, 21, new Rect2(tx, y + 62, tw, 84));
        }
        if (Lan.Mode == Lan.Kind.Pack)
        {
            if (Lan.PackDeck is { } pd) One(pd, pd.Name, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", pd.Main.Count));
            else Text(mode == Mode.Vs ? "Draft your deck first." : "Connect, then draft your deck.", y + 6);
            if (mode == Mode.Vs && heardMode && !ready)
            {
                float bx = Lan.PackDeck == null ? x : x + cw + 34;
                Solid(decks, new Rect2(bx, Lan.PackDeck == null ? y + 110 : y + ch - CH, Math.Min(360, x + w - bx), CH), Lan.PackDeck == null ? "DRAFT YOUR DECK" : "BACK TO THE DRAFT",
                    () => Transition.Go(this, "res://ui/PackDraft.tscn"), false, 0.28f);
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
                Solid(decks, new Rect2(bx, rd == null ? y + 110 : y + ch - CH, Math.Min(360, x + w - bx), CH), rd == null ? "CHOOSE YOUR DECK" : "CHANGE DECK", ChooseRivalDeck, false, 0.28f);
            }
            return;
        }
        if (Lan.Mode == Lan.Kind.Duplicate)
        {
            if (Lan.DupKey != "" && !Lan.MatchOver) { var d = Lan.FromKey(Lan.DupKey, ""); One(d, Lan.DeckTitle(Lan.DupKey), Lang.Tr("THIS MATCH") + "\n" + Lang.F("{0} CARDS   ·   THE SAME FOR BOTH", d.Main.Count)); }
            else Text("Nothing to pick: the host's game deals a random rival and one of their decks, the same for both of you, for the whole match.", y + 6);
            return;
        }
        Playable();
        if (InHall)
        {
            // BUILD NEW first, always in sight; the decks that fit swipe beside it
            float th = ch - 16, tw = th * 0.686f, bx = x + tw + 14, right = CrackX(H) - 20;
            NewDeckTile(decks, new Rect2(x, y + 20, tw, th), 38, playable.Count == 0 && CanChoose, CanChoose ? Build1 : null, BuildWord);
            if (playable.Count == 0) { Told(decks, "None of your decks fits today's rule. Build one in the Deck Builder.", 24, new Rect2(bx + 14, y + 16, right - bx - 20, th), true); return; }
            Edged(Fit(decks, Lang.F(playable.Count == 1 ? "{0} DECK" : "{0} DECKS", playable.Count), Title, 15, 15, Graphite, new Rect2(x + w - 200, top, 196, 26)), Sheet, 7).HorizontalAlignment = HorizontalAlignment.Right;
            var side = new Control { Position = new Vector2(bx, 0), Size = new Vector2(right - bx, H), MouseFilter = MouseFilterEnum.Ignore };
            decks.AddChild(side);
            DeckStrip(side, 6, right - bx - 26, y + 16, bottom, th, playable, Lan.LimitedDeck, ready, Play1);
            return;
        }
        if (playable.Count == 0)
        {
            Text("No deck is ready to play. Build one in the Deck Builder.", y + 6);
            return;
        }
        y += 16;   // the stacked backs rise above the cover: clear of the heading
        ch -= 16; cw = ch * 0.686f;
        Edged(Fit(decks, Lang.F(playable.Count == 1 ? "{0} DECK" : "{0} DECKS", playable.Count), Title, 15, 15, Graphite, new Rect2(x + w - 200, top, 196, 26)), Sheet, 7).HorizontalAlignment = HorizontalAlignment.Right;
        DeckStrip(decks, x, w, y, bottom, ch, playable, Session.Playing, ready, Play1);
    }

    /// Not connected: the duelists heard on your Wi-Fi, a typed address, HOST DUEL.
    void PFind()
    {
        float x0 = PX0, w = PW;
        Edged(Put(right, "ON YOUR WI-FI", Title, 18, Lit, new Vector2(x0, 36)), Dusk, 7);
        status = Edged(Put(right, "", Title, 22, Pale, new Vector2(x0, 84)), Dusk, 7);
        blips.Position = new Vector2(x0, 76);
        right.AddChild(blips);
        // type an address: rises above the phone keyboard while you type (_Process)
        addrY = PBy - 84 - CH;
        addrRow = new Control { Position = new Vector2(x0, addrY), Size = new Vector2(w, CH), MouseFilter = MouseFilterEnum.Ignore };
        right.AddChild(addrRow);
        Edged(Fit(addrRow, "OR TYPE AN ADDRESS", Title, 15, 15, Pale, new Rect2(4, -34, w - 8, 28)), Dusk, 7).HorizontalAlignment = HorizontalAlignment.Left;
        float jw = 150, fw = w - jw - 12;
        var cap = new Control { Size = new Vector2(fw, CH), MouseFilter = MouseFilterEnum.Ignore };
        addrRow.AddChild(cap);
        cap.Draw += () => cap.DrawStyleBox(Box(new Color(0.027f, 0.035f, 0.08f, 0.84f), Silver with { A = 0.28f }, 1.5f, (int)(CH / 2)), new Rect2(Vector2.Zero, cap.Size));
        address = new LineEdit { PlaceholderText = "192.168.1.20", Text = Settings.LastAddress, Position = new Vector2(30, 8), Size = new Vector2(fw - 50, CH - 16), Flat = true,
            VirtualKeyboardEnabled = true, VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Url };
        address.AddThemeFontOverride("font", Body); address.AddThemeFontSizeOverride("font_size", Z(24));
        address.AddThemeColorOverride("font_color", Silver); address.AddThemeColorOverride("caret_color", Silver);
        address.AddThemeColorOverride("font_placeholder_color", Mist * new Color(1, 1, 1, 0.4f));
        address.TextSubmitted += t => { address.ReleaseFocus(); Join(t); };
        cap.AddChild(address);
        Solid(addrRow, new Rect2(fw + 12, 0, jw, CH), "JOIN", () => { address.ReleaseFocus(); Join(address.Text); }, false, 0.28f);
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
            row.Draw += () => row.DrawStyleBox(Box(hov ? new Color(0.2f, 0.16f, 0.07f, 0.92f) : new Color(0.027f, 0.035f, 0.08f, 0.84f), kind == (int)Lan.Mode ? Lit : Silver with { A = 0.3f }, 1.5f, (int)(rh / 2)), new Rect2(Vector2.Zero, row.Size));
            Fit(row, name.ToUpperInvariant(), Title, 24, 15, kind == (int)Lan.Mode ? Lit : Silver, new Rect2(30, 8, w - 60, 38)).HorizontalAlignment = HorizontalAlignment.Left;
            string type = Lan.Kinds.FirstOrDefault(k => (int)k.Kind == kind).Name ?? "";
            Fit(row, Lang.Tr(type) + "   ·   " + Ltr(addr), Body, 16, 15, Pale, new Rect2(30, 48, w - 60, 26)).HorizontalAlignment = HorizontalAlignment.Left;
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
        Edged(Fit(right, "WAITING FOR A DUELIST", Title, 34, 18, Lit, new Rect2(x0, y, w, 52)), Dusk).HorizontalAlignment = HorizontalAlignment.Left;
        Hair(right, new Vector2(x0 + 2, y + 64), 140, GoldC);
        var l = Edged(Kit.Put(right, "They will see your name in their list, or can type", Body, 23, Silver, new Vector2(x0, y + 84), new Vector2(w, 64), HorizontalAlignment.Left, wrap: true), Dusk, 7);
        l.Size = new Vector2(w, 64); l.MouseFilter = MouseFilterEnum.Ignore;
        y += 166; foreach (var a in LocalAddresses().Take(3)) { Edged(Fit(right, Ltr(a), Title, 26, 18, Silver, new Rect2(x0, y, w, 40)), Dusk).HorizontalAlignment = HorizontalAlignment.Left; y += 50; }
    }

    /// Connected: your opponent where a rival would stand, READY or not; their address under the picture.
    void PThem()
    {
        float x0 = PX0, w = PW, mid = 318, d = Math.Min(490, w);   // a frame's round picture is two thirds of it
        if (Lan.Them == null) { status = Edged(Fit(right, "CONNECTING…", Title, 30, 18, Pale, new Rect2(x0, H * 0.3f, w, 48)), Dusk); return; }
        Edged(Fit(right, "YOUR OPPONENT", Title, 16, 15, Pale, new Rect2(x0, 16, w, 26)), Dusk, 7);
        Edged(Exact(right, Lan.TheirName, Title, 42, Lit, new Rect2(x0, 42, w, 54)), Dusk, 11);
        status = Edged(Mid(right, "", BodyBold, 19, Pale, new Rect2(x0, 98, w, 28)), Dusk, 7);
        var them = Cosmetics.Framed(Lan.TheirAvatar, Lan.TheirFrame, d);
        them.Position = new Vector2(x0 + (w - d) / 2, mid - d / 2);
        right.AddChild(them); right.MoveChild(them, 0);
        Edged(Fit(right, Ltr(Lan.Link?.Peer ?? ""), Body, 16, 15, Pale, new Rect2(x0, 492, w, 24)), Dusk, 7);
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
    void Dev()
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
        if (args.Contains("--lanvs") || args.Contains("--lanvsready")) DevVs(args.Contains("--lanvsready"));
    }
    void DevVs(bool both)
    {
        Lan.Them = new Lan.Peer("Mokuba", Settings.PictureChoices.Skip(3).FirstOrDefault(), Shop.DefaultMat, Shop.DefaultBack, Shop.DefaultFrame, "joey", "");
        mode = Mode.Vs; heardMode = true;
        ShowThem(); Kinds(); SetGo("READY");
        if (both) { ready = theyReady = true; SetGo("NOT READY"); Kinds(); Decks(); TheirStatus(); }
    }
}
