using ProjectS.Shared.Characters;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Hands out character IDs that are unique for the life of the server process, until persistence takes
    /// them from the database.
    /// </summary>
    internal sealed class CharacterIdAllocator
    {
        private long _lastValue;

        public CharacterId Allocate()
        {
            _lastValue++;
            return new CharacterId(_lastValue);
        }
    }
}
