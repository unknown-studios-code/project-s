using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Characters;

namespace ProjectS.Tests.EditMode.Characters
{
    public class PoseHoldTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float HoldSeconds = 0.08f;
        private const float Tolerance = 0.0001f;

        [Test]
        public void IsHeld_DuringAHit_LastsAsLongAsTheHitAsked()
        {
            // GIVEN
            var hold = new PoseHold(0f);

            // WHEN
            float[] shown = Play(ref hold, hits: new[] { 0 }, frames: 60);

            // THEN
            int heldFrames = shown.Skip(1).Zip(shown, (next, previous) => next - previous).Count(step => step == 0f);
            Assert.That(
                heldFrames * FrameSeconds,
                Is.EqualTo(HoldSeconds).Within(FrameSeconds),
                "The pose must pause for the time the hit asked for, to the frame."
            );
        }

        [Test]
        public void LagSeconds_AfterAHit_IsMadeUpWithoutAJump()
        {
            // GIVEN
            var hold = new PoseHold(0f);

            // WHEN
            float[] shown = Play(ref hold, hits: new[] { 0 }, frames: 60);

            // THEN
            IEnumerable<float> steps = shown.Skip(1).Zip(shown, (next, previous) => next - previous);
            Assert.That(steps, Is.All.InRange(0f, (2f * FrameSeconds) + Tolerance), "The pose popped forward or back.");
            Assert.That(shown.Last(), Is.EqualTo(TimeOf(60)).Within(Tolerance), "The pose never caught up.");
        }

        [Test]
        public void LagSeconds_AfterAHit_IsGoneAsFastAsItGrew()
        {
            // GIVEN
            var hold = new PoseHold(0f);

            // WHEN
            float[] shown = Play(ref hold, hits: new[] { 0 }, frames: 60);

            // THEN
            int caughtUp = shown
                .Select((time, frame) => (time, frame))
                .Last(pose => TimeOf(pose.frame) - pose.time > Tolerance)
                .frame;
            Assert.That(
                TimeOf(caughtUp),
                Is.EqualTo(2f * HoldSeconds).Within(2f * FrameSeconds),
                "The swing must be back on the server's time soon after the pause."
            );
        }

        [Test]
        public void Start_AgainDuringAHold_ExtendsItInsteadOfAddingUp()
        {
            // GIVEN
            var hold = new PoseHold(0f);
            hold.Start(now: 0f, HoldSeconds);

            // WHEN
            hold.Start(now: HoldSeconds / 2f, HoldSeconds);

            // THEN
            hold.AdvanceTo((1.5f * HoldSeconds) - Tolerance);
            Assert.That(hold.IsHeld, Is.True, "The second hit must hold the pose for as long as the first did.");
            hold.AdvanceTo((1.5f * HoldSeconds) + Tolerance);
            Assert.That(hold.IsHeld, Is.False, "Two hits must not add their pauses up.");
        }

        [Test]
        public void LagSeconds_HitOnEveryFrame_NeverPassesTheMaximumAndKeepsMoving()
        {
            // GIVEN
            var hold = new PoseHold(0f);
            const int frames = 600;

            // WHEN
            float[] shown = Play(ref hold, Enumerable.Range(0, frames).ToArray(), frames);

            // THEN
            float worst = shown.Select((time, frame) => TimeOf(frame) - time).Max();
            Assert.That(
                worst,
                Is.LessThanOrEqualTo(PoseHold.MaximumLagSeconds + Tolerance),
                "A character everyone hits at once must not freeze: its pose follows the server closely."
            );
        }

        // Plays frames with a hit at the start of some, and returns the time each frame shows the pose of.
        private static float[] Play(ref PoseHold hold, int[] hits, int frames)
        {
            float[] shown = new float[frames + 1];
            for (int frame = 0; frame <= frames; frame++)
            {
                if (hits.Contains(frame - 1))
                {
                    hold.Start(TimeOf(frame), HoldSeconds);
                }

                hold.AdvanceTo(TimeOf(frame));
                shown[frame] = TimeOf(frame) - hold.LagSeconds;
            }

            return shown;
        }

        private static float TimeOf(int frame)
        {
            return frame * FrameSeconds;
        }
    }
}
