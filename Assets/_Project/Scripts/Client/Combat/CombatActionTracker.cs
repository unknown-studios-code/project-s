using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Knows, on a client, which combat action a character is shown doing and how far along it is, for the views that
    /// present it. It listens to the character's combat and to its death, and works out the state only when a view asks.
    /// </summary>
    public sealed class CombatActionTracker : MonoBehaviour
    {
        private readonly PresentedCombatTimeline _timeline = new();

        [SerializeField]
        [Tooltip("The CharacterCombat whose attacks and dodges this follows.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The CharacterHealth of the same character: its death ends any action.")]
        private CharacterHealth _health;

        /// <summary>Gets the way the last attack was aimed. The hitbox keeps it when the character turns mid-swing.</summary>
        public Quaternion AttackAim { get; private set; } = Quaternion.identity;

        private void OnEnable()
        {
            _timeline.Clear();
            _combat.AttackStarted += OnCombatAttackStarted;
            _combat.AttackRejected += OnCombatAttackRejected;
            _combat.DodgeStarted += OnCombatDodgeStarted;
            _combat.DodgeRejected += OnCombatDodgeRejected;
            _health.HealthChanged += OnCharacterHealthChanged;
        }

        private void OnDisable()
        {
            _combat.AttackStarted -= OnCombatAttackStarted;
            _combat.AttackRejected -= OnCombatAttackRejected;
            _combat.DodgeStarted -= OnCombatDodgeStarted;
            _combat.DodgeRejected -= OnCombatDodgeRejected;
            _health.HealthChanged -= OnCharacterHealthChanged;
        }

        /// <summary>Gets the character's action as it stands on this client's current tick.</summary>
        /// <returns>The timeline; Idle until the server's timings arrive, as there is nothing to time an action with.</returns>
        public CombatTimeline GetTimeline()
        {
            return _combat.Rules.HasValue && _combat.DodgeRules.HasValue
                ? _timeline.GetTimelineAt(_combat.TimeManager.LocalTick, _combat.Rules.Value, _combat.DodgeRules.Value)
                : default;
        }

        /// <summary>Gets how long ago an action of this character started, as smoothly as the screen can show it.</summary>
        /// <param name="startTick">The local tick the action started on, from <see cref="GetTimeline"/>.</param>
        /// <returns>
        /// Ticks, with the fraction of the current one, so an action moves on every frame and not thirty times a second.
        /// </returns>
        public float GetTicksSince(uint startTick)
        {
            PreciseTick now = _combat.TimeManager.GetPreciseTick(TickType.LocalTick);
            return now.Tick - startTick + (float)now.PercentAsDouble;
        }

        private void OnCombatAttackStarted(ushort aimYaw)
        {
            _timeline.StartAttack(_combat.TimeManager.LocalTick);
            AttackAim = Quaternion.Euler(0f, MoveInputQuantization.ToYawDegrees(aimYaw), 0f);
        }

        private void OnCombatAttackRejected(AttackRejectionReason reason)
        {
            // Every reason means the same here: the server never started the attack.
            _ = reason;
            _timeline.UndoAttack();
        }

        private void OnCombatDodgeStarted()
        {
            _timeline.StartDodge(_combat.TimeManager.LocalTick);
        }

        private void OnCombatDodgeRejected(uint requestTick)
        {
            _timeline.UndoDodge(requestTick);
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            // The server drops the swing of a character that dies in its Windup, so no view may show the rest of it.
            if (change.Current <= 0)
            {
                _timeline.Clear();
            }
        }
    }
}
