// cspell:words hitbox Respawner
using System;
using FishNet.Managing.Timing;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Resolves each accepted attack once, on the tick its hitbox opens: the <see cref="IHitValidator"/> finds who the
    /// hitbox touched on the attacker's view, each of them loses the attack's damage once, closest first and up to the
    /// attack's maximum targets, and those it kills are scheduled to respawn. No message is sent per hit; observers
    /// see the health change. Every buffer is allocated once, for the most characters the server holds.
    /// </summary>
    internal sealed class HitResolver : IDisposable
    {
        private static readonly ProfilerMarker _resolveMarker = new("HitResolver.ResolveDueHits");

        private readonly CombatTimelineRegistry _combatants;
        private readonly IHitValidator _validator;
        private readonly CharacterRespawner _respawner;
        private readonly int _damage;
        private readonly int _maximumTargets;
        private readonly PendingHit[] _pendingHits;
        private readonly CharacterId[] _targets;
        private readonly CharacterId[] _struckTargets;
        private readonly CharacterId[] _killedThisTick;
        private int _pendingCount;
        private int _struckCount;
        private int _killedCount;
        private TimeManager _timeManager;

        /// <param name="attack">The attack whose damage and maximum targets every hit applies.</param>
        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public HitResolver(
            CombatTimelineRegistry combatants,
            IHitValidator validator,
            CharacterRespawner respawner,
            AttackDefinition attack,
            int capacity
        )
        {
            _combatants = combatants;
            _validator = validator;
            _respawner = respawner;
            _damage = attack.Damage;
            _maximumTargets = attack.MaximumTargets;
            _pendingHits = new PendingHit[capacity];
            _targets = new CharacterId[capacity];
            _struckTargets = new CharacterId[attack.MaximumTargets];
            _killedThisTick = new CharacterId[capacity];
        }

        public int PendingHitCount => _pendingCount;

        /// <summary>Starts resolving hits on every server tick.</summary>
        public void Initialize(TimeManager timeManager)
        {
            _timeManager = timeManager;
            _timeManager.OnTick += OnTimeManagerTick;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
        }

        /// <summary>Queues the hit of an accepted attack until its hit tick.</summary>
        /// <exception cref="InvalidOperationException">More hits wait than the characters in the arena.</exception>
        public void Schedule(PendingHit hit)
        {
            // An attack starts only from Idle, after the last hit resolved, so each character has one hit at most:
            // only attackers that left before their hit tick can fill the queue.
            if (_pendingCount == _pendingHits.Length)
            {
                DropDepartedAttackers();
            }

            if (_pendingCount == _pendingHits.Length)
            {
                throw new InvalidOperationException("More hits are pending than characters are in the arena.");
            }

            _pendingHits[_pendingCount] = hit;
            _pendingCount++;
        }

        /// <summary>Resolves, in the order they were queued, every hit whose tick has come by <paramref name="tick"/>.</summary>
        public void ResolveDueHits(uint tick)
        {
            using (_resolveMarker.Auto())
            {
                _killedCount = 0;
                int kept = 0;

                for (int i = 0; i < _pendingCount; i++)
                {
                    PendingHit hit = _pendingHits[i];
                    if (hit.HitTick <= tick)
                    {
                        Resolve(hit, tick);
                        continue;
                    }

                    _pendingHits[kept] = hit;
                    kept++;
                }

                _pendingCount = kept;
            }
        }

        private void OnTimeManagerTick()
        {
            ResolveDueHits(_timeManager.Tick);
        }

        private void Resolve(PendingHit hit, uint tick)
        {
            if (!CanLandHit(hit.Attacker))
            {
                return;
            }

            int found = _validator.FindTargets(hit, _targets);
            _struckCount = 0;

            for (int i = 0; i < found && _struckCount < _maximumTargets; i++)
            {
                Strike(hit.Attacker, _targets[i], tick);
            }
        }

        // An attacker that left the arena, or died before this tick, lands nothing. One killed earlier in this same
        // tick swung while alive, so two characters that hit each other on one tick can both die.
        private bool CanLandHit(CharacterId attacker)
        {
            return _combatants.TryGetDamageable(attacker, out IDamageable damageable)
                && (!damageable.IsDead || Array.IndexOf(_killedThisTick, attacker, 0, _killedCount) >= 0);
        }

        private void Strike(CharacterId attacker, CharacterId target, uint tick)
        {
            // The attacker, a target already struck by this swing (a second collider of it) and the dead are skipped.
            if (
                target.Equals(attacker)
                || Array.IndexOf(_struckTargets, target, 0, _struckCount) >= 0
                || !_combatants.TryGetDamageable(target, out IDamageable damageable)
                || damageable.IsDead
            )
            {
                return;
            }

            damageable.ApplyDamage(_damage);
            _struckTargets[_struckCount] = target;
            _struckCount++;

            if (damageable.IsDead)
            {
                _killedThisTick[_killedCount] = target;
                _killedCount++;
                _respawner.Schedule(target, tick);
            }
        }

        private void DropDepartedAttackers()
        {
            int kept = 0;
            for (int i = 0; i < _pendingCount; i++)
            {
                if (_combatants.TryGetDamageable(_pendingHits[i].Attacker, out _))
                {
                    _pendingHits[kept] = _pendingHits[i];
                    kept++;
                }
            }

            _pendingCount = kept;
        }
    }
}
