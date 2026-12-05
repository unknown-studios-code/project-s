using System.Diagnostics;

namespace ProjectS.Server.Metrics
{
    /// <summary>Reads the high-resolution <see cref="Stopwatch"/> clock, without allocating.</summary>
    internal sealed class StopwatchTimestampProvider : ITimestampProvider
    {
        public long UnitsPerSecond => Stopwatch.Frequency;

        public long GetTimestamp()
        {
            return Stopwatch.GetTimestamp();
        }
    }
}
