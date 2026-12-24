namespace ProjectS.Client.Bots
{
    /// <summary>The one action a bot's decision starts besides moving, if any.</summary>
    internal enum BotAction
    {
        /// <summary>The bot only moves.</summary>
        None = 0,

        /// <summary>The bot presses Attack.</summary>
        Attack = 1,

        /// <summary>The bot presses Dodge.</summary>
        Dodge = 2,

        /// <summary>The bot presses Jump.</summary>
        Jump = 3,
    }
}
