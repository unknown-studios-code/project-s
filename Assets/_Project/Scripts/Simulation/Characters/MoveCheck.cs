namespace ProjectS.Simulation.Characters
{
    /// <summary>The result of checking one movement tick: allowed, or refused for a reason.</summary>
    public readonly struct MoveCheck
    {
        private MoveCheck(MoveRejectionReason reason)
        {
            Reason = reason;
        }

        /// <summary>Gets a check that allows the tick.</summary>
        public static MoveCheck Allowed => default;

        /// <summary>Gets why the tick was refused, or <see cref="MoveRejectionReason.None"/> when it is allowed.</summary>
        public MoveRejectionReason Reason { get; }

        /// <summary>Gets whether the tick may run as requested.</summary>
        public bool IsAllowed => Reason == MoveRejectionReason.None;

        /// <summary>Creates a check that refuses the tick.</summary>
        /// <param name="reason">Why the tick is refused. Not <see cref="MoveRejectionReason.None"/>.</param>
        /// <returns>A check whose <see cref="IsAllowed"/> is false.</returns>
        public static MoveCheck Rejected(MoveRejectionReason reason)
        {
            return new MoveCheck(reason);
        }
    }
}
