// cspell:words hitbox
namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// How long each phase of an attack lasts, in network ticks, and how soon the next attack may start. The server
    /// sends these to clients, so client presentation and server decisions count the same ticks.
    /// </summary>
    public readonly struct AttackTimings
    {
        /// <summary>Initializes a new instance of the <see cref="AttackTimings"/> struct.</summary>
        /// <param name="windupTicks">Ticks from the start of the attack to the hitbox opening. Positive.</param>
        /// <param name="activeTicks">Ticks the hitbox stays open. Positive.</param>
        /// <param name="recoveryTicks">Ticks from the hitbox closing to the character being idle again. Positive.</param>
        /// <param name="cooldownTicks">
        /// Ticks between the starts of two attacks. Normally not below the three phases together; when it is, the
        /// state check still refuses an attack until recovery ends.
        /// </param>
        public AttackTimings(uint windupTicks, uint activeTicks, uint recoveryTicks, uint cooldownTicks)
        {
            WindupTicks = windupTicks;
            ActiveTicks = activeTicks;
            RecoveryTicks = recoveryTicks;
            CooldownTicks = cooldownTicks;
        }

        /// <summary>Gets the ticks from the start of the attack to the hitbox opening.</summary>
        public uint WindupTicks { get; }

        /// <summary>Gets the ticks the hitbox stays open.</summary>
        public uint ActiveTicks { get; }

        /// <summary>Gets the ticks from the hitbox closing to the character being idle again.</summary>
        public uint RecoveryTicks { get; }

        /// <summary>Gets the ticks between the starts of two attacks.</summary>
        public uint CooldownTicks { get; }
    }
}
