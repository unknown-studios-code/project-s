using UnityEngine;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Tells whether anything solid of the arena stands between two points, such as a pillar between an attacker and its
    /// target. Characters never block the way: a swing hits everyone in front of it, not only the closest one.
    /// </summary>
    /// <remarks>
    /// Everything in the arena is on one layer, so the ray meets characters too and passes over them. A character's only
    /// solid collider is its <see cref="CharacterController"/>.
    /// </remarks>
    internal sealed class LineOfSight
    {
        private readonly PhysicsScene _physics;
        private readonly RaycastHit[] _hits;

        /// <param name="physics">The physics scene of the arena.</param>
        /// <param name="capacity">Most colliders a ray may cross, characters included; one past it could hide a wall.</param>
        public LineOfSight(PhysicsScene physics, int capacity)
        {
            _physics = physics;
            _hits = new RaycastHit[capacity];
        }

        public bool IsClear(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            int count = _physics.Raycast(
                from,
                way.normalized,
                _hits,
                way.magnitude,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider is not CharacterController)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
