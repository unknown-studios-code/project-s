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
    /// attack's maximum targets, and those it kills are scheduled to respawn. A target whose dodge covers the hit tick
    /// absorbs the hit: it loses nothing and takes no target slot. No message is sent per hit; observers see the health
    /// change. Every buffer is allocated once, for the most characters the server holds.
    /// </summary>
    internal sealed class HitResolver : IDisposable
    {
        // The rollback shows the world this many ticks before the rewind tick: the RollbackManager's Interpolation in
        // Main.unity, which RollbackSettingsTests keeps equal to this.
        internal const uint RollbackInterpolationTicks = 5;

        private static readonly ProfilerMarker _resolveMarker = new("HitResolver.ResolveDueHits");

        private readonly CombatTimelineRegistry _combatants;
        private readonly IHitValidator _validator;
        private readonly CharacterRespawner _respawner;
        private readonly DodgeRules _dodgeRules;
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
        /// <param name="dodgeRules">The dodge whose invulnerability a target's last dodge start is checked against.</param>
        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public HitResolver(
            CombatTimelineRegistry combatants,
            IHitValidator validator,
            CharacterRespawner respawner,
            AttackDefinition attack,
            DodgeRules dodgeRules,
            int capacity
        )
        {
            _combatants = combatants;
            _validator = validator;
            _respawner = respawner;
            _dodgeRules = dodgeRules;
            _damage = attack.Damage;
            _maximumTargets = attack.MaximumTargets;
            _pendingHits = new PendingHit[capacity];
            _targets = new CharacterId[capacity];
            _struckTargets = new CharacterId[attack.MaximumTargets];
            _killedThisTick = new CharacterId[capacity];
        }

        /// <summary>
        /// Raised once per target a swing reaches: landed when it lost the damage, absorbed when its dodge covered
        /// the hit tick. A target skipped (the attacker itself, one already struck, the dead) raises nothing.
        /// </summary>
        public event Action<HitResolution> HitResolved;

        public int PendingHitCount => _pendingCount;

        /// <summary>
        /// Starts resolving hits on every server tick, after the tick's movement replicates: a dodge accepted on the
        /// hit tick is on the target's timeline by then, so its invulnerability covers that tick as the rules count it.
        /// </summary>
        public void Initialize(TimeManager timeManager)
        {
            _timeManager = timeManager;
            _timeManager.OnPostTick += OnTimeManagerPostTick;
        }

        public void Dispose()
        {
            _timeManager.OnPostTick -= OnTimeManagerPostTick;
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

        /// <summary>Drops the hit an attacker has pending, as a dodge that cancels its Windup does; none is fine.</summary>
        public void CancelPendingHit(CharacterId attacker)
        {
            int kept = 0;
            for (int i = 0; i < _pendingCount; i++)
            {
                if (!_pendingHits[i].Attacker.Equals(attacker))
                {
                    _pendingHits[kept] = _pendingHits[i];
                    kept++;
                }
            }

            _pendingCount = kept;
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

        // FishNet raises OnPostTick before it advances Tick, so this is still the tick the replicates just ran.
        private void OnTimeManagerPostTick()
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
                Strike(hit, _targets[i], tick);
            }
        }

        // An attacker that left the arena, or died before this tick, lands nothing. One killed earlier in this same
        // tick swung while alive, so two characters that hit each other on one tick can both die.
        private bool CanLandHit(CharacterId attacker)
        {
            return _combatants.TryGetDamageable(attacker, out IDamageable damageable)
                && (!damageable.IsDead || Array.IndexOf(_killedThisTick, attacker, 0, _killedCount) >= 0);
        }

        private void Strike(PendingHit hit, CharacterId target, uint tick)
        {
            // The attacker, a target already struck by this swing (a second collider of it), the dead, and a swing at
            // the body of a target that has come back elsewhere since are skipped.
            if (
                target.Equals(hit.Attacker)
                || Array.IndexOf(_struckTargets, target, 0, _struckCount) >= 0
                || !_combatants.TryGetDamageable(target, out IDamageable damageable)
                || damageable.IsDead
                || IsRewoundBeforeRespawn(hit, target)
            )
            {
                return;
            }

            // Absorbed by a dodge: the target's invulnerability covers the tick the hit resolves on.
            if (_dodgeRules.IsInvulnerable(_combatants.GetTimeline(target), hit.HitTick))
            {
                RaiseHitResolved(new HitResolution(hit.Attacker, target, HitOutcome.AbsorbedByDodge));
                return;
            }

            damageable.ApplyDamage(_damage);
            _struckTargets[_struckCount] = target;
            _struckCount++;
            RaiseHitResolved(new HitResolution(hit.Attacker, target, HitOutcome.Landed));

            if (damageable.IsDead)
            {
                _killedThisTick[_killedCount] = target;
                _killedCount++;
                _combatants.SetRespawnTick(target, _respawner.Schedule(target, tick));
            }
        }

        private bool IsRewoundBeforeRespawn(PendingHit hit, CharacterId target)
        {
            if (!_combatants.TryGetRespawnTick(target, out uint respawnTick))
            {
                return false;
            }

            // FishNet rewinds past the tick by the view's fraction of one, so a view between ticks also shows part of
            // the tick before: on the first tick that shows the respawn, that part is the body.
            uint firstTickBack = respawnTick + RollbackInterpolationTicks;
            PreciseTick rewind = hit.RewindTick;
            return rewind.Tick < firstTickBack || (rewind.Tick == firstTickBack && rewind.PercentAsDouble > 0d);
        }

        private void RaiseHitResolved(HitResolution resolution)
        {
            HitResolved?.Invoke(resolution);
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
