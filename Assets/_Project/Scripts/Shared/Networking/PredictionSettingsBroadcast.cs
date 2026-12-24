using FishNet.Broadcast;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Networking
{
    /// <summary>
    /// The server-config values a client predicts and presents with, sent by the server once per connection before
    /// the client's character spawns. Only what the client needs travels; server-only limits such as the displacement
    /// tolerance, the attack's damage and the area it hits stay on the server. The dodge travels whole: the owner
    /// predicts its dash and gates its presses with it, and every client shows its invulnerability.
    /// </summary>
    public struct PredictionSettingsBroadcast : IBroadcast
    {
        /// <summary>The running speed at full input, in meters per second.</summary>
        public float MovementSpeedMetersPerSecond;

        /// <summary>How far above the ground a jump peaks, in meters.</summary>
        public float JumpHeightMeters;

        /// <summary>The ticks from a jump's takeoff to its landing, as the server converted them from its config.</summary>
        public uint JumpAirTimeTicks;

        /// <summary>The basic attack's windup, in ticks, as the server converted it from its config.</summary>
        public uint AttackWindupTicks;

        /// <summary>The basic attack's active window, in ticks.</summary>
        public uint AttackActiveTicks;

        /// <summary>The basic attack's recovery, in ticks.</summary>
        public uint AttackRecoveryTicks;

        /// <summary>The ticks between the starts of two basic attacks.</summary>
        public uint AttackCooldownTicks;

        /// <summary>The ticks between the starts of two dodges, as the server converted them from its config.</summary>
        public uint DodgeCooldownTicks;

        /// <summary>The ticks a dodge protects from its start, which its dash and its Dodge state last.</summary>
        public uint DodgeInvulnerabilityTicks;

        /// <summary>The distance a dodge's dash covers, in meters.</summary>
        public float DodgeDistanceMeters;

        /// <summary>Initializes a new instance of the <see cref="PredictionSettingsBroadcast"/> struct.</summary>
        /// <param name="movement">The movement settings the server moves characters with.</param>
        /// <param name="attack">The basic attack's timings, in the ticks the server counts them in.</param>
        /// <param name="dodge">The dodge, in the ticks the server counts it in.</param>
        public PredictionSettingsBroadcast(MovementSettings movement, AttackTimings attack, DodgeDefinition dodge)
        {
            MovementSpeedMetersPerSecond = movement.SpeedMetersPerSecond;
            JumpHeightMeters = movement.Jump.HeightMeters;
            JumpAirTimeTicks = movement.Jump.AirTimeTicks;
            AttackWindupTicks = attack.WindupTicks;
            AttackActiveTicks = attack.ActiveTicks;
            AttackRecoveryTicks = attack.RecoveryTicks;
            AttackCooldownTicks = attack.CooldownTicks;
            DodgeCooldownTicks = dodge.CooldownTicks;
            DodgeInvulnerabilityTicks = dodge.InvulnerabilityTicks;
            DodgeDistanceMeters = dodge.DistanceMeters;
        }

        /// <summary>Gets the movement settings a client predicts with.</summary>
        /// <returns>
        /// The server's speed and jump. The displacement check runs on the server only, so the tolerance is the minimum.
        /// </returns>
        public readonly MovementSettings ToMovementSettings()
        {
            return new MovementSettings(
                MovementSpeedMetersPerSecond,
                MovementSettings.MinimumDisplacementToleranceRatio,
                new JumpDefinition(JumpHeightMeters, JumpAirTimeTicks)
            );
        }

        /// <summary>Gets the basic attack's timings a client presents swings with.</summary>
        /// <returns>The same ticks the server decides attacks with.</returns>
        public readonly AttackTimings ToAttackTimings()
        {
            return new AttackTimings(AttackWindupTicks, AttackActiveTicks, AttackRecoveryTicks, AttackCooldownTicks);
        }

        /// <summary>Gets the dodge a client predicts and presents with.</summary>
        /// <returns>The same cooldown, invulnerability and dash distance the server decides dodges with.</returns>
        public readonly DodgeDefinition ToDodgeDefinition()
        {
            return new DodgeDefinition(DodgeCooldownTicks, DodgeInvulnerabilityTicks, DodgeDistanceMeters);
        }
    }
}
