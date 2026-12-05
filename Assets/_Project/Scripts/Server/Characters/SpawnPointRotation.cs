// UnityEngine spells its math helpers Mathf.
// cspell:words Mathf
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Picks spawn points in order, starting again from the first after the last. The first lap uses the points
    /// themselves; each later lap uses the next place on a ring around every point, so characters that spawn while
    /// others still stand there do not overlap: a CharacterController that starts inside another one is pushed out in
    /// its first move, further than one tick of running allows. After the last ring place it starts again at the points.
    /// </summary>
    internal sealed class SpawnPointRotation
    {
        // 15 places 24 degrees apart on a 2.4 m ring are 1 m apart, and on CombatArena's 16 points (6 m apart at the
        // closest) no place of one ring comes nearer another place than that: more than two 0.35 m capsules with their
        // 0.08 m skin need (0.86 m). Every place keeps its capsule 0.3 m off the nearest pillar, and the 16 laps cover
        // 256 characters before a place is used twice.
        private const int RingPlaces = 15;
        private const float RingRadiusMeters = 2.4f;
        private const float RingStepDegrees = 360f / RingPlaces;

        private readonly Pose[] _points;
        private int _nextIndex;
        private int _lap;

        public SpawnPointRotation(IReadOnlyList<Pose> points)
        {
            if (points == null || points.Count == 0)
            {
                throw new ArgumentException("The arena needs at least one spawn point.", nameof(points));
            }

            _points = new Pose[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
            }
        }

        public Pose TakeNext()
        {
            Pose point = _points[_nextIndex];
            Vector3 offset = GetRingOffset(_lap);
            AdvanceToNextPoint();
            return new Pose(point.position + offset, point.rotation);
        }

        // Lap 0 is the point itself; lap n is the (n - 1)th place on the ring, counted from the point's +X side.
        private static Vector3 GetRingOffset(int lap)
        {
            if (lap == 0)
            {
                return Vector3.zero;
            }

            float radians = (lap - 1) * RingStepDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians)) * RingRadiusMeters;
        }

        private void AdvanceToNextPoint()
        {
            _nextIndex = (_nextIndex + 1) % _points.Length;
            if (_nextIndex == 0)
            {
                _lap = (_lap + 1) % (RingPlaces + 1);
            }
        }
    }
}
