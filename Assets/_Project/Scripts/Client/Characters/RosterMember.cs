using System;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// A character in the <see cref="CharacterRoster"/>. It tells the roster what the character does, and which character
    /// did it, which the character's own events do not say.
    /// </summary>
    internal sealed class RosterMember : IDisposable
    {
        private readonly CharacterRoster _roster;

        public RosterMember(CharacterRoster roster, CharacterSpawn spawn)
        {
            _roster = roster;
            Id = spawn.Id;
            Character = spawn.Character;
            IsMine = spawn.IsMine;
            Character.Combat.AttackStarted += OnCombatAttackStarted;
            Character.Health.HealthChanged += OnHealthHealthChanged;
        }

        /// <summary>Gets the character's network object ID, unique while it is here.</summary>
        public int Id { get; }

        public PlayerCharacter Character { get; }

        /// <summary>Gets whether the local player owns the character.</summary>
        public bool IsMine { get; }

        public void Dispose()
        {
            Character.Combat.AttackStarted -= OnCombatAttackStarted;
            Character.Health.HealthChanged -= OnHealthHealthChanged;
        }

        private void OnCombatAttackStarted(ushort aimYaw)
        {
            // Who attacks and from where matters to those who listen; the aim of the swing is on the character's tracker.
            _ = aimYaw;
            _roster.ReportAttack(this);
        }

        private void OnHealthHealthChanged(HealthChange change)
        {
            _roster.ReportHealthChange(this, change);
        }
    }
}
