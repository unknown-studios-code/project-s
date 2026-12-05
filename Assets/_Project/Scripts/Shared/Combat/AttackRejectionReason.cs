namespace ProjectS.Shared.Combat
{
    /// <summary>Why the server refused an attack request. Sent to the owner and written to the server log.</summary>
    public enum AttackRejectionReason
    {
        /// <summary>The request was not refused: the attack started.</summary>
        None = 0,

        /// <summary>The sender does not own the character the request acts for.</summary>
        NotOwner = 1,

        /// <summary>The character is dead, or no longer in the arena.</summary>
        Dead = 2,

        /// <summary>The character's combat state refuses attack input, such as during another attack.</summary>
        WrongState = 3,

        /// <summary>The character's last attack started less than the cooldown ago.</summary>
        OnCooldown = 4,

        /// <summary>The character sent more attack requests in the last second than the server accepts.</summary>
        OverRate = 5,

        /// <summary>The request's view tick is ahead of the server's tick.</summary>
        TickInFuture = 6,

        /// <summary>The request's view tick is older than the server's rewind window.</summary>
        StaleTick = 7,
    }
}
