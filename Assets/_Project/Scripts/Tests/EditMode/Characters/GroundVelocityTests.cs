using NUnit.Framework;
using ProjectS.Client.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class GroundVelocityTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float RunMetersPerSecond = 5f;
        private const float Tolerance = 0.05f;

        // Running along world Z: a character facing it runs forward, one facing world X runs to its left.
        [TestCase(0f, 0f, 1f)]
        [TestCase(90f, -1f, 0f)]
        [TestCase(180f, 0f, -1f)]
        [TestCase(270f, 1f, 0f)]
        public void GetRelativeTo_RunningAlongWorldZ_IsTheDirectionTheBodySeesItselfRun(
            float yawDegrees,
            float expectedRight,
            float expectedForward
        )
        {
            // GIVEN
            GroundVelocity velocity = Run(Vector3.forward);

            // WHEN
            Vector2 relative = velocity.GetRelativeTo(yawDegrees) / RunMetersPerSecond;

            // THEN
            Assert.That(relative.x, Is.EqualTo(expectedRight).Within(Tolerance), "The legs would run sideways.");
            Assert.That(relative.y, Is.EqualTo(expectedForward).Within(Tolerance), "The legs would run the wrong way.");
        }

        [Test]
        public void GetRelativeTo_StandingStill_IsZero()
        {
            // GIVEN
            var velocity = new GroundVelocity(Vector3.one);

            // WHEN
            velocity.MoveTo(Vector3.one, FrameSeconds);

            // THEN
            Assert.That(velocity.GetRelativeTo(30f), Is.EqualTo(Vector2.zero), "A standing character must not run.");
        }

        [Test]
        public void MoveTo_Teleport_StandsStill()
        {
            // GIVEN
            GroundVelocity velocity = Run(Vector3.forward);

            // WHEN
            velocity.MoveTo(new Vector3(12f, 0f, -12f), FrameSeconds);

            // THEN
            Assert.That(
                velocity.GetRelativeTo(0f),
                Is.EqualTo(Vector2.zero),
                "A respawn is not a run: the legs must not race for a frame."
            );
        }

        [Test]
        public void MoveTo_OneFrameCorrection_BarelyMovesTheLegs()
        {
            // GIVEN
            var velocity = new GroundVelocity(Vector3.zero);

            // WHEN
            velocity.MoveTo(Vector3.right * 0.02f, FrameSeconds);

            // THEN
            Assert.That(
                velocity.GetRelativeTo(0f).magnitude,
                Is.LessThan(0.02f / FrameSeconds / 2f),
                "A small correction from the server must not make a standing character step."
            );
        }

        [Test]
        public void MoveTo_NoTimePassed_KeepsTheVelocity()
        {
            // GIVEN
            GroundVelocity velocity = Run(Vector3.forward);
            Vector2 before = velocity.GetRelativeTo(0f);

            // WHEN
            velocity.MoveTo(Vector3.zero, 0f);

            // THEN
            Assert.That(velocity.GetRelativeTo(0f), Is.EqualTo(before), "A paused frame must not stop the run.");
        }

        [Test]
        public void HoldAt_RanWhileThePoseWasPaused_KeepsTheSpeedOfTheRun()
        {
            // GIVEN
            GroundVelocity velocity = Run(Vector3.forward);
            Vector2 before = velocity.GetRelativeTo(0f);
            Vector3 position = Vector3.forward * (RunMetersPerSecond * (1f + 0.08f));

            // WHEN
            velocity.HoldAt(position);
            velocity.MoveTo(position + (Vector3.forward * (RunMetersPerSecond * FrameSeconds)), FrameSeconds);

            // THEN
            Assert.That(
                Vector2.Distance(velocity.GetRelativeTo(0f), before),
                Is.LessThan(Tolerance),
                "The ground covered during a pause must not make the legs race for a frame after it."
            );
        }

        private static GroundVelocity Run(Vector3 direction)
        {
            var velocity = new GroundVelocity(Vector3.zero);
            for (int frame = 1; frame <= 60; frame++)
            {
                velocity.MoveTo(direction * (RunMetersPerSecond * FrameSeconds * frame), FrameSeconds);
            }

            return velocity;
        }
    }
}
