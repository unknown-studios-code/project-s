namespace ProjectS.Simulation.Characters
{
    /// <summary>
    /// The rules of the jump: when a character may start one, and how far each tick in the air lifts or drops it
    /// (GDD, Combat: a jump starts from the ground only and gives no invulnerability). Client prediction and the server
    /// run the same rules on the same count of ticks, so they agree on every height.
    /// </summary>
    /// <remarks>
    /// The arc is a parabola, so its height and its air time decide the takeoff speed and the gravity. A character that
    /// falls without jumping falls as the second half of a jump does.
    /// </remarks>
    public readonly struct JumpRules
    {
        private readonly JumpDefinition _definition;

        /// <summary>Initializes a new instance of the <see cref="JumpRules"/> struct.</summary>
        /// <param name="definition">The jump's height and air time.</param>
        public JumpRules(JumpDefinition definition)
        {
            _definition = definition;
        }

        /// <summary>Gets the jump's height and air time.</summary>
        public JumpDefinition Definition => _definition;

        /// <summary>
        /// Gets the first tick of the arc that moves down, where a fall without a jump begins. Pressing a character on the
        /// ground down by it finds out whether the ground is still there.
        /// </summary>
        public uint FirstFallingTick => (_definition.AirTimeTicks + 1) / 2;

        /// <summary>Checks whether a character may start a jump.</summary>
        /// <param name="phase">How the character's body moves before the tick that would start the jump.</param>
        /// <returns>
        /// Allowed on the ground; otherwise rejected with <see cref="MoveRejectionReason.JumpFromWrongPhase"/>.
        /// </returns>
        public static MoveCheck CheckJump(MovementPhase phase)
        {
            return phase == MovementPhase.Grounded
                ? MoveCheck.Allowed
                : MoveCheck.Rejected(MoveRejectionReason.JumpFromWrongPhase);
        }

        /// <summary>Gets how far one tick in the air moves a character up.</summary>
        /// <param name="ticksInAir">The ticks the arc has already moved it; zero on the tick of the takeoff.</param>
        /// <returns>
        /// The rise in meters, negative from <see cref="FirstFallingTick"/> on. The rises of a whole air time add up to
        /// zero, and a fall goes on getting faster after it.
        /// </returns>
        public float GetRiseMeters(uint ticksInAir)
        {
            float takeoffMetersPerTick = 4f * _definition.HeightMeters / _definition.AirTimeTicks;
            float gravityMetersPerTick = 2f * takeoffMetersPerTick / _definition.AirTimeTicks;
            return takeoffMetersPerTick - (gravityMetersPerTick * (ticksInAir + 0.5f));
        }
    }
}
