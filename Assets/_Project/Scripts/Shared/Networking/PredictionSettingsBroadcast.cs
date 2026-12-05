using FishNet.Broadcast;
using ProjectS.Simulation.Characters;

namespace ProjectS.Shared.Networking
{
    /// <summary>
    /// The server-config values a client predicts with, sent by the server once per connection before the client's
    /// character spawns. Only what prediction needs travels; server-only limits such as the displacement tolerance
    /// stay on the server.
    /// </summary>
    public struct PredictionSettingsBroadcast : IBroadcast
    {
        /// <summary>The running speed at full input, in meters per second.</summary>
        public float MovementSpeedMetersPerSecond;

        /// <summary>Initializes a new instance of the <see cref="PredictionSettingsBroadcast"/> struct.</summary>
        /// <param name="movement">The movement settings the server moves characters with.</param>
        public PredictionSettingsBroadcast(MovementSettings movement)
        {
            MovementSpeedMetersPerSecond = movement.SpeedMetersPerSecond;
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
    }
}
