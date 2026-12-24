using NUnit.Framework;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MovementRulesTests
    {
        private const float SpeedMetersPerSecond = 5f;
        private const float ToleranceRatio = 1.1f;
        private const float TickDeltaSeconds = 1f / 30f;
        private const float LimitMeters = SpeedMetersPerSecond * TickDeltaSeconds * ToleranceRatio;
        private const float Tolerance = 1e-6f;

        private static readonly MovementRules _rules = new(
            new MovementSettings(SpeedMetersPerSecond, ToleranceRatio, default)
        );

        // A 4 m dash over 11 ticks: about 0.36 m per tick, twice the running limit.
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(30, 11, 4f));

        [Test]
        public void GetDisplacement_ZeroInput_IsZero()
        {
            // GIVEN
            const sbyte noInput = 0;

            // WHEN
            System.Numerics.Vector2 displacement = _rules.GetDisplacement(noInput, noInput, TickDeltaSeconds);

            // THEN
            Assert.That(displacement.Length(), Is.Zero, "A character with no input must stay where it is.");
        }

        [Test]
        public void GetDisplacement_FullForward_MovesSpeedTimesTickDelta()
        {
            // GIVEN
            const sbyte fullForward = sbyte.MaxValue;

            // WHEN
            System.Numerics.Vector2 displacement = _rules.GetDisplacement(0, fullForward, TickDeltaSeconds);

            // THEN
            Assert.That(
                displacement.Y,
                Is.EqualTo(SpeedMetersPerSecond * TickDeltaSeconds).Within(Tolerance),
                "Full forward input must move the running speed times one tick, straight along world Z."
            );
        }

        [TestCase((sbyte)89, (sbyte)89)]
        [TestCase((sbyte)-89, (sbyte)89)]
        public void GetDisplacement_FullDiagonal_IsNoFasterThanStraightAhead(sbyte directionX, sbyte directionZ)
        {
            // GIVEN
            float straightMeters = _rules.GetDisplacement(0, sbyte.MaxValue, TickDeltaSeconds).Length();

            // WHEN
            float diagonalMeters = _rules.GetDisplacement(directionX, directionZ, TickDeltaSeconds).Length();

            // THEN
            Assert.That(
                diagonalMeters,
                Is.LessThanOrEqualTo(straightMeters),
                "Running diagonally must not be faster than running straight ahead."
            );
        }

        [TestCase((sbyte)127, (sbyte)0)]
        [TestCase((sbyte)0, (sbyte)-127)]
        [TestCase((sbyte)-127, (sbyte)0)]
        [TestCase((sbyte)89, (sbyte)89)]
        public void CheckInput_LengthUpToFullSpeed_IsAllowed(sbyte directionX, sbyte directionZ)
        {
            // GIVEN

            // WHEN
            MoveCheck check = _rules.CheckInput(directionX, directionZ);

            // THEN
            Assert.That(check.IsAllowed, Is.True, $"({directionX}, {directionZ}) is within full speed.");
        }

        [TestCase((sbyte)127, (sbyte)1)]
        [TestCase((sbyte)-128, (sbyte)0)]
        [TestCase((sbyte)90, (sbyte)90)]
        [TestCase((sbyte)127, (sbyte)127)]
        public void CheckInput_LengthAboveFullSpeed_IsRejectedAsInputAboveFullSpeed(sbyte directionX, sbyte directionZ)
        {
            // GIVEN

            // WHEN
            MoveCheck check = _rules.CheckInput(directionX, directionZ);

            // THEN
            Assert.That(
                check.Reason,
                Is.EqualTo(MoveRejectionReason.InputAboveFullSpeed),
                $"({directionX}, {directionZ}) asks for more than full speed and must be rejected."
            );
        }

        [Test]
        public void CheckDisplacement_AtTheLimit_IsAllowed()
        {
            // GIVEN
            var displacement = new System.Numerics.Vector2(LimitMeters, 0f);

            // WHEN
            MoveCheck check = _rules.CheckDisplacement(displacement, TickDeltaSeconds);

            // THEN
            Assert.That(check.IsAllowed, Is.True, "A tick that moves exactly speed x tick x tolerance is legal.");
        }

        [Test]
        public void CheckDashDisplacement_DashStepDuringADodge_IsAllowed()
        {
            // GIVEN
            var dashStep = new System.Numerics.Vector2(_dodgeRules.DashMetersPerTick, 0f);

            // WHEN
            MoveCheck check = _rules.CheckDashDisplacement(dashStep, _dodgeRules.DashMetersPerTick);

            // THEN
            Assert.That(check.IsAllowed, Is.True, "A tick of a dodge's dash may move the dash's step.");
        }

        [Test]
        public void CheckDisplacement_DashStepOutsideADodge_IsRejectedAsDisplacementAboveLimit()
        {
            // GIVEN
            var dashStep = new System.Numerics.Vector2(_dodgeRules.DashMetersPerTick, 0f);

            // WHEN
            MoveCheck check = _rules.CheckDisplacement(dashStep, TickDeltaSeconds);

            // THEN
            Assert.That(
                check.Reason,
                Is.EqualTo(MoveRejectionReason.DisplacementAboveLimit),
                "A dash's step without a dodge is faster than running allows and must be rejected."
            );
        }

        [Test]
        public void CheckDisplacement_OneMillimeterAboveTheLimit_IsRejectedAsDisplacementAboveLimit()
        {
            // GIVEN
            var displacement = new System.Numerics.Vector2(0f, LimitMeters + 0.001f);

            // WHEN
            MoveCheck check = _rules.CheckDisplacement(displacement, TickDeltaSeconds);

            // THEN
            Assert.That(
                check.Reason,
                Is.EqualTo(MoveRejectionReason.DisplacementAboveLimit),
                "A tick that moves past speed x tick x tolerance must be rejected."
            );
        }
    }
}
