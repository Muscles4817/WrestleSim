namespace Narrative;

/// <summary>
/// What an act could mean, from the point of view of somebody with a particular set of
/// knowledge. Several readings can be true at once; each says what it rests on. The reader that
/// knows everything and the audience can disagree, and that gap is information.
/// </summary>
public static class Readings
{
    public static List<Reading> Of(World w, StoryEvent e, List<Impact> impacts, string? viewpoint = null)
    {
        var a = e.Act;
        var r = new List<Reading>();
        void Add(ReadingKind k, double s, string why) { if (s >= .08) r.Add(new(k, Math.Min(1, s), why)); }
        if (a.Match is { } m)
        {
            Add(ReadingKind.Competition, m.Finish is Finish.Clean or Finish.Mistake ? .9 : .5, "it was a match");
            if (m.Finish == Finish.Interference && m.Interferer is not null && m.Winners.Count > 0)
            {
                bool inOnIt = Impacts.InOnIt(w, m);
                Add(ReadingKind.Support, inOnIt ? .6 : .35, $"{w.Last(m.Interferer)} helped {w.Last(m.Winners[0])} win");
                if (!inOnIt) Add(ReadingKind.SelfInterest, .4, $"{w.Last(m.Winners[0])} never asked for it");
            }
            return Sorted(r);
        }
        string A = a.Actor;
        string? B = a.Target is { } tt && w.Characters.ContainsKey(tt) ? tt : a.Target is { } gg && w.Groups.TryGetValue(gg, out var grp) ? grp.Leader : null;
        if (a.Verb == Verb.Respond) return Sorted(OfAnswer(w, e, Add, r));
        // Paying what is owed says nothing about how anybody feels.
        if (a.Verb != Verb.Help && w.Owes(a) is { } owe) { Add(ReadingKind.Obedience, .8, $"it was owed: {owe.Text}"); return r; }
        if (B is null || B == A) return r;

        double harm = -impacts.Where(i => i.Who == B && i.Amount < 0 && i.By == A).Select(i => i.Amount).DefaultIfEmpty(0).Min();
        double help = impacts.Where(i => i.Who == B && i.Amount > 0 && i.By == A).Select(i => i.Amount).DefaultIfEmpty(0).Max();
        if (Vocabulary.Verbs[a.Verb].Answers.Length > 0 && a.Verb != Verb.Order) help = Vocabulary.Verbs[a.Verb].Target.Values.Max() * .7;

        if (harm > 0 && help < harm)
        {
            double broken = impacts.Where(i => i.Who == B && i.Amount < 0).Select(i => -i.Amount * w.Expects(B, A, i.Stake)).DefaultIfEmpty(0).Max();
            double bond = w.Bond(B, A);
            double explained = 0;

            double enmity = Math.Max(w.Enmity(A, B), w.Enmity(B, A));
            Add(ReadingKind.Hostility, harm * enmity * 1.2, "there was already bad blood"); explained = Math.Max(explained, enmity);

            var owed = w.HeldBy(A).Where(g => g.Against == B && g.Status is GrievanceStatus.Open or GrievanceStatus.Dormant).OrderByDescending(g => g.Weight).FirstOrDefault();
            if (owed is not null && (viewpoint is null || owed.Public || viewpoint == A))
            {
                bool wrongly = owed.RestsOnFact is { } f && w.Facts.TryGetValue(f, out var fact) && !fact.True;
                // Only somebody who knows it is false can read it as a mistake.
                bool seen = wrongly && (viewpoint is null || w.BeliefOf(viewpoint, owed.RestsOnFact!.Value)?.Confidence < -.4 || viewpoint == B);
                Add(seen ? ReadingKind.MistakenRetaliation : ReadingKind.Revenge, harm * (.55 + .6 * owed.Weight),
                    seen ? $"{w.Last(A)} blames {w.Last(B)} for something that did not happen" : $"{w.Last(A)} had this against {w.Last(B)}: {owed.Nature}");
                explained = Math.Max(explained, .8);
            }

            var (saved, cause) = ActingFor(w, e, B);
            if (saved is not null && w.Care(A, saved) is var care && care > .1)
            { Add(ReadingKind.Protection, harm * (.6 + .6 * care), $"{w.Last(B)} was going after {w.Last(saved)}{cause}"); explained = Math.Max(explained, .85); }
            else if (saved is not null) { Add(ReadingKind.Protection, harm * .5, $"{w.Last(B)} was going after {w.Last(saved)}, who {w.Last(A)} barely knows"); explained = Math.Max(explained, .5); }

            if (w.QuestionsOn(B).Any(q => q.Status == QuestionStatus.Open && q.Kind == QuestionKind.WillAnswer && q.Who == B && q.About == A
                                     && w.Events.TryGetValue(q.Origin, out var o) && o.Act.Verb == Verb.Challenge))
            { Add(ReadingKind.Provocation, harm * .85, $"{w.Last(B)} still has not answered {w.Last(A)}'s challenge"); explained = Math.Max(explained, .8); }

            if (a.InResponseTo is { } oid && w.Events.TryGetValue(oid, out var ord) && ord.Act.Verb == Verb.Order)
            { Add(ReadingKind.Obedience, .7, $"{w.Last(ord.Act.Actor)} ordered it"); explained = Math.Max(explained, .7); }

            if (w.Roles(B, A).Contains(Role.Leader)) { Add(ReadingKind.Defiance, harm * .8, $"{w.Last(B)} leads them"); }

            // Betrayal is not explained away by enmity, but protecting somebody does soften it.
            Add(ReadingKind.Betrayal, broken * bond * 1.35 * (r.Any(x => x.Kind == ReadingKind.Protection) ? .6 : 1),
                $"{w.Last(B)} trusted them, as {string.Join(" and ", w.Roles(A, B).Distinct().Select(x => x.ToString().ToLowerInvariant()).DefaultIfEmpty("somebody close"))}");

            if (a.Motive != Motive.None) { Add(FromMotive(a.Motive), harm * .7, "the booker says so"); explained = Math.Max(explained, .75); }
            Add(ReadingKind.Unexplained, harm * (1 - explained) * .9 - .1, "nothing the viewer has seen accounts for it");
        }
        else if (help > 0)
        {
            var def = Vocabulary.Verbs[a.Verb];
            double gain = Motivation.ToDo(w, A, a with { }).Where(x => x.From.StartsWith("goal")).Sum(x => x.Value);
            double fond = Math.Max(0, w.Care(A, B));
            Add(ReadingKind.Support, help * (.55 + .5 * fond), fond > .2 ? "they are close" : "it helps them");
            // Seen from outside, self-interest needs a reason to suspect it.
            double suspect = Math.Max(w.Characters[A].Is(Trait.Guile) * (viewpoint is null ? 1 : .5), a.Motive == Motive.SelfInterest && viewpoint is null ? 1 : 0);
            Add(ReadingKind.SelfInterest, Math.Clamp(gain * 1.6, 0, 1) * suspect * (1 - .5 * fond), $"there is something in it for {w.Last(A)}");
            var broken = w.Wariness(B, A);
            if (broken.Weight > .15 || w.Wariness(A, B).Weight > .15) Add(ReadingKind.Reconciliation, help * (.5 + broken.Weight * .6), "there is something between them to mend");
            if (def.Offers is { } role && Vocabulary.Exclusive(role) && w.Holding(B, role) is { } inc && inc != A)
                Add(ReadingKind.Undermining, .6 * w.Bond(B, inc) + .1, $"{w.Last(inc)} is already their {role.ToString().ToLowerInvariant()}");
        }
        return Sorted(r);
    }

    static List<Reading> OfAnswer(World w, StoryEvent e, Action<ReadingKind, double, string> add, List<Reading> r)
    {
        if (e.Act.InResponseTo is not { } id || !w.Events.TryGetValue(id, out var asked)) return r;
        string me = e.Act.Actor, them = asked.Act.Actor;
        bool refused = e.Act.Stance is Stance.Decline or Stance.StepAway or Stance.ProtectTarget or Stance.TurnOnSpeaker or Stance.Confront;
        var yes = Motivation.ToAccept(w, me, asked);
        double con = -yes.Where(x => x.Value < 0).Sum(x => x.Value);
        if (asked.Act.Verb == Verb.Order)
        {
            if (e.Act.Stance == Stance.Accept)
            {
                add(ReadingKind.Obedience, .7, $"{w.Last(them)} asked and they did it");
                add(ReadingKind.Reluctance, con * .9, yes.FirstOrDefault(x => x.Value < 0)?.Because.ToLowerInvariant() ?? "");
            }
            else
            {
                if (e.Act.Stance is Stance.Hedge or Stance.StepAway) add(ReadingKind.Reluctance, .3 + con * .5, "they did not refuse outright");
                else add(ReadingKind.Defiance, w.Roles(them, me).Contains(Role.Leader) ? .55 : .25, $"{w.Last(them)} expected to be obeyed");
                if (asked.Act.AsksTarget is { } x) add(ReadingKind.Loyalty, Math.Max(0, w.Care(me, x)) * 1.1, $"it would have been {w.Last(x)}");
                add(ReadingKind.Independence, w.Characters[me].Holds(Value.Independence) * .6, "they make their own decisions");
            }
            return r;
        }
        if (refused)
        {
            add(ReadingKind.Independence, w.Characters[me].Holds(Value.Independence) * .5, "they make their own decisions");
            foreach (var x in yes.Where(x => x.From == "obligation" && x.Value < 0).Take(1)) add(ReadingKind.Loyalty, -x.Value * 1.8, x.Because.ToLowerInvariant());
            var wary = w.Wariness(me, them).Weight;
            add(ReadingKind.Hostility, wary * .8, "there is history");
        }
        else if (e.Act.Stance == Stance.Hedge) add(ReadingKind.Reluctance, .35 + con * .4, yes.FirstOrDefault(x => x.Value < 0)?.Because.ToLowerInvariant() ?? "they have not decided");
        else if (asked.Act.Verb is Verb.Apologise or Verb.OfferHandshake) add(ReadingKind.Reconciliation, .4 + w.Wariness(me, them).Weight * .6, "they took it");
        else add(ReadingKind.Support, .4, "they took it");
        return r;
    }

    /// <summary>Who the actor was acting for: named, or found in what the target did a moment ago.</summary>
    static (string? Who, string Cause) ActingFor(World w, StoryEvent e, string b)
    {
        if (e.Act.Verb is Verb.Attack or Verb.Protect && e.Act.About is { } about && w.Characters.ContainsKey(about) && about != b) return (about, "");
        if (e.Segment is not null)
            for (int id = e.Id - 1; id > e.Id - 12; id--)
                if (w.Events.TryGetValue(id, out var x) && x.Segment == e.Segment && x.Act.Actor == b && x.Act.Target is { } t && t != e.Act.Actor
                    && w.Characters.ContainsKey(t) && Vocabulary.Verbs[x.Act.Verb].Target.GetValueOrDefault(Stake.Body) < 0)
                    return (t, " moments before");
        return (null, "");
    }

    static ReadingKind FromMotive(Motive m) => m switch
    {
        Motive.Hostility => ReadingKind.Hostility, Motive.Revenge => ReadingKind.Revenge, Motive.Protection => ReadingKind.Protection,
        Motive.Provocation => ReadingKind.Provocation, Motive.Help => ReadingKind.Support, Motive.SelfInterest => ReadingKind.SelfInterest,
        Motive.Reconciliation => ReadingKind.Reconciliation, Motive.Obedience => ReadingKind.Obedience, _ => ReadingKind.Independence
    };

    static List<Reading> Sorted(List<Reading> r) =>
        r.GroupBy(x => x.Kind).Select(g => g.OrderByDescending(x => x.Strength).First()).OrderByDescending(x => x.Strength).ThenBy(x => x.Kind).ToList();
}
