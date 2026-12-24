using FishNet.Object.Prediction;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// The server's decision on every dodge an owner asks for in its movement. It checks death, the ground under the
    /// character, the combat state (a dodge cancels Windup and Recovery but not Active) and the cooldown against the
    /// server's own state, before anything changes; then it records the Dodge, which makes the character invulnerable, and drops the hit of an
    /// attack whose Windup the dodge cancelled. Each refusal is logged once with the character's ID, the tick and the
    /// reason, and changes nothing.
    /// </summary>
    internal sealed class DodgeValidator : IDodgeValidator
    {
        private const string RequestType = nameof(MoveActions.Dodge);
        private const string DeadReason = nameof(AttackRejectionReason.Dead);

        private static readonly ProfilerMarker _tryStartMarker = new("DodgeValidator.TryStartDodge");

        private readonly AttackRules _attackRules;
        private readonly DodgeRules _dodgeRules;
        private readonly CombatTimelineRegistry _combatants;
        private readonly HitResolver _hitResolver;
        private readonly IRejectionLogger _rejectionLogger;

        public DodgeValidator(
            AttackRules attackRules,
            DodgeRules dodgeRules,
            CombatTimelineRegistry combatants,
            HitResolver hitResolver,
            IRejectionLogger rejectionLogger
        )
        {
            _attackRules = attackRules;
            _dodgeRules = dodgeRules;
            _combatants = combatants;
            _hitResolver = hitResolver;
            _rejectionLogger = rejectionLogger;
        }

        public bool TryStartDodge(MovementTick tick)
        {
            // A replayed tick already ran once, when it was decided; deciding it again would log or record it twice.
            if (tick.State.ContainsReplayed())
            {
                return false;
            }

            using (_tryStartMarker.Auto())
            {
                CombatTimeline current = _dodgeRules.AdvanceTo(
                    _attackRules.AdvanceTo(_combatants.GetTimeline(tick.Character), tick.Tick),
                    tick.Tick
                );

                if (!IsAlive(tick.Character))
                {
                    LogRejection(tick, DeadReason);
                    return false;
                }

                DodgeCheck check = _dodgeRules.CheckDodge(current, tick.Tick, tick.Phase);
                if (check != DodgeCheck.Allowed)
                {
                    LogRejection(tick, check.ToString());
                    return false;
                }

                Start(tick, current);
                return true;
            }
        }

        private bool IsAlive(CharacterId character)
        {
            return _combatants.TryGetDamageable(character, out IDamageable damageable) && !damageable.IsDead;
        }

        private void Start(MovementTick tick, CombatTimeline current)
        {
            // The hit of a Windup resolves when Active begins, so only a dodge from Windup has one still pending.
            if (current.State == CombatActionState.Windup)
            {
                _hitResolver.CancelPendingHit(tick.Character);
            }

            _combatants.SetTimeline(tick.Character, _dodgeRules.StartDodge(current, tick.Tick));
        }

        private void LogRejection(MovementTick tick, string reason)
        {
            _rejectionLogger.LogRejection(new RequestRejection(tick.Character, RequestType, reason, tick.Tick));
        }
    }
}
