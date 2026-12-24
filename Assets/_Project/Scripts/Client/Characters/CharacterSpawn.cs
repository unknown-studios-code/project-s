using ProjectS.Shared.Characters;

namespace ProjectS.Client.Characters
{
    /// <summary>A character that appeared on this client.</summary>
    internal readonly struct CharacterSpawn
    {
        /// <param name="id">The character's network object ID, unique while it is here.</param>
        /// <param name="isMine">Whether the local player owns it.</param>
        public CharacterSpawn(int id, PlayerCharacter character, bool isMine)
        {
            Id = id;
            Character = character;
            IsMine = isMine;
        }

        public int Id { get; }

        public PlayerCharacter Character { get; }

        public bool IsMine { get; }
    }
}
