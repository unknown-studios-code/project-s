namespace ProjectS.Shared.Characters
{
    /// <summary>What became of the dodge in a movement request.</summary>
    public enum DodgeOutcome
    {
        /// <summary>The request asked for no dodge.</summary>
        None = 0,

        /// <summary>The dodge started: the character is invulnerable from this tick and dashes.</summary>
        Started = 1,

        /// <summary>The server refused the dodge: the tick ran without it.</summary>
        Refused = 2,
    }
}
