namespace Narrative;

using S = Stake;

/// <summary>What a verb gives and takes, and what it invites. No verb knows what story it is in.</summary>
public sealed record VerbDef(Verb Verb, double Force)
{
    public Dictionary<S, double> Target { get; init; } = [];
    public Dictionary<S, double> Actor { get; init; } = [];
    /// <summary>The answers it invites. Empty when it asks for none.</summary>
    public Stance[] Answers { get; init; } = [];
    /// <summary>What the actor becomes to the target if it is accepted.</summary>
    public Role? Offers { get; init; }
    public bool NeedsTarget { get; init; } = true;
    public string Did { get; init; } = "";
    public string Would { get; init; } = "";
}

/// <summary>Every authored table in the engine. All numbers are design estimates.</summary>
public static class Vocabulary
{
    static readonly Stance[] Offer = [Stance.Accept, Stance.Conditional, Stance.Hedge, Stance.Decline, Stance.Confront];
    static readonly Stance[] YesNo = [Stance.Accept, Stance.Hedge, Stance.Decline, Stance.Confront];
    static readonly Stance[] Ordered = [Stance.Accept, Stance.Hedge, Stance.Decline, Stance.StepAway, Stance.ProtectTarget, Stance.TurnOnSpeaker];

    public static readonly IReadOnlyDictionary<Verb, VerbDef> Verbs = new VerbDef[]
    {
        new(Verb.Praise, .05)     { Target = { [S.Esteem] = .35, [S.Bond] = .15 }, Did = "praised", Would = "praise" },
        new(Verb.Criticise, .2)   { Target = { [S.Esteem] = -.3 }, Did = "criticised", Would = "criticise" },
        new(Verb.Insult, .45)     { Target = { [S.Esteem] = -.6 }, Actor = { [S.Esteem] = .1 }, Did = "insulted", Would = "insult" },
        new(Verb.Accuse, .4)      { Target = { [S.Esteem] = -.35 }, Did = "accused", Would = "accuse" },
        new(Verb.Defend, .25)     { Target = { [S.Esteem] = .3, [S.Support] = .5 }, Did = "spoke up for", Would = "speak up for" },
        new(Verb.Apologise, .05)  { Target = { [S.Redress] = .6, [S.Esteem] = .2, [S.Bond] = .3 }, Actor = { [S.Esteem] = -.15, [S.Bond] = .4 }, Answers = YesNo, Did = "apologised to", Would = "apologise to" },
        new(Verb.Challenge, .4)   { Target = { [S.Opportunity] = .35 }, Actor = { [S.Opportunity] = .6, [S.Esteem] = .15 }, Answers = [Stance.Accept, Stance.Conditional, Stance.Hedge, Stance.Decline], Did = "challenged", Would = "challenge" },
        new(Verb.Threaten, .6)    { Target = { [S.Autonomy] = -.5, [S.Body] = -.15 }, Actor = { [S.Influence] = .35 }, Did = "threatened", Would = "threaten" },
        new(Verb.Promise, .05)    { Target = { [S.Support] = .35 }, Did = "made a promise to", Would = "make a promise to" },
        new(Verb.Confront, .4)    { Target = { [S.Esteem] = -.15 }, Actor = { [S.Redress] = .4, [S.Autonomy] = .2 }, Did = "confronted", Would = "confront" },
        new(Verb.Hint, .2)        { Target = { [S.Autonomy] = -.2 }, Did = "hinted at something about", Would = "hint at something about" },
        new(Verb.Claim, .3)       { Did = "made a claim about", Would = "make a claim about" },
        new(Verb.Reveal, .4)      { Did = "revealed something about", Would = "reveal something about" },
        new(Verb.Prove, .3)       { Did = "produced evidence about", Would = "produce evidence about" },
        new(Verb.OfferMentorship, .1) { Target = { [S.Guidance] = .8, [S.Support] = .3, [S.Autonomy] = -.15 }, Actor = { [S.Influence] = .6, [S.Legacy] = .5 }, Answers = Offer, Offers = Role.Mentor, Did = "offered guidance to", Would = "offer guidance to" },
        new(Verb.OfferAlliance, .1) { Target = { [S.Support] = .6, [S.Belonging] = .35, [S.Autonomy] = -.1 }, Actor = { [S.Support] = .6, [S.Influence] = .2, [S.Belonging] = .3 }, Answers = Offer, Offers = Role.Ally, Did = "offered an alliance to", Would = "offer an alliance to" },
        new(Verb.Recruit, .15)    { Target = { [S.Belonging] = .7, [S.Support] = .5, [S.Autonomy] = -.45 }, Actor = { [S.Influence] = .6, [S.Support] = .3 }, Answers = Offer, Did = "tried to recruit", Would = "try to recruit" },
        new(Verb.Respond, .1)     { Did = "answered", Would = "answer" },
        new(Verb.WithdrawSupport, .35) { Target = { [S.Support] = -.6, [S.Bond] = -.3 }, Actor = { [S.Autonomy] = .5, [S.Support] = -.3, [S.Belonging] = -.25 }, Did = "withdrew support from", Would = "withdraw support from" },
        new(Verb.LeaveGroup, .5)  { Target = { [S.Influence] = -.6, [S.Support] = -.3 }, Actor = { [S.Autonomy] = .8, [S.Belonging] = -.6, [S.Support] = -.5 }, Did = "walked out on", Would = "walk out on" },
        new(Verb.Expel, .5)       { Target = { [S.Belonging] = -.8, [S.Esteem] = -.5 }, Actor = { [S.Influence] = .2, [S.Support] = -.3 }, Did = "expelled", Would = "expel" },
        new(Verb.RequestHelp, .05) { Target = { [S.Influence] = .2, [S.Bond] = .1 }, Actor = { [S.Support] = .55, [S.Guidance] = .4, [S.Opportunity] = .4, [S.Autonomy] = -.1 }, Answers = YesNo, Did = "asked for help from", Would = "ask for help from" },
        new(Verb.Help, .1)        { Target = { [S.Support] = .45, [S.Guidance] = .25 }, Actor = { [S.Influence] = .2, [S.Bond] = .1, [S.Legacy] = .15 }, Did = "helped", Would = "help" },
        new(Verb.Order, .3)       { Target = { [S.Autonomy] = -.3 }, Actor = { [S.Influence] = .4 }, Answers = Ordered, Did = "gave an order to", Would = "give an order to" },
        new(Verb.Nominate, .1)    { Target = { [S.Opportunity] = .75, [S.Esteem] = .3 }, Actor = { [S.Influence] = .2 }, Did = "put forward", Would = "put forward" },
        new(Verb.DenyOpportunity, .3) { Target = { [S.Opportunity] = -.7, [S.Esteem] = -.2 }, Actor = { [S.Influence] = .15 }, Did = "denied an opportunity to", Would = "deny an opportunity to" },
        new(Verb.Attack, 1)       { Target = { [S.Body] = -.8, [S.Esteem] = -.4 }, Actor = { [S.Redress] = .5, [S.Esteem] = .1 }, Did = "attacked", Would = "attack" },
        new(Verb.Protect, .6)     { Target = { [S.Body] = .6, [S.Support] = .6 }, Did = "protected", Would = "protect" },
        new(Verb.Abandon, .2)     { Target = { [S.Support] = -.8, [S.Bond] = -.4 }, Actor = { [S.Autonomy] = .2 }, Did = "abandoned", Would = "abandon" },
        new(Verb.OfferHandshake, .02) { Target = { [S.Esteem] = .3, [S.Bond] = .2 }, Actor = { [S.Bond] = .15 }, Answers = YesNo, Did = "offered a handshake to", Would = "offer a handshake to" },
        new(Verb.Compete, .35)    { Target = { [S.Opportunity] = .4 }, Actor = { [S.Opportunity] = .55 }, Did = "wrestled", Would = "have a match with" },
        new(Verb.Retire, 0)       { NeedsTarget = false, Did = "retired", Would = "retire" },
        new(Verb.TakeLeadership, .5) { Target = { [S.Influence] = -.8, [S.Esteem] = -.3 }, Actor = { [S.Influence] = .8, [S.Esteem] = .3 }, Did = "took leadership from", Would = "take leadership from" },
    }.ToDictionary(v => v.Verb);

    /// <summary>
    /// What each goal needs, and how much. Read forwards it says whether an event helped a goal;
    /// read backwards it says which actions a goal should make somebody think of.
    /// </summary>
    public static readonly IReadOnlyDictionary<GoalKind, Dictionary<S, double>> Needs = new Dictionary<GoalKind, Dictionary<S, double>>
    {
        [GoalKind.WinTitle]           = new() { [S.Opportunity] = 1, [S.Victory] = .6 },
        [GoalKind.KeepTitle]          = new() { [S.Victory] = 1, [S.Support] = .4 },
        [GoalKind.CompetitiveSuccess] = new() { [S.Victory] = 1, [S.Opportunity] = .6, [S.Guidance] = .55 },
        [GoalKind.DefeatElite]        = new() { [S.Opportunity] = .8, [S.Victory] = .8 },
        [GoalKind.DefeatOpponent]     = new() { [S.Opportunity] = 1, [S.Victory] = 1 },
        [GoalKind.Recognition]        = new() { [S.Esteem] = 1, [S.Opportunity] = .7, [S.Victory] = .4 },
        [GoalKind.Independence]       = new() { [S.Autonomy] = 1 },
        [GoalKind.HoldAuthority]      = new() { [S.Influence] = 1, [S.Support] = .3 },
        [GoalKind.Influence]          = new() { [S.Influence] = 1 },
        [GoalKind.Acceptance]         = new() { [S.Belonging] = 1, [S.Bond] = .6, [S.Esteem] = .5, [S.Guidance] = .3 },
        [GoalKind.Protect]            = new() { [S.Support] = .3 },
        [GoalKind.GuideOthers]        = new() { [S.Legacy] = 1 },
        [GoalKind.Legacy]             = new() { [S.Legacy] = .8, [S.Victory] = .5, [S.Esteem] = .4 },
        [GoalKind.KeepAlliances]      = new() { [S.Support] = .8, [S.Bond] = .5 },
    };

    /// <summary>What a role leads the other party to expect: which losses at their hands break faith.</summary>
    public static readonly IReadOnlyDictionary<Role, Dictionary<S, double>> Expects = new Dictionary<Role, Dictionary<S, double>>
    {
        [Role.Family]      = new() { [S.Body] = 1, [S.Esteem] = .7, [S.Support] = .9, [S.Bond] = .8 },
        [Role.Partner]     = new() { [S.Body] = 1, [S.Esteem] = .5, [S.Support] = .9, [S.Bond] = .6 },
        [Role.Friend]      = new() { [S.Body] = 1, [S.Esteem] = .7, [S.Support] = .6, [S.Bond] = .7 },
        [Role.Romantic]    = new() { [S.Body] = 1, [S.Esteem] = .8, [S.Support] = .9, [S.Bond] = 1 },
        [Role.Mentor]      = new() { [S.Body] = 1, [S.Esteem] = .6, [S.Support] = .8, [S.Opportunity] = .4 },
        [Role.Protege]     = new() { [S.Body] = 1, [S.Esteem] = .7, [S.Support] = .4, [S.Bond] = .5 },
        [Role.Ally]        = new() { [S.Body] = .9, [S.Esteem] = .4, [S.Support] = .7 },
        [Role.Leader]      = new() { [S.Body] = .8, [S.Esteem] = .5, [S.Support] = .6, [S.Opportunity] = .6, [S.Bond] = .4 },
        [Role.Subordinate] = new() { [S.Body] = 1, [S.Influence] = .9, [S.Support] = .7, [S.Esteem] = .5 },
        [Role.Stablemate]  = new() { [S.Body] = .8, [S.Esteem] = .3, [S.Support] = .4 },
        [Role.Rival]       = new(),
    };

    /// <summary>What an act invites. Being urged to cheat is a question too, though help is not.</summary>
    public static Stance[] AnswersTo(Act a) => a is { Verb: Verb.Help, Crooked: true } ? YesNo : Verbs[a.Verb].Answers;

    public static Role Opposite(Role r) => r switch
    {
        Role.Mentor => Role.Protege, Role.Protege => Role.Mentor,
        Role.Leader => Role.Subordinate, Role.Subordinate => Role.Leader,
        _ => r
    };

    /// <summary>Roles a person normally looks to one other person for.</summary>
    public static bool Exclusive(Role r) => r is Role.Mentor or Role.Romantic;
}
