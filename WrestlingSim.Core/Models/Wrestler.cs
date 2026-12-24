using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WrestlingSim.Enums;
using WrestlingSim.Models.Person;

namespace WrestlingSim.Models
{
    public class Wrestler
    {
        /// <summary>
        /// Stable identity for saves. Derived from RealName unless the roster data sets
        /// one explicitly, because RealName is already what FeudBook keys on and is the
        /// only field guaranteed not to change with a gimmick swap.
        ///
        /// A save stores wrestler state against this, so it must stay stable across
        /// roster edits — rename someone in Wrestlers.json and existing saves lose them.
        /// </summary>
        public string Id
        {
            get => _id ??= SlugOf(RealName);
            set => _id = string.IsNullOrWhiteSpace(value) ? null : value;
        }
        private string? _id;

        public string RingName => Gimmick?.Name;
        public string RealName { get; set; }

        /// <summary>
        /// Made by <see cref="Engine.WrestlerGenerator"/> rather than taken from a database.
        /// Real people are never altered or invented as real people; generated people are
        /// marked as generated (living-world plan, Part 1). A save carries them whole, because
        /// no database holds them.
        /// </summary>
        public bool IsGenerated { get; set; }

        /// <summary>Where they work from. Null means anywhere — see <see cref="Enums.Region"/>.</summary>
        public Region? Region { get; set; }

        /// <summary>
        /// Where they are going and how quickly (<see cref="Engine.Growth"/>). Null until a
        /// career starts them; an exhibition's wrestlers have none and never change.
        /// </summary>
        public Development? Development { get; set; }

        /// <summary>
        /// Retired (Part 3): kept in the world as a name, so records and title histories still
        /// read, but nobody books, signs or develops them.
        /// </summary>
        public DateOnly? RetiredOn { get; set; }
        public bool IsRetired => RetiredOn is not null;

        /// <summary>
        /// Working big shows only, the stage many careers pass through before retirement
        /// (decided 14 Nov). Null for a full-timer.
        /// </summary>
        public DateOnly? PartTimeSince { get; set; }

        /// <summary>
        /// How often they have been winning lately, 0–1 — a running average of results, a half-life
        /// of about three matches. With <see cref="Warmth"/>, what tells the audience it is being
        /// managed (Part 5's rejection of a push).
        /// </summary>
        public double Favoured { get; set; } = 0.5;

        /// <summary>
        /// How the crowd has been taking them lately, against the rest of the cards they were on:
        /// a running average of their items' scores less the night's, in points. Zero is ordinary.
        /// </summary>
        public double Warmth { get; set; }

        /// <summary>When the audience turned on the way they are being presented, or null if it has not.</summary>
        public DateOnly? RejectedSince { get; set; }
        public bool IsPartTime => PartTimeSince is not null;
        public List<Gimmick> PreviousGimmicks { get; set; }

        /// <summary>
        /// 0–100. The accumulated audience relationship — how much this audience cares
        /// about this person. A **stock**: slow to build, slow to lose.
        ///
        /// Distinct from <see cref="Momentum"/>, which is the flow. Someone can be very
        /// over and cold (a beloved veteran nobody is currently excited about) or barely
        /// over and red hot (a new signing generating buzz with no depth behind it).
        /// See docs/wrestling-reference/17-heat-and-getting-over.md §1.1.
        ///
        /// Continuous rather than whole: a single result often moves standing by a
        /// fraction of a point, and rounding each one to an integer would discard every
        /// small change instead of letting them accumulate.
        /// </summary>
        public double Overness { get; set; }

        /// <summary>
        /// −100…+100, centred on 0. Which way this person is currently trending. A
        /// **flow**: fast to gain, fast to lose, and it decays toward zero when nothing
        /// is happening to them.
        ///
        /// Positive means rising — reactions growing week over week. Negative means
        /// cooling. It is what makes "getting hot" and "going cold" expressible at all.
        /// </summary>
        public double Momentum { get; set; }

        /// <summary>
        /// The last show this person appeared on, in world time. Absence with no story is
        /// how a mid-carder quietly cools (doc 17 §3.9), so the clock needs to know.
        /// Null means they have not worked yet this career.
        /// </summary>
        public DateOnly? LastAppearance { get; set; }

        /// <summary>
        /// The year they were born, or null if the roster does not say.
        ///
        /// **A year, not a date, on purpose.** These are real performers, and the engine
        /// reads age in whole years for <see cref="Engine.AgeCurve"/> — so a precise
        /// birthday would add nothing the curves can use while inviting a specific claim
        /// about a real person that the roster data cannot support. A year is the precision
        /// actually available and the precision actually needed.
        ///
        /// Nullable because not every entry on the shipped roster has one. A wrestler with
        /// no birth year ages not at all: every drift in <see cref="Engine.AgeCurve"/>
        /// returns 1.000 for them, which is exactly how the game behaved before ages
        /// existed. Missing data degrades to the old behaviour rather than to a guess.
        /// </summary>
        public int? BornIn { get; set; }

        /// <summary>
        /// The year of their first match, or null if the roster does not say.
        ///
        /// Separate from <see cref="BornIn"/> because the reference says they drive
        /// different things. Doc 15 §4.1: drawing power "is a function of accumulated
        /// audience relationship, which takes a decade to build" — so the crowd's
        /// attachment runs off tenure while the body runs off age, and a 38-year-old who
        /// debuted at 34 is not the same proposition as a 38-year-old who debuted at 20.
        /// </summary>
        public int? DebutedIn { get; set; }

        /// <summary>Their age on a given date, or null if <see cref="BornIn"/> is unset.</summary>
        public int? AgeOn(DateOnly on) => BornIn is { } born ? on.Year - born : null;

        /// <summary>
        /// Experience, 0–100, from years in the ring; null if the roster does not say. Not ability:
        /// a gifted newcomer can have five stars and no experience at all.
        /// </summary>
        public int? ExperienceOn(DateOnly on) =>
            TenureOn(on) is { } years ? Engine.Traits.ExperienceFrom(years) : null;

        /// <summary>Years since their debut on a given date, or null if unset.</summary>
        public int? TenureOn(DateOnly on) => DebutedIn is { } debut ? Math.Max(0, on.Year - debut) : null;

        /// <summary>
        /// How worked-out they are, 0 (fresh) to 100 (cooked).
        ///
        /// Charged by matches and paid back by days off — see
        /// <see cref="Engine.RingCondition"/>. Pulls against <see cref="Sharpness"/>, which
        /// moves the other way on the same input, so resting somebody is always a trade
        /// rather than a free repair.
        /// </summary>
        public double Fatigue { get; set; }

        /// <summary>
        /// How ring-ready they are, 0 (rusty) to 100 (razor). Starts sharp.
        ///
        /// Bought with live matches and lost to time away, at a rate that differs by
        /// wrestler: somebody with the psychology to keep themselves ready stops falling
        /// well short of useless, while a wrestler whose game is speed and timing needs the
        /// reps week in and week out.
        /// </summary>
        public double Sharpness { get; set; } = 100;

        /// <summary>
        /// Out working the towns until this date, or null for somebody who is not on the road.
        ///
        /// A standing instruction rather than a booking. A promotion does not decide week by week
        /// who tours; it puts people out for a stretch and brings them back, and the loop
        /// builder reads this so a booker who has said "these eight are touring this month"
        /// is not asked again every Saturday.
        ///
        /// It does not book anybody by itself. The run of towns is still confirmed on the
        /// date, and taking somebody off that run does not bring them home — one is what you
        /// intend and the other is what happened, and a game that conflated them would make
        /// dropping somebody from one night cancel the tour.
        /// </summary>
        public DateOnly? TouringUntil { get; set; }

        /// <summary>Whether they are out on the road on a given date.</summary>
        public bool IsTouring(DateOnly on) => TouringUntil is { } until && on <= until;

        /// <summary>
        /// They lost a loser-leaves match and are gone until this date. Still set after it, until
        /// they are next seen, which is how their return is recognised.
        /// </summary>
        public DateOnly? AwayUntil { get; set; }

        /// <summary>Whether they are gone on a given date, having lost the right to be there.</summary>
        public bool IsAway(DateOnly on) => AwayUntil is { } until && on < until;

        /// <summary>Hurt or sent away: either way, not somebody who can be booked that day.</summary>
        public bool CannotWork(DateOnly on) => IsInjured(on) || IsAway(on);

        /// <summary>
        /// What is currently keeping them out, or null if they are fit.
        ///
        /// Stays set after it clears rather than being nulled, so the roster sheet can say
        /// what somebody is coming back from — <see cref="IsInjured"/> reads the date.
        /// </summary>
        public Person.Injury? Injury { get; set; }

        /// <summary>
        /// Everything they have ever done to themselves. Permanent and compounding, which
        /// doc 15's sim implications call "the most important detail": a performer with a
        /// prior neck injury should be permanently more fragile.
        /// </summary>
        public List<Person.Injury> InjuryHistory { get; set; } = new();

        /// <summary>Whether they are unavailable on a given day.</summary>
        public bool IsInjured(DateOnly today) => Injury?.KeepsOut(today) == true;
        public RingSkills RingSkills { get; set; }
        public PhysicalAttributes Physical { get; set; } = new();
        public MentalAttributes Mental { get; set; } = new();
        public Gimmick Gimmick { get; set; }
        public double Charisma { get; set; }

        /// <summary>
        /// How much more (or less) they hold a crowd while wrestling than their charisma says, in
        /// stars. Charisma is one number for several things: somebody can be a poor talker the
        /// crowd cannot look away from in the ring, or a great talker it goes quiet for. Zero for
        /// most people. Kept as a difference so it moves with them as they grow.
        /// </summary>
        public double PresenceEdge { get; set; }

        /// <summary>0–5: holding a crowd while wrestling. What the match reads instead of charisma.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public double RingPresence => Math.Clamp(Charisma + PresenceEdge, 0, 5);

        /// <summary>What makes them play like themselves. What each does is in <see cref="Engine.Traits"/>.</summary>
        public List<Trait> Traits { get; set; } = new();

        public bool Has(Trait trait) => Traits.Contains(trait);

        /// <summary>
        /// How they talk, by form, staging and register (docs/gimmick-plan.md Part 3). Null for
        /// anybody not yet judged, who reads as <see cref="Engine.Promos.Derived"/> — their
        /// charisma, in their gimmick's natural note.
        /// </summary>
        public Models.Person.PromoSkills? Promo { get; set; }

        // ── Turns (docs/gimmick-plan.md Part 5) ──────────────────────────────

        /// <summary>When they last turned, for how often is too often (doc 19 §5.4).</summary>
        public DateOnly? LastTurned { get; set; }

        /// <summary>How many times they have turned in this world.</summary>
        public int Turns { get; set; }

        /// <summary>
        /// How much the crowd senses a turn coming, 0–1, built by teases — a face cheating to
        /// win, a heel refusing help. Fades if nothing comes of it (Engine.Turns).
        /// </summary>
        public double TurnAnticipation { get; set; }

        /// <summary>Which way the teases have been pointing.</summary>
        public Alignment? TeasedToward { get; set; }

        /// <summary>When the current run of teases began.</summary>
        public DateOnly? TeaseSince { get; set; }
        public List<Move> Moveset { get; set; }
        public List<Signature> Signature { get; set; }
        public WrestlingStyle Style { get; set; }
        public Division Division { get; set; } = Division.Womens;

        /// <summary>
        /// How over this person reads *right now*: the stock, pushed around by the flow.
        ///
        /// Momentum is deliberately worth much less than Overness — being hot lets you
        /// punch above your weight for a while, it does not make you a main eventer. This
        /// is what the crowd actually responds to, so it is what the engine reads.
        /// </summary>
        public double EffectiveOverness =>
            Math.Clamp(Overness + Momentum * MomentumWeight, 0, 100);

        /// <summary>How far momentum can carry someone past their standing, either way.</summary>
        public const double MomentumWeight = 0.15;

        /// <summary>
        /// Where this wrestler sits on a card, derived from how over they are. Purely a
        /// presentation aid — the engine reads the underlying attributes, not this.
        /// </summary>
        /// <summary>Overness rounded for display.</summary>
        public int OvernessDisplay => (int)Math.Round(Overness);

        public CardPosition CardPosition => (int)Math.Round(EffectiveOverness) switch
        {
            >= 88 => CardPosition.MainEvent,
            >= 74 => CardPosition.UpperCard,
            >= 56 => CardPosition.Midcard,
            >= 36 => CardPosition.LowerCard,
            _     => CardPosition.Enhancement
        };

        public double BaseMatchScore => RingSkills.GetStandardScore(Style);
        public double TechnicalMatchScore => RingSkills.GetTechnicalScore();


        public Wrestler(string realName, Gimmick gimmick, double overness, RingSkills ringSkills, double charisma, WrestlingStyle style)
        {
            RealName = realName;
            Gimmick = gimmick;
            PreviousGimmicks = new List<Gimmick>();
            Overness = overness;
            RingSkills = ringSkills ?? new RingSkills();
            Charisma = charisma;
            Moveset = new List<Move>();
            Signature = new List<Signature>();
            Style = style;
            Physical = new PhysicalAttributes();
            Mental = new MentalAttributes();
        }

        public void AssignGimmick(Gimmick gimmick)
        {
            Gimmick = gimmick;
        }
            
        public void AddMove(Move move)
        {
            Moveset.Add(move);
        }

        public void RemoveMove(Move move)
        { 
            Moveset.Remove(move);
        }

        public void AddSignature(Signature signature)
        {
            Signature.Add(signature);
        }

        public void RemoveSignature(Signature signature)
        {
            Signature.Remove(signature);
        }

        /// <summary>Lower-case, punctuation-free form of a name, for use as a stable key.</summary>
        internal static string SlugOf(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "unknown";

            var chars = name.Trim().ToLowerInvariant()
                .Select(c => char.IsLetterOrDigit(c) ? c : '-');

            // Collapse runs of separators so "J. J.  Smith" and "J-J-Smith" agree.
            var slug = new string(chars.ToArray());
            while (slug.Contains("--")) slug = slug.Replace("--", "-");
            return slug.Trim('-');
        }

        public void ChangeName(string name)
        {
            Gimmick.ChangeName(name);
        }

        /// <summary>
        /// A new character. The one they had goes into <see cref="PreviousGimmicks"/>, so their
        /// old names stay theirs. (This used to add the *new* gimmick to the history and never
        /// make it the current one.)
        /// </summary>
        public void ChangeGimmick(Gimmick gimmick)
        {
            ArgumentNullException.ThrowIfNull(gimmick);
            PreviousGimmicks ??= new List<Gimmick>();
            if (Gimmick != null) PreviousGimmicks.Add(Gimmick);
            Gimmick = gimmick;
        }

        public List<string> PreviousNames()
        {
            var names = new List<string>();

            if (PreviousGimmicks != null)
            {
                names.AddRange(
                    PreviousGimmicks
                        .Where(g => g != null)
                        .SelectMany(g => new[] { g.Name }.Concat(g.PreviousNames ?? Enumerable.Empty<string>()))
                );
            }

            if (Gimmick != null)
            {
                names.Add(Gimmick.Name);
                if (Gimmick.PreviousNames != null)
                    names.AddRange(Gimmick.PreviousNames);
            }

            return names;
        }

    }
}
