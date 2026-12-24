namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Where a character's owner gets what it wants to do each tick: the local player's devices, or a bot.
    /// <see cref="CharacterMovement"/> asks it for movement once per tick, and the owner's attack controller asks it
    /// for the attack press once per tick, both only while it is the character's owner.
    /// </summary>
    public interface ICharacterInputProvider
    {
        /// <summary>Gets the movement wanted for the tick being built.</summary>
        /// <returns>
        /// The request, built with <see cref="MoveInputQuantization.ToRequest"/> so it never asks for more than full
        /// speed. Zero direction holds the character in place; the yaw is always applied. It asks for a dodge
        /// (<see cref="MoveRequest.WithDodge"/>) or a jump (<see cref="MoveRequest.WithJump"/>) on the one tick after
        /// its press, never while the key is held; the press is then used up, like an attack press.
        /// </returns>
        public MoveRequest GetMoveRequest();

        /// <summary>Takes the attack press made since the previous call, if there was one.</summary>
        /// <returns>
        /// True when at least one press happened since the previous call; the press is then used up, so the next
        /// call returns false until the player presses again.
        /// </returns>
        public bool TryConsumeAttackPress();
    }
}
