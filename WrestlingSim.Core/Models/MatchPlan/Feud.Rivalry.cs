using WrestlingSim.Engine;
using WrestlingSim.Enums;

namespace WrestlingSim.Models.MatchPlan
{
    /// <summary>One development, as it reaches a rivalry.</summary>
    public sealed record RivalryStep(RivalryBeat Kind, double Heat)
    {
        public DateOnly? Date { get; init; }
        public ShowType? Show { get; init; }
        public string? ShowName { get; init; }

        /// <summary>0–1: how much of these people's attention this rivalry has. See <see cref="FeudBook.Attention"/>.</summary>
        public double Attention { get; init; } = 1.0;

        /// <summary>Out of five, when it was a match.</summary>
        public double? Stars { get; init; }

        /// <summary>The side that won or did the attacking, when there is one.</summary>
        public Wrestler? CameOutAhead { get; init; }

        /// <summary>The match finished in a way that settles something: not a disqualification or a run-in.</summary>
        public bool Settled { get; init; } = true;

        /// <summary>They won it by a mile.</summary>
        public bool Dominant { get; init; }

        public bool TitleChanged { get; init; }

        /// <summary>One of them holds a championship, so a title shot is something the crowd can ask for.</summary>
        public bool ChampionInvolved { get; init; }

        public bool Injury { get; init; }

        /// <summary>The rules, when it was a gimmick match.</summary>
        public Stipulation Rules { get; init; } = Stipulation.None;

        /// <summary>This was the final match, so the rivalry is about to end on it.</summary>
        public bool Final { get; init; }
    }

    /// <summary>
    /// The ten-level rivalry on top of the feud's heat (docs/rivalries.md).
    ///
    /// <see cref="Level"/> is how big it has become, <see cref="Freshness"/> how much life is
    /// left in it. Heat is still the quantity underneath, so the four older stages other parts
    /// of the engine ask about (<see cref="Intensity"/>) keep meaning what they meant: cold is
    /// levels 1–2, building 3–4, hot 5–6, nuclear 7 and up.
    /// </summary>
    public partial class Feud
    {
        /// <summary>The heat at which each level starts, level 1 first.</summary>
        public static readonly IReadOnlyList<double> LevelHeat = [5, 10, 15, 22, 30, 40, 50, 65, 82, 100];

        public const int MaxLevel = 10;

        /// <summary>Heat stops here: a level 10 has a little to lose before it stops being one.</summary>
        private const double MostHeat = 108;

        /// <summary>1–10, or 0 when there is no rivalry.</summary>
        public int Level => LevelFor(Heat);

        public static int LevelFor(double heat)
        {
            int level = 0;
            while (level < MaxLevel && heat >= LevelHeat[level]) level++;
            return level;
        }

        /// <summary>How far through the current level it is, 0–1.</summary>
        public double LevelProgress
        {
            get
            {
                if (Level >= MaxLevel) return 1;
                double from = Level == 0 ? 0 : LevelHeat[Level - 1];
                return Math.Clamp((Heat - from) / (LevelHeat[Level] - from), 0, 1);
            }
        }

        /// <summary>0–100. How much life is left in it. Falls while it runs, and faster once fans are kept waiting.</summary>
        public double Freshness { get; private set; } = 100;

        /// <summary>The theme the booker chose, or null to read it from what has happened.</summary>
        public RivalryTheme? ChosenTheme { get; private set; }

        public RivalryTheme Theme => ChosenTheme ?? Rivalries.ReadTheme(this);

        /// <summary>−5 to +5. Above zero the first side has the upper hand, below it the second.</summary>
        public int UpperHand { get; private set; }

        public FanDemand FansWant { get; private set; }

        /// <summary>When they started asking.</summary>
        public DateOnly? WantedSince { get; private set; }

        /// <summary>The highest level this run has reached.</summary>
        public int PeakLevel { get; private set; }

        /// <summary>The day this run began.</summary>
        public DateOnly? Started { get; private set; }

        /// <summary>The best match of this run, out of five stars.</summary>
        public double BestStars { get; private set; }

        /// <summary>Matches in this run, where <see cref="MatchCount"/> is every match they have ever had.</summary>
        public int RunMatches { get; private set; }

        /// <summary>Promos and angles in this run.</summary>
        public int RunAngles { get; private set; }

        public List<RivalryMoment> Moments { get; } = new();

        /// <summary>The last few developments, latest last. What makes the next one feel repeated.</summary>
        public List<RivalryBeat> Recent { get; } = new();

        /// <summary>Every run these people have finished.</summary>
        public List<RivalryRecord> Past { get; } = new();

        /// <summary>The book it is in, for the seed that decides who clicks with whom.</summary>
        internal FeudBook? Book { get; set; }

        public int MajorMoments => Moments.Count(m => m.Major);

        /// <summary>1–5: how well these people click. See <see cref="Rivalries.Chemistry"/>.</summary>
        public double Chemistry => Rivalries.Chemistry(this);

        /// <summary>You find out how two people click by putting them together.</summary>
        public bool ChemistryKnown => RunMatches + RunAngles >= 3 || Past.Count > 0;

        /// <summary>The side that is behind, or null when it is level or has more than two sides.</summary>
        public IReadOnlyList<Wrestler>? Behind =>
            IsMultiParty || UpperHand == 0 ? null : Camps[UpperHand > 0 ? 1 : 0];

        private DateOnly? _wornTo;
        private FanDemand _lastDelivered;

        // ── Growing ──────────────────────────────────────────────────────────

        /// <summary>
        /// Something happened between them. Works out what it was worth, what it changed and
        /// what the crowd wants next, and says so in sentences the report can print.
        /// </summary>
        public IReadOnlyList<string> Develop(RivalryStep step)
        {
            var said = new List<string>();

            WearTo(step.Date);
            _wornTo = step.Date ?? _wornTo;     // the quiet days before this were not wear
            Advance(step.Date);
            ReopenIfSettled(step.Date);
            Started ??= step.Date;
            HeadStart(step.Date, said);

            var themeBefore = Theme;
            int levelBefore = Level;
            int handBefore = UpperHand;

            // ── What it adds ─────────────────────────────────────────────────
            double fit    = Rivalries.Fit(themeBefore, step);
            double again  = Rivalries.Repeated(Recent, step.Kind);
            double lopsided = Math.Abs(UpperHand) switch { >= 5 => 0.55, 4 => 0.75, _ => 1.0 };
            double waiting = FansWant is FanDemand.None ? 1.0 : 1.15;

            double worth = Math.Max(0, step.Heat) * fit * again * lopsided * waiting
                           * Rivalries.LevelStep(Level) * Rivalries.FreshnessGrowth(Freshness)
                           * Rivalries.ChemistryGrowth(Chemistry) * step.Attention;

            if (step.Kind != RivalryBeat.Shared && levelBefore >= 2)
            {
                if (fit < 1) said.Add($"{Rivalries.Name(step)} cheapens {Rivalries.About(themeBefore)}.");
                if (again <= 0.5) said.Add("They have seen this too often lately. Try something different.");
                if (step.Attention < 0.75) said.Add("It has to share their attention with other rivalries.");
            }

            // ── What it delivers ─────────────────────────────────────────────
            bool delivered = Rivalries.Delivers(this, step);
            if (delivered)
            {
                var wanted = FansWant;
                worth += Rivalries.DeliveredJump * BandWidth;
                Freshen(20);
                Remember(step, $"The crowd got what it wanted: {Rivalries.Short(wanted)}", major: Level >= 6);
                said.Add($"Fans got what they wanted: {Rivalries.Short(wanted)}.");
                _lastDelivered  = wanted;
                FansWant        = FanDemand.None;
                WantedSince     = null;

                // A promise kept is not a promise dodged. Just running it back again is.
                if (wanted is not (FanDemand.Rematch or FanDemand.FirstMatch)) MatchesSinceHot = 0;
            }

            if (step.Kind != RivalryBeat.Shared) Tell(step, said, handBefore, themeBefore);

            AddHeat(Math.Min(worth, Math.Max(0, Ceiling - Heat)));

            if (step.Kind == RivalryBeat.Shared) return said;

            if (Level > levelBefore) said.Add($"Up to level {Level}.");
            else if (worth > 0 && Rivalries.Blocking(this) is { } blocked && Heat >= Ceiling - 0.01)
                said.Add($"Stuck at level {Level}. {blocked}");

            AskAgain(step, said);
            return said;
        }

        /// <summary>Records what the step changed: the upper hand, the moments, the theme and the freshness.</summary>
        private void Tell(RivalryStep step, List<string> said, int before, RivalryTheme themeBefore)
        {
            bool match = Rivalries.IsMatch(step.Kind);
            if (match) RunMatches++; else RunAngles++;

            // A promo keeps a story alive; a match spends some of it.
            bool newKind = !Recent.Contains(step.Kind);
            if (match) Freshen(-4);
            else if (newKind) Freshen(3);
            if (Recent.TakeLast(Rivalries.Memory).Count(k => k == step.Kind) >= 2) Freshen(-4);

            Recent.Add(step.Kind);
            if (Recent.Count > Rivalries.Memory) Recent.RemoveAt(0);

            // ── Who is on top ────────────────────────────────────────────────
            if (!IsMultiParty && step.CameOutAhead is { } ahead && CampOf(ahead) is { } camp && (step.Settled || !match))
            {
                int toward = camp == 0 ? 1 : -1;
                UpperHand = Math.Clamp(UpperHand + toward * (step.Dominant ? 2 : 1), -5, 5);

                if (match && before * toward <= -3)
                {
                    // Coming back from miles behind is the story turning over.
                    UpperHand = toward;
                    Freshen(12);
                    Remember(step, $"{SideOf(camp)} finally turned the tables", major: true);
                    said.Add($"{SideOf(camp)} finally turned the tables.");
                }
            }

            // ── Moments ──────────────────────────────────────────────────────
            if (step.Stars is { } stars)
            {
                BestStars = Math.Max(BestStars, stars);
                if (stars >= 4.5) Remember(step, $"A match of {MatchEngineResult.StarWords(stars)}{On(step)}", major: true);
            }
            if (step.TitleChanged) { Freshen(12); Remember(step, $"The title changed hands{On(step)}", major: true); }
            if (step.Kind == RivalryBeat.GimmickMatch && step.Show == ShowType.PremiumEvent)
                Remember(step, $"{Rivalries.Name(step)} on the big stage{On(step)}", major: true);
            if (step.Injury) Remember(step, "An injury", major: true);
            if (step.Kind == RivalryBeat.Return) Remember(step, $"A surprise return{On(step)}");
            if (step.Kind == RivalryBeat.NumbersGame) Remember(step, $"A gang attack{On(step)}");

            if (step.Kind == RivalryBeat.Betrayal)
            {
                Remember(step, Turned(step.CameOutAhead), major: true);
                Freshen(25);
                AddTag(FeudHistoryTag.Betrayal);
                ChosenTheme = null;          // whatever it was about, it is about this now
            }

            if (Theme != themeBefore && Level >= 2)
                said.Add($"It is {Rivalries.About(Theme)} now.");
        }

        /// <summary>
        /// One of them turned. It is new life for the rivalry, and it can change what it is about:
        /// nobody respects a heel turn, but a grudge fans have invested in stays a grudge when
        /// the villain turns face.
        /// </summary>
        internal IReadOnlyList<string> AfterTurn(Wrestler who, Alignment from, double payoff, DateOnly on)
        {
            WearTo(on);
            var before = ChosenTheme ?? Rivalries.ReadTheme(this, w => w == who ? from : w.Gimmick?.NaturalAlignment);
            var to = who.Gimmick?.NaturalAlignment ?? Alignment.Tweener;

            if (to == Alignment.Heel && ChosenTheme == RivalryTheme.Respect) ChosenTheme = null;
            if (to != Alignment.Heel && before == RivalryTheme.Grudge && Level >= Rivalries.DemandLevel) ChosenTheme = before;

            Freshen(Math.Min(15, 12 * payoff));
            string text = $"{who.RingName} turned {Turns.Label(to)}";
            if (Moments.All(m => m.Text != text)) Moments.Add(new RivalryMoment(on, text, Major: payoff >= Turns.RealMoment));

            return Theme == before || Level < 2 ? []
                : [$"{string.Join(" vs ", CampNames)} is {Rivalries.About(Theme)} now."];
        }

        private string Turned(Wrestler? by) => by is not null && CampOf(by) is { } camp && !IsMultiParty
            ? $"{by.RingName} turned on {SideOf(1 - camp)}" : "A betrayal";

        /// <summary>Writes a moment down, once: the second of the same thing in one run is not another one.</summary>
        private void Remember(RivalryStep step, string text, bool major = false)
        {
            if (Moments.Any(m => m.Text == text)) return;
            Moments.Add(new RivalryMoment(step.Date, text, major));
        }

        private static string On(RivalryStep step) => string.IsNullOrWhiteSpace(step.ShowName) ? "" : $" at {step.ShowName}";

        private string SideOf(int camp) => string.Join(" & ", Camps[camp].Select(w => w.RingName));

        private void Freshen(double by) => Freshness = Math.Clamp(Freshness + by, 0, 100);

        private double BandWidth => Level >= MaxLevel ? 0
            : LevelHeat[Level] - (Level == 0 ? 0 : LevelHeat[Level - 1]);

        /// <summary>The most heat it can hold until the next level's conditions are met.</summary>
        private double Ceiling =>
            Level >= MaxLevel || Rivalries.Blocking(this) is null ? MostHeat
                : Math.Max(Heat, LevelHeat[Level] - 0.01);

        /// <summary>
        /// Old rivals pick it up again. A great first run gives the second a head start, once
        /// enough time has passed that it is a memory rather than last month's story.
        /// </summary>
        private void HeadStart(DateOnly? date, List<string> said)
        {
            if (Heat > 0 || RunMatches + RunAngles > 0 || Past.Count == 0) return;
            var last = Past[^1];
            if (last.PeakLevel < 6 || date is not { } now || last.Ended is not { } ended
                || now.DayNumber - ended.DayNumber < RespectTheEndingDays) return;

            AddHeat(last.PeakLevel);
            said.Add($"Fans remember these two. Last time it reached level {last.PeakLevel}.");
        }

        // ── What the crowd wants ─────────────────────────────────────────────

        private void AskAgain(RivalryStep step, List<string> said)
        {
            if (Level < Rivalries.DemandLevel) { FansWant = FanDemand.None; WantedSince = null; return; }

            var next = Rivalries.NextDemand(this, step.ChampionInvolved, _lastDelivered);

            // They do not change their minds about what they are waiting for, except that
            // sooner or later all anybody wants is the end.
            if (FansWant != FanDemand.None && next != FanDemand.FinalMatch) return;
            if (next == FansWant) return;

            FansWant    = next;
            WantedSince = step.Date;
            if (next != FanDemand.None && !step.Final) said.Add($"Fans now want {Rivalries.Wanted(this)}.");
        }

        // ── Wearing out ──────────────────────────────────────────────────────

        /// <summary>
        /// Charges the days since it was last charged. A rivalry only wears while it is being
        /// shown, so two quiet weeks stop the clock. Safe to call as often as you like.
        /// </summary>
        public void WearTo(DateOnly? date)
        {
            if (date is not { } today || Concluded || Level < 1) return;

            var from = _wornTo ?? LastAdvanced ?? today;
            var to   = LastAdvanced is { } last && last.AddDays(HeatGraceDays) < today ? last.AddDays(HeatGraceDays) : today;
            int days = to.DayNumber - from.DayNumber;
            if (_wornTo is null || days > 0) _wornTo = days > 0 ? to : from;
            if (days <= 0) return;

            Freshness = Math.Max(0, Freshness - days * WearPerDay(today));

            // Out of life altogether, it starts going backwards.
            if (Freshness <= Rivalries.SpentBelow)
            {
                Heat = Math.Max(0, Heat * Math.Pow(0.988, days));
                Intensity = IntensityFor(Heat);
            }
        }

        private double WearPerDay(DateOnly today)
        {
            double wear = 0.6 + 0.06 * Level;
            if (FansWant != FanDemand.None && WantedSince is { } since && today.DayNumber - since.DayNumber > Rivalries.PatienceDays)
                wear *= 1.75;
            return wear;
        }

        // ── Steering it ──────────────────────────────────────────────────────

        /// <summary>
        /// The booker says what it is about. Free while it is young. Later it costs some
        /// freshness, because the crowd has been told a different story until now. A betrayal
        /// cannot be chosen, only booked.
        /// </summary>
        public bool ChooseTheme(RivalryTheme theme)
        {
            if (theme == Theme) return true;
            if (theme == RivalryTheme.Betrayal && !HasTag(FeudHistoryTag.Betrayal)) return false;
            if (Level > 2) Freshen(-Rivalries.ThemeChangeCost);
            ChosenTheme = theme;
            return true;
        }

        /// <summary>What a final match is worth on the finish, for its level and for how fresh it still is.</summary>
        public static double PayoffFor(int level, double freshness)
        {
            double[] byLevel = [0.72, 0.72, 0.72, 1.05, 1.16, 1.28, 1.36, 1.45, 1.52, 1.60, 1.70];
            return byLevel[Math.Clamp(level, 0, MaxLevel)] * (0.75 + 0.25 * Math.Min(1, Math.Max(0, freshness) / 60));
        }

        /// <summary>
        /// Ends the run and writes it into the record book. Everything about this run is
        /// cleared; what stays is the history between them and what the crowd learned about
        /// the booker.
        /// </summary>
        private RivalryRecord? Archive(RivalryEnding ending, DateOnly? date, Wrestler? winner = null,
                                       string? show = null, double? stars = null)
        {
            RivalryRecord? record = null;
            if (PeakLevel >= Rivalries.RecordedFrom)
            {
                record = new RivalryRecord
                {
                    Names     = Camps.Select((_, i) => SideOf(i)).ToList(),
                    Theme     = Theme,
                    PeakLevel = PeakLevel,
                    Started   = Started,
                    Ended     = date,
                    Ending    = ending,
                    Winner    = winner is not null && CampOf(winner) is { } camp ? SideOf(camp) : null,
                    FinalShow = show,
                    FinalStars = stars,
                    BestStars = BestStars,
                    Matches   = RunMatches,
                    Moments   = Moments.ToList()
                };
                Past.Add(record);
            }

            Freshness   = 100;
            ChosenTheme = null;
            UpperHand   = 0;
            FansWant    = _lastDelivered = FanDemand.None;
            WantedSince = Started = _wornTo = null;
            PeakLevel   = RunMatches = RunAngles = 0;
            BestStars   = 0;
            Moments.Clear();
            Recent.Clear();
            return record;
        }

        /// <summary>
        /// The booker drops it without a final match. A stale one is let go with nobody
        /// minding; walking away from a fresh one the crowd was following costs some trust.
        /// </summary>
        public RivalryRecord? LetGo(DateOnly? date)
        {
            Distrust = Math.Clamp(Distrust + Rivalries.LetGoDistrust(this), 0, 1);
            var record = Archive(RivalryEnding.LetGo, date);
            Heat            = 0;
            Intensity       = FeudIntensity.None;
            MatchesSinceHot = 0;
            DecayedTo       = null;
            return record;
        }

        // ── Saving ───────────────────────────────────────────────────────────

        public DateOnly? WornTo => _wornTo;
        public FanDemand LastDelivered => _lastDelivered;

        public void RestoreRivalry(double freshness, RivalryTheme? theme, int upperHand, FanDemand wants,
            DateOnly? wantedSince, FanDemand lastDelivered, int peak, DateOnly? started, double bestStars,
            int matches, int angles, DateOnly? wornTo, IEnumerable<RivalryMoment> moments,
            IEnumerable<RivalryBeat> recent, IEnumerable<RivalryRecord> past)
        {
            Freshness      = Math.Clamp(freshness, 0, 100);
            ChosenTheme    = theme;
            UpperHand      = Math.Clamp(upperHand, -5, 5);
            FansWant       = wants;
            WantedSince    = wantedSince;
            _lastDelivered = lastDelivered;
            PeakLevel      = Math.Clamp(Math.Max(peak, Level), 0, MaxLevel);
            Started        = started;
            BestStars      = bestStars;
            RunMatches     = Math.Max(0, matches);
            RunAngles      = Math.Max(0, angles);
            _wornTo        = wornTo;
            Moments.Clear(); Moments.AddRange(moments);
            Recent.Clear();  Recent.AddRange(recent);
            Past.Clear();    Past.AddRange(past);
        }
    }
}
