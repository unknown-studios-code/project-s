using NUnit.Framework;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class HealthRulesTests
    {
        [Test]
        public void ApplyDamage_MoreThanTheHealth_ClampsAtZero()
        {
            // GIVEN
            const int health = 5;

            // WHEN
            int remaining = HealthRules.ApplyDamage(health, 10);

            // THEN
            Assert.That(remaining, Is.EqualTo(0), "Health never goes below zero, whatever the damage.");
        }

        [Test]
        public void ApplyDamage_ZeroDamage_ChangesNothing()
        {
            // GIVEN
            const int health = 40;

            // WHEN
            int remaining = HealthRules.ApplyDamage(health, 0);

            // THEN
            Assert.That(remaining, Is.EqualTo(health), "A hit of zero damage must leave the health as it was.");
        }

        [Test]
        public void ApplyDamage_NegativeDamage_DoesNotHeal()
        {
            // GIVEN
            const int health = 40;

            // WHEN
            int remaining = HealthRules.ApplyDamage(health, -10);

            // THEN
            Assert.That(remaining, Is.EqualTo(health), "Damage never heals; a negative value counts as zero.");
        }

        [TestCase(0, true)]
        [TestCase(1, false)]
        public void IsDead_Health_IsTrueExactlyFromZero(int health, bool expected)
        {
            // GIVEN

            // WHEN
            bool isDead = HealthRules.IsDead(health);

            // THEN
            Assert.That(isDead, Is.EqualTo(expected), "A character dies at exactly zero health and lives at one.");
        }
    }
}
