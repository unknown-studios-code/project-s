namespace ProjectS.Simulation.Characters
{
    /// <summary>How a character's body is moving, which decides the movement actions it may start.</summary>
    public enum MovementPhase
    {
        /// <summary>The character stands or runs on the ground: it may jump and dodge.</summary>
        Grounded = 0,

        /// <summary>The dash of a dodge moves the character: it may do neither until the dash ends.</summary>
        Dashing = 1,

        /// <summary>The character is off the ground: it may do neither until it lands.</summary>
        Airborne = 2,
    }
}
