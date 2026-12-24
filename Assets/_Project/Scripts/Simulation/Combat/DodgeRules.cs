using System;
using System.Numerics;
using ProjectS.Simulation.Characters;

namespace ProjectS.Simulation.Combat
{
    /// <summary>
    /// The rules of the dodge: when a character may start one, the tick its Dodge state ends, which hits it absorbs,
    /// and the dash it moves by (GDD, Combat: a dodge with about 300 to 400 ms of invulnerability, which cancels
    /// Windup and Recovery but not Active, and starts from the ground only). The server decides with them, and client prediction dashes and gates its
    /// presses with the same rules.
    /// </summary>
    /// <remarks>
    /// Yaws are in degrees clockwise from world Z, and dash displacements are on the ground plane, X then Z, in meters,
    /// as in <c>MovementRules</c>. A timeline's attack phases are advanced by <see cref="AttackRules.AdvanceTo"/>; its
    /// dodge by <see cref="AdvanceTo"/>.
    /// </remarks>
    public readonly struct DodgeRules
    {
        private const float HalfTurnDegrees = 180f;
        private const float RadiansPerDegree = MathF.PI / HalfTurnDegrees;

        private readonly DodgeDefinition _definition;

        /// <summary>Initializes a new instance of the <see cref="DodgeRules"/> struct.</summary>
        /// <param name="definition">The dodge's cooldown, invulnerability and dash distance.</param>
        public DodgeRules(DodgeDefinition definition)
        {
            _definition = definition;
        }

        /// <summary>Gets the dodge's cooldown, invulnerability and dash distance.</summary>
        public DodgeDefinition Definition => _definition;

        /// <summary>
        /// Gets how far one tick of the dash moves a character: the dash distance spread evenly over the
        /// invulnerability window, in meters.
        /// </summary>
        public float DashMetersPerTick => _definition.DistanceMeters / _definition.InvulnerabilityTicks;

        /// <summary>Gets the timeline as it stands on a tick, with a dodge whose window has ended by then back in Idle.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="tick">The tick to advance to. A tick before the last dodge started leaves it unchanged.</param>
        /// <returns>
        /// The timeline in Idle from the dodge start plus the invulnerability when it is in Dodge and that tick has
        /// come; otherwise the timeline unchanged.
        /// </returns>
        public CombatTimeline AdvanceTo(CombatTimeline timeline, uint tick)
        {
            if (!timeline.HasDodged || tick < timeline.LastDodgeStartTick)
            {
                return timeline;
            }

            bool hasWindowEnded = tick - timeline.LastDodgeStartTick >= _definition.InvulnerabilityTicks;
            return
                hasWindowEnded
                && CombatActionTransitions.TryGetNext(
                    timeline.State,
                    CombatActionTrigger.DodgeEnd,
                    out CombatActionState next
                )
                ? timeline.WithState(next, timeline.LastDodgeStartTick + _definition.InvulnerabilityTicks)
                : timeline;
        }

        /// <summary>Checks whether a character may start a dodge on a tick.</summary>
        /// <param name="current">
        /// The character's timeline as it stands on <paramref name="tick"/>: advanced by
        /// <see cref="AttackRules.AdvanceTo"/> and by <see cref="AdvanceTo"/>.
        /// </param>
        /// <param name="tick">The tick the dodge would start on.</param>
        /// <param name="phase">How the character's body moves before that tick.</param>
        /// <returns>
        /// <see cref="DodgeCheck.Airborne"/> when the character is in the air; <see cref="DodgeCheck.WrongState"/>
        /// when the state refuses dodge input (Active, or a dodge still running);
        /// <see cref="DodgeCheck.OnCooldown"/> when fewer than the cooldown ticks have passed since the last dodge
        /// started; otherwise <see cref="DodgeCheck.Allowed"/>.
        /// </returns>
        public DodgeCheck CheckDodge(CombatTimeline current, uint tick, MovementPhase phase)
        {
            if (phase == MovementPhase.Airborne)
            {
                return DodgeCheck.Airborne;
            }

            if (!CombatActionTransitions.TryGetNext(current.State, CombatActionTrigger.DodgeInput, out _))
            {
                return DodgeCheck.WrongState;
            }

            bool isOnCooldown =
                current.HasDodged
                && tick >= current.LastDodgeStartTick
                && tick - current.LastDodgeStartTick < _definition.CooldownTicks;
            return isOnCooldown ? DodgeCheck.OnCooldown : DodgeCheck.Allowed;
        }

        /// <summary>Starts a dodge on a tick. Call <see cref="CheckDodge"/> first.</summary>
        /// <param name="current">The character's timeline as it stands on <paramref name="tick"/>, as for <see cref="CheckDodge"/>.</param>
        /// <param name="tick">The tick the dodge starts on.</param>
        /// <returns>
        /// The timeline in Dodge, begun and counted as the last dodge start on <paramref name="tick"/>, which cancels a
        /// Windup or a Recovery; or <paramref name="current"/> unchanged when the state refuses dodge input.
        /// </returns>
        public CombatTimeline StartDodge(CombatTimeline current, uint tick)
        {
            return CombatActionTransitions.TryGetNext(
                current.State,
                CombatActionTrigger.DodgeInput,
                out CombatActionState next
            )
                ? current.WithDodgeStart(next, tick)
                : current;
        }

        /// <summary>Gets whether a character's last dodge protects it from a hit resolving on a tick.</summary>
        /// <param name="timeline">The character's timeline as last recorded.</param>
        /// <param name="hitTick">The tick the hit resolves on.</param>
        /// <returns>
        /// True from the tick the last dodge started through its last invulnerable tick, the start plus the
        /// invulnerability minus one; false before the start, from the first tick after, and for a character that
        /// never dodged.
        /// </returns>
        public bool IsInvulnerable(CombatTimeline timeline, uint hitTick)
        {
            return timeline.HasDodged
                && hitTick >= timeline.LastDodgeStartTick
                && hitTick - timeline.LastDodgeStartTick < _definition.InvulnerabilityTicks;
        }

        /// <summary>Gets the yaw a dodge dashes toward, from the input of the tick that asked for it.</summary>
        /// <param name="directionX">The move input along world X, in input units.</param>
        /// <param name="directionZ">The move input along world Z, in input units.</param>
        /// <param name="aimYawDegrees">The yaw the character aims at, in degrees.</param>
        /// <returns>
        /// The direction of the move input when there is one; backward from the aim (the aim plus half a turn, not
        /// wrapped) when the character stands still. In degrees.
        /// </returns>
        public float GetDashYawDegrees(sbyte directionX, sbyte directionZ, float aimYawDegrees)
        {
            if (directionX == 0 && directionZ == 0)
            {
                return aimYawDegrees + HalfTurnDegrees;
            }

            return MathF.Atan2(directionX, directionZ) / RadiansPerDegree;
        }

        /// <summary>Gets how far one tick of the dash moves a character.</summary>
        /// <param name="dashYawDegrees">The yaw the dash goes toward, in degrees.</param>
        /// <returns>
        /// A displacement <see cref="DashMetersPerTick"/> long toward the yaw, so the ticks of the invulnerability
        /// window together cover the dash distance.
        /// </returns>
        public Vector2 GetDashDisplacement(float dashYawDegrees)
        {
            float radians = dashYawDegrees * RadiansPerDegree;
            float stepMeters = DashMetersPerTick;
            return new Vector2(MathF.Sin(radians) * stepMeters, MathF.Cos(radians) * stepMeters);
        }
    }
}
