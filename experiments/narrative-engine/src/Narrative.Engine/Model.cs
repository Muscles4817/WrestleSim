namespace Narrative;

// The state of the fictional world. Plain data: no rule lives here, and all of it serialises.

public enum Alignment { Face, Heel, Tweener }

/// <summary>
/// How somebody tends to behave, 0–1 each. Six, chosen so that no two do the same job.
/// Ambition is deliberately absent: it is how important a character's achievement goals are, and
/// having both would count the same thing twice. Patience is low Impulsiveness.
/// </summary>
public enum Trait { Pride, Impulsiveness, Empathy, Vindictiveness, Trustfulness, Guile }

/// <summary>What somebody minds about while chasing a goal, 0–1 each. Weights, never prohibitions.</summary>
public enum Value { Loyalty, FairPlay, Independence, Authority, Protectiveness, Winning }

/// <summary>What one character is to another. Stored one way: Mercer is Mentor to Vega.</summary>
public enum Role { Family, Mentor, Protege, Friend, Partner, Ally, Rival, Leader, Subordinate, Stablemate, Romantic }

/// <summary>Trust, Affection and Respect run −1 to 1. Resentment and Fear run 0 to 1.</summary>
public enum Feeling { Trust, Affection, Respect, Resentment, Fear }

/// <summary>
/// The currency of the whole engine: the things an action can give somebody or take from them.
/// Rules, reactions and suggestions all read stakes and never the name of an action, which is
/// what lets one short vocabulary mean different things in different places.
/// </summary>
public enum Stake
{
    Body, Esteem, Opportunity, Victory, Guidance, Support,
    Influence, Autonomy, Belonging, Redress, Bond, Legacy
}

public enum GoalKind
{
    WinTitle, KeepTitle, CompetitiveSuccess, DefeatElite, DefeatOpponent, Recognition, Independence,
    HoldAuthority, Influence, Acceptance, Protect, GuideOthers, Legacy, KeepAlliances
}

public enum GoalStatus { Active, Fulfilled, Abandoned, OutOfReach }

public sealed class Goal
{
    public GoalKind Kind { get; set; }
    /// <summary>A character, group or championship, where the goal is about one.</summary>
    public string? About { get; set; }
    /// <summary>Where it has to happen, if that matters: DefeatOpponent(Undertaker, WrestleMania).</summary>
    public string? Occasion { get; set; }
    public double Importance { get; set; }
    public double Frustration { get; set; }
    public double Progress { get; set; }
    public GoalStatus Status { get; set; } = GoalStatus.Active;
    public int? OriginEvent { get; set; }
    /// <summary>The events that last set it back and last brought it nearer, for the explanation.</summary>
    public int? SetBackBy { get; set; }
    public int? HelpedBy { get; set; }
}

/// <summary>
/// How one character regards another. Directional and sparse: no tie means no opinion.
///
/// Each feeling has a settled value and a current one. Current drifts back to settled with time,
/// and an event moves settled only as far as it was significant. That is the whole of
/// "relationship inertia": small things fade, defining things stay.
/// </summary>
public sealed class Tie
{
    public double[] Now { get; set; } = new double[5];
    public double[] Settled { get; set; } = new double[5];
    /// <summary>0–1: how established it is. Deep ties resist ordinary events.</summary>
    public double Depth { get; set; }
    /// <summary>0–1: slights too small for a grievance. Leaks away; overflows into one grievance.</summary>
    public double Strain { get; set; }
    public List<int> StrainFrom { get; set; } = [];
    public SortedSet<Role> Roles { get; set; } = [];
    public SortedSet<Role> FormerRoles { get; set; } = [];
    /// <summary>The events that matter most between them, most significant first. Bounded.</summary>
    public List<int> Moments { get; set; } = [];
    public int Meetings { get; set; }
    public int Week { get; set; }

    public double this[Feeling f] => Now[(int)f];
}

public enum GrievanceStatus { Open, Dormant, Addressed, Mistaken }

/// <summary>A wrong as the wronged character sees it. Never a statement of what really happened.</summary>
public sealed class Grievance
{
    public int Id { get; set; }
    public string Holder { get; set; } = "";
    /// <summary>Who they hold responsible, rightly or not.</summary>
    public string Against { get; set; } = "";
    public string Nature { get; set; } = "";
    public List<int> Events { get; set; } = [];
    /// <summary>The belief it rests on, when it came from being told something.</summary>
    public int? RestsOnFact { get; set; }
    public double Weight { get; set; }
    public bool Public { get; set; }
    public GrievanceStatus Status { get; set; }
    public int OpenedWeek { get; set; }
    public int TouchedWeek { get; set; }
}

public enum QuestionKind { WillAnswer, WillKeepWord, WillSeekRedress, IsItTrue, WhatIsTheSecret, WhoseSide, WillStayLoyal, WasItSettled, Why, WillBend }
public enum QuestionStatus { Open, Resolved, Lapsed }

/// <summary>Something left hanging. An opportunity for the booker, not an instruction.</summary>
public sealed class Question
{
    public int Id { get; set; }
    public QuestionKind Kind { get; set; }
    public string Who { get; set; } = "";
    public string? About { get; set; }
    public string? Other { get; set; }
    public int Origin { get; set; }
    public int? FactId { get; set; }
    public int? AgreementId { get; set; }
    public double Weight { get; set; }
    public bool AudienceKnows { get; set; }
    public QuestionStatus Status { get; set; }
    public int OpenedWeek { get; set; }
    public int TouchedWeek { get; set; }
    public string? HowItEnded { get; set; }
}

public enum FactKind { Kinship, SecretDeal, Betrayed, Responsible, HiddenMotive, PastDeed }

/// <summary>
/// One structured proposition. The engine understands only these kinds; anything else a booker
/// invents is carried as PastDeed, with words nobody but the reader interprets.
/// </summary>
public sealed class Fact
{
    public int Id { get; set; }
    public FactKind Kind { get; set; }
    public string Subject { get; set; } = "";
    public string? Object { get; set; }
    public string Text { get; set; } = "";
    /// <summary>What is established in the fiction. Only the booker changes it.</summary>
    public bool True { get; set; }
    /// <summary>0–1: how much it would cost the subject for this to be believed.</summary>
    public double Damaging { get; set; }
}

/// <summary>What one mind makes of a fact. −1 is sure it is false, 1 sure it is true.</summary>
public sealed class Belief
{
    public double Confidence { get; set; }
    /// <summary>False when they know there is something, and not what.</summary>
    public bool KnowsContent { get; set; } = true;
    public int? ToldIn { get; set; }
}

public enum AgreementStatus { Standing, Due, Kept, Broken, Released }
public enum Duty { DoIt, NeverDoIt }

/// <summary>A promise, a bargain or the stipulation on a match. One shape for all three.</summary>
public sealed class Agreement
{
    public int Id { get; set; }
    /// <summary>Who has to do something. Null until a match decides it.</summary>
    public string? Bound { get; set; }
    /// <summary>For a match stipulation: whether the winner or the loser becomes bound.</summary>
    public bool? BindsLoser { get; set; }
    public string? OwedTo { get; set; }
    public Duty Duty { get; set; }
    public Verb Verb { get; set; }
    public string? Target { get; set; }
    public int? FactId { get; set; }
    public List<string> Parties { get; set; } = [];
    public int? DueWeek { get; set; }
    public AgreementStatus Status { get; set; }
    public int Origin { get; set; }
    public string Text { get; set; } = "";
}

[System.Text.Json.Serialization.JsonObjectCreationHandling(System.Text.Json.Serialization.JsonObjectCreationHandling.Populate)]
public sealed class Character
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public Alignment Alignment { get; set; }
    /// <summary>0–100: competitive standing in the fiction.</summary>
    public double Standing { get; set; }
    public string Promotion { get; set; } = "acw";
    public Dictionary<Trait, double> Personality { get; set; } = [];
    public Dictionary<Value, double> Values { get; set; } = [];
    public List<Goal> Goals { get; set; } = [];
    public SortedDictionary<string, Tie> Ties { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Last few results, newest last: +1 a win, −1 a loss.</summary>
    public List<int> Form { get; set; } = [];
    /// <summary>The events that define them. Bounded.</summary>
    public List<int> Memories { get; set; } = [];
    public int? UnavailableUntil { get; set; }
    public bool Retired { get; set; }
    public int LastSeen { get; set; }
    public int Week { get; set; }

    public double Is(Trait t) => Personality.GetValueOrDefault(t, 0.5);
    public double Holds(Value v) => Values.GetValueOrDefault(v, 0.3);
}

public sealed class Group
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Leader { get; set; }
    public List<string> Members { get; set; } = [];
}

public sealed class Championship
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Holder { get; set; }
    /// <summary>0–1.</summary>
    public double Prestige { get; set; }
}

/// <summary>What the audience makes of one character.</summary>
public sealed class Standpoint
{
    /// <summary>0–1: do they know who this is.</summary>
    public double Awareness { get; set; }
    /// <summary>0–1: do they care, whichever way.</summary>
    public double Attachment { get; set; }
    /// <summary>−1 to 1: are they for or against.</summary>
    public double Sentiment { get; set; }
}
