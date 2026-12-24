using ProjectS.Simulation.Combat;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// The combat action a client shows a character doing. It follows the notices of the character's actions, and gives
    /// back an action the server refused, so the character returns to what the server still has it doing: a refused dodge
    /// brings back the swing it interrupted.
    /// </summary>
    /// <remarks>
    /// It starts every action it is told about, without checking the rules as <see cref="PredictedCombatTimeline"/> does:
    /// the owner's client has checked its own, and for the other characters the server already decided.
    /// </remarks>
    internal sealed class PresentedCombatTimeline
    {
        private CombatTimeline _current;
        private CombatTimeline _interrupted;

        public void StartAttack(uint tick)
        {
            _current = _current.WithAttackStart(CombatActionState.Windup, tick);
        }

        public void StartDodge(uint tick)
        {
            _interrupted = _current;
            _current = _current.WithDodgeStart(CombatActionState.Dodge, tick);
        }

        /// <summary>Drops the last attack, which the server refused. A dodge started since goes on.</summary>
        public void UndoAttack()
        {
            _interrupted = default;
            if (_current.State != CombatActionState.Dodge)
            {
                _current = default;
            }
        }

        /// <summary>
        /// Drops a dodge the server refused and brings back the action it interrupted. An attack started since goes on.
        /// </summary>
        /// <param name="refusedTick">The local tick the refused dodge started on.</param>
        public void UndoDodge(uint refusedTick)
        {
            if (_current.State == CombatActionState.Dodge && _current.LastDodgeStartTick == refusedTick)
            {
                _current = _interrupted;
            }
        }

        public void Clear()
        {
            _current = default;
            _interrupted = default;
        }

        /// <returns>The action as it stands on the tick, after every phase the rules have ended by then.</returns>
        public CombatTimeline GetTimelineAt(uint tick, AttackRules attackRules, DodgeRules dodgeRules)
        {
            return dodgeRules.AdvanceTo(attackRules.AdvanceTo(_current, tick), tick);
        }
    }
}
