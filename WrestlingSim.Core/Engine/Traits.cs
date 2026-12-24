using WrestlingSim.Enums;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// The traits (<see cref="Trait"/>): what each is called, which it cannot sit beside, and what
    /// it does. Everything a trait changes is in this file, so the line the player reads and the
    /// number behind it are kept next to each other.
    ///
    /// In a match, a trait mostly asks for something: the right night, opponent, story or rules.
    /// What somebody is always good at is already in their ratings, and paying for it twice would
    /// lift every match on the show without changing what anybody should book.
    ///
    /// They reach the game in five places:
    ///   • the match (<see cref="Night"/>), as points on the rating, shown before it is booked;
    ///   • promos (<see cref="Promo"/>);
    ///   • what a result does to somebody (<see cref="OnResult"/>);
    ///   • the body: getting hurt, hurting others, learning and ageing;
    ///   • the business: what they ask for, how fast the act wears.
    /// </summary>
    public static class Traits
    {
        public sealed record Info(string Name, string Does, bool Good);

        private static readonly Dictionary<Trait, Info> Catalogue = new()
        {
            [Trait.BigMatchPlayer]   = new("Big Match Player", "Better on premium events and in title matches.", true),
            [Trait.StageFright]      = new("Stage Fright", "Worse on premium events and in title matches.", false),
            [Trait.Workhorse]        = new("Workhorse", "Better on ordinary weekly shows.", true),
            [Trait.PhonesItIn]       = new("Phones It In", "Worse on ordinary weekly shows.", false),
            [Trait.RingGeneral]      = new("Ring General", "Improves any match, an iron man match most, and guides an opponent who needs it.", true),
            [Trait.NeedsAGuide]      = new("Needs a Guide", "Struggles unless the opponent is a Ring General.", false),
            [Trait.PlaysTheCrowd]    = new("Plays the Crowd", "Lifts the crowd in every match.", true),
            [Trait.CrowdKiller]      = new("Crowd Killer", "Loses the crowd in every match.", false),
            [Trait.MasterSeller]     = new("Master Seller", "Makes offence look deadly. Best when taking a beating.", true),
            [Trait.NoSeller]         = new("No-Seller", "Hurts any match except one they dominate.", false),
            [Trait.SafeHands]        = new("Safe Hands", "Opponents are hurt less often.", true),
            [Trait.Reckless]         = new("Reckless", "Opponents are hurt more often.", false),
            [Trait.Fearless]         = new("Fearless", "Better in spotfests and violent matches. Gets hurt more often.", true),
            [Trait.PlaysItSafe]      = new("Plays It Safe", "Worse in spotfests and violent matches. Gets hurt less often.", false),
            [Trait.HitsForReal]      = new("Hits for Real", "Great against the tough, poor against the delicate. Hurts people.", true),
            [Trait.PullsPunches]     = new("Pulls Punches", "Offence looks light. Opponents are hurt less often.", false),
            [Trait.HardAsNails]      = new("Hard as Nails", "Thrives on a hard hitter and in violent matches.", true),
            [Trait.Delicate]         = new("Delicate", "Dislikes hard hitters and violent matches.", false),
            [Trait.TagTeamExpert]    = new("Tag Team Expert", "Better in tag matches.", true),
            [Trait.LoneWolf]         = new("Lone Wolf", "Worse in tag matches.", false),
            [Trait.GimmickMatchStar] = new("Gimmick Match Star", "Better in any gimmick match, from a cage to a submission match.", true),
            [Trait.OldSchool]        = new("Old School", "Worse in violent matches such as cages, tables and ladders.", false),
            [Trait.Natural]          = new("Natural", "Improves quickly.", true),
            [Trait.SlowBurn]         = new("Slow Burn", "Improves slowly.", false),
            [Trait.IronBody]         = new("Iron Body", "Gets hurt less often.", true),
            [Trait.InjuryProne]      = new("Injury Prone", "Gets hurt more often.", false),
            [Trait.FineWine]         = new("Fine Wine", "Declines slowly with age.", true),
            [Trait.BurnsOutFast]     = new("Burns Out Fast", "Declines quickly with age.", false),
            [Trait.Storyteller]      = new("Storyteller", "Better in matches with a rivalry behind them, and in promos.", true),
            [Trait.OffScript]        = new("Off Script", "Wastes a rivalry in the ring, and struggles with a script.", false),
            [Trait.Chameleon]        = new("Chameleon", "Can play any tone in a promo. The act wears slowly.", true),
            [Trait.OneNote]          = new("One-Note", "Weak in any tone that is not theirs. The act wears faster.", false),
            [Trait.Evergreen]        = new("Evergreen", "The act stays fresh much longer.", true),
            [Trait.YesterdaysNews]   = new("Yesterday's News", "The act goes stale quickly.", false),
            [Trait.StarLook]         = new("Star Look", "Gains popularity faster.", true),
            [Trait.Forgettable]      = new("Forgettable", "Gains popularity slowly.", false),
            [Trait.ConsummatePro]    = new("Consummate Pro", "Gives the same good effort every night.", true),
            [Trait.NeedsMotivating]  = new("Needs Motivating", "Superb with a title, a hot rivalry or a big show. Otherwise poor.", false),
            [Trait.LockerRoomLeader] = new("Locker Room Leader", "Everybody in the same company improves faster.", true),
            [Trait.Troublemaker]     = new("Troublemaker", "Everybody in the same company improves more slowly.", false),
            [Trait.Loyal]            = new("Loyal", "Asks for less to stay where they are.", true),
            [Trait.HiredGun]         = new("Hired Gun", "Asks for more to stay where they are.", false),
            [Trait.Easygoing]        = new("Easygoing", "Asks for a little less.", true),
            [Trait.HighMaintenance]  = new("High Maintenance", "Asks for more.", false),
            [Trait.StarMaker]        = new("Star Maker", "Beating them does more for the winner.", true),
            [Trait.Politician]       = new("Politician", "Beating them does less for the winner.", false),
            [Trait.NaturalFace]      = new("Natural Face", "Better as a face, worse as a heel.", true),
            [Trait.NaturalHeel]      = new("Natural Heel", "Better as a heel, worse as a face.", true),
            [Trait.NaturalTweener]   = new("Natural Tweener", "Better when they are neither face nor heel.", true),
            [Trait.FunnyTalker]      = new("Funny Talker", "Better in funny promos.", true),
            [Trait.PhysicalComedian] = new("Physical Comedian", "Better in funny promos that are physical or staged, and on small shows.", true),
            [Trait.FunnyInCharacter] = new("Funny in Character", "Can be funny without breaking a serious character.", true),
            [Trait.Humourless]       = new("Humourless", "Much worse in funny promos.", false),
            [Trait.Aura]             = new("Aura", "Makes any night feel bigger, premium events most of all.", true),
            [Trait.Imposing]         = new("Imposing", "Best booked as the giant or in a squash. Dominant wins say more.", true),
            [Trait.FreakAthlete]     = new("Freak Athlete", "Does things nobody that size should. Best in a spotfest.", true),
            [Trait.KillerFinish]     = new("Killer Finish", "Winning clean gets a bigger reaction and does more for them.", true),
            [Trait.OneOfAKind]       = new("One of a Kind", "Moves like nobody else. Rematches stay fresher, and a great match raises them even when they lose.", true),

            [Trait.CrowdPopper]      = new("Crowd Popper", "Four-star high flyer: better in a spotfest or a ladder match.", true),
            [Trait.ShowStealer]      = new("Show Stealer", "Five-star high flyer: much better in a spotfest or a ladder match.", true),
            [Trait.Unstoppable]      = new("Unstoppable", "Four-star powerhouse: better in a squash, a tables match, or as David or Goliath.", true),
            [Trait.GiantSlayer]      = new("Giant Slayer", "Five-star powerhouse: much better in a squash, a tables match, or as David or Goliath.", true),
            [Trait.FightsAnywhere]   = new("Fights Anywhere", "Four-star brawler: better in a grudge or a violent match.", true),
            [Trait.WarMachine]       = new("War Machine", "Five-star brawler: much better in a grudge or a violent match.", true),
            [Trait.KnockoutPower]    = new("Knockout Power", "Four-star striker: better in a grudge or an even contest.", true),
            [Trait.StrikeClinic]     = new("Strike Clinic", "Five-star striker: much better in a grudge or an even contest.", true),
            [Trait.GroundsAnyone]    = new("Grounds Anyone", "Four-star grappler: better in an even contest, a technical classic, or a submission or iron man match.", true),
            [Trait.SuplexMachine]    = new("Suplex Machine", "Five-star grappler: much better in an even contest, a technical classic, or a submission or iron man match.", true),
            [Trait.LimbTargeter]     = new("Limb Targeter", "Four-star technician: better in a technical classic, a submission match or an I Quit match.", true),
            [Trait.SubmissionMaster] = new("Submission Master", "Five-star technician: much better in a technical classic, a submission match or an I Quit match.", true),
        };

        public static Info Of(Trait t) => Catalogue[t];
        public static string Name(Trait t) => Catalogue[t].Name;

        // ── What cannot sit beside what ──────────────────────────────────────

        private const Trait LastPaired = Trait.Politician;
        private const Trait FirstFromStyle = Trait.CrowdPopper;

        /// <summary>The other half of the pair, or null. Pairs are declared side by side in the enum.</summary>
        public static Trait? Opposite(Trait t) => t <= LastPaired ? (Trait)((int)t ^ 1) : null;

        /// <summary>Traits a wrestler has because of their stars in a style, so nobody is given one.</summary>
        public static bool FromStyle(Trait t) => t >= FirstFromStyle;

        public static bool Contradicts(Trait a, Trait b)
        {
            if (a == b) return false;
            if (Opposite(a) == b) return true;
            bool Side(Trait t) => t is Trait.NaturalFace or Trait.NaturalHeel or Trait.NaturalTweener;
            bool Funny(Trait t) => t is Trait.FunnyTalker or Trait.PhysicalComedian or Trait.FunnyInCharacter;
            return (Side(a) && Side(b))
                || (a == Trait.Humourless && Funny(b))
                || (b == Trait.Humourless && Funny(a));
        }

        /// <summary>Gives somebody a trait, unless it contradicts one they have or comes from a style.</summary>
        public static bool TryAdd(Wrestler w, Trait t)
        {
            if (FromStyle(t) || w.Traits.Contains(t) || w.Traits.Any(x => Contradicts(x, t))) return false;
            w.Traits.Add(t);
            return true;
        }

        // ── Stars ────────────────────────────────────────────────────────────

        /// <summary>A 0–5 rating as the player sees it: half stars, never fewer than one half.</summary>
        public static double HalfStars(double fiveScale) =>
            Math.Max(0.5, Math.Round(Math.Clamp(fiveScale, 0, 5) * 2, MidpointRounding.AwayFromZero) / 2);

        private static readonly (WrestlingStyle Style, Trait Four, Trait Five)[] ByStyle =
        [
            (WrestlingStyle.HighFlyer,  Trait.CrowdPopper,    Trait.ShowStealer),
            (WrestlingStyle.Powerhouse, Trait.Unstoppable,    Trait.GiantSlayer),
            (WrestlingStyle.Brawler,    Trait.FightsAnywhere, Trait.WarMachine),
            (WrestlingStyle.Striker,    Trait.KnockoutPower,  Trait.StrikeClinic),
            (WrestlingStyle.Grappler,   Trait.GroundsAnyone,  Trait.SuplexMachine),
            (WrestlingStyle.Technical,  Trait.LimbTargeter,   Trait.SubmissionMaster),
        ];

        /// <summary>
        /// What their stars in each style have unlocked. Read from the stars the player sees, so
        /// "four stars" on the screen and the trait can never disagree.
        /// </summary>
        public static IReadOnlyList<Trait> StyleTraits(Wrestler w)
        {
            var got = new List<Trait>();
            foreach (var (style, four, five) in ByStyle)
            {
                double stars = HalfStars(w.RingSkills.GetStyleProficiency(style));
                if (stars >= 5) got.Add(five);
                else if (stars >= 4) got.Add(four);
            }
            return got;
        }

        /// <summary>Every style they have four stars in. Two or more is a hybrid.</summary>
        public static IReadOnlyList<WrestlingStyle> StrongStyles(Wrestler w) =>
            ByStyle.Select(s => s.Style)
                   .Where(s => HalfStars(w.RingSkills.GetStyleProficiency(s)) >= 4)
                   .OrderByDescending(s => w.RingSkills.GetStyleProficiency(s)).ToList();

        // ── The match ────────────────────────────────────────────────────────

        /// <summary>What one trait did to one match. Points are out of 100, so 20 is a whole star.</summary>
        public readonly record struct Note(Wrestler Wrestler, double Points, string Text);

        /// <summary>What a match is, as far as traits care. Read by the engine and by the builder.</summary>
        public sealed record Setting(
            IReadOnlyList<MatchSide> Sides, int WinningSide, MatchStory? Story, FinishKind? Finish,
            Stipulation Stipulation, bool ForTitle, FeudIntensity Feud, ShowType? Show, DateOnly? On)
        {
            public bool Tag => Sides.Any(s => s.Members.Count > 1);
            public bool Gimmick => Stipulation != Stipulation.None;
            /// <summary>Weapons, cages, tables and ladders. Not a submission or iron man match.</summary>
            public bool Rough => StipulationRules.IsRough(Stipulation);
            public bool Holds => Stipulation is Stipulation.IQuit or Stipulation.Submission;
            public bool Big => ForTitle || Show == ShowType.PremiumEvent;
            public bool Ordinary => !ForTitle && Show is ShowType.Television or ShowType.HouseShow;
        }

        public static Setting SettingOf(MatchPlan plan, ShowType? show, DateOnly? on) => new(
            plan.Sides, plan.BookedWinningSide is { } won ? plan.Sides.IndexOf(won) : -1,
            plan.Brief?.Story, plan.Brief?.Finish, plan.Stipulation, plan.TitleAtStake is not null,
            plan.Feud?.Intensity ?? FeudIntensity.None, show, on);

        /// <summary>Traits move a rating by three quarters of a star at the very most.</summary>
        public const double MostPoints = 15;

        /// <summary>
        /// What everybody's traits will do to this match, one note per person per trait.
        /// </summary>
        public static IReadOnlyList<Note> Night(Setting s)
        {
            var notes = new List<Note>();
            for (int i = 0; i < s.Sides.Count; i++)
            {
                bool won = i == s.WinningSide;
                var others = s.Sides.Where((_, j) => j != i).SelectMany(x => x.Members).ToList();
                foreach (var w in s.Sides[i].Members)
                {
                    foreach (var t in w.Traits.Concat(StyleTraits(w)))
                        if (One(t, w, s, won, others) is { } hit)
                            notes.Add(new Note(w, hit.Points, $"{w.RingName} ({Name(t)}): {hit.Why}"));
                    if (Seasoning(w, s, others) is { } years)
                        notes.Add(new Note(w, years.Points, $"{w.RingName}: {years.Why}"));
                }
            }
            return notes;
        }

        /// <summary>
        /// The notes as one figure. Each side is averaged so a six-person match is not worth three
        /// times a singles match, then the sides are averaged and doubled: a singles match is the
        /// plain sum of both wrestlers.
        /// </summary>
        public static double Total(Setting s, IReadOnlyList<Note> notes)
        {
            if (notes.Count == 0 || s.Sides.Count == 0) return 0;
            double bySide = s.Sides.Average(side => side.Members.Count == 0 ? 0
                : notes.Where(n => side.Members.Contains(n.Wrestler)).Sum(n => n.Points) / side.Members.Count);
            return Math.Clamp(bySide * 2, -MostPoints, MostPoints);
        }

        /// <summary>
        /// What the points are worth to a match that already scores this much. Help is worth less the
        /// better the match already is, and never makes it perfect: at full value, one booking in a
        /// hundred with a hot rivalry reached five stars whoever was in it. Harm costs what it says.
        /// </summary>
        public static double Worth(double score, double points)
        {
            double room = Math.Max(0, 100 - score);
            return points <= 0 ? points : room <= 0 ? 0 : room * (1 - Math.Exp(-points / room));
        }

        private static (double Points, string Why)? One(
            Trait t, Wrestler w, Setting s, bool won, IReadOnlyList<Wrestler> others)
        {
            bool Against(Trait x) => others.Any(o => o.Has(x));
            bool Story(params MatchStory[] fits) => s.Story is { } told && fits.Contains(told);
            var side = w.Gimmick?.NaturalAlignment;
            bool dominating = won && s.Story == MatchStory.Showcase;
            bool hot = s.Feud >= FeudIntensity.Hot;

            return t switch
            {
                Trait.BigMatchPlayer when s.Big     => (4, "lives for a night like this"),
                Trait.StageFright when s.Big        => (-4, "shrinks on the big occasion"),
                Trait.Workhorse when s.Ordinary     => (2.5, "delivers on an ordinary night"),
                Trait.PhonesItIn when s.Ordinary    => (-3.5, "coasts on an ordinary night"),

                Trait.RingGeneral when Against(Trait.NeedsAGuide) => (3, "talks the opponent through it"),
                Trait.RingGeneral when s.Stipulation == Stipulation.IronMan => (3, "paces a long match better than anybody"),
                Trait.RingGeneral                   => (1, "holds the match together"),
                Trait.NeedsAGuide when Against(Trait.RingGeneral) => null,
                Trait.NeedsAGuide                   => (-3, "has nobody in there to guide them"),

                Trait.PlaysTheCrowd                 => (1.5, "has the crowd in hand"),
                Trait.CrowdKiller                   => (-2.5, "loses the crowd"),

                Trait.MasterSeller when !dominating && Story(MatchStory.FaceInPeril, MatchStory.DavidAndGoliath, MatchStory.Showcase)
                                                    => (3.5, "makes the beating look real"),
                Trait.NoSeller when !dominating     => (-3, "will not sell for the opponent"),

                Trait.Fearless when s.Rough || Story(MatchStory.Spectacle) => (3, "will try anything"),
                Trait.PlaysItSafe when s.Rough || Story(MatchStory.Spectacle) => (-2.5, "holds back in a match that needs risks"),

                Trait.HitsForReal when Against(Trait.HardAsNails) => (3, "is hitting somebody who hits back"),
                Trait.HitsForReal when Against(Trait.Delicate)    => (-4, "is too rough for this opponent"),
                Trait.PullsPunches                  => (-1.5, "throws light offence"),
                Trait.HardAsNails when s.Rough    => (2, "is made for this kind of match"),
                Trait.Delicate when s.Rough       => (-2.5, "does not want to be in this kind of match"),

                Trait.TagTeamExpert when s.Tag      => (3, "knows how a tag match works"),
                Trait.LoneWolf when s.Tag           => (-3, "does not work well with a partner"),
                Trait.GimmickMatchStar when s.Gimmick => (4, "is at their best in a gimmick match"),
                Trait.OldSchool when s.Rough      => (-3, "is out of place in a gimmick match"),

                Trait.Storyteller when s.Feud >= FeudIntensity.Building => (3, "brings the rivalry into the match"),
                Trait.OffScript when s.Feud >= FeudIntensity.Building   => (-3, "forgets there is a rivalry"),

                Trait.ConsummatePro                 => (1, "gives an honest night's work"),
                Trait.NeedsMotivating when s.Big || hot => (3.5, "has a reason to care tonight"),
                Trait.NeedsMotivating               => (-5, "has no reason to care: no title, big show or hot rivalry"),

                Trait.NaturalFace when side == Alignment.Face => (1.5, "is easy to cheer"),
                Trait.NaturalFace when side == Alignment.Heel => (-3, "is a poor fit as a heel"),
                Trait.NaturalHeel when side == Alignment.Heel => (1.5, "is easy to boo"),
                Trait.NaturalHeel when side == Alignment.Face => (-3, "is a poor fit as a face"),
                Trait.NaturalTweener when side == Alignment.Tweener => (2, "is neither hero nor villain, and better for it"),

                Trait.PhysicalComedian when s.Show == ShowType.HouseShow => (2, "has a small crowd laughing"),

                Trait.Aura when s.Big               => (3, "makes a big night feel bigger"),
                Trait.Aura                          => (1, "makes it feel like an event"),
                Trait.Imposing when dominating      => (3, "looks like a monster"),
                Trait.Imposing when Story(MatchStory.DavidAndGoliath) => (3, "is the giant this story needs"),
                Trait.FreakAthlete when Story(MatchStory.Spectacle) => (3, "does what nobody else can"),
                Trait.KillerFinish when won && s.Finish is null or FinishKind.Clean or FinishKind.Dominant or FinishKind.Submission
                                                    => (2, "has a finish the crowd waits for"),
                Trait.OneOfAKind when s.Big         => (3.5, "gives them something they will remember"),
                Trait.OneOfAKind                    => (1.5, "moves like nobody else"),

                Trait.CrowdPopper when Story(MatchStory.Spectacle) || s.Stipulation == Stipulation.Ladder => (2, "suits a match with this much flying"),
                Trait.ShowStealer when Story(MatchStory.Spectacle) || s.Stipulation == Stipulation.Ladder => (4, "owns a match with this much flying"),
                Trait.Unstoppable when dominating || s.Stipulation == Stipulation.Tables || Story(MatchStory.DavidAndGoliath) => (2, "suits a one-sided fight"),
                Trait.GiantSlayer when dominating || s.Stipulation == Stipulation.Tables || Story(MatchStory.DavidAndGoliath) => (4, "owns a one-sided fight"),
                Trait.FightsAnywhere when s.Rough || Story(MatchStory.Grudge) => (2, "suits a fight like this"),
                Trait.WarMachine when s.Rough || Story(MatchStory.Grudge)     => (4, "owns a fight like this"),
                Trait.KnockoutPower when Story(MatchStory.Grudge, MatchStory.EvenContest) => (1.5, "always has a knockout in hand"),
                Trait.StrikeClinic when Story(MatchStory.Grudge, MatchStory.EvenContest)  => (3, "puts on a striking clinic"),
                Trait.GroundsAnyone when s.Stipulation is Stipulation.Submission or Stipulation.IronMan || Story(MatchStory.TechnicalExhibition, MatchStory.EvenContest) => (1.5, "can ground anybody"),
                Trait.SuplexMachine when s.Stipulation is Stipulation.Submission or Stipulation.IronMan || Story(MatchStory.TechnicalExhibition, MatchStory.EvenContest) => (3, "can throw anybody"),
                Trait.LimbTargeter when s.Holds || Story(MatchStory.TechnicalExhibition) => (2, "picks a limb and works it"),
                Trait.SubmissionMaster when s.Holds || Story(MatchStory.TechnicalExhibition) => (4, "is a master of this kind of match"),
                _ => null
            };
        }

        /// <summary>
        /// Experience, which is not ability: a gifted rookie keeps every star they have, and is
        /// still a rookie on a big night. A veteran opposite carries them through it.
        /// </summary>
        private static (double Points, string Why)? Seasoning(Wrestler w, Setting s, IReadOnlyList<Wrestler> others)
        {
            if (s.On is not { } on || !s.Big || w.ExperienceOn(on) is not { } mine || mine >= RookieBelow) return null;
            return others.Any(o => o.ExperienceOn(on) >= VeteranFrom)
                ? null
                : (-2, "a rookie on a big night, with no veteran opposite");
        }

        public const int RookieBelow = 25, SeasonedFrom = 50, VeteranFrom = 75;

        public static string ExperienceWord(int experience) => experience switch
        {
            >= VeteranFrom  => "Veteran",
            >= SeasonedFrom => "Seasoned",
            >= RookieBelow  => "Regular",
            _               => "Rookie"
        };

        /// <summary>Years in the ring as 0–100: 25 at three years, 50 at eight, 75 at fifteen, 100 at twenty-five.</summary>
        public static int ExperienceFrom(int years)
        {
            (int Year, int Value)[] curve = [(0, 5), (3, 25), (8, 50), (15, 75), (25, 100)];
            for (int i = 1; i < curve.Length; i++)
                if (years <= curve[i].Year)
                {
                    var (y0, v0) = curve[i - 1];
                    var (y1, v1) = curve[i];
                    return (int)Math.Round(v0 + (v1 - v0) * (Math.Max(0, years) - y0) / (double)(y1 - y0));
                }
            return 100;
        }

        /// <summary>How tired the crowd is of a pairing, when one of them moves like nobody else.</summary>
        public static double Familiarity(IEnumerable<Wrestler> people, double familiarity) =>
            familiarity < 1 && people.Any(w => w.Has(Trait.OneOfAKind))
                ? familiarity + (1 - familiarity) * 0.4
                : familiarity;

        // ── What a result does ───────────────────────────────────────────────

        /// <summary>A match this good raises a <see cref="Trait.OneOfAKind"/> who lost it.</summary>
        public const double RememberedFrom = 3.5;

        public static StatusChange OnResult(StatusChange change, bool won, CharacterTypes.ResultKind kind,
                                            double stars, IReadOnlyCollection<Wrestler> beaten)
        {
            var w = change.Wrestler;
            double over = change.OvernessDelta;

            if (won && over > 0)
            {
                if (beaten.Any(b => b.Has(Trait.StarMaker)))  over *= 1.3;
                if (beaten.Any(b => b.Has(Trait.Politician))) over *= 0.7;
                if (w.Has(Trait.StarLook))    over *= 1.15;
                if (w.Has(Trait.Forgettable)) over *= 0.8;
                if (w.Has(Trait.KillerFinish) && kind is CharacterTypes.ResultKind.DominantWin or CharacterTypes.ResultKind.HardWin) over *= 1.1;
                if (w.Has(Trait.Imposing) && kind == CharacterTypes.ResultKind.DominantWin) over *= 1.15;
            }
            else if (!won && w.Has(Trait.OneOfAKind) && stars >= RememberedFrom)
            {
                return change with
                {
                    OvernessDelta = HeatEconomy.DampenGain(w, 0.4),
                    Reason = $"{change.Reason} {w.RingName} lost, but nobody there will forget what they did."
                };
            }
            return over == change.OvernessDelta ? change : change with { OvernessDelta = over };
        }

        // ── Promos ───────────────────────────────────────────────────────────

        /// <summary>What their traits add to a promo's expected score, out of 100.</summary>
        public static double Promo(Wrestler w, PromoForm form, PromoStaging staging, PromoRegister register, bool theirTone)
        {
            double p = 0;
            if (w.Has(Trait.Storyteller)) p += 4;
            if (w.Has(Trait.OffScript) && form == PromoForm.Scripted) p -= 8;
            if (w.Has(Trait.Chameleon) && !theirTone) p += 6;
            if (w.Has(Trait.OneNote) && !theirTone) p -= 8;
            if (w.Has(Trait.Aura) && register is PromoRegister.Menacing or PromoRegister.Cold) p += 5;
            if (register == PromoRegister.Funny)
            {
                if (w.Has(Trait.FunnyTalker)) p += 8;
                if (w.Has(Trait.PhysicalComedian) && staging is PromoStaging.Physical or PromoStaging.SetPiece) p += 8;
                if (w.Has(Trait.Humourless)) p -= 15;
            }
            return p;
        }

        // ── The body ─────────────────────────────────────────────────────────

        public static double InjuryFactor(Wrestler w, Wrestler? opponent)
        {
            double f = 1;
            if (w.Has(Trait.IronBody))    f *= 0.65;
            if (w.Has(Trait.InjuryProne)) f *= 1.5;
            if (w.Has(Trait.Fearless))    f *= 1.2;
            if (w.Has(Trait.PlaysItSafe)) f *= 0.8;
            if (opponent is null) return f;
            if (opponent.Has(Trait.SafeHands))    f *= 0.7;
            if (opponent.Has(Trait.Reckless))     f *= 1.5;
            if (opponent.Has(Trait.HitsForReal))  f *= 1.25;
            if (opponent.Has(Trait.PullsPunches)) f *= 0.85;
            return f;
        }

        public static double LearningFactor(Wrestler w) =>
            w.Has(Trait.Natural) ? 1.35 : w.Has(Trait.SlowBurn) ? 0.7 : 1;

        public static double DeclineFactor(Wrestler w) =>
            w.Has(Trait.FineWine) ? 0.5 : w.Has(Trait.BurnsOutFast) ? 1.6 : 1;

        /// <summary>What the people around them do for everybody's learning, in one company.</summary>
        public static double LockerRoom(IEnumerable<Wrestler> colleagues)
        {
            int leaders = 0, trouble = 0;
            foreach (var w in colleagues)
            {
                if (w.Has(Trait.LockerRoomLeader)) leaders++;
                if (w.Has(Trait.Troublemaker)) trouble++;
            }
            return Math.Clamp(1 + 0.05 * leaders - 0.07 * trouble, 0.75, 1.2);
        }

        // ── The business ─────────────────────────────────────────────────────

        public static double WearFactor(Wrestler w)
        {
            double f = 1;
            if (w.Has(Trait.Evergreen))      f *= 0.6;
            if (w.Has(Trait.YesterdaysNews)) f *= 1.6;
            if (w.Has(Trait.OneOfAKind))     f *= 0.75;
            if (w.Has(Trait.Chameleon))      f *= 0.85;
            if (w.Has(Trait.OneNote))        f *= 1.2;
            return f;
        }

        public static double PriceFactor(Wrestler w) =>
            w.Has(Trait.Easygoing) ? 0.93 : w.Has(Trait.HighMaintenance) ? 1.15 : 1;

        /// <summary>What they ask of the company they already work for, against what they ask anybody else.</summary>
        public static decimal StayingFactor(Wrestler w) =>
            w.Has(Trait.Loyal) ? 0.88m : w.Has(Trait.HiredGun) ? 1.12m : 1m;

        // ── Generated people ─────────────────────────────────────────────────

        /// <summary>
        /// Traits for somebody made up: usually two to four, the good ones a little likelier, never a
        /// contradiction. From its own stream, seeded by their id, so it moves no other generated
        /// number and gives the same person the same traits whenever it is asked.
        /// </summary>
        public static void Roll(Wrestler w)
        {
            var rng = new Random(StableSeed.From(w.Id, "traits"));
            int want = 1 + rng.Next(4);
            var pool = Enum.GetValues<Trait>().Where(t => !FromStyle(t) && Suits(w, t)).ToList();
            for (int tries = 0; w.Traits.Count < want && tries < 40; tries++)
            {
                var t = pool[rng.Next(pool.Count)];
                // The rare ones are what makes finding somebody who has one worth something.
                double keep = t is Trait.OneOfAKind or Trait.Aura or Trait.FreakAthlete or Trait.KillerFinish ? 0.25
                            : Of(t).Good ? 1 : 0.75;
                if (rng.NextDouble() < keep) TryAdd(w, t);
            }
        }

        /// <summary>A trait has to be believable for the body and character it lands on.</summary>
        private static bool Suits(Wrestler w, Trait t) => t switch
        {
            Trait.Imposing       => w.Physical.Size >= 4,
            Trait.FreakAthlete   => w.Physical.Agility + w.Physical.Speed + w.Physical.Strength >= 230,
            Trait.MasterSeller   => w.Mental.Selling >= 70,
            Trait.NoSeller       => w.Mental.Selling < 75,
            Trait.RingGeneral    => w.Mental.Psychology >= 72,
            Trait.NeedsAGuide    => w.Mental.Psychology < 65,
            Trait.NaturalFace    => w.Gimmick?.NaturalAlignment != Alignment.Heel,
            Trait.NaturalHeel    => w.Gimmick?.NaturalAlignment != Alignment.Face,
            _                    => true
        };
    }
}
