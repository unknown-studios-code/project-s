using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>Picks spawn points in order, starting again from the first after the last.</summary>
    internal sealed class SpawnPointRotation
    {
        private readonly Pose[] _points;
        private int _nextIndex;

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
            _nextIndex = (_nextIndex + 1) % _points.Length;
            return point;
        }
    }
}
