namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// Where one character stands in its combat actions: the state it is in, the tick that state began and the tick
    /// its last attack started. <see cref="AttackRules.AdvanceTo"/> moves it forward through the states as ticks pass.
    /// The default value is a character that is idle and has never attacked.
    /// </summary>
    public readonly struct CombatTimeline
    {
        /// <summary>Initializes a new instance of the <see cref="CombatTimeline"/> struct for a character that has attacked.</summary>
        /// <param name="state">The state the character is in.</param>
        /// <param name="stateStartTick">The tick that state began.</param>
        /// <param name="lastAttackStartTick">The tick the character's last attack started, which the cooldown counts from.</param>
        public CombatTimeline(CombatActionState state, uint stateStartTick, uint lastAttackStartTick)
        {
            State = state;
            StateStartTick = stateStartTick;
            LastAttackStartTick = lastAttackStartTick;
            HasAttacked = true;
        }

        /// <summary>Gets the state the character is in.</summary>
        public CombatActionState State { get; }

        /// <summary>Gets the tick <see cref="State"/> began.</summary>
        public uint StateStartTick { get; }

        /// <summary>Gets the tick the last attack started. Meaningful only when <see cref="HasAttacked"/> is true.</summary>
        public uint LastAttackStartTick { get; }

        /// <summary>Gets whether the character has ever attacked; a character that has not is never on cooldown.</summary>
        public bool HasAttacked { get; }
    }
}
