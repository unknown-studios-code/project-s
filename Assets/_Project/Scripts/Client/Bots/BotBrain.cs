// UnityEngine spells its math helpers Mathf.
// cspell:words Mathf
using System;
using System.Collections.Generic;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;
using Random = System.Random;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// Decides what a load-test bot does on its decision ticks: it goes after the nearest character within the engage
    /// range and attacks it within reach, dodges when a character within reach starts an attack, dodges and
    /// jumps now and then at random, and wanders around the arena when nobody is near. Every attack and dodge it chooses passes the attack
    /// and dodge rules the server checks, so a bot sends only requests the server accepts.
    /// </summary>
    /// <remarks>
    /// It keeps a combat timeline of the actions it chose and checks each new one on every tick within
    /// <see cref="TimingMarginTicks"/> of the decision, because the server counts the same actions on slightly
    /// different ticks. It holds its actions while it may already be dead on the server: while the attacks it saw
    /// start may have hit it before their outcome reached its client, and its health is no more than those hits could
    /// take. Its random choices come from its seed, so the same seed and the same inputs give the same intents.
    /// </remarks>
    internal sealed class BotBrain
    {
        /// <summary>
        /// Ticks before and after a decision on which the rules must also allow its action. The server runs an attack
        /// as soon as it arrives but a dodge only when its movement tick leaves the server's queue, up to five ticks
        /// later (the PredictionManager's maximum queued replicates), and both clocks jitter by about a tick.
        /// </summary>
        internal const uint TimingMarginTicks = 6;

        // A wander destination this close counts as reached, so the bot picks the next one instead of circling it.
        private const float ArrivalMeters = 1f;

        private readonly BotSettings _settings;
        private readonly AttackRules _attackRules;
        private readonly DodgeRules _dodgeRules;
        private readonly Random _random;
        private CombatTimeline _timeline;
        private Vector2 _wanderDestination;
        private bool _hasWanderDestination;
        private float _aimYawDegrees;
        private bool _isThreatened;
        private int _pendingHitCount;
        private uint _pendingHitsEndTick;
        private int _lastHealth;
        private int _largestHealthDrop;

        /// <param name="attackRules">The basic attack's rules, with the timings the server sent.</param>
        /// <param name="dodgeRules">The dodge's rules, with the ticks the server sent.</param>
        public BotBrain(BotSettings settings, AttackRules attackRules, DodgeRules dodgeRules)
        {
            _settings = settings;
            _attackRules = attackRules;
            _dodgeRules = dodgeRules;
            _random = new Random(settings.Seed);
        }

        /// <summary>
        /// Gets whether the bot decides on a tick: one tick in every <see cref="BotSettings.DecisionTicks"/>, offset by
        /// its seed, so bots with different seeds spread their decisions over the ticks.
        /// </summary>
        public bool IsDecisionTick(uint tick)
        {
            return (tick + (uint)_settings.Seed) % (uint)_settings.DecisionTicks == 0;
        }

        /// <summary>Tells the brain that another character started an attack.</summary>
        /// <param name="tick">The local tick the bot's client saw the attack start on.</param>
        /// <param name="position">Where the bot stands.</param>
        /// <param name="attackerPosition">Where the attacker stands.</param>
        public void ObserveAttackStart(uint tick, Vector2 position, Vector2 attackerPosition)
        {
            float distance = Vector2.Distance(position, attackerPosition);
            if (distance > _settings.EngageMeters)
            {
                return;
            }

            // The server hits a windup after it accepted the attack, and the client heard of the attack after that,
            // so the hit's outcome reaches the client within a windup of now; the margin covers the clocks.
            _pendingHitCount = tick <= _pendingHitsEndTick ? _pendingHitCount + 1 : 1;
            _pendingHitsEndTick = tick + _attackRules.Timings.WindupTicks + TimingMarginTicks;
            _isThreatened |= distance <= _settings.ReachMeters;
        }

        /// <summary>Decides what the bot does until its next decision. Call it on decision ticks only.</summary>
        public BotIntent Decide(BotSituation situation)
        {
            TrackHealth(situation.Health);
            bool hasTarget = TryFindNearest(situation, out Vector2 target);
            Vector2 direction = hasTarget ? Approach(situation.Position, target) : Wander(situation.Position);
            bool isTargetInReach = hasTarget && Vector2.Distance(situation.Position, target) <= _settings.ReachMeters;
            BotAction action = CanAct(situation) ? ChooseAction(situation, isTargetInReach) : BotAction.None;
            _isThreatened = false;

            return new BotIntent(direction, _aimYawDegrees, action);
        }

        private void TrackHealth(int health)
        {
            // A drop between two decisions may hold more than one hit, which only makes the bot more careful.
            if (health < _lastHealth)
            {
                _largestHealthDrop = Math.Max(_largestHealthDrop, _lastHealth - health);
            }

            _lastHealth = health;
        }

        private bool TryFindNearest(BotSituation situation, out Vector2 nearest)
        {
            IReadOnlyList<Vector2> others = situation.Others;
            float nearestSquared = _settings.EngageMeters * _settings.EngageMeters;
            bool hasFound = false;
            nearest = default;

            for (int i = 0; i < others.Count; i++)
            {
                float squared = (others[i] - situation.Position).sqrMagnitude;
                if (squared <= nearestSquared)
                {
                    nearestSquared = squared;
                    nearest = others[i];
                    hasFound = true;
                }
            }

            return hasFound;
        }

        private Vector2 Approach(Vector2 position, Vector2 target)
        {
            Vector2 offset = target - position;
            float distance = offset.magnitude;
            FaceToward(offset);

            // Within reach the bot stands and swings; walking on would only push into its target.
            return distance > _settings.ReachMeters ? offset / distance : Vector2.zero;
        }

        private Vector2 Wander(Vector2 position)
        {
            bool hasArrived = (_wanderDestination - position).sqrMagnitude <= ArrivalMeters * ArrivalMeters;
            if (!_hasWanderDestination || hasArrived)
            {
                _wanderDestination = PickWanderDestination();
                _hasWanderDestination = true;
            }

            Vector2 direction = (_wanderDestination - position).normalized;
            FaceToward(direction);
            return direction;
        }

        // A point uniform over the wander disc around the arena's center, which is the world origin.
        private Vector2 PickWanderDestination()
        {
            float angle = (float)(_random.NextDouble() * 2.0 * Math.PI);

            // The square root spreads the points evenly over the area instead of crowding the center.
            float radius = _settings.WanderMeters * (float)Math.Sqrt(_random.NextDouble());
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
        }

        private void FaceToward(Vector2 offset)
        {
            if (offset.sqrMagnitude > 0f)
            {
                _aimYawDegrees = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
            }
        }

        // A dead bot is refused as Dead, and so is one the server has already killed with a hit whose outcome has not
        // reached this client: the bot waits while the hits it saw coming could have taken all its health.
        private bool CanAct(BotSituation situation)
        {
            if (HealthRules.IsDead(situation.Health))
            {
                return false;
            }

            bool hasPendingHits = situation.Tick <= _pendingHitsEndTick;
            return !hasPendingHits || situation.Health > _largestHealthDrop * _pendingHitCount;
        }

        private BotAction ChooseAction(BotSituation situation, bool isTargetInReach)
        {
            if (_isThreatened && TryStartDodge(situation))
            {
                return BotAction.Dodge;
            }

            if (isTargetInReach && TryStartAttack(situation.Tick))
            {
                return BotAction.Attack;
            }

            bool wantsRandomDodge = _random.NextDouble() < _settings.DodgeChance;
            if (wantsRandomDodge && TryStartDodge(situation))
            {
                return BotAction.Dodge;
            }

            return ShouldJump() && JumpRules.CheckJump(situation.Phase).IsAllowed ? BotAction.Jump : BotAction.None;
        }

        // A bot that never jumps draws no number for it, so its seed gives the same fight as before bots could jump.
        private bool ShouldJump()
        {
            return _settings.JumpChance > 0f && _random.NextDouble() < _settings.JumpChance;
        }

        private bool TryStartAttack(uint tick)
        {
            for (uint marginTick = GetFirstMarginTick(tick); marginTick <= tick + TimingMarginTicks; marginTick++)
            {
                if (_attackRules.CheckAttack(AdvanceTo(marginTick), marginTick) != AttackCheck.Allowed)
                {
                    return false;
                }
            }

            _timeline = _attackRules.StartAttack(AdvanceTo(tick), tick);
            return true;
        }

        private bool TryStartDodge(BotSituation situation)
        {
            uint tick = situation.Tick;
            for (uint marginTick = GetFirstMarginTick(tick); marginTick <= tick + TimingMarginTicks; marginTick++)
            {
                CombatTimeline timeline = AdvanceTo(marginTick);
                if (_dodgeRules.CheckDodge(timeline, marginTick, situation.Phase) != DodgeCheck.Allowed)
                {
                    return false;
                }
            }

            _timeline = _dodgeRules.StartDodge(AdvanceTo(tick), tick);
            return true;
        }

        private static uint GetFirstMarginTick(uint tick)
        {
            return tick > TimingMarginTicks ? tick - TimingMarginTicks : 0;
        }

        // The attack rules end the attack's phases and the dodge rules end a dodge, as the server's checks do.
        private CombatTimeline AdvanceTo(uint tick)
        {
            return _dodgeRules.AdvanceTo(_attackRules.AdvanceTo(_timeline, tick), tick);
        }
    }
}
