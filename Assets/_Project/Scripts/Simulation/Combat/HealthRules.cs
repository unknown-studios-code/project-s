namespace ProjectS.Simulation.Combat
{
    /// <summary>How damage changes a character's health, and when the character dies.</summary>
    public static class HealthRules
    {
        /// <summary>Gets the health left after a hit.</summary>
        /// <param name="health">The health before the hit, in hit points.</param>
        /// <param name="damage">The damage of the hit, in hit points. A negative value counts as zero; damage never heals.</param>
        /// <returns>The health less the damage, never below zero.</returns>
        public static int ApplyDamage(int health, int damage)
        {
            int dealt = damage > 0 ? damage : 0;
            int remaining = health - dealt;
            return remaining > 0 ? remaining : 0;
        }

        /// <summary>Gets whether a character with this health is dead.</summary>
        /// <param name="health">The character's health, in hit points.</param>
        /// <returns>True at zero health (and below, which <see cref="ApplyDamage"/> never produces).</returns>
        public static bool IsDead(int health)
        {
            return health <= 0;
        }
    }
}
