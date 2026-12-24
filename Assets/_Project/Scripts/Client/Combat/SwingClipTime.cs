using ProjectS.Simulation.Combat;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Maps how long a swing has run to a place in the attack clip. The clip has two fixed marks, so the blade crosses the
    /// front of the character as the hitbox opens whatever timings the server sends: a longer Windup plays the raise of
    /// the sword slower, and never moves the strike.
    /// </summary>
    internal static class SwingClipTime
    {
        /// <summary>The normalized clip time the blade crosses the front at: STRIKE_MARK in scripts/player-animations/clips.py.</summary>
        public const float StrikeMark = 0.55f;

        /// <summary>The normalized clip time the cut ends at: ACTIVE_END_MARK in scripts/player-animations/clips.py.</summary>
        public const float ActiveEndMark = 0.65f;

        /// <param name="timings">The attack's phases, in ticks, as the server sent them.</param>
        /// <param name="elapsedTicks">Ticks since the attack started, with the fraction of the current one.</param>
        /// <returns>The normalized clip time, 0 at the start of the Windup and 1 from the end of the Recovery on.</returns>
        public static float GetNormalizedTime(AttackTimings timings, float elapsedTicks)
        {
            float activeStart = timings.WindupTicks;
            float recoveryStart = activeStart + timings.ActiveTicks;
            if (elapsedTicks < activeStart)
            {
                return Map(elapsedTicks / activeStart, 0f, StrikeMark);
            }

            return elapsedTicks < recoveryStart
                ? Map((elapsedTicks - activeStart) / timings.ActiveTicks, StrikeMark, ActiveEndMark)
                : Map((elapsedTicks - recoveryStart) / timings.RecoveryTicks, ActiveEndMark, 1f);
        }

        private static float Map(float phase, float start, float end)
        {
            return start + ((end - start) * System.Math.Clamp(phase, 0f, 1f));
        }
    }
}
