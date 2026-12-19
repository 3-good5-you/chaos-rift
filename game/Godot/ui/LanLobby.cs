using System.Net;
using System.Net.Sockets;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN duel lobby (Chaos Rift look, 2026-11-09): you in the light, the network in the dark: the duelists heard on it
/// (click a name to join, or type an address), or, once connected, your opponent. In the light (as the Duel screen,
/// 2026-11-19): 1 DUEL TYPE (the host picks: one duel, a match, Chaos, today's Limited rule or a Pack draft) and
/// 2 YOUR DECK (deck cases, or your drafted deck). Both READY; the host deals the seed and the coin, then the coin toss.
/// Dev args: `--lan=host`, `--lan=join:<address>`, `--lanready` (ready as soon as connected; also starts the next duel
/// from the Side Deck screen), `--lanmode=N` (Lan.Kind), `--lanbo3` (best of three).
public partial class LanLobby : RiftMenu
{
    enum Mode { Find, Hosting, Joining, Vs }
    Mode mode = Mode.Find;
    CancellationTokenSource? cts;
    readonly Dictionary<string, (string Name, int Mode, double Seen)> heard = new();
    string? drawn;
    double clock;
    bool ready, starting, autoReady, heardMode;
    static bool theyReady { get => Lan.TheyReady; set => Lan.TheyReady = value; }   // outlives a trip to the draft / deck choice screen
    int deckPage = -1;
    List<Deck> playable = new();

    Control right = null!, decks = null!, blips = null!, kinds = null!;
    Control? go;
    Label note = null!, status = null!, back = null!, youReady = null!;
    LineEdit address = null!;
    float Rx => W * 0.8f;   // the middle of the dark side
    float DeckRight => CrackX(H * 0.6f) - 80;

    protected override string? MusicPath => Md("solo_gate");
    protected override int ItemCount => 1;

    protected override void Build()
    {
        Demo.Ensure();
        if (TouchInput.Phone) PChrome(); else PcChrome();   // LanLobby.Phone.cs

        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--lanready") autoReady = true;
            else if (a.StartsWith("--lanmode=")) Lan.Mode = (Lan.Kind)int.Parse(a[10..]);   // dev: open on a duel type
            else if (a.StartsWith("--landeck=") && Db.RivalDecks.FirstOrDefault(d => d.Key == a[10..]) is { } rd) Lan.RivalDeck ??= RivalDecks.Borrow(rd);   // dev: RIVAL DECKS, your deck
            else if (a == "--lanbo3" && !Lan.On) Lan.Bo3 = true;                              // dev: best of three
            else if (a == "--lan=host") CallDeferred(nameof(Host));
            else if (a.StartsWith("--lan=join:")) { var to = a[11..]; Callable.From(() => Join(to)).CallDeferred(); }
        }

        if (Lan.On && OS.GetCmdlineUserArgs().Contains("--autoplay")) GD.Print($"lan: lobby at {Lan.Wins}-{Lan.Losses}");
        if (Lan.On) Connected(fresh: false);
        else ShowFind();
        if (TouchInput.Phone) PDemo();
    }

    void PcChrome()
    {
        Rift(0.6f, 0.54f);
        back = T(this, "‹  " + Lang.Tr("LAN DUEL"), Title, 18, new Vector2(62, 30), default, HorizontalAlignment.Left, 0.7f);
        Click(back, OnBack, h => back.Mat().P("lit", h ? 1f : 0f));

        // You, at the right end of the light (beside the heading it ran into the Arabic title, 2026-11-19).
        var me = Cosmetics.Framed(Avatar, P.Frame, 72);
        me.Position = new Vector2(DeckRight - 72, 46);
        AddChild(me);
        Put(this, Lan.Name, Title, 28, Ink, new Vector2(DeckRight - 92 - 420, 54), new Vector2(420, 40), HorizontalAlignment.Right);
        youReady = Put(this, "READY", Title, 16, GoldDeep, new Vector2(DeckRight - 92 - 420, 92), new Vector2(420, 24), HorizontalAlignment.Right);
        youReady.Visible = false;
        kinds = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(kinds); AddChild(decks); AddChild(right);
        note = Put(this, "", Body, 19, Mist, new Vector2(Rx - 340, H - 92), new Vector2(680, 60), HorizontalAlignment.Center);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // SAVE REPLAY of the LAN duel that just ended (2026-11-09).
        if (Session.LastReplay is { } rep)
        {
            Control save = null!;
            save = Button(this, "SAVE REPLAY", new Vector2(190, H - 40), () =>
            {
                try { rep.Save(Session.ReplayDir); Session.LastReplay = null; save.Visible = false; Note("Replay saved. Watch it from REPLAYS on the main menu."); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("Couldn't save the replay."); GD.PrintErr(e.Message); }
            }, 16);
        }
    }

    // ---------------------------------------------------------------- pieces

    /// A line centred on the dark side.
    Label Dark(string s, Font f, int size, Color c, float y) => Put(right, s, f, size, c, new Vector2(Rx - 340, y), new Vector2(680, size * 1.5f), HorizontalAlignment.Center);

    void ClearRight()
    {
        foreach (var c in right.GetChildren()) c.QueueFree();
        blips = new Control { MouseFilter = MouseFilterEnum.Ignore };
    }

    bool IsGuest => mode == Mode.Vs && Lan.Link is { IsHost: false };

    // ---------------------------------------------------------------- 1 duel type

    /// The duel type picked on the LAN DUEL list (the host's, once connected): its name and rule.
    void Kinds()
    {
        if (TouchInput.Phone) { PKinds(); return; }
        foreach (var c in kinds.GetChildren()) c.QueueFree();
        // laid out like the rival setup (playtest 2026-12-04: "too much text"): heading, the SINGLE DUEL / MATCH pill, one
        // short line under it; the type's long description stays on the LAN DUEL list
        Put(kinds, "1   DUEL TYPE", Title, 20, Graphite, new Vector2(110, 120));
        bool can = Lan.Mode != Lan.Kind.Duplicate && !IsGuest && !ready && !Lan.MidMatch;   // the host picks before anyone is ready
        Pill(kinds, new Vector2(110, 162), 520, 58, new[] { "SINGLE DUEL", "MATCH" }, Lan.BestOf3 ? 1 : 0, 19, can ? k =>
        {
            Lan.SetMode(Lan.Mode, Lan.RuleIndex, Lan.DraftSeed, k == 1);
            if (mode == Mode.Vs) Lan.Link!.Send(Lan.ModeMsg());
            UiSound(false);
            Kinds();
        } : null);
        string line = Lang.Tr(Lan.KindName);
        if (Lan.Mode == Lan.Kind.Limited) line += "  ·  " + Lang.Tr(Lan.Rule.Name);
        if (Lan.MidMatch && mode == Mode.Vs) line += "  ·  " + Lang.F("MATCH  {0} – {1}", Lan.Wins, Lan.Losses);
        if (IsGuest) line += "  ·  " + Lang.Tr("SET BY THE HOST");
        Put(kinds, line, Body, 19, Graphite, new Vector2(116, 162 + 58 + 14));
    }

    // ---------------------------------------------------------------- find / host / join

    void ShowFind()
    {
        mode = Mode.Find;
        ready = theyReady = heardMode = false;
        ClearRight();
        if (TouchInput.Phone) PFind();
        else
        {
            Dark("DUELISTS ON YOUR NETWORK", Thin, 18, Mist, 150);
            status = Dark("", Title, 26, Mist * new Color(1, 1, 1, 0.7f), 250);
            right.AddChild(blips);
            Dark("OR TYPE AN ADDRESS", Thin, 15, Mist, H - 330);
            address = new LineEdit { PlaceholderText = "ADDRESS", Text = Settings.LastAddress, Position = new Vector2(Rx - 220, H - 296), Size = new Vector2(440, 54), Flat = true, Alignment = HorizontalAlignment.Center };
            address.AddThemeFontOverride("font", Title); address.AddThemeFontSizeOverride("font_size", 26);
            address.AddThemeColorOverride("font_color", Silver); address.AddThemeColorOverride("caret_color", Silver);
            address.AddThemeColorOverride("font_placeholder_color", Mist * new Color(1, 1, 1, 0.45f));
            address.TextSubmitted += t => Join(t);
            right.AddChild(address);
            Hair(right, new Vector2(Rx - 220, H - 240), 440, Silver * new Color(1, 1, 1, 0.3f));
            Button(right, "JOIN", new Vector2(Rx, H - 180), () => Join(address.Text), 24);
        }
        SetGo("HOST DUEL");
        Listen();
        Kinds();
        Decks();
        drawn = null;
    }

    void Listen()
    {
        cts?.Cancel();
        cts = new CancellationTokenSource();
        // the last host you joined is also asked directly: over Tailscale (no broadcast) they then show up in the list too
        _ = Beacon.Find((name, addr, m) => Callable.From(() => { heard[addr] = (name, m, clock); }).CallDeferred(), cts.Token,
            string.IsNullOrWhiteSpace(Settings.LastAddress) ? null : new[] { Settings.LastAddress });
    }

    /// The duelists heard on the network: a name to click, the address under it.
    void DrawBlips()
    {
        if (TouchInput.Phone) { PBlips(); return; }
        foreach (var c in blips.GetChildren()) c.QueueFree();
        int i = 0;
        foreach (var (addr, (name, kind, _)) in heard.OrderBy(h => h.Key).Take(5))
        {
            float y = 230 + i * 84;
            var l = Put(blips, name.ToUpperInvariant(), Title, 34, Silver, new Vector2(Rx - 340, y), new Vector2(680, 48), HorizontalAlignment.Center);
            string type = Lan.Kinds.FirstOrDefault(k => (int)k.Kind == kind).Name ?? "";
            Put(blips, Lang.Tr(type) + "   ·   " + addr, Thin, 14, kind == (int)Lan.Mode ? GoldLight : Mist, new Vector2(Rx - 340, y + 48), new Vector2(680, 20), HorizontalAlignment.Center);
            var target = addr;
            Click(l, () => { UiSound(true); Join(target); }, h => { if (h) UiSound(false); l.AddThemeColorOverride("font_color", h ? GoldLight : Silver); });
            i++;
        }
        if (mode == Mode.Find) status.Text = i == 0 ? "SEARCHING…" : "";
    }

    void Go()
    {
        switch (mode)
        {
            case Mode.Find: Host(); break;
            case Mode.Hosting or Mode.Joining: Cancel(); break;
            case Mode.Vs: SetReady(!ready); break;
        }
    }

    async void Host()
    {
        if (mode != Mode.Find) return;
        mode = Mode.Hosting;
        cts?.Cancel();
        cts = new CancellationTokenSource();
        ClearRight();
        if (TouchInput.Phone) PHosting();
        else
        {
            Dark("WAITING FOR A DUELIST", Title, 36, Silver, H * 0.34f);
            Dark("They will see your name in their list, or can type", Body, 20, Mist, H * 0.34f + 76);
            Dark(string.Join("   ·   ", LocalAddresses()), Title, 26, GoldLight, H * 0.34f + 116);
        }
        SetGo("CANCEL");
        Decks();
        var token = cts.Token;
        _ = Beacon.Answer(Settings.PlayerName, (int)Lan.Mode, token);
        try { Lan.Link = await LanLink.Host(token); }
        catch (OperationCanceledException) { return; }
        catch (SocketException e) { Note(Lang.F("Can't host: {0}", e.Message)); ShowFind(); return; }
        cts.Cancel();   // stop answering
        Connected(fresh: true);
    }

    async void Join(string to)
    {
        to = to.Trim();
        if (mode != Mode.Find || to.Length == 0) return;
        string typed = to;
        int port = LanLink.Port;
        int colon = to.LastIndexOf(':');
        if (colon > 0 && int.TryParse(to[(colon + 1)..], out var p)) { port = p; to = to[..colon]; }
        mode = Mode.Joining;
        cts?.Cancel();
        cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        status.Text = Lang.F("CONNECTING TO {0}…", to);
        SetGo("CANCEL");
        try { Lan.Link = await LanLink.Join(to, cts.Token, port); }
        catch (Exception e) when (e is OperationCanceledException or SocketException)
        {
            if (mode != Mode.Joining) return;   // cancelled by hand
            ShowFind();
            Note(Lang.F("No duel found at {0}.", to));
            return;
        }
        // the next time, the box already holds it (playtest 2026-11-19: the IP had to be typed again)
        if (Settings.LastAddress != typed) { Settings.LastAddress = typed; Session.Save(); }
        Connected(fresh: true);
    }

    void Cancel()
    {
        cts?.Cancel();
        ShowFind();
    }

    /// The addresses a friend can type: Tailscale's first and named (2026-12-17: the 100.x address was missing on phones).
    static IEnumerable<string> LocalAddresses()
    {
        var l = Beacon.Local().Select(a => Beacon.IsTailscale(a) ? $"{a} (Tailscale)" : a.ToString()).ToList();
        return l.Count > 0 ? l : new[] { "127.0.0.1" };
    }

    // ---------------------------------------------------------------- connected

    void Connected(bool fresh)
    {
        mode = Mode.Vs;
        cts?.Cancel();
        heard.Clear();
        ready = starting = false;
        if (fresh) theyReady = false;   // else: they may have pressed READY while you chose a deck (a duel's start clears it)
        Lan.Link!.TheySurrendered = false;
        if (fresh)
        {
            Lan.Them = null; heardMode = Lan.Link.IsHost;   // the host knows its own duel type
            Lan.Link.Send(Lan.Hello());
            if (Lan.Link.IsHost) { Lan.SetMode(Lan.Mode, Lan.RuleIndex, Lan.Mode == Lan.Kind.Pack ? Session.Rng.Next() : 0, Lan.Bo3); Lan.Link.Send(Lan.ModeMsg()); }
        }
        else heardMode = true;
        if (Lan.MatchOver) Session.MatchDeck = null;   // the side-decked copy was for that match only
        ShowThem();
        Kinds();
        SetGo("READY");
        // mid-match you come here from the Side Deck screen: straight to READY (playtest 2026-11-30: it felt like starting over)
        if (!fresh && (autoReady || Lan.MidMatch)) SetReady(true);
        string last = Lan.LastWinner switch { 0 => "You won the last duel.", 1 => "You lost the last duel.", -1 => "The last duel was a draw.", _ => "" };
        if (Lan.BestOf3 && Lan.MatchOver) last = Lan.Wins > Lan.Losses ? "You won the match." : "You lost the match.";
        if (last != "" && Lan.LastDp > 0) last = Lang.Tr(last) + "   ·   " + Lang.F("+{0} DP", Lan.LastDp);
        Note(last);
    }

    /// Your opponent, in the dark (once their hello arrived).
    void ShowThem()
    {
        ClearRight();
        Decks();
        if (TouchInput.Phone) { PThem(); return; }
        if (Lan.Them == null) { status = Dark("CONNECTING…", Title, 36, Mist, H * 0.4f); return; }
        Dark(Lan.TheirName, Title, 54, Silver, 70);
        status = Dark("", Title, 20, Mist, 146);
        float size = Math.Min(420, H * 0.4f);
        var them = Cosmetics.Framed(Lan.TheirAvatar, Lan.TheirFrame, size);
        them.Position = new Vector2(Rx - size / 2, 230);
        right.AddChild(them);
        Dark(Lan.Link!.Peer, Thin, 15, Mist, 230 + size + 40);
        TheirStatus();
    }

    void TheirStatus() { if (status != null && Lan.Them != null) { status.Text = theyReady ? "READY" : "PICKING A DECK…"; status.AddThemeColorOverride("font_color", theyReady ? GoldLight : Mist); } }

    // ---------------------------------------------------------------- 2 your deck

    /// Your deck cases (as on the Duel screen) or, for a Pack duel, your drafted deck; locked once you are READY.
    void Decks()
    {
        if (TouchInput.Phone) { PDecks(); return; }
        foreach (var c in decks.GetChildren()) c.QueueFree();
        youReady.Visible = ready;
        Put(decks, "2   YOUR DECK", Title, 20, Graphite, new Vector2(110, 340));
        if (Lan.Mode == Lan.Kind.Pack)
        {
            if (Lan.PackDeck is { } pd)
            {
                const float mw = 150; float mh = mw * 1.458f;
                if (pd.CoverCard() >= 0) Card(decks, Db.Get(pd.CoverCard()), new Vector2(130 + mw / 2, 420 + mh / 2), mh, -0.02f, 1.2f);
                Put(decks, pd.Name, Title, 22, GoldDeep, new Vector2(320, 440));
                Put(decks, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", pd.Main.Count), Thin, 16, Graphite, new Vector2(322, 476));
            }
            else Put(decks, mode == Mode.Vs ? "Draft your deck first." : "Connect, then draft your deck.", Body, 22, Graphite, new Vector2(112, 400));
            if (mode == Mode.Vs && heardMode && !ready)
                Button(decks, Lan.PackDeck == null ? "DRAFT YOUR DECK" : "BACK TO THE DRAFT", new Vector2(Lan.PackDeck == null ? 300 : 440, Lan.PackDeck == null ? 500 : 560),
                    () => Transition.Go(this, "res://ui/PackDraft.tscn"), 20);
            return;
        }
        if (Lan.Mode == Lan.Kind.RivalDecks)
        {
            var rd = Lan.MyDeck;
            if (rd != null)
            {
                const float mw = 150; float mh = mw * 1.458f;
                Card(decks, Db.Get(rd.CoverCard()), new Vector2(130 + mw / 2, 420 + mh / 2), mh, -0.02f, 1.2f);
                Fit(decks, rd.Name.ToUpperInvariant(), Title, 26, 18, GoldDeep, new Rect2(320, 436, DeckRight - 320, 40)).HorizontalAlignment = HorizontalAlignment.Left;
                Put(decks, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", rd.Main.Count), Thin, 16, Graphite, new Vector2(322, 484));
            }
            else Put(decks, "Choose which rival's deck you play with.", Body, 22, Graphite, new Vector2(112, 400));
            if (CanChoose) { var b = Button(decks, rd == null ? "CHOOSE YOUR DECK" : "CHANGE DECK", Vector2.Zero, ChooseRivalDeck, 20); b.Position = rd == null ? new Vector2(112, 460) : new Vector2(320, 540); }
            return;
        }
        if (Lan.Mode == Lan.Kind.Duplicate)
        {
            // Mid-match: the deck dealt for it (revealed at the first coin toss); else nothing to pick.
            if (Lan.DupKey != "" && !Lan.MatchOver)
            {
                var d = Lan.FromKey(Lan.DupKey, "");
                const float mw = 150; float mh = mw * 1.458f;
                if (d.CoverCard() >= 0) Card(decks, Db.Get(d.CoverCard()), new Vector2(130 + mw / 2, 420 + mh / 2), mh, -0.02f, 1.2f);
                Put(decks, "THIS MATCH", Thin, 16, Graphite, new Vector2(322, 440));
                Put(decks, Lan.DeckTitle(Lan.DupKey), Title, 26, GoldDeep, new Vector2(320, 470), new Vector2(DeckRight - 320, 40));
                Put(decks, Lang.F("{0} CARDS   ·   THE SAME FOR BOTH", d.Main.Count), Thin, 16, Graphite, new Vector2(322, 520));
                return;
            }
            Put(decks, "Nothing to pick: the host's game deals a random rival and one of their decks, the same for both of you, for the whole match.",
                Body, 22, Graphite, new Vector2(112, 400), new Vector2(DeckRight - 112, 100)).AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return;
        }
        playable = Session.Decks.Where(d => DeckRules.IsLegal(d, Session.Profile) && Lan.Allowed(d)).ToList();
        if (Session.Playing == null || !playable.Contains(Session.Playing)) Session.Playing = playable.FirstOrDefault();
        if (playable.Count == 0)
        {
            Put(decks, Lan.Mode == Lan.Kind.Limited ? "None of your decks fits today's rule. Build one in the Deck Builder." : "No deck is ready to play. Build one in the Deck Builder.",
                Body, 22, Graphite, new Vector2(112, 400), new Vector2(DeckRight - 112, 60)).AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return;
        }
        deckPage = DeckCases(decks, playable, Session.Playing, 110, DeckRight, 402, deckPage, p => { deckPage = p; Decks(); },
            ready ? null : d => { Session.Playing = d; Session.MatchDeck = null; Decks(); });
    }

    /// RIVAL DECKS: the deck can be chosen before or after you connect, not while hosting / joining (leaving the lobby
    /// would stop that) or once you are READY.
    bool CanChoose => mode is Mode.Find or Mode.Vs && !ready && !Lan.MidMatch;
    void ChooseRivalDeck() { RivalDecks.ForLan = true; Transition.Go(this, "res://ui/RivalDecks.tscn"); }

    void SetReady(bool on)
    {
        if (on && (Lan.Them == null || !heardMode || !Lan.HaveDeck)) { if (on && Lan.Mode == Lan.Kind.Pack && Lan.PackDeck == null) Flash("Draft your deck first"); else if (on && Lan.Mode == Lan.Kind.RivalDecks && !Lan.HaveDeck) Flash("Choose your deck first"); return; }
        ready = on;
        SetGo(on ? "NOT READY" : "READY");
        Kinds(); Decks();
        if (on) Lan.SendDeck(); else Lan.Link!.Send(new LanLink.Msg { T = "wait" });
        Deal();
    }

    /// Both ready: the host deals the seed and the coin; the guest waits for them.
    void Deal()
    {
        if (!ready || !theyReady || !Lan.Link!.IsHost || starting) return;
        Lan.Deal();
        Start();
    }

    void Start()
    {
        starting = true;   // from here the field reads the link
        Lan.Begin();
        // Transition ignores a new change while the curtain that brought us here is still running.
        GetTree().CreateTimer(Math.Max(0.05, 1.0 - clock)).Timeout += () => Transition.Go(this, "res://ui/field/DuelField.tscn");
    }

    void Pump()
    {
        var link = Lan.Link!;
        while (!starting && link.TryRead(out var m))
        {
            switch (m.T)
            {
                case "hello":
                    Lan.Greet(m);
                    if (!Lan.SameBuild) { Drop("Your opponent runs a different version of the game."); return; }
                    ShowThem();
                    if (autoReady) SetReady(true);
                    break;
                case "mode":
                    if (link.IsHost) break;
                    if (ready) SetReady(false);
                    Lan.SetMode((Lan.Kind)Math.Clamp(m.Mode, 0, Lan.Kinds.Length - 1), m.Rule, m.Seed, m.Bo3);
                    heardMode = true;
                    Kinds(); Decks();
                    if (autoReady) SetReady(true);
                    break;
                case "deck":
                    if (Lan.Mode != Lan.Kind.Duplicate && !Lan.Sane(m.Main ?? Array.Empty<int>(), m.Extra ?? Array.Empty<int>())) { Drop("Your opponent's deck could not be read."); return; }
                    (Lan.TheirMain, Lan.TheirExtra, theyReady) = (m.Main!, m.Extra!, true);
                    TheirStatus();
                    Deal();
                    break;
                case "wait": theyReady = false; TheirStatus(); break;
                case "setup":
                    if (link.IsHost) break;
                    (Lan.Seed, Lan.First, Lan.DupKey) = (m.Seed, m.First, m.Deck ?? "");
                    if (Lan.Mode == Lan.Kind.Duplicate && !CardDb.Shared.RemasteredDeckNames().Contains(Lan.DupKey)) { Drop("The host's deck could not be read."); return; }
                    Start();
                    return;
                case "bye": Drop("Your opponent left."); return;
            }
        }
        if (!starting && link.Closed) Drop("Your opponent left.");
    }

    void Drop(string why)
    {
        Lan.Close();
        ShowFind();
        Note(why);
    }

    void Note(string s) => note.Text = s;

    /// The one main button under your decks (HOST DUEL / CANCEL / READY / NOT READY) and the back link's word.
    void SetGo(string text)
    {
        if (TouchInput.Phone) { PGo(text); return; }
        back.Text = "‹  " + Lang.Tr(mode == Mode.Vs ? "LEAVE" : "LAN DUEL");
        go?.QueueFree();
        go = Button(this, text, new Vector2((110 + DeckRight) / 2, H - 86), Go, 32);
    }

    protected override void OnBack()
    {
        if (mode == Mode.Vs) { Drop(""); return; }
        if (mode is Mode.Hosting or Mode.Joining) { Cancel(); return; }
        cts?.Cancel();
        Transition.Go(this, "res://ui/LanModes.tscn");
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        clock += delta;
        if (Lan.On && mode == Mode.Vs) Pump();
        if (mode != Mode.Find) return;
        if (TouchInput.Phone) PKeyboard();
        // Hosts that went quiet for 4 s leave the radar.
        foreach (var k in heard.Where(h => clock - h.Value.Seen > 4).Select(h => h.Key).ToList()) heard.Remove(k);
        var sig = string.Join(",", heard.Keys.OrderBy(k => k));
        if (sig != drawn) { drawn = sig; DrawBlips(); }
    }

    public override void _ExitTree() => cts?.Cancel();
}
