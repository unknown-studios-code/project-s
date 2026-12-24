using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Resolves each accepted attack once, on the tick its hitbox opens: the <see cref="IHitValidator"/> finds who the
    /// hitbox touched on the attacker's view, each of them loses the attack's damage once, closest first and up to the
    /// attack's maximum targets, and those it kills are queued to come back. A target whose dodge covers the hit tick
    /// absorbs the hit: it loses nothing and takes no target slot. No message is sent per hit; observers see the health
    /// change. Every buffer is allocated once, for the most combatants the arena holds.
    /// </summary>
    internal sealed class HitResolver
    {
        // The rollback shows the world this many ticks before the rewind tick: the RollbackManager's Interpolation in
        // Main.unity, which RollbackSettingsTests keeps equal to this.
        internal const uint RollbackInterpolationTicks = 5;

        private static readonly ProfilerMarker _resolveMarker = new("HitResolver.ResolveDueHits");

        private readonly Dictionary<CharacterId, CombatantState> _combatants;
        private readonly IHitValidator _validator;
        private readonly RespawnQueue _respawnQueue;
        private readonly CombatActionRules _rules;
        private readonly int _damage;
        private readonly int _maximumTargets;
        private readonly PendingHit[] _pendingHits;
        private readonly CharacterId[] _targets;
        private readonly CharacterId[] _struckTargets;
        private readonly CharacterId[] _killedThisTick;
        private int _pendingCount;
        private int _struckCount;
        private int _killedCount;

        /// <param name="combatants">Everyone in the arena, which <see cref="ArenaCombat"/> keeps.</param>
        /// <param name="validator">Finds who a hitbox touched.</param>
        /// <param name="respawnQueue">Where those a hit kills wait to come back.</param>
        /// <param name="settings">The attack every hit applies, the rules of the dodge and the arena's capacity.</param>
        public HitResolver(
            Dictionary<CharacterId, CombatantState> combatants,
            IHitValidator validator,
            RespawnQueue respawnQueue,
            ArenaCombatSettings settings
        )
        {
            _combatants = combatants;
            _validator = validator;
            _respawnQueue = respawnQueue;
            _rules = settings.Rules;
            _damage = settings.Attack.Damage;
            _maximumTargets = settings.Attack.MaximumTargets;
            _pendingHits = new PendingHit[settings.Capacity];
            _targets = new CharacterId[settings.Capacity];
            _struckTargets = new CharacterId[_maximumTargets];
            _killedThisTick = new CharacterId[settings.Capacity];
        }

        /// <summary>
        /// Raised once per target a swing reaches: landed when it lost the damage, absorbed when its dodge covered
        /// the hit tick. A target skipped (the attacker itself, one already struck, the dead) raises nothing.
        /// </summary>
        public event Action<HitResolution> HitResolved;

        /// <summary>Queues the hit of an accepted attack until its hit tick.</summary>
        /// <exception cref="InvalidOperationException">More hits wait than the combatants in the arena.</exception>
        public void Schedule(PendingHit hit)
        {
            // An attack starts only from Idle, after the last hit resolved, so each combatant has one hit at most:
            // only attackers that left before their hit tick can fill the queue.
            if (_pendingCount == _pendingHits.Length)
            {
                DropDepartedAttackers();
            }

            if (_pendingCount == _pendingHits.Length)
            {
                throw new InvalidOperationException("More hits are pending than combatants are in the arena.");
            }

            _pendingHits[_pendingCount] = hit;
            _pendingCount++;
        }

        /// <summary>Drops the hit an attacker has pending, as a dodge that cancels its Windup does; none is fine.</summary>
        public void Cancel(CharacterId attacker)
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

        private void Resolve(PendingHit hit, uint tick)
        {
            if (!_combatants.TryGetValue(hit.Attacker, out CombatantState attacker) || !CanLandHit(attacker.Combatant))
            {
                return;
            }

            // The attacker swings from where the server has it now; only the others matter at the rewound tick.
            int found = _validator.FindTargets(hit, attacker.Combatant.Position, _targets);
            _struckCount = 0;

            for (int i = 0; i < found && _struckCount < _maximumTargets; i++)
            {
                Strike(hit, _targets[i], tick);
            }
        }

        // An attacker that died before this tick lands nothing. One killed earlier in this same tick swung while alive, so
        // two characters that hit each other on one tick can both die.
        private bool CanLandHit(ICombatant attacker)
        {
            return !attacker.IsDead || Array.IndexOf(_killedThisTick, attacker.Id, 0, _killedCount) >= 0;
        }

        private void Strike(PendingHit hit, CharacterId target, uint tick)
        {
            // The attacker, a target already struck by this swing (a second collider of it), the dead, and a swing at
            // the body of a target that has come back elsewhere since are skipped.
            if (
                target.Equals(hit.Attacker)
                || Array.IndexOf(_struckTargets, target, 0, _struckCount) >= 0
                || !_combatants.TryGetValue(target, out CombatantState struck)
                || struck.Combatant.IsDead
                || IsRewoundBeforeRespawn(hit, struck)
            )
            {
                return;
            }

            // Absorbed by a dodge: the target's invulnerability covers the tick the hit resolves on.
            if (_rules.IsInvulnerable(struck.Timeline, hit.HitTick))
            {
                RaiseHitResolved(new HitResolution(hit.Attacker, target, HitOutcome.AbsorbedByDodge));
                return;
            }

            struck.Combatant.ApplyDamage(_damage);
            _struckTargets[_struckCount] = target;
            _struckCount++;
            RaiseHitResolved(new HitResolution(hit.Attacker, target, HitOutcome.Landed));

            if (struck.Combatant.IsDead)
            {
                _killedThisTick[_killedCount] = target;
                _killedCount++;
                _respawnQueue.Add(struck, tick);
            }
        }

        private static bool IsRewoundBeforeRespawn(PendingHit hit, CombatantState target)
        {
            if (!target.RespawnTick.HasValue)
            {
                return false;
            }

            // FishNet rewinds past the tick by the view's fraction of one, so a view between ticks also shows part of
            // the tick before: on the first tick that shows the respawn, that part is the body.
            uint firstTickBack = target.RespawnTick.Value + RollbackInterpolationTicks;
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
                if (_combatants.ContainsKey(_pendingHits[i].Attacker))
                {
                    _pendingHits[kept] = _pendingHits[i];
                    kept++;
                }
            }

            _pendingCount = kept;
        }
    }
}
