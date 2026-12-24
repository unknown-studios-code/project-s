namespace ProjectS.Simulation.Characters
{
    /// <summary>The tunable shape of a jump: how high it goes and how long it lasts over flat ground.</summary>
    public readonly struct JumpDefinition
    {
        /// <summary>Initializes a new instance of the <see cref="JumpDefinition"/> struct.</summary>
        /// <param name="heightMeters">How far above the ground the jump peaks, in meters. Positive.</param>
        /// <param name="airTimeTicks">Ticks from the takeoff to the landing at the same height. Positive.</param>
        public JumpDefinition(float heightMeters, uint airTimeTicks)
        {
            HeightMeters = heightMeters;
            AirTimeTicks = airTimeTicks;
        }

        /// <summary>Gets how far above the ground the jump peaks, in meters.</summary>
        public float HeightMeters { get; }

        /// <summary>Gets the ticks from the takeoff to the landing at the same height.</summary>
        public uint AirTimeTicks { get; }
    }
}
