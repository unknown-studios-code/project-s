using System;
using NUnit.Framework;
using ProjectS.Simulation.Core;

namespace ProjectS.Tests.EditMode.Core
{
    public class TickDurationTests
    {
        private const int ThirtyTicksPerSecond = 30;

        [TestCase(300, 9u)]
        [TestCase(350, 11u)]
        [TestCase(0, 0u)]
        public void FromMilliseconds_AtThirtyTicksPerSecond_RoundsUpToWholeTicks(int milliseconds, uint expected)
        {
            // GIVEN

            // WHEN
            uint ticks = TickDuration.FromMilliseconds(milliseconds, ThirtyTicksPerSecond);

            // THEN
            Assert.That(
                ticks,
                Is.EqualTo(expected),
                "A configured duration must last at least as long in ticks: a partial tick counts as a whole one."
            );
        }

        [Test]
        public void FromMilliseconds_NegativeDuration_IsRejected()
        {
            // GIVEN
            const int negativeMilliseconds = -1;

            // WHEN
            static void convertNegativeDuration() =>
                TickDuration.FromMilliseconds(negativeMilliseconds, ThirtyTicksPerSecond);

            // THEN
            Assert.That(
                convertNegativeDuration,
                Throws.TypeOf<ArgumentOutOfRangeException>(),
                "A negative duration is a config error and must not turn into a huge tick count."
            );
        }
    }
}
