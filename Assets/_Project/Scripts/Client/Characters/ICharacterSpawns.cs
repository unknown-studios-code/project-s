using System;

namespace ProjectS.Client.Characters
{
    /// <summary>Tells <see cref="CharacterRoster"/> which characters the server shows this client, as they come and go.</summary>
    internal interface ICharacterSpawns
    {
        /// <summary>Raised when a character appears, with everything the server sent of it already in place.</summary>
        public event Action<CharacterSpawn> CharacterSpawned;

        /// <summary>Raised when an object disappears, with its network ID. It need not have been a character.</summary>
        public event Action<int> ObjectRemoved;

        /// <summary>Raised when everything disappears at once, as it does when the connection stops.</summary>
        public event Action ObjectsCleared;
    }
}
