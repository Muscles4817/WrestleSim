using System.Text.Json.Serialization;

namespace WrestlingSim.Enums
{
    /// <summary>
    /// What makes a wrestler play like themselves. What each does is in
    /// <see cref="Engine.Traits"/>: its name, the line the player reads, its opposite, and every
    /// effect. Nobody holds both halves of a pair, and there is no limit on how many they hold.
    ///
    /// Saved by name in the roster and in generated wrestlers, so a member can be reworded in
    /// <see cref="Engine.Traits"/> freely but not renamed here.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum Trait
    {
        // ── Pairs ────────────────────────────────────────────────────────────
        BigMatchPlayer, StageFright,
        Workhorse, PhonesItIn,
        RingGeneral, NeedsAGuide,
        PlaysTheCrowd, CrowdKiller,
        MasterSeller, NoSeller,
        SafeHands, Reckless,
        Fearless, PlaysItSafe,
        HitsForReal, PullsPunches,
        HardAsNails, Delicate,
        TagTeamExpert, LoneWolf,
        GimmickMatchStar, OldSchool,
        Natural, SlowBurn,
        IronBody, InjuryProne,
        FineWine, BurnsOutFast,
        Storyteller, OffScript,
        Chameleon, OneNote,
        Evergreen, YesterdaysNews,
        StarLook, Forgettable,
        ConsummatePro, NeedsMotivating,
        LockerRoomLeader, Troublemaker,
        Loyal, HiredGun,
        Easygoing, HighMaintenance,
        StarMaker, Politician,

        // ── One at most ──────────────────────────────────────────────────────
        NaturalFace, NaturalHeel, NaturalTweener,

        // ── Any mix, or Humourless ───────────────────────────────────────────
        FunnyTalker, PhysicalComedian, FunnyInCharacter, Humourless,

        // ── No opposite ──────────────────────────────────────────────────────
        Aura, Imposing, FreakAthlete, KillerFinish, OneOfAKind,

        // ── From their stars in a style, never assigned: four stars, then five ─
        CrowdPopper, ShowStealer,
        Unstoppable, GiantSlayer,
        FightsAnywhere, WarMachine,
        KnockoutPower, StrikeClinic,
        GroundsAnyone, SuplexMachine,
        LimbTargeter, SubmissionMaster
    }
}
