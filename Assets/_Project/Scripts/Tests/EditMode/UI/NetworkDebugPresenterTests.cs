using FishNet.Transporting;
using NUnit.Framework;
using ProjectS.Client.UI.Debug;

namespace ProjectS.Tests.EditMode.UI
{
    public class NetworkDebugPresenterTests
    {
        [TestCase(LocalConnectionState.Started, "Connected")]
        [TestCase(LocalConnectionState.Stopped, "Disconnected")]
        public void ShowConnectionState_ClientState_ShowsConnectedOrDisconnected(
            LocalConnectionState state,
            string expected
        )
        {
            // GIVEN
            var view = new FakeNetworkDebugView();
            var presenter = new NetworkDebugPresenter(view);

            // WHEN
            presenter.ShowConnectionState(state);

            // THEN
            Assert.That(view.ConnectionState, Is.EqualTo(expected), $"A {state} client must read {expected}.");
        }

        [Test]
        public void ShowRoundTripTime_Milliseconds_ShowsWholeMilliseconds()
        {
            // GIVEN
            var view = new FakeNetworkDebugView();
            var presenter = new NetworkDebugPresenter(view);

            // WHEN
            presenter.ShowRoundTripTime(150L);

            // THEN
            Assert.That(view.RoundTripTime, Is.EqualTo("150 ms"), "The round trip must read in whole milliseconds.");
        }

        [Test]
        public void ShowConnectionState_Disconnected_ClearsTheRoundTripTime()
        {
            // GIVEN
            var view = new FakeNetworkDebugView();
            var presenter = new NetworkDebugPresenter(view);
            presenter.ShowRoundTripTime(150L);

            // WHEN
            presenter.ShowConnectionState(LocalConnectionState.Stopped);

            // THEN
            Assert.That(view.RoundTripTime, Is.EqualTo("--"), "A disconnected client has no round trip to show.");
        }

        private sealed class FakeNetworkDebugView : INetworkDebugView
        {
            public string ConnectionState { get; private set; }

            public string RoundTripTime { get; private set; }

            public string Tick { get; private set; }

            public void ShowConnectionState(string text)
            {
                ConnectionState = text;
            }

            public void ShowRoundTripTime(string text)
            {
                RoundTripTime = text;
            }

            public void ShowTick(string text)
            {
                Tick = text;
            }
        }
    }
}
