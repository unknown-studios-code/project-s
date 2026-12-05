using ProjectS.Server.Metrics;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>Traffic totals the test sets, as if the transport had carried those bytes.</summary>
    internal sealed class FakeTrafficCounter : ITrafficCounter
    {
        public long SentBytes { get; set; }

        public long ReceivedBytes { get; set; }
    }
}
