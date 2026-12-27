using static Narrative.Acw;

namespace Narrative.Experiments;

/// <summary>The authored inputs from the brief. Shared by the runner and, later, the laboratory.</summary>
public static class Fixtures
{
    public sealed record Step(string Label, Func<Engine, Report> Do);

    static Act Match(MatchResult m) => new(Verb.Compete, m.Winners[0], m.Beaten ?? m.Losers[0]) { Match = m };

    /// <summary>Experiment 1. Each entry is one show.</summary>
    public static IEnumerable<(string Show, Step[] Steps, bool Premium)> Ordinary()
    {
        yield return ("Week 1", [new("World Championship eliminator", e => e.Perform(Match(new() { Winners = [Wolfe], Losers = [Cole, Cross, Steele], Beaten = Cole, Opportunity = .8, StoodOut = [Cross], Closeness = .7, Reception = .85 })))], false);
        yield return ("Week 2", [new("Tag match", e => e.Perform(Match(new() { Winners = [Steele, Cole], Losers = [Vega, Cross], Beaten = Vega, Finish = Finish.Mistake, StoodOut = [Cole, Cross], Closeness = .6, Reception = .7 })))], false);
        yield return ("Week 3", [new("King nominates Steele", e => e.Perform(new Act(Verb.Nominate, King, Steele) { About = National, Present = [Cole] }))], false);
        yield return ("Week 4", [
            new("Cross beats Cole", e => e.Perform(Match(new() { Winners = [Cross], Losers = [Cole], Closeness = .9, Reception = .7 }), segment: "w4")),
            new("Cross offers a handshake", e => e.Perform(new Act(Verb.OfferHandshake, Cross, Cole), segment: "w4")),
            new("Cole accepts (authorised)", e => e.Perform(new Act(Verb.Respond, Cole, Cross) { Stance = Stance.Accept, InResponseTo = e.W.Recent[^1] }, Source.AuthorisedReaction, "w4"))], false);
        yield return ("Aftershock", [
            new("King retains", e => e.Perform(Match(new() { Winners = [King], Losers = [Wolfe], Title = Acw.World_, Finish = Finish.Interference, Interferer = Steele, Closeness = .8, Reception = .7 }))),
            new("Steele wins the National Championship", e => e.Perform(Match(new() { Winners = [Steele], Losers = [Field(e)], Title = National, Closeness = .5, Reception = .6 }))),
            new("Mercer beats Cross", e => e.Perform(Match(new() { Winners = [Mercer], Losers = [Cross], Closeness = .9, StoodOut = [Cross], Reception = .8 }))),
            new("Saint beats Vega", e => e.Perform(Match(new() { Winners = [Saint], Losers = [Vega], Finish = Finish.Exploited, Closeness = .5, Reception = .5 })))], true);
    }

    /// <summary>The brief does not say who Steele beat, so the title match has a nobody in it.</summary>
    static string Field(Engine e)
    {
        const string id = "opponent";
        if (!e.W.Characters.ContainsKey(id)) C(e.W, id, "An unnamed opponent", 30, Alignment.Tweener, 60, [], [], []).Promotion = "elsewhere";
        return id;
    }

    public static World AfterAftershock()
    {
        var e = new Engine(Create());
        foreach (var (show, steps, premium) in Ordinary())
        {
            foreach (var s in steps) s.Do(e);
            e.EndShow(show, premium, [King, Wolfe, Steele, Mercer, Cross, Saint, Vega]);
            e.EndWeek();
        }
        return e.W;
    }
}
