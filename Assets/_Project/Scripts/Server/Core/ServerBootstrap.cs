// FishNet's namespace for scene loading is spelled this way.
// cspell:words Scened
using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Managing.Scened;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Server.Characters;
using ProjectS.Server.Configuration;
using ProjectS.Server.Networking;
using ProjectS.Simulation.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// The dedicated server's composition root: loads the server config, configures the transport and the latency
    /// simulator, starts the server, loads the arena and creates the server's handlers.
    /// </summary>
    public sealed class ServerBootstrap : MonoBehaviour
    {
        private const int InvalidConfigExitCode = 1;
        private const int ServerStartFailedExitCode = 2;
        private const int ArenaInvalidExitCode = 3;

        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        [SerializeField]
        [Tooltip("The character each player gets (PF_PlayerBase).")]
        private NetworkObject _characterPrefab;

        [SerializeField]
        [Tooltip("The arena scene, loaded as a global scene once the server starts. It must be in the build's scenes.")]
        private string _arenaSceneName = "CombatArena";

        private ServerConfig _config;
        private bool _hasStarted;
        private MovementRules _movementRules;
        private MovementValidator _movementValidator;
        private PredictionSettingsSender _predictionSettingsSender;
        private CharacterSpawner _characterSpawner;

        private void OnEnable()
        {
            _networkManager.ServerManager.OnServerConnectionState += OnLocalServerConnectionState;
            _networkManager.SceneManager.OnLoadEnd += OnSceneLoadEnd;
        }

        private void Start()
        {
            string configPath = ServerCommandLine.GetConfigPath(
                Environment.GetCommandLineArgs(),
                ServerConfigFile.DefaultPath
            );
            var errors = new List<string>();

            if (!ServerConfigFile.TryLoad(configPath, out _config, errors))
            {
                Quit(errors, InvalidConfigExitCode);
                return;
            }

            ConfigureTransport(_config.Network);
            CreateMovementHandlers(_config.Movement);
            _networkManager.ServerManager.StartConnection();
        }

        private void OnDisable()
        {
            _networkManager.ServerManager.OnServerConnectionState -= OnLocalServerConnectionState;
            _networkManager.SceneManager.OnLoadEnd -= OnSceneLoadEnd;
            _characterSpawner?.Dispose();
            _characterSpawner = null;
        }

        private void ConfigureTransport(NetworkConfig network)
        {
            TransportManager transportManager = _networkManager.TransportManager;
            transportManager.Transport.SetPort((ushort)network.Port);
            transportManager.Transport.SetMaximumClients(network.MaximumClients);

            LatencySimulationConfig latencySimulation = network.LatencySimulation;
            long latencyMilliseconds = latencySimulation.ToSimulatorLatencyMilliseconds(
                _networkManager.TimeManager.TickDelta
            );
            transportManager.LatencySimulator.SetLatency(latencyMilliseconds);
            transportManager.LatencySimulator.SetEnabled(latencySimulation.IsEnabled);
        }

        private void CreateMovementHandlers(MovementConfig movement)
        {
            MovementSettings settings = movement.ToSettings();
            _movementRules = new MovementRules(settings);
            _movementValidator = new MovementValidator(
                _movementRules,
                (float)_networkManager.TimeManager.TickDelta,
                new ConsoleRejectionLogger()
            );
            _predictionSettingsSender = new PredictionSettingsSender(_networkManager.ServerManager, settings);
        }

        private void OnLocalServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                _hasStarted = true;
                _networkManager.SceneManager.LoadGlobalScenes(new SceneLoadData(_arenaSceneName));
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped && !_hasStarted)
            {
                string error = FormattableString.Invariant(
                    $"The server could not listen on UDP port {_config.Network.Port}: the port is in use or unavailable."
                );
                Quit(new[] { error }, ServerStartFailedExitCode);
            }
        }

        private void OnSceneLoadEnd(SceneLoadEndEventArgs args)
        {
            Scene arena = Array.Find(args.LoadedScenes, scene => scene.name == _arenaSceneName);
            if (_characterSpawner != null || !arena.IsValid())
            {
                return;
            }

            ArenaSpawnPoints spawnPoints = FindSpawnPoints(arena);
            if (spawnPoints == null)
            {
                Quit(
                    new[] { $"The scene {_arenaSceneName} has no ArenaSpawnPoints on a root object." },
                    ArenaInvalidExitCode
                );
                return;
            }

            _networkManager.CacheObjects(_characterPrefab, _config.Network.MaximumClients, asServer: true);
            var spawnPointRotation = new SpawnPointRotation(spawnPoints.GetPoses());
            _characterSpawner = new CharacterSpawner(
                _networkManager,
                _characterPrefab,
                spawnPointRotation,
                arena,
                _predictionSettingsSender,
                _movementValidator,
                _movementRules
            );
        }

        private static ArenaSpawnPoints FindSpawnPoints(Scene arena)
        {
            // Only the roots of the arena FishNet just loaded are looked at, not every loaded object.
            foreach (GameObject root in arena.GetRootGameObjects())
            {
                if (root.TryGetComponent(out ArenaSpawnPoints spawnPoints))
                {
                    return spawnPoints;
                }
            }

            return null;
        }

        private static void Quit(IEnumerable<string> errors, int exitCode)
        {
            foreach (string error in errors)
            {
                Debug.LogError(error);
            }

            Application.Quit(exitCode);
        }
    }
}
