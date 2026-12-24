using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.Rumble;
using WrestlingSim.Models.World;
using SegmentItem = WrestlingSim.Models.Segment.Segment;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// What a tier's money looks like. Every figure is from
    /// docs/wrestling-reference/09-revenue-and-costs.md or 29-benchmarks-and-numbers.md, and
    /// the comment beside it says which line; they are starting coefficients, not
    /// measurements of this game.
    ///
    /// Game tiers map onto the reference's tiers as Local → 5, Independent → 4,
    /// SuperIndie → 3, Established → 2, National → 1, Global → 0.
    /// </summary>
    public sealed record TierEconomics(
        // Net per head after fees. Doc 29 §7: indie $15–75 gross, arena $25–$1,000+; doc 09
        // §3.1 puts a Tier 0 weekly gate at $150–400k net, which is ~$40 a head in a full arena.
        decimal TicketPrice,
        // Doc 29 §7: $8–20 a head at an indie, $3–8 in an arena.
        decimal MerchPerHead,
        // Building, ring crew, security for a normal night. Doc 09 §3.1: $80–250k at Tier 0.
        decimal Operations,
        // Flat rights fee per televised episode. Doc 09 §3.1: $1.5–8M at Tier 0.
        decimal RightsPerEpisode,
        // Doc 29 §7: $250k–1M+ per weekly episode at Tier 0.
        decimal ProductionPerEpisode,
        decimal OpeningCash,
        // Offices, staff, insurance, the ring truck. Charged every day by the clock, show or no
        // show — doc 09 §2's SG&A line, 15–25% of revenue at Tier 0. The guarantees are no
        // longer in here: since contracts they are their own line, on the clock beside it.
        // Solved from the measured typical night so each tier lands where doc 09 §4 puts it.
        decimal DailyOverhead);

    /// <summary>
    /// Sells the house. Two jobs, and the order between them is the design:
    ///
    ///   1. <see cref="Draw"/> reads the card **as advertised** — who is over, how hot the
    ///      feud is, how stale the pairing is, what is on the line — and turns it into a
    ///      reason to buy a ticket. Nothing in it reads a match result, because nobody buying
    ///      a ticket has seen one.
    ///   2. <see cref="Night"/> sells that pull into the building, scaled by the promotion's
    ///      reputation, and writes the P&amp;L.
    ///
    /// Quality reaches money only through reputation, after the show, so a great show pays
    /// on the *next* card. Doc 18 §7: story sells the ticket; quality sells the next ticket.
    /// </summary>
    public static class BoxOffice
    {
        // ── Calibration ──────────────────────────────────────────────────────

        /// <summary>
        /// The card pull of a card the tier can afford: five singles matches between people
        /// picked at random from that tier's opening roster (<see cref="TierOpeningRoster"/>),
        /// no feuds, nothing on the line. A booker who builds stories draws above it; one who
        /// books whoever is free draws at it.
        ///
        /// **Per tier**, because prices are the same for every buyer: a Local promotion can
        /// afford the least over end of the roster, and its audience is the audience for that
        /// card. One figure measured over all ninety put every indie card at a third of a house.
        ///
        /// **Measured, not chosen**, and it moves when the roster or the prices do — the same
        /// contract as <see cref="MatchEngine.TypicalInvestment"/>.
        /// <c>ATypicalCardFillsTypically_AndThatIsMeasuredNotAsserted</c> measures each tier and
        /// fails when they part company; re-measure, do not widen.
        /// </summary>
        public static double TypicalCardPullFor(PromotionTier tier) => tier switch
        {
            PromotionTier.Local       => 0.3379,
            PromotionTier.Independent => 0.4548,
            PromotionTier.SuperIndie  => 0.5849,
            PromotionTier.Established => 0.6756,
            PromotionTier.National    => 0.7686,
            PromotionTier.Global      => 0.8969,
            _                         => 0.3000
        };

        /// <summary>
        /// How full a building a typical card fills at an opening reputation. Doc 29 §7 puts
        /// break-even at a 50–60% house; a promotion booking whoever is free should clear it,
        /// not by much.
        /// </summary>
        public const double TypicalFill = 0.70;

        /// <summary>
        /// How hard demand answers the card. Above 1 because draw is top-heavy: a card twice
        /// as strong as typical sells out, one half as strong plays to a third of a room.
        /// </summary>
        public const double Elasticity = 1.5;

        /// <summary>The top item sells most of the house; the next two sell the rest.</summary>
        public static readonly IReadOnlyList<double> BillingWeights = [0.60, 0.25, 0.15];

        /// <summary>What the venue and the shirt cost take off merchandise. Doc 09 §3.4.</summary>
        public const decimal MerchNetMargin = 0.55m;

        public static TierEconomics For(PromotionTier tier) => tier switch
        {
            //                                price merch  ops       rights/ep  prod/ep      opening    overhead/day
            PromotionTier.Local       => new(12m, 12m,     600m,         0m,        0m,         5_000m,        25m),
            PromotionTier.Independent => new(18m, 12m,   2_000m,         0m,        0m,        25_000m,       270m),
            PromotionTier.SuperIndie  => new(25m, 14m,   8_000m,         0m,        0m,       150_000m,     1_940m),
            PromotionTier.Established => new(30m,  7m,  50_000m,   350_000m,  120_000m,     3_000_000m,    30_800m),
            PromotionTier.National    => new(35m,  6m, 120_000m, 1_500_000m,  350_000m,    25_000_000m,   161_000m),
            PromotionTier.Global      => new(40m,  5m, 200_000m, 4_000_000m,  700_000m,   250_000_000m,   124_800m),
            _                         => new(18m, 12m,   2_000m,         0m,        0m,        25_000m,       230m)
        };

        /// <summary>
        /// What one appearance costs: nothing extra for somebody on a guarantee, whose
        /// appearances are earned against it (doc 11 §2.1); their asking price on the night for
        /// everybody else. One price whoever is buying — <see cref="TalentMarket"/>.
        /// </summary>
        public static decimal AppearanceFee(Wrestler w, Func<Wrestler, decimal>? fee = null) =>
            fee?.Invoke(w) ?? TalentMarket.PerDateAsk(w);

        // ── 1. The draw ──────────────────────────────────────────────────────

        /// <summary>What one item gives the public a reason to buy. Read before the bell.</summary>
        public static ItemDraw DrawOf(ICardItem item, FeudBook? feuds, DateOnly? on,
                                      Func<Wrestler, double>? response = null,
                                      Func<BookedMatch, double>? freshness = null) => item switch
        {
            BookedMatch m => MatchDraw(m, feuds, on, response, freshness),
            SegmentItem s => TalkingDraw(s.Name, s.Participants, feuds, weight: 0.5, response),
            RumblePlan r  => CrowdDraw(r.Name, r.Wrestlers, response),
            RumbleDraw d  => TalkingDraw(d.Name, d.Wrestlers, feuds: null, weight: 0.4, response),
            _             => TalkingDraw(item.Name, item.Wrestlers, feuds, weight: 0.5, response)
        };

        /// <summary>Every item, best reason to buy first.</summary>
        public static List<ItemDraw> Draw(IEnumerable<ICardItem> card, FeudBook? feuds, DateOnly? on,
                                          Func<Wrestler, double>? response = null,
                                          Func<BookedMatch, double>? freshness = null) =>
            card.Where(i => i.Wrestlers.Count > 0)
                .Select(i => DrawOf(i, feuds, on, response, freshness))
                .OrderByDescending(d => d.Pull)
                .ToList();

        /// <summary>
        /// The card's pull, from its top three items. A card is sold on its main event and
        /// the two matches under it; the fifth match on the card sells nobody a ticket.
        /// </summary>
        public static double CardPull(IReadOnlyList<ItemDraw> draws)
        {
            double pull = 0;
            for (int i = 0; i < Math.Min(draws.Count, BillingWeights.Count); i++)
                pull += draws[i].Pull * BillingWeights[i];
            return pull;
        }

        /// <summary>
        /// A match's pull and nothing else: the same figure as <see cref="DrawOf"/>'s, without
        /// building the line a report would print. A promotion planning ahead prices hundreds
        /// of match-ups it will never book for every one it does, and the label, the
        /// headliners' names and the sorted list were most of what that cost.
        /// <c>TheQuickPullIsThePull</c> holds the two together.
        /// </summary>
        public static double PullOf(BookedMatch m, FeudBook? feuds, DateOnly? on,
                                    Func<Wrestler, double>? response = null,
                                    Func<BookedMatch, double>? freshness = null)
        {
            var plan = m.Plan;

            // The two biggest names among the sides' top people, best first; earlier side on a tie.
            Wrestler? first = null, second = null;
            foreach (var side in plan.Sides)
            {
                Wrestler? top = null;
                foreach (var w in side.Members)
                    if (top is null || w.EffectiveOverness > top.EffectiveOverness) top = w;
                if (top is null) continue;

                if (first is null || top.EffectiveOverness > first.EffectiveOverness) { second = first; first = top; }
                else if (second is null || top.EffectiveOverness > second.EffectiveOverness) second = top;
            }
            if (first is null) return 0;

            double Felt(Wrestler w) => w.EffectiveOverness * (response?.Invoke(w) ?? 1.0);
            double stars = second is null
                ? 0.6 * Felt(first) / 100.0
                : (0.6 * Felt(first) + 0.4 * Felt(second)) / 100.0;

            var feud = StoryBetween(plan, feuds);
            double stakes = 1.0 + (plan.TitleAtStake?.Prestige ?? 0) / 100.0 * 0.35;
            if (plan.Stipulation != Stipulation.None) stakes *= 1.10;

            return stars * BuildOf(feud, plan.IsBlowOff) * (freshness?.Invoke(m) ?? feud?.Familiarity(on) ?? 1.0) * stakes;
        }

        private static ItemDraw MatchDraw(BookedMatch m, FeudBook? feuds, DateOnly? on,
                                          Func<Wrestler, double>? response, Func<BookedMatch, double>? freshness = null)
        {
            var plan = m.Plan;

            // The poster: the most over person on each side, best side first.
            var tops = plan.Sides
                .Where(s => s.Members.Count > 0)
                .Select(s => s.Members.MaxBy(w => w.EffectiveOverness)!)
                .OrderByDescending(w => w.EffectiveOverness)
                .ToList();

            var feud = StoryBetween(plan, feuds);
            double stakes = 1.0 + (plan.TitleAtStake?.Prestige ?? 0) / 100.0 * 0.35;
            if (plan.Stipulation != Stipulation.None) stakes *= 1.10;

            return new ItemDraw
            {
                Label      = m.Name,
                Headliners = tops.Select(w => w.RingName).ToList(),
                StarPower  = StarPower(tops, response),
                Acts       = ActsOf(tops, response),
                Build      = BuildOf(feud, plan.IsBlowOff),
                // The match-up's freshness is the feud's, unless the caller knows better — a
                // forecast of shows that have not happened yet carries its own count of them.
                Freshness  = freshness?.Invoke(m) ?? feud?.Familiarity(on) ?? 1.0,
                Stakes     = stakes
            };
        }

        /// <summary>
        /// The story between the sides of a match: the plan's own feud when the builder attached
        /// one, otherwise whatever the book holds between people on *opposite* sides — two tag
        /// partners feuding with each other are not what a match against somebody else sells.
        ///
        /// **Dormant feuds count.** This used <see cref="FeudBook.Among"/>, which returns live
        /// stories only, so a rematch between two people with no heat between them was never
        /// found and was sold as a first meeting however many times it had run. A pairing with
        /// no heat still has a match count, and the match count is what goes stale.
        /// </summary>
        public static Models.MatchPlan.Feud? StoryBetween(Models.MatchPlan.MatchPlan plan, FeudBook? feuds)
        {
            if (plan.Feud is { } own) return own;
            if (feuds is null) return null;

            var sides = plan.Sides.Where(s => s.Members.Count > 0).ToList();
            Models.MatchPlan.Feud? best = null;
            for (int i = 0; i < sides.Count; i++)
                for (int j = i + 1; j < sides.Count; j++)
                    foreach (var a in sides[i].Members)
                        foreach (var b in sides[j].Members)
                            if (feuds.Find(a, b) is { } f
                                && (best is null || f.Heat > best.Heat
                                    || (f.Heat == best.Heat && f.RememberedMeetings > best.RememberedMeetings)))
                                best = f;
            return best;
        }

        /// <summary>A promo or an angle: it sells a ticket at half the rate a match does.</summary>
        private static ItemDraw TalkingDraw(
            string label, IReadOnlyList<Wrestler> people, FeudBook? feuds, double weight,
            Func<Wrestler, double>? response = null)
        {
            var tops = people.OrderByDescending(w => w.EffectiveOverness).ToList();
            var feud = feuds?.Among(people).MaxBy(f => f.Heat);

            return new ItemDraw
            {
                Label      = label,
                Headliners = tops.Take(2).Select(w => w.RingName).ToList(),
                StarPower  = StarPower(tops, response) * weight,
                Acts       = ActsOf(tops, response),
                Build      = BuildOf(feud)
            };
        }

        /// <summary>A battle royal sells on its two biggest names and the spectacle of the rest.</summary>
        private static ItemDraw CrowdDraw(string label, IReadOnlyList<Wrestler> people, Func<Wrestler, double>? response = null)
        {
            var tops = people.OrderByDescending(w => w.EffectiveOverness).ToList();
            return new ItemDraw
            {
                Label      = label,
                Headliners = tops.Take(2).Select(w => w.RingName).ToList(),
                StarPower  = StarPower(tops, response),
                Acts       = ActsOf(tops, response),
                Stakes     = 1.10
            };
        }

        /// <summary>
        /// Doc 18 §7: "both performers are over". The best name counts most, but a star
        /// against nobody sells less than two stars — 60/40 between the top two.
        /// </summary>
        private static double StarPower(IReadOnlyList<Wrestler> bestFirst, Func<Wrestler, double>? response = null)
        {
            // What the audience still feels of each name: all of it, unless the act has gone
            // stale with the people watching (AudienceModel.Response).
            double Pull(Wrestler w) => w.EffectiveOverness * (response?.Invoke(w) ?? 1.0);
            return bestFirst.Count switch
            {
                0 => 0,
                1 => 0.6 * Pull(bestFirst[0]) / 100.0,
                _ => (0.6 * Pull(bestFirst[0]) + 0.4 * Pull(bestFirst[1])) / 100.0
            };
        }

        /// <summary>How much of the headliners' pull the audience still feels — for the report to say so.</summary>
        private static double ActsOf(IReadOnlyList<Wrestler> bestFirst, Func<Wrestler, double>? response)
        {
            if (response is null || bestFirst.Count == 0) return 1.0;
            return bestFirst.Count == 1
                ? response(bestFirst[0])
                : 0.6 * response(bestFirst[0]) + 0.4 * response(bestFirst[1]);
        }

        /// <summary>
        /// The build: up to half again for a feud at Nuclear heat, discounted by how much the
        /// crowd has learned to distrust the booker's endings.
        /// </summary>
        private static double BuildOf(Models.MatchPlan.Feud? feud, bool final = false) =>
            feud is null
                ? 1.0
                : 1.0 + 0.5 * Math.Min(feud.Heat, Models.MatchPlan.Feud.NuclearThreshold)
                          / Models.MatchPlan.Feud.NuclearThreshold * feud.Credibility
                  // Levels 8 to 10 are rare, and people who never tune in tune in for them.
                  + Math.Max(0, feud.Level - 7) * 0.08 * feud.Credibility
                  // An advertised ending is worth more the bigger the story it ends.
                  + (final ? Math.Max(0, feud.Level - 4) * 0.04 * feud.Credibility : 0);

        // ── 2. The night ─────────────────────────────────────────────────────

        /// <summary>What reputation does to demand: ×0.75 at nothing, ×1.0 at 50, ×1.25 at 100.</summary>
        public static double ReputationFactor(double reputation) =>
            0.75 + 0.5 * Math.Clamp(reputation, 0, 100) / 100.0;

        /// <summary>How many want to come to a building of this size for a card this strong.</summary>
        public static int Demand(int capacity, double cardPull, double reputation, PromotionTier tier,
                                 double interest = 1.0)
        {
            if (capacity <= 0 || cardPull <= 0) return 0;
            double ratio = TypicalFill * interest
                         * Math.Pow(cardPull / TypicalCardPullFor(tier), Elasticity)
                         * ReputationFactor(reputation);
            return (int)Math.Round(capacity * ratio);
        }

        /// <summary>
        /// Net per head, in whole dollars. Rounded because the report prints the gate as
        /// "attendance × price", and a $19.20 price printed as $19 made that multiplication
        /// visibly wrong.
        /// </summary>
        public static decimal PriceFor(TierEconomics e, ShowType type) => Math.Round(type switch
        {
            ShowType.PremiumEvent => e.TicketPrice * 1.6m,
            ShowType.HouseShow    => e.TicketPrice * 0.8m,
            _                     => e.TicketPrice
        });

        public static decimal OperationsFor(TierEconomics e, ShowType type) => type switch
        {
            ShowType.PremiumEvent => e.Operations * 2.5m,
            ShowType.HouseShow    => e.Operations * 0.5m,
            _                     => e.Operations
        };

        /// <summary>
        /// Rights money for the night. Only a promotion with television has any, and only a
        /// televised night or a premium event earns it — the premium event is in the deal,
        /// which is the streaming-era arrangement in doc 09 §3.2. The fee is the deal's when
        /// there is one, and the tier's going rate when there is not.
        /// </summary>
        public static decimal RightsFor(Promotion p, ShowType type, TvDeal? deal = null)
        {
            if (!p.HasTelevision) return 0m;
            decimal perEpisode = deal?.FeePerEpisode ?? For(p.Tier).RightsPerEpisode;
            return type switch
            {
                ShowType.Television   => perEpisode,
                ShowType.PremiumEvent => perEpisode * 2m,
                _                     => 0m
            };
        }

        public static decimal ProductionFor(Promotion p, ShowType type) =>
            !p.HasTelevision ? 0m : type switch
            {
                ShowType.Television   => For(p.Tier).ProductionPerEpisode,
                ShowType.PremiumEvent => For(p.Tier).ProductionPerEpisode * 2m,
                _                     => 0m
            };

        /// <summary>
        /// Merchandise is top-heavy — doc 09 §3.4, the #1 mover outsells the bottom forty —
        /// so the spend per head follows the most over person in the building.
        /// </summary>
        private static decimal Merch(TierEconomics e, int attendance, IEnumerable<Wrestler> people)
        {
            double top = people.Select(w => w.EffectiveOverness).DefaultIfEmpty(0).Max();
            decimal starFactor = (decimal)(0.5 + top / 100.0);
            return Math.Round(attendance * e.MerchPerHead * starFactor * MerchNetMargin);
        }

        /// <summary>
        /// The night's books, with the run of towns projected from the cast as booked. Once the
        /// run has been worked, <see cref="Worked"/> settles it on the nights actually worked.
        ///
        /// Call this **before** the card is simulated. Familiarity, heat and overness all move
        /// when a match is run, and the house was sold on what they were beforehand.
        /// </summary>
        public static ShowFinances Night(
            ScheduledShow show, Promotion promotion, double reputation, FeudBook? feuds,
            TvDeal? deal = null, Func<Wrestler, decimal>? fee = null, double interest = 1.0,
            Func<Wrestler, double>? response = null, Func<BookedMatch, double>? freshness = null)
        {
            var e = For(promotion.Tier);
            var draws = Draw(show.Card, feuds, show.Date, response, freshness);
            double pull = CardPull(draws);
            bool hasCard = draws.Count > 0;

            int capacity = hasCard ? show.Attendance : 0;
            // A thin card sells fewer tickets and fewer people sit down for it: the whole card
            // counts, not only the top of it.
            double depth = AudienceModel.CardDepth(show);
            int demand = Demand(capacity, pull, reputation, promotion.Tier, interest * depth);
            int attendance = Math.Min(capacity, demand);
            decimal price = PriceFor(e, show.Type);

            var onCard = show.Card.SelectMany(i => i.Wrestlers).Distinct().ToList();

            return new ShowFinances
            {
                Draws            = draws,
                CardPull         = pull,
                CardDepth        = depth,
                Capacity         = capacity,
                Demand           = demand,
                TicketPrice      = price,
                Gate             = attendance * price,
                Merchandise      = Merch(e, attendance, onCard),
                MediaRights      = hasCard ? RightsFor(promotion, show.Type, deal) : 0m,
                // A premium event is in the deal and watched like an episode. Leaving it unrated
                // meant a promotion running only premium events renewed at the floor every term.
                TuneIn           = hasCard && promotion.HasTelevision
                                   && show.Type is ShowType.Television or ShowType.PremiumEvent
                                       ? Television.TuneIn(promotion.Tier, pull, reputation, interest * depth)
                                       : 0,
                Talent           = onCard.Sum(w => AppearanceFee(w, fee)),
                Operations       = hasCard ? OperationsFor(e, show.Type) : 0m,
                Production       = hasCard ? ProductionFor(promotion, show.Type) : 0m,
                Road             = Road(show, promotion, reputation, onCard, fee, interest),
                ReputationBefore = reputation,
                ReputationAfter  = reputation
            };
        }

        /// <summary>
        /// A run of towns sold as house shows, one a night. The poster is the cast paired off,
        /// best against next-best; there are no feuds or belts on a house show to sell it with.
        ///
        /// Every town is the same town: markets that cool when they are run (B5) are not
        /// built, so the fifth night sells exactly what the first did.
        /// </summary>
        private static RoadTakings? Road(
            ScheduledShow show, Promotion promotion, double reputation,
            IReadOnlyCollection<Wrestler> onCard, Func<Wrestler, decimal>? fee, double interest)
        {
            if (show.Loop is not { IsBookable: true } loop) return null;

            var e = For(promotion.Tier);
            var cast = loop.Cast.OrderByDescending(w => w.EffectiveOverness).ToList();

            // A house show matches its cast against each other, so the poster is the cast paired
            // off best against next-best. Pricing each name alone, as if they were wrestling
            // nobody, put Rollins, Punk and Orton in a 41% house.
            var poster = cast.Chunk(2)
                .Select(pair => new ItemDraw
                {
                    Label      = string.Join(" vs ", pair.Select(w => w.RingName)),
                    Headliners = pair.Select(w => w.RingName).ToList(),
                    StarPower  = StarPower(pair)
                })
                .ToList();

            int capacity = promotion.TypicalAttendanceFor(ShowType.HouseShow);
            int attendance = Math.Min(capacity, Demand(capacity, CardPull(poster), reputation, promotion.Tier, interest));
            int towns = loop.Towns;

            var onTelevision = onCard.ToHashSet();
            decimal talent = cast.Sum(w => loop.NightsFor(w, onTelevision) * AppearanceFee(w, fee));

            return new RoadTakings
            {
                Towns              = towns,
                CapacityPerNight   = capacity,
                AttendancePerNight = attendance,
                Headliners         = poster.Take(BillingWeights.Count).Select(p => p.Label).ToList(),
                Gate               = towns * attendance * PriceFor(e, ShowType.HouseShow),
                Merchandise        = towns * Merch(e, attendance, cast),
                Talent             = talent,
                Operations         = towns * OperationsFor(e, ShowType.HouseShow)
            };
        }

        /// <summary>
        /// The road as it was actually worked: the houses were sold in advance, but nobody is
        /// paid for a town they went home hurt before.
        /// </summary>
        public static RoadTakings Worked(RoadTakings projected, LoopResult worked, Func<Wrestler, decimal>? fee = null) => new()
        {
            Towns              = projected.Towns,
            CapacityPerNight   = projected.CapacityPerNight,
            AttendancePerNight = projected.AttendancePerNight,
            Headliners         = projected.Headliners,
            Gate               = projected.Gate,
            Merchandise        = projected.Merchandise,
            Talent             = worked.Workers.Sum(w => w.NightsWorked * AppearanceFee(w.Wrestler, fee)),
            Operations         = projected.Operations
        };

        // ── After the bell ───────────────────────────────────────────────────

        /// <summary>
        /// How far one show moves reputation toward its own rating. A premium event is
        /// remembered longest; a weekly episode is one of many.
        /// </summary>
        public static double ReputationWeight(ShowType type) => type switch
        {
            ShowType.PremiumEvent => 0.20,
            ShowType.HouseShow    => 0.05,
            _                     => 0.10
        };

        /// <summary>Reputation after a show: a step toward what the show was worth.</summary>
        public static double ReputationAfter(double before, double showRating, ShowType type) =>
            Math.Clamp(before + ReputationWeight(type) * (showRating - before), 0, 100);

        /// <summary>
        /// The one-line reading of whether the night sold and whether it delivered, measured
        /// against the promotion's own reputation rather than an absolute bar — a three-star
        /// show is a triumph for one company and a bad night for another.
        /// Null when the night was unremarkable on both counts.
        /// </summary>
        public static string? Verdict(ShowFinances f, double showRating)
        {
            if (!f.HadCard) return null;

            bool drewWell   = f.Fill >= 0.90;
            bool drewPoorly = f.Fill < 0.55;
            bool ratedWell   = showRating >= f.ReputationBefore + 8;
            bool ratedPoorly = showRating <= f.ReputationBefore - 8;

            return (drewWell, drewPoorly, ratedWell, ratedPoorly) switch
            {
                (true, _, true, _)  => "Sold and delivered. The next card inherits both.",
                (true, _, _, true)  => "The card sold the house and the show let it down. The next one pays for that.",
                (_, true, true, _)  => "A good show for a room that didn't come. Quality sells the next ticket, not this one.",
                (_, true, _, true)  => "Nobody came, and the ones who did saw why.",
                (true, _, _, _)     => "The card sold the house.",
                (_, true, _, _)     => "Below break-even. The card didn't give enough people a reason to come.",
                _                   => null
            };
        }
    }
}
