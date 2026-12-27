namespace Narrative;

// The interpretation rules. Numbered as in docs/04-rules.md.
public sealed partial class Engine
{
    /// <summary>What an observer thought of the people involved, before this happened.</summary>
    readonly record struct Regard(double Care, double Bond, double Enmity);

    Dictionary<(string, string), Regard> Snapshot(List<Impact> impacts)
    {
        var d = new Dictionary<(string, string), Regard>();
        var others = Involved(impacts).ToList();
        foreach (var o in Observers(impacts))
            foreach (var x in others)
                if (o != x) d[(o, x)] = new(W.Care(o, x), W.Bond(o, x), W.Enmity(o, x));
        return d;
    }

    IEnumerable<string> Involved(List<Impact> impacts) =>
        impacts.Select(i => i.Who).Concat(impacts.Select(i => i.By).OfType<string>()).Append(_e.Act.Actor).Distinct().Where(W.Characters.ContainsKey);

    List<string>? _observers;
    int _observersFor;

    /// <summary>Those involved, then the people who mind most about them, provided they know it happened.</summary>
    List<string> Observers(List<Impact> impacts)
    {
        if (_observers is not null && _observersFor == _e.Id) return _observers;
        var involved = Involved(impacts).ToList();
        var near = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var x in involved)
        {
            foreach (var y in W.RegardedBy(x)) near.Add(y);
            foreach (var g in W.GroupsOf(x)) near.UnionWith(g.Members);
        }
        near.ExceptWith(involved);
        _observersFor = _e.Id;
        return _observers = involved.Concat(near.Select(y => (y, m: involved.Max(x => Math.Abs(W.Care(y, x)) + (W.Roles(x, y).Any() ? .2 : 0))))
            .Where(p => p.m >= .2).OrderByDescending(p => p.m).ThenBy(p => p.y, StringComparer.Ordinal).Select(p => p.y))
            .Where(o => W.Knows(o, _e)).Take(MostObservers).ToList();
    }

    void Post(string from, string to, Feeling f, double v, string rule)
    {
        if (from == to || Math.Abs(v) < .004 || !W.Characters.ContainsKey(from)) return;
        var k = (from, to, f);
        if (!_ledger.TryGetValue(k, out var l)) _ledger[k] = l = [];
        l.Add((v, rule));
    }

    void Interpret(List<Impact> impacts, Dictionary<(string, string), Regard> before)
    {
        Regard Was(string o, string x) => before.GetValueOrDefault((o, x));
        // Somebody who only did as they were told shares the blame with whoever told them.
        string? behind = _e.Act.InResponseTo is { } id && W.Events.TryGetValue(id, out var ord) && ord.Act.Verb == Verb.Order && _e.Act.Verb != Verb.Respond ? ord.Act.Actor : null;

        foreach (var o in Observers(impacts))
        {
            var c = W.AgeGoals(W.Characters[o]);
            GoalsMove(o, c, impacts);

            // ── 4: wrongs, by whoever is answerable ──
            foreach (var by in impacts.Where(i => i.Amount < 0 && i.By is not null && i.By != o && i.By != i.Who).GroupBy(i => i.By!))
            {
                var parts = new List<(double Wrong, double Faith, Impact I)>();
                foreach (var i in by)
                {
                    bool own = i.Who == o;
                    double mind = own ? 1 : Math.Max(0, Was(o, i.Who).Care) * .55;
                    if (mind < .1) continue;
                    double sev = -i.Amount * i.Blame * mind * (i.Stake == Stake.Esteem ? .55 + .7 * c.Is(Trait.Pride) : 1);
                    // Losing face to a refusal, or a leader losing a little sway, is not a wrong.
                    if (_e.Act.Verb == Verb.Respond && i.Stake == Stake.Esteem) sev *= .4;
                    double faith = (own ? W.Expects(o, by.Key, i.Stake) : W.Expects(i.Who, by.Key, i.Stake) * .5) * Was(o, by.Key).Bond;
                    double wrong = sev * (.4 + .9 * faith) * (1 - .5 * Was(o, by.Key).Enmity);
                    if (wrong >= .03) parts.Add((wrong, faith * sev, i));
                }
                if (parts.Count == 0) continue;
                double total = Math.Min(1, Motivation.Strongest(parts.Select(p => p.Wrong)));
                double broke = parts.Max(p => p.Faith);
                var worst = parts.MaxBy(p => p.Wrong).I;
                string nature = worst.Who == o ? worst.Why : $"{worst.Why} (done to {W.Last(worst.Who)})";
                if (behind is not null && behind != o && W.Knows(o, W.Events[_e.Act.InResponseTo!.Value]))
                {
                    Wrong(o, c, behind, total * .5, broke * .5, nature + $", on {W.Last(behind)}'s order", worst);
                    total *= .7; broke *= .7;
                }
                Wrong(o, c, by.Key, total, broke, nature, worst);
            }

            // ── 3: help ──
            foreach (var by in impacts.Where(i => i.Amount > 0 && i.By is not null && i.By != o && i.By != i.Who).GroupBy(i => i.By!))
            {
                double good = 0; string what = "";
                foreach (var i in by)
                {
                    double mind = i.Who == o ? 1 : Math.Max(0, Was(o, i.Who).Care) * .35;
                    if (mind < .1) continue;
                    double wanted = c.Goals.Select(g => Motivation.Bears(W, o, g, i, by.Key) * Motivation.Need(g)).DefaultIfEmpty(0).Max();
                    // Nobody needs a goal to be glad of a rescue, or of somebody in their corner.
                    wanted = Math.Max(wanted, i.Stake switch { Stake.Body => .7, Stake.Support => .3, _ => 0 });
                    double g = i.Amount * mind * (.3 + .7 * Math.Min(1, wanted * 1.4));
                    if (g > good) { good = g; what = i.Why; }
                }
                if (good < .05) continue;
                double faith = Math.Clamp(.4 + .4 * c.Is(Trait.Trustfulness) + .4 * W.Regard0(o, by.Key)[Feeling.Trust] - .4 * Was(o, by.Key).Enmity, .1, 1.1);
                double v = good * faith;
                Post(o, by.Key, Feeling.Trust, v * .5, "3 Demonstrated support");
                Post(o, by.Key, Feeling.Affection, v * .35, "3 Demonstrated support");
                Post(o, by.Key, Feeling.Respect, v * .15, "3 Demonstrated support");
                Post(o, by.Key, Feeling.Resentment, -v * .3, "3 Demonstrated support");
                if (W.TieIf(o, by.Key) is { } t) t.Strain = Math.Max(0, t.Strain - v * .3);
                Feel(o, v);
                Note("3 Demonstrated support", TraceKind.Inferred, o, $"{W.Last(o)} is glad of it: {what}{(faith < .5 ? ", though they wonder why" : "")}", v, _e.Id);
            }

            Compare(o, c, impacts);
            Torn(o, c, impacts, before);
        }
        Compete();
        Encroach();
    }

    /// <summary>How strongly somebody took it, and at whom it is pointed when that is not whoever acted.</summary>
    void Feel(string who, double v, string? at = null)
    {
        if (Math.Abs(v) <= Math.Abs(_felt.GetValueOrDefault(who))) return;
        _felt[who] = v;
        if (at is null) _at.Remove(who); else _at[who] = at;
    }

    void Wrong(string o, Character c, string by, double wrong, double broke, string nature, Impact worst)
    {
        const string rule = "4 Wrong done";
        // The same thing from the same person again is worse than it was the first time.
        if (W.TieIf(o, by) is { StrainFrom.Count: > 0 } sore && sore.StrainFrom.Count(x => W.Events.TryGetValue(x, out var e) && e.Act.Verb == _e.Act.Verb && e.Act.Match is null == _e.Act.Match is null) is var again && again > 0)
        {
            wrong = Math.Min(1, wrong * (1 + .3 * Math.Min(again, 3)));
            Note("4c Again", TraceKind.Inferred, o, $"{W.Last(by)} has done this to {W.Last(o)} before", wrong, [.. sore.StrainFrom]);
        }
        Post(o, by, Feeling.Resentment, wrong * (.45 + .4 * c.Is(Trait.Vindictiveness)), rule);
        Post(o, by, Feeling.Trust, -wrong * (.2 + broke), rule);
        Post(o, by, Feeling.Affection, -wrong * (.12 + .75 * broke), rule);
        if (worst.Stake == Stake.Body && worst.Who == o && W.Characters[by].Standing > c.Standing) Post(o, by, Feeling.Fear, wrong * .2 * (1 - c.Is(Trait.Pride)), rule);
        Feel(o, -wrong, by);
        if (worst.Who == o && wrong > .25) _e.Wronged ??= o;
        if (wrong >= GrievanceAt)
        {
            Note(rule, TraceKind.Inferred, o, $"{W.Last(o)} takes it as a real wrong by {W.Last(by)}{(broke > .25 ? ", and a breach of trust" : "")}: {nature}", wrong, _e.Id);
            Aggrieve(o, by, broke > .35 ? "betrayed them: " + nature : nature, wrong, [_e.Id], null);
            return;
        }
        if (wrong < .05) return;
        var t = W.Tie(o, by);
        t.Strain = Math.Min(1, t.Strain + wrong * .8);
        t.StrainFrom.Add(_e.Id); if (t.StrainFrom.Count > 6) t.StrainFrom.RemoveAt(0);
        Note(rule, TraceKind.Considered, o, $"{W.Last(o)} did not like it, but it is not a grievance on its own", wrong, _e.Id);
        if (t.Strain >= StrainSpills)
        {
            Note(rule, TraceKind.Inferred, o, $"One slight too many from {W.Last(by)}", t.Strain, [.. t.StrainFrom]);
            Aggrieve(o, by, "a run of slights, the latest being that " + nature, .35 + .3 * t.Strain, [.. t.StrainFrom], null);
            t.Strain = .15; t.StrainFrom.Clear();
        }
    }

    /// <summary>One grievance per pair and cause. The same wrong again makes it heavier, not another.</summary>
    Grievance Aggrieve(string holder, string against, string nature, double weight, List<int> events, int? fact)
    {
        var g = W.HeldBy(holder).FirstOrDefault(x => x.Against == against && x.Status is GrievanceStatus.Open or GrievanceStatus.Dormant && x.RestsOnFact == fact);
        if (g is null)
        {
            g = new Grievance { Id = W.NextId++, Holder = holder, Against = against, Nature = nature, Weight = Math.Min(1, weight), OpenedWeek = W.Week, RestsOnFact = fact };
            W.AddGrievance(g);
            var open = W.HeldBy(holder).Where(x => x.Status == GrievanceStatus.Open).OrderBy(x => x.Weight).ToList();
            if (open.Count > MostGrievancesEach) open[0].Status = GrievanceStatus.Dormant;
        }
        else
        {
            if (weight > g.Weight) g.Nature = nature;
            // However often it happens, a small thing never adds up to a betrayal.
            double worst = Math.Max(g.Weight, weight), most = Math.Max(worst, Math.Min(1, weight * 1.3));
            g.Weight = Math.Min(most, worst + .25 * Math.Min(g.Weight, weight));
            g.Status = GrievanceStatus.Open;
        }
        g.Events.AddRange(events.Where(x => !g.Events.Contains(x)));
        while (g.Events.Count > 6) g.Events.RemoveAt(1);      // the first is where it began
        g.TouchedWeek = W.Week;
        g.Public |= _e.Act.Visibility != Visibility.Private;
        if (!_r.Grievances.Contains(g)) _r.Grievances.Add(g);
        W.Stirred[holder] = W.Week;
        return g;
    }

    // ── 1 and 2: goals ──────────────────────────────────────────────────────

    void GoalsMove(string o, Character c, List<Impact> impacts)
    {
        string? them = _e.Act.Match is { } m ? (m.Winners.Contains(o) ? m.Beaten ?? m.Losers.FirstOrDefault() : m.Winners.FirstOrDefault()) : _e.Act.Actor == o ? _e.Act.Target : _e.Act.Actor;
        foreach (var g in c.Goals.Where(g => g.Status == GoalStatus.Active))
        {
            var hits = impacts.Select(i => i.Amount * Motivation.Bears(W, o, g, i, them)).Where(v => Math.Abs(v) > .02).ToList();
            if (hits.Count == 0) continue;
            double v = Motivation.Strongest(hits);
            if (Math.Abs(v) < .06) continue;
            double was = g.Frustration;
            if (v > 0) { g.Progress += v * .5 * (1 - g.Progress); g.Frustration *= 1 - Math.Min(.8, v); }
            else { g.Frustration += -v * .5 * (1 - g.Frustration); g.Progress *= 1 + v * .3; }
            if (v > 0) g.HelpedBy = _e.Id; else g.SetBackBy = _e.Id;
            Note(v > 0 ? "1 Goal fulfilment" : "2 Goal obstruction", TraceKind.Inferred, o, $"{(v > 0 ? "Nearer" : "Further from")}: to {Motivation.Goal(W, g)}", v, _e.Id);
            if (g.Importance >= .5 && (Band(was) != Band(g.Frustration) || v > .3))
                _r.Goals.Add($"{W.Last(o)} is {(v > 0 ? "encouraged" : Band(g.Frustration) == 2 ? "badly frustrated" : "frustrated")} in their wish to {Motivation.Goal(W, g)}");
        }
        static int Band(double f) => f < .2 ? 0 : f < .5 ? 1 : 2;
    }

    // ── 2b: seeing somebody else get it ─────────────────────────────────────

    void Compare(string o, Character c, List<Impact> impacts)
    {
        foreach (var i in impacts.Where(i => i.Stake == Stake.Opportunity && i.Amount > .3 && i.By is { } x && x != o && i.Who != o && i.Who != x))
        {
            double owed = W.Expects(o, i.By!, Stake.Opportunity);
            if (owed <= 0 || !W.Expects(i.Who, i.By!, Stake.Opportunity).Equals(owed) || W.Holding(o, Role.Mentor) == i.Who) continue;
            double need = c.Goals.Select(g => Vocabulary.Needs[g.Kind].GetValueOrDefault(Stake.Opportunity) * Motivation.Need(g)).DefaultIfEmpty(0).Max();
            double v = i.Amount * need * owed;
            if (v < .08) { Note("2b Passed over", TraceKind.Considered, o, $"{W.Last(o)} was not after it", v, _e.Id); continue; }
            var g = c.Goals.Where(g => g.Status == GoalStatus.Active).MaxBy(g => Vocabulary.Needs[g.Kind].GetValueOrDefault(Stake.Opportunity) * Motivation.Need(g))!;
            g.Frustration += v * .5 * (1 - g.Frustration); g.SetBackBy = _e.Id;
            Post(o, i.By!, Feeling.Resentment, v * .3, "2b Passed over");
            Post(o, i.Who, Feeling.Resentment, v * .12, "2b Passed over");
            var t = W.Tie(o, i.By!); t.Strain = Math.Min(1, t.Strain + v * .6); t.StrainFrom.Add(_e.Id);
            Feel(o, -v);
            _r.Goals.Add($"{W.Last(o)} watched {W.Last(i.Who)} get what they wanted");
            Note("2b Passed over", TraceKind.Inferred, o, $"{W.Last(o)} wanted that chance and had some reason to expect it from {W.Last(i.By)}. A disappointment, not a grievance", v, _e.Id);
        }
    }

    // ── 5: what a contest shows ─────────────────────────────────────────────

    void Compete()
    {
        if (_e.Act.Match is not { Winners.Count: > 0 } m || m.Finish is Finish.Interference or Finish.Cheated or Finish.NoContest) return;
        double v = .02 + .07 * m.Closeness * m.Reception;
        foreach (var x in m.Winners) foreach (var y in m.Losers.Where(y => y == m.Beaten || m.StoodOut.Contains(y) || m.Losers.Count == 1))
        {
            Post(x, y, Feeling.Respect, v * (m.StoodOut.Contains(y) ? 1.4 : 1), "5 Competitive evidence");
            if (m.Finish != Finish.Exploited) Post(y, x, Feeling.Respect, v * (m.StoodOut.Contains(x) ? 1.4 : 1), "5 Competitive evidence");
        }
        if (m.Winners.Count > 1) foreach (var x in m.Winners) foreach (var y in m.Winners) if (x != y)
        { Post(x, y, Feeling.Trust, .03, "3 Demonstrated support"); Post(x, y, Feeling.Affection, .02, "3 Demonstrated support"); }
        // Fair beats grudge: a clean fight wears a little of it away.
        foreach (var x in m.Winners) foreach (var y in m.Losers) if (W.TieIf(y, x) is { } t && t[Feeling.Resentment] > .05 && m.Finish == Finish.Clean) Post(y, x, Feeling.Resentment, -.02, "5 Competitive evidence");
    }

    // ── 4b: a place already taken ───────────────────────────────────────────

    void Encroach()
    {
        if (_e.Act.Verb != Verb.Respond || _e.Act.Stance is not (Stance.Accept or Stance.Conditional) || !W.Events.TryGetValue(_e.Act.InResponseTo!.Value, out var asked)) return;
        if (Vocabulary.Verbs[asked.Act.Verb].Offers is not { } role || !Vocabulary.Exclusive(role)) return;
        string pupil = _e.Act.Actor, rival = asked.Act.Actor;
        foreach (var (old, tie) in W.Characters[pupil].Ties.Where(t => t.Key != rival && t.Value.Roles.Contains(Vocabulary.Opposite(role))).ToList())
        {
            if (!W.Knows(old, _e)) { Note("4b A place already taken", TraceKind.Considered, old, $"{W.Last(old)} does not know", 0, _e.Id); continue; }
            double v = .15 + .25 * W.Bond(old, pupil);
            Post(old, rival, Feeling.Resentment, v * .5, "4b A place already taken");
            Post(old, rival, Feeling.Trust, -v * .4, "4b A place already taken");
            Post(old, pupil, Feeling.Trust, -v * .15, "4b A place already taken");
            Feel(old, -v, rival);
            Note("4b A place already taken", TraceKind.Inferred, old, $"{W.Last(old)} sees {W.Last(rival)} moving in on {W.Last(pupil)}", v, _e.Id);
            Ask(QuestionKind.WhoseSide, pupil, rival, old, .3 + .3 * W.Bond(pupil, old));
        }
    }

    // ── 6: pulled two ways ──────────────────────────────────────────────────

    void Torn(string o, Character c, List<Impact> impacts, Dictionary<(string, string), Regard> before)
    {
        // Two people they care about, one hurting the other.
        foreach (var i in impacts.Where(i => i.Amount < -.2 && i.By is { } x && x != o && i.Who != o && x != i.Who))
        {
            double a = Side(i.By!), b = Side(i.Who), v = Math.Min(a, b) * -i.Amount * 1.4;
            if (Math.Min(a, b) < .2 || v < .12) continue;
            Note("6 Conflicting loyalties", TraceKind.Inferred, o, $"{W.Last(o)} is close to both {W.Last(i.By)} and {W.Last(i.Who)}", v, _e.Id);
            Ask(QuestionKind.WhoseSide, o, i.By!, i.Who, .2 + v);
            break;
        }
        double Side(string x) => Math.Max(before.GetValueOrDefault((o, x)).Care, W.Roles(x, o).Contains(Role.Leader) ? .35 : 0);

        // Something they wanted, got in a way they do not hold with.
        if (_e.Act.Match is { Finish: Finish.Interference or Finish.Cheated } m && m.Winners.Contains(o) && !Impacts.InOnIt(W, m) && m.Interferer is { } helper)
        {
            double gain = c.Goals.Select(g => Vocabulary.Needs[g.Kind].GetValueOrDefault(Stake.Victory) * Motivation.Need(g)).DefaultIfEmpty(0).Max();
            double shame = Motivation.Shame(c);
            if (shame > .1)
            {
                Post(o, helper, Feeling.Trust, -shame * .25, "6 Conflicting values");
                Post(o, helper, Feeling.Resentment, shame * .25, "6 Conflicting values");
                Note("6 Conflicting values", TraceKind.Inferred, o, $"{W.Last(o)} wanted the win and not the way it came", Math.Min(gain, shame), _e.Id);
                Feel(o, -Math.Max(.22, shame * .6), helper);
                if (Math.Min(gain, shame) is var pull && pull > .1) Ask(QuestionKind.WillBend, o, helper, null, .25 + pull);
            }
        }
        if (_e.Act.Crooked && _e.Act.Target == o && c.Holds(Value.FairPlay) - c.Holds(Value.Winning) * .5 is var clash && clash > .2)
        {
            Post(o, _e.Act.Actor, Feeling.Trust, -clash * .15, "6 Conflicting values");
            Note("6 Conflicting values", TraceKind.Inferred, o, $"{W.Last(_e.Act.Actor)}'s way is not {W.Last(o)}'s", clash, _e.Id);
        }
    }

    // ── Putting wrongs right ────────────────────────────────────────────────

    void Settle(Act a, List<Impact> impacts)
    {
        void Ease(string holder, string against, double by, string how)
        {
            foreach (var g in W.HeldBy(holder).Where(g => g.Against == against && g.Status is GrievanceStatus.Open or GrievanceStatus.Dormant).ToList())
            {
                g.Weight = Math.Max(0, g.Weight - by); g.TouchedWeek = W.Week;
                if (g.Weight < .2) { g.Status = GrievanceStatus.Addressed; CloseQuestions(q => q.Kind == QuestionKind.WillSeekRedress && q.Who == holder && q.About == against, how); }
                Post(holder, against, Feeling.Resentment, -by * .6, "Redress");
                Note("Redress", TraceKind.Inferred, holder, $"{(g.Status == GrievanceStatus.Addressed ? "Settled" : "Eased")}, {how}: {g.Nature}", by, [.. g.Events.Take(2)]);
                if (!_r.Grievances.Contains(g)) _r.Grievances.Add(g);
            }
        }
        if (a.Match is { } m && m.Finish is Finish.Clean && (m.Beaten ?? m.Losers.FirstOrDefault()) is { } beaten) foreach (var x in m.Winners) Ease(x, beaten, .3, "by beating them");
        else if (a.Verb == Verb.Attack && a.Target is { } hit) Ease(a.Actor, hit, .25, "by hitting back");
        else if (a.Verb == Verb.Confront && a.Target is { } said) Ease(a.Actor, said, .1, "by having it out");
        else if (a.Verb == Verb.Respond && W.Events[a.InResponseTo!.Value].Act is { Verb: Verb.Apologise or Verb.OfferHandshake } sorry)
        {
            double full = sorry.Verb == Verb.Apologise ? .55 : .2;
            Ease(a.Actor, sorry.Actor, a.Stance switch { Stance.Accept => full, Stance.Conditional => full * .6, Stance.Hedge => full * .3, _ => 0 }, "by an apology");
            if (a.Stance == Stance.Accept) { Post(a.Actor, sorry.Actor, Feeling.Trust, .08, "Redress"); Post(a.Actor, sorry.Actor, Feeling.Affection, .06, "Redress"); }
        }
    }

    // ── The ledger ──────────────────────────────────────────────────────────

    void Apply()
    {
        // How much it mattered is how strongly anybody took it, not how loud it was.
        double most = _felt.Values.Select(Math.Abs).DefaultIfEmpty(0).Max();
        double broken = _e.Readings.Where(x => x.Kind is ReadingKind.Betrayal or ReadingKind.BrokenWord).Select(x => x.Strength).DefaultIfEmpty(0).Max();
        double stakes = _e.Act.Match is { } m ? Math.Max(m.Opportunity * .35, m.Title is { } belt ? .2 + .35 * W.Titles[belt].Prestige : .08) : 0;
        if (_e.Act.Verb is Verb.LeaveGroup or Verb.Expel or Verb.Retire or Verb.TakeLeadership) stakes = .55;
        if (_e.Act.Verb == Verb.Reveal && _e.Act.FactId is { } f) stakes = .25 + .5 * W.Facts[f].Damaging;
        // Anything between two people with that much behind them is about what is behind them.
        if (_e.Act.Match is null && _e.Act.Target is { } other && W.Characters.ContainsKey(other)) stakes = Math.Max(stakes, .6 * Math.Max(W.Wariness(other, _e.Act.Actor).Weight, W.Wariness(_e.Act.Actor, other).Weight));
        _e.Significance = Math.Clamp(Math.Max(Math.Max(most * .85, broken), stakes), 0, 1);

        foreach (var ((from, to, f2), parts) in _ledger.OrderBy(k => k.Key.From, StringComparer.Ordinal).ThenBy(k => k.Key.To, StringComparer.Ordinal).ThenBy(k => k.Key.F).ToList())
        {
            double v = Motivation.Strongest(parts.Select(p => p.V));
            double cap = .1 + .8 * _e.Significance;
            v = Math.Clamp(v, -cap, cap);
            var tie = W.Tie(from, to);
            int i = (int)f2;
            double now = tie.Now[i];
            // Deep ties shrug off what is not significant. Nothing shrugs off a betrayal.
            bool against = f2 == Feeling.Resentment ? v > 0 : v * now < 0;
            if (against) v *= 1 - .65 * tie.Depth * (1 - _e.Significance);
            // The further out a feeling already is, the less the same thing moves it.
            else if (v * now > 0) v *= 1 - Math.Abs(now);
            if (f2 == Feeling.Resentment && v > 0) v *= 1 - .6 * now;
            double lo = f2 is Feeling.Resentment or Feeling.Fear ? 0 : -1;
            double next = Math.Clamp(now + v, lo, 1);
            tie.Now[i] = next;
            double lasting = .1 + .8 * _e.Significance;
            tie.Settled[i] = Math.Clamp(tie.Settled[i] + (next - now) * lasting, lo, 1);
            tie.Depth = Math.Min(1, tie.Depth + .01);
            if (Math.Abs(next - now) >= .01) _r.Ties.Add(new(from, to, f2, now, next, string.Join("; ", parts.Select(p => p.Rule).Distinct())));
        }

        _ledger.Clear();

        // A betrayal ends what it betrayed. Blood and membership are for the booker to end.
        if (_e.Readings.FirstOrDefault(x => x.Kind == ReadingKind.Betrayal) is { Strength: >= .5 } && _e.Act.Target is { } hurt && W.TieIf(_e.Act.Actor, hurt) is { } was)
            foreach (var role in was.Roles.Where(x => x is Role.Partner or Role.Friend or Role.Ally or Role.Mentor or Role.Protege or Role.Romantic).ToList())
            { W.Unbind(_e.Act.Actor, role, hurt); Note("4 Wrong done", TraceKind.Inferred, hurt, $"They are {role.ToString().ToLowerInvariant()} no longer", 0, _e.Id); }

        // A follower with cause and nowhere to put it. Recognised from the state, not from a story.
        foreach (var (o, _) in _felt.Where(p => p.Value < 0).ToList())
            foreach (var g in W.GroupsOf(o).Where(g => g.Leader is { } l && l != o))
            {
                var t = W.TieIf(o, g.Leader!); if (t is null) continue;
                double pull = t[Feeling.Resentment] + .4 * t.Strain - .3 * Math.Max(0, t[Feeling.Affection]);
                if (pull > .3) Ask(QuestionKind.WillStayLoyal, o, g.Leader, null, pull);
            }
    }

    // ── Memory ──────────────────────────────────────────────────────────────

    void Evoke(Act a)
    {
        if (a.RefersTo is not { } id || !W.Events.TryGetValue(id, out var past)) return;
        double before = W.Relevance(past);
        past.EvokedWeek = W.Week;
        Note("Memory", TraceKind.Mechanical, a.Actor, $"Brings back week {past.Week}: {Phrase.Did(W, past.Act)}", W.Relevance(past) - before, id);
        foreach (var g in W.Grievances.Where(g => g.Status == GrievanceStatus.Dormant && g.Events.Contains(id)))
            if (g.Weight > .3 && W.Knows(g.Holder, _e)) { g.Status = GrievanceStatus.Open; g.Weight *= .8; g.TouchedWeek = W.Week; _r.Grievances.Add(g); Note("Memory", TraceKind.Inferred, g.Holder, "An old grievance is live again: " + g.Nature, g.Weight, id); }
    }

    void Remember(List<Impact> impacts)
    {
        if (_e.Significance < .3) return;
        var people = impacts.Where(i => Math.Abs(i.Amount) > .2).Select(i => i.Who).Append(_e.Act.Actor).Append(_e.Act.Target ?? _e.Act.Actor).Distinct().Where(W.Characters.ContainsKey).Take(5).ToList();
        foreach (var a in people)
            foreach (var b in people)
                if (a != b) Keep(W.Tie(a, b).Moments, MostMoments);
        if (_e.Significance >= .5) foreach (var a in people) Keep(W.Characters[a].Memories, MostMemories);
        void Keep(List<int> l, int max)
        {
            l.Add(_e.Id);
            l.Sort((x, y) => (W.Events.TryGetValue(y, out var ey) ? ey.Significance : 0).CompareTo(W.Events.TryGetValue(x, out var ex) ? ex.Significance : 0));
            if (l.Count > max) l.RemoveAt(max);
        }
    }

    /// <summary>Events something unfinished still rests on.</summary>
    HashSet<int> Held() => [.. W.Grievances.SelectMany(g => g.Events), .. W.Questions.Select(q => q.Origin), .. W.Agreements.Select(g => g.Origin)];

    /// <summary>
    /// An event lives as long as somebody remembers it, and people remember a fixed number of
    /// things. Four times a year, whatever has dropped out of every memory is let go. This is the
    /// only pass over the whole world, and the only thing that bounds the history.
    /// </summary>
    void Forget()
    {
        var kept = Held();
        foreach (var c in W.Characters.Values) { kept.UnionWith(c.Memories); foreach (var t in c.Ties.Values) kept.UnionWith(t.Moments); }
        foreach (int id in W.Events.Where(p => W.Week - p.Value.Week > JudgeAfterWeeks && !kept.Contains(p.Key)).Select(p => p.Key).ToList()) { W.Events.Remove(id); W.Forgotten++; }
    }
}
