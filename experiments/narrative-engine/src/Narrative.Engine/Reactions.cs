namespace Narrative;

/// <summary>One thing a character might do next, how likely, and why.</summary>
public sealed record Option(Act? Act, string Label, double Score, List<Reason> Reasons)
{
    /// <summary>0–1 across the options offered: how plausible it is beside the others.</summary>
    public double Plausibility { get; init; }
}

public sealed record Reaction(string Who, StoryEvent To, List<Option> Options, bool Invited)
{
    public Option Recommended => Options[0];
    /// <summary>The first two are close enough that either would be believed.</summary>
    public bool CloseCall => Options.Count > 1 && Options[1].Plausibility > Options[0].Plausibility * .72;
}

/// <summary>
/// Bounded choice: a handful of candidate replies, scored once, ranked, explained. It
/// recommends. It never acts.
/// </summary>
public static class Reactions
{
    /// <summary>How decisive the ranking is. Lower makes the best option win more often.</summary>
    const double Spread = .13;

    public static Reaction Answer(World w, StoryEvent asked, string? by = null)
    {
        string me = by ?? asked.Act.Target!;
        var c = w.Characters[me];
        var yes = Motivation.ToAccept(w, me, asked);
        double pro = yes.Where(r => r.Value > 0).Sum(r => r.Value), con = -yes.Where(r => r.Value < 0).Sum(r => r.Value);
        var options = new List<Option>();
        foreach (var s in Vocabulary.AnswersTo(asked.Act))
        {
            w.Meter.Candidates++;
            if (Score(w, c, asked, s, yes, pro, con) is not { } scored) continue;
            options.Add(new Option(
                new Act(Verb.Respond, me, asked.Act.Actor) { Stance = s, InResponseTo = asked.Id, Visibility = asked.Act.Visibility, Present = asked.Act.Present },
                Phrase.Reply(s, asked.Act.Verb), scored.Score, scored.Reasons));
        }
        return new Reaction(me, asked, Rank(options), true);
    }

    static (double Score, List<Reason> Reasons)? Score(World w, Character c, StoryEvent asked, Stance s, List<Reason> yes, double pro, double con)
    {
        string them = asked.Act.Actor;
        bool order = asked.Act.Verb == Verb.Order;
        Reason Plus(string why, double v, string from) => new(why, v, from);
        // The things that hold somebody back from saying no to this person in particular.
        double cost = yes.Where(r => r.Value > 0 && r.From is "fear" or "obligation").Sum(r => Math.Max(0, r.Value));
        double loyal = -yes.Where(r => r.Value < 0 && r.From == "obligation").Sum(r => r.Value);
        double fear = w.Regard0(c.Id, them)[Feeling.Fear];
        var (wary, why) = w.Wariness(c.Id, them);

        List<Reason> Share(double p, double n, params Reason[] more) =>
            yes.Select(r => r with { Value = r.Value * (r.Value > 0 ? p : n) }).Concat(more).Where(r => Math.Abs(r.Value) >= .01)
               .OrderByDescending(r => Math.Abs(r.Value)).ToList();

        List<Reason>? reasons = (s, order) switch
        {
            (Stance.Accept, _) => Share(1, 1),
            (Stance.Conditional, _) => Share(.8, .55, Plus("Setting terms takes nerve and tries patience", -.07 + .06 * c.Is(Trait.Guile), "temperament")),
            (Stance.Hedge, false) => Share(.5, .28, Plus("Not deciding is easier", .03 - .1 * (c.Is(Trait.Impulsiveness) - .5), "temperament")),
            (Stance.Decline, false) => [Plus("There is nothing in it for them", Math.Min(.12, con * .12), "goal"), Plus("It shows where their loyalty is", loyal * .45, "obligation"),
                                       Plus("It means turning down something they want", -pro * .12, "goal")],
            // Only somebody with cause goes on the attack over an offer.
            (Stance.Confront, _) => Math.Max(wary, OfferedBadly(yes)) is var cause && cause < .12 ? null
                : [Plus("They have cause to challenge them on it", cause * (.45 + .5 * c.Is(Trait.Pride)) + .1 * c.Is(Trait.Impulsiveness), wary > .12 ? "history" : "relationship"),
                   Plus($"It means picking a fight with {w.Last(them)}", -.1 - .5 * fear, "ordinary restraint")],

            (Stance.Hedge, true) => Share(.6, .42, Plus("It buys time and satisfies nobody", -.03 - .06 * c.Is(Trait.Impulsiveness), "temperament")),
            (Stance.Decline, true) => [Plus("They would have to go against what they feel", con * .52, "relationship"), Plus($"Refusing {w.Last(them)} has a price", -cost * .55, "obligation"),
                                      Plus("Saying no to their face takes some pride", .12 * (c.Is(Trait.Pride) - .4), "proud")],
            (Stance.StepAway, true) => [Plus("They want no part of it", con * .4, "relationship"), Plus("It is refusing without saying so", -cost * .38, "obligation")],
            (Stance.ProtectTarget, true) when asked.Act.AsksTarget is { } x && w.Care(c.Id, x) > .2 =>
                [Plus($"They would stand up for {w.Last(x)}", w.Care(c.Id, x) * (.4 + .6 * c.Holds(Value.Protectiveness)), "relationship"),
                 Plus($"It puts them openly against {w.Last(them)}", -cost * .75 - .12, "obligation")],
            (Stance.TurnOnSpeaker, true) when wary > .15 =>
                [Plus($"They have had enough of {w.Last(them)}", wary * (.6 + .4 * c.Is(Trait.Pride) + .2 * c.Is(Trait.Impulsiveness)), "history"),
                 Plus("There is no way back from it", -cost * .85 - .2, "obligation")],
            _ => null
        };
        if (reasons is null) return null;
        reasons = reasons.Where(r => Math.Abs(r.Value) >= .01).Select(r => r.From == "history" ? r with { Event = r.Event ?? why } : r).ToList();
        return (Motivation.Sum(reasons), reasons);
    }

    static double OfferedBadly(List<Reason> yes) =>
        yes.Where(r => r.Value < 0 && r.Because.Contains("running down")).Select(r => -r.Value * 1.5).DefaultIfEmpty(0).Sum();

    /// <summary>
    /// What somebody might do about an event nobody asked them about. Letting it go is always on
    /// the list and starts ahead, which is most of what keeps ordinary life ordinary.
    /// </summary>
    public static Reaction? Unprompted(World w, StoryEvent e, string me, double felt, string? at = null)
    {
        if (Math.Abs(felt) < .22 || !w.Characters.TryGetValue(me, out var c)) return null;
        string them = at ?? Culprit(e, me);
        if (them == me || !w.Characters.ContainsKey(them)) return null;
        var options = new List<Option>
        {
            new(null, felt < 0 ? "Let it go" : "Leave it unsaid", .16 + .12 * (1 - c.Is(Trait.Impulsiveness)) + .1 * (1 - c.Is(Trait.Vindictiveness)) - Math.Max(0, -felt) * .5,
                [new("Most things are not worth making into something", .2, "temperament")])
        };
        Verb[] verbs = felt < 0 ? [Verb.Confront, Verb.Challenge, Verb.Attack, Verb.Insult, Verb.WithdrawSupport] : [Verb.Praise, Verb.OfferHandshake];
        // Help nobody asked for can be thanked or thrown back.
        if (Motivation.Unasked(w, me, e, them)) verbs = [Verb.Praise, Verb.Confront, Verb.Criticise];
        // Somebody in charge has other ways to answer.
        if (felt < 0 && w.GroupsOf(me).Any(g => g.Leader == me && g.Members.Contains(them))) verbs = [.. verbs, Verb.Threaten, Verb.DenyOpportunity, Verb.Expel];
        foreach (var v in verbs)
        {
            if (v == Verb.WithdrawSupport && !w.Roles(me, them).Any(r => r is Role.Ally or Role.Partner or Role.Protege or Role.Friend)) continue;
            w.Meter.Candidates++;
            var act = new Act(v, me, them) { RefersTo = e.Id };
            // Getting ahead is not a reason to answer this, only a reason to enjoy answering it.
            var why = Motivation.ToDo(w, me, act).Select(r => r.From.StartsWith("goal") ? r with { Value = r.Value * .4 } : r).ToList();
            options.Add(new(act, Phrase.Would(w, act).Split(" could ")[1], Motivation.Sum(why) + (felt > 0 ? .1 * c.Is(Trait.Empathy) : 0), why));
        }
        return new Reaction(me, e, Rank(options), false);
    }

    static string Culprit(StoryEvent e, string me) =>
        e.Act.Match is { } m ? (m.Finish == Finish.Interference && m.Interferer is not null ? m.Interferer : m.Winners.FirstOrDefault(x => x != me) ?? e.Act.Actor) : e.Act.Actor;

    static List<Option> Rank(List<Option> options)
    {
        double top = options.Max(o => o.Score);
        double total = options.Sum(o => Math.Exp((o.Score - top) / Spread));
        return options.Select(o => o with { Plausibility = Math.Exp((o.Score - top) / Spread) / total })
            .OrderByDescending(o => o.Score).ThenBy(o => o.Label, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// How believable an authored act is. The booker is never stopped; they are told what the
    /// audience will need explaining.
    /// </summary>
    public static (double Score, List<Reason> Reasons, string Verdict) Coherence(World w, Act act)
    {
        if (!w.Characters.ContainsKey(act.Actor) || act.Match is not null) return (0, [], "A result needs no motive.");
        List<Reason> why; double score;
        if (act.Verb == Verb.Respond && act.InResponseTo is { } id && w.Events.TryGetValue(id, out var asked) && Vocabulary.AnswersTo(asked.Act).Length > 0)
        {
            var r = Answer(w, asked, act.Actor);
            var picked = r.Options.FirstOrDefault(o => o.Act?.Stance == act.Stance);
            if (picked is null) return (-1, [], $"Nothing in {w.Last(act.Actor)}'s history points this way. It needs explaining on screen.");
            why = picked.Reasons; score = picked.Score - r.Recommended.Score;
            return (score, why, score > -.05 ? "Entirely in character." : score > -.2 ? "Believable, though not what most would expect." : $"Against character. The expected answer was: {r.Recommended.Label.ToLowerInvariant()}.");
        }
        if (act.InResponseTo is { } oid && w.Events.TryGetValue(oid, out var order) && order.Act.Verb == Verb.Order)
        {
            why = Motivation.ToAccept(w, act.Actor, order); score = Motivation.Sum(why);
            return (score, why, score > 0 ? $"In character: {w.Last(order.Act.Actor)} told them to." : $"They were told to, and it goes against them. {why.First(r => r.Value < 0).Because}.");
        }
        if (w.Owes(act) is { } owe) return (0, [new("They are bound to", 1, "obligation")], $"They have no choice: {owe.Text}.");
        why = Motivation.ToDo(w, act.Actor, act); score = Motivation.Sum(why);
        return (score, why, score > .05 ? "In character." : score > -.12 ? "Nothing stands behind it yet, but nothing stands against it." : $"Against character. {why.First(r => r.Value < 0).Because}. It needs explaining on screen.");
    }
}
