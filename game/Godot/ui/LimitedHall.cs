using Godot;
using PoC.Engine;

namespace PoC.Game.UI;

/// LIMITED DUEL, step 1 (user 2026-12-26: a layer before the deck builder): the exam hall. Today's rule on the blackboard, your
/// saved decks that fit it on the desk (never changed, a copy is played), BUILD NEW for one made for this rule only. NEXT
/// goes on to the rival. PC and phone share it (RiftMenu.Hall.cs has the room). Dev: `--rule=N` (that rule today).
public partial class LimitedHall : RiftMenu
{
    /// The last deck made in the builder for a rule: offered again while the game runs and it fits, never saved.
    public static Deck? Built;
    static int ahead = -1;   // tests, --rule: this rule instead of today's
    List<Deck> decks = null!;
    Deck? current;
    Modes.Rule rule = null!;
    Control page = null!;
    float desk;
    int shownPage = -1;
    bool leaving;

    protected override string? MusicPath => Md("solo_gate");
    protected override void OnBack() { if (!leaving) Transition.Go(this, "res://ui/DuelModes.tscn"); }

    protected override void Build()
    {
        Demo.Ensure();
        if (int.TryParse(Demo.Arg("rule"), out var n)) ahead = n;
        var kept = Session.Mode == GameMode.Limited ? Session.ModeDeck : null;   // back from the rivals: the deck you had
        Session.ClearMode(); Session.Tour = null;
        Session.Mode = GameMode.Limited;
        rule = Session.Rule = ahead >= 0 ? Modes.LimitedRules[ahead % Modes.LimitedRules.Length] : Modes.Today(DateTime.Today);
        DeckBuilder.Temp = DeckBuilder.ForRule(rule, false);   // REBUILD on the setup screen needs it too
        bool Ok(Deck d) => DeckRules.IsLegal(d, Session.Profile) && Modes.Fits(rule, d.Main.Concat(d.Extra));
        decks = Session.Decks.Where(Ok).ToList();
        if (Built is { } b && Ok(b) && !decks.Any(d => d.SameAs(b))) decks.Insert(0, b);
        current = decks.FirstOrDefault(d => kept != null && d.SameAs(kept)) ?? (Session.Playing is { } p && decks.Contains(p) ? p : decks.FirstOrDefault());

        bool ph = TouchInput.Phone;
        Rift(ph ? 0.6f : 0.672f, ph ? 0.55f : 0.609f);
        (desk, var board) = ExamHall();
        ChalkRule(this, board, rule);
        TopBack(this, "LIMITED DUEL");
        AddChild(page = new Control { Size = new Vector2(W, H), MouseFilter = MouseFilterEnum.Ignore });
        page.SetMeta("dark", true);
        Lay();
    }

    void Pick(Deck d) { current = d; Lay(); }

    void Lay()
    {
        foreach (var c in page.GetChildren()) { page.RemoveChild(c); c.QueueFree(); }
        if (TouchInput.Phone) Small(); else Wide();
    }

    static readonly Color Dusk = new(0.024f, 0.04f, 0.11f), Lit = new(1, 0.84f, 0.48f), Pale = new(0.93f, 0.94f, 0.98f);

    void Heading(float x, float y, float w, float size) => Exact(page, "YOUR DECKS THAT FIT", Title, size, new Color(0.165f, 0.094f, 0.06f), new Rect2(x, y, w, size * 1.5f), HorizontalAlignment.Left);

    /// Nothing fits: said on the desk, and the way on is the builder.
    void Nothing(Rect2 r) => Told(page, "None of your decks fits today's rule. Build one in the Deck Builder.", 24, r, true);

    void Wide()
    {
        float x0 = 84 * Sx, y = desk + 92 * Sy, ch = 232 * Sy, x1 = CrackX(H) - 34 * Sx;
        Heading(x0, desk + 34 * Sy, 700 * Sx, 22 * Sy);
        shownPage = DeskDecks(page, decks, current, x0, x1, y, ch, shownPage, p => { shownPage = p; Lay(); }, Pick, New);
        if (current == null) Nothing(new Rect2(x0 + ch * 0.686f + 40, y, x1 - x0 - ch * 0.686f - 60, ch));
        float mid = (CrackX(H * 0.5f) + W) / 2 + 6 * Sx, w = 560 * Sx, h = 440 * Sy;
        Night(mid, w, 390 * Sy, h, 866 * Sy, 42 * Sy, 25 * Sy);
        Solid(page, new Rect2(mid - 175 * Sx, 1054 * Sy, 350 * Sx, 86 * Sy), current == null ? "BUILD NEW" : "NEXT", Next, true);
    }

    void Small()
    {
        float x0 = M, y = desk + 58, bottom = H - 6, ch = bottom - y - 84, cw = ch * 0.686f, right = CrackX(H) - 20;
        Heading(x0, desk + 10, right - x0, 19);
        NewDeckTile(page, new Rect2(x0, y + 4, cw, ch), 38, current == null, New);
        float bx = x0 + cw + 16;
        if (current == null) Nothing(new Rect2(bx + 14, y, right - bx - 20, ch));
        else
        {
            var side = new Control { Position = new Vector2(bx, 0), Size = new Vector2(right - bx, H), MouseFilter = MouseFilterEnum.Ignore };
            page.AddChild(side);
            DeckStrip(side, 6, right - bx - 26, y, bottom, ch, decks, current, false, Pick);
        }
        float nx = CrackX(H * 0.5f) + 60, w = W - M - nx, by = H - M - CH, h = Math.Min(330, by - 150);
        Night(nx + w / 2, w, 36, h, by - 104, 36, 23);
        Solid(page, new Rect2(nx, by, w, CH), current == null ? "BUILD NEW" : "NEXT", Next, true);
    }

    /// The picked deck on the night side: its stack from `top`, `h` high, its name at `name`.
    void Night(float mid, float w, float top, float h, float name, float size, float small)
    {
        if (current is not { } d) return;
        DeckStack(page, d, new Vector2(mid - h * 0.343f, top), h, false, large: true);
        Edged(Exact(page, d.Name.ToUpperInvariant(), Title, size, Lit, new Rect2(mid - w / 2, name, w, size * 1.35f)), Dusk, 11);
        Edged(Exact(page, Lang.F("{0} cards  ·  fits today's rule", d.Main.Count), Body, small, Pale, new Rect2(mid - w / 2, name + size * 1.4f, w, small * 1.6f)), Dusk, 8);
    }

    void New()
    {
        if (leaving) return;
        leaving = true;
        Session.ModeDeck = null;   // the builder starts empty
        Transition.Go(this, "res://ui/DeckBuilder.tscn");
    }

    void Next()
    {
        if (current == null) { New(); return; }
        if (leaving) return;
        leaving = true;
        Session.ModeDeck = current.Copy();
        Transition.Go(this, "res://ui/RivalSelect.tscn");
    }
}
