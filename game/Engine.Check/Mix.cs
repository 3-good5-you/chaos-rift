using PoC.Engine;

namespace PoC.Check;

/// `mix [duels] [first]`: 3.0 cards in combination (2026-12-23). Random Decks of five random expansion cards, the cards they
/// name or belong with, cards that change the rules for everybody, and a few staples, played by fast random players. After
/// every decision: board integrity (Sweep.Check), nothing stuck on the field, no lost card. `first` = the seed to start at.
static class Mix
{
    static readonly string[] Rules = { "Necrovalley", "Macro Cosmos", "Dimensional Fissure", "Skill Drain", "Royal Decree", "Imperial Order", "Deck Lockdown", "Jinzo", "Horus the Black Flame Dragon LV6", "Elemental HERO Wildheart",
        "Pole Position", "Vanity's Ruler", "Mask of Restrict", "Gravity Bind", "Swords of Revealing Light", "Light and Darkness Dragon", "Prime Material Dragon", "Banisher of the Radiance", "Transmigration Break", "Samsara", "The End of Anubis",
        "Kaiser Colosseum", "Spatial Collapse", "Non-Spellcasting Area", "Grave Protector", "Degenerate Circuit", "Field Barrier", "Clear World" };
    static readonly string[] Staples = { "Monster Reborn", "Book of Moon", "Change of Heart", "Creature Swap", "Mystical Space Typhoon", "Heavy Storm", "Dark Hole", "Call Of The Haunted", "Polymerization", "Compulsory Evacuation Device", "Raigeki Break", "Magic Jammer", "Scapegoat", "Graceful Charity" };

    public static int Run(int duels, int first)
    {
        var db = CardDb.Shared;
        var mine = db.ByIdx.Values.Where(d => d.Idx is >= 6000 and <= 7030 && !d.IsNormalMonster && Scripts.IsWired(d)).GroupBy(d => d.Name).Select(g => g.First()).OrderBy(d => d.Name).ToList();
        var fusions = db.ByIdx.Values.Where(d => d.IsFusion).OrderBy(d => d.Idx).ToList();
        var fill = db.ByIdx.Values.Where(c => c.IsNormalMonster && c.Level <= 4 && c.Atk > 0 && !c.Modern).OrderBy(c => c.Idx).ToList();
        foreach (var n in Rules.Concat(Staples)) if (!db.ByName.ContainsKey(n)) Console.WriteLine("  no such card: " + n);
        Scripts.Get(db.Named("Pot of Greed")); foreach (var d in mine) Audit.Support(d);   // shared tables, before going parallel
        var problems = new Dictionary<string, (int n, string first)>(); int over = 0, crashes = 0; long steps = 0;
        void Note(string kind, string at) { lock (problems) problems[kind] = problems.TryGetValue(kind, out var v) ? (v.n + 1, v.first) : (1, at); }
        Parallel.For(first, first + duels, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            var rng = new Rng((ulong)i * 7919 + 17); var s = new DuelSetup { Seed = rng.Next(), FirstPlayer = i % 2, Classic = false };
            for (int p = 0; p < 2; p++)
            {
                var main = new List<int>(); var extra = new List<int>();
                for (int k = 0; k < 5; k++)
                {
                    var d = mine[rng.Int(mine.Count)];
                    (d.IsFusion ? extra : main).Add(d.Idx); if (!d.IsFusion) main.Add(d.Idx);
                    foreach (var r in Audit.Support(d).OrderBy(_ => rng.Next()).Take(3)) main.Add(r.Idx);
                    extra.AddRange(fusions.Where(f => f.Desc.Contains('"' + d.Name + '"')).Take(2).Select(f => f.Idx));
                }
                for (int k = 0; k < 4; k++) main.Add(db.Named(Rules[rng.Int(Rules.Length)]).Idx);
                for (int k = 0; k < 6; k++) main.Add(db.Named(Staples[rng.Int(Staples.Length)]).Idx);
                while (main.Count < 40) main.Add(fill[rng.Int(fill.Count)].Idx);
                s.Main[p].AddRange(main); s.Extra[p].AddRange(extra);
            }
            Duel? x = null; int step = 0; var last = new Queue<string>(); string tag = $"duel {i}";
            string Tail() => $"{tag} turn {x?.Turn} step {step}: " + string.Join(" > ", last);
            try
            {
                x = new Duel(s); var bot = new Rng((ulong)i * 31 + 5);
                x.OnEvent += e => { if (e.Kind is EvKind.Activated or EvKind.Summoned or EvKind.Destroyed or EvKind.ControlChanged or EvKind.Banished or EvKind.Equipped) { last.Enqueue($"{e.Kind} {e.Link?.Card ?? e.Card}"); if (last.Count > 8) last.Dequeue(); } };
                for (; !x.Over && step < 3000; step++)
                {
                    var p = x.Pending!;
                    if (p.Options.Count < p.Min && !p.CancelOk) { Note("prompt with too few options: " + p.Text, Tail()); break; }
                    x.Submit(Bots.Decide(x, bot));
                    Sweep.Check(x, tag, (what, at) => Note(what, at + " | " + Tail()));
                    if (x.Over || x.Pending is not { Kind: Ask.Main } || x.Chain.Count > 0) continue;
                    foreach (var c in x.FieldCards)
                    {
                        if (c.FaceUp && c.Loc == Loc.Spell && c.Data.IsMonster && c.EquippedTo == null && c.Var("asspell") == 0) Note($"monster stuck in the S/T zone: {c.Name}", Tail());
                        if (c.FaceUp && c.Loc == Loc.Spell && !c.Data.IsMonster && c.EquippedTo == null && c.Var("stay") == 0 && !c.Data.Is("Continuous") && !c.Data.Is("Field")) Note($"stuck face-up: {c.Name}", Tail());
                        if (c.EquippedTo is { } m && (m.Loc != Loc.Monster || !m.FaceUp)) Note($"equipped to a card that is gone or face-down: {c.Name}", Tail());
                        if (c.Loc == Loc.Monster && (x.Atk(c) < 0 || x.Def(c) < 0)) Note($"negative ATK/DEF: {c.Name}", Tail());
                    }
                }
                if (x.Over) Interlocked.Increment(ref over); else if (step >= 3000) Note("not over after 3000 decisions", Tail());
                Interlocked.Add(ref steps, step);
                if (i % 20 == 0 && x.Replay().StateHash() != x.StateHash()) Note("replays to a different state", tag);
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref crashes); var b = e.GetBaseException();
                Note("CRASH " + b.Message + " @ " + (b.StackTrace ?? "").Split('\n').FirstOrDefault(l => l.Contains("PoC."))?.Trim(), Tail());
            }
        });
        foreach (var (kind, (n, at)) in problems.OrderByDescending(p => p.Value.n)) Console.WriteLine($"{n,5}x {kind}\n      first: {at}");
        int ran = mine.Count(d => Scripts.Hits.GetValueOrDefault(d.Name) > 0);
        Console.WriteLine($"mix: {duels} duels from {first}, {over} finished, {steps} decisions, crashes {crashes}, problem kinds {problems.Count}; {ran}/{mine.Count} expansion cards ran");
        return problems.Count == 0 ? 0 : 1;
    }
}
