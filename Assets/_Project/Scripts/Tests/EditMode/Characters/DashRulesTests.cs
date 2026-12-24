using System.Numerics;
using NUnit.Framework;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Characters
{
    public class DashRulesTests
    {
        private const float DistanceMeters = 4f;
        private const float Tolerance = 1e-4f;

        private static readonly DashRules _rules = new(new DodgeDefinition(30, 11, DistanceMeters));

        [Test]
        public void GetDisplacement_EveryTickOfTheDash_CoversTheDistance()
        {
            // GIVEN
            const float yawDegrees = 30f;

            // WHEN
            Vector2 wholeDash = _rules.GetDisplacement(yawDegrees) * _rules.DurationTicks;

            // THEN
            Assert.That(
                wholeDash.Length(),
                Is.EqualTo(DistanceMeters).Within(Tolerance),
                "The dash's ticks over the whole invulnerability window must cover the configured 4 m."
            );
        }

        [Test]
        public void GetYawDegrees_NoMoveInput_DashesBackwardFromTheAim()
        {
            // GIVEN
            const float aimYawDegrees = 0f;

            // WHEN
            Vector2 step = _rules.GetDisplacement(DashRules.GetYawDegrees(0, 0, aimYawDegrees));

            // THEN
            Assert.That(
                Vector2.Distance(step, new Vector2(0f, -_rules.MetersPerTick)),
                Is.LessThanOrEqualTo(Tolerance),
                "A character standing still and aiming north must dash south, away from where it aims."
            );
        }

        [Test]
        public void GetYawDegrees_MoveInput_DashesInTheMoveDirection()
        {
            // GIVEN
            const sbyte fullEast = sbyte.MaxValue;
            const float aimYawDegrees = 0f;

            // WHEN
            Vector2 step = _rules.GetDisplacement(DashRules.GetYawDegrees(fullEast, 0, aimYawDegrees));

            // THEN
            Assert.That(
                Vector2.Distance(step, new Vector2(_rules.MetersPerTick, 0f)),
                Is.LessThanOrEqualTo(Tolerance),
                "A character moving east must dash east whatever it aims at."
            );
        }
    }
}
