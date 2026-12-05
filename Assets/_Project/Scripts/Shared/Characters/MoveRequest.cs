using FishNet.Object.Prediction;
using ProjectS.Simulation.Characters;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The movement a character's owner asks for in one tick: a direction on the ground plane and the yaw to face,
    /// quantized by <see cref="MoveInputQuantization"/>. It carries intent only, never a position; the server moves the
    /// character with its own speed.
    /// </summary>
    public struct MoveRequest : IReplicateData
    {
        /// <summary>
        /// The wanted direction along world X (east), in input units: <see cref="MovementRules.FullSpeedInput"/> is
        /// full speed. Together with <see cref="DirectionZ"/> it must be at most that long, or the server rejects it.
        /// </summary>
        public sbyte DirectionX;

        /// <summary>The wanted direction along world Z (north), in input units, like <see cref="DirectionX"/>.</summary>
        public sbyte DirectionZ;

        /// <summary>
        /// The yaw the character faces, as a fraction of a full turn clockwise from world Z; read it in degrees with
        /// <see cref="MoveInputQuantization.ToYawDegrees"/>.
        /// </summary>
        public ushort AimYaw;

        private uint _tick;

        /// <summary>Initializes a new instance of the <see cref="MoveRequest"/> struct.</summary>
        /// <param name="directionX">The wanted direction along world X, in input units.</param>
        /// <param name="directionZ">The wanted direction along world Z, in input units.</param>
        /// <param name="aimYaw">The yaw to face, as <see cref="MoveInputQuantization.QuantizeYaw"/> encodes it.</param>
        public MoveRequest(sbyte directionX, sbyte directionZ, ushort aimYaw)
        {
            DirectionX = directionX;
            DirectionZ = directionZ;
            AimYaw = aimYaw;
            _tick = 0;
        }

        /// <inheritdoc/>
        public readonly uint GetTick()
        {
            return _tick;
        }

        /// <inheritdoc/>
        public void SetTick(uint value)
        {
            _tick = value;
        }

        /// <inheritdoc/>
        public readonly void Dispose()
        {
            // Only value types: nothing to release.
        }
    }
}
