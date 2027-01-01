using PoC.Engine;

namespace PoC.Check;

/// `sweep [duels per deck] [spec]`: every CPU deck (PoC originals, rival ladders, tournament duelists) plays CPU-vs-CPU
/// against other CPU decks. After every decision the board is checked for rule breaks (a card in two places, too many
/// zones, a Fusion in the hand, a "cannot be Normal Summoned" monster Normal Summoned, LP at 0 with the duel going on,
/// a prompt nobody can answer). Crashes are printed with their stack (League.Rivals swallows them). Ends with the
/// deck cards whose script never ran. Rules-level smoke: whether an effect does what its text says is the card lab's job.
static class Sweep
{
    public static int Run(int perDeck, string spec)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        new Ai(0, 0);
        var keys = db.DeckNames().Concat(db.RemasteredDeckNames())
            .Where(k => Environment.GetEnvironmentVariable("SWEEP") is not { } f || k.Contains(f)).Distinct().ToList();
        var all = db.DeckNames().Concat(db.RemasteredDeckNames()).Distinct().ToList();
        var deckCards = new HashSet<string>();
        foreach (var k in keys) { var (m, x) = db.Deck(k); foreach (var i in m.Concat(x)) deckCards.Add(db.Get(i).Name); }
        lock (Scripts.Hits) Scripts.Hits.Clear();
        var problems = new Dictionary<string, (int n, string first)>();
        int crashes = 0, stalls = 0, done = 0;
        void Note(string kind, string detail)
        {
            lock (problems) problems[kind] = problems.TryGetValue(kind, out var v) ? (v.n + 1, v.first) : (1, detail);
        }
        Ai.SimError = e => { if (e is TimeoutException or OperationCanceledException) return; var b = e.GetBaseException(); Note("CRASH in a CPU simulation: " + b.Message, string.Join(" / ", (b.StackTrace ?? "").Split('\n').Take(6).Select(l => l.Trim()))); };
        Parallel.For(0, keys.Count * perDeck, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, job =>
        {
            int k = job / perDeck, i = job % perDeck;
            var rng = new Rng((ulong)(job * 7907 + 3));
            string other = all[(int)(rng.Next() % (ulong)all.Count)];
            var (m0, x0) = db.Deck(keys[k]); var (m1, x1) = db.Deck(other);
            var setup = new DuelSetup { Seed = rng.Next(), FirstPlayer = i % 2 };
            setup.Main[0].AddRange(m0); setup.Extra[0].AddRange(x0);
            setup.Main[1].AddRange(m1); setup.Extra[1].AddRange(x1);
            string tag = $"{keys[k]} vs {other} seed {setup.Seed}";
            Duel? d = null; int step = 0;
            try
            {
                d = new Duel(setup);
                var dd = d;
                d.OnEvent += e =>
                {
                    if (e.Kind != EvKind.Summoned || e.Card is not { } c) return;
                    var kind = (SummonKind)e.Arg;
                    if (kind is not (SummonKind.Normal or SummonKind.Tribute or SummonKind.Set)) return;
                    var s = Scripts.Get(c.Data);
                    if (c.Data.IsFusion || c.Data.IsRitual || s?.NoNormalSummon == true || s?.MustFusion == true)
                        Note($"Normal Summoned a monster that can't be: {c.Name}", tag);
                };
                if (Environment.GetEnvironmentVariable("SWEEP_TRACE") is { } tr && setup.Seed.ToString() == tr)
                    d.OnEvent += e => Console.WriteLine($"  t{dd.Turn} {dd.Phase} {e.Kind} {e.Card} by {e.Other} arg {e.Arg} P{e.Player} from {e.From}");
                var ais = new[] { League.MakeAi(spec, 0, rng.Next()), League.MakeAi(spec, 1, rng.Next()) };
                int deadSince = -1;
                for (; !d.Over && step < 5000; step++)
                {
                    var p = d.Pending!;
                    if (p.Options.Count < p.Min && !p.CancelOk) { Note("prompt with too few options: " + p.Text, tag); break; }
                    d.Submit(ais[p.Player].Decide(d));
                    Check(d, tag, Note);
                    bool dead = d.Players.Any(pl => pl.Lp <= 0) && !d.Over;
                    if (dead && deadSince < 0) deadSince = step; else if (!dead) deadSince = -1;
                    if (deadSince >= 0 && step - deadSince > 60) { Note("LP at 0 and the duel goes on", tag + $" turn {d.Turn}"); break; }
                }
                if (!d.Over && step >= 5000) { Interlocked.Increment(ref stalls); Note("stalled (5000 decisions)", tag + $" turn {d.Turn} {d.Pending}"); }
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref crashes);
                var b = e.GetBaseException();
                Note("CRASH " + b.Message, $"{tag} step {step} turn {d?.Turn}\n      " + string.Join("\n      ", (b.StackTrace ?? "").Split('\n').Take(6).Select(l => l.Trim())));
            }
            int n = Interlocked.Increment(ref done);
            if (n % 200 == 0) Console.Error.WriteLine($"  {n}/{keys.Count * perDeck}");
        });
        foreach (var (kind, (n, first)) in problems.OrderByDescending(p => p.Value.n))
            Console.WriteLine($"{n,5}x {kind}\n      first: {first}");
        var never = deckCards.Where(nm => db.ByName.TryGetValue(nm, out var l) && Scripts.Get(l[0]) is { } sc
                && (sc.Run != null || sc.On != null || sc.Proc != null || sc.IgnRun != null || sc.GraveFx != null || sc.Fx.Count > 0)
                && Scripts.Hits.GetValueOrDefault(sc.Name) == 0).OrderBy(x => x).ToList();
        Console.WriteLine($"sweep: {keys.Count} decks x {perDeck}, crashes {crashes}, stalls {stalls}, problem kinds {problems.Count}");
        Console.WriteLine($"deck cards whose script never ran ({never.Count}): {string.Join(", ", never)}");
        return crashes == 0 && problems.Count == 0 ? 0 : 1;
    }

    internal static void Check(Duel d, string tag, Action<string, string> note)
    {
        var seen = new Dictionary<Card, string>();
        foreach (var pl in d.Players)
        {
            void At(IEnumerable<Card?> list, Loc loc, string where)
            {
                foreach (var c in list)
                {
                    if (c == null) continue;
                    if (seen.TryGetValue(c, out var w)) note($"card in two places ({w} + {where})", $"{tag} turn {d.Turn}: {c}");
                    seen[c] = where;
                    if (c.Loc != loc) note($"card Loc {c.Loc} but listed in {where}", $"{tag} turn {d.Turn}: {c}");
                }
            }
            At(pl.Deck, Loc.Deck, "Deck"); At(pl.Hand, Loc.Hand, "Hand"); At(pl.Monsters, Loc.Monster, "Monster zone");
            At(pl.Spells, Loc.Spell, "S/T zone"); At(new[] { pl.FieldZone }, Loc.Field, "Field zone");
            At(pl.Grave, Loc.Grave, "GY"); At(pl.Banished, Loc.Banished, "Banished"); At(pl.Extra, Loc.Extra, "Fusion Deck");
            foreach (var c in pl.Hand.Concat(pl.Deck))
                if (c.Data.IsFusion && !c.IsToken) note("Fusion Monster in Hand/Deck", $"{tag} turn {d.Turn}: {c}");
            foreach (var c in pl.MonstersOnField)
                if (!c.Data.IsMonster && c.AsMonster == null && c.Var("hat") == 0) note("non-monster in a Monster zone", $"{tag} turn {d.Turn}: {c}");
            foreach (var c in pl.MonstersOnField.Concat(pl.SpellsOnField))
                if (c.Controller != pl.Index) note("card's Controller differs from the side it sits on", $"{tag} turn {d.Turn}: {c}");
            if (pl.Hand.Count > 40) note("hand over 40 cards", tag);
        }
        foreach (var c in d.Cards)
            if (!c.IsToken && c.Loc != Loc.None && !seen.ContainsKey(c)) note($"card at {c.Loc} but in no list", $"{tag} turn {d.Turn}: {c}");
    }

    /// `summons [filter]`: every Main Deck monster, alone in hand with 3 Tributes on the field and Monster Reborn ready:
    /// does the engine offer Normal Summon / Set, and allow a revive from the GY, exactly when the card text allows it?
    /// (The Toons' "cannot be Normal Summoned without Toon World" sat in a hook that never ran from the hand.)
    public static int Summons(string filter)
    {
        var db = CardDb.Shared;
        Scripts.Get(db.Named("Pot of Greed"));
        int bad = 0, n = 0;
        foreach (var d in db.ByIdx.Values.Where(c => c.IsMonster && !c.IsFusion && c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).GroupBy(c => c.Name).Select(g => g.First()).OrderBy(c => c.Name))
        {
            n++;
            var notes = SummonNotes(d);
            if (notes == null) { bad++; continue; }
            if (notes.Count == 0) continue;
            bad++;
            Console.WriteLine($"{d.Name} (Lv{d.Level}{(d.Modern ? "" : ", PoC")}): {string.Join("; ", notes)}");
        }
        Console.WriteLine($"summons: {n} monsters, {bad} to look at");
        return 0;
    }

    /// What looks wrong with a monster's Normal Summon / Set / revive against its text (empty = fine, null = crashed).
    public static List<string>? SummonNotes(CardData d)
    {
        var db = CardDb.Shared;
        string text = System.Text.RegularExpressions.Regex.Replace(d.Desc.ToLowerInvariant(), @"\s+", " ");
        bool noNs = text.Contains("cannot be normal summoned") || text.Contains("cannot be normal summon") || d.IsRitual
            || text.Contains("must be special summoned") || text.Contains("must first be special summoned") || text.Contains("can only be special summoned")
            || text.Contains("cannot be summoned") || (text.Contains("special summon this card") && text.Contains("cannot be normal"));
        bool noRevive = text.Contains("cannot be special summoned") && !text.Contains("cannot be special summoned except") && !text.Contains("cannot be special summoned from the graveyard except")
            || text.Contains("must be special summoned") && !text.Contains("must be special summoned (from your hand)") && !text.Contains("properly")
            || text.Contains("cannot be special summoned from the graveyard") || text.Contains("can only be special summoned")
            || text.Contains("must first be special summoned") || text.Contains("cannot be special summoned except") || (d.IsRitual && !text.Contains("properly"));
        // Another card's effect from the hand: judged on the official text, not on the wording the engine's rule reads (2026-12-24:
        // Perfectly Ultimate Great Moth's PoC text is worded its own way, Pinch Hopper brought it).
        string tcg = System.Text.RegularExpressions.Regex.Replace((d.TcgDesc ?? d.Desc).ToLowerInvariant(), @"\s+", " ");
        bool noEffect = new[] { "must first be special summoned", "must be special summoned", "can only be special summoned", "cannot be special summoned except", "must be ritual summoned", "can only be ritual summoned" }.Any(tcg.Contains)
            && !tcg.Contains("special summoned by a card effect");
        noRevive |= noEffect && !d.Modern;   // PoC cards: the PoC text words it loosely
        bool okNs, okSet, okRevive, okEffect;
        try
        {
            var s = new DuelSetup { Seed = 11, Classic = false, Shuffle = false };
            var elf = db.Named("Mystical Elf").Idx;
            s.Main[0].AddRange(new[] { d.Idx, d.Idx }.Concat(Enumerable.Repeat(elf, 38)));
            s.Main[1].AddRange(Enumerable.Repeat(elf, 40));
            var x = new Duel(s);
            var me = x.P(0);
            foreach (var f in me.Hand.Where(c => c.Data.Idx == elf).Take(3).ToList()) { x.Place(f, 0, Loc.Monster); f.FaceUp = true; }
            var card = me.Hand.First(c => c.Data.Idx == d.Idx);
            var opts = x.MainOptions(0, true);
            okNs = opts.Any(o => o.Card == card && o.Act == Act.Summon);
            if (Environment.GetEnvironmentVariable("SUMMONS_DEBUG") == "1") Console.WriteLine($"  {x.Pending} | hand {string.Join(",", me.Hand)} | opts {string.Join(" | ", opts)}");
            okSet = opts.Any(o => o.Card == card && o.Act == Act.Set);
            okEffect = x.CanSpecialSummon(card, 0, SummonKind.Special, by: me.Deck.First(c => c.Data.Idx == elf));
            var gy = me.Hand.Last(c => c.Data.Idx == d.Idx);
            me.Hand.Remove(gy); me.Grave.Add(gy); gy.Loc = Loc.Grave;
            var reborn = me.Deck.First(); // any card of ours as the source; Monster Reborn has no summon condition of its own
            okRevive = x.CanSpecialSummon(gy, 0, SummonKind.Special, by: x.Cards.FirstOrDefault(c => c.Name == "Monster Reborn") ?? reborn);
        }
        catch (Exception e) { Console.WriteLine($"CRASH {d.Name}: {e.GetBaseException().Message}"); return null; }
        var notes = new List<string>();
        if (okNs == noNs) notes.Add(okNs ? "Normal Summon offered, text forbids it?" : "no Normal Summon, text allows it?");
        if (okSet && noNs) notes.Add("Set offered, text forbids it?");
        if (okEffect && noEffect) notes.Add("any effect may Special Summon it from the hand, text forbids it?");
        if (okRevive == noRevive) notes.Add(okRevive ? "revive allowed, text forbids it?" : "revive refused, text allows it?");
        return notes;
    }
}
