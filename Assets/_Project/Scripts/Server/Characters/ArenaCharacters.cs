using System.Collections.Generic;
using ProjectS.Shared.Characters;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// The characters spawned in the arena, by ID, for the server code that acts on their objects: the hit
    /// validator reads where an attacker stands and the respawn moves the dead back.
    /// </summary>
    internal sealed class ArenaCharacters
    {
        private readonly Dictionary<CharacterId, PlayerCharacter> _characters;

        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public ArenaCharacters(int capacity)
        {
            _characters = new Dictionary<CharacterId, PlayerCharacter>(capacity);
        }

        public void Add(PlayerCharacter character)
        {
            _characters.Add(character.Id, character);
        }

        public void Remove(CharacterId character)
        {
            _characters.Remove(character);
        }

        /// <returns>True when the character is in the arena.</returns>
        public bool TryGet(CharacterId id, out PlayerCharacter character)
        {
            return _characters.TryGetValue(id, out character);
        }
    }
}
