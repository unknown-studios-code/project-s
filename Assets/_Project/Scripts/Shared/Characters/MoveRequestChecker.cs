using ProjectS.Shared.Combat;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Runs the server's checks on a received <see cref="MoveRequest"/> in the order that lets a refused request
    /// change nothing: the input first, then the jump, and the dodge last, because an accepted dodge starts at once on
    /// the server.
    /// </summary>
    internal readonly struct MoveRequestChecker
    {
        private readonly IMovementValidator _movementValidator;
        private readonly IDodgeValidator _dodgeValidator;

        public MoveRequestChecker(IMovementValidator movementValidator, IDodgeValidator dodgeValidator)
        {
            _movementValidator = movementValidator;
            _dodgeValidator = dodgeValidator;
        }

        /// <summary>Gets what the tick may run of a request, starting its dodge when every check passes.</summary>
        /// <param name="tick">The character, the server tick and the replicate state of the movement.</param>
        /// <param name="request">The request as the owner sent it.</param>
        /// <param name="currentYaw">The yaw the character faces now, kept when the input is refused.</param>
        /// <returns>
        /// A request that holds still when the input is refused; otherwise the request, whose
        /// <see cref="MoveRequest.IsDodgePressed"/> stays true only when the dodge started, and whose
        /// <see cref="MoveRequest.IsJumpPressed"/> stays true only when the jump may start.
        /// </returns>
        public MoveRequest GetAcceptedRequest(MovementTick tick, MoveRequest request, ushort currentYaw)
        {
            if (!_movementValidator.ValidateInput(tick, request).IsAllowed)
            {
                return new MoveRequest(0, 0, currentYaw);
            }

            bool isJumpRefused = request.IsJumpPressed && !_movementValidator.ValidateJump(tick).IsAllowed;
            MoveRequest accepted = isJumpRefused ? request.WithoutJump() : request;
            return accepted.IsDodgePressed && !_dodgeValidator.TryStartDodge(tick) ? accepted.WithoutDodge() : accepted;
        }
    }
}
