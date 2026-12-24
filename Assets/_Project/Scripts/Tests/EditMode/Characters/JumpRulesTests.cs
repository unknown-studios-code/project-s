using System.Linq;
using NUnit.Framework;
using ProjectS.Simulation.Characters;

namespace ProjectS.Tests.EditMode.Characters
{
    public class JumpRulesTests
    {
        private const float HeightMeters = 1.2f;

        [TestCase(MovementPhase.Grounded, MoveRejectionReason.None)]
        [TestCase(MovementPhase.Dashing, MoveRejectionReason.JumpFromWrongPhase)]
        [TestCase(MovementPhase.Airborne, MoveRejectionReason.JumpFromWrongPhase)]
        public void CheckJump_Phase_AllowsOnlyTheGround(MovementPhase phase, MoveRejectionReason expected)
        {
            // GIVEN

            // WHEN
            MoveCheck check = JumpRules.CheckJump(phase);

            // THEN
            Assert.That(check.Reason, Is.EqualTo(expected), "A jump starts from the ground, never from another move.");
        }

        [TestCase(20u)]
        [TestCase(21u)]
        public void GetRiseMeters_EveryTickOfTheAirTime_ReturnsToTheGround(uint airTimeTicks)
        {
            // GIVEN
            var rules = new JumpRules(new JumpDefinition(HeightMeters, airTimeTicks));

            // WHEN
            float height = GetHeightAfter(rules, airTimeTicks);

            // THEN
            Assert.That(
                height,
                Is.Zero.Within(0.0001f),
                "Over flat ground a jump lands exactly when its air time ends."
            );
        }

        [Test]
        public void GetRiseMeters_HalfwayThroughTheAirTime_IsAtTheConfiguredHeight()
        {
            // GIVEN
            var rules = new JumpRules(new JumpDefinition(HeightMeters, 20));

            // WHEN
            float height = GetHeightAfter(rules, 10);

            // THEN
            Assert.That(
                height,
                Is.EqualTo(HeightMeters).Within(0.0001f),
                "A jump peaks at the height the config gives."
            );
        }

        [TestCase(20u)]
        [TestCase(21u)]
        public void FirstFallingTick_AnyAirTime_IsTheFirstThatMovesDown(uint airTimeTicks)
        {
            // GIVEN
            var rules = new JumpRules(new JumpDefinition(HeightMeters, airTimeTicks));

            // WHEN
            uint falling = rules.FirstFallingTick;

            // THEN
            Assert.That(rules.GetRiseMeters(falling), Is.Negative, "A fall must move down from its first tick.");
            Assert.That(
                rules.GetRiseMeters(falling - 1),
                Is.GreaterThan(-0.0001f),
                "A fall that starts later in the arc would drop the character faster than a jump does."
            );
        }

        private static float GetHeightAfter(JumpRules rules, uint ticks)
        {
            return Enumerable.Range(0, (int)ticks).Sum(tick => rules.GetRiseMeters((uint)tick));
        }
    }
}
