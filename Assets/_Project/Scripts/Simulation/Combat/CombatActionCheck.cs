namespace ProjectS.Simulation.Combat
{
    /// <summary>Whether a character may start a combat action on a tick, and if not, why.</summary>
    public enum CombatActionCheck
    {
        /// <summary>The action may start.</summary>
        Allowed = 0,

        /// <summary>The character is in a state from which the transition table refuses the action.</summary>
        WrongState = 1,

        /// <summary>The state allows the action, but the last one of its kind started less than its cooldown ago.</summary>
        OnCooldown = 2,

        /// <summary>The character is in the air; a dodge starts from the ground only.</summary>
        Airborne = 3,
    }
}
