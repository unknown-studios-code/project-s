namespace ProjectS.Simulation.Characters
{
    /// <summary>Why the server refused a movement tick.</summary>
    public enum MoveRejectionReason
    {
        /// <summary>The tick was not refused.</summary>
        None = 0,

        /// <summary>The input asked for more than full speed: its two axes are longer than full deflection.</summary>
        InputAboveFullSpeed = 1,

        /// <summary>The character moved farther in the tick than the speed and the tolerance allow.</summary>
        DisplacementAboveLimit = 2,

        /// <summary>The character asked to jump in the air or during a dash; a jump starts from the ground only.</summary>
        JumpFromWrongPhase = 3,
    }
}
