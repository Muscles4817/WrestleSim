namespace Narrative;

/// <summary>Somebody gained or lost something. <see cref="By"/> is who is answerable; null means nobody is.</summary>
public sealed record Impact(string Who, Stake Stake, double Amount, string? By, string Why)
{
    /// <summary>How far <see cref="By"/> is to blame, 0–1. A sharp trick costs its victim as much as a crime does, and is less of one.</summary>
    public double Blame { get; init; } = 1;
}

/// <summary>
/// Turns an act into who gained and lost what. The only place that knows what a verb physically
/// does. Everything after this reads impacts, so a rule cannot special-case a verb.
/// </summary>
public static class Impacts
{
    /// <summary>What an offer is worth before it is answered: a gesture.</summary>
    const double Gesture = .25;

    public static List<Impact> Of(World w, Act act, bool imagined = false)
    {
        if (act.Match is { } m) return OfMatch(w, m);
        var list = new List<Impact>();
        var def = Vocabulary.Verbs[act.Verb];
        string why = Phrase.Did(w, act);

        if (act.Verb == Verb.Respond) return OfAnswer(w, act, why);

        // An offer is only words until it is taken up. An order is an imposition straight away.
        double scale = act.Intensity * (act.Crooked ? .5 : 1) * (def.Answers.Length > 0 && act.Verb is not Verb.Order and not Verb.Apologise && !imagined ? Gesture : 1);
        if (act.Target is { } t && w.Characters.ContainsKey(t))
            foreach (var (s, v) in def.Target) list.Add(new(t, s, v * scale, act.Actor, why));
        // Walking out on a group is felt by whoever leads it.
        else if (act.Target is { } g && w.Groups.TryGetValue(g, out var group) && group.Leader is { } leader && leader != act.Actor)
            foreach (var (s, v) in def.Target) list.Add(new(leader, s, v * scale, act.Actor, why));

        // Being told to turn on somebody they like is a wrong of its own, apart from being told.
        if (act.Verb == Verb.Order && act.Target is { } told && act.AsksTarget is { } mark && w.Characters.ContainsKey(told) && Math.Max(0, w.Care(told, mark)) is var fond && fond > .15)
            list.Add(new(told, Stake.Bond, -.8 * fond, act.Actor, $"{w.Last(act.Actor)} asked them to turn on {w.Last(mark)}"));

        foreach (var (s, v) in def.Actor)
        {
            // Hitting somebody only settles something if there was something to settle.
            if (s == Stake.Redress && act.Target is { } x && w.Wariness(act.Actor, x).Weight is var owed)
                { if (owed > .1) list.Add(new(act.Actor, s, v * scale * Math.Min(1, owed * 1.5), act.Actor, why)); }
            else list.Add(new(act.Actor, s, v * scale, act.Actor, why));
        }

        if (act.About is { } about && w.Characters.ContainsKey(about) && about != act.Actor && about != act.Target)
        {
            if (act.Verb == Verb.Defend) list.Add(new(about, Stake.Esteem, -.1 * act.Intensity, act.Actor, why));
            if (act.Verb == Verb.Attack) list.Add(new(about, Stake.Support, .5 * act.Intensity, act.Actor, why));   // on their behalf
        }

        if (act.FactId is { } f && w.Facts.TryGetValue(f, out var fact) && act.Verb is Verb.Reveal or Verb.Claim or Verb.Accuse or Verb.Prove
            && act.Asserts && fact.Damaging > 0 && fact.Subject != act.Actor)
            list.Add(new(fact.Subject, Stake.Esteem, -fact.Damaging, act.Actor, why));
        return list;
    }

    static List<Impact> OfAnswer(World w, Act act, string why)
    {
        var list = new List<Impact>();
        if (act.InResponseTo is not { } id || !w.Events.TryGetValue(id, out var asked)) return list;
        var def = Vocabulary.Verbs[asked.Act.Verb];
        string me = act.Actor, them = asked.Act.Actor;
        double share = act.Stance switch { Stance.Accept => 1, Stance.Conditional => .7, Stance.Hedge => .1, _ => 0 };

        if (asked.Act.Verb == Verb.Order)
        {
            switch (act.Stance)
            {
                case Stance.Accept: list.Add(new(them, Stake.Influence, .4, me, why)); list.Add(new(me, Stake.Belonging, .2, me, why)); break;
                case Stance.Hedge: list.Add(new(them, Stake.Influence, -.12, me, why)); break;
                case Stance.StepAway: list.Add(new(them, Stake.Influence, -.25, me, why)); break;
                default:
                    list.Add(new(them, Stake.Influence, act.Stance == Stance.Decline ? -.45 : -.6, me, why));
                    list.Add(new(me, Stake.Autonomy, .4, me, why));
                    break;
            }
            if (act.Stance == Stance.TurnOnSpeaker) { list.Add(new(them, Stake.Body, -.8, me, why)); list.Add(new(them, Stake.Esteem, -.4, me, why)); }
            if (act.Stance == Stance.ProtectTarget && asked.Act.AsksTarget is { } saved)
            { list.Add(new(saved, Stake.Body, .5, me, why)); list.Add(new(saved, Stake.Support, .6, me, why)); }
            return list;
        }

        foreach (var (s, v) in def.Target) if (share > 0) list.Add(new(me, s, v * share, them, why));
        foreach (var (s, v) in def.Actor) if (share > 0) list.Add(new(them, s, v * share, me, why));
        if (act.Stance is Stance.Decline or Stance.Confront)
            list.Add(new(them, Stake.Esteem, act.Stance == Stance.Confront ? -.3 : -.15, me, why));
        return list;
    }

    static List<Impact> OfMatch(World w, MatchResult m)
    {
        var list = new List<Impact>();
        double stake = Math.Max(.35, Math.Max(m.Opportunity * .8, m.Title is { } t && w.Titles.TryGetValue(t, out var title) ? .6 + .4 * title.Prestige : 0));
        string? crook = m.Finish switch
        {
            Finish.Interference => m.Interferer,
            Finish.Cheated or Finish.Exploited => m.Winners.FirstOrDefault(),
            _ => null
        };
        double blame = m.Finish == Finish.Exploited ? .35 : 1;
        bool inOnIt = InOnIt(w, m);

        foreach (var x in m.Winners)
        {
            list.Add(new(x, Stake.Victory, stake, m.Finish == Finish.Interference ? m.Interferer : null, "won"));
            if (m.Finish == Finish.Interference && !inOnIt) list.Add(new(x, Stake.Autonomy, -.3, m.Interferer, "won by help they had not asked for"));
        }
        foreach (var x in m.Losers)
        {
            double cost = x == m.Beaten || m.Losers.Count == 1 ? 1 : .45;
            // A fair loss has nobody answerable. That single null is why defeats do not breed grudges.
            list.Add(new(x, Stake.Victory, -stake * cost, crook, crook is null ? "lost fairly" : m.Finish == Finish.Exploited ? $"{w.Last(crook)} took advantage of them" : $"{w.Last(crook)} cost them the match") { Blame = blame });
            if (crook is not null && inOnIt && m.Winners[0] != crook) list.Add(new(x, Stake.Victory, -stake * cost * .6, m.Winners[0], $"{w.Last(m.Winners[0])} won it on somebody else's work"));
            if (m.Finish == Finish.Mistake && x == m.Beaten) list.Add(new(x, Stake.Esteem, -.2, null, "cost themselves the match"));
        }
        foreach (var x in m.StoodOut) list.Add(new(x, Stake.Esteem, .25 + .2 * m.Reception, null, "stood out"));
        if (m.Opportunity > 0) foreach (var x in m.Winners) list.Add(new(x, Stake.Opportunity, m.Opportunity, null, "earned an opportunity"));
        return list;
    }

    /// <summary>Whether the winner is taken to have wanted the help: the booker says, or the ties do.</summary>
    public static bool InOnIt(World w, MatchResult m) =>
        m.Finish != Finish.Interference || m.Interferer is null || m.Winners.Count == 0 ? false
        : m.WinnerInOnIt ?? w.Roles(m.Interferer, m.Winners[0]).Any(r => r is Role.Subordinate or Role.Stablemate or Role.Ally or Role.Partner);
}
