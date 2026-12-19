// cspell:words hitbox
namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// The rules of one attack over time: which state a character's timeline has reached on a tick, whether the
    /// character may start the attack, and the tick its hit resolves on (GDD, Technical Constraints: fixed timings).
    /// The server decides with them and the client's presentation follows the same states, both through
    /// <see cref="CombatActionTransitions"/>.
    /// </summary>
    public readonly struct AttackRules
    {
        private readonly AttackTimings _timings;

        /// <summary>Initializes a new instance of the <see cref="AttackRules"/> struct.</summary>
        /// <param name="timings">The attack's phases and cooldown, in ticks.</param>
        public AttackRules(AttackTimings timings)
        {
            _timings = timings;
        }

        /// <summary>Gets the attack's phases and cooldown, in ticks.</summary>
        public AttackTimings Timings => _timings;

        /// <summary>Gets the timeline as it stands on a tick, after every phase that has ended by then.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick to advance to. A tick before the last attack started leaves it unchanged.</param>
        /// <returns>
        /// The timeline with each phase end reached by <paramref name="tick"/> applied through the transition table, in
        /// order: Windup ends at the start plus the windup, Active after the active ticks, Recovery after the recovery.
        /// A dodge that cancelled the attack is ended only by <see cref="DodgeRules.AdvanceTo"/>: the table refuses the
        /// attack's phase ends from Dodge and from the Idle that follows it.
        /// </returns>
        public CombatTimeline AdvanceTo(CombatTimeline timeline, uint tick)
        {
            if (!timeline.HasAttacked || tick < timeline.LastAttackStartTick)
            {
                return timeline;
            }

            uint start = timeline.LastAttackStartTick;
            uint elapsed = tick - start;
            uint windupEnd = _timings.WindupTicks;
            uint activeEnd = windupEnd + _timings.ActiveTicks;
            uint recoveryEnd = activeEnd + _timings.RecoveryTicks;
            CombatTimeline advanced = timeline;

            if (elapsed >= windupEnd)
            {
                advanced = Fire(advanced, CombatActionTrigger.WindupEnd, start + windupEnd);
            }

            if (elapsed >= activeEnd)
            {
                advanced = Fire(advanced, CombatActionTrigger.ActiveEnd, start + activeEnd);
            }

            if (elapsed >= recoveryEnd)
            {
                advanced = Fire(advanced, CombatActionTrigger.RecoveryEnd, start + recoveryEnd);
            }

            return advanced;
        }

        /// <summary>Checks whether a character may start the attack on a tick.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick the attack would start on.</param>
        /// <returns>
        /// <see cref="AttackCheck.WrongState"/> when the state reached by <paramref name="tick"/> refuses attack
        /// input; <see cref="AttackCheck.OnCooldown"/> when fewer than the cooldown ticks have passed since the last
        /// attack started; otherwise <see cref="AttackCheck.Allowed"/>.
        /// </returns>
        public AttackCheck CheckAttack(CombatTimeline timeline, uint tick)
        {
            CombatTimeline current = AdvanceTo(timeline, tick);

            if (!CombatActionTransitions.TryGetNext(current.State, CombatActionTrigger.AttackInput, out _))
            {
                return AttackCheck.WrongState;
            }

            bool isOnCooldown = current.HasAttacked && tick - current.LastAttackStartTick < _timings.CooldownTicks;
            return isOnCooldown ? AttackCheck.OnCooldown : AttackCheck.Allowed;
        }

        /// <summary>Starts the attack on a tick. Call <see cref="CheckAttack"/> first.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick the attack starts on.</param>
        /// <returns>
        /// The timeline in the state attack input leads to (Windup), begun and counted as the last attack start on
        /// <paramref name="tick"/>; or the timeline advanced to the tick, unchanged otherwise, when the state refuses it.
        /// </returns>
        public CombatTimeline StartAttack(CombatTimeline timeline, uint tick)
        {
            CombatTimeline current = AdvanceTo(timeline, tick);
            return CombatActionTransitions.TryGetNext(
                current.State,
                CombatActionTrigger.AttackInput,
                out CombatActionState next
            )
                ? current.WithAttackStart(next, tick)
                : current;
        }

        /// <summary>Gets the tick an attack started on <paramref name="startTick"/> resolves its hit.</summary>
        /// <param name="startTick">The tick the attack started.</param>
        /// <returns>The start plus the windup: the tick the hitbox opens and the attack enters Active.</returns>
        public uint GetHitTick(uint startTick)
        {
            return startTick + _timings.WindupTicks;
        }

        private static CombatTimeline Fire(CombatTimeline timeline, CombatActionTrigger trigger, uint tick)
        {
            return CombatActionTransitions.TryGetNext(timeline.State, trigger, out CombatActionState next)
                ? timeline.WithState(next, tick)
                : timeline;
        }
    }
}
