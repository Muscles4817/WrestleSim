using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.Segment;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// The rules of a rivalry: what feeds each theme, what stands between one level and the
    /// next, what the crowd asks for, and what an ending is worth. The state is on
    /// <see cref="Feud"/>; the design and the measurements are in docs/rivalries.md.
    /// </summary>
    public static class Rivalries
    {
        /// <summary>The crowd starts asking for things here.</summary>
        public const int DemandLevel = 4;

        /// <summary>The least a rivalry has to have reached for the record book to keep it.</summary>
        public const int RecordedFrom = 3;

        /// <summary>How many developments back the crowd counts when something feels repeated.</summary>
        public const int Memory = 4;

        /// <summary>How long fans wait for what they asked for before it wears the rivalry out faster.</summary>
        public const int PatienceDays = 21;

        /// <summary>Below this there is no life left in it and the level starts to fall.</summary>
        public const double SpentBelow = 10;

        public const double ThemeChangeCost = 15;

        /// <summary>Giving the crowd what it asked for is worth this much of a level.</summary>
        public const double DeliveredJump = 0.5;

        // ── What it is about ─────────────────────────────────────────────────

        /// <summary>The theme nobody chose, read from what has happened and who they are.</summary>
        public static RivalryTheme ReadTheme(Feud feud) => ReadTheme(feud, w => w.Gimmick?.NaturalAlignment);

        /// <summary>The same, with the alignments somebody had before they turned.</summary>
        internal static RivalryTheme ReadTheme(Feud feud, Func<Wrestler, Alignment?> stands)
        {
            if (feud.HasTag(FeudHistoryTag.Betrayal)) return RivalryTheme.Betrayal;
            if (feud.HasTag(FeudHistoryTag.FactionConflict) || feud.HasTag(FeudHistoryTag.ManagerConflict))
                return RivalryTheme.PowerStruggle;
            if (feud.HasTag(FeudHistoryTag.ChampionshipRivalry) || feud.HasTag(FeudHistoryTag.TitleStolen))
                return RivalryTheme.Title;

            bool personal = feud.HasTag(FeudHistoryTag.PersonalInsult) || feud.HasTag(FeudHistoryTag.InjuryAngle)
                            || feud.HasTag(FeudHistoryTag.FamilyInvolved) || feud.Recent.Contains(RivalryBeat.Attack);
            bool anyHeel = feud.Participants.Any(w => stands(w) == Alignment.Heel);
            return personal || anyHeel ? RivalryTheme.Grudge : RivalryTheme.Respect;
        }

        public static string Name(RivalryTheme theme) => theme switch
        {
            RivalryTheme.PowerStruggle => "Power struggle",
            _                          => theme.ToString()
        };

        /// <summary>The theme inside a sentence: "a grudge", "a title rivalry".</summary>
        public static string About(RivalryTheme theme) => theme switch
        {
            RivalryTheme.Title         => "a title rivalry",
            RivalryTheme.Respect       => "a rivalry built on respect",
            RivalryTheme.Betrayal      => "a story about betrayal",
            RivalryTheme.PowerStruggle => "a power struggle",
            _                          => "a grudge"
        };

        /// <summary>What feeds each theme.</summary>
        public static IReadOnlyList<RivalryBeat> Feeds(RivalryTheme theme) => theme switch
        {
            RivalryTheme.Title         => [RivalryBeat.TitleMatch, RivalryBeat.Signing, RivalryBeat.Celebration, RivalryBeat.FaceOff],
            RivalryTheme.Respect       => [RivalryBeat.Match, RivalryBeat.TitleMatch, RivalryBeat.Talk, RivalryBeat.FaceOff],
            RivalryTheme.Betrayal      => [RivalryBeat.Talk, RivalryBeat.Attack, RivalryBeat.GimmickMatch],
            RivalryTheme.PowerStruggle => [RivalryBeat.Authority, RivalryBeat.NumbersGame, RivalryBeat.RunIn, RivalryBeat.Signing],
            _                          => [RivalryBeat.Attack, RivalryBeat.FaceOff, RivalryBeat.GimmickMatch, RivalryBeat.Return]
        };

        /// <summary>What cheapens it.</summary>
        public static IReadOnlyList<RivalryBeat> Cheapens(RivalryTheme theme) => theme switch
        {
            RivalryTheme.Title         => [RivalryBeat.RunIn, RivalryBeat.NumbersGame],
            RivalryTheme.Respect       => [RivalryBeat.Attack, RivalryBeat.RunIn, RivalryBeat.NumbersGame, RivalryBeat.Celebration],
            RivalryTheme.Betrayal      => [RivalryBeat.Authority, RivalryBeat.Celebration],
            RivalryTheme.PowerStruggle => [RivalryBeat.Return, RivalryBeat.Celebration],
            _                          => [RivalryBeat.Authority, RivalryBeat.Celebration]
        };

        public static double Fit(RivalryTheme theme, RivalryBeat kind) =>
            Feeds(theme).Contains(kind) ? 1.3 : Cheapens(theme).Contains(kind) ? 0.6 : 1.0;

        /// <summary>
        /// The same for a gimmick match, which depends on the gimmick: a cage feeds a grudge and
        /// cheapens a rivalry built on respect, and an iron man match does neither harm nor good to
        /// a grudge and is what respect has been building to.
        /// </summary>
        public static double Fit(RivalryTheme theme, RivalryStep step)
        {
            if (step.Kind != RivalryBeat.GimmickMatch || step.Rules == Stipulation.None) return Fit(theme, step.Kind);
            if (GoodRules(theme).Contains(step.Rules)) return 1.3;
            return theme == RivalryTheme.Respect && StipulationRules.IsRough(step.Rules) && step.Rules != Stipulation.Ladder ? 0.6 : 1.0;
        }

        /// <summary>The rules that suit what a rivalry is about, biggest first.</summary>
        public static IReadOnlyList<Stipulation> GoodRules(RivalryTheme theme) => theme switch
        {
            RivalryTheme.Title         => [Stipulation.Ladder, Stipulation.IronMan],
            RivalryTheme.Respect       => [Stipulation.IronMan, Stipulation.Submission],
            RivalryTheme.PowerStruggle => [Stipulation.SteelCage, Stipulation.NoDisqualification],
            RivalryTheme.Betrayal      => [Stipulation.IQuit, Stipulation.LastManStanding, Stipulation.SteelCage, Stipulation.NoDisqualification],
            _                          => [Stipulation.IQuit, Stipulation.LastManStanding, Stipulation.SteelCage, Stipulation.Tables, Stipulation.NoDisqualification]
        };

        /// <summary>The rules that suit this rivalry and that it has already earned, biggest first.</summary>
        public static IReadOnlyList<Stipulation> RulesFor(Feud feud, bool forTitle = false) =>
            GoodRules(feud.Theme)
                .Where(r => StipulationRules.Escalation(r, feud.Intensity, forTitle) >= 0)
                .Where(r => r != Stipulation.IronMan || (!feud.IsMultiParty && feud.Camps.All(c => c.Count == 1)))
                .ToList();

        /// <summary>The step as the subject of a sentence: a gimmick match goes by its own name.</summary>
        public static string Name(RivalryStep step) =>
            step.Kind == RivalryBeat.GimmickMatch && step.Rules != Stipulation.None
                ? StipulationRules.AMatch(step.Rules) : Name(step.Kind);

        public static bool IsMatch(RivalryBeat kind) =>
            kind is RivalryBeat.Match or RivalryBeat.TitleMatch or RivalryBeat.GimmickMatch;

        public static bool IsTalk(RivalryBeat kind) =>
            kind is RivalryBeat.Talk or RivalryBeat.FaceOff or RivalryBeat.Signing or RivalryBeat.Celebration;

        private static bool IsPhysical(RivalryBeat kind) =>
            kind is RivalryBeat.Attack or RivalryBeat.RunIn or RivalryBeat.NumbersGame or RivalryBeat.Return;

        /// <summary>The development as the subject of a sentence, always singular.</summary>
        public static string Name(RivalryBeat kind) => kind switch
        {
            RivalryBeat.Match        => "A match",
            RivalryBeat.TitleMatch   => "A title match",
            RivalryBeat.GimmickMatch => "A gimmick match",
            RivalryBeat.Talk         => "A promo",
            RivalryBeat.FaceOff      => "A face-off",
            RivalryBeat.Signing      => "A contract signing",
            RivalryBeat.Celebration  => "A celebration",
            RivalryBeat.Authority    => "The boss getting involved",
            RivalryBeat.Attack       => "An attack",
            RivalryBeat.RunIn        => "A run-in",
            RivalryBeat.NumbersGame  => "A gang attack",
            RivalryBeat.Return       => "A surprise return",
            RivalryBeat.Betrayal     => "A betrayal",
            _                        => "Being near each other"
        };

        // ── How fast it grows ────────────────────────────────────────────────

        /// <summary>Each level is harder to climb out of than the last.</summary>
        public static double LevelStep(int level)
        {
            double[] step = [0.90, 0.80, 0.62, 0.48, 0.38, 0.31, 0.27, 0.28, 0.34, 0.36, 0.20];
            return step[Math.Clamp(level, 0, Feud.MaxLevel)];
        }

        /// <summary>The same thing again adds less, counted over the last few developments.</summary>
        public static double Repeated(IReadOnlyList<RivalryBeat> recent, RivalryBeat kind) =>
            recent.TakeLast(Memory).Count(k => k == kind) switch { 0 => 1.0, 1 => 0.75, 2 => 0.5, _ => 0.3 };

        /// <summary>A fresh rivalry grows at full speed; a stale one hardly at all.</summary>
        public static double FreshnessGrowth(double freshness) =>
            0.25 + 0.75 * Math.Clamp(freshness / 60, 0, 1);

        public static double ChemistryGrowth(double chemistry) => 1 + (chemistry - 3.5) * 0.2;

        public static string FreshnessWord(double freshness) => freshness switch
        {
            >= 75 => "Fresh",
            >= 45 => "Going well",
            >= 20 => "Wearing thin",
            _     => "Stale"
        };

        // ── Who clicks ───────────────────────────────────────────────────────

        /// <summary>
        /// 1–5. How well the two sides bring something out of each other. Mostly how good they
        /// are at presence, talking and acting; helped by opposite alignments; and partly just
        /// luck, which is different in every new game. One great match settles the question.
        /// </summary>
        public static double Chemistry(Feud feud)
        {
            double gifts = feud.Camps.Average(camp => camp.Count == 0 ? 2.5 : camp.Max(w =>
                (PerformerSkills.Presence(w) + Math.Max(PerformerSkills.Talking(w), PerformerSkills.Acting(w))) / 2));

            var sides = feud.Camps.Select(c => c.FirstOrDefault()?.Gimmick?.NaturalAlignment ?? Alignment.Tweener).ToList();
            double contrast = sides.Distinct().Count() > 1 ? 0.4 : sides.All(a => a == Alignment.Heel) ? -0.3 : 0;

            int seed = StableSeed.From([feud.Book?.Salt, "click", .. feud.Participants
                .Select(w => w.RealName).OrderBy(n => n, StringComparer.Ordinal)]);
            // Two draws rather than one, so most pairs are ordinary and few are magic or hopeless.
            double luck = seed % 1000 / 999.0 + seed / 1000 % 1000 / 999.0 - 1.0;

            double clicks = Math.Clamp(0.6 + gifts * 0.65 + contrast + luck * 1.4, 1, 5);
            double proven = feud.BestStars >= 4.75 ? 4.25 : feud.BestStars >= 4.5 ? 3.75 : feud.BestStars >= 4.25 ? 3.25 : 0;
            return Math.Max(clicks, proven);
        }

        // ── What stands in the way ───────────────────────────────────────────

        /// <summary>
        /// The next level's conditions, in a sentence, or null when nothing but time and good
        /// booking stands in the way. Matches alone or promos alone stop at 3; 6 is
        /// as far as it goes until something big happens; levels 8 to 10 need several big things
        /// and two people who click.
        /// </summary>
        public static string? Blocking(Feud feud)
        {
            var missing = new List<string>();
            switch (feud.Level)
            {
                case 3:
                    if (feud.RunMatches == 0) missing.Add("a match");
                    if (feud.RunAngles == 0) missing.Add("a promo or an attack");
                    break;
                case 5:
                    if (feud.RunMatches < 2) missing.Add("a second match");
                    if (feud.RunAngles < 2) missing.Add("another promo or attack");
                    break;
                case 6:
                    Needs(feud, missing, majors: 1, stars: 0, chemistry: 0);
                    break;
                case 7:
                    Needs(feud, missing, majors: 2, stars: 0, chemistry: 3.25);
                    break;
                case 8:
                    Needs(feud, missing, majors: 3, stars: 4, chemistry: 3.75);
                    break;
                case 9:
                    Needs(feud, missing, majors: 4, stars: 4.5, chemistry: 4.25);
                    break;
            }
            return missing.Count == 0 ? null : $"Level {feud.Level + 1} needs {Join(missing)}.";
        }

        private static void Needs(Feud feud, List<string> missing, int majors, double stars, double chemistry)
        {
            int short_ = majors - feud.MajorMoments;
            if (short_ > 0) missing.Add(short_ == 1 ? "a major moment" : $"{short_} more major moments");
            if (feud.BestStars < stars) missing.Add($"a match of {MatchEngineResult.StarWords(stars)} or better");
            // Said as what would fix it: a great match is how a pair that does not click proves it does.
            if (feud.Chemistry < chemistry)
                missing.Add($"a pair who {(chemistry < 3.5 ? "click" : chemistry < 4 ? "really click" : "are made for each other")}, " +
                            $"or a match of {MatchEngineResult.StarWords(chemistry < 3.5 ? 4.25 : chemistry < 4 ? 4.5 : 4.75)} to prove they do");
        }

        private static string Join(IReadOnlyList<string> parts) =>
            parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

        // ── What the crowd wants ─────────────────────────────────────────────

        public static FanDemand NextDemand(Feud feud, bool championInvolved, FanDemand lastDelivered)
        {
            if (feud.Freshness < 35 && feud.Level >= 5 || feud.Level >= 9) return FanDemand.FinalMatch;

            bool talked = feud.Recent.Any(IsTalk);
            var wishes = new List<FanDemand>();

            if (feud.RunMatches == 0) wishes.Add(FanDemand.FirstMatch);
            if (feud.Theme == RivalryTheme.Betrayal && !talked) wishes.Add(FanDemand.Answer);
            if (Math.Abs(feud.UpperHand) >= 2) wishes.Add(FanDemand.Revenge);
            if (championInvolved && feud.Theme == RivalryTheme.Title) wishes.Add(FanDemand.TitleShot);
            if (feud.Theme is RivalryTheme.Grudge or RivalryTheme.Betrayal && feud.Level >= 5) wishes.Add(FanDemand.GimmickMatch);
            if (feud.Theme is RivalryTheme.Title or RivalryTheme.Respect && feud.Level >= 5 && RulesFor(feud, championInvolved).Count > 0)
                wishes.Add(FanDemand.GimmickMatch);
            if (feud.Theme is RivalryTheme.PowerStruggle) wishes.Add(FanDemand.Answer);
            wishes.Add(FanDemand.Rematch);

            // Not the thing they have just been given.
            return wishes.FirstOrDefault(w => w != lastDelivered);
        }

        /// <summary>Whether this step is what they were asking for.</summary>
        public static bool Delivers(Feud feud, RivalryStep step)
        {
            bool match = IsMatch(step.Kind);
            return feud.FansWant switch
            {
                FanDemand.FirstMatch   => match,
                FanDemand.Rematch      => match && step.Settled,
                FanDemand.Answer       => IsTalk(step.Kind) || step.Kind == RivalryBeat.Authority,
                FanDemand.TitleShot    => step.Kind == RivalryBeat.TitleMatch,
                FanDemand.GimmickMatch => step.Kind == RivalryBeat.GimmickMatch && Fit(feud.Theme, step) >= 1,
                FanDemand.Revenge      => step.CameOutAhead is { } ahead && feud.Behind?.Contains(ahead) == true
                                          && (match ? step.Settled : IsPhysical(step.Kind)),
                FanDemand.FinalMatch   => step.Final && match && step.Settled,
                _                      => false
            };
        }

        /// <summary>The demand in two or three words, for a badge.</summary>
        public static string Short(FanDemand demand) => demand switch
        {
            FanDemand.FirstMatch   => "their first match",
            FanDemand.Rematch      => "a rematch",
            FanDemand.Answer       => "an answer",
            FanDemand.Revenge      => "revenge",
            FanDemand.TitleShot    => "a title shot",
            FanDemand.GimmickMatch => "a gimmick match",
            FanDemand.FinalMatch   => "the final match",
            _                      => "nothing yet"
        };

        /// <summary>The demand in full: what to book.</summary>
        public static string Wanted(Feud feud)
        {
            string behind = feud.Behind is { } b ? string.Join(" & ", b.Select(w => w.RingName)) : "somebody";
            return feud.FansWant switch
            {
                FanDemand.FirstMatch   => "them to finally have a match",
                FanDemand.Rematch      => "a rematch with a real finish",
                FanDemand.Answer       => "somebody to explain themselves on the microphone",
                FanDemand.Revenge      => $"{behind} to get revenge, with a win or an attack",
                FanDemand.TitleShot    => "the title on the line",
                FanDemand.GimmickMatch => $"a gimmick match, such as {Example(feud)}",
                FanDemand.FinalMatch   => "the final match",
                _                      => "nothing in particular yet"
            };
        }

        private static string Example(Feud feud)
        {
            string like = StipulationRules.AMatch(RulesFor(feud, forTitle: feud.Theme == RivalryTheme.Title)
                .FirstOrDefault(GoodRules(feud.Theme)[^1]));
            return char.ToLowerInvariant(like[0]) + like[1..];
        }

        // ── Ending it ────────────────────────────────────────────────────────

        public static string Name(RivalryEnding ending) => ending switch
        {
            RivalryEnding.CleanWin  => "Settled clean",
            RivalryEnding.StolenWin => "Stolen in the final match",
            RivalryEnding.Handshake => "Ended with a handshake",
            RivalryEnding.LoserLeaves => "Loser had to leave",
            RivalryEnding.LetGo     => "Dropped",
            RivalryEnding.Faded     => "Faded away",
            _                       => "Split by a draft"
        };

        /// <summary>
        /// How much of the lasting reward a night this size pays. The match itself is as big on
        /// a weekly show as anywhere; what it does for the two of them afterwards is not.
        /// </summary>
        public static double StageFor(ShowType? show) => show switch
        {
            ShowType.PremiumEvent => 1.0,
            ShowType.HouseShow    => 0.25,
            _                     => 0.4
        };

        /// <summary>
        /// What the ending leaves both sides with. Read before the rivalry is closed. A clean
        /// win makes the winner; a stolen one gives the loser most of the sympathy; a handshake
        /// lifts both, but only a rivalry built on respect makes it worth more than a clean win.
        /// </summary>
        public static IReadOnlyList<StatusChange> Aftermath(
            Feud feud, RivalryEnding ending, IReadOnlyList<Wrestler> winners, IReadOnlyList<Wrestler> losers, ShowType? show)
        {
            double size = Math.Max(0, feud.Level - 2) * 0.45
                          * (0.5 + 0.5 * Math.Min(1, feud.Freshness / 60)) * StageFor(show);
            if (size <= 0) return [];

            var (won, lost) = ending switch
            {
                RivalryEnding.StolenWin => (0.5, 0.6),
                RivalryEnding.LoserLeaves => (1.25, 0.3),
                RivalryEnding.Handshake => feud.Theme == RivalryTheme.Respect ? (0.9, 0.9) : (0.6, 0.4),
                _                       => (1.0, 0.3)
            };

            string reason = $"{Name(ending)}, a level {feud.Level} rivalry";
            StatusChange For(Wrestler w, double share, int team)
            {
                double gain = size * share / Math.Sqrt(Math.Max(1, team));
                return new StatusChange(w, HeatEconomy.DampenGain(w, gain), gain * 4, reason);
            }
            return [.. winners.Select(w => For(w, won, winners.Count)), .. losers.Select(w => For(w, lost, losers.Count))];
        }

        // ── Loser leaves ─────────────────────────────────────────────────────

        /// <summary>How long the loser of a loser-leaves match is gone.</summary>
        public const int AwayDays = 56;

        /// <summary>Below this nobody believes anybody would leave over it.</summary>
        public const int LeavingLevel = 6;

        /// <summary>What it does to the finish, on top of the ordinary ending.</summary>
        public static double LeavingStakes(int level) => level >= LeavingLevel ? 1.10 : 0.90;

        /// <summary>Somebody back from it is news: this much popularity, before the usual damping.</summary>
        public const double ComebackPop = 2.5;

        /// <summary>Trust lost by dropping it without an ending: nothing below level 5 or once it is stale.</summary>
        public static double LetGoDistrust(Feud feud) =>
            Math.Max(0, feud.Level - 4) * 0.05 * Math.Clamp((feud.Freshness - 20) / 40, 0, 1);

        // ── Reading a show ───────────────────────────────────────────────────

        /// <summary>What kind of development a promo or angle is.</summary>
        public static RivalryBeat KindOf(Segment segment)
        {
            if (segment.Actions.Any(a => a.ActionType == SegmentActionType.Betrayal)) return RivalryBeat.Betrayal;
            if (segment.Type == SegmentType.SurpriseReturn) return RivalryBeat.Return;
            if (segment.Type == SegmentType.ContractSigning) return RivalryBeat.Signing;
            if (segment.Type == SegmentType.Celebration) return RivalryBeat.Celebration;
            if (segment.HistoryTags.Contains(FeudHistoryTag.ManagerConflict)) return RivalryBeat.Authority;

            var attacks = segment.Actions.Where(a => a.ActionType == SegmentActionType.Attack).ToList();
            if (attacks.Where(a => a.Target is not null).GroupBy(a => a.Target).Any(g => g.Select(a => a.Performer).Distinct().Count() > 1)
                || segment.HistoryTags.Contains(FeudHistoryTag.FactionConflict)) return RivalryBeat.NumbersGame;
            if (attacks.Count > 0 || segment.Type == SegmentType.Brawl) return RivalryBeat.Attack;
            if (segment.Actions.Any(a => a.ActionType == SegmentActionType.RunIn)) return RivalryBeat.RunIn;
            return segment.Type == SegmentType.Confrontation || segment.Participants.Count(p =>
                    segment.Actions.Any(a => a.Performer == p)) > 1
                ? RivalryBeat.FaceOff : RivalryBeat.Talk;
        }

        /// <summary>What kind of development a match is.</summary>
        public static RivalryBeat KindOf(MatchPlan plan) =>
            plan.Stipulation != Stipulation.None ? RivalryBeat.GimmickMatch
            : plan.TitleAtStake is not null ? RivalryBeat.TitleMatch
            : RivalryBeat.Match;

        /// <summary>
        /// What booking this would mean to the rivalry, before it is booked: the builder's half
        /// of what the report says afterwards. Good is null where it is neither.
        /// </summary>
        public static IReadOnlyList<(string Text, bool? Good)> Outlook(Feud feud, RivalryStep step)
        {
            var lines = new List<(string, bool?)>();
            string what = Name(step), theme = About(feud.Theme);
            double fit = Fit(feud.Theme, step), again = Repeated(feud.Recent, step.Kind);

            lines.Add(fit > 1 ? ($"{what} feeds {theme}.", true)
                    : fit < 1 ? ($"{what} cheapens {theme}.", false)
                    : ($"{what} is fine for {theme}.", null));
            if (again <= 0.5) lines.Add(("Fans have seen a lot of that from these two lately. It will add less.", false));
            if (feud.FansWant != FanDemand.None)
                lines.Add(Delivers(feud, step) ? ($"It gives fans what they want: {Short(feud.FansWant)}.", true)
                                               : ($"Fans want {Wanted(feud)}.", null));
            if (Blocking(feud) is { } blocked) lines.Add((blocked, null));
            return lines;
        }

        // ── Advice ───────────────────────────────────────────────────────────

        /// <summary>One sentence on what to do next. The most pressing thing, not everything.</summary>
        public static string Advice(Feud feud, DateOnly? today)
        {
            int idle = today is { } now && feud.LastAdvanced is { } last ? now.DayNumber - last.DayNumber : 0;

            if (feud.Freshness < 20)
                return feud.Level >= 5 ? "Fans are tired of it. End it on your next big show, or sooner."
                                       : "Fans are tired of it. Let it go.";
            if (idle > Feud.HeatGraceDays) return "Going cold. A promo would keep it alive.";
            if (feud.FansWant == FanDemand.FinalMatch) return "Time for the final match.";
            if (feud.FansWant != FanDemand.None) return $"Fans want {Wanted(feud)}.";
            if (Blocking(feud) is { } blocked) return blocked;
            if (feud.Recent.Count >= 3 && feud.Recent.TakeLast(3).Distinct().Count() == 1)
                return "They keep doing the same thing. Try something different.";
            return "Growing. Keep feeding it.";
        }
    }
}
