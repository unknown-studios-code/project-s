using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>A character's health without a network: damage follows the same health rules as the server's.</summary>
    internal sealed class FakeDamageable : IDamageable
    {
        public FakeDamageable(int health)
        {
            Health = health;
        }

        public int Health { get; private set; }

        public bool IsDead => HealthRules.IsDead(Health);

        public void ApplyDamage(int damage)
        {
            Health = HealthRules.ApplyDamage(Health, damage);
        }
    }
}
