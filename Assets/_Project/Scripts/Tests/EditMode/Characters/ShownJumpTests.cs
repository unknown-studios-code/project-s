using NUnit.Framework;
using ProjectS.Client.Characters;

namespace ProjectS.Tests.EditMode.Characters
{
    public class ShownJumpTests
    {
        private const float Ground = 0.08f;

        [Test]
        public void MoveTo_MovementInTheAirBeforeTheBodyRises_IsNotInTheAirYet()
        {
            // GIVEN
            var jump = new ShownJump(Ground);

            // WHEN
            jump.MoveTo(Ground, landedHeight: null, nowSeconds: 1f);

            // THEN
            Assert.That(jump.IsInAir, Is.False, "The legs must not tuck while the body still stands on screen.");
        }

        [Test]
        public void MoveTo_BodyRises_CountsFromTheFrameItLeftTheGround()
        {
            // GIVEN
            var jump = new ShownJump(Ground);
            jump.MoveTo(Ground, landedHeight: null, nowSeconds: 1f);

            // WHEN
            jump.MoveTo(Ground + 0.3f, landedHeight: null, nowSeconds: 1.1f);
            jump.MoveTo(Ground + 0.9f, landedHeight: null, nowSeconds: 1.3f);

            // THEN
            Assert.That(jump.IsInAir, Is.True, "A body off the ground must be shown jumping.");
            Assert.That(
                jump.GetSecondsInAir(1.3f),
                Is.EqualTo(0.2f).Within(0.001f),
                "The pose must follow the body on screen, not the movement that ran ahead of it."
            );
        }

        [Test]
        public void MoveTo_MovementLandedBeforeTheBody_StaysInTheAirUntilTheBodyIsDown()
        {
            // GIVEN
            var jump = new ShownJump(Ground);
            jump.MoveTo(Ground + 0.5f, landedHeight: null, nowSeconds: 1f);

            // WHEN
            jump.MoveTo(Ground + 0.4f, landedHeight: Ground, nowSeconds: 1.1f);
            bool isInAirAboveTheGround = jump.IsInAir;
            jump.MoveTo(Ground + 0.01f, landedHeight: Ground, nowSeconds: 1.2f);

            // THEN
            Assert.That(isInAirAboveTheGround, Is.True, "The legs must not run while the body is still coming down.");
            Assert.That(jump.IsInAir, Is.False, "The jump must end when the body on screen is down.");
        }

        [Test]
        public void MoveTo_LandedOnHigherGround_EndsTheJump()
        {
            // GIVEN
            var jump = new ShownJump(Ground);
            jump.MoveTo(Ground + 0.9f, landedHeight: null, nowSeconds: 1f);

            // WHEN
            jump.MoveTo(0.75f, landedHeight: 0.75f, nowSeconds: 1.2f);

            // THEN
            Assert.That(
                jump.IsInAir,
                Is.False,
                "What counts is the ground the character landed on, not where it left."
            );
        }
    }
}
