namespace Narrative.Tests;

/// <summary>Random acts in random worlds. Nothing here knows what the acts mean.</summary>
public class PropertyTests
{
    public static IEnumerable<object[]> Seeds => Anything.Seeds(25);

    static (World W, List<Report> Log) Play(int seed, int steps = 240)
    {
        var w = Performance.Build(12, seed); var e = new Engine(w); var r = new Random(seed); var log = new List<Report>();
        w.Facts[90001] = new Fact { Id = 90001, Kind = FactKind.Betrayed, Subject = "c0001", Object = "c0002", Text = "one sold out two", True = seed % 2 == 0, Damaging = .6 };
        for (int i = 0; i < steps; i++) { var x = e.Perform(Anything.Next(w, r)); if (x.Impossible is null) log.Add(x); if (i % 4 == 3) e.EndWeek(); }
        return (w, log);
    }

    [Theory, MemberData(nameof(Seeds))]
    public void WhateverIsBooked_TheWorldStaysInBounds(int seed)
    {
        var (w, log) = Play(seed);
        Assert.True(log.Count > 100);
        foreach (var c in w.Characters.Values)
        {
            Assert.InRange(c.Standing, 0, 100);
            Assert.All(c.Goals, g => { Assert.InRange(g.Frustration, 0, 1); Assert.InRange(g.Progress, 0, 1); });
            Assert.True(c.Memories.Count <= Engine.MostMemories);
            Assert.True(w.Open(c.Id).Count() <= Engine.MostGrievancesEach);
            Assert.True(w.Questions.Count(q => q.Who == c.Id && q.Status == QuestionStatus.Open) <= Engine.MostQuestionsEach);
            foreach (var t in c.Ties.Values)
            {
                foreach (var f in new[] { Feeling.Trust, Feeling.Affection, Feeling.Respect }) Assert.InRange(t[f], -1, 1);
                foreach (var f in new[] { Feeling.Resentment, Feeling.Fear }) Assert.InRange(t[f], 0, 1);
                Assert.True(t.Moments.Count <= Engine.MostMoments);
            }
        }
        Assert.Equal(seed % 2 == 0, w.Facts[90001].True);
        Assert.All(w.Grievances, g => { Assert.NotEqual(g.Holder, g.Against); Assert.NotEmpty(g.Events); });
        // Every open grievance can still say what caused it.
        Assert.All(w.Grievances.Where(g => g.Status == GrievanceStatus.Open), g => Assert.Contains(g.Events, w.Events.ContainsKey));
    }

    [Theory, MemberData(nameof(Seeds))]
    public void EveryChangeOfFeeling_HasAReason_AndEveryoneChanged_KnewOfIt(int seed)
    {
        var (w, log) = Play(seed);
        foreach (var r in log)
            foreach (var t in r.Ties)
            {
                Assert.False(string.IsNullOrWhiteSpace(t.Why));
                Assert.True(w.Knows(t.From, r.Event), $"{t.From} was moved by {r.Summary} without knowing of it: {t.Why}");
            }
    }

    [Theory, MemberData(nameof(Seeds))]
    public void SavingAndLoadingHalfwayThrough_ChangesNothing(int seed)
    {
        var (w, _) = Play(seed, 100); var copy = World.Load(w.Save());
        var (a, b) = (new Engine(w), new Engine(copy)); var (r, s) = (new Random(seed), new Random(seed));
        for (int i = 0; i < 60; i++) { a.Perform(Anything.Next(w, r)); b.Perform(Anything.Next(copy, s)); a.EndWeek(); b.EndWeek(); }
        Assert.Equal(w.Save(), copy.Save());
    }

    [Theory, MemberData(nameof(Seeds))]
    public void SuggestionsAreBookable_Explained_AndNobodyIsNamedWhoCannotAppear(int seed)
    {
        var (w, _) = Play(seed); var e = new Engine(w);
        e.RealInjury("c0003", 10);
        foreach (var s in new Suggestions(w, e).For(10).Where(s => !s.Steady))
        {
            Assert.Null(e.Infeasible(s.Act));
            Assert.Contains(s.Why, r => r.Value > 0);
            Assert.NotEmpty(s.Benefits);
            Assert.True(s.Act.Actor != "c0003" && s.Act.Target != "c0003");
        }
    }

    [Theory, InlineData(3), InlineData(17)]
    public void TheSameSeed_GivesTheSameTwoYears(int seed)
    {
        string Run() { var a = new Autobooker(Acw.Create(), seed); for (int i = 0; i < 104; i++) a.Week(); return a.E.W.Save() + string.Join("\n", a.Log.Select(r => r.Summary)); }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void OrdinaryBooking_StaysOrdinary()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            var a = new Autobooker(Acw.Create(), seed, creative: false);
            for (int i = 0; i < 104; i++) a.Week();
            Assert.DoesNotContain(a.Log, r => r.Event.Readings.Any(x => x.Kind == ReadingKind.Betrayal && x.Strength > .3));
            Assert.True(a.E.W.Grievances.Count(g => g.Status == GrievanceStatus.Open) <= 2);
            Assert.Equal(3, a.E.W.Groups[Acw.Syndicate].Members.Count);
        }
    }
}
