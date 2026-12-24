namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The server's decision on every tick an owner asks its character to move, declared here so
    /// <see cref="CharacterMovement"/> can call it from the movement replicate and implemented by the server.
    /// </summary>
    public interface IMovementResolver
    {
        /// <summary>
        /// Runs one tick of a character on the server: whatever of the request the rules allow, and nothing of the rest. Each
        /// refusal is logged once by the implementation with the character's ID, the tick and the reason.
        /// </summary>
        /// <param name="tick">The character, the server tick and whether the character is dead.</param>
        /// <param name="request">The request as the owner sent it.</param>
        /// <param name="body">The character's body, which the tick moves.</param>
        /// <returns>What became of the dodge the request asked for, which the clients must be told.</returns>
        public DodgeOutcome Resolve(MovementTick tick, MoveRequest request, CharacterMotor body);
    }
}
