using ProjectS.Shared.Characters;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// Passes the player's real input through, except for the ticks it was asked to forge, as a modified client would
    /// send them: one whose direction asks for more than full speed, or a dodge followed by a second one inside its
    /// cooldown. The server must reject the forged move and the second dodge. Attack presses pass through.
    /// </summary>
    internal sealed class ForgedMoveInputProvider : ICharacterInputProvider
    {
        // Full deflection on both axes: about 179.6 input units long, against the 127 a client may send.
        private const sbyte ForgedDirection = sbyte.MaxValue;

        private readonly ICharacterInputProvider _realInput;
        private bool _isForgedMoveQueued;
        private bool _isDodgeQueued;
        private uint _cooldownDodgeDelayTicks;
        private uint _ticksUntilCooldownDodge;

        public ForgedMoveInputProvider(ICharacterInputProvider realInput)
        {
            _realInput = realInput;
        }

        public void QueueForgedMove()
        {
            _isForgedMoveQueued = true;
        }

        /// <summary>Asks for a dodge on the next tick, then for another one a number of ticks after it.</summary>
        /// <param name="ticksBetween">Ticks from the first dodge to the second. Positive.</param>
        public void QueueDodgeThenOneOnCooldown(uint ticksBetween)
        {
            _isDodgeQueued = true;
            _cooldownDodgeDelayTicks = ticksBetween;
        }

        public MoveRequest GetMoveRequest()
        {
            MoveRequest request = _realInput.GetMoveRequest();
            if (_isForgedMoveQueued)
            {
                _isForgedMoveQueued = false;
                request = new MoveRequest(ForgedDirection, ForgedDirection, request.AimYaw);
            }

            return WithQueuedDodge(request);
        }

        public bool TryConsumeAttackPress()
        {
            return _realInput.TryConsumeAttackPress();
        }

        // The movement asks once per tick, so counting the requests counts the ticks.
        private MoveRequest WithQueuedDodge(MoveRequest request)
        {
            if (_isDodgeQueued)
            {
                _isDodgeQueued = false;
                _ticksUntilCooldownDodge = _cooldownDodgeDelayTicks;
                return request.WithDodge();
            }

            if (_ticksUntilCooldownDodge == 0)
            {
                return request;
            }

            _ticksUntilCooldownDodge--;
            return _ticksUntilCooldownDodge == 0 ? request.WithDodge() : request;
        }
    }
}
