// cspell:words hitbox
namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// Where a character is in the GDD's combat action diagram. <see cref="CombatActionTransitions"/> is the only
    /// place that decides which state follows which.
    /// </summary>
    public enum CombatActionState
    {
        /// <summary>No action under way: the character may start one.</summary>
        Idle = 0,

        /// <summary>An attack has started and its hitbox has not opened yet.</summary>
        Windup = 1,

        /// <summary>The attack's hitbox is open; the server resolves the hit as this state begins.</summary>
        Active = 2,

        /// <summary>The hitbox has closed and the character is recovering from the swing.</summary>
        Recovery = 3,

        /// <summary>The character is dashing away and server hits do not count; it lasts the invulnerability window.</summary>
        Dodge = 4,
    }
}
