using ProjectS.Simulation.Characters;

namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// What a character is doing in combat on a tick, and whether it may start an attack or a dodge. The server decides
    /// with these rules, the owner's client gates and predicts its presses with them, and every client shows characters by
    /// them, so all of them agree on every phase (GDD, Combat: action states; Technical Constraints: fixed timings).
    /// </summary>
    /// <remarks>
    /// Every member takes the timeline as it was last recorded, however long ago, and works out by itself which phases have
    /// ended since. <see cref="CombatActionTransitions"/> is the table of what may follow what.
    /// </remarks>
    public readonly struct CombatActionRules
    {
        /// <summary>Initializes a new instance of the <see cref="CombatActionRules"/> struct.</summary>
        /// <param name="attack">The attack's phases and cooldown, in ticks.</param>
        /// <param name="dodge">The dodge's window and cooldown, in ticks.</param>
        public CombatActionRules(AttackTimings attack, DodgeDefinition dodge)
        {
            Attack = attack;
            Dodge = dodge;
        }

        /// <summary>Gets the attack's phases and cooldown, in ticks.</summary>
        public AttackTimings Attack { get; }

        /// <summary>Gets the dodge's window and cooldown, in ticks.</summary>
        public DodgeDefinition Dodge { get; }

        /// <summary>Gets the timeline as it stands on a tick, after every phase that has ended by then.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick to advance to. An action that started after it is left as it is.</param>
        /// <returns>
        /// The timeline moved on through the transition table: Windup ends after the windup, Active after the active ticks,
        /// Recovery after the recovery, and Dodge when its invulnerability ends. An attack that a dodge cancelled does not
        /// come back.
        /// </returns>
        public CombatTimeline AdvanceTo(CombatTimeline timeline, uint tick)
        {
            return EndDodge(EndAttackPhases(timeline, tick), tick);
        }

        /// <summary>Starts an attack on a tick, if the character may.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick the attack starts on.</param>
        /// <returns>
        /// The timeline in Windup, begun and counted as the last attack start on <paramref name="tick"/>. Refused with
        /// <see cref="CombatActionCheck.WrongState"/> during another action, and with
        /// <see cref="CombatActionCheck.OnCooldown"/> when fewer than the cooldown ticks have passed since the last attack
        /// started.
        /// </returns>
        public CombatActionResult StartAttack(CombatTimeline timeline, uint tick)
        {
            CombatTimeline current = AdvanceTo(timeline, tick);
            if (
                !CombatActionTransitions.TryGetNext(
                    current.State,
                    CombatActionTrigger.AttackInput,
                    out CombatActionState next
                )
            )
            {
                return CombatActionResult.Refused(CombatActionCheck.WrongState, timeline);
            }

            bool isOnCooldown = current.HasAttacked && tick - current.LastAttackStartTick < Attack.CooldownTicks;
            return isOnCooldown
                ? CombatActionResult.Refused(CombatActionCheck.OnCooldown, timeline)
                : CombatActionResult.Started(current.WithAttackStart(next, tick));
        }

        /// <summary>Starts a dodge on a tick, if the character may. It cancels a Windup or a Recovery.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick the dodge starts on.</param>
        /// <param name="phase">How the character's body moves before that tick.</param>
        /// <returns>
        /// The timeline in Dodge, begun and counted as the last dodge start on <paramref name="tick"/>, which keeps when the
        /// last attack started. Refused with <see cref="CombatActionCheck.Airborne"/> in the air, with
        /// <see cref="CombatActionCheck.WrongState"/> during Active or another dodge, and with
        /// <see cref="CombatActionCheck.OnCooldown"/> when fewer than the cooldown ticks have passed since the last dodge
        /// started.
        /// </returns>
        public CombatActionResult StartDodge(CombatTimeline timeline, uint tick, MovementPhase phase)
        {
            if (phase == MovementPhase.Airborne)
            {
                return CombatActionResult.Refused(CombatActionCheck.Airborne, timeline);
            }

            CombatTimeline current = AdvanceTo(timeline, tick);
            if (
                !CombatActionTransitions.TryGetNext(
                    current.State,
                    CombatActionTrigger.DodgeInput,
                    out CombatActionState next
                )
            )
            {
                return CombatActionResult.Refused(CombatActionCheck.WrongState, timeline);
            }

            bool isOnCooldown =
                current.HasDodged
                && tick >= current.LastDodgeStartTick
                && tick - current.LastDodgeStartTick < Dodge.CooldownTicks;
            return isOnCooldown
                ? CombatActionResult.Refused(CombatActionCheck.OnCooldown, timeline)
                : CombatActionResult.Started(current.WithDodgeStart(next, tick));
        }

        /// <summary>Gets whether a character's last dodge protects it from a hit resolving on a tick.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="hitTick">The tick the hit resolves on.</param>
        /// <returns>
        /// True from the tick the last dodge started through its last invulnerable tick, the start plus the invulnerability
        /// minus one; false before the start, from the first tick after, and for a character that never dodged.
        /// </returns>
        public bool IsInvulnerable(CombatTimeline timeline, uint hitTick)
        {
            return timeline.HasDodged
                && hitTick >= timeline.LastDodgeStartTick
                && hitTick - timeline.LastDodgeStartTick < Dodge.InvulnerabilityTicks;
        }

        private CombatTimeline EndAttackPhases(CombatTimeline timeline, uint tick)
        {
            if (!timeline.HasAttacked || tick < timeline.LastAttackStartTick)
            {
                return timeline;
            }

            uint start = timeline.LastAttackStartTick;
            uint elapsed = tick - start;
            uint activeEnd = Attack.WindupTicks + Attack.ActiveTicks;
            uint recoveryEnd = activeEnd + Attack.RecoveryTicks;
            CombatTimeline advanced = timeline;

            if (elapsed >= Attack.WindupTicks)
            {
                advanced = Fire(advanced, CombatActionTrigger.WindupEnd, start + Attack.WindupTicks);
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

        private CombatTimeline EndDodge(CombatTimeline timeline, uint tick)
        {
            bool hasWindowEnded =
                timeline.HasDodged
                && tick >= timeline.LastDodgeStartTick
                && tick - timeline.LastDodgeStartTick >= Dodge.InvulnerabilityTicks;
            return hasWindowEnded
                ? Fire(timeline, CombatActionTrigger.DodgeEnd, timeline.LastDodgeStartTick + Dodge.InvulnerabilityTicks)
                : timeline;
        }

        // The table refuses the end of a phase the character is not in, such as those of an attack a dodge cancelled.
        private static CombatTimeline Fire(CombatTimeline timeline, CombatActionTrigger trigger, uint tick)
        {
            return CombatActionTransitions.TryGetNext(timeline.State, trigger, out CombatActionState next)
                ? timeline.WithState(next, tick)
                : timeline;
        }
    }
}
