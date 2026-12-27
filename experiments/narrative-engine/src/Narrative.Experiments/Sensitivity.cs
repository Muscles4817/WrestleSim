using static Narrative.Acw;

namespace Narrative.Experiments;

/// <summary>
/// Every number in the verb and goal tables is an estimate. This multiplies each by its own random
/// factor and asks which findings survive. What only holds at the chosen numbers was tuned, not found.
/// </summary>
public static class Sensitivity
{
    static readonly (string Label, Func<bool> Holds)[] Claims =
    [
        ("Hitting a partner is read as a betrayal, hitting an enemy is not", () => Hit(Role.Partner).Any(r => r is { Kind: ReadingKind.Betrayal, Strength: > .4 }) && !Hit(Role.Rival).Any(r => r.Kind == ReadingKind.Betrayal)),
        ("Betrayal is also the strongest reading of it, ahead of \"unexplained\"", () => Hit(Role.Partner)[0].Kind == ReadingKind.Betrayal),
        ("Cole refuses to attack Cross more often than he obeys", () => Order(_ => { }) is var r && Share(r, Stance.Accept) < Share(r, Stance.Decline)),
        ("Loyal to King and cool on Cross, he obeys more", () => Share(Order(w => { Ties.Set(w, Cole, King, .8, .6, .8, depth: .7); Ties.Set(w, Cole, Cross, .1, .05, .3, depth: .1); }), Stance.Accept) > Share(Order(_ => { }), Stance.Accept) + .1),
        ("Vega's most likely answer to Saint is not yes", () => Offer(_ => { }).Recommended.Act!.Stance != Stance.Accept),
        ("Let down by Mercer, Vega becomes much more open to Saint", () => Share(Offer(LetDown), Stance.Accept) > Share(Offer(_ => { }), Stance.Accept) + .1),
        ("After Aftershock, Wolfe and King are in the top three ideas", () => { var w = Fixtures.AfterAftershock(); return new Suggestions(w, new Engine(w)).For().Take(3).Any(s => s.Act.Actor == Wolfe && s.Act.Target == King || s.Act.Actor == King && (s.Act.Target == Wolfe || s.Act.AsksTarget == Wolfe)); }),
        ("The first idea is Wolfe challenging King", () => { var w = Fixtures.AfterAftershock(); return new Suggestions(w, new Engine(w)).For()[0].Act is { Actor: Wolfe, Target: King }; }),
        ("52 weeks of ordinary booking open no more than two grievances", () => { var a = new Autobooker(Create(), 4, creative: false); int n = 0; for (int i = 0; i < 52; i++) a.Week(); n = a.Log.Sum(r => r.Grievances.Count); return n <= 2; }),
        ("Nobody is betrayed in those 52 weeks", () => { var a = new Autobooker(Create(), 4, creative: false); for (int i = 0; i < 52; i++) a.Week(); return !a.Log.Any(r => r.Event.Readings.Any(x => x.Kind == ReadingKind.Betrayal && x.Strength > .3)); }),
    ];

    static double Share(Reaction r, Stance s) => r.Options.FirstOrDefault(o => o.Act?.Stance == s)?.Plausibility ?? 0;
    static void LetDown(World w) { var e = new Engine(w); for (int i = 0; i < 3; i++) { e.Perform(new Act(Verb.Abandon, Mercer, Vega)); e.EndWeek(); } }
    static Reaction Order(Action<World> set) { var w = Create(); set(w); return new Engine(w).Perform(new Act(Verb.Order, King, Cole) { Asks = Verb.Attack, AsksTarget = Cross }).Reactions[0]; }
    static Reaction Offer(Action<World> set) { var w = Fixtures.AfterAftershock(); set(w); return new Engine(w).Perform(new Act(Verb.OfferMentorship, Saint, Vega)).Reactions[0]; }
    static List<Reading> Hit(Role role) { var w = Create(); Ties.Of(w, Wolfe, role, Saint); return new Engine(w).Perform(new Act(Verb.Attack, Wolfe, Saint)).Event.Readings; }

    public static void Run(string dir)
    {
        const int Runs = 60;
        var tables = Vocabulary.Verbs.Values.SelectMany(v => new[] { v.Actor, v.Target }).Concat(Vocabulary.Needs.Values).Concat(Vocabulary.Expects.Values).ToList();
        var original = tables.Select(t => t.ToList()).ToList();
        var o = new Out("Sensitivity: do the findings depend on the exact numbers?");
        o.P($"Every number in the verb, goal and expectation tables ({original.Sum(t => t.Count)} of them) is multiplied by its own random factor, and the check is run again. {Runs} random tables at each size.");
        o.P("It does not vary the constants inside the rules, only the tables, so it says nothing about those.");
        o.Head("Finding", "As shipped", "Within 20 %", "Within 40 %", "Within 60 %");
        var hits = new int[Claims.Length, 3]; var plain = Claims.Select(c => c.Holds()).ToArray();
        for (int size = 0; size < 3; size++)
            for (int run = 0; run < Runs; run++)
            {
                var r = new Random(size * 1000 + run); double by = .2 * (size + 1);
                for (int t = 0; t < tables.Count; t++) foreach (var (k, v) in original[t]) tables[t][k] = v * (1 + by * (2 * r.NextDouble() - 1));
                for (int c = 0; c < Claims.Length; c++) if (Claims[c].Holds()) hits[c, size]++;
            }
        for (int t = 0; t < tables.Count; t++) foreach (var (k, v) in original[t]) tables[t][k] = v;
        for (int c = 0; c < Claims.Length; c++) o.Row(Claims[c].Label, plain[c] ? "holds" : "fails", $"{hits[c, 0] * 100 / Runs} %", $"{hits[c, 1] * 100 / Runs} %", $"{hits[c, 2] * 100 / Runs} %");
        o.Gap();
        o.Save(dir, "11-sensitivity.md");
    }
}
