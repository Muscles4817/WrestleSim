using System.Runtime.CompilerServices;
using WrestlingSim.Engine;
using WrestlingSim.Models;
using WrestlingSim.Models.MatchPlan;
using WrestlingSim.Models.World;

namespace WrestlingSim.Web.Services;

/// <summary>
/// What a booked match is likely to be worth, before the show runs.
///
/// Not a second opinion on the engine: it *is* the engine, run a handful of times on fixed
/// seeds and averaged. <see cref="MatchEngine.Execute"/> reports and never applies — nobody is
/// hurt, tired or beaten by it — so asking costs nothing but the time.
///
/// What it cannot know is what the night does around the match: a crowd worn out by what went
/// on before it. The stars themselves do not read that, so the figure is the match's own.
/// </summary>
public sealed record MatchOutlook(double Stars, IReadOnlyList<string> Helps, IReadOnlyList<string> Hurts)
{
    /// <summary>Beat rerolls move a rating by about 0.06 of a star, so a few runs are plenty.</summary>
    private const int Runs = 3;

    private static readonly ConditionalWeakTable<MatchPlan, Holder> Known = new();

    private sealed class Holder { public string Key = ""; public MatchOutlook? Value; }

    /// <summary>Null until the match is cast and written: there is nothing to run.</summary>
    public static MatchOutlook? For(BookedMatch match, Career career, ScheduledShow show)
    {
        var plan = match.Plan;
        if (!match.IsComplete || plan.Validate().Any()) return null;

        // Everything a change on the card can move. The screen redraws on every keystroke in the
        // roster search, so the answer is kept until one of these is different.
        var feud = career.FeudBook.Find(plan.SideA.Members, plan.SideB.Members);
        string key = string.Join('|',
            string.Join(',', plan.Beats.Select(b => $"{b.Type}{b.Intensity}{b.Duration}")),
            string.Join('/', plan.Sides.Select(s => string.Join(',', s.Members.Select(w => $"{w.Id}:{w.Fatigue:0}:{w.EffectiveOverness:0}")))),
            plan.Brief?.WinningSide, plan.Brief?.Story, plan.Brief?.Finish, plan.Stipulation, plan.TitleAtStake?.Id,
            plan.IsBlowOff, plan.Handshake, feud?.Heat, feud?.Freshness, show.Date, show.Type);

        var holder = Known.GetOrCreateValue(plan);
        if (holder.Key == key) return holder.Value;
        holder.Key = key;
        return holder.Value = Read(plan, feud, career, show);
    }

    private static MatchOutlook Read(MatchPlan plan, Feud? feud, Career career, ScheduledShow show)
    {
        double familiarity = Traits.Familiarity(plan.AllParticipants, feud?.Familiarity(show.Date) ?? 1.0);
        int? since = career.Stipulations.DaysSince(plan.Stipulation, show.Date);

        double stars = Enumerable.Range(1, Runs)
            .Average(seed => new MatchEngine(seed)
                .Execute(plan, familiarity, since, career.Promotion.Tier, show.Date, show.Type).StarRating);

        var helps = new List<string>();
        var hurts = new List<string>();

        if (feud is { Level: > 0 }) helps.Add($"A level {feud.Level} rivalry behind it.");
        if (familiarity < 0.8) hurts.Add("Fans have seen this match-up a lot lately.");
        if (StipulationRules.Escalation(plan.Stipulation, feud?.Intensity ?? Enums.FeudIntensity.None) < 0)
            hurts.Add("Those rules need a bigger rivalry than this.");

        var traits = BriefCritique.TraitsFor(Traits.SettingOf(plan, show.Type, show.Date));
        helps.AddRange(traits.Helps);
        hurts.AddRange(traits.Hurts.Select(n => n.Text));

        if (plan.Brief is { } brief)
        {
            var promised = MatchExpectation.Of(plan.Sides, feud, plan.Stipulation, plan.TitleAtStake is not null);
            hurts.AddRange(BriefCritique.Of(brief, plan.Beats, plan.Sides, promised)
                .Where(n => n.Weight >= NoteWeight.Warning).Select(n => n.Text));
        }

        return new(stars, helps.Distinct().Take(3).ToList(), hurts.Distinct().Take(3).ToList());
    }
}
