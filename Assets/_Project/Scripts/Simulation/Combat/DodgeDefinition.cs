namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// The dodge every character has, as the server config defines it, in the network ticks the server counts: how
    /// soon a dodge may follow the last one, how long it protects (GDD, Combat: about 300 to 400 ms of
    /// invulnerability) and how far its dash goes. The server sends it to clients, so client prediction and server
    /// decisions count the same ticks.
    /// </summary>
    public readonly struct DodgeDefinition
    {
        /// <summary>Initializes a new instance of the <see cref="DodgeDefinition"/> struct.</summary>
        /// <param name="cooldownTicks">Ticks between the starts of two dodges. Not below the invulnerability.</param>
        /// <param name="invulnerabilityTicks">
        /// Ticks a dodge protects from its start; the Dodge state and the dash last exactly this long. Positive.
        /// </param>
        /// <param name="distanceMeters">Distance the dash covers over the invulnerability, in meters. Positive.</param>
        public DodgeDefinition(uint cooldownTicks, uint invulnerabilityTicks, float distanceMeters)
        {
            CooldownTicks = cooldownTicks;
            InvulnerabilityTicks = invulnerabilityTicks;
            DistanceMeters = distanceMeters;
        }

        /// <summary>Gets the ticks between the starts of two dodges.</summary>
        public uint CooldownTicks { get; }

        /// <summary>Gets the ticks a dodge protects from its start, which the Dodge state and the dash last.</summary>
        public uint InvulnerabilityTicks { get; }

        /// <summary>Gets the distance the dash covers over the invulnerability, in meters.</summary>
        public float DistanceMeters { get; }
    }
}
