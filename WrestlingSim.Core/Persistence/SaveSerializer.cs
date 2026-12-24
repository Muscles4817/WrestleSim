using System.Text.Json;
using System.Text.Json.Serialization;
using WrestlingSim.Engine;
using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.World;

// Both of these live in a namespace of the same name, so the bare name resolves to
// the namespace. Alias them so the code below can read naturally.
using MatchPlanModel = WrestlingSim.Models.MatchPlan.MatchPlan;
using SegmentModel = WrestlingSim.Models.Segment.Segment;
using WrestlingSim.Models.Rumble;
using RumblePlanModel = WrestlingSim.Models.Rumble.RumblePlan;
using SegmentActionModel = WrestlingSim.Models.Segment.SegmentAction;

namespace WrestlingSim.Persistence
{
    /// <summary>
    /// Converts a live <see cref="Career"/> to and from its serialisable form.
    ///
    /// Loading takes the roster it should bind against, because the save stores people by
    /// id rather than by value. Anyone in the save who is not in the supplied roster is
    /// dropped, and anything referring to them is dropped with them — a save must never
    /// resurrect a half-built wrestler.
    /// </summary>
    public static class SaveSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };

        // ── Text ─────────────────────────────────────────────────────────────

        public static string ToJson(Career career, bool indented = false) =>
            JsonSerializer.Serialize(ToDto(career), new JsonSerializerOptions(Options) { WriteIndented = indented });

        /// <summary>
        /// Rebuilds a career from JSON. Throws <see cref="SaveLoadException"/> for anything
        /// a caller could reasonably show the player, rather than a raw JSON exception.
        /// </summary>
        public static Career FromJson(string json, IReadOnlyList<Wrestler> roster)
        {
            SaveGame? dto;
            try
            {
                dto = JsonSerializer.Deserialize<SaveGame>(json, Options);
            }
            catch (JsonException ex)
            {
                throw new SaveLoadException("That file is not a readable save.", ex);
            }

            if (dto == null)
                throw new SaveLoadException("That save file is empty.");

            if (dto.Version > SaveGame.CurrentVersion)
                throw new SaveLoadException(
                    $"That save was made by a newer version of the game (save v{dto.Version}, " +
                    $"this build reads v{SaveGame.CurrentVersion}).");

            return FromDto(dto, roster);
        }

        // ── Career → DTO ─────────────────────────────────────────────────────

        public static SaveGame ToDto(Career career) => new()
        {
            Version       = SaveGame.CurrentVersion,
            CareerId      = career.Id,
            PromotionName = career.Promotion.Name,
            Tier          = career.Promotion.Tier,
            CurrentDate   = Iso(career.CurrentDate),
            StartDate     = Iso(career.StartDate),
            LastPlayedUtc = career.LastPlayedUtc,

            Generated = career.Roster.Any(w => w.IsGenerated) ? career.Roster.Where(w => w.IsGenerated).ToList() : null,
            World     = career.WorldChoice is { } wc ? new WorldChoiceDto { Size = wc.Size, Source = wc.Source, Seed = wc.Seed } : null,
            Region    = career.Promotion.Region,
            PopulationTarget = career.PopulationTarget,
            CreativeLevel    = career.Promotion.CreativeLevel,
            PromoNotes       = career.PromoNotes.Count > 0 ? new Dictionary<string, Models.World.PromoNote>(career.PromoNotes) : null,

            // Only state that actually changes. Everything else comes from the roster. Not rounded:
            // the day after a reload has to be the same day it would have been
            // (PlannerTests.WhatItWantsAndWhatItDecidedSurviveASave), and a third decimal of
            // overness was enough to tip a rival's decision once characters priced results.
            Wrestlers = career.Roster
                .Select(w => new WrestlerStateDto
                {
                    Id             = w.Id,
                    Attributes     = w.Development is null ? null : new AttributesDto
                    {
                        Ring = [w.RingSkills.HighFlyer, w.RingSkills.Grappler, w.RingSkills.Powerhouse,
                                w.RingSkills.Technical, w.RingSkills.Brawler, w.RingSkills.Striker],
                        Body = [w.Physical.Strength, w.Physical.Speed, w.Physical.Agility, w.Physical.Stamina],
                        Mind = [w.Mental.Psychology, w.Mental.Selling, w.Mental.RingIQ],
                        Charisma = w.Charisma
                    },
                    // Generated people carry theirs in the whole-wrestler copy.
                    Development    = w.IsGenerated ? null : w.Development,
                    RetiredOn      = w.RetiredOn is { } r ? Iso(r) : null,
                    PartTimeSince  = w.PartTimeSince is { } pt ? Iso(pt) : null,
                    Favoured       = w.Favoured,
                    Warmth         = w.Warmth,
                    RejectedSince  = w.RejectedSince is { } rj ? Iso(rj) : null,
                    Freshness      = w.Gimmick is { } gim ? gim.Freshness : null,
                    Alignment      = w.Gimmick?.NaturalAlignment,
                    LastTurned     = w.LastTurned is { } turned ? Iso(turned) : null,
                    Turns          = w.Turns,
                    TurnAnticipation = w.TurnAnticipation,
                    TeasedToward   = w.TeasedToward,
                    TeaseSince     = w.TeaseSince is { } teased ? Iso(teased) : null,
                    Overness       = w.Overness,
                    Momentum       = w.Momentum,
                    LastAppearance = w.LastAppearance is { } seen ? Iso(seen) : null,
                    TouringUntil   = w.TouringUntil is { } road ? Iso(road) : null,
                    AwayUntil      = w.AwayUntil is { } gone ? Iso(gone) : null,
                    Fatigue        = w.Fatigue,
                    Sharpness      = w.Sharpness,
                    Injury         = ToDto(w.Injury),
                    InjuryHistory  = w.InjuryHistory.Select(ToDto).OfType<InjuryDto>().ToList()
                })
                .ToList(),

            ShowDefinitions = career.ShowDefinitions.Select(d => new ShowDefinitionDto
            {
                Id             = d.Id,
                Name           = d.Name,
                Type           = d.Type,
                Recurrence     = d.Recurrence,
                Day            = d.Day,
                Ordinal        = d.Ordinal,
                Venue          = d.Venue,
                RuntimeMinutes = d.RuntimeMinutes,
                Active         = d.Active,
                BrandId        = d.BrandId
            }).ToList(),

            Brands = ToDto(career.Brands),
            Television = career.Television is { } tv ? ToDto(tv) : null,
            Contracts = career.Contracts.Select(ToDto).ToList(),
            Rivals = career.Rivals.Select(r => new RivalDto
            {
                Id          = r.Id,
                Name        = r.Name,
                Tier        = r.Promotion.Tier,
                Region      = r.Promotion.Region,
                Motive      = r.Motive,
                CreativeLevel = r.Promotion.CreativeLevel,
                Cash        = r.Books.Cash,
                OpeningCash = r.Books.OpeningCash,
                Reputation  = Math.Round(r.Books.Reputation, 4),
                Television  = r.Television is { } rtv ? ToDto(rtv) : null,
                Contracts   = r.Contracts.Select(ToDto).ToList(),
                Audience    = ToDto(r.Audience),
                Feuds       = ToDto(r.Feuds),
                Titles      = ToDto(r.Titles),
                NextShow    = Iso(r.NextShow),
                Folded      = r.Folded is { } f ? Iso(f) : null,
                Objective   = r.Objective,
                Disposition = r.Disposition,
                Favourites  = r.Favourites.Count > 0 ? new List<string>(r.Favourites) : null,
                QuietAs     = r.QuietAs,
                Direction   = r.Direction,
                QuietBest   = r.QuietBest,
                QuietHeadliners = r.QuietHeadliners,
                Stipulations = r.Stipulations.LastUsed.Count == 0 ? null : r.Stipulations.LastUsed.OrderBy(kv => kv.Key)
                    .Select(kv => new StipulationUseDto { Stipulation = kv.Key, LastUsed = kv.Value }).ToList(),
                Competence  = r.Competence,
                QuietSince  = r.QuietSince is { } q ? Iso(q) : null,
                Decisions   = r.Decisions.Select(d => new RivalDecisionDto
                {
                    Date = Iso(d.Date), Move = d.Move, WrestlerId = d.WrestlerId, Annual = d.Annual,
                    Reason = d.Reason, Score = d.Score, Terms = new(d.Terms), Believed = d.Believed,
                    Rejected = new List<string>(d.Rejected)
                }).ToList(),
                Nights      = r.Nights.Select(n => new RivalNightDto
                {
                    Date = Iso(n.Date), Type = n.Type, Rating = n.Rating, Attendance = n.Attendance,
                    Capacity = n.Capacity, Viewers = n.Viewers, Net = n.Net, Headline = n.Headline,
                    Card = new List<string>(n.Card), Filled = Math.Round(n.Filled, 3)
                }).ToList()
            }).ToList(),
            NonCompetes = career.NonCompetes.Select(n => new NonCompeteDto { WrestlerId = n.WrestlerId, Until = Iso(n.Until), From = n.From }).ToList(),
            Bids = career.Bids.Select(b => new BidDto
            {
                WrestlerId = b.WrestlerId, Bidder = b.Bidder, Annual = b.Annual, Years = b.Years, Made = Iso(b.Made)
            }).ToList(),
            News = career.News.Select(n => new NewsDto { Date = Iso(n.Date), Text = n.Text, AboutYou = n.AboutYou }).ToList(),
            Audience = ToDto(career.Audience),
            ContractLog = career.ContractLog.Select(e => new ContractEventDto
            {
                Date = Iso(e.Date), WrestlerId = e.WrestlerId, What = e.What
            }).ToList(),
            Books = new BooksDto
            {
                Cash        = career.Books.Cash,
                OpeningCash = career.Books.OpeningCash,
                Overheads   = career.Books.Overheads,
                Payroll     = career.Books.Payroll,
                Reputation  = Math.Round(career.Books.Reputation, 4),
                OpenedOn    = Iso(career.Books.OpenedOn)
            },
            Stipulations = career.Stipulations.LastUsed
                .Select(kv => new StipulationUseDto { Stipulation = kv.Key, LastUsed = kv.Value })
                .OrderBy(u => u.Stipulation)
                .ToList(),

            Teams = career.Teams.Select(t => new TagTeamDto
            {
                Id              = t.Id,
                Name            = t.Name,
                Members         = t.Members.Select(w => w.Id).ToList(),
                Formed          = Iso(t.Formed),
                Disbanded       = t.Disbanded is { } d ? Iso(d) : null,
                MatchesTogether = t.MatchesTogether,
                LastTeamed      = t.LastTeamed is { } l ? Iso(l) : null,
                DecayedTo       = t.DecayedTo is { } dt ? Iso(dt) : null,
                Chemistry       = Math.Round(t.Chemistry, 4)
            }).ToList(),

            Feuds = ToDto(career.FeudBook),
            FeudSalt = career.FeudBook.Salt is { Length: > 0 } salt ? salt : null,

            Shows = career.Shows.Select(ToDto).ToList(),

            Titles = ToDto(career.Titles)
        };

        /// <summary>
        /// The split, or null when the promotion has never divided — so a save from a
        /// promotion with no brands looks exactly as it did before this existed.
        /// </summary>
        private static BrandSplitDto? ToDto(BrandSplit split)
        {
            if (!split.Active && split.Brands.Count == 0 && split.CrossoverCount == 0) return null;

            return new BrandSplitDto
            {
                Active           = split.Active,
                Integrity        = Math.Round(split.Integrity, 3),
                PermanentErosion = Math.Round(split.PermanentErosion, 3),
                CrossoverCount   = split.CrossoverCount,
                StartedOn        = split.StartedOn is { } s ? Iso(s) : null,
                LastDraftOn      = split.LastDraftOn is { } d ? Iso(d) : null,

                Brands = split.Brands.Select(b => new BrandDto
                {
                    Id            = b.Id,
                    Name          = b.Name,
                    Identity      = b.Identity,
                    Colour        = b.Colour,
                    // By id, never by value — the roster instances belong to the career.
                    RosterIds     = b.RosterIds.ToList(),
                    RecentRatings = b.RecentRatings.Select(r => Math.Round(r, 2)).ToList()
                }).ToList(),

                Crossovers = split.Crossovers.Select(c => new CrossoverDto
                {
                    WrestlerId    = c.WrestlerId,
                    WrestlerName  = c.WrestlerName,
                    HomeBrandName = c.HomeBrandName,
                    ShowBrandName = c.ShowBrandName,
                    ShowName      = c.ShowName,
                    Date          = Iso(c.Date),
                    Cost          = Math.Round(c.Cost, 3)
                }).ToList()
            };
        }

        private static ShowDto ToDto(ScheduledShow show) => new()
        {
            Id             = show.Id,
            DefinitionId   = show.DefinitionId,
            Name           = show.Name,
            Date           = Iso(show.Date),
            Type           = show.Type,
            Venue          = show.Venue,
            BrandId        = show.BrandId,
            RuntimeMinutes = show.RuntimeMinutes,
            Attendance     = show.Attendance,
            Card           = show.Card.Select(ToDto).Where(c => c != null).Select(c => c!).ToList(),
            Loop           = show.Loop == null ? null : new LoopDto
            {
                Cast            = show.Loop.Cast.Select(w => w.Id).ToList(),
                Towns           = show.Loop.Towns,
                Pace            = show.Loop.Pace,
                MinutesPerNight = show.Loop.MinutesPerNight,
                SideSize        = show.Loop.SideSize,
                Formats         = show.Loop.Formats
                                      .Select(kv => new LoopSpotDto
                                      {
                                          Wrestler = kv.Key.Id,
                                          SideSize = kv.Value
                                      }).ToList()
            },
            Result         = show.Result == null ? null : ToDto(show.Result)
        };

        private static CardItemDto? ToDto(ICardItem item) => item switch
        {
            // Sides, not two wrestlers. WrestlerA/WrestlerB are deliberately not written
            // any more — a v2 reader could not have made sense of a tag match anyway, and
            // writing a half-truth would mean a downgrade silently loses the partners.
            BookedMatch m => new CardItemDto
            {
                Kind           = CardItemKind.Match,

                // Every side, including the third and fourth of a multi-man match, which
                // SideA/SideB below cannot express. Those two stay for older readers.
                Sides          = m.Plan.Sides.Select(side => new MatchSideDto
                {
                    Members       = side.Members.Select(w => w.Id).ToList(),
                    TeamId        = side.Team?.Id,
                    StartingIndex = side.StartingIndex,
                    Intended      = side.Intended
                }).ToList(),

                SideA          = m.Plan.SideA.Members.Select(w => w.Id).ToList(),
                SideB          = m.Plan.SideB.Members.Select(w => w.Id).ToList(),
                TeamAId        = m.Plan.SideA.Team?.Id,
                TeamBId        = m.Plan.SideB.Team?.Id,
                StartingIndexA = m.Plan.SideA.StartingIndex,
                StartingIndexB = m.Plan.SideB.StartingIndex,
                IntendedA      = m.Plan.SideA.Intended,
                IntendedB      = m.Plan.SideB.Intended,
                MatchType      = m.Plan.MatchType,
                Stipulation    = m.Plan.Stipulation,
                StructureName  = m.StructureName,
                Brief          = ToDto(m.Plan.Brief),
                TitleId        = m.Plan.TitleAtStake?.Id,
                IsBlowOff      = m.Plan.IsBlowOff,
                Handshake      = m.Plan.Handshake,
                LoserLeaves    = m.Plan.LoserLeaves,
                Beats = m.Plan.Beats.Select(b => new BeatDto
                {
                    Type          = b.Type,
                    Control       = b.Control,
                    Intensity     = b.Intensity,
                    Duration      = b.Duration,
                    StyleHint     = b.StyleHint,
                    IncomingIndex = b.IncomingIndex,
                    Against       = b.Against,
                    Phase         = b.Phase,
                    Why           = b.Why
                }).ToList()
            },

            SegmentModel s => new CardItemDto
            {
                Kind         = CardItemKind.Segment,
                SegmentName  = s.Name,
                SegmentType  = s.Type,
                Location     = s.Location,
                IsScripted   = s.IsScripted,
                Form         = s.Form,
                Staging      = s.Staging,
                Register     = s.Register,
                TurnWho      = s.Turn?.Who.Id,
                TurnTo       = s.Turn?.To,
                TeaseWho     = s.Tease?.Who.Id,
                TeaseTo      = s.Tease?.To,
                Participants = s.Participants.Select(p => p.Id).ToList(),
                HistoryTags  = new List<FeudHistoryTag>(s.HistoryTags),
                Actions = s.Actions.Select(a => new SegmentActionDto
                {
                    ActionType     = a.ActionType,
                    Performer      = a.Performer.Id,
                    Target         = a.Target?.Id,
                    Dialogue       = a.Dialogue,
                    HeatImpact     = a.HeatImpact,
                    OvernessImpact = a.OvernessImpact,
                    BaseImpact     = a.BaseImpact,
                    Label          = a.Label
                }).ToList()
            },

            // A battle royal keeps Kind = Match, because that is what it is to a crowd
            // sitting through the card and the pacing rules read Kind. The sub-object is
            // what tells the two apart on the way back in.
            RumblePlanModel r => new CardItemDto
            {
                Kind = CardItemKind.Match,
                Rumble = new RumbleDto
                {
                    Id = r.Id,
                    Field = r.Field.Select(e => new RumbleEntrantDto
                    {
                        WrestlerId      = e.Wrestler.Id,
                        Number          = e.Number,
                        IsSurprise      = e.IsSurprise,
                        NumberAnnounced = e.NumberAnnounced
                    }).ToList(),
                    EntryIntervalSeconds = r.EntryIntervalSeconds,
                    WinnerId = r.Winner?.Id,
                    Stakes   = r.Stakes,
                    Moments  = r.Moments.Select(m => new RumbleMomentDto
                    {
                        Kind = m.Kind,
                        Cast = m.Cast.Select(w => w.Id).ToList(),
                        At   = m.At
                    }).ToList()
                }
            },

            // A drawing keeps Kind = Segment for the same reason a Rumble keeps Match: it is
            // what a crowd sits through, and the pacing rules read Kind. The match it draws
            // for lives on another show, so it is held by id and bound in a second pass.
            RumbleDraw d => new CardItemDto
            {
                Kind = CardItemKind.Segment,
                Draw = new RumbleDrawDto
                {
                    RumbleId    = d.Rumble?.Id ?? d.RumbleId,
                    RumbleLabel = d.RumbleLabel,
                    Cast        = d.Cast.Select(w => w.Id).ToList(),
                    HostId      = d.Host?.Id,
                    Rigged      = d.Rigged.Select(w => w.Id).ToList()
                }
            },

            _ => null
        };

        private static ShowResultDto ToDto(ShowResult result) => new()
        {
            OverallRating  = result.OverallRating,
            FinalCrowdMood = result.FinalCrowdMood,
            OverrunPenalty = result.OverrunPenalty,
            BookedMinutes  = result.BookedMinutes,
            BudgetMinutes  = result.BudgetMinutes,
            Items = result.Items.Select(i => new CardItemResultDto
            {
                Label           = i.Label,
                Kind            = i.Kind,
                DurationMinutes = i.DurationMinutes,
                Score           = i.Score,
                StarRating      = i.StarRating,
                Notes           = new List<string>(i.Notes)
            }).ToList(),
            Finances = result.Finances is { } f ? ToDto(f) : null,
            Audience = result.Audience is { } a ? new AudienceReportDto
            {
                ShowSamenessBefore = Math.Round(a.ShowSamenessBefore, 2),
                ShowSamenessAfter  = Math.Round(a.ShowSamenessAfter, 2),
                SamenessPenalty    = Math.Round(a.SamenessPenalty, 4),
                Filled             = Math.Round(a.Filled, 4),
                UnderrunPenalty    = Math.Round(a.UnderrunPenalty, 4),
                Notes              = new List<string>(a.Notes)
            } : null
        };

        private static ShowFinancesDto ToDto(ShowFinances f) => new()
        {
            Draws = f.Draws.Select(d => new ItemDrawDto
            {
                Label      = d.Label,
                Headliners = new List<string>(d.Headliners),
                StarPower  = Math.Round(d.StarPower, 4),
                Acts       = Math.Round(d.Acts, 4),
                Build      = Math.Round(d.Build, 4),
                Freshness  = Math.Round(d.Freshness, 4),
                Stakes     = Math.Round(d.Stakes, 4)
            }).ToList(),
            CardPull         = Math.Round(f.CardPull, 4),
            CardDepth        = Math.Round(f.CardDepth, 4),
            Capacity         = f.Capacity,
            Demand           = f.Demand,
            TicketPrice      = f.TicketPrice,
            Gate             = f.Gate,
            Merchandise      = f.Merchandise,
            MediaRights      = f.MediaRights,
            Talent           = f.Talent,
            Operations       = f.Operations,
            Production       = f.Production,
            TuneIn           = f.TuneIn,
            Viewers          = f.Viewers,
            Road = f.Road is { } r ? new RoadTakingsDto
            {
                Towns              = r.Towns,
                CapacityPerNight   = r.CapacityPerNight,
                AttendancePerNight = r.AttendancePerNight,
                Headliners         = new List<string>(r.Headliners),
                Gate               = r.Gate,
                Merchandise        = r.Merchandise,
                Talent             = r.Talent,
                Operations         = r.Operations
            } : null,
            ReputationBefore = Math.Round(f.ReputationBefore, 4),
            ReputationAfter  = Math.Round(f.ReputationAfter, 4),
            CashAfter        = f.CashAfter
        };

        private static ShowFinances FromDto(ShowFinancesDto d) => new()
        {
            Draws = d.Draws.Select(x => new ItemDraw
            {
                Label      = x.Label,
                Headliners = new List<string>(x.Headliners),
                StarPower  = x.StarPower,
                Acts       = x.Acts,
                Build      = x.Build,
                Freshness  = x.Freshness,
                Stakes     = x.Stakes
            }).ToList(),
            CardPull         = d.CardPull,
            CardDepth        = d.CardDepth,
            Capacity         = d.Capacity,
            Demand           = d.Demand,
            TicketPrice      = d.TicketPrice,
            Gate             = d.Gate,
            Merchandise      = d.Merchandise,
            MediaRights      = d.MediaRights,
            Talent           = d.Talent,
            Operations       = d.Operations,
            Production       = d.Production,
            TuneIn           = d.TuneIn,
            Viewers          = d.Viewers,
            Road = d.Road is { } r ? new RoadTakings
            {
                Towns              = r.Towns,
                CapacityPerNight   = r.CapacityPerNight,
                AttendancePerNight = r.AttendancePerNight,
                Headliners         = new List<string>(r.Headliners),
                Gate               = r.Gate,
                Merchandise        = r.Merchandise,
                Talent             = r.Talent,
                Operations         = r.Operations
            } : null,
            ReputationBefore = d.ReputationBefore,
            ReputationAfter  = d.ReputationAfter,
            CashAfter        = d.CashAfter
        };

        // ── DTO → Career ─────────────────────────────────────────────────────

        public static Career FromDto(SaveGame dto, IReadOnlyList<Wrestler> roster)
        {
            // A database world: the database's own people, in a world that may not hold all of
            // them (a generated world holds none). The generated come whole from the save.
            if (dto.Generated is { Count: > 0 } generated)
            {
                foreach (var g in generated)
                {
                    g.IsGenerated = true;
                    // A save from before traits. The roll is theirs alone, so it is the same every time.
                    if (g.Traits.Count == 0) Engine.Traits.Roll(g);
                }
                var ids = generated.Select(g => g.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var held = dto.Wrestlers.Select(w => w.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                roster = roster.Where(w => !ids.Contains(w.Id) && (dto.World?.Source != Engine.WorldSource.Generated || held.Contains(w.Id)))
                               .Concat(generated).ToList();
            }

            var byId = roster.ToDictionary(w => w.Id, StringComparer.OrdinalIgnoreCase);

            // Apply saved state onto the freshly-loaded roster.
            foreach (var state in dto.Wrestlers)
            {
                if (!byId.TryGetValue(state.Id, out var w)) continue;

                // ResolvedOverness falls back to the pre-split "Popularity" field, so a
                // save written before the stock/flow split still opens with its roster
                // standings intact rather than silently resetting everyone to zero.
                w.Overness = Math.Clamp(state.ResolvedOverness, 0, 100);
                w.Momentum = Math.Clamp(state.Momentum, -100, 100);
                w.LastAppearance = DateOnly.TryParse(
                    state.LastAppearance, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var seen)
                        ? seen
                        : null;

                w.TouringUntil = DateOnly.TryParse(
                    state.TouringUntil, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var road)
                        ? road
                        : null;

                w.AwayUntil = string.IsNullOrEmpty(state.AwayUntil) ? null : ParseDate(state.AwayUntil);

                w.Fatigue   = Math.Clamp(state.Fatigue, 0, 100);
                w.Sharpness = Math.Clamp(state.Sharpness, 0, 100);

                w.Injury        = FromDto(state.Injury);
                w.InjuryHistory = state.InjuryHistory
                    .Select(FromDto).OfType<Models.Person.Injury>().ToList();

                if (state.Attributes is { Ring.Length: 6, Body.Length: 4, Mind.Length: 3 } a)
                {
                    (w.RingSkills.HighFlyer, w.RingSkills.Grappler, w.RingSkills.Powerhouse,
                     w.RingSkills.Technical, w.RingSkills.Brawler, w.RingSkills.Striker) = (a.Ring[0], a.Ring[1], a.Ring[2], a.Ring[3], a.Ring[4], a.Ring[5]);
                    (w.Physical.Strength, w.Physical.Speed, w.Physical.Agility, w.Physical.Stamina) = (a.Body[0], a.Body[1], a.Body[2], a.Body[3]);
                    (w.Mental.Psychology, w.Mental.Selling, w.Mental.RingIQ) = (a.Mind[0], a.Mind[1], a.Mind[2]);
                    w.Charisma = a.Charisma;
                }
                if (state.Development is { } dev) w.Development = dev;
                w.RetiredOn     = string.IsNullOrEmpty(state.RetiredOn) ? null : ParseDate(state.RetiredOn);
                w.PartTimeSince = string.IsNullOrEmpty(state.PartTimeSince) ? null : ParseDate(state.PartTimeSince);
                if (state.Favoured is { } fav) w.Favoured = fav;
                if (state.Warmth is { } warm) w.Warmth = warm;
                w.RejectedSince = string.IsNullOrEmpty(state.RejectedSince) ? null : ParseDate(state.RejectedSince);
                if (state.Freshness is { } fresh && w.Gimmick is { } gimmick) gimmick.Freshness = Math.Clamp(fresh, 0, 1);
                if (state.Alignment is { } aligned && w.Gimmick is { } turnedGimmick) turnedGimmick.NaturalAlignment = aligned;
                w.LastTurned       = string.IsNullOrEmpty(state.LastTurned) ? null : ParseDate(state.LastTurned);
                w.Turns            = state.Turns;
                w.TurnAnticipation = state.TurnAnticipation;
                w.TeasedToward     = state.TeasedToward;
                w.TeaseSince       = string.IsNullOrEmpty(state.TeaseSince) ? null : ParseDate(state.TeaseSince);
            }

            var career = new Career
            {
                Id          = string.IsNullOrWhiteSpace(dto.CareerId) ? Guid.NewGuid().ToString("N") : dto.CareerId,
                Promotion   = new Promotion { Name = dto.PromotionName, Tier = dto.Tier, Region = dto.Region, CreativeLevel = dto.CreativeLevel },
                WorldChoice = dto.World is { } wc ? new Engine.WorldChoice(wc.Size, wc.Source, wc.Seed) : null,
                PopulationTarget = dto.PopulationTarget,
                CurrentDate = ParseDate(dto.CurrentDate),
                StartDate   = ParseDate(dto.StartDate),
                Roster      = roster.ToList(),
                LastPlayedUtc = dto.LastPlayedUtc
            };

            if (dto.PromoNotes is { } notes)
                foreach (var (id, note) in notes) career.PromoNotes[id] = note;

            // A career saved before money existed opens its books today. Opening them at the
            // start date instead would claim takings for shows nobody kept the books on.
            if (dto.Books is { } books)
                career.Books = new CareerBooks
                {
                    Cash        = books.Cash,
                    OpeningCash = books.OpeningCash,
                    Overheads   = books.Overheads,
                    Payroll     = books.Payroll,
                    Reputation  = books.Reputation,
                    OpenedOn    = ParseDate(books.OpenedOn)
                };
            else
                career.OpenBooks(career.CurrentDate);

            if (dto.Television is { } tv)
                career.Television = FromDto(tv);
            else if (career.Promotion.HasTelevision)
                // A televised promotion saved before deals had terms. Its term starts today:
                // backdating it would renew on episodes nobody counted.
                career.Television ??= Television.Open(career.Promotion.Tier, career.CurrentDate);

            if (dto.Audience is { } audience) career.Audience = FromDto(audience, byId);

            // Contracts bind by id, and only to people still in the shipped roster.
            if (dto.Contracts is { } contracts)
            {
                foreach (var c in contracts.Where(c => byId.ContainsKey(c.WrestlerId)))
                    career.Contracts.Add(FromDto(c, byId[c.WrestlerId].Id));
                career.ContractLog.AddRange(dto.ContractLog
                    .Where(e => byId.ContainsKey(e.WrestlerId))
                    .Select(e => new ContractEvent { Date = ParseDate(e.Date), WrestlerId = byId[e.WrestlerId].Id, What = e.What }));
            }
            // A save from before contracts has none; World.Open below signs the player's opening
            // roster along with everybody else's, biggest promotion first.

            // The world. A save from before rivals gets the default ecosystem on load: the
            // player keeps who they had, and the rivals sign from everybody else.
            if (dto.Rivals is { } rivals)
            {
                foreach (var r in rivals)
                    career.Rivals.Add(new RivalPromotion
                    {
                        Id        = r.Id,
                        Promotion = new Promotion { Name = r.Name, Tier = r.Tier, Region = r.Region, CreativeLevel = r.CreativeLevel },
                        Motive    = r.Motive,
                        Books     = new CareerBooks { Cash = r.Cash, OpeningCash = r.OpeningCash, Reputation = r.Reputation },
                        Television = r.Television is { } rtv ? FromDto(rtv) : null,
                        Contracts = r.Contracts.Where(c => byId.ContainsKey(c.WrestlerId))
                                               .Select(c => FromDto(c, byId[c.WrestlerId].Id)).ToList(),
                        NextShow  = ParseDate(r.NextShow),
                        Folded    = string.IsNullOrEmpty(r.Folded) ? null : ParseDate(r.Folded),
                        Objective   = r.Objective,
                        Disposition = r.Disposition,
                        Favourites  = r.Favourites?.Where(byId.ContainsKey).Select(id => byId[id].Id).ToList() ?? [],
                        QuietAs     = r.QuietAs,
                        Direction   = r.Direction,
                        QuietBest   = r.QuietBest,
                        QuietHeadliners = r.QuietHeadliners,
                        Competence  = r.Competence,
                        QuietSince  = string.IsNullOrEmpty(r.QuietSince) ? null : ParseDate(r.QuietSince),
                        Decisions   = r.Decisions?.Where(d => byId.ContainsKey(d.WrestlerId)).Select(d => new RivalDecision
                        {
                            Date = ParseDate(d.Date), Move = d.Move, WrestlerId = byId[d.WrestlerId].Id, Annual = d.Annual,
                            Reason = d.Reason, Score = d.Score, Terms = new(d.Terms), Believed = d.Believed,
                            Rejected = new List<string>(d.Rejected)
                        }).ToList() ?? [],
                        Nights    = r.Nights.Select(n => new RivalNight
                        {
                            Date = ParseDate(n.Date), Type = n.Type, Rating = n.Rating, Attendance = n.Attendance,
                            Capacity = n.Capacity, Viewers = n.Viewers, Net = n.Net, Headline = n.Headline,
                            Card = new List<string>(n.Card), Filled = n.Filled
                        }).ToList()
                    });

                // What each rival's audience remembers, its match-ups and its belts. A save from
                // before rivals had any of these loads them fresh, with the default belts vacant
                // until its next show fills them.
                foreach (var (r, rival) in rivals.Zip(career.Rivals))
                {
                    foreach (var use in r.Stipulations ?? []) rival.Stipulations.Restore(use.Stipulation, use.LastUsed);
                    if (r.Audience is { } theirs) rival.Audience = FromDto(theirs, byId);
                    if (r.Feuds is { } feuds) RestoreFeuds(rival.Feuds, feuds, byId, career.CurrentDate);
                    if (r.Titles is { Count: > 0 } belts) RestoreTitles(rival.Titles, belts, byId);
                    else rival.Titles.SeedDefaults(rival.Name, career.CurrentDate);

                    // A save from before every owner had favourites gives them theirs now,
                    // by the same taste as a new world, rather than waiting a week.
                    Engine.World.EnsureFavourites(career, rival);
                }
                career.NonCompetes.AddRange(dto.NonCompetes.Where(n => byId.ContainsKey(n.WrestlerId))
                    .Select(n => new NonCompete { WrestlerId = byId[n.WrestlerId].Id, Until = ParseDate(n.Until), From = n.From }));
                career.Bids.AddRange(dto.Bids.Where(b => byId.ContainsKey(b.WrestlerId))
                    .Select(b => new Bid { WrestlerId = byId[b.WrestlerId].Id, Bidder = b.Bidder, Annual = b.Annual, Years = b.Years, Made = ParseDate(b.Made) }));
                career.News.AddRange(dto.News.Select(n => new NewsItem { Date = ParseDate(n.Date), Text = n.Text, AboutYou = n.AboutYou }));

                // A save with a world but no contracts: sign the player from whoever the rivals
                // do not hold.
                if (dto.Contracts is null)
                {
                    var held = career.Rivals.SelectMany(r => r.Contracts).Where(c => c.IsGuaranteed).Select(c => c.WrestlerId).ToHashSet();
                    career.OpenRoster(pool: career.Roster.Where(w => !held.Contains(w.Id)).ToList());
                }
            }
            else
                Engine.World.Open(career, career.CurrentDate);

            career.ShowDefinitions.AddRange(dto.ShowDefinitions.Select(d => new ShowDefinition
            {
                Id             = string.IsNullOrWhiteSpace(d.Id) ? Guid.NewGuid().ToString("N") : d.Id,
                Name           = d.Name,
                Type           = d.Type,
                Recurrence     = d.Recurrence,
                Day            = d.Day,
                Ordinal        = d.Ordinal,
                Venue          = d.Venue,
                RuntimeMinutes = d.RuntimeMinutes,
                Active         = d.Active,
                BrandId        = d.BrandId
            }));

            // Teams before cards, because a card item refers to a team by id.
            foreach (var t in dto.Teams)
            {
                var members = Bind(t.Members, byId);
                // A team one of whose members has left the roster is not a team any more.
                if (members is null || members.Count < 2) continue;

                career.Teams.Add(new TagTeam
                {
                    Id              = t.Id,
                    Name            = t.Name,
                    Members         = members,
                    Formed          = ParseDate(t.Formed),
                    Disbanded       = ParseOptionalDate(t.Disbanded),
                    MatchesTogether = t.MatchesTogether,
                    LastTeamed      = ParseOptionalDate(t.LastTeamed),
                    DecayedTo       = ParseOptionalDate(t.DecayedTo),
                    Chemistry       = t.Chemistry
                });
            }

            if (dto.Brands is { } brands) career.Brands = FromDto(brands, byId);

            foreach (var use in dto.Stipulations)
                career.Stipulations.Restore(use.Stipulation, use.LastUsed);

            career.FeudBook.Salt = dto.FeudSalt ?? "";
            RestoreFeuds(career.FeudBook, dto.Feuds, byId, career.CurrentDate);

            RestoreTitles(dto, career, byId);

            foreach (var s in dto.Shows)
                career.Shows.Add(FromDto(s, byId, career.FeudBook, career.Titles, career.Teams));

            ResolveDraws(career);

            // A save from before careers moved: everybody gets a development now, and a real
            // person is aged from the database's year to the save's — what the old age lens did
            // at every match, done once (Growth.Begin).
            Engine.Growth.Begin(career);

            return career;
        }

        /// <summary>Rebuilds a feud book — the career's, or a rival's — binding people by id.</summary>
        private static void RestoreFeuds(
            FeudBook book, List<FeudDto> feuds, Dictionary<string, Wrestler> byId, DateOnly today)
        {
            foreach (var f in feuds)
            {
                // v4 writes every camp; v3 writes two sides; a v2 feud names one wrestler
                // per side. Read the richest form present.
                List<List<string>>? campIds = f.Camps;
                if (campIds is null)
                {
                    var sideAIds = f.SideA ?? (string.IsNullOrEmpty(f.WrestlerA) ? null : [f.WrestlerA]);
                    var sideBIds = f.SideB ?? (string.IsNullOrEmpty(f.WrestlerB) ? null : [f.WrestlerB]);
                    if (sideAIds is null || sideBIds is null) continue;
                    campIds = [sideAIds, sideBIds];
                }

                var camps = campIds.Select(ids => Bind(ids, byId)).ToList();
                if (camps.Count < 2 || camps.Any(c => c is null)) continue;

                var feud = book.GetOrCreate(
                    camps.Select(c => (IReadOnlyList<Wrestler>)c!).ToList());
                // Before the ten levels, heat had no ceiling and every rivalry that was kept
                // going ran past the top stage. Loaded as it stands, those would all arrive as
                // tens, which are meant to be rare. They come in at level 7 instead.
                feud.RestoreHeat(f.Rivalry is null ? Math.Min(f.Heat, Feud.LevelHeat[6]) : f.Heat);
                feud.MatchCount = f.MatchCount;

                // A save from before match-count decay has no freshness state. Seeding it
                // from MatchCount treats those meetings as still remembered, which is the
                // conservative reading — the alternative would hand every old save a free
                // reset on every pairing it has already run into the ground.
                feud.RestoreMeetings(
                    f.RememberedMeetings > 0 ? f.RememberedMeetings : f.MatchCount,
                    ParseOptionalDate(f.LastMatchDate));

                // A pre-A3 save has no LastAdvanced, and null means "never advanced" and
                // therefore *never decays* — which would quietly exempt every feud in an
                // old save from the rule this release adds.
                //
                // LastMatchDate is the first fallback and the save's own clock is the
                // second. The clock matters more than it looks: a feud built entirely out
                // of segments has no LastMatchDate at all, because RecordSegment did not
                // take a date before A3 — and "build it with promos for a month, then have
                // the match" is an ordinary way to book. Review measured such a feud
                // sitting at 70 heat after 400 simulated days. Falling back to the save
                // date gives it a grace period starting from the load and then decays it
                // like everything else.
                feud.RestoreDecay(
                    ParseOptionalDate(f.LastAdvanced)
                        ?? ParseOptionalDate(f.LastMatchDate)
                        ?? today,
                    ParseOptionalDate(f.DecayedTo));
                feud.RestoreResolution(
                    f.Concluded, ParseOptionalDate(f.ConcludedOn),
                    f.MatchesSinceHot, f.Distrust, f.ChaptersSettled);

                foreach (var tag in f.History) feud.AddTag(tag);

                // An old save's rivalry is taken as having had its share of both kinds of
                // development, so it is not told to go back and have a second match.
                var r = f.Rivalry ?? new RivalryDto { Matches = f.MatchCount, Angles = f.Heat > 0 ? 2 : 0 };
                feud.RestoreRivalry(r.Freshness, r.Theme, r.UpperHand, r.Wants, ParseOptionalDate(r.WantedSince),
                    r.LastDelivered, r.Peak, ParseOptionalDate(r.Started), r.BestStars, r.Matches, r.Angles,
                    ParseOptionalDate(r.WornTo), r.Moments.Select(FromDto), r.Recent,
                    r.Past.Select(p => new RivalryRecord
                    {
                        Names = p.Names, Theme = p.Theme, PeakLevel = p.Peak, Started = ParseOptionalDate(p.Started),
                        Ended = ParseOptionalDate(p.Ended), Ending = p.Ending, Winner = p.Winner, FinalShow = p.Show,
                        FinalStars = p.FinalStars, BestStars = p.BestStars, Matches = p.Matches,
                        Moments = p.Moments.Select(FromDto).ToList()
                    }));
            }
        }

        /// <summary>
        /// Rebuilds the promotion's belts and rebinds every reign to the live roster
        /// instance rather than a copy.
        ///
        /// A save from before championships existed gets the standard slate seeded at the
        /// career's start date — the alternative is a promotion with no titles at all,
        /// which is not a state the game otherwise lets you reach.
        /// </summary>
        private static void RestoreTitles(SaveGame dto, Career career, Dictionary<string, Wrestler> byId)
        {
            if (dto.Titles.Count == 0)
            {
                if (dto.Version < 2)
                    career.Titles.SeedDefaults(career.Promotion.Name, career.StartDate);
                return;
            }

            RestoreTitles(career.Titles, dto.Titles, byId);
        }

        /// <summary>Rebuilds a registry — the career's, or a rival's — binding champions by id.</summary>
        private static void RestoreTitles(TitleRegistry registry, List<TitleDto> titles, Dictionary<string, Wrestler> byId)
        {
            foreach (var t in titles)
            {
                var title = new Title
                {
                    Id          = string.IsNullOrWhiteSpace(t.Id) ? Guid.NewGuid().ToString("N") : t.Id,
                    Name        = t.Name,
                    Tier        = t.Tier,
                    Division    = t.Division,
                    // v2 saves have no SideSize; 0 means "not recorded" and every belt in
                    // one of those is a singles belt by definition.
                    SideSize    = t.SideSize <= 0 ? 1 : t.SideSize,
                    Established = ParseDate(t.Established),
                    Standing    = Math.Clamp(t.Standing, 0, 100),
                    Retired     = t.Retired,
                    RetiredOn   = DateOnly.TryParse(
                        t.RetiredOn, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var retired) ? retired : null
                };

                foreach (var r in t.Lineage)
                {
                    // A reign whose champion is not on this roster is dropped, the same
                    // rule the rest of the save follows: never resurrect a half-built
                    // person. ReignNumber is stored, so the numbering left behind still
                    // reads correctly.
                    // v3 writes Champions; a v2 reign names a single holder.
                    var championIds = r.Champions
                        ?? (string.IsNullOrEmpty(r.Champion) ? null : [r.Champion]);
                    if (championIds is null) continue;

                    var champions = Bind(championIds, byId);
                    if (champions is null) continue;

                    title.Lineage.Add(new TitleReign
                    {
                        Champions    = champions,
                        ReignNumber  = r.ReignNumber,
                        Won          = ParseDate(r.Won),
                        Lost         = ParseOptionalDate(r.Lost),
                        LastDefended = ParseOptionalDate(r.LastDefended),
                        WonAt        = r.WonAt,
                        LostAt       = r.LostAt,
                        Defences     = r.Defences,
                        Vacated      = r.Vacated
                    });
                }

                registry.Add(title);
            }

            registry.Rebalance();
        }

        /// Rebuilds the split. Roster ids that are not in the supplied roster are dropped,
        /// for the same reason a feud with a missing participant is: the save must never
        /// leave a brand holding a person the game cannot produce.
        /// </summary>
        private static BrandSplit FromDto(BrandSplitDto dto, Dictionary<string, Wrestler> byId)
        {
            var split = new BrandSplit
            {
                Active           = dto.Active,
                Integrity        = Math.Clamp(dto.Integrity, 0, 100),
                PermanentErosion = Math.Clamp(dto.PermanentErosion, 0, 100),
                CrossoverCount   = Math.Max(0, dto.CrossoverCount),
                StartedOn        = ParseOptionalDate(dto.StartedOn),
                LastDraftOn      = ParseOptionalDate(dto.LastDraftOn)
            };

            foreach (var b in dto.Brands)
            {
                var brand = new Brand
                {
                    Id       = string.IsNullOrWhiteSpace(b.Id) ? Guid.NewGuid().ToString("N") : b.Id,
                    Name     = b.Name,
                    Identity = b.Identity,
                    Colour   = string.IsNullOrWhiteSpace(b.Colour) ? "#d4af37" : b.Colour
                };

                foreach (var id in b.RosterIds)
                    if (byId.ContainsKey(id)) brand.RosterIds.Add(id);

                brand.RecentRatings.AddRange(b.RecentRatings.TakeLast(Brand.FormWindow));
                split.Brands.Add(brand);
            }

            // Someone who has since left the roster still crossed over at the time, so the
            // ledger keeps them: the erosion happened whether or not they are still here.
            split.Crossovers.AddRange(dto.Crossovers.Select(c => new CrossoverRecord
            {
                WrestlerId    = c.WrestlerId,
                WrestlerName  = c.WrestlerName,
                HomeBrandName = c.HomeBrandName,
                ShowBrandName = c.ShowBrandName,
                ShowName      = c.ShowName,
                Date          = ParseDate(c.Date),
                Cost          = c.Cost
            }));

            // Older saves predate the running total; the ledger is the best count available.
            if (split.CrossoverCount < split.Crossovers.Count)
                split.CrossoverCount = split.Crossovers.Count;

            split.Integrity = Math.Min(split.Integrity, split.Ceiling);
            return split;
        }

        private static ScheduledShow FromDto(
            ShowDto dto, Dictionary<string, Wrestler> byId, FeudBook feudBook,
            TitleRegistry titles, List<TagTeam> teams)
        {
            var show = new ScheduledShow
            {
                Id             = string.IsNullOrWhiteSpace(dto.Id) ? Guid.NewGuid().ToString("N") : dto.Id,
                DefinitionId   = dto.DefinitionId,
                Name           = dto.Name,
                Date           = ParseDate(dto.Date),
                Type           = dto.Type,
                Venue          = dto.Venue,
                BrandId        = dto.BrandId,
                RuntimeMinutes = dto.RuntimeMinutes > 0 ? dto.RuntimeMinutes : 120,
                Attendance     = dto.Attendance
            };

            foreach (var item in dto.Card)
            {
                var built = FromDto(item, byId, feudBook, titles, teams);
                if (built != null) show.Card.Add(built);
            }

            if (dto.Loop is { } loopDto)
            {
                show.Loop = new HouseShowLoop
                {
                    // Names that are no longer on the roster drop off the run rather than
                    // coming back from the dead, which is how every other cast is read.
                    Cast            = loopDto.Cast.Select(id => byId.GetValueOrDefault(id))
                                                  .Where(w => w != null).Select(w => w!).ToList(),
                    Towns           = Math.Max(1, loopDto.Towns),
                    Pace            = loopDto.Pace,
                    MinutesPerNight = Math.Max(1, loopDto.MinutesPerNight),
                    SideSize        = Math.Max(1, loopDto.SideSize),

                    // Read the same way the cast is: names no longer on the roster drop off
                    // rather than coming back from the dead. A mark on somebody who is not in
                    // the cast would still be deciding how many bodies the run needs, through
                    // `LargestSide`, so it is intersected with the cast below.
                    //
                    // `InTags` is the shape this was saved in before trios: a list of names
                    // working tags, with no room to say how many a side. It still loads, as
                    // the two it could only have meant, so a run booked yesterday is not
                    // quietly un-protected by today's build.
                    Formats         = ReadFormats(loopDto, byId)
                };

                foreach (var gone in show.Loop.Formats.Keys
                                         .Where(w => !show.Loop.Cast.Contains(w)).ToList())
                    show.Loop.Formats.Remove(gone);
            }

            if (dto.Result != null) show.Result = FromDto(dto.Result);

            return show;
        }

        /// <summary>
        /// The per-wrestler formats on a run, from either shape the save can be in. A name in
        /// both wins on <see cref="LoopDto.Formats"/>, which is the one with a number in it.
        /// </summary>
        private static Dictionary<Wrestler, int> ReadFormats(
            LoopDto dto, Dictionary<string, Wrestler> byId)
        {
            var formats = new Dictionary<Wrestler, int>();

            foreach (string id in dto.InTags)
                if (byId.GetValueOrDefault(id) is { } w) formats[w] = 2;

            foreach (var spot in dto.Formats)
                if (byId.GetValueOrDefault(spot.Wrestler) is { } w)
                    formats[w] = Math.Clamp(spot.SideSize, 1, 3);

            return formats;
        }

        /// <summary>
        /// Binds every <see cref="RumbleDraw"/> to the match it draws for.
        ///
        /// A second pass because the two live on different shows and a card is read one at a
        /// time: the drawing on the December television is deserialised before the January
        /// pay-per-view exists. A drawing whose match is gone — the card was deleted, or it
        /// named a wrestler the roster has lost and was dropped whole — is dropped too,
        /// rather than left on the sheet pointing at nothing.
        /// </summary>
        private static void ResolveDraws(Career career)
        {
            var rumbles = career.Shows
                .SelectMany(s => s.Card)
                .OfType<RumblePlanModel>()
                .ToDictionary(r => r.Id, r => r);

            foreach (var show in career.Shows)
                show.Card.RemoveAll(item =>
                {
                    if (item is not RumbleDraw draw) return false;
                    draw.Rumble = rumbles.GetValueOrDefault(draw.RumbleId);
                    return draw.Rumble is null;
                });
        }

        private static BriefDto? ToDto(Models.MatchPlan.MatchBrief? brief) =>
            brief is null ? null : new BriefDto
            {
                Story       = brief.Story,
                Length      = brief.Length,
                Finish      = brief.Finish,
                WinningSide = brief.WinningSide,
                Outside     = brief.Outside,
                Draft       = brief.Draft,
                Alliance    = brief.Alliance is { } pact ? [pact.First, pact.Second] : null,
                AllianceBreaks = brief.AllianceBreaks,
                Bookings    = brief.Bookings.ToDictionary(
                                  kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                  kv => kv.Value)
            };

        /// <summary>
        /// A brief whose side keys cannot be read is dropped rather than half-restored: a
        /// booking that says the wrong side goes over is worse than one that says nothing.
        /// </summary>
        private static Models.MatchPlan.MatchBrief? FromDto(BriefDto? dto)
        {
            if (dto is null) return null;

            var brief = new Models.MatchPlan.MatchBrief
            {
                Story       = dto.Story,
                Length      = dto.Length,
                Finish      = dto.Finish,
                WinningSide = dto.WinningSide,
                Outside     = dto.Outside,
                Draft       = dto.Draft,

                // Two entries or nothing. A malformed pair is dropped rather than half-read:
                // an alliance missing one of its members would generate a beat aimed at a
                // side that is not in it.
                Alliance    = dto.Alliance is { Count: 2 } pair ? (pair[0], pair[1]) : null,
                AllianceBreaks = dto.AllianceBreaks
            };

            foreach (var (key, booking) in dto.Bookings)
                if (int.TryParse(key, System.Globalization.NumberStyles.Integer,
                                 System.Globalization.CultureInfo.InvariantCulture, out int side))
                    brief.Bookings[side] = booking;

            return brief;
        }

        private static InjuryDto? ToDto(Models.Person.Injury? injury) =>
            injury is null ? null : new InjuryDto
            {
                Part      = injury.Part,
                Sustained = Iso(injury.Sustained),
                ClearedOn = Iso(injury.ClearedOn),
                WeeksOut  = injury.WeeksOut
            };

        /// <summary>
        /// An injury whose dates cannot be read is dropped rather than restored with a
        /// guessed one — a wrestler wrongly held out for six months is worse than a
        /// history entry lost.
        /// </summary>
        private static Models.Person.Injury? FromDto(InjuryDto? dto)
        {
            if (dto is null) return null;

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var style   = System.Globalization.DateTimeStyles.None;

            if (!DateOnly.TryParse(dto.Sustained, culture, style, out var sustained)) return null;
            if (!DateOnly.TryParse(dto.ClearedOn, culture, style, out var cleared))   return null;

            return new Models.Person.Injury
            {
                Part      = dto.Part,
                Sustained = sustained,
                ClearedOn = cleared,
                WeeksOut  = dto.WeeksOut
            };
        }

        /// <summary>
        /// Resolves a saved side against the live roster, or null if anybody is missing.
        /// </summary>
        private static List<Wrestler>? Bind(List<string> ids, Dictionary<string, Wrestler> byId)
        {
            var members = new List<Wrestler>(ids.Count);
            foreach (var id in ids)
            {
                if (!byId.TryGetValue(id, out var w)) return null;
                members.Add(w);
            }
            return members.Count == 0 ? null : members;
        }

        private static ICardItem? FromDto(
            CardItemDto dto, Dictionary<string, Wrestler> byId, FeudBook feudBook,
            TitleRegistry titles, List<TagTeam> teams)
        {
            // Checked before the match branch, because a rumble is written with
            // Kind = Match and would otherwise be read back as a match with no sides.
            if (dto.Rumble is { } rumbleDto)
            {
                var field = rumbleDto.Field
                    .Where(e => byId.ContainsKey(e.WrestlerId))
                    .Select(e => new RumbleEntrant
                    {
                        Wrestler        = byId[e.WrestlerId],
                        Number          = e.Number,
                        IsSurprise      = e.IsSurprise,
                        NumberAnnounced = e.NumberAnnounced
                    })
                    .ToList();

                // A card naming somebody the roster has lost is dropped whole rather than
                // rebuilt a wrestler short — the same rule the match branch follows, and for
                // the same reason: a thirty-strong Rumble quietly becoming a twenty-nine is
                // a booking the player never made.
                if (field.Count != rumbleDto.Field.Count) return null;
                if (rumbleDto.WinnerId is null || !byId.TryGetValue(rumbleDto.WinnerId, out var champ))
                    return null;

                return new RumblePlanModel
                {
                    Id = string.IsNullOrEmpty(rumbleDto.Id)
                        ? Guid.NewGuid().ToString("N")
                        : rumbleDto.Id,
                    Field = field,
                    EntryIntervalSeconds = rumbleDto.EntryIntervalSeconds,
                    Winner = champ,
                    Stakes = rumbleDto.Stakes,
                    Moments = rumbleDto.Moments
                        .Where(m => m.Cast.All(byId.ContainsKey))
                        .Select(m => new RumbleMoment
                        {
                            Kind = m.Kind,
                            Cast = m.Cast.Select(id => byId[id]).ToList(),
                            At   = m.At
                        }).ToList()
                };
            }

            // Checked before the segment branch for the same reason the rumble branch is
            // checked before the match branch: a drawing is written with Kind = Segment and
            // would otherwise be read back as a promo with no actions.
            if (dto.Draw is { } drawDto)
            {
                var cast = drawDto.Cast.Where(byId.ContainsKey).Select(id => byId[id]).ToList();

                // Same rule as everywhere else on a card: a booking naming somebody the
                // roster has lost is dropped whole rather than quietly run one short.
                if (cast.Count != drawDto.Cast.Count || cast.Count == 0) return null;
                if (drawDto.HostId is { } hostId && !byId.ContainsKey(hostId)) return null;

                // Rumble stays null here. It lives on another show, which this pass has not
                // necessarily read yet — ResolveDraws binds it once every card is built, and
                // drops the drawing if the match it draws for is gone.
                return new RumbleDraw
                {
                    RumbleId    = drawDto.RumbleId,
                    RumbleLabel = drawDto.RumbleLabel,
                    Cast        = cast,
                    Host        = drawDto.HostId is null ? null : byId[drawDto.HostId],
                    Rigged      = drawDto.Rigged.Where(byId.ContainsKey).Select(id => byId[id]).ToList()
                };
            }

            if (dto.Kind == CardItemKind.Match)
            {
                // v3 writes SideA/SideB; a v2 save has one wrestler per side instead.
                var sideAIds = dto.SideA ?? (dto.WrestlerA is null ? null : [dto.WrestlerA]);
                var sideBIds = dto.SideB ?? (dto.WrestlerB is null ? null : [dto.WrestlerB]);
                if (sideAIds is null || sideBIds is null) return null;

                // A side with nobody on it is legal now: a match somebody has planned onto the
                // card and not yet cast. `Bind` returns null for both "empty" and "names a
                // wrestler who has gone", so an empty list is separated out here before it is
                // asked — otherwise every planned slot would be dropped on reload as though
                // it named a stranger.
                var sideA = sideAIds.Count == 0 ? [] : Bind(sideAIds, byId);
                var sideB = sideBIds.Count == 0 ? [] : Bind(sideBIds, byId);

                // A card item naming somebody the roster no longer has is dropped whole
                // rather than rebuilt a man short — a three-quarters tag match is not a
                // match, and silently running one would be worse than losing the booking.
                if (sideA is null || sideB is null) return null;

                // Clamped against an empty side gives -1, which is not an index. A planned
                // side has no starter to remember yet.
                int startA = sideA.Count == 0 ? 0 : Math.Clamp(dto.StartingIndexA, 0, sideA.Count - 1);
                int startB = sideB.Count == 0 ? 0 : Math.Clamp(dto.StartingIndexB, 0, sideB.Count - 1);

                // v5 writes every side; anything older has only the two. Built here so the
                // plan below takes one list either way rather than branching around its
                // whole construction.
                List<MatchSide>? sides;

                if (dto.Sides is { Count: >= 2 } saved)
                {
                    sides = [];
                    foreach (var side in saved)
                    {
                        var members = side.Members.Count == 0 ? [] : Bind(side.Members, byId);

                        // Same rule as the two-sided path: a card item naming somebody the
                        // roster no longer has is dropped whole rather than rebuilt short.
                        if (members is null) return null;

                        sides.Add(new MatchSide
                        {
                            Members       = members,
                            StartingIndex = members.Count == 0
                                ? 0 : Math.Clamp(side.StartingIndex, 0, members.Count - 1),
                            Intended      = side.Intended,
                            Team          = teams.FirstOrDefault(t => t.Id == side.TeamId)
                        });
                    }
                }
                else
                {
                    sides =
                    [
                        new MatchSide
                        {
                            Members       = sideA,
                            StartingIndex = startA,
                            Intended      = dto.IntendedA,
                            Team          = teams.FirstOrDefault(t => t.Id == dto.TeamAId)
                        },
                        new MatchSide
                        {
                            Members       = sideB,
                            StartingIndex = startB,
                            Intended      = dto.IntendedB,
                            Team          = teams.FirstOrDefault(t => t.Id == dto.TeamBId)
                        }
                    ];
                }

                var plan = new MatchPlanModel
                {
                    Sides = sides,
                    MatchType = dto.MatchType,
                    Brief     = FromDto(dto.Brief),
                    Stipulation = dto.Stipulation,
                    // Re-bind to the live feud so a reloaded card reads current heat.
                    //
                    // Keyed on the two SIDES. Looking it up by the two starters found
                    // nothing for a tag match — the feud lives under the side key — so a
                    // reloaded tag card silently lost its feud, and a card carrying a
                    // feud-gated beat came back unrunnable.
                    Feud      = feudBook.Find(sideA, sideB),
                    // Likewise the belt: the same Title instance the registry holds, so a
                    // reloaded card can still put it on the line.
                    TitleAtStake = dto.TitleId is null ? null : titles.Find(dto.TitleId),
                    IsBlowOff    = dto.IsBlowOff,
                    Handshake    = dto.Handshake,
                    LoserLeaves  = dto.LoserLeaves,
                    Beats = dto.Beats.Select(x => new MatchBeat
                    {
                        Type      = x.Type,
                        Control   = x.Control,
                        Intensity = x.Intensity,
                        Duration  = x.Duration,
                        StyleHint = x.StyleHint,
                        IncomingIndex = x.IncomingIndex,
                        Against   = x.Against,
                        Phase     = x.Phase,
                        Why       = x.Why
                    }).ToList()
                };

                return new BookedMatch { Plan = plan, StructureName = dto.StructureName };
            }

            var segment = new SegmentModel(
                dto.SegmentName ?? "Segment", dto.SegmentType, dto.Location, dto.IsScripted);
            if (dto.Form is { } form) segment.Form = form;
            segment.Staging  = dto.Staging;
            segment.Register = dto.Register;
            if (dto.TurnWho is { } turner && dto.TurnTo is { } turnTo && byId.TryGetValue(turner, out var tw))
                segment.Turn = new Models.Segment.AlignmentMove(tw, turnTo);
            if (dto.TeaseWho is { } teaser && dto.TeaseTo is { } teaseTo && byId.TryGetValue(teaser, out var sw))
                segment.Tease = new Models.Segment.AlignmentMove(sw, teaseTo);

            foreach (var id in dto.Participants)
                if (byId.TryGetValue(id, out var p)) segment.AddParticipant(p);

            foreach (var a in dto.Actions)
            {
                if (!byId.TryGetValue(a.Performer, out var performer)) continue;

                Wrestler? target = null;
                if (a.Target != null) byId.TryGetValue(a.Target, out target);

                segment.AddAction(new SegmentActionModel
                {
                    ActionType     = a.ActionType,
                    Performer      = performer,
                    Target         = target,
                    Dialogue       = a.Dialogue,
                    HeatImpact     = a.HeatImpact,
                    OvernessImpact = a.OvernessImpact,
                    BaseImpact     = a.BaseImpact,
                    Label          = a.Label
                });
            }

            segment.HistoryTags.AddRange(dto.HistoryTags);

            // A segment whose cast did not survive the roster is not bookable.
            return segment.Participants.Count == 0 ? null : segment;
        }

        private static ShowResult FromDto(ShowResultDto dto) => new()
        {
            OverallRating  = dto.OverallRating,
            FinalCrowdMood = dto.FinalCrowdMood,
            OverrunPenalty = dto.OverrunPenalty,
            BookedMinutes  = dto.BookedMinutes,
            BudgetMinutes  = dto.BudgetMinutes,
            Items = dto.Items.Select(i => new CardItemResult
            {
                Label           = i.Label,
                Kind            = i.Kind,
                DurationMinutes = i.DurationMinutes,
                Score           = i.Score,
                StarRating      = i.StarRating,
                Notes           = new List<string>(i.Notes)
            }).ToList(),
            Finances = dto.Finances is { } f ? FromDto(f) : null,
            Audience = dto.Audience is { } a ? new AudienceReport
            {
                ShowSamenessBefore = a.ShowSamenessBefore,
                ShowSamenessAfter  = a.ShowSamenessAfter,
                SamenessPenalty    = a.SamenessPenalty,
                Filled             = a.Filled,
                UnderrunPenalty    = a.UnderrunPenalty,
                Notes              = new List<string>(a.Notes)
            } : null
        };

        private static MomentDto ToDto(RivalryMoment m) =>
            new() { Date = m.Date is { } d ? Iso(d) : null, Text = m.Text, Major = m.Major };

        private static RivalryMoment FromDto(MomentDto m) => new(ParseOptionalDate(m.Date), m.Text, m.Major);

        private static RivalryDto RivalryOf(Feud f) => new()
        {
            Freshness     = Math.Round(f.Freshness, 2),
            Theme         = f.ChosenTheme,
            UpperHand     = f.UpperHand,
            Wants         = f.FansWant,
            WantedSince   = f.WantedSince is { } since ? Iso(since) : null,
            LastDelivered = f.LastDelivered,
            Peak          = f.PeakLevel,
            Started       = f.Started is { } start ? Iso(start) : null,
            BestStars     = f.BestStars,
            Matches       = f.RunMatches,
            Angles        = f.RunAngles,
            WornTo        = f.WornTo is { } worn ? Iso(worn) : null,
            Recent        = [.. f.Recent],
            Moments       = f.Moments.Select(ToDto).ToList(),
            Past          = f.Past.Select(p => new RivalryRecordDto
            {
                Names = [.. p.Names], Theme = p.Theme, Peak = p.PeakLevel, Ending = p.Ending, Winner = p.Winner,
                Started = p.Started is { } from ? Iso(from) : null, Ended = p.Ended is { } to ? Iso(to) : null,
                Show = p.FinalShow, FinalStars = p.FinalStars, BestStars = p.BestStars, Matches = p.Matches,
                Moments = p.Moments.Select(ToDto).ToList()
            }).ToList()
        };

        private static List<FeudDto> ToDto(FeudBook book) =>
            book.AllIncludingDormant.Select(f => new FeudDto
                {
                    Camps              = f.Camps.Select(c => c.Select(w => w.Id).ToList()).ToList(),
                    // Still written so a save from this build opens in one that predates
                    // multi-party feuds. Such a build loses the third camp; it does not lose
                    // the feud.
                    SideA              = f.SideA.Select(w => w.Id).ToList(),
                    SideB              = f.SideB.Select(w => w.Id).ToList(),
                    Heat               = f.Heat,
                    MatchCount         = f.MatchCount,
                    RememberedMeetings = f.RememberedMeetings,
                    LastMatchDate      = f.LastMatchDate is { } met ? Iso(met) : null,
                    LastAdvanced       = f.LastAdvanced is { } adv ? Iso(adv) : null,
                    DecayedTo          = f.DecayedTo is { } dec ? Iso(dec) : null,
                    Concluded          = f.Concluded,
                    ConcludedOn        = f.ConcludedOn is { } con ? Iso(con) : null,
                    MatchesSinceHot    = f.MatchesSinceHot,
                    ChaptersSettled    = f.ChaptersSettled,
                    Distrust           = Math.Round(f.Distrust, 4),
                    History            = new List<FeudHistoryTag>(f.History),
                    Rivalry            = RivalryOf(f)
                }).ToList();

        private static List<TitleDto> ToDto(TitleRegistry titles) =>
            titles.All.Select(t => new TitleDto
            {
                Id          = t.Id,
                Name        = t.Name,
                Tier        = t.Tier,
                Division    = t.Division,
                Established = Iso(t.Established),
                SideSize    = t.SideSize,
                Standing    = Math.Round(t.Standing, 3),
                Retired     = t.Retired,
                RetiredOn   = t.RetiredOn is { } retired ? Iso(retired) : null,
                Lineage = t.Lineage.Select(r => new TitleReignDto
                {
                    // By id, never by value — champions are live roster instances.
                    Champions    = r.Champions.Select(c => c.Id).ToList(),
                    ReignNumber  = r.ReignNumber,
                    Won          = Iso(r.Won),
                    Lost         = r.Lost is { } lost ? Iso(lost) : null,
                    LastDefended = r.LastDefended is { } defended ? Iso(defended) : null,
                    WonAt        = r.WonAt,
                    LostAt       = r.LostAt,
                    Defences     = r.Defences,
                    Vacated      = r.Vacated
                }).ToList()
            }).ToList();

        private static AudienceDto ToDto(Audience a) => new()
        {
            ShowSameness = Math.Round(a.ShowSameness, 3),
            Acts = a.Acts.Select(kv => new ActDto
            {
                Id = kv.Key, Sameness = Math.Round(kv.Value.Sameness, 3), Streak = kv.Value.Streak,
                LastKind = kv.Value.LastKind, LastGimmick = kv.Value.LastGimmick,
                LastSeen = kv.Value.LastSeen is { } seen ? Iso(seen) : null
            }).OrderBy(x => x.Id, StringComparer.Ordinal).ToList(),
            Recent = a.Recent.Select(s => new ShowShapeDto
            {
                Date = Iso(s.Date), Cast = new List<string>(s.Cast), Formats = new List<string>(s.Formats)
            }).ToList()
        };

        private static Audience FromDto(AudienceDto dto, Dictionary<string, Wrestler> byId)
        {
            var audience = new Audience { ShowSameness = dto.ShowSameness };
            foreach (var act in dto.Acts.Where(x => byId.ContainsKey(x.Id)))
                audience.Acts[byId[act.Id].Id] = new Act
                {
                    Sameness = act.Sameness, Streak = act.Streak, LastKind = act.LastKind,
                    LastGimmick = act.LastGimmick,
                    LastSeen = string.IsNullOrEmpty(act.LastSeen) ? null : ParseDate(act.LastSeen)
                };
            audience.Recent.AddRange(dto.Recent.Select(s => new ShowShape
            {
                Date = ParseDate(s.Date), Cast = new List<string>(s.Cast), Formats = new List<string>(s.Formats)
            }));
            return audience;
        }

        private static TvDealDto ToDto(TvDeal tv) => new()
        {
            FeePerEpisode = tv.FeePerEpisode,
            Start         = Iso(tv.Start),
            End           = Iso(tv.End),
            Episodes      = tv.Episodes.Select(e => new EpisodeDto { Date = Iso(e.Date), Viewers = e.Viewers }).ToList(),
            History       = tv.History.Select(t => new TvTermDto
            {
                Start          = Iso(t.Start),
                End            = Iso(t.End),
                FeePerEpisode  = t.FeePerEpisode,
                Episodes       = t.Episodes,
                AverageViewers = t.AverageViewers,
                RenewedAt      = Math.Round(t.RenewedAt, 4)
            }).ToList()
        };

        private static TvDeal FromDto(TvDealDto tv) => new()
        {
            FeePerEpisode = tv.FeePerEpisode,
            Start         = ParseDate(tv.Start),
            End           = ParseDate(tv.End),
            Episodes      = tv.Episodes.Select(e => new EpisodeRating { Date = ParseDate(e.Date), Viewers = e.Viewers }).ToList(),
            History       = tv.History.Select(t => new TvTerm
            {
                Start          = ParseDate(t.Start),
                End            = ParseDate(t.End),
                FeePerEpisode  = t.FeePerEpisode,
                Episodes       = t.Episodes,
                AverageViewers = t.AverageViewers,
                RenewedAt      = t.RenewedAt
            }).ToList()
        };

        private static ContractDto ToDto(Contract c) => new()
        {
            WrestlerId      = c.WrestlerId,
            Kind            = c.Kind,
            AnnualGuarantee = c.AnnualGuarantee,
            Start           = Iso(c.Start),
            End             = c.End is { } end ? Iso(end) : null,
            DaysTolled      = c.DaysTolled
        };

        private static Contract FromDto(ContractDto c, string wrestlerId) => new()
        {
            WrestlerId      = wrestlerId,
            Kind            = c.Kind,
            AnnualGuarantee = c.AnnualGuarantee,
            Start           = ParseDate(c.Start),
            End             = string.IsNullOrEmpty(c.End) ? null : ParseDate(c.End),
            DaysTolled      = c.DaysTolled
        };

        // ── Dates ────────────────────────────────────────────────────────────
        // Stored as plain ISO strings so a save stays readable and stays stable
        // regardless of the host's culture settings.

        private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

        /// <summary>A date that is allowed to be absent, unlike the clock's.</summary>
        private static DateOnly? ParseOptionalDate(string? value) =>
            DateOnly.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                              System.Globalization.DateTimeStyles.None, out var d)
                ? d
                : null;

        private static DateOnly ParseDate(string? value) =>
            DateOnly.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                              System.Globalization.DateTimeStyles.None, out var d)
                ? d
                : DateOnly.FromDateTime(DateTime.Today);
    }

    /// <summary>A save could not be read, with a message fit to show the player.</summary>
    public class SaveLoadException : Exception
    {
        public SaveLoadException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
