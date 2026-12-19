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

        // Only an enabled simulator in a release build is ignored: the Editor and development builds run it.
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        public void IsIgnoredBy_EnabledOrNotInEachBuild_IsTrueOnlyForAnEnabledReleaseBuild(
            bool isEnabled,
            bool isDebugBuild,
            bool expected
        )
        {
            // GIVEN
            var config = new LatencySimulationConfig { IsEnabled = isEnabled, RoundTripMilliseconds = 150 };

            // WHEN
            bool isIgnored = config.IsIgnoredBy(isDebugBuild);

            // THEN
            Assert.That(
                isIgnored,
                Is.EqualTo(expected),
                "A release server build must warn that its enabled latency simulation does nothing, and only then."
            );
        }
    }
}
