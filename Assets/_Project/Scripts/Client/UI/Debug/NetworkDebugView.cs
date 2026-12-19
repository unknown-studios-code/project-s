using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>The labels of the network debug overlay's layout, queried once when the overlay is built.</summary>
    internal sealed class NetworkDebugView : INetworkDebugView
    {
        private const string ConnectionStateName = "connection-state";
        private const string RoundTripTimeName = "round-trip-time";
        private const string TickName = "tick";

        private readonly Label _connectionStateLabel;
        private readonly Label _roundTripTimeLabel;
        private readonly Label _tickLabel;

        public NetworkDebugView(VisualElement root)
        {
            _connectionStateLabel = root.Q<Label>(ConnectionStateName);
            _roundTripTimeLabel = root.Q<Label>(RoundTripTimeName);
            _tickLabel = root.Q<Label>(TickName);
        }

        public void ShowConnectionState(string text)
        {
            _connectionStateLabel.text = text;
        }

        public void ShowRoundTripTime(string text)
        {
            _roundTripTimeLabel.text = text;
        }

        public void ShowTick(string text)
        {
            _tickLabel.text = text;
        }
    }
}
