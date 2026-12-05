// UnityEngine spells its math helpers Mathf.
// cspell:words Mathf
using System;
using NUnit.Framework;
using ProjectS.Server.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class SpawnPointRotationTests
    {
        // Two 0.35 m capsules with their 0.08 m skin overlap below this distance between their centers.
        private const float CapsuleSeparationMeters = 0.86f;

        // CombatArena's closest pillar edge is 3.1 m from a spawn point; a capsule further out would touch it.
        private const float FarthestFromPointMeters = 2.5f;

        // One lap on the points themselves and 15 on the ring around each of them.
        private const int Laps = 16;

        private const float Tolerance = 0.0001f;

        [Test]
        public void TakeNext_FirstLap_UsesThePointsInOrder()
        {
            // GIVEN
            var first = new Pose(new Vector3(0f, 0f, 0f), Quaternion.identity);
            var second = new Pose(new Vector3(4f, 0f, 0f), Quaternion.identity);
            var third = new Pose(new Vector3(8f, 0f, 0f), Quaternion.identity);
            var rotation = new SpawnPointRotation(new[] { first, second, third });

            // WHEN
            Pose[] taken = { rotation.TakeNext(), rotation.TakeNext(), rotation.TakeNext() };

            // THEN
            Assert.That(
                taken,
                Is.EqualTo(new[] { first, second, third }),
                "The first characters must appear on the spawn points themselves, in order."
            );
        }

        [Test]
        public void TakeNext_SecondLap_StartsAgainFromTheFirstPointBesideIt()
        {
            // GIVEN
            var first = new Pose(new Vector3(-3f, 0f, -3f), Quaternion.Euler(0f, 90f, 0f));
            var second = new Pose(new Vector3(3f, 0f, 3f), Quaternion.identity);
            var rotation = new SpawnPointRotation(new[] { first, second });
            rotation.TakeNext();
            rotation.TakeNext();

            // WHEN
            Pose taken = rotation.TakeNext();

            // THEN
            Assert.That(
                Vector3.Distance(taken.position, first.position),
                Is.EqualTo(2.4f).Within(Tolerance),
                "After the last point the rotation must start again from the first, on the ring 2.4 m around it."
            );
            Assert.That(taken.rotation, Is.EqualTo(first.rotation), "A ring place must face the way its point does.");
        }

        [Test]
        public void TakeNext_EveryLapOfOnePoint_KeepsTheCapsulesApart()
        {
            // GIVEN
            var rotation = new SpawnPointRotation(new[] { Pose.identity });

            // WHEN
            Vector3[] positions = TakePositions(rotation, Laps);

            // THEN
            Assert.That(
                ClosestDistance(positions),
                Is.GreaterThanOrEqualTo(CapsuleSeparationMeters),
                "Characters spawned around one point must not overlap, or their first move pushes them past the limit."
            );
        }

        [Test]
        public void TakeNext_EveryLapOfOnePoint_StaysClearOfTheNearestPillar()
        {
            // GIVEN
            var rotation = new SpawnPointRotation(new[] { Pose.identity });

            // WHEN
            Vector3[] positions = TakePositions(rotation, Laps);

            // THEN
            Assert.That(
                FarthestDistance(positions, Vector3.zero),
                Is.LessThanOrEqualTo(FarthestFromPointMeters),
                "A character spawned on a point's ring must stay close enough to the point to clear the arena's pillars."
            );
        }

        [Test]
        public void TakeNext_AfterTheLastRingPlace_StartsAgainAtThePoint()
        {
            // GIVEN
            var point = new Pose(new Vector3(12f, 0f, -12f), Quaternion.identity);
            var rotation = new SpawnPointRotation(new[] { point });
            TakePositions(rotation, Laps);

            // WHEN
            Pose taken = rotation.TakeNext();

            // THEN
            Assert.That(taken, Is.EqualTo(point), "The rotation must repeat once every ring place has been used.");
        }

        [Test]
        public void Constructor_NoPoints_IsRejected()
        {
            // GIVEN
            Pose[] points = Array.Empty<Pose>();

            // WHEN
            void construct() => _ = new SpawnPointRotation(points);

            // THEN
            Assert.That(construct, Throws.ArgumentException, "An arena without spawn points must be rejected at load.");
        }

        private static Vector3[] TakePositions(SpawnPointRotation rotation, int count)
        {
            var positions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = rotation.TakeNext().position;
            }

            return positions;
        }

        private static float ClosestDistance(Vector3[] positions)
        {
            float closest = float.MaxValue;
            for (int i = 0; i < positions.Length; i++)
            {
                for (int j = i + 1; j < positions.Length; j++)
                {
                    closest = Mathf.Min(closest, Vector3.Distance(positions[i], positions[j]));
                }
            }

            return closest;
        }

        private static float FarthestDistance(Vector3[] positions, Vector3 point)
        {
            float farthest = 0f;
            foreach (Vector3 position in positions)
            {
                farthest = Mathf.Max(farthest, Vector3.Distance(position, point));
            }

            return farthest;
        }
    }
}
