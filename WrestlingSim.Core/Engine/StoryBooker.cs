using WrestlingSim.Enums;
using WrestlingSim.Factories;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.World;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// How a booker tells a rivalry: which ones get time tonight, whether that is a match or a
    /// promo, and what kind of match it is. The rivals and the player's suggested card share it,
    /// and it reads the same rules the player does (<see cref="Rivalries"/>).
    /// </summary>
    public static partial class World
    {
        /// <summary>How many rivalries a show of this size moves on.</summary>
        private static int StoriesOn(ShowType type) => type switch
        {
            ShowType.PremiumEvent => 4,
            ShowType.Television   => 2,
            _                     => 1
        };

        /// <summary>The live rivalries whose people can all work tonight, the ones that need it most first.</summary>
        private static IEnumerable<Feud> Tellable(FeudBook feuds, IReadOnlyCollection<Wrestler> available, DateOnly today) =>
            feuds.All.Where(f => !f.IsMultiParty && !f.Concluded && f.Level >= 1
                                 && f.Participants.All(available.Contains)
                                 && f.Camps.Select(c => c[0].Division).Distinct().Count() == 1)
                .OrderByDescending(f => f.FansWant != FanDemand.None ? f.Level + 1 : f.Level)
                .ThenByDescending(f => f.Heat).ThenBy(f => f.SideAName, StringComparer.Ordinal);

        /// <summary>Whether tonight calls for the match, or for something that makes people want it.</summary>
        private static bool WantsTheMatch(Feud feud, ShowType type, DateOnly today)
        {
            if (type == ShowType.PremiumEvent) return true;
            if (type == ShowType.HouseShow) return feud.Familiarity(today) >= BookingSuggestions.StaleBelow;
            if (feud.Familiarity(today) < 0.85) return false;       // they have just had one
            return feud.FansWant switch
            {
                FanDemand.Answer                                             => false,
                FanDemand.FirstMatch or FanDemand.Rematch or FanDemand.Revenge => true,
                FanDemand.TitleShot or FanDemand.GimmickMatch or FanDemand.FinalMatch => false,   // kept for the big show
                _ => feud.RunAngles > feud.RunMatches * 2
            };
        }

        /// <summary>The promo or angle that suits what it is about and has not just been done.</summary>
        private static ICardItem Angle(Feud feud)
        {
            Wrestler a = feud.Camps[0][0], b = feud.Camps[1][0];
            // Whoever is behind does the attacking: that is the revenge fans are owed.
            var (hits, hit) = feud.Behind?.Contains(a) == true ? (a, b)
                            : feud.Behind is not null ? (b, a)
                            : b.Gimmick?.NaturalAlignment == Alignment.Heel ? (b, a) : (a, b);

            (RivalryBeat Kind, Func<ICardItem> Make)[] ways =
            [
                (RivalryBeat.FaceOff, () => SegmentFactory.CreateConfrontation(a, b, "", "")),
                (RivalryBeat.Attack,  () => SegmentFactory.CreatePostMatchBeatdown(hit, [hits])),
                (RivalryBeat.Signing, () => SegmentFactory.CreateContractSigning(a, b, endsInBrawl: feud.Theme != RivalryTheme.Respect)),
            ];
            return ways.OrderByDescending(w => Rivalries.Fit(feud.Theme, w.Kind) * Rivalries.Repeated(feud.Recent, w.Kind)
                                               * (feud.FansWant == FanDemand.Answer && Rivalries.IsTalk(w.Kind) ? 1.5 : 1))
                       .First().Make();
        }

        /// <summary>
        /// What a match between two rivals should be, once it is on the card: its story attached,
        /// the rules it has earned if they are still rare, and whether it is the end.
        /// </summary>
        private static void Dress(BookedMatch match, FeudBook feuds, StipulationBook used, ShowType type, DateOnly today)
        {
            var plan = match.Plan;
            if (plan.Sides.Count != 2 || feuds.Find(plan.SideA.Members, plan.SideB.Members) is not { Level: > 0 } feud) return;
            plan.Feuds.Add(feud);

            // A story is ended on the big night, when fans ask for it or before it goes stale.
            bool big = type == ShowType.PremiumEvent;
            plan.IsBlowOff = big && feud.Level >= 5 && (feud.FansWant == FanDemand.FinalMatch || feud.Freshness < 45)
                          || feud.Level >= 3 && feud.Freshness < 20;

            if (big && (plan.IsBlowOff && feud.Level >= 5 || feud.FansWant == FanDemand.GimmickMatch))
            {
                var rules = Rivalries.RulesFor(feud, plan.TitleAtStake is not null)
                    .FirstOrDefault(r => used.FreshnessOf(r, today) >= 0.5);
                plan.Stipulation = rules;
            }
            plan.Handshake = plan.IsBlowOff && feud.Theme == RivalryTheme.Respect;
        }

        /// <summary>
        /// Who a rivalry wants to win, where it has an opinion: whoever fans want revenge for, as
        /// long as they are near enough in standing for it to be believed.
        /// </summary>
        private static int? OwedTheWin(RivalPromotion rival, BookedMatch match)
        {
            if (match.Plan.TitleAtStake is not null || match.Plan.Feud is not { FansWant: FanDemand.Revenge, Behind: { } behind }) return null;
            int side = match.Plan.Sides.FindIndex(s => s.Members.Any(behind.Contains));
            if (side < 0) return null;
            double Worth(int i) => match.Plan.Sides[i].Members.Max(w => BookingValue(rival, w));
            return Worth(1 - side) - Worth(side) < 25 ? side : null;
        }
    }
}
