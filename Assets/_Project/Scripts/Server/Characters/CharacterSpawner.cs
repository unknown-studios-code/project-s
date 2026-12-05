using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Gives each player a character from FishNet's pool once the player has loaded the arena, and returns it to the
    /// pool when the player disconnects.
    /// </summary>
    internal sealed class CharacterSpawner : IDisposable
    {
        private readonly NetworkManager _networkManager;
        private readonly NetworkObject _characterPrefab;
        private readonly SpawnPointRotation _spawnPoints;
        private readonly Scene _arenaScene;
        private readonly CharacterIdAllocator _characterIds = new();
        private readonly Dictionary<int, PlayerCharacter> _charactersByConnection = new();

        public CharacterSpawner(
            NetworkManager networkManager,
            NetworkObject characterPrefab,
            SpawnPointRotation spawnPoints,
            Scene arenaScene
        )
        {
            _networkManager = networkManager;
            _characterPrefab = characterPrefab;
            _spawnPoints = spawnPoints;
            _arenaScene = arenaScene;

            _networkManager.SceneManager.OnClientLoadedStartScenes += OnSceneManagerClientLoadedStartScenes;
            _networkManager.ServerManager.OnRemoteConnectionState += OnServerManagerRemoteConnectionState;
        }

        public void Dispose()
        {
            _networkManager.SceneManager.OnClientLoadedStartScenes -= OnSceneManagerClientLoadedStartScenes;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnServerManagerRemoteConnectionState;
        }

        private void OnSceneManagerClientLoadedStartScenes(NetworkConnection connection, bool isServer)
        {
            if (isServer)
            {
                Spawn(connection);
            }
        }

        private void Spawn(NetworkConnection connection)
        {
            Pose point = _spawnPoints.TakeNext();
            NetworkObject instance = _networkManager.GetPooledInstantiated(
                _characterPrefab,
                point.position,
                point.rotation,
                asServer: true
            );

            PlayerCharacter character = instance.GetComponent<PlayerCharacter>();
            character.Bind(_characterIds.Allocate());
            _networkManager.ServerManager.Spawn(instance, connection, _arenaScene);
            _charactersByConnection.Add(connection.ClientId, character);
        }

        // FishNet raises this before it removes the owner's objects itself, which would destroy the character
        // instead of returning it to the pool. Its API names that removal Despawn.
        // cspell:words Despawn
        private void OnServerManagerRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (
                args.ConnectionState == RemoteConnectionState.Stopped
                && _charactersByConnection.Remove(connection.ClientId, out PlayerCharacter character)
            )
            {
                _networkManager.ServerManager.Despawn(character.NetworkObject, DespawnType.Pool);
            }
        }
    }
}
