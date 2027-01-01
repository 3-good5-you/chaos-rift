using System.Net;
using System.Net.Sockets;
using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LAN duel lobby, laid out as the solo duel setup (2026-12-26), in the place of the mode the duel type shares: the poster wall
/// (DUEL, CHAOS), Grandpa's shop (RIVAL DECKS, DUPLICATE), the exam hall (LIMITED, today's rule on its board), the observatory
/// (PACK). By day DUEL TYPE and YOUR DECK (deck cases, or the drafted / borrowed deck); at night the duelists heard on the
/// network (click one to join, or type an address), or, once connected, your opponent where a rival would stand. Both
/// READY; the host deals the seed and the coin. A guest takes the host's type, and the place changes with it.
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

    Control right = null!, decks = null!, blips = null!, kinds = null!, sign = null!;
    Control? go;
    Label note = null!, status = null!, youReady = null!, waiting = null!;
    LineEdit address = null!;
    float Rx => W * 0.79f;   // the middle of the dark side
    float DeckRight => CrackX(H * 0.6f) - 80;
    static readonly Color Dusk = new(0.024f, 0.04f, 0.11f), Lit = new(1, 0.84f, 0.48f), Pale = new(0.83f, 0.85f, 0.925f), Go1 = new(0.56f, 0.94f, 0.66f);

    // ---------------------------------------------------------------- the place

    /// The mode a duel type shares its look with (the places of ModeList).
    public static string PlaceFor(Lan.Kind k) => k switch { Lan.Kind.RivalDecks or Lan.Kind.Duplicate => "shop", Lan.Kind.Limited => "hall", Lan.Kind.Pack => "observatory", _ => "wall" };
    /// The lobby's rift, the solo setup's.
    public static (float Top, float Bottom) Line => TouchInput.Phone ? (0.6f, 0.55f) : (0.6f, 0.54f);
    string at = "";        // the place laid now
    float desk;            // the hall: the desk's edge
    bool InHall => at == "hall";

    /// Lays the duel type's place behind everything; its pictures go when another one comes or the lobby closes.
    void Ground()
    {
        if (at == PlaceFor(Lan.Mode)) return;
        at = PlaceFor(Lan.Mode);
        foreach (var c in stage!.GetChildren()) { stage.RemoveChild(c); c.QueueFree(); }
        bool ph = TouchInput.Phone;
        switch (at)
        {
            case "shop": Land("shopwall", "shopwall", 1); break;
            case "observatory": bg = Observatory(stage).P("veil", new Vector4(0.3f, 0.5f, 0.6f, 0.75f)); break;
            case "hall":
                desk = HallRoom(H * (ph ? 0.355f : 0.572f), ph ? new Vector2(0.24f, 0.13f) : new Vector2(0.17f, 0.12f));
                bg.P("shade", 1.35f);   // the names lie on its windows
                if (HallBoard is { } b) Blackboard(stage, b);
                break;
            default: Land("wall", "city", 1); break;
        }
    }
    /// Where the board hangs; null = no room (a phone while SAVE REPLAY stands there: the rule's name is beside DUEL TYPE then).
    Rect2? HallBoard
    {
        get
        {
            if (!TouchInput.Phone) { float top = 146 * Sy, end = desk - 100 * Sy; return new Rect2(70 * Sx, top, CrackX(end) - 80 * Sx - 70 * Sx, end - top); }
            float x = TitleEnd + 26, w = M + LW - x;
            return Session.LastReplay != null || w < 330 ? null : new Rect2(x, 10, w, 108);
        }
    }

    /// Phone: where the title ends; no room for it beside SAVE REPLAY on a tablet, then the name is beside DUEL TYPE.
    float TitleEnd => M + CH + 24 + Title.GetStringSize(Lang.Tr(Lan.KindName), HorizontalAlignment.Left, -1, 44).X;
    bool NoTitle => Session.LastReplay != null && TitleEnd > M + LW - 250;

    /// The duel type's name as the title, the way back over it; in the hall also today's rule on the board.
    void Sign()
    {
        foreach (var c in sign.GetChildren()) { sign.RemoveChild(c); c.QueueFree(); }
        if (InHall && HallBoard is { } b) ChalkRule(sign, b, Lan.Rule);
        TopBack(sign, TouchInput.Phone && NoTitle ? "" : Lan.KindName, Sheet);
    }

    protected override string? MusicPath => Md("solo_gate");
    protected override int ItemCount => 1;

    protected override void Build()
    {
        Demo.Ensure();
        DeckBuilder.Temp = null; Session.ModeDeck = null;   // back from BUILD NEW
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--lanready") autoReady = true;
            else if (a.StartsWith("--lanmode=")) Lan.Mode = (Lan.Kind)int.Parse(a[10..]);   // dev: open on a duel type
            else if (a.StartsWith("--landeck=") && Db.RivalDecks.FirstOrDefault(d => d.Key == a[10..]) is { } rd) Lan.RivalDeck ??= RivalDecks.Borrow(rd);   // dev: RIVAL DECKS, your deck
            else if (a == "--lanbo3" && !Lan.On) Lan.Bo3 = true;                              // dev: best of three
            else if (a == "--lan=host") CallDeferred(nameof(Host));
            else if (a.StartsWith("--lan=join:")) { var to = a[11..]; Callable.From(() => Join(to)).CallDeferred(); }
        }

        Rift(Line.Top, Line.Bottom);
        HideGround();
        AddChild(stage = new Control { Name = "Stage", Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(sign = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        if (TouchInput.Phone) PChrome(); else PcChrome();   // LanLobby.Phone.cs
        Ground();

        if (Lan.On && OS.GetCmdlineUserArgs().Contains("--autoplay")) GD.Print($"lan: lobby at {Lan.Wins}-{Lan.Losses}");
        if (Lan.On) Connected(fresh: false);
        else { ShowFind(); if (Lan.Parting != "") Note(Lan.Parting); Lan.Parting = ""; }
        Dev();
    }

    void PcChrome()
    {
        // You, at the right end of the light, over the heading's line.
        var me = Cosmetics.Framed(Avatar, P.Frame, 64 * Sy);
        me.Position = new Vector2(DeckRight - 64 * Sy, 36 * Sy);
        AddChild(me);
        float mx = DeckRight - 64 * Sy - 16;
        Edged(Exact(this, Lan.Name, Title, 24 * Sy, Ink, new Rect2(mx - 300 * Sx, 38 * Sy, 300 * Sx, 34 * Sy), HorizontalAlignment.Right), Sheet);
        youReady = Edged(Exact(this, "READY", Title, 17 * Sy, new Color(0.13f, 0.44f, 0.24f), new Rect2(mx - 300 * Sx, 72 * Sy, 300 * Sx, 26 * Sy), HorizontalAlignment.Right), Sheet);
        youReady.Visible = false;
        kinds = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        decks = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        right = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(kinds); AddChild(decks); AddChild(right);
        right.SetMeta("dark", true);
        note = Edged(Put(this, "", Body, 20, Pale, new Vector2(Rx - 340 * Sx, H - 84), new Vector2(680 * Sx, 60), HorizontalAlignment.Center), Dusk);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // SAVE REPLAY of the LAN duel that just ended (2026-11-09).
        if (Session.LastReplay is { } rep)
        {
            Control save = null!;
            save = Solid(this, new Rect2(84 * Sx, H - 112 * Sy, 230 * Sx, 56 * Sy), "SAVE REPLAY", () =>
            {
                try { rep.Save(Session.ReplayDir); Session.LastReplay = null; save.Visible = false; Note("Replay saved. Watch it from REPLAYS on the main menu."); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("Couldn't save the replay."); GD.PrintErr(e.Message); }
            }, false);
        }
    }

    // ---------------------------------------------------------------- pieces

    /// A line centred on the dark side.
    Label Dark(string s, Font f, float size, Color c, float y) => Edged(Exact(right, s, f, size * Sy, c, new Rect2(Rx - 330 * Sx, y * Sy, 660 * Sx, size * 1.5f * Sy)), Dusk);

    void ClearRight()
    {
        foreach (var c in right.GetChildren()) c.QueueFree();
        blips = new Control { MouseFilter = MouseFilterEnum.Ignore };
    }

    bool IsGuest => mode == Mode.Vs && Lan.Link is { IsHost: false };

    // ---------------------------------------------------------------- the duel type

    /// The duel type picked on the LAN DUEL list (the host's, once connected): its name and rule.
    void Kinds()
    {
        Ground(); Sign();
        if (TouchInput.Phone) { PKinds(); return; }
        foreach (var c in kinds.GetChildren()) c.QueueFree();
        // as the rival setup (playtest 2026-12-04: "too much text"): heading, the SINGLE DUEL / MATCH pill, one short line under it. In the
        // hall the board has that room: the pill lies on the desk, over the decks
        var at = InHall ? new Vector2(DeckRight - 440 * Sx, desk + 24 * Sy) : new Vector2(110, 172);
        if (!InHall) Edged(Put(kinds, "DUEL TYPE", Title, 20, Graphite, new Vector2(110, 134)), Sheet);
        bool can = Lan.Mode != Lan.Kind.Duplicate && !IsGuest && !ready && !Lan.MidMatch;   // the host picks before anyone is ready
        Pill(kinds, at, InHall ? 440 * Sx : 520, InHall ? 50 * Sy : 58, new[] { "SINGLE DUEL", "MATCH" }, Lan.BestOf3 ? 1 : 0, InHall ? 16 : 19, can ? k =>
        {
            Lan.SetMode(Lan.Mode, Lan.RuleIndex, Lan.DraftSeed, k == 1);
            if (mode == Mode.Vs) Lan.Link!.Send(Lan.ModeMsg());
            UiSound(false);
            Kinds();
        } : null);
        var more = new List<string>();
        if (Lan.MidMatch && mode == Mode.Vs) more.Add(Lang.F("MATCH  {0} – {1}", Lan.Wins, Lan.Losses));
        if (IsGuest) more.Add(Lang.Tr("SET BY THE HOST"));
        if (more.Count == 0 && !InHall) more.Add(Lang.Tr(Lan.BestOf3 ? "Best of three, side deck between duels" : "One duel"));
        string line = string.Join("  ·  ", more);
        if (InHall) Edged(Exact(kinds, line, BodyBold, 18 * Sy, Brown, new Rect2(at.X, desk + 76 * Sy, 440 * Sx, 24 * Sy), HorizontalAlignment.Right), Sheet, 7);
        else Edged(Put(kinds, line, Body, 19, Brown, at + new Vector2(6, 58 + 10)), Sheet);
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
            Dark("DUELISTS ON YOUR NETWORK", Title, 23, Lit, 120);
            status = Dark("", Title, 26, Pale, 250);
            right.AddChild(blips);
            Dark("OR TYPE AN ADDRESS", Title, 20, Pale, 862);
            float x = Rx - 320 * Sx, w = 640 * Sx, jw = 170 * Sx, y = 908 * Sy, h = 72 * Sy;
            Plate(right, new Rect2(x, y, w - jw - 14, h), Box(new Color(0.027f, 0.035f, 0.08f, 0.84f), Pale with { A = 0.4f }, 1.5f, (int)(h / 2)));
            address = new LineEdit { PlaceholderText = "ADDRESS", Text = Settings.LastAddress, Position = new Vector2(x + 30, y + 6), Size = new Vector2(w - jw - 74, h - 12), Flat = true };
            address.AddThemeFontOverride("font", Body); address.AddThemeFontSizeOverride("font_size", (int)(27 * Sy));
            address.AddThemeColorOverride("font_color", Silver); address.AddThemeColorOverride("caret_color", Silver);
            address.AddThemeColorOverride("font_placeholder_color", Mist * new Color(1, 1, 1, 0.45f));
            address.TextSubmitted += t => Join(t);
            right.AddChild(address);
            Solid(right, new Rect2(x + w - jw, y, jw, h), "JOIN", () => Join(address.Text), false);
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
        foreach (var c in blips.GetChildren()) { blips.RemoveChild(c); c.QueueFree(); }
        int i = 0; float w = 640 * Sx, rh = 100 * Sy;
        foreach (var (addr, (name, kind, _)) in heard.OrderBy(h => h.Key).Take(5))
        {
            bool mine = kind == (int)Lan.Mode, hov = false;   // the type you picked in gold
            var row = new Control { Position = new Vector2(Rx - w / 2, (184 + i * 116) * Sy), Size = new Vector2(w, rh) };
            blips.AddChild(row);
            row.Draw += () => row.DrawStyleBox(Box(hov ? new Color(0.2f, 0.16f, 0.07f, 0.92f) : new Color(0.027f, 0.035f, 0.08f, 0.84f), hov || mine ? Lit : Pale with { A = 0.4f }, hov ? 3 : mine ? 2 : 1.5f, 18), new Rect2(Vector2.Zero, row.Size));
            Exact(row, name.ToUpperInvariant(), Title, 31 * Sy, mine ? Lit : Silver, new Rect2(32 * Sx, 10 * Sy, w - 230 * Sx, 46 * Sy), HorizontalAlignment.Left);
            string type = Lan.Kinds.FirstOrDefault(k => (int)k.Kind == kind).Name ?? "";
            Exact(row, Lang.Tr(type) + "  ·  " + Ltr(addr), Body, 20 * Sy, Pale, new Rect2(32 * Sx, 56 * Sy, w - 230 * Sx, 32 * Sy), HorizontalAlignment.Left);
            Exact(row, "JOIN", Title, 23 * Sy, mine ? Lit : Pale, new Rect2(w - 190 * Sx, 0, 160 * Sx, rh), HorizontalAlignment.Right);
            var target = addr;
            Click(row, () => { UiSound(true); Join(target); }, h => { if (h) UiSound(false); hov = h; row.QueueRedraw(); });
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
            Dark("WAITING FOR A DUELIST", Title, 38, Lit, 400);
            Dark("They will see your name in their list, or can type", Body, 23, Silver, 476);
            float y = 536; foreach (var a in LocalAddresses().Take(4)) { Dark(Ltr(a), Title, 29, Silver, y); y += 52; }
        }
        SetGo("CANCEL");
        Sign(); Decks();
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
        if (Lan.Them == null) { status = Dark("CONNECTING…", Title, 36, Pale, 480); return; }
        Dark("YOUR OPPONENT", Title, 19, Pale, 56);
        Dark(Lan.TheirName, Title, 56, Lit, 88);
        status = Dark("", Title, 22, Pale, 168);
        float size = Math.Min(620 * Sy, (W - Rx) * 2 - 60 * Sx);   // a frame's round picture is two thirds of it
        var them = Cosmetics.Framed(Lan.TheirAvatar, Lan.TheirFrame, size);
        them.Position = new Vector2(Rx - size / 2, 222 * Sy);
        right.AddChild(them);
        Dark(Ltr(Lan.Link?.Peer ?? ""), Body, 21, Pale, 222 + size / Sy + 20);
        waiting = Dark("Waiting for you", Body, 27, Silver, 1040);
        TheirStatus();
    }

    void TheirStatus()
    {
        if (status == null || Lan.Them == null) return;
        status.Text = theyReady ? "READY" : "PICKING A DECK…"; status.AddThemeColorOverride("font_color", theyReady ? Go1 : Pale);
        if (IsInstanceValid(waiting)) waiting.Visible = theyReady && !ready;
    }

    // ---------------------------------------------------------------- your deck

    /// Your deck cases (as on the Duel screen) or, for a Pack duel, your drafted deck; locked once you are READY.
    void Decks()
    {
        if (TouchInput.Phone) { PDecks(); return; }
        foreach (var c in decks.GetChildren()) c.QueueFree();
        youReady.Visible = ready;
        if (InHall) { HallDecks(); return; }
        Edged(Put(decks, "YOUR DECK", Title, 20, Graphite, new Vector2(110, 340)), Sheet);
        // one deck on its own: your draft, a borrowed one, the one dealt for the match. Returns where the words beside it start
        float One(Deck d, string title, string? of, string line)
        {
            float ch = 400 * Sy, cw = ch * 0.686f, x = 124 + cw + 48, y = 410 + 60 * Sy, w = DeckRight - x;
            DeckStack(decks, d, new Vector2(124, 410), ch, false, large: true);
            Edged(Exact(decks, title, Title, 34 * Sy, GoldDeep, new Rect2(x, y, w, 50 * Sy), HorizontalAlignment.Left), Sheet);
            if (of != null) Edged(Exact(decks, of, Title, 22 * Sy, Graphite, new Rect2(x, y - 40 * Sy, w, 34 * Sy), HorizontalAlignment.Left), Sheet);
            Edged(Exact(decks, line, Body, 23 * Sy, Ink, new Rect2(x, y + 58 * Sy, w, 36 * Sy), HorizontalAlignment.Left), Sheet);
            return x;
        }
        void Say(string s) => Told(decks, s, 23, new Rect2(112, 404, DeckRight - 112, 96));
        void Way(string s, float x, float y, Action act) => Solid(decks, new Rect2(x, y, 390 * Sx, 72 * Sy), s, act, false);
        if (Lan.Mode == Lan.Kind.Pack)
        {
            float x = 112, y = 500;
            if (Lan.PackDeck is { } pd) (x, y) = (One(pd, pd.Name, null, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", pd.Main.Count)), 410 + 230 * Sy);
            else Say(mode == Mode.Vs ? "Draft your deck first." : "Connect, then draft your deck.");
            if (mode == Mode.Vs && heardMode && !ready) Way(Lan.PackDeck == null ? "DRAFT YOUR DECK" : "BACK TO THE DRAFT", x, y, () => Transition.Go(this, "res://ui/PackDraft.tscn"));
            return;
        }
        if (Lan.Mode == Lan.Kind.RivalDecks)
        {
            var rd = Lan.MyDeck;
            float x = 112, y = 500;
            if (rd != null) (x, y) = (One(rd, rd.Name.ToUpperInvariant(), null, Lang.F("{0} CARDS   ·   FOR THIS DUEL ONLY", rd.Main.Count)), 410 + 230 * Sy);
            else Say("Choose which rival's deck you play with.");
            if (CanChoose) Way(rd == null ? "CHOOSE YOUR DECK" : "CHANGE DECK", x, y, ChooseRivalDeck);
            return;
        }
        if (Lan.Mode == Lan.Kind.Duplicate)
        {
            // Mid-match: the deck dealt for it (revealed at the first coin toss); else nothing to pick.
            if (Lan.DupKey != "" && !Lan.MatchOver)
            {
                var d = Lan.FromKey(Lan.DupKey, "");
                One(d, Lan.DeckTitle(Lan.DupKey), Lang.Tr("THIS MATCH"), Lang.F("{0} CARDS   ·   THE SAME FOR BOTH", d.Main.Count));
                return;
            }
            Say("Nothing to pick: the host's game deals a random rival and one of their decks, the same for both of you, for the whole match.");
            return;
        }
        Playable();
        if (playable.Count == 0) { Say("No deck is ready to play. Build one in the Deck Builder."); return; }
        deckPage = DeckCases(decks, playable, Session.Playing, 110, DeckRight, 402, deckPage, p => { deckPage = p; Decks(); }, ready ? null : Play1);
    }

    /// The decks you may bring; the one in use stays if it may.
    void Playable()
    {
        bool Ok(Deck d) => DeckRules.IsLegal(d, Session.Profile) && Lan.Allowed(d);
        playable = Session.Decks.Where(Ok).ToList();
        if (Lan.Mode == Lan.Kind.Limited)
        {
            if (LimitedHall.Built is { } b && Ok(b)) playable.Insert(0, b);
            if (Lan.LimitedDeck == null || !playable.Contains(Lan.LimitedDeck)) Lan.LimitedDeck = Session.Playing is { } p && playable.Contains(p) ? p : playable.FirstOrDefault();
            return;
        }
        if (Session.Playing == null || !playable.Contains(Session.Playing)) Session.Playing = playable.FirstOrDefault();
    }
    void Play1(Deck d) { if (Lan.Mode == Lan.Kind.Limited) Lan.LimitedDeck = d; else Session.Playing = d; Session.MatchDeck = null; Decks(); }

    /// LIMITED: a deck of your own for the rule, as in the solo mode; the one you built is opened again while it is picked.
    string BuildWord => LimitedHall.Built != null && Lan.LimitedDeck == LimitedHall.Built ? "REBUILD" : "BUILD NEW";
    void Build1()
    {
        Session.ModeDeck = BuildWord == "REBUILD" ? LimitedHall.Built : null;   // the builder starts from it, or empty
        DeckBuilder.Temp = DeckBuilder.ForRule(Lan.Rule, true);
        Transition.Go(this, "res://ui/DeckBuilder.tscn");
    }

    /// LIMITED: the decks that fit today's rule, on the desk.
    void HallDecks()
    {
        Playable();
        float x0 = 84 * Sx, y = desk + 104 * Sy;
        Exact(decks, "YOUR DECKS THAT FIT", Title, 21 * Sy, new Color(0.165f, 0.094f, 0.06f), new Rect2(x0, desk + 30 * Sy, DeckRight - 460 * Sx - 110 * Sy - x0, 34 * Sy), HorizontalAlignment.Left);
        float x1 = CrackX(H) - 50 * Sx, ch = 196 * Sy;
        deckPage = DeskDecks(decks, playable, Lan.LimitedDeck, x0, x1, y, ch, deckPage, p => { deckPage = p; Decks(); }, ready ? null : Play1, CanChoose ? Build1 : null, new Vector2(DeckRight - 460 * Sx, desk + 28 * Sy), BuildWord);
        float bx = x0 + (x1 - x0) / 6 + 20;
        if (playable.Count == 0) Told(decks, "None of your decks fits today's rule. Build one in the Deck Builder.", 23, new Rect2(bx, y, DeckRight - bx, ch), true);
    }

    /// RIVAL DECKS, LIMITED: the deck can be chosen / built before or after you connect, not while hosting / joining (leaving the lobby
    /// would stop that) or once you are READY.
    bool CanChoose => mode is Mode.Find or Mode.Vs && !ready && !Lan.MidMatch;
    void ChooseRivalDeck() { RivalDecks.ForLan = true; Transition.Go(this, "res://ui/RivalDecks.tscn"); }

    void SetReady(bool on)
    {
        if (on && (Lan.Them == null || !heardMode || !Lan.HaveDeck)) { if (on && Lan.Mode == Lan.Kind.Pack && Lan.PackDeck == null) Flash("Draft your deck first"); else if (on && Lan.Mode == Lan.Kind.RivalDecks && !Lan.HaveDeck) Flash("Choose your deck first"); return; }
        ready = on;
        SetGo(on ? "NOT READY" : "READY");
        Kinds(); Decks(); TheirStatus();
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
                    if (!Lan.Keeps(m.Main!.Concat(m.Extra!))) { Drop(Lan.Broke); return; }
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
        go?.QueueFree();
        go = Solid(this, new Rect2((110 + DeckRight) / 2 - 190, H - 124, 380, 76), text, Go, text is "HOST DUEL" or "READY", 0.4f);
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
