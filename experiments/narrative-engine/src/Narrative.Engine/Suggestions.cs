namespace Narrative;

public enum SuggestionWeight { Everyday, Development, TurningPoint }

/// <summary>Something the booker might like. It changes nothing until it is authorised.</summary>
public sealed record Suggestion(Act Act, string Headline, double Score, SuggestionWeight Weight)
{
    public List<Reason> Why { get; init; } = [];
    public List<string> Evidence { get; init; } = [];
    public List<string> Benefits { get; init; } = [];
    public List<string> Complications { get; init; } = [];
    public Reaction? Answers { get; init; }
    public Dictionary<string, double> Parts { get; init; } = [];
    /// <summary>For a suggestion to leave something alone.</summary>
    public bool Steady { get; init; }
}

/// <summary>
/// Finds things worth doing by joining what somebody needs to who could supply it.
///
/// A goal names the stakes it wants. The verb table, read backwards, names the acts that supply
/// them. A bounded query finds who the act could be done to. Then the same motivation function
/// that ranks replies says whether this character would, and whether that one would welcome it.
/// Nothing here names a storyline, and nothing here names a person.
/// </summary>
public sealed class Suggestions(World w, Engine engine)
{
    const int MostPressures = 4, MostTargets = 5, MostActive = 40;
    /// <summary>Below this the character has no real reason and the idea is dropped, however dramatic.</summary>
    public const double WantAtLeast = .1;
    public const double SurfaceAt = .3;

    sealed record Pressure(Stake Stake, double Strength, Goal? Goal, Grievance? Grievance, string? Blocker = null, int? Since = null);

    public List<Suggestion> For(int most = 6, string? promotion = null, Func<Act, double>? direction = null)
    {
        var found = new Dictionary<(Verb, string, string?), Suggestion>();
        var recent = Recently();
        var active = w.Stirred.Keys.Where(x => w.Available(x) && (promotion is null || w.Characters[x].Promotion == promotion)).ToList();
        if (active.Count > MostActive) active = active.OrderByDescending(x => w.Stirred[x]).ThenByDescending(x => w.Characters[x].Standing).Take(MostActive).ToList();
        foreach (var me in active)
            foreach (var p in Pressures(me))
                foreach (var act in Candidates(me, p, active))
                {
                    var key = (act.Verb, act.Actor, act.Target);
                    if (found.ContainsKey(key) || engine.Infeasible(act) is not null || act.Target is { } t && w.Characters.ContainsKey(t) && !w.Available(t)) continue;
                    w.Meter.Candidates++;
                    if (Judge(act, p, recent, direction) is { } s) found[key] = s;
                }
        return Pick(found.Values, most).Concat(Steady(active).Take(1)).ToList();
    }

    // ── What is pressing on somebody ────────────────────────────────────────

    IEnumerable<Pressure> Pressures(string me)
    {
        var c = w.AgeGoals(w.Characters[me]);
        var l = new List<Pressure>();
        foreach (var g in c.Goals)
            foreach (var (s, v) in Vocabulary.Needs[g.Kind])
                if (v * Motivation.Need(g) is var n && n > .2) l.Add(new(s, n, g, null));
        foreach (var g in w.HeldBy(me)) if (g.Status == GrievanceStatus.Open) l.Add(new(Stake.Redress, .3 + .7 * g.Weight, null, g));
        var ordinary = l.OrderByDescending(p => p.Strength).ThenBy(p => p.Stake).DistinctBy(p => (p.Stake, p.Grievance?.Against)).Take(MostPressures);
        // The person most in their way, from the few they have any dealings with.
        var near = c.Ties.Keys.Concat(w.Titles.Values.Select(t => t.Holder).OfType<string>()).Concat(w.QuestionsOn(me).SelectMany(q => new[] { q.Who, w.Holding(q.Who, Role.Mentor) }).OfType<string>());
        var block = near.Where(x => x != me && w.Available(x)).Distinct().Select(x => (x, b: Motivation.InTheWay(w, me, x))).Where(x => x.b.Value > .1).OrderByDescending(x => x.b.Value).FirstOrDefault();
        return block.x is null ? ordinary : ordinary.Append(new(Stake.Redress, block.b.Value, block.b.Goal, null, block.x, block.b.Event));
    }

    // Which verbs bring the actor each stake: the verb table read backwards.
    static readonly ILookup<Stake, Verb> Brings = Vocabulary.Verbs.Values
        .SelectMany(v => v.Actor.Where(a => a.Value >= .2).Select(a => (a.Key, v.Verb))).ToLookup(x => x.Key, x => x.Verb);

    static readonly Verb[] AgainstBlocker = [Verb.Criticise, Verb.Insult, Verb.Threaten, Verb.Attack, Verb.Challenge];

    IEnumerable<Act> Candidates(string me, Pressure p, List<string> active)
    {
        if ((p.Blocker ?? p.Grievance?.Against) is { } mark)
        {
            if (p.Blocker is not null) foreach (var v in AgainstBlocker) yield return new Act(v, me, mark);
            // Somebody with followers can have it done.
            foreach (var x in w.GroupsOf(me).Where(g => g.Leader == me && !g.Members.Contains(mark)).SelectMany(g => g.Members).Where(x => x != me))
                yield return new Act(Verb.Order, me, x) { Asks = Verb.Attack, AsksTarget = mark };
            if (p.Blocker is not null) yield break;
        }
        foreach (var v in Brings[p.Stake].Where(v => v is not Verb.Order and not Verb.Retire and not Verb.TakeLeadership and not Verb.Respond))
            foreach (var t in Targets(me, v, p, active).Where(t => t != me).Distinct().Take(MostTargets))
                yield return v switch
                {
                    Verb.Compete when p.Goal is { Kind: GoalKind.WinTitle, About: { } belt } => new Act(v, me, t) { About = w.Titles.TryGetValue(belt, out var b) && b.Holder == t ? belt : null },
                    _ => new Act(v, me, t)
                };
    }

    /// <summary>Who an act could sensibly be aimed at. Short lists from indexes, never the whole roster.</summary>
    IEnumerable<string> Targets(string me, Verb v, Pressure p, List<string> active)
    {
        var c = w.Characters[me];
        if (p.Grievance is { } g)
            return (v is Verb.Confront or Verb.Challenge or Verb.Attack) ? new[] { g.Against } : [];
        var ties = c.Ties.Keys.Where(w.Characters.ContainsKey).ToList();
        IEnumerable<string> Others() => active.Where(x => x != me && w.Characters[x].Promotion == c.Promotion);
        switch (v)
        {
            case Verb.Challenge or Verb.Compete:
                var champ = p.Goal?.About is { } b && w.Titles.TryGetValue(b, out var t) ? t.Holder : null;
                var fair = Others().Where(x => !w.Roles(x, me).Any(r => r is Role.Stablemate or Role.Leader or Role.Subordinate or Role.Partner))
                    .Where(x => p.Goal?.Kind != GoalKind.DefeatElite || w.Characters[x].Standing >= 75)
                    .OrderBy(x => Math.Abs(w.Characters[x].Standing - c.Standing - 6)).Take(4);
                if (p.Goal is { Kind: GoalKind.DefeatOpponent, About: { } marked }) return new[] { marked };
                return champ is null ? fair : fair.Prepend(champ);
            case Verb.OfferMentorship:
                return Others().Where(x => w.Characters[x].Standing < c.Standing && !w.Roles(me, x).Contains(Role.Mentor)).OrderByDescending(x => Wants(x, Stake.Guidance)).Take(4);
            case Verb.Recruit:
                return w.GroupsOf(me).Count == 0 ? [] : Others().Where(x => !w.GroupsOf(x).Any()).OrderByDescending(x => Wants(x, Stake.Belonging) + Wants(x, Stake.Support)).Take(4);
            case Verb.OfferAlliance:
                // Somebody with the same enemy, or somebody else going without.
                var foes = w.HeldBy(me).Where(x => x.Status == GrievanceStatus.Open).Select(x => x.Against).ToHashSet();
                return Others().Where(x => !w.Roles(x, me).Any()).OrderByDescending(x => w.HeldBy(x).Any(y => foes.Contains(y.Against) && y.Status == GrievanceStatus.Open) ? 1 : 0)
                    .ThenByDescending(x => Wants(x, Stake.Support) + Wants(x, Stake.Belonging)).Take(4);
            case Verb.WithdrawSupport:
                return ties.Where(x => w.Roles(x, me).Any(r => r is Role.Ally or Role.Mentor or Role.Partner or Role.Friend) && w.Enmity(me, x) > .15);
            case Verb.LeaveGroup:
                return w.GroupsOf(me).Where(x => x.Leader is { } l && l != me).Select(x => x.Id);
            case Verb.RequestHelp:
                return ties.Where(x => w.Roles(x, me).Any(r => r is Role.Mentor or Role.Friend or Role.Ally or Role.Partner or Role.Family or Role.Leader)).OrderByDescending(x => w.Care(me, x));
            case Verb.Help or Verb.Nominate:
                return ties.Concat(w.GroupsOf(me).SelectMany(x => x.Members)).Where(x => w.Characters.ContainsKey(x) && w.Roles(x, me).Any(r => r is Role.Protege or Role.Subordinate or Role.Friend or Role.Ally)).OrderByDescending(x => Wants(x, Stake.Support) + Wants(x, Stake.Opportunity));
            case Verb.Apologise:
                return ties.Where(x => w.HeldBy(x).Any(y => y.Against == me && y.Status == GrievanceStatus.Open) && w.Care(me, x) > .1);
            case Verb.Confront or Verb.Threaten or Verb.DenyOpportunity or Verb.Expel or Verb.Attack or Verb.Insult:
                return ties.Where(x => w.Enmity(me, x) > .2).OrderByDescending(x => w.Enmity(me, x));
            default: return [];
        }
    }

    double Wants(string who, Stake s) => w.AgeGoals(w.Characters[who]).Goals.Select(g => Vocabulary.Needs[g.Kind].GetValueOrDefault(s) * Motivation.Need(g)).DefaultIfEmpty(0).Max();

    // ── Is it any good ──────────────────────────────────────────────────────

    Suggestion? Judge(Act act, Pressure p, (HashSet<(Verb, string, string)> Acts, Dictionary<(string, string), int> Pairs, Dictionary<(Verb, string), int> Tricks) recent, Func<Act, double>? direction)
    {
        string me = act.Actor;
        string? them = act.Target is { } t && w.Characters.ContainsKey(t) ? t : w.Groups.TryGetValue(act.Target ?? "", out var grp) ? grp.Leader : null;
        if (them is null) return null;
        var why = Motivation.ToDo(w, me, act);
        double want = Motivation.Sum(why);
        if (want < WantAtLeast) return null;

        Reaction? answer = null; double tension = Math.Min(1, w.Enmity(me, them)), welcome = 0;
        var trouble = new List<string>();
        if (Vocabulary.Verbs[act.Verb].Answers.Length > 0)
        {
            answer = Reactions.Answer(w, new StoryEvent { Act = act, Week = w.Week });
            var yes = Motivation.ToAccept(w, them, new StoryEvent { Act = act, Week = w.Week });
            double pro = yes.Where(r => r.Value > 0).Sum(r => r.Value), con = -yes.Where(r => r.Value < 0).Sum(r => r.Value);
            // Interesting is wanting it and having a reason not to. All one way is a formality.
            tension = Math.Max(tension * .7, Math.Min(1, 2.2 * Math.Min(pro, con)));
            welcome = Math.Clamp(pro * 1.3, 0, 1);
            // Nobody would even consider it: not an opportunity.
            if (welcome < .12 && act.Verb is not Verb.Challenge) return null;
            trouble.AddRange(yes.Where(r => r.Value < -.04).Take(3).Select(r => $"For {w.Last(them)}: {Lower(r.Because)}."));
        }
        else if (act.Verb == Verb.Compete) { tension = Math.Max(tension, .15); welcome = .4 * (1 - Math.Clamp((w.Characters[me].Standing - w.Characters[them].Standing) / 40, 0, 1)); }
        trouble.AddRange(why.Where(r => r.Value < -.04).Take(2).Select(r => $"For {w.Last(me)}: {Lower(r.Because)}."));
        double fair = w.Characters[me].Holds(Value.FairPlay) - w.Characters[them].Holds(Value.FairPlay);
        if (act.Verb is Verb.OfferMentorship or Verb.OfferAlliance or Verb.Recruit && Math.Abs(fair) > .35) trouble.Add($"{w.Last(me)} and {w.Last(them)} do not agree on what is fair.");
        foreach (var x in w.RegardedBy(them).Where(x => x != me && w.Characters.ContainsKey(x) && w.Roles(x, them).Any(r => r is Role.Mentor or Role.Leader or Role.Partner or Role.Family) && w.Available(x)).Take(2))
            if (act.Verb is not Verb.Compete and not Verb.Challenge) trouble.Add($"{w.Name(x)} would have something to say about it.");

        double seen = (engine.Crowd(me).Awareness * (.4 + .6 * engine.Crowd(me).Attachment) + engine.Crowd(them).Awareness * (.4 + .6 * engine.Crowd(them).Attachment)) / 2;
        var open = w.QuestionsOn(me).Where(q => q.Status == QuestionStatus.Open && (q.Who == me && (q.About == them || q.Other == them) || q.Who == them && (q.About == me || q.Other == me))).OrderByDescending(engine.Weigh).FirstOrDefault();
        double asked = open is null ? 0 : engine.Weigh(open);

        // Tired ground, unless what happened there is unfinished.
        double stale = 0;
        bool unfinished = open?.Kind == QuestionKind.WasItSettled && act.Verb is Verb.Compete or Verb.Challenge;
        if (recent.Acts.Contains((act.Verb, me, them))) stale += .35;
        stale += Math.Min(.3, .1 * recent.Pairs.GetValueOrDefault(Pair(me, them)));
        // The same trick by the same person wears out even on new victims.
        stale += Math.Min(.3, .08 * recent.Tricks.GetValueOrDefault((act.Verb, me)));
        if (unfinished) stale = 0;
        if (w.Suggested.TryGetValue(Key(act), out int when)) stale += .25 * Math.Pow(.5, (w.Week - when) / 4.0);

        var parts = new Dictionary<string, double>
        {
            ["want"] = .42 * (1 - Math.Exp(-want / .35)), ["tension"] = .2 * tension, ["welcome"] = .1 * welcome,
            ["audience"] = .16 * seen, ["question"] = .16 * asked, ["stale"] = -stale, ["direction"] = direction?.Invoke(act) ?? 0
        };
        // Why now? A disposition is not an occasion. Without something having happened, only ordinary
        // business is worth suggesting, and walking out on somebody needs a good deal to have happened.
        double occasion = Math.Max(Math.Max(p.Blocker is not null ? .75 * Since(p.Since) : Occasion(p.Goal), p.Grievance is null ? 0 : .4 + .6 * p.Grievance.Weight), Math.Max(asked, .8 * w.Characters[them].Goals.Select(Occasion).DefaultIfEmpty(0).Max()));
        // Bad blood with this very person is an occasion too.
        occasion = Math.Max(occasion, Math.Min(1, 1.5 * w.Wariness(me, them).Weight));
        parts["occasion"] = .16 * occasion;
        var weight = act.Verb is Verb.LeaveGroup or Verb.WithdrawSupport or Verb.Expel or Verb.Attack ? SuggestionWeight.TurningPoint
                   // A challenge with nothing behind it is a match with a speech in front.
                   : act.Verb == Verb.Challenge && p.Grievance is null && p.Blocker is null && asked < .1 ? SuggestionWeight.Everyday
                   : act.Verb is Verb.Compete or Verb.Help or Verb.RequestHelp or Verb.Praise ? SuggestionWeight.Everyday : SuggestionWeight.Development;
        double score = parts.Values.Sum();
        if (score < SurfaceAt || occasion < Needed(weight)) return null;

        var proof = new List<string>();
        var theirs = w.Characters[them].Goals.Where(g => Occasion(g) > .1).MaxBy(Occasion);
        foreach (var id in why.Select(r => r.Event).Append(p.Since).Append(Behind(p.Goal)).Append(Behind(theirs)).Concat(p.Grievance?.Events.Cast<int?>() ?? []).OfType<int>().Distinct().Take(4))
            if (w.Events.TryGetValue(id, out var e)) proof.Add($"Week {e.Week}: {Phrase.Did(w, e.Act)}");
        if (open is not null) proof.Add("Still open: " + Phrase.Question(w, open));
        return new Suggestion(act, Phrase.Would(w, act), Math.Round(score, 3), weight)
        {
            Why = why, Evidence = proof, Complications = trouble.Distinct().ToList(), Answers = answer, Parts = parts,
            Benefits = Benefits(act, p, answer, them, open)
        };
    }

    /// <summary>How far recent events, rather than who they are, explain a goal pressing now.</summary>
    double Occasion(Goal? g) => g is null || g.Status != GoalStatus.Active ? 0
        : Math.Max(Since(g.SetBackBy) * Math.Clamp(g.Frustration * 1.6, 0, 1), Since(g.HelpedBy) * g.Progress * .5) * (.5 + .5 * g.Importance);
    double Since(int? id) => id is { } x && w.Events.TryGetValue(x, out var e) ? Math.Pow(.5, (w.Week - e.Week) / 10.0) : 0;
    static int? Behind(Goal? g) => g is null ? null : g.Frustration * 1.6 >= g.Progress * .5 ? (g.Frustration > .05 ? g.SetBackBy : null) : g.HelpedBy;

    static double Needed(SuggestionWeight s) => s switch { SuggestionWeight.Everyday => 0, SuggestionWeight.Development => .12, _ => .35 };

    List<string> Benefits(Act act, Pressure p, Reaction? answer, string them, Question? open)
    {
        var l = new List<string>();
        if (p.Goal is not null) l.Add($"Gives {w.Last(act.Actor)} something to do about wanting to {Motivation.Goal(w, p.Goal)}.");
        if (p.Blocker is not null) l.Add($"Makes something of {w.Last(p.Blocker)} being in {w.Last(act.Actor)}'s way.");
        if (p.Grievance is not null) l.Add($"Picks up something left unsettled with {w.Last(p.Grievance.Against)}.");
        if (answer?.CloseCall == true) l.Add($"{w.Last(them)}'s answer could go either way.");
        if (open is { AudienceKnows: true }) l.Add("The audience is already wondering about it.");
        return l;
    }

    static string Lower(string s) => s.StartsWith("They") || s.StartsWith("It ") ? char.ToLower(s[0]) + s[1..] : s;

    // ── A short list of different ideas ─────────────────────────────────────

    IEnumerable<Suggestion> Pick(IEnumerable<Suggestion> all, int most)
    {
        var left = all.OrderByDescending(s => s.Score).ThenBy(s => s.Headline, StringComparer.Ordinal).ToList();
        var got = new List<Suggestion>();
        while (got.Count < most && left.Count > 0)
        {
            // The booker knows they can book matches. Two of those are enough on a list of ideas.
            if (got.Count(g => g.Weight == SuggestionWeight.Everyday) >= Math.Max(1, most / 3)) left.RemoveAll(s => s.Weight == SuggestionWeight.Everyday);
            if (left.Count == 0) break;
            var next = left.MaxBy(s => s.Score * got.Aggregate(1.0, (k, g) => k
                * (g.Act.Actor == s.Act.Actor ? .7 : 1) * (g.Act.Verb == s.Act.Verb ? .85 : 1)
                * (Pair(g.Act.Actor, g.Act.Target ?? "") == Pair(s.Act.Actor, s.Act.Target ?? "") ? .4 : 1)))!;
            left.Remove(next);
            got.Add(next);
        }
        return got;
    }

    /// <summary>Things that are working and want no interference.</summary>
    IEnumerable<Suggestion> Steady(List<string> active)
    {
        foreach (var a in active)
            foreach (var (b, t) in w.Characters[a].Ties)
                if (string.CompareOrdinal(a, b) < 0 && t.Roles.Any(r => r is Role.Friend or Role.Partner or Role.Ally or Role.Protege or Role.Mentor) && w.Available(b)
                    && t[Feeling.Trust] > .45 && w.TieIf(b, a) is { } u && u[Feeling.Trust] > .45 && t[Feeling.Resentment] < .1 && u[Feeling.Resentment] < .1 && t.Strain < .15 && u.Strain < .15
                    && !w.Questions.Any(q => q.Status == QuestionStatus.Open && (q.Who == a || q.Who == b) && q.Kind == QuestionKind.WhoseSide))
                    yield return new Suggestion(new Act(Verb.Help, a, b), $"Leave {w.Name(a)} and {w.Name(b)} as they are", .3, SuggestionWeight.Everyday)
                    { Steady = true, Benefits = ["It is working, and it will mean more later for having been left alone."] };
    }

    // ── Repetition ──────────────────────────────────────────────────────────

    (HashSet<(Verb, string, string)>, Dictionary<(string, string), int>, Dictionary<(Verb, string), int>) Recently()
    {
        var acts = new HashSet<(Verb, string, string)>(); var pairs = new Dictionary<(string, string), int>(); var tricks = new Dictionary<(Verb, string), int>();
        for (int i = w.Recent.Count - 1; i >= 0; i--)
        {
            w.Meter.Events++;
            if (!w.Events.TryGetValue(w.Recent[i], out var e) || w.Week - e.Week > 8) break;
            if (e.Act.Match is { } m) { foreach (var x in m.Winners) foreach (var y in m.Losers) { acts.Add((Verb.Compete, x, y)); acts.Add((Verb.Compete, y, x)); Count(x, y); } }
            else if (e.Act.Target is { } t) { acts.Add((e.Act.Verb, e.Act.Actor, t)); tricks[(e.Act.Verb, e.Act.Actor)] = tricks.GetValueOrDefault((e.Act.Verb, e.Act.Actor)) + 1; Count(e.Act.Actor, t); }
        }
        return (acts, pairs, tricks);
        void Count(string x, string y) => pairs[Pair(x, y)] = pairs.GetValueOrDefault(Pair(x, y)) + 1;
    }

    static (string, string) Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);
    static string Key(Act a) => $"{a.Verb}|{a.Actor}|{a.Target}";

    /// <summary>The booker has been shown these. Remembering that is not a fictional event.</summary>
    public void Shown(IEnumerable<Suggestion> s) { foreach (var x in s.Where(x => !x.Steady)) w.Suggested[Key(x.Act)] = w.Week; }
}
