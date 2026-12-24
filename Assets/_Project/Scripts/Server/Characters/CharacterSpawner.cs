using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Gives each player a character from FishNet's pool once the player has loaded its start scenes and the arena
    /// exists, players already connected when it is created included, and returns the character to the pool when the
    /// player disconnects.
    /// A spawned character is in the arena's registries, for its movement, its attacks and its respawn, until then.
    /// </summary>
    internal sealed class CharacterSpawner : IDisposable
    {
        private readonly NetworkManager _networkManager;
        private readonly NetworkObject _characterPrefab;
        private readonly SpawnPointRotation _spawnPoints;
        private readonly Scene _arenaScene;
        private readonly CharacterRules _rules;
        private readonly CharacterServerBinding _binding;
        private readonly AttackHandler _attackHandler;
        private readonly ArenaCharacters _arenaCharacters;
        private readonly CharacterIdAllocator _characterIds = new();
        private readonly Dictionary<int, PlayerCharacter> _charactersByConnection = new();

        /// <param name="rules">How every character moves and fights.</param>
        /// <param name="binding">What decides every character's requests, and the health they have.</param>
        public CharacterSpawner(
            NetworkManager networkManager,
            NetworkObject characterPrefab,
            SpawnPointRotation spawnPoints,
            Scene arenaScene,
            CharacterRules rules,
            CharacterServerBinding binding,
            AttackHandler attackHandler,
            ArenaCharacters arenaCharacters
        )
        {
            _networkManager = networkManager;
            _characterPrefab = characterPrefab;
            _spawnPoints = spawnPoints;
            _arenaScene = arenaScene;
            _rules = rules;
            _binding = binding;
            _attackHandler = attackHandler;
            _arenaCharacters = arenaCharacters;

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
                    Spawn(connection);
                }
            }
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
            character.Bind(_characterIds.Allocate(), _rules, _binding);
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
