using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.Segment;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// Session-level store of every feud the booker has going.
    /// This is the connector between segments and matches: segments deposit heat and
    /// history tags here, and the match booker reads the resulting feud back out.
    /// </summary>
    public class FeudBook
    {
        private readonly Dictionary<string, Feud> _feuds = new();

        // The stories that put each pair of people on opposite sides, in the order they were
        // opened, under both orderings of the pair. A feud's camps are fixed when it is
        // created, so this never goes out of date. It is here because `Find` used to walk every
        // feud in the book for any pair that had not met, and a promotion planning ahead asks
        // about hundreds of such pairs a week against a book that only grows.
        private readonly Dictionary<(Wrestler, Wrestler), List<Feud>> _opposing = new();

        /// <summary>Every feud that has accumulated any heat at all, hottest first.</summary>
        public IReadOnlyList<Feud> All =>
            _feuds.Values
                  .Where(f => f.Intensity > FeudIntensity.None)
                  .OrderByDescending(f => f.Heat)
                  .ToList();

        /// <summary>
        /// Every feud on the books, dormant ones included. `All` hides feuds that have not
        /// reached Cold, but a dormant pair can still carry a match count and history tags,
        /// and a save has to keep those.
        /// </summary>
        public IReadOnlyList<Feud> AllIncludingDormant =>
            _feuds.Values.OrderByDescending(f => f.Heat).ToList();

        /// <summary>Feuds involving a specific wrestler, hottest first.</summary>
        public IReadOnlyList<Feud> For(Wrestler w) =>
            All.Where(f => f.Involves(w)).ToList();

        /// <summary>
        /// The live story that puts these two on opposite sides, or null if there is none.
        ///
        /// A key lookup is not enough once a feud can have three camps: Rock, Triple H and
        /// Foley in a triangle is one story keyed on all three, and asking for "Rock vs
        /// Foley" has to find it. So this looks up the dedicated pairing first — a direct
        /// rivalry beats being incidentally in the same larger story — and otherwise takes
        /// the hottest story that has them opposed.
        /// </summary>
        public Feud? Find(Wrestler a, Wrestler b)
        {

            // `_feuds.Values`, not `All`: `All` hides feuds below Cold, and the key lookup
            // this scan replaces did not. Searching the live ones only would have made
            // `Find` blind to a dormant triangle while still finding a dormant pairing —
            // the same question answered two different ways depending on how the story was
            // shaped, which is not a distinction anything meant to draw.
            if (!_opposing.TryGetValue((a, b), out var theirs)) return null;

            // Their own rivalry first, found here rather than by building its key: the key is
            // a sorted, joined string, and this is asked far too often to build one each time.
            foreach (var f in theirs)
                if (f.Camps.Count == 2 && f.Camps[0].Count == 1 && f.Camps[1].Count == 1) return f;

            // Otherwise the most intense, then the hottest; the earliest opened on a tie.
            Feud? best = null;
            foreach (var f in theirs)
                if (best is null || f.Intensity > best.Intensity
                    || (f.Intensity == best.Intensity && f.Heat > best.Heat))
                    best = f;
            return best;
        }

        /// <summary>
        /// Every live story among these people that has at least two of them opposed.
        ///
        /// This is what a multi-man match needs and a two-side match never did: with three
        /// in the ring the match's headline rivalry is not the only one present, and the
        /// story that decides the finish is often between two people who are both losing to
        /// the third.
        /// </summary>
        /// <remarks>
        /// Live stories only — this asks what is *going on* between these people, and a
        /// dormant feud is by definition not going on. <see cref="Find"/> deliberately
        /// differs: it answers "do these two have history", which a cold feud still is.
        /// </remarks>
        public IReadOnlyList<Feud> Among(IReadOnlyList<Wrestler> people) =>
            All.Where(f => people.Any(a => people.Any(b => !ReferenceEquals(a, b) && f.Opposes(a, b))))
               .OrderByDescending(f => f.Intensity)
               .ThenByDescending(f => f.Heat)
               .ToList();

        /// <summary>The rivalry between these two sides, if it has been booked before.</summary>
        public Feud? Find(IReadOnlyList<Wrestler> sideA, IReadOnlyList<Wrestler> sideB) =>
            _feuds.TryGetValue(Key(sideA, sideB), out var feud) ? feud : null;

        /// <summary>
        /// Returns the feud between two wrestlers, creating a dormant one if it doesn't exist.
        /// A newly created feud starts at None intensity with zero heat.
        /// </summary>
        public Feud GetOrCreate(Wrestler a, Wrestler b) => GetOrCreate([a], [b]);

        /// <summary>The rivalry between these two sides, created if it is new.</summary>
        public Feud GetOrCreate(IReadOnlyList<Wrestler> sideA, IReadOnlyList<Wrestler> sideB) =>
            GetOrCreate([sideA, sideB]);

        /// <summary>
        /// The story between these camps, created if it is new. Two camps is a rivalry;
        /// three or more is a triangle or a faction war, which is one story and not several.
        /// </summary>
        public Feud GetOrCreate(IReadOnlyList<IReadOnlyList<Wrestler>> camps)
        {
            if (camps.Count < 2)
                throw new ArgumentException("A feud needs at least two camps.", nameof(camps));

            string key = Key(camps);
            if (_feuds.TryGetValue(key, out var existing)) return existing;

            var feud = new Feud
            {
                // Stable ordering so the same set of camps always maps to the same feud
                // whichever way round it is booked.
                Camps     = Ordered(camps).Select(c => c.ToList()).ToList(),
                Intensity = FeudIntensity.None,
                Book      = this
            };
            _feuds[key] = feud;
            for (int i = 0; i < feud.Camps.Count; i++)
                for (int j = 0; j < feud.Camps.Count; j++)
                    if (i != j)
                        foreach (var a in feud.Camps[i])
                            foreach (var b in feud.Camps[j])
                            {
                                if (!_opposing.TryGetValue((a, b), out var list)) _opposing[(a, b)] = list = [];
                                if (!list.Contains(feud)) list.Add(feud);
                            }
            return feud;
        }

        private static IReadOnlyList<IReadOnlyList<Wrestler>> Ordered(
            IReadOnlyList<IReadOnlyList<Wrestler>> camps) =>
            camps.OrderBy(CampName, StringComparer.Ordinal).ToList();

        private static string CampName(IReadOnlyList<Wrestler> camp) =>
            string.Join("+", camp.Select(w => w.RealName).OrderBy(n => n, StringComparer.Ordinal));

        /// <summary>
        /// Deposits heat and history tags from a booked segment or match.
        /// Returns the affected feud so the caller can report what changed.
        /// </summary>
        public FeudUpdate Record(Wrestler a, Wrestler b, double heat,
            IEnumerable<FeudHistoryTag>? tags = null, DateOnly? date = null) =>
            Record([a], [b], heat, tags, date);

        /// <summary>Deposits heat into the rivalry between two sides.</summary>
        public FeudUpdate Record(
            IReadOnlyList<Wrestler> sideA, IReadOnlyList<Wrestler> sideB,
            double heat, IEnumerable<FeudHistoryTag>? tags = null, DateOnly? date = null)
        {
            var feud = GetOrCreate(sideA, sideB);
            var before = feud.Intensity;

            // Advance *before* AddHeat, because AddHeat's reopen rule asks how long ago
            // this feud was settled and needs today's date to answer.
            //
            // Anything on screen between these two restarts the decay clock, whether or not
            // it added heat — a beatdown on a feud already at Nuclear adds nothing to the
            // number and is still the story being told this week.
            feud.Advance(date);
            feud.AddHeat(heat);

            var newTags = new List<FeudHistoryTag>();
            foreach (var tag in tags ?? Enumerable.Empty<FeudHistoryTag>())
                if (feud.AddTag(tag)) newTags.Add(tag);

            return new FeudUpdate
            {
                Feud          = feud,
                HeatAdded     = heat,
                HeatAfter     = feud.Heat,
                LevelAfter    = feud.Intensity,
                Escalated     = feud.Intensity > before,
                PreviousLevel = before,
                NewTags       = newTags
            };
        }

        /// <summary>
        /// Applies a segment's outcome to every pair of participants in it. A two-hander
        /// builds one feud; a faction beatdown builds one per attacker/victim pairing.
        /// </summary>
        public IReadOnlyList<FeudUpdate> RecordSegment(
            IReadOnlyList<Wrestler> participants, double heat,
            IEnumerable<FeudHistoryTag>? tags = null, DateOnly? date = null)
        {
            var updates = new List<FeudUpdate>();
            if (participants.Count < 2 || heat <= 0) return updates;

            var tagList = tags?.ToList() ?? new List<FeudHistoryTag>();

            // Split the heat across the pairings so a six-man doesn't generate triple heat.
            var pairs = new List<(Wrestler, Wrestler)>();
            for (int i = 0; i < participants.Count; i++)
                for (int j = i + 1; j < participants.Count; j++)
                    pairs.Add((participants[i], participants[j]));

            double perPair = heat / pairs.Count;
            foreach (var (x, y) in pairs)
                updates.Add(Record(x, y, perPair, tagList, date));

            return updates;
        }

        // ── Rivalries (docs/rivalries.md) ────────────────────────────────────

        /// <summary>
        /// Decides who clicks with whom in this game (<see cref="Rivalries.Chemistry"/>), so a
        /// pair that was magic in one career may be ordinary in the next. Empty in tests and in
        /// exhibition, where the answer should be the same every time.
        /// </summary>
        public string Salt { get; set; } = "";

        /// <summary>Another rivalry this recent is still taking up somebody's attention.</summary>
        private const int AttentionDays = 28;

        /// <summary>
        /// How much of these people's attention a rivalry gets, 0–1. Each other rivalry they are
        /// in the middle of takes some; the busiest person in it sets the figure. A tag feud and
        /// the singles feuds inside it are one story, so they do not compete.
        /// </summary>
        public double Attention(Feud feud, DateOnly? date)
        {
            var people = feud.Participants.ToHashSet();
            var others = All.Where(f => f != feud && f.Level >= 2
                    && (date is not { } now || f.LastAdvanced is not { } last || now.DayNumber - last.DayNumber <= AttentionDays)
                    && f.Participants.Any(people.Contains)
                    && !f.Participants.All(people.Contains) && !people.All(f.Involves))
                .ToList();
            int busiest = people.Count == 0 ? 0 : people.Max(w => others.Count(f => f.Involves(w)));
            return 1.0 / (1 + 0.25 * busiest);
        }

        /// <summary>
        /// Something happened between these sides. <see cref="Record(Wrestler, Wrestler, double, IEnumerable{FeudHistoryTag}?, DateOnly?)"/>
        /// only adds heat; this is what a show calls, because it knows what kind of thing happened.
        /// </summary>
        public FeudUpdate Develop(IReadOnlyList<Wrestler> sideA, IReadOnlyList<Wrestler> sideB,
            RivalryStep step, IEnumerable<FeudHistoryTag>? tags = null)
        {
            var feud = GetOrCreate(sideA, sideB);
            var before = feud.Intensity;
            int level = feud.Level;
            double heat = feud.Heat;

            // Tags first: what the step means depends on what the rivalry is about, and a tag
            // is part of what has just happened.
            var newTags = (tags ?? []).Where(feud.AddTag).ToList();
            var notes = feud.Develop(step with { Attention = Attention(feud, step.Date) });

            return new FeudUpdate
            {
                Feud          = feud,
                HeatAdded     = feud.Heat - heat,
                HeatAfter     = feud.Heat,
                LevelAfter    = feud.Intensity,
                Escalated     = feud.Level > level,
                PreviousLevel = before,
                NewTags       = newTags,
                Level         = feud.Level,
                LevelBefore   = level,
                Progress      = feud.LevelProgress,
                Freshness     = feud.Freshness,
                Beat          = step.Kind,
                Notes         = notes
            };
        }

        /// <summary>
        /// A promo or an angle, for everybody in it. The heat is split across the pairs, and two
        /// people who attacked the same person are partners in it, not rivals.
        /// </summary>
        public IReadOnlyList<FeudUpdate> DevelopSegment(Segment segment, double heat,
            IEnumerable<FeudHistoryTag>? tags = null, RivalryStep? context = null)
        {
            var people = segment.Participants;
            if (people.Count < 2 || heat <= 0) return [];

            var kind = Rivalries.KindOf(segment);
            var hits = segment.Actions.Where(a => a.IsPhysical && a.Target is not null)
                .Select(a => (By: a.Performer, On: a.Target!)).Distinct().ToList();
            bool Partners(Wrestler a, Wrestler b) =>
                !hits.Contains((a, b)) && !hits.Contains((b, a))
                && hits.Any(h => h.By == a && hits.Contains((b, h.On)));

            var pairs = new List<(Wrestler A, Wrestler B)>();
            for (int i = 0; i < people.Count; i++)
                for (int j = i + 1; j < people.Count; j++)
                    if (!Partners(people[i], people[j])) pairs.Add((people[i], people[j]));
            if (pairs.Count == 0) return [];

            var tagList = tags?.ToList() ?? [];
            return pairs.Select(p =>
            {
                bool aHit = hits.Contains((p.A, p.B)), bHit = hits.Contains((p.B, p.A));
                var step = (context ?? new RivalryStep(kind, 0)) with
                {
                    Kind = kind, Heat = heat / pairs.Count,
                    CameOutAhead = aHit == bHit ? null : aHit ? p.A : p.B
                };
                return Develop([p.A], [p.B], step, tagList);
            }).ToList();
        }

        /// <summary>
        /// Somebody turned, so every rivalry they are in is a different story tonight. The people
        /// in <paramref name="told"/> have already had it told to them, as a betrayal.
        /// </summary>
        public IReadOnlyList<string> Turned(Wrestler who, Alignment from, double payoff, DateOnly on,
            IReadOnlyList<Wrestler>? told = null) =>
            For(who).Where(f => f.Level > 0 && !f.Concluded
                                && !(told is not null && f.Participants.All(told.Contains)))
                    .SelectMany(f => f.AfterTurn(who, from, payoff, on)).ToList();

        /// <summary>People thrown together without it being about any two of them. The heat is split across the pairs.</summary>
        public IReadOnlyList<FeudUpdate> DevelopTogether(IReadOnlyList<Wrestler> people, double heat,
            IEnumerable<FeudHistoryTag>? tags, DateOnly? date)
        {
            if (people.Count < 2 || heat <= 0) return [];
            int pairs = people.Count * (people.Count - 1) / 2;
            var step = new RivalryStep(RivalryBeat.Shared, heat / pairs) { Date = date };
            var updates = new List<FeudUpdate>();
            for (int i = 0; i < people.Count; i++)
                for (int j = i + 1; j < people.Count; j++)
                    updates.Add(Develop([people[i]], [people[j]], step, tags));
            return updates;
        }

        /// <summary>
        /// A match between two sides: the chapter it adds, and the ending when it was billed as
        /// the final match. Returns the update, and what the ending left each of them with.
        /// </summary>
        public (FeudUpdate Update, IReadOnlyList<StatusChange> Aftermath) DevelopMatch(
            MatchPlan plan, MatchEngineResult result, FinishWeight weight,
            DateOnly? date, ShowType? show = null, string? showName = null,
            bool titleChanged = false, bool championInvolved = false)
        {
            bool settled = weight != FinishWeight.Protected;
            var step = new RivalryStep(Rivalries.KindOf(plan), result.StarRating * 2.0)
            {
                Date = date, Show = show, ShowName = showName,
                Stars = result.StarRating, CameOutAhead = result.Winner, Settled = settled,
                Dominant = settled && CharacterTypes.ShareFor(plan.Brief, true, 0) > 0.8,
                TitleChanged = titleChanged, ChampionInvolved = championInvolved || plan.TitleAtStake is not null,
                Injury = result.Injuries.Count > 0, Final = plan.IsBlowOff,
                Rules = plan.Stipulation
            };
            var update = Develop(plan.SideA.Members, plan.SideB.Members, step, [FeudHistoryTag.PriorMatch]);
            update.Feud.RecordMatch(date);

            // Did this settle anything? Doc 20 §6: a blow-off resolves, and until one does the
            // audience is being asked to keep caring about a question nobody is answering.
            if (!plan.IsBlowOff || plan.Feud is not { } final)
            {
                double before = update.Feud.Distrust;
                update.Feud.RecordUnresolved();
                if (update.Feud.Distrust > before)
                    update.Say($"{update.Feud.MatchesSinceHot} matches and nothing settled. Fans are " +
                                     "starting to believe this is not going anywhere.");
                return (update, []);
            }

            if (!settled)
            {
                final.RecordBrokenPromise();
                update.Say("It was billed as the final match and it settled nothing. " +
                                 "Fans were promised an ending and did not get one.");
                return (update, []);
            }

            var ending = plan.LoserLeaves ? RivalryEnding.LoserLeaves
                       : weight == FinishWeight.Fluke ? RivalryEnding.StolenWin
                       : plan.Handshake ? RivalryEnding.Handshake : RivalryEnding.CleanWin;
            var winners = result.WinningSide.Count > 0 ? result.WinningSide : [result.Winner];
            var losers  = result.LosingSide.Count > 0 ? result.LosingSide : [result.Loser];
            var aftermath = Rivalries.Aftermath(final, ending, winners, losers, show);

            int ended = final.Level;
            update.Ended = final.BlowOff(date, ending, result.Winner, showName, result.StarRating);
            update.Say($"{Rivalries.Name(ending)} at level {ended}. That story is over." +
                (ended >= 7 && show != ShowType.PremiumEvent ? " Most of what it could have done for them needed a bigger night." : ""));
            return (update, aftermath);
        }

        /// <summary>The record book: every finished rivalry worth keeping, the biggest first.</summary>
        public IReadOnlyList<RivalryRecord> Records =>
            _feuds.Values.SelectMany(f => f.Past)
                  .OrderByDescending(r => r.PeakLevel).ThenByDescending(r => r.BestStars)
                  .ThenByDescending(r => r.Ended).ToList();

        // ── Keying ───────────────────────────────────────────────────────────

        // Keyed on RealName because RingName changes with a gimmick swap and would
        // silently orphan the feud history.
        private static string Key(Wrestler a, Wrestler b) => Key([a], [b]);

        /// <summary>
        /// A side-aware key. Each side's names are sorted so billing order does not matter,
        /// then the two sides are sorted against each other so neither does home advantage.
        ///
        /// A team rivalry gets its own key rather than folding into one of the singles
        /// feuds inside it. That is the point: the crowd's appetite for two teams is not
        /// the same as its appetite for any pair of men in them, and it has to wear out
        /// separately.
        /// </summary>
        private static string Key(IEnumerable<Wrestler> a, IEnumerable<Wrestler> b) =>
            Key([a.ToList(), b.ToList()]);

        /// <summary>
        /// A camp-aware key. Each camp's names are sorted so billing order does not matter,
        /// then the camps are sorted against each other so neither does home advantage.
        ///
        /// A team rivalry gets its own key rather than folding into one of the singles feuds
        /// inside it, and a three-camp story gets its own rather than folding into any of the
        /// pairings inside *it*. That is the point: the crowd's appetite for a triangle is
        /// not the sum of its three pairings, and it has to wear out separately.
        /// </summary>
        private static string Key(IReadOnlyList<IReadOnlyList<Wrestler>> camps) =>
            string.Join("␟", camps.Select(Side).OrderBy(x => x, StringComparer.Ordinal));

        // Length-prefixed rather than plain-joined: a wrestler whose RealName contains the
        // separator would otherwise key identically to the team of the two people whose
        // names sit either side of it, silently merging two rivalries into one.
        private static string Side(IEnumerable<Wrestler> members) =>
            string.Concat(members.Select(w => w.RealName)
                                 .OrderBy(n => n, StringComparer.Ordinal)
                                 .Select(n => $"{n.Length}:{n}"));
    }

    /// <summary>What a single deposit of heat did to a feud.</summary>
    public class FeudUpdate
    {
        public required Feud Feud { get; init; }
        public double HeatAdded { get; init; }

        // Snapshots taken at deposit time. Feud is a live reference, so reading its
        // Heat later would report the end state against every earlier deposit.
        public double HeatAfter { get; init; }
        public FeudIntensity LevelAfter { get; init; }

        public bool Escalated { get; init; }
        public FeudIntensity PreviousLevel { get; init; }
        public List<FeudHistoryTag> NewTags { get; init; } = new();

        /// <summary>0–10 after this, and before it.</summary>
        public int Level { get; init; }
        public int LevelBefore { get; init; }

        /// <summary>How far through its level it got, 0–1.</summary>
        public double Progress { get; init; }

        /// <summary>0–100 after this.</summary>
        public double Freshness { get; init; } = 100;

        /// <summary>What happened, or null when it was only heat.</summary>
        public RivalryBeat? Beat { get; init; }

        /// <summary>What it changed, as sentences for the report.</summary>
        public IReadOnlyList<string> Notes { get => _notes; init => _notes = [.. value]; }
        private List<string> _notes = new();
        internal void Say(string note) => _notes.Add(note);

        /// <summary>The record this left, when it ended the rivalry.</summary>
        public RivalryRecord? Ended { get; internal set; }
    }
}
