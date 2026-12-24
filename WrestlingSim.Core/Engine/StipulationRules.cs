using WrestlingSim.Enums;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// What a gimmick match takes away, what it demands in return, and what it is worth.
    ///
    /// Doc 20 §6.2 is the ladder; doc 04 §5 names the cost of overusing it — "every match
    /// becoming a gimmick match makes the cage mean nothing" — and doc 17 §4.1 puts a number
    /// on that: a stipulation match type is fresh for **1–2 uses per year, per promotion**.
    ///
    /// Three rules, and all three have to be here or the feature is a free rating bonus:
    ///
    ///   • **It removes escape routes.** <see cref="Allows"/>. Doc 04 says the screwjob
    ///     finish "protects both, sells the rematch"; a stipulation is the removal of that.
    ///   • **It has to be earned.** <see cref="Escalation"/>. Doc 20 §6: the stipulation
    ///     must be *proportional* to what was built, and a cage for a feud that never got
    ///     past words is worse than no cage at all.
    ///   • **It has to be rare.** <see cref="Scarcity"/>. Doc 20 §9: "using a cage match
    ///     monthly should devalue all cage matches."
    ///
    /// Every one of these is a pure function, so each can be asserted as itself rather than
    /// inferred from a match that ran — which is this codebase's standing lesson.
    /// </summary>
    public static class StipulationRules
    {
        // ── What it takes away ───────────────────────────────────────────────

        /// <summary>
        /// Whether this beat can end a match under this stipulation.
        ///
        /// The one property that holds across the whole enum, and the sentence the feature
        /// exists to state: **every stipulation forbids the disqualification and the
        /// count-out**. Those are the two finishes that let somebody lose without being
        /// beaten (<see cref="FinishWeight.Protected"/>), so removing them is what a
        /// gimmick match *is*. Everything else below is one rung's particular character.
        ///
        /// **A beat that is not a finish is always allowed**, and that guard is load-bearing
        /// rather than defensive. The rungs are written as the set of finishes they permit —
        /// Last Man Standing is `is FinishClean or FinishSuperFinisher` — so without it,
        /// asking about a hot opening gets `false`. The builder's beat-library gate asked
        /// exactly that, for every template, and choosing Last Man Standing or I Quit
        /// disabled the entire library: two of the four rungs were unbookable. Fixed here
        /// rather than at the call site because there were already three callers and the
        /// trap was invisible from all of them.
        ///
        /// A stipulation constrains how a match can *end*. It has nothing to say about how
        /// one is worked.
        /// </summary>
        public static bool Allows(Stipulation stipulation, BeatType beat)
        {
            if (stipulation == Stipulation.None) return true;
            if (!new Models.MatchPlan.MatchBeat { Type = beat }.IsFinish) return true;

            var finish = beat;

            // The universal rule. Nothing on the ladder lets you lose cheaply.
            if (finish is BeatType.FinishDQ or BeatType.FinishCountout) return false;

            return stipulation switch
            {
                // A run-in is legal, which is precisely why it stops being an excuse —
                // see Weigh.
                Stipulation.NoDisqualification => true,

                // What the cage is *for*. Doc 20: "nobody escapes, nobody interferes."
                Stipulation.SteelCage => finish != BeatType.FinishInterference,

                // "Only unconsciousness ends it." Nothing that relies on the other person
                // being briefly beaten — a roll-up, a hold they can escape — counts, and
                // nobody outside the match can end it for them.
                Stipulation.LastManStanding =>
                    finish is BeatType.FinishClean or BeatType.FinishSuperFinisher,

                // The only rung that names a way to win instead of removing several.
                Stipulation.IQuit or Stipulation.Submission => finish == BeatType.FinishSubmission,

                // Nobody is pinned, so there is nothing to roll up and nobody to tap. A friend
                // can still tip the ladder.
                Stipulation.Tables or Stipulation.Ladder =>
                    finish is BeatType.FinishClean or BeatType.FinishSuperFinisher or BeatType.FinishInterference,

                // The last fall can come any way a fall can, a flash pin included.
                Stipulation.IronMan => finish != BeatType.FinishInterference,

                _ => true
            };
        }

        /// <summary>
        /// How decisive the audience found this finish, given the rules it happened under.
        ///
        /// Exactly one cell differs from <see cref="HeatEconomy.WeightOf(BeatType)"/>, and
        /// it is the sharpest thing in this file: **a run-in in a No-DQ match is a clean
        /// loss.** Interference reads as protected because it is against the rules — the
        /// audience forgives a loss it can blame on a rule being broken. Announce that
        /// there are no rules and there is nothing left to blame.
        ///
        /// It follows, through <see cref="TitleEconomy.ChangesHands"/> and without a line
        /// of code there, that a championship *does* change hands on a run-in finish once
        /// the match is No DQ. That is the classic, and it is the reason a booker who needs
        /// a belt off somebody reaches for a stipulation.
        /// </summary>
        public static FinishWeight Weigh(Stipulation stipulation, BeatType finish)
        {
            var plain = HeatEconomy.WeightOf(finish);

            if (stipulation == Stipulation.None) return plain;
            if (!Allows(stipulation, finish)) return plain;

            // A roll-up is still a fluke: it is a legal pinfall either way, and the
            // stipulation has no opinion about whether it convinced anybody.
            return plain == FinishWeight.Protected ? FinishWeight.Decisive : plain;
        }

        /// <summary>
        /// Whether a feud declared as blown off by this finish actually got resolved.
        ///
        /// Doc 20 §6.1: a blow-off has to *resolve*. A count-out settles nothing, and
        /// neither does a run-in — under the rules. Take the rules away and the run-in
        /// settles everything, which is doc 20's whole argument for reaching for a
        /// stipulation at the end of a feud: the stipulation is what removes the escape
        /// route that would otherwise leave the story open.
        ///
        /// Extracted rather than left inline because it was written twice, in the Blazor
        /// match screen and the console booking flow, and tested in neither.
        /// </summary>
        public static bool SettlesAFeud(Stipulation stipulation, BeatType finish) =>
            Weigh(stipulation, finish) != FinishWeight.Protected;

        // ── What it demands ──────────────────────────────────────────────────

        /// <summary>
        /// The least a feud has to have reached before this rung reads as earned.
        ///
        /// Doc 20 §6.2's ladder in order, mapped onto the intensity tiers the feud book
        /// already keeps. This is the closest thing available to the "escalation level"
        /// doc 20 §9 asks for and nothing yet provides — intensity is derived from heat, so
        /// it measures how *much* has happened rather than *what*. Named here rather than
        /// hidden so that the day a real escalation level exists, there is one function to
        /// move it to.
        /// </summary>
        /// <param name="forTitle">
        /// A belt is on the line. A ladder needs something hanging from it and an iron man match
        /// needs something worth an hour, so a title is half the reason for either.
        /// </param>
        public static FeudIntensity Demands(Stipulation stipulation, bool forTitle = false) => stipulation switch
        {
            Stipulation.Ladder or Stipulation.IronMan => forTitle ? FeudIntensity.Building : FeudIntensity.Hot,
            Stipulation.Submission or Stipulation.Tables => FeudIntensity.Building,
            Stipulation.NoDisqualification => FeudIntensity.Building,
            Stipulation.SteelCage          => FeudIntensity.Hot,
            Stipulation.LastManStanding    => FeudIntensity.Hot,
            Stipulation.IQuit              => FeudIntensity.Nuclear,
            _                              => FeudIntensity.None
        };

        /// <summary>The same thing as the level a player sees.</summary>
        public static int DemandsLevel(Stipulation stipulation, bool forTitle = false) =>
            Models.MatchPlan.Feud.LevelFor(Models.MatchPlan.Feud.HeatFor(Demands(stipulation, forTitle)));

        /// <summary>
        /// Whether the story earned this, from −1 (absurd) to +1 (earned).
        ///
        /// Reaching the rung is the whole of the credit — a feud hotter than the
        /// stipulation demands does not get paid twice, because the heat it built is
        /// already paying out through <see cref="Models.MatchPlan.Feud.StartingEnergyBonus"/>.
        /// What is graded here is only the gap on the wrong side of it.
        /// </summary>
        public static double Escalation(Stipulation stipulation, FeudIntensity reached, bool forTitle = false)
        {
            if (stipulation == Stipulation.None) return 0.0;

            int gap = (int)reached - (int)Demands(stipulation, forTitle);
            if (gap >= 0) return 1.0;

            return gap switch
            {
                -1 => -0.35,
                -2 => -0.70,
                _  => -1.00
            };
        }

        // ── How rare it has to be ────────────────────────────────────────────

        /// <summary>How long a stipulation takes to become special again. Doc 17 §4.1.</summary>
        public const int FreshAfterDays = 180;

        /// <summary>
        /// How much of this stipulation's value survives how recently the promotion last
        /// ran one, 0.15–1.
        ///
        /// Null means never used, which is worth full value. It floors above zero rather
        /// than at it because a cage match run last month is a tired idea, not a
        /// non-existent one — the crowd still knows what a cage is.
        /// </summary>
        public static double Scarcity(int? daysSinceLastUse) =>
            daysSinceLastUse is not { } days
                ? 1.0
                : Math.Clamp((double)days / FreshAfterDays, 0.15, 1.0);

        // ── What it is worth ─────────────────────────────────────────────────

        /// <summary>
        /// Most crowd energy this rung can put in the room, before proportion and scarcity.
        ///
        /// Scaled against the two stakes bonuses already in the engine — a title tops out
        /// at +14 (<see cref="Models.World.Title.StakesBonus"/>) and a nuclear feud at +18.
        /// A stipulation sits alongside those rather than above them: it is what the story
        /// escalated *into*, not a substitute for having a story.
        /// </summary>
        private static double TopBonus(Stipulation stipulation) => stipulation switch
        {
            Stipulation.NoDisqualification => 7.0,
            Stipulation.Submission         => 7.0,
            Stipulation.Tables             => 8.0,
            Stipulation.Ladder             => 12.0,
            Stipulation.IronMan            => 12.0,
            Stipulation.SteelCage          => 11.0,
            Stipulation.LastManStanding    => 12.0,
            Stipulation.IQuit              => 15.0,
            _                              => 0.0
        };

        /// <summary>
        /// What booking this stipulation, for this feud, this recently, puts in the room —
        /// in the same crowd-energy points a title and a feud already contribute.
        ///
        /// **Scarcity multiplies the reward and not the penalty**, and that asymmetry is
        /// the load-bearing line in this file. A cage match nobody earned is a bad booking
        /// whether or not the promotion has run one lately; letting a long gap soften it
        /// would mean the way to book an unearned cage is to wait, which is not a lesson
        /// about wrestling. Being overdue can make a good idea better. It cannot make a
        /// bad one good.
        /// </summary>
        public static double StakesBonus(Stipulation stipulation, FeudIntensity reached,
                                         int? daysSinceLastUse, bool forTitle = false)
        {
            if (stipulation == Stipulation.None) return 0.0;

            double earned = Escalation(stipulation, reached, forTitle);
            double top    = TopBonus(stipulation);

            return earned >= 0
                ? top * earned * Scarcity(daysSinceLastUse)
                : top * earned;
        }

        // ── What kind of match it is ─────────────────────────────────────────

        /// <summary>A fight. Submission and Iron Man are contests with a rule added.</summary>
        public static bool IsRough(Stipulation stipulation) =>
            stipulation is not (Stipulation.None or Stipulation.Submission or Stipulation.IronMan);

        /// <summary>The shortest match that still reads as an iron man match, in minutes.</summary>
        public const int IronManMinutes = 20;

        /// <summary>
        /// How much likelier anybody is to be hurt than under the rules. Doc 15 §3.1 has hardcore
        /// work at 1.5 to 2.5 times; ladders and tables are the top of that range here.
        /// </summary>
        public static double Danger(Stipulation stipulation) => stipulation switch
        {
            Stipulation.Ladder             => 1.9,
            Stipulation.Tables             => 1.6,
            Stipulation.LastManStanding    => 1.4,
            Stipulation.SteelCage          => 1.3,
            Stipulation.NoDisqualification => 1.2,
            Stipulation.IQuit              => 1.2,
            Stipulation.IronMan            => 1.1,
            _                              => 1.0
        };

        /// <summary>
        /// The falls in an iron man match, winner first. A fall about every seven minutes, always
        /// by one unless the winner was booked to run away with it.
        /// </summary>
        public static (int Won, int Lost) IronManScore(int minutes, bool oneSided)
        {
            int falls = Math.Max(3, minutes / 7);
            if (oneSided) return (falls - 1, 1);
            if (falls % 2 == 0) falls++;
            return (falls / 2 + 1, falls / 2);
        }

        /// <summary>
        /// What the announcers say when somebody nearly loses, under rules with no pinfall to
        /// count. Null where the ordinary words are right.
        /// </summary>
        public static string? NearlyLine(Stipulation stipulation, string on, string off, string? prize, int turn)
        {
            string[]? lines = stipulation switch
            {
                Stipulation.Ladder =>
                [
                    $"{on} climbs! Fingertips on {prize ?? "the prize"}... and {off} drags them back down!",
                    $"{on} is at the top of the ladder! {off} tips it over!",
                ],
                Stipulation.Tables =>
                [
                    $"{on} has {off} laid out on the table... and {off} rolls clear just in time!",
                    $"{on} goes to put {off} through it! {off} blocks! The table is still standing!",
                ],
                Stipulation.Submission =>
                [
                    $"{on} has it locked in! {off} is fading... and gets a foot on the ropes!",
                    $"{off} is going to tap! {off} has to tap! No, they power out of the hold!",
                ],
                Stipulation.LastManStanding =>
                [
                    $"{off} is down! Seven... eight... nine... {off} is up!",
                    $"The count reaches nine! {off} is on their feet, only just!",
                ],
                Stipulation.IQuit =>
                [
                    $"\"Do you quit?\" {off} says no!",
                    $"{on} holds the microphone to {off}'s face. {off} will not say it!",
                ],
                _ => null
            };
            return lines?[Math.Abs(turn) % lines.Length];
        }

        /// <summary>The same for how it ends. Null where the ordinary words are right.</summary>
        public static string? EndLine(Stipulation stipulation, BeatType finish, string winner, string loser, string move, string? prize)
        {
            bool helped = finish == BeatType.FinishInterference;
            return stipulation switch
            {
                Stipulation.Ladder => helped
                    ? $"Somebody has tipped {loser} off the ladder! {winner} climbs, and takes {prize ?? "the prize"} down!"
                    : $"{move}, and {loser} is not getting up! {winner} climbs the ladder and pulls down {prize ?? "the prize"}!",
                Stipulation.Tables => helped
                    ? $"{loser} never saw them coming! {winner} finishes the job, straight through the table!"
                    : $"{move}, through the table! {loser} is in the wreckage and {winner} wins!",
                Stipulation.LastManStanding => $"{move}! The referee counts... eight... nine... TEN! {loser} cannot stand! {winner} wins!",
                Stipulation.IQuit => $"{loser} has nothing left... \"I quit!\" They said it! {winner} wins!",
                Stipulation.IronMan => $"The last fall goes to {winner}, and time runs out on {loser}!",
                _ => null
            };
        }

        // ── Words for the player ─────────────────────────────────────────────

        /// <summary>"A Ladder match", "An Iron Man match": the rules as the subject of a sentence.</summary>
        public static string AMatch(Stipulation stipulation) =>
            $"{(stipulation is Stipulation.IQuit or Stipulation.IronMan ? "An" : "A")} {Label(stipulation)} match";

        public static string Label(Stipulation stipulation) => stipulation switch
        {
            Stipulation.NoDisqualification => "No Disqualification",
            Stipulation.SteelCage          => "Steel Cage",
            Stipulation.LastManStanding    => "Last Man Standing",
            Stipulation.IQuit              => "I Quit",
            Stipulation.Submission         => "Submission",
            Stipulation.Tables             => "Tables",
            Stipulation.Ladder             => "Ladder",
            Stipulation.IronMan            => "Iron Man",
            _                              => "Under the rules"
        };

        /// <summary>Doc 20 §6.2's "Says" column — what booking this announces.</summary>
        public static string Says(Stipulation stipulation) => stipulation switch
        {
            Stipulation.NoDisqualification => "Rules can't contain this.",
            Stipulation.SteelCage          => "Nobody escapes, nobody interferes.",
            Stipulation.LastManStanding    => "Only unconsciousness ends it.",
            Stipulation.IQuit              => "Submission of will, not just body.",
            Stipulation.Submission         => "Only a tap-out wins.",
            Stipulation.Tables             => "First through a table loses.",
            Stipulation.Ladder             => "Climb up and take the prize.",
            Stipulation.IronMan            => $"Most falls wins. One against one, at least {IronManMinutes} minutes.",
            _                              => ""
        };
    }
}
