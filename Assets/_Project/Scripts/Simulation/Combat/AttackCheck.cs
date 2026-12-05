namespace ProjectS.Simulation.Combat
{
    /// <summary>Whether a character's combat state lets it start an attack on a tick, and if not, why.</summary>
    public enum AttackCheck
    {
        /// <summary>The attack may start.</summary>
        Allowed = 0,

        /// <summary>The character is in a state from which the transition table refuses attack input.</summary>
        WrongState = 1,

        /// <summary>The character is idle, but its last attack started less than the cooldown ago.</summary>
        OnCooldown = 2,
    }
}
