using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Server.Combat;
using ProjectS.Server.Networking;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Gives each player a character from FishNet's pool once the player has loaded its start scenes and the arena
    /// exists, players already connected when it is created included, after sending the player the settings its
    /// prediction needs, and returns the character to the pool when the player disconnects.
    /// A spawned character is in the arena's registries, for its movement, its attacks and its respawn, until then.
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
        private readonly AttackHandler _attackHandler;
        private readonly IDodgeValidator _dodgeValidator;
        private readonly DodgeRules _dodgeRules;
        private readonly ArenaCharacters _arenaCharacters;
        private readonly int _maximumHealth;
        private readonly CharacterIdAllocator _characterIds = new();
        private readonly Dictionary<int, PlayerCharacter> _charactersByConnection = new();

        public CharacterSpawner(
            NetworkManager networkManager,
            NetworkObject characterPrefab,
            SpawnPointRotation spawnPoints,
            Scene arenaScene,
            PredictionSettingsSender predictionSettings,
            IMovementValidator movementValidator,
            MovementRules movementRules,
            AttackHandler attackHandler,
            IDodgeValidator dodgeValidator,
            DodgeRules dodgeRules,
            ArenaCharacters arenaCharacters,
            int maximumHealth
        )
        {
            _networkManager = networkManager;
            _characterPrefab = characterPrefab;
            _spawnPoints = spawnPoints;
            _arenaScene = arenaScene;
            _predictionSettings = predictionSettings;
            _movementValidator = movementValidator;
            _movementRules = movementRules;
            _attackHandler = attackHandler;
            _dodgeValidator = dodgeValidator;
            _dodgeRules = dodgeRules;
            _arenaCharacters = arenaCharacters;
            _maximumHealth = maximumHealth;

            _networkManager.SceneManager.OnClientLoadedStartScenes += OnSceneManagerClientLoadedStartScenes;
            _networkManager.ServerManager.OnRemoteConnectionState += OnServerManagerRemoteConnectionState;
            SpawnForClientsAlreadyLoaded();
        }

        public void Dispose()
        {
            _networkManager.SceneManager.OnClientLoadedStartScenes -= OnSceneManagerClientLoadedStartScenes;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnServerManagerRemoteConnectionState;
        }

        // FishNet raises OnClientLoadedStartScenes once per connection, so a client that loaded its start scenes
        // before the arena finished loading never raises it again: the arena's global load adds it to the arena only.
        private void SpawnForClientsAlreadyLoaded()
        {
            foreach (NetworkConnection connection in _networkManager.ServerManager.Clients.Values)
            {
                if (connection.LoadedStartScenes(asServer: true))
                {
                    SendSettingsAndSpawn(connection);
                }
            }
        }

        private void OnSceneManagerClientLoadedStartScenes(NetworkConnection connection, bool isServer)
        {
            if (isServer)
            {
                SendSettingsAndSpawn(connection);
            }
        }

        private void SendSettingsAndSpawn(NetworkConnection connection)
        {
            // The character predicts with these settings from its first tick, so they go out before the spawn.
            _predictionSettings.SendTo(connection);
            Spawn(connection);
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
            character.BindCombat(_attackHandler, _maximumHealth);
            character.BindDodge(_dodgeValidator, _dodgeRules);
            _attackHandler.Add(character.Id, character.Health);
            _arenaCharacters.Add(character);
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
                // The ID is cleared when the character stops on the server, so the registries forget it first.
                _attackHandler.Remove(character.Id);
                _arenaCharacters.Remove(character.Id);
                _networkManager.ServerManager.Despawn(character.NetworkObject, DespawnType.Pool);
            }
        }
    }
}
