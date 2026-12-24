using WrestlingSim.Enums;
using WrestlingSim.Models.MatchPlan;

namespace WrestlingSim.Engine
{
    /// <summary>How well one kind of match suits the people in it, in points, and why. The bookers
    /// who run themselves read the points; a player is only ever shown the why.</summary>
    public sealed record StructureFit(MatchStory Story, double Points, string Why);

    /// <summary>
    /// Which kind of match two people should have. Read from the functions the engine scores with
    /// (<see cref="MatchExpectation.Reward"/> and <see cref="Traits.Night"/>), so a
    /// booker reading it is reading what the match will be scored on.
    /// </summary>
    public static class MatchFit
    {
        public static StructureFit Of(Traits.Setting s, Feud? feud, MatchStory story)
        {
            var told = s with { Story = story };
            var wanted = MatchExpectation.Of(s.Sides, feud, s.Stipulation, s.ForTitle);
            double promise = MatchExpectation.Reward(wanted, story, MatchExpectation.CanCarryIt(s.Sides));
            var notes = Traits.Night(told);

            // Only what this kind of match changes. A trait that would do the same whatever they did
            // is no reason to pick one over another, and counting it gave a good pair five stars for
            // everything.
            var bare = s with { Story = null };
            var always = Traits.Night(bare);
            double traits = Traits.Total(told, notes) - Traits.Total(bare, always);
            var plain = always.Select(n => (n.Wrestler, n.Text)).ToHashSet();
            var loudest = notes.Where(n => !plain.Contains((n.Wrestler, n.Text)))
                .OrderByDescending(n => Math.Abs(n.Points)).Select(n => (Traits.Note?)n).FirstOrDefault();

            string why = loudest is { } t && Math.Abs(t.Points) >= Math.Abs(promise) ? t.Text + "."
                       : promise >= 1 ? "It is what the crowd came for."
                       : promise <= -1 ? "It is not what the crowd came for."
                       : "Nothing for it or against it.";
            return new StructureFit(story, promise + traits, why);
        }

        /// <summary>Every kind of match, best first.</summary>
        public static IReadOnlyList<StructureFit> All(Traits.Setting s, Feud? feud) =>
            Enum.GetValues<MatchStory>().Select(story => Of(s, feud, story))
                .OrderByDescending(f => f.Points).ThenBy(f => f.Story).ToList();

        /// <summary>
        /// The best one to book without being asked. Not a showcase: that is a decision about who
        /// is being built, never about what suits the pair.
        /// </summary>
        public static StructureFit Best(Traits.Setting s, Feud? feud) =>
            All(s, feud).First(f => f.Story != MatchStory.Showcase);
    }
}
