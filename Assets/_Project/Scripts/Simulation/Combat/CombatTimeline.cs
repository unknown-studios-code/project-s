namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// Where one character stands in its combat actions: the state it is in, the tick that state began, and the ticks
    /// its last attack and its last dodge started. <see cref="AttackRules.AdvanceTo"/> and
    /// <see cref="DodgeRules.AdvanceTo"/> move it forward through the states as ticks pass. The default value is a
    /// character that is idle and has never attacked or dodged.
    /// </summary>
    public readonly struct CombatTimeline
    {
        private CombatTimeline(
            CombatActionState state,
            uint stateStartTick,
            uint lastAttackStartTick,
            bool hasAttacked,
            uint lastDodgeStartTick,
            bool hasDodged
        )
        {
            State = state;
            StateStartTick = stateStartTick;
            LastAttackStartTick = lastAttackStartTick;
            HasAttacked = hasAttacked;
            LastDodgeStartTick = lastDodgeStartTick;
            HasDodged = hasDodged;
        }

        /// <summary>Gets the state the character is in.</summary>
        public CombatActionState State { get; }

        /// <summary>Gets the tick <see cref="State"/> began.</summary>
        public uint StateStartTick { get; }

        /// <summary>Gets the tick the last attack started. Meaningful only when <see cref="HasAttacked"/> is true.</summary>
        public uint LastAttackStartTick { get; }

        /// <summary>Gets whether the character has ever attacked; a character that has not is never on cooldown.</summary>
        public bool HasAttacked { get; }

        /// <summary>Gets the tick the last dodge started. Meaningful only when <see cref="HasDodged"/> is true.</summary>
        public uint LastDodgeStartTick { get; }

        /// <summary>Gets whether the character has ever dodged; a character that has not is neither on cooldown nor invulnerable.</summary>
        public bool HasDodged { get; }

        /// <summary>Gets the timeline moved to another state, keeping when the last attack and the last dodge started.</summary>
        /// <param name="state">The state the character moves to.</param>
        /// <param name="stateStartTick">The tick that state begins.</param>
        /// <returns>The moved timeline.</returns>
        public CombatTimeline WithState(CombatActionState state, uint stateStartTick)
        {
            return new CombatTimeline(
                state,
                stateStartTick,
                LastAttackStartTick,
                HasAttacked,
                LastDodgeStartTick,
                HasDodged
            );
        }

        /// <summary>Gets the timeline in the state an attack starts in, counted as the last attack start.</summary>
        /// <param name="state">The state attack input leads to.</param>
        /// <param name="tick">The tick the attack starts, which the attack cooldown counts from.</param>
        /// <returns>The timeline with the attack started; the last dodge start is kept.</returns>
        public CombatTimeline WithAttackStart(CombatActionState state, uint tick)
        {
            return new CombatTimeline(state, tick, tick, true, LastDodgeStartTick, HasDodged);
        }

        /// <summary>Gets the timeline in the state a dodge starts in, counted as the last dodge start.</summary>
        /// <param name="state">The state dodge input leads to.</param>
        /// <param name="tick">The tick the dodge starts, which its invulnerability and cooldown count from.</param>
        /// <returns>The timeline with the dodge started; the last attack start is kept.</returns>
        public CombatTimeline WithDodgeStart(CombatActionState state, uint tick)
        {
            return new CombatTimeline(state, tick, LastAttackStartTick, HasAttacked, tick, true);
        }
    }
}
