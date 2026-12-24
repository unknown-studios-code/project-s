using System;
using FishNet.Component.ColliderRollback;
using FishNet.Managing;
using FishNet.Managing.Timing;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Finds an attack's targets as its attacker saw them: rolls the arena's character colliders back to the hit's
    /// rewind tick with FishNet Pro's RollbackManager, overlaps the hitbox capsule in front of the attacker's current
    /// server position, leaves out whoever stands behind something solid (<see cref="LineOfSight"/>), and returns the
    /// colliders in a <c>finally</c>. The only code that rolls colliders back.
    /// </summary>
    /// <remarks>
    /// The arena has no layer of its own for hit colliders, so the overlap takes every layer, triggers included, and
    /// keeps only a character's trigger capsule: its CharacterController is not a trigger and the arena carries no
    /// <see cref="PlayerCharacter"/>.
    /// </remarks>
    internal sealed class RollbackHitValidator : IHitValidator
    {
        // Each character has two colliders (its CharacterController and its hit capsule); the floor and walls near
        // the hitbox take a few more.
        private const int CollidersPerCharacter = 2;
        private const int ArenaColliderAllowance = 16;
        private const double MillisecondsPerSecond = 1000d;

        private static readonly ProfilerMarker _findTargetsMarker = new("RollbackHitValidator.FindTargets");
        private static readonly ProfilerMarker _logRewindMarker = new("RollbackHitValidator.LogRewind");

        private readonly RollbackManager _rollbackManager;
        private readonly TimeManager _timeManager;
        private readonly Scene _arena;
        private readonly PhysicsScene _physics;
        private readonly LineOfSight _lineOfSight;
        private readonly ArenaCharacters _characters;
        private readonly AttackDefinition _attack;
        private readonly Collider[] _overlaps;
        private readonly float[] _distancesSquared;
        private int _foundCount;
        private int _foundLimit;

        /// <param name="arena">The scene whose colliders roll back; the arena only.</param>
        /// <param name="attack">The attack whose hitbox reach, radius and height the overlap uses.</param>
        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public RollbackHitValidator(
            NetworkManager networkManager,
            Scene arena,
            ArenaCharacters characters,
            AttackDefinition attack,
            int capacity
        )
        {
            _rollbackManager = networkManager.RollbackManager;
            _timeManager = networkManager.TimeManager;
            _arena = arena;
            _physics = arena.GetPhysicsScene();
            _characters = characters;
            _attack = attack;
            _overlaps = new Collider[(capacity * CollidersPerCharacter) + ArenaColliderAllowance];
            _lineOfSight = new LineOfSight(_physics, capacity + ArenaColliderAllowance);
            _distancesSquared = new float[capacity];
        }

        public int FindTargets(PendingHit hit, CharacterId[] targets)
        {
            using (_findTargetsMarker.Auto())
            {
                if (!_characters.TryGet(hit.Attacker, out PlayerCharacter attacker))
                {
                    return 0;
                }

                // The attacker swings from where the server has it now, read before the rollback moves it too; only
                // the others matter at the rewound tick.
                Vector3 origin = attacker.transform.position;
                var aim = Quaternion.Euler(0f, MoveInputQuantization.ToYawDegrees(hit.AimYaw), 0f);
                Vector3 center = origin + (aim * Vector3.forward * _attack.ReachMeters);
                float radius = _attack.RadiusMeters;
                Vector3 bottom = center + (Vector3.up * radius);
                Vector3 top = center + (Vector3.up * Math.Max(radius, _attack.HeightMeters - radius));

                LogRewind(hit);
                _rollbackManager.Rollback(_arena, hit.RewindTick, RollbackPhysicsType.Physics);
                try
                {
                    int overlapCount = _physics.OverlapCapsule(
                        bottom,
                        top,
                        radius,
                        _overlaps,
                        Physics.AllLayers,
                        QueryTriggerInteraction.Collide
                    );
                    return CollectTargets(overlapCount, origin, targets);
                }
                finally
                {
                    _rollbackManager.Return();
                }
            }
        }

        private void LogRewind(PendingHit hit)
        {
            // Development builds and the Editor show how far each hit rewound, to check hits at 150 ms by the log.
            if (!Debug.isDebugBuild)
            {
                return;
            }

            using (_logRewindMarker.Auto())
            {
                long rewindTicks = (long)_timeManager.Tick - hit.RewindTick.Tick;
                double rewindMilliseconds = rewindTicks * _timeManager.TickDelta * MillisecondsPerSecond;
                Debug.Log(
                    FormattableString.Invariant(
                        $"Hit by character {hit.Attacker} at tick {_timeManager.Tick} rewound {rewindMilliseconds:F0} ms ({rewindTicks} ticks) to tick {hit.RewindTick.Tick}, before the RollbackManager's interpolation."
                    )
                );
            }
        }

        private int CollectTargets(int overlapCount, Vector3 origin, CharacterId[] targets)
        {
            _foundCount = 0;
            _foundLimit = Math.Min(targets.Length, _distancesSquared.Length);

            for (int i = 0; i < overlapCount; i++)
            {
                Collider overlap = _overlaps[i];
                if (!overlap.isTrigger)
                {
                    continue;
                }

                // Only the hit capsule, a child of the character, is rolled back: its position is where the attacker
                // saw the character, while the root stays where the character is now.
                PlayerCharacter character = overlap.GetComponentInParent<PlayerCharacter>();
                if (character != null && CanSee(origin, overlap))
                {
                    Vector3 offset = overlap.transform.position - origin;
                    InsertByDistance(character.Id, (offset.x * offset.x) + (offset.z * offset.z), targets);
                }
            }

            return _foundCount;
        }

        // From the middle of one body to the middle of the other: every character has the same hit capsule, so the target's
        // also says how high the middle of the attacker is.
        private bool CanSee(Vector3 origin, Collider hitCapsule)
        {
            Vector3 target = hitCapsule.bounds.center;
            Vector3 middle = target - hitCapsule.transform.position;
            return _lineOfSight.IsClear(origin + middle, target);
        }

        // Keeps the closest characters, nearest first, so a swing over its maximum targets hits the closest ones.
        private void InsertByDistance(CharacterId character, float distanceSquared, CharacterId[] targets)
        {
            bool isFull = _foundCount == _foundLimit;
            if (_foundLimit == 0 || (isFull && distanceSquared >= _distancesSquared[_foundLimit - 1]))
            {
                return;
            }

            int index = isFull ? _foundLimit - 1 : _foundCount;
            while (index > 0 && _distancesSquared[index - 1] > distanceSquared)
            {
                targets[index] = targets[index - 1];
                _distancesSquared[index] = _distancesSquared[index - 1];
                index--;
            }

            targets[index] = character;
            _distancesSquared[index] = distanceSquared;
            _foundCount = isFull ? _foundCount : _foundCount + 1;
        }
    }
}
