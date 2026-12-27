using static Narrative.Acw;

namespace Narrative.Experiments;

/// <summary>Experiments 7 and 8: what happens when nobody is writing.</summary>
public static class LongRuns
{
    static readonly HashSet<Verb> Friendly = [Verb.Praise, Verb.Criticise, Verb.Help];

    /// <summary>
    /// A year of ordinary business: results, a tag team that works, interviews and small
    /// disagreements. Nothing is authorised from the suggestions.
    /// </summary>
    public static (World W, List<int> Open, List<Report> Log, List<List<Suggestion>> Ideas) Mundane(int seed, int weeks)
    {
        var w = Create(); var a = new Autobooker(w, seed, creative: false); var r = new Random(seed * 7 + 1);
        var open = new List<int>(); var ideas = new List<List<Suggestion>>(); var ids = w.Characters.Keys.ToList();
        for (int i = 0; i < weeks; i++)
        {
            // Two interviews a week, mostly kind, with a grumble now and then.
            for (int k = 0; k < 2; k++)
            {
                string x = ids[r.Next(ids.Count)], y = ids[r.Next(ids.Count)];
                if (x != y) { var rep = a.E.Perform(new Act(r.NextDouble() < .75 ? Verb.Praise : Verb.Criticise, x, y) { Intensity = .7 }, Source.Fixture); a.Log.Add(rep); }
            }
            if (i % 2 == 0) a.Log.Add(a.E.Perform(Scripted.Match(new() { Winners = [Steele, Cole], Losers = [Cross, Vega], Beaten = r.NextDouble() < .5 ? Vega : Cross, Closeness = .6 }), Source.Fixture));
            a.Week();
            if (i % 4 == 0) { var s = new Suggestions(w, a.E); var l = s.For(); s.Shown(l); ideas.Add(l); }
            open.Add(w.Grievances.Count(g => g.Status == GrievanceStatus.Open));
        }
        return (w, open, a.Log, ideas);
    }

    public static void Seven(string dir)
    {
        var o = new Out("Experiment 7: stability");
        const int weeks = 104;
        o.P($"{weeks} weeks of ordinary booking for the ACW eight, with no suggestion ever authorised: three or four matches a week, two interviews (three in four kind, one in four critical), the Syndicate teaming every other week, titles defended every fifth week. Ten seeds.");
        o.Head("Seed", "Events", "Grievances ever opened", "Most open at once", "Open at the end", "Betrayals", "Roles or members changed", "Questions open at the end", "Turning points suggested", "Events kept", "Saved size KB");
        var worst = (Reports: new List<Report>(), W: Create(), N: -1);
        foreach (int seed in Enumerable.Range(1, 10))
        {
            var (w, open, log, ideas) = Mundane(seed, weeks);
            int opened = log.SelectMany(r => r.Grievances.Where(g => g.OpenedWeek == r.Event.Week)).DistinctBy(g => g.Id).Count();
            int betrayals = log.Count(r => r.Event.Readings.Any(x => x.Kind == ReadingKind.Betrayal && x.Strength > .3));
            int roles = w.Groups.Values.Sum(g => 3 - g.Members.Count) + (w.Holding(Vega, Role.Mentor) == Mercer ? 0 : 1) + (w.Holding(Cross, Role.Mentor) == Mercer ? 0 : 1);
            o.Row(seed, log.Count, opened, open.Max(), open[^1], betrayals, roles, w.Questions.Count(q => q.Status == QuestionStatus.Open), ideas.SelectMany(x => x).Count(s => s.Weight == SuggestionWeight.TurningPoint), w.Events.Count, w.Save().Length / 1024);
            if (opened > worst.N) worst = (log, w, opened);
        }
        o.H("Every grievance in the busiest of those worlds");
        foreach (var g in worst.Reports.SelectMany(r => r.Grievances).DistinctBy(g => g.Id).OrderBy(g => g.OpenedWeek)) o.Li($"Week {g.OpenedWeek}: {Phrase.Grievance(worst.W, g)}");
        o.H("Ties after two years, in that world");
        foreach (var (a, b) in new[] { (Vega, Mercer), (Mercer, Vega), (Cole, Steele), (Steele, Cole), (Cole, King), (Cole, Cross), (Wolfe, King) }) o.Li($"{worst.W.Last(a)} on {worst.W.Last(b)}: {Phrase.Regard(worst.W, a, b)}");
        o.Save(dir, "07-stability.md");
    }

    // ── 8 ───────────────────────────────────────────────────────────────────

    public static Autobooker Run(World w, int seed, int weeks) { var a = new Autobooker(w, seed); for (int i = 0; i < weeks; i++) a.Week(); return a; }

    static bool Story(Report r) => r.Event.Source != Source.Fixture && r.Event.Act.Match is null;
    static string Shape(Report r) => $"{r.Event.Act.Verb}{(r.Event.Act.Stance is { } s ? ":" + s : "")}";
    static string Whole(Report r) => $"{Shape(r)}|{r.Event.Act.Actor}|{r.Event.Act.Target}";
    static double Alike(IEnumerable<string> a, IEnumerable<string> b) { var x = a.ToHashSet(); var y = b.ToHashSet(); return x.Count + y.Count == 0 ? 0 : (double)x.Intersect(y).Count() / x.Union(y).Count(); }

    /// <summary>The ACW eight with everybody's personality, values and goals handed to somebody else.</summary>
    public static World Shuffled(int seed)
    {
        var w = Create(); var r = new Random(seed); var cs = w.Characters.Values.ToList();
        var minds = cs.Select(c => (c.Personality, c.Values, c.Goals)).ToList();
        for (int i = minds.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (minds[i], minds[j]) = (minds[j], minds[i]); }
        for (int i = 0; i < cs.Count; i++) { cs[i].Personality = minds[i].Personality; cs[i].Values = minds[i].Values; cs[i].Goals = minds[i].Goals; }
        return w;
    }

    public static void Eight(string dir)
    {
        var o = new Out("Experiment 8: autonomous sandbox");
        const int weeks = 26, seeds = 20;
        o.P($"{weeks} weeks from the ACW starting position with nobody writing. The policy is in `Autobooker.cs`: a random ordinary card, and at most one creative slot a week. {seeds} seeds.");
        var runs = Enumerable.Range(1, seeds).Select(s => (Seed: s, A: Run(Create(), s, weeks))).ToList();

        o.H("Across seeds");
        o.Head("Seed", "Matches", "Authorised suggestions", "Authorised reactions", "Grievances", "Betrayals", "Syndicate at the end", "Vega's mentor", "Champion", "People in any grievance");
        foreach (var (s, a) in runs)
        {
            var w = a.E.W;
            o.Row(s, a.Log.Count(r => r.Event.Act.Match is not null), a.Log.Count(r => r.Event.Source == Source.AuthorisedSuggestion && r.Event.Act.Match is null), a.Log.Count(r => r.Event.Source == Source.AuthorisedReaction && r.Event.Act.Match is null),
                a.Log.SelectMany(r => r.Grievances).DistinctBy(g => g.Id).Count(), a.Log.Count(r => r.Event.Readings.Any(x => x.Kind == ReadingKind.Betrayal && x.Strength > .3)),
                string.Join(", ", w.Groups[Syndicate].Members.Select(w.Last)), string.Join(" and ", w.Characters[Vega].Ties.Where(t => t.Value.Roles.Contains(Role.Protege)).Select(t => w.Last(t.Key)).DefaultIfEmpty("nobody")), w.Last(w.Titles[Acw.World_].Holder),
                w.Grievances.Where(g => g.Status == GrievanceStatus.Open).SelectMany(g => new[] { g.Holder, g.Against }).Distinct().Count());
        }
        double pairwise(Func<Autobooker, IEnumerable<string>> f) { var l = runs.Select(r => f(r.A).ToList()).ToList(); var v = new List<double>(); for (int i = 0; i < l.Count; i++) for (int j = 0; j < i; j++) v.Add(Alike(l[i], l[j])); return v.Average(); }
        o.H("How different are they?");
        o.P("Jaccard similarity between every pair of seeds, averaged. 1 is identical, 0 is nothing in common.");
        o.Head("Compared on", "Similarity");
        o.Row("Exact events (who did what to whom)", pairwise(a => a.Log.Where(Story).Select(Whole)));
        o.Row("Shapes only (what was done, ignoring who)", pairwise(a => a.Log.Where(Story).Select(Shape)));
        o.Row("Two steps in a row between the same two people, ignoring who", pairwise(a => Steps(a)));
        o.Gap();
        o.Head("What was done, all seeds", "Times", "Share");
        var kinds = runs.SelectMany(r => r.A.Log.Where(Story)).GroupBy(Shape).OrderByDescending(g => g.Count()).ToList(); double n = kinds.Sum(g => g.Count());
        foreach (var g in kinds.Take(16)) o.Row(g.Key, g.Count(), (g.Count() / n).ToString("P0"));
        o.Gap();
        o.Head("Most common pair at the centre of it", "Times", "Share");
        foreach (var g in runs.SelectMany(r => r.A.Log.Where(Story)).Where(r => r.Event.Act.Target is not null).GroupBy(r => string.Join(" and ", new[] { r.Event.Act.Actor, r.Event.Act.Target! }.OrderBy(x => x, StringComparer.Ordinal))).OrderByDescending(g => g.Count()).Take(10)) o.Row(g.Key, g.Count(), (g.Count() / n).ToString("P0"));

        o.H("Does it follow the minds or the names?");
        o.P("Everybody's personality, values and goals are dealt out again at random, keeping names, standing and starting ties. If anything were written for a particular person it would still happen to them.");
        var swapped = Enumerable.Range(1, seeds).Select(s => Run(Shuffled(s), s, weeks)).ToList();
        var top = runs.SelectMany(r => r.A.Log.Where(Story)).GroupBy(Whole).OrderByDescending(g => g.Count()).Take(8).ToList();
        o.Head("Common in the original", "Runs out of 20 with it", "Runs out of 20 with it, minds shuffled");
        foreach (var g in top) o.Row(g.Key, runs.Count(r => r.A.Log.Where(Story).Any(x => Whole(x) == g.Key)), swapped.Count(a => a.Log.Where(Story).Any(x => Whole(x) == g.Key)));

        o.H("Two years instead of six months");
        o.P("Does anything ever come to a head? Every lasting change of allegiance in 12 worlds over 104 weeks.");
        o.Head("Seed", "Lasting changes", "Grievances still open");
        Autobooker? left = null;
        foreach (int s in Enumerable.Range(1, 12))
        {
            var a = Run(Create(), s, 104);
            var big = a.Log.Where(r => r.Event.Act.Verb is Verb.LeaveGroup or Verb.Expel or Verb.WithdrawSupport || r.Direct.Any(d => d.Contains(" is now ") || d.Contains("joined"))).ToList();
            if (left is null && big.Any(r => r.Event.Act.Verb == Verb.LeaveGroup)) left = a;
            o.Row(s, string.Join("; ", big.Select(r => $"week {r.Event.Week}: {r.Summary}")) is { Length: > 0 } t ? t : "none", a.E.W.Grievances.Count(g => g.Status == GrievanceStatus.Open));
        }
        if (left is not null)
        {
            var exit = left.Log.First(r => r.Event.Act.Verb == Verb.LeaveGroup); string who = exit.Event.Act.Actor;
            o.H($"How {left.E.W.Name(who)} came to leave");
            o.P("Everything between them and the group before it happened. No rule mentions a faction breaking up.");
            foreach (var r in left.Log.TakeWhile(r => r != exit).Append(exit).Where(r => r.Event.Act.Match is null && (r.Event.Act.Actor == who || r.Event.Act.Target == who) && left.E.W.Groups[Syndicate].Members.Append(who).Any(m => m != who && (m == r.Event.Act.Actor || m == r.Event.Act.Target) || r.Event.Act.Verb == Verb.LeaveGroup)))
            {
                o.Li($"Week {r.Event.Week} `{r.Event.Source}`: {r.Summary}. {r.Coherence}");
                foreach (var t in r.Traces.Where(t => t.Who == who && t.Rule.StartsWith('4') && t.Kind == TraceKind.Inferred)) o.Li($"  - {t.Rule}: {t.Text} ({t.Value:0.00})");
            }
        }

        foreach (var (s, a) in runs.Take(4))
        {
            o.H($"Seed {s}, everything that was not an ordinary match");
            foreach (var r in a.Log.Where(r => r.Event.Source != Source.Fixture || r.Grievances.Count > 0 || r.Opened.Count > 0))
                o.Li($"Week {r.Event.Week} `{r.Event.Source}` {r.Summary}. {string.Join(", ", r.Event.Readings.Where(x => r.Event.Act.Match is null).Take(2).Select(x => x.Kind))}{(r.Grievances.FirstOrDefault(g => g.Status == GrievanceStatus.Open) is { } g ? $" → {Phrase.Grievance(a.E.W, g)}" : "")}");
            foreach (var (week, t) in a.World_) o.Li($"Week {week} `World` {t}");
        }
        o.Save(dir, "08-autonomous-sandbox.md");
    }

    /// <summary>A quick look at what changed over a long run, for tuning.</summary>
    public static void Tally(int weeks)
    {
        foreach (int s in Enumerable.Range(1, 12))
        {
            var a = Run(Create(), s, weeks); var w = a.E.W;
            var big = a.Log.Where(r => r.Event.Act.Verb is Verb.LeaveGroup or Verb.Expel or Verb.WithdrawSupport or Verb.Recruit || r.Event.Act.Stance is Stance.Accept && r.Direct.Any(d => d.Contains("now") || d.Contains("joined"))).Select(r => $"w{r.Event.Week} {r.Summary}");
            Console.WriteLine($"{s}: open {w.Grievances.Count(g => g.Status == GrievanceStatus.Open)} synd [{string.Join(",", w.Groups[Syndicate].Members)}] events {w.Events.Count} | {string.Join("; ", big)}");
            Console.WriteLine($"     Cole on King {Phrase.Regard(w, Cole, King)} strain {w.Tie(Cole, King).Strain:0.00} | King on Cole {Phrase.Regard(w, King, Cole)}");
        }
    }

    static IEnumerable<string> Steps(Autobooker a)
    {
        foreach (var g in a.Log.Where(Story).Where(r => r.Event.Act.Target is not null).GroupBy(r => string.CompareOrdinal(r.Event.Act.Actor, r.Event.Act.Target) < 0 ? (r.Event.Act.Actor, r.Event.Act.Target) : (r.Event.Act.Target!, r.Event.Act.Actor)))
        { var l = g.Select(Shape).ToList(); for (int i = 1; i < l.Count; i++) yield return l[i - 1] + ">" + l[i]; }
    }
}
