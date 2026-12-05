namespace ProjectS.Shared.Combat
{
    /// <summary>A change of a character's health as a client receives it.</summary>
    public readonly struct HealthChange
    {
        /// <summary>Initializes a new instance of the <see cref="HealthChange"/> struct.</summary>
        /// <param name="previous">The health before the change, in hit points.</param>
        /// <param name="current">The health after the change, in hit points.</param>
        public HealthChange(int previous, int current)
        {
            Previous = previous;
            Current = current;
        }

        /// <summary>Gets the health before the change, in hit points.</summary>
        public int Previous { get; }

        /// <summary>Gets the health after the change, in hit points.</summary>
        public int Current { get; }

        /// <summary>Gets whether the change lowered the health, as a hit does.</summary>
        public bool IsDamage => Current < Previous;
    }
}
