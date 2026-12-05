// cspell:words hitbox hitboxes
namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// One attack as the server config defines it: its timings, the vertical cylinder in front of the attacker that
    /// it hits (GDD, Technical Constraints: cylinder hitboxes), the damage each target takes and how many targets one
    /// swing can hit (GDD, Combat: area attacks have a maximum target count).
    /// </summary>
    public readonly struct AttackDefinition
    {
        /// <summary>Initializes a new instance of the <see cref="AttackDefinition"/> struct.</summary>
        /// <param name="timings">The attack's phases and cooldown, in ticks.</param>
        /// <param name="reachMeters">Horizontal distance from the attacker to the axis of the hitbox, in meters. Not negative.</param>
        /// <param name="radiusMeters">Radius of the hitbox, in meters. Positive.</param>
        /// <param name="heightMeters">Height of the hitbox from the attacker's feet, in meters. Positive.</param>
        /// <param name="damage">Health each target loses, in hit points. Not negative.</param>
        /// <param name="maximumTargets">Characters one swing can hit. At least 1.</param>
        public AttackDefinition(
            AttackTimings timings,
            float reachMeters,
            float radiusMeters,
            float heightMeters,
            int damage,
            int maximumTargets
        )
        {
            Timings = timings;
            ReachMeters = reachMeters;
            RadiusMeters = radiusMeters;
            HeightMeters = heightMeters;
            Damage = damage;
            MaximumTargets = maximumTargets;
        }

        /// <summary>Gets the attack's phases and cooldown, in ticks.</summary>
        public AttackTimings Timings { get; }

        /// <summary>Gets the horizontal distance from the attacker to the axis of the hitbox, in meters.</summary>
        public float ReachMeters { get; }

        /// <summary>Gets the radius of the hitbox, in meters.</summary>
        public float RadiusMeters { get; }

        /// <summary>Gets the height of the hitbox from the attacker's feet, in meters.</summary>
        public float HeightMeters { get; }

        /// <summary>Gets the health each target loses, in hit points.</summary>
        public int Damage { get; }

        /// <summary>Gets how many characters one swing can hit.</summary>
        public int MaximumTargets { get; }
    }
}
