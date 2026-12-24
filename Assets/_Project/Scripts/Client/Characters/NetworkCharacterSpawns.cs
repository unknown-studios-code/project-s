using System;
using FishNet.Managing.Client;
using FishNet.Object;
using ProjectS.Shared.Characters;

namespace ProjectS.Client.Characters
{
    /// <summary>The characters among the objects FishNet spawns on this client.</summary>
    internal sealed class NetworkCharacterSpawns : ICharacterSpawns, IDisposable
    {
        private readonly ClientManager _clientManager;

        /// <summary>Create it before connecting, so no character spawns before it listens.</summary>
        public NetworkCharacterSpawns(ClientManager clientManager)
        {
            _clientManager = clientManager;
            _clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove += OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear += OnClientObjectsSpawnedClear;
        }

        public event Action<CharacterSpawn> CharacterSpawned;

        public event Action<int> ObjectRemoved;

        public event Action ObjectsCleared;

        public void Dispose()
        {
            _clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove -= OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear -= OnClientObjectsSpawnedClear;
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (spawned.TryGetComponent(out PlayerCharacter character))
            {
                RaiseCharacterSpawned(new CharacterSpawn(objectId, character, spawned.Owner.IsLocalClient));
            }
        }

        private void OnClientObjectsSpawnedRemove(int objectId, NetworkObject removed)
        {
            RaiseObjectRemoved(objectId);
        }

        private void OnClientObjectsSpawnedClear()
        {
            RaiseObjectsCleared();
        }

        private void RaiseCharacterSpawned(CharacterSpawn spawn)
        {
            CharacterSpawned?.Invoke(spawn);
        }

        private void RaiseObjectRemoved(int objectId)
        {
            ObjectRemoved?.Invoke(objectId);
        }

        private void RaiseObjectsCleared()
        {
            ObjectsCleared?.Invoke();
        }
    }
}
