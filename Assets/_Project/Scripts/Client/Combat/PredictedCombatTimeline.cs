using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// The combat timeline the owner's client counts ahead of the server's answer. It starts an attack or a dodge only
    /// when the rules the server uses allow it, and gives back one the server refused, so the next press is not held
    /// back by a cooldown the server never started.
    /// </summary>
    internal sealed class PredictedCombatTimeline
    {
        private readonly AttackRules _attackRules;
        private readonly DodgeRules _dodgeRules;
        private CombatTimeline _current;
        private CombatTimeline _beforeAttack;
        private CombatTimeline _beforeDodge;

        public PredictedCombatTimeline(AttackRules attackRules, DodgeRules dodgeRules)
        {
            _attackRules = attackRules;
            _dodgeRules = dodgeRules;
        }

        /// <returns>True when the attack started; false when the server would refuse it (mid-swing, dodging, on cooldown).</returns>
        public bool TryStartAttack(uint tick)
        {
            CombatTimeline advanced = AdvanceTo(tick);
            if (_attackRules.CheckAttack(advanced, tick) != AttackCheck.Allowed)
            {
                return false;
            }

            _beforeAttack = _current;
            _current = _attackRules.StartAttack(advanced, tick);
            return true;
        }

        /// <returns>True when the dodge started; false when the server would refuse it (in the air, during Active, on cooldown).</returns>
        public bool TryStartDodge(uint tick, MovementPhase phase)
        {
            CombatTimeline advanced = AdvanceTo(tick);
            if (_dodgeRules.CheckDodge(advanced, tick, phase) != DodgeCheck.Allowed)
            {
                return false;
            }

            _beforeDodge = _current;
            _current = _dodgeRules.StartDodge(advanced, tick);
            return true;
        }

        /// <summary>
        /// Gives back the last attack, which the server refused. A dodge started since stays counted: the movement has
        /// already predicted it, so dropping it would let the next press dodge inside its cooldown.
        /// </summary>
        public void UndoAttack()
        {
            // A dodge started since holds a copy with the attack in it, which a refusal of that dodge would bring back.
            uint refusedTick = _current.LastAttackStartTick;
            _beforeDodge = WithoutAttack(_beforeDodge, refusedTick);
            _current = WithoutAttack(_current, refusedTick);
        }

        /// <summary>
        /// Gives back the dodge the server refused, if it is still the last one. An attack started since stays counted,
        /// so the next press cannot attack inside its cooldown.
        /// </summary>
        /// <param name="refusedTick">The local tick the refused dodge started on.</param>
        public void UndoDodge(uint refusedTick)
        {
            // An attack started since holds a copy with the dodge in it, which a refusal of that attack would bring back.
            _beforeAttack = WithoutDodge(_beforeAttack, refusedTick);
            _current = WithoutDodge(_current, refusedTick);
        }

        private CombatTimeline WithoutAttack(CombatTimeline timeline, uint refusedTick)
        {
            if (!timeline.HasAttacked || timeline.LastAttackStartTick != refusedTick)
            {
                return timeline;
            }

            bool hasDodgedSinceAttack =
                timeline.HasDodged
                && (!_beforeAttack.HasDodged || timeline.LastDodgeStartTick != _beforeAttack.LastDodgeStartTick);
            return hasDodgedSinceAttack
                ? _beforeAttack.WithDodgeStart(timeline.State, timeline.LastDodgeStartTick)
                : _beforeAttack;
        }

        private CombatTimeline WithoutDodge(CombatTimeline timeline, uint refusedTick)
        {
            if (!timeline.HasDodged || timeline.LastDodgeStartTick != refusedTick)
            {
                return timeline;
            }

            bool hasAttackedSinceDodge =
                timeline.HasAttacked
                && (!_beforeDodge.HasAttacked || timeline.LastAttackStartTick != _beforeDodge.LastAttackStartTick);

            // The attack restarts from its Windup, the phase its start tick counts from; the next advance moves it on.
            return hasAttackedSinceDodge
                ? _beforeDodge.WithAttackStart(CombatActionState.Windup, timeline.LastAttackStartTick)
                : _beforeDodge;
        }

        // The attack rules end the attack's phases and the dodge rules end a dodge, as the server's checks do.
        private CombatTimeline AdvanceTo(uint tick)
        {
            return _dodgeRules.AdvanceTo(_attackRules.AdvanceTo(_current, tick), tick);
        }
    }
}
