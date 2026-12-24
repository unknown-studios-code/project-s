using System;
using ProjectS.Client.Characters;
using ProjectS.Shared.Characters;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>Shows a client the characters the test wants, without a network.</summary>
    internal sealed class FakeCharacterSpawns : ICharacterSpawns
    {
        public event Action<CharacterSpawn> CharacterSpawned;

        public event Action<int> ObjectRemoved;

        public event Action ObjectsCleared;

        public void Spawn(int id, PlayerCharacter character, bool isMine = false)
        {
            RaiseCharacterSpawned(new CharacterSpawn(id, character, isMine));
        }

        public void Remove(int id)
        {
            RaiseObjectRemoved(id);
        }

        public void Clear()
        {
            RaiseObjectsCleared();
        }

        private void RaiseCharacterSpawned(CharacterSpawn spawn)
        {
            CharacterSpawned?.Invoke(spawn);
        }

        private void RaiseObjectRemoved(int id)
        {
            ObjectRemoved?.Invoke(id);
        }

        private void RaiseObjectsCleared()
        {
            ObjectsCleared?.Invoke();
        }
    }
}
