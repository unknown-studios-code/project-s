using ProjectS.Server.Metrics;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>A clock that moves only when the test advances it, in milliseconds.</summary>
    internal sealed class FakeTimestampProvider : ITimestampProvider
    {
        private long _timestamp;

        public long UnitsPerSecond => 1000;

        public long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(long milliseconds)
        {
            _timestamp += milliseconds;
        }
    }
}
