using System.Text.Json.Serialization;

namespace Narrative;

/// <summary>
/// The action vocabulary. Accept, reject, comply and refuse are one verb (Respond) with a stance,
/// because they turned out to share every rule. Gift, advice and accompaniment are Help.
/// </summary>
public enum Verb
{
    // communication
    Praise, Criticise, Insult, Accuse, Defend, Apologise, Challenge, Threaten, Promise, Confront,
    Hint, Claim, Reveal, Prove,
    // affiliation
    OfferMentorship, OfferAlliance, Recruit, Respond, WithdrawSupport, LeaveGroup, Expel, RequestHelp, Help,
    // authority
    Order, Nominate, DenyOpportunity,
    // physical and competitive
    Attack, Protect, Abandon, OfferHandshake, Compete,
    // consequence of an agreement
    Retire, TakeLeadership
}

public enum Stance { Accept, Conditional, Hedge, Decline, Confront, StepAway, ProtectTarget, TurnOnSpeaker }

/// <summary>Why the booker says a character did it. Optional, and kept apart from what is inferred.</summary>
public enum Motive { None, Hostility, Revenge, Protection, Provocation, Help, SelfInterest, Reconciliation, Obedience, Independence }

/// <summary>Who learns of it.</summary>
public enum Visibility
{
    /// <summary>In front of everybody: the audience and every character.</summary>
    Public,
    /// <summary>The audience sees it. Of the characters, only those there do.</summary>
    AiredBackstage,
    /// <summary>Only those there. The audience does not know it happened.</summary>
    Private
}

/// <summary>Where an event came from. Never mixed: this is what keeps "emergent" honest.</summary>
public enum Source { Authored, AuthorisedReaction, AuthorisedSuggestion, Fixture, World }

public enum Finish { Clean, Mistake, Exploited, Cheated, Interference, NoContest }

/// <summary>A result handed to the engine. The prototype does not simulate matches.</summary>
public sealed record MatchResult
{
    public List<string> Winners { get; init; } = [];
    public List<string> Losers { get; init; } = [];
    /// <summary>Who actually took the fall.</summary>
    public string? Beaten { get; init; }
    /// <summary>0–1: 1 is as close as it gets.</summary>
    public double Closeness { get; init; } = 0.5;
    public Finish Finish { get; init; } = Finish.Clean;
    public string? Interferer { get; init; }
    /// <summary>Whether the winner wanted the interference. Null lets the ties say.</summary>
    public bool? WinnerInOnIt { get; init; }
    public string? Title { get; init; }
    /// <summary>0–1: an opportunity riding on it, such as an eliminator.</summary>
    public double Opportunity { get; init; }
    public List<string> StoodOut { get; init; } = [];
    /// <summary>0–1: how the building took it.</summary>
    public double Reception { get; init; } = 0.5;
    public List<int> Stipulations { get; init; } = [];
    public string? Occasion { get; init; }

    [JsonIgnore] public IEnumerable<string> Everyone => Winners.Concat(Losers);
}

/// <summary>
/// One booking instruction. Verb, actor and target are enough; everything else is optional.
/// </summary>
public sealed record Act(Verb Verb, string Actor, string? Target = null)
{
    /// <summary>A third party or thing: who is defended against, which group, which title.</summary>
    public string? About { get; init; }
    public Stance? Stance { get; init; }
    public int? InResponseTo { get; init; }
    public int? RefersTo { get; init; }
    public Motive Motive { get; init; }
    public Visibility Visibility { get; init; }
    public List<string> Present { get; init; } = [];
    public int? FactId { get; init; }
    /// <summary>For Claim and Prove: what is being asserted about the fact.</summary>
    public bool Asserts { get; init; } = true;
    /// <summary>For Order: what is being ordered. For Promise: what is promised.</summary>
    public Verb? Asks { get; init; }
    public string? AsksTarget { get; init; }
    /// <summary>For Promise: the thing promised is *not* to do it.</summary>
    public bool Never { get; init; }
    /// <summary>It is done, or proposed to be done, by breaking the rules.</summary>
    public bool Crooked { get; init; }
    public double Intensity { get; init; } = 1;
    public MatchResult? Match { get; init; }
    public string? Note { get; init; }
}

public enum ReadingKind
{
    Hostility, Betrayal, Revenge, MistakenRetaliation, Protection, Provocation, Obedience, Defiance,
    Independence, Unexplained, Support, SelfInterest, Reconciliation, Undermining, Loyalty, Reluctance,
    BrokenWord, KeptWord, Competition
}

/// <summary>One thing an event could mean, how strongly, and the evidence for and against.</summary>
public sealed record Reading(ReadingKind Kind, double Strength, string Evidence);

public sealed class StoryEvent
{
    public int Id { get; set; }
    public int Week { get; set; }
    public Act Act { get; set; } = null!;
    public Source Source { get; set; }
    public string? Segment { get; set; }
    /// <summary>0–1 and fixed: how much it mattered. Not the same as whether it matters now.</summary>
    public double Significance { get; set; }
    /// <summary>The last time somebody brought it up.</summary>
    public int EvokedWeek { get; set; }
    /// <summary>What it means to somebody who knows everything.</summary>
    public List<Reading> Readings { get; set; } = [];
    /// <summary>Who was hurt by it and who they hold responsible.</summary>
    public string? Wronged { get; set; }
}
