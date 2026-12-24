using WrestlingSim.Engine;
using WrestlingSim.Enums;
using WrestlingSim.Factories;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.Segment;
using WrestlingSim.Models.World;
using WrestlingSim.Persistence;
using Xunit.Abstractions;
using MatchPlanModel = WrestlingSim.Models.MatchPlan.MatchPlan;

namespace WrestlingSim.Tests
{
    /// <summary>The ten-level rivalry: docs/rivalries.md.</summary>
    public class RivalryTests(ITestOutputHelper output)
    {
        private static readonly DateOnly Day = new(2026, 3, 2);

        private static (FeudBook Book, Feud Feud, Wrestler A, Wrestler B) Pair(double heat = 0, bool heel = true)
        {
            var a = TestRoster.Make("A", overness: 80);
            var b = TestRoster.Make("B", overness: 80);
            if (heel) b.Gimmick!.NaturalAlignment = Alignment.Heel;
            var book = new FeudBook();
            var feud = book.GetOrCreate(a, b);
            feud.Advance(Day);
            if (heat > 0) feud.AddHeat(heat);
            return (book, feud, a, b);
        }

        private static RivalryStep Step(RivalryBeat kind, double heat = 8, int day = 0) =>
            new(kind, heat) { Date = Day.AddDays(day), Stars = Rivalries.IsMatch(kind) ? 3.5 : null };

        // ── Levels ───────────────────────────────────────────────────────────

        [Theory]
        [InlineData(4.9, 0, FeudIntensity.None)]
        [InlineData(5, 1, FeudIntensity.Cold)]
        [InlineData(15, 3, FeudIntensity.Building)]
        [InlineData(30, 5, FeudIntensity.Hot)]
        [InlineData(50, 7, FeudIntensity.Nuclear)]
        [InlineData(100, 10, FeudIntensity.Nuclear)]
        public void TheOldStagesSitOnTheNewLevels(double heat, int level, FeudIntensity stage)
        {
            Assert.Equal(level, Feud.LevelFor(heat));
            Assert.Equal(stage, Feud.IntensityFor(heat));
        }

        [Fact]
        public void PromosAlone_StopAtThree_UntilThereIsAMatch()
        {
            var (_, feud, _, _) = Pair();
            RivalryBeat[] kinds = [RivalryBeat.Attack, RivalryBeat.FaceOff, RivalryBeat.Talk, RivalryBeat.Return];
            for (int i = 0; i < 12; i++) feud.Develop(Step(kinds[i % 4], 10, i * 2));

            Assert.Equal(3, feud.Level);
            Assert.Contains("a match", Rivalries.Blocking(feud));

            feud.Develop(Step(RivalryBeat.Match, 8, 25));
            Assert.Equal(4, feud.Level);
        }

        [Fact]
        public void TheTopNeedsBigThingsToHappen()
        {
            var (_, feud, _, _) = Pair(40);
            feud.RestoreRivalry(100, null, 0, FanDemand.None, null, FanDemand.None, 6, Day, 3.5, 3, 5, Day, [], [], []);
            for (int i = 0; i < 5; i++) feud.Develop(Step(RivalryBeat.Shared, 30, i));
            Assert.Equal(6, feud.Level);
            Assert.Contains("major moment", Rivalries.Blocking(feud));

            feud.Develop(Step(RivalryBeat.Betrayal, 30, 6));
            Assert.Equal(7, feud.Level);
        }

        // ── What it is about ─────────────────────────────────────────────────

        [Fact]
        public void AnAttackFeedsAGrudge_AndCheapensRespect()
        {
            var (_, grudge, _, _)  = Pair(20);
            var (_, respect, _, _) = Pair(20, heel: false);
            Assert.Equal(RivalryTheme.Grudge, grudge.Theme);
            Assert.Equal(RivalryTheme.Respect, respect.Theme);

            grudge.Develop(Step(RivalryBeat.Attack));
            var said = respect.Develop(Step(RivalryBeat.Attack));

            Assert.True(grudge.Heat > respect.Heat);
            Assert.Contains(said, s => s.Contains("cheapens"));
        }

        [Fact]
        public void ABetrayalChangesWhatItIsAbout_AndCannotBeChosen()
        {
            var (_, feud, _, _) = Pair(24, heel: false);
            feud.WearTo(Day.AddDays(20));
            Assert.False(feud.ChooseTheme(RivalryTheme.Betrayal));
            Assert.True(feud.ChooseTheme(RivalryTheme.Title));

            double before = feud.Freshness;
            var said = feud.Develop(Step(RivalryBeat.Betrayal, 10, 20));
            Assert.Equal(RivalryTheme.Betrayal, feud.Theme);
            Assert.True(feud.Freshness > before);
            Assert.Contains(said, s => s.Contains("betrayal"));
        }

        [Fact]
        public void TheSameThingAgain_AddsLessEachTime()
        {
            double[] worth = [1, 2, 3, 4];
            var recent = new List<RivalryBeat>();
            for (int i = 0; i < 4; i++) { worth[i] = Rivalries.Repeated(recent, RivalryBeat.Attack); recent.Add(RivalryBeat.Attack); }
            Assert.True(worth[0] > worth[1] && worth[1] > worth[2] && worth[2] > worth[3]);
        }

        // ── Who is on top, and what fans want ────────────────────────────────

        [Fact]
        public void WhoeverIsBehind_IsOwedRevenge_AndGettingItIsAJump()
        {
            var (_, feud, a, b) = Pair(23);
            feud.RestoreRivalry(80, null, 0, FanDemand.None, null, FanDemand.None, 4, Day, 3.5, 1, 1, Day, [], [], []);
            feud.Develop(Step(RivalryBeat.Attack, 1, 1) with { CameOutAhead = a });
            feud.Develop(Step(RivalryBeat.Match, 1, 2) with { CameOutAhead = a });
            var behind = Assert.Single(feud.Behind!);
            Assert.Same(b, behind);
            Assert.Equal(FanDemand.Revenge, feud.FansWant);

            double heat = feud.Heat, fresh = feud.Freshness;
            var said = feud.Develop(Step(RivalryBeat.Attack, 1, 3) with { CameOutAhead = b });
            Assert.True(feud.Heat > heat + 2, $"{heat:F1} to {feud.Heat:F1}");
            Assert.True(feud.Freshness > fresh);
            Assert.Contains(said, s => s.Contains("got what they wanted"));
            Assert.NotEqual(FanDemand.Revenge, feud.FansWant);
        }

        [Fact]
        public void KeepingFansWaiting_WearsItOutFaster()
        {
            Feud Run(FanDemand wants)
            {
                var (_, f, _, _) = Pair(35);
                f.RestoreRivalry(100, null, 0, wants, Day, FanDemand.None, 5, Day, 3.5, 2, 2, Day, [], [], []);
                for (int d = 7; d <= 49; d += 7) { f.Advance(Day.AddDays(d)); f.WearTo(Day.AddDays(d)); }
                return f;
            }
            Assert.True(Run(FanDemand.TitleShot).Freshness < Run(FanDemand.None).Freshness - 8);
        }

        [Fact]
        public void AQuietMonth_DoesNotWearIt_BeyondTheFortnightItWasStillOnPeoplesMinds()
        {
            var (_, feud, _, _) = Pair(35);
            feud.Develop(Step(RivalryBeat.Talk, 1, 0));
            feud.WearTo(Day.AddDays(14));
            double fortnight = feud.Freshness;
            feud.WearTo(Day.AddDays(60));
            Assert.Equal(fortnight, feud.Freshness);
        }

        // ── Several at once ──────────────────────────────────────────────────

        [Fact]
        public void AWrestlerInSeveralRivalries_GrowsEachMoreSlowly()
        {
            var (book, feud, a, _) = Pair(20);
            Assert.Equal(1.0, book.Attention(feud, Day));
            foreach (var name in new[] { "C", "D" })
                book.Record(a, TestRoster.Make(name), 20, date: Day);
            Assert.Equal(1 / 1.5, book.Attention(feud, Day), 6);
            Assert.Equal(1.0, book.Attention(feud, Day.AddDays(60)));   // the others went quiet
        }

        [Fact]
        public void TwoPeopleWhoJumpTheSameVictim_AreNotRivals()
        {
            var (v, x, y) = (TestRoster.Make("V"), TestRoster.Make("X"), TestRoster.Make("Y"));
            var book = new FeudBook();
            book.DevelopSegment(SegmentFactory.CreatePostMatchBeatdown(v, [x, y]), 12, context: Step(RivalryBeat.Attack));
            Assert.NotNull(book.Find(v, x));
            Assert.NotNull(book.Find(v, y));
            Assert.Null(book.Find(x, y));
        }

        // ── Endings ──────────────────────────────────────────────────────────

        [Fact]
        public void AFreshFive_EndsBetterThanAStaleSeven()
        {
            Assert.True(Feud.PayoffFor(5, 100) > Feud.PayoffFor(7, 0));
            Assert.True(Feud.PayoffFor(7, 100) > Feud.PayoffFor(5, 100));
        }

        [Fact]
        public void TheLastingReward_NeedsTheBigNight()
        {
            var (_, feud, a, b) = Pair(70);
            double Won(ShowType show) => Rivalries.Aftermath(feud, RivalryEnding.CleanWin, [a], [b], show)[0].MomentumDelta;
            Assert.Equal(0.4, Won(ShowType.Television) / Won(ShowType.PremiumEvent), 6);
        }

        [Fact]
        public void AHandshakeSuitsRespect_AndAStolenWinSuitsTheLoser()
        {
            var (_, feud, a, b) = Pair(50, heel: false);
            double Total(RivalryEnding e) => Rivalries.Aftermath(feud, e, [a], [b], ShowType.PremiumEvent).Sum(c => c.MomentumDelta);
            Assert.True(Total(RivalryEnding.Handshake) > Total(RivalryEnding.CleanWin));
            feud.ChooseTheme(RivalryTheme.Grudge);
            Assert.True(Total(RivalryEnding.Handshake) < Total(RivalryEnding.CleanWin));

            var stolen = Rivalries.Aftermath(feud, RivalryEnding.StolenWin, [a], [b], ShowType.PremiumEvent);
            Assert.True(stolen[1].MomentumDelta > stolen[0].MomentumDelta);
        }

        [Fact]
        public void TheFinalMatch_GoesInTheRecordBook_FromAShow()
        {
            var (book, feud, a, b) = Pair(35);
            feud.RestoreRivalry(100, null, 0, FanDemand.FinalMatch, Day, FanDemand.None, 5, Day, 3.5, 2, 2, Day,
                [new RivalryMoment(Day, "Something big", true)], [], []);
            var show = new Show { Name = "Big Night", Date = Day.AddDays(3).ToDateTime(default), Type = ShowType.PremiumEvent };
            show.Card.Add(Match(a, b, feud, final: true));
            var result = new ShowSimulator(book, seed: 3).Simulate(show);

            Assert.Equal(0, feud.Level);
            var record = Assert.Single(book.Records);
            Assert.True(record.PeakLevel >= 5);
            Assert.Equal("Big Night", record.FinalShow);
            Assert.Equal(RivalryEnding.CleanWin, record.Ending);
            Assert.Contains(record.Moments, m => m.Text == "Something big");
            Assert.NotNull(Assert.Single(result.FeudUpdates).Ended);
            Assert.Contains(result.StatusChanges, c => c.Reason.Contains("rivalry"));
            Assert.Contains(result.Items[0].Notes, n => n.Contains("That story is over"));
        }

        [Fact]
        public void DroppingAStaleOneIsFree_DroppingOneFansAreFollowingIsNot()
        {
            var (_, loved, _, _) = Pair(55);
            loved.LetGo(Day);
            Assert.True(loved.Distrust > 0.1);
            Assert.Equal(RivalryEnding.LetGo, Assert.Single(loved.Past).Ending);

            var (_, stale, _, _) = Pair(55);
            stale.RestoreRivalry(5, null, 0, FanDemand.None, null, FanDemand.None, 7, Day, 4, 3, 3, Day, [], [], []);
            stale.LetGo(Day);
            Assert.Equal(0, stale.Distrust);
        }

        [Fact]
        public void OldRivals_GetAHeadStart_OnceItIsAMemory()
        {
            Feud Again(int days)
            {
                var (_, f, _, _) = Pair(55);
                f.BlowOff(Day);
                f.Develop(Step(RivalryBeat.FaceOff, 6, days));
                return f;
            }
            var (_, strangers, _, _) = Pair();
            strangers.Develop(Step(RivalryBeat.FaceOff, 6));
            Assert.True(Again(400).Heat > strangers.Heat + 4);
            Assert.True(Again(30).Freshness < 70);
        }

        // ── The save ─────────────────────────────────────────────────────────

        [Fact]
        public void ASaveKeepsTheWholeRivalry_AndTheRecordBook()
        {
            var a = TestRoster.Make("A"); var b = TestRoster.Make("B");
            var career = new Career { Promotion = new Promotion { Name = "P" }, StartDate = Day, CurrentDate = Day, Roster = [a, b] };
            career.FeudBook.Salt = "this game";
            var feud = career.FeudBook.GetOrCreate(a, b);
            feud.Advance(Day);
            feud.AddHeat(55);
            feud.BlowOff(Day, RivalryEnding.Handshake, a, "Big Night", 4.5);
            feud.RestoreHeat(25);
            feud.RestoreRivalry(62.5, RivalryTheme.Title, -3, FanDemand.Revenge, Day, FanDemand.TitleShot, 4, Day, 4.25, 2, 3, Day,
                [new RivalryMoment(Day, "A moment", true)], [RivalryBeat.Attack, RivalryBeat.Match], feud.Past.ToList());

            var back = SaveSerializer.FromJson(SaveSerializer.ToJson(career), [a, b]);
            Assert.Equal("this game", back.FeudBook.Salt);
            var f = Assert.Single(back.FeudBook.All);
            Assert.Equal((4, 62.5, RivalryTheme.Title, -3), (f.Level, f.Freshness, f.Theme, f.UpperHand));
            Assert.Equal((FanDemand.Revenge, FanDemand.TitleShot, Day), (f.FansWant, f.LastDelivered, f.WantedSince!.Value));
            Assert.Equal([RivalryBeat.Attack, RivalryBeat.Match], f.Recent);
            Assert.True(Assert.Single(f.Moments).Major);
            var record = Assert.Single(back.FeudBook.Records);
            Assert.Equal((7, RivalryEnding.Handshake, "Big Night"), (record.PeakLevel, record.Ending, record.FinalShow));
            Assert.Equal(feud.Chemistry, f.Chemistry);
        }

        // ── The pace ─────────────────────────────────────────────────────────

        /// <summary>
        /// The design's own targets, measured rather than asserted: one thing a week between
        /// two people and a match every fourth week, for twenty weeks. Booked without thought
        /// most stop in the middle; the same confrontation every week goes nowhere; giving
        /// fans what they ask for goes further, and a ten is still rare.
        /// </summary>
        [Fact]
        public void MostRivalriesStopInTheMiddle_AndATenIsRare()
        {
            var same = Peaks("same", 40); var random = Peaks("random", 60); var fans = Peaks("fans", 60);
            foreach (var (name, p) in new[] { ("same", same), ("random", random), ("fans", fans) })
                output.WriteLine($"  {name,-7}" + string.Join(" ", Enumerable.Range(1, 10).Select(l => $"{l}:{p.Count(x => x == l)}")));

            Assert.All(same, p => Assert.InRange(p, 1, 3));
            Assert.InRange(random.Average(), 5.3, 7.0);
            Assert.True(random.Count(p => p >= 8) <= 6);
            Assert.True(fans.Average() > random.Average() + 0.8);
            Assert.True(fans.Count(p => p == 10) <= 3);
            Assert.Contains(fans, p => p >= 9);
        }

        private static List<int> Peaks(string how, int pairs) => Enumerable.Range(0, pairs).Select(n =>
        {
            var roster = DataLoaders.LoadEmbeddedWrestlers().OrderByDescending(w => w.Overness).Take(70).ToList();
            var r = new Random(StableSeed.From("p", n));
            var a = roster[r.Next(70)];
            Wrestler b;
            do b = roster[r.Next(70)]; while (b == a || b.Division != a.Division);
            var book = new FeudBook { Salt = "s" + n };
            var feud = book.GetOrCreate(a, b);
            int peak = 0;

            for (int week = 1; week <= 20; week++)
            {
                var day = Day.AddDays(week * 7);
                bool big = week % 4 == 0;
                feud.ApplyDailyDecay(day);
                var x = r.Next(2) == 0 ? a : b;
                if (how == "fans" && feud.FansWant == FanDemand.Revenge) x = feud.Behind![0];
                var y = x == a ? b : a;

                ICardItem item;
                if (how == "same") item = SegmentFactory.CreateConfrontation(a, b, "", "");
                else if (big) item = Match(a, b, null, final: false, x == a ? 0 : 1,
                    how == "fans" && feud.FansWant == FanDemand.GimmickMatch ? Stipulation.SteelCage : Stipulation.None);
                else
                {
                    RivalryBeat[] kinds = [RivalryBeat.Attack, RivalryBeat.FaceOff, RivalryBeat.Talk, RivalryBeat.Return, RivalryBeat.Signing];
                    var kind = how == "random" ? kinds[r.Next(5)]
                        : feud.FansWant == FanDemand.Revenge ? RivalryBeat.Attack
                        : kinds.OrderBy(k => feud.Recent.Count(q => q == k) - (Rivalries.Fit(feud.Theme, k) - 1)).First();
                    item = kind switch
                    {
                        RivalryBeat.Attack  => SegmentFactory.CreateCrowdBrawl(x, y),
                        RivalryBeat.Talk    => SegmentFactory.CreateBackstageInterview(x, y),
                        RivalryBeat.Return  => SegmentFactory.CreateSurpriseReturn(x, y),
                        RivalryBeat.Signing => SegmentFactory.CreateContractSigning(x, y),
                        _                   => SegmentFactory.CreateConfrontation(x, y, "", "")
                    };
                }
                var show = new Show { Name = "S", Date = day.ToDateTime(default), Type = big ? ShowType.PremiumEvent : ShowType.Television };
                show.Card.Add(item);
                new ShowSimulator(book, seed: StableSeed.From(n, week)).Simulate(show);
                foreach (var p in new[] { a, b }) { p.Injury = null; p.Fatigue = 10; }
                peak = Math.Max(peak, feud.Level);
            }
            return peak;
        }).ToList();

        private static BookedMatch Match(Wrestler a, Wrestler b, Feud? feud, bool final, int winner = 0,
                                         Stipulation stipulation = Stipulation.None)
        {
            var sides = new List<MatchSide> { MatchSide.Of(a), MatchSide.Of(b) };
            var brief = new MatchBrief { WinningSide = winner };
            var plan = new MatchPlanModel
            {
                Sides = sides, Brief = brief, IsBlowOff = final, Stipulation = stipulation,
                Beats = BriefDirector.Write(brief, sides).Beats.ToList()
            };
            if (feud is not null) plan.Feuds.Add(feud);
            return new BookedMatch { Plan = plan };
        }
    }
}
