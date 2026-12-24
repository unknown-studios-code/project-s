using System;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// A character the local player can hit: it tells the player's hit feedback each time the character's health changes,
    /// and which character it was, which the event does not say.
    /// </summary>
    internal sealed class HitTarget : IDisposable
    {
        private readonly LocalHitFeedback _feedback;

        public HitTarget(int id, PlayerCharacter character, LocalHitFeedback feedback)
        {
            Id = id;
            Character = character;
            _feedback = feedback;
            Character.Health.HealthChanged += OnCharacterHealthChanged;
        }

        public int Id { get; }

        public PlayerCharacter Character { get; }

        public void Dispose()
        {
            Character.Health.HealthChanged -= OnCharacterHealthChanged;
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            _feedback.ReportHealthChange(Id, change);
        }
    }
}
