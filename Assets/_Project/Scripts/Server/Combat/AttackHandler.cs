using FishNet.Managing.Timing;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// The server's decision on every attack request. It checks the sender's ownership, the request rate, death, the
    /// combat state, the cooldown and the view tick, in that order, before anything else changes; then it records
    /// the Windup and queues the hit for the tick the hitbox opens. Each refusal is logged once with the character's
    /// ID, the tick and the reason.
    /// </summary>
    /// <remarks>
    /// The rate is checked right after ownership, and every request that passes it counts toward it, so a client that
    /// spams the attack key is refused as over the rate whatever else is wrong with its requests. The cooldown alone
    /// would hide the spam: it already refuses most of those requests, and only accepted attacks start it. A client can
    /// send thousands of requests a second, so only the first one over the rate in a second is logged and answered; the
    /// others are counted.
    /// </remarks>
    internal sealed class AttackHandler : IAttackHandler
    {
        private const string RequestType = nameof(AttackRequest);
        private const string OverRateReason = nameof(AttackRejectionReason.OverRate);

        private static readonly ProfilerMarker _handleMarker = new("AttackHandler.Handle");

        private readonly AttackRules _rules;
        private readonly DodgeRules _dodgeRules;
        private readonly CombatTimelineRegistry _combatants;
        private readonly RequestRateLimiter _rateLimiter;
        private readonly HitResolver _hitResolver;
        private readonly uint _maximumRewindTicks;
        private readonly IRejectionLogger _rejectionLogger;

        /// <param name="dodgeRules">The dodge whose end returns a character to Idle, where it may attack again.</param>
        /// <param name="maximumRewindTicks">Oldest view, in ticks behind the server, that a request may carry.</param>
        public AttackHandler(
            AttackRules rules,
            DodgeRules dodgeRules,
            CombatTimelineRegistry combatants,
            RequestRateLimiter rateLimiter,
            HitResolver hitResolver,
            uint maximumRewindTicks,
            IRejectionLogger rejectionLogger
        )
        {
            _rules = rules;
            _dodgeRules = dodgeRules;
            _combatants = combatants;
            _rateLimiter = rateLimiter;
            _hitResolver = hitResolver;
            _maximumRewindTicks = maximumRewindTicks;
            _rejectionLogger = rejectionLogger;
        }

        /// <summary>Lets a character that just spawned attack and be hit.</summary>
        public void Add(CharacterId character, IDamageable damageable)
        {
            _combatants.Add(character, damageable);
        }

        /// <summary>Forgets a character that left the arena; a hit it still had pending lands nothing.</summary>
        public void Remove(CharacterId character)
        {
            _combatants.Remove(character);
            _rateLimiter.Remove(character);
        }

        public AttackRejectionReason Handle(AttackReceipt receipt, AttackRequest request)
        {
            using (_handleMarker.Auto())
            {
                // The attack rules advance the attack's phases; a dodge returns to Idle only through the dodge rules.
                CombatTimeline timeline = _dodgeRules.AdvanceTo(
                    _combatants.GetTimeline(receipt.Character),
                    receipt.Tick
                );
                AttackRejectionReason rejection = Check(receipt, request, timeline);

                if (rejection != AttackRejectionReason.None)
                {
                    LogRejection(receipt, rejection);
                    return rejection;
                }

                Start(receipt, request, timeline);
                return AttackRejectionReason.None;
            }
        }

        private void LogRejection(AttackReceipt receipt, AttackRejectionReason rejection)
        {
            bool isRepeat = rejection == AttackRejectionReason.OverRateAgain;
            string reason = isRepeat ? OverRateReason : rejection.ToString();
            _rejectionLogger.LogRejection(
                new RequestRejection(receipt.Character, RequestType, reason, receipt.Tick, isRepeat)
            );
        }

        private AttackRejectionReason Check(AttackReceipt receipt, AttackRequest request, CombatTimeline timeline)
        {
            if (!receipt.IsSenderOwner)
            {
                return AttackRejectionReason.NotOwner;
            }

            if (!_rateLimiter.TryAcquire(receipt.Character, receipt.Tick))
            {
                return _rateLimiter.TryReportRefusal(receipt.Character, receipt.Tick)
                    ? AttackRejectionReason.OverRate
                    : AttackRejectionReason.OverRateAgain;
            }

            if (!_combatants.TryGetDamageable(receipt.Character, out IDamageable damageable) || damageable.IsDead)
            {
                return AttackRejectionReason.Dead;
            }

            AttackCheck check = _rules.CheckAttack(timeline, receipt.Tick);
            if (check == AttackCheck.WrongState)
            {
                return AttackRejectionReason.WrongState;
            }

            if (check == AttackCheck.OnCooldown)
            {
                return AttackRejectionReason.OnCooldown;
            }

            return CheckViewTick(receipt.Tick, request.ViewTick.Tick);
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

        private void Start(AttackReceipt receipt, AttackRequest request, CombatTimeline timeline)
        {
            _combatants.SetTimeline(receipt.Character, _rules.StartAttack(timeline, receipt.Tick));

            // The hit resolves a windup after the server accepted it, against the others as the attacker saw them a
            // windup after its own view: the moment its hitbox opened on its screen (GDD, Technical Constraints).
            PreciseTick view = request.ViewTick;
            var rewindTick = new PreciseTick(view.Tick + _rules.Timings.WindupTicks, view.PercentAsByte);
            var hit = new PendingHit(receipt.Character, _rules.GetHitTick(receipt.Tick), rewindTick, request.AimYaw);
            _hitResolver.Schedule(hit);
        }
    }
}
