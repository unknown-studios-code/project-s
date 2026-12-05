using System;
using FishNet.Managing;
using UnityEngine;

namespace ProjectS.Client.Core
{
    /// <summary>
    /// Connects the client to the server its command line names. FishNet then loads the arena the server loaded.
    /// </summary>
    public sealed class ClientBootstrap : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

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
    }
}
