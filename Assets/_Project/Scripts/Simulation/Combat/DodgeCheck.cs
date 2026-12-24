namespace ProjectS.Simulation.Combat
{
    /// <summary>Whether a character's combat state lets it start a dodge on a tick, and if not, why.</summary>
    public enum DodgeCheck
    {
        /// <summary>The dodge may start.</summary>
        Allowed = 0,

        /// <summary>The character is in a state from which the transition table refuses dodge input, such as Active.</summary>
        WrongState = 1,

        /// <summary>The character's last dodge started less than the cooldown ago.</summary>
        OnCooldown = 2,

        /// <summary>The character is in the air; a dodge starts from the ground only.</summary>
        Airborne = 3,
    }
}
