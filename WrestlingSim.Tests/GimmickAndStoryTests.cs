using WrestlingSim.Engine;
using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.World;
using WrestlingSim.Persistence;
using Xunit.Abstractions;
using MatchPlanModel = WrestlingSim.Models.MatchPlan.MatchPlan;

namespace WrestlingSim.Tests
{
    /// <summary>
    /// The second half of the owner's design of 24 Dec 2026: the four newer gimmick matches, which
    /// kind of match suits two people, loser leaves, and bookers who tell rivalries.
    /// </summary>
    public class GimmickAndStoryTests(ITestOutputHelper output)
    {
        private static readonly DateOnly Day = new(2026, 3, 2);

        private static MatchPlanModel Plan(Stipulation rules, FinishKind finish = FinishKind.Clean,
            MatchScale length = MatchScale.BigMatch, Wrestler? a = null, Wrestler? b = null)
        {
            var sides = new List<MatchSide> { MatchSide.Of(a ?? TestRoster.Make("A", overness: 80)), MatchSide.Of(b ?? TestRoster.Make("B", overness: 75)) };
            var brief = new MatchBrief { Story = MatchStory.EvenContest, Length = length, Finish = finish };
            return new MatchPlanModel { Sides = sides, Brief = brief, Stipulation = rules, Beats = BriefDirector.Write(brief, sides).Beats.ToList() };
        }

        // ── The rules ────────────────────────────────────────────────────────

        [Theory]
        [InlineData(Stipulation.Submission, FinishKind.Submission, FinishKind.Clean)]
        [InlineData(Stipulation.Tables, FinishKind.Clean, FinishKind.Submission)]
        [InlineData(Stipulation.Ladder, FinishKind.Interference, FinishKind.Stolen)]
        [InlineData(Stipulation.IronMan, FinishKind.Stolen, FinishKind.Interference)]
        public void EachHasItsOwnWayToWin(Stipulation rules, FinishKind legal, FinishKind not)
        {
            Assert.Empty(Plan(rules, legal).Validate());
            Assert.NotEmpty(Plan(rules, not).Validate());
            Assert.NotEmpty(Plan(rules, FinishKind.Disqualification).Validate());
            Assert.NotEmpty(Plan(rules, FinishKind.CountOut).Validate());
        }

        [Fact]
        public void AnIronManMatch_IsLong_AndOneAgainstOne()
        {
            Assert.Contains(Plan(Stipulation.IronMan, length: MatchScale.Opener).Validate(), e => e.Contains("at least 20 minutes"));
            var team = Plan(Stipulation.IronMan);
            team.Sides[0].Members.Add(TestRoster.Make("C"));
            Assert.Contains(team.Validate(), e => e.Contains("one against one"));

            var result = new MatchEngine(1).Execute(Plan(Stipulation.IronMan));
            Assert.True(result.Falls is { } f && f.Won > f.Lost && f.Lost > 0);
            Assert.Null(new MatchEngine(1).Execute(Plan(Stipulation.None)).Falls);
        }

        [Fact]
        public void NobodyIsPinned_WhereNobodyCanBe()
        {
            foreach (var rules in new[] { Stipulation.Ladder, Stipulation.Tables, Stipulation.LastManStanding })
                for (int seed = 0; seed < 12; seed++)
                {
                    var plan = Plan(rules);
                    var words = string.Join(" ", new MatchEngine(seed).Execute(plan).BeatResults
                        .Where((_, i) => plan.Beats[i].IsFinish || plan.Beats[i].Type == BeatType.NearFall).SelectMany(r => r.Commentary));
                    Assert.DoesNotContain("Three!", words);
                    Assert.DoesNotContain("kicks out", words);
                    Assert.Contains(rules switch { Stipulation.Ladder => "climbs", Stipulation.Tables => "table", _ => "TEN" }, words);
                }
        }

        /// <summary>A ladder needs something hanging from it, so a belt is half the reason for one.</summary>
        [Fact]
        public void ATitle_EarnsALadderSooner()
        {
            Assert.True(StipulationRules.Escalation(Stipulation.Ladder, FeudIntensity.Building) < 0);
            Assert.True(StipulationRules.Escalation(Stipulation.Ladder, FeudIntensity.Building, forTitle: true) > 0);
            Assert.True(StipulationRules.Escalation(Stipulation.SteelCage, FeudIntensity.Building, forTitle: true) < 0);
        }

        /// <summary>Ladders are paid for with bodies: about twice the injuries, over the same matches.</summary>
        [Fact]
        public void ALadder_HurtsMorePeople()
        {
            Wrestler Worn(string name)
            {
                var w = TestRoster.Make(name, overness: 75);
                w.Fatigue = 100;                             // enough injuries to count
                w.Traits.Add(Trait.InjuryProne);
                return w;
            }
            int Hurt(Stipulation rules) => Enumerable.Range(0, 4000).AsParallel()
                .Sum(seed => new MatchEngine(seed).Execute(Plan(rules, a: Worn("A"), b: Worn("B"))).Injuries.Count);
            int plain = Hurt(Stipulation.None), ladder = Hurt(Stipulation.Ladder);
            output.WriteLine($"  4,000 matches: {plain} hurt under the rules, {ladder} off ladders");
            Assert.InRange(ladder / (double)plain, 1.4, 2.5);
        }

        // ── What suits a rivalry ─────────────────────────────────────────────

        [Fact]
        public void TheRulesHaveToSuitWhatItIsAbout()
        {
            double Fit(RivalryTheme t, Stipulation s) => Rivalries.Fit(t, new RivalryStep(RivalryBeat.GimmickMatch, 8) { Rules = s });
            Assert.True(Fit(RivalryTheme.Grudge, Stipulation.SteelCage) > 1);
            Assert.True(Fit(RivalryTheme.Respect, Stipulation.SteelCage) < 1);
            Assert.True(Fit(RivalryTheme.Respect, Stipulation.IronMan) > 1);
            Assert.True(Fit(RivalryTheme.Title, Stipulation.Ladder) > 1);
        }

        // ── What suits two people ────────────────────────────────────────────

        /// <summary>
        /// **The stars are the score.** For real pairs and every kind of match, how far above or
        /// below their other matches one is booked to be, against how far it was. Booking the
        /// suggested one has to give up far less than picking at random.
        /// </summary>
        [Fact]
        public void TheFitShownBeforeAMatch_IsWhatTheMatchDoes()
        {
            var roster = DataLoaders.LoadEmbeddedWrestlers();
            var rng = new Random(StableSeed.From("fit"));
            var points = new List<(double Said, double Did)>();
            double followed = 0, random = 0;
            int pairs = 0;
            while (pairs < 100)
            {
                Wrestler a = roster[rng.Next(roster.Count)], b = roster[rng.Next(roster.Count)];
                if (a == b || a.Division != b.Division) continue;
                pairs++;
                var sides = new List<MatchSide> { MatchSide.Of(a), MatchSide.Of(b) };
                var got = new List<(double Said, double Did)>();
                foreach (var story in Enum.GetValues<MatchStory>().Where(s => s != MatchStory.Showcase))
                {
                    double did = Enumerable.Range(0, 4).Average(k =>
                    {
                        var brief = new MatchBrief { Story = story, Length = MatchScale.Workhorse, Draft = k };
                        var plan = new MatchPlanModel { Sides = sides, Brief = brief, Beats = BriefDirector.Write(brief, sides).Beats.ToList() };
                        return new MatchEngine(k * 7 + pairs).Execute(plan, 1, null, PromotionTier.National, null, ShowType.Television).FinalScore;
                    });
                    got.Add((MatchFit.Of(new Traits.Setting(sides, 0, story, FinishKind.Clean, Stipulation.None, false,
                        FeudIntensity.None, ShowType.Television, null), null, story).Points, did));
                }
                double said = got.Average(g => g.Said), was = got.Average(g => g.Did);
                points.AddRange(got.Select(g => (g.Said - said, g.Did - was)));
                followed += got.Max(g => g.Did) - got.MaxBy(g => g.Said).Did;
                random   += got.Max(g => g.Did) - was;
            }
            double r = points.Sum(p => p.Said * p.Did) / Math.Sqrt(points.Sum(p => p.Said * p.Said) * points.Sum(p => p.Did * p.Did));
            output.WriteLine($"  correlation {r:F2}; the suggested kind gives up {followed / pairs:F1} points, a random one {random / pairs:F1}");
            Assert.True(r > 0.7);
            Assert.True(followed < random / 2);
        }

        // ── Loser leaves ─────────────────────────────────────────────────────

        [Fact]
        public void TheLoserIsGoneForEightWeeks_AndComesBackBigger()
        {
            Wrestler a = TestRoster.Make("A", overness: 70), b = TestRoster.Make("B", overness: 70);
            b.Gimmick!.NaturalAlignment = Alignment.Heel;
            var book = new FeudBook();
            var feud = book.GetOrCreate(a, b);
            feud.Advance(Day);
            feud.AddHeat(55);

            var plan = Plan(Stipulation.None, FinishKind.Clean, a: a, b: b);
            plan.Feuds.Add(feud);
            plan.LoserLeaves = true;
            Assert.Contains(plan.Validate(), e => e.Contains("final match"));
            plan.IsBlowOff = true;
            Assert.Empty(plan.Validate());

            ShowResult Run(DateOnly date, ICardItem item)
            {
                var show = new Show { Name = "Big Night", Date = date.ToDateTime(default), Type = ShowType.PremiumEvent };
                show.Card.Add(item);
                return new ShowSimulator(book, seed: 3).Simulate(show);
            }
            var night = Run(Day, new BookedMatch { Plan = plan });
            Assert.Equal(RivalryEnding.LoserLeaves, Assert.Single(book.Records).Ending);
            Assert.Null(a.AwayUntil);
            Assert.Equal(Day.AddDays(Rivalries.AwayDays), b.AwayUntil);
            Assert.True(b.CannotWork(Day.AddDays(30)));
            Assert.Contains(night.Items[0].Notes, n => n.Contains("has to leave"));

            var career = new Career { Promotion = new Promotion { Name = "P" }, StartDate = Day, CurrentDate = Day.AddDays(1), Roster = [a, b] };
            Assert.Contains("loser-leaves", career.Unavailable(b));
            var back = SaveSerializer.FromJson(SaveSerializer.ToJson(career),
                [TestRoster.Make("A", overness: 70), TestRoster.Make("B", overness: 70)]);
            Assert.Equal(b.AwayUntil, back.Roster.First(w => w.RingName == b.RingName).AwayUntil);

            // Nobody forgets somebody they know is coming back.
            double before = b.Overness;
            for (int d = 1; d < Rivalries.AwayDays; d++) HeatEconomy.ApplyDailyDecay(b, Day.AddDays(d), Day);
            Assert.Equal(before, b.Overness);

            var returned = Run(Day.AddDays(Rivalries.AwayDays), new BookedMatch { Plan = Plan(Stipulation.None, a: b, b: a) });
            Assert.Null(b.AwayUntil);
            Assert.Contains(returned.StatusChanges, c => c.Wrestler == b && c.OvernessDelta > 0 && c.Reason.Contains("is back"));
        }

        // ── Bookers who tell stories ─────────────────────────────────────────

        /// <summary>Rivals build rivalries, end them, and use a gimmick match when one is due.</summary>
        [Fact]
        public void RivalPromotions_TellRivalries_AndEndThem()
        {
            var career = RivalTests.NewWorld(PromotionTier.Independent);
            career.FeudBook.Salt = "story";
            for (int d = 0; d < 270; d++) career.AdvanceOneDay();

            var shown = career.Rivals.Where(r => r.Promotion.HasTelevision).ToList();
            foreach (var r in shown)
                output.WriteLine($"  {r.Name,-28} live {string.Join(",", r.Feuds.All.Where(f => f.Level > 2).Select(f => f.Level).OrderDescending().Take(6)),-14} " +
                    $"ended {string.Join(",", r.Feuds.Records.Select(x => $"{x.PeakLevel}{x.Ending.ToString()[0]}").Take(12))}  rules {string.Join(",", r.Stipulations.LastUsed.Keys)}  rating {r.Nights.Average(n => n.Rating):F0}");

            var records = shown.SelectMany(r => r.Feuds.Records).ToList();
            Assert.Contains(records, x => x.PeakLevel >= 5 && x.Ending is RivalryEnding.CleanWin or RivalryEnding.Handshake);
            Assert.True(records.Count(x => x.PeakLevel >= 9) <= records.Count / 5 + 1, "tens are supposed to be rare");
            Assert.Contains(shown, r => r.Stipulations.LastUsed.Count > 0);
        }

        /// <summary>The suggested card brings the story, a kind of match that suits it, and the ending fans asked for.</summary>
        [Fact]
        public void TheSuggestedCard_BooksTheRivalryItsNextStep()
        {
            var career = RivalTests.NewWorld(PromotionTier.National);
            foreach (var belt in career.Titles.Active.ToList()) belt.Retired = true;     // an empty belt is filled first
            var pair = career.PlayerCanBook().Where(w => w.Division == career.PlayerCanBook()[0].Division)
                .OrderByDescending(w => w.EffectiveOverness).Take(2).ToList();
            var feud = career.FeudBook.GetOrCreate(pair[0], pair[1]);
            feud.Advance(career.CurrentDate);
            feud.AddHeat(45);
            feud.RestoreRivalry(80, RivalryTheme.Grudge, 0, FanDemand.FinalMatch, career.CurrentDate, FanDemand.None, 6, career.CurrentDate, 4, 3, 3,
                career.CurrentDate, [], [], []);

            var show = career.Schedule("Big Night", career.CurrentDate, ShowType.PremiumEvent);
            var match = Assert.Single(World.SuggestCard(career, show).OfType<BookedMatch>(), m => pair.All(m.Wrestlers.Contains));
            Assert.Same(feud, match.Plan.Feud);
            Assert.True(match.Plan.IsBlowOff);
            Assert.NotEqual(Stipulation.None, match.Plan.Stipulation);
            Assert.Empty(match.Plan.Validate());

            feud.RestoreRivalry(80, RivalryTheme.Grudge, 0, FanDemand.Answer, career.CurrentDate, FanDemand.None, 6, career.CurrentDate, 4, 3, 3,
                career.CurrentDate, [], [], []);
            var weekly = career.Schedule("Weekly", career.CurrentDate, ShowType.Television);
            Assert.Contains(World.SuggestCard(career, weekly), i => i is not BookedMatch && pair.All(i.Wrestlers.Contains));
        }
    }
}
