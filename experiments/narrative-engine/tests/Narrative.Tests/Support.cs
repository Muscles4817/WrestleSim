global using Narrative;
global using Narrative.Experiments;

namespace Narrative.Tests;

/// <summary>Two or three people with nothing between them, so a test can add exactly one thing.</summary>
static class Small
{
    public const string A = "a", B = "b", C = "c", D = "d";

    public static Engine World(Action<World>? set = null)
    {
        var w = new World();
        foreach (var (id, name) in new[] { (A, "Avery"), (B, "Blake"), (C, "Casey"), (D, "Drew") })
            w.Add(new Character { Id = id, Name = name, Age = 30, Alignment = Alignment.Tweener, Standing = 60, Personality = Enum.GetValues<Trait>().ToDictionary(t => t, _ => .5), Values = Enum.GetValues<Value>().ToDictionary(t => t, _ => .4), Goals = [new Goal { Kind = GoalKind.CompetitiveSuccess, Importance = .7 }] });
        set?.Invoke(w);
        return new Engine(w);
    }

    public static Act Match(string win, string lose, Finish f = Finish.Clean, string? by = null) =>
        new(Verb.Compete, win, lose) { Match = new() { Winners = [win], Losers = [lose], Finish = f, Interferer = by } };

    public static double Chance(this Reaction r, Stance s) => r.Options.FirstOrDefault(o => o.Act?.Stance == s)?.Plausibility ?? 0;
    public static double Reads(this Report r, ReadingKind k) => r.Event.Readings.Where(x => x.Kind == k).Select(x => x.Strength).DefaultIfEmpty(0).Max();
    public static IEnumerable<Grievance> Open(this World w, string who) => w.HeldBy(who).Where(g => g.Status == GrievanceStatus.Open);
}

/// <summary>Random acts in random worlds, for the rules that must hold whatever is booked.</summary>
static class Anything
{
    static readonly Verb[] Verbs = Enum.GetValues<Verb>().Where(v => v is not Verb.Retire).ToArray();

    public static Act Next(World w, Random r)
    {
        var ids = w.Characters.Keys.ToList();
        string a = ids[r.Next(ids.Count)], b; do b = ids[r.Next(ids.Count)]; while (b == a);
        string c; do c = ids[r.Next(ids.Count)]; while (c == a || c == b);
        var asked = w.Recent.Select(i => w.Events.GetValueOrDefault(i)).LastOrDefault(e => e is not null && e.Act.Target is { } t && w.Characters.ContainsKey(t) && Vocabulary.AnswersTo(e.Act).Length > 0);
        var v = Verbs[r.Next(Verbs.Length)];
        var seen = (Visibility)r.Next(3);
        if (v == Verb.Compete) return Small.Match(a, b, (Finish)r.Next(5), c) with { Visibility = Visibility.Public };
        if (v == Verb.Respond && asked is not null) { var s = Vocabulary.AnswersTo(asked.Act); return new Act(v, asked.Act.Target!, asked.Act.Actor) { InResponseTo = asked.Id, Stance = s[r.Next(s.Length)], Visibility = seen }; }
        return new Act(v, a, b) { Visibility = seen, About = v is Verb.Protect or Verb.Defend ? c : null, Asks = v is Verb.Order or Verb.Promise ? Verb.Attack : null, AsksTarget = v is Verb.Order or Verb.Promise ? c : null, Never = r.Next(2) == 0,
            FactId = w.Facts.Count > 0 && v is Verb.Claim or Verb.Accuse or Verb.Reveal or Verb.Hint ? w.Facts.Keys.First() : null, Asserts = r.Next(2) == 0 };
    }

    public static IEnumerable<object[]> Seeds(int n) => Enumerable.Range(1, n).Select(i => new object[] { i });
}
