using ProjectS.Shared.Characters;

namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// The server's decision on each dodge an owner asks for in its movement, declared here so
    /// <see cref="CharacterMovement"/> can call it from the movement replicate and implemented by the server. It is
    /// called only for ticks whose input the server received and accepted. A refused dodge changes nothing and is logged by the
    /// implementation with the character's ID, the tick and the reason; the tick then runs without the dodge.
    /// </summary>
    public interface IDodgeValidator
    {
        /// <summary>Checks the dodge a movement tick asks for and, when every check passes, starts it.</summary>
        /// <param name="tick">The character, the server tick, its replicate state and the phase it dodges from.</param>
        /// <returns>
        /// True when the dodge started: the character is in Dodge and invulnerable from this tick, and the tick
        /// dashes. False when a check refused it (dead, in the air, a state that refuses dodge input such as Active, or
        /// the cooldown), and for a replayed tick, which was decided when it first ran and is not checked, recorded or
        /// logged again.
        /// </returns>
        public bool TryStartDodge(MovementTick tick);
    }
}
