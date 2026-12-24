using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.World;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// The rivals' day. Their shows are abstract — no beats are worked — but their business is
    /// not: the house is sold through the same box office as the player's, at the same prices,
    /// against the same competition, and a promotion that runs out of money closes.
    /// </summary>
    public static partial class World
    {
        /// <summary>How far below zero a rival's cash can go before it closes: half what it opened with.</summary>
        public const decimal FoldAt = -0.5m;

        public static void Tick(Career career)
        {
            _ticking = true;
            _holdings = null;
            try { TickEveryone(career); }
            finally { _ticking = false; _holdings = null; }
        }

        /// <summary>
        /// Where a week's time goes, by phase, when somebody is measuring (a probe or the
        /// browser benchmark sets it); null, and free, otherwise.
        /// </summary>
        [ThreadStatic] public static Dictionary<string, (int Count, long Ticks)>? Phases;

        private static void Timed(string phase, Action act)
        {
            if (Phases is not { } phases) { act(); return; }
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            act();
            var (count, ticks) = phases.GetValueOrDefault(phase);
            phases[phase] = (count + 1, ticks + System.Diagnostics.Stopwatch.GetTimestamp() - started);
        }

        private static void TickEveryone(Career career)
        {
            var today = career.CurrentDate;

            foreach (var rival in career.Rivals.Where(r => r.IsActive).ToList())
            {
                var profile = Profile(rival.Motive);
                var economics = BoxOffice.For(rival.Promotion.Tier);

                // The office and the guarantees, every day.
                var overhead = economics.DailyOverhead * (decimal)profile.Overhead;
                var payroll = rival.DailyPayroll;
                rival.Books.Cash -= overhead + payroll;
                rival.Books.Overheads += overhead;
                rival.Books.Payroll += payroll;

                if (!rival.Frozen) Timed("settle", () => SettleContracts(career, rival));

                // Its audience and its belts live on the same clock as the player's.
                AudienceModel.Decay(rival.Audience);
                foreach (var title in rival.Titles.Active) TitleEconomy.ApplyDailyDrift(title, today);

                while (rival.Television is { } deal && today >= deal.End)
                {
                    var term = Television.Renew(deal, rival.Promotion.Tier);
                    career.AddNews($"{rival.Name} renewed its television deal at ×{term.RenewedAt:0.00}.");
                }

                if (today >= rival.NextShow)
                {
                    Timed("night " + rival.Promotion.Tier, () => RunNight(career, rival, today));
                    rival.NextShow = today.AddDays(rival.Promotion.TypicalShowIntervalDays);
                }

                // Talent business once a week, on a day of its own.
                if (!rival.Frozen && (today.DayNumber + Math.Abs(StableSeed.From(rival.Id))) % 7 == 0)
                    Timed("plan " + rival.Promotion.Tier, () => Plan(career, rival));

                if (rival.Books.Cash < rival.Books.OpeningCash * FoldAt)
                    Fold(career, rival);
            }
        }

        // ── The night ────────────────────────────────────────────────────────

        /// <summary>
        /// A rival's show. **Its card is a real card** — the same item types the player books:
        /// singles, tag and three-way matches, title matches, promos — sold through the same box
        /// office, in front of the rival's own audience, with its own match-up memory and its own
        /// belts. "Abstract" means one thing only: the matches are not worked beat by beat. An
        /// item's rating comes from who is in it and what kind of item it is, not from
        /// <see cref="MatchEngine"/>.
        ///
        /// It used to be five singles pairings and nothing else. That was a shortcut taken under
        /// the word "abstract", and it left a rival with no way to vary a show, defend a title,
        /// or pay for a thin roster.
        /// </summary>
        private static void RunNight(Career career, RivalPromotion rival, DateOnly today)
        {
            var type = NextShowType(rival.Promotion, today, rival.Nights.Select(n => (n.Date, n.Type)));

            var available = rival.Contracts
                .Select(c => career.FindWrestler(c.WrestlerId))
                .OfType<Wrestler>()
                .Where(w => !w.CannotWork(today)
                         && career.NonCompeteOf(w) is null
                         && !career.IsGuaranteed(w)
                         && (HolderOf(career, w) is not { } holder || holder == rival))
                .ToList();

            double Response(Wrestler w) => AudienceModel.Response(rival.Audience, w, rival.Promotion.Tier, type);

            // Two people click or do not, wherever they work.
            rival.Feuds.Salt = career.FeudBook.Salt;

            var show = new ScheduledShow
            {
                Date = today, Type = type,
                Attendance = rival.Promotion.TypicalAttendanceFor(type),
                RuntimeMinutes = rival.Promotion.DefaultRuntimeFor(type),
                Name = rival.Name
            };
            // How fresh a match-up is with this audience: what its book remembers of it.
            double Freshness(BookedMatch m) =>
                BoxOffice.StoryBetween(m.Plan, rival.Feuds)?.Familiarity(today) ?? 1.0;

            show.Card.AddRange(BookCard(rival, available, type, today, rival.Nights.Count, Response, Freshness, stories: rival.Feuds));
            foreach (var m in show.Card.OfType<BookedMatch>()) Dress(m, rival.Feuds, rival.Stipulations, type, today);
            if (show.Card.Count == 0) return;

            // Read before anything is worked, like the player's: the house is sold on the card as
            // advertised, and how new each act's part is depends on memory the night will change.
            var novelty = AudienceModel.Novelty(rival.Audience, show.Card, rival.Feuds, today);
            var f = BoxOffice.Night(show, rival.Promotion, rival.Books.Reputation, rival.Feuds, rival.Television,
                w => rival.ContractOf(w)?.IsGuaranteed == true ? 0m : career.PerDateAsk(w), career.Interest,
                Response, Freshness);

            // The booker's direction, kept month to month; then who wins each match, and the
            // match written the way the player's quick path writes one (Part 5).
            var rng = new Random(StableSeed.From(rival.Id, today.DayNumber));
            if (rival.Direction is not { } direction || today.DayNumber - direction.Decided.DayNumber >= 28)
                Direct(career, rival);
            var matches = show.Card.OfType<BookedMatch>().ToList();
            int talking = show.Card.Where(c => c is not BookedMatch).Sum(c => c.DurationMinutes);
            int share = matches.Count == 0 ? 0
                : (int)(rival.Promotion.DefaultRuntimeFor(type) * AudienceModel.FullCard - talking) / matches.Count;
            for (int i = 0; i < matches.Count; i++)
            {
                int winner = Winner(rival, matches[i], type, rng);
                bool main = i == matches.Count - 1;
                Write(rival, matches[i], winner, type, mainEvent: main, opener: i == 0 && matches.Count >= 5,
                      minutes: main ? (int)(share * 1.4) : share);
            }

            // What the forecast would have expected of each item, for anybody measuring the two
            // against each other (a probe sets Observed; null and free otherwise).
            var imagined = Observed is null ? null
                : show.Card.Select(item => ExpectedItemRating(rival, item, Response, Freshness, type, today)).ToList();
            var features = Observed is null ? null
                : show.Card.Select(item => (Skill: item.Wrestlers.Average(w => w.RingSkills.GetOverallSkill()),
                                            Over: item.Wrestlers.Average(w => w.EffectiveOverness),
                                            Acts: item.Wrestlers.Average(Response),
                                            Fresh: item is BookedMatch bm ? Freshness(bm) : 1.0,
                                            Charisma: item.Wrestlers.Average(w => w.Charisma),
                                            Psych: item.Wrestlers.Average(w => (double)w.Mental.Psychology))).ToList();

            // **One set of consequences** (Part 4): the night is worked by the same engine and
            // run through the same show simulator as the player's — popularity from results,
            // fatigue and sharpness, injuries, feuds, belts, what each wrestler gets better at —
            // against this promotion's own feuds, belts and audience.
            var result = new ShowSimulator(rival.Feuds, seed: StableSeed.From(rival.Id, today.DayNumber, "night"),
                                           titles: rival.Titles, tier: rival.Promotion.Tier, response: Response,
                                           creative: Promos.CreativeOf(rival.Promotion),
                                           stipulations: rival.Stipulations)
                .Simulate(show.ToShow());
            if (Observed is { } observed)
                for (int i = 0; i < show.Card.Count && i < result.Items.Count; i++)
                    observed.Add(new ObservedItem(rival.Promotion.Tier, type, show.Card[i] is BookedMatch, show.Card[i] is BookedMatch { Plan.TitleAtStake: not null },
                        show.Card[i].DurationMinutes, imagined![i], result.Items[i].RawScore, result.Items[i].Score,
                        features![i].Skill, features[i].Over, features[i].Acts, features[i].Fresh, features[i].Charisma, features[i].Psych,
                        Profile(rival.Motive).RatingBias));

            var winners = result.Items.Select(r => r.MatchResult).OfType<Models.MatchPlan.MatchEngineResult>()
                .SelectMany(m => m.WinningSide).Select(w => w.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var lines = show.Card.Select(Describe).ToList();

            double rating = result.OverallRating;

            // What the night did to this audience's patience, and what their patience did to it.
            var crowd = AudienceModel.Observe(rival.Audience, show, novelty, result, winners);
            rating = Math.Clamp(rating * (1 - crowd.SamenessPenalty) * (1 - crowd.UnderrunPenalty), 5, 95);

            foreach (var t in result.TitleUpdates.Where(t => t.Event is not (TitleEvent.Retained or TitleEvent.NonTitleLoss)))
                career.AddNews($"{t.Champion?.RingName ?? "Nobody"} won the {t.Title.Name}.");

            rival.Books.Cash += f.Net;
            rival.Books.Reputation = BoxOffice.ReputationAfter(rival.Books.Reputation, rating, type);

            int viewers = 0;
            if (f.WasTelevised)
            {
                viewers = (int)Math.Round(f.TuneIn * Television.Retention(rating));
                rival.Television?.Episodes.Add(new EpisodeRating { Date = today, Viewers = viewers });
            }

            // Appearances and what each wrestler worked were recorded by the show simulator, as
            // for the player's shows.

            rival.Nights.Add(new RivalNight
            {
                Date = today, Type = type, Rating = Math.Round(rating, 1),
                Attendance = f.Attendance, Capacity = f.Capacity, Viewers = viewers, Net = f.Net,
                Headline = f.Draws.FirstOrDefault()?.Label ?? "",
                Card = lines, Filled = crowd.Filled
            });
            if (rival.Nights.Count > 12) rival.Nights.RemoveAt(0);
        }

        /// <summary>One worked rival item beside what the forecast imagined of it: for calibration probes.</summary>
        public sealed record ObservedItem(PromotionTier Tier, ShowType Type, bool Match, bool Title, int Minutes,
            double Imagined, double Raw, double Score, double Skill, double Over, double Acts, double Fresh,
            double Charisma, double Psych, double Bias);

        [ThreadStatic] public static List<ObservedItem>? Observed;

        private static string Describe(ICardItem item) => item switch
        {
            BookedMatch { Plan.TitleAtStake: { } title } m => $"{m.Name} — for the {title.Name}",
            BookedMatch m when m.Plan.Sides.Count > 2      => $"{m.Name} — three-way",
            BookedMatch m when m.Plan.IsTagMatch           => $"{m.Name} — tag",
            BookedMatch m                                  => m.Name,
            _                                              => item.Name
        };

        private static BookedMatch AbstractMatch(Title? title, params IEnumerable<Wrestler>[] sides) => new()
        {
            Plan = new Models.MatchPlan.MatchPlan
            {
                Sides = sides.Select(s => new Models.MatchPlan.MatchSide { Members = s.ToList() }).ToList(),
                TitleAtStake = title
            },
            StructureName = "Abstract"
        };

        /// <summary>
        /// Builds the card: titles first, then something that is not a singles match, then
        /// talking, then singles until the slot is filled — each pairing chosen by what it would
        /// draw *as this audience now sees those people and that match-up*, so a rival with
        /// options rotates away from a stale match and one without cannot.
        ///
        /// The make-up is still a fixed recipe. Choosing it is the planner's job (plan §8); what
        /// this gives it is the vocabulary.
        /// </summary>
        /// <remarks>
        /// Takes the audience's response and the match-ups' freshness as functions, not as the
        /// rival's own books, so that the forecast (<see cref="Forecast"/>) can book the shows
        /// that have not happened yet with this very code. One booker; if the forecast booked
        /// differently it would be planning for a world that does not exist.
        /// </remarks>
        /// <summary>
        /// How over somebody would have had to be for the booker to have so much as looked at
        /// them when it built a card — by division, and for the talking, which is anybody.
        ///
        /// Every choice <see cref="BookCard"/> makes is from the top few of some list, ranked
        /// by overness as this audience now feels it. If a list was full and its last name
        /// ranked above somebody, adding that somebody would not have changed the list, and so
        /// not the card. This records the lowest such last name across every list the card was
        /// built from, and marks a division <see cref="Open"/> where some list was short — where
        /// anybody at all would have got in.
        ///
        /// It is what lets a promotion planning ahead know that a free agent could not make its
        /// cards without booking a month of shows to find out. It decides nothing; it reports.
        /// </summary>
        public sealed class CutLine
        {
            public ShowType Type { get; init; }
            public HashSet<Division> Present { get; } = new();
            public HashSet<Division> Open { get; } = new();
            public Dictionary<Division, double> Lowest { get; } = new();
            public bool AnybodyOpen { get; private set; }
            public double AnybodyLowest { get; private set; } = double.PositiveInfinity;

            internal void See(Division division, int have, int full, double last)
            {
                if (have < full) { Open.Add(division); return; }
                Lowest[division] = Math.Min(Lowest.GetValueOrDefault(division, double.PositiveInfinity), last);
            }

            internal void SeeAnybody(int have, int full, double last)
            {
                if (have < full) AnybodyOpen = true;
                else AnybodyLowest = Math.Min(AnybodyLowest, last);
            }

            /// <summary>Whether somebody this over, in this division, could have been on the card.</summary>
            public bool CouldHaveBooked(Division division, double felt) =>
                !Present.Contains(division) || Open.Contains(division) || AnybodyOpen
                || felt >= AnybodyLowest
                || (Lowest.TryGetValue(division, out double lowest) && felt >= lowest);
        }

        public static List<ICardItem> BookCard(
            RivalPromotion rival, IReadOnlyList<Wrestler> available, ShowType type, DateOnly today, int index,
            Func<Wrestler, double> response, Func<BookedMatch, double> freshness, CutLine? cut = null,
            FeudBook? stories = null)
        {
            double target = rival.Promotion.DefaultRuntimeFor(type) * AudienceModel.FullCard;

            // A part-timer works the big nights only (Part 3); nobody retired works at all.
            available = available.Where(w => !w.IsRetired && (!w.IsPartTime || type == ShowType.PremiumEvent)).ToList();
            var used = new HashSet<Wrestler>();
            var talking = new List<ICardItem>();
            var matches = new List<BookedMatch>();
            int minutes = 0;

            // Asked many times for the same people on one night; the answers do not change within it.
            var responses = new Dictionary<Wrestler, double>();
            var asked = response;
            response = w => responses.TryGetValue(w, out double r) ? r : responses[w] = asked(w);
            double Pull(ICardItem i) => i is BookedMatch m
                ? BoxOffice.PullOf(m, null, today, response, freshness)
                : BoxOffice.DrawOf(i, null, today, response, freshness).Pull;
            double Key(Wrestler w) => w.EffectiveOverness * response(w);

            // Everybody ranked once. The ranking cannot change within a night, and every list
            // below is the top of it with some people taken out — so they walk this rather than
            // sorting the roster again each time they are asked, which at a hundred and eighty
            // names was most of what a forecast cost (measured 15 Nov).
            var ranked = available.OrderByDescending(Key).ThenBy(w => w.Id, StringComparer.Ordinal).ToList();
            var byDivision = ranked.GroupBy(w => w.Division).ToDictionary(g => g.Key, g => g.ToList());
            IEnumerable<Wrestler> Free(Division d) =>
                byDivision.TryGetValue(d, out var list) ? list.Where(w => !used.Contains(w)) : [];
            if (cut is not null) foreach (var w in available) cut.Present.Add(w.Division);

            void Book(BookedMatch m)
            {
                matches.Add(m);
                minutes += m.DurationMinutes;
                foreach (var w in m.Wrestlers) used.Add(w);
            }

            // 1. The belts. A vacant one is filled on any night; a champion defends on the big one,
            //    against whoever in the division is the freshest draw. A thin division runs out.
            foreach (var title in rival.Titles.Active.Where(t => t.SideSize == 1).OrderByDescending(t => t.Prestige))
            {
                var division = Free(title.Division).ToList();
                var champion = title.Champion;
                if (champion is not null && (type != ShowType.PremiumEvent || !division.Contains(champion))) continue;

                var holder = champion ?? division.FirstOrDefault();
                if (holder is null) { cut?.Open.Add(title.Division); continue; }

                var challengers = division.Where(w => w != holder).Take(8).ToList();
                cut?.See(title.Division, challengers.Count, 8, challengers.Count == 0 ? 0 : Key(challengers[^1]));

                // The booker's plan for the belt comes first: whoever it means to take it next
                // gets the shot, if they can work tonight (Part 5).
                if (rival.Direction?.NextChampion.TryGetValue(title.Name, out var planned) == true
                    && division.FirstOrDefault(w => w.Id == planned && w != holder) is { } next)
                    challengers = [next];
                // Failing a plan, somebody the champion already has a story with.
                else if (stories is not null && champion is not null
                         && Tellable(stories, division, today).FirstOrDefault(f => f.Participants.Count() == 2 && f.Participants.Contains(champion) && f.Level >= 3) is { } theirs)
                    challengers = [theirs.Participants.First(w => w != champion)];

                var best = challengers
                    .Select(c => AbstractMatch(title, [holder], [c]))
                    .Select(m => (Match: m, Pull: Pull(m)))
                    .OrderByDescending(x => x.Pull).ThenBy(x => x.Match.Name, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (best.Match is not null) Book(best.Match);
            }

            // The rivalries it is telling. A forecast does not pass any: which stories will be
            // running in a month is not something a booker can know, and what they are worth on
            // average is already in the ratings the forecast was fitted to.
            if (stories is not null)
            {
                int told = 0;
                foreach (var feud in Tellable(stories, available, today))
                {
                    if (told >= StoriesOn(type)) break;
                    if (feud.Participants.Any(used.Contains)) continue;
                    if (WantsTheMatch(feud, type, today)) Book(AbstractMatch(null, feud.Camps[0], feud.Camps[1]));
                    else
                    {
                        var angle = Angle(feud);
                        talking.Add(angle);
                        minutes += angle.DurationMinutes;
                        foreach (var w in feud.Participants) used.Add(w);
                    }
                    told++;
                }
            }

            // 2. Not another singles match: a tag one week, a three-way now and then — from the
            //    middle of the card, leaving the top two of a division for their own matches.
            var deepest = available.Select(w => w.Division).Distinct()
                .OrderByDescending(d => Free(d).Count()).FirstOrDefault();
            var depth = Free(deepest).ToList();
            var middle = depth.Skip(2).ToList();
            if (cut is not null)
            {
                // One more person could make another division the deepest, or get into the six
                // this match is drawn from.
                foreach (var d in cut.Present)
                    if (d != deepest && Free(d).Count() + 1 >= depth.Count) cut.Open.Add(d);
                cut.See(deepest, depth.Count, 6, depth.Count < 6 ? 0 : Key(depth[5]));
            }
            if (index % 2 == 0 && middle.Count >= 4)
                Book(AbstractMatch(null, [middle[0], middle[3]], [middle[1], middle[2]]));
            else if (index % 3 == 0 && middle.Count >= 3)
                Book(AbstractMatch(null, [middle[0]], [middle[1]], [middle[2]]));

            // 3. Talking, on television: somebody the audience came to see, not wrestling tonight.
            if (type == ShowType.Television && talking.Count == 0)
            {
                var names = ranked.Where(w => !used.Contains(w)).Take(2).ToList();
                cut?.SeeAnybody(names.Count, 2, names.Count == 0 ? 0 : Key(names[^1]));
                if (index % 2 == 1 && names.Count == 2)
                {
                    talking.Add(Factories.SegmentFactory.CreateConfrontation(names[0], names[1], "", ""));
                    used.Add(names[0]); used.Add(names[1]);
                }
                else if (names.Count >= 1)
                {
                    talking.Add(Factories.SegmentFactory.CreatePromo(names[0], ""));
                    used.Add(names[0]);
                }
                minutes += talking.Sum(t => t.DurationMinutes);
            }

            // 4. Singles until the slot is filled. Everybody once; then, if the roster has run out
            //    and the slot is still short, people work a second time — which is what a thin
            //    roster has to do, and what burns its match-ups.
            var worked = matches.SelectMany(m => m.Wrestlers).Concat(talking.SelectMany(t => t.Wrestlers))
                .GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
            // In the order the divisions first appear among those available, as before.
            var divisions = available.Select(w => w.Division).Distinct().Select(d => byDivision[d]).ToList();
            var pairs = new Dictionary<(Wrestler, Wrestler), (BookedMatch Match, double Pull)>();
            var booked = matches.Where(x => x.Plan.Sides.Count == 2 && !x.Plan.IsTagMatch && x.Wrestlers.Count == 2)
                .Select(x => (x.Wrestlers[0], x.Wrestlers[1])).ToHashSet();
            for (int pass = 1; pass <= 2 && minutes < target; pass++)
            {
                while (minutes < target)
                {
                    (BookedMatch? Match, double Pull) best = (null, 0);
                    foreach (var g in divisions)
                    {
                        var pool = g.Where(w => worked.GetValueOrDefault(w) < pass).Take(10).ToList();
                        cut?.See(g[0].Division, pool.Count, 10, pool.Count == 0 ? 0 : Key(pool[^1]));
                        for (int a = 0; a < pool.Count; a++)
                            for (int b = a + 1; b < pool.Count; b++)
                            {
                                if (!pairs.TryGetValue((pool[a], pool[b]), out var pair))
                                {
                                    var made = AbstractMatch(null, [pool[a]], [pool[b]]);
                                    pair = pairs[(pool[a], pool[b])] = (made, Pull(made));
                                }
                                if (booked.Contains((pool[a], pool[b])) || booked.Contains((pool[b], pool[a]))) continue;
                                if (best.Match is null || pair.Pull > best.Pull
                                    || (pair.Pull == best.Pull && string.CompareOrdinal(pair.Match.Name, best.Match.Name) < 0))
                                    best = pair;
                            }
                    }
                    if (best.Match is null) break;

                    Book(best.Match);
                    booked.Add((best.Match.Wrestlers[0], best.Match.Wrestlers[1]));
                    foreach (var w in best.Match.Wrestlers) worked[w] = worked.GetValueOrDefault(w) + 1;
                }
            }

            // Running order: talking opens, the biggest match closes.
            var card = new List<ICardItem>(talking);
            card.AddRange(matches.OrderBy(Pull).ThenBy(m => m.Name, StringComparer.Ordinal));
            return card;
        }

        /// <summary>
        /// What an item is worth on the same 0–100 scale as the player's, without working it —
        /// what the planner's forecast imagines of a card it has not run.
        ///
        /// **Fitted to the engine** (15 Nov 2026). Since Part 4 every rival night is worked by the
        /// match engine, so this is no longer a model of its own: it is the engine summarised, as
        /// the living-world plan requires of any cheap version. 1,556 rival matches and 131
        /// promos from eight months of a small world (<c>ItemCalibrationProbe</c>), least squares:
        /// a match is ability, popularity, psychology, the crowd's appetite for these acts and the
        /// time it is given (R² 0.90, typical error 5 points, fitted to the item's score on the
        /// night — after the card's own marks, like two matches in a row — because that is what a
        /// night's rating is made of); a promo is charisma, appetite and
        /// time (R² 0.999). The old hand formula was 13 points out on average — too kind to
        /// indies, too hard on the global major. How stale the match-up is could not be fitted
        /// (nearly every rival match-up in the sample was fresh), so it keeps a mild discount in
        /// the direction the engine applies one. Refit when the engine changes; the
        /// forecast-against-the-world test is what notices.
        /// </summary>
        public static double ExpectedItemRating(
            RivalPromotion rival, ICardItem item,
            Func<Wrestler, double>? response = null, Func<BookedMatch, double>? freshness = null,
            ShowType? type = null, DateOnly? on = null)
        {
            var people = item.Wrestlers;
            if (people.Count == 0) return 0;

            double acts = response is null ? 1.0 : people.Average(response);
            double over = people.Average(w => w.EffectiveOverness);
            int minutes = item.DurationMinutes;

            if (item is BookedMatch match)
            {
                double skill = people.Average(w => w.RingSkills.GetOverallSkill());
                double psych = people.Average(w => (double)w.Mental.Psychology);
                double fresh = freshness?.Invoke(match) ?? 1.0;
                double rating = -84.358 + 6.004 * skill + 0.464 * over + 0.282 * psych + 54.129 * acts + 1.025 * minutes;
                // The fit predates traits, which are points on top in the engine as well. The story
                // is not written yet when a forecast asks, so what depends on it is left out.
                var setting = Traits.SettingOf(match.Plan, type, on);
                double before = rating * (0.85 + 0.15 * fresh);
                return Math.Clamp(before + Traits.Worth(before, Traits.Total(setting, Traits.Night(setting))), 5, 95);
            }

            double charisma = people.Average(w => Math.Clamp(w.Charisma, 0, 5));
            return Math.Clamp(-41.058 + 4.965 * charisma + 31.515 * acts + 7.45 * minutes, 5, 95);
        }

        /// <summary>Takes anything they hold off them, because they are leaving this promotion.</summary>
        internal static void Vacate(Career career, RivalPromotion rival, Wrestler w, string reason)
        {
            foreach (var title in rival.Titles.HeldBy(w))
                if (title.CurrentReign is { } reign)
                {
                    reign.Lost = career.CurrentDate;
                    reign.Vacated = true;
                    reign.LostAt = reason;
                }
        }

        // ── Talent ───────────────────────────────────────────────────────────
        // Who a rival signs, keeps, releases and bids for is decided in RivalPlanner.cs.

        // ── Who holds whom ───────────────────────────────────────────────────

        /// <summary>
        /// Who holds each wrestler exclusively, and who is free — worked out once and reused
        /// for as long as nobody's contracts change.
        ///
        /// Both questions were answered by walking every contract in the world for every
        /// wrestler asked about, every time. With four rivals nobody noticed. With ninety it
        /// was a third of a week's cost before any forecast ran.
        ///
        /// Kept only while the world's own clock is running (<see cref="Tick"/>), where every
        /// place that changes a contract says so (<see cref="ContractsChanged"/>). Asked from
        /// anywhere else — a screen, a test, the player signing somebody — it is worked out
        /// fresh each time.
        /// </summary>
        private sealed class Holdings
        {
            public required Dictionary<string, RivalPromotion> Holder { get; init; }
            public IReadOnlyList<Wrestler>? Free { get; set; }
        }

        [ThreadStatic] private static Holdings? _holdings;
        [ThreadStatic] private static bool _ticking;

        internal static void ContractsChanged() => _holdings = null;

        private static Holdings HoldingsOf(Career career)
        {
            if (_ticking && _holdings is { } kept) return kept;

            var holder = new Dictionary<string, RivalPromotion>();
            foreach (var rival in career.Rivals)
                if (rival.IsActive)
                    foreach (var c in rival.Contracts)
                        if (c.IsGuaranteed) holder.TryAdd(c.WrestlerId, rival);

            var made = new Holdings { Holder = holder };
            if (_ticking) _holdings = made;
            return made;
        }

        /// <summary>The rival that holds them exclusively, or null. <see cref="Career.SignedTo"/>, indexed.</summary>
        internal static RivalPromotion? HolderOf(Career career, Wrestler w) =>
            HoldingsOf(career).Holder.GetValueOrDefault(w.Id);

        /// <summary>Anybody nobody holds exclusively, and who is free to work. Most over first.</summary>
        internal static IReadOnlyList<Wrestler> FreeAgents(Career career)
        {
            var holdings = HoldingsOf(career);
            if (holdings.Free is { } known) return known;

            var mine = career.Contracts.Where(c => c.IsGuaranteed).Select(c => c.WrestlerId).ToHashSet();
            var barred = career.NonCompetes.Where(n => n.Until > career.CurrentDate).Select(n => n.WrestlerId).ToHashSet();
            var free = career.Roster
                .Where(w => !w.IsRetired && !mine.Contains(w.Id)
                         && !holdings.Holder.ContainsKey(w.Id)
                         && !barred.Contains(w.Id)
                         && career.PlayerBid(w) is null)
                .OrderByDescending(w => w.EffectiveOverness)
                .ThenBy(w => w.Id, StringComparer.Ordinal)
                .ToList();
            holdings.Free = free;
            return free;
        }

        /// <summary>
        /// Out of money. Everybody it held is a free agent at once — a closed promotion has no
        /// non-compete to enforce — and the world has one employer fewer.
        /// </summary>
        private static void Fold(Career career, RivalPromotion rival)
        {
            int freed = rival.Contracts.Count(c => c.IsGuaranteed);
            rival.Folded = career.CurrentDate;
            rival.Contracts.Clear();
            ContractsChanged();
            rival.Television = null;
            career.Bids.RemoveAll(b => b.Bidder == rival.Id);
            career.AddNews($"{rival.Name} has closed. {freed} wrestler{(freed == 1 ? " is" : "s are")} free agents.", aboutYou: true);
        }
    }
}
