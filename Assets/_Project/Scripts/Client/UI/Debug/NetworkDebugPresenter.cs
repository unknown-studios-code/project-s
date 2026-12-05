using System;
using System.Globalization;
using FishNet.Transporting;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>Decides what the network debug overlay shows for the client's connection, round trip and tick.</summary>
    internal sealed class NetworkDebugPresenter
    {
        private const string NoValue = "--";
        private const string MillisecondsSuffix = " ms";

        private readonly INetworkDebugView _view;

        public NetworkDebugPresenter(INetworkDebugView view)
        {
            _view = view;
        }

        public void ShowConnectionState(LocalConnectionState state)
        {
            _view.ShowConnectionState(NameOf(state));

            if (state != LocalConnectionState.Started)
            {
                _view.ShowRoundTripTime(NoValue);
                _view.ShowTick(NoValue);
            }
        }

        public void ShowRoundTripTime(long milliseconds)
        {
            _view.ShowRoundTripTime(milliseconds.ToString(CultureInfo.InvariantCulture) + MillisecondsSuffix);
        }

        public void ShowTick(uint tick)
        {
            _view.ShowTick(tick.ToString(CultureInfo.InvariantCulture));
        }

        private static string NameOf(LocalConnectionState state)
        {
            return state switch
            {
                LocalConnectionState.Starting => "Connecting",
                LocalConnectionState.Started => "Connected",
                LocalConnectionState.Stopping => "Disconnected",
                LocalConnectionState.Stopped => "Disconnected",
                _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown connection state."),
            };
        }
    }
}
