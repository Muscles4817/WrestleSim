namespace Narrative;

/// <summary>
/// A stand-in for the player, so the engine can be left to run. The policy is deliberately
/// simple and entirely written here; it knows nothing about stories.
///
/// Every week: an ordinary card made at random, and at most one creative slot. The slot is used
/// about half the time. It goes to a suggestion drawn from the top of the list, weighted by
/// score. A turning point needs four quiet weeks since the last one. Offers are answered by
/// drawing from the ranked replies. An unprompted reaction may take the slot the following week.
/// </summary>
public sealed class Autobooker(World w, int seed, bool creative = true)
{
    public Engine E { get; } = new(w);
    readonly Random _r = new(seed);
    int _lastTurn = -10;
    readonly List<Act> _waiting = [];
    public List<Report> Log { get; } = [];
    public List<(int Week, string Text)> World_ { get; } = [];
    public int Suggested { get; private set; }

    public int MatchesAWeek { get; init; } = 3;
    public double UseSlot { get; init; } = .55;
    public double InjuryChance { get; init; } = .02;

    Report Do(Act a, Source s, string? seg = null) { var r = E.Perform(a, s, seg); if (r.Impossible is null) Log.Add(r); return r; }

    public void Week()
    {
        if (creative && _r.NextDouble() < InjuryChance)
        {
            var who = Pick(w.Characters.Values.Where(c => w.Available(c.Id)).ToList(), _ => 1);
            if (who is not null) { int n = _r.Next(4, 17); E.RealInjury(who.Id, n); World_.Add((w.Week, $"{who.Name} is really injured, out {n} weeks")); }
        }
        var asked = creative ? Slot() : null;
        Card(asked);
        E.EndShow("the premium event", w.Week % 5 == 0, w.Characters.Values.Where(c => c.LastSeen == w.Week).Select(c => c.Id).ToList());
        E.EndWeek();
    }

    /// <summary>The one creative thing this week. Returns a match, if that is what was asked for.</summary>
    Act? Slot()
    {
        if (_waiting.Count > 0)
        {
            var a = _waiting[0]; _waiting.RemoveAt(0);
            if (E.Infeasible(a) is null) { Follow(Do(a, Source.AuthorisedReaction, $"w{w.Week}")); return null; }
        }
        if (_r.NextDouble() > UseSlot) return null;
        var sg = new Suggestions(w, E);
        var list = sg.For(6).Where(s => !s.Steady && (s.Weight != SuggestionWeight.TurningPoint || w.Week - _lastTurn >= 4)).ToList();
        sg.Shown(list); Suggested += list.Count;
        if (Pick(list, s => Math.Exp(s.Score / .08)) is not { } chosen) return null;
        if (chosen.Weight == SuggestionWeight.TurningPoint) _lastTurn = w.Week;
        if (chosen.Act.Verb == Verb.Compete) return chosen.Act;
        Follow(Do(chosen.Act, Source.AuthorisedSuggestion, $"w{w.Week}"));
        return null;
    }

    void Follow(Report r)
    {
        foreach (var x in r.Reactions)
        {
            if (x.Invited)
            {
                var pick = Pick(x.Options, o => o.Plausibility)!;
                var answer = Do(pick.Act!, Source.AuthorisedReaction, r.Event.Segment);
                // Told to do it, and willing: it gets done on the same night.
                if (r.Event.Act is { Verb: Verb.Order, Asks: { } v, AsksTarget: { } t } && pick.Act!.Stance == Stance.Accept)
                    Do(new Act(v, x.Who, t) { InResponseTo = r.Event.Id }, Source.AuthorisedReaction, r.Event.Segment);
                // A challenge that is taken up is a match, soon.
                if (r.Event.Act.Verb == Verb.Challenge && pick.Act!.Stance is Stance.Accept or Stance.Conditional) _challenges.Add((r.Event.Act.Actor, x.Who));
                foreach (var y in answer.Reactions) Consider(y);
            }
            else Consider(x);
        }
    }

    readonly List<(string, string)> _challenges = [];

    void Consider(Reaction x)
    {
        if (_waiting.Count >= 2 || _r.NextDouble() > .4) return;
        if (Pick(x.Options, o => o.Plausibility)?.Act is not { } a || a.Verb is Verb.Praise) return;
        bool big = a.Verb is Verb.Attack or Verb.WithdrawSupport or Verb.Expel;
        if (big && w.Week - _lastTurn < 4) return;
        if (big) _lastTurn = w.Week;
        _waiting.Add(a);
    }

    // ── The ordinary card: nobody's idea ────────────────────────────────────

    void Card(Act? asked)
    {
        var free = w.Characters.Values.Where(c => c.Promotion == "acw" && w.Available(c.Id)).Select(c => c.Id).ToList();
        for (int i = free.Count - 1; i > 0; i--) { int j = _r.Next(i + 1); (free[i], free[j]) = (free[j], free[i]); }
        int booked = 0;
        if (asked is not null && free.Contains(asked.Actor) && free.Contains(asked.Target!)) { Bout(asked.Actor, asked.Target!, Source.AuthorisedSuggestion); booked++; }
        foreach (var (a, b) in _challenges.ToList()) if (free.Contains(a) && free.Contains(b)) { Bout(a, b, Source.AuthorisedReaction); booked++; _challenges.Remove((a, b)); break; }
        for (int i = 0; i < MatchesAWeek - booked && free.Count >= 2; i++)
        {
            string a = free[0]; free.RemoveAt(0);
            // Stablemates are not matched against each other for no reason.
            int k = free.FindIndex(x => !w.GroupsOf(a).Any(g => g.Members.Contains(x))); if (k < 0) break;
            string b = free[k]; free.RemoveAt(k);
            Bout(a, b, Source.Fixture);
        }
        void Bout(string a, string b, Source s)
        {
            free.Remove(a); free.Remove(b);
            var belt = w.Week % 5 == 0 ? w.Titles.Values.FirstOrDefault(t => t.Holder == a || t.Holder == b) : null;
            Do(Result(a, b, belt?.Id), s);
        }
    }

    /// <summary>A plausible result: the better one usually wins, usually cleanly.</summary>
    Act Result(string a, string b, string? belt)
    {
        double gap = w.Characters[a].Standing - w.Characters[b].Standing;
        bool first = _r.NextDouble() < 1 / (1 + Math.Exp(-gap / 14));
        var (win, lose) = first ? (a, b) : (b, a);
        double f = _r.NextDouble();
        double guile = w.Characters[win].Is(Trait.Guile) * (1 - w.Characters[win].Holds(Value.FairPlay));
        if (guile < .15) guile = 0;     // the honest do not have off days
        var finish = f < .07 ? Finish.Mistake : f < .07 + .22 * guile ? Finish.Cheated : f < .1 + .4 * guile ? Finish.Exploited : Finish.Clean;
        // Now and then a stablemate gets involved.
        string? friend = w.GroupsOf(win).SelectMany(g => g.Members).FirstOrDefault(x => x != win && w.Available(x));
        if (creative && friend is not null && belt is not null && _r.NextDouble() < .3) finish = Finish.Interference;
        double close = Math.Clamp(.75 - Math.Abs(gap) / 90 + (_r.NextDouble() - .5) * .3, .1, 1);
        return new Act(Verb.Compete, win, lose) { Match = new MatchResult { Winners = [win], Losers = [lose], Finish = finish, Interferer = finish == Finish.Interference ? friend : null, Title = belt, Closeness = close, Reception = Math.Clamp(.35 + .4 * close + .2 * _r.NextDouble(), 0, 1) } };
    }

    T? Pick<T>(IReadOnlyList<T> l, Func<T, double> weight) where T : class
    {
        double total = l.Sum(weight), at = _r.NextDouble() * total;
        foreach (var x in l) { at -= weight(x); if (at <= 0) return x; }
        return l.Count > 0 ? l[^1] : null;
    }
}
