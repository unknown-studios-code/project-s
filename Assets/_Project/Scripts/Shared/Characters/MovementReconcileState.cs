using FishNet.Object.Prediction;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Where the server's simulation left a character at the end of a tick, and the dash it was in. The owner returns
    /// to it and replays the inputs it sent after that tick.
    /// </summary>
    /// <remarks>
    /// The dash travels as the ticks it still moves rather than the tick it started: the server stamps the inputs it
    /// forwards to other observers with its own ticks, so a tick number would mean different ticks to the owner and
    /// to them.
    /// </remarks>
    public struct MovementReconcileState : IReconcileData
    {
        /// <summary>The character's world position, in meters.</summary>
        public Vector3 Position;

        /// <summary>The yaw the character faces, encoded as <see cref="MoveInputQuantization.QuantizeYaw"/> does.</summary>
        public ushort Yaw;

        /// <summary>The yaw a running dash moves toward, encoded like <see cref="Yaw"/>; meaningless without a dash.</summary>
        public ushort DashYaw;

        /// <summary>The ticks a dash still moves the character; zero when no dash runs.</summary>
        public uint DashTicksRemaining;

        private uint _tick;

        /// <summary>Initializes a new instance of the <see cref="MovementReconcileState"/> struct.</summary>
        /// <param name="position">The character's world position, in meters.</param>
        /// <param name="yaw">The yaw the character faces, encoded.</param>
        /// <param name="dash">The dash the character is in; the default value for none.</param>
        public MovementReconcileState(Vector3 position, ushort yaw, DodgeDash dash)
        {
            Position = position;
            Yaw = yaw;
            DashYaw = dash.Yaw;
            DashTicksRemaining = dash.TicksRemaining;
            _tick = 0;
        }

        /// <summary>Gets the dash the character was in at the end of the tick.</summary>
        public readonly DodgeDash Dash => new(DashYaw, DashTicksRemaining);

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
