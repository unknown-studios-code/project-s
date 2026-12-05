namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// The transition table of the combat action states, shared by the server's decisions and the client's
    /// presentation: Idle and attack input lead to Windup, the end of Windup to Active, the end of Active to Recovery
    /// and the end of Recovery to Idle. Dodge input leads to Dodge from Idle, Windup and Recovery (cancelling the
    /// swing) but not from Active, and the end of the dodge's invulnerability leads back to Idle. Every other pair is
    /// refused. This is the M0 subset of the GDD's action diagram.
    /// </summary>
    public static class CombatActionTransitions
    {
        /// <summary>Gets the state a trigger leads to from a state.</summary>
        /// <param name="state">The state the character is in.</param>
        /// <param name="trigger">What happened.</param>
        /// <param name="next">
        /// The state the character moves to when the pair is allowed; otherwise <paramref name="state"/>, unchanged.
        /// </param>
        /// <returns>True when the table allows the pair; false when it refuses it, including for undefined values.</returns>
        public static bool TryGetNext(CombatActionState state, CombatActionTrigger trigger, out CombatActionState next)
        {
            (bool isAllowed, CombatActionState nextState) = (state, trigger) switch
            {
                (CombatActionState.Idle, CombatActionTrigger.AttackInput) => (true, CombatActionState.Windup),
                (CombatActionState.Windup, CombatActionTrigger.WindupEnd) => (true, CombatActionState.Active),
                (CombatActionState.Active, CombatActionTrigger.ActiveEnd) => (true, CombatActionState.Recovery),
                (CombatActionState.Recovery, CombatActionTrigger.RecoveryEnd) => (true, CombatActionState.Idle),
                (CombatActionState.Idle, CombatActionTrigger.DodgeInput) => (true, CombatActionState.Dodge),
                (CombatActionState.Windup, CombatActionTrigger.DodgeInput) => (true, CombatActionState.Dodge),
                (CombatActionState.Recovery, CombatActionTrigger.DodgeInput) => (true, CombatActionState.Dodge),
                (CombatActionState.Dodge, CombatActionTrigger.DodgeEnd) => (true, CombatActionState.Idle),
                _ => (false, state),
            };

            next = nextState;
            return isAllowed;
        }
    }
}
