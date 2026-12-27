using static Narrative.Acw;

namespace Narrative.Experiments;

/// <summary>Experiments 1 to 6: authored inputs, engine outputs.</summary>
public static class Scripted
{
    public static Act Match(MatchResult m) => new(Verb.Compete, m.Winners[0], m.Beaten ?? m.Losers[0]) { Match = m };
    static string Pct(Reaction r, Stance s) => r.Options.FirstOrDefault(o => o.Act?.Stance == s) is { } x ? x.Plausibility.ToString("P0") : "–";

    public static void One(string dir)
    {
        var o = new Out("Experiment 1: ordinary booking");
        var e = new Engine(Create());
        foreach (var (show, steps, premium) in Fixtures.Ordinary())
        {
            o.H(show);
            foreach (var s in steps) { o.H3(s.Label); o.Event(e.W, s.Do(e)); }
            foreach (var t in e.EndShow(show, premium, [King, Wolfe, Steele, Mercer, Cross, Saint, Vega])) o.Li($"{t.Text} ({t.Value:0.00})");
            e.EndWeek();
            o.H3("Suggestions after " + show);
            var sg = new Suggestions(e.W, e); var l = sg.For(); o.Suggestions(e.W, l); sg.Shown(l);
        }
        o.H("Where everybody stands");
        foreach (var c in e.W.Characters.Values.Where(c => c.Promotion == "acw"))
        {
            o.H3(c.Name);
            foreach (var g in c.Goals) o.Li($"Wants to {Motivation.Goal(e.W, g)}: frustration {g.Frustration:0.00}, progress {g.Progress:0.00}");
            foreach (var (to, t) in c.Ties.Where(t => e.W.Characters.ContainsKey(t.Key) && t.Key != "opponent")) o.Li($"On {e.W.Last(to)}: {Phrase.Regard(e.W, c.Id, to)}");
        }
        o.Save(dir, "01-ordinary-booking.md");
    }

    // ── 2 ───────────────────────────────────────────────────────────────────

    static (Engine E, Report R) Approach(World w, bool quiet = false)
    {
        var e = new Engine(w);
        if (!quiet) e.Perform(new Act(Verb.Criticise, Saint, Mercer) { Present = [Vega] }, segment: "approach");
        return (e, e.Perform(new Act(Verb.OfferMentorship, Saint, Vega), segment: "approach"));
    }

    public static void Two(string dir)
    {
        var o = new Out("Experiment 2: competing mentorships");
        o.H("A. Saint runs Mercer down and offers Vega guidance");
        var (e, r) = Approach(Fixtures.AfterAftershock());
        o.Event(e.W, r);

        o.H("The same offer to a different Vega");
        o.P("Everything else is held still. One thing changes per row.");
        o.Head("Vega", "Accept", "On conditions", "No answer", "Turn down", "Question him", "What moved most");
        void Row(string label, Action<World> change, bool quiet = false)
        {
            var w = Fixtures.AfterAftershock(); change(w);
            var (_, x) = Approach(w, quiet); var a = x.Reactions[0];
            var yes = Motivation.ToAccept(w, Vega, x.Event);
            o.Row(label, Pct(a, Stance.Accept), Pct(a, Stance.Conditional), Pct(a, Stance.Hedge), Pct(a, Stance.Decline), Pct(a, Stance.Confront), Out.Reasons(yes, 2));
        }
        var none = (World _) => { };
        Row("As he is", none);
        Row("More ambitious (success matters 1.0, recognition 1.0)", w => { foreach (var g in w.Characters[Vega].Goals) if (g.Kind != GoalKind.Acceptance) g.Importance = 1; });
        Row("Less loyal (loyalty 0.2)", w => w.Characters[Vega].Values[Value.Loyalty] = .2);
        Row("More suspicious (trustfulness 0.1)", w => w.Characters[Vega].Personality[Trait.Trustfulness] = .1);
        Row("Let down by Mercer three times", w => { var x = new Engine(w); for (int i = 0; i < 3; i++) { x.Perform(new Act(Verb.Abandon, Mercer, Vega)); x.EndWeek(); } });
        Row("Already successful (six wins)", w => { var x = new Engine(w); for (int i = 0; i < 6; i++) { x.Perform(Match(new() { Winners = [Vega], Losers = [Cole], Closeness = .5 })); x.EndWeek(); } });
        Row("Badly frustrated (five losses)", w => { var x = new Engine(w); for (int i = 0; i < 5; i++) { x.Perform(Match(new() { Winners = [Steele], Losers = [Vega], Closeness = .3 })); x.EndWeek(); } });
        Row("Saint has helped him before", w => { var x = new Engine(w); x.Perform(new Act(Verb.Protect, Saint, Vega) { About = Steele }); x.Perform(new Act(Verb.Help, Saint, Vega)); });
        Row("Saint attacked him before", w => { var x = new Engine(w); x.Perform(new Act(Verb.Attack, Saint, Vega)); });
        Row("Saint was his partner, and betrayed him", w => { Narrative.Ties.Of(w, Saint, Role.Partner, Vega); var x = new Engine(w); x.Perform(new Act(Verb.Attack, Saint, Vega)); });
        Row("As he is, and Saint leaves Mercer out of it", none, quiet: true);
        Row("No mentor at all", w => { w.Unbind(Mercer, Role.Mentor, Vega); });

        o.H("The booker lets Vega leave it open");
        o.Event(e.W, e.Perform(new Act(Verb.Respond, Vega, Saint) { Stance = Stance.Hedge, InResponseTo = r.Event.Id }, Source.AuthorisedReaction));
        e.EndWeek();

        o.H("B. Saint urges him to cheat. He refuses, and loses");
        var urge = e.Perform(new Act(Verb.Help, Saint, Vega) { Crooked = true }, segment: "b"); o.Event(e.W, urge);
        o.Event(e.W, e.Perform(new Act(Verb.Respond, Vega, Saint) { Stance = Stance.Decline, InResponseTo = urge.Event.Id }, segment: "b"));
        o.Event(e.W, e.Perform(Match(new() { Winners = [Cole], Losers = [Vega], Closeness = .8 }), segment: "b"));
        e.EndWeek();

        o.H("C. Saint interferes without being asked. Vega wins");
        o.Event(e.W, e.Perform(Match(new() { Winners = [Vega], Losers = [Cole], Finish = Finish.Interference, Interferer = Saint, WinnerInOnIt = false, Closeness = .6 })));
        e.EndWeek();

        o.H("D. Mercer is really injured");
        string before = Phrase.Regard(e.W, Vega, Mercer); int events = e.W.Events.Count, grievances = e.W.Grievances.Count;
        e.RealInjury(Mercer, 17);
        o.Li($"Vega on Mercer before: {before}"); o.Li($"Vega on Mercer after: {Phrase.Regard(e.W, Vega, Mercer)}");
        o.Li($"New fictional events: {e.W.Events.Count - events}. New grievances: {e.W.Grievances.Count - grievances}."); o.Gap();

        o.H("E. Vega keeps winning with Saint around");
        foreach (var (finish, note) in new[] { (Finish.Clean, "clean"), (Finish.Interference, "helped again"), (Finish.Clean, "clean"), (Finish.Interference, "helped again") })
        {
            o.H3($"Week {e.W.Week}: {note}");
            o.Event(e.W, e.Perform(Match(new() { Winners = [Vega], Losers = [note == "clean" ? Cole : Steele], Finish = finish, Interferer = finish == Finish.Clean ? null : Saint, WinnerInOnIt = finish == Finish.Clean ? null : false, Closeness = .6 })), traces: false);
            e.Perform(new Act(Verb.Help, Saint, Vega));
            e.EndWeek();
        }
        o.Li("Vega on Saint: " + Phrase.Regard(e.W, Vega, Saint)); o.Li("Vega on Mercer: " + Phrase.Regard(e.W, Vega, Mercer)); o.Li("Mercer on Saint: " + Phrase.Regard(e.W, Mercer, Saint));
        foreach (var g in e.W.HeldBy(Vega).Concat(e.W.HeldBy(Mercer))) o.Li("Grievance: " + Phrase.Grievance(e.W, g));
        foreach (var q in e.W.Questions.Where(q => q.Status == QuestionStatus.Open)) o.Li("Open: " + Phrase.Question(e.W, q));
        o.H3("Suggestions at this point"); o.Suggestions(e.W, new Suggestions(e.W, e).For());

        o.H("Five authored endings from the same point");
        o.P("The world is copied, then each ending is booked. The engine judges and absorbs it; it did not choose it.");
        void Branch(string name, params Func<Engine, Act>[] acts)
        {
            var x = new Engine(e.W.Clone());
            o.H3(name);
            foreach (var a in acts) o.Event(x.W, x.Perform(a(x)), traces: false, reactions: false);
            x.EndWeek();
            o.Li("Vega on Saint: " + Phrase.Regard(x.W, Vega, Saint)); o.Li("Vega on Mercer: " + Phrase.Regard(x.W, Vega, Mercer));
            o.Li("Next ideas: " + string.Join("; ", new Suggestions(x.W, x).For(4).Select(s => s.Headline))); o.Gap();
        }
        Act Offer(Engine x) => new(Verb.OfferMentorship, Saint, Vega);
        Act Say(Engine x, Stance s) => new(Verb.Respond, Vega, Saint) { Stance = s, InResponseTo = x.W.Recent[^1] };
        Branch("Vega embraces Saint's way", Offer, x => Say(x, Stance.Accept), x => new Act(Verb.WithdrawSupport, Vega, Mercer), _ => Match(new() { Winners = [Vega], Losers = [Cole], Finish = Finish.Cheated }));
        Branch("Vega rejects Saint", _ => new Act(Verb.Confront, Vega, Saint), _ => new Act(Verb.Defend, Vega, Mercer) { About = Saint });
        Branch("Vega stays conflicted", Offer, x => Say(x, Stance.Hedge));
        Branch("Vega takes something from both", Offer, x => Say(x, Stance.Conditional), _ => new Act(Verb.Praise, Vega, Mercer));
        Branch("Saint loses interest", _ => new Act(Verb.Abandon, Saint, Vega));
        o.Save(dir, "02-competing-mentorships.md");
    }

    // ── 3 ───────────────────────────────────────────────────────────────────

    public static readonly (string Name, Action<World> Change)[] LoyaltyCases =
    [
        ("As they are", _ => { }),
        ("Strong loyalty to King, little for Cross", w => { Narrative.Ties.Set(w, Cole, King, .75, .5, .7, depth: .7); Narrative.Ties.Set(w, Cole, Cross, .1, .05, .3, depth: .2); }),
        ("Close to Cross, tired of King", w => { Narrative.Ties.Set(w, Cole, King, .1, -.05, .3, .45, depth: .4); Narrative.Ties.Set(w, Cole, Cross, .65, .65, .5, depth: .6); }),
        ("Afraid of King", w => Narrative.Ties.Set(w, Cole, King, .2, 0, .5, 0, .8)),
        ("Hungrier (recognition 1.0 and frustrated)", w => { var g = w.Characters[Cole].Goals[0]; g.Importance = 1; g.Frustration = .5; }),
        ("King has been backing Cole", w => { var e = new Engine(w); foreach (var v in new[] { Verb.Praise, Verb.Nominate, Verb.Help, Verb.Nominate }) { e.Perform(new Act(v, King, Cole)); e.EndWeek(); } }),
        ("King has been humiliating Cole", w => { var e = new Engine(w); foreach (var v in new[] { Verb.Insult, Verb.DenyOpportunity, Verb.Insult, Verb.Insult }) { e.Perform(new Act(v, King, Cole)); e.EndWeek(); } }),
        ("Humiliated, and close to Cross", w => { Narrative.Ties.Set(w, Cole, Cross, .65, .65, .5, depth: .6); var e = new Engine(w); foreach (var v in new[] { Verb.Insult, Verb.DenyOpportunity, Verb.Insult, Verb.Insult }) { e.Perform(new Act(v, King, Cole)); e.EndWeek(); } }),
    ];

    public static Report GiveOrder(Engine e) => e.Perform(new Act(Verb.Order, King, Cole) { Asks = Verb.Attack, AsksTarget = Cross }, segment: "order");

    public static void Three(string dir)
    {
        var o = new Out("Experiment 3: faction loyalty");
        o.P("King orders Cole to attack Cross. The order never changes.");
        o.Head("Circumstances", "Obey", "Talk him out of it", "Refuse", "Walk away", "Protect Cross", "Turn on King");
        var detail = new List<(string, World, Report)>();
        foreach (var (name, change) in LoyaltyCases)
        {
            var w = Create(); change(w); var e = new Engine(w); var r = GiveOrder(e); var a = r.Reactions[0];
            o.Row(name, Pct(a, Stance.Accept), Pct(a, Stance.Hedge), Pct(a, Stance.Decline), Pct(a, Stance.StepAway), Pct(a, Stance.ProtectTarget), Pct(a, Stance.TurnOnSpeaker));
            detail.Add((name, w, r));
        }
        o.Gap();
        foreach (var (name, w, r) in detail) { o.H3(name); o.P("Why " + r.Reactions[0].Recommended.Label.ToLowerInvariant() + ": " + Out.Reasons(r.Reactions[0].Recommended.Reasons, 7)); }

        o.H("What each answer means, and what Steele makes of it");
        foreach (var s in new[] { Stance.Accept, Stance.Hedge, Stance.Decline, Stance.StepAway, Stance.ProtectTarget, Stance.TurnOnSpeaker })
        {
            var e = new Engine(Create()); var asked = GiveOrder(e);
            o.H3("Cole: " + Phrase.Reply(s, Verb.Order).ToLowerInvariant());
            o.Event(e.W, e.Perform(new Act(Verb.Respond, Cole, King) { Stance = s, InResponseTo = asked.Event.Id }, Source.AuthorisedReaction, "order"), traces: false);
            if (s == Stance.Accept) o.Event(e.W, e.Perform(new Act(Verb.Attack, Cole, Cross) { InResponseTo = asked.Event.Id }, segment: "order"));
            o.Li("Cole is still in the Syndicate: " + (e.W.GroupsOf(Cole).Count > 0 ? "yes" : "no")); o.Gap();
        }
        o.Save(dir, "03-faction-loyalty.md");
    }

    // ── 4 ───────────────────────────────────────────────────────────────────

    public static World Three_(double loyalty = .5)
    {
        var w = new World();
        foreach (var (id, name) in new[] { ("a", "Avery"), ("b", "Blake"), ("c", "Casey") })
            C(w, id, name, 30, Alignment.Tweener, 60, [], [(Value.Loyalty, loyalty), (Value.FairPlay, .5), (Value.Protectiveness, .5)], [(GoalKind.CompetitiveSuccess, null), (GoalKind.Recognition, null)]);
        return w;
    }

    public static readonly (string Name, Func<Engine, Act> Set)[] AttackCases =
    [
        ("1. Established enemies", e => { Narrative.Ties.Set(e.W, "a", "b", -.5, -.6, .1, .6); Narrative.Ties.Set(e.W, "b", "a", -.5, -.6, .1, .6); return new Act(Verb.Attack, "a", "b"); }),
        ("2. Trusted partners", e => { Narrative.Ties.Of(e.W, "a", Role.Partner, "b"); return new Act(Verb.Attack, "a", "b"); }),
        ("3. Mentor attacks protégé", e => { Narrative.Ties.Of(e.W, "a", Role.Mentor, "b"); return new Act(Verb.Attack, "a", "b"); }),
        ("4. Blake was attacking Casey, Avery's friend", e => { Narrative.Ties.Of(e.W, "a", Role.Friend, "c"); e.Perform(new Act(Verb.Attack, "b", "c"), segment: "s"); return new Act(Verb.Attack, "a", "b"); }),
        ("5. Blake has not answered Avery's challenge", e => { e.Perform(new Act(Verb.Challenge, "a", "b")); e.EndWeek(); return new Act(Verb.Attack, "a", "b"); }),
        ("6. No relationship", _ => new Act(Verb.Attack, "a", "b")),
        ("7. Avery wrongly believes Blake betrayed them", e =>
        {
            Narrative.Ties.Of(e.W, "a", Role.Friend, "b"); Narrative.Ties.Of(e.W, "a", Role.Friend, "c");
            e.W.Facts[90] = new Fact { Id = 90, Kind = FactKind.Betrayed, Subject = "b", Object = "a", Text = "Blake sold Avery out", True = false, Damaging = .6 };
            e.Perform(new Act(Verb.Claim, "c", "a") { FactId = 90, Visibility = Visibility.Private }); return new Act(Verb.Attack, "a", "b");
        }),
    ];

    public static Report Attack(World w, Func<Engine, Act> set) { var e = new Engine(w); return e.Perform(set(e), segment: "s"); }

    public static void Four(string dir)
    {
        var o = new Out("Experiment 4: one attack, seven contexts");
        o.P("Avery attacks Blake. The two have identical, unremarkable personalities.");
        o.Head("Context", "What it means (everything known)", "What the audience can tell", "Significance", "Grievance it leaves Blake", "Blake's trust in Avery");
        var all = AttackCases.Select(c => { var w = Three_(); return (c.Name, w, r: Attack(w, c.Set)); }).ToList();
        string Say(IEnumerable<Reading> r) => string.Join(", ", r.Take(3).Select(x => $"{x.Kind} {x.Strength:0.00}"));
        foreach (var (name, w, r) in all)
            o.Row(name, Say(r.Event.Readings), Say(r.Crowd.Reads), r.Event.Significance, w.HeldBy("b").Where(g => g.Against == "a").Select(g => $"{g.Weight:0.00}").FirstOrDefault() ?? "none", w.TieIf("b", "a")?[Feeling.Trust] ?? 0);
        o.Gap();
        foreach (var (name, w, r) in all) { o.H(name); o.Event(w, r); }
        o.Save(dir, "04-one-attack-seven-contexts.md");
    }

    // ── 5 ───────────────────────────────────────────────────────────────────

    public static World Secrets()
    {
        var w = Three_();
        Narrative.Ties.Of(w, "b", Role.Friend, "c");
        w.Facts[90] = new Fact { Id = 90, Kind = FactKind.SecretDeal, Subject = "b", Object = null, Text = "Blake took money to lose the title match", True = true, Damaging = .7 };
        w.Facts[91] = new Fact { Id = 91, Kind = FactKind.Betrayed, Subject = "b", Object = "c", Text = "Blake cost Casey the contract", True = false, Damaging = .6 };
        w.Believe("a", 90, 1); w.Believe("b", 90, 1); w.Believe("a", 91, -1); w.Believe("b", 91, -1);
        return w;
    }

    public static void Five(string dir)
    {
        var o = new Out("Experiment 5: secrets, claims and knowledge");
        o.P("Avery knows something true about Blake (they took money to lose) and is willing to say something false (they cost Casey a contract). Casey is Blake's friend and knows neither.");
        void Minds(World w)
        {
            o.Head("Fact", "Really true", "Avery", "Blake", "Casey", "Audience");
            string M(string who, int f) => w.BeliefOf(who, f) is { } b ? b.KnowsContent ? b.Confidence.ToString("+0.00;-0.00;0.00") : "knows there is something" : "nothing";
            foreach (var f in w.Facts.Values) o.Row(f.Text, f.True ? "yes" : "no", M("a", f.Id), M("b", f.Id), M("c", f.Id), M(World.Audience, f.Id));
            o.Gap();
        }
        void Run(string title, bool showMinds, params Func<Engine, Act>[] acts)
        {
            var e = new Engine(Secrets()); o.H(title);
            foreach (var a in acts) { o.Event(e.W, e.Perform(a(e))); e.EndWeek(); }
            if (showMinds) Minds(e.W);
        }
        o.H("Before anything"); Minds(Secrets());
        Run("A private threat", true, _ => new Act(Verb.Threaten, "a", "b") { FactId = 90, Visibility = Visibility.Private });
        Run("A public hint", true, _ => new Act(Verb.Hint, "a", "b") { FactId = 90 });
        Run("A hint, then the revelation", true, _ => new Act(Verb.Hint, "a", "b") { FactId = 90 }, _ => new Act(Verb.Reveal, "a", "b") { FactId = 90 });
        Run("A lie Casey believes, then the evidence", true, _ => new Act(Verb.Claim, "a", "c") { FactId = 91 }, _ => new Act(Verb.Prove, "b", "c") { FactId = 91, Asserts = false });
        Run("The same lie, told by somebody Casey trusts", true, e => { Narrative.Ties.Of(e.W, "a", Role.Friend, "c"); return new Act(Verb.Claim, "a", "c") { FactId = 91 }; }, _ => new Act(Verb.Prove, "b", "c") { FactId = 91, Asserts = false });
        Run("A promise not to tell, kept to the word and then broken", true, _ => new Act(Verb.Promise, "a", "b") { Asks = Verb.Reveal, Never = true, FactId = 90, Visibility = Visibility.Private }, _ => new Act(Verb.Hint, "a", "b") { FactId = 90 }, _ => new Act(Verb.Reveal, "a", "b") { FactId = 90 });
        Run("The promise broken by an enemy Blake never believed", false, e => { Narrative.Ties.Set(e.W, "b", "a", -.6, -.6, 0, .7); return new Act(Verb.Promise, "a", "b") { Asks = Verb.Reveal, Never = true, FactId = 90, Visibility = Visibility.Private }; }, _ => new Act(Verb.Reveal, "a", "b") { FactId = 90 });
        Run("Aired backstage: the audience knows, Casey does not", true, _ => new Act(Verb.Reveal, "a", "b") { FactId = 90, Visibility = Visibility.AiredBackstage });
        o.Save(dir, "05-secrets-and-claims.md");
    }

    // ── 6 ───────────────────────────────────────────────────────────────────

    /// <summary>Two old partners, one of whom did something; then years of other people's business.</summary>
    public static (Engine E, int Event) LongAgo(Verb what, int weeks)
    {
        var w = Three_(); Narrative.Ties.Of(w, "a", Role.Partner, "b");
        var e = new Engine(w);
        int id = e.Perform(new Act(what, "a", "b")).Event.Id;
        for (int i = 0; i < weeks; i++)
        {
            e.EndWeek();
            string x = i % 2 == 0 ? "a" : "b";
            e.Perform(Match(new() { Winners = [i % 3 == 0 ? x : "c"], Losers = [i % 3 == 0 ? "c" : x], Closeness = .5 }), Source.Fixture);
        }
        return (e, id);
    }

    public static void Six(string dir)
    {
        var o = new Out("Experiment 6: historical continuity");
        o.P("Avery and Blake were partners. Avery attacks Blake, or only criticises them. Then nothing happens between them for a while.");
        o.Head("What happened", "Weeks later", "Still in the record", "Significance then", "Relevance now", "Grievance", "Blake on Avery", "Active questions about it");
        foreach (var v in new[] { Verb.Attack, Verb.Criticise })
            foreach (int weeks in new[] { 0, 8, 26, 52, 156, 520 })
            {
                var (e, id) = LongAgo(v, weeks); var ev = e.W.Events.GetValueOrDefault(id);
                o.Row(v, weeks, ev is null ? "let go" : "yes", ev?.Significance ?? 0, ev is null ? 0 : e.W.Relevance(ev), e.W.HeldBy("b").FirstOrDefault(g => g.Against == "a")?.Status.ToString() ?? "none", Phrase.Regard(e.W, "b", "a"), e.W.Questions.Count(q => q.Status == QuestionStatus.Open && q.Origin == id));
            }
        o.Gap();
        void After(string title, params Func<Engine, int, Act>[] acts)
        {
            var (e, id) = LongAgo(Verb.Attack, 156); o.H(title + ", three years on");
            foreach (var a in acts) o.Event(e.W, e.Perform(a(e, id)));
            o.Li($"Relevance of the original attack now: {(e.W.Events.TryGetValue(id, out var ev) ? e.W.Relevance(ev) : 0):0.00}"); o.Gap();
        }
        After("A reunion is offered", (_, _) => new Act(Verb.OfferAlliance, "a", "b"));
        After("An apology that names it", (_, id) => new Act(Verb.Apologise, "a", "b") { RefersTo = id }, (e, _) => new Act(Verb.Respond, "b", "a") { Stance = Stance.Accept, InResponseTo = e.W.Recent[^1] });
        After("Blake brings it up again", (_, id) => new Act(Verb.Accuse, "b", "a") { RefersTo = id });
        After("A match with it mentioned beforehand", (_, id) => new Act(Verb.Confront, "b", "a") { RefersTo = id }, (_, _) => Match(new() { Winners = ["b"], Losers = ["a"], Closeness = .9, Reception = .9 }));
        {
            o.H("For comparison: the same reunion after only an old criticism");
            var (e, _) = LongAgo(Verb.Criticise, 156); o.Event(e.W, e.Perform(new Act(Verb.OfferAlliance, "a", "b")), traces: false);
        }
        o.Save(dir, "06-historical-continuity.md");
    }
}
