using NUnit.Framework;
using ProjectS.Client.Combat;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class DealtHitDetectorTests
    {
        private const int Target = 7;
        private const int OtherTarget = 8;
        private const uint HitboxOpenTick = 100;
        private const uint AnswerTicks = 9;
        private const float ReachMeters = 2f;
        private const float RadiusMeters = 1f;
        private const float BodyRadiusMeters = 0.35f;

        private DealtHitDetector _detector;

        [SetUp]
        public void SetUp()
        {
            var slash = new Bounds(new Vector3(0f, 1f, ReachMeters), 2f * RadiusMeters * Vector3.one);
            _detector = new DealtHitDetector(new SwingFootprint(slash, BodyRadiusMeters));
        }

        // Along the swing: a body touches the hitbox from 0.65 m to 3.35 m away, and the margin adds 0.3 m at each end.
        [TestCase(0.3f, false)]
        [TestCase(0.4f, true)]
        [TestCase(2f, true)]
        [TestCase(3.6f, true)]
        [TestCase(3.7f, false)]
        public void TryClaimHit_TargetAtADistanceInFront_IsMineUpToTheMargin(float distanceMeters, bool isExpected)
        {
            // GIVEN
            _detector.SeeTarget(Swing(aimDegrees: 0f), Target, Vector3.forward * distanceMeters);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(
                isMine,
                Is.EqualTo(isExpected),
                "The hit is mine when the body was in or just beside my hitbox."
            );
        }

        [Test]
        public void TryClaimHit_TargetAFewCentimetersOutsideTheHitbox_IsMine()
        {
            // GIVEN
            const float outsideMeters = 0.06f;
            const float distanceMeters = ReachMeters + RadiusMeters + BodyRadiusMeters + outsideMeters;
            _detector.SeeTarget(Swing(aimDegrees: 0f), Target, Vector3.forward * distanceMeters);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.True, "The server can land a hit that my screen shows as a near miss while I run.");
        }

        [TestCase(90f, true)]
        [TestCase(-90f, false)]
        [TestCase(0f, false)]
        public void TryClaimHit_TargetToTheRight_IsMineWhenTheSwingWasAimedThere(float aimDegrees, bool isExpected)
        {
            // GIVEN
            _detector.SeeTarget(Swing(aimDegrees), Target, Vector3.right * ReachMeters);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.EqualTo(isExpected), "The hitbox lies where the attack was aimed.");
        }

        [TestCase(HitboxOpenTick, true)]
        [TestCase(HitboxOpenTick + AnswerTicks, true)]
        [TestCase(HitboxOpenTick + AnswerTicks + 1, false)]
        public void TryClaimHit_HealthDropsAfterTheHitboxOpened_IsMineUntilTheAnswerIsDue(uint tick, bool isExpected)
        {
            // GIVEN
            SeeInFront(Target);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, tick, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.EqualTo(isExpected), "Health lost after the answer was due belongs to another hit.");
        }

        [Test]
        public void TryClaimHit_NoSwing_IsSomeoneElsesHit()
        {
            // GIVEN

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, HitboxOpenTick, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.False, "Another player's hit must not shake my camera.");
        }

        [Test]
        public void TryClaimHit_TwoTargetsInTheHitbox_AreBothMine()
        {
            // GIVEN
            SeeInFront(Target);
            SeeInFront(OtherTarget);

            // WHEN
            bool isFirstMine = _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);
            bool isSecondMine = _detector.TryClaimHit(OtherTarget, HitboxOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(new[] { isFirstMine, isSecondMine }, Is.All.True, "One swing hits everyone it touches.");
        }

        [Test]
        public void TryClaimHit_SecondLossInTheSameSwing_IsSomeoneElsesHit()
        {
            // GIVEN
            SeeInFront(Target);
            _detector.TryClaimHit(Target, HitboxOpenTick + 4, AnswerTicks);
            SeeInFront(Target);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.False, "A swing hits each character once.");
        }

        [Test]
        public void TryClaimHit_AfterASecondSwing_IsMineAgain()
        {
            // GIVEN
            const uint secondOpenTick = HitboxOpenTick + 33;
            SeeInFront(Target);
            _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks);
            var second = new ShownSwing(startTick: 116, secondOpenTick, new Pose(Vector3.zero, Quaternion.identity));
            _detector.SeeTarget(second, Target, Vector3.forward * ReachMeters);

            // WHEN
            bool isMine = _detector.TryClaimHit(Target, secondOpenTick + 5, AnswerTicks);

            // THEN
            Assert.That(isMine, Is.True, "Each of my swings can hit the same character.");
        }

        [Test]
        public void Forget_TargetLeftAndItsIdWasReused_IsNotMine()
        {
            // GIVEN
            SeeInFront(Target);

            // WHEN
            _detector.Forget(Target);

            // THEN
            Assert.That(
                _detector.TryClaimHit(Target, HitboxOpenTick + 5, AnswerTicks),
                Is.False,
                "FishNet gives the ID of a character that left to the next one."
            );
        }

        private void SeeInFront(int target)
        {
            _detector.SeeTarget(Swing(aimDegrees: 0f), target, Vector3.forward * ReachMeters);
        }

        private static ShownSwing Swing(float aimDegrees)
        {
            var pose = new Pose(Vector3.zero, Quaternion.Euler(0f, aimDegrees, 0f));
            return new ShownSwing(startTick: 83, HitboxOpenTick, pose);
        }
    }
}
