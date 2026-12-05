using FishNet.Object.Prediction;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Where the server's simulation left a character at the end of a tick. The owner returns to it and replays the
    /// inputs it sent after that tick.
    /// </summary>
    public struct MovementReconcileState : IReconcileData
    {
        /// <summary>The character's world position, in meters.</summary>
        public Vector3 Position;

        /// <summary>The yaw the character faces, encoded as <see cref="MoveInputQuantization.QuantizeYaw"/> does.</summary>
        public ushort Yaw;

        private uint _tick;

        /// <summary>Initializes a new instance of the <see cref="MovementReconcileState"/> struct.</summary>
        /// <param name="position">The character's world position, in meters.</param>
        /// <param name="yaw">The yaw the character faces, encoded.</param>
        public MovementReconcileState(Vector3 position, ushort yaw)
        {
            Position = position;
            Yaw = yaw;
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
