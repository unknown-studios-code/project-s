using System;
using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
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
    /// characters' animation, sound, swing and tint views off, and quits with an error code when its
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
        private NetworkCharacterSpawns _characterSpawns;
        private CharacterRoster _roster;
        private BotController _botController;
        private LocalCharacterBinder _characterBinder;
        private LocalHitFeedback _hitFeedback;

        /// <summary>Gets the character the local player owns; null while there is none.</summary>
        public PlayerCharacter OwnedCharacter => _roster?.Mine;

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

            // Created before connecting, so no character spawns before the roster listens.
            _characterSpawns = new NetworkCharacterSpawns(clientManager);
            _roster = new CharacterRoster(_characterSpawns);
            _roster.CharacterJoined += OnRosterCharacterJoined;

            TimeManager timeManager = _networkManager.TimeManager;
            ICharacterInputProvider input = IsBot ? StartBot(clientManager) : _playerInput;
            _characterBinder = new LocalCharacterBinder(_roster, timeManager, input, _cameraRig);
            _hitFeedback = IsBot ? null : new LocalHitFeedback(_roster, timeManager, _hitCameraShake);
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
            _networkManager.ClientManager.OnClientConnectionState -= OnLocalClientConnectionState;
            _characterBinder.Dispose();
            _characterBinder = null;
            _hitFeedback?.Dispose();
            _hitFeedback = null;
            _botController?.Dispose();
            _botController = null;
            _roster.CharacterJoined -= OnRosterCharacterJoined;
            _roster.Dispose();
            _roster = null;
            _characterSpawns.Dispose();
            _characterSpawns = null;
        }

        private BotInputSource StartBot(ClientManager clientManager)
        {
            // FishNet applies the client's frame rate when the connection starts.
            clientManager.SetFrameRate(_networkManager.TimeManager.TickRate);

            var input = new BotInputSource();
            _botController = new BotController(_roster, _networkManager.TimeManager, _commandLine.Bot, input);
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

        private void OnRosterCharacterJoined(RosterMember member)
        {
            if (!IsBot)
            {
                return;
            }

            // A bot shows nothing, so every character's animation, sounds, slash and tint stay off.
            DisableView<CharacterAnimationView>(member.Character);
            DisableView<CharacterSoundView>(member.Character);
            DisableView<AudioSource>(member.Character);
            DisableView<SwingView>(member.Character);
            DisableView<CharacterTintView>(member.Character);
        }

        private void QuitIfBot(int exitCode)
        {
            if (IsBot)
            {
                Application.Quit(exitCode);
            }
        }

        private static void DisableView<T>(PlayerCharacter character)
            where T : Behaviour
        {
            if (character.TryGetComponent(out T view))
            {
                view.enabled = false;
            }
        }
    }
}
