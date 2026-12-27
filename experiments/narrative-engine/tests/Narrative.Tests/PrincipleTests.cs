using static Narrative.Tests.Small;

namespace Narrative.Tests;

/// <summary>The rules any world must obey. Nobody from the test roster appears here.</summary>
public class PrincipleTests
{
    static Fact Secret(World w, bool isTrue = false, FactKind kind = FactKind.Betrayed) =>
        w.Facts[900] = new Fact { Id = 900, Kind = kind, Subject = A, Object = B, Text = "Avery sold Blake out", True = isTrue, Damaging = .7 };

    // ── Knowledge ───────────────────────────────────────────────────────────

    [Fact]
    public void WhatHappensInPrivate_TellsNobodyElseAnything()
    {
        var e = World(w => { Ties.Of(w, B, Role.Friend, C); Secret(w); });
        string before = System.Text.Json.JsonSerializer.Serialize(e.W.Characters[C]);
        var r = e.Perform(new Act(Verb.Attack, A, B) { Visibility = Visibility.Private });
        e.Perform(new Act(Verb.Claim, A, B) { FactId = 900, Visibility = Visibility.Private });
        Assert.Null(e.W.BeliefOf(C, 900));
        Assert.Null(e.W.BeliefOf(Narrative.World.Audience, 900));
        Assert.False(r.Crowd.Saw);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(e.W.Characters[C]));
        Assert.DoesNotContain(r.Reactions, x => x.Who == C);
    }

    [Fact]
    public void TheSameThingInPublic_DoesReachThem()
    {
        var e = World(w => Ties.Of(w, B, Role.Friend, C));
        e.Perform(new Act(Verb.Attack, A, B));
        Assert.True(e.W.TieIf(C, A)![Feeling.Resentment] > 0);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void SayingSomething_NeverMakesItTrueOrFalse(bool truth)
    {
        var e = World(w => Secret(w, truth));
        foreach (var v in new[] { Verb.Claim, Verb.Accuse, Verb.Reveal, Verb.Hint })
            foreach (bool asserts in new[] { true, false }) e.Perform(new Act(v, C, B) { FactId = 900, Asserts = asserts });
        Assert.Equal(truth, e.W.Facts[900].True);
    }

    [Fact]
    public void TwoPeopleCanBelieveOppositeThings()
    {
        var e = World(w => { Secret(w); Ties.Set(w, B, C, trust: .9); Ties.Set(w, D, C, trust: -.9); w.Believe(D, 900, -.9); });
        e.Perform(new Act(Verb.Claim, C, B) { FactId = 900, Present = [D] });
        Assert.True(e.W.BeliefOf(B, 900)!.Confidence > .4);
        Assert.True(e.W.BeliefOf(D, 900)!.Confidence < 0);
    }

    [Fact]
    public void AGrievanceBuiltOnALie_FallsWhenTheLieDoes_AndTurnsOnWhoeverToldIt()
    {
        var e = World(w => { Secret(w); Ties.Of(w, A, Role.Friend, B); Ties.Set(w, B, C, trust: .9, affection: .5); Ties.Set(w, B, D, trust: .9); });
        e.Perform(new Act(Verb.Claim, C, B) { FactId = 900 });
        var blamed = Assert.Single(e.W.Open(B), g => g.Against == A);
        Assert.Equal(900, blamed.RestsOnFact);
        e.Perform(new Act(Verb.Prove, D, B) { FactId = 900, Asserts = false });
        Assert.Equal(GrievanceStatus.Mistaken, blamed.Status);
        Assert.Contains(e.W.Open(B), g => g.Against == C);
    }

    // ── Results ─────────────────────────────────────────────────────────────

    [Fact]
    public void LosingFairly_IsNobodysFault()
    {
        var e = World();
        for (int i = 0; i < 12; i++) { e.Perform(Match(A, B)); e.EndWeek(); }
        Assert.Empty(e.W.Grievances);
        Assert.True(e.W.TieIf(B, A)![Feeling.Resentment] < .1);
        Assert.True(e.W.Characters[B].Goals[0].Frustration > 0);
    }

    [Fact]
    public void ARealInjury_LeavesTheStoryAlone()
    {
        var e = World(w => { Ties.Of(w, A, Role.Rival, B); Ties.Of(w, C, Role.Friend, B); });
        string before = e.W.Save();
        e.RealInjury(B, 9);
        Assert.Equal(before, e.W.Save().Replace("\"UnavailableUntil\":10,", ""));
        Assert.NotNull(e.Perform(Match(A, B)).Impossible);
        Assert.DoesNotContain(new Suggestions(e.W, e).For(), s => s.Act.Actor == B || s.Act.Target == B);
    }

    // ── Context ─────────────────────────────────────────────────────────────

    [Fact]
    public void HittingAFriendAndHittingAnEnemy_AreDifferentEvents()
    {
        var friend = World(w => Ties.Of(w, A, Role.Friend, B)).Perform(new Act(Verb.Attack, A, B));
        var enemy = World(w => Ties.Of(w, A, Role.Rival, B)).Perform(new Act(Verb.Attack, A, B));
        Assert.True(friend.Reads(ReadingKind.Betrayal) > .4);
        Assert.Equal(0, enemy.Reads(ReadingKind.Betrayal));
        Assert.True(friend.Event.Significance > enemy.Event.Significance);
    }

    [Fact]
    public void AFriendsEnemyIsHeldToAccount_AnEnemysEnemyIsNot()
    {
        double Mind(Role role) { var e = World(w => Ties.Of(w, C, role, B)); e.Perform(new Act(Verb.Attack, A, B)); return e.W.TieIf(C, A)?[Feeling.Resentment] ?? 0; }
        Assert.True(Mind(Role.Friend) > Mind(Role.Rival) + .05);
    }

    [Fact]
    public void AGrievancePointsAtWhatCausedIt()
    {
        var e = World(w => Ties.Of(w, A, Role.Partner, B));
        var r = e.Perform(new Act(Verb.Attack, A, B));
        var g = Assert.Single(e.W.Open(B));
        Assert.Contains(r.Event.Id, g.Events);
        Assert.Equal(A, g.Against);
    }

    [Fact]
    public void LeavingOneGroup_LeavesEverythingElseAlone()
    {
        var e = World(w => { w.Add(new Group { Id = "g", Name = "Group", Leader = A, Members = [A, B, C] }); Ties.Of(w, B, Role.Friend, D); Ties.Of(w, B, Role.Friend, C); });
        string kept = System.Text.Json.JsonSerializer.Serialize(e.W.Characters[B].Ties[D]);
        e.Perform(new Act(Verb.LeaveGroup, B, "g"));
        Assert.Empty(e.W.GroupsOf(B));
        Assert.Contains(Role.Friend, e.W.Characters[B].Ties[C].Roles);
        Assert.Equal(kept, System.Text.Json.JsonSerializer.Serialize(e.W.Characters[B].Ties[D]));
    }

    // ── Reactions ───────────────────────────────────────────────────────────

    [Fact]
    public void WhatSomebodyWants_ChangesWhatTheyAnswer()
    {
        double Yes(GoalKind goal) => World(w => { w.Characters[B].Goals = [new Goal { Kind = goal, Importance = .9, Frustration = .4 }]; w.Characters[A].Standing = 80; })
            .Perform(new Act(Verb.OfferMentorship, A, B)).Reactions[0].Chance(Stance.Accept);
        Assert.True(Yes(GoalKind.CompetitiveSuccess) > Yes(GoalKind.Independence) + .1);
    }

    [Fact]
    public void AnOrdinaryOrder_IsUsuallyObeyed()
    {
        // An ordinary follower: thinks well enough of the leader, has no view of the target.
        var e = World(w => { w.Add(new Group { Id = "g", Name = "Group", Leader = A, Members = [A, B] }); Ties.Set(w, B, A, .4, .15, .5); });
        var r = e.Perform(new Act(Verb.Order, A, B) { Asks = Verb.Attack, AsksTarget = C }).Reactions[0];
        Assert.True(r.Chance(Stance.Accept) > .5, r.Chance(Stance.Accept).ToString());
    }

    [Fact]
    public void RefusingAnOrder_IsNotLeaving()
    {
        var e = World(w => w.Add(new Group { Id = "g", Name = "Group", Leader = A, Members = [A, B] }));
        var o = e.Perform(new Act(Verb.Order, A, B) { Asks = Verb.Attack, AsksTarget = C });
        e.Perform(new Act(Verb.Respond, B, A) { Stance = Stance.Decline, InResponseTo = o.Event.Id });
        Assert.Contains(B, e.W.Groups["g"].Members);
    }

    // ── Agreements ──────────────────────────────────────────────────────────

    [Theory, InlineData(false, AgreementStatus.Kept), InlineData(true, AgreementStatus.Broken)]
    public void APromise_CanBeKeptOrBroken(bool never, AgreementStatus expected)
    {
        var e = World(w => Ties.Of(w, A, Role.Friend, B));
        e.Perform(new Act(Verb.Promise, A, B) { Asks = Verb.Attack, AsksTarget = C, Never = never });
        double trust = e.W.TieIf(B, A)![Feeling.Trust];
        e.Perform(new Act(Verb.Attack, A, C));
        Assert.Equal(expected, Assert.Single(e.W.Agreements).Status);
        Assert.Equal(never, e.W.TieIf(B, A)![Feeling.Trust] < trust);
    }

    [Fact]
    public void AStipulation_BindsWhoeverLoses()
    {
        var e = World(w => w.Add(new Group { Id = "g", Name = "Group", Leader = A, Members = [A, B] }));
        var s = e.Stipulate(bindsLoser: true, Verb.LeaveGroup, "the loser leaves the group");
        e.Perform(new Act(Verb.Compete, C, B) { Match = new() { Winners = [C], Losers = [B], Stipulations = [s.Id] } });
        Assert.Equal((B, AgreementStatus.Due), (s.Bound, s.Status));
        Assert.Contains(B, e.W.Groups["g"].Members);        // owed, not done until it is booked
        var gone = e.Perform(new Act(Verb.LeaveGroup, B, "g"));
        Assert.Equal(AgreementStatus.Kept, s.Status);
        Assert.Equal(0, gone.Reads(ReadingKind.Defiance));
    }

    [Fact]
    public void SayingWhy_AnswersWhy()
    {
        var e = World(w => { Ties.Of(w, A, Role.Partner, B); Secret(w, true); });
        e.Perform(new Act(Verb.Attack, A, B));
        Assert.Contains(e.W.Questions, q => q is { Kind: QuestionKind.Why, Status: QuestionStatus.Open });
        e.Perform(new Act(Verb.Reveal, A, B) { FactId = 900 });
        Assert.DoesNotContain(e.W.Questions, q => q is { Kind: QuestionKind.Why, Status: QuestionStatus.Open });
    }

    // ── Memory ──────────────────────────────────────────────────────────────

    [Fact]
    public void ADefiningMoment_OutlivesTheFeud_AndATrivialOneDoesNot()
    {
        var e = World(w => Ties.Of(w, A, Role.Partner, B));
        int big = e.Perform(new Act(Verb.Attack, A, B)).Event.Id, small = e.Perform(new Act(Verb.Criticise, C, D)).Event.Id;
        for (int i = 0; i < 520; i++) e.EndWeek();
        Assert.True(e.W.Events.ContainsKey(big));
        Assert.False(e.W.Events.ContainsKey(small));
        Assert.Empty(e.W.Open(B));
        Assert.Contains(big, e.W.Characters[B].Ties[A].Moments);
        Assert.True(e.W.Relevance(e.W.Events[big]) > .02);
    }

    [Fact]
    public void ATinyThingRepeated_DoesNotPileUp()
    {
        var e = World(); int most = 0;
        for (int i = 0; i < 300; i++) { e.Perform(new Act(Verb.Criticise, A, B)); e.EndWeek(); most = Math.Max(most, e.W.Events.Count); }
        Assert.True(e.W.HeldBy(B).Count <= 1);
        Assert.True(e.W.Questions.Count(q => q.Status == QuestionStatus.Open) <= Engine.MostQuestionsEach);
        Assert.InRange(e.W.TieIf(B, A)![Feeling.Resentment], 0, 1);
        Assert.True(most < 45, $"{most} events kept");
        Assert.All(e.W.HeldBy(B), g => Assert.True(g.Weight < .85, $"weight {g.Weight}"));
    }

    // ── Authority ───────────────────────────────────────────────────────────

    [Fact]
    public void SuggestingAndReacting_ChangeNothing()
    {
        var w = Fixtures.AfterAftershock(); var e = new Engine(w);
        new Suggestions(w, e).For();        // ageing and first crowd readings happen on first look
        string before = w.Save();
        var ideas = new Suggestions(w, e).For();
        Assert.NotEmpty(ideas);
        Assert.Equal(before, w.Save());
    }

    [Fact]
    public void TheBookerMayDoWhatNobodyWouldExpect()
    {
        var e = World(w => Ties.Of(w, A, Role.Family, B));
        var r = e.Perform(new Act(Verb.Attack, A, B));
        Assert.Null(r.Impossible);
        Assert.StartsWith("Against character", r.Coherence);
    }
}
