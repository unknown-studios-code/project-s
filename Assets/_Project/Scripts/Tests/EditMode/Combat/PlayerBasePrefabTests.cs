using System.Collections.Generic;
using System.Linq;
using FishNet.Component.ColliderRollback;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class PlayerBasePrefabTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";

        private GameObject _prefab;

        [SetUp]
        public void SetUp()
        {
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        [Test]
        public void ColliderRollback_ColliderParents_NeverIncludeTheRoot()
        {
            // GIVEN

            // WHEN
            IEnumerable<GameObject> rolledBack = GetColliderParents();

            // THEN
            Assert.That(
                rolledBack,
                Has.None.EqualTo(_prefab),
                "FishNet returns a rolled back object to the local position it spawned with, so rolling back the root "
                    + "sends every character to its spawn point on every swing. Roll back a child that holds the hit capsule."
            );
        }

        [Test]
        public void ColliderRollback_ColliderParents_HoldEveryHitCapsule()
        {
            // GIVEN
            IEnumerable<GameObject> hitCapsules = _prefab
                .GetComponentsInChildren<Collider>(true)
                .Where(collider => collider.isTrigger)
                .Select(collider => collider.gameObject);

            // WHEN
            IEnumerable<GameObject> rolledBack = GetColliderParents();

            // THEN
            Assert.That(
                rolledBack,
                Is.EquivalentTo(hitCapsules),
                "Hits are checked against the trigger capsules where the attacker saw them, so those must roll back."
            );
        }

        [Test]
        public void Colliders_InTheWholeCharacter_AreTheControllerAndTheHitCapsule()
        {
            // GIVEN

            // WHEN
            IEnumerable<string> owners = _prefab
                .GetComponentsInChildren<Collider>(true)
                .Select(collider => collider.gameObject.name);

            // THEN
            Assert.That(
                owners,
                Is.EquivalentTo(new[] { _prefab.name, "HitCapsule" }),
                "Hits are found by the trigger colliders under a character, and its controller must not bump into its "
                    + "own sword: take the collider off the model."
            );
        }

        [Test]
        public void Sword_InTheCharacter_IsInItsRightHand()
        {
            // GIVEN
            IEnumerable<Transform> parts = _prefab.GetComponentsInChildren<Transform>(true);

            // WHEN
            Transform sword = parts.Single(part => part.name == "Sword");

            // THEN
            Assert.That(sword.parent.name, Is.EqualTo("Hand_R"), "The attack animation swings the right hand.");
        }

        [Test]
        public void Slash_Footprint_IsTheHitboxOfTheServer()
        {
            // GIVEN
            ServerConfigFile.TryLoad(ServerConfigFile.DefaultPath, out ServerConfig config, new List<string>());
            BasicAttackConfig attack = config.Combat.BasicAttack;

            // WHEN
            Transform slash = _prefab.transform.Find("Swing/Slash");
            Bounds bounds = slash.GetComponent<MeshFilter>().sharedMesh.bounds;

            // THEN
            Assert.That(
                new[] { bounds.min.z, bounds.max.z, bounds.center.x, bounds.center.y },
                Is.EqualTo(
                        new[]
                        {
                            attack.ReachMeters - attack.RadiusMeters,
                            attack.ReachMeters + attack.RadiusMeters,
                            0f,
                            attack.HeightMeters / 2f,
                        }
                    )
                    .Within(0.01f),
                "The slash must reach as far as the hit does. Run npm run content:player-animations, which sizes it from "
                    + "the server config."
            );
            Assert.That(slash.localPosition, Is.EqualTo(Vector3.zero), "The slash mesh is already in its place.");
        }

        private GameObject[] GetColliderParents()
        {
            var rollback = new SerializedObject(_prefab.GetComponent<ColliderRollback>());
            SerializedProperty parents = rollback.FindProperty("_colliderParents");
            return Enumerable
                .Range(0, parents.arraySize)
                .Select(index => (GameObject)parents.GetArrayElementAtIndex(index).objectReferenceValue)
                .ToArray();
        }
    }
}
