using WrestlingSim.Engine;
using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.World;

namespace WrestlingSim.Web.Services;

public enum Screen
{
    // Outside a save
    Landing,
    NewSave,

    // Inside a save
    Dashboard,
    Calendar,
    Roster,
    Contracts,
    Rivals,
    Feuds,
    Titles,
    Shows,
    Brands,
    BookShow,
    Profile,
    Stories,
    Rival,
    News,
    Business,
    Television,

    // Exhibition — the old sandbox, kept for trying the engine without a career
    Exhibition,
    Match,
    Segment,
    Show,
    Rumble
}

public enum AppMode { Landing, Career, Exhibition }

/// <summary>Which of the talent table's views is showing.</summary>
public enum TalentView { Yours, Market, Everyone }

/// <summary>
/// The app's whole state: which mode we are in, the career if there is one, and the
/// roster every mode reads from.
///
/// Before this existed the game had no notion of being inside a save, which meant it had
/// no clock, and without a clock nothing that decays — heat, freshness, momentum — could
/// be expressed. Everything hangs off <see cref="Career"/> now.
/// </summary>
public class GameState
{
    private readonly SaveStore _saves;

    /// <summary>Feuds for exhibition mode, so sandbox booking never touches a career.</summary>
    private readonly FeudBook _exhibitionFeuds = new();

    /// <summary>Belts for exhibition mode. Always empty — sandbox matches carry no stakes.</summary>
    private readonly TitleRegistry _exhibitionTitles = new();

    /// <summary>
    /// Standing teams formed in exhibition, so sandbox booking never touches a career.
    ///
    /// The same shape as <see cref="_exhibitionFeuds"/>, and it should have been there from
    /// the start: the builder offers "Make them a standing team" in every tag match, reads
    /// `Career.Teams` to store it, and exhibition has no career — so ticking that box and
    /// running the match threw a NullReferenceException out of FormTeam and took the whole
    /// app down with the Blazor error bar. Three clicks from the exhibition menu.
    /// </summary>
    private readonly List<TagTeam> _exhibitionTeams = new();

    public GameState(SaveStore saves) => _saves = saves;

    // ── Roster ───────────────────────────────────────────────────────────────

    /// <summary>The shipped roster, loaded once. A career binds its own copy against this.</summary>
    public List<Wrestler> BaseRoster { get; private set; } = new();

    public bool Loaded { get; private set; }
    public string? LoadError { get; private set; }

    // ── Mode ─────────────────────────────────────────────────────────────────

    public Career? Career { get; private set; }
    public Screen Current { get; private set; } = Screen.Landing;

    public AppMode Mode => Current switch
    {
        Screen.Landing or Screen.NewSave => AppMode.Landing,
        Screen.Exhibition or Screen.Match or Screen.Segment or Screen.Show => AppMode.Exhibition,
        // Roster and Feuds are shared. With no career open they are exhibition's — this said
        // "career" for any screen not named above, so opening the roster from exhibition
        // swapped the top bar for the career's tabs, and its Home said no career was open.
        _ => Career != null ? AppMode.Career : AppMode.Exhibition
    };

    public bool InCareer => Career != null;

    /// <summary>
    /// Where "back" goes. Roster and Feuds are shared between career and exhibition, so
    /// they cannot hard-code a destination.
    /// </summary>
    public Screen HomeScreen => Career != null
        ? Screen.Dashboard
        : Mode == AppMode.Exhibition ? Screen.Exhibition : Screen.Landing;

    /// <summary>The show currently being booked or reviewed. Career mode only.</summary>
    public ScheduledShow? ActiveShow { get; private set; }

    /// <summary>
    /// A draft in progress, or null. Held here rather than on the screen so a stray
    /// navigation does not silently throw away a half-finished draft.
    /// </summary>
    public DraftBoard? DraftInProgress { get; private set; }

    /// <summary>The most recent completed draft, for the screen to report.</summary>
    public DraftOutcome? LastDraft { get; private set; }

    /// <summary>Saves found in this browser, refreshed on landing.</summary>
    public List<SaveSlot> Slots { get; private set; } = new();

    public string? SaveMessage { get; private set; }
    public bool StorageBlocked => _saves.StorageAvailable == false;

    public event Action? Changed;

    // ── Roster / feuds the screens read ──────────────────────────────────────

    public List<Wrestler> Roster => Career?.Roster ?? BaseRoster;

    /// <summary>
    /// Who the pickers offer: everybody in an exhibition, and in a career whoever the player
    /// could put on a card today (<see cref="Career.PlayerCanBook"/>). In a world of
    /// thousands, most of the world is signed elsewhere or works in another region.
    /// </summary>
    public List<Wrestler> Bookable => Career?.PlayerCanBook() ?? BaseRoster;
    public FeudBook FeudBook => Career?.FeudBook ?? _exhibitionFeuds;

    /// <summary>Standing teams, from the career if there is one and from the sandbox if not.</summary>
    public List<TagTeam> Teams => Career?.Teams ?? _exhibitionTeams;

    /// <summary>The standing team these exact members are, if they are one.</summary>
    public TagTeam? TeamFor(IEnumerable<Wrestler> members)
    {
        var set = members.ToList();
        if (set.Count < 2) return null;

        return Teams.FirstOrDefault(t =>
            t.IsActive && t.Members.Count == set.Count && set.All(t.Contains));
    }

    /// <summary>
    /// Who has worked a match in this sandbox session, most recent first. Exhibition's
    /// answer to the career's "who was on the last card" — see <see cref="RecentlyBooked"/>.
    /// </summary>
    private readonly List<Wrestler> _recentlyBooked = new();

    /// <summary>How many matches back the picker still calls somebody recently booked.</summary>
    private const int RecentMemory = 12;

    /// <summary>Records that these wrestlers have just worked. Career mode reads the card.</summary>
    public void NoteBooked(IEnumerable<Wrestler> wrestlers)
    {
        if (Career is not null) return;

        foreach (var w in wrestlers)
        {
            _recentlyBooked.Remove(w);
            _recentlyBooked.Insert(0, w);
        }

        if (_recentlyBooked.Count > RecentMemory)
            _recentlyBooked.RemoveRange(RecentMemory, _recentlyBooked.Count - RecentMemory);
    }
    public int ActiveFeudCount => FeudBook.All.Count;
    public IEnumerable<Wrestler> RosterByOverness => Roster.OrderByDescending(w => w.Overness);

    // ── What the booking suggestions need ────────────────────────────────────
    //
    // Both of these were private to RosterPicker, which meant the segment builder could not
    // rank its cast the way the match builder ranks a corner without copying them. They are
    // questions about the career rather than about a component, so they live here and there
    // is one of each.

    /// <summary>Whoever this wrestler has a standing tag team with, or null.</summary>
    public Wrestler? StandingPartnerOf(Wrestler w) =>
        // Teams, not Career.Teams: a team formed in the sandbox is still a team, and
        // reading it off the career meant the picker's "Suggested" band was dead in
        // exhibition however many teams the player had made there.
        Teams.FirstOrDefault(t => t.IsActive && t.Contains(w))
             ?.Members.FirstOrDefault(m => m != w);

    private HashSet<Wrestler>? _lastCardCast;

    /// <summary>
    /// Who was on the most recent completed card.
    ///
    /// Cached, because the picker re-ranks the whole roster on every keystroke and this walks
    /// a show's card to answer. <see cref="Notify"/> drops the cache, which is the one place
    /// anything in the career changes.
    /// </summary>
    public IReadOnlySet<Wrestler> RecentlyBooked =>
        _lastCardCast ??= Career is { } career
            ? career.Completed
                    .OrderByDescending(s => s.Date)
                    .Take(1)
                    .SelectMany(s => s.Card)
                    .OfType<BookedMatch>()
                    .SelectMany(m => m.Plan.AllParticipants)
                    .ToHashSet()
            // Outside a career this returned an empty set, so the picker's "Recently booked"
            // band could never fire in exhibition — and a sandbox session does have this
            // history, it just has no card to read it off. NoteBooked keeps it.
            : _recentlyBooked.ToHashSet();

    // ── Brands ───────────────────────────────────────────────────────────────

    /// <summary>The split, or an inert one outside a career so screens can read it safely.</summary>
    public BrandSplit Split => Career?.Brands ?? _noSplit;

    private readonly BrandSplit _noSplit = new();

    public bool IsSplit => Career?.Brands.Active == true;

    /// <summary>The brand running the show currently open, or null for a company-wide date.</summary>
    public Brand? BookingBrand =>
        Career is { } career && ActiveShow is { } show ? career.BrandOfShow(show) : null;

    /// <summary>
    /// Whether booking this person on the show currently open would be a crossover. The
    /// booking screens ask this per name, so the cost is visible at the point of choosing
    /// rather than after the show has run.
    /// </summary>
    public bool IsCrossover(Wrestler wrestler) => Split.IsCrossover(wrestler, BookingBrand);

    public Brand? BrandOf(Wrestler wrestler) => IsSplit ? Split.BrandOf(wrestler) : null;

    // ── Startup ──────────────────────────────────────────────────────────────

    public async Task InitialiseAsync()
    {
        if (Loaded) return;

        try
        {
            // Straight out of the engine assembly — no HTTP, so this works at any sub-path.
            BaseRoster = DataLoaders.LoadEmbeddedWrestlers();

            if (BaseRoster.Count < 2)
                LoadError = $"Only {BaseRoster.Count} wrestler(s) loaded — need at least two to book anything.";
        }
        catch (Exception ex)
        {
            LoadError = $"Could not load the roster: {ex.Message}";
        }

        Loaded = true;
        Notify();

        await _saves.ProbeStorageAsync();
        await RefreshSlotsAsync();
    }

    public async Task RefreshSlotsAsync()
    {
        Slots = await _saves.ListAsync();
        Notify();
    }

    // ── Career lifecycle ─────────────────────────────────────────────────────

    public async Task StartCareerAsync(
        string promotionName,
        PromotionTier tier,
        DateOnly startDate,
        IEnumerable<ShowDefinition>? shows = null,
        WorldChoice? world = null,
        Region? region = null)
    {
        var promotion = new Promotion
        {
            Name = string.IsNullOrWhiteSpace(promotionName) ? "New Promotion" : promotionName.Trim(),
            Tier = tier,
            Region = region
        };

        var career = new Career
        {
            Promotion   = promotion,
            StartDate   = startDate,
            CurrentDate = startDate,
            // A career owns its own roster instances, so career popularity changes never
            // leak into exhibition mode or into another save opened in the same session.
            Roster = DataLoaders.LoadEmbeddedWrestlers()
        };

        // The world's people: the database topped up, or generated throughout.
        if (world is not null)
        {
            await PreparingAsync($"Making {WorldShape.Population(world.Size):N0} wrestlers…", 0, 1);
            World.Populate(career, world, DataLoaders.LoadEmbeddedWrestlers());
        }

        // Not a roster of razor-sharp wrestlers. Everybody opens where a weekly schedule
        // would have settled them, which is what they have been doing — a spread from the low
        // sixties to the high eighties, nobody rusty and nobody finished. See
        // RingCondition.OpeningSharpness for why a roster at the ceiling makes the road
        // worthless in the booker's first months.
        foreach (var wrestler in career.Roster)
            wrestler.Sharpness = RingCondition.OpeningSharpness(RingCondition.SelfMaintenance(
                wrestler.Mental?.Psychology ?? 70, wrestler.Mental?.RingIQ ?? 70));

        // Which pairs click is different in every new game.
        career.FeudBook.Salt = career.Id;

        career.OpenBooks(startDate);

        // Everybody's ceilings and learning speeds, read or drawn (Growth). A real person's
        // numbers are as of 2026; a career set in another year moves them to it first.
        Growth.Begin(career);

        // Who the promotion opens with, and who it is up against. Everybody signs from one
        // shared roster, biggest promotion first — see World.Open. A custom database will be
        // another source.
        if (world is null) World.Open(career, startDate);
        else
        {
            await PreparingAsync("Opening the promotions…", 0, 1);
            World.Open(career, startDate, world);

            // Every promotion's first look at the market, done now rather than on the first
            // Advance: in a big world it is the dearest week there is (World.PlanOpening).
            foreach (var (done, of) in World.PlanOpening(career))
                if (done % 4 == 0 || done == of)
                    await PreparingAsync("Promotions are signing their opening rosters…", done, of);
        }
        Preparing = null;

        career.ShowDefinitions.AddRange(shows ?? DefaultSlate(promotion));
        career.MaterialiseSchedule();

        // A world title, a secondary title and a women's world title — doc 21 §2's ideal
        // count, and exactly the attention the audience has. The fourth belt is the
        // player's decision, and it costs.
        career.Titles.SeedDefaults(promotion.Name, startDate);

        // The tag division does not start from nothing either. A handful of the roster
        // already read to the audience as acts rather than as pairs — see TagTeamSeed.
        career.Teams.AddRange(TagTeamSeed.SeedDefaults(career.Roster, startDate));

        Career = career;
        ActiveShow = null;
        Current = Screen.Dashboard;

        await SaveAsync();
        Notify();
    }

    /// <summary>
    /// The slate a promotion of this tier would plausibly run, used to pre-fill the
    /// opening wizard so it starts from something sensible rather than a blank form.
    /// </summary>
    public static List<ShowDefinition> DefaultSlate(Promotion promotion)
    {
        var slate = new List<ShowDefinition>();

        if (promotion.HasTelevision)
        {
            slate.Add(new ShowDefinition
            {
                Name = $"{promotion.Name} Weekly",
                Type = ShowType.Television,
                Recurrence = RecurrenceKind.Weekly,
                Day = DayOfWeek.Monday
            });

            // And a road date, because a promotion with television still tours — and because
            // without one the house show loop is a feature nobody would ever find. The
            // sharpness meter says most of a roster needs more than one match a week; this is
            // the date those matches happen on. A booker who does not want it deletes it.
            slate.Add(new ShowDefinition
            {
                Name = $"{promotion.Name} Live",
                Type = ShowType.HouseShow,
                Recurrence = RecurrenceKind.Weekly,
                Day = DayOfWeek.Saturday
            });
        }
        else
        {
            // No television, so the live date is the business.
            slate.Add(new ShowDefinition
            {
                Name = $"{promotion.Name} Live",
                Type = ShowType.HouseShow,
                Recurrence = RecurrenceKind.Monthly,
                Day = DayOfWeek.Saturday,
                Ordinal = WeekOrdinal.First
            });
        }

        slate.Add(new ShowDefinition
        {
            Name = "Premium Event",
            Type = ShowType.PremiumEvent,
            Recurrence = RecurrenceKind.Monthly,
            Day = DayOfWeek.Saturday,
            Ordinal = WeekOrdinal.Last
        });

        return slate;
    }

    // ── Show definitions ─────────────────────────────────────────────────────

    public async Task AddShowDefinitionAsync(ShowDefinition definition)
    {
        if (Career == null) return;

        Career.ShowDefinitions.Add(definition);
        Career.MaterialiseSchedule();

        await SaveAsync();
        Notify();
    }

    /// <summary>Applies an edited definition to the calendar and persists.</summary>
    public async Task ResyncShowDefinitionAsync(ShowDefinition definition)
    {
        if (Career == null) return;

        Career.ResyncDefinition(definition);
        await SaveAsync();
        Notify();
    }

    public async Task RetireShowDefinitionAsync(ShowDefinition definition)
    {
        if (Career == null) return;

        Career.RetireDefinition(definition);
        await SaveAsync();
        Notify();
    }

    public async Task ReviveShowDefinitionAsync(ShowDefinition definition)
    {
        if (Career == null) return;

        definition.Active = true;
        Career.MaterialiseSchedule();

        await SaveAsync();
        Notify();
    }

    public async Task DeleteShowDefinitionAsync(ShowDefinition definition)
    {
        if (Career == null) return;

        Career.RetireDefinition(definition);
        Career.ShowDefinitions.Remove(definition);

        await SaveAsync();
        Notify();
    }

    public async Task LoadCareerAsync(string key)
    {
        // A career binds against its own roster instances for the same isolation reason
        // as StartCareerAsync.
        var roster = DataLoaders.LoadEmbeddedWrestlers();
        var career = await _saves.LoadAsync(key, roster);

        if (career == null)
        {
            SaveMessage = _saves.LastError ?? "That save could not be opened.";
            Notify();
            return;
        }

        Career = career;
        ActiveShow = null;
        Current = Screen.Dashboard;
        SaveMessage = null;
        Notify();
    }

    public async Task ImportCareerAsync(string json)
    {
        var roster = DataLoaders.LoadEmbeddedWrestlers();
        var career = _saves.Import(json, roster);

        if (career == null)
        {
            SaveMessage = _saves.LastError ?? "That file could not be imported.";
            Notify();
            return;
        }

        Career = career;
        ActiveShow = null;
        Current = Screen.Dashboard;
        SaveMessage = "Save imported.";

        await SaveAsync();
        Notify();
    }

    public async Task SaveAsync()
    {
        if (Career == null) return;

        bool ok = await _saves.SaveAsync(Career);
        SaveMessage = ok ? null : _saves.LastError;
        Notify();
    }

    public async Task ExportAsync()
    {
        if (Career == null) return;
        await _saves.ExportAsync(Career);
        SaveMessage = _saves.LastError;
        Notify();
    }

    public async Task DeleteSaveAsync(string key)
    {
        await _saves.DeleteAsync(key);
        await RefreshSlotsAsync();
    }

    public async Task ExitToLandingAsync()
    {
        if (Career != null) await SaveAsync();

        Career = null;
        ActiveShow = null;
        Current = Screen.Landing;
        await RefreshSlotsAsync();
    }

    public void EnterExhibition()
    {
        Career = null;
        ActiveShow = null;
        Current = Screen.Exhibition;
        Notify();
    }

    // ── Time ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Advances the clock. Refuses while a show is due — the calendar is a commitment,
    /// which is what makes scheduling a decision rather than a note.
    /// </summary>
    public async Task AdvanceAsync(int days = 1)
    {
        if (Career == null || Career.HasShowDue) return;

        for (int i = 0; i < days; i++)
            if (!Career.AdvanceOneDay()) break;

        await SaveAsync();
        Notify();
    }

    public async Task AdvanceToNextShowAsync()
    {
        if (Career == null || Career.HasShowDue) return;

        Career.AdvanceToNextShow();
        await SaveAsync();
        Notify();
    }

    // ── Shows ────────────────────────────────────────────────────────────────

    public void OpenShow(ScheduledShow show)
    {
        ActiveShow = show;
        Current = Screen.BookShow;
        Notify();
    }

    /// <summary>
    /// The rivalry the booker asked to put on the show being opened. The show screen turns it
    /// into a match and clears it.
    /// </summary>
    public WrestlingSim.Models.MatchPlan.Feud? RivalryToBook { get; set; }

    public void BookRivalry(WrestlingSim.Models.MatchPlan.Feud feud, ScheduledShow show)
    {
        RivalryToBook = feud;
        OpenShow(show);
    }

    public async Task ScheduleShowAsync(string name, DateOnly date, ShowType type, string venue = "")
    {
        if (Career == null) return;

        var show = Career.Schedule(name, date, type, venue);
        await SaveAsync();
        OpenShow(show);
    }

    public async Task CancelShowAsync(ScheduledShow show)
    {
        if (Career == null) return;

        Career.Cancel(show);
        if (ActiveShow == show) ActiveShow = null;

        await SaveAsync();
        Notify();
    }

    /// <summary>
    /// Runs a booked show, keeps its result, and moves the clock to its date so the
    /// calendar and the world stay in step.
    /// </summary>
    public async Task RunShowAsync(ScheduledShow show)
    {
        if (Career == null || show.HasRun) return;

        // Sells the house, runs the card and the road, banks the takings. Lives in Core so
        // the order between them — the house sold before the bell, reputation moved after
        // it — is tested rather than trusted. Refuses a card with a match nobody has cast.
        if (Career.RunShow(show) is null) return;

        ActiveShow = show;
        await SaveAsync();
        Notify();
    }

    // ── Contracts ────────────────────────────────────────────────────────────

    /// <summary>
    /// Offers a guarantee. Accepted and not pending: signed. Accepted and pending: lodged with a
    /// wrestler still under contract elsewhere. The note says which, or why it was refused.
    /// </summary>
    public async Task<(bool Accepted, bool Pending, string? Note)> SignAsync(Wrestler w, decimal annual, int years)
    {
        if (Career == null) return (false, false, "No career open.");
        var result = Career.Sign(w, annual, years);
        if (result.Accepted) { await SaveAsync(); Notify(); }
        return (result.Accepted, result.Pending, result.Reason);
    }

    /// <summary>Lets somebody go. Returns what it cost.</summary>
    public async Task<decimal> ReleaseAsync(Wrestler w)
    {
        if (Career == null) return 0m;
        var paid = Career.Release(w);
        await SaveAsync();
        Notify();
        return paid;
    }

    public async Task MakeRegularAsync(Wrestler w)
    {
        if (Career == null) return;
        Career.MakeRegular(w);
        await SaveAsync();
        Notify();
    }

    // ── Titles ───────────────────────────────────────────────────────────────

    public TitleRegistry Titles => Career?.Titles ?? _exhibitionTitles;

    /// <summary>
    /// Introduces a belt. Deliberately routed through the registry so the dilution is
    /// recalculated and every other title on the books immediately reads lower.
    /// </summary>
    public async Task CreateTitleAsync(
        string name, TitleTier tier, Division division, int sideSize = 1)
    {
        if (Career == null) return;

        Career.Titles.Create(name, tier, division, Career.CurrentDate, sideSize);
        await SaveAsync();
        Notify();
    }

    // ── Brand split ──────────────────────────────────────────────────────────

    /// <summary>
    /// Divides the roster. The brands arrive with their rosters already picked, and any
    /// show definition the player has assigned keeps its assignment.
    ///
    /// Nothing here checks whether the roster is deep enough. Doc 22 §3.6 says a viable
    /// split wants 60–80 performers, and the screen says so plainly — but splitting too
    /// early is a thing promotions genuinely do, so the game lets the player do it.
    /// </summary>
    public async Task BeginSplitAsync(IEnumerable<Brand> brands)
    {
        if (Career == null) return;

        Career.BeginSplit(brands);
        await SaveAsync();
        Notify();
    }

    public async Task EndSplitAsync()
    {
        if (Career == null) return;

        Career.EndSplit();
        DraftInProgress = null;
        LastDraft = null;

        await SaveAsync();
        Notify();
    }

    public async Task RetireTitleAsync(Title title)
    {
        if (Career == null) return;

        Career.Titles.Retire(title, Career.CurrentDate);
        await SaveAsync();
        Notify();
    }

    public async Task AssignToBrandAsync(Wrestler wrestler, Brand? brand)
    {
        if (Career == null) return;

        Career.Brands.Assign(wrestler, brand);
        await SaveAsync();
        Notify();
    }

    public async Task ReviveTitleAsync(Title title)
    {
        if (Career == null) return;

        Career.Titles.Revive(title);
        await SaveAsync();
        Notify();
    }

    /// <summary>
    /// Hands a recurring show to a brand, or to nobody. Future dates that have not been
    /// booked follow it; anything already booked or run keeps the brand it ran under.
    /// </summary>
    public async Task SetShowBrandAsync(ShowDefinition definition, string? brandId)
    {
        if (Career == null) return;

        definition.BrandId = brandId;

        foreach (var show in Career.Shows.Where(s =>
                     s.DefinitionId == definition.Id
                     && !s.HasRun && !s.IsBooked && s.Date >= Career.CurrentDate))
            show.BrandId = brandId;

        await SaveAsync();
        Notify();
    }

    public async Task VacateTitleAsync(Title title, string reason = "Vacated")
    {
        if (Career == null || title.IsVacant) return;

        TitleEconomy.Vacate(title, Career.CurrentDate, reason);
        await SaveAsync();
        Notify();
    }

    // ── The draft ────────────────────────────────────────────────────────────

    public void StartDraft(int? seed = null)
    {
        if (Career == null || !Career.Brands.Active) return;

        DraftInProgress = DraftBoard.Create(Career, seed);
        LastDraft = null;
        Notify();
    }

    public void DraftPick(Wrestler wrestler)
    {
        DraftInProgress?.Pick(wrestler);
        Notify();
    }

    public void DraftAutoPick()
    {
        DraftInProgress?.AutoPick();
        Notify();
    }

    public void DraftAutoComplete()
    {
        DraftInProgress?.AutoComplete();
        Notify();
    }

    public void CancelDraft()
    {
        DraftInProgress = null;
        Notify();
    }

    /// <summary>Commits a completed draft. Refuses a partial one — a half-drafted roster is not a roster.</summary>
    public async Task CompleteDraftAsync()
    {
        if (Career == null || DraftInProgress is not { Complete: true } board) return;

        LastDraft = Draft.Apply(Career, board);
        DraftInProgress = null;

        await SaveAsync();
        Notify();
    }


    public void ClearDraftReport()
    {
        LastDraft = null;
        Notify();
    }

    // ── Navigation ───────────────────────────────────────────────────────────

    /// <summary>The wrestler the profile screen is showing.</summary>
    public Wrestler? ProfileOf { get; private set; }

    /// <summary>Where the profile's back link returns to.</summary>
    public Screen ProfileReturn { get; private set; } = Screen.Roster;

    /// <summary>
    /// Opens somebody's profile from wherever their name was. Every name in the app that a
    /// booker might want to know more about goes through here, so "who is this" is one
    /// click from anywhere rather than a trip to the roster and a search.
    /// </summary>
    public void OpenProfile(Wrestler wrestler)
    {
        if (Current != Screen.Profile) ProfileReturn = Current;
        ProfileOf = wrestler;
        Go(Screen.Profile);
    }

    /// <summary>The rival promotion the rival page is showing.</summary>
    public RivalPromotion? ViewingRival { get; private set; }

    public void OpenRival(RivalPromotion rival)
    {
        ViewingRival = rival;
        Go(Screen.Rival);
    }

    /// <summary>Which view of the talent table is open. Kept here so the tabs above it can set it.</summary>
    public TalentView TalentView { get; private set; } = TalentView.Yours;

    public void GoTalent(TalentView view)
    {
        TalentView = view;
        Go(Screen.Roster);
    }

    public void Go(Screen screen)
    {
        // Leaving the booking screen drops the active show so returning to it later
        // always comes through the calendar with a deliberate choice of date.
        if (screen != Screen.BookShow) ActiveShow = null;

        Current = screen;
        Notify();
    }

    public void ClearMessage()
    {
        SaveMessage = null;
        Notify();
    }

    /// <summary>What a long job is doing, and how far it has got; null when nothing is.</summary>
    public (string What, int Done, int Of)? Preparing { get; private set; }

    /// <summary>Says how far a long job has got and gives the browser a moment to show it.</summary>
    private async Task PreparingAsync(string what, int done, int of)
    {
        Preparing = (what, done, of);
        Notify();
        await Task.Delay(1);
    }

    public void Notify()
    {
        // Anything at all may have moved, so the derived caches go.
        _lastCardCast = null;
        Changed?.Invoke();
    }
}
