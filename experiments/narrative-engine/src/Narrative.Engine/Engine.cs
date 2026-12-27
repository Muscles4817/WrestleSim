namespace Narrative;

/// <summary>
/// Takes one authorised act, makes it true, and works out what it means. Nothing else changes
/// the world: reactions and suggestions only ever return proposals.
///
/// Order: feasibility, impacts and readings (from the world as it was), direct effects, then the
/// rules. The rules each propose changes to a ledger. The ledger is merged once at the end, so
/// two rules noticing the same thing cannot charge for it twice.
/// </summary>
public sealed partial class Engine(World world)
{
    public World W { get; } = world;

    /// <summary>Most people an event can affect. A cost limit that is also true to life.</summary>
    public const int MostObservers = 14;
    public const double GrievanceAt = .3;
    public const double StrainSpills = .5;
    public const int MostQuestions = 12, MostQuestionsEach = 3, MostGrievancesEach = 5, MostMoments = 8, MostMemories = 12;

    readonly Dictionary<(string From, string To, Feeling F), List<(double V, string Rule)>> _ledger = [];
    readonly Dictionary<string, double> _felt = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _at = new(StringComparer.Ordinal);
    Report _r = null!;
    StoryEvent _e = null!;

    public Report Perform(Act act, Source source = Source.Authored, string? segment = null)
    {
        _r = new Report();
        if (Infeasible(act) is { } no)
        {
            _r.Impossible = no;
            _r.Event = new StoryEvent { Act = act, Week = W.Week, Source = source };
            return _r;
        }
        _ledger.Clear(); _felt.Clear(); _at.Clear();

        _r.Coherence = Reactions.Coherence(W, act).Verdict;
        _e = _r.Event = new StoryEvent { Id = W.NextId++, Week = W.Week, EvokedWeek = W.Week, Act = act, Source = source, Segment = segment };
        W.Events[_e.Id] = _e;
        W.Recent.Add(_e.Id);
        _r.Summary = Phrase.Did(W, act);
        Note("Performed", TraceKind.Authored, act.Actor, _r.Summary, 0);

        // Read against the world as it was, before anything about it changes.
        var impacts = Impacts.Of(W, act);
        _e.Readings = Readings.Of(W, _e, impacts);
        _r.Crowd.Saw = W.Knows(World.Audience, _e);
        if (_r.Crowd.Saw) _r.Crowd.Reads = Readings.Of(W, _e, impacts, World.Audience);
        foreach (var x in _e.Readings) Note("Reading", TraceKind.Inferred, act.Actor, $"{x.Kind}: {x.Evidence}", x.Strength);

        Evoke(act);
        var before = Snapshot(impacts);
        Direct(act);
        Communicate(act);
        Interpret(impacts, before);
        Settle(act, impacts);
        Apply();
        KeepAgreements(act);
        AskQuestions(act);
        Remember(impacts);
        Watch(impacts);
        Invite(act);
        return _r;
    }

    public void Note(string rule, TraceKind kind, string who, string text, double value, params int[] evidence) =>
        _r.Traces.Add(new(rule, kind, who, text, Math.Round(value, 3), evidence));

    // ── Hard feasibility ────────────────────────────────────────────────────

    /// <summary>Only what cannot be done. Doing something out of character is not on this list.</summary>
    public string? Infeasible(Act a)
    {
        foreach (var x in new[] { a.Actor, a.Target, a.About }.Concat(a.Match?.Everyone ?? []).OfType<string>())
            if (!W.Characters.ContainsKey(x) && !W.Groups.ContainsKey(x) && !W.Titles.ContainsKey(x)) return $"There is nobody called {x}.";
        if (W.Characters.TryGetValue(a.Actor, out var actor) && actor.Retired) return $"{actor.Name} has retired.";
        if (a.Match is { } m)
        {
            foreach (var x in m.Everyone) if (!W.Available(x)) return $"{W.Name(x)} cannot wrestle: unavailable until week {W.Characters[x].UnavailableUntil}.";
            if (m.Title is { } t && !W.Titles.ContainsKey(t)) return "There is no such championship.";
            return null;
        }
        if (a.Target == a.Actor) return "They cannot do that to themselves.";
        if (Vocabulary.Verbs[a.Verb].NeedsTarget && a.Target is null) return "It needs somebody to do it to.";
        if (a.Verb is Verb.Attack or Verb.Protect or Verb.Order or Verb.Help && !W.Available(a.Actor)) return $"{W.Name(a.Actor)} is unavailable.";
        if (a.Verb is Verb.Attack && a.Target is { } y && !W.Available(y)) return $"{W.Name(y)} is unavailable.";
        if (a.Verb == Verb.Recruit && Into(a) is null) return $"{W.Name(a.Actor)} belongs to nothing to recruit for.";
        if (a.Verb == Verb.Expel && !W.GroupsOf(a.Actor).Any(g => g.Leader == a.Actor && g.Members.Contains(a.Target!))) return "Only a leader can expel a member.";
        if (a.Verb == Verb.LeaveGroup && !W.GroupsOf(a.Actor).Any()) return "They belong to nothing to leave.";
        if (a.Verb == Verb.Respond && (a.InResponseTo is not { } id || !W.Events.ContainsKey(id) || a.Stance is null)) return "An answer needs something to answer.";
        if (a.FactId is { } f && !W.Facts.ContainsKey(f)) return "There is no such fact.";
        return null;
    }

    Group? Into(Act a) => W.GroupsOf(a.Actor).FirstOrDefault(g => a.About is null || g.Id == a.About);

    // ── Direct effects: what is now simply true ─────────────────────────────

    void Direct(Act a)
    {
        void Now(string s) { _r.Direct.Add(s); Note("Direct effect", TraceKind.Mechanical, a.Actor, s, 0); }
        foreach (var x in new[] { a.Actor, a.Target }.Concat(a.Match?.Everyone ?? []).OfType<string>())
            if (W.Characters.TryGetValue(x, out var c)) { c.LastSeen = W.Week; W.Stirred[x] = W.Week; }

        if (a.Match is { } m) { Result(m, Now); return; }
        switch (a.Verb)
        {
            case Verb.Respond when a.Stance is Stance.Accept or Stance.Conditional && W.Events[a.InResponseTo!.Value].Act is var asked:
                if (Vocabulary.Verbs[asked.Verb].Offers is { } role)
                {
                    W.Bind(asked.Actor, role, a.Actor);
                    Now($"{W.Last(asked.Actor)} is now {W.Last(a.Actor)}'s {role.ToString().ToLowerInvariant()}{(a.Stance == Stance.Conditional ? ", on terms" : "")}");
                }
                if (asked.Verb == Verb.Recruit && W.GroupsOf(asked.Actor).FirstOrDefault(g => asked.About is null || g.Id == asked.About) is { } g)
                { W.Join(g, a.Actor); Now($"{W.Last(a.Actor)} joined the {g.Name}"); }
                break;
            case Verb.WithdrawSupport when a.Target is { } t && W.Characters.ContainsKey(t):
                foreach (var r in W.Tie(a.Actor, t).Roles.Where(r => r is not Role.Family and not Role.Rival).ToList())
                { W.Unbind(a.Actor, r, t); Now($"{W.Last(a.Actor)} is no longer {W.Last(t)}'s {r.ToString().ToLowerInvariant()}"); }
                break;
            case Verb.LeaveGroup:
                foreach (var grp in W.GroupsOf(a.Actor).Where(x => a.Target is null || x.Id == a.Target || x.Leader == a.Target).Take(1).ToList())
                { W.Leave(grp, a.Actor); Now($"{W.Last(a.Actor)} left the {grp.Name}"); }
                break;
            case Verb.Expel:
                foreach (var grp in W.GroupsOf(a.Actor).Where(x => x.Leader == a.Actor && x.Members.Contains(a.Target!)).ToList())
                { W.Leave(grp, a.Target!); Now($"{W.Last(a.Target)} is out of the {grp.Name}"); }
                break;
            case Verb.TakeLeadership when W.GroupsOf(a.Actor).FirstOrDefault() is { } led:
                led.Leader = a.Actor; Now($"{W.Last(a.Actor)} leads the {led.Name}"); break;
            case Verb.Retire: W.Characters[a.Actor].Retired = true; Now($"{W.Name(a.Actor)} is retired"); break;
        }
    }

    void Result(MatchResult m, Action<string> now)
    {
        foreach (var x in m.Winners) Form(x, 1);
        foreach (var x in m.Losers) Form(x, m.Beaten is null || m.Beaten == x ? -1 : 0);
        void Form(string x, int v) { var f = W.Characters[x].Form; if (v != 0) f.Add(v); if (f.Count > 6) f.RemoveAt(0); }

        // Rule 5: what the result says about where people stand.
        if (m.Winners.Count > 0 && (m.Beaten ?? m.Losers.FirstOrDefault()) is { } loser)
        {
            var win = W.Characters[m.Winners[0]]; var lose = W.Characters[loser];
            double gap = lose.Standing - win.Standing, honest = m.Finish == Finish.Clean ? 1 : .4;
            double up = Math.Clamp(1.2 + gap * .06, .2, 4) * honest, down = Math.Clamp(1 + gap * .05, 0, 3.5) * honest * (1 - .5 * m.Closeness);
            if (gap < -10 && m.Closeness > .6) { down = -.8 * m.Closeness; Note("5 Competitive evidence", TraceKind.Inferred, loser, $"{W.Last(loser)} took {W.Last(win.Id)} close and is thought more of for it", -down); }
            win.Standing = Math.Clamp(win.Standing + up, 0, 100); lose.Standing = Math.Clamp(lose.Standing - down, 0, 100);
        }
        foreach (var x in m.StoodOut) W.Characters[x].Standing = Math.Min(100, W.Characters[x].Standing + .5);

        if (m.Title is { } id && m.Winners.Count > 0 && m.Finish != Finish.NoContest)
        {
            var title = W.Titles[id]; string champ = m.Winners[0];
            if (title.Holder == champ) now($"{W.Last(champ)} is still champion");
            else
            {
                if (title.Holder is { } old && W.Characters[old].Goals.FirstOrDefault(g => g.Kind == GoalKind.KeepTitle && g.About == id) is { } kept) { kept.Kind = GoalKind.WinTitle; kept.Frustration = .5; }
                title.Holder = champ; now($"{W.Last(champ)} is the new {title.Name} champion");
                foreach (var g in W.Characters[champ].Goals.Where(g => g.Kind == GoalKind.WinTitle && (g.About is null || g.About == id)).Take(1))
                { g.Kind = GoalKind.KeepTitle; g.About = id; g.Frustration = 0; g.Progress = 1; _r.Goals.Add($"{W.Last(champ)} reached a goal, and now wants to keep {W.Name(id)}"); }
            }
        }
        foreach (var g in m.Winners.SelectMany(x => W.Characters[x].Goals.Where(g => g.Kind == GoalKind.DefeatOpponent && m.Losers.Contains(g.About ?? "") && g.Status == GoalStatus.Active && (g.Occasion is null || g.Occasion == m.Occasion)).Select(g => (x, g))).ToList())
        { g.g.Status = GoalStatus.Fulfilled; _r.Goals.Add($"{W.Last(g.x)} did what they set out to: {Motivation.Goal(W, g.g)}"); }

        for (int i = 0; i < m.Winners.Count; i++) foreach (var y in m.Losers) { W.Tie(m.Winners[i], y).Meetings++; W.Tie(y, m.Winners[i]).Meetings++; }
        foreach (int s in m.Stipulations)
            if (W.Agreements.FirstOrDefault(x => x.Id == s) is { BindsLoser: { } loses } ag && ag.Status == AgreementStatus.Standing)
            {
                ag.Bound = loses ? m.Beaten ?? m.Losers.FirstOrDefault() : m.Winners.FirstOrDefault();
                ag.OwedTo = loses ? m.Winners.FirstOrDefault() : m.Losers.FirstOrDefault();
                if (ag.Duty == Duty.DoIt) ag.Status = AgreementStatus.Due;
                now($"{W.Last(ag.Bound)} is now bound: {ag.Text}");
            }
    }

    /// <summary>A real injury. It takes somebody off the card and says nothing about the story.</summary>
    public void RealInjury(string who, int weeks) => W.Characters[who].UnavailableUntil = W.Week + weeks;

    /// <summary>
    /// The end of a show. Somebody hungry who was left off feels it as a chance missed. Nobody is
    /// to blame, because a booking decision is not something a character did.
    /// </summary>
    public List<Trace> EndShow(string name, bool premium, IReadOnlyCollection<string> seen)
    {
        _r = new Report();
        if (premium)
            foreach (var id in W.Stirred.Keys.Where(x => !seen.Contains(x) && W.Available(x)).ToList())
            {
                var c = W.AgeGoals(W.Characters[id]);
                foreach (var g in c.Goals.Where(g => g.Status == GoalStatus.Active && Vocabulary.Needs[g.Kind].GetValueOrDefault(Stake.Opportunity) >= .6))
                {
                    double v = .15 * g.Importance; g.Frustration += v * (1 - g.Frustration);
                    Note("2 Goal obstruction", TraceKind.Inferred, id, $"Not on {name}: a chance missed to {Motivation.Goal(W, g)}. Nobody is held responsible", v);
                    break;
                }
            }
        return _r.Traces;
    }
}
