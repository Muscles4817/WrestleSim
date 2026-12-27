using static Narrative.Acw;

namespace Narrative.Experiments;

/// <summary>Several acts in one segment, matches with something riding on them, and terms.</summary>
public static class Compound
{
    public static void Run(string dir)
    {
        var o = new Out("Compound segments, stipulations and terms");
        o.P("Not one of the brief's numbered experiments. It tests sections 11 and 20: whether the order of acts matters, and whether a match can decide who has to do what.");

        o.H("The same turn, built differently");
        o.P("Avery and Blake have been partners. Casey is Blake's friend. Avery attacks Blake in every row; only what comes before it in the same segment changes.");
        o.Head("Segment", "Final act reads as", "Significance", "Blake: trust before and after the segment", "Blake's resentment", "Crowd: story fans", "Questions left");
        var secret = (World w) => { w.Facts[900] = new Fact { Id = 900, Kind = FactKind.Betrayed, Subject = "avery", Object = "blake", Text = "Avery has been working against Blake for months", True = true, Damaging = .7 }; };
        void Row(string label, params Act[] acts)
        {
            var w = People(); secret(w); var e = new Engine(w); double was = w.TieIf("blake", "avery")![Feeling.Trust]; Report r = null!; double fans = 0;
            foreach (var a in acts) { r = e.Perform(a, segment: "s"); fans = Math.Max(fans, r.Crowd.StoryFans); }
            var t = w.TieIf("blake", "avery")!;
            o.Row(label, string.Join(", ", r.Event.Readings.OrderByDescending(x => x.Strength).Take(2).Select(x => $"{x.Kind} {x.Strength:0.00}")), r.Event.Significance.ToString("0.00"), $"{was:0.00} to {t[Feeling.Trust]:0.00}", t[Feeling.Resentment].ToString("0.00"), fans.ToString("0.00"),
                string.Join("; ", w.Questions.Where(q => q.Status == QuestionStatus.Open).Select(q => Phrase.Question(w, q))));
        }
        Act hit = new(Verb.Attack, "avery", "blake"), praise = new(Verb.Praise, "avery", "blake"), gift = new(Verb.Help, "avery", "blake") { Note = "a gift" },
            reveal = new(Verb.Reveal, "avery", "blake") { FactId = 900 }, sorry = new(Verb.Apologise, "avery", "blake");
        Row("Attack", hit);
        Row("Praise, gift, attack", praise, gift, hit);
        Row("Praise, gift, reveal, attack", praise, gift, reveal, hit);
        Row("Reveal, attack", reveal, hit);
        Row("Attack, reveal", hit, reveal);
        Row("Attack, apology", hit, sorry);
        Row("Apology, attack", sorry, hit);
        o.Gap();

        o.H("Loser leaves the Syndicate");
        o.P("Cole against King, with a stipulation. The match binds somebody; the booker still has to book them going.");
        foreach (bool coleWins in new[] { false, true })
        {
            o.H3(coleWins ? "King loses" : "Cole loses");
            var e = new Engine(Fixtures.AfterAftershock());
            var s = e.Stipulate(bindsLoser: true, Verb.LeaveGroup, "whoever loses leaves the Syndicate");
            var (win, lose) = coleWins ? (Cole, King) : (King, Cole);
            o.Event(e.W, e.Perform(Scripted.Match(new() { Winners = [win], Losers = [lose], Closeness = .8, Stipulations = [s.Id] })));
            o.Li($"Agreement: {s.Status}. Bound: {e.W.Last(s.Bound)}. Still in the group: {string.Join(", ", e.W.Groups[Syndicate].Members.Select(e.W.Last))}."); o.Gap();
            o.Event(e.W, e.Perform(new Act(Verb.LeaveGroup, lose, Syndicate)));
            o.Li($"Agreement: {s.Status}. Leader: {(e.W.Groups[Syndicate].Leader is { } l ? e.W.Last(l) : "nobody")}. Members: {string.Join(", ", e.W.Groups[Syndicate].Members.Select(e.W.Last))}."); o.Gap();
        }

        o.H("Accepting on terms, then breaking them");
        {
            var e = new Engine(Fixtures.AfterAftershock());
            var offer = e.Perform(new Act(Verb.OfferMentorship, Saint, Vega));
            o.Event(e.W, e.Perform(new Act(Verb.Respond, Vega, Saint) { Stance = Stance.Conditional, InResponseTo = offer.Event.Id, Note = "never touch Mercer" }));
            o.P("The terms themselves are a second booking, a promise from Saint. The engine does not work out what terms somebody would ask for.");
            o.Event(e.W, e.Perform(new Act(Verb.Promise, Saint, Vega) { Asks = Verb.Attack, AsksTarget = Mercer, Never = true }));
            e.EndWeek();
            o.Event(e.W, e.Perform(new Act(Verb.Attack, Saint, Mercer)));
        }
        o.Save(dir, "10-compound-segments.md");
    }

    static World People()
    {
        var w = new World();
        foreach (var (id, name) in new[] { ("avery", "Avery"), ("blake", "Blake"), ("casey", "Casey") })
            w.Add(new Character { Id = id, Name = name, Age = 30, Alignment = Alignment.Tweener, Standing = 70, Personality = Enum.GetValues<Trait>().ToDictionary(t => t, _ => .5), Values = Enum.GetValues<Value>().ToDictionary(t => t, _ => .4), Goals = [new Goal { Kind = GoalKind.CompetitiveSuccess, Importance = .7 }] });
        Narrative.Ties.Of(w, "avery", Role.Partner, "blake"); Narrative.Ties.Of(w, "casey", Role.Friend, "blake");
        return w;
    }
}
