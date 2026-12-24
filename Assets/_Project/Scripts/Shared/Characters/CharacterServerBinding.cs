using ProjectS.Shared.Combat;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// What a character gets on the server and no client knows of: who decides its requests, the same for everyone in the
    /// arena, and how much health it has.
    /// </summary>
    public readonly struct CharacterServerBinding
    {
        /// <summary>Initializes a new instance of the <see cref="CharacterServerBinding"/> struct.</summary>
        /// <param name="movement">The server's check of every movement tick.</param>
        /// <param name="dodges">The server's decision on each dodge.</param>
        /// <param name="attacks">The server's decision on each attack request.</param>
        /// <param name="maximumHealth">The health the character has at spawn and at respawn, in hit points. Positive.</param>
        public CharacterServerBinding(
            IMovementValidator movement,
            IDodgeValidator dodges,
            IAttackHandler attacks,
            int maximumHealth
        )
        {
            Movement = movement;
            Dodges = dodges;
            Attacks = attacks;
            MaximumHealth = maximumHealth;
        }

        /// <summary>Gets the server's check of every movement tick.</summary>
        public IMovementValidator Movement { get; }

        /// <summary>Gets the server's decision on each dodge.</summary>
        public IDodgeValidator Dodges { get; }

        /// <summary>Gets the server's decision on each attack request.</summary>
        public IAttackHandler Attacks { get; }

        /// <summary>Gets the health the character has at spawn and at respawn, in hit points.</summary>
        public int MaximumHealth { get; }
    }
}
