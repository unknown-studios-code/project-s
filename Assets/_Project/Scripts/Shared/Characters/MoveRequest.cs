using FishNet.Object.Prediction;
using ProjectS.Simulation.Characters;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The movement a character's owner asks for in one tick: a direction on the ground plane, the yaw to face and
    /// whether to dodge or jump, quantized by <see cref="MoveInputQuantization"/>. It carries intent only, never a
    /// position; the server moves the character with its own speed and decides whether the dodge or the jump starts.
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

        /// <summary>The actions the tick asks for besides moving; any value is valid, and unknown bits are ignored.</summary>
        public MoveActions Actions;

        private uint _tick;

        /// <summary>Initializes a new instance of the <see cref="MoveRequest"/> struct, with no dodge and no jump.</summary>
        /// <param name="directionX">The wanted direction along world X, in input units.</param>
        /// <param name="directionZ">The wanted direction along world Z, in input units.</param>
        /// <param name="aimYaw">The yaw to face, as <see cref="MoveInputQuantization.QuantizeYaw"/> encodes it.</param>
        public MoveRequest(sbyte directionX, sbyte directionZ, ushort aimYaw)
        {
            DirectionX = directionX;
            DirectionZ = directionZ;
            AimYaw = aimYaw;
            Actions = MoveActions.None;
            _tick = 0;
        }

        /// <summary>
        /// Gets whether the tick asks for a dodge: it dashes from this tick, in the direction of the input or backward
        /// from the aim when there is none, once the server accepts it.
        /// </summary>
        public readonly bool IsDodgePressed => (Actions & MoveActions.Dodge) != 0;

        /// <summary>
        /// Gets whether the tick asks for a jump: it leaves the ground on this tick, once the server accepts it.
        /// </summary>
        public readonly bool IsJumpPressed => (Actions & MoveActions.Jump) != 0;

        /// <summary>Gets the same request asking for a dodge too.</summary>
        /// <returns>A copy with <see cref="MoveActions.Dodge"/> set.</returns>
        public readonly MoveRequest WithDodge()
        {
            MoveRequest request = this;
            request.Actions |= MoveActions.Dodge;
            return request;
        }

        /// <summary>Gets the same request without its dodge, for a press the owner's combat state refuses.</summary>
        /// <returns>A copy with <see cref="MoveActions.Dodge"/> cleared.</returns>
        public readonly MoveRequest WithoutDodge()
        {
            MoveRequest request = this;
            request.Actions &= ~MoveActions.Dodge;
            return request;
        }

        /// <summary>Gets the same request asking for a jump too.</summary>
        /// <returns>A copy with <see cref="MoveActions.Jump"/> set.</returns>
        public readonly MoveRequest WithJump()
        {
            MoveRequest request = this;
            request.Actions |= MoveActions.Jump;
            return request;
        }

        /// <summary>Gets the same request without its jump, for a press the character's body cannot follow.</summary>
        /// <returns>A copy with <see cref="MoveActions.Jump"/> cleared.</returns>
        public readonly MoveRequest WithoutJump()
        {
            MoveRequest request = this;
            request.Actions &= ~MoveActions.Jump;
            return request;
        }

        /// <summary>Gets the same request holding still, for a character whose state does not let it move.</summary>
        /// <returns>A copy with no direction and no jump; its yaw and its dodge are kept.</returns>
        public readonly MoveRequest WithoutMovement()
        {
            MoveRequest request = WithoutJump();
            request.DirectionX = 0;
            request.DirectionZ = 0;
            return request;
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
