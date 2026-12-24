using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.Rumble;

// ImplicitUsings pulls in System.IO, which also defines a MatchType.
using MatchType = WrestlingSim.Enums.MatchType;

namespace WrestlingSim.Persistence
{
    /// <summary>
    /// The serialisable form of a career.
    ///
    /// The object graph in memory is full of shared references — a Feud holds Wrestler
    /// references, so does every MatchPlan and Segment. Serialising that directly would
    /// write a separate copy of each wrestler per feud and break identity on load, so
    /// everything here refers to people by <see cref="Wrestler.Id"/> instead.
    ///
    /// Roster *structure* (names, skills, gimmicks) is not stored: it comes from the
    /// embedded roster on load, and the save carries only the state that changes.
    /// That keeps saves small and lets the shipped roster be corrected without
    /// invalidating them.
    /// </summary>
    public class SaveGame
    {
        /// <summary>
        /// Bumped when the shape below changes incompatibly.
        ///
        /// v2 added championships and the brand split. A v1 save has never had belts, so
        /// loading one seeds the standard slate rather than leaving the promotion with
        /// none at all (see <see cref="SaveSerializer.FromDto"/>); it simply has no
        /// brands, which needs no seeding because an undivided promotion is a valid state.
        /// </summary>
        /// <summary>
        /// v3 stores a match as two *sides* rather than two wrestlers, so a tag match can
        /// be saved. v2 saves still load: a v2 card item carries WrestlerA/WrestlerB, and
        /// each becomes a side of one.
        /// </summary>
        public const int CurrentVersion = 3;

        public int Version { get; set; } = CurrentVersion;

        public string CareerId { get; set; } = "";
        public string PromotionName { get; set; } = "";
        public PromotionTier Tier { get; set; }

        /// <summary>World dates, as ISO yyyy-MM-dd.</summary>
        public string CurrentDate { get; set; } = "";
        public string StartDate { get; set; } = "";

        public DateTime LastPlayedUtc { get; set; } = DateTime.UtcNow;

        public List<WrestlerStateDto> Wrestlers { get; set; } = new();

        /// <summary>
        /// Generated wrestlers, whole. Everybody else is in the database and the save keeps only
        /// their state; nobody generated is in any database, so the save is the only place they
        /// exist (living-world plan, Part 1). Null for a career with nobody generated.
        /// </summary>
        public List<Models.Wrestler>? Generated { get; set; }

        /// <summary>The world the career was opened in, or null for the four-promotion world.</summary>
        public WorldChoiceDto? World { get; set; }

        /// <summary>Where the player's promotion runs; null for nowhere in particular.</summary>
        public Region? Region { get; set; }

        /// <summary>The active population each January's class restores (Part 3); 0 if never set.</summary>
        public int PopulationTarget { get; set; }

        /// <summary>The creative team bought (docs/gimmick-plan.md §3.3); null is the tier's opening team.</summary>
        public int? CreativeLevel { get; set; }

        /// <summary>Standing notes on how each wrestler's promos are written, by wrestler id.</summary>
        public Dictionary<string, Models.World.PromoNote>? PromoNotes { get; set; }
        public List<ShowDefinitionDto> ShowDefinitions { get; set; } = new();
        public List<FeudDto> Feuds { get; set; } = new();

        /// <summary>Which pairs click in this game. See FeudBook.Salt.</summary>
        public string? FeudSalt { get; set; }
        public List<ShowDto> Shows { get; set; } = new();
        public List<TitleDto> Titles { get; set; } = new();

        /// <summary>The brand split, or null for a promotion that has never divided.</summary>
        public BrandSplitDto? Brands { get; set; }

        /// <summary>
        /// When the promotion last ran each gimmick match. Absent from every save written
        /// before stipulations existed, which reads back as "never run" — correct, because
        /// no save written then could have run one.
        /// </summary>
        public List<StipulationUseDto> Stipulations { get; set; } = new();

        /// <summary>Standing tag teams. Absent in v2 saves; an empty list is correct there.</summary>
        public List<TagTeamDto> Teams { get; set; } = new();

        /// <summary>
        /// Cash and reputation. Absent from every save written before money existed; such a
        /// career opens its books on the day it is loaded, at the tier's starting cash, and
        /// its shows already run have no takings — they were run before the books were kept.
        /// Additive, so no version bump, the same as <see cref="Stipulations"/>.
        /// </summary>
        public BooksDto? Books { get; set; }

        /// <summary>
        /// The television contract. Absent from saves written before renewal existed and from
        /// any promotion below Established; a televised promotion without one opens a fresh
        /// term on the day it is loaded. Additive, like <see cref="Books"/>.
        /// </summary>
        public TvDealDto? Television { get; set; }

        /// <summary>
        /// Who is signed or a regular, and on what terms. Null in every save written before
        /// contracts existed: such a career opens its roster from the tier's default source on
        /// the day it is loaded. Nobody vanishes — everybody else is on the open market, still
        /// bookable by the night — but the bill for them changes. Additive, no version bump.
        /// </summary>
        public List<ContractDto>? Contracts { get; set; }

        public List<ContractEventDto> ContractLog { get; set; } = new();

        /// <summary>
        /// The other promotions. Null in every save written before rivals existed: such a career
        /// gets the default ecosystem on load, signing from whoever the player does not hold.
        /// </summary>
        public List<RivalDto>? Rivals { get; set; }
        public List<NonCompeteDto> NonCompetes { get; set; } = new();
        public List<BidDto> Bids { get; set; } = new();
        public List<NewsDto> News { get; set; } = new();

        /// <summary>
        /// What the promotion's audience has been shown lately. Null in every save written
        /// before the audience had a memory; such a career loads with everybody fresh.
        /// </summary>
        public AudienceDto? Audience { get; set; }
    }

    public class AudienceDto
    {
        public List<ActDto> Acts { get; set; } = new();
        public double ShowSameness { get; set; }
        public List<ShowShapeDto> Recent { get; set; } = new();
    }

    public class ActDto
    {
        public string Id { get; set; } = "";
        public double Sameness { get; set; }
        public int Streak { get; set; }
        public string LastKind { get; set; } = "";
        public string LastGimmick { get; set; } = "";
        public string? LastSeen { get; set; }
    }

    public class ShowShapeDto
    {
        public string Date { get; set; } = "";
        public List<string> Cast { get; set; } = new();
        public List<string> Formats { get; set; } = new();
    }

    public class AudienceReportDto
    {
        public double ShowSamenessBefore { get; set; }
        public double ShowSamenessAfter { get; set; }
        public double SamenessPenalty { get; set; }
        public double Filled { get; set; }
        public double UnderrunPenalty { get; set; }
        public List<string> Notes { get; set; } = new();
    }

    /// <summary>The attributes that change, compactly: ring skills in the order of <see cref="Models.RingSkills"/>'s properties.</summary>
    public class AttributesDto
    {
        /// <summary>HighFlyer, Grappler, Powerhouse, Technical, Brawler, Striker (0–5).</summary>
        public double[] Ring { get; set; } = [];
        /// <summary>Strength, Speed, Agility, Stamina.</summary>
        public int[] Body { get; set; } = [];
        /// <summary>Psychology, Selling, RingIQ.</summary>
        public int[] Mind { get; set; } = [];
        public double Charisma { get; set; }
    }

    public class WorldChoiceDto
    {
        public Engine.WorldSize Size { get; set; }
        public Engine.WorldSource Source { get; set; }
        public int Seed { get; set; }
    }

    public class RivalDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public PromotionTier Tier { get; set; }
        public Region? Region { get; set; }
        public Models.World.FounderMotive Motive { get; set; }
        public int? CreativeLevel { get; set; }
        public decimal Cash { get; set; }
        public decimal OpeningCash { get; set; }
        public double Reputation { get; set; }
        public TvDealDto? Television { get; set; }
        public List<ContractDto> Contracts { get; set; } = new();
        public AudienceDto? Audience { get; set; }
        public List<FeudDto>? Feuds { get; set; }
        public List<TitleDto>? Titles { get; set; }
        public string NextShow { get; set; } = "";
        public string? Folded { get; set; }
        public List<RivalNightDto> Nights { get; set; } = new();

        // What it wants and how it sees, when it has been given its own in place of its
        // founder motive's defaults. Absent in every save so far, and in a default world.
        public Models.World.Objective? Objective { get; set; }
        public Models.World.Disposition? Disposition { get; set; }
        public List<string>? Favourites { get; set; }
        public List<RivalDecisionDto>? Decisions { get; set; }
        public int QuietAs { get; set; }
        public string? QuietSince { get; set; }

        /// <summary>The booker's kept direction and how well it books (Part 5); absent before either existed.</summary>
        public Models.World.BookingDirection? Direction { get; set; }
        public double[]? QuietBest { get; set; }
        public List<string>? QuietHeadliners { get; set; }
        /// <summary>When it last ran each gimmick match. Absent reads as never.</summary>
        public List<StipulationUseDto>? Stipulations { get; set; }
        public double? Competence { get; set; }
    }

    public class RivalDecisionDto
    {
        public string Date { get; set; } = "";
        public string Move { get; set; } = "";
        public string WrestlerId { get; set; } = "";
        public decimal Annual { get; set; }
        public string Reason { get; set; } = "";
        public double Score { get; set; }
        public Dictionary<string, double> Terms { get; set; } = new();
        public string Believed { get; set; } = "";
        public List<string> Rejected { get; set; } = new();
    }

    public class RivalNightDto
    {
        public string Date { get; set; } = "";
        public ShowType Type { get; set; }
        public double Rating { get; set; }
        public int Attendance { get; set; }
        public int Capacity { get; set; }
        public int Viewers { get; set; }
        public decimal Net { get; set; }
        public string Headline { get; set; } = "";
        public List<string> Card { get; set; } = new();
        public double Filled { get; set; } = 1;
    }

    public class NonCompeteDto
    {
        public string WrestlerId { get; set; } = "";
        public string Until { get; set; } = "";
        public string From { get; set; } = "";
    }

    public class BidDto
    {
        public string WrestlerId { get; set; } = "";
        public string Bidder { get; set; } = "";
        public decimal Annual { get; set; }
        public int Years { get; set; }
        public string Made { get; set; } = "";
    }

    public class NewsDto
    {
        public string Date { get; set; } = "";
        public string Text { get; set; } = "";
        public bool AboutYou { get; set; }
    }

    public class ContractDto
    {
        public string WrestlerId { get; set; } = "";
        public Models.World.ContractKind Kind { get; set; }
        public decimal AnnualGuarantee { get; set; }
        public string Start { get; set; } = "";
        public string? End { get; set; }
        public int DaysTolled { get; set; }
    }

    public class ContractEventDto
    {
        public string Date { get; set; } = "";
        public string WrestlerId { get; set; } = "";
        public string What { get; set; } = "";
    }

    public class TvDealDto
    {
        public decimal FeePerEpisode { get; set; }
        public string Start { get; set; } = "";
        public string End { get; set; } = "";

        /// <summary>Each episode as [date, viewers], to keep a five-year term readable.</summary>
        public List<EpisodeDto> Episodes { get; set; } = new();
        public List<TvTermDto> History { get; set; } = new();
    }

    public class EpisodeDto
    {
        public string Date { get; set; } = "";
        public int Viewers { get; set; }
    }

    public class TvTermDto
    {
        public string Start { get; set; } = "";
        public string End { get; set; } = "";
        public decimal FeePerEpisode { get; set; }
        public int Episodes { get; set; }
        public int AverageViewers { get; set; }
        public double RenewedAt { get; set; }
    }

    public class BooksDto
    {
        public decimal Cash { get; set; }
        public decimal OpeningCash { get; set; }
        public decimal Overheads { get; set; }
        public decimal Payroll { get; set; }
        public double Reputation { get; set; }
        public string OpenedOn { get; set; } = "";
    }

    /// <summary>A night's books. Mirrors <see cref="ShowFinances"/>, which is plain data.</summary>
    public class ShowFinancesDto
    {
        public List<ItemDrawDto> Draws { get; set; } = new();
        public double CardPull { get; set; }
        public double CardDepth { get; set; } = 1;
        public int Capacity { get; set; }
        public int Demand { get; set; }
        public decimal TicketPrice { get; set; }
        public decimal Gate { get; set; }
        public decimal Merchandise { get; set; }
        public decimal MediaRights { get; set; }
        public decimal Talent { get; set; }
        public decimal Operations { get; set; }
        public decimal Production { get; set; }
        public RoadTakingsDto? Road { get; set; }
        public int TuneIn { get; set; }
        public int Viewers { get; set; }
        public double ReputationBefore { get; set; }
        public double ReputationAfter { get; set; }
        public decimal CashAfter { get; set; }
    }

    public class ItemDrawDto
    {
        public string Label { get; set; } = "";
        public List<string> Headliners { get; set; } = new();
        public double StarPower { get; set; }
        public double Acts { get; set; } = 1;
        public double Build { get; set; } = 1;
        public double Freshness { get; set; } = 1;
        public double Stakes { get; set; } = 1;
    }

    public class RoadTakingsDto
    {
        public int Towns { get; set; }
        public int CapacityPerNight { get; set; }
        public int AttendancePerNight { get; set; }
        public List<string> Headliners { get; set; } = new();
        public decimal Gate { get; set; }
        public decimal Merchandise { get; set; }
        public decimal Talent { get; set; }
        public decimal Operations { get; set; }
    }

    /// <summary>
    /// A championship and its whole lineage. Champions are stored by
    /// <see cref="Wrestler.Id"/> for the same reason everyone else is: the live graph
    /// shares wrestler instances, and writing one by value here would hand the loaded
    /// career a second copy of that person.
    /// </summary>
    public class TagTeamDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public List<string> Members { get; set; } = new();
        public string Formed { get; set; } = "";
        public string? Disbanded { get; set; }
        public int MatchesTogether { get; set; }
        public string? LastTeamed { get; set; }

        /// <summary>How far decay has already been charged. Without it a reloaded team
        /// re-pays every idle day it had already paid for.</summary>
        public string? DecayedTo { get; set; }

        public double Chemistry { get; set; }
    }

    public class TitleDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public TitleTier Tier { get; set; }
        public Division Division { get; set; }

        /// <summary>1 for a singles belt, 2 for a tag belt. Absent in v2 saves, where 0
        /// means "not recorded" and loads as 1.</summary>
        public int SideSize { get; set; }

        public string Established { get; set; } = "";
        public double Standing { get; set; }
        public bool Retired { get; set; }
        public string? RetiredOn { get; set; }
        public List<TitleReignDto> Lineage { get; set; } = new();
    }

    public class TitleReignDto
    {
        /// <summary>The champion's <see cref="Wrestler.Id"/>, never the wrestler itself.</summary>
        /// <summary>Everyone who held the belt for this reign. Written from v3.</summary>
        public List<string>? Champions { get; set; }

        /// <summary>v2 form: a single holder. Read, never written.</summary>
        public string? Champion { get; set; }

        public int ReignNumber { get; set; }
        public string Won { get; set; } = "";
        public string? Lost { get; set; }
        public string? LastDefended { get; set; }
        public string WonAt { get; set; } = "";
        public string LostAt { get; set; } = "";
        public int Defences { get; set; }
        public bool Vacated { get; set; }
    }

    /// <summary>
    /// The brand structure and its erosion. Rosters are lists of
    /// <see cref="Models.Wrestler.Id"/> for the same reason everything else here is: the
    /// live graph shares wrestler references, and a second copy would break identity.
    /// </summary>
    public class BrandSplitDto
    {
        public bool Active { get; set; }
        public double Integrity { get; set; } = 100;
        public double PermanentErosion { get; set; }
        public int CrossoverCount { get; set; }

        /// <summary>ISO yyyy-MM-dd, or null.</summary>
        public string? StartedOn { get; set; }
        public string? LastDraftOn { get; set; }

        public List<BrandDto> Brands { get; set; } = new();
        public List<CrossoverDto> Crossovers { get; set; } = new();
    }

    public class BrandDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Identity { get; set; } = "";
        public string Colour { get; set; } = "";

        /// <summary>Roster membership, by wrestler id.</summary>
        public List<string> RosterIds { get; set; } = new();

        public List<double> RecentRatings { get; set; } = new();
    }

    public class CrossoverDto
    {
        public string WrestlerId { get; set; } = "";
        public string WrestlerName { get; set; } = "";
        public string HomeBrandName { get; set; } = "";
        public string ShowBrandName { get; set; } = "";
        public string ShowName { get; set; } = "";
        public string Date { get; set; } = "";
        public double Cost { get; set; }
    }

    /// <summary>Per-wrestler mutable state. Structure comes from the embedded roster.</summary>
    public class WrestlerStateDto
    {
        public string Id { get; set; } = "";

        /// <summary>
        /// The attributes as they are now, since they change (Part 2). Absent from saves made
        /// before they did, which take the database's and are aged to the save's year on load.
        /// </summary>
        public AttributesDto? Attributes { get; set; }

        /// <summary>Ceilings, learning speeds, this month's work and the history of levels.</summary>
        public Models.Person.Development? Development { get; set; }

        /// <summary>Retired, or working big shows only (Part 3), ISO dates; absent for neither.</summary>
        public string? RetiredOn { get; set; }
        public string? PartTimeSince { get; set; }

        /// <summary>The running averages a push's rejection reads, and when the crowd turned (Part 5).</summary>
        public double? Favoured { get; set; }
        public double? Warmth { get; set; }
        public string? RejectedSince { get; set; }

        /// <summary>
        /// How worn the character is (<see cref="Engine.CharacterFreshness"/>). Null in a save
        /// from before characters wore, which keeps the roster's value.
        /// </summary>
        public double? Freshness { get; set; }

        /// <summary>
        /// Their booked alignment, now that a turn can change it; null in a save from before
        /// turns, which keeps the roster's. With the turn history and any teasing in progress.
        /// </summary>
        public Alignment? Alignment { get; set; }
        public string? LastTurned { get; set; }
        public int Turns { get; set; }
        public double TurnAnticipation { get; set; }
        public Alignment? TeasedToward { get; set; }
        public string? TeaseSince { get; set; }

        /// <summary>The stock: how over they are.</summary>
        public double Overness { get; set; }

        /// <summary>The flow: which way they are trending.</summary>
        public double Momentum { get; set; }

        /// <summary>Last show they worked, ISO yyyy-MM-dd. Null if they have not yet.</summary>
        public string? LastAppearance { get; set; }

        /// <summary>Out on the road until this date, or absent for somebody at home.</summary>
        public string? TouringUntil { get; set; }

        /// <summary>Gone after a loser-leaves match until this date, or absent.</summary>
        public string? AwayUntil { get; set; }

        /// <summary>
        /// The two ring-condition meters. Absent from saves written before they existed,
        /// which read back as a fresh, sharp roster — the state a new career starts in, so
        /// an old save loads as though nobody had worked yet rather than as a roster of
        /// exhausted rookies.
        /// </summary>
        public double Fatigue { get; set; }
        public double Sharpness { get; set; } = 100;

        /// <summary>
        /// What is keeping them out, and everything they have ever done to themselves.
        /// History is permanent — doc 15's sim implications call it "the most important
        /// detail" — so it is saved in full rather than as a count.
        /// </summary>
        public InjuryDto? Injury { get; set; }
        public List<InjuryDto> InjuryHistory { get; set; } = new();

        /// <summary>
        /// What Overness was called before the stock/flow split. Read only as a fallback so
        /// saves written by earlier builds still open; never written.
        /// </summary>
        public int? Popularity { get; set; }

        /// <summary>Overness, taking the legacy field when a pre-split save omits it.</summary>
        public double ResolvedOverness => Overness > 0 ? Overness : Popularity ?? 0;
    }

    public class ShowDefinitionDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public ShowType Type { get; set; }
        public RecurrenceKind Recurrence { get; set; }
        public DayOfWeek Day { get; set; }
        public WeekOrdinal Ordinal { get; set; }
        public string Venue { get; set; } = "";
        public int? RuntimeMinutes { get; set; }
        public bool Active { get; set; } = true;

        /// <summary>Owning brand, or null for a company-wide show.</summary>
        public string? BrandId { get; set; }
    }

    public class FeudDto
    {
        /// <summary>
        /// v4: every camp in the story. A feud can have more than two — a triangle, or a
        /// faction war — and SideA/SideB below can only name the first two.
        ///
        /// Written alongside them rather than instead of them, so a save from this build
        /// still opens in one that predates multi-party feuds: that build reads the two
        /// sides and loses the third camp, which is wrong but survivable, where an unknown
        /// field would lose the whole feud.
        /// </summary>
        public List<List<string>>? Camps { get; set; }

        /// <summary>The first two camps. Written from v3; absent in v2 saves.</summary>
        public List<string>? SideA { get; set; }
        public List<string>? SideB { get; set; }

        /// <summary>v2 form: one wrestler per side. Read, never written.</summary>
        public string? WrestlerA { get; set; }
        public string? WrestlerB { get; set; }
        public double Heat { get; set; }
        public int MatchCount { get; set; }

        /// <summary>
        /// Freshness state for the pairing — see Feud.RememberedMeetings. Absent from
        /// saves written before match-count decay existed; those fall back to MatchCount
        /// on load, which reads an old feud as fully remembered rather than as brand new.
        /// </summary>
        public double RememberedMeetings { get; set; }

        public string? LastMatchDate { get; set; }

        // ── Decay and resolution. Absent from saves written before A3. ───────

        /// <summary>Last day anything advanced the feud. Null in a pre-A3 save.</summary>
        public string? LastAdvanced { get; set; }

        /// <summary>How far daily decay has already been charged.</summary>
        public string? DecayedTo { get; set; }

        public bool Concluded { get; set; }
        public string? ConcludedOn { get; set; }
        public int MatchesSinceHot { get; set; }
        public int ChaptersSettled { get; set; }
        public double Distrust { get; set; }

        public List<FeudHistoryTag> History { get; set; } = new();

        /// <summary>The ten-level rivalry. Null in saves from before it (docs/rivalries.md).</summary>
        public RivalryDto? Rivalry { get; set; }
    }

    public class RivalryDto
    {
        public double Freshness { get; set; } = 100;
        public RivalryTheme? Theme { get; set; }
        public int UpperHand { get; set; }
        public FanDemand Wants { get; set; }
        public string? WantedSince { get; set; }
        public FanDemand LastDelivered { get; set; }
        public int Peak { get; set; }
        public string? Started { get; set; }
        public double BestStars { get; set; }
        public int Matches { get; set; }
        public int Angles { get; set; }
        public string? WornTo { get; set; }
        public List<RivalryBeat> Recent { get; set; } = new();
        public List<MomentDto> Moments { get; set; } = new();
        public List<RivalryRecordDto> Past { get; set; } = new();
    }

    public class MomentDto
    {
        public string? Date { get; set; }
        public string Text { get; set; } = "";
        public bool Major { get; set; }
    }

    public class RivalryRecordDto
    {
        public List<string> Names { get; set; } = new();
        public RivalryTheme Theme { get; set; }
        public int Peak { get; set; }
        public string? Started { get; set; }
        public string? Ended { get; set; }
        public RivalryEnding Ending { get; set; }
        public string? Winner { get; set; }
        public string? Show { get; set; }
        public double? FinalStars { get; set; }
        public double BestStars { get; set; }
        public int Matches { get; set; }
        public List<MomentDto> Moments { get; set; } = new();
    }

    public class ShowDto
    {
        public string Id { get; set; } = "";
        public string? DefinitionId { get; set; }
        public string Name { get; set; } = "";
        public string Date { get; set; } = "";
        public ShowType Type { get; set; }
        public string Venue { get; set; } = "";
        public string? BrandId { get; set; }
        public int RuntimeMinutes { get; set; }
        public int Attendance { get; set; }

        public List<CardItemDto> Card { get; set; } = new();

        /// <summary>A booked run of towns, on an untelevised date. Null on every other show.</summary>
        public LoopDto? Loop { get; set; }

        /// <summary>
        /// Result summary. Full BeatResult play-by-play is deliberately not persisted —
        /// it is large, and a completed show only needs to report what it did.
        /// </summary>
        public ShowResultDto? Result { get; set; }
    }

    /// <summary>
    /// A booked run of towns. The cast is written by id like every other roster reference, so
    /// a wrestler removed between saves drops off the run rather than resurrecting.
    /// </summary>
    public class LoopDto
    {
        public List<string> Cast { get; set; } = new();
        public int Towns { get; set; } = 3;
        public BeatIntensity Pace { get; set; } = BeatIntensity.Medium;
        public int MinutesPerNight { get; set; } = 12;

        /// <summary>1 for singles, 2 for a tag run. Old saves have no value and read as singles.</summary>
        public int SideSize { get; set; } = 1;

        /// <summary>
        /// Who works tags whatever the default is, by id. **Superseded by
        /// <see cref="Formats"/>**, which says how many a side rather than only that it was
        /// more than one — still read so saves written before trios went in load as what
        /// they meant, never written.
        /// </summary>
        public List<string> InTags { get; set; } = new();

        /// <summary>Anybody on a format of their own: their id and how many a side.</summary>
        public List<LoopSpotDto> Formats { get; set; } = new();
    }

    /// <summary>One wrestler put on a format other than the run's default.</summary>
    public class LoopSpotDto
    {
        public string Wrestler { get; set; } = "";
        public int SideSize { get; set; } = 2;
    }

    public class CardItemDto
    {
        public CardItemKind Kind { get; set; }

        // ── Match ────────────────────────────────────────────────────────────

        /// <summary>
        /// Every side in the match, in booking order. Written from v5 onward.
        ///
        /// The save format predated multi-man matches and never caught up: SideA and SideB
        /// below can only name two, so a saved triple threat or fatal four-way came back as
        /// a two-sided match with its third and fourth camps gone. Combined with the beat's
        /// missing <see cref="BeatDto.Against"/> that made such a card unrunnable — the
        /// finish named a side that was no longer in the plan.
        ///
        /// Written alongside SideA/SideB rather than instead of them, for the same reason
        /// <see cref="FeudDto.Camps"/> is: a save from this build still opens in one that
        /// predates it, reading the two sides and losing the rest, which is wrong but
        /// survivable where an unknown field would lose the whole card item.
        /// </summary>
        public List<MatchSideDto>? Sides { get; set; }

        /// <summary>
        /// Everyone on each side, in booking order. Written from v3 onward.
        /// </summary>
        public List<string>? SideA { get; set; }
        public List<string>? SideB { get; set; }

        /// <summary>Standing team on each side, by <see cref="TagTeamDto.Id"/>, if any.</summary>
        public string? TeamAId { get; set; }
        public string? TeamBId { get; set; }

        /// <summary>Index of the member who takes the opening bell for each side.</summary>
        public int StartingIndexA { get; set; }
        public int StartingIndexB { get; set; }

        /// <summary>
        /// How many each side is still waiting for, when the card is being planned. Null on
        /// every finished match and on every save written before card-first planning, which
        /// is what "as many as are in it" means — see <c>MatchSide.Intended</c>.
        /// </summary>
        public int? IntendedA { get; set; }
        public int? IntendedB { get; set; }

        /// <summary>
        /// v2 form: one wrestler per side. Still read, never written — a v2 card becomes
        /// two sides of one. Kept nullable so a v3 save can omit them entirely.
        /// </summary>
        public string? WrestlerA { get; set; }
        public string? WrestlerB { get; set; }
        public MatchType MatchType { get; set; }

        /// <summary>The gimmick. Absent on older saves, which read back as None.</summary>
        public Stipulation Stipulation { get; set; }

        public string StructureName { get; set; } = "Custom";

        /// <summary>
        /// What the booker asked for, when this match was written from a brief.
        ///
        /// Saved because the engine grades a match against it: a card booked tonight and run
        /// next week would otherwise reload with no promise attached and be scored as though
        /// nobody had said what it was for. Null on a hand-built plan and on every save
        /// written before briefs existed.
        /// </summary>
        public BriefDto? Brief { get; set; }

        public List<BeatDto> Beats { get; set; } = new();

        /// <summary>The championship on the line, by <see cref="TitleDto.Id"/>. Null if none.</summary>
        public string? TitleId { get; set; }

        /// <summary>
        /// Present when this card slot is a battle royal rather than an ordinary match.
        ///
        /// A sub-object rather than a new <see cref="CardItemKind"/>, deliberately: the Kind
        /// drives the show's pacing rules — three matches in a row is a slog — and a Rumble
        /// *is* a match as far as an audience sitting through the card is concerned. It
        /// needs to be told apart when reading a save, not when pacing a show.
        ///
        /// Null on every save written before this existed, so an older file reads back as
        /// exactly what it was.
        /// </summary>
        public RumbleDto? Rumble { get; set; }

        /// <summary>
        /// Present when this card slot is a number drawing for a battle royal booked on a
        /// later show. Kind stays <see cref="CardItemKind.Segment"/>, because a drawing is
        /// a segment to a crowd sitting through it and the pacing rules read Kind.
        ///
        /// Null on every save written before this existed.
        /// </summary>
        public RumbleDrawDto? Draw { get; set; }

        /// <summary>
        /// Whether the booker declared this the blow-off. Absent from pre-A3 saves, which
        /// read as false — correct, since no save written before A3 could have declared one.
        /// </summary>
        public bool IsBlowOff { get; set; }
        public bool Handshake { get; set; }
        public bool LoserLeaves { get; set; }

        // ── Segment ──────────────────────────────────────────────────────────
        public string? SegmentName { get; set; }
        public SegmentType SegmentType { get; set; }
        public SegmentLocation Location { get; set; }
        public bool IsScripted { get; set; } = true;

        /// <summary>How much is written; null in a save from before promos had a form, which reads <see cref="IsScripted"/>.</summary>
        public PromoForm? Form { get; set; }
        public PromoStaging? Staging { get; set; }
        public PromoRegister? Register { get; set; }

        /// <summary>Who the segment turns or teases, by id, and toward what.</summary>
        public string? TurnWho { get; set; }
        public Alignment? TurnTo { get; set; }
        public string? TeaseWho { get; set; }
        public Alignment? TeaseTo { get; set; }
        public List<string> Participants { get; set; } = new();
        public List<SegmentActionDto> Actions { get; set; } = new();
        public List<FeudHistoryTag> HistoryTags { get; set; } = new();
    }

    /// <summary>
    /// One side of a match: who is on it, and the three things the plan remembers about it.
    /// </summary>
    public class MatchSideDto
    {
        public List<string> Members { get; set; } = new();

        /// <summary>Standing team on this side, by <see cref="TagTeamDto.Id"/>, if any.</summary>
        public string? TeamId { get; set; }

        /// <summary>Index of the member who takes the opening bell.</summary>
        public int StartingIndex { get; set; }

        /// <summary>How many this side is still waiting for while the card is planned.</summary>
        public int? Intended { get; set; }
    }

    public class BeatDto
    {
        public BeatType Type { get; set; }
        public BeatControl Control { get; set; }
        public BeatIntensity Intensity { get; set; }
        public BeatDuration Duration { get; set; }
        public WrestlingStyle? StyleHint { get; set; }

        /// <summary>Which member a tag beat brings in. Null tags to the next man round.</summary>
        public int? IncomingIndex { get; set; }

        /// <summary>
        /// Who the beat is worked on — and on the finish, who takes the fall.
        ///
        /// This was missing, and in a multi-man match that made a saved card unrunnable
        /// rather than merely vaguer: MatchPlan.Validate requires the finish of a three- or
        /// four-way to name the side being pinned, so a reloaded triple threat failed with
        /// "a 3-way finish has to say who takes the fall" — telling the player to supply
        /// something they had already supplied.
        ///
        /// Exactly the bug MatchBeat.Clone's own comment records, at a different boundary.
        /// The lesson there was that a field missing from one of these copies is a field
        /// silently dropped, and it went unlearned here for as long as the save format has
        /// existed.
        /// </summary>
        public BeatControl? Against { get; set; }

        // FeudalResonance is deliberately absent, and that is worth a sentence because its
        // absence looks like the same bug. It is not: no production code path has ever set
        // it. BeatLibrary never passes one, ToMatchBeat's parameter is never supplied, and
        // the only non-null assignment in the solution is in MatchEngineTests. Persisting a
        // field nothing writes would be cargo cult. The mechanism it drives is real and
        // tested but unreachable from the builder — see the issue filed alongside this.

        /// <summary>
        /// The job the phase grammar wrote this beat to do, and why. Saved so a card
        /// reopened from a save still explains itself in the editor; a beat added by hand
        /// has neither and reads as unplaced, which is what it is.
        /// </summary>
        public MatchPhase? Phase { get; set; }

        /// <inheritdoc cref="Phase"/>
        public string? Why { get; set; }
    }

    public class SegmentActionDto
    {
        public SegmentActionType ActionType { get; set; }
        public string Performer { get; set; } = "";
        public string? Target { get; set; }
        public string Dialogue { get; set; } = "";
        public double HeatImpact { get; set; }
        public double OvernessImpact { get; set; }
        public double BaseImpact { get; set; }
        public string Label { get; set; } = "";
    }

    public class ShowResultDto
    {
        public double OverallRating { get; set; }
        public double FinalCrowdMood { get; set; }
        public double OverrunPenalty { get; set; }
        public int BookedMinutes { get; set; }
        public int BudgetMinutes { get; set; }
        public List<CardItemResultDto> Items { get; set; } = new();

        /// <summary>Null for a show run before the books were kept.</summary>
        public ShowFinancesDto? Finances { get; set; }

        /// <summary>Null for a show run before the audience had a memory.</summary>
        public AudienceReportDto? Audience { get; set; }
    }

    public class CardItemResultDto
    {
        public string Label { get; set; } = "";
        public CardItemKind Kind { get; set; }
        public int DurationMinutes { get; set; }
        public double Score { get; set; }

        /// <summary>Star rating when the item was a match; null for segments.</summary>
        public double? StarRating { get; set; }

        public List<string> Notes { get; set; } = new();
    }

    /// <summary>What a match was booked to be.</summary>
    public class BriefDto
    {
        public MatchStory Story  { get; set; }
        public MatchScale Length { get; set; }
        public FinishKind Finish { get; set; }
        public int WinningSide   { get; set; }
        public OutsideFactor Outside { get; set; }
        public int Draft { get; set; }

        /// <summary>
        /// The two sides who work together, as a two-element list, or null for a match where
        /// nobody does. A list rather than a tuple because a tuple round-trips through JSON
        /// as `Item1`/`Item2`, which is a shape nobody wants to read in a save file.
        /// </summary>
        public List<int>? Alliance { get; set; }

        public bool AllianceBreaks { get; set; } = true;

        /// <summary>How each side comes out, keyed by side index as a string for JSON.</summary>
        public Dictionary<string, Booking> Bookings { get; set; } = new();
    }

    /// <summary>One injury, on a wrestler's sheet or in their history.</summary>
    public class InjuryDto
    {
        public BodyPart Part { get; set; }
        public string Sustained { get; set; } = "";
        public string ClearedOn { get; set; } = "";
        public int WeeksOut { get; set; }
    }

    /// <summary>One gimmick match type and the last date the promotion ran it.</summary>
    public class StipulationUseDto
    {
        public Stipulation Stipulation { get; set; }
        public DateOnly LastUsed { get; set; }
    }

    /// <summary>A battle royal on a card. Ids, so a wrestler is bound once on load.</summary>
    public class RumbleDto
    {
        /// <summary>
        /// <see cref="Models.Rumble.RumblePlan.Id"/>, so a drawing on another show can find
        /// this one. Empty on saves written before drawings existed — nothing pointed at a
        /// Rumble then, so a fresh id on load loses nothing.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>The field, in entry order.</summary>
        public List<RumbleEntrantDto> Field { get; set; } = new();

        public int EntryIntervalSeconds { get; set; } = 90;
        public string? WinnerId { get; set; }
        public string? Stakes { get; set; }
        public List<RumbleMomentDto> Moments { get; set; } = new();
    }

    public class RumbleEntrantDto
    {
        public string WrestlerId { get; set; } = "";
        public int Number { get; set; } = 1;
        public bool IsSurprise { get; set; }

        /// <summary>The drawing already told the crowd this number. False on older saves.</summary>
        public bool NumberAnnounced { get; set; }
    }

    /// <summary>A number drawing on a card, pointing at the match it draws for by id.</summary>
    public class RumbleDrawDto
    {
        public string RumbleId { get; set; } = "";
        public string RumbleLabel { get; set; } = "the Rumble";
        public List<string> Cast { get; set; } = new();
        public string? HostId { get; set; }
        public List<string> Rigged { get; set; } = new();
    }

    public class RumbleMomentDto
    {
        public RumbleMomentKind Kind { get; set; }
        public List<string> Cast { get; set; } = new();
        public double At { get; set; } = 0.5;
    }

}
