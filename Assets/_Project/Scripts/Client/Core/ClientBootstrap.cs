using System;
using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Client.Audio;
using ProjectS.Client.Bots;
using ProjectS.Client.Characters;
using ProjectS.Client.Combat;
using ProjectS.Client.Input;
using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Client.Core
{
    /// <summary>
    /// The client's composition root: binds the local player's input and camera to the character the player owns,
    /// then connects to the server its command line names. FishNet then loads the arena the server loaded.
    /// </summary>
    /// <remarks>
    /// With <c>-bot</c> the character reads a <see cref="BotInputSource"/> instead of the player's devices, and the
    /// client spends its time on the netcode: it runs at the tick rate, leaves the camera rig, the hit feedback and the
    /// characters' animation, sound, swing, hit flash and dodge views off, and quits with an error code when its
    /// connection stops, since a bot never reconnects. Release builds carry no debug UI; in the Editor and development
    /// builds a bot keeps it.
    /// </remarks>
    public sealed class ClientBootstrap : MonoBehaviour
    {
        private const int InvalidCommandLineExitCode = 1;
        private const int ConnectionStoppedExitCode = 2;

        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        [SerializeField]
        [Tooltip("The local player's input, read by the character the player owns.")]
        private PlayerInputSource _playerInput;

        [SerializeField]
        [Tooltip("The camera rig that follows the character the player owns.")]
        private CharacterCameraRig _cameraRig;

        [SerializeField]
        [Tooltip("What shakes that camera when the player deals or takes a hit.")]
        private HitCameraShake _hitCameraShake;

        private ClientCommandLine _commandLine;
        private BotController _botController;
        private LocalCharacterBinder _characterBinder;
        private LocalHitFeedback _hitFeedback;

        private bool IsBot => _commandLine.Bot.IsEnabled;

        private void Awake()
        {
            _commandLine = ClientCommandLine.Parse(Environment.GetCommandLineArgs());
            if (IsBot)
            {
                // Switched off before they first enable: a bot reads no devices and follows nothing with a camera.
                _playerInput.enabled = false;
                _cameraRig.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            ClientManager clientManager = _networkManager.ClientManager;
            clientManager.OnClientConnectionState += OnLocalClientConnectionState;
            ICharacterInputProvider input = IsBot ? StartBot(clientManager) : _playerInput;

            // Bound before connecting, so the settings the server sends on arrival are not missed.
            _characterBinder = new LocalCharacterBinder(clientManager, input, _cameraRig);
            _hitFeedback = IsBot ? null : new LocalHitFeedback(clientManager, _hitCameraShake);
        }

        private void Start()
        {
            if (!_commandLine.IsValid)
            {
                Debug.LogError(_commandLine.Error);
                QuitIfBot(InvalidCommandLineExitCode);
                return;
            }

            _networkManager.ClientManager.StartConnection(_commandLine.Address, _commandLine.Port);
        }

        private void OnDisable()
        {
            ClientManager clientManager = _networkManager.ClientManager;
            clientManager.OnClientConnectionState -= OnLocalClientConnectionState;
            clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _characterBinder.Dispose();
            _characterBinder = null;
            _hitFeedback?.Dispose();
            _hitFeedback = null;
            _botController?.Dispose();
            _botController = null;
        }

        private BotInputSource StartBot(ClientManager clientManager)
        {
            // FishNet applies the client's frame rate when the connection starts.
            clientManager.SetFrameRate(_networkManager.TimeManager.TickRate);
            clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;

            var input = new BotInputSource();
            _botController = new BotController(clientManager, _commandLine.Bot, input);
            return input;
        }

        private void OnLocalClientConnectionState(ClientConnectionStateArgs args)
        {
            if (!IsBot)
            {
                return;
            }

            // The load-test launcher counts the bots whose log has this line and whose process still runs.
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                Debug.Log(FormattableString.Invariant($"Bot connected to {_commandLine.Address}:{_commandLine.Port}."));
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                Debug.LogError(
                    FormattableString.Invariant(
                        $"Bot disconnected from {_commandLine.Address}:{_commandLine.Port}; it quits, as a bot never reconnects."
                    )
                );
                Application.Quit(ConnectionStoppedExitCode);
            }
        }

        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            // A bot shows nothing, so every character's animation, sounds, slash, hit flash and dodge tint stay off.
            DisableView<CharacterAnimationView>(spawned);
            DisableView<CharacterSoundView>(spawned);
            DisableView<AudioSource>(spawned);
            DisableView<SwingView>(spawned);
            DisableView<HitFlashView>(spawned);
            DisableView<DodgeView>(spawned);
        }

        private void QuitIfBot(int exitCode)
        {
            if (IsBot)
            {
                Application.Quit(exitCode);
            }
        }

        private static void DisableView<T>(NetworkObject spawned)
            where T : Behaviour
        {
            if (spawned.TryGetComponent(out T view))
            {
                view.enabled = false;
            }
        }
    }
}
