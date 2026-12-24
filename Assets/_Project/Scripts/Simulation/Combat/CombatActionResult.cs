namespace ProjectS.Simulation.Combat
{
    /// <summary>What <see cref="CombatActionRules"/> answers when a character asks to start an action.</summary>
    public readonly struct CombatActionResult
    {
        private CombatActionResult(CombatActionCheck check, CombatTimeline timeline)
        {
            Check = check;
            Timeline = timeline;
        }

        /// <summary>Gets whether the action started, and if not, why.</summary>
        public CombatActionCheck Check { get; }

        /// <summary>Gets the character's timeline with the action started, or as it was given when the action was refused.</summary>
        public CombatTimeline Timeline { get; }

        /// <summary>Gets whether the action started.</summary>
        public bool IsAllowed => Check == CombatActionCheck.Allowed;

        /// <summary>Gets the answer to an action that starts.</summary>
        /// <param name="timeline">The timeline with the action started.</param>
        /// <returns>The answer, allowed.</returns>
        public static CombatActionResult Started(CombatTimeline timeline)
        {
            return new CombatActionResult(CombatActionCheck.Allowed, timeline);
        }

        /// <summary>Gets the answer to an action that may not start.</summary>
        /// <param name="check">Why it may not.</param>
        /// <param name="timeline">The timeline as it was given.</param>
        /// <returns>The answer, refused.</returns>
        public static CombatActionResult Refused(CombatActionCheck check, CombatTimeline timeline)
        {
            return new CombatActionResult(check, timeline);
        }
    }
}
