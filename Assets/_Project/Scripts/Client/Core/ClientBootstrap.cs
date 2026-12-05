using System;
using FishNet.Managing;
using ProjectS.Client.Characters;
using ProjectS.Client.Input;
using UnityEngine;

namespace ProjectS.Client.Core
{
    /// <summary>
    /// The client's composition root: binds the local player's input and camera to the character the player owns,
    /// then connects to the server its command line names. FishNet then loads the arena the server loaded.
    /// </summary>
    public sealed class ClientBootstrap : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        [SerializeField]
        [Tooltip("The local player's input, read by the character the player owns.")]
        private PlayerInputSource _playerInput;

        [SerializeField]
        [Tooltip("The camera rig that follows the character the player owns.")]
        private CharacterCameraRig _cameraRig;

        private LocalCharacterBinder _characterBinder;

        private void OnEnable()
        {
            // Bound before connecting, so the settings the server sends on arrival are not missed.
            _characterBinder = new LocalCharacterBinder(_networkManager.ClientManager, _playerInput, _cameraRig);
        }

        private void Start()
        {
            var commandLine = ClientCommandLine.Parse(Environment.GetCommandLineArgs());

            if (!commandLine.IsValid)
            {
                Debug.LogError(commandLine.Error);
                return;
            }

            _networkManager.ClientManager.StartConnection(commandLine.Address, commandLine.Port);
        }

        private void OnDisable()
        {
            _characterBinder.Dispose();
            _characterBinder = null;
        }
    }
}
