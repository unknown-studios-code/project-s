namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Where a character's owner gets what it wants to do each tick: the local player's devices, or a bot.
    /// <see cref="CharacterMovement"/> asks it once per tick, and only while it is the character's owner.
    /// </summary>
    public interface ICharacterInputProvider
    {
        /// <summary>Gets the movement wanted for the tick being built.</summary>
        /// <returns>
        /// The request, built with <see cref="MoveInputQuantization.ToRequest"/> so it never asks for more than full
        /// speed. Zero direction holds the character in place; the yaw is always applied.
        /// </returns>
        public MoveRequest GetMoveRequest();
    }
}
