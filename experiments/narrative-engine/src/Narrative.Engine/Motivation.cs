namespace Narrative;

/// <summary>One reason for or against doing something.</summary>
public sealed record Reason(string Because, double Value, string From, int? Event = null);

/// <summary>
/// Why a character would or would not do something. The same function scores a reply, a
/// suggestion and how believable an authored action is, so the three can never disagree about
/// who somebody is.
/// </summary>
public static class Motivation
{
    /// <summary>How badly a goal wants feeding just now.</summary>
    public static double Need(Goal g) => g.Status != GoalStatus.Active ? 0 : g.Importance * (.55 + .6 * g.Frustration) * (1 - .35 * g.Progress);

    /// <summary>How far this impact bears on this goal, 0–1.</summary>
    public static double Bears(World w, string me, Goal g, Impact i, string? counterpart)
    {
        if (g.Kind == GoalKind.Protect) return i.Who == g.About ? .8 : 0;
        if (g.Kind == GoalKind.GuideOthers && i.Who != me)
            return w.Roles(i.Who, me).Contains(Role.Protege) && i.Stake is Stake.Victory or Stake.Esteem or Stake.Opportunity ? .4 : 0;
        if (i.Who != me || !Vocabulary.Needs[g.Kind].TryGetValue(i.Stake, out var v)) return 0;
        double them = counterpart is not null && w.Characters.TryGetValue(counterpart, out var c) ? c.Standing : 50;
        return v * g.Kind switch
        {
            GoalKind.DefeatOpponent => counterpart == g.About ? 1 : .05,
            GoalKind.DefeatElite    => them >= 75 ? 1 : .15,
            // Authority is over the people in the group, not over anybody who will listen.
            GoalKind.HoldAuthority  => counterpart is not null && w.Groups.TryGetValue(g.About ?? "", out var grp) && grp.Members.Contains(counterpart) ? 1 : .25,
            GoalKind.WinTitle       => i.Stake == Stake.Opportunity && counterpart is not null && w.Titles.TryGetValue(g.About ?? "", out var t) && t.Holder == counterpart ? 1 : .5,
            _ => 1
        };
    }

    /// <summary>
    /// Reasons that come from what an act would give and take. Each impact counts in full for the
    /// goal it bears on most and only a little for the others, so owning many similar goals does
    /// not make somebody more easily pleased.
    /// </summary>
    static void Gains(World w, string me, List<Impact> impacts, string? counterpart, double credit, List<Reason> r)
    {
        var c = w.AgeGoals(w.Characters[me]);
        var per = new Dictionary<Goal, double>();
        foreach (var i in impacts)
        {
            double share = 1;
            foreach (var (g, v) in c.Goals.Select(g => (g, v: Bears(w, me, g, i, counterpart) * Need(g))).Where(x => x.v > 0).OrderByDescending(x => x.v))
            {
                per[g] = per.GetValueOrDefault(g) + i.Amount * v * share * (i.Amount > 0 ? credit : 1);
                share *= .3;
            }
            if (i.Who == me)
            {
                if (i.Stake == Stake.Autonomy) r.Add(new(i.Amount < 0 ? "It means answering to somebody" : "It is their own decision", i.Amount * c.Holds(Value.Independence) * .6, "values independence"));
                if (i.Stake == Stake.Esteem && i.Amount < 0) r.Add(new("It costs them face", i.Amount * c.Is(Trait.Pride) * .5, "proud"));
            }
        }
        foreach (var (g, v) in per) if (Math.Abs(v) > .005) r.Add(new($"{(v > 0 ? "Serves" : "Works against")} their wish to {Goal(w, g)}", v, g.Frustration > .25 ? "goal, and it has been going badly" : "goal", g.Frustration > .05 ? g.SetBackBy : null));
    }

    /// <summary>
    /// Whether somebody stands between them and something they want, and how much. Goals say what
    /// a character needs; this says who is stopping them having it, which nothing else did.
    /// </summary>
    public static (double Value, Goal? Goal, int? Event) InTheWay(World w, string me, string them)
    {
        (double, Goal?, int?) worst = (0, null, null);
        if (!w.Characters.TryGetValue(them, out var t)) return worst;
        var c = w.Characters[me];
        foreach (var g in c.Goals)
        {
            double need = Need(g); if (need < .2) continue;
            void Is(double v, int? e = null) { if (need * v > worst.Item1) worst = (need * v, g, e); }
            switch (g.Kind)
            {
                case GoalKind.WinTitle:
                    foreach (var b in w.Titles.Values) if (b.Holder == them && (g.About is null || g.About == b.Id) && t.Standing - c.Standing < 20) Is(.5, g.SetBackBy);
                    break;
                case GoalKind.KeepTitle:
                    foreach (var q in w.QuestionsOn(me)) if (q.Status == QuestionStatus.Open && (q.Kind == QuestionKind.WasItSettled && q.Who == them || q.Kind == QuestionKind.WillAnswer && q.Who == me && q.About == them)) Is(.8, q.Origin);
                    break;
                case GoalKind.Influence:
                    // Whoever already has the ear of somebody they have been working on.
                    foreach (var q in w.QuestionsOn(me)) if (q.About == me && q.Kind is QuestionKind.WillAnswer or QuestionKind.WhoseSide && w.Week - q.TouchedWeek < 10 && w.Holding(q.Who, Role.Mentor) == them) Is(.8, q.Origin);
                    break;
                case GoalKind.HoldAuthority when w.Roles(them, me).Contains(Role.Subordinate): Is(Math.Min(1, w.Regard0(me, them).Strain * 2), w.Regard0(me, them).StrainFrom.LastOrDefault()); break;
                case GoalKind.Independence when w.Roles(them, me).Contains(Role.Leader): Is(Math.Min(1, w.Regard0(me, them).Strain * 2), w.Regard0(me, them).StrainFrom.LastOrDefault()); break;
                case GoalKind.Recognition when w.Roles(them, me).Contains(Role.Stablemate): Is(Math.Min(1, w.Regard0(me, them)[Feeling.Resentment] * 4), g.SetBackBy); break;
            }
        }
        return worst.Item3 == 0 ? (worst.Item1, worst.Item2, null) : worst;
    }

    /// <summary>How ready they are to deal with somebody in the way by foul means.</summary>
    static double Ruthless(Character c) => Math.Clamp(.15 + .5 * c.Is(Trait.Guile) + .5 * c.Holds(Value.Winning) - .6 * c.Holds(Value.FairPlay), 0, 1);

    /// <summary>Why <paramref name="me"/> would do this unprompted.</summary>
    public static List<Reason> ToDo(World w, string me, Act act)
    {
        w.Meter.Evaluations++;
        var r = new List<Reason>();
        var c = w.Characters[me];
        var def = Vocabulary.Verbs[act.Verb];
        var impacts = Impacts.Of(w, act, imagined: true);
        // An offer might be refused, so what it would bring is discounted.
        Gains(w, me, impacts, act.Target, def.Answers.Length > 0 ? .75 : 1, r);
        Others(w, me, impacts, r);

        if (act.Target is { } t && w.Characters.ContainsKey(t))
        {
            bool hostile = def.Target.GetValueOrDefault(Stake.Body) < 0 || def.Target.GetValueOrDefault(Stake.Esteem) < 0;
            bool warm = !hostile && act.Verb is not Verb.Challenge and not Verb.Compete and not Verb.Order;
            var (wary, why) = w.Wariness(me, t);
            var (block, wish, since) = hostile || act.Verb is Verb.Challenge ? InTheWay(w, me, t) : default;
            if (block > .05) r.Add(new($"{w.Last(t)} is in the way of their wish to {Goal(w, wish!)}", block * (hostile ? Ruthless(c) * (.5 + .7 * def.Force) : .3), "goal, and somebody blocking it", since));
            if (act.Verb == Verb.Order && act.AsksTarget is { } mark)
            {
                var (b2, wish2, since2) = InTheWay(w, me, mark); var (w2, why2) = w.Wariness(me, mark);
                if (b2 > .05) r.Add(new($"{w.Last(mark)} is in the way of their wish to {Goal(w, wish2!)}", b2 * Ruthless(c) * .8, "goal, and somebody blocking it", since2));
                if (w2 > .1) r.Add(new($"They have not forgotten what {w.Last(mark)} did", w2 * (.3 + .4 * c.Is(Trait.Vindictiveness)), "history", why2));
            }
            if (hostile)
            {
                if (wary > .1) r.Add(new($"They have not forgotten what {w.Last(t)} did", wary * (.35 + .5 * c.Is(Trait.Vindictiveness)) * (.5 + .5 * def.Force), "history", why));
                r.Add(new("It is not something to do lightly", -def.Force * (.2 + .25 * c.Is(Trait.Empathy)) * (1 - w.Enmity(me, t)), "ordinary restraint"));
                double fear = w.Regard0(me, t)[Feeling.Fear];
                if (fear > .1) r.Add(new($"They are afraid of {w.Last(t)}", -fear * (.3 + .5 * def.Force), "fear"));
            }
            if (act.Verb is Verb.Attack or Verb.Protect or Verb.Confront && w.JustHurt(t, me) is { } hurt)
                r.Add(new($"{w.Last(t)} was going after {w.Last(hurt.Act.Target)}", w.Care(me, hurt.Act.Target!) * (.3 + .6 * c.Holds(Value.Protectiveness)), "relationship", hurt.Id));
            if (warm && wary > .1) r.Add(new($"There is bad blood with {w.Last(t)}", -wary * (.6 + .4 * c.Is(Trait.Pride)), "history", why));
            // Breaking something that exists needs more than a taste for independence.
            if (act.Verb is Verb.WithdrawSupport or Verb.LeaveGroup or Verb.Expel or Verb.Abandon) Break(w, me, t, r);
            if (def.Offers == Role.Mentor && w.Characters[t].Standing > c.Standing) r.Add(new("They have nothing to teach somebody above them", -.4, "standing"));
        }
        else if (act.Verb == Verb.LeaveGroup && act.Target is { } gid && w.Groups.TryGetValue(gid, out var left) && left.Leader is { } boss) Break(w, me, boss, r);
        if (act.RefersTo is { } rid && act.Target is { } helper && w.Events.TryGetValue(rid, out var past) && Unasked(w, me, past, helper))
        {
            double gain = c.Goals.Select(g => Vocabulary.Needs[g.Kind].GetValueOrDefault(Stake.Victory) * Need(g)).DefaultIfEmpty(0).Max(), shame = Shame(c);
            bool thanks = act.Verb == Verb.Praise;
            r.Add(new("They did want to win", thanks ? gain * .7 : -gain * .4, "goal", rid));
            r.Add(new("It is not how they wanted to win", thanks ? -shame * .9 : shame * 1.1, "fair play", rid));
        }
        if (act.Crooked) r.Add(new("It means breaking the rules", c.Holds(Value.Winning) * .25 - c.Holds(Value.FairPlay) * .5, "fair play"));
        Temper(c, def.Force, r);
        return Tidy(r);
    }

    public static double Shame(Character c) => c.Holds(Value.FairPlay) * .55 - c.Holds(Value.Winning) * .3;

    /// <summary>Whether this was somebody winning a match for <paramref name="me"/> without being asked.</summary>
    public static bool Unasked(World w, string me, StoryEvent e, string by) =>
        e.Act.Match is { Finish: Finish.Interference } m && m.Interferer == by && m.Winners.Contains(me) && !Impacts.InOnIt(w, m);

    static void Break(World w, string me, string them, List<Reason> r)
    {
        var (wary, why) = w.Wariness(me, them);
        r.Add(new("They would be giving up a settled place", -(.3 + .4 * w.Regard0(me, them).Depth) * (1 - w.Enmity(me, them)), "habit"));
        if (wary > .1) r.Add(new($"They have cause to be done with {w.Last(them)}", wary * (.5 + .4 * w.Characters[me].Is(Trait.Pride)), "history", why));
    }

    /// <summary>What it does to people they care about, or cannot stand.</summary>
    static void Others(World w, string me, List<Impact> impacts, List<Reason> r)
    {
        var c = w.Characters[me];
        foreach (var by in impacts.Where(i => i.Who != me && w.Characters.ContainsKey(i.Who)).GroupBy(i => i.Who))
        {
            double care = w.Care(me, by.Key);
            if (care < 0) care *= .25 + .6 * c.Is(Trait.Vindictiveness);
            double net = Strongest(by.Select(i => i.Amount));
            double v = care * net * .7;
            // Doing harm to somebody owed better costs more, by how much loyalty means to them.
            double owed = by.Where(i => i.Amount < 0).Select(i => -i.Amount * w.Expects(by.Key, me, i.Stake)).DefaultIfEmpty(0).Max();
            if (owed > 0) r.Add(new($"{w.Last(by.Key)} is owed better from them", -owed * (.15 + .5 * c.Holds(Value.Loyalty)) * (.4 + .6 * Math.Max(0, care)), "obligation"));
            if (Math.Abs(v) > .02) r.Add(new(v > 0 == net > 0 ? $"They care about {w.Last(by.Key)}" : $"They have no love for {w.Last(by.Key)}", v, "relationship"));
        }
    }

    static void Temper(Character c, double force, List<Reason> r)
    {
        double v = (c.Is(Trait.Impulsiveness) - .5) * (force - .25) * .5;
        if (Math.Abs(v) > .02) r.Add(new(v > 0 == force > .25 ? "They act before they think" : "They prefer to take their time", v, "temperament"));
    }

    /// <summary>The largest counts in full and the rest at 0.3: several small effects never add up to a disaster.</summary>
    public static double Strongest(IEnumerable<double> values)
    {
        double Side(IEnumerable<double> xs) { double t = 0, k = 1; foreach (var x in xs.OrderByDescending(x => x)) { t += x * k; k = .3; } return t; }
        var all = values.ToList();
        return Side(all.Where(x => x > 0)) - Side(all.Where(x => x < 0).Select(x => -x));
    }

    // ── Answers ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Everything that speaks for and against saying yes. Every other answer is a point on the
    /// line between the two, so this is evaluated once and the answers are read off it.
    /// </summary>
    public static List<Reason> ToAccept(World w, string me, StoryEvent asked)
    {
        w.Meter.Evaluations++;
        var r = new List<Reason>();
        var c = w.Characters[me];
        var act = asked.Act;
        string them = act.Actor;
        var def = Vocabulary.Verbs[act.Verb];
        var t = w.Regard0(me, them);
        var (wary, why) = w.Wariness(me, them);

        // Do they believe it?
        double faith = Math.Clamp(.35 + .4 * c.Is(Trait.Trustfulness) + .45 * t[Feeling.Trust] + .15 * t[Feeling.Respect] - .6 * wary, .05, 1);
        if (act.Verb == Verb.Order)
        {
            double obey = w.Roles(them, me).Contains(Role.Leader) ? 1 : w.Roles(them, me).Any() ? .4 : .05;
            r.Add(new($"{w.Last(them)} is entitled to ask", obey * (.22 + .35 * c.Holds(Value.Authority) + .25 * c.Holds(Value.Loyalty)) * (.4 + .6 * Math.Clamp(.5 + .5 * t[Feeling.Trust], 0, 1)), "obligation"));
            if (t[Feeling.Fear] > .05) r.Add(new($"They are afraid of {w.Last(them)}", t[Feeling.Fear] * .7, "fear"));
            // Being seen to be useful pays, for somebody who wants what the leader can give.
            double favour = c.Goals.Where(g => g.Kind is GoalKind.Recognition or GoalKind.WinTitle or GoalKind.CompetitiveSuccess or GoalKind.Acceptance or GoalKind.KeepAlliances).Select(Need).DefaultIfEmpty(0).Max();
            r.Add(new($"Staying in {w.Last(them)}'s favour helps them get on", obey * favour * .4 * Math.Clamp(.6 + .6 * t[Feeling.Trust], .1, 1), "goal"));
            if (wary > .1) r.Add(new($"They resent {w.Last(them)}", -wary * (.45 + .3 * c.Is(Trait.Pride)), "history", why));
            r.Add(new("They do not like being told what to do", -(.03 + .2 * c.Holds(Value.Independence)), "values independence"));
            if (act.Asks is { } v && act.AsksTarget is { } x)
                r.AddRange(ToDo(w, me, new Act(v, me, x)).Where(q => q.From is "relationship" or "obligation" or "history" or "ordinary restraint" or "fear")
                    // They are not answerable for it in the same way when it is an order.
                    .Select(q => q.From == "ordinary restraint" ? q with { Value = q.Value * .5 } : q));
            return Tidy(r);
        }

        var impacts = def.Target.Select(p => new Impact(me, p.Key, p.Value * act.Intensity, them, "")).ToList();
        Gains(w, me, impacts, them, act.Verb is Verb.OfferMentorship or Verb.OfferAlliance or Verb.Recruit or Verb.RequestHelp or Verb.Apologise ? faith * 1.15 : 1, r);
        if (def.Target.GetValueOrDefault(Stake.Bond) > 0 || act.Verb is Verb.RequestHelp)
        {
            double care = w.Care(me, them) * .4 + Math.Max(0, t[Feeling.Respect]) * .15 + .08 * c.Is(Trait.Empathy);
            r.Add(new(care >= 0 ? $"They think well enough of {w.Last(them)}" : $"They do not want {w.Last(them)}'s friendship", care, "relationship"));
        }
        if (act.Verb == Verb.Apologise && wary > .1)
            r.Add(new("They want to put it behind them", wary * c.Is(Trait.Empathy) * .3, "temperament"));
        if (faith < .55 && act.Verb is not Verb.Challenge)
            r.Add(new($"They doubt {w.Last(them)} means it", -(.55 - faith) * .7, wary > .1 ? "history" : "distrust", why));
        if (wary > .1) r.Add(new($"They have not forgotten what {w.Last(them)} did", (act.Verb == Verb.Challenge ? .5 : -.75) * wary * (.4 + .4 * c.Is(Trait.Vindictiveness) + .2 * c.Is(Trait.Pride)), "history", why));
        if (act.Verb == Verb.Challenge)
        {
            r.Add(new("Backing down would cost them face", c.Is(Trait.Pride) * .15, "proud"));
            double gap = w.Characters[them].Standing - c.Standing;
            if (gap < -25) r.Add(new($"There is little to gain from {w.Last(them)}", gap / 100 * .5, "standing"));
        }

        if (act.Crooked)
        {
            r.Add(new("They would rather win than not", c.Holds(Value.Winning) * .35, "wants to win"));
            r.Add(new("It means breaking the rules", -c.Holds(Value.FairPlay) * .55, "fair play"));
        }

        // Somebody already has the place being offered.
        if (def.Offers is { } role && Vocabulary.Exclusive(role) && w.Holding(me, role) is { } incumbent && incumbent != them)
        {
            double bond = w.Bond(me, incumbent);
            double here = w.Available(incumbent) ? 1 : .8;     // away, not gone: loyalty holds, the need is a little less met
            r.Add(new($"{w.Last(incumbent)} is already their {role.ToString().ToLowerInvariant()}", -bond * (.12 + .5 * c.Holds(Value.Loyalty)) * here, "obligation"));
        }
        if (act.Verb == Verb.Recruit && w.GroupsOf(me).FirstOrDefault(g => g.Id != act.About) is { } own)
            r.Add(new($"They already belong to {w.Name(own.Id)}", -(.1 + .5 * c.Holds(Value.Loyalty)), "obligation"));

        // What the speaker has just been saying about people they care about.
        foreach (var e in Slighted(w, me, asked))
            r.Add(new($"{w.Last(them)} was just running down {w.Last(e.Act.Target)}", -.35 * Math.Max(0, w.Care(me, e.Act.Target!)) * (.5 + .5 * c.Holds(Value.Loyalty)), "relationship", e.Id));
        return Tidy(r);
    }

    static IEnumerable<StoryEvent> Slighted(World w, string me, StoryEvent asked)
    {
        if (asked.Segment is null) yield break;
        for (int id = asked.Id - 1; id > asked.Id - 12; id--)
            if (w.Events.TryGetValue(id, out var e) && e.Segment == asked.Segment && e.Act.Actor == asked.Act.Actor && e.Act.Target is { } x && x != me
                && w.Characters.ContainsKey(x) && Vocabulary.Verbs[e.Act.Verb].Target.GetValueOrDefault(Stake.Esteem) < 0 && w.Knows(me, e)) yield return e;
    }

    static List<Reason> Tidy(List<Reason> r) =>
        r.Where(x => Math.Abs(x.Value) >= .01).OrderByDescending(x => Math.Abs(x.Value)).ThenBy(x => x.Because, StringComparer.Ordinal).ToList();

    public static double Sum(IEnumerable<Reason> r) => r.Sum(x => x.Value);

    public static string Goal(World w, Goal g) => g.Kind switch
    {
        GoalKind.WinTitle => $"win {(g.About is null ? "a championship" : w.Name(g.About))}", GoalKind.KeepTitle => $"keep {w.Name(g.About)}",
        GoalKind.CompetitiveSuccess => "succeed in the ring", GoalKind.DefeatElite => "beat the best",
        GoalKind.DefeatOpponent => $"beat {w.Last(g.About)}{(g.Occasion is null ? "" : " at " + g.Occasion)}",
        GoalKind.Recognition => "be recognised", GoalKind.Independence => "stand on their own", GoalKind.HoldAuthority => "stay in charge",
        GoalKind.Influence => "have influence over others", GoalKind.Acceptance => "be accepted", GoalKind.Protect => $"protect {w.Last(g.About)}",
        GoalKind.GuideOthers => "bring others on", GoalKind.Legacy => "leave something behind", GoalKind.KeepAlliances => "keep useful allies", _ => ""
    };
}
