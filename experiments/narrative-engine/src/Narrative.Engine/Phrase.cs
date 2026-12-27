namespace Narrative;

/// <summary>Words for a reader. Never a number: numbers belong to the diagnostics.</summary>
public static class Phrase
{
    public static string Did(World w, Act a)
    {
        if (a.Match is { } m)
        {
            string names(IEnumerable<string> x) => string.Join(" and ", x.Select(w.Last));
            string how = m.Finish switch
            {
                Finish.Interference => $" after {w.Last(m.Interferer)} interfered", Finish.Mistake => $" after a mistake by {w.Last(m.Beaten ?? m.Losers.FirstOrDefault())}",
                Finish.Exploited => $" by exploiting {w.Last(m.Beaten ?? m.Losers.FirstOrDefault())}'s inexperience", Finish.Cheated => " by cheating",
                Finish.NoContest => " (no contest)", _ => m.Closeness >= .75 ? " narrowly" : ""
            };
            return $"{names(m.Winners)} beat {names(m.Losers)}{how}{(m.Title is null ? "" : $" for {w.Name(m.Title)}")}";
        }
        string who = w.Last(a.Actor), to = a.Target is null ? "" : w.Last(a.Target);
        if (a.Verb == Verb.Respond && a.InResponseTo is { } id && w.Events.TryGetValue(id, out var e))
            return $"{who} {Answer(a.Stance ?? Stance.Hedge, w, e)}";
        string s = $"{who} {Vocabulary.Verbs[a.Verb].Did} {to}".TrimEnd();
        if (a.Verb == Verb.Order && a.Asks is { } v) s = $"{who} ordered {to} to {Vocabulary.Verbs[v].Would} {w.Last(a.AsksTarget)}";
        if (a.Verb == Verb.Promise) s = $"{who} promised {to} {(a.Never ? "never " : "")}to {Vocabulary.Verbs[a.Asks ?? Verb.Help].Would} {w.Last(a.AsksTarget)}".TrimEnd();
        if (a.Verb == Verb.Nominate && a.About is not null) s += $" for {w.Name(a.About)}";
        else if (a.Verb is Verb.Defend or Verb.Protect && a.About is not null) s += $" against {w.Last(a.About)}";
        else if (a.Verb == Verb.Attack && a.About is not null) s += $" over {w.Last(a.About)}";
        else if (a.Verb == Verb.Recruit && a.About is not null) s += $" into {w.Name(a.About)}";
        if (a.Verb == Verb.Help && a.Crooked) s = $"{who} urged {to} to break the rules";
        if (a.FactId is { } f && w.Facts.TryGetValue(f, out var fact))
            s += a.Verb == Verb.Hint ? ", without saying what" : a.Asserts ? $": \"{fact.Text}\"" : $": it is not true that \"{fact.Text}\"";
        if (a.RefersTo is { } r && w.Events.TryGetValue(r, out var past)) s += $", bringing up the time {Did(w, past.Act)}";
        return s;
    }

    static string Answer(Stance s, World w, StoryEvent asked)
    {
        string them = w.Last(asked.Act.Actor);
        if (asked.Act.Verb == Verb.Order) return s switch
        {
            Stance.Accept => $"obeyed {them}", Stance.Hedge => $"tried to talk {them} out of it", Stance.Decline => $"refused {them}",
            Stance.StepAway => "walked away without doing it", Stance.ProtectTarget => $"stood in front of {w.Last(asked.Act.AsksTarget)} instead",
            Stance.TurnOnSpeaker => $"turned on {them}", _ => "answered"
        };
        string what = Noun(asked.Act.Verb);
        return s switch
        {
            Stance.Accept => $"accepted {them}'s {what}", Stance.Conditional => $"accepted {them}'s {what}, on conditions",
            Stance.Hedge => $"did not give {them} an answer", Stance.Decline => $"turned down {them}'s {what}",
            Stance.Confront => $"questioned {them}'s motives", _ => "answered"
        };
    }

    public static string Noun(Verb v) => v switch
    {
        Verb.OfferMentorship => "guidance", Verb.OfferAlliance => "alliance", Verb.Recruit => "invitation", Verb.Challenge => "challenge",
        Verb.Apologise => "apology", Verb.OfferHandshake => "handshake", Verb.RequestHelp => "request", Verb.Order => "order", _ => "offer"
    };

    public static string Would(World w, Act a)
    {
        string s = $"{w.Name(a.Actor)} could {Vocabulary.Verbs[a.Verb].Would} {w.Name(a.Target)}".TrimEnd();
        if (a.About is not null && a.Verb is Verb.Defend or Verb.Protect) s += $" against {w.Name(a.About)}";
        if (a.Verb == Verb.Order && a.Asks is { } v) s = $"{w.Name(a.Actor)} could order {w.Name(a.Target)} to {Vocabulary.Verbs[v].Would} {w.Name(a.AsksTarget)}";
        if (a.About is not null && a.Verb is Verb.Compete) s += $" for {w.Name(a.About)}";
        return s;
    }

    public static string Reply(Stance s, Verb asked) => (s, asked) switch
    {
        (Stance.Accept, Verb.Order) => "Obey", (Stance.Hedge, Verb.Order) => "Try to talk them out of it",
        (Stance.Decline, Verb.Order) => "Refuse", (Stance.StepAway, _) => "Walk away without doing it",
        (Stance.ProtectTarget, _) => "Protect the target", (Stance.TurnOnSpeaker, _) => "Turn on whoever gave the order",
        (Stance.Accept, _) => "Accept", (Stance.Conditional, _) => "Accept, on conditions",
        (Stance.Hedge, _) => "Show interest without committing", (Stance.Decline, _) => "Turn it down",
        (Stance.Confront, _) => "Question their motives", _ => s.ToString()
    };

    /// <summary>The player-facing reading of one tie, in words.</summary>
    public static string Regard(World w, string a, string b)
    {
        var t = w.TieIf(a, b);
        var roles = w.Roles(b, a).Distinct().Select(r => r.ToString().ToLowerInvariant()).ToList();
        string role = roles.Count > 0 ? $"{w.Last(b)} is their {string.Join(" and ", roles)}. " : "";
        if (t is null) return role + "No particular opinion.";
        var says = new List<string>();
        double tr = t[Feeling.Trust], af = t[Feeling.Affection], re = t[Feeling.Respect], rs = t[Feeling.Resentment], fe = t[Feeling.Fear];
        if (re > .6) says.Add("great respect"); else if (re > .25) says.Add("respect"); else if (re < -.2) says.Add("little respect");
        if (af > .55) says.Add("deep attachment"); else if (af > .22) says.Add("a liking"); else if (af < -.25) says.Add("a personal dislike");
        if (tr > .55) says.Add("firm trust"); else if (tr < -.5) says.Add("no trust at all"); else if (tr < -.15) says.Add("distrust");
        if (rs > .6) says.Add("bitter resentment"); else if (rs > .3) says.Add("growing resentment"); else if (rs > .12) says.Add("some resentment");
        if (fe > .5) says.Add("real fear"); else if (fe > .2) says.Add("wariness");
        if (rs > .25 && af > .25) says.Add("and is torn about it");
        return role + (says.Count == 0 ? "Largely indifferent." : char.ToUpper(says[0][0]) + string.Join(", ", says)[1..] + ".");
    }

    public static string Grievance(World w, Grievance g) =>
        $"{w.Name(g.Holder)} {(g.Weight > .75 ? "cannot forgive" : g.Weight > .45 ? "holds it against" : "has not let go of it with")} {w.Name(g.Against)}: {g.Nature}"
        + (g.Status == GrievanceStatus.Open ? "" : $" ({g.Status.ToString().ToLowerInvariant()})");

    public static string Question(World w, Question q) => q.Kind switch
    {
        QuestionKind.WillAnswer => $"How will {w.Name(q.Who)} answer {w.Name(q.About)}?",
        QuestionKind.WillKeepWord => $"Will {w.Name(q.Who)} keep their word to {w.Name(q.About)}?",
        QuestionKind.WillSeekRedress => $"Will {w.Name(q.Who)} do something about {w.Name(q.About)}?",
        QuestionKind.IsItTrue => $"Is what {w.Name(q.Who)} said about {w.Name(q.About)} true?",
        QuestionKind.WhatIsTheSecret => $"What does {w.Name(q.Who)} have on {w.Name(q.About)}?",
        QuestionKind.WhoseSide => $"Where does {w.Name(q.Who)} stand between {w.Name(q.About)} and {w.Name(q.Other)}?",
        QuestionKind.WasItSettled => $"Who is really better, {w.Name(q.Who)} or {w.Name(q.About)}?",
        QuestionKind.WillBend => $"How far will {w.Name(q.Who)} go to win, with {w.Name(q.About)} there to help?",
        QuestionKind.Why => $"Why did {w.Name(q.Who)} do that to {w.Name(q.About)}?",
        QuestionKind.WillStayLoyal => $"How long will {w.Name(q.Who)} stay behind {w.Name(q.About)}?",
        _ => ""
    };
}
