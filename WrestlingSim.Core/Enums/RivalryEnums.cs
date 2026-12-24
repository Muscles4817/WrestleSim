namespace WrestlingSim.Enums
{
    /// <summary>What a rivalry is about. It decides which developments feed it (docs/rivalries.md).</summary>
    public enum RivalryTheme { Grudge, Title, Respect, Betrayal, PowerStruggle }

    /// <summary>What the crowd is asking for next. Asked from <see cref="Engine.Rivalries.DemandLevel"/> up.</summary>
    public enum FanDemand { None, FirstMatch, Rematch, Answer, Revenge, TitleShot, GimmickMatch, FinalMatch }

    /// <summary>One thing that can happen in a rivalry. Repeating the same one adds less each time.</summary>
    public enum RivalryBeat
    {
        /// <summary>They were near each other without it being about them, such as opposite corners of a tag match.</summary>
        Shared,
        Match, TitleMatch, GimmickMatch,
        Talk, FaceOff, Signing, Celebration, Authority,
        Attack, RunIn, NumbersGame, Return, Betrayal
    }

    /// <summary>How a rivalry finished.</summary>
    public enum RivalryEnding
    {
        /// <summary>A clean win in the final match.</summary>
        CleanWin,
        /// <summary>The final match was won by a roll-up. It counts, and it stings.</summary>
        StolenWin,
        /// <summary>A clean final match, and a handshake after it.</summary>
        Handshake,
        /// <summary>The final match was for the right to stay, and the loser is gone for a while.</summary>
        LoserLeaves,
        /// <summary>The booker dropped it.</summary>
        LetGo,
        /// <summary>Nobody told it any more.</summary>
        Faded,
        /// <summary>A draft put them on different brands.</summary>
        SplitUp
    }
}
