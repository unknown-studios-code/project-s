using ProjectS.Shared.Characters;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// Passes the player's real input through, except for one queued tick whose direction asks for more than full
    /// speed, as a modified client would send it. The server must reject that tick. Attack presses pass through.
    /// </summary>
    internal sealed class ForgedMoveInputProvider : ICharacterInputProvider
    {
        // Full deflection on both axes: about 179.6 input units long, against the 127 a client may send.
        private const sbyte ForgedDirection = sbyte.MaxValue;

        private readonly ICharacterInputProvider _realInput;
        private bool _isForgedMoveQueued;

        public ForgedMoveInputProvider(ICharacterInputProvider realInput)
        {
            _realInput = realInput;
        }

        public void QueueForgedMove()
        {
            _isForgedMoveQueued = true;
        }

        public MoveRequest GetMoveRequest()
        {
            MoveRequest request = _realInput.GetMoveRequest();
            if (!_isForgedMoveQueued)
            {
                return request;
            }

            _isForgedMoveQueued = false;
            return new MoveRequest(ForgedDirection, ForgedDirection, request.AimYaw);
        }

        public bool TryConsumeAttackPress()
        {
            return _realInput.TryConsumeAttackPress();
        }
    }
}
