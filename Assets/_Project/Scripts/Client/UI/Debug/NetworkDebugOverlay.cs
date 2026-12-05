using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// Shows the client's connection state, round trip and tick in development builds. It sits on a client-only
    /// object of the bootstrap scene and wires itself to the NetworkManager there; no client code references it.
    /// </summary>
    public sealed class NetworkDebugOverlay : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The UIDocument that shows the network debug overlay's layout.")]
        private UIDocument _document;

        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        private NetworkDebugPresenter _presenter;

        private void OnEnable()
        {
            _presenter = new NetworkDebugPresenter(new NetworkDebugView(_document.rootVisualElement));
            _presenter.ShowConnectionState(
                _networkManager.ClientManager.Started ? LocalConnectionState.Started : LocalConnectionState.Stopped
            );

            _networkManager.ClientManager.OnClientConnectionState += OnLocalClientConnectionState;
            _networkManager.TimeManager.OnRoundTripTimeUpdated += OnTimeManagerRoundTripTimeUpdated;
        }

        private void OnDisable()
        {
            _networkManager.ClientManager.OnClientConnectionState -= OnLocalClientConnectionState;
            _networkManager.TimeManager.OnRoundTripTimeUpdated -= OnTimeManagerRoundTripTimeUpdated;
        }

        private void OnLocalClientConnectionState(ClientConnectionStateArgs args)
        {
            _presenter.ShowConnectionState(args.ConnectionState);
        }

        private void OnTimeManagerRoundTripTimeUpdated(long roundTripTime)
        {
            _presenter.ShowRoundTripTime(roundTripTime);

            // The tick follows each ping (once a second by default), so no label text is built on every tick.
            _presenter.ShowTick(_networkManager.TimeManager.Tick);
        }
    }
}
