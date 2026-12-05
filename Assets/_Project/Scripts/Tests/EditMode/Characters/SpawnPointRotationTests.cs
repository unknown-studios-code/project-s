using System;
using NUnit.Framework;
using ProjectS.Server.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class SpawnPointRotationTests
    {
        [Test]
        public void TakeNext_MorePlayersThanPoints_UsesPointsInOrderAndWrapsAfterTheLast()
        {
            // GIVEN
            var first = new Pose(new Vector3(0f, 0f, 0f), Quaternion.identity);
            var second = new Pose(new Vector3(4f, 0f, 0f), Quaternion.identity);
            var third = new Pose(new Vector3(8f, 0f, 0f), Quaternion.identity);
            var rotation = new SpawnPointRotation(new[] { first, second, third });

            // WHEN
            Pose[] taken = { rotation.TakeNext(), rotation.TakeNext(), rotation.TakeNext(), rotation.TakeNext() };

            // THEN
            Assert.That(
                taken,
                Is.EqualTo(new[] { first, second, third, first }),
                "Spawn points must be used in order, starting again from the first after the last."
            );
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
    }
}
