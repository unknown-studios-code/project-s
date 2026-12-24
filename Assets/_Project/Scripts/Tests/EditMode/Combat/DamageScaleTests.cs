using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Shared.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class DamageScaleTests
    {
        private const float Tolerance = 0.0001f;

        [TestCase(100, 95, 0.02f)]
        [TestCase(100, 90, 0.04f)]
        [TestCase(100, 80, 0.08f)]
        [TestCase(100, 0, 0.1f)]
        public void GetStrength_DamageOfAHit_GrowsWithItUpToTheMaximum(int previous, int current, float expected)
        {
            // GIVEN
            var scale = new DamageScale(forTenDamage: 0.04f, maximum: 0.1f);

            // WHEN
            float strength = scale.GetStrength(new HealthChange(previous, current));

            // THEN
            Assert.That(
                strength,
                Is.EqualTo(expected).Within(Tolerance),
                "A heavier hit must feel heavier, up to a limit."
            );
        }

        [TestCase(0, 100)]
        [TestCase(100, 100)]
        public void GetStrength_NoHealthLost_IsZero(int previous, int current)
        {
            // GIVEN
            var scale = new DamageScale(forTenDamage: 0.04f, maximum: 0.1f);

            // WHEN
            float strength = scale.GetStrength(new HealthChange(previous, current));

            // THEN
            Assert.That(strength, Is.Zero, "A spawn or a respawn is not a hit.");
        }
    }
}
