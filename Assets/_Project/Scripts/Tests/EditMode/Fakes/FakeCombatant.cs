using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>
    /// Someone in a fight without a network: damage follows the server's health rules, and it comes back with full health.
    /// </summary>
    internal sealed class FakeCombatant : ICombatant
    {
        public const int FullHealth = 100;

        public FakeCombatant(CharacterId id, int health)
        {
            Id = id;
            Health = health;
        }

        public CharacterId Id { get; }

        public int Health { get; private set; }

        public int RespawnCount { get; private set; }

        public Vector3 Position => Vector3.zero;

        public bool IsDead => HealthRules.IsDead(Health);

        public void ApplyDamage(int damage)
        {
            Health = HealthRules.ApplyDamage(Health, damage);
        }

        public void Respawn()
        {
            Health = FullHealth;
            RespawnCount++;
        }
    }
}
