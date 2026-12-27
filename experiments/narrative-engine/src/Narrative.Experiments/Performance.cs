using System.Diagnostics;

namespace Narrative.Experiments;

/// <summary>Synthetic worlds of growing size. Many promotions of forty, each with its own few ties.</summary>
public static class Performance
{
    const int PerPromotion = 40;

    public static World Build(int n, int seed)
    {
        var w = new World(); var r = new Random(seed);
        GoalKind[] kinds = [GoalKind.CompetitiveSuccess, GoalKind.Recognition, GoalKind.Independence, GoalKind.Acceptance, GoalKind.Influence, GoalKind.DefeatElite, GoalKind.GuideOthers, GoalKind.Legacy, GoalKind.KeepAlliances, GoalKind.WinTitle];
        for (int i = 0; i < n; i++)
            w.Add(new Character
            {
                Id = $"c{i:0000}", Name = $"Person {i}", Age = r.Next(20, 45), Standing = r.Next(25, 90), Promotion = $"p{i / PerPromotion}", Alignment = (Alignment)r.Next(3),
                Personality = Enum.GetValues<Trait>().ToDictionary(t => t, _ => .15 + .7 * r.NextDouble()), Values = Enum.GetValues<Value>().ToDictionary(t => t, _ => .15 + .7 * r.NextDouble()),
                Goals = kinds.OrderBy(_ => r.Next()).Take(3).Select((k, j) => new Goal { Kind = k, Importance = .85 - .15 * j }).ToList()
            });
        Role[] roles = [Role.Friend, Role.Ally, Role.Partner, Role.Mentor, Role.Rival, Role.Family];
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 2; k++)
            {
                int p = i / PerPromotion * PerPromotion, j = p + r.Next(Math.Min(PerPromotion, n - p));
                if (j != i) Ties.Of(w, $"c{i:0000}", roles[r.Next(roles.Length)], $"c{j:0000}");
            }
        for (int p = 0; p * PerPromotion < n; p++)
        {
            var ids = w.Characters.Values.Where(c => c.Promotion == $"p{p}").Select(c => c.Id).ToList();
            w.Titles[$"t{p}"] = new Championship { Id = $"t{p}", Name = $"Title {p}", Prestige = .8, Holder = ids[0] };
            for (int g = 0; g < Math.Max(1, ids.Count / 14); g++) { var m = ids.OrderBy(_ => r.Next()).Take(3).ToList(); w.Add(new Group { Id = $"g{p}-{g}", Name = $"Group {p}-{g}", Leader = m[0], Members = m }); }
        }
        return w;
    }

    sealed record Figures(int N, int Weeks, double EventUs, double EventUsWorst, double WeekMs, double SuggestMs, double Candidates, double TiesPerEvent, double HistoryPerSuggest, int Events, int Forgotten, int TiesStored, int Grievances, int Questions, double Kb, double AllocKb);

    static Figures Measure(int n, int weeks)
    {
        var w = Build(n, 5); var e = new Engine(w); var r = new Random(9); var s = new Suggestions(w, e);
        var byPromo = w.Characters.Values.GroupBy(c => c.Promotion).Select(g => (g.Key, Ids: g.Select(c => c.Id).ToList())).ToList();
        var times = new List<double>(); double week = 0, suggest = 0; int asked = 0; long ties = 0, history = 0, candidates = 0; long alloc = 0;
        Verb[] talk = [Verb.Praise, Verb.Criticise, Verb.Insult, Verb.Challenge, Verb.Help, Verb.Attack, Verb.OfferAlliance];
        for (int k = 0; k < weeks; k++)
        {
            bool timed = k >= weeks - 13;       // the last quarter, once history has built up and the code is warm
            foreach (var (promo, ids) in byPromo)
            {
                for (int m = 0; m < Math.Clamp(ids.Count / 6, 2, 7); m++)
                {
                    string a = ids[r.Next(ids.Count)], b = ids[r.Next(ids.Count)]; if (a == b) continue;
                    var act = m % 3 == 2 ? new Act(talk[r.Next(talk.Length)], a, b)
                        : new Act(Verb.Compete, a, b) { Match = new() { Winners = [a], Losers = [b], Closeness = r.NextDouble(), Finish = r.NextDouble() < .1 ? Finish.Cheated : Finish.Clean } };
                    w.Meter.Reset(); long before = GC.GetAllocatedBytesForCurrentThread(); long t = Stopwatch.GetTimestamp();
                    e.Perform(act);
                    if (timed) { times.Add(Stopwatch.GetElapsedTime(t).TotalMicroseconds); ties += w.Meter.Ties; alloc += GC.GetAllocatedBytesForCurrentThread() - before; }
                }
                if (timed && promo == "p0")
                {
                    w.Meter.Reset(); long t = Stopwatch.GetTimestamp();
                    s.Shown(s.For(6, promo)); suggest += Stopwatch.GetElapsedTime(t).TotalMilliseconds; asked++; candidates += w.Meter.Candidates; history += w.Meter.Events;
                }
            }
            long t2 = Stopwatch.GetTimestamp(); e.EndWeek(); if (timed) week += Stopwatch.GetElapsedTime(t2).TotalMilliseconds;
        }
        times.Sort(); int q = Math.Max(1, times.Count);
        return new(n, weeks, times[times.Count / 2], times[(int)(times.Count * .99)], week / 13, suggest / asked, candidates / (double)asked, ties / (double)q, history / (double)asked, w.Events.Count, w.Forgotten,
            w.Characters.Values.Sum(c => c.Ties.Count), w.Grievances.Count(g => g.Status == GrievanceStatus.Open), w.Questions.Count(x => x.Status == QuestionStatus.Open), w.Save().Length / 1024.0, alloc / 1024.0 / q);
    }

    public static void Run(string dir)
    {
        Measure(100, 26);       // warm up
        var o = new Out("Performance");
        o.P($"Desktop .NET, not a browser. {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical cores, single threaded, one run. Times are the median over the last 13 weeks of each run.");
        o.P("Synthetic worlds: promotions of 40, about four tie-creating links each, up to seven bookings a week in each promotion (one in three is an angle rather than a match, which is far more hostile than real booking).");
        void Table(IEnumerable<Figures> all)
        {
            o.Head("Characters", "Weeks", "One event, µs", "Slowest 1%, µs", "Ideas for one promotion, ms", "Ideas considered", "Ties read per event", "Past events read per idea list", "End of week, ms", "Allocated per event, KB");
            var l = all.ToList();
            foreach (var f in l) o.Row(f.N, f.Weeks, f.EventUs.ToString("0"), f.EventUsWorst.ToString("0"), f.SuggestMs.ToString("0.0"), f.Candidates.ToString("0"), f.TiesPerEvent.ToString("0"), f.HistoryPerSuggest.ToString("0"), f.WeekMs.ToString("0.0"), f.AllocKb.ToString("0"));
            o.Gap();
            o.Head("Characters", "Weeks", "Events kept", "Events let go", "Ties stored", "Ties each", "Open grievances", "Open questions", "Saved size, KB", "KB per character");
            foreach (var f in l) o.Row(f.N, f.Weeks, f.Events, f.Forgotten, f.TiesStored, ((double)f.TiesStored / f.N).ToString("0.0"), f.Grievances, f.Questions, f.Kb.ToString("0"), (f.Kb / f.N).ToString("0.0"));
            o.Gap();
        }
        o.H("Growing the world"); Table(new[] { 8, 100, 500, 2000 }.Select(n => Measure(n, 52)));
        o.H("Growing the history"); o.P("The same 100 characters, for longer."); Table(new[] { 52, 260, 520, 1040 }.Select(k => Measure(100, k)));
        o.Save(dir, "09-performance.md");
    }
}
