using FishNet.Broadcast;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Networking
{
    /// <summary>
    /// The server-config values a client predicts and presents with, sent by the server once per connection before
    /// the client's character spawns. Only what the client needs travels; server-only limits such as the displacement
    /// tolerance, the attack's damage and the area it hits stay on the server.
    /// </summary>
    public struct PredictionSettingsBroadcast : IBroadcast
    {
        /// <summary>The running speed at full input, in meters per second.</summary>
        public float MovementSpeedMetersPerSecond;

        /// <summary>The basic attack's windup, in ticks, as the server converted it from its config.</summary>
        public uint AttackWindupTicks;

        /// <summary>The basic attack's active window, in ticks.</summary>
        public uint AttackActiveTicks;

        /// <summary>The basic attack's recovery, in ticks.</summary>
        public uint AttackRecoveryTicks;

        /// <summary>The ticks between the starts of two basic attacks.</summary>
        public uint AttackCooldownTicks;

        /// <summary>Initializes a new instance of the <see cref="PredictionSettingsBroadcast"/> struct.</summary>
        /// <param name="movement">The movement settings the server moves characters with.</param>
        /// <param name="attack">The basic attack's timings, in the ticks the server counts them in.</param>
        public PredictionSettingsBroadcast(MovementSettings movement, AttackTimings attack)
        {
            MovementSpeedMetersPerSecond = movement.SpeedMetersPerSecond;
            AttackWindupTicks = attack.WindupTicks;
            AttackActiveTicks = attack.ActiveTicks;
            AttackRecoveryTicks = attack.RecoveryTicks;
            AttackCooldownTicks = attack.CooldownTicks;
        }

        /// <summary>Gets the movement settings a client predicts with.</summary>
        /// <returns>
        /// The server's speed. The displacement check runs on the server only, so the tolerance is the minimum.
        /// </returns>
        public readonly MovementSettings ToMovementSettings()
        {
            return new MovementSettings(
                MovementSpeedMetersPerSecond,
                MovementSettings.MinimumDisplacementToleranceRatio
            );
        }

        /// <summary>Gets the basic attack's timings a client presents swings with.</summary>
        /// <returns>The same ticks the server decides attacks with.</returns>
        public readonly AttackTimings ToAttackTimings()
        {
            return new AttackTimings(AttackWindupTicks, AttackActiveTicks, AttackRecoveryTicks, AttackCooldownTicks);
        }
    }
}
