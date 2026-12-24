using NUnit.Framework;
using ProjectS.Client.Audio;

namespace ProjectS.Tests.EditMode.Audio
{
    public class SwingSoundTimingTests
    {
        private const float PeakSeconds = 0.12f;
        private const float Tolerance = 0.0001f;

        [TestCase(0.55f)]
        [TestCase(1.5f)]
        [TestCase(PeakSeconds)]
        [TestCase(0.05f)]
        public void StartSeconds_AnyWindup_PutsThePeakOnTheBladeComingThrough(float windupSeconds)
        {
            // GIVEN

            // WHEN
            var timing = new SwingSoundTiming(windupSeconds, PeakSeconds);

            // THEN
            Assert.That(timing.StartSeconds, Is.GreaterThanOrEqualTo(-Tolerance), "It cannot start before the attack.");
            Assert.That(
                timing.StartSeconds + (PeakSeconds / timing.Pitch),
                Is.EqualTo(windupSeconds).Within(Tolerance),
                "The whoosh must be loudest as the Windup ends."
            );
        }

        [TestCase(0.55f)]
        [TestCase(PeakSeconds)]
        public void Pitch_WindupLongEnough_IsTheClipsOwn(float windupSeconds)
        {
            // GIVEN

            // WHEN
            var timing = new SwingSoundTiming(windupSeconds, PeakSeconds);

            // THEN
            Assert.That(
                timing.Pitch,
                Is.EqualTo(1f),
                "Only a Windup shorter than the clip's rise may change its pitch."
            );
        }
    }
}
