using static Narrative.Tests.Small;

namespace Narrative.Tests;

/// <summary>One thing changed at a time. Each test asks whether the change moves the right number the right way.</summary>
public class CounterfactualTests
{
    static Report Turn(Action<World>? set = null, Func<Act, Act>? how = null) =>
        World(w => { Ties.Of(w, A, Role.Friend, B); set?.Invoke(w); }).Perform((how ?? (x => x))(new Act(Verb.Attack, A, B)));

    [Fact]
    public void Relationship_TheCloserTheyWere_TheWorseItIs()
    {
        double At(double k) => World(w => { Ties.Set(w, B, A, .8 * k, .8 * k, .5 * k, depth: k); Ties.Set(w, A, B, .8 * k, .8 * k, .5 * k, depth: k); }).Perform(new Act(Verb.Attack, A, B)).Reads(ReadingKind.Betrayal);
        Assert.True(At(0) < At(.5) && At(.5) < At(1));
    }

    [Fact]
    public void Visibility_OnlyTheCrowdsShareChanges()
    {
        var seen = Turn(); var hidden = Turn(how: a => a with { Visibility = Visibility.Private });
        Assert.True(seen.Crowd.StoryFans > 0);
        Assert.Equal(0, hidden.Crowd.StoryFans);
        Assert.Equal(seen.Reads(ReadingKind.Betrayal), hidden.Reads(ReadingKind.Betrayal), 3);
    }

    [Fact]
    public void Promise_BreakingYourWordMakesTheSameActWorse()
    {
        double Trust(bool promised)
        {
            var e = World(w => Ties.Of(w, A, Role.Friend, B));
            if (promised) e.Perform(new Act(Verb.Promise, A, B) { Asks = Verb.Attack, AsksTarget = C, Never = true });
            e.Perform(new Act(Verb.Attack, A, C));
            return e.W.TieIf(B, A)![Feeling.Trust];
        }
        Assert.True(Trust(true) < Trust(false) - .1);
    }

    [Fact]
    public void Finish_BeingRobbedIsWorseThanBeingBeaten()
    {
        double Resents(Finish f) { var e = World(); e.Perform(Match(A, B, f)); return e.W.TieIf(B, A)![Feeling.Resentment]; }
        Assert.True(Resents(Finish.Cheated) > Resents(Finish.Exploited));
        Assert.True(Resents(Finish.Exploited) > Resents(Finish.Clean));
    }

    [Fact]
    public void Voluntary_BeingToldToIsAnExcuse()
    {
        var e = World(w => w.Add(new Group { Id = "g", Name = "Group", Leader = D, Members = [D, A] }));
        var order = e.Perform(new Act(Verb.Order, D, A) { Asks = Verb.Attack, AsksTarget = B });
        var told = e.Perform(new Act(Verb.Attack, A, B) { InResponseTo = order.Event.Id });
        Assert.True(told.Reads(ReadingKind.Obedience) > 0);
        Assert.Equal(0, World().Perform(new Act(Verb.Attack, A, B)).Reads(ReadingKind.Obedience));
    }

    [Fact]
    public void Values_ALoyalPersonIsHarderToPullAway()
    {
        double Yes(double loyal) => World(w => { w.Characters[B].Values[Value.Loyalty] = loyal; Ties.Of(w, C, Role.Mentor, B); w.Characters[A].Standing = 80; }).Perform(new Act(Verb.OfferMentorship, A, B)).Reactions[0].Chance(Stance.Accept);
        Assert.True(Yes(.1) > Yes(.9));
    }

    [Fact]
    public void Knowledge_NobodyReactsToWhatTheyWereNeverTold()
    {
        double Resents(bool told)
        {
            var e = World(w => { Ties.Of(w, A, Role.Friend, B); w.Facts[900] = new Fact { Id = 900, Kind = FactKind.Betrayed, Subject = A, Object = B, Text = "Avery sold Blake out", True = true, Damaging = .7 }; });
            if (told) e.Perform(new Act(Verb.Reveal, C, B) { FactId = 900 });
            return e.W.TieIf(B, A)![Feeling.Resentment];
        }
        Assert.Equal(0, Resents(false));
        Assert.True(Resents(true) > .1);
    }

    [Fact]
    public void Order_TheSameActsInAnotherOrderMeanSomethingElse()
    {
        // Defended then attacked is a turn. Attacked then defended is somebody making up for it.
        Report Last(params Act[] acts) { var e = World(w => Ties.Set(w, B, A, .2, .1)); Report r = null!; foreach (var a in acts) r = e.Perform(a); return r; }
        Act hit = new(Verb.Attack, A, B), save = new(Verb.Protect, A, B) { About = C };
        double after = Last(save, hit).Reads(ReadingKind.Betrayal), alone = Last(hit).Reads(ReadingKind.Betrayal);
        Assert.True(after >= alone);
        Assert.NotEqual(Last(hit, save).Event.Significance, Last(save).Event.Significance);
    }
}
