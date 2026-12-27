namespace Narrative;

/// <summary>
/// Atlantic Championship Wrestling as the brief describes it, translated by a fixed key so the
/// translation can be argued with (docs/03-domain-model.md):
///
///   a personality word it names, or its plain opposite → 0.8 (0.9 when named twice) or 0.2
///   a value it names → 0.8; a value it does not → 0.35
///   its first, second and third goals → importance 0.85, 0.7, 0.55
///   main event 85, upper midcard 70, midcard 55, lower midcard 40
///
/// Nothing is added: no grievance, no secret and no tie that the brief does not state.
/// </summary>
public static class Acw
{
    public const string King = "king", Mercer = "mercer", Cross = "cross", Cole = "cole", Steele = "steele", Wolfe = "wolfe", Vega = "vega", Saint = "saint";
    public const string World_ = "world", National = "national", Syndicate = "syndicate";

    public static World Create()
    {
        var w = new World();
        C(w, King, "Marcus King", 36, Alignment.Heel, 88, [(Trait.Pride, .8), (Trait.Impulsiveness, .2), (Trait.Guile, .8), (Trait.Trustfulness, .3)],
            [(Value.Authority, .8), (Value.Loyalty, .5), (Value.FairPlay, .2), (Value.Winning, .6)], [(GoalKind.KeepTitle, World_), (GoalKind.HoldAuthority, Syndicate), (GoalKind.Legacy, null)]);
        C(w, Mercer, "Daniel Mercer", 42, Alignment.Face, 82, [(Trait.Empathy, .8), (Trait.Guile, .2), (Trait.Impulsiveness, .3)],
            [(Value.FairPlay, .9), (Value.Loyalty, .8), (Value.Protectiveness, .8)], [(GoalKind.CompetitiveSuccess, null), (GoalKind.GuideOthers, null), (GoalKind.Legacy, null)]);
        C(w, Cross, "Nathan Cross", 26, Alignment.Face, 70, [(Trait.Guile, .2), (Trait.Empathy, .6)],
            [(Value.FairPlay, .8), (Value.Independence, .8)], [(GoalKind.WinTitle, null), (GoalKind.Independence, null)]);
        C(w, Cole, "Ethan Cole", 25, Alignment.Heel, 55, [(Trait.Pride, .8), (Trait.Impulsiveness, .8), (Trait.Trustfulness, .4)],
            [(Value.Loyalty, .5), (Value.Independence, .6)], [(GoalKind.Recognition, null), (GoalKind.Independence, null)]);
        C(w, Steele, "Adrian Steele", 32, Alignment.Heel, 70, [(Trait.Impulsiveness, .2), (Trait.Pride, .5)],
            [(Value.Winning, .7), (Value.Loyalty, .6), (Value.FairPlay, .3)], [(GoalKind.WinTitle, null), (GoalKind.KeepAlliances, null)]);
        C(w, Wolfe, "Gabriel Wolfe", 34, Alignment.Tweener, 85, [(Trait.Pride, .9), (Trait.Trustfulness, .2), (Trait.Empathy, .3)],
            [(Value.Independence, .9), (Value.FairPlay, .6)], [(GoalKind.DefeatElite, null), (GoalKind.Recognition, null)]);
        C(w, Vega, "Leo Vega", 23, Alignment.Face, 40, [(Trait.Trustfulness, .8), (Trait.Impulsiveness, .8), (Trait.Guile, .2), (Trait.Empathy, .7)],
            [(Value.Loyalty, .8), (Value.FairPlay, .8)], [(GoalKind.Acceptance, null), (GoalKind.Recognition, null), (GoalKind.CompetitiveSuccess, null)]);
        C(w, Saint, "Victor Saint", 30, Alignment.Heel, 55, [(Trait.Guile, .9), (Trait.Empathy, .2), (Trait.Impulsiveness, .3)],
            [(Value.Independence, .8), (Value.Winning, .7), (Value.FairPlay, .1), (Value.Loyalty, .2)], [(GoalKind.Influence, null), (GoalKind.CompetitiveSuccess, null)]);

        w.Titles[World_] = new Championship { Id = World_, Name = "World Championship", Holder = King, Prestige = 1 };
        w.Titles[National] = new Championship { Id = National, Name = "National Championship", Prestige = .6 };
        w.Add(new Group { Id = Syndicate, Name = "Syndicate", Leader = King, Members = [King, Steele, Cole] });

        foreach (var x in new[] { Steele, Cole }) { Ties.Set(w, x, King, .4, .15, .5, depth: .4); Ties.Set(w, King, x, .35, .15, .3, depth: .4); }
        Ties.Of(w, Steele, Role.Ally, Cole);
        Ties.Of(w, Mercer, Role.Mentor, Cross);
        Ties.Of(w, Mercer, Role.Mentor, Vega);
        Ties.Set(w, Cross, Cole, .4, .35, .45, depth: .5); Ties.Set(w, Cole, Cross, .4, .35, .45, depth: .5);
        w.Tie(Cross, Cole).FormerRoles.Add(Role.Partner); w.Tie(Cole, Cross).FormerRoles.Add(Role.Partner);
        Ties.Set(w, Wolfe, King, 0, 0, .55, depth: .2);
        foreach (var x in w.Characters.Keys) w.Stirred[x] = 1;
        return w;
    }

    public static Character C(World w, string id, string name, int age, Alignment al, double standing, (Trait, double)[] traits, (Value, double)[] values, (GoalKind, string?)[] goals)
    {
        double[] importance = [.85, .7, .55];
        return w.Add(new Character
        {
            Id = id, Name = name, Age = age, Alignment = al, Standing = standing,
            Personality = Enum.GetValues<Trait>().ToDictionary(t => t, t => traits.Where(x => x.Item1 == t).Select(x => x.Item2).DefaultIfEmpty(.5).First()),
            Values = Enum.GetValues<Value>().ToDictionary(t => t, t => values.Where(x => x.Item1 == t).Select(x => x.Item2).DefaultIfEmpty(.35).First()),
            Goals = goals.Select((g, i) => new Goal { Kind = g.Item1, About = g.Item2, Importance = importance[Math.Min(i, 2)] }).ToList()
        });
    }
}

/// <summary>What a role usually feels like, for building starting worlds. Not read by any rule.</summary>
public static class Ties
{
    public static void Set(World w, string from, string to, double trust = 0, double affection = 0, double respect = 0, double resentment = 0, double fear = 0, double depth = .4)
    {
        var t = w.Tie(from, to);
        t.Now = [trust, affection, respect, resentment, fear];
        t.Settled = [.. t.Now];
        t.Depth = depth;
    }

    public static void Of(World w, string a, Role role, string b)
    {
        var (x, y) = role switch
        {
            Role.Mentor => ((.6, .55, .35, .6), (.7, .5, .7, .6)),
            Role.Partner => ((.65, .5, .5, .5), (.65, .5, .5, .5)),
            Role.Friend => ((.6, .6, .4, .5), (.6, .6, .4, .5)),
            Role.Family => ((.7, .75, .4, .9), (.7, .75, .4, .9)),
            Role.Ally => ((.45, .25, .4, .35), (.45, .25, .4, .35)),
            Role.Rival => ((-.2, -.2, .3, .4), (-.2, -.2, .3, .4)),
            _ => ((.4, .15, .4, .4), (.4, .15, .4, .4))
        };
        Set(w, a, b, x.Item1, x.Item2, x.Item3, depth: x.Item4);
        Set(w, b, a, y.Item1, y.Item2, y.Item3, depth: y.Item4);
        w.Bind(a, role, b);
    }
}
