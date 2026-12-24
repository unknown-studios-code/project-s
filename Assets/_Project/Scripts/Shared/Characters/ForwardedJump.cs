using FishNet.Object.Prediction;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The last jump another player pressed, kept on this client until the server's state shows it. Every replay runs the
    /// press again, whether or not the replayed inputs still have it.
    /// </summary>
    /// <remarks>
    /// A press is one input among many, and a client can lose it after it has shown the jump. The server forwards an input
    /// with the tick it expects to run it on, and may run it a few ticks later. FishNet also fills a gap in the inputs with
    /// an empty one under an estimated tick, which can take the place of the press. The character would then drop out of its
    /// jump and appear in the middle of it when the server's next states arrive.
    /// </remarks>
    internal struct ForwardedJump
    {
        /// <summary>
        /// The most ticks the server runs an input late: a full queue (the PredictionManager's five) and the two ticks of
        /// its state interpolation. A press it has not run by then it has refused.
        /// </summary>
        internal const uint MaximumDelayTicks = 7;

        private uint _pressTick;
        private bool _isAwaited;
        private bool _isDue;

        /// <summary>Takes in the server's state the character returns to, before the ticks after it are replayed.</summary>
        public void Reconcile(MovementReconcileState state)
        {
            uint tick = state.GetTick();
            if (tick >= _pressTick)
            {
                _isAwaited &= state.TicksInAir == 0 && tick - _pressTick < MaximumDelayTicks;
            }

            _isDue = _isAwaited;
        }

        /// <summary>Gets the request a tick runs, with the awaited press put back on the first tick that may have it.</summary>
        /// <param name="request">The other player's input for the tick, as this client has it.</param>
        /// <param name="state">How FishNet runs the tick. Only an input run for the first time is a new press.</param>
        public MoveRequest WithAwaitedJump(MoveRequest request, ReplicateState state)
        {
            uint tick = request.GetTick();
            if (request.IsJumpPressed && !state.ContainsReplayed())
            {
                _pressTick = tick;
                _isAwaited = true;
                _isDue = false;
                return request;
            }

            if (!_isDue || tick < _pressTick)
            {
                return request;
            }

            _isDue = false;
            return request.WithJump();
        }
    }
}
