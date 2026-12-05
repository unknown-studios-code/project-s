using NUnit.Framework;
using ProjectS.Server.Configuration;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class LatencySimulationConfigTests
    {
        private const double ThirtyTicksPerSecond = 1d / 30d;

        [TestCase(150, 117L)]
        [TestCase(30, 0L)]
        [TestCase(0, 0L)]
        public void ToSimulatorLatencyMilliseconds_RoundTripAtThirtyTicks_SubtractsOneTickDownToZero(
            int roundTripMilliseconds,
            long expected
        )
        {
            // GIVEN
            var config = new LatencySimulationConfig
            {
                IsEnabled = true,
                RoundTripMilliseconds = roundTripMilliseconds,
            };

            // WHEN
            long latency = config.ToSimulatorLatencyMilliseconds(ThirtyTicksPerSecond);

            // THEN
            Assert.That(
                latency,
                Is.EqualTo(expected),
                "The server's simulator latency must be the target round trip less the tick the ping already counts."
            );
        }
    }
}
