using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class SwingClipTimeTests
    {
        private const float Tolerance = 0.0001f;

        // The same clip marks for a quick swing and a slow one: only the ticks they fall on differ.
        [TestCase(8u, 3u, 11u, 0f, 0f)]
        [TestCase(8u, 3u, 11u, 4f, SwingClipTime.StrikeMark / 2f)]
        [TestCase(8u, 3u, 11u, 8f, SwingClipTime.StrikeMark)]
        [TestCase(8u, 3u, 11u, 11f, SwingClipTime.ActiveEndMark)]
        [TestCase(8u, 3u, 11u, 22f, 1f)]
        [TestCase(17u, 4u, 6u, 0f, 0f)]
        [TestCase(17u, 4u, 6u, 17f, SwingClipTime.StrikeMark)]
        [TestCase(17u, 4u, 6u, 21f, SwingClipTime.ActiveEndMark)]
        [TestCase(17u, 4u, 6u, 27f, 1f)]
        public void GetNormalizedTime_PhaseBoundary_IsItsClipMark(
            uint windupTicks,
            uint activeTicks,
            uint recoveryTicks,
            float elapsedTicks,
            float expected
        )
        {
            // GIVEN
            var timings = new AttackTimings(windupTicks, activeTicks, recoveryTicks, cooldownTicks: 40);

            // WHEN
            float clipTime = SwingClipTime.GetNormalizedTime(timings, elapsedTicks);

            // THEN
            Assert.That(
                clipTime,
                Is.EqualTo(expected).Within(Tolerance),
                "The blade must cross the front as the hitbox opens, whatever timings the server sends."
            );
        }

        [Test]
        public void GetNormalizedTime_FractionOfATick_MovesTheClipBetweenTicks()
        {
            // GIVEN
            var timings = new AttackTimings(8, 3, 11, 30);

            // WHEN
            float clipTime = SwingClipTime.GetNormalizedTime(timings, 4.5f);

            // THEN
            Assert.That(
                clipTime,
                Is.EqualTo(SwingClipTime.StrikeMark * 4.5f / 8f).Within(Tolerance),
                "A swing that moved only on ticks would stutter above 30 frames a second."
            );
        }

        [Test]
        public void GetNormalizedTime_WholeSwing_NeverGoesBack()
        {
            // GIVEN
            var timings = new AttackTimings(17, 3, 11, 40);
            float[] clipTimes = new float[64];

            // WHEN
            for (int i = 0; i < clipTimes.Length; i++)
            {
                clipTimes[i] = SwingClipTime.GetNormalizedTime(timings, i * 0.5f);
            }

            // THEN
            Assert.That(clipTimes, Is.Ordered.Ascending, "The blade must never travel back during a swing.");
        }

        [Test]
        public void GetNormalizedTime_AfterTheRecovery_StaysAtTheEnd()
        {
            // GIVEN
            var timings = new AttackTimings(8, 3, 11, 30);

            // WHEN
            float clipTime = SwingClipTime.GetNormalizedTime(timings, 500f);

            // THEN
            Assert.That(clipTime, Is.EqualTo(1f), "A finished swing must not start again.");
        }
    }
}
