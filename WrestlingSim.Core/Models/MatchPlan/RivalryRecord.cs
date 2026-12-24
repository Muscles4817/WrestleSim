using WrestlingSim.Enums;

namespace WrestlingSim.Models.MatchPlan
{
    /// <summary>Something worth remembering from a rivalry.</summary>
    public sealed record RivalryMoment(DateOnly? Date, string Text, bool Major = false);

    /// <summary>
    /// A finished rivalry, as the record book keeps it. Names are stored as text because the
    /// record is what the crowd saw: a later change of ring name does not rewrite it.
    /// </summary>
    public sealed class RivalryRecord
    {
        public List<string> Names { get; set; } = new();
        public RivalryTheme Theme { get; set; }

        /// <summary>1–10, the highest it reached.</summary>
        public int PeakLevel { get; set; }

        public DateOnly? Started { get; set; }
        public DateOnly? Ended { get; set; }
        public RivalryEnding Ending { get; set; }

        /// <summary>Who won the final match, when there was one.</summary>
        public string? Winner { get; set; }

        /// <summary>The show the final match was on, when it had a name.</summary>
        public string? FinalShow { get; set; }

        /// <summary>The final match, out of five stars.</summary>
        public double? FinalStars { get; set; }

        /// <summary>The best match of the rivalry, out of five stars. 0 when they never had one.</summary>
        public double BestStars { get; set; }

        public int Matches { get; set; }
        public List<RivalryMoment> Moments { get; set; } = new();
    }
}
