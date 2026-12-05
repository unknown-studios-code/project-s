namespace ProjectS.Simulation.Characters
{
    /// <summary>The tunable values that decide how far a character may move in one tick.</summary>
    public readonly struct MovementSettings
    {
        /// <summary>
        /// The smallest displacement tolerance: a tick may move exactly as far as the running speed allows, no more.
        /// </summary>
        public const float MinimumDisplacementToleranceRatio = 1f;

        /// <summary>Initializes a new instance of the <see cref="MovementSettings"/> struct.</summary>
        /// <param name="speedMetersPerSecond">Running speed at full input, in meters per second. Positive.</param>
        /// <param name="displacementToleranceRatio">
        /// How far above speed times tick delta one tick may move before the server rejects it, as a ratio. At least
        /// <see cref="MinimumDisplacementToleranceRatio"/>.
        /// </param>
        public MovementSettings(float speedMetersPerSecond, float displacementToleranceRatio)
        {
            SpeedMetersPerSecond = speedMetersPerSecond;
            DisplacementToleranceRatio = displacementToleranceRatio;
        }

        /// <summary>Gets the running speed at full input, in meters per second.</summary>
        public float SpeedMetersPerSecond { get; }

        /// <summary>Gets how far above speed times tick delta one tick may move before it is rejected, as a ratio.</summary>
        public float DisplacementToleranceRatio { get; }
    }
}
