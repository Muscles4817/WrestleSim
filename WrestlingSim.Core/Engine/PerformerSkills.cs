using WrestlingSim.Enums;
using WrestlingSim.Models;

namespace WrestlingSim.Engine
{
    /// <summary>
    /// The four skills the player sees, 0–5, shown as half stars (<see cref="Traits.HalfStars"/>).
    ///
    /// Read from the finer ratings underneath rather than stored beside them, so a screen can
    /// never disagree with what the match or the promo used.
    /// </summary>
    public static class PerformerSkills
    {
        /// <summary>How good their wrestling is, weighted to the styles they actually use.</summary>
        public static double Ring(Wrestler w) => Math.Clamp(w.BaseMatchScore, 0, 5);

        /// <summary>Holding a crowd while wrestling.</summary>
        public static double Presence(Wrestler w) => w.RingPresence;

        /// <summary>Holding a microphone: reading a script and speaking off the cuff.</summary>
        public static double Talking(Wrestler w)
        {
            var p = Promos.SkillsOf(w);
            return Math.Clamp((p.Delivery + p.Improvisation) / 40.0, 0, 5);
        }

        /// <summary>Playing a part: set pieces, and anything physical in a promo.</summary>
        public static double Acting(Wrestler w)
        {
            var p = Promos.SkillsOf(w);
            return Math.Clamp((p.SetPiece + p.Physicality) / 40.0, 0, 5);
        }

        /// <summary>What they wrestle as: one style, or the two strongest when they have four stars in both.</summary>
        public static string StyleWords(Wrestler w)
        {
            var strong = Traits.StrongStyles(w);
            return strong.Count >= 2 ? $"{Name(strong[0])} and {Name(strong[1])} hybrid" : Name(w.Style);
        }

        private static string Name(WrestlingStyle style) => style switch
        {
            WrestlingStyle.HighFlyer => "high flyer",
            WrestlingStyle.Technical => "technician",
            WrestlingStyle.Null      => "all-rounder",
            _                        => style.ToString().ToLowerInvariant()
        };

        public static IReadOnlyList<(string Label, double Stars, string What)> All(Wrestler w) =>
        [
            ("Ring skill",    Ring(w),     "how good the wrestling is"),
            ("Ring presence", Presence(w), "holding a crowd while wrestling"),
            ("Talking",       Talking(w),  "on the microphone"),
            ("Acting",        Acting(w),   "set pieces and physical scenes"),
        ];
    }
}
