using System.Text.Json;
using System.Text.Json.Serialization;

namespace Narrative;

/// <summary>
/// The world and the questions rules ask of it. Every lookup here is an index or is bounded;
/// nothing walks the history or compares every pair.
/// </summary>
[JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)] // keeps the ordinal ordering on load
public sealed class World
{
    public const string Audience = "@audience";

    public int Week { get; set; } = 1;
    public int NextId { get; set; } = 1;
    public SortedDictionary<string, Character> Characters { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, Group> Groups { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, Championship> Titles { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<int, StoryEvent> Events { get; set; } = [];
    public List<Grievance> Grievances { get; set; } = [];
    public List<Question> Questions { get; set; } = [];
    public SortedDictionary<int, Fact> Facts { get; set; } = [];
    public List<Agreement> Agreements { get; set; } = [];
    /// <summary>Mind → fact → what they make of it. The audience is one of the minds.</summary>
    public SortedDictionary<string, SortedDictionary<int, Belief>> Beliefs { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, Standpoint> Crowd { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Characters something has happened to lately: the only ones suggestions look at.</summary>
    public SortedDictionary<string, int> Stirred { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Events not yet old enough to be kept or let go, oldest first.</summary>
    public List<int> Recent { get; set; } = [];
    /// <summary>What has been suggested lately, so it is not suggested again. Key → week.</summary>
    public SortedDictionary<string, int> Suggested { get; set; } = new(StringComparer.Ordinal);
    /// <summary>How many ordinary events were let go of. The log does not grow with them.</summary>
    public int Forgotten { get; set; }

    [JsonIgnore] public Meter Meter { get; } = new();

    // Who has a tie to this person. Derived, so never saved.
    readonly Dictionary<string, SortedSet<string>> _regardedBy = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<Group>> _groupsOf = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<Grievance>> _heldBy = new(StringComparer.Ordinal);

    readonly Dictionary<string, List<Question>> _askedOf = new(StringComparer.Ordinal);

    /// <summary>Questions that involve this person, open or lately closed.</summary>
    public IReadOnlyList<Question> QuestionsOn(string id) => _askedOf.TryGetValue(id, out var q) ? q : [];
    public void AddQuestion(Question q) { Questions.Add(q); IndexQuestion(q); }
    void IndexQuestion(Question q) { foreach (var x in new[] { q.Who, q.About, q.Other }.OfType<string>().Distinct()) Index(_askedOf, x).Add(q); }

    // ── Building ────────────────────────────────────────────────────────────

    public Character Add(Character c)
    {
        Characters[c.Id] = c;
        c.Week = Week;
        return c;
    }

    public Group Add(Group g) { Groups[g.Id] = g; Reindex(); return g; }

    public void Reindex()
    {
        _regardedBy.Clear(); _groupsOf.Clear(); _heldBy.Clear(); _askedOf.Clear();
        foreach (var c in Characters.Values)
            foreach (var to in c.Ties.Keys) Regard(c.Id, to);
        foreach (var g in Groups.Values)
            foreach (var m in g.Members) Index(_groupsOf, m).Add(g);
        foreach (var g in Grievances) Index(_heldBy, g.Holder).Add(g);
        foreach (var q in Questions) IndexQuestion(q);
    }

    static List<T> Index<T>(Dictionary<string, List<T>> d, string k) => d.TryGetValue(k, out var l) ? l : d[k] = [];

    void Regard(string from, string to)
    {
        if (!_regardedBy.TryGetValue(to, out var s)) _regardedBy[to] = s = new(StringComparer.Ordinal);
        s.Add(from);
    }

    public Tie Tie(string from, string to)
    {
        var c = Characters[from];
        if (!c.Ties.TryGetValue(to, out var tie))
        {
            c.Ties[to] = tie = new Tie { Week = Week };
            Regard(from, to);
        }
        return Age(tie);
    }

    /// <summary>The tie if there is one, brought up to date. Never creates one.</summary>
    public Tie? TieIf(string from, string to)
    {
        Meter.Ties++;
        return Characters.TryGetValue(from, out var c) && c.Ties.TryGetValue(to, out var tie) ? Age(tie) : null;
    }

    static readonly Tie Blank = new();
    public Tie Regard0(string from, string to) => TieIf(from, to) ?? Blank;

    /// <summary>Half of what an ordinary event did to a feeling is gone in this many weeks.</summary>
    public const double FeelingHalfLife = 20;
    public const double StrainHalfLife = 10;

    // Time passes only for what is looked at. Nothing sweeps the world once a week.
    Tie Age(Tie t)
    {
        int gone = Week - t.Week;
        if (gone <= 0) return t;
        double keep = Math.Pow(0.5, gone / FeelingHalfLife);
        for (int i = 0; i < t.Now.Length; i++) t.Now[i] = t.Settled[i] + (t.Now[i] - t.Settled[i]) * keep;
        t.Strain *= Math.Pow(0.5, gone / StrainHalfLife);
        if (t.Strain < .03) { t.Strain = 0; t.StrainFrom.Clear(); }
        t.Week = Week;
        return t;
    }

    public Character AgeGoals(Character c)
    {
        int gone = Week - c.Week;
        if (gone <= 0) return c;
        double keep = Math.Pow(0.5, gone / 10.0);
        foreach (var g in c.Goals) { g.Frustration *= keep; g.Progress *= Math.Pow(0.5, gone / 26.0); }
        c.Week = Week;
        return c;
    }

    // ── Roles ───────────────────────────────────────────────────────────────

    public IReadOnlyList<Group> GroupsOf(string id) => _groupsOf.TryGetValue(id, out var g) ? g : [];

    /// <summary>What <paramref name="a"/> is to <paramref name="b"/>. Leadership is read from the group, not stored twice.</summary>
    public IEnumerable<Role> Roles(string a, string b)
    {
        if (TieIf(a, b) is { } tie) foreach (var r in tie.Roles) yield return r;
        foreach (var g in GroupsOf(a))
            if (g.Members.Contains(b))
                yield return g.Leader == a ? Role.Leader : g.Leader == b ? Role.Subordinate : Role.Stablemate;
    }

    public void Bind(string a, Role role, string b)
    {
        Tie(a, b).Roles.Add(role);
        Tie(b, a).Roles.Add(Vocabulary.Opposite(role));
    }

    public void Unbind(string a, Role role, string b)
    {
        if (Tie(a, b).Roles.Remove(role)) Tie(a, b).FormerRoles.Add(role);
        if (Tie(b, a).Roles.Remove(Vocabulary.Opposite(role))) Tie(b, a).FormerRoles.Add(Vocabulary.Opposite(role));
    }

    public string? Holding(string id, Role role)
    {
        // Who is my mentor: walk my own few ties, not the world.
        if (!Characters.TryGetValue(id, out var c)) return null;
        foreach (var (to, tie) in c.Ties) if (tie.Roles.Contains(Vocabulary.Opposite(role))) return to;
        return null;
    }

    public void Join(Group g, string who) { if (!g.Members.Contains(who)) { g.Members.Add(who); Index(_groupsOf, who).Add(g); } }
    public void Leave(Group g, string who)
    {
        g.Members.Remove(who);
        Index(_groupsOf, who).Remove(g);
        if (g.Leader == who) g.Leader = null;
    }

    // ── Regard ──────────────────────────────────────────────────────────────

    /// <summary>−1 to 1: how much somebody minds what happens to somebody else.</summary>
    public double Care(string me, string them)
    {
        if (me == them) return 1;
        var t = TieIf(me, them);
        double care = t is null ? 0 : t[Feeling.Affection] * .75 + t[Feeling.Trust] * .15 - t[Feeling.Resentment] * .75;
        foreach (var r in Roles(them, me))
            care += r switch { Role.Family => .25, Role.Protege => .2, Role.Partner => .15, Role.Mentor => .1, Role.Romantic => .25, _ => 0 };
        if (Characters.TryGetValue(me, out var c) && c.Goals.Any(g => g.Status == GoalStatus.Active && g.Kind == GoalKind.Protect && g.About == them)) care += .3;
        return Math.Clamp(care, -1, 1);
    }

    /// <summary>0–1: how much is broken if they break faith. What separates a betrayal from an attack.</summary>
    public double Bond(string me, string them)
    {
        var t = Regard0(me, them);
        double family = Roles(them, me).Any(r => r is Role.Family or Role.Romantic) ? .2 : 0;
        return Math.Clamp(.45 * t[Feeling.Trust] + .45 * t[Feeling.Affection] + .2 * t.Depth + family - .4 * t[Feeling.Resentment], 0, 1);
    }

    /// <summary>What <paramref name="me"/> is entitled to expect of <paramref name="them"/> about this stake, 0–1.</summary>
    public double Expects(string me, string them, Stake stake)
    {
        double most = 0;
        foreach (var r in Roles(them, me))
            if (Vocabulary.Expects.TryGetValue(r, out var e) && e.TryGetValue(stake, out var v)) most = Math.Max(most, v);
        // Trust is itself an expectation. Two people can be close without a word for it.
        if (stake is Stake.Body or Stake.Esteem or Stake.Support or Stake.Bond && TieIf(me, them) is { } t)
            most = Math.Max(most, .5 * Math.Max(0, t[Feeling.Trust]) + .5 * Math.Max(0, t[Feeling.Affection]));
        return most;
    }

    /// <summary>How hostile it already was, 0–1. Between enemies an attack is not news.</summary>
    public double Enmity(string me, string them)
    {
        var t = Regard0(me, them);
        double e = Math.Max(t[Feeling.Resentment], Math.Max(0, -t[Feeling.Affection]));
        if (Roles(them, me).Contains(Role.Rival)) e = Math.Max(e, .4);
        foreach (var g in HeldBy(me)) if (g.Against == them && g.Status == GrievanceStatus.Open) e = Math.Max(e, .4 + .5 * g.Weight);
        return Math.Clamp(e, 0, 1);
    }

    /// <summary>The bargain somebody would be carrying out by doing this, if there is one.</summary>
    public Agreement? Owes(Act a) => Agreements.FirstOrDefault(g => g.Bound == a.Actor && g.Duty == Duty.DoIt && g.Verb == a.Verb && g.Status is AgreementStatus.Due or AgreementStatus.Standing && (g.Target is null || g.Target == a.Target));

    public IEnumerable<string> RegardedBy(string id) => _regardedBy.TryGetValue(id, out var s) ? s : [];

    // ── Knowledge ───────────────────────────────────────────────────────────

    public bool Knows(string who, StoryEvent e) =>
        who == Audience ? e.Act.Visibility != Visibility.Private
        : e.Act.Visibility == Visibility.Public || WasThere(who, e);

    static bool WasThere(string who, StoryEvent e) =>
        e.Act.Actor == who || e.Act.Target == who || e.Act.Present.Contains(who)
        || e.Act.Match?.Winners.Contains(who) == true || e.Act.Match?.Losers.Contains(who) == true;

    public Belief? BeliefOf(string who, int fact) =>
        Beliefs.TryGetValue(who, out var b) && b.TryGetValue(fact, out var v) ? v : null;

    public Belief Believe(string who, int fact, double confidence, int? toldIn = null, bool content = true)
    {
        if (!Beliefs.TryGetValue(who, out var b)) Beliefs[who] = b = [];
        if (!b.TryGetValue(fact, out var v)) b[fact] = v = new Belief();
        v.Confidence = Math.Clamp(confidence, -1, 1);
        v.KnowsContent = content;
        v.ToldIn = toldIn ?? v.ToldIn;
        return v;
    }

    // ── Memory ──────────────────────────────────────────────────────────────

    /// <summary>
    /// How much an event matters now, 0–1. Significance is what it was; this is what is left.
    /// Defining events keep a floor and never vanish. Ordinary ones go to nothing. Bringing one
    /// up again restarts its clock.
    /// </summary>
    public double Relevance(StoryEvent e)
    {
        double since = Math.Max(0, Week - Math.Max(e.Week, e.EvokedWeek));
        double floor = Math.Clamp((e.Significance - .5) * .9, 0, .4);
        double half = 6 + 30 * e.Significance;
        return e.Significance * (floor + (1 - floor) * Math.Pow(.5, since / half));
    }

    public IReadOnlyList<Grievance> HeldBy(string who) => _heldBy.TryGetValue(who, out var g) ? g : [];
    public void AddGrievance(Grievance g) { Grievances.Add(g); Index(_heldBy, g.Holder).Add(g); }

    /// <summary>What is left between two people that one of them would hold against the other, 0–1.</summary>
    public (double Weight, int? Event) Wariness(string me, string them)
    {
        var t = TieIf(me, them);
        double worst = 0; int? which = null;
        if (t is not null)
            foreach (int id in t.Moments)
            {
                Meter.Events++;
                if (Events.TryGetValue(id, out var e) && e.Act.Actor == them && e.Wronged == me && Relevance(e) is var r && r > worst)
                    (worst, which) = (r, id);
            }
        foreach (var g in HeldBy(me))
            if (g.Against == them && g.Status == GrievanceStatus.Open && g.Weight * .8 > worst)
                (worst, which) = (g.Weight * .8, g.Events.Count > 0 ? g.Events[^1] : null);
        double resentment = t?[Feeling.Resentment] ?? 0;
        return resentment * .8 > worst ? (resentment * .8, which) : (worst, which);
    }

    /// <summary>Whether somebody has just now laid hands on a person <paramref name="me"/> cares about.</summary>
    public StoryEvent? JustHurt(string by, string me)
    {
        for (int i = Recent.Count - 1; i >= 0 && i > Recent.Count - 10; i--)
        {
            Meter.Events++;
            if (!Events.TryGetValue(Recent[i], out var e) || e.Week != Week) return null;
            if (e.Act.Actor == by && e.Act.Target is { } x && x != me && Characters.ContainsKey(x) && Vocabulary.Verbs[e.Act.Verb].Target.GetValueOrDefault(Stake.Body) < 0 && Knows(me, e) && Care(me, x) > .2) return e;
        }
        return null;
    }

    public bool Available(string who) =>
        Characters.TryGetValue(who, out var c) && !c.Retired && !(c.UnavailableUntil > Week);

    public string Name(string? id) =>
        id is null ? "" : Characters.TryGetValue(id, out var c) ? c.Name
        : Groups.TryGetValue(id, out var g) ? "the " + g.Name
        : Titles.TryGetValue(id, out var t) ? "the " + t.Name : id;

    public string Last(string? id) => id is not null && Characters.TryGetValue(id, out var c) ? c.Name.Split(' ')[^1] : Name(id);

    // ── Snapshots ───────────────────────────────────────────────────────────

    static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Converters = { new JsonStringEnumConverter() } };

    public string Save() => JsonSerializer.Serialize(this, Json);

    public static World Load(string json)
    {
        var w = JsonSerializer.Deserialize<World>(json, Json)!;
        w.Reindex();
        return w;
    }

    public World Clone() => Load(Save());
}

/// <summary>Counts work done, for the performance report. No rule reads it.</summary>
public sealed class Meter
{
    public long Ties, Events, Candidates, Evaluations;
    public void Reset() => Ties = Events = Candidates = Evaluations = 0;
}
