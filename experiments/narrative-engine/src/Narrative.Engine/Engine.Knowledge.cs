namespace Narrative;

// Rule 7 (what people know), agreements, rule 8 (questions), the crowd, and the passing of time.
public sealed partial class Engine
{
    // ── 7: communication changes belief, never truth ────────────────────────

    void Communicate(Act a)
    {
        if (a.FactId is not { } f || a.Verb is Verb.Promise) return;
        var fact = W.Facts[f];
        var said = W.BeliefOf(a.Actor, f);
        bool lie = a.Verb is Verb.Claim or Verb.Accuse or Verb.Reveal && said is { Confidence: var known } && (a.Asserts ? known < -.4 : known > .4);
        if (lie) Note("7 Public communication", TraceKind.Inferred, a.Actor, $"{W.Last(a.Actor)} does not believe what they are saying", 1, _e.Id);

        foreach (var who in Hearers(a, fact))
        {
            var had = W.BeliefOf(who, f);
            if (a.Verb == Verb.Hint || a.Verb == Verb.Threaten)
            {
                if (had is null) { W.Believe(who, f, 0, _e.Id, content: false); Note("7 Public communication", TraceKind.Inferred, who, $"{Mind(who)} now knows there is something, and not what", 0, _e.Id); }
                continue;
            }
            double was = had is { KnowsContent: true } ? had.Confidence : 0;
            int? source = had?.ToldIn;
            // What they saw for themselves, or already know, is not up for argument.
            if (Math.Abs(was) >= .95 && a.Verb != Verb.Prove) continue;
            double say = a.Asserts ? 1 : -1, weight;
            if (a.Verb == Verb.Prove) weight = 1.4;
            else if (who == World.Audience) weight = .5 + .2 * Crowd(a.Actor).Sentiment + (a.Verb == Verb.Reveal ? .25 : 0);
            else weight = Math.Clamp(.3 + .35 * W.Characters[who].Is(Trait.Trustfulness) + .45 * W.Regard0(who, a.Actor)[Feeling.Trust] + (a.Verb == Verb.Reveal ? .2 : 0)
                                     - .4 * Math.Max(0, W.Care(who, fact.Subject)) * (fact.Damaging > 0 ? 1 : 0), .05, .95);
            double now = Math.Clamp(was + say * weight * (was * say < 0 ? .8 : 1 - .4 * Math.Abs(was)), -1, 1);
            var b = W.Believe(who, f, now, was * now <= 0 || had is null || !had.KnowsContent ? _e.Id : had.ToldIn);
            Note("7 Public communication", TraceKind.Inferred, who, $"{Mind(who)} {Sure(now)} that {fact.Text}", now, _e.Id);
            if (who != World.Audience) Believed(who, fact, was, now, source);
        }
        if (a.Verb is Verb.Claim or Verb.Accuse or Verb.Prove or Verb.Reveal)
            CloseQuestions(q => q.FactId == f && (q.Kind == QuestionKind.WhatIsTheSecret && a.Asserts || a.Verb == Verb.Prove), a.Verb == Verb.Prove ? "it was proved one way or the other" : "it came out");
    }

    string Mind(string who) => who == World.Audience ? "The audience" : W.Last(who);
    static string Sure(double c) => c > .75 ? "is sure" : c > .4 ? "believes" : c > .1 ? "half believes" : c > -.1 ? "does not know what to make of the idea" : c > -.4 ? "doubts" : "does not believe";

    /// <summary>The people it could matter to. Everybody else heard it too, and is not worth storing.</summary>
    IEnumerable<string> Hearers(Act a, Fact fact)
    {
        var l = new SortedSet<string>(StringComparer.Ordinal);
        if (W.Knows(World.Audience, _e)) l.Add(World.Audience);
        foreach (var x in a.Present.Append(a.Target).Append(fact.Object).Append(fact.Subject).OfType<string>()) l.Add(x);
        l.UnionWith(W.RegardedBy(fact.Subject).Take(MostObservers));
        l.UnionWith(W.Beliefs.Where(b => b.Key != World.Audience && b.Value.ContainsKey(fact.Id)).Select(b => b.Key));
        l.Remove(a.Actor);
        return l.Where(x => x == World.Audience || W.Characters.ContainsKey(x) && W.Knows(x, _e)).ToList();
    }

    void Believed(string who, Fact fact, double was, double now, int? toldIn)
    {
        var c = W.Characters[who];
        // Coming to believe you were wronged is being wronged, as far as they are concerned.
        if (fact.Kind is FactKind.Betrayed or FactKind.Responsible && fact.Object == who && was < .4 && now >= .4)
        {
            double w = Math.Min(1, (fact.Kind == FactKind.Betrayed ? .75 : .55) * now * (.7 + .5 * W.Bond(who, fact.Subject)));
            Aggrieve(who, fact.Subject, "believes that " + fact.Text, w, [_e.Id], fact.Id);
            Post(who, fact.Subject, Feeling.Resentment, w * .6, "7 Belief"); Post(who, fact.Subject, Feeling.Trust, -w * .8, "7 Belief");
            Feel(who, -w, fact.Subject);
            Note("7 Belief", TraceKind.Inferred, who, $"{W.Last(who)} blames {W.Last(fact.Subject)}, on what they have been told", w, _e.Id);
        }
        if (was >= .4 && now <= -.2)
        {
            foreach (var g in W.HeldBy(who).Where(g => g.RestsOnFact == fact.Id && g.Status is GrievanceStatus.Open or GrievanceStatus.Dormant).ToList())
            {
                g.Status = GrievanceStatus.Mistaken; g.TouchedWeek = W.Week;
                if (!_r.Grievances.Contains(g)) _r.Grievances.Add(g);
                Post(who, fact.Subject, Feeling.Resentment, -g.Weight * .6, "7 Belief corrected"); Post(who, fact.Subject, Feeling.Trust, g.Weight * .45, "7 Belief corrected");
                CloseQuestions(q => q.Kind == QuestionKind.WillSeekRedress && q.Who == who && q.About == fact.Subject, "it never happened");
                Note("7 Belief corrected", TraceKind.Inferred, who, $"{W.Last(who)} had blamed {W.Last(fact.Subject)} for nothing", g.Weight, [.. g.Events.Take(2), _e.Id]);
            }
            // And somebody told them so.
            if (toldIn is { } id && W.Events.TryGetValue(id, out var told) && told.Act.Actor != who && told.Act.Actor != _e.Act.Actor)
            {
                double w = .3 + .3 * W.Bond(who, told.Act.Actor) + .1 * c.Is(Trait.Pride);
                Aggrieve(who, told.Act.Actor, "misled them: " + Phrase.Did(W, told.Act), w, [id, _e.Id], null);
                Post(who, told.Act.Actor, Feeling.Trust, -w, "7 Belief corrected"); Post(who, told.Act.Actor, Feeling.Resentment, w * .5, "7 Belief corrected");
                Feel(who, -w, told.Act.Actor);
                Note("7 Belief corrected", TraceKind.Inferred, who, $"{W.Last(who)} now knows who misled them", w, id, _e.Id);
            }
        }
    }

    // ── Agreements ──────────────────────────────────────────────────────────

    void KeepAgreements(Act a)
    {
        if (a.Verb == Verb.Promise && a.Target is { } to)
        {
            var g = new Agreement { Id = W.NextId++, Bound = a.Actor, OwedTo = to, Duty = a.Never ? Duty.NeverDoIt : Duty.DoIt, Verb = a.Asks ?? Verb.Help, Target = a.AsksTarget, FactId = a.FactId, Parties = [a.Actor, to], Origin = _e.Id, Text = _r.Summary, DueWeek = a.Never ? null : W.Week + 6 };
            W.Agreements.Add(g);
            Ask(QuestionKind.WillKeepWord, a.Actor, to, null, .3, agreement: g.Id, fact: a.FactId);
            Note("Agreement", TraceKind.Mechanical, a.Actor, g.Text, 0, _e.Id);
            return;
        }
        // Obeying an order is agreeing to do it; doing it is a separate booking.
        foreach (var g in W.Agreements.Where(g => g.Bound == a.Actor && g.Status is AgreementStatus.Standing or AgreementStatus.Due && g.Verb == a.Verb
                                                  && (g.FactId is null || g.FactId == a.FactId) && (g.Target is null || g.Target == a.Target || g.Target == a.About)).ToList())
            Conclude(g, kept: g.Duty == Duty.DoIt);
        if (a.Match is null) Apply();
    }

    void Conclude(Agreement g, bool kept)
    {
        g.Status = kept ? AgreementStatus.Kept : AgreementStatus.Broken;
        CloseQuestions(q => q.AgreementId == g.Id, kept ? "they kept their word" : "they broke it");
        string bound = g.Bound!, owed = g.OwedTo ?? "";
        _r.Direct.Add($"{W.Last(bound)} {(kept ? "kept" : "broke")} their word: {g.Text}");
        _e.Readings.Add(new(kept ? ReadingKind.KeptWord : ReadingKind.BrokenWord, kept ? .5 : .6, g.Text));
        if (!W.Characters.TryGetValue(owed, out var c)) return;
        if (!W.Knows(owed, _e)) { Note("4 Broken word", TraceKind.Considered, owed, $"{W.Last(owed)} does not know it was broken", 0, g.Origin, _e.Id); return; }
        if (kept) { Post(owed, bound, Feeling.Trust, .12, "Kept word"); Note("Kept word", TraceKind.Inferred, owed, $"{W.Last(bound)} did what they said", .12, g.Origin, _e.Id); return; }
        // It matters as much as they believed it, and as much as what it cost them.
        double cost = g.FactId is { } f ? W.Facts[f].Damaging : .3;
        double v = Math.Min(1, .2 + .45 * cost + .35 * W.Bond(owed, bound)) * (1 - .4 * W.Enmity(owed, bound));
        Post(owed, bound, Feeling.Trust, -v, "4 Broken word"); Post(owed, bound, Feeling.Resentment, v * .5, "4 Broken word");
        Feel(owed, -v); _e.Wronged ??= owed;
        Note("4 Broken word", TraceKind.Inferred, owed, $"{W.Last(owed)} was promised otherwise", v, g.Origin, _e.Id);
        if (v >= GrievanceAt) Aggrieve(owed, bound, "broke their word: " + g.Text, v, [g.Origin, _e.Id], null);
    }

    /// <summary>A stipulation riding on a match that has not happened yet.</summary>
    public Agreement Stipulate(bool bindsLoser, Verb verb, string text, string? target = null, Duty duty = Duty.DoIt, int? fact = null)
    {
        var g = new Agreement { Id = W.NextId++, BindsLoser = bindsLoser, Verb = verb, Target = target, Duty = duty, FactId = fact, Text = text };
        W.Agreements.Add(g);
        return g;
    }

    // ── 8: questions ────────────────────────────────────────────────────────

    void AskQuestions(Act a)
    {
        var def = Vocabulary.Verbs[a.Verb];
        if (Vocabulary.AnswersTo(a).Length > 0 && a.Target is { } t && W.Characters.ContainsKey(t))
            Ask(QuestionKind.WillAnswer, t, a.Actor, null, a.Verb switch { Verb.Challenge => .5, Verb.Order => .45, Verb.OfferHandshake => .1, Verb.RequestHelp => .25, _ => .4 });
        if (a.Verb == Verb.Respond)
        {
            var asked = W.Events[a.InResponseTo!.Value];
            if (a.Stance != Stance.Hedge) CloseQuestions(q => q.Kind == QuestionKind.WillAnswer && q.Who == a.Actor && q.Origin == asked.Id, "they answered");
            if (a.Stance is Stance.Decline or Stance.Confront or Stance.Accept) CloseQuestions(q => q.Kind == QuestionKind.WhoseSide && q.Who == a.Actor && (q.About == asked.Act.Actor || q.Other == asked.Act.Actor) && a.Stance != Stance.Accept, "they chose");
        }
        if (a.Verb is Verb.Claim or Verb.Accuse && a.FactId is { } f) Ask(QuestionKind.IsItTrue, a.Actor, W.Facts[f].Subject, null, .25 + .4 * W.Facts[f].Damaging, f);
        if (a.Verb is Verb.Hint && a.FactId is { } h) Ask(QuestionKind.WhatIsTheSecret, a.Actor, W.Facts[h].Subject, null, .35 + .3 * W.Facts[h].Damaging, h);
        if (a.Match is { Finish: Finish.Cheated } cheat) CloseQuestions(q => q.Kind == QuestionKind.WillBend && cheat.Winners.Contains(q.Who), "they did it themselves");
        if (a.Verb is Verb.Confront or Verb.WithdrawSupport || a.Verb == Verb.Respond && a.Stance is Stance.Decline or Stance.Confront) CloseQuestions(q => q.Kind == QuestionKind.WillBend && q.Who == a.Actor && q.About == a.Target, "not that far");
        if (a.Verb is Verb.LeaveGroup or Verb.Expel) CloseQuestions(q => q.Kind == QuestionKind.WillStayLoyal && (q.Who == a.Actor || q.Who == a.Target), "it is over");
        // Something big and unaccounted for. An explanation later, from whoever did it, answers it.
        if (_e.Significance >= .4 && a.Target is { } victim && W.Characters.ContainsKey(victim) && _r.Crowd.Reads.Any(r => r.Kind == ReadingKind.Unexplained && r.Strength >= .35)) Ask(QuestionKind.Why, a.Actor, victim, null, _e.Significance * .8);
        if (a.Verb == Verb.Reveal && a.FactId is { } told) CloseQuestions(q => q.Kind == QuestionKind.Why && q.Who == W.Facts[told].Subject && (q.About == W.Facts[told].Object || W.Facts[told].Object is null), "the truth came out");
        if (a.RefersTo is { } back && a.Match is null) CloseQuestions(q => q.Kind == QuestionKind.Why && q.Who == a.Actor && q.Origin == back, "they said why");
        if (a.Match is { Winners.Count: > 0 } m && (m.Beaten ?? m.Losers.FirstOrDefault()) is { } lost)
        {
            if (m.Finish is Finish.Interference or Finish.Cheated or Finish.NoContest) Ask(QuestionKind.WasItSettled, lost, m.Winners[0], null, m.Title is not null || m.Opportunity > 0 ? .6 : .3);
            else if (m.Finish == Finish.Clean) CloseQuestions(q => q.Kind == QuestionKind.WasItSettled && (q.Who == lost && q.About == m.Winners[0] || q.Who == m.Winners[0] && q.About == lost), $"{W.Last(m.Winners[0])} won it cleanly");
        }
        foreach (var g in _r.Grievances.Where(g => g.Status == GrievanceStatus.Open && g.Weight >= .4)) Ask(QuestionKind.WillSeekRedress, g.Holder, g.Against, null, g.Weight * .8);
    }

    void Ask(QuestionKind kind, string who, string? about, string? other, double weight, int? fact = null, int? agreement = null)
    {
        if (weight < .22) { Note("8 Unresolved", TraceKind.Considered, who, "Not enough in it to leave anything hanging", weight, _e.Id); return; }
        weight = Math.Min(1, weight);
        var q = W.Questions.FirstOrDefault(q => q.Status == QuestionStatus.Open && q.Kind == kind && q.Who == who && q.About == about && (q.Other == other || kind == QuestionKind.WhoseSide && q.Other is not null) && q.AgreementId == agreement);
        if (q is not null)
        {
            q.Weight = Math.Min(1, Math.Max(Weigh(q), weight) + .1); q.TouchedWeek = W.Week; q.AudienceKnows |= W.Knows(World.Audience, _e);
            if (kind == QuestionKind.WillAnswer) q.Origin = _e.Id;
            return;
        }
        q = new Question { Id = W.NextId++, Kind = kind, Who = who, About = about, Other = other, Weight = weight, Origin = _e.Id, OpenedWeek = W.Week, TouchedWeek = W.Week, FactId = fact, AgreementId = agreement, AudienceKnows = W.Knows(World.Audience, _e) };
        W.AddQuestion(q); _r.Opened.Add(q);
        W.Stirred[who] = W.Week;
        Note("8 Unresolved", TraceKind.Inferred, who, Phrase.Question(W, q), weight, _e.Id);
        // Room for so many and no more: the least alive gives way.
        string promo = W.Characters.TryGetValue(who, out var c) ? c.Promotion : "";
        Trim(W.Questions.Where(x => x.Status == QuestionStatus.Open && x.Who == who).ToList(), MostQuestionsEach);
        Trim(W.Questions.Where(x => x.Status == QuestionStatus.Open && W.Characters.TryGetValue(x.Who, out var y) && y.Promotion == promo).ToList(), MostQuestions);
        void Trim(List<Question> open, int max)
        {
            foreach (var x in open.OrderByDescending(Weigh).ThenBy(x => x.Id).Skip(max)) { x.Status = QuestionStatus.Lapsed; x.HowItEnded = "crowded out"; }
        }
    }

    /// <summary>How alive a question is now.</summary>
    public double Weigh(Question q) => q.Weight * Math.Pow(.5, (W.Week - q.TouchedWeek) / 6.0);

    void CloseQuestions(Func<Question, bool> which, string how)
    {
        foreach (var q in W.Questions.Where(q => q.Status == QuestionStatus.Open).Where(which).ToList())
        {
            q.Status = QuestionStatus.Resolved; q.HowItEnded = how; q.TouchedWeek = W.Week; _r.Closed.Add(q);
            Note("8 Resolved", TraceKind.Inferred, q.Who, $"{Phrase.Question(W, q)} {how}", q.Weight, q.Origin, _e.Id);
        }
    }

    // ── The crowd ───────────────────────────────────────────────────────────

    public Standpoint Crowd(string who)
    {
        if (W.Crowd.TryGetValue(who, out var s)) return s;
        var c = W.Characters[who];
        // Nobody surveyed them: a guess from standing and how they are presented.
        return W.Crowd[who] = new Standpoint
        {
            Awareness = Math.Clamp(c.Standing / 90, .05, 1), Attachment = Math.Clamp(c.Standing / 130, .03, .8),
            Sentiment = c.Alignment switch { Alignment.Face => .5, Alignment.Heel => -.45, _ => .1 }
        };
    }

    void Watch(List<Impact> impacts)
    {
        var n = _r.Crowd;
        if (!n.Saw) { n.Says.Add("The audience does not know this happened."); return; }
        var on = Involved(impacts).Take(6).ToList();
        if (on.Count == 0) return;
        double known = on.Max(x => Crowd(x).Awareness * (.4 + .6 * Crowd(x).Attachment));
        double contest = _e.Act.Match is { } m ? .35 + .65 * m.Reception * (.5 + .5 * m.Closeness) : 0;
        n.StoryFans = Math.Clamp(known * (.15 + 1.1 * _e.Significance), 0, 1);
        n.SportFans = Math.Clamp(known * Math.Max(contest, .1 + .4 * _e.Significance), 0, 1);

        // For or against: judged by who it was done to.
        double approve = 0;
        foreach (var i in impacts.Where(i => i.By == _e.Act.Actor && i.Who != i.By && W.Characters.ContainsKey(i.Who))) approve += i.Amount * Crowd(i.Who).Sentiment;
        if (_e.Act.Match is { Finish: Finish.Interference or Finish.Cheated } dirty) { approve -= .4; if (dirty.Interferer is { } y) Crowd(y).Sentiment = Math.Max(-1, Crowd(y).Sentiment - .04); }
        else if (_e.Act.Match is { Winners.Count: > 0 } mm) approve = .5 * Crowd(mm.Winners[0]).Sentiment;
        n.Approval = Math.Clamp(approve, -1, 1);

        foreach (var x in on)
        {
            var s = Crowd(x);
            s.Awareness += (1 - s.Awareness) * (.02 + .12 * _e.Significance);
            s.Attachment += (1 - s.Attachment) * (.004 + .08 * _e.Significance * known);
            if (x == _e.Act.Actor && _e.Act.Match is null) s.Sentiment = Math.Clamp(s.Sentiment + n.Approval * .15 * _e.Significance, -1, 1);
            if (_e.Wronged == x) s.Sentiment = Math.Clamp(s.Sentiment + .1 * _e.Significance, -1, 1);
        }

        // Was something they were waiting for settled?
        foreach (var q in _r.Closed.Where(q => q.AudienceKnows))
        {
            double waited = q.Weight * known * Math.Min(1, .15 + .4 * (W.Week - q.OpenedWeek));      // nothing pays off the minute it is asked
            bool liked = q.Kind != QuestionKind.WillKeepWord || q.HowItEnded!.Contains("kept") == Crowd(q.Who).Sentiment > 0;
            n.Satisfaction = Math.Max(n.Satisfaction, waited * (liked ? 1 : .4));
        }
        n.Says.Add(n.StoryFans > .55 ? "It got people talking." : n.StoryFans > .3 ? "It registered with the people who follow the stories." : "It passed without much notice.");
        if (_e.Significance > .45 && known < .3) n.Says.Add("It was a big moment between people the audience barely knows.");
        if (n.Approval < -.25) n.Says.Add("They hated it, which may be what was wanted."); else if (n.Approval > .25) n.Says.Add("They were behind it.");
        foreach (var q in _r.Opened.Where(q => q.AudienceKnows).OrderByDescending(q => q.Weight).Take(2)) n.Says.Add($"They want to know: {Phrase.Question(W, q)}{Hopes(q)}");
        if (n.Satisfaction > .3) n.Says.Add("It paid off something they had been waiting for.");
    }

    /// <summary>What they expect, from what they have seen; and what they want, from whose side they are on.</summary>
    string Hopes(Question q)
    {
        if (!W.Characters.ContainsKey(q.Who)) return "";
        double side = Crowd(q.Who).Sentiment, other = q.About is { } a && W.Characters.ContainsKey(a) ? Crowd(a).Sentiment : 0;
        return q.Kind switch
        {
            QuestionKind.WillSeekRedress => side > other ? " They want to see it." : " They would rather it came to nothing.",
            QuestionKind.WillKeepWord => W.Characters[q.Who].Alignment == Alignment.Heel ? " They expect not, and hope to be wrong." : " They expect so.",
            QuestionKind.WillStayLoyal => other < -.2 ? " They expect it to hold, and want it to break." : "",
            QuestionKind.WhoseSide when q.Other is { } o && W.Characters.ContainsKey(o) && q.About is not null => Crowd(o).Sentiment > other ? $" They want it to be {W.Last(o)}." : $" They want it to be {W.Last(q.About)}.",
            _ => ""
        };
    }

    // ── Who might respond ───────────────────────────────────────────────────

    void Invite(Act a)
    {
        if (Vocabulary.AnswersTo(a).Length > 0 && a.Target is { } t && W.Characters.ContainsKey(t)) _r.Reactions.Add(Reactions.Answer(W, _e));
        foreach (var (who, v) in _felt.OrderByDescending(p => Math.Abs(p.Value)).ThenBy(p => p.Key, StringComparer.Ordinal).Take(4))
            if ((who != a.Actor || a.Match is not null) && !(_r.Reactions.Count > 0 && _r.Reactions[0].Who == who) && Reactions.Unprompted(W, _e, who, v, _at.GetValueOrDefault(who)) is { } r) _r.Reactions.Add(r);
    }

    // ── Time ────────────────────────────────────────────────────────────────

    public const int JudgeAfterWeeks = 8;

    /// <summary>
    /// A week passes. Only what is open is looked at: characters and ties age when somebody next
    /// looks at them.
    /// </summary>
    public void EndWeek()
    {
        W.Week++;
        foreach (var q in W.Questions) if (q.Status == QuestionStatus.Open && Weigh(q) < .1) { q.Status = QuestionStatus.Lapsed; q.HowItEnded = "nobody asked any more"; }
        if (W.Questions.RemoveAll(q => q.Status != QuestionStatus.Open && W.Week - q.TouchedWeek > 26) > 0) W.Reindex();
        foreach (var g in W.Grievances)
            if (g.Status == GrievanceStatus.Open && g.Weight * Math.Pow(.5, (W.Week - g.TouchedWeek) / (8 + 40 * g.Weight)) < .16) g.Status = GrievanceStatus.Dormant;
        if (W.Grievances.RemoveAll(g => W.Week - g.TouchedWeek > 52 && (g.Status is GrievanceStatus.Addressed or GrievanceStatus.Mistaken || g.Status == GrievanceStatus.Dormant && g.Weight < .5)) > 0) W.Reindex();
        foreach (var g in W.Agreements.Where(g => g.Status is AgreementStatus.Standing or AgreementStatus.Due && g.DueWeek < W.Week)) g.Status = AgreementStatus.Released;
        W.Agreements.RemoveAll(g => g.Status is not AgreementStatus.Standing and not AgreementStatus.Due && !W.Events.ContainsKey(g.Origin));
        foreach (var k in W.Stirred.Where(p => W.Week - p.Value > 8).Select(p => p.Key).ToList()) W.Stirred.Remove(k);
        foreach (var k in W.Suggested.Where(p => W.Week - p.Value > 16).Select(p => p.Key).ToList()) W.Suggested.Remove(k);

        // Old enough to judge: what mattered stays, the rest is let go.
        int n = 0;
        HashSet<int>? held = null;
        while (n < W.Recent.Count && W.Events.TryGetValue(W.Recent[n], out var e) && W.Week - e.Week > JudgeAfterWeeks)
        {
            held ??= Held();
            if (e.Significance < .3 && !held.Contains(e.Id)) { W.Events.Remove(e.Id); W.Forgotten++; }
            n++;
        }
        W.Recent.RemoveRange(0, n);
        if (W.Week % 13 == 0) Forget();
    }
}
