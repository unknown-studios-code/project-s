using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Server.Networking;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Gives each player a character from FishNet's pool once the player has loaded the arena, after sending the
    /// player the settings its prediction needs, and returns the character to the pool when the player disconnects.
    /// </summary>
    internal sealed class CharacterSpawner : IDisposable
    {
        private readonly NetworkManager _networkManager;
        private readonly NetworkObject _characterPrefab;
        private readonly SpawnPointRotation _spawnPoints;
        private readonly Scene _arenaScene;
        private readonly PredictionSettingsSender _predictionSettings;
        private readonly IMovementValidator _movementValidator;
        private readonly MovementRules _movementRules;
        private readonly CharacterIdAllocator _characterIds = new();
        private readonly Dictionary<int, PlayerCharacter> _charactersByConnection = new();

        public CharacterSpawner(
            NetworkManager networkManager,
            NetworkObject characterPrefab,
            SpawnPointRotation spawnPoints,
            Scene arenaScene,
            PredictionSettingsSender predictionSettings,
            IMovementValidator movementValidator,
            MovementRules movementRules
        )
        {
            _networkManager = networkManager;
            _characterPrefab = characterPrefab;
            _spawnPoints = spawnPoints;
            _arenaScene = arenaScene;
            _predictionSettings = predictionSettings;
            _movementValidator = movementValidator;
            _movementRules = movementRules;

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
                // The character predicts with these settings from its first tick, so they go out before the spawn.
                _predictionSettings.SendTo(connection);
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
            character.Bind(_characterIds.Allocate(), _movementValidator, _movementRules);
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
