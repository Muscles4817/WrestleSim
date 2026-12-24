using WrestlingSim.Engine;
using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.Person;
using Xunit.Abstractions;

namespace WrestlingSim.Tests
{
    /// <summary>What makes a wrestler play like themselves: <see cref="Traits"/>.</summary>
    public class TraitTests(ITestOutputHelper output)
    {
        private static readonly List<Wrestler> Shipped = DataLoaders.LoadEmbeddedWrestlers();
        private static readonly DateOnly Day = new(2026, 6, 1);

        private static Wrestler With(string name, params Trait[] traits)
        {
            // No style near four stars, so nothing but the traits named is in play.
            var w = TestRoster.Make(name, overness: 60);
            w.RingSkills = new RingSkills(3, 3, 3, 3, 3, 3);
            w.Traits = [.. traits];
            return w;
        }

        private static Traits.Setting Match(Wrestler a, Wrestler b, MatchStory story = MatchStory.EvenContest,
            Stipulation stipulation = Stipulation.None, bool title = false,
            FeudIntensity feud = FeudIntensity.None, ShowType? show = ShowType.Television, DateOnly? on = null) =>
            new([new MatchSide { Members = [a] }, new MatchSide { Members = [b] }], 0, story, FinishKind.Clean,
                stipulation, title, feud, show, on);

        private static double Points(Traits.Setting s) => Traits.Total(s, Traits.Night(s));

        [Fact]
        public void EveryTrait_HasANameAndSaysWhatItDoes_AndNoTwoShareAName()
        {
            var all = Enum.GetValues<Trait>();
            Assert.All(all, t => Assert.False(string.IsNullOrWhiteSpace(Traits.Of(t).Does)));
            Assert.Equal(all.Length, all.Select(Traits.Name).Distinct().Count());
        }

        [Fact]
        public void Opposites_AreMutual_OneGoodAndOneBad_AndCannotSitTogether()
        {
            var pairs = Enum.GetValues<Trait>().Where(t => Traits.Opposite(t) is not null).ToList();
            Assert.Equal(46, pairs.Count);
            foreach (var t in pairs)
            {
                var other = Traits.Opposite(t)!.Value;
                Assert.Equal(t, Traits.Opposite(other));
                Assert.NotEqual(Traits.Of(t).Good, Traits.Of(other).Good);
                var w = With("x", t);
                Assert.False(Traits.TryAdd(w, other));
            }
            Assert.Equal(Trait.StageFright, Traits.Opposite(Trait.BigMatchPlayer));
            Assert.Equal(Trait.Politician, Traits.Opposite(Trait.StarMaker));
            Assert.Null(Traits.Opposite(Trait.OneOfAKind));
        }

        [Fact]
        public void OnlyOneNaturalSide_AndHumourlessRulesOutEveryKindOfFunny_ButTheKindsMix()
        {
            var w = With("x", Trait.NaturalFace, Trait.FunnyTalker);
            Assert.False(Traits.TryAdd(w, Trait.NaturalTweener));
            Assert.False(Traits.TryAdd(w, Trait.Humourless));
            Assert.True(Traits.TryAdd(w, Trait.PhysicalComedian));
            Assert.True(Traits.TryAdd(w, Trait.FunnyInCharacter));
            Assert.False(Traits.TryAdd(With("y", Trait.Humourless), Trait.FunnyInCharacter));
        }

        /// <summary>
        /// Real people carry how they perform, not guesses at how they behave or at their health.
        /// Those traits exist for generated wrestlers.
        /// </summary>
        [Fact]
        public void TheShippedRoster_HasTraits_NoneContradict_AndNoneAreAboutPrivateConduct()
        {
            Trait[] notOurs =
            [
                Trait.Reckless, Trait.PhonesItIn, Trait.Troublemaker, Trait.Politician, Trait.HiredGun,
                Trait.HighMaintenance, Trait.InjuryProne, Trait.Forgettable, Trait.YesterdaysNews
            ];
            foreach (var w in Shipped)
            {
                Assert.True(w.Traits.Count > 0, $"{w.RingName} has no traits");
                Assert.Equal(w.Traits.Count, w.Traits.Distinct().Count());
                Assert.DoesNotContain(w.Traits, t => Traits.FromStyle(t) || notOurs.Contains(t));
                foreach (var a in w.Traits)
                    Assert.DoesNotContain(w.Traits, b => Traits.Contradicts(a, b));
            }
        }

        [Fact]
        public void Skills_AreSplit_SoAGreatActorCanBeAPoorTalker()
        {
            Wrestler W(string n) => Shipped.Single(w => w.RingName == n);
            var rhea = W("Rhea Ripley");
            Assert.True(PerformerSkills.Acting(rhea) >= PerformerSkills.Talking(rhea) + 1.5);

            var knight = W("LA Knight");
            Assert.True(PerformerSkills.Talking(knight) > PerformerSkills.Presence(knight));

            // Held together by nothing he says.
            var gunther = W("Gunther");
            Assert.True(PerformerSkills.Presence(gunther) > PerformerSkills.Talking(gunther));
        }

        [Fact]
        public void Experience_IsNotAbility()
        {
            var gifted = With("gifted");
            gifted.RingSkills = new RingSkills(4, 5, 5, 4, 4, 4);
            gifted.DebutedIn = Day.Year;
            Assert.Equal("Rookie", Traits.ExperienceWord(gifted.ExperienceOn(Day)!.Value));
            Assert.Contains(Trait.SuplexMachine, Traits.StyleTraits(gifted));

            var old = With("old"); old.DebutedIn = Day.Year - 20;
            Assert.Equal("Veteran", Traits.ExperienceWord(old.ExperienceOn(Day)!.Value));

            var regular = With("regular"); regular.DebutedIn = Day.Year - 5;
            Assert.True(Points(Match(gifted, regular, title: true, on: Day)) < Points(Match(gifted, old, title: true, on: Day)));

            for (int y = 1; y < 40; y++) Assert.True(Traits.ExperienceFrom(y) >= Traits.ExperienceFrom(y - 1));
            Assert.Equal(100, Traits.ExperienceFrom(40));
        }

        [Fact]
        public void StyleTraits_FollowTheStarsOnTheScreen()
        {
            var w = With("x");
            w.RingSkills = new RingSkills(3.7, 1, 4.8, 1, 3.8, 1);
            Assert.Equal(4, Traits.HalfStars(3.8));
            Assert.Equal([Trait.GiantSlayer, Trait.FightsAnywhere], Traits.StyleTraits(w));
            Assert.Equal("powerhouse and brawler hybrid", PerformerSkills.StyleWords(w));
        }

        [Fact]
        public void TheRightNight_IsHalfOfIt()
        {
            var plain = With("plain");
            foreach (var (t, good, bad) in new[]
            {
                (Trait.BigMatchPlayer, Match(With("a", Trait.BigMatchPlayer), plain, show: ShowType.PremiumEvent), Match(With("a", Trait.BigMatchPlayer), plain)),
                (Trait.Workhorse, Match(With("a", Trait.Workhorse), plain), Match(With("a", Trait.Workhorse), plain, show: ShowType.PremiumEvent)),
                (Trait.GimmickMatchStar, Match(With("a", Trait.GimmickMatchStar), plain, stipulation: Stipulation.SteelCage), Match(With("a", Trait.GimmickMatchStar), plain)),
                (Trait.Storyteller, Match(With("a", Trait.Storyteller), plain, feud: FeudIntensity.Hot), Match(With("a", Trait.Storyteller), plain)),
                (Trait.FreakAthlete, Match(With("a", Trait.FreakAthlete), plain, MatchStory.Spectacle), Match(With("a", Trait.FreakAthlete), plain)),
                (Trait.NeedsMotivating, Match(With("a", Trait.NeedsMotivating), plain, title: true), Match(With("a", Trait.NeedsMotivating), plain)),
            })
            {
                Assert.True(Points(good) > 0, $"{t} should help on its night");
                Assert.True(Points(bad) <= 0, $"{t} should not help off it");
            }
        }

        [Fact]
        public void TheOpponentMatters()
        {
            var green = With("green", Trait.NeedsAGuide);
            Assert.True(Points(Match(green, With("a"))) < 0);
            Assert.True(Points(Match(green, With("a", Trait.RingGeneral))) > 0);

            var stiff = With("stiff", Trait.HitsForReal);
            Assert.True(Points(Match(stiff, With("a", Trait.HardAsNails))) > 0);
            Assert.True(Points(Match(stiff, With("a", Trait.Delicate))) < 0);
        }

        [Fact]
        public void ASixPersonMatch_IsNotWorthThreeTimesASinglesMatch()
        {
            MatchSide Three(string n) => new() { Members = [With(n + 1, Trait.PlaysTheCrowd), With(n + 2, Trait.PlaysTheCrowd), With(n + 3, Trait.PlaysTheCrowd)] };
            var six = Match(With("a"), With("b")) with { Sides = [Three("a"), Three("b")] };
            var one = Match(With("a", Trait.PlaysTheCrowd), With("b", Trait.PlaysTheCrowd));
            Assert.Equal(Points(one), Points(six), 6);
        }

        [Fact]
        public void TheEngineScoresExactlyWhatTheBuilderPromised()
        {
            var a = With("a", Trait.BigMatchPlayer, Trait.Aura);
            var b = With("b", Trait.CrowdKiller);
            var sides = new List<MatchSide> { new() { Members = [a] }, new() { Members = [b] } };
            var brief = new MatchBrief();
            var plan = new MatchPlan { Sides = sides, Brief = brief, Beats = BriefDirector.Write(brief, sides).Beats.ToList() };
            var r = new MatchEngine(3).Execute(plan, on: Day, show: ShowType.PremiumEvent);
            var setting = Traits.SettingOf(plan, ShowType.PremiumEvent, Day);
            double before = r.FinalScore - r.Breakdown.TraitNudge;
            Assert.Equal(Traits.Worth(before, Points(setting)), r.Breakdown.TraitNudge, 6);
            Assert.True(r.Breakdown.TraitNudge > 0);

            var (helps, hurts) = BriefCritique.TraitsFor(setting);
            Assert.Equal(2, helps.Count);
            Assert.Single(hurts);

            a.Traits.Clear(); b.Traits.Clear();
            var without = new MatchEngine(3).Execute(plan, on: Day, show: ShowType.PremiumEvent);
            Assert.Equal(r.Breakdown.TraitNudge, r.FinalScore - without.FinalScore, 6);
        }

        [Fact]
        public void HelpFadesNearPerfect_AndHarmDoesNot()
        {
            Assert.InRange(Traits.Worth(40, 5), 4.5, 5);
            Assert.InRange(Traits.Worth(95, 15), 1, 4.99);
            Assert.Equal(0, Traits.Worth(100, 15));
            Assert.Equal(-5, Traits.Worth(95, -5));
        }

        [Fact]
        public void OneOfAKind_KeepsRematchesFresh_AndGainsFromAGreatMatchTheyLost()
        {
            var rvd = With("x", Trait.OneOfAKind);
            Assert.True(Traits.Familiarity([rvd, With("y")], 0.5) > 0.5);
            Assert.Equal(1.1, Traits.Familiarity([rvd, With("y")], 1.1));
            Assert.Equal(0.5, Traits.Familiarity([With("z"), With("y")], 0.5));

            StatusChange Lost(double stars) => Traits.OnResult(new StatusChange(rvd, -1, -2, "Beaten."), false,
                CharacterTypes.ResultKind.CloseLoss, stars, []);
            Assert.True(Lost(4).OvernessDelta > 0);
            Assert.Equal(-1, Lost(2).OvernessDelta);
        }

        [Fact]
        public void BeatingAStarMaker_IsWorthMoreThanBeatingAPolitician()
        {
            double Win(Trait t) => Traits.OnResult(new StatusChange(With("w"), 1, 1, "Won."), true,
                CharacterTypes.ResultKind.HardWin, 3, [With("l", t)]).OvernessDelta;
            Assert.True(Win(Trait.StarMaker) > 1 && Win(Trait.Politician) < 1);
        }

        [Fact]
        public void TheBodyTheActAndThePrice()
        {
            double Hurt(Wrestler w, Wrestler by) => InjuryRisk.PerBeat(w, BeatIntensity.High, 5, 1, by, PromotionTier.Established, BodyPart.Knee, Day);
            var plain = With("p");
            Assert.True(Hurt(With("a", Trait.IronBody), plain) < Hurt(plain, plain));
            Assert.True(Hurt(plain, With("a", Trait.Reckless)) > Hurt(plain, With("b", Trait.SafeHands)));

            Assert.True(CharacterFreshness.WearPerAppearance(With("a", Trait.Evergreen), ShowType.Television)
                      < CharacterFreshness.WearPerAppearance(With("b", Trait.YesterdaysNews), ShowType.Television));
            Assert.True(TalentMarket.PerDateAsk(With("a", Trait.HighMaintenance)) > TalentMarket.PerDateAsk(With("b", Trait.Easygoing)));
        }

        [Fact]
        public void LearningFollowsTheTraitAndTheLockerRoom()
        {
            double Learn(double room, params Trait[] traits)
            {
                var w = With("same", traits);
                w.BornIn = Day.Year - 22; w.DebutedIn = Day.Year - 1;
                w.Development = Growth.Read(w, Day);
                Array.Fill(w.Development.Ceiling, 100);
                Array.Fill(w.Development.Worked, 5);
                return Growth.Step(w, Day, room)[(int)SkillGroup.Mat];
            }
            Assert.True(Learn(1, Trait.Natural) > Learn(1));
            Assert.True(Learn(1, Trait.SlowBurn) < Learn(1));
            Assert.True(Learn(Traits.LockerRoom([With("a", Trait.LockerRoomLeader)])) > Learn(1));
            Assert.True(Traits.LockerRoom([With("a", Trait.Troublemaker)]) < 1);
        }

        [Fact]
        public void FunnyPeopleAreFunny_AndHumourlessOnesAreNot()
        {
            double Funny(params Trait[] t) => Promos.Read(With("x", t), PromoForm.Free, PromoStaging.Physical, PromoRegister.Funny, 60).Expected;
            Assert.True(Funny(Trait.FunnyTalker) > Funny());
            Assert.True(Funny(Trait.FunnyTalker, Trait.PhysicalComedian) > Funny(Trait.FunnyTalker));
            Assert.True(Funny(Trait.Humourless) < Funny());
        }

        [Fact]
        public void GeneratedPeople_GetBelievableTraits_TheSameEveryTime()
        {
            var people = Enumerable.Range(0, 400).Select(i =>
            {
                var w = With("gen " + i);
                w.Physical.Size = 1 + i % 5;
                Traits.Roll(w);
                return w;
            }).ToList();

            foreach (var w in people)
            {
                Assert.InRange(w.Traits.Count, 1, 4);
                Assert.DoesNotContain(w.Traits, a => w.Traits.Any(b => Traits.Contradicts(a, b)));
                if (w.Has(Trait.Imposing)) Assert.True(w.Physical.Size >= 4);
                var again = With(w.RealName); again.Physical.Size = w.Physical.Size;
                Traits.Roll(again);
                Assert.Equal(w.Traits, again.Traits);
            }
            output.WriteLine($"  good {people.Sum(w => w.Traits.Count(t => Traits.Of(t).Good))}, bad {people.Sum(w => w.Traits.Count(t => !Traits.Of(t).Good))}");
            Assert.Contains(people, w => w.Has(Trait.OneOfAKind));
        }

        /// <summary>Traits change which match to book. They must not quietly lift every match on the show.</summary>
        [Fact]
        public void AnOrdinaryMatch_IsBarelyMovedByWhoeverIsInIt()
        {
            var rng = new Random(StableSeed.From("trait drift"));
            var points = Enumerable.Range(0, 3000).Select(_ =>
            {
                var a = Shipped[rng.Next(Shipped.Count)];
                var b = Shipped.Where(w => w != a && w.Division == a.Division).ElementAt(rng.Next(40));
                return Points(Match(a, b, (MatchStory)rng.Next(Enum.GetValues<MatchStory>().Length), on: Day));
            }).OrderBy(x => x).ToList();
            output.WriteLine($"  mean {points.Average():F2}  p5 {points[150]:F1}  p95 {points[2850]:F1} (20 is a star)");
            Assert.InRange(points.Average(), 0, 4);
            Assert.True(points[2850] - points[150] >= 5, "Traits should be visible in the spread.");
        }
    }
}
