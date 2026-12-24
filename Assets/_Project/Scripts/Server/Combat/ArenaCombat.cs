using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// The fight in the arena, decided by the server. It is told who joins and leaves, every attack and dodge somebody asks
    /// for, and when each tick starts and ends. It answers whether an action started, hurts whoever a swing reaches on the
    /// tick its hitbox opens, brings the dead back, and raises every hit.
    /// </summary>
    /// <remarks>
    /// Within a tick the order is <see cref="StartTick"/>, then everyone's movement with the dodges in it, then
    /// <see cref="EndTick"/>: a dodge accepted on the tick a hit lands still protects from it. A refused action changes
    /// nothing, and is logged once with the character's ID, the tick and the reason.
    /// </remarks>
    internal sealed class ArenaCombat : IAttackHandler
    {
        private const string AttackRequestType = nameof(AttackRequest);
        private const string DodgeRequestType = nameof(MoveActions.Dodge);
        private const string DeadReason = nameof(AttackRejectionReason.Dead);
        private const string OverRateReason = nameof(AttackRejectionReason.OverRate);

        private static readonly ProfilerMarker _attackMarker = new("ArenaCombat.Handle");
        private static readonly ProfilerMarker _dodgeMarker = new("ArenaCombat.TryStartDodge");

        private readonly Dictionary<CharacterId, CombatantState> _combatants;
        private readonly CombatActionRules _rules;
        private readonly uint _maximumRewindTicks;
        private readonly RequestRateLimiter _attackRate;
        private readonly RespawnQueue _respawnQueue;
        private readonly HitResolver _hits;
        private readonly IRejectionLogger _rejectionLogger;

        /// <param name="settings">The values the fight is decided with.</param>
        /// <param name="hitValidator">Finds who a swing touches, on the view its attacker saw.</param>
        /// <param name="rejectionLogger">Where every refused action goes.</param>
        public ArenaCombat(ArenaCombatSettings settings, IHitValidator hitValidator, IRejectionLogger rejectionLogger)
        {
            _combatants = new Dictionary<CharacterId, CombatantState>(settings.Capacity);
            _rules = settings.Rules;
            _maximumRewindTicks = settings.MaximumRewindTicks;
            _attackRate = new RequestRateLimiter(settings.AttackRate, settings.Capacity);
            _respawnQueue = new RespawnQueue(_combatants, settings.RespawnTicks, settings.Capacity);
            _hits = new HitResolver(_combatants, hitValidator, _respawnQueue, settings);
            _rejectionLogger = rejectionLogger;
        }

        /// <summary>
        /// Raised once per target a swing reaches: landed when it lost the damage, absorbed when its dodge covered the tick.
        /// </summary>
        public event Action<HitResolution> HitResolved
        {
            add => _hits.HitResolved += value;
            remove => _hits.HitResolved -= value;
        }

        /// <summary>Lets a combatant attack and be attacked from now on, idle.</summary>
        public void Join(ICombatant combatant)
        {
            _combatants.Add(combatant.Id, new CombatantState(combatant));
        }

        /// <summary>Forgets a combatant: a swing it had started lands nothing, and it does not come back if it was dead.</summary>
        public void Leave(CharacterId combatant)
        {
            _combatants.Remove(combatant);
            _attackRate.Remove(combatant);
        }

        /// <summary>Brings back the dead whose time has come, before anyone moves.</summary>
        public void StartTick(uint tick)
        {
            _respawnQueue.RespawnDue(tick);
        }

        /// <summary>Lands every hit whose hitbox opens on this tick, after everyone has moved.</summary>
        public void EndTick(uint tick)
        {
            _hits.ResolveDueHits(tick);
        }

        /// <summary>
        /// Starts the attack a request asks for, unless its sender does not own the character, sends too many, is dead, is
        /// in another action, is on cooldown, or aimed at a world too old or not there yet. Checked in that order.
        /// </summary>
        /// <remarks>
        /// The rate comes right after the ownership, and every request that passes it counts toward it: the cooldown would
        /// hide a client that spams the attack, as it already refuses most of those requests. A client can send thousands a
        /// second, so only the first one over the rate in a window is logged and answered; the others are counted.
        /// </remarks>
        public AttackRejectionReason Handle(AttackReceipt receipt, AttackRequest request)
        {
            using (_attackMarker.Auto())
            {
                AttackRejectionReason rejection = TryStartAttack(receipt, request);
                if (rejection != AttackRejectionReason.None)
                {
                    LogAttackRejection(receipt, rejection);
                }

                return rejection;
            }
        }

        /// <summary>
        /// Starts the dodge a character's movement asks for, unless it is dead, in the air, in an action that does not
        /// allow one, or on cooldown. A dodge during a Windup cancels the swing.
        /// </summary>
        /// <param name="phase">How the character's body moves before the tick.</param>
        /// <returns>True when the dodge started: the character is invulnerable from this tick.</returns>
        public bool TryStartDodge(CharacterId character, uint tick, MovementPhase phase)
        {
            using (_dodgeMarker.Auto())
            {
                if (!TryGetLiving(character, out CombatantState dodger))
                {
                    LogDodgeRejection(character, tick, DeadReason);
                    return false;
                }

                CombatActionResult dodge = _rules.StartDodge(dodger.Timeline, tick, phase);
                if (!dodge.IsAllowed)
                {
                    LogDodgeRejection(character, tick, dodge.Check.ToString());
                    return false;
                }

                // Only a swing still in its Windup has a hit waiting, since that hit lands as the Windup ends.
                _hits.Cancel(character);
                dodger.Timeline = dodge.Timeline;
                return true;
            }
        }

        private AttackRejectionReason TryStartAttack(AttackReceipt receipt, AttackRequest request)
        {
            if (!receipt.IsSenderOwner)
            {
                return AttackRejectionReason.NotOwner;
            }

            if (!_attackRate.TryAcquire(receipt.Character, receipt.Tick))
            {
                return _attackRate.TryReportRefusal(receipt.Character, receipt.Tick)
                    ? AttackRejectionReason.OverRate
                    : AttackRejectionReason.OverRateAgain;
            }

            if (!TryGetLiving(receipt.Character, out CombatantState attacker))
            {
                return AttackRejectionReason.Dead;
            }

            CombatActionResult attack = _rules.StartAttack(attacker.Timeline, receipt.Tick);
            AttackRejectionReason rejection = attack.IsAllowed
                ? CheckViewTick(receipt.Tick, request.ViewTick.Tick)
                : ToRejection(attack.Check);
            if (rejection == AttackRejectionReason.None)
            {
                attacker.Timeline = attack.Timeline;
                _hits.Schedule(CreateHit(receipt, request));
            }

            return rejection;
        }

        private bool TryGetLiving(CharacterId id, out CombatantState living)
        {
            return _combatants.TryGetValue(id, out living) && !living.Combatant.IsDead;
        }

        private AttackRejectionReason CheckViewTick(uint serverTick, uint viewTick)
        {
            if (viewTick > serverTick)
            {
                return AttackRejectionReason.TickInFuture;
            }

            return serverTick - viewTick > _maximumRewindTicks
                ? AttackRejectionReason.StaleTick
                : AttackRejectionReason.None;
        }

        private static AttackRejectionReason ToRejection(CombatActionCheck check)
        {
            return check == CombatActionCheck.OnCooldown
                ? AttackRejectionReason.OnCooldown
                : AttackRejectionReason.WrongState;
        }

        // The hit lands a windup after the server accepted the attack, against the others as the attacker saw them a windup
        // after its own view: the moment its hitbox opened on its screen (GDD, Technical Constraints).
        private PendingHit CreateHit(AttackReceipt receipt, AttackRequest request)
        {
            uint windupTicks = _rules.Attack.WindupTicks;
            PreciseTick view = request.ViewTick;
            var rewindTick = new PreciseTick(view.Tick + windupTicks, view.PercentAsByte);
            return new PendingHit(receipt.Character, receipt.Tick + windupTicks, rewindTick, request.AimYaw);
        }

        private void LogAttackRejection(AttackReceipt receipt, AttackRejectionReason rejection)
        {
            bool isRepeat = rejection == AttackRejectionReason.OverRateAgain;
            string reason = isRepeat ? OverRateReason : rejection.ToString();
            _rejectionLogger.LogRejection(
                new RequestRejection(receipt.Character, AttackRequestType, reason, receipt.Tick, isRepeat)
            );
        }

        private void LogDodgeRejection(CharacterId character, uint tick, string reason)
        {
            _rejectionLogger.LogRejection(new RequestRejection(character, DodgeRequestType, reason, tick));
        }
    }
}
